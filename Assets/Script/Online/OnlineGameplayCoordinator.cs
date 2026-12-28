#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Engine;
using YARG.Core.Logging;
using YARG.Core.Networking.Protocol;
using YARG.Gameplay;
using YARG.Gameplay.HUD;
using YARG.Gameplay.Player;
using YARG.Menu.ScoreScreen;
using YARG.Player;

namespace YARG.Online
{
    /// <summary>
    /// Attached dynamically to GameManager during active Online Co-Op gameplay (Phase A).
    /// Orchestrates the two-stage AllPeersReady (VenueReady + RealGuitarTuner) start barrier,
    /// 20 Hz telemetry exchange, remote BandScore / BandStars / BandMultiplier / Unisons /
    /// Band Fail &amp; Star Power Rescue / Stem Muting, Pause synchronization, and ScoreScreen cards.
    /// </summary>
    public sealed class OnlineGameplayCoordinator : MonoBehaviour
    {
        private const float TELEMETRY_INTERVAL_SEC = 1f / OnlineProtocolConstants.DEFAULT_TELEMETRY_HZ; // 50ms (20 Hz)

        private GameManager _gameManager = null!;
        private RemoteBandmatesHud? _hud;

        private readonly List<(byte SeatId, BasePlayer Player)> _localSeatBindings = new();
        private readonly Dictionary<byte, NetSeatDescriptor> _remoteSeatsById = new();
        private readonly Dictionary<byte, bool> _remoteStemMuted = new();
        private readonly Dictionary<byte, bool> _localPrevSpActive = new();
        private readonly Dictionary<byte, bool> _localPrevFailed = new();
        private readonly Dictionary<byte, int> _localPrevSpPhrasesHit = new();

        private bool _holdingStartBarrier;
        private int _warmupFramesRemaining = 3;
        private bool _reportedReadyToStart;
        private bool _waitingForScheduledStart;
        private long _scheduledStartLocalMonoMs;
        private bool _waitingForScheduledResume;
        private long _scheduledResumeLocalMonoMs;
        private float _nextTelemetrySendTime;
        private bool _completionSubmitted;

        public int RemoteBandScoreContribution { get; private set; }
        public bool IsHoldingStartBarrier => _holdingStartBarrier;

        public void Initialize(GameManager gameManager)
        {
            _gameManager = gameManager;
            if (!OnlineSessionManager.IsOnline)
            {
                enabled = false;
                return;
            }

            BindLocalAndRemoteSeats();
            RegisterRemoteStemsAndEngineOnlineState();
            SubscribeNetworkEvents();
            OnlineSessionManager.SetLocalActivity(OnlinePeerActivity.InGameplay);

            _hud = gameObject.AddComponent<RemoteBandmatesHud>();
            _hud.Initialize(this);

            // Hold SongRunner at -2.0s via OverridePause until GPU warmup + RealGuitarTuner + AllPeersReady!
            _holdingStartBarrier = true;
            _warmupFramesRemaining = 3;
            _gameManager.OverridePause();

            if (RealGuitarTuner.Active != null)
            {
                ReportLoadPhase(OnlinePeerLoadPhase.TuningInstrument, null);
                _hud.SetBarrierStatus("Tuning Real Guitar — bandmates waiting...");
            }
            else
            {
                _hud.SetBarrierStatus("Warming up stage & syncing band...");
            }
        }

        private void OnDestroy()
        {
            UnsubscribeNetworkEvents();
            if (_holdingStartBarrier && _gameManager != null)
            {
                _holdingStartBarrier = false;
                _gameManager.OverrideResume();
            }
        }

        private void Update()
        {
            if (!OnlineSessionManager.IsOnline || _gameManager == null)
            {
                return;
            }

            // Two-stage GPU warmup + RealGuitarTuner -> ReadyToStart barrier
            if (_holdingStartBarrier && !_reportedReadyToStart)
            {
                if (_warmupFramesRemaining > 0)
                {
                    _warmupFramesRemaining--;
                    return;
                }

                if (RealGuitarTuner.Active == null)
                {
                    ReportReadyWithStarThresholds();
                }
                else
                {
                    _hud?.SetBarrierStatus("Tuning Real Guitar — waiting to start band...");
                }
            }

            // Release synchronized SongRunner start when local monotonic clock reaches target
            if (_holdingStartBarrier && _waitingForScheduledStart)
            {
                long nowMono = GetLocalMonoMs();
                if (nowMono >= _scheduledStartLocalMonoMs)
                {
                    long lateMs = nowMono - _scheduledStartLocalMonoMs;
                    _waitingForScheduledStart = false;
                    _holdingStartBarrier = false;
                    _hud?.SetBarrierStatus(string.Empty);
                    _gameManager.OverrideResume();

                    // Compensate for any main-thread stall (e.g. cold video/shader open) so this peer
                    // catches right back up to the authoritative band timeline instead of drifting late!
                    if (lateMs > 15 && lateMs < 15000)
                    {
                        double compensatedTime = -YARG.Playback.SongRunner.SONG_START_DELAY + (lateMs / 1000.0) * _gameManager.SongSpeed;
                        double maxSafe = Math.Max(0.0, _gameManager.SongLength - 1.0);
                        if (compensatedTime < maxSafe)
                        {
                            _gameManager.SetSongTime(compensatedTime, delayTime: 0);
                            YargLogger.LogWarning($"[Online/Gameplay] Compensated late start barrier (+{lateMs} ms) -> SongTime={compensatedTime:0.000}s");
                        }
                    }
                    else
                    {
                        YargLogger.LogFormatInfo("[Online/Gameplay] Released synchronized SongRunner start (delta={0} ms)", lateMs);
                    }
                }
                else
                {
                    long rem = Math.Max(0, _scheduledStartLocalMonoMs - nowMono);
                    _hud?.SetBarrierStatus($"All players ready! Starting in {rem} ms...");
                }
            }

            // Synchronized ResumeAtServerMonoMs countdown (must run while _gameManager.Paused == true!)
            if (_waitingForScheduledResume)
            {
                long nowMono = GetLocalMonoMs();
                if (nowMono >= _scheduledResumeLocalMonoMs)
                {
                    _waitingForScheduledResume = false;
                    _hud?.SetBarrierStatus(string.Empty);
                    _gameManager.ExecuteNetworkResume();
                    YargLogger.LogInfo($"[Online/Gameplay] Released synchronized Resume (delta={nowMono - _scheduledResumeLocalMonoMs} ms)");
                }
                else
                {
                    long rem = Math.Max(0, _scheduledResumeLocalMonoMs - nowMono);
                    _hud?.SetBarrierStatus($"Resuming band in {rem} ms...");
                }
                return;
            }

            if (_holdingStartBarrier || _gameManager.Paused)
            {
                return;
            }

            CheckAndSendLocalCriticalEvents();

            if (Time.unscaledTime >= _nextTelemetrySendTime)
            {
                _nextTelemetrySendTime = Time.unscaledTime + TELEMETRY_INTERVAL_SEC;
                SendLocalTelemetryTick();
            }
        }

        public void OnLocalSongEnded()
        {
            if (_completionSubmitted || !OnlineSessionManager.IsOnline)
            {
                return;
            }

            _completionSubmitted = true;
            var localResults = new List<FinalSeatScoreSummary>(_localSeatBindings.Count);
            int myPeerId = OnlineSessionManager.IsHost
                ? YARG.Core.Networking.Transport.NetPeerId.Host.Value
                : (OnlineSessionManager.Client?.AssignedPeerId ?? 0);

            for (int i = 0; i < _localSeatBindings.Count; i++)
            {
                var (seatId, bp) = _localSeatBindings[i];
                var profile = bp.Player.Profile;
                string badgeTag = string.Empty;
                if (!profile.IsBot && YARG.Accounts.AccountContainer.IsInitialized)
                {
                    var acc = YARG.Accounts.AccountContainer.GetActiveAccount(profile.Id);
                    var badge = acc != null ? YARG.Accounts.AccountContainer.GetBadgeInfo(acc.EquippedBadgeId) : null;
                    badgeTag = badge?.Tag ?? string.Empty;
                }

                localResults.Add(new FinalSeatScoreSummary
                {
                    SeatId = seatId,
                    OwnerPeerId = myPeerId,
                    DisplayName = profile.Name,
                    EquippedBadgeId = badgeTag,
                    GameMode = profile.GameMode,
                    Instrument = profile.CurrentInstrument,
                    Difficulty = profile.CurrentDifficulty,
                    PersonalScore = bp.Score,
                    BandBonusScore = bp.BandBonusScore,
                    Stars = Mathf.Clamp((int) bp.Stars, 0, 6),
                    Percent = bp.BaseStats.Percent,
                    NotesHit = bp.BaseStats.NotesHit,
                    TotalNotes = bp.BaseStats.TotalNotes,
                    MaxCombo = bp.BaseStats.MaxCombo,
                    IsFc = bp.IsFc,
                    IsScoreValid = bp.Player.IsScoreValid,
                    StarPowerRevives = bp.BaseStats.StarPowerRevives,
                });
            }

            if (OnlineSessionManager.IsHost)
            {
                OnlineSessionManager.Host?.SubmitHostSongCompletion(localResults);
            }
            else if (OnlineSessionManager.IsClientConnected)
            {
                OnlineSessionManager.Client?.SendSongCompletionReport(localResults);
            }
        }

        public void BeginWaitingForOutcome()
        {
            _hud?.SetBarrierStatus("Syncing final band results...");
        }

        public List<PlayerScoreCard> BuildRemoteScoreCards(SongOutcomePacket? explicitOutcome = null)
        {
            var cards = new List<PlayerScoreCard>();
            var outcome = explicitOutcome ?? (OnlineSessionManager.TryGetOutcomeForActiveRun(out var active) ? active : null);
            if (outcome == null) return cards;

            int myPeerId = OnlineSessionManager.IsHost
                ? YARG.Core.Networking.Transport.NetPeerId.Host.Value
                : (OnlineSessionManager.Client?.AssignedPeerId ?? 0);

            foreach (var seat in outcome.AllSeatResults)
            {
                if (seat.OwnerPeerId == myPeerId) continue;

                var stats = YARG.Core.Networking.Sync.OnlineRemoteStatsFactory.CreateStatsForSeat(seat);
                if (stats == null)
                {
                    YargLogger.LogWarning($"[Online/ScoreScreen] Skipping unsupported remote seat mode {seat.GameMode} for {seat.DisplayName}");
                    continue;
                }

                var profile = new YARG.Core.Game.YargProfile
                {
                    Name = string.IsNullOrEmpty(seat.EquippedBadgeId)
                        ? seat.DisplayName
                        : $"{seat.DisplayName} [{seat.EquippedBadgeId}]",
                    GameMode = seat.GameMode,
                    CurrentInstrument = seat.Instrument,
                    CurrentDifficulty = seat.Difficulty,
                };
                var remotePlayer = YargPlayer.CreateRemotePlaceholder(profile);
                cards.Add(new PlayerScoreCard
                {
                    IsHighScore = false,
                    Player = remotePlayer,
                    Stats = stats,
                    IsReplay = true,
                });
            }

            return cards;
        }

        private void BindLocalAndRemoteSeats()
        {
            _localSeatBindings.Clear();
            _remoteSeatsById.Clear();

            var localSeats = OnlineSessionManager.GetAssignedLocalSeats();
            var localPlayers = _gameManager.Players;
            for (int i = 0; i < localPlayers.Count; i++)
            {
                byte seatId = i < localSeats.Count ? localSeats[i].SeatId : (byte) (200 + i);
                _localSeatBindings.Add((seatId, localPlayers[i]));
                _localPrevSpActive[seatId] = false;
                _localPrevFailed[seatId] = false;
                _localPrevSpPhrasesHit[seatId] = 0;
            }

            var remoteSeats = OnlineSessionManager.GetRemoteSeats();
            for (int i = 0; i < remoteSeats.Count; i++)
            {
                _remoteSeatsById[remoteSeats[i].SeatId] = remoteSeats[i];
                _remoteStemMuted[remoteSeats[i].SeatId] = false;
            }
        }

        private void RegisterRemoteStemsAndEngineOnlineState()
        {
            foreach (var remote in _remoteSeatsById.Values)
            {
                _gameManager.RegisterRemoteInstrumentStems(remote.Instrument);
            }

            _gameManager.EngineManager.ConfigureOnlineBand(
                externalBandMemberCount: _remoteSeatsById.Count,
                useOnlineAuthoritativeHappiness: _remoteSeatsById.Count > 0);
        }

        private void ReportReadyWithStarThresholds()
        {
            _reportedReadyToStart = true;
            var infos = new List<SeatLoadStarInfo>(_localSeatBindings.Count);
            for (int i = 0; i < _localSeatBindings.Count; i++)
            {
                var (seatId, bp) = _localSeatBindings[i];
                var container = bp.EngineContainer;
                var info = new SeatLoadStarInfo
                {
                    SeatId = seatId,
                    StarThresholds = container.BaseEngine.StarScoreThresholds ?? new int[6],
                    StarPowerPresence = container.StarPowerPresenceStatus,
                };

                if (container.UnisonPhrases != null)
                {
                    for (int u = 0; u < container.UnisonPhrases.Count; u++)
                    {
                        info.UnisonPhraseStartTicks.Add(container.UnisonPhrases[u].Tick);
                    }
                }

                infos.Add(info);
            }

            ReportLoadPhase(OnlinePeerLoadPhase.ReadyToStart, infos);
            _hud?.SetBarrierStatus("Loaded! Waiting for bandmates...");
        }

        private void ReportLoadPhase(OnlinePeerLoadPhase phase, IReadOnlyList<SeatLoadStarInfo>? seatStars)
        {
            if (OnlineSessionManager.IsHost)
            {
                OnlineSessionManager.Host?.SetHostLoadPhase(phase, seatStars);
            }
            else if (OnlineSessionManager.IsClientConnected)
            {
                OnlineSessionManager.Client?.ReportLoadState(phase, seatStars);
            }
        }

        private static bool IsOnlineNoFailActive()
        {
            var run = OnlineSessionManager.ActiveRunCommand;
            if (run != null)
            {
                return !run.ForceNoSafetyNet && run.NoFailMode != 0;
            }
            return YARG.Settings.SettingsManager.Settings.NoFail.Value != NoFailMode.Off;
        }

        private void SendLocalTelemetryTick()
        {
            int songTimeMs = (int) Math.Round(_gameManager.InputTime * 1000.0);
            bool noFailActive = IsOnlineNoFailActive();
            var snapshots = new List<SeatTelemetrySnapshot>(_localSeatBindings.Count);

            for (int i = 0; i < _localSeatBindings.Count; i++)
            {
                var (seatId, bp) = _localSeatBindings[i];
                var stats = bp.BaseStats;
                var flags = TelemetryFlags.None;
                if (stats.IsStarPowerActive) flags |= TelemetryFlags.IsStarPowerActive;
                bool isFailed = !noFailActive && bp.EngineContainer.Happiness <= 0f;
                if (isFailed) flags |= TelemetryFlags.IsFailed;
                if (bp.IsFc) flags |= TelemetryFlags.IsFcAlive;
                if (bp.Player.IsScoreValid) flags |= TelemetryFlags.ScoreValid;
                bool canMuteStem = bp.Player.Profile.GameMode is not (GameMode.Vocals or GameMode.PartyVocals);
                if (canMuteStem && stats.Combo == 0 && stats.NotesMissed > 0) flags |= TelemetryFlags.IsStemMuted;

                float spFill = bp.BaseEngine.TicksPerFullSpBar > 0
                    ? Mathf.Clamp01(stats.StarPowerTickAmount / (float) bp.BaseEngine.TicksPerFullSpBar)
                    : 0f;

                snapshots.Add(new SeatTelemetrySnapshot
                {
                    SeatId = seatId,
                    SongInputTimeMs = songTimeMs,
                    PersonalScore = bp.Score,
                    PersonalBandBonusScore = bp.BandBonusScore,
                    Combo = stats.Combo,
                    Multiplier = (byte) Math.Clamp(stats.ScoreMultiplier, 1, 16),
                    StarPowerFillByte = (byte) Math.Clamp(Mathf.RoundToInt(spFill * 255f), 0, 255),
                    HappinessByte = (byte) Math.Clamp(Mathf.RoundToInt(bp.EngineContainer.Happiness * 255f), 0, 255),
                    Flags = flags,
                    NotesHit = (ushort) Math.Clamp(stats.NotesHit, 0, ushort.MaxValue),
                    NotesTotalSeen = (ushort) Math.Clamp(stats.NotesHit + stats.NotesMissed, 0, ushort.MaxValue),
                });
            }

            if (OnlineSessionManager.IsHost)
            {
                OnlineSessionManager.Host?.SubmitHostTelemetry(snapshots);
            }
            else if (OnlineSessionManager.IsClientConnected)
            {
                OnlineSessionManager.Client?.SendLocalTelemetry(snapshots);
            }
        }

        private void CheckAndSendLocalCriticalEvents()
        {
            double inputTime = _gameManager.InputTime;
            bool noFailActive = IsOnlineNoFailActive();
            for (int i = 0; i < _localSeatBindings.Count; i++)
            {
                var (seatId, bp) = _localSeatBindings[i];
                bool spNow = bp.BaseStats.IsStarPowerActive;
                if (_localPrevSpActive.TryGetValue(seatId, out bool spPrev) && spNow != spPrev)
                {
                    _localPrevSpActive[seatId] = spNow;
                    SendCriticalEvent(new BandCriticalEventPacket
                    {
                        Kind = BandCriticalEventKind.StarPowerToggle,
                        SeatId = seatId,
                        SongInputTime = inputTime,
                        ParamInt = spNow ? 1 : 0,
                    });
                }

                bool failNow = !noFailActive && bp.EngineContainer.Happiness <= 0f;
                if (_localPrevFailed.TryGetValue(seatId, out bool failPrev) && failNow && !failPrev)
                {
                    _localPrevFailed[seatId] = true;
                    SendCriticalEvent(new BandCriticalEventPacket
                    {
                        Kind = BandCriticalEventKind.PlayerFailed,
                        SeatId = seatId,
                        SongInputTime = inputTime,
                    });
                }
                else if (!failNow)
                {
                    _localPrevFailed[seatId] = false;
                }

                int spHitNow = bp.BaseStats.StarPowerPhrasesHit;
                if (_localPrevSpPhrasesHit.TryGetValue(seatId, out int spHitPrev) && spHitNow > spHitPrev)
                {
                    _localPrevSpPhrasesHit[seatId] = spHitNow;
                    var phrases = bp.EngineContainer.UnisonPhrases;
                    if (phrases != null && phrases.Count > 0)
                    {
                        // Find closest unison phrase to current song time
                        uint bestTick = 0;
                        double bestDist = double.MaxValue;
                        for (int u = 0; u < phrases.Count; u++)
                        {
                            double dist = Math.Abs(phrases[u].TimeEnd - inputTime);
                            if (dist < bestDist)
                            {
                                bestDist = dist;
                                bestTick = phrases[u].Tick;
                            }
                        }

                        if (bestDist <= 1.5 && bestTick > 0)
                        {
                            SendCriticalEvent(new BandCriticalEventPacket
                            {
                                Kind = BandCriticalEventKind.UnisonPhraseHit,
                                SeatId = seatId,
                                SongInputTime = inputTime,
                                ParamInt = (int) bestTick,
                            });
                        }
                    }
                }
            }
        }

        private void SendCriticalEvent(BandCriticalEventPacket evt)
        {
            if (OnlineSessionManager.IsHost)
            {
                OnlineSessionManager.Host?.SubmitHostCriticalEvent(evt);
            }
            else if (OnlineSessionManager.IsClientConnected)
            {
                OnlineSessionManager.Client?.SendCriticalEvent(evt);
            }
        }

        private void SubscribeNetworkEvents()
        {
            if (OnlineSessionManager.Host != null)
            {
                OnlineSessionManager.Host.OnAuthoritativeSongStart += OnHostSongStart;
                OnlineSessionManager.Host.OnTelemetryUpdated += OnBandTelemetryReceived;
                OnlineSessionManager.Host.OnCriticalEvent += OnCriticalEventReceived;
                OnlineSessionManager.Host.OnPauseStateChanged += OnPauseStateReceived;
            }

            if (OnlineSessionManager.Client != null)
            {
                OnlineSessionManager.Client.OnSongStartScheduled += OnClientSongStart;
                OnlineSessionManager.Client.OnBandTelemetryReceived += OnBandTelemetryReceived;
                OnlineSessionManager.Client.OnCriticalEventReceived += OnCriticalEventReceived;
                OnlineSessionManager.Client.OnPauseStateReceived += OnPauseStateReceived;
            }
        }

        private void UnsubscribeNetworkEvents()
        {
            if (OnlineSessionManager.Host != null)
            {
                OnlineSessionManager.Host.OnAuthoritativeSongStart -= OnHostSongStart;
                OnlineSessionManager.Host.OnTelemetryUpdated -= OnBandTelemetryReceived;
                OnlineSessionManager.Host.OnCriticalEvent -= OnCriticalEventReceived;
                OnlineSessionManager.Host.OnPauseStateChanged -= OnPauseStateReceived;
            }

            if (OnlineSessionManager.Client != null)
            {
                OnlineSessionManager.Client.OnSongStartScheduled -= OnClientSongStart;
                OnlineSessionManager.Client.OnBandTelemetryReceived -= OnBandTelemetryReceived;
                OnlineSessionManager.Client.OnCriticalEventReceived -= OnCriticalEventReceived;
                OnlineSessionManager.Client.OnPauseStateReceived -= OnPauseStateReceived;
            }
        }

        private void OnHostSongStart(SongStartPacket pkt)
        {
            ApplyAuthoritativeStarThresholds(pkt.AuthoritativeBandStarThresholds);
            short myOffset = pkt.GetOffsetForPeer(YARG.Core.Networking.Transport.NetPeerId.Host.Value);
            _scheduledStartLocalMonoMs = pkt.BaseStartServerMonoMs + myOffset;
            _waitingForScheduledStart = true;
        }

        private void OnClientSongStart(SongStartPacket pkt, long localScheduledMs)
        {
            ApplyAuthoritativeStarThresholds(pkt.AuthoritativeBandStarThresholds);
            _scheduledStartLocalMonoMs = localScheduledMs;
            _waitingForScheduledStart = true;
        }

        private void ApplyAuthoritativeStarThresholds(int[] thresholds)
        {
            if (thresholds != null && thresholds.Length == 6 && thresholds[4] > 0)
            {
                _gameManager.EngineManager.StarScoreThresholds = (int[]) thresholds.Clone();
            }
        }

        private void OnBandTelemetryReceived(PlayerTelemetryPacket pkt)
        {
            int remoteScoreSum = 0;
            int remoteActiveSp = 0;
            bool anyRemoteFailed = false;

            for (int i = 0; i < pkt.Seats.Count; i++)
            {
                var snap = pkt.Seats[i];
                if (!_remoteSeatsById.TryGetValue(snap.SeatId, out var seatDesc))
                {
                    continue;
                }

                remoteScoreSum += snap.PersonalScore + snap.PersonalBandBonusScore;
                if ((snap.Flags & TelemetryFlags.IsStarPowerActive) != 0) remoteActiveSp++;
                if ((snap.Flags & TelemetryFlags.IsFailed) != 0) anyRemoteFailed = true;

                bool remoteCanMuteStem = seatDesc.GameMode is not (GameMode.Vocals or GameMode.PartyVocals);
                bool mutedNow = remoteCanMuteStem && (snap.Flags & TelemetryFlags.IsStemMuted) != 0;
                if (_remoteStemMuted.TryGetValue(snap.SeatId, out bool mutedPrev) && mutedNow != mutedPrev)
                {
                    _remoteStemMuted[snap.SeatId] = mutedNow;
                    foreach (var stem in seatDesc.Instrument.ToSongStems())
                    {
                        _gameManager.ChangeStemMuteState(stem, mutedNow);
                    }
                }
            }

            RemoteBandScoreContribution = remoteScoreSum;
            _gameManager.EngineManager.SetRemoteStarPowerCount(remoteActiveSp, _gameManager.InputTime);
            _gameManager.EngineManager.SetOnlineAuthoritativeHappiness(
                pkt.AuthoritativeBandHappinessByte / 255f,
                anyRemoteFailed);

            _hud?.RefreshFromTelemetry(pkt, _remoteSeatsById);
        }

        private void OnCriticalEventReceived(BandCriticalEventPacket evt)
        {
            switch (evt.Kind)
            {
                case BandCriticalEventKind.UnisonAwarded:
                    _gameManager.EngineManager.AwardExternalUnisonBonus(evt.SongInputTime);
                    break;
                case BandCriticalEventKind.BandReviveBroadcast:
                    _gameManager.EngineManager.RevivePlayer();
                    break;
                case BandCriticalEventKind.BandSongFailed:
                    _gameManager.EngineManager.TriggerAuthoritativeOnlineSongFail();
                    break;
            }
        }

        private void OnPauseStateReceived(PauseStatePacket pkt)
        {
            switch (pkt.Action)
            {
                case PauseActionKind.Pause:
                    _waitingForScheduledResume = false;
                    _hud?.SetBarrierStatus(string.Empty);
                    _gameManager.ExecuteNetworkPause(showMenu: true);
                    break;
                case PauseActionKind.ResumeCountdown:
                {
                    long localTargetMs;
                    if (OnlineSessionManager.IsHost)
                    {
                        localTargetMs = pkt.ResumeAtServerMonoMs > 0 ? pkt.ResumeAtServerMonoMs : GetLocalMonoMs();
                    }
                    else if (OnlineSessionManager.Client != null &&
                             OnlineSessionManager.Client.ClockSync.HasSync &&
                             pkt.ResumeAtServerMonoMs > 0)
                    {
                        localTargetMs = OnlineSessionManager.Client.ClockSync.HostTimeToLocalMonoMs(pkt.ResumeAtServerMonoMs);
                    }
                    else
                    {
                        localTargetMs = GetLocalMonoMs() + 150;
                    }

                    _scheduledResumeLocalMonoMs = localTargetMs;
                    _waitingForScheduledResume = true;
                    _gameManager.HidePauseMenusForNetworkResume();
                    break;
                }
                case PauseActionKind.AbortToMenu:
                    _waitingForScheduledResume = false;
                    if (OnlineSessionManager.IsClient)
                    {
                        _gameManager.ExecuteNetworkAbortToMenu();
                    }
                    break;
            }
        }

        private static long GetLocalMonoMs()
        {
            if (OnlineSessionManager.Host != null) return OnlineSessionManager.Host.MonotonicTimeMs;
            if (OnlineSessionManager.Client != null) return OnlineSessionManager.Client.MonotonicTimeMs;
            return 0;
        }
    }
}
