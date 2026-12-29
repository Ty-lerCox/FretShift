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
using YARG.UI.Material10Ft;
using YARG.Venue.Instruments;

namespace YARG.Tour.UI
{
    /// <summary>
    /// 10-Foot Guitar Material Screen 05B ("Contextual Tour-Gated Gear Shop"):
    /// Live [YELLOW] Couch Shopper Switcher, Active Tour Banner Pill, [BLUE] Contextual Filter Rail
    /// (Active Tour Exclusives, 3D Guitars &amp; Bass, Highways, Fret Gems, Badges, Owned Locker),
    /// quiet 1D left strum rail displaying ONLY relevant / unlocked / owned gear (zero unrelated tour clutter
    /// and zero fake placeholders), 65% Studio Showroom Stage (1600x900 3D guitar heroes, seamless custom
    /// textured highways, 5-gem strips, cloisonne enamel pins), and instant buy + equip to linked band profiles.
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
            public Color ScopePillColor = MaterialTokens.Cyan;
            public Color SwatchPrimary = MaterialTokens.Cyan;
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
            if (string.Equals(clean, "Venues", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(clean, "VenueBackdrop", StringComparison.OrdinalIgnoreCase)) return "Venue";
            return clean;
        }

        private static bool _openFromActiveTourPending;
        private static bool _openAiForgePending;

        /// <summary>
        /// Signals Screen 05B to open directly onto the Active Tour Exclusives filter and show
        /// "[RED] Back to Active Tour" when launched from Screen 03D.
        /// </summary>
        public static void RequestOpenFromActiveTour()
        {
            _openFromActiveTourPending = true;
        }

        /// <summary>
        /// Signals Screen 05B to open directly onto the Milestone 6 ★ AI Forge tab.
        /// </summary>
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
        private RectTransform _shopperStripHost = null!;
        private RectTransform _activeTourPill = null!;
        private TextMeshProUGUI _activeTourPillTxt = null!;
        private TextMeshProUGUI _walletValTxt = null!;
        private TextMeshProUGUI _forgeValTxt = null!;
        private TextMeshProUGUI _eraValTxt = null!;
        private PivotPillRail _categoryRail = null!;
        private SplitStageLayout _split = null!;
        private StrumSpineList _itemSpine = null!;

        // Right 65% Showroom Stage elements
        private BadgePill _stageBadge = null!;
        private TextMeshProUGUI _comboPillTxt = null!;
        private RectTransform _visualStageHost = null!;
        private TextMeshProUGUI _heroNameTxt = null!;
        private TextMeshProUGUI _heroDescTxt = null!;
        private RectTransform _finishChipsHost = null!;
        private TextMeshProUGUI _walletAfterTxt = null!;
        private FretActionButton _buyCta = null!;

        private string _activeCategory = "Guitars";
        private string? _lastFocusedItemId;
        private bool _openedFromActiveTour;
        private bool _autoEquipOnForge = true;
        private ForgedGigProvenance? _sessionForgeProvenanceOverride;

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
                TopBarHeight = 66f,
                SubBarHeight = 48f,
                ShowSubBar = true,
                FooterHeight = 52f,
                HorizontalPadding = 36f,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.04f,
            });
            _shell.Mount(host);

            MountTopBar(_shell.TopBarSlot);

            var catBg = _shell.SubBarSlot.gameObject.AddComponent<Image>();
            catBg.color = MaterialTokens.Hex("#11192B", 0.62f);
            catBg.raycastTarget = false;

            _categoryRail = new PivotPillRail(padX: 36);
            _categoryRail.Mount(_shell.SubBarSlot);
            _categoryRail.TabSelected += OnCategorySelected;

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 470f,
                Gap = 28f,
                Padding = new RectOffset(36, 36, 12, 16),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(32, 32, 22, 22),
                StageSpacing = 14f,
                StageRadius = 22,
            });
            _split.Mount(_shell.BodySlot);

            _itemSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 84f,
                Spacing = 8f,
                TitleFontSize = 19.5f,
                SubtitleFontSize = 13.5f,
                RowRadius = 14,
                RowPadX = 18,
                UnfocusedAlpha = 0.72f,
            });
            _itemSpine.Mount(_split.LeftSlot);
            _itemSpine.SelectionChanged += _ =>
            {
                _lastFocusedItemId = FocusedEntry?.PreviewId;
                BindShowroomStage();
            };
            _itemSpine.ItemConfirmed += _ => HandlePrimaryAction();

            MountShowroomStage(_split.StageCard!.Root);
        }

        private void MountTopBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "ShopTopBar");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 12f, padding: new RectOffset(36, 36, 0, 0), align: TextAnchor.MiddleLeft);

            var markSprite = FretShiftBranding.GetMarkSprite();
            if (markSprite != null)
            {
                var markGo = MaterialLayout.CreateChild(bar, "FretShiftMark");
                MaterialLayout.SetLayout(markGo, width: 28f, height: 28f, flexW: 0f, flexH: 0f);
                var markImg = markGo.gameObject.AddComponent<Image>();
                markImg.sprite = markSprite;
                markImg.preserveAspect = true;
                markImg.raycastTarget = false;
            }

            var title = MaterialLayout.CreateText(bar, "GEAR SHOP", 34f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            title.characterSpacing = 1.8f;
            MaterialLayout.SetLayout(title, height: MaterialLayout.SafeLineHeight(34f), flexW: 0f, flexH: 0f);

            var shopperPillWrap = MaterialLayout.CreatePanel(bar, "ShopperStrip", MaterialTokens.BgTonal, radius: 18);
            MaterialLayout.SetLayout(shopperPillWrap, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(shopperPillWrap, spacing: 6f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateFretDot(shopperPillWrap, MaterialTokens.Gold, width: 15f, height: 10f);

            _shopperStripHost = MaterialLayout.CreateChild(shopperPillWrap, "ShopperTabs");
            MaterialLayout.SetLayout(_shopperStripHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_shopperStripHost, spacing: 5f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            // Active Tour Context Banner Pill (gold-accented, visible while band is on tour!)
            _activeTourPill = MaterialLayout.CreatePanel(bar, "ActiveTourBannerPill", MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.12f), radius: 16, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.45f), borderThickness: 1);
            MaterialLayout.SetLayout(_activeTourPill, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_activeTourPill, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _activeTourPillTxt = MaterialLayout.CreateText(_activeTourPill, string.Empty, 12.5f, MaterialTokens.Gold, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_activeTourPillTxt, height: 18f, flexW: 0f, flexH: 0f);
            _activeTourPill.gameObject.SetActive(false);

            MountInlineStat(bar, "WALLET", MaterialTokens.Emerald, out _walletValTxt);
            MountInlineStat(bar, "FORGE", MaterialTokens.Gold, out _forgeValTxt);
            MountInlineStat(bar, "ERA", MaterialTokens.Cyan, out _eraValTxt);
        }

        private static void MountInlineStat(RectTransform parent, string label, Color valColor, out TextMeshProUGUI valTxt)
        {
            var wrap = MaterialLayout.CreateChild(parent, $"Stat_{label}");
            MaterialLayout.SetLayout(wrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(wrap, spacing: 7f, padding: new RectOffset(6, 0, 0, 0), align: TextAnchor.MiddleRight);

            var k = MaterialLayout.CreateText(wrap, label, 12.5f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(k, height: 18f, flexW: 0f, flexH: 0f);

            valTxt = MaterialLayout.CreateText(wrap, "-", 20f, valColor, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(valTxt, height: MaterialLayout.SafeLineHeight(20f), flexW: 0f, flexH: 0f);
        }

        private void MountShowroomStage(RectTransform stageRoot)
        {
            var top = MaterialLayout.CreateChild(stageRoot, "ShowroomTop");
            MaterialLayout.SetLayout(top, height: 32f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 12f, align: TextAnchor.MiddleLeft);

            _stageBadge = new BadgePill(fontSize: MaterialTokens.TypeFloor, padX: 13, padY: 5, radius: 14);
            _stageBadge.Mount(top);

            MaterialLayout.CreateSpacer(top, flexW: true);

            var comboWrap = MaterialLayout.CreatePanel(top, "ComboPill", MaterialTokens.BgWell, radius: 14);
            MaterialLayout.SetLayout(comboWrap, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(comboWrap, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _comboPillTxt = MaterialLayout.CreateText(comboWrap, string.Empty, 13f, MaterialTokens.TextSecondary, FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_comboPillTxt, height: 20f, flexW: 0f, flexH: 0f);

            // Live Visual Preview Stage (254px dark spotlight box)
            _visualStageHost = MaterialLayout.CreatePanel(stageRoot, "LiveVisualStage", MaterialTokens.Hex("#070C1B"), radius: 18);
            MaterialLayout.SetLayout(_visualStageHost, height: 254f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_visualStageHost, spacing: 10f, padding: new RectOffset(24, 24, 14, 14), align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);

            MaterialLayout.CreateSpacer(stageRoot, flexH: true);

            // Bottom Meta + Buy CTA Panel
            var bottomRow = MaterialLayout.CreateChild(stageRoot, "ItemMetaRow");
            MaterialLayout.SetLayout(bottomRow, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(bottomRow, spacing: 22f, align: TextAnchor.LowerLeft, expandWidth: false, expandHeight: false);

            var leftMeta = MaterialLayout.CreateChild(bottomRow, "LeftMeta");
            MaterialLayout.SetLayout(leftMeta, width: 0f, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(leftMeta, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _heroNameTxt = MaterialLayout.CreateText(leftMeta, string.Empty, 32f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            _heroNameTxt.characterSpacing = 0.8f;
            MaterialLayout.SetLayout(_heroNameTxt, height: MaterialLayout.SafeLineHeight(32f), flexW: 1f, flexH: 0f);

            _heroDescTxt = MaterialLayout.CreateText(leftMeta, string.Empty, 15f, MaterialTokens.TextSecondary, FontWeight.Regular, wrap: true);
            MaterialLayout.SetLayout(_heroDescTxt, flexW: 1f, flexH: 0f, minH: 40f);

            _finishChipsHost = MaterialLayout.CreateChild(leftMeta, "FinishChips");
            MaterialLayout.SetLayout(_finishChipsHost, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_finishChipsHost, spacing: 8f, align: TextAnchor.MiddleLeft);

            var buyCol = MaterialLayout.CreateChild(bottomRow, "BuyPanel");
            MaterialLayout.SetLayout(buyCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(buyCol, spacing: 9f, align: TextAnchor.LowerRight, expandWidth: false, expandHeight: false);

            _walletAfterTxt = MaterialLayout.CreateText(buyCol, string.Empty, 14f, MaterialTokens.TextSecondary, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_walletAfterTxt, height: 20f, flexW: 0f, flexH: 0f);

            _buyCta = new FretActionButton(height: 56f, fontSize: 21f, padX: 22, minWidth: 250f);
            _buyCta.Mount(buyCol);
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
            string star = MaterialTokens.StarGlyph();

            var ownedIds = shopper != null
                ? AccountContainer.GetOwnedUnlockItemIds(shopper.Id)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ResolveBandTourContext(band, shopper?.Id ?? Guid.Empty, out var activeTour, out var completedTourIds, out string? activeTourTag, out var completedTourTags);
            var activeExclusives = TourSessionManager.ShopCatalog.GetActiveTourExclusiveItems(
                band, completedTourIds, activeTourTag, completedTourTags);

            // If ActiveTour tab has 0 items and user didn't explicitly pick it, default cleanly to 3D Guitars & Bass
            if (string.Equals(_activeCategory, "ActiveTour", StringComparison.OrdinalIgnoreCase) && activeExclusives.Count == 0 && activeTour == null)
            {
                _activeCategory = "Guitars";
            }

            // 1. Top Bar Shopper Switcher + Active Tour Context Pill + Wallet Stats
            _shopperStripHost.DestroyChildren();
            foreach (var entry in seats.Take(4))
            {
                bool active = shopper != null && entry.Account.Id == shopper.Id;
                var tab = MaterialLayout.CreatePanel(
                    _shopperStripHost,
                    $"Shopper_{entry.Account.DisplayName}",
                    active ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.20f) : Color.clear,
                    radius: 14,
                    borderColor: active ? MaterialTokens.Cyan : null,
                    borderThickness: active ? 2 : 0,
                    raycastTarget: true);
                MaterialLayout.SetLayout(tab, height: 24f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(tab, spacing: 5f, padding: new RectOffset(9, 9, 0, 0), align: TextAnchor.MiddleCenter);

                if (active) MaterialLayout.CreateStatusDot(tab, MaterialTokens.Cyan, size: 6f);

                string label = active ? entry.Account.DisplayName : entry.Account.DisplayName;
                var txt = MaterialLayout.CreateText(tab, label, 13f, active ? Color.white : MaterialTokens.TextSecondary, active ? FontWeight.Bold : FontWeight.Medium, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(txt, height: 18f, flexW: 0f, flexH: 0f);

                Guid capturedId = entry.Account.Id;
                MaterialLayout.MakeInteractive(tab, () =>
                {
                    CouchSessionService.SetActiveAccount(capturedId);
                    RefreshScreen();
                });
            }

            if (activeTour != null)
            {
                _activeTourPill.gameObject.SetActive(true);
                string shortTour = activeTour.Name.Length > 26 ? activeTour.Name.Substring(0, 24) + "..." : activeTour.Name;
                _activeTourPillTxt.text = $"{star} ON TOUR: {shortTour} ({activeExclusives.Count} EXCLUSIVES)";
            }
            else
            {
                _activeTourPill.gameObject.SetActive(false);
            }

            _walletValTxt.text = $"${shopper?.CurrencyBalance ?? 0L:N0}";
            _forgeValTxt.text = $"{shopper?.ForgeTokens ?? 0} FT";
            _eraValTxt.text = $"{bandEra} {dot} {ShortTransport(eraInfo.TransportName)}";

            // 2. [BLUE] Contextual Filter Rail (05B + Milestone 6 ★ AI Forge + Dynamic Bass / Mics / Venues)
            int forgeTokens = shopper?.ForgeTokens ?? 0;
            var forgedOwned = shopper != null ? AccountContainer.GetForgedItems(shopper.Id) : new List<ForgedItemRecord>();
            int ownedShopCount = TourSessionManager.ShopCatalog.Items.Count(i => ownedIds.Contains(i.Id)) + forgedOwned.Count;

            var visibleBass = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Bass");
            var visibleMics = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Vocals");
            var visibleVenues = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Venue");

            _activeFilterTabs.Clear();
            _activeFilterTabs.Add(("ActiveTour", $"{star} Active Tour ({activeExclusives.Count})", true));
            _activeFilterTabs.Add(("AiForge", $"{star} AI Forge ({forgeTokens} FT)", false));
            _activeFilterTabs.Add(("Guitars", "Guitars", false));
            if (visibleBass.Count > 0) _activeFilterTabs.Add(("Bass", "Bass", false));
            if (visibleMics.Count > 0) _activeFilterTabs.Add(("Vocals", "Mics", false));
            if (visibleVenues.Count > 0) _activeFilterTabs.Add(("Venue", "Venues", false));
            _activeFilterTabs.Add(("Highway", "Highways", false));
            _activeFilterTabs.Add(("ColorProfile", "Fret Gems", false));
            _activeFilterTabs.Add(("Badge", "Badges", false));
            _activeFilterTabs.Add(("Owned", $"Owned ({ownedShopCount})", false));

            if (!_activeFilterTabs.Any(t => string.Equals(t.Id, _activeCategory, StringComparison.OrdinalIgnoreCase)))
            {
                _activeCategory = "Guitars";
            }

            var pills = new List<PivotPillItem>(_activeFilterTabs.Count);
            foreach (var tab in _activeFilterTabs)
            {
                Color? accentDot = null;
                if (tab.IsTourHighlight && activeExclusives.Count > 0)
                {
                    accentDot = MaterialTokens.Gold;
                }
                else if (tab.Id == "AiForge" && (forgeTokens > 0 || forgedOwned.Count > 0))
                {
                    accentDot = MaterialTokens.Gold;
                }
                pills.Add(new PivotPillItem(tab.Id, tab.Label, null, accentDot));
            }
            _categoryRail.Bind(new PivotPillRailProps
            {
                Items = pills,
                ActiveId = _activeCategory,
                ShowBlueFretIndicator = true,
                RightHintText = _activeCategory == "AiForge"
                    ? "1-OF-1 SIGNATURE FORGE · TOUR-ONLY PERKS"
                    : (_activeFilterTabs.Count >= 9 ? string.Empty : "ONLY RELEVANT & UNLOCKED GEAR SHOWN"),
            });

            // 3. Populate Left 1D Strum Spine (ZERO unrelated tour clutter, ZERO fake placeholders!)
            BuildEntriesForActiveCategory(shopper, band, activeTour, completedTourIds, ownedIds, activeTourTag, completedTourTags, activeExclusives, forgedOwned, dot);

            var rows = new List<SpineRowProps>(_visibleEntries.Count);
            foreach (var entry in _visibleEntries)
            {
                if (entry.IsForgeBlueprint)
                {
                    bool canAffordToken = forgeTokens >= 1;
                    string bpEmb = entry.BlueprintItemType switch
                    {
                        ForgedItemTypes.Highway => "HW",
                        ForgedItemTypes.Badge => star,
                        _ => "GF",
                    };
                    rows.Add(new SpineRowProps
                    {
                        Id = entry.PreviewId,
                        Title = entry.Name,
                        Subtitle = entry.Subtitle,
                        EmblemText = bpEmb,
                        EmblemBg = MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.25f),
                        EmblemTextColor = MaterialTokens.Gold,
                        RightCueText = canAffordToken ? "FORGE · 1 FT" : "NEED 1 FT",
                        RightCueColor = canAffordToken ? MaterialTokens.CyanDarkText : MaterialTokens.TextMuted,
                        RightCueBg = canAffordToken ? MaterialTokens.Gold : new Color(1f, 1f, 1f, 0.07f),
                    });
                    continue;
                }

                if (entry.ForgedItem != null)
                {
                    var fItem = entry.ForgedItem;
                    bool fEq = fItem.IsEquipped;
                    string fEmb = ForgedItemTypes.Normalize(fItem.ItemType) switch
                    {
                        ForgedItemTypes.Highway => "HW",
                        ForgedItemTypes.Badge => star,
                        _ => "1/1",
                    };
                    rows.Add(new SpineRowProps
                    {
                        Id = entry.PreviewId,
                        Title = entry.Name,
                        Subtitle = entry.Subtitle,
                        EmblemText = fEmb,
                        EmblemBg = MaterialTokens.WithAlpha(entry.SwatchPrimary, 0.28f),
                        EmblemTextColor = entry.SwatchPrimary,
                        RightCueText = fEq ? "EQUIPPED" : "1-OF-1",
                        RightCueColor = fEq ? MaterialTokens.EmeraldBright : entry.ScopePillColor,
                        RightCueBg = fEq ? MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.18f) : MaterialTokens.WithAlpha(entry.ScopePillColor, 0.16f),
                    });
                    continue;
                }

                var item = entry.LiveItem!;
                bool owned = shopper != null && AccountContainer.OwnsUnlock(shopper.Id, item.Category, item.Id);
                bool equipped = owned && shopper != null && IsItemEquipped(shopper, item);

                string cueText;
                Color cueCol;
                Color cueBg;

                if (equipped)
                {
                    cueText = "EQUIPPED";
                    cueCol = MaterialTokens.EmeraldBright;
                    cueBg = MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.18f);
                }
                else if (owned)
                {
                    cueText = "OWNED";
                    cueCol = MaterialTokens.Hex("#CBD5E1");
                    cueBg = new Color(1f, 1f, 1f, 0.09f);
                }
                else if (item.UnlockScope != ShopUnlockScope.Core)
                {
                    cueText = $"${item.Price:N0}";
                    cueCol = MaterialTokens.Gold;
                    cueBg = MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.18f);
                }
                else
                {
                    cueText = $"${item.Price:N0}";
                    cueCol = MaterialTokens.CyanDarkText;
                    cueBg = MaterialTokens.Cyan;
                }

                string embText = item.Category switch
                {
                    "Highway" => "HW",
                    "ColorProfile" => "GM",
                    "Badge" => star,
                    "Guitar" or "Bass" or "Vocals" => "3D",
                    "Venue" or "VenueBackdrop" => "VN",
                    _ => "FS",
                };

                rows.Add(new SpineRowProps
                {
                    Id = entry.PreviewId,
                    Title = entry.Name,
                    Subtitle = entry.Subtitle,
                    EmblemText = embText,
                    EmblemBg = MaterialTokens.WithAlpha(entry.SwatchPrimary, 0.28f),
                    EmblemTextColor = entry.SwatchPrimary,
                    RightCueText = cueText,
                    RightCueColor = cueCol,
                    RightCueBg = cueBg,
                });
            }

            if (rows.Count == 0)
            {
                string emptyTitle = _activeCategory == "ActiveTour"
                    ? "No Active Tour Exclusives Yet"
                    : _activeCategory == "Owned"
                        ? "Owned Locker is Empty"
                        : "No Unlocked Gear in Category";
                string emptySub = _activeCategory == "ActiveTour"
                    ? "Commit to a Classic, Grunge, Pop, or Cover Tour in Tour Catalog to unlock exclusives!"
                    : "Press [BLUE] to switch categories or earn more Band Fans for higher Era gear.";
                rows.Add(new SpineRowProps
                {
                    Id = "empty",
                    Title = emptyTitle,
                    Subtitle = emptySub,
                    RightCueText = "0 ITEMS",
                    RightCueColor = MaterialTokens.TextMuted,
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
            string dot)
        {
            _visibleEntries.Clear();
            string star = MaterialTokens.StarGlyph();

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
                    Name = $"{star} Forge: 1-of-1 Custom Highway",
                    Subtitle = $"Seed: {venueHint} {dot} Seamless Deck + Perks",
                    Description = "Crafts a permanent 1-of-1 Stage Noir custom highway deck seeded by your gig setlist, performance, and era, complete with local PNG texture and 1–2 capped Tour-only perks.",
                    ScopePill = $"{rarity.ToUpperInvariant()} BLUEPRINT",
                    ScopePillColor = rarityCol,
                    SwatchPrimary = MaterialTokens.Gold,
                });

                _visibleEntries.Add(new CatalogEntry
                {
                    IsForgeBlueprint = true,
                    BlueprintItemType = ForgedItemTypes.GuitarFinish,
                    PreviewId = "forge_bp_finish",
                    Name = $"{star} Forge: 1-of-1 Guitar Finish",
                    Subtitle = $"Seed: {venueHint} {dot} Fret & StarPower Finish",
                    Description = "Crafts a permanent 1-of-1 Custom Shop guitar & gem finish seeded by your gig setlist and accuracy, complete with commemorative finish card and 1–2 capped Tour-only perks.",
                    ScopePill = $"{rarity.ToUpperInvariant()} BLUEPRINT",
                    ScopePillColor = rarityCol,
                    SwatchPrimary = MaterialTokens.Cyan,
                });

                _visibleEntries.Add(new CatalogEntry
                {
                    IsForgeBlueprint = true,
                    BlueprintItemType = ForgedItemTypes.Badge,
                    PreviewId = "forge_bp_badge",
                    Name = $"{star} Forge: 1-of-1 Enamel Badge",
                    Subtitle = $"Seed: {venueHint} {dot} Nameplate Pin + Perks",
                    Description = "Crafts a permanent 1-of-1 cloisonne enamel pin & flex badge tag displayed on your Overshell, Score Card, and Gameplay Highway Nameplate, plus 1–2 capped Tour-only perks.",
                    ScopePill = $"{rarity.ToUpperInvariant()} BLUEPRINT",
                    ScopePillColor = rarityCol,
                    SwatchPrimary = MaterialTokens.EmeraldMint,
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
                    .OrderBy(i => ShopCosmeticApplier.IsInstrumentCategory(i.Category) ? 0 : ShopCosmeticApplier.IsVenueCategory(i.Category) ? 1 : i.Category == "Highway" ? 2 : 3)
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
                    "Highway" => MaterialTokens.Hex(item.Highway?.StarPower ?? "#00D3FF"),
                    "ColorProfile" => MaterialTokens.Hex(item.Gems?.Green ?? "#22C55E"),
                    "Guitar" or "Bass" or "Vocals" => item.IsPrestige ? MaterialTokens.Gold : MaterialTokens.Cyan,
                    "Venue" or "VenueBackdrop" => item.IsPrestige ? MaterialTokens.Gold : MaterialTokens.Cyan,
                    _ => MaterialTokens.Hex(item.BadgeColor ?? "#FACC15"),
                };

                string catDisplay = item.Category switch
                {
                    "ColorProfile" => "Fret Gems",
                    "Guitar" or "Bass" => $"3D .yarginst {item.Category}",
                    "Vocals" => "3D Stage Mic",
                    "Venue" or "VenueBackdrop" => "Stage Venue",
                    _ => item.Category,
                };

                bool isCompletedUnlock = item.UnlockScope != ShopUnlockScope.Core &&
                    ((!string.IsNullOrWhiteSpace(item.RequiredTourId) && completedTourIds.Contains(item.RequiredTourId!)) ||
                     item.EnumerateRequiredTourTags().Any(t => completedTourTags.Contains(t)));

                string scopeLabel;
                Color scopeCol;
                string tourTagNote;
                if (item.UnlockScope == ShopUnlockScope.CompletedTourOnly)
                {
                    scopeLabel = "TOUR UNLOCKED";
                    scopeCol = MaterialTokens.Cyan;
                    tourTagNote = "Tour Trophy";
                }
                else if (item.UnlockScope == ShopUnlockScope.ActiveOrCompletedTour)
                {
                    scopeLabel = isCompletedUnlock ? "TOUR UNLOCKED" : "ON TOUR EXCLUSIVE";
                    scopeCol = isCompletedUnlock ? MaterialTokens.Cyan : MaterialTokens.Gold;
                    tourTagNote = isCompletedUnlock ? "Tour Unlocked" : (activeTour != null ? activeTour.Name : "On Tour Exclusive");
                }
                else
                {
                    scopeLabel = item.IsPrestige ? "PRESTIGE CORE" : $"CORE · ERA {item.RequiredEra}";
                    scopeCol = item.IsPrestige ? MaterialTokens.Gold : MaterialTokens.Cyan;
                    tourTagNote = $"Era {item.RequiredEra}";
                }

                _visibleEntries.Add(new CatalogEntry
                {
                    LiveItem = item,
                    PreviewId = item.Id,
                    Name = item.Name,
                    Subtitle = $"{catDisplay} {dot} {tourTagNote}",
                    Description = item.Description,
                    ScopePill = scopeLabel,
                    ScopePillColor = scopeCol,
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
                    ScopePill = $"1-OF-1 {f.RarityTier.ToUpperInvariant()}",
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

            // Merge personal Account-level tour unlock credits earned locally or as an online Guest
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

            // Merge connected Online Host Band's Active & Completed Tour context (read-only, zero DB pollution)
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
            string star = MaterialTokens.StarGlyph();

            if (entry == null)
            {
                _stageBadge.Bind(new BadgePillProps("CONTEXTUAL GEAR SHOP", MaterialTokens.BgElevated, MaterialTokens.TextSecondary));
                _comboPillTxt.text = "Only relevant, active-tour & unlocked gear is shown";
                _visualStageHost.DestroyChildren();
                _heroNameTxt.text = _activeCategory == "ActiveTour" ? "START A TOUR FOR EXCLUSIVES" : "NO ITEMS HERE YET";
                _heroDescTxt.text = "Commit to any Classic, Genre, Decade, or Cover Band Tour in the Tour Catalog to unlock exclusive 3D guitars, custom highways, and collector enamel badges.";
                _finishChipsHost.DestroyChildren();
                _walletAfterTxt.text = string.Empty;
                _buyCta.Bind(new FretActionButtonProps("NEXT FILTER [BLUE]", FretButtonVariant.SecondaryTonal, MaterialTokens.Blue, () => CycleCategory(1)));
                return;
            }

            if (entry.IsForgeBlueprint)
            {
                BindForgeBlueprintStage(entry, shopper, band, dot, star);
                return;
            }

            if (entry.ForgedItem != null)
            {
                BindForgedItemStage(entry, entry.ForgedItem, shopper, dot, star);
                return;
            }

            var item = entry.LiveItem!;
            bool owned = shopper != null && AccountContainer.OwnsUnlock(shopper.Id, item.Category, item.Id);
            bool equipped = owned && shopper != null && IsItemEquipped(shopper, item);
            long wallet = shopper?.CurrencyBalance ?? 0L;

            string catUpper = item.Category switch
            {
                "Guitar" => "3D .YARGINST GUITAR",
                "Bass" => "3D .YARGINST BASS",
                "Vocals" => "3D .YARGINST STAGE MIC",
                "Venue" or "VenueBackdrop" => "STAGE VENUE BACKDROP",
                "Highway" => "CUSTOM HIGHWAY",
                "ColorProfile" => "FRET GEMS PALETTE",
                _ => "ENAMEL FLEX BADGE",
            };

            string badgeText = equipped
                ? $"OWNED {dot} EQUIPPED {dot} {catUpper}"
                : item.UnlockScope != ShopUnlockScope.Core
                    ? $"{star} {entry.ScopePill} {dot} {catUpper}"
                    : $"SHOWROOM {dot} {entry.ScopePill} {dot} {catUpper}";
            Color badgeCol = equipped ? MaterialTokens.EmeraldBright : entry.ScopePillColor;
            _stageBadge.Bind(new BadgePillProps(badgeText, MaterialTokens.WithAlpha(badgeCol, 0.16f), badgeCol));

            ResolveBandTourContext(ResolveEffectiveShopBand(band), shopper?.Id ?? Guid.Empty, out var activeTour, out _, out _, out _);
            _comboPillTxt.text = item.UnlockScope != ShopUnlockScope.Core
                ? (activeTour != null
                    ? $"Active Tour: <color=#FACC15><b>{activeTour.Name}</b></color> {dot} Permanent once owned"
                    : "Tour Exclusive Unlocked {dot} Permanent in your Locker".Replace("{dot}", dot))
                : (shopper != null
                    ? $"Shopper: <color=#00D3FF><b>{shopper.DisplayName}</b></color> {dot} Syncs to Linked Profiles"
                    : "Pure Cosmetic · Zero Gameplay Paywall");

            RenderLiveVisualPreview(entry, shopper);

            _heroNameTxt.text = item.Name;
            _heroDescTxt.text = item.Description;

            _finishChipsHost.DestroyChildren();
            if (ShopCosmeticApplier.IsInstrumentCategory(item.Category))
            {
                AddFinishChip(_finishChipsHost, "3D .yarginst", MaterialTokens.Cyan);
                string roleChip = string.Equals(item.Category, "Bass", StringComparison.OrdinalIgnoreCase)
                    ? "5-Fret + Real Bass"
                    : string.Equals(item.Category, "Vocals", StringComparison.OrdinalIgnoreCase)
                        ? "Vocals + Harmony Mic"
                        : "5-Fret + Real Guitar";
                AddFinishChip(_finishChipsHost, roleChip, MaterialTokens.EmeraldMint);
            }
            else if (ShopCosmeticApplier.IsVenueCategory(item.Category))
            {
                AddFinishChip(_finishChipsHost, "1920×1080 HD Stage", MaterialTokens.Cyan);
                AddFinishChip(_finishChipsHost, "Live VenueLoader", MaterialTokens.EmeraldMint);
            }
            else if (item.Highway != null && !string.IsNullOrWhiteSpace(item.Highway.BackgroundTexture))
            {
                AddFinishChip(_finishChipsHost, "Custom 1024x2048 Texture", MaterialTokens.Gold);
            }
            AddFinishChip(_finishChipsHost, "Permanent", MaterialTokens.Gold);
            AddFinishChip(_finishChipsHost, shopper != null ? $"Syncs to {shopper.DisplayName}" : "Account-Wide", MaterialTokens.TextSecondary);

            if (equipped)
            {
                if (ShopCosmeticApplier.IsVenueCategory(item.Category))
                {
                    _walletAfterTxt.text = $"Equipped in VenueLoader {dot} Press [GREEN] to unequip for 3D Stage";
                    _buyCta.Bind(new FretActionButtonProps("UNEQUIP VENUE", FretButtonVariant.SecondaryTonal, MaterialTokens.Emerald, HandlePrimaryAction));
                }
                else
                {
                    _walletAfterTxt.text = $"Currently equipped on <color=#4ADE80><b>{shopper?.DisplayName}</b></color>";
                    _buyCta.Bind(new FretActionButtonProps("EQUIPPED", FretButtonVariant.SecondaryTonal, MaterialTokens.Emerald, HandlePrimaryAction));
                }
            }
            else if (owned)
            {
                _walletAfterTxt.text = $"Already owned {dot} Free instant equip";
                _buyCta.Bind(new FretActionButtonProps("EQUIP TO BAND", FretButtonVariant.PrimaryCyan, MaterialTokens.Emerald, HandlePrimaryAction));
            }
            else if (wallet < item.Price)
            {
                long shortBy = item.Price - wallet;
                _walletAfterTxt.text = $"Need <color=#FCA5A5><b>${shortBy:N0}</b></color> more (Wallet: ${wallet:N0})";
                _buyCta.Bind(new FretActionButtonProps($"NEED ${item.Price:N0}", FretButtonVariant.DangerCrimson, null, HandlePrimaryAction));
            }
            else
            {
                long after = wallet - item.Price;
                _walletAfterTxt.text = $"{shopper?.DisplayName} After Purchase: <color=#22C55E><b>${after:N0}</b></color>";
                _buyCta.Bind(new FretActionButtonProps($"BUY & EQUIP {dot} ${item.Price:N0}", FretButtonVariant.PrimaryCyan, MaterialTokens.Emerald, HandlePrimaryAction));
            }
        }

        private void RenderLiveVisualPreview(CatalogEntry entry, PlayerAccountRecord? shopper)
        {
            _visualStageHost.DestroyChildren();

            var glow = MaterialLayout.CreateChild(_visualStageHost, "StageSpotGlow");
            glow.anchorMin = new Vector2(0.15f, 0.05f);
            glow.anchorMax = new Vector2(0.85f, 0.95f);
            glow.offsetMin = Vector2.zero;
            glow.offsetMax = Vector2.zero;
            MaterialLayout.SetLayout(glow, ignoreLayout: true);
            var gImg = glow.gameObject.AddComponent<Image>();
            gImg.sprite = MaterialTokens.GetRadialGlowSprite();
            gImg.color = MaterialTokens.WithAlpha(entry.SwatchPrimary, 0.24f);
            gImg.raycastTarget = false;

            var item = entry.LiveItem;
            if (item == null) return;

            // 1. 3D .yarginst Guitar / Bass / Mic Studio Hero Render (1600x900) OR 1920x1080 Stage Venue Backdrop
            if (ShopCosmeticApplier.IsInstrumentCategory(item.Category) || ShopCosmeticApplier.IsVenueCategory(item.Category))
            {
                bool isVenue = ShopCosmeticApplier.IsVenueCategory(item.Category);
                string? texRelPath = isVenue ? item.GetEffectiveVenueBackdrop() : item.GetEffectivePreviewImage();
                var heroTex = ShopArtCache.GetTexture(texRelPath);
                if (heroTex != null)
                {
                    float aspect = heroTex.height > 0 ? (float) heroTex.width / heroTex.height : 16f / 9f;
                    float h = 220f;
                    float w = Mathf.Min(560f, h * aspect);
                    var frame = MaterialLayout.CreatePanel(_visualStageHost, isVenue ? "VenueHeroFrame" : "GuitarHeroFrame", MaterialTokens.Hex("#070B14"), radius: 16, borderColor: MaterialTokens.WithAlpha(entry.SwatchPrimary, 0.55f), borderThickness: 2);
                    MaterialLayout.SetLayout(frame, width: w, height: h, flexW: 0f, flexH: 0f);
                    frame.gameObject.AddComponent<RectMask2D>();

                    var imgGo = MaterialLayout.CreateChild(frame, isVenue ? "VenueHeroImg" : "GuitarHeroImg");
                    imgGo.anchorMin = Vector2.zero;
                    imgGo.anchorMax = Vector2.one;
                    imgGo.offsetMin = new Vector2(2f, 2f);
                    imgGo.offsetMax = new Vector2(-2f, -2f);
                    var raw = imgGo.gameObject.AddComponent<RawImage>();
                    raw.texture = heroTex;
                    raw.raycastTarget = false;

                    string overlayTag = isVenue ? "1920×1080 STAGE VENUE" : "LIVE 3D .YARGINST";
                    var tagWrap = MaterialLayout.CreatePanel(frame, "Live3DTag", MaterialTokens.Hex("#050811", 0.80f), radius: 8);
                    tagWrap.anchorMin = new Vector2(1f, 1f);
                    tagWrap.anchorMax = new Vector2(1f, 1f);
                    tagWrap.pivot = new Vector2(1f, 1f);
                    tagWrap.anchoredPosition = new Vector2(-10f, -10f);
                    tagWrap.sizeDelta = new Vector2(isVenue ? 178f : 158f, 24f);
                    MaterialLayout.AddHLayout(tagWrap, align: TextAnchor.MiddleCenter);
                    var tagTxt = MaterialLayout.CreateText(tagWrap, overlayTag, 11f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
                    MaterialLayout.SetLayout(tagTxt, height: 15f, flexW: 0f, flexH: 0f);
                    return;
                }
            }

            // 2. Highway Preview (Custom 1024x2048 Seamless Texture OR Color-Accurate Deck)
            if (string.Equals(item.Category, "Highway", StringComparison.OrdinalIgnoreCase))
            {
                var pal = item.Highway ?? new ShopHighwayPalette();
                Color c1 = MaterialTokens.Hex(pal.Base1);
                Color c2 = MaterialTokens.Hex(pal.Base2);
                Color pat = MaterialTokens.Hex(pal.Pattern);
                Color sp = MaterialTokens.Hex(pal.StarPower);
                Color g2 = MaterialTokens.Hex(pal.Groove2);

                var customTex = ShopArtCache.GetTexture(item.GetEffectivePreviewImage() ?? pal.BackgroundTexture);
                if (customTex != null)
                {
                    var deckFrame = MaterialLayout.CreatePanel(_visualStageHost, "CustomHighwayDeck", c1, radius: 14, borderColor: sp, borderThickness: 3);
                    MaterialLayout.SetLayout(deckFrame, width: 224f, height: 186f, flexW: 0f, flexH: 0f);
                    deckFrame.gameObject.AddComponent<RectMask2D>();

                    var texGo = MaterialLayout.CreateChild(deckFrame, "HighwayTextureArt");
                    texGo.anchorMin = Vector2.zero;
                    texGo.anchorMax = Vector2.one;
                    texGo.offsetMin = new Vector2(3f, 3f);
                    texGo.offsetMax = new Vector2(-3f, -3f);
                    var raw = texGo.gameObject.AddComponent<RawImage>();
                    raw.texture = customTex;
                    raw.uvRect = new Rect(0f, 0.24f, 1f, 0.44f);
                    raw.raycastTarget = false;

                    var strikeRow = MaterialLayout.CreateChild(deckFrame, "StrikeGems");
                    strikeRow.anchorMin = new Vector2(0.08f, 0.08f);
                    strikeRow.anchorMax = new Vector2(0.92f, 0.24f);
                    strikeRow.offsetMin = Vector2.zero;
                    strikeRow.offsetMax = Vector2.zero;
                    MaterialLayout.AddHLayout(strikeRow, spacing: 8f, align: TextAnchor.MiddleCenter);
                    Color[] gems = { MaterialTokens.Emerald, MaterialTokens.Crimson, MaterialTokens.Gold, MaterialTokens.Blue, MaterialTokens.Amber };
                    foreach (var gc in gems)
                    {
                        var gem = MaterialLayout.CreatePanel(strikeRow, "G", gc, radius: 10, borderColor: Color.white, borderThickness: 2);
                        MaterialLayout.SetLayout(gem, width: 28f, height: 22f, flexW: 0f, flexH: 0f);
                    }
                }
                else
                {
                    var deck = MaterialLayout.CreatePanel(_visualStageHost, "HighwayDeck", c1, radius: 14, borderColor: sp, borderThickness: 3);
                    MaterialLayout.SetLayout(deck, width: 220f, height: 174f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddVLayout(deck, spacing: 0f, padding: new RectOffset(14, 14, 14, 14), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

                    var lanes = MaterialLayout.CreateChild(deck, "Lanes");
                    MaterialLayout.SetLayout(lanes, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(lanes, spacing: 10f, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
                    for (int i = 0; i < 5; i++)
                    {
                        var lane = MaterialLayout.CreatePanel(lanes, $"L{i}", i % 2 == 0 ? MaterialTokens.WithAlpha(c2, 0.70f) : MaterialTokens.WithAlpha(pat, 0.50f), radius: 5);
                        MaterialLayout.SetLayout(lane, width: 20f, flexW: 1f, flexH: 1f);
                    }
                }

                var swatches = MaterialLayout.CreateChild(_visualStageHost, "Swatches");
                MaterialLayout.SetLayout(swatches, height: 22f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(swatches, spacing: 18f, align: TextAnchor.MiddleCenter);
                AddMiniSwatch(swatches, "Base", c1);
                AddMiniSwatch(swatches, "Pattern", pat);
                AddMiniSwatch(swatches, "Groove", g2);
                AddMiniSwatch(swatches, "Star Power", sp);
                return;
            }

            // 3. Fret Gems Palette Preview
            if (string.Equals(item.Category, "ColorProfile", StringComparison.OrdinalIgnoreCase))
            {
                var gems = item.Gems ?? new ShopGemPalette();
                var list = new (string L, Color C)[]
                {
                    ("G", MaterialTokens.Hex(gems.Green)),
                    ("R", MaterialTokens.Hex(gems.Red)),
                    ("Y", MaterialTokens.Hex(gems.Yellow)),
                    ("B", MaterialTokens.Hex(gems.Blue)),
                    ("O", MaterialTokens.Hex(gems.Orange)),
                    ("OPEN", MaterialTokens.Hex(gems.Open)),
                    ("SP", MaterialTokens.Hex(gems.StarPower)),
                };

                var row = MaterialLayout.CreateChild(_visualStageHost, "GemsRow");
                MaterialLayout.SetLayout(row, height: 104f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 14f, align: TextAnchor.MiddleCenter);

                foreach (var g in list)
                {
                    var wrap = MaterialLayout.CreateChild(row, $"Gem_{g.L}");
                    MaterialLayout.SetLayout(wrap, width: 66f, height: 96f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddVLayout(wrap, spacing: 8f, align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);

                    var orb = MaterialLayout.CreatePanel(wrap, "Orb", g.C, radius: 24, borderColor: MaterialTokens.WithAlpha(Color.white, 0.55f), borderThickness: 2);
                    MaterialLayout.SetLayout(orb, width: 52f, height: 52f, flexW: 0f, flexH: 0f);

                    var lbl = MaterialLayout.CreateText(wrap, g.L, 13f, MaterialTokens.TextSecondary, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
                    MaterialLayout.SetLayout(lbl, height: 18f, flexW: 0f, flexH: 0f);
                }
                return;
            }

            // 4. Enamel Flex Badge Preview (1024x1024 Cloisonne Pin + Live Player Nameplate)
            Color bCol = MaterialTokens.Hex(item.BadgeColor ?? "#FACC15");
            var badgeTex = ShopArtCache.GetTexture(item.BadgeIcon ?? item.GetEffectivePreviewImage());

            var showcaseRow = MaterialLayout.CreateChild(_visualStageHost, "BadgeShowcaseRow");
            MaterialLayout.SetLayout(showcaseRow, height: 150f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(showcaseRow, spacing: 22f, align: TextAnchor.MiddleCenter);

            if (badgeTex != null)
            {
                var pinFrame = MaterialLayout.CreatePanel(showcaseRow, "EnamelPinFrame", MaterialTokens.Hex("#070B14"), radius: 20, borderColor: MaterialTokens.WithAlpha(bCol, 0.60f), borderThickness: 2);
                MaterialLayout.SetLayout(pinFrame, width: 146f, height: 146f, flexW: 0f, flexH: 0f);
                pinFrame.gameObject.AddComponent<RectMask2D>();
                var pinGo = MaterialLayout.CreateChild(pinFrame, "EnamelPinImg");
                pinGo.anchorMin = Vector2.zero;
                pinGo.anchorMax = Vector2.one;
                pinGo.offsetMin = new Vector2(4f, 4f);
                pinGo.offsetMax = new Vector2(-4f, -4f);
                var pinRaw = pinGo.gameObject.AddComponent<RawImage>();
                pinRaw.texture = badgeTex;
                pinRaw.raycastTarget = false;
            }

            var plate = MaterialLayout.CreatePanel(showcaseRow, "HeroNameplate", MaterialTokens.BgTonal, radius: 18, borderColor: MaterialTokens.WithAlpha(bCol, 0.55f), borderThickness: 2);
            MaterialLayout.SetLayout(plate, width: badgeTex != null ? 410f : 480f, height: 112f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plate, spacing: 18f, padding: new RectOffset(24, 24, 0, 0), align: TextAnchor.MiddleLeft);

            var av = MaterialLayout.CreatePanel(plate, "Av", MaterialTokens.WithAlpha(bCol, 0.22f), radius: 14);
            MaterialLayout.SetLayout(av, width: 64f, height: 64f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
            var avTxt = MaterialLayout.CreateText(av, MaterialTokens.BuildMonogram(shopper?.DisplayName), 28f, bCol, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(avTxt, height: 34f, flexW: 0f, flexH: 0f);

            var col = MaterialLayout.CreateChild(plate, "PlateCol");
            MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(col, spacing: 6f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var nm = MaterialLayout.CreateText(col, shopper?.DisplayName ?? "PLAYER", 28f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(nm, height: MaterialLayout.SafeLineHeight(28f), flexW: 1f, flexH: 0f);

            var badgePill = new BadgePill(fontSize: 15f, padX: 14, padY: 5, radius: 8, weight: FontWeight.Heavy);
            badgePill.Mount(col);
            badgePill.Bind(new BadgePillProps($"[{item.BadgeTag ?? item.Name}]", MaterialTokens.WithAlpha(bCol, 0.20f), bCol));
        }

        private void BindForgeBlueprintStage(
            CatalogEntry entry,
            PlayerAccountRecord? shopper,
            BandRecord? band,
            string dot,
            string star)
        {
            var prov = ResolveEligibleForgeProvenance(shopper, band);
            string rarity = AiForgeService.DetermineRarityTier(prov);
            Color rarityCol = MaterialTokens.Hex(ForgedRarityTiers.GetRarityColorHex(rarity));
            int tokens = shopper?.ForgeTokens ?? 0;

            _stageBadge.Bind(new BadgePillProps(
                $"{star} AI FORGE STUDIO {dot} {rarity.ToUpperInvariant()} TIER {dot} 1 FT",
                MaterialTokens.WithAlpha(rarityCol, 0.18f),
                rarityCol));

            string autoEqColor = _autoEquipOnForge ? "#4ADE80" : "#94A3B8";
            string autoEqLabel = _autoEquipOnForge ? "ON" : "OFF";
            _comboPillTxt.text =
                $"Forge Tokens: <color=#FACC15><b>{tokens} FT</b></color> {dot} " +
                $"Auto-Equip: <color={autoEqColor}><b>{autoEqLabel}</b></color> ([ORANGE] Toggle)";

            // Render Live Eligible Gig Provenance Preview inside _visualStageHost
            _visualStageHost.DestroyChildren();
            var card = MaterialLayout.CreatePanel(
                _visualStageHost,
                "ProvenanceSeedCard",
                MaterialTokens.Hex("#0B1326", 0.96f),
                radius: 16,
                borderColor: MaterialTokens.WithAlpha(rarityCol, 0.55f),
                borderThickness: 2);
            MaterialLayout.SetLayout(card, width: 660f, height: 214f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 8f, padding: new RectOffset(22, 22, 16, 16), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var headRow = MaterialLayout.CreateChild(card, "SeedHead");
            MaterialLayout.SetLayout(headRow, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 8f, align: TextAnchor.MiddleLeft);

            var kicker = MaterialLayout.CreateText(headRow, $"{star} ELIGIBLE GIG PROVENANCE SEED", 12.5f, MaterialTokens.Gold, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            kicker.characterSpacing = 1.3f;
            MaterialLayout.SetLayout(kicker, height: 18f, flexW: 1f, flexH: 0f);

            bool hasGeminiKey = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GEMINI_API_KEY"));
            string engineLabel = hasGeminiKey ? "GEMINI CLOUD + PROCEDURAL GUARD" : "STAGE NOIR PROCEDURAL ENGINE";
            var engTxt = MaterialLayout.CreateText(headRow, engineLabel, 11.5f, MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(engTxt, height: 18f, flexW: 0f, flexH: 0f);

            string gigHeadline = $"{prov.BandName} @ {prov.VenueName} (Era {Math.Max(1, prov.Era)})";
            var venueTitle = MaterialLayout.CreateText(card, gigHeadline, 23f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(venueTitle, height: MaterialLayout.SafeLineHeight(23f), flexW: 1f, flexH: 0f);

            string setLine = $"Setlist: {prov.FormatSetlistLine(3)}";
            var setTxt = MaterialLayout.CreateText(card, setLine, 14f, MaterialTokens.TextLight, FontWeight.Medium);
            MaterialLayout.SetLayout(setTxt, height: 20f, flexW: 1f, flexH: 0f);

            string fcBadge = prov.IsFullCombo ? $" {dot} FULL COMBO" : string.Empty;
            string statsLine =
                $"Performance: <color=#FACC15><b>{prov.AverageStars:0.0}{star}</b></color> Avg  {dot}  " +
                $"<color=#34D399><b>{prov.DisplayAccuracyPercent:0}%</b></color> Accuracy{fcBadge}  {dot}  " +
                $"{prov.TrackMode} ({prov.DominantInstrument})";
            var statsTxt = MaterialLayout.CreateText(card, statsLine, 13.5f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(statsTxt, height: 20f, flexW: 1f, flexH: 0f);

            MaterialLayout.CreateDivider(card);

            var perkNote = MaterialLayout.CreateText(
                card,
                $"Rolls {(rarity == ForgedRarityTiers.Signature ? "1" : "2")} Capped Tour-Only Perk(s) (+10%..+15% Tour Cash / Fans / Crowd Shield) {dot} Strictly 0% Quickplay Effect",
                12.5f,
                MaterialTokens.EmeraldMint,
                FontWeight.Bold);
            MaterialLayout.SetLayout(perkNote, height: 18f, flexW: 1f, flexH: 0f);

            _heroNameTxt.text = ForgedItemTypes.GetDisplayLabel(entry.BlueprintItemType);
            _heroDescTxt.text = entry.Description;

            _finishChipsHost.DestroyChildren();
            AddFinishChip(_finishChipsHost, $"1-of-1 {rarity}", rarityCol);
            AddFinishChip(_finishChipsHost, "Saved Locally (.png + SQLite)", MaterialTokens.Cyan);
            AddFinishChip(_finishChipsHost, "Tour-Only Perks", MaterialTokens.EmeraldMint);

            if (tokens >= 1)
            {
                _walletAfterTxt.text = $"Forge Tokens After Craft: <color=#FACC15><b>{tokens - 1} FT</b></color>";
                _buyCta.Bind(new FretActionButtonProps(
                    $"FORGE 1-OF-1 SIGNATURE GEAR (1 FT)",
                    FretButtonVariant.PrimaryCyan,
                    MaterialTokens.Gold,
                    HandlePrimaryAction));
            }
            else
            {
                _walletAfterTxt.text = $"Clear a Headliner, Tour, or Wager Gig to earn <color=#FACC15><b>1 FT</b></color>";
                _buyCta.Bind(new FretActionButtonProps(
                    "NEED 1 FORGE TOKEN",
                    FretButtonVariant.SecondaryTonal,
                    MaterialTokens.Gold,
                    HandlePrimaryAction));
            }
        }

        private void BindForgedItemStage(
            CatalogEntry entry,
            ForgedItemRecord item,
            PlayerAccountRecord? shopper,
            string dot,
            string star)
        {
            Color primaryCol = MaterialTokens.Hex(item.PrimaryColorHex);
            Color accentCol = MaterialTokens.Hex(item.AccentColorHex);
            bool eq = item.IsEquipped;

            string typeUpper = ForgedItemTypes.GetDisplayLabel(item.ItemType).ToUpperInvariant();
            string badgeLabel = eq
                ? $"{star} 1-OF-1 {item.RarityTier.ToUpperInvariant()} {dot} EQUIPPED {dot} {typeUpper}"
                : $"{star} 1-OF-1 {item.RarityTier.ToUpperInvariant()} {dot} {typeUpper}";
            Color badgeCol = eq ? MaterialTokens.EmeraldBright : entry.ScopePillColor;
            _stageBadge.Bind(new BadgePillProps(badgeLabel, MaterialTokens.WithAlpha(badgeCol, 0.18f), badgeCol));

            var prov = item.TryParseProvenance();
            _comboPillTxt.text = prov != null
                ? prov.FormatCompactSummary($" {dot} ")
                : $"Forged {item.ForgedAt.ToLocalTime():MMM d, yyyy}";

            _visualStageHost.DestroyChildren();
            var forgedTex = ShopArtCache.GetPersistentTexture(item.AssetRelativePath);
            string normType = ForgedItemTypes.Normalize(item.ItemType);

            if (normType == ForgedItemTypes.Highway)
            {
                var deckFrame = MaterialLayout.CreatePanel(_visualStageHost, "ForgedHighwayDeck", MaterialTokens.Hex("#090E1A"), radius: 14, borderColor: accentCol, borderThickness: 3);
                MaterialLayout.SetLayout(deckFrame, width: 224f, height: 196f, flexW: 0f, flexH: 0f);
                deckFrame.gameObject.AddComponent<RectMask2D>();

                if (forgedTex != null)
                {
                    var texGo = MaterialLayout.CreateChild(deckFrame, "ForgedHighwayTex");
                    texGo.anchorMin = Vector2.zero;
                    texGo.anchorMax = Vector2.one;
                    texGo.offsetMin = new Vector2(3f, 3f);
                    texGo.offsetMax = new Vector2(-3f, -3f);
                    var raw = texGo.gameObject.AddComponent<RawImage>();
                    raw.texture = forgedTex;
                    raw.raycastTarget = false;
                }

                var strikeRow = MaterialLayout.CreateChild(deckFrame, "StrikeGems");
                strikeRow.anchorMin = new Vector2(0.08f, 0.08f);
                strikeRow.anchorMax = new Vector2(0.92f, 0.24f);
                strikeRow.offsetMin = Vector2.zero;
                strikeRow.offsetMax = Vector2.zero;
                MaterialLayout.AddHLayout(strikeRow, spacing: 8f, align: TextAnchor.MiddleCenter);
                Color[] gems = { MaterialTokens.Emerald, MaterialTokens.Crimson, accentCol, primaryCol, MaterialTokens.Amber };
                foreach (var gc in gems)
                {
                    var gem = MaterialLayout.CreatePanel(strikeRow, "G", gc, radius: 10, borderColor: Color.white, borderThickness: 2);
                    MaterialLayout.SetLayout(gem, width: 28f, height: 22f, flexW: 0f, flexH: 0f);
                }
            }
            else if (normType == ForgedItemTypes.Badge)
            {
                var showcaseRow = MaterialLayout.CreateChild(_visualStageHost, "ForgedBadgeRow");
                MaterialLayout.SetLayout(showcaseRow, height: 152f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(showcaseRow, spacing: 22f, align: TextAnchor.MiddleCenter);

                if (forgedTex != null)
                {
                    var pinFrame = MaterialLayout.CreatePanel(showcaseRow, "ForgedPinFrame", MaterialTokens.Hex("#070B14"), radius: 20, borderColor: MaterialTokens.WithAlpha(accentCol, 0.65f), borderThickness: 2);
                    MaterialLayout.SetLayout(pinFrame, width: 146f, height: 146f, flexW: 0f, flexH: 0f);
                    pinFrame.gameObject.AddComponent<RectMask2D>();
                    var pinGo = MaterialLayout.CreateChild(pinFrame, "ForgedPinImg");
                    pinGo.anchorMin = Vector2.zero;
                    pinGo.anchorMax = Vector2.one;
                    pinGo.offsetMin = new Vector2(4f, 4f);
                    pinGo.offsetMax = new Vector2(-4f, -4f);
                    var pinRaw = pinGo.gameObject.AddComponent<RawImage>();
                    pinRaw.texture = forgedTex;
                    pinRaw.raycastTarget = false;
                }

                var plate = MaterialLayout.CreatePanel(showcaseRow, "ForgedNameplate", MaterialTokens.BgTonal, radius: 18, borderColor: MaterialTokens.WithAlpha(accentCol, 0.55f), borderThickness: 2);
                MaterialLayout.SetLayout(plate, width: 410f, height: 112f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(plate, spacing: 18f, padding: new RectOffset(24, 24, 0, 0), align: TextAnchor.MiddleLeft);

                var nm = MaterialLayout.CreateText(plate, shopper?.DisplayName ?? "PLAYER", 26f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
                MaterialLayout.SetLayout(nm, height: MaterialLayout.SafeLineHeight(26f), flexW: 1f, flexH: 0f);

                var bPill = new BadgePill(fontSize: 14f, padX: 12, padY: 5, radius: 8, weight: FontWeight.Heavy);
                bPill.Mount(plate);
                bPill.Bind(new BadgePillProps($"[{item.GetEffectiveBadgeTag()}]", MaterialTokens.WithAlpha(accentCol, 0.22f), accentCol));
            }
            else
            {
                var finishFrame = MaterialLayout.CreatePanel(_visualStageHost, "ForgedFinishCard", MaterialTokens.Hex("#070B14"), radius: 16, borderColor: MaterialTokens.WithAlpha(accentCol, 0.65f), borderThickness: 2);
                MaterialLayout.SetLayout(finishFrame, width: 376f, height: 210f, flexW: 0f, flexH: 0f);
                finishFrame.gameObject.AddComponent<RectMask2D>();

                if (forgedTex != null)
                {
                    var imgGo = MaterialLayout.CreateChild(finishFrame, "ForgedFinishImg");
                    imgGo.anchorMin = Vector2.zero;
                    imgGo.anchorMax = Vector2.one;
                    imgGo.offsetMin = new Vector2(3f, 3f);
                    imgGo.offsetMax = new Vector2(-3f, -3f);
                    var raw = imgGo.gameObject.AddComponent<RawImage>();
                    raw.texture = forgedTex;
                    raw.raycastTarget = false;
                }
            }

            _heroNameTxt.text = item.Title;
            _heroDescTxt.text = item.LoreInscription;

            _finishChipsHost.DestroyChildren();
            var perks = ForgedPerkEvaluator.GetItemPerkBadges(item);
            for (int i = 0; i < perks.Count; i++)
            {
                AddFinishChip(_finishChipsHost, perks[i], primaryCol);
            }
            AddFinishChip(_finishChipsHost, "Tour Mode Only · 0% Quickplay", MaterialTokens.TextSecondary);

            if (eq)
            {
                _walletAfterTxt.text = $"Equipped on <color=#4ADE80><b>{shopper?.DisplayName}</b></color> {dot} Press [GREEN] to unequip";
                _buyCta.Bind(new FretActionButtonProps("UNEQUIP 1-OF-1", FretButtonVariant.SecondaryTonal, MaterialTokens.Emerald, HandlePrimaryAction));
            }
            else
            {
                _walletAfterTxt.text = $"1-of-1 Signature Artifact {dot} Instant free equip";
                _buyCta.Bind(new FretActionButtonProps("EQUIP 1-OF-1 GEAR", FretButtonVariant.PrimaryCyan, MaterialTokens.Emerald, HandlePrimaryAction));
            }
        }

        private static void AddMiniSwatch(RectTransform parent, string label, Color color)
        {
            var wrap = MaterialLayout.CreateChild(parent, $"Sw_{label}");
            MaterialLayout.SetLayout(wrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(wrap, spacing: 6f, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateStatusDot(wrap, color, size: 12f);
            var t = MaterialLayout.CreateText(wrap, label, 13f, MaterialTokens.TextSecondary, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(t, height: 18f, flexW: 0f, flexH: 0f);
        }

        private static void AddFinishChip(RectTransform parent, string label, Color color)
        {
            var pill = new BadgePill(fontSize: 12.5f, padX: 10, padY: 4, radius: 7, weight: FontWeight.SemiBold);
            pill.Mount(parent);
            pill.Bind(new BadgePillProps(label, MaterialTokens.BgWell, color));
        }

        private void BindFooter()
        {
            var entry = FocusedEntry;
            string backLabel = _openedFromActiveTour ? "Back to Active Tour" : "Back";
            string greenLabel = entry != null && entry.IsForgeBlueprint
                ? "Forge 1-of-1 (1 FT)"
                : entry != null && entry.ForgedItem != null
                    ? (entry.ForgedItem.IsEquipped ? "Unequip 1-of-1" : "Equip 1-of-1")
                    : entry != null && entry.LiveItem != null && ShopCosmeticApplier.IsVenueCategory(entry.LiveItem.Category) &&
                      CouchSessionService.GetActiveAccount() is { } sAcc && AccountContainer.OwnsUnlock(sAcc.Id, entry.LiveItem.Category, entry.LiveItem.Id) && IsItemEquipped(sAcc, entry.LiveItem)
                        ? "Unequip Venue"
                        : "Buy & Equip";
            string orangeLabel = entry != null && entry.IsForgeBlueprint
                ? $"Auto-Equip: {(_autoEquipOnForge ? "ON" : "OFF")}"
                : "Reset Defaults";

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, greenLabel, OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, backLabel, OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Switch Shopper", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Next Filter", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, orangeLabel, OnFretOrange),
                },
                RightCaption = "CONTEXTUAL GEAR SHOP · 05B",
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
                ToastManager.ToastInformation($"AI Forge Auto-Equip: {(_autoEquipOnForge ? "ON" : "OFF")}");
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
                ToastManager.ToastSuccess($"★ Forged 1-of-1 {outcome.Item.RarityTier}: {outcome.Item.Title}!");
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
            ResolveBandTourContext(effectiveBand, shopper.Id, out _, out var completedTourIds, out string? activeTourTag, out var completedTourTags);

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

            if (!owned)
            {
                if (!AccountContainer.PurchaseShopItem(shopper.Id, bandEra, item, out string err, out var newlyUnlocked, effectiveBand, activeTourTag, completedTourTags, completedTourIds))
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

        private static string ShortTransport(string transportName)
        {
            if (transportName.Contains("Van", StringComparison.OrdinalIgnoreCase)) return "Van";
            if (transportName.Contains("Bus", StringComparison.OrdinalIgnoreCase)) return "Bus";
            if (transportName.Contains("Jet", StringComparison.OrdinalIgnoreCase)) return "Jet";
            return "Garage";
        }
    }
}
