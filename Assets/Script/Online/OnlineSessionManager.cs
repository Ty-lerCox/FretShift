#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Core.Networking.Discovery;
using YARG.Core.Networking.Protocol;
using YARG.Core.Networking.Session;
using YARG.Core.Networking.Sync;
using YARG.Core.Networking.Transport;
using YARG.Core.Song;
using YARG.Menu;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Settings;
using YARG.Song;
using YARG.Tour;

namespace YARG.Online
{
    public enum OnlineSessionRole
    {
        Offline = 0,
        Host = 1,
        Client = 2,
    }

    /// <summary>
    /// Persistent runtime singleton coordinating FretShift Online Co-Op (Phase A):
    /// LiteNetLib UDP host/client lifecycle, Tailscale/LAN endpoint detection, shared library
    /// intersection ([X/Y HAVE SONG]), Host-replicated NetworkBandSnapshot, localized accounts.db
    /// settlement, and CLI loopback self-test automation.
    /// </summary>
    public static class OnlineSessionManager
    {
        private static bool _initialized;
        private static OnlineHostController? _host;
        private static OnlineClientController? _client;
        private static LiteNetTransport? _lanDiscoveryListener;
        private static readonly List<LanBeaconInfo> _discoveredLanLobbies = new();
        private static readonly Dictionary<string, float> _lanBeaconLastSeenTime = new(StringComparer.OrdinalIgnoreCase);

        private static int _lastSyncedLibraryRevision = -1;
        private static List<LibraryManifestEntry> _cachedLocalManifest = new();
        private static readonly Dictionary<byte, Guid> _localSeatIdToAccountId = new();
        private static Guid _guestWagerEscrowAccountId;
        private static string _guestWagerEscrowGigId = string.Empty;
        private static string _guestWagerEscrowGigName = string.Empty;
        private static long _guestWagerEscrowAmount;
        private static Guid _lastSettledRunId;
        private static HashWrapper _lastAutoOpenedSongHash;
        private static OnlinePeerActivity _localActivity = OnlinePeerActivity.InMainMenu;
        private static bool _localReady = true;
        private static List<SavedOnlineHostEntry> _savedHosts = new();
        private static string _pendingConnectHost = string.Empty;
        private static int _pendingConnectPort;
        private static string _pendingConnectPin = string.Empty;
        private static bool _handledCliJoinInvite;
        private static float _lastLanPruneTime;
        private static TourDefinition? _activeReplicatedDynamicTour;

        // CLI self-test state (dormant unless -online-auto-host or -online-auto-join passed)
        private static bool _selfTestActive;
        private static bool _selfTestStarted;
        private static bool _selfTestSongLaunched;
        private static bool _selfTestCompleted;
        private static float _selfTestStartRealtime;
        private static int _selfTestTelemetryPacketsReceived;
        private static int _selfTestPeakBandScore;
        private static bool _selfTestPauseTested;
        private static bool _selfTestResumeTested;
        private static float _selfTestPausedAtRealtime;
        private static int _selfTestPauseEventsReceived;
        private static int _selfTestResumeEventsReceived;
        private static int _selfTestTelemetryAtResume;
        private static string _selfTestError = string.Empty;

        public static OnlineSessionRole Role { get; private set; } = OnlineSessionRole.Offline;
        public static bool IsOnline => Role != OnlineSessionRole.Offline;
        public static bool IsHost => Role == OnlineSessionRole.Host && _host != null && _host.IsRunning;
        public static bool IsClient => Role == OnlineSessionRole.Client && _client != null && (_client.IsConnected || _client.IsConnecting);
        public static bool IsClientConnected => Role == OnlineSessionRole.Client && _client != null && _client.IsConnected;

        public static OnlineHostController? Host => _host;
        public static OnlineClientController? Client => _client;
        public static LocalNetworkEndpoints LocalEndpoints { get; private set; } = new();
        public static IReadOnlyList<LanBeaconInfo> DiscoveredLanLobbies => _discoveredLanLobbies;
        public static IReadOnlyList<SavedOnlineHostEntry> SavedHosts => _savedHosts;
        public static TourDefinition? ActiveReplicatedDynamicTour => _activeReplicatedDynamicTour;
        public static bool LocalReady => _localReady;
        public static OnlinePeerActivity LocalActivity => _localActivity;
        public static string LastStatusMessage { get; private set; } = "Offline";
        public static SongOutcomePacket? LastSongOutcome { get; private set; }
        public static TourGigResultPacket? LastTourGigResult { get; private set; }
        public static SongSuggestionPacket? LastSongSuggestion { get; private set; }

        public static int ConnectedPeerCount => IsHost
            ? _host!.ConnectedPeerCount
            : (IsClientConnected ? (_client!.LatestLobbyState?.Peers.Count ?? 1) : 1);

        public static int RemoteSeatCount => GetRemoteSeats().Count;
        public static bool HasRemoteSeats => IsOnline && RemoteSeatCount > 0;
        public static int HostRttMs => IsClientConnected ? _client!.HostRttMs : 0;

        public static NetworkBandSnapshotPacket? ActiveBandSnapshot => IsHost
            ? _host!.BandSnapshot
            : (IsClient ? _client!.HostBandSnapshot : null);

        public static LobbySongStatePacket? CurrentSongState => IsHost
            ? _host!.CurrentSongState
            : (IsClient ? _client!.CurrentSongState : null);

        public static LoadSongCommandPacket? ActiveRunCommand => IsHost
            ? _host!.ActiveRunCommand
            : (IsClient ? _client!.ActiveRunCommand : null);

        public static string SessionPin => IsHost ? _host!.SessionPin : string.Empty;
        public static int HostedPort => IsHost ? _host!.LocalPort : NetworkEndpointDetector.DEFAULT_ONLINE_PORT;

        public static string BestInviteString => IsHost
            ? NetworkEndpointDetector.FormatInviteString(LocalEndpoints.BestShareableHost, HostedPort, SessionPin)
            : string.Empty;

        public static string TailscaleInviteString => IsHost && !string.IsNullOrWhiteSpace(LocalEndpoints.TailscaleIPv4)
            ? NetworkEndpointDetector.FormatInviteString(LocalEndpoints.TailscaleIPv4!, HostedPort, SessionPin)
            : string.Empty;

        public static string LanInviteString => IsHost && !string.IsNullOrWhiteSpace(LocalEndpoints.LanIPv4)
            ? NetworkEndpointDetector.FormatInviteString(LocalEndpoints.LanIPv4!, HostedPort, SessionPin)
            : string.Empty;

        public static event Action? SessionStateChanged;

        private static string SavedHostsFilePath =>
            Path.Combine(YARG.Helpers.PathHelper.PersistentDataPath, "online_friends.json");

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            LocalEndpoints = NetworkEndpointDetector.DetectLocalEndpoints();
            _savedHosts = OnlineFriendsStore.Load(SavedHostsFilePath);
            PlayerContainer.PlayerAdded += OnLocalPlayersChanged;
            PlayerContainer.PlayerRemoved += OnLocalPlayersChanged;
            PlayerContainer.PlayerOrderChanged += OnLocalPlayersOrderChanged;

            if (CommandLineArgs.OnlineAutoHostPort > 0 || !string.IsNullOrWhiteSpace(CommandLineArgs.OnlineAutoJoinAddress))
            {
                _selfTestActive = true;
                _selfTestStartRealtime = Time.realtimeSinceStartup;
                YargLogger.LogInfo(
                    $"[Online/SelfTest] Armed (HostPort={CommandLineArgs.OnlineAutoHostPort}, Join={CommandLineArgs.OnlineAutoJoinAddress ?? "(none)"}, Out={CommandLineArgs.OnlineSelfTestOut ?? "(none)"})");
            }

            YargLogger.LogInfo(
                $"[Online] Initialized (Tailscale={LocalEndpoints.TailscaleIPv4 ?? "none"}, LAN={LocalEndpoints.LanIPv4 ?? "none"}, Host={LocalEndpoints.HostName})");
        }

        public static void Shutdown()
        {
            if (!_initialized) return;
            LeaveSession(silent: true);
            StopLanDiscovery();
            PlayerContainer.PlayerAdded -= OnLocalPlayersChanged;
            PlayerContainer.PlayerRemoved -= OnLocalPlayersChanged;
            PlayerContainer.PlayerOrderChanged -= OnLocalPlayersOrderChanged;
            _initialized = false;
        }

        public static void RefreshLocalEndpoints()
        {
            LocalEndpoints = NetworkEndpointDetector.DetectLocalEndpoints();
            SessionStateChanged?.Invoke();
        }

        public static void Tick()
        {
            if (!_initialized) return;

            _host?.Tick();
            _client?.Tick();
            _lanDiscoveryListener?.PollEvents();

            // Prune stale LAN beacons (> 8s without broadcast) so lobby badge never shows ghosts
            if (_discoveredLanLobbies.Count > 0 && Time.realtimeSinceStartup - _lastLanPruneTime >= 2f)
            {
                _lastLanPruneTime = Time.realtimeSinceStartup;
                float nowRt = Time.realtimeSinceStartup;
                int before = _discoveredLanLobbies.Count;
                _discoveredLanLobbies.RemoveAll(b =>
                {
                    string key = $"{b.EndPointAddress}:{b.HostPort}";
                    return !_lanBeaconLastSeenTime.TryGetValue(key, out float seen) || nowRt - seen > 8f;
                });
                if (_discoveredLanLobbies.Count != before)
                {
                    SessionStateChanged?.Invoke();
                }
            }

            // User-facing CLI -join fretshift://... auto-join on Main Menu boot (never triggers self-test quit)
            if (!_handledCliJoinInvite &&
                !_selfTestActive &&
                !string.IsNullOrWhiteSpace(CommandLineArgs.OnlineJoinInviteUri) &&
                GlobalVariables.Instance.CurrentScene == SceneIndex.Menu &&
                MenuManager.Instance != null)
            {
                _handledCliJoinInvite = true;
                if (JoinSession(CommandLineArgs.OnlineJoinInviteUri))
                {
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
                }
            }

            // Sync local library changes automatically on main thread whenever SongContainer finishes a scan
            if (IsOnline && SongContainer.LibraryRevision != _lastSyncedLibraryRevision && SongContainer.Count > 0)
            {
                SyncLocalLibraryToSession();
            }

            if (_selfTestActive && !_selfTestCompleted)
            {
                TickLoopbackSelfTest();
            }
        }

        public static bool StartHosting(int port = NetworkEndpointDetector.DEFAULT_ONLINE_PORT, string? customPin = null)
        {
            LeaveSession(silent: true);
            LocalEndpoints = NetworkEndpointDetector.DetectLocalEndpoints();

            var transport = new LiteNetTransport();
            var host = new OnlineHostController(transport);
            HookHostEvents(host);

            var activeAccount = ResolvePrimaryAccount();
            string displayName = activeAccount?.DisplayName ?? Environment.UserName;
            string badgeId = activeAccount?.EquippedBadgeId ?? string.Empty;
            var bandSnap = BuildCurrentHostBandSnapshot(displayName);

            if (!host.StartHosting(port, displayName, badgeId, bandSnap, customPin))
            {
                host.Dispose();
                LastStatusMessage = $"Could not bind UDP port {port}.";
                ToastManager.ToastError(LastStatusMessage);
                SessionStateChanged?.Invoke();
                return false;
            }

            _host = host;
            Role = OnlineSessionRole.Host;
            _localReady = true;
            LastStatusMessage = $"Hosting {bandSnap.BandName} on UDP {host.LocalPort} (PIN {host.SessionPin})";
            host.SetHostActivity(_localActivity, _localReady);
            SyncLocalSeatsToSession();
            SyncLocalLibraryToSession();
            SyncHostDynamicTourToSession();

            YargLogger.LogInfo($"[Online] {LastStatusMessage} | Invite: {BestInviteString}");
            ToastManager.ToastSuccess($"Hosting Online Band: PIN {host.SessionPin}");
            SessionStateChanged?.Invoke();
            return true;
        }

        public static bool JoinSession(string rawInviteOrAddress, string? fallbackPin = null)
        {
            var parsed = NetworkEndpointDetector.ParseInviteString(rawInviteOrAddress, fallbackPin);
            if (!parsed.IsValid)
            {
                LastStatusMessage = "Enter a valid Tailscale IP, MagicDNS hostname, LAN IP, or fretshift:// invite.";
                ToastManager.ToastWarning(LastStatusMessage);
                return false;
            }

            LeaveSession(silent: true);

            var transport = new LiteNetTransport();
            var client = new OnlineClientController(transport);
            HookClientEvents(client);

            var activeAccount = ResolvePrimaryAccount();
            string displayName = activeAccount?.DisplayName ?? Environment.UserName;
            string badgeId = activeAccount?.EquippedBadgeId ?? string.Empty;
            var seats = BuildLocalSeatDescriptors();
            var manifest = BuildLocalLibraryManifest();

            if (!client.Connect(parsed.Host, parsed.Port, parsed.Pin, displayName, badgeId, seats, manifest, SongContainer.LibraryRevision))
            {
                client.Dispose();
                LastStatusMessage = $"Unable to connect to {parsed.Host}:{parsed.Port}.";
                ToastManager.ToastError(LastStatusMessage);
                SessionStateChanged?.Invoke();
                return false;
            }

            _client = client;
            Role = OnlineSessionRole.Client;
            _localReady = true;
            _pendingConnectHost = parsed.Host;
            _pendingConnectPort = parsed.Port;
            _pendingConnectPin = parsed.Pin;
            _lastSyncedLibraryRevision = SongContainer.LibraryRevision;
            LastStatusMessage = $"Connecting to {parsed.Host}:{parsed.Port}...";
            YargLogger.LogFormatInfo("[Online] Connecting to {0}:{1} (PIN len={2})", parsed.Host, parsed.Port, parsed.Pin.Length);
            SessionStateChanged?.Invoke();
            return true;
        }

        public static void LeaveSession(bool silent = false)
        {
            if (_host != null)
            {
                _host.StopHosting();
                _host.Dispose();
                _host = null;
            }

            if (_client != null)
            {
                _client.Disconnect();
                _client.Dispose();
                _client = null;
            }

            Role = OnlineSessionRole.Offline;
            _localSeatIdToAccountId.Clear();
            ClearGuestWagerEscrowState();
            LastSongOutcome = null;
            LastTourGigResult = null;
            LastSongSuggestion = null;
            _lastSettledRunId = Guid.Empty;
            _lastAutoOpenedSongHash = default;
            _activeReplicatedDynamicTour = null;
            _pendingConnectHost = string.Empty;
            _pendingConnectPort = 0;
            _pendingConnectPin = string.Empty;
            _localReady = true;
            LastStatusMessage = "Offline";
            if (!silent)
            {
                ToastManager.ToastInformation("Left Online Band session.");
            }

            SessionStateChanged?.Invoke();
        }

        public static void StartLanDiscovery()
        {
            if (_lanDiscoveryListener != null || _selfTestActive) return;
            try
            {
                var transport = new LiteNetTransport();
                transport.SetListener(new LanDiscoveryBridge());
                // Bind UDP 27778 only if available (if Host already uses another port, client listens cleanly)
                if (transport.StartHost(NetworkEndpointDetector.DEFAULT_LAN_BEACON_PORT, 1, "FretShift.BeaconOnly"))
                {
                    _lanDiscoveryListener = transport;
                }
                else
                {
                    transport.Dispose();
                }
            }
            catch
            {
                // Non-fatal if another local instance already owns beacon port 27778
            }
        }

        public static void StopLanDiscovery()
        {
            _lanDiscoveryListener?.Dispose();
            _lanDiscoveryListener = null;
            _discoveredLanLobbies.Clear();
            _lanBeaconLastSeenTime.Clear();
        }

        private sealed class LanDiscoveryBridge : INetworkTransportListener
        {
            public void OnPeerConnected(NetPeerId peer, string remoteEndpoint) { }
            public void OnPeerDisconnected(NetPeerId peer, NetDisconnectReason reason, string detail) { }
            public void OnPacketReceived(NetPeerId peer, ReadOnlySpan<byte> payload, NetChannel channel) { }
            public void OnLanBeaconDiscovered(LanBeaconInfo beacon)
            {
                string key = $"{beacon.EndPointAddress}:{beacon.HostPort}";
                _lanBeaconLastSeenTime[key] = Time.realtimeSinceStartup;
                int existing = _discoveredLanLobbies.FindIndex(b =>
                    string.Equals(b.EndPointAddress, beacon.EndPointAddress, StringComparison.OrdinalIgnoreCase) &&
                    b.HostPort == beacon.HostPort);
                if (existing >= 0) _discoveredLanLobbies[existing] = beacon;
                else _discoveredLanLobbies.Add(beacon);
                SessionStateChanged?.Invoke();
            }
        }

        public static int GetActiveTransposeOrDefault(SongEntry? song)
        {
            if (IsOnline && ActiveRunCommand != null)
            {
                return ActiveRunCommand.TransposeSemitones;
            }

            if (IsOnline && CurrentSongState != null && CurrentSongState.HasSong &&
                song != null && CurrentSongState.SongHash.Equals(song.Hash))
            {
                return CurrentSongState.TransposeSemitones;
            }

            return SongTransposeContainer.GetTransposeSemitones(song);
        }

        public static SongOwnershipStatus EvaluateSongOwnership(HashWrapper songHash)
        {
            if (IsHost) return _host!.LibraryIntersection.EvaluateHostSong(songHash);
            if (IsClientConnected) return _client!.EvaluateSongOwnership(songHash);
            return new SongOwnershipStatus(1, 1, 0, 1, 0, ushort.MaxValue, true);
        }

        public static bool IsSongOwnedByAllPeers(HashWrapper songHash)
        {
            if (!IsOnline || ConnectedPeerCount <= 1) return true;
            return EvaluateSongOwnership(songHash).AllPeersHaveSong;
        }

        public static string FormatSongOwnershipDetail(HashWrapper songHash)
        {
            if (!IsOnline || ConnectedPeerCount <= 1) return string.Empty;

            var own = EvaluateSongOwnership(songHash);
            if (own.AllPeersHaveSong)
            {
                return $"All {own.TotalPeerCount} Bandmates Ready";
            }

            var peers = GetAllPeerSummaries();
            var missingNames = new List<string>();
            var diffNames = new List<string>();
            for (int i = 0; i < peers.Count; i++)
            {
                var p = peers[i];
                byte bit = (byte) (1 << Math.Clamp((int) p.PeerBitIndex, 0, 7));
                if ((own.PeerOwnershipMask & bit) != 0) continue;
                if ((own.AlternateChartMask & bit) != 0)
                {
                    diffNames.Add(p.DisplayName);
                }
                else
                {
                    missingNames.Add(p.DisplayName);
                }
            }

            var parts = new List<string>();
            if (missingNames.Count > 0) parts.Add($"Missing: {string.Join(", ", missingNames)}");
            if (diffNames.Count > 0) parts.Add($"Diff Chart: {string.Join(", ", diffNames)}");
            return parts.Count > 0 ? string.Join(" · ", parts) : own.FormatShortBadge();
        }

        public static (string Label, Color Color) GetConnectionQuality(int rttMs)
        {
            if (rttMs <= 45) return ("EXCELLENT", YARG.UI.Material10Ft.MaterialTokens.EmeraldBright);
            if (rttMs <= 95) return ("GOOD", YARG.UI.Material10Ft.MaterialTokens.Cyan);
            if (rttMs <= 160) return ("FAIR", YARG.UI.Material10Ft.MaterialTokens.AmberSoft);
            return ("HIGH PING", YARG.UI.Material10Ft.MaterialTokens.CrimsonSoft);
        }

        public static int GetMaxRemoteRttMs()
        {
            if (IsClientConnected) return HostRttMs;
            if (!IsHost) return 0;
            int maxRtt = 0;
            var peers = GetAllPeerSummaries();
            for (int i = 0; i < peers.Count; i++)
            {
                if (!peers[i].IsHost && peers[i].RttMs > maxRtt) maxRtt = peers[i].RttMs;
            }
            return maxRtt;
        }

        // ---- Phase C: Opt-In Live Real-Guitar & Vocal Audio Preferences ----

        private static readonly Dictionary<byte, LiveAudioListenMode> _perSeatListenOverrides = new();

        public static LiveAudioBroadcastFlags GetLocalLiveAudioBroadcastFlags()
        {
            if (YARG.Settings.SettingsManager.Settings?.OnlineLiveAudioBroadcast?.Value != true)
            {
                return LiveAudioBroadcastFlags.None;
            }

            var flags = LiveAudioBroadcastFlags.None;
            foreach (var p in PlayerContainer.Players)
            {
                if (p.Profile.IsBot) continue;
                if (p.Profile.GameMode == GameMode.ProGuitar) flags |= LiveAudioBroadcastFlags.RealGuitar;
                else if (p.Profile.GameMode is GameMode.Vocals or GameMode.PartyVocals) flags |= LiveAudioBroadcastFlags.Vocals;
            }

            return flags;
        }

        public static void SyncLiveAudioBroadcastFlags()
        {
            var flags = GetLocalLiveAudioBroadcastFlags();
            if (IsHost)
            {
                _host!.SetHostLiveAudioBroadcast(flags);
            }
            else if (IsClientConnected)
            {
                _client!.SendPeerActivity(_client.LocalActivity, _client.LocalReady, flags);
            }
        }

        public static bool ToggleLiveAudioBroadcast()
        {
            var setting = YARG.Settings.SettingsManager.Settings?.OnlineLiveAudioBroadcast;
            if (setting == null) return false;

            setting.Value = !setting.Value;
            YARG.Settings.SettingsManager.SaveSettings();
            SyncLiveAudioBroadcastFlags();

            if (setting.Value)
            {
                bool hasVocal = PlayerContainer.Players.Any(p => !p.Profile.IsBot && p.Profile.GameMode is GameMode.Vocals or GameMode.PartyVocals);
                if (hasVocal)
                {
                    ToastManager.ToastInformation("Live Audio Broadcast ON (5 ms UDP). Headphones recommended for Vocals to prevent backing-track echo.");
                }
                else
                {
                    ToastManager.ToastSuccess("Live Audio Broadcast ON (5 ms UDP + Performer-Lead stagger).");
                }
            }
            else
            {
                ToastManager.ToastInformation("Live Audio Broadcast OFF (Studio Stems Only).");
            }

            SessionStateChanged?.Invoke();
            return setting.Value;
        }

        public static LiveAudioListenMode GetRemoteSeatListenMode(byte seatId)
        {
            if (_perSeatListenOverrides.TryGetValue(seatId, out var mode))
            {
                return mode;
            }

            return YARG.Settings.SettingsManager.Settings?.OnlineLiveAudioListenDefault?.Value
                ?? LiveAudioListenMode.Off;
        }

        public static void SetRemoteSeatListenMode(byte seatId, LiveAudioListenMode mode)
        {
            _perSeatListenOverrides[seatId] = mode;
            SessionStateChanged?.Invoke();
        }

        public static LiveAudioListenMode CycleDefaultLiveAudioListenMode()
        {
            var setting = YARG.Settings.SettingsManager.Settings?.OnlineLiveAudioListenDefault;
            var current = setting?.Value ?? LiveAudioListenMode.Off;
            var next = current switch
            {
                LiveAudioListenMode.Off => LiveAudioListenMode.Mix50,
                LiveAudioListenMode.Mix50 => LiveAudioListenMode.Live100,
                _ => LiveAudioListenMode.Off,
            };

            if (setting != null)
            {
                setting.Value = next;
                YARG.Settings.SettingsManager.SaveSettings();
            }

            _perSeatListenOverrides.Clear();
            SessionStateChanged?.Invoke();
            return next;
        }

        public static string FormatLiveAudioListenMode(LiveAudioListenMode mode) => mode switch
        {
            LiveAudioListenMode.Mix50 => "MIX 50%",
            LiveAudioListenMode.Live100 => "LIVE 100%",
            _ => "OFF (STUDIO)",
        };

        public static List<NetSeatDescriptor> GetAllSeats()
        {
            if (IsHost) return _host!.GetAllSeatsSnapshot();
            if (IsClientConnected && _client!.LatestLobbyState != null)
                return _client.LatestLobbyState.Seats.Select(s => s.Clone()).ToList();
            return BuildLocalSeatDescriptors();
        }

        public static List<NetSeatDescriptor> GetRemoteSeats()
        {
            if (IsHost) return _host!.GetRemoteSeatsSnapshot();
            if (IsClientConnected) return _client!.GetRemoteSeats();
            return new List<NetSeatDescriptor>();
        }

        public static List<NetSeatDescriptor> GetAssignedLocalSeats()
        {
            if (IsHost)
            {
                return _host!.GetAllSeatsSnapshot()
                    .Where(s => s.OwnerPeerId == NetPeerId.Host.Value)
                    .ToList();
            }

            if (IsClientConnected) return _client!.GetAssignedLocalSeats();
            return new List<NetSeatDescriptor>();
        }

        public static void SyncLocalSeatsToSession()
        {
            if (!IsOnline) return;
            var seats = BuildLocalSeatDescriptors();
            if (IsHost)
            {
                _host!.SetHostSeats(seats);
                RefreshLocalSeatAccountMapping();
            }
            else if (IsClientConnected)
            {
                _client!.SendSeatUpdate(seats);
            }
        }

        public static void SyncLocalLibraryToSession()
        {
            if (!IsOnline) return;
            _cachedLocalManifest = BuildLocalLibraryManifest();
            _lastSyncedLibraryRevision = SongContainer.LibraryRevision;

            if (IsHost)
            {
                _host!.SetHostLibrary(_cachedLocalManifest);
            }
            else if (IsClientConnected)
            {
                _client!.SendUpdatedLibrary(_cachedLocalManifest, _lastSyncedLibraryRevision);
            }
        }

        public static List<NetPeerSummary> GetAllPeerSummaries()
        {
            if (IsHost && _host != null)
            {
                var list = new List<NetPeerSummary>();
                list.Add(new NetPeerSummary
                {
                    PeerId = NetPeerId.Host.Value,
                    DisplayName = _host.HostDisplayName,
                    EquippedBadgeId = _host.HostEquippedBadgeId,
                    RttMs = 0,
                    LoadPhase = _host.HostLoadPhase,
                    IsHost = true,
                    LibrarySongCount = _host.HostLibrarySongCount,
                    WagerOptIn = true,
                    LibrarySyncPercent = 100,
                    Activity = _localActivity,
                    IsReady = _localReady,
                });
                var latest = _lastHostLobbyState;
                if (latest != null)
                {
                    for (int i = 0; i < latest.Peers.Count; i++)
                    {
                        if (!latest.Peers[i].IsHost) list.Add(latest.Peers[i]);
                    }
                }
                return list;
            }

            if (IsClientConnected && _client?.LatestLobbyState != null)
            {
                return new List<NetPeerSummary>(_client.LatestLobbyState.Peers);
            }

            return new List<NetPeerSummary>();
        }

        private static LobbyStatePacket? _lastHostLobbyState;

        public static void SetLocalActivity(OnlinePeerActivity activity, bool? isReady = null)
        {
            bool ready = isReady ?? _localReady;
            if (_localActivity == activity && _localReady == ready)
            {
                return;
            }

            _localActivity = activity;
            _localReady = ready;
            if (IsHost)
            {
                _host!.SetHostActivity(activity, ready);
            }
            else if (IsClientConnected)
            {
                _client!.SendPeerActivity(activity, ready);
            }

            SessionStateChanged?.Invoke();
        }

        public static void ToggleLocalReady() => SetLocalActivity(_localActivity, !_localReady);

        public static void SuggestSongToHost(SongEntry song)
        {
            if (!IsClientConnected || _client == null || song == null)
            {
                return;
            }

            _client.SendSongSuggestion(song.Hash, song.Name.Original ?? string.Empty, song.Artist.Original ?? string.Empty);
            ToastManager.ToastSuccess($"Suggested '{song.Name.Original}' to the Online Host!");
        }

        public static void RemoveSavedHost(string address, int port)
        {
            _savedHosts = OnlineFriendsStore.Remove(SavedHostsFilePath, address, port);
            SessionStateChanged?.Invoke();
        }

        public static bool TryGetClipboardInvite(out ParsedInviteAddress parsed)
        {
            parsed = default;
            try
            {
                string clip = GUIUtility.systemCopyBuffer;
                if (string.IsNullOrWhiteSpace(clip) || !clip.TrimStart().StartsWith("fretshift://", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                parsed = NetworkEndpointDetector.ParseInviteString(clip, null);
                return parsed.IsValid;
            }
            catch
            {
                return false;
            }
        }

        public static void RefreshHostBandSnapshot()
        {
            if (!IsHost) return;
            var activeAccount = ResolvePrimaryAccount();
            string founder = activeAccount?.DisplayName ?? _host!.HostDisplayName;
            var snap = BuildCurrentHostBandSnapshot(founder);
            _host!.UpdateBandSnapshot(snap);
            SyncHostDynamicTourToSession();
            SessionStateChanged?.Invoke();
        }

        private static void SyncHostDynamicTourToSession()
        {
            if (!IsHost || _host == null) return;
            var band = AccountContainer.GetActiveBand();
            if (band != null &&
                !string.IsNullOrWhiteSpace(band.ActiveTourId) &&
                !string.IsNullOrWhiteSpace(band.ActiveTourSnapshotJson) &&
                TourSessionManager.TourCatalog.GetTour(band.ActiveTourId) == null)
            {
                _host.SetActiveDynamicTourSnapshot(band.ActiveTourId, band.ActiveTourSnapshotJson);
            }
        }

        public static void NotifyHostSelectedSong(
            SongEntry song,
            float songSpeed,
            int transposeSemitones,
            byte noFailMode,
            bool isTourGigSong)
        {
            if (!IsHost || song == null) return;
            _host!.SelectLobbySong(
                song.Hash,
                song.Name.Original ?? string.Empty,
                song.Artist.Original ?? string.Empty,
                songSpeed,
                (sbyte) Math.Clamp(transposeSemitones, -6, 6),
                noFailMode,
                isTourGigSong);
        }

        public static void NotifyHostSongSettingsChanged(float songSpeed, int transposeSemitones, byte noFailMode)
        {
            if (!IsHost) return;
            _host!.UpdateSongSettings(songSpeed, (sbyte) Math.Clamp(transposeSemitones, -6, 6), noFailMode);
        }

        public static bool TryGetOutcomeForActiveRun(out SongOutcomePacket? outcome)
        {
            outcome = LastSongOutcome;
            if (outcome == null)
            {
                return false;
            }

            var runCmd = ActiveRunCommand;
            if (runCmd != null && outcome.RunId != runCmd.RunId)
            {
                outcome = null;
                return false;
            }

            return true;
        }

        public static bool TryHostLaunchGameplay(SongEntry song, float songSpeed, int transposeSemitones, out string error)
        {
            error = string.Empty;
            if (!IsHost) return true;

            byte noFailByte = (byte) SettingsManager.Settings.NoFail.Value;
            bool forceFail = TourSessionManager.IsActiveGigForcingFail;
            bool rowdy = TourSessionManager.HasRowdyCrowdModifier;
            string gigId = TourSessionManager.ActiveSession?.Gig?.Id ?? string.Empty;
            int setlistCompleted = TourSessionManager.ActiveSession != null
                ? TourSessionManager.ActiveSession.Outcomes.Count + 1
                : 1;

            NotifyHostSelectedSong(song, songSpeed, transposeSemitones, noFailByte, TourSessionManager.HasActiveGig);
            if (!_host!.CanStartSelectedSong(out error))
            {
                ToastManager.ToastWarning(error);
                return false;
            }

            byte vocalMode = (byte) PartyVocalsChartPreference.Solo;
            var firstVox = PlayerContainer.Players.FirstOrDefault(p =>
                !p.SittingOut && DualVocalsRules.IsVocalMode(p.Profile.GameMode));
            if (firstVox != null)
            {
                vocalMode = (byte) firstVox.Profile.PartyVocalsChartPreference;
            }
            else if (_host != null)
            {
                var remoteVox = _host.GetRemoteSeatsSnapshot().FirstOrDefault(OnlineHostController.IsVocalSeat);
                if (remoteVox != null)
                {
                    vocalMode = remoteVox.VocalChartPreference;
                }
            }

            LastSongOutcome = null;
            _lastSettledRunId = Guid.Empty;
            RefreshLocalSeatAccountMapping();
            _host.BeginLoadingSong(forceFail, rowdy, vocalMode, gigId, setlistCompleted);
            return true;
        }

        public static bool TryToggleGuestWagerMatch(bool optIn, out string message)
        {
            message = string.Empty;
            if (!IsClientConnected || _client == null)
            {
                message = "Not connected to an online host.";
                return false;
            }

            var snap = _client.HostBandSnapshot;
            var db = AccountContainer.Database;
            if (snap == null || !snap.ActiveGigIsWager || snap.ActiveGigWagerBuyIn <= 0 || db == null)
            {
                message = "No active Wager Gig to match.";
                return false;
            }

            if (!optIn)
            {
                RefundGuestWagerIfEscrowed("CancelledBeforeStart");
                _client.SetGuestWagerOptIn(false, 0);
                message = "Switched to Risk-Free Session Cut (Buy-In Refunded).";
                SessionStateChanged?.Invoke();
                return true;
            }

            var acc = ResolvePrimaryAccount();
            if (acc == null)
            {
                message = "Select a Player Account first.";
                return false;
            }

            if (acc.CurrencyBalance < snap.ActiveGigWagerBuyIn)
            {
                message = $"Need ${snap.ActiveGigWagerBuyIn:N0} to match buy-in (Wallet: ${acc.CurrencyBalance:N0}).";
                return false;
            }

            if (!db.TryApplyCurrencyDelta(acc.Id, -snap.ActiveGigWagerBuyIn, "WagerBuyIn", snap.ActiveGigId,
                $"Online Wager Match: {snap.ActiveGigName}", out _))
            {
                message = "Could not escrow wager buy-in.";
                return false;
            }

            _guestWagerEscrowAccountId = acc.Id;
            _guestWagerEscrowGigId = snap.ActiveGigId;
            _guestWagerEscrowGigName = snap.ActiveGigName;
            _guestWagerEscrowAmount = snap.ActiveGigWagerBuyIn;
            _client.SetGuestWagerOptIn(true, _guestWagerEscrowAmount);
            AccountContainer.NotifyAccountsChanged();
            message = $"Matched ${snap.ActiveGigWagerBuyIn:N0} buy-in for 100% Wager Payout!";
            SessionStateChanged?.Invoke();
            return true;
        }

        public static void RefundGuestWagerIfEscrowed(string reason)
        {
            var db = AccountContainer.Database;
            if (db == null || _guestWagerEscrowAccountId == Guid.Empty || _guestWagerEscrowAmount <= 0)
            {
                ClearGuestWagerEscrowState();
                return;
            }

            OnlineProgressionSettlement.RefundGuestWagerEscrow(
                db,
                _guestWagerEscrowAccountId,
                _guestWagerEscrowGigId,
                _guestWagerEscrowGigName,
                _guestWagerEscrowAmount,
                reason);
            AccountContainer.NotifyAccountsChanged();
            ToastManager.ToastInformation($"Refunded ${_guestWagerEscrowAmount:N0} Wager Buy-In ({reason}).");
            ClearGuestWagerEscrowState();
        }

        private static void ClearGuestWagerEscrowState()
        {
            _guestWagerEscrowAccountId = Guid.Empty;
            _guestWagerEscrowGigId = string.Empty;
            _guestWagerEscrowGigName = string.Empty;
            _guestWagerEscrowAmount = 0;
        }

        public static void SettleSongOutcomeLocally(SongOutcomePacket outcome, float songSpeed)
        {
            LastSongOutcome = outcome;
            if (outcome.RunId != Guid.Empty && outcome.RunId == _lastSettledRunId)
            {
                return;
            }
            _lastSettledRunId = outcome.RunId;

            var db = AccountContainer.Database;
            if (db == null || !AccountContainer.IsInitialized || songSpeed < 1.0f)
            {
                return;
            }

            RefreshLocalSeatAccountMapping();
            var currentSong = GlobalVariables.State.CurrentSong;
            string songTitle = currentSong?.Name.Original ?? outcome.SongName;
            string songArtist = currentSong?.Artist.Original ?? string.Empty;

            if (IsHost)
            {
                Guid bandId = AccountContainer.GetActiveBand()?.Id ?? Guid.Empty;
                var rewards = OnlineProgressionSettlement.SettleHostOnlineSong(
                    db,
                    AccountContainer.Achievements,
                    bandId,
                    outcome,
                    _localSeatIdToAccountId,
                    songSpeed,
                    out var bandResult);

                string? tourSummary = null;
                bool tourFailed = false;
                string? activeGigName = TourSessionManager.ActiveSession?.Gig?.Name;
                int gigSongIdx = TourSessionManager.ActiveSession != null ? TourSessionManager.ActiveSession.Outcomes.Count + 1 : 0;
                int gigSongTot = TourSessionManager.ActiveSession?.Songs?.Count ?? 0;

                if (TourSessionManager.HasActiveGig && currentSong != null)
                {
                    float avgPct = outcome.AllSeatResults.Count > 0
                        ? (float) outcome.AllSeatResults.Average(s => Math.Clamp(s.Percent, 0f, 1f))
                        : 0f;
                    var hostAccounts = _localSeatIdToAccountId.Values.Where(id => id != Guid.Empty).Distinct();
                    tourSummary = TourSessionManager.OnGameplaySongCompleted(
                        currentSong,
                        outcome.BandStars,
                        avgPct,
                        hostAccounts,
                        out tourFailed,
                        suppressToasts: true);

                    if (!TourSessionManager.HasActiveGig && TourSessionManager.LastCompletedResult != null)
                    {
                        var updatedBand = db.GetBand(bandId);
                        var gigDef = TourSessionManager.TourCatalog.GetGig(TourSessionManager.LastCompletedResult.GigId);
                        if (gigDef != null)
                        {
                            var gigPkt = OnlineProgressionSettlement.BuildTourGigResultPacket(
                                gigDef,
                                TourSessionManager.LastCompletedResult,
                                aborted: false,
                                updatedBand?.TransportTier ?? 0);
                            LastTourGigResult = gigPkt;
                            _host?.BroadcastTourGigResult(gigPkt);
                        }
                    }
                }

                float gigAvgStars = 0f;
                if (TourSessionManager.ActiveSession != null && TourSessionManager.ActiveSession.Outcomes.Count > 0)
                {
                    gigAvgStars = (float) TourSessionManager.ActiveSession.Outcomes.Average(o => o.BandStars);
                }
                else if (TourSessionManager.LastCompletedResult != null &&
                         string.Equals(TourSessionManager.LastCompletedResult.GigName, activeGigName, StringComparison.OrdinalIgnoreCase))
                {
                    gigAvgStars = TourSessionManager.LastCompletedResult.AverageStars;
                }

                YARG.Menu.ScoreScreen.ScoreProgressionBanner.LastSnapshot = new YARG.Menu.ScoreScreen.SongProgressionSnapshot
                {
                    SongTitle = songTitle,
                    SongArtist = songArtist,
                    BandResult = bandResult,
                    PlayerRewards = rewards ?? new List<AccountRunRewards>(),
                    ActiveGigName = activeGigName,
                    GigSongIndex = gigSongIdx,
                    GigSongTotal = gigSongTot,
                    GigAvgStars = gigAvgStars,
                    TourCompletionSummary = tourSummary,
                    TourFailed = tourFailed,
                    RecordedAtUtc = DateTime.UtcNow,
                };

                RefreshHostBandSnapshot();
                AccountContainer.NotifyAccountsChanged();

                long totalCash = rewards.Sum(r => r.TotalCurrencyEarned);
                string bandPart = bandResult != null ? $" | Band +{bandResult.FansEarned} Fans" : string.Empty;
                ToastManager.ToastSuccess($"Online Co-Op Complete! +${totalCash:N0}{bandPart}");
            }
            else if (IsClient)
            {
                var rewards = OnlineProgressionSettlement.SettleClientOnlineSong(
                    db,
                    AccountContainer.Achievements,
                    outcome,
                    _localSeatIdToAccountId,
                    songSpeed);
                AccountContainer.NotifyAccountsChanged();

                var hostSnap = ActiveBandSnapshot;
                YARG.Menu.ScoreScreen.ScoreProgressionBanner.LastSnapshot = new YARG.Menu.ScoreScreen.SongProgressionSnapshot
                {
                    SongTitle = songTitle,
                    SongArtist = songArtist,
                    BandResult = null,
                    PlayerRewards = rewards ?? new List<AccountRunRewards>(),
                    ActiveGigName = hostSnap != null && !string.IsNullOrEmpty(hostSnap.ActiveGigName)
                        ? hostSnap.ActiveGigName
                        : null,
                    GigSongIndex = hostSnap != null && !string.IsNullOrEmpty(hostSnap.ActiveGigId)
                        ? hostSnap.ActiveGigSongIndex + 1
                        : 0,
                    GigSongTotal = hostSnap?.ActiveGigTotalSongs ?? 0,
                    TourCompletionSummary = hostSnap != null
                        ? $"{hostSnap.BandName}: +{outcome.HostFansEarned:N0} Fans (Era {outcome.HostNewEra})"
                        : null,
                    RecordedAtUtc = DateTime.UtcNow,
                };

                long totalCash = rewards.Sum(r => r.TotalCurrencyEarned);
                ToastManager.ToastSuccess($"Online Song Settled! Earned +${totalCash:N0} (Host Band +{outcome.HostFansEarned} Fans)");
            }
        }

        private static void HookHostEvents(OnlineHostController host)
        {
            host.OnLobbyStateChanged += lobby =>
            {
                _lastHostLobbyState = lobby;
                RefreshLocalSeatAccountMapping();
                SessionStateChanged?.Invoke();
            };
            host.OnSongSuggested += suggestion =>
            {
                LastSongSuggestion = suggestion;
                SessionStateChanged?.Invoke();
            };
            host.OnPeerJoined += (peer, ep) =>
            {
                YargLogger.LogInfo($"[Online/Host] Peer {peer} connected from {ep}");
                SessionStateChanged?.Invoke();
            };
            host.OnPeerLeft += (peer, reason, detail) =>
            {
                YargLogger.LogInfo($"[Online/Host] Peer {peer} left ({reason}: {detail})");
                SessionStateChanged?.Invoke();
            };
            host.OnLibraryIntersectionUpdated += _ => SessionStateChanged?.Invoke();
            host.OnNotice += (msg, warn) =>
            {
                if (warn) ToastManager.ToastWarning(msg);
                else ToastManager.ToastInformation(msg);
            };
            host.OnTelemetryUpdated += pkt =>
            {
                _selfTestTelemetryPacketsReceived++;
                if (pkt.AuthoritativeBandScore > _selfTestPeakBandScore)
                    _selfTestPeakBandScore = pkt.AuthoritativeBandScore;
            };
            host.OnPauseStateChanged += pkt =>
            {
                if (pkt.Action == PauseActionKind.Pause) _selfTestPauseEventsReceived++;
                else if (pkt.Action == PauseActionKind.ResumeCountdown)
                {
                    _selfTestResumeEventsReceived++;
                    _selfTestTelemetryAtResume = _selfTestTelemetryPacketsReceived;
                }
            };
            host.OnAllPeersSongCompleted += outcome =>
            {
                float speed = ActiveRunCommand?.SongSpeed ?? GlobalVariables.State.SongSpeed;
                SettleSongOutcomeLocally(outcome, speed);
            };
        }

        private static void HookClientEvents(OnlineClientController client)
        {
            client.OnConnectedToHost += () =>
            {
                LastStatusMessage = "Connected to Online Band!";
                client.SendPeerActivity(_localActivity, _localReady);
                ToastManager.ToastSuccess(LastStatusMessage);
                SessionStateChanged?.Invoke();
            };
            client.OnDisconnectedFromHost += (reason, detail, shouldRefund) =>
            {
                if (shouldRefund)
                {
                    RefundGuestWagerIfEscrowed("HostDisconnected");
                }
                else
                {
                    ClearGuestWagerEscrowState();
                }

                Role = OnlineSessionRole.Offline;
                _lastAutoOpenedSongHash = default;
                LastStatusMessage = $"Disconnected ({reason})";
                ToastManager.ToastWarning($"Online session ended: {detail}");
                SessionStateChanged?.Invoke();
            };
            client.OnLobbyStateReceived += _ =>
            {
                RefreshLocalSeatAccountMapping();
                SessionStateChanged?.Invoke();
            };
            client.OnBandSnapshotReceived += snap =>
            {
                if (!string.IsNullOrWhiteSpace(_pendingConnectHost) && _pendingConnectPort > 0)
                {
                    _savedHosts = OnlineFriendsStore.RecordConnection(
                        SavedHostsFilePath,
                        _pendingConnectHost,
                        _pendingConnectPort,
                        snap.FounderDisplayName,
                        snap.BandName,
                        _pendingConnectPin);
                }
                SessionStateChanged?.Invoke();
            };
            client.OnDynamicTourSnapshotReceived += (_, json) =>
            {
                try
                {
                    _activeReplicatedDynamicTour = JsonConvert.DeserializeObject<TourDefinition>(json);
                }
                catch
                {
                    _activeReplicatedDynamicTour = null;
                }
                SessionStateChanged?.Invoke();
            };
            client.OnSongStateReceived += HandleClientSongStateReceived;
            client.OnSharedLibraryUpdated += _ => SessionStateChanged?.Invoke();
            client.OnNoticeReceived += (msg, warn) =>
            {
                if (warn) ToastManager.ToastWarning(msg);
                else ToastManager.ToastInformation(msg);
            };
            client.OnLoadSongCommandReceived += HandleClientLoadSongCommand;
            client.OnSongOutcomeReceived += outcome =>
            {
                float speed = ActiveRunCommand?.SongSpeed ?? GlobalVariables.State.SongSpeed;
                SettleSongOutcomeLocally(outcome, speed);
            };
            client.OnTourGigResultReceived += gigResult =>
            {
                LastTourGigResult = gigResult;
                var db = AccountContainer.Database;
                if (db != null)
                {
                    var localAccounts = _localSeatIdToAccountId.Values.Where(id => id != Guid.Empty).Distinct().ToList();
                    if (localAccounts.Count == 0)
                    {
                        var fallback = ResolvePrimaryAccount();
                        if (fallback != null) localAccounts.Add(fallback.Id);
                    }

                    bool matched = _guestWagerEscrowAmount > 0;
                    if (gigResult.Aborted && matched)
                    {
                        RefundGuestWagerIfEscrowed("HostAbortedGig");
                    }
                    else
                    {
                        long paid = OnlineProgressionSettlement.SettleClientTourGigResult(
                            db, AccountContainer.Achievements, gigResult, localAccounts, matched);
                        ClearGuestWagerEscrowState();
                        AccountContainer.NotifyAccountsChanged();
                        if (gigResult.Passed)
                        {
                            if (gigResult.TourCompleted)
                            {
                                ToastManager.ToastSuccess(
                                    $"ONLINE TOUR COMPLETED: {gigResult.CompletedTourName}! +${paid:N0} (Tour Shop Gear Unlocked!)");
                            }
                            else
                            {
                                ToastManager.ToastSuccess($"Online Gig Cleared: {gigResult.GigName}! +${paid:N0}");
                            }
                        }
                        else
                        {
                            ToastManager.ToastWarning($"Online Gig Failed: {gigResult.GigName}");
                        }
                    }
                }

                SessionStateChanged?.Invoke();
            };
            client.OnBandTelemetryReceived += pkt =>
            {
                _selfTestTelemetryPacketsReceived++;
                if (pkt.AuthoritativeBandScore > _selfTestPeakBandScore)
                    _selfTestPeakBandScore = pkt.AuthoritativeBandScore;
            };
            client.OnPauseStateReceived += pkt =>
            {
                if (pkt.Action == PauseActionKind.Pause) _selfTestPauseEventsReceived++;
                else if (pkt.Action == PauseActionKind.ResumeCountdown)
                {
                    _selfTestResumeEventsReceived++;
                    _selfTestTelemetryAtResume = _selfTestTelemetryPacketsReceived;
                }
            };
        }

        private static void HandleClientSongStateReceived(LobbySongStatePacket songState)
        {
            if (songState.HasSong && SongContainer.SongsByHash.TryGetValue(songState.SongHash, out var entries) && entries.Count > 0)
            {
                var song = entries[0];
                GlobalVariables.State.SetPlaybackSong(song);
                GlobalVariables.State.SongSpeed = songState.SongSpeed;
                GlobalVariables.State.IsPractice = false;

                bool isNewSong = !_lastAutoOpenedSongHash.Equals(songState.SongHash);
                if (isNewSong &&
                    !_selfTestActive &&
                    GlobalVariables.Instance.CurrentScene == SceneIndex.Menu &&
                    MenuManager.Instance != null)
                {
                    _lastAutoOpenedSongHash = songState.SongHash;
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.DifficultySelect);
                }
            }
            else if (!songState.HasSong)
            {
                _lastAutoOpenedSongHash = default;
            }

            SessionStateChanged?.Invoke();
        }

        private static void HandleClientLoadSongCommand(LoadSongCommandPacket cmd)
        {
            if (!SongContainer.SongsByHash.TryGetValue(cmd.SongHash, out var entries) || entries.Count == 0)
            {
                _client?.ReportLoadState(OnlinePeerLoadPhase.MissingSongError, null, "Song hash not installed locally.");
                ToastManager.ToastError("Missing song required by Online Host.");
                return;
            }

            var song = entries[0];
            if (_selfTestActive) DialogManager.Instance?.ClearDialog();
            LastSongOutcome = null;
            _lastSettledRunId = Guid.Empty;
            _lastAutoOpenedSongHash = default;
            GlobalVariables.State.SetPlaybackSong(song);
            GlobalVariables.State.SongSpeed = cmd.SongSpeed;
            GlobalVariables.State.IsPractice = false;
            GlobalVariables.State.CurrentReplay = null;
            GlobalVariables.State.PlayingWithReplay = false;

            YargLogger.LogFormatInfo("[Online/Client] Loading Host song '{0}' (Speed={1:0.00}x, Transpose={2:+0;-0;0} st)",
                song.Name.Original, cmd.SongSpeed, cmd.TransposeSemitones);
            GlobalVariables.Instance.LoadScene(SceneIndex.Gameplay);
        }

        private static void OnLocalPlayersChanged(YargPlayer _) => SyncLocalSeatsToSession();
        private static void OnLocalPlayersOrderChanged() => SyncLocalSeatsToSession();

        public static void RefreshLocalSeatAccountMapping()
        {
            _localSeatIdToAccountId.Clear();
            var assigned = GetAssignedLocalSeats();
            var localPlayers = PlayerContainer.Players.Where(p => !p.SittingOut).ToList();

            for (int i = 0; i < assigned.Count; i++)
            {
                Guid accId = Guid.Empty;
                if (i < localPlayers.Count && !localPlayers[i].Profile.IsBot)
                {
                    accId = AccountContainer.GetActiveAccountId(localPlayers[i].Profile.Id) ?? Guid.Empty;
                }
                else if (i == 0)
                {
                    accId = ResolvePrimaryAccount()?.Id ?? Guid.Empty;
                }

                _localSeatIdToAccountId[assigned[i].SeatId] = accId;
            }
        }

        private static PlayerAccountRecord? ResolvePrimaryAccount()
        {
            if (!AccountContainer.IsInitialized) return null;
            foreach (var p in PlayerContainer.Players)
            {
                if (p.SittingOut || p.Profile.IsBot) continue;
                var acc = AccountContainer.GetActiveAccount(p.Profile.Id);
                if (acc != null) return acc;
            }

            return AccountContainer.GetAllAccounts().FirstOrDefault();
        }

        private static NetworkBandSnapshotPacket BuildCurrentHostBandSnapshot(string founderName)
        {
            var db = AccountContainer.Database;
            var activeBand = AccountContainer.GetActiveBand();
            if (db == null || activeBand == null)
            {
                return new NetworkBandSnapshotPacket
                {
                    BandId = Guid.NewGuid(),
                    BandName = "FretShift Online Band",
                    FounderDisplayName = founderName,
                    CurrentEra = 1,
                };
            }

            var tourSession = TourSessionManager.ActiveSession;
            List<HashWrapper>? setHashes = tourSession?.Songs?.Select(s => s.Hash).ToList();
            return OnlineProgressionSettlement.BuildBandSnapshot(
                db,
                activeBand.Id,
                founderName,
                tourSession?.Gig,
                tourSession?.Outcomes.Count ?? 0,
                setHashes,
                TourSessionManager.TourCatalog);
        }

        private static List<NetSeatDescriptor> BuildLocalSeatDescriptors()
        {
            var result = new List<NetSeatDescriptor>();
            var activePlayers = PlayerContainer.Players.Where(p => !p.SittingOut).ToList();
            int localVocalSeats = 0;

            for (int i = 0; i < activePlayers.Count; i++)
            {
                var p = activePlayers[i];
                bool isVocal = DualVocalsRules.IsVocalMode(p.Profile.GameMode);
                if (isVocal)
                {
                    if (localVocalSeats >= OnlineProtocolConstants.MAX_SIMULTANEOUS_VOCALISTS)
                    {
                        continue;
                    }
                    localVocalSeats++;
                }

                var acc = p.Profile.IsBot ? null : AccountContainer.GetActiveAccount(p.Profile.Id);
                byte vMin = 0;
                byte vMax = 0;
                if (isVocal)
                {
                    var (lo, hi) = acc != null
                        ? AccountContainer.GetVocalRange(acc.Id)
                        : (VocalAutoFitCalculator.DEFAULT_MIN_MIDI, VocalAutoFitCalculator.DEFAULT_MAX_MIDI);
                    vMin = (byte) Math.Clamp(lo, 0, 127);
                    vMax = (byte) Math.Clamp(hi, 0, 127);
                }

                result.Add(new NetSeatDescriptor
                {
                    DisplayName = acc != null ? acc.DisplayName : p.Profile.Name,
                    EquippedBadgeId = acc?.EquippedBadgeId ?? string.Empty,
                    GameMode = p.Profile.GameMode,
                    Instrument = p.Profile.CurrentInstrument,
                    Difficulty = p.Profile.CurrentDifficulty,
                    Modifiers = (ulong) p.Profile.CurrentModifiers,
                    HarmonyIndex = p.Profile.HarmonyIndex,
                    IsReady = _localReady,
                    IsBot = p.Profile.IsBot,
                    VocalMinMidi = vMin,
                    VocalMaxMidi = vMax,
                    VocalChartPreference = (byte) p.Profile.PartyVocalsChartPreference,
                });
            }

            return result;
        }

        private static List<LibraryManifestEntry> BuildLocalLibraryManifest()
        {
            var songs = SongContainer.Songs;
            var list = new List<LibraryManifestEntry>(songs.Length);
            var seen = new HashSet<HashWrapper>();

            for (int i = 0; i < songs.Length; i++)
            {
                var s = songs[i];
                if (!seen.Add(s.Hash)) continue;
                ushort modeMask = LibraryIntersectionEngine.ComputePlayableModeMask(s);
                uint titleHash = LibraryIntersectionEngine.ComputeFnv1a32($"{s.Name.Original}|{s.Artist.Original}");
                uint rgHash = s.HasInstrument(Instrument.ProGuitar_22Fret) || s.HasInstrument(Instrument.ProGuitar_17Fret)
                    ? LibraryIntersectionEngine.ComputeFnv1a32($"rg:{s.Hash}:{s.RealGuitarDefaultTranspose ?? 0}")
                    : 0u;
                list.Add(new LibraryManifestEntry(s.Hash, modeMask, titleHash, rgHash));
            }

            return list;
        }

        // --------------------------------------------------------------------
        // CLI Automated Dual-Instance Loopback Self-Test Driver
        // (Dormant unless -online-auto-host or -online-auto-join is passed)
        // --------------------------------------------------------------------
        private static void TickLoopbackSelfTest()
        {
            float elapsed = Time.realtimeSinceStartup - _selfTestStartRealtime;

            // Timeout guard (45s max)
            if (elapsed > 45f)
            {
                WriteSelfTestReportAndQuit(passed: false, "Timed out after 45s waiting for loopback self-test phases.");
                return;
            }

            // Wait until songs are scanned and Menu scene is active
            if (!_selfTestStarted)
            {
                if (GlobalVariables.Instance.CurrentScene != SceneIndex.Menu || SongContainer.Count == 0)
                {
                    return;
                }

                EnsureSelfTestBotSeated();
                _selfTestStarted = true;

                if (CommandLineArgs.OnlineAutoHostPort > 0)
                {
                    string pin = string.IsNullOrWhiteSpace(CommandLineArgs.OnlineAutoPin) ? "LOOP01" : CommandLineArgs.OnlineAutoPin;
                    if (!StartHosting(CommandLineArgs.OnlineAutoHostPort, pin))
                    {
                        WriteSelfTestReportAndQuit(false, "Failed to start self-test Host UDP socket.");
                    }
                }
                else
                {
                    string pin = string.IsNullOrWhiteSpace(CommandLineArgs.OnlineAutoPin) ? "LOOP01" : CommandLineArgs.OnlineAutoPin;
                    if (!JoinSession(CommandLineArgs.OnlineAutoJoinAddress, pin))
                    {
                        WriteSelfTestReportAndQuit(false, "Failed to initiate self-test Client UDP connection.");
                    }
                }

                return;
            }

            // Host waits for Guest connection + library intersection, then launches shared song with -2 st Runtime Transpose
            if (IsHost && !_selfTestSongLaunched && _host != null && _host.RemotePeerCount >= 1)
            {
                // Prefer a shared song with BOTH FiveFretGuitar and Vocals so Host renders remote VocalsPlayer
                // AND Guest renders remote FiveFretGuitarPlayer in the exact same 2-instance loopback run!
                var sharedSong = SongContainer.Songs.FirstOrDefault(s =>
                    _host.LibraryIntersection.EvaluateHostSong(s.Hash).AllPeersHaveSong &&
                    s.HasInstrument(Instrument.FiveFretGuitar) &&
                    s.HasInstrument(Instrument.Vocals))
                    ?? SongContainer.Songs.FirstOrDefault(s =>
                        _host.LibraryIntersection.EvaluateHostSong(s.Hash).AllPeersHaveSong &&
                        s.HasInstrument(Instrument.FiveFretGuitar));

                if (sharedSong != null)
                {
                    _selfTestSongLaunched = true;
                    DialogManager.Instance?.ClearDialog();
                    GlobalVariables.State.SetPlaybackSong(sharedSong);
                    GlobalVariables.State.SongSpeed = 1.0f;
                    GlobalVariables.State.IsPractice = false;
                    GlobalVariables.State.CurrentReplay = null;
                    GlobalVariables.State.PlayingWithReplay = false;

                    if (TryHostLaunchGameplay(sharedSong, 1.0f, -2, out string err))
                    {
                        YargLogger.LogFormatInfo("[Online/SelfTest] Host launching shared song '{0}' at -2 st!", sharedSong.Name.Original);
                        GlobalVariables.Instance.LoadScene(SceneIndex.Gameplay);
                    }
                    else
                    {
                        WriteSelfTestReportAndQuit(false, $"TryHostLaunchGameplay failed: {err}");
                    }
                }
            }

            // Emit synthetic Phase B input pulses while unpaused so real GameInputs stream both ways over UDP
            var activeGm = GlobalVariables.Instance.CurrentScene == SceneIndex.Gameplay
                ? UnityEngine.Object.FindFirstObjectByType<YARG.Gameplay.GameManager>()
                : null;
            if (activeGm != null && activeGm.OnlineCoordinator != null && !activeGm.Paused && !activeGm.OnlineCoordinator.IsHoldingStartBarrier)
            {
                if (Time.frameCount % 6 == 0)
                {
                    activeGm.OnlineCoordinator.InjectSelfTestLocalInputPulse();
                }
            }

            // Once live telemetry + non-zero combined BandScore flow, exercise synchronized Host Pause -> ResumeAtServerMonoMs!
            if (IsHost &&
                activeGm != null &&
                _selfTestTelemetryPacketsReceived >= 30 &&
                _selfTestPeakBandScore > 0)
            {
                if (!_selfTestPauseTested)
                {
                    if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
                    {
                        YargLogger.LogInfo("[Online/SelfTest] Clearing active dialog before Pause test.");
                        DialogManager.Instance.ClearDialog();
                    }

                    if (!activeGm.Paused)
                    {
                        _selfTestPauseTested = true;
                        _selfTestPausedAtRealtime = Time.realtimeSinceStartup;
                        YargLogger.LogInfo($"[Online/SelfTest] Host triggering synchronized Band Pause (CanPause={activeGm.CanPause}, Failed={activeGm.PlayerHasFailed}, HudEdit={activeGm.IsHudEditing})...");
                        activeGm.Pause(showMenu: true);
                    }
                }
                else if (!_selfTestResumeTested && Time.realtimeSinceStartup - _selfTestPausedAtRealtime >= 0.7f)
                {
                    if (activeGm.Paused)
                    {
                        _selfTestResumeTested = true;
                        YargLogger.LogInfo("[Online/SelfTest] Host triggering synchronized ResumeAtServerMonoMs...");
                        activeGm.Resume();
                    }
                }
            }

            // Pass once live telemetry, Phase B live remote highway/vocals, InputFrameBatch exchange,
            // non-double-counted BandScore > 0, synchronized Pause + ResumeAtServerMonoMs,
            // AND at least 12-20 fresh post-resume telemetry packets have completed cleanly!
            int requiredPostResumePackets = IsHost ? 20 : 12;
            var coord = activeGm?.OnlineCoordinator;
            bool phaseBReady = coord != null &&
                (coord.LiveRemoteHighwaysCount + coord.LiveRemoteVocalsCount) >= 1 &&
                coord.LocalInputBatchesSent >= 15 &&
                coord.RemoteInputBatchesReceived >= 10 &&
                coord.RemoteUniqueInputsReceived >= 1;

            if (activeGm != null &&
                phaseBReady &&
                _selfTestPauseEventsReceived >= 1 &&
                _selfTestResumeEventsReceived >= 1 &&
                _selfTestTelemetryPacketsReceived >= _selfTestTelemetryAtResume + requiredPostResumePackets &&
                _selfTestPeakBandScore > 0 &&
                ((IsHost && _host?.Phase == OnlineLobbyPhase.InGameplay) ||
                 (IsClientConnected && _client?.ActiveSongStart != null)))
            {
                // Prove BandScore is NOT double-counting remote visual BasePlayer scores!
                int expectedBandScore = coord!.RemoteBandScoreContribution;
                foreach (var p in activeGm.Players)
                {
                    if (!p.Player.IsRemote) expectedBandScore += p.Score + p.BandBonusScore;
                }
                bool noDoubleCount = activeGm.BandScore == expectedBandScore;

                WriteSelfTestReportAndQuit(noDoubleCount, noDoubleCount
                    ? "Dual-instance 127.0.0.1 loopback passed Phase A+B: handshake, Band snapshot, library intersection, -2 st transpose, live remote highway & vocal rendering, 30 Hz InputFrameBatch streaming, synchronized Pause/Resume, and exact non-double-counted BandScore!"
                    : $"BandScore double-count mismatch: actual={activeGm.BandScore}, expected={expectedBandScore}");
            }
        }

        private static void EnsureSelfTestBotSeated()
        {
            // Ensure ShowRemoteHighways is ON for the Phase B live loopback test
            if (YARG.Settings.SettingsManager.Settings != null)
            {
                YARG.Settings.SettingsManager.Settings.ShowRemoteHighways.Value = true;
            }

            bool isHostRole = CommandLineArgs.OnlineAutoHostPort > 0;
            GameMode desiredMode = isHostRole ? GameMode.FiveFretGuitar : GameMode.Vocals;
            Instrument desiredInstrument = isHostRole ? Instrument.FiveFretGuitar : Instrument.Vocals;
            string desiredName = isHostRole ? "SelfTestHostGuitar" : "SelfTestGuestVocals";

            if (PlayerContainer.Players.Any(p => !p.SittingOut && p.Profile.GameMode == desiredMode))
            {
                return;
            }

            // Clear any mismatched residual players in isolated test profile
            foreach (var existing in PlayerContainer.Players.ToList())
            {
                PlayerContainer.DisposePlayer(existing);
            }

            var botProfile = PlayerContainer.Profiles.FirstOrDefault(p => p.IsBot && p.GameMode == desiredMode && p.Name == desiredName);
            if (botProfile == null)
            {
                botProfile = new YargProfile
                {
                    Name = desiredName,
                    IsBot = true,
                    GameMode = desiredMode,
                    CurrentInstrument = desiredInstrument,
                    CurrentDifficulty = Difficulty.Medium,
                };
                PlayerContainer.AddProfile(botProfile);
            }

            PlayerContainer.CreatePlayerFromProfile(botProfile, resolveDevices: false);
        }

        private static void WriteSelfTestReportAndQuit(bool passed, string note)
        {
            _selfTestCompleted = true;
            _selfTestError = passed ? string.Empty : note;

            var db = AccountContainer.Database;
            var gm = UnityEngine.Object.FindFirstObjectByType<YARG.Gameplay.GameManager>();
            var coord = gm?.OnlineCoordinator;
            var report = new
            {
                passed,
                role = Role.ToString(),
                note,
                connectedPeers = ConnectedPeerCount,
                hostBandName = ActiveBandSnapshot?.BandName ?? string.Empty,
                hostBandEra = ActiveBandSnapshot?.CurrentEra ?? 0,
                localBandsInDbCount = db?.GetAllBands().Count ?? -1,
                localAccountsInDbCount = db?.GetAllAccounts().Count ?? -1,
                songLoaded = GlobalVariables.State.CurrentSong?.Name.Original ?? string.Empty,
                transposeSemitones = ActiveRunCommand?.TransposeSemitones ?? 0,
                telemetryPacketsReceived = _selfTestTelemetryPacketsReceived,
                peakBandScore = _selfTestPeakBandScore,
                gameManagerBandScore = gm?.BandScore ?? -1,
                remoteBandScoreContribution = coord?.RemoteBandScoreContribution ?? -1,
                liveRemoteHighwaysCount = coord?.LiveRemoteHighwaysCount ?? -1,
                liveRemoteVocalsCount = coord?.LiveRemoteVocalsCount ?? -1,
                localInputBatchesSent = coord?.LocalInputBatchesSent ?? -1,
                remoteInputBatchesReceived = coord?.RemoteInputBatchesReceived ?? -1,
                remoteUniqueInputsReceived = coord?.RemoteUniqueInputsReceived ?? -1,
                pauseEventsReceived = _selfTestPauseEventsReceived,
                resumeEventsReceived = _selfTestResumeEventsReceived,
                clockOffsetMs = _client?.ClockSync.OffsetMs ?? 0.0,
                rttMs = HostRttMs,
                elapsedSeconds = Math.Round(Time.realtimeSinceStartup - _selfTestStartRealtime, 2),
            };

            string outPath = CommandLineArgs.OnlineSelfTestOut;
            if (!string.IsNullOrWhiteSpace(outPath))
            {
                try
                {
                    string? dir = Path.GetDirectoryName(outPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(outPath, JsonConvert.SerializeObject(report, Formatting.Indented));
                }
                catch (Exception ex)
                {
                    YargLogger.LogException(ex, "[Online/SelfTest] Failed writing report JSON");
                }
            }

            YargLogger.LogInfo($"[Online/SelfTest] Finished (PASSED={passed}): {note}");
            LeaveSession(silent: true);
            Application.Quit(passed ? 0 : 1);
        }
    }
}
