#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core.Input;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;
using YARG.Tour;
using YARG.Tour.UI;

namespace YARG.Menu
{
    /// <summary>
    /// Full-screen Stitch Screen #1 ("01 · Game Modes"):
    /// Top-level Band Tour entry above Career, Practice, and Replays, paired with a live
    /// Active Band Preview Spotlight Card (Split Career ranks, Fans progress, Recommended Next Gig
    /// 4-song classic RB/GH preview) and persistent 5-fret navigation footer dock.
    /// </summary>
    public class GameModesMenu : MonoBehaviour
    {
        private sealed class ModeCardEntry
        {
            public Action OnSelect = null!;
            public Image CardBg = null!;
            public GameObject LeftAccentBar = null!;
            public GameObject FocusRing = null!;
            public GameObject EnterPill = null!;
            public GameObject MetaLabel = null!;
        }

        [SerializeField]
        private TextMeshProUGUI? _versionText;

        private readonly List<ModeCardEntry> _modeCards = new();
        private RectTransform? _redesignRoot;
        private NavigationScheme? _scheme;
        private int _selectedModeIndex;
        private bool _legacyHidden;
        private bool _wasDialogOpen;
        private bool _dirty;

        private void Awake()
        {
            if (TryGetComponent<MenuObject>(out var menuObj))
            {
                menuObj.Configure(MenuManager.Menu.GameModes, hideBelow: true, supportsOvershell: false);
            }

            TourUiTheme.ConfigureOverlayCanvas(gameObject);
            HideLegacyPrefabChildren();
        }

        private void Start()
        {
            if (_versionText != null && GlobalVariables.Instance != null)
            {
                _versionText.text = GlobalVariables.Instance.CurrentVersion;
            }
        }

        private void OnEnable()
        {
            HideLegacyPrefabChildren();
            _selectedModeIndex = 0;
            AccountContainer.AccountsChanged += OnAccountsChanged;
            PushNavigationScheme();
            RebuildUi();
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
                RebuildUi();
            }
        }

        private void OnAccountsChanged()
        {
            _dirty = true;
        }

        private void HideLegacyPrefabChildren()
        {
            if (_legacyHidden)
            {
                return;
            }

            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child != null && child != _redesignRoot)
                {
                    child.gameObject.SetActive(false);
                }
            }

            _legacyHidden = true;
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
                new(MenuAction.Green, "Menu.Common.Confirm", ConfirmSelectedMode),
                new(MenuAction.Red, "Menu.Common.Back", Back),
                new(MenuAction.Yellow, "Menu.Common.Select", SwitchBand),
                new(MenuAction.Blue, "Menu.Common.Select", OpenAccountHub),
                new(MenuAction.Orange, "Menu.Common.Select", OpenGearShop),
                new(MenuAction.Up, "Menu.Common.Up", _ => MoveSelection(-1)),
                new(MenuAction.Down, "Menu.Common.Down", _ => MoveSelection(1)),
            }, allowsMusicPlayer: false, suppressHelpBar: true);

            Navigator.Instance.PushSchemeImmediate(_scheme);
        }

        private void MoveSelection(int delta)
        {
            if (_modeCards.Count == 0)
            {
                return;
            }

            _selectedModeIndex = ((_selectedModeIndex + delta) % _modeCards.Count + _modeCards.Count) % _modeCards.Count;
            RefreshModeCardFocus();
        }

        private void ConfirmSelectedMode()
        {
            if (_selectedModeIndex >= 0 && _selectedModeIndex < _modeCards.Count)
            {
                _modeCards[_selectedModeIndex].OnSelect();
            }
        }

        public void BandTour()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
            }
        }

        public void SwitchBand()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
            }
        }

        public void OpenAccountHub()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var account = AccountContainer.GetAccount(TourSessionManager.ResolvePrimarySeatedAccountId());
            if (account != null)
            {
                AccountDialogs.ShowAchievementsDialog(account, onChanged: () => _dirty = true);
            }
            else
            {
                AccountDialogs.ShowCreateAccountDialog(_ => _dirty = true);
            }
        }

        public void OpenGearShop()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var account = AccountContainer.GetAccount(TourSessionManager.ResolvePrimarySeatedAccountId());
            if (account != null)
            {
                TourDialogs.ShowGearShopDialog(account, categoryFilter: null, onChanged: () => _dirty = true, returnToTour: false);
            }
            else
            {
                ToastManager.ToastWarning("Create or select a Player Account first.");
            }
        }

        public void CareerList()
        {
            var menu = MenuManager.Instance.PushMenu(MenuManager.Menu.CareerList, false);
            menu.gameObject.SetActive(true);
        }

        public void Practice()
        {
            var menu = MenuManager.Instance.PushMenu(MenuManager.Menu.MusicLibrary, false);
            MusicLibraryMenu.LibraryMode = MusicLibraryMode.Practice;
            menu.gameObject.SetActive(true);
        }

        public void Replays()
        {
            MenuManager.Instance.PushMenu(MenuManager.Menu.History);
        }

        public void Back()
        {
            MenuManager.Instance.PopMenu();
        }

        // ---- Stitch Screen #1 UI Construction ----

        private void RebuildUi()
        {
            if (_redesignRoot != null)
            {
                _redesignRoot.gameObject.SetActive(false);
                Destroy(_redesignRoot.gameObject);
                _redesignRoot = null;
            }

            _modeCards.Clear();

            string dot = TourUiTheme.MidDot();
            string arrow = TourUiTheme.ArrowRight();
            var primaryAccount = AccountContainer.GetAccount(TourSessionManager.ResolvePrimarySeatedAccountId());
            var activeBand = AccountContainer.GetActiveBand();

            _redesignRoot = TourUiTheme.CreateScreenFrame(transform, "GameModesRedesignRoot");

            // 1. Top Metadata & Economy Bar (46px fixed)
            BuildTopBar(_redesignRoot, primaryAccount, dot);

            // 2. Main 2-Column Content (flex height 1)
            var main = TourUiTheme.CreateChild(_redesignRoot, "MainColumns");
            TourUiTheme.SetLayout(main, flexW: 1f, flexH: 1f, minH: 0f);
            TourUiTheme.AddHLayout(main, spacing: 34f, padding: new RectOffset(44, 44, 24, 20), align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            BuildLeftModesColumn(main, dot, arrow);
            BuildRightSpotlightColumn(main, activeBand, dot);

            _selectedModeIndex = Mathf.Clamp(_selectedModeIndex, 0, Math.Max(0, _modeCards.Count - 1));
            RefreshModeCardFocus();

            // 3. Persistent 48px 5-Fret Footer Dock (fixed)
            int achTotal = AccountContainer.TotalAchievementsCount;
            int badgeTotal = AccountContainer.GetAllBadges().Count;
            TourUiTheme.CreateFooterDock(
                _redesignRoot,
                new[]
                {
                    new TourUiTheme.FretHint(TourUiTheme.Emerald, "Select", ConfirmSelectedMode),
                    new TourUiTheme.FretHint(TourUiTheme.Crimson, "Back", Back),
                    new TourUiTheme.FretHint(TourUiTheme.Gold, "Switch Band", SwitchBand),
                    new TourUiTheme.FretHint(TourUiTheme.Blue, "Account Hub", OpenAccountHub),
                    new TourUiTheme.FretHint(TourUiTheme.Amber, "Gear Shop", OpenGearShop),
                },
                $"CLASSIC RB & GH TOURS {dot} {achTotal} ACHIEVEMENTS {dot} {badgeTotal} BADGES",
                height: 48f);
        }

        private void BuildTopBar(RectTransform parent, PlayerAccountRecord? account, string dot)
        {
            var top = TourUiTheme.CreatePanel(parent, "TopBar", TourUiTheme.BgTopBar, radius: 0);
            TourUiTheme.SetLayout(top, height: 46f, flexW: 1f, flexH: 0f);

            var div = TourUiTheme.CreateChild(top, "BottomDivider");
            div.anchorMin = new Vector2(0f, 0f);
            div.anchorMax = new Vector2(1f, 0f);
            div.offsetMin = Vector2.zero;
            div.offsetMax = new Vector2(0f, 1f);
            div.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            div.gameObject.AddComponent<Image>().color = TourUiTheme.BorderSubtle;

            TourUiTheme.AddHLayout(top, spacing: 10f, padding: new RectOffset(32, 32, 0, 0), align: TextAnchor.MiddleLeft);

            TourUiTheme.CreateStatusDot(top, TourUiTheme.Emerald, 8f);

            string ver = GlobalVariables.Instance != null && !string.IsNullOrWhiteSpace(GlobalVariables.Instance.CurrentVersion)
                ? GlobalVariables.Instance.CurrentVersion
                : "daily-build";
            string gfx = SystemInfo.graphicsDeviceType.ToString();

            var metaTxt = TourUiTheme.CreateText(
                top,
                $"YARG {ver} {dot} RealGuitar Custom  <color=#475569>|</color>  {gfx}",
                11.5f,
                TourUiTheme.TextSecondary,
                FontWeight.SemiBold);
            TourUiTheme.SetLayout(metaTxt, flexW: 1f, flexH: 0f);

            if (account != null)
            {
                var badge = AccountContainer.GetEquippedBadge(account.Id);
                string badgeStr = badge != null ? $"  <color={badge.ColorHex}><b>[{badge.Tag}]</b></color>" : string.Empty;
                var accChip = TourUiTheme.CreatePill(
                    top,
                    $"{account.DisplayName}{badgeStr}  <color=#22C55E><b>${account.CurrencyBalance:N0}</b></color>",
                    TourUiTheme.BgSurface,
                    TourUiTheme.TextPrimary,
                    TourUiTheme.BorderSubtle,
                    fontSize: 11.5f,
                    padX: 12,
                    padY: 5,
                    radius: 14,
                    weight: FontWeight.SemiBold);
                TourUiTheme.MakeInteractive(accChip, OpenAccountHub);

                var ftChip = TourUiTheme.CreatePill(
                    top,
                    $"{account.ForgeTokens} Forge Tokens",
                    TourUiTheme.BgSurface,
                    TourUiTheme.Gold,
                    TourUiTheme.BorderSubtle,
                    fontSize: 11.5f,
                    padX: 12,
                    padY: 5,
                    radius: 14,
                    weight: FontWeight.Bold);
                TourUiTheme.MakeInteractive(ftChip, OpenGearShop);
            }
        }

        private void BuildLeftModesColumn(RectTransform parent, string dot, string arrow)
        {
            var left = TourUiTheme.CreateChild(parent, "LeftColumn");
            TourUiTheme.SetLayout(left, width: 632f, flexW: 0f, flexH: 1f);
            TourUiTheme.AddVLayout(left, spacing: 12f, padding: null, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Brand Header (natural height >= 82px so 44pt Barlow Heavy title + subtitle never clip)
            var brand = TourUiTheme.CreateChild(left, "BrandHeader");
            TourUiTheme.SetLayout(brand, minH: 82f, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(brand, spacing: 16f, padding: null, align: TextAnchor.MiddleLeft);

            var logoBox = TourUiTheme.CreatePanel(
                brand,
                "YargLogoBadge",
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.24f),
                radius: 14,
                borderColor: TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.55f),
                borderThickness: 2);
            TourUiTheme.SetLayout(logoBox, width: 62f, height: 62f, flexW: 0f, flexH: 0f);
            TourUiTheme.AddHLayout(logoBox, align: TextAnchor.MiddleCenter);
            TourUiTheme.CreateText(logoBox, "YG", 25f, TourUiTheme.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center);

            var brandTitles = TourUiTheme.CreateChild(brand, "Titles");
            TourUiTheme.SetLayout(brandTitles, flexW: 1f, flexH: 0f);
            TourUiTheme.AddVLayout(brandTitles, spacing: 2f, align: TextAnchor.MiddleLeft);

            var h1 = TourUiTheme.CreateText(brandTitles, "GAME MODES", 44f, TourUiTheme.TextPrimary, FontWeight.Heavy, uppercase: true);
            h1.characterSpacing = 2.5f;
            h1.overflowMode = TextOverflowModes.Overflow;
            TourUiTheme.SetLayout(h1, height: 58f, flexW: 1f, flexH: 0f);
            var sub = TourUiTheme.CreateText(
                brandTitles,
                $"SELECT PLAY MODE {dot} PLASTIC & REAL GUITAR UNIFIED",
                11.5f,
                TourUiTheme.TextSecondary,
                FontWeight.Bold,
                uppercase: true);
            sub.characterSpacing = 3.5f;
            sub.overflowMode = TextOverflowModes.Overflow;
            TourUiTheme.SetLayout(sub, height: 20f, flexW: 1f, flexH: 0f);

            var eyebrow = TourUiTheme.CreateText(left, "AVAILABLE MODES", 12.5f, TourUiTheme.TextMuted, FontWeight.Bold, uppercase: true);
            eyebrow.characterSpacing = 4.5f;
            TourUiTheme.SetLayout(eyebrow, height: 22f, flexW: 1f, flexH: 0f);

            int gigTotal = TourSessionManager.TourCatalog.Gigs.Count;
            AddModeCard(
                left,
                iconTag: "TR",
                title: "BAND TOUR",
                pillTag: "NEW",
                desc: "Co-op Bands, classic RB & GH gigs, Era transport unlocks, Wagers & AI Forge loot.",
                metaTag: $"{gigTotal} GIGS",
                arrow: arrow,
                onSelect: BandTour);

            AddModeCard(
                left,
                iconTag: "CR",
                title: "CAREER",
                pillTag: null,
                desc: "Browse structured career song lists, milestone tiers & setlist challenges.",
                metaTag: "CAREER LISTS",
                arrow: arrow,
                onSelect: CareerList);

            AddModeCard(
                left,
                iconTag: "PR",
                title: "PRACTICE",
                pillTag: null,
                desc: "Loop difficult sections, adjust playback speed & drill Real Guitar chords.",
                metaTag: "SOLO / LOOP",
                arrow: arrow,
                onSelect: Practice);

            AddModeCard(
                left,
                iconTag: "RP",
                title: "REPLAYS",
                pillTag: null,
                desc: "Watch saved runs, inspect hit-offset histograms & verify chart scores.",
                metaTag: "HISTORY",
                arrow: arrow,
                onSelect: Replays);
        }

        private void AddModeCard(
            RectTransform parent,
            string iconTag,
            string title,
            string? pillTag,
            string desc,
            string metaTag,
            string arrow,
            Action onSelect)
        {
            int idx = _modeCards.Count;
            var card = TourUiTheme.CreatePanel(
                parent,
                $"Mode_{title}",
                TourUiTheme.Hex("#161E2E", 0.84f),
                radius: 12,
                borderColor: TourUiTheme.BorderSubtle,
                raycastTarget: true);
            TourUiTheme.SetLayout(card, height: 102f, flexW: 1f, flexH: 0f);

            var focusRing = TourUiTheme.AddFocusRing(card, radius: 12);

            // Left 4px cyan bar when active
            var leftBar = TourUiTheme.CreatePanel(card, "LeftCyanBar", TourUiTheme.Cyan, radius: 2);
            leftBar.anchorMin = new Vector2(0f, 0.16f);
            leftBar.anchorMax = new Vector2(0f, 0.84f);
            leftBar.offsetMin = Vector2.zero;
            leftBar.offsetMax = new Vector2(4f, 0f);
            leftBar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            TourUiTheme.AddHLayout(card, spacing: 16f, padding: new RectOffset(20, 20, 14, 14), align: TextAnchor.MiddleLeft);

            var iconBox = TourUiTheme.CreatePanel(
                card,
                "ModeIcon",
                TourUiTheme.BgSurfaceDark,
                radius: 10,
                borderColor: TourUiTheme.BorderSubtle);
            TourUiTheme.SetLayout(iconBox, width: 50f, height: 50f, flexW: 0f, flexH: 0f);
            TourUiTheme.AddHLayout(iconBox, align: TextAnchor.MiddleCenter);
            TourUiTheme.CreateText(iconBox, iconTag, 16f, TourUiTheme.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center);

            var body = TourUiTheme.CreateChild(card, "Body");
            TourUiTheme.SetLayout(body, flexW: 1f, flexH: 0f);
            TourUiTheme.AddVLayout(body, spacing: 4f, align: TextAnchor.MiddleLeft);

            var titleRow = TourUiTheme.CreateChild(body, "TitleRow");
            TourUiTheme.SetLayout(titleRow, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(titleRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            TourUiTheme.CreateText(titleRow, title, 28f, TourUiTheme.TextPrimary, FontWeight.Heavy, uppercase: true);
            if (!string.IsNullOrWhiteSpace(pillTag))
            {
                TourUiTheme.CreatePill(
                    titleRow,
                    pillTag!,
                    TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.15f),
                    TourUiTheme.Cyan,
                    TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.38f),
                    fontSize: 9.5f,
                    padX: 8,
                    padY: 3,
                    radius: 5);
            }

            TourUiTheme.CreateText(body, desc, 12f, TourUiTheme.TextSecondary, FontWeight.Regular);

            var enterPill = TourUiTheme.CreatePill(
                card,
                $"ENTER {arrow}",
                TourUiTheme.Cyan,
                TourUiTheme.CyanDarkText,
                null,
                fontSize: 13.5f,
                padX: 14,
                padY: 7,
                radius: 7,
                weight: FontWeight.Heavy);
            TourUiTheme.SetLayout(enterPill, height: 32f, flexW: 0f, flexH: 0f);

            var metaTxt = TourUiTheme.CreateText(card, metaTag, 11f, TourUiTheme.TextMuted, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true);
            metaTxt.characterSpacing = 2.5f;
            TourUiTheme.SetLayout(metaTxt, flexW: 0f, flexH: 0f);

            TourUiTheme.MakeInteractive(
                card,
                onClick: () =>
                {
                    _selectedModeIndex = idx;
                    RefreshModeCardFocus();
                    onSelect();
                },
                onHover: () =>
                {
                    if (_selectedModeIndex != idx)
                    {
                        _selectedModeIndex = idx;
                        RefreshModeCardFocus();
                    }
                });

            _modeCards.Add(new ModeCardEntry
            {
                OnSelect = onSelect,
                CardBg = card.GetComponent<Image>(),
                LeftAccentBar = leftBar.gameObject,
                FocusRing = focusRing,
                EnterPill = enterPill.gameObject,
                MetaLabel = metaTxt.gameObject,
            });
        }

        private void RefreshModeCardFocus()
        {
            for (int i = 0; i < _modeCards.Count; i++)
            {
                bool active = i == _selectedModeIndex;
                var entry = _modeCards[i];
                entry.FocusRing.SetActive(active);
                entry.LeftAccentBar.SetActive(active);
                entry.EnterPill.SetActive(active);
                entry.MetaLabel.SetActive(!active);
                entry.CardBg.color = active
                    ? TourUiTheme.Hex("#13263B", 0.96f)
                    : TourUiTheme.Hex("#161E2E", 0.80f);
            }
        }

        private void BuildRightSpotlightColumn(RectTransform parent, BandRecord? band, string dot)
        {
            var right = TourUiTheme.CreateChild(parent, "RightSpotlightColumn");
            TourUiTheme.SetLayout(right, flexW: 1f, flexH: 1f, minW: 420f);
            TourUiTheme.AddVLayout(right, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var spotlight = TourUiTheme.CreatePanel(
                right,
                "SpotlightCard",
                TourUiTheme.Hex("#111929", 0.96f),
                radius: 14,
                borderColor: TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.26f));
            TourUiTheme.SetLayout(spotlight, flexW: 1f, flexH: 1f, minH: 0f);
            TourUiTheme.AddVLayout(spotlight, spacing: 0f, expandWidth: true, expandHeight: false);

            if (band == null)
            {
                var pad = TourUiTheme.CreateChild(spotlight, "EmptyBand");
                TourUiTheme.SetLayout(pad, flexW: 1f, flexH: 1f);
                TourUiTheme.AddVLayout(pad, spacing: 12f, padding: new RectOffset(28, 28, 40, 40), align: TextAnchor.MiddleCenter);
                TourUiTheme.CreateText(pad, "NO ACTIVE BAND YET", 28f, TourUiTheme.TextPrimary, FontWeight.Heavy, TextAlignmentOptions.Center);
                TourUiTheme.CreateText(pad, "Select Band Tour to create your garage crew and kick off the classic RB & GH World Tour.", 14f, TourUiTheme.TextSecondary, FontWeight.Regular, TextAlignmentOptions.Center, wrap: true);
            }
            else
            {
                BuildBandSpotlightContents(spotlight, band, dot);
            }

            // MOTD Banner (fixed compact height)
            var motd = TourUiTheme.CreatePanel(right, "MotdCard", TourUiTheme.BgPane, radius: 10, borderColor: TourUiTheme.BorderSubtle);
            TourUiTheme.SetLayout(motd, height: 58f, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(motd, spacing: 12f, padding: new RectOffset(14, 16, 10, 10), align: TextAnchor.MiddleLeft);

            var motdPill = TourUiTheme.CreatePill(
                motd,
                "MOTD",
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.13f),
                TourUiTheme.Cyan,
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.30f),
                fontSize: 10f,
                padX: 9,
                padY: 4,
                radius: 6);
            TourUiTheme.SetLayout(motdPill, width: 54f, height: 24f, flexW: 0f, flexH: 0f);

            var motdTxt = TourUiTheme.CreateText(
                motd,
                "<color=#F8FAFC><b>Classic RB & GH Band Tour:</b></color> Full-screen Band Select & Material-You List-Detail Tour Hub across 5 authentic campaigns (33 gigs) with zero YARG stock tracks.",
                12f,
                TourUiTheme.TextSecondary,
                FontWeight.Regular,
                wrap: true);
            TourUiTheme.SetLayout(motdTxt, flexW: 1f, flexH: 0f);
        }

        private void BuildBandSpotlightContents(RectTransform spotlight, BandRecord band, string dot)
        {
            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            var arena = SplitCareerCalculator.GetArenaRank(band.ArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(band.SessionProXp);
            var passedIds = AccountContainer.GetPassedGigIds(band.Id);
            var members = AccountContainer.GetBandMembers(band.Id);
            var catalogGigs = TourSessionManager.TourCatalog.Gigs;
            int totalGigs = Math.Max(1, catalogGigs.Count);
            int clearedCatalogGigs = catalogGigs.Count(g => passedIds.Contains(g.Id));

            // A. Spotlight Hero (fixed non-expanding height)
            var hero = TourUiTheme.CreatePanel(spotlight, "SpotHero", TourUiTheme.Hex("#111F34", 0.96f), radius: 0);
            TourUiTheme.SetLayout(hero, flexW: 1f, flexH: 0f);
            TourUiTheme.AddVLayout(hero, spacing: 7f, padding: new RectOffset(24, 24, 16, 15), expandWidth: true, expandHeight: false);

            var eyeRow = TourUiTheme.CreateChild(hero, "Eyebrow");
            TourUiTheme.SetLayout(eyeRow, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(eyeRow, spacing: 7f, align: TextAnchor.MiddleLeft);

            TourUiTheme.CreateStatusDot(eyeRow, TourUiTheme.Cyan, 7f);

            var eyeLbl = TourUiTheme.CreateText(eyeRow, "ACTIVE BAND PREVIEW", 10.5f, TourUiTheme.Cyan, FontWeight.Bold, uppercase: true);
            eyeLbl.characterSpacing = 3f;
            TourUiTheme.SetLayout(eyeLbl, flexW: 1f, flexH: 0f);

            TourUiTheme.CreatePill(
                eyeRow,
                $"{clearedCatalogGigs}/{totalGigs} GIGS CLEARED",
                TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.15f),
                TourUiTheme.Emerald,
                TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.35f),
                fontSize: 9.5f,
                padX: 8,
                padY: 3,
                radius: 5);

            TourUiTheme.CreateText(hero, band.BandName, 34f, TourUiTheme.TextPrimary, FontWeight.Heavy, uppercase: true);

            var eraRow = TourUiTheme.CreateChild(hero, "EraLine");
            TourUiTheme.SetLayout(eraRow, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(eraRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            TourUiTheme.CreatePill(
                eraRow,
                $"ERA {era.EraNumber} {dot} {era.EraName.ToUpperInvariant()}",
                TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.14f),
                TourUiTheme.Gold,
                TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.38f),
                fontSize: 10f,
                padX: 10,
                padY: 3,
                radius: 11);

            string memberCap = members.Count == 1 ? "1 Member" : $"{Math.Max(1, members.Count)} Members";
            TourUiTheme.CreateText(
                eraRow,
                $"<color=#CBD5E1>{era.TransportName}</color>  <color=#64748B>{dot} {memberCap}</color>",
                12.5f,
                TourUiTheme.TextSecondary,
                FontWeight.Medium);

            // Fans Progress Bar
            var fansHead = TourUiTheme.CreateChild(hero, "FansHead");
            TourUiTheme.SetLayout(fansHead, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(fansHead, align: TextAnchor.MiddleLeft);

            string fanTitle = era.IsMaxEra
                ? $"Max Era ({era.TransportName})"
                : $"Fans to Era {era.EraNumber + 1}";
            var ftLbl = TourUiTheme.CreateText(fansHead, fanTitle, 11.5f, TourUiTheme.TextSecondary, FontWeight.SemiBold);
            TourUiTheme.SetLayout(ftLbl, flexW: 1f, flexH: 0f);

            string fanVal = era.IsMaxEra
                ? $"{band.TotalFans:N0} MAX"
                : $"{band.TotalFans:N0} <color=#64748B>/ {era.NextEraMinFans:N0}</color>";
            TourUiTheme.CreateText(fansHead, fanVal, 11.5f, TourUiTheme.TextPrimary, FontWeight.Bold, TextAlignmentOptions.MidlineRight);

            float fanRatio = era.IsMaxEra
                ? 1f
                : Mathf.Clamp01((float) (band.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
            TourUiTheme.CreateProgressBar(hero, fanRatio, TourUiTheme.Cyan, height: 7f);

            var heroDiv = TourUiTheme.CreateChild(spotlight, "Divider");
            TourUiTheme.SetLayout(heroDiv, height: 1f, flexW: 1f, flexH: 0f);
            heroDiv.gameObject.AddComponent<Image>().color = TourUiTheme.BorderSubtle;

            // B. Spotlight Body: Split Career + Recommended Next Gig
            var body = TourUiTheme.CreateChild(spotlight, "SpotBody");
            TourUiTheme.SetLayout(body, flexW: 1f, flexH: 1f, minH: 0f);
            TourUiTheme.AddVLayout(body, spacing: 12f, padding: new RectOffset(24, 24, 14, 14), expandWidth: true, expandHeight: false);

            var splitRow = TourUiTheme.CreateChild(body, "SplitRanks");
            TourUiTheme.SetLayout(splitRow, height: 98f, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(splitRow, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            BuildSpotRankBox(splitRow, $"ARENA TOUR {dot} PLASTIC", arena, "SHOWMANSHIP", TourUiTheme.Cyan);
            BuildSpotRankBox(splitRow, $"SESSION PRO {dot} REAL GUITAR", session, "VIRTUOSO", TourUiTheme.Emerald);

            // Recommended Next Gig Preview
            var nextGig = catalogGigs
                .FirstOrDefault(g => !g.IsWager && band.CurrentEra >= g.RequiredEra && !passedIds.Contains(g.Id))
                ?? catalogGigs.FirstOrDefault(g => band.CurrentEra >= g.RequiredEra)
                ?? catalogGigs.FirstOrDefault();

            if (nextGig != null)
            {
                BuildNextGigCard(body, nextGig, dot);
            }
        }

        private static void BuildSpotRankBox(Transform parent, string kicker, CareerRankInfo rank, string tag, Color accent)
        {
            var box = TourUiTheme.CreatePanel(parent, $"SpotRank_{tag}", TourUiTheme.BgSurfaceDark, radius: 10, borderColor: TourUiTheme.BorderSubtle);
            TourUiTheme.SetLayout(box, flexW: 1f, flexH: 1f);
            TourUiTheme.AddVLayout(box, spacing: 5f, padding: new RectOffset(13, 13, 10, 10), expandWidth: true, expandHeight: false);

            var k = TourUiTheme.CreateText(box, kicker, 9.5f, accent, FontWeight.Bold, uppercase: true);
            k.characterSpacing = 2f;
            TourUiTheme.SetLayout(k, height: 14f, flexW: 1f, flexH: 0f);

            var rankTitle = TourUiTheme.CreateText(box, $"Rank {rank.Rank} {TourUiTheme.MidDot()} {rank.Title}", 18f, TourUiTheme.TextPrimary, FontWeight.Bold, uppercase: true);
            TourUiTheme.SetLayout(rankTitle, height: 24f, flexW: 1f, flexH: 0f);

            float ratio = rank.IsMaxRank
                ? 1f
                : Mathf.Clamp01((float) (rank.CurrentXp - rank.RankFloorXp) / Math.Max(1L, rank.NextRankXp - rank.RankFloorXp));
            TourUiTheme.CreateProgressBar(box, ratio, accent, height: 5.5f);

            var sub = TourUiTheme.CreateChild(box, "Sub");
            TourUiTheme.SetLayout(sub, height: 16f, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(sub, align: TextAnchor.MiddleLeft);

            string xpStr = rank.IsMaxRank ? $"{rank.CurrentXp:N0} XP (MAX)" : $"{rank.CurrentXp:N0} / {rank.NextRankXp:N0} XP";
            var xpLbl = TourUiTheme.CreateText(sub, xpStr, 10.5f, TourUiTheme.TextMuted, FontWeight.SemiBold);
            TourUiTheme.SetLayout(xpLbl, height: 15f, flexW: 1f, flexH: 0f);
            var tagLbl = TourUiTheme.CreateText(sub, tag, 9.5f, accent, FontWeight.Bold, TextAlignmentOptions.MidlineRight);
            TourUiTheme.SetLayout(tagLbl, height: 15f, flexW: 0f, flexH: 0f);
        }

        private void BuildNextGigCard(RectTransform parent, TourGigDefinition gig, string dot)
        {
            var playablePool = TourSessionManager.BuildSongCandidates(out _);
            var fullPool = TourSessionManager.BuildFullLibraryCandidates(out _);
            var readiness = TourSlotMatcher.EvaluateGigReadiness(gig, playablePool, fullPool);
            var previewSlots = TourSessionManager.RollSlotsForGig(gig, out _);

            var card = TourUiTheme.CreatePanel(
                parent,
                "NextGigCard",
                TourUiTheme.WithAlpha(TourUiTheme.BgElevated, 0.65f),
                radius: 10,
                borderColor: TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.28f),
                raycastTarget: true);
            TourUiTheme.SetLayout(card, flexW: 1f, flexH: 1f, minH: 0f);
            TourUiTheme.AddVLayout(card, spacing: 6f, padding: new RectOffset(16, 16, 12, 12), expandWidth: true, expandHeight: false);

            var head = TourUiTheme.CreateChild(card, "Head");
            TourUiTheme.SetLayout(head, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(head, align: TextAnchor.MiddleLeft);

            string recTag = gig.IsHeadliner ? $"RECOMMENDED NEXT {dot} HEADLINER" : "RECOMMENDED NEXT GIG";
            TourUiTheme.CreatePill(head, recTag, TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.14f), TourUiTheme.Gold, TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.35f), 9.5f, 8, 3, 5);

            TourUiTheme.CreateSpacer(head, flexW: true);

            int readyCount = previewSlots.Count(s => s.AssignedSong != null);
            Color rCol = readiness.IsFullyReady ? TourUiTheme.Emerald : readiness.MissingRequired > 0 ? TourUiTheme.Crimson : TourUiTheme.Amber;
            TourUiTheme.CreatePill(
                head,
                $"{readyCount}/{previewSlots.Count} READY",
                TourUiTheme.WithAlpha(rCol, 0.16f),
                rCol,
                null,
                fontSize: 9.5f,
                padX: 8,
                padY: 3,
                radius: 10);

            TourUiTheme.CreateText(card, gig.Name, 22f, Color.white, FontWeight.Heavy, uppercase: true);
            TourUiTheme.CreateText(
                card,
                $"{gig.VenueName} {dot} Era {gig.RequiredEra} {dot} {gig.CampaignName} ({gig.Slots.Count}-Song Set)",
                11.5f,
                TourUiTheme.TextSecondary,
                FontWeight.Regular);

            foreach (var slot in previewSlots.Take(4))
            {
                var row = TourUiTheme.CreatePanel(card, "SetRow", TourUiTheme.Hex("#0B101B", 0.72f), radius: 7);
                TourUiTheme.SetLayout(row, height: 29f, flexW: 1f, flexH: 0f);
                TourUiTheme.AddHLayout(row, spacing: 8f, padding: new RectOffset(9, 9, 0, 0), align: TextAnchor.MiddleLeft);

                var (srcTag, srcBg, srcTxt, srcBorder) = TourUiTheme.GetCampaignTagStyle(gig.CampaignId, slot.Rule.RequiredSourceHint);
                var chip = TourUiTheme.CreatePill(row, srcTag, srcBg, srcTxt, srcBorder, 8.5f, 5, 2, 4);
                TourUiTheme.SetLayout(chip, width: 42f, height: 20f, flexW: 0f, flexH: 0f);

                string title = slot.AssignedSong != null ? slot.AssignedSong.Name : slot.Rule.RequiredTitle ?? slot.Rule.Label;
                string artist = slot.AssignedSong != null ? slot.AssignedSong.Artist : slot.Rule.RequiredArtist ?? string.Empty;
                string display = !string.IsNullOrWhiteSpace(artist)
                    ? $"<b>{title}</b> <color=#64748B>— {artist}</color>"
                    : $"<b>{title}</b>";
                var songTxt = TourUiTheme.CreateText(row, display, 11.5f, TourUiTheme.TextPrimary, FontWeight.Medium);
                TourUiTheme.SetLayout(songTxt, flexW: 1f, flexH: 0f);

                if (slot.AssignedSong != null)
                {
                    TourUiTheme.CreatePill(row, "INSTALLED", TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.16f), TourUiTheme.Emerald, null, 8.5f, 7, 2, 9);
                }
                else if (slot.InstalledButUnplayableForBand)
                {
                    TourUiTheme.CreatePill(row, "SWITCH", TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.18f), TourUiTheme.Hex("#FDBA74"), null, 8.5f, 7, 2, 9);
                }
                else
                {
                    TourUiTheme.CreatePill(row, "MISSING", TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.18f), TourUiTheme.Hex("#FCA5A5"), null, 8.5f, 7, 2, 9);
                }
            }

            TourUiTheme.CreateSpacer(card, flexH: true);

            var rewRow = TourUiTheme.CreateChild(card, "RewardStrip");
            TourUiTheme.SetLayout(rewRow, height: 20f, flexW: 1f, flexH: 0f);
            TourUiTheme.AddHLayout(rewRow, spacing: 14f, align: TextAnchor.MiddleLeft);

            TourUiTheme.CreateText(rewRow, $"+${gig.BonusCash:N0} Cash", 12f, TourUiTheme.Emerald, FontWeight.Bold);
            TourUiTheme.CreateText(rewRow, $"+{gig.BonusFans:N0} Fans", 12f, TourUiTheme.Cyan, FontWeight.Bold);
            if (gig.ForgeTokenReward > 0)
            {
                TourUiTheme.CreateText(rewRow, $"+{gig.ForgeTokenReward} Forge Token", 12f, TourUiTheme.Gold, FontWeight.Bold);
            }

            string capturedGigId = gig.Id;
            string capturedCampId = gig.CampaignId;
            TourUiTheme.MakeInteractive(card, () =>
            {
                TourHubMenu.FocusGigOnNextOpen(capturedGigId, capturedCampId);
                if (MenuManager.Instance != null)
                {
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                }
            });
        }
    }
}
