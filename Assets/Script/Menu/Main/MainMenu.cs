#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core.Input;
using YARG.Helpers.Extensions;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Persistent;
using YARG.Menu.Settings;
using YARG.Player;
using YARG.Settings;
using YARG.Song;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Menu.Main
{
    /// <summary>
    /// 10-Foot Guitar Material Screen 07 ("Main Menu, Now Playing &amp; 4-Seat Band Overshell"):
    /// Composed on Material10Ft with the locked FretShift V2-D wordmark, calm 1D Solid-Cyan
    /// primary navigation rail, Active Band Hero Spotlight, live 4-Seat Couch Lineup footer strip
    /// (joining/dropping out/switching instruments via native Overshell), and locked 5-fret footer dock.
    /// </summary>
    public class MainMenu : MaterialScreenBase
    {
        private static bool _antiPiracyDialogShown;

        [SerializeField]
        private TextMeshProUGUI? _versionText;

        private MaterialScreenShell _shell = null!;
        private TextMeshProUGUI _topMetaTxt = null!;
        private RectTransform _onlinePill = null!;
        private Image _onlinePillBg = null!;
        private Image _onlinePillDot = null!;
        private TextMeshProUGUI _onlinePillTxt = null!;
        private RectTransform _nowPlayingPill = null!;
        private TextMeshProUGUI _nowPlayingTxt = null!;
        private StrumSpineList _navSpine = null!;

        // Right Band Hero Card
        private TextMeshProUGUI _bandEraTxt = null!;
        private TextMeshProUGUI _bandNameTxt = null!;
        private TextMeshProUGUI _bandFansSummaryTxt = null!;
        private ProgressBar _bandFansBar = null!;
        private RectTransform _upNextBox = null!;
        private TextMeshProUGUI _upNextKicker = null!;
        private TextMeshProUGUI _upNextTitle = null!;
        private TextMeshProUGUI _upNextSub = null!;
        private string? _nextGigId;
        private string? _nextGigCampaignId;

        // Bottom 4-Seat Couch Lineup Strip
        private RectTransform _seatsRowHost = null!;
        private string _lastNowPlayingHash = string.Empty;
        private int _lastPlayerCount = -1;

        // Sit cleanly above HelpBar/MusicPlayer (<=108) normally; yield to 101 whenever OvershellStrip is open
        protected override int SortingOrder => 115;
        private Canvas? _ownCanvas;
        protected override bool AllowsMusicPlayer => true;
        protected override bool SuppressHelpBar => true;
        protected override MenuManager.Menu? AutoConfigureMenuType => MenuManager.Menu.MainMenu;

        private void Start()
        {
            if (_versionText != null && GlobalVariables.Instance != null)
            {
                _versionText.text = GlobalVariables.Instance.CurrentVersion;
            }

            ShowStartupDialogs().Forget();

            if (SettingsMenu.ConsumeOpenOnNextMenuLoad() && SettingsMenu.Instance != null)
            {
                SettingsMenu.Instance.gameObject.SetActive(true);
            }
        }

        private async UniTaskVoid ShowStartupDialogs()
        {
            await UniTask.WaitUntil(() => !LoadingScreen.IsActive, cancellationToken: destroyCancellationToken);

            if (SettingsManager.Settings.ShowFlashingLightsDialog)
            {
                await DialogManager.Instance.ShowFlashingLightsDialog().WaitUntilClosed();
            }

            if (!_antiPiracyDialogShown && SettingsManager.Settings.ShowAntiPiracyDialog)
            {
                DialogManager.Instance.ShowOneTimeMessage(
                    "Menu.Dialog.AntiPiracy",
                    () =>
                    {
                        SettingsManager.Settings.ShowAntiPiracyDialog = false;
                        SettingsManager.SaveSettings();
                    });

                _antiPiracyDialogShown = true;
            }
        }

        protected override void OnScreenOpened()
        {
            _navSpine?.SetFocusedIndex(0, notify: false, scrollToFocused: false);
            PlayerContainer.PlayerAdded += OnLineupChanged;
            PlayerContainer.PlayerRemoved += OnLineupChanged;
            SongContainer.LibraryRefreshed += HandleLibraryRefreshed;
            YARG.Online.OnlineSessionManager.SessionStateChanged += HandleOnlineStateChanged;
            YARG.Online.OnlineSessionManager.SetLocalActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity.InMainMenu);
            if (!YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Online.OnlineSessionManager.StartLanDiscovery();
            }
        }

        protected override void OnScreenClosed()
        {
            PlayerContainer.PlayerAdded -= OnLineupChanged;
            PlayerContainer.PlayerRemoved -= OnLineupChanged;
            SongContainer.LibraryRefreshed -= HandleLibraryRefreshed;
            YARG.Online.OnlineSessionManager.SessionStateChanged -= HandleOnlineStateChanged;
            if (!YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Online.OnlineSessionManager.StopLanDiscovery();
            }
        }

        private void HandleLibraryRefreshed() => MarkDirty();
        private void HandleOnlineStateChanged() => MarkDirty();

        private void OnLineupChanged(YargPlayer _)
        {
            MarkDirty();
        }

        protected override void Update()
        {
            base.Update();

            if (_ownCanvas == null)
            {
                _ownCanvas = GetComponent<Canvas>();
            }
            if (_ownCanvas != null)
            {
                bool overshellOpen = MenuManager.Instance?.Overshell != null && MenuManager.Instance.Overshell.IsEverywhere;
                int desiredOrder = overshellOpen ? 101 : 115;
                if (_ownCanvas.sortingOrder != desiredOrder)
                {
                    _ownCanvas.sortingOrder = desiredOrder;
                }
            }

            var np = MusicPlayer.NowPlaying;
            string npHash = np != null ? np.Hash.ToString() : string.Empty;
            if (!string.Equals(npHash, _lastNowPlayingHash, StringComparison.Ordinal))
            {
                _lastNowPlayingHash = npHash;
                BindNowPlaying();
            }

            if (PlayerContainer.Players.Count != _lastPlayerCount)
            {
                _lastPlayerCount = PlayerContainer.Players.Count;
                BindSeatedLineup();
            }
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 52f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 44f,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.05f,
            });
            _shell.Mount(host);

            // 1. Quiet Top Metadata + Now Playing Pill
            MountTopMetadataBar(_shell.TopBarSlot);

            // 2. Body = [Split Main Area] + [Bottom 4-Seat Couch Lineup Strip]
            MaterialLayout.AddVLayout(_shell.BodySlot, spacing: 10f, padding: new RectOffset(44, 44, 4, 14), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var mainRow = MaterialLayout.CreateChild(_shell.BodySlot, "MainSplitRow");
            MaterialLayout.SetLayout(mainRow, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(mainRow, spacing: 44f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            // Left Column: Official FretShift V2-D Lockup + 6-Item 1D Solid-Cyan Spine
            var leftCol = MaterialLayout.CreateChild(mainRow, "LeftNavColumn");
            MaterialLayout.SetLayout(leftCol, width: 470f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftCol, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            MountBrandLockup(leftCol);

            _navSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = false,
                RowHeight = 48f,
                FocusedRowHeight = 72f,
                Spacing = 8f,
                TitleFontSize = 23f,
                FocusedTitleFontSize = 28f,
                SubtitleFontSize = 13f,
                RowRadius = 14,
                RowPadX = 22,
                UnfocusedAlpha = 0.72f,
            });
            _navSpine.Mount(leftCol);
            _navSpine.ItemConfirmed += OnNavItemConfirmed;

            // Right Column: Single Calm Active Band Hero Spotlight
            var rightWrap = MaterialLayout.CreateChild(mainRow, "RightHeroWrap");
            MaterialLayout.SetLayout(rightWrap, flexW: 1f, flexH: 1f, minW: 420f);
            MaterialLayout.AddVLayout(rightWrap, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

            MountBandHeroCard(rightWrap);

            // Bottom 4-Seat Couch Lineup Strip (96px fixed)
            MountCouchLineupStrip(_shell.BodySlot);
        }

        private void MountTopMetadataBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "TopMetaBar");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 12f, padding: new RectOffset(44, 44, 0, 0), align: TextAnchor.MiddleRight);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            _onlinePill = MaterialLayout.CreatePanel(bar, "OnlinePartyPill", MaterialTokens.BgTonal, radius: 16, raycastTarget: true);
            MaterialLayout.SetLayout(_onlinePill, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_onlinePill, spacing: 8f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _onlinePillBg = _onlinePill.GetComponent<Image>();
            var dotRt = MaterialLayout.CreateStatusDot(_onlinePill, MaterialTokens.Cyan, size: 8f);
            _onlinePillDot = dotRt.GetComponent<Image>();
            _onlinePillTxt = MaterialLayout.CreateText(_onlinePill, "ONLINE CO-OP", 13f, MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            _onlinePillTxt.characterSpacing = 1.1f;
            MaterialLayout.SetLayout(_onlinePillTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_onlinePill, OnOnlinePillClicked);

            var metaPill = MaterialLayout.CreatePanel(bar, "LibraryCountPill", MaterialTokens.BgTonal, radius: 16);
            MaterialLayout.SetLayout(metaPill, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(metaPill, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _topMetaTxt = MaterialLayout.CreateText(metaPill, string.Empty, 13f, MaterialTokens.TextSecondary, FontWeight.Bold, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            _topMetaTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_topMetaTxt, height: 20f, flexW: 0f, flexH: 0f);

            _nowPlayingPill = MaterialLayout.CreatePanel(bar, "NowPlayingPill", MaterialTokens.BgTonal, radius: 16, raycastTarget: true);
            MaterialLayout.SetLayout(_nowPlayingPill, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_nowPlayingPill, spacing: 8f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);

            MaterialLayout.CreateStatusDot(_nowPlayingPill, MaterialTokens.Emerald, size: 8f);
            _nowPlayingTxt = MaterialLayout.CreateText(_nowPlayingPill, string.Empty, 13.5f, MaterialTokens.TextPrimary, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(_nowPlayingTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_nowPlayingPill, CurrentlyPlaying);
        }

        private static void MountBrandLockup(RectTransform parent)
        {
            var lockup = MaterialLayout.CreateChild(parent, "FretShiftWordmark");
            MaterialLayout.SetLayout(lockup, height: 68f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(lockup, spacing: 14f, align: TextAnchor.MiddleLeft);

            var markSprite = FretShiftBranding.GetMarkSprite();
            if (markSprite != null)
            {
                var markRt = MaterialLayout.CreateChild(lockup, "BrandMark");
                MaterialLayout.SetLayout(markRt, width: 52f, height: 52f, flexW: 0f, flexH: 0f);
                var img = markRt.gameObject.AddComponent<Image>();
                img.sprite = markSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }

            var words = MaterialLayout.CreateChild(lockup, "WordmarkText");
            MaterialLayout.SetLayout(words, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(words, spacing: 1f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var title = MaterialLayout.CreateText(
                words,
                "<color=#F8FAFC>FRET</color><color=#00D3FF>SHIFT</color>",
                46f,
                MaterialTokens.TextBright,
                FontWeight.Heavy,
                uppercase: true,
                allowOverflow: true);
            title.characterSpacing = 2.6f;
            MaterialLayout.SetLayout(title, height: 50f, flexW: 1f, flexH: 0f);

            var sub = MaterialLayout.CreateText(words, FretShiftBranding.LINEAGE_SUBTITLE, 12.5f, MaterialTokens.TextSecondary, FontWeight.SemiBold, uppercase: true, allowOverflow: true);
            sub.characterSpacing = 5.0f;
            MaterialLayout.SetLayout(sub, height: 17f, flexW: 1f, flexH: 0f);
        }

        private void MountBandHeroCard(RectTransform parent)
        {
            var card = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 22, padding: new RectOffset(32, 32, 28, 28), spacing: 16f);
            card.Mount(parent);
            MaterialLayout.SetLayout(card.Root, flexW: 1f, flexH: 0f);

            var head = MaterialLayout.CreateChild(card.Root, "BandHead");
            MaterialLayout.SetLayout(head, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(head, align: TextAnchor.MiddleLeft);

            var eye = MaterialLayout.CreateText(head, "ACTIVE BAND", 13.5f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            eye.characterSpacing = 1.8f;
            MaterialLayout.SetLayout(eye, height: 20f, flexW: 1f, flexH: 0f);

            _bandEraTxt = MaterialLayout.CreateText(head, "ERA 1 · LOCAL GARAGE", 13.5f, MaterialTokens.Gold, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            _bandEraTxt.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(_bandEraTxt, height: 20f, flexW: 0f, flexH: 0f);

            _bandNameTxt = MaterialLayout.CreateText(card.Root, "SICK", 50f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_bandNameTxt, height: MaterialLayout.SafeLineHeight(50f), flexW: 1f, flexH: 0f);

            _bandFansSummaryTxt = MaterialLayout.CreateText(card.Root, string.Empty, 16f, MaterialTokens.TextSecondary, FontWeight.Medium);
            MaterialLayout.SetLayout(_bandFansSummaryTxt, height: 22f, flexW: 1f, flexH: 0f);

            _bandFansBar = new ProgressBar(barHeight: 10f, showCaptionRow: false);
            _bandFansBar.Mount(card.Root);

            // Up Next Gig Well
            _upNextBox = MaterialLayout.CreatePanel(card.Root, "UpNextBox", MaterialTokens.BgWell, radius: 14, raycastTarget: true);
            MaterialLayout.SetLayout(_upNextBox, height: 92f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_upNextBox, spacing: 14f, padding: new RectOffset(20, 20, 14, 14), align: TextAnchor.MiddleLeft);

            var left = MaterialLayout.CreateChild(_upNextBox, "UpNextLeft");
            MaterialLayout.SetLayout(left, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(left, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _upNextKicker = MaterialLayout.CreateText(left, string.Empty, 12.5f, MaterialTokens.Gold, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _upNextKicker.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(_upNextKicker, height: 17f, flexW: 1f, flexH: 0f);

            _upNextTitle = MaterialLayout.CreateText(left, string.Empty, 24f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(_upNextTitle, height: MaterialLayout.SafeLineHeight(24f), flexW: 1f, flexH: 0f);

            _upNextSub = MaterialLayout.CreateText(left, string.Empty, 14f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(_upNextSub, height: 20f, flexW: 1f, flexH: 0f);

            var enterCue = MaterialLayout.CreateText(_upNextBox, "[GREEN] ENTER", 13.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(enterCue, height: 20f, flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(_upNextBox, () =>
            {
                if (!string.IsNullOrWhiteSpace(_nextGigId))
                {
                    YARG.Tour.UI.TourHubMenu.FocusGigOnNextOpen(_nextGigId, _nextGigCampaignId);
                }
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
            });
        }

        private void MountCouchLineupStrip(RectTransform parent)
        {
            var strip = MaterialLayout.CreateChild(parent, "CouchLineupStrip");
            MaterialLayout.SetLayout(strip, height: 92f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(strip, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var header = MaterialLayout.CreateChild(strip, "LineupHeader");
            MaterialLayout.SetLayout(header, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(header, align: TextAnchor.MiddleLeft);

            var leftLbl = MaterialLayout.CreateText(header, "SEATED COUCH LINEUP (JOIN, DROP OUT & SWITCH INSTRUMENTS HERE)", 12.5f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            leftLbl.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(leftLbl, height: 18f, flexW: 1f, flexH: 0f);

            var rightLbl = MaterialLayout.CreateText(header, "PRESS [START] OR [BLUE] TO EDIT LINEUP", 12.5f, MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            rightLbl.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(rightLbl, height: 18f, flexW: 0f, flexH: 0f);

            _seatsRowHost = MaterialLayout.CreateChild(strip, "SeatsRow");
            MaterialLayout.SetLayout(_seatsRowHost, height: 64f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_seatsRowHost, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            string arrow = MaterialTokens.ArrowRight();
            var localBand = CouchSessionService.GetActiveBand();
            var band = ResolveMainMenuBand(localBand, out bool isOnlineGuestBand, out var passedGigIds);
            var catalogGigs = TourSessionManager.TourCatalog.Gigs;
            int totalSongs = SongContainer.Count;
            int playableCount = TourSessionManager.GetPlayableSongsForActiveBand().Count;
            int accountCount = AccountContainer.GetAllAccounts().Count;
            int profileCount = PlayerContainer.Profiles.Count;
            int audioCal = SettingsManager.Settings.AudioCalibration.Value;
            int videoCal = SettingsManager.Settings.VideoCalibration.Value;
            int bandEra = band?.CurrentEra ?? 1;

            _topMetaTxt.text = $"{totalSongs:N0} SONGS INDEXED";
            BindOnlinePartyPill(dot);

            BindNowPlaying();

            int lanCount = YARG.Online.OnlineSessionManager.DiscoveredLanLobbies.Count;
            int savedCount = YARG.Online.OnlineSessionManager.SavedHosts.Count;
            string onlineSub;
            string onlineCue;
            Color onlineCueCol;
            if (YARG.Online.OnlineSessionManager.IsHost)
            {
                onlineSub = $"Hosting '{band?.BandName ?? "Band"}' {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}/4 Peers {dot} PIN {YARG.Online.OnlineSessionManager.SessionPin}";
                onlineCue = $"{YARG.Online.OnlineSessionManager.ConnectedPeerCount}/4 HOST";
                onlineCueCol = MaterialTokens.EmeraldBright;
            }
            else if (YARG.Online.OnlineSessionManager.IsClientConnected)
            {
                onlineSub = $"Connected to {YARG.Online.OnlineSessionManager.ActiveBandSnapshot?.BandName ?? "Host"} {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}/4 Peers {dot} {YARG.Online.OnlineSessionManager.HostRttMs} ms";
                onlineCue = $"{YARG.Online.OnlineSessionManager.HostRttMs} ms";
                onlineCueCol = MaterialTokens.Cyan;
            }
            else if (lanCount > 0)
            {
                onlineSub = $"{lanCount} LAN Band Lobb{(lanCount == 1 ? "y" : "ies")} discovered — Join before starting!";
                onlineCue = $"{lanCount} LAN";
                onlineCueCol = MaterialTokens.Sky;
            }
            else
            {
                onlineSub = savedCount > 0
                    ? $"Tailscale · LAN · Direct IP ({savedCount} Saved Friend{(savedCount == 1 ? "" : "s")})"
                    : "Host or Join friends over Tailscale · LAN · Direct IP";
                onlineCue = "LOBBY";
                onlineCueCol = MaterialTokens.Cyan;
            }

            // 7-Item 1D Solid-Cyan Navigation Spine (Online Co-Op front-and-center!)
            int prevIdx = _navSpine.FocusedIndex;
            _navSpine.Bind(new[]
            {
                new SpineRowProps
                {
                    Id = "tour",
                    Title = "BAND TOUR",
                    Subtitle = isOnlineGuestBand
                        ? $"Following Host Band {dot} Era {bandEra} {dot} {catalogGigs.Count} Gigs"
                        : $"{TourSessionManager.TourCatalog.Tours.Count} Tours {dot} {catalogGigs.Count} Gigs {dot} Era {bandEra} Active",
                    RightCueText = isOnlineGuestBand ? "HOST TOUR" : "TOUR",
                    FocusedRightCueText = arrow,
                    RightCueColor = isOnlineGuestBand ? MaterialTokens.Cyan : MaterialTokens.TextSecondary,
                },
                new SpineRowProps
                {
                    Id = "online_coop",
                    Title = "ONLINE CO-OP",
                    Subtitle = onlineSub,
                    RightCueText = onlineCue,
                    FocusedRightCueText = arrow,
                    RightCueColor = onlineCueCol,
                },
                new SpineRowProps
                {
                    Id = "quickplay",
                    Title = "QUICKPLAY",
                    Subtitle = string.Empty,
                    RightCueText = $"{(playableCount > 0 ? playableCount : totalSongs):N0} Playable",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.TextSecondary,
                },
                new SpineRowProps
                {
                    Id = "practice_modes",
                    Title = "PRACTICE & MODES",
                    Subtitle = string.Empty,
                    RightCueText = "A-B Loop",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.TextSecondary,
                },
                new SpineRowProps
                {
                    Id = "accounts_shop",
                    Title = "ACCOUNTS & GEAR SHOP",
                    Subtitle = string.Empty,
                    RightCueText = $"{accountCount} Account{(accountCount == 1 ? "" : "s")}",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.EmeraldBright,
                },
                new SpineRowProps
                {
                    Id = "profiles",
                    Title = "PROFILES & BINDINGS",
                    Subtitle = string.Empty,
                    RightCueText = $"{profileCount} Profile{(profileCount == 1 ? "" : "s")}",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.TextSecondary,
                },
                new SpineRowProps
                {
                    Id = "settings",
                    Title = "SETTINGS",
                    Subtitle = string.Empty,
                    RightCueText = $"{audioCal:+#;-#;0}ms / {videoCal:+#;-#;0}ms",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.TextSecondary,
                },
            });
            _navSpine.SetFocusedIndex(prevIdx, notify: false, scrollToFocused: false);

            // Right Band Hero Spotlight
            BindBandHero(band, catalogGigs, passedGigIds, isOnlineGuestBand, dot);

            // Bottom 4-Seat Local + Online Band Lineup
            BindSeatedLineup();

            // Locked 5-Fret Footer
            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "Enter", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Exit", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Switch Band", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Edit Lineup / Seat", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Gear Shop", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        private void BindNowPlaying()
        {
            var np = MusicPlayer.NowPlaying;
            if (np == null)
            {
                _nowPlayingPill.gameObject.SetActive(false);
                return;
            }

            _nowPlayingPill.gameObject.SetActive(true);
            _nowPlayingTxt.text = $"<b>{np.Name}</b> <color=#A6B5C9>— {np.Artist}</color>  <color=#00D3FF><b>[SELECT] JUMP</b></color>";
        }

        private static BandRecord? ResolveMainMenuBand(
            BandRecord? localBand,
            out bool isOnlineGuestBand,
            out HashSet<string> passedGigIds)
        {
            if (YARG.Online.OnlineSessionManager.IsClient && YARG.Online.OnlineSessionManager.ActiveBandSnapshot != null)
            {
                var snap = YARG.Online.OnlineSessionManager.ActiveBandSnapshot;
                isOnlineGuestBand = true;
                passedGigIds = new HashSet<string>(snap.PassedGigIds, StringComparer.OrdinalIgnoreCase);
                return new BandRecord
                {
                    Id = snap.BandId,
                    BandName = snap.BandName,
                    CurrentEra = snap.CurrentEra,
                    TransportTier = snap.TransportTier,
                    TotalFans = snap.TotalFans,
                    ArenaXp = snap.ArenaXp,
                    SessionProXp = snap.SessionProXp,
                    ActiveTourId = snap.ActiveTourId,
                    ActiveTourName = snap.ActiveTourName,
                };
            }

            isOnlineGuestBand = false;
            passedGigIds = localBand != null
                ? AccountContainer.GetPassedGigIds(localBand.Id)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return localBand;
        }

        private void BindOnlinePartyPill(string dot)
        {
            if (_onlinePill == null) return;

            if (YARG.Online.OnlineSessionManager.IsHost)
            {
                _onlinePillBg.color = MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.22f);
                _onlinePillDot.color = MaterialTokens.EmeraldBright;
                _onlinePillTxt.color = MaterialTokens.EmeraldBright;
                _onlinePillTxt.text = $"HOSTING {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}/4 PEERS {dot} PIN {YARG.Online.OnlineSessionManager.SessionPin}";
            }
            else if (YARG.Online.OnlineSessionManager.IsClientConnected)
            {
                _onlinePillBg.color = MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.22f);
                _onlinePillDot.color = MaterialTokens.Cyan;
                _onlinePillTxt.color = MaterialTokens.Cyan;
                _onlinePillTxt.text = $"ONLINE BAND {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}/4 PEERS {dot} {YARG.Online.OnlineSessionManager.HostRttMs} MS";
            }
            else if (YARG.Online.OnlineSessionManager.DiscoveredLanLobbies.Count > 0)
            {
                int n = YARG.Online.OnlineSessionManager.DiscoveredLanLobbies.Count;
                _onlinePillBg.color = MaterialTokens.WithAlpha(MaterialTokens.Sky, 0.22f);
                _onlinePillDot.color = MaterialTokens.Sky;
                _onlinePillTxt.color = MaterialTokens.Sky;
                _onlinePillTxt.text = $"{n} LAN LOBB{(n == 1 ? "Y" : "IES")} FOUND {dot} JOIN";
            }
            else if (YARG.Online.OnlineSessionManager.TryGetClipboardInvite(out _))
            {
                _onlinePillBg.color = MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.22f);
                _onlinePillDot.color = MaterialTokens.Gold;
                _onlinePillTxt.color = MaterialTokens.Gold;
                _onlinePillTxt.text = $"INVITE IN CLIPBOARD {dot} CLICK TO JOIN";
            }
            else
            {
                _onlinePillBg.color = MaterialTokens.BgTonal;
                _onlinePillDot.color = MaterialTokens.Cyan;
                _onlinePillTxt.color = MaterialTokens.Cyan;
                _onlinePillTxt.text = $"ONLINE CO-OP {dot} HOST / JOIN";
            }
        }

        private void OnOnlinePillClicked()
        {
            if (!YARG.Online.OnlineSessionManager.IsOnline &&
                YARG.Online.OnlineSessionManager.DiscoveredLanLobbies.Count == 0 &&
                YARG.Online.OnlineSessionManager.TryGetClipboardInvite(out _))
            {
                if (YARG.Online.OnlineSessionManager.JoinSession(GUIUtility.systemCopyBuffer))
                {
                    MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
                    return;
                }
            }

            MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
        }

        private void BindBandHero(BandRecord? band, IReadOnlyList<TourGigDefinition> catalogGigs, HashSet<string> passedIds, bool isOnlineGuestBand, string dot)
        {
            if (band == null)
            {
                _bandEraTxt.text = "NO BAND YET";
                _bandNameTxt.text = "CREATE YOUR BAND";
                _bandFansSummaryTxt.text = "Select Band Tour to start your Era 1 garage crew.";
                _bandFansBar.Bind(new ProgressBarProps(0f));
                _upNextBox.gameObject.SetActive(false);
                return;
            }

            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            int cleared = catalogGigs.Count(g => passedIds.Contains(g.Id));
            int total = Math.Max(1, catalogGigs.Count);

            string tourPart = !string.IsNullOrWhiteSpace(band.ActiveTourName)
                ? $" {dot} {band.ActiveTourName.ToUpperInvariant()}"
                : string.Empty;
            string hostPrefix = isOnlineGuestBand ? "ONLINE HOST BAND · " : string.Empty;
            _bandEraTxt.text = $"{hostPrefix}ERA {era.EraNumber} {dot} {era.TransportName.ToUpperInvariant()}{tourPart}";
            _bandNameTxt.text = band.BandName;

            string nextTransport = era.EraNumber switch
            {
                1 => "Tour Van",
                2 => "Tour Bus",
                3 => "Private Jet",
                _ => era.TransportName,
            };
            _bandFansSummaryTxt.text = era.IsMaxEra
                ? $"<color=#FFFFFF><b>{band.TotalFans:N0}</b></color> Fans (Max Era) {dot} {cleared} of {total} Gigs Cleared"
                : $"<color=#FFFFFF><b>{band.TotalFans:N0} / {era.NextEraMinFans:N0}</b></color> Fans to Era {era.EraNumber + 1} ({nextTransport}) {dot} {cleared} of {total} Gigs Cleared";

            float ratio = era.IsMaxEra
                ? 1f
                : Mathf.Clamp01((float) (band.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
            _bandFansBar.Bind(new ProgressBarProps(ratio));

            var nextGig = catalogGigs
                .FirstOrDefault(g => !g.IsWager && band.CurrentEra >= g.RequiredEra && !passedIds.Contains(g.Id))
                ?? catalogGigs.FirstOrDefault();

            _upNextBox.gameObject.SetActive(nextGig != null);
            if (nextGig != null)
            {
                _nextGigId = nextGig.Id;
                _nextGigCampaignId = nextGig.CampaignId;
                _upNextKicker.text = $"UP NEXT {dot} {nextGig.CampaignName.ToUpperInvariant()}";
                _upNextTitle.text = nextGig.Name;
                string ft = nextGig.ForgeTokenReward > 0 ? $" & +{nextGig.ForgeTokenReward} Forge Token" : string.Empty;
                _upNextSub.text = $"{nextGig.VenueName} {dot} {nextGig.Slots.Count} Songs {dot} +${nextGig.BonusCash:N0}{ft}";
            }
        }

        private void BindSeatedLineup()
        {
            _seatsRowHost.DestroyChildren();
            var seated = PlayerContainer.Players.Where(p => !p.Profile.IsBot).ToList();
            var remoteSeats = YARG.Online.OnlineSessionManager.IsOnline
                ? YARG.Online.OnlineSessionManager.GetRemoteSeats()
                : new List<YARG.Core.Networking.Protocol.NetSeatDescriptor>();
            var peerMap = YARG.Online.OnlineSessionManager.GetAllPeerSummaries()
                .ToDictionary(p => p.PeerId, p => p);
            Color[] seatAccents = { MaterialTokens.EmeraldMint, MaterialTokens.Gold, MaterialTokens.Cyan, MaterialTokens.SkySoft };

            int totalFilled = seated.Count + remoteSeats.Count;
            for (int i = 0; i < 4; i++)
            {
                if (i < seated.Count)
                {
                    var p = seated[i];
                    var acc = AccountContainer.GetActiveAccount(p.Profile.Id);
                    string name = acc?.DisplayName ?? p.Profile.Name;
                    string inst = p.Profile.CurrentInstrument.ToString();
                    long cash = acc?.CurrencyBalance ?? 0L;
                    Color accCol = seatAccents[i % seatAccents.Length];

                    var seatCard = MaterialLayout.CreatePanel(
                        _seatsRowHost,
                        $"Seat_{i}",
                        MaterialTokens.BgTonal,
                        radius: 12,
                        borderColor: MaterialTokens.WithAlpha(accCol, 0.35f),
                        borderThickness: 1,
                        raycastTarget: true);
                    MaterialLayout.SetLayout(seatCard, width: 100f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(seatCard, spacing: 10f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

                    var col = MaterialLayout.CreateChild(seatCard, "Info");
                    MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddVLayout(col, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                    var nm = MaterialLayout.CreateText(col, name, 18f, MaterialTokens.TextBright, FontWeight.Heavy);
                    MaterialLayout.SetLayout(nm, height: 22f, flexW: 1f, flexH: 0f);

                    var ins = MaterialLayout.CreateText(col, inst, 13.5f, accCol, FontWeight.SemiBold);
                    MaterialLayout.SetLayout(ins, height: 18f, flexW: 1f, flexH: 0f);

                    var cashTxt = MaterialLayout.CreateText(seatCard, $"${cash:N0}", 17f, MaterialTokens.EmeraldBright, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                    MaterialLayout.SetLayout(cashTxt, height: 22f, flexW: 0f, flexH: 0f);

                    MaterialLayout.MakeInteractive(seatCard, ToggleOvershellLineup);
                }
                else if (i < totalFilled)
                {
                    var rs = remoteSeats[i - seated.Count];
                    bool isHostSeat = rs.OwnerPeerId == YARG.Core.Networking.Transport.NetPeerId.Host.Value;
                    Color accCol = isHostSeat ? MaterialTokens.Gold : MaterialTokens.Cyan;
                    peerMap.TryGetValue(rs.OwnerPeerId, out var peerInfo);
                    string rttTag = isHostSeat
                        ? "HOST"
                        : peerInfo != null && peerInfo.RttMs > 0
                            ? $"{peerInfo.RttMs}ms"
                            : "ONLINE";

                    var seatCard = MaterialLayout.CreatePanel(
                        _seatsRowHost,
                        $"OnlineSeat_{rs.SeatId}",
                        MaterialTokens.WithAlpha(MaterialTokens.BgElevated, 0.92f),
                        radius: 12,
                        borderColor: MaterialTokens.WithAlpha(accCol, 0.55f),
                        borderThickness: 1,
                        raycastTarget: true);
                    MaterialLayout.SetLayout(seatCard, width: 100f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(seatCard, spacing: 10f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

                    var col = MaterialLayout.CreateChild(seatCard, "Info");
                    MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddVLayout(col, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                    var nm = MaterialLayout.CreateText(col, rs.DisplayName, 17.5f, MaterialTokens.TextBright, FontWeight.Heavy);
                    MaterialLayout.SetLayout(nm, height: 22f, flexW: 1f, flexH: 0f);

                    var ins = MaterialLayout.CreateText(col, $"{rs.Instrument} · {rs.Difficulty}", 13f, accCol, FontWeight.SemiBold);
                    MaterialLayout.SetLayout(ins, height: 18f, flexW: 1f, flexH: 0f);

                    var tagTxt = MaterialLayout.CreateText(seatCard, rttTag, 14f, accCol, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                    MaterialLayout.SetLayout(tagTxt, height: 20f, flexW: 0f, flexH: 0f);

                    MaterialLayout.MakeInteractive(seatCard, () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby));
                }
                else
                {
                    var emptyCard = MaterialLayout.CreatePanel(
                        _seatsRowHost,
                        $"EmptySeat_{i}",
                        MaterialTokens.WithAlpha(MaterialTokens.BgTonal, 0.45f),
                        radius: 12,
                        borderColor: MaterialTokens.Hairline,
                        borderThickness: 1,
                        raycastTarget: true);
                    MaterialLayout.SetLayout(emptyCard, width: 100f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(emptyCard, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

                    string prompt = i == 0 && totalFilled == 0
                        ? "Seat 1 · Press [START] or Click to Join"
                        : YARG.Online.OnlineSessionManager.IsOnline
                            ? $"Open Seat {i + 1} · Local or Online Friend"
                            : $"Open Seat {i + 1} · Drop-In or Online Co-Op";
                    var txt = MaterialLayout.CreateText(emptyCard, prompt, 13.5f, MaterialTokens.TextMuted, FontWeight.SemiBold);
                    MaterialLayout.SetLayout(txt, height: 20f, flexW: 1f, flexH: 0f);

                    MaterialLayout.MakeInteractive(emptyCard, ToggleOvershellLineup);
                }
            }
        }

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta) => _navSpine.MoveFocus(delta);
        protected override void OnFretGreen() => _navSpine.ConfirmFocused();
        protected override void OnFretRed() => ConfirmExit();

        private void ConfirmExit()
        {
            if (DialogManager.Instance == null)
            {
                Exit();
                return;
            }

            if (DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var btn = YARG.Settings.Metadata.PresetSubTab.ShowCompactConfirmation(
                "Exit FretShift?",
                "Are you sure you want to exit the game?",
                "Menu.Common.Confirm",
                YARG.Menu.Data.MenuData.Colors.CancelButton,
                () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    Exit();
                },
                cancelColor: YARG.Menu.Data.MenuData.Colors.BrightButton);

            if (btn != null && btn.Text != null)
            {
                btn.Text.text = "Exit";
            }
        }
        protected override void OnFretYellow() => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
        protected override void OnFretBlue() => ToggleOvershellLineup();
        protected override void OnFretOrange() => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop);
        protected override void OnFretSelect() => CurrentlyPlaying();

        private void OnNavItemConfirmed(int index)
        {
            switch (_navSpine.FocusedId)
            {
                case "tour":
                    if (YARG.Online.OnlineSessionManager.IsClient)
                    {
                        MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                    }
                    else
                    {
                        var band = CouchSessionService.GetActiveBand();
                        MenuManager.Instance.OpenOrFocusMenu(band != null ? MenuManager.Menu.TourHub : MenuManager.Menu.BandSelect);
                    }
                    break;
                case "online_coop":
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
                    break;
                case "quickplay":
                    QuickPlay();
                    break;
                case "practice_modes":
                    GameModes();
                    break;
                case "accounts_shop":
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.AccountHub);
                    break;
                case "profiles":
                    Profiles();
                    break;
                case "settings":
                    Settings();
                    break;
            }
        }

        private void ToggleOvershellLineup()
        {
            var overshell = MenuManager.Instance?.Overshell;
            if (overshell == null) return;
            if (overshell.IsEverywhere)
            {
                overshell.CloseStrip();
            }
            else
            {
                overshell.OpenMenuStrip();
            }
        }

        // Public API preserved for compatibility
        public void CurrentlyPlaying()
        {
            if (MusicPlayer.NowPlaying == null) return;
            MusicLibraryMenu.RequestGoToCurrentlyPlaying(MusicPlayer.NowPlaying);
            QuickPlay();
        }

        public void QuickPlay()
        {
            var menu = MenuManager.Instance.PushMenu(MenuManager.Menu.MusicLibrary, false);
            MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
            menu.gameObject.SetActive(true);
        }

        public void GameModes() => MenuManager.Instance.PushMenu(MenuManager.Menu.GameModes);
        public void Profiles() => MenuManager.Instance.PushMenu(MenuManager.Menu.ProfileList);
        public void Content() => MenuManager.Instance.PushMenu(MenuManager.Menu.Content);
        public void Credits() => MenuManager.Instance.PushMenu(MenuManager.Menu.Credits);

        public void Settings()
        {
            if (SettingsMenu.Instance != null)
            {
                SettingsMenu.Instance.gameObject.SetActive(true);
            }
        }

        public void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void OpenDiscord() => Application.OpenURL("https://discord.gg/sqpu4R552r");
        public void OpenTwitter() => Application.OpenURL("https://twitter.com/YARGGame");
        public void OpenGithub() => Application.OpenURL("https://github.com/Ty-lerCox/FretShift");
    }
}
