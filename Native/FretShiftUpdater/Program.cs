#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace FretShiftUpdater
{
    internal sealed class StagedFileItem
    {
        public string RelativePath = string.Empty;
        public string Sha256 = string.Empty;
        public long Size;
    }

    internal sealed class ApplyPlanData
    {
        public int SchemaVersion;
        public int ParentPid;
        public int WaitTimeoutMs = 20000;
        public int LockRetryTimeoutMs = 4000;
        public string FromVersion = string.Empty;
        public string TargetVersion = string.Empty;
        public string GitCommit = string.Empty;
        public string InstallRoot = string.Empty;
        public string StagingVersionDir = string.Empty;
        public string StagingRootDir = string.Empty;
        public string BackupDir = string.Empty;
        public string RelaunchExeRelativePath = "YARG.exe";
        public string GithubReleaseUrl = string.Empty;
        public List<string> RelaunchArgs = new List<string>();
        public List<StagedFileItem> StagedFiles = new List<StagedFileItem>();
        public List<string> ObsoleteFiles = new List<string>();
        public List<StagedFileItem> AllTargetFiles = new List<StagedFileItem>();
    }

    internal sealed class BackupEntry
    {
        public string RelativePath = string.Empty;
        public string InstallFullPath = string.Empty;
        public string BackupFullPath = string.Empty;
        public bool ExistedBefore;
        public bool AttemptedMutation;
    }

    internal static class Program
    {
        private const uint SYNCHRONIZE = 0x00100000;
        private const uint WAIT_OBJECT_0 = 0x00000000;
        private const uint WAIT_TIMEOUT = 0x00000102;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private static readonly HashSet<string> ProtectedRootFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "installed-manifest.json",
            "update-completed.json",
            "update-failed.json",
        };

        public static int Main(string[] args)
        {
            string? planPath = null;
            bool headless = false;
            bool noRelaunch = false;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--apply-plan", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    planPath = args[++i];
                }
                else if (string.Equals(a, "--headless", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase))
                {
                    headless = true;
                }
                else if (string.Equals(a, "--no-relaunch", StringComparison.OrdinalIgnoreCase))
                {
                    noRelaunch = true;
                }
            }

            if (string.IsNullOrWhiteSpace(planPath) || !File.Exists(planPath))
            {
                return 3;
            }

            ApplyPlanData plan;
            try
            {
                plan = LoadAndValidatePlan(planPath);
            }
            catch
            {
                return 4;
            }

            using var ui = new StageNoirProgressWindow(plan.TargetVersion, headless);

            // 1. Wait for parent FretShift/YARG PID to exit cleanly without touching live files
            ui.Report("Waiting for FretShift to close...", 0.06);
            if (!WaitForParentExit(plan.ParentPid, plan.WaitTimeoutMs, ui))
            {
                ui.Report("Timed out waiting for FretShift to close.", 1.0, isError: true);
                TryWriteUpdateFailedMarker(
                    plan.InstallRoot,
                    plan.TargetVersion,
                    "Timed out waiting for FretShift to close before applying update. No files were changed.",
                    rolledBack: false,
                    plan.GithubReleaseUrl);
                if (!headless)
                {
                    Thread.Sleep(1200);
                }
                return 2;
            }

            // 2. Verify every staged file in stagingRootDir before mutating installRoot
            ui.Report("Verifying staged package integrity...", 0.14);
            try
            {
                VerifyStagedFiles(plan);
            }
            catch (Exception ex)
            {
                ui.Report("Verification failed - aborting safely.", 1.0, isError: true);
                TryWriteUpdateFailedMarker(
                    plan.InstallRoot,
                    plan.TargetVersion,
                    $"Staged file verification failed before install: {ex.Message}",
                    rolledBack: false,
                    plan.GithubReleaseUrl);
                if (!noRelaunch)
                {
                    TryRelaunchTarget(plan);
                }
                return 5;
            }

            // 3. Load previously tracked files from installed-manifest.json so pruning ONLY ever deletes tracked files
            HashSet<string> previouslyTrackedPaths = LoadPreviouslyTrackedPaths(plan.InstallRoot);
            HashSet<string> newTargetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in plan.AllTargetFiles)
            {
                newTargetPaths.Add(item.RelativePath);
            }
            foreach (var item in plan.StagedFiles)
            {
                newTargetPaths.Add(item.RelativePath);
            }

            List<string> verifiedObsoletePaths = new List<string>();
            foreach (string rel in plan.ObsoleteFiles)
            {
                if (previouslyTrackedPaths.Contains(rel) && !newTargetPaths.Contains(rel))
                {
                    verifiedObsoletePaths.Add(rel);
                }
            }

            // 4. Backup + Swap + Prune with full automatic rollback on any exception
            var backups = new List<BackupEntry>();
            var backupMap = new Dictionary<string, BackupEntry>(StringComparer.OrdinalIgnoreCase);
            var createdDirs = new List<string>();

            try
            {
                Directory.CreateDirectory(plan.BackupDir);

                // 4a. Back up every file about to be replaced or pruned
                ui.Report("Creating rollback snapshot...", 0.22);
                foreach (var staged in plan.StagedFiles)
                {
                    RecordAndCopyBackup(plan, staged.RelativePath, backups, backupMap);
                }
                foreach (string obsoleteRel in verifiedObsoletePaths)
                {
                    RecordAndCopyBackup(plan, obsoleteRel, backups, backupMap);
                }

                // 4b. Move/copy every verified staged file into installRoot
                int totalOps = Math.Max(1, plan.StagedFiles.Count + verifiedObsoletePaths.Count);
                int doneOps = 0;

                foreach (var staged in plan.StagedFiles)
                {
                    string srcPath = ResolveSafePathInside(plan.StagingRootDir, staged.RelativePath);
                    string dstPath = ResolveSafeInstallPath(plan.InstallRoot, staged.RelativePath);

                    EnsureParentDirectories(plan.InstallRoot, dstPath, createdDirs);

                    doneOps++;
                    double frac = 0.25 + 0.65 * ((double) doneOps / totalOps);
                    ui.Report($"Applying {plan.StagedFiles.Count} updated file{(plan.StagedFiles.Count == 1 ? "" : "s")} ({doneOps}/{plan.StagedFiles.Count})...", frac);

                    if (backupMap.TryGetValue(staged.RelativePath, out BackupEntry? be))
                    {
                        be.AttemptedMutation = true;
                    }
                    ReplaceFileWithRetry(srcPath, dstPath, plan.LockRetryTimeoutMs);
                }

                // 4c. Prune ONLY verified obsolete tracked files
                foreach (string obsoleteRel in verifiedObsoletePaths)
                {
                    string obsoleteFull = ResolveSafeInstallPath(plan.InstallRoot, obsoleteRel);
                    doneOps++;
                    double frac = 0.25 + 0.65 * ((double) doneOps / totalOps);
                    ui.Report("Cleaning up obsolete files...", frac);

                    if (backupMap.TryGetValue(obsoleteRel, out BackupEntry? be))
                    {
                        be.AttemptedMutation = true;
                    }
                    DeleteFileWithRetry(obsoleteFull, plan.LockRetryTimeoutMs);
                    TryPruneEmptyParentDirs(plan.InstallRoot, Path.GetDirectoryName(obsoleteFull));
                }

                // 4d. Write updated installed-manifest.json & update-completed.json atomically
                ui.Report("Finalizing update manifest...", 0.94);
                WriteInstalledManifestAtomic(plan);
                WriteUpdateCompletedMarkerAtomic(plan, plan.StagedFiles.Count, verifiedObsoletePaths.Count);
                TryDeleteIfExists(Path.Combine(plan.InstallRoot, "update-failed.json"));
            }
            catch (Exception ex)
            {
                ui.Report("Error during apply - rolling back cleanly...", 0.96, isError: true);
                bool rolledBackOk = RollbackAll(plan, backups, createdDirs);
                TryWriteUpdateFailedMarker(
                    plan.InstallRoot,
                    plan.TargetVersion,
                    ex.Message,
                    rolledBack: rolledBackOk,
                    plan.GithubReleaseUrl);

                TryCleanupStagingDirectory(plan.InstallRoot);

                if (!headless)
                {
                    Thread.Sleep(600);
                }

                if (!noRelaunch)
                {
                    TryRelaunchTarget(plan);
                }

                return 1;
            }

            // 5. Clean up _update_staging and relaunch FretShift
            ui.Report("Relaunching FretShift...", 1.0);
            TryCleanupStagingDirectory(plan.InstallRoot);

            if (!headless)
            {
                Thread.Sleep(160);
            }

            if (!noRelaunch)
            {
                TryRelaunchTarget(plan);
            }

            return 0;
        }

        private static bool WaitForParentExit(int parentPid, int timeoutMs, StageNoirProgressWindow ui)
        {
            if (parentPid <= 0 || parentPid == Environment.ProcessId)
            {
                return true;
            }

            int boundedTimeout = timeoutMs <= 0 ? 20000 : timeoutMs;
            var sw = Stopwatch.StartNew();

            IntPtr hProc = OpenProcess(SYNCHRONIZE, false, (uint) parentPid);
            if (hProc != IntPtr.Zero)
            {
                try
                {
                    while (sw.ElapsedMilliseconds < boundedTimeout)
                    {
                        uint res = WaitForSingleObject(hProc, 100);
                        if (res == WAIT_OBJECT_0)
                        {
                            return true;
                        }
                        if (res != WAIT_TIMEOUT)
                        {
                            // Process handle closed or no longer waitable; double-check via managed Process lookup
                            break;
                        }
                        double waitRatio = Math.Min(0.12, 0.04 + 0.08 * (sw.ElapsedMilliseconds / (double) boundedTimeout));
                        ui.Report("Waiting for FretShift to close...", waitRatio);
                    }

                    uint finalCheck = WaitForSingleObject(hProc, 0);
                    if (finalCheck == WAIT_OBJECT_0)
                    {
                        return true;
                    }
                }
                finally
                {
                    CloseHandle(hProc);
                }
            }

            // Fallback poll if SYNCHRONIZE handle could not be opened
            while (sw.ElapsedMilliseconds < boundedTimeout)
            {
                try
                {
                    using var p = Process.GetProcessById(parentPid);
                    if (p.HasExited)
                    {
                        return true;
                    }
                }
                catch (ArgumentException)
                {
                    return true;
                }
                catch (InvalidOperationException)
                {
                    return true;
                }

                Thread.Sleep(100);
            }

            try
            {
                using var p = Process.GetProcessById(parentPid);
                return p.HasExited;
            }
            catch
            {
                return true;
            }
        }

        private static ReadOnlyMemory<byte> StripUtf8Bom(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return new ReadOnlyMemory<byte>(bytes, 3, bytes.Length - 3);
            }
            return bytes;
        }

        private static ApplyPlanData LoadAndValidatePlan(string planPath)
        {
            byte[] bytes = File.ReadAllBytes(planPath);
            using var doc = JsonDocument.Parse(StripUtf8Bom(bytes));
            JsonElement root = doc.RootElement;

            var plan = new ApplyPlanData
            {
                SchemaVersion = GetInt(root, "schemaVersion", 1),
                ParentPid = GetInt(root, "parentPid", 0),
                WaitTimeoutMs = GetInt(root, "waitTimeoutMs", 20000),
                LockRetryTimeoutMs = GetInt(root, "lockRetryTimeoutMs", 4000),
                FromVersion = GetString(root, "fromVersion"),
                TargetVersion = GetString(root, "targetVersion"),
                GitCommit = GetString(root, "gitCommit"),
                InstallRoot = Path.GetFullPath(GetRequiredString(root, "installRoot")),
                StagingVersionDir = Path.GetFullPath(GetRequiredString(root, "stagingVersionDir")),
                StagingRootDir = Path.GetFullPath(GetRequiredString(root, "stagingRootDir")),
                BackupDir = Path.GetFullPath(GetRequiredString(root, "backupDir")),
                RelaunchExeRelativePath = ValidateRelativeInstallPath(GetString(root, "relaunchExeRelativePath", "YARG.exe")),
                GithubReleaseUrl = GetString(root, "githubReleaseUrl"),
            };

            if (plan.SchemaVersion != 1)
            {
                throw new InvalidDataException($"Unsupported apply-plan schemaVersion: {plan.SchemaVersion}");
            }

            if (!Directory.Exists(plan.InstallRoot))
            {
                throw new DirectoryNotFoundException($"Install root not found: {plan.InstallRoot}");
            }

            string expectedStagingParent = EnsureTrailingSeparator(Path.Combine(plan.InstallRoot, "_update_staging"));
            if (!plan.StagingVersionDir.StartsWith(expectedStagingParent, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Staging directory must reside inside <installRoot>\\_update_staging.");
            }

            string stagingVerPrefix = EnsureTrailingSeparator(plan.StagingVersionDir);
            if (!plan.StagingRootDir.StartsWith(stagingVerPrefix, StringComparison.OrdinalIgnoreCase) ||
                !plan.BackupDir.StartsWith(stagingVerPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("Staging root and backup directories must reside inside stagingVersionDir.");
            }

            // Validate relaunch exe stays inside installRoot
            _ = ResolveSafeInstallPath(plan.InstallRoot, plan.RelaunchExeRelativePath);

            if (root.TryGetProperty("relaunchArgs", out JsonElement argsEl) && argsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in argsEl.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        string? val = item.GetString();
                        if (!string.IsNullOrEmpty(val))
                        {
                            plan.RelaunchArgs.Add(val);
                        }
                    }
                }
            }

            if (root.TryGetProperty("stagedFiles", out JsonElement stagedEl) && stagedEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in stagedEl.EnumerateArray())
                {
                    string rel = ValidateRelativeInstallPath(GetRequiredString(item, "path"));
                    _ = ResolveSafeInstallPath(plan.InstallRoot, rel);
                    _ = ResolveSafePathInside(plan.StagingRootDir, rel);
                    plan.StagedFiles.Add(new StagedFileItem
                    {
                        RelativePath = rel,
                        Sha256 = GetRequiredString(item, "sha256").Trim().ToLowerInvariant(),
                        Size = GetLong(item, "size", 0),
                    });
                }
            }

            if (root.TryGetProperty("obsoleteFiles", out JsonElement obsEl) && obsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in obsEl.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        string rel = ValidateRelativeInstallPath(item.GetString() ?? string.Empty);
                        _ = ResolveSafeInstallPath(plan.InstallRoot, rel);
                        plan.ObsoleteFiles.Add(rel);
                    }
                }
            }

            if (root.TryGetProperty("allTargetFiles", out JsonElement allEl) && allEl.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in allEl.EnumerateArray())
                {
                    string rel = ValidateRelativeInstallPath(GetRequiredString(item, "path"));
                    _ = ResolveSafeInstallPath(plan.InstallRoot, rel);
                    plan.AllTargetFiles.Add(new StagedFileItem
                    {
                        RelativePath = rel,
                        Sha256 = GetRequiredString(item, "sha256").Trim().ToLowerInvariant(),
                        Size = GetLong(item, "size", 0),
                    });
                }
            }

            return plan;
        }

        private static void VerifyStagedFiles(ApplyPlanData plan)
        {
            foreach (var item in plan.StagedFiles)
            {
                string stagedFullPath = ResolveSafePathInside(plan.StagingRootDir, item.RelativePath);
                var fi = new FileInfo(stagedFullPath);
                if (!fi.Exists)
                {
                    throw new FileNotFoundException($"Missing staged file: {item.RelativePath}");
                }
                if (fi.Length != item.Size)
                {
                    throw new InvalidDataException($"Staged size mismatch for {item.RelativePath}: expected {item.Size}, got {fi.Length}");
                }

                string actualHash = ComputeFileSha256Hex(stagedFullPath);
                if (!string.Equals(actualHash, item.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Staged SHA-256 mismatch for {item.RelativePath}");
                }
            }
        }

        private static string ComputeFileSha256Hex(string filePath)
        {
            using var sha = SHA256.Create();
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536);
            byte[] hash = sha.ComputeHash(fs);
            var sb = new StringBuilder(64);
            for (int i = 0; i < hash.Length; i++)
            {
                sb.Append(hash[i].ToString("x2"));
            }
            return sb.ToString();
        }

        private static HashSet<string> LoadPreviouslyTrackedPaths(string installRoot)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string manifestPath = Path.Combine(installRoot, "installed-manifest.json");
            if (!File.Exists(manifestPath))
            {
                return set;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(manifestPath);
                using var doc = JsonDocument.Parse(StripUtf8Bom(bytes));
                if (doc.RootElement.TryGetProperty("files", out JsonElement filesEl) && filesEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in filesEl.EnumerateArray())
                    {
                        string? p = null;
                        if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("path", out JsonElement pEl))
                        {
                            p = pEl.GetString();
                        }
                        else if (item.ValueKind == JsonValueKind.String)
                        {
                            p = item.GetString();
                        }

                        if (!string.IsNullOrWhiteSpace(p))
                        {
                            try
                            {
                                string validRel = ValidateRelativeInstallPath(p);
                                _ = ResolveSafeInstallPath(installRoot, validRel);
                                set.Add(validRel);
                            }
                            catch
                            {
                                // Ignore malformed entry
                            }
                        }
                    }
                }
            }
            catch
            {
                // Corrupt or unreadable previous manifest: return empty set so zero files are pruned
                set.Clear();
            }

            return set;
        }

        private static void RecordAndCopyBackup(
            ApplyPlanData plan,
            string relativePath,
            List<BackupEntry> backups,
            Dictionary<string, BackupEntry> backupMap)
        {
            if (backupMap.ContainsKey(relativePath))
            {
                return;
            }

            string installFull = ResolveSafeInstallPath(plan.InstallRoot, relativePath);
            string backupFull = ResolveSafePathInside(plan.BackupDir, relativePath);
            bool existed = File.Exists(installFull);

            if (existed)
            {
                string? backupParent = Path.GetDirectoryName(backupFull);
                if (!string.IsNullOrEmpty(backupParent))
                {
                    Directory.CreateDirectory(backupParent);
                }

                CopyFileWithRetry(installFull, backupFull, plan.LockRetryTimeoutMs);
            }

            var entry = new BackupEntry
            {
                RelativePath = relativePath,
                InstallFullPath = installFull,
                BackupFullPath = backupFull,
                ExistedBefore = existed,
                AttemptedMutation = false,
            };
            backups.Add(entry);
            backupMap.Add(relativePath, entry);
        }

        private static void EnsureParentDirectories(string installRoot, string targetFilePath, List<string> createdDirs)
        {
            string rootNorm = Path.GetFullPath(installRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string? dir = Path.GetDirectoryName(targetFilePath);
            if (string.IsNullOrEmpty(dir))
            {
                return;
            }

            var toCreate = new Stack<string>();
            string? cur = Path.GetFullPath(dir);
            while (!string.IsNullOrEmpty(cur) &&
                   !string.Equals(cur.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), rootNorm, StringComparison.OrdinalIgnoreCase) &&
                   !Directory.Exists(cur))
            {
                toCreate.Push(cur);
                cur = Path.GetDirectoryName(cur);
            }

            while (toCreate.Count > 0)
            {
                string next = toCreate.Pop();
                Directory.CreateDirectory(next);
                createdDirs.Add(next);
            }
        }

        private static void CopyFileWithRetry(string src, string dst, int timeoutMs)
        {
            ExecuteIoWithRetry(timeoutMs, () =>
            {
                File.Copy(src, dst, overwrite: true);
            });
        }

        private static void ReplaceFileWithRetry(string stagedSrc, string installDst, int timeoutMs)
        {
            ExecuteIoWithRetry(timeoutMs, () =>
            {
                ClearReadOnlyIfPresent(installDst);
                File.Copy(stagedSrc, installDst, overwrite: true);
            });
        }

        private static void DeleteFileWithRetry(string path, int timeoutMs)
        {
            ExecuteIoWithRetry(timeoutMs, () =>
            {
                if (!File.Exists(path))
                {
                    return;
                }
                ClearReadOnlyIfPresent(path);
                File.Delete(path);
            });
        }

        private static void ClearReadOnlyIfPresent(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            FileAttributes attrs = File.GetAttributes(path);
            if ((attrs & FileAttributes.ReadOnly) != 0)
            {
                File.SetAttributes(path, attrs & ~FileAttributes.ReadOnly);
            }
        }

        private static void ExecuteIoWithRetry(int timeoutMs, Action action)
        {
            int maxMs = Math.Max(150, timeoutMs);
            var sw = Stopwatch.StartNew();
            int delay = 50;

            while (true)
            {
                try
                {
                    action();
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (sw.ElapsedMilliseconds >= maxMs)
                    {
                        throw;
                    }
                    Thread.Sleep(delay);
                    delay = Math.Min(400, delay + 75);
                }
            }
        }

        private static bool FilesMatchBackup(string backupFullPath, string installFullPath)
        {
            try
            {
                var fiA = new FileInfo(backupFullPath);
                var fiB = new FileInfo(installFullPath);
                if (!fiA.Exists || !fiB.Exists || fiA.Length != fiB.Length)
                {
                    return false;
                }

                return string.Equals(
                    ComputeFileSha256Hex(backupFullPath),
                    ComputeFileSha256Hex(installFullPath),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static bool RollbackAll(ApplyPlanData plan, List<BackupEntry> backups, List<string> createdDirs)
        {
            bool allOk = true;

            for (int i = backups.Count - 1; i >= 0; i--)
            {
                BackupEntry b = backups[i];
                if (!b.AttemptedMutation)
                {
                    continue;
                }

                try
                {
                    if (b.ExistedBefore)
                    {
                        if (File.Exists(b.BackupFullPath))
                        {
                            // If the failed file was locked before opening for write, its on-disk bytes already match backup!
                            if (FilesMatchBackup(b.BackupFullPath, b.InstallFullPath))
                            {
                                continue;
                            }

                            string? parent = Path.GetDirectoryName(b.InstallFullPath);
                            if (!string.IsNullOrEmpty(parent))
                            {
                                Directory.CreateDirectory(parent);
                            }

                            ExecuteIoWithRetry(Math.Max(1000, plan.LockRetryTimeoutMs), () =>
                            {
                                ClearReadOnlyIfPresent(b.InstallFullPath);
                                File.Copy(b.BackupFullPath, b.InstallFullPath, overwrite: true);
                            });
                        }
                    }
                    else
                    {
                        if (File.Exists(b.InstallFullPath))
                        {
                            DeleteFileWithRetry(b.InstallFullPath, Math.Max(1000, plan.LockRetryTimeoutMs));
                        }
                    }
                }
                catch
                {
                    allOk = false;
                }
            }

            for (int i = createdDirs.Count - 1; i >= 0; i--)
            {
                try
                {
                    string d = createdDirs[i];
                    if (Directory.Exists(d) && Directory.GetFileSystemEntries(d).Length == 0)
                    {
                        Directory.Delete(d, recursive: false);
                    }
                }
                catch
                {
                    // Best-effort empty directory cleanup
                }
            }

            return allOk;
        }

        private static void TryPruneEmptyParentDirs(string installRoot, string? startDir)
        {
            string rootNorm = Path.GetFullPath(installRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string? cur = startDir;

            while (!string.IsNullOrEmpty(cur))
            {
                string curFull = Path.GetFullPath(cur).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.Equals(curFull, rootNorm, StringComparison.OrdinalIgnoreCase) ||
                    !curFull.StartsWith(rootNorm + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                try
                {
                    if (Directory.Exists(curFull) && Directory.GetFileSystemEntries(curFull).Length == 0)
                    {
                        Directory.Delete(curFull, recursive: false);
                        cur = Path.GetDirectoryName(curFull);
                    }
                    else
                    {
                        break;
                    }
                }
                catch
                {
                    break;
                }
            }
        }

        private static void WriteInstalledManifestAtomic(ApplyPlanData plan)
        {
            string dst = Path.Combine(plan.InstallRoot, "installed-manifest.json");
            string tmp = dst + ".tmp";

            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new Utf8JsonWriter(fs, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteNumber("schemaVersion", 1);
                writer.WriteString("version", plan.TargetVersion);
                writer.WriteString("gitCommit", plan.GitCommit);
                writer.WriteString("installedAtUtc", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"));
                writer.WritePropertyName("files");
                writer.WriteStartArray();

                IReadOnlyList<StagedFileItem> filesToWrite = plan.AllTargetFiles.Count > 0
                    ? plan.AllTargetFiles
                    : plan.StagedFiles;

                foreach (var f in filesToWrite)
                {
                    writer.WriteStartObject();
                    writer.WriteString("path", f.RelativePath);
                    writer.WriteString("sha256", f.Sha256);
                    writer.WriteNumber("size", f.Size);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            ExecuteIoWithRetry(plan.LockRetryTimeoutMs, () => File.Move(tmp, dst, overwrite: true));
        }

        private static void WriteUpdateCompletedMarkerAtomic(ApplyPlanData plan, int updatedCount, int prunedCount)
        {
            string dst = Path.Combine(plan.InstallRoot, "update-completed.json");
            string tmp = dst + ".tmp";

            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new Utf8JsonWriter(fs, new JsonWriterOptions { Indented = true }))
            {
                writer.WriteStartObject();
                writer.WriteString("fromVersion", plan.FromVersion);
                writer.WriteString("version", plan.TargetVersion);
                writer.WriteString("completedAtUtc", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"));
                writer.WriteNumber("updatedFileCount", updatedCount);
                writer.WriteNumber("prunedFileCount", prunedCount);
                writer.WriteEndObject();
            }

            ExecuteIoWithRetry(plan.LockRetryTimeoutMs, () => File.Move(tmp, dst, overwrite: true));
        }

        private static void TryWriteUpdateFailedMarker(
            string installRoot,
            string targetVersion,
            string errorMessage,
            bool rolledBack,
            string githubReleaseUrl)
        {
            try
            {
                string dst = Path.Combine(installRoot, "update-failed.json");
                string tmp = dst + ".tmp";

                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var writer = new Utf8JsonWriter(fs, new JsonWriterOptions { Indented = true }))
                {
                    writer.WriteStartObject();
                    writer.WriteString("targetVersion", targetVersion);
                    writer.WriteString("failedAtUtc", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"));
                    writer.WriteString("errorMessage", errorMessage);
                    writer.WriteBoolean("rolledBack", rolledBack);
                    writer.WriteString("githubReleaseUrl", githubReleaseUrl ?? string.Empty);
                    writer.WriteEndObject();
                }

                File.Move(tmp, dst, overwrite: true);
            }
            catch
            {
                // Best-effort marker write
            }
        }

        private static void TryCleanupStagingDirectory(string installRoot)
        {
            string stagingRoot = Path.Combine(installRoot, "_update_staging");
            if (!Directory.Exists(stagingRoot))
            {
                return;
            }

            // First clean up non-runner staging artifacts (blobs, root, backup, apply-plan.json) individually
            // so even when FretShiftUpdater.exe is self-updating from _update_staging\<version>\runner\,
            // all staged payloads and apply-plan.json are purged immediately before exit.
            try
            {
                foreach (string versionDir in Directory.GetDirectories(stagingRoot))
                {
                    TryDeleteIfExists(Path.Combine(versionDir, "apply-plan.json"));
                    TryDeleteIfExists(Path.Combine(versionDir, "apply-plan.json.tmp"));

                    string[] subDirs = { "blobs", "root", "backup" };
                    foreach (string sub in subDirs)
                    {
                        string subPath = Path.Combine(versionDir, sub);
                        for (int a = 0; a < 4; a++)
                        {
                            try
                            {
                                if (Directory.Exists(subPath))
                                {
                                    Directory.Delete(subPath, recursive: true);
                                }
                                break;
                            }
                            catch
                            {
                                Thread.Sleep(50);
                            }
                        }
                    }
                }
            }
            catch
            {
                // Continue to full staging cleanup attempt
            }

            for (int attempt = 0; attempt < 6; attempt++)
            {
                try
                {
                    if (!Directory.Exists(stagingRoot))
                    {
                        return;
                    }
                    Directory.Delete(stagingRoot, recursive: true);
                    return;
                }
                catch
                {
                    Thread.Sleep(80);
                }
            }
        }

        private static void TryDeleteIfExists(string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch
            {
                // Best-effort
            }
        }

        private static void TryRelaunchTarget(ApplyPlanData plan)
        {
            try
            {
                string targetExe = ResolveSafeInstallPath(plan.InstallRoot, plan.RelaunchExeRelativePath);
                if (!File.Exists(targetExe))
                {
                    return;
                }

                var psi = new ProcessStartInfo
                {
                    FileName = targetExe,
                    WorkingDirectory = plan.InstallRoot,
                    UseShellExecute = false,
                };

                foreach (string arg in plan.RelaunchArgs)
                {
                    psi.ArgumentList.Add(arg);
                }

                Process.Start(psi);
            }
            catch
            {
                // Never crash on relaunch attempt
            }
        }

        internal static string ValidateRelativeInstallPath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
            {
                throw new InvalidDataException("Empty relative file path.");
            }

            if (rawPath.IndexOf('\0') >= 0 || rawPath.IndexOf(':') >= 0 || rawPath.IndexOf('\\') >= 0)
            {
                throw new InvalidDataException($"Disallowed characters in relative path: '{rawPath}'");
            }

            string trimmed = rawPath.Trim();
            if (trimmed.StartsWith("/", StringComparison.Ordinal) || trimmed.EndsWith("/", StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Leading or trailing slash in relative path: '{rawPath}'");
            }

            string[] segments = trimmed.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                string seg = segments[i];
                if (seg.Length == 0 || seg == "." || seg == "..")
                {
                    throw new InvalidDataException($"Unsafe path segment in '{rawPath}'");
                }

                if (i == 0 && string.Equals(seg, "_update_staging", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("Manifest path cannot target _update_staging.");
                }
            }

            if (segments.Length == 1 && ProtectedRootFileNames.Contains(segments[0]))
            {
                throw new InvalidDataException($"Manifest path cannot target updater state file '{rawPath}'.");
            }

            return trimmed;
        }

        internal static string ResolveSafeInstallPath(string installRoot, string relativePath)
        {
            string validRel = ValidateRelativeInstallPath(relativePath);
            return ResolveSafePathInside(installRoot, validRel);
        }

        internal static string ResolveSafePathInside(string baseDir, string verifiedRelativePath)
        {
            string fullBase = EnsureTrailingSeparator(Path.GetFullPath(baseDir));
            string osRel = verifiedRelativePath.Replace('/', Path.DirectorySeparatorChar);
            string combined = Path.GetFullPath(Path.Combine(fullBase, osRel));

            if (!combined.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase) ||
                combined.Length <= fullBase.Length)
            {
                throw new InvalidDataException($"Path escapes root directory: '{verifiedRelativePath}'");
            }

            return combined;
        }

        private static string EnsureTrailingSeparator(string fullPath)
        {
            if (fullPath.EndsWith(Path.DirectorySeparatorChar) || fullPath.EndsWith(Path.AltDirectorySeparatorChar))
            {
                return fullPath;
            }
            return fullPath + Path.DirectorySeparatorChar;
        }

        private static string GetRequiredString(JsonElement el, string prop)
        {
            if (el.TryGetProperty(prop, out JsonElement val) && val.ValueKind == JsonValueKind.String)
            {
                string? s = val.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                {
                    return s;
                }
            }
            throw new InvalidDataException($"Missing required string property '{prop}'.");
        }

        private static string GetString(JsonElement el, string prop, string fallback = "")
        {
            if (el.TryGetProperty(prop, out JsonElement val) && val.ValueKind == JsonValueKind.String)
            {
                return val.GetString() ?? fallback;
            }
            return fallback;
        }

        private static int GetInt(JsonElement el, string prop, int fallback)
        {
            if (el.TryGetProperty(prop, out JsonElement val) && val.ValueKind == JsonValueKind.Number && val.TryGetInt32(out int n))
            {
                return n;
            }
            return fallback;
        }

        private static long GetLong(JsonElement el, string prop, long fallback)
        {
            if (el.TryGetProperty(prop, out JsonElement val) && val.ValueKind == JsonValueKind.Number && val.TryGetInt64(out long n))
            {
                return n;
            }
            return fallback;
        }
    }
}
