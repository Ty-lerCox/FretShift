#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using YARG.Core.Logging;
using YARG.Menu.Persistent;

namespace YARG.Updates
{
    public enum UpdateServiceState
    {
        Idle = 0,
        Checking = 1,
        UpToDate = 2,
        Planning = 3,
        UpdateAvailable = 4,
        Downloading = 5,
        Verifying = 6,
        ReadyToRestart = 7,
        LaunchingUpdater = 8,
        Error = 9,
    }

    /// <summary>
    /// Non-blocking in-game delta auto-update service for FretShift.
    /// Silently checks https://fretshift.web.app/updates/stable.json off the main thread,
    /// precomputes the exact local SHA-256 delta plan, stages and verifies .gz blobs in parallel,
    /// and hands off atomic file replacement to FretShiftUpdater.exe in 1 click.
    /// </summary>
    public sealed class UpdateService : MonoBehaviour
    {
        private const string VERSION_RESOURCE_NAME = "fretshift_version";
        private const string CLI_CHANNEL_URL_ARG = "-update-channel-url";
        private const string CLI_INSTALL_ROOT_ARG = "-update-install-root";

        private static readonly string[] DormantCliFlags =
        {
            "-offline",
            "-ui-capture-dir",
            "-ui-capture-branding-dir",
            "-dual-vocals-e2e",
            "-yarg-qa-settings-e2e",
            "-wave3-qa",
            "-yarg-qa-wave3-functional",
            "-online-selftest-out",
        };

        private static UpdateService? _instance;
        private static bool _bootstrapped;

        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();
        private UpdateDeltaEngine? _engine;
        private CancellationTokenSource? _checkCts;
        private CancellationTokenSource? _downloadCts;
        private bool _startupMarkersHandled;
        private bool _autoCheckTriggered;

        public static UpdateService Instance => EnsureInitialized();
        public static bool HasInstance => _instance != null;

        public SemVer CurrentVersion { get; private set; } = SemVer.DefaultFallback;
        public string CurrentVersionString => CurrentVersion.ToString();
        public string InstallRoot { get; private set; } = string.Empty;
        public string ChannelUrl { get; private set; } = UpdateDeltaEngine.DefaultStableChannelUrl;

        public UpdateServiceState State { get; private set; } = UpdateServiceState.Idle;
        public UpdateChannelPointer? ChannelPointer { get; private set; }
        public UpdateDeltaPlan? DeltaPlan { get; private set; }
        public UpdateProgress? LatestProgress { get; private set; }
        public string? LastErrorMessage { get; private set; }
        public bool AutoRestartOnComplete { get; private set; }

        public static event Action? StateChanged;
        public static event Action<UpdateProgress>? ProgressChanged;

        public bool IsOfflineModeActive => GlobalVariables.OfflineMode || CommandLineArgs.Offline || HasCliFlag("-offline");

        public bool RequiresManualFallback =>
            (DeltaPlan != null && DeltaPlan.RequiresFallbackBrowserDownload) ||
            (ChannelPointer != null && ChannelPointer.SchemaVersion > UpdateDeltaEngine.SupportedSchemaVersion);

        public string FallbackBrowserUrl
        {
            get
            {
                if (DeltaPlan != null && !string.IsNullOrWhiteSpace(DeltaPlan.FallbackUrl))
                {
                    return DeltaPlan.FallbackUrl;
                }
                return UpdateDeltaEngine.SanitizeBrowserUrl(ChannelPointer?.GithubReleaseUrl);
            }
        }

        public string? FallbackReason => DeltaPlan?.FallbackReason;

        public SemVer? TargetVersion
        {
            get
            {
                if (DeltaPlan != null)
                {
                    return DeltaPlan.TargetVersion;
                }
                if (ChannelPointer != null && SemVer.TryParse(ChannelPointer.Version, out SemVer parsed))
                {
                    return parsed;
                }
                return null;
            }
        }

        public string TargetVersionString => TargetVersion?.ToString() ?? ChannelPointer?.Version ?? CurrentVersionString;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapAfterSceneLoad()
        {
            EnsureInitialized();
        }

        public static UpdateService EnsureInitialized()
        {
            if (_instance != null)
            {
                return _instance;
            }

            var go = new GameObject("FretShift_UpdateService");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<UpdateService>();
            _instance.InitializeOnce();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeOnce();
        }

        private void InitializeOnce()
        {
            if (_bootstrapped)
            {
                return;
            }
            _bootstrapped = true;

            var versionAsset = Resources.Load<TextAsset>(VERSION_RESOURCE_NAME);
            CurrentVersion = FretShiftVersionParser.ParseResourceTextOrFallback(versionAsset != null ? versionAsset.text : null);

            string? cliInstallRoot = GetCliArgValue(CLI_INSTALL_ROOT_ARG);
            InstallRoot = !string.IsNullOrWhiteSpace(cliInstallRoot)
                ? Path.GetFullPath(cliInstallRoot!)
                : Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

            string? cliChannelUrl = GetCliArgValue(CLI_CHANNEL_URL_ARG);
            ChannelUrl = !string.IsNullOrWhiteSpace(cliChannelUrl)
                ? cliChannelUrl!.Trim()
                : UpdateDeltaEngine.DefaultStableChannelUrl;

            _engine = new UpdateDeltaEngine();

            SweepStaleTempUpdatersInBackground(InstallRoot);
            ProcessStartupUpdateMarkersAsync().Forget();

            if (!_autoCheckTriggered)
            {
                _autoCheckTriggered = true;
                if (ShouldSuppressAutoCheck(out string suppressReason))
                {
                    YargLogger.LogFormatInfo("[UpdateService] Automatic update check dormant ({0}). Installed SemVer: v{1}", suppressReason, CurrentVersion);
                }
                else
                {
                    TriggerAutoBackgroundCheckAsync().Forget();
                }
            }
        }

        private void Update()
        {
            while (_mainThreadQueue.TryDequeue(out Action? action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    YargLogger.LogException(ex, "[UpdateService] Error executing main-thread callback");
                }
            }
        }

        private void OnDestroy()
        {
            _checkCts?.Cancel();
            _checkCts?.Dispose();
            _downloadCts?.Cancel();
            _downloadCts?.Dispose();
            _engine?.Dispose();

            if (_instance == this)
            {
                _instance = null;
                _bootstrapped = false;
            }
        }

        // =========================================================================
        // STARTUP MARKERS (update-completed.json / update-failed.json)
        // =========================================================================

        private async UniTaskVoid ProcessStartupUpdateMarkersAsync()
        {
            if (_startupMarkersHandled)
            {
                return;
            }
            _startupMarkersHandled = true;

            if (Application.isEditor && string.IsNullOrWhiteSpace(GetCliArgValue(CLI_INSTALL_ROOT_ARG)))
            {
                return;
            }

            string completedPath = Path.Combine(InstallRoot, UpdateDeltaEngine.UpdateCompletedFileName);
            string failedPath = Path.Combine(InstallRoot, UpdateDeltaEngine.UpdateFailedFileName);

            UpdateCompletedMarker? completedMarker = TryReadAndDeleteJsonMarker<UpdateCompletedMarker>(completedPath);
            UpdateFailedMarker? failedMarker = TryReadAndDeleteJsonMarker<UpdateFailedMarker>(failedPath);

            if (completedMarker == null && failedMarker == null)
            {
                return;
            }

            SweepCompletedStagingLeftovers(InstallRoot);

            await UniTask.WaitUntil(() => !LoadingScreen.IsActive, cancellationToken: this.GetCancellationTokenOnDestroy());
            await UniTask.Delay(TimeSpan.FromMilliseconds(350), ignoreTimeScale: true, cancellationToken: this.GetCancellationTokenOnDestroy());

            if (completedMarker != null)
            {
                string ver = !string.IsNullOrWhiteSpace(completedMarker.Version)
                    ? completedMarker.Version.Trim()
                    : CurrentVersionString;
                YargLogger.LogFormatInfo("[UpdateService] Completed update to FretShift v{0} ({1} files updated)", ver, completedMarker.UpdatedFileCount);
                ToastManager.ToastSuccess($"Updated to FretShift v{ver}");
            }
            else if (failedMarker != null)
            {
                string ver = !string.IsNullOrWhiteSpace(failedMarker.TargetVersion) ? failedMarker.TargetVersion.Trim() : "latest";
                string fallbackUrl = UpdateDeltaEngine.SanitizeBrowserUrl(failedMarker.GithubReleaseUrl);
                string msg = failedMarker.RolledBack
                    ? $"Update to v{ver} rolled back safely · Click for manual download"
                    : $"Update to v{ver} did not finish · Click for manual download";
                YargLogger.LogFormatWarning("[UpdateService] Previous update attempt failed: {0}", failedMarker.ErrorMessage);
                ToastManager.ToastWarning(msg, () => OpenFallbackDownloadPage(fallbackUrl));
            }
        }

        private static T? TryReadAndDeleteJsonMarker<T>(string path) where T : class
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }

                string raw = File.ReadAllText(path, Encoding.UTF8);
                File.Delete(path);
                return JsonConvert.DeserializeObject<T>(raw);
            }
            catch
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
                    // Ignore marker delete error
                }
                return null;
            }
        }

        private static void SweepCompletedStagingLeftovers(string installRoot)
        {
            Task.Run(async () =>
            {
                await Task.Delay(350).ConfigureAwait(false);
                TryDeleteCompletedStagingFolders(installRoot);
            });
        }

        private static void TryDeleteCompletedStagingFolders(string installRoot)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(installRoot))
                {
                    return;
                }

                string stagingRoot = Path.Combine(installRoot, UpdateDeltaEngine.StagingFolderName);
                if (!Directory.Exists(stagingRoot))
                {
                    return;
                }

                foreach (string versionDir in Directory.GetDirectories(stagingRoot))
                {
                    // Only remove version folders whose apply-plan.json has already been consumed/cleaned up
                    string planFile = Path.Combine(versionDir, "apply-plan.json");
                    if (!File.Exists(planFile))
                    {
                        try
                        {
                            Directory.Delete(versionDir, recursive: true);
                        }
                        catch
                        {
                            // Ignore if helper is still exiting
                        }
                    }
                }

                if (Directory.GetFileSystemEntries(stagingRoot).Length == 0)
                {
                    Directory.Delete(stagingRoot, recursive: false);
                }
            }
            catch
            {
                // Best-effort cleanup
            }
        }

        private static void SweepStaleTempUpdatersInBackground(string installRoot)
        {
            Task.Run(() =>
            {
                TryDeleteCompletedStagingFolders(installRoot);

                try
                {
                    string tempRoot = Path.GetTempPath();
                    foreach (string dir in Directory.GetDirectories(tempRoot, "FretShiftUpdater_*"))
                    {
                        try
                        {
                            Directory.Delete(dir, recursive: true);
                        }
                        catch
                        {
                            // Ignore currently running or recently exited helper folders
                        }
                    }
                }
                catch
                {
                    // Best-effort sweep
                }
            });
        }

        // =========================================================================
        // BACKGROUND & MANUAL UPDATE CHECKS
        // =========================================================================

        private async UniTaskVoid TriggerAutoBackgroundCheckAsync()
        {
            // Small settle delay so boot frames and audio init finish with zero contention
            await UniTask.Delay(TimeSpan.FromSeconds(1.5), ignoreTimeScale: true, cancellationToken: this.GetCancellationTokenOnDestroy());

            if (ShouldSuppressAutoCheck(out _))
            {
                return;
            }

            await PerformCheckAndPlanAsync(isManualUserAction: false);
        }

        public void CheckForUpdatesManual()
        {
            CheckForUpdatesManualAsync().Forget();
        }

        public async UniTask CheckForUpdatesManualAsync()
        {
            if (IsOfflineModeActive)
            {
                ToastManager.ToastInformation("Offline mode active - connect online to check for updates");
                return;
            }

            if (State is UpdateServiceState.UpdateAvailable or UpdateServiceState.Downloading or UpdateServiceState.Verifying or UpdateServiceState.ReadyToRestart)
            {
                UpdateModal10Ft.Show();
                return;
            }

            if (State is UpdateServiceState.Checking or UpdateServiceState.Planning or UpdateServiceState.LaunchingUpdater)
            {
                return;
            }

            await PerformCheckAndPlanAsync(isManualUserAction: true);
        }

        private async UniTask PerformCheckAndPlanAsync(bool isManualUserAction)
        {
            if (_engine == null)
            {
                return;
            }

            _checkCts?.Cancel();
            _checkCts?.Dispose();
            _checkCts = new CancellationTokenSource();
            CancellationToken token = _checkCts.Token;

            LastErrorMessage = null;
            if (isManualUserAction)
            {
                TransitionState(UpdateServiceState.Checking);
            }

            try
            {
                SemVer curVer = CurrentVersion;
                string url = ChannelUrl;
                UpdateDeltaEngine engine = _engine;

                UpdateChannelCheckResult checkResult = await Task.Run(
                    () => engine.CheckChannelAsync(curVer, url, token),
                    token);

                await UniTask.SwitchToMainThread(this.GetCancellationTokenOnDestroy());

                if (!checkResult.IsUpdateAvailable)
                {
                    ChannelPointer = checkResult.Pointer;
                    DeltaPlan = null;
                    TransitionState(UpdateServiceState.UpToDate);
                    if (isManualUserAction)
                    {
                        ToastManager.ToastSuccess($"FretShift v{CurrentVersionString} is up to date");
                    }
                    return;
                }

                ChannelPointer = checkResult.Pointer;
                if (isManualUserAction)
                {
                    TransitionState(UpdateServiceState.Planning);
                }

                bool runningInEditor = Application.isEditor && string.IsNullOrWhiteSpace(GetCliArgValue(CLI_INSTALL_ROOT_ARG));
                string installRoot = InstallRoot;

                UpdateDeltaPlan plan = await Task.Run(
                    () => engine.BuildDeltaPlanAsync(
                        curVer,
                        checkResult.Pointer,
                        installRoot,
                        forceReadOnlyFallback: runningInEditor,
                        forcedReadOnlyReason: runningInEditor
                            ? "In-place auto-update is disabled inside the Unity Editor. Use Open Download Page to download a standalone release."
                            : null,
                        cancellationToken: token),
                    token);

                await UniTask.SwitchToMainThread(this.GetCancellationTokenOnDestroy());

                DeltaPlan = plan;
                LatestProgress = null;
                TransitionState(UpdateServiceState.UpdateAvailable);

                YargLogger.LogFormatInfo(
                    "[UpdateService] Update v{0} available (delta={1}, changedFiles={2}, blobs={3}, fallback={4})",
                    plan.TargetVersion,
                    UpdateDeltaEngine.FormatBytes(plan.DownloadBytes),
                    plan.ChangedOrMissingFiles.Count,
                    plan.UniqueBlobsToDownload.Count,
                    plan.RequiresFallbackBrowserDownload);

                if (isManualUserAction)
                {
                    UpdateModal10Ft.Show();
                }
            }
            catch (OperationCanceledException)
            {
                // Ignore cancelled check
            }
            catch (Exception ex)
            {
                await UniTask.SwitchToMainThread(this.GetCancellationTokenOnDestroy());
                LastErrorMessage = CleanUserFacingError(ex.Message);
                if (isManualUserAction)
                {
                    TransitionState(UpdateServiceState.Error);
                    ToastManager.ToastWarning($"Could not check for updates · {LastErrorMessage}");
                }
                else
                {
                    // Silent background check never interrupts the player on transient offline/DNS hiccups
                    YargLogger.LogFormatInfo("[UpdateService] Silent update check skipped due to network error: {0}", ex.Message);
                    TransitionState(UpdateServiceState.Idle);
                }
            }
        }

        // =========================================================================
        // STAGE DOWNLOAD & 1-CLICK APPLY + RESTART
        // =========================================================================

        public void StartDownload(bool autoRestartOnComplete)
        {
            StartDownloadAsync(autoRestartOnComplete).Forget();
        }

        public async UniTask StartDownloadAsync(bool autoRestartOnComplete)
        {
            if (_engine == null || DeltaPlan == null)
            {
                return;
            }

            if (DeltaPlan.RequiresFallbackBrowserDownload || !DeltaPlan.IsInstallRootWritable)
            {
                OpenFallbackDownloadPage();
                return;
            }

            if (State == UpdateServiceState.ReadyToRestart)
            {
                if (autoRestartOnComplete)
                {
                    ApplyStagedAndRestart();
                }
                return;
            }

            if (State is UpdateServiceState.Downloading or UpdateServiceState.Verifying)
            {
                AutoRestartOnComplete = autoRestartOnComplete;
                StateChanged?.Invoke();
                return;
            }

            AutoRestartOnComplete = autoRestartOnComplete;
            LastErrorMessage = null;

            _downloadCts?.Cancel();
            _downloadCts?.Dispose();
            _downloadCts = new CancellationTokenSource();
            CancellationToken token = _downloadCts.Token;

            UpdateDeltaPlan plan = DeltaPlan;
            UpdateDeltaEngine engine = _engine;

            LatestProgress = new UpdateProgress
            {
                Phase = UpdateStagePhase.Downloading,
                DownloadedBytes = 0,
                TotalDownloadBytes = plan.DownloadBytes,
                TotalBlobs = plan.UniqueBlobsToDownload.Count,
                TotalChangedFiles = plan.ChangedOrMissingFiles.Count,
                Fraction = 0.0,
                StatusText = plan.DownloadBytes > 0
                    ? $"Starting {UpdateDeltaEngine.FormatBytes(plan.DownloadBytes)} delta download..."
                    : "Verifying package files...",
            };
            TransitionState(UpdateServiceState.Downloading);

            try
            {
                await Task.Run(
                    () => engine.StageDeltaAsync(
                        plan,
                        progress =>
                        {
                            EnqueueOnMainThread(() =>
                            {
                                if (State is not (UpdateServiceState.Downloading or UpdateServiceState.Verifying))
                                {
                                    return;
                                }

                                LatestProgress = progress;
                                UpdateServiceState desiredState = progress.Phase == UpdateStagePhase.Verifying
                                    ? UpdateServiceState.Verifying
                                    : UpdateServiceState.Downloading;
                                if (State != desiredState)
                                {
                                    State = desiredState;
                                    StateChanged?.Invoke();
                                }
                                ProgressChanged?.Invoke(progress);
                            });
                        },
                        token),
                    token);

                await UniTask.SwitchToMainThread(this.GetCancellationTokenOnDestroy());

                LatestProgress = new UpdateProgress
                {
                    Phase = UpdateStagePhase.Completed,
                    DownloadedBytes = plan.DownloadBytes,
                    TotalDownloadBytes = plan.DownloadBytes,
                    CompletedBlobs = plan.UniqueBlobsToDownload.Count,
                    TotalBlobs = plan.UniqueBlobsToDownload.Count,
                    VerifiedFiles = plan.ChangedOrMissingFiles.Count,
                    TotalChangedFiles = plan.ChangedOrMissingFiles.Count,
                    Fraction = 1.0,
                    StatusText = $"100% Verified SHA-256 ({plan.ChangedOrMissingFiles.Count} updated files)",
                };

                TransitionState(UpdateServiceState.ReadyToRestart);
                ProgressChanged?.Invoke(LatestProgress);

                if (AutoRestartOnComplete)
                {
                    ApplyStagedAndRestart();
                }
                else
                {
                    ToastManager.ToastUnlock(
                        $"FretShift v{plan.TargetVersion} ready · Click to restart & update",
                        () => UpdateModal10Ft.Show());
                }
            }
            catch (OperationCanceledException)
            {
                await UniTask.SwitchToMainThread(this.GetCancellationTokenOnDestroy());
                LatestProgress = null;
                TransitionState(UpdateServiceState.UpdateAvailable);
            }
            catch (Exception ex)
            {
                await UniTask.SwitchToMainThread(this.GetCancellationTokenOnDestroy());
                LastErrorMessage = CleanUserFacingError(ex.Message);
                YargLogger.LogException(ex, "[UpdateService] Delta staging failed");
                TransitionState(UpdateServiceState.Error);
                ToastManager.ToastError($"Update download failed · {LastErrorMessage}", () => UpdateModal10Ft.Show());
            }
        }

        public void SwitchToBackgroundDownload()
        {
            if (AutoRestartOnComplete)
            {
                AutoRestartOnComplete = false;
                StateChanged?.Invoke();
            }
        }

        public void CancelDownload()
        {
            if (State is UpdateServiceState.Downloading or UpdateServiceState.Verifying)
            {
                _downloadCts?.Cancel();
            }
        }

        public void ApplyStagedAndRestart()
        {
            if (_engine == null || DeltaPlan == null)
            {
                return;
            }

            if (DeltaPlan.RequiresFallbackBrowserDownload || !DeltaPlan.IsInstallRootWritable)
            {
                OpenFallbackDownloadPage();
                return;
            }

            if (State == UpdateServiceState.LaunchingUpdater)
            {
                return;
            }

            try
            {
                int myPid = Process.GetCurrentProcess().Id;
                string exeName = ResolveCurrentExecutableRelativeName(InstallRoot);
                PreparedUpdaterLaunch prepared = _engine.PrepareUpdaterLaunch(
                    DeltaPlan,
                    parentPid: myPid,
                    relaunchExeRelativePath: exeName);

                var psi = new ProcessStartInfo
                {
                    FileName = prepared.UpdaterExePath,
                    Arguments = $"--apply-plan \"{prepared.ApplyPlanPath}\"",
                    WorkingDirectory = prepared.UpdaterWorkingDirectory,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };

                Process? helper = Process.Start(psi);
                if (helper == null)
                {
                    throw new InvalidOperationException("Failed to start FretShiftUpdater.exe helper process.");
                }

                TransitionState(UpdateServiceState.LaunchingUpdater);
                YargLogger.LogFormatInfo(
                    "[UpdateService] Launched detached FretShiftUpdater.exe (PID {0}, inPlace={1}) for v{2}; quitting game now.",
                    helper.Id,
                    prepared.IsInPlaceLaunch,
                    DeltaPlan.TargetVersion);

                QuitApplicationCleanly();
            }
            catch (Exception ex)
            {
                LastErrorMessage = CleanUserFacingError(ex.Message);
                YargLogger.LogException(ex, "[UpdateService] Failed to launch FretShiftUpdater.exe");
                TransitionState(UpdateServiceState.Error);
                ToastManager.ToastError($"Could not launch updater · {LastErrorMessage}", () => UpdateModal10Ft.Show());
            }
        }

        public void OpenFallbackDownloadPage(string? urlOverride = null)
        {
            string url = UpdateDeltaEngine.SanitizeBrowserUrl(urlOverride ?? FallbackBrowserUrl);
            Application.OpenURL(url);
        }

        private static string ResolveCurrentExecutableRelativeName(string installRoot)
        {
            try
            {
                string? procPath = Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(procPath))
                {
                    string fullProc = Path.GetFullPath(procPath!);
                    string fullRoot = Path.GetFullPath(installRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        + Path.DirectorySeparatorChar;
                    if (fullProc.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        string rel = fullProc.Substring(fullRoot.Length).Replace('\\', '/');
                        if (!string.IsNullOrWhiteSpace(rel) && rel.IndexOf('/') < 0)
                        {
                            return rel;
                        }
                    }
                }
            }
            catch
            {
                // Fallback to YARG.exe
            }

            return "YARG.exe";
        }

        private static void QuitApplicationCleanly()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // =========================================================================
        // CLI & THREADING HELPERS
        // =========================================================================

        public static bool ShouldSuppressAutoCheck(out string reason)
        {
            if (Application.isEditor)
            {
                reason = "Unity Editor";
                return true;
            }

            if (Application.isBatchMode)
            {
                reason = "Batchmode";
                return true;
            }

            if (GlobalVariables.OfflineMode || CommandLineArgs.Offline)
            {
                reason = "OfflineMode";
                return true;
            }

            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 1; i < args.Length; i++)
                {
                    string arg = args[i];
                    for (int f = 0; f < DormantCliFlags.Length; f++)
                    {
                        if (string.Equals(arg, DormantCliFlags[f], StringComparison.OrdinalIgnoreCase))
                        {
                            reason = DormantCliFlags[f];
                            return true;
                        }
                    }
                }
            }
            catch
            {
                // Ignore CLI access failures
            }

            reason = string.Empty;
            return false;
        }

        private static bool HasCliFlag(string flagName)
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 1; i < args.Length; i++)
                {
                    if (string.Equals(args[i], flagName, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // Ignore
            }

            return false;
        }

        private static string? GetCliArgValue(string flagName)
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 1; i < args.Length - 1; i++)
                {
                    if (string.Equals(args[i], flagName, StringComparison.OrdinalIgnoreCase))
                    {
                        string next = args[i + 1];
                        if (!string.IsNullOrWhiteSpace(next) && !next.StartsWith("-", StringComparison.Ordinal))
                        {
                            return next;
                        }
                    }
                }
            }
            catch
            {
                // Ignore
            }

            return null;
        }

        private void EnqueueOnMainThread(Action action)
        {
            _mainThreadQueue.Enqueue(action);
        }

        private void TransitionState(UpdateServiceState nextState)
        {
            State = nextState;
            StateChanged?.Invoke();
        }

        private static string CleanUserFacingError(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "Connection interrupted";
            }

            string oneLine = raw!.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (oneLine.Length > 120)
            {
                oneLine = oneLine.Substring(0, 117) + "...";
            }
            return oneLine;
        }
    }
}
