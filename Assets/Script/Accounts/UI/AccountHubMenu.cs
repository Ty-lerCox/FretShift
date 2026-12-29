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
    /// 10-Foot Guitar Material Screen 04 ("Account, Achievements, Badges &amp; Wallet Hub"):
    /// Full-screen couch-friendly hub with live [YELLOW] Seated Player Switcher, Split Career bars,
    /// Wallet &amp; Forge Tokens cluster, [BLUE] Mastery Track filter bar, Equipped Badge Nameplate + Grid,
    /// Recent Wallet Ledger (with [ORANGE] Full Ledger view), and 1D-navigable Achievements Grid.
    /// </summary>
    public sealed class AccountHubMenu : MaterialScreenBase
    {
        private const string TrophyWallTrackId = "trophy_wall";

        private sealed class MountedAchCard
        {
            public AchievementProgress Progress = null!;
            public RectTransform Root = null!;
            public CanvasGroup Group = null!;
            public Image Bg = null!;
            public Image LeftBar = null!;
            public GameObject FocusHalo = null!;
        }

        private sealed class MountedTrophyCard
        {
            public ForgedItemRecord Item = null!;
            public RectTransform Root = null!;
            public CanvasGroup Group = null!;
            public Image Bg = null!;
            public Image LeftBar = null!;
            public GameObject FocusHalo = null!;
        }

        private readonly List<string> _trackIds = new();
        private readonly List<MountedAchCard> _achCards = new();
        private readonly List<MountedTrophyCard> _trophyCards = new();
        private List<AccountBadgeInfo> _ownedBadges = new();
        private List<ForgedItemRecord> _forgedItems = new();

        private MaterialScreenShell _shell = null!;
        private SeatedPlayerSwitcher _playerSwitcher = null!;
        private PivotPillRail _trackRail = null!;

        // Hero Bar elements (updated in-place)
        private TextMeshProUGUI _avatarTxt = null!;
        private TextMeshProUGUI _acctNameTxt = null!;
        private BadgePill _acctBadgePill = null!;
        private TextMeshProUGUI _acctSubTxt = null!;
        private TextMeshProUGUI _arenaRankTxt = null!;
        private TextMeshProUGUI _arenaTitleTxt = null!;
        private TextMeshProUGUI _arenaPctTxt = null!;
        private ProgressBar _arenaBar = null!;
        private TextMeshProUGUI _sessionRankTxt = null!;
        private TextMeshProUGUI _sessionTitleTxt = null!;
        private TextMeshProUGUI _sessionPctTxt = null!;
        private ProgressBar _sessionBar = null!;
        private TextMeshProUGUI _walletValTxt = null!;
        private TextMeshProUGUI _forgeValTxt = null!;

        // Left Column elements
        private TextMeshProUGUI _badgeCountTxt = null!;
        private TextMeshProUGUI _nameplateRingTxt = null!;
        private RawImage _nameplatePinImg = null!;
        private TextMeshProUGUI _nameplateNameTxt = null!;
        private BadgePill _nameplateBadgePill = null!;
        private TextMeshProUGUI _nameplateSubTxt = null!;
        private RectTransform _badgeGridHost = null!;
        private TextMeshProUGUI _vocalPresetTxt = null!;
        private TextMeshProUGUI _vocalMinNoteTxt = null!;
        private TextMeshProUGUI _vocalMaxNoteTxt = null!;
        private RectTransform _recentLedgerHost = null!;

        // Right Column: Achievements Grid, Trophy Wall, OR Full Ledger Drawer
        private RectTransform _achPaneHost = null!;
        private TextMeshProUGUI _achSummaryTxt = null!;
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
                TopBarHeight = 42f,
                SubBarHeight = 78f,
                ShowSubBar = true,
                FooterHeight = 52f,
                HorizontalPadding = 32f,
                CyanGlowAlpha = 0.10f,
                GoldGlowAlpha = 0.04f,
            });
            _shell.Mount(host);

            // 1. Top 42px Seated Player Switcher ([YELLOW] cycles seats)
            var couchBg = _shell.TopBarSlot.gameObject.AddComponent<Image>();
            couchBg.color = MaterialTokens.Hex("#070B14", 0.92f);
            couchBg.raycastTarget = false;

            _playerSwitcher = new SeatedPlayerSwitcher(padX: 32);
            _playerSwitcher.Mount(_shell.TopBarSlot);
            _playerSwitcher.AccountSelected += id =>
            {
                CouchSessionService.SetActiveAccount(id);
                _focusedAchIndex = 0;
                RefreshScreen();
            };

            // 2. 78px Account Hero Bar inside SubBarSlot
            MountHeroBar(_shell.SubBarSlot);

            // 3. BodySlot = [44px Mastery Pivot Bar] + [Main 2-Column Hub]
            var bodyRoot = _shell.BodySlot;
            MaterialLayout.AddVLayout(bodyRoot, spacing: 0f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var pivotWrap = MaterialLayout.CreatePanel(bodyRoot, "MasteryPivotWrap", MaterialTokens.Hex("#11192B", 0.58f), radius: 0);
            MaterialLayout.SetLayout(pivotWrap, height: 44f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(pivotWrap, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            _trackRail = new PivotPillRail(padX: 32);
            _trackRail.Mount(pivotWrap);
            _trackRail.TabSelected += OnTrackSelected;

            var hubBody = MaterialLayout.CreateChild(bodyRoot, "HubBody");
            MaterialLayout.SetLayout(hubBody, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(hubBody, spacing: 20f, padding: new RectOffset(32, 32, 12, 12), align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            MountLeftColumn(hubBody);
            MountRightPane(hubBody);
        }

        private void MountHeroBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreatePanel(parent, "AccountHeroBar", MaterialTokens.Hex("#0B101B", 0.84f), radius: 0);
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 18f, padding: new RectOffset(32, 32, 0, 0), align: TextAnchor.MiddleLeft);

            // Left: Avatar + Identity
            var idBlock = MaterialLayout.CreateChild(bar, "AccountIdentity");
            MaterialLayout.SetLayout(idBlock, flexW: 1f, flexH: 0f, minW: 260f);
            MaterialLayout.AddHLayout(idBlock, spacing: 14f, align: TextAnchor.MiddleLeft);

            var avatar = MaterialLayout.CreatePanel(idBlock, "Avatar", MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.22f), radius: 13);
            MaterialLayout.SetLayout(avatar, width: 50f, height: 50f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(avatar, align: TextAnchor.MiddleCenter);
            _avatarTxt = MaterialLayout.CreateText(avatar, "PL", 24f, MaterialTokens.EmeraldMint, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_avatarTxt, height: 32f, flexW: 0f, flexH: 0f);

            var idCol = MaterialLayout.CreateChild(idBlock, "IdText");
            MaterialLayout.SetLayout(idCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(idCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var topLine = MaterialLayout.CreateChild(idCol, "TopLine");
            MaterialLayout.SetLayout(topLine, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topLine, spacing: 10f, align: TextAnchor.MiddleLeft);

            _acctNameTxt = MaterialLayout.CreateText(topLine, "PLAYER", 32f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_acctNameTxt, height: MaterialLayout.SafeLineHeight(32f), flexW: 0f, flexH: 0f);

            _acctBadgePill = new BadgePill(fontSize: MaterialTokens.TypeFloor, padX: 10, padY: 3, radius: 7);
            _acctBadgePill.Mount(topLine);

            _acctSubTxt = MaterialLayout.CreateText(idCol, string.Empty, 14f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(_acctSubTxt, height: 20f, flexW: 1f, flexH: 0f);

            // Center: Split Career Progress Boxes (Arena Tour + Session Pro)
            MountCompactTrackBox(bar, "ARENA TOUR", MaterialTokens.Cyan, out _arenaRankTxt, out _arenaTitleTxt, out _arenaPctTxt, out _arenaBar);
            MountCompactTrackBox(bar, "SESSION PRO", MaterialTokens.EmeraldMint, out _sessionRankTxt, out _sessionTitleTxt, out _sessionPctTxt, out _sessionBar);

            // Right: Wallet + Forge Tokens
            var walletCol = MountWalletStat(bar, "WALLET", MaterialTokens.Emerald, out _walletValTxt);
            MaterialLayout.MakeInteractive(walletCol, ToggleFullLedger);

            var forgeCol = MountWalletStat(bar, "FORGE TOKENS", MaterialTokens.Gold, out _forgeValTxt);
            MaterialLayout.MakeInteractive(forgeCol, OpenGearShop);
        }

        private static void MountCompactTrackBox(
            RectTransform parent,
            string trackLabel,
            Color accent,
            out TextMeshProUGUI rankTxt,
            out TextMeshProUGUI titleTxt,
            out TextMeshProUGUI pctTxt,
            out ProgressBar bar)
        {
            var box = MaterialLayout.CreatePanel(parent, $"TrackBox_{trackLabel}", MaterialTokens.BgTonal, radius: 12);
            MaterialLayout.SetLayout(box, width: 256f, height: 60f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(box, spacing: 2f, padding: new RectOffset(14, 14, 7, 8), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var head = MaterialLayout.CreateChild(box, "Head");
            MaterialLayout.SetLayout(head, height: 15f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(head, align: TextAnchor.MiddleLeft);

            var k = MaterialLayout.CreateText(head, trackLabel, 11.5f, accent, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(k, height: 15f, flexW: 1f, flexH: 0f);

            rankTxt = MaterialLayout.CreateText(head, "RANK 1", 11.5f, MaterialTokens.TextSecondary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(rankTxt, height: 15f, flexW: 0f, flexH: 0f);

            var mid = MaterialLayout.CreateChild(box, "Mid");
            MaterialLayout.SetLayout(mid, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(mid, align: TextAnchor.MiddleLeft);

            titleTxt = MaterialLayout.CreateText(mid, "OPEN MIC ACT", 17.5f, MaterialTokens.TextPrimary, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(titleTxt, height: 22f, flexW: 1f, flexH: 0f);

            pctTxt = MaterialLayout.CreateText(mid, "0%", 13f, MaterialTokens.TextSecondary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(pctTxt, height: 18f, flexW: 0f, flexH: 0f);

            bar = new ProgressBar(barHeight: 6f, showCaptionRow: false);
            bar.Mount(box);
        }

        private static RectTransform MountWalletStat(RectTransform parent, string label, Color valueColor, out TextMeshProUGUI valueTxt)
        {
            var col = MaterialLayout.CreateChild(parent, $"WalletStat_{label}");
            MaterialLayout.SetLayout(col, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(col, spacing: 1f, padding: new RectOffset(6, 6, 4, 4), align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

            var k = MaterialLayout.CreateText(col, label, 12f, MaterialTokens.TextMuted, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(k, height: 16f, flexW: 0f, flexH: 0f);

            valueTxt = MaterialLayout.CreateText(col, "$0", 23f, valueColor, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(valueTxt, height: MaterialLayout.SafeLineHeight(23f), flexW: 0f, flexH: 0f);
            return col;
        }

        private void MountLeftColumn(RectTransform parent)
        {
            var left = MaterialLayout.CreateChild(parent, "LeftColumn");
            MaterialLayout.SetLayout(left, width: 436f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(left, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Top Card: Equipped Badge + Nameplate + 6-Slot Badge Selector Grid
            var badgeCard = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 16, padding: new RectOffset(16, 16, 13, 14), spacing: 9f);
            badgeCard.Mount(left);
            MaterialLayout.SetLayout(badgeCard.Root, flexW: 1f, flexH: 0f);

            var bHead = MaterialLayout.CreateChild(badgeCard.Root, "BadgeHead");
            MaterialLayout.SetLayout(bHead, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(bHead, align: TextAnchor.MiddleLeft);

            var bTitle = MaterialLayout.CreateText(bHead, "EQUIPPED BADGE", 13f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true, allowOverflow: true);
            bTitle.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(bTitle, height: 18f, flexW: 1f, flexH: 0f);

            _badgeCountTxt = MaterialLayout.CreateText(bHead, "0 / 0 OWNED", 13f, MaterialTokens.TextMuted, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_badgeCountTxt, height: 18f, flexW: 0f, flexH: 0f);

            // Live Nameplate Preview Well
            var nameplate = MaterialLayout.CreatePanel(badgeCard.Root, "NameplatePreview", MaterialTokens.BgCanvas, radius: 11);
            MaterialLayout.SetLayout(nameplate, height: 58f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(nameplate, spacing: 12f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);

            var ring = MaterialLayout.CreatePanel(nameplate, "RingBadge", MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.16f), radius: 18, borderColor: MaterialTokens.EmeraldMint, borderThickness: 2);
            MaterialLayout.SetLayout(ring, width: 36f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(ring, align: TextAnchor.MiddleCenter);
            _nameplateRingTxt = MaterialLayout.CreateText(ring, "FS", 13f, MaterialTokens.EmeraldMint, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_nameplateRingTxt, height: 18f, flexW: 0f, flexH: 0f);

            var pinGo = MaterialLayout.CreateChild(ring, "BadgePinOverlay");
            pinGo.anchorMin = Vector2.zero;
            pinGo.anchorMax = Vector2.one;
            pinGo.offsetMin = new Vector2(2f, 2f);
            pinGo.offsetMax = new Vector2(-2f, -2f);
            MaterialLayout.SetLayout(pinGo, ignoreLayout: true);
            _nameplatePinImg = pinGo.gameObject.AddComponent<RawImage>();
            _nameplatePinImg.raycastTarget = false;
            _nameplatePinImg.gameObject.SetActive(false);

            var npCol = MaterialLayout.CreateChild(nameplate, "NpText");
            MaterialLayout.SetLayout(npCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(npCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var npTop = MaterialLayout.CreateChild(npCol, "NpTop");
            MaterialLayout.SetLayout(npTop, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(npTop, spacing: 8f, align: TextAnchor.MiddleLeft);

            _nameplateNameTxt = MaterialLayout.CreateText(npTop, "Player", 18f, MaterialTokens.TextBright, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_nameplateNameTxt, height: 24f, flexW: 0f, flexH: 0f);

            _nameplateBadgePill = new BadgePill(fontSize: 12.5f, padX: 8, padY: 2, radius: 6);
            _nameplateBadgePill.Mount(npTop);

            _nameplateSubTxt = MaterialLayout.CreateText(npCol, "LIVE SCORECARD & HIGHWAY NAMEPLATE", 12.5f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true);
            MaterialLayout.SetLayout(_nameplateSubTxt, height: 16f, flexW: 1f, flexH: 0f);

            _badgeGridHost = MaterialLayout.CreateChild(badgeCard.Root, "BadgeGrid");
            MaterialLayout.SetLayout(_badgeGridHost, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_badgeGridHost, spacing: 7f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Middle Card: My Vocal Range (Named Presets + Direct -/+ Semitone Tuning)
            MountVocalRangeCard(left);

            // Bottom Card: Recent Wallet Ledger (flexH = 1)
            var ledgerCard = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 16, padding: new RectOffset(16, 16, 13, 13), spacing: 8f);
            ledgerCard.Mount(left);
            MaterialLayout.SetLayout(ledgerCard.Root, flexW: 1f, flexH: 1f, minH: 0f);

            var lHead = MaterialLayout.CreateChild(ledgerCard.Root, "LedgerHead");
            MaterialLayout.SetLayout(lHead, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(lHead, align: TextAnchor.MiddleLeft);

            var lTitle = MaterialLayout.CreateText(lHead, "RECENT WALLET LEDGER", 13f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            lTitle.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(lTitle, height: 18f, flexW: 1f, flexH: 0f);

            var lAction = MaterialLayout.CreateText(lHead, "[ORANGE] FULL", 13f, MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(lAction, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(lHead, ToggleFullLedger);

            _recentLedgerHost = MaterialLayout.CreateChild(ledgerCard.Root, "RecentLedgerRows");
            MaterialLayout.SetLayout(_recentLedgerHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_recentLedgerHost, spacing: 7f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
        }

        private void MountVocalRangeCard(RectTransform parent)
        {
            var vocalCard = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 16, padding: new RectOffset(16, 16, 11, 11), spacing: 7f);
            vocalCard.Mount(parent);
            MaterialLayout.SetLayout(vocalCard.Root, flexW: 1f, flexH: 0f);

            var vHead = MaterialLayout.CreateChild(vocalCard.Root, "VocalHead");
            MaterialLayout.SetLayout(vHead, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(vHead, spacing: 8f, align: TextAnchor.MiddleLeft);

            var vTitle = MaterialLayout.CreateText(vHead, "MY VOCAL RANGE", 13f, MaterialTokens.Sky, FontWeight.Bold, uppercase: true, allowOverflow: true);
            vTitle.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(vTitle, height: 18f, flexW: 1f, flexH: 0f);

            var presetBtn = MaterialLayout.CreatePanel(
                vHead,
                "VocalPresetBtn",
                MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.16f),
                radius: 8,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.38f),
                borderThickness: 1,
                raycastTarget: true);
            MaterialLayout.SetLayout(presetBtn, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(presetBtn, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            _vocalPresetTxt = MaterialLayout.CreateText(presetBtn, "BARITENOR C3–D4 ▾", 12f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_vocalPresetTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(presetBtn, () => CycleVocalPreset(1));

            var tuneRow = MaterialLayout.CreatePanel(vocalCard.Root, "VocalTuneRow", MaterialTokens.BgCanvas, radius: 10);
            MaterialLayout.SetLayout(tuneRow, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tuneRow, spacing: 8f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);

            var lowLbl = MaterialLayout.CreateText(tuneRow, "LOW", 11.5f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(lowLbl, height: 16f, flexW: 0f, flexH: 0f);

            MountMiniNoteStepper(tuneRow, "Min", () => StepVocalMin(-1), () => StepVocalMin(1), out _vocalMinNoteTxt);

            MaterialLayout.CreateSpacer(tuneRow, flexW: true);

            var dashTxt = MaterialLayout.CreateText(tuneRow, "—", 15f, MaterialTokens.TextMuted, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(dashTxt, height: 20f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(tuneRow, flexW: true);

            var highLbl = MaterialLayout.CreateText(tuneRow, "HIGH", 11.5f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(highLbl, height: 16f, flexW: 0f, flexH: 0f);

            MountMiniNoteStepper(tuneRow, "Max", () => StepVocalMax(-1), () => StepVocalMax(1), out _vocalMaxNoteTxt);
        }

        private static void MountMiniNoteStepper(
            RectTransform parent,
            string id,
            Action onMinus,
            Action onPlus,
            out TextMeshProUGUI valueTxt)
        {
            var minus = MaterialLayout.CreatePanel(parent, $"Vocal{id}Minus", MaterialTokens.BgElevated, radius: 7, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.35f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(minus, width: 28f, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(minus, align: TextAnchor.MiddleCenter);
            var mTxt = MaterialLayout.CreateText(minus, "-", 18f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(mTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(minus, onMinus);

            valueTxt = MaterialLayout.CreateText(parent, "C3", 16.5f, MaterialTokens.TextBright, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(valueTxt, width: 42f, height: 24f, flexW: 0f, flexH: 0f);

            var plus = MaterialLayout.CreatePanel(parent, $"Vocal{id}Plus", MaterialTokens.BgElevated, radius: 7, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.35f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(plus, width: 28f, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plus, align: TextAnchor.MiddleCenter);
            var pTxt = MaterialLayout.CreateText(plus, "+", 18f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(pTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(plus, onPlus);
        }

        private void MountRightPane(RectTransform parent)
        {
            var rightStage = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 16, padding: new RectOffset(18, 18, 14, 14), spacing: 10f);
            rightStage.Mount(parent);
            MaterialLayout.SetLayout(rightStage.Root, flexW: 1f, flexH: 1f, minW: 480f, minH: 0f);

            // A. Achievements Grid Pane
            _achPaneHost = MaterialLayout.CreateChild(rightStage.Root, "AchievementsPane");
            MaterialLayout.SetLayout(_achPaneHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_achPaneHost, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var sumRow = MaterialLayout.CreateChild(_achPaneHost, "SummaryRow");
            MaterialLayout.SetLayout(sumRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(sumRow, spacing: 12f, padding: new RectOffset(4, 4, 0, 0), align: TextAnchor.MiddleLeft);

            _achSummaryTxt = MaterialLayout.CreateText(sumRow, string.Empty, 15f, MaterialTokens.TextSecondary, FontWeight.Medium);
            MaterialLayout.SetLayout(_achSummaryTxt, height: 22f, flexW: 1f, flexH: 0f);

            var strumLbl = MaterialLayout.CreateText(sumRow, "1D STRUM LIST", 13f, MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            strumLbl.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(strumLbl, height: 20f, flexW: 0f, flexH: 0f);

            _achScroll = MaterialLayout.CreateVerticalScrollView(_achPaneHost, "AchScroll", spacing: 11f, padding: new RectOffset(2, 6, 2, 6));

            // A2. Milestone 6 Trophy Wall (1-of-1 AI-Forged Signature Gear)
            _trophyPaneHost = MaterialLayout.CreateChild(rightStage.Root, "TrophyWallPane");
            MaterialLayout.SetLayout(_trophyPaneHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_trophyPaneHost, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _trophyPaneHost.gameObject.SetActive(false);

            var trRow = MaterialLayout.CreateChild(_trophyPaneHost, "TrophySummaryRow");
            MaterialLayout.SetLayout(trRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(trRow, spacing: 12f, padding: new RectOffset(4, 4, 0, 0), align: TextAnchor.MiddleLeft);

            _trophySummaryTxt = MaterialLayout.CreateText(trRow, string.Empty, 14.5f, MaterialTokens.TextSecondary, FontWeight.Medium);
            MaterialLayout.SetLayout(_trophySummaryTxt, height: 22f, flexW: 1f, flexH: 0f);

            var trCue = MaterialLayout.CreateText(trRow, "[GREEN] EQUIP / UNEQUIP · TOUR-ONLY PERKS", 13f, MaterialTokens.Gold, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            trCue.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(trCue, height: 20f, flexW: 0f, flexH: 0f);

            _trophyScroll = MaterialLayout.CreateVerticalScrollView(_trophyPaneHost, "TrophyWallScroll", spacing: 12f, padding: new RectOffset(2, 6, 2, 6));

            // B. Full Wallet Ledger View (toggled via Orange)
            _fullLedgerHost = MaterialLayout.CreateChild(rightStage.Root, "FullLedgerHost");
            MaterialLayout.SetLayout(_fullLedgerHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_fullLedgerHost, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _fullLedgerHost.gameObject.SetActive(false);

            var flTop = MaterialLayout.CreateChild(_fullLedgerHost, "FullLedgerTop");
            MaterialLayout.SetLayout(flTop, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(flTop, spacing: 12f, align: TextAnchor.MiddleLeft);

            _fullLedgerTitle = MaterialLayout.CreateText(flTop, "FULL WALLET LEDGER", 26f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_fullLedgerTitle, height: MaterialLayout.SafeLineHeight(26f), flexW: 1f, flexH: 0f);

            var closeFlBtn = new FretActionButton(height: 36f, fontSize: 15f, padX: 16);
            closeFlBtn.Mount(flTop);
            closeFlBtn.Bind(new FretActionButtonProps("ACHIEVEMENTS", FretButtonVariant.SecondaryTonal, MaterialTokens.Crimson, ToggleFullLedger));

            _fullLedgerScroll = MaterialLayout.CreateVerticalScrollView(_fullLedgerHost, "FullLedgerScroll", spacing: 8f, padding: new RectOffset(2, 6, 2, 6));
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

            _playerSwitcher.Bind(new SeatedPlayerSwitcherProps
            {
                Accounts = seats,
                ActiveAccountId = account?.Id ?? Guid.Empty,
                RightHintText = "OPENS TO ACTIVE PLAYER · [YELLOW] CYCLES SEATS",
            });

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
            int linkedProfiles = AccountContainer.GetLinkedProfileCount(account.Id);
            var allProgress = AccountContainer.GetAchievementProgress(account.Id);
            var tracks = AccountContainer.GetTrackSummaries(account.Id);

            // 1. Hero Bar
            _avatarTxt.text = MaterialTokens.BuildMonogram(account.DisplayName);
            _acctNameTxt.text = account.DisplayName;
            if (equippedBadge != null)
            {
                _acctBadgePill.SetVisible(true);
                Color bCol = MaterialTokens.Hex(equippedBadge.ColorHex);
                _acctBadgePill.Bind(new BadgePillProps(equippedBadge.Tag, MaterialTokens.WithAlpha(bCol, 0.20f), bCol));
            }
            else
            {
                _acctBadgePill.SetVisible(false);
            }

            string profileWord = linkedProfiles == 1 ? "1 Linked Profile" : $"{linkedProfiles} Linked Profiles";
            _acctSubTxt.text = $"{profileWord} {dot} Lifetime ${stats.LifetimeCurrencyEarned:N0}";

            var arena = SplitCareerCalculator.GetArenaRank(stats.PersonalArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(stats.PersonalSessionProXp);

            float arenaRatio = arena.IsMaxRank ? 1f : Mathf.Clamp01((float) (arena.CurrentXp - arena.RankFloorXp) / Math.Max(1L, arena.NextRankXp - arena.RankFloorXp));
            float sessionRatio = session.IsMaxRank ? 1f : Mathf.Clamp01((float) (session.CurrentXp - session.RankFloorXp) / Math.Max(1L, session.NextRankXp - session.RankFloorXp));

            _arenaRankTxt.text = $"RANK {arena.Rank}";
            _arenaTitleTxt.text = arena.Title;
            _arenaPctTxt.text = $"{Mathf.RoundToInt(arenaRatio * 100f)}%";
            _arenaBar.Bind(new ProgressBarProps(arenaRatio, fillLeft: MaterialTokens.CyanDeep, fillRight: MaterialTokens.Cyan));

            _sessionRankTxt.text = $"RANK {session.Rank}";
            _sessionTitleTxt.text = session.Title;
            _sessionPctTxt.text = $"{Mathf.RoundToInt(sessionRatio * 100f)}%";
            _sessionBar.Bind(new ProgressBarProps(sessionRatio, fillLeft: MaterialTokens.Hex("#059669"), fillRight: MaterialTokens.EmeraldMint));

            _walletValTxt.text = $"${account.CurrencyBalance:N0}";
            _forgeValTxt.text = $"{account.ForgeTokens} FT";

            // 2. Mastery Track + Milestone 6 Trophy Wall Pivot Bar ([BLUE])
            int unlockedTotal = allProgress.Count(p => p.Unlocked);
            _trackIds.Clear();
            var pivotItems = new List<PivotPillItem>
            {
                new("all", $"All ({unlockedTotal} / {allProgress.Count})"),
                new(
                    TrophyWallTrackId,
                    $"{MaterialTokens.StarGlyph()} Trophy Wall ({_forgedItems.Count})",
                    null,
                    _forgedItems.Count > 0 ? MaterialTokens.Gold : (Color?) null),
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
                RightHintText = IsShowingTrophyWall
                    ? $"1-OF-1 SIGNATURE GEAR {dot} 0% QUICKPLAY EFFECT"
                    : $"{allProgress.Count} ACHIEVEMENTS {dot} NO PAYWALL",
            });

            // 3. Left Column: Nameplate, Vocal Range, Badge Grid & Recent Ledger
            var (vMin, vMax) = AccountContainer.GetVocalRange(account.Id);
            _vocalPresetTxt.text = $"{VocalAutoFitCalculator.FormatShortPresetOrCustom(vMin, vMax).ToUpperInvariant()} ▾";
            _vocalMinNoteTxt.text = VocalAutoFitCalculator.FormatMidiNote(vMin);
            _vocalMaxNoteTxt.text = VocalAutoFitCalculator.FormatMidiNote(vMax);

            _badgeCountTxt.text = $"{_ownedBadges.Count} / {allBadges.Count} OWNED";
            _nameplateNameTxt.text = account.DisplayName;
            if (equippedBadge != null)
            {
                _nameplateBadgePill.SetVisible(true);
                Color bCol = MaterialTokens.Hex(equippedBadge.ColorHex);
                _nameplateBadgePill.Bind(new BadgePillProps(equippedBadge.Tag, MaterialTokens.WithAlpha(bCol, 0.20f), bCol));

                var pinTex = YARG.Tour.UI.ShopArtCache.GetTexture(equippedBadge.IconPath);
                if (pinTex != null)
                {
                    _nameplatePinImg.texture = pinTex;
                    _nameplatePinImg.gameObject.SetActive(true);
                    _nameplateRingTxt.gameObject.SetActive(false);
                }
                else
                {
                    _nameplatePinImg.gameObject.SetActive(false);
                    _nameplateRingTxt.gameObject.SetActive(true);
                }
            }
            else
            {
                _nameplateBadgePill.SetVisible(false);
                _nameplatePinImg.gameObject.SetActive(false);
                _nameplateRingTxt.gameObject.SetActive(true);
            }

            // Skip rebuilding cards + badge tiles + ledger rows on warm re-open when unchanged (SPA <15ms!)
            string forgedSig = string.Join(",", _forgedItems.Select(f => $"{f.Id:N}:{(f.IsEquipped ? 1 : 0)}"));
            string sig = $"{account.Id}|{account.CurrencyBalance}|{account.ForgeTokens}|{stats.PersonalArenaXp}|{stats.PersonalSessionProXp}|{stats.TotalSongsCompleted}|{equippedBadge?.Id}|{_ownedBadges.Count}|{unlockedTotal}|{_activeTrackId}|{_showingFullLedger}|{forgedSig}";
            bool dataChanged = !string.Equals(sig, _lastHubRenderSignature, StringComparison.Ordinal);
            _lastHubRenderSignature = sig;

            if (dataChanged)
            {
                BindBadgeGrid(account, equippedBadge, allBadges);
                BindRecentLedger(account);

                // 4. Right Column: Full Ledger OR Trophy Wall OR Achievements Grid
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
                    BindAchievementsGrid(account, stats, allProgress, dot);
                }
            }

            BindFooter();
        }

        private void BindBadgeGrid(PlayerAccountRecord account, AccountBadgeInfo? equippedBadge, IReadOnlyList<AccountBadgeInfo> allBadges)
        {
            _badgeGridHost.DestroyChildren();

            var ownedIds = new HashSet<string>(_ownedBadges.Select(b => b.Id), StringComparer.OrdinalIgnoreCase);
            var displayBadges = _ownedBadges
                .Concat(allBadges.Where(b => !ownedIds.Contains(b.Id)))
                .Take(6)
                .ToList();

            RectTransform? rowRt = null;
            for (int i = 0; i < displayBadges.Count; i++)
            {
                if (i % 2 == 0)
                {
                    rowRt = MaterialLayout.CreateChild(_badgeGridHost, $"BadgeRow_{i / 2}");
                    MaterialLayout.SetLayout(rowRt, height: 38f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(rowRt, spacing: 7f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
                }

                var badge = displayBadges[i];
                bool owned = ownedIds.Contains(badge.Id);
                bool eq = equippedBadge != null && string.Equals(equippedBadge.Id, badge.Id, StringComparison.OrdinalIgnoreCase);
                Color tagCol = MaterialTokens.Hex(badge.ColorHex);

                var slot = MaterialLayout.CreatePanel(
                    rowRt!,
                    $"Badge_{badge.Id}",
                    eq ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.16f) : new Color(1f, 1f, 1f, 0.045f),
                    radius: 9,
                    borderColor: eq ? MaterialTokens.Cyan : null,
                    borderThickness: eq ? 2 : 0,
                    raycastTarget: owned);
                MaterialLayout.SetLayout(slot, width: 100f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(slot, spacing: 6f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleLeft);

                var cg = slot.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = owned ? 1f : 0.45f;

                var tagTxt = MaterialLayout.CreateText(slot, $"[{badge.Tag}]", 12.5f, tagCol, FontWeight.Bold);
                MaterialLayout.SetLayout(tagTxt, height: 18f, flexW: 1f, flexH: 0f);

                if (eq)
                {
                    var onTxt = MaterialLayout.CreateText(slot, "ON", 12f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                    MaterialLayout.SetLayout(onTxt, height: 18f, flexW: 0f, flexH: 0f);
                }

                if (owned)
                {
                    string capturedBadgeId = badge.Id;
                    string capturedTag = badge.Tag;
                    Guid accId = account.Id;
                    MaterialLayout.MakeInteractive(slot, () =>
                    {
                        AccountContainer.SetEquippedBadge(accId, eq ? null : capturedBadgeId);
                        ToastManager.ToastSuccess(eq ? "Unequipped flex badge." : $"Equipped [{capturedTag}]!");
                        RefreshScreen();
                    });
                }
            }

            if (displayBadges.Count % 2 == 1 && rowRt != null)
            {
                var filler = MaterialLayout.CreateChild(rowRt, "BadgeFiller");
                MaterialLayout.SetLayout(filler, width: 100f, flexW: 1f, flexH: 1f);
            }
        }

        private void BindRecentLedger(PlayerAccountRecord account)
        {
            _recentLedgerHost.DestroyChildren();
            var entries = AccountContainer.GetRecentLedger(account.Id, limit: 3);

            if (entries.Count == 0)
            {
                var empty = MaterialLayout.CreatePanel(_recentLedgerHost, "EmptyLedger", MaterialTokens.BgWell, radius: 9);
                MaterialLayout.SetLayout(empty, height: 42f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(empty, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);
                MaterialLayout.CreateText(empty, "Complete a song or gig to start earning Cash!", 13.5f, MaterialTokens.TextSecondary, FontWeight.Regular);
                return;
            }

            foreach (var rec in entries)
            {
                MountLedgerRow(_recentLedgerHost, rec, height: 38f);
            }
        }

        private void BindFullLedger(PlayerAccountRecord account)
        {
            var entries = AccountContainer.GetRecentLedger(account.Id, limit: 40);
            _fullLedgerTitle.text = $"{account.DisplayName} · WALLET LEDGER ({entries.Count})";
            _fullLedgerScroll.content.DestroyChildren();

            if (entries.Count == 0)
            {
                var empty = MaterialLayout.CreatePanel(_fullLedgerScroll.content, "EmptyFullLedger", MaterialTokens.BgWell, radius: 11);
                MaterialLayout.SetLayout(empty, height: 64f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(empty, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateText(empty, "No wallet transactions recorded yet.", 15f, MaterialTokens.TextSecondary, FontWeight.Medium, TextAlignmentOptions.Center);
                return;
            }

            foreach (var rec in entries)
            {
                MountLedgerRow(_fullLedgerScroll.content, rec, height: 46f, showTimestamp: true);
            }
        }

        private static void MountLedgerRow(RectTransform parent, CurrencyLedgerRecord rec, float height, bool showTimestamp = false)
        {
            var row = MaterialLayout.CreatePanel(parent, $"Ledger_{rec.Id}", MaterialTokens.BgWell, radius: 9);
            MaterialLayout.SetLayout(row, height: height, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 10f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);

            bool positive = rec.Delta >= 0;
            Color deltaCol = !positive
                ? MaterialTokens.CrimsonSoft
                : string.Equals(rec.Source, "Achievement", StringComparison.OrdinalIgnoreCase)
                    ? MaterialTokens.Gold
                    : MaterialTokens.Emerald;
            string deltaStr = positive ? $"+${rec.Delta:N0}" : $"-${Math.Abs(rec.Delta):N0}";

            var dTxt = MaterialLayout.CreateText(row, deltaStr, 13.5f, deltaCol, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(dTxt, width: 68f, height: 20f, flexW: 0f, flexH: 0f);

            var descTxt = MaterialLayout.CreateText(row, rec.Description, 13.5f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(descTxt, height: 20f, flexW: 1f, flexH: 0f);

            if (showTimestamp)
            {
                var ts = MaterialLayout.CreateText(row, rec.Timestamp.ToLocalTime().ToString("MMM d HH:mm"), 13f, MaterialTokens.TextMuted, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(ts, height: 20f, flexW: 0f, flexH: 0f);
            }

            var balTxt = MaterialLayout.CreateText(row, $"${rec.BalanceAfter:N0}", 13.5f, MaterialTokens.TextLight, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(balTxt, height: 20f, flexW: 0f, flexH: 0f);
        }

        private void BindAchievementsGrid(PlayerAccountRecord account, AccountAggregateStats stats, List<AchievementProgress> allProgress, string dot)
        {
            string star = MaterialTokens.StarGlyph();
            _achSummaryTxt.text =
                $"<color=#FFFFFF><b>{stats.TotalSongsCompleted:N0}</b></color> Songs  {dot}  " +
                $"<color=#FFFFFF><b>{stats.TotalBestStars:N0}{star}</b></color> Best Stars  {dot}  " +
                $"<color=#FFFFFF><b>{stats.TotalGoldStarSongs:N0}</b></color> Gold  {dot}  " +
                $"<color=#FFFFFF><b>{stats.TotalFcSongs:N0}</b></color> Full Combos";

            var filtered = string.Equals(_activeTrackId, "all", StringComparison.OrdinalIgnoreCase)
                ? allProgress
                : allProgress.Where(p => string.Equals(
                    AchievementEngine.ResolveMasteryTrack(p.Definition),
                    _activeTrackId,
                    StringComparison.OrdinalIgnoreCase)).ToList();

            // Show unlocked first, then highest completion progress
            filtered = filtered
                .OrderByDescending(p => p.Unlocked)
                .ThenByDescending(p => p.TargetValue > 0 ? (double) p.CurrentValue / p.TargetValue : 0.0)
                .ThenBy(p => p.Definition.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            _achScroll.content.DestroyChildren();
            _achCards.Clear();

            RectTransform? rowRt = null;
            for (int i = 0; i < filtered.Count; i++)
            {
                if (i % 2 == 0)
                {
                    rowRt = MaterialLayout.CreateChild(_achScroll.content, $"AchRow_{i / 2}");
                    MaterialLayout.SetLayout(rowRt, height: 146f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(rowRt, spacing: 11f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);
                }

                var card = MountAchievementCard(rowRt!, filtered[i], i);
                _achCards.Add(card);
            }

            if (filtered.Count % 2 == 1 && rowRt != null)
            {
                var filler = MaterialLayout.CreateChild(rowRt, "AchFiller");
                MaterialLayout.SetLayout(filler, width: 100f, flexW: 1f, flexH: 1f);
            }

            _focusedAchIndex = _achCards.Count > 0 ? Mathf.Clamp(_focusedAchIndex, 0, _achCards.Count - 1) : 0;
            ApplyAchFocusVisuals(scrollIntoView: false);
        }

        private MountedAchCard MountAchievementCard(RectTransform rowParent, AchievementProgress prog, int index)
        {
            var def = prog.Definition;
            bool unlocked = prog.Unlocked;

            var card = MaterialLayout.CreatePanel(
                rowParent,
                $"Ach_{def.Id}",
                unlocked ? MaterialTokens.Hex("#102820", 0.88f) : MaterialTokens.BgWell,
                radius: 13,
                raycastTarget: true);
            MaterialLayout.SetLayout(card, width: 100f, flexW: 1f, flexH: 1f);

            var cg = card.gameObject.AddComponent<CanvasGroup>();
            var bg = card.GetComponent<Image>();

            var barRt = MaterialLayout.CreatePanel(card, "FocusLeftBar", MaterialTokens.Cyan, radius: 3);
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.offsetMin = new Vector2(0f, 10f);
            barRt.offsetMax = new Vector2(5f, -10f);
            MaterialLayout.SetLayout(barRt, ignoreLayout: true);
            var leftBar = barRt.GetComponent<Image>();
            leftBar.gameObject.SetActive(false);

            var halo = MaterialLayout.AddFocusHalo(card, radius: 13, MaterialTokens.Cyan);

            MaterialLayout.AddVLayout(card, spacing: 6f, padding: new RectOffset(16, 16, 12, 12), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Top: Badge Tag + Cash Reward
            var top = MaterialLayout.CreateChild(card, "Top");
            MaterialLayout.SetLayout(top, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 8f, align: TextAnchor.MiddleLeft);

            string tagLabel = !string.IsNullOrWhiteSpace(def.RewardBadgeTag)
                ? $"[{def.RewardBadgeTag}]"
                : def.Category.ToUpperInvariant();
            Color tagColor = !string.IsNullOrWhiteSpace(def.RewardBadgeColor)
                ? MaterialTokens.Hex(def.RewardBadgeColor!)
                : MaterialTokens.Cyan;
            var tagTxt = MaterialLayout.CreateText(top, tagLabel, 13f, tagColor, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(tagTxt, height: 18f, flexW: 1f, flexH: 0f);

            if (def.RewardCurrency > 0)
            {
                var cashTxt = MaterialLayout.CreateText(top, $"+${def.RewardCurrency:N0}", 14f, MaterialTokens.EmeraldBright, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(cashTxt, height: 18f, flexW: 0f, flexH: 0f);
            }

            // Middle: Title + Description
            var titleTxt = MaterialLayout.CreateText(card, def.Name, 22f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(titleTxt, height: MaterialLayout.SafeLineHeight(22f), flexW: 1f, flexH: 0f);

            var descTxt = MaterialLayout.CreateText(card, def.Description, 13.5f, MaterialTokens.TextSecondary, FontWeight.Regular, wrap: true);
            MaterialLayout.SetLayout(descTxt, flexW: 1f, flexH: 1f, minH: 20f);

            // Footer: Progress Bar + Status
            var foot = MaterialLayout.CreateChild(card, "Foot");
            MaterialLayout.SetLayout(foot, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(foot, spacing: 10f, align: TextAnchor.MiddleLeft);

            float ratio = unlocked ? 1f : (prog.TargetValue > 0 ? Mathf.Clamp01((float) prog.CurrentValue / prog.TargetValue) : 0f);
            Color fillCol = unlocked ? MaterialTokens.Emerald : MaterialTokens.Cyan;
            var pbar = new ProgressBar(barHeight: 7f, showCaptionRow: false);
            pbar.Mount(foot);
            MaterialLayout.SetLayout(pbar.Root, flexW: 1f, flexH: 0f);
            pbar.Bind(new ProgressBarProps(ratio, fillLeft: fillCol, fillRight: fillCol));

            if (unlocked)
            {
                var ck = MaterialLayout.CreateChild(foot, "CheckIcon");
                MaterialLayout.SetLayout(ck, width: 14f, height: 14f, flexW: 0f, flexH: 0f);
                var ckImg = ck.gameObject.AddComponent<Image>();
                ckImg.sprite = MaterialTokens.GetCheckmarkSprite();
                ckImg.color = MaterialTokens.EmeraldBright;
                ckImg.raycastTarget = false;

                var unlTxt = MaterialLayout.CreateText(foot, "UNLOCKED", 13f, MaterialTokens.EmeraldBright, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(unlTxt, height: 18f, flexW: 0f, flexH: 0f);
            }
            else
            {
                string progStr = prog.TargetValue >= 1000
                    ? $"{MaterialTokens.FormatShortNumber(prog.CurrentValue)} / {MaterialTokens.FormatShortNumber(prog.TargetValue)}"
                    : $"{prog.CurrentValue:N0} / {prog.TargetValue:N0}";
                var pTxt = MaterialLayout.CreateText(foot, progStr, 13f, MaterialTokens.TextSecondary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(pTxt, height: 18f, flexW: 0f, flexH: 0f);
            }

            int capturedIdx = index;
            MaterialLayout.MakeInteractive(
                card,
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
                Root = card,
                Group = cg,
                Bg = bg,
                LeftBar = leftBar,
                FocusHalo = halo,
            };
        }

        private void BindTrophyWall(PlayerAccountRecord account, string dot)
        {
            string star = MaterialTokens.StarGlyph();
            int equippedCount = _forgedItems.Count(f => f.IsEquipped);
            _trophySummaryTxt.text =
                $"<color=#FACC15><b>{star} {_forgedItems.Count}</b></color> Signature Artifact(s)  {dot}  " +
                $"<color=#4ADE80><b>{equippedCount}</b></color> Equipped  {dot}  " +
                $"Balance: <color=#FACC15><b>{account.ForgeTokens} FT</b></color>";

            _trophyScroll.content.DestroyChildren();
            _trophyCards.Clear();

            if (_forgedItems.Count == 0)
            {
                var empty = MaterialLayout.CreatePanel(
                    _trophyScroll.content,
                    "EmptyTrophyWall",
                    MaterialTokens.BgWell,
                    radius: 15,
                    borderColor: MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.30f),
                    borderThickness: 1);
                MaterialLayout.SetLayout(empty, height: 220f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddVLayout(empty, spacing: 10f, padding: new RectOffset(28, 28, 26, 26), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

                var title = MaterialLayout.CreateText(empty, $"{star} NO 1-OF-1 SIGNATURE GEAR FORGED YET", 24f, MaterialTokens.Gold, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
                MaterialLayout.SetLayout(title, height: MaterialLayout.SafeLineHeight(24f), flexW: 1f, flexH: 0f);

                string subMsg = account.ForgeTokens > 0
                    ? $"You have {account.ForgeTokens} AI Forge Token(s) ready! Open the ★ AI Forge Studio in Gear Shop to craft your first 1-of-1 Signature Highway, Guitar Finish, or Enamel Crest."
                    : "Earn AI Forge Tokens by clearing Venue Headliners, finishing Tours, or winning Promoter Wager Gigs, then forge 1-of-1 gear seeded by your exact gig setlist!";
                var desc = MaterialLayout.CreateText(empty, subMsg, 14.5f, MaterialTokens.TextSecondary, FontWeight.Regular, TextAlignmentOptions.Center, wrap: true);
                MaterialLayout.SetLayout(desc, flexW: 1f, flexH: 0f, minH: 38f);

                var btnRow = MaterialLayout.CreateChild(empty, "OpenForgeBtnRow");
                MaterialLayout.SetLayout(btnRow, height: 44f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(btnRow, align: TextAnchor.MiddleCenter);

                var openBtn = new FretActionButton(height: 42f, fontSize: 16f, padX: 22, minWidth: 260f);
                openBtn.Mount(btnRow);
                openBtn.Bind(new FretActionButtonProps(
                    account.ForgeTokens > 0 ? $"OPEN {star} AI FORGE ({account.ForgeTokens} FT)" : $"OPEN {star} AI FORGE STUDIO",
                    FretButtonVariant.PrimaryCyan,
                    MaterialTokens.Gold,
                    OpenGearShop));
                return;
            }

            for (int i = 0; i < _forgedItems.Count; i++)
            {
                var card = MountTrophyCard(_trophyScroll.content, account, _forgedItems[i], i, dot, star);
                _trophyCards.Add(card);
            }

            _focusedTrophyIndex = Mathf.Clamp(_focusedTrophyIndex, 0, _trophyCards.Count - 1);
            ApplyTrophyFocusVisuals(scrollIntoView: false);
        }

        private MountedTrophyCard MountTrophyCard(
            RectTransform parent,
            PlayerAccountRecord account,
            ForgedItemRecord item,
            int index,
            string dot,
            string star)
        {
            Color primaryCol = MaterialTokens.Hex(item.PrimaryColorHex);
            Color accentCol = MaterialTokens.Hex(item.AccentColorHex);
            Color rarityCol = MaterialTokens.Hex(ForgedRarityTiers.GetRarityColorHex(item.RarityTier));
            bool eq = item.IsEquipped;

            var card = MaterialLayout.CreatePanel(
                parent,
                $"Trophy_{item.Id:N}",
                eq ? MaterialTokens.Hex("#102820", 0.90f) : MaterialTokens.BgWell,
                radius: 14,
                raycastTarget: true);
            MaterialLayout.SetLayout(card, height: 158f, flexW: 1f, flexH: 0f);

            var cg = card.gameObject.AddComponent<CanvasGroup>();
            var bg = card.GetComponent<Image>();

            var barRt = MaterialLayout.CreatePanel(card, "FocusLeftBar", accentCol, radius: 3);
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.offsetMin = new Vector2(0f, 10f);
            barRt.offsetMax = new Vector2(5f, -10f);
            MaterialLayout.SetLayout(barRt, ignoreLayout: true);
            var leftBar = barRt.GetComponent<Image>();
            leftBar.gameObject.SetActive(false);

            var halo = MaterialLayout.AddFocusHalo(card, radius: 14, accentCol);

            MaterialLayout.AddHLayout(card, spacing: 16f, padding: new RectOffset(16, 16, 13, 13), align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            // Left 126x130 Forged Artwork Thumbnail Well
            var artFrame = MaterialLayout.CreatePanel(
                card,
                "ArtPreview",
                MaterialTokens.Hex("#070B14"),
                radius: 12,
                borderColor: MaterialTokens.WithAlpha(accentCol, 0.58f),
                borderThickness: 2);
            MaterialLayout.SetLayout(artFrame, width: 126f, height: 130f, flexW: 0f, flexH: 0f);
            artFrame.gameObject.AddComponent<RectMask2D>();

            var forgedTex = ShopArtCache.GetPersistentTexture(item.AssetRelativePath);
            if (forgedTex != null)
            {
                var imgGo = MaterialLayout.CreateChild(artFrame, "ForgedRawImg");
                imgGo.anchorMin = Vector2.zero;
                imgGo.anchorMax = Vector2.one;
                imgGo.offsetMin = new Vector2(2f, 2f);
                imgGo.offsetMax = new Vector2(-2f, -2f);
                var raw = imgGo.gameObject.AddComponent<RawImage>();
                raw.texture = forgedTex;
                raw.raycastTarget = false;
            }
            else
            {
                MaterialLayout.AddVLayout(artFrame, spacing: 6f, align: TextAnchor.MiddleCenter);
                var mono = MaterialLayout.CreateText(artFrame, $"[{item.GetEffectiveBadgeTag()}]", 14f, accentCol, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(mono, height: 22f, flexW: 0f, flexH: 0f);
                MaterialLayout.CreateStatusDot(artFrame, primaryCol, size: 18f);
            }

            // Right Metadata Column
            var col = MaterialLayout.CreateChild(card, "MetaCol");
            MaterialLayout.SetLayout(col, width: 0f, flexW: 1f, flexH: 1f, minW: 0f);
            MaterialLayout.AddVLayout(col, spacing: 5f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var topRow = MaterialLayout.CreateChild(col, "TopRow");
            MaterialLayout.SetLayout(topRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topRow, spacing: 8f, align: TextAnchor.MiddleLeft);

            var tierPill = new BadgePill(fontSize: 12f, padX: 9, padY: 2, radius: 6, weight: FontWeight.Heavy);
            tierPill.Mount(topRow);
            tierPill.Bind(new BadgePillProps(
                $"{star} 1-OF-1 {item.RarityTier.ToUpperInvariant()} {dot} {ForgedItemTypes.Normalize(item.ItemType).ToUpperInvariant()}",
                MaterialTokens.WithAlpha(rarityCol, 0.20f),
                rarityCol));

            MaterialLayout.CreateSpacer(topRow, flexW: true);

            var dateTxt = MaterialLayout.CreateText(topRow, item.ForgedAt.ToLocalTime().ToString("MMM d, yyyy"), 12.5f, MaterialTokens.TextMuted, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(dateTxt, height: 18f, flexW: 0f, flexH: 0f);

            var statusPill = new BadgePill(fontSize: 12f, padX: 10, padY: 2, radius: 6, weight: FontWeight.Heavy);
            statusPill.Mount(topRow);
            statusPill.Bind(new BadgePillProps(
                eq ? "EQUIPPED" : "EQUIP [GREEN]",
                eq ? MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.22f) : MaterialTokens.BgChipIdle,
                eq ? MaterialTokens.EmeraldBright : MaterialTokens.TextSecondary));

            var titleTxt = MaterialLayout.CreateText(col, item.Title, 20.5f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(titleTxt, height: MaterialLayout.SafeLineHeight(20.5f), flexW: 1f, flexH: 0f);

            var loreTxt = MaterialLayout.CreateText(col, item.LoreInscription, 13f, MaterialTokens.TextLight, FontWeight.Regular, wrap: true);
            MaterialLayout.SetLayout(loreTxt, flexW: 1f, flexH: 1f, minH: 32f);

            var prov = item.TryParseProvenance();
            string provText = prov != null
                ? prov.FormatCompactSummary($" {dot} ")
                : $"1-of-1 Signature Artifact {dot} Stage Noir Collection";

            var footRow = MaterialLayout.CreateChild(col, "FootRow");
            MaterialLayout.SetLayout(footRow, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(footRow, spacing: 8f, align: TextAnchor.MiddleLeft);

            var provLbl = MaterialLayout.CreateText(footRow, provText, 12.5f, MaterialTokens.TextSecondary, FontWeight.SemiBold);
            MaterialLayout.SetLayout(provLbl, height: 18f, flexW: 1f, flexH: 0f);

            var perks = ForgedPerkEvaluator.GetItemPerkBadges(item);
            for (int p = 0; p < perks.Count; p++)
            {
                var pPill = new BadgePill(fontSize: 11.5f, padX: 8, padY: 2, radius: 6, weight: FontWeight.Bold);
                pPill.Mount(footRow);
                pPill.Bind(new BadgePillProps(perks[p], MaterialTokens.WithAlpha(primaryCol, 0.18f), primaryCol));
            }

            int capturedIdx = index;
            MaterialLayout.MakeInteractive(
                card,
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
                Root = card,
                Group = cg,
                Bg = bg,
                LeftBar = leftBar,
                FocusHalo = halo,
            };
        }

        private void ApplyTrophyFocusVisuals(bool scrollIntoView)
        {
            for (int i = 0; i < _trophyCards.Count; i++)
            {
                bool focused = i == _focusedTrophyIndex;
                var c = _trophyCards[i];
                bool eq = c.Item.IsEquipped;

                c.Group.alpha = focused ? 1f : (eq ? 0.96f : 0.86f);
                c.Bg.color = focused
                    ? MaterialTokens.Hex("#16314A", 0.98f)
                    : eq
                        ? MaterialTokens.Hex("#102820", 0.90f)
                        : MaterialTokens.BgWell;
                c.LeftBar.gameObject.SetActive(focused);
                c.FocusHalo.SetActive(focused);
            }

            if (scrollIntoView && _focusedTrophyIndex >= 0 && _focusedTrophyIndex < _trophyCards.Count)
            {
                MaterialLayout.ScrollIntoView(_trophyScroll, _trophyCards[_focusedTrophyIndex].Root);
            }
        }

        private void ToggleFocusedTrophyEquip()
        {
            var account = CouchSessionService.GetActiveAccount();
            if (account == null) return;

            if (_forgedItems.Count == 0 || _trophyCards.Count == 0)
            {
                OpenGearShop();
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

        private void ApplyAchFocusVisuals(bool scrollIntoView)
        {
            for (int i = 0; i < _achCards.Count; i++)
            {
                bool focused = i == _focusedAchIndex;
                var c = _achCards[i];
                bool unlocked = c.Progress.Unlocked;

                c.Group.alpha = focused ? 1f : (unlocked ? 0.94f : 0.78f);
                c.Bg.color = focused
                    ? MaterialTokens.Hex("#16314A", 0.98f)
                    : unlocked
                        ? MaterialTokens.Hex("#102820", 0.88f)
                        : MaterialTokens.BgWell;
                c.LeftBar.gameObject.SetActive(focused);
                c.FocusHalo.SetActive(focused);
            }

            if (scrollIntoView && _focusedAchIndex >= 0 && _focusedAchIndex < _achCards.Count)
            {
                var rowParent = _achCards[_focusedAchIndex].Root.parent as RectTransform;
                MaterialLayout.ScrollIntoView(_achScroll, rowParent ?? _achCards[_focusedAchIndex].Root);
            }
        }

        private void BindFooter()
        {
            string dot = MaterialTokens.MidDot();
            string greenHint = _showingFullLedger
                ? "Close Ledger"
                : IsShowingTrophyWall
                    ? (_forgedItems.Count > 0 ? "Equip / Unequip 1-of-1" : "Open AI Forge")
                    : "Equip Badge";

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, greenHint, OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Back", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Switch Player", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Next Tab / Trophy Wall", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, _showingFullLedger ? "Back to Hub" : "Full Wallet Ledger", OnFretOrange),
                },
                RightCaption = $"FRETSHIFT {dot} A YARG FORK",
            });
        }

        // ---- Locked 5-Fret Actions ----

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
            if (_showingFullLedger)
            {
                ToggleFullLedger();
            }
            else if (IsShowingTrophyWall)
            {
                ToggleFocusedTrophyEquip();
            }
            else
            {
                EquipFocusedBadgeOrCycle();
            }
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
                        ToastManager.ToastSuccess($"Equipped badge [{badge.Tag}]!");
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

            int currIdx = _ownedBadges.FindIndex(b => string.Equals(b.Id, account.EquippedBadgeId, StringComparison.OrdinalIgnoreCase));
            var nextBadge = _ownedBadges[(currIdx + 1) % _ownedBadges.Count];
            AccountContainer.SetEquippedBadge(account.Id, nextBadge.Id);
            ToastManager.ToastSuccess($"Equipped badge [{nextBadge.Tag}]!");
            RefreshScreen();
        }

        private void OpenGearShop()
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
            ToastManager.ToastSuccess($"Vocal Range: {next.DisplayLabel}");
            RefreshScreen();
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
            }
        }
    }
}
