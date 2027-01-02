#nullable enable
#if UNITY_EDITOR || YARG_DEV_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Chart;
using YARG.Core.Engine.Vocals;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Core.Song;
using YARG.Gameplay;
using YARG.Gameplay.HUD;
using YARG.Gameplay.Player;
using YARG.Gameplay.Visuals;
using YARG.Helpers;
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
    /// Opt-in baseline reproduction and post-fix verification runner for the 11-item
    /// Vocals HUD, Song Failed screen, Harmonies, Scroll Speed, and Bot Assist batch.
    /// Strictly dormant unless <c>-vocals-073-repro &lt;outDir&gt;</c> is supplied on the command line.
    /// </summary>
    public sealed class VocalsRb3dx073ReproRunner : MonoBehaviour
    {
        private sealed class ItemDiagnostic
        {
            public string Id = string.Empty;
            public string Summary = string.Empty;
            public Dictionary<string, string> Metrics = new();
        }

        private sealed class ReproReport
        {
            public string BuildCommit = string.Empty;
            public int ExceptionCount;
            public List<string> Exceptions = new();
            public List<string> Screenshots = new();
            public List<ItemDiagnostic> Items = new();
        }

        private static bool _started;
        private readonly ReproReport _report = new();

        public static bool TryStartFromCommandLine()
        {
            if (_started || !HasArg("-vocals-073-repro"))
            {
                return false;
            }

            string? outDir = GetArg("-vocals-073-repro");
            if (string.IsNullOrWhiteSpace(outDir) || outDir!.StartsWith("-", StringComparison.Ordinal))
            {
                outDir = Path.Combine(PathHelper.PersistentDataPath, "vocals-073-repro");
            }

            _started = true;
            var host = new GameObject("VocalsRb3dx073ReproRunner");
            DontDestroyOnLoad(host);
            var runner = host.AddComponent<VocalsRb3dx073ReproRunner>();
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

        private void AddItem(string id, string summary, Dictionary<string, string> metrics)
        {
            _report.Items.Add(new ItemDiagnostic
            {
                Id = id,
                Summary = summary,
                Metrics = metrics,
            });
            YargLogger.LogInfo($"[Vocals073Repro] {id} :: {summary}");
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
                _report.BuildCommit = Application.version;

                await WaitForMenuSceneReadyAsync();
                DismissDialogsAndToasts();

                string? synthDir = GetArg("-vocals-073-song-dir");
                string? queenDir = GetArg("-vocals-073-queen-dir");
                if (SettingsManager.Settings != null)
                {
                    SettingsManager.Settings.SongFolders.Clear();
                    if (!string.IsNullOrWhiteSpace(synthDir) && Directory.Exists(synthDir))
                    {
                        SettingsManager.Settings.SongFolders.Add(synthDir!);
                    }
                    if (!string.IsNullOrWhiteSpace(queenDir) && Directory.Exists(queenDir))
                    {
                        SettingsManager.Settings.SongFolders.Add(queenDir!);
                    }
                    SettingsManager.Settings.NoFail.Value = NoFailMode.On;
                    SettingsManager.Settings.VocalTrackPosition.Value = VocalTrackPositionMode.Top;
                    SettingsManager.Settings.StaticVocalsMode.Value = false;
                    SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value = false;
                    SettingsManager.SaveSettings();
                    await SongContainer.RunRefresh(quick: false, context: null);
                }

                DismissDialogsAndToasts();

                var allSongs = SongContainer.Songs.ToList();
                var synthSong = allSongs.FirstOrDefault(s =>
                    s.Name.Original.IndexOf("Stage Noir Harmony Test", StringComparison.OrdinalIgnoreCase) >= 0);
                var queenSong = allSongs.FirstOrDefault(s =>
                    s.Name.Original.IndexOf("Somebody to Love", StringComparison.OrdinalIgnoreCase) >= 0) ?? synthSong;
                if (synthSong == null)
                {
                    synthSong = queenSong;
                }

                if (synthSong == null || queenSong == null)
                {
                    YargLogger.LogError("[Vocals073Repro] Required songs not loaded!");
                    exitCode = 1;
                    return;
                }

                // Clean profiles & create deterministic accounts + vocal rigs
                ClearAllSeatsAndProfiles();
                var alex = AccountContainer.CreateAccount("Alex") ?? AccountContainer.GetAllAccounts().First();
                var jordan = AccountContainer.CreateAccount("Jordan") ?? alex;
                var voxRig1 = InstrumentRigService.CreateAndLinkRig("Studio Vocal Mic 1", GameMode.Vocals, alex.Id, seatImmediately: false);
                var voxRig2 = InstrumentRigService.CreateAndLinkRig("Stage Vocal Mic 2", GameMode.Vocals, jordan.Id, seatImmediately: false);
                AccountContainer.UpdateRigDeviceName(voxRig1.Id, "USB Studio Condenser (1)");
                AccountContainer.UpdateRigDeviceName(voxRig2.Id, "USB Studio Condenser (2)");

                InstrumentRigService.SeatRig(voxRig1);

                // =============================================================
                // ITEM 10 (Part A): Stage Dock Vocal Speed UI & song.ini song_scroll_speed
                // =============================================================
                MenuManager.Instance!.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                await UniTask.Delay(250, DelayType.Realtime);
                MenuManager.Instance.Overshell?.OpenStageDock();
                await UniTask.Delay(350, DelayType.Realtime);
                DismissDialogsAndToasts();

                var dockTexts = CollectActiveTmpTexts("StageDock");
                string dockSpeedMatch = string.Join(" | ", dockTexts.Where(t =>
                    t.IndexOf("Scroll", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.IndexOf("Speed", StringComparison.OrdinalIgnoreCase) >= 0));
                await CapturePngAsync(outDir, "10_vocal_scroll_speed_dock.png");
                MenuManager.Instance.Overshell?.CloseStrip();
                await UniTask.Delay(180, DelayType.Realtime);

                // =============================================================
                // ITEM 11: Bot Assist / Autoplay Any-Instrument Preview in Lobby
                // =============================================================
                GlobalVariables.State.SetPlaybackSong(queenSong);
                GlobalVariables.State.IsPractice = false;
                GlobalVariables.State.CurrentReplay = null;
                GlobalVariables.State.PlayingWithReplay = false;

                voxRig1.IsBot = true;
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(400, DelayType.Realtime);
                DismissDialogsAndToasts();

                var diffMenu = FindFirstObjectByType<DifficultySelectMenu>();
                var cycledParts = new List<string>();
                string startPart = LobbyInstrumentResolver.FormatSeatPartLabel(queenSong, voxRig1);
                cycledParts.Add($"{voxRig1.GameMode}:{voxRig1.CurrentInstrument} ({startPart})");
                for (int step = 0; step < 12; step++)
                {
                    if (!LobbyInstrumentResolver.CyclePartForProfile(queenSong, voxRig1, out string lbl))
                    {
                        break;
                    }
                    string entry = $"{voxRig1.GameMode}:{voxRig1.CurrentInstrument} ({lbl})";
                    if (cycledParts.Contains(entry))
                    {
                        break;
                    }
                    cycledParts.Add(entry);
                }

                // Switch Bot Assist seat onto a non-vocal instrument (e.g., Lead Guitar) and rebuild DifficultySelectMenu
                // so the screenshot visually demonstrates Bot Assist previewing another instrument without guitar hardware.
                LobbyInstrumentResolver.CyclePartForProfile(queenSong, voxRig1, out string previewedPartLabel);
                if (diffMenu != null)
                {
                    var markDirtyMethod = typeof(DifficultySelectMenu).GetMethod("MarkDirty", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    markDirtyMethod?.Invoke(diffMenu, null);
                    await UniTask.Delay(250, DelayType.Realtime);
                    Canvas.ForceUpdateCanvases();
                }

                var lobbyTexts = CollectActiveTmpTexts("DifficultySelect");
                bool emptySeatWarningShown = lobbyTexts.Any(t =>
                    t.IndexOf("Seat at least one", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.IndexOf("OPEN SEAT 1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.IndexOf("No instruments seated", StringComparison.OrdinalIgnoreCase) >= 0);

                await CapturePngAsync(outDir, "11_bot_assist_lobby.png");
                AddItem("Item11_BotAssistAnyInstrument", $"Bot Assist lobby visibility & part cycling across Queen RB3 ({cycledParts.Count} distinct parts reachable, previewing {voxRig1.GameMode}:{voxRig1.CurrentInstrument} '{previewedPartLabel}')", new Dictionary<string, string>
                {
                    ["IsBot"] = voxRig1.IsBot.ToString(),
                    ["EmptySeatWarningOrHiddenRig"] = emptySeatWarningShown.ToString(),
                    ["PreviewedNonHardwarePart"] = $"{voxRig1.GameMode}:{voxRig1.CurrentInstrument} ({previewedPartLabel})",
                    ["ReachablePartsCount"] = cycledParts.Count.ToString(),
                    ["ReachableParts"] = string.Join(", ", cycledParts),
                });

                // Restore voxRig1 back to human Vocals Harmony for gameplay tests
                voxRig1.IsBot = false;
                voxRig1.GameMode = GameMode.Vocals;
                VocalProfileMigration.SelectVocals(voxRig1);
                voxRig1.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                if (PlayerContainer.GetPlayerFromProfile(voxRig1) == null)
                {
                    InstrumentRigService.SeatRig(voxRig1);
                }

                // =============================================================
                // PASS A: SynthReproSong (Solo 1-Singer Harmonies)
                // Items 1, 3, 4 (Singleplayer OD), 5 (H2==Lead Pitch), 7a ($ Lyrics), 8 (Comet Trail & Talkie), 10 (TrackSpeed)
                // =============================================================
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                await UniTask.Delay(150, DelayType.Realtime);

                GlobalVariables.State.SetPlaybackSong(synthSong);
                GlobalVariables.State.IsPractice = false;
                SettingsManager.Settings!.NoFail.Value = NoFailMode.On;
                SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value = false;

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(350, DelayType.Realtime);
                diffMenu = FindFirstObjectByType<DifficultySelectMenu>();
                diffMenu?.QaLaunchGameplay();

                var gm = await WaitForGameplayStartedAsync(22f);
                if (gm == null)
                {
                    exitCode = 1;
                    return;
                }

                var vox0 = gm.Players.OfType<VocalsPlayer>().First();
                float synthTrackSpeed = gm.VocalTrack.TrackSpeed;
                AddItem("Item10_VocalScrollSpeed", $"StageDock='{dockSpeedMatch}', song.ini song_scroll_speed=1850 scaling={synthSong.VocalScrollSpeedScalingFactor?.ToString("0.0000") ?? "null"}, TrackSpeed={synthTrackSpeed:0.0000}", new Dictionary<string, string>
                {
                    ["StageDockSpeedLabels"] = dockSpeedMatch,
                    ["IniSongScrollSpeedScalingFactor"] = synthSong.VocalScrollSpeedScalingFactor?.ToString("0.0000") ?? "null",
                    ["ExpectedScalingFor1850"] = (2300f / 1850f).ToString("0.0000"),
                    ["ActualVocalTrackSpeed"] = synthTrackSpeed.ToString("0.0000"),
                    ["ExpectedTrackSpeedFor1850"] = ((2300f / 1850f) * 5f).ToString("0.0000"),
                });

                // --- Item 8A: Comet Trail while singing OFF-NOTE (t = 2.1s, before Phrase 1 starts at 3.0s) ---
                gm.SetSongTime(2.05, delayTime: 0.0);
                vox0.SetReplayTime(gm.SongTime);
                for (int f = 0; f < 10; f++)
                {
                    vox0.QaInjectSyntheticSingFrame(midiOverride: 57f);
                    await UniTask.NextFrame();
                }
                bool offNoteNeedleVisible = vox0.IsAnyNeedleVisible;
                bool offNoteTrailActive = vox0.IsAnyCometTrailActive;
                await CapturePngAsync(outDir, "08a_comet_trail_offnote.png", () => vox0.QaInjectSyntheticSingFrame(57f));

                // --- Items 1, 5, 7a: Phrase 1 at t = 3.22s (H1==H2 unison MIDI 64 + $-lyrics "$Warm", "$me", "up", "in", "$glow") ---
                gm.SetSongTime(3.15, delayTime: 0.0);
                vox0.SetReplayTime(gm.SongTime);
                for (int f = 0; f < 8; f++)
                {
                    vox0.QaInjectSyntheticSingFrame(midiOverride: 64f);
                    await UniTask.NextFrame();
                }

                // Measure H1 vs H2 actual rendered LineRenderer Z on identical MIDI 64 unison note!
                var vt = gm.VocalTrack;
                float h1NoteZ = GetSpawnedHarmonyNoteRenderedZ(vt, 0, 64f);
                float h2NoteZ = GetSpawnedHarmonyNoteRenderedZ(vt, 1, 64f);
                float pitchDeltaZ = h2NoteZ - h1NoteZ;

                // Measure spawned lyric texts & Z bounds on Bottom (lane 0) vs Top (lane 2)
                var lane0Texts = GetActiveScrollingLyricTextsInLane(vt, 0, out float lane0MinZ, out float lane0MaxZ);
                var lane2Texts = GetActiveScrollingLyricTextsInLane(vt, 2, out float lane2MinZ, out float lane2MaxZ);

                await CapturePngAsync(outDir, "01_05_07_lyrics_unison_dollar_2lane.png", () => vox0.QaInjectSyntheticSingFrame(64f));

                AddItem("Item1_VocalLyricsRailPosition", $"BottomLANE_Z={VocalLyricContainer.BOTTOM_LANE_Z:0.000}, Top2LANE_Z={VocalLyricContainer.TOP_TWO_LANE_Z:0.000}, BottomGlyphLocalZ=[{lane0MinZ:0.000}..{lane0MaxZ:0.000}] (cyan divider peak Z=-0.786)", new Dictionary<string, string>
                {
                    ["BOTTOM_LANE_Z"] = VocalLyricContainer.BOTTOM_LANE_Z.ToString("0.000"),
                    ["MIDDLE_LANE_Z"] = VocalLyricContainer.MIDDLE_LANE_Z.ToString("0.000"),
                    ["TOP_TWO_LANE_Z"] = VocalLyricContainer.TOP_TWO_LANE_Z.ToString("0.000"),
                    ["BottomGlyphLocalMinZ"] = lane0MinZ.ToString("0.000"),
                    ["BottomGlyphLocalMaxZ"] = lane0MaxZ.ToString("0.000"),
                    ["TopGlyphLocalMinZ"] = lane2MinZ.ToString("0.000"),
                    ["TopGlyphLocalMaxZ"] = lane2MaxZ.ToString("0.000"),
                    ["CyanDividerBarZRange"] = "-0.823..-0.748 (peak -0.786)",
                });

                AddItem("Item5_Harmony2UnisonPitch", $"Unison MIDI 64 rendered Z: H1={h1NoteZ:0.0000}, H2={h2NoteZ:0.0000}, deltaZ={pitchDeltaZ:0.0000}", new Dictionary<string, string>
                {
                    ["H1_MIDI64_Z"] = h1NoteZ.ToString("0.0000"),
                    ["H2_MIDI64_Z"] = h2NoteZ.ToString("0.0000"),
                    ["H2_Minus_H1_DeltaZ"] = pitchDeltaZ.ToString("0.0000"),
                });

                AddItem("Item7a_DollarLyricsAndH3Dedup_2Lane", $"BottomLane=[{string.Join(" ", lane0Texts)}], TopCombinedLane=[{string.Join(" ", lane2Texts)}]", new Dictionary<string, string>
                {
                    ["BottomLaneLyrics"] = string.Join(" ", lane0Texts),
                    ["TopCombinedLaneLyrics"] = string.Join(" ", lane2Texts),
                });

                // --- Item 8B & 8C: Long Sustain (t = 7.6s..9.5s) + Talkie Hit Effect (t = 9.95s) ---
                gm.SetSongTime(7.65, delayTime: 0.0);
                vox0.SetReplayTime(gm.SongTime);
                int maxTrailPtsBeforeGap = 0;
                for (int f = 0; f < 32; f++)
                {
                    vox0.QaInjectSyntheticSingFrame(midiOverride: 62f);
                    await UniTask.NextFrame();
                    maxTrailPtsBeforeGap = Mathf.Max(maxTrailPtsBeforeGap, GetPrimaryTrailPointCount(vox0));
                }
                // Simulate brief 75ms consonant dip mid-sustain without injecting pitch
                await UniTask.Delay(80, DelayType.Realtime);
                await UniTask.NextFrame();
                int trailPtsDuringBriefDip = GetPrimaryTrailPointCount(vox0);
                vox0.QaInjectSyntheticSingFrame(midiOverride: 62f);
                await UniTask.NextFrame();
                int trailPtsAfterResume = GetPrimaryTrailPointCount(vox0);
                await CapturePngAsync(outDir, "08b_comet_trail_sustain.png", () => vox0.QaInjectSyntheticSingFrame(62f));

                // Seek to Talkie "Hey!#" at t = 9.92s
                gm.SetSongTime(9.90, delayTime: 0.0);
                vox0.SetReplayTime(gm.SongTime);
                for (int f = 0; f < 10; f++)
                {
                    vox0.QaInjectSyntheticSingFrame(midiOverride: 60f);
                    await UniTask.NextFrame();
                }
                float talkieNeedleZ = vox0.PrimaryNeedleLocalPosition.z;
                await CapturePngAsync(outDir, "08c_talkie_hit_effect.png", () => vox0.QaInjectSyntheticSingFrame(60f));

                AddItem("Item8_CometTrailAndTalkie", $"OffNoteTrail={offNoteTrailActive} (needleVis={offNoteNeedleVisible}), SustainPts(before={maxTrailPtsBeforeGap}, dip={trailPtsDuringBriefDip}, resume={trailPtsAfterResume}), TalkieNeedleZ={talkieNeedleZ:0.000}", new Dictionary<string, string>
                {
                    ["OffNoteTrailActive"] = offNoteTrailActive.ToString(),
                    ["SustainPointsBeforeDip"] = maxTrailPtsBeforeGap.ToString(),
                    ["SustainPointsDuring80msDip"] = trailPtsDuringBriefDip.ToString(),
                    ["SustainPointsImmediatelyAfterDip"] = trailPtsAfterResume.ToString(),
                    ["TalkieHitNeedleZ"] = talkieNeedleZ.ToString("0.000"),
                });

                // --- Item 3: Phrase Callouts (99% vs 100% + Double/Triple) ---
                string rating99 = VocalsPlayerHUD.GetVocalPerformanceText(0.99);
                string rating100 = VocalsPlayerHUD.GetVocalPerformanceText(1.00);
                vox0.Hud.ShowPhraseHit(0.99, combo: 3, showResult: true);
                Canvas.ForceUpdateCanvases();
                string shown99Callout = vox0.Hud.CurrentCalloutText;
                string shown99Pct = vox0.Hud.CurrentHitPercentText;

                vox0.Hud.ShowPhraseHit(1.00, combo: 4, showResult: true);
                Canvas.ForceUpdateCanvases();
                string shown100Callout = vox0.Hud.CurrentCalloutText;
                await CapturePngAsync(outDir, "03_phrase_callout_100_perfect.png", () => vox0.QaInjectSyntheticSingFrame(60f));

                vox0.Hud.ShowHarmonyPhraseCalloutKey("DoubleAwesome");
                Canvas.ForceUpdateCanvases();
                string shownDoubleAwesome = vox0.Hud.CurrentCalloutText;

                vox0.Hud.ShowHarmonyPhraseCalloutKey("TripleAwesome");
                Canvas.ForceUpdateCanvases();
                string shownTripleAwesome = vox0.Hud.CurrentCalloutText;

                vox0.Hud.ShowHarmonyPhraseCalloutKey("DoublePerfect");
                Canvas.ForceUpdateCanvases();
                string shownDouble = vox0.Hud.CurrentCalloutText;
                await CapturePngAsync(outDir, "03b_phrase_callout_double_perfect.png", () => vox0.QaInjectSyntheticSingFrame(60f));

                vox0.Hud.ShowHarmonyPhraseCalloutKey("TriplePerfect");
                Canvas.ForceUpdateCanvases();
                string shownTriple = vox0.Hud.CurrentCalloutText;

                AddItem("Item3_PhraseRatingCallouts", $"99%='{rating99}' (HUD='{shown99Callout}', pct='{shown99Pct}'), 100%='{rating100}' (HUD='{shown100Callout}'), DoubleAwesome='{shownDoubleAwesome}', TripleAwesome='{shownTripleAwesome}', DoublePerfect='{shownDouble}', TriplePerfect='{shownTriple}'", new Dictionary<string, string>
                {
                    ["TextAt99Percent"] = rating99,
                    ["HudCalloutAt99Percent"] = shown99Callout,
                    ["HudPctAt99Percent"] = shown99Pct,
                    ["TextAt100Percent"] = rating100,
                    ["HudCalloutAt100Percent"] = shown100Callout,
                    ["HarmonyDoubleAwesomeCallout"] = shownDoubleAwesome,
                    ["HarmonyTripleAwesomeCallout"] = shownTripleAwesome,
                    ["PartyDoubleCallout"] = shownDouble,
                    ["PartyTripleCallout"] = shownTriple,
                });

                // --- Item 4 (Part A): Singleplayer Overdrive Drain Bar Color ---
                ForceActivateVocalOverdrive(vox0);
                await UniTask.NextFrame();
                Canvas.ForceUpdateCanvases();
                string spOdColorHex = GetHudOdFillColorHex(vox0.Hud);
                await CapturePngAsync(outDir, "04a_od_drain_singleplayer.png", () => vox0.QaInjectSyntheticSingFrame(60f));

                gm.ForceQuitSong();
                await WaitForMenuSceneReadyAsync();
                DismissDialogsAndToasts();

                // =============================================================
                // ITEM 7c: 3-Lane Harmony ("View All Tracks" / UseThreeLaneLyricsInHarmony = true)
                // =============================================================
                SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value = true;
                GlobalVariables.State.SetPlaybackSong(synthSong);
                GlobalVariables.State.IsPractice = false;
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(300, DelayType.Realtime);
                FindFirstObjectByType<DifficultySelectMenu>()?.QaLaunchGameplay();

                gm = await WaitForGameplayStartedAsync(22f);
                if (gm != null)
                {
                    var vt3 = gm.VocalTrack;
                    var v3p = gm.Players.OfType<VocalsPlayer>().First();
                    gm.SetSongTime(3.20, delayTime: 0.0);
                    v3p.SetReplayTime(gm.SongTime);
                    for (int f = 0; f < 6; f++)
                    {
                        v3p.QaInjectSyntheticSingFrame(64f);
                        await UniTask.NextFrame();
                    }

                    int h1Lane = VocalLyricContainer.GetLaneIndex(3, 0);
                    int h2Lane = VocalLyricContainer.GetLaneIndex(3, 1);
                    int h3Lane = VocalLyricContainer.GetLaneIndex(3, 2);
                    var midLaneTexts = GetActiveScrollingLyricTextsInLane(vt3, 1, out _, out _);
                    var topLaneTexts = GetActiveScrollingLyricTextsInLane(vt3, 2, out _, out _);
                    GetTrackShaderLaneColors(vt3, out string lane1Hex, out string lane2TopHex, out string lane3MidHex);

                    await CapturePngAsync(outDir, "07c_three_lane_h2_h3_order.png", () => v3p.QaInjectSyntheticSingFrame(64f));

                    AddItem("Item7c_ThreeLaneH2H3BarOrder", $"3-Lane mapping: H1->lane{h1Lane}, H2->lane{h2Lane}, H3->lane{h3Lane} | Shader Top(_LaneColor2)={lane2TopHex}, Mid(_LaneColor3)={lane3MidHex}", new Dictionary<string, string>
                    {
                        ["H1_LaneIndex"] = h1Lane.ToString(),
                        ["H2_LaneIndex"] = h2Lane.ToString(),
                        ["H3_LaneIndex"] = h3Lane.ToString(),
                        ["ShaderTopRailColorHex"] = lane2TopHex,
                        ["ShaderMiddleRailColorHex"] = lane3MidHex,
                        ["ShaderBottomRailColorHex"] = lane1Hex,
                        ["TopRailLyrics"] = string.Join(" ", topLaneTexts),
                        ["MiddleRailLyrics"] = string.Join(" ", midLaneTexts),
                    });

                    gm.ForceQuitSong();
                    await WaitForMenuSceneReadyAsync();
                    DismissDialogsAndToasts();
                }
                SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value = false;

                // =============================================================
                // PASS B: Queen - Somebody to Love (2-Vocalist Multiplayer Harmonies)
                // Items 7b (Queen Duplicate H3 Lyrics), 4b (Multiplayer White OD), 9 (Any-Mic Harmony), 2 (Song Failed + Continue Song)
                // =============================================================
                InstrumentRigService.SeatRig(voxRig2);
                voxRig2.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                SettingsManager.Settings.NoFail.Value = NoFailMode.Off;

                GlobalVariables.State.SetPlaybackSong(queenSong);
                GlobalVariables.State.IsPractice = false;
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(320, DelayType.Realtime);
                FindFirstObjectByType<DifficultySelectMenu>()?.QaLaunchGameplay();

                gm = await WaitForGameplayStartedAsync(22f);
                if (gm != null)
                {
                    var voxList = gm.Players.OfType<VocalsPlayer>().OrderBy(v => v.VocalIndex).ToList();
                    gm.SetSongTime(8.85, delayTime: 0.0);
                    foreach (var vp in voxList) vp.SetReplayTime(gm.SongTime);
                    for (int f = 0; f < 10; f++)
                    {
                        if (voxList.Count >= 1) voxList[0].QaInjectSyntheticSingFrame();
                        if (voxList.Count >= 2) voxList[1].QaInjectSyntheticSingFrame();
                        await UniTask.NextFrame();
                    }

                    var queenTopLyrics = GetActiveScrollingLyricTextsInLane(gm.VocalTrack, 2, out _, out _);
                    var queenBotLyrics = GetActiveScrollingLyricTextsInLane(gm.VocalTrack, 0, out _, out _);
                    await CapturePngAsync(outDir, "07b_queen_duplicate_h3_lyrics.png", () =>
                    {
                        foreach (var vp in voxList) vp.QaInjectSyntheticSingFrame();
                    });

                    AddItem("Item7b_QueenDuplicateH3Lyrics", $"Queen 0:09 TopCombined=[{string.Join(" ", queenTopLyrics)}], Bottom=[{string.Join(" ", queenBotLyrics)}]", new Dictionary<string, string>
                    {
                        ["QueenTopRailLyrics"] = string.Join(" ", queenTopLyrics),
                        ["QueenBottomRailLyrics"] = string.Join(" ", queenBotLyrics),
                    });

                    // --- Item 4 (Part B): Multiplayer Overdrive Drain Bar Color ---
                    ForceActivateVocalOverdrive(voxList[0]);
                    await UniTask.NextFrame();
                    Canvas.ForceUpdateCanvases();
                    string mpOdColorHex = GetHudOdFillColorHex(voxList[0].Hud);
                    await CapturePngAsync(outDir, "04b_od_drain_multiplayer.png", () =>
                    {
                        foreach (var vp in voxList) vp.QaInjectSyntheticSingFrame();
                    });

                    AddItem("Item4_OverdriveDrainBarColor", $"SingleplayerOD={spOdColorHex}, MultiplayerOD={mpOdColorHex}", new Dictionary<string, string>
                    {
                        ["SingleplayerOdActiveColorHex"] = spOdColorHex,
                        ["MultiplayerOdActiveColorHex"] = mpOdColorHex,
                    });

                    // --- Item 9: RB3 Any-Mic Harmony Part Matching ---
                    // At Queen 9.10s ("An-"), H1 is MIDI 63 (Teal) and H2 & H3 are in unison at MIDI 58 (Orange + Gold).
                    // First verify 2-mic unison resolution on MIDI 58 (S1 -> H2 Orange, S2 -> H3 Gold):
                    gm.SetSongTime(9.10, delayTime: 0.0);
                    foreach (var vp in voxList) vp.SetReplayTime(gm.SongTime);
                    for (int f = 0; f < 10; f++)
                    {
                        if (voxList.Count >= 1) voxList[0].QaInjectSyntheticSingFrame(58f);
                        if (voxList.Count >= 2) voxList[1].QaInjectSyntheticSingFrame(58f);
                        await UniTask.NextFrame();
                    }
                    string s1UnisonColor = voxList.Count >= 1 ? ColorUtility.ToHtmlStringRGB(voxList[0].PrimaryNeedleColor) : "none";
                    string s2UnisonColor = voxList.Count >= 2 ? ColorUtility.ToHtmlStringRGB(voxList[1].PrimaryNeedleColor) : "none";

                    // Next demonstrate RB3 cross-part singing (S1 sings H2 MIDI 58 -> Orange, S2 sings H1 MIDI 63 -> Teal):
                    for (int f = 0; f < 10; f++)
                    {
                        if (voxList.Count >= 1) voxList[0].QaInjectSyntheticSingFrame(58f);
                        if (voxList.Count >= 2) voxList[1].QaInjectSyntheticSingFrame(63f);
                        await UniTask.NextFrame();
                    }
                    string s1SwappedColor = voxList.Count >= 1 ? ColorUtility.ToHtmlStringRGB(voxList[0].PrimaryNeedleColor) : "none";
                    string s2SwappedColor = voxList.Count >= 2 ? ColorUtility.ToHtmlStringRGB(voxList[1].PrimaryNeedleColor) : "none";
                    bool hasAnyMicSetting = SettingsManager.Settings.GetType().GetProperty("AnyMicPlaysAnyHarmonyPart") != null
                        || SettingsManager.Settings.GetType().GetProperty("SharedHarmonyParts") != null;
                    await CapturePngAsync(outDir, "09_any_mic_harmony.png", () =>
                    {
                        if (voxList.Count >= 1) voxList[0].QaInjectSyntheticSingFrame(58f);
                        if (voxList.Count >= 2) voxList[1].QaInjectSyntheticSingFrame(63f);
                    });

                    AddItem("Item9_AnyMicHarmonyOption", $"Unison MIDI58: S1=#{s1UnisonColor}, S2=#{s2UnisonColor} | Swapped(S1->H2, S2->H1): S1=#{s1SwappedColor}, S2=#{s2SwappedColor}, SettingExposed={hasAnyMicSetting}", new Dictionary<string, string>
                    {
                        ["Singer1NeedleColorOnUnison"] = "#" + s1UnisonColor,
                        ["Singer2NeedleColorOnUnison"] = "#" + s2UnisonColor,
                        ["DistinctColorsAssignedOnUnison"] = (!string.Equals(s1UnisonColor, s2UnisonColor, StringComparison.OrdinalIgnoreCase)).ToString(),
                        ["Singer1NeedleColorSwappedToH2"] = "#" + s1SwappedColor,
                        ["Singer2NeedleColorSwappedToH1"] = "#" + s2SwappedColor,
                        ["SettingExposed"] = hasAnyMicSetting.ToString(),
                    });

                    // --- Item 2: Song Failed Screen & Post-Fail "Continue Song" Free-Play Mode ---
                    // Seek to ~23% of Queen (~69.0s in VERSE 1) and drain happiness to 0 naturally!
                    gm.SetSongTime(69.0, delayTime: 0.0);
                    foreach (var vp in voxList) vp.SetReplayTime(gm.SongTime);
                    await UniTask.NextFrame();
                    TriggerEngineSongFail(gm);

                    // Wait for 2.0s SONG_END_DELAY + SongFailed10FtOverlay / FailPause push
                    float failWaitDeadline = Time.realtimeSinceStartup + 5.0f;
                    while (Time.realtimeSinceStartup < failWaitDeadline)
                    {
                        if (GameObject.Find("SongFailed10FtOverlay") != null)
                        {
                            break;
                        }
                        var fp = FindFirstObjectByType<FailPause>();
                        if (fp != null && fp.gameObject.activeInHierarchy)
                        {
                            break;
                        }
                        await UniTask.Delay(100, DelayType.Realtime);
                    }
                    await UniTask.Delay(300, DelayType.Realtime);
                    DismissDialogsAndToasts();
                    Canvas.ForceUpdateCanvases();

                    bool v3FailOverlayActive = GameObject.Find("SongFailed10FtOverlay") != null;
                    await CapturePngAsync(outDir, "02a_song_failed_screen.png");

                    // Resume via Option 1: ContinueSongAfterFail
                    int scoreBeforeContinue = gm.BandScore;
                    var continueMethod = typeof(GameManager).GetMethod("ContinueSongAfterFail", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (continueMethod != null)
                    {
                        continueMethod.Invoke(gm, null);
                    }
                    else
                    {
                        var failPause = FindFirstObjectByType<FailPause>();
                        failPause?.EnableNoFail(resume: true);
                    }

                    // Wait for Resume() countdown/rewind to complete, then sing on-pitch across active notes!
                    float resumeWaitDeadline = Time.realtimeSinceStartup + 6.0f;
                    while (Time.realtimeSinceStartup < resumeWaitDeadline && (gm.Paused || gm.Rewinding))
                    {
                        await UniTask.Delay(100, DelayType.Realtime);
                    }
                    gm.SetSongTime(71.5, delayTime: 0.0);
                    foreach (var vp in voxList) vp.SetReplayTime(gm.SongTime);
                    for (int f = 0; f < 90; f++)
                    {
                        foreach (var vp in voxList) vp.QaInjectSyntheticSingFrame();
                        await UniTask.NextFrame();
                    }
                    DismissDialogsAndToasts();
                    Canvas.ForceUpdateCanvases();

                    int scoreAfterContinueSinging = gm.BandScore;
                    NoFailMode globalNoFailNow = SettingsManager.Settings.NoFail.Value;
                    GetScoreBoxAndTimerVisibility(out bool scoreBoxVisible, out bool songTimerVisible, out string timerText);
                    float crowdMeterFill = GetFailMeterFillAmount();

                    await CapturePngAsync(outDir, "02b_post_fail_continue_gameplay.png", () =>
                    {
                        foreach (var vp in voxList) vp.QaInjectSyntheticSingFrame();
                    });

                    AddItem("Item2_SongFailedAndContinueSong", $"V3FailOverlay={v3FailOverlayActive}, GlobalNoFailAfter={globalNoFailNow}, ScoreDelta={scoreAfterContinueSinging - scoreBeforeContinue}, ScoreBoxVis={scoreBoxVisible}, TimerVis={songTimerVisible}('{timerText}'), CrowdFill={crowdMeterFill:0.000}", new Dictionary<string, string>
                    {
                        ["V3SongFailedOverlayActive"] = v3FailOverlayActive.ToString(),
                        ["GlobalNoFailSettingAfterContinue"] = globalNoFailNow.ToString(),
                        ["ScoreBeforeContinue"] = scoreBeforeContinue.ToString(),
                        ["ScoreAfterContinueSinging"] = scoreAfterContinueSinging.ToString(),
                        ["ScoreGainedInContinueMode"] = (scoreAfterContinueSinging - scoreBeforeContinue).ToString(),
                        ["ScoreBoxVisible"] = scoreBoxVisible.ToString(),
                        ["SongTimerVisible"] = songTimerVisible.ToString(),
                        ["SongTimerText"] = timerText,
                        ["CrowdMeterFillAmount"] = crowdMeterFill.ToString("0.000"),
                    });

                    gm.ForceQuitSong();
                    await WaitForMenuSceneReadyAsync();
                    DismissDialogsAndToasts();
                }

                // =============================================================
                // PASS C: ITEM 6 - Practice Studio View Track & Guide Pitch (Lead == Harm 1)
                // =============================================================
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                await UniTask.Delay(150, DelayType.Realtime);

                SettingsManager.Settings.NoFail.Value = NoFailMode.On;
                GlobalVariables.State.SetPlaybackSong(queenSong);
                GlobalVariables.State.IsPractice = true;
                GlobalVariables.State.SavedInputTime = null;

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(300, DelayType.Realtime);
                FindFirstObjectByType<DifficultySelectMenu>()?.QaLaunchGameplay();

                gm = await WaitForGameplayStartedAsync(22f, allowPracticePreStart: true);
                if (gm != null && gm.PracticeManager != null)
                {
                    await UniTask.Delay(350, DelayType.Realtime);
                    // Select first section & start practice so PracticeHud is visible
                    var pm = gm.PracticeManager;
                    var pauseMgr = FindFirstObjectByType<PauseMenuManager>();
                    pauseMgr?.PopAllMenus();
                    if (pm.AllChartSections != null && pm.AllChartSections.Count > 0)
                    {
                        pm.SetSectionRangeByIndices(0, Math.Min(1, pm.AllChartSections.Count - 1));
                    }
                    await UniTask.Delay(400, DelayType.Realtime);
                    pm.SelectGuidePitchOption(1);
                    pm.SelectViewTrackIsolationIndex(1);
                    await UniTask.Delay(250, DelayType.Realtime);
                    Canvas.ForceUpdateCanvases();

                    string guideOptions = pm.GuidePitch != null
                        ? string.Join(" -> ", pm.GuidePitch.Options.Select(o => o.Label))
                        : "none";
                    string viewTrackOptions = string.Join(" -> ", pm.ViewTrackOptions.Select(o => o.Label));

                    await CapturePngAsync(outDir, "06_practice_studio_lead_harm1.png");

                    AddItem("Item6_PracticeLeadEqualsHarm1", $"GuidePitch=[{guideOptions}] | ViewTrack=[{viewTrackOptions}]", new Dictionary<string, string>
                    {
                        ["GuidePitchOptions"] = guideOptions,
                        ["ViewTrackOptions"] = viewTrackOptions,
                    });

                    gm.ForceQuitSong();
                    await WaitForMenuSceneReadyAsync();
                }

                string jsonPath = Path.Combine(outDir, "repro_diagnostics.json");
                File.WriteAllText(jsonPath, JsonConvert.SerializeObject(_report, Formatting.Indented));
                YargLogger.LogInfo($"[Vocals073Repro] Wrote diagnostics -> {jsonPath}");
            }
            catch (Exception ex)
            {
                _report.ExceptionCount++;
                _report.Exceptions.Add(ex.ToString());
                YargLogger.LogException(ex, "[Vocals073Repro] Fatal error");
                exitCode = 1;
            }
            finally
            {
                Application.logMessageReceived -= OnLogMessage;
                try
                {
                    File.WriteAllText(
                        Path.Combine(outDir, "repro_diagnostics.json"),
                        JsonConvert.SerializeObject(_report, Formatting.Indented));
                }
                catch
                {
                    // Ignore secondary write failure on shutdown
                }
                Application.Quit(exitCode);
            }
        }

        private static void ClearAllSeatsAndProfiles()
        {
            foreach (var p in PlayerContainer.Players.ToList())
            {
                PlayerContainer.DisposePlayer(p);
            }
            foreach (var prof in PlayerContainer.Profiles.ToList())
            {
                if (prof != null)
                {
                    PlayerContainer.RemoveProfile(prof);
                }
            }
        }

        private static List<string> CollectActiveTmpTexts(string filterHint)
        {
            var results = new List<string>();
            foreach (var tmp in FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None))
            {
                if (tmp == null || !tmp.gameObject.activeInHierarchy) continue;
                string txt = (tmp.text ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(txt))
                {
                    results.Add(txt.Replace("\n", " "));
                }
            }
            return results;
        }

        private static List<string> GetActiveScrollingLyricTextsInLane(VocalTrack vt, int laneIdx, out float minLocalZ, out float maxLocalZ)
        {
            minLocalZ = float.PositiveInfinity;
            maxLocalZ = float.NegativeInfinity;
            var texts = new List<(float x, string t)>();

            var containerField = typeof(VocalTrack).GetField("_lyricContainer", BindingFlags.Instance | BindingFlags.NonPublic);
            var container = containerField?.GetValue(vt) as VocalLyricContainer;
            var poolsField = typeof(VocalLyricContainer).GetField("_scrollingPools", BindingFlags.Instance | BindingFlags.NonPublic);
            var pools = poolsField?.GetValue(container) as Pool[];
            if (pools == null || laneIdx < 0 || laneIdx >= pools.Length || pools[laneIdx] == null)
            {
                minLocalZ = 0f;
                maxLocalZ = 0f;
                return new List<string>();
            }

            foreach (var pooled in pools[laneIdx].AllSpawned)
            {
                if (pooled is VocalScrollingLyricSyllableElement el && el.gameObject.activeInHierarchy)
                {
                    var tmp = el.GetComponentInChildren<TextMeshPro>(true);
                    if (tmp == null) continue;
                    tmp.ForceMeshUpdate();
                    string t = (tmp.text ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(t)) continue;
                    texts.Add((el.transform.localPosition.x, t));

                    Bounds b = tmp.renderer != null ? tmp.renderer.bounds : default;
                    if (b.size.sqrMagnitude > 0.00001f)
                    {
                        Vector3 lMin = vt.transform.InverseTransformPoint(b.min);
                        Vector3 lMax = vt.transform.InverseTransformPoint(b.max);
                        minLocalZ = Mathf.Min(minLocalZ, Mathf.Min(lMin.z, lMax.z));
                        maxLocalZ = Mathf.Max(maxLocalZ, Mathf.Max(lMin.z, lMax.z));
                    }
                }
            }

            if (float.IsInfinity(minLocalZ)) minLocalZ = 0f;
            if (float.IsInfinity(maxLocalZ)) maxLocalZ = 0f;
            return texts.OrderBy(x => x.x).Select(x => x.t).ToList();
        }

        private static int GetPrimaryTrailPointCount(VocalsPlayer vp)
        {
            var needlesField = typeof(VocalsPlayer).GetField("_needles", BindingFlags.Instance | BindingFlags.NonPublic);
            if (needlesField?.GetValue(vp) is System.Collections.IList list && list.Count > 0)
            {
                var item = list[0];
                var viewField = item?.GetType().GetField("View", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (viewField?.GetValue(item) is VocalNeedleView view)
                {
                    return view.HasActiveCometTrail ? view.ActiveTrailPointCount : 0;
                }
            }
            return 0;
        }

        private static void ForceActivateVocalOverdrive(VocalsPlayer vp)
        {
            // Grant full SP and activate directly on the vocal engine for deterministic OD drain visual capture
            var stats = vp.Engine.EngineStats;
            stats.StarPowerTickAmount = vp.Engine.TicksPerHalfSpBar * 2;
            var activateMethod = typeof(YARG.Core.Engine.BaseEngine).GetMethod("ActivateStarPower", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            activateMethod?.Invoke(vp.Engine, null);
            vp.Hud.UpdateInfo(0.8f, 4, 0.85f, true);
        }

        private static string GetHudOdFillColorHex(VocalsPlayerHUD hud)
        {
            var field = typeof(VocalsPlayerHUD).GetField("_odFillImg", BindingFlags.Instance | BindingFlags.NonPublic);
            if (field?.GetValue(hud) is Graphic g)
            {
                return "#" + ColorUtility.ToHtmlStringRGB(g.color);
            }
            return "unknown";
        }

        private static void GetTrackShaderLaneColors(VocalTrack vt, out string lane1Hex, out string lane2TopHex, out string lane3MidHex)
        {
            lane1Hex = "unknown";
            lane2TopHex = "unknown";
            lane3MidHex = "unknown";
            var trField = typeof(VocalTrack).GetField("_trackRenderer", BindingFlags.Instance | BindingFlags.NonPublic);
            if (trField?.GetValue(vt) is Renderer r)
            {
                var mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                lane1Hex = "#" + ColorUtility.ToHtmlStringRGB(mpb.GetColor("_LaneColor1"));
                lane2TopHex = "#" + ColorUtility.ToHtmlStringRGB(mpb.GetColor("_LaneColor2"));
                lane3MidHex = "#" + ColorUtility.ToHtmlStringRGB(mpb.GetColor("_LaneColor3"));
            }
        }

        private static void TriggerEngineSongFail(GameManager gm)
        {
            var emField = typeof(GameManager).GetField("_engineManager", BindingFlags.Instance | BindingFlags.NonPublic);
            var em = emField?.GetValue(gm);
            if (em == null) return;

            var enginesField = em.GetType().GetField("_allEngines", BindingFlags.Instance | BindingFlags.NonPublic);
            if (enginesField?.GetValue(em) is System.Collections.IEnumerable engines)
            {
                foreach (var container in engines)
                {
                    var addHap = container.GetType().GetMethod("AddHappiness", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    addHap?.Invoke(container, new object[] { -5f });
                }
            }
        }

        private static void GetScoreBoxAndTimerVisibility(out bool scoreBoxVisible, out bool timerVisible, out string timerText)
        {
            scoreBoxVisible = false;
            timerVisible = false;
            timerText = string.Empty;

            var sb = FindFirstObjectByType<ScoreBox>();
            if (sb == null || !sb.gameObject.activeInHierarchy)
            {
                return;
            }

            var bgField = typeof(ScoreBox).GetField("_backgroundImage", BindingFlags.Instance | BindingFlags.NonPublic);
            if (bgField?.GetValue(sb) is Component bg && bg != null)
            {
                scoreBoxVisible = bg.gameObject.activeInHierarchy;
            }

            var timerField = typeof(ScoreBox).GetField("_songTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            if (timerField?.GetValue(sb) is TMP_Text timer && timer != null)
            {
                timerVisible = timer.gameObject.activeInHierarchy;
                timerText = timer.text ?? string.Empty;
            }
        }

        private static float GetFailMeterFillAmount()
        {
            var fm = FindFirstObjectByType<FailMeter>();
            if (fm == null || !fm.gameObject.activeInHierarchy) return -1f;
            var fillField = typeof(FailMeter).GetField("_fillImage", BindingFlags.Instance | BindingFlags.NonPublic);
            if (fillField?.GetValue(fm) is Image img && img != null)
            {
                return img.fillAmount;
            }
            return -1f;
        }

        private async UniTask CapturePngAsync(string outDir, string fileName, Action? perFramePump = null)
        {
            for (int i = 0; i < 3; i++)
            {
                perFramePump?.Invoke();
                await UniTask.NextFrame();
            }
            Canvas.ForceUpdateCanvases();
            string fullPath = Path.Combine(outDir, fileName);
            QaScreenshotCapture.CaptureToPng(fullPath, 1920, 1080);
            _report.Screenshots.Add(fileName);
        }

        private static async UniTask WaitForMenuSceneReadyAsync()
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (MenuManager.Instance != null && !LoadingScreen.IsActive && AccountContainer.IsInitialized)
                {
                    break;
                }
                await UniTask.Delay(100, DelayType.Realtime);
            }
            await UniTask.Delay(250, DelayType.Realtime);
        }

        private static async UniTask<GameManager?> WaitForGameplayStartedAsync(float timeoutSec, bool allowPracticePreStart = false)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSec;
            while (Time.realtimeSinceStartup < deadline)
            {
                var gm = FindFirstObjectByType<GameManager>();
                if (gm != null && !LoadingScreen.IsActive &&
                    (gm.Started || (allowPracticePreStart && gm.IsPractice && gm.PracticeManager != null && gm.Chart != null)))
                {
                    await UniTask.Delay(250, DelayType.Realtime);
                    return gm;
                }
                await UniTask.Delay(100, DelayType.Realtime);
            }
            return null;
        }

        private static float GetSpawnedHarmonyNoteRenderedZ(VocalTrack vt, int harmIdx, float targetMidi)
        {
            var poolsField = typeof(VocalTrack).GetField("_notePools", BindingFlags.Instance | BindingFlags.NonPublic);
            if (poolsField?.GetValue(vt) is Pool[] pools && harmIdx >= 0 && harmIdx < pools.Length && pools[harmIdx] != null)
            {
                foreach (var item in pools[harmIdx].AllSpawned)
                {
                    if (item is VocalNoteElement el && el.gameObject.activeInHierarchy && el.NoteRef != null &&
                        Mathf.Abs(el.NoteRef.Pitch - targetMidi) <= 0.25f)
                    {
                        var lr = el.GetComponentInChildren<LineRenderer>(true);
                        if (lr != null && lr.positionCount > 0)
                        {
                            Vector3 pt = lr.GetPosition(0);
                            return lr.useWorldSpace ? vt.transform.InverseTransformPoint(pt).z : el.transform.TransformPoint(pt).z;
                        }
                    }
                }
            }
            return vt.GetPosForPitch(targetMidi);
        }

        private static void DismissDialogsAndToasts()
        {
            try
            {
                DialogManager.Instance?.ClearDialog();
                ToastManager.Instance?.ClearAllActiveToastsImmediate();
            }
            catch
            {
                // Ignore
            }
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
            return Environment.GetCommandLineArgs()
                .Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
#endif
