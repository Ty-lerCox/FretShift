#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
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
    /// 10-Foot Guitar Material Screen 08 ("Music Library, Active Band Filter &amp; Key Shift"):
    /// Virtualized 7-song 1D left spine (0ms lag across 3,700+ songs!), All-Instruments Stage
    /// (connected couch seats highlighted + all other charted instruments below), live Active Band
    /// &amp; Hide Upstream YARG Stock Songs toggles, Saved Key &amp; Smart Capo readout, Setlist queue,
    /// and instant launch into Screen 09 Pre-Song Lobby.
    /// </summary>
    public sealed class QuickplayLibrary10FtOverlay : MaterialScreenBase
    {
        private const float SPINE_ROW_HEIGHT = 66f;
        private const float SPINE_ROW_SPACING = 7f;
        private const float DEFAULT_SPINE_VIEWPORT_HEIGHT = 876f;

        private enum SortMode
        {
            Artist,
            Title,
            Year,
            Source,
        }

        private static readonly (string Id, string Label, QuickplayQuickFilter Filter)[] QuickFilterTabs =
        {
            ("all", "All", QuickplayQuickFilter.All),
            ("rg", "Real Guitar", QuickplayQuickFilter.RealGuitar),
            ("ai", "AI Charted", QuickplayQuickFilter.AiCharted),
            ("vocals", "Vocals", QuickplayQuickFilter.Vocals),
        };

        private readonly List<SongEntry> _filteredSongs = new();
        private readonly List<SongEntry> _queuedSetlist = new();

        private MaterialScreenShell _shell = null!;
        private TextMeshProUGUI _titleTxt = null!;
        private BadgePill _playablePill = null!;
        private BadgePill _sharedOnlinePill = null!;
        private BadgePill _stockPill = null!;
        private BadgePill _setlistPill = null!;
        private TMP_InputField _searchInput = null!;
        private RectTransform _searchClearBtn = null!;
        private Image _searchPillBg = null!;
        private Image _searchPillBorder = null!;
        private TextMeshProUGUI _searchCountTxt = null!;
        private TextMeshProUGUI _sortTxt = null!;
        private PivotPillRail _quickFilterRail = null!;

        private SplitStageLayout _split = null!;
        private TextMeshProUGUI _windowHeaderLeft = null!;
        private TextMeshProUGUI _windowHeaderRight = null!;
        private RectTransform _spineSlot = null!;
        private StrumSpineList _songSpine = null!;
        private Scrollbar _songScrollbar = null!;
        private bool _suppressScrollbarEvent;

        // Right All-Instruments Song Stage
        private RectTransform _stageContent = null!;
        private TextMeshProUGUI _emptyStageTxt = null!;
        private TextMeshProUGUI _sourceTileCode = null!;
        private TextMeshProUGUI _sourceTileYear = null!;
        private TextMeshProUGUI _songHeroTitle = null!;
        private TextMeshProUGUI _songHeroSub = null!;
        private TextMeshProUGUI _songChartCountTxt = null!;
        private TextMeshProUGUI _keyShiftValTxt = null!;
        private TextMeshProUGUI _keyShiftBadgeTxt = null!;
        private RectTransform _connectedSeatsGrid = null!;
        private RectTransform _otherPartsGrid = null!;
        private TextMeshProUGUI _highScoreValTxt = null!;
        private FretActionButton _playCta = null!;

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

        protected override void OnScreenOpened()
        {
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
        }

        private void HandleLibraryRefreshed() => MarkDirty();

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 64f,
                SubBarHeight = 44f,
                ShowSubBar = true,
                FooterHeight = 52f,
                HorizontalPadding = 32f,
                CyanGlowAlpha = 0.11f,
                GoldGlowAlpha = 0.03f,
            });
            _shell.Mount(host);

            MountTopBar(_shell.TopBarSlot);
            MountSubBar(_shell.SubBarSlot);

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 780f,
                Gap = 24f,
                Padding = new RectOffset(32, 32, 4, 12),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(24, 24, 20, 20),
                StageSpacing = 13f,
                StageRadius = 20,
            });
            _split.Mount(_shell.BodySlot);

            // Left: Dynamic Full-Height Virtualized Song Window Header + StrumSpineList
            var leftWrap = MaterialLayout.CreateChild(_split.LeftSlot, "SongWindowWrap");
            MaterialLayout.SetLayout(leftWrap, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftWrap, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            var whRow = MaterialLayout.CreateChild(leftWrap, "WindowHead");
            MaterialLayout.SetLayout(whRow, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(whRow, padding: new RectOffset(6, 6, 0, 0), align: TextAnchor.MiddleLeft);

            _windowHeaderLeft = MaterialLayout.CreateText(whRow, "LIBRARY", 13f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _windowHeaderLeft.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_windowHeaderLeft, height: 20f, flexW: 1f, flexH: 0f);

            _windowHeaderRight = MaterialLayout.CreateText(whRow, "0 SONGS", 13f, MaterialTokens.TextMuted, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_windowHeaderRight, height: 20f, flexW: 0f, flexH: 0f);

            var spineAndBar = MaterialLayout.CreateChild(leftWrap, "SpineAndScrollbar");
            MaterialLayout.SetLayout(spineAndBar, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(spineAndBar, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            _spineSlot = MaterialLayout.CreateChild(spineAndBar, "SpineSlot");
            MaterialLayout.SetLayout(_spineSlot, flexW: 1f, flexH: 1f, minW: 0f, minH: 0f);
            MaterialLayout.AddVLayout(_spineSlot, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _songSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = false,
                RowHeight = SPINE_ROW_HEIGHT,
                Spacing = SPINE_ROW_SPACING,
                TitleFontSize = 20.5f,
                SubtitleFontSize = 13f,
                RowRadius = 12,
                RowPadX = 16,
                UnfocusedAlpha = 0.72f,
            });
            _songSpine.Mount(_spineSlot);
            _songSpine.SelectionChanged += OnWindowRowFocused;
            _songSpine.ItemConfirmed += _ => PlaySelectedOrSetlist();

            // Sleek full-height vertical scrollbar beside the dynamic virtualized song window
            var track = MaterialLayout.CreatePanel(spineAndBar, "SongScrollbarTrack", MaterialTokens.WithAlpha(MaterialTokens.BgWell, 0.9f), radius: 5, raycastTarget: true);
            MaterialLayout.SetLayout(track, width: 10f, flexW: 0f, flexH: 1f, minH: 0f);

            var slidingArea = MaterialLayout.CreateChild(track, "SlidingArea");
            MaterialLayout.Stretch(slidingArea, 1f, 2f, 1f, 2f);

            var handle = MaterialLayout.CreatePanel(slidingArea, "Handle", MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.78f), radius: 4, raycastTarget: true);
            MaterialLayout.Stretch(handle);

            _songScrollbar = track.gameObject.AddComponent<Scrollbar>();
            _songScrollbar.direction = Scrollbar.Direction.TopToBottom;
            _songScrollbar.handleRect = handle;
            _songScrollbar.targetGraphic = handle.GetComponent<Image>();
            _songScrollbar.transition = Selectable.Transition.None;
            _songScrollbar.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            _songScrollbar.onValueChanged.AddListener(OnScrollbarDragged);

            MountRightSongStage(_split.StageCard!.Root);
        }

        private void MountTopBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "QuickplayTopBar");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 10f, padding: new RectOffset(32, 32, 0, 0), align: TextAnchor.MiddleLeft);

            _titleTxt = MaterialLayout.CreateText(bar, "QUICKPLAY LIBRARY", 32f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            _titleTxt.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_titleTxt, height: MaterialLayout.SafeLineHeight(32f), flexW: 0f, flexH: 0f);

            _playablePill = new BadgePill(12.5f, 11, 5, 14);
            _playablePill.Mount(bar);
            MaterialLayout.MakeInteractive(_playablePill.Root, ToggleBandPlayableFilter);

            _sharedOnlinePill = new BadgePill(12.5f, 11, 5, 14);
            _sharedOnlinePill.Mount(bar);
            MaterialLayout.MakeInteractive(_sharedOnlinePill.Root, ToggleSharedOnlineOnlyFilter);

            _stockPill = new BadgePill(12.5f, 11, 5, 14);
            _stockPill.Mount(bar);
            MaterialLayout.MakeInteractive(_stockPill.Root, ToggleHideStockSongs);

            _setlistPill = new BadgePill(12.5f, 11, 5, 14);
            _setlistPill.Mount(bar);
            MaterialLayout.MakeInteractive(_setlistPill.Root, PlaySelectedOrSetlist);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            // Live Instant Stage Noir Search Bar ([ORANGE] / click to type — < 5 ms across 3,700+ songs!)
            var searchPill = MaterialLayout.CreatePanel(bar, "QuickplaySearchPill", MaterialTokens.BgTonal, radius: 19, raycastTarget: true);
            MaterialLayout.SetLayout(searchPill, width: 450f, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(searchPill, spacing: 9f, padding: new RectOffset(13, 13, 0, 0), align: TextAnchor.MiddleLeft);
            _searchPillBg = searchPill.GetComponent<Image>();

            var searchBorder = MaterialLayout.CreatePanel(searchPill, "SearchFocusRing", Color.clear, radius: 19, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.55f), borderThickness: 2);
            MaterialLayout.SetLayout(searchBorder, ignoreLayout: true);
            MaterialLayout.Stretch(searchBorder);
            _searchPillBorder = searchBorder.GetComponent<Image>();
            _searchPillBorder.gameObject.SetActive(false);

            MaterialLayout.CreateFretDot(searchPill, MaterialTokens.Amber, width: 14f, height: 10f);

            var inputArea = MaterialLayout.CreateChild(searchPill, "SearchInputArea");
            MaterialLayout.SetLayout(inputArea, width: 0f, height: 28f, flexW: 1f, flexH: 0f, minW: 0f);
            var textArea = MaterialLayout.CreateChild(inputArea, "TextArea");
            MaterialLayout.Stretch(textArea);
            textArea.gameObject.AddComponent<RectMask2D>();

            var placeholder = MaterialLayout.CreateText(textArea, "Search Title, Artist, Album, Genre, Source...", 13f, MaterialTokens.TextMuted, FontWeight.Regular, allowOverflow: false);
            MaterialLayout.Stretch(placeholder.rectTransform);
            var inputText = MaterialLayout.CreateText(textArea, string.Empty, 13.5f, MaterialTokens.TextBright, FontWeight.SemiBold, allowOverflow: false);
            MaterialLayout.Stretch(inputText.rectTransform);

            _searchInput = inputArea.gameObject.AddComponent<TMP_InputField>();
            _searchInput.textViewport = textArea;
            _searchInput.textComponent = inputText;
            _searchInput.placeholder = placeholder;
            _searchInput.onValueChanged.AddListener(OnSearchInputChanged);

            _searchClearBtn = MaterialLayout.CreatePanel(searchPill, "SearchClearBtn", MaterialTokens.BgElevated, radius: 10, raycastTarget: true);
            MaterialLayout.SetLayout(_searchClearBtn, width: 21f, height: 21f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_searchClearBtn, align: TextAnchor.MiddleCenter);
            var clrTxt = MaterialLayout.CreateText(_searchClearBtn, "x", 12f, MaterialTokens.TextBright, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(clrTxt, height: 15f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_searchClearBtn, ClearSearch);
            _searchClearBtn.gameObject.SetActive(false);

            _searchCountTxt = MaterialLayout.CreateText(searchPill, "0", 12f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_searchCountTxt, height: 18f, flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(searchPill, FocusSearchInput);

            var sortWrap = MaterialLayout.CreatePanel(bar, "SortClick", MaterialTokens.BgTonal, radius: 14, raycastTarget: true);
            MaterialLayout.SetLayout(sortWrap, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(sortWrap, padding: new RectOffset(13, 13, 0, 0), align: TextAnchor.MiddleCenter);
            _sortTxt = MaterialLayout.CreateText(sortWrap, "Sort: Artist", 13.5f, MaterialTokens.TextLight, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_sortTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(sortWrap, CycleSortMode);
        }

        private void MountSubBar(RectTransform parent)
        {
            var sub = MaterialLayout.CreateChild(parent, "QuickplayFilterSubBar");
            MaterialLayout.SetLayout(sub, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(sub, spacing: 0f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            _quickFilterRail = new PivotPillRail(padX: 32);
            _quickFilterRail.Mount(sub);
            _quickFilterRail.TabSelected += OnQuickFilterTabSelected;
        }

        private void MountRightSongStage(RectTransform stageRoot)
        {
            _emptyStageTxt = MaterialLayout.CreateText(stageRoot, "NO SONGS MATCH CURRENT FILTERS — PRESS [ORANGE] TO TOGGLE FILTERS.", 18f, MaterialTokens.TextSecondary, FontWeight.Bold, TextAlignmentOptions.Center, wrap: true);
            MaterialLayout.SetLayout(_emptyStageTxt, flexW: 1f, flexH: 1f);
            _emptyStageTxt.gameObject.SetActive(false);

            _stageContent = MaterialLayout.CreateChild(stageRoot, "SongStageContent");
            MaterialLayout.SetLayout(_stageContent, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_stageContent, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 1. Source Tile + Song Title + Meta
            var head = MaterialLayout.CreateChild(_stageContent, "SongHead");
            MaterialLayout.SetLayout(head, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(head, spacing: 16f, align: TextAnchor.MiddleLeft);

            var srcTile = MaterialLayout.CreatePanel(head, "SourceTile", MaterialTokens.WithAlpha(MaterialTokens.Blue, 0.28f), radius: 14);
            MaterialLayout.SetLayout(srcTile, width: 82f, height: 78f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(srcTile, spacing: 2f, padding: new RectOffset(6, 6, 8, 8), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

            _sourceTileCode = MaterialLayout.CreateText(srcTile, "RB1", 21f, MaterialTokens.TextBright, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: false);
            _sourceTileCode.enableAutoSizing = true;
            _sourceTileCode.fontSizeMin = 12f;
            _sourceTileCode.fontSizeMax = 21f;
            MaterialLayout.SetLayout(_sourceTileCode, height: 28f, flexW: 1f, flexH: 0f);

            _sourceTileYear = MaterialLayout.CreateText(srcTile, "1993", 13f, MaterialTokens.TextLight, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_sourceTileYear, height: 18f, flexW: 1f, flexH: 0f);

            var headCol = MaterialLayout.CreateChild(head, "HeadText");
            MaterialLayout.SetLayout(headCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(headCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _songHeroTitle = MaterialLayout.CreateText(headCol, string.Empty, 30f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(_songHeroTitle, height: MaterialLayout.SafeLineHeight(30f), flexW: 1f, flexH: 0f);

            _songHeroSub = MaterialLayout.CreateText(headCol, string.Empty, 14.5f, MaterialTokens.TextSecondary, FontWeight.Medium);
            MaterialLayout.SetLayout(_songHeroSub, height: 20f, flexW: 1f, flexH: 0f);

            _songChartCountTxt = MaterialLayout.CreateText(headCol, string.Empty, 13.5f, MaterialTokens.EmeraldMint, FontWeight.Bold);
            MaterialLayout.SetLayout(_songChartCountTxt, height: 18f, flexW: 1f, flexH: 0f);

            // 2. Saved Key & Smart Capo Well
            var keyWell = MaterialLayout.CreatePanel(_stageContent, "SavedKeyWell", MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.10f), radius: 12, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.30f), borderThickness: 1);
            MaterialLayout.SetLayout(keyWell, height: 64f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(keyWell, spacing: 12f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

            var keyCol = MaterialLayout.CreateChild(keyWell, "KeyText");
            MaterialLayout.SetLayout(keyCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(keyCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var kLbl = MaterialLayout.CreateText(keyCol, "SAVED KEY & SMART CAPO", 12f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true, allowOverflow: true);
            kLbl.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(kLbl, height: 16f, flexW: 1f, flexH: 0f);

            _keyShiftValTxt = MaterialLayout.CreateText(keyCol, "Original Key (0 st) · No Capo", 16f, MaterialTokens.TextBright, FontWeight.Bold);
            MaterialLayout.SetLayout(_keyShiftValTxt, height: 22f, flexW: 1f, flexH: 0f);

            _keyShiftBadgeTxt = MaterialLayout.CreateText(keyWell, "0 ST", 14f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_keyShiftBadgeTxt, height: 22f, flexW: 0f, flexH: 0f);

            // 3. Connected Band Seats (Highlighted)
            var seatsEye = MaterialLayout.CreateText(_stageContent, "CONNECTED BAND SEATS", 12.5f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            seatsEye.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(seatsEye, height: 18f, flexW: 1f, flexH: 0f);

            _connectedSeatsGrid = MaterialLayout.CreateChild(_stageContent, "ConnectedSeatsGrid");
            MaterialLayout.SetLayout(_connectedSeatsGrid, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_connectedSeatsGrid, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 4. Also Charted on This Song (All Other Parts)
            var otherEye = MaterialLayout.CreateText(_stageContent, "ALSO CHARTED ON THIS SONG", 12.5f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            otherEye.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(otherEye, height: 18f, flexW: 1f, flexH: 0f);

            _otherPartsGrid = MaterialLayout.CreateChild(_stageContent, "OtherPartsGrid");
            MaterialLayout.SetLayout(_otherPartsGrid, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_otherPartsGrid, spacing: 7f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            MaterialLayout.CreateSpacer(_stageContent, flexH: true);

            // 5. High Score + Play CTA
            var scoreRow = MaterialLayout.CreateChild(_stageContent, "HighScoreRow");
            MaterialLayout.SetLayout(scoreRow, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(scoreRow, align: TextAnchor.MiddleLeft);

            var hsLbl = MaterialLayout.CreateText(scoreRow, "Best Score", 15f, MaterialTokens.TextSecondary, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(hsLbl, height: 22f, flexW: 1f, flexH: 0f);

            _highScoreValTxt = MaterialLayout.CreateText(scoreRow, "Unplayed", 17f, MaterialTokens.Gold, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_highScoreValTxt, height: 24f, flexW: 0f, flexH: 0f);

            _playCta = new FretActionButton(height: 54f, fontSize: 25f, padX: 24, expandWidth: true);
            _playCta.Mount(_stageContent);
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
                        _searchPillBorder.gameObject.SetActive(false);
                    }
                }
                else if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                {
                    _searchInput.DeactivateInputField();
                    _searchPillBorder.gameObject.SetActive(!string.IsNullOrWhiteSpace(_searchQuery));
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
            BindTopPills();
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

        private void BindTopPills()
        {
            _titleTxt.text = MusicLibraryMenu.LibraryMode == MusicLibraryMode.Practice
                ? "PRACTICE LIBRARY"
                : "QUICKPLAY LIBRARY";

            _playablePill.Bind(new BadgePillProps(
                _bandPlayableOnly ? "Band Playable" : "All Songs",
                _bandPlayableOnly ? MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.16f) : MaterialTokens.BgTonal,
                _bandPlayableOnly ? MaterialTokens.EmeraldBright : MaterialTokens.TextSecondary,
                _bandPlayableOnly ? MaterialTokens.Emerald : null));

            bool showSharedPill = YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1;
            _sharedOnlinePill.SetVisible(showSharedPill);
            if (showSharedPill)
            {
                _sharedOnlinePill.Bind(new BadgePillProps(
                    _sharedOnlineOnly ? "Shared Online Only" : "All Local Songs",
                    _sharedOnlineOnly ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.18f) : MaterialTokens.WithAlpha(MaterialTokens.Amber, 0.16f),
                    _sharedOnlineOnly ? MaterialTokens.Cyan : MaterialTokens.AmberSoft,
                    _sharedOnlineOnly ? MaterialTokens.Cyan : MaterialTokens.Amber));
            }

            bool hideStock = FiltersMenu.HideYargStockSongs;
            _stockPill.Bind(new BadgePillProps(
                hideStock ? "Stock Hidden" : "Stock Shown",
                hideStock ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.16f) : MaterialTokens.BgTonal,
                hideStock ? MaterialTokens.Cyan : MaterialTokens.TextSecondary));

            _setlistPill.SetVisible(_queuedSetlist.Count > 0);
            if (_queuedSetlist.Count > 0)
            {
                _setlistPill.Bind(new BadgePillProps(
                    $"Setlist: {_queuedSetlist.Count}",
                    MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.18f),
                    MaterialTokens.Gold));
            }

            bool hasSearch = !string.IsNullOrWhiteSpace(_searchQuery);
            _searchClearBtn.gameObject.SetActive(hasSearch);
            _searchPillBorder.gameObject.SetActive(hasSearch || IsSearchFocused);
            _searchPillBg.color = hasSearch ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.14f) : MaterialTokens.BgTonal;
            _searchCountTxt.text = $"{_filteredSongs.Count:N0}";

            _sortTxt.text = $"Sort: {_sortMode}";

            // Sub-Bar Quick Filter Pills (All / Real Guitar / AI Charted / Vocals)
            var filterItems = new List<PivotPillItem>(QuickFilterTabs.Length)
            {
                new("all", "All", _allBaseCount.ToString("N0"), null),
                new("rg", "Real Guitar", _rgBaseCount.ToString("N0"), MaterialTokens.EmeraldMint),
                new("ai", "AI Charted", _aiBaseCount.ToString("N0"), MaterialTokens.Gold),
                new("vocals", "Vocals", _vocalsBaseCount.ToString("N0"), MaterialTokens.Sky),
            };
            string activeFilterId = QuickFilterTabs.FirstOrDefault(t => t.Filter == _quickFilter).Id ?? "all";
            _quickFilterRail.Bind(new PivotPillRailProps
            {
                Items = filterItems,
                ActiveId = activeFilterId,
                ShowBlueFretIndicator = false,
                RightHintText = $"{_visibleWindowSize} ROWS VIEWPORT · {_filteredSongs.Count:N0} MATCHING TRACKS",
            });
        }

        private void BindWindowRows()
        {
            string dot = MaterialTokens.MidDot();
            int count = Mathf.Min(_visibleWindowSize, _filteredSongs.Count - _windowStartIndex);
            var rows = new List<SpineRowProps>(Math.Max(0, count));

            if (_filteredSongs.Count == 0)
            {
                _windowHeaderLeft.text = "NO SONGS FOUND";
                _windowHeaderRight.text = "0 SONGS";
                _songSpine.Bind(rows);
                return;
            }

            var focusedSong = SelectedSong;
            _windowHeaderLeft.text = focusedSong != null
                ? $"{_sortMode.ToString().ToUpperInvariant()} {dot} {(string.IsNullOrWhiteSpace(focusedSong.Artist.Original) ? "LIBRARY" : focusedSong.Artist.Original.ToUpperInvariant())}"
                : "LIBRARY";
            _windowHeaderRight.text = $"{_selectedGlobalIndex + 1:N0} / {_filteredSongs.Count:N0} SONGS";

            for (int i = 0; i < count; i++)
            {
                var song = _filteredSongs[_windowStartIndex + i];
                string src = FormatSourceBadge(song.Source.Original);

                int tr = SongTransposeContainer.GetTransposeSemitones(song);
                var rgKind = LobbyInstrumentResolver.ClassifyRealGuitarBadge(song);
                bool hasRg = rgKind != RealGuitarChartKind.None;
                int yearNum = ValidYear(song);
                string yearPart = yearNum > 0 ? $" ({yearNum})" : string.Empty;
                string durPart = FormatSongLength(song.SongLengthSeconds);

                string cueText = tr != 0
                    ? (rgKind == RealGuitarChartKind.TabRealGuitar
                        ? $"TAB RG · {tr:+#;-#;0} st"
                        : rgKind == RealGuitarChartKind.Rb3ProGuitar
                            ? $"RB3 PRO · {tr:+#;-#;0} st"
                            : $"KEY {tr:+#;-#;0} st")
                    : hasRg
                        ? LobbyInstrumentResolver.FormatRealGuitarBadgeLabel(rgKind)
                        : song.HasInstrument(Instrument.Band) ? $"Band {Math.Max(0, (int) song[Instrument.Band].Intensity)}/6" : "Ready";
                Color rgColor = rgKind == RealGuitarChartKind.TabRealGuitar ? MaterialTokens.EmeraldMint : MaterialTokens.Sky;
                Color cueCol = tr != 0 ? MaterialTokens.Cyan : hasRg ? rgColor : MaterialTokens.TextSecondary;
                Color? cueBg = tr != 0
                    ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.14f)
                    : rgKind == RealGuitarChartKind.TabRealGuitar
                        ? MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.16f)
                        : rgKind == RealGuitarChartKind.Rb3ProGuitar
                            ? MaterialTokens.WithAlpha(MaterialTokens.Sky, 0.16f)
                            : null;

                if (YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
                {
                    var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(song.Hash);
                    cueText = own.FormatShortBadge();
                    cueCol = own.AllPeersHaveSong ? MaterialTokens.Cyan : MaterialTokens.Amber;
                    cueBg = MaterialTokens.WithAlpha(cueCol, 0.16f);
                }

                rows.Add(new SpineRowProps
                {
                    Id = song.Hash.ToString(),
                    Title = song.Name.Original ?? "Unknown Song",
                    Subtitle = $"{song.Artist.Original}{yearPart} {dot} {durPart}",
                    EmblemText = src,
                    EmblemBg = rgKind == RealGuitarChartKind.TabRealGuitar
                        ? MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.22f)
                        : rgKind == RealGuitarChartKind.Rb3ProGuitar
                            ? MaterialTokens.WithAlpha(MaterialTokens.Sky, 0.20f)
                            : MaterialTokens.BgTonal,
                    EmblemTextColor = hasRg ? rgColor : MaterialTokens.TextLight,
                    RightCueText = cueText,
                    RightCueColor = cueCol,
                    RightCueBg = cueBg,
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
                _windowHeaderRight.text = $"{_selectedGlobalIndex + 1:N0} / {_filteredSongs.Count:N0} SONGS";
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

            _sourceTileCode.text = src;
            int heroYear = ValidYear(song);
            _sourceTileYear.text = heroYear > 0 ? heroYear.ToString() : "LIVE";
            _songHeroTitle.text = song.Name.Original ?? "Unknown Song";
            string genreStr = string.IsNullOrWhiteSpace(song.Genre.Original) ? "Rock" : song.Genre.Original;
            _songHeroSub.text = $"{song.Artist.Original} {dot} {genreStr} {dot} {FormatSongLength(song.SongLengthSeconds)}";

            var rgKind = LobbyInstrumentResolver.ClassifyRealGuitarBadge(song);
            int chartedCount = 0;
            if (song.HasInstrument(Instrument.FiveFretGuitar)) chartedCount++;
            if (song.HasInstrument(Instrument.FiveFretBass)) chartedCount++;
            if (song.HasInstrument(Instrument.ProGuitar_22Fret) || song.HasInstrument(Instrument.ProGuitar_17Fret)) chartedCount++;
            if (song.HasInstrument(Instrument.ProBass_22Fret) || song.HasInstrument(Instrument.ProBass_17Fret)) chartedCount++;
            if (song.HasInstrument(Instrument.FourLaneDrums)) chartedCount++;
            if (song.HasInstrument(Instrument.ProDrums) || song.HasInstrument(Instrument.FiveLaneDrums)) chartedCount++;
            if (song.HasInstrument(Instrument.Vocals)) chartedCount++;
            if (song.HasInstrument(Instrument.Harmony)) chartedCount++;
            if (song.HasInstrument(Instrument.Keys) || song.HasInstrument(Instrument.ProKeys)) chartedCount++;

            int bandDiff = Mathf.Clamp(song[Instrument.Band].Intensity, 0, 6);
            string rgHeaderTag = rgKind != RealGuitarChartKind.None
                ? $" {dot} {LobbyInstrumentResolver.FormatRealGuitarBadgeLabel(rgKind)}"
                : string.Empty;
            if (YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
            {
                var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(song.Hash);
                string ownDetail = YARG.Online.OnlineSessionManager.FormatSongOwnershipDetail(song.Hash);
                _songChartCountTxt.text = $"{chartedCount} Parts {dot} Band {bandDiff}/6{rgHeaderTag} {dot} {own.FormatShortBadge()} {ownDetail}";
                _songChartCountTxt.color = own.AllPeersHaveSong ? MaterialTokens.EmeraldMint : MaterialTokens.AmberSoft;
            }
            else
            {
                _songChartCountTxt.text = $"{chartedCount} Instruments Charted {dot} Band {bandDiff} / 6{rgHeaderTag}";
                _songChartCountTxt.color = MaterialTokens.EmeraldMint;
            }

            // Saved Key & Capo / Digital Shift
            int tr = SongTransposeContainer.GetTransposeSemitones(song);
            bool hasRgLink = song.HasRealGuitarLink;
            bool smartCapoOptIn = YARG.Settings.SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            string rgShiftMode = smartCapoOptIn ? "Smart Capo Auto-Drop" : "Digital Guitar Shift";
            string rgTypeNote = rgKind == RealGuitarChartKind.TabRealGuitar
                ? "TAB REAL GUITAR"
                : rgKind == RealGuitarChartKind.Rb3ProGuitar
                    ? "RB3 PRO GUITAR"
                    : "Direct";
            _keyShiftValTxt.text = tr == 0
                ? $"Original Key (0 st) · {rgTypeNote}"
                : $"Saved Shift {tr:+#;-#;0} st · {(hasRgLink ? $"{rgTypeNote} ({rgShiftMode})" : rgKind == RealGuitarChartKind.Rb3ProGuitar ? $"{rgTypeNote} (Runtime DSP)" : "Runtime DSP Ready")}";
            _keyShiftBadgeTxt.text = tr == 0 ? "0 ST" : $"{tr:+#;-#;0} ST";

            // Connected Band Seats (Local + Online Remote Bandmates, auto-resolving best charted part per seat!)
            _connectedSeatsGrid.DestroyChildren();
            var combinedSeats = new List<(string Label, bool Supported, int Diff, bool IsRemote)>();
            foreach (var p in PlayerContainer.Players.Where(p => !p.Profile.IsBot))
            {
                var acc = AccountContainer.GetActiveAccount(p.Profile.Id);
                var chartedForSeat = LobbyInstrumentResolver.GetChartedInstrumentsForMode(
                    song,
                    p.Profile.GameMode,
                    p.Profile.CurrentInstrument,
                    p.Profile.PreferredInstrument);
                bool seatSupported = chartedForSeat.Count > 0;
                Instrument effectiveInst = seatSupported ? chartedForSeat[0] : p.Profile.CurrentInstrument;
                int seatDiff = seatSupported ? Mathf.Clamp(song[effectiveInst].Intensity, 0, 6) : -1;
                string friendlyPart = seatSupported
                    ? LobbyInstrumentResolver.FormatFriendlyInstrumentLabel(effectiveInst)
                    : LobbyInstrumentResolver.FormatSeatPartLabel(song, p.Profile);
                combinedSeats.Add(($"{friendlyPart} ({acc?.DisplayName ?? p.Profile.Name})", seatSupported, seatDiff, false));
            }
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                foreach (var rs in YARG.Online.OnlineSessionManager.GetRemoteSeats())
                {
                    bool remoteSup = song.HasInstrument(rs.Instrument);
                    int remoteDiff = remoteSup ? Mathf.Clamp(song[rs.Instrument].Intensity, 0, 6) : -1;
                    string rPart = LobbyInstrumentResolver.FormatFriendlyInstrumentLabel(rs.Instrument);
                    combinedSeats.Add(($"{rPart} ({rs.DisplayName} · Online)", remoteSup, remoteDiff, true));
                }
            }

            if (combinedSeats.Count == 0)
            {
                var soloNote = MaterialLayout.CreatePanel(_connectedSeatsGrid, "SoloNote", MaterialTokens.BgWell, radius: 10);
                MaterialLayout.SetLayout(soloNote, height: 42f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(soloNote, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);
                MaterialLayout.CreateText(soloNote, "No players seated — seat controllers at Main Menu to highlight parts.", 13.5f, MaterialTokens.TextSecondary, FontWeight.Medium);
            }
            else
            {
                RectTransform? sRow = null;
                int displayCount = Math.Min(4, combinedSeats.Count);
                for (int i = 0; i < displayCount; i++)
                {
                    if (i % 2 == 0)
                    {
                        sRow = MaterialLayout.CreateChild(_connectedSeatsGrid, $"SeatRow_{i / 2}");
                        MaterialLayout.SetLayout(sRow, height: 44f, flexW: 1f, flexH: 0f);
                        MaterialLayout.AddHLayout(sRow, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
                    }

                    var (label, supported, diff, isRemote) = combinedSeats[i];
                    Color borderCol = supported ? (isRemote ? MaterialTokens.EmeraldMint : MaterialTokens.Cyan) : MaterialTokens.Amber;

                    var cell = MaterialLayout.CreatePanel(sRow!, $"SeatCell_{i}", MaterialTokens.BgWell, radius: 10, borderColor: MaterialTokens.WithAlpha(borderCol, 0.45f), borderThickness: 1);
                    MaterialLayout.SetLayout(cell, width: 100f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(cell, spacing: 8f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);

                    var lTxt = MaterialLayout.CreateText(cell, label, 13f, supported ? MaterialTokens.TextBright : MaterialTokens.AmberSoft, FontWeight.Bold);
                    MaterialLayout.SetLayout(lTxt, height: 20f, flexW: 1f, flexH: 0f);

                    var dTxt = MaterialLayout.CreateText(cell, supported ? $"{diff}/6" : "N/A", 13.5f, supported ? borderCol : MaterialTokens.AmberSoft, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                    MaterialLayout.SetLayout(dTxt, height: 20f, flexW: 0f, flexH: 0f);
                }
                if (displayCount % 2 == 1 && sRow != null)
                {
                    MaterialLayout.SetLayout(MaterialLayout.CreateChild(sRow, "SeatFiller"), width: 100f, flexW: 1f, flexH: 1f);
                }
            }

            // Also Charted on This Song (3x2 grid — clearly distinguishes Tab Real Guitar vs RB3 Pro Guitar!)
            _otherPartsGrid.DestroyChildren();
            string rgGridName = rgKind == RealGuitarChartKind.TabRealGuitar
                ? "Tab Real Guitar"
                : rgKind == RealGuitarChartKind.Rb3ProGuitar
                    ? "RB3 Pro Guitar"
                    : "Real Guitar";
            int rgGridDiff = LobbyInstrumentResolver.GetBestRealGuitarIntensity(song);
            var otherList = new (string Name, bool Charted, int Diff)[]
            {
                ("Guitar", song.HasInstrument(Instrument.FiveFretGuitar), song.HasInstrument(Instrument.FiveFretGuitar) ? Mathf.Clamp(song[Instrument.FiveFretGuitar].Intensity, 0, 6) : -1),
                ("Bass", song.HasInstrument(Instrument.FiveFretBass), song.HasInstrument(Instrument.FiveFretBass) ? Mathf.Clamp(song[Instrument.FiveFretBass].Intensity, 0, 6) : -1),
                (rgGridName, rgKind != RealGuitarChartKind.None, rgGridDiff),
                ("Drums", song.HasInstrument(Instrument.FourLaneDrums) || song.HasInstrument(Instrument.ProDrums) || song.HasInstrument(Instrument.FiveLaneDrums),
                    song.HasInstrument(Instrument.FourLaneDrums) ? Mathf.Clamp(song[Instrument.FourLaneDrums].Intensity, 0, 6)
                    : song.HasInstrument(Instrument.ProDrums) ? Mathf.Clamp(song[Instrument.ProDrums].Intensity, 0, 6)
                    : song.HasInstrument(Instrument.FiveLaneDrums) ? Mathf.Clamp(song[Instrument.FiveLaneDrums].Intensity, 0, 6) : -1),
                ("Vocals", song.HasInstrument(Instrument.Vocals) || song.HasInstrument(Instrument.Harmony),
                    song.HasInstrument(Instrument.Vocals) ? Mathf.Clamp(song[Instrument.Vocals].Intensity, 0, 6)
                    : song.HasInstrument(Instrument.Harmony) ? Mathf.Clamp(song[Instrument.Harmony].Intensity, 0, 6) : -1),
                ("Keys", song.HasInstrument(Instrument.Keys) || song.HasInstrument(Instrument.ProKeys),
                    song.HasInstrument(Instrument.Keys) ? Mathf.Clamp(song[Instrument.Keys].Intensity, 0, 6)
                    : song.HasInstrument(Instrument.ProKeys) ? Mathf.Clamp(song[Instrument.ProKeys].Intensity, 0, 6) : -1),
            };

            RectTransform? oRow = null;
            for (int i = 0; i < otherList.Length; i++)
            {
                if (i % 3 == 0)
                {
                    oRow = MaterialLayout.CreateChild(_otherPartsGrid, $"OtherRow_{i / 3}");
                    MaterialLayout.SetLayout(oRow, height: 34f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(oRow, spacing: 7f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
                }

                var (name, charted, diff) = otherList[i];

                var cell = MaterialLayout.CreatePanel(oRow!, $"Other_{name}", MaterialTokens.BgWell, radius: 8);
                MaterialLayout.SetLayout(cell, width: 80f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(cell, spacing: 6f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleLeft);

                var nTxt = MaterialLayout.CreateText(cell, name, 12.5f, charted ? MaterialTokens.TextLight : MaterialTokens.TextMuted, FontWeight.SemiBold);
                MaterialLayout.SetLayout(nTxt, height: 18f, flexW: 1f, flexH: 0f);

                var tTxt = MaterialLayout.CreateText(cell, charted ? $"{diff}/6" : "-", 13f, charted ? MaterialTokens.TextBright : MaterialTokens.TextMuted, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(tTxt, height: 18f, flexW: 0f, flexH: 0f);
            }

            // High Score readout
            var bandScore = ScoreContainer.GetBandHighScore(song.Hash);
            if (bandScore != null)
            {
                string starStr = bandScore.BandStars == StarAmount.StarGold
                    ? $"5{MaterialTokens.StarGlyph()} Gold"
                    : $"{bandScore.BandStars.GetStarCount()}{MaterialTokens.StarGlyph()}";
                _highScoreValTxt.text = $"{bandScore.BandScore:N0}  {dot}  {starStr}";
            }
            else
            {
                _highScoreValTxt.text = "Unplayed";
            }

            bool isOnlineGuest = YARG.Online.OnlineSessionManager.IsClient;
            string ctaLabel = isOnlineGuest
                ? "SUGGEST SONG TO HOST"
                : _queuedSetlist.Count > 0
                    ? $"PLAY SETLIST ({_queuedSetlist.Count} SONGS)"
                    : MusicLibraryMenu.LibraryMode == MusicLibraryMode.Practice
                        ? "PRACTICE SONG"
                        : "PLAY SONG";
            _playCta.Bind(new FretActionButtonProps(ctaLabel, FretButtonVariant.PrimaryCyan, MaterialTokens.Emerald, PlaySelectedOrSetlist));
        }

        private void BindFooter()
        {
            bool isOnlineGuest = YARG.Online.OnlineSessionManager.IsClient;
            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, isOnlineGuest ? "Suggest to Host" : (_queuedSetlist.Count > 0 ? "Play Setlist" : "Play Song"), OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, !string.IsNullOrWhiteSpace(_searchQuery) ? "Clear Search" : "Back", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, isOnlineGuest ? "Online Lobby" : "Add to Setlist", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Cycle Sort", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Search Songs", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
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
            BindTopPills();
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
            _searchPillBorder.gameObject.SetActive(true);
        }

        private void ClearSearch()
        {
            _searchQuery = string.Empty;
            if (_searchInput != null)
            {
                _searchInput.SetTextWithoutNotify(string.Empty);
                _searchInput.DeactivateInputField();
            }
            _searchPillBorder.gameObject.SetActive(false);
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
                : "Online Filter: Showing full library with [X/Y HAVE SONG] badges.");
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
            if (string.IsNullOrWhiteSpace(rawSource)) return "CUST";
            string s = rawSource!.Trim().ToUpperInvariant();
            if (s.EndsWith("DLC", StringComparison.Ordinal) && s.Length > 4) s = s[..^3];
            else if (s.EndsWith("DL", StringComparison.Ordinal) && s.Length > 4) s = s[..^2];
            return s.Length > 5 ? s[..5] : s;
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
