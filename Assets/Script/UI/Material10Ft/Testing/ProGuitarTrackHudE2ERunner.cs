#nullable enable
#if UNITY_EDITOR || YARG_DEV_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Core.Song;
using YARG.Gameplay;
using YARG.Gameplay.HUD;
using YARG.Gameplay.Player;
using YARG.Helpers;
using YARG.Menu;
using YARG.Menu.DifficultySelect;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Settings;
using YARG.Song;

namespace YARG.UI.Material10Ft.Testing
{
    /// <summary>
    /// Opt-in automated E2E &amp; 1080p visual proof runner for the dedicated Pro Guitar / Real Guitar
    /// Track HUD (multiplier orb, 10-note streak progress + count, Gold FC ring, and Overdrive/Star Power bar).
    /// Completely dormant unless <c>-pro-guitar-hud-e2e &lt;outDir&gt;</c> is supplied on the command line.
    /// </summary>
    public sealed class ProGuitarTrackHudE2ERunner : MonoBehaviour
    {
        private sealed class CheckEntry
        {
            public string Name = string.Empty;
            public bool Passed;
            public string Detail = string.Empty;
        }

        private sealed class E2EReport
        {
            public bool AllPassed;
            public int TotalChecks;
            public int PassedChecks;
            public int ExceptionCount;
            public string SongTested = string.Empty;
            public string SoloZoomHudRect = string.Empty;
            public string SoloZoomNeckRect = string.Empty;
            public string SoloZoomPlacementZone = string.Empty;
            public string LeftyNeckHudRect = string.Empty;
            public string LeftyNeckPlacementZone = string.Empty;
            public string MultiplayerHudRect = string.Empty;
            public string MultiplayerPlacementZone = string.Empty;
            public List<CheckEntry> Checks = new();
            public List<string> Exceptions = new();
            public List<string> Screenshots = new();
        }

        private static bool _started;
        private readonly E2EReport _report = new();

        public static bool TryStartFromCommandLine()
        {
            if (_started || !HasArg("-pro-guitar-hud-e2e"))
            {
                return false;
            }

            string? outDir = GetArg("-pro-guitar-hud-e2e");
            if (string.IsNullOrWhiteSpace(outDir) || outDir!.StartsWith("-", StringComparison.Ordinal))
            {
                outDir = Path.Combine(PathHelper.PersistentDataPath, "pro-guitar-hud-e2e");
            }

            _started = true;
            var host = new GameObject("ProGuitarTrackHudE2ERunner");
            DontDestroyOnLoad(host);
            var runner = host.AddComponent<ProGuitarTrackHudE2ERunner>();
            runner.RunAsync(outDir).Forget();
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

        private void RecordCheck(string name, bool passed, string detail)
        {
            _report.Checks.Add(new CheckEntry { Name = name, Passed = passed, Detail = detail });
            YargLogger.LogInfo($"[ProGuitarHudE2E] {(passed ? "PASS" : "FAIL")} :: {name} :: {detail}");
        }

        private async UniTaskVoid RunAsync(string outDir)
        {
            int exitCode = 0;
            Application.logMessageReceived += OnLogMessage;

            try
            {
                Application.runInBackground = true;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 60;
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);

                Directory.CreateDirectory(outDir);
                YargLogger.LogInfo($"[ProGuitarHudE2E] Starting Pro Guitar Track HUD E2E -> {outDir}");

                await WaitForMenuSceneReadyAsync();

                if (SettingsManager.Settings != null)
                {
                    SettingsManager.Settings.NoFail.Value = NoFailMode.On;
                    SettingsManager.Settings.ShowPlayerNameWhenStartingSong.Value = true;
                    SettingsManager.Settings.VocalTrackPosition.Value = VocalTrackPositionMode.Top;
                    SettingsManager.Settings.RealGuitarZoomCamera.Value = true;

                    string? songDir = GetArg("-pro-guitar-song-dir");
                    if (!string.IsNullOrWhiteSpace(songDir) && Directory.Exists(songDir))
                    {
                        SettingsManager.Settings.SongFolders.Clear();
                        SettingsManager.Settings.SongFolders.Add(songDir!);
                        SettingsManager.SaveSettings();
                        await SongContainer.RunRefresh(quick: false, context: null);
                    }
                    else if (SongContainer.Count == 0 && SettingsManager.Settings.SongFolders.Count > 0)
                    {
                        await SongContainer.RunRefresh(quick: false, context: null);
                    }
                }

                DismissDialogsAndToasts();

                // Clean existing profiles/players inside isolated persistent data
                foreach (var p in PlayerContainer.Players.ToList())
                {
                    PlayerContainer.DisposePlayer(p);
                }
                foreach (var prof in PlayerContainer.Profiles.ToList())
                {
                    if (prof != null && !prof.IsBot)
                    {
                        PlayerContainer.RemoveProfile(prof);
                    }
                }

                var leadAcc = AccountContainer.CreateAccount("Lead Guitarist") ?? AccountContainer.GetAllAccounts().First();
                var voxAcc = AccountContainer.CreateAccount("Harmony Vocalist") ?? leadAcc;
                var bassAcc = AccountContainer.CreateAccount("Rhythm Guitarist") ?? leadAcc;

                var pgRig = InstrumentRigService.CreateAndLinkRig("Real Guitar 22", GameMode.ProGuitar, leadAcc.Id, seatImmediately: false);
                var voxRig = InstrumentRigService.CreateAndLinkRig("Studio Vocal Mic", GameMode.Vocals, voxAcc.Id, seatImmediately: false);
                var ffRig = InstrumentRigService.CreateAndLinkRig("Riffmaster 5-Fret", GameMode.FiveFretGuitar, bassAcc.Id, seatImmediately: false);

                var song = PickProGuitarTestSong();
                RecordCheck("ProGuitarSongAvailable", song != null, song != null ? $"{song.Name.Original} - {song.Artist.Original}" : "No ProGuitar song found");
                if (song == null)
                {
                    exitCode = 1;
                    return;
                }

                _report.SongTested = $"{song.Name.Original} - {song.Artist.Original}";

                // =================================================================
                // SCENARIO 1: Solo Pro Guitar (CloseNeckCamera / Zoom on the Hand, Righty)
                // =================================================================
                pgRig.LeftyFlip = false;
                InstrumentRigService.SeatRig(pgRig);
                SettingsManager.Settings!.RealGuitarZoomCamera.Value = true;

                GlobalVariables.State.SetPlaybackSong(song);
                GlobalVariables.State.IsPractice = false;
                GlobalVariables.State.CurrentReplay = null;
                GlobalVariables.State.PlayingWithReplay = false;

                MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(320, DelayType.Realtime);
                FindFirstObjectByType<DifficultySelectMenu>()?.QaLaunchGameplay();

                var gm1 = await WaitForGameplayStartedAsync(22f);
                var pg1 = gm1 != null ? gm1.Players.OfType<ProGuitarPlayer>().FirstOrDefault() : null;
                RecordCheck("Scenario1_SoloZoomGameplayStarted", gm1 != null && pg1 != null && pg1.UsesRocksmithView,
                    pg1 != null ? $"UsesRocksmithView={pg1.UsesRocksmithView}, TrackHud={pg1.TrackHud != null}" : "Missing ProGuitarPlayer");

                if (gm1 != null && pg1 != null && pg1.TrackHud != null)
                {
                    double firstNote = FindFirstProGuitarNoteTime(gm1.Chart, pg1.Player.Profile.CurrentInstrument);
                    if (firstNote > 1.0 && firstNote < gm1.SongLength - 6.0)
                    {
                        gm1.SetSongTime(Math.Max(0.4, firstNote - 0.6), delayTime: 0.0);
                    }

                    await WaitForNeckRaisedAsync(pg1);
                    var hud1 = pg1.TrackHud;
                    hud1.UpdatePlacement(forceImmediate: true);
                    Canvas.ForceUpdateCanvases();

                    RecordCheck("Scenario1_Legacy3DHudsHiddenAndTrackHudVisible",
                        pg1.QaAreLegacy3DHudsHidden && hud1.IsVisible,
                        $"legacyHidden={pg1.QaAreLegacy3DHudsHidden}, trackHudVisible={hud1.IsVisible}, zone={hud1.ActivePlacementZone}");

                    // State Transition Verification: 1x -> 2x -> 4x Ready -> 8x Active SP -> Miss FC Break -> Coda Empty
                    pg1.QaApplyHudOverrideForTest(1, 1, 4, 0, true, 0.0, false, false);
                    bool s1x = hud1.DisplayedMultiplier == 1 && hud1.DisplayedCombo == 0 && hud1.IsFcRingVisible && hud1.DisplayedStarPowerFill <= 0.01f;

                    pg1.QaApplyHudOverrideForTest(2, 2, 4, 14, true, 0.25, false, false);
                    bool s2x = hud1.DisplayedMultiplier == 2 && hud1.DisplayedCombo == 14 && hud1.DisplayedPipsLit == 4 && hud1.IsFcRingVisible && !hud1.IsStarPowerReady;

                    pg1.QaApplyHudOverrideForTest(4, 4, 4, 34, true, 0.68, false, false);
                    bool s4xReady = hud1.DisplayedMultiplier == 4 && hud1.DisplayedCombo == 34 && hud1.DisplayedPipsLit == 10 && hud1.IsFcRingVisible && hud1.IsStarPowerReady && hud1.DisplayedStarPowerFill >= 0.65f;

                    pg1.QaApplyHudOverrideForTest(8, 8, 8, 46, true, 0.72, true, false);
                    bool s8xSp = hud1.DisplayedMultiplier == 8 && hud1.IsStarPowerActive && hud1.IsFcRingVisible;

                    pg1.QaApplyHudOverrideForTest(1, 1, 4, 0, false, 0.40, false, false);
                    bool sMiss = hud1.DisplayedMultiplier == 1 && hud1.DisplayedCombo == 0 && !hud1.IsFcRingVisible;

                    pg1.QaApplyHudOverrideForTest(4, 4, 4, 50, true, 0.85, true, true);
                    bool sCoda = hud1.IsCodaEmpty && hud1.DisplayedStarPowerFill <= 0.001f && hud1.DisplayedMultiplier == 0;

                    RecordCheck("Scenario1_LiveHudStateTransitionsVerified",
                        s1x && s2x && s4xReady && s8xSp && sMiss && sCoda,
                        $"1x={s1x}, 2x={s2x}, 4xReady={s4xReady}, 8xSP={s8xSp}, missFcOff={sMiss}, codaEmpty={sCoda}");

                    // Restore crisp 4x Gold FC + 68% Ready Overdrive state for visual capture & geometry checks
                    pg1.QaApplyHudOverrideForTest(4, 4, 4, 34, true, 0.68, false, false);
                    await WaitFramesAsync(6);
                    hud1.UpdatePlacement(forceImmediate: true);
                    Canvas.ForceUpdateCanvases();

                    VerifyNonOverlap("Scenario1_SoloZoomZeroOverlap", pg1, hud1, out string hRectStr, out string nRectStr);
                    VerifyFretLabelsUnclippedAndNonOverlapping("Scenario1_SoloZoomFretLabelsClean", pg1);
                    _report.SoloZoomHudRect = hRectStr;
                    _report.SoloZoomNeckRect = nRectStr;
                    _report.SoloZoomPlacementZone = hud1.ActivePlacementZone;

                    DismissDialogsAndToasts();
                    string png1 = await CapturePngAsync(outDir, "e2e-proguitar-01-solo-zoom.png");
                    VerifyRenderedHudPixels("Scenario1_SoloZoomHudPixelsRendered", png1, hud1, expectCyan: false);
                }

                gm1?.ForceQuitSong();
                await WaitForMenuSceneReadyAsync();
                DismissDialogsAndToasts();

                // =================================================================
                // SCENARIO 2: Solo Pro Guitar (Standard NeckCamera + LeftyFlip + 8x Active Overdrive)
                // =================================================================
                pgRig.LeftyFlip = true;
                SettingsManager.Settings!.RealGuitarZoomCamera.Value = false;

                GlobalVariables.State.SetPlaybackSong(song);
                GlobalVariables.State.IsPractice = false;
                MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(320, DelayType.Realtime);
                FindFirstObjectByType<DifficultySelectMenu>()?.QaLaunchGameplay();

                var gm2 = await WaitForGameplayStartedAsync(22f);
                var pg2 = gm2 != null ? gm2.Players.OfType<ProGuitarPlayer>().FirstOrDefault() : null;
                RecordCheck("Scenario2_StandardNeckLeftyStarted",
                    gm2 != null && pg2 != null && !pg2.UsesRocksmithView && pg2.Player.Profile.LeftyFlip,
                    pg2 != null ? $"UsesRocksmithView={pg2.UsesRocksmithView}, Lefty={pg2.Player.Profile.LeftyFlip}" : "Missing ProGuitarPlayer");

                if (gm2 != null && pg2 != null && pg2.TrackHud != null)
                {
                    double firstNote = FindFirstProGuitarNoteTime(gm2.Chart, pg2.Player.Profile.CurrentInstrument);
                    if (firstNote > 1.0 && firstNote < gm2.SongLength - 6.0)
                    {
                        gm2.SetSongTime(Math.Max(0.4, firstNote - 0.6), delayTime: 0.0);
                    }

                    pg2.QaApplyHudOverrideForTest(8, 8, 8, 42, true, 0.78, true, false);
                    await WaitForNeckRaisedAsync(pg2);
                    pg2.TrackHud.UpdatePlacement(forceImmediate: true);
                    Canvas.ForceUpdateCanvases();

                    RecordCheck("Scenario2_ActiveSpHudStateVisible",
                        pg2.TrackHud.IsVisible && pg2.TrackHud.DisplayedMultiplier == 8 && pg2.TrackHud.IsStarPowerActive,
                        $"visible={pg2.TrackHud.IsVisible}, mult={pg2.TrackHud.DisplayedMultiplier}, spActive={pg2.TrackHud.IsStarPowerActive}, dbg=({pg2.TrackHud.VisibilityDebug})");

                    VerifyNonOverlap("Scenario2_StandardNeckLeftyZeroOverlap", pg2, pg2.TrackHud, out string hRectStr2, out _);
                    VerifyFretLabelsUnclippedAndNonOverlapping("Scenario2_LeftyNeckFretLabelsClean", pg2);
                    _report.LeftyNeckHudRect = hRectStr2;
                    _report.LeftyNeckPlacementZone = pg2.TrackHud.ActivePlacementZone;

                    DismissDialogsAndToasts();
                    string png2 = await CapturePngAsync(outDir, "e2e-proguitar-02-neck-lefty-sp.png");
                    VerifyRenderedHudPixels("Scenario2_LeftyActiveSpCyanPixelsRendered", png2, pg2.TrackHud, expectCyan: true);
                }

                gm2?.ForceQuitSong();
                await WaitForMenuSceneReadyAsync();
                DismissDialogsAndToasts();

                // =================================================================
                // SCENARIO 3: Multiplayer Band (Pro Guitar + Vocals + 5-Fret Guitar)
                // =================================================================
                pgRig.LeftyFlip = false;
                SettingsManager.Settings!.RealGuitarZoomCamera.Value = true;
                SettingsManager.Settings.VocalTrackPosition.Value = VocalTrackPositionMode.Top;

                InstrumentRigService.SeatRig(voxRig);
                InstrumentRigService.SeatRig(ffRig);

                GlobalVariables.State.SetPlaybackSong(song);
                GlobalVariables.State.IsPractice = false;
                MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(320, DelayType.Realtime);
                FindFirstObjectByType<DifficultySelectMenu>()?.QaLaunchGameplay();

                var gm3 = await WaitForGameplayStartedAsync(22f);
                var pg3 = gm3 != null ? gm3.Players.OfType<ProGuitarPlayer>().FirstOrDefault() : null;
                RecordCheck("Scenario3_MultiplayerBandStarted",
                    gm3 != null && pg3 != null && gm3.TotalPlayers >= 2,
                    gm3 != null ? $"TotalPlayers={gm3.TotalPlayers}, ProGuitarPresent={pg3 != null}" : "Timed out");

                if (gm3 != null && pg3 != null && pg3.TrackHud != null)
                {
                    double firstNote = FindFirstProGuitarNoteTime(gm3.Chart, pg3.Player.Profile.CurrentInstrument);
                    if (firstNote > 1.0 && firstNote < gm3.SongLength - 6.0)
                    {
                        gm3.SetSongTime(Math.Max(0.4, firstNote - 0.6), delayTime: 0.0);
                    }

                    pg3.QaApplyHudOverrideForTest(4, 4, 4, 28, true, 0.58, false, false);
                    await WaitForNeckRaisedAsync(pg3);
                    pg3.TrackHud.UpdatePlacement(forceImmediate: true);
                    Canvas.ForceUpdateCanvases();

                    VerifyNonOverlap("Scenario3_MultiplayerZeroOverlap", pg3, pg3.TrackHud, out string hRectStr3, out _);
                    VerifyFretLabelsUnclippedAndNonOverlapping("Scenario3_MultiplayerFretLabelsClean", pg3);
                    _report.MultiplayerHudRect = hRectStr3;
                    _report.MultiplayerPlacementZone = pg3.TrackHud.ActivePlacementZone;

                    // Verify zero overlap with active Vocals HUD cluster and neighboring 5-Fret highway
                    Rect pgHudRect = GetScreenRect(pg3.TrackHud.PanelRect);
                    var tvm = FindFirstObjectByType<TrackViewManager>();
                    float peerOverlap = 0f;
                    if (tvm != null)
                    {
                        if (tvm.VocalImageRect != null && tvm.VocalImageRect.gameObject.activeInHierarchy)
                        {
                            peerOverlap += OverlapArea(pgHudRect, GetScreenRect(tvm.VocalImageRect));
                        }
                        var primaryVox = tvm.GetPrimaryClusterHud();
                        if (primaryVox != null && primaryVox.gameObject.activeInHierarchy)
                        {
                            peerOverlap += OverlapArea(pgHudRect, GetScreenRect((RectTransform) primaryVox.transform));
                        }
                        foreach (var otherTp in gm3.Players.OfType<TrackPlayer>())
                        {
                            if (otherTp == pg3 || otherTp.HudTrackView == null) continue;
                            var otherBounds = tvm.HighwayRendering?.GetTrackBoundsScreenSpace(otherTp.HudTrackView.CurrentHighwayIndex);
                            if (otherBounds.HasValue)
                            {
                                peerOverlap += OverlapArea(pgHudRect, otherBounds.Value);
                            }
                        }
                    }

                    float normTop1080 = pg3.TrackHud.NormalizedAnchorMin.y + ((70f * pg3.HudTrackView.CurrentHudScale) / 1080f);
                    RecordCheck("Scenario3_MultiplayerZeroPeerHighwayOrVocalOverlap",
                        peerOverlap <= 0.5f && pg3.HudTrackView.CurrentHudScale <= 0.95f && normTop1080 <= 0.635f,
                        $"peerOverlap={peerOverlap:0.0}, hudScale={pg3.HudTrackView.CurrentHudScale:0.00}, normTop1080={normTop1080:0.000}, zone={pg3.TrackHud.ActivePlacementZone}");

                    DismissDialogsAndToasts();
                    string png3 = await CapturePngAsync(outDir, "e2e-proguitar-03-multiplayer-band.png");
                    VerifyRenderedHudPixels("Scenario3_MultiplayerHudPixelsRendered", png3, pg3.TrackHud, expectCyan: false);

                    // Verify multiplayer TrackPlayerMenu overshell hides ProGuitarTrackHud cleanly when opened
                    pg3.OpenPlayerMenu();
                    await WaitFramesAsync(4);
                    bool hiddenOnOvershell = !pg3.TrackHud.IsVisible;
                    pg3.ClosePlayerMenu(immediate: true);
                    await WaitFramesAsync(4);
                    bool visibleAfterClose = pg3.TrackHud.IsVisible;
                    RecordCheck("Scenario3_MultiplayerOvershellHidesHudCleanly",
                        hiddenOnOvershell && visibleAfterClose,
                        $"hiddenWhenOpen={hiddenOnOvershell}, restoredAfterClose={visibleAfterClose}");
                }

                gm3?.ForceQuitSong();
                await WaitForMenuSceneReadyAsync();

                RecordCheck("ZeroUnhandledExceptions", _report.ExceptionCount == 0, $"ExceptionCount={_report.ExceptionCount}");
                _report.TotalChecks = _report.Checks.Count;
                _report.PassedChecks = _report.Checks.Count(c => c.Passed);
                _report.AllPassed = _report.ExceptionCount == 0 && _report.PassedChecks == _report.TotalChecks;
                exitCode = _report.AllPassed ? 0 : 1;

                File.WriteAllText(
                    Path.Combine(outDir, "pro_guitar_hud_e2e_results.json"),
                    JsonConvert.SerializeObject(_report, Formatting.Indented));
                YargLogger.LogInfo($"[ProGuitarHudE2E] COMPLETE :: Passed={_report.PassedChecks}/{_report.TotalChecks}, Exceptions={_report.ExceptionCount}, AllPassed={_report.AllPassed}");
            }
            catch (Exception ex)
            {
                _report.ExceptionCount++;
                _report.Exceptions.Add(ex.ToString());
                _report.AllPassed = false;
                try
                {
                    File.WriteAllText(
                        Path.Combine(outDir, "pro_guitar_hud_e2e_results.json"),
                        JsonConvert.SerializeObject(_report, Formatting.Indented));
                }
                catch { }
                exitCode = 1;
                YargLogger.LogException(ex, "[ProGuitarHudE2E] Fatal exception");
            }
            finally
            {
                Application.logMessageReceived -= OnLogMessage;
                await UniTask.Delay(180, DelayType.Realtime);
                Application.Quit(exitCode);
            }
        }

        private void VerifyNonOverlap(string checkName, ProGuitarPlayer pg, ProGuitarTrackHud hud, out string hudRectStr, out string neckRectStr)
        {
            Rect hudRect = GetScreenRect(hud.PanelRect);
            var rendering = pg.HudTrackView.HighwayRenderer;
            Rect neckRect = Rect.zero;
            Rect fretRect = Rect.zero;
            bool gotNeck = pg.Neck != null && rendering != null && pg.Neck.TryGetProjectedNeckScreenRect(rendering, pg.TrackCamera, out neckRect);
            bool gotFrets = pg.Neck != null && rendering != null && pg.Neck.TryGetProjectedFretNumbersScreenRect(rendering, pg.TrackCamera, out fretRect);

            float neckOv = gotNeck ? OverlapArea(hudRect, neckRect) : 0f;
            float fretOv = gotFrets ? OverlapArea(hudRect, fretRect) : 0f;

            float soloOv = 0f;
            if (pg.HudTrackView.TopElementContainerRect != null)
            {
                Vector3 topPos = pg.HudTrackView.TopElementContainerRect.position;
                Rect soloReserve = new(topPos.x - 120f, topPos.y - 30f, 240f, 80f);
                soloOv = OverlapArea(hudRect, soloReserve);
            }

            float pitchOv = 0f;
            if (pg.PitchHealthHud != null && pg.PitchHealthHud.PillRect != null)
            {
                pitchOv = OverlapArea(hudRect, GetScreenRect(pg.PitchHealthHud.PillRect));
            }

            bool onScreen = hudRect.xMin >= 4f && hudRect.yMin >= 4f && hudRect.xMax <= Screen.width - 4f && hudRect.yMax <= Screen.height - 4f;
            hudRectStr = FormatRect(hudRect);
            neckRectStr = FormatRect(neckRect);

            RecordCheck(
                checkName,
                gotNeck && onScreen && neckOv <= 0.5f && fretOv <= 0.5f && soloOv <= 0.5f && pitchOv <= 0.5f,
                $"zone={hud.ActivePlacementZone}, hud={hudRectStr}, neck={neckRectStr}, ov=(neck:{neckOv:0.0}, fret:{fretOv:0.0}, solo:{soloOv:0.0}, pitch:{pitchOv:0.0}), dbg=({hud.VisibilityDebug})");
        }

        private void VerifyFretLabelsUnclippedAndNonOverlapping(string checkName, ProGuitarPlayer pg)
        {
            var rendering = pg.HudTrackView?.HighwayRenderer;
            if (pg.Neck == null || rendering == null || pg.TrackCamera == null)
            {
                RecordCheck(checkName, false, "Missing neck/rendering/camera");
                return;
            }

            var labels = pg.Neck.GetVisibleFretLabelScreenRects(rendering, pg.TrackCamera);
            if (labels.Count < 3)
            {
                RecordCheck(checkName, false, $"Only {labels.Count} visible fret labels found");
                return;
            }

            float minY1080 = float.MaxValue;
            float maxHorizOverlap = 0f;
            string worstPair = "none";
            for (int i = 0; i < labels.Count; i++)
            {
                float yMin1080 = (labels[i].ScreenRect.yMin / Mathf.Max(1f, Screen.height)) * 1080f;
                if (yMin1080 < minY1080) minY1080 = yMin1080;

                if (i + 1 < labels.Count)
                {
                    float ovX = labels[i].ScreenRect.xMax - labels[i + 1].ScreenRect.xMin;
                    if (ovX > maxHorizOverlap)
                    {
                        maxHorizOverlap = ovX;
                        worstPair = $"{labels[i].Label}|{labels[i + 1].Label}";
                    }
                }
            }

            RecordCheck(
                checkName,
                minY1080 >= 12f && maxHorizOverlap <= 0.5f,
                $"count={labels.Count}, minBottomY1080={minY1080:F1}px, maxHorizOverlap={maxHorizOverlap:F1}px (pair={worstPair})");
        }

        private void VerifyRenderedHudPixels(string checkName, string pngPath, ProGuitarTrackHud hud, bool expectCyan)
        {
            if (!File.Exists(pngPath))
            {
                RecordCheck(checkName, false, $"Missing PNG: {pngPath}");
                return;
            }

            byte[] bytes = File.ReadAllBytes(pngPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, mipChain: false);
            try
            {
                if (!tex.LoadImage(bytes))
                {
                    RecordCheck(checkName, false, "Failed to decode PNG");
                    return;
                }

                // Sample the capsule's normalized viewport box in the 1920x1080 PNG (bottom-left origin in Texture2D!)
                Vector2 n = hud.NormalizedAnchorMin;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(n.x * tex.width) - 8, 0, tex.width - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt(n.y * tex.height) - 8, 0, tex.height - 1);
                int x1 = Mathf.Clamp(x0 + 270, 0, tex.width - 1);
                int y1 = Mathf.Clamp(y0 + 90, 0, tex.height - 1);

                int accentPx = 0;
                for (int y = y0; y <= y1; y += 2)
                {
                    for (int x = x0; x <= x1; x += 2)
                    {
                        Color32 c = tex.GetPixel(x, y);
                        if (expectCyan)
                        {
                            // Electric Cyan (#3FD8F5) active Star Power ring/bar/pips
                            if (c.r < 140 && c.g > 175 && c.b > 205)
                            {
                                accentPx++;
                            }
                        }
                        else
                        {
                            // Warm Studio Gold (#F5BC4E) FC ring/pips/bar
                            if (c.r > 205 && c.g > 145 && c.g < 220 && c.b < 120)
                            {
                                accentPx++;
                            }
                        }
                    }
                }

                RecordCheck(
                    checkName,
                    accentPx >= 25,
                    $"accentPx={accentPx} ({(expectCyan ? "cyan" : "gold")}) in box=[{x0},{y0}..{x1},{y1}], anchor=({n.x:0.000},{n.y:0.000}), zone={hud.ActivePlacementZone}");
            }
            finally
            {
                UnityEngine.Object.Destroy(tex);
            }
        }

        private static SongEntry? PickProGuitarTestSong()
        {
            var songs = SongContainer.Songs;
            if (songs == null || songs.Length == 0) return null;

            string[] preferredTitles = { "Wonderwall", "Yesterday", "Blank Space", "First Day Of My Life", "Ain't No Reason" };
            foreach (string title in preferredTitles)
            {
                var match = songs.FirstOrDefault(s =>
                    string.Equals(s.Name.Original, title, StringComparison.OrdinalIgnoreCase) &&
                    (s.HasInstrument(Instrument.ProGuitar_22Fret) || s.HasInstrument(Instrument.ProGuitar_17Fret)));
                if (match != null) return match;
            }

            return songs.FirstOrDefault(s =>
                       s.TryLoadRealGuitarLink() != null &&
                       (s.HasInstrument(Instrument.ProGuitar_22Fret) || s.HasInstrument(Instrument.ProGuitar_17Fret)) &&
                       (s.HasInstrument(Instrument.Vocals) || s.HasInstrument(Instrument.Harmony)) &&
                       s.HasInstrument(Instrument.FiveFretGuitar))
                   ?? songs.FirstOrDefault(s => s.HasInstrument(Instrument.ProGuitar_22Fret) || s.HasInstrument(Instrument.ProGuitar_17Fret));
        }

        private static double FindFirstProGuitarNoteTime(YARG.Core.Chart.SongChart? chart, Instrument inst)
        {
            if (chart == null) return 2.0;
            var track = chart.GetProGuitarTrack(inst);
            if (track != null)
            {
                foreach (var diff in new[] { Difficulty.Expert, Difficulty.Hard, Difficulty.Medium, Difficulty.Easy })
                {
                    if (track.TryGetDifficulty(diff, out var d) && d.Notes.Count > 0)
                    {
                        return d.Notes[0].Time;
                    }
                }
            }
            return 2.0;
        }

        private static async UniTask WaitForNeckRaisedAsync(ProGuitarPlayer pg)
        {
            float deadline = Time.realtimeSinceStartup + 2.2f;
            while (Time.realtimeSinceStartup < deadline)
            {
                await UniTask.Delay(60, DelayType.Realtime);
                var ren = pg.HudTrackView?.HighwayRenderer;
                if (pg.Neck != null && ren != null &&
                    pg.Neck.TryGetProjectedNeckScreenRect(ren, pg.TrackCamera, out var nr) &&
                    nr.yMax >= Screen.height * 0.34f &&
                    nr.width < Screen.width * 1.4f)
                {
                    await WaitFramesAsync(8);
                    return;
                }
            }
            await WaitFramesAsync(8);
        }

        private static async UniTask WaitFramesAsync(int count)
        {
            for (int i = 0; i < count; i++)
            {
                await UniTask.NextFrame();
            }
        }

        private async UniTask<string> CapturePngAsync(string outDir, string fileName)
        {
            string fullPath = Path.Combine(outDir, fileName);
            for (int f = 0; f < 4; f++)
            {
                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
            }
            Canvas.ForceUpdateCanvases();
            await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
            QaScreenshotCapture.CaptureToPng(fullPath);
            _report.Screenshots.Add(fullPath);
            YargLogger.LogInfo($"[ProGuitarHudE2E] Captured {fileName}");
            await UniTask.Delay(120, DelayType.Realtime);
            return fullPath;
        }

        private static Rect GetScreenRect(RectTransform? rt)
        {
            if (rt == null) return Rect.zero;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvas = rt.GetComponentInParent<Canvas>();
            Camera? cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
                if (sp.x < minX) minX = sp.x;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.y > maxY) maxY = sp.y;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static float OverlapArea(Rect a, Rect b)
        {
            float xOv = Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin));
            float yOv = Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
            return xOv * yOv;
        }

        private static string FormatRect(Rect r) =>
            $"[{r.xMin:0.0},{r.yMin:0.0} -> {r.xMax:0.0},{r.yMax:0.0} ({r.width:0.0}x{r.height:0.0})]";

        private static void DismissDialogsAndToasts()
        {
            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                DialogManager.Instance.ClearDialog();
            }
            ToastManager.Instance?.ClearAllActiveToastsImmediate();
        }

        private static async UniTask WaitForMenuSceneReadyAsync()
        {
            await UniTask.WaitUntil(() =>
                GlobalVariables.Instance != null &&
                GlobalVariables.Instance.CurrentScene == SceneIndex.Menu &&
                MenuManager.Instance != null &&
                !LoadingScreen.IsActive &&
                AccountContainer.IsInitialized);

            for (int i = 0; i < 5; i++)
            {
                await UniTask.Delay(100, DelayType.Realtime);
                DismissDialogsAndToasts();
            }
        }

        private static async UniTask<GameManager?> WaitForGameplayStartedAsync(float timeoutSec)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSec;
            while (Time.realtimeSinceStartup < deadline)
            {
                DismissDialogsAndToasts();
                if (RealGuitarTuner.Active != null)
                {
                    RealGuitarTuner.Active.OnPausePressed();
                }

                if (GlobalVariables.Instance != null && GlobalVariables.Instance.CurrentScene == SceneIndex.Gameplay)
                {
                    var gm = FindFirstObjectByType<GameManager>();
                    if (gm != null && gm.Started)
                    {
                        return gm;
                    }
                }
                await UniTask.Delay(120, DelayType.Realtime);
            }
            return null;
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

        private static bool HasArg(string name) =>
            Environment.GetCommandLineArgs().Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
    }
}
#endif
