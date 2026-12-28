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
    /// 10-Foot Guitar Material Screen 05 ("Gear Shop &amp; Cosmetics Locker"):
    /// Live [YELLOW] Couch Shopper Switcher, [BLUE] Category Pill Rail (Highways, Fret Gems, Badges,
    /// Guitars &amp; Bass, Drums, Mics, ★ AI Forge), quiet 1D left strum rail, 65% Live Visual Showroom
    /// Stage (real color-accurate Highway deck, 5-Gem palette, and Nameplate previews), and full
    /// purchase + equip integration via <see cref="AccountContainer.PurchaseShopItem"/> and
    /// <see cref="ShopCosmeticApplier"/>.
    /// </summary>
    public sealed class GearShopMenu : MaterialScreenBase
    {
        private sealed class CatalogEntry
        {
            public ShopItemDefinition? LiveItem;
            public string PreviewId = string.Empty;
            public string Name = string.Empty;
            public string Subtitle = string.Empty;
            public string Description = string.Empty;
            public string CategoryTab = string.Empty;
            public int RequiredEra = 1;
            public long Price;
            public int ForgeTokenCost;
            public Color SwatchPrimary = MaterialTokens.Cyan;
            public bool IsMilestone6Preview;
        }

        private static readonly (string Id, string Label, bool IsForge)[] Categories =
        {
            ("Highway", "Highways", false),
            ("ColorProfile", "Fret Gems", false),
            ("Badge", "Badges", false),
            ("Guitars", "Guitars & Bass", false),
            ("Drums", "Drums", false),
            ("Mics", "Mics", false),
            ("AIForge", "AI Forge", true),
        };

        private readonly List<CatalogEntry> _visibleEntries = new();

        private MaterialScreenShell _shell = null!;
        private RectTransform _shopperStripHost = null!;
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

        private string _activeCategory = "Highway";
        private string? _lastFocusedItemId;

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
            YARG.Online.OnlineSessionManager.SetLocalActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity.InGearShop);
            YARG.Online.OnlineSessionManager.SessionStateChanged += MarkDirty;
        }

        protected override void OnScreenClosed()
        {
            YARG.Online.OnlineSessionManager.SessionStateChanged -= MarkDirty;
        }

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
            MaterialLayout.AddHLayout(bar, spacing: 14f, padding: new RectOffset(36, 36, 0, 0), align: TextAnchor.MiddleLeft);

            var title = MaterialLayout.CreateText(bar, "GEAR SHOP", 38f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            title.characterSpacing = 2.0f;
            MaterialLayout.SetLayout(title, height: MaterialLayout.SafeLineHeight(38f), flexW: 0f, flexH: 0f);

            var shopperPillWrap = MaterialLayout.CreatePanel(bar, "ShopperStrip", MaterialTokens.BgTonal, radius: 18);
            MaterialLayout.SetLayout(shopperPillWrap, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(shopperPillWrap, spacing: 7f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateFretDot(shopperPillWrap, MaterialTokens.Gold, width: 16f, height: 11f);

            _shopperStripHost = MaterialLayout.CreateChild(shopperPillWrap, "ShopperTabs");
            MaterialLayout.SetLayout(_shopperStripHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_shopperStripHost, spacing: 5f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            MountInlineStat(bar, "WALLET", MaterialTokens.Emerald, out _walletValTxt);
            MountInlineStat(bar, "FORGE", MaterialTokens.Gold, out _forgeValTxt);
            MountInlineStat(bar, "ERA", MaterialTokens.Cyan, out _eraValTxt);
        }

        private static void MountInlineStat(RectTransform parent, string label, Color valColor, out TextMeshProUGUI valTxt)
        {
            var wrap = MaterialLayout.CreateChild(parent, $"Stat_{label}");
            MaterialLayout.SetLayout(wrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(wrap, spacing: 8f, padding: new RectOffset(6, 0, 0, 0), align: TextAnchor.MiddleRight);

            var k = MaterialLayout.CreateText(wrap, label, 13f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(k, height: 20f, flexW: 0f, flexH: 0f);

            valTxt = MaterialLayout.CreateText(wrap, "-", 21f, valColor, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(valTxt, height: MaterialLayout.SafeLineHeight(21f), flexW: 0f, flexH: 0f);
        }

        private void MountShowroomStage(RectTransform stageRoot)
        {
            // Top bar inside showroom
            var top = MaterialLayout.CreateChild(stageRoot, "ShowroomTop");
            MaterialLayout.SetLayout(top, height: 32f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 12f, align: TextAnchor.MiddleLeft);

            _stageBadge = new BadgePill(fontSize: MaterialTokens.TypeFloor, padX: 13, padY: 5, radius: 14);
            _stageBadge.Mount(top);

            MaterialLayout.CreateSpacer(top, flexW: true);

            var comboWrap = MaterialLayout.CreatePanel(top, "ComboPill", MaterialTokens.BgWell, radius: 14);
            MaterialLayout.SetLayout(comboWrap, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(comboWrap, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _comboPillTxt = MaterialLayout.CreateText(comboWrap, string.Empty, 13.5f, MaterialTokens.TextSecondary, FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_comboPillTxt, height: 20f, flexW: 0f, flexH: 0f);

            // Live Visual Preview Stage (254px dark spotlight box, centered natural-aspect previews)
            _visualStageHost = MaterialLayout.CreatePanel(stageRoot, "LiveVisualStage", MaterialTokens.Hex("#070C1B"), radius: 18);
            MaterialLayout.SetLayout(_visualStageHost, height: 254f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_visualStageHost, spacing: 10f, padding: new RectOffset(28, 28, 16, 16), align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);

            MaterialLayout.CreateSpacer(stageRoot, flexH: true);

            // Bottom Meta + Buy CTA Panel
            var bottomRow = MaterialLayout.CreateChild(stageRoot, "ItemMetaRow");
            MaterialLayout.SetLayout(bottomRow, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(bottomRow, spacing: 22f, align: TextAnchor.LowerLeft, expandWidth: false, expandHeight: false);

            var leftMeta = MaterialLayout.CreateChild(bottomRow, "LeftMeta");
            MaterialLayout.SetLayout(leftMeta, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(leftMeta, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _heroNameTxt = MaterialLayout.CreateText(leftMeta, string.Empty, 32f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            _heroNameTxt.characterSpacing = 0.8f;
            MaterialLayout.SetLayout(_heroNameTxt, height: MaterialLayout.SafeLineHeight(32f), flexW: 1f, flexH: 0f);

            _heroDescTxt = MaterialLayout.CreateText(leftMeta, string.Empty, 15.5f, MaterialTokens.TextSecondary, FontWeight.Regular, wrap: true);
            MaterialLayout.SetLayout(_heroDescTxt, flexW: 1f, flexH: 0f, minH: 40f);

            _finishChipsHost = MaterialLayout.CreateChild(leftMeta, "FinishChips");
            MaterialLayout.SetLayout(_finishChipsHost, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_finishChipsHost, spacing: 8f, align: TextAnchor.MiddleLeft);

            var buyCol = MaterialLayout.CreateChild(bottomRow, "BuyPanel");
            MaterialLayout.SetLayout(buyCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(buyCol, spacing: 9f, align: TextAnchor.LowerRight, expandWidth: false, expandHeight: false);

            _walletAfterTxt = MaterialLayout.CreateText(buyCol, string.Empty, 14.5f, MaterialTokens.TextSecondary, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_walletAfterTxt, height: 20f, flexW: 0f, flexH: 0f);

            _buyCta = new FretActionButton(height: 56f, fontSize: 24f, padX: 26, minWidth: 250f);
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

            // 1. Top Bar Shopper Switcher + Stats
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
                MaterialLayout.SetLayout(tab, height: 26f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(tab, spacing: 5f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);

                if (active)
                {
                    MaterialLayout.CreateStatusDot(tab, MaterialTokens.Cyan, size: 6f);
                }

                string label = active ? entry.Account.DisplayName : $"{entry.Account.DisplayName} (${entry.Account.CurrencyBalance:N0})";
                var txt = MaterialLayout.CreateText(tab, label, 13f, active ? Color.white : MaterialTokens.TextSecondary, active ? FontWeight.Bold : FontWeight.Medium, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(txt, height: 18f, flexW: 0f, flexH: 0f);

                Guid capturedId = entry.Account.Id;
                MaterialLayout.MakeInteractive(tab, () =>
                {
                    CouchSessionService.SetActiveAccount(capturedId);
                    RefreshScreen();
                });
            }

            _walletValTxt.text = $"${shopper?.CurrencyBalance ?? 0L:N0}";
            _forgeValTxt.text = $"{shopper?.ForgeTokens ?? 0} FT";
            _eraValTxt.text = $"{bandEra} {dot} {ShortTransport(eraInfo.TransportName)}";

            // 2. Category Pill Rail ([BLUE])
            string star = MaterialTokens.StarGlyph();
            var catPills = new List<PivotPillItem>(Categories.Length);
            foreach (var c in Categories)
            {
                string lbl = c.IsForge ? $"{star} {c.Label} ({shopper?.ForgeTokens ?? 0} FT)" : c.Label;
                catPills.Add(new PivotPillItem(c.Id, lbl, null, c.IsForge ? MaterialTokens.Gold : null));
            }
            _categoryRail.Bind(new PivotPillRailProps
            {
                Items = catPills,
                ActiveId = _activeCategory,
                ShowBlueFretIndicator = true,
                RightHintText = "[BLUE] / LEFT·RIGHT TO SWITCH TYPE",
            });

            // 3. Populate Left 1D Strum Spine for active category
            BuildEntriesForActiveCategory(dot);
            var rows = new List<SpineRowProps>(_visibleEntries.Count);
            foreach (var entry in _visibleEntries)
            {
                bool owned = entry.LiveItem != null && shopper != null &&
                    AccountContainer.OwnsUnlock(shopper.Id, entry.LiveItem.Category, entry.LiveItem.Id);
                bool equipped = owned && entry.LiveItem != null && shopper != null && IsItemEquipped(shopper, entry.LiveItem);
                bool eraLocked = bandEra < entry.RequiredEra;

                string cueText;
                Color cueCol;
                Color cueBg;

                if (entry.IsMilestone6Preview)
                {
                    cueText = entry.ForgeTokenCost > 0 ? $"{entry.ForgeTokenCost} FT" : "M6 SOON";
                    cueCol = MaterialTokens.Gold;
                    cueBg = MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.16f);
                }
                else if (equipped)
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
                else if (eraLocked)
                {
                    cueText = $"ERA {entry.RequiredEra}";
                    cueCol = MaterialTokens.Gold;
                    cueBg = MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.16f);
                }
                else
                {
                    cueText = $"${entry.Price:N0}";
                    cueCol = MaterialTokens.CyanDarkText;
                    cueBg = MaterialTokens.Cyan;
                }

                string embText = entry.IsMilestone6Preview ? star : entry.LiveItem?.Category switch
                {
                    "Highway" => "HW",
                    "ColorProfile" => "GM",
                    "Badge" => "BG",
                    "Guitar" => "3D",
                    "Bass" => "3D",
                    "Vocals" => "3D",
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

        private void BuildEntriesForActiveCategory(string dot)
        {
            _visibleEntries.Clear();

            var band = ResolveEffectiveShopBand(CouchSessionService.GetActiveBand());
            var shopper = CouchSessionService.GetActiveAccount();
            var ownedIds = shopper != null
                ? AccountContainer.GetOwnedUnlockItemIds(shopper.Id)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ResolveBandTourContext(band, shopper?.Id ?? Guid.Empty, out var completedTourIds, out string? activeTourTag, out var completedTourTags);

            if (_activeCategory is "Highway" or "ColorProfile" or "Badge")
            {
                var liveItems = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                    band,
                    completedTourIds,
                    ownedIds,
                    activeTourTag,
                    completedTourTags,
                    categoryFilter: _activeCategory);

                foreach (var item in liveItems)
                {
                    Color swatch = item.Category switch
                    {
                        "Highway" => MaterialTokens.Hex(item.Highway?.StarPower ?? "#00D3FF"),
                        "ColorProfile" => MaterialTokens.Hex(item.Gems?.Green ?? "#22C55E"),
                        _ => MaterialTokens.Hex(item.BadgeColor ?? "#FACC15"),
                    };

                    string catDisplay = item.Category == "ColorProfile" ? "Fret Gems" : item.Category;
                    string scopeTag = item.UnlockScope == ShopUnlockScope.CompletedTourOnly
                        ? $"Tour Trophy {dot} "
                        : item.UnlockScope == ShopUnlockScope.ActiveOrCompletedTour
                            ? $"Tour Exclusive {dot} "
                            : item.IsPrestige ? $"Prestige {dot} " : string.Empty;
                    _visibleEntries.Add(new CatalogEntry
                    {
                        LiveItem = item,
                        PreviewId = item.Id,
                        Name = item.Name,
                        Subtitle = $"{scopeTag}{catDisplay} {dot} Era {item.RequiredEra}",
                        Description = item.Description,
                        CategoryTab = _activeCategory,
                        RequiredEra = item.RequiredEra,
                        Price = item.Price,
                        SwatchPrimary = swatch,
                        IsMilestone6Preview = false,
                    });
                }
                return;
            }

            // Guitars & Bass tab: show ONLY real contextual 3D .yarginst items (no fake placeholders when live gear exists!)
            if (_activeCategory == "Guitars")
            {
                var liveGuitars = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                        band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Guitar")
                    .Concat(TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                        band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Bass"))
                    .OrderByDescending(i => i.UnlockScope != ShopUnlockScope.Core)
                    .ThenBy(i => i.RequiredEra)
                    .ThenBy(i => i.Price)
                    .ToList();

                foreach (var item in liveGuitars)
                {
                    string scopeTag = item.UnlockScope == ShopUnlockScope.CompletedTourOnly
                        ? $"Tour Trophy {dot} "
                        : item.UnlockScope == ShopUnlockScope.ActiveOrCompletedTour
                            ? $"Tour Exclusive {dot} "
                            : item.IsPrestige ? $"Prestige {dot} " : string.Empty;
                    _visibleEntries.Add(new CatalogEntry
                    {
                        LiveItem = item,
                        PreviewId = item.Id,
                        Name = item.Name,
                        Subtitle = $"{scopeTag}3D Stage {item.Category} {dot} Era {item.RequiredEra}",
                        Description = item.Description,
                        CategoryTab = _activeCategory,
                        RequiredEra = item.RequiredEra,
                        Price = item.Price,
                        SwatchPrimary = MaterialTokens.Cyan,
                        IsMilestone6Preview = false,
                    });
                }

                if (liveGuitars.Count == 0)
                {
                    _visibleEntries.Add(MakePreview("m6_strat", "Unlock Tour Guitars", $"Complete Tours to Unlock 3D Gear", "Commit your band to a Tour or reach higher Eras to unlock contextual 3D stage guitars.", 1, 0, MaterialTokens.Amber));
                }
            }
            else if (_activeCategory == "Drums")
            {
                _visibleEntries.Add(MakePreview("m6_kit_noir", "Stage Noir Acrylic Kit", $"4-Lane / Pro Drums {dot} Era 2", "Smoked obsidian shells with cyan rim LEDs reactive to overdrive activation.", 2, 0, MaterialTokens.Cyan));
                _visibleEntries.Add(MakePreview("m6_kit_brass", "Arena Hammered Brass", $"Pro Drums {dot} Era 3", "Warm tungsten-lit brass cymbals and custom resonant kick head.", 3, 0, MaterialTokens.Gold));
            }
            else if (_activeCategory == "Mics")
            {
                var liveMics = TourSessionManager.ShopCatalog.GetVisibleItemsForBand(
                    band, completedTourIds, ownedIds, activeTourTag, completedTourTags, categoryFilter: "Vocals");
                foreach (var item in liveMics)
                {
                    _visibleEntries.Add(new CatalogEntry
                    {
                        LiveItem = item,
                        PreviewId = item.Id,
                        Name = item.Name,
                        Subtitle = $"3D Stage Mic {dot} Era {item.RequiredEra}",
                        Description = item.Description,
                        CategoryTab = _activeCategory,
                        RequiredEra = item.RequiredEra,
                        Price = item.Price,
                        SwatchPrimary = MaterialTokens.Sky,
                        IsMilestone6Preview = false,
                    });
                }

                if (liveMics.Count == 0)
                {
                    _visibleEntries.Add(MakePreview("m6_mic_chrome", "Vintage Ribbon Chrome", $"Vocals & Harmony {dot} Era 1", "Classic brushed aluminum broadcast vocal mic with stage-noir stand.", 1, 0, MaterialTokens.Sky));
                }
            }
            else
            {
                _visibleEntries.Add(MakePreview("m6_ai_axe", "AI-Forged Signature Axe", $"1-of-1 Gig Custom {dot} Milestone 6", "Spend 1 Forge Token earned from Classic Headliners & Wagers to forge a 1-of-1 Gemini-generated signature guitar finish.", 1, 1, MaterialTokens.Gold));
                _visibleEntries.Add(MakePreview("m6_ai_highway", "AI-Forged Custom Highway", $"1-of-1 Runway Art {dot} Milestone 6", "Generate a custom Stage Noir highway artwork inspired by your Band's name and Era transport.", 2, 1, MaterialTokens.Cyan));
            }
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
            out HashSet<string> completedTourIds,
            out string? activeTourTag,
            out HashSet<string> completedTourTags)
        {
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

            if (band == null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(activeTourTag))
            {
                var activeTour = AccountContainer.TryRestoreActiveTour(band);
                if (activeTour != null)
                {
                    activeTourTag = activeTour.UnlockShopTag;
                    if (string.IsNullOrWhiteSpace(activeTourTag) && activeTour.Tags.Count > 0)
                    {
                        activeTourTag = activeTour.Tags[0];
                    }
                }
                else if (!string.IsNullOrWhiteSpace(band.ActiveTourId))
                {
                    if (band.ActiveTourId.StartsWith("artist_", StringComparison.OrdinalIgnoreCase)) activeTourTag = "artist_cover";
                    else if (band.ActiveTourId.StartsWith("genre_", StringComparison.OrdinalIgnoreCase)) activeTourTag = "genre_master";
                    else if (band.ActiveTourId.StartsWith("decade_", StringComparison.OrdinalIgnoreCase)) activeTourTag = band.ActiveTourId;
                }
            }

            foreach (var cid in completedTourIds)
            {
                var tour = TourSessionManager.TourCatalog.GetTour(cid);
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
                    if (cid.StartsWith("artist_", StringComparison.OrdinalIgnoreCase)) completedTourTags.Add("artist_cover");
                    else if (cid.StartsWith("genre_", StringComparison.OrdinalIgnoreCase)) completedTourTags.Add("genre_master");
                    else if (cid.StartsWith("decade_", StringComparison.OrdinalIgnoreCase)) completedTourTags.Add(cid);
                }
            }
        }

        private static CatalogEntry MakePreview(string id, string name, string sub, string desc, int era, int ftCost, Color swatch) => new()
        {
            PreviewId = id,
            Name = name,
            Subtitle = sub,
            Description = desc,
            RequiredEra = era,
            ForgeTokenCost = ftCost,
            SwatchPrimary = swatch,
            IsMilestone6Preview = true,
        };

        private void BindShowroomStage()
        {
            var entry = FocusedEntry;
            var shopper = CouchSessionService.GetActiveAccount();
            var band = ResolveEffectiveShopBand(CouchSessionService.GetActiveBand());
            int bandEra = band?.CurrentEra ?? 1;
            string dot = MaterialTokens.MidDot();

            if (entry == null)
            {
                return;
            }

            string stageType = entry.IsMilestone6Preview ? "MILESTONE 6 PREVIEW" : entry.LiveItem!.Category switch
            {
                "Highway" => $"SHOWROOM {dot} ERA {entry.RequiredEra} HIGHWAY",
                "ColorProfile" => $"SHOWROOM {dot} ERA {entry.RequiredEra} FRET GEMS",
                "Guitar" => $"SHOWROOM {dot} ERA {entry.RequiredEra} 3D GUITAR",
                "Bass" => $"SHOWROOM {dot} ERA {entry.RequiredEra} 3D BASS",
                "Vocals" => $"SHOWROOM {dot} ERA {entry.RequiredEra} 3D MIC",
                _ => $"SHOWROOM {dot} ERA {entry.RequiredEra} BADGE",
            };
            _stageBadge.Bind(new BadgePillProps(
                stageType,
                MaterialTokens.WithAlpha(entry.SwatchPrimary, 0.16f),
                entry.SwatchPrimary));

            _comboPillTxt.text = shopper != null
                ? $"Shopper: <color=#00D3FF><b>{shopper.DisplayName}</b></color>  {dot}  Syncs to Linked Profiles"
                : "Pure Cosmetic · Zero Gameplay Paywall";

            RenderLiveVisualPreview(entry, shopper);

            _heroNameTxt.text = entry.Name;
            _heroDescTxt.text = entry.Description;

            _finishChipsHost.DestroyChildren();
            AddFinishChip(_finishChipsHost, $"Era {entry.RequiredEra}+", MaterialTokens.Cyan);
            if (entry.LiveItem != null && ShopCosmeticApplier.IsInstrumentCategory(entry.LiveItem.Category))
            {
                AddFinishChip(_finishChipsHost, "Live 3D .yarginst", MaterialTokens.Gold);
            }
            else if (entry.LiveItem?.Highway != null && !string.IsNullOrWhiteSpace(entry.LiveItem.Highway.BackgroundTexture))
            {
                AddFinishChip(_finishChipsHost, "Custom Texture Deck", MaterialTokens.Gold);
            }
            AddFinishChip(_finishChipsHost, "Pure Cosmetic", MaterialTokens.EmeraldMint);
            AddFinishChip(_finishChipsHost, shopper != null ? $"Syncs to {shopper.DisplayName}" : "Account-Wide", MaterialTokens.TextSecondary);

            // Buy / Equip CTA State
            if (entry.IsMilestone6Preview)
            {
                _walletAfterTxt.text = entry.ForgeTokenCost > 0
                    ? $"Available Forge Tokens: <color=#FACC15><b>{shopper?.ForgeTokens ?? 0} FT</b></color>"
                    : "3D Stage Showroom unlocks in Milestone 6";
                _buyCta.Bind(new FretActionButtonProps(
                    "MILESTONE 6 PREVIEW",
                    FretButtonVariant.MutedLocked,
                    null,
                    HandlePrimaryAction));
                return;
            }

            var item = entry.LiveItem!;
            bool owned = shopper != null && AccountContainer.OwnsUnlock(shopper.Id, item.Category, item.Id);
            bool equipped = owned && shopper != null && IsItemEquipped(shopper, item);
            bool eraLocked = bandEra < item.RequiredEra;
            long wallet = shopper?.CurrencyBalance ?? 0L;

            if (equipped)
            {
                _walletAfterTxt.text = $"Currently equipped on <color=#4ADE80><b>{shopper?.DisplayName}</b></color>";
                _buyCta.Bind(new FretActionButtonProps(
                    "EQUIPPED",
                    FretButtonVariant.SecondaryTonal,
                    MaterialTokens.Emerald,
                    HandlePrimaryAction));
            }
            else if (owned)
            {
                _walletAfterTxt.text = $"Already owned {dot} Free instant equip";
                _buyCta.Bind(new FretActionButtonProps(
                    "EQUIP NOW",
                    FretButtonVariant.PrimaryCyan,
                    MaterialTokens.Emerald,
                    HandlePrimaryAction));
            }
            else if (eraLocked)
            {
                _walletAfterTxt.text = $"Requires Band Era {item.RequiredEra} (Current: Era {bandEra})";
                _buyCta.Bind(new FretActionButtonProps(
                    $"LOCKED {dot} ERA {item.RequiredEra}",
                    FretButtonVariant.MutedLocked,
                    null,
                    HandlePrimaryAction));
            }
            else if (wallet < item.Price)
            {
                long shortBy = item.Price - wallet;
                _walletAfterTxt.text = $"Need <color=#FCA5A5><b>${shortBy:N0}</b></color> more (Wallet: ${wallet:N0})";
                _buyCta.Bind(new FretActionButtonProps(
                    $"NEED ${item.Price:N0}",
                    FretButtonVariant.DangerCrimson,
                    null,
                    HandlePrimaryAction));
            }
            else
            {
                long after = wallet - item.Price;
                _walletAfterTxt.text = $"{shopper?.DisplayName} After Purchase: <color=#22C55E><b>${after:N0}</b></color>";
                _buyCta.Bind(new FretActionButtonProps(
                    $"BUY & EQUIP {dot} ${item.Price:N0}",
                    FretButtonVariant.PrimaryCyan,
                    MaterialTokens.Emerald,
                    HandlePrimaryAction));
            }
        }

        private void RenderLiveVisualPreview(CatalogEntry entry, PlayerAccountRecord? shopper)
        {
            _visualStageHost.DestroyChildren();

            // Subtle floor glow inside spotlight box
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

            if (entry.LiveItem != null && string.Equals(entry.LiveItem.Category, "Highway", StringComparison.OrdinalIgnoreCase))
            {
                var pal = entry.LiveItem.Highway ?? new ShopHighwayPalette();
                Color c1 = MaterialTokens.Hex(pal.Base1);
                Color c2 = MaterialTokens.Hex(pal.Base2);
                Color pat = MaterialTokens.Hex(pal.Pattern);
                Color sp = MaterialTokens.Hex(pal.StarPower);
                Color g2 = MaterialTokens.Hex(pal.Groove2);

                var customTex = ShopArtCache.GetTexture(entry.LiveItem.PreviewImage ?? pal.BackgroundTexture);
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
                    // Crop middle section of tall 1:2 vertical texture cleanly without stretching
                    raw.uvRect = new Rect(0f, 0.24f, 1f, 0.44f);
                    raw.raycastTarget = false;

                    // Overlay 5 crisp fret gems at bottom strikeline to show real note contrast!
                    var strikeRow = MaterialLayout.CreateChild(deckFrame, "StrikeGems");
                    strikeRow.anchorMin = new Vector2(0.08f, 0.08f);
                    strikeRow.anchorMax = new Vector2(0.92f, 0.24f);
                    strikeRow.offsetMin = Vector2.zero;
                    strikeRow.offsetMax = Vector2.zero;
                    MaterialLayout.AddHLayout(strikeRow, spacing: 10f, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);
                    Color[] laneFrets = { MaterialTokens.Emerald, MaterialTokens.Crimson, MaterialTokens.Gold, MaterialTokens.Blue, MaterialTokens.Amber };
                    for (int lane = 0; lane < 5; lane++)
                    {
                        var gem = MaterialLayout.CreatePanel(strikeRow, $"Gem_{lane}", laneFrets[lane], radius: 11, borderColor: Color.white, borderThickness: 1);
                        MaterialLayout.SetLayout(gem, height: 20f, flexW: 1f, flexH: 0f);
                    }
                }
                else
                {
                    var deck = MaterialLayout.CreatePanel(_visualStageHost, "HighwayDeck", c1, radius: 14, borderColor: sp, borderThickness: 3);
                    MaterialLayout.SetLayout(deck, width: 340f, height: 182f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(deck, spacing: 14f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);

                    Color[] laneFrets = { MaterialTokens.Emerald, MaterialTokens.Crimson, MaterialTokens.Gold, MaterialTokens.Blue, MaterialTokens.Amber };
                    for (int lane = 0; lane < 5; lane++)
                    {
                        Color laneCol = lane % 2 == 0 ? MaterialTokens.WithAlpha(c2, 0.72f) : MaterialTokens.WithAlpha(pat, 0.52f);
                        var strip = MaterialLayout.CreatePanel(deck, $"Lane_{lane}", laneCol, radius: 6);
                        MaterialLayout.SetLayout(strip, flexW: 1f, flexH: 1f);
                        MaterialLayout.AddVLayout(strip, spacing: 0f, padding: new RectOffset(6, 6, 12, 12), align: TextAnchor.LowerCenter, expandWidth: true, expandHeight: false);

                        MaterialLayout.CreateSpacer(strip, flexH: true);
                        var gem = MaterialLayout.CreatePanel(strip, "Gem", laneFrets[lane], radius: 12, borderColor: Color.white, borderThickness: 1);
                        MaterialLayout.SetLayout(gem, height: 22f, flexW: 1f, flexH: 0f);
                    }
                }

                // Star Power / Groove Swatch caption under deck
                var swRow = MaterialLayout.CreateChild(_visualStageHost, "PaletteSwatches");
                MaterialLayout.SetLayout(swRow, height: 24f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(swRow, spacing: 12f, padding: new RectOffset(0, 0, 10, 0), align: TextAnchor.MiddleCenter);
                AddMiniSwatch(swRow, customTex != null ? "Custom Art" : "Deck", customTex != null ? sp : c2);
                AddMiniSwatch(swRow, "Groove", g2);
                AddMiniSwatch(swRow, "Star Power", sp);
                return;
            }

            if (entry.LiveItem != null && string.Equals(entry.LiveItem.Category, "ColorProfile", StringComparison.OrdinalIgnoreCase))
            {
                var gems = entry.LiveItem.Gems ?? new ShopGemPalette();
                var row = MaterialLayout.CreateChild(_visualStageHost, "GemsShowcase");
                MaterialLayout.SetLayout(row, height: 100f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 20f, align: TextAnchor.MiddleCenter);

                var cols = new (string Lbl, Color Col)[]
                {
                    ("G", MaterialTokens.Hex(gems.Green)),
                    ("R", MaterialTokens.Hex(gems.Red)),
                    ("Y", MaterialTokens.Hex(gems.Yellow)),
                    ("B", MaterialTokens.Hex(gems.Blue)),
                    ("O", MaterialTokens.Hex(gems.Orange)),
                };
                foreach (var (lbl, col) in cols)
                {
                    var gem = MaterialLayout.CreatePanel(row, $"Gem_{lbl}", col, radius: 34, borderColor: Color.white, borderThickness: 2);
                    MaterialLayout.SetLayout(gem, width: 68f, height: 68f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(gem, align: TextAnchor.MiddleCenter);
                    var t = MaterialLayout.CreateText(gem, lbl, 24f, MaterialTokens.CyanDarkText, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                    MaterialLayout.SetLayout(t, height: 30f, flexW: 0f, flexH: 0f);
                }

                var openBar = MaterialLayout.CreatePanel(_visualStageHost, "OpenNoteBar", MaterialTokens.Hex(gems.Open), radius: 9);
                MaterialLayout.SetLayout(openBar, width: 416f, height: 18f, flexW: 0f, flexH: 0f);

                var spRow = MaterialLayout.CreateChild(_visualStageHost, "SpCaption");
                MaterialLayout.SetLayout(spRow, height: 28f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(spRow, spacing: 10f, padding: new RectOffset(0, 0, 10, 0), align: TextAnchor.MiddleCenter);
                AddMiniSwatch(spRow, "Open Note", MaterialTokens.Hex(gems.Open));
                AddMiniSwatch(spRow, "Star Power Flash", MaterialTokens.Hex(gems.StarPower));
                return;
            }

            if (entry.LiveItem != null && string.Equals(entry.LiveItem.Category, "Badge", StringComparison.OrdinalIgnoreCase))
            {
                Color bCol = MaterialTokens.Hex(entry.LiveItem.BadgeColor ?? "#FACC15");
                var badgeTex = ShopArtCache.GetTexture(entry.LiveItem.BadgeIcon ?? entry.LiveItem.PreviewImage);

                var showcaseRow = MaterialLayout.CreateChild(_visualStageHost, "BadgeShowcaseRow");
                MaterialLayout.SetLayout(showcaseRow, height: 156f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(showcaseRow, spacing: 24f, align: TextAnchor.MiddleCenter);

                if (badgeTex != null)
                {
                    var pinFrame = MaterialLayout.CreatePanel(showcaseRow, "EnamelPinFrame", MaterialTokens.Hex("#070B14"), radius: 18, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.55f), borderThickness: 2);
                    MaterialLayout.SetLayout(pinFrame, width: 152f, height: 152f, flexW: 0f, flexH: 0f);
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

                var nm = MaterialLayout.CreateText(col, shopper?.DisplayName ?? "PLAYER", 30f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
                MaterialLayout.SetLayout(nm, height: MaterialLayout.SafeLineHeight(30f), flexW: 1f, flexH: 0f);

                var badgePill = new BadgePill(fontSize: 15f, padX: 14, padY: 5, radius: 8, weight: FontWeight.Heavy);
                badgePill.Mount(col);
                badgePill.Bind(new BadgePillProps($"[{entry.LiveItem.BadgeTag ?? entry.Name}]", MaterialTokens.WithAlpha(bCol, 0.20f), bCol));
                return;
            }

            if (entry.LiveItem != null && ShopCosmeticApplier.IsInstrumentCategory(entry.LiveItem.Category))
            {
                var heroTex = ShopArtCache.GetTexture(entry.LiveItem.GetEffectivePreviewImage());
                if (heroTex != null)
                {
                    float aspect = heroTex.height > 0 ? (float) heroTex.width / heroTex.height : 4f / 3f;
                    float h = 216f;
                    float w = Mathf.Min(560f, h * aspect);
                    var frame = MaterialLayout.CreatePanel(_visualStageHost, "GuitarHeroFrame", MaterialTokens.Hex("#070B14"), radius: 16, borderColor: MaterialTokens.WithAlpha(entry.SwatchPrimary, 0.50f), borderThickness: 2);
                    MaterialLayout.SetLayout(frame, width: w, height: h, flexW: 0f, flexH: 0f);
                    frame.gameObject.AddComponent<RectMask2D>();

                    var imgGo = MaterialLayout.CreateChild(frame, "GuitarHeroImg");
                    imgGo.anchorMin = Vector2.zero;
                    imgGo.anchorMax = Vector2.one;
                    imgGo.offsetMin = new Vector2(2f, 2f);
                    imgGo.offsetMax = new Vector2(-2f, -2f);
                    var raw = imgGo.gameObject.AddComponent<RawImage>();
                    raw.texture = heroTex;
                    raw.raycastTarget = false;
                    return;
                }
            }

            // Milestone 6 / 3D Hardware Preview Card
            var card = MaterialLayout.CreatePanel(_visualStageHost, "M6Hero", MaterialTokens.WithAlpha(MaterialTokens.BgTonal, 0.85f), radius: 18, borderColor: MaterialTokens.WithAlpha(entry.SwatchPrimary, 0.45f), borderThickness: 2);
            MaterialLayout.SetLayout(card, width: 520f, height: 156f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 8f, padding: new RectOffset(28, 28, 24, 24), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

            var tag = MaterialLayout.CreateText(card, entry.ForgeTokenCost > 0 ? "MILESTONE 6 · GEMINI AI FORGE" : "STAGE NOIR 3D COSMETIC SLOT", 13.5f, entry.SwatchPrimary, FontWeight.Bold, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            tag.characterSpacing = 2.0f;
            MaterialLayout.SetLayout(tag, height: 20f, flexW: 1f, flexH: 0f);

            var big = MaterialLayout.CreateText(card, entry.Name, 32f, MaterialTokens.TextBright, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true);
            MaterialLayout.SetLayout(big, height: MaterialLayout.SafeLineHeight(32f), flexW: 1f, flexH: 0f);

            var note = MaterialLayout.CreateText(card, "Highways, Fret Gems, and Badges are 100% live today — press [BLUE] to browse!", 14f, MaterialTokens.TextSecondary, FontWeight.Medium, TextAlignmentOptions.Center);
            MaterialLayout.SetLayout(note, height: 20f, flexW: 1f, flexH: 0f);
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
            var pill = new BadgePill(fontSize: 13f, padX: 10, padY: 4, radius: 7, weight: FontWeight.SemiBold);
            pill.Mount(parent);
            pill.Bind(new BadgePillProps(label, MaterialTokens.BgWell, color));
        }

        private void BindFooter()
        {
            string dot = MaterialTokens.MidDot();
            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "Buy & Equip", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Back", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Switch Shopper", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Next Category", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Reset Defaults", OnFretOrange),
                },
                RightCaption = $"FRETSHIFT {dot} A YARG FORK",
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
            var shopper = CouchSessionService.GetActiveAccount();
            if (shopper == null) return;
            ShopCosmeticApplier.ResetAccountCosmeticsToDefault(shopper.Id);
            AccountContainer.SetEquippedBadge(shopper.Id, null);
            ToastManager.ToastInformation($"Reset highways, fret gems, 3D instruments & badge to defaults for {shopper.DisplayName}.");
            RefreshScreen();
        }

        private void OnCategorySelected(string catId)
        {
            if (string.Equals(_activeCategory, catId, StringComparison.OrdinalIgnoreCase)) return;
            _activeCategory = catId;
            _lastFocusedItemId = null;
            RefreshScreen();
        }

        private void CycleCategory(int delta)
        {
            int idx = Array.FindIndex(Categories, c => string.Equals(c.Id, _activeCategory, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) idx = 0;
            int next = ((idx + delta) % Categories.Length + Categories.Length) % Categories.Length;
            OnCategorySelected(Categories[next].Id);
        }

        private void HandlePrimaryAction()
        {
            var entry = FocusedEntry;
            var shopper = CouchSessionService.GetActiveAccount();
            if (entry == null || shopper == null) return;

            if (entry.IsMilestone6Preview || entry.LiveItem == null)
            {
                ToastManager.ToastInformation($"{entry.Name} arrives in Milestone 6. Switch to Highways, Fret Gems, or Badges to buy & equip now!");
                return;
            }

            var item = entry.LiveItem;
            var band = ResolveEffectiveShopBand(CouchSessionService.GetActiveBand());
            int bandEra = band?.CurrentEra ?? 1;
            ResolveBandTourContext(band, shopper.Id, out var completedTourIds, out string? activeTourTag, out var completedTourTags);

            bool owned = AccountContainer.OwnsUnlock(shopper.Id, item.Category, item.Id);
            if (!owned)
            {
                if (!AccountContainer.PurchaseShopItem(shopper.Id, bandEra, item, out string err, out var newlyUnlocked, band, activeTourTag, completedTourTags, completedTourIds))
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

                foreach (var profile in YARG.Player.PlayerContainer.Profiles)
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
            foreach (var profile in YARG.Player.PlayerContainer.Profiles)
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
