using System;
using System.Collections.Generic;
using Cysharp.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Assets.Script.Helpers;
using YARG.Core;
using YARG.Core.Chart;
using YARG.Core.Input;
using YARG.Gameplay.Player;
using YARG.Helpers.Extensions;
using YARG.Menu.Data;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;
using YARG.Settings;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    public class PracticeHud : GameplayBehaviour
    {
        private const int MAX_TIMELINE_SEGMENTS = 8;
        private const int MAX_PHRASE_PIPS = 12;

        [Header("References")]
        [SerializeField]
        private TextMeshProUGUI _speedPercentText;

        [SerializeField]
        private TextMeshProUGUI _sectionHeaderText;
        [SerializeField]
        private TextMeshProUGUI _sectionText;
        [SerializeField]
        private TextMeshProUGUI _percentHitText;
        [SerializeField]
        private TextMeshProUGUI _bestPercentText;

        [SerializeField]
        private TextMeshProUGUI _notesHitTotalText;
        [SerializeField]
        private LayoutGroup _guidePitchPartGroup;
        [SerializeField]
        private TextMeshProUGUI _guidePitchPartText;

        [SerializeField]
        private GameObject _guidePitchButtonPrefab;
        [SerializeField]
        private Transform _guidePitchButtonParent;

        public event Action GuidePitchToggleRequested;

        private static readonly Color NoirBandSurface    = MaterialTokens.Hex("#0E1017", 0.92f);
        private static readonly Color NoirSubcardSurface = MaterialTokens.Hex("#151823", 0.96f);
        private static readonly Color NoirPillIdle       = MaterialTokens.Hex("#1D2130", 0.96f);
        private static readonly Color NoirBorder         = MaterialTokens.Hex("#FFFFFF", 0.14f);
        private static readonly Color WarmAlabaster      = MaterialTokens.Hex("#F6F3EC", 0.98f);
        private static readonly Color MutedEyebrow       = MaterialTokens.Hex("#9EA5B5", 0.92f);
        private static readonly Color DarkInk            = MaterialTokens.Hex("#11131A", 1.00f);
        private static readonly Color CoolStageTeal      = MaterialTokens.Hex("#5CE1E6", 1.00f);
        private static readonly Color WarmStudioGold     = MaterialTokens.Hex("#F5BC4E", 1.00f);

        private PracticeManager _practiceManager;

        private float _percentHit;
        private float _bestPercentHit;

        private Section[] _sections;
        private string[]  _sectionNames;
        private int _currentSectionIndex;

        private int _offsetNotesHit;
        private int _offsetNotesPassed;

        // V3 RB4 Middle-Aligned 3-Column Vocal Practice Band
        private bool _isVocalPracticeMode;
        private bool _v3VocalBandBuilt;
        private RectTransform _v3VocalBandRt;
        private RectTransform _v3TopRightBadgeRt;
        private TextMeshProUGUI _v3TopRightBadgeTxt;

        // Left Column: Guide Pitch & View Track
        private RectTransform _v3GuidePillsHost;
        private readonly List<(SdfRoundedImage Bg, TextMeshProUGUI Txt)> _v3GuidePills = new();
        private SdfRoundedImage _v3ViewTrackPillBg;
        private TextMeshProUGUI _v3ViewTrackLabelTxt;

        // Center Column: Multi-Section Loop Range + Visual Strip + Set A/B + Speed/Restart/Sections
        private TextMeshProUGUI _v3LoopBadgeTxt;
        private TextMeshProUGUI _v3SectionRangeTitleTxt;
        private TextMeshProUGUI _v3CurrentSectionSubTxt;
        private RectTransform _v3TimelineStripHost;
        private readonly SdfRoundedImage[] _v3TimelineSegBgs = new SdfRoundedImage[MAX_TIMELINE_SEGMENTS];
        private readonly RectTransform[] _v3TimelineFillRts = new RectTransform[MAX_TIMELINE_SEGMENTS];
        private readonly TextMeshProUGUI[] _v3TimelineTagTxts = new TextMeshProUGUI[MAX_TIMELINE_SEGMENTS];
        private readonly int[] _v3TimelineChartIndices = new int[MAX_TIMELINE_SEGMENTS];
        private int _v3VisibleTimelineSegCount;

        private SdfRoundedImage _v3SetAbBtnBg;
        private TextMeshProUGUI _v3SetAbBtnTxt;
        private TextMeshProUGUI _v3SpeedBtnTxt;

        // Right Column: Accuracy, Best, PHRASES HIT + Pips
        private TextMeshProUGUI _v3AccuracyValueTxt;
        private TextMeshProUGUI _v3BestValueTxt;
        private TextMeshProUGUI _v3PhrasesCounterLabelTxt;
        private TextMeshProUGUI _v3PhrasesHitValueTxt;
        private readonly SdfRoundedImage[] _v3PhrasePips = new SdfRoundedImage[MAX_PHRASE_PIPS];

        public bool IsVocalPracticeMode => _isVocalPracticeMode;
        public RectTransform VocalPracticeBandRect => _v3VocalBandRt;
        public string ActiveCounterLabelText =>
            _isVocalPracticeMode && _v3PhrasesCounterLabelTxt != null
                ? _v3PhrasesCounterLabelTxt.text
                : "NOTES";
        public string CurrentSectionRangeLabel =>
            _isVocalPracticeMode && _v3SectionRangeTitleTxt != null
                ? _v3SectionRangeTitleTxt.text
                : (_sectionText != null ? _sectionText.text : string.Empty);

        public void BindPracticeManager(PracticeManager manager)
        {
            _practiceManager = manager;
        }

        protected override void GameplayAwake()
        {
            _sections = Array.Empty<Section>();
            _sectionNames = Array.Empty<string>();
            _currentSectionIndex = 0;
        }

        private void Start()
        {
            if (!GameManager.IsPractice)
            {
                Destroy(gameObject);
            }
        }

        protected override void OnSongStarted()
        {
            _isVocalPracticeMode = HasVocalsPlayer();
            if (_isVocalPracticeMode)
            {
                EnsureV3VocalPracticeBandBuilt();
                bool isBottom = SettingsManager.Settings?.VocalTrackPosition?.Value == VocalTrackPositionMode.Bottom;
                ApplyVocalTrackPositionLayout(isBottom);
                RefreshVocalControlsState();
            }
            else
            {
                if (_guidePitchPartGroup != null)
                {
                    _guidePitchPartGroup.gameObject.SetActive(false);
                }
                SetupGuidePitchButton();
            }
        }

        public void ApplyVocalTrackPositionLayout(bool isBottomRb2)
        {
            if (!_v3VocalBandBuilt || _v3VocalBandRt == null)
            {
                return;
            }

            // PracticeHud lives inside MainHUDPaddingAdjuster (-200px top offset in Top mode, 0px in Bottom RB2 mode).
            // Top mode: -200 - 290 = y_topdown 490..766 (middle-aligned RB4 band); Top badge: -200 - 96 = y_topdown 296..328.
            // Bottom RB2 mode: 0 - 300 = y_topdown 300..576 (cleanly above flipped HUD at 700..1062); Top badge: y_topdown 54..86.
            _v3VocalBandRt.anchoredPosition = new Vector2(0f, isBottomRb2 ? -300f : -290f);
            if (_v3TopRightBadgeRt != null)
            {
                _v3TopRightBadgeRt.anchoredPosition = new Vector2(-28f, isBottomRb2 ? -54f : -96f);
            }
        }

        private void EnsureV3VocalPracticeBandBuilt()
        {
            if (_v3VocalBandBuilt && _v3VocalBandRt != null)
            {
                return;
            }

            var canvas = GetComponentInParent<Canvas>();
            FretShiftSdfMaterialCache.EnsureCanvasChannels(canvas);

            // Hide legacy top-left vertical practice HUD blocks so vocals strictly displays the RB4 3-column band
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child != null && child != _v3VocalBandRt && child != _v3TopRightBadgeRt)
                {
                    child.gameObject.SetActive(false);
                }
            }

            // Normalize PracticeHud root RectTransform to stretch full-screen so top-down pixel coordinates are exact
            var selfRt = (RectTransform) transform;
            selfRt.anchorMin = Vector2.zero;
            selfRt.anchorMax = Vector2.one;
            selfRt.pivot = new Vector2(0.5f, 0.5f);
            selfRt.anchoredPosition = Vector2.zero;
            selfRt.sizeDelta = Vector2.zero;

            // Top-Right Practice Studio loop pill
            var topBadge = MaterialLayout.CreateSdfPill(
                selfRt,
                "V3VocalPracticeTopBadge",
                NoirBandSurface,
                borderColor: MaterialTokens.WithAlpha(CoolStageTeal, 0.45f),
                borderThickness: 1.4f);
            _v3TopRightBadgeRt = topBadge.rectTransform;
            _v3TopRightBadgeRt.anchorMin = new Vector2(1f, 1f);
            _v3TopRightBadgeRt.anchorMax = new Vector2(1f, 1f);
            _v3TopRightBadgeRt.pivot = new Vector2(1f, 1f);
            _v3TopRightBadgeRt.anchoredPosition = new Vector2(-28f, -96f);
            _v3TopRightBadgeRt.sizeDelta = new Vector2(308f, 32f);
            _v3TopRightBadgeTxt = MaterialLayout.CreateDisplayText(
                _v3TopRightBadgeRt,
                "PRACTICE STUDIO · LOOP 1",
                12.5f,
                CoolStageTeal,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.Stretch(_v3TopRightBadgeTxt.rectTransform, 12f, 2f, 12f, 2f);

            // Middle-Aligned 3-Column Horizontal Practice Band (1648 x 276)
            var bandSdf = MaterialLayout.CreateSdfSurface(
                selfRt,
                "V3Rb4VocalPracticeBand",
                NoirBandSurface,
                radius: 26f,
                borderColor: NoirBorder,
                borderThickness: 1.5f,
                shadowSoftness: 24f,
                shadowOffsetY: -8f,
                shadowAlpha: 0.58f,
                raycastTarget: true);
            _v3VocalBandRt = bandSdf.rectTransform;
            _v3VocalBandRt.anchorMin = new Vector2(0.5f, 1f);
            _v3VocalBandRt.anchorMax = new Vector2(0.5f, 1f);
            _v3VocalBandRt.pivot = new Vector2(0.5f, 1f);
            _v3VocalBandRt.anchoredPosition = new Vector2(0f, -290f);
            _v3VocalBandRt.sizeDelta = new Vector2(1648f, 276f);
            MaterialLayout.AddHLayout(
                _v3VocalBandRt,
                spacing: 20f,
                padding: new RectOffset(24, 24, 20, 20),
                align: TextAnchor.MiddleLeft,
                expandWidth: false,
                expandHeight: true);

            BuildLeftColumn(_v3VocalBandRt);
            BuildCenterColumn(_v3VocalBandRt);
            BuildRightColumn(_v3VocalBandRt);

            _v3VocalBandBuilt = true;
        }

        private void BuildLeftColumn(RectTransform parent)
        {
            var col = MaterialLayout.CreateChild(parent, "LeftColumn_GuideAndIsolation");
            MaterialLayout.SetLayout(col, width: 416f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(col, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            // Card 1: GUIDE PITCH
            var guideCard = MaterialLayout.CreateSdfSurface(col, "GuidePitchCard", NoirSubcardSurface, radius: 18f, borderColor: NoirBorder, borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(guideCard, height: 118f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(guideCard, spacing: 10f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var gHead = MaterialLayout.CreateChild(guideCard, "Head");
            MaterialLayout.SetLayout(gHead, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(gHead, align: TextAnchor.MiddleLeft);
            var gLbl = MaterialLayout.CreateDisplayText(gHead, "GUIDE PITCH", 13f, MutedEyebrow, FontWeight.Heavy);
            MaterialLayout.SetLayout(gLbl, height: 20f, flexW: 1f, flexH: 0f);
            var gHint = MaterialLayout.CreateDisplayText(gHead, "O · CYCLE", 12f, WarmStudioGold, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(gHint, height: 20f, flexW: 0f, flexH: 0f);

            _v3GuidePillsHost = MaterialLayout.CreateChild(guideCard, "GuidePillsRow");
            MaterialLayout.SetLayout(_v3GuidePillsHost, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_v3GuidePillsHost, spacing: 6f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            // Card 2: VIEW TRACK (Individual Harmony Isolation)
            var viewCard = MaterialLayout.CreateSdfSurface(col, "ViewTrackCard", NoirSubcardSurface, radius: 18f, borderColor: NoirBorder, borderThickness: 1f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(viewCard, height: 104f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(viewCard, spacing: 8f, padding: new RectOffset(18, 18, 12, 12), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            MaterialLayout.MakeInteractive(viewCard, () => _practiceManager?.CycleViewTrackIsolation(1));

            var vHead = MaterialLayout.CreateChild(viewCard, "Head");
            MaterialLayout.SetLayout(vHead, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(vHead, align: TextAnchor.MiddleLeft);
            var vLbl = MaterialLayout.CreateDisplayText(vHead, "VIEW TRACK", 13f, MutedEyebrow, FontWeight.Heavy);
            MaterialLayout.SetLayout(vLbl, height: 20f, flexW: 1f, flexH: 0f);
            var vHint = MaterialLayout.CreateDisplayText(vHead, "B · ISOLATE", 12f, CoolStageTeal, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(vHint, height: 20f, flexW: 0f, flexH: 0f);

            _v3ViewTrackPillBg = MaterialLayout.CreateSdfSurface(
                viewCard,
                "ViewTrackSelectorPill",
                NoirPillIdle,
                radius: 13f,
                borderColor: MaterialTokens.WithAlpha(CoolStageTeal, 0.45f),
                borderThickness: 1.4f,
                raycastTarget: false);
            MaterialLayout.SetLayout(_v3ViewTrackPillBg, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_v3ViewTrackPillBg, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);

            _v3ViewTrackLabelTxt = MaterialLayout.CreateDisplayText(
                _v3ViewTrackPillBg.rectTransform,
                "<  Lead & Harmonies  >",
                16f,
                WarmAlabaster,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.SetLayout(_v3ViewTrackLabelTxt, height: 28f, flexW: 1f, flexH: 0f);
        }

        private void BuildCenterColumn(RectTransform parent)
        {
            var col = MaterialLayout.CreateSdfSurface(parent, "CenterColumn_SectionLoopRange", NoirSubcardSurface, radius: 20f, borderColor: NoirBorder, borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(col, width: 736f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(col, spacing: 11f, padding: new RectOffset(22, 22, 16, 16), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var topRow = MaterialLayout.CreateChild(col, "HeaderRow");
            MaterialLayout.SetLayout(topRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topRow, align: TextAnchor.MiddleLeft);
            var eye = MaterialLayout.CreateDisplayText(topRow, "SECTION LOOP RANGE", 13f, MutedEyebrow, FontWeight.Heavy);
            MaterialLayout.SetLayout(eye, height: 20f, flexW: 1f, flexH: 0f);
            _v3LoopBadgeTxt = MaterialLayout.CreateDisplayText(topRow, "LOOP 1", 13f, CoolStageTeal, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_v3LoopBadgeTxt, height: 20f, flexW: 0f, flexH: 0f);

            _v3SectionRangeTitleTxt = MaterialLayout.CreateDisplayText(
                col,
                "SECTION 1",
                25f,
                WarmAlabaster,
                FontWeight.Heavy,
                TextAlignmentOptions.MidlineLeft);
            MaterialLayout.SetLayout(_v3SectionRangeTitleTxt, height: 34f, flexW: 1f, flexH: 0f);

            _v3CurrentSectionSubTxt = MaterialLayout.CreateText(
                col,
                "Now Singing: Section 1",
                13.5f,
                CoolStageTeal,
                FontWeight.Bold,
                TextAlignmentOptions.MidlineLeft);
            MaterialLayout.SetLayout(_v3CurrentSectionSubTxt, height: 20f, flexW: 1f, flexH: 0f);

            // Visual Multi-Section Loop Timeline Strip
            _v3TimelineStripHost = MaterialLayout.CreateChild(col, "VisualLoopTimelineStrip");
            MaterialLayout.SetLayout(_v3TimelineStripHost, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_v3TimelineStripHost, spacing: 6f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            for (int i = 0; i < MAX_TIMELINE_SEGMENTS; i++)
            {
                var segBg = MaterialLayout.CreateSdfSurface(
                    _v3TimelineStripHost,
                    $"LoopSeg_{i}",
                    NoirPillIdle,
                    radius: 10f,
                    borderColor: NoirBorder,
                    borderThickness: 1f,
                    raycastTarget: true);
                MaterialLayout.SetLayout(segBg, width: 40f, flexW: 1f, flexH: 1f);

                var fillSdf = MaterialLayout.CreateSdfSurface(
                    segBg.rectTransform,
                    "PlayheadFill",
                    MaterialTokens.WithAlpha(CoolStageTeal, 0.35f),
                    radius: 9f,
                    raycastTarget: false);
                var fillRt = fillSdf.rectTransform;
                fillRt.anchorMin = new Vector2(0f, 0f);
                fillRt.anchorMax = new Vector2(0f, 1f);
                fillRt.pivot = new Vector2(0f, 0.5f);
                fillRt.anchoredPosition = Vector2.zero;
                fillRt.sizeDelta = Vector2.zero;

                var tagTxt = MaterialLayout.CreateDisplayText(
                    segBg.rectTransform,
                    string.Empty,
                    11.5f,
                    WarmAlabaster,
                    FontWeight.Heavy,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.Stretch(tagTxt.rectTransform, 4f, 2f, 4f, 2f);

                int slotIdx = i;
                MaterialLayout.MakeInteractive(segBg.rectTransform, () => OnTimelineSegmentClicked(slotIdx));

                _v3TimelineSegBgs[i] = segBg;
                _v3TimelineFillRts[i] = fillRt;
                _v3TimelineTagTxts[i] = tagTxt;
            }

            MaterialLayout.CreateSpacer(col, flexH: true);

            // Inline Controls Row: Set A / B | < Speed 100% > | Restart | Sections
            var ctrlRow = MaterialLayout.CreateChild(col, "ControlsRow");
            MaterialLayout.SetLayout(ctrlRow, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctrlRow, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            _v3SetAbBtnBg = MaterialLayout.CreateSdfSurface(
                ctrlRow,
                "SetAbBtn",
                NoirPillIdle,
                radius: 12f,
                borderColor: MaterialTokens.WithAlpha(WarmStudioGold, 0.50f),
                borderThickness: 1.4f,
                raycastTarget: true);
            MaterialLayout.SetLayout(_v3SetAbBtnBg, width: 150f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_v3SetAbBtnBg, align: TextAnchor.MiddleCenter);
            _v3SetAbBtnTxt = MaterialLayout.CreateDisplayText(_v3SetAbBtnBg.rectTransform, "Y · SET A / B", 13.5f, WarmStudioGold, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.Stretch(_v3SetAbBtnTxt.rectTransform);
            MaterialLayout.MakeInteractive(_v3SetAbBtnBg.rectTransform, () => _practiceManager?.ToggleLiveSetAbRange());

            var spdBtn = MaterialLayout.CreateSdfSurface(ctrlRow, "SpeedBtn", NoirPillIdle, radius: 12f, borderColor: NoirBorder, borderThickness: 1f, raycastTarget: true);
            MaterialLayout.SetLayout(spdBtn, width: 170f, flexW: 1.15f, flexH: 1f);
            MaterialLayout.AddHLayout(spdBtn, align: TextAnchor.MiddleCenter);
            _v3SpeedBtnTxt = MaterialLayout.CreateDisplayText(spdBtn.rectTransform, "< SPEED 100% >", 13.5f, WarmAlabaster, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.Stretch(_v3SpeedBtnTxt.rectTransform);
            MaterialLayout.MakeInteractive(spdBtn.rectTransform, () =>
            {
                if (GameManager == null || GameManager.Paused) return;
                float next = GameManager.SongSpeed + 0.05f;
                if (next > 1.02f) next = 0.60f;
                GameManager.AdjustSongSpeedInPlace(next - GameManager.SongSpeed);
                ResetStats();
            });

            var restartBtn = MaterialLayout.CreateSdfSurface(ctrlRow, "RestartBtn", NoirPillIdle, radius: 12f, borderColor: NoirBorder, borderThickness: 1f, raycastTarget: true);
            MaterialLayout.SetLayout(restartBtn, width: 120f, flexW: 0.85f, flexH: 1f);
            MaterialLayout.AddHLayout(restartBtn, align: TextAnchor.MiddleCenter);
            var restartTxt = MaterialLayout.CreateDisplayText(restartBtn.rectTransform, "RESTART", 13.5f, WarmAlabaster, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.Stretch(restartTxt.rectTransform);
            MaterialLayout.MakeInteractive(restartBtn.rectTransform, () => _practiceManager?.ResetPractice());

            var secBtn = MaterialLayout.CreateSdfSurface(ctrlRow, "SectionsBtn", NoirPillIdle, radius: 12f, borderColor: NoirBorder, borderThickness: 1f, raycastTarget: true);
            MaterialLayout.SetLayout(secBtn, width: 126f, flexW: 0.90f, flexH: 1f);
            MaterialLayout.AddHLayout(secBtn, align: TextAnchor.MiddleCenter);
            var secTxt = MaterialLayout.CreateDisplayText(secBtn.rectTransform, "SECTIONS", 13.5f, WarmAlabaster, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.Stretch(secTxt.rectTransform);
            MaterialLayout.MakeInteractive(secBtn.rectTransform, () => _practiceManager?.OpenSectionSelectorOverlay());
        }

        private void BuildRightColumn(RectTransform parent)
        {
            var col = MaterialLayout.CreateChild(parent, "RightColumn_StatsAndPhrases");
            MaterialLayout.SetLayout(col, width: 408f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(col, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            // Top Split: ACCURACY & BEST
            var topSplit = MaterialLayout.CreateChild(col, "AccuracyBestRow");
            MaterialLayout.SetLayout(topSplit, height: 112f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(topSplit, spacing: 14f, expandWidth: true, expandHeight: true);

            var accCard = MaterialLayout.CreateSdfSurface(topSplit, "AccuracyCard", NoirSubcardSurface, radius: 18f, borderColor: NoirBorder, borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(accCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(accCard, spacing: 4f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            var accLbl = MaterialLayout.CreateDisplayText(accCard, "ACCURACY", 12.5f, MutedEyebrow, FontWeight.Heavy);
            MaterialLayout.SetLayout(accLbl, height: 18f, flexW: 1f, flexH: 0f);
            _v3AccuracyValueTxt = MaterialLayout.CreateDisplayText(accCard, "0%", 34f, CoolStageTeal, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_v3AccuracyValueTxt, height: 42f, flexW: 1f, flexH: 0f);

            var bestCard = MaterialLayout.CreateSdfSurface(topSplit, "BestCard", NoirSubcardSurface, radius: 18f, borderColor: NoirBorder, borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(bestCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(bestCard, spacing: 4f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            var bestLbl = MaterialLayout.CreateDisplayText(bestCard, "BEST", 12.5f, MutedEyebrow, FontWeight.Heavy);
            MaterialLayout.SetLayout(bestLbl, height: 18f, flexW: 1f, flexH: 0f);
            _v3BestValueTxt = MaterialLayout.CreateDisplayText(bestCard, "0%", 34f, WarmStudioGold, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_v3BestValueTxt, height: 42f, flexW: 1f, flexH: 0f);

            // Bottom Card: PHRASES HIT X / Y + Phrase Pips (STRICTLY "PHRASES HIT", NEVER "NOTES"!)
            var phrCard = MaterialLayout.CreateSdfSurface(col, "PhrasesHitCard", NoirSubcardSurface, radius: 18f, borderColor: NoirBorder, borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(phrCard, height: 110f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(phrCard, spacing: 12f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var phrTop = MaterialLayout.CreateChild(phrCard, "PhrTop");
            MaterialLayout.SetLayout(phrTop, height: 32f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(phrTop, align: TextAnchor.MiddleLeft);

            _v3PhrasesCounterLabelTxt = MaterialLayout.CreateDisplayText(phrTop, "PHRASES HIT", 13.5f, MutedEyebrow, FontWeight.Heavy);
            MaterialLayout.SetLayout(_v3PhrasesCounterLabelTxt, height: 22f, flexW: 1f, flexH: 0f);

            _v3PhrasesHitValueTxt = MaterialLayout.CreateDisplayText(phrTop, "0 / 0", 26f, WarmAlabaster, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_v3PhrasesHitValueTxt, height: 32f, flexW: 0f, flexH: 0f);

            var pipsRow = MaterialLayout.CreateChild(phrCard, "PhrasePipsRow");
            MaterialLayout.SetLayout(pipsRow, height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(pipsRow, spacing: 5f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            for (int i = 0; i < MAX_PHRASE_PIPS; i++)
            {
                var pip = MaterialLayout.CreateSdfSurface(
                    pipsRow,
                    $"Pip_{i}",
                    NoirPillIdle,
                    radius: 6f,
                    raycastTarget: false);
                MaterialLayout.SetLayout(pip, width: 16f, flexW: 1f, flexH: 1f);
                _v3PhrasePips[i] = pip;
            }
        }

        private void OnTimelineSegmentClicked(int slotIdx)
        {
            if (_practiceManager == null || slotIdx < 0 || slotIdx >= _v3VisibleTimelineSegCount)
            {
                return;
            }

            int chartIdx = _v3TimelineChartIndices[slotIdx];
            bool shiftExtend = UnityEngine.InputSystem.Keyboard.current != null &&
                               (UnityEngine.InputSystem.Keyboard.current.leftShiftKey.isPressed ||
                                UnityEngine.InputSystem.Keyboard.current.rightShiftKey.isPressed);
            if (_practiceManager.IsPickingLiveEndSection || shiftExtend)
            {
                _practiceManager.SetSectionRangeByIndices(_practiceManager.PendingLiveStartSectionIndex, chartIdx);
            }
            else
            {
                _practiceManager.SetSectionRangeByIndices(chartIdx, chartIdx);
            }
        }

        public void RefreshVocalControlsState()
        {
            if (!_isVocalPracticeMode)
            {
                return;
            }

            EnsureV3VocalPracticeBandBuilt();

            // 1. Rebuild / refresh Guide Pitch pills
            var guide = _practiceManager != null ? _practiceManager.GuidePitch : null;
            if (guide != null && _v3GuidePillsHost != null)
            {
                if (_v3GuidePills.Count != guide.Options.Count)
                {
                    _v3GuidePills.Clear();
                    _v3GuidePillsHost.DestroyChildren();
                    for (int i = 0; i < guide.Options.Count; i++)
                    {
                        var opt = guide.Options[i];
                        var pill = MaterialLayout.CreateSdfSurface(
                            _v3GuidePillsHost,
                            $"GP_{opt.Label}",
                            NoirPillIdle,
                            radius: 12f,
                            borderColor: NoirBorder,
                            borderThickness: 1f,
                            raycastTarget: true);
                        MaterialLayout.SetLayout(pill, width: 42f, flexW: 1f, flexH: 1f);
                        MaterialLayout.AddHLayout(pill, align: TextAnchor.MiddleCenter);
                        var txt = MaterialLayout.CreateDisplayText(
                            pill.rectTransform,
                            opt.Label,
                            13f,
                            WarmAlabaster,
                            FontWeight.Heavy,
                            TextAlignmentOptions.Center,
                            allowOverflow: true);
                        MaterialLayout.Stretch(txt.rectTransform, 4f, 0f, 4f, 0f);
                        int captured = i;
                        MaterialLayout.MakeInteractive(pill.rectTransform, () => _practiceManager?.SelectGuidePitchOption(captured));
                        _v3GuidePills.Add((pill, txt));
                    }
                }

                for (int i = 0; i < _v3GuidePills.Count && i < guide.Options.Count; i++)
                {
                    var opt = guide.Options[i];
                    bool active = i == guide.SelectedOptionIndex;
                    var (bg, txt) = _v3GuidePills[i];
                    if (active && opt.Kind != GuidePitchSelectionKind.Off)
                    {
                        bg.color = opt.AccentColor;
                        bg.BorderColor = opt.AccentColor;
                        txt.color = DarkInk;
                    }
                    else if (active)
                    {
                        bg.color = WarmAlabaster;
                        bg.BorderColor = WarmAlabaster;
                        txt.color = DarkInk;
                    }
                    else
                    {
                        bg.color = NoirPillIdle;
                        bg.BorderColor = NoirBorder;
                        txt.color = MutedEyebrow;
                    }
                }
            }

            // 2. Refresh View Track isolation selector
            if (_practiceManager != null && _v3ViewTrackLabelTxt != null && _v3ViewTrackPillBg != null)
            {
                var opts = _practiceManager.ViewTrackOptions;
                int sel = Mathf.Clamp(_practiceManager.SelectedViewTrackOptionIndex, 0, Math.Max(0, opts.Count - 1));
                Color accent = opts.Count > 0 ? opts[sel].AccentColor : CoolStageTeal;
                string label = opts.Count > 0 ? opts[sel].Label : "Lead Vocal";
                _v3ViewTrackLabelTxt.text = opts.Count > 1 ? $"<  {label}  >" : label;
                _v3ViewTrackLabelTxt.color = accent;
                _v3ViewTrackPillBg.BorderColor = MaterialTokens.WithAlpha(accent, 0.65f);
            }

            // 3. Refresh Multi-Section Range Title & Set A/B button state
            RefreshVocalTimelineWindow();
        }

        private void RefreshVocalTimelineWindow()
        {
            if (!_v3VocalBandBuilt || _practiceManager == null)
            {
                return;
            }

            var allSections = _practiceManager.AllChartSections;
            if (allSections == null || allSections.Count == 0)
            {
                _v3SectionRangeTitleTxt.text = _sectionNames != null && _sectionNames.Length > 0
                    ? _sectionNames[0].ToUpperInvariant()
                    : "FULL SONG";
                return;
            }

            int lo = Mathf.Clamp(Math.Min(_practiceManager.PendingLiveStartSectionIndex, _practiceManager.PendingLiveEndSectionIndex), 0, allSections.Count - 1);
            int hi = Mathf.Clamp(Math.Max(_practiceManager.PendingLiveStartSectionIndex, _practiceManager.PendingLiveEndSectionIndex), lo, allSections.Count - 1);

            string startName = PracticeSectionHelper.ParseSectionName(allSections[lo].Name).ToUpperInvariant();
            string endName = PracticeSectionHelper.ParseSectionName(allSections[hi].Name).ToUpperInvariant();
            string rangeDisplay = lo == hi ? startName : $"{startName} -> {endName}";
            _v3SectionRangeTitleTxt.text = rangeDisplay;

            bool pickingB = _practiceManager.IsPickingLiveEndSection;
            _v3SetAbBtnBg.color = pickingB ? WarmStudioGold : NoirPillIdle;
            _v3SetAbBtnTxt.color = pickingB ? DarkInk : WarmStudioGold;
            _v3SetAbBtnTxt.text = pickingB ? "Y · LOCK END B" : "Y · SET A / B";

            int winCount = Math.Min(MAX_TIMELINE_SEGMENTS, allSections.Count);
            int centerIdx = (lo + hi) / 2;
            int winStart = Mathf.Clamp(centerIdx - (winCount / 2), 0, Math.Max(0, allSections.Count - winCount));
            _v3VisibleTimelineSegCount = winCount;

            for (int i = 0; i < MAX_TIMELINE_SEGMENTS; i++)
            {
                bool visible = i < winCount;
                _v3TimelineSegBgs[i].gameObject.SetActive(visible);
                if (!visible) continue;

                int chartIdx = winStart + i;
                _v3TimelineChartIndices[i] = chartIdx;
                bool inRange = chartIdx >= lo && chartIdx <= hi;

                _v3TimelineSegBgs[i].color = inRange
                    ? MaterialTokens.Hex("#1E2838", 0.98f)
                    : NoirPillIdle;
                _v3TimelineSegBgs[i].BorderColor = inRange
                    ? (pickingB ? WarmStudioGold : CoolStageTeal)
                    : NoirBorder;
                _v3TimelineSegBgs[i].BorderThickness = inRange ? 1.6f : 1f;

                string shortTag = (chartIdx == lo && chartIdx == hi)
                    ? "A+B"
                    : (chartIdx == lo ? "A" : (chartIdx == hi ? "B" : PracticeSectionHelper.ParseSectionName(allSections[chartIdx].Name)));
                if (shortTag.Length > 9)
                {
                    shortTag = shortTag.Substring(0, 9);
                }

                _v3TimelineTagTxts[i].text = shortTag;
                _v3TimelineTagTxts[i].color = inRange ? WarmAlabaster : MutedEyebrow;
            }
        }

        private void Update()
        {
            if (GameManager.Players is null)
            {
                return;
            }

            int spdPct = Mathf.RoundToInt(GameManager.SongSpeed * 100f);
            if (_speedPercentText != null)
            {
                _speedPercentText.SetTextFormat("{0:0}%", GameManager.SongSpeed * 100f);
            }

            int notesHit = 0;
            int totalNotes = 0;
            foreach (var player in GameManager.Players)
            {
                notesHit += player.NotesHit;
                totalNotes += player.TotalNotes;
            }

            notesHit = Mathf.Max(0, notesHit - _offsetNotesHit);
            totalNotes = Mathf.Max(0, totalNotes - _offsetNotesPassed);

            _percentHit = totalNotes == 0 ? 0f : Mathf.Clamp01((float) notesHit / totalNotes);
            int accPct = Mathf.FloorToInt(_percentHit * 100f);

            if (_notesHitTotalText != null)
            {
                _notesHitTotalText.SetTextFormat("{0}/{1}", notesHit, totalNotes);
            }
            if (_percentHitText != null)
            {
                _percentHitText.SetTextFormat("{0}%", accPct);
            }

            while (_currentSectionIndex < _sections.Length && GameManager.SongTime >= _sections[_currentSectionIndex].TimeEnd)
            {
                _currentSectionIndex++;
                if (_currentSectionIndex < _sections.Length && _sectionText != null)
                {
                    _sectionText.text = _sectionNames[_currentSectionIndex];
                }
            }

            if (_isVocalPracticeMode && _v3VocalBandBuilt)
            {
                int bestPct = Mathf.FloorToInt(Mathf.Max(_bestPercentHit, _percentHit) * 100f);
                int loopNum = _practiceManager != null ? _practiceManager.LoopPassCount : 1;

                _v3SpeedBtnTxt.SetTextFormat("< SPEED {0}% >", spdPct);
                _v3AccuracyValueTxt.SetTextFormat("{0}%", accPct);
                _v3BestValueTxt.SetTextFormat("{0}%", bestPct);
                _v3PhrasesHitValueTxt.SetTextFormat("{0} / {1}", notesHit, totalNotes);
                _v3LoopBadgeTxt.SetTextFormat("LOOP {0}", loopNum);
                _v3TopRightBadgeTxt.SetTextFormat("PRACTICE STUDIO · LOOP {0}", loopNum);

                if (_sections.Length > 0)
                {
                    int clampedSec = Mathf.Clamp(_currentSectionIndex, 0, _sections.Length - 1);
                    _v3CurrentSectionSubTxt.text = _practiceManager != null && _practiceManager.IsPickingLiveEndSection
                        ? "Use Left / Right to extend End Section B, then press Y to lock"
                        : $"Now Singing: {_sectionNames[clampedSec]} ({spdPct}% Speed)";
                }

                // Update live playhead fills across visible timeline segments
                if (_practiceManager != null)
                {
                    var allSecs = _practiceManager.AllChartSections;
                    double songTime = GameManager.SongTime;
                    int lo = Math.Min(_practiceManager.SelectedStartSectionIndex, _practiceManager.SelectedEndSectionIndex);
                    int hi = Math.Max(_practiceManager.SelectedStartSectionIndex, _practiceManager.SelectedEndSectionIndex);

                    for (int i = 0; i < _v3VisibleTimelineSegCount; i++)
                    {
                        int cIdx = _v3TimelineChartIndices[i];
                        var segRt = _v3TimelineSegBgs[i].rectTransform;
                        float segW = Mathf.Max(0f, segRt.rect.width);
                        float fillRatio = 0f;
                        if (cIdx >= lo && cIdx <= hi && cIdx >= 0 && cIdx < allSecs.Count)
                        {
                            var s = allSecs[cIdx];
                            double dur = Math.Max(0.05, s.TimeEnd - s.Time);
                            fillRatio = Mathf.Clamp01((float) ((songTime - s.Time) / dur));
                        }
                        _v3TimelineFillRts[i].sizeDelta = new Vector2(segW * fillRatio, 0f);
                    }
                }

                // Update 12 phrase pips
                int activePips = totalNotes > 0 ? Mathf.Clamp(totalNotes, 1, MAX_PHRASE_PIPS) : MAX_PHRASE_PIPS;
                for (int i = 0; i < MAX_PHRASE_PIPS; i++)
                {
                    bool show = i < activePips;
                    _v3PhrasePips[i].gameObject.SetActive(show);
                    if (!show) continue;

                    bool filled = totalNotes > 0 &&
                                  ((totalNotes <= MAX_PHRASE_PIPS && i < notesHit) ||
                                   (totalNotes > MAX_PHRASE_PIPS && ((i + 1f) / activePips) <= _percentHit + 0.001f));
                    _v3PhrasePips[i].color = filled ? CoolStageTeal : NoirPillIdle;
                }
            }
        }

        public void ResetPractice()
        {
            bool isWholeRun = _offsetNotesPassed == 0;
            if (isWholeRun && _percentHit > _bestPercentHit)
            {
                _bestPercentHit = _percentHit;
                if (_bestPercentText != null)
                {
                    _bestPercentText.SetTextFormat("{0}%", Mathf.FloorToInt(_percentHit * 100));
                }
            }

            _offsetNotesHit = 0;
            _offsetNotesPassed = 0;
            _currentSectionIndex = 0;

            if (_sections.Length > 0 && _sectionText != null)
            {
                _sectionText.text = _sectionNames[_currentSectionIndex];
            }
        }

        public void ResetStats()
        {
            if (GameManager.Players != null)
            {
                _offsetNotesHit = 0;
                _offsetNotesPassed = 0;
                foreach (var player in GameManager.Players)
                {
                    _offsetNotesHit += player.NotesHit;
                    _offsetNotesPassed += player.NotesPassed;
                }
            }

            _percentHit = 0f;
            _bestPercentHit = 0f;
            if (_bestPercentText != null)
            {
                _bestPercentText.text = "0%";
            }
        }

        public void SetSections(Section[] sections)
        {
            _sections = sections ?? Array.Empty<Section>();
            _sectionNames = new string[_sections.Length];
            for (int i = 0; i < _sections.Length; i++)
            {
                _sectionNames[i] = PracticeSectionHelper.ParseSectionName(_sections[i].Name);
            }
            _currentSectionIndex = 0;

            _percentHit = 0f;
            _bestPercentHit = 0f;
            _offsetNotesHit = 0;
            _offsetNotesPassed = 0;

            if (_bestPercentText != null)
            {
                _bestPercentText.text = "0%";
            }
            if (_sections.Length > 0 && _sectionText != null)
            {
                _sectionText.text = _sectionNames[_currentSectionIndex];
            }

            RefreshVocalControlsState();
        }

        public void SetGuidePitchPartText(string status, Color color)
        {
            if (_guidePitchPartText != null)
            {
                _guidePitchPartText.text = status;
                _guidePitchPartText.color = color;
            }

            RefreshVocalControlsState();
        }

        private void SetupGuidePitchButton()
        {
            if (_guidePitchButtonPrefab == null || _guidePitchButtonParent == null ||
                MenuData.Instance == null || !HasVocalsPlayer())
            {
                return;
            }

            var buttonObject = Instantiate(_guidePitchButtonPrefab, _guidePitchButtonParent);
            var button = buttonObject.GetComponent<HelpBarButton>();
            button.SetInfoFromSchemeEntry(new NavigationScheme.Entry(
                MenuAction.Orange, "Gameplay.Practice.GuidePitchToggle",
                () => GuidePitchToggleRequested?.Invoke()));

            var fitter = buttonObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            var rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
        }

        private bool HasVocalsPlayer()
        {
            if (GameManager.Players is null)
            {
                return false;
            }

            foreach (var player in GameManager.Players)
            {
                var instrument = player.Player.Profile.CurrentInstrument;
                if (instrument is Instrument.Vocals or Instrument.Harmony or Instrument.PartyVocals)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
