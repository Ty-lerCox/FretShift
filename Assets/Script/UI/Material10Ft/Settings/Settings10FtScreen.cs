#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Game;
using YARG.Helpers;
using YARG.Input;
using YARG.Input.Bindings;
using YARG.Menu;
using YARG.Menu.Filters;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;
using YARG.Menu.Settings;
using YARG.Player;
using YARG.Settings;
using YARG.Settings.Types;
using YARG.Song;
using YARG.Updates;

namespace YARG.UI.Material10Ft.Settings
{
    /// <summary>
    /// FretShift AAA UI v3 Unified 10-Foot Settings Suite (Screens V3-11A through V3-11G):
    /// Native 1920x1080 M3 Expressive shell rendering 100% of <see cref="SettingsManager.AllSettingsTabs"/>
    /// (~206 controls &amp; actions across all 11 native tabs) with Warm Alabaster (#F6F3EC) 10-foot
    /// inverted category focus, 4-step Visual Live Guitar Signal Chain (V3-11C), tactile M3 switches/sliders,
    /// zero-allocation pooled switches (&lt;15 ms), Global Search, and live Track / DMX / Preset previews.
    /// </summary>
    public sealed class Settings10FtScreen : MaterialScreenBase
    {
        private sealed class CategoryRailView
        {
            public int Index;
            public RectTransform Root = null!;
            public CanvasGroup Group = null!;
            public SdfRoundedImage Bg = null!;
            public Image? IconImg;
            public TextMeshProUGUI LabelTxt = null!;
            public TextMeshProUGUI CountTxt = null!;
        }

        private sealed class SubTabPillView
        {
            public RectTransform Root = null!;
            public SdfRoundedImage Bg = null!;
            public TextMeshProUGUI LabelTxt = null!;
        }

        private static readonly string[] CategoryIcons =
        {
            "av_timer",
            "folder_open",
            "graphic_eq",
            "tv",
            "palette",
            "wb_incandescent",
            "sports_esports",
            "memory",
        };

        protected override int SortingOrder => 130;
        protected override bool AllowsMusicPlayer => true;
        protected override bool SuppressHelpBar => true;
        protected override bool UseV3Native1080pCanvas => true;

        // Focus depth: 0 = Left 8-Category Rail, 1 = Right Interactive Setting Rows
        private int _focusDepth = 1;
        private int _categoryIndex;
        private int _subTabIndex;
        private int _focusedRowIndex;
        private bool _searchActive;
        private string _searchQuery = string.Empty;
        private double _lastSwitchMs;
        private int _lastRenderedCategoryIndex = -1;
        private int _lastRenderedSubTabIndex = -1;
        private bool _lastRenderedSearchActive;

        // Topbar
        private Image _stageGlowImg = null!;
        private TMP_InputField _searchInput = null!;
        private RectTransform _searchClearBtn = null!;
        private SdfRoundedImage _searchPillBg = null!;
        private SdfRoundedImage _statusChipBg = null!;
        private TextMeshProUGUI _statusChipTxt = null!;

        // Left 8-Category M3 Rail
        private readonly List<CategoryRailView> _categoryViews = new();

        // Right Stage Header & Toolbars
        private readonly List<SubTabPillView> _subTabPool = new();
        private TextMeshProUGUI _paneTitleTxt = null!;
        private TextMeshProUGUI _paneSubTxt = null!;
        private RectTransform _secBarRoot = null!;
        private RectTransform _subTabsHost = null!;
        private TextMeshProUGUI _depthBadgeTxt = null!;

        // Visual 4-Step Live Guitar Signal Chain Banner (V3-11C)
        private RectTransform _signalChainBar = null!;
        private TextMeshProUGUI _sigNode1Val = null!;
        private TextMeshProUGUI _sigNode2Val = null!;

        // Song Folders Toolbar (V3-11B)
        private RectTransform _songFoldersBar = null!;
        private TextMeshProUGUI _rescanAllLabel = null!;
        private TextMeshProUGUI _songScanStatsTxt = null!;

        // Presets Toolbar Mount (V3-11E)
        private RectTransform _presetsToolbarMount = null!;

        // Search Summary Bar
        private RectTransform _searchSummaryBar = null!;
        private TextMeshProUGUI _searchSummaryTxt = null!;

        // Scrollable Pooled Rows + Right Preview Host
        private ScrollRect _rowsScroll = null!;
        private SettingsRowPool _rowPool = null!;
        private readonly List<ISettingsRowWidget> _activeRows = new();
        private Settings10FtPreviewHost _previewHost = null!;
        private SettingsDropdownPopover _popover = null!;
        private Settings10FtPresetsController _presetsCtrl = null!;

        // Bottom Context Help Bar + Canonical 5-Fret Footer
        private TextMeshProUGUI _helpTxt = null!;
        private TextMeshProUGUI _helpDefTxt = null!;
        private FretFooterDock _footer = null!;

        private readonly List<SettingsCatalogEntry> _searchResults = new();
        private readonly Dictionary<string, int> _cachedFolderTrackCounts = new(StringComparer.OrdinalIgnoreCase);
        private int _cachedFolderCountsRevision = -1;
        private string _cachedFolderPathsKey = string.Empty;

        public int CurrentCategoryIndex => _categoryIndex;
        public int CurrentSubTabIndex => _subTabIndex;
        public int CurrentFocusDepth => _focusDepth;
        public bool IsSearchActive => _searchActive;
        public double LastSwitchMs => _lastSwitchMs;
        public IReadOnlyList<ISettingsRowWidget> ActiveRowWidgets => _activeRows;
        public Settings10FtPresetsController PresetsController => _presetsCtrl;
        public Settings10FtPreviewHost PreviewHost => _previewHost;

        protected override void OnBuildScreen(RectTransform host)
        {
            Settings10FtCatalog.EnsureBuilt();

            // 1. M3 Warm Obsidian Backdrop + subtle studio texture + warm radial ambient glow
            var bg = MaterialLayout.CreatePanel(host, "Backdrop", MaterialTokens.Surface, radius: 0, raycastTarget: true);
            MaterialLayout.Stretch(bg);

            var studioPhoto = V3AssetCache.GetQuickplayStudioBackdrop();
            if (studioPhoto != null)
            {
                var photoRt = MaterialLayout.CreateChild(host, "StudioBackdrop");
                MaterialLayout.Stretch(photoRt);
                var raw = photoRt.gameObject.AddComponent<RawImage>();
                raw.texture = studioPhoto;
                raw.color = new Color(1f, 1f, 1f, 0.16f);
                raw.raycastTarget = false;
            }

            var glowRt = MaterialLayout.CreateChild(host, "AmbientGlow");
            glowRt.anchorMin = new Vector2(0.42f, 0.36f);
            glowRt.anchorMax = new Vector2(1.12f, 1.15f);
            glowRt.offsetMin = Vector2.zero;
            glowRt.offsetMax = Vector2.zero;
            _stageGlowImg = glowRt.gameObject.AddComponent<Image>();
            _stageGlowImg.sprite = MaterialTokens.GetRadialGlowSprite();
            _stageGlowImg.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.12f);
            _stageGlowImg.raycastTarget = false;

            var frame = MaterialLayout.CreateChild(host, "Frame");
            MaterialLayout.Stretch(frame);
            MaterialLayout.AddVLayout(frame, spacing: 0f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            BuildTopbar(frame);
            BuildMainSplit(frame);
            BuildFooter(frame);

            _popover = new SettingsDropdownPopover(host);
            _presetsCtrl = new Settings10FtPresetsController(_presetsToolbarMount, _popover, OnPresetsStateChanged);

            _rowPool.Prewarm();
        }

        private void BuildTopbar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "Topbar");
            MaterialLayout.SetLayout(bar, height: 86f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(bar, spacing: 18f, padding: new RectOffset(60, 60, 14, 4), align: TextAnchor.MiddleLeft);

            // Circular Back Button
            var backBtn = MaterialLayout.CreateSdfPill(bar, "BackCircleBtn", MaterialTokens.SurfaceContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(backBtn, width: 48f, height: 48f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(backBtn, align: TextAnchor.MiddleCenter);
            if (MaterialLayout.CreateIcon(backBtn, "arrow_back", 22f, MaterialTokens.OnSurface) == null)
            {
                var arr = MaterialLayout.CreateDisplayText(backBtn, MaterialTokens.ArrowLeft(), 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(arr, width: 24f, height: 24f);
            }
            MaterialLayout.MakeInteractive(backBtn, CloseSettingsMenu);

            var titleCol = MaterialLayout.CreateChild(bar, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            var title = MaterialLayout.CreateDisplayText(titleCol, "Settings", 36f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(title, height: 40f, flexW: 0f, flexH: 0f);

            var sub = MaterialLayout.CreateText(titleCol, "Unified 10-Foot Living Room Configuration · Saved Immediately", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(sub, height: 20f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            // Right Live Status Pill
            _statusChipBg = MaterialLayout.CreateSdfPill(bar, "StatusChip", MaterialTokens.TertiaryContainer);
            MaterialLayout.SetLayout(_statusChipBg, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_statusChipBg, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            _statusChipTxt = MaterialLayout.CreateText(_statusChipBg.rectTransform, "Auto-Saved", 13.5f, MaterialTokens.StageSage, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_statusChipTxt, height: 20f, flexW: 0f, flexH: 0f);

            // Interactive Global Search Pill (Blue Fret)
            _searchPillBg = MaterialLayout.CreateSdfPill(bar, "GlobalSearchPill", MaterialTokens.SurfaceContainerLow, raycastTarget: true);
            MaterialLayout.SetLayout(_searchPillBg, width: 410f, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_searchPillBg, spacing: 10f, padding: new RectOffset(18, 12, 0, 0), align: TextAnchor.MiddleLeft);

            if (MaterialLayout.CreateIcon(_searchPillBg.rectTransform, "search", 20f, MaterialTokens.OnSurfaceVariant) == null)
            {
                MaterialLayout.CreateFretPromptBadge(_searchPillBg.rectTransform, FretPromptKind.Blue, size: 22f);
            }

            var inputBox = MaterialLayout.CreateChild(_searchPillBg.rectTransform, "SearchInputHost");
            MaterialLayout.SetLayout(inputBox, flexW: 1f, flexH: 1f);
            _searchInput = TextChipRowWidget.CreateInlineInputField(inputBox, "Search all 206 settings...", fontSize: 15f);
            _searchInput.onValueChanged.AddListener(OnSearchInputChanged);

            _searchClearBtn = MaterialLayout.CreateSdfPill(_searchPillBg.rectTransform, "SearchClearBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_searchClearBtn, width: 28f, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_searchClearBtn, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var xTxt = MaterialLayout.CreateText(_searchClearBtn, "x", 14f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(xTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(_searchClearBtn, ClearSearch);
            _searchClearBtn.gameObject.SetActive(false);
        }

        private void BuildMainSplit(RectTransform parent)
        {
            var main = MaterialLayout.CreateChild(parent, "MainSplit");
            MaterialLayout.SetLayout(main, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(main, spacing: 30f, padding: new RectOffset(60, 60, 12, 12), align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            // 1. Left 8-Category M3 Expressive Navigation Rail (352px)
            var rail = MaterialLayout.CreateChild(main, "CategoryRail");
            MaterialLayout.SetLayout(rail, width: 352f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(rail, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            var cats = Settings10FtCatalog.Categories;
            for (int i = 0; i < cats.Count; i++)
            {
                int idx = i;
                var cat = cats[i];
                var itemSdf = MaterialLayout.CreateSdfSurface(
                    rail,
                    $"Cat_{cat.Id}",
                    Color.clear,
                    radius: 24f,
                    raycastTarget: true);
                MaterialLayout.SetLayout(itemSdf, flexW: 1f, flexH: 1f, minH: 58f);
                var group = itemSdf.gameObject.AddComponent<CanvasGroup>();

                MaterialLayout.AddHLayout(itemSdf, spacing: 14f, padding: new RectOffset(20, 18, 0, 0), align: TextAnchor.MiddleLeft);

                string iconKey = i < CategoryIcons.Length ? CategoryIcons[i] : "settings";
                var iconImg = MaterialLayout.CreateIcon(itemSdf.rectTransform, iconKey, 23f, MaterialTokens.OnSurfaceVariant);

                var lbl = MaterialLayout.CreateText(itemSdf.rectTransform, cat.Label, 17.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: false);
                MaterialLayout.SetLayout(lbl, height: 26f, flexW: 1f, flexH: 0f);

                var cnt = MaterialLayout.CreateText(itemSdf.rectTransform, cat.SubTabs.Count.ToString(), 13f, MaterialTokens.OnSurfaceMuted, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(cnt, width: 22f, height: 22f, flexW: 0f, flexH: 0f);

                MaterialLayout.MakeInteractive(itemSdf.rectTransform, () =>
                {
                    if (_searchActive)
                    {
                        ClearSearch();
                    }
                    SelectCategory(idx, subTabIndex: 0, enterRows: true);
                });

                _categoryViews.Add(new CategoryRailView
                {
                    Index = idx,
                    Root = itemSdf.rectTransform,
                    Group = group,
                    Bg = itemSdf,
                    IconImg = iconImg,
                    LabelTxt = lbl,
                    CountTxt = cnt,
                });
            }

            // 2. Right Sculpted M3 Interactive Stage (36px radius, SurfaceContainerLow)
            var stage = MaterialLayout.CreateSdfSurface(
                main,
                "RightStage",
                MaterialTokens.SurfaceContainerLow,
                radius: 36f,
                shadowSoftness: 28f,
                shadowOffsetY: -12f,
                shadowAlpha: 0.44f).rectTransform;
            MaterialLayout.SetLayout(stage, flexW: 1f, flexH: 1f, minW: 0f);
            MaterialLayout.AddVLayout(stage, spacing: 12f, padding: new RectOffset(30, 30, 22, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 2a. Pane Headline + Sub-Tab Connected Bar
            var paneHead = MaterialLayout.CreateChild(stage, "PaneHeaderRow");
            MaterialLayout.SetLayout(paneHead, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(paneHead, spacing: 14f, align: TextAnchor.MiddleLeft);

            _paneTitleTxt = MaterialLayout.CreateDisplayText(paneHead, "Calibration & General", 30f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_paneTitleTxt, height: 38f, flexW: 0f, flexH: 0f);

            _paneSubTxt = MaterialLayout.CreateText(paneHead, string.Empty, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_paneSubTxt, height: 22f, flexW: 1f, flexH: 0f);

            _depthBadgeTxt = MaterialLayout.CreateText(paneHead, "Editing Settings · Red Fret Categories", 13f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_depthBadgeTxt, height: 20f, flexW: 0f, flexH: 0f);

            // Sub-Tab Pill Bar
            _secBarRoot = MaterialLayout.CreateChild(stage, "SubSectionBar");
            MaterialLayout.SetLayout(_secBarRoot, height: 40f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_secBarRoot, spacing: 10f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateFretPromptBadge(_secBarRoot, FretPromptKind.Orange, size: 24f);

            _subTabsHost = MaterialLayout.CreateChild(_secBarRoot, "SubTabsHost");
            MaterialLayout.SetLayout(_subTabsHost, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_subTabsHost, spacing: 6f, align: TextAnchor.MiddleLeft);

            for (int i = 0; i < 8; i++)
            {
                int slot = i;
                var pillSdf = MaterialLayout.CreateSdfPill(_subTabsHost, $"SubTabPill_{i}", MaterialTokens.SurfaceContainer, raycastTarget: true);
                MaterialLayout.SetLayout(pillSdf, height: 36f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(pillSdf, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
                var pTxt = MaterialLayout.CreateText(pillSdf.rectTransform, string.Empty, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(pTxt, height: 22f, flexW: 0f, flexH: 0f);
                MaterialLayout.MakeInteractive(pillSdf.rectTransform, () => SelectSubTab(slot));
                pillSdf.gameObject.SetActive(false);

                _subTabPool.Add(new SubTabPillView
                {
                    Root = pillSdf.rectTransform,
                    Bg = pillSdf,
                    LabelTxt = pTxt,
                });
            }

            // 2b. Visual 4-Step Live Guitar Signal Chain (V3-11C Sound & Real Guitar)
            BuildSignalChainBanner(stage);

            // 2c. Song Folders Action Toolbar (V3-11B)
            BuildSongFoldersToolbar(stage);

            // 2d. Presets Toolbar Mount Point (V3-11E)
            _presetsToolbarMount = MaterialLayout.CreateChild(stage, "PresetsToolbarMount");
            MaterialLayout.SetLayout(_presetsToolbarMount, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_presetsToolbarMount, expandWidth: true, expandHeight: false);

            // 2e. Global Search Summary Bar
            _searchSummaryBar = MaterialLayout.CreateSdfSurface(stage, "SearchSummaryBar", MaterialTokens.PrimaryContainer, radius: 18f).rectTransform;
            MaterialLayout.SetLayout(_searchSummaryBar, height: 46f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_searchSummaryBar, spacing: 12f, padding: new RectOffset(18, 14, 0, 0), align: TextAnchor.MiddleLeft);
            _searchSummaryTxt = MaterialLayout.CreateText(_searchSummaryBar, "Global Search", 15f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_searchSummaryTxt, height: 24f, flexW: 1f, flexH: 0f);
            var exitSearchBtn = MaterialLayout.CreateSdfPill(_searchSummaryBar, "ExitSearchBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(exitSearchBtn, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(exitSearchBtn, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var esTxt = MaterialLayout.CreateText(exitSearchBtn, "Clear Search", 13f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(esTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(exitSearchBtn, ClearSearch);
            _searchSummaryBar.gameObject.SetActive(false);

            // 2f. Middle Split: Pooled Rows ScrollRect + Optional Right Preview Card
            var bodySplit = MaterialLayout.CreateChild(stage, "StageBodySplit");
            MaterialLayout.SetLayout(bodySplit, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(bodySplit, spacing: 20f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            var rowsShell = MaterialLayout.CreateChild(bodySplit, "RowsShell");
            MaterialLayout.SetLayout(rowsShell, flexW: 1f, flexH: 1f, minW: 0f, minH: 0f);
            MaterialLayout.AddHLayout(rowsShell, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            _rowsScroll = MaterialLayout.CreateVerticalScrollView(rowsShell, "SettingsRowsScroll", spacing: 10f, padding: new RectOffset(2, 8, 2, 8));
            AttachVerticalScrollbar(rowsShell, _rowsScroll);
            _rowPool = new SettingsRowPool(_rowsScroll.content);

            _previewHost = new Settings10FtPreviewHost(bodySplit);

            // 2g. Pinned Bottom Context Help & Reset Bar
            var helpBar = MaterialLayout.CreateSdfSurface(stage, "ContextHelpBar", MaterialTokens.SurfaceContainer, radius: 18f).rectTransform;
            MaterialLayout.SetLayout(helpBar, height: 50f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(helpBar, spacing: 16f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);

            _helpTxt = MaterialLayout.CreateText(helpBar, string.Empty, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: false);
            MaterialLayout.SetLayout(_helpTxt, width: 0f, height: 24f, flexW: 1f, flexH: 0f, minW: 0f);

            var resetChip = MaterialLayout.CreateSdfPill(helpBar, "HelpResetChip", Color.clear, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(resetChip, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(resetChip, padding: new RectOffset(10, 4, 0, 0), align: TextAnchor.MiddleRight);
            _helpDefTxt = MaterialLayout.CreateText(resetChip, "Yellow Fret Reset", 13f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_helpDefTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(resetChip, OnFretYellow);
        }

        private void BuildSignalChainBanner(Transform parent)
        {
            _signalChainBar = MaterialLayout.CreateSdfSurface(parent, "SignalChainBanner", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(_signalChainBar, height: 92f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_signalChainBar, spacing: 12f, padding: new RectOffset(18, 18, 12, 12), align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _sigNode1Val = MountSignalNode(_signalChainBar, "1. Guitar Input", "ASIO / Rocksmith USB", "Low-latency capture", highlightGold: false);
            MountSignalArrow(_signalChainBar);
            _sigNode2Val = MountSignalNode(_signalChainBar, "2. Live Amp Tone", "Crunch · 0 ms", "Direct studio amp modeling", highlightGold: true);
            MountSignalArrow(_signalChainBar);
            MountSignalNode(_signalChainBar, "3. Pitch Transpose", "12.7 ms Low-Latency", "Real-time key shift DSP", highlightGold: false);
            MountSignalArrow(_signalChainBar);
            MountSignalNode(_signalChainBar, "4. Living Room Mix", "Stereo 48 kHz", "Zero clipping limiter", highlightGold: false);

            _signalChainBar.gameObject.SetActive(false);
        }

        private static TextMeshProUGUI MountSignalNode(RectTransform parent, string stepLbl, string defaultVal, string sub, bool highlightGold)
        {
            var node = MaterialLayout.CreateSdfSurface(
                parent,
                $"Sig_{stepLbl}",
                highlightGold ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh,
                radius: 18f).rectTransform;
            MaterialLayout.SetLayout(node, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(node, spacing: 2f, padding: new RectOffset(14, 14, 10, 10), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var k = MaterialLayout.CreateText(node, stepLbl, 11.5f, highlightGold ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(k, height: 15f, flexW: 1f, flexH: 0f);

            var v = MaterialLayout.CreateDisplayText(node, defaultVal, 17f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(v, height: 22f, flexW: 1f, flexH: 0f);

            var s = MaterialLayout.CreateText(node, sub, 12f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(s, height: 16f, flexW: 1f, flexH: 0f);

            return v;
        }

        private static void MountSignalArrow(RectTransform parent)
        {
            var wrap = MaterialLayout.CreateChild(parent, "SigArrow");
            MaterialLayout.SetLayout(wrap, width: 20f, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(wrap, align: TextAnchor.MiddleCenter);
            if (MaterialLayout.CreateIcon(wrap, "arrow_forward", 18f, MaterialTokens.Primary) == null)
            {
                var t = MaterialLayout.CreateDisplayText(wrap, MaterialTokens.ArrowRight(), 16f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(t, flexW: 1f, flexH: 1f);
            }
        }

        private void BuildSongFoldersToolbar(Transform parent)
        {
            _songFoldersBar = MaterialLayout.CreateChild(parent, "SongFoldersCrudBar");
            MaterialLayout.SetLayout(_songFoldersBar, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_songFoldersBar, spacing: 12f, align: TextAnchor.MiddleLeft);

            var addBtn = MaterialLayout.CreateSdfPill(_songFoldersBar, "AddFolderBtn", MaterialTokens.Primary, shadowSoftness: 14f, shadowOffsetY: -4f, shadowAlpha: 0.25f, shadowIsGoldGlow: true, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(addBtn, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(addBtn, padding: new RectOffset(22, 22, 0, 0), align: TextAnchor.MiddleCenter);
            var addTxt = MaterialLayout.CreateDisplayText(addBtn, "+ Add Song Folder", 17f, MaterialTokens.OnPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(addTxt, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(addBtn, AddSongFolderInteractive);

            var rescanBtn = MaterialLayout.CreateSdfPill(_songFoldersBar, "RescanAllBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(rescanBtn, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(rescanBtn, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleCenter);
            _rescanAllLabel = MaterialLayout.CreateText(rescanBtn, "Rescan All", 15.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_rescanAllLabel, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(rescanBtn, () => TriggerSongRefresh(quick: false));

            var quickBtn = MaterialLayout.CreateSdfPill(_songFoldersBar, "QuickRefreshBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(quickBtn, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(quickBtn, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleCenter);
            var qTxt = MaterialLayout.CreateText(quickBtn, "Quick Refresh", 15.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(qTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(quickBtn, () => TriggerSongRefresh(quick: true));

            MaterialLayout.CreateSpacer(_songFoldersBar, flexW: true);

            _songScanStatsTxt = MaterialLayout.CreateText(_songFoldersBar, "0 Tracks Indexed", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_songScanStatsTxt, height: 22f, flexW: 0f, flexH: 0f);

            _songFoldersBar.gameObject.SetActive(false);
        }

        private void BuildFooter(RectTransform parent)
        {
            _footer = new FretFooterDock(height: 56f, padX: 60);
            _footer.Mount(parent);
        }

        private static void AttachVerticalScrollbar(RectTransform parent, ScrollRect scroll)
        {
            var sbRt = MaterialLayout.CreateSdfPill(parent, "SettingsScrollbar", MaterialTokens.WithAlpha(MaterialTokens.OnSurface, 0.06f), raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(sbRt, width: 10f, flexW: 0f, flexH: 1f);

            var slideArea = MaterialLayout.CreateChild(sbRt, "SlidingArea");
            MaterialLayout.Stretch(slideArea, 1f, 4f, 1f, 4f);

            var handle = MaterialLayout.CreateSdfPill(slideArea, "Handle", MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.55f), raycastTarget: true).rectTransform;
            MaterialLayout.Stretch(handle);

            var sb = sbRt.gameObject.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handle;
            sb.targetGraphic = handle.GetComponent<Graphic>();
            sb.transition = Selectable.Transition.None;

            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.verticalScrollbarSpacing = 6f;
        }

        protected override void OnScreenOpened()
        {
            Settings10FtCatalog.EnsureBuilt();
            _lastRenderedCategoryIndex = -1;
            _lastRenderedSubTabIndex = -1;
            SongContainer.LibraryRefreshed += HandleLibraryRefreshed;
            UpdateService.StateChanged += HandleUpdateServiceStateChanged;
        }

        protected override void OnScreenClosed()
        {
            SongContainer.LibraryRefreshed -= HandleLibraryRefreshed;
            UpdateService.StateChanged -= HandleUpdateServiceStateChanged;
            _popover?.Close();
            _previewHost?.DeactivateTrackWorld();
        }

        private void HandleUpdateServiceStateChanged()
        {
            if (isActiveAndEnabled)
            {
                MarkDirty();
            }
        }

        private void HandleLibraryRefreshed()
        {
            if (isActiveAndEnabled)
            {
                MarkDirty();
            }
        }

        protected override void Update()
        {
            base.Update();

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                OnFretRed();
            }
        }

        protected override void RefreshScreen()
        {
            RebuildCurrentView(resetScroll: false);
        }

        public void OpenForNativeTab(string? nativeTabName)
        {
            Settings10FtCatalog.EnsureBuilt();
            var (catIdx, subIdx) = Settings10FtCatalog.ResolveNativeTab(nativeTabName);
            _searchActive = false;
            _searchQuery = string.Empty;
            if (_searchInput != null)
            {
                _searchInput.SetTextWithoutNotify(string.Empty);
                _searchClearBtn.gameObject.SetActive(false);
            }
            SelectCategory(catIdx, subIdx, enterRows: true);
        }

        public void SelectCategory(int categoryIndex, int subTabIndex = 0, bool enterRows = true)
        {
            var sw = Stopwatch.StartNew();
            var cats = Settings10FtCatalog.Categories;
            _categoryIndex = Mathf.Clamp(categoryIndex, 0, cats.Count - 1);
            var cat = cats[_categoryIndex];
            _subTabIndex = Mathf.Clamp(subTabIndex, 0, Math.Max(0, cat.SubTabs.Count - 1));
            _focusDepth = enterRows ? 1 : 0;
            _focusedRowIndex = 0;

            RebuildCurrentView(resetScroll: true);
            sw.Stop();
            _lastSwitchMs = sw.Elapsed.TotalMilliseconds;
        }

        public void SelectSubTab(int subTabIndex)
        {
            var sw = Stopwatch.StartNew();
            var cat = Settings10FtCatalog.Categories[_categoryIndex];
            _subTabIndex = Mathf.Clamp(subTabIndex, 0, Math.Max(0, cat.SubTabs.Count - 1));
            _focusDepth = 1;
            _focusedRowIndex = 0;

            RebuildCurrentView(resetScroll: true);
            sw.Stop();
            _lastSwitchMs = sw.Elapsed.TotalMilliseconds;
        }

        public void SetSearchQuery(string query)
        {
            _searchQuery = query ?? string.Empty;
            _searchActive = !string.IsNullOrWhiteSpace(_searchQuery);
            if (_searchInput != null)
            {
                _searchInput.SetTextWithoutNotify(_searchQuery);
            }
            _searchClearBtn.gameObject.SetActive(_searchActive);
            _searchPillBg.color = _searchActive ? MaterialTokens.SurfaceContainer : MaterialTokens.SurfaceContainerLow;
            _searchPillBg.SetBorder(_searchActive ? 2f : 0f, _searchActive ? MaterialTokens.Primary : Color.clear);

            _focusDepth = 1;
            _focusedRowIndex = 0;
            RebuildCurrentView(resetScroll: true);
        }

        public void ClearSearch()
        {
            SetSearchQuery(string.Empty);
        }

        public void NotifyExternalRefresh()
        {
            if (isActiveAndEnabled)
            {
                RebuildCurrentView(resetScroll: false);
            }
        }

        private void OnSearchInputChanged(string text)
        {
            SetSearchQuery(text);
        }

        private void OnPresetsStateChanged()
        {
            RebuildCurrentView(resetScroll: false);
        }

        private void RebuildCurrentView(bool resetScroll)
        {
            var cats = Settings10FtCatalog.Categories;
            var cat = cats[_categoryIndex];
            var sub = cat.SubTabs[_subTabIndex];

            // 1. Update Left Category Rail (Warm Alabaster #F6F3EC 10-foot inverted active pill!)
            bool hadPriorRender = _lastRenderedCategoryIndex >= 0;
            bool categorySwitched = hadPriorRender &&
                !MaterialMotion.ReducedMotion &&
                (_lastRenderedCategoryIndex != _categoryIndex || _lastRenderedSearchActive != _searchActive);
            bool subTabSwitched = hadPriorRender &&
                !MaterialMotion.ReducedMotion &&
                !_searchActive &&
                _lastRenderedCategoryIndex == _categoryIndex &&
                _lastRenderedSubTabIndex != _subTabIndex;
            _lastRenderedCategoryIndex = _categoryIndex;
            _lastRenderedSubTabIndex = _subTabIndex;
            _lastRenderedSearchActive = _searchActive;

            float catFadeDur = categorySwitched ? MaterialMotion.TabCrossfadeSeconds : 0f;
            float subFadeDur = subTabSwitched ? MaterialMotion.TabCrossfadeSeconds : 0f;

            _stageGlowImg.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.11f);
            for (int i = 0; i < _categoryViews.Count; i++)
            {
                var v = _categoryViews[i];
                bool seated = !_searchActive && i == _categoryIndex;
                if (seated)
                {
                    MaterialMotion.TweenSdfColor(v.Bg, MaterialTokens.FocusSurface, catFadeDur, Ease.OutQuad);
                    v.Bg.SetElevationShadow(22f, -8f, 0.48f);
                    v.Bg.SetBorder(_focusDepth == 0 ? 2.5f : 0f, _focusDepth == 0 ? MaterialTokens.Primary : Color.clear);
                    MaterialMotion.TweenGraphicColor(v.LabelTxt, MaterialTokens.OnFocusSurface, catFadeDur, Ease.OutQuad);
                    v.LabelTxt.fontWeight = FontWeight.Heavy;
                    MaterialMotion.TweenGraphicColor(v.CountTxt, MaterialTokens.OnFocusSubtext, catFadeDur, Ease.OutQuad);
                    if (v.IconImg != null) MaterialMotion.TweenGraphicColor(v.IconImg, MaterialTokens.OnPrimary, catFadeDur, Ease.OutQuad);
                    v.Group.alpha = 1f;
                    if (categorySwitched)
                    {
                        MaterialMotion.PulsePill(v.Root, peakScale: 1.035f);
                    }
                }
                else
                {
                    MaterialMotion.TweenSdfColor(v.Bg, Color.clear, catFadeDur, Ease.OutQuad);
                    v.Bg.ClearShadow();
                    v.Bg.SetBorder(0f, Color.clear);
                    MaterialMotion.TweenGraphicColor(v.LabelTxt, MaterialTokens.OnSurfaceVariant, catFadeDur, Ease.OutQuad);
                    v.LabelTxt.fontWeight = FontWeight.SemiBold;
                    MaterialMotion.TweenGraphicColor(v.CountTxt, MaterialTokens.OnSurfaceMuted, catFadeDur, Ease.OutQuad);
                    if (v.IconImg != null) MaterialMotion.TweenGraphicColor(v.IconImg, MaterialTokens.OnSurfaceVariant, catFadeDur, Ease.OutQuad);
                    v.Group.alpha = _focusDepth == 0 ? 0.92f : 0.78f;
                }
            }

            // Pane Headline
            _paneTitleTxt.text = _searchActive ? "Global Settings Search" : cat.Label;
            _paneSubTxt.text = _searchActive
                ? $"Searching across all {Settings10FtCatalog.AllEntries.Count} controls"
                : $"Section: {sub.Label}";

            // 2. Update Sub-Tab Pills
            if (_secBarRoot.gameObject.activeSelf != !_searchActive)
            {
                _secBarRoot.gameObject.SetActive(!_searchActive);
            }
            for (int i = 0; i < _subTabPool.Count; i++)
            {
                if (!_searchActive && i < cat.SubTabs.Count)
                {
                    var st = cat.SubTabs[i];
                    bool active = i == _subTabIndex;
                    _subTabPool[i].Root.gameObject.SetActive(true);
                    MaterialMotion.TweenSdfColor(_subTabPool[i].Bg, active ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainer, subFadeDur, Ease.OutQuad);
                    _subTabPool[i].Bg.SetBorder(active ? 1.5f : 0f, active ? MaterialTokens.PrimarySubtleRing : Color.clear);
                    _subTabPool[i].LabelTxt.text = st.Label;
                    MaterialMotion.TweenGraphicColor(_subTabPool[i].LabelTxt, active ? MaterialTokens.OnPrimaryContainer : MaterialTokens.OnSurfaceVariant, subFadeDur, Ease.OutQuad);
                    _subTabPool[i].LabelTxt.fontWeight = active ? FontWeight.Heavy : FontWeight.SemiBold;
                    if (subTabSwitched && active)
                    {
                        MaterialMotion.PulsePill(_subTabPool[i].Root);
                    }
                }
                else
                {
                    _subTabPool[i].Bg.DOKill();
                    _subTabPool[i].LabelTxt.DOKill();
                    _subTabPool[i].Root.DOKill();
                    _subTabPool[i].Root.localScale = Vector3.one;
                    _subTabPool[i].Root.gameObject.SetActive(false);
                }
            }

            _depthBadgeTxt.gameObject.SetActive(!_searchActive);
            if (!_searchActive)
            {
                _depthBadgeTxt.text = _focusDepth == 1 ? "Editing Rows · Red Fret Categories" : "Category Rail · Green Fret Edit";
            }

            // Show 4-Step Live Guitar Signal Chain Banner on Sound -> Output & ASIO / Input & Mic (V3-11C)
            bool showSignalChain = !_searchActive &&
                cat.Index == Settings10FtCatalog.CAT_SOUND &&
                (_subTabIndex == 0 || _subTabIndex == 2);
            if (_signalChainBar.gameObject.activeSelf != showSignalChain)
            {
                _signalChainBar.gameObject.SetActive(showSignalChain);
            }
            if (showSignalChain && SettingsManager.Settings != null)
            {
                _sigNode1Val.text = $"{SettingsManager.Settings.OutputMode.Value} / USB";
                _sigNode2Val.text = $"{SettingsManager.Settings.RealGuitarMonitorTone.Value} · 0 ms";
            }

            // 3. Populate pooled setting rows (ZERO Instantiate/Destroy!)
            _activeRows.Clear();
            _rowPool.BeginFrame();

            _songFoldersBar.gameObject.SetActive(!_searchActive && sub.IsSongFoldersSection);
            _searchSummaryBar.gameObject.SetActive(_searchActive);

            if (_searchActive)
            {
                _presetsCtrl.ToolbarRoot.gameObject.SetActive(false);
                _previewHost.SetMode(SettingsPreviewMode.None);
                PopulateSearchResults();
            }
            else if (sub.IsSongFoldersSection)
            {
                _presetsCtrl.ToolbarRoot.gameObject.SetActive(false);
                _previewHost.SetMode(SettingsPreviewMode.None);
                PopulateSongFoldersSection();
            }
            else if (sub.IsPresetsSection)
            {
                _presetsCtrl.SetFamily(sub.PresetFamilyIndex);
                _presetsCtrl.PopulateRows(_rowPool, _activeRows, OnRowFocused, OnRowValueMutated);
                _previewHost.SetMode(
                    sub.PreviewMode,
                    trackGameMode: _presetsCtrl.GetPreviewGameMode(),
                    forceHitWindow: sub.PresetFamilyIndex == 2,
                    forceGroove: sub.PresetFamilyIndex == 3,
                    forceStarPower: sub.PresetFamilyIndex == 3);
                _previewHost.RefreshActivePreview(
                    _presetsCtrl.GetSelectedPreset(),
                    _presetsCtrl.ActiveFamily.Name,
                    _presetsCtrl.GetPreviewDetailsSummary());
            }
            else if (sub.IsIgnoredDevicesSection)
            {
                _presetsCtrl.ToolbarRoot.gameObject.SetActive(false);
                _previewHost.SetMode(SettingsPreviewMode.None);
                PopulateIgnoredDevicesSection();
            }
            else if (sub.IsToastHistorySection)
            {
                _presetsCtrl.ToolbarRoot.gameObject.SetActive(false);
                _previewHost.SetMode(SettingsPreviewMode.None);
                PopulateToastHistorySection();
            }
            else
            {
                _presetsCtrl.ToolbarRoot.gameObject.SetActive(false);
                _previewHost.SetMode(sub.PreviewMode);
                PopulateMetadataEntries(sub.Entries);
                _previewHost.RefreshActivePreview();
            }

            _rowPool.EndFrame();

            _focusedRowIndex = _activeRows.Count > 0 ? Mathf.Clamp(_focusedRowIndex, 0, _activeRows.Count - 1) : 0;
            ApplyRowFocusVisuals();
            UpdateTopStatusChip(cat, sub);
            UpdateFooter(cat, sub);

            if (resetScroll)
            {
                MaterialLayout.StepScrollRect(_rowsScroll, -1, 99999f, instant: true);
                _rowsScroll.verticalNormalizedPosition = 1f;
            }
        }

        private void PopulateSearchResults()
        {
            Settings10FtCatalog.Search(_searchQuery, _searchResults, maxResults: 50);
            _searchSummaryTxt.text = $"Global Search: \"{_searchQuery}\"  ·  {_searchResults.Count} {(_searchResults.Count == 1 ? "Match" : "Matches")}";

            if (_searchResults.Count == 0)
            {
                var empty = _rowPool.RentChip();
                empty.BindInfoBadge(
                    "Search:Empty",
                    "No Matching Settings Found",
                    "Try keywords like calibration, guitar, volume, resolution, dmx, font, or export.",
                    "Global Search scans all 200+ settings and actions across all categories.",
                    "0 Matches",
                    MaterialTokens.OnSurfaceMuted,
                    OnRowFocused);
                _activeRows.Add(empty);
                return;
            }

            PopulateMetadataEntries(_searchResults, showCategoryBreadcrumb: true);
        }

        private void PopulateSongFoldersSection()
        {
            var folders = SettingsManager.Settings.SongFolders;
            int totalTracks = SongContainer.Count;
            _rescanAllLabel.text = $"Rescan All ({totalTracks:N0})";
            _songScanStatsTxt.text = $"{folders.Count} {(folders.Count == 1 ? "Folder" : "Folders")} · {totalTracks:N0} Tracks Indexed";

            if (folders.Count == 0)
            {
                var empty = _rowPool.RentAction();
                empty.Bind(
                    "SongFolders:Empty",
                    "No Song Folders Configured Yet",
                    "Add a directory containing your Rock Band, Guitar Hero, or AI-charted songs.",
                    "Click + Add Song Folder to browse for a song directory.",
                    "Click + Add Song Folder",
                    new[]
                    {
                        new SettingsActionChipSpec("AddFolder", "+ Add Song Folder", MaterialTokens.Primary, MaterialTokens.OnPrimary, AddSongFolderInteractive, SettingsButtonSafety.OpensFileBrowser),
                    },
                    OnRowFocused,
                    OnRowValueMutated);
                _activeRows.Add(empty);
            }
            else
            {
                EnsureFolderTrackCountsCached(folders);
                for (int i = 0; i < folders.Count; i++)
                {
                    int idx = i;
                    string path = folders[i] ?? string.Empty;
                    string folderName = string.IsNullOrWhiteSpace(path)
                        ? "Empty Folder Slot (Browse to Select)"
                        : Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                    if (string.IsNullOrWhiteSpace(folderName)) folderName = path;

                    int count = (!string.IsNullOrWhiteSpace(path) && _cachedFolderTrackCounts.TryGetValue(path, out int cachedCount))
                        ? cachedCount
                        : 0;

                    string title = $"{folderName}   <size=80%><color=#7FD6A0>{count:N0} Tracks</color></size>";
                    string sub = string.IsNullOrWhiteSpace(path) ? "No folder chosen yet" : path;

                    var row = _rowPool.RentAction();
                    row.Bind(
                        $"SongFolder:{idx}",
                        title,
                        sub,
                        $"Song directory: {sub}. Browse to change path, refresh songs, or remove.",
                        "Yellow Fret Rescans All Songs",
                        new[]
                        {
                            new SettingsActionChipSpec("Browse", "Browse Path", MaterialTokens.PrimaryContainer, MaterialTokens.OnPrimaryContainer, () => BrowseSongFolderAt(idx), SettingsButtonSafety.OpensFileBrowser),
                            new SettingsActionChipSpec("Refresh", "Refresh", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, () => TriggerSongRefresh(quick: false), SettingsButtonSafety.SafeImmediate),
                            new SettingsActionChipSpec("Remove", "Remove", MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.18f), MaterialTokens.ErrorWarmCrimson, () => RemoveSongFolderAt(idx), SettingsButtonSafety.MutatesSettings),
                        },
                        OnRowFocused,
                        OnRowValueMutated);
                    _activeRows.Add(row);
                }
            }

            var hideStock = _rowPool.RentToggle();
            hideStock.Bind(
                "FretShift:HideYargStockSongsQuick",
                "Hide Upstream YARG Stock Songs",
                "Keeps Quickplay & Classic Band Tours focused strictly on your library",
                "Hides built-in YARG stock charts so Quickplay and Classic Band Tours show only your library.",
                () => FiltersMenu.HideYargStockSongs,
                v => FiltersMenu.HideYargStockSongs = v,
                defaultValue: true,
                setting: null,
                OnRowFocused,
                OnRowValueMutated);
            _activeRows.Add(hideStock);

            if (Settings10FtCatalog.TryFindEntryByKey(nameof(SettingsManager.Settings.AllowDuplicateSongs), out var dupEntry))
            {
                BindCatalogEntry(dupEntry, showCategoryBreadcrumb: false);
            }

            if (Settings10FtCatalog.TryFindEntryByKey(nameof(SettingsManager.Settings.Genrelizer), out var genEntry))
            {
                BindCatalogEntry(genEntry, showCategoryBreadcrumb: false);
            }
        }

        private void EnsureFolderTrackCountsCached(IReadOnlyList<string> folders)
        {
            int rev = SongContainer.LibraryRevision;
            string key = string.Join("|", folders);
            if (_cachedFolderCountsRevision == rev && string.Equals(_cachedFolderPathsKey, key, StringComparison.Ordinal))
            {
                return;
            }

            _cachedFolderCountsRevision = rev;
            _cachedFolderPathsKey = key;
            _cachedFolderTrackCounts.Clear();

            var validFolders = new List<string>(folders.Count);
            for (int i = 0; i < folders.Count; i++)
            {
                string f = folders[i];
                if (!string.IsNullOrWhiteSpace(f))
                {
                    _cachedFolderTrackCounts[f] = 0;
                    validFolders.Add(f);
                }
            }

            if (validFolders.Count == 0) return;

            foreach (var song in SongContainer.UnfilteredSongs)
            {
                string? loc = song.SortBasedLocation;
                if (string.IsNullOrEmpty(loc)) continue;
                for (int f = 0; f < validFolders.Count; f++)
                {
                    string folder = validFolders[f];
                    if (loc.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                    {
                        _cachedFolderTrackCounts[folder]++;
                    }
                }
            }
        }

        private void PopulateIgnoredDevicesSection()
        {
            var all = IgnoredDevices.All;
            if (all.Count == 0)
            {
                var empty = _rowPool.RentChip();
                empty.BindInfoBadge(
                    "IgnoredDevices:Empty",
                    "No Ignored Input Devices",
                    "Controllers or peripherals you ignore from Profiles & Bindings appear here so you can restore them anytime.",
                    "There are currently no ignored controllers or HID peripherals.",
                    "All Devices Active",
                    MaterialTokens.StageSage,
                    OnRowFocused);
                _activeRows.Add(empty);
                return;
            }

            for (int i = 0; i < all.Count; i++)
            {
                var dev = all[i];
                var row = _rowPool.RentToggle();
                row.Bind(
                    $"IgnoredDevice:{dev.Hash}",
                    dev.Name,
                    $"Layout: {dev.Layout} · Toggle Off to stop ignoring this device",
                    $"Ignored device '{dev.Name}' ({dev.Layout}). Set to Active to re-enable it.",
                    () => IgnoredDevices.All.Any(d => d.Hash == dev.Hash),
                    ignored =>
                    {
                        if (ignored) IgnoredDevices.Ignore(dev);
                        else IgnoredDevices.StopIgnoring(dev);
                    },
                    defaultValue: false,
                    setting: null,
                    OnRowFocused,
                    OnRowValueMutated,
                    onLabel: "Ignored",
                    offLabel: "Active");
                _activeRows.Add(row);
            }
        }

        private void PopulateToastHistorySection()
        {
            var toasts = ToastManager.ToastHistory.Reverse().ToList();
            if (toasts.Count == 0)
            {
                var empty = _rowPool.RentChip();
                empty.BindInfoBadge(
                    "ToastHistory:Empty",
                    "No Recent Notifications",
                    "System alerts, song scan summaries, and device connection notices appear here.",
                    "Toast history is currently empty.",
                    "Empty",
                    MaterialTokens.OnSurfaceMuted,
                    OnRowFocused);
                _activeRows.Add(empty);
                return;
            }

            for (int i = 0; i < toasts.Count; i++)
            {
                var toast = toasts[i];
                string text = string.Empty;
                try { text = toast.Text?.Invoke() ?? string.Empty; } catch { }
                Color badgeCol = toast.Type switch
                {
                    ToastManager.ToastType.Success => MaterialTokens.StageSage,
                    ToastManager.ToastType.Warning => MaterialTokens.Primary,
                    ToastManager.ToastType.Error => MaterialTokens.ErrorWarmCrimson,
                    _ => MaterialTokens.OnPrimaryContainer,
                };

                var row = _rowPool.RentChip();
                row.BindInfoBadge(
                    $"Toast:{i}",
                    string.IsNullOrWhiteSpace(text) ? toast.Type.ToString() : text,
                    $"Notification #{i + 1} · Category: {toast.Type}",
                    text,
                    toast.Type.ToString(),
                    badgeCol,
                    OnRowFocused);
                _activeRows.Add(row);
            }
        }

        private void PopulateMetadataEntries(IReadOnlyList<SettingsCatalogEntry> entries, bool showCategoryBreadcrumb = false)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (!e.IsVisible)
                {
                    continue;
                }

                BindCatalogEntry(e, showCategoryBreadcrumb);
            }
        }

        private void BindCatalogEntry(SettingsCatalogEntry e, bool showCategoryBreadcrumb)
        {
            string sub = showCategoryBreadcrumb
                ? $"{e.CategoryLabel} > {e.SubTabLabel}  ·  {e.Description}"
                : e.Description;

            if (e.Kind == SettingsEntryKind.SoftwareUpdateCheck)
            {
                var svc = UpdateService.Instance;
                string dot = MaterialTokens.MidDot();
                string ver = svc.CurrentVersionString;
                string statusSub;
                string primaryLabel;
                Action primaryAction;

                if (svc.IsOfflineModeActive)
                {
                    statusSub = $"Installed: FretShift v{ver} {dot} Offline mode active";
                    primaryLabel = "Check for Updates";
                    primaryAction = () => svc.CheckForUpdatesManual();
                }
                else
                {
                    switch (svc.State)
                    {
                        case UpdateServiceState.Checking:
                        case UpdateServiceState.Planning:
                            statusSub = $"Installed: FretShift v{ver} {dot} Checking fretshift.web.app...";
                            primaryLabel = "Checking...";
                            primaryAction = () => { };
                            break;

                        case UpdateServiceState.UpToDate:
                            statusSub = $"Installed: FretShift v{ver} {dot} Up to date on stable channel";
                            primaryLabel = "Check for Updates";
                            primaryAction = () => svc.CheckForUpdatesManual();
                            break;

                        case UpdateServiceState.UpdateAvailable:
                            string sizeTxt = svc.DeltaPlan != null && !svc.RequiresManualFallback
                                ? $"{UpdateDeltaEngine.FormatBytes(svc.DeltaPlan.DownloadBytes)} delta"
                                : "Manual package";
                            statusSub = $"Update v{svc.TargetVersionString} available ({sizeTxt}) {dot} Installed: v{ver}";
                            primaryLabel = $"Update to v{svc.TargetVersionString}";
                            primaryAction = () => UpdateModal10Ft.Show();
                            break;

                        case UpdateServiceState.Downloading:
                        case UpdateServiceState.Verifying:
                            int pct = Mathf.Clamp(Mathf.RoundToInt((float) ((svc.LatestProgress?.Fraction ?? 0.0) * 100.0)), 0, 100);
                            statusSub = $"Downloading FretShift v{svc.TargetVersionString} ({pct}%) {dot} Installed: v{ver}";
                            primaryLabel = "View Progress";
                            primaryAction = () => UpdateModal10Ft.Show();
                            break;

                        case UpdateServiceState.ReadyToRestart:
                        case UpdateServiceState.LaunchingUpdater:
                            statusSub = $"FretShift v{svc.TargetVersionString} verified and staged {dot} Ready to restart";
                            primaryLabel = "Restart to Update";
                            primaryAction = () => UpdateModal10Ft.Show();
                            break;

                        case UpdateServiceState.Error:
                            statusSub = $"Installed: FretShift v{ver} {dot} {svc.LastErrorMessage ?? "Check failed"}";
                            primaryLabel = "Check for Updates";
                            primaryAction = () => svc.CheckForUpdatesManual();
                            break;

                        default:
                            statusSub = $"Installed: FretShift v{ver} {dot} Channel: stable";
                            primaryLabel = "Check for Updates";
                            primaryAction = () => svc.CheckForUpdatesManual();
                            break;
                    }
                }

                if (showCategoryBreadcrumb)
                {
                    statusSub = $"{e.CategoryLabel} > {e.SubTabLabel}  {dot}  {statusSub}";
                }

                var chips = new List<SettingsActionChipSpec>
                {
                    new SettingsActionChipSpec(
                        "CheckForUpdates",
                        primaryLabel,
                        MaterialTokens.Primary,
                        MaterialTokens.OnPrimary,
                        primaryAction,
                        SettingsButtonSafety.OpensPopover),
                    new SettingsActionChipSpec(
                        "OpenReleaseNotes",
                        "Release Notes",
                        MaterialTokens.SurfaceContainerHigh,
                        MaterialTokens.OnSurface,
                        () => svc.OpenFallbackDownloadPage(),
                        SettingsButtonSafety.OpensOsFolder),
                };

                var row = _rowPool.RentAction();
                row.Bind(
                    e.Key,
                    $"FretShift v{ver}  {dot}  Software Updates",
                    statusSub,
                    "Check https://fretshift.web.app/updates/stable.json for verified SHA-256 delta updates.",
                    "Click Check for Updates",
                    chips,
                    OnRowFocused,
                    OnRowValueMutated);
                _activeRows.Add(row);
                return;
            }

            if (e.Kind == SettingsEntryKind.VocalMicQuickBind)
            {
                var vocalProfile = ResolveTargetVocalProfile();
                var devInfo = vocalProfile != null ? BindingsContainer.GetDeviceInfoForProfile(vocalProfile) : null;
                int connectedCount = MicrophoneWatcher.Connected.Count;

                string boundSummary;
                if (vocalProfile == null)
                {
                    boundSummary = $"No Vocals profile found · {connectedCount} microphone(s) connected";
                }
                else if (devInfo != null && devInfo.Microphones.Count > 0)
                {
                    boundSummary = $"{vocalProfile.Name}: {string.Join(", ", devInfo.Microphones.Select(m => m.DisplayName))} ({connectedCount} connected)";
                }
                else if (devInfo != null && devInfo.UnresolvedMicrophones.Count > 0)
                {
                    boundSummary = $"{vocalProfile.Name}: Saved '{devInfo.UnresolvedMicrophones[0].Name}' (unplugged) · {connectedCount} connected";
                }
                else
                {
                    boundSummary = $"{vocalProfile.Name}: No microphone bound · {connectedCount} microphone(s) connected";
                }

                var chips = new List<SettingsActionChipSpec>
                {
                    new SettingsActionChipSpec(
                        "PickVocalMic",
                        "Pick Vocal Mic...",
                        MaterialTokens.Primary,
                        MaterialTokens.OnPrimary,
                        OpenQuickVocalMicPopover,
                        SettingsButtonSafety.SafeImmediate),
                };

                var row = _rowPool.RentAction();
                row.Bind(
                    e.Key,
                    e.DisplayName,
                    boundSummary,
                    "Click Pick Vocal Mic to bind any connected microphone directly to your Vocals profile.",
                    "Click or press Green Fret to pick mic",
                    chips,
                    OnRowFocused,
                    OnRowValueMutated);
                _activeRows.Add(row);
                return;
            }

            if (e.Kind == SettingsEntryKind.VocalRangeQuickSet)
            {
                var account = ResolveTargetVocalAccount();
                var (minMidi, maxMidi) = account != null
                    ? AccountContainer.GetVocalRange(account.Id)
                    : (VocalAutoFitCalculator.DEFAULT_MIN_MIDI, VocalAutoFitCalculator.DEFAULT_MAX_MIDI);

                string presetLabel = VocalAutoFitCalculator.FormatPresetOrCustom(minMidi, maxMidi).Replace("–", " to ");
                string minNote = VocalAutoFitCalculator.FormatMidiNote(minMidi);
                string maxNote = VocalAutoFitCalculator.FormatMidiNote(maxMidi);
                string rangeSummary = account != null
                    ? $"{account.DisplayName}: {presetLabel}  ·  1-Click Auto-Fit ready"
                    : $"{presetLabel}  ·  Create/seat an Account to persist";

                var chips = new List<SettingsActionChipSpec>
                {
                    new SettingsActionChipSpec(
                        "PickVocalPreset",
                        "Preset",
                        MaterialTokens.Primary,
                        MaterialTokens.OnPrimary,
                        OpenVocalPresetPopover,
                        SettingsButtonSafety.OpensPopover),
                    new SettingsActionChipSpec(
                        "PickVocalLow",
                        $"Low: {minNote}",
                        MaterialTokens.SurfaceContainerHigh,
                        MaterialTokens.OnSurface,
                        () => OpenVocalMidiNotePopover(isMin: true),
                        SettingsButtonSafety.OpensPopover),
                    new SettingsActionChipSpec(
                        "PickVocalHigh",
                        $"High: {maxNote}",
                        MaterialTokens.SurfaceContainerHigh,
                        MaterialTokens.OnSurface,
                        () => OpenVocalMidiNotePopover(isMin: false),
                        SettingsButtonSafety.OpensPopover),
                    new SettingsActionChipSpec(
                        "ResetVocalRange",
                        "Reset C3 to D4",
                        MaterialTokens.SurfaceContainerHigh,
                        MaterialTokens.Primary,
                        ResetVocalRangeToDefault,
                        SettingsButtonSafety.SafeImmediate),
                };

                var row = _rowPool.RentAction();
                row.Bind(
                    e.Key,
                    e.DisplayName,
                    rangeSummary,
                    "Pick a named vocal range preset (Bass to Soprano) or tune exact Low/High MIDI notes for 1-Click Auto-Fit Voice.",
                    "Default: Baritenor C3 to D4",
                    chips,
                    OnRowFocused,
                    OnRowValueMutated);
                _activeRows.Add(row);
                return;
            }

            if (e.Kind == SettingsEntryKind.HideYargStockSongs)
            {
                var row = _rowPool.RentToggle();
                row.Bind(
                    e.Key, e.DisplayName, sub, e.Description,
                    () => FiltersMenu.HideYargStockSongs,
                    v => FiltersMenu.HideYargStockSongs = v,
                    defaultValue: true,
                    setting: null,
                    OnRowFocused, OnRowValueMutated);
                _activeRows.Add(row);
                return;
            }

            if (e.Kind == SettingsEntryKind.HeroCalibrator)
            {
                int aCal = SettingsManager.Settings.AudioCalibration.Value;
                int vCal = SettingsManager.Settings.VideoCalibration.Value;
                string calSub = $"Current offsets: Audio {(aCal >= 0 ? "+" : "")}{aCal} ms · Video {(vCal >= 0 ? "+" : "")}{vCal} ms";
                var row = _rowPool.RentAction();
                row.Bind(
                    e.Key,
                    e.DisplayName,
                    calSub,
                    e.Description,
                    "Run Interactive Calibrator",
                    new[]
                    {
                        new SettingsActionChipSpec(
                            nameof(SettingsManager.Settings.OpenCalibrator),
                            "Run Interactive Calibrator",
                            MaterialTokens.Primary,
                            MaterialTokens.OnPrimary,
                            () => SettingsManager.InvokeButton(nameof(SettingsManager.Settings.OpenCalibrator)),
                            SettingsButtonSafety.LeavesScene),
                    },
                    OnRowFocused,
                    OnRowValueMutated,
                    heroCalibrator: true);
                _activeRows.Add(row);
                return;
            }

            if (e.Kind == SettingsEntryKind.ButtonRow && e.ButtonNames != null)
            {
                var specs = new List<SettingsActionChipSpec>(e.ButtonNames.Length);
                for (int b = 0; b < e.ButtonNames.Length; b++)
                {
                    string btnName = e.ButtonNames[b];
                    var safety = Settings10FtCatalog.ClassifyButtonSafety(btnName);
                    Color bg = b == 0 && e.ButtonNames.Length > 1
                        ? MaterialTokens.Primary
                        : (safety == SettingsButtonSafety.DestructiveConfirm ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.20f) : MaterialTokens.SurfaceContainerHigh);
                    Color fg = b == 0 && e.ButtonNames.Length > 1
                        ? MaterialTokens.OnPrimary
                        : (safety == SettingsButtonSafety.DestructiveConfirm ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.OnSurface);

                    string captured = btnName;
                    specs.Add(new SettingsActionChipSpec(
                        captured,
                        Settings10FtCatalog.ResolveButtonLabel(captured),
                        bg,
                        fg,
                        () => SettingsManager.InvokeButton(captured),
                        safety));
                }

                var row = _rowPool.RentAction();
                row.Bind(e.Key, e.DisplayName, sub, e.Description, "Click or press Green Fret to run", specs, OnRowFocused, OnRowValueMutated);
                _activeRows.Add(row);
                return;
            }

            var s = e.Setting;
            if (s == null) return;

            if (s is IToggleSetting toggle)
            {
                bool defBool = e.DefaultValueSnapshot is bool db
                    ? db
                    : (e.DefaultValueSnapshot is EffectsMode em && em == EffectsMode.Quality);
                var row = _rowPool.RentToggle();
                row.Bind(
                    e.Key, e.DisplayName, sub, e.Description,
                    () => toggle.Value,
                    v => toggle.Value = v,
                    defBool,
                    toggle,
                    OnRowFocused, OnRowValueMutated,
                    onLabel: s is EffectsModeSetting ? "Quality" : "On",
                    offLabel: s is EffectsModeSetting ? "Perf" : "Off");
                _activeRows.Add(row);
            }
            else if (s is IDropdownSetting dropdown)
            {
                var row = _rowPool.RentDropdown();
                row.Bind(
                    e.Key,
                    e.Key.StartsWith("Mirror:", StringComparison.Ordinal) ? e.Key.Substring(7) : e.Key,
                    e.DisplayName,
                    sub,
                    e.Description,
                    dropdown,
                    e.DefaultValueSnapshot,
                    OnRowFocused,
                    OnRowValueMutated,
                    OpenDropdownPopover);
                _activeRows.Add(row);
            }
            else if (s is VolumeSetting vol)
            {
                float def = e.DefaultValueSnapshot is float df ? df : vol.Value;
                var row = _rowPool.RentSlider();
                row.Bind(
                    e.Key, e.DisplayName, sub, e.Description,
                    () => vol.Value,
                    v => vol.Value = (float) v,
                    vol.Min, vol.Max,
                    step: 0.05, fastStep: 0.15,
                    defaultVal: def,
                    v => $"{Math.Round(v * 100.0):0}%",
                    vol,
                    OnRowFocused, OnRowValueMutated);
                _activeRows.Add(row);
            }
            else if (s is SliderSetting slider)
            {
                float def = e.DefaultValueSnapshot is float df ? df : slider.Value;
                double max = slider.InputMax != null ? Math.Max(slider.Max, slider.InputMax()) : slider.Max;
                double span = Math.Max(1.0, max - slider.Min);
                double step = slider.WholeNumbers ? 1.0 : Math.Max(0.05, Math.Round(span / 20.0, 2));
                if (e.Key == nameof(SettingsManager.Settings.InputPollingFrequency)) step = 10.0;
                if (e.Key == nameof(SettingsManager.Settings.FontScaling)) step = 5.0;

                var row = _rowPool.RentSlider();
                row.Bind(
                    e.Key, e.DisplayName, sub, e.Description,
                    () => slider.Value,
                    v => slider.Value = (float) v,
                    slider.Min, max,
                    step, step * 4.0,
                    defaultVal: def,
                    v => FormatSliderValue(e.Key, slider, v),
                    slider,
                    OnRowFocused, OnRowValueMutated);
                _activeRows.Add(row);
            }
            else if (s is IntSetting intSet)
            {
                int def = e.DefaultValueSnapshot is int di ? di : intSet.Value;
                bool unbounded = intSet.Min <= -1000000 || intSet.Max >= 1000000;
                double max = unbounded ? (e.Key.Contains("Fps") ? 500.0 : 1000.0) : intSet.Max;
                double step = e.Key.Contains("Fps") ? 10.0 : (e.Key.Contains("Calibration") || e.Key.Contains("Pulse") || e.Key.Contains("Buffer") ? 5.0 : 1.0);
                Color? accent = e.Key == nameof(SettingsManager.Settings.VideoCalibration) ? MaterialTokens.StageSage : (Color?) null;

                var row = _rowPool.RentSlider();
                row.Bind(
                    e.Key, e.DisplayName, sub, e.Description,
                    () => intSet.Value,
                    v => intSet.Value = (int) Math.Round(v),
                    intSet.Min, intSet.Max,
                    step, step * 5.0,
                    defaultVal: def,
                    v => FormatIntValue(e.Key, (int) Math.Round(v)),
                    intSet,
                    OnRowFocused, OnRowValueMutated,
                    unboundedVisual: unbounded || max > 2000.0,
                    fillAccent: accent);
                _activeRows.Add(row);
            }
            else if (s is DurationSetting dur)
            {
                double def = e.DefaultValueSnapshot is double dd ? dd : dur.Value;
                double mult = DurationInputField.GetMultiplierForUnit(dur.PreferredUnit);
                var row = _rowPool.RentSlider();
                row.Bind(
                    e.Key, e.DisplayName, sub, e.Description,
                    () => dur.Value,
                    v => dur.Value = v,
                    0.0, dur.Max,
                    mult, mult * 5.0,
                    defaultVal: def,
                    v => $"{v / mult:0.##} {dur.PreferredUnit}",
                    dur,
                    OnRowFocused, OnRowValueMutated);
                _activeRows.Add(row);
            }
            else if (s is ColorSetting colSet)
            {
                Color def = e.DefaultValueSnapshot is Color dc ? dc : colSet.Value;
                var row = _rowPool.RentColor();
                row.Bind(e.Key, e.DisplayName, sub, e.Description, colSet, def, OnRowFocused, OnRowValueMutated);
                _activeRows.Add(row);
            }
            else if (s is DMXChannelsSetting dmxSet)
            {
                int[]? def = e.DefaultValueSnapshot as int[];
                var row = _rowPool.RentChip();
                row.BindDmxChannels(e.Key, e.DisplayName, sub, e.Description, dmxSet, def, OnRowFocused, OnRowValueMutated);
                _activeRows.Add(row);
            }
            else if (s is IPv4Setting ipSet)
            {
                string def = e.DefaultValueSnapshot as string ?? string.Empty;
                var row = _rowPool.RentChip();
                row.BindStringOrIp(
                    e.Key, e.DisplayName, sub, e.Description,
                    () => ipSet.Value ?? string.Empty,
                    v => ipSet.Value = v,
                    def,
                    isIpv4: true,
                    ipSet,
                    OnRowFocused, OnRowValueMutated);
                _activeRows.Add(row);
            }
            else if (s is StringSetting strSet)
            {
                string def = e.DefaultValueSnapshot as string ?? string.Empty;
                var row = _rowPool.RentChip();
                row.BindStringOrIp(
                    e.Key, e.DisplayName, sub, e.Description,
                    () => strSet.Value ?? string.Empty,
                    v => strSet.Value = v,
                    def,
                    isIpv4: false,
                    strSet,
                    OnRowFocused, OnRowValueMutated);
                _activeRows.Add(row);
            }
        }

        private static YargProfile? ResolveTargetVocalProfile()
        {
            var seated = PlayerContainer.Players.FirstOrDefault(p =>
                !p.Profile.IsBot && (p.Profile.GameMode is GameMode.Vocals or GameMode.PartyVocals));
            if (seated != null) return seated.Profile;

            return PlayerContainer.Profiles.FirstOrDefault(p =>
                p != null && !p.IsBot && (p.GameMode is GameMode.Vocals or GameMode.PartyVocals));
        }

        private static PlayerAccountRecord? ResolveTargetVocalAccount()
        {
            var vocalProfile = ResolveTargetVocalProfile();
            if (vocalProfile != null)
            {
                var linked = AccountContainer.GetActiveAccount(vocalProfile.Id);
                if (linked != null)
                {
                    return linked;
                }
            }

            return CouchSessionService.GetActiveAccount()
                ?? AccountContainer.GetAllAccounts().FirstOrDefault();
        }

        private void OpenVocalPresetPopover()
        {
            var account = ResolveTargetVocalAccount();
            if (account == null)
            {
                ToastManager.ToastWarning("No Player Account available.");
                return;
            }

            var (curMin, curMax) = AccountContainer.GetVocalRange(account.Id);
            var presets = VocalAutoFitCalculator.Presets;
            var labels = presets.Select(p => p.DisplayLabel.Replace("–", " to ")).ToList();
            int currentIdx = 2;
            for (int i = 0; i < presets.Count; i++)
            {
                if (presets[i].MinMidi == curMin && presets[i].MaxMidi == curMax)
                {
                    currentIdx = i;
                    break;
                }
            }

            _popover.Open($"Vocal Range Preset -> {account.DisplayName}", labels, currentIdx, idx =>
            {
                if (idx >= 0 && idx < presets.Count)
                {
                    var picked = presets[idx];
                    AccountContainer.SetVocalRange(account.Id, picked.MinMidi, picked.MaxMidi);
                    ToastManager.ToastSuccess($"Saved Vocal Range: {picked.DisplayLabel.Replace("–", " to ")}");
                    if (isActiveAndEnabled)
                    {
                        RebuildCurrentView(resetScroll: false);
                    }
                }
            });
        }

        private void OpenVocalMidiNotePopover(bool isMin)
        {
            var account = ResolveTargetVocalAccount();
            if (account == null)
            {
                ToastManager.ToastWarning("No Player Account available.");
                return;
            }

            var (curMin, curMax) = AccountContainer.GetVocalRange(account.Id);
            int lowBound = isMin
                ? VocalAutoFitCalculator.MIN_ALLOWED_MIDI
                : curMin + VocalAutoFitCalculator.MIN_RANGE_SPAN;
            int highBound = isMin
                ? curMax - VocalAutoFitCalculator.MIN_RANGE_SPAN
                : VocalAutoFitCalculator.MAX_ALLOWED_MIDI;

            var midiValues = new List<int>(highBound - lowBound + 1);
            var labels = new List<string>(highBound - lowBound + 1);
            int selectedIdx = 0;
            int targetCurrent = isMin ? curMin : curMax;

            for (int m = lowBound; m <= highBound; m++)
            {
                if (m == targetCurrent)
                {
                    selectedIdx = midiValues.Count;
                }
                midiValues.Add(m);
                labels.Add($"{VocalAutoFitCalculator.FormatMidiNote(m)}  (MIDI {m})");
            }

            string which = isMin ? "Lowest Note" : "Highest Note";
            _popover.Open($"{which} -> {account.DisplayName}", labels, selectedIdx, idx =>
            {
                if (idx >= 0 && idx < midiValues.Count)
                {
                    int chosen = midiValues[idx];
                    int newMin = isMin ? chosen : curMin;
                    int newMax = isMin ? curMax : chosen;
                    AccountContainer.SetVocalRange(account.Id, newMin, newMax);
                    ToastManager.ToastSuccess($"Saved Vocal Range: {VocalAutoFitCalculator.FormatPresetOrCustom(newMin, newMax).Replace("–", " to ")}");
                    if (isActiveAndEnabled)
                    {
                        RebuildCurrentView(resetScroll: false);
                    }
                }
            });
        }

        private void ResetVocalRangeToDefault()
        {
            var account = ResolveTargetVocalAccount();
            if (account == null)
            {
                return;
            }

            AccountContainer.SetVocalRange(
                account.Id,
                VocalAutoFitCalculator.DEFAULT_MIN_MIDI,
                VocalAutoFitCalculator.DEFAULT_MAX_MIDI);
            ToastManager.ToastSuccess($"Reset Vocal Range: {VocalAutoFitCalculator.DefaultPreset.DisplayLabel.Replace("–", " to ")}");
            if (isActiveAndEnabled)
            {
                RebuildCurrentView(resetScroll: false);
            }
        }

        private void OpenQuickVocalMicPopover()
        {
            var vocalProfile = ResolveTargetVocalProfile();
            if (vocalProfile == null)
            {
                ToastManager.ToastWarning("Create a Vocals profile in Profiles & Bindings first to bind a vocal microphone.");
                return;
            }

            var connected = MicrophoneWatcher.Connected
                .OrderBy(info => MicrophoneClaim.IsBluetoothHandsFreeDevice(info.DisplayName) ? 1 : 0)
                .ThenBy(info => info.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (connected.Count == 0)
            {
                ToastManager.ToastWarning("No microphones detected. Connect a microphone and try again.");
                return;
            }

            var labels = connected
                .Select(m => MicrophoneClaim.IsBluetoothHandsFreeDevice(m.DisplayName)
                    ? $"{m.DisplayName} [BT HFP]"
                    : m.DisplayName)
                .ToList();

            _popover.Open($"Vocal Mic -> {vocalProfile.Name}", labels, 0, idx =>
            {
                if (idx >= 0 && idx < connected.Count)
                {
                    BindQuickVocalMicAsync(vocalProfile, connected[idx]).Forget();
                }
            });
        }

        private async UniTaskVoid BindQuickVocalMicAsync(YargProfile profile, InputDeviceInfo mic)
        {
            var player = PlayerContainer.GetPlayerFromProfile(profile)
                ?? PlayerContainer.CreatePlayerFromProfile(profile, resolveDevices: false);
            if (player == null)
            {
                ToastManager.ToastWarning($"Could not seat '{profile.Name}'.");
                return;
            }

            bool unique = MicrophoneWatcher.Connected.Count(other => other.Id == mic.Id) == 1;
            var res = await MicrophoneClaim.TryClaimAsync(player, mic, matchSavedBinding: unique);
            if (res is MicrophoneClaimResult.Claimed or MicrophoneClaimResult.AlreadyHeld)
            {
                BindingsContainer.SaveBindings();
                ToastManager.ToastSuccess($"Bound Vocal Mic '{mic.DisplayName}' -> {profile.Name}");
            }
            else
            {
                ToastManager.ToastWarning($"Could not bind '{mic.DisplayName}' ({res}).");
            }

            if (isActiveAndEnabled)
            {
                RebuildCurrentView(resetScroll: false);
            }
        }

        private void OpenDropdownPopover(DropdownRowWidget widget)
        {
            var dd = widget.Dropdown;
            if (dd == null || dd.Count == 0) return;

            var labels = new List<string>(dd.Count);
            for (int i = 0; i < dd.Count; i++)
            {
                labels.Add(Settings10FtCatalog.FormatDropdownValue(widget.FieldName, dd, i, widget.IsPresetDropdown, widget.PresetTypeName));
            }

            _popover.Open(widget.Title, labels, dd.CurrentIndex, idx =>
            {
                widget.SelectIndexFromPopover(idx);
            });
        }

        private void OnRowFocused(ISettingsRowWidget row)
        {
            int idx = _activeRows.IndexOf(row);
            if (idx >= 0)
            {
                _focusDepth = 1;
                _focusedRowIndex = idx;
                ApplyRowFocusVisuals();
            }
        }

        private void OnRowValueMutated(ISettingsRowWidget row)
        {
            for (int i = 0; i < _activeRows.Count; i++)
            {
                if (!ReferenceEquals(_activeRows[i], row))
                {
                    _activeRows[i].RefreshValueVisual();
                }
            }

            var cat = Settings10FtCatalog.Categories[_categoryIndex];
            var sub = cat.SubTabs[_subTabIndex];
            UpdateTopStatusChip(cat, sub);

            if (_signalChainBar.gameObject.activeSelf && SettingsManager.Settings != null)
            {
                _sigNode1Val.text = $"{SettingsManager.Settings.OutputMode.Value} / USB";
                _sigNode2Val.text = $"{SettingsManager.Settings.RealGuitarMonitorTone.Value} · 0 ms";
            }

            _previewHost.RefreshActivePreview(
                sub.IsPresetsSection ? _presetsCtrl.GetSelectedPreset() : null,
                sub.IsPresetsSection ? _presetsCtrl.ActiveFamily.Name : null,
                sub.IsPresetsSection ? _presetsCtrl.GetPreviewDetailsSummary() : null);

            if (row.BoundKey == nameof(SettingsManager.Settings.OutputMode))
            {
                RebuildCurrentView(resetScroll: false);
            }
        }

        private void ApplyRowFocusVisuals()
        {
            for (int i = 0; i < _activeRows.Count; i++)
            {
                _activeRows[i].SetFocused(_focusDepth == 1 && i == _focusedRowIndex);
            }

            if (_activeRows.Count > 0 && _focusedRowIndex >= 0 && _focusedRowIndex < _activeRows.Count)
            {
                var r = _activeRows[_focusedRowIndex];
                _helpTxt.text = $"<b><color=#F6F3EC>{r.Title}:</color></b> {r.Description}";
                _helpDefTxt.text = r.DefaultHint;
            }
            else
            {
                _helpTxt.text = "<b><color=#F6F3EC>Settings:</color></b> Select a category on the left or press Blue Fret to search all settings.";
                _helpDefTxt.text = "Auto-Saved";
            }
        }

        private void UpdateTopStatusChip(SettingsCategoryDef cat, SettingsSubTabDef sub)
        {
            var s = SettingsManager.Settings;
            if (s == null) return;

            if (_searchActive)
            {
                SetStatusChip($"Global Search · {_searchResults.Count} {(_searchResults.Count == 1 ? "Match" : "Matches")}", MaterialTokens.Primary);
                return;
            }

            switch (cat.Index)
            {
                case Settings10FtCatalog.CAT_GENERAL:
                {
                    int a = s.AudioCalibration.Value;
                    int v = s.VideoCalibration.Value;
                    SetStatusChip($"Audio {(a >= 0 ? "+" : "")}{a} ms · Video {(v >= 0 ? "+" : "")}{v} ms · Auto-Saved", MaterialTokens.StageSage);
                    break;
                }
                case Settings10FtCatalog.CAT_SONGS:
                    SetStatusChip($"{s.SongFolders.Count} Folders · {SongContainer.Count:N0} Tracks Indexed", MaterialTokens.Primary);
                    break;
                case Settings10FtCatalog.CAT_SOUND:
                    SetStatusChip($"Output: {s.OutputMode.Value} · Master {Math.Round(s.MasterMusicVolume.Value * 100f):0}%", MaterialTokens.StageSage);
                    break;
                case Settings10FtCatalog.CAT_GRAPHICS:
                {
                    string res = s.Resolution.Value is Resolution r ? $"{r.width}x{r.height}" : $"{Screen.width}x{Screen.height}";
                    SetStatusChip($"{res} · {(s.VSync.Value ? "VSync On" : $"{s.FpsCap.Value} FPS")}", MaterialTokens.Primary);
                    break;
                }
                case Settings10FtCatalog.CAT_PRESETS:
                    SetStatusChip("Customization Hot-Reload Active", MaterialTokens.Primary);
                    break;
                case Settings10FtCatalog.CAT_LIGHTING:
                    SetStatusChip($"StageKit {(s.StageKitEnabled.Value ? "On" : "Off")} · DMX {(s.DMXEnabled.Value ? $"Univ {s.DMXUniverseChannel.Value}" : "Off")}", MaterialTokens.Primary);
                    break;
                case Settings10FtCatalog.CAT_DEVICES:
                    SetStatusChip($"{IgnoredDevices.All.Count} Ignored · Polling {s.InputPollingFrequency.Value:0} Hz", MaterialTokens.StageSage);
                    break;
                default:
                    SetStatusChip("All 11 Native Tabs Unified · Auto-Saved", MaterialTokens.StageSage);
                    break;
            }
        }

        private void SetStatusChip(string text, Color accent)
        {
            _statusChipTxt.text = text;
            _statusChipTxt.color = accent;
            _statusChipBg.color = MaterialTokens.WithAlpha(accent, 0.14f);
        }

        private void UpdateFooter(SettingsCategoryDef cat, SettingsSubTabDef sub)
        {
            string yellowLabel = sub.IsSongFoldersSection
                ? "Rescan All"
                : (sub.IsPresetsSection ? "Copy Preset" : "Reset Default");
            string redLabel = _searchActive
                ? "Clear Search"
                : (_focusDepth == 1 ? "Categories" : "Close Settings");

            _footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Adjust / Toggle", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, redLabel, OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, yellowLabel, OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Search Settings", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Next Sub-Tab", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = $"FretShift Settings {cat.ScreenCode} · Native yarg_audio.dll + BASS Active",
            });
        }

        private void AddSongFolderInteractive()
        {
            FileExplorerHelper.OpenChooseFolder(string.Empty, folder =>
            {
                if (!string.IsNullOrWhiteSpace(folder))
                {
                    AddSongFolderPath(folder);
                }
            });
        }

        public bool AddSongFolderPath(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath)) return false;
            var list = SettingsManager.Settings.SongFolders;
            if (!list.Contains(folderPath))
            {
                list.Add(folderPath);
                SettingsManager.SaveSettings();
                RebuildCurrentView(resetScroll: false);
                return true;
            }
            return false;
        }

        public bool RemoveSongFolderAt(int index)
        {
            var list = SettingsManager.Settings.SongFolders;
            if (index < 0 || index >= list.Count) return false;
            list.RemoveAt(index);
            SettingsManager.SaveSettings();
            RebuildCurrentView(resetScroll: false);
            return true;
        }

        private void BrowseSongFolderAt(int index)
        {
            var list = SettingsManager.Settings.SongFolders;
            if (index < 0 || index >= list.Count) return;
            FileExplorerHelper.OpenChooseFolder(list[index] ?? string.Empty, folder =>
            {
                if (!string.IsNullOrWhiteSpace(folder) && index < list.Count)
                {
                    list[index] = folder;
                    SettingsManager.SaveSettings();
                    RebuildCurrentView(resetScroll: false);
                }
            });
        }

        private void TriggerSongRefresh(bool quick)
        {
            SongContainer.RunRefreshWithLoadingUiAsync(quick: quick).Forget();
        }

        protected override void OnFretGreen()
        {
            if (_popover.IsOpen) return;

            if (_focusDepth == 0)
            {
                if (_categoryIndex >= 0 && _categoryIndex < _categoryViews.Count)
                {
                    MaterialInteractiveFeedback.PulseConfirm(_categoryViews[_categoryIndex].Root);
                }
                _focusDepth = 1;
                _focusedRowIndex = 0;
                RebuildCurrentView(resetScroll: false);
                return;
            }

            if (_activeRows.Count > 0 && _focusedRowIndex >= 0 && _focusedRowIndex < _activeRows.Count)
            {
                var focusedRow = _activeRows[_focusedRowIndex];
                MaterialInteractiveFeedback.PulseConfirm(focusedRow.Root);
                focusedRow.TriggerPrimary();
            }
        }

        protected override void OnFretRed()
        {
            if (_popover.IsOpen)
            {
                _popover.Close();
                return;
            }

            if (_searchActive)
            {
                ClearSearch();
                return;
            }

            if (_focusDepth == 1)
            {
                _focusDepth = 0;
                RebuildCurrentView(resetScroll: false);
                return;
            }

            CloseSettingsMenu();
        }

        public void PressBackForTest() => OnFretRed();

        public void CloseSettingsMenu()
        {
            SettingsManager.SaveSettings();
            if (SettingsMenu.Instance != null)
            {
                SettingsMenu.Instance.gameObject.SetActive(false);
            }
        }

        protected override void OnFretYellow()
        {
            var cat = Settings10FtCatalog.Categories[_categoryIndex];
            var sub = cat.SubTabs[_subTabIndex];

            if (!_searchActive && sub.IsSongFoldersSection)
            {
                TriggerSongRefresh(quick: false);
                return;
            }

            if (!_searchActive && sub.IsPresetsSection)
            {
                _presetsCtrl.CopyActivePreset();
                return;
            }

            if (_activeRows.Count > 0 && _focusedRowIndex >= 0 && _focusedRowIndex < _activeRows.Count)
            {
                _activeRows[_focusedRowIndex].ResetToDefault();
            }
        }

        protected override void OnFretBlue()
        {
            if (_popover.IsOpen) _popover.Close();
            _searchInput.ActivateInputField();
        }

        protected override void OnFretOrange()
        {
            if (_popover.IsOpen || _searchActive) return;
            var cat = Settings10FtCatalog.Categories[_categoryIndex];
            if (cat.SubTabs.Count <= 1) return;
            SelectSubTab((_subTabIndex + 1) % cat.SubTabs.Count);
        }

        protected override void OnNavigateVertical(int delta)
        {
            if (_popover.IsOpen || delta == 0) return;

            if (_focusDepth == 0)
            {
                int count = Settings10FtCatalog.Categories.Count;
                int next = ((_categoryIndex + delta) % count + count) % count;
                SelectCategory(next, subTabIndex: 0, enterRows: false);
                return;
            }

            if (_activeRows.Count == 0) return;
            _focusedRowIndex = ((_focusedRowIndex + delta) % _activeRows.Count + _activeRows.Count) % _activeRows.Count;
            ApplyRowFocusVisuals();
            ScrollFocusedRowIntoView();
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (_popover.IsOpen || delta == 0) return;

            if (_focusDepth == 0 && delta > 0)
            {
                _focusDepth = 1;
                RebuildCurrentView(resetScroll: false);
                return;
            }

            if (_focusDepth == 1 && _activeRows.Count > 0 && _focusedRowIndex < _activeRows.Count)
            {
                var kb = Keyboard.current;
                bool fast = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
                _activeRows[_focusedRowIndex].StepHorizontal(delta, fast);
            }
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            if (_popover.IsOpen) return false;
            MaterialLayout.StepScrollRect(_rowsScroll, direction, fastModifier ? 260f : 96f);
            return true;
        }

        private void ScrollFocusedRowIntoView()
        {
            if (_rowsScroll == null || _rowsScroll.viewport == null || _rowsScroll.content == null) return;
            if (_focusedRowIndex < 0 || _focusedRowIndex >= _activeRows.Count) return;

            if (_activeRows.Count <= 6)
            {
                _rowsScroll.verticalNormalizedPosition = 1f;
                return;
            }

            float norm = 1f - ((float) _focusedRowIndex / Math.Max(1, _activeRows.Count - 1));
            _rowsScroll.verticalNormalizedPosition = Mathf.Clamp01(norm);
        }

        private static string FormatSliderValue(string key, SliderSetting slider, double val)
        {
            if (key == nameof(SettingsManager.Settings.InputPollingFrequency)) return $"{val:0} Hz";
            if (key == nameof(SettingsManager.Settings.FontScaling)) return $"+{val:0}%";
            if (key == nameof(SettingsManager.Settings.SongBackgroundOpacity)) return $"{Math.Round(val * 100.0):0}%";
            if (key == nameof(SettingsManager.Settings.PracticeRestartDelay) ||
                key == nameof(SettingsManager.Settings.ShowCursorTimer) ||
                key == nameof(SettingsManager.Settings.PlayAShowTimeout)) return $"{val:0.#} s";
            if (key == nameof(SettingsManager.Settings.MicrophoneSensitivity)) return $"{(val >= 0 ? "+" : "")}{val:0} dB";
            if (key == nameof(SettingsManager.Settings.WhammyPitchShiftAmount)) return $"{val:0.#} st";
            return slider.WholeNumbers ? $"{Math.Round(val):0}" : $"{val:0.##}";
        }

        private static string FormatIntValue(string key, int val)
        {
            if (key.Contains("Calibration")) return $"{(val >= 0 ? "+" : "")}{val} ms";
            if (key.Contains("Fps")) return val <= 0 ? "Unlimited" : $"{val} FPS";
            if (key.Contains("Buffer") || key.Contains("Pulse")) return $"{val} ms";
            if (key == nameof(SettingsManager.Settings.DMXUniverseChannel)) return $"Univ {val}";
            if (key.StartsWith("DMX", StringComparison.Ordinal)) return $"Ch {val}";
            return val.ToString();
        }
    }
}
