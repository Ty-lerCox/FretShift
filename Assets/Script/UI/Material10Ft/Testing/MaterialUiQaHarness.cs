#nullable enable
#if UNITY_EDITOR || YARG_DEV_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Game;
using YARG.Core.IO;
using YARG.Core.Logging;
using YARG.Core.Song;
using YARG.Gameplay.HUD;
using YARG.Helpers;
using YARG.Menu;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Overshell;
using YARG.Menu.Persistent;
using YARG.Menu.ProfileList;
using YARG.Menu.Settings;
using YARG.Online.UI;
using YARG.Player;
using YARG.Song;
using YARG.Tour.UI;
using YARG.UI.Material10Ft.Settings;
using YARG.Venue;
using YARG.Venue.Characters;
using YARG.Venue.VenueCamera;

namespace YARG.UI.Material10Ft.Testing
{
    /// <summary>
    /// Dev-only offline visual QA harness for all 25+ FretShift AAA UI v3 (Material Design 3 Expressive) screens.
    /// Completely dormant unless <c>-ui-capture-dir &lt;path&gt;</c> is supplied on the command line.
    /// Boots into isolated persistent data, dismisses first-run popups, waits for boot toasts to fade,
    /// renders crisp native 1920x1080 (or 4K) PNG captures across Wave 1 + Wave 2 screens, and quits cleanly.
    /// </summary>
    public sealed class MaterialUiQaHarness : MonoBehaviour
    {
        private static bool _started;

        public static void TryStartFromCommandLine()
        {
            if (VocalsRb3dx073ReproRunner.TryStartFromCommandLine())
            {
                return;
            }

            if (DualVocalsE2ERunner.TryStartFromCommandLine())
            {
                return;
            }

            if (ProGuitarTrackHudE2ERunner.TryStartFromCommandLine())
            {
                return;
            }

            if (Wave3FunctionalQaRunner.TryStartFromCommandLine())
            {
                return;
            }

            if (Settings10FtE2ERunner.TryStartFromCommandLine())
            {
                return;
            }

            if (_started)
            {
                return;
            }

            string? brandingCaptureDir = GetArg("-ui-capture-branding-dir");
            if (!string.IsNullOrWhiteSpace(brandingCaptureDir))
            {
                _started = true;
                var bHost = new GameObject("MaterialUiBrandingCapture");
                DontDestroyOnLoad(bHost);
                var bHarness = bHost.AddComponent<MaterialUiQaHarness>();
                bHarness.RunBrandingCaptureAsync(brandingCaptureDir!).Forget();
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

        private async UniTaskVoid RunBrandingCaptureAsync(string captureDir)
        {
            int exitCode = 0;
            try
            {
                Application.runInBackground = true;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 120;
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);

                Directory.CreateDirectory(captureDir);
                YargLogger.LogInfo($"[MaterialUiQaHarness] Branding capture -> {captureDir}");

                await UniTask.WaitUntil(() =>
                    MenuManager.Instance != null &&
                    !LoadingScreen.IsActive &&
                    AccountContainer.IsInitialized);

                for (int i = 0; i < 6; i++)
                {
                    await UniTask.Delay(120);
                    if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
                    {
                        DialogManager.Instance.ClearDialog();
                    }
                }

                ToastManager.Instance?.ClearAllActiveToastsImmediate();

                // 1. Live V3 Main Menu Hub (verifying unified Studio Gold Highway-F brand mark & footer)
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                await UniTask.Delay(250);
                await CaptureScreenAsync(Path.Combine(captureDir, "03_main_menu_v3_branding.png"));

                // 2. Startup Splash / Loading Screen
                if (LoadingScreen.Instance != null)
                {
                    LoadingScreen.Instance.gameObject.SetActive(true);
                    LoadingScreen.Instance.LoadingPhrase.text = "Updating Song Sources and Genres...";
                    LoadingScreen.Instance.SubPhrase.text = "Song Sources, Genres";
                    await UniTask.Delay(320);
                    await CaptureScreenAsync(Path.Combine(captureDir, "01_loading_startup_splash.png"));

                    // 3. Song-Scanning Loading Screen
                    LoadingScreen.Instance.LoadingPhrase.text = "Scanning songs...";
                    LoadingScreen.Instance.SubPhrase.text = "Indexing library folders and Real Guitar arrangements";
                    await UniTask.Delay(420);
                    await CaptureScreenAsync(Path.Combine(captureDir, "02_loading_song_scan.png"));

                    LoadingScreen.Instance.gameObject.SetActive(false);
                }

                YargLogger.LogInfo("[MaterialUiQaHarness] Branding capture complete.");
            }
            catch (Exception ex)
            {
                exitCode = 1;
                YargLogger.LogException(ex, "[MaterialUiQaHarness] Branding capture failed.");
            }
            finally
            {
                await UniTask.Delay(150);
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit(exitCode);
#endif
            }
        }

        private async UniTaskVoid RunAsync(string captureDir)
        {
            int exitCode = 0;
            try
            {
                Application.runInBackground = true;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 120;
                Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);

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

                // Wait for startup device toast to fade out so top-right header pills are unobstructed
                await UniTask.Delay(4800);

                if (HasArg("-ui-capture-seed"))
                {
                    if (AccountContainer.GetAllAccounts().Count == 0)
                    {
                        AccountContainer.CreateAccount("Lead Guitarist");
                    }

                    if (AccountContainer.GetAllBands().Count < 3)
                    {
                        var active = AccountContainer.GetActiveBand();
                        if (AccountContainer.GetAllBands().Count < 1)
                        {
                            active = AccountContainer.CreateBand("Midnight Static");
                        }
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

                    // Ensure at least 2 real non-bot profiles exist & are seated for populated 4-seat Main Menu, Pre-Song Lobby, Profiles & Couch Pause captures
                    if (!PlayerContainer.Profiles.Any(p => p != null && !p.IsBot))
                    {
                        var gtrProf = new YargProfile
                        {
                            Name = "Lead Guitarist",
                            GameMode = GameMode.ProGuitar,
                            CurrentInstrument = Instrument.ProGuitar_22Fret,
                            CurrentDifficulty = Difficulty.Expert,
                            NoteSpeed = 6.0f,
                        };
                        var voxProf = new YargProfile
                        {
                            Name = "Studio Vocalist",
                            GameMode = GameMode.Vocals,
                            CurrentInstrument = Instrument.Vocals,
                            CurrentDifficulty = Difficulty.Expert,
                            NoteSpeed = 5.0f,
                        };
                        PlayerContainer.AddProfile(gtrProf);
                        PlayerContainer.AddProfile(voxProf);
                    }

                    if (PlayerContainer.Players.Count == 0)
                    {
                        foreach (var prof in PlayerContainer.Profiles.Where(p => p != null && !p.IsBot).Take(2))
                        {
                            if (!PlayerContainer.IsProfileTaken(prof))
                            {
                                PlayerContainer.CreatePlayerFromProfile(prof, resolveDevices: false);
                            }
                        }
                    }
                }

                SongEntry? sampleSong = SongContainer.Songs.FirstOrDefault(s => s.TryLoadRealGuitarLink() != null)
                    ?? SongContainer.Songs.FirstOrDefault(s => string.Equals(s.Name.Original, "Say It Ain't So", StringComparison.OrdinalIgnoreCase))
                    ?? SongContainer.Songs.FirstOrDefault();

                // 1. V3-01 Main Menu Hub
                ToastManager.Instance?.ClearAllActiveToastsImmediate();
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_01_main_menu.png"));

                // 1b. V3-14A & V3-14B Overshell Stage Dock (over dimmed Main Menu)
                if (MenuManager.Instance.Overshell != null)
                {
                    var dock = MenuManager.Instance.Overshell.StageDockOverlay;
                    dock.QaSetDockMode(StageDock10FtOverlay.DockMode.Join);
                    MenuManager.Instance.Overshell.OpenStageDock();
                    await UniTask.Delay(180);
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_14a_overshell_join.png"));

                    dock.QaSetDockMode(StageDock10FtOverlay.DockMode.SeatDrawers);
                    await UniTask.Delay(180);
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_14b_overshell_seat_drawer.png"));

                    MenuManager.Instance.Overshell.CloseStageDock();
                }

                // 1c. V3-15 Floating Stage Notifications & Pill Toast Showcase
                if (ToastManager.Instance != null)
                {
                    var toastShowcaseGo = ToastManager.Instance.QaBuildAll5VariantsShowcase();
                    await UniTask.Delay(280); // let 180ms slide+fade settle completely
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_15_floating_notifications.png"));
                    if (toastShowcaseGo != null) Destroy(toastShowcaseGo);
                    ToastManager.Instance.ClearAllActiveToastsImmediate();
                }

                // 2. V3-01B Game Modes Hub
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GameModes);
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_01b_game_modes.png"));

                // 3. V3-02 Band Select
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_02_band_select.png"));

                // 4. V3-03C Band Tour Catalog & Search Browser (ensure active band starts un-committed for 03C capture)
                var activeBand = AccountContainer.GetActiveBand();
                if (activeBand != null && !string.IsNullOrWhiteSpace(activeBand.ActiveTourId))
                {
                    AccountContainer.AbandonBandActiveTour(activeBand.Id);
                }

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_03c_tour_catalog.png"));

                var hub = MenuManager.Instance.GetComponentInChildren<TourHubMenu>(true);
                if (hub != null)
                {
                    hub.CaptureSetSearchQuery("grunge");
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_03c_tour_search.png"));

                    // 5. V3-03D Active Tour Commitment Hub + Inline Song Swapper
                    hub.CaptureCommitFocusedTour();
                    await UniTask.Delay(260);
                    ToastManager.Instance?.ClearAllActiveToastsImmediate();
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_03d_active_tour_hub.png"));

                    hub.CaptureOpenSongPicker();
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_03d_song_picker.png"));
                }

                // 6. V3-04 Quickplay Song Library
                MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MusicLibrary);
                await UniTask.Delay(250); // allow visible album art async loads to settle
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_04_quickplay_library.png"));

                // 7. V3-04A Account & Showcase Badges Hub
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.AccountHub);
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_04a_account_badges.png"));

                // 8. V3-05B Contextual Gear Shop & 3D Studio Showcase + M6 AI Forge Tab
                GearShopMenu.RequestOpenFromActiveTour();
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop);
                await UniTask.Delay(450); // allow 3D .yarginst studio turntable render to initialize
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_05b_gear_shop_studio.png"));

                var shop = MenuManager.Instance.GetComponentInChildren<GearShopMenu>(true);
                if (shop != null)
                {
                    shop.CaptureSelectFilter("AiForge");
                    await UniTask.Delay(200);
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_05b_ai_forge.png"));
                }

                // 9. V3-06 Celebratory 4-Player Score Summary & Progression Deck
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                var scorePreviewGo = CreateScoreProgressionPreview();
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_06_score_summary.png"));
                if (scorePreviewGo != null) Destroy(scorePreviewGo);

                // 10. V3-08A & V3-08B Online Band Room (Step 1 Waiting + Step 2 Band Ready)
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
                var onlineMenu = MenuManager.Instance.GetComponentInChildren<OnlineLobbyMenu>(true);
                if (onlineMenu != null)
                {
                    onlineMenu.CaptureSetSimulatedPreviewMode(1);
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_08a_online_waiting.png"));

                    onlineMenu.CaptureSetSimulatedPreviewMode(2);
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_08b_online_ready.png"));

                    onlineMenu.CaptureSetSimulatedPreviewMode(0);
                }

                // 11. V3-09 Pre-Song Lobby (Instrument, Difficulty & Key Shift)
                if (sampleSong != null)
                {
                    GlobalVariables.State = PersistentState.Default;
                    GlobalVariables.State.CurrentSong = sampleSong;
                }
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                await UniTask.Delay(250);
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_09_pre_song_lobby.png"));

                // 12. V3-10 Profiles Overview, V3-10B Profile Editor & V3-10C Input Bindings Remapper (zero legacy!)
                ToastManager.Instance?.ClearAllActiveToastsImmediate();
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.ProfileList);
                await UniTask.Delay(160);
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_10_profiles_bindings.png"));

                var profOverlay = MenuManager.Instance.GetComponentInChildren<ProfilesBindings10FtOverlay>(true);
                if (profOverlay != null)
                {
                    profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Editor);
                    await UniTask.Delay(180);
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_10b_profile_editor.png"));

                    profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Bindings, simulateListeningBlue: true);
                    await UniTask.Delay(180);
                    await CaptureScreenAsync(Path.Combine(captureDir, "v3_10c_bindings_remapper.png"));

                    profOverlay.QaOpenSubView(ProfilesBindings10FtOverlay.ProfileSubView.Overview);
                }

                // 13. V3-11A..11G Unified 10-Foot Settings Suite + Global Search
                if (SettingsMenu.Instance != null)
                {
                    ToastManager.Instance?.ClearAllActiveToastsImmediate();
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                    SettingsMenu.Instance.gameObject.SetActive(true);
                    await UniTask.NextFrame();

                    var screen = SettingsMenu.Instance.UnifiedScreen;
                    if (screen != null)
                    {
                        screen.SelectCategory(Settings10FtCatalog.CAT_GENERAL, 0, true);
                        await CaptureScreenAsync(Path.Combine(captureDir, "v3_11a_settings_general.png"));

                        screen.SelectCategory(Settings10FtCatalog.CAT_SONGS, 0, true);
                        await CaptureScreenAsync(Path.Combine(captureDir, "v3_11b_settings_songs.png"));

                        screen.SelectCategory(Settings10FtCatalog.CAT_SOUND, 2, true);
                        await CaptureScreenAsync(Path.Combine(captureDir, "v3_11c_settings_audio_rg.png"));

                        screen.SelectCategory(Settings10FtCatalog.CAT_GRAPHICS, 0, true);
                        await UniTask.Delay(250); // allow live TrackPreview to warm up
                        await CaptureScreenAsync(Path.Combine(captureDir, "v3_11d_settings_video.png"));

                        screen.SelectCategory(Settings10FtCatalog.CAT_PRESETS, 2, true);
                        await CaptureScreenAsync(Path.Combine(captureDir, "v3_11e_settings_presets.png"));

                        screen.SelectCategory(Settings10FtCatalog.CAT_LIGHTING, 0, true);
                        await CaptureScreenAsync(Path.Combine(captureDir, "v3_11f_settings_lighting.png"));

                        screen.SelectCategory(Settings10FtCatalog.CAT_ADVANCED, 0, true);
                        await CaptureScreenAsync(Path.Combine(captureDir, "v3_11g_settings_files.png"));

                        screen.SelectCategory(Settings10FtCatalog.CAT_DEVICES, 0, true);
                        await CaptureScreenAsync(Path.Combine(captureDir, "v3_11h_settings_devices.png"));

                        screen.SetSearchQuery("guitar");
                        await CaptureScreenAsync(Path.Combine(captureDir, "v3_11i_settings_search.png"));
                        screen.ClearSearch();
                    }

                    SettingsMenu.Instance.gameObject.SetActive(false);
                }

                // 14. V3-12 Practice Studio & Real Guitar Drill
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.MainMenu);
                var practiceGo = CreatePracticeStudioPreview(sampleSong);
                await UniTask.Delay(200);
                await CaptureScreenAsync(Path.Combine(captureDir, "v3_12_practice_studio.png"));
                if (practiceGo != null) Destroy(practiceGo);

                // 15. V3-13A..13D Unified Adaptive Pause Suite (Solo, Couch Co-Op, Online Host, Online Guest)
                var pauseVariants = new (int Variant, string FileName)[]
                {
                    (1, "v3_13a_pause_solo.png"),
                    (2, "v3_13b_pause_couch.png"),
                    (3, "v3_13c_pause_online_host.png"),
                    (4, "v3_13d_pause_online_guest.png"),
                };
                foreach (var pv in pauseVariants)
                {
                    var pauseGo = CreatePauseHudPreview(sampleSong, pv.Variant);
                    await UniTask.Delay(180);
                    await CaptureScreenAsync(Path.Combine(captureDir, pv.FileName));
                    if (pauseGo != null) Destroy(pauseGo);
                }

                // 16. Bundled 3D .yarground Venue Runtime Load & Live Render Verification (6/6 bundles)
                await VerifyAndCaptureBundled3DVenuesAsync(captureDir);

                await UniTask.Delay(300);
                YargLogger.LogInfo($"[MaterialUiQaHarness] Completed all V3 UI + 3D Venue captures in {captureDir}");
            }
            catch (Exception ex)
            {
                exitCode = 1;
                YargLogger.LogException(ex, "[MaterialUiQaHarness] Capture failed");
            }
            finally
            {
                Application.Quit(exitCode);
            }
        }

        private static GameObject? CreateScoreProgressionPreview()
        {
            var band = AccountContainer.GetActiveBand();
            var acc = CouchSessionService.GetActiveAccount();
            if (band == null) return null;

            string dot = MaterialTokens.MidDot();
            var snap = new YARG.Menu.ScoreScreen.SongProgressionSnapshot
            {
                SongTitle = "Say It Ain't So",
                SongArtist = "Weezer",
                ActiveGigName = "2. Seattle Club Showcase",
                GigSongIndex = 2,
                GigSongTotal = 3,
                GigAvgStars = 5.4f,
                BandResult = new BandRunProgressionResult
                {
                    BandId = band.Id,
                    BandName = band.BandName,
                    FansEarned = 285,
                    ArenaXpEarned = 340,
                    SessionProXpEarned = 260,
                    TotalFansAfter = band.TotalFans + 285,
                    PreviousEra = band.CurrentEra,
                    NewEra = band.CurrentEra,
                    PreviousArenaRank = 2,
                    NewArenaRank = 3,
                    ArenaRankTitle = "Club Headliner",
                    PreviousSessionProRank = 2,
                    NewSessionProRank = 2,
                    SessionProRankTitle = "Studio Regular",
                },
                PlayerRewards = new List<AccountRunRewards>
                {
                    new()
                    {
                        AccountId = acc?.Id ?? Guid.Empty,
                        AccountName = acc?.DisplayName ?? "Lead Guitarist",
                        SongCurrencyEarned = 420,
                        AchievementCurrencyEarned = 500,
                        NewBalance = (acc?.CurrencyBalance ?? 2400) + 920,
                        NewlyUnlocked = new List<AchievementDefinition>
                        {
                            new() { Name = "First Full Combo", RewardBadgeTag = "FIRST FC" },
                        },
                    },
                },
                TourCompletionSummary = $"Gig 2/3 On Pace (5.4* avg) {dot} Next: In Bloom",
            };

            var root = new GameObject("ScoreProgressionQaPreview", typeof(RectTransform));
            root.layer = 5;
            MaterialLayout.ConfigureOverlayCanvas(root, sortingOrder: 135, useV3Native1080p: true);

            var shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 92f,
                ShowSubBar = false,
                FooterHeight = 58f,
                HorizontalPadding = 68f,
                BackdropTexture = V3AssetCache.GetScoreConcertBackdrop(),
                BackdropAlpha = 0.42f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.08f,
            });
            shell.Mount(root.transform);

            var header = new TopHeaderBar(padX: 68);
            header.Mount(shell.TopBarSlot);
            header.Bind(new TopHeaderProps
            {
                Title = "Say It Ain't So",
                TitleFontSize = 38f,
                LeftChipText = $"Weezer {dot} Gig Song 2 of 3",
                RightStats = new[]
                {
                    new HeaderStatItem("BAND STARS", "5.4 Gold", MaterialTokens.Primary),
                    new HeaderStatItem("BAND SCORE", "486,920", MaterialTokens.OnSurface),
                },
            });

            var bodyPad = MaterialLayout.CreateChild(shell.BodySlot, "PreviewBody");
            MaterialLayout.SetLayout(bodyPad, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(bodyPad, spacing: 22f, padding: new RectOffset(68, 68, 12, 18), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var banner = new YARG.Menu.ScoreScreen.ScoreProgressionBanner();
            banner.Mount(bodyPad);
            banner.Bind(snap);

            // 4-Column Celebratory Band Member Score Cards (matching V3-06 layout below the progression deck)
            var cardsGrid = MaterialLayout.CreateChild(bodyPad, "ScoreCardsRow");
            MaterialLayout.SetLayout(cardsGrid, flexW: 1f, flexH: 1f, minH: 360f);
            MaterialLayout.AddHLayout(cardsGrid, spacing: 20f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            var samplePlayers = new (string Name, string Inst, string Acc, string Score, string Streak, bool Fc)[]
            {
                ("Lead Guitarist", "Real Guitar (Expert)", "99.4%", "184,520", "412 Note Streak", true),
                ("Rhythm & Keys", "5-Fret Guitar (Expert)", "98.8%", "142,100", "318 Note Streak", false),
                ("Pocket Groove", "Pro Drums (Hard)", "97.2%", "96,400", "204 Note Streak", false),
                ("Lead Vocals", "Solo Vocals (Expert)", "96.5%", "63,900", "18 Phrase Streak", false),
            };

            foreach (var p in samplePlayers)
            {
                var card = MaterialLayout.CreateSdfSurface(
                    cardsGrid,
                    $"Card_{p.Name}",
                    MaterialTokens.GlassModalLow,
                    radius: 28f,
                    borderColor: p.Fc ? MaterialTokens.PrimarySubtleRing : MaterialTokens.OutlineVariant,
                    borderThickness: p.Fc ? 1.5f : 1f,
                    shadowSoftness: 20f,
                    shadowOffsetY: -8f,
                    shadowAlpha: 0.42f).rectTransform;
                MaterialLayout.SetLayout(card, width: 200f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(card, spacing: 12f, padding: new RectOffset(24, 24, 22, 22), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

                var topRow = MaterialLayout.CreateChild(card, "Top");
                MaterialLayout.SetLayout(topRow, height: 32f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(topRow, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

                var nameTxt = MaterialLayout.CreateDisplayText(topRow, p.Name, 21f, MaterialTokens.OnSurface, FontWeight.Bold);
                MaterialLayout.SetLayout(nameTxt, height: 30f, flexW: 1f, flexH: 0f, minW: 80f);

                if (p.Fc)
                {
                    var fcPill = new BadgePill(12f, 12, 4, MaterialTokens.RadiusFullPill);
                    fcPill.Mount(topRow);
                    fcPill.Bind(new BadgePillProps("FULL COMBO", MaterialTokens.PrimaryContainer, MaterialTokens.OnPrimaryContainer));
                }

                var instTxt = MaterialLayout.CreateText(card, p.Inst, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
                MaterialLayout.SetLayout(instTxt, height: 20f, flexW: 1f, flexH: 0f);

                var starsRow = MaterialLayout.CreateSdfSurface(card, "StarsStrip", MaterialTokens.SurfaceContainer, radius: 14f).rectTransform;
                MaterialLayout.SetLayout(starsRow, height: 42f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(starsRow, spacing: 8f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);
                MaterialLayout.CreateIcon(starsRow, p.Fc ? "workspace_premium" : "star", 18f, MaterialTokens.Primary);
                var starLbl = MaterialLayout.CreateText(starsRow, p.Fc ? "Gold Stars · 100% Overstrum Clean" : "5 Stars · Ranked Run", 13.5f, MaterialTokens.OnSurface, FontWeight.SemiBold);
                MaterialLayout.SetLayout(starLbl, height: 20f, flexW: 1f, flexH: 0f);

                MaterialLayout.CreateSpacer(card, flexH: true);

                var accTxt = MaterialLayout.CreateDisplayText(card, p.Acc, 46f, p.Fc ? MaterialTokens.Primary : MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
                MaterialLayout.SetLayout(accTxt, height: 52f, flexW: 1f, flexH: 0f);

                var scoreTxt = MaterialLayout.CreateDisplayText(card, $"{p.Score} pts", 22f, MaterialTokens.OnSurface, FontWeight.Bold);
                MaterialLayout.SetLayout(scoreTxt, height: 28f, flexW: 1f, flexH: 0f);

                var streakTxt = MaterialLayout.CreateText(card, p.Streak, 14f, MaterialTokens.StageSage, FontWeight.SemiBold);
                MaterialLayout.SetLayout(streakTxt, height: 20f, flexW: 1f, flexH: 0f);
            }

            shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Next Song (In Bloom)"),
                    new FretHintItem(MaterialTokens.FretRedFill, "Leave Gig"),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Replay Song"),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Favorite"),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Section Breakdown"),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });

            return root;
        }

        private static GameObject CreatePracticeStudioPreview(SongEntry? sampleSong)
        {
            if (sampleSong != null)
            {
                GlobalVariables.State.CurrentSong = sampleSong;
            }
            GlobalVariables.State.SongSpeed = 0.85f;
            GlobalVariables.State.IsPractice = true;

            var go = new GameObject("PracticeStudioQaPreview", typeof(RectTransform));
            go.layer = 5;
            go.SetActive(false);
            go.AddComponent<PracticeStudio10FtOverlay>();
            go.SetActive(true);
            return go;
        }

        private static GameObject CreatePauseHudPreview(SongEntry? sampleSong, int variant)
        {
            if (sampleSong != null)
            {
                GlobalVariables.State.CurrentSong = sampleSong;
            }
            GlobalVariables.State.SongSpeed = variant == 1 ? 0.85f : 1.00f;
            GlobalVariables.State.IsPractice = false;

            var go = new GameObject("PauseHudQaPreview", typeof(RectTransform));
            go.layer = 5;
            go.SetActive(false);

            // Subtle concert backdrop behind the floating frosted Pause sheet so highway dimming is realistically represented
            var overlay = go.AddComponent<PauseHud10FtOverlay>();
            overlay.QaForcedPauseVariant = variant;
            overlay.QaForceRealGuitarCard = true;
            overlay.QaTourAlertKicker = variant == 3 ? "ACTIVE WAGER · SONG 2 / 3" : null;
            overlay.QaTourAlertName = variant == 3 ? "High-Stakes Encore Showdown" : null;
            go.SetActive(true);

            var bgTex = V3AssetCache.GetGameplayStageBackdrop() ?? V3AssetCache.GetTourArenaBackdrop();
            if (bgTex != null)
            {
                var bgRt = MaterialLayout.CreateChild(go.GetComponent<RectTransform>(), "SimulatedHighwayBackdrop");
                MaterialLayout.Stretch(bgRt);
                bgRt.SetAsFirstSibling();
                var raw = bgRt.gameObject.AddComponent<RawImage>();
                raw.texture = bgTex;
                raw.color = new Color(0.85f, 0.85f, 0.85f, 1f);
                raw.raycastTarget = false;
            }

            return go;
        }

        private sealed class Venue3DRuntimeReportEntry
        {
            public string FileName = string.Empty;
            public bool Opened;
            public bool PrefabLoaded;
            public bool HasBundleBackgroundManager;
            public bool HasCameraManager;
            public bool HasLightManager;
            public bool HasCharacterManager;
            public int VenueCameraCount;
            public int VenueCharacterCount;
            public int MissingScriptCount;
            public int ErrorShaderCount;
            public string? RenderedPng;
            public bool Passed;
            public string? Error;
        }

        private static async UniTask VerifyAndCaptureBundled3DVenuesAsync(string captureDir)
        {
            var venueFiles = VenueLoader.EnumerateVenueBundleFiles(VenueLoader.BundledVenuesFolder)
                .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (venueFiles.Count < 6)
            {
                throw new InvalidOperationException($"Expected >= 6 bundled 3D venues in {VenueLoader.BundledVenuesFolder}, found {venueFiles.Count}");
            }

            var report = new List<Venue3DRuntimeReportEntry>();
            var captureTargets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["fretshift_venue_01_coffeehouse.yarground"] = "v3_venue3d_01_coffeehouse_live.png",
                ["fretshift_venue_03_theater.yarground"] = "v3_venue3d_03_theater_live.png",
                ["fretshift_venue_06_stadium.yarground"] = "v3_venue3d_06_stadium_live.png",
            };

            foreach (var filePath in venueFiles)
            {
                string fileName = Path.GetFileName(filePath);
                var entry = new Venue3DRuntimeReportEntry { FileName = fileName };
                AssetBundle? bundle = null;
                FixedArray<byte>? section = null;
                GameObject? instance = null;

                try
                {
                    using (var fs = File.OpenRead(filePath))
                    {
                        if (!ContentPackageReader.TryOpenBundleFromStream(fs, out bundle, out section, out string openErr))
                        {
                            entry.Error = $"TryOpenBundleFromStream failed: {openErr}";
                            report.Add(entry);
                            continue;
                        }
                    }

                    entry.Opened = true;
                    var prefab = (GameObject?) await bundle.LoadAssetAsync<GameObject>(
                        BackgroundHelper.BACKGROUND_PREFAB_PATH.ToLowerInvariant());
                    if (prefab == null)
                    {
                        entry.Error = "Missing assets/_background.prefab inside bundle";
                        report.Add(entry);
                        continue;
                    }

                    entry.PrefabLoaded = true;
                    instance = Instantiate(prefab);
                    instance.transform.position = new Vector3(-200f, 0f, -200f);

                    var bgMgr = instance.GetComponent<BundleBackgroundManager>();
                    var camMgr = instance.GetComponentInChildren<CameraManager>(true);
                    var lightMgr = instance.GetComponentInChildren<LightManager>(true);
                    var charMgr = instance.GetComponentInChildren<CharacterManager>(true);
                    var vCams = instance.GetComponentsInChildren<VenueCamera>(true);
                    var vChars = instance.GetComponentsInChildren<VenueCharacter>(true);

                    entry.HasBundleBackgroundManager = bgMgr != null;
                    entry.HasCameraManager = camMgr != null;
                    entry.HasLightManager = lightMgr != null;
                    entry.HasCharacterManager = charMgr != null;
                    entry.VenueCameraCount = vCams.Length;
                    entry.VenueCharacterCount = vChars.Length;

                    int missingScripts = 0;
                    foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                    {
                        var comps = t.GetComponents<Component>();
                        for (int i = 0; i < comps.Length; i++)
                        {
                            if (comps[i] == null) missingScripts++;
                        }
                    }
                    entry.MissingScriptCount = missingScripts;

                    int errShaders = 0;
                    foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            var m = mats[i];
                            if (m == null || m.shader == null ||
                                string.Equals(m.shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal))
                            {
                                errShaders++;
                            }
                        }
                    }
                    entry.ErrorShaderCount = errShaders;

                    if (bgMgr != null)
                    {
                        bgMgr.LimitVenueLights(instance);
                    }

                    if (captureTargets.TryGetValue(fileName, out string? pngName))
                    {
                        // Deactivate all bundled cameras except the primary Stage camera, and render synchronously
                        // before Unity processes end-of-frame Destroy() on GameplayBehaviour objects outside GameplayScene.
                        Camera? renderCam = null;
                        foreach (var vc in vCams)
                        {
                            var c = vc.GetComponent<Camera>();
                            if (c == null) continue;
                            bool isStage = string.Equals(vc.name, "Cam_01_StageWide", StringComparison.OrdinalIgnoreCase);
                            vc.gameObject.SetActive(isStage);
                            if (isStage) renderCam = c;
                        }
                        if (renderCam == null)
                        {
                            renderCam = instance.GetComponentInChildren<Camera>(true);
                            if (renderCam != null) renderCam.gameObject.SetActive(true);
                        }

                        if (renderCam != null)
                        {
                            // Match Gameplay.unity lighting isolation: disable external MenuScene lights (MenuBackground's
                            // Directional Light includes Layer 9 Venue), apply Gameplay.unity ambient probe, apply
                            // SetAsNotImportant immediately (since Start() has not run yet), and update Layer 9 Volume.
                            var disabledExternalLights = new List<Light>();
                            var prevAmbientMode = RenderSettings.ambientMode;
                            var prevSky = RenderSettings.ambientSkyColor;
                            var prevEquator = RenderSettings.ambientEquatorColor;
                            var prevGround = RenderSettings.ambientGroundColor;
                            var prevIntensity = RenderSettings.ambientIntensity;

                            var rtDesc = new RenderTextureDescriptor(1920, 1080, RenderTextureFormat.ARGB32, 24)
                            {
                                sRGB = true,
                                msaaSamples = 4,
                            };
                            var rt = new RenderTexture(rtDesc);
                            rt.Create();
                            var prevRt = RenderTexture.active;
                            var prevTarget = renderCam.targetTexture;
                            try
                            {
                                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                                {
                                    if (l != null && l.enabled && !l.transform.IsChildOf(instance.transform))
                                    {
                                        l.enabled = false;
                                        disabledExternalLights.Add(l);
                                    }
                                }

                                RenderSettings.ambientMode = AmbientMode.Trilight;
                                RenderSettings.ambientSkyColor = new Color(0.212f, 0.227f, 0.259f, 1f);
                                RenderSettings.ambientEquatorColor = new Color(0.114f, 0.125f, 0.133f, 1f);
                                RenderSettings.ambientGroundColor = new Color(0.047f, 0.043f, 0.035f, 1f);
                                RenderSettings.ambientIntensity = 1.0f;

                                // Outside GameplayScene, GameplayBehaviour.Awake() queues Destroy() on "Light Manager",
                                // which immediately marks child Lights disabled. Reparent onto instance root & re-enable
                                // so this synchronous render matches real Gameplay.unity illumination 1:1.
                                var venueLights = instance.GetComponentsInChildren<Light>(true);
                                int enabledLights = 0;
                                foreach (var vl in venueLights)
                                {
                                    if (vl == null) continue;
                                    vl.transform.SetParent(instance.transform, worldPositionStays: true);
                                    vl.enabled = true;
                                    enabledLights++;
                                }

                                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                                YargLogger.LogInfo($"[VenueDiag] {fileName} URP={(urp != null ? urp.name : "null")} enabledLights={enabledLights}");

                                VolumeManager.instance.Update(renderCam.transform, 1 << 9);

                                renderCam.targetTexture = rt;
                                renderCam.Render();
                                RenderTexture.active = rt;
                                var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                                try
                                {
                                    tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                                    tex.Apply();
                                    File.WriteAllBytes(Path.Combine(captureDir, pngName), tex.EncodeToPNG());
                                    entry.RenderedPng = pngName;
                                }
                                finally
                                {
                                    Destroy(tex);
                                }
                            }
                            finally
                            {
                                renderCam.targetTexture = prevTarget;
                                RenderTexture.active = prevRt;
                                Destroy(rt);

                                RenderSettings.ambientMode = prevAmbientMode;
                                RenderSettings.ambientSkyColor = prevSky;
                                RenderSettings.ambientEquatorColor = prevEquator;
                                RenderSettings.ambientGroundColor = prevGround;
                                RenderSettings.ambientIntensity = prevIntensity;

                                foreach (var l in disabledExternalLights)
                                {
                                    if (l != null) l.enabled = true;
                                }
                            }
                        }
                    }

                    entry.Passed =
                        entry.Opened &&
                        entry.PrefabLoaded &&
                        entry.HasBundleBackgroundManager &&
                        entry.HasCameraManager &&
                        entry.HasLightManager &&
                        entry.HasCharacterManager &&
                        entry.VenueCameraCount >= 1 &&
                        entry.VenueCharacterCount >= 4 &&
                        entry.MissingScriptCount == 0 &&
                        entry.ErrorShaderCount == 0;
                }
                catch (Exception ex)
                {
                    entry.Error = ex.ToString();
                    entry.Passed = false;
                }
                finally
                {
                    if (instance != null) Destroy(instance);
                    await UniTask.NextFrame();
                    if (bundle != null) bundle.Unload(true);
                    section?.Dispose();
                }

                report.Add(entry);
                YargLogger.LogInfo($"[MaterialUiQaHarness] 3D Venue {fileName}: PASS={entry.Passed} cams={entry.VenueCameraCount} chars={entry.VenueCharacterCount} missingScripts={entry.MissingScriptCount} errShaders={entry.ErrorShaderCount} png={entry.RenderedPng ?? "-"} err={entry.Error ?? "-"}");
            }

            File.WriteAllText(
                Path.Combine(captureDir, "venues_3d_runtime_check.json"),
                JsonConvert.SerializeObject(report, Formatting.Indented));

            var failed = report.Where(r => !r.Passed).ToList();
            if (failed.Count > 0)
            {
                throw new InvalidOperationException($"3D Venue runtime verification failed for {failed.Count}/{report.Count} bundles: {string.Join(", ", failed.Select(f => $"{f.FileName} ({f.Error ?? $"ms={f.MissingScriptCount},es={f.ErrorShaderCount}"})"))}");
            }
        }

        private static async UniTask CaptureScreenAsync(string outputPath)
        {
            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                DialogManager.Instance.ClearDialog();
            }

            await UniTask.Delay(180, DelayType.UnscaledDeltaTime);

            for (int f = 0; f < 4; f++)
            {
                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
            }

            Canvas.ForceUpdateCanvases();
            await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);

            QaScreenshotCapture.CaptureToPng(outputPath);

            YargLogger.LogInfo($"[MaterialUiQaHarness] Captured {Path.GetFileName(outputPath)}");
            await UniTask.Delay(140);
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
