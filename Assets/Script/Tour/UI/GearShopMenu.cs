#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Helpers.Extensions;
using YARG.Menu;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Settings;
using YARG.Settings.Customization;
using YARG.UI.Material10Ft;
using YARG.Venue.Instruments;

namespace YARG.Tour.UI
{
    /// <summary>
    /// FretShift AAA UI v3 Screen V3-05B ("Contextual Gear Shop &amp; 3D Studio Showcase - Material Design 3 Expressive"):
    /// Gran Turismo 7 / Apple Studio dark obsidian cyclorama &amp; basalt pedestal floor backdrop (2560x1440 dithered),
    /// M3 Expressive Connected Button Group category tabs (Active Tour, AI Forge, Guitars, Basses, Highways, Fret Gems,
    /// Badges, Owned), Warm Alabaster (#F6F3EC) 10-foot inverted focus gear rail, open 3D .yarginst showroom pedestal
    /// stage, sleek floating frosted M3 detail &amp; buy deck, and canonical 5-Fret Guitar legend.
    /// </summary>
    public sealed class GearShopMenu : MaterialScreenBase
    {
        private sealed class CatalogEntry
        {
            public ShopItemDefinition? LiveItem;
            public ForgedItemRecord? ForgedItem;
            public bool IsForgeBlueprint;
            public string BlueprintItemType = string.Empty;
            public string PreviewId = string.Empty;
            public string Name = string.Empty;
            public string Subtitle = string.Empty;
            public string Description = string.Empty;
            public string ScopePill = string.Empty;
            public Color ScopePillColor = MaterialTokens.Primary;
            public Color SwatchPrimary = MaterialTokens.Primary;
            public int RequiredEra = 1;
            public long Price;
        }

        private readonly List<(string Id, string Label, bool IsTourHighlight)> _activeFilterTabs = new();

        private static string NormalizeCategoryFilterId(string? rawId)
        {
            if (string.IsNullOrWhiteSpace(rawId)) return "Guitars";
            string clean = rawId!.Trim();
            if (string.Equals(clean, "Guitar", StringComparison.OrdinalIgnoreCase)) return "Guitars";
            if (string.Equals(clean, "Mics", StringComparison.OrdinalIgnoreCase)) return "Vocals";
            if (string.Equals(clean, "Characters", StringComparison.OrdinalIgnoreCase)) return "Character";
            if (string.Equals(clean, "Venues", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "VenueBackdrop", StringComparison.OrdinalIgnoreCase)) return "Venue";
            return clean;
        }

        private static bool _openFromActiveTourPending;
        private static bool _openAiForgePending;

        public static void RequestOpenFromActiveTour()
        {
            _openFromActiveTourPending = true;
        }

        public static void RequestOpenAiForge(bool fromActiveTour = false)
        {
            _openAiForgePending = true;
            if (fromActiveTour)
            {
                _openFromActiveTourPending = true;
            }
        }

        private readonly List<CatalogEntry> _visibleEntries = new();

        private MaterialScreenShell _shell = null!;
        private TextMeshProUGUI _pageSubTxt = null!;
        private TextMeshProUGUI _walletAvatarTxt = null!;
        private TextMeshProUGUI _walletAmtTxt = null!;
        private TextMeshProUGUI _walletWhoTxt = null!;
        private PivotPillRail _categoryRail = null!;
        private TextMeshProUGUI _railHeaderTxt = null!;
        private StrumSpineList _itemSpine = null!;

        // Right Open 3D Studio Showcase + Floating Buy Deck
        private TextMeshProUGUI _captionTagTxt = null!;
        private TextMeshProUGUI _heroNameTxt = null!;
        private TextMeshProUGUI _heroDescTxt = null!;
        private RectTransform _visualStageHost = null!;
        private RectTransform _finishChipsHost = null!;
        private TextMeshProUGUI _walletAfterTxt = null!;
        private FretActionButton _buyCta = null!;

        private string _activeCategory = "Guitars";
        private string? _lastFocusedItemId;
        private bool _openedFromActiveTour;
        private bool _autoEquipOnForge = true;
        private ForgedGigProvenance? _sessionForgeProvenanceOverride;

        protected override bool UseV3Native1080pCanvas => true;

        private CatalogEntry? FocusedEntry
        {
            get
            {
                int idx = _itemSpine != null ? _itemSpine.FocusedIndex : 0;
                return idx >= 0 && idx < _visibleEntries.Count ? _visibleEntries[idx] : null;
            }
        }

        protected override void OnScreenOpened()
        {
            _lastFocusedItemId = null;
            _openedFromActiveTour = _openFromActiveTourPending;
            _openFromActiveTourPending = false;

            YARG.Online.OnlineSessionManager.SetLocalActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity.InGearShop);
            YARG.Online.OnlineSessionManager.SessionStateChanged += MarkDirty;

            bool openForge = _openAiForgePending || TourSessionManager.HasPendingForgePrompt;
            _openAiForgePending = false;
            _sessionForgeProvenanceOverride = TourSessionManager.ConsumePendingForgePrompt();

            if (openForge)
            {
                _activeCategory = "AiForge";
                return;
            }

            var band = ResolveEffectiveShopBand(CouchSessionService.GetActiveBand());
            bool hasActiveTour = band != null && !string.IsNullOrWhiteSpace(band.ActiveTourId);
            if (_openedFromActiveTour || hasActiveTour)
            {
                _activeCategory = "ActiveTour";
            }
            else if (string.Equals(_activeCategory, "ActiveTour", StringComparison.OrdinalIgnoreCase))
            {
                _activeCategory = "Guitars";
            }
        }

        protected override void OnScreenClosed()
        {
            YARG.Online.OnlineSessionManager.SessionStateChanged -= MarkDirty;
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        internal void CaptureSelectFilter(string filterId)
        {
            _activeCategory = NormalizeCategoryFilterId(filterId);
            _lastFocusedItemId = null;
            RefreshScreen();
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
                HorizontalPadding = 64f,
                CyanGlowAlpha = 0.12f,
                GoldGlowAlpha = 0.04f,
                BackgroundColor = MaterialTokens.SurfaceContainerLowest,
                BackdropTexture = V3AssetCache.GetGearShopStudioBackdrop(),
                BackdropAlpha = 0.96f,
                ShowLeftStageScrim = true,
                TransparentFooter = true,
            });
            _shell.Mount(host);

            MountTopBar(_shell.TopBarSlot);

            _categoryRail = new PivotPillRail(padX: 64, pillHeight: 44f);
            _categoryRail.Mount(_shell.SubBarSlot);
            _categoryRail.TabSelected += OnCategorySelected;

            // Main Showroom Split (490px Left Floating Gear Rail | Right Open 3D Pedestal Stage + Floating Buy Deck)
            var midRow = MaterialLayout.CreateChild(_shell.BodySlot, "ShowroomSplitRow");
            MaterialLayout.SetLayout(midRow, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(
                midRow,
                spacing: 40f,
                padding: new RectOffset(64, 64, 12, 14),
                align: TextAnchor.UpperLeft,
                expandWidth: false,
                expandHeight: true);

            // Left Gear Rail
            var leftRail = MaterialLayout.CreateChild(midRow, "GearItemRail");
            MaterialLayout.SetLayout(leftRail, width: 490f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftRail, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _railHeaderTxt = MaterialLayout.CreateText(leftRail, "SHOWROOM GEAR", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, uppercase: true);
            _railHeaderTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_railHeaderTxt, height: 20f, flexW: 1f, flexH: 0f);

            _itemSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 84f,
                FocusedRowHeight = 92f,
                Spacing = 10f,
                TitleFontSize = 22f,
                FocusedTitleFontSize = 25f,
                SubtitleFontSize = 14f,
                RowRadius = 26,
                FocusedRowRadius = 30,
                RowPadX = 24,
                UnfocusedAlpha = 0.94f,
                UppercaseTitle = false,
            });
            _itemSpine.Mount(leftRail);
            _itemSpine.SelectionChanged += _ =>
            {
                _lastFocusedItemId = FocusedEntry?.PreviewId;
                BindShowroomStage();
            };
            _itemSpine.ItemConfirmed += _ => HandlePrimaryAction();

            // Right Open Studio Showcase + Floating Buy Deck
            var stageRight = MaterialLayout.CreateChild(midRow, "OpenStudioShowcase");
            MaterialLayout.SetLayout(stageRight, flexW: 1f, flexH: 1f, minW: 540f, minH: 0f);
            MaterialLayout.AddVLayout(stageRight, spacing: 16f, align: TextAnchor.UpperRight, expandWidth: true, expandHeight: false);

            MountOpenStudioStage(stageRight);
        }

        private void MountTopBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "ShopTopBar");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 18f, padding: new RectOffset(64, 64, 16, 0), align: TextAnchor.MiddleLeft);

            var backBtn = MaterialLayout.CreateSdfPill(bar, "BackBtn", MaterialTokens.GlassChip, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(backBtn, width: 48f, height: 48f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(backBtn, align: TextAnchor.MiddleCenter);
            if (MaterialLayout.CreateIcon(backBtn, "arrow_back", 22f, MaterialTokens.OnSurface) == null)
            {
                var arr = MaterialLayout.CreateDisplayText(backBtn, MaterialTokens.ArrowLeft(), 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(arr, width: 24f, height: 24f);
            }
            MaterialLayout.MakeInteractive(backBtn, () => base.OnFretRed());

            var titleCol = MaterialLayout.CreateChild(bar, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            var title = MaterialLayout.CreateDisplayText(titleCol, "Gear Shop Studio", 36f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(title, height: 40f);

            _pageSubTxt = MaterialLayout.CreateText(titleCol, "Era 1 Showroom", 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(_pageSubTxt, height: 20f);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            // Shopper Personal Wallet Pill (Click or press [YELLOW] to switch couch shopper)
            var walletPill = MaterialLayout.CreateSdfPill(
                bar,
                "ShopperWalletPill",
                MaterialTokens.GlassModalLow,
                shadowSoftness: 18f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.34f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(walletPill, height: 60f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(walletPill, spacing: 14f, padding: new RectOffset(10, 24, 0, 0), align: TextAnchor.MiddleLeft);

            var avatar = MaterialLayout.CreateSdfPill(walletPill, "Avatar", MaterialTokens.PrimaryContainer).rectTransform;
            MaterialLayout.SetLayout(avatar, width: 42f, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(avatar, align: TextAnchor.MiddleCenter);
            _walletAvatarTxt = MaterialLayout.CreateDisplayText(avatar, "P", 18f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_walletAvatarTxt, width: 32f, height: 26f);

            var wCol = MaterialLayout.CreateChild(walletPill, "WalletCol");
            MaterialLayout.SetLayout(wCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(wCol, spacing: 1f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            _walletAmtTxt = MaterialLayout.CreateDisplayText(wCol, "$0", 22f, MaterialTokens.Primary, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_walletAmtTxt, height: 26f);

            _walletWhoTxt = MaterialLayout.CreateText(wCol, "Personal Wallet", 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(_walletWhoTxt, height: 17f);

            MaterialLayout.MakeInteractive(walletPill, () =>
            {
                CouchSessionService.CycleActiveAccount(1);
                RefreshScreen();
            });
        }

        private void MountOpenStudioStage(RectTransform stageRight)
        {
            // 1. Top-Right Editorial Caption floating over Studio Cyclorama
            var captionBlock = MaterialLayout.CreateChild(stageRight, "StageCaption");
            MaterialLayout.SetLayout(captionBlock, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(captionBlock, spacing: 6f, align: TextAnchor.UpperRight, expandWidth: true, expandHeight: false);

            var tagRow = MaterialLayout.CreateChild(captionBlock, "TagRow");
            MaterialLayout.SetLayout(tagRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tagRow, spacing: 8f, align: TextAnchor.MiddleRight);
            MaterialLayout.CreateSpacer(tagRow, flexW: true);
            MaterialLayout.CreateIcon(tagRow, "auto_awesome", 17f, MaterialTokens.Primary);
            _captionTagTxt = MaterialLayout.CreateText(tagRow, "STUDIO SIGNATURE SERIES", 13.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            _captionTagTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_captionTagTxt, height: 20f);

            _heroNameTxt = MaterialLayout.CreateDisplayText(captionBlock, string.Empty, 44f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.MidlineRight);
            MaterialLayout.SetLayout(_heroNameTxt, height: MaterialLayout.SafeLineHeight(44f), flexW: 1f, flexH: 0f);

            _heroDescTxt = MaterialLayout.CreateText(captionBlock, string.Empty, 16.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.TopRight, wrap: true);
            MaterialLayout.SetLayout(_heroDescTxt, flexW: 1f, flexH: 0f, minH: 44f);

            // 2. Center Open Pedestal Showcase Area (transparent over GT7 studio cyclorama!)
            _visualStageHost = MaterialLayout.CreateChild(stageRight, "PedestalVisualStage");
            MaterialLayout.SetLayout(_visualStageHost, flexW: 1f, flexH: 1f, minH: 260f);
            MaterialLayout.AddVLayout(_visualStageHost, spacing: 12f, align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);

            // 3. Sleek Floating Frosted M3 Detail & Buy Deck (radius: 32px)
            var buyDeck = MaterialLayout.CreateSdfSurface(
                stageRight,
                "FloatingBuyDeck",
                MaterialTokens.GlassModalLow,
                radius: 32f,
                shadowSoftness: 32f,
                shadowOffsetY: -14f,
                shadowAlpha: 0.55f).rectTransform;
            MaterialLayout.SetLayout(buyDeck, height: 92f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(buyDeck, spacing: 20f, padding: new RectOffset(26, 22, 0, 0), align: TextAnchor.MiddleLeft);

            var leftDeckCol = MaterialLayout.CreateChild(buyDeck, "FinishAndBalanceCol");
            MaterialLayout.SetLayout(leftDeckCol, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(leftDeckCol, spacing: 6f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _finishChipsHost = MaterialLayout.CreateChild(leftDeckCol, "FinishChips");
            MaterialLayout.SetLayout(_finishChipsHost, height: 32f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_finishChipsHost, spacing: 8f, align: TextAnchor.MiddleLeft);

            _walletAfterTxt = MaterialLayout.CreateText(leftDeckCol, string.Empty, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_walletAfterTxt, height: 20f, flexW: 1f, flexH: 0f);

            _buyCta = new FretActionButton(height: 58f, fontSize: 20f, padX: 28, minWidth: 260f);
            _buyCta.Mount(buyDeck);
        }

        protected override void RefreshScreen()
        {
            var seats = CouchSessionService.GetSeatedOrAvailableAccounts();
            var shopper = CouchSessionService.GetActiveAccount();
            if (shopper == null && seats.Count > 0)
            {
                shopper = seats[0].Account;
                CouchSessionService.SetActiveAccount(shopper.Id);
            }

            var localBand = CouchSessionService.GetActiveBand();
            var band = ResolveEffectiveShopBand(localBand);
            int bandEra = band?.CurrentEra ?? 1;
            var eraInfo = SplitCareerCalculator.GetEraForFans(band?.TotalFans ?? 0L);
            string dot = MaterialTokens.MidDot();

            var ownedIds = shopper != null
                ? AccountContainer.GetOwnedUnlockItemIds(shopper.Id)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ResolveBandTourContext(band, shopper?.Id ?? Guid.Empty, out var activeTour, out var completedTourIds, out string? activeTourTag, out var completedTourTags);
            var (activeTourGigsCleared, activeTourTotalGigs) = AccountContainer.GetActiveTourGigProgress(band, activeTour);
            var activeExclusives = TourSessionManager.ShopCatalog.GetActiveTourExclusiveItems(
                band, completedTourIds, activeTourTag, completedTourTags);

            if (string.Equals(_activeCategory, "ActiveTour", StringComparison.OrdinalIgnoreCase) && activeExclusives.Count == 0 && activeTour == null)
            {
                _activeCategory = "Guitars";
            }

            // Top Bar Shopper & Era Summary
            string shopperName = shopper?.DisplayName ?? "Player 1";
            int forgeTokens = shopper?.ForgeTokens ?? 0;
            _pageSubTxt.text = activeTour != null
                ? $"Shopping for {shopperName} {dot} On Tour: {activeTour.Name} ({activeTourGigsCleared}/{Math.Max(1, activeTourTotalGigs)} Gigs)"
                : $"Shopping for {shopperName} {dot} Era {bandEra} {eraInfo.TransportName} Showroom";

            _walletAvatarTxt.text = MaterialTokens.BuildMonogram(shopperName);
            _walletAmtTxt.text = $"${shopper?.CurrencyBalance ?? 0L:N0}";
            _walletWhoTxt.text = forgeTokens > 0
                ? $"{shopperName} {dot} {forgeTokens} FT"
                : $"{shopperName} {dot} Personal Wallet";

            // Category Connected Button Group
            var forgedOwned = shopper != null ? AccountContainer.GetForgedItems(shopper.Id) : new List<ForgedItemRecord>();
            int ownedShopCount = TourSessionManager.ShopCatalog.Items.Count(i => ownedIds.Contains(i.Id)) + forgedOwned.Count;

            var visibleBass = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Bass");
            var visibleMics = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Vocals");
            var visibleCharacters = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Character");
            var visibleVenues = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Venue");

            _activeFilterTabs.Clear();
            if (activeTour != null || activeExclusives.Count > 0 || _openedFromActiveTour)
            {
                _activeFilterTabs.Add(("ActiveTour", $"Tour Gear ({activeExclusives.Count})", true));
            }
            _activeFilterTabs.Add(("Guitars", "Guitars", false));
            if (visibleBass.Count > 0) _activeFilterTabs.Add(("Bass", "Basses", false));
            if (visibleMics.Count > 0) _activeFilterTabs.Add(("Vocals", "Mics", false));
            if (visibleCharacters.Count > 0) _activeFilterTabs.Add(("Character", "Characters", false));
            if (visibleVenues.Count > 0) _activeFilterTabs.Add(("Venue", "Venues", false));
            _activeFilterTabs.Add(("Highway", "Highways", false));
            _activeFilterTabs.Add(("ColorProfile", "Fret Gems", false));
            _activeFilterTabs.Add(("Badge", "Badges", false));
            _activeFilterTabs.Add(("AiForge", $"AI Forge ({forgeTokens} FT)", false));
            _activeFilterTabs.Add(("Owned", $"Owned ({ownedShopCount})", false));

            if (!_activeFilterTabs.Any(t => string.Equals(t.Id, _activeCategory, StringComparison.OrdinalIgnoreCase)))
            {
                _activeCategory = "Guitars";
            }

            var pills = new List<PivotPillItem>(_activeFilterTabs.Count);
            foreach (var tab in _activeFilterTabs)
            {
                Color? accentDot = (tab.IsTourHighlight && activeExclusives.Count > 0) || (tab.Id == "AiForge" && forgeTokens > 0)
                    ? MaterialTokens.Primary
                    : null;
                pills.Add(new PivotPillItem(tab.Id, tab.Label, null, accentDot));
            }
            _categoryRail.Bind(new PivotPillRailProps
            {
                Items = pills,
                ActiveId = _activeCategory,
                ShowBlueFretIndicator = true,
                InvertedActiveFill = true,
            });

            // Build Left Gear Rail
            BuildEntriesForActiveCategory(shopper, band, activeTour, completedTourIds, ownedIds, activeTourTag, completedTourTags, activeExclusives, forgedOwned, dot, activeTourGigsCleared, activeTourTotalGigs);

            var activeTabTuple = _activeFilterTabs.FirstOrDefault(t => string.Equals(t.Id, _activeCategory, StringComparison.OrdinalIgnoreCase));
            _railHeaderTxt.text = $"{(string.IsNullOrEmpty(activeTabTuple.Label) ? "Gear" : activeTabTuple.Label)} {dot} {_visibleEntries.Count} Available".ToUpperInvariant();

            var rows = new List<SpineRowProps>(_visibleEntries.Count);
            foreach (var entry in _visibleEntries)
            {
                if (entry.IsForgeBlueprint)
                {
                    bool canAffordToken = forgeTokens >= 1;
                    rows.Add(new SpineRowProps
                    {
                        Id = entry.PreviewId,
                        IconName = "auto_awesome",
                        Title = entry.Name,
                        Subtitle = entry.Subtitle,
                        RightCueText = canAffordToken ? "1 FT" : "Need 1 FT",
                        RightCueColor = canAffordToken ? MaterialTokens.OnPrimary : MaterialTokens.OnSurfaceMuted,
                        RightCueBg = canAffordToken ? MaterialTokens.Primary : null,
                    });
                    continue;
                }

                if (entry.ForgedItem != null)
                {
                    bool fEq = entry.ForgedItem.IsEquipped;
                    rows.Add(new SpineRowProps
                    {
                        Id = entry.PreviewId,
                        Title = entry.Name,
                        Subtitle = entry.Subtitle,
                        RightCueText = fEq ? "Equipped" : "1-of-1",
                        RightCueColor = fEq ? MaterialTokens.StageSage : entry.ScopePillColor,
                    });
                    continue;
                }

                var item = entry.LiveItem!;
                bool owned = shopper != null && AccountContainer.OwnsUnlock(shopper.Id, item.Category, item.Id);
                bool equipped = owned && shopper != null && IsItemEquipped(shopper, item);
                bool unlockedToBuy = owned || ShopCatalog.IsItemUnlockedForBand(
                    item, band, completedTourIds, activeTourTag, completedTourTags, out _, activeTourGigsCleared, activeTourTotalGigs);
                int reqGigs = item.GetEffectiveRequiredTourGigs(activeTourTotalGigs);

                string cueText = equipped ? "Equipped"
                    : owned ? "Owned"
                    : !unlockedToBuy ? (reqGigs > 0 ? $"Locked ({activeTourGigsCleared}/{reqGigs} Gigs)" : "Locked")
                    : $"${item.Price:N0}";
                Color cueCol = equipped || owned ? MaterialTokens.StageSage
                    : !unlockedToBuy ? MaterialTokens.OnSurfaceMuted
                    : MaterialTokens.Primary;
                Color? cueBg = (!owned && !equipped)
                    ? (!unlockedToBuy ? MaterialTokens.SurfaceContainerHigh : MaterialTokens.PrimaryContainer)
                    : null;

                rows.Add(new SpineRowProps
                {
                    Id = entry.PreviewId,
                    Title = item.Name,
                    Subtitle = entry.Subtitle,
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
                    Title = _activeCategory == "ActiveTour" ? "No Active Tour Exclusives" : "No Gear in Category",
                    Subtitle = _activeCategory == "ActiveTour"
                        ? "Commit to a Classic, Genre, or Artist Tour in Tour Catalog to unlock exclusives"
                        : "Switch categories above or earn more Band Fans for higher Era gear",
                    RightCueText = "0 Items",
                    RightCueColor = MaterialTokens.OnSurfaceMuted,
                });
            }

            _itemSpine.Bind(rows);

            int focusIdx = 0;
            if (!string.IsNullOrWhiteSpace(_lastFocusedItemId))
            {
                int found = _visibleEntries.FindIndex(e => string.Equals(e.PreviewId, _lastFocusedItemId, StringComparison.OrdinalIgnoreCase));
                if (found >= 0) focusIdx = found;
            }
            _itemSpine.SetFocusedIndex(focusIdx, notify: false, scrollToFocused: false);
            _lastFocusedItemId = FocusedEntry?.PreviewId;

            BindShowroomStage();
            BindFooter();
        }

        private void BuildEntriesForActiveCategory(
            PlayerAccountRecord? shopper,
            BandRecord? band,
            TourDefinition? activeTour,
            HashSet<string> completedTourIds,
            HashSet<string> ownedIds,
            string? activeTourTag,
            HashSet<string> completedTourTags,
            List<ShopItemDefinition> activeExclusives,
            List<ForgedItemRecord> forgedOwned,
            string dot,
            int activeTourGigsCleared,
            int activeTourTotalGigs)
        {
            _visibleEntries.Clear();

            if (string.Equals(_activeCategory, "AiForge", StringComparison.OrdinalIgnoreCase))
            {
                var prov = ResolveEligibleForgeProvenance(shopper, band);
                string rarity = AiForgeService.DetermineRarityTier(prov);
                Color rarityCol = MaterialTokens.Hex(ForgedRarityTiers.GetRarityColorHex(rarity));
                string venueHint = !string.IsNullOrWhiteSpace(prov.VenueName) ? prov.VenueName : "Latest Cleared Gig";

                _visibleEntries.Add(new CatalogEntry
                {
                    IsForgeBlueprint = true,
                    BlueprintItemType = ForgedItemTypes.Highway,
                    PreviewId = "forge_bp_highway",
                    Name = "1-of-1 Custom Highway",
                    Subtitle = $"Seeded by {venueHint} {dot} Seamless Deck + Perks",
                    Description = "Crafts a permanent 1-of-1 custom highway deck seeded by your gig setlist, performance, and era, complete with local PNG texture and capped Tour-only perks.",
                    ScopePill = $"{rarity} Blueprint",
                    ScopePillColor = rarityCol,
                    SwatchPrimary = MaterialTokens.Primary,
                });

                _visibleEntries.Add(new CatalogEntry
                {
                    IsForgeBlueprint = true,
                    BlueprintItemType = ForgedItemTypes.GuitarFinish,
                    PreviewId = "forge_bp_finish",
                    Name = "1-of-1 Guitar Finish",
                    Subtitle = $"Seeded by {venueHint} {dot} Fret & StarPower Finish",
                    Description = "Crafts a permanent 1-of-1 Custom Shop guitar & gem finish seeded by your gig setlist and accuracy, complete with commemorative finish card and capped Tour-only perks.",
                    ScopePill = $"{rarity} Blueprint",
                    ScopePillColor = rarityCol,
                    SwatchPrimary = MaterialTokens.Primary,
                });

                _visibleEntries.Add(new CatalogEntry
                {
                    IsForgeBlueprint = true,
                    BlueprintItemType = ForgedItemTypes.Badge,
                    PreviewId = "forge_bp_badge",
                    Name = "1-of-1 Enamel Badge",
                    Subtitle = $"Seeded by {venueHint} {dot} Nameplate Pin + Perks",
                    Description = "Crafts a permanent 1-of-1 cloisonne enamel pin & badge tag displayed on your Overshell, Score Card, and Highway Nameplate, plus capped Tour-only perks.",
                    ScopePill = $"{rarity} Blueprint",
                    ScopePillColor = rarityCol,
                    SwatchPrimary = MaterialTokens.StageSage,
                });

                AppendForgedItemEntries(forgedOwned, dot);
                return;
            }

            List<ShopItemDefinition> source;
            if (_activeCategory == "ActiveTour")
            {
                source = activeExclusives;
            }
            else if (_activeCategory == "Owned")
            {
                source = TourSessionManager.ShopCatalog.Items
                    .Where(i => ownedIds.Contains(i.Id))
                    .OrderBy(i => ShopCosmeticApplier.IsCharacterCategory(i.Category) || ShopCosmeticApplier.IsInstrumentCategory(i.Category) ? 0 : ShopCosmeticApplier.IsVenueCategory(i.Category) ? 1 : i.Category == "Highway" ? 2 : 3)
                    .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            else if (_activeCategory == "Guitars")
            {
                source = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                    band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Guitar");
            }
            else
            {
                source = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                    band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: _activeCategory);
            }

            foreach (var item in source)
            {
                Color swatch = item.Category switch
                {
                    "Highway" => MaterialTokens.Hex(item.Highway?.StarPower ?? "#F5BC4E"),
                    "ColorProfile" => MaterialTokens.Hex(item.Gems?.Green ?? "#4ADE80"),
                    _ => MaterialTokens.Primary,
                };

                string catDisplay = item.Category switch
                {
                    "ColorProfile" => "Fret Gems",
                    "Guitar" or "Bass" => $"3D {item.Category}",
                    "Vocals" => "3D Stage Mic",
                    "Character" or "Characters" => "3D Character",
                    "Venue" or "VenueBackdrop" => "Stage Venue",
                    _ => item.Category,
                };

                bool isCompletedUnlock = item.UnlockScope != ShopUnlockScope.Core &&
                    ((!string.IsNullOrWhiteSpace(item.RequiredTourId) && completedTourIds.Contains(item.RequiredTourId!)) ||
                     item.EnumerateRequiredTourTags().Any(t => completedTourTags.Contains(t)));

                int reqTourGigs = item.GetEffectiveRequiredTourGigs(activeTourTotalGigs);
                string activeTierLabel = reqTourGigs > 0
                    ? (activeTourGigsCleared >= reqTourGigs
                        ? $"Tour Tier {item.RequiredEra} Unlocked"
                        : $"Tour Tier {item.RequiredEra} (Clear {reqTourGigs} {(reqTourGigs == 1 ? "Gig" : "Gigs")})")
                    : "On Tour Exclusive";

                string scopeLabel = item.UnlockScope == ShopUnlockScope.CompletedTourOnly
                    ? "Tour Trophy"
                    : item.UnlockScope == ShopUnlockScope.ActiveOrCompletedTour
                        ? (isCompletedUnlock ? "Tour Unlocked" : activeTierLabel)
                        : (item.IsPrestige ? "Studio Prestige" : $"Era {item.RequiredEra} Showroom");

                _visibleEntries.Add(new CatalogEntry
                {
                    LiveItem = item,
                    PreviewId = item.Id,
                    Name = item.Name,
                    Subtitle = $"{catDisplay} {dot} {scopeLabel}",
                    Description = item.Description,
                    ScopePill = scopeLabel,
                    ScopePillColor = MaterialTokens.Primary,
                    SwatchPrimary = swatch,
                    RequiredEra = item.RequiredEra,
                    Price = item.Price,
                });
            }

            if (string.Equals(_activeCategory, "Owned", StringComparison.OrdinalIgnoreCase))
            {
                AppendForgedItemEntries(forgedOwned, dot);
            }
        }

        private void AppendForgedItemEntries(List<ForgedItemRecord> forgedOwned, string dot)
        {
            foreach (var f in forgedOwned)
            {
                Color rarityCol = MaterialTokens.Hex(ForgedRarityTiers.GetRarityColorHex(f.RarityTier));
                Color swatch = MaterialTokens.Hex(f.AccentColorHex);
                var prov = f.TryParseProvenance();
                string venueTag = prov != null && !string.IsNullOrWhiteSpace(prov.VenueName)
                    ? prov.VenueName
                    : f.RarityTier;

                _visibleEntries.Add(new CatalogEntry
                {
                    ForgedItem = f,
                    PreviewId = "forged:" + f.Id.ToString("D"),
                    Name = f.Title,
                    Subtitle = $"1-of-1 {f.RarityTier} {ForgedItemTypes.Normalize(f.ItemType)} {dot} {venueTag}",
                    Description = f.LoreInscription,
                    ScopePill = $"1-of-1 {f.RarityTier}",
                    ScopePillColor = rarityCol,
                    SwatchPrimary = swatch,
                    RequiredEra = prov?.Era ?? 1,
                    Price = 0,
                });
            }
        }

        private ForgedGigProvenance ResolveEligibleForgeProvenance(PlayerAccountRecord? shopper, BandRecord? band)
        {
            if (_sessionForgeProvenanceOverride != null)
            {
                return _sessionForgeProvenanceOverride;
            }

            if (shopper != null)
            {
                return AccountContainer.GetLatestForgeProvenance(shopper.Id, band?.Id);
            }

            return new ForgedGigProvenance();
        }

        private static BandRecord? ResolveEffectiveShopBand(BandRecord? localBand)
        {
            if (YARG.Online.OnlineSessionManager.IsClient && YARG.Online.OnlineSessionManager.ActiveBandSnapshot != null)
            {
                var snap = YARG.Online.OnlineSessionManager.ActiveBandSnapshot;
                int localEra = localBand?.CurrentEra ?? 1;
                long localFans = localBand?.TotalFans ?? 0L;
                return new BandRecord
                {
                    Id = localBand?.Id ?? Guid.Empty,
                    BandName = snap.BandName,
                    CurrentEra = Math.Max(localEra, snap.CurrentEra),
                    TotalFans = Math.Max(localFans, snap.TotalFans),
                    ActiveTourId = !string.IsNullOrWhiteSpace(snap.ActiveTourId)
                        ? snap.ActiveTourId
                        : (localBand?.ActiveTourId ?? string.Empty),
                    ActiveTourName = !string.IsNullOrWhiteSpace(snap.ActiveTourName)
                        ? snap.ActiveTourName
                        : (localBand?.ActiveTourName ?? string.Empty),
                };
            }

            return localBand;
        }

        private static void ResolveBandTourContext(
            BandRecord? band,
            Guid shopperAccountId,
            out TourDefinition? activeTour,
            out HashSet<string> completedTourIds,
            out string? activeTourTag,
            out HashSet<string> completedTourTags)
        {
            activeTour = YARG.Online.OnlineSessionManager.IsClient && YARG.Online.OnlineSessionManager.ActiveReplicatedDynamicTour != null
                ? YARG.Online.OnlineSessionManager.ActiveReplicatedDynamicTour
                : (band != null ? AccountContainer.TryRestoreActiveTour(band) : null);
            completedTourIds = band != null && band.Id != Guid.Empty
                ? AccountContainer.GetBandCompletedTourIds(band.Id)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            completedTourTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            activeTourTag = null;

            if (shopperAccountId != Guid.Empty)
            {
                foreach (var accTourId in AccountContainer.GetAccountCompletedTourIds(shopperAccountId))
                {
                    completedTourIds.Add(accTourId);
                }
                foreach (var accTag in AccountContainer.GetAccountUnlockedShopTags(shopperAccountId))
                {
                    completedTourTags.Add(accTag);
                }
            }

            if (YARG.Online.OnlineSessionManager.IsClient && YARG.Online.OnlineSessionManager.ActiveBandSnapshot != null)
            {
                var snap = YARG.Online.OnlineSessionManager.ActiveBandSnapshot;
                if (!string.IsNullOrWhiteSpace(snap.ActiveTourTag))
                {
                    activeTourTag = snap.ActiveTourTag;
                }
                foreach (var tid in snap.CompletedTourIds)
                {
                    if (!string.IsNullOrWhiteSpace(tid)) completedTourIds.Add(tid);
                }
                foreach (var tag in snap.CompletedTourTags)
                {
                    if (!string.IsNullOrWhiteSpace(tag)) completedTourTags.Add(tag);
                }
            }

            if (band == null) return;

            if (string.IsNullOrWhiteSpace(activeTourTag))
            {
                if (activeTour != null)
                {
                    activeTourTag = CombineTourTags(activeTour);
                }
                else if (!string.IsNullOrWhiteSpace(band.ActiveTourId))
                {
                    activeTour = TourSessionManager.GetOrRebuildTourIndex().GetTour(band.ActiveTourId);
                    activeTourTag = activeTour != null ? CombineTourTags(activeTour) : null;
                    if (string.IsNullOrWhiteSpace(activeTourTag))
                    {
                        if (band.ActiveTourId.StartsWith("artist_", StringComparison.OrdinalIgnoreCase)) activeTourTag = "artist_cover,dynamic_tribute";
                        else if (band.ActiveTourId.StartsWith("genre_", StringComparison.OrdinalIgnoreCase)) activeTourTag = "genre_master";
                        else if (band.ActiveTourId.StartsWith("decade_", StringComparison.OrdinalIgnoreCase)) activeTourTag = band.ActiveTourId;
                    }
                }
            }

            foreach (var cid in completedTourIds)
            {
                var tour = TourSessionManager.TourCatalog.GetTour(cid)
                    ?? TourSessionManager.GetOrRebuildTourIndex().GetTour(cid);
                if (tour != null)
                {
                    if (!string.IsNullOrWhiteSpace(tour.UnlockShopTag)) completedTourTags.Add(tour.UnlockShopTag!.Trim());
                    foreach (var tag in tour.Tags)
                    {
                        if (!string.IsNullOrWhiteSpace(tag)) completedTourTags.Add(tag.Trim());
                    }
                }
                else
                {
                    if (cid.StartsWith("artist_", StringComparison.OrdinalIgnoreCase))
                    {
                        completedTourTags.Add("artist_cover");
                        completedTourTags.Add("dynamic_tribute");
                    }
                    else if (cid.StartsWith("genre_", StringComparison.OrdinalIgnoreCase)) completedTourTags.Add("genre_master");
                    else if (cid.StartsWith("decade_", StringComparison.OrdinalIgnoreCase)) completedTourTags.Add(cid);
                }
            }
        }

        private static string CombineTourTags(TourDefinition? tour)
        {
            if (tour == null) return string.Empty;
            if (tour.Tags == null || tour.Tags.Count == 0) return tour.UnlockShopTag ?? string.Empty;
            return string.IsNullOrWhiteSpace(tour.UnlockShopTag)
                ? string.Join(",", tour.Tags)
                : $"{tour.UnlockShopTag},{string.Join(",", tour.Tags)}";
        }

        private void BindShowroomStage()
        {
            var entry = FocusedEntry;
            var shopper = CouchSessionService.GetActiveAccount();
            var band = ResolveEffectiveShopBand(CouchSessionService.GetActiveBand());
            string dot = MaterialTokens.MidDot();

            if (entry == null)
            {
                _captionTagTxt.text = "CONTEXTUAL GEAR SHOP";
                _heroNameTxt.text = _activeCategory == "ActiveTour" ? "Start a Tour for Exclusives" : "No Gear Available";
                _heroDescTxt.text = "Commit to any Classic, Genre, Decade, or Cover Band Tour in the Tour Catalog to unlock exclusive 3D guitars, custom highways, and collector enamel badges.";
                _visualStageHost.DestroyChildren();
                _finishChipsHost.DestroyChildren();
                _walletAfterTxt.text = string.Empty;
                _buyCta.Bind(new FretActionButtonProps("Next Category", FretButtonVariant.SecondaryTonal, null, () => CycleCategory(1)));
                return;
            }

            if (entry.IsForgeBlueprint)
            {
                BindForgeBlueprintStage(entry, shopper, band, dot);
                return;
            }

            if (entry.ForgedItem != null)
            {
                BindForgedItemStage(entry, entry.ForgedItem, shopper, dot);
                return;
            }

            var item = entry.LiveItem!;
            bool owned = shopper != null && AccountContainer.OwnsUnlock(shopper.Id, item.Category, item.Id);
            bool equipped = owned && shopper != null && IsItemEquipped(shopper, item);
            long wallet = shopper?.CurrencyBalance ?? 0L;

            ResolveBandTourContext(band, shopper?.Id ?? Guid.Empty, out var activeTour, out var completedTourIds, out string? activeTourTag, out var completedTourTags);
            var (activeTourGigsCleared, activeTourTotalGigs) = AccountContainer.GetActiveTourGigProgress(band, activeTour);
            string lockReason = string.Empty;
            bool unlockedToBuy = owned || ShopCatalog.IsItemUnlockedForBand(
                item, band, completedTourIds, activeTourTag, completedTourTags, out lockReason, activeTourGigsCleared, activeTourTotalGigs);
            int reqTourGigs = item.GetEffectiveRequiredTourGigs(activeTourTotalGigs);

            _captionTagTxt.text = equipped
                ? $"EQUIPPED {dot} {entry.ScopePill.ToUpperInvariant()}"
                : entry.ScopePill.ToUpperInvariant();
            _heroNameTxt.text = item.Name;
            _heroDescTxt.text = item.Description;

            RenderLiveVisualPreview(entry, shopper);

            _finishChipsHost.DestroyChildren();
            if (ShopCosmeticApplier.IsInstrumentCategory(item.Category))
            {
                AddFinishChip(_finishChipsHost, "Live 3D .yarginst", MaterialTokens.Primary);
                string roleChip = string.Equals(item.Category, "Bass", StringComparison.OrdinalIgnoreCase)
                    ? "5-Fret + Real Bass"
                    : string.Equals(item.Category, "Vocals", StringComparison.OrdinalIgnoreCase)
                        ? "Vocals + Harmony Mic"
                        : "5-Fret + Real Guitar 22";
                AddFinishChip(_finishChipsHost, roleChip, MaterialTokens.StageSage);
            }
            else if (ShopCosmeticApplier.IsCharacterCategory(item.Category))
            {
                AddFinishChip(_finishChipsHost, "Live 3D .yargchar", MaterialTokens.Primary);
                AddFinishChip(_finishChipsHost, "54-Bone Humanoid + IK", MaterialTokens.StageSage);
            }
            else if (ShopCosmeticApplier.IsVenueCategory(item.Category))
            {
                AddFinishChip(_finishChipsHost, "1080p Stage Venue", MaterialTokens.Primary);
                AddFinishChip(_finishChipsHost, "Live VenueLoader", MaterialTokens.StageSage);
            }
            else if (item.Highway != null && !string.IsNullOrWhiteSpace(item.Highway.BackgroundTexture))
            {
                AddFinishChip(_finishChipsHost, "1024x2048 Seamless Deck", MaterialTokens.Primary);
            }
            AddFinishChip(_finishChipsHost, "Permanent Locker", MaterialTokens.OnPrimaryContainer);
            AddFinishChip(_finishChipsHost, shopper != null ? $"Syncs to {shopper.DisplayName}" : "Account-Wide", MaterialTokens.OnSurfaceVariant);

            bool isVenueCat = ShopCosmeticApplier.IsVenueCategory(item.Category);
            bool isCharCat = ShopCosmeticApplier.IsCharacterCategory(item.Category);
            if (equipped)
            {
                _walletAfterTxt.text = isVenueCat
                    ? $"Equipped in VenueLoader {dot} Select to unequip"
                    : isCharCat
                        ? $"Equipped on Stage & <color=#7FD6A0><b>{shopper?.DisplayName}</b></color> {dot} Select to unequip"
                        : $"Equipped on <color=#7FD6A0><b>{shopper?.DisplayName}</b></color>";
                string equippedBtnLabel = isVenueCat
                    ? "Unequip Venue"
                    : isCharCat
                        ? "Unequip Character"
                        : "Equipped";
                _buyCta.Bind(new FretActionButtonProps(
                    equippedBtnLabel,
                    FretButtonVariant.SecondaryTonal,
                    null,
                    HandlePrimaryAction,
                    iconName: "check"));
            }
            else if (owned)
            {
                _walletAfterTxt.text = $"Owned in your locker {dot} Instant free equip";
                _buyCta.Bind(new FretActionButtonProps("Equip to Band", FretButtonVariant.PrimaryCyan, null, HandlePrimaryAction, iconName: "check"));
            }
            else if (!unlockedToBuy)
            {
                _walletAfterTxt.text = $"<color=#F5BC4E><b>{lockReason}</b></color> {dot} Price ${item.Price:N0}";
                string lockBtnLabel = reqTourGigs > 0
                    ? $"Clear {reqTourGigs} {(reqTourGigs == 1 ? "Gig" : "Gigs")} to Unlock"
                    : "Tour Locked";
                _buyCta.Bind(new FretActionButtonProps(lockBtnLabel, FretButtonVariant.SecondaryTonal, null, HandlePrimaryAction));
            }
            else if (wallet < item.Price)
            {
                long shortBy = item.Price - wallet;
                _walletAfterTxt.text = $"Need <color=#F26D63><b>${shortBy:N0}</b></color> more (Wallet ${wallet:N0})";
                _buyCta.Bind(new FretActionButtonProps($"Need ${item.Price:N0}", FretButtonVariant.DangerCrimson, null, HandlePrimaryAction));
            }
            else
            {
                long after = wallet - item.Price;
                _walletAfterTxt.text = $"Balance After Purchase: <color=#F6F3EC><b>${after:N0}</b></color>";
                _buyCta.Bind(new FretActionButtonProps($"Buy & Equip {dot} ${item.Price:N0}", FretButtonVariant.PrimaryCyan, null, HandlePrimaryAction, iconName: "shopping_bag"));
            }
        }

        private void RenderLiveVisualPreview(CatalogEntry entry, PlayerAccountRecord? shopper)
        {
            _visualStageHost.DestroyChildren();

            var item = entry.LiveItem;
            if (item == null) return;

            // 1. 3D .yarginst Guitar / Bass / Mic / .yargchar Character Studio Render OR 1920x1080 Stage Venue
            if (ShopCosmeticApplier.IsInstrumentCategory(item.Category) ||
                ShopCosmeticApplier.IsCharacterCategory(item.Category) ||
                ShopCosmeticApplier.IsVenueCategory(item.Category))
            {
                bool isVenue = ShopCosmeticApplier.IsVenueCategory(item.Category);
                string? texRelPath = isVenue ? item.GetEffectiveVenueBackdrop() : item.GetEffectivePreviewImage();
                var heroTex = ShopArtCache.GetTexture(texRelPath);
                if (heroTex != null)
                {
                    float aspect = heroTex.height > 0 ? (float) heroTex.width / heroTex.height : 16f / 9f;
                    float h = isVenue ? 330f : 370f;
                    float w = Mathf.Min(820f, h * aspect);
                    if (isVenue)
                    {
                        var art = MaterialLayout.CreateSdfArt(
                            _visualStageHost,
                            "VenueHeroArt",
                            radius: 26f,
                            texture: heroTex,
                            shadowSoftness: 32f,
                            shadowOffsetY: -14f,
                            shadowAlpha: 0.55f);
                        art.SetBorder(1.5f, MaterialTokens.PrimarySubtleRing);
                        MaterialLayout.SetLayout(art, width: w, height: h, flexW: 0f, flexH: 0f);
                    }
                    else
                    {
                        // Open 3D studio showcase floating directly over the GT7 basalt spotlight (zero card box!)
                        var rawRt = MaterialLayout.CreateChild(_visualStageHost, "GuitarHeroOpen3D");
                        MaterialLayout.SetLayout(rawRt, width: w, height: h, flexW: 0f, flexH: 0f);
                        var raw = rawRt.gameObject.AddComponent<RawImage>();
                        raw.texture = heroTex;
                        raw.color = Color.white;
                        raw.raycastTarget = false;
                    }
                    return;
                }
            }

            // 2. Custom Highway Deck Preview
            if (string.Equals(item.Category, "Highway", StringComparison.OrdinalIgnoreCase))
            {
                var pal = item.Highway ?? new ShopHighwayPalette();
                Color c1 = MaterialTokens.Hex(pal.Base1);
                Color c2 = MaterialTokens.Hex(pal.Base2);
                Color pat = MaterialTokens.Hex(pal.Pattern);
                Color sp = MaterialTokens.Hex(pal.StarPower);

                var customTex = ShopArtCache.GetTexture(item.GetEffectivePreviewImage() ?? pal.BackgroundTexture);
                if (customTex != null)
                {
                    var art = MaterialLayout.CreateSdfArt(
                        _visualStageHost,
                        "CustomHighwayDeck",
                        radius: 24f,
                        texture: customTex,
                        shadowSoftness: 28f,
                        shadowOffsetY: -12f,
                        shadowAlpha: 0.52f);
                    art.uvRect = new Rect(0f, 0.24f, 1f, 0.44f);
                    art.SetBorder(2.5f, sp);
                    MaterialLayout.SetLayout(art, width: 320f, height: 260f, flexW: 0f, flexH: 0f);
                }
                else
                {
                    var deck = MaterialLayout.CreateSdfSurface(
                        _visualStageHost,
                        "HighwayDeck",
                        c1,
                        radius: 24f,
                        borderColor: sp,
                        borderThickness: 2.5f,
                        shadowSoftness: 28f,
                        shadowOffsetY: -12f,
                        shadowAlpha: 0.50f).rectTransform;
                    MaterialLayout.SetLayout(deck, width: 320f, height: 250f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(deck, spacing: 12f, padding: new RectOffset(22, 22, 22, 22), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
                    for (int i = 0; i < 5; i++)
                    {
                        var lane = MaterialLayout.CreateSdfSurface(deck, $"L{i}", i % 2 == 0 ? MaterialTokens.WithAlpha(c2, 0.72f) : MaterialTokens.WithAlpha(pat, 0.52f), radius: 8f);
                        MaterialLayout.SetLayout(lane, width: 24f, flexW: 1f, flexH: 1f);
                    }
                }
                return;
            }

            // 3. Fret Gems Palette Preview
            if (string.Equals(item.Category, "ColorProfile", StringComparison.OrdinalIgnoreCase))
            {
                var gems = item.Gems ?? new ShopGemPalette();
                var list = new (string L, Color C)[]
                {
                    ("Green", MaterialTokens.Hex(gems.Green)),
                    ("Red", MaterialTokens.Hex(gems.Red)),
                    ("Yellow", MaterialTokens.Hex(gems.Yellow)),
                    ("Blue", MaterialTokens.Hex(gems.Blue)),
                    ("Orange", MaterialTokens.Hex(gems.Orange)),
                    ("Open", MaterialTokens.Hex(gems.Open)),
                    ("Star", MaterialTokens.Hex(gems.StarPower)),
                };

                var card = MaterialLayout.CreateSdfSurface(
                    _visualStageHost,
                    "GemsShowcaseCard",
                    MaterialTokens.GlassFloatingCard,
                    radius: 30f,
                    shadowSoftness: 28f,
                    shadowOffsetY: -12f,
                    shadowAlpha: 0.50f).rectTransform;
                MaterialLayout.SetLayout(card, height: 164f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(card, spacing: 18f, padding: new RectOffset(32, 32, 22, 22), align: TextAnchor.MiddleCenter);

                foreach (var g in list)
                {
                    var wrap = MaterialLayout.CreateChild(card, $"Gem_{g.L}");
                    MaterialLayout.SetLayout(wrap, width: 74f, height: 112f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddVLayout(wrap, spacing: 10f, align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);

                    var orb = MaterialLayout.CreateSdfPill(
                        wrap,
                        "Orb",
                        g.C,
                        borderColor: MaterialTokens.WithAlpha(Color.white, 0.55f),
                        borderThickness: 2f,
                        shadowSoftness: 14f,
                        shadowOffsetY: -4f,
                        shadowAlpha: 0.42f);
                    MaterialLayout.SetLayout(orb, width: 64f, height: 64f, flexW: 0f, flexH: 0f);

                    var lbl = MaterialLayout.CreateText(wrap, g.L, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
                    MaterialLayout.SetLayout(lbl, height: 20f);
                }
                return;
            }

            // 4. Cloisonne Enamel Flex Badge + Live Player Nameplate
            Color bCol = MaterialTokens.Hex(item.BadgeColor ?? "#F5BC4E");
            var badgeTex = ShopArtCache.GetTexture(item.BadgeIcon ?? item.GetEffectivePreviewImage());

            var showcaseRow = MaterialLayout.CreateChild(_visualStageHost, "BadgeShowcaseRow");
            MaterialLayout.SetLayout(showcaseRow, height: 190f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(showcaseRow, spacing: 26f, align: TextAnchor.MiddleCenter);

            if (badgeTex != null)
            {
                var pinCard = MaterialLayout.CreateSdfSurface(
                    showcaseRow,
                    "EnamelPinCard",
                    MaterialTokens.GlassFloatingCard,
                    radius: 26f,
                    borderColor: MaterialTokens.WithAlpha(bCol, 0.55f),
                    borderThickness: 2f,
                    shadowSoftness: 24f,
                    shadowOffsetY: -10f,
                    shadowAlpha: 0.50f).rectTransform;
                MaterialLayout.SetLayout(pinCard, width: 180f, height: 180f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(pinCard, align: TextAnchor.MiddleCenter);

                var pinRawRt = MaterialLayout.CreateChild(pinCard, "EnamelPinArt");
                MaterialLayout.SetLayout(pinRawRt, width: 152f, height: 152f, flexW: 0f, flexH: 0f);
                var pinRaw = pinRawRt.gameObject.AddComponent<RawImage>();
                pinRaw.texture = badgeTex;
                pinRaw.color = Color.white;
                pinRaw.raycastTarget = false;
            }

            var plate = MaterialLayout.CreateSdfSurface(
                showcaseRow,
                "HeroNameplate",
                MaterialTokens.GlassFloatingCard,
                radius: 28f,
                borderColor: MaterialTokens.WithAlpha(bCol, 0.45f),
                borderThickness: 1.5f,
                shadowSoftness: 24f,
                shadowOffsetY: -10f,
                shadowAlpha: 0.50f).rectTransform;
            MaterialLayout.SetLayout(plate, width: 460f, height: 136f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plate, spacing: 20f, padding: new RectOffset(26, 26, 0, 0), align: TextAnchor.MiddleLeft);

            var av = MaterialLayout.CreateSdfPill(plate, "Av", MaterialTokens.WithAlpha(bCol, 0.20f)).rectTransform;
            MaterialLayout.SetLayout(av, width: 72f, height: 72f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
            var avTxt = MaterialLayout.CreateDisplayText(av, MaterialTokens.BuildMonogram(shopper?.DisplayName), 30f, bCol, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(avTxt, width: 52f, height: 38f);

            var col = MaterialLayout.CreateChild(plate, "PlateCol");
            MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(col, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var nm = MaterialLayout.CreateDisplayText(col, shopper?.DisplayName ?? "Player 1", 30f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(nm, height: 36f, flexW: 1f, flexH: 0f);

            var badgePill = new BadgePill(fontSize: 14.5f, padX: 14, padY: 6, radius: MaterialTokens.RadiusFullPill);
            badgePill.Mount(col);
            badgePill.Bind(new BadgePillProps(item.BadgeTag ?? item.Name, MaterialTokens.WithAlpha(bCol, 0.20f), bCol));
        }

        private void BindForgeBlueprintStage(
            CatalogEntry entry,
            PlayerAccountRecord? shopper,
            BandRecord? band,
            string dot)
        {
            var prov = ResolveEligibleForgeProvenance(shopper, band);
            string rarity = AiForgeService.DetermineRarityTier(prov);
            Color rarityCol = string.Equals(rarity, "Legendary", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rarity, "Mythic", StringComparison.OrdinalIgnoreCase)
                ? MaterialTokens.OnPrimaryContainer
                : MaterialTokens.Primary;
            int tokens = shopper?.ForgeTokens ?? 0;

            _captionTagTxt.text = $"AI FORGE STUDIO {dot} {rarity.ToUpperInvariant()} TIER";
            _heroNameTxt.text = ForgedItemTypes.GetDisplayLabel(entry.BlueprintItemType);
            _heroDescTxt.text = entry.Description;

            _visualStageHost.DestroyChildren();
            var card = MaterialLayout.CreateSdfSurface(
                _visualStageHost,
                "ProvenanceSeedCard",
                MaterialTokens.GlassFloatingCard,
                radius: 28f,
                borderColor: MaterialTokens.WithAlpha(rarityCol, 0.45f),
                borderThickness: 1.5f,
                shadowSoftness: 28f,
                shadowOffsetY: -12f,
                shadowAlpha: 0.52f).rectTransform;
            MaterialLayout.SetLayout(card, width: 720f, height: 224f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 10f, padding: new RectOffset(28, 28, 22, 22), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var kicker = MaterialLayout.CreateText(card, "ELIGIBLE GIG PROVENANCE SEED", 13f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true);
            kicker.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(kicker, height: 18f);

            var venueTitle = MaterialLayout.CreateDisplayText(card, $"{prov.BandName} at {prov.VenueName} (Era {Math.Max(1, prov.Era)})", 26f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(venueTitle, height: 32f, flexW: 1f, flexH: 0f);

            var setTxt = MaterialLayout.CreateText(card, $"Setlist: {prov.FormatSetlistLine(3)}", 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(setTxt, height: 22f, flexW: 1f, flexH: 0f);

            string statsLine = $"Performance: <color=#F5BC4E><b>{prov.AverageStars:0.0} Stars</b></color> {dot} <color=#7FD6A0><b>{prov.DisplayAccuracyPercent:0}% Accuracy</b></color> {dot} {prov.DominantInstrument}";
            var statsTxt = MaterialLayout.CreateText(card, statsLine, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(statsTxt, height: 21f, flexW: 1f, flexH: 0f);

            MaterialLayout.CreateDivider(card, MaterialTokens.OutlineVariant);

            var perkNote = MaterialLayout.CreateText(
                card,
                $"Rolls {(rarity == ForgedRarityTiers.Signature ? "1" : "2")} capped Tour-only perk(s) (+10% to +15% Tour Cash / Fans) {dot} 0% Quickplay effect",
                13.5f,
                MaterialTokens.StageSage,
                FontWeight.SemiBold);
            MaterialLayout.SetLayout(perkNote, height: 20f, flexW: 1f, flexH: 0f);

            _finishChipsHost.DestroyChildren();
            AddFinishChip(_finishChipsHost, $"1-of-1 {rarity}", rarityCol);
            AddFinishChip(_finishChipsHost, $"Auto-Equip: {(_autoEquipOnForge ? "On" : "Off")}", MaterialTokens.StageSage);
            AddFinishChip(_finishChipsHost, "Saved Locally (.png + SQLite)", MaterialTokens.OnSurfaceVariant);

            if (tokens >= 1)
            {
                _walletAfterTxt.text = $"Forge Tokens After Craft: <color=#F5BC4E><b>{tokens - 1} FT</b></color>";
                _buyCta.Bind(new FretActionButtonProps("Forge 1-of-1 Gear · 1 FT", FretButtonVariant.PrimaryCyan, null, HandlePrimaryAction, iconName: "auto_awesome"));
            }
            else
            {
                _walletAfterTxt.text = "Clear a Headliner, Tour, or Wager Gig to earn 1 Forge Token";
                _buyCta.Bind(new FretActionButtonProps("Need 1 Forge Token", FretButtonVariant.SecondaryTonal, null, HandlePrimaryAction));
            }
        }

        private void BindForgedItemStage(
            CatalogEntry entry,
            ForgedItemRecord item,
            PlayerAccountRecord? shopper,
            string dot)
        {
            Color primaryCol = MaterialTokens.Hex(item.PrimaryColorHex);
            Color accentCol = MaterialTokens.Hex(item.AccentColorHex);
            bool eq = item.IsEquipped;

            _captionTagTxt.text = eq
                ? $"1-OF-1 {item.RarityTier.ToUpperInvariant()} {dot} EQUIPPED"
                : $"1-OF-1 {item.RarityTier.ToUpperInvariant()} ARTIFACT";
            _heroNameTxt.text = item.Title;
            _heroDescTxt.text = item.LoreInscription;

            _visualStageHost.DestroyChildren();
            var forgedTex = ShopArtCache.GetPersistentTexture(item.AssetRelativePath);
            if (forgedTex != null)
            {
                string normType = ForgedItemTypes.Normalize(item.ItemType);
                float w = normType == ForgedItemTypes.Highway ? 280f : normType == ForgedItemTypes.Badge ? 210f : 440f;
                float h = normType == ForgedItemTypes.Highway ? 250f : normType == ForgedItemTypes.Badge ? 210f : 250f;
                var art = MaterialLayout.CreateSdfArt(
                    _visualStageHost,
                    "ForgedArtifactArt",
                    radius: 26f,
                    texture: forgedTex,
                    shadowSoftness: 28f,
                    shadowOffsetY: -12f,
                    shadowAlpha: 0.54f);
                art.SetBorder(2f, accentCol);
                MaterialLayout.SetLayout(art, width: w, height: h);
            }

            _finishChipsHost.DestroyChildren();
            var perks = ForgedPerkEvaluator.GetItemPerkBadges(item);
            foreach (string p in perks)
            {
                AddFinishChip(_finishChipsHost, p, primaryCol);
            }
            AddFinishChip(_finishChipsHost, "Tour Mode Only", MaterialTokens.OnSurfaceVariant);

            if (eq)
            {
                _walletAfterTxt.text = $"Equipped on <color=#7FD6A0><b>{shopper?.DisplayName}</b></color> {dot} Select to unequip";
                _buyCta.Bind(new FretActionButtonProps("Unequip 1-of-1", FretButtonVariant.SecondaryTonal, null, HandlePrimaryAction));
            }
            else
            {
                _walletAfterTxt.text = $"1-of-1 Signature Artifact {dot} Instant free equip";
                _buyCta.Bind(new FretActionButtonProps("Equip 1-of-1 Gear", FretButtonVariant.PrimaryCyan, null, HandlePrimaryAction, iconName: "check"));
            }
        }

        private static void AddFinishChip(RectTransform parent, string label, Color color)
        {
            var pill = new BadgePill(fontSize: 13.5f, padX: 14, padY: 5, radius: MaterialTokens.RadiusFullPill, weight: FontWeight.SemiBold);
            pill.Mount(parent);
            pill.Bind(new BadgePillProps(label, MaterialTokens.SurfaceContainer, color));
        }

        private void BindFooter()
        {
            var entry = FocusedEntry;
            string backLabel = _openedFromActiveTour ? "Back to Tour" : "Main Menu";
            string greenLabel = entry != null && entry.IsForgeBlueprint
                ? "Forge (1 FT)"
                : entry != null && entry.ForgedItem != null
                    ? (entry.ForgedItem.IsEquipped ? "Unequip" : "Equip")
                    : "Buy & Equip";
            string orangeLabel = entry != null && entry.IsForgeBlueprint
                ? $"Auto-Equip: {(_autoEquipOnForge ? "On" : "Off")}"
                : "Reset Defaults";

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, greenLabel, OnFretGreen),
                    new FretHintItem(MaterialTokens.FretRedFill, backLabel, OnFretRed),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Switch Shopper", OnFretYellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Category", OnFretBlue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, orangeLabel, OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta) => _itemSpine.MoveFocus(delta);
        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            MaterialLayout.ResetHoverGuardForNewScreen();
            _itemSpine.MoveFocus(direction);
            return true;
        }
        protected override void OnNavigateHorizontal(int delta) => CycleCategory(delta);
        protected override void OnFretGreen() => HandlePrimaryAction();
        protected override void OnFretYellow()
        {
            CouchSessionService.CycleActiveAccount(1);
            RefreshScreen();
        }
        protected override void OnFretBlue() => CycleCategory(1);
        protected override void OnFretOrange()
        {
            if (FocusedEntry != null && FocusedEntry.IsForgeBlueprint)
            {
                _autoEquipOnForge = !_autoEquipOnForge;
                ToastManager.ToastInformation($"AI Forge Auto-Equip: {(_autoEquipOnForge ? "On" : "Off")}");
                BindShowroomStage();
                BindFooter();
                return;
            }

            var shopper = CouchSessionService.GetActiveAccount();
            if (shopper == null) return;
            ShopCosmeticApplier.ResetAccountCosmeticsToDefault(shopper.Id);
            AccountContainer.SetEquippedBadge(shopper.Id, null);
            ToastManager.ToastInformation($"Reset highways, fret gems, 3D instruments, forged gear & badge to defaults for {shopper.DisplayName}.");
            RefreshScreen();
        }

        private void OnCategorySelected(string catId)
        {
            string norm = NormalizeCategoryFilterId(catId);
            if (string.Equals(_activeCategory, norm, StringComparison.OrdinalIgnoreCase)) return;
            _activeCategory = norm;
            _lastFocusedItemId = null;
            RefreshScreen();
        }

        private void CycleCategory(int delta)
        {
            if (_activeFilterTabs.Count == 0) return;
            int idx = _activeFilterTabs.FindIndex(c => string.Equals(c.Id, _activeCategory, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) idx = 0;
            int next = ((idx + delta) % _activeFilterTabs.Count + _activeFilterTabs.Count) % _activeFilterTabs.Count;
            OnCategorySelected(_activeFilterTabs[next].Id);
        }

        private void HandlePrimaryAction()
        {
            var entry = FocusedEntry;
            var shopper = CouchSessionService.GetActiveAccount();
            if (entry == null || shopper == null) return;

            var band = CouchSessionService.GetActiveBand();

            if (entry.IsForgeBlueprint)
            {
                var prov = ResolveEligibleForgeProvenance(shopper, band);
                var outcome = AccountContainer.TryForgeSignatureItem(
                    shopper.Id,
                    band?.Id ?? Guid.Empty,
                    entry.BlueprintItemType,
                    prov,
                    autoEquip: _autoEquipOnForge);

                if (!outcome.Succeeded || outcome.Item == null)
                {
                    ToastManager.ToastWarning(outcome.ErrorMessage);
                    return;
                }

                ShopArtCache.InvalidatePersistentTexture(outcome.Item.AssetRelativePath);
                if (_autoEquipOnForge)
                {
                    ShopCosmeticApplier.ApplyForgedItemToAccount(shopper.Id, outcome.Item, out _);
                }

                _sessionForgeProvenanceOverride = null;
                _lastFocusedItemId = "forged:" + outcome.Item.Id.ToString("D");
                ToastManager.ToastSuccess($"Forged 1-of-1 {outcome.Item.RarityTier}: {outcome.Item.Title}!");
                RefreshScreen();
                return;
            }

            if (entry.ForgedItem != null)
            {
                var fItem = entry.ForgedItem;
                string fStatus;
                bool ok = fItem.IsEquipped
                    ? ShopCosmeticApplier.UnequipForgedItemFromAccount(shopper.Id, fItem, out fStatus)
                    : ShopCosmeticApplier.ApplyForgedItemToAccount(shopper.Id, fItem, out fStatus);

                if (ok)
                {
                    ToastManager.ToastSuccess(fStatus);
                }
                else if (!string.IsNullOrWhiteSpace(fStatus))
                {
                    ToastManager.ToastWarning(fStatus);
                }

                RefreshScreen();
                return;
            }

            var item = entry.LiveItem!;
            var effectiveBand = ResolveEffectiveShopBand(band);
            int bandEra = effectiveBand?.CurrentEra ?? 1;
            ResolveBandTourContext(effectiveBand, shopper.Id, out var activeTour, out var completedTourIds, out string? activeTourTag, out var completedTourTags);

            bool owned = AccountContainer.OwnsUnlock(shopper.Id, item.Category, item.Id);
            if (owned && ShopCosmeticApplier.IsVenueCategory(item.Category) && IsItemEquipped(shopper, item))
            {
                if (ShopCosmeticApplier.UnequipVenueBackdrop(item, out string unequipStatus))
                {
                    ToastManager.ToastInformation(unequipStatus);
                }
                RefreshScreen();
                return;
            }

            if (owned && ShopCosmeticApplier.IsCharacterCategory(item.Category) && IsItemEquipped(shopper, item))
            {
                if (ShopCosmeticApplier.UnequipCharacterFromAccount(shopper.Id, item, out string unequipCharStatus))
                {
                    ToastManager.ToastInformation(unequipCharStatus);
                }
                RefreshScreen();
                return;
            }

            if (!owned)
            {
                if (!AccountContainer.PurchaseShopItem(shopper.Id, bandEra, item, out string err, out var newlyUnlocked, effectiveBand, activeTourTag, completedTourTags, completedTourIds, activeTour))
                {
                    ToastManager.ToastWarning(err);
                    return;
                }

                ToastManager.ToastSuccess($"Purchased {item.Name} for ${item.Price:N0}!");
                if (newlyUnlocked.Count > 0)
                {
                    ToastManager.ToastSuccess($"Achievement Unlocked: {newlyUnlocked[0].Name}!");
                }
            }

            if (ShopCosmeticApplier.ApplyItemToAccount(shopper.Id, item, out string status))
            {
                ToastManager.ToastSuccess(status);
            }

            RefreshScreen();
        }

        private static bool IsItemEquipped(PlayerAccountRecord shopper, ShopItemDefinition item)
        {
            if (string.Equals(item.Category, "Badge", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(shopper.EquippedBadgeId, item.Id, StringComparison.OrdinalIgnoreCase);
            }

            if (ShopCosmeticApplier.IsVenueCategory(item.Category))
            {
                return ShopCosmeticApplier.IsVenueEquipped(item);
            }

            if (ShopCosmeticApplier.IsCharacterCategory(item.Category))
            {
                return ShopCosmeticApplier.IsCharacterEquipped(shopper.Id, item);
            }

            if (ShopCosmeticApplier.IsInstrumentCategory(item.Category) &&
                ShopCosmeticApplier.TryGetInstrumentRole(item, out var role) &&
                ShopCosmeticApplier.GetInstalledInstrumentIdentifier(item) is { } expectedId)
            {
                var globalInst = InstrumentRegistry.GetGlobalInstrument(role);
                if (globalInst is { Source: CustomInstrumentSource.LocalFile } gi &&
                    string.Equals(gi.Identifier, expectedId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                foreach (var profile in PlayerContainer.Profiles)
                {
                    if (profile.IsBot) continue;
                    if (AccountContainer.GetActiveAccountId(profile.Id) != shopper.Id &&
                        AccountContainer.GetDefaultAccountId(profile.Id) != shopper.Id)
                    {
                        continue;
                    }

                    var profInst = ProfileCustomization.GetInstrument(profile, role);
                    if (profInst is { Source: CustomInstrumentSource.LocalFile } pi &&
                        string.Equals(pi.Identifier, expectedId, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }

                return false;
            }

            Guid presetId = item.GetDeterministicPresetGuid();
            foreach (var profile in PlayerContainer.Profiles)
            {
                if (profile.IsBot) continue;
                if (AccountContainer.GetActiveAccountId(profile.Id) != shopper.Id &&
                        AccountContainer.GetDefaultAccountId(profile.Id) != shopper.Id)
                {
                    continue;
                }

                if (string.Equals(item.Category, "Highway", StringComparison.OrdinalIgnoreCase) && profile.HighwayPreset == presetId)
                {
                    return true;
                }

                if (string.Equals(item.Category, "ColorProfile", StringComparison.OrdinalIgnoreCase) && profile.ColorProfile == presetId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
