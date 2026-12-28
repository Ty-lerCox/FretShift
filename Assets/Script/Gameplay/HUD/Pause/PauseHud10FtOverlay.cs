#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Song;
using YARG.Helpers.Extensions;
using YARG.Settings;
using YARG.Song;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    /// <summary>
    /// 10-Foot Guitar Material Screen 12 ("Practice Loop &amp; Tour-Aware Pause HUD"):
    /// Calm Stage Noir gameplay pause &amp; practice overlay mounted cleanly on <see cref="PauseMenuManager"/>
    /// whenever QuickPlayPause, PracticePause, or SetlistPause is active. Displays Tour/Wager contract
    /// alerts, Runtime Key-Shift / Practice status, and a 1D Solid-Cyan pause action rail while letting
    /// native QuickSettings / SelectSections submenus render cleanly on top.
    /// </summary>
    public sealed class PauseHud10FtOverlay : MaterialScreenBase
    {
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;

        // Left Practice / Song Info Pane
        private TextMeshProUGUI _leftKicker = null!;
        private TextMeshProUGUI _leftSongTitle = null!;
        private TextMeshProUGUI _leftSongMeta = null!;
        private RectTransform _speedChipsHost = null!;

        // Right Pause Rail Pane
        private TextMeshProUGUI _pausedMetaTxt = null!;
        private RectTransform _tourAlertBox = null!;
        private TextMeshProUGUI _tourAlertKicker = null!;
        private TextMeshProUGUI _tourAlertName = null!;
        private StrumSpineList _pauseSpine = null!;

        public PauseMenuManager? Manager { get; set; }
        public GameManager? GameplayManager { get; set; }
#if UNITY_EDITOR || YARG_DEV_BUILD
        public string? QaTourAlertKicker { get; set; }
        public string? QaTourAlertName { get; set; }
#endif

        protected override int SortingOrder => 140;

        protected override void OnScreenOpened()
        {
            _pauseSpine?.SetFocusedIndex(0, notify: false, scrollToFocused: false);
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 64f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 36f,
                CyanGlowAlpha = 0.10f,
                GoldGlowAlpha = 0.04f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 36);
            _header.Mount(_shell.TopBarSlot);

            var body = MaterialLayout.CreateChild(_shell.BodySlot, "PauseTwoCol");
            MaterialLayout.SetLayout(body, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(body, spacing: 28f, padding: new RectOffset(36, 36, 12, 18), align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            // Left Card (56%): Practice & Song Telemetry Stage
            var leftCard = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 20, padding: new RectOffset(28, 28, 24, 24), spacing: 18f);
            leftCard.Mount(body);
            MaterialLayout.SetLayout(leftCard.Root, flexW: 1.25f, flexH: 1f, minW: 480f, minH: 0f);

            _leftKicker = MaterialLayout.CreateText(leftCard.Root, "GAMEPLAY TELEMETRY", 13f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _leftKicker.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_leftKicker, height: 18f, flexW: 1f, flexH: 0f);

            _leftSongTitle = MaterialLayout.CreateText(leftCard.Root, "SONG TITLE", 36f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(_leftSongTitle, height: MaterialLayout.SafeLineHeight(36f), flexW: 1f, flexH: 0f);

            _leftSongMeta = MaterialLayout.CreateText(leftCard.Root, string.Empty, 15.5f, MaterialTokens.TextSecondary, FontWeight.Regular, wrap: true);
            MaterialLayout.SetLayout(_leftSongMeta, flexW: 1f, flexH: 0f, minH: 48f);

            MaterialLayout.CreateSpacer(leftCard.Root, flexH: true);

            // Speed Stepper Well
            var speedWell = MaterialLayout.CreatePanel(leftCard.Root, "SpeedWell", MaterialTokens.BgWell, radius: 14);
            MaterialLayout.SetLayout(speedWell, height: 74f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(speedWell, spacing: 14f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);

            var sLblCol = MaterialLayout.CreateChild(speedWell, "SpdLabel");
            MaterialLayout.SetLayout(sLblCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(sLblCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            var sk = MaterialLayout.CreateText(sLblCol, "PLAYBACK SPEED", 12.5f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(sk, height: 16f, flexW: 1f, flexH: 0f);
            var sv = MaterialLayout.CreateText(sLblCol, "Audio Pitch-Locked DSP", 15.5f, MaterialTokens.TextBright, FontWeight.Bold);
            MaterialLayout.SetLayout(sv, height: 22f, flexW: 1f, flexH: 0f);

            _speedChipsHost = MaterialLayout.CreateChild(speedWell, "SpeedChips");
            MaterialLayout.SetLayout(_speedChipsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_speedChipsHost, spacing: 8f, align: TextAnchor.MiddleRight);

            // Right Card (44%): Gameplay Paused + Tour Alert + 1D Pause Rail
            var rightCard = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 20, padding: new RectOffset(28, 28, 24, 24), spacing: 16f);
            rightCard.Mount(body);
            MaterialLayout.SetLayout(rightCard.Root, flexW: 1f, flexH: 1f, minW: 420f, minH: 0f);

            _pausedMetaTxt = MaterialLayout.CreateText(rightCard.Root, "PAUSED", 13f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _pausedMetaTxt.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_pausedMetaTxt, height: 18f, flexW: 1f, flexH: 0f);

            var pHeading = MaterialLayout.CreateText(rightCard.Root, "GAMEPLAY PAUSED", 38f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(pHeading, height: MaterialLayout.SafeLineHeight(38f), flexW: 1f, flexH: 0f);

            // Tour / Wager Contract Alert Banner
            _tourAlertBox = MaterialLayout.CreatePanel(rightCard.Root, "TourAlertBox", MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.12f), radius: 13, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.36f), borderThickness: 1);
            MaterialLayout.SetLayout(_tourAlertBox, height: 74f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_tourAlertBox, spacing: 3f, padding: new RectOffset(18, 18, 12, 12), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _tourAlertKicker = MaterialLayout.CreateText(_tourAlertBox, "ACTIVE TOUR GIG", 12.5f, MaterialTokens.Gold, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_tourAlertKicker, height: 17f, flexW: 1f, flexH: 0f);

            _tourAlertName = MaterialLayout.CreateText(_tourAlertBox, string.Empty, 18f, MaterialTokens.TextBright, FontWeight.Heavy);
            MaterialLayout.SetLayout(_tourAlertName, height: 24f, flexW: 1f, flexH: 0f);

            _pauseSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = false,
                RowHeight = 60f,
                FocusedRowHeight = 68f,
                Spacing = 10f,
                TitleFontSize = 22f,
                FocusedTitleFontSize = 24f,
                SubtitleFontSize = 13f,
                RowRadius = 13,
                RowPadX = 20,
                UnfocusedAlpha = 0.78f,
            });
            _pauseSpine.Mount(rightCard.Root);
            _pauseSpine.ItemConfirmed += OnPauseOptionConfirmed;
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            bool isPractice = GlobalVariables.State.IsPractice;
            int audioCal = SettingsManager.Settings.AudioCalibration.Value;
            int transpose = song != null ? SongTransposeContainer.GetTransposeSemitones(song) : 0;
            int speedPct = Mathf.RoundToInt(GlobalVariables.State.SongSpeed * 100f);

            var headerPills = new List<HeaderPillItem>
            {
                new HeaderPillItem(
                    transpose == 0 ? $"SPEED {speedPct}% {dot} 0 ST" : $"SPEED {speedPct}% {dot} KEY {transpose:+#;-#;0} ST",
                    MaterialTokens.EmeraldBright,
                    MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.14f)),
            };
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                int rtt = YARG.Online.OnlineSessionManager.GetMaxRemoteRttMs();
                var (qLabel, qCol) = YARG.Online.OnlineSessionManager.GetConnectionQuality(rtt);
                string role = YARG.Online.OnlineSessionManager.IsHost ? "HOST" : "ONLINE";
                headerPills.Add(new HeaderPillItem(
                    $"{role} {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}P {dot} {rtt} MS ({qLabel})",
                    qCol,
                    MaterialTokens.WithAlpha(qCol, 0.16f)));
            }

            _header.Bind(new TopHeaderProps
            {
                Title = isPractice ? "PRACTICE LOOP & PAUSE HUD" : "PAUSE HUD",
                TitleFontSize = 32f,
                RightPills = headerPills,
            });

            _leftKicker.text = isPractice
                ? $"PRACTICE MODE {dot} PITCH-LOCKED LOOP"
                : $"LIVE STAGE {dot} FRETSHIFT RUNTIME DSP";
            _leftSongTitle.text = song != null ? (song.Name.Original ?? "CURRENT SONG") : "CURRENT SONG";
            _leftSongMeta.text = song != null
                ? $"{song.Artist.Original} {dot} {song.Album.Original}\nRuntime Key Shift: {(transpose == 0 ? "Original Key (0 st)" : $"{transpose:+#;-#;0} Semitones")} {dot} Audio Offset: {audioCal:+#;-#;0}ms"
                : "Gameplay paused.";

            _speedChipsHost.DestroyChildren();
            int[] speeds = { 50, 75, 90, 100 };
            foreach (int sp in speeds)
            {
                bool active = Math.Abs(speedPct - sp) <= 2;
                var pill = new BadgePill(13.5f, 12, 6, 9, FontWeight.Heavy);
                pill.Mount(_speedChipsHost);
                pill.Bind(new BadgePillProps(
                    $"{sp}%",
                    active ? MaterialTokens.Cyan : MaterialTokens.BgTonal,
                    active ? MaterialTokens.CyanDarkText : MaterialTokens.TextSecondary));
            }

            // Tour / Wager Alert
            var session = TourSessionManager.ActiveSession;
            bool showAlert = session != null;
            bool isWager = session?.Gig.IsWager == true;
            if (session != null)
            {
                int songIdx = Math.Min(session.Outcomes.Count + 1, Math.Max(1, session.Songs.Count));
                _tourAlertKicker.text = isWager
                    ? $"ACTIVE WAGER {dot} SONG {songIdx} / {session.Songs.Count} {dot} ${session.Gig.WagerBuyIn:N0} BUY-IN"
                    : $"ACTIVE TOUR GIG {dot} SONG {songIdx} / {session.Songs.Count}";
                _tourAlertName.text = session.Gig.Name;
            }
#if UNITY_EDITOR || YARG_DEV_BUILD
            else if (!string.IsNullOrWhiteSpace(QaTourAlertName))
            {
                showAlert = true;
                isWager = true;
                _tourAlertKicker.text = QaTourAlertKicker ?? "ACTIVE WAGER";
                _tourAlertName.text = QaTourAlertName!;
            }
#endif
            _tourAlertBox.gameObject.SetActive(showAlert);

            bool isOnline = YARG.Online.OnlineSessionManager.IsOnline;
            bool isOnlineClient = YARG.Online.OnlineSessionManager.IsClient;
            _pausedMetaTxt.text = isOnline
                ? $"ONLINE CO-OP PAUSED {dot} {(isOnlineClient ? "GUEST (FOLLOWING HOST)" : "HOST AUTHORITY")}"
                : $"PAUSED {dot} {FretShiftBranding.DISPLAY_NAME.ToUpperInvariant()}";

            string quitTitle = isOnlineClient
                ? "LEAVE ONLINE BAND"
                : isOnline
                    ? (isWager && session != null ? $"ABORT ONLINE WAGER (-${session.Gig.WagerBuyIn:N0})" : "RETURN BAND TO LOBBY")
                    : isWager && session != null
                        ? $"ABORT WAGER (-${session.Gig.WagerBuyIn:N0})"
                        : isWager
                            ? "ABORT WAGER (-$500)"
                            : "QUIT TO MENU";

            int prevIdx = _pauseSpine.FocusedIndex;
            var liveRxMode = SettingsManager.Settings.OnlineLiveAudioListenDefault.Value;
            string liveRxLabel = YARG.Online.OnlineSessionManager.FormatLiveAudioListenMode(liveRxMode);
            Color liveRxColor = liveRxMode == YARG.Core.Networking.Protocol.LiveAudioListenMode.Off
                ? MaterialTokens.TextSecondary
                : MaterialTokens.Cyan;

            if (isOnlineClient)
            {
                _pauseSpine.Bind(new[]
                {
                    new SpineRowProps { Id = "resume", Title = "WAITING FOR HOST TO RESUME", Subtitle = "Only the Online Host can unpause the band", RightCueText = "HOST", FocusedRightCueText = "LOCKED", RightCueColor = MaterialTokens.TextMuted },
                    new SpineRowProps { Id = "live_audio_rx", Title = $"LIVE AUDIO: {liveRxLabel}", Subtitle = "1-click switch between Studio Stems, Mix 50%, or Live 100%", RightCueText = liveRxLabel, FocusedRightCueText = "CYCLE", RightCueColor = liveRxColor },
                    new SpineRowProps { Id = "quick_settings", Title = "QUICK AUDIO & OFFSET", RightCueText = $"{audioCal:+#;-#;0} MS", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary },
                    new SpineRowProps { Id = "quit", Title = quitTitle, RightCueText = "EXIT", FocusedRightCueText = "CONFIRM", RightCueColor = MaterialTokens.CrimsonSoft },
                });
            }
            else if (isOnline)
            {
                _pauseSpine.Bind(new[]
                {
                    new SpineRowProps { Id = "resume", Title = "RESUME BAND", RightCueText = "[GREEN]", FocusedRightCueText = "[GREEN]", RightCueColor = MaterialTokens.Cyan },
                    new SpineRowProps { Id = "live_audio_rx", Title = $"LIVE AUDIO: {liveRxLabel}", Subtitle = "1-click switch between Studio Stems, Mix 50%, or Live 100%", RightCueText = liveRxLabel, FocusedRightCueText = "CYCLE", RightCueColor = liveRxColor },
                    new SpineRowProps { Id = "quick_settings", Title = "QUICK AUDIO & OFFSET", RightCueText = $"{audioCal:+#;-#;0} MS", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary },
                    new SpineRowProps { Id = "restart", Title = "RESTART BAND SONG", RightCueText = "[YELLOW]", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary },
                    new SpineRowProps { Id = "quit", Title = quitTitle, RightCueText = "EXIT", FocusedRightCueText = "CONFIRM", RightCueColor = MaterialTokens.CrimsonSoft },
                });
            }
            else
            {
                _pauseSpine.Bind(new[]
                {
                    new SpineRowProps { Id = "resume", Title = "RESUME SONG", RightCueText = "[GREEN]", FocusedRightCueText = "[GREEN]", RightCueColor = MaterialTokens.Cyan },
                    new SpineRowProps { Id = "quick_settings", Title = "QUICK AUDIO & OFFSET", RightCueText = $"{audioCal:+#;-#;0} MS", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary },
                    new SpineRowProps { Id = "restart", Title = "RESTART SONG", RightCueText = "[YELLOW]", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary },
                    new SpineRowProps { Id = "practice", Title = isPractice ? "EXIT PRACTICE MODE" : "PRACTICE THIS SECTION", RightCueText = "->", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary },
                    new SpineRowProps { Id = "quit", Title = quitTitle, RightCueText = "EXIT", FocusedRightCueText = "CONFIRM", RightCueColor = MaterialTokens.CrimsonSoft },
                });
            }
            _pauseSpine.SetFocusedIndex(prevIdx, notify: false, scrollToFocused: false);

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "Resume / Select", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Resume", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Restart", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Quick Settings", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Practice", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        protected override void OnNavigateVertical(int delta) => _pauseSpine.MoveFocus(delta);
        protected override void OnFretGreen() => _pauseSpine.ConfirmFocused();
        protected override void OnFretRed() => Manager?.PopAllMenusWithResume();
        protected override void OnFretYellow() => Manager?.Restart();
        protected override void OnFretBlue() => Manager?.PushMenu(PauseMenuManager.Menu.QuickSettings);
        protected override void OnFretOrange()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("Practice Mode is disabled during Online Co-Op.");
                return;
            }

            if (TourSessionManager.HasActiveGig)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("Practice Mode is disabled during an active Tour Gig.");
                return;
            }

            GlobalVariables.State.IsPractice = !GlobalVariables.State.IsPractice;
            Manager?.Restart();
        }

        private void OnPauseOptionConfirmed(int index)
        {
            switch (_pauseSpine.FocusedId)
            {
                case "resume":
                    Manager?.PopAllMenusWithResume();
                    break;
                case "live_audio_rx":
                {
                    var next = YARG.Online.OnlineSessionManager.CycleDefaultLiveAudioListenMode();
                    GameplayManager?.OnlineCoordinator?.ApplyLiveAudioListenModeToAllRemoteSeats(next);
                    YARG.Menu.Persistent.ToastManager.ToastInformation($"Online Live Audio: {YARG.Online.OnlineSessionManager.FormatLiveAudioListenMode(next)}");
                    RefreshScreen();
                    break;
                }
                case "quick_settings":
                    Manager?.PushMenu(PauseMenuManager.Menu.QuickSettings);
                    break;
                case "restart":
                    Manager?.Restart();
                    break;
                case "practice":
                    OnFretOrange();
                    break;
                case "quit":
                    if (TourSessionManager.HasActiveGig)
                    {
                        TourDialogs.ShowForfeitGigConfirmation(() => Manager?.Quit());
                    }
                    else
                    {
                        Manager?.Quit();
                    }
                    break;
            }
        }
    }
}
