#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core.Song;
using YARG.Helpers.Extensions;
using YARG.Menu;
using YARG.Menu.Data;
using YARG.Menu.Persistent;
using YARG.Playlists;
using YARG.Settings.Metadata;
using YARG.UI.Material10Ft;

namespace YARG.Tour.UI
{
    /// <summary>
    /// Unified 10-Foot Guitar Material Tour Experience implementing BOTH Stitch-approved screens:
    /// - <c>03C · Tour Catalog &amp; Search Browser</c> (when Band has no committed active tour):
    ///   [BLUE] 6-category pivot rail, live instant search across 2,000+ curated &amp; dynamic library tours,
    ///   difficulty progression curve, gig preview, Tour-Exclusive Shop Unlocks strip, and [GREEN] Commit to Tour.
    /// - <c>03D · Active Tour Commitment Hub</c> (when Band has a committed <c>Band.ActiveTourId</c>):
    ///   segmented commitment progress bar, laser-focused gig spine, calm exception-only setlist + inline song swapper,
    ///   [BLUE] direct Tour Gear Shop shortcut, safe [RED] back-out (keeps tour active), and deliberate [ORANGE] Abandon Tour.
    /// </summary>
    public sealed class TourHubMenu : MaterialScreenBase
    {
        private sealed class CachedGigRoll
        {
            public List<RolledGigSlot> Slots = new();
            public Dictionary<string, SongEntry> SongsByHash = new(StringComparer.OrdinalIgnoreCase);
        }

        private const int MAX_SPINE_TOURS = 80;

        private static readonly (string Id, string Label, TourCategory? Category, bool IsWager)[] CatalogCategories =
        {
            ("featured", "Featured", null, false),
            ("artist", "Artist / Cover Band", TourCategory.Artist, false),
            ("genre", "Genres", TourCategory.Genre, false),
            ("decade", "Decades", TourCategory.Decade, false),
            ("game_dlc", "Game & DLC", TourCategory.GameAndDlc, false),
            ("wager", "Promoter Wagers", TourCategory.Wager, true),
        };

        private static string? _pendingFocusGigId;
        private static string? _pendingCampaignFilter;

        public static void FocusGigOnNextOpen(string? gigId, string? campaignFilter = null)
        {
            _pendingFocusGigId = gigId;
            _pendingCampaignFilter = campaignFilter;
        }

        // Data & Caches
        private readonly Dictionary<string, CachedGigRoll> _rollCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<TourDefinition> _visibleCatalogTours = new();
        private readonly List<TourGigDefinition> _visibleActiveGigs = new();
        private List<TourSongCandidate> _playablePool = new();
        private List<TourSongCandidate> _fullPool = new();
        private Dictionary<string, SongEntry> _playableByHash = new(StringComparer.OrdinalIgnoreCase);
        private List<TourSongCandidate> _pickerCandidates = new();
        private Dictionary<string, SongEntry> _pickerSongsByHash = new(StringComparer.OrdinalIgnoreCase);
        private int _cachedPoolRevision = -1;

        // Core Shell
        private MaterialScreenShell _shell = null!;

        // =========================================================================
        // 03C · TOUR CATALOG & SEARCH BROWSER
        // =========================================================================
        private RectTransform _catalogTopBar = null!;
        private TextMeshProUGUI _catalogBandChipTxt = null!;
        private TMP_InputField _searchInput = null!;
        private RectTransform _searchClearBtn = null!;
        private Image _searchPillBg = null!;
        private Image _searchPillBorder = null!;
        private TextMeshProUGUI _searchCountTxt = null!;

        private RectTransform _catalogSubBar = null!;
        private PivotPillRail _catalogCategoryRail = null!;

        private RectTransform _catalogBodyRoot = null!;
        private SplitStageLayout _catalogSplit = null!;
        private StrumSpineList _catalogSpine = null!;

        // 03C Right Detail Stage
        private BadgePill _catOriginPill = null!;
        private TextMeshProUGUI _catDetailKicker = null!;
        private TextMeshProUGUI _catDetailTitle = null!;
        private TextMeshProUGUI _catPayoutTxt = null!;
        private TextMeshProUGUI _catCurveHeaderTxt = null!;
        private RectTransform _catPreviewListHost = null!;
        private TextMeshProUGUI _catUnlocksHeaderTxt = null!;
        private RectTransform _catUnlocksRowHost = null!;
        private TextMeshProUGUI _catCommitNoteTxt = null!;
        private FretActionButton _catCommitBtn = null!;

        // =========================================================================
        // 03D · ACTIVE TOUR COMMITMENT HUB
        // =========================================================================
        private RectTransform _activeTopBar = null!;
        private TextMeshProUGUI _activeTitleTxt = null!;
        private TextMeshProUGUI _activeProgressPillTxt = null!;
        private TextMeshProUGUI _activeBandWalletTxt = null!;
        private TextMeshProUGUI _activeShopCountTxt = null!;

        private RectTransform _activeSubBar = null!;
        private RectTransform _activeProgressSegmentsHost = null!;
        private readonly List<Image> _progressSegmentPool = new();

        private RectTransform _activeBodyRoot = null!;
        private SplitStageLayout _activeSplit = null!;
        private StrumSpineList _gigSpine = null!;

        // 03D Right Stage: Gig Detail View
        private RectTransform _gigDetailHost = null!;
        private TextMeshProUGUI _detailKicker = null!;
        private TextMeshProUGUI _detailTitle = null!;
        private TextMeshProUGUI _detailVenueDesc = null!;
        private TextMeshProUGUI _rewardsTxt = null!;
        private RectTransform _stakesHost = null!;
        private ExceptionSetlistView _setlistView = null!;
        private TextMeshProUGUI _fullGigLeftTxt = null!;
        private TextMeshProUGUI _fullGigRightTxt = null!;
        private FretActionButton _swapBtn = null!;
        private FretActionButton _startBtn = null!;

        // 03D Right Stage: Inline Song Swapper
        private RectTransform _pickerHost = null!;
        private TextMeshProUGUI _pickerTitle = null!;
        private PivotPillRail _pickerSlotRail = null!;
        private TextMeshProUGUI _pickerMetaTxt = null!;
        private StrumSpineList _pickerSpine = null!;
        private FretActionButton _pickerAutoSubBtn = null!;
        private FretActionButton _pickerAssignBtn = null!;

        // Runtime View State
        private bool _showingActiveTourView;
        private TourDefinition? _activeTour;
        private string _activeCatalogCategoryId = "featured";
        private string _searchQuery = string.Empty;
        private string? _selectedTourId;
        private bool _previewAllGigs;
        private string? _selectedGigId;
        private bool _isSongPickerOpen;
        private int _pickerSlotIndex;

        private TourDefinition? FocusedCatalogTour
        {
            get
            {
                int idx = _catalogSpine != null ? _catalogSpine.FocusedIndex : 0;
                return idx >= 0 && idx < _visibleCatalogTours.Count ? _visibleCatalogTours[idx] : null;
            }
        }

        private TourGigDefinition? CurrentGig
        {
            get
            {
                int idx = _gigSpine != null ? _gigSpine.FocusedIndex : 0;
                return idx >= 0 && idx < _visibleActiveGigs.Count ? _visibleActiveGigs[idx] : null;
            }
        }

        protected override void OnScreenOpened()
        {
            if (Setlist.IsPlaying)
            {
                Setlist.EndShow();
            }

            _isSongPickerOpen = false;
            _previewAllGigs = false;
            _rollCache.Clear();

            if (!string.IsNullOrWhiteSpace(_pendingCampaignFilter))
            {
                string filter = _pendingCampaignFilter!;
                _pendingCampaignFilter = null;
                // Map legacy campaign filter to catalog category or specific tour focus
                if (string.Equals(filter, "wager_circuit", StringComparison.OrdinalIgnoreCase))
                {
                    _activeCatalogCategoryId = "wager";
                }
                else if (TourSessionManager.TourCatalog.GetTour(filter) != null)
                {
                    _selectedTourId = filter;
                }
            }

            if (!string.IsNullOrWhiteSpace(_pendingFocusGigId))
            {
                _selectedGigId = _pendingFocusGigId;
                _pendingFocusGigId = null;
            }

            EnsureLibraryPoolsFresh();
            YARG.Online.OnlineSessionManager.SetLocalActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity.InTourHub);
            YARG.Online.OnlineSessionManager.SessionStateChanged += OnOnlineSessionStateChanged;
        }

        protected override void OnScreenClosed()
        {
            YARG.Online.OnlineSessionManager.SessionStateChanged -= OnOnlineSessionStateChanged;
        }

        private void OnOnlineSessionStateChanged() => MarkDirty();

        private static BandRecord? ResolveDisplayBand(out HashSet<string> passedIds, out bool isRemoteReadOnly)
        {
            if (YARG.Online.OnlineSessionManager.IsClient && YARG.Online.OnlineSessionManager.ActiveBandSnapshot != null)
            {
                var snap = YARG.Online.OnlineSessionManager.ActiveBandSnapshot;
                isRemoteReadOnly = true;
                passedIds = new HashSet<string>(snap.PassedGigIds, StringComparer.OrdinalIgnoreCase);
                return new BandRecord
                {
                    Id = snap.BandId,
                    BandName = $"{snap.BandName} (HOST BAND)",
                    CurrentEra = snap.CurrentEra,
                    TransportTier = snap.TransportTier,
                    TotalFans = snap.TotalFans,
                    ArenaXp = snap.ArenaXp,
                    SessionProXp = snap.SessionProXp,
                    TotalSongsPlayed = snap.TotalSongsPlayed,
                    TotalGigsCompleted = snap.TotalGigsCompleted,
                    ActiveTourId = snap.ActiveTourId,
                    ActiveTourName = snap.ActiveTourName,
                    ActiveTourSnapshotJson = YARG.Online.OnlineSessionManager.Client?.ActiveDynamicTourJson ?? string.Empty,
                };
            }

            isRemoteReadOnly = false;
            var localBand = CouchSessionService.GetActiveBand();
            passedIds = localBand != null ? AccountContainer.GetPassedGigIds(localBand.Id) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return localBand;
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        internal void CaptureSelectFilter(string filterId)
        {
            if (_showingActiveTourView)
            {
                _isSongPickerOpen = false;
                RefreshScreen();
                return;
            }

            if (CatalogCategories.Any(c => string.Equals(c.Id, filterId, StringComparison.OrdinalIgnoreCase)))
            {
                _activeCatalogCategoryId = filterId;
            }
            else if (string.Equals(filterId, "wager_circuit", StringComparison.OrdinalIgnoreCase))
            {
                _activeCatalogCategoryId = "wager";
            }
            _selectedTourId = null;
            RefreshScreen();
        }

        internal void CaptureOpenSongPicker()
        {
            if (_showingActiveTourView)
            {
                OpenSongPickerForBestSlot();
            }
        }

        internal void CaptureSetSearchQuery(string query)
        {
            _searchQuery = query ?? string.Empty;
            if (_searchInput != null)
            {
                _searchInput.SetTextWithoutNotify(_searchQuery);
            }
            if (!_showingActiveTourView)
            {
                RefreshCatalogView(CouchSessionService.GetActiveBand());
            }
        }

        internal void CaptureCommitFocusedTour()
        {
            if (!_showingActiveTourView)
            {
                CommitFocusedCatalogTour();
            }
        }
#endif

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 64f,
                SubBarHeight = 46f,
                ShowSubBar = true,
                FooterHeight = 52f,
                HorizontalPadding = 36f,
                CyanGlowAlpha = 0.11f,
                GoldGlowAlpha = 0.03f,
            });
            _shell.Mount(host);

            BuildCatalogBrowserView();
            BuildActiveTourHubView();
        }

        // =========================================================================
        // BUILD 03C · TOUR CATALOG & SEARCH BROWSER
        // =========================================================================

        private void BuildCatalogBrowserView()
        {
            // 1. Top Bar (64px)
            _catalogTopBar = MaterialLayout.CreateChild(_shell.TopBarSlot, "CatalogTopBar_03C");
            MaterialLayout.SetLayout(_catalogTopBar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_catalogTopBar, spacing: 14f, padding: new RectOffset(36, 36, 0, 0), align: TextAnchor.MiddleLeft);

            MountBrandMark(_catalogTopBar, size: 28f);

            var title = MaterialLayout.CreateText(_catalogTopBar, "TOUR CATALOG", 34f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            title.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(title, height: MaterialLayout.SafeLineHeight(34f), flexW: 0f, flexH: 0f);

            var bandChip = MaterialLayout.CreatePanel(_catalogTopBar, "BandEraChip", MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.12f), radius: 10, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.30f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(bandChip, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(bandChip, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            _catalogBandChipTxt = MaterialLayout.CreateText(bandChip, "BAND · ERA 1", 12.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_catalogBandChipTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(bandChip, OpenBandSelect);

            MaterialLayout.CreateSpacer(_catalogTopBar, flexW: true);

            // Live Instant Search Pill (width 530px)
            var searchPill = MaterialLayout.CreatePanel(_catalogTopBar, "TourSearchPill", MaterialTokens.BgTonal, radius: 20, raycastTarget: true);
            MaterialLayout.SetLayout(searchPill, width: 530f, height: 40f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(searchPill, spacing: 10f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);
            _searchPillBg = searchPill.GetComponent<Image>();

            var searchBorder = MaterialLayout.CreatePanel(searchPill, "SearchFocusRing", Color.clear, radius: 20, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.55f), borderThickness: 2);
            MaterialLayout.SetLayout(searchBorder, ignoreLayout: true);
            MaterialLayout.Stretch(searchBorder);
            _searchPillBorder = searchBorder.GetComponent<Image>();
            _searchPillBorder.gameObject.SetActive(false);

            MaterialLayout.CreateFretDot(searchPill, MaterialTokens.Amber, width: 14f, height: 10f);

            var inputArea = MaterialLayout.CreateChild(searchPill, "SearchInputArea");
            MaterialLayout.SetLayout(inputArea, width: 0f, height: 30f, flexW: 1f, flexH: 0f, minW: 0f);
            var textArea = MaterialLayout.CreateChild(inputArea, "TextArea");
            MaterialLayout.Stretch(textArea);
            textArea.gameObject.AddComponent<RectMask2D>();

            var placeholder = MaterialLayout.CreateText(textArea, "Search 2,000+ Artist, Genre & Game Tours — e.g. Taylor Swift", 13.5f, MaterialTokens.TextMuted, FontWeight.Regular, allowOverflow: false);
            MaterialLayout.Stretch(placeholder.rectTransform);
            var inputText = MaterialLayout.CreateText(textArea, string.Empty, 14f, MaterialTokens.TextBright, FontWeight.SemiBold, allowOverflow: false);
            MaterialLayout.Stretch(inputText.rectTransform);

            _searchInput = inputArea.gameObject.AddComponent<TMP_InputField>();
            _searchInput.textViewport = textArea;
            _searchInput.textComponent = inputText;
            _searchInput.placeholder = placeholder;
            _searchInput.onValueChanged.AddListener(OnSearchInputChanged);

            _searchClearBtn = MaterialLayout.CreatePanel(searchPill, "SearchClearBtn", MaterialTokens.BgElevated, radius: 10, raycastTarget: true);
            MaterialLayout.SetLayout(_searchClearBtn, width: 22f, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_searchClearBtn, align: TextAnchor.MiddleCenter);
            var clrTxt = MaterialLayout.CreateText(_searchClearBtn, "x", 12.5f, MaterialTokens.TextBright, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(clrTxt, height: 16f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_searchClearBtn, ClearSearch);
            _searchClearBtn.gameObject.SetActive(false);

            _searchCountTxt = MaterialLayout.CreateText(searchPill, "0 TOURS", 12.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_searchCountTxt, height: 18f, flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(searchPill, FocusSearchInput);

            // 2. Sub Bar (46px): [BLUE] 6-Category Pivot Rail
            _catalogSubBar = MaterialLayout.CreateChild(_shell.SubBarSlot, "CatalogSubBar_03C");
            MaterialLayout.SetLayout(_catalogSubBar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_catalogSubBar, spacing: 0f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
            _catalogCategoryRail = new PivotPillRail(padX: 36);
            _catalogCategoryRail.Mount(_catalogSubBar);
            _catalogCategoryRail.TabSelected += OnCatalogCategorySelected;

            // 3. Body Split (456px Left Spine | Right Detail Stage)
            _catalogBodyRoot = MaterialLayout.CreateChild(_shell.BodySlot, "CatalogBody_03C");
            MaterialLayout.SetLayout(_catalogBodyRoot, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_catalogBodyRoot, spacing: 0f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            _catalogSplit = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 456f,
                Gap = 28f,
                Padding = new RectOffset(36, 36, 10, 16),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(28, 28, 22, 20),
                StageSpacing = 12f,
                StageRadius = 22,
            });
            _catalogSplit.Mount(_catalogBodyRoot);

            _catalogSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 88f,
                Spacing = 9f,
                TitleFontSize = 20f,
                SubtitleFontSize = 13.5f,
                RowRadius = 14,
                RowPadX = 18,
                UnfocusedAlpha = 0.70f,
            });
            _catalogSpine.Mount(_catalogSplit.LeftSlot);
            _catalogSpine.SelectionChanged += _ =>
            {
                _selectedTourId = FocusedCatalogTour?.Id;
                _previewAllGigs = false;
                BindCatalogDetailStage(CouchSessionService.GetActiveBand());
                BindFooter();
            };
            _catalogSpine.ItemConfirmed += _ => CommitFocusedCatalogTour();

            MountCatalogDetailStage(_catalogSplit.StageCard!.Root);
        }

        private void MountCatalogDetailStage(RectTransform stage)
        {
            // Beat 1: Tour Header + Payout Pill
            var headRow = MaterialLayout.CreateChild(stage, "TourHeaderRow");
            MaterialLayout.SetLayout(headRow, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: false);

            var idCol = MaterialLayout.CreateChild(headRow, "TourIdCol");
            MaterialLayout.SetLayout(idCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(idCol, spacing: 4f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var kickerRow = MaterialLayout.CreateChild(idCol, "TourKickerRow");
            MaterialLayout.SetLayout(kickerRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(kickerRow, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            _catOriginPill = new BadgePill(fontSize: 11f, padX: 10, padY: 3, radius: 8, weight: FontWeight.Heavy);
            _catOriginPill.Mount(kickerRow);

            _catDetailKicker = MaterialLayout.CreateText(kickerRow, string.Empty, 12.5f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _catDetailKicker.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(_catDetailKicker, height: 18f, flexW: 1f, flexH: 0f);

            _catDetailTitle = MaterialLayout.CreateText(idCol, string.Empty, 36f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            _catDetailTitle.characterSpacing = 0.6f;
            MaterialLayout.SetLayout(_catDetailTitle, height: MaterialLayout.SafeLineHeight(36f), flexW: 1f, flexH: 0f);

            var payoutPill = MaterialLayout.CreatePanel(headRow, "TotalPayoutPill", MaterialTokens.BgWell, radius: 12, borderColor: MaterialTokens.Hairline, borderThickness: 1);
            MaterialLayout.SetLayout(payoutPill, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(payoutPill, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
            _catPayoutTxt = MaterialLayout.CreateText(payoutPill, string.Empty, 15.5f, MaterialTokens.EmeraldBright, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_catPayoutTxt, height: 22f, flexW: 0f, flexH: 0f);

            // Beat 2: Visual Difficulty Progression Curve
            var curveBox = MaterialLayout.CreatePanel(stage, "DifficultyCurveBox", MaterialTokens.BgWell, radius: 14);
            MaterialLayout.SetLayout(curveBox, height: 86f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(curveBox, spacing: 7f, padding: new RectOffset(16, 16, 10, 9), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var curveHead = MaterialLayout.CreateChild(curveBox, "CurveHeader");
            MaterialLayout.SetLayout(curveHead, height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(curveHead, align: TextAnchor.MiddleLeft);

            _catCurveHeaderTxt = MaterialLayout.CreateText(curveHead, "DIFFICULTY PROGRESSION CURVE", 11.5f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _catCurveHeaderTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_catCurveHeaderTxt, height: 15f, flexW: 1f, flexH: 0f);

            var escLbl = MaterialLayout.CreateText(curveHead, "ESCALATING SETLISTS", 11.5f, MaterialTokens.Gold, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(escLbl, height: 15f, flexW: 0f, flexH: 0f);

            var barsRow = MaterialLayout.CreateChild(curveBox, "CurveBars");
            MaterialLayout.SetLayout(barsRow, height: 44f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(barsRow, spacing: 8f, align: TextAnchor.LowerCenter, expandWidth: true, expandHeight: true);

            string star = MaterialTokens.StarGlyph();
            var steps = new (string Label, float BarHeight, Color Col)[]
            {
                ("Warmup", 9f, MaterialTokens.Emerald),
                ("Solid", 13f, MaterialTokens.Sky),
                ("Challenging", 17f, MaterialTokens.Cyan),
                ("Nightmare", 21f, MaterialTokens.Amber),
                ($"{star} Headliner", 26f, MaterialTokens.Gold),
            };

            foreach (var st in steps)
            {
                var col = MaterialLayout.CreateChild(barsRow, $"Tier_{st.Label}");
                MaterialLayout.SetLayout(col, width: 60f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(col, spacing: 4f, align: TextAnchor.LowerCenter, expandWidth: true, expandHeight: false);

                MaterialLayout.CreateSpacer(col, flexH: true);

                var bar = MaterialLayout.CreatePanel(col, "Bar", st.Col, radius: 5);
                MaterialLayout.SetLayout(bar, height: st.BarHeight, flexW: 1f, flexH: 0f);

                var lbl = MaterialLayout.CreateText(col, st.Label, 11.5f, st.Col == MaterialTokens.Gold ? MaterialTokens.Gold : MaterialTokens.TextSecondary, FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(lbl, height: 15f, flexW: 1f, flexH: 0f);
            }

            // Beat 3: Gig / Setlist Preview Rows
            var previewCard = MaterialLayout.CreatePanel(stage, "GigPreviewBox", MaterialTokens.BgWell, radius: 14);
            MaterialLayout.SetLayout(previewCard, flexW: 1f, flexH: 1f, minH: 112f);
            MaterialLayout.AddVLayout(previewCard, spacing: 5f, padding: new RectOffset(14, 14, 10, 10), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _catPreviewListHost = previewCard;

            // Beat 4: Tour-Exclusive Shop Unlocks Strip (Gold-bordered!)
            var unlocksBox = MaterialLayout.CreatePanel(stage, "TourShopUnlocksStrip", MaterialTokens.Hex("#0A101E", 0.90f), radius: 14, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.45f), borderThickness: 1);
            MaterialLayout.SetLayout(unlocksBox, height: 96f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(unlocksBox, spacing: 7f, padding: new RectOffset(16, 16, 9, 9), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var uHead = MaterialLayout.CreateChild(unlocksBox, "UnlocksHead");
            MaterialLayout.SetLayout(uHead, height: 17f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(uHead, align: TextAnchor.MiddleLeft);

            _catUnlocksHeaderTxt = MaterialLayout.CreateText(uHead, $"{star} TOUR-EXCLUSIVE SHOP UNLOCKS", 12f, MaterialTokens.Gold, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_catUnlocksHeaderTxt, height: 16f, flexW: 1f, flexH: 0f);

            var uSub = MaterialLayout.CreateText(uHead, "Buyable during tour · Permanently unlocked on completion", 11.5f, MaterialTokens.TextSecondary, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(uSub, height: 16f, flexW: 0f, flexH: 0f);

            _catUnlocksRowHost = MaterialLayout.CreateChild(unlocksBox, "UnlocksCardsRow");
            MaterialLayout.SetLayout(_catUnlocksRowHost, height: 50f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_catUnlocksRowHost, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            // Beat 5: Commitment Callout + Solid Cyan CTA
            var commitRow = MaterialLayout.CreateChild(stage, "CommitFooterRow");
            MaterialLayout.SetLayout(commitRow, height: 54f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(commitRow, spacing: 18f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _catCommitNoteTxt = MaterialLayout.CreateText(commitRow, string.Empty, 13f, MaterialTokens.TextSecondary, FontWeight.Regular, wrap: true);
            MaterialLayout.SetLayout(_catCommitNoteTxt, width: 0f, height: 44f, flexW: 1f, flexH: 0f, minW: 0f);

            _catCommitBtn = new FretActionButton(height: 54f, fontSize: 23f, padX: 28, minWidth: 264f);
            _catCommitBtn.Mount(commitRow);
        }

        // =========================================================================
        // BUILD 03D · ACTIVE TOUR COMMITMENT HUB
        // =========================================================================

        private void BuildActiveTourHubView()
        {
            // 1. Top Bar (64px)
            _activeTopBar = MaterialLayout.CreateChild(_shell.TopBarSlot, "ActiveTopBar_03D");
            MaterialLayout.SetLayout(_activeTopBar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_activeTopBar, spacing: 12f, padding: new RectOffset(36, 36, 0, 0), align: TextAnchor.MiddleLeft);

            MountBrandMark(_activeTopBar, size: 28f);

            _activeTitleTxt = MaterialLayout.CreateText(_activeTopBar, "ACTIVE TOUR", 31f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: false);
            _activeTitleTxt.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(_activeTitleTxt, height: MaterialLayout.SafeLineHeight(31f), flexW: 0f, flexH: 0f);

            var progPill = MaterialLayout.CreatePanel(_activeTopBar, "ActiveProgressPill", MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.14f), radius: 12, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.32f), borderThickness: 1);
            MaterialLayout.SetLayout(progPill, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(progPill, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            _activeProgressPillTxt = MaterialLayout.CreateText(progPill, "0 / 0 GIGS CLEARED · 0%", 12.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_activeProgressPillTxt, height: 18f, flexW: 0f, flexH: 0f);

            _activeBandWalletTxt = MaterialLayout.CreateText(_activeTopBar, string.Empty, 14.5f, MaterialTokens.TextSecondary, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(_activeBandWalletTxt, height: 22f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(_activeTopBar, flexW: true);

            // Prominent [BLUE] TOUR GEAR SHOP (N UNLOCKED) Direct Shortcut Pill
            var shopBtn = MaterialLayout.CreatePanel(_activeTopBar, "ActiveTourShopBtn", MaterialTokens.BgTonal, radius: 18, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.52f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(shopBtn, height: 40f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(shopBtn, spacing: 9f, padding: new RectOffset(14, 12, 0, 0), align: TextAnchor.MiddleCenter);

            MaterialLayout.CreateFretDot(shopBtn, MaterialTokens.Blue, width: 15f, height: 10f);
            var shopLbl = MaterialLayout.CreateText(shopBtn, "TOUR GEAR SHOP", 15f, MaterialTokens.TextBright, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(shopLbl, height: 20f, flexW: 0f, flexH: 0f);

            var badgeBox = MaterialLayout.CreatePanel(shopBtn, "ShopCountBadge", MaterialTokens.Gold, radius: 10);
            MaterialLayout.SetLayout(badgeBox, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(badgeBox, padding: new RectOffset(9, 9, 0, 0), align: TextAnchor.MiddleCenter);
            _activeShopCountTxt = MaterialLayout.CreateText(badgeBox, "0 UNLOCKED", 11.5f, MaterialTokens.CyanDarkText, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_activeShopCountTxt, height: 16f, flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(shopBtn, OpenTourGearShop);

            // 2. Sub Bar (46px): Segmented Active Commitment Bar + Safe Back-Out Cue
            _activeSubBar = MaterialLayout.CreateChild(_shell.SubBarSlot, "ActiveSubBar_03D");
            MaterialLayout.SetLayout(_activeSubBar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_activeSubBar, spacing: 12f, padding: new RectOffset(36, 36, 0, 0), align: TextAnchor.MiddleLeft);

            var acLbl = MaterialLayout.CreateText(_activeSubBar, "ACTIVE COMMITMENT", 11.5f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            acLbl.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(acLbl, height: 16f, flexW: 0f, flexH: 0f);

            _activeProgressSegmentsHost = MaterialLayout.CreateChild(_activeSubBar, "CommitmentSegments");
            MaterialLayout.SetLayout(_activeProgressSegmentsHost, width: 520f, height: 10f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_activeProgressSegmentsHost, spacing: 6f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            // Pre-pool 12 segment capsules (zero Destroy/Instantiate on refresh!)
            for (int i = 0; i < 12; i++)
            {
                var seg = MaterialLayout.CreatePanel(_activeProgressSegmentsHost, $"Seg_{i}", MaterialTokens.BgElevated, radius: 5);
                MaterialLayout.SetLayout(seg, width: 30f, height: 9f, flexW: 1f, flexH: 0f);
                seg.gameObject.SetActive(false);
                _progressSegmentPool.Add(seg.GetComponent<Image>());
            }

            MaterialLayout.CreateSpacer(_activeSubBar, flexW: true);

            var safeCue = MaterialLayout.CreateText(_activeSubBar, "Backing out to Main Menu / Settings keeps your tour active", 12.5f, MaterialTokens.EmeraldMint, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(safeCue, height: 18f, flexW: 0f, flexH: 0f);

            // 3. Body Split (456px Gig Spine | Right Gig Detail & Inline Song Swapper)
            _activeBodyRoot = MaterialLayout.CreateChild(_shell.BodySlot, "ActiveBody_03D");
            MaterialLayout.SetLayout(_activeBodyRoot, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_activeBodyRoot, spacing: 0f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            _activeSplit = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 456f,
                Gap = 28f,
                Padding = new RectOffset(36, 36, 10, 16),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(30, 30, 24, 22),
                StageSpacing = 14f,
                StageRadius = 22,
            });
            _activeSplit.Mount(_activeBodyRoot);

            _gigSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 92f,
                Spacing = 10f,
                TitleFontSize = 21f,
                SubtitleFontSize = 13.5f,
                RowRadius = 14,
                RowPadX = 20,
                UnfocusedAlpha = 0.70f,
            });
            _gigSpine.Mount(_activeSplit.LeftSlot);
            _gigSpine.SelectionChanged += OnActiveGigSelectionChanged;
            _gigSpine.ItemConfirmed += _ =>
            {
                if (_isSongPickerOpen)
                {
                    _isSongPickerOpen = false;
                    BindActiveRightStage();
                    BindFooter();
                }
                else
                {
                    TryStartCurrentGig();
                }
            };

            MountGigDetailStage(_activeSplit.StageCard!.Root);
            MountInlineSongPicker(_activeSplit.StageCard!.Root);
        }

        private void MountGigDetailStage(RectTransform stageRoot)
        {
            _gigDetailHost = MaterialLayout.CreateChild(stageRoot, "GigDetailHost");
            MaterialLayout.SetLayout(_gigDetailHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_gigDetailHost, spacing: 13f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Beat 1: Identity
            var idBlock = MaterialLayout.CreateChild(_gigDetailHost, "Beat1_Identity");
            MaterialLayout.SetLayout(idBlock, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(idBlock, spacing: 4f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _detailKicker = MaterialLayout.CreateText(idBlock, string.Empty, 13f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _detailKicker.characterSpacing = 1.5f;
            MaterialLayout.SetLayout(_detailKicker, height: 18f, flexW: 1f, flexH: 0f);

            _detailTitle = MaterialLayout.CreateText(idBlock, string.Empty, 40f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            _detailTitle.characterSpacing = 0.8f;
            MaterialLayout.SetLayout(_detailTitle, height: MaterialLayout.SafeLineHeight(40f), flexW: 1f, flexH: 0f);

            _detailVenueDesc = MaterialLayout.CreateText(idBlock, string.Empty, 15f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(_detailVenueDesc, height: 22f, flexW: 1f, flexH: 0f);

            // Beat 2: Quiet Typographic Rewards & Stakes Strip
            var metaStrip = MaterialLayout.CreatePanel(_gigDetailHost, "Beat2_MetaStrip", MaterialTokens.Hex("#090E1A", 0.72f), radius: 14);
            MaterialLayout.SetLayout(metaStrip, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(metaStrip, spacing: 16f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);

            _rewardsTxt = MaterialLayout.CreateText(metaStrip, string.Empty, 16.5f, MaterialTokens.Emerald, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_rewardsTxt, height: 22f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(metaStrip, flexW: true);

            _stakesHost = MaterialLayout.CreateChild(metaStrip, "StakesHost");
            MaterialLayout.SetLayout(_stakesHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_stakesHost, spacing: 16f, align: TextAnchor.MiddleRight);

            // Beat 3: Calm Exception-Only Setlist
            _setlistView = new ExceptionSetlistView();
            _setlistView.Mount(_gigDetailHost);
            _setlistView.SlotClicked += OpenSongPickerForSlot;

            // Full-Gig Commitment Strip
            var commitStrip = MaterialLayout.CreatePanel(_gigDetailHost, "FullGigCommitmentStrip", MaterialTokens.BgWell, radius: 11);
            MaterialLayout.SetLayout(commitStrip, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(commitStrip, spacing: 12f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

            _fullGigLeftTxt = MaterialLayout.CreateText(commitStrip, string.Empty, 12.5f, MaterialTokens.TextSecondary, FontWeight.Medium, allowOverflow: false);
            MaterialLayout.SetLayout(_fullGigLeftTxt, width: 0f, height: 18f, flexW: 1f, flexH: 0f, minW: 0f);

            _fullGigRightTxt = MaterialLayout.CreateText(commitStrip, string.Empty, 11.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_fullGigRightTxt, height: 16f, flexW: 0f, flexH: 0f);

            // Beat 4: Clean 2-Button Action Row
            var actionRow = MaterialLayout.CreateChild(_gigDetailHost, "Beat4_ActionRow");
            MaterialLayout.SetLayout(actionRow, height: 54f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(actionRow, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _swapBtn = new FretActionButton(height: 54f, fontSize: 21f, padX: 22, expandWidth: false);
            _swapBtn.Mount(actionRow);

            _startBtn = new FretActionButton(height: 54f, fontSize: 25f, padX: 26, expandWidth: true);
            _startBtn.Mount(actionRow);
        }

        private void MountInlineSongPicker(RectTransform stageRoot)
        {
            _pickerHost = MaterialLayout.CreateChild(stageRoot, "InlineSongPickerHost");
            MaterialLayout.SetLayout(_pickerHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_pickerHost, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _pickerHost.gameObject.SetActive(false);

            var top = MaterialLayout.CreateChild(_pickerHost, "PickerTop");
            MaterialLayout.SetLayout(top, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 12f, align: TextAnchor.MiddleLeft);

            _pickerTitle = MaterialLayout.CreateText(top, "SWAP SETLIST SONG", 30f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_pickerTitle, height: MaterialLayout.SafeLineHeight(30f), flexW: 1f, flexH: 0f);

            var backBtn = new FretActionButton(height: 38f, fontSize: 15f, padX: 16);
            backBtn.Mount(top);
            backBtn.Bind(new FretActionButtonProps("BACK TO GIG", FretButtonVariant.SecondaryTonal, MaterialTokens.Crimson, () =>
            {
                _isSongPickerOpen = false;
                BindActiveRightStage();
                BindFooter();
            }));

            var slotRailWrap = MaterialLayout.CreateChild(_pickerHost, "SlotRailWrap");
            MaterialLayout.SetLayout(slotRailWrap, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(slotRailWrap, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
            _pickerSlotRail = new PivotPillRail(padX: 0);
            _pickerSlotRail.Mount(slotRailWrap);
            _pickerSlotRail.TabSelected += id =>
            {
                if (int.TryParse(id, out int slotIdx))
                {
                    _pickerSlotIndex = slotIdx;
                    BindSongPicker();
                }
            };

            _pickerMetaTxt = MaterialLayout.CreateText(_pickerHost, string.Empty, MaterialTokens.TypeFloor, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true);
            _pickerMetaTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_pickerMetaTxt, height: 18f, flexW: 1f, flexH: 0f);

            _pickerSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 62f,
                Spacing = 8f,
                TitleFontSize = 18.5f,
                SubtitleFontSize = 13.5f,
                RowRadius = 11,
                RowPadX = 16,
                UnfocusedAlpha = 0.78f,
            });
            _pickerSpine.Mount(_pickerHost);
            _pickerSpine.ItemConfirmed += _ => ConfirmPickerSongSelection();

            var pickerActions = MaterialLayout.CreateChild(_pickerHost, "PickerActions");
            MaterialLayout.SetLayout(pickerActions, height: 52f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(pickerActions, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _pickerAutoSubBtn = new FretActionButton(height: 52f, fontSize: 19f, padX: 20);
            _pickerAutoSubBtn.Mount(pickerActions);

            _pickerAssignBtn = new FretActionButton(height: 52f, fontSize: 23f, padX: 24, expandWidth: true);
            _pickerAssignBtn.Mount(pickerActions);
        }

        // =========================================================================
        // SCREEN REFRESH ROUTER (03C vs 03D)
        // =========================================================================

        protected override void RefreshScreen()
        {
            EnsureLibraryPoolsFresh();
            var band = ResolveDisplayBand(out var passedIds, out _);
            if (band == null)
            {
                OpenBandSelect();
                return;
            }

            // Rehydrate committed Active Tour if Band.ActiveTourId is set (or replicated Dynamic Tour for Online Guest)
            _activeTour = ResolveCommittedActiveTour(band);
            _showingActiveTourView = _activeTour != null;

            SetActiveViewVisibility(_showingActiveTourView);

            if (_showingActiveTourView)
            {
                RefreshActiveTourView(band, _activeTour!, passedIds);
            }
            else
            {
                RefreshCatalogView(band);
            }

            BindFooter();
        }

        private void SetActiveViewVisibility(bool activeTourMode)
        {
            _catalogTopBar.gameObject.SetActive(!activeTourMode);
            _catalogSubBar.gameObject.SetActive(!activeTourMode);
            _catalogBodyRoot.gameObject.SetActive(!activeTourMode);

            _activeTopBar.gameObject.SetActive(activeTourMode);
            _activeSubBar.gameObject.SetActive(activeTourMode);
            _activeBodyRoot.gameObject.SetActive(activeTourMode);
        }

        private TourDefinition? ResolveCommittedActiveTour(BandRecord band)
        {
            if (YARG.Online.OnlineSessionManager.IsClient && YARG.Online.OnlineSessionManager.ActiveReplicatedDynamicTour != null)
            {
                return YARG.Online.OnlineSessionManager.ActiveReplicatedDynamicTour;
            }

            if (string.IsNullOrWhiteSpace(band.ActiveTourId))
            {
                return null;
            }

            var restored = AccountContainer.TryRestoreActiveTour(band);
            if (restored != null)
            {
                return restored;
            }

            var idx = TourSessionManager.GetOrRebuildTourIndex();
            return idx.GetTour(band.ActiveTourId);
        }

        // =========================================================================
        // BIND 03C · TOUR CATALOG & SEARCH BROWSER
        // =========================================================================

        private void RefreshCatalogView(BandRecord? band)
        {
            if (band == null) return;
            string dot = MaterialTokens.MidDot();
            var index = TourSessionManager.GetOrRebuildTourIndex();
            var completedTourIds = AccountContainer.GetBandCompletedTourIds(band.Id);
            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);

            _catalogBandChipTxt.text = $"{band.BandName.ToUpperInvariant()} {dot} ERA {era.EraNumber}";

            bool hasSearch = !string.IsNullOrWhiteSpace(_searchQuery);
            _searchClearBtn.gameObject.SetActive(hasSearch);
            _searchPillBorder.gameObject.SetActive(hasSearch || (_searchInput != null && _searchInput.isFocused));
            _searchPillBg.color = hasSearch ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.14f) : MaterialTokens.BgTonal;

            // Sub bar category pivot pills
            var pills = new List<PivotPillItem>(CatalogCategories.Length);
            foreach (var c in CatalogCategories)
            {
                Color? dotCol = c.IsWager ? MaterialTokens.Hex("#F87171") : null;
                pills.Add(new PivotPillItem(c.Id, c.Label, null, dotCol));
            }
            _catalogCategoryRail.Bind(new PivotPillRailProps
            {
                Items = pills,
                ActiveId = hasSearch ? string.Empty : _activeCatalogCategoryId,
                ShowBlueFretIndicator = true,
                RightHintText = $"{_fullPool.Count:N0} LIBRARY SONGS READY FOR TOURS",
            });

            // Query TourCatalogIndex (< 5 ms across 2,000+ tours!)
            _visibleCatalogTours.Clear();
            if (hasSearch)
            {
                _visibleCatalogTours.AddRange(index.Search(_searchQuery, categoryFilter: null, maxResults: MAX_SPINE_TOURS));
                _searchCountTxt.text = $"{_visibleCatalogTours.Count} MATCHES";
            }
            else
            {
                var catSpec = CatalogCategories.FirstOrDefault(c =>
                    string.Equals(c.Id, _activeCatalogCategoryId, StringComparison.OrdinalIgnoreCase));
                if (catSpec.Id == "featured" || string.IsNullOrEmpty(catSpec.Id))
                {
                    // Featured tab shows Featured curated tours + RealGuitar showcase + top dynamic highlights
                    var featured = index.Search(null, TourCategory.Featured, maxResults: 20);
                    var realGuitar = index.Search(null, TourCategory.RealGuitar, maxResults: 10);
                    var topGenres = index.Search(null, TourCategory.Genre, maxResults: 6);
                    var topDecades = index.Search(null, TourCategory.Decade, maxResults: 6);
                    var topArtists = index.Search(null, TourCategory.Artist, maxResults: 12);
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var t in featured.Concat(realGuitar).Concat(topGenres).Concat(topDecades).Concat(topArtists))
                    {
                        if (seen.Add(t.Id)) _visibleCatalogTours.Add(t);
                    }
                }
                else
                {
                    _visibleCatalogTours.AddRange(index.Search(null, catSpec.Category, maxResults: MAX_SPINE_TOURS));
                }

                _searchCountTxt.text = $"{index.TotalTourCount:N0} TOURS";
            }

            // Populate pooled left spine
            var rows = new List<SpineRowProps>(_visibleCatalogTours.Count);
            foreach (var tour in _visibleCatalogTours)
            {
                bool cleared = completedTourIds.Contains(tour.Id);
                string catLabel = FormatCategoryLabel(tour.Category);
                string cueText = cleared
                    ? "CLEARED"
                    : tour.IsWager
                        ? "HIGH STAKES"
                        : $"{tour.GigCount} Gigs";
                Color cueCol = cleared
                    ? MaterialTokens.Gold
                    : tour.IsWager
                        ? MaterialTokens.CrimsonSoft
                        : MaterialTokens.EmeraldMint;
                Color? cueBg = cleared
                    ? MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.16f)
                    : null;

                string originTag = tour.IsDynamic
                    ? "<color=#38BDF8><b>AUTO-GENERATED</b></color>"
                    : "<color=#FACC15><b>CURATED</b></color>";

                rows.Add(new SpineRowProps
                {
                    Id = tour.Id,
                    Title = tour.Name,
                    Subtitle = $"{originTag} {dot} {catLabel} {dot} {tour.GigCount} Gigs",
                    RightCueText = cueText,
                    RightCueColor = cueCol,
                    RightCueBg = cueBg,
                });
            }

            if (rows.Count == 0)
            {
                rows.Add(new SpineRowProps
                {
                    Id = "empty",
                    Title = "No Matching Tours",
                    Subtitle = hasSearch ? $"No tours matched '{_searchQuery}'" : "Scan more songs in Settings -> Song Folders",
                    RightCueText = "0 HITS",
                    RightCueColor = MaterialTokens.TextMuted,
                });
            }

            _catalogSpine.Bind(rows);

            int focusIdx = 0;
            if (!string.IsNullOrWhiteSpace(_selectedTourId))
            {
                int found = _visibleCatalogTours.FindIndex(t => string.Equals(t.Id, _selectedTourId, StringComparison.OrdinalIgnoreCase));
                if (found >= 0) focusIdx = found;
            }
            _catalogSpine.SetFocusedIndex(focusIdx, notify: false, scrollToFocused: false);
            _selectedTourId = FocusedCatalogTour?.Id;

            BindCatalogDetailStage(band);
        }

        private void BindCatalogDetailStage(BandRecord? band)
        {
            var tour = FocusedCatalogTour;
            string dot = MaterialTokens.MidDot();
            string star = MaterialTokens.StarGlyph();

            if (tour == null)
            {
                _catOriginPill.SetVisible(false);
                _catDetailKicker.text = "TOUR CATALOG";
                _catDetailTitle.text = "NO TOURS AVAILABLE";
                _catPayoutTxt.text = string.Empty;
                _catPreviewListHost.DestroyChildren();
                _catUnlocksRowHost.DestroyChildren();
                _catCommitNoteTxt.text = "Add song folders in Settings to automatically synthesize thousands of Artist, Genre, and Decade tours.";
                _catCommitBtn.Bind(new FretActionButtonProps("CLEAR SEARCH", FretButtonVariant.SecondaryTonal, MaterialTokens.Amber, ClearSearch));
                return;
            }

            long totalCash = tour.CompletionBonusCash + tour.Gigs.Sum(g => g.BonusCash);
            long totalFans = tour.CompletionBonusFans + tour.Gigs.Sum(g => g.BonusFans);
            int totalFt = tour.CompletionForgeTokens + tour.Gigs.Sum(g => g.ForgeTokenReward);

            _catOriginPill.SetVisible(true);
            Color originCol = tour.IsDynamic ? MaterialTokens.Sky : MaterialTokens.Gold;
            _catOriginPill.Bind(new BadgePillProps(
                tour.IsDynamic ? "AUTO-GENERATED" : "CURATED",
                MaterialTokens.WithAlpha(originCol, 0.18f),
                originCol));

            _catDetailKicker.text = $"{FormatCategoryLabel(tour.Category).ToUpperInvariant()} {dot} {tour.BandFormat.ToUpperInvariant()} {dot} {tour.GigCount} GIGS";
            _catDetailTitle.text = tour.Name;
            _catPayoutTxt.text = $"+${totalCash:N0}   <color=#38BDF8>+{totalFans:N0} Fans</color>" +
                (totalFt > 0 ? $"   <color=#FACC15>+{totalFt} FT</color>" : string.Empty);
            _catCurveHeaderTxt.text = $"DIFFICULTY PROGRESSION CURVE (GIG 1 -> GIG {tour.GigCount})";

            // Gig / Setlist Preview Rows (3 compact summary stops, or up to 6 when Preview All Gigs is active)
            _catPreviewListHost.DestroyChildren();
            var previewIndices = new List<int>();
            if (_previewAllGigs || tour.Gigs.Count <= 3)
            {
                for (int i = 0; i < Math.Min(tour.Gigs.Count, 6); i++) previewIndices.Add(i);
            }
            else
            {
                previewIndices.Add(0);
                previewIndices.Add(1);
                previewIndices.Add(tour.Gigs.Count - 1);
            }

            foreach (int gi in previewIndices)
            {
                var g = tour.Gigs[gi];
                bool isFinale = gi == tour.Gigs.Count - 1 && tour.Gigs.Count > 1;
                var row = MaterialLayout.CreatePanel(_catPreviewListHost, $"PrevGig_{gi}", MaterialTokens.BgTonalSoft, radius: 10);
                MaterialLayout.SetLayout(row, height: _previewAllGigs && previewIndices.Count > 3 ? 28f : 34f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 12f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);

                var num = MaterialLayout.CreateText(row, $"{gi + 1:00}", 12.5f, isFinale ? MaterialTokens.Gold : MaterialTokens.TextMuted, FontWeight.Heavy, allowOverflow: true);
                MaterialLayout.SetLayout(num, width: 22f, height: 18f, flexW: 0f, flexH: 0f);

                var gName = MaterialLayout.CreateText(row, g.VenueName.Length > 0 ? g.VenueName : g.Name, 14f, isFinale ? MaterialTokens.Gold : MaterialTokens.TextBright, FontWeight.Bold, allowOverflow: false);
                MaterialLayout.SetLayout(gName, width: 185f, height: 18f, flexW: 0f, flexH: 0f);

                string trackPreview = BuildCompactSlotPreview(g, dot);
                var tracksTxt = MaterialLayout.CreateText(row, trackPreview, 13f, MaterialTokens.TextSecondary, FontWeight.Regular, allowOverflow: false);
                MaterialLayout.SetLayout(tracksTxt, width: 0f, height: 18f, flexW: 1f, flexH: 0f, minW: 0f);

                string tierTag = isFinale
                    ? $"{star} Headliner" + (g.ForgeTokenReward > 0 ? $" {dot} +{g.ForgeTokenReward} FT" : string.Empty)
                    : $"Era {g.RequiredEra} {dot} {g.Slots.Count} Songs";
                var rightTag = MaterialLayout.CreateText(row, tierTag, 12.5f, isFinale ? MaterialTokens.Gold : MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(rightTag, height: 18f, flexW: 0f, flexH: 0f);
            }

            // Live Tour-Exclusive Shop Unlocks Strip
            var shopUnlocks = TourSessionManager.ShopCatalog.GetItemsForTour(tour);
            _catUnlocksHeaderTxt.text = shopUnlocks.Count > 0
                ? $"{star} TOUR-EXCLUSIVE SHOP UNLOCKS ({shopUnlocks.Count})"
                : $"{star} TOUR COMPLETION REWARDS";
            _catUnlocksRowHost.DestroyChildren();

            if (shopUnlocks.Count > 0)
            {
                foreach (var item in shopUnlocks.Take(3))
                {
                    Color accent = item.Category switch
                    {
                        "Guitar" or "Bass" => MaterialTokens.Cyan,
                        "Highway" => MaterialTokens.Amber,
                        "ColorProfile" => MaterialTokens.EmeraldMint,
                        _ => MaterialTokens.Gold,
                    };
                    string catSub = item.Category switch
                    {
                        "Guitar" or "Bass" => "3D .yarginst Guitar",
                        "Highway" => "Exclusive Highway",
                        "ColorProfile" => "Exclusive Fret Gems",
                        _ => "Enamel Flex Badge",
                    };
                    string badgeCode = item.Category switch
                    {
                        "Guitar" or "Bass" => "3D",
                        "Highway" => "HW",
                        "ColorProfile" => "GM",
                        _ => star,
                    };

                    var card = MaterialLayout.CreatePanel(_catUnlocksRowHost, $"Unlock_{item.Id}", MaterialTokens.BgTonal, radius: 10, borderColor: MaterialTokens.Hairline, borderThickness: 1);
                    MaterialLayout.SetLayout(card, width: 80f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(card, spacing: 10f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleLeft);

                    var iconBox = MaterialLayout.CreatePanel(card, "Icon", MaterialTokens.WithAlpha(accent, 0.22f), radius: 8);
                    MaterialLayout.SetLayout(iconBox, width: 32f, height: 32f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(iconBox, align: TextAnchor.MiddleCenter);
                    var iconTxt = MaterialLayout.CreateText(iconBox, badgeCode, 13f, accent, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                    MaterialLayout.SetLayout(iconTxt, height: 18f, flexW: 0f, flexH: 0f);

                    var txtCol = MaterialLayout.CreateChild(card, "TxtCol");
                    MaterialLayout.SetLayout(txtCol, width: 0f, flexW: 1f, flexH: 0f, minW: 0f);
                    MaterialLayout.AddVLayout(txtCol, spacing: 1f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                    var nm = MaterialLayout.CreateText(txtCol, item.Name, 13f, MaterialTokens.TextBright, FontWeight.Bold, allowOverflow: false);
                    MaterialLayout.SetLayout(nm, height: 17f, flexW: 1f, flexH: 0f);
                    var sb = MaterialLayout.CreateText(txtCol, catSub, 11.5f, accent, FontWeight.Medium, allowOverflow: false);
                    MaterialLayout.SetLayout(sb, height: 15f, flexW: 1f, flexH: 0f);
                }
            }
            else
            {
                var fallback = MaterialLayout.CreatePanel(_catUnlocksRowHost, "CoreRewardsNote", MaterialTokens.BgTonalSoft, radius: 10);
                MaterialLayout.SetLayout(fallback, width: 100f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(fallback, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);
                var t = MaterialLayout.CreateText(fallback, $"Earn +${tour.CompletionBonusCash:N0} Completion Bonus, +{tour.CompletionBonusFans:N0} Band Fans & +{tour.CompletionForgeTokens} Forge Token(s) on full tour clear.", 13f, MaterialTokens.TextSecondary, FontWeight.Medium, allowOverflow: false);
                MaterialLayout.SetLayout(t, width: 0f, height: 18f, flexW: 1f, flexH: 0f, minW: 0f);
            }

            string bandName = band?.BandName ?? "Your Band";
            _catCommitNoteTxt.text = $"<b>Tour Commitment:</b> Focuses {bandName} on this {tour.GigCount}-gig run until cleared. You can freely exit to Settings, Menus & Gear Shop between gigs without canceling.";

            string ctaLabel = tour.IsWager ? "ENTER WAGER CIRCUIT" : "COMMIT TO TOUR";
            _catCommitBtn.Bind(new FretActionButtonProps(ctaLabel, FretButtonVariant.PrimaryCyan, MaterialTokens.Emerald, CommitFocusedCatalogTour));
        }

        private void CommitFocusedCatalogTour()
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Following Host's Band Tour — only the Host commits or switches tours.");
                return;
            }

            var band = CouchSessionService.GetActiveBand();
            var tour = FocusedCatalogTour;
            if (band == null || tour == null) return;

            if (AccountContainer.CommitBandToTour(band.Id, tour))
            {
                _selectedGigId = null;
                _isSongPickerOpen = false;
                _rollCache.Clear();
                if (YARG.Online.OnlineSessionManager.IsHost)
                {
                    YARG.Online.OnlineSessionManager.RefreshHostBandSnapshot();
                }
                ToastManager.ToastSuccess($"Committed {band.BandName} to '{tour.Name}'!");
                RefreshScreen();
            }
        }

        // =========================================================================
        // BIND 03D · ACTIVE TOUR COMMITMENT HUB
        // =========================================================================

        private void RefreshActiveTourView(BandRecord band, TourDefinition tour, HashSet<string> passedIds)
        {
            string dot = MaterialTokens.MidDot();
            var account = CouchSessionService.GetActiveAccount();

            _visibleActiveGigs.Clear();
            _visibleActiveGigs.AddRange(tour.Gigs);

            int totalGigs = Math.Max(1, _visibleActiveGigs.Count);
            int clearedCount = _visibleActiveGigs.Count(g => passedIds.Contains(g.Id));
            int pct = Mathf.RoundToInt(100f * clearedCount / totalGigs);

            // Top Header
            _activeTitleTxt.text = tour.Name.ToUpperInvariant();
            _activeProgressPillTxt.text = $"{clearedCount} / {totalGigs} GIGS CLEARED {dot} {pct}%";
            _activeBandWalletTxt.text = $"{band.BandName} {dot} <color=#22C55E><b>${account?.CurrencyBalance ?? 0L:N0}</b></color>";

            var completedTourIds = AccountContainer.GetBandCompletedTourIds(band.Id);
            var activeExclusives = TourSessionManager.ShopCatalog.GetActiveTourExclusiveItems(
                band, completedTourIds, CombineTourTags(tour), BuildCompletedTourTags(completedTourIds));
            _activeShopCountTxt.text = $"{activeExclusives.Count} UNLOCKED";

            // Segmented Commitment Progress Bar (pooled, zero Destroy!)
            int nextIdx = _visibleActiveGigs.FindIndex(g => !passedIds.Contains(g.Id));
            if (nextIdx < 0) nextIdx = totalGigs - 1;
            int segCount = Math.Min(_visibleActiveGigs.Count, _progressSegmentPool.Count);
            for (int i = 0; i < _progressSegmentPool.Count; i++)
            {
                if (i < segCount)
                {
                    _progressSegmentPool[i].gameObject.SetActive(true);
                    bool cleared = passedIds.Contains(_visibleActiveGigs[i].Id);
                    bool isNext = !cleared && i == nextIdx;
                    _progressSegmentPool[i].color = cleared
                        ? MaterialTokens.Emerald
                        : isNext
                            ? MaterialTokens.Cyan
                            : MaterialTokens.BgElevated;
                }
                else
                {
                    _progressSegmentPool[i].gameObject.SetActive(false);
                }
            }

            // Left 1D Gig Spine (ONLY this active tour's progressive gigs!)
            var rows = new List<SpineRowProps>(_visibleActiveGigs.Count);
            for (int i = 0; i < _visibleActiveGigs.Count; i++)
            {
                var g = _visibleActiveGigs[i];
                bool cleared = passedIds.Contains(g.Id);
                bool eraLocked = band.CurrentEra < g.RequiredEra;
                var readiness = EvaluateCachedOrLiveReadiness(g);
                int swapsNeeded = readiness.MissingRequired + readiness.InstalledWrongInstrument;

                string cueText;
                Color cueCol;
                Color? cueBg = null;

                if (cleared)
                {
                    cueText = "CLEARED";
                    cueCol = MaterialTokens.EmeraldBright;
                    cueBg = MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.14f);
                }
                else if (eraLocked)
                {
                    cueText = $"ERA {g.RequiredEra}";
                    cueCol = MaterialTokens.TextMuted;
                }
                else if (swapsNeeded > 0)
                {
                    cueText = $"{swapsNeeded} swap{(swapsNeeded == 1 ? "" : "s")}";
                    cueCol = MaterialTokens.Amber;
                }
                else if (g.ForgeTokenReward > 0)
                {
                    cueText = $"+{g.ForgeTokenReward} FT";
                    cueCol = MaterialTokens.Gold;
                }
                else
                {
                    cueText = i == nextIdx ? "NEXT" : "READY";
                    cueCol = i == nextIdx ? MaterialTokens.Cyan : MaterialTokens.EmeraldMint;
                }

                string tierSub = g.IsHeadliner ? $"Headliner {dot} {g.VenueName}" : $"Era {g.RequiredEra} {dot} {g.VenueName}";
                rows.Add(new SpineRowProps
                {
                    Id = g.Id,
                    Title = g.Name,
                    Subtitle = tierSub,
                    RightCueText = cueText,
                    RightCueColor = cueCol,
                    RightCueBg = cueBg,
                });
            }

            _gigSpine.Bind(rows);

            int focusIdx = nextIdx;
            if (!string.IsNullOrWhiteSpace(_selectedGigId))
            {
                int found = _visibleActiveGigs.FindIndex(g => string.Equals(g.Id, _selectedGigId, StringComparison.OrdinalIgnoreCase));
                if (found >= 0) focusIdx = found;
            }
            _gigSpine.SetFocusedIndex(Mathf.Clamp(focusIdx, 0, Math.Max(0, _visibleActiveGigs.Count - 1)), notify: false, scrollToFocused: false);
            _selectedGigId = CurrentGig?.Id;

            BindActiveRightStage();
        }

        private void BindActiveRightStage()
        {
            var band = ResolveDisplayBand(out _, out bool isRemoteReadOnly);
            var gig = CurrentGig;
            if (band == null || gig == null || _activeTour == null)
            {
                _gigDetailHost.gameObject.SetActive(false);
                _pickerHost.gameObject.SetActive(false);
                return;
            }

            bool showPicker = _isSongPickerOpen && !isRemoteReadOnly;
            _gigDetailHost.gameObject.SetActive(!showPicker);
            _pickerHost.gameObject.SetActive(showPicker);

            if (showPicker)
            {
                BindSongPicker();
                return;
            }

            string dot = MaterialTokens.MidDot();
            string star = MaterialTokens.StarGlyph();
            int gigIdx = Math.Max(0, _visibleActiveGigs.IndexOf(gig));
            var roll = GetOrCreateRoll(gig);
            bool eraLocked = band.CurrentEra < gig.RequiredEra;
            int unresolved = roll.Slots.Count(s => s.AssignedSong == null);

            _detailKicker.text = $"ACTIVE TOUR {dot} GIG {gigIdx + 1} OF {_visibleActiveGigs.Count} {dot} {gig.BandFormat.ToUpperInvariant()}";
            _detailTitle.text = gig.Name;
            _detailVenueDesc.text = $"{gig.VenueName} — {gig.Description}";

            string tokenTxt = gig.ForgeTokenReward > 0 ? $"   <color=#FACC15>+{gig.ForgeTokenReward} FT</color>" : string.Empty;
            string buyInTxt = gig.IsWager && gig.WagerBuyIn > 0 ? $"<color=#FCA5A5>-${gig.WagerBuyIn:N0} Buy-In</color> -> " : string.Empty;
            _rewardsTxt.text = $"{buyInTxt}+${gig.BonusCash:N0}   <color=#38BDF8>+{gig.BonusFans:N0} Fans</color>{tokenTxt}";

            _stakesHost.DestroyChildren();
            if (gig.MinAverageStars > 0f)
            {
                var st = MaterialLayout.CreateText(_stakesHost, $"{star} Goal >= {gig.MinAverageStars:0.0}*", 13.5f, MaterialTokens.Gold, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(st, height: 20f, flexW: 0f, flexH: 0f);
            }
            if (gig.MinAveragePercent > 0f)
            {
                var acc = MaterialLayout.CreateText(_stakesHost, $"Accuracy >= {Math.Round(gig.MinAveragePercent * 100f)}%", 13.5f, MaterialTokens.Gold, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(acc, height: 20f, flexW: 0f, flexH: 0f);
            }
            if (gig.Modifiers.Contains(GigModifierKind.RowdyCrowd))
            {
                var rc = MaterialLayout.CreateText(_stakesHost, "Rowdy Crowd 1.5x", 13.5f, MaterialTokens.Amber, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(rc, height: 20f, flexW: 0f, flexH: 0f);
            }
            if (gig.Modifiers.Contains(GigModifierKind.NoSafetyNet))
            {
                var ns = MaterialLayout.CreateText(_stakesHost, "No Safety Net", 13.5f, MaterialTokens.CrimsonSoft, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(ns, height: 20f, flexW: 0f, flexH: 0f);
            }

            var slotRows = new List<ExceptionSetlistRowProps>(roll.Slots.Count);
            for (int i = 0; i < roll.Slots.Count; i++)
            {
                var s = roll.Slots[i];
                if (s.AssignedSong != null)
                {
                    var state = s.IsSubstituted ? SetlistRowState.Substituted : SetlistRowState.Ready;
                    string? issueTitle = null;
                    string? issueSub = null;
                    if (YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
                    {
                        var hash = YARG.Core.Song.HashWrapper.FromString(s.AssignedSong.SongHash.AsSpan());
                        var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(hash);
                        if (!own.AllPeersHaveSong)
                        {
                            unresolved++;
                            state = SetlistRowState.NotInstalled;
                            issueTitle = own.FormatShortBadge();
                            string detail = YARG.Online.OnlineSessionManager.FormatSongOwnershipDetail(hash);
                            issueSub = string.IsNullOrEmpty(detail) ? "Press Swap to pick a shared song" : detail;
                        }
                    }
                    slotRows.Add(new ExceptionSetlistRowProps(
                        i,
                        s.AssignedSong.Name,
                        s.AssignedSong.Artist,
                        state,
                        issueTitle,
                        issueSub));
                }
                else if (s.InstalledButUnplayableForBand)
                {
                    slotRows.Add(new ExceptionSetlistRowProps(
                        i,
                        s.Rule.RequiredTitle ?? s.Rule.Label,
                        s.Rule.RequiredArtist ?? string.Empty,
                        SetlistRowState.SwitchInstrument,
                        "Switch Instrument",
                        "Chart not playable for current seat — click to swap"));
                }
                else
                {
                    slotRows.Add(new ExceptionSetlistRowProps(
                        i,
                        s.Rule.RequiredTitle ?? s.Rule.Label,
                        s.Rule.RequiredArtist ?? string.Empty,
                        SetlistRowState.NotInstalled,
                        "Import Required",
                        "Track not installed — click to substitute"));
                }
            }

            _setlistView.Bind(new ExceptionSetlistProps
            {
                HeaderLeft = $"FULL GIG SETLIST {dot} {roll.Slots.Count} SONGS",
                HeaderAttentionRight = unresolved > 0
                    ? $"{unresolved} song{(unresolved == 1 ? "" : "s")} need{(unresolved == 1 ? "s" : "")} attention before launch"
                    : null,
                Rows = slotRows,
            });

            // Full-Gig Commitment Strip
            _fullGigLeftTxt.text = $"<b>Full {roll.Slots.Count}-song gig</b> — finish the set to settle cash, fans & tour progress.";
            var tourShopUnlocks = TourSessionManager.ShopCatalog.GetItemsForTour(_activeTour);
            _fullGigRightTxt.text = tourShopUnlocks.Count > 0
                ? $"CLEAR TOUR TO KEEP {tourShopUnlocks.Count} EXCLUSIVES FOREVER"
                : $"CLEAR TOUR FOR +${_activeTour.CompletionBonusCash:N0} BONUS";

            // Action Row (Online Guest Wager opt-in vs Host Swap/Launch)
            if (isRemoteReadOnly)
            {
                _swapBtn.Bind(new FretActionButtonProps(
                    "ONLINE LOBBY",
                    FretButtonVariant.SecondaryTonal,
                    MaterialTokens.Cyan,
                    () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby)));

                var snap = YARG.Online.OnlineSessionManager.ActiveBandSnapshot;
                bool activeWager = (gig.IsWager && gig.WagerBuyIn > 0) || (snap != null && snap.ActiveGigIsWager && snap.ActiveGigWagerBuyIn > 0);
                if (activeWager)
                {
                    long buyIn = snap != null && snap.ActiveGigWagerBuyIn > 0 ? snap.ActiveGigWagerBuyIn : gig.WagerBuyIn;
                    bool optedIn = YARG.Online.OnlineSessionManager.Client?.OptedIntoGuestWager ?? false;
                    _startBtn.Bind(new FretActionButtonProps(
                        optedIn ? $"WAGER MATCHED (${buyIn:N0}) · CLICK TO REFUND" : $"MATCH ${buyIn:N0} WAGER BUY-IN (100% PAYOUT)",
                        optedIn ? FretButtonVariant.WarningAmber : FretButtonVariant.PrimaryCyan,
                        optedIn ? MaterialTokens.Amber : MaterialTokens.Gold,
                        () =>
                        {
                            YARG.Online.OnlineSessionManager.TryToggleGuestWagerMatch(!optedIn, out string msg);
                            if (!string.IsNullOrEmpty(msg)) ToastManager.ToastInformation(msg);
                            RefreshScreen();
                        }));
                }
                else
                {
                    _startBtn.Bind(new FretActionButtonProps(
                        "FOLLOWING HOST'S BAND TOUR",
                        FretButtonVariant.MutedLocked,
                        null,
                        TryStartCurrentGig));
                }
                return;
            }
            string swapLabel = unresolved > 0
                ? $"SWAP {unresolved} SONG{(unresolved == 1 ? "" : "S")}"
                : "SWAP SONGS";
            _swapBtn.Bind(new FretActionButtonProps(swapLabel, FretButtonVariant.SecondaryTonal, MaterialTokens.Gold, OpenSongPickerForBestSlot));

            if (eraLocked)
            {
                long reqFans = GetRequiredFansForEra(gig.RequiredEra);
                _startBtn.Bind(new FretActionButtonProps($"LOCKED · NEED ERA {gig.RequiredEra} ({reqFans:N0} FANS)", FretButtonVariant.MutedLocked, MaterialTokens.TextMuted, TryStartCurrentGig));
            }
            else if (unresolved > 0)
            {
                _startBtn.Bind(new FretActionButtonProps($"AUTO-SUB {unresolved} & START GIG", FretButtonVariant.PrimaryCyan, MaterialTokens.Emerald, AutoSubstituteAndTryStart));
            }
            else
            {
                _startBtn.Bind(new FretActionButtonProps($"START FULL GIG {dot} {roll.Slots.Count} SONGS", FretButtonVariant.PrimaryCyan, MaterialTokens.Emerald, TryStartCurrentGig));
            }
        }

        private void BindSongPicker()
        {
            var gig = CurrentGig;
            if (gig == null) return;
            var roll = GetOrCreateRoll(gig);
            if (roll.Slots.Count == 0) return;

            _pickerSlotIndex = Mathf.Clamp(_pickerSlotIndex, 0, roll.Slots.Count - 1);
            var slot = roll.Slots[_pickerSlotIndex];
            string dot = MaterialTokens.MidDot();

            _pickerTitle.text = $"SWAP SLOT {_pickerSlotIndex + 1:00}: {slot.Rule.Label.ToUpperInvariant()}";

            var slotTabs = new List<PivotPillItem>(roll.Slots.Count);
            for (int i = 0; i < roll.Slots.Count; i++)
            {
                bool needsFix = roll.Slots[i].AssignedSong == null;
                slotTabs.Add(new PivotPillItem(i.ToString(), $"Slot {i + 1:00}", needsFix ? "!" : "OK", needsFix ? MaterialTokens.Amber : MaterialTokens.Emerald));
            }
            _pickerSlotRail.Bind(new PivotPillRailProps
            {
                Items = slotTabs,
                ActiveId = _pickerSlotIndex.ToString(),
                ShowBlueFretIndicator = true,
            });

            _pickerCandidates = TourSessionManager.GetSubstituteSongCandidates(roll.Slots, _pickerSlotIndex, out _pickerSongsByHash, maxResults: 120);
            _pickerMetaTxt.text = $"{_pickerCandidates.Count} PLAYABLE NON-STOCK TRACKS FOR YOUR BAND";

            bool onlineMulti = YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1;
            if (onlineMulti && _pickerCandidates.Count > 1)
            {
                _pickerCandidates = _pickerCandidates
                    .OrderByDescending(c => YARG.Online.OnlineSessionManager.IsSongOwnedByAllPeers(
                        YARG.Core.Song.HashWrapper.FromString(c.SongHash.AsSpan())))
                    .ToList();
            }

            _pickerMetaTxt.text = _pickerCandidates.Count == 0
                ? "NO PLAYABLE NON-STOCK SONGS FOUND FOR CURRENT SEATED INSTRUMENTS"
                : onlineMulti
                    ? $"{_pickerCandidates.Count} PLAYABLE SONGS (SHARED ONLINE SONGS FIRST · GREEN ASSIGN · LEFT/RIGHT SLOT)"
                    : $"{_pickerCandidates.Count} PLAYABLE NON-STOCK TRACKS FOR YOUR BAND";

            var rows = new List<SpineRowProps>(_pickerCandidates.Count);
            foreach (var c in _pickerCandidates)
            {
                bool isAssigned = slot.AssignedSong != null &&
                    string.Equals(slot.AssignedSong.SongHash, c.SongHash, StringComparison.OrdinalIgnoreCase);

                string cueText = isAssigned ? "CURRENT" : (c.HasRealGuitar ? "REAL GTR" : "READY");
                Color cueCol = isAssigned ? MaterialTokens.EmeraldBright : (c.HasRealGuitar ? MaterialTokens.Cyan : MaterialTokens.EmeraldMint);
                Color? cueBg = isAssigned ? MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.16f) : null;

                if (onlineMulti)
                {
                    var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(
                        YARG.Core.Song.HashWrapper.FromString(c.SongHash.AsSpan()));
                    cueText = isAssigned ? $"CURRENT {own.FormatShortBadge()}" : own.FormatShortBadge();
                    cueCol = own.AllPeersHaveSong ? (isAssigned ? MaterialTokens.EmeraldBright : MaterialTokens.Cyan) : MaterialTokens.AmberSoft;
                    cueBg = MaterialTokens.WithAlpha(cueCol, 0.16f);
                }

                rows.Add(new SpineRowProps
                {
                    Id = c.SongHash,
                    Title = c.Name,
                    Subtitle = $"{c.Artist} {dot} {(string.IsNullOrWhiteSpace(c.Source) ? "Custom" : c.Source.ToUpperInvariant())}",
                    RightCueText = cueText,
                    RightCueColor = cueCol,
                    RightCueBg = cueBg,
                });
            }

            _pickerSpine.Bind(rows);
            _pickerSpine.SetFocusedIndex(0, notify: false, scrollToFocused: false);

            int unresolved = roll.Slots.Count(s => s.AssignedSong == null);
            _pickerAutoSubBtn.Bind(new FretActionButtonProps(
                unresolved > 0 ? $"AUTO-SUB ALL ({unresolved})" : "RANDOM PICK",
                FretButtonVariant.SecondaryTonal,
                MaterialTokens.Gold,
                AutoSubstituteUnresolvedForCurrentGig));

            _pickerAssignBtn.Bind(new FretActionButtonProps(
                "ASSIGN TRACK TO SLOT",
                FretButtonVariant.PrimaryCyan,
                MaterialTokens.Emerald,
                ConfirmPickerSongSelection));
        }

        private void BindFooter()
        {
            if (!_showingActiveTourView)
            {
                string previewLabel = _previewAllGigs ? "Compact Preview" : $"Preview All {FocusedCatalogTour?.GigCount ?? 0} Gigs";
                _shell.Footer.Bind(new FretFooterProps
                {
                    Hints = new[]
                    {
                        new FretHintItem(MaterialTokens.Emerald, "Commit to Tour", OnFretGreen),
                        new FretHintItem(MaterialTokens.Crimson, "Back", OnFretRed),
                        new FretHintItem(MaterialTokens.Gold, previewLabel, OnFretYellow),
                        new FretHintItem(MaterialTokens.Blue, "Next Category", OnFretBlue),
                        new FretHintItem(MaterialTokens.Amber, "Search Tours", OnFretOrange),
                    },
                    RightCaption = "FRETSHIFT TOUR BROWSER · 03C",
                });
                return;
            }

            if (_isSongPickerOpen)
            {
                _shell.Footer.Bind(new FretFooterProps
                {
                    Hints = new[]
                    {
                        new FretHintItem(MaterialTokens.Emerald, "Assign Track", OnFretGreen),
                        new FretHintItem(MaterialTokens.Crimson, "Back to Gig", OnFretRed),
                        new FretHintItem(MaterialTokens.Gold, "Auto-Sub All", OnFretYellow),
                        new FretHintItem(MaterialTokens.Blue, "Next Slot", OnFretBlue),
                        new FretHintItem(MaterialTokens.Amber, "Tour Gear Shop", OpenTourGearShop),
                    },
                    RightCaption = "INLINE SETLIST SWAPPER · NON-STOCK LIBRARY",
                });
                return;
            }

            var band = CouchSessionService.GetActiveBand();
            var completed = band != null ? AccountContainer.GetBandCompletedTourIds(band.Id) : new HashSet<string>();
            int unlockCount = _activeTour != null
                ? TourSessionManager.ShopCatalog.GetActiveTourExclusiveItems(band, completed, CombineTourTags(_activeTour), BuildCompletedTourTags(completed)).Count
                : 0;

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "Start Full Gig", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Main Menu (Keeps Tour)", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Swap Song", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, $"Tour Gear Shop ({unlockCount})", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Abandon Tour", OnFretOrange),
                },
                RightCaption = "ACTIVE TOUR HUB · 03D",
            });
        }

        // =========================================================================
        // LOCKED 5-FRET & INPUT ACTIONS
        // =========================================================================

        protected override void Update()
        {
            base.Update();

            if (!_showingActiveTourView && _searchInput != null && _searchInput.isFocused)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    _searchInput.DeactivateInputField();
                    if (!string.IsNullOrEmpty(_searchQuery)) ClearSearch();
                }
                else if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                {
                    _searchInput.DeactivateInputField();
                }
            }
        }

        protected override void OnNavigateVertical(int delta)
        {
            if (!_showingActiveTourView)
            {
                if (_searchInput != null && _searchInput.isFocused) return;
                _catalogSpine.MoveFocus(delta);
                return;
            }

            if (_isSongPickerOpen) _pickerSpine.MoveFocus(delta);
            else _gigSpine.MoveFocus(delta);
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            MaterialLayout.ResetHoverGuardForNewScreen();
            OnNavigateVertical(direction);
            return true;
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (!_showingActiveTourView)
            {
                if (_searchInput != null && _searchInput.isFocused) return;
                CycleCatalogCategory(delta);
                return;
            }

            if (_isSongPickerOpen)
            {
                var gig = CurrentGig;
                if (gig == null || gig.Slots.Count == 0) return;
                _pickerSlotIndex = ((_pickerSlotIndex + delta) % gig.Slots.Count + gig.Slots.Count) % gig.Slots.Count;
                BindSongPicker();
            }
        }

        protected override void OnFretGreen()
        {
            if (!_showingActiveTourView)
            {
                if (_searchInput != null && _searchInput.isFocused) return;
                CommitFocusedCatalogTour();
                return;
            }

            if (_isSongPickerOpen) ConfirmPickerSongSelection();
            else TryStartCurrentGig();
        }

        protected override void OnFretRed()
        {
            if (!_showingActiveTourView)
            {
                if (!string.IsNullOrWhiteSpace(_searchQuery))
                {
                    ClearSearch();
                    return;
                }
                base.OnFretRed();
                return;
            }

            if (_isSongPickerOpen)
            {
                _isSongPickerOpen = false;
                BindActiveRightStage();
                BindFooter();
                return;
            }

            // Backing out from Active Tour Hub NEVER abandons ActiveTourId!
            base.OnFretRed();
        }

        protected override void OnFretYellow()
        {
            if (!_showingActiveTourView)
            {
                if (_searchInput != null && _searchInput.isFocused) return;
                _previewAllGigs = !_previewAllGigs;
                BindCatalogDetailStage(CouchSessionService.GetActiveBand());
                BindFooter();
                return;
            }

            if (_isSongPickerOpen) AutoSubstituteUnresolvedForCurrentGig();
            else OpenSongPickerForBestSlot();
        }

        protected override void OnFretBlue()
        {
            if (!_showingActiveTourView)
            {
                if (_searchInput != null && _searchInput.isFocused) return;
                CycleCatalogCategory(1);
                return;
            }

            if (_isSongPickerOpen)
            {
                OnNavigateHorizontal(1);
            }
            else
            {
                OpenTourGearShop();
            }
        }

        protected override void OnFretOrange()
        {
            if (!_showingActiveTourView)
            {
                FocusSearchInput();
                return;
            }

            if (_isSongPickerOpen)
            {
                OpenTourGearShop();
            }
            else
            {
                ConfirmAbandonActiveTour();
            }
        }

        // =========================================================================
        // EVENT HANDLERS & HELPERS
        // =========================================================================

        private void OnCatalogCategorySelected(string catId)
        {
            if (string.IsNullOrWhiteSpace(catId)) return;
            _activeCatalogCategoryId = catId;
            if (!string.IsNullOrEmpty(_searchQuery))
            {
                _searchQuery = string.Empty;
                _searchInput?.SetTextWithoutNotify(string.Empty);
            }
            _selectedTourId = null;
            _previewAllGigs = false;
            RefreshCatalogView(CouchSessionService.GetActiveBand());
            BindFooter();
        }

        private void CycleCatalogCategory(int delta)
        {
            int idx = Array.FindIndex(CatalogCategories, c => string.Equals(c.Id, _activeCatalogCategoryId, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) idx = 0;
            int next = ((idx + delta) % CatalogCategories.Length + CatalogCategories.Length) % CatalogCategories.Length;
            OnCatalogCategorySelected(CatalogCategories[next].Id);
        }

        private void OnSearchInputChanged(string text)
        {
            _searchQuery = text ?? string.Empty;
            _selectedTourId = null;
            _previewAllGigs = false;
            if (!_showingActiveTourView)
            {
                RefreshCatalogView(CouchSessionService.GetActiveBand());
                BindFooter();
            }
        }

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
            if (!_showingActiveTourView)
            {
                RefreshCatalogView(CouchSessionService.GetActiveBand());
                BindFooter();
            }
        }

        private void OnActiveGigSelectionChanged(int _)
        {
            _selectedGigId = CurrentGig?.Id;
            _isSongPickerOpen = false;
            BindActiveRightStage();
            BindFooter();
        }

        private void ConfirmAbandonActiveTour()
        {
            var band = CouchSessionService.GetActiveBand();
            if (band == null || _activeTour == null) return;
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;

            var btn = PresetSubTab.ShowCompactConfirmation(
                "Abandon Active Tour?",
                $"Drop '{_activeTour.Name}' and return to the Tour Catalog?\nCleared gigs, earned Cash, Fans, and already-owned Gear stay saved.",
                "Menu.Common.Confirm",
                MenuData.Colors.CancelButton,
                () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    if (AccountContainer.AbandonBandActiveTour(band.Id))
                    {
                        ToastManager.ToastInformation($"Left '{_activeTour.Name}'. Choose your next tour in the Tour Catalog!");
                        _activeTour = null;
                        _selectedGigId = null;
                        _isSongPickerOpen = false;
                        RefreshScreen();
                    }
                },
                cancelColor: MenuData.Colors.BrightButton);

            if (btn != null && btn.Text != null)
            {
                btn.Text.text = "Abandon Tour";
            }
        }

        private void EnsureLibraryPoolsFresh()
        {
            int rev = Song.SongContainer.LibraryRevision;
            if (_cachedPoolRevision == rev && _fullPool.Count > 0)
            {
                return;
            }

            _playablePool = TourSessionManager.BuildSongCandidates(out _playableByHash);
            _fullPool = TourSessionManager.BuildFullLibraryCandidates(out _);
            _cachedPoolRevision = rev;
        }

        private CachedGigRoll GetOrCreateRoll(TourGigDefinition gig)
        {
            if (_rollCache.TryGetValue(gig.Id, out var cached)) return cached;

            var slots = TourSessionManager.RollSlotsForGig(gig, out var byHash);
            var created = new CachedGigRoll { Slots = slots, SongsByHash = byHash };
            _rollCache[gig.Id] = created;
            return created;
        }

        private TourGigReadiness EvaluateCachedOrLiveReadiness(TourGigDefinition gig)
        {
            if (_rollCache.TryGetValue(gig.Id, out var cached))
            {
                int total = cached.Slots.Count;
                int playable = cached.Slots.Count(s => s.AssignedSong != null);
                int wrongInst = cached.Slots.Count(s => s.AssignedSong == null && s.InstalledButUnplayableForBand);
                int missing = cached.Slots.Count(s => s.AssignedSong == null && !s.InstalledButUnplayableForBand);
                return new TourGigReadiness
                {
                    TotalSlots = total,
                    RequiredSlots = total,
                    InstalledPlayable = playable,
                    InstalledWrongInstrument = wrongInst,
                    MissingRequired = missing,
                };
            }

            return TourSlotMatcher.EvaluateGigReadiness(gig, _playablePool, _fullPool);
        }

        private void OpenSongPickerForBestSlot()
        {
            var gig = CurrentGig;
            if (gig == null) return;

            var roll = GetOrCreateRoll(gig);
            int target = roll.Slots.FindIndex(s => s.AssignedSong == null);
            if (target < 0) target = roll.Slots.FindIndex(s => s.Rule.Kind == GigSlotKind.PlayerChoice);
            if (target < 0) target = 0;

            OpenSongPickerForSlot(target);
        }

        private void OpenSongPickerForSlot(int slotIndex)
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Following Host's Band Tour — only the Host edits the setlist.");
                return;
            }

            var gig = CurrentGig;
            if (gig == null || gig.Slots.Count == 0) return;

            _pickerSlotIndex = Mathf.Clamp(slotIndex, 0, gig.Slots.Count - 1);
            _isSongPickerOpen = true;
            BindActiveRightStage();
            BindFooter();
        }

        private void ConfirmPickerSongSelection()
        {
            var gig = CurrentGig;
            if (gig == null || _pickerCandidates.Count == 0) return;

            int idx = Mathf.Clamp(_pickerSpine.FocusedIndex, 0, _pickerCandidates.Count - 1);
            var chosen = _pickerCandidates[idx];
            var roll = GetOrCreateRoll(gig);
            if (_pickerSlotIndex < 0 || _pickerSlotIndex >= roll.Slots.Count) return;

            var slot = roll.Slots[_pickerSlotIndex];
            slot.AssignedSong = chosen;
            if (slot.Rule.Kind != GigSlotKind.PlayerChoice)
            {
                slot.IsSubstituted = true;
            }
            slot.IsMissingRequiredSong = false;
            slot.InstalledButUnplayableForBand = false;

            if (_pickerSongsByHash.TryGetValue(chosen.SongHash, out var entry))
            {
                roll.SongsByHash[chosen.SongHash] = entry;
            }
            else if (_playableByHash.TryGetValue(chosen.SongHash, out var fb))
            {
                roll.SongsByHash[chosen.SongHash] = fb;
            }

            ToastManager.ToastSuccess($"Slot {_pickerSlotIndex + 1:00}: {chosen.Name} — {chosen.Artist}");

            int nextUnresolved = roll.Slots.FindIndex(s => s.AssignedSong == null);
            if (nextUnresolved >= 0 && nextUnresolved != _pickerSlotIndex)
            {
                _pickerSlotIndex = nextUnresolved;
                BindSongPicker();
            }
            else
            {
                _isSongPickerOpen = false;
                RefreshScreen();
            }
        }

        private void AutoSubstituteUnresolvedForCurrentGig()
        {
            var gig = CurrentGig;
            if (gig == null) return;

            var roll = GetOrCreateRoll(gig);
            int filled = TourSessionManager.AutoSubstituteUnresolvedSlots(roll.Slots, roll.SongsByHash);
            if (filled > 0)
            {
                ToastManager.ToastSuccess($"Auto-substituted {filled} slot(s) from your non-stock library.");
                _isSongPickerOpen = false;
                RefreshScreen();
            }
            else
            {
                ToastManager.ToastWarning("No playable non-stock substitutes available for current seated instruments.");
            }
        }

        private void AutoSubstituteAndTryStart()
        {
            var gig = CurrentGig;
            if (gig == null) return;

            var roll = GetOrCreateRoll(gig);
            int filled = TourSessionManager.AutoSubstituteUnresolvedSlots(roll.Slots, roll.SongsByHash);
            if (filled > 0)
            {
                RefreshScreen();
                if (roll.Slots.All(s => s.AssignedSong != null))
                {
                    TryStartCurrentGig();
                    return;
                }
            }

            OpenSongPickerForBestSlot();
        }

        private void TryStartCurrentGig()
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Following Host's Band Tour — waiting for Host to launch a gig.");
                return;
            }

            var band = CouchSessionService.GetActiveBand();
            var gig = CurrentGig;
            if (band == null)
            {
                OpenBandSelect();
                return;
            }

            if (gig == null) return;

            if (band.CurrentEra < gig.RequiredEra)
            {
                long reqFans = GetRequiredFansForEra(gig.RequiredEra);
                ToastManager.ToastWarning($"Locked until Era {gig.RequiredEra} ({reqFans:N0} Band Fans — currently {band.TotalFans:N0}).");
                return;
            }

            var payerId = CouchSessionService.GetActiveAccountId();
            var payer = AccountContainer.GetAccount(payerId);
            if (gig.IsWager && gig.WagerBuyIn > 0)
            {
                long wallet = payer?.CurrencyBalance ?? 0L;
                if (wallet < gig.WagerBuyIn)
                {
                    ToastManager.ToastWarning($"Need ${gig.WagerBuyIn:N0} in {payer?.DisplayName ?? "account"}'s wallet for Wager Buy-In (Current: ${wallet:N0}).");
                    return;
                }
            }

            var roll = GetOrCreateRoll(gig);
            var resolvedSongs = new List<SongEntry>();
            int unresolvedCount = 0;
            foreach (var slot in roll.Slots)
            {
                if (slot.AssignedSong != null &&
                    (roll.SongsByHash.TryGetValue(slot.AssignedSong.SongHash, out var entry) ||
                     _playableByHash.TryGetValue(slot.AssignedSong.SongHash, out entry)))
                {
                    resolvedSongs.Add(entry);
                }
                else
                {
                    unresolvedCount++;
                }
            }

            if (unresolvedCount > 0)
            {
                ToastManager.ToastInformation($"{unresolvedCount} slot(s) need a substitute or instrument change.");
                OpenSongPickerForBestSlot();
                return;
            }

            if (resolvedSongs.Count == 0)
            {
                ToastManager.ToastWarning("No playable songs found for your active band.");
                return;
            }

            if (!TourSessionManager.TryLaunchGig(band, gig, resolvedSongs, payerId, out string err))
            {
                ToastManager.ToastWarning(err);
                return;
            }

            if (YARG.Online.OnlineSessionManager.IsHost)
            {
                YARG.Online.OnlineSessionManager.RefreshHostBandSnapshot();
            }
        }

        private void OpenBandSelect()
        {
            MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
        }

        private void OpenTourGearShop()
        {
            if (MenuManager.Instance != null)
            {
                if (TourSessionManager.HasPendingForgePrompt)
                {
                    GearShopMenu.RequestOpenAiForge(fromActiveTour: true);
                }
                else
                {
                    GearShopMenu.RequestOpenFromActiveTour();
                }
                MenuManager.Instance.PushMenu(MenuManager.Menu.GearShop);
                return;
            }

            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            var acc = CouchSessionService.GetActiveAccount();
            if (acc != null)
            {
                TourDialogs.ShowGearShopDialog(acc, categoryFilter: null, onChanged: MarkDirty, returnToTour: true);
            }
        }

        private static void MountBrandMark(RectTransform parent, float size)
        {
            var markSprite = FretShiftBranding.GetMarkSprite();
            if (markSprite == null) return;
            var go = MaterialLayout.CreateChild(parent, "FretShiftMark");
            MaterialLayout.SetLayout(go, width: size, height: size, flexW: 0f, flexH: 0f);
            var img = go.gameObject.AddComponent<Image>();
            img.sprite = markSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static string BuildCompactSlotPreview(TourGigDefinition gig, string dot)
        {
            var names = new List<string>(3);
            foreach (var s in gig.Slots.Take(3))
            {
                if (!string.IsNullOrWhiteSpace(s.RequiredTitle))
                {
                    names.Add(s.RequiredTitle!);
                }
                else if (s.PreferredGenres != null && s.PreferredGenres.Count > 0)
                {
                    names.Add($"{s.PreferredGenres[0]} Pick");
                }
                else
                {
                    names.Add(s.Label);
                }
            }
            return string.Join($" {dot} ", names);
        }

        private static string CombineTourTags(TourDefinition? tour)
        {
            if (tour == null) return string.Empty;
            if (tour.Tags == null || tour.Tags.Count == 0) return tour.UnlockShopTag ?? string.Empty;
            return string.IsNullOrWhiteSpace(tour.UnlockShopTag)
                ? string.Join(",", tour.Tags)
                : $"{tour.UnlockShopTag},{string.Join(",", tour.Tags)}";
        }

        private static HashSet<string> BuildCompletedTourTags(HashSet<string> completedTourIds)
        {
            var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var cid in completedTourIds)
            {
                var t = TourSessionManager.TourCatalog.GetTour(cid);
                if (t != null)
                {
                    if (!string.IsNullOrWhiteSpace(t.UnlockShopTag)) tags.Add(t.UnlockShopTag!.Trim());
                    foreach (var tag in t.Tags)
                    {
                        if (!string.IsNullOrWhiteSpace(tag)) tags.Add(tag.Trim());
                    }
                }
                else if (cid.StartsWith("artist_", StringComparison.OrdinalIgnoreCase))
                {
                    tags.Add("artist_cover");
                }
                else if (cid.StartsWith("genre_", StringComparison.OrdinalIgnoreCase))
                {
                    tags.Add("genre_master");
                }
            }
            return tags;
        }

        private static string FormatCategoryLabel(TourCategory cat) => cat switch
        {
            TourCategory.Featured => "Featured",
            TourCategory.GameAndDlc => "Game & DLC",
            TourCategory.Genre => "Genre Circuit",
            TourCategory.Decade => "Decades",
            TourCategory.Artist => "Artist / Cover Band",
            TourCategory.RealGuitar => "Real Guitar Spotlight",
            TourCategory.Wager => "Promoter Wager",
            _ => "Tour",
        };

        private static long GetRequiredFansForEra(int era) => era switch
        {
            <= 1 => 0L,
            2 => 500L,
            3 => 2500L,
            _ => 10000L,
        };
    }
}
