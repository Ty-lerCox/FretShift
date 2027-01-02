// pattern: Imperative Shell
using System;
using System.Collections;
using System.Collections.Generic;
using Cysharp.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Engine.Vocals;
using YARG.Core.Game;
using YARG.Helpers.Extensions;
using YARG.Localization;
using YARG.Player;
using YARG.Settings;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    public class VocalsPlayerHUD : GameplayBehaviour
    {
        public const float COMBO_METER_EASE_SPEED = 20f;

        private const float OVERSHELL_SIDE_MARGIN_PX = 28f;
        private const float OVERSHELL_WIDTH_PX = 308f;
        private const float OVERSHELL_TOP_MODE_Y = 284f;
        private const float OVERSHELL_BOTTOM_MODE_Y = 110f;

        private const float HIT_PCT_HOLD_SECONDS = 1.45f;
        private const float CALLOUT_HOLD_SECONDS = 1.65f;

        // Kept serialized for VocalsPlayerHUD.prefab compatibility
        [SerializeField]
        private Image _comboMeterFill;
        [SerializeField]
        private Image _starPowerFill;
        [SerializeField]
        private Image _starPowerPulse;

        [Space]
        [SerializeField]
        private TextMeshProUGUI _multiplierText;
        [SerializeField]
        private GameObject _multiplierTextContainer;
        [SerializeField]
        private TextNotifications _textNotifications;
        [SerializeField]
        private PlayerNameDisplay _playerNameDisplay;
        [SerializeField]
        private Image _multiplierRim;
        [SerializeField]
        private VocalSunburstEffects _sunburstEffects;
        [SerializeField]
        private Image _fcRing;
        [Header("Combo Rim Images")]
        [SerializeField]
        private Image _grooveRim;
        [SerializeField]
        private Image _starPowerRim;

        [SerializeField]
        private HarmonyMeterGroup _harmonyMeters;
        [SerializeField]
        private RectTransform _harmonyNotificationContainer;

        private sealed class TubeSlot
        {
            public RectTransform Root;
            public SdfRoundedImage Shell;
            public RectTransform FillBarRt;
            public SdfRoundedImage FillBarImg;
            public TextMeshProUGUI TagLabel;
            public CanvasGroup CanvasGroup;
            public Color AccentColor;
            public float CurrentFill;
            public float TargetFill;
        }

        private static Sprite s_radialRingSprite;

        private static readonly Color NoirCapsuleBg      = MaterialTokens.Hex("#0F1118", 0.95f);
        private static readonly Color NoirInnerWellBg    = MaterialTokens.Hex("#161923", 0.98f);
        private static readonly Color NoirSubtleBorder   = MaterialTokens.Hex("#FFFFFF", 0.16f);
        private static readonly Color PieTrackUnfilled   = MaterialTokens.Hex("#FFFFFF", 0.11f);
        private static readonly Color WarmAlabasterInk   = MaterialTokens.Hex("#F6F3EC", 0.98f);
        private static readonly Color MutedLabelInk      = MaterialTokens.Hex("#A5ABB8", 0.90f);
        private static readonly Color CoolStageTeal      = MaterialTokens.Hex("#5CE1E6", 1.00f);
        private static readonly Color WarmStudioGold     = MaterialTokens.Hex("#F5BC4E", 1.00f);
        private static readonly Color StageSage          = MaterialTokens.Hex("#7FD6A0", 1.00f);

        private bool _v3ClusterBuilt;
        private bool _isPrimaryClusterOwner = true;
        private bool _isBottomRb2Mode;
        private int _vocalIndex;
        private int _totalVocalists = 1;

        private TrackViewManager _trackViewManager;
        private TrackPlayerMenu _playerMenu;

        // V3 RB4 Unified Cluster Nodes
        private RectTransform _v3Root;
        private RectTransform _hitPctPillRt;
        private SdfRoundedImage _hitPctPillBg;
        private TextMeshProUGUI _hitPctValueText;

        private RectTransform _orbRootRt;
        private SdfRoundedImage _orbOuterBg;
        private Image _orbPieTrackImg;
        private Image _orbPieFillImg;
        private SdfRoundedImage _orbInnerDisc;
        private TextMeshProUGUI _orbMultiplierText;

        private RectTransform _tubesStackRt;
        private readonly TubeSlot[] _tubes = new TubeSlot[3];
        private int _activeTubeCount = 1;
        private bool _usingHarmonyParts;
        private readonly int[] _tubeHarmonyPartIndices = { 0, 1, 2 };

        private RectTransform _odPillRt;
        private SdfRoundedImage _odPillBg;
        private RectTransform _odFillRt;
        private SdfRoundedImage _odFillImg;
        private Image _odPulseOverlay;

        private RectTransform _calloutPillRt;
        private SdfRoundedImage _calloutPillBg;
        private CanvasGroup _calloutGroup;
        private TextMeshProUGUI _calloutText;
        private float _calloutShownRealtime;
        private float _calloutHideRealtime;
        private bool _calloutIsPhraseGrade;
        private float _calloutGradeHitRatio = 1f;

        // State per HUD instance (secondary HUD forwards Singer 2 state to primary cluster owner)
        private float _selfPhraseFill;
        private float _selfLiveHitPercent;
        private bool _selfInActivePhrase;
        private float _heldHitPercent;
        private float _heldHitPercentUntilRealtime;
        private int _selfMultiplier = 1;
        private float _selfStarPower;
        private bool _selfIsSp;
        private bool _selfIsFc = true;
        private string _singerShortTag = "S1";

        // Secondary vocalist state aggregated on primary owner
        private float _peerPhraseFill;
        private float _peerLiveHitPercent;
        private bool _peerInActivePhrase;
        private int _peerMultiplier = 1;
        private float _peerStarPower;
        private bool _peerIsSp;
        private bool _peerIsFc = true;
        private bool _hasActivePeer;

        private float _displayedPieFill;
        private int _displayedMultiplier = 1;
        private bool _hudShowing = true;
        private Coroutine _hudCoroutine;

        public bool IsPlayerMenuOpen => _playerMenu?.IsOpen == true;
        public bool WasPlayerMenuClosedThisFrame => _playerMenu != null && _playerMenu.ClosedFrame == Time.frameCount;
        public TrackPlayerMenu PlayerMenu => _playerMenu;

        public bool IsPrimaryClusterOwner => _isPrimaryClusterOwner;
        public RectTransform HitPercentPillRect => _hitPctPillRt;
        public RectTransform MultiplierOrbRect => _orbRootRt;
        public RectTransform FillTubesContainerRect => _tubesStackRt;
        public RectTransform OdMeterPillRect => _odPillRt;
        public RectTransform CalloutPillRect => _calloutPillRt;
        public string CurrentHitPercentText => _hitPctValueText != null ? _hitPctValueText.text : "0.0%";
        public float CurrentLiveHitPercentValue { get; private set; }
        public int ActiveTubeCount => _activeTubeCount;
        public bool IsCalloutVisible =>
            _calloutPillRt != null && _calloutPillRt.gameObject.activeInHierarchy &&
            _calloutGroup != null && _calloutGroup.alpha > 0.05f;
        public string CurrentCalloutText =>
            IsCalloutVisible && _calloutText != null ? _calloutText.text : string.Empty;

        public void CreatePlayerMenu(YargPlayer player, GameManager gameManager, int vocalIndex, int totalVocalists = 1)
        {
            if (_playerMenu != null)
            {
                return;
            }

            _vocalIndex = vocalIndex;
            _totalVocalists = Mathf.Max(1, totalVocalists);
            _trackViewManager = GetComponentInParent<TrackViewManager>();

            // Parent to full-screen TrackViewManager so Bottom (RB2) _vocalImage repositioning
            // never drags opposite-corner RB3 6-row vocal overshells off-screen.
            Transform hostParent = _trackViewManager != null
                ? _trackViewManager.FullScreenRoot
                : (transform.parent != null && transform.parent.parent != null ? transform.parent.parent : transform);

            bool isBottomRb2 = SettingsManager.Settings?.VocalTrackPosition?.Value == VocalTrackPositionMode.Bottom;
            float topOffset = isBottomRb2 ? OVERSHELL_BOTTOM_MODE_Y : OVERSHELL_TOP_MODE_Y;

            var go = new GameObject($"VocalsOvershellMenu_{vocalIndex}", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(hostParent, false);
            _playerMenu = go.AddComponent<TrackPlayerMenu>();
            if (_totalVocalists >= 2 && vocalIndex == 0)
            {
                _playerMenu.InitializeDockedTopLeft(
                    player,
                    gameManager,
                    leftOffsetPx: OVERSHELL_SIDE_MARGIN_PX,
                    topOffsetPx: topOffset,
                    widthPx: OVERSHELL_WIDTH_PX);
            }
            else
            {
                int rightSlot = _totalVocalists >= 2 ? 0 : vocalIndex;
                _playerMenu.InitializeDockedTopRight(
                    player,
                    gameManager,
                    rightOffsetPx: OVERSHELL_SIDE_MARGIN_PX + (rightSlot * 322f),
                    topOffsetPx: topOffset,
                    widthPx: OVERSHELL_WIDTH_PX);
            }

            _playerMenu.Closed += immediate => gameManager?.NotifyTrackOvershellClosed(immediate);
        }

        public void ApplyDualVocalistIdentity(int vocalIndex, int totalVocalists)
        {
            _vocalIndex = vocalIndex;
            _totalVocalists = Mathf.Max(1, totalVocalists);
            _singerShortTag = $"S{vocalIndex + 1}";

            EnsureV3ClusterBuilt();
            RefreshTubeConfiguration();
        }

        public void ConfigureClusterRole(bool isPrimaryOwner, bool isBottomRb2, int totalActiveVocalists)
        {
            _isPrimaryClusterOwner = isPrimaryOwner;
            _isBottomRb2Mode = isBottomRb2;
            _totalVocalists = Mathf.Max(1, totalActiveVocalists);

            EnsureV3ClusterBuilt();

            var selfRt = (RectTransform) transform;
            if (_isPrimaryClusterOwner)
            {
                // Span only the compact RB4 left-center cluster + centered OD pill (x=360..1120 -> width=760, height=82)
                // so GetScreenRect(vp0.Hud.transform) sits cleanly above any 3D Guitar Highway and right of Left Overshell.
                selfRt.anchorMin = new Vector2(0.5f, 0.5f);
                selfRt.anchorMax = new Vector2(0.5f, 0.5f);
                selfRt.pivot = new Vector2(0f, 0.5f);
                selfRt.anchoredPosition = new Vector2(-600f, 0f); // x = 960 - 600 = 360 .. 1120
                selfRt.sizeDelta = new Vector2(760f, 82f);
                if (_v3Root != null)
                {
                    _v3Root.gameObject.SetActive(true);
                }
            }
            else
            {
                // Collapse secondary HUD container to a tiny non-overlapping anchor outside [360..1120]
                // while forwarding Singer 2's live tube/multiplier/SP telemetry to the primary cluster owner.
                selfRt.anchorMin = new Vector2(0.5f, 0.5f);
                selfRt.anchorMax = new Vector2(0.5f, 0.5f);
                selfRt.pivot = new Vector2(0f, 0.5f);
                selfRt.anchoredPosition = new Vector2(180f, 0f); // x = 1140..1142, zero overlap with 360..1120 & overshells
                selfRt.sizeDelta = new Vector2(2f, 2f);
                if (_v3Root != null)
                {
                    _v3Root.gameObject.SetActive(false);
                }
            }

            if (_calloutPillRt != null)
            {
                // Top mode: anchor callout cleanly below the 78px orb; Bottom (RB2) mode: flip cleanly above the orb.
                _calloutPillRt.anchoredPosition = _isBottomRb2Mode
                    ? new Vector2(153f, 58f)
                    : new Vector2(153f, -58f);
            }

            if (_playerMenu != null)
            {
                float topOffset = _isBottomRb2Mode ? OVERSHELL_BOTTOM_MODE_Y : OVERSHELL_TOP_MODE_Y;
                float sideOffset = (_totalVocalists >= 2 && _vocalIndex == 0)
                    ? OVERSHELL_SIDE_MARGIN_PX
                    : OVERSHELL_SIDE_MARGIN_PX + ((_totalVocalists >= 2 ? 0 : _vocalIndex) * 322f);
                _playerMenu.UpdateDockedOffsets(sideOffset, topOffset, OVERSHELL_WIDTH_PX);
            }

            RefreshTubeConfiguration();
        }

        public void PromoteToPrimaryClusterOwner()
        {
            _trackViewManager ??= GetComponentInParent<TrackViewManager>();
            if (_trackViewManager != null)
            {
                _trackViewManager.ApplyVocalTrackPositionLayout();
            }
            else
            {
                ConfigureClusterRole(isPrimaryOwner: true, _isBottomRb2Mode, totalActiveVocalists: 1);
            }
        }

        public void OpenPlayerMenu(IReadOnlyList<PlayerMenuItem> items)
        {
            if (_playerMenu == null)
            {
                return;
            }

            _playerMenu.SetItems(items);
            _playerMenu.Open();
        }

        public void ClosePlayerMenu(bool immediate = false)
        {
            if (immediate)
            {
                _playerMenu?.HideImmediate();
            }
            else
            {
                _playerMenu?.Close();
            }
        }

        public void RefreshPlayerMenu() => _playerMenu?.Refresh();

        public void SetPlayerMenuItems(IReadOnlyList<PlayerMenuItem> items) => _playerMenu?.SetItems(items);

        public void PushPlayerSubMenu(IReadOnlyList<PlayerMenuItem> items, Func<string> badgeTextGetter = null) =>
            _playerMenu?.PushSubMenu(items, badgeTextGetter);

        public bool PopPlayerSubMenu() => _playerMenu != null && _playerMenu.PopSubMenu();

        public void HideVocalStripContainerIfPresent()
        {
            if (transform.parent != null && transform.parent.parent != null)
            {
                transform.parent.parent.gameObject.SetActive(false);
            }
        }

        public void Initialize(EnginePreset enginePreset)
        {
            _trackViewManager = GetComponentInParent<TrackViewManager>();
            EnsureV3ClusterBuilt();

            if (_trackViewManager != null)
            {
                _trackViewManager.ApplyVocalTrackPositionLayout();
            }
            else
            {
                bool isBottom = SettingsManager.Settings?.VocalTrackPosition?.Value == VocalTrackPositionMode.Bottom;
                ConfigureClusterRole(_vocalIndex == 0, isBottom, _totalVocalists);
            }

            SetFullCombo(true);
            UpdateLiveHitPercent(0f, inActivePhrase: false);
            UpdateInfo(0f, 1, 0f, false);
        }

        private void EnsureV3ClusterBuilt()
        {
            if (_v3ClusterBuilt && _v3Root != null)
            {
                return;
            }

            var canvas = GetComponentInParent<Canvas>();
            FretShiftSdfMaterialCache.EnsureCanvasChannels(canvas);

            // Disable all legacy prefab visual children so zero duplicate orbs, slivers, or legacy bars render
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child != null && child != _v3Root)
                {
                    child.gameObject.SetActive(false);
                }
            }

            var selfRt = (RectTransform) transform;
            _v3Root = MaterialLayout.CreateChild(selfRt, "V3Rb4UnifiedVocalCluster");
            MaterialLayout.Stretch(_v3Root);

            // 1. RB3DX Live Vocal Hit % Pill: local x = 0..104 (screen x = 360..464), height = 44
            _hitPctPillBg = MaterialLayout.CreateSdfSurface(
                _v3Root,
                "VocalHitPercentPill",
                NoirCapsuleBg,
                radius: 14f,
                borderColor: NoirSubtleBorder,
                borderThickness: 1.5f,
                shadowSoftness: 14f,
                shadowOffsetY: -4f,
                shadowAlpha: 0.48f,
                raycastTarget: false);
            _hitPctPillRt = _hitPctPillBg.rectTransform;
            _hitPctPillRt.anchorMin = new Vector2(0f, 0.5f);
            _hitPctPillRt.anchorMax = new Vector2(0f, 0.5f);
            _hitPctPillRt.pivot = new Vector2(0f, 0.5f);
            _hitPctPillRt.anchoredPosition = new Vector2(0f, 0f);
            _hitPctPillRt.sizeDelta = new Vector2(104f, 44f);

            _hitPctValueText = MaterialLayout.CreateDisplayText(
                _hitPctPillRt,
                "0.0%",
                21.5f,
                WarmAlabasterInk,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.Stretch(_hitPctValueText.rectTransform, 6f, 2f, 6f, 2f);

            // 2. ONE Shared 78x78 Circular Multiplier / Phrase Pie Orb: local x = 114..192 (screen x = 474..552)
            _orbOuterBg = MaterialLayout.CreateSdfSurface(
                _v3Root,
                "SharedMultiplierPieOrb",
                NoirCapsuleBg,
                radius: 39f,
                borderColor: WarmStudioGold,
                borderThickness: 2f,
                shadowSoftness: 18f,
                shadowOffsetY: -5f,
                shadowAlpha: 0.55f,
                raycastTarget: false);
            _orbRootRt = _orbOuterBg.rectTransform;
            _orbRootRt.anchorMin = new Vector2(0f, 0.5f);
            _orbRootRt.anchorMax = new Vector2(0f, 0.5f);
            _orbRootRt.pivot = new Vector2(0f, 0.5f);
            _orbRootRt.anchoredPosition = new Vector2(114f, 0f);
            _orbRootRt.sizeDelta = new Vector2(78f, 78f);

            var ringSprite = GetOrCreateRadialRingSprite();

            var pieTrackRt = MaterialLayout.CreateChild(_orbRootRt, "PieRingTrack");
            pieTrackRt.anchorMin = new Vector2(0.5f, 0.5f);
            pieTrackRt.anchorMax = new Vector2(0.5f, 0.5f);
            pieTrackRt.pivot = new Vector2(0.5f, 0.5f);
            pieTrackRt.anchoredPosition = Vector2.zero;
            pieTrackRt.sizeDelta = new Vector2(68f, 68f);
            _orbPieTrackImg = pieTrackRt.gameObject.AddComponent<Image>();
            _orbPieTrackImg.sprite = ringSprite;
            _orbPieTrackImg.color = PieTrackUnfilled;
            _orbPieTrackImg.raycastTarget = false;

            var pieFillRt = MaterialLayout.CreateChild(_orbRootRt, "PieRingFill");
            pieFillRt.anchorMin = new Vector2(0.5f, 0.5f);
            pieFillRt.anchorMax = new Vector2(0.5f, 0.5f);
            pieFillRt.pivot = new Vector2(0.5f, 0.5f);
            pieFillRt.anchoredPosition = Vector2.zero;
            pieFillRt.sizeDelta = new Vector2(68f, 68f);
            _orbPieFillImg = pieFillRt.gameObject.AddComponent<Image>();
            _orbPieFillImg.sprite = ringSprite;
            _orbPieFillImg.type = Image.Type.Filled;
            _orbPieFillImg.fillMethod = Image.FillMethod.Radial360;
            _orbPieFillImg.fillOrigin = (int) Image.Origin360.Top;
            _orbPieFillImg.fillClockwise = true;
            _orbPieFillImg.fillAmount = 0f;
            _orbPieFillImg.color = CoolStageTeal;
            _orbPieFillImg.raycastTarget = false;

            _orbInnerDisc = MaterialLayout.CreateSdfSurface(
                _orbRootRt,
                "OrbInnerDisc",
                NoirInnerWellBg,
                radius: 24f,
                borderColor: MaterialTokens.WithAlpha(Color.white, 0.10f),
                borderThickness: 1f,
                raycastTarget: false);
            var innerRt = _orbInnerDisc.rectTransform;
            innerRt.anchorMin = new Vector2(0.5f, 0.5f);
            innerRt.anchorMax = new Vector2(0.5f, 0.5f);
            innerRt.pivot = new Vector2(0.5f, 0.5f);
            innerRt.anchoredPosition = Vector2.zero;
            innerRt.sizeDelta = new Vector2(48f, 48f);

            _orbMultiplierText = MaterialLayout.CreateDisplayText(
                innerRt,
                "1x",
                22f,
                WarmAlabasterInk,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.Stretch(_orbMultiplierText.rectTransform);

            // 3. Chunkier Stacked Harmony / Singer Fill Tubes: local x = 202..376 (screen x = 562..736, width = 174)
            _tubesStackRt = MaterialLayout.CreateChild(_v3Root, "HarmonySingerFillTubes");
            _tubesStackRt.anchorMin = new Vector2(0f, 0.5f);
            _tubesStackRt.anchorMax = new Vector2(0f, 0.5f);
            _tubesStackRt.pivot = new Vector2(0f, 0.5f);
            _tubesStackRt.anchoredPosition = new Vector2(202f, 0f);
            _tubesStackRt.sizeDelta = new Vector2(174f, 70f);

            for (int i = 0; i < 3; i++)
            {
                Color accent = MaterialTokens.GetHarmonyPartAccent(i);
                var shell = MaterialLayout.CreateSdfSurface(
                    _tubesStackRt,
                    $"FillTube_{i}",
                    NoirCapsuleBg,
                    radius: 13f,
                    borderColor: MaterialTokens.WithAlpha(accent, 0.42f),
                    borderThickness: 1.5f,
                    shadowSoftness: 10f,
                    shadowOffsetY: -3f,
                    shadowAlpha: 0.40f,
                    raycastTarget: false);
                var tubeRt = shell.rectTransform;
                tubeRt.anchorMin = new Vector2(0f, 0.5f);
                tubeRt.anchorMax = new Vector2(0f, 0.5f);
                tubeRt.pivot = new Vector2(0f, 0.5f);
                var cg = tubeRt.gameObject.AddComponent<CanvasGroup>();

                var fillWell = MaterialLayout.CreateChild(tubeRt, "FillWell");
                fillWell.anchorMin = new Vector2(0f, 0f);
                fillWell.anchorMax = new Vector2(1f, 1f);
                fillWell.offsetMin = new Vector2(3f, 3f);
                fillWell.offsetMax = new Vector2(-34f, -3f);

                var fillBar = MaterialLayout.CreateSdfSurface(
                    fillWell,
                    "FillBar",
                    accent,
                    radius: 10f,
                    raycastTarget: false);
                var fillRt = fillBar.rectTransform;
                fillRt.anchorMin = new Vector2(0f, 0f);
                fillRt.anchorMax = new Vector2(0f, 1f);
                fillRt.pivot = new Vector2(0f, 0.5f);
                fillRt.anchoredPosition = Vector2.zero;
                fillRt.sizeDelta = new Vector2(0f, 0f);

                // Glossy top highlight sheen inside fill bar
                var glossRt = MaterialLayout.CreateChild(fillRt, "GlossSheen");
                glossRt.anchorMin = new Vector2(0f, 0.52f);
                glossRt.anchorMax = new Vector2(1f, 1f);
                glossRt.offsetMin = new Vector2(4f, 0f);
                glossRt.offsetMax = new Vector2(-4f, -2f);
                var glossImg = glossRt.gameObject.AddComponent<Image>();
                glossImg.color = new Color(1f, 1f, 1f, 0.24f);
                glossImg.raycastTarget = false;

                var tagTxt = MaterialLayout.CreateDisplayText(
                    tubeRt,
                    $"S{i + 1}",
                    12.5f,
                    accent,
                    FontWeight.Heavy,
                    TextAlignmentOptions.MidlineRight,
                    allowOverflow: true);
                tagTxt.rectTransform.anchorMin = new Vector2(1f, 0f);
                tagTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
                tagTxt.rectTransform.pivot = new Vector2(1f, 0.5f);
                tagTxt.rectTransform.anchoredPosition = new Vector2(-9f, 0f);
                tagTxt.rectTransform.sizeDelta = new Vector2(28f, 0f);

                _tubes[i] = new TubeSlot
                {
                    Root = tubeRt,
                    Shell = shell,
                    FillBarRt = fillRt,
                    FillBarImg = fillBar,
                    TagLabel = tagTxt,
                    CanvasGroup = cg,
                    AccentColor = accent,
                };
            }

            // 4. Dead-Center Thin Glossy OD / Star Power Meter: local x = 440..760 (screen x = 800..1120, centered at 960!)
            _odPillBg = MaterialLayout.CreateSdfSurface(
                _v3Root,
                "DeadCenterOdMeterPill",
                NoirCapsuleBg,
                radius: 11f,
                borderColor: NoirSubtleBorder,
                borderThickness: 1.5f,
                shadowSoftness: 14f,
                shadowOffsetY: -4f,
                shadowAlpha: 0.48f,
                raycastTarget: false);
            _odPillRt = _odPillBg.rectTransform;
            _odPillRt.anchorMin = new Vector2(0f, 0.5f);
            _odPillRt.anchorMax = new Vector2(0f, 0.5f);
            _odPillRt.pivot = new Vector2(0f, 0.5f);
            _odPillRt.anchoredPosition = new Vector2(440f, 0f);
            _odPillRt.sizeDelta = new Vector2(320f, 22f);

            var odWell = MaterialLayout.CreateChild(_odPillRt, "OdWell");
            odWell.anchorMin = Vector2.zero;
            odWell.anchorMax = Vector2.one;
            odWell.offsetMin = new Vector2(3f, 3f);
            odWell.offsetMax = new Vector2(-3f, -3f);

            _odFillImg = MaterialLayout.CreateSdfSurface(
                odWell,
                "OdFill",
                WarmStudioGold,
                radius: 8f,
                raycastTarget: false);
            _odFillRt = _odFillImg.rectTransform;
            _odFillRt.anchorMin = new Vector2(0f, 0f);
            _odFillRt.anchorMax = new Vector2(0f, 1f);
            _odFillRt.pivot = new Vector2(0f, 0.5f);
            _odFillRt.anchoredPosition = Vector2.zero;
            _odFillRt.sizeDelta = Vector2.zero;

            var odGloss = MaterialLayout.CreateChild(_odFillRt, "OdGloss");
            odGloss.anchorMin = new Vector2(0f, 0.5f);
            odGloss.anchorMax = new Vector2(1f, 1f);
            odGloss.offsetMin = new Vector2(4f, 0f);
            odGloss.offsetMax = new Vector2(-4f, -1.5f);
            var odGlossImg = odGloss.gameObject.AddComponent<Image>();
            odGlossImg.color = new Color(1f, 1f, 1f, 0.30f);
            odGlossImg.raycastTarget = false;

            var odPulseRt = MaterialLayout.CreateChild(odWell, "OdPulse");
            MaterialLayout.Stretch(odPulseRt);
            _odPulseOverlay = odPulseRt.gameObject.AddComponent<Image>();
            _odPulseOverlay.color = new Color(1f, 1f, 1f, 0f);
            _odPulseOverlay.raycastTarget = false;

            // 50% Ready threshold tick
            var readyTick = MaterialLayout.CreateChild(_odPillRt, "ReadyThresholdTick");
            readyTick.anchorMin = new Vector2(0.5f, 0f);
            readyTick.anchorMax = new Vector2(0.5f, 1f);
            readyTick.pivot = new Vector2(0.5f, 0.5f);
            readyTick.anchoredPosition = Vector2.zero;
            readyTick.sizeDelta = new Vector2(2f, -4f);
            var readyTickImg = readyTick.gameObject.AddComponent<Image>();
            readyTickImg.color = new Color(1f, 1f, 1f, 0.45f);
            readyTickImg.raycastTarget = false;

            // 5. Phrase Rating Callout ("AWESOME!", "DOUBLE AWESOME!", etc.) below Orb in Top mode / above Orb in Bottom RB2
            _calloutPillBg = MaterialLayout.CreateSdfSurface(
                _v3Root,
                "PhraseCalloutPill",
                MaterialTokens.Hex("#131620", 0.94f),
                radius: 13f,
                borderColor: MaterialTokens.WithAlpha(WarmStudioGold, 0.55f),
                borderThickness: 1.2f,
                shadowSoftness: 12f,
                shadowOffsetY: -3f,
                shadowAlpha: 0.45f,
                raycastTarget: false);
            _calloutPillRt = _calloutPillBg.rectTransform;
            _calloutPillRt.anchorMin = new Vector2(0f, 0.5f);
            _calloutPillRt.anchorMax = new Vector2(0f, 0.5f);
            _calloutPillRt.pivot = new Vector2(0.5f, 0.5f);
            _calloutPillRt.anchoredPosition = new Vector2(153f, -58f);
            _calloutPillRt.sizeDelta = new Vector2(212f, 28f);
            _calloutGroup = _calloutPillRt.gameObject.AddComponent<CanvasGroup>();
            _calloutGroup.alpha = 0f;

            _calloutText = MaterialLayout.CreateDisplayText(
                _calloutPillRt,
                string.Empty,
                14.5f,
                WarmStudioGold,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.Stretch(_calloutText.rectTransform, 10f, 1f, 10f, 1f);
            _calloutPillRt.gameObject.SetActive(false);

            _v3ClusterBuilt = true;
            RefreshTubeConfiguration();
        }

        private void RefreshTubeConfiguration()
        {
            if (!_v3ClusterBuilt || _tubes[0] == null)
            {
                return;
            }

            int count = _usingHarmonyParts
                ? Mathf.Clamp(_activeTubeCount, 1, 3)
                : Mathf.Clamp(_totalVocalists, 1, 2);
            _activeTubeCount = count;

            float tubeHeight = count switch
            {
                1 => 30f,
                2 => 26f,
                _ => 20f,
            };
            float gap = count switch
            {
                1 => 0f,
                2 => 8f,
                _ => 5f,
            };
            float totalH = (count * tubeHeight) + (Mathf.Max(0, count - 1) * gap);
            float topCenterY = (totalH - tubeHeight) * 0.5f;

            for (int i = 0; i < 3; i++)
            {
                var slot = _tubes[i];
                bool active = i < count;
                slot.Root.gameObject.SetActive(active);
                if (!active) continue;

                float yOffset = topCenterY - (i * (tubeHeight + gap));
                slot.Root.anchoredPosition = new Vector2(0f, yOffset);
                slot.Root.sizeDelta = new Vector2(174f, tubeHeight);
                slot.Shell.IsPill = true;

                // Spatial alignment with canonical RB3/RB4 highway rails:
                // When rendering multi-part Harmonies, place Harmony (H2/H3, Gold/Sage) above Lead (H1, Teal)
                // so Top Tube = Top Gold Harmony Rail and Bottom Tube = Bottom Teal Lead Rail!
                int mappedSlot = (_usingHarmonyParts && count >= 2) ? (count - 1 - i) : i;
                int partIdx = _usingHarmonyParts ? _tubeHarmonyPartIndices[mappedSlot] : i;
                Color accent = _usingHarmonyParts
                    ? MaterialTokens.GetHarmonyPartAccent(partIdx)
                    : MaterialTokens.GetVocalistAccent(i);
                slot.AccentColor = accent;
                slot.FillBarImg.color = accent;
                slot.FillBarImg.IsPill = true;
                slot.Shell.BorderColor = MaterialTokens.WithAlpha(accent, 0.45f);
                slot.TagLabel.color = accent;
                slot.TagLabel.text = _usingHarmonyParts && count >= 2
                    ? (partIdx == 0 ? "H1" : $"H{partIdx + 1}")
                    : ((_totalVocalists >= 2 && i < _totalVocalists) ? $"S{i + 1}" : _singerShortTag);
            }
        }

        private static Sprite GetOrCreateRadialRingSprite()
        {
            if (s_radialRingSprite != null)
            {
                return s_radialRingSprite;
            }

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "VocalOrbRadialRingTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            float center = (size - 1) * 0.5f;
            const float outerR = 62f;
            const float innerR = 45f;

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt((dx * dx) + (dy * dy));
                    float outerAlpha = Mathf.Clamp01(outerR + 0.8f - dist);
                    float innerAlpha = Mathf.Clamp01(dist - (innerR - 0.8f));
                    byte a = (byte) Mathf.RoundToInt(outerAlpha * innerAlpha * 255f);
                    pixels[(y * size) + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            s_radialRingSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f);
            s_radialRingSprite.name = "VocalOrbRadialRingSprite";
            s_radialRingSprite.hideFlags = HideFlags.HideAndDontSave;
            return s_radialRingSprite;
        }

        private void ReceivePeerTelemetry(
            float phraseFill,
            float liveHitPercent,
            bool inActivePhrase,
            int multiplier,
            float starPower,
            bool isSp,
            bool isFc)
        {
            _hasActivePeer = true;
            _peerPhraseFill = Mathf.Clamp01(phraseFill);
            _peerLiveHitPercent = Mathf.Clamp(liveHitPercent, 0f, 100f);
            _peerInActivePhrase = inActivePhrase;
            _peerMultiplier = Mathf.Max(1, multiplier);
            _peerStarPower = Mathf.Clamp01(starPower);
            _peerIsSp = isSp;
            _peerIsFc = isFc;
        }

        public void ClearPeerTelemetry()
        {
            _hasActivePeer = false;
            _peerPhraseFill = 0f;
            _peerLiveHitPercent = 0f;
            _peerInActivePhrase = false;
            _peerMultiplier = 1;
            _peerStarPower = 0f;
            _peerIsSp = false;
        }

        public void UpdateLiveHitPercent(float normalizedHitRatio, bool inActivePhrase)
        {
            float clampedPct = GameplayOvershellRules.ClampVocalDisplayPercent(normalizedHitRatio);
            _selfInActivePhrase = inActivePhrase;
            if (inActivePhrase && clampedPct > 0.05f)
            {
                _selfLiveHitPercent = clampedPct;
                _heldHitPercent = clampedPct;
                _heldHitPercentUntilRealtime = Time.realtimeSinceStartup + HIT_PCT_HOLD_SECONDS;

                // Dismiss previous phrase's rating pill once the next phrase actively starts filling
                // so a stale "AWFUL" / "MESSY" / "OKAY" callout never lingers beside rising live Hit %!
                if (_isPrimaryClusterOwner &&
                    _calloutPillRt != null &&
                    _calloutPillRt.gameObject.activeSelf &&
                    _calloutIsPhraseGrade &&
                    (Time.realtimeSinceStartup - _calloutShownRealtime >= 0.16f || _calloutGradeHitRatio < 0.80f) &&
                    clampedPct >= 3.0f)
                {
                    DismissCalloutImmediate();
                }
            }
            else
            {
                _selfLiveHitPercent = Time.realtimeSinceStartup < _heldHitPercentUntilRealtime
                    ? _heldHitPercent
                    : 0f;
            }
        }

        private void Update()
        {
            if (!_isPrimaryClusterOwner)
            {
                var primary = _trackViewManager != null ? _trackViewManager.GetPrimaryClusterHud() : null;
                if (primary != null && primary != this)
                {
                    primary.ReceivePeerTelemetry(
                        _selfPhraseFill,
                        _selfLiveHitPercent,
                        _selfInActivePhrase,
                        _selfMultiplier,
                        _selfStarPower,
                        _selfIsSp,
                        _selfIsFc);
                }
                return;
            }

            if (!_v3ClusterBuilt)
            {
                return;
            }

            // 1. Live Vocal Hit % readout
            float bestLivePct = _hasActivePeer
                ? Mathf.Max(_selfLiveHitPercent, _peerLiveHitPercent)
                : _selfLiveHitPercent;
            CurrentLiveHitPercentValue = bestLivePct;
            _hitPctValueText.SetTextFormat("{0:0.0}%", bestLivePct);

            bool reachedPerfect = bestLivePct >= 99.99f;
            _hitPctValueText.color = reachedPerfect ? WarmStudioGold : WarmAlabasterInk;
            _hitPctPillBg.BorderColor = reachedPerfect
                ? MaterialTokens.WithAlpha(WarmStudioGold, 0.72f)
                : NoirSubtleBorder;

            // Extra guard when peer telemetry drives bestLivePct upward while a stale low phrase rating is up
            if (_calloutPillRt != null &&
                _calloutPillRt.gameObject.activeSelf &&
                _calloutIsPhraseGrade &&
                _calloutGradeHitRatio < 0.80f &&
                bestLivePct >= 3.0f)
            {
                DismissCalloutImmediate();
            }

            // 2. Shared 78x78 Multiplier & Phrase Pie Orb
            bool spActive = _selfIsSp || (_hasActivePeer && _peerIsSp);
            bool fcActive = _selfIsFc && (!_hasActivePeer || _peerIsFc);
            int combinedMult = _hasActivePeer ? Mathf.Max(_selfMultiplier, _peerMultiplier) : _selfMultiplier;
            float combinedPieTarget = _hasActivePeer
                ? Mathf.Max(_selfPhraseFill, _peerPhraseFill)
                : _selfPhraseFill;

            if (combinedPieTarget <= 0.001f)
            {
                _displayedPieFill = 0f;
            }
            else
            {
                _displayedPieFill = Mathf.Lerp(_displayedPieFill, combinedPieTarget, Time.deltaTime * COMBO_METER_EASE_SPEED);
            }
            _orbPieFillImg.fillAmount = Mathf.Clamp01(_displayedPieFill);

            Color pieColor = spActive
                ? CoolStageTeal
                : (combinedMult >= 4 ? WarmStudioGold : CoolStageTeal);
            _orbPieFillImg.color = pieColor;

            Color rimColor = spActive
                ? CoolStageTeal
                : (fcActive || combinedMult >= 4 ? WarmStudioGold : NoirSubtleBorder);
            _orbOuterBg.BorderColor = rimColor;
            _orbOuterBg.BorderThickness = (spActive || fcActive || combinedMult >= 4) ? 2.4f : 1.5f;

            if (combinedMult != _displayedMultiplier)
            {
                bool increased = combinedMult > _displayedMultiplier;
                _displayedMultiplier = combinedMult;
                _orbMultiplierText.SetTextFormat("{0}x", Mathf.Max(1, combinedMult));
                if (increased)
                {
                    _orbMultiplierText.rectTransform.DOKill();
                    _orbMultiplierText.rectTransform.localScale = Vector3.one * 1.32f;
                    _orbMultiplierText.rectTransform.DOScale(1f, 0.18f).SetEase(Ease.OutBack);
                }
            }
            _orbMultiplierText.color = spActive
                ? CoolStageTeal
                : (combinedMult >= 4 ? WarmStudioGold : WarmAlabasterInk);

            // 3. Stacked Color-Coded Fill Tubes + Practice View Track isolation dimming
            if (!_usingHarmonyParts)
            {
                _tubes[0].TargetFill = _selfPhraseFill;
                if (_activeTubeCount >= 2)
                {
                    _tubes[1].TargetFill = _hasActivePeer ? _peerPhraseFill : 0f;
                }
            }

            int isolatedPart = GameManager != null && GameManager.VocalTrack != null
                ? GameManager.VocalTrack.IsolatedHarmonyPart
                : -1;

            const float maxTubeFillWidth = 137f; // 174 - 3 (left) - 34 (right tag gutter)
            for (int i = 0; i < _activeTubeCount; i++)
            {
                var slot = _tubes[i];
                if (slot.TargetFill <= 0.001f)
                {
                    slot.CurrentFill = 0f;
                }
                else
                {
                    slot.CurrentFill = Mathf.Lerp(slot.CurrentFill, slot.TargetFill, Time.deltaTime * COMBO_METER_EASE_SPEED);
                }

                float w = Mathf.Clamp01(slot.CurrentFill) * maxTubeFillWidth;
                slot.FillBarRt.sizeDelta = new Vector2(w, 0f);

                int mappedSlot = (_usingHarmonyParts && _activeTubeCount >= 2) ? (_activeTubeCount - 1 - i) : i;
                int partIdx = _usingHarmonyParts ? _tubeHarmonyPartIndices[mappedSlot] : i;
                bool dimmed = isolatedPart >= 0 && partIdx != isolatedPart;
                slot.CanvasGroup.alpha = dimmed ? 0.24f : 1.0f;
                slot.Shell.BorderThickness = (isolatedPart >= 0 && !dimmed) ? 2.2f : 1.5f;
            }

            // 4. Dead-Center OD / Star Power Meter
            // Singleplayer vocals uses Studio Gold / Yellow; Multiplayer (2+ vocalists or band) uses White
            bool isMultiplayerOd = _totalVocalists >= 2 ||
                _hasActivePeer ||
                (GameManager != null && GameManager.TotalPlayers > 1);
            Color activeOdDrainColor = isMultiplayerOd ? Color.white : WarmStudioGold;

            float spPercent = _hasActivePeer
                ? Mathf.Max(_selfStarPower, _peerStarPower)
                : _selfStarPower;
            spPercent = Mathf.Clamp01(spPercent);
            _odFillRt.sizeDelta = new Vector2(spPercent * 314f, 0f);
            _odFillImg.color = spActive ? activeOdDrainColor : WarmStudioGold;

            bool shouldPulse = spActive || spPercent >= 0.5f;
            _odPillBg.BorderColor = spActive
                ? activeOdDrainColor
                : (spPercent >= 0.5f ? MaterialTokens.WithAlpha(WarmStudioGold, 0.78f) : NoirSubtleBorder);

            if (shouldPulse && GameManager != null && GameManager.BeatEventHandler != null)
            {
                float pulse = (1f - (float) GameManager.BeatEventHandler.Visual.StrongBeat.CurrentPercentage) * 0.28f;
                _odPulseOverlay.color = new Color(1f, 1f, 1f, pulse);
            }
            else
            {
                _odPulseOverlay.color = new Color(1f, 1f, 1f, 0f);
            }

            // 5. Phrase Callout fade-out
            if (_calloutPillRt.gameObject.activeSelf && Time.realtimeSinceStartup >= _calloutHideRealtime)
            {
                _calloutGroup.alpha = Mathf.MoveTowards(_calloutGroup.alpha, 0f, Time.unscaledDeltaTime * 5f);
                if (_calloutGroup.alpha <= 0.01f)
                {
                    _calloutPillRt.gameObject.SetActive(false);
                }
            }
        }

        public void UpdateInfo(float phrasePercent, int multiplier,
            float starPowerPercent, bool isStarPowerActive)
        {
            _selfPhraseFill = Mathf.Clamp01(phrasePercent);
            _selfMultiplier = Mathf.Max(1, multiplier);
            _selfStarPower = Mathf.Clamp01(starPowerPercent);
            _selfIsSp = isStarPowerActive;
        }

        public static string GetVocalPerformanceText(double hitPercent)
        {
            string performanceKey = GameplayOvershellRules.GetVocalPerformanceKey(hitPercent);
            return Localize.Key("Gameplay.Vocals.Performance", performanceKey);
        }

        public void SetHUDShowing(bool show)
        {
            if (_hudShowing == show)
            {
                return;
            }

            _hudShowing = show;

            if (_hudCoroutine != null)
            {
                StopCoroutine(_hudCoroutine);
            }

            _hudCoroutine = StartCoroutine(ShowHUD(_hudShowing));
        }

        private IEnumerator ShowHUD(bool show)
        {
            if (show)
            {
                yield return transform
                    .DORotate(new Vector3(0f, 0f, 0f), 0.25f)
                    .WaitForCompletion();
            }
            else
            {
                yield return transform
                    .DORotate(new Vector3(90f, 0f, 0f), 0.25f)
                    .WaitForCompletion();
            }

            _hudCoroutine = null;
        }

        public void ShowPlayerName(YargPlayer player, IReadOnlyList<int> needleIds, IReadOnlyList<bool> connectedSlots = null)
        {
            if (player?.Profile != null && !string.IsNullOrWhiteSpace(player.Profile.Name))
            {
                _singerShortTag = _totalVocalists >= 2 ? $"S{_vocalIndex + 1}" : "S1";
            }
            RefreshTubeConfiguration();
        }

        public void InitializeHarmonyMeters(IReadOnlyList<bool> availableParts, IReadOnlyList<Color> colors)
        {
            EnsureV3ClusterBuilt();
            int count = 0;
            if (availableParts != null)
            {
                for (int i = 0; i < availableParts.Count && i < 3; i++)
                {
                    if (availableParts[i])
                    {
                        _tubeHarmonyPartIndices[count++] = i;
                    }
                }
            }

            if (count >= 2)
            {
                _usingHarmonyParts = true;
                _activeTubeCount = count;
            }
            else
            {
                _usingHarmonyParts = false;
                _activeTubeCount = Mathf.Clamp(_totalVocalists, 1, 2);
            }

            RefreshTubeConfiguration();
        }

        public void UpdateHarmonyMeter(int partIndex, HarmonyMeterState state, Color color)
        {
            if (!_v3ClusterBuilt)
            {
                return;
            }

            if (!_isPrimaryClusterOwner)
            {
                var primary = _trackViewManager != null ? _trackViewManager.GetPrimaryClusterHud() : null;
                if (primary != null && primary != this)
                {
                    primary.UpdateHarmonyMeterFromPeer(partIndex, state);
                }
                return;
            }

            for (int slot = 0; slot < _activeTubeCount; slot++)
            {
                int mappedSlot = (_usingHarmonyParts && _activeTubeCount >= 2) ? (_activeTubeCount - 1 - slot) : slot;
                int mappedPart = _usingHarmonyParts ? _tubeHarmonyPartIndices[mappedSlot] : slot;
                if (mappedPart == partIndex)
                {
                    _tubes[slot].TargetFill = Mathf.Clamp01(state.Fill);
                    break;
                }
            }
        }

        private void UpdateHarmonyMeterFromPeer(int partIndex, HarmonyMeterState state)
        {
            for (int slot = 0; slot < _activeTubeCount; slot++)
            {
                int mappedSlot = (_usingHarmonyParts && _activeTubeCount >= 2) ? (_activeTubeCount - 1 - slot) : slot;
                int mappedPart = _usingHarmonyParts ? _tubeHarmonyPartIndices[mappedSlot] : slot;
                if (mappedPart == partIndex)
                {
                    _tubes[slot].TargetFill = Mathf.Max(_tubes[slot].TargetFill, Mathf.Clamp01(state.Fill));
                    break;
                }
            }
        }

        public void ResetHarmonyMeters()
        {
            if (!_v3ClusterBuilt) return;
            for (int i = 0; i < 3; i++)
            {
                _tubes[i].CurrentFill = 0f;
                _tubes[i].TargetFill = 0f;
                _tubes[i].FillBarRt.sizeDelta = Vector2.zero;
            }
            _heldHitPercent = 0f;
            _heldHitPercentUntilRealtime = 0f;
            _selfLiveHitPercent = 0f;
            if (_calloutPillRt != null)
            {
                _calloutPillRt.gameObject.SetActive(false);
                if (_calloutGroup != null) _calloutGroup.alpha = 0f;
            }
        }

        public void ShowHarmonyPhraseCalloutKey(string performanceKey)
        {
            if (string.IsNullOrEmpty(performanceKey) || SettingsManager.Settings.DisableTextNotifications.Value)
            {
                return;
            }

            Color accent = performanceKey switch
            {
                "TriplePerfect" or "TripleAwesome" => StageSage,
                "DoublePerfect" or "DoubleAwesome" or "Perfect" => WarmStudioGold,
                "Awesome" or "Strong" => CoolStageTeal,
                _ => MutedLabelInk,
            };

            float ratio = performanceKey.Contains("Perfect", StringComparison.Ordinal)
                ? 1.0f
                : (performanceKey.Contains("Awesome", StringComparison.Ordinal) ? 0.95f : 0.75f);

            ShowUnifiedCallout(
                Localize.Key("Gameplay.Vocals.Performance", performanceKey).ToUpperInvariant(),
                accent,
                isPhraseGrade: true,
                gradeRatio: ratio);
        }

        public void ShowPartyVocalsGrade(PhraseGrade grade, int combo)
        {
            string key = grade switch
            {
                PhraseGrade.Awesome => "Perfect",
                PhraseGrade.DoubleAwesome => "DoublePerfect",
                PhraseGrade.TripleAwesome => "TriplePerfect",
                _ => null
            };
            if (key != null)
            {
                ShowHarmonyPhraseCalloutKey(key);
            }
        }

        public void ShowPhraseHit(double hitPercent, int combo, bool showResult = true)
        {
            _heldHitPercent = GameplayOvershellRules.ClampVocalDisplayPercent(hitPercent);
            _heldHitPercentUntilRealtime = Time.realtimeSinceStartup + HIT_PCT_HOLD_SECONDS;
            _selfLiveHitPercent = _heldHitPercent;
            if (_isPrimaryClusterOwner && _hitPctValueText != null)
            {
                _hitPctValueText.text = $"{_heldHitPercent:0.0}%";
            }

            if (!showResult || SettingsManager.Settings.DisableTextNotifications.Value)
            {
                return;
            }

            string resultText = GetVocalPerformanceText(hitPercent).ToUpperInvariant();
            Color accent = hitPercent >= 1.0
                ? WarmStudioGold
                : (hitPercent >= 0.8 ? CoolStageTeal : MutedLabelInk);
            ShowUnifiedCallout(resultText, accent, isPhraseGrade: true, gradeRatio: (float) hitPercent);
        }

        public void ShowNotification(TextNotificationType notificationType)
        {
            if (SettingsManager.Settings.DisableTextNotifications.Value)
            {
                return;
            }

            string label = notificationType switch
            {
                TextNotificationType.StarPowerReady => "OVERDRIVE READY!",
                TextNotificationType.FullCombo => "FULL COMBO!",
                TextNotificationType.HotStart => "HOT START!",
                TextNotificationType.StrongFinish => "STRONG FINISH!",
                TextNotificationType.NewHighScore => "NEW HIGH SCORE!",
                _ => null,
            };

            if (!string.IsNullOrEmpty(label))
            {
                ShowUnifiedCallout(label, WarmStudioGold, isPhraseGrade: false, gradeRatio: 1.0f);
            }
        }

        private void DismissCalloutImmediate()
        {
            if (_calloutPillRt == null) return;
            _calloutPillRt.DOKill();
            _calloutPillRt.gameObject.SetActive(false);
            if (_calloutGroup != null) _calloutGroup.alpha = 0f;
            if (_calloutText != null) _calloutText.text = string.Empty;
        }

        private void ShowUnifiedCallout(string text, Color accent, bool isPhraseGrade, float gradeRatio)
        {
            if (!_isPrimaryClusterOwner)
            {
                var primary = _trackViewManager != null ? _trackViewManager.GetPrimaryClusterHud() : null;
                if (primary != null && primary != this)
                {
                    primary.ShowUnifiedCallout(text, accent, isPhraseGrade, gradeRatio);
                }
                return;
            }

            EnsureV3ClusterBuilt();
            if (_calloutPillRt == null) return;

            _calloutIsPhraseGrade = isPhraseGrade;
            _calloutGradeHitRatio = gradeRatio;
            _calloutShownRealtime = Time.realtimeSinceStartup;
            _calloutText.text = text;
            _calloutText.color = accent;
            _calloutPillBg.BorderColor = MaterialTokens.WithAlpha(accent, 0.60f);
            _calloutPillRt.gameObject.SetActive(true);
            _calloutGroup.alpha = 1f;
            _calloutHideRealtime = Time.realtimeSinceStartup + CALLOUT_HOLD_SECONDS;

            _calloutPillRt.DOKill();
            _calloutPillRt.localScale = Vector3.one * 0.90f;
            _calloutPillRt.DOScale(1f, 0.16f).SetEase(Ease.OutBack);
        }

        public void SetFullCombo(bool isFullCombo)
        {
            _selfIsFc = isFullCombo;
        }

        protected override void GameplayDestroy()
        {
            if (_playerMenu != null)
            {
                Destroy(_playerMenu.gameObject);
                _playerMenu = null;
            }
        }
    }
}
