using YARG.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using YARG.Accounts;
using YARG.Core.Audio;
using YARG.Core.Chart;
using YARG.Core.Engine;
using YARG.Core.Game;
using YARG.Core.Input;
using YARG.Core.Logging;
using YARG.Core.Replays;
using YARG.Core.Replays.Analyzer;
using YARG.Core.Song;
using YARG.Gameplay.HUD;
using YARG.Gameplay.Player;
using YARG.Gameplay.Visuals;
using YARG.Input;
using YARG.Integration;
using YARG.Localization;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;
using YARG.Menu.ScoreScreen;
using YARG.Playback;
using YARG.Player;
using YARG.Playlists;
using YARG.Replays;
using YARG.Scores;
using YARG.Settings;
using YARG.Settings.Types;
using YARG.Song;
using YARG.Tour;
using YARG.Venue.Characters;
using YARG.Venue.VenueCamera;

namespace YARG.Gameplay
{
    [DefaultExecutionOrder(-1)]
    public partial class GameManager : MonoBehaviour
    {
        public const double SONG_START_DELAY = SongRunner.SONG_START_DELAY;
        public const double SONG_END_DELAY = SONG_START_DELAY;

        public const double PAUSE_REWIND_LENGTH   = 1;
        public const double MAXIMUM_REWIND_TIME   = 3;
        public const double MAXIMUM_REWIND_WINDOW = 20;

        public const float TRACK_SPACING_X = 100f;


        public bool IsSeekingReplay;

        [Header("References")]
        [SerializeField]
        private TrackViewManager _trackViewManager;
        [SerializeField]
        private ReplayController _replayController;
        [SerializeField]
        private PauseMenuManager _pauseMenu;
        [SerializeField]
        private DraggableHudManager _draggableHud;

        [SerializeField]
        private LyricBar _lyricBar;

        [SerializeField]
        private FailMeter _failMeter;

        [SerializeField]
        private UnisonDisplay _unisonDisplay;

        public UnisonDisplay UnisonDisplay => _unisonDisplay;

        [SerializeField]
        private BREBox _breBox;

        [field: SerializeField]
        public VocalTrack VocalTrack { get; private set; }

        /// <summary>
        /// Equal to either <see cref="PlayerContainer.Players"/> or the players in the replay.
        /// </summary>
        public IReadOnlyList<YargPlayer> YargPlayers { get; private set;}

        private List<BasePlayer> _players;

        public int TotalPlayers           => _players?.Count ?? 0;
        public int ActivePlayerCount      => _players?.Count(player => player.IsActive) ?? 0;
        public int LocalActivePlayerCount => _players?.Count(player => player.IsActive && !player.Player.IsRemote) ?? 0;
        public int HumanPlayerCount       => _players?.Count(player => !player.IsBot) ?? 0;

        public bool IsMultiplayerOvershellActive => GameplayOvershellRules.IsMultiplayerOvershellActive(
            IsReplay,
            IsPractice,
            PlayerHasFailed,
            YARG.Online.OnlineSessionManager.IsOnline,
            HumanPlayerCount);

        /// <summary>
        /// True when Local Multiplayer paused the song because one or more track/vocal overshells
        /// opened with <c>Settings.PauseOnMenuOpen</c> enabled (without pushing the full-screen Pause sheet).
        /// </summary>
        public bool IsPausedByTrackOvershell { get; private set; }

        public bool HasAnyPlayerMenuOpen => _players != null && _players.Any(player => player.IsPlayerMenuOpen);

        public bool ShouldPauseOnTrackOvershellOpen => GameplayOvershellRules.ShouldPauseOnOvershellOpen(
            YARG.Online.OnlineSessionManager.IsOnline,
            SettingsManager.Settings.PauseOnMenuOpen.Value);

        public bool CanOpenTrackOvershell => !PlayerHasFailed && !IsHudEditing && !_onlineEndSongWaiting &&
            !DialogManager.Instance.IsDialogShowing &&
            (!IsPractice || PracticeManager.HasSelectedSection) &&
            (!Paused || IsPausedByTrackOvershell) &&
            !_pauseMenu.IsOpen;

        public bool IsSongStarted { get; private set; } = false;

        private bool _censorshipEnabled;
        private SongRunner _songRunner;
        private float _appliedSongSpeed = float.NaN;
        private bool _onlineEndSongWaiting;
        private float _onlineEndSongDeadlineRealtime;
        private ReplayInfo _pendingOnlineReplayInfo;
        private bool _applyingNetworkPauseState;
        private bool _suppressOvershellResumeOnClose;

        /// <remarks>
        /// This is not initialized on awake, but rather, in
        /// <see cref="GameplayBehaviour.OnChartLoaded"/>.
        /// </remarks>
        public BeatEventHandler BeatEventHandler { get;    private set; }
        public CrowdEventHandler CrowdEventHandler  { get; private set; }
        public CameraManager     VenueCameraManager { get; private set; }
        public CharacterManager  VenueCharacterManager { get; private set; }

        public PracticeManager  PracticeManager  { get; private set; }
        public BackgroundManager BackgroundManager { get; private set; }
        public EngineManager EngineManager { get; private set; }

        /// <summary>
        /// Isolated EngineManager for Phase B live remote visual highways &amp; vocal tracks.
        /// Keeps remote visual engines completely decoupled from local BandScore, BandStars,
        /// UnisonEvents, and OnSongFailed so packet loss on a remote lane can never fail the band.
        /// </summary>
        public EngineManager RemoteEngineManager { get; private set; }

        public EngineManager GetEngineManagerFor(YargPlayer player) =>
            player != null && player.IsRemote ? RemoteEngineManager : EngineManager;

        public SongEntry Song  { get; private set; }
        public SongChart    Chart { get; private set; }

        /// <summary>
        /// Active runtime song key shift in semitones (-6..+6), resolved from per-song saved override
        /// or realguitar.json defaultTranspose (always 0 during replays).
        /// </summary>
        public int SongTransposeSemitones { get; private set; }

        // For clarity, try to avoid using these properties inside GameManager itself
        // These are just to expose properties from the song runner to the outside
        /// <inheritdoc cref="SongRunner.SongTime"/>
        public double SongTime => _songRunner.SongTime;

        /// <inheritdoc cref="SongRunner.VisualTime"/>
        public double VisualTime => _songRunner.VisualTime;

        /// <inheritdoc cref="SongRunner.InputTime"/>
        public double InputTime => _songRunner.InputTime;

        /// <inheritdoc cref="SongRunner.SongSpeed"/>
        public float SongSpeed => _songRunner.SongSpeed;

        /// <inheritdoc cref="SongRunner.IsAudioSyncCorrectionActive"/>
        public bool IsAudioSyncCorrectionActive => _songRunner.IsAudioSyncCorrectionActive;

        /// <inheritdoc cref="SongRunner.Started"/>
        public bool Started => _songRunner?.Started ?? false;

        /// <inheritdoc cref="SongRunner.Paused"/>
        public bool Paused => _songRunner?.Paused ?? true;

        public bool CanPause => !Paused && !PlayerHasFailed && !IsHudEditing && !_onlineEndSongWaiting &&
            !DialogManager.Instance.IsDialogShowing &&
            (!IsPractice || PracticeManager.HasSelectedSection);

        /// <summary>
        /// The current song's specific offset (in milliseconds), editable from the pause menu
        /// and by <see cref="Helpers.AutoCalibrator"/>. Backed by <see cref="Song.SongOffsetContainer"/>.
        /// </summary>
        public IntSetting SongOffsetOverride { get; private set; }

        /// <summary>
        /// Set when we are in the middle of resuming, but have not yet fully resumed
        /// </summary>
        public bool Rewinding { get; private set; }

        public double SongLength { get; private set; }

        public bool IsPractice      { get; private set; }

        public bool IsReplay => ReplayInfo != null && !GlobalVariables.State.PlayingWithReplay;

        public int BandScore
        {
            get => EngineManager.Score;
            set => EngineManager.Score = value;
        }

        public int BandCombo
        {
            get => EngineManager.Combo;
            set => EngineManager.Combo = value;
        }

        public float BandStars => EngineManager.Stars;

        public int BandMultiplier => EngineManager.BandMultiplier;

        public double FirstNoteTime { get; private set; }
        public double LastNoteTime  { get; private set; }

        public ReplayInfo ReplayInfo { get; private set; }
        public ReplayData ReplayData { get; private set; }

        public bool ReplaySaveInhibited { get; set; }

        public List<PauseInfo> PauseInfo { get; } = new List<PauseInfo>();

        public IReadOnlyList<BasePlayer> Players => _players;

        public bool IsHudEditing => _draggableHud.EditMode;

        private int? _pauseInputHandledFrame;

        public int StarPowerActivations { get; private set; } = 0;

        private bool _isReplaySaved;
        private int _originalSleepTimeout;

        private StemMixer _mixer;
        public  StemMixer  Mixer => _mixer;

        private MetronomeScheduler _metronomeScheduler;
        private CrowdClapScheduler _crowdClapScheduler;

        private List<double> _frameTimes;

        private double _pauseTime;
        private double _rewindLimit = double.MinValue;
        private bool   _resumeInProgress;
        private bool   _autoCalibrateVideoOnPause;
        private double _preFadeOutVolume = DEFAULT_VOLUME;

        public bool PlayingAShow => Setlist.IsPlaying;

        private BandComboType _bandComboType;

        private IEnumerable<BasePlayer> ActivePlayers      => _players.Where(player => player.IsActive);
        private IEnumerable<BasePlayer> LocalActivePlayers => _players.Where(player => player.IsActive && !player.Player.IsRemote);
        private        bool HasBots            => LocalActivePlayers.Any(player => player.IsBot);
        private static bool SaveScoresWithBots => SettingsManager.Settings.SaveScoresWithBots.Value;

        private Action<EngineManager.EngineContainer, double> _updateUnisonParticipant;

        private YARG.Online.OnlineGameplayCoordinator _onlineCoordinator;
        public YARG.Online.OnlineGameplayCoordinator OnlineCoordinator => _onlineCoordinator;

        private void Awake()
        {
            // Set references
            PracticeManager = GetComponent<PracticeManager>();
            BackgroundManager = GetComponent<BackgroundManager>();
            EngineManager = new EngineManager();
            RemoteEngineManager = new EngineManager();
            _updateUnisonParticipant = UpdateUnisonParticipant;

            YargPlayers = PlayerContainer.Players;

            Song = GlobalVariables.State.CurrentSong;
            ReplayInfo = GlobalVariables.State.CurrentReplay;
            IsPractice = GlobalVariables.State.IsPractice && ReplayInfo == null;
            _bandComboType = SettingsManager.Settings.BandComboTypeSetting.Value;
            SongTransposeSemitones = ReplayInfo != null
                ? 0
                : YARG.Online.OnlineSessionManager.GetActiveTransposeOrDefault(Song);
            if (SongTransposeSemitones != 0 || YARG.Online.OnlineSessionManager.IsOnline)
            {
                // Replays do not store runtime transposition or Phase A online remote metadata
                ReplaySaveInhibited = true;
                if (SongTransposeSemitones != 0)
                {
                    YargLogger.LogFormatInfo("Runtime song key shift active: {0:+0;-0} semitones", SongTransposeSemitones);
                }
            }

            Navigator.Instance.PopAllSchemes();
            GameStateFetcher.SetSongEntry(Song);

            if (Song is null)
            {
                YargLogger.LogError("Null song set when loading gameplay!");

                GlobalVariables.Instance.LoadScene(SceneIndex.Menu);
                return;
            }

            // Hide vocals track (will be shown when players are initialized)
            VocalTrack.gameObject.SetActive(false);

            // Prevent screen from sleeping
            _originalSleepTimeout = Screen.sleepTimeout;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            // Update countdown display style from global settings
            CountdownDisplay.DisplayStyle = SettingsManager.Settings.CountdownDisplay.Value;

            _frameTimes = new List<double>();
        }

        private void OnDestroy()
        {
            YargLogger.LogInfo("Exiting song");

            // Unsubscribe from other events
            SettingsManager.Settings.NoFail.OnChange -= OnNoFailModeChanged;
            EngineManager.OnSongFailed -= OnSongFailed;
            EngineManager.OnCodaStart -= StartCoda;
            EngineManager.OnCodaEnd -= EndCoda;
            EngineManager.OnUnisonPhraseSuccess -= OnUnisonPhraseSuccess;

            // Stop playback-owned work before teardown callbacks touch the mixer or UI.
            _metronomeScheduler?.Dispose();
            _crowdClapScheduler?.Dispose();
            _songRunner?.Dispose();

            _volumeTween?.Kill();

            // Restore stem volumes and effects to their original state while the mixer is still valid.
            foreach (var (stem, state) in _stemStates)
            {
                GlobalAudioHandler.SetVolumeSetting(stem, state.Volume);
                GlobalAudioHandler.SetReverbSetting(stem, false);
                GlobalAudioHandler.SetWhammyPitchSetting(stem, 0f);
            }

            DisposeDebug();

            // Scene teardown can destroy this object before GameManager.OnDestroy runs.
            if (_pauseMenu != null)
            {
                _pauseMenu.PopAllMenus();
            }

            // Crowd teardown stops SFX through GlobalAudioHandler, so it must happen while audio is initialized.
            CrowdEventHandler?.Dispose();

            _mixer?.Dispose();

            BackgroundManager.Dispose();

            // Reset the time scale back, as it would be 0 at this point (because of pausing)
            Time.timeScale = 1f;

            // Reset sleep timeout setting
            Screen.sleepTimeout = _originalSleepTimeout;
        }

        public void AwardUnisonBonuses(double inputTime)
        {
            EngineManager.AwardUnisonBonuses(inputTime, _updateUnisonParticipant);
        }

        private void UpdateUnisonParticipant(EngineManager.EngineContainer engineContainer, double decisionInputTime)
        {
            foreach (var player in _players)
            {
                if (player.EngineContainer == engineContainer)
                {
                    player.UpdateEngine(decisionInputTime);
                }
            }
        }

        private void Update()
        {
            if (_onlineEndSongWaiting)
            {
                TickOnlineEndSongWait();
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                // Pause/unpause (Online Guests open their own non-pausing personal overshell)
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    if (IsPausedByTrackOvershell)
                    {
                        CloseAllPlayerMenus(immediate: false);
                    }
                    else if (GameplayOvershellRules.ShouldGuestEscapeOpenOvershell(
                        YARG.Online.OnlineSessionManager.IsOnline,
                        YARG.Online.OnlineSessionManager.IsClient,
                        IsReplay,
                        IsPractice,
                        PlayerHasFailed))
                    {
                        if (HasAnyPlayerMenuOpen)
                        {
                            CloseAllPlayerMenus(immediate: false);
                        }
                        else
                        {
                            TryOpenLocalOvershellFromEscape();
                        }
                    }
                    else
                    {
                        TogglePause();
                    }
                }

                // Toggle debug text
                if (keyboard.ctrlKey.isPressed && keyboard.tabKey.wasPressedThisFrame)
                {
                    ToggleDebugEnabled();
                }
            }

            // Skip the rest if paused
            if (_songRunner.Paused)
            {
                return;
            }

            // Update handlers
            _songRunner.Update();

            ApplySongSpeed();
            BeatEventHandler.Update(_songRunner.SongTime, _songRunner.VisualTime);
            CrowdEventHandler?.Update(_songRunner.SongTime);

            // Update players
            if (Started && !Paused && !Rewinding)
            {
                AwardUnisonBonuses(InputTime);
            }

            foreach (var player in _players)
            {
                player.GameplayUpdate();
            }

            int totalScore = _onlineCoordinator != null ? _onlineCoordinator.RemoteBandScoreContribution : 0;
            foreach (var player in _players)
            {
                if (player.Player.IsRemote) continue;
                totalScore += player.Score;
                totalScore += player.BandBonusScore;
            }

            if (GlobalVariables.VerboseReplays)
            {
                _frameTimes.Add(_songRunner.InputTime);
            }

            if (IsPostFailFreePlay)
            {
                BandScore = _frozenBandScore;
            }
            else
            {
                BandScore = totalScore;
                EngineManager.UpdateStars();
            }

            // End song if needed (required for the [end] event)
            if (_songRunner.SongTime >= SongLength)
            {
                if (EndSong())
                {
                    return;
                }
            }
        }


        public void SetSongTime(double time, double delayTime = SONG_START_DELAY)
        {
            _songRunner.SetSongTime(time, delayTime);
            ApplySongSpeed();

            BeatEventHandler.Reset();
            BackgroundManager.SetTime(GetVideoPlaybackTime());
            VenueCameraManager?.ResetTime(time);
            VenueCharacterManager?.ResetTime(time);
            SongTimeSet?.Invoke(time);
            if (_lyricBar.gameObject.activeSelf)
            {
                _lyricBar.SetSongTime(time);
            }

            if (_unisonDisplay.gameObject.activeSelf)
            {
                _unisonDisplay.SetSongTime(time);
            }
        }

        public void SetSongSpeed(float speed)
        {
            _songRunner.SetSongSpeed(speed);
            ApplySongSpeed();
        }

        public int GetMixerFFTData(float[] buffer, int fftSize, bool complex)
        {
            return _mixer.GetFFTData(buffer, fftSize, complex);
        }

        public int GetMixerSampleData(float[] buffer)
        {
            return _mixer.GetSampleData(buffer);
        }

        public void AdjustSongSpeed(float deltaSpeed)
        {
            _songRunner.AdjustSongSpeed(deltaSpeed);

            ApplySongSpeed();
        }

        public void AdjustSongSpeedInPlace(float deltaSpeed)
        {
            _songRunner.AdjustSongSpeedInPlace(deltaSpeed);

            ApplySongSpeed();
        }

        private void ApplySongSpeed()
        {
            float speed = _songRunner.SongSpeed;
            if (Mathf.Approximately(speed, _appliedSongSpeed))
            {
                return;
            }

            _appliedSongSpeed = speed;

            // Only scale the player speed in practice.
            if (IsPractice && _players != null)
            {
                float engineSpeed = speed >= 1 ? speed : 1;
                foreach (var player in _players)
                {
                    player.BaseEngine.SetSpeed(engineSpeed);
                }
            }

            BackgroundManager.SetSpeed(speed);
        }

        public void Pause(bool showMenu = true)
        {
            if (!_applyingNetworkPauseState && YARG.Online.OnlineSessionManager.IsOnline && _onlineCoordinator != null)
            {
                if (_onlineCoordinator.IsHoldingStartBarrier || _onlineEndSongWaiting)
                {
                    return;
                }

                if (YARG.Online.OnlineSessionManager.IsClient)
                {
                    YARG.Online.OnlineSessionManager.Client?.RequestBandPause(SongTime);
                    return;
                }
            }

            _songRunner.Pause();
            PauseCore(showMenu);

            if (!_applyingNetworkPauseState && YARG.Online.OnlineSessionManager.IsHost && _onlineCoordinator != null &&
                !_onlineCoordinator.IsHoldingStartBarrier && !_onlineEndSongWaiting)
            {
                YARG.Online.OnlineSessionManager.Host?.HostPauseSong(SongTime);
            }
        }

        public void ExecuteNetworkPause(bool showMenu = true)
        {
            if (Paused)
            {
                if (showMenu && !_pauseMenu.IsOpen)
                {
                    PauseCore(showMenu: true);
                }
                return;
            }

            _applyingNetworkPauseState = true;
            try
            {
                _songRunner.Pause();
                PauseCore(showMenu);
            }
            finally
            {
                _applyingNetworkPauseState = false;
            }
        }

        public void HidePauseMenusForNetworkResume()
        {
            IsPausedByTrackOvershell = false;
            _pauseMenu.PopAllMenus();
            CloseAllPlayerMenusSuppressingOvershellResume(immediate: true);
        }

        public void PauseForTrackOvershell()
        {
            if (!ShouldPauseOnTrackOvershellOpen || IsPausedByTrackOvershell || Paused || _pauseMenu.IsOpen)
            {
                return;
            }

            _songRunner.Pause();
            PauseCore(showMenu: false);
            IsPausedByTrackOvershell = true;
        }

        public void NotifyTrackOvershellClosed(bool immediate)
        {
            if (_suppressOvershellResumeOnClose || !IsPausedByTrackOvershell || _pauseMenu.IsOpen || HasAnyPlayerMenuOpen)
            {
                return;
            }

            IsPausedByTrackOvershell = false;
            if (immediate)
            {
                if (_songRunner != null && _songRunner.Paused)
                {
                    _songRunner.Resume();
                    ResumeCore();
                }
            }
            else
            {
                Resume();
            }
        }

        public void EscalateOvershellToStudioPause()
        {
            if (!GameplayOvershellRules.CanEscalateToStudioPause(
                YARG.Online.OnlineSessionManager.IsOnline,
                IsReplay) ||
                PlayerHasFailed ||
                _pauseMenu.IsOpen)
            {
                return;
            }

            bool wasOvershellPaused = IsPausedByTrackOvershell;
            CloseAllPlayerMenusSuppressingOvershellResume(immediate: true);
            IsPausedByTrackOvershell = false;

            if (wasOvershellPaused)
            {
                PauseCore(showMenu: true, overridePause: true);
            }
            else if (CanPause)
            {
                Pause(showMenu: true);
            }
        }

        public void RequestRestartFromOvershell()
        {
            CloseAllPlayerMenusSuppressingOvershellResume(immediate: true);
            IsPausedByTrackOvershell = false;
            _pauseMenu.Restart();
        }

        public void RequestQuitToMenuFromOvershell()
        {
            if (TourSessionManager.HasActiveGig)
            {
                TourDialogs.ShowForfeitGigConfirmation(() =>
                {
                    CloseAllPlayerMenusSuppressingOvershellResume(immediate: true);
                    IsPausedByTrackOvershell = false;
                    ForceQuitSong();
                });
                return;
            }

            CloseAllPlayerMenusSuppressingOvershellResume(immediate: true);
            IsPausedByTrackOvershell = false;
            ForceQuitSong();
        }

        private void TryOpenLocalOvershellFromEscape()
        {
            if (_players == null || !CanOpenTrackOvershell)
            {
                return;
            }

            for (int i = 0; i < _players.Count; i++)
            {
                var p = _players[i];
                if (p.IsActive && !p.IsBot && !p.Player.IsRemote && p.TryOpenPlayerMenuFromSystem())
                {
                    return;
                }
            }
        }

        private void CloseAllPlayerMenusSuppressingOvershellResume(bool immediate)
        {
            _suppressOvershellResumeOnClose = true;
            try
            {
                CloseAllPlayerMenus(immediate);
            }
            finally
            {
                _suppressOvershellResumeOnClose = false;
            }
        }

        public void ExecuteNetworkResume()
        {
            if (!Paused)
            {
                return;
            }

            _applyingNetworkPauseState = true;
            try
            {
                Resume();
            }
            finally
            {
                _applyingNetworkPauseState = false;
            }
        }

        public void ExecuteNetworkAbortToMenu()
        {
            _applyingNetworkPauseState = true;
            try
            {
                GlobalVariables.State = PersistentState.Default;
                GlobalVariables.Instance.LoadScene(SceneIndex.Menu);
            }
            finally
            {
                _applyingNetworkPauseState = false;
            }
        }

        private void PauseCore(bool showMenu, bool overridePause = false)
        {
            if (showMenu)
            {
                IsPausedByTrackOvershell = false;
                CloseAllPlayerMenusSuppressingOvershellResume(immediate: true);

                if (!GlobalVariables.State.PlayingWithReplay && ReplayInfo != null)
                {
                    _pauseMenu.PushMenu(PauseMenuManager.Menu.ReplayPause);
                }
                else if (PlayerHasFailed)
                {
                    _pauseMenu.PushMenu(PauseMenuManager.Menu.FailPause);
                }
                else if (IsPractice)
                {
                    _pauseMenu.PushMenu(PauseMenuManager.Menu.PracticePause);
                }
                else if (PlayingAShow)
                {
                    _pauseMenu.PushMenu(PauseMenuManager.Menu.SetlistPause);
                }
                else
                {
                    _pauseMenu.PushMenu(PauseMenuManager.Menu.QuickPlayPause);
                }
            }

            // Pause the background/venue
            Time.timeScale = 0f;
            GameStateFetcher.SetPaused(true);

            // This uses the raw input update time because it keeps running during the pause
            // allowing us to accurately calculate the length of the pause later
            bool recordsPause = !Rewinding && !IsReplay && !overridePause;
            if (recordsPause)
            {
                // Save state about the pause
                _pauseTime = InputManager.InputUpdateTime;
                var pauseInfo = new PauseInfo
                {
                    PauseTime = SongTime,
                    PauseLength = 0
                };
                PauseInfo.Add(pauseInfo);

                // Calculate the rewind limit now so it can't be overwritten if the user pauses again before completion
                var rewindTime = Math.Max(SongTime - PAUSE_REWIND_LENGTH, _rewindLimit);
                _rewindLimit = rewindTime;
            }

            // Where the resume's rewind will put the video. Practice and replays resume without
            // rewinding.
            double? videoParkTime = recordsPause && !IsPractice
                ? GetVideoPlaybackTime(_songRunner.GetVisualTime(_rewindLimit))
                : null;
            BackgroundManager.SetPaused(true, videoParkTime);

            _autoCalibrateVideoOnPause = SettingsManager.Settings.AutoCalibrateVideo.Value;

            // Pause any audio samples that are currently playing
            GlobalAudioHandler.PauseAllSfx();

            // Allow sleeping
            Screen.sleepTimeout = _originalSleepTimeout;
        }

        public bool PlayerHasFailed { get; set; } = false;
        public bool IsPostFailFreePlay { get; private set; } = false;
        private int _frozenBandScore;

        public async void Resume(double? rewindDuration = null)
        {
            // In Online Co-Op, Host schedules a synchronized ResumeAtServerMonoMs countdown for everyone;
            // Guests cannot resume independently without the Host.
            if (!_applyingNetworkPauseState && YARG.Online.OnlineSessionManager.IsOnline && _onlineCoordinator != null)
            {
                if (YARG.Online.OnlineSessionManager.IsHost)
                {
                    if (!_resumeInProgress)
                    {
                        YARG.Online.OnlineSessionManager.Host?.HostResumeSong(SongTime);
                    }
                    return;
                }

                if (YARG.Online.OnlineSessionManager.IsClient)
                {
                    ToastManager.ToastInformation("Only the Online Host can resume the band.");
                    return;
                }
            }

            // We don't rewind in practice mode or in replay, so we can skip all the BS
            IsPausedByTrackOvershell = false;
            if (IsPractice || IsReplay)
            {
                _pauseInputHandledFrame = Time.frameCount;
                _pauseMenu.PopAllMenus();
                _songRunner.Resume();
                CloseAllPlayerMenusSuppressingOvershellResume(immediate: true);
                ResumeCore();
                return;
            }

            if (_resumeInProgress)
            {
                return;
            }

            _resumeInProgress = true;
            Rewinding = true;

            // If AutoCalibrateVideo changed while paused, fade the mixer accordingly
            bool autoCalibrateVideoEnabled = SettingsManager.Settings.AutoCalibrateVideo.Value;
            bool didChangeWhilePaused = autoCalibrateVideoEnabled != _autoCalibrateVideoOnPause;
            if (didChangeWhilePaused)
            {
                if (autoCalibrateVideoEnabled)
                {
                    _preFadeOutVolume = _mixer.GetVolume();
                    _mixer.FadeOut(SONG_START_DELAY);
                }
                else
                {
                    _mixer.FadeIn(_preFadeOutVolume, SONG_START_DELAY);
                }
            }

            // try block is here so we can ensure that _resumeInProgress always gets reset
            try
            {
                _pauseMenu.PopAllMenus();
                CloseAllPlayerMenusSuppressingOvershellResume(immediate: true);
                Time.timeScale = 1f;

                // Update the last PauseInfo with the pause length
                var currentPause = PauseInfo[^1];
                currentPause.PauseLength = InputManager.InputUpdateTime - _pauseTime;
                PauseInfo[^1] = currentPause;

                // Don't allow rewinding past the rewind limit, unless a duration was explicitly passed to the resume function
                var rewindSeconds = Math.Max(0, rewindDuration ?? SongTime - _rewindLimit);
                if (rewindSeconds == PAUSE_REWIND_LENGTH)
                {
                    GlobalAudioHandler.PlaySoundEffect(SfxSample.Rewind);
                }

                var canceled = await RewindAndResume(rewindSeconds);

                if (canceled)
                {
                    return;
                }

                ResumeCore();
            }
            finally
            {
                _resumeInProgress = false;
            }
        }

        public void UpdateCalibration()
        {
            _songRunner.UpdateCalibration();
        }

        public void ResumeCore()
        {
            if (_draggableHud.EditMode)
            {
                SetEditHUD(false);
            }

            if (!Rewinding)
            {
                _pauseMenu.PopAllMenus();
            }

            if (_songRunner.SongTime >= SongLength + SONG_END_DELAY)
            {
                return;
            }

            // Unpause the background/venue
            Time.timeScale = 1f;
            BackgroundManager.SetPaused(false);
            GameStateFetcher.SetPaused(false);

            // Unpause any audio samples that are currently playing
            GlobalAudioHandler.ResumeAllSfx();

            // Disallow sleeping
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            _isReplaySaved = false;

            Rewinding = false;

            foreach (var player in _players)
            {
                if (!player.Player.IsRemote)
                {
                    player.SendInputsOnResume();
                }
            }

            _onlineCoordinator?.OnGameplayResumed();

        }

        public void SetPaused(bool paused)
        {
            // The tuner holds the song itself; pausing on top of it (focus loss, a controller unplugged) would
            // leave the song stuck
            if (YARG.Gameplay.HUD.RealGuitarTuner.Active != null)
            {
                return;
            }

            // Does not delegate out to _songRunner.SetPaused since we need extra logic
            if (paused)
            {
                Pause();
            }
            else
            {
                Resume();
            }
        }

        public void OverridePause()
        {
            _songRunner.OverridePause();
            PauseCore(showMenu: false, overridePause: true);
        }

        public bool OverrideResume()
        {
            bool resumed = _songRunner.OverrideResume();
            if (resumed)
            {
                ResumeCore();
            }

            return resumed;
        }

        public double GetInputTime(double inputSystemTime)
            => _songRunner.GetInputTime(inputSystemTime);

        /// <inheritdoc cref="SongRunner.GetAudioPlaybackTime"/>
        public double GetAudioPlaybackTime(double songTime)
            => _songRunner.GetAudioPlaybackTime(songTime);

        /// <summary>
        /// Converts a gameplay visual time to a position in the background video file.
        /// </summary>
        /// <remarks>
        /// VisualTime, not SongTime: the video is watched, so it shares the highway's clock.
        /// SongTime carries AudioCalibration (and with it device output latency), which would
        /// offset the video from the rest of the screen and leave VideoCalibration no effect.
        /// </remarks>
        public double GetVideoPlaybackTime(double visualTime)
            => _songRunner.GetAudioPlaybackTime(visualTime);

        /// <inheritdoc cref="GetVideoPlaybackTime(double)"/>
        public double GetVideoPlaybackTime()
            => _songRunner.GetAudioPlaybackTime(_songRunner.VisualTime);

        private bool EndSong()
        {
            _crowdClapScheduler?.Dispose();
            // Dispose the crowd handler
            CrowdEventHandler?.Dispose();

            if (IsPractice)
            {
                PracticeManager.ResetPractice();
                return false;
            }

            if (_songRunner.SongTime < SongLength + SONG_END_DELAY)
            {
                return false;
            }

            if (!GlobalVariables.State.PlayingWithReplay && ReplayInfo != null)
            {
                Pause(false);
                return true;
            }
#nullable enable
            ReplayInfo? replayInfo = null;
#nullable disable
            try
            {
                _isReplaySaved = false;
                replayInfo = SaveReplay(_songRunner.InputTime, ScoreContainer.ScoreReplayDirectory);
            }
            catch (Exception e)
            {
                YargLogger.LogException(e, "Failed to save replay!");
            }

            _onlineCoordinator?.OnLocalSongEnded();

            if (YARG.Online.OnlineSessionManager.IsOnline && _onlineCoordinator != null)
            {
                if (YARG.Online.OnlineSessionManager.TryGetOutcomeForActiveRun(out var immediateOutcome) && immediateOutcome != null)
                {
                    CompleteEndSongTransition(replayInfo, immediateOutcome);
                    return true;
                }

                // Wait non-blockingly for all connected peers' completion reports & Host SongOutcomePacket
                // (4.8s > Host's 4.0s stalled-peer fallback deadline + WAN RTT).
                _onlineEndSongWaiting = true;
                _pendingOnlineReplayInfo = replayInfo;
                _onlineEndSongDeadlineRealtime = Time.realtimeSinceStartup + 4.8f;
                _onlineCoordinator.BeginWaitingForOutcome();
                OverridePause();
                return true;
            }

            CompleteEndSongTransition(replayInfo, null);
            return true;
        }

        private void TickOnlineEndSongWait()
        {
            if (YARG.Online.OnlineSessionManager.TryGetOutcomeForActiveRun(out var outcome) && outcome != null)
            {
                _onlineEndSongWaiting = false;
                CompleteEndSongTransition(_pendingOnlineReplayInfo, outcome);
                return;
            }

            if (!YARG.Online.OnlineSessionManager.IsOnline || Time.realtimeSinceStartup >= _onlineEndSongDeadlineRealtime)
            {
                _onlineEndSongWaiting = false;
                YargLogger.LogWarning("[Online] Proceeding to ScoreScreen without authoritative SongOutcomePacket (timeout or disconnect).");
                CompleteEndSongTransition(_pendingOnlineReplayInfo, null);
            }
        }

        private void CompleteEndSongTransition(ReplayInfo replayInfo, YARG.Core.Networking.Protocol.SongOutcomePacket outcome)
        {
            var localScoreCards = _players
                .Where(player => !player.Player.IsRemote)
                .Select(player => new PlayerScoreCard
                {
                    IsHighScore = !IsPostFailFreePlay && player.Player.IsScoreValid && !player.Player.IsReplay && !player.Player.IsRemote && player.IsActive && player.Score > player.LastHighScore,
                    Player = player.Player,
                    Stats = player.BaseStats,
                    IsReplay = player.Player.IsReplay
                }).ToList();

            if (_onlineCoordinator != null && outcome != null)
            {
                localScoreCards.AddRange(_onlineCoordinator.BuildRemoteScoreCards(outcome));
            }

            // Pass the score info to the stats screen (preferring authoritative online Band totals when available)
            GlobalVariables.State.ScoreScreenStats = new ScoreScreenStats
            {
                PlayerScores = localScoreCards.ToArray(),
                BandScore = outcome != null ? outcome.BandScore : BandScore,
                BandStars = outcome != null ? outcome.BandStars : (int) BandStars,

                MeanAverageOffset = ActivePlayers
                    .Where(player => !(player.Player.Profile.IsBot || player.Player.IsRemote))
                    .Select(player => player.BaseStats.GetAverageOffset())
                    .DefaultIfEmpty(0)
                    .Average(),

                ReplayInfo = replayInfo,
            };

            RecordScores(replayInfo);
            if (!YARG.Online.OnlineSessionManager.IsOnline)
            {
                RecordAccountProgression();
            }

            // Go to the score screen
            GlobalVariables.Instance.LoadScene(SceneIndex.Score);
        }

        private void RecordScores(ReplayInfo replayInfo)
        {
            if (IsPostFailFreePlay)
            {
                return;
            }

            var localActive = LocalActivePlayers.ToList();
            if (localActive.Count == 0 || !ScoreContainer.IsBandScoreValid(SongSpeed, localActive.Select(player => player.Player)))
            {
                return;
            }

            // Get all of the individual player score entries
            var playerEntries = new List<PlayerScoreRecord>();
            var realPlayerEngineContainers = new List<EngineManager.EngineContainer>();
            int validHumanOrGuestCount = 0;
            foreach (var player in localActive)
            {
                var profile = player.Player.Profile;

                // Skip bots and anyone that's obviously cheating.
                if (!ScoreContainer.IsSoloScoreValid(SongSpeed, player.Player))
                {
                    continue;
                }

                validHumanOrGuestCount++;
                realPlayerEngineContainers.Add(player.EngineContainer);

                // Resolve human ScorePlayerId (null = explicit Guest: included in Band Score/Fans,
                // never written as a solo PlayerScoreRecord in scores.db).
                Guid? scorePlayerId = player.Player.IsReplay
                    ? Guid.Empty
                    : AccountContainer.GetActiveScorePlayerId(profile);
                if (!scorePlayerId.HasValue)
                {
                    continue;
                }

                if (!player.Player.IsReplay && scorePlayerId.Value != Guid.Empty)
                {
                    var activeAcc = AccountContainer.GetActiveAccount(profile.Id);
                    ScoreContainer.RecordPlayerInfo(scorePlayerId.Value, activeAcc?.DisplayName ?? profile.Name);
                }

                var vocalSession = player.Player.VocalSession;
                var scoreInstrument = vocalSession?.ScoreInstrument ?? profile.CurrentInstrument;
                playerEntries.Add(new PlayerScoreRecord
                {
                    PlayerId = scorePlayerId.Value,

                    Instrument = scoreInstrument,
                    VocalChartSource = scoreInstrument == Instrument.PartyVocals ? vocalSession?.SourceInstrument : null,
                    VocalChartSelection = scoreInstrument == Instrument.PartyVocals ? vocalSession?.EffectiveSelection : null,
                    Difficulty = profile.CurrentDifficulty,

                    EnginePresetId = profile.EnginePreset,

                    Score = player.Score,
                    Stars = StarAmountHelper.GetStarsFromInt((int) player.Stars),

                    NotesHit = player.BaseStats.NotesHit,
                    NotesMissed = player.BaseStats.NotesMissed,
                    IsFc = player.IsFc,
                    IsReplay = player.Player.IsReplay,

                    Percent = player.BaseStats.Percent
                });
            }

            if (validHumanOrGuestCount == 0)
            {
                return;
            }

            int humanBandScore = 0;
            float humanBandStars = 0;
            int humanCount = validHumanOrGuestCount;
            if (HasBots && SaveScoresWithBots)
            {
                // Simulate the replay with only human players to calculate the correct score.
                // This will remove band multiplier and Star Power contribution from bots
                if (replayInfo == null || ReplayData == null)
                {
                    return;
                }
                var results = ReplayAnalyzer.AnalyzeReplay(Chart, replayInfo, ReplayData);
                foreach (var result in results)
                {
                    humanBandScore += result.ResultStats.TotalScore + result.ResultStats.BandBonusScore;
                }
                var humanStarScoreCutoffs = EngineManager.GetStarScoreCutoffs(realPlayerEngineContainers);
                // Determine where in the cutoffs humanBandScore is
                // Iterating backwards is slightly faster assuming people are good at the game
                for (int i = humanStarScoreCutoffs.Length - 1; i >= 0; i--)
                {
                    if (humanBandScore >= humanStarScoreCutoffs[i])
                    {
                        // This gives humanBandStars as an int, which is not exactly correct but should make no difference
                        // since it is converted into StarAmount by int anyway
                        humanBandStars = i + 1;
                        YargLogger.LogFormatDebug("Star count: {0}", humanBandStars);
                        break;
                    }
                }
            }
            else
            {
                // No bots, use live scores directly
                foreach (var player in localActive)
                {
                    humanBandScore += player.Score + player.BaseStats.BandBonusScore;
                }
                humanBandStars = EngineManager.Stars;
            }

            var bandStars = humanCount > 0
                ? StarAmountHelper.GetStarsFromInt(Mathf.FloorToInt(humanBandStars))
                : StarAmount.None;

            ScoreContainer.RecordScore(new GameRecord
            {
                Date = DateTime.Now,

                SongChecksum = Song.Hash.HashBytes,
                SongName = Song.Name,
                SongArtist = Song.Artist,
                SongCharter = Song.Charter,

                ReplayFileName = replayInfo?.ReplayName,
                ReplayChecksum = replayInfo?.ReplayChecksum.HashBytes,

                BandScore = humanBandScore,
                BandStars = bandStars,

                SongSpeed = SongSpeed,
                PlayedWithReplay = GlobalVariables.State.PlayingWithReplay,
                HasBots = HasBots,
            }, playerEntries);
        }

        private void RecordAccountProgression()
        {
            if (IsPostFailFreePlay)
            {
                YARG.Menu.ScoreScreen.ScoreProgressionBanner.LastSnapshot = null;
                return;
            }

            if (!AccountContainer.IsInitialized || IsPractice || Song == null || SongSpeed < 1.0f)
            {
                return;
            }

            if (ReplayInfo != null && !GlobalVariables.State.PlayingWithReplay)
            {
                return;
            }

            try
            {
                var humanPlayers = LocalActivePlayers
                    .Where(player => !player.IsBot && !player.Player.IsReplay)
                    .ToList();

                if (humanPlayers.Count == 0)
                {
                    return;
                }

                int humanBandSize = humanPlayers.Count;
                int humanBandScore = humanPlayers.Sum(p => p.Score + p.BaseStats.BandBonusScore);
                int humanBandStars = !HasBots
                    ? Mathf.Clamp((int) BandStars, 0, 6)
                    : humanBandSize == 1
                        ? Mathf.Clamp((int) humanPlayers[0].Stars, 0, 6)
                        : humanPlayers.Min(p => Mathf.Clamp((int) p.Stars, 0, 6));

                bool allHumansFc = humanPlayers.All(p => p.IsFc && p.Player.IsScoreValid);
                int bandRevives = humanPlayers.Sum(p => p.BaseStats.StarPowerRevives);

                int totalUnisons = 0;
                int hitUnisons = 0;
                if (!HasBots && humanBandSize >= 2 && EngineManager?.UnisonEvents != null)
                {
                    foreach (var unison in EngineManager.UnisonEvents)
                    {
                        if (unison.PartCount >= 2)
                        {
                            totalUnisons++;
                            if (unison.EveryoneSucceeded)
                            {
                                hitUnisons++;
                            }
                        }
                    }
                }

                var ctx = new AccountSongRunContext
                {
                    RunId = Guid.NewGuid(),
                    SongHash = Song.Hash.ToString(),
                    SongName = Song.Name,
                    SongSpeed = SongSpeed,
                    BandScore = humanBandScore,
                    BandStars = humanBandStars,
                    HumanBandSize = humanBandSize,
                    AllHumansFc = allHumansFc,
                    BandRevives = bandRevives,
                    TotalUnisonPhrases = totalUnisons,
                    UnisonPhrasesHit = hitUnisons,
                    SetlistSongsCompleted = Setlist.IsPlaying ? Setlist.Index + 1 : 0,
                };

                foreach (var player in humanPlayers)
                {
                    var profile = player.Player.Profile;
                    Guid? accountId = AccountContainer.GetActiveAccountId(profile.Id);
                    var vocalSession = player.Player.VocalSession;
                    var scoreInstrument = vocalSession?.ScoreInstrument ?? profile.CurrentInstrument;

                    ctx.Seats.Add(new AccountRunSeatSummary
                    {
                        AccountId = accountId ?? Guid.Empty,
                        ProfileId = profile.Id,
                        ProfileName = profile.Name,
                        Instrument = scoreInstrument,
                        GameMode = profile.GameMode,
                        Difficulty = profile.CurrentDifficulty,
                        Score = player.Score,
                        Stars = Mathf.Clamp((int) player.Stars, 0, 6),
                        Percent = player.BaseStats.Percent,
                        MaxCombo = player.BaseStats.MaxCombo,
                        IsFc = player.IsFc,
                        StarPowerActivations = player.BaseStats.StarPowerActivationCount,
                        TimeInStarPower = player.BaseStats.TimeInStarPower,
                        StarPowerRevives = player.BaseStats.StarPowerRevives,
                        IsScoreValid = player.Player.IsScoreValid,
                    });
                }

                if (ctx.Seats.Count == 0)
                {
                    return;
                }

                var rewardsList = AccountContainer.RecordSongCompletion(ctx, out var bandResult);

                string tourSummary = null;
                bool tourFailed = false;
                string activeGigName = TourSessionManager.ActiveSession?.Gig?.Name;
                int gigSongIdx = TourSessionManager.ActiveSession != null ? TourSessionManager.ActiveSession.Outcomes.Count + 1 : 0;
                int gigSongTot = TourSessionManager.ActiveSession?.Songs?.Count ?? 0;

                if (TourSessionManager.HasActiveGig)
                {
                    float avgHumanPercent = (float) humanPlayers.Average(p => Mathf.Clamp01(p.BaseStats.Percent));
                    var participantIds = ctx.Seats.Select(s => s.AccountId).Where(id => id != Guid.Empty).Distinct();
                    tourSummary = TourSessionManager.OnGameplaySongCompleted(
                        Song,
                        humanBandStars,
                        avgHumanPercent,
                        participantIds,
                        out tourFailed,
                        suppressToasts: true);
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

                // Capture optional Guest Claim candidate so ScoreScreenMenu can offer 1-click "Save Guest Score as Player"
                GuestScoreClaimCandidate guestClaim = null;
                var guestTrackPlayer = humanPlayers.FirstOrDefault(p => AccountContainer.IsExplicitGuestOverride(p.Player.Profile.Id));
                if (guestTrackPlayer != null && guestTrackPlayer.Player.IsScoreValid)
                {
                    var gp = guestTrackPlayer.Player.Profile;
                    var rigRec = AccountContainer.GetInstrumentRig(gp.Id);
                    var vocalSession = guestTrackPlayer.Player.VocalSession;
                    guestClaim = new GuestScoreClaimCandidate
                    {
                        RigProfileId = gp.Id,
                        RigName = rigRec?.RigName ?? gp.Name,
                        SongHash = Song.Hash.ToString(),
                        SongName = Song.Name,
                        SongArtist = Song.Artist,
                        SongCharter = Song.Charter,
                        SongChecksum = Song.Hash.HashBytes,
                        SongSpeed = SongSpeed,
                        BandScore = humanBandScore,
                        BandStars = humanBandStars,
                        HumanBandSize = humanBandSize,
                        Instrument = vocalSession?.ScoreInstrument ?? gp.CurrentInstrument,
                        GameMode = gp.GameMode,
                        Difficulty = gp.CurrentDifficulty,
                        Score = guestTrackPlayer.Score,
                        Stars = Mathf.Clamp((int) guestTrackPlayer.Stars, 0, 6),
                        Percent = guestTrackPlayer.BaseStats.Percent,
                        NotesHit = guestTrackPlayer.BaseStats.NotesHit,
                        NotesMissed = guestTrackPlayer.BaseStats.NotesMissed,
                        MaxCombo = guestTrackPlayer.BaseStats.MaxCombo,
                        IsFc = guestTrackPlayer.IsFc,
                        EnginePresetId = gp.EnginePreset,
                    };
                }

                // Store compact progression snapshot for ScoreScreenMenu's 10-Foot Progression Summary Strip
                YARG.Menu.ScoreScreen.ScoreProgressionBanner.LastSnapshot = new YARG.Menu.ScoreScreen.SongProgressionSnapshot
                {
                    SongTitle = Song.Name,
                    SongArtist = Song.Artist,
                    BandResult = bandResult,
                    PlayerRewards = rewardsList ?? new List<AccountRunRewards>(),
                    ActiveGigName = activeGigName,
                    GigSongIndex = gigSongIdx,
                    GigSongTotal = gigSongTot,
                    GigAvgStars = gigAvgStars,
                    TourCompletionSummary = tourSummary,
                    TourFailed = tourFailed,
                    GuestClaim = guestClaim,
                    RecordedAtUtc = DateTime.UtcNow,
                };

                // Condense all post-song notifications to at most 2 compact toasts (prevents 4-player toast spam!)
                // Toast 1: Player Cash + Achievement / Badge Unlocks
                var playerParts = new List<string>();
                var unlockHighlights = new List<string>();
                int totalUnlocked = 0;

                foreach (var reward in rewardsList)
                {
                    if (reward.SongCurrencyEarned > 0)
                    {
                        playerParts.Add(rewardsList.Count == 1
                            ? $"{reward.AccountName} +${reward.SongCurrencyEarned:N0} (${reward.NewBalance:N0})"
                            : $"{reward.AccountName} +${reward.SongCurrencyEarned:N0}");
                    }

                    foreach (var ach in reward.NewlyUnlocked)
                    {
                        totalUnlocked++;
                        if (unlockHighlights.Count < 2)
                        {
                            string badgeSuffix = !string.IsNullOrWhiteSpace(ach.RewardBadgeTag)
                                ? $" [{ach.RewardBadgeTag}]"
                                : string.Empty;
                            string ownerPrefix = rewardsList.Count > 1 ? $"{reward.AccountName}: " : string.Empty;
                            unlockHighlights.Add($"{ownerPrefix}{ach.Name}{badgeSuffix}");
                        }
                    }
                }

                if (playerParts.Count > 0 || totalUnlocked > 0)
                {
                    var segments = new List<string>();
                    if (playerParts.Count > 0)
                    {
                        segments.Add(string.Join(", ", playerParts));
                    }

                    if (totalUnlocked > 0)
                    {
                        string extra = totalUnlocked > unlockHighlights.Count
                            ? $" +{totalUnlocked - unlockHighlights.Count} more"
                            : string.Empty;
                        string label = totalUnlocked == 1 ? "Unlocked" : $"{totalUnlocked} Unlocked";
                        segments.Add($"{label}: {string.Join(", ", unlockHighlights)}{extra}");
                    }

                    ToastManager.ToastSuccess(string.Join(" | ", segments));
                }

                // Toast 2: Band Fans + Rank/Era Ups + Tour Gig Progress / Clear
                var bandSegments = new List<string>();
                if (bandResult != null)
                {
                    string xpDetail = bandResult.ArenaXpEarned > 0 && bandResult.SessionProXpEarned > 0
                        ? $"Arena +{bandResult.ArenaXpEarned}, Pro +{bandResult.SessionProXpEarned} XP"
                        : bandResult.SessionProXpEarned > 0
                            ? $"Pro +{bandResult.SessionProXpEarned} XP"
                            : $"Arena +{bandResult.ArenaXpEarned} XP";

                    bandSegments.Add($"{bandResult.BandName}: +{bandResult.FansEarned:N0} Fans ({xpDetail})");

                    if (bandResult.EraUpgraded)
                    {
                        bandSegments.Add($"ERA {bandResult.NewEra}: {bandResult.NewTransportName}!");
                    }

                    if (bandResult.ArenaRankedUp)
                    {
                        bandSegments.Add($"Arena Rank {bandResult.NewArenaRank}: {bandResult.ArenaRankTitle}!");
                    }

                    if (bandResult.SessionProRankedUp)
                    {
                        bandSegments.Add($"Pro Rank {bandResult.NewSessionProRank}: {bandResult.SessionProRankTitle}!");
                    }
                }

                if (!string.IsNullOrWhiteSpace(tourSummary))
                {
                    bandSegments.Add(tourSummary);
                }

                if (bandSegments.Count > 0)
                {
                    string combinedBandToast = string.Join(" | ", bandSegments);
                    if (tourFailed)
                    {
                        ToastManager.ToastWarning(combinedBandToast);
                    }
                    else
                    {
                        ToastManager.ToastSuccess(combinedBandToast);
                    }
                }
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "Failed to record account progression");
            }
        }

        public void ForceQuitSong()
        {
            if (!_applyingNetworkPauseState && YARG.Online.OnlineSessionManager.IsOnline)
            {
                if (YARG.Online.OnlineSessionManager.IsHost)
                {
                    if (TourSessionManager.HasActiveGig)
                    {
                        var abortedGig = TourSessionManager.ActiveSession?.Gig;
                        TourSessionManager.AbortActiveGig("Host quit song during active Tour Gig.");
                        if (abortedGig != null)
                        {
                            var band = YARG.Accounts.AccountContainer.GetActiveBand();
                            var abortPkt = new YARG.Core.Networking.Protocol.TourGigResultPacket
                            {
                                GigId = abortedGig.Id,
                                GigName = abortedGig.Name,
                                Passed = false,
                                Aborted = true,
                                IsWager = abortedGig.IsWager,
                                HostNewEra = band?.CurrentEra ?? 1,
                                HostNewTransport = band?.TransportTier ?? 0,
                            };
                            YARG.Online.OnlineSessionManager.Host?.BroadcastTourGigResult(abortPkt);
                            YARG.Online.OnlineSessionManager.RefreshHostBandSnapshot();
                        }
                    }

                    YARG.Online.OnlineSessionManager.Host?.HostAbortToMenu("Host returned band to lobby.");
                    GlobalVariables.State = PersistentState.Default;
                    GlobalVariables.Instance.LoadScene(SceneIndex.Menu);
                    return;
                }

                if (YARG.Online.OnlineSessionManager.IsClient)
                {
                    YARG.Online.OnlineSessionManager.LeaveSession(silent: false);
                    GlobalVariables.State = PersistentState.Default;
                    GlobalVariables.Instance.LoadScene(SceneIndex.Menu);
                    return;
                }
            }

            if (TourSessionManager.HasActiveGig)
            {
                TourSessionManager.AbortActiveGig("Quit song during active Tour Gig.");
            }

            GlobalVariables.State = PersistentState.Default;
            GlobalVariables.Instance.LoadScene(SceneIndex.Menu);
        }

        public void SetVenueCameraManager(CameraManager cameraManager)
        {
            VenueCameraManager = cameraManager;
            InitializeCameraDebug();
        }

        public void SetVenueCharacterManager(CharacterManager characterManager)
        {
            VenueCharacterManager = characterManager;
            InitializeCharacterDebug();
        }

        public void SetEditHUD(bool on)
        {
            if (on)
            {
                _pauseMenu.gameObject.SetActive(false);
                _draggableHud.SetEditHUD(true);
            }
            else
            {
                _draggableHud.SetEditHUD(false);
                _pauseInputHandledFrame = Time.frameCount;
                _pauseMenu.gameObject.SetActive(true);
            }
        }

#nullable enable
        public ReplayInfo? SaveReplay(double length, string directory)
#nullable disable
        {
            if (_isReplaySaved || ReplaySaveInhibited)
            {
                return null;
            }

            var frames = new List<ReplayFrame>(_players.Count);
            var replayStats = new List<ReplayStats>(_players.Count);
            var colorProfiles = new Dictionary<Guid, ColorProfile>();
            var cameraPresets = new Dictionary<Guid, CameraPreset>();
            var rockMeterPresets = new Dictionary<Guid, RockMeterPreset>();

            int bandScore = 0;
            float bandStars = EngineManager.Stars;
            foreach (var player in LocalActivePlayers)
            {
                if (player.IsBot)
                {
                    continue;
                }

                var (frame, stats) = player.ConstructReplayData();
                frames.Add(frame);
                replayStats.Add(stats);
                bandScore += player.Score + player.BandBonusScore;

                if (!player.Player.ColorProfile.DefaultPreset)
                {
                    colorProfiles.TryAdd(player.Player.ColorProfile.Id, player.Player.ColorProfile);
                }

                if (!player.Player.CameraPreset.DefaultPreset)
                {
                    cameraPresets.TryAdd(player.Player.CameraPreset.Id, player.Player.CameraPreset);
                }

                if (!player.Player.RockMeterPreset.DefaultPreset)
                {
                    rockMeterPresets.TryAdd(player.Player.RockMeterPreset.Id, player.Player.RockMeterPreset);
                }
            }

            if (frames.Count == 0)
            {
                return null;
            }

            var noFail = SettingsManager.Settings.NoFail.Value != NoFailMode.Off;
            var stars = StarAmountHelper.GetStarsFromInt(Mathf.FloorToInt(bandStars));
            ReplayData = new ReplayData(colorProfiles, cameraPresets, rockMeterPresets, noFail, frames.ToArray(), _frameTimes.ToArray());

            (bool success, var replayInfo) = ReplayIO.TrySerialize(directory, Song, SongSpeed, length, bandScore, stars, PauseInfo.ToArray(), _censorshipEnabled, replayStats.ToArray(), ReplayData);
            if (!success)
            {
                return null;
            }

            ReplayContainer.AddEntry(replayInfo);
            _isReplaySaved = true;
            return replayInfo;
        }

        public void CloseAllPlayerMenus(bool immediate = false)
        {
            if (_players == null)
            {
                return;
            }

            foreach (var player in _players)
            {
                player.ClosePlayerMenu(immediate);
            }
        }

        public void RefreshAllPlayerMenus()
        {
            if (_players == null)
            {
                return;
            }

            foreach (var player in _players)
            {
                player.RefreshPlayerMenu();
            }
        }

        public void TogglePause()
        {
            // Before a real guitar song starts, the tuner is up: the pause button skips it instead
            if (YARG.Gameplay.HUD.RealGuitarTuner.Active != null)
            {
                YARG.Gameplay.HUD.RealGuitarTuner.Active.OnPausePressed();
                return;
            }

            if (_onlineEndSongWaiting || (_onlineCoordinator != null && _onlineCoordinator.IsHoldingStartBarrier))
            {
                return;
            }

            if (IsHudEditing && !DialogManager.Instance.IsDialogShowing)
            {
                SetEditHUD(on: false);
            }

            bool wasPressAlreadyHandled = _pauseInputHandledFrame == Time.frameCount;
            if (wasPressAlreadyHandled)
            {
                return;
            }

            bool canTogglePause = (!IsPractice || PracticeManager.HasSelectedSection) &&
                !DialogManager.Instance.IsDialogShowing &&
                !PlayerHasFailed;
            if (!canTogglePause)
            {
                return;
            }

            bool shouldOpenPauseMenuAtReplayEnd = IsReplay && _songRunner.Paused && _songRunner.SongTime >= SongLength && !_pauseMenu.IsOpen;
            if (shouldOpenPauseMenuAtReplayEnd)
            {
                Pause();
            }
            else
            {
                SetPaused(!_songRunner.Paused);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                return;
            }

            if (!hasFocus && !Paused && SettingsManager.Settings.PauseOnFocusLoss.Value)
            {
                SetPaused(true);
            }
        }

        public void ResetBandCombo()
        {
            switch (_bandComboType)
            {
                case BandComboType.Strict:
                    BandCombo = 0;
                break;
                case BandComboType.Lenient:
                    BandCombo = LocalActivePlayers.Sum(e => e.Combo * e.BaseStats.BandComboUnits);
                break;
            }
        }

        public void AddBandCombo(int amount)
        {
            BandCombo += amount;
        }

        private async void OnSongFailed()
        {
            var onlineRun = YARG.Online.OnlineSessionManager.ActiveRunCommand;
            bool effectiveNoFail = onlineRun != null
                ? (!onlineRun.ForceNoSafetyNet && onlineRun.NoFailMode != 0)
                : (!TourSessionManager.IsActiveGigForcingFail && SettingsManager.Settings.NoFail.Value != NoFailMode.Off);
            if (effectiveNoFail || IsPractice)
            {
                return;
            }

            if (!PlayerHasFailed)
            {
                PlayerHasFailed = true;

                if (_players.Count > 1)
                {
                    // For some reason you seem to need this many frames to pass before pause for every highway to lower?
                    await UniTask.DelayFrame(_players.Count - 1);
                }

                // Pause gameplay immediately, but don't show the menu until the highways have lowered
                _songRunner.Pause();
                _mixer.FadeOut(SONG_END_DELAY);
                await UniTask.Delay(TimeSpan.FromSeconds(SONG_END_DELAY));
                GlobalAudioHandler.PlayVoxSample(VoxSample.FailSound);
                if (YARG.Online.OnlineSessionManager.IsOnline)
                {
                    ExecuteNetworkPause(showMenu: true);
                }
                else
                {
                    Pause();
                }
            }
        }

        /// <summary>
        /// Resumes gameplay from the Song Failed screen in RB3-style post-fail free-play mode:
        /// leaves global No-Fail untouched, freezes all scoring, hides the score box + stars while
        /// keeping the song timer visible, pins the crowd meter completely empty, and inhibits score/replay saving.
        /// </summary>
        public void ContinueSongAfterFail()
        {
            YargLogger.LogFormatInfo("Continuing song after fail in free-play mode at SongTime {0}", SongTime);
            if (TourSessionManager.HasActiveGig)
            {
                TourSessionManager.AbortActiveGig("Continued song in post-fail free-play mode.");
                Playlists.Setlist.EndShow();
            }

            IsPostFailFreePlay = true;
            PlayerHasFailed = false;
            _frozenBandScore = BandScore;
            ReplaySaveInhibited = true;

            InvalidateScores(null);
            EngineManager.EnterPostFailFreePlay();

            var scoreBox = FindFirstObjectByType<ScoreBox>();
            scoreBox?.SetScoreHiddenKeepTimer(true);
            _failMeter?.PinEmptyForFreePlay();

            _mixer.FadeIn(DEFAULT_VOLUME, SONG_START_DELAY);
            Resume(SONG_START_DELAY + 1);
        }

        public void UnfailSong()
        {
            YargLogger.LogFormatDebug("Unfailing song at SongTime {0}", SongTime);
            if (TourSessionManager.IsActiveGigForcingFail)
            {
                TourSessionManager.AbortActiveGig("Failed out during a No Safety Net Tour Gig.");
            }
            PlayerHasFailed = false;
            EngineManager.RevivePlayer();
            EngineManager.NoFailChanged(true);
            _mixer.FadeIn(DEFAULT_VOLUME, SONG_START_DELAY);
            InvalidateScores("Menu.Toast.ResumeAfterFailInvalidate");
            // This is an arbitrary value, just want to give players enough time to adjust
            Resume(SONG_START_DELAY + 1);
        }
        // If we go from no fail to fail, we need to reinitialize the happiness state so we avoid
        // the possibility of an instant fail. Yes, this is cheeseable since toggling no fail resets happiness.
        private void OnNoFailModeChanged(NoFailMode mode)
        {
            if (YARG.Online.OnlineSessionManager.ActiveRunCommand != null || PlayerHasFailed || IsPostFailFreePlay)
            {
                return;
            }

            // If we're going from no fail to fail and happiness would result in a player being in the red, reset happiness
            if (mode == NoFailMode.Off && EngineManager.GetLowestHappiness()?.Happiness <= 0.333f)
            {
                EngineManager.InitializeHappiness(false);
            }

            InvalidateScores("Menu.Toast.NoFailScore");

            EngineManager.NoFailChanged(mode != NoFailMode.Off);
            _failMeter.SetActive(mode != NoFailMode.NoMeter && !IsPractice);
        }

        internal void InvalidateScores(string toastKey)
        {
            bool invalidated = false;

            foreach (var player in _players)
            {
                if (player.Player.IsScoreValid)
                {
                    invalidated = true;
                }

                player.Player.IsScoreValid = false;
            }

            if (invalidated && !string.IsNullOrEmpty(toastKey))
            {
                ToastManager.ToastWarning(Localize.Key(toastKey));
            }
        }

        private void CheckForRewindInvalidation()
        {
            if (PauseInfo.Count == 0)
            {
                return;
            }

            // If there is more than MAXIMUM_REWIND_TIME seconds of rewind in MAXIMUM_REWIND_WINDOW of song time, invalidate scores
            var start = 0;

            for (var end = 0; end < PauseInfo.Count; end++)
            {
                var endTime = PauseInfo[end].PauseTime;

                while (PauseInfo[start].PauseTime < endTime - MAXIMUM_REWIND_WINDOW)
                {
                    start++;
                }

                var pauses = end - start + 1;

                if (pauses * PAUSE_REWIND_LENGTH > MAXIMUM_REWIND_TIME)
                {
                    InvalidateScores("Menu.Toast.TooManyPauses");
                    return;
                }
            }
        }

        private async UniTask<bool> RewindAndResume(double seconds)
        {
            YargLogger.LogFormatDebug("Rewinding {0} seconds at VisualTime {1}", seconds, VisualTime);

            if (_lyricBar.gameObject.activeSelf)
            {
                _lyricBar.Rewind(VisualTime - seconds, 0.5f);
            }

            // Rewind players
            foreach (var player in _players)
            {
                player.Rewind(VisualTime - seconds);
            }

            double? targetTime = null;
            if (PauseInfo.Count > 0)
            {
                targetTime = PauseInfo[^1].PauseTime;
            }

            // The awaited call below keeps the song paused through the visual tween, then resumes it
            // at the rewound position and plays forward before returning. Re-align the video at the
            // moment the song resumes, not when this returns: the parked frame is the rewound
            // position, and by the time this returns the song is a second past it.
            BackgroundManager.ResyncVideoWhenSongResumes();

            var canceled = await _songRunner.RewindAndResume(seconds, targetTime);

            if (canceled)
            {
                return true;
            }

            foreach (var player in _players)
            {
                player.PostRewind(VisualTime - seconds);
            }

            CheckForRewindInvalidation();

            return false;
        }

        private void OnUnisonPhraseSuccess()
        {
            if (_unisonDisplay.gameObject.activeSelf)
            {
                _unisonDisplay.OnUnisonPhraseSuccess();
            }
        }

        public void StartCoda(CodaSection _)
        {
            ShowCodaBox();
        }

        public void ShowCodaBox()
        {
            _breBox.StartCoda(EngineManager);
        }

        public void EndCoda(CodaSection coda)
        {
            var songEnding = SongTime >= LastNoteTime;
            _breBox.EndCoda(EngineManager.TotalCodaBonus, songEnding, null);
        }

        public void ResetCoda()
        {
            _breBox.ForceReset();
        }

        public void DifficultyChanged(BasePlayer player)
        {
            if (player.Player.IsRemote)
            {
                return;
            }

            var localContainers = _players
                .Where(p => !p.Player.IsRemote)
                .Select(p => p.EngineContainer)
                .ToList();
            EngineManager.StarScoreThresholds = EngineManager.GetStarScoreCutoffs(localContainers);
            EngineManager.ResetStars();
            if (_unisonDisplay.enabled)
            {
                _unisonDisplay.OnDifficultyChanged(player.EngineContainer.EngineId);
            }
        }
    }
}
