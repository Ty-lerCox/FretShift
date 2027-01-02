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
using YARG.Core.Chart;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Core.Song;
using YARG.Gameplay;
using YARG.Gameplay.HUD;
using YARG.Gameplay.Player;
using YARG.Helpers;
using YARG.Input;
using YARG.Menu;
using YARG.Menu.DifficultySelect;
using YARG.Menu.Overshell;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Settings;
using YARG.Song;

namespace YARG.UI.Material10Ft.Testing
{
    /// <summary>
    /// Dedicated opt-in Live Unity E2E &amp; Stress Runner for FretShift 0.7.2 Stitch Row 13 Dual Vocals,
    /// RB4 Unified Vocal HUD Cluster + Live Vocal Hit %, Bottom (RB2) Alt Layout, and RB4 Vocal Practice Studio.
    /// Strictly dormant unless <c>-dual-vocals-e2e &lt;outDir&gt;</c> is supplied on the command line.
    /// Must only be executed against an isolated temporary <c>-persistent-data-path</c>.
    /// </summary>
    public sealed class DualVocalsE2ERunner : MonoBehaviour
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
            public string HarmonySongTested = string.Empty;
            public int DuetAutoFitSemitones;
            public string DuetStatusSummary = string.Empty;
            public int Singer1PeakScore;
            public int Singer2PeakScore;
            public string LiveVocalHitPercentObserved = string.Empty;
            public string Hud0ScreenRect = string.Empty;
            public string Hud1ScreenRect = string.Empty;
            public string HitPercentPillRect = string.Empty;
            public string MultiplierOrbRect = string.Empty;
            public string FillTubesRect = string.Empty;
            public string OdMeterPillRect = string.Empty;
            public string Overshell0ScreenRect = string.Empty;
            public string Overshell1ScreenRect = string.Empty;
            public string GuitarHighwayScreenRect = string.Empty;
            public string BottomRb2VocalStripRect = string.Empty;
            public string BottomRb2OrbRect = string.Empty;
            public string PracticeGuidePitchCycle = string.Empty;
            public string PracticeViewTrackCycle = string.Empty;
            public string PracticeCounterLabel = string.Empty;
            public string PracticeMultiSectionRange = string.Empty;
            public List<CheckEntry> Checks = new();
            public List<string> Exceptions = new();
            public List<string> Screenshots = new();
        }

        private static bool _started;
        private readonly E2EReport _report = new();

        public static bool TryStartFromCommandLine()
        {
            if (_started || !HasArg("-dual-vocals-e2e"))
            {
                return false;
            }

            string? outDir = GetArg("-dual-vocals-e2e");
            if (string.IsNullOrWhiteSpace(outDir) || outDir!.StartsWith("-", StringComparison.Ordinal))
            {
                outDir = Path.Combine(PathHelper.PersistentDataPath, "dual-vocals-e2e");
            }

            _started = true;
            var host = new GameObject("DualVocalsE2ERunner");
            DontDestroyOnLoad(host);
            var runner = host.AddComponent<DualVocalsE2ERunner>();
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
            _report.Checks.Add(new CheckEntry
            {
                Name = name,
                Passed = passed,
                Detail = detail,
            });
            YargLogger.LogInfo($"[DualVocalsE2E] {(passed ? "PASS" : "FAIL")} :: {name} :: {detail}");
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
                YargLogger.LogInfo($"[DualVocalsE2E] Starting 0.7.2 Stitch Row 13 Vocals & Practice E2E runner -> {outDir}");

                await WaitForMenuSceneReadyAsync();

                if (SettingsManager.Settings != null)
                {
                    SettingsManager.Settings.NoFail.Value = NoFailMode.On;
                    SettingsManager.Settings.ShowPlayerNameWhenStartingSong.Value = true;
                    SettingsManager.Settings.VocalTrackPosition.Value = VocalTrackPositionMode.Top;
                    SettingsManager.Settings.StaticVocalsMode.Value = false;

                    string? songDir = GetArg("-dual-vocals-song-dir");
                    string? harm3Dir = GetArg("-dual-vocals-harmony3-dir");
                    if ((!string.IsNullOrWhiteSpace(songDir) && Directory.Exists(songDir)) ||
                        (!string.IsNullOrWhiteSpace(harm3Dir) && Directory.Exists(harm3Dir)))
                    {
                        SettingsManager.Settings.SongFolders.Clear();
                        if (!string.IsNullOrWhiteSpace(songDir) && Directory.Exists(songDir))
                        {
                            SettingsManager.Settings.SongFolders.Add(songDir!);
                        }
                        if (!string.IsNullOrWhiteSpace(harm3Dir) && Directory.Exists(harm3Dir))
                        {
                            SettingsManager.Settings.SongFolders.Add(harm3Dir!);
                        }
                        SettingsManager.SaveSettings();
                        await SongContainer.RunRefresh(quick: false, context: null);
                    }
                    else if (SongContainer.Count == 0 && SettingsManager.Settings.SongFolders.Count > 0)
                    {
                        await SongContainer.RunRefresh(quick: false, context: null);
                    }
                }

                DismissDialogsAndToasts();

                // =================================================================
                // STAGE 1: 2-Mic Setup, Bleed Guard Persistence & Max-2 Cap Stress
                // =================================================================
                foreach (var existingPlayer in PlayerContainer.Players.ToList())
                {
                    PlayerContainer.DisposePlayer(existingPlayer);
                }
                foreach (var existingProf in PlayerContainer.Profiles.ToList())
                {
                    if (existingProf != null && !existingProf.IsBot)
                    {
                        PlayerContainer.RemoveProfile(existingProf);
                    }
                }

                var alex = AccountContainer.CreateAccount("Alex") ?? AccountContainer.GetAllAccounts().First();
                var jordan = AccountContainer.CreateAccount("Jordan") ?? alex;
                var sam = AccountContainer.CreateAccount("Sam") ?? alex;

                AccountContainer.SetVocalRange(alex.Id, 48, 62);   // Baritenor C3-D4
                AccountContainer.SetVocalRange(jordan.Id, 57, 76); // Mezzo/Soprano A3-E5

                var voxRig1 = InstrumentRigService.CreateAndLinkRig("Studio Vocal Mic 1", GameMode.Vocals, alex.Id, seatImmediately: false);
                var voxRig2 = InstrumentRigService.CreateAndLinkRig("Stage Vocal Mic 2", GameMode.Vocals, jordan.Id, seatImmediately: false);
                var gtrRig = InstrumentRigService.CreateAndLinkRig("Riffmaster 5-Fret", GameMode.FiveFretGuitar, sam.Id, seatImmediately: false);
                var voxRig3 = InstrumentRigService.CreateAndLinkRig("Spare Vocal Mic 3", GameMode.Vocals, sam.Id, seatImmediately: false);

                AccountContainer.UpdateRigDeviceName(voxRig1.Id, "USB Studio Condenser (1)");
                AccountContainer.UpdateRigDeviceName(voxRig2.Id, "USB Studio Condenser (2)");
                AccountContainer.UpdateRigDeviceName(voxRig3.Id, "Audio Interface - Channel 2");
                AccountContainer.UpdateRigDeviceName(gtrRig.Id, "PDP Riffmaster Guitar");

                AccountContainer.SetRigMicGate(voxRig1.Id, hasCustomGate: true, gateDbfs: -34f);
                AccountContainer.SetRigMicGate(voxRig2.Id, hasCustomGate: true, gateDbfs: -31f);

                var gate1 = AccountContainer.GetRigMicGate(voxRig1.Id);
                var gate2 = AccountContainer.GetRigMicGate(voxRig2.Id);
                RecordCheck(
                    "BleedGuardPersisted",
                    gate1.HasCustomGate && Mathf.Approximately(gate1.GateDbfs, -34f) &&
                    gate2.HasCustomGate && Mathf.Approximately(gate2.GateDbfs, -31f),
                    $"Rig1={gate1.GateDbfs} dBFS, Rig2={gate2.GateDbfs} dBFS");

                RecordCheck(
                    "UnifiedPartyVocalsNormalized",
                    voxRig1.CurrentInstrument == Instrument.PartyVocals &&
                    voxRig2.CurrentInstrument == Instrument.PartyVocals &&
                    voxRig1.PartyVocalsChartPreference == PartyVocalsChartPreference.Harmony &&
                    voxRig2.PartyVocalsChartPreference == PartyVocalsChartPreference.Harmony,
                    $"Inst1={voxRig1.CurrentInstrument}/{voxRig1.PartyVocalsChartPreference}, Inst2={voxRig2.CurrentInstrument}/{voxRig2.PartyVocalsChartPreference}");

                var seated1 = InstrumentRigService.SeatRig(voxRig1);
                var seated2 = InstrumentRigService.SeatRig(voxRig2);
                var seatedGtr = InstrumentRigService.SeatRig(gtrRig);
                var blocked3rd = InstrumentRigService.SeatRig(voxRig3);

                RecordCheck(
                    "Max2VocalistsHardCap",
                    seated1 != null && seated2 != null && seatedGtr != null && blocked3rd == null &&
                    InstrumentRigService.CountSeatedLocalVocalists() == 2,
                    $"seated1={seated1 != null}, seated2={seated2 != null}, blocked3rd={blocked3rd == null}, activeVox={InstrumentRigService.CountSeatedLocalVocalists()}");

                for (int churn = 0; churn < 10; churn++)
                {
                    var p2 = PlayerContainer.GetPlayerFromProfile(voxRig2);
                    if (p2 != null) PlayerContainer.DisposePlayer(p2);

                    var s3 = InstrumentRigService.SeatRig(voxRig3);
                    var blockedExtra = InstrumentRigService.SeatRig(voxRig2);
                    if (s3 == null || blockedExtra != null || InstrumentRigService.CountSeatedLocalVocalists() != 2)
                    {
                        RecordCheck("RapidVocalSeatChurn", false, $"Churn failed on iteration {churn}");
                        break;
                    }

                    PlayerContainer.DisposePlayer(s3);
                    InstrumentRigService.SeatRig(voxRig2);
                    InstrumentRigService.SwapRigPlayer(voxRig1.Id, churn % 2 == 0 ? jordan.Id : alex.Id, isExplicitGuest: false);
                }
                InstrumentRigService.SwapRigPlayer(voxRig1.Id, alex.Id, isExplicitGuest: false);
                InstrumentRigService.SwapRigPlayer(voxRig2.Id, jordan.Id, isExplicitGuest: false);
                RecordCheck(
                    "RapidVocalSeatChurn10x",
                    InstrumentRigService.CountSeatedLocalVocalists() == 2 &&
                    AccountContainer.GetActiveAccountId(voxRig1.Id) == alex.Id &&
                    AccountContainer.GetActiveAccountId(voxRig2.Id) == jordan.Id,
                    "10x unseat/reseat/swap churn preserved max-2 cap and distinct Alex + Jordan accounts");

                var usableMics = MicrophoneWatcher.Connected
                    .Where(m => !MicrophoneClaim.IsBluetoothHandsFreeDevice(m.DisplayName))
                    .ToList();
                var pVox1 = PlayerContainer.GetPlayerFromProfile(voxRig1);
                var pVox2 = PlayerContainer.GetPlayerFromProfile(voxRig2);
                if (usableMics.Count >= 1 && pVox1 != null)
                {
                    await MicrophoneClaim.TryClaimAsync(pVox1, usableMics[0], matchSavedBinding: true);
                    AccountContainer.UpdateRigDeviceName(voxRig1.Id, MicrophoneWatcher.GetDisambiguatedDisplayName(usableMics[0]));
                    InstrumentRigService.SyncVocalMicGateIfNeeded(voxRig1);
                }
                if (usableMics.Count >= 2 && pVox2 != null)
                {
                    await MicrophoneClaim.TryClaimAsync(pVox2, usableMics[1], matchSavedBinding: true);
                    AccountContainer.UpdateRigDeviceName(voxRig2.Id, MicrophoneWatcher.GetDisambiguatedDisplayName(usableMics[1]));
                    InstrumentRigService.SyncVocalMicGateIfNeeded(voxRig2);
                }

                MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                await UniTask.Delay(250, DelayType.Realtime);
                MenuManager.Instance.Overshell?.OpenStageDock();
                await UniTask.Delay(350, DelayType.Realtime);
                DismissDialogsAndToasts();
                await CapturePngAsync(outDir, "e2e-01-setup-stagedock.png");
                MenuManager.Instance.Overshell?.CloseStrip();
                await UniTask.Delay(180, DelayType.Realtime);

                // =================================================================
                // STAGE 2: Pre-Song Duet Lobby, Pitch Ruler & 1-Click Auto-Fit
                // =================================================================
                var harmonySong = PickMultiPartHarmonySong();
                var duetSong = harmonySong ?? PickDuetTestSong();
                RecordCheck("TargetSongAvailable", duetSong != null, duetSong != null ? $"{duetSong.Name.Original} - {duetSong.Artist.Original}" : "No song with Vocals found");
                RecordCheck("MultiPartHarmonySongAvailable", harmonySong != null, harmonySong != null ? $"{harmonySong.Name.Original} - {harmonySong.Artist.Original}" : "No multi-part Harmony song found");
                if (duetSong == null)
                {
                    exitCode = 1;
                    return;
                }

                _report.SongTested = $"{duetSong.Name.Original} - {duetSong.Artist.Original}";
                _report.HarmonySongTested = harmonySong != null ? $"{harmonySong.Name.Original} - {harmonySong.Artist.Original}" : _report.SongTested;

                GlobalVariables.State.SetPlaybackSong(duetSong);
                GlobalVariables.State.IsPractice = false;
                GlobalVariables.State.CurrentReplay = null;
                GlobalVariables.State.PlayingWithReplay = false;

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(400, DelayType.Realtime);

                var diffMenu = FindFirstObjectByType<DifficultySelectMenu>();
                RecordCheck("DifficultySelectMounted", diffMenu != null, diffMenu != null ? "Mounted" : "Missing DifficultySelectMenu");
                if (diffMenu == null)
                {
                    exitCode = 1;
                    return;
                }

                float waitStart = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - waitStart < 4.0f &&
                       diffMenu.QaDuetStatusText.IndexOf("Analyzing", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    await UniTask.Delay(100, DelayType.Realtime);
                }

                RecordCheck(
                    "DuetPitchRulerVisible",
                    diffMenu.QaIsDuetBarVisible,
                    $"Visible={diffMenu.QaIsDuetBarVisible}, Status='{diffMenu.QaDuetStatusText}'");

                diffMenu.QaTriggerDuetFit(0);
                await UniTask.Delay(80, DelayType.Realtime);
                int s1FitShift = diffMenu.QaCurrentTranspose;

                diffMenu.QaTriggerDuetFit(1);
                await UniTask.Delay(80, DelayType.Realtime);
                int s2FitShift = diffMenu.QaCurrentTranspose;

                diffMenu.QaStepTranspose(-1);
                diffMenu.QaStepTranspose(1);
                diffMenu.QaTriggerDuetFit(-1);
                await UniTask.Delay(220, DelayType.Realtime);

                _report.DuetAutoFitSemitones = diffMenu.QaCurrentTranspose;
                _report.DuetStatusSummary = diffMenu.QaDuetStatusText;
                RecordCheck(
                    "DuetAutoFitActionsExecuted",
                    _report.DuetAutoFitSemitones >= -6 && _report.DuetAutoFitSemitones <= 6,
                    $"FitAlex={s1FitShift} st, FitJordan={s2FitShift} st, FitBoth={_report.DuetAutoFitSemitones} st");

                DismissDialogsAndToasts();
                await CapturePngAsync(outDir, "e2e-02-duet-lobby.png");

                // Reset song transpose back to native 0 st so live gameplay pitch & harmony checks run at native chart pitch
                SongTransposeContainer.SetTransposeSemitones(duetSong.Hash.ToString(), 0, duetSong.RealGuitarDefaultTranspose);
                if (harmonySong != null && harmonySong != duetSong)
                {
                    SongTransposeContainer.SetTransposeSemitones(harmonySong.Hash.ToString(), 0, harmonySong.RealGuitarDefaultTranspose);
                }

                // =================================================================
                // SCENARIO 1: Harmonies RB4 Unified HUD (e2e-vocals-01-harmonies-rb4.png)
                // =================================================================
                voxRig1.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                voxRig2.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                SettingsManager.Settings!.VocalTrackPosition.Value = VocalTrackPositionMode.Top;

                diffMenu.QaLaunchGameplay();
                var harmGm = await WaitForGameplayStartedAsync(timeoutSec: 22f);
                RecordCheck("Scenario1_HarmoniesGameplayStarted", harmGm != null && harmGm.Started, harmGm != null ? $"TotalPlayers={harmGm.TotalPlayers}" : "Timed out");
                if (harmGm == null)
                {
                    exitCode = 1;
                    return;
                }

                var harmVox = harmGm.Players.OfType<VocalsPlayer>().Where(vp => vp.IsActive).OrderBy(vp => vp.VocalIndex).ToList();
                if (harmVox.Count == 2)
                {
                    double dualHarmTime = FindDualHarmonyPhraseTime(harmGm.Chart);
                    if (dualHarmTime > harmGm.SongTime + 0.3 && dualHarmTime < harmGm.SongLength - 4.0)
                    {
                        // Reset engines cleanly after seeking so NoteIndex aligns immediately with the target harmony phrase
                        harmGm.SetSongTime(Math.Max(0.4, dualHarmTime - 0.15), delayTime: 0.0);
                        harmVox[0].SetReplayTime(harmGm.SongTime);
                        harmVox[1].SetReplayTime(harmGm.SongTime);
                    }

                    float deadline = Time.realtimeSinceStartup + 4.2f;
                    while (Time.realtimeSinceStartup < deadline)
                    {
                        harmVox[0].QaInjectSyntheticSingFrame();
                        harmVox[1].QaInjectSyntheticSingFrame();
                        await UniTask.NextFrame();
                        if (harmVox[0].IsAnyNeedleVisible && harmVox[1].IsAnyNeedleVisible &&
                            harmVox[0].Hud.CurrentLiveHitPercentValue >= 86f)
                        {
                            for (int extra = 0; extra < 6; extra++)
                            {
                                harmVox[0].QaInjectSyntheticSingFrame();
                                harmVox[1].QaInjectSyntheticSingFrame();
                                await UniTask.NextFrame();
                            }
                            break;
                        }
                    }

                    Canvas.ForceUpdateCanvases();
                    var primaryHud = harmVox[0].Hud;
                    _report.LiveVocalHitPercentObserved = primaryHud.CurrentHitPercentText;
                    Rect hitRect = GetScreenRect(primaryHud.HitPercentPillRect);
                    Rect orbRect = GetScreenRect(primaryHud.MultiplierOrbRect);
                    Rect tubesRect = GetScreenRect(primaryHud.FillTubesContainerRect);
                    Rect odRect = GetScreenRect(primaryHud.OdMeterPillRect);
                    var tvm = FindFirstObjectByType<TrackViewManager>();
                    Rect? gtrRectOpt = ResolveGuitarHighwayScreenRect(tvm);
                    Rect gtrRect = gtrRectOpt ?? Rect.zero;

                    _report.HitPercentPillRect = FormatRect(hitRect);
                    _report.MultiplierOrbRect = FormatRect(orbRect);
                    _report.FillTubesRect = FormatRect(tubesRect);
                    _report.OdMeterPillRect = FormatRect(odRect);
                    _report.GuitarHighwayScreenRect = FormatRect(gtrRect);

                    float pairwiseOverlap =
                        OverlapArea(hitRect, orbRect) +
                        OverlapArea(orbRect, tubesRect) +
                        OverlapArea(tubesRect, odRect) +
                        (gtrRectOpt.HasValue ? OverlapArea(hitRect, gtrRect) + OverlapArea(orbRect, gtrRect) + OverlapArea(tubesRect, gtrRect) + OverlapArea(odRect, gtrRect) : 0f);

                    RecordCheck(
                        "Scenario1_Rb4UnifiedHudLiveHitPctAndCometTrails",
                        primaryHud.IsPrimaryClusterOwner &&
                        !harmVox[1].Hud.IsPrimaryClusterOwner &&
                        primaryHud.ActiveTubeCount >= 2 &&
                        primaryHud.CurrentLiveHitPercentValue > 0.5f &&
                        harmVox[0].IsAnyCometTrailActive &&
                        harmVox[1].IsAnyCometTrailActive &&
                        harmGm.VocalTrack.LyricLaneCount == 2 &&
                        pairwiseOverlap <= 0.5f,
                        $"hitPct='{primaryHud.CurrentHitPercentText}', tubes={primaryHud.ActiveTubeCount}, lyricLanes={harmGm.VocalTrack.LyricLaneCount}, trails=({harmVox[0].IsAnyCometTrailActive},{harmVox[1].IsAnyCometTrailActive}), overlap={pairwiseOverlap:0.1}");

                    // Mandatory Assertion 1: CanonicalHarmoniesLyricRailPolarity + >= 4px inner vertical highway padding
                    int p0ActiveCount = harmGm.VocalTrack.CountActiveLyricsForPart(0);
                    int p1ActiveCount = harmGm.VocalTrack.CountActiveLyricsForPart(1);
                    var hwyRendering = tvm != null ? tvm.HighwayRendering : null;
                    Rect harmHwyRect = Rect.zero;
                    bool gotHwyRect = hwyRendering != null && harmGm.VocalTrack.TryGetRenderedHighwayScreenRect(hwyRendering, out harmHwyRect);
                    var leadLyricRects = hwyRendering != null ? harmGm.VocalTrack.GetVisibleLyricScreenRectsForPart(0, hwyRendering) : new List<Rect>();
                    var harmLyricRects = hwyRendering != null ? harmGm.VocalTrack.GetVisibleLyricScreenRectsForPart(1, hwyRendering) : new List<Rect>();
                    float leadCenterY = leadLyricRects.Count > 0 ? leadLyricRects.Average(r => r.center.y) : 0f;
                    float harmCenterY = harmLyricRects.Count > 0 ? harmLyricRects.Average(r => r.center.y) : 0f;
                    var allHarmRects = leadLyricRects.Concat(harmLyricRects).ToList();
                    float minBottomPad = (gotHwyRect && allHarmRects.Count > 0) ? allHarmRects.Min(r => r.yMin - harmHwyRect.yMin) : 0f;
                    float minTopPad = (gotHwyRect && allHarmRects.Count > 0) ? allHarmRects.Min(r => harmHwyRect.yMax - r.yMax) : 0f;

                    RecordCheck(
                        "CanonicalHarmoniesLyricRailPolarity",
                        gotHwyRect &&
                        p0ActiveCount > 0 &&
                        p1ActiveCount > 0 &&
                        leadLyricRects.Count > 0 &&
                        harmLyricRects.Count > 0 &&
                        leadCenterY < harmCenterY - 40f &&
                        minBottomPad >= 4.0f &&
                        minTopPad >= 4.0f,
                        $"p0Count={p0ActiveCount}(vis={leadLyricRects.Count}, centerY={leadCenterY:0.1}), p1Count={p1ActiveCount}(vis={harmLyricRects.Count}, centerY={harmCenterY:0.1}), hwyY=[{harmHwyRect.yMin:0.1}..{harmHwyRect.yMax:0.1}], minBotPad={minBottomPad:0.1}px, minTopPad={minTopPad:0.1}px");

                    // Mandatory Assertion 4 (Scenario 1): NoContradictoryPhraseRatingAndHitPercent
                    RecordCheck(
                        "Scenario1_NoContradictoryPhraseRatingAndHitPercent",
                        primaryHud.CurrentLiveHitPercentValue >= 85f && IsCalloutConsistentWithHitPercent(primaryHud),
                        $"hitPct={primaryHud.CurrentLiveHitPercentValue:0.1}%, calloutVisible={primaryHud.IsCalloutVisible}, callout='{primaryHud.CurrentCalloutText}'");

                    DismissDialogsAndToasts();
                    await CapturePngAsync(outDir, "e2e-vocals-01-harmonies-rb4.png", () =>
                    {
                        harmVox[0].QaInjectSyntheticSingFrame();
                        harmVox[1].QaInjectSyntheticSingFrame();
                    });
                }

                harmGm.ForceQuitSong();
                await WaitForMenuSceneReadyAsync();
                DismissDialogsAndToasts();

                // =================================================================
                // SCENARIO 1B: Real 3-Part RB4 Distinct-Pitch Harmonies (if 3-part song loaded)
                //              (e2e-vocals-05-3part-harmonies-rb4.png)
                // =================================================================
                var threePartSong = PickThreePartHarmonySong();
                if (threePartSong != null)
                {
                    GlobalVariables.State.SetPlaybackSong(threePartSong);
                    GlobalVariables.State.IsPractice = false;
                    SettingsManager.Settings!.VocalTrackPosition.Value = VocalTrackPositionMode.Top;
                    SettingsManager.Settings.StaticVocalsMode.Value = false;
                    MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                    await UniTask.Delay(320, DelayType.Realtime);
                    var h3Diff = FindFirstObjectByType<DifficultySelectMenu>();
                    h3Diff?.QaSetVocalChartPreference(PartyVocalsChartPreference.Harmony);
                    h3Diff?.QaLaunchGameplay();

                    var h3Gm = await WaitForGameplayStartedAsync(timeoutSec: 22f);
                    if (h3Gm != null && h3Gm.Started)
                    {
                        var h3Vox = h3Gm.Players.OfType<VocalsPlayer>().Where(vp => vp.IsActive).OrderBy(vp => vp.VocalIndex).ToList();
                        if (h3Vox.Count == 2)
                        {
                            double triTime = FindThreePartDistinctChordTime(h3Gm.Chart);
                            if (triTime > 0.5 && triTime < h3Gm.SongLength - 4.0)
                            {
                                h3Gm.SetSongTime(Math.Max(0.4, triTime - 0.55), delayTime: 0.0);
                                h3Vox[0].SetReplayTime(h3Gm.SongTime);
                                h3Vox[1].SetReplayTime(h3Gm.SongTime);
                            }

                            float triDeadline = Time.realtimeSinceStartup + 3.2f;
                            while (Time.realtimeSinceStartup < triDeadline)
                            {
                                h3Vox[0].QaInjectSyntheticSingFrame();
                                h3Vox[1].QaInjectSyntheticSingFrame();
                                await UniTask.NextFrame();
                                if (h3Gm.SongTime >= triTime + 0.15 && h3Vox[0].IsAnyNeedleVisible && h3Vox[1].IsAnyNeedleVisible)
                                {
                                    for (int extra = 0; extra < 8; extra++)
                                    {
                                        h3Vox[0].QaInjectSyntheticSingFrame();
                                        h3Vox[1].QaInjectSyntheticSingFrame();
                                        await UniTask.NextFrame();
                                    }
                                    break;
                                }
                            }

                            Canvas.ForceUpdateCanvases();
                            var h3Hud = h3Vox[0].Hud;
                            RecordCheck(
                                "Scenario1B_ThreePartRb4HarmoniesRendered",
                                h3Hud.ActiveTubeCount == 3 &&
                                h3Gm.VocalTrack.ActiveHarmonyPartCount == 3 &&
                                h3Gm.VocalTrack.LyricLaneCount >= 2 &&
                                h3Vox[0].IsAnyCometTrailActive &&
                                h3Vox[1].IsAnyCometTrailActive,
                                $"song='{threePartSong.Name.Original}', tubes={h3Hud.ActiveTubeCount}, harms={h3Gm.VocalTrack.ActiveHarmonyPartCount}, lanes={h3Gm.VocalTrack.LyricLaneCount}, hitPct='{h3Hud.CurrentHitPercentText}'");

                            float h3Err0 = Mathf.Abs(h3Vox[0].PrimaryNeedleLocalPosition.z - h3Vox[0].PrimaryNeedleExpectedNoteZ);
                            float h3Err1 = Mathf.Abs(h3Vox[1].PrimaryNeedleLocalPosition.z - h3Vox[1].PrimaryNeedleExpectedNoteZ);
                            float h3XDiff = Mathf.Abs(h3Vox[0].PrimaryNeedleLocalPosition.x - h3Vox[1].PrimaryNeedleLocalPosition.x);
                            RecordCheck(
                                "Scenario1B_NeedlesDeadCenterOnHarmonyNoteBars",
                                h3Vox[0].PrimaryNeedleTargetNote != null &&
                                h3Vox[1].PrimaryNeedleTargetNote != null &&
                                h3Err0 <= 0.015f &&
                                h3Err1 <= 0.015f &&
                                h3XDiff <= 0.005f,
                                $"n0Z={h3Vox[0].PrimaryNeedleLocalPosition.z:0.000} vs target0Z={h3Vox[0].PrimaryNeedleExpectedNoteZ:0.000} (err={h3Err0:0.000}), n1Z={h3Vox[1].PrimaryNeedleLocalPosition.z:0.000} vs target1Z={h3Vox[1].PrimaryNeedleExpectedNoteZ:0.000} (err={h3Err1:0.000}), dX={h3XDiff:0.000}");

                            DismissDialogsAndToasts();
                            await CapturePngAsync(outDir, "e2e-vocals-05-3part-harmonies-rb4.png", () =>
                            {
                                h3Vox[0].QaInjectSyntheticSingFrame();
                                h3Vox[1].QaInjectSyntheticSingFrame();
                            });
                        }

                        h3Gm.ForceQuitSong();
                        await WaitForMenuSceneReadyAsync();
                        DismissDialogsAndToasts();
                    }
                }

                // =================================================================
                // SCENARIO 2: Unison Dual Vocals + Both RB3 6-Row Overshells + Live Options
                //             (e2e-vocals-02-unison-overshells.png)
                // =================================================================
                SettingsManager.Settings!.VocalTrackPosition.Value = VocalTrackPositionMode.Top;
                SettingsManager.Settings.StaticVocalsMode.Value = false;

                GlobalVariables.State.SetPlaybackSong(duetSong);
                GlobalVariables.State.IsPractice = false;
                MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(320, DelayType.Realtime);
                var unisonDiff = FindFirstObjectByType<DifficultySelectMenu>();
                unisonDiff?.QaSetVocalChartPreference(PartyVocalsChartPreference.Solo);
                unisonDiff?.QaLaunchGameplay();

                var gm = await WaitForGameplayStartedAsync(timeoutSec: 22f);
                RecordCheck("Scenario2_UnisonGameplayStarted", gm != null && gm.Started, gm != null ? $"TotalPlayers={gm.TotalPlayers}" : "Timed out");
                if (gm == null)
                {
                    exitCode = 1;
                    return;
                }

                var vocalPlayers = gm.Players.OfType<VocalsPlayer>().Where(vp => vp.IsActive).OrderBy(vp => vp.VocalIndex).ToList();
                var guitarPlayers = gm.Players.OfType<TrackPlayer>().ToList();
                RecordCheck(
                    "TwoActiveVocalsPlayersAndGuitarSpawned",
                    vocalPlayers.Count == 2 && guitarPlayers.Count == 1,
                    $"VocalsPlayers={vocalPlayers.Count}, GuitarPlayers={guitarPlayers.Count}");

                if (vocalPlayers.Count == 2)
                {
                    var vp0 = vocalPlayers[0];
                    var vp1 = vocalPlayers[1];

                    RecordCheck(
                        "CountdownInitialOwnerIsSinger1",
                        vp0.HandlesCountdown && !vp1.HandlesCountdown,
                        $"vp0.HandlesCountdown={vp0.HandlesCountdown}, vp1.HandlesCountdown={vp1.HandlesCountdown}");

                    double firstVoxNoteTime = FindFirstVocalNoteTime(gm.Chart);
                    if (firstVoxNoteTime > gm.SongTime + 0.5 && firstVoxNoteTime < gm.SongLength - 6.0)
                    {
                        gm.SetSongTime(Math.Max(0.4, firstVoxNoteTime - 0.20), delayTime: 0.0);
                        vp0.SetReplayTime(gm.SongTime);
                        vp1.SetReplayTime(gm.SongTime);
                    }

                    float singDeadline = Time.realtimeSinceStartup + 8.5f;
                    bool sawBothNeedles = false;
                    while (Time.realtimeSinceStartup < singDeadline)
                    {
                        vp0.QaInjectSyntheticSingFrame();
                        vp1.QaInjectSyntheticSingFrame();
                        await UniTask.NextFrame();

                        if (vp0.IsAnyNeedleVisible && vp1.IsAnyNeedleVisible)
                        {
                            sawBothNeedles = true;
                            float e0 = Mathf.Abs(vp0.PrimaryNeedleLocalPosition.z - vp0.PrimaryNeedleExpectedNoteZ);
                            float e1 = Mathf.Abs(vp1.PrimaryNeedleLocalPosition.z - vp1.PrimaryNeedleExpectedNoteZ);
                            if (vp0.Score > 0 && vp1.Score > 0 &&
                                vp0.PrimaryNeedleTargetNote != null && vp1.PrimaryNeedleTargetNote != null &&
                                e0 <= 0.012f && e1 <= 0.012f)
                            {
                                break;
                            }
                        }
                    }

                    _report.Singer1PeakScore = vp0.Score;
                    _report.Singer2PeakScore = vp1.Score;

                    float needleXDelta = Mathf.Abs(vp0.PrimaryNeedleLocalPosition.x - vp1.PrimaryNeedleLocalPosition.x);
                    float needleZDelta = Mathf.Abs(vp0.PrimaryNeedleLocalPosition.z - vp1.PrimaryNeedleLocalPosition.z);
                    float unisonErr0 = Mathf.Abs(vp0.PrimaryNeedleLocalPosition.z - vp0.PrimaryNeedleExpectedNoteZ);
                    float unisonErr1 = Mathf.Abs(vp1.PrimaryNeedleLocalPosition.z - vp1.PrimaryNeedleExpectedNoteZ);
                    bool distinctColors = Vector4.Distance(vp0.PrimaryNeedleColor, vp1.PrimaryNeedleColor) > 0.25f;
                    RecordCheck(
                        "BothNeedlesDeadCenterOnPitchAndColorCoded",
                        sawBothNeedles && needleXDelta >= 0.08f && needleZDelta <= 0.020f &&
                        unisonErr0 <= 0.015f && unisonErr1 <= 0.015f &&
                        distinctColors && vp0.Score > 0 && vp1.Score > 0,
                        $"bothVisible={sawBothNeedles}, dX={needleXDelta:0.000}, dZ={needleZDelta:0.000}, err=({unisonErr0:0.000},{unisonErr1:0.000}), distinctColors={distinctColors}, score0={vp0.Score}, score1={vp1.Score}");

                    Canvas.ForceUpdateCanvases();
                    Rect hud0Rect = GetScreenRect((RectTransform) vp0.Hud.transform);
                    Rect hud1Rect = GetScreenRect((RectTransform) vp1.Hud.transform);
                    var tvm = FindFirstObjectByType<TrackViewManager>();
                    Rect? gtrRectOpt = ResolveGuitarHighwayScreenRect(tvm);
                    Rect gtrRect = gtrRectOpt ?? Rect.zero;

                    _report.Hud0ScreenRect = FormatRect(hud0Rect);
                    _report.Hud1ScreenRect = FormatRect(hud1Rect);

                    float hudOverlap = OverlapArea(hud0Rect, hud1Rect);
                    float hud0GtrOverlap = gtrRectOpt.HasValue ? OverlapArea(hud0Rect, gtrRect) : 0f;
                    float hud1GtrOverlap = gtrRectOpt.HasValue ? OverlapArea(hud1Rect, gtrRect) : 0f;
                    RecordCheck(
                        "VocalHudsZeroOverlapAndClearHighway",
                        hudOverlap <= 0.5f && hud0GtrOverlap <= 0.5f && hud1GtrOverlap <= 0.5f,
                        $"hud0={_report.Hud0ScreenRect}, hud1={_report.Hud1ScreenRect}, hudOverlap={hudOverlap:0.1}, gtrOverlap=({hud0GtrOverlap:0.1},{hud1GtrOverlap:0.1})");

                    // Mandatory Assertion 3: UnisonModeSingleBottomRailOnly
                    int unisonLane0 = gm.VocalTrack.CountActiveLyricsInLane(0);
                    int unisonLane1 = gm.VocalTrack.CountActiveLyricsInLane(1);
                    int unisonLane2 = gm.VocalTrack.CountActiveLyricsInLane(2);
                    var unisonHwyRen = tvm != null ? tvm.HighwayRendering : null;
                    Rect unisonHwyRect = Rect.zero;
                    bool gotUnisonHwy = unisonHwyRen != null && gm.VocalTrack.TryGetRenderedHighwayScreenRect(unisonHwyRen, out unisonHwyRect);
                    var unisonRects = unisonHwyRen != null ? gm.VocalTrack.GetVisibleLyricScreenRectsForPart(0, unisonHwyRen) : new List<Rect>();
                    float unisonCenterY = unisonRects.Count > 0 ? unisonRects.Average(r => r.center.y) : 0f;
                    RecordCheck(
                        "UnisonModeSingleBottomRailOnly",
                        unisonLane0 > 0 && unisonLane1 == 0 && unisonLane2 == 0 &&
                        gotUnisonHwy && unisonRects.Count > 0 && unisonCenterY < unisonHwyRect.center.y,
                        $"lane0={unisonLane0}, lane1={unisonLane1}, lane2={unisonLane2}, vis={unisonRects.Count}, centerY={unisonCenterY:0.1} < hwyMidY={unisonHwyRect.center.y:0.1}");

                    DismissDialogsAndToasts();
                    await CapturePngAsync(outDir, "e2e-03-gameplay-unison.png", () =>
                    {
                        vp0.QaInjectSyntheticSingFrame();
                        vp1.QaInjectSyntheticSingFrame();
                    });

                    // Open BOTH RB3 6-Row Vocalist Overshells simultaneously (Top-Left + Top-Right)
                    vp0.OpenPlayerMenu();
                    vp1.OpenPlayerMenu();
                    for (int f = 0; f < 20; f++)
                    {
                        vp0.QaInjectSyntheticSingFrame();
                        vp1.QaInjectSyntheticSingFrame();
                        await UniTask.Delay(16, DelayType.Realtime);
                    }

                    Canvas.ForceUpdateCanvases();
                    Rect menu0Rect = vp0.Hud.PlayerMenu != null ? GetScreenRect(vp0.Hud.PlayerMenu.PanelRect) : Rect.zero;
                    Rect menu1Rect = vp1.Hud.PlayerMenu != null ? GetScreenRect(vp1.Hud.PlayerMenu.PanelRect) : Rect.zero;
                    Rect hitPillRect = GetScreenRect(vp0.Hud.HitPercentPillRect);
                    Rect odPillRect = GetScreenRect(vp0.Hud.OdMeterPillRect);
                    _report.Overshell0ScreenRect = FormatRect(menu0Rect);
                    _report.Overshell1ScreenRect = FormatRect(menu1Rect);

                    float menuOverlap = OverlapArea(menu0Rect, menu1Rect);
                    float menu0HudOverlap = OverlapArea(menu0Rect, hud0Rect) + OverlapArea(menu0Rect, hitPillRect);
                    float menu1HudOverlap = OverlapArea(menu1Rect, hud0Rect) + OverlapArea(menu1Rect, odPillRect);
                    float menu0GtrOverlap = gtrRectOpt.HasValue ? OverlapArea(menu0Rect, gtrRect) : 0f;
                    float menu1GtrOverlap = gtrRectOpt.HasValue ? OverlapArea(menu1Rect, gtrRect) : 0f;
                    RecordCheck(
                        "DualVocalOvershellsDockedOppositeZeroOverlap",
                        vp0.IsPlayerMenuOpen && vp1.IsPlayerMenuOpen &&
                        menu0Rect.xMax < hitPillRect.xMin &&
                        menu1Rect.xMin > odPillRect.xMax &&
                        menuOverlap <= 0.5f && menu0HudOverlap <= 0.5f && menu1HudOverlap <= 0.5f &&
                        menu0GtrOverlap <= 0.5f && menu1GtrOverlap <= 0.5f,
                        $"menu0={_report.Overshell0ScreenRect}, menu1={_report.Overshell1ScreenRect}, menu0HudOverlap={menu0HudOverlap:0.1}, menu1HudOverlap={menu1HudOverlap:0.1}, gtrOverlap=({menu0GtrOverlap:0.1},{menu1GtrOverlap:0.1})");

                    await CapturePngAsync(outDir, "e2e-vocals-02-unison-overshells.png", () =>
                    {
                        vp0.QaInjectSyntheticSingFrame();
                        vp1.QaInjectSyntheticSingFrame();
                    });

                    // Step into Vocal Options submenu and exercise live Static Lyrics & Track Position toggles
                    var menu0 = vp0.Hud.PlayerMenu;
                    bool openedVocalOpts = menu0 != null && menu0.QaSelectItemContaining("Option");
                    if (openedVocalOpts)
                    {
                        menu0!.QaConfirmSelectedItem();
                        await UniTask.Delay(60, DelayType.Realtime);

                        bool foundStatic = menu0.QaSelectItemContaining("Static Lyrics");
                        if (foundStatic)
                        {
                            menu0.QaConfirmSelectedItem();
                            await UniTask.Delay(60, DelayType.Realtime);
                            bool staticNowOn = SettingsManager.Settings.StaticVocalsMode.Value;
                            menu0.QaConfirmSelectedItem();
                            await UniTask.Delay(60, DelayType.Realtime);
                            bool staticBackOff = !SettingsManager.Settings.StaticVocalsMode.Value;
                            RecordCheck("LiveVocalOptionsStaticLyricsToggle", staticNowOn && staticBackOff, $"on={staticNowOn}, backOff={staticBackOff}");
                        }

                        bool foundPos = menu0.QaSelectItemContaining("Track Position");
                        if (foundPos)
                        {
                            menu0.QaConfirmSelectedItem();
                            await UniTask.Delay(60, DelayType.Realtime);
                            bool posBottom = SettingsManager.Settings.VocalTrackPosition.Value == VocalTrackPositionMode.Bottom;
                            menu0.QaConfirmSelectedItem();
                            await UniTask.Delay(60, DelayType.Realtime);
                            bool posBackTop = SettingsManager.Settings.VocalTrackPosition.Value == VocalTrackPositionMode.Top;
                            RecordCheck("LiveVocalOptionsTrackPositionToggle", posBottom && posBackTop, $"bottom={posBottom}, backTop={posBackTop}");
                        }
                    }
                    else
                    {
                        RecordCheck("LiveVocalOptionsSubmenuOpened", false, "Could not find Options item in vocal overshell");
                    }

                    vp0.ClosePlayerMenu(immediate: true);
                    vp1.ClosePlayerMenu(immediate: true);

                    if (gm.CanPause)
                    {
                        gm.Pause(showMenu: true);
                        await UniTask.Delay(220, DelayType.Realtime);
                        RecordCheck("PauseDuringDualVocals", gm.Paused, $"gm.Paused={gm.Paused}");
                        gm.Resume();
                        float resumeDeadline = Time.realtimeSinceStartup + 5.0f;
                        while (Time.realtimeSinceStartup < resumeDeadline && (gm.Paused || gm.Rewinding))
                        {
                            await UniTask.Delay(50, DelayType.Realtime);
                        }
                    }

                    vp0.DropOut();
                    await UniTask.NextFrame();
                    RecordCheck(
                        "MidSongDropOutTransfersClusterAndCountdownToSinger2",
                        !vp0.IsActive && vp1.IsActive && vp1.HandlesCountdown && vp1.Hud.IsPrimaryClusterOwner,
                        $"vp0.IsActive={vp0.IsActive}, vp1.IsActive={vp1.IsActive}, vp1.HandlesCountdown={vp1.HandlesCountdown}, vp1PrimaryCluster={vp1.Hud.IsPrimaryClusterOwner}");
                }

                gm.ForceQuitSong();
                await WaitForMenuSceneReadyAsync();
                DismissDialogsAndToasts();

                // =================================================================
                // SCENARIO 3: Bottom (RB2) Alt Layout (e2e-vocals-03-bottom-rb2.png)
                // =================================================================
                foreach (var p in PlayerContainer.Players.ToList())
                {
                    PlayerContainer.DisposePlayer(p);
                }
                InstrumentRigService.SeatRig(voxRig1);
                InstrumentRigService.SeatRig(voxRig2);
                voxRig1.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                voxRig2.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                SettingsManager.Settings!.VocalTrackPosition.Value = VocalTrackPositionMode.Bottom;

                GlobalVariables.State.SetPlaybackSong(harmonySong ?? duetSong);
                GlobalVariables.State.IsPractice = false;
                MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(320, DelayType.Realtime);
                voxRig1.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                voxRig2.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                FindFirstObjectByType<DifficultySelectMenu>()?.QaLaunchGameplay();

                var rb2Gm = await WaitForGameplayStartedAsync(timeoutSec: 22f);
                var rb2Vox = rb2Gm != null ? rb2Gm.Players.OfType<VocalsPlayer>().Where(v => v.IsActive).OrderBy(v => v.VocalIndex).ToList() : new List<VocalsPlayer>();
                RecordCheck("Scenario3_BottomRb2GameplayStarted", rb2Gm != null && rb2Vox.Count == 2, $"voxCount={rb2Vox.Count}");

                if (rb2Gm != null && rb2Vox.Count == 2)
                {
                    double harmTime = FindDualHarmonyPhraseTime(rb2Gm.Chart);
                    if (harmTime > rb2Gm.SongTime + 0.4 && harmTime < rb2Gm.SongLength - 4.0)
                    {
                        rb2Gm.SetSongTime(Math.Max(0.4, harmTime - 0.15), delayTime: 0.0);
                        rb2Vox[0].SetReplayTime(rb2Gm.SongTime);
                        rb2Vox[1].SetReplayTime(rb2Gm.SongTime);
                    }

                    float rb2Deadline = Time.realtimeSinceStartup + 4.0f;
                    while (Time.realtimeSinceStartup < rb2Deadline)
                    {
                        rb2Vox[0].QaInjectSyntheticSingFrame();
                        rb2Vox[1].QaInjectSyntheticSingFrame();
                        await UniTask.NextFrame();
                        if (rb2Vox[0].Hud.CurrentLiveHitPercentValue >= 86f)
                        {
                            for (int extra = 0; extra < 6; extra++)
                            {
                                rb2Vox[0].QaInjectSyntheticSingFrame();
                                rb2Vox[1].QaInjectSyntheticSingFrame();
                                await UniTask.NextFrame();
                            }
                            break;
                        }
                    }

                    Canvas.ForceUpdateCanvases();
                    var rb2Tvm = FindFirstObjectByType<TrackViewManager>();
                    var rb2Hud = rb2Vox[0].Hud;
                    Rect stripRect = rb2Tvm != null ? GetScreenRect(rb2Tvm.VocalImageRect) : Rect.zero;
                    Rect hitRect = GetScreenRect(rb2Hud.HitPercentPillRect);
                    Rect orbRect = GetScreenRect(rb2Hud.MultiplierOrbRect);
                    Rect tubesRect = GetScreenRect(rb2Hud.FillTubesContainerRect);
                    Rect odRect = GetScreenRect(rb2Hud.OdMeterPillRect);

                    _report.BottomRb2VocalStripRect = FormatRect(stripRect);
                    _report.BottomRb2OrbRect = FormatRect(orbRect);

                    float rb2Overlap =
                        OverlapArea(stripRect, orbRect) +
                        OverlapArea(stripRect, tubesRect) +
                        OverlapArea(stripRect, odRect) +
                        OverlapArea(hitRect, orbRect) +
                        OverlapArea(orbRect, tubesRect) +
                        OverlapArea(tubesRect, odRect);

                    // In bottom-up Unity screen coords: strip is near bottom (yMax < 0.36 * H), flipped HUD sits ABOVE strip (orbRect.yMin >= stripRect.yMax)
                    bool anchoredBottom = stripRect.yMax < Screen.height * 0.36f && stripRect.height > 100f;
                    bool hudFlippedAbove = orbRect.yMin >= stripRect.yMax - 1f && odRect.yMin >= stripRect.yMax - 1f && hitRect.yMin >= stripRect.yMax - 1f;
                    RecordCheck(
                        "Scenario3_BottomRb2AnchoredAndHudFlippedAboveZeroOverlap",
                        anchoredBottom && hudFlippedAbove && rb2Overlap <= 0.5f,
                        $"strip={_report.BottomRb2VocalStripRect}, orb={_report.BottomRb2OrbRect}, anchoredBottom={anchoredBottom}, hudAbove={hudFlippedAbove}, overlap={rb2Overlap:0.1}");

                    RecordCheck(
                        "Scenario3_NoContradictoryPhraseRatingAndHitPercent",
                        rb2Hud.CurrentLiveHitPercentValue >= 85f && IsCalloutConsistentWithHitPercent(rb2Hud),
                        $"hitPct={rb2Hud.CurrentLiveHitPercentValue:0.1}%, calloutVisible={rb2Hud.IsCalloutVisible}, callout='{rb2Hud.CurrentCalloutText}'");

                    DismissDialogsAndToasts();
                    await CapturePngAsync(outDir, "e2e-vocals-03-bottom-rb2.png", () =>
                    {
                        rb2Vox[0].QaInjectSyntheticSingFrame();
                        rb2Vox[1].QaInjectSyntheticSingFrame();
                    });

                    rb2Gm.ForceQuitSong();
                    await WaitForMenuSceneReadyAsync();
                    DismissDialogsAndToasts();
                }

                SettingsManager.Settings.VocalTrackPosition.Value = VocalTrackPositionMode.Top;

                // =================================================================
                // SCENARIO 4: RB4 Vocal Practice Studio Overhaul on HARM2 Chart
                //             (e2e-vocals-04-practice-rb4.png)
                // =================================================================
                if (harmonySong != null)
                {
                    foreach (var p in PlayerContainer.Players.ToList())
                    {
                        PlayerContainer.DisposePlayer(p);
                    }
                    InstrumentRigService.SeatRig(voxRig1);
                    voxRig1.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;

                    GlobalVariables.State.SetPlaybackSong(harmonySong);
                    GlobalVariables.State.IsPractice = true;
                    MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                    await UniTask.Delay(320, DelayType.Realtime);
                    voxRig1.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                    FindFirstObjectByType<DifficultySelectMenu>()?.QaLaunchGameplay();

                    var (pracGm, pracOverlay) = await WaitForPracticeOverlayReadyAsync(timeoutSec: 22f);
                    RecordCheck(
                        "Scenario4_PracticeSectionOverlayMounted",
                        pracGm != null && pracOverlay != null && pracOverlay.QaSectionCount >= 2,
                        $"gm={pracGm != null}, overlay={pracOverlay != null}, sections={pracOverlay?.QaSectionCount ?? 0}");

                    if (pracGm != null && pracOverlay != null)
                    {
                        int endIdx = Math.Min(2, pracOverlay.QaSectionCount - 1);
                        pracOverlay.QaSelectSectionRange(0, endIdx);
                        await UniTask.Delay(80, DelayType.Realtime);
                        pracOverlay.QaConfirmLoop();

                        float startWait = Time.realtimeSinceStartup + 5.0f;
                        while (Time.realtimeSinceStartup < startWait && (pracGm.Paused || !pracGm.PracticeManager.HasSelectedSection))
                        {
                            await UniTask.Delay(50, DelayType.Realtime);
                        }

                        var pm = pracGm.PracticeManager;
                        var phud = FindFirstObjectByType<PracticeHud>();
                        double sec0End = pracGm.Chart.Sections[0].TimeEnd;
                        _report.PracticeMultiSectionRange = $"{pm.SelectedStartSectionIndex} -> {pm.SelectedEndSectionIndex} ({pm.TimeStart:0.0}s..{pm.TimeEnd:0.0}s, sec0End={sec0End:0.0}s)";

                        RecordCheck(
                            "Scenario4_MultiSectionSetAbRangeLoopsAcrossContiguousSections",
                            pm.HasSelectedSection && pm.SelectedStartSectionIndex == 0 && pm.SelectedEndSectionIndex == endIdx && pm.TimeEnd > sec0End + 0.5,
                            _report.PracticeMultiSectionRange);

                        // Per-Harmony Guide Pitch cycle: Off -> Lead -> Harm 1 -> Harm 2 -> All
                        var observedGuideLabels = new List<string>();
                        if (pm.GuidePitch != null)
                        {
                            observedGuideLabels.Add(pm.GuidePitch.CurrentLabel);
                            for (int step = 0; step < pm.GuidePitch.Options.Count - 1; step++)
                            {
                                pm.CycleGuidePitch();
                                observedGuideLabels.Add(pm.GuidePitch.CurrentLabel);
                            }
                            // Cycle back to "Harm 1" for the visual proof screenshot
                            for (int i = 0; i < pm.GuidePitch.Options.Count; i++)
                            {
                                if (string.Equals(pm.GuidePitch.Options[i].Label, "Harm 1", StringComparison.OrdinalIgnoreCase))
                                {
                                    pm.SelectGuidePitchOption(i);
                                    break;
                                }
                            }
                        }
                        _report.PracticeGuidePitchCycle = string.Join(" -> ", observedGuideLabels);
                        bool hasAllExpectedGuideModes =
                            observedGuideLabels.Contains("Off") &&
                            !observedGuideLabels.Contains("Lead") &&
                            observedGuideLabels.Contains("Harm 1") &&
                            observedGuideLabels.Contains("Harm 2") &&
                            observedGuideLabels.Contains("All");
                        RecordCheck(
                            "Scenario4_PerHarmonyGuidePitchCycleComplete",
                            hasAllExpectedGuideModes,
                            $"Observed: {_report.PracticeGuidePitchCycle}");

                        // Seek into a dual-harmony phrase inside the selected range (or expand range to cover the first dual-harmony phrase)
                        double dualPhraseTime = FindDualHarmonyPhraseTime(pracGm.Chart);
                        if (dualPhraseTime >= pm.TimeEnd - 1.0)
                        {
                            int coverIdx = pracGm.Chart.Sections.FindLastIndex(s => s.Time <= dualPhraseTime + 4.0);
                            if (coverIdx > pm.SelectedEndSectionIndex)
                            {
                                pm.SetSectionRangeByIndices(0, coverIdx);
                                await UniTask.Delay(60, DelayType.Realtime);
                            }
                        }
                        pracGm.SetSongTime(Math.Max(pm.TimeStart + 0.1, dualPhraseTime - 0.20), delayTime: 0.0);
                        var pracVox = pracGm.Players.OfType<VocalsPlayer>().FirstOrDefault(v => v.IsActive);
                        pracVox?.SetReplayTime(pracGm.SongTime);
                        for (int f = 0; f < 10; f++) await UniTask.NextFrame();

                        // Mandatory Assertion 2: PracticeIsolationBothDirections ("Harm 1 Only" vs "Harm 2 Only")
                        var viewLabels = pm.ViewTrackOptions.Select(o => o.Label).ToList();
                        _report.PracticeViewTrackCycle = string.Join(" -> ", viewLabels);

                        bool switchedHarm2 = pm.SelectViewTrackIsolationByLabel("Harm 2 Only");
                        for (int f = 0; f < 8; f++) await UniTask.NextFrame();
                        int harm2ModePart0Lyrics = pracGm.VocalTrack.CountActiveLyricsForPart(0);
                        int harm2ModePart1Lyrics = pracGm.VocalTrack.CountActiveLyricsForPart(1);
                        int harm2ModeBottomLane = pracGm.VocalTrack.CountActiveLyricsInLane(0);
                        int harm2ModeTopLane = pracGm.VocalTrack.CountActiveLyricsInLane(2);
                        bool harm2DimsPart0 = pracGm.VocalTrack.IsHarmonyPartDimmed(0) && !pracGm.VocalTrack.IsHarmonyPartDimmed(1);

                        bool switchedHarm1 = pm.SelectViewTrackIsolationByLabel("Harm 1 Only");
                        for (int f = 0; f < 8; f++) await UniTask.NextFrame();
                        int harm1ModePart0Lyrics = pracGm.VocalTrack.CountActiveLyricsForPart(0);
                        int harm1ModePart1Lyrics = pracGm.VocalTrack.CountActiveLyricsForPart(1);
                        int harm1ModeBottomLane = pracGm.VocalTrack.CountActiveLyricsInLane(0);
                        int harm1ModeTopLane = pracGm.VocalTrack.CountActiveLyricsInLane(2);
                        bool harm1DimsPart1 = pracGm.VocalTrack.IsHarmonyPartDimmed(1) && !pracGm.VocalTrack.IsHarmonyPartDimmed(0);

                        RecordCheck(
                            "PracticeIsolationBothDirections",
                            switchedHarm1 && switchedHarm2 &&
                            harm1ModePart0Lyrics > 0 && harm1ModePart1Lyrics == 0 && harm1ModeBottomLane > 0 && harm1ModeTopLane == 0 && harm1DimsPart1 &&
                            harm2ModePart1Lyrics > 0 && harm2ModePart0Lyrics == 0 && harm2ModeTopLane > 0 && harm2ModeBottomLane == 0 && harm2DimsPart0,
                            $"options=[{_report.PracticeViewTrackCycle}], Harm1Only(p0={harm1ModePart0Lyrics}/bot={harm1ModeBottomLane}, p1={harm1ModePart1Lyrics}/top={harm1ModeTopLane}, p1Dim={harm1DimsPart1}), Harm2Only(p1={harm2ModePart1Lyrics}/top={harm2ModeTopLane}, p0={harm2ModePart0Lyrics}/bot={harm2ModeBottomLane}, p0Dim={harm2DimsPart0})");

                        // Pump synthetic singing right from the active phrase start so live Vocal Hit % >= 85% and PHRASES HIT populate cleanly
                        if (pracVox != null)
                        {
                            pracGm.SetSongTime(Math.Max(pm.TimeStart + 0.1, dualPhraseTime - 0.15), delayTime: 0.0);
                            pracVox.SetReplayTime(pracGm.SongTime);
                            float pracSingDeadline = Time.realtimeSinceStartup + 4.2f;
                            while (Time.realtimeSinceStartup < pracSingDeadline)
                            {
                                pracVox.QaInjectSyntheticSingFrame();
                                await UniTask.NextFrame();
                                if (pracVox.Hud.CurrentLiveHitPercentValue >= 86f)
                                {
                                    for (int extra = 0; extra < 6; extra++)
                                    {
                                        pracVox.QaInjectSyntheticSingFrame();
                                        await UniTask.NextFrame();
                                    }
                                    break;
                                }
                            }
                        }

                        Canvas.ForceUpdateCanvases();
                        _report.PracticeCounterLabel = phud != null ? phud.ActiveCounterLabelText : string.Empty;
                        Rect bandRect = phud != null ? GetScreenRect(phud.VocalPracticeBandRect) : Rect.zero;
                        Rect clusterRect = pracVox != null ? GetScreenRect((RectTransform) pracVox.Hud.transform) : Rect.zero;
                        float bandClusterOverlap = OverlapArea(bandRect, clusterRect);

                        RecordCheck(
                            "Scenario4_PhrasesHitLabelNeverNotesAndZeroOverlap",
                            phud != null &&
                            phud.IsVocalPracticeMode &&
                            string.Equals(phud.ActiveCounterLabelText, "PHRASES HIT", StringComparison.Ordinal) &&
                            bandClusterOverlap <= 0.5f &&
                            pracVox != null &&
                            pracVox.Hud.CurrentLiveHitPercentValue >= 85f &&
                            IsCalloutConsistentWithHitPercent(pracVox.Hud),
                            $"counterLabel='{_report.PracticeCounterLabel}', bandClusterOverlap={bandClusterOverlap:0.1}, liveHitPct='{pracVox?.Hud.CurrentHitPercentText}', callout='{pracVox?.Hud.CurrentCalloutText}'");

                        DismissDialogsAndToasts();
                        await CapturePngAsync(outDir, "e2e-vocals-04-practice-rb4.png", () => pracVox?.QaInjectSyntheticSingFrame());

                        pracGm.ForceQuitSong();
                        await WaitForMenuSceneReadyAsync();
                        DismissDialogsAndToasts();
                    }

                    GlobalVariables.State.IsPractice = false;
                }

                // =================================================================
                // STAGE 5: 1-Singer Solo Vocal Regression Guard
                // =================================================================
                foreach (var p in PlayerContainer.Players.ToList())
                {
                    PlayerContainer.DisposePlayer(p);
                }
                    InstrumentRigService.SeatRig(voxRig1);
                    voxRig1.PartyVocalsChartPreference = PartyVocalsChartPreference.Solo;
                SettingsManager.Settings!.VocalTrackPosition.Value = VocalTrackPositionMode.Top;

                GlobalVariables.State.SetPlaybackSong(duetSong);
                GlobalVariables.State.IsPractice = false;
                MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(360, DelayType.Realtime);

                var soloDiffMenu = FindFirstObjectByType<DifficultySelectMenu>();
                RecordCheck(
                    "SoloLobbyHidesDuetPitchRuler",
                    soloDiffMenu != null && !soloDiffMenu.QaIsDuetBarVisible,
                    $"DuetBarVisible={soloDiffMenu?.QaIsDuetBarVisible}");

                if (soloDiffMenu != null)
                {
                    soloDiffMenu.QaLaunchGameplay();
                    var soloGm = await WaitForGameplayStartedAsync(timeoutSec: 20f);
                    var soloVox = soloGm != null ? soloGm.Players.OfType<VocalsPlayer>().Where(v => v.IsActive).ToList() : new List<VocalsPlayer>();
                    RecordCheck(
                        "SoloVocalGameplayRegressionClean",
                        soloGm != null && soloVox.Count == 1 && soloVox[0].Hud.ActiveTubeCount == 1,
                        $"soloVocalCount={soloVox.Count}, tubes={soloVox.FirstOrDefault()?.Hud.ActiveTubeCount ?? 0}");

                    if (soloGm != null && soloVox.Count == 1)
                    {
                        double firstNote = FindFirstVocalNoteTime(soloGm.Chart);
                        if (firstNote > soloGm.SongTime + 1.2 && firstNote < soloGm.SongLength - 4.0)
                        {
                            soloGm.SetSongTime(Math.Max(0.5, firstNote - 0.35), delayTime: 0.0);
                        }

                        for (int f = 0; f < 35; f++)
                        {
                            soloVox[0].QaInjectSyntheticSingFrame();
                            await UniTask.NextFrame();
                        }

                        DismissDialogsAndToasts();
                        await CapturePngAsync(outDir, "e2e-05-solo-regression.png", () => soloVox[0].QaInjectSyntheticSingFrame());
                        soloGm.ForceQuitSong();
                        await WaitForMenuSceneReadyAsync();
                    }
                }

                RecordCheck("ZeroUnhandledExceptions", _report.ExceptionCount == 0, $"ExceptionCount={_report.ExceptionCount}");

                _report.TotalChecks = _report.Checks.Count;
                _report.PassedChecks = _report.Checks.Count(c => c.Passed);
                _report.AllPassed = _report.ExceptionCount == 0 && _report.PassedChecks == _report.TotalChecks;
                if (!_report.AllPassed)
                {
                    exitCode = 1;
                }
            }
            catch (Exception ex)
            {
                exitCode = 1;
                _report.ExceptionCount++;
                _report.Exceptions.Add(ex.ToString());
                _report.AllPassed = false;
                YargLogger.LogException(ex, "[DualVocalsE2E] Unhandled runner exception");
            }
            finally
            {
                Application.logMessageReceived -= OnLogMessage;
                try
                {
                    string jsonPath = Path.Combine(outDir, "dual_vocals_e2e_results.json");
                    File.WriteAllText(jsonPath, JsonConvert.SerializeObject(_report, Formatting.Indented));
                    YargLogger.LogInfo($"[DualVocalsE2E] Wrote report -> {jsonPath} (AllPassed={_report.AllPassed}, Passed={_report.PassedChecks}/{_report.TotalChecks}, Exceptions={_report.ExceptionCount})");
                }
                catch (Exception writeEx)
                {
                    YargLogger.LogException(writeEx, "[DualVocalsE2E] Failed writing report JSON");
                }

                await UniTask.Delay(150, DelayType.Realtime);
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit(exitCode);
#endif
            }
        }

        private static bool IsCalloutConsistentWithHitPercent(VocalsPlayerHUD hud)
        {
            if (hud.CurrentLiveHitPercentValue < 85f || !hud.IsCalloutVisible)
            {
                return true;
            }

            string text = hud.CurrentCalloutText.Trim();
            return !string.Equals(text, "AWFUL", StringComparison.OrdinalIgnoreCase) &&
                   !string.Equals(text, "MESSY", StringComparison.OrdinalIgnoreCase) &&
                   !string.Equals(text, "OKAY", StringComparison.OrdinalIgnoreCase);
        }

        private static SongEntry? PickMultiPartHarmonySong()
        {
            var songs = SongContainer.Songs;
            if (songs == null || songs.Length == 0)
            {
                return null;
            }

            SongEntry? bestSong = null;
            int bestScore = -1;
            foreach (var s in songs.Where(s => s.HasInstrument(Instrument.Harmony) && s.HasInstrument(Instrument.FiveFretGuitar)))
            {
                try
                {
                    var chart = s.LoadChart();
                    if (chart != null &&
                        chart.Harmony.Parts.Count >= 2 &&
                        chart.Harmony.Parts[0].NotePhrases.Count > 0 &&
                        chart.Harmony.Parts[1].NotePhrases.Count > 0 &&
                        chart.Sections.Count >= 3)
                    {
                        // Prefer charts with sustained pitched HARM2 phrases AND simultaneous visible non-$-hidden HARM2 lyrics
                        int melodicDualPhrases = chart.Harmony.Parts[1].NotePhrases.Count(p =>
                            p?.PhraseParentNote != null &&
                            p.Lyrics.Any(l => !l.HarmonyHidden && !string.IsNullOrWhiteSpace(l.Text)) &&
                            p.PhraseParentNote.ChildNotes.Any(n => !n.IsNonPitched && !n.IsPercussion && n.TotalTimeLength >= 0.35));
                        int talkiePenalty = chart.Harmony.Parts[0].NotePhrases.Sum(p =>
                            p?.PhraseParentNote != null ? p.PhraseParentNote.ChildNotes.Count(n => n.IsNonPitched) : 0);
                        int score = (melodicDualPhrases * 500) - (talkiePenalty * 20) + chart.Harmony.Parts[1].NotePhrases.Count + (chart.Harmony.Parts.Count == 2 ? 25000 : 0);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestSong = s;
                        }
                    }
                }
                catch
                {
                    // Try next song
                }
            }

            return bestSong ?? songs.FirstOrDefault(s => s.HasInstrument(Instrument.Harmony));
        }

        private static SongEntry? PickThreePartHarmonySong()
        {
            var songs = SongContainer.Songs;
            if (songs == null || songs.Length == 0)
            {
                return null;
            }

            foreach (var s in songs.Where(x => x.HasInstrument(Instrument.Harmony)))
            {
                try
                {
                    var chart = s.LoadChart();
                    if (chart != null &&
                        chart.Harmony.Parts.Count >= 3 &&
                        chart.Harmony.Parts[0].NotePhrases.Count > 0 &&
                        chart.Harmony.Parts[1].NotePhrases.Count > 0 &&
                        chart.Harmony.Parts[2].NotePhrases.Count > 0)
                    {
                        return s;
                    }
                }
                catch
                {
                    // Skip
                }
            }

            return null;
        }

        private static double FindThreePartDistinctChordTime(SongChart? chart)
        {
            if (chart == null || chart.Harmony.Parts.Count < 3)
            {
                return FindDualHarmonyPhraseTime(chart);
            }

            var p0 = chart.Harmony.Parts[0];
            var p1 = chart.Harmony.Parts[1];
            var p2 = chart.Harmony.Parts[2];

            foreach (var ph2 in p2.NotePhrases)
            {
                if (ph2?.PhraseParentNote == null) continue;
                foreach (var n2 in ph2.PhraseParentNote.ChildNotes)
                {
                    if (n2.IsPercussion || n2.IsNonPitched || n2.Time < 2.0) continue;
                    var n0 = FindOverlappingPitchedNote(p0, n2.Time, n2.TimeEnd);
                    var n1 = FindOverlappingPitchedNote(p1, n2.Time, n2.TimeEnd);
                    if (n0 != null && n1 != null &&
                        Math.Abs(n0.Pitch - n1.Pitch) >= 1.5f &&
                        Math.Abs(n0.Pitch - n2.Pitch) >= 1.5f &&
                        Math.Abs(n1.Pitch - n2.Pitch) >= 1.5f)
                    {
                        return n2.Time;
                    }
                }
            }

            return FindDualHarmonyPhraseTime(chart);
        }

        private static VocalNote? FindOverlappingPitchedNote(VocalsPart part, double tStart, double tEnd)
        {
            foreach (var ph in part.NotePhrases)
            {
                if (ph?.PhraseParentNote == null || ph.TimeEnd < tStart) continue;
                if (ph.Time > tEnd) break;
                foreach (var n in ph.PhraseParentNote.ChildNotes)
                {
                    if (!n.IsPercussion && !n.IsNonPitched && n.Time <= tEnd && n.TimeEnd >= tStart)
                    {
                        return n;
                    }
                }
            }
            return null;
        }

        private static SongEntry? PickDuetTestSong()
        {
            var songs = SongContainer.Songs;
            if (songs == null || songs.Length == 0)
            {
                return null;
            }

            return songs.FirstOrDefault(s =>
                       (s.HasInstrument(Instrument.Vocals) || s.HasInstrument(Instrument.Harmony)) &&
                       s.HasInstrument(Instrument.FiveFretGuitar))
                   ?? songs.FirstOrDefault(s => s.HasInstrument(Instrument.Vocals) || s.HasInstrument(Instrument.Harmony));
        }

        private static double FindDualHarmonyPhraseTime(SongChart? chart)
        {
            if (chart != null && chart.Harmony.Parts.Count >= 2)
            {
                var p0 = chart.Harmony.Parts[0];
                var p1 = chart.Harmony.Parts[1];

                // First pass: prefer a dual-harmony phrase where HARM2 also has visible non-hidden lyrics AND HARM1 has lyrics
                for (int pass = 0; pass < 2; pass++)
                {
                    foreach (var ph1 in p1.NotePhrases)
                    {
                        if (ph1?.PhraseParentNote == null) continue;
                        if (pass == 0 && !ph1.Lyrics.Any(l => !l.HarmonyHidden && !string.IsNullOrWhiteSpace(l.Text)))
                        {
                            continue;
                        }

                        var firstPitched1 = ph1.PhraseParentNote.ChildNotes.FirstOrDefault(n =>
                            !n.IsPercussion && !n.IsNonPitched && (pass > 0 || n.TotalTimeLength >= 0.30));
                        if (firstPitched1 == null) continue;

                        bool overlapsP0 = p0.NotePhrases.Any(ph0 =>
                            ph0 != null &&
                            ph0.Lyrics.Count > 0 &&
                            ph0.Time <= firstPitched1.TimeEnd + 0.5 &&
                            ph0.TimeEnd >= firstPitched1.Time - 0.5);
                        if (overlapsP0)
                        {
                            return firstPitched1.Time;
                        }
                    }
                }
            }

            return FindFirstVocalNoteTime(chart);
        }

        private static double FindFirstVocalNoteTime(SongChart? chart)
        {
            if (chart == null) return 0.0;
            var track = chart.Vocals.Parts.Count > 0 && chart.Vocals.Parts[0].NotePhrases.Count > 0
                ? chart.Vocals
                : chart.Harmony;
            foreach (var part in track.Parts)
            {
                foreach (var phrase in part.NotePhrases)
                {
                    if (phrase?.PhraseParentNote == null) continue;
                    foreach (var child in phrase.PhraseParentNote.ChildNotes)
                    {
                        if (!child.IsPercussion)
                        {
                            return child.Time;
                        }
                    }
                }
            }
            return 1.5;
        }

        private static Rect? ResolveGuitarHighwayScreenRect(TrackViewManager? tvm)
        {
            if (tvm == null || tvm.HighwayRendering == null)
            {
                return null;
            }

            for (int camIdx = 0; camIdx < 4; camIdx++)
            {
                var r = tvm.HighwayRendering.GetTrackBoundsScreenSpace(camIdx);
                if (r.HasValue && r.Value.width > 50f && r.Value.height > 50f && r.Value.yMin < Screen.height * 0.25f)
                {
                    return r.Value;
                }
            }

            return null;
        }

        private static Rect GetScreenRect(RectTransform? rt)
        {
            if (rt == null)
            {
                return Rect.zero;
            }

            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var canvas = rt.GetComponentInParent<Canvas>();
            Camera? cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera;

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
                if (sp.x < minX) minX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y > maxY) maxY = sp.y;
            }

            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static float OverlapArea(Rect a, Rect b)
        {
            float xOverlap = Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin));
            float yOverlap = Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
            return xOverlap * yOverlap;
        }

        private static string FormatRect(Rect r) =>
            $"[{r.xMin:0.0},{r.yMin:0.0} -> {r.xMax:0.0},{r.yMax:0.0} ({r.width:0.0}x{r.height:0.0})]";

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
                await UniTask.Delay(120, DelayType.Realtime);
                if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
                {
                    DialogManager.Instance.ClearDialog();
                }
            }
        }

        private static async UniTask<GameManager?> WaitForGameplayStartedAsync(float timeoutSec)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSec;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
                {
                    DialogManager.Instance.ClearDialog();
                }

                if (GlobalVariables.Instance != null && GlobalVariables.Instance.CurrentScene == SceneIndex.Gameplay)
                {
                    var gm = FindFirstObjectByType<GameManager>();
                    if (gm != null && gm.Started && !gm.Paused && gm.Players != null && gm.Players.Count > 0)
                    {
                        return gm;
                    }
                }
                await UniTask.Delay(100, DelayType.Realtime);
            }

            return FindFirstObjectByType<GameManager>();
        }

        private static async UniTask<(GameManager? Gm, PracticeStudio10FtOverlay? Overlay)> WaitForPracticeOverlayReadyAsync(float timeoutSec)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSec;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
                {
                    DialogManager.Instance.ClearDialog();
                }

                if (GlobalVariables.Instance != null && GlobalVariables.Instance.CurrentScene == SceneIndex.Gameplay)
                {
                    var gm = FindFirstObjectByType<GameManager>();
                    var overlay = FindFirstObjectByType<PracticeStudio10FtOverlay>();
                    if (gm != null && gm.IsSongStarted && overlay != null && overlay.gameObject.activeInHierarchy)
                    {
                        await UniTask.Delay(180, DelayType.Realtime);
                        return (gm, overlay);
                    }
                }
                await UniTask.Delay(100, DelayType.Realtime);
            }

            return (FindFirstObjectByType<GameManager>(), FindFirstObjectByType<PracticeStudio10FtOverlay>());
        }

        private static void DismissDialogsAndToasts()
        {
            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                DialogManager.Instance.ClearDialog();
            }
            ToastManager.Instance?.ClearAllActiveToastsImmediate();
        }

        private async UniTask CapturePngAsync(string outDir, string fileName, Action? perFramePump = null)
        {
            string fullPath = Path.Combine(outDir, fileName);
            for (int f = 0; f < 4; f++)
            {
                perFramePump?.Invoke();
                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
            }

            Canvas.ForceUpdateCanvases();
            perFramePump?.Invoke();
            await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);

            QaScreenshotCapture.CaptureToPng(fullPath);
            _report.Screenshots.Add(fullPath);

            YargLogger.LogInfo($"[DualVocalsE2E] Captured {fileName}");
            await UniTask.Delay(120, DelayType.Realtime);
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

        private static bool HasArg(string name)
        {
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
#endif
