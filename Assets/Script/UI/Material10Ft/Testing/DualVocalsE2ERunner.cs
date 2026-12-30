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
    /// Dedicated opt-in Live Unity E2E &amp; Stress Runner for Phase 1 Dual Vocals (Max 2 Simultaneous Vocalists).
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
            public int DuetAutoFitSemitones;
            public string DuetStatusSummary = string.Empty;
            public int Singer1PeakScore;
            public int Singer2PeakScore;
            public string Hud0ScreenRect = string.Empty;
            public string Hud1ScreenRect = string.Empty;
            public string Overshell0ScreenRect = string.Empty;
            public string Overshell1ScreenRect = string.Empty;
            public string GuitarHighwayScreenRect = string.Empty;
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
                Directory.CreateDirectory(outDir);
                YargLogger.LogInfo($"[DualVocalsE2E] Starting Dual Vocals E2E runner -> {outDir}");

                await WaitForMenuSceneReadyAsync();

                // Configure isolated test settings (NoFail ON so unplayed guitar lane never triggers FailPause)
                if (SettingsManager.Settings != null)
                {
                    SettingsManager.Settings.NoFail.Value = NoFailMode.On;
                    SettingsManager.Settings.ShowPlayerNameWhenStartingSong.Value = true;

                    string? songDir = GetArg("-dual-vocals-song-dir");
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
                    voxRig1.PartyVocalsChartPreference == PartyVocalsChartPreference.Solo &&
                    voxRig2.PartyVocalsChartPreference == PartyVocalsChartPreference.Solo,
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

                // 10x rapid unseat / reseat / swap churn loop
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

                // Bind two real detected non-Bluetooth audio inputs when available so Stage Dock & Lobby show live connected Mic Meters + Gate ticks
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
                await UniTask.Delay(250);
                MenuManager.Instance.Overshell?.OpenStageDock();
                await UniTask.Delay(350);
                DismissDialogsAndToasts();
                await CapturePngAsync(outDir, "e2e-01-setup-stagedock.png");
                MenuManager.Instance.Overshell?.CloseStrip();
                await UniTask.Delay(180);

                // =================================================================
                // STAGE 2: Pre-Song Duet Lobby, Pitch Ruler & 1-Click Auto-Fit
                // =================================================================
                var targetSong = PickDuetTestSong();
                RecordCheck("TargetSongAvailable", targetSong != null, targetSong != null ? $"{targetSong.Name.Original} - {targetSong.Artist.Original}" : "No song with Vocals found");
                if (targetSong == null)
                {
                    exitCode = 1;
                    return;
                }

                _report.SongTested = $"{targetSong.Name.Original} - {targetSong.Artist.Original}";
                GlobalVariables.State.SetPlaybackSong(targetSong);
                GlobalVariables.State.IsPractice = false;
                GlobalVariables.State.CurrentReplay = null;
                GlobalVariables.State.PlayingWithReplay = false;

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(400);

                var diffMenu = FindFirstObjectByType<DifficultySelectMenu>();
                RecordCheck("DifficultySelectMounted", diffMenu != null, diffMenu != null ? "Mounted" : "Missing DifficultySelectMenu");
                if (diffMenu == null)
                {
                    exitCode = 1;
                    return;
                }

                // Wait up to 4s for async chart pitch profile extraction to finish
                float waitStart = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - waitStart < 4.0f &&
                       diffMenu.QaDuetStatusText.IndexOf("Analyzing", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    await UniTask.Delay(100);
                }

                RecordCheck(
                    "DuetPitchRulerVisible",
                    diffMenu.QaIsDuetBarVisible,
                    $"Visible={diffMenu.QaIsDuetBarVisible}, Status='{diffMenu.QaDuetStatusText}'");

                // Exercise Fit Singer 1, Fit Singer 2, manual -/+ steps, then Fit Both
                diffMenu.QaTriggerDuetFit(0);
                await UniTask.Delay(80);
                int s1FitShift = diffMenu.QaCurrentTranspose;

                diffMenu.QaTriggerDuetFit(1);
                await UniTask.Delay(80);
                int s2FitShift = diffMenu.QaCurrentTranspose;

                diffMenu.QaStepTranspose(-1);
                diffMenu.QaStepTranspose(1);
                diffMenu.QaTriggerDuetFit(-1);
                await UniTask.Delay(220);

                _report.DuetAutoFitSemitones = diffMenu.QaCurrentTranspose;
                _report.DuetStatusSummary = diffMenu.QaDuetStatusText;
                RecordCheck(
                    "DuetAutoFitActionsExecuted",
                    _report.DuetAutoFitSemitones >= -6 && _report.DuetAutoFitSemitones <= 6,
                    $"FitAlex={s1FitShift} st, FitJordan={s2FitShift} st, FitBoth={_report.DuetAutoFitSemitones} st");

                DismissDialogsAndToasts();
                await CapturePngAsync(outDir, "e2e-02-duet-lobby.png");

                // =================================================================
                // STAGE 3: Live Gameplay Dual Vocals Unison, Overlap Math & Overshells
                // =================================================================
                diffMenu.QaLaunchGameplay();

                var gm = await WaitForGameplayStartedAsync(timeoutSec: 20f);
                RecordCheck("GameplayStarted", gm != null && gm.Started, gm != null ? $"TotalPlayers={gm.TotalPlayers}" : "Timed out waiting for GameManager");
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

                    // Advance right into the first pitched vocal phrase so both needles immediately sing, fill phrase meters, and score points
                    double firstVoxNoteTime = FindFirstVocalNoteTime(gm.Chart);
                    if (firstVoxNoteTime > gm.SongTime + 1.2 && firstVoxNoteTime < gm.SongLength - 6.0)
                    {
                        gm.SetSongTime(Math.Max(0.5, firstVoxNoteTime - 0.35), delayTime: 0.0);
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
                            if (vp0.Score > 0 && vp1.Score > 0)
                            {
                                // Sing 20 more frames into the next phrase so both needles + combo meters are active simultaneously
                                for (int extra = 0; extra < 20; extra++)
                                {
                                    vp0.QaInjectSyntheticSingFrame();
                                    vp1.QaInjectSyntheticSingFrame();
                                    await UniTask.NextFrame();
                                }
                                break;
                            }
                        }
                    }

                    _report.Singer1PeakScore = vp0.Score;
                    _report.Singer2PeakScore = vp1.Score;

                    float needleXDelta = Mathf.Abs(vp0.PrimaryNeedleLocalPosition.x - vp1.PrimaryNeedleLocalPosition.x);
                    bool distinctColors = Vector4.Distance(vp0.PrimaryNeedleColor, vp1.PrimaryNeedleColor) > 0.25f;
                    RecordCheck(
                        "BothNeedlesVisibleStaggeredAndColorCoded",
                        sawBothNeedles && needleXDelta > 0.10f && distinctColors && vp0.Score > 0 && vp1.Score > 0,
                        $"bothVisible={sawBothNeedles}, needleX0={vp0.PrimaryNeedleLocalPosition.x:0.000}, needleX1={vp1.PrimaryNeedleLocalPosition.x:0.000}, distinctColors={distinctColors}, score0={vp0.Score}, score1={vp1.Score}");

                    // Screen-space Rect overlap checks: HUD0 vs HUD1 vs 3D Guitar Highway
                    Canvas.ForceUpdateCanvases();
                    Rect hud0Rect = GetScreenRect((RectTransform) vp0.Hud.transform);
                    Rect hud1Rect = GetScreenRect((RectTransform) vp1.Hud.transform);
                    var tvm = FindFirstObjectByType<TrackViewManager>();
                    Rect? gtrRectOpt = ResolveGuitarHighwayScreenRect(tvm);
                    Rect gtrRect = gtrRectOpt ?? Rect.zero;

                    _report.Hud0ScreenRect = FormatRect(hud0Rect);
                    _report.Hud1ScreenRect = FormatRect(hud1Rect);
                    _report.GuitarHighwayScreenRect = FormatRect(gtrRect);

                    float hudOverlap = OverlapArea(hud0Rect, hud1Rect);
                    float hud0GtrOverlap = gtrRectOpt.HasValue ? OverlapArea(hud0Rect, gtrRect) : 0f;
                    float hud1GtrOverlap = gtrRectOpt.HasValue ? OverlapArea(hud1Rect, gtrRect) : 0f;
                    RecordCheck(
                        "VocalHudsZeroOverlapAndClearHighway",
                        hudOverlap <= 0.5f && hud0GtrOverlap <= 0.5f && hud1GtrOverlap <= 0.5f,
                        $"hud0={_report.Hud0ScreenRect}, hud1={_report.Hud1ScreenRect}, gtr={_report.GuitarHighwayScreenRect}, hudOverlap={hudOverlap:0.1}, gtrOverlap=({hud0GtrOverlap:0.1},{hud1GtrOverlap:0.1})");

                    DismissDialogsAndToasts();
                    // Pump 2 more sing frames right through screenshot capture so both needles stay bright!
                    vp0.QaInjectSyntheticSingFrame();
                    vp1.QaInjectSyntheticSingFrame();
                    await CapturePngAsync(outDir, "e2e-03-gameplay-unison.png", () =>
                    {
                        vp0.QaInjectSyntheticSingFrame();
                        vp1.QaInjectSyntheticSingFrame();
                    });

                    // Open BOTH Vocalist Overshells simultaneously (Top-Left + Top-Right)
                    vp0.OpenPlayerMenu();
                    vp1.OpenPlayerMenu();
                    for (int f = 0; f < 22; f++)
                    {
                        vp0.QaInjectSyntheticSingFrame();
                        vp1.QaInjectSyntheticSingFrame();
                        await UniTask.Delay(16, DelayType.Realtime);
                    }

                    Canvas.ForceUpdateCanvases();
                    Rect menu0Rect = vp0.Hud.PlayerMenu != null ? GetScreenRect(vp0.Hud.PlayerMenu.PanelRect) : Rect.zero;
                    Rect menu1Rect = vp1.Hud.PlayerMenu != null ? GetScreenRect(vp1.Hud.PlayerMenu.PanelRect) : Rect.zero;
                    _report.Overshell0ScreenRect = FormatRect(menu0Rect);
                    _report.Overshell1ScreenRect = FormatRect(menu1Rect);

                    float menuOverlap = OverlapArea(menu0Rect, menu1Rect);
                    float menu0GtrOverlap = gtrRectOpt.HasValue ? OverlapArea(menu0Rect, gtrRect) : 0f;
                    float menu1GtrOverlap = gtrRectOpt.HasValue ? OverlapArea(menu1Rect, gtrRect) : 0f;
                    RecordCheck(
                        "DualVocalOvershellsDockedOppositeZeroOverlap",
                        vp0.IsPlayerMenuOpen && vp1.IsPlayerMenuOpen &&
                        menu0Rect.xMax < menu1Rect.xMin &&
                        menuOverlap <= 0.5f && menu0GtrOverlap <= 0.5f && menu1GtrOverlap <= 0.5f,
                        $"menu0(TopLeft)={_report.Overshell0ScreenRect}, menu1(TopRight)={_report.Overshell1ScreenRect}, menuOverlap={menuOverlap:0.1}, gtrOverlap=({menu0GtrOverlap:0.1},{menu1GtrOverlap:0.1})");

                    await CapturePngAsync(outDir, "e2e-04-gameplay-dual-overshells.png", () =>
                    {
                        vp0.QaInjectSyntheticSingFrame();
                        vp1.QaInjectSyntheticSingFrame();
                    });

                    vp0.ClosePlayerMenu(immediate: true);
                    vp1.ClosePlayerMenu(immediate: true);

                    // Exercise Pause -> Resume -> Mid-Song Singer 1 DropOut -> Countdown Ownership Handoff
                    if (gm.CanPause)
                    {
                        gm.Pause(showMenu: true);
                        await UniTask.Delay(250, DelayType.Realtime);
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
                        "MidSongDropOutTransfersCountdownToSinger2",
                        !vp0.IsActive && vp1.IsActive && vp1.HandlesCountdown,
                        $"vp0.IsActive={vp0.IsActive}, vp1.IsActive={vp1.IsActive}, vp1.HandlesCountdown={vp1.HandlesCountdown}");
                }

                gm.ForceQuitSong();
                await WaitForMenuSceneReadyAsync();
                DismissDialogsAndToasts();

                // =================================================================
                // STAGE 4: 1-Singer Solo Vocal Regression Guard
                // =================================================================
                foreach (var p in PlayerContainer.Players.ToList())
                {
                    PlayerContainer.DisposePlayer(p);
                }
                InstrumentRigService.SeatRig(voxRig1); // Only 1 vocalist (Alex) seated!

                GlobalVariables.State.SetPlaybackSong(targetSong);
                MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(380);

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
                        soloGm != null && soloVox.Count == 1,
                        $"soloVocalCount={soloVox.Count}");

                    if (soloGm != null && soloVox.Count == 1)
                    {
                        double firstNote = FindFirstVocalNoteTime(soloGm.Chart);
                        if (firstNote > soloGm.SongTime + 2.0 && firstNote < soloGm.SongLength - 4.0)
                        {
                            soloGm.SetSongTime(Math.Max(0.5, firstNote - 0.6), delayTime: 0.0);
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

                await UniTask.Delay(150);
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit(exitCode);
#endif
            }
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

            // Camera index 0 or 1 belongs to the FiveFretGuitar TrackPlayer (the other is VocalTrack).
            // HighwayCameraRendering.HighwayCount() == 1 when 1 guitar + vocals are active.
            // Check camera indices and pick the one whose bounds sit in the lower highway viewport (yMax < Screen.height * 0.75f).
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
                await UniTask.Delay(120);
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
                await UniTask.Delay(100);
            }

            return FindFirstObjectByType<GameManager>();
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

            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                _report.Screenshots.Add(fullPath);
            }
            finally
            {
                Destroy(tex);
            }

            YargLogger.LogInfo($"[DualVocalsE2E] Captured {fileName}");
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
