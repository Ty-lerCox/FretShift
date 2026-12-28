#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core.Input;
using YARG.Helpers.Extensions;
using YARG.Menu;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;

namespace YARG.Tour.UI
{
    /// <summary>
    /// Full-screen Stitch Screen #2 ("02 · Select Your Band"):
    /// 4-Era Transport ladder, 2-column Band cards with Split Career ranks (Arena vs. Session Pro),
    /// roster member badges, + Create New Band, Rename, and inline Recent Band Runs drawer.
    /// </summary>
    public sealed class BandSelectMenu : MonoBehaviour
    {
        private sealed class CardEntry
        {
            public BandRecord? Band;
            public bool IsCreateCard;
            public RectTransform Root = null!;
            public GameObject FocusRing = null!;
        }

        private readonly List<CardEntry> _cards = new();
        private RectTransform? _screenRoot;
        private ScrollRect? _gridScroll;
        private ScrollRect? _runsScroll;
        private NavigationScheme? _scheme;

        private int _selectedIndex;
        private bool _showingRecentRuns;
        private bool _wasDialogOpen;
        private bool _dirty;

        private void Awake()
        {
            TourUiTheme.ConfigureOverlayCanvas(gameObject);
        }

        private void OnEnable()
        {
            _showingRecentRuns = false;
            AccountContainer.AccountsChanged += OnAccountsChanged;
            PushNavigationScheme();
            RebuildUi(preserveBandSelection: false);
        }

        private void OnDisable()
        {
            AccountContainer.AccountsChanged -= OnAccountsChanged;
            if (_scheme != null && Navigator.Instance != null)
            {
                Navigator.Instance.RemoveScheme(_scheme);
                _scheme = null;
            }
        }

        private void Update()
        {
            bool dialogNow = DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing;
            if (_wasDialogOpen && !dialogNow)
            {
                _dirty = true;
            }
            _wasDialogOpen = dialogNow;

            if (_dirty && !dialogNow)
            {
                _dirty = false;
                RebuildUi(preserveBandSelection: true);
            }
        }

        private void OnAccountsChanged()
        {
            _dirty = true;
        }

        private void PushNavigationScheme()
        {
            if (Navigator.Instance == null)
            {
                return;
            }

            if (_scheme != null)
            {
                Navigator.Instance.RemoveScheme(_scheme);
            }

            _scheme = new NavigationScheme(new List<NavigationScheme.Entry>
            {
                new(MenuAction.Green, "Menu.Common.Confirm", OnConfirmPressed),
                new(MenuAction.Red, "Menu.Common.Back", OnBackPressed),
                new(MenuAction.Yellow, "Menu.Common.Select", PromptCreateBand),
                new(MenuAction.Blue, "Menu.Common.Select", PromptRenameFocusedBand),
                new(MenuAction.Orange, "Menu.Common.Select", ToggleRecentRuns),
                new(MenuAction.Up, "Menu.Common.Up", _ => MoveSelection(-1)),
                new(MenuAction.Down, "Menu.Common.Down", _ => MoveSelection(1)),
                new(MenuAction.Left, "Menu.Common.Left", _ => MoveSelection(-1)),
                new(MenuAction.Right, "Menu.Common.Right", _ => MoveSelection(1)),
            }, allowsMusicPlayer: false, suppressHelpBar: true);

            Navigator.Instance.PushSchemeImmediate(_scheme);
        }

        private BandRecord? FocusedBand
        {
            get
            {
                if (_selectedIndex >= 0 && _selectedIndex < _cards.Count && _cards[_selectedIndex].Band != null)
                {
                    return _cards[_selectedIndex].Band;
                }

                return AccountContainer.GetActiveBand();
            }
        }

        private void MoveSelection(int delta)
        {
            if (_showingRecentRuns)
            {
                if (_runsScroll != null)
                {
                    _runsScroll.verticalNormalizedPosition = Mathf.Clamp01(
                        _runsScroll.verticalNormalizedPosition - delta * 0.14f);
                }
                return;
            }

            if (_cards.Count == 0)
            {
                return;
            }

            int prevIndex = _selectedIndex;
            _selectedIndex = ((_selectedIndex + delta) % _cards.Count + _cards.Count) % _cards.Count;

            bool bandEraChanged = (_cards[prevIndex].Band?.CurrentEra ?? -1) != (_cards[_selectedIndex].Band?.CurrentEra ?? -1);
            if (bandEraChanged)
            {
                RebuildUi(preserveBandSelection: true);
            }
            else
            {
                RefreshFocusVisuals();
            }
        }

        private void RefreshFocusVisuals()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                bool focused = i == _selectedIndex;
                if (_cards[i].FocusRing != null)
                {
                    _cards[i].FocusRing.SetActive(focused);
                }
            }

            if (_selectedIndex >= 0 && _selectedIndex < _cards.Count)
            {
                TourUiTheme.ScrollIntoView(_gridScroll, _cards[_selectedIndex].Root);
            }
        }

        private void OnConfirmPressed()
        {
            if (_showingRecentRuns)
            {
                _showingRecentRuns = false;
                RebuildUi(preserveBandSelection: true);
                return;
            }

            if (_selectedIndex < 0 || _selectedIndex >= _cards.Count)
            {
                return;
            }

            var entry = _cards[_selectedIndex];
            if (entry.IsCreateCard || entry.Band == null)
            {
                PromptCreateBand();
                return;
            }

            ActivateBandAndEnterTour(entry.Band);
        }

        private void ActivateBandAndEnterTour(BandRecord band)
        {
            var active = AccountContainer.GetActiveBand();
            if (active == null || active.Id != band.Id)
            {
                AccountContainer.SetActiveBand(band.Id);
                ToastManager.ToastSuccess($"Active Band: {band.BandName}");
            }

            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
            }
        }

        private void OnBackPressed()
        {
            if (_showingRecentRuns)
            {
                _showingRecentRuns = false;
                RebuildUi(preserveBandSelection: true);
                return;
            }

            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.PopMenu();
            }
        }

        private void PromptCreateBand()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            Guid founder = TourSessionManager.ResolvePrimarySeatedAccountId();
            Guid? founderNullable = founder != Guid.Empty ? founder : null;

            AccountDialogs.ShowCreateBandDialog(founderNullable, created =>
            {
                _showingRecentRuns = false;
                _dirty = true;
            });
        }

        private void PromptRenameFocusedBand()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var target = FocusedBand ?? AccountContainer.GetActiveBand();
            if (target == null)
            {
                ToastManager.ToastWarning("Create a Band first before renaming.");
                return;
            }

            AccountDialogs.ShowRenameBandDialog(target, () =>
            {
                _dirty = true;
            });
        }

        private void ToggleRecentRuns()
        {
            if (FocusedBand == null)
            {
                return;
            }

            _showingRecentRuns = !_showingRecentRuns;
            RebuildUi(preserveBandSelection: true);
        }

        private void RebuildUi(bool preserveBandSelection)
        {
            Guid? previousBandId = preserveBandSelection && _selectedIndex >= 0 && _selectedIndex < _cards.Count
                ? _cards[_selectedIndex].Band?.Id
                : null;
            bool wasOnCreate = preserveBandSelection && _selectedIndex >= 0 && _selectedIndex < _cards.Count &&
                _cards[_selectedIndex].IsCreateCard;

            transform.DestroyChildren();
            _cards.Clear();
            _gridScroll = null;
            _runsScroll = null;

            var bands = AccountContainer.GetAllBands();
            var activeBand = AccountContainer.GetActiveBand();
            int totalTourGigs = Math.Max(1, TourSessionManager.TourCatalog.Gigs.Count);
            string dot = TourUiTheme.MidDot();
            string arrow = TourUiTheme.ArrowRight();

            _screenRoot = TourUiTheme.CreateScreenFrame(transform, "BandSelectFrame");

            // 1. Header (78px)
            BuildHeader(_screenRoot, FocusedBand ?? activeBand);

            // 2. 4-Era Transport Tiers Strip
            var previewBand = previousBandId.HasValue
                ? bands.FirstOrDefault(b => b.Id == previousBandId.Value) ?? activeBand
                : activeBand;
            int previewEra = previewBand != null
                ? SplitCareerCalculator.GetEraForFans(previewBand.TotalFans).EraNumber
                : 1;
            BuildTransportStrip(_screenRoot, previewEra, bands.Count, arrow, dot);

            // 3. Body: Either Band Grid OR Recent Band Runs Drawer
            if (_showingRecentRuns && (previewBand ?? activeBand) != null)
            {
                BuildRecentRunsBody(_screenRoot, (previewBand ?? activeBand)!, dot);
            }
            else
            {
                _showingRecentRuns = false;
                BuildBandGridBody(_screenRoot, bands, activeBand, totalTourGigs, dot, arrow);

                // Resolve selected index
                if (wasOnCreate && _cards.Count > 0)
                {
                    _selectedIndex = _cards.Count - 1;
                }
                else if (previousBandId.HasValue)
                {
                    int match = _cards.FindIndex(c => c.Band != null && c.Band.Id == previousBandId.Value);
                    _selectedIndex = match >= 0 ? match : 0;
                }
                else if (activeBand != null)
                {
                    int match = _cards.FindIndex(c => c.Band != null && c.Band.Id == activeBand.Id);
                    _selectedIndex = match >= 0 ? match : 0;
                }
                else
                {
                    _selectedIndex = 0;
                }

                RefreshFocusVisuals();
            }

            // 4. Persistent 48px 5-Fret Footer Dock
            TourUiTheme.CreateFooterDock(
                _screenRoot,
                new[]
                {
                    new TourUiTheme.FretHint(TourUiTheme.Emerald, _showingRecentRuns ? "Close Runs" : "Open Band Tour", OnConfirmPressed),
                    new TourUiTheme.FretHint(TourUiTheme.Crimson, "Back", OnBackPressed),
                    new TourUiTheme.FretHint(TourUiTheme.Gold, "Create Band", PromptCreateBand),
                    new TourUiTheme.FretHint(TourUiTheme.Blue, "Rename Band", PromptRenameFocusedBand),
                    new TourUiTheme.FretHint(TourUiTheme.Amber, _showingRecentRuns ? "Band Cards" : "Recent Runs", ToggleRecentRuns),
                },
                $"SPLIT LADDER: ARENA TOUR (PLASTIC) & SESSION PRO (REAL GUITAR)",
                height: 48f);
        }

        private void BuildHeader(RectTransform parent, BandRecord? activeOrFocused)
        {
            var header = TourUiTheme.CreatePanel(parent, "Header", TourUiTheme.BgTopBar, radius: 0, raycastTarget: false);
            var headerLe = header.gameObject.AddComponent<LayoutElement>();
            headerLe.preferredHeight = 76f;
            headerLe.minHeight = 76f;

            var divider = TourUiTheme.CreateChild(header, "BottomDivider");
            divider.anchorMin = new Vector2(0f, 0f);
            divider.anchorMax = new Vector2(1f, 0f);
            divider.offsetMin = Vector2.zero;
            divider.offsetMax = new Vector2(0f, 1f);
            divider.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var divImg = divider.gameObject.AddComponent<Image>();
            divImg.color = TourUiTheme.BorderSubtle;
            divImg.raycastTarget = false;

            var hlg = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(32, 32, 10, 10);
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var backBtn = TourUiTheme.CreateActionButton(
                header,
                TourUiTheme.ArrowLeft(),
                TourUiTheme.BgSurface,
                TourUiTheme.TextSecondary,
                TourUiTheme.BorderSubtle,
                height: 40f,
                fontSize: 18f,
                onClick: OnBackPressed,
                padX: 13,
                radius: 10);
            backBtn.GetComponent<LayoutElement>().preferredWidth = 42f;

            var titleCol = TourUiTheme.CreateChild(header, "TitleBlock");
            var titleVlg = titleCol.gameObject.AddComponent<VerticalLayoutGroup>();
            titleVlg.spacing = 2f;
            titleVlg.childAlignment = TextAnchor.MiddleLeft;
            titleVlg.childControlWidth = true;
            titleVlg.childControlHeight = true;
            titleVlg.childForceExpandWidth = false;
            titleVlg.childForceExpandHeight = false;
            titleCol.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var title = TourUiTheme.CreateText(
                titleCol,
                _showingRecentRuns && activeOrFocused != null
                    ? $"RECENT RUNS — {activeOrFocused.BandName}"
                    : "SELECT YOUR BAND",
                31f,
                TourUiTheme.TextPrimary,
                FontWeight.Heavy,
                uppercase: true);
            title.characterSpacing = 2.5f;

            TourUiTheme.CreateText(
                titleCol,
                $"Bands own Tour Maps, Fans & Era progression {TourUiTheme.MidDot()} Accounts keep personal Cash, Achievements & Badges",
                12.5f,
                TourUiTheme.TextSecondary,
                FontWeight.Medium);

            if (activeOrFocused != null)
            {
                TourUiTheme.CreateActionButton(
                    header,
                    _showingRecentRuns ? "Back to Bands" : $"Recent Runs ({activeOrFocused.TotalSongsPlayed:N0})",
                    TourUiTheme.BgSurface,
                    TourUiTheme.TextLight,
                    TourUiTheme.BorderStrong,
                    height: 38f,
                    fontSize: 12.5f,
                    onClick: ToggleRecentRuns,
                    padX: 14,
                    radius: 9,
                    weight: FontWeight.SemiBold);

                TourUiTheme.CreateActionButton(
                    header,
                    "Rename Selected",
                    TourUiTheme.BgSurface,
                    TourUiTheme.TextPrimary,
                    TourUiTheme.BorderStrong,
                    height: 38f,
                    fontSize: 12.5f,
                    onClick: PromptRenameFocusedBand,
                    padX: 15,
                    radius: 9,
                    weight: FontWeight.SemiBold);
            }

            TourUiTheme.CreateActionButton(
                header,
                "+ CREATE NEW BAND",
                TourUiTheme.Cyan,
                TourUiTheme.CyanDarkText,
                TourUiTheme.Cyan,
                height: 38f,
                fontSize: 14.5f,
                onClick: PromptCreateBand,
                padX: 16,
                radius: 9,
                uppercase: true,
                weight: FontWeight.Heavy);
        }

        private static void BuildTransportStrip(RectTransform parent, int activeEra, int bandCount, string arrow, string dot)
        {
            var outer = TourUiTheme.CreateChild(parent, "TransportStripWrap");
            var outerLe = outer.gameObject.AddComponent<LayoutElement>();
            outerLe.preferredHeight = 56f;
            outerLe.minHeight = 56f;

            var outerLayout = outer.gameObject.AddComponent<HorizontalLayoutGroup>();
            outerLayout.padding = new RectOffset(32, 32, 10, 2);
            outerLayout.childControlWidth = true;
            outerLayout.childControlHeight = true;
            outerLayout.childForceExpandWidth = true;
            outerLayout.childForceExpandHeight = true;

            var strip = TourUiTheme.CreatePanel(
                outer,
                "TransportStrip",
                TourUiTheme.BgPane,
                radius: 11,
                borderColor: TourUiTheme.BorderSubtle);

            var hlg = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(18, 18, 6, 6);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var label = TourUiTheme.CreateText(strip, "BAND TRANSPORT TIERS", 10.5f, TourUiTheme.TextMuted, FontWeight.Bold, uppercase: true);
            label.characterSpacing = 4f;

            var spacerLeft = TourUiTheme.CreateChild(strip, "SpacerL");
            spacerLeft.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var steps = new (int Era, string Name, string Req)[]
            {
                (1, "Era 1 · Local Garage", "0+"),
                (2, "Era 2 · Tour Van", "500+"),
                (3, "Era 3 · Tour Bus", "2.5K+"),
                (4, "Era 4 · Private Jet", "10K+"),
            };

            for (int i = 0; i < steps.Length; i++)
            {
                var step = steps[i];
                bool reached = activeEra >= step.Era;
                bool isNext = activeEra + 1 == step.Era;

                Color bg = reached
                    ? TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.12f)
                    : isNext
                        ? TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.09f)
                        : new Color(1f, 1f, 1f, 0.03f);
                Color border = reached
                    ? TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.36f)
                    : isNext
                        ? TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.30f)
                        : TourUiTheme.BorderSubtle;
                Color txtColor = reached
                    ? TourUiTheme.Hex("#E2F8FF")
                    : isNext
                        ? TourUiTheme.Gold
                        : TourUiTheme.TextSecondary;

                string stepTitle = step.Name.Replace("·", dot);
                TourUiTheme.CreatePill(
                    strip,
                    $"{stepTitle}  <size=85%><color=#94A3B8>{step.Req}</color></size>",
                    bg,
                    txtColor,
                    border,
                    fontSize: 11.5f,
                    padX: 13,
                    padY: 4,
                    radius: 12,
                    weight: FontWeight.SemiBold);

                if (i < steps.Length - 1)
                {
                    TourUiTheme.CreateText(strip, arrow, 12.5f, TourUiTheme.TextMuted, FontWeight.Bold, TextAlignmentOptions.Center);
                }
            }

            var spacerRight = TourUiTheme.CreateChild(strip, "SpacerR");
            spacerRight.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            string countLabel = bandCount == 1 ? "1 BAND" : $"{bandCount} BANDS";
            var countTxt = TourUiTheme.CreateText(strip, countLabel, 11f, TourUiTheme.TextMuted, FontWeight.Bold, TextAlignmentOptions.MidlineRight);
            countTxt.characterSpacing = 3f;
        }

        private void BuildBandGridBody(
            RectTransform parent,
            List<BandRecord> bands,
            BandRecord? activeBand,
            int totalTourGigs,
            string dot,
            string arrow)
        {
            var bodyWrap = TourUiTheme.CreateChild(parent, "GridBody");
            var bodyLe = bodyWrap.gameObject.AddComponent<LayoutElement>();
            bodyLe.flexibleHeight = 1f;
            bodyLe.flexibleWidth = 1f;
            bodyLe.minHeight = 0f;

            var bodyPad = bodyWrap.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyPad.padding = new RectOffset(32, 32, 12, 12);
            bodyPad.childControlWidth = true;
            bodyPad.childControlHeight = true;
            bodyPad.childForceExpandWidth = true;
            bodyPad.childForceExpandHeight = true;

            _gridScroll = TourUiTheme.CreateVerticalScrollView(bodyWrap, "BandsScroll", spacing: 14f, padding: new RectOffset(4, 4, 4, 6));

            // Build items in 2-column rows so cards stretch cleanly across any aspect ratio
            int totalItems = bands.Count + 1; // +1 for "+ Create New Band" dashed card
            RectTransform? currentRow = null;

            for (int idx = 0; idx < totalItems; idx++)
            {
                if (idx % 2 == 0)
                {
                    currentRow = TourUiTheme.CreateChild(_gridScroll.content, $"Row_{idx / 2}");
                    var rowHlg = currentRow.gameObject.AddComponent<HorizontalLayoutGroup>();
                    rowHlg.spacing = 16f;
                    rowHlg.childAlignment = TextAnchor.UpperLeft;
                    rowHlg.childControlWidth = true;
                    rowHlg.childControlHeight = true;
                    rowHlg.childForceExpandWidth = true;
                    rowHlg.childForceExpandHeight = true;

                    var rowLe = currentRow.gameObject.AddComponent<LayoutElement>();
                    rowLe.preferredHeight = 286f;
                    rowLe.minHeight = 278f;
                }

                int cardIndex = idx;
                if (idx < bands.Count)
                {
                    var band = bands[idx];
                    bool isActive = activeBand != null && band.Id == activeBand.Id;
                    var cardEntry = BuildBandCard(currentRow!, band, isActive, totalTourGigs, cardIndex, dot, arrow);
                    _cards.Add(cardEntry);
                }
                else
                {
                    var createEntry = BuildCreateBandCard(currentRow!, cardIndex);
                    _cards.Add(createEntry);
                }
            }

            // If odd total items, add an invisible spacer in the second column so the last card stays 50% width
            if (totalItems % 2 == 1 && currentRow != null)
            {
                var filler = TourUiTheme.CreateChild(currentRow, "ColumnSpacer");
                var fillerLe = filler.gameObject.AddComponent<LayoutElement>();
                fillerLe.flexibleWidth = 1f;
                fillerLe.preferredWidth = 100f;
            }
        }

        private CardEntry BuildBandCard(
            RectTransform rowParent,
            BandRecord band,
            bool isActive,
            int totalTourGigs,
            int cardIndex,
            string dot,
            string arrow)
        {
            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            var arena = SplitCareerCalculator.GetArenaRank(band.ArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(band.SessionProXp);
            var members = AccountContainer.GetBandMembers(band.Id);
            int clearedCount = AccountContainer.GetPassedGigIds(band.Id).Count;

            Color cardFill = isActive
                ? TourUiTheme.Hex("#162338", 0.97f)
                : era.EraNumber >= 3
                    ? TourUiTheme.Hex("#192030", 0.95f)
                    : TourUiTheme.BgSurface;
            Color cardBorder = isActive
                ? TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.55f)
                : era.EraNumber >= 3
                    ? TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.25f)
                    : TourUiTheme.BorderSubtle;

            var card = TourUiTheme.CreatePanel(rowParent, $"BandCard_{band.BandName}", cardFill, radius: 14, borderColor: cardBorder, borderThickness: 1, raycastTarget: true);
            var cardLe = card.gameObject.AddComponent<LayoutElement>();
            cardLe.flexibleWidth = 1f;
            cardLe.preferredWidth = 100f;

            var focusRing = TourUiTheme.AddFocusRing(card, radius: 14);

            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(20, 20, 17, 15);
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // A. Card Top Row
            var topRow = TourUiTheme.CreateChild(card, "TopRow");
            var topHlg = topRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            topHlg.spacing = 13f;
            topHlg.childAlignment = TextAnchor.MiddleLeft;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;
            topHlg.childForceExpandHeight = false;

            Color embBg = isActive
                ? TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.22f)
                : era.EraNumber >= 3
                    ? TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.20f)
                    : new Color(1f, 1f, 1f, 0.07f);
            Color embText = isActive ? TourUiTheme.Cyan : era.EraNumber >= 3 ? TourUiTheme.Gold : TourUiTheme.Hex("#CBD5E1");
            Color embBorder = isActive
                ? TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.45f)
                : era.EraNumber >= 3
                    ? TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.40f)
                    : TourUiTheme.BorderStrong;

            var emblem = TourUiTheme.CreatePanel(topRow, "Emblem", embBg, radius: 11, borderColor: embBorder);
            var emblemLe = emblem.gameObject.AddComponent<LayoutElement>();
            emblemLe.preferredWidth = 46f;
            emblemLe.preferredHeight = 46f;
            var embLayout = emblem.gameObject.AddComponent<HorizontalLayoutGroup>();
            embLayout.childAlignment = TextAnchor.MiddleCenter;
            embLayout.childControlWidth = true;
            embLayout.childControlHeight = true;
            TourUiTheme.CreateText(emblem, TourUiTheme.BuildMonogram(band.BandName), 20f, embText, FontWeight.Heavy, TextAlignmentOptions.Center);

            var titleBlock = TourUiTheme.CreateChild(topRow, "TitleBlock");
            titleBlock.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var tbVlg = titleBlock.gameObject.AddComponent<VerticalLayoutGroup>();
            tbVlg.spacing = 4f;
            tbVlg.childControlWidth = true;
            tbVlg.childControlHeight = true;
            tbVlg.childForceExpandWidth = true;
            tbVlg.childForceExpandHeight = false;

            TourUiTheme.CreateText(titleBlock, band.BandName, 26f, TourUiTheme.TextPrimary, FontWeight.Heavy, uppercase: true);

            var subLine = TourUiTheme.CreateChild(titleBlock, "EraRow");
            var subHlg = subLine.gameObject.AddComponent<HorizontalLayoutGroup>();
            subHlg.spacing = 8f;
            subHlg.childAlignment = TextAnchor.MiddleLeft;
            subHlg.childControlWidth = true;
            subHlg.childControlHeight = true;
            subHlg.childForceExpandWidth = false;
            subHlg.childForceExpandHeight = false;

            Color eraColor = era.EraNumber >= 3 ? TourUiTheme.Gold : era.EraNumber == 2 ? TourUiTheme.Cyan : TourUiTheme.Hex("#CBD5E1");
            TourUiTheme.CreatePill(
                subLine,
                $"ERA {era.EraNumber} {dot} {era.TransportName.ToUpperInvariant()}",
                TourUiTheme.WithAlpha(eraColor, 0.14f),
                eraColor,
                TourUiTheme.WithAlpha(eraColor, 0.35f),
                fontSize: 9.5f,
                padX: 8,
                padY: 2);

            TourUiTheme.CreateText(
                subLine,
                $"{clearedCount}/{totalTourGigs} Gigs Cleared  <color=#64748B>{dot} {FormatRelativeDate(band.LastPlayedAt)}</color>",
                11.5f,
                TourUiTheme.TextSecondary,
                FontWeight.Medium);

            if (isActive)
            {
                TourUiTheme.CreatePill(topRow, "ACTIVE", TourUiTheme.Cyan, TourUiTheme.CyanDarkText, null, fontSize: 10f, padX: 9, padY: 3);
            }
            else if (era.EraNumber >= 2)
            {
                TourUiTheme.CreatePill(
                    topRow,
                    "WAGERS OPEN",
                    TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.14f),
                    TourUiTheme.Gold,
                    TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.35f),
                    fontSize: 9.5f,
                    padX: 8,
                    padY: 3);
            }
            else
            {
                string sizeTag = members.Count >= 3 ? $"{members.Count} MEMBERS" : "SOLO / CO-OP";
                TourUiTheme.CreatePill(
                    topRow,
                    sizeTag,
                    new Color(1f, 1f, 1f, 0.06f),
                    TourUiTheme.Hex("#CBD5E1"),
                    TourUiTheme.BorderSubtle,
                    fontSize: 9.5f,
                    padX: 8,
                    padY: 3);
            }

            // B. Fans Progress Bar
            var fansWrap = TourUiTheme.CreateChild(card, "FansWrap");
            var fansVlg = fansWrap.gameObject.AddComponent<VerticalLayoutGroup>();
            fansVlg.spacing = 4f;
            fansVlg.childControlWidth = true;
            fansVlg.childControlHeight = true;
            fansVlg.childForceExpandWidth = true;
            fansVlg.childForceExpandHeight = false;

            var fansHead = TourUiTheme.CreateChild(fansWrap, "FansHead");
            var fhHlg = fansHead.gameObject.AddComponent<HorizontalLayoutGroup>();
            fhHlg.childControlWidth = true;
            fhHlg.childControlHeight = true;
            fhHlg.childForceExpandWidth = false;

            string nextLabel = era.IsMaxEra
                ? $"Max Era Reached ({era.TransportName})"
                : $"Fans Progress {arrow} Era {era.EraNumber + 1} ({GetNextTransportName(era.EraNumber + 1)})";
            var leftFanLbl = TourUiTheme.CreateText(fansHead, nextLabel, 11.5f, TourUiTheme.TextSecondary, FontWeight.SemiBold);
            leftFanLbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            float fanRatio = era.IsMaxEra
                ? 1f
                : Mathf.Clamp01((float) (band.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
            int fanPct = Mathf.RoundToInt(fanRatio * 100f);
            string fanRight = era.IsMaxEra
                ? $"{band.TotalFans:N0} FANS (MAX)"
                : $"{band.TotalFans:N0} <color=#64748B>/ {era.NextEraMinFans:N0} ({fanPct}%)</color>";
            TourUiTheme.CreateText(fansHead, fanRight, 11.5f, TourUiTheme.TextPrimary, FontWeight.Bold, TextAlignmentOptions.MidlineRight);

            Color fanBarColor = era.EraNumber >= 3 ? TourUiTheme.Gold : isActive ? TourUiTheme.Cyan : TourUiTheme.TextSecondary;
            TourUiTheme.CreateProgressBar(fansWrap, fanRatio, fanBarColor, height: 6.5f);

            // C. Split Career Rank Boxes (Arena vs Session Pro)
            var ranksRow = TourUiTheme.CreateChild(card, "SplitRanks");
            var ranksHlg = ranksRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            ranksHlg.spacing = 10f;
            ranksHlg.childControlWidth = true;
            ranksHlg.childControlHeight = true;
            ranksHlg.childForceExpandWidth = true;
            ranksHlg.childForceExpandHeight = true;

            BuildRankBox(ranksRow, $"ARENA TOUR {dot} PLASTIC", arena, TourUiTheme.Cyan);
            BuildRankBox(ranksRow, $"SESSION PRO {dot} REAL", session, TourUiTheme.Emerald);

            // Flex spacer pushes Roster Row neatly to the bottom of the card
            var flexSpacer = TourUiTheme.CreateChild(card, "Flex");
            flexSpacer.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            // D. Roster Row + CTA
            var rosterDivider = TourUiTheme.CreateChild(card, "Divider");
            var rdLe = rosterDivider.gameObject.AddComponent<LayoutElement>();
            rdLe.preferredHeight = 1f;
            rdLe.minHeight = 1f;
            var rdImg = rosterDivider.gameObject.AddComponent<Image>();
            rdImg.color = TourUiTheme.BorderSubtle;
            rdImg.raycastTarget = false;

            var rosterRow = TourUiTheme.CreateChild(card, "RosterRow");
            var rrHlg = rosterRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            rrHlg.spacing = 8f;
            rrHlg.childAlignment = TextAnchor.MiddleLeft;
            rrHlg.childControlWidth = true;
            rrHlg.childControlHeight = true;
            rrHlg.childForceExpandWidth = false;
            rrHlg.childForceExpandHeight = false;

            var chipsWrap = TourUiTheme.CreateChild(rosterRow, "MemberChips");
            chipsWrap.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var chipsHlg = chipsWrap.gameObject.AddComponent<HorizontalLayoutGroup>();
            chipsHlg.spacing = 6f;
            chipsHlg.childAlignment = TextAnchor.MiddleLeft;
            chipsHlg.childControlWidth = true;
            chipsHlg.childControlHeight = true;
            chipsHlg.childForceExpandWidth = false;
            chipsHlg.childForceExpandHeight = false;

            if (members.Count == 0)
            {
                TourUiTheme.CreateText(chipsWrap, "Complete a song to join Band roster", 11f, TourUiTheme.TextMuted, FontWeight.Medium);
            }
            else
            {
                foreach (var member in members.Take(4))
                {
                    var badge = AccountContainer.GetBadgeInfo(member.EquippedBadgeId);
                    string badgePart = badge != null
                        ? $" <color={badge.ColorHex}><b>[{badge.Tag}]</b></color>"
                        : string.Empty;
                    string rolePart = !string.IsNullOrWhiteSpace(member.RoleLabel)
                        ? $" <color=#64748B>{member.RoleLabel}</color>"
                        : string.Empty;

                    TourUiTheme.CreatePill(
                        chipsWrap,
                        $"{member.DisplayName}{rolePart}{badgePart}",
                        new Color(1f, 1f, 1f, 0.045f),
                        TourUiTheme.TextLight,
                        TourUiTheme.BorderSubtle,
                        fontSize: 10.5f,
                        padX: 7,
                        padY: 3,
                        radius: 6,
                        weight: FontWeight.Medium);
                }
            }

            string ctaLabel = isActive ? $"ENTER TOUR {arrow}" : "SET ACTIVE";
            TourUiTheme.CreatePill(
                rosterRow,
                ctaLabel,
                isActive ? TourUiTheme.Cyan : new Color(1f, 1f, 1f, 0.07f),
                isActive ? TourUiTheme.CyanDarkText : TourUiTheme.TextPrimary,
                isActive ? null : TourUiTheme.BorderStrong,
                fontSize: 12f,
                padX: 13,
                padY: 6,
                radius: 7,
                weight: FontWeight.Heavy);

            var capturedBand = band;
            TourUiTheme.MakeInteractive(
                card,
                onClick: () =>
                {
                    _selectedIndex = cardIndex;
                    RefreshFocusVisuals();
                    ActivateBandAndEnterTour(capturedBand);
                },
                onHover: () =>
                {
                    if (_selectedIndex != cardIndex)
                    {
                        _selectedIndex = cardIndex;
                        RefreshFocusVisuals();
                    }
                });

            return new CardEntry
            {
                Band = band,
                IsCreateCard = false,
                Root = card,
                FocusRing = focusRing,
            };
        }

        private static void BuildRankBox(Transform parent, string kicker, CareerRankInfo rank, Color accent)
        {
            var box = TourUiTheme.CreatePanel(parent, $"Rank_{kicker}", TourUiTheme.BgSurfaceDark, radius: 9, borderColor: TourUiTheme.BorderSubtle);
            box.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var vlg = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(11, 11, 8, 8);
            vlg.spacing = 3f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var top = TourUiTheme.CreateChild(box, "Top");
            var hlg = top.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            var kLbl = TourUiTheme.CreateText(top, kicker, 9.5f, accent, FontWeight.Bold, uppercase: true);
            kLbl.characterSpacing = 2.5f;
            kLbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            TourUiTheme.CreateText(top, $"RANK {rank.Rank}", 9.5f, TourUiTheme.TextMuted, FontWeight.Bold, TextAlignmentOptions.MidlineRight);

            TourUiTheme.CreateText(box, rank.Title, 16.5f, TourUiTheme.TextPrimary, FontWeight.Bold, uppercase: true);

            float xpRatio = rank.IsMaxRank
                ? 1f
                : Mathf.Clamp01((float) (rank.CurrentXp - rank.RankFloorXp) / Math.Max(1L, rank.NextRankXp - rank.RankFloorXp));
            TourUiTheme.CreateProgressBar(box, xpRatio, accent, height: 5f);
        }

        private CardEntry BuildCreateBandCard(RectTransform rowParent, int cardIndex)
        {
            var card = TourUiTheme.CreatePanel(
                rowParent,
                "CreateBandCard",
                TourUiTheme.WithAlpha(TourUiTheme.BgPane, 0.62f),
                radius: 14,
                borderColor: TourUiTheme.BorderStrong,
                borderThickness: 2,
                raycastTarget: true);
            var cardLe = card.gameObject.AddComponent<LayoutElement>();
            cardLe.flexibleWidth = 1f;
            cardLe.preferredWidth = 100f;

            var focusRing = TourUiTheme.AddFocusRing(card, radius: 14);

            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 28, 22, 22);
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;

            var flexTop = TourUiTheme.CreateChild(card, "TopFlex");
            flexTop.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var plusCircle = TourUiTheme.CreatePanel(
                card,
                "PlusCircle",
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.14f),
                radius: 28,
                borderColor: TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.45f),
                borderThickness: 2);
            var pcLe = plusCircle.gameObject.AddComponent<LayoutElement>();
            pcLe.preferredWidth = 56f;
            pcLe.preferredHeight = 56f;
            var pcLayout = plusCircle.gameObject.AddComponent<HorizontalLayoutGroup>();
            pcLayout.childAlignment = TextAnchor.MiddleCenter;
            pcLayout.childControlWidth = true;
            pcLayout.childControlHeight = true;
            TourUiTheme.CreateText(plusCircle, "+", 32f, TourUiTheme.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center);

            TourUiTheme.CreateText(card, "+ CREATE NEW BAND", 26f, TourUiTheme.TextPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true);

            var desc = TourUiTheme.CreateText(
                card,
                "Start a fresh Era 1 garage crew for a new couch co-op night or solo Real Guitar run without resetting your personal Cash, Achievements, or Badges.",
                12.5f,
                TourUiTheme.TextSecondary,
                FontWeight.Regular,
                TextAlignmentOptions.Center,
                wrap: true);
            var descLe = desc.gameObject.AddComponent<LayoutElement>();
            descLe.preferredWidth = 460f;

            var chipsRow = TourUiTheme.CreateChild(card, "MetaChips");
            var chipsHlg = chipsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            chipsHlg.spacing = 8f;
            chipsHlg.childAlignment = TextAnchor.MiddleCenter;
            chipsHlg.childControlWidth = true;
            chipsHlg.childControlHeight = true;
            chipsHlg.childForceExpandWidth = false;

            TourUiTheme.CreatePill(chipsRow, "STARTS: LOCAL GARAGE", new Color(1f, 1f, 1f, 0.04f), TourUiTheme.TextSecondary, TourUiTheme.BorderSubtle, 9.5f, 9, 3);
            TourUiTheme.CreatePill(chipsRow, "SPLIT CAREER READY", new Color(1f, 1f, 1f, 0.04f), TourUiTheme.TextSecondary, TourUiTheme.BorderSubtle, 9.5f, 9, 3);
            TourUiTheme.CreatePill(chipsRow, "UP TO 4+ PLAYERS", new Color(1f, 1f, 1f, 0.04f), TourUiTheme.TextSecondary, TourUiTheme.BorderSubtle, 9.5f, 9, 3);

            var flexBot = TourUiTheme.CreateChild(card, "BotFlex");
            flexBot.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            TourUiTheme.MakeInteractive(
                card,
                onClick: () =>
                {
                    _selectedIndex = cardIndex;
                    RefreshFocusVisuals();
                    PromptCreateBand();
                },
                onHover: () =>
                {
                    if (_selectedIndex != cardIndex)
                    {
                        _selectedIndex = cardIndex;
                        RefreshFocusVisuals();
                    }
                });

            return new CardEntry
            {
                Band = null,
                IsCreateCard = true,
                Root = card,
                FocusRing = focusRing,
            };
        }

        private void BuildRecentRunsBody(RectTransform parent, BandRecord band, string dot)
        {
            var bodyWrap = TourUiTheme.CreateChild(parent, "RecentRunsBody");
            var bodyLe = bodyWrap.gameObject.AddComponent<LayoutElement>();
            bodyLe.flexibleHeight = 1f;
            bodyLe.flexibleWidth = 1f;
            bodyLe.minHeight = 0f;

            var pad = bodyWrap.gameObject.AddComponent<VerticalLayoutGroup>();
            pad.padding = new RectOffset(32, 32, 14, 14);
            pad.childControlWidth = true;
            pad.childControlHeight = true;
            pad.childForceExpandWidth = true;
            pad.childForceExpandHeight = true;

            var pane = TourUiTheme.CreatePanel(bodyWrap, "RunsPane", TourUiTheme.BgPane, radius: 14, borderColor: TourUiTheme.BorderSubtle);
            var paneVlg = pane.gameObject.AddComponent<VerticalLayoutGroup>();
            paneVlg.padding = new RectOffset(18, 18, 14, 14);
            paneVlg.spacing = 10f;
            paneVlg.childControlWidth = true;
            paneVlg.childControlHeight = true;
            paneVlg.childForceExpandWidth = true;
            paneVlg.childForceExpandHeight = false;

            var runs = AccountContainer.GetRecentBandRuns(band.Id, limit: 30);
            TourUiTheme.CreateText(
                pane,
                $"BAND PERFORMANCE LOG {dot} {runs.Count} RECENT SONG RUNS ({band.TotalSongsPlayed:N0} LIFETIME)",
                11f,
                TourUiTheme.TextMuted,
                FontWeight.Bold,
                uppercase: true);

            _runsScroll = TourUiTheme.CreateVerticalScrollView(pane, "RunsScroll", spacing: 7f);

            if (runs.Count == 0)
            {
                var empty = TourUiTheme.CreatePanel(_runsScroll.content, "EmptyRuns", TourUiTheme.BgSurface, radius: 10, borderColor: TourUiTheme.BorderSubtle);
                var emptyLe = empty.gameObject.AddComponent<LayoutElement>();
                emptyLe.preferredHeight = 76f;
                var emptyHlg = empty.gameObject.AddComponent<HorizontalLayoutGroup>();
                emptyHlg.padding = new RectOffset(20, 20, 0, 0);
                emptyHlg.childAlignment = TextAnchor.MiddleCenter;
                emptyHlg.childControlWidth = true;
                emptyHlg.childControlHeight = true;
                TourUiTheme.CreateText(empty, "No completed songs recorded for this Band yet. Jump into a Tour Gig or Quickplay!", 14f, TourUiTheme.TextSecondary, FontWeight.Medium, TextAlignmentOptions.Center);
                return;
            }

            string star = TourUiTheme.StarGlyph();
            foreach (var run in runs)
            {
                var row = TourUiTheme.CreatePanel(_runsScroll.content, "RunRow", TourUiTheme.BgSurface, radius: 9, borderColor: TourUiTheme.BorderSubtle);
                var rowLe = row.gameObject.AddComponent<LayoutElement>();
                rowLe.preferredHeight = 46f;
                rowLe.minHeight = 46f;

                var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(14, 14, 6, 6);
                hlg.spacing = 12f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;

                var mode = (CareerTrackMode) run.TrackMode;
                var (tag, col) = mode switch
                {
                    CareerTrackMode.SessionPro => ("SESSION PRO", TourUiTheme.Emerald),
                    CareerTrackMode.Hybrid => ("HYBRID", TourUiTheme.Gold),
                    _ => ("ARENA", TourUiTheme.Cyan),
                };

                TourUiTheme.CreatePill(row, tag, TourUiTheme.WithAlpha(col, 0.16f), col, TourUiTheme.WithAlpha(col, 0.38f), 9.5f, 8, 3);

                var songLbl = TourUiTheme.CreateText(row, run.SongName, 14.5f, TourUiTheme.TextPrimary, FontWeight.Bold);
                songLbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                string starStr = run.BandStars >= 6 ? $"GOLD {star}" : $"{run.BandStars}{star}";
                TourUiTheme.CreatePill(row, starStr, new Color(1f, 1f, 1f, 0.06f), TourUiTheme.Gold, TourUiTheme.BorderSubtle, 10f, 8, 2);

                TourUiTheme.CreateText(row, $"+{run.FansEarned:N0} Fans", 12.5f, TourUiTheme.Cyan, FontWeight.Bold);

                string xpStr = run.ArenaXpEarned > 0 && run.SessionProXpEarned > 0
                    ? $"Arena +{run.ArenaXpEarned} / Pro +{run.SessionProXpEarned} XP"
                    : run.SessionProXpEarned > 0
                        ? $"Pro +{run.SessionProXpEarned} XP"
                        : $"Arena +{run.ArenaXpEarned} XP";
                TourUiTheme.CreateText(row, xpStr, 12f, TourUiTheme.Emerald, FontWeight.SemiBold);

                TourUiTheme.CreateText(row, run.CompletedAt.ToLocalTime().ToString("MMM d HH:mm"), 11f, TourUiTheme.TextMuted, FontWeight.Medium, TextAlignmentOptions.MidlineRight);
            }
        }

        private static string GetNextTransportName(int nextEra) => nextEra switch
        {
            2 => "Tour Van",
            3 => "Tour Bus",
            4 => "Private Jet",
            _ => "Local Garage",
        };

        private static string FormatRelativeDate(DateTime utcTime)
        {
            if (utcTime <= DateTime.MinValue.AddYears(1))
            {
                return "New Band";
            }

            var span = DateTime.UtcNow - utcTime;
            if (span.TotalHours < 24)
            {
                return "Played Today";
            }
            if (span.TotalDays < 2)
            {
                return "Yesterday";
            }
            if (span.TotalDays < 30)
            {
                return $"{(int) span.TotalDays}d ago";
            }

            return utcTime.ToLocalTime().ToString("MMM d");
        }
    }
}
