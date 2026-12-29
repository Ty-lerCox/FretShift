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
using YARG.Song;
using YARG.UI.Material10Ft;

namespace YARG.Tour.UI
{
    /// <summary>
    /// FretShift AAA UI v3 Unified Band Tour Experience implementing BOTH Stitch-committed M3 Expressive screens:
    /// - <c>V3-03C · Band Tour Catalog &amp; Search Browser</c> (when Band has no committed active tour):
    ///   Editorial venue photography, M3 Connected Button Group category tabs, instant search across 2,000+ curated
    ///   &amp; dynamic library tours, Warm Alabaster (#F6F3EC) 10-foot inverted focus rows, clear Curated vs. Auto pill,
    ///   1280x720 editorial venue card banner, 3-column reward chips, Tour-Exclusive Shop Unlocks, and Commit CTA.
    /// - <c>V3-03D · Active Tour Commitment Hub</c> (when Band has a committed <c>Band.ActiveTourId</c>):
    ///   Segmented commitment progress bar, numbered/checkmark/lock gig progression rail, SDF-rounded album art
    ///   setlist song cards + inline song swapper, direct Tour Gear Shop pill, and Take the Stage Studio Gold CTA.
    /// </summary>
    public sealed class TourHubMenu : MaterialScreenBase
    {
        private sealed class CachedGigRoll
        {
            public List<RolledGigSlot> Slots = new();
            public Dictionary<string, SongEntry> SongsByHash = new(StringComparer.OrdinalIgnoreCase);
        }

        private const int MAX_SPINE_TOURS = 28;

        private static readonly (string Id, string Label, TourCategory? Category, bool IsWager)[] CatalogCategories =
        {
            ("featured", "Featured", null, false),
            ("artist", "Artist / Cover", TourCategory.Artist, false),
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
        private readonly Dictionary<string, TourGigReadiness> _readinessCache = new(StringComparer.OrdinalIgnoreCase);
        private TourDefinition? _fastCommittedTour;
        private string? _fastCommittedTourId;
        private readonly List<TourDefinition> _visibleCatalogTours = new();
        private readonly List<TourGigDefinition> _visibleActiveGigs = new();
        private List<TourSongCandidate> _playablePool = new();
        private List<TourSongCandidate> _fullPool = new();
        private Dictionary<string, SongEntry> _playableByHash = new(StringComparer.OrdinalIgnoreCase);
        private List<TourSongCandidate> _pickerCandidates = new();
        private Dictionary<string, SongEntry> _pickerSongsByHash = new(StringComparer.OrdinalIgnoreCase);
        private int _cachedPoolRevision = -1;

        private MaterialScreenShell _shell = null!;

        // =========================================================================
        // V3-03C · TOUR CATALOG & SEARCH BROWSER
        // =========================================================================
        private RectTransform _catalogTopBar = null!;
        private TextMeshProUGUI _catalogBandPillTxt = null!;
        private TextMeshProUGUI _catalogFansStatTxt = null!;
        private TextMeshProUGUI _catalogCashStatTxt = null!;
        private TMP_InputField _searchInput = null!;
        private RectTransform _searchClearBtn = null!;
        private SdfRoundedImage _searchPillBg = null!;
        private TextMeshProUGUI _searchCountTxt = null!;

        private RectTransform _catalogSubBar = null!;
        private PivotPillRail _catalogCategoryRail = null!;

        private RectTransform _catalogBodyRoot = null!;
        private StrumSpineList _catalogSpine = null!;

        // V3-03C Right Editorial Detail Card (660px)
        private SdfRoundedRawImage _catVenueBannerArt = null!;
        private BadgePill _catOriginPill = null!;
        private TextMeshProUGUI _catDetailKicker = null!;
        private TextMeshProUGUI _catDetailTitle = null!;
        private RectTransform _catPreviewListHost = null!;
        private TextMeshProUGUI _catRewardCashVal = null!;
        private TextMeshProUGUI _catRewardFansVal = null!;
        private TextMeshProUGUI _catRewardUnlocksVal = null!;
        private TextMeshProUGUI _catUnlocksSummaryTxt = null!;
        private FretActionButton _catCommitBtn = null!;

        // =========================================================================
        // V3-03D · ACTIVE TOUR COMMITMENT HUB
        // =========================================================================
        private RectTransform _activeTopBar = null!;
        private TextMeshProUGUI _activeKickerTxt = null!;
        private TextMeshProUGUI _activeTitleTxt = null!;
        private TextMeshProUGUI _activeProgressPillTxt = null!;
        private TextMeshProUGUI _activeWalletStatTxt = null!;
        private TextMeshProUGUI _activeShopCountTxt = null!;

        private RectTransform _activeSubBar = null!;
        private RectTransform _activeProgressSegmentsHost = null!;
        private readonly List<SdfRoundedImage> _progressSegmentPool = new();

        private RectTransform _activeBodyRoot = null!;
        private StrumSpineList _gigSpine = null!;

        // V3-03D Right Stage: Gig Detail View
        private RectTransform _gigDetailHost = null!;
        private SdfRoundedRawImage _activeVenueBannerArt = null!;
        private TextMeshProUGUI _detailKicker = null!;
        private TextMeshProUGUI _detailTitle = null!;
        private BadgePill _detailCuratedPill = null!;
        private TextMeshProUGUI _detailVenueDesc = null!;
        private ExceptionSetlistView _setlistView = null!;
        private TextMeshProUGUI _rwCashVal = null!;
        private TextMeshProUGUI _rwFansVal = null!;
        private TextMeshProUGUI _rwTargetVal = null!;
        private FretActionButton _swapBtn = null!;
        private FretActionButton _startBtn = null!;

        // V3-03D Right Stage: Inline Song Swapper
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

        protected override bool UseV3Native1080pCanvas => true;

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
                    BandName = $"{snap.BandName} (Host Band)",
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
                TopBarHeight = 96f,
                SubBarHeight = 56f,
                ShowSubBar = true,
                FooterHeight = 56f,
                HorizontalPadding = 68f,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.04f,
                BackdropTexture = V3AssetCache.GetTourArenaBackdrop(),
                BackdropAlpha = 0.56f,
                BackdropBottomNormalized = 0.36f,
                ShowBottomFadeScrim = true,
                TransparentFooter = true,
            });
            _shell.Mount(host);

            BuildCatalogBrowserView();
            BuildActiveTourHubView();
        }

        // =========================================================================
        // BUILD V3-03C · TOUR CATALOG & SEARCH BROWSER
        // =========================================================================

        private void BuildCatalogBrowserView()
        {
            // 1. Top Bar
            _catalogTopBar = MaterialLayout.CreateChild(_shell.TopBarSlot, "CatalogTopBar_03C");
            MaterialLayout.SetLayout(_catalogTopBar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_catalogTopBar, spacing: 16f, padding: new RectOffset(68, 68, 16, 0), align: TextAnchor.MiddleLeft);

            var backBtn = MaterialLayout.CreateSdfPill(_catalogTopBar, "BackBtn", MaterialTokens.GlassChip, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(backBtn, width: 48f, height: 48f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(backBtn, align: TextAnchor.MiddleCenter);
            if (MaterialLayout.CreateIcon(backBtn, "arrow_back", 22f, MaterialTokens.OnSurface) == null)
            {
                var arr = MaterialLayout.CreateDisplayText(backBtn, MaterialTokens.ArrowLeft(), 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(arr, width: 24f, height: 24f);
            }
            MaterialLayout.MakeInteractive(backBtn, () => base.OnFretRed());

            var bandPill = MaterialLayout.CreateSdfPill(_catalogTopBar, "BandPill", MaterialTokens.GlassChip, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(bandPill, height: 48f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(bandPill, spacing: 10f, padding: new RectOffset(20, 22, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(bandPill, "stadium", 20f, MaterialTokens.Primary);
            _catalogBandPillTxt = MaterialLayout.CreateText(bandPill, "Band Tour", 16f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_catalogBandPillTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(bandPill, OpenBandSelect);

            MaterialLayout.CreateSpacer(_catalogTopBar, flexW: true);

            // Instant Search Stadium Pill (460px)
            _searchPillBg = MaterialLayout.CreateSdfPill(_catalogTopBar, "TourSearchPill", MaterialTokens.GlassChip, raycastTarget: true);
            var searchRt = _searchPillBg.rectTransform;
            MaterialLayout.SetLayout(searchRt, width: 460f, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(searchRt, spacing: 10f, padding: new RectOffset(18, 16, 0, 0), align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(searchRt, "search", 20f, MaterialTokens.OnSurfaceVariant);

            var inputArea = MaterialLayout.CreateChild(searchRt, "SearchInputArea");
            MaterialLayout.SetLayout(inputArea, width: 0f, height: 32f, flexW: 1f, flexH: 0f, minW: 0f);
            var textArea = MaterialLayout.CreateChild(inputArea, "TextArea");
            MaterialLayout.Stretch(textArea);
            textArea.gameObject.AddComponent<RectMask2D>();

            var placeholder = MaterialLayout.CreateText(textArea, "Search 2,000+ Artist, Genre & Game Tours...", 15f, MaterialTokens.OnSurfaceMuted, FontWeight.Regular, allowOverflow: false);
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

            _searchCountTxt = MaterialLayout.CreateText(searchRt, "0 Tours", 13.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_searchCountTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(searchRt, FocusSearchInput);

            // Band Stats Capsules (Fans + Cash)
            var fansPill = MaterialLayout.CreateSdfPill(_catalogTopBar, "FansStatPill", MaterialTokens.GlassChip).rectTransform;
            MaterialLayout.SetLayout(fansPill, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(fansPill, spacing: 8f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(fansPill, "groups", 19f, MaterialTokens.Primary);
            _catalogFansStatTxt = MaterialLayout.CreateText(fansPill, "0 Fans", 15f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_catalogFansStatTxt, height: 22f);

            var cashPill = MaterialLayout.CreateSdfPill(_catalogTopBar, "CashStatPill", MaterialTokens.GlassChip).rectTransform;
            MaterialLayout.SetLayout(cashPill, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(cashPill, spacing: 8f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(cashPill, "payments", 19f, MaterialTokens.Primary);
            _catalogCashStatTxt = MaterialLayout.CreateText(cashPill, "$0", 15f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_catalogCashStatTxt, height: 22f);

            // 2. Sub Bar: M3 Connected Button Group Category Tabs
            _catalogSubBar = MaterialLayout.CreateChild(_shell.SubBarSlot, "CatalogSubBar_03C");
            MaterialLayout.SetLayout(_catalogSubBar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_catalogSubBar, spacing: 0f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
            _catalogCategoryRail = new PivotPillRail(padX: 68, pillHeight: 44f);
            _catalogCategoryRail.Mount(_catalogSubBar);
            _catalogCategoryRail.TabSelected += OnCatalogCategorySelected;

            // 3. Body Split (Left Tour Rail | 680px Right Editorial Tour Card)
            _catalogBodyRoot = MaterialLayout.CreateChild(_shell.BodySlot, "CatalogBody_03C");
            MaterialLayout.SetLayout(_catalogBodyRoot, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(
                _catalogBodyRoot,
                spacing: 34f,
                padding: new RectOffset(68, 68, 12, 16),
                align: TextAnchor.UpperLeft,
                expandWidth: false,
                expandHeight: true);

            var leftCol = MaterialLayout.CreateChild(_catalogBodyRoot, "CatalogSpineCol");
            MaterialLayout.SetLayout(leftCol, flexW: 1f, flexH: 1f, minW: 520f, minH: 0f);
            MaterialLayout.AddVLayout(leftCol, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            _catalogSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 86f,
                FocusedRowHeight = 94f,
                Spacing = 11f,
                TitleFontSize = 23f,
                FocusedTitleFontSize = 26f,
                SubtitleFontSize = 14.5f,
                RowRadius = 26,
                FocusedRowRadius = 30,
                RowPadX = 24,
                UnfocusedAlpha = 0.94f,
                UppercaseTitle = false,
            });
            _catalogSpine.Mount(leftCol);
            _catalogSpine.Prewarm(MAX_SPINE_TOURS);
            _catalogSpine.SelectionChanged += _ =>
            {
                _selectedTourId = FocusedCatalogTour?.Id;
                _previewAllGigs = false;
                BindCatalogDetailStage(CouchSessionService.GetActiveBand());
                BindFooter();
            };
            _catalogSpine.ItemConfirmed += _ => CommitFocusedCatalogTour();

            var detailCard = new StageSurfaceCard(
                fillColor: MaterialTokens.SurfaceContainerLow,
                radius: 34,
                padding: new RectOffset(30, 30, 26, 26),
                spacing: 16f,
                shadowAlpha: 0.46f);
            detailCard.Mount(_catalogBodyRoot);
            MaterialLayout.SetLayout(detailCard.Root, width: 680f, flexW: 0f, flexH: 1f, minH: 0f);

            MountCatalogDetailStage(detailCard.Root);
        }

        private void MountCatalogDetailStage(RectTransform stage)
        {
            // 1. Editorial 1280x720 Venue Card Banner (156px tall, SDF-rounded 22px)
            var bannerWrap = MaterialLayout.CreateChild(stage, "VenueBannerWrap");
            MaterialLayout.SetLayout(bannerWrap, height: 154f, flexW: 1f, flexH: 0f);

            _catVenueBannerArt = MaterialLayout.CreateSdfArt(
                bannerWrap,
                "VenueBannerArt",
                radius: 22f,
                texture: V3AssetCache.GetVenueCardTexture(2),
                shadowSoftness: 18f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.38f);
            MaterialLayout.Stretch(_catVenueBannerArt.rectTransform);

            var bannerScrim = MaterialLayout.CreateSdfSurface(
                bannerWrap,
                "VenueBannerScrim",
                MaterialTokens.WithAlpha(MaterialTokens.Surface, 0.20f),
                radius: 22f,
                gradientEndColor: MaterialTokens.WithAlpha(MaterialTokens.Surface, 0.88f)).rectTransform;
            MaterialLayout.Stretch(bannerScrim);
            MaterialLayout.AddVLayout(bannerScrim, spacing: 4f, padding: new RectOffset(22, 22, 16, 16), align: TextAnchor.LowerLeft, expandWidth: true, expandHeight: false);

            var topPillRow = MaterialLayout.CreateChild(bannerScrim, "TopPillRow");
            MaterialLayout.SetLayout(topPillRow, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topPillRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            _catDetailKicker = MaterialLayout.CreateText(topPillRow, "CLASSIC TOUR", 13f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true);
            _catDetailKicker.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_catDetailKicker, height: 18f, flexW: 1f, flexH: 0f);

            _catOriginPill = new BadgePill(fontSize: 13f, padX: 14, padY: 5, radius: MaterialTokens.RadiusFullPill);
            _catOriginPill.Mount(topPillRow);

            MaterialLayout.CreateSpacer(bannerScrim, flexH: true);

            _catDetailTitle = MaterialLayout.CreateDisplayText(bannerScrim, string.Empty, 34f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_catDetailTitle, height: MaterialLayout.SafeLineHeight(34f), flexW: 1f, flexH: 0f);

            // 2. Gig Stops Preview List
            var stopsLbl = MaterialLayout.CreateText(stage, "Escalating Gig Stops", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
            MaterialLayout.SetLayout(stopsLbl, height: 20f, flexW: 1f, flexH: 0f);

            _catPreviewListHost = MaterialLayout.CreateChild(stage, "GigPreviewList");
            MaterialLayout.SetLayout(_catPreviewListHost, flexW: 1f, flexH: 1f, minH: 120f);
            MaterialLayout.AddVLayout(_catPreviewListHost, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 3. 3-Column Reward Row (Total Payout | New Fans | Shop Unlocks / FT)
            var rewardRow = MaterialLayout.CreateChild(stage, "RewardChipsRow");
            MaterialLayout.SetLayout(rewardRow, height: 78f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(rewardRow, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            MountRewardChip(rewardRow, "Total Payout", MaterialTokens.Primary, out _catRewardCashVal);
            MountRewardChip(rewardRow, "Crowd Growth", MaterialTokens.OnSurface, out _catRewardFansVal);
            MountRewardChip(rewardRow, "Exclusives", MaterialTokens.StageSage, out _catRewardUnlocksVal);

            // 4. Unlocks Note + Commit CTA
            _catUnlocksSummaryTxt = MaterialLayout.CreateText(stage, string.Empty, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(_catUnlocksSummaryTxt, flexW: 1f, flexH: 0f, minH: 20f);

            _catCommitBtn = new FretActionButton(height: 60f, fontSize: 22f, padX: 28, expandWidth: true);
            _catCommitBtn.Mount(stage);
        }

        private static void MountRewardChip(RectTransform parent, string label, Color valueColor, out TextMeshProUGUI valTxt)
        {
            var chip = MaterialLayout.CreateSdfSurface(parent, $"Reward_{label}", MaterialTokens.SurfaceContainer, radius: 20f).rectTransform;
            MaterialLayout.SetLayout(chip, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(chip, spacing: 4f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var lbl = MaterialLayout.CreateText(chip, label, 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(lbl, height: 18f, flexW: 1f, flexH: 0f);

            valTxt = MaterialLayout.CreateDisplayText(chip, "-", 22f, valueColor, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(valTxt, height: 28f, flexW: 1f, flexH: 0f);
        }

        // =========================================================================
        // BUILD V3-03D · ACTIVE TOUR COMMITMENT HUB
        // =========================================================================

        private void BuildActiveTourHubView()
        {
            // 1. Top Bar
            _activeTopBar = MaterialLayout.CreateChild(_shell.TopBarSlot, "ActiveTopBar_03D");
            MaterialLayout.SetLayout(_activeTopBar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_activeTopBar, spacing: 18f, padding: new RectOffset(68, 68, 16, 0), align: TextAnchor.MiddleLeft);

            var backBtn = MaterialLayout.CreateSdfPill(_activeTopBar, "BackBtn", MaterialTokens.GlassChip, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(backBtn, width: 48f, height: 48f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(backBtn, align: TextAnchor.MiddleCenter);
            if (MaterialLayout.CreateIcon(backBtn, "arrow_back", 22f, MaterialTokens.OnSurface) == null)
            {
                var arr = MaterialLayout.CreateDisplayText(backBtn, MaterialTokens.ArrowLeft(), 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(arr, width: 24f, height: 24f);
            }
            MaterialLayout.MakeInteractive(backBtn, () => base.OnFretRed());

            var titleCol = MaterialLayout.CreateChild(_activeTopBar, "ActiveTitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            _activeKickerTxt = MaterialLayout.CreateText(titleCol, "ACTIVE TOUR", 13f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _activeKickerTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_activeKickerTxt, height: 18f, flexW: 0f, flexH: 0f);

            _activeTitleTxt = MaterialLayout.CreateDisplayText(titleCol, "Active Tour", 34f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_activeTitleTxt, height: 38f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(_activeTopBar, flexW: true);

            var progPill = MaterialLayout.CreateSdfPill(_activeTopBar, "ActiveProgressPill", MaterialTokens.GlassChip).rectTransform;
            MaterialLayout.SetLayout(progPill, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(progPill, spacing: 8f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(progPill, "star", 18f, MaterialTokens.Primary);
            _activeProgressPillTxt = MaterialLayout.CreateText(progPill, "0 / 0 Cleared", 15f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_activeProgressPillTxt, height: 22f);

            var walletPill = MaterialLayout.CreateSdfPill(_activeTopBar, "ActiveWalletPill", MaterialTokens.GlassChip).rectTransform;
            MaterialLayout.SetLayout(walletPill, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(walletPill, spacing: 8f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(walletPill, "payments", 18f, MaterialTokens.Primary);
            _activeWalletStatTxt = MaterialLayout.CreateText(walletPill, "$0", 15f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_activeWalletStatTxt, height: 22f);

            // Direct Tour Gear Shop Pill Button
            var shopBtn = MaterialLayout.CreateSdfPill(
                _activeTopBar,
                "ActiveTourShopBtn",
                MaterialTokens.PrimaryContainer,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1.5f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(shopBtn, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(shopBtn, spacing: 10f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(shopBtn, "storefront", 19f, MaterialTokens.Primary);
            _activeShopCountTxt = MaterialLayout.CreateText(shopBtn, "Tour Gear Shop", 15f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_activeShopCountTxt, height: 22f);
            MaterialLayout.MakeInteractive(shopBtn, OpenTourGearShop);

            // 2. Sub Bar: Segmented Commitment Progress Rail
            _activeSubBar = MaterialLayout.CreateChild(_shell.SubBarSlot, "ActiveSubBar_03D");
            MaterialLayout.SetLayout(_activeSubBar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(_activeSubBar, spacing: 14f, padding: new RectOffset(68, 68, 0, 0), align: TextAnchor.MiddleLeft);

            var acLbl = MaterialLayout.CreateText(_activeSubBar, "Tour Progress", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(acLbl, height: 20f, flexW: 0f, flexH: 0f);

            _activeProgressSegmentsHost = MaterialLayout.CreateChild(_activeSubBar, "CommitmentSegments");
            MaterialLayout.SetLayout(_activeProgressSegmentsHost, width: 540f, height: 10f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_activeProgressSegmentsHost, spacing: 6f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            for (int i = 0; i < 12; i++)
            {
                var seg = MaterialLayout.CreateSdfPill(_activeProgressSegmentsHost, $"Seg_{i}", MaterialTokens.SurfaceContainerHighest);
                MaterialLayout.SetLayout(seg, width: 32f, height: 10f, flexW: 1f, flexH: 0f);
                seg.gameObject.SetActive(false);
                _progressSegmentPool.Add(seg);
            }

            MaterialLayout.CreateSpacer(_activeSubBar, flexW: true);

            var safeCue = MaterialLayout.CreateText(_activeSubBar, "Backing out to Main Menu keeps your tour active", 14f, MaterialTokens.StageSage, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(safeCue, height: 20f, flexW: 0f, flexH: 0f);

            // 3. Body Split (Left Progressive Gig Rail | 680px Right Gig Detail & Inline Song Swapper)
            _activeBodyRoot = MaterialLayout.CreateChild(_shell.BodySlot, "ActiveBody_03D");
            MaterialLayout.SetLayout(_activeBodyRoot, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(
                _activeBodyRoot,
                spacing: 34f,
                padding: new RectOffset(68, 68, 12, 16),
                align: TextAnchor.UpperLeft,
                expandWidth: false,
                expandHeight: true);

            var leftCol = MaterialLayout.CreateChild(_activeBodyRoot, "ActiveGigSpineCol");
            MaterialLayout.SetLayout(leftCol, flexW: 1f, flexH: 1f, minW: 520f, minH: 0f);
            MaterialLayout.AddVLayout(leftCol, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            _gigSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 88f,
                FocusedRowHeight = 96f,
                Spacing = 11f,
                TitleFontSize = 23f,
                FocusedTitleFontSize = 26f,
                SubtitleFontSize = 14.5f,
                RowRadius = 26,
                FocusedRowRadius = 30,
                RowPadX = 24,
                UnfocusedAlpha = 0.94f,
                UppercaseTitle = false,
            });
            _gigSpine.Mount(leftCol);
            _gigSpine.Prewarm(10);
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

            var activeStageCard = new StageSurfaceCard(
                fillColor: MaterialTokens.SurfaceContainerLow,
                radius: 34,
                padding: new RectOffset(30, 30, 26, 26),
                spacing: 16f,
                shadowAlpha: 0.46f);
            activeStageCard.Mount(_activeBodyRoot);
            MaterialLayout.SetLayout(activeStageCard.Root, width: 680f, flexW: 0f, flexH: 1f, minH: 0f);

            MountGigDetailStage(activeStageCard.Root);
            MountInlineSongPicker(activeStageCard.Root);
        }

        private void MountGigDetailStage(RectTransform stageRoot)
        {
            _gigDetailHost = MaterialLayout.CreateChild(stageRoot, "GigDetailHost");
            MaterialLayout.SetLayout(_gigDetailHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_gigDetailHost, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Editorial Venue Banner (134px)
            var bannerWrap = MaterialLayout.CreateChild(_gigDetailHost, "ActiveVenueBanner");
            MaterialLayout.SetLayout(bannerWrap, height: 134f, flexW: 1f, flexH: 0f);

            _activeVenueBannerArt = MaterialLayout.CreateSdfArt(
                bannerWrap,
                "ActiveVenueArt",
                radius: 22f,
                texture: V3AssetCache.GetVenueCardTexture(2),
                shadowSoftness: 16f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.36f);
            MaterialLayout.Stretch(_activeVenueBannerArt.rectTransform);

            var scrim = MaterialLayout.CreateSdfSurface(
                bannerWrap,
                "ActiveVenueScrim",
                MaterialTokens.WithAlpha(MaterialTokens.Surface, 0.22f),
                radius: 22f,
                gradientEndColor: MaterialTokens.WithAlpha(MaterialTokens.Surface, 0.90f)).rectTransform;
            MaterialLayout.Stretch(scrim);
            MaterialLayout.AddVLayout(scrim, spacing: 4f, padding: new RectOffset(22, 22, 14, 14), align: TextAnchor.LowerLeft, expandWidth: true, expandHeight: false);

            var headTop = MaterialLayout.CreateChild(scrim, "HeadTop");
            MaterialLayout.SetLayout(headTop, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headTop, spacing: 10f, align: TextAnchor.MiddleLeft);

            _detailKicker = MaterialLayout.CreateText(headTop, string.Empty, 13f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true);
            _detailKicker.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_detailKicker, height: 18f, flexW: 1f, flexH: 0f);

            _detailCuratedPill = new BadgePill(13f, 14, 5, MaterialTokens.RadiusFullPill);
            _detailCuratedPill.Mount(headTop);

            MaterialLayout.CreateSpacer(scrim, flexH: true);

            _detailTitle = MaterialLayout.CreateDisplayText(scrim, string.Empty, 32f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_detailTitle, height: MaterialLayout.SafeLineHeight(32f), flexW: 1f, flexH: 0f);

            _detailVenueDesc = MaterialLayout.CreateText(_gigDetailHost, string.Empty, 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_detailVenueDesc, height: 22f, flexW: 1f, flexH: 0f);

            // Setlist Song Cards (with 52x52 SDF-rounded album art thumbnails!)
            _setlistView = new ExceptionSetlistView();
            _setlistView.Mount(_gigDetailHost);
            _setlistView.SlotClicked += OpenSongPickerForSlot;

            MaterialLayout.CreateSpacer(_gigDetailHost, flexH: true);

            // 3-Column Reward Row (Base Payout | New Fans | Star Target)
            var rwRow = MaterialLayout.CreateChild(_gigDetailHost, "GigRewardRow");
            MaterialLayout.SetLayout(rwRow, height: 76f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(rwRow, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            MountRewardChip(rwRow, "Base Payout", MaterialTokens.Primary, out _rwCashVal);
            MountRewardChip(rwRow, "New Fans", MaterialTokens.OnSurface, out _rwFansVal);
            MountRewardChip(rwRow, "Star Target", MaterialTokens.OnSurface, out _rwTargetVal);

            // Clean 2-Button CTA Row (Take the Stage Gold Pill + Swap Songs Tonal Pill)
            var actionRow = MaterialLayout.CreateChild(_gigDetailHost, "ActionRow");
            MaterialLayout.SetLayout(actionRow, height: 60f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(actionRow, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _startBtn = new FretActionButton(height: 60f, fontSize: 22f, padX: 28, expandWidth: true);
            _startBtn.Mount(actionRow);

            _swapBtn = new FretActionButton(height: 60f, fontSize: 17f, padX: 24, expandWidth: false);
            _swapBtn.Mount(actionRow);
        }

        private void MountInlineSongPicker(RectTransform stageRoot)
        {
            _pickerHost = MaterialLayout.CreateChild(stageRoot, "InlineSongPickerHost");
            MaterialLayout.SetLayout(_pickerHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_pickerHost, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _pickerHost.gameObject.SetActive(false);

            var top = MaterialLayout.CreateChild(_pickerHost, "PickerTop");
            MaterialLayout.SetLayout(top, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 12f, align: TextAnchor.MiddleLeft);

            _pickerTitle = MaterialLayout.CreateDisplayText(top, "Swap Setlist Song", 28f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_pickerTitle, height: MaterialLayout.SafeLineHeight(28f), flexW: 1f, flexH: 0f);

            var backBtn = new FretActionButton(height: 42f, fontSize: 15f, padX: 18);
            backBtn.Mount(top);
            backBtn.Bind(new FretActionButtonProps("Back to Gig", FretButtonVariant.SecondaryTonal, null, () =>
            {
                _isSongPickerOpen = false;
                BindActiveRightStage();
                BindFooter();
            }));

            var slotRailWrap = MaterialLayout.CreateChild(_pickerHost, "SlotRailWrap");
            MaterialLayout.SetLayout(slotRailWrap, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(slotRailWrap, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
            _pickerSlotRail = new PivotPillRail(padX: 0, pillHeight: 38f);
            _pickerSlotRail.Mount(slotRailWrap);
            _pickerSlotRail.TabSelected += id =>
            {
                if (int.TryParse(id, out int slotIdx))
                {
                    _pickerSlotIndex = slotIdx;
                    BindSongPicker();
                }
            };

            _pickerMetaTxt = MaterialLayout.CreateText(_pickerHost, string.Empty, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_pickerMetaTxt, height: 20f, flexW: 1f, flexH: 0f);

            _pickerSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 72f,
                FocusedRowHeight = 78f,
                Spacing = 9f,
                TitleFontSize = 20f,
                FocusedTitleFontSize = 22f,
                SubtitleFontSize = 13.5f,
                RowRadius = 22,
                FocusedRowRadius = 26,
                RowPadX = 20,
                UnfocusedAlpha = 0.92f,
                UppercaseTitle = false,
            });
            _pickerSpine.Mount(_pickerHost);
            _pickerSpine.ItemConfirmed += _ => ConfirmPickerSongSelection();

            var pickerActions = MaterialLayout.CreateChild(_pickerHost, "PickerActions");
            MaterialLayout.SetLayout(pickerActions, height: 56f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(pickerActions, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _pickerAutoSubBtn = new FretActionButton(height: 56f, fontSize: 17f, padX: 22);
            _pickerAutoSubBtn.Mount(pickerActions);

            _pickerAssignBtn = new FretActionButton(height: 56f, fontSize: 20f, padX: 26, expandWidth: true);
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
                _fastCommittedTour = null;
                _fastCommittedTourId = null;
                return null;
            }

            if (_fastCommittedTour != null && string.Equals(_fastCommittedTourId, band.ActiveTourId, StringComparison.OrdinalIgnoreCase))
            {
                return _fastCommittedTour;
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
        // BIND V3-03C · TOUR CATALOG & SEARCH BROWSER
        // =========================================================================

        private void RefreshCatalogView(BandRecord? band)
        {
            if (band == null) return;
            string dot = MaterialTokens.MidDot();
            var index = TourSessionManager.GetOrRebuildTourIndex();
            var completedTourIds = AccountContainer.GetBandCompletedTourIds(band.Id);
            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            var account = CouchSessionService.GetActiveAccount();

            _catalogBandPillTxt.text = $"{band.BandName} <color=#B8B2A8>{dot} Era {era.EraNumber} {era.TransportName}</color>";
            _catalogFansStatTxt.text = $"{band.TotalFans:N0} Fans";
            _catalogCashStatTxt.text = $"${account?.CurrencyBalance ?? 0L:N0}";

            bool hasSearch = !string.IsNullOrWhiteSpace(_searchQuery);
            _searchClearBtn.gameObject.SetActive(hasSearch);
            _searchPillBg.SetBorder((hasSearch || (_searchInput != null && _searchInput.isFocused)) ? 1.5f : 0f, MaterialTokens.PrimarySubtleRing);

            var pills = new List<PivotPillItem>(CatalogCategories.Length);
            foreach (var c in CatalogCategories)
            {
                Color? dotCol = c.IsWager ? MaterialTokens.ErrorWarmCrimson : null;
                pills.Add(new PivotPillItem(c.Id, c.Label, null, dotCol));
            }
            _catalogCategoryRail.Bind(new PivotPillRailProps
            {
                Items = pills,
                ActiveId = hasSearch ? string.Empty : _activeCatalogCategoryId,
                ShowBlueFretIndicator = true,
                InvertedActiveFill = true,
                RightHintText = $"{_fullPool.Count:N0} Library Songs Ready",
            });

            _visibleCatalogTours.Clear();
            if (hasSearch)
            {
                _visibleCatalogTours.AddRange(index.Search(_searchQuery, categoryFilter: null, maxResults: MAX_SPINE_TOURS));
                _searchCountTxt.text = $"{_visibleCatalogTours.Count} Matches";
            }
            else
            {
                var catSpec = CatalogCategories.FirstOrDefault(c =>
                    string.Equals(c.Id, _activeCatalogCategoryId, StringComparison.OrdinalIgnoreCase));
                if (catSpec.Id == "featured" || string.IsNullOrEmpty(catSpec.Id))
                {
                    var featured = index.Search(null, TourCategory.Featured, maxResults: 12);
                    var realGuitar = index.Search(null, TourCategory.RealGuitar, maxResults: 4);
                    var topGenres = index.Search(null, TourCategory.Genre, maxResults: 4);
                    var topDecades = index.Search(null, TourCategory.Decade, maxResults: 4);
                    var topArtists = index.Search(null, TourCategory.Artist, maxResults: 4);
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

                _searchCountTxt.text = $"{index.TotalTourCount:N0} Tours";
            }

            var rows = new List<SpineRowProps>(_visibleCatalogTours.Count);
            for (int i = 0; i < _visibleCatalogTours.Count; i++)
            {
                var tour = _visibleCatalogTours[i];
                bool cleared = completedTourIds.Contains(tour.Id);
                string catLabel = FormatCategoryLabel(tour.Category);
                string originTag = tour.IsDynamic ? "Auto" : "Curated";

                rows.Add(new SpineRowProps
                {
                    Id = tour.Id,
                    EmblemText = cleared ? MaterialTokens.CheckGlyph() : $"{i + 1}",
                    EmblemBg = cleared ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh,
                    EmblemTextColor = cleared ? MaterialTokens.StageSage : MaterialTokens.OnSurface,
                    Title = tour.Name,
                    Subtitle = $"{catLabel} {dot} {tour.GigCount}-Gig Run",
                    MiddlePillText = originTag,
                    MiddlePillHighlighted = !tour.IsDynamic,
                    RightCueText = cleared ? "Cleared" : tour.IsWager ? "High Stakes" : $"{tour.GigCount} Gigs",
                    RightCueColor = cleared ? MaterialTokens.StageSage : tour.IsWager ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.Primary,
                });
            }

            if (rows.Count == 0)
            {
                rows.Add(new SpineRowProps
                {
                    Id = "empty",
                    Title = "No Matching Tours",
                    Subtitle = hasSearch ? $"No tours matched '{_searchQuery}'" : "Scan song folders in Settings to synthesize library tours",
                    RightCueText = "0 Tours",
                    RightCueColor = MaterialTokens.OnSurfaceMuted,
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

            if (tour == null)
            {
                _catOriginPill.SetVisible(false);
                _catDetailKicker.text = "TOUR CATALOG";
                _catDetailTitle.text = "No Tours Available";
                _catPreviewListHost.DestroyChildren();
                _catRewardCashVal.text = "$0";
                _catRewardFansVal.text = "0";
                _catRewardUnlocksVal.text = "0";
                _catUnlocksSummaryTxt.text = "Add song folders in Settings to automatically synthesize thousands of Artist, Genre, and Decade tours.";
                _catCommitBtn.Bind(new FretActionButtonProps("Clear Search", FretButtonVariant.SecondaryTonal, null, ClearSearch));
                return;
            }

            int maxEra = tour.Gigs.Count > 0 ? tour.Gigs.Max(g => g.RequiredEra) : 2;
            var venueTex = V3AssetCache.GetVenueCardTexture(maxEra);
            if (venueTex != null) _catVenueBannerArt.texture = venueTex;

            long totalCash = tour.CompletionBonusCash + tour.Gigs.Sum(g => g.BonusCash);
            long totalFans = tour.CompletionBonusFans + tour.Gigs.Sum(g => g.BonusFans);
            int totalFt = tour.CompletionForgeTokens + tour.Gigs.Sum(g => g.ForgeTokenReward);
            var shopUnlocks = TourSessionManager.ShopCatalog.GetItemsForTour(tour);

            _catOriginPill.SetVisible(true);
            _catOriginPill.Bind(new BadgePillProps(
                tour.IsDynamic ? "Auto-Matched" : "Curated Tour",
                tour.IsDynamic ? MaterialTokens.SurfaceContainerHigh : MaterialTokens.PrimaryContainer,
                tour.IsDynamic ? MaterialTokens.OnSurface : MaterialTokens.OnPrimaryContainer));

            _catDetailKicker.text = $"{FormatCategoryLabel(tour.Category)} {dot} {tour.GigCount} Gigs";
            _catDetailTitle.text = tour.Name;

            _catPreviewListHost.DestroyChildren();
            var previewIndices = new List<int>();
            if (_previewAllGigs || tour.Gigs.Count <= 4)
            {
                for (int i = 0; i < Math.Min(tour.Gigs.Count, 5); i++) previewIndices.Add(i);
            }
            else
            {
                previewIndices.Add(0);
                previewIndices.Add(1);
                previewIndices.Add(tour.Gigs.Count / 2);
                previewIndices.Add(tour.Gigs.Count - 1);
            }

            foreach (int gi in previewIndices)
            {
                var g = tour.Gigs[gi];
                bool isFinale = gi == tour.Gigs.Count - 1 && tour.Gigs.Count > 1;
                var row = MaterialLayout.CreateSdfSurface(_catPreviewListHost, $"PrevGig_{gi}", MaterialTokens.SurfaceContainer, radius: 18f).rectTransform;
                MaterialLayout.SetLayout(row, height: 50f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 14f, padding: new RectOffset(16, 18, 0, 0), align: TextAnchor.MiddleLeft);

                var num = MaterialLayout.CreateDisplayText(row, $"{gi + 1}", 16f, isFinale ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(num, width: 24f, height: 22f, flexW: 0f, flexH: 0f);

                var col = MaterialLayout.CreateChild(row, "Col");
                MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f, minW: 0f);
                MaterialLayout.AddVLayout(col, spacing: 1f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                var gName = MaterialLayout.CreateText(col, g.VenueName.Length > 0 ? g.VenueName : g.Name, 15.5f, MaterialTokens.OnSurface, FontWeight.Bold);
                MaterialLayout.SetLayout(gName, height: 20f, flexW: 1f, flexH: 0f);

                var tracksTxt = MaterialLayout.CreateText(col, BuildCompactSlotPreview(g, dot), 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Regular);
                MaterialLayout.SetLayout(tracksTxt, height: 17f, flexW: 1f, flexH: 0f);

                string tierTag = isFinale ? "Finale" : $"{g.Slots.Count} Songs";
                var rightTag = MaterialLayout.CreateText(row, tierTag, 13.5f, isFinale ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(rightTag, height: 20f, flexW: 0f, flexH: 0f);
            }

            _catRewardCashVal.text = $"+${totalCash:N0}";
            _catRewardFansVal.text = $"+{totalFans:N0}";
            _catRewardUnlocksVal.text = shopUnlocks.Count > 0
                ? $"{shopUnlocks.Count} Gear"
                : totalFt > 0
                    ? $"+{totalFt} FT"
                    : "Core";

            if (shopUnlocks.Count > 0)
            {
                string names = string.Join(", ", shopUnlocks.Take(2).Select(u => u.Name));
                _catUnlocksSummaryTxt.text = $"Tour-Exclusive Gear Unlocked: <color=#F6F3EC><b>{names}</b></color>";
            }
            else
            {
                string bandName = band?.BandName ?? "your band";
                _catUnlocksSummaryTxt.text = $"Commits {bandName} to this {tour.GigCount}-gig circuit. Backing out between gigs keeps your tour saved.";
            }

            string ctaLabel = tour.IsWager ? "Enter Wager Circuit" : "Commit to Tour";
            _catCommitBtn.Bind(new FretActionButtonProps(ctaLabel, FretButtonVariant.PrimaryCyan, null, CommitFocusedCatalogTour, iconName: "play_arrow"));
        }

        private void CommitFocusedCatalogTour()
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Following Host's Band Tour - only the Host commits or switches tours.");
                return;
            }

            var band = CouchSessionService.GetActiveBand();
            var tour = FocusedCatalogTour;
            if (band == null || tour == null) return;

            if (AccountContainer.CommitBandToTour(band.Id, tour))
            {
                _fastCommittedTour = tour;
                _fastCommittedTourId = tour.Id;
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
        // BIND V3-03D · ACTIVE TOUR COMMITMENT HUB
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

            _activeKickerTxt.text = $"ACTIVE COMMITMENT {dot} {band.BandName.ToUpperInvariant()}";
            _activeTitleTxt.text = tour.Name;
            _activeProgressPillTxt.text = $"{clearedCount} / {totalGigs} Cleared ({pct}%)";
            _activeWalletStatTxt.text = $"${account?.CurrencyBalance ?? 0L:N0}";

            var completedTourIds = AccountContainer.GetBandCompletedTourIds(band.Id);
            var activeExclusives = TourSessionManager.ShopCatalog.GetActiveTourExclusiveItems(
                band, completedTourIds, CombineTourTags(tour), BuildCompletedTourTags(completedTourIds));
            _activeShopCountTxt.text = activeExclusives.Count > 0
                ? $"Tour Gear Shop ({activeExclusives.Count})"
                : "Tour Gear Shop";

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
                        ? MaterialTokens.StageSage
                        : isNext
                            ? MaterialTokens.Primary
                            : MaterialTokens.SurfaceContainerHighest;
                }
                else
                {
                    _progressSegmentPool[i].gameObject.SetActive(false);
                }
            }

            var rows = new List<SpineRowProps>(_visibleActiveGigs.Count);
            for (int i = 0; i < _visibleActiveGigs.Count; i++)
            {
                var g = _visibleActiveGigs[i];
                bool cleared = passedIds.Contains(g.Id);
                bool eraLocked = band.CurrentEra < g.RequiredEra;
                int swapsNeeded = 0;
                if (!cleared && !eraLocked)
                {
                    var readiness = EvaluateCachedOrLiveReadiness(g);
                    swapsNeeded = readiness.MissingRequired + readiness.InstalledWrongInstrument;
                }

                string emblem = cleared ? MaterialTokens.CheckGlyph() : $"{i + 1}";
                Color embBg = cleared
                    ? MaterialTokens.TertiaryContainer
                    : eraLocked
                        ? MaterialTokens.OutlineVariant
                        : MaterialTokens.SurfaceContainerHigh;
                Color embInk = cleared
                    ? MaterialTokens.StageSage
                    : eraLocked
                        ? MaterialTokens.OnSurfaceMuted
                        : MaterialTokens.OnSurface;

                string midTag = g.IsHeadliner ? "Finale" : (tour.IsDynamic ? "Auto" : "Curated");
                string rightCue = cleared
                    ? "Cleared"
                    : eraLocked
                        ? $"Era {g.RequiredEra}"
                        : swapsNeeded > 0
                            ? $"{swapsNeeded} Swap{(swapsNeeded == 1 ? "" : "s")}"
                            : i == nextIdx
                                ? "Up Next"
                                : "Ready";
                Color rightCol = cleared
                    ? MaterialTokens.StageSage
                    : eraLocked
                        ? MaterialTokens.OnSurfaceMuted
                        : swapsNeeded > 0
                            ? MaterialTokens.FretOrangeFill
                            : MaterialTokens.Primary;

                bool alreadyNumbered = !string.IsNullOrEmpty(g.Name) &&
                    g.Name.Length >= 3 &&
                    char.IsDigit(g.Name[0]) &&
                    (g.Name[1] == '.' || (char.IsDigit(g.Name[1]) && g.Name[2] == '.'));
                string displayGigTitle = alreadyNumbered ? g.Name : $"{i + 1}. {g.Name}";

                rows.Add(new SpineRowProps
                {
                    Id = g.Id,
                    EmblemText = emblem,
                    EmblemBg = embBg,
                    EmblemTextColor = embInk,
                    Title = displayGigTitle,
                    Subtitle = $"{g.Slots.Count}-Song Set {dot} {g.VenueName}",
                    MiddlePillText = midTag,
                    MiddlePillHighlighted = g.IsHeadliner,
                    RightCueText = rightCue,
                    RightCueColor = rightCol,
                    IsLockedRow = eraLocked,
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

            var venueTex = V3AssetCache.GetVenueCardTexture(Math.Max(1, gig.RequiredEra + (gig.IsHeadliner ? 1 : 0)));
            if (venueTex != null) _activeVenueBannerArt.texture = venueTex;

            _detailKicker.text = $"Gig {gigIdx + 1} of {_visibleActiveGigs.Count} {dot} {gig.VenueName}";
            _detailTitle.text = gig.Name;
            _detailCuratedPill.Bind(new BadgePillProps(
                _activeTour.IsDynamic ? "Auto Setlist" : "Curated Setlist",
                MaterialTokens.PrimaryContainer,
                MaterialTokens.OnPrimaryContainer));
            _detailVenueDesc.text = gig.Description;

            var slotRows = new List<ExceptionSetlistRowProps>(roll.Slots.Count);
            for (int i = 0; i < roll.Slots.Count; i++)
            {
                var s = roll.Slots[i];
                if (s.AssignedSong != null)
                {
                    var state = s.IsSubstituted ? SetlistRowState.Substituted : SetlistRowState.Ready;
                    string? issueTitle = null;
                    string? issueSub = null;
                    SongEntry? resolvedEntry = null;
                    if (roll.SongsByHash.TryGetValue(s.AssignedSong.SongHash, out var foundEntry) ||
                        _playableByHash.TryGetValue(s.AssignedSong.SongHash, out foundEntry))
                    {
                        resolvedEntry = foundEntry;
                    }

                    string? keyBadge = "Original Key";
                    if (resolvedEntry != null)
                    {
                        int tr = SongTransposeContainer.GetTransposeSemitones(resolvedEntry);
                        if (tr != 0) keyBadge = $"Shift {tr:+#;-#;0} st";
                    }

                    if (YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
                    {
                        var hash = HashWrapper.FromString(s.AssignedSong.SongHash.AsSpan());
                        var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(hash);
                        if (!own.AllPeersHaveSong)
                        {
                            unresolved++;
                            state = SetlistRowState.NotInstalled;
                            issueTitle = own.FormatShortBadge();
                            string detail = YARG.Online.OnlineSessionManager.FormatSongOwnershipDetail(hash);
                            issueSub = string.IsNullOrEmpty(detail) ? "Click Swap to pick a shared song" : detail;
                        }
                    }

                    slotRows.Add(new ExceptionSetlistRowProps(
                        i,
                        s.AssignedSong.Name,
                        s.AssignedSong.Artist,
                        state,
                        issueTitle,
                        issueSub,
                        resolvedEntry,
                        keyBadge));
                }
                else if (s.InstalledButUnplayableForBand)
                {
                    slotRows.Add(new ExceptionSetlistRowProps(
                        i,
                        s.Rule.RequiredTitle ?? s.Rule.Label,
                        s.Rule.RequiredArtist ?? string.Empty,
                        SetlistRowState.SwitchInstrument,
                        "Switch Instrument",
                        "Click to swap track"));
                }
                else
                {
                    slotRows.Add(new ExceptionSetlistRowProps(
                        i,
                        s.Rule.RequiredTitle ?? s.Rule.Label,
                        s.Rule.RequiredArtist ?? string.Empty,
                        SetlistRowState.NotInstalled,
                        "Swap Track",
                        "Not installed - click to substitute"));
                }
            }

            _setlistView.Bind(new ExceptionSetlistProps
            {
                HeaderLeft = $"{roll.Slots.Count} Songs {dot} {(unresolved == 0 ? "All Songs Owned & Ready" : "Substitution Available")}",
                HeaderAttentionRight = unresolved > 0
                    ? $"{unresolved} track{(unresolved == 1 ? "" : "s")} need swap"
                    : null,
                Rows = slotRows,
            });

            _rwCashVal.text = gig.IsWager && gig.WagerBuyIn > 0
                ? $"+${gig.BonusCash:N0} (${gig.WagerBuyIn:N0} In)"
                : $"+${gig.BonusCash:N0}";
            _rwFansVal.text = $"+{gig.BonusFans:N0}";
            _rwTargetVal.text = gig.ForgeTokenReward > 0
                ? $"+{gig.ForgeTokenReward} Forge Token"
                : gig.MinAverageStars > 0f
                    ? $"{gig.MinAverageStars:0.0} {star} Avg"
                    : $"Clear {roll.Slots.Count} Songs";

            if (isRemoteReadOnly)
            {
                _swapBtn.Bind(new FretActionButtonProps(
                    "Online Room",
                    FretButtonVariant.SecondaryTonal,
                    null,
                    () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby)));

                var snap = YARG.Online.OnlineSessionManager.ActiveBandSnapshot;
                bool activeWager = (gig.IsWager && gig.WagerBuyIn > 0) || (snap != null && snap.ActiveGigIsWager && snap.ActiveGigWagerBuyIn > 0);
                if (activeWager)
                {
                    long buyIn = snap != null && snap.ActiveGigWagerBuyIn > 0 ? snap.ActiveGigWagerBuyIn : gig.WagerBuyIn;
                    bool optedIn = YARG.Online.OnlineSessionManager.Client?.OptedIntoGuestWager ?? false;
                    _startBtn.Bind(new FretActionButtonProps(
                        optedIn ? $"Wager Matched (${buyIn:N0})" : $"Match ${buyIn:N0} Wager",
                        optedIn ? FretButtonVariant.WarningAmber : FretButtonVariant.PrimaryCyan,
                        null,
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
                        "Following Host Band",
                        FretButtonVariant.MutedLocked,
                        null,
                        TryStartCurrentGig));
                }
                return;
            }

            string swapLabel = unresolved > 0
                ? $"Swap {unresolved} Song{(unresolved == 1 ? "" : "s")}"
                : "Swap Songs";
            _swapBtn.Bind(new FretActionButtonProps(swapLabel, FretButtonVariant.SecondaryTonal, null, OpenSongPickerForBestSlot));

            if (eraLocked)
            {
                long reqFans = GetRequiredFansForEra(gig.RequiredEra);
                _startBtn.Bind(new FretActionButtonProps($"Requires Era {gig.RequiredEra} ({reqFans:N0} Fans)", FretButtonVariant.MutedLocked, null, TryStartCurrentGig));
            }
            else if (unresolved > 0)
            {
                _startBtn.Bind(new FretActionButtonProps($"Auto-Sub & Start Gig {gigIdx + 1}", FretButtonVariant.PrimaryCyan, null, AutoSubstituteAndTryStart, iconName: "play_arrow"));
            }
            else
            {
                _startBtn.Bind(new FretActionButtonProps($"Take the Stage {dot} Gig {gigIdx + 1}", FretButtonVariant.PrimaryCyan, null, TryStartCurrentGig, iconName: "play_arrow"));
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

            _pickerTitle.text = $"Swap Song {_pickerSlotIndex + 1}: {slot.Rule.Label}";

            var slotTabs = new List<PivotPillItem>(roll.Slots.Count);
            for (int i = 0; i < roll.Slots.Count; i++)
            {
                bool needsFix = roll.Slots[i].AssignedSong == null;
                slotTabs.Add(new PivotPillItem(i.ToString(), $"Song {i + 1}", needsFix ? "!" : null, needsFix ? MaterialTokens.FretOrangeFill : MaterialTokens.StageSage));
            }
            _pickerSlotRail.Bind(new PivotPillRailProps
            {
                Items = slotTabs,
                ActiveId = _pickerSlotIndex.ToString(),
                ShowBlueFretIndicator = true,
            });

            _pickerCandidates = TourSessionManager.GetSubstituteSongCandidates(roll.Slots, _pickerSlotIndex, out _pickerSongsByHash, maxResults: 120);

            bool onlineMulti = YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1;
            if (onlineMulti && _pickerCandidates.Count > 1)
            {
                _pickerCandidates = _pickerCandidates
                    .OrderByDescending(c => YARG.Online.OnlineSessionManager.IsSongOwnedByAllPeers(
                        HashWrapper.FromString(c.SongHash.AsSpan())))
                    .ToList();
            }

            _pickerMetaTxt.text = _pickerCandidates.Count == 0
                ? "No playable non-stock songs found for current seated instruments"
                : onlineMulti
                    ? $"{_pickerCandidates.Count} playable tracks (shared online songs first)"
                    : $"{_pickerCandidates.Count} playable tracks ready in your library";

            var rows = new List<SpineRowProps>(_pickerCandidates.Count);
            foreach (var c in _pickerCandidates)
            {
                bool isAssigned = slot.AssignedSong != null &&
                    string.Equals(slot.AssignedSong.SongHash, c.SongHash, StringComparison.OrdinalIgnoreCase);

                string cueText = isAssigned ? "Current" : (c.HasRealGuitar ? "Real Guitar" : "Ready");
                Color cueCol = isAssigned ? MaterialTokens.StageSage : (c.HasRealGuitar ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant);

                if (onlineMulti)
                {
                    var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(
                        HashWrapper.FromString(c.SongHash.AsSpan()));
                    cueText = isAssigned ? $"Current {own.FormatShortBadge()}" : own.FormatShortBadge();
                    cueCol = own.AllPeersHaveSong ? MaterialTokens.StageSage : MaterialTokens.FretOrangeFill;
                }

                rows.Add(new SpineRowProps
                {
                    Id = c.SongHash,
                    Title = c.Name,
                    Subtitle = $"{c.Artist} {dot} {(string.IsNullOrWhiteSpace(c.Source) ? "Custom" : c.Source)}",
                    RightCueText = cueText,
                    RightCueColor = cueCol,
                });
            }

            _pickerSpine.Bind(rows);
            _pickerSpine.SetFocusedIndex(0, notify: false, scrollToFocused: false);

            int unresolved = roll.Slots.Count(s => s.AssignedSong == null);
            _pickerAutoSubBtn.Bind(new FretActionButtonProps(
                unresolved > 0 ? $"Auto-Sub ({unresolved})" : "Random Pick",
                FretButtonVariant.SecondaryTonal,
                null,
                AutoSubstituteUnresolvedForCurrentGig));

            _pickerAssignBtn.Bind(new FretActionButtonProps(
                "Assign Track",
                FretButtonVariant.PrimaryCyan,
                null,
                ConfirmPickerSongSelection,
                iconName: "check"));
        }

        private void BindFooter()
        {
            if (!_showingActiveTourView)
            {
                string previewLabel = _previewAllGigs ? "Compact Preview" : "All Stops";
                _shell.Footer.Bind(new FretFooterProps
                {
                    Hints = new[]
                    {
                        new FretHintItem(MaterialTokens.FretGreenFill, "Commit to Tour", OnFretGreen),
                        new FretHintItem(MaterialTokens.FretRedFill, "Main Menu", OnFretRed),
                        new FretHintItem(MaterialTokens.FretYellowFill, previewLabel, OnFretYellow),
                        new FretHintItem(MaterialTokens.FretBlueFill, "Category", OnFretBlue),
                        new FretHintItem(MaterialTokens.FretOrangeFill, "Search", OnFretOrange),
                    },
                    RightCaption = FretShiftBranding.FooterAttribution,
                });
                return;
            }

            if (_isSongPickerOpen)
            {
                _shell.Footer.Bind(new FretFooterProps
                {
                    Hints = new[]
                    {
                        new FretHintItem(MaterialTokens.FretGreenFill, "Assign Track", OnFretGreen),
                        new FretHintItem(MaterialTokens.FretRedFill, "Back to Gig", OnFretRed),
                        new FretHintItem(MaterialTokens.FretYellowFill, "Auto-Sub", OnFretYellow),
                        new FretHintItem(MaterialTokens.FretBlueFill, "Next Slot", OnFretBlue),
                        new FretHintItem(MaterialTokens.FretOrangeFill, "Gear Shop", OpenTourGearShop),
                    },
                    RightCaption = FretShiftBranding.FooterAttribution,
                });
                return;
            }

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Take the Stage", OnFretGreen),
                    new FretHintItem(MaterialTokens.FretRedFill, "Main Menu", OnFretRed),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Swap Song", OnFretYellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Tour Gear Shop", OnFretBlue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Abandon Tour", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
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
            int rev = SongContainer.LibraryRevision;
            if (_cachedPoolRevision == rev && _fullPool.Count > 0)
            {
                return;
            }

            _playablePool = TourSessionManager.BuildSongCandidates(out _playableByHash);
            _fullPool = TourSessionManager.BuildFullLibraryCandidates(out _);
            _cachedPoolRevision = rev;
            _readinessCache.Clear();
        }

        private CachedGigRoll GetOrCreateRoll(TourGigDefinition gig)
        {
            if (_rollCache.TryGetValue(gig.Id, out var cached)) return cached;

            EnsureLibraryPoolsFresh();
            var slots = TourSessionManager.RollSlotsForGigCached(gig, _playablePool, _fullPool);
            var byHash = new Dictionary<string, SongEntry>(_playableByHash, StringComparer.OrdinalIgnoreCase);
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

            if (_readinessCache.TryGetValue(gig.Id, out var cachedReadiness))
            {
                return cachedReadiness;
            }

            var computed = TourSlotMatcher.EvaluateGigReadiness(gig, _playablePool, _fullPool);
            _readinessCache[gig.Id] = computed;
            return computed;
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
                ToastManager.ToastInformation("Following Host's Band Tour - only the Host edits the setlist.");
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

            ToastManager.ToastSuccess($"Song {_pickerSlotIndex + 1}: {chosen.Name} ({chosen.Artist})");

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
                ToastManager.ToastSuccess($"Auto-substituted {filled} slot(s) from your library.");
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
                ToastManager.ToastInformation("Following Host's Band Tour - waiting for Host to launch a gig.");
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
                ToastManager.ToastWarning($"Locked until Era {gig.RequiredEra} ({reqFans:N0} Band Fans - currently {band.TotalFans:N0}).");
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
            TourCategory.Artist => "Artist / Cover",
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
