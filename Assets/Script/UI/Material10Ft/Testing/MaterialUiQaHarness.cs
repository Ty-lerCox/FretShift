#nullable enable
#if UNITY_EDITOR || YARG_DEV_BUILD
using System;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YARG.Accounts;
using YARG.Core.Logging;
using YARG.Core.Song;
using YARG.Gameplay.HUD;
using YARG.Menu;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Persistent;
using YARG.Menu.Settings;
using YARG.Player;
using YARG.Song;
using YARG.Tour.UI;

namespace YARG.UI.Material10Ft.Testing
{
    /// <summary>
    /// Generalized dev-only offline visual QA harness for all 12 Material10Ft screens.
    /// Completely dormant unless <c>-ui-capture-dir &lt;path&gt;</c> is supplied on the command line.
    /// Boots into isolated persistent data, dismisses first-run popups, waits for boot toasts to fade,
    /// renders crisp 1440x810 PNG captures for side-by-side comparison against Stitch, and quits cleanly.
    /// </summary>
    public sealed class MaterialUiQaHarness : MonoBehaviour
    {
        private static bool _started;

        public static void TryStartFromCommandLine()
        {
            if (Settings10FtE2ERunner.TryStartFromCommandLine())
            {
                return;
            }

            if (_started)
            {
                return;
            }

            string? captureDir = GetArg("-ui-capture-dir");
            if (string.IsNullOrWhiteSpace(captureDir))
            {
                return;
            }

            _started = true;
            var host = new GameObject("MaterialUiQaHarness");
            DontDestroyOnLoad(host);
            var harness = host.AddComponent<MaterialUiQaHarness>();
            harness.RunAsync(captureDir!).Forget();
        }

        private async UniTaskVoid RunAsync(string captureDir)
        {
            try
            {
                Directory.CreateDirectory(captureDir);
                YargLogger.LogInfo($"[MaterialUiQaHarness] Waiting for menu boot -> {captureDir}");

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

                // Wait for startup "Devices found" toast to fade out so top-right header pills are unobstructed
                await UniTask.Delay(4500);

                if (HasArg("-ui-capture-seed") && AccountContainer.GetAllBands().Count < 3)
                {
                    var active = AccountContainer.GetActiveBand();
                    if (AccountContainer.GetAllBands().Count < 2)
                    {
                        AccountContainer.CreateBand("Vinyl Basement");
                    }
                    if (AccountContainer.GetAllBands().Count < 3)
                    {
                        AccountContainer.CreateBand("Amp & Ember");
                    }
                    if (active != null)
                    {
                        AccountContainer.SetActiveBand(active.Id);
                    }
                }

                // Seat up to 2 real non-bot profiles for realistic multi-seat Couch Lineup / Pre-Song Lobby QA captures
                if (HasArg("-ui-capture-seed") && PlayerContainer.Players.Count == 0)
                {
                    foreach (var prof in PlayerContainer.Profiles.Where(p => p != null && !p.IsBot).Take(2))
                    {
                        if (!PlayerContainer.IsProfileTaken(prof))
                        {
                            PlayerContainer.CreatePlayerFromProfile(prof, resolveDevices: false);
                        }
                    }
                }

                // Zone 1 (01b-03b): 10-Foot Guitar Material Band Tour Flow
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GameModes);
                await CaptureScreenAsync(Path.Combine(captureDir, "01b_game_modes.png"));

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
                await CaptureScreenAsync(Path.Combine(captureDir, "02b_band_select.png"));

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                await CaptureScreenAsync(Path.Combine(captureDir, "03b_tour_hub.png"));

                var hub = MenuManager.Instance.GetComponentInChildren<TourHubMenu>(true);
                if (hub != null)
                {
                    hub.CaptureSelectFilter("wager_circuit");
                    await CaptureScreenAsync(Path.Combine(captureDir, "03b_tour_hub_wagers.png"));

                    hub.CaptureSelectFilter("all");
                    hub.CaptureOpenSongPicker();
                    await CaptureScreenAsync(Path.Combine(captureDir, "03b_tour_hub_picker.png"));
                }

                // Zone 2 Phase 2 (04-06): Account Hub, Gear Shop, and Score Progression Summary
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.AccountHub);
                await CaptureScreenAsync(Path.Combine(captureDir, "04_account_hub.png"));

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop);
                await CaptureScreenAsync(Path.Combine(captureDir, "05_gear_shop.png"));

                // Capture live ScoreProgressionBanner rendered in 10-Foot overlay preview
                var scorePreviewGo = CreateScoreProgressionPreview();
                await CaptureScreenAsync(Path.Combine(captureDir, "06_score_progression.png"));
                if (scorePreviewGo != null) Destroy(scorePreviewGo);

                // Phase 3 (07-12): Core Menus + FretShift V2-D Brand Verification
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                await CaptureScreenAsync(Path.Combine(captureDir, "07_main_menu.png"));

                MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MusicLibrary);
                await CaptureScreenAsync(Path.Combine(captureDir, "08_music_library.png"));

                SongEntry? sampleSong = SongContainer.Songs.FirstOrDefault(s => s.TryLoadRealGuitarLink() != null)
                    ?? SongContainer.Songs.FirstOrDefault(s => string.Equals(s.Name.Original, "Say It Ain't So", StringComparison.OrdinalIgnoreCase))
                    ?? SongContainer.Songs.FirstOrDefault();
                if (sampleSong != null)
                {
                    GlobalVariables.State = PersistentState.Default;
                    GlobalVariables.State.CurrentSong = sampleSong;
                }
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await CaptureScreenAsync(Path.Combine(captureDir, "09_difficulty_lobby.png"));

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.ProfileList);
                await CaptureScreenAsync(Path.Combine(captureDir, "10_profiles_bindings.png"));

                if (SettingsMenu.Instance != null)
                {
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                    SettingsMenu.Instance.gameObject.SetActive(true);
                    await CaptureScreenAsync(Path.Combine(captureDir, "11_settings_calibration.png"));

                    SettingsMenu.Instance.SelectTabByName("Graphics");
                    await CaptureScreenAsync(Path.Combine(captureDir, "11b_settings_native_graphics.png"));

                    SettingsMenu.Instance.SelectTabByName("SongManager");
                    await CaptureScreenAsync(Path.Combine(captureDir, "11c_settings_native_songs.png"));

                    // Prove manual "Scan for New Songs" runs with LoadingContext, zero NREs, and populates songs
                    await SongContainer.RunRefreshWithLoadingUiAsync(quick: false);
                    YargLogger.LogInfo($"[MaterialUiQaHarness] Manual rescan completed cleanly: {SongContainer.Count} songs loaded");

                    SettingsMenu.Instance.gameObject.SetActive(false);
                }

                // Capture Screen 12 (Practice Loop & Tour-Aware Pause HUD)
                var pausePreviewGo = CreatePauseHudPreview(sampleSong);
                await CaptureScreenAsync(Path.Combine(captureDir, "12_pause_hud.png"));
                if (pausePreviewGo != null) Destroy(pausePreviewGo);

                await UniTask.Delay(400);
                YargLogger.LogInfo($"[MaterialUiQaHarness] Completed all UI captures in {captureDir}");
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "[MaterialUiQaHarness] Capture failed");
            }
            finally
            {
                Application.Quit(0);
            }
        }

        private static GameObject? CreateScoreProgressionPreview()
        {
            var band = AccountContainer.GetActiveBand();
            var acc = CouchSessionService.GetActiveAccount();
            if (band == null) return null;

            var snap = new YARG.Menu.ScoreScreen.SongProgressionSnapshot
            {
                SongTitle = "Say It Ain't So",
                SongArtist = "Weezer",
                ActiveGigName = "1. Warmup Set",
                GigSongIndex = 2,
                GigSongTotal = 3,
                GigAvgStars = 5.0f,
                BandResult = new BandRunProgressionResult
                {
                    BandId = band.Id,
                    BandName = band.BandName,
                    FansEarned = 185,
                    ArenaXpEarned = 240,
                    SessionProXpEarned = 195,
                    TotalFansAfter = band.TotalFans,
                    PreviousEra = band.CurrentEra,
                    NewEra = band.CurrentEra,
                    PreviousArenaRank = 2,
                    NewArenaRank = 3,
                    ArenaRankTitle = "Bar Circuit",
                    PreviousSessionProRank = 1,
                    NewSessionProRank = 1,
                    SessionProRankTitle = "Bedroom Strummer",
                },
                PlayerRewards = new System.Collections.Generic.List<AccountRunRewards>
                {
                    new()
                    {
                        AccountId = acc?.Id ?? Guid.Empty,
                        AccountName = acc?.DisplayName ?? "Player 1",
                        SongCurrencyEarned = 340,
                        AchievementCurrencyEarned = 500,
                        NewBalance = acc?.CurrencyBalance ?? 840,
                        NewlyUnlocked = new System.Collections.Generic.List<AchievementDefinition>
                        {
                            new() { Name = "First Full Combo", RewardBadgeTag = "FIRST FC" },
                        },
                    },
                },
                TourCompletionSummary = "Gig 2/3 On Pace (5.0* avg) · Next: In Bloom",
            };

            var root = new GameObject("ScoreProgressionQaPreview", typeof(RectTransform));
            root.layer = 5;
            MaterialLayout.ConfigureOverlayCanvas(root, sortingOrder: 120);

            var shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 76f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 36f,
                CyanGlowAlpha = 0.12f,
                GoldGlowAlpha = 0.04f,
            });
            shell.Mount(root.transform);

            var header = new TopHeaderBar(padX: 36);
            header.Mount(shell.TopBarSlot);
            header.Bind(new TopHeaderProps
            {
                Title = "SAY IT AIN'T SO",
                TitleFontSize = 36f,
                LeftChipText = "GIG SONG 2 / 3 · NEXT: IN BLOOM",
                RightStats = new[]
                {
                    new HeaderStatItem("BAND SCORE", "384,920", MaterialTokens.TextBright),
                },
            });

            var bodyPad = MaterialLayout.CreateChild(shell.BodySlot, "PreviewBody");
            MaterialLayout.SetLayout(bodyPad, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(bodyPad, spacing: 18f, padding: new RectOffset(36, 36, 12, 16), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var banner = new YARG.Menu.ScoreScreen.ScoreProgressionBanner();
            banner.Mount(bodyPad);
            banner.Bind(snap);

            var cardsNote = MaterialLayout.CreatePanel(bodyPad, "NativeCardsPlaceholder", MaterialTokens.BgWell, radius: 16);
            MaterialLayout.SetLayout(cardsNote, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(cardsNote, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateText(cardsNote, "NATIVE 4-PLAYER SCORE CARDS RENDER HERE (10-FOOT PROGRESSION STRIP ACTIVE ABOVE)", 18f, MaterialTokens.TextSecondary, TMPro.FontWeight.Bold, TMPro.TextAlignmentOptions.Center, uppercase: true);

            shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "Continue (In Bloom)"),
                    new FretHintItem(MaterialTokens.Crimson, "Abort Gig"),
                    new FretHintItem(MaterialTokens.Gold, "Restart Song"),
                    new FretHintItem(MaterialTokens.Blue, "Favorite"),
                    new FretHintItem(MaterialTokens.Amber, "Advanced Stats"),
                },
                RightCaption = "FRETSHIFT · A YARG FORK",
            });

            return root;
        }

        private static GameObject CreatePauseHudPreview(SongEntry? sampleSong)
        {
            if (sampleSong != null)
            {
                GlobalVariables.State.CurrentSong = sampleSong;
            }
            GlobalVariables.State.SongSpeed = 0.75f;
            GlobalVariables.State.IsPractice = true;

            var go = new GameObject("PauseHudQaPreview", typeof(RectTransform));
            go.layer = 5;
            go.SetActive(false);
            var overlay = go.AddComponent<PauseHud10FtOverlay>();
            overlay.QaTourAlertKicker = "ACTIVE WAGER · SONG 2 / 3 · $500 BUY-IN";
            overlay.QaTourAlertName = "High-Stakes Encore Showdown";
            go.SetActive(true);
            return go;
        }

        private static async UniTask CaptureScreenAsync(string outputPath)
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
            ScreenCapture.CaptureScreenshot(outputPath);
            YargLogger.LogInfo($"[MaterialUiQaHarness] Captured {Path.GetFileName(outputPath)}");
            await UniTask.Delay(150);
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
