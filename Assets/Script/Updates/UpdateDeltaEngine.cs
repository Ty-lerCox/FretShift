#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace YARG.Updates
{
    /// <summary>
    /// Pure C# Schema v1 content-addressed delta update engine.
    /// Zero UnityEngine dependency so standalone harnesses can unit-test and E2E-test every branch directly.
    /// </summary>
    public sealed class UpdateDeltaEngine : IDisposable
    {
        public const int SupportedSchemaVersion = 1;
        public const string DefaultStableChannelUrl = "https://fretshift.web.app/updates/stable.json";
        public const string DefaultFallbackReleasesUrl = "https://github.com/Ty-lerCox/FretShift/releases";
        public const string UpdaterExeFileName = "FretShiftUpdater.exe";
        public const string InstalledManifestFileName = "installed-manifest.json";
        public const string UpdateCompletedFileName = "update-completed.json";
        public const string UpdateFailedFileName = "update-failed.json";
        public const string StagingFolderName = "_update_staging";
        public const int DefaultMaxParallelStreams = 6;

        private static readonly char[] LowerHexChars = "0123456789abcdef".ToCharArray();

        private static readonly HashSet<string> ProtectedRootFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            InstalledManifestFileName,
            UpdateCompletedFileName,
            UpdateFailedFileName,
        };

        private readonly HttpClient _httpClient;
        private readonly bool _ownsHttpClient;
        private readonly int _maxParallelStreams;

        public UpdateDeltaEngine(HttpClient? httpClient = null, int maxParallelStreams = DefaultMaxParallelStreams)
        {
            _maxParallelStreams = Math.Max(1, Math.Min(16, maxParallelStreams));
            if (httpClient != null)
            {
                _httpClient = httpClient;
                _ownsHttpClient = false;
            }
            else
            {
                var handler = new HttpClientHandler
                {
                    // Explicit raw .gz verification requires exact compressed bytes untouched by HTTP transport.
                    AutomaticDecompression = DecompressionMethods.None,
                };
                _httpClient = new HttpClient(handler)
                {
                    Timeout = TimeSpan.FromSeconds(120),
                };
                _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("FretShift-AutoUpdater/1.0");
                _ownsHttpClient = true;
            }
        }

        public void Dispose()
        {
            if (_ownsHttpClient)
            {
                _httpClient.Dispose();
            }
        }

        // =========================================================================
        // PHASE A1: CHECK CHANNEL POINTER (stable.json)
        // =========================================================================

        public async Task<UpdateChannelCheckResult> CheckChannelAsync(
            SemVer currentVersion,
            string channelUrl = DefaultStableChannelUrl,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(channelUrl))
            {
                throw new ArgumentException("Channel URL must not be empty.", nameof(channelUrl));
            }

            byte[] rawBytes = await DownloadSmallBytesNoCacheAsync(channelUrl, maxBytes: 512 * 1024, cancellationToken)
                .ConfigureAwait(false);
            string jsonText = DecodeUtf8StripBom(rawBytes);

            UpdateChannelPointer? pointer;
            try
            {
                pointer = JsonConvert.DeserializeObject<UpdateChannelPointer>(jsonText);
            }
            catch (Exception ex)
            {
                throw new UpdateVerificationException("Failed to parse update channel pointer JSON.", ex);
            }

            if (pointer == null)
            {
                throw new UpdateVerificationException("Update channel pointer JSON was empty.");
            }

            string fallbackUrl = SanitizeBrowserUrl(pointer.GithubReleaseUrl, DefaultFallbackReleasesUrl);

            if (pointer.SchemaVersion <= 0)
            {
                throw new UpdateVerificationException($"Invalid channel pointer schemaVersion: {pointer.SchemaVersion}");
            }

            if (pointer.SchemaVersion > SupportedSchemaVersion)
            {
                SemVer? parsedFutureVer = SemVer.TryParse(pointer.Version, out SemVer fv) ? fv : (SemVer?) null;
                bool newerOrUnknown = !parsedFutureVer.HasValue || parsedFutureVer.Value > currentVersion;
                return new UpdateChannelCheckResult
                {
                    CurrentVersion = currentVersion,
                    RemoteVersion = parsedFutureVer,
                    IsUpdateAvailable = newerOrUnknown,
                    RequiresFallbackBrowserDownload = newerOrUnknown,
                    FallbackUrl = fallbackUrl,
                    FallbackReason = $"Update format v{pointer.SchemaVersion} requires downloading the latest release package from GitHub.",
                    Pointer = pointer,
                };
            }

            if (!SemVer.TryParseStrict(pointer.Version, out SemVer remoteVersion))
            {
                throw new UpdateVerificationException($"Channel pointer contains invalid SemVer '{pointer.Version}'.");
            }

            bool isNewer = remoteVersion > currentVersion;
            return new UpdateChannelCheckResult
            {
                CurrentVersion = currentVersion,
                RemoteVersion = remoteVersion,
                IsUpdateAvailable = isNewer,
                RequiresFallbackBrowserDownload = false,
                FallbackUrl = fallbackUrl,
                FallbackReason = null,
                Pointer = pointer,
            };
        }

        // =========================================================================
        // PHASE A2: FETCH + AUTHENTICATE MANIFEST & COMPUTE EXACT LOCAL DELTA
        // =========================================================================

        public async Task<UpdateDeltaPlan> BuildDeltaPlanAsync(
            SemVer currentVersion,
            UpdateChannelPointer pointer,
            string installRoot,
            bool forceReadOnlyFallback = false,
            string? forcedReadOnlyReason = null,
            CancellationToken cancellationToken = default)
        {
            if (pointer == null) throw new ArgumentNullException(nameof(pointer));
            if (string.IsNullOrWhiteSpace(installRoot)) throw new ArgumentException("Install root is required.", nameof(installRoot));

            string fullInstallRoot = Path.GetFullPath(installRoot);
            string fallbackUrl = SanitizeBrowserUrl(pointer.GithubReleaseUrl, DefaultFallbackReleasesUrl);

            if (pointer.SchemaVersion > SupportedSchemaVersion)
            {
                SemVer targetFallback = SemVer.TryParse(pointer.Version, out SemVer parsed) ? parsed : currentVersion;
                return new UpdateDeltaPlan
                {
                    CurrentVersion = currentVersion,
                    TargetVersion = targetFallback,
                    Pointer = pointer,
                    InstallRoot = fullInstallRoot,
                    IsInstallRootWritable = true,
                    RequiresFallbackBrowserDownload = true,
                    FallbackUrl = fallbackUrl,
                    FallbackReason = $"Update format v{pointer.SchemaVersion} requires downloading the latest release package from GitHub.",
                };
            }

            if (pointer.SchemaVersion != SupportedSchemaVersion)
            {
                throw new UpdateVerificationException($"Unsupported channel pointer schemaVersion: {pointer.SchemaVersion}");
            }

            if (!SemVer.TryParseStrict(pointer.Version, out SemVer targetVersion))
            {
                throw new UpdateVerificationException($"Invalid target SemVer '{pointer.Version}'.");
            }

            if (string.IsNullOrWhiteSpace(pointer.ManifestUrl))
            {
                throw new UpdateVerificationException("Channel pointer is missing manifestUrl.");
            }

            string expectedManifestHash = NormalizeAndValidateSha256Hex(pointer.ManifestSha256, "pointer.manifestSha256");

            // 1. Download raw UTF-8 manifest bytes and verify exact SHA-256 BEFORE parsing JSON!
            byte[] rawManifestBytes = await DownloadSmallBytesNoCacheAsync(
                pointer.ManifestUrl,
                maxBytes: 32 * 1024 * 1024,
                cancellationToken).ConfigureAwait(false);

            string actualManifestHash = ComputeSha256LowerHex(rawManifestBytes);
            if (!FixedTimeHexEquals(actualManifestHash, expectedManifestHash))
            {
                throw new UpdateVerificationException(
                    $"Manifest SHA-256 mismatch: expected {expectedManifestHash}, got {actualManifestHash}.");
            }

            // 2. Parse authenticated manifest JSON
            UpdateVersionManifest? manifest;
            try
            {
                manifest = JsonConvert.DeserializeObject<UpdateVersionManifest>(DecodeUtf8StripBom(rawManifestBytes));
            }
            catch (Exception ex)
            {
                throw new UpdateVerificationException("Failed to parse authenticated version manifest JSON.", ex);
            }

            if (manifest == null)
            {
                throw new UpdateVerificationException("Authenticated version manifest JSON was empty.");
            }

            string stagingVersionDir = Path.Combine(fullInstallRoot, StagingFolderName, targetVersion.ToString());
            string stagingBlobsDir = Path.Combine(stagingVersionDir, "blobs");
            string stagingRootDir = Path.Combine(stagingVersionDir, "root");
            string backupDir = Path.Combine(stagingVersionDir, "backup");

            if (manifest.SchemaVersion > SupportedSchemaVersion)
            {
                return new UpdateDeltaPlan
                {
                    CurrentVersion = currentVersion,
                    TargetVersion = targetVersion,
                    Pointer = pointer,
                    Manifest = manifest,
                    InstallRoot = fullInstallRoot,
                    StagingVersionDir = stagingVersionDir,
                    StagingBlobsDir = stagingBlobsDir,
                    StagingRootDir = stagingRootDir,
                    BackupDir = backupDir,
                    IsInstallRootWritable = true,
                    RequiresFallbackBrowserDownload = true,
                    FallbackUrl = fallbackUrl,
                    FallbackReason = $"Version manifest schema v{manifest.SchemaVersion} requires downloading the latest release package from GitHub.",
                };
            }

            if (manifest.SchemaVersion != SupportedSchemaVersion)
            {
                throw new UpdateVerificationException($"Invalid version manifest schemaVersion: {manifest.SchemaVersion}");
            }

            if (!string.Equals(manifest.Version, pointer.Version, StringComparison.Ordinal))
            {
                throw new UpdateVerificationException(
                    $"Manifest version '{manifest.Version}' does not match channel pointer version '{pointer.Version}'.");
            }

            ValidateVersionManifestEntries(manifest, fullInstallRoot, pointer.BlobBaseUrl, out string effectiveBlobBaseUrl);

            // 3. Check whether installRoot is writable upfront so read-only folders fall back cleanly before downloading
            bool isWritable;
            string? writableReason = null;
            if (forceReadOnlyFallback)
            {
                isWritable = false;
                writableReason = string.IsNullOrWhiteSpace(forcedReadOnlyReason)
                    ? "Automatic in-place update is disabled in this environment. Use Open Download Page to download manually."
                    : forcedReadOnlyReason;
            }
            else
            {
                isWritable = CheckInstallRootWritable(fullInstallRoot, out writableReason);
            }

            // 4. Diff manifest entries against local installRoot files (size + SHA-256)
            var unchanged = new List<UpdateManifestFile>();
            var changed = new List<UpdateManifestFile>();
            var blobsByName = new Dictionary<string, UpdateBlobDownloadItem>(StringComparer.OrdinalIgnoreCase);
            var targetPathSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            long totalDownloadBytes = 0;
            long changedRawBytes = 0;

            for (int i = 0; i < manifest.Files.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                UpdateManifestFile entry = manifest.Files[i];
                targetPathSet.Add(entry.Path);

                string localPath = ResolveSafeInstallPath(fullInstallRoot, entry.Path);
                bool matchesLocal = false;

                if (File.Exists(localPath))
                {
                    try
                    {
                        var fi = new FileInfo(localPath);
                        if (fi.Exists && fi.Length == entry.Size)
                        {
                            string localSha = ComputeFileSha256LowerHex(localPath);
                            matchesLocal = string.Equals(localSha, entry.Sha256, StringComparison.OrdinalIgnoreCase);
                        }
                    }
                    catch
                    {
                        matchesLocal = false;
                    }
                }

                if (matchesLocal)
                {
                    unchanged.Add(entry);
                }
                else
                {
                    changed.Add(entry);
                    changedRawBytes += entry.Size;

                    if (!blobsByName.TryGetValue(entry.Blob, out UpdateBlobDownloadItem? existingBlob))
                    {
                        var blobItem = new UpdateBlobDownloadItem
                        {
                            Blob = entry.Blob,
                            Url = $"{effectiveBlobBaseUrl}/{entry.Blob}",
                            GzSha256 = entry.GzSha256,
                            GzSize = entry.GzSize,
                            RawSha256 = entry.Sha256,
                            RawSize = entry.Size,
                        };
                        blobsByName.Add(entry.Blob, blobItem);
                        totalDownloadBytes += entry.GzSize;
                    }
                    else
                    {
                        if (!string.Equals(existingBlob.GzSha256, entry.GzSha256, StringComparison.OrdinalIgnoreCase) ||
                            existingBlob.GzSize != entry.GzSize)
                        {
                            throw new UpdateVerificationException($"Inconsistent duplicate blob metadata for '{entry.Blob}'.");
                        }
                    }
                }
            }

            // 5. Compute obsolete files ONLY from previously tracked installed-manifest.json
            var obsoleteToPrune = ComputeObsoleteTrackedFiles(fullInstallRoot, targetPathSet);

            return new UpdateDeltaPlan
            {
                CurrentVersion = currentVersion,
                TargetVersion = targetVersion,
                Pointer = pointer,
                Manifest = manifest,
                InstallRoot = fullInstallRoot,
                StagingVersionDir = stagingVersionDir,
                StagingBlobsDir = stagingBlobsDir,
                StagingRootDir = stagingRootDir,
                BackupDir = backupDir,
                IsInstallRootWritable = isWritable,
                RequiresFallbackBrowserDownload = !isWritable,
                FallbackUrl = fallbackUrl,
                FallbackReason = !isWritable ? writableReason : null,
                UnchangedFiles = unchanged,
                ChangedOrMissingFiles = changed,
                UniqueBlobsToDownload = new List<UpdateBlobDownloadItem>(blobsByName.Values),
                ObsoleteFilesToPrune = obsoleteToPrune,
                DownloadBytes = totalDownloadBytes,
                ChangedUncompressedBytes = changedRawBytes,
            };
        }

        // =========================================================================
        // PHASE B: PARALLEL BLOB DOWNLOAD + GZ SHA-256 + GUNZIP + RAW SHA-256 STAGE
        // =========================================================================

        public async Task StageDeltaAsync(
            UpdateDeltaPlan plan,
            Action<UpdateProgress>? onProgress = null,
            CancellationToken cancellationToken = default)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (plan.RequiresFallbackBrowserDownload || !plan.IsInstallRootWritable)
            {
                throw new InvalidOperationException(plan.FallbackReason ?? "Install root is not writable for automatic update.");
            }

            Directory.CreateDirectory(plan.StagingBlobsDir);
            Directory.CreateDirectory(plan.StagingRootDir);

            int totalBlobs = plan.UniqueBlobsToDownload.Count;
            int totalChangedFiles = plan.ChangedOrMissingFiles.Count;
            long totalDownloadBytes = plan.DownloadBytes;

            long downloadedBytes = 0;
            int completedBlobs = 0;
            int verifiedFiles = 0;
            var speedTimer = Stopwatch.StartNew();
            long lastReportMs = -1000;
            object reportLock = new object();

            void EmitProgress(UpdateStagePhase phase, string status, bool force)
            {
                if (onProgress == null) return;

                long nowMs = speedTimer.ElapsedMilliseconds;
                if (!force)
                {
                    lock (reportLock)
                    {
                        if (nowMs - lastReportMs < 45)
                        {
                            return;
                        }
                        lastReportMs = nowMs;
                    }
                }
                else
                {
                    lock (reportLock)
                    {
                        lastReportMs = nowMs;
                    }
                }

                long curDl = Interlocked.Read(ref downloadedBytes);
                int curBlobs = Volatile.Read(ref completedBlobs);
                int curVer = Volatile.Read(ref verifiedFiles);
                double elapsedSec = Math.Max(0.05, nowMs / 1000.0);
                double bps = phase == UpdateStagePhase.Downloading ? curDl / elapsedSec : 0.0;

                double frac;
                if (phase == UpdateStagePhase.Completed)
                {
                    frac = 1.0;
                }
                else if (totalDownloadBytes > 0)
                {
                    double dlFrac = Math.Min(1.0, (double) curDl / totalDownloadBytes);
                    double verFrac = totalChangedFiles > 0 ? Math.Min(1.0, (double) curVer / totalChangedFiles) : (phase == UpdateStagePhase.Verifying ? 1.0 : 0.0);
                    frac = phase == UpdateStagePhase.Downloading
                        ? 0.86 * dlFrac
                        : 0.86 + 0.14 * verFrac;
                }
                else
                {
                    frac = totalChangedFiles > 0 ? Math.Min(1.0, (double) curVer / totalChangedFiles) : 1.0;
                }

                onProgress(new UpdateProgress
                {
                    Phase = phase,
                    DownloadedBytes = curDl,
                    TotalDownloadBytes = totalDownloadBytes,
                    BytesPerSecond = bps,
                    CompletedBlobs = curBlobs,
                    TotalBlobs = totalBlobs,
                    VerifiedFiles = curVer,
                    TotalChangedFiles = totalChangedFiles,
                    Fraction = Math.Max(0.0, Math.Min(1.0, frac)),
                    StatusText = status,
                });
            }

            EmitProgress(
                UpdateStagePhase.Downloading,
                totalBlobs > 0
                    ? $"Downloading 0.0 / {FormatMegabytes(totalDownloadBytes)}..."
                    : "Preparing staged files...",
                force: true);

            // 1. Download all unique .gz blobs in parallel (bounded concurrency) and verify gzSize + gzSha256
            if (totalBlobs > 0)
            {
                using var gate = new SemaphoreSlim(_maxParallelStreams, _maxParallelStreams);
                var tasks = new Task[totalBlobs];

                for (int i = 0; i < totalBlobs; i++)
                {
                    UpdateBlobDownloadItem blobItem = plan.UniqueBlobsToDownload[i];
                    tasks[i] = Task.Run(async () =>
                    {
                        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
                        try
                        {
                            await DownloadAndVerifySingleBlobAsync(
                                plan.StagingBlobsDir,
                                blobItem,
                                delta =>
                                {
                                    long cur = Interlocked.Add(ref downloadedBytes, delta);
                                    EmitProgress(
                                        UpdateStagePhase.Downloading,
                                        $"Downloading {FormatMegabytes(cur)} / {FormatMegabytes(totalDownloadBytes)}...",
                                        force: false);
                                },
                                cancellationToken).ConfigureAwait(false);

                            int done = Interlocked.Increment(ref completedBlobs);
                            long curTotal = Interlocked.Read(ref downloadedBytes);
                            EmitProgress(
                                UpdateStagePhase.Downloading,
                                $"Downloading {FormatMegabytes(curTotal)} / {FormatMegabytes(totalDownloadBytes)} ({done}/{totalBlobs} blobs)...",
                                force: done == totalBlobs);
                        }
                        finally
                        {
                            gate.Release();
                        }
                    }, cancellationToken);
                }

                await Task.WhenAll(tasks).ConfigureAwait(false);
            }

            // 2. Gunzip every changed/missing file into <stagingVersionDir>\root\<relPath> and verify raw size + raw sha256
            EmitProgress(
                UpdateStagePhase.Verifying,
                $"Verifying SHA-256 (0 / {totalChangedFiles} files)...",
                force: true);

            for (int i = 0; i < totalChangedFiles; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                UpdateManifestFile entry = plan.ChangedOrMissingFiles[i];

                string verifiedBlobPath = ResolveSafeSingleFileNamePath(plan.StagingBlobsDir, entry.Blob);
                string stagedOutputPath = ResolveSafePathInside(plan.StagingRootDir, ValidateRelativeInstallPath(entry.Path));

                DecompressAndVerifyRawFile(verifiedBlobPath, stagedOutputPath, entry, cancellationToken);

                int doneFiles = Interlocked.Increment(ref verifiedFiles);
                EmitProgress(
                    UpdateStagePhase.Verifying,
                    $"Verifying SHA-256 ({doneFiles} / {totalChangedFiles} files)...",
                    force: doneFiles == totalChangedFiles);
            }

            EmitProgress(
                UpdateStagePhase.Completed,
                $"Verified {totalChangedFiles} updated file{(totalChangedFiles == 1 ? "" : "s")} - ready to restart",
                force: true);
        }

        // =========================================================================
        // PHASE C: WRITE APPLY-PLAN.JSON & STAGE UPDATER HELPER IN %TEMP%
        // =========================================================================

        public PreparedUpdaterLaunch PrepareUpdaterLaunch(
            UpdateDeltaPlan plan,
            int parentPid,
            string relaunchExeRelativePath = "YARG.exe",
            IReadOnlyList<string>? relaunchArgs = null,
            int waitTimeoutMs = 20000,
            int lockRetryTimeoutMs = 4000)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            string validRelaunchRel = ValidateRelativeInstallPath(relaunchExeRelativePath);
            _ = ResolveSafeInstallPath(plan.InstallRoot, validRelaunchRel);

            // Re-verify all staged files exist with matching byte size before handing off to FretShiftUpdater.exe
            var stagedList = new List<InstalledFileEntry>(plan.ChangedOrMissingFiles.Count);
            for (int i = 0; i < plan.ChangedOrMissingFiles.Count; i++)
            {
                UpdateManifestFile entry = plan.ChangedOrMissingFiles[i];
                string stagedPath = ResolveSafePathInside(plan.StagingRootDir, entry.Path);
                var fi = new FileInfo(stagedPath);
                if (!fi.Exists || fi.Length != entry.Size)
                {
                    throw new UpdateVerificationException($"Staged file missing or size mismatch before launch: {entry.Path}");
                }

                stagedList.Add(new InstalledFileEntry
                {
                    Path = entry.Path,
                    Sha256 = entry.Sha256,
                    Size = entry.Size,
                });
            }

            var allTargetList = new List<InstalledFileEntry>(plan.Manifest.Files.Count);
            for (int i = 0; i < plan.Manifest.Files.Count; i++)
            {
                UpdateManifestFile f = plan.Manifest.Files[i];
                allTargetList.Add(new InstalledFileEntry
                {
                    Path = f.Path,
                    Sha256 = f.Sha256,
                    Size = f.Size,
                });
            }

            var applyPlan = new ApplyPlan
            {
                SchemaVersion = SupportedSchemaVersion,
                ParentPid = parentPid,
                WaitTimeoutMs = waitTimeoutMs,
                LockRetryTimeoutMs = lockRetryTimeoutMs,
                FromVersion = plan.CurrentVersion.ToString(),
                TargetVersion = plan.TargetVersion.ToString(),
                GitCommit = plan.Manifest.GitCommit ?? string.Empty,
                InstallRoot = plan.InstallRoot,
                StagingVersionDir = plan.StagingVersionDir,
                StagingRootDir = plan.StagingRootDir,
                BackupDir = plan.BackupDir,
                RelaunchExeRelativePath = validRelaunchRel,
                RelaunchArgs = relaunchArgs != null ? new List<string>(relaunchArgs) : new List<string>(),
                GithubReleaseUrl = plan.FallbackUrl,
                StagedFiles = stagedList,
                ObsoleteFiles = new List<string>(plan.ObsoleteFilesToPrune),
                AllTargetFiles = allTargetList,
            };

            Directory.CreateDirectory(plan.StagingVersionDir);
            string applyPlanPath = Path.Combine(plan.StagingVersionDir, "apply-plan.json");
            string applyPlanTmp = applyPlanPath + ".tmp";
            string planJson = JsonConvert.SerializeObject(applyPlan, Formatting.Indented);
            File.WriteAllText(applyPlanTmp, planJson, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            MoveFileOverwrite(applyPlanTmp, applyPlanPath);

            // AV hardening: only stage a runner copy inside <installRoot>\_update_staging\<version>\runner\
            // when FretShiftUpdater.exe itself is being modified. In 95%+ of updates where FretShiftUpdater.exe
            // is unchanged, execute <installRoot>\FretShiftUpdater.exe directly in place (zero %TEMP% copy).
            bool isUpdaterSelfUpdating = false;
            for (int i = 0; i < plan.ChangedOrMissingFiles.Count; i++)
            {
                if (string.Equals(plan.ChangedOrMissingFiles[i].Path, UpdaterExeFileName, StringComparison.OrdinalIgnoreCase))
                {
                    isUpdaterSelfUpdating = true;
                    break;
                }
            }

            string liveUpdaterPath = Path.Combine(plan.InstallRoot, UpdaterExeFileName);
            string stagedUpdaterPath = Path.Combine(plan.StagingRootDir, UpdaterExeFileName);

            if (!isUpdaterSelfUpdating)
            {
                if (!File.Exists(liveUpdaterPath))
                {
                    throw new FileNotFoundException(
                        $"Updater helper '{UpdaterExeFileName}' was not found in '{plan.InstallRoot}'.",
                        liveUpdaterPath);
                }

                return new PreparedUpdaterLaunch
                {
                    ApplyPlanPath = applyPlanPath,
                    UpdaterWorkingDirectory = plan.InstallRoot,
                    UpdaterExePath = liveUpdaterPath,
                    IsInPlaceLaunch = true,
                    Plan = applyPlan,
                };
            }

            string sourceUpdaterPath;
            if (File.Exists(liveUpdaterPath))
            {
                sourceUpdaterPath = liveUpdaterPath;
            }
            else if (File.Exists(stagedUpdaterPath))
            {
                sourceUpdaterPath = stagedUpdaterPath;
            }
            else
            {
                throw new FileNotFoundException(
                    $"Updater helper '{UpdaterExeFileName}' was not found in '{plan.InstallRoot}'.",
                    liveUpdaterPath);
            }

            string runnerDir = Path.Combine(plan.StagingVersionDir, "runner");
            Directory.CreateDirectory(runnerDir);
            string runnerExePath = Path.Combine(runnerDir, UpdaterExeFileName);
            File.Copy(sourceUpdaterPath, runnerExePath, overwrite: true);

            return new PreparedUpdaterLaunch
            {
                ApplyPlanPath = applyPlanPath,
                UpdaterWorkingDirectory = runnerDir,
                UpdaterExePath = runnerExePath,
                IsInPlaceLaunch = false,
                Plan = applyPlan,
            };
        }

        // =========================================================================
        // INTERNAL VERIFICATION & SECURITY HELPERS
        // =========================================================================

        private async Task DownloadAndVerifySingleBlobAsync(
            string stagingBlobsDir,
            UpdateBlobDownloadItem blobItem,
            Action<long> onBytesDelta,
            CancellationToken cancellationToken)
        {
            string finalBlobPath = ResolveSafeSingleFileNamePath(stagingBlobsDir, blobItem.Blob);

            // Fast resume check: if a previously verified blob is already present in stagingBlobsDir, reuse it!
            if (File.Exists(finalBlobPath))
            {
                try
                {
                    var fi = new FileInfo(finalBlobPath);
                    if (fi.Exists && fi.Length == blobItem.GzSize)
                    {
                        string existingSha = ComputeFileSha256LowerHex(finalBlobPath);
                        if (FixedTimeHexEquals(existingSha, blobItem.GzSha256))
                        {
                            onBytesDelta(blobItem.GzSize);
                            return;
                        }
                    }
                }
                catch
                {
                    // Re-download cleanly if unreadable
                }
            }

            string partPath = finalBlobPath + ".part_" + Guid.NewGuid().ToString("N");
            long bytesWrittenForAttempt = 0;

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, blobItem.Url);
                using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                    .ConfigureAwait(false);

                if (!resp.IsSuccessStatusCode)
                {
                    throw new UpdateVerificationException(
                        $"Failed to download blob '{blobItem.Blob}' (HTTP {(int) resp.StatusCode} {resp.ReasonPhrase}).");
                }

                using var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
                using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

                using (var outFs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
                {
                    byte[] buffer = new byte[65536];
                    while (true)
                    {
                        int read = await netStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                        if (read <= 0)
                        {
                            break;
                        }

                        bytesWrittenForAttempt += read;
                        if (bytesWrittenForAttempt > blobItem.GzSize)
                        {
                            throw new UpdateVerificationException(
                                $"Blob '{blobItem.Blob}' exceeded expected gzSize ({blobItem.GzSize} bytes).");
                        }

                        hasher.AppendData(buffer, 0, read);
                        await outFs.WriteAsync(buffer, 0, read, cancellationToken).ConfigureAwait(false);
                        onBytesDelta(read);
                    }
                }

                if (bytesWrittenForAttempt != blobItem.GzSize)
                {
                    throw new UpdateVerificationException(
                        $"Blob '{blobItem.Blob}' size mismatch: expected {blobItem.GzSize} bytes, got {bytesWrittenForAttempt}.");
                }

                string actualGzHash = BytesToLowerHex(hasher.GetHashAndReset());
                if (!FixedTimeHexEquals(actualGzHash, blobItem.GzSha256))
                {
                    throw new UpdateVerificationException(
                        $"Blob '{blobItem.Blob}' gzSha256 mismatch: expected {blobItem.GzSha256}, got {actualGzHash}.");
                }

                MoveFileOverwrite(partPath, finalBlobPath);
            }
            catch
            {
                TryDeleteFile(partPath);
                throw;
            }
        }

        private static void DecompressAndVerifyRawFile(
            string verifiedBlobPath,
            string stagedOutputPath,
            UpdateManifestFile entry,
            CancellationToken cancellationToken)
        {
            string? parentDir = Path.GetDirectoryName(stagedOutputPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            // Fast skip if already decompressed and verified in stagingRootDir
            if (File.Exists(stagedOutputPath))
            {
                try
                {
                    var fi = new FileInfo(stagedOutputPath);
                    if (fi.Exists && fi.Length == entry.Size)
                    {
                        string existingSha = ComputeFileSha256LowerHex(stagedOutputPath);
                        if (FixedTimeHexEquals(existingSha, entry.Sha256))
                        {
                            return;
                        }
                    }
                }
                catch
                {
                    // Re-extract cleanly
                }
            }

            string tmpOut = stagedOutputPath + ".part_" + Guid.NewGuid().ToString("N");
            try
            {
                long totalRawWritten = 0;
                using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

                using (var gzFileStream = new FileStream(verifiedBlobPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
                using (var gzip = new GZipStream(gzFileStream, CompressionMode.Decompress))
                using (var rawOut = new FileStream(tmpOut, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
                {
                    byte[] buffer = new byte[65536];
                    while (true)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        int read = gzip.Read(buffer, 0, buffer.Length);
                        if (read <= 0)
                        {
                            break;
                        }

                        totalRawWritten += read;
                        if (totalRawWritten > entry.Size)
                        {
                            throw new UpdateVerificationException(
                                $"Decompressed file '{entry.Path}' exceeded expected size ({entry.Size} bytes).");
                        }

                        hasher.AppendData(buffer, 0, read);
                        rawOut.Write(buffer, 0, read);
                    }
                }

                if (totalRawWritten != entry.Size)
                {
                    throw new UpdateVerificationException(
                        $"Decompressed file '{entry.Path}' size mismatch: expected {entry.Size} bytes, got {totalRawWritten}.");
                }

                string actualRawSha = BytesToLowerHex(hasher.GetHashAndReset());
                if (!FixedTimeHexEquals(actualRawSha, entry.Sha256))
                {
                    throw new UpdateVerificationException(
                        $"Decompressed file '{entry.Path}' rawSha256 mismatch: expected {entry.Sha256}, got {actualRawSha}.");
                }

                MoveFileOverwrite(tmpOut, stagedOutputPath);
            }
            catch
            {
                TryDeleteFile(tmpOut);
                throw;
            }
        }

        private async Task<byte[]> DownloadSmallBytesNoCacheAsync(
            string url,
            int maxBytes,
            CancellationToken cancellationToken)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.CacheControl = new CacheControlHeaderValue
            {
                NoCache = true,
                NoStore = true,
                MustRevalidate = true,
            };
            req.Headers.Pragma.ParseAdd("no-cache");

            using var resp = await _httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                throw new UpdateVerificationException(
                    $"HTTP {(int) resp.StatusCode} ({resp.ReasonPhrase}) while fetching '{url}'.");
            }

            using var stream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var ms = new MemoryStream();
            byte[] buffer = new byte[16384];
            int total = 0;

            while (true)
            {
                int read = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                if (read <= 0)
                {
                    break;
                }

                total += read;
                if (total > maxBytes)
                {
                    throw new UpdateVerificationException($"Response from '{url}' exceeded maximum metadata size ({maxBytes} bytes).");
                }

                ms.Write(buffer, 0, read);
            }

            return ms.ToArray();
        }

        private static void ValidateVersionManifestEntries(
            UpdateVersionManifest manifest,
            string fullInstallRoot,
            string? pointerBlobBaseUrl,
            out string effectiveBlobBaseUrl)
        {
            string rawBase = !string.IsNullOrWhiteSpace(manifest.BlobBaseUrl)
                ? manifest.BlobBaseUrl
                : pointerBlobBaseUrl ?? string.Empty;

            effectiveBlobBaseUrl = rawBase.Trim().TrimEnd('/');
            if (string.IsNullOrEmpty(effectiveBlobBaseUrl) ||
                (!effectiveBlobBaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                 !effectiveBlobBaseUrl.StartsWith("http://127.0.0.1:", StringComparison.OrdinalIgnoreCase) &&
                 !effectiveBlobBaseUrl.StartsWith("http://localhost:", StringComparison.OrdinalIgnoreCase)))
            {
                throw new UpdateVerificationException($"Invalid or non-HTTPS blobBaseUrl: '{rawBase}'");
            }

            if (manifest.Files == null)
            {
                throw new UpdateVerificationException("Manifest files list is null.");
            }

            if (manifest.FileCount != manifest.Files.Count)
            {
                throw new UpdateVerificationException(
                    $"Manifest fileCount ({manifest.FileCount}) does not match files.Count ({manifest.Files.Count}).");
            }

            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long sumRaw = 0;
            long sumGz = 0;

            for (int i = 0; i < manifest.Files.Count; i++)
            {
                UpdateManifestFile f = manifest.Files[i];
                if (f == null)
                {
                    throw new UpdateVerificationException($"Manifest files[{i}] is null.");
                }

                string cleanRel = ValidateRelativeInstallPath(f.Path);
                f.Path = cleanRel;
                _ = ResolveSafeInstallPath(fullInstallRoot, cleanRel);

                if (!seenPaths.Add(cleanRel))
                {
                    throw new UpdateVerificationException($"Duplicate file path in manifest: '{cleanRel}'");
                }

                f.Sha256 = NormalizeAndValidateSha256Hex(f.Sha256, $"files[{i}].sha256");
                f.GzSha256 = NormalizeAndValidateSha256Hex(f.GzSha256, $"files[{i}].gzSha256");

                if (f.Size < 0)
                {
                    throw new UpdateVerificationException($"Negative file size for '{cleanRel}'.");
                }
                if (f.GzSize <= 0)
                {
                    throw new UpdateVerificationException($"Non-positive gzSize for '{cleanRel}'.");
                }

                f.Blob = ValidateSingleBlobFileName(f.Blob);
                string expectedBlobName = f.Sha256 + ".gz";
                if (!string.Equals(f.Blob, expectedBlobName, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UpdateVerificationException(
                        $"Blob name '{f.Blob}' does not match expected content-addressed name '{expectedBlobName}'.");
                }

                sumRaw += f.Size;
                sumGz += f.GzSize;
            }

            if (manifest.TotalRawBytes != sumRaw)
            {
                throw new UpdateVerificationException(
                    $"Manifest totalRawBytes ({manifest.TotalRawBytes}) does not match sum of file sizes ({sumRaw}).");
            }

            if (manifest.TotalGzipBytes != sumGz)
            {
                throw new UpdateVerificationException(
                    $"Manifest totalGzipBytes ({manifest.TotalGzipBytes}) does not match sum of file gzSizes ({sumGz}).");
            }
        }

        private static List<string> ComputeObsoleteTrackedFiles(string fullInstallRoot, HashSet<string> targetPathSet)
        {
            var obsolete = new List<string>();
            string installedManifestPath = Path.Combine(fullInstallRoot, InstalledManifestFileName);
            if (!File.Exists(installedManifestPath))
            {
                return obsolete;
            }

            try
            {
                string json = File.ReadAllText(installedManifestPath, Encoding.UTF8);
                var prev = JsonConvert.DeserializeObject<InstalledManifestRecord>(json);
                if (prev?.Files == null)
                {
                    return obsolete;
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < prev.Files.Count; i++)
                {
                    string? rawRel = prev.Files[i]?.Path;
                    if (string.IsNullOrWhiteSpace(rawRel))
                    {
                        continue;
                    }

                    string cleanRel;
                    try
                    {
                        cleanRel = ValidateRelativeInstallPath(rawRel!);
                        _ = ResolveSafeInstallPath(fullInstallRoot, cleanRel);
                    }
                    catch
                    {
                        continue;
                    }

                    if (!targetPathSet.Contains(cleanRel) && seen.Add(cleanRel))
                    {
                        string diskPath = ResolveSafeInstallPath(fullInstallRoot, cleanRel);
                        if (File.Exists(diskPath))
                        {
                            obsolete.Add(cleanRel);
                        }
                    }
                }
            }
            catch
            {
                // Corrupt installed-manifest.json: safely prune zero files rather than guessing
                obsolete.Clear();
            }

            return obsolete;
        }

        public static bool CheckInstallRootWritable(string installRoot, out string? errorReason)
        {
            errorReason = null;
            if (string.IsNullOrWhiteSpace(installRoot) || !Directory.Exists(installRoot))
            {
                errorReason = "FretShift installation folder could not be found.";
                return false;
            }

            string probePath = Path.Combine(installRoot, $".fretshift_write_probe_{Guid.NewGuid():N}.tmp");
            try
            {
                using (var fs = new FileStream(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    fs.WriteByte(0x46);
                    fs.Flush();
                }
                File.Delete(probePath);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                errorReason = "FretShift is installed in a protected read-only folder. Use Open Download Page to update manually, or move FretShift to a writable user folder.";
                return false;
            }
            catch (IOException)
            {
                errorReason = "FretShift installation folder is read-only. Use Open Download Page to download the update package.";
                return false;
            }
            catch (Exception ex)
            {
                errorReason = $"FretShift installation folder is not writable ({ex.Message}).";
                return false;
            }
            finally
            {
                TryDeleteFile(probePath);
            }
        }

        public static string ValidateRelativeInstallPath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                throw new UpdateVerificationException("Relative file path must not be empty.");
            }

            if (rawPath.IndexOf('\0') >= 0 || rawPath.IndexOf(':') >= 0 || rawPath.IndexOf('\\') >= 0)
            {
                throw new UpdateVerificationException($"Unsafe character in relative file path: '{rawPath}'");
            }

            string trimmed = rawPath.Trim();
            if (trimmed.StartsWith("/", StringComparison.Ordinal) || trimmed.EndsWith("/", StringComparison.Ordinal))
            {
                throw new UpdateVerificationException($"Leading or trailing slash in relative file path: '{rawPath}'");
            }

            string[] segments = trimmed.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                string seg = segments[i];
                if (seg.Length == 0 || seg == "." || seg == "..")
                {
                    throw new UpdateVerificationException($"Path traversal segment in relative file path: '{rawPath}'");
                }

                if (i == 0 && string.Equals(seg, StagingFolderName, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UpdateVerificationException($"Manifest path cannot target reserved folder '{StagingFolderName}'.");
                }
            }

            if (segments.Length == 1 && ProtectedRootFileNames.Contains(segments[0]))
            {
                throw new UpdateVerificationException($"Manifest path cannot target reserved state file '{rawPath}'.");
            }

            return trimmed;
        }

        public static string ResolveSafeInstallPath(string installRoot, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(installRoot))
            {
                throw new UpdateVerificationException("Install root must not be empty.");
            }

            string validRel = ValidateRelativeInstallPath(relativePath);
            return ResolveSafePathInside(installRoot, validRel);
        }

        public static string ResolveSafePathInside(string baseDir, string verifiedRelativePath)
        {
            string fullBase = EnsureTrailingSeparator(Path.GetFullPath(baseDir));
            string osRel = verifiedRelativePath.Replace('/', Path.DirectorySeparatorChar);
            string fullTarget = Path.GetFullPath(Path.Combine(fullBase, osRel));

            if (!fullTarget.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase) ||
                fullTarget.Length <= fullBase.Length)
            {
                throw new UpdateVerificationException($"Resolved path escapes root directory: '{verifiedRelativePath}'");
            }

            return fullTarget;
        }

        private static string ValidateSingleBlobFileName(string? rawBlob)
        {
            if (string.IsNullOrWhiteSpace(rawBlob))
            {
                throw new UpdateVerificationException("Blob filename must not be empty.");
            }

            string trimmed = rawBlob!.Trim();
            if (trimmed.IndexOf('/') >= 0 || trimmed.IndexOf('\\') >= 0 || trimmed.IndexOf(':') >= 0 ||
                trimmed.IndexOf("..", StringComparison.Ordinal) >= 0 || !trimmed.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            {
                throw new UpdateVerificationException($"Invalid blob filename: '{rawBlob}'");
            }

            return trimmed.ToLowerInvariant();
        }

        private static string ResolveSafeSingleFileNamePath(string baseDir, string rawBlobName)
        {
            string validName = ValidateSingleBlobFileName(rawBlobName);
            return ResolveSafePathInside(baseDir, validName);
        }

        public static string NormalizeAndValidateSha256Hex(string? rawHex, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(rawHex))
            {
                throw new UpdateVerificationException($"Missing SHA-256 digest in {fieldName}.");
            }

            string clean = rawHex!.Trim().ToLowerInvariant();
            if (clean.Length != 64)
            {
                throw new UpdateVerificationException($"Invalid SHA-256 digest length ({clean.Length}) in {fieldName}.");
            }

            for (int i = 0; i < 64; i++)
            {
                char ch = clean[i];
                bool isHex = (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f');
                if (!isHex)
                {
                    throw new UpdateVerificationException($"Invalid hex character in {fieldName}.");
                }
            }

            return clean;
        }

        public static string ComputeSha256LowerHex(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BytesToLowerHex(sha.ComputeHash(bytes));
        }

        public static string ComputeFileSha256LowerHex(string filePath)
        {
            using var sha = SHA256.Create();
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536);
            return BytesToLowerHex(sha.ComputeHash(fs));
        }

        public static string BytesToLowerHex(byte[] bytes)
        {
            char[] chars = new char[bytes.Length * 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                byte b = bytes[i];
                chars[i * 2] = LowerHexChars[b >> 4];
                chars[i * 2 + 1] = LowerHexChars[b & 0x0F];
            }
            return new string(chars);
        }

        private static bool FixedTimeHexEquals(string aLower, string bLower)
        {
            if (aLower.Length != bLower.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < aLower.Length; i++)
            {
                char ca = char.ToLowerInvariant(aLower[i]);
                char cb = char.ToLowerInvariant(bLower[i]);
                diff |= ca ^ cb;
            }
            return diff == 0;
        }

        public static string SanitizeBrowserUrl(string? candidateUrl, string fallbackUrl = DefaultFallbackReleasesUrl)
        {
            if (!string.IsNullOrWhiteSpace(candidateUrl))
            {
                string trimmed = candidateUrl!.Trim();
                if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) &&
                    string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                {
                    return uri.AbsoluteUri;
                }
            }

            return fallbackUrl;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024)
            {
                return $"{bytes} B";
            }
            if (bytes < 1024 * 1024)
            {
                return $"{bytes / 1024.0:0.0} KB";
            }
            if (bytes < 1024L * 1024L * 1024L)
            {
                return $"{bytes / (1024.0 * 1024.0):0.0} MB";
            }
            return $"{bytes / (1024.0 * 1024.0 * 1024.0):0.00} GB";
        }

        private static string FormatMegabytes(long bytes)
        {
            return $"{bytes / (1024.0 * 1024.0):0.0} MB";
        }

        private static string DecodeUtf8StripBom(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            }
            return Encoding.UTF8.GetString(bytes);
        }

        private static string EnsureTrailingSeparator(string fullPath)
        {
            if (fullPath.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ||
                fullPath.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            {
                return fullPath;
            }
            return fullPath + Path.DirectorySeparatorChar;
        }

        private static void MoveFileOverwrite(string sourcePath, string destinationPath)
        {
            File.Copy(sourcePath, destinationPath, overwrite: true);
            TryDeleteFile(sourcePath);
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Best-effort cleanup
            }
        }
    }
}
