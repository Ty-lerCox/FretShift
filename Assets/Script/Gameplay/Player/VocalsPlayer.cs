using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Chart;
using YARG.Core.Engine;
using YARG.Core.Engine.Vocals;
using YARG.Core.Engine.Vocals.Engines;
using YARG.Core.Game;
using YARG.Core.Input;
using YARG.Core.Replays;
using YARG.Gameplay.HUD;
using YARG.Gameplay.Visuals;
using YARG.Helpers;
using YARG.Helpers.Extensions;
using YARG.Input;
using YARG.Player;
using YARG.Settings;

namespace YARG.Gameplay.Player
{
    public class VocalsPlayer : BasePlayer
    {
        public VocalsEngineParameters EngineParams { get; private set; }
        public VocalsEngine           Engine       { get; private set; }

        public override BaseEngine BaseEngine => Engine;

        [SerializeField]
        private GameObject _needleVisualContainer;
        [SerializeField]
        private MeshRenderer _needleRenderer;
        [SerializeField]
        private Transform _needleTransform;
        [SerializeField]
        private ParticleGroup _hittingParticleGroup;

        private sealed class NeedleState
        {
            public VocalNeedleView View;
            public VocalNote Target;
            public VocalNote DisplayTarget;
            public double? LastSing;
            public double? LastHit;
            public int DisplayPart;
            public VocalsEngine Source;
            public void SetTarget(VocalNote note) => Target = note;
        }

        private readonly List<NeedleState> _needles = new();
        private readonly List<int> _needleIds = new();
        private readonly List<AsyncOperationHandle<Material>> _needleMaterials = new();
        private Instrument _chartSource;
        private int _micCount = 1;
        private List<SerializedMic> _microphoneSlots;
        public static int GetLiveMicrophoneCount(YargPlayer player, SongChart chart, VocalChartSelection selection)
        {
            if (player.IsRemote)
            {
                return 1;
            }

            if (!player.Profile.IsBot)
            {
                return System.Math.Max(1, player.DeviceInfo.Microphones.Count + player.DeviceInfo.UnresolvedMicrophones.Count);
            }

            int slots = 1;
            var parts = chart.GetVocalsTrack(selection.ToSourceInstrument()).Parts;
            for (int part = 0; part < parts.Count; part++)
            {
                // Retain the original target ordinals for the bot slots.
                if (parts[part].NotePhrases.Count > 0)
                {
                    slots = part + 1;
                }
            }
            return slots;
        }

        public override bool ShouldUpdateInputsOnResume => false;

        // VocalTrack is shared across all vocalists at GameManager.VisualTime; only needle/engine timing uses EffectiveInputTime.
        protected override bool UsesDelayedRemoteVisualTime => false;

        protected override float[] StarMultiplierThresholds { get; set; } =
        {
            0.05f, 0.11f, 0.19f, 0.46f, 0.77f, 1.06f
        };

        private InstrumentDifficulty<VocalNote> NoteTrack { get; set; }

        public override int NotesPassed =>
            NoteTrack.Notes.Take(Engine.NoteIndex).Count(phrase => !phrase.IsPercussionPhrase);

        private MicInputContext _inputContext;

        private VocalNote _lastTargetNote;
        private double?   _lastHitTime;
        private double?   _lastSingTime;
        private double    _previousStarPowerPercent;
        private bool      _hotStartChecked;
        private bool      _newHighScoreShown;
        private Color _partColor;
        private Color[] _harmonyColors;

        private VocalsPlayerHUD _hud;
        private VocalPercussionTrack _percussionTrack;
        private bool _shouldHideNeedle;
        private bool _handlesCountdown;
        private int _vocalIndex;
        private int _totalVocalists = 1;
        private List<VocalsPart> _allVocalParts;
        private List<VocalsPart> _originalAllVocalParts;
        private readonly Dictionary<(uint Tick, uint TickEnd), VocalNote> _percussionNoteLookup = new();

        private int _phraseIndex = -1;

        private const int NEEDLES_COUNT = 7;

        private SongChart _chart;

        public int VocalIndex => _vocalIndex;
        public int AssignedHarmonyPartIndex => _totalVocalists >= 2 ? _vocalIndex : Player.Profile.HarmonyIndex;
        public bool HandlesCountdown => _handlesCountdown;
        public VocalsPlayerHUD Hud => _hud;
        public int NeedleCount => _needles.Count;
        public bool IsAnyNeedleVisible => _needles.Any(n => n.View.IsVisible);
        public bool IsAnyCometTrailActive => _needles.Any(n => n.View.HasActiveCometTrail);
        public bool IsAnyTalkieHitEffectActive => _needles.Any(n => n.View.IsTalkieHitEffectActive);
        public Vector3 PrimaryNeedleLocalPosition => _needles.Count > 0 ? _needles[0].View.CurrentLocalPosition : Vector3.zero;
        public Color PrimaryNeedleColor => _needles.Count > 0 ? _needles[0].View.CurrentColor : _partColor;
        public VocalNote PrimaryNeedleTargetNote => _needles.Count > 0
            ? (_needles[0].DisplayTarget ?? _needles[0].Target ?? _lastTargetNote)
            : _lastTargetNote;
        public float PrimaryNeedleExpectedNoteZ =>
            (GameManager?.VocalTrack != null && PrimaryNeedleTargetNote != null)
                ? GameManager.VocalTrack.GetRenderedNoteZ(
                    PrimaryNeedleTargetNote,
                    GameManager.VisualTime,
                    PrimaryNeedleTargetNote.Pitch)
                : PrimaryNeedleLocalPosition.z;

#if UNITY_EDITOR || YARG_DEV_BUILD
        private double _lastQaSampleRawTime = double.NegativeInfinity;

        /// <summary>
        /// Feeds continuous 120 Hz synthetic live vocal pitch samples matching this singer's active harmony/lead part
        /// into this VocalsPlayer for opt-in automated E2E visual and scoring verification.
        /// </summary>
        public void QaInjectSyntheticSingFrame(float? midiOverride = null)
        {
            if (!IsActive || Engine == null || GameManager == null || !GameManager.Started || GameManager.Paused)
            {
                return;
            }

            double nowRawTime = InputManager.CurrentInputTime;
            const double stepSec = 1.0 / 120.0;
            double startRawTime = (_lastQaSampleRawTime > nowRawTime - 0.20 && _lastQaSampleRawTime < nowRawTime)
                ? _lastQaSampleRawTime + stepSec
                : nowRawTime - (stepSec * 2.0);

            int guard = 0;
            for (double sampleRawTime = startRawTime; sampleRawTime <= nowRawTime + 0.0001 && guard < 32; sampleRawTime += stepSec, guard++)
            {
                double clampedRaw = System.Math.Min(sampleRawTime, nowRawTime);
                double sampleSongTime = GameManager.GetInputTime(clampedRaw) + InputCalibration;

                float pitchMidi;
                if (midiOverride.HasValue)
                {
                    pitchMidi = midiOverride.Value;
                }
                else
                {
                    VocalNote target = FindActiveVocalNoteAtTime(sampleSongTime) ?? FindActiveVocalNoteAtTime(GameManager.VisualTime);
                    float targetPitch = (target != null && !target.IsNonPitched)
                        ? target.PitchAtSongTime(sampleSongTime)
                        : 60f;
                    pitchMidi = targetPitch > 0f ? targetPitch : 60f;
                }

                var raw = GameInput.Create(clampedRaw, VocalsAction.Pitch, pitchMidi);
                int action = Engine is PartyVocalsCoordinatorEngine
                    ? PartyVocalsInput.Pack(0, VocalsAction.Pitch)
                    : raw.Action;

                if (IsMenuOpen || WasPlayerMenuClosedThisFrame)
                {
                    var directInput = new GameInput(sampleSongTime, action, raw.Integer);
                    Engine.QueueInput(ref directInput);
                }
                else
                {
                    var gameInput = new GameInput(clampedRaw, action, raw.Integer);
                    OnGameInput(ref gameInput);
                }
            }

            _lastQaSampleRawTime = nowRawTime;
        }

        private VocalNote FindActiveVocalNoteAtTime(double queryTime)
        {
            if (_allVocalParts != null && _allVocalParts.Count > 0)
            {
                int preferredPart = Mathf.Clamp(_vocalIndex, 0, _allVocalParts.Count - 1);
                for (int pass = 0; pass < _allVocalParts.Count; pass++)
                {
                    var part = _allVocalParts[(preferredPart + pass) % _allVocalParts.Count];
                    foreach (var phrase in part.NotePhrases)
                    {
                        if (phrase?.PhraseParentNote == null) continue;
                        if (queryTime < phrase.Time - 0.12 || queryTime > phrase.TimeEnd + 0.12) continue;
                        foreach (var child in phrase.PhraseParentNote.ChildNotes)
                        {
                            if (!child.IsPercussion && queryTime >= child.Time - 0.04 && queryTime <= child.TimeEnd + 0.04)
                            {
                                return child;
                            }
                        }
                    }
                }
            }

            return _lastTargetNote;
        }
#endif

        public void Initialize(int index, int vocalIndex, YargPlayer player, SongChart chart,
            VocalsPlayerHUD hud, VocalPercussionTrack percussionTrack, int? lastHighScore, float trackSpeed,
            int totalVocalists = 1)
        {
            if (IsInitialized)
            {
                return;
            }

            base.Initialize(index, player, chart, lastHighScore);

            _vocalIndex = vocalIndex;
            _totalVocalists = Mathf.Max(1, totalVocalists);

            var session = player.VocalSession;
            _chart = chart;
            _chartSource = session.SourceInstrument;
            _micCount = session.MicCount;
            bool isHarmony = _chartSource == Instrument.Harmony && session.EffectiveSelection == VocalChartSelection.Harmonies;
            int partIndex = session.EffectiveSelection.GetHarmonyPartIndex() ?? 0;
            if (_totalVocalists >= 2 && !isHarmony)
            {
                _partColor = YARG.UI.Material10Ft.MaterialTokens.GetVocalistAccent(vocalIndex);
            }
            else if (player.ColorProfile == null || ReferenceEquals(player.ColorProfile, ColorProfile.Default))
            {
                _partColor = YARG.UI.Material10Ft.MaterialTokens.GetHarmonyPartAccent(_totalVocalists >= 2 ? vocalIndex : partIndex);
            }
            else
            {
                var raw = player.ColorProfile.Vocals.GetPartColor(partIndex, isHarmony);
                var defRaw = ColorProfile.Default.Vocals.GetPartColor(partIndex, isHarmony);
                _partColor = raw == defRaw
                    ? YARG.UI.Material10Ft.MaterialTokens.GetHarmonyPartAccent(_totalVocalists >= 2 ? vocalIndex : partIndex)
                    : raw.ToUnityColor();
            }
            var sharedTrack = GameManager.VocalTrack;
            sharedTrack.AssignPartColor(player);
            if (_chartSource == Instrument.Harmony)
            {
                _harmonyColors = sharedTrack.Colors;
                if (sharedTrack.SourceInstrument != _chartSource)
                {
                    _harmonyColors = new Color[sharedTrack.Colors.Length];
                    for (int part = 0; part < _harmonyColors.Length; part++)
                        _harmonyColors[part] = player.ColorProfile.Vocals.GetPartColor(part, true).ToUnityColor();
                }
            }

            if (!player.IsReplay && !player.IsRemote && !player.Profile.IsBot)
            {
                _microphoneSlots = player.DeviceInfo.Microphones.Select(mic => mic.Serialize())
                    .Concat(player.DeviceInfo.UnresolvedMicrophones).ToList();
            }
            // VocalNeedle/2 is Cool Teal (Singer 1 / Lead) and VocalNeedle/1 is Warm Gold (Singer 2 / Harm 2)
            var needleIndex = _totalVocalists >= 2
                ? (vocalIndex == 0 ? 2 : 1)
                : (vocalIndex % NEEDLES_COUNT) + 1;
            InitializeNeedles(needleIndex, trackSpeed, isHarmony);
            _handlesCountdown = vocalIndex == 0;

            _phraseIndex = -1;
            _previousStarPowerPercent = 0.0;

            // Initialize player specific vocal visuals

            hud.Initialize(player.EnginePreset);
            hud.ApplyDualVocalistIdentity(vocalIndex, _totalVocalists);
            _hud = hud;

            _percussionTrack = percussionTrack;
            Engine = CreateEngine();
            percussionTrack.Initialize(NoteTrack.Notes);
            RebuildPercussionNoteLookup();

            bool[] connectedSlots = null;
            if (_microphoneSlots?.Count > 0)
            {
                connectedSlots = new bool[_micCount];
                // Session slots contain connected bindings first, then unresolved bindings.
                // A name match cannot distinguish two microphones of the same model.
                for (int mic = 0; mic < player.DeviceInfo.Microphones.Count; mic++)
                    connectedSlots[mic] = true;
            }
            _hud.ShowPlayerName(player, _needleIds, connectedSlots);
            if (!player.IsReplay && !player.IsRemote)
            {
                _hud.CreatePlayerMenu(player, GameManager, vocalIndex, _totalVocalists);
            }

            // Create and start an input context for the mics
            if (!Player.IsReplay && !Player.IsRemote && (player.DeviceInfo.Microphones.Count > 0 || _microphoneSlots?.Count > 0))
            {
                _inputContext = new MicInputContext(player.DeviceInfo.Microphones, GameManager, true, _microphoneSlots);
                _inputContext.Start();
            }

            if (_chartSource == Instrument.Harmony && Engine is PartyVocalsCoordinatorEngine coordinator)
            {
                // Capture full-song membership once. Practice engines have filtered parts.
                var availableParts = new bool[coordinator.PartCount];
                for (int part = 0; part < availableParts.Length; part++)
                    availableParts[part] = coordinator.PartHasContent(part);
                _hud.InitializeHarmonyMeters(availableParts, _harmonyColors);
            }

            if (GameManager.IsPractice)
            {
                Engine.SetSpeed(GameManager.SongSpeed >= 1 ? GameManager.SongSpeed : 1);
            }
            else
            {
                Engine.SetSpeed(GameManager.SongSpeed);
            }

        }

        protected override void FinishDestruction()
        {
            DetachPartyPhraseHandler();
            _inputContext?.Stop();
            DetachNeedleSources();
            foreach (var handle in _needleMaterials) Addressables.Release(handle);
            _needleMaterials.Clear();
        }

        public override bool IsPlayerMenuOpen => _hud != null && _hud.IsPlayerMenuOpen;

        protected override bool WasPlayerMenuClosedThisFrame => _hud != null && _hud.WasPlayerMenuClosedThisFrame;

        protected override bool IsMenuOpen => IsPlayerMenuOpen;

        private bool CanDropOut => GameplayOvershellRules.CanDropOutLocal(
            GameManager.LocalActivePlayerCount,
            YARG.Online.OnlineSessionManager.IsOnline,
            GameManager.IsReplay,
            GameManager.IsPractice,
            GameManager.PlayingAShow);

        private bool CanOpenPlayerMenu => _hud != null && GetPlayerMenuItems().HasUsable();

        public void OpenPlayerMenu()
        {
            if (!CanOpenPlayerMenu)
            {
                return;
            }

            GameManager.PauseForTrackOvershell();
            _hud?.OpenPlayerMenu(GetPlayerMenuItems());
        }

        public override bool TryOpenPlayerMenuFromSystem()
        {
            if (!IsActive || IsPlayerMenuOpen || !CanOpenPlayerMenu)
            {
                return false;
            }

            OpenPlayerMenu();
            return true;
        }

        public override void ClosePlayerMenu(bool immediate = false)
        {
            _hud?.ClosePlayerMenu(immediate);
        }

        public override void RefreshPlayerMenu()
        {
            if (_hud == null)
            {
                return;
            }

            if (!GameManager.IsMultiplayerOvershellActive || !CanOpenPlayerMenu)
            {
                ClosePlayerMenu(immediate: true);
                return;
            }

            if (IsPlayerMenuOpen)
            {
                _hud.SetPlayerMenuItems(GetPlayerMenuItems());
            }
        }

        private void PauseSongFromOvershell()
        {
            GameManager.EscalateOvershellToStudioPause();
        }

        private void LeaveOnlineBandFromOvershell()
        {
            ClosePlayerMenu(immediate: true);
            GameManager.ForceQuitSong();
        }

        public void EnableCountdownOwnership()
        {
            if (_handlesCountdown || Engine == null)
            {
                return;
            }

            _handlesCountdown = true;
            BuildAndBindEngineCountdowns(Engine, Player.VocalSession);
        }

        private void BuildAndBindEngineCountdowns(VocalsEngine engine, VocalSessionDefinition session)
        {
            if (Player.Profile.CurrentInstrument == Instrument.Vocals)
            {
                engine.BuildCountdownsFromSelectedPart();
            }
            else
            {
                var countdownParts = session.ScoreInstrument == Instrument.Harmony
                    ? GameManager.VocalTrack.OriginalVocalsTrack.Parts
                    : _allVocalParts;
                engine.BuildCountdownsFromAllParts(countdownParts);
            }

            engine.OnCountdownChange += (countdownLength, endTime) =>
            {
                if (_handlesCountdown && GameManager.VocalTrack != null)
                {
                    GameManager.VocalTrack.UpdateCountdown(countdownLength, endTime);
                }
            };
        }

        public void DropOut()
        {
            if (!CanDropOut)
            {
                return;
            }

            bool wasCountdownOwner = _handlesCountdown;
            _handlesCountdown = false;

            IsFc = false;
            Player.IsScoreValid = false;
            PlayerHasFailed = false;
            EndStarPowerEffects();
            _inputContext?.Stop();
            foreach (var needle in _needles)
            {
                needle.View.Stop();
            }

            Player.DropOut();
            if (EngineContainer != null)
            {
                GameManager.GetEngineManagerFor(Player).Unregister(EngineContainer);
            }

            ClosePlayerMenu(immediate: true);
            if (_percussionTrack != null)
            {
                _percussionTrack.gameObject.SetActive(false);
            }
            if (_hud != null)
            {
                _hud.gameObject.SetActive(false);
            }

            var remainingVocalists = GameManager.Players.OfType<VocalsPlayer>().Where(vp => vp.IsActive).ToList();
            if (remainingVocalists.Count == 0)
            {
                if (GameManager.VocalTrack != null)
                {
                    GameManager.VocalTrack.gameObject.SetActive(false);
                }
                _hud?.HideVocalStripContainerIfPresent();
            }
            else
            {
                remainingVocalists[0].Hud?.ClearPeerTelemetry();
                remainingVocalists[0].Hud?.PromoteToPrimaryClusterOwner();
                if (wasCountdownOwner && !remainingVocalists.Any(vp => vp._handlesCountdown))
                {
                    remainingVocalists[0].EnableCountdownOwnership();
                }
            }

            GameManager.RefreshAllPlayerMenus();
        }

        public string FormatLiveBleedGuard()
        {
            var (hasCustom, curGate) = YARG.Accounts.AccountContainer.GetRigMicGate(Player.Profile.Id);
            float globalSens = SettingsManager.Settings?.MicrophoneSensitivity?.Value ?? 2f;
            return YARG.Accounts.DualVocalsRules.FormatBleedGuardLabel(hasCustom, curGate, globalSens);
        }

        public void StepLiveBleedGuard(int direction)
        {
            if (direction == 0) return;
            float globalSens = SettingsManager.Settings?.MicrophoneSensitivity?.Value ?? 2f;
            var (hasCustom, curGate) = YARG.Accounts.AccountContainer.GetRigMicGate(Player.Profile.Id);
            float effective = YARG.Accounts.DualVocalsRules.ResolveEffectiveGateDbfs(hasCustom, curGate, globalSens);

            if (!hasCustom)
            {
                float next = YARG.Accounts.DualVocalsRules.StepBleedGuardDbfs(effective, direction);
                YARG.Accounts.AccountContainer.SetRigMicGate(Player.Profile.Id, hasCustomGate: true, next);
            }
            else
            {
                float next = YARG.Accounts.DualVocalsRules.StepBleedGuardDbfs(curGate, direction);
                if (direction > 0 && curGate >= YARG.Accounts.DualVocalsRules.MAX_BLEED_GUARD_DBFS)
                {
                    YARG.Accounts.AccountContainer.SetRigMicGate(Player.Profile.Id, hasCustomGate: false, YARG.Accounts.DualVocalsRules.DEFAULT_BLEED_GUARD_DBFS);
                }
                else
                {
                    YARG.Accounts.AccountContainer.SetRigMicGate(Player.Profile.Id, hasCustomGate: true, next);
                }
            }

            YARG.Accounts.InstrumentRigService.SyncVocalMicGateIfNeeded(Player.Profile);
        }

        public static void StepLiveMicMonitor(int direction)
        {
            var settings = SettingsManager.Settings;
            if (settings == null || direction == 0) return;
            float cur = settings.VocalMonitoring.Value;
            float next = GameplayOvershellRules.StepVolume(cur, direction, max: 1f, step: 0.10f);
            settings.VocalMonitoring.Value = next;
            SettingsManager.SaveSettings();
        }

        public static void StepLiveGuideVocals(int direction)
        {
            var settings = SettingsManager.Settings;
            if (settings == null || direction == 0) return;
            float cur = settings.VocalsVolume.Value;
            float next = GameplayOvershellRules.StepVolume(cur, direction, max: 1f, step: 0.10f);
            settings.VocalsVolume.Value = next;
            GlobalAudioHandler.SetVolumeSetting(SongStem.Vocals, next);
            SettingsManager.SaveSettings();
        }

        private void ToggleLiveStaticLyrics()
        {
            bool cur = SettingsManager.Settings?.StaticVocalsMode?.Value ?? false;
            GameManager.VocalTrack?.SetStaticVocalsModeLive(!cur, GameManager.VisualTime);
        }

        private static void ToggleLiveVocalTrackPosition()
        {
            var setting = SettingsManager.Settings?.VocalTrackPosition;
            if (setting == null)
            {
                return;
            }

            setting.Value = setting.Value == VocalTrackPositionMode.Bottom
                ? VocalTrackPositionMode.Top
                : VocalTrackPositionMode.Bottom;
            SettingsManager.SaveSettings();
            TrackViewManager.ApplyLiveVocalTrackPositionIfPresent();
        }

        private static string FormatVocalTrackPositionLabel()
        {
            bool isBottom = SettingsManager.Settings?.VocalTrackPosition?.Value == VocalTrackPositionMode.Bottom;
            return isBottom ? "Track Position: Bottom (RB2)" : "Track Position: Top (RB3/RB4)";
        }

        private void ToggleLiveGuideVocalsMute()
        {
            var settings = SettingsManager.Settings;
            if (settings == null || !GameManager.HasIsolatedStem(SongStem.Vocals))
            {
                return;
            }

            float cur = settings.VocalsVolume.Value;
            float next = YARG.Tour.LiveVocalMixerState.IsMuted(cur) ? 1.0f : 0.0f;
            settings.VocalsVolume.Value = next;
            GlobalAudioHandler.SetVolumeSetting(SongStem.Vocals, next);
            SettingsManager.SaveSettings();
        }

        private int EffectiveVocalScrollSpeedMs =>
            GameplayOvershellRules.NormalizeVocalScrollSpeedMs(
                Player?.Profile?.VocalScrollSpeedMs ?? GameplayOvershellRules.DEFAULT_VOCAL_SCROLL_SPEED_MS);

        public void StepLiveVocalScrollSpeed(int stepDelta)
        {
            if (Player?.Profile == null)
            {
                return;
            }

            int nextMs = GameplayOvershellRules.StepVocalScrollSpeedMs(EffectiveVocalScrollSpeedMs, stepDelta);
            Player.Profile.VocalScrollSpeedMs = nextMs;
            YARG.Accounts.AccountContainer.CaptureRigFeelToActivePlayer(Player.Profile);
            PlayerContainer.SaveProfiles();
            GameManager?.VocalTrack?.SetVocalScrollSpeedLive(nextMs);
        }

        private void ToggleLiveAnyMicHarmony()
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            SettingsManager.Settings.AnyMicPlaysAnyHarmonyPart.Value =
                !SettingsManager.Settings.AnyMicPlaysAnyHarmonyPart.Value;
            SettingsManager.SaveSettings();
        }

        private void ToggleLiveThreeLaneHarmonyLyrics()
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            bool next = !SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value;
            GameManager?.VocalTrack?.SetThreeLaneHarmonyLyricsLive(next);
        }

        private IReadOnlyList<PlayerMenuItem> BuildVocalOptionsItems(System.Action popSubMenu)
        {
            var items = new List<PlayerMenuItem>(9)
            {
                new(
                    label: "Scroll Speed",
                    onConfirm: () => StepLiveVocalScrollSpeed(1),
                    onStep: StepLiveVocalScrollSpeed,
                    labelGetter: () => GameplayOvershellRules.FormatVocalScrollSpeedLabel(EffectiveVocalScrollSpeedMs)),
                new(
                    label: "Static Lyrics",
                    onConfirm: ToggleLiveStaticLyrics,
                    onStep: _ => ToggleLiveStaticLyrics(),
                    labelGetter: () => $"Static Lyrics: {((SettingsManager.Settings?.StaticVocalsMode?.Value ?? false) ? "On" : "Off")}"),
                new(
                    label: "Track Position",
                    onConfirm: ToggleLiveVocalTrackPosition,
                    onStep: _ => ToggleLiveVocalTrackPosition(),
                    labelGetter: FormatVocalTrackPositionLabel),
            };

            if (_chartSource == Instrument.Harmony)
            {
                items.Add(new(
                    label: "Harmony Matching",
                    onConfirm: ToggleLiveAnyMicHarmony,
                    onStep: _ => ToggleLiveAnyMicHarmony(),
                    labelGetter: () => $"Harmony Matching: {((SettingsManager.Settings?.AnyMicPlaysAnyHarmonyPart?.Value ?? true) ? "Any Part (RB3)" : "Assigned Part")}"));
                items.Add(new(
                    label: "Harmony Lanes",
                    onConfirm: ToggleLiveThreeLaneHarmonyLyrics,
                    onStep: _ => ToggleLiveThreeLaneHarmonyLyrics(),
                    labelGetter: () => $"Harmony Lanes: {((SettingsManager.Settings?.UseThreeLaneLyricsInHarmony?.Value ?? false) ? "3-Lane (View All)" : "2-Lane (Combined)")}"));
            }

            items.Add(new(
                label: "Mic Monitor",
                onConfirm: () => StepLiveMicMonitor(1),
                onStep: StepLiveMicMonitor,
                labelGetter: () => $"Mic Monitor: {GameplayOvershellRules.FormatPercent(SettingsManager.Settings?.VocalMonitoring?.Value ?? 0f)}"));
            items.Add(new(
                label: "Guide Vocals",
                onConfirm: ToggleLiveGuideVocalsMute,
                isEnabled: () => GameManager.HasIsolatedStem(SongStem.Vocals),
                onStep: StepLiveGuideVocals,
                labelGetter: () => GameManager.HasIsolatedStem(SongStem.Vocals)
                    ? $"Guide Stem: {YARG.Tour.LiveVocalMixerState.FormatPercentOrMuted(SettingsManager.Settings?.VocalsVolume?.Value ?? 1f)}"
                    : "Guide Stem: In Mix"));
            items.Add(new(
                label: "Bleed Guard",
                onConfirm: () => StepLiveBleedGuard(1),
                onStep: StepLiveBleedGuard,
                labelGetter: () => $"Bleed Guard: {FormatLiveBleedGuard()}"));
            items.Add(new(
                label: "Back",
                onConfirm: popSubMenu));

            return items;
        }

        private IReadOnlyList<PlayerMenuItem> GetPlayerMenuItems()
        {
            return GameplayOvershellMenuBuilder.BuildRootMenu(
                gameManager: GameManager,
                player: Player,
                canChangeDifficulty: false,
                canDropOutLocal: CanDropOut,
                closeMenu: () => ClosePlayerMenu(),
                pauseSongLocal: PauseSongFromOvershell,
                showDifficulties: null,
                pushSubMenu: (items, badge) => _hud?.PushPlayerSubMenu(items, badge),
                popSubMenu: () => _hud?.PopPlayerSubMenu(),
                buildInstrumentOptions: BuildVocalOptionsItems,
                dropOutLocal: DropOut,
                leaveOnlineBand: LeaveOnlineBandFromOvershell);
        }

        protected override void OnMenuInput(YargPlayer _, ref GameInput input)
        {
            if (input.Action != (int) MenuAction.Start || !input.Button)
            {
                return;
            }

            if (!IsActive || IsPlayerMenuOpen || WasPlayerMenuClosedThisFrame)
            {
                return;
            }

            if (RealGuitarTuner.Active != null)
            {
                GameManager.TogglePause();
                return;
            }

            if (GameManager.IsMultiplayerOvershellActive && CanOpenPlayerMenu)
            {
                if (!GameManager.CanOpenTrackOvershell)
                {
                    return;
                }

                OpenPlayerMenu();
                return;
            }

            if (!GameManager.CanPause)
            {
                return;
            }

            GameManager.TogglePause();
        }

        protected VocalsEngine CreateEngine()
        {
            DetachPartyPhraseHandler();
            DetachNeedleSources();
            var session = Player.VocalSession;
            var parameters = Player.IsReplay
                ? (VocalsEngineParameters) Player.EngineParameterOverride
                : Player.EnginePreset.Vocals.Create(StarMultiplierThresholds, SoloBonusStarMultiplierThresholds,
                    Player.Profile.CurrentDifficulty, MicDevice.UPDATES_PER_SECOND,
                    SettingsManager.Settings.VoiceActivatedVocalStarPower.Value,
                    partyVocalsMicCount: session.MicCount, partyVocalsChartSource: session.SourceInstrument);

            var construction = _allVocalParts == null
                ? VocalEngineFactory.Create(_chart, Player.Profile, session, parameters, VocalEngineConsumer.Gameplay)
                : VocalEngineFactory.CreateFromParts(SyncTrack, Player.Profile, session, parameters,
                    _allVocalParts, VocalEngineConsumer.Gameplay);
            var engine = construction.Engine;
            NoteTrack = construction.PrimaryTrack;
            _allVocalParts = construction.Parts.ToList();
            _originalAllVocalParts ??= _allVocalParts.Select(part => part.Clone()).ToList();
            EngineParams = (VocalsEngineParameters) engine.BaseParameters;
            HitWindow = EngineParams.HitWindow;
            EngineContainer = GameManager.GetEngineManagerFor(Player).Register(
                engine: engine,
                instrumentDifficulty: construction.RegistrationTrack,
                harmonyIndex: construction.RegistrationIndex,
                chart: _chart,
                rockMeterPreset: Player.RockMeterPreset,
                engineTimeOffset: Player.IsRemote ? 0.0 : InputCalibration);

            if (engine is PartyVocalsCoordinatorEngine coordinator)
                coordinator.OnPartyVocalsPhrase += OnPartyVocalsPhrase;

            engine.OnComboIncrement += OnComboIncrement;
            engine.OnComboReset += OnComboReset;

            engine.OnStarPowerPhraseHit += _ => OnStarPowerPhraseHit();
            engine.OnStarPowerStatus += OnStarPowerStatus;
            engine.OnStarPowerReady += OnStarPowerReady;

            engine.OnTargetNoteChanged += (note) =>
            {
                _lastTargetNote = note;
            };

            engine.OnPhraseHit += (percent, fullPoints, isLastPhrase) =>
            {
                if (!fullPoints)
                {
                    IsFc = false;
                }

                LastCombo = Combo;

                ShowTextNotifications(isLastPhrase);

                // Order is important here. ShowVocalPhraseResult() will skip showing AWESOME! if other, more important notifications are already showing.
                // The party event follows this callback. Keep streak/FC priority here,
                // but let its authoritative grade supply successful phrase feedback.
                _hud.ShowPhraseHit(percent, Combo,
                    engine is not PartyVocalsCoordinatorEngine || !fullPoints);
            };

            engine.OnNoteHit += (_, note) =>
            {
                if (note.IsPercussion && _percussionNoteLookup.TryGetValue(
                        (note.Tick, note.TickEnd), out var visualNote))
                {
                    _percussionTrack.HitPercussionNote(visualNote);
                }
            };

            engine.OnNoteMissed += (_, note) =>
            {
                if (note.IsVocalPhrase)
                {
                    if (!Player.IsRemote && LastCombo >= 2)
                    {
                        GlobalAudioHandler.PlaySoundEffect(SfxSample.NoteMiss);
                    }

                    LastCombo = Combo;
                    _hud.SetFullCombo(false);
                }
            };

            engine.OnSing += (singing) =>
            {
                _lastSingTime = singing
                    ? EffectiveInputTime
                    : null;
            };

            engine.OnHit += (hitting) =>
            {
                _lastHitTime = hitting
                    ? EffectiveInputTime
                    : null;
            };

            if (_handlesCountdown)
            {
                BuildAndBindEngineCountdowns(engine, session);
            }

            if (engine is PartyVocalsCoordinatorEngine party)
            {
                for (int mic = 0; mic < _needles.Count; mic++)
                {
                    var needle = _needles[mic];
                    needle.Source = party.SubEngines[mic];
                    needle.Source.OnTargetNoteChanged += needle.SetTarget;
                }
            }
            return engine;
        }

        private void DetachPartyPhraseHandler()
        {
            if (Engine is PartyVocalsCoordinatorEngine coordinator)
                coordinator.OnPartyVocalsPhrase -= OnPartyVocalsPhrase;
        }

        private void OnPartyVocalsPhrase(PhraseGrade grade, IReadOnlyList<PartyPartResult> parts, bool isLastPhrase)
        {
            if (Engine is PartyVocalsCoordinatorEngine coordinator && GameManager?.VocalTrack != null)
            {
                string key = GameManager.VocalTrack.RecordAndEvaluateJointHarmonyPhraseEnd(
                    Engine.NoteIndex,
                    coordinator,
                    parts);
                _hud.ShowHarmonyPhraseCalloutKey(key);
                return;
            }

            _hud.ShowPartyVocalsGrade(grade, Combo);
        }

        protected override void ResetVisuals()
        {
            _lastTargetNote = null;
            _lastSingTime = null;
            _lastHitTime = null;
            foreach (var needle in _needles)
            {
                needle.Target = null;
                needle.DisplayTarget = null;
                needle.LastSing = null;
                needle.LastHit = null;
                needle.View.Reset();
            }
            _hud.SetFullCombo(IsFc);
            _hud.ResetHarmonyMeters();
        }

        public override void ResetPracticeSection()
        {
            Engine.Reset(true);
            TotalNotes = BaseStats.TotalNotes;

            if (NoteTrack.Notes.Count > 0)
            {
                NoteTrack.Notes[0].OverridePreviousNote();
                NoteTrack.Notes[^1].OverrideNextNote();
            }

            _phraseIndex = -1;
            _percussionTrack.Initialize(NoteTrack.Notes);
            RebuildPercussionNoteLookup();

            base.ResetPracticeSection();
        }

        public override void SetReplayTime(double time)
        {
            _phraseIndex = -1;
            SetPercussionMode(show: false);
            _percussionTrack.Initialize(NoteTrack.Notes);

            base.SetReplayTime(time);
        }

        public override void Rewind(double visualTime)
        {
            foreach (var needle in _needles) needle.View.Stop();
        }

        public override void PostRewind(double visualTime)
        {
            ResetVisuals();
            UpdateVisuals(visualTime);
        }

        protected override void UpdateInputs(double time)
        {
            if (Engine is PartyVocalsCoordinatorEngine coordinator) coordinator.ResetMicSangFlags();
            // Push all inputs from mic
            if (!Player.IsReplay && !Player.IsRemote && _inputContext != null)
            {
                foreach (var input in _inputContext.GetInputsFromMic())
                {
                    var i = input;
                    OnGameInput(ref i);
                }
            }

            base.UpdateInputs(time);
        }

        private Color GetNeedleColor(int harmonyIndex)
        {
            if (_totalVocalists >= 2 && Player.VocalSession?.EffectiveSelection != VocalChartSelection.Harmonies)
            {
                return _partColor;
            }

            return _harmonyColors != null && Engine is PartyVocalsCoordinatorEngine
                ? _harmonyColors[Mathf.Clamp(harmonyIndex, 0, _harmonyColors.Length - 1)]
                : _partColor;
        }

        private bool IsInThreshold(double currentTime, double? lastTime)
        {
            if (lastTime is null)
            {
                return false;
            }

            return currentTime - lastTime.Value <= 1f / EngineParams.ApproximateVocalFps + 0.05;
        }

        protected override void UpdateVisuals(double visualTime)
        {
            if (!IsActive)
            {
                return;
            }

            UpdatePercussionPhrase(visualTime);
            UpdateSingNeedle();

            // Get combo meter fill & RB3DX Live Vocal Hit %
            float fill = 0f;
            bool inActivePhrase = Engine.PhraseTicksTotal != null && Engine.PhraseTicksTotal.Value != 0;
            if (inActivePhrase)
            {
                fill = (float) (Engine.PhraseTicksHit / Engine.PhraseTicksTotal.Value);
                fill /= (float) EngineParams.PhraseHitPercent;
            }

            // In multiplayer, don't double the score multiplier in the strikeline element
            // Otherwise, it looks like the band multiplier applies on top of the score multiplier
            var engineStats = Engine.EngineStats;
            int displayMultiplier = GameManager.TotalPlayers > 1 && engineStats.IsStarPowerActive
                ? engineStats.ScoreMultiplier / 2
                : engineStats.ScoreMultiplier;

            float bestPartyRatio = fill;
            bool anyPartyPartActive = inActivePhrase;
            if (_chartSource == Instrument.Harmony && Engine is PartyVocalsCoordinatorEngine coordinator)
            {
                double beatPhase = GameManager.BeatEventHandler.Visual.StrongBeat.CurrentPercentage;
                double maxPartMeter = 0.0;
                bool partInCurr = false;

                bool useJointMeters = (SettingsManager.Settings == null || SettingsManager.Settings.AnyMicPlaysAnyHarmonyPart.Value) &&
                    GameManager.VocalTrack != null &&
                    GameManager.VocalTrack.TryGetJointCombinedHarmonyMeters(out double jm0, out double jm1, out double jm2);
                double cm0 = 0.0, cm1 = 0.0, cm2 = 0.0;
                if (useJointMeters)
                {
                    GameManager.VocalTrack.TryGetJointCombinedHarmonyMeters(out cm0, out cm1, out cm2);
                }

                for (int part = 0; part < coordinator.PartCount; part++)
                {
                    double meterVal = useJointMeters
                        ? (part == 0 ? cm0 : (part == 1 ? cm1 : cm2))
                        : coordinator.CanonicalMeters[part];

                    bool inCurr = coordinator.PartInCurrentPhrase(part);
                    if (inCurr)
                    {
                        partInCurr = true;
                        if (meterVal > maxPartMeter)
                        {
                            maxPartMeter = meterVal;
                        }
                    }

                    var state = HarmonyMeterPresentation.Evaluate(
                        inCurr, coordinator.PartInNextPhrase(part),
                        coordinator.CurrentPhraseProgress, meterVal,
                        coordinator.AwesomeThreshold, beatPhase);
                    _hud.UpdateHarmonyMeter(part, state, _harmonyColors[part]);
                }

                if (partInCurr)
                {
                    anyPartyPartActive = true;
                    bestPartyRatio = Mathf.Max(
                        fill,
                        (float) (maxPartMeter / System.Math.Max(0.01, coordinator.AwesomeThreshold)));
                }
            }

            _hud.UpdateLiveHitPercent(bestPartyRatio, anyPartyPartActive);

            // Update HUD
            _hud.UpdateInfo(bestPartyRatio, displayMultiplier,
                (float) Engine.GetStarPowerBarAmount(), Engine.EngineStats.IsStarPowerActive);
        }

        protected override void OnStarPowerReady()
        {
            base.OnStarPowerReady();
            _hud.ShowNotification(TextNotificationType.StarPowerReady);
        }

        private void ShowTextNotifications(bool isLastPhrase)
        {
            if (SettingsManager.Settings.DisableTextNotifications.Value)
            {
                return;
            }

            var isStarPowerActive = Engine.EngineStats.IsStarPowerActive;
            _previousStarPowerPercent = Engine.GetStarPowerBarAmount();

            var isMaxMultiplier = Engine.EngineStats.ScoreMultiplier == (isStarPowerActive ? 8 : 4);

            if (!_hotStartChecked && isMaxMultiplier && IsFc)
            {
                _hud.ShowNotification(TextNotificationType.HotStart);
                _hotStartChecked = true;
            }

            if (Player.IsScoreValid && LastHighScore != null && !_newHighScoreShown && Score > LastHighScore)
            {
                _hud.ShowNotification(TextNotificationType.NewHighScore);
                _newHighScoreShown = true;
            }

            if (!isLastPhrase)
            {
                return;
            }
            if (IsFc)
            {
                _hud.ShowNotification(TextNotificationType.FullCombo);
            }
            else if (isMaxMultiplier)
            {
                _hud.ShowNotification(TextNotificationType.StrongFinish);
            }
        }

        private void InitializeNeedles(int firstMaterial, float trackSpeed, bool isHarmony)
        {
            transform.localPosition = Vector3.zero;
            // Clone only the visual subtree; the profile still owns one player and HUD.
            var originalRoot = _hittingParticleGroup.transform.parent;
            for (int mic = 0; mic < _micCount; mic++)
            {
                var root = mic == 0 ? originalRoot : Instantiate(originalRoot, transform);
                var renderer = mic == 0 ? _needleRenderer : FindClonedTransform(_needleRenderer.transform, originalRoot, root).GetComponent<MeshRenderer>();
                var model = renderer.gameObject;
                var rotation = mic == 0 ? _needleTransform : FindClonedTransform(_needleTransform, originalRoot, root);
                var particles = mic == 0 ? _hittingParticleGroup : FindClonedTransform(_hittingParticleGroup.transform, originalRoot, root).GetComponent<ParticleGroup>();
                var needleId = (firstMaterial - 1 + mic) % NEEDLES_COUNT + 1;
                _needleIds.Add(needleId);
                var material = Addressables.LoadAssetAsync<Material>($"VocalNeedle/{needleId}");
                _needleMaterials.Add(material);
                renderer.sharedMaterial = material.WaitForCompletion();
                foreach (var system in particles.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = system.main;
                    var speed = main.startSpeed;
                    speed.constant *= mic == 0 ? trackSpeed : 1f;
                    main.startSpeed = speed;
                }
                // Never shift Z (literal musical pitch height) off the note bar.
                // In Harmonies mode keep X dead on the strikeline with subtle depth Y layering;
                // in single-tube Unison duet mode apply only a tiny horizontal X micro-stagger so both
                // colored arrows remain legible while staying dead-center vertically on true pitch.
                Vector3 duetOffset = (_totalVocalists >= 2 && _micCount == 1)
                    ? new Vector3(
                        isHarmony ? 0f : (_vocalIndex == 0 ? -0.055f : 0.055f),
                        _vocalIndex == 0 ? 0.015f : -0.015f,
                        0f)
                    : Vector3.zero;
                _needles.Add(new NeedleState
                {
                    View = new VocalNeedleView(root, model, renderer, rotation, particles,
                        GetNeedleColor(Player.Profile.HarmonyIndex), duetOffset)
                });
            }
        }

        private static Transform FindClonedTransform(Transform original, Transform originalRoot, Transform cloneRoot)
        {
            var path = new Stack<int>();
            for (var current = original; current != originalRoot; current = current.parent)
                path.Push(current.GetSiblingIndex());
            while (path.Count > 0) cloneRoot = cloneRoot.GetChild(path.Pop());
            return cloneRoot;
        }

        private void DetachNeedleSources()
        {
            foreach (var needle in _needles)
            {
                if (needle.Source != null) needle.Source.OnTargetNoteChanged -= needle.SetTarget;
                needle.Source = null;
                needle.Target = null;
                needle.DisplayTarget = null;
                needle.LastSing = null;
                needle.LastHit = null;
            }
        }

        private void UpdateSingNeedle()
        {
            double nowTime = EffectiveInputTime;
            for (int mic = 0; mic < _needles.Count; mic++)
            {
                var needle = _needles[mic];
                float pitch = Engine.PitchSang;
                int part = AssignedHarmonyPartIndex;
                var target = _lastTargetNote;
                bool singing = IsInThreshold(nowTime, _lastSingTime);
                bool hitting = IsInThreshold(nowTime, _lastHitTime);
                if (Engine is PartyVocalsCoordinatorEngine party)
                {
                    if (party.DidMicSingThisTick(mic)) needle.LastSing = nowTime;
                    int matchedPart = -1;
                    if (GameManager?.VocalTrack != null &&
                        GameManager.VocalTrack.TryGetJointMicDisplayPart(this, mic, out int jointPart))
                    {
                        matchedPart = jointPart;
                    }
                    else
                    {
                        matchedPart = party.GetMicDisplayPart(mic);
                    }

                    if (matchedPart >= 0)
                    {
                        needle.LastHit = nowTime;
                        needle.DisplayPart = matchedPart;
                        needle.DisplayTarget = party.GetMicMatchedNoteForPart(mic, matchedPart) ?? party.GetMicDisplayNote(mic);
                    }
                    else if (party.DidMicSingThisTick(mic))
                    {
                        needle.LastHit = null;
                    }
                    singing = IsInThreshold(nowTime, needle.LastSing);
                    hitting = IsInThreshold(nowTime, needle.LastHit);
                    pitch = party.GetMicPitch(mic);
                    part = needle.DisplayPart;
                    target = hitting ? needle.DisplayTarget ?? needle.Target : needle.Target;
                }

                if (hitting && target != null && target.IsNonPitched && GameManager != null && !GameManager.Rewinding)
                {
                    GameManager.VocalTrack?.SetTalkieHitForPartThisFrame(part);
                }

                needle.View.Update(target, pitch, singing, hitting, GetNeedleColor(part), GameManager, EngineParams, _shouldHideNeedle);
            }
        }

        private void UpdatePercussionPhrase(double time)
        {
            // Prevent the HUD from hiding too quickly
            if (time < 0)
            {
                return;
            }

            while (ShouldAdvancePhraseIndex(time))
            {
                _phraseIndex++;

                // We've reached the end. No need to continue.
                if (_phraseIndex >= NoteTrack.Notes.Count)
                {
                    SetPercussionMode(false);
                    return;
                }

                var phrase = NoteTrack.Notes[_phraseIndex];
                SetPercussionMode(HasPercussion(phrase));
            }
        }

        private bool ShouldAdvancePhraseIndex(double time)
        {
            // Since phrases start at the note, and not sometime before it, use
            // the end times of phrases instead (where the phrase lines are). Problem
            // with this is that we still gotta account for the first phrase, so use
            // an index of -1 for that.
            bool beforeFirstPhrase = _phraseIndex == -1;
            if (beforeFirstPhrase)
            {
                // Track has no notes. Bail early.
                if (NoteTrack.Notes.Count <= 0)
                {
                    return false;
                }

                var firstPhrase = NoteTrack.Notes[0];
                var firstPhraseHasStarted = firstPhrase.Time <= time;
                return firstPhraseHasStarted || HasPercussion(firstPhrase);
            }

            bool atTheEndOfTrack = _phraseIndex >= NoteTrack.Notes.Count;
            if (atTheEndOfTrack)
            {
                return false;
            }

            var currentPhrase = NoteTrack.Notes[_phraseIndex];
            return currentPhrase.TimeEnd <= time;
        }

        private void SetPercussionMode(bool show)
        {
            _hud.SetHUDShowing(!show);
            _percussionTrack.ShowPercussionFret(show);
            _shouldHideNeedle = show;
        }

        private static bool HasPercussion(VocalNote phrase)
        {
            foreach (var note in phrase.ChildNotes)
            {
                if (note.IsPercussion)
                {
                    return true;
                }
            }

            return false;
        }

        public override void SetPracticeSection(uint start, uint end)
        {
            _allVocalParts = _originalAllVocalParts.Select(part =>
            {
                var sectionPart = part.Clone();
                sectionPart.NotePhrases.RemoveAll(phrase =>
                {
                    var note = phrase.PhraseParentNote;
                    bool startsInSection = note.Tick >= start && note.Tick < end;
                    bool notesFitInSection = note.ChildNotes.Count > 0 &&
                        note.ChildNotes.All(child => child.Tick >= start && child.TotalTickEnd <= end);
                    return !startsInSection && !notesFitInSection;
                });
                return sectionPart;
            }).ToList();

            _phraseIndex = -1;

            // Removed by EngineManager
            EngineContainer = null;

            Engine = CreateEngine();
            Engine.SetSpeed(GameManager.SongSpeed >= 1 ? GameManager.SongSpeed : 1);
            ResetPracticeSection();
        }

        private void RebuildPercussionNoteLookup()
        {
            _percussionNoteLookup.Clear();
            foreach (var phrase in NoteTrack.Notes)
            {
                foreach (var note in phrase.ChildNotes)
                {
                    if (note.IsPercussion)
                    {
                        _percussionNoteLookup[(note.Tick, note.TickEnd)] = note;
                    }
                }
            }
        }

        public override void SetStemMuteState(bool muted)
        {
            // Vocals has no stem muting
        }

        protected override bool InterceptInput(ref GameInput input)
        {
            var minimumTime = System.Math.Max(BaseEngine.LastQueuedInputTime, BaseEngine.CurrentTime);
            if (input.Time < minimumTime)
            {
                input = new GameInput(minimumTime, input.Action, input.Integer);
            }

            return false;
        }

        public override (ReplayFrame Frame, ReplayStats Stats) ConstructReplayData()
        {
            var profile = Player.IsReplay ? Player.RecordedFrame.Profile : Player.Profile;
            var frame = VocalReplayFrameWriter.Create(profile, EngineParams, Engine.EngineStats, ReplayInputs.ToArray(),
                Player.VocalSession);
            return (frame, Engine.EngineStats.ConstructReplayStats(Player.Profile.Name, Player.IsReplay));
        }
    }
}
