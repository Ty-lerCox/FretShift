using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using YARG.Core;
using YARG.Core.Chart;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Gameplay.HUD;
using YARG.Gameplay.Visuals;
using YARG.Helpers.Extensions;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Settings;

namespace YARG.Gameplay.Player
{
    public partial class VocalTrack : GameplayBehaviour
    {
        private enum PartColorAssignment
        {
            None,
            FreeHarmoniesFallback,
            FixedPart,
        }

        private struct Range
        {
            public float Min;
            public float Max;

            public Range(float min, float max)
            {
                Min = min;
                Max = max;
            }

            public Range(VocalsRangeShift range)
            {
                // Pad out range based on note width
                float minPitch = range.MinimumPitch - NOTE_WIDTH_MULTIPLIER / 2;
                float maxPitch = range.MaximumPitch + NOTE_WIDTH_MULTIPLIER / 2;

                // Ensure range is at least a minimum size
                float rangeMiddle = (range.MaximumPitch + range.MinimumPitch) / 2;
                Min = Math.Min(rangeMiddle - (MINIMUM_SEMITONE_RANGE / 2), minPitch);
                Max = Math.Max(rangeMiddle + (MINIMUM_SEMITONE_RANGE / 2), maxPitch);

                var rangePadding = (Max - Min) * RANGE_PADDING_PERCENT;
                Min -= rangePadding;
                Max += rangePadding;
            }
        }

        private static readonly int _alphaMultiplier = Shader.PropertyToID("AlphaMultiplier");
        private static readonly int _laneColor1 = Shader.PropertyToID("_LaneColor1");
        private static readonly int _laneColor2 = Shader.PropertyToID("_LaneColor2");
        private static readonly int _laneColor3 = Shader.PropertyToID("_LaneColor3");
        private static readonly int _laneCount = Shader.PropertyToID("_LaneCount");

        public Color[] Colors { get; } = new Color[3];
        internal Instrument SourceInstrument => _originalVocalsTrack.Instrument;
        private readonly PartColorAssignment[] _partColorAssignments = new PartColorAssignment[3];
        private MaterialPropertyBlock _trackMaterialProperties;

        /// <summary>
        /// Time offset relative to 1.0 note speed
        /// </summary>
        public const float SPAWN_TIME_OFFSET = 25f;

        public float SpawnTimeOffset => SPAWN_TIME_OFFSET / TrackSpeed;

        // NOTE: all of these top and bottom edge variables are relative to the note spawners
        // which are off by 0.07 units. I'm not entirely sure where this offset originated from,
        // however it should eventually be fixed.

        /// <summary>
        /// The top edge of the vocal highway track when playing with 1 lyric lane
        /// </summary>
        private const float TRACK_TOP_ONE_LANE = 1.22f;

        /// <summary>
        /// The top edge of the vocal highway track when playing with 2 lyric lanes
        /// </summary>
        private const float TRACK_TOP_TWO_LANE = 0.86f;

        /// <summary>
        /// The top edge of the vocal highway track when playing with 3 lyric lanes
        /// </summary>
        private const float TRACK_TOP_THREE_LANE = 0.60f;

        /// <summary>
        /// The bottom edge of the vocal highway track
        /// </summary>
        private const float TRACK_BOTTOM = -0.58f;

        /// <summary>
        /// The amount of additional padding to apply to the visible semi-tone range, expressed as a percentage.
        /// </summary>
        private const float RANGE_PADDING_PERCENT = 0.1f;

        private const float NOTE_WIDTH_MULTIPLIER = 2.10f;

        /// <summary>
        /// The minimum vocal range that should be displayed on the vocal highway, in semi-tones.
        /// </summary>
        private const float MINIMUM_SEMITONE_RANGE = 20;

        /// <summary>
        /// The minimum amount of time a vocal range shift should take, in seconds.
        /// </summary>
        private const double MINIMUM_SHIFT_TIME = 0.25;

        /// <summary>
        /// The standard scaling factor for vocal scroll speeds.
        /// </summary>
        private const float STANDARD_SCROLL_SPEED = 5f;

        /// <summary>
        /// The minimum allowed aspect ratio for the vocal track
        /// </summary>
        private const float MIN_ASPECT_RATIO = 8.0f;

        /// <summary>
        /// The maximum allowed aspect ratio for the vocal track
        /// </summary>
        private const float MAX_ASPECT_RATIO = 13.0f;

        [SerializeField]
        private VocalsPlayer _vocalPlayerPrefab;
        [SerializeField]
        private VocalPercussionTrack _percussionTrackPrefab;

        [Space]
        [SerializeField]
        private MeshRenderer _trackRenderer;
        [SerializeField]
        private Material[] _trackMaterials;

        [Space]
        [SerializeField]
        private MeshRenderer _oneLaneGuidelineRenderer;
        [SerializeField]
        private MeshRenderer _twoLaneGuidelineRenderer;
        [SerializeField]
        private MeshRenderer _threeLaneGuidelineRenderer;

        [Space]
        [SerializeField]
        private MeshRenderer _oneLaneStarpowerOverlay;
        [SerializeField]
        private MeshRenderer _twoLaneStarpowerOverlay;
        [SerializeField]
        private MeshRenderer _threeLaneStarpowerOverlay;

        [Space]
        [SerializeField]
        private CountdownDisplay _countdownDisplay;

        [Space]
        [SerializeField]
        private Camera _trackCamera;
        [SerializeField]
        private Transform _playerContainer;
        [SerializeField]
        private Transform _percussionTrackContainer;
        [SerializeField]
        private VocalLyricContainer _lyricContainer;

        [Space]
        [SerializeField]
        private Pool[] _notePools;
        [SerializeField]
        private Pool _talkiePool;
        [SerializeField]
        private Pool _phraseLinePool;

        private readonly List<VocalsPlayer> _vocalPlayers = new();

        private RectTransform _vocalsImage;

        private float _currentTrackTop;
        private Material _starpowerMaterial;

        private VocalsTrack _originalVocalsTrack;
        private VocalsTrack _vocalsTrack;

        private Material _guidelineMaterial;
        private TextMeshPro _lyricWidthTester;

        private bool _isRangeChanging;
        private Range _viewRange;
        private Range _targetRange;
        private Range _previousRange;

        private int _nextRangeIndex = 1;
        private double _changeStartTime;
        private double _changeEndTime;
        private bool _staticHoldTextInitialized;

        private static int _totalHarms;

        private YargPlayer _primaryVocalPlayer;
        private float? _chartScrollSpeedScalingFactor;
        private int _jointHarmonyResolvedFrame = -1;
        private uint _activeTalkieHitPartMask;
        private readonly List<(VocalsPlayer Player, int MicIndex)> _jointMicOwners = new(4);
        private readonly uint[] _jointMicHitMasks = new uint[8];
        private readonly int[] _jointMicResolvedParts = new int[8];
        private readonly double[] _jointCombinedMeters = new double[3];
        private bool _hasJointCombinedMeters;
        private int _lastJointEndedPhraseIndex = -1;
        private readonly double[] _lastJointEndedPhraseRatios = new double[3];

        public float TrackSpeed { get; private set; }
        public float BaseChartScrollSpeedFactor { get; private set; } = 1f;

        public int LyricLaneCount { get; private set; }

        [HideInInspector]
        public bool AllowStarPower;

        /// <summary>
        /// The original (full-song) vocals track, before any practice section clipping.
        /// Used by systems such as <see cref="Gameplay.Player.GuidePitchManager"/> that
        /// need access to the complete note data.
        /// </summary>
        public VocalsTrack OriginalVocalsTrack => _originalVocalsTrack;

        /// <summary>
        /// How far unselected harmony parts' note colors are pulled toward grey when the
        /// practice guide pitch is enabled (0 = unchanged, 1 = fully grey).
        /// </summary>
        private const float UNSELECTED_DESATURATION = 1.0f;

        /// <summary>
        /// How much alpha unselected harmony parts' note colors keep when the practice guide
        /// pitch is enabled (1 = fully opaque, 0 = invisible). Unselected elements stay faintly
        /// visible: the talkie shaders (VocalsTalkieFade shadergraph, via VocalTalkieElement)
        /// consume alpha and apply their own 0.2 fade, so 0.5 here renders unselected talkies
        /// at half their normal opacity (0.5 × the talkie shader's 0.2 fade = ~10%),
        /// still greyscale. The note
        /// lines and glow (VocalsColorFade / VocalsGlow shadergraphs) use alpha-ignoring
        /// shaders, so they remain visible greyscale.
        /// </summary>
        private const float UNSELECTED_ALPHA = 0.5f;

        public const float ISOLATED_DIMMED_OPACITY = 0.24f;
        private static readonly Color RibbonDarkTint = new(0.043f, 0.047f, 0.071f, 1f); // #0B0C12

        /// <summary>
        /// The harmony part currently targeted by the practice-mode guide pitch, or -1 when
        /// guide pitch is off (the default outside practice mode).
        /// </summary>
        public int GuidePitchPart { get; private set; } = -1;

        /// <summary>
        /// Practice-mode View Track isolation: -1 shows all parts ("Lead &amp; Harmonies"),
        /// while 0/1/2 isolates that individual harmony part, dimming all other pitch tubes
        /// to ~24% visual opacity and hiding lyrics for all non-selected tracks.
        /// </summary>
        public int IsolatedHarmonyPart { get; private set; } = -1;

        public event Action<int> IsolatedHarmonyPartChanged;

        public int ActiveHarmonyPartCount => _totalHarms;

        public bool IsHarmonyPartDimmed(int harmonyPart) =>
            IsolatedHarmonyPart >= 0 && harmonyPart != IsolatedHarmonyPart;

        public bool IsHarmonyPartLyricsHidden(int harmonyPart) =>
            IsolatedHarmonyPart >= 0 && harmonyPart != IsolatedHarmonyPart;

        public int CountActiveLyricsForPart(int harmonyPart) =>
            _lyricContainer != null ? _lyricContainer.CountActiveLyricsForPart(harmonyPart) : 0;

        public int CountActiveLyricsInLane(int laneIndex) =>
            _lyricContainer != null ? _lyricContainer.CountActiveLyricsInLane(laneIndex) : 0;

        public bool TryGetRenderedHighwayScreenRect(HighwayCameraRendering rendering, out Rect screenRect)
        {
            screenRect = Rect.zero;
            if (rendering == null || _trackRenderer == null)
            {
                return false;
            }

            return rendering.TryProjectVocalWorldBoundsToScreen(_trackRenderer.bounds, out screenRect);
        }

        public List<Rect> GetVisibleLyricScreenRectsForPart(int harmonyPart, HighwayCameraRendering rendering)
        {
            var rects = new List<Rect>();
            if (_lyricContainer == null || rendering == null)
            {
                return rects;
            }

            Rect highwayRect = TryGetRenderedHighwayScreenRect(rendering, out var hr)
                ? hr
                : new Rect(0f, 0f, Screen.width, Screen.height);

            var worldBounds = new List<Bounds>();
            _lyricContainer.CollectActiveLyricWorldBounds(harmonyPart, worldBounds);
            foreach (var wb in worldBounds)
            {
                if (rendering.TryProjectVocalWorldBoundsToScreen(wb, out var sr) &&
                    sr.width > 1f &&
                    sr.height > 1f &&
                    sr.xMax > highwayRect.xMin + 16f &&
                    sr.xMin < highwayRect.xMax - 16f)
                {
                    rects.Add(sr);
                }
            }

            return rects;
        }

        /// <summary>
        /// Returns the display color for a harmony part's note visuals. When Practice View Track
        /// isolation is active (<see cref="IsolatedHarmonyPart"/> &gt;= 0), non-selected pitch tubes
        /// dim cleanly to ~24% visual intensity against the Stage Noir vocal ribbon (#0B0C12).
        /// </summary>
        public Color GetPartColor(int harmonyPart)
        {
            int idx = Mathf.Clamp(harmonyPart, 0, Colors.Length - 1);
            var color = Colors[idx];
            if (IsHarmonyPartDimmed(idx))
            {
                color = Color.Lerp(RibbonDarkTint, color, ISOLATED_DIMMED_OPACITY);
                color.a = ISOLATED_DIMMED_OPACITY;
            }

            return color;
        }

        private static Color Desaturated(Color color)
        {
            float gray = color.grayscale;
            return new Color(gray, gray, gray, color.a);
        }

        public void SetGuidePitchPart(int part)
        {
            GuidePitchPart = part;
        }

        /// <summary>
        /// Sets Practice View Track isolation (-1 = Lead &amp; Harmonies, 0 = HARM1/Lead, 1 = HARM2, 2 = HARM3),
        /// immediately dimming non-selected pitch tubes to ~24% opacity and hiding all non-selected track lyrics.
        /// </summary>
        public void SetIsolatedHarmonyPart(int part)
        {
            if (IsolatedHarmonyPart == part)
            {
                return;
            }

            IsolatedHarmonyPart = part;
            if (_lyricContainer != null)
            {
                _lyricContainer.IsolatedHarmonyPart = part;
            }

            RefreshTrackLaneColors();
            RefreshAllSpawnedNoteColors();
            RefreshLyricsForCurrentTime(GameManager != null ? GameManager.VisualTime : 0.0);
            IsolatedHarmonyPartChanged?.Invoke(part);
        }

        private void RefreshAllSpawnedNoteColors()
        {
            if (_notePools != null)
            {
                foreach (var pool in _notePools)
                {
                    if (pool == null) continue;
                    foreach (var pooled in pool.AllSpawned)
                    {
                        if (pooled is not VocalNoteElement note)
                            continue;

                        note.RefreshColor();
                        note.UpdateLinePoints();
                    }
                }
            }

            if (_talkiePool != null)
            {
                foreach (var pooled in _talkiePool.AllSpawned)
                {
                    if (pooled is VocalTalkieElement talkie)
                    {
                        talkie.RefreshColor();
                    }
                }
            }
        }

        public float CurrentNoteWidth =>
            ((_currentTrackTop - TRACK_BOTTOM) / (_viewRange.Max - _viewRange.Min)) * NOTE_WIDTH_MULTIPLIER;

        protected override void GameplayAwake()
        {
            _trackMaterialProperties = new MaterialPropertyBlock();
        }

        private void Start()
        {
            Assert.AreEqual(_notePools.Length, 3,
                "Note pools must be of length three (one for each harmony part).");
        }

        /// <summary>
        /// Returns the vocal track's camera for registration
        /// with <see cref="HighwayCameraRendering"/>. The camera's standalone rendering is
        /// disabled here so the shared highway camera owns the output.
        /// </summary>
        public Camera GetTrackCamera()
        {
            return _trackCamera;
        }

        public void InitializeCamera(RectTransform vocalsImage)
        {
            _vocalsImage = vocalsImage;

            // Reset the Rect to full screen. HighwayCameraRendering applies the vocal layout
            // through the orthographic projection matrix.
            _trackCamera.rect = new Rect(0, 0, 1, 1);

            // Disable standalone rendering. HighwayCameraRendering still uses this camera
            // as a matrix/config source for shared highway rendering.
            _trackCamera.enabled = false;
        }

        public Rect GetVocalLayoutRect()
        {
            var vocalsSize = _vocalsImage.ToScreenSpace();
            var imageAspectRatio = vocalsSize.width / Mathf.Max(1f, vocalsSize.height);
            var clampedAspectRatio = Math.Clamp(imageAspectRatio, MIN_ASPECT_RATIO, MAX_ASPECT_RATIO);

            float heightPixels = vocalsSize.height;
            float widthPixels = heightPixels * clampedAspectRatio;

            // Convert to normalized coordinates
            float heightNormalized = heightPixels / Mathf.Max(1f, Screen.height);
            float widthNormalized = widthPixels / Mathf.Max(1f, Screen.width);

            float xPos = (1.0f - widthNormalized) / 2.0f;

            bool isBottomRb2 = SettingsManager.Settings?.VocalTrackPosition?.Value == VocalTrackPositionMode.Bottom;
            if (isBottomRb2)
            {
                float bottomYNormalized = Mathf.Clamp01(vocalsSize.y / Mathf.Max(1f, Screen.height));
                return new Rect(xPos, bottomYNormalized, widthNormalized, heightNormalized);
            }

            // Center horizontally and position below stats overlay in Top (RB3/RB4) mode
            float statsHeightNormalized = StatsManager.Instance != null
                ? StatsManager.Instance.GetComponent<RectTransform>().ToScreenSpace().height / Mathf.Max(1f, Screen.height)
                : 0f;
            float yPos = 1.0f - heightNormalized - statsHeightNormalized;

            return new Rect(xPos, yPos, widthNormalized, heightNormalized);
        }

        private static Color ResolveDefaultOrProfileVocalColor(ColorProfile colorProfile, int partIndex, bool isHarmony)
        {
            if (colorProfile == null || ReferenceEquals(colorProfile, ColorProfile.Default))
            {
                return YARG.UI.Material10Ft.MaterialTokens.GetHarmonyPartAccent(partIndex);
            }

            var raw = colorProfile.Vocals.GetPartColor(partIndex, isHarmony);
            var defaultRaw = ColorProfile.Default.Vocals.GetPartColor(partIndex, isHarmony);
            if (raw == defaultRaw)
            {
                return YARG.UI.Material10Ft.MaterialTokens.GetHarmonyPartAccent(partIndex);
            }

            return raw.ToUnityColor();
        }

        public void Initialize(VocalsTrack vocalsTrack, YargPlayer primaryPlayer, float? trackSpeed)
        {
            _originalVocalsTrack = vocalsTrack;

            // Each lane is assigned later by the player singing that part. Start
            // with the legacy defaults so unclaimed lanes are not affected by the
            // profile of whichever player initialized the shared vocal track.
            bool isHarmony = vocalsTrack.Instrument is Instrument.Harmony or Instrument.PartyVocals;
            IsolatedHarmonyPart = -1;
            GuidePitchPart = -1;
            Array.Clear(_partColorAssignments, 0, _partColorAssignments.Length);
            for (int i = 0; i < Colors.Length; i++)
            {
                Colors[i] = YARG.UI.Material10Ft.MaterialTokens.GetHarmonyPartAccent(i);
            }

            // Apply the modifiers of the primary player. All players should have the
            // same modifier(s) chosen.
            foreach (var part in _originalVocalsTrack.Parts)
            {
                primaryPlayer.Profile.ApplyVocalModifiers(part);
            }

            _primaryVocalPlayer = primaryPlayer;
            _chartScrollSpeedScalingFactor = trackSpeed ?? TryReadUnpackedIniSongScrollSpeedScaling(GameManager?.Song);
            _jointHarmonyResolvedFrame = -1;
            _activeTalkieHitPartMask = 0u;
            _hasJointCombinedMeters = false;
            _lastJointEndedPhraseIndex = -1;
            Array.Clear(_lastJointEndedPhraseRatios, 0, _lastJointEndedPhraseRatios.Length);

            // Backfill synthetic isolation-only lyrics from Lead/HARM1 onto any HARM2/HARM3 phrase that
            // has pitched notes without authored LyricEvents, tracking their (PartIndex, Tick) keys so
            // they ONLY appear during Practice single-part isolation while real chart $-lyrics remain unhidden.
            var syntheticKeys = BackfillSharedHarmonyLyricsForIsolation(_originalVocalsTrack);
            _lyricContainer.SetSyntheticIsolationLyricKeys(syntheticKeys);

            _vocalsTrack = _originalVocalsTrack.Clone();

            float scalingFactor;

            // If the chart provided a vocal scrolling speed, use it. Note that the default value of 2300 in DTAs
            // is treated as no value.
            if (_chartScrollSpeedScalingFactor is not null)
            {
                scalingFactor = _chartScrollSpeedScalingFactor.Value;
            }

            // If we're in scrolling lyrics mode and weren't provided a vocal scroll speed, determine if we need
            // to increase the speed to keep the lyrics from being pushed too far out of sync.
            else if (!SettingsManager.Settings.StaticVocalsMode.Value)
            {
                scalingFactor = GetScrollSpeedScalingFactor(vocalsTrack.Parts);
            }

            // If we're in static lyrics mode, we don't need to worry about checking the lyric offsets.
            else
            {
                scalingFactor = 1f;
            }

            BaseChartScrollSpeedFactor = scalingFactor;
            float userSpeedScale = YARG.Gameplay.HUD.GameplayOvershellRules.GetVocalScrollSpeedScale(
                primaryPlayer?.Profile?.VocalScrollSpeedMs ?? YARG.Gameplay.HUD.GameplayOvershellRules.DEFAULT_VOCAL_SCROLL_SPEED_MS);
            TrackSpeed = BaseChartScrollSpeedFactor * userSpeedScale * STANDARD_SCROLL_SPEED;

            _lyricContainer.TrackSpeed = TrackSpeed;
            _lyricContainer.IsolatedHarmonyPart = -1;

            // Reset first
            _totalHarms = 0;

            // Get the number of harmony parts in the song
            var parts = _vocalsTrack.Parts;
            foreach (var part in parts)
            {
                if (part.IsHarmony && part.NotePhrases.Count > 0)
                {
                    _totalHarms++;
                }
            }

            // Choose the correct amount of lanes
            LyricLaneCount = 1;
            if (vocalsTrack.Instrument == Instrument.Harmony || vocalsTrack.Instrument == Instrument.PartyVocals)
            {
                LyricLaneCount = _totalHarms switch
                {
                    1 => 1, // Just in case there's a 1-harm chart
                    2 => 2,
                    3 => SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value ? 3 : 2,
                    _ => 3,
                };
            }

            // Create trackers and indices
            _phraseMarkerIndices = new int[parts.Count];
            _scrollingNoteTrackers = new ScrollingPhraseNoteTracker[parts.Count];
            _scrollingLyricTrackers = new ScrollingPhraseNoteTracker[parts.Count];
            _staticPhraseTrackers = new StaticPhraseTracker[parts.Count];
            _staticPhraseQueues = new Queue<VocalStaticLyricPhraseElement>[parts.Count];



            // Create PhraseNoteTrackers
            for (int i = 0; i < parts.Count; i++)
            {
                _scrollingNoteTrackers[i] = new ScrollingPhraseNoteTracker(parts[i], false);
                _scrollingLyricTrackers[i] = new ScrollingPhraseNoteTracker(parts[i], true);
                _staticPhraseTrackers[i] = CreateStaticPhraseTracker(parts, i);
                _staticPhraseQueues[i] = new Queue<VocalStaticLyricPhraseElement>();
            }

            // Set the correct track material and track top constant
            _trackRenderer.material = _trackMaterials[LyricLaneCount - 1];
            _lyricContainer.ConfigureLanePositions(LyricLaneCount);
            RefreshTrackLaneColors();
            _currentTrackTop = LyricLaneCount switch
            {
                1 => TRACK_TOP_ONE_LANE,
                2 => TRACK_TOP_TWO_LANE,
                3 => TRACK_TOP_THREE_LANE,
                _ => throw new Exception("Unreachable.")
            };

            // Initialize the starpower overlays
            _oneLaneStarpowerOverlay.gameObject.SetActive(LyricLaneCount == 1);
            _twoLaneStarpowerOverlay.gameObject.SetActive(LyricLaneCount == 2);
            _threeLaneStarpowerOverlay.gameObject.SetActive(LyricLaneCount == 3);
            _starpowerMaterial = LyricLaneCount switch
            {
                1 => _oneLaneStarpowerOverlay.material,
                2 => _twoLaneStarpowerOverlay.material,
                3 => _threeLaneStarpowerOverlay.material,
                _ => throw new Exception("Unreachable.")
            };

            // Initialize the guideline renderers
            _oneLaneGuidelineRenderer.gameObject.SetActive(LyricLaneCount == 1);
            _twoLaneGuidelineRenderer.gameObject.SetActive(LyricLaneCount == 2);
            _threeLaneGuidelineRenderer.gameObject.SetActive(LyricLaneCount == 3);
            _guidelineMaterial = LyricLaneCount switch
            {
                1 => _oneLaneGuidelineRenderer.material,
                2 => _twoLaneGuidelineRenderer.material,
                3 => _threeLaneGuidelineRenderer.material,
                _ => throw new Exception("Unreachable.")
            };

            if (!_staticHoldTextInitialized)
            {
                var fadeMat = _lyricContainer != null ? _lyricContainer.GetHighContrastFadeMaterial() : null;
                for (int i = 0; i < _staticLyricHoldText.Length; i++)
                {
                    _staticLyricHoldText[i].Initialize(i, fadeMat);
                }

                _staticHoldTextInitialized = true;
            }

            SyncStaticHoldTextLanePositions();

            ApplyStaticHoldTextVisibility(SettingsManager.Settings.StaticVocalsMode.Value);

            // this should never happen, yell in the logs if it does
            if (_vocalsTrack.RangeShifts.Count < 1)
            {
                YargLogger.Fail("No vocal range shifts were calculated!");
                _vocalsTrack.RangeShifts.Add(new(48, 72, 0, 0, 0, 0));
            }

            // Set pitch range
            SetRange(_vocalsTrack.RangeShifts[0]);

            // Hide overlay
            _starpowerMaterial.SetFloat(_alphaMultiplier, 0f);

            PrepareLyricSpawns();
            PrewarmVocalPools();

            AllowStarPower = true;
        }

        /// <summary>
        /// Applies a vocal player's selected color profile to the parts that player can sing.
        /// A fixed-part singer owns their lane's color. Free Harmonies supplies profile colors
        /// for every otherwise-unclaimed part, regardless of player initialization order.
        /// </summary>
        public void AssignPartColor(YargPlayer player)
        {
            var session = player.VocalSession;
            if (session.SourceInstrument != SourceInstrument)
            {
                return;
            }

            bool isHarmony = session.SourceInstrument == Instrument.Harmony;
            if (session.EffectiveSelection == VocalChartSelection.Harmonies)
            {
                bool changed = false;
                for (int partIndex = 0; partIndex < Colors.Length; partIndex++)
                {
                    changed |= TryAssignPartColor(player, partIndex, isHarmony,
                        PartColorAssignment.FreeHarmoniesFallback);
                }

                if (changed)
                {
                    RefreshTrackLaneColors();
                }
                return;
            }

            int fixedPartIndex = session.EffectiveSelection.GetHarmonyPartIndex() ?? 0;
            if (TryAssignPartColor(player, fixedPartIndex, isHarmony, PartColorAssignment.FixedPart))
            {
                RefreshTrackLaneColors();
            }
        }

        private bool TryAssignPartColor(YargPlayer player, int partIndex, bool isHarmony,
            PartColorAssignment assignment)
        {
            if (partIndex < 0 || partIndex >= Colors.Length)
            {
                YargLogger.LogFormatWarning("Cannot assign vocal color for out-of-range part {0}.", partIndex);
                return false;
            }

            // The first assignment at a given priority wins. A fixed-part singer may replace
            // an earlier Free Harmonies fallback, but a fallback never replaces a fixed owner.
            if ((int) _partColorAssignments[partIndex] >= (int) assignment)
            {
                return false;
            }

            Colors[partIndex] = ResolveDefaultOrProfileVocalColor(player.ColorProfile, partIndex, isHarmony);
            _partColorAssignments[partIndex] = assignment;
            return true;
        }

        private void SyncStaticHoldTextLanePositions()
        {
            if (_staticLyricHoldText == null || _staticLyricHoldText.Length < 3)
            {
                return;
            }

            float topZ = LyricLaneCount >= 3 ? VocalLyricContainer.TOP_THREE_LANE_Z : VocalLyricContainer.TOP_TWO_LANE_Z;
            _staticLyricHoldText[0].transform.localPosition = _staticLyricHoldText[0].transform.localPosition.WithZ(VocalLyricContainer.BOTTOM_LANE_Z);
            _staticLyricHoldText[1].transform.localPosition = _staticLyricHoldText[1].transform.localPosition.WithZ(VocalLyricContainer.MIDDLE_LANE_Z);
            _staticLyricHoldText[2].transform.localPosition = _staticLyricHoldText[2].transform.localPosition.WithZ(topZ);
        }

        private void RefreshTrackLaneColors()
        {
            if (_trackRenderer == null || _trackMaterialProperties == null)
            {
                return;
            }

            _trackRenderer.GetPropertyBlock(_trackMaterialProperties);
            _trackMaterialProperties.SetColor(_laneColor1, GetPartColor(0));
            if (LyricLaneCount >= 3)
            {
                // In 3-lane mode ("View All Tracks"), Top rail (_laneColor2, uv.y 0.855..0.98) is H3 (Gold)
                // and Middle rail (_laneColor3, uv.y 0.70..0.848) is H2 (Orange), matching [H3 Top, H2 Middle, H1 Bottom]!
                _trackMaterialProperties.SetColor(_laneColor2, GetPartColor(2));
                _trackMaterialProperties.SetColor(_laneColor3, GetPartColor(1));
            }
            else
            {
                _trackMaterialProperties.SetColor(_laneColor2, GetPartColor(1));
                _trackMaterialProperties.SetColor(_laneColor3, GetPartColor(2));
            }
            _trackMaterialProperties.SetFloat(_laneCount, LyricLaneCount);
            _trackRenderer.SetPropertyBlock(_trackMaterialProperties);
        }

        public VocalsPlayer CreatePlayer()
        {
            var player = Instantiate(_vocalPlayerPrefab, _playerContainer);
            _vocalPlayers.Add(player);

            return player;
        }

        public VocalPercussionTrack CreatePercussionTrack()
        {
            var percussionTrack = Instantiate(_percussionTrackPrefab, _percussionTrackContainer);

            // Space out the percussion tracks evenly
            const float FULL_HEIGHT = TRACK_TOP_ONE_LANE - TRACK_BOTTOM;
            var offset = FULL_HEIGHT / (_percussionTrackContainer.childCount + 1);
            for (int i = 0; i < _percussionTrackContainer.childCount; i++)
            {
                var child = _percussionTrackContainer.GetChild(i);
                child.localPosition = child.localPosition.WithZ(TRACK_TOP_ONE_LANE - offset * (i + 1));
            }

            return percussionTrack;
        }

        public void UpdateCountdown(double countdownLength, double endTime)
        {
            if (_countdownDisplay == null)
            {
                return;
            }

            _countdownDisplay.UpdateCountdown(countdownLength, endTime);
        }

        private void Update()
        {
            double time = GameManager.VisualTime;

            // Handle range changes
            var ranges = _vocalsTrack.RangeShifts;
            while (_nextRangeIndex < ranges.Count && ranges[_nextRangeIndex].Time < time)
            {
                StartRangeChange(ranges[_nextRangeIndex]);
                _nextRangeIndex++;
            }

            // Update the range
            if (_isRangeChanging)
            {
                float changePercent = (float)YargMath.InverseLerpD(_changeStartTime, _changeEndTime, time);

                if (changePercent >= 1f)
                {
                    // If the change has finished, stop!
                    _isRangeChanging = false;
                    _viewRange.Min = _targetRange.Min;
                    _viewRange.Max = _targetRange.Max;
                    UpdateHighwayGuidelines();
                }
                else
                {
                    float newMin = Mathf.Lerp(_previousRange.Min, _targetRange.Min, changePercent);
                    float newMax = Mathf.Lerp(_previousRange.Max, _targetRange.Max, changePercent);

                    _viewRange.Min = newMin;
                    _viewRange.Max = newMax;
                    UpdateHighwayGuidelines();
                }

                // Update notes to match new range values
                // Doing this in VocalNoteElement.UpdateElement is less reliable
                // and doesn't correctly update in the last frame of the range shift
                foreach (var pool in _notePools)
                {
                    foreach (var pooled in pool.AllSpawned)
                    {
                        if (pooled is not VocalNoteElement note)
                            continue;

                        note.UpdateLinePoints();
                    }
                }
            }

            // Try to spawn lyrics and notes
            UpdateSpawning();

            // Fade on/off the starpower overlay
            bool starpowerActive = IsAnyStarPowerActive();
            float currentStarpower = _starpowerMaterial.GetFloat(_alphaMultiplier);
            if (starpowerActive)
            {
                _starpowerMaterial.SetFloat(_alphaMultiplier,
                    Mathf.Lerp(currentStarpower, 1f, Time.deltaTime * 2f));
            }
            else
            {
                _starpowerMaterial.SetFloat(_alphaMultiplier,
                    Mathf.Lerp(currentStarpower, 0f, Time.deltaTime * 4f));
            }
        }

        private bool IsAnyStarPowerActive()
        {
            for (int i = 0; i < _vocalPlayers.Count; i++)
            {
                if (_vocalPlayers[i].Engine.EngineStats.IsStarPowerActive)
                {
                    return true;
                }
            }

            return false;
        }

        private void UpdateHighwayGuidelines()
        {
            const int DEFAULT_GUIDELINE_SCALE = 24;     // The semi-tone range of the guideline texture

            var scale = (_viewRange.Max - _viewRange.Min) / DEFAULT_GUIDELINE_SCALE;
            var offset = (_viewRange.Min % DEFAULT_GUIDELINE_SCALE) / DEFAULT_GUIDELINE_SCALE;
            _guidelineMaterial.mainTextureOffset = new Vector2(1, offset);
            _guidelineMaterial.mainTextureScale = new Vector2(1, scale);
        }

        private void SetRange(VocalsRangeShift range)
        {
            _previousRange = _viewRange;
            _targetRange = new Range(range);
            _viewRange = _targetRange;

            _changeStartTime = range.Time;
            _changeEndTime = range.Time;
            _isRangeChanging = false;

            UpdateHighwayGuidelines();
        }

        private void StartRangeChange(VocalsRangeShift range)
        {
            _previousRange = _viewRange;
            _targetRange = new Range(range);

            _changeStartTime = range.Time;
            _changeEndTime = range.Time + Math.Max(MINIMUM_SHIFT_TIME, range.TimeLength);
            _isRangeChanging = true;

            // UpdateHighwayGuidelines() is not needed here as it is handled in Update().
        }

        public float GetPosForTime(double time)
        {
            return (float)time * TrackSpeed;
        }

        public float GetPosForPitch(float pitch)
        {
            float rangePercent = Mathf.InverseLerp(_viewRange.Min, _viewRange.Max, pitch);
            var trackPosition = Mathf.Lerp(TRACK_BOTTOM, _currentTrackTop, rangePercent);
            return Mathf.Clamp(trackPosition, TRACK_BOTTOM, _currentTrackTop);
        }

        public float ClampTrackZ(float z) => Mathf.Clamp(z, TRACK_BOTTOM, _currentTrackTop);

        public float GetTrackMidpointZ() => 0.5f * (TRACK_BOTTOM + _currentTrackTop);

        /// <summary>
        /// Returns the exact rendered highway Z coordinate for a vocal note at <paramref name="songTime"/>.
        /// True musical pitch height is always preserved with zero vertical pitch distortion on unison notes.
        /// </summary>
        public float GetRenderedNoteZ(VocalNote target, double songTime, float fallbackPitch)
        {
            if (target == null || target.IsNonPitched)
            {
                return GetPosForPitch(fallbackPitch);
            }

            float pitch = target.PitchAtSongTime(songTime);
            if (pitch < 0f)
            {
                pitch = fallbackPitch;
            }

            return ClampTrackZ(GetPosForPitch(pitch));
        }

        /// <summary>
        /// Computes depth-only Y layering for overlapping harmony pitch tubes so HARM1 / HARM2 / HARM3
        /// never z-fight while strictly preserving true musical pitch height (<c>zOffset = 0</c>).
        /// </summary>
        public void GetVisualHarmonyNoteOffsets(VocalNote noteRef, VocalNote childNote, out float zOffset, out float yOffset)
        {
            zOffset = 0f;
            yOffset = 0f;
            if (noteRef == null || childNote == null || _vocalsTrack == null || _vocalsTrack.Parts.Count < 2)
            {
                return;
            }

            int myPart = Mathf.Clamp(noteRef.HarmonyPart, 0, 2);
            // Track camera sits at +Y looking down -Y, so tiny per-part Y stepping prevents depth z-fighting.
            yOffset = (2 - myPart) * 0.006f;
        }

        private static bool PartHasOverlappingPitch(
            VocalsPart part,
            double startTime,
            double endTime,
            float pitch,
            float pitchEps)
        {
            if (part?.NotePhrases == null)
            {
                return false;
            }

            for (int i = 0; i < part.NotePhrases.Count; i++)
            {
                var phrase = part.NotePhrases[i];
                if (phrase?.PhraseParentNote == null) continue;
                if (phrase.TimeEnd < startTime) continue;
                if (phrase.Time > endTime) break;

                var children = phrase.PhraseParentNote.ChildNotes;
                for (int c = 0; c < children.Count; c++)
                {
                    var cn = children[c];
                    if (cn.IsNonPitched || cn.IsPercussion) continue;
                    if (cn.TimeEnd < startTime) continue;
                    if (cn.Time > endTime) break;
                    if (Math.Abs(cn.Pitch - pitch) <= pitchEps)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void ApplyStaticHoldTextVisibility(bool staticMode)
        {
            if (_staticLyricHoldText == null || _staticLyricHoldText.Length == 0)
            {
                return;
            }

            if (!staticMode)
            {
                for (int i = 0; i < _staticLyricHoldText.Length; i++)
                {
                    _staticLyricHoldText[i].gameObject.SetActive(false);
                }
                return;
            }

            var activeLanes = new bool[_staticLyricHoldText.Length];
            int partLimit = _vocalsTrack != null ? Mathf.Min(_vocalsTrack.Parts.Count, 3) : LyricLaneCount;
            for (int partIdx = 0; partIdx < partLimit; partIdx++)
            {
                if (IsHarmonyPartLyricsHidden(partIdx))
                {
                    continue;
                }

                if (_staticPhraseTrackers != null && partIdx < _staticPhraseTrackers.Length && _staticPhraseTrackers[partIdx] == null)
                {
                    continue;
                }

                int laneIdx = VocalLyricContainer.GetLaneIndex(_totalHarms, partIdx);
                if (laneIdx >= 0 && laneIdx < activeLanes.Length)
                {
                    activeLanes[laneIdx] = true;
                    _staticLyricHoldText[laneIdx].SetHarmonyIndex(partIdx);
                }
            }

            for (int i = 0; i < _staticLyricHoldText.Length; i++)
            {
                _staticLyricHoldText[i].gameObject.SetActive(activeLanes[i]);
            }
        }

        private void RefreshLyricsForCurrentTime(double visualTime)
        {
            if (_vocalsTrack == null || !gameObject.activeSelf || _scrollingLyricTrackers == null)
            {
                return;
            }

            bool staticMode = SettingsManager.Settings != null && SettingsManager.Settings.StaticVocalsMode.Value;
            int partCount = _vocalsTrack.Parts.Count;
            for (int i = 0; i < partCount; i++)
            {
                _staticPhraseTrackers[i] = CreateStaticPhraseTracker(_vocalsTrack.Parts, i);
            }

            PrepareLyricSpawns();
            ApplyStaticHoldTextVisibility(staticMode);
            _lyricContainer.ResetVisuals();

            for (int i = 0; i < _scrollingLyricTrackers.Length; i++)
            {
                _scrollingLyricTrackers[i]?.SkipToLyric(visualTime);
                int leftmostStaticPhraseIndex = _staticPhraseTrackers[i]?.SkipTo(visualTime) ?? 0;
                _staticPhraseQueues[i]?.Clear();
                _highestEnqueuedPhrasePairIndices[i] = leftmostStaticPhraseIndex - 1;
                _rightEdges[i] = DEFAULT_STATIC_LYRICS_RIGHT_EDGE;
                _noMoreStaticPhrases[i] = false;
            }

            if (_staticHoldTextInitialized)
            {
                for (int i = 0; i < _staticLyricHoldText.Length; i++)
                {
                    _staticLyricHoldText[i].Reset();
                }
            }

            if (!staticMode)
            {
                for (int i = 0; i < _vocalsTrack.Parts.Count; i++)
                {
                    SpawnScrollingLyrics(_scrollingLyricTrackers[i], i);
                }
            }
            else
            {
                for (int i = 0; i < _staticPhraseTrackers.Length; i++)
                {
                    if (_staticPhraseTrackers[i] != null)
                    {
                        SpawnStaticLyrics(_staticPhraseTrackers[i], i);
                    }
                }
            }
        }

        /// <summary>
        /// Switches between Static Lyrics and Scrolling Lyrics live mid-song without touching
        /// pitch note pools, active vocal needles, or scoring state.
        /// </summary>
        public void SetStaticVocalsModeLive(bool staticMode, double visualTime)
        {
            if (SettingsManager.Settings != null)
            {
                SettingsManager.Settings.StaticVocalsMode.Value = staticMode;
                SettingsManager.SaveSettings();
            }

            RefreshLyricsForCurrentTime(visualTime);
        }

        public void ResetPracticeSection() => SkipTo(double.MinValue);

        public void SkipTo(double time)
        {
            // Skip if no vocals
            if (!gameObject.activeSelf) return;

            // Reset indices
            for (int i = 0; i < _scrollingNoteTrackers.Length; i++)
            {
                _phraseMarkerIndices[i] = GetFirstPhraseLineIndex(i, time);
                _scrollingNoteTrackers[i]?.SkipToNote(time);
                _scrollingLyricTrackers[i]?.SkipToLyric(time);
                int leftmostStaticPhraseIndex = _staticPhraseTrackers[i]?.SkipTo(time) ?? 0;
                _staticPhraseQueues[i]?.Clear();
                _highestEnqueuedPhrasePairIndices[i] = leftmostStaticPhraseIndex - 1;
                _rightEdges[i] = DEFAULT_STATIC_LYRICS_RIGHT_EDGE;
                _noMoreStaticPhrases[i] = false;
                _staticLyricHoldText[i].Reset();
            }


            // Return everything
            foreach (var pool in _notePools)
            {
                pool.ReturnAllObjects();
            }

            _lyricContainer.ResetVisuals();
            _talkiePool.ReturnAllObjects();

            // Reset pitch range
            // SetPracticeSection() already takes care of removing irrelevant ranges,
            // so we can just use the first range here
            _nextRangeIndex = 1;
            SetRange(_vocalsTrack.RangeShifts[0]);
        }

        private int GetFirstPhraseLineIndex(int harmonyIndex, double time)
        {
            if (harmonyIndex >= _vocalsTrack.Parts.Count)
            {
                return 0;
            }

            var phrases = _vocalsTrack.Parts[harmonyIndex].NotePhrases;
            int index = phrases.FindIndex(phrase => phrase.TimeEnd >= time);
            return index >= 0 ? index : phrases.Count;
        }

        public void SetPracticeSection(uint start, uint end)
        {
            // Skip if no vocals
            if (!gameObject.activeSelf)
            {
                return;
            }

            _vocalsTrack = _originalVocalsTrack.CloneInTickRange(start, end);
            if (_vocalsTrack.RangeShifts.Count == 0)
            {
                var originalRanges = _originalVocalsTrack.RangeShifts;
                _vocalsTrack.RangeShifts.Add(originalRanges.LastOrDefault(r => r.Tick <= start) ?? originalRanges[0]);
            }

            var parts = _vocalsTrack.Parts;
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                _scrollingNoteTrackers[i] = new ScrollingPhraseNoteTracker(part, false);
                _scrollingLyricTrackers[i] = new ScrollingPhraseNoteTracker(part, true);
                _staticPhraseTrackers[i] = CreateStaticPhraseTracker(parts, i);
                _staticPhraseQueues[i].Clear();
            }

            PrepareLyricSpawns();
            PrewarmVocalPools();

            ResetPracticeSection();
        }

        private TextMeshPro GetLyricWidthTester()
        {
            if (_lyricWidthTester == null)
            {
                _lyricWidthTester = gameObject.AddComponent<TextMeshPro>();
                _lyricWidthTester.enabled = false;
                _lyricWidthTester.text = string.Empty;
            }

            bool multiLane = _vocalsTrack != null &&
                (_vocalsTrack.Instrument is Instrument.Harmony or Instrument.PartyVocals) &&
                _vocalsTrack.Parts.Count(p => p.IsHarmony && p.NotePhrases.Count > 0) >= 2;
            VocalScrollingLyricSyllableElement.ConfigureScrollingTypography(_lyricWidthTester, multiLane);
            _lyricWidthTester.fontStyle = FontStyles.Bold;
            return _lyricWidthTester;
        }

        // Should only be used when the chart did not provide an explicit vocal scroll speed. Finds the largest distance
        // between a note tube and its associated lyric element (computed with respect to the default scroll speed). If
        // that distance is too big, returns an increased vocal scroll speed
        private float GetScrollSpeedScalingFactor(List<VocalsPart> parts)
        {
            var textWidthTester = GetLyricWidthTester();

            const float DEFAULT_TRACK_SPEED = 5;
            const int THRESHOLD = 300;

            var greatestOffset = 0d;

            foreach (var part in parts)
            {
                var lastEdgeTime = double.NegativeInfinity;

                foreach (var phrase in part.NotePhrases)
                {
                    foreach (var lyric in phrase.Lyrics)
                    {
                        if (lyric.PitchSlide)
                        {
                            continue;
                        }

                        if (lyric.Time < lastEdgeTime)
                        {
                            // This lyric is too early to be spawned right on cue, and will have to be offset.
                            // Check if the offset is the biggest we've seen so far
                            greatestOffset = Math.Max(greatestOffset, lastEdgeTime - lyric.Time);
                        }
                        var spawnTime = Math.Max(lyric.Time, lastEdgeTime);

                        textWidthTester.text = lyric.Text;
                        var width = textWidthTester.GetPreferredValues().x;

                        lastEdgeTime = spawnTime + (width + VocalLyricContainer.LYRIC_SPACING) / DEFAULT_TRACK_SPEED;
                    }
                }
            }

            if (greatestOffset < THRESHOLD)
            {
                return 1f;
            }

            // Every 200 units past the threshold increases the scaling factor (plus an initial increase for
            // passing the threshold in the first place)
            int severity = (((int)greatestOffset - THRESHOLD) / 200) + 1;

            return 1f + (severity * 0.2f);
        }

        private static HashSet<(int PartIndex, uint Tick)> BackfillSharedHarmonyLyricsForIsolation(VocalsTrack vocalsTrack)
        {
            var syntheticKeys = new HashSet<(int PartIndex, uint Tick)>();
            if (vocalsTrack == null || vocalsTrack.Parts.Count < 2)
            {
                return syntheticKeys;
            }

            var leadPhrases = vocalsTrack.Parts[0].NotePhrases;
            if (leadPhrases == null || leadPhrases.Count == 0)
            {
                return syntheticKeys;
            }

            for (int partIdx = 1; partIdx < vocalsTrack.Parts.Count; partIdx++)
            {
                var harmPart = vocalsTrack.Parts[partIdx];
                foreach (var harmPhrase in harmPart.NotePhrases)
                {
                    if (harmPhrase == null || harmPhrase.Lyrics.Count > 0 || harmPhrase.PhraseParentNote == null)
                    {
                        continue;
                    }

                    bool hasPitchedOrTalkie = harmPhrase.PhraseParentNote.ChildNotes.Any(n => !n.IsPercussion);
                    if (!hasPitchedOrTalkie)
                    {
                        continue;
                    }

                    double minT = harmPhrase.Time - 0.08;
                    double maxT = harmPhrase.TimeEnd + 0.08;
                    foreach (var leadPhrase in leadPhrases)
                    {
                        if (leadPhrase == null || leadPhrase.TimeEnd < minT || leadPhrase.Time > maxT)
                        {
                            continue;
                        }

                        foreach (var leadLyric in leadPhrase.Lyrics)
                        {
                            if (leadLyric.Time >= minT && leadLyric.Time <= maxT)
                            {
                                harmPhrase.Lyrics.Add(new LyricEvent(
                                    leadLyric.Flags | LyricSymbolFlags.HarmonyHidden,
                                    leadLyric.Text,
                                    leadLyric.Time,
                                    leadLyric.TimeLength,
                                    leadLyric.Tick,
                                    leadLyric.TickLength));
                                syntheticKeys.Add((partIdx, leadLyric.Tick));
                            }
                        }
                    }
                }
            }

            return syntheticKeys;
        }

        public bool IsTalkiePartActivelyHit(int harmonyPart)
        {
            EnsureJointHarmonyStateForCurrentFrame();
            int clamped = Mathf.Clamp(harmonyPart, 0, 2);
            return (_activeTalkieHitPartMask & (1u << clamped)) != 0u;
        }

        public void SetTalkieHitForPartThisFrame(int harmonyPart)
        {
            EnsureJointHarmonyStateForCurrentFrame();
            int clamped = Mathf.Clamp(harmonyPart, 0, 2);
            _activeTalkieHitPartMask |= 1u << clamped;
        }

        public bool TryGetJointMicDisplayPart(VocalsPlayer player, int micIndex, out int resolvedPart)
        {
            EnsureJointHarmonyStateForCurrentFrame();
            for (int i = 0; i < _jointMicOwners.Count; i++)
            {
                if (ReferenceEquals(_jointMicOwners[i].Player, player) && _jointMicOwners[i].MicIndex == micIndex)
                {
                    resolvedPart = _jointMicResolvedParts[i];
                    return true;
                }
            }

            resolvedPart = -1;
            return false;
        }

        public bool TryGetJointCombinedHarmonyMeters(out double m0, out double m1, out double m2)
        {
            EnsureJointHarmonyStateForCurrentFrame();
            m0 = _jointCombinedMeters[0];
            m1 = _jointCombinedMeters[1];
            m2 = _jointCombinedMeters[2];
            return _hasJointCombinedMeters;
        }

        public string RecordAndEvaluateJointHarmonyPhraseEnd(
            int endedPhraseNoteIndex,
            YARG.Core.Engine.Vocals.Engines.PartyVocalsCoordinatorEngine coordinator,
            IReadOnlyList<YARG.Core.Engine.Vocals.Engines.PartyPartResult> parts)
        {
            double threshold = Math.Max(0.01, coordinator != null ? coordinator.AwesomeThreshold : 0.575);
            if (_lastJointEndedPhraseIndex != endedPhraseNoteIndex)
            {
                _lastJointEndedPhraseIndex = endedPhraseNoteIndex;
                Array.Clear(_lastJointEndedPhraseRatios, 0, _lastJointEndedPhraseRatios.Length);
            }

            if (parts != null)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    int pIdx = parts[i].PartIndex;
                    if (pIdx >= 0 && pIdx < 3)
                    {
                        double ratio = parts[i].Meter / threshold;
                        if (ratio > _lastJointEndedPhraseRatios[pIdx])
                        {
                            _lastJointEndedPhraseRatios[pIdx] = ratio;
                        }
                    }
                }
            }

            // If conserved multi-singer combined meters were computed during this phrase (e.g. 2 singers on unison),
            // fold them in so unison duets properly register Double/Triple Perfect or Awesome!
            if (_hasJointCombinedMeters)
            {
                for (int pIdx = 0; pIdx < 3; pIdx++)
                {
                    double combRatio = _jointCombinedMeters[pIdx] / threshold;
                    if (combRatio > _lastJointEndedPhraseRatios[pIdx])
                    {
                        _lastJointEndedPhraseRatios[pIdx] = combRatio;
                    }
                }
            }

            return YARG.Gameplay.HUD.GameplayOvershellRules.EvaluateHarmonyPhraseCalloutKey(_lastJointEndedPhraseRatios);
        }

        private void EnsureJointHarmonyStateForCurrentFrame()
        {
            int frame = Time.frameCount;
            if (_jointHarmonyResolvedFrame == frame)
            {
                return;
            }

            _jointHarmonyResolvedFrame = frame;
            _activeTalkieHitPartMask = 0u;
            _jointMicOwners.Clear();
            _hasJointCombinedMeters = false;
            Array.Clear(_jointCombinedMeters, 0, _jointCombinedMeters.Length);

            bool anyMicAnyPart = SettingsManager.Settings == null || SettingsManager.Settings.AnyMicPlaysAnyHarmonyPart.Value;
            var activeCoordinators = new List<YARG.Core.Engine.Vocals.Engines.PartyVocalsCoordinatorEngine>(2);

            for (int p = 0; p < _vocalPlayers.Count; p++)
            {
                var vp = _vocalPlayers[p];
                if (vp == null || !vp.IsActive)
                {
                    continue;
                }

                if (vp.Engine is YARG.Core.Engine.Vocals.Engines.PartyVocalsCoordinatorEngine party)
                {
                    int assignedPart = Mathf.Clamp(vp.AssignedHarmonyPartIndex, 0, Mathf.Max(0, party.PartCount - 1));
                    party.AllowedPartsMask = anyMicAnyPart ? uint.MaxValue : (1u << assignedPart);
                    activeCoordinators.Add(party);

                    int micLimit = vp.NeedleCount;
                    for (int m = 0; m < micLimit && _jointMicOwners.Count < _jointMicHitMasks.Length; m++)
                    {
                        int slot = _jointMicOwners.Count;
                        _jointMicOwners.Add((vp, m));
                        _jointMicHitMasks[slot] = party.GetMicHittingParts(m);
                        _jointMicResolvedParts[slot] = -1;
                    }
                }
            }

            if (_jointMicOwners.Count > 0)
            {
                YARG.Core.Engine.Vocals.PartyVocalsDisplayPartResolver.Resolve(
                    new ReadOnlySpan<uint>(_jointMicHitMasks, 0, _jointMicOwners.Count),
                    new Span<int>(_jointMicResolvedParts, 0, _jointMicOwners.Count));
            }

            if (activeCoordinators.Count > 0)
            {
                _hasJointCombinedMeters = YARG.Core.Engine.Vocals.Engines.PartyVocalsCoordinatorEngine.TryCombineMetersAcrossCoordinators(
                    activeCoordinators,
                    _jointCombinedMeters);
            }
        }

        public void SetVocalScrollSpeedLive(int scrollSpeedMs)
        {
            if (_vocalsTrack == null || !gameObject.activeSelf)
            {
                return;
            }

            int normalizedMs = YARG.Gameplay.HUD.GameplayOvershellRules.NormalizeVocalScrollSpeedMs(scrollSpeedMs);
            if (_primaryVocalPlayer?.Profile != null)
            {
                _primaryVocalPlayer.Profile.VocalScrollSpeedMs = normalizedMs;
            }

            float userScale = YARG.Gameplay.HUD.GameplayOvershellRules.GetVocalScrollSpeedScale(normalizedMs);
            TrackSpeed = BaseChartScrollSpeedFactor * userScale * STANDARD_SCROLL_SPEED;
            _lyricContainer.TrackSpeed = TrackSpeed;

            if (_percussionTrackContainer != null)
            {
                for (int i = 0; i < _percussionTrackContainer.childCount; i++)
                {
                    var pt = _percussionTrackContainer.GetChild(i).GetComponent<VocalPercussionTrack>();
                    if (pt != null)
                    {
                        pt.TrackSpeed = TrackSpeed;
                    }
                }
            }

            PrewarmVocalPools();
            double visualTime = GameManager != null ? GameManager.VisualTime : 0.0;
            SkipTo(Math.Min(visualTime, visualTime - (15.0 / Math.Max(0.5f, TrackSpeed))));
            UpdateSpawning();
        }

        public void SetThreeLaneHarmonyLyricsLive(bool threeLane)
        {
            if (SettingsManager.Settings != null)
            {
                SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value = threeLane;
                SettingsManager.SaveSettings();
            }

            if (_vocalsTrack == null || !gameObject.activeSelf)
            {
                return;
            }

            if (_vocalsTrack.Instrument is Instrument.Harmony or Instrument.PartyVocals && _totalHarms >= 3)
            {
                LyricLaneCount = threeLane ? 3 : 2;
                _trackRenderer.material = _trackMaterials[LyricLaneCount - 1];
                _lyricContainer.ConfigureLanePositions(LyricLaneCount);
                SyncStaticHoldTextLanePositions();
                RefreshTrackLaneColors();
                _currentTrackTop = LyricLaneCount == 3 ? TRACK_TOP_THREE_LANE : TRACK_TOP_TWO_LANE;

                _oneLaneStarpowerOverlay.gameObject.SetActive(false);
                _twoLaneStarpowerOverlay.gameObject.SetActive(LyricLaneCount == 2);
                _threeLaneStarpowerOverlay.gameObject.SetActive(LyricLaneCount == 3);
                _starpowerMaterial = LyricLaneCount == 3 ? _threeLaneStarpowerOverlay.material : _twoLaneStarpowerOverlay.material;

                _oneLaneGuidelineRenderer.gameObject.SetActive(false);
                _twoLaneGuidelineRenderer.gameObject.SetActive(LyricLaneCount == 2);
                _threeLaneGuidelineRenderer.gameObject.SetActive(LyricLaneCount == 3);
                _guidelineMaterial = LyricLaneCount == 3 ? _threeLaneGuidelineRenderer.material : _twoLaneGuidelineRenderer.material;
                UpdateHighwayGuidelines();

                foreach (var pool in _notePools)
                {
                    foreach (var pooled in pool.AllSpawned)
                    {
                        if (pooled is VocalNoteElement note)
                        {
                            note.UpdateLinePoints();
                        }
                    }
                }
            }

            RefreshLyricsForCurrentTime(GameManager != null ? GameManager.VisualTime : 0.0);
        }

        private static float? TryReadUnpackedIniSongScrollSpeedScaling(YARG.Core.Song.SongEntry song)
        {
            try
            {
                if (song == null || string.IsNullOrWhiteSpace(song.ActualLocation) || !System.IO.Directory.Exists(song.ActualLocation))
                {
                    return null;
                }

                string iniPath = System.IO.Path.Combine(song.ActualLocation, "song.ini");
                if (!System.IO.File.Exists(iniPath))
                {
                    return null;
                }

                foreach (string rawLine in System.IO.File.ReadLines(iniPath))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[')
                    {
                        continue;
                    }

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    string key = line[..eq].Trim();
                    if (string.Equals(key, "song_scroll_speed", StringComparison.OrdinalIgnoreCase))
                    {
                        string val = line[(eq + 1)..].Trim();
                        if (int.TryParse(val, out int ms) && ms > 0 && ms != 2300)
                        {
                            return 2300f / ms;
                        }
                    }
                }
            }
            catch
            {
                // Ignore IO errors on packed/virtual entries
            }

            return null;
        }

        private StaticPhraseTracker CreateStaticPhraseTracker(List<VocalsPart> parts, int index)
        {
            if (index < 0 || index >= parts.Count)
            {
                return null;
            }

            if (IsolatedHarmonyPart >= 0)
            {
                return index == IsolatedHarmonyPart
                    ? new StaticPhraseTracker(parts[index].StaticLyricPhrases)
                    : null;
            }

            if (SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value || index == 0)
            {
                // In 3-lane mode, each lane gets its own tracker with no merging.
                // In 2-lane mode, HARM1 still gets its own tracker with no merging.
                return new StaticPhraseTracker(parts[index].StaticLyricPhrases);
            }

            return index switch
            {
                // In 2-lane mode, HARM2 gets HARM3 as a merged part.
                1 => new StaticPhraseTracker(parts[1].MergedStaticLyricPhrases),
                // HARM3 is handled by HARM2 in 2-lane mode.
                _ => null
            };
        }
    }
}
