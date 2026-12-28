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
            public string Title = string.Empty;
            public string Description = string.Empty;
            public string MetaTag = string.Empty;
            public string? PillTag;
            public Action OnSelect = null!;
            public RectTransform Root = null!;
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

            // 1. Top Metadata & Economy Bar (46px)
            BuildTopBar(_redesignRoot, primaryAccount, dot);

            // 2. Main 2-Column Content (620px Mode Stack + Right Active Band Preview)
            var main = TourUiTheme.CreateChild(_redesignRoot, "MainColumns");
            var mainLe = main.gameObject.AddComponent<LayoutElement>();
            mainLe.flexibleWidth = 1f;
            mainLe.flexibleHeight = 1f;
            mainLe.minHeight = 0f;

            var mainHlg = main.gameObject.AddComponent<HorizontalLayoutGroup>();
            mainHlg.padding = new RectOffset(42, 42, 22, 18);
            mainHlg.spacing = 34f;
            mainHlg.childControlWidth = true;
            mainHlg.childControlHeight = true;
            mainHlg.childForceExpandWidth = false;
            mainHlg.childForceExpandHeight = true;

            BuildLeftModesColumn(main, dot, arrow);
            BuildRightSpotlightColumn(main, activeBand, dot);

            _selectedModeIndex = Mathf.Clamp(_selectedModeIndex, 0, Math.Max(0, _modeCards.Count - 1));
            RefreshModeCardFocus();

            // 3. Persistent 48px 5-Fret Footer Dock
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
            var topLe = top.gameObject.AddComponent<LayoutElement>();
            topLe.preferredHeight = 46f;
            topLe.minHeight = 46f;

            var div = TourUiTheme.CreateChild(top, "BottomDivider");
            div.anchorMin = new Vector2(0f, 0f);
            div.anchorMax = new Vector2(1f, 0f);
            div.offsetMin = Vector2.zero;
            div.offsetMax = new Vector2(0f, 1f);
            div.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            div.gameObject.AddComponent<Image>().color = TourUiTheme.BorderSubtle;

            var hlg = top.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(32, 32, 0, 0);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            string ver = GlobalVariables.Instance != null && !string.IsNullOrWhiteSpace(GlobalVariables.Instance.CurrentVersion)
                ? GlobalVariables.Instance.CurrentVersion
                : "daily-build";
            string gfx = SystemInfo.graphicsDeviceType.ToString();

            var liveDot = TourUiTheme.CreatePanel(top, "LiveDot", TourUiTheme.Emerald, radius: 4);
            var dotLe = liveDot.gameObject.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 8f;
            dotLe.preferredHeight = 8f;

            var metaTxt = TourUiTheme.CreateText(
                top,
                $"YARG {ver} {dot} RealGuitar Custom  <color=#475569>|</color>  {gfx}",
                11.5f,
                TourUiTheme.TextSecondary,
                FontWeight.SemiBold);
            metaTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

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
                    $"{TourUiTheme.StarGlyph()} {account.ForgeTokens} Forge Tokens",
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
            var leftLe = left.gameObject.AddComponent<LayoutElement>();
            leftLe.preferredWidth = 626f;
            leftLe.minWidth = 600f;
            leftLe.flexibleHeight = 1f;

            var vlg = left.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Brand Header
            var brand = TourUiTheme.CreateChild(left, "BrandHeader");
            var bHlg = brand.gameObject.AddComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 16f;
            bHlg.childAlignment = TextAnchor.MiddleLeft;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = false;

            var logoBox = TourUiTheme.CreatePanel(
                brand,
                "YargLogoBadge",
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.24f),
                radius: 14,
                borderColor: TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.55f),
                borderThickness: 2);
            var lbLe = logoBox.gameObject.AddComponent<LayoutElement>();
            lbLe.preferredWidth = 62f;
            lbLe.preferredHeight = 62f;
            var lbLayout = logoBox.gameObject.AddComponent<HorizontalLayoutGroup>();
            lbLayout.childAlignment = TextAnchor.MiddleCenter;
            lbLayout.childControlWidth = true;
            lbLayout.childControlHeight = true;
            TourUiTheme.CreateText(logoBox, "YG", 25f, TourUiTheme.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center);

            var brandTitles = TourUiTheme.CreateChild(brand, "Titles");
            var btVlg = brandTitles.gameObject.AddComponent<VerticalLayoutGroup>();
            btVlg.spacing = 2f;
            btVlg.childControlWidth = true;
            btVlg.childControlHeight = true;

            var h1 = TourUiTheme.CreateText(brandTitles, "GAME MODES", 46f, TourUiTheme.TextPrimary, FontWeight.Heavy, uppercase: true);
            h1.characterSpacing = 2.5f;
            var sub = TourUiTheme.CreateText(
                brandTitles,
                $"SELECT PLAY MODE {dot} PLASTIC & REAL GUITAR UNIFIED",
                11.5f,
                TourUiTheme.TextSecondary,
                FontWeight.Bold,
                uppercase: true);
            sub.characterSpacing = 4.5f;

            var eyebrow = TourUiTheme.CreateText(left, "AVAILABLE MODES", 12.5f, TourUiTheme.TextMuted, FontWeight.Bold, uppercase: true);
            eyebrow.characterSpacing = 5f;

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
                TourUiTheme.Hex("#161E2E", 0.82f),
                radius: 12,
                borderColor: TourUiTheme.BorderSubtle,
                raycastTarget: true);
            var cardLe = card.gameObject.AddComponent<LayoutElement>();
            cardLe.preferredHeight = 96f;
            cardLe.minHeight = 92f;

            var focusRing = TourUiTheme.AddFocusRing(card, radius: 12);

            // Left 4px cyan bar when active
            var leftBar = TourUiTheme.CreatePanel(card, "LeftCyanBar", TourUiTheme.Cyan, radius: 2);
            leftBar.anchorMin = new Vector2(0f, 0.16f);
            leftBar.anchorMax = new Vector2(0f, 0.84f);
            leftBar.offsetMin = new Vector2(0f, 0f);
            leftBar.offsetMax = new Vector2(4f, 0f);
            leftBar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var hlg = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(20, 20, 14, 14);
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            var iconBox = TourUiTheme.CreatePanel(
                card,
                "ModeIcon",
                TourUiTheme.BgSurfaceDark,
                radius: 10,
                borderColor: TourUiTheme.BorderSubtle);
            var ibLe = iconBox.gameObject.AddComponent<LayoutElement>();
            ibLe.preferredWidth = 48f;
            ibLe.preferredHeight = 48f;
            var ibLayout = iconBox.gameObject.AddComponent<HorizontalLayoutGroup>();
            ibLayout.childAlignment = TextAnchor.MiddleCenter;
            ibLayout.childControlWidth = true;
            ibLayout.childControlHeight = true;
            TourUiTheme.CreateText(iconBox, iconTag, 16f, TourUiTheme.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center);

            var body = TourUiTheme.CreateChild(card, "Body");
            body.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var bVlg = body.gameObject.AddComponent<VerticalLayoutGroup>();
            bVlg.spacing = 4f;
            bVlg.childControlWidth = true;
            bVlg.childControlHeight = true;

            var titleRow = TourUiTheme.CreateChild(body, "TitleRow");
            var trHlg = titleRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            trHlg.spacing = 10f;
            trHlg.childAlignment = TextAnchor.MiddleLeft;
            trHlg.childControlWidth = true;
            trHlg.childControlHeight = true;
            trHlg.childForceExpandWidth = false;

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
                    padX: 7,
                    padY: 2,
                    radius: 4);
            }

            TourUiTheme.CreateText(body, desc, 12.5f, TourUiTheme.TextSecondary, FontWeight.Regular);

            var enterPill = TourUiTheme.CreatePill(
                card,
                $"ENTER {arrow}",
                TourUiTheme.Cyan,
                TourUiTheme.CyanDarkText,
                null,
                fontSize: 13f,
                padX: 13,
                padY: 6,
                radius: 6,
                weight: FontWeight.Heavy);

            var metaTxt = TourUiTheme.CreateText(card, metaTag, 11f, TourUiTheme.TextMuted, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true);
            metaTxt.characterSpacing = 2.5f;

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
                Title = title,
                Description = desc,
                MetaTag = metaTag,
                PillTag = pillTag,
                OnSelect = onSelect,
                Root = card,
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
                    : TourUiTheme.Hex("#161E2E", 0.78f);
            }
        }

        private void BuildRightSpotlightColumn(RectTransform parent, BandRecord? band, string dot)
        {
            var right = TourUiTheme.CreateChild(parent, "RightSpotlightColumn");
            var rightLe = right.gameObject.AddComponent<LayoutElement>();
            rightLe.flexibleWidth = 1f;
            rightLe.flexibleHeight = 1f;
            rightLe.minWidth = 420f;

            var vlg = right.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 11f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var spotlight = TourUiTheme.CreatePanel(
                right,
                "SpotlightCard",
                TourUiTheme.Hex("#111929", 0.96f),
                radius: 14,
                borderColor: TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.25f));
            var spotLe = spotlight.gameObject.AddComponent<LayoutElement>();
            spotLe.flexibleHeight = 1f;
            spotLe.minHeight = 0f;

            var spotVlg = spotlight.gameObject.AddComponent<VerticalLayoutGroup>();
            spotVlg.childControlWidth = true;
            spotVlg.childControlHeight = true;
            spotVlg.childForceExpandWidth = true;
            spotVlg.childForceExpandHeight = false;

            if (band == null)
            {
                var pad = TourUiTheme.CreateChild(spotlight, "EmptyBand");
                var pVlg = pad.gameObject.AddComponent<VerticalLayoutGroup>();
                pVlg.padding = new RectOffset(28, 28, 40, 40);
                pVlg.spacing = 12f;
                pVlg.childAlignment = TextAnchor.MiddleCenter;
                TourUiTheme.CreateText(pad, "NO ACTIVE BAND YET", 28f, TourUiTheme.TextPrimary, FontWeight.Heavy, TextAlignmentOptions.Center);
                TourUiTheme.CreateText(pad, "Select Band Tour to create your garage crew and kick off the classic RB & GH World Tour.", 14f, TourUiTheme.TextSecondary, FontWeight.Regular, TextAlignmentOptions.Center, wrap: true);
            }
            else
            {
                BuildBandSpotlightContents(spotlight, band, dot);
            }

            // MOTD Banner
            var motd = TourUiTheme.CreatePanel(right, "MotdCard", TourUiTheme.BgPane, radius: 10, borderColor: TourUiTheme.BorderSubtle);
            var motdHlg = motd.gameObject.AddComponent<HorizontalLayoutGroup>();
            motdHlg.padding = new RectOffset(16, 16, 11, 11);
            motdHlg.spacing = 13f;
            motdHlg.childAlignment = TextAnchor.MiddleLeft;
            motdHlg.childControlWidth = true;
            motdHlg.childControlHeight = true;
            motdHlg.childForceExpandWidth = false;

            TourUiTheme.CreatePill(
                motd,
                "MOTD",
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.13f),
                TourUiTheme.Cyan,
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.30f),
                fontSize: 9.5f,
                padX: 8,
                padY: 4,
                radius: 6);

            var motdTxt = TourUiTheme.CreateText(
                motd,
                "<color=#F8FAFC><b>Classic RB & GH Band Tour:</b></color> Full-screen Band Select & Material-You List-Detail Tour Hub across 5 authentic campaigns (33 gigs) with zero YARG stock tracks.",
                12f,
                TourUiTheme.TextSecondary,
                FontWeight.Regular,
                wrap: true);
            motdTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private void BuildBandSpotlightContents(RectTransform spotlight, BandRecord band, string dot)
        {
            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            var arena = SplitCareerCalculator.GetArenaRank(band.ArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(band.SessionProXp);
            var passedIds = AccountContainer.GetPassedGigIds(band.Id);
            var members = AccountContainer.GetBandMembers(band.Id);
            int totalGigs = Math.Max(1, TourSessionManager.TourCatalog.Gigs.Count);

            // A. Spotlight Hero
            var hero = TourUiTheme.CreatePanel(spotlight, "SpotHero", TourUiTheme.Hex("#111F34", 0.96f), radius: 0);
            var hVlg = hero.gameObject.AddComponent<VerticalLayoutGroup>();
            hVlg.padding = new RectOffset(24, 24, 16, 14);
            hVlg.spacing = 6f;
            hVlg.childControlWidth = true;
            hVlg.childControlHeight = true;
            hVlg.childForceExpandWidth = true;

            var eyeRow = TourUiTheme.CreateChild(hero, "Eyebrow");
            var eHlg = eyeRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            eHlg.childControlWidth = true;
            eHlg.childControlHeight = true;
            eHlg.childForceExpandWidth = false;

            var eyeLbl = TourUiTheme.CreateText(
                eyeRow,
                $"{TourUiTheme.BulletDot()} ACTIVE BAND PREVIEW",
                10.5f,
                TourUiTheme.Cyan,
                FontWeight.Bold,
                uppercase: true);
            eyeLbl.characterSpacing = 3.5f;
            eyeLbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            TourUiTheme.CreatePill(
                eyeRow,
                $"{passedIds.Count}/{totalGigs} GIGS CLEARED",
                TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.15f),
                TourUiTheme.Emerald,
                TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.35f),
                fontSize: 9.5f,
                padX: 8,
                padY: 2,
                radius: 4);

            TourUiTheme.CreateText(hero, band.BandName, 33f, TourUiTheme.TextPrimary, FontWeight.Heavy, uppercase: true);

            var eraRow = TourUiTheme.CreateChild(hero, "EraLine");
            var erHlg = eraRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            erHlg.spacing = 10f;
            erHlg.childAlignment = TextAnchor.MiddleLeft;
            erHlg.childControlWidth = true;
            erHlg.childControlHeight = true;
            erHlg.childForceExpandWidth = false;

            TourUiTheme.CreatePill(
                eraRow,
                $"ERA {era.EraNumber} {dot} {era.EraName.ToUpperInvariant()}",
                TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.14f),
                TourUiTheme.Gold,
                TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.38f),
                fontSize: 10f,
                padX: 9,
                padY: 3,
                radius: 11);

            string memberCap = members.Count == 1 ? "1 Member" : $"{Math.Max(1, members.Count)} Members";
            TourUiTheme.CreateText(
                eraRow,
                $"<color=#CBD5E1>{era.TransportName}</color>  <color=#64748B>{dot} {memberCap}</color>",
                12.5f,
                TourUiTheme.TextSecondary,
                FontWeight.Medium);

            // Fans Bar
            var fansHead = TourUiTheme.CreateChild(hero, "FansHead");
            var fhHlg = fansHead.gameObject.AddComponent<HorizontalLayoutGroup>();
            fhHlg.childControlWidth = true;
            fhHlg.childControlHeight = true;
            fhHlg.childForceExpandWidth = false;

            string fanTitle = era.IsMaxEra
                ? $"Max Era ({era.TransportName})"
                : $"Fans to Era {era.EraNumber + 1}";
            var ftLbl = TourUiTheme.CreateText(fansHead, fanTitle, 11.5f, TourUiTheme.TextSecondary, FontWeight.SemiBold);
            ftLbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            string fanVal = era.IsMaxEra
                ? $"{band.TotalFans:N0} MAX"
                : $"{band.TotalFans:N0} <color=#64748B>/ {era.NextEraMinFans:N0}</color>";
            TourUiTheme.CreateText(fansHead, fanVal, 11.5f, TourUiTheme.TextPrimary, FontWeight.Bold, TextAlignmentOptions.MidlineRight);

            float fanRatio = era.IsMaxEra
                ? 1f
                : Mathf.Clamp01((float) (band.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
            TourUiTheme.CreateProgressBar(hero, fanRatio, TourUiTheme.Cyan, height: 6.5f);

            var heroDiv = TourUiTheme.CreateChild(spotlight, "Divider");
            var hdLe = heroDiv.gameObject.AddComponent<LayoutElement>();
            hdLe.preferredHeight = 1f;
            heroDiv.gameObject.AddComponent<Image>().color = TourUiTheme.BorderSubtle;

            // B. Spotlight Body: Split Career + Recommended Next Gig
            var body = TourUiTheme.CreateChild(spotlight, "SpotBody");
            var bodyLe = body.gameObject.AddComponent<LayoutElement>();
            bodyLe.flexibleHeight = 1f;
            bodyLe.minHeight = 0f;

            var bVlg = body.gameObject.AddComponent<VerticalLayoutGroup>();
            bVlg.padding = new RectOffset(24, 24, 13, 14);
            bVlg.spacing = 12f;
            bVlg.childControlWidth = true;
            bVlg.childControlHeight = true;
            bVlg.childForceExpandWidth = true;
            bVlg.childForceExpandHeight = false;

            var splitRow = TourUiTheme.CreateChild(body, "SplitRanks");
            var srHlg = splitRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            srHlg.spacing = 11f;
            srHlg.childControlWidth = true;
            srHlg.childControlHeight = true;
            srHlg.childForceExpandWidth = true;

            BuildSpotRankBox(splitRow, $"ARENA TOUR {dot} PLASTIC", arena, "SHOWMANSHIP", TourUiTheme.Cyan);
            BuildSpotRankBox(splitRow, $"SESSION PRO {dot} REAL GUITAR", session, "VIRTUOSO", TourUiTheme.Emerald);

            // Recommended Next Gig Preview
            var nextGig = TourSessionManager.TourCatalog.Gigs
                .FirstOrDefault(g => !g.IsWager && band.CurrentEra >= g.RequiredEra && !passedIds.Contains(g.Id))
                ?? TourSessionManager.TourCatalog.Gigs.FirstOrDefault(g => band.CurrentEra >= g.RequiredEra)
                ?? TourSessionManager.TourCatalog.Gigs.FirstOrDefault();

            if (nextGig != null)
            {
                BuildNextGigCard(body, nextGig, dot);
            }
        }

        private static void BuildSpotRankBox(Transform parent, string kicker, CareerRankInfo rank, string tag, Color accent)
        {
            var box = TourUiTheme.CreatePanel(parent, $"SpotRank_{tag}", TourUiTheme.BgSurfaceDark, radius: 10, borderColor: TourUiTheme.BorderSubtle);
            box.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var vlg = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(13, 13, 10, 10);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            var k = TourUiTheme.CreateText(box, kicker, 9.5f, accent, FontWeight.Bold, uppercase: true);
            k.characterSpacing = 2.5f;
            TourUiTheme.CreateText(box, $"Rank {rank.Rank} {TourUiTheme.MidDot()} {rank.Title}", 18.5f, TourUiTheme.TextPrimary, FontWeight.Bold, uppercase: true);

            float ratio = rank.IsMaxRank
                ? 1f
                : Mathf.Clamp01((float) (rank.CurrentXp - rank.RankFloorXp) / Math.Max(1L, rank.NextRankXp - rank.RankFloorXp));
            TourUiTheme.CreateProgressBar(box, ratio, accent, height: 5.5f);

            var sub = TourUiTheme.CreateChild(box, "Sub");
            var sHlg = sub.gameObject.AddComponent<HorizontalLayoutGroup>();
            sHlg.childControlWidth = true;
            sHlg.childControlHeight = true;
            sHlg.childForceExpandWidth = false;

            string xpStr = rank.IsMaxRank ? $"{rank.CurrentXp:N0} XP (MAX)" : $"{rank.CurrentXp:N0} / {rank.NextRankXp:N0} XP";
            var xpLbl = TourUiTheme.CreateText(sub, xpStr, 10f, TourUiTheme.TextMuted, FontWeight.SemiBold);
            xpLbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            TourUiTheme.CreateText(sub, tag, 9.5f, accent, FontWeight.Bold, TextAlignmentOptions.MidlineRight);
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
            card.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var vlg = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 12, 12);
            vlg.spacing = 5f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var head = TourUiTheme.CreateChild(card, "Head");
            var hHlg = head.gameObject.AddComponent<HorizontalLayoutGroup>();
            hHlg.childControlWidth = true;
            hHlg.childControlHeight = true;
            hHlg.childForceExpandWidth = false;

            string recTag = gig.IsHeadliner ? $"RECOMMENDED NEXT {dot} HEADLINER" : "RECOMMENDED NEXT GIG";
            TourUiTheme.CreatePill(head, recTag, TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.14f), TourUiTheme.Gold, TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.35f), 9.5f, 7, 2, 4);

            var spacer = TourUiTheme.CreateChild(head, "Spacer");
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            int readyCount = previewSlots.Count(s => s.AssignedSong != null);
            Color rCol = readiness.IsFullyReady ? TourUiTheme.Emerald : readiness.MissingRequired > 0 ? TourUiTheme.Crimson : TourUiTheme.Amber;
            TourUiTheme.CreatePill(
                head,
                $"{readyCount}/{previewSlots.Count} READY",
                TourUiTheme.WithAlpha(rCol, 0.16f),
                rCol,
                null,
                fontSize: 9.5f,
                padX: 7,
                padY: 2,
                radius: 10);

            TourUiTheme.CreateText(card, gig.Name, 21.5f, Color.white, FontWeight.Heavy, uppercase: true);
            TourUiTheme.CreateText(
                card,
                $"{gig.VenueName} {dot} Era {gig.RequiredEra} {dot} {gig.CampaignName} ({gig.Slots.Count}-Song Set)",
                11.5f,
                TourUiTheme.TextSecondary,
                FontWeight.Regular);

            // Up to 4 song preview rows
            foreach (var slot in previewSlots.Take(4))
            {
                var row = TourUiTheme.CreatePanel(card, "SetRow", TourUiTheme.Hex("#0B101B", 0.68f), radius: 7);
                var rowLe = row.gameObject.AddComponent<LayoutElement>();
                rowLe.preferredHeight = 27f;

                var rHlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                rHlg.padding = new RectOffset(9, 9, 3, 3);
                rHlg.spacing = 8f;
                rHlg.childAlignment = TextAnchor.MiddleLeft;
                rHlg.childControlWidth = true;
                rHlg.childControlHeight = true;
                rHlg.childForceExpandWidth = false;

                var (srcTag, srcBg, srcTxt, srcBorder) = TourUiTheme.GetCampaignTagStyle(gig.CampaignId, slot.Rule.RequiredSourceHint);
                var chip = TourUiTheme.CreatePill(row, srcTag, srcBg, srcTxt, srcBorder, 8.5f, 5, 1, 4);
                chip.gameObject.AddComponent<LayoutElement>().preferredWidth = 42f;

                string title = slot.AssignedSong != null ? slot.AssignedSong.Name : slot.Rule.RequiredTitle ?? slot.Rule.Label;
                string artist = slot.AssignedSong != null ? slot.AssignedSong.Artist : slot.Rule.RequiredArtist ?? string.Empty;
                string display = !string.IsNullOrWhiteSpace(artist)
                    ? $"<b>{title}</b> <color=#64748B>— {artist}</color>"
                    : $"<b>{title}</b>";
                var songTxt = TourUiTheme.CreateText(row, display, 11.5f, TourUiTheme.TextPrimary, FontWeight.Medium);
                songTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                if (slot.AssignedSong != null)
                {
                    TourUiTheme.CreatePill(row, "INSTALLED", TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.16f), TourUiTheme.Emerald, null, 8.5f, 6, 1, 8);
                }
                else if (slot.InstalledButUnplayableForBand)
                {
                    TourUiTheme.CreatePill(row, "SWITCH", TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.18f), TourUiTheme.Hex("#FDBA74"), null, 8.5f, 6, 1, 8);
                }
                else
                {
                    TourUiTheme.CreatePill(row, "MISSING", TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.18f), TourUiTheme.Hex("#FCA5A5"), null, 8.5f, 6, 1, 8);
                }
            }

            var flex = TourUiTheme.CreateChild(card, "Flex");
            flex.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var rewRow = TourUiTheme.CreateChild(card, "RewardStrip");
            var rwHlg = rewRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            rwHlg.spacing = 14f;
            rwHlg.childControlWidth = true;
            rwHlg.childControlHeight = true;
            rwHlg.childForceExpandWidth = false;

            TourUiTheme.CreateText(rewRow, $"+${gig.BonusCash:N0} Cash", 11.5f, TourUiTheme.Emerald, FontWeight.Bold);
            TourUiTheme.CreateText(rewRow, $"+{gig.BonusFans:N0} Fans", 11.5f, TourUiTheme.Cyan, FontWeight.Bold);
            if (gig.ForgeTokenReward > 0)
            {
                TourUiTheme.CreateText(rewRow, $"+{gig.ForgeTokenReward} Forge Token", 11.5f, TourUiTheme.Gold, FontWeight.Bold);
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
