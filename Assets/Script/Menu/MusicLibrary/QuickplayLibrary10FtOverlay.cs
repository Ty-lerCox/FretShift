#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Chart.RealGuitar;
using YARG.Core.Game;
using YARG.Core.Song;
using YARG.Helpers.Extensions;
using YARG.Menu.DifficultySelect;
using YARG.Menu.Filters;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Playlists;
using YARG.Scores;
using YARG.Song;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Menu.MusicLibrary
{
    /// <summary>
    /// FretShift AAA UI v3 Screen V3-04 ("Quickplay Song Library - Material Design 3 Expressive"):
    /// Native 1920x1080 layout (2.0x integer 4K), 68x68 SDF-rounded album art thumbnails on every virtualized row,
    /// Warm Alabaster (#F6F3EC) 10-foot inverted focus pills, dynamic album-art ambient tonal wash,
    /// M3 Expressive Connected Button Group filters, 184x184 SDF-rounded showcase cover, interactive per-song
    /// Runtime Key &amp; Capo stepper, 2x3 charted instruments grid with 5-dot intensity meters, and canonical 5-Fret legend.
    /// </summary>
    public sealed class QuickplayLibrary10FtOverlay : MaterialScreenBase
    {
        private const float SPINE_ROW_HEIGHT = 90f;
        private const float SPINE_ROW_SPACING = 10f;
        private const float DEFAULT_SPINE_VIEWPORT_HEIGHT = 820f;

        private enum SortMode
        {
            Artist,
            Title,
            Year,
            Source,
        }

        private static readonly (string Id, string Label, QuickplayQuickFilter Filter)[] QuickFilterTabs =
        {
            ("all", "All Songs", QuickplayQuickFilter.All),
            ("rg", "Real Guitar 22", QuickplayQuickFilter.RealGuitar),
            ("ai", "AI Charted", QuickplayQuickFilter.AiCharted),
            ("vocals", "Vocals", QuickplayQuickFilter.Vocals),
        };

        private readonly List<SongEntry> _filteredSongs = new();
        private readonly List<SongEntry> _queuedSetlist = new();

        private MaterialScreenShell _shell = null!;
        private CancellationTokenSource? _stageAlbumCts;
        private HashWrapper? _loadedStageAlbumHash;

        // Top Row
        private TextMeshProUGUI _titleTxt = null!;
        private TextMeshProUGUI _pageSubTxt = null!;
        private BadgePill _playablePill = null!;
        private BadgePill _sharedOnlinePill = null!;
        private BadgePill _setlistPill = null!;

        private TMP_InputField _searchInput = null!;
        private RectTransform _searchClearBtn = null!;
        private SdfRoundedImage _searchPillBg = null!;
        private TextMeshProUGUI _searchCountTxt = null!;

        private RectTransform _filterGroupHost = null!;
        private TextMeshProUGUI _sortTxt = null!;

        // Main 2-Column Content Grid
        private TextMeshProUGUI _windowHeaderLeft = null!;
        private TextMeshProUGUI _windowHeaderRight = null!;
        private RectTransform _spineSlot = null!;
        private StrumSpineList _songSpine = null!;
        private Scrollbar _songScrollbar = null!;
        private bool _suppressScrollbarEvent;

        // Right 620px Song Inspector
        private RectTransform _stageContent = null!;
        private TextMeshProUGUI _emptyStageTxt = null!;
        private SdfRoundedRawImage _inspectorArt = null!;
        private TextMeshProUGUI _inspectorEyebrowTxt = null!;
        private TextMeshProUGUI _songHeroTitle = null!;
        private TextMeshProUGUI _songHeroArtist = null!;
        private TextMeshProUGUI _songFactsTxt = null!;

        // Runtime Key & Real Guitar Capo Card
        private TextMeshProUGUI _keyModePillTxt = null!;
        private TextMeshProUGUI _keyPrimaryTxt = null!;
        private TextMeshProUGUI _keySubTxt = null!;
        private TextMeshProUGUI _keyStepperValTxt = null!;
        private RealGuitarCapoStripWidget _quickplayCapoStrip = null!;
        private readonly Dictionary<string, RealGuitarArrangement?> _quickplayRgCache = new(StringComparer.OrdinalIgnoreCase);

        // Charted Instruments 2x3 Grid
        private TextMeshProUGUI _instHeaderLeftTxt = null!;
        private TextMeshProUGUI _instHeaderRightTxt = null!;
        private RectTransform _instGridHost = null!;

        // Bottom CTA Row
        private FretActionButton _playCta = null!;
        private SdfRoundedImage _practiceBtn = null!;
        private TextMeshProUGUI _practiceBtnTxt = null!;

        private SortMode _sortMode = SortMode.Artist;
        private QuickplayQuickFilter _quickFilter = QuickplayQuickFilter.All;
        private string _searchQuery = string.Empty;
        private bool _bandPlayableOnly = true;
        private bool _sharedOnlineOnly = true;
        private int _visibleWindowSize = QuickplayLibraryFilter.ComputeVisibleWindowSize(DEFAULT_SPINE_VIEWPORT_HEIGHT, SPINE_ROW_HEIGHT, SPINE_ROW_SPACING);
        private int _allBaseCount;
        private int _rgBaseCount;
        private int _aiBaseCount;
        private int _vocalsBaseCount;
        private int _selectedGlobalIndex;
        private int _windowStartIndex;

        private bool IsSearchFocused => _searchInput != null && _searchInput.isFocused;

        private SongEntry? SelectedSong =>
            _selectedGlobalIndex >= 0 && _selectedGlobalIndex < _filteredSongs.Count
                ? _filteredSongs[_selectedGlobalIndex]
                : null;

        protected override int SortingOrder => 115;
        protected override bool UseV3Native1080pCanvas => true;

        protected override void OnScreenOpened()
        {
            _stageAlbumCts?.Cancel();
            _stageAlbumCts?.Dispose();
            _stageAlbumCts = new CancellationTokenSource();
            _loadedStageAlbumHash = null;

            _queuedSetlist.Clear();
            SongContainer.LibraryRefreshed += HandleLibraryRefreshed;
            YARG.Online.OnlineSessionManager.SessionStateChanged += HandleLibraryRefreshed;
            YARG.Online.OnlineSessionManager.SetLocalActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity.InQuickplay);
            RebuildFilteredSongList(preserveSelection: true);

            if (MusicLibraryMenu.CurrentlyPlaying != null)
            {
                int idx = _filteredSongs.FindIndex(s => s.Hash.Equals(MusicLibraryMenu.CurrentlyPlaying.Hash));
                if (idx >= 0)
                {
                    _selectedGlobalIndex = idx;
                }
            }
        }

        protected override void OnScreenClosed()
        {
            SongContainer.LibraryRefreshed -= HandleLibraryRefreshed;
            YARG.Online.OnlineSessionManager.SessionStateChanged -= HandleLibraryRefreshed;
            _stageAlbumCts?.Cancel();
            _stageAlbumCts?.Dispose();
            _stageAlbumCts = null;
        }

        private void HandleLibraryRefreshed() => MarkDirty();

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 104f,
                ShowSubBar = false,
                FooterHeight = 56f,
                HorizontalPadding = 64f,
                CyanGlowAlpha = 0.20f,
                GoldGlowAlpha = 0.05f,
                BackdropTexture = V3AssetCache.GetQuickplayStudioBackdrop(),
                BackdropAlpha = 0.34f,
                TransparentFooter = true,
            });
            _shell.Mount(host);

            MountTopRow(_shell.TopBarSlot);

            // Main 2-Column Content Grid (Left Song List | 620px Right Inspector)
            var contentGrid = MaterialLayout.CreateChild(_shell.BodySlot, "QuickplayContentGrid");
            MaterialLayout.SetLayout(contentGrid, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(
                contentGrid,
                spacing: 34f,
                padding: new RectOffset(64, 64, 8, 14),
                align: TextAnchor.UpperLeft,
                expandWidth: false,
                expandHeight: true);

            // Left Virtualized Song List
            var leftWrap = MaterialLayout.CreateChild(contentGrid, "SongListCol");
            MaterialLayout.SetLayout(leftWrap, flexW: 1f, flexH: 1f, minW: 560f, minH: 0f);
            MaterialLayout.AddVLayout(leftWrap, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            var whRow = MaterialLayout.CreateChild(leftWrap, "SectionBar");
            MaterialLayout.SetLayout(whRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(whRow, padding: new RectOffset(16, 18, 0, 0), align: TextAnchor.MiddleLeft);

            _windowHeaderLeft = MaterialLayout.CreateText(whRow, "LIBRARY", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _windowHeaderLeft.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_windowHeaderLeft, height: 20f, flexW: 1f, flexH: 0f);

            _windowHeaderRight = MaterialLayout.CreateText(whRow, "0 Songs", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_windowHeaderRight, height: 20f, flexW: 0f, flexH: 0f);

            var spineAndBar = MaterialLayout.CreateChild(leftWrap, "SpineAndScrollbar");
            MaterialLayout.SetLayout(spineAndBar, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(spineAndBar, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            _spineSlot = MaterialLayout.CreateChild(spineAndBar, "SpineSlot");
            MaterialLayout.SetLayout(_spineSlot, flexW: 1f, flexH: 1f, minW: 0f, minH: 0f);
            MaterialLayout.AddVLayout(_spineSlot, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _songSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = false,
                RowHeight = SPINE_ROW_HEIGHT,
                FocusedRowHeight = 96f,
                Spacing = SPINE_ROW_SPACING,
                TitleFontSize = 24f,
                FocusedTitleFontSize = 27f,
                SubtitleFontSize = 15f,
                RowRadius = 26,
                FocusedRowRadius = 30,
                RowPadX = 18,
                UnfocusedAlpha = 0.94f,
                UppercaseTitle = false,
                AlbumThumbSize = 68f,
            });
            _songSpine.Mount(_spineSlot);
            _songSpine.SelectionChanged += OnWindowRowFocused;
            _songSpine.ItemConfirmed += _ => PlaySelectedOrSetlist();

            var track = MaterialLayout.CreateSdfPill(spineAndBar, "SongScrollbarTrack", MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLow, 0.85f), raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(track, width: 8f, flexW: 0f, flexH: 1f, minH: 0f);

            var slidingArea = MaterialLayout.CreateChild(track, "SlidingArea");
            MaterialLayout.Stretch(slidingArea, 1f, 3f, 1f, 3f);

            var handle = MaterialLayout.CreateSdfPill(slidingArea, "Handle", MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.82f), raycastTarget: true).rectTransform;
            MaterialLayout.Stretch(handle);

            _songScrollbar = track.gameObject.AddComponent<Scrollbar>();
            _songScrollbar.direction = Scrollbar.Direction.TopToBottom;
            _songScrollbar.handleRect = handle;
            _songScrollbar.targetGraphic = handle.GetComponent<Graphic>();
            _songScrollbar.transition = Selectable.Transition.None;
            _songScrollbar.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            _songScrollbar.onValueChanged.AddListener(OnScrollbarDragged);

            // Right 620px Song Inspector Card
            var inspectorCard = new StageSurfaceCard(
                fillColor: MaterialTokens.SurfaceContainerLow,
                radius: MaterialTokens.RadiusInspector,
                padding: new RectOffset(32, 32, 28, 28),
                spacing: 18f,
                shadowAlpha: 0.45f);
            inspectorCard.Mount(contentGrid);
            MaterialLayout.SetLayout(inspectorCard.Root, width: 620f, flexW: 0f, flexH: 1f, minH: 0f);

            MountRightSongInspector(inspectorCard.Root);
        }

        private void MountTopRow(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "QuickplayTopRow");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 18f, padding: new RectOffset(64, 64, 16, 0), align: TextAnchor.MiddleLeft);

            // Circular Back Button
            var backBtn = MaterialLayout.CreateSdfPill(bar, "BackBtn", MaterialTokens.SurfaceContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(backBtn, width: 48f, height: 48f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(backBtn, align: TextAnchor.MiddleCenter);
            if (MaterialLayout.CreateIcon(backBtn, "arrow_back", 22f, MaterialTokens.OnSurface) == null)
            {
                var arr = MaterialLayout.CreateDisplayText(backBtn, MaterialTokens.ArrowLeft(), 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(arr, width: 24f, height: 24f);
            }
            MaterialLayout.MakeInteractive(backBtn, () => base.OnFretRed());

            // Title + Subtitle Column
            var titleCol = MaterialLayout.CreateChild(bar, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            _titleTxt = MaterialLayout.CreateDisplayText(titleCol, "Quickplay Library", 36f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_titleTxt, height: 40f, flexW: 0f, flexH: 0f);

            _pageSubTxt = MaterialLayout.CreateText(titleCol, "0 Songs", 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(_pageSubTxt, height: 20f, flexW: 0f, flexH: 0f);

            // Optional Contextual Toggle Chips (Band Playable, Online Shared, Queued Setlist)
            _playablePill = new BadgePill(13.5f, 14, 7, MaterialTokens.RadiusFullPill);
            _playablePill.Mount(bar);
            MaterialLayout.MakeInteractive(_playablePill.Root, ToggleBandPlayableFilter);

            _sharedOnlinePill = new BadgePill(13.5f, 14, 7, MaterialTokens.RadiusFullPill);
            _sharedOnlinePill.Mount(bar);
            MaterialLayout.MakeInteractive(_sharedOnlinePill.Root, ToggleSharedOnlineOnlyFilter);

            _setlistPill = new BadgePill(13.5f, 14, 7, MaterialTokens.RadiusFullPill);
            _setlistPill.Mount(bar);
            MaterialLayout.MakeInteractive(_setlistPill.Root, PlaySelectedOrSetlist);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            // Instant Search Stadium Pill (370px)
            _searchPillBg = MaterialLayout.CreateSdfPill(bar, "SearchPill", MaterialTokens.SurfaceContainerLow, raycastTarget: true);
            var searchRt = _searchPillBg.rectTransform;
            MaterialLayout.SetLayout(searchRt, width: 370f, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(searchRt, spacing: 10f, padding: new RectOffset(18, 16, 0, 0), align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(searchRt, "search", 20f, MaterialTokens.OnSurfaceVariant);

            var inputArea = MaterialLayout.CreateChild(searchRt, "SearchInputArea");
            MaterialLayout.SetLayout(inputArea, width: 0f, height: 32f, flexW: 1f, flexH: 0f, minW: 0f);
            var textArea = MaterialLayout.CreateChild(inputArea, "TextArea");
            MaterialLayout.Stretch(textArea);
            textArea.gameObject.AddComponent<RectMask2D>();

            var placeholder = MaterialLayout.CreateText(textArea, "Search title, artist, or tuning...", 15f, MaterialTokens.OnSurfaceMuted, FontWeight.Regular, allowOverflow: false);
            MaterialLayout.Stretch(placeholder.rectTransform);
            var inputText = MaterialLayout.CreateText(textArea, string.Empty, 15.5f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: false);
            MaterialLayout.Stretch(inputText.rectTransform);

            _searchInput = inputArea.gameObject.AddComponent<TMP_InputField>();
            _searchInput.textViewport = textArea;
            _searchInput.textComponent = inputText;
            _searchInput.placeholder = placeholder;
            _searchInput.onValueChanged.AddListener(OnSearchInputChanged);

            _searchClearBtn = MaterialLayout.CreateSdfPill(searchRt, "SearchClearBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_searchClearBtn, width: 24f, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_searchClearBtn, align: TextAnchor.MiddleCenter);
            var clrTxt = MaterialLayout.CreateText(_searchClearBtn, "x", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(clrTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_searchClearBtn, ClearSearch);
            _searchClearBtn.gameObject.SetActive(false);

            _searchCountTxt = MaterialLayout.CreateText(searchRt, "0", 13.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_searchCountTxt, height: 20f, flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(searchRt, FocusSearchInput);

            // M3 Connected Button Group (All Songs | Real Guitar 22 | AI Charted | Vocals)
            _filterGroupHost = MaterialLayout.CreateChild(bar, "FilterConnectedGroupHost");
            MaterialLayout.SetLayout(_filterGroupHost, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_filterGroupHost, align: TextAnchor.MiddleLeft);

            // Sort Pill
            var sortWrap = MaterialLayout.CreateSdfPill(bar, "SortPill", MaterialTokens.SurfaceContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(sortWrap, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(sortWrap, spacing: 8f, padding: new RectOffset(18, 20, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(sortWrap, "sort", 20f, MaterialTokens.Primary);
            _sortTxt = MaterialLayout.CreateText(sortWrap, "Artist A-Z", 15f, MaterialTokens.OnSurface, FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_sortTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(sortWrap, CycleSortMode);
        }

        private void MountRightSongInspector(RectTransform stageRoot)
        {
            _emptyStageTxt = MaterialLayout.CreateText(
                stageRoot,
                "No songs match your current filter. Clear your search or switch the filter above.",
                18f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.SemiBold,
                TextAlignmentOptions.Center,
                wrap: true);
            MaterialLayout.SetLayout(_emptyStageTxt, flexW: 1f, flexH: 1f);
            _emptyStageTxt.gameObject.SetActive(false);

            _stageContent = MaterialLayout.CreateChild(stageRoot, "SongInspectorContent");
            MaterialLayout.SetLayout(_stageContent, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_stageContent, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 1. Hero Block: 184x184 SDF-Rounded Showcase Album Cover + Metadata
            var heroRow = MaterialLayout.CreateChild(_stageContent, "InspectorHero");
            MaterialLayout.SetLayout(heroRow, height: 184f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(heroRow, spacing: 24f, align: TextAnchor.MiddleLeft);

            _inspectorArt = MaterialLayout.CreateSdfArt(
                heroRow,
                "ShowcaseAlbumArt",
                radius: MaterialTokens.RadiusAlbumLarge,
                texture: V3AssetCache.GetFallbackAlbumTexture(),
                shadowSoftness: 28f,
                shadowOffsetY: -12f,
                shadowAlpha: 0.54f);
            MaterialLayout.SetLayout(_inspectorArt, width: 184f, height: 184f, flexW: 0f, flexH: 0f);

            var heroTextCol = MaterialLayout.CreateChild(heroRow, "HeroTextCol");
            MaterialLayout.SetLayout(heroTextCol, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(heroTextCol, spacing: 6f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _inspectorEyebrowTxt = MaterialLayout.CreateText(heroTextCol, "ROCK BAND", 13.5f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true);
            _inspectorEyebrowTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_inspectorEyebrowTxt, height: 19f, flexW: 1f, flexH: 0f);

            _songHeroTitle = MaterialLayout.CreateDisplayText(heroTextCol, string.Empty, 36f, MaterialTokens.OnSurface, FontWeight.Heavy, wrap: true);
            MaterialLayout.SetLayout(_songHeroTitle, flexW: 1f, flexH: 0f, minH: 42f);

            _songHeroArtist = MaterialLayout.CreateText(heroTextCol, string.Empty, 18.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_songHeroArtist, height: 25f, flexW: 1f, flexH: 0f);

            _songFactsTxt = MaterialLayout.CreateText(heroTextCol, string.Empty, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_songFactsTxt, height: 21f, flexW: 1f, flexH: 0f);

            // 2. Runtime Key & Real Guitar Capo Card (Interactive -/+ 1 st Stepper!)
            var trCard = MaterialLayout.CreateSdfSurface(_stageContent, "TransposeCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(trCard, height: 118f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(trCard, spacing: 12f, padding: new RectOffset(22, 22, 18, 18), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var trHead = MaterialLayout.CreateChild(trCard, "TrHead");
            MaterialLayout.SetLayout(trHead, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(trHead, spacing: 10f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(trHead, "tune", 20f, MaterialTokens.Primary);
            var trTitle = MaterialLayout.CreateText(trHead, "Runtime Key & Real Guitar Capo", 16f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(trTitle, height: 22f, flexW: 1f, flexH: 0f);

            var trModePill = MaterialLayout.CreateSdfPill(trHead, "TrModePill", MaterialTokens.PrimaryContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(trModePill, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(trModePill, padding: new RectOffset(13, 13, 0, 0), align: TextAnchor.MiddleCenter);
            _keyModePillTxt = MaterialLayout.CreateText(trModePill, "Keep Original Capo", 13f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_keyModePillTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(trModePill, ToggleSmartCapoDefault);

            var trBody = MaterialLayout.CreateChild(trCard, "TrBody");
            MaterialLayout.SetLayout(trBody, height: 44f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(trBody, spacing: 14f, align: TextAnchor.MiddleLeft);

            var trLeftCol = MaterialLayout.CreateChild(trBody, "TrLeftCol");
            MaterialLayout.SetLayout(trLeftCol, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(trLeftCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _keyPrimaryTxt = MaterialLayout.CreateText(trLeftCol, "Original Key (0 st)", 15.5f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(_keyPrimaryTxt, height: 21f, flexW: 1f, flexH: 0f);

            _keySubTxt = MaterialLayout.CreateText(trLeftCol, "Pure digital shift · Saved per song", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Regular);
            MaterialLayout.SetLayout(_keySubTxt, height: 18f, flexW: 1f, flexH: 0f);

            var stepperPill = MaterialLayout.CreateSdfPill(trBody, "KeyStepperPill", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(stepperPill, height: 40f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(stepperPill, spacing: 8f, padding: new RectOffset(8, 8, 0, 0), align: TextAnchor.MiddleCenter);

            var minusBtn = MaterialLayout.CreateSdfPill(stepperPill, "KeyMinus", Color.clear, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(minusBtn, width: 30f, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(minusBtn, align: TextAnchor.MiddleCenter);
            var minusTxt = MaterialLayout.CreateDisplayText(minusBtn, "-", 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(minusTxt, width: 22f, height: 24f);
            MaterialLayout.MakeInteractive(minusBtn, () => StepSelectedSongKey(-1));

            _keyStepperValTxt = MaterialLayout.CreateDisplayText(stepperPill, "0 st", 17f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_keyStepperValTxt, width: 58f, height: 24f, flexW: 0f, flexH: 0f);

            var plusBtn = MaterialLayout.CreateSdfPill(stepperPill, "KeyPlus", Color.clear, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(plusBtn, width: 30f, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusBtn, align: TextAnchor.MiddleCenter);
            var plusTxt = MaterialLayout.CreateDisplayText(plusBtn, "+", 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(plusTxt, width: 22f, height: 24f);
            MaterialLayout.MakeInteractive(plusBtn, () => StepSelectedSongKey(1));

            _quickplayCapoStrip = new RealGuitarCapoStripWidget(compact: true);
            _quickplayCapoStrip.Mount(_stageContent);
            _quickplayCapoStrip.SetVisible(false);

            // 3. Charted Instruments 2x3 Grid
            var instHead = MaterialLayout.CreateChild(_stageContent, "InstHead");
            MaterialLayout.SetLayout(instHead, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(instHead, align: TextAnchor.MiddleLeft);

            _instHeaderLeftTxt = MaterialLayout.CreateText(instHead, "Charted Instruments", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_instHeaderLeftTxt, height: 20f, flexW: 1f, flexH: 0f);

            _instHeaderRightTxt = MaterialLayout.CreateText(instHead, string.Empty, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_instHeaderRightTxt, height: 20f, flexW: 0f, flexH: 0f);

            _instGridHost = MaterialLayout.CreateChild(_stageContent, "InstGridHost");
            MaterialLayout.SetLayout(_instGridHost, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_instGridHost, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            MaterialLayout.CreateSpacer(_stageContent, flexH: true);

            // 4. Bottom CTA Row (Play Song Gold Pill + Practice Tonal Pill)
            var ctaRow = MaterialLayout.CreateChild(_stageContent, "CtaRow");
            MaterialLayout.SetLayout(ctaRow, height: 62f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctaRow, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _playCta = new FretActionButton(height: 62f, fontSize: 22f, padX: 28, expandWidth: true);
            _playCta.Mount(ctaRow);

            _practiceBtn = MaterialLayout.CreateSdfPill(ctaRow, "PracticePillBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
            MaterialLayout.SetLayout(_practiceBtn, height: 62f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_practiceBtn, spacing: 10f, padding: new RectOffset(24, 26, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(_practiceBtn.rectTransform, "school", 20f, MaterialTokens.OnSurface);
            _practiceBtnTxt = MaterialLayout.CreateText(_practiceBtn.rectTransform, "Practice", 16.5f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_practiceBtnTxt, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_practiceBtn.rectTransform, LaunchPracticeForSelectedSong);
        }

        protected override void Update()
        {
            base.Update();

            if (IsSearchFocused)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    _searchInput.DeactivateInputField();
                    if (!string.IsNullOrEmpty(_searchQuery))
                    {
                        ClearSearch();
                    }
                    else
                    {
                        _searchPillBg.SetBorder(0f, Color.clear);
                    }
                }
                else if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                {
                    _searchInput.DeactivateInputField();
                    _searchPillBg.SetBorder(!string.IsNullOrWhiteSpace(_searchQuery) ? 1.5f : 0f, MaterialTokens.PrimarySubtleRing);
                }
            }

            if (UpdateDynamicWindowSizeIfChanged())
            {
                ClampWindowToSelection();
                BindWindowRows();
            }
        }

        private bool UpdateDynamicWindowSizeIfChanged()
        {
            if (_spineSlot == null)
            {
                return false;
            }

            float viewportH = _spineSlot.rect.height;
            if (viewportH < 240f)
            {
                return false;
            }

            int computed = QuickplayLibraryFilter.ComputeVisibleWindowSize(viewportH, SPINE_ROW_HEIGHT, SPINE_ROW_SPACING);
            if (computed == _visibleWindowSize)
            {
                return false;
            }

            _visibleWindowSize = computed;
            return true;
        }

        protected override void RefreshScreen()
        {
            UpdateDynamicWindowSizeIfChanged();
            RebuildFilteredSongList(preserveSelection: true);
            BindTopControls();
            BindWindowRows();
            BindSongStage();
            BindFooter();
        }

        private void RebuildFilteredSongList(bool preserveSelection)
        {
            HashWrapper? prevHash = preserveSelection && SelectedSong != null ? SelectedSong.Hash : null;

            IEnumerable<SongEntry> baseSource = _bandPlayableOnly
                ? TourSessionManager.GetPlayableSongsForActiveBand()
                : SongContainer.Songs;

            bool hideStock = FiltersMenu.ShouldHideYargStockSongs();
            bool filterSharedOnline = _sharedOnlineOnly &&
                YARG.Online.OnlineSessionManager.IsOnline &&
                YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1;
            string[] searchTokens = QuickplayLibraryFilter.TokenizeQuery(_searchQuery);

            _allBaseCount = 0;
            _rgBaseCount = 0;
            _aiBaseCount = 0;
            _vocalsBaseCount = 0;

            var matched = new List<SongEntry>(512);
            foreach (var s in baseSource)
            {
                if (hideStock && TourSlotMatcher.IsYargStockSong(s.Source.Original))
                {
                    continue;
                }

                if (filterSharedOnline && !YARG.Online.OnlineSessionManager.IsSongOwnedByAllPeers(s.Hash))
                {
                    continue;
                }

                if (searchTokens.Length > 0 && !QuickplayLibraryFilter.MatchesSearchTokens(s, searchTokens))
                {
                    continue;
                }

                _allBaseCount++;
                bool isRg = QuickplayLibraryFilter.HasRealGuitarPart(s);
                bool isAi = QuickplayLibraryFilter.IsAiChartedSong(s);
                bool isVoc = QuickplayLibraryFilter.HasVocalsPart(s);
                if (isRg) _rgBaseCount++;
                if (isAi) _aiBaseCount++;
                if (isVoc) _vocalsBaseCount++;

                bool passQuick = _quickFilter switch
                {
                    QuickplayQuickFilter.RealGuitar => isRg,
                    QuickplayQuickFilter.AiCharted => isAi,
                    QuickplayQuickFilter.Vocals => isVoc,
                    _ => true,
                };

                if (passQuick)
                {
                    matched.Add(s);
                }
            }

            IEnumerable<SongEntry> sorted = _sortMode switch
            {
                SortMode.Title => matched.OrderBy(s => s.Name.Original, StringComparer.OrdinalIgnoreCase),
                SortMode.Year => matched.OrderByDescending(ValidYear).ThenBy(s => s.Name.Original, StringComparer.OrdinalIgnoreCase),
                SortMode.Source => matched.OrderBy(s => s.Source.Original, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Name.Original, StringComparer.OrdinalIgnoreCase),
                _ => matched.OrderBy(s => s.Artist.Original, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Name.Original, StringComparer.OrdinalIgnoreCase),
            };

            _filteredSongs.Clear();
            _filteredSongs.AddRange(sorted);

            if (prevHash.HasValue)
            {
                int found = _filteredSongs.FindIndex(s => s.Hash.Equals(prevHash.Value));
                if (found >= 0)
                {
                    _selectedGlobalIndex = found;
                }
            }

            _selectedGlobalIndex = _filteredSongs.Count > 0 ? Mathf.Clamp(_selectedGlobalIndex, 0, _filteredSongs.Count - 1) : 0;
            ClampWindowToSelection();
        }

        private void ClampWindowToSelection()
        {
            if (_filteredSongs.Count <= _visibleWindowSize)
            {
                _windowStartIndex = 0;
                return;
            }

            int maxStart = _filteredSongs.Count - _visibleWindowSize;
            if (_selectedGlobalIndex < _windowStartIndex)
            {
                _windowStartIndex = _selectedGlobalIndex;
            }
            else if (_selectedGlobalIndex >= _windowStartIndex + _visibleWindowSize)
            {
                _windowStartIndex = _selectedGlobalIndex - _visibleWindowSize + 1;
            }
            _windowStartIndex = Mathf.Clamp(_windowStartIndex, 0, maxStart);
        }

        private void BindTopControls()
        {
            string dot = MaterialTokens.MidDot();
            _titleTxt.text = MusicLibraryMenu.LibraryMode == MusicLibraryMode.Practice
                ? "Practice Library"
                : "Quickplay Library";

            var seatedNames = PlayerContainer.Players
                .Where(p => !p.Profile.IsBot)
                .Select(p => AccountContainer.GetActiveAccount(p.Profile.Id)?.DisplayName ?? p.Profile.Name)
                .ToList();
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                foreach (var rs in YARG.Online.OnlineSessionManager.GetRemoteSeats())
                {
                    seatedNames.Add(rs.DisplayName);
                }
            }

            string lineupSummary = seatedNames.Count > 0
                ? $"{seatedNames.Count} Bandmate{(seatedNames.Count == 1 ? "" : "s")} ({string.Join(", ", seatedNames.Take(4))})"
                : (FiltersMenu.HideYargStockSongs ? "Stock Hidden" : "Full Library");
            _pageSubTxt.text = $"{_filteredSongs.Count:N0} Songs {dot} {lineupSummary}";

            _playablePill.Bind(new BadgePillProps(
                _bandPlayableOnly ? "Band Playable" : "All Parts",
                _bandPlayableOnly ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainer,
                _bandPlayableOnly ? MaterialTokens.OnPrimaryContainer : MaterialTokens.OnSurfaceVariant));

            bool showSharedPill = YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1;
            _sharedOnlinePill.SetVisible(showSharedPill);
            if (showSharedPill)
            {
                _sharedOnlinePill.Bind(new BadgePillProps(
                    _sharedOnlineOnly ? "Shared Online" : "All Local",
                    _sharedOnlineOnly ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainer,
                    _sharedOnlineOnly ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant));
            }

            _setlistPill.SetVisible(_queuedSetlist.Count > 0);
            if (_queuedSetlist.Count > 0)
            {
                _setlistPill.Bind(new BadgePillProps(
                    $"Setlist ({_queuedSetlist.Count})",
                    MaterialTokens.PrimaryContainer,
                    MaterialTokens.Primary));
            }

            bool hasSearch = !string.IsNullOrWhiteSpace(_searchQuery);
            _searchClearBtn.gameObject.SetActive(hasSearch);
            _searchPillBg.SetBorder((hasSearch || IsSearchFocused) ? 1.5f : 0f, MaterialTokens.PrimarySubtleRing);
            _searchCountTxt.text = $"{_filteredSongs.Count:N0}";

            _sortTxt.text = _sortMode switch
            {
                SortMode.Artist => "Artist A-Z",
                SortMode.Title => "Title A-Z",
                SortMode.Year => "Newest Year",
                _ => "Source",
            };

            // Rebuild M3 Connected Button Group
            _filterGroupHost.DestroyChildren();
            string activeFilterId = QuickFilterTabs.FirstOrDefault(t => t.Filter == _quickFilter).Id ?? "all";
            var items = new List<ConnectedButtonItem>(QuickFilterTabs.Length);
            foreach (var tab in QuickFilterTabs)
            {
                string capturedId = tab.Id;
                items.Add(new ConnectedButtonItem(capturedId, tab.Label, () => OnQuickFilterTabSelected(capturedId)));
            }
            MaterialLayout.CreateConnectedButtonGroup(
                _filterGroupHost,
                "QuickFilterConnectedGroup",
                items,
                activeFilterId,
                height: 46f,
                fontSize: 15f,
                padX: 20);
        }

        private void BindWindowRows()
        {
            string dot = MaterialTokens.MidDot();
            string star = MaterialTokens.StarGlyph();
            string emptyStar = MaterialTokens.EmptyStarGlyph();
            int count = Mathf.Min(_visibleWindowSize, _filteredSongs.Count - _windowStartIndex);
            var rows = new List<SpineRowProps>(Math.Max(0, count));

            if (_filteredSongs.Count == 0)
            {
                _windowHeaderLeft.text = "NO SONGS FOUND";
                _windowHeaderRight.text = "0 Songs";
                _songSpine.Bind(rows);
                return;
            }

            var focusedSong = SelectedSong;
            _windowHeaderLeft.text = focusedSong != null
                ? $"{(string.IsNullOrWhiteSpace(focusedSong.Artist.Original) ? "Library" : focusedSong.Artist.Original)} {dot} {FormatSourceBadge(focusedSong.Source.Original)}".ToUpperInvariant()
                : "LIBRARY";
            int endNum = Math.Min(_filteredSongs.Count, _windowStartIndex + count);
            _windowHeaderRight.text = $"Showing {_windowStartIndex + 1:N0} to {endNum:N0} of {_filteredSongs.Count:N0}";

            for (int i = 0; i < count; i++)
            {
                int globalIdx = _windowStartIndex + i;
                var song = _filteredSongs[globalIdx];

                int tr = SongTransposeContainer.GetTransposeSemitones(song);
                var rgKind = LobbyInstrumentResolver.ClassifyRealGuitarBadge(song);
                int yearNum = ValidYear(song);
                string yearPart = yearNum > 0 ? $" {dot} {yearNum}" : string.Empty;
                string durPart = FormatSongLength(song.SongLengthSeconds);

                string midPill;
                bool midHighlighted = false;
                if (tr != 0)
                {
                    midPill = rgKind == RealGuitarChartKind.TabRealGuitar
                        ? $"Tab RG {dot} {tr:+#;-#;0} st"
                        : $"Shift {tr:+#;-#;0} st";
                    midHighlighted = true;
                }
                else if (rgKind == RealGuitarChartKind.TabRealGuitar)
                {
                    midPill = "Real Guitar 22";
                    midHighlighted = true;
                }
                else if (rgKind == RealGuitarChartKind.Rb3ProGuitar)
                {
                    midPill = "RB3 Pro Guitar";
                }
                else
                {
                    midPill = "Original Key";
                }

                if (YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
                {
                    var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(song.Hash);
                    midPill = own.FormatShortBadge();
                    midHighlighted = own.AllPeersHaveSong;
                }

                // Right High-Score Stars + Score / Intensity
                var bandScore = ScoreContainer.GetBandHighScore(song.Hash);
                string rightTop;
                string? rightSub;
                Color rightCol;
                if (bandScore != null)
                {
                    int sc = Mathf.Clamp(bandScore.BandStars.GetStarCount(), 0, 5);
                    rightTop = new string(star[0], sc) + new string(emptyStar[0], Math.Max(0, 5 - sc));
                    rightSub = bandScore.BandStars == StarAmount.StarGold
                        ? $"{bandScore.BandScore:N0} {dot} Gold"
                        : $"{bandScore.BandScore:N0}";
                    rightCol = MaterialTokens.Primary;
                }
                else
                {
                    int bandInt = song.HasInstrument(Instrument.Band) ? Mathf.Clamp((int) song[Instrument.Band].Intensity, 0, 5) : 3;
                    rightTop = $"Intensity {bandInt}/5";
                    rightSub = FormatSourceBadge(song.Source.Original);
                    rightCol = MaterialTokens.OnSurfaceVariant;
                }

                rows.Add(new SpineRowProps
                {
                    Id = song.Hash.ToString(),
                    AlbumSong = song,
                    FallbackAlbumSeed = globalIdx,
                    Title = song.Name.Original ?? "Unknown Song",
                    Subtitle = $"{song.Artist.Original}{yearPart} {dot} {durPart}",
                    MiddlePillText = midPill,
                    MiddlePillHighlighted = midHighlighted,
                    RightCueText = rightTop,
                    RightSubCueText = rightSub,
                    RightCueColor = rightCol,
                });
            }

            _songSpine.Bind(rows);
            _songSpine.SetFocusedIndex(_selectedGlobalIndex - _windowStartIndex, notify: false, scrollToFocused: false);
            SyncScrollbarVisual();
        }

        private void SyncScrollbarVisual()
        {
            if (_songScrollbar == null) return;
            _suppressScrollbarEvent = true;
            if (_filteredSongs.Count <= _visibleWindowSize)
            {
                _songScrollbar.size = 1f;
                _songScrollbar.value = 0f;
            }
            else
            {
                _songScrollbar.size = Mathf.Clamp((float) _visibleWindowSize / _filteredSongs.Count, 0.06f, 0.9f);
                int maxIdx = Math.Max(1, _filteredSongs.Count - 1);
                _songScrollbar.value = Mathf.Clamp01((float) _selectedGlobalIndex / maxIdx);
            }
            _suppressScrollbarEvent = false;
        }

        private void OnScrollbarDragged(float value)
        {
            if (_suppressScrollbarEvent || _filteredSongs.Count <= 1) return;
            int target = Mathf.Clamp(Mathf.RoundToInt(value * (_filteredSongs.Count - 1)), 0, _filteredSongs.Count - 1);
            if (target == _selectedGlobalIndex) return;

            _selectedGlobalIndex = target;
            ClampWindowToSelection();
            MaterialLayout.ResetHoverGuardForNewScreen();
            BindWindowRows();
            BindSongStage();
        }

        private void OnWindowRowFocused(int localIdx)
        {
            int newGlobal = _windowStartIndex + localIdx;
            if (newGlobal >= 0 && newGlobal < _filteredSongs.Count && newGlobal != _selectedGlobalIndex)
            {
                _selectedGlobalIndex = newGlobal;
                SyncScrollbarVisual();
                BindSongStage();
            }
        }

        private void BindSongStage()
        {
            var song = SelectedSong;
            if (song == null)
            {
                _emptyStageTxt.gameObject.SetActive(true);
                _stageContent.gameObject.SetActive(false);
                return;
            }

            _emptyStageTxt.gameObject.SetActive(false);
            _stageContent.gameObject.SetActive(true);

            string dot = MaterialTokens.MidDot();
            string src = FormatSourceBadge(song.Source.Original);

            // Showcase Album Art + Dynamic Warm Ambient Wash
            if (!_loadedStageAlbumHash.HasValue || !_loadedStageAlbumHash.Value.Equals(song.Hash))
            {
                _loadedStageAlbumHash = song.Hash;
                var fallback = V3AssetCache.GetFallbackAlbumTexture(_selectedGlobalIndex);
                if (fallback != null)
                {
                    _inspectorArt.texture = fallback;
                    _inspectorArt.uvRect = new Rect(0f, 0f, 1f, 1f);
                    _inspectorArt.color = Color.white;
                }
                if (_stageAlbumCts != null)
                {
                    _inspectorArt.LoadAlbumCover(song, _stageAlbumCts.Token, 1f, fallback);
                }
                _shell.SetAmbientWashColor(V3AssetCache.ResolveAmbientTint(null, _selectedGlobalIndex), 0.20f);
            }

            string albumName = string.IsNullOrWhiteSpace(song.Album.Original) ? "Single" : song.Album.Original;
            _inspectorEyebrowTxt.text = $"{albumName} {dot} {src}";
            _songHeroTitle.text = song.Name.Original ?? "Unknown Song";
            _songHeroArtist.text = song.Artist.Original ?? "Unknown Artist";

            var bandScore = ScoreContainer.GetBandHighScore(song.Hash);
            string scorePart = bandScore != null
                ? $"Best Band Score {bandScore.BandScore:N0}"
                : "Unplayed";
            int heroYear = ValidYear(song);
            string yearStr = heroYear > 0 ? $"{heroYear} {dot} " : string.Empty;
            _songFactsTxt.text = $"{yearStr}{FormatSongLength(song.SongLengthSeconds)} {dot} {scorePart}";

            // Runtime Key & Real Guitar Capo Card
            int tr = SongTransposeContainer.GetTransposeSemitones(song);
            var rgKind = LobbyInstrumentResolver.ClassifyRealGuitarBadge(song);
            bool smartCapoOptIn = YARG.Settings.SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            bool keepStandard = YARG.Settings.SettingsManager.Settings?.RealGuitarKeepStandardTuning?.Value ?? true;
            bool relFrets = YARG.Settings.SettingsManager.Settings?.RealGuitarCapoRelativeFrets?.Value ?? false;

            RealGuitarArrangement? rgArr = ResolveQuickplayRgArrangement(song);
            if (rgArr != null)
            {
                var plan = RealGuitarTranspose.ComputeForArrangement(rgArr, tr, keepStandard, smartCapoOptIn);
                _keyModePillTxt.text = plan.FormatModeLabel();
                _keyPrimaryTxt.text = $"{plan.FormatPhysicalCapoAction()} {dot} {plan.FormatDropPedalSummary()}";
                string virt = plan.FormatVirtualTuningBadge();
                _keySubTxt.text = !string.IsNullOrEmpty(virt)
                    ? virt
                    : (smartCapoOptIn ? "Move Physical Capo active · Click pill for Drop Pedal" : "Keep Capo (Drop Pedal) · Saved per song");
                _quickplayCapoStrip.SetVisible(true);
                int labCapo = plan.OriginalCapo > 0 ? plan.OriginalCapo : 4;
                _quickplayCapoStrip.Bind(
                    plan,
                    relFrets,
                    activeTrimCents: 0.0,
                    onOpenCapoLab: () => RealGuitarCapoLab10FtOverlay.Show(labCapo, tr, BindSongStage));
            }
            else
            {
                _keyModePillTxt.text = smartCapoOptIn ? "Move Physical Capo" : "Keep Capo (Drop Pedal)";
                string rgLabel = rgKind == RealGuitarChartKind.TabRealGuitar
                    ? "Tab Real Guitar 22"
                    : rgKind == RealGuitarChartKind.Rb3ProGuitar
                        ? "RB3 Pro Guitar"
                        : "All Pitched Stems & Vocals";
                _keyPrimaryTxt.text = tr == 0
                    ? $"Original Key (0 st) {dot} {rgLabel}"
                    : $"Drop Pedal {tr:+#;-#;0} st {dot} {rgLabel}";
                _keySubTxt.text = smartCapoOptIn
                    ? "Move Physical Capo active · Click pill for Drop Pedal"
                    : "Keep Capo (Drop Pedal) · Saved per song";
                _quickplayCapoStrip.SetVisible(false);
            }
            _keyStepperValTxt.text = tr == 0 ? "0 st" : $"{tr:+#;-#;0} st";

            // Charted Instruments 2x3 Grid (Connected bandmates highlighted first!)
            BindInstrumentsGrid(song, rgKind);

            bool isOnlineGuest = YARG.Online.OnlineSessionManager.IsClient;
            string ctaLabel = isOnlineGuest
                ? "Suggest Song to Host"
                : _queuedSetlist.Count > 0
                    ? $"Play Setlist ({_queuedSetlist.Count} Songs)"
                    : MusicLibraryMenu.LibraryMode == MusicLibraryMode.Practice
                        ? "Practice Song"
                        : "Play Song";
            _playCta.Bind(new FretActionButtonProps(ctaLabel, FretButtonVariant.PrimaryCyan, null, PlaySelectedOrSetlist, iconName: "play_arrow"));

            bool showSeparatePractice = !isOnlineGuest && MusicLibraryMenu.LibraryMode != MusicLibraryMode.Practice;
            _practiceBtn.gameObject.SetActive(showSeparatePractice);
        }

        private void BindInstrumentsGrid(SongEntry song, RealGuitarChartKind rgKind)
        {
            _instGridHost.DestroyChildren();

            var cards = new List<(string PartName, string WhoSub, int Intensity, bool IsConnected)>(6);

            // 1. Add Connected Local + Remote Bandmates first
            int activeConnectedCount = 0;
            foreach (var p in PlayerContainer.Players.Where(p => !p.Profile.IsBot))
            {
                var acc = AccountContainer.GetActiveAccount(p.Profile.Id);
                var chartedForSeat = LobbyInstrumentResolver.GetChartedInstrumentsForMode(
                    song,
                    p.Profile.GameMode,
                    p.Profile.CurrentInstrument,
                    p.Profile.PreferredInstrument);
                bool sup = chartedForSeat.Count > 0;
                Instrument eff = sup ? chartedForSeat[0] : p.Profile.CurrentInstrument;
                int diff = sup ? Mathf.Clamp(song[eff].Intensity, 1, 5) : 0;
                string part = sup ? LobbyInstrumentResolver.FormatFriendlyInstrumentLabel(eff) : LobbyInstrumentResolver.FormatSeatPartLabel(song, p.Profile);
                string playerName = acc?.DisplayName ?? p.Profile.Name;
                cards.Add((part, sup ? $"{playerName} · Connected" : $"{playerName} · Not Charted", diff, true));
                activeConnectedCount++;
            }

            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                foreach (var rs in YARG.Online.OnlineSessionManager.GetRemoteSeats())
                {
                    if (cards.Count >= 6) break;
                    bool sup = song.HasInstrument(rs.Instrument);
                    int diff = sup ? Mathf.Clamp(song[rs.Instrument].Intensity, 1, 5) : 0;
                    string part = LobbyInstrumentResolver.FormatFriendlyInstrumentLabel(rs.Instrument);
                    cards.Add((part, sup ? $"{rs.DisplayName} · Online" : $"{rs.DisplayName} · N/A", diff, true));
                    activeConnectedCount++;
                }
            }

            // 2. Fill remaining up to 6 slots with standard charted instrument overview
            string rgTitle = rgKind == RealGuitarChartKind.TabRealGuitar
                ? "Real Guitar 22"
                : rgKind == RealGuitarChartKind.Rb3ProGuitar
                    ? "RB3 Pro Guitar"
                    : "Real Guitar";
            int rgDiff = rgKind != RealGuitarChartKind.None ? Mathf.Clamp(LobbyInstrumentResolver.GetBestRealGuitarIntensity(song), 1, 5) : 0;

            var catalogParts = new (string Name, bool Has, int Diff)[]
            {
                (rgTitle, rgKind != RealGuitarChartKind.None, rgDiff),
                ("5-Fret Lead", song.HasInstrument(Instrument.FiveFretGuitar), song.HasInstrument(Instrument.FiveFretGuitar) ? Mathf.Clamp(song[Instrument.FiveFretGuitar].Intensity, 1, 5) : 0),
                ("Vocals", song.HasInstrument(Instrument.Vocals) || song.HasInstrument(Instrument.Harmony),
                    song.HasInstrument(Instrument.Vocals) ? Mathf.Clamp(song[Instrument.Vocals].Intensity, 1, 5)
                    : song.HasInstrument(Instrument.Harmony) ? Mathf.Clamp(song[Instrument.Harmony].Intensity, 1, 5) : 0),
                ("Pro Drums", song.HasInstrument(Instrument.ProDrums) || song.HasInstrument(Instrument.FourLaneDrums) || song.HasInstrument(Instrument.FiveLaneDrums),
                    song.HasInstrument(Instrument.ProDrums) ? Mathf.Clamp(song[Instrument.ProDrums].Intensity, 1, 5)
                    : song.HasInstrument(Instrument.FourLaneDrums) ? Mathf.Clamp(song[Instrument.FourLaneDrums].Intensity, 1, 5)
                    : song.HasInstrument(Instrument.FiveLaneDrums) ? Mathf.Clamp(song[Instrument.FiveLaneDrums].Intensity, 1, 5) : 0),
                ("5-Fret Bass", song.HasInstrument(Instrument.FiveFretBass), song.HasInstrument(Instrument.FiveFretBass) ? Mathf.Clamp(song[Instrument.FiveFretBass].Intensity, 1, 5) : 0),
                ("Keys / Harmony", song.HasInstrument(Instrument.Keys) || song.HasInstrument(Instrument.ProKeys) || song.HasInstrument(Instrument.Harmony),
                    song.HasInstrument(Instrument.ProKeys) ? Mathf.Clamp(song[Instrument.ProKeys].Intensity, 1, 5)
                    : song.HasInstrument(Instrument.Keys) ? Mathf.Clamp(song[Instrument.Keys].Intensity, 1, 5)
                    : song.HasInstrument(Instrument.Harmony) ? Mathf.Clamp(song[Instrument.Harmony].Intensity, 1, 5) : 0),
            };

            int totalCharted = catalogParts.Count(p => p.Has);
            foreach (var cp in catalogParts)
            {
                if (cards.Count >= 6) break;
                if (cards.Any(existing => string.Equals(existing.PartName, cp.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
                cards.Add((cp.Name, cp.Has ? "Charted · Open Seat" : "Not Charted", cp.Has ? cp.Diff : 0, false));
            }

            _instHeaderLeftTxt.text = $"Charted Instruments ({totalCharted} Available)";
            _instHeaderRightTxt.text = activeConnectedCount > 0
                ? $"{activeConnectedCount} Bandmate{(activeConnectedCount == 1 ? "" : "s")} Active"
                : "Open Seats";

            RectTransform? rowRt = null;
            for (int i = 0; i < cards.Count; i++)
            {
                if (i % 2 == 0)
                {
                    rowRt = MaterialLayout.CreateChild(_instGridHost, $"InstRow_{i / 2}");
                    MaterialLayout.SetLayout(rowRt, height: 64f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(rowRt, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
                }

                var (partName, whoSub, intensity, isConn) = cards[i];
                var cell = MaterialLayout.CreateSdfSurface(
                    rowRt!,
                    $"Inst_{i}",
                    isConn ? MaterialTokens.SurfaceContainerHigh : MaterialTokens.SurfaceContainer,
                    radius: 20f).rectTransform;
                MaterialLayout.SetLayout(cell, width: 100f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(cell, spacing: 10f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleLeft);

                var col = MaterialLayout.CreateChild(cell, "Col");
                MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f, minW: 0f);
                MaterialLayout.AddVLayout(col, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                var nm = MaterialLayout.CreateText(col, partName, 15.5f, intensity > 0 ? MaterialTokens.OnSurface : MaterialTokens.OnSurfaceMuted, FontWeight.Bold);
                MaterialLayout.SetLayout(nm, height: 20f, flexW: 1f, flexH: 0f);

                var wh = MaterialLayout.CreateText(col, whoSub, 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Regular);
                MaterialLayout.SetLayout(wh, height: 18f, flexW: 1f, flexH: 0f);

                var dotsRow = MaterialLayout.CreateChild(cell, "Dots");
                MaterialLayout.SetLayout(dotsRow, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(dotsRow, spacing: 5f, align: TextAnchor.MiddleRight);
                for (int d = 1; d <= 5; d++)
                {
                    bool on = d <= intensity;
                    Color dotCol = on
                        ? (isConn ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant)
                        : MaterialTokens.WithAlpha(MaterialTokens.OnSurface, 0.14f);
                    MaterialLayout.CreateStatusDot(dotsRow, dotCol, size: 9.5f);
                }
            }
        }

        private void StepSelectedSongKey(int deltaSemitones)
        {
            var song = SelectedSong;
            if (song == null) return;

            int cur = SongTransposeContainer.GetTransposeSemitones(song);
            int next = Mathf.Clamp(cur + deltaSemitones, -6, 6);
            if (next == cur) return;

            SongTransposeContainer.SetTransposeSemitones(
                song.Hash.ToString(),
                next,
                song.RealGuitarDefaultTranspose);
            BindWindowRows();
            BindSongStage();
        }

        private RealGuitarArrangement? ResolveQuickplayRgArrangement(SongEntry song)
        {
            string hashKey = song.Hash.ToString();
            if (_quickplayRgCache.TryGetValue(hashKey, out var cached))
            {
                return cached;
            }

            RealGuitarArrangement? resolved = null;
            var link = song.TryLoadRealGuitarLink();
            if (link != null && !string.IsNullOrEmpty(link.SourcePath) && System.IO.File.Exists(link.SourcePath))
            {
                try
                {
                    var arrs = RealGuitarArrangementFile.Load(link.SourcePath);
                    string? target = !string.IsNullOrEmpty(link.Guitar) ? link.Guitar : link.Rhythm;
                    resolved = !string.IsNullOrEmpty(target) ? RealGuitarLink.FindArrangement(arrs, target!) : null;
                    resolved ??= arrs.FirstOrDefault();
                }
                catch
                {
                    resolved = null;
                }
            }

            _quickplayRgCache[hashKey] = resolved;
            return resolved;
        }

        private void ToggleSmartCapoDefault()
        {
            if (YARG.Settings.SettingsManager.Settings == null) return;
            bool next = !YARG.Settings.SettingsManager.Settings.RealGuitarSmartCapoSubtraction.Value;
            YARG.Settings.SettingsManager.Settings.RealGuitarSmartCapoSubtraction.Value = next;
            YARG.Settings.SettingsManager.SaveSettings();
            BindSongStage();
        }

        private void LaunchPracticeForSelectedSong()
        {
            var song = SelectedSong;
            if (song == null || YARG.Online.OnlineSessionManager.IsClient) return;

            GlobalVariables.State = PersistentState.Default;
            GlobalVariables.State.IsPractice = true;
            GlobalVariables.State.CurrentSong = song;
            MenuManager.Instance.PushMenu(MenuManager.Menu.DifficultySelect);
        }

        private void BindFooter()
        {
            bool isOnlineGuest = YARG.Online.OnlineSessionManager.IsClient;
            var band = CouchSessionService.GetActiveBand();
            string dot = MaterialTokens.MidDot();
            string bandCaption = band != null ? $"Active Band: {band.BandName}" : FretShiftBranding.FooterAttribution;

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, isOnlineGuest ? "Suggest to Host" : (_queuedSetlist.Count > 0 ? "Play Setlist" : "Play Song"), OnFretGreen),
                    new FretHintItem(MaterialTokens.FretRedFill, !string.IsNullOrWhiteSpace(_searchQuery) ? "Clear Search" : "Main Menu", OnFretRed),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Search", OnFretOrange),
                    new FretHintItem(MaterialTokens.FretYellowFill, isOnlineGuest ? "Online Lobby" : "Queue Setlist", OnFretYellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Sort", OnFretBlue),
                },
                RightCaption = $"{bandCaption} {dot} {FretShiftBranding.DISPLAY_NAME}",
            });
        }

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta)
        {
            if (IsSearchFocused || _filteredSongs.Count == 0) return;
            _selectedGlobalIndex = ((_selectedGlobalIndex + delta) % _filteredSongs.Count + _filteredSongs.Count) % _filteredSongs.Count;
            ClampWindowToSelection();
            MaterialLayout.ResetHoverGuardForNewScreen();
            BindWindowRows();
            BindSongStage();
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (IsSearchFocused || _filteredSongs.Count == 0) return;
            _selectedGlobalIndex = Mathf.Clamp(_selectedGlobalIndex + delta * _visibleWindowSize, 0, _filteredSongs.Count - 1);
            ClampWindowToSelection();
            MaterialLayout.ResetHoverGuardForNewScreen();
            BindWindowRows();
            BindSongStage();
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            if (_filteredSongs.Count == 0) return false;
            int step = fastModifier ? _visibleWindowSize : 1;
            int target = Mathf.Clamp(_selectedGlobalIndex + direction * step, 0, _filteredSongs.Count - 1);
            if (target == _selectedGlobalIndex) return true;

            _selectedGlobalIndex = target;
            ClampWindowToSelection();
            MaterialLayout.ResetHoverGuardForNewScreen();
            BindWindowRows();
            BindSongStage();
            return true;
        }

        protected override void OnFretGreen()
        {
            if (IsSearchFocused) return;
            PlaySelectedOrSetlist();
        }

        protected override void OnFretRed()
        {
            if (IsSearchFocused || !string.IsNullOrWhiteSpace(_searchQuery))
            {
                ClearSearch();
                return;
            }

            if (_quickFilter != QuickplayQuickFilter.All)
            {
                _quickFilter = QuickplayQuickFilter.All;
                RefreshScreen();
                return;
            }

            base.OnFretRed();
        }

        protected override void OnFretYellow()
        {
            if (IsSearchFocused) return;
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
                return;
            }
            var song = SelectedSong;
            if (song == null) return;
            _queuedSetlist.Add(song);
            ToastManager.ToastSuccess($"Queued '{song.Name}' ({_queuedSetlist.Count} in Setlist)");
            BindTopControls();
            BindSongStage();
            BindFooter();
        }

        protected override void OnFretBlue()
        {
            if (IsSearchFocused) return;
            CycleSortMode();
        }

        protected override void OnFretOrange() => FocusSearchInput();

        private void FocusSearchInput()
        {
            if (_searchInput == null) return;
            _searchInput.ActivateInputField();
            _searchInput.Select();
            _searchPillBg.SetBorder(1.5f, MaterialTokens.PrimarySubtleRing);
        }

        private void ClearSearch()
        {
            _searchQuery = string.Empty;
            if (_searchInput != null)
            {
                _searchInput.SetTextWithoutNotify(string.Empty);
                _searchInput.DeactivateInputField();
            }
            _searchPillBg.SetBorder(0f, Color.clear);
            _selectedGlobalIndex = 0;
            RefreshScreen();
        }

        private void OnSearchInputChanged(string text)
        {
            _searchQuery = text ?? string.Empty;
            _selectedGlobalIndex = 0;
            RefreshScreen();
        }

        private void OnQuickFilterTabSelected(string tabId)
        {
            var match = QuickFilterTabs.FirstOrDefault(t => string.Equals(t.Id, tabId, StringComparison.OrdinalIgnoreCase));
            QuickplayQuickFilter next = string.IsNullOrEmpty(match.Id) ? QuickplayQuickFilter.All : match.Filter;
            if (_quickFilter == next)
            {
                return;
            }

            _quickFilter = next;
            _selectedGlobalIndex = 0;
            RefreshScreen();
        }

        private void CycleSortMode()
        {
            _sortMode = (SortMode) (((int) _sortMode + 1) % 4);
            RefreshScreen();
        }

        private void ToggleBandPlayableFilter()
        {
            _bandPlayableOnly = !_bandPlayableOnly;
            RefreshScreen();
        }

        private void ToggleSharedOnlineOnlyFilter()
        {
            _sharedOnlineOnly = !_sharedOnlineOnly;
            ToastManager.ToastInformation(_sharedOnlineOnly
                ? "Online Filter: Showing only songs owned by all connected bandmates."
                : "Online Filter: Showing full library with ownership badges.");
            RefreshScreen();
        }

        private void ToggleHideStockSongs()
        {
            FiltersMenu.HideYargStockSongs = !FiltersMenu.HideYargStockSongs;
            ToastManager.ToastInformation(FiltersMenu.HideYargStockSongs
                ? "Hide Upstream YARG Stock Songs: ON"
                : "Hide Upstream YARG Stock Songs: OFF");
            RefreshScreen();
        }

        private void PlaySelectedOrSetlist()
        {
            var song = SelectedSong;
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                if (song != null)
                {
                    YARG.Online.OnlineSessionManager.SuggestSongToHost(song);
                }
                return;
            }

            if (_queuedSetlist.Count == 0 && song == null)
            {
                return;
            }

            GlobalVariables.State = PersistentState.Default;
            GlobalVariables.State.IsPractice = MusicLibraryMenu.LibraryMode == MusicLibraryMode.Practice;

            if (_queuedSetlist.Count > 0)
            {
                Setlist.Reset();
                foreach (var s in _queuedSetlist)
                {
                    Setlist.Playlist.AddSong(s);
                }
                if (Setlist.TryStart(out var first))
                {
                    GlobalVariables.State.CurrentSong = first;
                    MenuManager.Instance.PushMenu(MenuManager.Menu.DifficultySelect);
                }
                return;
            }

            GlobalVariables.State.CurrentSong = song!;
            MenuManager.Instance.PushMenu(MenuManager.Menu.DifficultySelect);
        }

        private static string FormatSourceBadge(string? rawSource)
        {
            if (string.IsNullOrWhiteSpace(rawSource)) return "Custom";
            string s = rawSource!.Trim().ToUpperInvariant();
            if (s == "RB1") return "Rock Band 1";
            if (s == "RB2") return "Rock Band 2";
            if (s == "RB3") return "Rock Band 3";
            if (s.StartsWith("GH", StringComparison.Ordinal)) return s;
            if (s.EndsWith("DLC", StringComparison.Ordinal) && s.Length > 4) s = s[..^3];
            return s.Length > 10 ? s[..10] : s;
        }

        private static int ValidYear(SongEntry song)
        {
            return song.YearAsNumber > 0 && song.YearAsNumber < 3000 ? song.YearAsNumber : 0;
        }

        private static string FormatSongLength(double seconds)
        {
            if (seconds <= 0) return "--:--";
            int total = Mathf.RoundToInt((float) seconds);
            return $"{total / 60}:{total % 60:00}";
        }
    }
}
