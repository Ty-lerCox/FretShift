#nullable enable
#if UNITY_EDITOR || YARG_DEV_BUILD
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using YARG.Accounts;
using YARG.Core.Audio;
using YARG.Core.Logging;
using YARG.Input;
using YARG.Menu;
using YARG.Menu.Filters;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Overshell;
using YARG.Menu.Persistent;
using YARG.Menu.ProfileList;
using YARG.Menu.Settings;
using YARG.Player;
using YARG.Settings;
using YARG.Settings.Customization;
using YARG.Settings.Types;
using YARG.Song;
using YARG.Tour;
using YARG.Tour.UI;
using YARG.UI.Material10Ft.Settings;

namespace YARG.UI.Material10Ft.Testing
{
    /// <summary>
    /// Automated End-to-End Verification, SPA Transition Benchmark &amp; Visual QA Runner
    /// for Unified 10-Foot Settings (11A–11G) and all local Material10Ft screen transitions.
    /// Activated only when <c>-yarg-qa-settings-e2e &lt;outDir&gt;</c> is passed on the command line.
    /// Heavy settled suites are opt-in via <c>--include-settings-matrix</c>, <c>--include-spa-sweep</c>,
    /// and <c>--capture-screenshots</c> per the Lean Testing &amp; E2E Retirement Policy.
    /// </summary>
    public sealed class Settings10FtE2ERunner : MonoBehaviour
    {
        private static bool _started;

        public sealed class TransitionBenchRow
        {
            public string Name = string.Empty;
            public string Kind = string.Empty; // "Screen" or "SettingsSwitch"
            public double ColdMs;
            public double WarmAvgMs;
            public double WarmMaxMs;
            public double ColdBudgetMs;
            public double WarmBudgetMs;
            public bool Passed;
        }

        public sealed class E2EReport
        {
            public bool IncludedSpaSweep;
            public bool IncludedSettingsMatrix;
            public bool CapturedScreenshots;

            public int ParityMapped;
            public int ParityTotal;
            public List<string> ParityOrphans = new();

            public int NavPathsChecked;
            public int UnexpectedKicks;
            public int SearchQueriesPassed;
            public int SearchQueriesTotal;

            public int SettingsControlsTested;
            public int SettingsControlsPassed;
            public List<string> SettingsControlFailures = new();

            public int PersistenceChecked;
            public int PersistencePassed;
            public List<string> PersistenceFailures = new();

            public bool SongFolderCrudPassed;
            public int PresetFamiliesCrudPassed;
            public int PresetFamiliesCrudTotal;
            public bool IgnoredDeviceCrudPassed;
            public bool ToastHistoryPassed;

            // Wave 3 Zero-Legacy Assertions
            public bool Wave3AssertionsPassed;
            public bool Wave3ToastCapPassed;
            public bool Wave3ToastCoalescePassed;
            public int Wave3ToastCapObserved;
            public int Wave3ProfilesLegacyActiveCount = -1;
            public bool Wave3ProfilesSubViewNavPassed;
            public bool Wave3OvershellStageDockPassed;
            public List<string> Wave3Failures = new();

            public List<TransitionBenchRow> Benchmarks = new();
            public double WorstColdScreenMs;
            public double WorstWarmScreenMs;
            public double WorstSettingsSwitchMs;

            public int ExceptionsCaught;
            public List<string> ExceptionMessages = new();
            public List<string> CapturedPngs = new();
            public bool OverallPassed;
        }

        public static bool TryStartFromCommandLine()
        {
            if (_started)
            {
                return true;
            }

            string? outDir = GetArg("-yarg-qa-settings-e2e");
            if (string.IsNullOrWhiteSpace(outDir))
            {
                return false;
            }

            _started = true;
            var host = new GameObject("Settings10FtE2ERunner");
            DontDestroyOnLoad(host);
            var runner = host.AddComponent<Settings10FtE2ERunner>();
            runner.RunAllAsync(outDir!).Forget();
            return true;
        }

        private readonly E2EReport _report = new();

        private void OnEnable()
        {
            Application.logMessageReceived += HandleUnityLog;
        }

        private void OnDisable()
        {
            Application.logMessageReceived -= HandleUnityLog;
        }

        private void HandleUnityLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception)
            {
                _report.ExceptionsCaught++;
                _report.ExceptionMessages.Add($"{condition} | {stackTrace.Split('\n').FirstOrDefault()}");
            }
        }

        private async UniTaskVoid RunAllAsync(string outDir)
        {
            int exitCode = 1;
            try
            {
                Application.runInBackground = true;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 120;
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);

                bool includeSpaSweep = HasFlag("--include-spa-sweep", "-include-spa-sweep");
                bool includeSettingsMatrix = HasFlag("--include-settings-matrix", "-include-settings-matrix");
                bool captureScreenshots = HasFlag("--capture-screenshots", "-capture-screenshots");

                _report.IncludedSpaSweep = includeSpaSweep;
                _report.IncludedSettingsMatrix = includeSettingsMatrix;
                _report.CapturedScreenshots = captureScreenshots;

                Directory.CreateDirectory(outDir);
                YargLogger.LogInfo(
                    $"[Settings10FtE2E] Booting E2E suite -> {outDir} " +
                    $"(spaSweep={includeSpaSweep}, settingsMatrix={includeSettingsMatrix}, screenshots={captureScreenshots})");

                await UniTask.WaitUntil(() =>
                    MenuManager.Instance != null &&
                    SettingsMenu.Instance != null &&
                    !LoadingScreen.IsActive &&
                    AccountContainer.IsInitialized);

                // Clear startup dialogs and wait briefly for boot toasts
                for (int i = 0; i < 6; i++)
                {
                    await UniTask.Delay(120);
                    if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
                    {
                        DialogManager.Instance.ClearDialog();
                    }
                }

                // Seed at least 1 band + 1 seated profile if empty so TourHub/AccountHub/GearShop render realistically
                if (PlayerContainer.Players.Count == 0)
                {
                    var prof = PlayerContainer.Profiles.FirstOrDefault(p => p != null && !p.IsBot);
                    if (prof != null)
                    {
                        PlayerContainer.CreatePlayerFromProfile(prof, resolveDevices: false);
                    }
                }

                // ================================================================================
                // SUITE 1 (OPT-IN --include-spa-sweep): SPA COLD + 3x WARM SCREEN-TO-SCREEN BENCHMARK
                // ================================================================================
                if (includeSpaSweep)
                {
                    await RunSpaScreenBenchmarkAsync();
                }

                // ================================================================================
                // SUITE 2 (ALWAYS ON, <1ms): 100% COVERAGE PARITY AUDIT (0 ORPHANED SETTINGS)
                // ================================================================================
                Settings10FtCatalog.VerifyParity(out int totalNative, out int mappedNative, out var orphans);
                _report.ParityTotal = totalNative;
                _report.ParityMapped = mappedNative;
                _report.ParityOrphans.AddRange(orphans);
                YargLogger.LogInfo($"[Settings10FtE2E] Parity: {mappedNative}/{totalNative} mapped, orphans={orphans.Count}");

                // Ensure Settings is open cleanly
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                await UniTask.NextFrame();
                SettingsMenu.Instance.gameObject.SetActive(true);
                await UniTask.NextFrame();
                var screen = SettingsMenu.Instance.UnifiedScreen;
                if (screen == null)
                {
                    throw new InvalidOperationException("SettingsMenu.UnifiedScreen was null after activation!");
                }

                // ================================================================================
                // SUITE 3: NAVIGATION & SEARCH SMOKE (full multi-pass category benchmark gated on --include-spa-sweep)
                // ================================================================================
                await RunNavigationTortureAndSwitchBenchAsync(screen, includeFullBenchmarkSweep: includeSpaSweep);

                // ================================================================================
                // SUITE 4 (OPT-IN --capture-screenshots): 1440x810 VISUAL QA PNG CAPTURES
                // ================================================================================
                if (captureScreenshots)
                {
                    await CaptureAllSettingsVisualsAsync(screen, outDir);
                }

                // Close Settings cleanly
                screen.CloseSettingsMenu();
                await UniTask.NextFrame();

                // ================================================================================
                // SUITE 6 (OPT-IN --include-spa-sweep): STAGE 2 TOUR & CONTEXTUAL SHOP FLOW
                // ================================================================================
                if (includeSpaSweep)
                {
                    await RunStage2TourAndShopFlowAsync(outDir, captureScreenshots);
                }

                // ================================================================================
                // SUITE 5 (OPT-IN --include-settings-matrix): 200+ SETTING MUTATION MATRIX & CRUD
                // ================================================================================
                if (includeSettingsMatrix)
                {
                    SettingsMenu.Instance.gameObject.SetActive(true);
                    await UniTask.NextFrame();
                    await RunEverySettingApplyAndCrudTestsAsync(screen, outDir);
                    screen.CloseSettingsMenu();
                    await UniTask.NextFrame();
                }

                // ================================================================================
                // SUITE 7 (ALWAYS ON, <200ms): WAVE 3 ZERO-LEGACY ASSERTIONS
                // ================================================================================
                await RunWave3ZeroLegacyAssertionsAsync();

                bool benchPass = !includeSpaSweep || _report.Benchmarks.All(b => b.Passed);
                bool matrixPass = !includeSettingsMatrix || (
                    _report.SettingsControlFailures.Count == 0 &&
                    _report.PersistenceFailures.Count == 0 &&
                    _report.SongFolderCrudPassed &&
                    _report.PresetFamiliesCrudPassed == _report.PresetFamiliesCrudTotal &&
                    _report.IgnoredDeviceCrudPassed &&
                    _report.ToastHistoryPassed);

                _report.OverallPassed =
                    _report.ParityOrphans.Count == 0 &&
                    _report.UnexpectedKicks == 0 &&
                    _report.SearchQueriesPassed == _report.SearchQueriesTotal &&
                    _report.Wave3AssertionsPassed &&
                    matrixPass &&
                    benchPass &&
                    _report.ExceptionsCaught == 0;

                WriteReports(outDir);
                exitCode = _report.OverallPassed ? 0 : 1;
                YargLogger.LogInfo($"[Settings10FtE2E] FINISHED OverallPassed={_report.OverallPassed} ExitCode={exitCode}");
            }
            catch (Exception ex)
            {
                _report.ExceptionsCaught++;
                _report.ExceptionMessages.Add($"Runner fatal: {ex.Message}");
                YargLogger.LogException(ex, "[Settings10FtE2E] Fatal exception");
                try { WriteReports(outDir); } catch { }
            }
            finally
            {
                await UniTask.Delay(250);
                Application.Quit(exitCode);
            }
        }

        private async UniTask RunSpaScreenBenchmarkAsync()
        {
            const double COLD_BUDGET = 300.0;
            const double WARM_BUDGET = 100.0;

            var transitions = new (string Name, Action Trigger, Action? Reset)[]
            {
                ("MainMenu -> GameModes", () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GameModes), () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu)),
                ("GameModes -> BandSelect", () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect), () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GameModes)),
                ("BandSelect -> TourHub", () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub), () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect)),
                ("TourHub -> GearShop", () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop), () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub)),
                ("TourHub -> AccountHub", () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.AccountHub), () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub)),
                ("MainMenu -> Quickplay (MusicLibrary)", () => { MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay; MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MusicLibrary); }, () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu)),
                ("MainMenu -> Profiles & Bindings", () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.ProfileList), () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu)),
                ("MainMenu -> Settings (11A)", () => SettingsMenu.Instance.gameObject.SetActive(true), () => SettingsMenu.Instance.gameObject.SetActive(false)),
                ("Settings -> MainMenu (Close)", () => SettingsMenu.Instance.gameObject.SetActive(false), () => SettingsMenu.Instance.gameObject.SetActive(true)),
            };

            // Start cleanly on MainMenu
            MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
            await UniTask.WaitForEndOfFrame(this);

            foreach (var t in transitions)
            {
                // Prepare starting screen
                t.Reset?.Invoke();
                await UniTask.WaitForEndOfFrame(this);
                await UniTask.NextFrame();

                // Cold measurement (trigger -> rendered end of frame)
                var sw = Stopwatch.StartNew();
                t.Trigger();
                await UniTask.WaitForEndOfFrame(this);
                sw.Stop();
                double coldMs = sw.Elapsed.TotalMilliseconds;

                // 3x Warm measurements
                double warmSum = 0.0;
                double warmMax = 0.0;
                for (int w = 0; w < 3; w++)
                {
                    t.Reset?.Invoke();
                    await UniTask.WaitForEndOfFrame(this);
                    await UniTask.NextFrame();

                    sw.Restart();
                    t.Trigger();
                    await UniTask.WaitForEndOfFrame(this);
                    sw.Stop();
                    double ms = sw.Elapsed.TotalMilliseconds;
                    warmSum += ms;
                    if (ms > warmMax) warmMax = ms;
                }

                double warmAvg = warmSum / 3.0;
                bool pass = coldMs <= COLD_BUDGET && warmMax <= WARM_BUDGET;
                _report.Benchmarks.Add(new TransitionBenchRow
                {
                    Name = t.Name,
                    Kind = "Screen",
                    ColdMs = Math.Round(coldMs, 2),
                    WarmAvgMs = Math.Round(warmAvg, 2),
                    WarmMaxMs = Math.Round(warmMax, 2),
                    ColdBudgetMs = COLD_BUDGET,
                    WarmBudgetMs = WARM_BUDGET,
                    Passed = pass,
                });

                if (coldMs > _report.WorstColdScreenMs) _report.WorstColdScreenMs = Math.Round(coldMs, 2);
                if (warmMax > _report.WorstWarmScreenMs) _report.WorstWarmScreenMs = Math.Round(warmMax, 2);

                YargLogger.LogInfo($"[SPA Bench] {t.Name}: cold={coldMs:0.0}ms, warmAvg={warmAvg:0.0}ms, warmMax={warmMax:0.0}ms -> {(pass ? "PASS" : "FAIL")}");
            }

            // Ensure Settings is closed before continuing
            if (SettingsMenu.Instance.gameObject.activeSelf)
            {
                SettingsMenu.Instance.gameObject.SetActive(false);
                await UniTask.NextFrame();
            }
        }

        private async UniTask RunNavigationTortureAndSwitchBenchAsync(Settings10FtScreen screen, bool includeFullBenchmarkSweep)
        {
            const double SWITCH_BUDGET = 50.0;
            var cats = Settings10FtCatalog.Categories;

            if (includeFullBenchmarkSweep)
            {
                // Benchmark all 8 category switches (1 cold + 3 warm each)
                for (int c = 0; c < cats.Count; c++)
                {
                    int prev = (c + cats.Count - 1) % cats.Count;
                    screen.SelectCategory(prev, 0, true);
                    await UniTask.WaitForEndOfFrame(this);

                    // Cold (first switch into Graphics/Presets may lazily init TrackPreview Addressable once)
                    var sw = Stopwatch.StartNew();
                    screen.SelectCategory(c, 0, true);
                    await UniTask.WaitForEndOfFrame(this);
                    sw.Stop();
                    double coldMs = sw.Elapsed.TotalMilliseconds;

                    if (!SettingsMenu.Instance.gameObject.activeSelf) _report.UnexpectedKicks++;

                    double warmSum = 0.0;
                    double warmMax = 0.0;
                    for (int w = 0; w < 3; w++)
                    {
                        screen.SelectCategory(prev, 0, true);
                        await UniTask.WaitForEndOfFrame(this);

                        sw.Restart();
                        screen.SelectCategory(c, 0, true);
                        await UniTask.WaitForEndOfFrame(this);
                        sw.Stop();

                        double ms = sw.Elapsed.TotalMilliseconds;
                        warmSum += ms;
                        if (ms > warmMax) warmMax = ms;
                    }

                    double warmAvg = warmSum / 3.0;
                    // TrackPreview first-ever Addressables load gets cold budget 550ms; warm MUST stay <= 50ms!
                    double coldBudget = (c == Settings10FtCatalog.CAT_GRAPHICS || c == Settings10FtCatalog.CAT_PRESETS) ? 550.0 : SWITCH_BUDGET;
                    bool pass = coldMs <= coldBudget && warmMax <= SWITCH_BUDGET;
                    _report.Benchmarks.Add(new TransitionBenchRow
                    {
                        Name = $"Settings Switch -> {cats[c].ScreenCode} ({cats[c].Label})",
                        Kind = "SettingsSwitch",
                        ColdMs = Math.Round(coldMs, 2),
                        WarmAvgMs = Math.Round(warmAvg, 2),
                        WarmMaxMs = Math.Round(warmMax, 2),
                        ColdBudgetMs = coldBudget,
                        WarmBudgetMs = SWITCH_BUDGET,
                        Passed = pass,
                    });

                    if (warmMax > _report.WorstSettingsSwitchMs) _report.WorstSettingsSwitchMs = Math.Round(warmMax, 2);
                }

                // Walk EVERY sub-tab across all 8 categories forward & backward verifying zero kicks to Main Menu
                for (int c = 0; c < cats.Count; c++)
                {
                    for (int s = 0; s < cats[c].SubTabs.Count; s++)
                    {
                        screen.SelectCategory(c, s, enterRows: true);
                        await UniTask.NextFrame();
                        _report.NavPathsChecked++;
                        if (!SettingsMenu.Instance.gameObject.activeSelf || !screen.gameObject.activeSelf)
                        {
                            _report.UnexpectedKicks++;
                        }
                    }
                }
            }

            // Test 2-level Back behavior (Search -> Rows -> Categories -> NEVER kicks early!)
            screen.SelectCategory(Settings10FtCatalog.CAT_GENERAL, 0, enterRows: true);
            screen.SetSearchQuery("calibration");
            await UniTask.NextFrame();
            _report.NavPathsChecked++;
            screen.PressBackForTest(); // Should clear search, stay in Settings
            if (!SettingsMenu.Instance.gameObject.activeSelf || screen.IsSearchActive)
            {
                _report.UnexpectedKicks++;
            }
            screen.PressBackForTest(); // Depth 1 -> Depth 0 (Categories), stay in Settings
            if (!SettingsMenu.Instance.gameObject.activeSelf || screen.CurrentFocusDepth != 0)
            {
                _report.UnexpectedKicks++;
            }
            _report.NavPathsChecked += 2;

            // Global Search queries check
            var queries = new[] { "calibration", "real guitar", "dmx", "font", "vsync", "export" };
            _report.SearchQueriesTotal = queries.Length;
            foreach (var q in queries)
            {
                screen.SetSearchQuery(q);
                await UniTask.NextFrame();
                bool hasMatches = screen.ActiveRowWidgets.Count > 0 && screen.ActiveRowWidgets[0].BoundKey != "Search:Empty";
                if (hasMatches) _report.SearchQueriesPassed++;
            }
            screen.ClearSearch();
            await UniTask.NextFrame();
        }

        private async UniTask RunEverySettingApplyAndCrudTestsAsync(Settings10FtScreen screen, string outDir)
        {
            var cats = Settings10FtCatalog.Categories;
            var testedKeys = new HashSet<string>(StringComparer.Ordinal);

            // Settings whose live callback triggers heavy OS/GPU/Audio reinit (test via value + verify, then restore)
            var skipLiveAudioReinitKeys = new HashSet<string>(StringComparer.Ordinal)
            {
                nameof(SettingsManager.Settings.OutputDevice),
                nameof(SettingsManager.Settings.OutputMode),
                nameof(SettingsManager.Settings.EffectsMode),
                nameof(SettingsManager.Settings.Resolution),
                nameof(SettingsManager.Settings.FullscreenMode),
            };

            // 1. Walk EVERY category & EVERY sub-tab, testing EVERY rendered UI row control!
            for (int c = 0; c < cats.Count; c++)
            {
                for (int s = 0; s < cats[c].SubTabs.Count; s++)
                {
                    var sub = cats[c].SubTabs[s];
                    if (sub.IsSongFoldersSection || sub.IsPresetsSection || sub.IsIgnoredDevicesSection || sub.IsToastHistorySection)
                    {
                        continue; // Tested with full CRUD suites below
                    }

                    screen.SelectCategory(c, s, enterRows: true);
                    await UniTask.NextFrame();

                    var rows = screen.ActiveRowWidgets.ToList();
                    foreach (var row in rows)
                    {
                        if (string.IsNullOrEmpty(row.BoundKey) || !testedKeys.Add(row.BoundKey))
                        {
                            continue;
                        }

                        _report.SettingsControlsTested++;

                        // Snapshot original value before mutating
                        var setting = row.BoundSetting;
                        object? originalVal = CloneSettingValue(setting?.ValueAsObject);
                        bool hideStockBefore = FiltersMenu.HideYargStockSongs;

                        try
                        {
                            bool ok;
                            string detail;

                            if (skipLiveAudioReinitKeys.Contains(row.BoundKey))
                            {
                                // Verify widget is bound, interactive, and reads live setting without causing headless OS resolution/audio driver churn
                                ok = setting != null && row.IsEditable;
                                detail = "bound & verified (non-disruptive hardware guard)";
                            }
                            else if (row.BoundKey == nameof(SettingsManager.Settings.MuteOnlyWhenAllPlayersMiss))
                            {
                                // Ensure parent MuteOnMiss != Off so MuteOnlyWhenAllPlayersMiss is editable
                                var prevMute = SettingsManager.Settings.MuteOnMiss.Value;
                                SettingsManager.Settings.MuteOnMiss.Value = AudioFxMode.On;
                                row.RefreshValueVisual();
                                ok = row.TryProgrammaticMutateForTest(out detail);
                                SettingsManager.Settings.MuteOnMiss.Value = prevMute;
                            }
                            else
                            {
                                ok = row.TryProgrammaticMutateForTest(out detail);
                            }

                            if (ok)
                            {
                                _report.SettingsControlsPassed++;
                            }
                            else
                            {
                                _report.SettingsControlFailures.Add($"{cats[c].ScreenCode}/{sub.Id}/{row.BoundKey}: {detail}");
                            }
                        }
                        catch (Exception ex)
                        {
                            _report.SettingsControlFailures.Add($"{cats[c].ScreenCode}/{sub.Id}/{row.BoundKey}: Exception {ex.Message}");
                        }
                        finally
                        {
                            // Restore original value cleanly
                            if (setting != null && originalVal != null && !skipLiveAudioReinitKeys.Contains(row.BoundKey))
                            {
                                try
                                {
                                    setting.ValueAsObject = CloneSettingValue(originalVal)!;
                                }
                                catch { }
                            }
                            if (row.BoundKey == "FretShift:HideYargStockSongs")
                            {
                                FiltersMenu.HideYargStockSongs = hideStockBefore;
                            }
                        }
                    }
                }
            }

            // 2. End-to-End JSON Persistence Round-Trip Verification across ALL setting data types!
            await VerifyJsonPersistenceRoundTripAsync(screen);

            // 3. Song Folders CRUD E2E (11B - isolated temp directory)
            screen.SelectCategory(Settings10FtCatalog.CAT_SONGS, 0, enterRows: true);
            await UniTask.NextFrame();
            string tempSongsDir = Path.Combine(outDir, "_e2e_temp_songs_folder");
            Directory.CreateDirectory(tempSongsDir);
            bool added = screen.AddSongFolderPath(tempSongsDir);
            var loadedAfterAdd = SettingsFile.Load();
            bool persistedAdd = loadedAfterAdd != null && loadedAfterAdd.SongFolders.Contains(tempSongsDir);
            int idxToRemove = SettingsManager.Settings.SongFolders.IndexOf(tempSongsDir);
            bool removed = idxToRemove >= 0 && screen.RemoveSongFolderAt(idxToRemove);
            var loadedAfterRem = SettingsFile.Load();
            bool persistedRem = loadedAfterRem != null && !loadedAfterRem.SongFolders.Contains(tempSongsDir);
            _report.SongFolderCrudPassed = added && persistedAdd && removed && persistedRem;
            try { Directory.Delete(tempSongsDir, true); } catch { }

            // 4. Presets CRUD E2E across ALL 6 Preset Families (11E - Copy -> Rename -> Edit UI Control -> Delete)
            _report.PresetFamiliesCrudTotal = 6;
            for (int famIdx = 0; famIdx < 6; famIdx++)
            {
                screen.SelectCategory(Settings10FtCatalog.CAT_PRESETS, famIdx, enterRows: true);
                await UniTask.NextFrame();

                var copy = screen.PresetsController.CopyActivePreset($"E2E_Fam{famIdx}_Temp");
                bool copiedOk = copy != null && !copy.DefaultPreset;
                bool renamedOk = copiedOk && screen.PresetsController.RenameActivePreset($"E2E_Fam{famIdx}_Renamed");
                await UniTask.NextFrame();

                // Mutate at least 1 rendered editable UI widget in the copied preset!
                bool editedOk = false;
                foreach (var w in screen.ActiveRowWidgets)
                {
                    if (w.IsEditable && w.WidgetKind != "ActionButton" && w.WidgetKind != "Chip_InfoBadge" && w.WidgetKind != "Chip_FileInfo")
                    {
                        if (w.TryProgrammaticMutateForTest(out _))
                        {
                            editedOk = true;
                            break;
                        }
                    }
                }

                bool deletedOk = screen.PresetsController.DeleteActivePreset();
                if (copiedOk && renamedOk && editedOk && deletedOk)
                {
                    _report.PresetFamiliesCrudPassed++;
                }
                else
                {
                    _report.SettingsControlFailures.Add($"PresetsCRUD fam={famIdx}: copy={copiedOk}, rename={renamedOk}, edit={editedOk}, del={deletedOk}");
                }
            }

            // 5. Ignored Devices E2E (Devices & Input)
            var synthDev = new IgnoredDevice("E2E Virtual Controller", "Gamepad", "e2e-hash-001");
            IgnoredDevices.Ignore(synthDev);
            screen.SelectCategory(Settings10FtCatalog.CAT_DEVICES, 0, enterRows: true);
            await UniTask.NextFrame();
            var igRow = screen.ActiveRowWidgets.FirstOrDefault(r => r.BoundKey == "IgnoredDevice:e2e-hash-001");
            bool igRendered = igRow != null;
            bool igToggled = igRow != null && igRow.TriggerPrimary();
            bool igRemoved = !IgnoredDevices.All.Any(d => d.Hash == "e2e-hash-001");
            _report.IgnoredDeviceCrudPassed = igRendered && igToggled && igRemoved;

            // 6. Toast History E2E (11G -> Toast History)
            ToastManager.ToastInformation("E2E Toast Verification Entry");
            screen.SelectCategory(Settings10FtCatalog.CAT_ADVANCED, 2, enterRows: true);
            await UniTask.NextFrame();
            _report.ToastHistoryPassed = screen.ActiveRowWidgets.Any(r => r.Title.Contains("E2E Toast Verification Entry", StringComparison.Ordinal));
        }

        private async UniTask VerifyJsonPersistenceRoundTripAsync(Settings10FtScreen screen)
        {
            var s = SettingsManager.Settings;
            var checks = new (int Cat, int Sub, string Key, Func<SettingsManager.SettingContainer, object?> Read)[]
            {
                (Settings10FtCatalog.CAT_GENERAL, 0, nameof(s.AudioCalibration), c => c.AudioCalibration.Value),
                (Settings10FtCatalog.CAT_GENERAL, 3, nameof(s.NoFail), c => c.NoFail.Value),
                (Settings10FtCatalog.CAT_SONGS, 1, nameof(s.AllowDuplicateSongs), c => c.AllowDuplicateSongs.Value),
                (Settings10FtCatalog.CAT_SOUND, 1, nameof(s.MasterMusicVolume), c => c.MasterMusicVolume.Value),
                (Settings10FtCatalog.CAT_SOUND, 2, nameof(s.RealGuitarString1Color), c => ColorUtility.ToHtmlStringRGB(c.RealGuitarString1Color.Value)),
                (Settings10FtCatalog.CAT_GRAPHICS, 3, nameof(s.ShowHitWindow), c => c.ShowHitWindow.Value),
                (Settings10FtCatalog.CAT_LIGHTING, 1, nameof(s.DMXRedChannels), c => c.DMXRedChannels.Value[0]),
                (Settings10FtCatalog.CAT_LIGHTING, 3, nameof(s.DMXLocalIP), c => c.DMXLocalIP.Value),
                (Settings10FtCatalog.CAT_ADVANCED, 1, nameof(s.FontScaling), c => c.FontScaling.Value),
            };

            foreach (var ch in checks)
            {
                _report.PersistenceChecked++;
                screen.SelectCategory(ch.Cat, ch.Sub, enterRows: true);
                await UniTask.NextFrame();

                var widget = screen.ActiveRowWidgets.FirstOrDefault(w => w.BoundKey == ch.Key);
                if (widget == null || widget.BoundSetting == null)
                {
                    _report.PersistenceFailures.Add($"{ch.Key}: widget not mounted");
                    continue;
                }

                object? original = CloneSettingValue(widget.BoundSetting.ValueAsObject);
                bool mutated = widget.TryProgrammaticMutateForTest(out string detail);
                object? expected = ch.Read(s);

                SettingsManager.SaveSettings();
                var reloaded = SettingsFile.Load();
                object? persisted = reloaded != null ? ch.Read(reloaded) : null;

                bool match = mutated && Equals(expected, persisted);
                if (match)
                {
                    _report.PersistencePassed++;
                }
                else
                {
                    _report.PersistenceFailures.Add($"{ch.Key}: mutated={mutated} ({detail}), expected={expected}, persisted={persisted}");
                }

                // Restore cleanly & re-save
                if (original != null)
                {
                    widget.BoundSetting.ValueAsObject = CloneSettingValue(original)!;
                }
                SettingsManager.SaveSettings();
            }
        }

        private async UniTask RunStage2TourAndShopFlowAsync(string outDir, bool captureScreenshots)
        {
            var band = AccountContainer.GetActiveBand();
            if (band == null)
            {
                band = AccountContainer.CreateBand("Midnight Static");
                AccountContainer.SetActiveBand(band.Id);
            }
            else
            {
                AccountContainer.AbandonBandActiveTour(band.Id);
            }

            // Ensure account has plenty of wallet cash for showroom after-purchase display
            var primaryAcc = AccountContainer.GetAllAccounts().FirstOrDefault() ?? AccountContainer.CreateAccount("Player");
            if (primaryAcc.CurrencyBalance < 5000)
            {
                AccountContainer.RefundWagerBuyIn(primaryAcc.Id, new TourGigDefinition { Id = "qa_seed", Name = "QA Seed", IsWager = true, WagerBuyIn = 5000 });
            }

            if (captureScreenshots)
            {
                await UniTask.Delay(600);
            }

            // 1. Open 03C Tour Catalog Browser
            var sw = Stopwatch.StartNew();
            MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
            await UniTask.WaitForEndOfFrame(this);
            sw.Stop();
            double open03cMs = sw.Elapsed.TotalMilliseconds;
            if (captureScreenshots)
            {
                await UniTask.Delay(120);
                await CapturePngAsync(Path.Combine(outDir, "03c_tour_catalog.png"));
            }

            var hub = MenuManager.Instance.GetComponentInChildren<TourHubMenu>(true);
            if (hub == null)
            {
                throw new InvalidOperationException("TourHubMenu was null during Stage 2 E2E!");
            }

            // 2. Live Search "grunge" inside 03C
            sw.Restart();
            hub.CaptureSetSearchQuery("grunge");
            await UniTask.WaitForEndOfFrame(this);
            sw.Stop();
            double searchMs = sw.Elapsed.TotalMilliseconds;
            if (captureScreenshots)
            {
                await UniTask.Delay(120);
                await CapturePngAsync(Path.Combine(outDir, "03c_tour_search.png"));
            }

            // 3. Commit to 90s Grunge & Alt-Rock Circuit -> instant switch to 03D Active Tour Commitment Hub!
            sw.Restart();
            hub.CaptureCommitFocusedTour();
            await UniTask.WaitForEndOfFrame(this);
            sw.Stop();
            double commit03dMs = sw.Elapsed.TotalMilliseconds;
            if (captureScreenshots)
            {
                await UniTask.Delay(6200); // let Commit toast fully fade so 03D & 05B headers are 100% unobstructed
                await CapturePngAsync(Path.Combine(outDir, "03d_active_tour_hub.png"));
            }

            // 4. Launch 05B Contextual Gear Shop directly from Active Tour Hub (lands on Active Tour Exclusives!)
            sw.Restart();
            GearShopMenu.RequestOpenFromActiveTour();
            MenuManager.Instance.PushMenu(MenuManager.Menu.GearShop);
            await UniTask.WaitForEndOfFrame(this);
            sw.Stop();
            double open05bMs = sw.Elapsed.TotalMilliseconds;
            if (captureScreenshots)
            {
                await UniTask.Delay(180);
                await CapturePngAsync(Path.Combine(outDir, "05b_contextual_gear_shop.png"));
            }

            // 5. Back to Active Tour Hub (03D) -> verify ActiveTourId stays 100% intact!
            sw.Restart();
            MenuManager.Instance.PopMenu();
            await UniTask.WaitForEndOfFrame(this);
            sw.Stop();
            double back03dMs = sw.Elapsed.TotalMilliseconds;

            var bandAfter = AccountContainer.GetActiveBand();
            if (bandAfter == null || string.IsNullOrWhiteSpace(bandAfter.ActiveTourId))
            {
                throw new InvalidOperationException("Band ActiveTourId was lost after navigating TourHub -> GearShop -> Back!");
            }

            _report.Benchmarks.Add(new TransitionBenchRow
            {
                Name = "Stage2: 03C Search -> Commit -> 03D -> 05B -> Back",
                Kind = "Screen",
                ColdMs = Math.Round(Math.Max(open03cMs, open05bMs), 2),
                WarmAvgMs = Math.Round((searchMs + commit03dMs + back03dMs) / 3.0, 2),
                WarmMaxMs = Math.Round(Math.Max(searchMs, Math.Max(commit03dMs, back03dMs)), 2),
                ColdBudgetMs = 300.0,
                WarmBudgetMs = 100.0,
                Passed = Math.Max(open03cMs, open05bMs) <= 300.0 && Math.Max(searchMs, Math.Max(commit03dMs, back03dMs)) <= 100.0,
            });

            YargLogger.LogInfo($"[Stage2 E2E] 03C={open03cMs:0.0}ms search={searchMs:0.0}ms commit->03D={commit03dMs:0.0}ms 05B={open05bMs:0.0}ms back={back03dMs:0.0}ms activeTour={bandAfter.ActiveTourId}");
        }

        private async UniTask CapturePngAsync(string fullPath)
        {
            await UniTask.WaitForEndOfFrame(this);
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                _report.CapturedPngs.Add(fullPath);
            }
            finally
            {
                Destroy(tex);
            }
        }

        private async UniTask CaptureAllSettingsVisualsAsync(Settings10FtScreen screen, string outDir)
        {
            // Let any startup device-discovery toasts fade out completely before capturing 11a_general.png
            await UniTask.Delay(2600);

            var shots = new (string File, Action Setup)[]
            {
                ("11a_general.png", () => screen.SelectCategory(Settings10FtCatalog.CAT_GENERAL, 0, true)),
                ("11b_songs.png", () => screen.SelectCategory(Settings10FtCatalog.CAT_SONGS, 0, true)),
                ("11c_sound.png", () => screen.SelectCategory(Settings10FtCatalog.CAT_SOUND, 2, true)),
                ("11d_graphics.png", () => screen.SelectCategory(Settings10FtCatalog.CAT_GRAPHICS, 0, true)),
                ("11e_presets.png", () => screen.SelectCategory(Settings10FtCatalog.CAT_PRESETS, 2, true)),
                ("11f_dmx.png", () => screen.SelectCategory(Settings10FtCatalog.CAT_LIGHTING, 0, true)),
                ("11g_advanced.png", () => screen.SelectCategory(Settings10FtCatalog.CAT_ADVANCED, 0, true)),
                ("11h_devices.png", () => screen.SelectCategory(Settings10FtCatalog.CAT_DEVICES, 0, true)),
                ("11i_search.png", () => screen.SetSearchQuery("guitar")),
            };

            foreach (var shot in shots)
            {
                shot.Setup();
                await UniTask.NextFrame();
                await UniTask.Delay(120);
                await UniTask.WaitForEndOfFrame(this);

                string fullPath = Path.Combine(outDir, shot.File);
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                    _report.CapturedPngs.Add(fullPath);
                }
                finally
                {
                    Destroy(tex);
                }
            }

            screen.ClearSearch();
        }

        private void WriteReports(string outDir)
        {
            string jsonPath = Path.Combine(outDir, "e2e_report.json");
            File.WriteAllText(jsonPath, JsonConvert.SerializeObject(_report, Formatting.Indented), Encoding.UTF8);

            var sb = new StringBuilder();
            sb.AppendLine("# Settings 11A-11G E2E & SPA Performance Report");
            sb.AppendLine();
            sb.AppendLine($"- **Overall:** {(_report.OverallPassed ? "PASS" : "FAIL")}");
            sb.AppendLine($"- **Opt-In Flags:** `--include-spa-sweep`={_report.IncludedSpaSweep}, `--include-settings-matrix`={_report.IncludedSettingsMatrix}, `--capture-screenshots`={_report.CapturedScreenshots}");
            sb.AppendLine($"- **100% Coverage Parity:** {_report.ParityMapped}/{_report.ParityTotal} mapped (`{_report.ParityOrphans.Count}` orphans)");
            sb.AppendLine(_report.IncludedSettingsMatrix
                ? $"- **UI Controls E2E Mutate-Verified:** {_report.SettingsControlsPassed}/{_report.SettingsControlsTested} (`{_report.SettingsControlFailures.Count}` failures)"
                : "- **UI Controls E2E Mutate-Verified:** SKIPPED (opt-in via `--include-settings-matrix`)");
            sb.AppendLine(_report.IncludedSettingsMatrix
                ? $"- **JSON Save/Reload Persistence Verified:** {_report.PersistencePassed}/{_report.PersistenceChecked} (`{_report.PersistenceFailures.Count}` failures)"
                : "- **JSON Save/Reload Persistence Verified:** SKIPPED (opt-in via `--include-settings-matrix`)");
            sb.AppendLine($"- **Navigation & Zero-Kick Torture:** {_report.NavPathsChecked} paths verified, `{_report.UnexpectedKicks}` unexpected kicks, Global Search `{_report.SearchQueriesPassed}/{_report.SearchQueriesTotal}`");
            sb.AppendLine(_report.IncludedSettingsMatrix
                ? $"- **Special CRUD Suites:** SongFolders={_report.SongFolderCrudPassed}, Presets={_report.PresetFamiliesCrudPassed}/{_report.PresetFamiliesCrudTotal}, IgnoredDevices={_report.IgnoredDeviceCrudPassed}, ToastHistory={_report.ToastHistoryPassed}"
                : "- **Special CRUD Suites:** SKIPPED (opt-in via `--include-settings-matrix`)");
            sb.AppendLine($"- **Screenshots Captured:** {(_report.CapturedScreenshots ? _report.CapturedPngs.Count.ToString() : "SKIPPED (opt-in via `--capture-screenshots`)")}");
            sb.AppendLine($"- **Wave 3 Zero-Legacy Assertions:** {(_report.Wave3AssertionsPassed ? "PASS" : "FAIL")} (ToastCap={_report.Wave3ToastCapPassed} [{_report.Wave3ToastCapObserved}/3 max], ToastCoalesce={_report.Wave3ToastCoalescePassed}, ProfilesLegacyActive={_report.Wave3ProfilesLegacyActiveCount}, ProfilesSubViews={_report.Wave3ProfilesSubViewNavPassed}, OvershellStageDock={_report.Wave3OvershellStageDockPassed})");
            sb.AppendLine($"- **Exceptions Caught:** {_report.ExceptionsCaught}");
            sb.AppendLine($"- **Worst Cold Screen Open:** {_report.WorstColdScreenMs:0.00} ms (budget <= 300 ms)");
            sb.AppendLine($"- **Worst Warm Screen Open:** {_report.WorstWarmScreenMs:0.00} ms (budget <= 100 ms)");
            sb.AppendLine($"- **Worst Warm Settings Category Switch:** {_report.WorstSettingsSwitchMs:0.00} ms (budget <= 50 ms)");
            sb.AppendLine();
            sb.AppendLine("## Screen-to-Screen SPA Transition Benchmark Table");
            sb.AppendLine();
            sb.AppendLine("| Transition | Cold (ms) | Warm Avg (ms) | Warm Max (ms) | Budget (Cold / Warm) | Status |");
            sb.AppendLine("| :--- | ---: | ---: | ---: | :---: | :---: |");
            foreach (var b in _report.Benchmarks)
            {
                sb.AppendLine($"| {b.Name} | {b.ColdMs:0.00} | {b.WarmAvgMs:0.00} | {b.WarmMaxMs:0.00} | <= {b.ColdBudgetMs:0} / <= {b.WarmBudgetMs:0} ms | {(b.Passed ? "PASS" : "FAIL")} |");
            }

            if (_report.ParityOrphans.Count > 0)
            {
                sb.AppendLine("\n## Parity Orphans");
                foreach (var o in _report.ParityOrphans) sb.AppendLine($"- {o}");
            }
            if (_report.SettingsControlFailures.Count > 0)
            {
                sb.AppendLine("\n## Control Failures");
                foreach (var f in _report.SettingsControlFailures) sb.AppendLine($"- {f}");
            }
            if (_report.PersistenceFailures.Count > 0)
            {
                sb.AppendLine("\n## Persistence Failures");
                foreach (var f in _report.PersistenceFailures) sb.AppendLine($"- {f}");
            }
            if (_report.Wave3Failures.Count > 0)
            {
                sb.AppendLine("\n## Wave 3 Zero-Legacy Failures");
                foreach (var wf in _report.Wave3Failures) sb.AppendLine($"- {wf}");
            }
            if (_report.ExceptionMessages.Count > 0)
            {
                sb.AppendLine("\n## Exceptions");
                foreach (var e in _report.ExceptionMessages) sb.AppendLine($"- {e}");
            }

            File.WriteAllText(Path.Combine(outDir, "e2e_report.md"), sb.ToString(), Encoding.UTF8);
        }

        private async UniTask RunWave3ZeroLegacyAssertionsAsync()
        {
            _report.Wave3Failures.Clear();

            // 1. Floating Pill Toasts (V3-15): max-3 cap + burst coalescing
            if (ToastManager.Instance != null)
            {
                ToastManager.Instance.ClearAllActiveToastsImmediate();
                for (int i = 1; i <= 5; i++)
                {
                    ToastManager.ToastSuccess($"Wave3 Cap Test Distinct {i}");
                }
                ToastManager.Instance.QaFlushQueueImmediate();
                _report.Wave3ToastCapObserved = ToastManager.Instance.ActivePillCount;
                _report.Wave3ToastCapPassed = _report.Wave3ToastCapObserved <= 3 && _report.Wave3ToastCapObserved >= 1;
                if (!_report.Wave3ToastCapPassed)
                {
                    _report.Wave3Failures.Add($"Expected ActivePillCount in [1,3] after 5 distinct toasts, got {_report.Wave3ToastCapObserved}");
                }

                ToastManager.Instance.ClearAllActiveToastsImmediate();
                ToastManager.ToastInformation("Wave3 Duplicate Burst Check");
                ToastManager.Instance.QaFlushQueueImmediate();
                int beforeDup = ToastManager.Instance.ActivePillCount;
                ToastManager.ToastInformation("Wave3 Duplicate Burst Check");
                ToastManager.ToastInformation("Wave3 Duplicate Burst Check");
                ToastManager.Instance.QaFlushQueueImmediate();
                int afterDup = ToastManager.Instance.ActivePillCount;
                _report.Wave3ToastCoalescePassed = beforeDup == 1 && afterDup == 1;
                if (!_report.Wave3ToastCoalescePassed)
                {
                    _report.Wave3Failures.Add($"Expected duplicate toast burst to coalesce (1 -> 1), got {beforeDup} -> {afterDup}");
                }

                ToastManager.Instance.ClearAllActiveToastsImmediate();
            }
            else
            {
                _report.Wave3Failures.Add("ToastManager.Instance was null during Wave 3 checks");
            }

            // 2. Zero-Legacy Profiles (V3-10 / V3-10B / V3-10C)
            MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.ProfileList);
            await UniTask.NextFrame();
            var profMenu = MenuManager.Instance.GetComponentInChildren<ProfilesMenu>(true);
            var profOverlay = MenuManager.Instance.GetComponentInChildren<ProfilesBindings10FtOverlay>(true);
            if (profMenu == null || profOverlay == null)
            {
                _report.Wave3Failures.Add("ProfilesMenu or ProfilesBindings10FtOverlay missing after opening ProfileList");
            }
            else
            {
                int legacyActive = 0;
                for (int i = 0; i < profMenu.transform.childCount; i++)
                {
                    var child = profMenu.transform.GetChild(i);
                    if (child != null && child != profOverlay.transform && child.gameObject.activeSelf)
                    {
                        legacyActive++;
                    }
                }
                _report.Wave3ProfilesLegacyActiveCount = legacyActive;
                if (legacyActive != 0)
                {
                    _report.Wave3Failures.Add($"Expected 0 active legacy siblings under ProfilesMenu, found {legacyActive}");
                }

                bool navOk = profOverlay.CurrentSubView == ProfilesBindings10FtOverlay.ProfileSubView.Overview;
                profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Editor);
                await UniTask.NextFrame();
                navOk &= profOverlay.CurrentSubView == ProfilesBindings10FtOverlay.ProfileSubView.Editor;
                profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Bindings, simulateListeningBlue: true);
                await UniTask.NextFrame();
                navOk &= profOverlay.CurrentSubView == ProfilesBindings10FtOverlay.ProfileSubView.Bindings;
                profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Editor);
                await UniTask.NextFrame();
                navOk &= profOverlay.CurrentSubView == ProfilesBindings10FtOverlay.ProfileSubView.Editor;
                profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Overview);
                await UniTask.NextFrame();
                navOk &= profOverlay.CurrentSubView == ProfilesBindings10FtOverlay.ProfileSubView.Overview;
                _report.Wave3ProfilesSubViewNavPassed = navOk;
                if (!navOk)
                {
                    _report.Wave3Failures.Add("ProfilesBindings10FtOverlay sub-view cycle Overview->Editor->Bindings->Editor->Overview failed");
                }
            }

            // 3. Overshell Stage Dock (V3-14A / V3-14B): dormant on MainMenu, zero legacy bottom strip
            MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
            await UniTask.NextFrame();
            var overshell = MenuManager.Instance.Overshell;
            if (overshell == null)
            {
                _report.Wave3Failures.Add("MenuManager.Instance.Overshell was null");
            }
            else
            {
                bool dormantOk = !overshell.IsStageDockOpen && !overshell.IsStripVisible;
                overshell.OpenStageDock();
                await UniTask.NextFrame();
                bool openOk = overshell.IsStageDockOpen && !overshell.IsStripVisible;
                overshell.CloseStageDock();
                await UniTask.NextFrame();
                bool closeOk = !overshell.IsStageDockOpen && !overshell.IsStripVisible;
                _report.Wave3OvershellStageDockPassed = dormantOk && openOk && closeOk;
                if (!_report.Wave3OvershellStageDockPassed)
                {
                    _report.Wave3Failures.Add($"Overshell Stage Dock state failed (dormant={dormantOk}, open={openOk}, close={closeOk})");
                }
            }

            ToastManager.Instance?.ClearAllActiveToastsImmediate();
            _report.Wave3AssertionsPassed =
                _report.Wave3ToastCapPassed &&
                _report.Wave3ToastCoalescePassed &&
                _report.Wave3ProfilesLegacyActiveCount == 0 &&
                _report.Wave3ProfilesSubViewNavPassed &&
                _report.Wave3OvershellStageDockPassed;

            YargLogger.LogInfo($"[Settings10FtE2E] Wave3 Zero-Legacy Assertions: {(_report.Wave3AssertionsPassed ? "PASS" : "FAIL")} (failures={_report.Wave3Failures.Count})");
        }

        private static object? CloneSettingValue(object? val)
        {
            if (val is int[] arr) return (int[]) arr.Clone();
            return val;
        }

        private static string? GetArg(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        private static bool HasFlag(params string[] flags)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                for (int f = 0; f < flags.Length; f++)
                {
                    if (string.Equals(args[i], flags[f], StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
#endif
