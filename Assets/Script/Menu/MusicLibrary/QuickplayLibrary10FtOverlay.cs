#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Game;
using YARG.Core.Song;
using YARG.Helpers.Extensions;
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
        private const int VISIBLE_WINDOW_SIZE = 7;

        private enum SortMode
        {
            Artist,
            Title,
            Year,
            Source,
        }

        private readonly List<SongEntry> _filteredSongs = new();
        private readonly List<SongEntry> _queuedSetlist = new();

        private MaterialScreenShell _shell = null!;
        private TextMeshProUGUI _titleTxt = null!;
        private BadgePill _playablePill = null!;
        private BadgePill _sharedOnlinePill = null!;
        private BadgePill _stockPill = null!;
        private BadgePill _setlistPill = null!;
        private TextMeshProUGUI _sortTxt = null!;

        private SplitStageLayout _split = null!;
        private TextMeshProUGUI _windowHeaderLeft = null!;
        private TextMeshProUGUI _windowHeaderRight = null!;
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
        private bool _bandPlayableOnly = true;
        private bool _sharedOnlineOnly = true;
        private int _selectedGlobalIndex;
        private int _windowStartIndex;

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
                TopBarHeight = 68f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 32f,
                CyanGlowAlpha = 0.11f,
                GoldGlowAlpha = 0.03f,
            });
            _shell.Mount(host);

            MountTopBar(_shell.TopBarSlot);

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 780f,
                Gap = 24f,
                Padding = new RectOffset(32, 32, 4, 14),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(24, 24, 22, 22),
                StageSpacing = 14f,
                StageRadius = 20,
            });
            _split.Mount(_shell.BodySlot);

            // Left: Virtualized 7-Song Window Header + StrumSpineList
            var leftWrap = MaterialLayout.CreateChild(_split.LeftSlot, "SongWindowWrap");
            MaterialLayout.SetLayout(leftWrap, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftWrap, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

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

            var spineSlot = MaterialLayout.CreateChild(spineAndBar, "SpineSlot");
            MaterialLayout.SetLayout(spineSlot, flexW: 1f, flexH: 1f, minW: 0f, minH: 0f);
            MaterialLayout.AddVLayout(spineSlot, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _songSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = false,
                RowHeight = 76f,
                Spacing = 9f,
                TitleFontSize = 22f,
                SubtitleFontSize = 13.5f,
                RowRadius = 13,
                RowPadX = 18,
                UnfocusedAlpha = 0.72f,
            });
            _songSpine.Mount(spineSlot);
            _songSpine.SelectionChanged += OnWindowRowFocused;
            _songSpine.ItemConfirmed += _ => PlaySelectedOrSetlist();

            // Sleek vertical scrollbar beside the virtualized 7-song window (visual indicator + click/drag jump)
            var track = MaterialLayout.CreatePanel(spineAndBar, "SongScrollbarTrack", MaterialTokens.WithAlpha(MaterialTokens.BgWell, 0.9f), radius: 5, raycastTarget: true);
            MaterialLayout.SetLayout(track, width: 10f, height: 586f, flexW: 0f, flexH: 0f);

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
            MaterialLayout.AddHLayout(bar, spacing: 12f, padding: new RectOffset(32, 32, 0, 0), align: TextAnchor.MiddleLeft);

            _titleTxt = MaterialLayout.CreateText(bar, "QUICKPLAY LIBRARY", 36f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            _titleTxt.characterSpacing = 1.8f;
            MaterialLayout.SetLayout(_titleTxt, height: MaterialLayout.SafeLineHeight(36f), flexW: 0f, flexH: 0f);

            _playablePill = new BadgePill(13.5f, 13, 5, 16);
            _playablePill.Mount(bar);
            MaterialLayout.MakeInteractive(_playablePill.Root, ToggleBandPlayableFilter);

            _sharedOnlinePill = new BadgePill(13.5f, 13, 5, 16);
            _sharedOnlinePill.Mount(bar);
            MaterialLayout.MakeInteractive(_sharedOnlinePill.Root, ToggleSharedOnlineOnlyFilter);

            _stockPill = new BadgePill(13.5f, 13, 5, 16);
            _stockPill.Mount(bar);
            MaterialLayout.MakeInteractive(_stockPill.Root, ToggleHideStockSongs);

            _setlistPill = new BadgePill(13.5f, 13, 5, 16);
            _setlistPill.Mount(bar);
            MaterialLayout.MakeInteractive(_setlistPill.Root, PlaySelectedOrSetlist);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            var sortWrap = MaterialLayout.CreatePanel(bar, "SortClick", MaterialTokens.BgTonal, radius: 14, raycastTarget: true);
            MaterialLayout.SetLayout(sortWrap, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(sortWrap, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _sortTxt = MaterialLayout.CreateText(sortWrap, "Sort: Artist", 14f, MaterialTokens.TextLight, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_sortTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(sortWrap, CycleSortMode);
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

        protected override void RefreshScreen()
        {
            RebuildFilteredSongList(preserveSelection: true);
            BindTopPills();
            BindWindowRows();
            BindSongStage();
            BindFooter();
        }

        private void RebuildFilteredSongList(bool preserveSelection)
        {
            HashWrapper? prevHash = preserveSelection && SelectedSong != null ? SelectedSong.Hash : null;

            IEnumerable<SongEntry> source = _bandPlayableOnly
                ? TourSessionManager.GetPlayableSongsForActiveBand()
                : SongContainer.Songs;

            if (FiltersMenu.ShouldHideYargStockSongs())
            {
                source = source.Where(s => !TourSlotMatcher.IsYargStockSong(s.Source.Original));
            }

            if (_sharedOnlineOnly && YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
            {
                source = source.Where(s => YARG.Online.OnlineSessionManager.IsSongOwnedByAllPeers(s.Hash));
            }

            IEnumerable<SongEntry> sorted = _sortMode switch
            {
                SortMode.Title => source.OrderBy(s => s.Name.Original, StringComparer.OrdinalIgnoreCase),
                SortMode.Year => source.OrderByDescending(ValidYear).ThenBy(s => s.Name.Original, StringComparer.OrdinalIgnoreCase),
                SortMode.Source => source.OrderBy(s => s.Source.Original, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Name.Original, StringComparer.OrdinalIgnoreCase),
                _ => source.OrderBy(s => s.Artist.Original, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Name.Original, StringComparer.OrdinalIgnoreCase),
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
            if (_filteredSongs.Count <= VISIBLE_WINDOW_SIZE)
            {
                _windowStartIndex = 0;
                return;
            }

            int maxStart = _filteredSongs.Count - VISIBLE_WINDOW_SIZE;
            if (_selectedGlobalIndex < _windowStartIndex)
            {
                _windowStartIndex = _selectedGlobalIndex;
            }
            else if (_selectedGlobalIndex >= _windowStartIndex + VISIBLE_WINDOW_SIZE)
            {
                _windowStartIndex = _selectedGlobalIndex - VISIBLE_WINDOW_SIZE + 1;
            }
            _windowStartIndex = Mathf.Clamp(_windowStartIndex, 0, maxStart);
        }

        private void BindTopPills()
        {
            _titleTxt.text = MusicLibraryMenu.LibraryMode == MusicLibraryMode.Practice
                ? "PRACTICE LIBRARY"
                : "QUICKPLAY LIBRARY";

            _playablePill.Bind(new BadgePillProps(
                _bandPlayableOnly ? $"Band Playable: {_filteredSongs.Count:N0}" : $"All Songs: {_filteredSongs.Count:N0}",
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
                    $"Setlist: {_queuedSetlist.Count} Queued",
                    MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.18f),
                    MaterialTokens.Gold));
            }

            _sortTxt.text = $"Sort: {_sortMode}";
        }

        private void BindWindowRows()
        {
            string dot = MaterialTokens.MidDot();
            int count = Mathf.Min(VISIBLE_WINDOW_SIZE, _filteredSongs.Count - _windowStartIndex);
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
                bool hasRg = song.HasInstrument(Instrument.ProGuitar_22Fret) || song.HasInstrument(Instrument.ProGuitar_17Fret);
                int yearNum = ValidYear(song);
                string yearPart = yearNum > 0 ? $" ({yearNum})" : string.Empty;
                string durPart = FormatSongLength(song.SongLengthSeconds);

                string cueText = tr != 0
                    ? $"KEY {tr:+#;-#;0} st"
                    : hasRg
                        ? "RG 22"
                        : song.HasInstrument(Instrument.Band) ? $"Band {Math.Max(0, (int) song[Instrument.Band].Intensity)}/6" : "Ready";
                Color cueCol = tr != 0 ? MaterialTokens.Cyan : hasRg ? MaterialTokens.EmeraldMint : MaterialTokens.TextSecondary;
                Color? cueBg = tr != 0
                    ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.14f)
                    : hasRg
                        ? MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.16f)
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
                    EmblemBg = hasRg ? MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.22f) : MaterialTokens.BgTonal,
                    EmblemTextColor = hasRg ? MaterialTokens.EmeraldMint : MaterialTokens.TextLight,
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
            if (_filteredSongs.Count <= VISIBLE_WINDOW_SIZE)
            {
                _songScrollbar.size = 1f;
                _songScrollbar.value = 0f;
            }
            else
            {
                _songScrollbar.size = Mathf.Clamp((float) VISIBLE_WINDOW_SIZE / _filteredSongs.Count, 0.06f, 0.9f);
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

            var allInstruments = new (Instrument Inst, string Name)[]
            {
                (Instrument.FiveFretGuitar, "Guitar"),
                (Instrument.FiveFretBass, "Bass"),
                (Instrument.ProGuitar_22Fret, "Real Guitar"),
                (Instrument.ProBass_22Fret, "Real Bass"),
                (Instrument.FourLaneDrums, "4-Drums"),
                (Instrument.ProDrums, "Pro Drums"),
                (Instrument.Vocals, "Vocals"),
                (Instrument.Harmony, "Harmony"),
                (Instrument.Keys, "Keys"),
            };

            int chartedCount = allInstruments.Count(x => song.HasInstrument(x.Inst));
            int bandDiff = Mathf.Clamp(song[Instrument.Band].Intensity, 0, 6);
            if (YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
            {
                var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(song.Hash);
                string ownDetail = YARG.Online.OnlineSessionManager.FormatSongOwnershipDetail(song.Hash);
                _songChartCountTxt.text = $"{chartedCount} Parts {dot} Band {bandDiff}/6 {dot} {own.FormatShortBadge()} {ownDetail}";
                _songChartCountTxt.color = own.AllPeersHaveSong ? MaterialTokens.EmeraldMint : MaterialTokens.AmberSoft;
            }
            else
            {
                _songChartCountTxt.text = $"{chartedCount} Instruments Charted {dot} Band {bandDiff} / 6";
                _songChartCountTxt.color = MaterialTokens.EmeraldMint;
            }

            // Saved Key & Smart Capo
            int tr = SongTransposeContainer.GetTransposeSemitones(song);
            bool hasRgLink = song.TryLoadRealGuitarLink() != null;
            _keyShiftValTxt.text = tr == 0
                ? (hasRgLink ? "Original Key (0 st) · Real Guitar Linked" : "Original Key (0 st) · Direct")
                : $"Saved Shift {tr:+#;-#;0} st · {(hasRgLink ? "Smart Capo Active" : "Runtime DSP Ready")}";
            _keyShiftBadgeTxt.text = tr == 0 ? "0 ST" : $"{tr:+#;-#;0} ST";

            // Connected Band Seats (Local + Online Remote Bandmates)
            _connectedSeatsGrid.DestroyChildren();
            var combinedSeats = new List<(string Label, Instrument Instrument, bool IsRemote)>();
            foreach (var p in PlayerContainer.Players.Where(p => !p.Profile.IsBot))
            {
                var acc = AccountContainer.GetActiveAccount(p.Profile.Id);
                combinedSeats.Add(($"{p.Profile.CurrentInstrument} ({acc?.DisplayName ?? p.Profile.Name})", p.Profile.CurrentInstrument, false));
            }
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                foreach (var rs in YARG.Online.OnlineSessionManager.GetRemoteSeats())
                {
                    combinedSeats.Add(($"{rs.Instrument} ({rs.DisplayName} · Online)", rs.Instrument, true));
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

                    var (label, inst, isRemote) = combinedSeats[i];
                    bool supported = song.HasInstrument(inst);
                    int diff = supported ? Mathf.Clamp(song[inst].Intensity, 0, 6) : -1;
                    Color borderCol = supported ? (isRemote ? MaterialTokens.EmeraldMint : MaterialTokens.Cyan) : MaterialTokens.Amber;

                    var cell = MaterialLayout.CreatePanel(sRow!, $"SeatCell_{i}", MaterialTokens.BgWell, radius: 10, borderColor: MaterialTokens.WithAlpha(borderCol, 0.45f), borderThickness: 1);
                    MaterialLayout.SetLayout(cell, width: 100f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(cell, spacing: 8f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);

                    var lTxt = MaterialLayout.CreateText(cell, label, 13.5f, supported ? MaterialTokens.TextBright : MaterialTokens.AmberSoft, FontWeight.Bold);
                    MaterialLayout.SetLayout(lTxt, height: 20f, flexW: 1f, flexH: 0f);

                    var dTxt = MaterialLayout.CreateText(cell, supported ? $"{diff}/6" : "N/A", 13.5f, supported ? borderCol : MaterialTokens.AmberSoft, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                    MaterialLayout.SetLayout(dTxt, height: 20f, flexW: 0f, flexH: 0f);
                }
                if (displayCount % 2 == 1 && sRow != null)
                {
                    MaterialLayout.SetLayout(MaterialLayout.CreateChild(sRow, "SeatFiller"), width: 100f, flexW: 1f, flexH: 1f);
                }
            }

            // Also Charted on This Song (3x2 grid)
            _otherPartsGrid.DestroyChildren();
            var otherList = new (Instrument Inst, string Name)[]
            {
                (Instrument.FiveFretGuitar, "Guitar"),
                (Instrument.FiveFretBass, "Bass"),
                (Instrument.ProGuitar_22Fret, "Real Guitar"),
                (Instrument.FourLaneDrums, "Drums"),
                (Instrument.Vocals, "Vocals"),
                (Instrument.Keys, "Keys"),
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

                var (inst, name) = otherList[i];
                bool charted = song.HasInstrument(inst);
                int diff = charted ? Mathf.Clamp(song[inst].Intensity, 0, 6) : -1;

                var cell = MaterialLayout.CreatePanel(oRow!, $"Other_{name}", MaterialTokens.BgWell, radius: 8);
                MaterialLayout.SetLayout(cell, width: 80f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(cell, spacing: 6f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleLeft);

                var nTxt = MaterialLayout.CreateText(cell, name, 13f, charted ? MaterialTokens.TextLight : MaterialTokens.TextMuted, FontWeight.SemiBold);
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
                    new FretHintItem(MaterialTokens.Crimson, "Back", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, isOnlineGuest ? "Online Lobby" : "Add to Setlist", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Cycle Sort", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Stock / Band Filter", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta)
        {
            if (_filteredSongs.Count == 0) return;
            _selectedGlobalIndex = ((_selectedGlobalIndex + delta) % _filteredSongs.Count + _filteredSongs.Count) % _filteredSongs.Count;
            ClampWindowToSelection();
            MaterialLayout.ResetHoverGuardForNewScreen();
            BindWindowRows();
            BindSongStage();
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (_filteredSongs.Count == 0) return;
            _selectedGlobalIndex = Mathf.Clamp(_selectedGlobalIndex + delta * VISIBLE_WINDOW_SIZE, 0, _filteredSongs.Count - 1);
            ClampWindowToSelection();
            MaterialLayout.ResetHoverGuardForNewScreen();
            BindWindowRows();
            BindSongStage();
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            if (_filteredSongs.Count == 0) return false;
            int step = fastModifier ? VISIBLE_WINDOW_SIZE : 1;
            int target = Mathf.Clamp(_selectedGlobalIndex + direction * step, 0, _filteredSongs.Count - 1);
            if (target == _selectedGlobalIndex) return true;

            _selectedGlobalIndex = target;
            ClampWindowToSelection();
            MaterialLayout.ResetHoverGuardForNewScreen();
            BindWindowRows();
            BindSongStage();
            return true;
        }

        protected override void OnFretGreen() => PlaySelectedOrSetlist();
        protected override void OnFretYellow()
        {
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

        protected override void OnFretBlue() => CycleSortMode();
        protected override void OnFretOrange() => ToggleHideStockSongs();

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
