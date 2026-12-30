#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Networking.Discovery;
using YARG.Helpers.Extensions;
using YARG.Menu;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Song;
using YARG.UI.Material10Ft;

namespace YARG.Online.UI
{
    /// <summary>
    /// FretShift AAA UI v3 Screens V3-08A &amp; V3-08B ("Online Band Room"):
    /// Two-state guided living-room multiplayer experience:
    /// - Step 1 of 2 (V3-08A Waiting for Friends): Giant Copy Invite Link hero action, 1-click LAN / Join Friend switch,
    ///   and 2x2 Band Stage with inviting open seat silhouettes.
    /// - Step 2 of 2 (V3-08B Band Ready): Unmistakable Start Band Tour + Browse Quickplay actions, shared song count,
    ///   and 4 connected member cards.
    /// - Progressive-disclosure Session Options drawer (Blue Fret) keeping advanced highways/5ms live audio/pause rules clean.
    /// </summary>
    public sealed class OnlineLobbyMenu : MaterialScreenBase
    {
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private RectTransform _topModeHost = null!;

        // Left Guided Action Column
        private BadgePill _stepPill = null!;
        private TextMeshProUGUI _heroHeading = null!;
        private TextMeshProUGUI _heroCopy = null!;
        private StrumSpineList _actionSpine = null!;

        // Direct Join Sub-Card (shown when Join Friend tab is active while offline)
        private GameObject _joinPanelRoot = null!;
        private TMP_InputField _addressInput = null!;
        private TMP_InputField _pinInput = null!;

        // Right Band Stage Column
        private TextMeshProUGUI _bandBannerName = null!;
        private TextMeshProUGUI _bandBannerSub = null!;
        private TextMeshProUGUI _bandSharedSongsVal = null!;
        private TextMeshProUGUI _bandSharedSongsSub = null!;
        private RectTransform _seatsGridHost = null!;
        private TextMeshProUGUI _reassureLeftTxt = null!;
        private TextMeshProUGUI _reassureRightTxt = null!;

        // Progressive-Disclosure Session Options Drawer (Blue Fret)
        private GameObject _optionsModalBackdrop = null!;
        private StrumSpineList _optionsSpine = null!;
        private readonly List<Action> _optionsActions = new();

        private readonly List<(string Id, Action Handler)> _spineActions = new();
        private bool _joinModeTab;
        private bool _optionsDrawerOpen;

#if UNITY_EDITOR || YARG_DEV_BUILD
        private int _qaPreviewState; // 0 = live, 1 = V3-08A waiting preview, 2 = V3-08B 4P ready preview
        public void CaptureSetSimulatedPreviewMode(int mode)
        {
            _qaPreviewState = mode;
            _optionsDrawerOpen = false;
            _joinModeTab = false;
            if (isActiveAndEnabled) RefreshScreen();
        }
#endif

        protected override int SortingOrder => 112;
        protected override MenuManager.Menu? AutoConfigureMenuType => MenuManager.Menu.OnlineLobby;
        protected override bool UseV3Native1080pCanvas => true;

        protected override void OnScreenOpened()
        {
            _optionsDrawerOpen = false;
            OnlineSessionManager.RefreshLocalEndpoints();
            OnlineSessionManager.SetLocalActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity.InLobby);
            if (!OnlineSessionManager.IsOnline)
            {
                OnlineSessionManager.StartLanDiscovery();
            }

            OnlineSessionManager.SessionStateChanged += MarkDirty;
        }

        protected override void OnScreenClosed()
        {
            OnlineSessionManager.SessionStateChanged -= MarkDirty;
            if (!OnlineSessionManager.IsOnline)
            {
                OnlineSessionManager.StopLanDiscovery();
            }
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 84f,
                ShowSubBar = false,
                FooterHeight = 58f,
                HorizontalPadding = 68f,
                BackdropTexture = V3AssetCache.GetOnlineStageBackdrop(),
                BackdropAlpha = 0.28f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.06f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 68);
            _header.Mount(_shell.TopBarSlot);

            // Overlay connected Host Room / Join Friend switch on top-right of TopBarSlot
            _topModeHost = MaterialLayout.CreateChild(_shell.TopBarSlot, "TopModeSwitchHost");
            _topModeHost.anchorMin = new Vector2(1f, 0.5f);
            _topModeHost.anchorMax = new Vector2(1f, 0.5f);
            _topModeHost.pivot = new Vector2(1f, 0.5f);
            _topModeHost.anchoredPosition = new Vector2(-68f, 0f);
            MaterialLayout.SetLayout(_topModeHost, ignoreLayout: true);
            MaterialLayout.AddHLayout(_topModeHost, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);
            var topModeFitter = _topModeHost.gameObject.AddComponent<ContentSizeFitter>();
            topModeFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            topModeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Main 2-Column Split (560px Left Guided Action Column | Right 2x2 Band Stage)
            var mainSplit = MaterialLayout.CreateChild(_shell.BodySlot, "OnlineMainSplit");
            MaterialLayout.SetLayout(mainSplit, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(
                mainSplit,
                spacing: 42f,
                padding: new RectOffset(68, 68, 12, 18),
                align: TextAnchor.MiddleLeft,
                expandWidth: false,
                expandHeight: true);

            BuildLeftActionColumn(mainSplit);
            BuildRightBandStage(mainSplit);
            BuildSessionOptionsDrawer(host);
        }

        private void BuildLeftActionColumn(RectTransform parent)
        {
            var left = MaterialLayout.CreateChild(parent, "LeftActionCol");
            MaterialLayout.SetLayout(left, width: 560f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(left, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _stepPill = new BadgePill(fontSize: 13.5f, padX: 16, padY: 7, radius: MaterialTokens.RadiusFullPill, weight: FontWeight.Bold);
            _stepPill.Mount(left);

            _heroHeading = MaterialLayout.CreateDisplayText(left, "Your Room Is Open", 50f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_heroHeading, height: MaterialLayout.SafeLineHeight(50f), flexW: 1f, flexH: 0f);

            _heroCopy = MaterialLayout.CreateText(
                left,
                "Copy your invite link and send it in Discord or Steam. As soon as your friends click or paste it, they appear right on stage.",
                17.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                wrap: true);
            MaterialLayout.SetLayout(_heroCopy, flexW: 1f, flexH: 0f, minH: 48f);

            // Optional Direct Join Input Card (shown only when Join a Friend mode is selected while offline)
            var joinWell = MaterialLayout.CreateSdfSurface(
                left,
                "DirectJoinPanel",
                MaterialTokens.SurfaceContainerLow,
                radius: 26f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(joinWell, height: 118f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(joinWell, spacing: 10f, padding: new RectOffset(20, 20, 16, 16), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _joinPanelRoot = joinWell.gameObject;

            var joinLabel = MaterialLayout.CreateText(joinWell, "Join by Invite Link, Tailscale IP, or LAN IP", 13.5f, MaterialTokens.Primary, FontWeight.Bold);
            MaterialLayout.SetLayout(joinLabel, height: 18f, flexW: 1f, flexH: 0f);

            var inputRow = MaterialLayout.CreateChild(joinWell, "JoinInputRow");
            MaterialLayout.SetLayout(inputRow, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(inputRow, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _addressInput = CreateStyledInputField(inputRow, "fretshift://... or 100.x.y.z:27777", flexW: 1f);
            _pinInput = CreateStyledInputField(inputRow, "PIN", width: 112f, flexW: 0f);

            var connectBtn = new FretActionButton(height: 48f, fontSize: 16.5f, padX: 22, expandWidth: false);
            connectBtn.Mount(inputRow);
            connectBtn.Bind(new FretActionButtonProps("Connect", FretButtonVariant.PrimaryCyan, null, TryConnectFromInputs));

            _actionSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = true,
                RowHeight = 82f,
                FocusedRowHeight = 96f,
                Spacing = 11f,
                TitleFontSize = 22f,
                FocusedTitleFontSize = 26f,
                SubtitleFontSize = 14f,
                RowRadius = 26,
                FocusedRowRadius = 30,
                RowPadX = 24,
                ShowFocusGoldArrowCta = true,
            });
            _actionSpine.Mount(left);
            _actionSpine.ItemConfirmed += OnSpineConfirmed;
        }

        private void BuildRightBandStage(RectTransform parent)
        {
            var right = MaterialLayout.CreateChild(parent, "RightBandStageCol");
            MaterialLayout.SetLayout(right, flexW: 1f, flexH: 1f, minW: 520f, minH: 0f);
            MaterialLayout.AddVLayout(right, spacing: 16f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 1. Host Band Header Strip
            var bandStrip = MaterialLayout.CreateSdfSurface(right, "HostBandStrip", MaterialTokens.SurfaceContainerLow, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(bandStrip, height: 88f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(bandStrip, spacing: 16f, padding: new RectOffset(26, 26, 16, 16), align: TextAnchor.MiddleLeft);

            var iconBox = MaterialLayout.CreateSdfSurface(bandStrip, "BandIcon", MaterialTokens.PrimaryContainer, radius: 16f).rectTransform;
            MaterialLayout.SetLayout(iconBox, width: 52f, height: 52f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(iconBox, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(iconBox, "stadium", 26f, MaterialTokens.Primary);

            var bandTextCol = MaterialLayout.CreateChild(bandStrip, "BandTextCol");
            MaterialLayout.SetLayout(bandTextCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(bandTextCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _bandBannerName = MaterialLayout.CreateDisplayText(bandTextCol, "Band Stage", 26f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_bandBannerName, height: MaterialLayout.SafeLineHeight(26f), flexW: 1f, flexH: 0f);

            _bandBannerSub = MaterialLayout.CreateText(bandTextCol, string.Empty, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_bandBannerSub, height: 20f, flexW: 1f, flexH: 0f);

            var bandMetaCol = MaterialLayout.CreateChild(bandStrip, "BandMetaCol");
            MaterialLayout.SetLayout(bandMetaCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(bandMetaCol, spacing: 2f, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

            _bandSharedSongsVal = MaterialLayout.CreateDisplayText(bandMetaCol, string.Empty, 21f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_bandSharedSongsVal, height: 26f, flexW: 0f, flexH: 0f);

            _bandSharedSongsSub = MaterialLayout.CreateText(bandMetaCol, string.Empty, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_bandSharedSongsSub, height: 18f, flexW: 0f, flexH: 0f);

            // 2. 2x2 Bandmate & Open Seat Grid
            _seatsGridHost = MaterialLayout.CreateChild(right, "Seats2x2Grid");
            MaterialLayout.SetLayout(_seatsGridHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_seatsGridHost, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            // 3. Bottom Reassurance Bar
            var reassure = MaterialLayout.CreateSdfSurface(right, "ReassureBar", MaterialTokens.SurfaceContainerLow, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(reassure, height: 54f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(reassure, spacing: 12f, padding: new RectOffset(24, 24, 0, 0), align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(reassure, "check_circle", 20f, MaterialTokens.StageSage);
            _reassureLeftTxt = MaterialLayout.CreateText(
                reassure,
                "<b>Ready to connect:</b> Friends automatically sync your shared song list once they join.",
                14.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium);
            MaterialLayout.SetLayout(_reassureLeftTxt, height: 22f, flexW: 1f, flexH: 0f);

            _reassureRightTxt = MaterialLayout.CreateText(
                reassure,
                $"Direct UDP {NetworkEndpointDetector.DEFAULT_ONLINE_PORT} · LAN 27778",
                14f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.SemiBold,
                TextAlignmentOptions.MidlineRight,
                allowOverflow: true);
            MaterialLayout.SetLayout(_reassureRightTxt, height: 22f, flexW: 0f, flexH: 0f);
        }

        private CanvasGroup? _optionsBackdropGroup;
        private RectTransform? _optionsCardRt;
        private CanvasGroup? _optionsCardGroup;

        private void BuildSessionOptionsDrawer(RectTransform canvasHost)
        {
            var backdrop = MaterialLayout.CreateSdfSurface(
                canvasHost,
                "SessionOptionsBackdrop",
                MaterialTokens.Hex("#0F0E10", 0.78f),
                radius: 0f,
                raycastTarget: true).rectTransform;
            MaterialLayout.Stretch(backdrop);
            MaterialLayout.SetLayout(backdrop, ignoreLayout: true);
            MaterialLayout.MakeInteractive(backdrop, CloseOptionsDrawer, tactileFeedback: false);
            _optionsModalBackdrop = backdrop.gameObject;
            _optionsBackdropGroup = backdrop.gameObject.AddComponent<CanvasGroup>();

            var card = MaterialLayout.CreateSdfSurface(
                backdrop,
                "SessionOptionsSheet",
                MaterialTokens.GlassModalLow,
                radius: 36f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1.5f,
                shadowSoftness: 40f,
                shadowOffsetY: -18f,
                shadowAlpha: 0.65f,
                raycastTarget: true).rectTransform;
            _optionsCardRt = card;
            _optionsCardGroup = card.gameObject.AddComponent<CanvasGroup>();
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(780f, 560f);
            MaterialLayout.AddVLayout(card, spacing: 16f, padding: new RectOffset(36, 36, 32, 32), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var top = MaterialLayout.CreateChild(card, "DrawerTop");
            MaterialLayout.SetLayout(top, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 14f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(top, "tune", 26f, MaterialTokens.Primary);
            var title = MaterialLayout.CreateDisplayText(top, "Online Session Options", 30f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(title, height: 38f, flexW: 1f, flexH: 0f);

            var closeBtn = new FretActionButton(height: 44f, fontSize: 15.5f, padX: 22);
            closeBtn.Mount(top);
            closeBtn.Bind(new FretActionButtonProps("Done", FretButtonVariant.SecondaryTonal, null, CloseOptionsDrawer));

            var sub = MaterialLayout.CreateText(
                card,
                "Configure live bandmate highways, 5 ms UDP Real Guitar / Vocal Mic audio streaming, and pause rules.",
                15f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                wrap: true);
            MaterialLayout.SetLayout(sub, height: 24f, flexW: 1f, flexH: 0f);

            _optionsSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = false,
                RowHeight = 76f,
                FocusedRowHeight = 84f,
                Spacing = 10f,
                TitleFontSize = 20f,
                FocusedTitleFontSize = 22f,
                SubtitleFontSize = 13.5f,
                RowRadius = 22,
                FocusedRowRadius = 26,
                RowPadX = 22,
            });
            _optionsSpine.Mount(card);
            _optionsSpine.ItemConfirmed += idx =>
            {
                if (idx >= 0 && idx < _optionsActions.Count)
                {
                    _optionsActions[idx]?.Invoke();
                }
            };

            _optionsModalBackdrop.SetActive(false);
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            bool isOnline = OnlineSessionManager.IsOnline;
            bool isHost = OnlineSessionManager.IsHost;
            int peerCount = OnlineSessionManager.ConnectedPeerCount;

#if UNITY_EDITOR || YARG_DEV_BUILD
            if (_qaPreviewState == 1)
            {
                isOnline = true;
                isHost = true;
                peerCount = 1;
            }
            else if (_qaPreviewState == 2)
            {
                isOnline = true;
                isHost = true;
                peerCount = 4;
            }
#endif

            bool bandReadyState = isOnline && (!isHost || peerCount > 1);

            string subTitle = bandReadyState
                ? $"{Math.Max(2, peerCount)} Bandmates Connected {dot} Ready to Play"
                : _joinModeTab && !isOnline
                    ? $"Join a Friend {dot} Paste Invite Link or Pick Nearby LAN Room"
                    : $"Waiting Room {dot} Share Invite Link Before Friends Arrive";

            _header.Bind(new TopHeaderProps
            {
                Title = "Online Band Room",
                TitleFontSize = 36f,
                LeftSubtitle = subTitle,
                OnBackClick = () => MenuManager.Instance?.PopMenu(),
            });

            BindTopModeOrLiveStatus(isOnline, isHost, bandReadyState, dot);
            RebuildLeftGuidedColumn(isOnline, isHost, bandReadyState, dot);
            RebuildRightBandStage(isOnline, isHost, bandReadyState, dot);
            if (_optionsDrawerOpen)
            {
                RebuildSessionOptionsRows();
            }
            BindFooter(isOnline, isHost, bandReadyState);
        }

        private void BindTopModeOrLiveStatus(bool isOnline, bool isHost, bool bandReadyState, string dot)
        {
            _topModeHost.DestroyChildren();

            if (bandReadyState)
            {
                string pillTxt = isHost
                    ? $"Room Active {dot} Direct UDP {OnlineSessionManager.HostedPort}"
                    : $"Connected {dot} {OnlineSessionManager.HostRttMs} ms Ping";
                var pill = MaterialLayout.CreateSdfPill(_topModeHost, "LiveRoomPill", MaterialTokens.TertiaryContainer).rectTransform;
                MaterialLayout.SetLayout(pill, height: 46f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(pill, spacing: 10f, padding: new RectOffset(22, 22, 0, 0), align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateStatusDot(pill, MaterialTokens.StageSage, size: 10f);
                var t = MaterialLayout.CreateText(pill, pillTxt, 15f, MaterialTokens.StageSage, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(t, height: 22f, flexW: 0f, flexH: 0f);
                return;
            }

            int lanCount = OnlineSessionManager.DiscoveredLanLobbies.Count;
            string joinLbl = lanCount > 0 ? $"Join a Friend ({lanCount} LAN)" : "Join a Friend";
            MaterialLayout.CreateConnectedButtonGroup(
                _topModeHost,
                "HostJoinSwitch",
                new[]
                {
                    new ConnectedButtonItem("host", "Host Room", () =>
                    {
                        _joinModeTab = false;
                        MarkDirty();
                    }),
                    new ConnectedButtonItem("join", joinLbl, () =>
                    {
                        _joinModeTab = true;
                        if (OnlineSessionManager.IsHost && OnlineSessionManager.ConnectedPeerCount <= 1)
                        {
                            OnlineSessionManager.LeaveSession();
                        }
                        MarkDirty();
                    }),
                },
                activeId: _joinModeTab && !isOnline ? "join" : "host",
                height: 46f,
                fontSize: 15f,
                padX: 24);
        }

        private void RebuildLeftGuidedColumn(bool isOnline, bool isHost, bool bandReadyState, string dot)
        {
            int prevFocus = _actionSpine.FocusedIndex;
            var rows = new List<SpineRowProps>();
            _spineActions.Clear();

            void AddRow(string id, string icon, string title, string sub, string? cue, Color cueCol, Action onConfirm)
            {
                _spineActions.Add((id, onConfirm));
                rows.Add(new SpineRowProps
                {
                    Id = id,
                    IconName = icon,
                    Title = title,
                    Subtitle = sub,
                    RightCueText = cue,
                    RightCueColor = cueCol,
                });
            }

            bool showJoinInputs = !isOnline && _joinModeTab;
            _joinPanelRoot.SetActive(showJoinInputs);

            string optionsSummary = BuildCompactOptionsSummary(dot);

            if (bandReadyState)
            {
                // STEP 2 OF 2: EVERYONE IS HERE (V3-08B)
                _stepPill.Bind(new BadgePillProps($"Step 2 of 2 {dot} Everyone Is Here", MaterialTokens.TertiaryContainer, MaterialTokens.StageSage));
                _heroHeading.text = isHost ? "Pick Where to Play" : "Ready on Stage";
                _heroCopy.text = isHost
                    ? "Your bandmates are connected. Launch your shared Band Tour or jump straight into any song in Quickplay."
                    : "Connected to the Host's Band Room. Browse shared songs, check your Gear Shop unlocks, or toggle Ready.";

                var activeBand = CouchSessionService.GetActiveBand();
                var snap = OnlineSessionManager.ActiveBandSnapshot;
                string bandName = snap?.BandName ?? activeBand?.BandName ?? "Active Band";
                int bandEra = snap?.CurrentEra ?? activeBand?.CurrentEra ?? 1;

                if (isHost)
                {
                    AddRow("enter_tour", "stadium", "Start Band Tour", $"{bandName} {dot} Era {bandEra} {dot} Shared Setlist", "Tour", MaterialTokens.Primary,
                        () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.TourHub));
                    AddRow("enter_qp", "library_music", "Browse Quickplay", $"{SongContainer.Count:N0} songs indexed with shared ownership badges", "Play", MaterialTokens.StageSage, () =>
                    {
                        MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
                        MenuManager.Instance?.PushMenu(MenuManager.Menu.MusicLibrary);
                    });
                    AddRow("options", "tune", "Session Options", optionsSummary, "Blue", MaterialTokens.OnSurfaceVariant, OpenOptionsDrawer);
                    AddRow("copy_invite", "copy", "Copy Invite Link", GetDisplayInviteString(), "Copy", MaterialTokens.Primary, CopyorHostAndCopyInvite);
                    AddRow("stop_host", "back", "Close Room", "Disconnect peers and return to offline play", "Leave", MaterialTokens.ErrorWarmCrimson, () => OnlineSessionManager.LeaveSession());
                }
                else
                {
                    AddRow("view_tour", "stadium", "View Host Band Tour", $"{bandName} {dot} Era {bandEra} progress replicated live", "Tour", MaterialTokens.Primary,
                        () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.TourHub));
                    AddRow("browse_qp", "library_music", "Browse & Suggest Songs", "View shared library and suggest tracks to the Host", "Suggest", MaterialTokens.StageSage, () =>
                    {
                        MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
                        MenuManager.Instance?.PushMenu(MenuManager.Menu.MusicLibrary);
                    });
                    AddRow("toggle_ready", "check_circle",
                        OnlineSessionManager.LocalReady ? "Your Status: Ready" : "Your Status: Waiting",
                        "Toggle ready status visible on every bandmate's screen",
                        OnlineSessionManager.LocalReady ? "Ready" : "Wait",
                        OnlineSessionManager.LocalReady ? MaterialTokens.StageSage : MaterialTokens.Primary,
                        () => OnlineSessionManager.ToggleLocalReady());
                    AddRow("open_shop", "storefront", "Gear Shop (Host Era)", "Shop with your personal wallet + Host Band Era unlocks", "Shop", MaterialTokens.Primary,
                        () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.GearShop));

                    if (snap != null && snap.ActiveGigIsWager && snap.ActiveGigWagerBuyIn > 0)
                    {
                        bool optedIn = OnlineSessionManager.Client?.OptedIntoGuestWager ?? false;
                        AddRow("wager_opt", "casino",
                            optedIn ? "Wager Stakes: Matched (100%)" : "Wager Stakes: Session Cut (25%)",
                            optedIn ? "Click to refund buy-in and play risk-free" : $"Match ${snap.ActiveGigWagerBuyIn:N0} buy-in for full payout",
                            optedIn ? "100%" : "25%",
                            MaterialTokens.Primary,
                            () =>
                            {
                                OnlineSessionManager.TryToggleGuestWagerMatch(!optedIn, out string msg);
                                if (!string.IsNullOrEmpty(msg)) ToastManager.ToastInformation(msg);
                                MarkDirty();
                            });
                    }

                    AddRow("options", "tune", "Session Options", optionsSummary, "Blue", MaterialTokens.OnSurfaceVariant, OpenOptionsDrawer);
                    AddRow("disconnect", "back", "Leave Band Room", "Disconnect cleanly (personal accounts.db stays safe)", "Leave", MaterialTokens.ErrorWarmCrimson, () => OnlineSessionManager.LeaveSession());
                }
            }
            else if (showJoinInputs)
            {
                // JOIN A FRIEND VIEW
                _stepPill.Bind(new BadgePillProps($"Join a Friend {dot} Direct UDP", MaterialTokens.PrimaryContainer, MaterialTokens.OnPrimaryContainer));
                _heroHeading.text = "Join Your Band";
                _heroCopy.text = "Paste a friend's fretshift:// invite link from Discord or Steam, or click any discovered LAN room below.";

                AddRow("paste_join", "copy", "Paste Invite & Join", "Auto-connect from clipboard invite link or Tailscale IP", "1-Click", MaterialTokens.StageSage, PasteAndJoinFromClipboard);

                foreach (var beacon in OnlineSessionManager.DiscoveredLanLobbies)
                {
                    var b = beacon;
                    AddRow($"lan_{b.EndPointAddress}_{b.HostPort}", "wifi_tethering",
                        $"LAN Room: {b.BandName}",
                        $"Host: {b.HostName} {dot} Era {b.EraNumber} {dot} {b.CurrentPeers}/{b.MaxPeers} Seated",
                        "1-Click Join",
                        MaterialTokens.StageSage,
                        () =>
                        {
                            _addressInput.text = $"{b.EndPointAddress}:{b.HostPort}";
                            if (!b.RequiresPin) OnlineSessionManager.JoinSession(_addressInput.text, string.Empty);
                            else ToastManager.ToastInformation($"Filled LAN host {b.EndPointAddress}:{b.HostPort} - enter PIN and click Connect.");
                        });
                }

                foreach (var saved in OnlineSessionManager.SavedHosts)
                {
                    var s = saved;
                    AddRow($"friend_{s.EndpointKey}", "groups",
                        $"Recent: {s.BandName}",
                        $"Host: {s.HostName} {dot} {s.EndpointKey}",
                        "Rejoin",
                        MaterialTokens.Primary,
                        () =>
                        {
                            _addressInput.text = s.EndpointKey;
                            if (!string.IsNullOrEmpty(s.LastPin)) _pinInput.text = s.LastPin;
                            OnlineSessionManager.JoinSession(s.EndpointKey, string.IsNullOrEmpty(_pinInput.text) ? s.LastPin : _pinInput.text);
                        });
                }

                AddRow("options", "tune", "Session Options", optionsSummary, "Blue", MaterialTokens.OnSurfaceVariant, OpenOptionsDrawer);
            }
            else
            {
                // STEP 1 OF 2: WAITING FOR FRIENDS (V3-08A)
                _stepPill.Bind(new BadgePillProps($"Step 1 of 2 {dot} Invite Your Band", MaterialTokens.PrimaryContainer, MaterialTokens.OnPrimaryContainer));
                _heroHeading.text = isOnline ? "Your Room Is Open" : "Open Your Band Room";
                _heroCopy.text = "Copy your invite link and send it in Discord or Steam. As soon as your friends click or paste it, they appear right on stage.";

                string inviteSub = GetDisplayInviteString();
                AddRow("copy_or_host", "copy",
                    isOnline ? "Copy Invite Link" : "Open Room & Copy Invite Link",
                    inviteSub,
                    "Copy",
                    MaterialTokens.Primary,
                    CopyorHostAndCopyInvite);

                if (OnlineSessionManager.DiscoveredLanLobbies.Count > 0 && !isOnline)
                {
                    var b = OnlineSessionManager.DiscoveredLanLobbies[0];
                    AddRow("lan_quick", "wifi_tethering",
                        "Join a Nearby LAN Room",
                        $"{b.HostName}'s Room ({b.BandName}) {dot} {b.CurrentPeers} of {b.MaxPeers} seated",
                        "1-Click Join",
                        MaterialTokens.StageSage,
                        () =>
                        {
                            _addressInput.text = $"{b.EndPointAddress}:{b.HostPort}";
                            if (!b.RequiresPin) OnlineSessionManager.JoinSession(_addressInput.text, string.Empty);
                            else
                            {
                                _joinModeTab = true;
                                MarkDirty();
                            }
                        });
                }
                else if (!isOnline)
                {
                    AddRow("switch_join", "groups",
                        "Join a Friend's Room",
                        "Paste a fretshift:// invite link or connect over Tailscale / LAN",
                        "Join",
                        MaterialTokens.StageSage,
                        () =>
                        {
                            _joinModeTab = true;
                            MarkDirty();
                        });
                }
                else
                {
                    AddRow("enter_qp_wait", "library_music",
                        "Browse Songs While Waiting",
                        $"{SongContainer.Count:N0} local tracks ready on stage",
                        "Browse",
                        MaterialTokens.Primary,
                        () =>
                        {
                            MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
                            MenuManager.Instance?.PushMenu(MenuManager.Menu.MusicLibrary);
                        });
                }

                AddRow("options", "tune", "Session Options", optionsSummary, "Blue", MaterialTokens.OnSurfaceVariant, OpenOptionsDrawer);

                if (isOnline)
                {
                    AddRow("close_wait_room", "back", "Close Room", "Stop hosting UDP 27777 and return to offline play", "Close", MaterialTokens.ErrorWarmCrimson, () => OnlineSessionManager.LeaveSession());
                }
            }

            _actionSpine.Bind(rows);
            _actionSpine.SetFocusedIndex(Mathf.Clamp(prevFocus, 0, Math.Max(0, rows.Count - 1)), notify: false, scrollToFocused: false);
        }

        private void RebuildRightBandStage(bool isOnline, bool isHost, bool bandReadyState, string dot)
        {
            var snap = OnlineSessionManager.ActiveBandSnapshot;
            var localBand = CouchSessionService.GetActiveBand();
            string bandName = snap?.BandName ?? localBand?.BandName ?? "Midnight Static";
            int era = snap?.CurrentEra ?? localBand?.CurrentEra ?? 1;
            long fans = snap?.TotalFans ?? localBand?.TotalFans ?? 0;

            _bandBannerName.text = bandReadyState ? bandName : $"Band Stage {dot} {bandName}";
            _bandBannerSub.text = bandReadyState
                ? $"Host Band Progress Shared {dot} Era {era} {dot} {fans:N0} Fans"
                : $"Era {era} {dot} {fans:N0} Fans {dot} Waiting for friends to drop in";

            var seats = BuildStageSeatsList(isOnline);
            int filledCount = Math.Min(4, seats.Count);

            if (bandReadyState)
            {
                _bandSharedSongsVal.text = $"{SongContainer.Count:N0} Songs";
                _bandSharedSongsSub.text = $"Synced across {filledCount} bandmates";
            }
            else
            {
                _bandSharedSongsVal.text = $"{Math.Max(1, filledCount)} of 4 Seated";
                _bandSharedSongsSub.text = isOnline ? "Room open on UDP 27777" : "Ready to host";
            }

            _seatsGridHost.DestroyChildren();

            string[] emptyIcons = { "person", "person", "mic", "sports_esports" };
            string[] emptyHints =
            {
                "Press Start on a controller or open Profiles to take Seat 1.",
                "Share your invite link in Discord or Steam for a friend to drop right in.",
                "Works over Tailscale, Direct IP, or local network with zero setup.",
                "Or press Start on a second guitar or controller on your couch.",
            };

            RectTransform? pairRow = null;
            for (int slot = 0; slot < 4; slot++)
            {
                if (slot % 2 == 0)
                {
                    pairRow = MaterialLayout.CreateChild(_seatsGridHost, $"SeatRow_{slot / 2}");
                    MaterialLayout.SetLayout(pairRow, flexW: 1f, flexH: 1f, minH: 180f);
                    MaterialLayout.AddHLayout(pairRow, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);
                }

                if (slot < seats.Count)
                {
                    var s = seats[slot];
                    MountFilledSeatCard(pairRow!, s);
                }
                else
                {
                    MountOpenSeatCard(pairRow!, slot + 1, emptyIcons[slot], emptyHints[slot]);
                }
            }
        }

        private readonly struct StageSeatViewModel
        {
            public readonly string Name;
            public readonly string RoleLine;
            public readonly string TopPill;
            public readonly bool IsHost;
            public readonly bool IsReady;
            public readonly string FootRight;

            public StageSeatViewModel(string name, string roleLine, string topPill, bool isHost, bool isReady, string footRight)
            {
                Name = name;
                RoleLine = roleLine;
                TopPill = topPill;
                IsHost = isHost;
                IsReady = isReady;
                FootRight = footRight;
            }
        }

        private List<StageSeatViewModel> BuildStageSeatsList(bool isOnline)
        {
            string dot = MaterialTokens.MidDot();
            var list = new List<StageSeatViewModel>(4);

#if UNITY_EDITOR || YARG_DEV_BUILD
            if (_qaPreviewState == 1)
            {
                var localP = PlayerContainer.Players.FirstOrDefault(p => !p.Profile.IsBot);
                string hostName = localP?.Profile.Name ?? CouchSessionService.GetActiveAccount()?.DisplayName ?? "Host Player";
                string hostRole = localP != null ? $"{localP.Profile.CurrentInstrument} {dot} {localP.Profile.CurrentDifficulty}" : $"Real Guitar 22 {dot} Expert";
                list.Add(new StageSeatViewModel(hostName, hostRole, "Room Host", true, true, "Local Host"));
                return list;
            }
            if (_qaPreviewState == 2)
            {
                var localP = PlayerContainer.Players.FirstOrDefault(p => !p.Profile.IsBot);
                string hostName = localP?.Profile.Name ?? CouchSessionService.GetActiveAccount()?.DisplayName ?? "Host Player";
                list.Add(new StageSeatViewModel(hostName, $"Real Guitar 22 {dot} Expert", $"Host {dot} 5ms Live USB", true, true, "Local"));
                list.Add(new StageSeatViewModel("Session Lead", $"5-Fret Lead Guitar {dot} Expert", $"14 ms {dot} Tailscale", false, true, "Remote Highway On"));
                list.Add(new StageSeatViewModel("Studio Vox", $"Vocals {dot} Hard", $"18 ms {dot} 5ms Live Mic", false, true, "Vocal Monitor On"));
                list.Add(new StageSeatViewModel("Backbeat Kit", $"Pro Drums {dot} Expert", $"24 ms {dot} Direct", false, true, "Remote Highway On"));
                return list;
            }
#endif

            var allSeats = OnlineSessionManager.GetAllSeats();
            var peers = OnlineSessionManager.GetAllPeerSummaries();

            if (allSeats.Count > 0)
            {
                foreach (var seat in allSeats.Take(4))
                {
                    bool hostSeat = seat.OwnerPeerId == YARG.Core.Networking.Transport.NetPeerId.Host.Value;
                    var peer = peers.FirstOrDefault(p => p.PeerId == seat.OwnerPeerId);
                    string topTag = hostSeat
                        ? "Room Host"
                        : peer != null
                            ? $"{peer.RttMs} ms"
                            : "Online";
                    string footRight = hostSeat
                        ? "Local Host"
                        : (YARG.Settings.SettingsManager.Settings.ShowRemoteHighways.Value ? "Remote Highway On" : "Telemetry Card");
                    list.Add(new StageSeatViewModel(
                        seat.DisplayName,
                        $"{seat.Instrument} {dot} {seat.Difficulty}",
                        topTag,
                        hostSeat,
                        seat.IsReady || !isOnline,
                        footRight));
                }
                return list;
            }

            foreach (var p in PlayerContainer.Players.Where(pl => !pl.Profile.IsBot).Take(4))
            {
                bool first = list.Count == 0;
                list.Add(new StageSeatViewModel(
                    p.Profile.Name,
                    $"{p.Profile.CurrentInstrument} {dot} {p.Profile.CurrentDifficulty}",
                    first ? "Room Host" : "Couch Seat",
                    first,
                    true,
                    "Local Stage"));
            }

            if (list.Count == 0)
            {
                var acc = CouchSessionService.GetActiveAccount();
                if (acc != null)
                {
                    list.Add(new StageSeatViewModel(
                        acc.DisplayName,
                        $"Press Start to pick instrument",
                        "Room Host",
                        true,
                        true,
                        "Local Host"));
                }
            }

            return list;
        }

        private static void MountFilledSeatCard(RectTransform rowParent, StageSeatViewModel seat)
        {
            var card = MaterialLayout.CreateSdfSurface(
                rowParent,
                $"Seat_{seat.Name}",
                MaterialTokens.SurfaceContainer,
                radius: 30f,
                borderColor: seat.IsHost ? MaterialTokens.PrimarySubtleRing : null,
                borderThickness: seat.IsHost ? 1.5f : 0f,
                shadowSoftness: 20f,
                shadowOffsetY: -8f,
                shadowAlpha: 0.34f).rectTransform;
            MaterialLayout.SetLayout(card, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(card, spacing: 6f, padding: new RectOffset(24, 24, 22, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var top = MaterialLayout.CreateChild(card, "Top");
            MaterialLayout.SetLayout(top, height: 54f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 12f, align: TextAnchor.MiddleLeft);

            var av = MaterialLayout.CreateSdfSurface(
                top,
                "Avatar",
                seat.IsHost ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh,
                radius: 18f).rectTransform;
            MaterialLayout.SetLayout(av, width: 54f, height: 54f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
            string init = !string.IsNullOrWhiteSpace(seat.Name) ? seat.Name.Trim()[..1].ToUpperInvariant() : "P";
            var avTxt = MaterialLayout.CreateDisplayText(
                av,
                init,
                24f,
                seat.IsHost ? MaterialTokens.OnPrimaryContainer : MaterialTokens.OnSurface,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.SetLayout(avTxt, flexW: 1f, flexH: 1f);

            MaterialLayout.CreateSpacer(top, flexW: true);

            var tagPill = new BadgePill(13f, 14, 6, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            tagPill.Mount(top);
            tagPill.Bind(new BadgePillProps(
                seat.TopPill,
                seat.IsHost ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh,
                seat.IsHost ? MaterialTokens.OnPrimaryContainer : MaterialTokens.OnSurfaceVariant));

            var nameTxt = MaterialLayout.CreateDisplayText(card, seat.Name, 28f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(nameTxt, height: MaterialLayout.SafeLineHeight(28f), flexW: 1f, flexH: 0f);

            var roleTxt = MaterialLayout.CreateText(card, seat.RoleLine, 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(roleTxt, height: 22f, flexW: 1f, flexH: 0f);

            MaterialLayout.CreateSpacer(card, flexH: true);
            MaterialLayout.CreateDivider(card, MaterialTokens.OutlineVariant, 1f);

            var foot = MaterialLayout.CreateChild(card, "Foot");
            MaterialLayout.SetLayout(foot, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(foot, spacing: 8f, align: TextAnchor.MiddleLeft);

            Color rdyCol = seat.IsReady ? MaterialTokens.StageSage : MaterialTokens.Primary;
            MaterialLayout.CreateIcon(foot, seat.IsReady ? "check_circle" : "tune", 17f, rdyCol);
            var rdyTxt = MaterialLayout.CreateText(foot, seat.IsReady ? "Ready on Stage" : "Syncing...", 14.5f, rdyCol, FontWeight.SemiBold);
            MaterialLayout.SetLayout(rdyTxt, height: 20f, flexW: 1f, flexH: 0f);

            var rightTxt = MaterialLayout.CreateText(foot, seat.FootRight, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(rightTxt, height: 20f, flexW: 0f, flexH: 0f);
        }

        private static void MountOpenSeatCard(RectTransform rowParent, int seatNum, string iconName, string hintText)
        {
            var card = MaterialLayout.CreateSdfSurface(
                rowParent,
                $"OpenSeat_{seatNum}",
                MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLow, 0.56f),
                radius: 30f,
                borderColor: MaterialTokens.EmptySeatDashedBorder,
                borderThickness: 1.5f).rectTransform;
            MaterialLayout.SetLayout(card, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(card, spacing: 10f, padding: new RectOffset(26, 26, 22, 22), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

            MaterialLayout.CreateSpacer(card, flexH: true);

            var ring = MaterialLayout.CreateSdfPill(card, "EmptyRing", MaterialTokens.SurfaceContainer).rectTransform;
            MaterialLayout.SetLayout(ring, width: 64f, height: 64f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(ring, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(ring, iconName, 28f, MaterialTokens.OnSurfaceVariant);

            var title = MaterialLayout.CreateDisplayText(card, $"Open Seat {seatNum}", 22f, MaterialTokens.WithAlpha(MaterialTokens.OnSurface, 0.88f), FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(title, height: 28f, flexW: 1f, flexH: 0f);

            var hint = MaterialLayout.CreateText(card, hintText, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Regular, TextAlignmentOptions.Center, wrap: true);
            MaterialLayout.SetLayout(hint, flexW: 1f, flexH: 0f, minH: 38f);

            MaterialLayout.CreateSpacer(card, flexH: true);
        }

        private string BuildCompactOptionsSummary(string dot)
        {
            bool showHw = YARG.Settings.SettingsManager.Settings.ShowRemoteHighways.Value;
            bool liveTx = YARG.Settings.SettingsManager.Settings.OnlineLiveAudioBroadcast.Value;
            string pauseRule = OnlineSessionManager.IsHost && OnlineSessionManager.Host != null && OnlineSessionManager.Host.AllowClientPause
                ? "Shared Pause"
                : "Host Pause";
            return $"{(showHw ? "Remote Highways On" : "Compact Cards")} {dot} {(liveTx ? "5ms Live Audio On" : "Studio Stems")} {dot} {pauseRule}";
        }

        private void OpenOptionsDrawer()
        {
            _optionsDrawerOpen = true;
            RebuildSessionOptionsRows();
            _optionsModalBackdrop.transform.SetAsLastSibling();
            _optionsModalBackdrop.SetActive(true);
            MaterialMotion.PlayModalEntrance(_optionsBackdropGroup, _optionsCardRt, _optionsCardGroup);
            BindFooter(OnlineSessionManager.IsOnline, OnlineSessionManager.IsHost, OnlineSessionManager.IsOnline && OnlineSessionManager.ConnectedPeerCount > 1);
        }

        private void CloseOptionsDrawer()
        {
            _optionsDrawerOpen = false;
            _optionsModalBackdrop.SetActive(false);
            MarkDirty();
        }

        private void RebuildSessionOptionsRows()
        {
            int prev = _optionsSpine.FocusedIndex;
            var rows = new List<SpineRowProps>();
            _optionsActions.Clear();

            bool showRemoteHw = YARG.Settings.SettingsManager.Settings.ShowRemoteHighways.Value;
            _optionsActions.Add(() =>
            {
                YARG.Settings.SettingsManager.Settings.ShowRemoteHighways.Value = !showRemoteHw;
                YARG.Settings.SettingsManager.SaveSettings();
                RebuildSessionOptionsRows();
            });
            rows.Add(new SpineRowProps
            {
                Id = "opt_hw",
                Title = $"Show Remote Bandmate Highways: {(showRemoteHw ? "On" : "Off")}",
                Subtitle = showRemoteHw ? "Render live scrolling highways & vocal pitch tracks for online friends" : "Show compact top-right telemetry cards only",
                RightCueText = showRemoteHw ? "On" : "Cards",
                RightCueColor = showRemoteHw ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant,
            });

            bool liveTx = YARG.Settings.SettingsManager.Settings.OnlineLiveAudioBroadcast.Value;
            _optionsActions.Add(() =>
            {
                OnlineSessionManager.ToggleLiveAudioBroadcast();
                RebuildSessionOptionsRows();
            });
            rows.Add(new SpineRowProps
            {
                Id = "opt_tx",
                Title = $"Broadcast 5ms Live Audio (USB Guitar & Mic): {(liveTx ? "On" : "Off")}",
                Subtitle = "Streams real-instrument & vocal mic audio with Performer-Lead stagger",
                RightCueText = liveTx ? "5ms Live" : "Stems",
                RightCueColor = liveTx ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant,
            });

            var listenMode = YARG.Settings.SettingsManager.Settings.OnlineLiveAudioListenDefault.Value;
            _optionsActions.Add(() =>
            {
                OnlineSessionManager.CycleDefaultLiveAudioListenMode();
                RebuildSessionOptionsRows();
            });
            rows.Add(new SpineRowProps
            {
                Id = "opt_rx",
                Title = $"Hear Band Live Audio: {OnlineSessionManager.FormatLiveAudioListenMode(listenMode)}",
                Subtitle = "Instant fallback to Studio Stems if a peer's Wi-Fi jitter increases",
                RightCueText = OnlineSessionManager.FormatLiveAudioListenMode(listenMode),
                RightCueColor = MaterialTokens.Primary,
            });

            if (OnlineSessionManager.IsHost && OnlineSessionManager.Host != null)
            {
                var host = OnlineSessionManager.Host;
                _optionsActions.Add(() =>
                {
                    host.AllowClientPause = !host.AllowClientPause;
                    RebuildSessionOptionsRows();
                });
                rows.Add(new SpineRowProps
                {
                    Id = "opt_pause",
                    Title = $"Allow Friends to Pause Band: {(host.AllowClientPause ? "On" : "Host Only")}",
                    Subtitle = "Trusted bandmates can trigger global pause (15s cooldown)",
                    RightCueText = host.AllowClientPause ? "Allowed" : "Host Only",
                    RightCueColor = host.AllowClientPause ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant,
                });
            }

            _optionsActions.Add(CloseOptionsDrawer);
            rows.Add(new SpineRowProps
            {
                Id = "opt_done",
                Title = "Done · Return to Band Room",
                Subtitle = "Settings save automatically",
                RightCueText = "Close",
                RightCueColor = MaterialTokens.Primary,
            });

            _optionsSpine.Bind(rows);
            _optionsSpine.SetFocusedIndex(Mathf.Clamp(prev, 0, rows.Count - 1), notify: false, scrollToFocused: false);
        }

        private void BindFooter(bool isOnline, bool isHost, bool bandReadyState)
        {
            if (_optionsDrawerOpen)
            {
                _shell.Footer.Bind(new FretFooterProps
                {
                    Hints = new[]
                    {
                        new FretHintItem(MaterialTokens.FretGreenFill, "Toggle Option", OnFretGreen, FretPromptKind.Green),
                        new FretHintItem(MaterialTokens.FretRedFill, "Close Options", OnFretRed, FretPromptKind.Red),
                        new FretHintItem(MaterialTokens.FretBlueFill, "Close Options", OnFretBlue, FretPromptKind.Blue),
                    },
                    RightCaption = "5ms Live Audio applies strictly to Real Guitar USB/ASIO & Vocal Mics",
                });
                return;
            }

            string greenLabel = bandReadyState
                ? (isHost ? "Select Action" : "Select")
                : (_joinModeTab && !isOnline ? "Join Room" : "Copy Invite Link");

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, greenLabel, OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Main Menu", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, isHost || isOnline ? "Copy Invite Link" : "Paste Invite", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Session Options", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Host / Join", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = bandReadyState
                    ? "Press Blue Fret anytime for Remote Highways, 5ms Live Audio & Pause Rules"
                    : "Once a friend joins, Start Band Tour & Quickplay unlock automatically",
            });
        }

        protected override void OnNavigateVertical(int delta)
        {
            if (_optionsDrawerOpen)
            {
                _optionsSpine.MoveFocus(delta);
                return;
            }
            _actionSpine.MoveFocus(delta);
        }

        protected override void OnFretGreen()
        {
            if (_optionsDrawerOpen)
            {
                _optionsSpine.ConfirmFocused();
                return;
            }
            _actionSpine.ConfirmFocused();
        }

        protected override void OnFretRed()
        {
            if (_optionsDrawerOpen)
            {
                CloseOptionsDrawer();
                return;
            }
            MenuManager.Instance?.PopMenu();
        }

        protected override void OnFretYellow()
        {
            if (_optionsDrawerOpen) return;
            if (OnlineSessionManager.IsHost) CopyBestInvite();
            else if (!OnlineSessionManager.IsOnline && _joinModeTab) PasteAndJoinFromClipboard();
            else CopyorHostAndCopyInvite();
        }

        protected override void OnFretBlue()
        {
            if (_optionsDrawerOpen) CloseOptionsDrawer();
            else OpenOptionsDrawer();
        }

        protected override void OnFretOrange()
        {
            if (_optionsDrawerOpen || OnlineSessionManager.IsOnline) return;
            _joinModeTab = !_joinModeTab;
            MarkDirty();
        }

        private void OnSpineConfirmed(int index)
        {
            if (index >= 0 && index < _spineActions.Count)
            {
                _spineActions[index].Handler?.Invoke();
            }
        }

        private string GetDisplayInviteString()
        {
            if (OnlineSessionManager.IsHost && !string.IsNullOrWhiteSpace(OnlineSessionManager.BestInviteString))
            {
                return OnlineSessionManager.BestInviteString;
            }

            var ep = OnlineSessionManager.LocalEndpoints;
            string hostIp = !string.IsNullOrWhiteSpace(ep.TailscaleIPv4)
                ? ep.TailscaleIPv4!
                : !string.IsNullOrWhiteSpace(ep.LanIPv4)
                    ? ep.LanIPv4!
                    : "127.0.0.1";
            return $"fretshift://join/{hostIp}:{NetworkEndpointDetector.DEFAULT_ONLINE_PORT}";
        }

        private void CopyorHostAndCopyInvite()
        {
            if (!OnlineSessionManager.IsOnline)
            {
                OnlineSessionManager.StartHosting();
            }
            CopyBestInvite();
            MarkDirty();
        }

        private void CopyBestInvite()
        {
            string invite = !string.IsNullOrWhiteSpace(OnlineSessionManager.BestInviteString)
                ? OnlineSessionManager.BestInviteString
                : GetDisplayInviteString();
            GUIUtility.systemCopyBuffer = invite;
            ToastManager.ToastSuccess($"Copied invite link: {invite}");
        }

        private void PasteAndJoinFromClipboard()
        {
            string clip = GUIUtility.systemCopyBuffer ?? string.Empty;
            if (string.IsNullOrWhiteSpace(clip))
            {
                ToastManager.ToastWarning("Clipboard is empty - copy a fretshift:// invite or Tailscale IP first.");
                return;
            }

            var parsed = NetworkEndpointDetector.ParseInviteString(clip, _pinInput.text);
            if (!parsed.IsValid)
            {
                ToastManager.ToastWarning("Clipboard text is not a valid invite or IP address.");
                return;
            }

            _addressInput.text = $"{parsed.Host}:{parsed.Port}";
            _pinInput.text = parsed.Pin;
            OnlineSessionManager.JoinSession(clip, _pinInput.text);
        }

        private void TryConnectFromInputs()
        {
            string addr = _addressInput != null ? _addressInput.text : string.Empty;
            string pin = _pinInput != null ? _pinInput.text : string.Empty;
            OnlineSessionManager.JoinSession(addr, pin);
        }

        private static TMP_InputField CreateStyledInputField(RectTransform parent, string placeholder, float width = 0f, float flexW = 1f)
        {
            var box = MaterialLayout.CreateSdfSurface(
                parent,
                "InputBox",
                MaterialTokens.SurfaceContainerHigh,
                radius: 14f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(box, width: width > 0 ? width : (float?) null, height: 48f, flexW: flexW, flexH: 0f);

            var textArea = MaterialLayout.CreateChild(box, "TextArea");
            MaterialLayout.Stretch(textArea, 14f, 4f, 14f, 4f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var ph = MaterialLayout.CreateText(textArea, placeholder, 15f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium);
            MaterialLayout.Stretch(ph.rectTransform);

            var txt = MaterialLayout.CreateText(textArea, string.Empty, 15.5f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.Stretch(txt.rectTransform);

            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = textArea;
            field.textComponent = txt;
            field.placeholder = ph;
            field.fontAsset = txt.font;
            field.pointSize = 15.5f;
            field.caretColor = MaterialTokens.Primary;
            field.selectionColor = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.28f);
            return field;
        }
    }
}
