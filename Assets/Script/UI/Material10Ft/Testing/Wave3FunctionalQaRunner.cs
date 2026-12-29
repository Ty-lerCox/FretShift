#nullable enable
#if UNITY_EDITOR || YARG_DEV_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Helpers;
using YARG.Input;
using YARG.Input.Bindings;
using YARG.Menu;
using YARG.Menu.Overshell;
using YARG.Menu.Persistent;
using YARG.Menu.ProfileList;
using YARG.Player;

namespace YARG.UI.Material10Ft.Testing
{
    /// <summary>
    /// Dev-only automated behavioral E2E test for the Zero-Fake-Widgets overhaul of
    /// Profiles, Profile Editor, Input Bindings Remapper, and Stage Dock Overshell.
    /// Completely dormant unless <c>-yarg-qa-wave3-functional &lt;outDir&gt;</c> is supplied.
    /// Must only be run with an isolated <c>-persistent-data-path</c>.
    /// </summary>
    public sealed class Wave3FunctionalQaRunner : MonoBehaviour
    {
        private sealed class CheckResult
        {
            public string Name = string.Empty;
            public bool Passed;
            public string Detail = string.Empty;
        }

        private sealed class SuiteReport
        {
            public bool AllPassed;
            public int TotalChecks;
            public int PassedChecks;
            public int ExceptionCount;
            public int ProfilesLegacyActive;
            public int OvershellLegacyActive;
            public List<CheckResult> Checks = new();
            public List<string> Exceptions = new();
            public List<string> Screenshots = new();
        }

        private static bool _started;
        private readonly SuiteReport _report = new();

        public static bool TryStartFromCommandLine()
        {
            if (_started) return false;
            string? outDir = GetArg("-yarg-qa-wave3-functional");
            if (string.IsNullOrWhiteSpace(outDir)) return false;

            _started = true;
            var host = new GameObject("Wave3FunctionalQaRunner");
            DontDestroyOnLoad(host);
            var runner = host.AddComponent<Wave3FunctionalQaRunner>();
            runner.RunAsync(outDir!).Forget();
            return true;
        }

        private void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception)
            {
                _report.ExceptionCount++;
                _report.Exceptions.Add($"{condition} | {stackTrace}");
            }
        }

        private void AssertCheck(string name, bool passed, string detail)
        {
            _report.Checks.Add(new CheckResult { Name = name, Passed = passed, Detail = detail });
            YargLogger.LogInfo($"[Wave3FunctionalQA] {(passed ? "PASS" : "FAIL")} :: {name} :: {detail}");
        }

        private async UniTaskVoid RunAsync(string outDir)
        {
            int exitCode = 0;
            Application.logMessageReceived += OnLogMessage;

            try
            {
                Directory.CreateDirectory(outDir);
                YargLogger.LogInfo($"[Wave3FunctionalQA] Starting suite -> {outDir}");

                await UniTask.WaitUntil(() =>
                    MenuManager.Instance != null &&
                    !LoadingScreen.IsActive &&
                    AccountContainer.IsInitialized);

                for (int i = 0; i < 6; i++)
                {
                    await UniTask.Delay(150);
                    if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
                    {
                        DialogManager.Instance.ClearDialog();
                    }
                }

                // Let boot toasts fade cleanly
                await UniTask.Delay(4800);
                ToastManager.Instance?.ClearAllActiveToastsImmediate();

                // Seed an account inside isolated temp data for linked wallet display
                if (AccountContainer.GetAllAccounts().Count == 0)
                {
                    AccountContainer.CreateAccount("Session Artist");
                }

                // -----------------------------------------------------------------
                // TEST 1: Brand-new profile creation + custom text Rename + disk check
                // -----------------------------------------------------------------
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.ProfileList);
                await UniTask.Delay(350);

                var profOverlay = MenuManager.Instance.GetComponentInChildren<ProfilesBindings10FtOverlay>(true);
                AssertCheck("ProfilesOverlayPresent", profOverlay != null, profOverlay != null ? "Found ProfilesBindings10FtOverlay" : "Missing overlay");
                if (profOverlay == null)
                {
                    exitCode = 1;
                    return;
                }

                // Check legacy Profiles children are inactive
                var profMenuComp = MenuManager.Instance.GetComponentInChildren<ProfilesMenu>(true);
                int profLegacyActive = 0;
                if (profMenuComp != null)
                {
                    for (int i = 0; i < profMenuComp.transform.childCount; i++)
                    {
                        var ch = profMenuComp.transform.GetChild(i);
                        if (ch.gameObject.activeSelf &&
                            !ch.name.Contains("Material10FtHost") &&
                            !string.Equals(ch.name, "ProfilesBindings10FtOverlay", StringComparison.Ordinal))
                        {
                            profLegacyActive++;
                        }
                    }
                }
                _report.ProfilesLegacyActive = profLegacyActive;
                AssertCheck("ProfilesZeroLegacy", profLegacyActive == 0, $"ProfilesLegacyActive={profLegacyActive}");

                var qaProf = new YargProfile
                {
                    Name = "Temp Unrenamed",
                    GameMode = GameMode.Vocals,
                    CurrentInstrument = Instrument.Vocals,
                    CurrentDifficulty = Difficulty.Expert,
                    NoteSpeed = 5f,
                    HighwayLength = 1f,
                };
                PlayerContainer.AddProfile(qaProf);
                PlayerContainer.SaveProfiles();
                var defaultAcc = AccountContainer.GetAllAccounts().FirstOrDefault();
                if (defaultAcc != null) AccountContainer.SetSessionAccount(qaProf.Id, defaultAcc.Id, saveAsDefault: true);

                profOverlay.QaSelectProfile(qaProf);
                profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Overview);
                await UniTask.Delay(250);
                ToastManager.Instance?.ClearAllActiveToastsImmediate();
                await CaptureAsync(Path.Combine(outDir, "v3_10_overview_fixed.png"));

                // Open Editor and Rename Modal
                profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Editor);
                await UniTask.Delay(220);
                profOverlay.QaOpenRenameModal();
                await UniTask.Delay(220);
                bool modalOpened = profOverlay.QaIsRenameModalOpen();
                AssertCheck("RenameModalOpens", modalOpened, $"modalOpen={modalOpened}");
                ToastManager.Instance?.ClearAllActiveToastsImmediate();
                await CaptureAsync(Path.Combine(outDir, "v3_10b_rename_modal_fixed.png"));

                bool submitted = profOverlay.QaSubmitRename("QA Custom Rocker");
                await UniTask.Delay(150);
                string profilesJsonPath = Path.Combine(PlayerContainer.ProfilesDirectory, "profiles.json");
                string profilesJson = File.Exists(profilesJsonPath) ? File.ReadAllText(profilesJsonPath) : string.Empty;
                bool persistedOnDisk = profilesJson.Contains("QA Custom Rocker", StringComparison.Ordinal);
                AssertCheck(
                    "RenameCustomTextAndPersist",
                    submitted && qaProf.Name == "QA Custom Rocker" && persistedOnDisk,
                    $"submitted={submitted}, prof.Name={qaProf.Name}, onDisk={persistedOnDisk}");

                // -----------------------------------------------------------------
                // TEST 2: Instrument switch -> VocalRangeCard visibility & picker routing
                // -----------------------------------------------------------------
                qaProf.GameMode = GameMode.Vocals;
                qaProf.CurrentInstrument = Instrument.Vocals;
                profOverlay.QaSelectProfile(qaProf);
                profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Editor);
                await UniTask.Delay(220);
                bool voxVisible = profOverlay.QaIsVocalRangeCardVisible();
                string voxPicker = profOverlay.QaGetDevicePickerKindForActiveProfile();
                ToastManager.Instance?.ClearAllActiveToastsImmediate();
                await CaptureAsync(Path.Combine(outDir, "v3_10b_editor_vocals_fixed.png"));

                qaProf.GameMode = GameMode.FiveFretGuitar;
                qaProf.CurrentInstrument = Instrument.FiveFretGuitar;
                profOverlay.QaSelectProfile(qaProf);
                await UniTask.Delay(220);
                bool gtrHidden = !profOverlay.QaIsVocalRangeCardVisible();
                string gtrPicker = profOverlay.QaGetDevicePickerKindForActiveProfile();
                ToastManager.Instance?.ClearAllActiveToastsImmediate();
                await CaptureAsync(Path.Combine(outDir, "v3_10b_editor_guitar_fixed.png"));

                qaProf.GameMode = GameMode.ProGuitar;
                qaProf.CurrentInstrument = Instrument.ProGuitar_22Fret;
                profOverlay.QaSelectProfile(qaProf);
                await UniTask.Delay(180);
                bool rgHidden = !profOverlay.QaIsVocalRangeCardVisible();
                string rgPicker = profOverlay.QaGetDevicePickerKindForActiveProfile();

                qaProf.GameMode = GameMode.Vocals;
                qaProf.CurrentInstrument = Instrument.Vocals;
                profOverlay.QaSelectProfile(qaProf);
                await UniTask.Delay(180);
                bool voxRestored = profOverlay.QaIsVocalRangeCardVisible();

                AssertCheck(
                    "VocalRangeConditionalAndPickerRouting",
                    voxVisible && voxPicker == "Mic" && gtrHidden && gtrPicker == "Controller" && rgHidden && rgPicker == "RealGuitar" && voxRestored,
                    $"voxVis={voxVisible}({voxPicker}), gtrHid={gtrHidden}({gtrPicker}), rgHid={rgHidden}({rgPicker}), voxBack={voxRestored}");

                // -----------------------------------------------------------------
                // TEST 3: Real BindingsContainer add/remove, copy-on-write mutation, clear, reset & disk persistence
                // -----------------------------------------------------------------
                qaProf.GameMode = GameMode.FiveFretGuitar;
                qaProf.CurrentInstrument = Instrument.FiveFretGuitar;
                profOverlay.QaSelectProfile(qaProf);
                profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Bindings);
                await UniTask.Delay(250);

                var testDev = InputSystem.devices.FirstOrDefault(d => d != null && d is Keyboard && !IgnoredDevices.IsIgnored(d))
                              ?? InputSystem.devices.FirstOrDefault(d => d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d));
                AssertCheck("HasRealInputDeviceForBindings", testDev != null, testDev != null ? testDev.displayName : "No device found");

                if (testDev != null)
                {
                    bool bound = profOverlay.QaBindControllerForTest(testDev);
                    var devInfo = BindingsContainer.GetDeviceInfoForProfile(qaProf);
                    bool containsAfterBind = devInfo != null && devInfo.ContainsController(testDev);

                    string testCtrlPath = testDev is Keyboard ? "z" : "buttonSouth";
                    string testCtrlDisp = testDev is Keyboard ? "Z" : "South";
                    bool mutated = profOverlay.QaMutateBindingForTest(testDev, ActionStrings.FIVE_FRET_GREEN, testCtrlPath, testCtrlDisp);
                    await UniTask.Delay(180);
                    string afterMutateDisp = profOverlay.QaGetBindingDisplay(ActionStrings.FIVE_FRET_GREEN);
                    ToastManager.Instance?.ClearAllActiveToastsImmediate();
                    await CaptureAsync(Path.Combine(outDir, "v3_10c_bindings_fixed.png"));

                    // Verify bindings.json on disk contains the mutated control path and copy-on-write set
                    string bindingsPath = Path.Combine(PlayerContainer.ProfilesDirectory, "bindings.json");
                    string bindingsJson = File.Exists(bindingsPath) ? File.ReadAllText(bindingsPath) : string.Empty;
                    bool savedOnDisk = bindingsJson.Contains("Copy of", StringComparison.OrdinalIgnoreCase) &&
                                       bindingsJson.Contains(testCtrlPath, StringComparison.OrdinalIgnoreCase);

                    // Verify LoadBindings round-trip reads it back intact
                    BindingsContainer.LoadBindings();
                    var reloadedDevInfo = BindingsContainer.GetDeviceInfoForProfile(qaProf);
                    var reloadedFamily = LayoutHelper.InputDeviceToControllerFamily(testDev);
                    var reloadedSet = reloadedDevInfo?.AllPreferredBindingSets
                        .FirstOrDefault(s => s != null && s.Mode == GameMode.FiveFretGuitar && s.ControllerFamily == reloadedFamily);
                    string reloadedGreen = string.Empty;
                    if (reloadedSet != null &&
                        reloadedSet.Bindings.TryGetValue(ActionStrings.FIVE_FRET_GREEN, out var gb) &&
                        gb is ReusableButtonBinding rbb &&
                        rbb.Bindings.Count > 0)
                    {
                        reloadedGreen = rbb.Bindings[0].ControlPath ?? string.Empty;
                    }
                    bool roundTripOk = string.Equals(reloadedGreen, testCtrlPath, StringComparison.OrdinalIgnoreCase);

                    // Re-attach live device reference after LoadBindings() disposed the old PlayerDeviceInfo
                    reloadedDevInfo?.AddController(testDev);

                    // Clear -> assert Unbound
                    bool cleared = profOverlay.QaClearBindingForTest(testDev, ActionStrings.FIVE_FRET_GREEN);
                    string afterClearDisp = profOverlay.QaGetBindingDisplay(ActionStrings.FIVE_FRET_GREEN);

                    // Reset to Device Defaults
                    bool resetOk = profOverlay.QaResetBindingsForTest(testDev);
                    string afterResetDisp = profOverlay.QaGetBindingDisplay(ActionStrings.FIVE_FRET_GREEN);

                    // Unbind cleanly
                    bool unbound = profOverlay.QaUnbindControllerForTest(testDev);
                    bool removedAfterUnbind = !BindingsContainer.GetDeviceInfoForProfile(qaProf).ContainsController(testDev);

                    AssertCheck(
                        "BindingsAddMutatePersistClearResetRemove",
                        bound && containsAfterBind && mutated && savedOnDisk && roundTripOk &&
                        cleared && afterClearDisp == "Unbound" && resetOk && afterResetDisp != "Unbound" && unbound && removedAfterUnbind,
                        $"bind={containsAfterBind}, mut={mutated}('{afterMutateDisp}'), disk={savedOnDisk}, reload='{reloadedGreen}', clear='{afterClearDisp}', reset='{afterResetDisp}', unbind={removedAfterUnbind}");
                }

                // -----------------------------------------------------------------
                // TEST 4: Stage Dock scrollable 5-profile Join Drawer, Seat, Cycle Instrument, Drop Out
                // -----------------------------------------------------------------
                MenuManager.Instance.PopMenu();
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                await UniTask.Delay(260);

                // Ensure no lingering seated players before testing 5 unseated profiles
                foreach (var p in PlayerContainer.Players.ToList())
                {
                    PlayerContainer.DisposePlayer(p);
                }

                string[] extraNames = { "Dock Tester One", "Dock Tester Two", "Dock Tester Three", "Dock Tester Four" };
                foreach (var n in extraNames)
                {
                    if (!PlayerContainer.Profiles.Any(p => p.Name == n))
                    {
                        PlayerContainer.AddProfile(new YargProfile
                        {
                            Name = n,
                            GameMode = GameMode.FiveFretGuitar,
                            CurrentInstrument = Instrument.FiveFretGuitar,
                            CurrentDifficulty = Difficulty.Hard,
                            NoteSpeed = 6f,
                        });
                    }
                }
                PlayerContainer.SaveProfiles();

                var overshell = MenuManager.Instance.Overshell;
                AssertCheck("OvershellPresent", overshell != null, overshell != null ? "Found OvershellStrip" : "Missing OvershellStrip");

                if (overshell != null)
                {
                    int overshellLegacy = 0;
                    for (int i = 0; i < overshell.transform.childCount; i++)
                    {
                        var ch = overshell.transform.GetChild(i);
                        if (ch.gameObject.activeSelf && ch.name.Contains("Legacy"))
                        {
                            overshellLegacy++;
                        }
                    }
                    _report.OvershellLegacyActive = overshellLegacy;
                    AssertCheck("OvershellZeroLegacy", overshellLegacy == 0, $"OvershellLegacyActive={overshellLegacy}");

                    var dock = overshell.StageDockOverlay;
                    dock.QaSetDockMode(StageDock10FtOverlay.DockMode.Join);
                    overshell.OpenStageDock();
                    await UniTask.Delay(260);

                    int rowCount = dock.QaGetJoinProfileRowCount();
                    AssertCheck("StageDockShowsAll5ProfilesScrollable", rowCount >= 5, $"JoinProfileRowCount={rowCount}");
                    ToastManager.Instance?.ClearAllActiveToastsImmediate();
                    await CaptureAsync(Path.Combine(outDir, "v3_14a_stagedock_join_fixed.png"));

                    // Join first profile, then second profile so Seat Drawers are richly populated
                    bool joined0 = dock.QaClickJoinProfile(0);
                    await UniTask.Delay(180);
                    int countAfterJoin1 = PlayerContainer.Players.Count(p => !p.Profile.IsBot);

                    // Also seat 2 more profiles via PlayerContainer to verify multi-seat drawers visually
                    var more = PlayerContainer.Profiles.Where(p => !p.IsBot && !PlayerContainer.IsProfileTaken(p)).Take(2).ToList();
                    foreach (var mp in more)
                    {
                        mp.GameMode = mp == more[0] ? GameMode.Vocals : GameMode.ProGuitar;
                        mp.CurrentInstrument = mp == more[0] ? Instrument.Vocals : Instrument.ProGuitar_22Fret;
                        PlayerContainer.CreatePlayerFromProfile(mp, resolveDevices: false);
                    }
                    dock.QaSetDockMode(StageDock10FtOverlay.DockMode.SeatDrawers);
                    await UniTask.Delay(260);
                    ToastManager.Instance?.ClearAllActiveToastsImmediate();
                    await CaptureAsync(Path.Combine(outDir, "v3_14b_stagedock_seats_fixed.png"));

                    var seat0 = PlayerContainer.Players.FirstOrDefault(p => !p.Profile.IsBot);
                    var modeBefore = seat0?.Profile.GameMode;
                    var instBefore = seat0?.Profile.CurrentInstrument;
                    bool cycled = dock.QaCycleSeatInstrument(0);
                    await UniTask.Delay(120);
                    var modeAfter = seat0?.Profile.GameMode;
                    var instAfter = seat0?.Profile.CurrentInstrument;
                    bool instChanged = cycled && (modeBefore != modeAfter || instBefore != instAfter);

                    int countBeforeDrop = PlayerContainer.Players.Count(p => !p.Profile.IsBot);
                    bool dropped = dock.QaDropOutSeat(0);
                    await UniTask.Delay(120);
                    int countAfterDrop = PlayerContainer.Players.Count(p => !p.Profile.IsBot);

                    AssertCheck(
                        "StageDockJoinCycleDropOut",
                        joined0 && countAfterJoin1 >= 1 && instChanged && dropped && countAfterDrop == countBeforeDrop - 1,
                        $"joined0={joined0}, count1={countAfterJoin1}, inst={instBefore}->{instAfter} ({modeBefore}->{modeAfter}), drop={countBeforeDrop}->{countAfterDrop}");

                    overshell.CloseStageDock();
                }

                // -----------------------------------------------------------------
                // TEST 5: Zero exceptions
                // -----------------------------------------------------------------
                AssertCheck("ZeroRuntimeExceptions", _report.ExceptionCount == 0, $"exceptions={_report.ExceptionCount}");

                _report.TotalChecks = _report.Checks.Count;
                _report.PassedChecks = _report.Checks.Count(c => c.Passed);
                _report.AllPassed = _report.PassedChecks == _report.TotalChecks;

                string reportPath = Path.Combine(outDir, "wave3_functional_report.json");
                File.WriteAllText(reportPath, JsonConvert.SerializeObject(_report, Formatting.Indented));
                YargLogger.LogInfo($"[Wave3FunctionalQA] DONE {_report.PassedChecks}/{_report.TotalChecks} PASSED -> {reportPath}");

                exitCode = _report.AllPassed ? 0 : 1;
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "[Wave3FunctionalQA] Fatal exception");
                _report.ExceptionCount++;
                _report.Exceptions.Add(ex.ToString());
                _report.AllPassed = false;
                try
                {
                    File.WriteAllText(Path.Combine(outDir, "wave3_functional_report.json"), JsonConvert.SerializeObject(_report, Formatting.Indented));
                }
                catch { }
                exitCode = 1;
            }
            finally
            {
                Application.logMessageReceived -= OnLogMessage;
                Application.Quit(exitCode);
            }
        }

        private async UniTask CaptureAsync(string path)
        {
            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                DialogManager.Instance.ClearDialog();
            }

            for (int f = 0; f < 4; f++)
            {
                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
            }

            Canvas.ForceUpdateCanvases();
            await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);

            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                File.WriteAllBytes(path, tex.EncodeToPNG());
                _report.Screenshots.Add(Path.GetFileName(path));
                YargLogger.LogInfo($"[Wave3FunctionalQA] Captured {Path.GetFileName(path)}");
            }
            finally
            {
                Destroy(tex);
            }

            await UniTask.Delay(120);
        }

        private static string? GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
#endif
