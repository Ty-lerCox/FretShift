#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Gameplay.Player;
using YARG.Gameplay.Visuals;
using YARG.Settings;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    /// <summary>
    /// Dedicated Stage Noir / Rock Band track HUD for Pro Guitar and Real Guitar players.
    /// Replaces the hidden 3D highway ComboMeter and StarpowerBar meshes (which collide with
    /// fret numbers under Pro Guitar neck cameras) with a crisp 2D SDF HUD module anchored
    /// cleanly to this player's TrackView outside the projected neck/fretboard bounds.
    /// Zero per-frame GC allocations in Update / SyncFromPlayer.
    /// </summary>
    public sealed class ProGuitarTrackHud : MonoBehaviour
    {
        private const float BASE_WIDTH = 248f;
        private const float BASE_HEIGHT = 70f;
        private const float BASE_PRACTICE_HEIGHT = 58f;
        private const float SAFETY_MARGIN_PX = 12f;
        private const float SCREEN_EDGE_MARGIN_PX = 16f;

        private static readonly string[] MultiplierLabels =
        {
            "1x", "1x", "2x", "3x", "4x", "5x", "6x", "7x", "8x",
            "9x", "10x", "11x", "12x", "13x", "14x", "15x", "16x",
        };

        private static readonly Color NoirCapsuleBg = MaterialTokens.Hex("#0F121A", 0.92f);
        private static readonly Color NoirSubtleBorder = MaterialTokens.Hex("#FFFFFF", 0.16f);
        private static readonly Color WarmStudioGold = MaterialTokens.Primary;       // #F5BC4E
        private static readonly Color ElectricCyan = MaterialTokens.Singer1Teal;     // #3FD8F5
        private static readonly Color WarmAlabasterInk = MaterialTokens.OnSurface;   // #F6F3EC
        private static readonly Color MutedInk = MaterialTokens.OnSurfaceMuted;      // #8E887E
        private static readonly Color RingUnfilled = MaterialTokens.Hex("#FFFFFF", 0.13f);
        private static readonly Color PipUnlit = MaterialTokens.Hex("#FFFFFF", 0.15f);
        private static readonly Color OdWellBg = MaterialTokens.Hex("#090B10", 0.94f);

        private static Sprite? s_radialRingSprite;
        private static Sprite? s_fcHaloSprite;

        private TrackView? _trackView;
        private ProGuitarPlayer? _player;
        private GameManager? _gameManager;
        private Canvas? _overlayCanvas;
        private RectTransform? _panelRt;
        private CanvasGroup? _canvasGroup;
        private SdfRoundedImage? _panelBg;

        // Left: Multiplier Orb + Gold FC Ring + 10-Note Radial Streak Ring
        private Image? _fcRingImg;
        private Image? _streakRingFillImg;
        private TextMeshProUGUI? _multiplierTxt;

        // Right Row 1: Streak Integer + 10 Streak Pips
        private TextMeshProUGUI? _streakCountTxt;
        private readonly Image[] _streakPips = new Image[10];

        // Right Row 2: Overdrive / Star Power Bar (hidden cleanly in Practice Mode)
        private RectTransform? _odRowRt;
        private SdfRoundedImage? _odTrackBg;
        private SdfRoundedImage? _odFillImg;
        private RectTransform? _odFillRt;
        private Image? _odPulseOverlay;
        private TextMeshProUGUI? _odStatusTxt;

        // Cached state for zero-GC updates
        private int _lastDisplayMultiplier = -1;
        private int _lastCombo = -1;
        private int _lastPipsLit = -1;
        private bool _lastIsFc = true;
        private bool _lastIsSpActive;
        private bool _lastIsSpReady;
        private bool _lastCodaStarted;
        private bool _lastIsPractice;
        private bool _lastGroove;
        private float _displayedSpFill;
        private float _displayedStreakRing;
        private bool _lastIsPlayerActive = true;
        private bool _hasPlacedOnce;
        private float _nextPlacementRefreshTime;

        private readonly Rect[] _avoidScratch = new Rect[14];
        private readonly Vector3[] _cornerScratch = new Vector3[4];

        // Live telemetry / QA inspection properties
        public RectTransform? PanelRect => _panelRt;
        public bool IsVisible => _canvasGroup != null && _canvasGroup.alpha > 0.05f && gameObject.activeInHierarchy;
        public int DisplayedMultiplier { get; private set; } = 1;
        public int DisplayedCombo { get; private set; }
        public int DisplayedPipsLit { get; private set; }
        public bool IsFcRingVisible => _fcRingImg != null && _fcRingImg.enabled;
        public float DisplayedStarPowerFill => _displayedSpFill;
        public bool IsStarPowerReady { get; private set; }
        public bool IsStarPowerActive { get; private set; }
        public bool IsCodaEmpty { get; private set; }
        public bool IsPracticeMode { get; private set; }
        public string ActivePlacementZone { get; private set; } = "Uninitialized";
        public Vector2 NormalizedAnchorMin => _panelRt != null ? _panelRt.anchorMin : Vector2.zero;
        public string VisibilityDebug =>
            $"alpha={(_canvasGroup != null ? _canvasGroup.alpha : -1f):0.00}, active={_lastIsPlayerActive}, " +
            $"paused={(_gameManager != null && _gameManager.Paused)}, menu={(_trackView != null && _trackView.IsPlayerMenuOpen)}, " +
            $"tuner={(RealGuitarTuner.Active != null)}, anchor=({NormalizedAnchorMin.x:0.000},{NormalizedAnchorMin.y:0.000}), " +
            $"screen={Screen.width}x{Screen.height}";

        public static ProGuitarTrackHud AttachToTrackView(TrackView trackView, ProGuitarPlayer player, GameManager? gameManager)
        {
            var go = new GameObject("ProGuitarTrackHud", typeof(RectTransform));
            go.layer = 5;
            // Parent to ProGuitarPlayer (outside TrackView's Canvas) so this HUD owns an isolated
            // root 1920x1080 ScreenSpaceOverlay Canvas with normalized viewport positioning.
            go.transform.SetParent(player.transform, false);
            var hud = go.AddComponent<ProGuitarTrackHud>();
            hud.Initialize(trackView, player, gameManager);
            return hud;
        }

        private void Initialize(TrackView trackView, ProGuitarPlayer player, GameManager? gameManager)
        {
            _trackView = trackView;
            _player = player;
            _gameManager = gameManager;

            MaterialLayout.ConfigureOverlayCanvas(gameObject, sortingOrder: 12, useV3Native1080p: true);
            if (TryGetComponent<GraphicRaycaster>(out var raycaster))
            {
                raycaster.enabled = false;
            }

            _overlayCanvas = GetComponent<Canvas>();
            FretShiftSdfMaterialCache.EnsureCanvasChannels(_overlayCanvas);

            var rootRt = (RectTransform) transform;
            BuildVisualTree(rootRt);

            bool practice = _gameManager != null && _gameManager.IsPractice;
            SyncFromPlayer(
                scoreMultiplier: 1,
                displayMultiplier: 1,
                maxMultiplier: player.IsBassPart ? 6 : 4,
                combo: 0,
                isFc: true,
                starPowerAmount: 0.0,
                starPowerActive: false,
                codaStarted: false,
                strongBeatPercentage: 0.0,
                isPractice: practice,
                isPlayerActive: true);

            UpdatePlacement(forceImmediate: true);
        }

        private void BuildVisualTree(RectTransform rootRt)
        {
            _panelBg = MaterialLayout.CreateSdfSurface(
                rootRt,
                "ProGuitarHudCapsule",
                NoirCapsuleBg,
                radius: 18f,
                borderColor: NoirSubtleBorder,
                borderThickness: 1.5f,
                shadowSoftness: 18f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.52f,
                raycastTarget: false);

            _panelRt = _panelBg.rectTransform;
            _panelRt.anchorMin = Vector2.zero;
            _panelRt.anchorMax = Vector2.zero;
            _panelRt.pivot = Vector2.zero;
            _panelRt.sizeDelta = new Vector2(BASE_WIDTH, BASE_HEIGHT);
            _panelRt.anchoredPosition = new Vector2(-2000f, -2000f);

            _canvasGroup = _panelRt.gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 1f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            // Left: Circular Multiplier / Streak / FC Orb (54x54)
            var orbRoot = MaterialLayout.CreateChild(_panelRt, "MultiplierOrb");
            orbRoot.anchorMin = new Vector2(0f, 0.5f);
            orbRoot.anchorMax = new Vector2(0f, 0.5f);
            orbRoot.pivot = new Vector2(0f, 0.5f);
            orbRoot.anchoredPosition = new Vector2(10f, 0f);
            orbRoot.sizeDelta = new Vector2(54f, 54f);

            // Outer Gold Full-Combo Ring (54x54)
            var fcRingRt = MaterialLayout.CreateChild(orbRoot, "FcGoldRing");
            MaterialLayout.Stretch(fcRingRt);
            _fcRingImg = fcRingRt.gameObject.AddComponent<Image>();
            _fcRingImg.sprite = GetOrCreateFcHaloSprite();
            _fcRingImg.color = WarmStudioGold;
            _fcRingImg.raycastTarget = false;
            _fcRingImg.enabled = true;

            // Track ring background (46x46)
            var ringSprite = GetOrCreateRadialRingSprite();
            var ringTrackRt = MaterialLayout.CreateChild(orbRoot, "StreakRingTrack");
            ringTrackRt.anchorMin = new Vector2(0.5f, 0.5f);
            ringTrackRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringTrackRt.pivot = new Vector2(0.5f, 0.5f);
            ringTrackRt.anchoredPosition = Vector2.zero;
            ringTrackRt.sizeDelta = new Vector2(46f, 46f);
            var ringTrackImg = ringTrackRt.gameObject.AddComponent<Image>();
            ringTrackImg.sprite = ringSprite;
            ringTrackImg.color = RingUnfilled;
            ringTrackImg.raycastTarget = false;

            // 10-Note radial streak fill ring (46x46)
            var ringFillRt = MaterialLayout.CreateChild(orbRoot, "StreakRingFill");
            ringFillRt.anchorMin = new Vector2(0.5f, 0.5f);
            ringFillRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringFillRt.pivot = new Vector2(0.5f, 0.5f);
            ringFillRt.anchoredPosition = Vector2.zero;
            ringFillRt.sizeDelta = new Vector2(46f, 46f);
            _streakRingFillImg = ringFillRt.gameObject.AddComponent<Image>();
            _streakRingFillImg.sprite = ringSprite;
            _streakRingFillImg.type = Image.Type.Filled;
            _streakRingFillImg.fillMethod = Image.FillMethod.Radial360;
            _streakRingFillImg.fillOrigin = (int) Image.Origin360.Top;
            _streakRingFillImg.fillClockwise = true;
            _streakRingFillImg.fillAmount = 0f;
            _streakRingFillImg.color = WarmStudioGold;
            _streakRingFillImg.raycastTarget = false;

            // Inner dark disc + bold multiplier label
            var disc = MaterialLayout.CreateSdfSurface(
                orbRoot,
                "MultiplierDisc",
                OdWellBg,
                radius: 17f,
                raycastTarget: false);
            var discRt = disc.rectTransform;
            discRt.anchorMin = new Vector2(0.5f, 0.5f);
            discRt.anchorMax = new Vector2(0.5f, 0.5f);
            discRt.pivot = new Vector2(0.5f, 0.5f);
            discRt.anchoredPosition = Vector2.zero;
            discRt.sizeDelta = new Vector2(34f, 34f);

            _multiplierTxt = MaterialLayout.CreateDisplayText(
                discRt,
                "1x",
                17.5f,
                WarmAlabasterInk,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.Stretch(_multiplierTxt.rectTransform);

            // Right Column (x = 72..238, width = 166)
            var rightCol = MaterialLayout.CreateChild(_panelRt, "RightMetrics");
            rightCol.anchorMin = new Vector2(0f, 0f);
            rightCol.anchorMax = new Vector2(1f, 1f);
            rightCol.offsetMin = new Vector2(72f, 8f);
            rightCol.offsetMax = new Vector2(-10f, -8f);

            // Row 1 (Top): STREAK + Live Integer + 10 Streak Pips
            var streakRow = MaterialLayout.CreateChild(rightCol, "StreakRow");
            streakRow.anchorMin = new Vector2(0f, 1f);
            streakRow.anchorMax = new Vector2(1f, 1f);
            streakRow.pivot = new Vector2(0.5f, 1f);
            streakRow.anchoredPosition = Vector2.zero;
            streakRow.sizeDelta = new Vector2(0f, 24f);

            var streakCaption = MaterialLayout.CreateDisplayText(
                streakRow,
                "STREAK",
                9.5f,
                MutedInk,
                FontWeight.Bold,
                TextAlignmentOptions.MidlineLeft,
                allowOverflow: true);
            streakCaption.rectTransform.anchorMin = new Vector2(0f, 0f);
            streakCaption.rectTransform.anchorMax = new Vector2(0f, 1f);
            streakCaption.rectTransform.pivot = new Vector2(0f, 0.5f);
            streakCaption.rectTransform.anchoredPosition = new Vector2(0f, 0f);
            streakCaption.rectTransform.sizeDelta = new Vector2(44f, 0f);

            _streakCountTxt = MaterialLayout.CreateDisplayText(
                streakRow,
                "0",
                14.5f,
                WarmAlabasterInk,
                FontWeight.Heavy,
                TextAlignmentOptions.MidlineLeft,
                allowOverflow: true);
            _streakCountTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            _streakCountTxt.rectTransform.anchorMax = new Vector2(0f, 1f);
            _streakCountTxt.rectTransform.pivot = new Vector2(0f, 0.5f);
            _streakCountTxt.rectTransform.anchoredPosition = new Vector2(45f, 0f);
            _streakCountTxt.rectTransform.sizeDelta = new Vector2(44f, 0f);

            // 10 compact streak pips aligned right (78px total width: 10 x 6px + 9 x 2px)
            var pipsHost = MaterialLayout.CreateChild(streakRow, "StreakPips");
            pipsHost.anchorMin = new Vector2(1f, 0.5f);
            pipsHost.anchorMax = new Vector2(1f, 0.5f);
            pipsHost.pivot = new Vector2(1f, 0.5f);
            pipsHost.anchoredPosition = Vector2.zero;
            pipsHost.sizeDelta = new Vector2(78f, 8f);

            for (int i = 0; i < 10; i++)
            {
                var pipRt = MaterialLayout.CreateChild(pipsHost, $"Pip_{i}");
                pipRt.anchorMin = new Vector2(0f, 0.5f);
                pipRt.anchorMax = new Vector2(0f, 0.5f);
                pipRt.pivot = new Vector2(0f, 0.5f);
                pipRt.anchoredPosition = new Vector2(i * 8f, 0f);
                pipRt.sizeDelta = new Vector2(6f, 7f);
                var img = pipRt.gameObject.AddComponent<Image>();
                img.color = PipUnlit;
                img.raycastTarget = false;
                _streakPips[i] = img;
            }

            // Row 2 (Bottom): Overdrive / Star Power Bar (height = 20px)
            _odRowRt = MaterialLayout.CreateChild(rightCol, "OverdriveRow");
            _odRowRt.anchorMin = new Vector2(0f, 0f);
            _odRowRt.anchorMax = new Vector2(1f, 0f);
            _odRowRt.pivot = new Vector2(0.5f, 0f);
            _odRowRt.anchoredPosition = Vector2.zero;
            _odRowRt.sizeDelta = new Vector2(0f, 22f);

            _odTrackBg = MaterialLayout.CreateSdfSurface(
                _odRowRt,
                "OdBarTrack",
                OdWellBg,
                radius: 8f,
                borderColor: NoirSubtleBorder,
                borderThickness: 1f,
                raycastTarget: false);
            var odTrackRt = _odTrackBg.rectTransform;
            odTrackRt.anchorMin = new Vector2(0f, 0.5f);
            odTrackRt.anchorMax = new Vector2(1f, 0.5f);
            odTrackRt.pivot = new Vector2(0.5f, 0.5f);
            odTrackRt.offsetMin = new Vector2(0f, -8f);
            odTrackRt.offsetMax = new Vector2(-42f, 8f);

            var odWell = MaterialLayout.CreateChild(odTrackRt, "OdFillWell");
            odWell.anchorMin = Vector2.zero;
            odWell.anchorMax = Vector2.one;
            odWell.offsetMin = new Vector2(2f, 2f);
            odWell.offsetMax = new Vector2(-2f, -2f);

            _odFillImg = MaterialLayout.CreateSdfSurface(
                odWell,
                "OdFill",
                WarmStudioGold,
                radius: 6f,
                raycastTarget: false);
            _odFillImg.IsPill = true;
            _odFillRt = _odFillImg.rectTransform;
            _odFillRt.anchorMin = new Vector2(0f, 0f);
            _odFillRt.anchorMax = new Vector2(0f, 1f);
            _odFillRt.pivot = new Vector2(0f, 0.5f);
            _odFillRt.anchoredPosition = Vector2.zero;
            _odFillRt.sizeDelta = Vector2.zero;

            var odGloss = MaterialLayout.CreateChild(_odFillRt, "OdGloss");
            odGloss.anchorMin = new Vector2(0f, 0.52f);
            odGloss.anchorMax = new Vector2(1f, 1f);
            odGloss.offsetMin = new Vector2(2f, 0f);
            odGloss.offsetMax = new Vector2(-2f, -1f);
            var glossImg = odGloss.gameObject.AddComponent<Image>();
            glossImg.color = new Color(1f, 1f, 1f, 0.28f);
            glossImg.raycastTarget = false;

            var odPulseRt = MaterialLayout.CreateChild(odWell, "OdPulseOverlay");
            MaterialLayout.Stretch(odPulseRt);
            _odPulseOverlay = odPulseRt.gameObject.AddComponent<Image>();
            _odPulseOverlay.color = new Color(1f, 1f, 1f, 0f);
            _odPulseOverlay.raycastTarget = false;

            // Crisp 50% Ready threshold tick mark
            var readyTick = MaterialLayout.CreateChild(odTrackRt, "Ready50Tick");
            readyTick.anchorMin = new Vector2(0.5f, 0f);
            readyTick.anchorMax = new Vector2(0.5f, 1f);
            readyTick.pivot = new Vector2(0.5f, 0.5f);
            readyTick.anchoredPosition = Vector2.zero;
            readyTick.sizeDelta = new Vector2(2f, -2f);
            var tickImg = readyTick.gameObject.AddComponent<Image>();
            tickImg.color = new Color(1f, 1f, 1f, 0.55f);
            tickImg.raycastTarget = false;

            _odStatusTxt = MaterialLayout.CreateDisplayText(
                _odRowRt,
                "OD",
                9.5f,
                MutedInk,
                FontWeight.Heavy,
                TextAlignmentOptions.MidlineRight,
                allowOverflow: true);
            _odStatusTxt.rectTransform.anchorMin = new Vector2(1f, 0f);
            _odStatusTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            _odStatusTxt.rectTransform.pivot = new Vector2(1f, 0.5f);
            _odStatusTxt.rectTransform.anchoredPosition = Vector2.zero;
            _odStatusTxt.rectTransform.sizeDelta = new Vector2(40f, 0f);
        }

        private void LateUpdate()
        {
            // Runs even when GameManager.Paused == true (Pause Menu, TrackPlayerMenu overshell, or RealGuitarTuner)
            if (_canvasGroup != null)
            {
                bool hideForOverlay = !_lastIsPlayerActive ||
                    (_trackView != null && _trackView.IsPlayerMenuOpen) ||
                    RealGuitarTuner.Active != null ||
                    (_gameManager != null && _gameManager.Paused);
                _canvasGroup.alpha = hideForOverlay ? 0f : 1f;
            }
        }

        public void SyncFromPlayer(
            int scoreMultiplier,
            int displayMultiplier,
            int maxMultiplier,
            int combo,
            bool isFc,
            double starPowerAmount,
            bool starPowerActive,
            bool codaStarted,
            double strongBeatPercentage,
            bool isPractice,
            bool isPlayerActive)
        {
            if (_panelRt == null || _canvasGroup == null)
            {
                return;
            }

            _lastIsPlayerActive = isPlayerActive;
            IsPracticeMode = isPractice;
            bool hideForOverlay = !isPlayerActive ||
                (_trackView != null && _trackView.IsPlayerMenuOpen) ||
                RealGuitarTuner.Active != null ||
                (_gameManager != null && _gameManager.Paused);
            _canvasGroup.alpha = hideForOverlay ? 0f : 1f;

            // Practice mode: hide Overdrive bar row cleanly and tighten capsule height
            if (isPractice != _lastIsPractice && _odRowRt != null)
            {
                _lastIsPractice = isPractice;
                _odRowRt.gameObject.SetActive(!isPractice);
                _panelRt.sizeDelta = new Vector2(BASE_WIDTH, isPractice ? BASE_PRACTICE_HEIGHT : BASE_HEIGHT);
                _hasPlacedOnce = false;
            }

            // Coda edge case: empty OD bar and blank multiplier text (matches ComboMeter + StarpowerBar)
            IsCodaEmpty = codaStarted;
            float effectiveSp = codaStarted ? 0f : Mathf.Clamp01((float) starPowerAmount);
            bool effectiveSpActive = !codaStarted && starPowerActive;
            bool spReady = !codaStarted && !effectiveSpActive && effectiveSp >= 0.5f;
            bool groove = scoreMultiplier >= maxMultiplier && maxMultiplier > 1;

            IsStarPowerActive = effectiveSpActive;
            IsStarPowerReady = spReady;
            DisplayedMultiplier = codaStarted ? 0 : Mathf.Max(1, displayMultiplier);
            DisplayedCombo = Math.Max(0, combo);

            // 1. FC Gold Ring
            if (isFc != _lastIsFc && _fcRingImg != null)
            {
                _lastIsFc = isFc;
                _fcRingImg.enabled = isFc;
            }

            // 2. Multiplier Label (zero-GC static lookup)
            if (_multiplierTxt != null &&
                (DisplayedMultiplier != _lastDisplayMultiplier || codaStarted != _lastCodaStarted || effectiveSpActive != _lastIsSpActive))
            {
                _lastDisplayMultiplier = DisplayedMultiplier;
                _lastCodaStarted = codaStarted;
                if (codaStarted)
                {
                    _multiplierTxt.text = string.Empty;
                }
                else
                {
                    int clamped = Mathf.Clamp(DisplayedMultiplier, 1, MultiplierLabels.Length - 1);
                    _multiplierTxt.text = MultiplierLabels[clamped];
                    _multiplierTxt.color = effectiveSpActive ? ElectricCyan : (groove ? WarmStudioGold : WarmAlabasterInk);
                }
            }

            // 3. 10-Note Streak Progress + Streak Pips
            int pipsLit = 0;
            if (!codaStarted)
            {
                if (scoreMultiplier >= maxMultiplier && combo > 0)
                {
                    pipsLit = 10;
                }
                else
                {
                    int rem = combo % 10;
                    pipsLit = (combo > 0 && rem == 0) ? 10 : rem;
                }
            }

            DisplayedPipsLit = pipsLit;
            float targetRing = pipsLit * 0.1f;
            _displayedStreakRing = Mathf.Abs(targetRing - _displayedStreakRing) > 0.45f
                ? targetRing
                : Mathf.MoveTowards(_displayedStreakRing, targetRing, Time.deltaTime * 6f);
            if (_streakRingFillImg != null)
            {
                _streakRingFillImg.fillAmount = _displayedStreakRing;
                _streakRingFillImg.color = effectiveSpActive ? ElectricCyan : WarmStudioGold;
            }

            if (_streakCountTxt != null && combo != _lastCombo)
            {
                _lastCombo = combo;
                _streakCountTxt.SetText("{0}", Math.Max(0, combo));
            }

            if (pipsLit != _lastPipsLit || effectiveSpActive != _lastIsSpActive || groove != _lastGroove)
            {
                _lastPipsLit = pipsLit;
                _lastGroove = groove;
                Color litCol = effectiveSpActive ? ElectricCyan : WarmStudioGold;
                for (int i = 0; i < _streakPips.Length; i++)
                {
                    if (_streakPips[i] != null)
                    {
                        _streakPips[i].color = i < pipsLit ? litCol : PipUnlit;
                    }
                }
            }

            // 4. Overdrive / Star Power Bar + StrongBeat Ready Pulse
            if (!isPractice && _odFillRt != null && _odFillImg != null)
            {
                _displayedSpFill = effectiveSp;
                _odFillRt.anchorMax = new Vector2(_displayedSpFill, 1f);
                _odFillImg.color = effectiveSpActive ? ElectricCyan : WarmStudioGold;

                if (_odStatusTxt != null && (effectiveSpActive != _lastIsSpActive || spReady != _lastIsSpReady))
                {
                    if (effectiveSpActive)
                    {
                        _odStatusTxt.text = "ACTIVE";
                        _odStatusTxt.color = ElectricCyan;
                    }
                    else if (spReady)
                    {
                        _odStatusTxt.text = "READY";
                        _odStatusTxt.color = WarmStudioGold;
                    }
                    else
                    {
                        _odStatusTxt.text = "OD";
                        _odStatusTxt.color = MutedInk;
                    }
                }

                float pulse = 0f;
                if (spReady || effectiveSpActive)
                {
                    float beatNorm = Mathf.Clamp01(1f - (float) strongBeatPercentage);
                    pulse = beatNorm * beatNorm;
                }

                if (_odPulseOverlay != null)
                {
                    Color pulseTint = effectiveSpActive ? ElectricCyan : Color.white;
                    pulseTint.a = pulse * (effectiveSpActive ? 0.34f : 0.42f);
                    _odPulseOverlay.color = pulseTint;
                }

                if (_panelBg != null)
                {
                    if (effectiveSpActive)
                    {
                        _panelBg.BorderColor = Color.Lerp(MaterialTokens.WithAlpha(ElectricCyan, 0.55f), ElectricCyan, pulse);
                    }
                    else if (spReady)
                    {
                        _panelBg.BorderColor = Color.Lerp(MaterialTokens.WithAlpha(WarmStudioGold, 0.35f), WarmStudioGold, pulse);
                    }
                    else
                    {
                        _panelBg.BorderColor = NoirSubtleBorder;
                    }
                }
            }

            _lastIsSpActive = effectiveSpActive;
            _lastIsSpReady = spReady;

            if (!_hasPlacedOnce || Time.unscaledTime >= _nextPlacementRefreshTime)
            {
                _nextPlacementRefreshTime = Time.unscaledTime + 0.12f;
                UpdatePlacement(forceImmediate: false);
            }
        }

        public void UpdatePlacement(bool forceImmediate = false)
        {
            if (_panelRt == null || _trackView == null || _player == null)
            {
                return;
            }

            var rendering = _trackView.HighwayRenderer;
            if (rendering == null || _player.TrackCamera == null)
            {
                return;
            }

            float canvasScale = _overlayCanvas != null && _overlayCanvas.scaleFactor > 0.01f
                ? _overlayCanvas.scaleFactor
                : 1f;

            float hudScale = Mathf.Clamp(_trackView.CurrentHudScale, 0.62f, 1.0f);
            _panelRt.localScale = new Vector3(hudScale, hudScale, 1f);

            float hudW = _panelRt.sizeDelta.x * hudScale * canvasScale;
            float hudH = _panelRt.sizeDelta.y * hudScale * canvasScale;

            int highwayCount = Math.Max(1, rendering.HighwayCount());
            int colIdx = ResolvePlayerColumnIndex(rendering);
            float colWidth = Screen.width / (float) highwayCount;
            float colMinX = Math.Max(SCREEN_EDGE_MARGIN_PX, (colIdx * colWidth) + 8f);
            float colMaxX = Math.Min(Screen.width - SCREEN_EDGE_MARGIN_PX, ((colIdx + 1) * colWidth) - 8f);

            Rect neckRect = Rect.zero;
            bool hasNeck = _player.Neck != null &&
                _player.Neck.TryGetProjectedNeckScreenRect(rendering, _player.TrackCamera, out neckRect);
            if (!hasNeck)
            {
                var trackBounds = rendering.GetTrackBoundsScreenSpace(_trackView.CurrentHighwayIndex);
                if (trackBounds.HasValue)
                {
                    neckRect = trackBounds.Value;
                    hasNeck = true;
                }
                else
                {
                    return;
                }
            }

            int avoidCount = CollectAvoidRects(neckRect, canvasScale);

            // Clamped safe bounds inside screen and player's column
            float minX = Mathf.Max(colMinX, SCREEN_EDGE_MARGIN_PX);
            float maxX = Mathf.Min(colMaxX - hudW, Screen.width - SCREEN_EDGE_MARGIN_PX - hudW);
            if (maxX < minX)
            {
                minX = SCREEN_EDGE_MARGIN_PX;
                maxX = Mathf.Max(minX, Screen.width - SCREEN_EDGE_MARGIN_PX - hudW);
            }

            float minY = Mathf.Max(SCREEN_EDGE_MARGIN_PX, 36f * canvasScale);
            float maxY = Screen.height - SCREEN_EDGE_MARGIN_PX - hudH;

            bool lefty = _player.Player != null && _player.Player.Profile.LeftyFlip;
            float pad = SAFETY_MARGIN_PX * canvasScale;

            // Ordered ergonomic candidate anchor slots (all strictly inside this player's column):
            // 1. Directly below fret numbers (classic Rock Band position when room exists)
            // 2. Eye-level outer flank beside mid/upper neck (Left for Righty, Right for Lefty)
            // 3. Upper outer flank above neck beside SoloBox
            // 4. Lower outer flank / opposite flank / center above neck
            // 5. Fallback clean grid scan inside player's column
            float leftFlankX = neckRect.xMin - pad - hudW;
            float rightFlankX = neckRect.xMax + pad;
            float primaryFlankX = lefty ? rightFlankX : leftFlankX;
            float secondaryFlankX = lefty ? leftFlankX : rightFlankX;
            float belowY = neckRect.yMin - pad - hudH;
            float aboveY = neckRect.yMax + pad;
            float lowerMidY = Mathf.Clamp(neckRect.yMin + (36f * canvasScale), minY, maxY);
            float midY = Mathf.Clamp(neckRect.center.y - (hudH * 0.5f), minY, maxY);
            float upperMidY = Mathf.Clamp(neckRect.yMax - hudH, minY, maxY);
            float centerNeckX = Mathf.Clamp(neckRect.center.x - (hudW * 0.5f), minX, maxX);

            // Check SoloBox X so above-neck candidates step cleanly to its outer side
            float soloHalfW = 138f * canvasScale * hudScale;
            float soloCenterX = _trackView.TopElementContainerRect != null
                ? _trackView.TopElementContainerRect.position.x
                : neckRect.center.x;
            float aboveLeftOfSoloX = soloCenterX - soloHalfW - pad - hudW;
            float aboveRightOfSoloX = soloCenterX + soloHalfW + pad;
            float aboveOuterX = lefty ? aboveRightOfSoloX : aboveLeftOfSoloX;
            float aboveInnerX = lefty ? aboveLeftOfSoloX : aboveRightOfSoloX;

            float rightOfSongInfoX = Mathf.Clamp((400f * canvasScale) + pad, minX, maxX);

            if (TryAcceptCandidate(centerNeckX, belowY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "BelowFrets", out var chosen))
            {
                ApplyScreenPosition(chosen);
                return;
            }

            if (TryAcceptCandidate(primaryFlankX, midY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "PrimaryFlankMid", out chosen) ||
                TryAcceptCandidate(primaryFlankX, upperMidY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "PrimaryFlankUpper", out chosen) ||
                TryAcceptCandidate(aboveOuterX, aboveY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "AboveNeckOuter", out chosen) ||
                TryAcceptCandidate(aboveInnerX, aboveY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "AboveNeckInner", out chosen) ||
                TryAcceptCandidate(primaryFlankX, lowerMidY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "PrimaryFlankLower", out chosen) ||
                TryAcceptCandidate(secondaryFlankX, midY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "SecondaryFlankMid", out chosen) ||
                TryAcceptCandidate(secondaryFlankX, upperMidY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "SecondaryFlankUpper", out chosen) ||
                TryAcceptCandidate(secondaryFlankX, lowerMidY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "SecondaryFlankLower", out chosen) ||
                TryAcceptCandidate(centerNeckX, aboveY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "AboveNeckCenter", out chosen) ||
                TryAcceptCandidate(rightOfSongInfoX, aboveY, hudW, hudH, minX, maxX, minY, maxY, avoidCount, "AboveNeckClear", out chosen))
            {
                ApplyScreenPosition(chosen);
                return;
            }

            // Deterministic column grid fallback: picks minimum-overlap (target 0.0) slot closest to neck
            Vector2 bestPos = new(Mathf.Clamp(aboveOuterX, minX, maxX), Mathf.Clamp(aboveY, minY, maxY));
            float bestScore = float.MaxValue;
            const int xSteps = 7;
            const int ySteps = 7;
            for (int yi = 0; yi < ySteps; yi++)
            {
                float cy = Mathf.Lerp(minY, maxY, yi / (float) (ySteps - 1));
                for (int xi = 0; xi < xSteps; xi++)
                {
                    float cx = Mathf.Lerp(minX, maxX, xi / (float) (xSteps - 1));
                    var r = new Rect(cx, cy, hudW, hudH);
                    float ov = ComputeTotalOverlap(r, avoidCount);
                    float dist = Vector2.Distance(r.center, neckRect.center) * 0.001f;
                    float score = (ov * 1000f) + dist;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestPos = new Vector2(cx, cy);
                    }
                }
            }

            ActivePlacementZone = "ColumnGridFallback";
            ApplyScreenPosition(bestPos);
        }

        private bool TryAcceptCandidate(
            float x,
            float y,
            float w,
            float h,
            float minX,
            float maxX,
            float minY,
            float maxY,
            int avoidCount,
            string zoneName,
            out Vector2 accepted)
        {
            accepted = Vector2.zero;
            if (x < minX - 0.5f || x > maxX + 0.5f || y < minY - 0.5f || y > maxY + 0.5f)
            {
                return false;
            }

            var candidate = new Rect(x, y, w, h);
            if (ComputeTotalOverlap(candidate, avoidCount) > 0.5f)
            {
                return false;
            }

            accepted = new Vector2(x, y);
            ActivePlacementZone = zoneName;
            return true;
        }

        private void ApplyScreenPosition(Vector2 screenBottomLeft)
        {
            if (_panelRt == null)
            {
                return;
            }

            // Normalized [0..1] viewport anchors keep placement resolution- and aspect-ratio-invariant
            // across 1080p, 1440p, 4K, windowed 3:2/16:10, and offscreen 1920x1080 QA captures.
            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            float nx = Mathf.Clamp01(screenBottomLeft.x / sw);
            float ny = Mathf.Clamp01(screenBottomLeft.y / sh);
            _panelRt.anchorMin = new Vector2(nx, ny);
            _panelRt.anchorMax = new Vector2(nx, ny);
            _panelRt.pivot = Vector2.zero;
            _panelRt.anchoredPosition = Vector2.zero;

            _hasPlacedOnce = true;
        }

        private int ResolvePlayerColumnIndex(HighwayCameraRendering rendering)
        {
            int highwayCount = Math.Max(1, rendering.HighwayCount());
            if (highwayCount == 1 || _trackView == null)
            {
                return 0;
            }

            // Determine column index directly from projected track center X so Vocals index offset never skews columns
            var bounds = rendering.GetTrackBoundsScreenSpace(_trackView.CurrentHighwayIndex);
            if (bounds.HasValue)
            {
                float normX = Mathf.Clamp01(bounds.Value.center.x / Mathf.Max(1f, Screen.width));
                return Mathf.Clamp(Mathf.FloorToInt(normX * highwayCount), 0, highwayCount - 1);
            }

            return Mathf.Clamp(_trackView.CurrentHighwayIndex, 0, highwayCount - 1);
        }

        private int CollectAvoidRects(Rect neckRect, float canvasScale)
        {
            int count = 0;
            float pad = 8f * canvasScale;

            // 1. Pro Guitar Neck + Fret Numbers (HARD NEVER-OVERLAP)
            PushAvoid(ref count, Expand(neckRect, pad));

            // 2. SoloBox (always reserve its footprint at TopElementContainer even before a Solo starts)
            if (_trackView != null && _trackView.TopElementContainerRect != null)
            {
                Vector3 topPos = _trackView.TopElementContainerRect.position;
                if (topPos.x > -500f && topPos.y > -500f)
                {
                    float sw = 260f * canvasScale * _trackView.CurrentHudScale;
                    float sh = 92f * canvasScale * _trackView.CurrentHudScale;
                    PushAvoid(ref count, new Rect(topPos.x - (sw * 0.5f), topPos.y - (sh * 0.35f), sw, sh));
                }
            }

            // 3. PlayerNameDisplay & CountdownDisplay
            if (_trackView != null && _trackView.PlayerNameRect != null && _trackView.PlayerNameRect.gameObject.activeInHierarchy)
            {
                Rect pn = GetScreenRect(_trackView.PlayerNameRect);
                if (pn.width > 4f && pn.height > 4f)
                {
                    PushAvoid(ref count, Expand(pn, pad));
                }
            }

            if (_trackView != null && _trackView.CountdownRect != null && _trackView.CountdownRect.gameObject.activeInHierarchy)
            {
                Rect cd = GetScreenRect(_trackView.CountdownRect);
                if (cd.width > 4f && cd.height > 4f)
                {
                    PushAvoid(ref count, Expand(cd, pad));
                }
            }

            // 4. RealGuitarPitchHealthHud top-right coaching pill safe zone
            PushAvoid(ref count, new Rect(
                Screen.width - (540f * canvasScale),
                Screen.height - (96f * canvasScale),
                540f * canvasScale,
                96f * canvasScale));

            // 5. Band ScoreDisplay (top-right) & RockMeter (far-left)
            PushAvoid(ref count, new Rect(
                Screen.width - (360f * canvasScale),
                Screen.height - (295f * canvasScale),
                360f * canvasScale,
                295f * canvasScale));
            PushAvoid(ref count, new Rect(
                0f,
                Screen.height * 0.14f,
                94f * canvasScale,
                Screen.height * 0.54f));

            // 6. Active Vocals Strip + RB4 Unified Vocal HUD Cluster + SongInfoText intro area
            bool vocalsActive = _gameManager?.VocalTrack != null &&
                _gameManager.VocalTrack.gameObject.activeInHierarchy;
            if (vocalsActive)
            {
                bool bottomRb2 = SettingsManager.Settings?.VocalTrackPosition?.Value == VocalTrackPositionMode.Bottom;
                if (bottomRb2)
                {
                    float bottomReserve = Mathf.Max(390f * canvasScale, Screen.height * 0.375f);
                    PushAvoid(ref count, new Rect(0f, 0f, Screen.width, bottomReserve));
                    PushAvoid(ref count, new Rect(0f, Screen.height * 0.68f, 390f * canvasScale, Screen.height * 0.24f));
                }
                else
                {
                    // Reserve full RB4 Vocal Ribbon + Unified Cluster + Phrase Callout band across all aspect ratios
                    float topReserve = Mathf.Max(390f * canvasScale, Screen.height * 0.375f);
                    PushAvoid(ref count, new Rect(0f, Screen.height - topReserve, Screen.width, topReserve));
                    PushAvoid(ref count, new Rect(0f, Screen.height * 0.42f, 390f * canvasScale, Screen.height * 0.22f));
                }
            }
            else
            {
                // Reserve top Solo LyricBar strip (136px) and SongInfoText intro card (left)
                float lyricBarReserve = 136f * canvasScale;
                PushAvoid(ref count, new Rect(0f, Screen.height - lyricBarReserve, Screen.width, lyricBarReserve));
                PushAvoid(ref count, new Rect(0f, Screen.height * 0.68f, 390f * canvasScale, Screen.height * 0.24f));
            }

            return count;
        }

        private void PushAvoid(ref int count, Rect r)
        {
            if (count < _avoidScratch.Length && r.width > 0.5f && r.height > 0.5f)
            {
                _avoidScratch[count++] = r;
            }
        }

        private float ComputeTotalOverlap(Rect candidate, int avoidCount)
        {
            float total = 0f;
            for (int i = 0; i < avoidCount; i++)
            {
                Rect b = _avoidScratch[i];
                float xOv = Mathf.Max(0f, Mathf.Min(candidate.xMax, b.xMax) - Mathf.Max(candidate.xMin, b.xMin));
                float yOv = Mathf.Max(0f, Mathf.Min(candidate.yMax, b.yMax) - Mathf.Max(candidate.yMin, b.yMin));
                total += xOv * yOv;
            }
            return total;
        }

        private Rect GetScreenRect(RectTransform rt)
        {
            rt.GetWorldCorners(_cornerScratch);
            var canvas = rt.GetComponentInParent<Canvas>();
            Camera? cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, _cornerScratch[i]);
                if (sp.x < minX) minX = sp.x;
                if (sp.x > maxX) maxX = sp.x;
                if (sp.y < minY) minY = sp.y;
                if (sp.y > maxY) maxY = sp.y;
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        private static Rect Expand(Rect r, float pad) =>
            Rect.MinMaxRect(r.xMin - pad, r.yMin - pad, r.xMax + pad, r.yMax + pad);

        private static Sprite GetOrCreateRadialRingSprite()
        {
            if (s_radialRingSprite != null) return s_radialRingSprite;
            s_radialRingSprite = BuildRingSprite("ProGuitarStreakRingTex", 128, innerR: 42f, outerR: 61f);
            return s_radialRingSprite;
        }

        private static Sprite GetOrCreateFcHaloSprite()
        {
            if (s_fcHaloSprite != null) return s_fcHaloSprite;
            s_fcHaloSprite = BuildRingSprite("ProGuitarFcHaloTex", 128, innerR: 56f, outerR: 63f);
            return s_fcHaloSprite;
        }

        private static Sprite BuildRingSprite(string name, int size, float innerR, float outerR)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            float center = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float outerA = Mathf.Clamp01(outerR + 0.8f - dist);
                    float innerA = Mathf.Clamp01(dist - (innerR - 0.8f));
                    byte a = (byte) Mathf.RoundToInt(outerA * innerA * 255f);
                    pixels[(y * size) + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
