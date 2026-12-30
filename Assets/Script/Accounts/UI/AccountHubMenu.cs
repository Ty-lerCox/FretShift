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
using YARG.Tour;
using YARG.Tour.UI;
using YARG.UI.Material10Ft;

namespace YARG.Accounts.UI
{
    /// <summary>
    /// FretShift AAA UI v3 Screen V3-04A ("Account &amp; Achievements"):
    /// Connected account switcher, sculpted left Profile &amp; Split Career XP card with 2x2 Wallet/Milestone
    /// tiles + Vocal Range tuner + Gear Shop CTA, and right 3-column M3 Expressive Showcase Badges &amp;
    /// Milestones grid (with Warm Alabaster #F6F3EC 10-foot inverted focus cards), Milestone 6 1-of-1
    /// Trophy Wall tab, and Full Wallet Ledger view.
    /// </summary>
    public sealed class AccountHubMenu : MaterialScreenBase
    {
        private const string TrophyWallTrackId = "trophy_wall";

        private sealed class MountedAchCard
        {
            public AchievementProgress Progress = null!;
            public RectTransform Root = null!;
            public CanvasGroup Group = null!;
            public SdfRoundedImage Bg = null!;
            public SdfRoundedImage IconBox = null!;
            public Image? IconImg;
            public SdfRoundedImage PillBg = null!;
            public TextMeshProUGUI PillTxt = null!;
            public TextMeshProUGUI TitleTxt = null!;
            public TextMeshProUGUI DescTxt = null!;
            public TextMeshProUGUI FootTxt = null!;
        }

        private sealed class MountedTrophyCard
        {
            public ForgedItemRecord Item = null!;
            public RectTransform Root = null!;
            public CanvasGroup Group = null!;
            public SdfRoundedImage Bg = null!;
        }

        private readonly List<string> _trackIds = new();
        private readonly List<MountedAchCard> _achCards = new();
        private readonly List<MountedTrophyCard> _trophyCards = new();
        private List<AccountBadgeInfo> _ownedBadges = new();
        private List<ForgedItemRecord> _forgedItems = new();

        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private RectTransform _topSwitcherHost = null!;
        private PivotPillRail _trackRail = null!;

        // Left Sculpted Profile Card
        private TextMeshProUGUI _avatarTxt = null!;
        private RawImage _avatarPinImg = null!;
        private TextMeshProUGUI _acctNameTxt = null!;
        private TextMeshProUGUI _acctRankSubTxt = null!;
        private BadgePill _acctBadgePill = null!;

        private TextMeshProUGUI _arenaRowLeftTxt = null!;
        private TextMeshProUGUI _arenaRowRightTxt = null!;
        private ProgressBar _arenaBar = null!;
        private TextMeshProUGUI _proRowLeftTxt = null!;
        private TextMeshProUGUI _proRowRightTxt = null!;
        private ProgressBar _proBar = null!;

        private TextMeshProUGUI _statWalletVal = null!;
        private TextMeshProUGUI _statGoldVal = null!;
        private TextMeshProUGUI _statFcVal = null!;
        private TextMeshProUGUI _statBadgesVal = null!;

        private TextMeshProUGUI _vocalPresetTxt = null!;
        private TextMeshProUGUI _vocalMinNoteTxt = null!;
        private TextMeshProUGUI _vocalMaxNoteTxt = null!;

        private RectTransform _leftySwitchHost = null!;
        private TextMeshProUGUI _defaultSpeedValTxt = null!;
        private TextMeshProUGUI _familyDiffsTxt = null!;

        private FretActionButton _shopCtaBtn = null!;

        // Right Showcase Pane (Achievements 3-Col Grid | Trophy Wall | Full Wallet Ledger)
        private RectTransform _achPaneHost = null!;
        private TextMeshProUGUI _achSectionTitleTxt = null!;
        private TextMeshProUGUI _achSectionMetaTxt = null!;
        private ScrollRect _achScroll = null!;

        private RectTransform _trophyPaneHost = null!;
        private TextMeshProUGUI _trophySummaryTxt = null!;
        private ScrollRect _trophyScroll = null!;

        private RectTransform _fullLedgerHost = null!;
        private TextMeshProUGUI _fullLedgerTitle = null!;
        private ScrollRect _fullLedgerScroll = null!;

        private string _activeTrackId = "all";
        private int _focusedAchIndex;
        private int _focusedTrophyIndex;
        private string _lastHubRenderSignature = string.Empty;
        private bool _showingFullLedger;

        protected override bool UseV3Native1080pCanvas => true;

        private bool IsShowingTrophyWall =>
            !_showingFullLedger &&
            string.Equals(_activeTrackId, TrophyWallTrackId, StringComparison.OrdinalIgnoreCase);

        protected override void OnScreenOpened()
        {
            _showingFullLedger = false;
            _focusedAchIndex = 0;
            _focusedTrophyIndex = 0;
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 84f,
                ShowSubBar = false,
                FooterHeight = 58f,
                HorizontalPadding = 68f,
                CyanGlowAlpha = 0.13f,
                GoldGlowAlpha = 0.05f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 68);
            _header.Mount(_shell.TopBarSlot);

            _topSwitcherHost = MaterialLayout.CreateChild(_shell.TopBarSlot, "ConnectedAccountSwitch");
            _topSwitcherHost.anchorMin = new Vector2(1f, 0.5f);
            _topSwitcherHost.anchorMax = new Vector2(1f, 0.5f);
            _topSwitcherHost.pivot = new Vector2(1f, 0.5f);
            _topSwitcherHost.anchoredPosition = new Vector2(-68f, 0f);
            MaterialLayout.SetLayout(_topSwitcherHost, ignoreLayout: true);
            MaterialLayout.AddHLayout(_topSwitcherHost, spacing: 4f, align: TextAnchor.MiddleRight);

            var mainGrid = MaterialLayout.CreateChild(_shell.BodySlot, "AccountMainGrid");
            MaterialLayout.SetLayout(mainGrid, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(
                mainGrid,
                spacing: 34f,
                padding: new RectOffset(68, 68, 8, 16),
                align: TextAnchor.UpperLeft,
                expandWidth: false,
                expandHeight: true);

            MountLeftProfileCard(mainGrid);
            MountRightShowcaseColumn(mainGrid);
        }

        private void MountLeftProfileCard(RectTransform parent)
        {
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                "ProfileCard",
                MaterialTokens.SurfaceContainerLow,
                radius: 36f,
                shadowSoftness: 28f,
                shadowOffsetY: -12f,
                shadowAlpha: 0.44f).rectTransform;
            MaterialLayout.SetLayout(card, width: 516f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(
                card,
                spacing: 16f,
                padding: new RectOffset(32, 32, 28, 28),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            // 1. Top Avatar + Name + Rank + Equipped Badge
            var profTop = MaterialLayout.CreateChild(card, "ProfTop");
            MaterialLayout.SetLayout(profTop, height: 86f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(profTop, spacing: 20f, align: TextAnchor.MiddleLeft);

            var avatarSdf = MaterialLayout.CreateSdfSurface(
                profTop,
                "Avatar",
                MaterialTokens.Primary,
                radius: 28f,
                gradientEndColor: MaterialTokens.PrimaryGradientEnd,
                shadowSoftness: 18f,
                shadowOffsetY: -8f,
                shadowAlpha: 0.28f,
                shadowIsGoldGlow: true).rectTransform;
            MaterialLayout.SetLayout(avatarSdf, width: 84f, height: 84f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(avatarSdf, align: TextAnchor.MiddleCenter);

            _avatarTxt = MaterialLayout.CreateDisplayText(avatarSdf, "P", 38f, MaterialTokens.OnPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_avatarTxt, flexW: 1f, flexH: 1f);

            var pinGo = MaterialLayout.CreateChild(avatarSdf, "PinArt");
            MaterialLayout.Stretch(pinGo, 8f, 8f, 8f, 8f);
            MaterialLayout.SetLayout(pinGo, ignoreLayout: true);
            _avatarPinImg = pinGo.gameObject.AddComponent<RawImage>();
            _avatarPinImg.raycastTarget = false;
            _avatarPinImg.gameObject.SetActive(false);

            var nameCol = MaterialLayout.CreateChild(profTop, "NameCol");
            MaterialLayout.SetLayout(nameCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(nameCol, spacing: 4f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var nameRow = MaterialLayout.CreateChild(nameCol, "NameRow");
            MaterialLayout.SetLayout(nameRow, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(nameRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            _acctNameTxt = MaterialLayout.CreateDisplayText(nameRow, "Player", 36f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_acctNameTxt, height: MaterialLayout.SafeLineHeight(36f), flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_acctNameTxt.rectTransform, RenameActivePlayer);

            _acctBadgePill = new BadgePill(12.5f, 12, 4, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            _acctBadgePill.Mount(nameRow);
            MaterialLayout.MakeInteractive(_acctBadgePill.Root, CycleEquippedBadge);

            _acctRankSubTxt = MaterialLayout.CreateText(nameCol, "Rank 1 · Studio Performer", 15.5f, MaterialTokens.Primary, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_acctRankSubTxt, height: 22f, flexW: 1f, flexH: 0f);

            // 2. Split Career XP Box
            var xpBox = MaterialLayout.CreateSdfSurface(card, "XpBox", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(xpBox, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(xpBox, spacing: 8f, padding: new RectOffset(20, 20, 16, 16), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var arRow = MaterialLayout.CreateChild(xpBox, "ArenaRow");
            MaterialLayout.SetLayout(arRow, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(arRow, align: TextAnchor.MiddleLeft);
            _arenaRowLeftTxt = MaterialLayout.CreateText(arRow, "Arena Tour", 14f, MaterialTokens.OnSurface, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_arenaRowLeftTxt, height: 20f, flexW: 1f, flexH: 0f);
            _arenaRowRightTxt = MaterialLayout.CreateText(arRow, "0 XP", 14f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_arenaRowRightTxt, height: 20f, flexW: 0f, flexH: 0f);

            _arenaBar = new ProgressBar(barHeight: 10f, showCaptionRow: false);
            _arenaBar.Mount(xpBox);

            var prRow = MaterialLayout.CreateChild(xpBox, "ProRow");
            MaterialLayout.SetLayout(prRow, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(prRow, align: TextAnchor.MiddleLeft);
            _proRowLeftTxt = MaterialLayout.CreateText(prRow, "Session Pro (Real Guitar)", 14f, MaterialTokens.OnSurface, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_proRowLeftTxt, height: 20f, flexW: 1f, flexH: 0f);
            _proRowRightTxt = MaterialLayout.CreateText(prRow, "0 XP", 14f, MaterialTokens.StageSage, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_proRowRightTxt, height: 20f, flexW: 0f, flexH: 0f);

            _proBar = new ProgressBar(barHeight: 10f, showCaptionRow: false);
            _proBar.Mount(xpBox);

            // 3. 2x2 Wallet & Career Stat Tiles
            var statsGrid = MaterialLayout.CreateChild(card, "WalletStats2x2");
            MaterialLayout.SetLayout(statsGrid, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(statsGrid, spacing: 12f, expandWidth: true, expandHeight: false);

            var r1 = MaterialLayout.CreateChild(statsGrid, "Row1");
            MaterialLayout.SetLayout(r1, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(r1, spacing: 12f, expandWidth: true, expandHeight: true);
            _statWalletVal = MountMiniStatTile(r1, "Personal Wallet", MaterialTokens.Primary, ToggleFullLedger);
            _statGoldVal = MountMiniStatTile(r1, "Gold Star Songs", MaterialTokens.OnSurface, null);

            var r2 = MaterialLayout.CreateChild(statsGrid, "Row2");
            MaterialLayout.SetLayout(r2, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(r2, spacing: 12f, expandWidth: true, expandHeight: true);
            _statFcVal = MountMiniStatTile(r2, "Full Combos & Forge", MaterialTokens.OnSurface, OpenAiForgeShop);
            _statBadgesVal = MountMiniStatTile(r2, "Badges Earned", MaterialTokens.StageSage, CycleEquippedBadge);

            // 4. Compact Vocal Range Tuner + Personal Gameplay Feel Box
            MountCompactVocalTuner(card);
            MountPersonalFeelBox(card);

            MaterialLayout.CreateSpacer(card, flexH: true);

            // 5. Studio Gold Gear Shop CTA
            _shopCtaBtn = new FretActionButton(height: 58f, fontSize: 20f, padX: 24, expandWidth: true);
            _shopCtaBtn.Mount(card);
        }

        private static TextMeshProUGUI MountMiniStatTile(RectTransform parent, string label, Color valColor, Action? onClick)
        {
            var tile = MaterialLayout.CreateSdfSurface(parent, $"Stat_{label}", MaterialTokens.SurfaceContainer, radius: 20f, raycastTarget: onClick != null).rectTransform;
            MaterialLayout.SetLayout(tile, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(tile, spacing: 3f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var lbl = MaterialLayout.CreateText(tile, label, 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(lbl, height: 18f, flexW: 1f, flexH: 0f);

            var val = MaterialLayout.CreateDisplayText(tile, "0", 27f, valColor, FontWeight.Heavy);
            MaterialLayout.SetLayout(val, height: MaterialLayout.SafeLineHeight(27f), flexW: 1f, flexH: 0f);

            if (onClick != null)
            {
                MaterialLayout.MakeInteractive(tile, onClick);
            }

            return val;
        }

        private void MountCompactVocalTuner(RectTransform parent)
        {
            var voxCard = MaterialLayout.CreateSdfSurface(parent, "VocalRangeBox", MaterialTokens.SurfaceContainer, radius: 20f).rectTransform;
            MaterialLayout.SetLayout(voxCard, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(voxCard, spacing: 8f, padding: new RectOffset(18, 18, 12, 12), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var vHead = MaterialLayout.CreateChild(voxCard, "VocalHead");
            MaterialLayout.SetLayout(vHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(vHead, spacing: 8f, align: TextAnchor.MiddleLeft);

            var vTitle = MaterialLayout.CreateText(vHead, "Vocal Range (1-Click Auto-Fit)", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold);
            MaterialLayout.SetLayout(vTitle, height: 20f, flexW: 1f, flexH: 0f);

            var presetBtn = MaterialLayout.CreateSdfPill(vHead, "VocalPresetPill", MaterialTokens.PrimaryContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(presetBtn, height: 26f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(presetBtn, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            _vocalPresetTxt = MaterialLayout.CreateText(presetBtn, "Baritenor C3 to D4", 12.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_vocalPresetTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(presetBtn, () => CycleVocalPreset(1));

            var tuneRow = MaterialLayout.CreateChild(voxCard, "VocalTuneRow");
            MaterialLayout.SetLayout(tuneRow, height: 32f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tuneRow, spacing: 8f, align: TextAnchor.MiddleLeft);

            var lowLbl = MaterialLayout.CreateText(tuneRow, "Low", 12.5f, MaterialTokens.OnSurfaceMuted, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(lowLbl, height: 18f, flexW: 0f, flexH: 0f);
            MountMiniNoteStepper(tuneRow, "Min", () => StepVocalMin(-1), () => StepVocalMin(1), out _vocalMinNoteTxt);

            MaterialLayout.CreateSpacer(tuneRow, flexW: true);

            var toTxt = MaterialLayout.CreateText(tuneRow, "to", 13f, MaterialTokens.OnSurfaceMuted, FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(toTxt, height: 18f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(tuneRow, flexW: true);

            var highLbl = MaterialLayout.CreateText(tuneRow, "High", 12.5f, MaterialTokens.OnSurfaceMuted, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(highLbl, height: 18f, flexW: 0f, flexH: 0f);
            MountMiniNoteStepper(tuneRow, "Max", () => StepVocalMax(-1), () => StepVocalMax(1), out _vocalMaxNoteTxt);
        }

        private static void MountMiniNoteStepper(
            RectTransform parent,
            string id,
            Action onMinus,
            Action onPlus,
            out TextMeshProUGUI valueTxt)
        {
            var minus = MaterialLayout.CreateSdfPill(parent, $"Vocal{id}Minus", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(minus, width: 28f, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(minus, align: TextAnchor.MiddleCenter);
            var mTxt = MaterialLayout.CreateDisplayText(minus, "-", 16f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(mTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(minus, onMinus);

            valueTxt = MaterialLayout.CreateDisplayText(parent, "C3", 15.5f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(valueTxt, width: 40f, height: 22f, flexW: 0f, flexH: 0f);

            var plus = MaterialLayout.CreateSdfPill(parent, $"Vocal{id}Plus", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(plus, width: 28f, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plus, align: TextAnchor.MiddleCenter);
            var pTxt = MaterialLayout.CreateDisplayText(plus, "+", 16f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(pTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(plus, onPlus);
        }

        private void MountPersonalFeelBox(RectTransform parent)
        {
            var feelCard = MaterialLayout.CreateSdfSurface(parent, "PersonalFeelBox", MaterialTokens.SurfaceContainer, radius: 20f).rectTransform;
            MaterialLayout.SetLayout(feelCard, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(feelCard, spacing: 6f, padding: new RectOffset(18, 18, 10, 10), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var row = MaterialLayout.CreateChild(feelCard, "FeelTopRow");
            MaterialLayout.SetLayout(row, height: 30f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 10f, align: TextAnchor.MiddleLeft);

            var spdLbl = MaterialLayout.CreateText(row, "Speed", 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(spdLbl, height: 18f, flexW: 0f, flexH: 0f);
            MountMiniNoteStepper(row, "Spd", () => StepDefaultNoteSpeed(-0.5f), () => StepDefaultNoteSpeed(0.5f), out _defaultSpeedValTxt);

            MaterialLayout.CreateSpacer(row, flexW: true);

            var leftyLbl = MaterialLayout.CreateText(row, "Lefty Flip", 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(leftyLbl, height: 18f, flexW: 0f, flexH: 0f);
            _leftySwitchHost = MaterialLayout.CreateChild(row, "LeftySwitchHost");
            MaterialLayout.SetLayout(_leftySwitchHost, width: 52f, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_leftySwitchHost, align: TextAnchor.MiddleRight);
            MaterialLayout.MakeInteractive(_leftySwitchHost, TogglePlayerLeftyFlip);

            _familyDiffsTxt = MaterialLayout.CreateText(feelCard, "Per-instrument difficulty remembered automatically", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium);
            MaterialLayout.SetLayout(_familyDiffsTxt, height: 16f, flexW: 1f, flexH: 0f);
        }

        private void MountRightShowcaseColumn(RectTransform parent)
        {
            var col = MaterialLayout.CreateChild(parent, "RightShowcaseCol");
            MaterialLayout.SetLayout(col, flexW: 1f, flexH: 1f, minW: 560f, minH: 0f);
            MaterialLayout.AddVLayout(col, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Top Connected Track Rail
            var railWrap = MaterialLayout.CreateChild(col, "TrackRailWrap");
            MaterialLayout.SetLayout(railWrap, height: 46f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(railWrap, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
            _trackRail = new PivotPillRail(padX: 0);
            _trackRail.Mount(railWrap);
            _trackRail.TabSelected += OnTrackSelected;

            // A. 3-Column Showcase Badges & Milestones Grid
            _achPaneHost = MaterialLayout.CreateChild(col, "AchievementsPane");
            MaterialLayout.SetLayout(_achPaneHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_achPaneHost, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var secHead = MaterialLayout.CreateChild(_achPaneHost, "SectionHead");
            MaterialLayout.SetLayout(secHead, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(secHead, spacing: 14f, align: TextAnchor.MiddleLeft);

            _achSectionTitleTxt = MaterialLayout.CreateDisplayText(secHead, "Showcase Badges & Milestones", 26f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(_achSectionTitleTxt, height: 32f, flexW: 1f, flexH: 0f);

            _achSectionMetaTxt = MaterialLayout.CreateText(secHead, string.Empty, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_achSectionMetaTxt, height: 22f, flexW: 0f, flexH: 0f);

            _achScroll = MaterialLayout.CreateVerticalScrollView(_achPaneHost, "AchScroll", spacing: 16f, padding: new RectOffset(2, 8, 4, 8));

            // B. Milestone 6 Trophy Wall (1-of-1 Signature Gear)
            _trophyPaneHost = MaterialLayout.CreateSdfSurface(col, "TrophyWallPane", MaterialTokens.SurfaceContainerLow, radius: 32f).rectTransform;
            MaterialLayout.SetLayout(_trophyPaneHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_trophyPaneHost, spacing: 12f, padding: new RectOffset(26, 26, 22, 22), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _trophyPaneHost.gameObject.SetActive(false);

            _trophySummaryTxt = MaterialLayout.CreateText(_trophyPaneHost, string.Empty, 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_trophySummaryTxt, height: 24f, flexW: 1f, flexH: 0f);

            _trophyScroll = MaterialLayout.CreateVerticalScrollView(_trophyPaneHost, "TrophyWallScroll", spacing: 14f, padding: new RectOffset(2, 8, 4, 8));

            // C. Full Wallet Ledger View (Orange Fret)
            _fullLedgerHost = MaterialLayout.CreateSdfSurface(col, "FullLedgerHost", MaterialTokens.SurfaceContainerLow, radius: 32f).rectTransform;
            MaterialLayout.SetLayout(_fullLedgerHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_fullLedgerHost, spacing: 14f, padding: new RectOffset(28, 28, 24, 24), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _fullLedgerHost.gameObject.SetActive(false);

            var flTop = MaterialLayout.CreateChild(_fullLedgerHost, "FullLedgerTop");
            MaterialLayout.SetLayout(flTop, height: 44f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(flTop, spacing: 14f, align: TextAnchor.MiddleLeft);

            _fullLedgerTitle = MaterialLayout.CreateDisplayText(flTop, "Personal Wallet Ledger", 28f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_fullLedgerTitle, height: 36f, flexW: 1f, flexH: 0f);

            var closeFlBtn = new FretActionButton(height: 42f, fontSize: 15f, padX: 20);
            closeFlBtn.Mount(flTop);
            closeFlBtn.Bind(new FretActionButtonProps("Back to Badges", FretButtonVariant.SecondaryTonal, null, ToggleFullLedger));

            _fullLedgerScroll = MaterialLayout.CreateVerticalScrollView(_fullLedgerHost, "FullLedgerScroll", spacing: 10f, padding: new RectOffset(2, 8, 4, 8));
        }

        protected override void RefreshScreen()
        {
            var seats = CouchSessionService.GetSeatedOrAvailableAccounts();
            var account = CouchSessionService.GetActiveAccount();
            if (account == null && seats.Count > 0)
            {
                account = seats[0].Account;
                CouchSessionService.SetActiveAccount(account.Id);
            }

            _header.Bind(new TopHeaderProps
            {
                Title = "Players & Badges",
                TitleFontSize = 38f,
                LeftSubtitle = "Personal progression, gameplay feel, badges, and wallet across all instruments",
                OnBackClick = () => MenuManager.Instance?.PopMenu(),
            });

            // Top-right M3 Connected Player Switcher + Quick New Player button
            _topSwitcherHost.DestroyChildren();
            if (seats.Count > 0)
            {
                var items = new List<ConnectedButtonItem>(seats.Count);
                foreach (var s in seats)
                {
                    Guid id = s.Account.Id;
                    items.Add(new ConnectedButtonItem(id.ToString(), s.Account.DisplayName, () =>
                    {
                        CouchSessionService.SetActiveAccount(id);
                        _focusedAchIndex = 0;
                        RefreshScreen();
                    }));
                }
                MaterialLayout.CreateConnectedButtonGroup(
                    _topSwitcherHost,
                    "AccountsGroup",
                    items,
                    activeId: (account?.Id ?? Guid.Empty).ToString(),
                    height: 46f,
                    fontSize: 15f,
                    padX: 22,
                    invertedActive: true);
            }

            var addPlayerPill = MaterialLayout.CreateSdfPill(
                _topSwitcherHost,
                "NewPlayerPill",
                MaterialTokens.PrimaryContainer,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(addPlayerPill, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(addPlayerPill, spacing: 6f, padding: new RectOffset(16, 18, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(addPlayerPill, "person_add", 18f, MaterialTokens.Primary);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(addPlayerPill, "New Player", 14.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, allowOverflow: true), height: 20f);
            MaterialLayout.MakeInteractive(addPlayerPill, CreateNewPlayer);

            if (account == null)
            {
                BindFooter();
                return;
            }

            string dot = MaterialTokens.MidDot();
            var stats = AccountContainer.GetAggregateStats(account.Id);
            var equippedBadge = AccountContainer.GetEquippedBadge(account.Id);
            _ownedBadges = AccountContainer.GetOwnedBadges(account.Id);
            _forgedItems = AccountContainer.GetForgedItems(account.Id);
            var allBadges = AccountContainer.GetAllBadges();
            var allProgress = AccountContainer.GetAchievementProgress(account.Id);
            var tracks = AccountContainer.GetTrackSummaries(account.Id);

            // 1. Left Profile Card
            string init = !string.IsNullOrWhiteSpace(account.DisplayName) ? account.DisplayName.Trim()[..1].ToUpperInvariant() : "P";
            _avatarTxt.text = init;
            _acctNameTxt.text = account.DisplayName;

            if (equippedBadge != null)
            {
                _acctBadgePill.SetVisible(true);
                Color bCol = MaterialTokens.Hex(equippedBadge.ColorHex);
                _acctBadgePill.Bind(new BadgePillProps($"[{equippedBadge.Tag}]", MaterialTokens.WithAlpha(bCol, 0.20f), bCol));

                var pinTex = ShopArtCache.GetTexture(equippedBadge.IconPath);
                if (pinTex != null)
                {
                    _avatarPinImg.texture = pinTex;
                    _avatarPinImg.gameObject.SetActive(true);
                    _avatarTxt.gameObject.SetActive(false);
                }
                else
                {
                    _avatarPinImg.gameObject.SetActive(false);
                    _avatarTxt.gameObject.SetActive(true);
                }
            }
            else
            {
                _acctBadgePill.SetVisible(false);
                _avatarPinImg.gameObject.SetActive(false);
                _avatarTxt.gameObject.SetActive(true);
            }

            var arena = SplitCareerCalculator.GetArenaRank(stats.PersonalArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(stats.PersonalSessionProXp);

            float arenaRatio = arena.IsMaxRank ? 1f : Mathf.Clamp01((float) (arena.CurrentXp - arena.RankFloorXp) / Math.Max(1L, arena.NextRankXp - arena.RankFloorXp));
            float sessionRatio = session.IsMaxRank ? 1f : Mathf.Clamp01((float) (session.CurrentXp - session.RankFloorXp) / Math.Max(1L, session.NextRankXp - session.RankFloorXp));

            _acctRankSubTxt.text = $"Rank {Math.Max(arena.Rank, session.Rank)} {dot} {(session.CurrentXp > arena.CurrentXp ? session.Title : arena.Title)}";

            _arenaRowLeftTxt.text = $"Arena Rank {arena.Rank} ({arena.Title})";
            _arenaRowRightTxt.text = arena.IsMaxRank ? $"{arena.CurrentXp:N0} Max" : $"{arena.CurrentXp:N0} / {arena.NextRankXp:N0} XP";
            _arenaBar.Bind(new ProgressBarProps(arenaRatio, fillLeft: MaterialTokens.PrimaryGradientEnd, fillRight: MaterialTokens.Primary));

            _proRowLeftTxt.text = $"Session Pro Rank {session.Rank} ({session.Title})";
            _proRowRightTxt.text = session.IsMaxRank ? $"{session.CurrentXp:N0} Max" : $"{session.CurrentXp:N0} / {session.NextRankXp:N0} XP";
            _proBar.Bind(new ProgressBarProps(sessionRatio, fillLeft: MaterialTokens.Hex("#47A86E"), fillRight: MaterialTokens.StageSage));

            _statWalletVal.text = $"${account.CurrencyBalance:N0}";
            _statGoldVal.text = $"{stats.TotalGoldStarSongs:N0}";
            _statFcVal.text = account.ForgeTokens > 0
                ? $"{stats.TotalFcSongs:N0} FC {dot} {account.ForgeTokens} FT"
                : $"{stats.TotalFcSongs:N0} FCs";
            _statBadgesVal.text = $"{_ownedBadges.Count} / {Math.Max(1, allBadges.Count)}";

            var (vMin, vMax) = AccountContainer.GetVocalRange(account.Id);
            _vocalPresetTxt.text = VocalAutoFitCalculator.FormatShortPresetOrCustom(vMin, vMax).Replace("–", " to ");
            _vocalMinNoteTxt.text = VocalAutoFitCalculator.FormatMidiNote(vMin);
            _vocalMaxNoteTxt.text = VocalAutoFitCalculator.FormatMidiNote(vMax);

            // Personal Gameplay Feel (follows this Player across every Instrument Rig!)
            float defSpd = account.DefaultNoteSpeed > 0.5f ? account.DefaultNoteSpeed : 6f;
            _defaultSpeedValTxt.text = $"{defSpd:0.#}";
            _leftySwitchHost.DestroyChildren();
            MaterialLayout.CreateSdfSwitch(_leftySwitchHost, "PlayerLeftySw", account.LeftyFlip, TogglePlayerLeftyFlip);

            var modePrefs = AccountContainer.GetAllModePreferences(account.Id);
            if (modePrefs.Count > 0)
            {
                var parts = modePrefs.Take(4).Select(mp =>
                    $"{InstrumentFamilyHelper.FormatShortFamilyLabel((InstrumentFamily) mp.InstrumentFamily)}: {InstrumentFamilyHelper.FormatShortDifficulty((YARG.Core.Difficulty) mp.PreferredDifficulty)}");
                _familyDiffsTxt.text = string.Join($" {dot} ", parts);
            }
            else
            {
                _familyDiffsTxt.text = "Per-instrument difficulty remembered automatically";
            }

            _shopCtaBtn.Bind(new FretActionButtonProps(
                $"Open {account.DisplayName}'s Gear Shop",
                FretButtonVariant.PrimaryCyan,
                null,
                OpenRegularGearShop,
                "storefront"));

            // 2. Track Pivot Rail
            int unlockedTotal = allProgress.Count(p => p.Unlocked);
            _trackIds.Clear();
            var pivotItems = new List<PivotPillItem>
            {
                new("all", $"All ({unlockedTotal} / {allProgress.Count})"),
                new(
                    TrophyWallTrackId,
                    $"{MaterialTokens.StarGlyph()} Trophy Wall ({_forgedItems.Count})",
                    null,
                    _forgedItems.Count > 0 ? MaterialTokens.Primary : (Color?) null),
            };
            _trackIds.Add("all");
            _trackIds.Add(TrophyWallTrackId);

            foreach (var tr in tracks.Take(5))
            {
                string label = tr.Percent >= 100
                    ? $"{MaterialTokens.StarGlyph()} {tr.DisplayName} 100%"
                    : $"{tr.DisplayName} {tr.Percent}%";
                pivotItems.Add(new PivotPillItem(tr.TrackId, label));
                _trackIds.Add(tr.TrackId);
            }

            if (!_trackIds.Any(id => string.Equals(id, _activeTrackId, StringComparison.OrdinalIgnoreCase)))
            {
                _activeTrackId = "all";
            }

            _trackRail.Bind(new PivotPillRailProps
            {
                Items = pivotItems,
                ActiveId = _activeTrackId,
                ShowBlueFretIndicator = true,
                RightHintText = _showingFullLedger ? "Wallet Ledger" : null,
            });

            // Skip rebuilding cards on warm re-open when unchanged
            string forgedSig = string.Join(",", _forgedItems.Select(f => $"{f.Id:N}:{(f.IsEquipped ? 1 : 0)}"));
            string sig = $"{account.Id}|{account.CurrencyBalance}|{account.ForgeTokens}|{stats.PersonalArenaXp}|{stats.PersonalSessionProXp}|{stats.TotalSongsCompleted}|{equippedBadge?.Id}|{_ownedBadges.Count}|{unlockedTotal}|{_activeTrackId}|{_showingFullLedger}|{forgedSig}";
            bool dataChanged = !string.Equals(sig, _lastHubRenderSignature, StringComparison.Ordinal);
            _lastHubRenderSignature = sig;

            if (dataChanged)
            {
                if (_showingFullLedger)
                {
                    _achPaneHost.gameObject.SetActive(false);
                    _trophyPaneHost.gameObject.SetActive(false);
                    _fullLedgerHost.gameObject.SetActive(true);
                    BindFullLedger(account);
                }
                else if (IsShowingTrophyWall)
                {
                    _fullLedgerHost.gameObject.SetActive(false);
                    _achPaneHost.gameObject.SetActive(false);
                    _trophyPaneHost.gameObject.SetActive(true);
                    BindTrophyWall(account, dot);
                }
                else
                {
                    _fullLedgerHost.gameObject.SetActive(false);
                    _trophyPaneHost.gameObject.SetActive(false);
                    _achPaneHost.gameObject.SetActive(true);
                    BindAchievementsGrid(account, stats, allProgress, equippedBadge, dot);
                }
            }

            BindFooter();
        }

        private void BindAchievementsGrid(
            PlayerAccountRecord account,
            AccountAggregateStats stats,
            List<AchievementProgress> allProgress,
            AccountBadgeInfo? equippedBadge,
            string dot)
        {
            int unlockedTotal = allProgress.Count(p => p.Unlocked);
            long bonusEarned = allProgress.Where(p => p.Unlocked).Sum(p => (long) p.Definition.RewardCurrency);
            _achSectionTitleTxt.text = "Showcase Badges & Milestones";
            _achSectionMetaTxt.text = $"{unlockedTotal} Unlocked {dot} +${bonusEarned:N0} Milestone Cash {dot} {stats.TotalSongsCompleted:N0} Songs";

            var filtered = string.Equals(_activeTrackId, "all", StringComparison.OrdinalIgnoreCase)
                ? allProgress
                : allProgress.Where(p => string.Equals(
                    AchievementEngine.ResolveMasteryTrack(p.Definition),
                    _activeTrackId,
                    StringComparison.OrdinalIgnoreCase)).ToList();

            filtered = filtered
                .OrderByDescending(p => p.Unlocked)
                .ThenByDescending(p => p.TargetValue > 0 ? (double) p.CurrentValue / p.TargetValue : 0.0)
                .ThenBy(p => p.Definition.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            _achScroll.content.DestroyChildren();
            _achCards.Clear();

            const int cols = 3;
            RectTransform? rowRt = null;
            for (int i = 0; i < filtered.Count; i++)
            {
                if (i % cols == 0)
                {
                    rowRt = MaterialLayout.CreateChild(_achScroll.content, $"AchRow_{i / cols}");
                    MaterialLayout.SetLayout(rowRt, height: 224f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(rowRt, spacing: 16f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);
                }

                var card = MountAchievementCard(rowRt!, filtered[i], equippedBadge, i, dot);
                _achCards.Add(card);
            }

            int rem = filtered.Count % cols;
            if (rem != 0 && rowRt != null)
            {
                for (int f = rem; f < cols; f++)
                {
                    var filler = MaterialLayout.CreateChild(rowRt, $"AchFiller_{f}");
                    MaterialLayout.SetLayout(filler, width: 100f, flexW: 1f, flexH: 1f);
                }
            }

            _focusedAchIndex = _achCards.Count > 0 ? Mathf.Clamp(_focusedAchIndex, 0, _achCards.Count - 1) : 0;
            ApplyAchFocusVisuals(scrollIntoView: false);
        }

        private MountedAchCard MountAchievementCard(
            RectTransform rowParent,
            AchievementProgress prog,
            AccountBadgeInfo? equippedBadge,
            int index,
            string dot)
        {
            var def = prog.Definition;
            bool unlocked = prog.Unlocked;
            bool isPinned = unlocked &&
                equippedBadge != null &&
                !string.IsNullOrWhiteSpace(def.RewardUnlockItemId) &&
                string.Equals(equippedBadge.Id, def.RewardUnlockItemId, StringComparison.OrdinalIgnoreCase);

            var cardSdf = MaterialLayout.CreateSdfSurface(
                rowParent,
                $"Ach_{def.Id}",
                MaterialTokens.SurfaceContainerLow,
                radius: 28f,
                raycastTarget: true);
            MaterialLayout.SetLayout(cardSdf, width: 100f, flexW: 1f, flexH: 1f);

            var cg = cardSdf.gameObject.AddComponent<CanvasGroup>();
            MaterialLayout.AddVLayout(cardSdf, spacing: 10f, padding: new RectOffset(22, 22, 20, 18), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Top: 52x52 Icon Badge + Status Pill
            var top = MaterialLayout.CreateChild(cardSdf.rectTransform, "Top");
            MaterialLayout.SetLayout(top, height: 52f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 10f, align: TextAnchor.MiddleLeft);

            var iconBox = MaterialLayout.CreateSdfSurface(
                top,
                "IconBox",
                unlocked ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainer,
                radius: 18f);
            MaterialLayout.SetLayout(iconBox, width: 52f, height: 52f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(iconBox, align: TextAnchor.MiddleCenter);

            string catLower = (def.Category ?? string.Empty).ToLowerInvariant();
            string iconName = catLower.Contains("tour") ? "stadium"
                : catLower.Contains("guitar") || catLower.Contains("pro") ? "workspace_premium"
                : catLower.Contains("band") || catLower.Contains("coop") ? "groups"
                : catLower.Contains("streak") || catLower.Contains("fc") ? "local_fire_department"
                : "emoji_events";

            Image? iconImg = null;
            var customPinTex = !string.IsNullOrWhiteSpace(def.RewardBadgeIcon)
                ? ShopArtCache.GetTexture(def.RewardBadgeIcon)
                : null;
            if (customPinTex != null)
            {
                var pinRt = MaterialLayout.CreateChild(iconBox.rectTransform, "CustomPinArt");
                MaterialLayout.SetLayout(pinRt, width: 40f, height: 40f, flexW: 0f, flexH: 0f);
                var pinRaw = pinRt.gameObject.AddComponent<RawImage>();
                pinRaw.texture = customPinTex;
                pinRaw.color = unlocked ? Color.white : new Color(1f, 1f, 1f, 0.42f);
                pinRaw.raycastTarget = false;
            }
            else
            {
                iconImg = MaterialLayout.CreateIcon(iconBox.rectTransform, iconName, 26f, unlocked ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant);
            }

            MaterialLayout.CreateSpacer(top, flexW: true);

            string pillStr = isPinned
                ? "Pinned"
                : unlocked
                    ? "Unlocked"
                    : prog.TargetValue >= 1000
                        ? $"{MaterialTokens.FormatShortNumber(prog.CurrentValue)} / {MaterialTokens.FormatShortNumber(prog.TargetValue)}"
                        : $"{prog.CurrentValue:N0} / {prog.TargetValue:N0}";

            var pillSdf = MaterialLayout.CreateSdfPill(
                top,
                "StatusPill",
                unlocked ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh);
            MaterialLayout.SetLayout(pillSdf, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(pillSdf, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            var pillTxt = MaterialLayout.CreateText(
                pillSdf.rectTransform,
                pillStr,
                12.5f,
                unlocked ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant,
                FontWeight.Bold,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.SetLayout(pillTxt, height: 18f, flexW: 0f, flexH: 0f);

            // Title + Description
            var titleTxt = MaterialLayout.CreateDisplayText(cardSdf.rectTransform, def.Name, 21f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(titleTxt, height: MaterialLayout.SafeLineHeight(21f), flexW: 1f, flexH: 0f);

            var descTxt = MaterialLayout.CreateText(cardSdf.rectTransform, def.Description, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(descTxt, flexW: 1f, flexH: 1f, minH: 36f);

            // Footer Reward Line
            string rewardStr = def.RewardCurrency > 0 ? $"+${def.RewardCurrency:N0} Reward" : "Flex Badge";
            string footStr = unlocked
                ? $"Unlocked {dot} {rewardStr}"
                : $"{Math.Max(0L, prog.TargetValue - prog.CurrentValue):N0} remaining {dot} {rewardStr}";
            var footTxt = MaterialLayout.CreateText(
                cardSdf.rectTransform,
                footStr,
                13.5f,
                unlocked ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant,
                FontWeight.Bold);
            MaterialLayout.SetLayout(footTxt, height: 20f, flexW: 1f, flexH: 0f);

            int capturedIdx = index;
            MaterialLayout.MakeInteractive(
                cardSdf.rectTransform,
                onClick: () =>
                {
                    _focusedAchIndex = capturedIdx;
                    ApplyAchFocusVisuals(scrollIntoView: false);
                    EquipFocusedBadgeOrCycle();
                },
                onHover: () =>
                {
                    if (_focusedAchIndex != capturedIdx)
                    {
                        _focusedAchIndex = capturedIdx;
                        ApplyAchFocusVisuals(scrollIntoView: false);
                    }
                });

            return new MountedAchCard
            {
                Progress = prog,
                Root = cardSdf.rectTransform,
                Group = cg,
                Bg = cardSdf,
                IconBox = iconBox,
                IconImg = iconImg,
                PillBg = pillSdf,
                PillTxt = pillTxt,
                TitleTxt = titleTxt,
                DescTxt = descTxt,
                FootTxt = footTxt,
            };
        }

        private void ApplyAchFocusVisuals(bool scrollIntoView)
        {
            for (int i = 0; i < _achCards.Count; i++)
            {
                bool focused = i == _focusedAchIndex;
                var c = _achCards[i];
                bool unlocked = c.Progress.Unlocked;

                c.Group.alpha = focused ? 1f : (unlocked ? 0.96f : 0.84f);
                if (focused)
                {
                    c.Bg.color = MaterialTokens.FocusSurface;
                    c.Bg.SetElevationShadow(26f, -12f, 0.52f);
                    c.IconBox.color = MaterialTokens.Primary;
                    if (c.IconImg != null) c.IconImg.color = MaterialTokens.OnPrimary;
                    c.PillBg.color = MaterialTokens.OnPrimary;
                    c.PillTxt.color = MaterialTokens.OnPrimaryContainer;
                    c.TitleTxt.color = MaterialTokens.OnFocusSurface;
                    c.DescTxt.color = MaterialTokens.OnFocusSubtext;
                    c.FootTxt.color = MaterialTokens.Hex("#8B5700");
                }
                else
                {
                    c.Bg.color = MaterialTokens.SurfaceContainerLow;
                    c.Bg.ClearShadow();
                    c.IconBox.color = unlocked ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainer;
                    if (c.IconImg != null) c.IconImg.color = unlocked ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant;
                    c.PillBg.color = unlocked ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh;
                    c.PillTxt.color = unlocked ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant;
                    c.TitleTxt.color = MaterialTokens.OnSurface;
                    c.DescTxt.color = MaterialTokens.OnSurfaceVariant;
                    c.FootTxt.color = unlocked ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant;
                }
            }

            if (scrollIntoView && _focusedAchIndex >= 0 && _focusedAchIndex < _achCards.Count)
            {
                var rowParent = _achCards[_focusedAchIndex].Root.parent as RectTransform;
                MaterialLayout.ScrollIntoView(_achScroll, rowParent ?? _achCards[_focusedAchIndex].Root);
            }
        }

        private void BindTrophyWall(PlayerAccountRecord account, string dot)
        {
            string star = MaterialTokens.StarGlyph();
            int equippedCount = _forgedItems.Count(f => f.IsEquipped);
            _trophySummaryTxt.text =
                $"<color=#F5BC4E><b>{star} {_forgedItems.Count}</b></color> Signature Artifact(s)  {dot}  " +
                $"<color=#7FD6A0><b>{equippedCount}</b></color> Equipped  {dot}  " +
                $"Forge Balance: <color=#F5BC4E><b>{account.ForgeTokens} FT</b></color>";

            _trophyScroll.content.DestroyChildren();
            _trophyCards.Clear();

            if (_forgedItems.Count == 0)
            {
                var empty = MaterialLayout.CreateSdfSurface(
                    _trophyScroll.content,
                    "EmptyTrophyWall",
                    MaterialTokens.SurfaceContainer,
                    radius: 26f,
                    borderColor: MaterialTokens.PrimarySubtleRing,
                    borderThickness: 1.5f).rectTransform;
                MaterialLayout.SetLayout(empty, height: 240f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddVLayout(empty, spacing: 14f, padding: new RectOffset(32, 32, 28, 28), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

                var title = MaterialLayout.CreateDisplayText(empty, $"{star} No 1-of-1 Signature Gear Forged Yet", 26f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(title, height: 34f, flexW: 1f, flexH: 0f);

                string subMsg = account.ForgeTokens > 0
                    ? $"You have {account.ForgeTokens} AI Forge Token(s) ready! Open the AI Forge Studio in Gear Shop to craft your first 1-of-1 Signature Highway, Guitar Finish, or Enamel Crest."
                    : "Earn AI Forge Tokens by clearing Venue Headliners, finishing Tours, or winning Promoter Wager Gigs, then forge 1-of-1 gear seeded by your exact gig setlist.";
                var desc = MaterialLayout.CreateText(empty, subMsg, 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.Center, wrap: true);
                MaterialLayout.SetLayout(desc, flexW: 1f, flexH: 0f, minH: 44f);

                var openBtn = new FretActionButton(height: 50f, fontSize: 18f, padX: 28, minWidth: 280f);
                openBtn.Mount(empty);
                openBtn.Bind(new FretActionButtonProps(
                    account.ForgeTokens > 0 ? $"Open AI Forge ({account.ForgeTokens} FT)" : "Open AI Forge Studio",
                    FretButtonVariant.PrimaryCyan,
                    null,
                    OpenAiForgeShop,
                    "auto_awesome"));
                return;
            }

            for (int i = 0; i < _forgedItems.Count; i++)
            {
                var card = MountTrophyCard(_trophyScroll.content, _forgedItems[i], i, dot, star);
                _trophyCards.Add(card);
            }

            _focusedTrophyIndex = Mathf.Clamp(_focusedTrophyIndex, 0, _trophyCards.Count - 1);
            ApplyTrophyFocusVisuals(scrollIntoView: false);
        }

        private MountedTrophyCard MountTrophyCard(
            RectTransform parent,
            ForgedItemRecord item,
            int index,
            string dot,
            string star)
        {
            Color accentCol = MaterialTokens.Hex(item.AccentColorHex);
            Color rarityCol = MaterialTokens.Hex(ForgedRarityTiers.GetRarityColorHex(item.RarityTier));
            bool eq = item.IsEquipped;

            var cardSdf = MaterialLayout.CreateSdfSurface(
                parent,
                $"Trophy_{item.Id:N}",
                MaterialTokens.SurfaceContainer,
                radius: 24f,
                borderColor: eq ? MaterialTokens.StageSage : MaterialTokens.OutlineVariant,
                borderThickness: eq ? 2f : 1f,
                raycastTarget: true);
            MaterialLayout.SetLayout(cardSdf, height: 156f, flexW: 1f, flexH: 0f);
            var cg = cardSdf.gameObject.AddComponent<CanvasGroup>();

            MaterialLayout.AddHLayout(cardSdf, spacing: 18f, padding: new RectOffset(20, 20, 16, 16), align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            var artRaw = MaterialLayout.CreateSdfArt(
                cardSdf.rectTransform,
                "ArtPreview",
                radius: 18f,
                texture: ShopArtCache.GetPersistentTexture(item.AssetRelativePath) ?? V3AssetCache.GetFallbackAlbumTexture(index));
            MaterialLayout.SetLayout(artRaw, width: 120f, height: 120f, flexW: 0f, flexH: 0f);

            var col = MaterialLayout.CreateChild(cardSdf.rectTransform, "MetaCol");
            MaterialLayout.SetLayout(col, width: 0f, flexW: 1f, flexH: 1f, minW: 0f);
            MaterialLayout.AddVLayout(col, spacing: 5f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var topRow = MaterialLayout.CreateChild(col, "TopRow");
            MaterialLayout.SetLayout(topRow, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topRow, spacing: 8f, align: TextAnchor.MiddleLeft);

            var tierPill = new BadgePill(12.5f, 12, 4, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            tierPill.Mount(topRow);
            tierPill.Bind(new BadgePillProps(
                $"{star} 1-of-1 {item.RarityTier} {dot} {ForgedItemTypes.Normalize(item.ItemType)}",
                MaterialTokens.WithAlpha(rarityCol, 0.20f),
                rarityCol));

            MaterialLayout.CreateSpacer(topRow, flexW: true);

            var statusPill = new BadgePill(12.5f, 12, 4, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            statusPill.Mount(topRow);
            statusPill.Bind(new BadgePillProps(
                eq ? "Equipped" : "Green Fret to Equip",
                eq ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh,
                eq ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant));

            var titleTxt = MaterialLayout.CreateDisplayText(col, item.Title, 22f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(titleTxt, height: MaterialLayout.SafeLineHeight(22f), flexW: 1f, flexH: 0f);

            var loreTxt = MaterialLayout.CreateText(col, item.LoreInscription, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(loreTxt, flexW: 1f, flexH: 1f, minH: 34f);

            var prov = item.TryParseProvenance();
            string provText = prov != null
                ? prov.FormatCompactSummary($" {dot} ")
                : $"1-of-1 Signature Artifact {dot} FretShift Studio";
            var provLbl = MaterialLayout.CreateText(col, provText, 13f, accentCol, FontWeight.SemiBold);
            MaterialLayout.SetLayout(provLbl, height: 18f, flexW: 1f, flexH: 0f);

            int capturedIdx = index;
            MaterialLayout.MakeInteractive(
                cardSdf.rectTransform,
                onClick: () =>
                {
                    _focusedTrophyIndex = capturedIdx;
                    ApplyTrophyFocusVisuals(scrollIntoView: false);
                    ToggleFocusedTrophyEquip();
                },
                onHover: () =>
                {
                    if (_focusedTrophyIndex != capturedIdx)
                    {
                        _focusedTrophyIndex = capturedIdx;
                        ApplyTrophyFocusVisuals(scrollIntoView: false);
                    }
                });

            return new MountedTrophyCard
            {
                Item = item,
                Root = cardSdf.rectTransform,
                Group = cg,
                Bg = cardSdf,
            };
        }

        private void ApplyTrophyFocusVisuals(bool scrollIntoView)
        {
            for (int i = 0; i < _trophyCards.Count; i++)
            {
                bool focused = i == _focusedTrophyIndex;
                var c = _trophyCards[i];
                bool eq = c.Item.IsEquipped;
                c.Group.alpha = focused ? 1f : 0.90f;
                c.Bg.color = focused ? MaterialTokens.SurfaceContainerHigh : MaterialTokens.SurfaceContainer;
                c.Bg.SetBorder(
                    focused ? 2f : (eq ? 1.5f : 0f),
                    focused ? MaterialTokens.Primary : (eq ? MaterialTokens.StageSage : Color.clear));
            }

            if (scrollIntoView && _focusedTrophyIndex >= 0 && _focusedTrophyIndex < _trophyCards.Count)
            {
                MaterialLayout.ScrollIntoView(_trophyScroll, _trophyCards[_focusedTrophyIndex].Root);
            }
        }

        private void BindFullLedger(PlayerAccountRecord account)
        {
            string dot = MaterialTokens.MidDot();
            var entries = AccountContainer.GetRecentLedger(account.Id, limit: 40);
            _fullLedgerTitle.text = $"{account.DisplayName} {dot} Wallet Ledger ({entries.Count})";
            _fullLedgerScroll.content.DestroyChildren();

            if (entries.Count == 0)
            {
                var empty = MaterialLayout.CreateSdfSurface(_fullLedgerScroll.content, "EmptyFullLedger", MaterialTokens.SurfaceContainer, radius: 18f).rectTransform;
                MaterialLayout.SetLayout(empty, height: 74f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(empty, padding: new RectOffset(22, 22, 0, 0), align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateText(empty, "Complete a song or Tour Gig to start earning personal Wallet Cash!", 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.Center);
                return;
            }

            foreach (var rec in entries)
            {
                var row = MaterialLayout.CreateSdfSurface(_fullLedgerScroll.content, $"Ledger_{rec.Id}", MaterialTokens.SurfaceContainer, radius: 16f).rectTransform;
                MaterialLayout.SetLayout(row, height: 52f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 14f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleLeft);

                bool positive = rec.Delta >= 0;
                Color deltaCol = !positive
                    ? MaterialTokens.ErrorWarmCrimson
                    : string.Equals(rec.Source, "Achievement", StringComparison.OrdinalIgnoreCase)
                        ? MaterialTokens.Primary
                        : MaterialTokens.StageSage;
                string deltaStr = positive ? $"+${rec.Delta:N0}" : $"-${Math.Abs(rec.Delta):N0}";

                var dTxt = MaterialLayout.CreateDisplayText(row, deltaStr, 16f, deltaCol, FontWeight.Heavy, allowOverflow: true);
                MaterialLayout.SetLayout(dTxt, width: 84f, height: 22f, flexW: 0f, flexH: 0f);

                var descTxt = MaterialLayout.CreateText(row, rec.Description, 14.5f, MaterialTokens.OnSurface, FontWeight.Medium);
                MaterialLayout.SetLayout(descTxt, height: 22f, flexW: 1f, flexH: 0f);

                var ts = MaterialLayout.CreateText(row, rec.Timestamp.ToLocalTime().ToString("MMM d HH:mm"), 13.5f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(ts, height: 20f, flexW: 0f, flexH: 0f);

                var balTxt = MaterialLayout.CreateDisplayText(row, $"${rec.BalanceAfter:N0}", 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(balTxt, width: 82f, height: 22f, flexW: 0f, flexH: 0f);
            }
        }

        private void BindFooter()
        {
            string greenHint = _showingFullLedger
                ? "Close Ledger"
                : IsShowingTrophyWall
                    ? (_forgedItems.Count > 0 ? "Equip 1-of-1 Gear" : "Open AI Forge")
                    : "Pin Badge";

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, greenHint, OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Main Menu", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Switch Account", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Next Track", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, _showingFullLedger ? "Showcase Badges" : "Wallet Ledger", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = "Local SQLite Account Sync · Saved Automatically",
            });
        }

        protected override void OnNavigateVertical(int delta)
        {
            if (_showingFullLedger) return;
            if (IsShowingTrophyWall)
            {
                if (_trophyCards.Count == 0) return;
                _focusedTrophyIndex = ((_focusedTrophyIndex + delta) % _trophyCards.Count + _trophyCards.Count) % _trophyCards.Count;
                ApplyTrophyFocusVisuals(scrollIntoView: true);
                return;
            }

            if (_achCards.Count == 0) return;
            _focusedAchIndex = ((_focusedAchIndex + delta) % _achCards.Count + _achCards.Count) % _achCards.Count;
            ApplyAchFocusVisuals(scrollIntoView: true);
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            float px = fastModifier ? 280f : 112f;
            ScrollRect targetScroll = _showingFullLedger
                ? _fullLedgerScroll
                : (IsShowingTrophyWall ? _trophyScroll : _achScroll);
            MaterialLayout.StepScrollRect(targetScroll, direction, px);
            return true;
        }

        protected override void OnNavigateHorizontal(int delta) => CycleTrack(delta);

        protected override void OnFretGreen()
        {
            if (_showingFullLedger) ToggleFullLedger();
            else if (IsShowingTrophyWall) ToggleFocusedTrophyEquip();
            else EquipFocusedBadgeOrCycle();
        }

        protected override void OnFretRed()
        {
            if (_showingFullLedger)
            {
                ToggleFullLedger();
                return;
            }
            base.OnFretRed();
        }

        protected override void OnFretYellow()
        {
            var next = CouchSessionService.CycleActiveAccount(1);
            if (next != null)
            {
                _focusedAchIndex = 0;
                _focusedTrophyIndex = 0;
                RefreshScreen();
            }
        }

        protected override void OnFretBlue() => CycleTrack(1);
        protected override void OnFretOrange() => ToggleFullLedger();

        private void OnTrackSelected(string trackId)
        {
            if (string.Equals(_activeTrackId, trackId, StringComparison.OrdinalIgnoreCase)) return;
            _activeTrackId = trackId;
            _focusedAchIndex = 0;
            _focusedTrophyIndex = 0;
            _showingFullLedger = false;
            RefreshScreen();
        }

        private void CycleTrack(int delta)
        {
            if (_trackIds.Count == 0) return;
            int idx = _trackIds.FindIndex(id => string.Equals(id, _activeTrackId, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) idx = 0;
            int next = ((idx + delta) % _trackIds.Count + _trackIds.Count) % _trackIds.Count;
            OnTrackSelected(_trackIds[next]);
        }

        private void ToggleFullLedger()
        {
            _showingFullLedger = !_showingFullLedger;
            RefreshScreen();
        }

        private void ToggleFocusedTrophyEquip()
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null) return;

            if (_forgedItems.Count == 0 || _trophyCards.Count == 0)
            {
                OpenAiForgeShop();
                return;
            }

            int idx = Mathf.Clamp(_focusedTrophyIndex, 0, _trophyCards.Count - 1);
            var target = _trophyCards[idx].Item;
            string status;
            bool ok = target.IsEquipped
                ? ShopCosmeticApplier.UnequipForgedItemFromAccount(account.Id, target, out status)
                : ShopCosmeticApplier.ApplyForgedItemToAccount(account.Id, target, out status);

            if (ok)
            {
                ToastManager.ToastSuccess(status);
                _lastHubRenderSignature = string.Empty;
                RefreshScreen();
            }
            else if (!string.IsNullOrWhiteSpace(status))
            {
                ToastManager.ToastWarning(status);
            }
        }

        private void CycleEquippedBadge()
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null || _ownedBadges.Count == 0) return;

            int currIdx = _ownedBadges.FindIndex(b => string.Equals(b.Id, account.EquippedBadgeId, StringComparison.OrdinalIgnoreCase));
            var nextBadge = _ownedBadges[(currIdx + 1) % _ownedBadges.Count];
            AccountContainer.SetEquippedBadge(account.Id, nextBadge.Id);
            ToastManager.ToastSuccess($"Pinned badge [{nextBadge.Tag}]!");
            RefreshScreen();
        }

        private void EquipFocusedBadgeOrCycle()
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null) return;

            if (_focusedAchIndex >= 0 && _focusedAchIndex < _achCards.Count)
            {
                var focused = _achCards[_focusedAchIndex].Progress;
                if (focused.Unlocked && !string.IsNullOrWhiteSpace(focused.Definition.RewardUnlockItemId))
                {
                    var badge = AccountContainer.GetBadgeInfo(focused.Definition.RewardUnlockItemId);
                    if (badge != null)
                    {
                        AccountContainer.SetEquippedBadge(account.Id, badge.Id);
                        ToastManager.ToastSuccess($"Pinned badge [{badge.Tag}]!");
                        RefreshScreen();
                        return;
                    }
                }
            }

            if (_ownedBadges.Count == 0)
            {
                ToastManager.ToastInformation("Unlock achievements or visit Gear Shop to earn flex badges!");
                return;
            }

            CycleEquippedBadge();
        }

        private void OpenRegularGearShop()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop);
            }
        }

        private void OpenAiForgeShop()
        {
            if (MenuManager.Instance != null)
            {
                GearShopMenu.RequestOpenAiForge(fromActiveTour: false);
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop);
            }
        }

        private void CycleVocalPreset(int delta)
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null) return;

            var (curMin, curMax) = AccountContainer.GetVocalRange(account.Id);
            var next = VocalAutoFitCalculator.CyclePreset(curMin, curMax, delta);
            AccountContainer.SetVocalRange(account.Id, next.MinMidi, next.MaxMidi);
            ToastManager.ToastSuccess($"Vocal Range: {next.DisplayLabel.Replace("–", " to ")}");
            RefreshScreen();
            MaterialMotion.PulseValueText(_vocalPresetTxt);
        }

        private void StepVocalMin(int delta)
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null) return;

            var (curMin, curMax) = AccountContainer.GetVocalRange(account.Id);
            int nextMin = VocalAutoFitCalculator.StepMinMidi(curMin, curMax, delta);
            if (nextMin != curMin)
            {
                AccountContainer.SetVocalRange(account.Id, nextMin, curMax);
                RefreshScreen();
                MaterialMotion.PulseValueText(_vocalMinNoteTxt);
            }
        }

        private void StepVocalMax(int delta)
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null) return;

            var (curMin, curMax) = AccountContainer.GetVocalRange(account.Id);
            int nextMax = VocalAutoFitCalculator.StepMaxMidi(curMin, curMax, delta);
            if (nextMax != curMax)
            {
                AccountContainer.SetVocalRange(account.Id, curMin, nextMax);
                RefreshScreen();
                MaterialMotion.PulseValueText(_vocalMaxNoteTxt);
            }
        }

        private void CreateNewPlayer()
        {
            AccountDialogs.ShowCreateAccountDialog(created =>
            {
                var band = AccountContainer.GetActiveBand();
                if (band != null)
                {
                    AccountContainer.Database?.EnsureBandMember(band.Id, created.Id, "Bandmate");
                }
                CouchSessionService.SetActiveAccount(created.Id);
                _lastHubRenderSignature = string.Empty;
                RefreshScreen();
            });
        }

        private void RenameActivePlayer()
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null) return;
            AccountDialogs.ShowRenameAccountDialog(account, () =>
            {
                foreach (var prof in YARG.Player.PlayerContainer.Profiles)
                {
                    if (prof == null || prof.IsBot) continue;
                    if (AccountContainer.GetActiveAccountId(prof.Id) == account.Id && !AccountContainer.IsExplicitGuestOverride(prof.Id))
                    {
                        AccountContainer.ProjectActivePlayerOntoProfile(prof);
                    }
                }
                _lastHubRenderSignature = string.Empty;
                RefreshScreen();
            });
        }

        private void TogglePlayerLeftyFlip()
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null) return;
            bool next = !account.LeftyFlip;
            AccountContainer.UpdateAccountFeelAndPresets(account.Id, a => a.LeftyFlip = next);
            ReprojectAccountOntoActiveRigs(account.Id);
            ToastManager.ToastSuccess($"Lefty Flip -> {(next ? "On" : "Off")} for {account.DisplayName}");
            RefreshScreen();
        }

        private void StepDefaultNoteSpeed(float delta)
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null) return;
            float cur = account.DefaultNoteSpeed > 0.5f ? account.DefaultNoteSpeed : 6f;
            float next = Mathf.Clamp(Mathf.Round((cur + delta) * 2f) * 0.5f, 1f, 15f);
            AccountContainer.UpdateAccountFeelAndPresets(account.Id, a => a.DefaultNoteSpeed = next);
            ReprojectAccountOntoActiveRigs(account.Id);
            RefreshScreen();
            MaterialMotion.PulseValueText(_defaultSpeedValTxt);
        }

        private static void ReprojectAccountOntoActiveRigs(Guid accountId)
        {
            foreach (var prof in YARG.Player.PlayerContainer.Profiles)
            {
                if (prof == null || prof.IsBot) continue;
                if (AccountContainer.GetActiveAccountId(prof.Id) == accountId && !AccountContainer.IsExplicitGuestOverride(prof.Id))
                {
                    AccountContainer.ProjectActivePlayerOntoProfile(prof);
                }
            }
            YARG.Player.PlayerContainer.SaveProfiles();
        }
    }
}
