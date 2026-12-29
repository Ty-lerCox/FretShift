#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Networking.Discovery;
using YARG.Helpers.Extensions;
using YARG.Menu;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Persistent;
using YARG.UI.Material10Ft;

namespace YARG.Online.UI
{
    /// <summary>
    /// 10-Foot Guitar Material Screen for Online Co-Op &amp; Host-Replicated Band Tour (Phase A).
    /// Supports Tailscale (100.64.0.0/10 &amp; MagicDNS), LAN IP (with auto-discovery beacons),
    /// and Direct WAN IP over the identical LiteNetLib UDP transport.
    /// </summary>
    public sealed class OnlineLobbyMenu : MaterialScreenBase
    {
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private SplitStageLayout _split = null!;
        private StrumSpineList _actionSpine = null!;

        private TextMeshProUGUI _statusHeadline = null!;
        private TextMeshProUGUI _statusSub = null!;
        private TextMeshProUGUI _endpointsBoxText = null!;
        private TextMeshProUGUI _bandInfoTitle = null!;
        private TextMeshProUGUI _bandInfoSub = null!;
        private RectTransform _rosterContainer = null!;
        private GameObject _joinPanelRoot = null!;
        private TMP_InputField _addressInput = null!;
        private TMP_InputField _pinInput = null!;

        private readonly List<(string Id, Action Handler)> _spineActions = new();

        protected override int SortingOrder => 112;
        protected override MenuManager.Menu? AutoConfigureMenuType => MenuManager.Menu.OnlineLobby;

        protected override void OnScreenOpened()
        {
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
                TopBarHeight = 66f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 32f,
                CyanGlowAlpha = 0.16f,
                GoldGlowAlpha = 0.04f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 32);
            _header.Mount(_shell.TopBarSlot);

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 460f,
                Gap = 26f,
                Padding = new RectOffset(32, 32, 6, 18),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(28, 28, 22, 22),
                StageSpacing = 14f,
                StageRadius = 20,
            });
            _split.Mount(_shell.BodySlot);

            _actionSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = true,
                RowHeight = 76f,
                FocusedRowHeight = 92f,
                Spacing = 10f,
                TitleFontSize = 22f,
                FocusedTitleFontSize = 25f,
                SubtitleFontSize = 13.5f,
            });
            _actionSpine.Mount(_split.LeftSlot);
            _actionSpine.ItemConfirmed += OnSpineConfirmed;

            var stageRoot = _split.StageCard!.Root;

            // 1. Connection & Endpoint Status Block
            _statusHeadline = MaterialLayout.CreateText(stageRoot, "ONLINE CO-OP BAND LOBBY", 28f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(_statusHeadline, height: MaterialLayout.SafeLineHeight(28f), flexW: 1f, flexH: 0f);

            _statusSub = MaterialLayout.CreateText(stageRoot, string.Empty, 15f, MaterialTokens.TextSecondary, FontWeight.Medium);
            MaterialLayout.SetLayout(_statusSub, height: 22f, flexW: 1f, flexH: 0f);

            var epWell = MaterialLayout.CreatePanel(stageRoot, "EndpointWell", MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.10f), radius: 14, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.35f), borderThickness: 1);
            MaterialLayout.SetLayout(epWell, height: 82f, flexW: 1f, flexH: 0f);
            _endpointsBoxText = MaterialLayout.CreateText(epWell, string.Empty, 15f, MaterialTokens.TextLight, FontWeight.Bold, TextAlignmentOptions.MidlineLeft);
            MaterialLayout.Stretch(_endpointsBoxText.rectTransform, 16f, 10f, 16f, 10f);

            // 2. Direct Join Input Panel (visible while offline)
            var joinWell = MaterialLayout.CreatePanel(stageRoot, "DirectJoinPanel", MaterialTokens.BgWell, radius: 14, borderColor: MaterialTokens.Hairline, borderThickness: 1);
            MaterialLayout.SetLayout(joinWell, height: 112f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(joinWell, spacing: 8f, padding: new RectOffset(16, 16, 12, 12), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _joinPanelRoot = joinWell.gameObject;

            var joinLabel = MaterialLayout.CreateText(joinWell, "JOIN BY TAILSCALE IP / MAGICDNS / LAN IP / FRETSHIFT:// INVITE", 12.5f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true);
            MaterialLayout.SetLayout(joinLabel, height: 18f, flexW: 1f, flexH: 0f);

            var inputRow = MaterialLayout.CreateChild(joinWell, "JoinInputRow");
            MaterialLayout.SetLayout(inputRow, height: 44f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(inputRow, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            _addressInput = CreateStyledInputField(inputRow, "100.x.y.z:27777 or fretshift://...", flexW: 1f);
            _pinInput = CreateStyledInputField(inputRow, "PIN", width: 140f, flexW: 0f);

            var connectBtn = new FretActionButton(height: 44f, fontSize: 16f, padX: 20, expandWidth: false);
            connectBtn.Mount(inputRow);
            connectBtn.Bind(new FretActionButtonProps("CONNECT", FretButtonVariant.PrimaryCyan, MaterialTokens.Emerald, TryConnectFromInputs));

            // 3. Replicated Host Band Overview
            var bandWell = MaterialLayout.CreatePanel(stageRoot, "HostBandWell", MaterialTokens.BgElevated, radius: 14, borderColor: MaterialTokens.Hairline, borderThickness: 1);
            MaterialLayout.SetLayout(bandWell, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(bandWell, spacing: 4f, padding: new RectOffset(16, 16, 12, 12), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _bandInfoTitle = MaterialLayout.CreateText(bandWell, string.Empty, 20f, MaterialTokens.Gold, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(_bandInfoTitle, height: 28f, flexW: 1f, flexH: 0f);

            _bandInfoSub = MaterialLayout.CreateText(bandWell, string.Empty, 14.5f, MaterialTokens.TextSecondary, FontWeight.Medium);
            MaterialLayout.SetLayout(_bandInfoSub, height: 22f, flexW: 1f, flexH: 0f);

            // 4. Connected Peers & Bandmates Roster
            var rosterHdr = MaterialLayout.CreateText(stageRoot, "CONNECTED PEERS & BANDMATES (MAX 4 PEERS / 8 SEATS)", 13f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true);
            MaterialLayout.SetLayout(rosterHdr, height: 18f, flexW: 1f, flexH: 0f);

            _rosterContainer = MaterialLayout.CreateChild(stageRoot, "RosterRows");
            MaterialLayout.SetLayout(_rosterContainer, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_rosterContainer, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();

            var rightPills = new List<HeaderPillItem>();
            if (OnlineSessionManager.IsHost)
            {
                int maxRtt = OnlineSessionManager.GetMaxRemoteRttMs();
                var (qLabel, qCol) = OnlineSessionManager.GetConnectionQuality(maxRtt);
                string rttTag = OnlineSessionManager.ConnectedPeerCount > 1 ? $" {dot} {maxRtt} ms ({qLabel})" : string.Empty;
                rightPills.Add(new HeaderPillItem($"HOSTING {dot} PIN {OnlineSessionManager.SessionPin}{rttTag}", MaterialTokens.EmeraldBright, MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.18f), CopyBestInvite));
            }
            else if (OnlineSessionManager.IsClientConnected)
            {
                var (qLabel, qCol) = OnlineSessionManager.GetConnectionQuality(OnlineSessionManager.HostRttMs);
                rightPills.Add(new HeaderPillItem($"CONNECTED {dot} {OnlineSessionManager.HostRttMs} ms {dot} {qLabel}", qCol, MaterialTokens.WithAlpha(qCol, 0.18f), null));
            }
            else
            {
                rightPills.Add(new HeaderPillItem("OFFLINE", MaterialTokens.TextSecondary, MaterialTokens.BgTonal, null));
            }

            _header.Bind(new TopHeaderProps
            {
                Title = "ONLINE CO-OP",
                TitleFontSize = 38f,
                LeftSubtitle = "TAILSCALE · LAN · DIRECT IP · HOST-REPLICATED BAND TOUR",
                RightPills = rightPills,
            });

            RebuildSpine();
            RefreshRightStage();
            BindFooter();
        }

        private void RebuildSpine()
        {
            string dot = MaterialTokens.MidDot();
            string arrow = MaterialTokens.ArrowRight();
            int prevFocus = _actionSpine.FocusedIndex;
            var rows = new List<SpineRowProps>();
            _spineActions.Clear();

            void AddRow(string id, string title, string sub, string cue, Color cueCol, Action onConfirm)
            {
                _spineActions.Add((id, onConfirm));
                rows.Add(new SpineRowProps
                {
                    Id = id,
                    Title = title,
                    Subtitle = sub,
                    RightCueText = cue,
                    FocusedRightCueText = arrow,
                    RightCueColor = cueCol,
                });
            }

            if (!OnlineSessionManager.IsOnline)
            {
                var band = CouchSessionService.GetActiveBand();
                string bandName = band?.BandName ?? "Your Active Band";
                AddRow("host", "HOST ONLINE BAND", $"Replicate '{bandName}' over Tailscale / LAN (UDP 27777)", "HOST", MaterialTokens.EmeraldBright, () => OnlineSessionManager.StartHosting());
                AddRow("paste_join", "PASTE INVITE & JOIN", "Auto-parse fretshift:// or Tailscale IP from clipboard", "PASTE", MaterialTokens.Cyan, PasteAndJoinFromClipboard);
                AddRow("connect_typed", "JOIN ENTERED ADDRESS", "Connect using IP / MagicDNS & PIN typed on right", "JOIN", MaterialTokens.Gold, TryConnectFromInputs);

                foreach (var beacon in OnlineSessionManager.DiscoveredLanLobbies)
                {
                    var b = beacon;
                    AddRow($"lan_{b.EndPointAddress}_{b.HostPort}",
                        $"LAN: {b.BandName}",
                        $"Host: {b.HostName} {dot} Era {b.EraNumber} {dot} {b.CurrentPeers}/{b.MaxPeers} Peers",
                        b.RequiresPin ? "PIN" : "LAN",
                        MaterialTokens.Sky,
                        () =>
                        {
                            _addressInput.text = $"{b.EndPointAddress}:{b.HostPort}";
                            if (!b.RequiresPin) OnlineSessionManager.JoinSession(_addressInput.text, string.Empty);
                            else ToastManager.ToastInformation($"Filled LAN host {b.EndPointAddress}:{b.HostPort} - enter PIN & Connect.");
                        });
                }

                // Saved Recent Friends / Tailscale Hosts (1-click reconnect!)
                foreach (var saved in OnlineSessionManager.SavedHosts)
                {
                    var s = saved;
                    string pinHint = string.IsNullOrEmpty(s.LastPin) ? "Enter PIN" : $"PIN {s.LastPin}";
                    AddRow($"friend_{s.EndpointKey}",
                        $"RECENT: {s.BandName}",
                        $"Host: {s.HostName} {dot} {s.EndpointKey} {dot} {pinHint}",
                        "REJOIN",
                        MaterialTokens.EmeraldBright,
                        () =>
                        {
                            _addressInput.text = s.EndpointKey;
                            if (!string.IsNullOrEmpty(s.LastPin)) _pinInput.text = s.LastPin;
                            OnlineSessionManager.JoinSession(s.EndpointKey, string.IsNullOrEmpty(_pinInput.text) ? s.LastPin : _pinInput.text);
                        });
                }
            }
            else if (OnlineSessionManager.IsHost)
            {
                var host = OnlineSessionManager.Host!;
                AddRow("enter_tour", "OPEN BAND TOUR HUB", $"Pick Tour Gigs & Wagers ({OnlineSessionManager.ConnectedPeerCount}P shared filter)", "TOUR", MaterialTokens.EmeraldBright, () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.TourHub));
                AddRow("enter_qp", "OPEN QUICKPLAY LIBRARY", "Browse songs with live [X/Y HAVE SONG] badges", "PLAY", MaterialTokens.Cyan, () =>
                {
                    MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
                    MenuManager.Instance?.PushMenu(MenuManager.Menu.MusicLibrary);
                });
                AddRow("copy_invite", "COPY INVITE CODE", OnlineSessionManager.BestInviteString, "COPY", MaterialTokens.Gold, CopyBestInvite);
                AddRow("toggle_ready",
                    $"YOUR STATUS: {(OnlineSessionManager.LocalReady ? "READY" : "NOT READY")}",
                    "Toggle ready check visible to bandmates",
                    OnlineSessionManager.LocalReady ? "READY" : "WAIT",
                    OnlineSessionManager.LocalReady ? MaterialTokens.EmeraldBright : MaterialTokens.AmberSoft,
                    () => OnlineSessionManager.ToggleLocalReady());
                bool showRemoteHw = YARG.Settings.SettingsManager.Settings.ShowRemoteHighways.Value;
                AddRow("toggle_remote_hw",
                    $"SHOW REMOTE HIGHWAYS: {(showRemoteHw ? "ON" : "OFF")}",
                    showRemoteHw ? "Render live scrolling highways & vocal pitch tracks for bandmates" : "Compact telemetry cards only (maximum local lane width)",
                    showRemoteHw ? "LIVE" : "CARDS",
                    showRemoteHw ? MaterialTokens.Cyan : MaterialTokens.TextMuted,
                    () =>
                    {
                        YARG.Settings.SettingsManager.Settings.ShowRemoteHighways.Value = !showRemoteHw;
                        YARG.Settings.SettingsManager.SaveSettings();
                        MarkDirty();
                    });
                bool liveTxHost = YARG.Settings.SettingsManager.Settings.OnlineLiveAudioBroadcast.Value;
                AddRow("toggle_live_tx_host",
                    $"BROADCAST LIVE AUDIO: {(liveTxHost ? "ON (5MS)" : "OFF")}",
                    liveTxHost ? "Streaming Real Guitar / Vocal Mic with Performer-Lead stagger" : "Studio Stems Only (opt-in 5 ms UDP broadcast)",
                    liveTxHost ? "TX ON" : "OFF",
                    liveTxHost ? MaterialTokens.EmeraldBright : MaterialTokens.TextMuted,
                    () =>
                    {
                        OnlineSessionManager.ToggleLiveAudioBroadcast();
                        MarkDirty();
                    });
                var listenModeHost = YARG.Settings.SettingsManager.Settings.OnlineLiveAudioListenDefault.Value;
                AddRow("toggle_live_rx_host",
                    $"HEAR BAND LIVE AUDIO: {OnlineSessionManager.FormatLiveAudioListenMode(listenModeHost)}",
                    "1-click fallback to Studio Stems if ping/Wi-Fi degrades",
                    OnlineSessionManager.FormatLiveAudioListenMode(listenModeHost),
                    listenModeHost == YARG.Core.Networking.Protocol.LiveAudioListenMode.Off ? MaterialTokens.TextMuted : MaterialTokens.Cyan,
                    () =>
                    {
                        OnlineSessionManager.CycleDefaultLiveAudioListenMode();
                        MarkDirty();
                    });
                AddRow("toggle_pause",
                    $"ALLOW CLIENT PAUSE: {(host.AllowClientPause ? "ON" : "OFF")}",
                    "Trusted friends can pause the band (15s cooldown)",
                    host.AllowClientPause ? "ON" : "OFF",
                    host.AllowClientPause ? MaterialTokens.Emerald : MaterialTokens.TextMuted,
                    () =>
                    {
                        host.AllowClientPause = !host.AllowClientPause;
                        MarkDirty();
                    });
                AddRow("stop_host", "STOP HOSTING", "Close UDP lobby and return to offline mode", "LEAVE", MaterialTokens.Crimson, () => OnlineSessionManager.LeaveSession());
            }
            else
            {
                var snap = OnlineSessionManager.ActiveBandSnapshot;
                AddRow("view_tour", "VIEW HOST BAND TOUR", snap != null ? $"Inspect '{snap.BandName}' Era {snap.CurrentEra} progress" : "Waiting for Host Band snapshot...", "TOUR", MaterialTokens.Cyan, () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.TourHub));
                AddRow("browse_qp", "BROWSE & SUGGEST SONGS", "View [X/Y HAVE SONG] library & suggest tracks to Host", "SUGGEST", MaterialTokens.EmeraldBright, () =>
                {
                    MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
                    MenuManager.Instance?.PushMenu(MenuManager.Menu.MusicLibrary);
                });
                AddRow("toggle_ready",
                    $"YOUR STATUS: {(OnlineSessionManager.LocalReady ? "READY" : "NOT READY")}",
                    "Let the Host know when you're ready to roll",
                    OnlineSessionManager.LocalReady ? "READY" : "WAIT",
                    OnlineSessionManager.LocalReady ? MaterialTokens.EmeraldBright : MaterialTokens.AmberSoft,
                    () => OnlineSessionManager.ToggleLocalReady());
                AddRow("open_shop", "GEAR SHOP (HOST ERA)", "Shop using your local wallet + Host Band Era & tour unlocks", "SHOP", MaterialTokens.Gold, () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.GearShop));
                bool showRemoteHwGuest = YARG.Settings.SettingsManager.Settings.ShowRemoteHighways.Value;
                AddRow("toggle_remote_hw_guest",
                    $"SHOW REMOTE HIGHWAYS: {(showRemoteHwGuest ? "ON" : "OFF")}",
                    showRemoteHwGuest ? "Render live scrolling highways & vocal pitch tracks for bandmates" : "Compact telemetry cards only (maximum local lane width)",
                    showRemoteHwGuest ? "LIVE" : "CARDS",
                    showRemoteHwGuest ? MaterialTokens.Cyan : MaterialTokens.TextMuted,
                    () =>
                    {
                        YARG.Settings.SettingsManager.Settings.ShowRemoteHighways.Value = !showRemoteHwGuest;
                        YARG.Settings.SettingsManager.SaveSettings();
                        MarkDirty();
                    });
                bool liveTxGuest = YARG.Settings.SettingsManager.Settings.OnlineLiveAudioBroadcast.Value;
                AddRow("toggle_live_tx_guest",
                    $"BROADCAST LIVE AUDIO: {(liveTxGuest ? "ON (5MS)" : "OFF")}",
                    liveTxGuest ? "Streaming Real Guitar / Vocal Mic with Performer-Lead stagger" : "Studio Stems Only (opt-in 5 ms UDP broadcast)",
                    liveTxGuest ? "TX ON" : "OFF",
                    liveTxGuest ? MaterialTokens.EmeraldBright : MaterialTokens.TextMuted,
                    () =>
                    {
                        OnlineSessionManager.ToggleLiveAudioBroadcast();
                        MarkDirty();
                    });
                var listenModeGuest = YARG.Settings.SettingsManager.Settings.OnlineLiveAudioListenDefault.Value;
                AddRow("toggle_live_rx_guest",
                    $"HEAR BAND LIVE AUDIO: {OnlineSessionManager.FormatLiveAudioListenMode(listenModeGuest)}",
                    "1-click fallback to Studio Stems if ping/Wi-Fi degrades",
                    OnlineSessionManager.FormatLiveAudioListenMode(listenModeGuest),
                    listenModeGuest == YARG.Core.Networking.Protocol.LiveAudioListenMode.Off ? MaterialTokens.TextMuted : MaterialTokens.Cyan,
                    () =>
                    {
                        OnlineSessionManager.CycleDefaultLiveAudioListenMode();
                        MarkDirty();
                    });

                if (snap != null && snap.ActiveGigIsWager && snap.ActiveGigWagerBuyIn > 0)
                {
                    bool optedIn = OnlineSessionManager.Client?.OptedIntoGuestWager ?? false;
                    AddRow("wager_opt",
                        optedIn ? "WAGER STAKES: MATCHED (100%)" : "WAGER STAKES: SESSION CUT (25%)",
                        optedIn ? "Click to refund buy-in & ride risk-free" : $"Match ${snap.ActiveGigWagerBuyIn:N0} buy-in for full payout",
                        optedIn ? "100%" : "25%",
                        optedIn ? MaterialTokens.Gold : MaterialTokens.Emerald,
                        () =>
                        {
                            OnlineSessionManager.TryToggleGuestWagerMatch(!optedIn, out string msg);
                            if (!string.IsNullOrEmpty(msg)) ToastManager.ToastInformation(msg);
                            MarkDirty();
                        });
                }

                AddRow("disconnect", "DISCONNECT", "Leave Online Band (local accounts.db stays clean)", "LEAVE", MaterialTokens.Crimson, () => OnlineSessionManager.LeaveSession());
            }

            _actionSpine.Bind(rows);
            _actionSpine.SetFocusedIndex(Mathf.Clamp(prevFocus, 0, Math.Max(0, rows.Count - 1)), notify: false, scrollToFocused: false);
        }

        private void RefreshRightStage()
        {
            var ep = OnlineSessionManager.LocalEndpoints;
            string tsStr = !string.IsNullOrWhiteSpace(ep.TailscaleIPv4) ? ep.TailscaleIPv4! : "Not detected (Start Tailscale)";
            string lanStr = !string.IsNullOrWhiteSpace(ep.LanIPv4) ? ep.LanIPv4! : "127.0.0.1";

            _joinPanelRoot.SetActive(!OnlineSessionManager.IsOnline);

            if (OnlineSessionManager.IsHost)
            {
                _statusHeadline.text = $"HOSTING ONLINE BAND · PIN {OnlineSessionManager.SessionPin}";
                _statusSub.text = OnlineSessionManager.ConnectedPeerCount <= 1
                    ? "Waiting for friends - Firewall Tip: allow UDP 27777 (Gameplay) & UDP 27778 (LAN Discovery) if prompts appear."
                    : "Share your Tailscale or LAN invite below - friends connect on the exact same UDP port.";
                _endpointsBoxText.text =
                    $"<color=#00D3FF>TAILSCALE:</color> {tsStr}:{OnlineSessionManager.HostedPort}    " +
                    $"<color=#22C55E>LAN:</color> {lanStr}:{OnlineSessionManager.HostedPort}\n" +
                    $"<color=#FACC15>INVITE:</color> {OnlineSessionManager.BestInviteString}";
            }
            else if (OnlineSessionManager.IsClientConnected)
            {
                _statusHeadline.text = "CONNECTED AS GUEST BANDMATE";
                _statusSub.text = "Host's Band Tour is replicated live in memory - your Cash, Unlocks & Achievements save strictly locally.";
                _endpointsBoxText.text =
                    $"<color=#00D3FF>PING:</color> {OnlineSessionManager.HostRttMs} ms    " +
                    $"<color=#22C55E>CLOCK SYNC:</color> {(OnlineSessionManager.Client!.ClockSync.HasSync ? $"{OnlineSessionManager.Client.ClockSync.OffsetMs:+0.0;-0.0;0.0} ms" : "Syncing...")}\n" +
                    $"<color=#FACC15>STATUS:</color> {OnlineSessionManager.LastStatusMessage}";
            }
            else
            {
                _statusHeadline.text = "READY FOR ONLINE CO-OP";
                _statusSub.text = "Host your Band over Tailscale or LAN, or paste a friend's invite link across all 7 instruments including Real Guitar.";
                _endpointsBoxText.text =
                    $"<color=#00D3FF>YOUR TAILSCALE IP:</color> {tsStr}    " +
                    $"<color=#22C55E>YOUR LAN IP:</color> {lanStr}\n" +
                    $"<color=#94A3B8>HOST MACHINE:</color> {ep.HostName} · Default UDP Port {NetworkEndpointDetector.DEFAULT_ONLINE_PORT}";
            }

            var snap = OnlineSessionManager.ActiveBandSnapshot;
            if (snap != null)
            {
                string activeTourTxt = !string.IsNullOrWhiteSpace(snap.ActiveTourName)
                    ? $"  ·  TOUR: {snap.ActiveTourName}"
                    : string.Empty;
                _bandInfoTitle.text = $"{snap.BandName}  ·  ERA {snap.CurrentEra}{activeTourTxt}";
                _bandInfoSub.text = $"{snap.TotalFans:N0} Fans  ·  Arena XP {snap.ArenaXp:N0}  ·  Session Pro XP {snap.SessionProXp:N0}  ·  {snap.PassedGigIds.Count} Gigs Cleared";
            }
            else
            {
                var localBand = CouchSessionService.GetActiveBand();
                _bandInfoTitle.text = localBand != null ? $"{localBand.BandName} (LOCAL BAND)" : "NO BAND SELECTED";
                _bandInfoSub.text = localBand != null
                    ? $"Era {localBand.CurrentEra} · {localBand.TotalFans:N0} Fans · Will replicate automatically when you Host"
                    : "Select or create a Band in Band Select before hosting.";
            }

            // Populate connected peers (with live Library Sync %, Activity & Ready state) + seats roster
            _rosterContainer.DestroyChildren();
            var peers = OnlineSessionManager.GetAllPeerSummaries();
            var seats = OnlineSessionManager.GetAllSeats();

            if (OnlineSessionManager.IsOnline && peers.Count > 0)
            {
                for (int pIdx = 0; pIdx < peers.Count; pIdx++)
                {
                    var peer = peers[pIdx];
                    var peerSeats = seats.FindAll(s => s.OwnerPeerId == peer.PeerId);
                    bool syncDone = peer.LibrarySyncPercent >= 100;
                    string syncStr = syncDone
                        ? $"{peer.LibrarySongCount:N0} songs"
                        : $"Syncing library {peer.LibrarySyncPercent}%...";
                    string seatSummary = peerSeats.Count > 0
                        ? string.Join(", ", peerSeats.ConvertAll(s => $"{s.Instrument} ({s.Difficulty})"))
                        : "NO INSTRUMENT SEATED - Press [START]";
                    string actStr = FormatPeerActivity(peer.Activity);
                    var (qLabel, _) = OnlineSessionManager.GetConnectionQuality(peer.RttMs);
                    string rttStr = peer.IsHost ? "HOST" : $"{peer.RttMs} ms · {qLabel}";

                    var row = MaterialLayout.CreatePanel(
                        _rosterContainer,
                        $"PeerRow_{peer.PeerId}",
                        MaterialTokens.BgWell,
                        radius: 10,
                        borderColor: peerSeats.Count == 0
                            ? MaterialTokens.WithAlpha(MaterialTokens.Amber, 0.55f)
                            : (peer.IsHost ? MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.40f) : MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.35f)),
                        borderThickness: 1);
                    MaterialLayout.SetLayout(row, height: 52f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(row, spacing: 10f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);

                    var leftCol = MaterialLayout.CreateChild(row, "PeerInfo");
                    MaterialLayout.SetLayout(leftCol, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddVLayout(leftCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                    string badge = !string.IsNullOrEmpty(peer.EquippedBadgeId) ? $" [{peer.EquippedBadgeId}]" : string.Empty;
                    var nameTxt = MaterialLayout.CreateText(leftCol, $"{peer.DisplayName}{badge}  ·  {actStr}", 15f, MaterialTokens.TextBright, FontWeight.Bold);
                    MaterialLayout.SetLayout(nameTxt, height: 20f, flexW: 1f, flexH: 0f);

                    var subTxt = MaterialLayout.CreateText(leftCol, $"{seatSummary}  ·  {syncStr}", 12.5f, peerSeats.Count == 0 ? MaterialTokens.AmberSoft : MaterialTokens.Cyan, FontWeight.Medium);
                    MaterialLayout.SetLayout(subTxt, height: 17f, flexW: 1f, flexH: 0f);

                    string readyStr = !syncDone ? $"{peer.LibrarySyncPercent}%" : (peer.IsReady ? "READY" : "WAIT");
                    Color readyCol = !syncDone ? MaterialTokens.Sky : (peer.IsReady ? MaterialTokens.EmeraldBright : MaterialTokens.AmberSoft);
                    var rdyTxt = MaterialLayout.CreateText(row, $"{readyStr} · {rttStr}", 13f, readyCol, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                    MaterialLayout.SetLayout(rdyTxt, height: 20f, flexW: 0f, flexH: 0f);
                }
                return;
            }

            if (seats.Count == 0)
            {
                var emptyTxt = MaterialLayout.CreateText(_rosterContainer, "No players seated yet - join with a guitar, drums, mic, or Real Guitar in the Overshell.", 14f, MaterialTokens.TextMuted, FontWeight.Medium);
                MaterialLayout.SetLayout(emptyTxt, height: 28f, flexW: 1f, flexH: 0f);
                return;
            }

            for (int i = 0; i < seats.Count; i++)
            {
                var seat = seats[i];
                bool isHostSeat = seat.OwnerPeerId == YARG.Core.Networking.Transport.NetPeerId.Host.Value;
                var row = MaterialLayout.CreatePanel(_rosterContainer, $"SeatRow_{i}", MaterialTokens.BgWell, radius: 10, borderColor: isHostSeat ? MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.35f) : MaterialTokens.Hairline, borderThickness: 1);
                MaterialLayout.SetLayout(row, height: 42f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 10f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);

                string badge = !string.IsNullOrEmpty(seat.EquippedBadgeId) ? $" [{seat.EquippedBadgeId}]" : string.Empty;
                var nameTxt = MaterialLayout.CreateText(row, $"{seat.DisplayName}{badge}", 15.5f, MaterialTokens.TextBright, FontWeight.Bold);
                MaterialLayout.SetLayout(nameTxt, height: 22f, flexW: 1f, flexH: 0f);

                var instTxt = MaterialLayout.CreateText(row, $"{seat.Instrument} · {seat.Difficulty}", 14f, MaterialTokens.Cyan, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(instTxt, height: 20f, flexW: 0f, flexH: 0f);

                string roleTag = isHostSeat ? "HOST" : "GUEST";
                var tagTxt = MaterialLayout.CreateText(row, roleTag, 13f, isHostSeat ? MaterialTokens.Gold : MaterialTokens.EmeraldMint, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(tagTxt, width: 64f, height: 20f, flexW: 0f, flexH: 0f);
            }
        }

        private static string FormatPeerActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity activity) => activity switch
        {
            YARG.Core.Networking.Protocol.OnlinePeerActivity.InMainMenu => "Main Menu",
            YARG.Core.Networking.Protocol.OnlinePeerActivity.InLobby => "Online Lobby",
            YARG.Core.Networking.Protocol.OnlinePeerActivity.InTourHub => "Tour Hub",
            YARG.Core.Networking.Protocol.OnlinePeerActivity.InQuickplay => "Quickplay",
            YARG.Core.Networking.Protocol.OnlinePeerActivity.InGearShop => "Gear Shop",
            YARG.Core.Networking.Protocol.OnlinePeerActivity.InSettings => "Settings",
            YARG.Core.Networking.Protocol.OnlinePeerActivity.InDifficultySelect => "Pre-Song Lobby",
            YARG.Core.Networking.Protocol.OnlinePeerActivity.InGameplay => "In Song",
            YARG.Core.Networking.Protocol.OnlinePeerActivity.InScoreScreen => "Score Screen",
            _ => "Online",
        };

        private void BindFooter()
        {
            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "SELECT", OnFretGreen),
                    new FretHintItem(MaterialTokens.Gold, OnlineSessionManager.IsHost ? "COPY INVITE" : "PASTE JOIN", OnFretYellow),
                    new FretHintItem(MaterialTokens.Crimson, "BACK", OnFretRed),
                },
                RightCaption = "FRETSHIFT ONLINE CO-OP",
            });
        }

        protected override void OnNavigateVertical(int delta) => _actionSpine.MoveFocus(delta);
        protected override void OnFretGreen() => _actionSpine.ConfirmFocused();
        protected override void OnFretRed() => MenuManager.Instance?.PopMenu();
        protected override void OnFretYellow()
        {
            if (OnlineSessionManager.IsHost) CopyBestInvite();
            else if (!OnlineSessionManager.IsOnline) PasteAndJoinFromClipboard();
        }

        private void OnSpineConfirmed(int index)
        {
            if (index >= 0 && index < _spineActions.Count)
            {
                _spineActions[index].Handler?.Invoke();
            }
        }

        private void CopyBestInvite()
        {
            string invite = OnlineSessionManager.BestInviteString;
            if (string.IsNullOrEmpty(invite)) return;
            GUIUtility.systemCopyBuffer = invite;
            ToastManager.ToastSuccess($"Copied invite: {invite}");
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
            var box = MaterialLayout.CreatePanel(parent, "InputBox", MaterialTokens.BgElevated, radius: 10, borderColor: MaterialTokens.Hairline, borderThickness: 1);
            MaterialLayout.SetLayout(box, width: width > 0 ? width : (float?) null, height: 44f, flexW: flexW, flexH: 0f);

            var textArea = MaterialLayout.CreateChild(box, "TextArea");
            MaterialLayout.Stretch(textArea, 12f, 4f, 12f, 4f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var ph = MaterialLayout.CreateText(textArea, placeholder, 15f, MaterialTokens.TextMuted, FontWeight.Medium);
            MaterialLayout.Stretch(ph.rectTransform);

            var txt = MaterialLayout.CreateText(textArea, string.Empty, 15.5f, MaterialTokens.TextBright, FontWeight.Bold);
            MaterialLayout.Stretch(txt.rectTransform);

            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = textArea;
            field.textComponent = txt;
            field.placeholder = ph;
            field.fontAsset = txt.font;
            field.pointSize = 15.5f;
            field.caretColor = MaterialTokens.Cyan;
            field.selectionColor = MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.28f);
            return field;
        }
    }
}
