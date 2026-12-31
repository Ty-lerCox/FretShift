#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Game;
using YARG.Helpers.Extensions;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Persistent;
using YARG.Menu.Settings;
using YARG.Player;
using YARG.Settings;
using YARG.Song;
using YARG.Tour;
using YARG.UI.Material10Ft;
using YARG.Updates;

namespace YARG.Menu.Main
{
    /// <summary>
    /// FretShift AAA UI v3 Screen V3-01 ("Main Menu Hub - Material Design 3 Expressive"):
    /// Full-bleed 2560x1440 dithered concert stage backdrop with warm obsidian scrims, Studio Gold squircle brand mark,
    /// sculptural Outfit + Plus Jakarta Sans 1D navigation rail with Warm Alabaster (#F6F3EC) 10-foot inverted focus pills,
    /// secondary quick-access pill bar, single calm Active Career Hero Resume Card, live 4-Seat Local/Online Band Dock,
    /// and canonical 5-Fret Guitar button legend.
    /// </summary>
    public class MainMenu : MaterialScreenBase
    {
        private static bool _antiPiracyDialogShown;

        [SerializeField]
        private TextMeshProUGUI? _versionText;

        private MaterialScreenShell _shell = null!;

        // Top Bar Status & Account Pills
        private RectTransform _statusChipPill = null!;
        private Image _statusDotImg = null!;
        private TextMeshProUGUI _statusChipTxt = null!;

        private RectTransform _nowPlayingPill = null!;
        private TextMeshProUGUI _nowPlayingTxt = null!;

        private RectTransform _updatePill = null!;
        private SdfRoundedImage _updatePillBg = null!;
        private CanvasGroup _updatePillGroup = null!;
        private Image? _updatePillIcon;
        private TextMeshProUGUI _updatePillTxt = null!;

        private RectTransform _accountPill = null!;
        private TextMeshProUGUI _accountAvatarTxt = null!;
        private TextMeshProUGUI _accountNameTxt = null!;
        private TextMeshProUGUI _accountMetaTxt = null!;

        // Left Nav Spine + Secondary Quick Pills
        private StrumSpineList _navSpine = null!;
        private readonly List<(string Id, SdfRoundedImage Pill, Image? Icon, TextMeshProUGUI Label, Action Action)> _secondaryPills = new();
        private bool _inSecondaryRow;
        private int _secondaryFocusIdx;

        // Right Active Career Hero Resume Card
        private TextMeshProUGUI _bandEyebrowTxt = null!;
        private TextMeshProUGUI _heroTitleTxt = null!;
        private TextMeshProUGUI _heroSubTxt = null!;
        private ProgressBar _eraProgressBar = null!;
        private TextMeshProUGUI _resumeDetailTxt = null!;
        private FretActionButton _resumeTourBtn = null!;
        private string? _nextGigId;
        private string? _nextGigCampaignId;

        // Bottom 4-Seat Band Lineup Strip
        private RectTransform _seatsRowHost = null!;
        private string _lastNowPlayingHash = string.Empty;
        private int _lastPlayerCount = -1;

        protected override int SortingOrder => 115;
        protected override bool AllowsMusicPlayer => true;
        protected override bool SuppressHelpBar => true;
        protected override MenuManager.Menu? AutoConfigureMenuType => MenuManager.Menu.MainMenu;
        protected override bool UseV3Native1080pCanvas => true;

        private Canvas? _ownCanvas;

        private sealed class SecondaryRowPointerExitHandler : MonoBehaviour, IPointerExitHandler
        {
            public Action? OnExit;

            public void OnPointerExit(PointerEventData eventData)
            {
                OnExit?.Invoke();
            }
        }

        private void Start()
        {
            UpdateService.EnsureInitialized();

            if (_versionText != null && GlobalVariables.Instance != null)
            {
                _versionText.text = GlobalVariables.Instance.CurrentVersion;
            }

            ShowStartupDialogs().Forget();

            if (SettingsMenu.ConsumeOpenOnNextMenuLoad() && SettingsMenu.Instance != null)
            {
                SettingsMenu.Instance.gameObject.SetActive(true);
            }
        }

        private async UniTaskVoid ShowStartupDialogs()
        {
            await UniTask.WaitUntil(() => !LoadingScreen.IsActive, cancellationToken: destroyCancellationToken);

            if (SettingsManager.Settings.ShowFlashingLightsDialog)
            {
                await DialogManager.Instance.ShowFlashingLightsDialog().WaitUntilClosed();
            }

            if (!_antiPiracyDialogShown && SettingsManager.Settings.ShowAntiPiracyDialog)
            {
                DialogManager.Instance.ShowOneTimeMessage(
                    "Menu.Dialog.AntiPiracy",
                    () =>
                    {
                        SettingsManager.Settings.ShowAntiPiracyDialog = false;
                        SettingsManager.SaveSettings();
                    });

                _antiPiracyDialogShown = true;
            }
        }

        protected override void OnScreenOpened()
        {
            V3AssetCache.PrewarmCoreAssets();
            _inSecondaryRow = false;
            _navSpine?.SetFocusedIndex(0, notify: false, scrollToFocused: false);
            _navSpine?.SetFocusHighlightVisible(true);
            UpdateSecondaryPillFocusVisuals();

            PlayerContainer.PlayerAdded += OnLineupChanged;
            PlayerContainer.PlayerRemoved += OnLineupChanged;
            InstrumentRigService.RigsChanged += HandleRigsChanged;
            AccountContainer.AccountsChanged += HandleAccountsChanged;
            SongContainer.LibraryRefreshed += HandleLibraryRefreshed;
            UpdateService.StateChanged += HandleUpdateServiceStateChanged;
            UpdateService.ProgressChanged += HandleUpdateServiceProgressChanged;
            YARG.Online.OnlineSessionManager.SessionStateChanged += HandleOnlineStateChanged;
            YARG.Online.OnlineSessionManager.SetLocalActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity.InMainMenu);
            if (!YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Online.OnlineSessionManager.StartLanDiscovery();
            }
        }

        protected override void OnScreenClosed()
        {
            PlayerContainer.PlayerAdded -= OnLineupChanged;
            PlayerContainer.PlayerRemoved -= OnLineupChanged;
            InstrumentRigService.RigsChanged -= HandleRigsChanged;
            AccountContainer.AccountsChanged -= HandleAccountsChanged;
            SongContainer.LibraryRefreshed -= HandleLibraryRefreshed;
            UpdateService.StateChanged -= HandleUpdateServiceStateChanged;
            UpdateService.ProgressChanged -= HandleUpdateServiceProgressChanged;
            YARG.Online.OnlineSessionManager.SessionStateChanged -= HandleOnlineStateChanged;
            if (!YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Online.OnlineSessionManager.StopLanDiscovery();
            }
        }

        private void HandleLibraryRefreshed() => MarkDirty();
        private void HandleRigsChanged() => MarkDirty();
        private void HandleAccountsChanged() => MarkDirty();
        private void HandleOnlineStateChanged() => MarkDirty();
        private void OnLineupChanged(YargPlayer _) => MarkDirty();
        private void HandleUpdateServiceStateChanged() => BindUpdateHeaderPill();
        private void HandleUpdateServiceProgressChanged(UpdateProgress _) => BindUpdateHeaderPill();

        protected override void Update()
        {
            base.Update();

            if (_ownCanvas == null)
            {
                _ownCanvas = GetComponent<Canvas>();
            }
            if (_ownCanvas != null)
            {
                bool overshellOpen = MenuManager.Instance?.Overshell != null && MenuManager.Instance.Overshell.IsEverywhere;
                int desiredOrder = overshellOpen ? 101 : 115;
                if (_ownCanvas.sortingOrder != desiredOrder)
                {
                    _ownCanvas.sortingOrder = desiredOrder;
                }
            }

            var np = MusicPlayer.NowPlaying;
            string npHash = np != null ? np.Hash.ToString() : string.Empty;
            if (!string.Equals(npHash, _lastNowPlayingHash, StringComparison.Ordinal))
            {
                _lastNowPlayingHash = npHash;
                BindNowPlaying();
            }

            if (PlayerContainer.Players.Count != _lastPlayerCount)
            {
                _lastPlayerCount = PlayerContainer.Players.Count;
                BindSeatedLineup();
            }
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 104f,
                ShowSubBar = false,
                FooterHeight = 56f,
                HorizontalPadding = 72f,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.04f,
                BackdropTexture = V3AssetCache.GetMainMenuStageBackdrop(),
                BackdropAlpha = 0.94f,
                ShowLeftStageScrim = true,
                ShowBottomFadeScrim = true,
                TransparentFooter = true,
            });
            _shell.Mount(host);

            // 1. Top Brand & Status Bar
            MountTopBar(_shell.TopBarSlot);

            // 2. Body = [Main Split Area] + [Bottom 4-Seat Band Dock]
            MaterialLayout.AddVLayout(
                _shell.BodySlot,
                spacing: 20f,
                padding: new RectOffset(72, 72, 8, 10),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            var mainGrid = MaterialLayout.CreateChild(_shell.BodySlot, "MainGrid");
            MaterialLayout.SetLayout(mainGrid, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(mainGrid, spacing: 56f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            // Left Column (560px): 5 Primary Expressive Nav Items + Divider + 3 Secondary Pills
            var leftCol = MaterialLayout.CreateChild(mainGrid, "LeftNavCol");
            MaterialLayout.SetLayout(leftCol, width: 570f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftCol, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _navSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = false,
                RowHeight = 76f,
                FocusedRowHeight = 88f,
                Spacing = 10f,
                TitleFontSize = 30f,
                FocusedTitleFontSize = 34f,
                SubtitleFontSize = 14.5f,
                RowRadius = 26,
                FocusedRowRadius = 30,
                RowPadX = 28,
                UnfocusedAlpha = 0.92f,
                UppercaseTitle = false,
                TransparentUnfocusedRows = true,
                ShowFocusGoldArrowCta = true,
            });
            _navSpine.Mount(leftCol);
            _navSpine.RowHovered += _ =>
            {
                if (_inSecondaryRow)
                {
                    _inSecondaryRow = false;
                    UpdateSecondaryPillFocusVisuals();
                }
                _navSpine.SetFocusHighlightVisible(true);
            };
            _navSpine.SelectionChanged += _ =>
            {
                if (_inSecondaryRow)
                {
                    _inSecondaryRow = false;
                    UpdateSecondaryPillFocusVisuals();
                }
                _navSpine.SetFocusHighlightVisible(true);
            };
            _navSpine.ItemConfirmed += OnNavItemConfirmed;

            // Whisper Divider (320px)
            var divWrap = MaterialLayout.CreateChild(leftCol, "NavDividerWrap");
            MaterialLayout.SetLayout(divWrap, height: 10f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(divWrap, padding: new RectOffset(28, 0, 4, 4), align: TextAnchor.MiddleLeft);
            var div = MaterialLayout.CreateDivider(divWrap, MaterialTokens.OutlineVariant, 1f);
            MaterialLayout.SetLayout(div, width: 320f, height: 1f, flexW: 0f, flexH: 0f);

            // Secondary Quick-Access Pill Row (Players & Badges, Settings, Instruments & Audio)
            var secRow = MaterialLayout.CreateChild(leftCol, "SecondaryNavPills");
            MaterialLayout.SetLayout(secRow, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(secRow, spacing: 12f, padding: new RectOffset(14, 0, 0, 0), align: TextAnchor.MiddleLeft);
            var exitHandler = secRow.gameObject.AddComponent<SecondaryRowPointerExitHandler>();
            exitHandler.OnExit = () =>
            {
                if (_inSecondaryRow)
                {
                    _inSecondaryRow = false;
                    UpdateSecondaryPillFocusVisuals();
                }
            };

            MountSecondaryPill(secRow, "accounts_shop", "person", "Players & Badges", () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.AccountHub));
            MountSecondaryPill(secRow, "settings", "tune", "Settings", Settings);
            MountSecondaryPill(secRow, "profiles", "sports_esports", "Instruments & Audio", Profiles);

            MaterialLayout.CreateSpacer(mainGrid, flexW: true);

            // Right Column (620px, bottom-aligned): Active Career Hero Resume Card
            var rightCol = MaterialLayout.CreateChild(mainGrid, "HeroRightCol");
            MaterialLayout.SetLayout(rightCol, width: 620f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(rightCol, spacing: 16f, padding: new RectOffset(0, 0, 0, 12), align: TextAnchor.LowerRight, expandWidth: true, expandHeight: false);

            MaterialLayout.CreateSpacer(rightCol, flexH: true);
            MountActiveCareerCard(rightCol);

            // 3. Bottom 4-Seat Band Lineup Strip
            MountBandSeatsStrip(_shell.BodySlot);
        }

        private void MountTopBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "TopBar");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 16f, padding: new RectOffset(72, 72, 18, 0), align: TextAnchor.MiddleLeft);

            // Left Brand Lockup
            var brandRow = MaterialLayout.CreateChild(bar, "BrandLockup");
            MaterialLayout.SetLayout(brandRow, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(brandRow, spacing: 18f, align: TextAnchor.MiddleLeft);

            var markSprite = FretShiftBranding.GetMarkSprite();
            if (markSprite != null)
            {
                var markRt = MaterialLayout.CreateChild(brandRow, "BrandMark");
                MaterialLayout.SetLayout(markRt, width: 52f, height: 52f, flexW: 0f, flexH: 0f);
                var img = markRt.gameObject.AddComponent<Image>();
                img.sprite = markSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
            else
            {
                var fallbackMark = MaterialLayout.CreateSdfSurface(
                    brandRow,
                    "BrandMarkFallback",
                    MaterialTokens.Primary,
                    radius: 18f,
                    gradientEndColor: MaterialTokens.PrimaryGradientEnd,
                    shadowSoftness: 18f,
                    shadowOffsetY: -6f,
                    shadowAlpha: 0.28f,
                    shadowIsGoldGlow: true).rectTransform;
                MaterialLayout.SetLayout(fallbackMark, width: 52f, height: 52f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(fallbackMark, align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateIcon(fallbackMark, "graphic_eq", 28f, MaterialTokens.OnPrimary);
            }

            var brandWords = MaterialLayout.CreateChild(brandRow, "BrandWords");
            MaterialLayout.SetLayout(brandWords, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(brandWords, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            var brandTitle = MaterialLayout.CreateDisplayText(
                brandWords,
                "FRETSHIFT",
                34f,
                MaterialTokens.OnSurface,
                FontWeight.Heavy,
                allowOverflow: true);
            brandTitle.characterSpacing = 2.0f;
            MaterialLayout.SetLayout(brandTitle, height: 38f, flexW: 0f, flexH: 0f);

            var brandSub = MaterialLayout.CreateText(
                brandWords,
                FretShiftBranding.LINEAGE_SUBTITLE,
                14f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                allowOverflow: true);
            MaterialLayout.SetLayout(brandSub, height: 20f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            // Seamless Stage Noir Auto-Update Pill (hidden unless an update is available, downloading, or staged)
            _updatePillBg = MaterialLayout.CreateSdfPill(
                bar,
                "UpdateStatusPill",
                MaterialTokens.PrimaryContainer,
                borderColor: MaterialTokens.Primary,
                borderThickness: 1.5f,
                raycastTarget: true);
            _updatePill = _updatePillBg.rectTransform;
            _updatePillGroup = _updatePill.gameObject.AddComponent<CanvasGroup>();
            MaterialLayout.SetLayout(_updatePill, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_updatePill, spacing: 9f, padding: new RectOffset(18, 20, 0, 0), align: TextAnchor.MiddleCenter);
            _updatePillIcon = MaterialLayout.CreateIcon(_updatePill, "auto_awesome", 18f, MaterialTokens.Primary);
            _updatePillTxt = MaterialLayout.CreateText(_updatePill, string.Empty, 14.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_updatePillTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_updatePill, () => UpdateModal10Ft.Show());
            _updatePill.gameObject.SetActive(false);

            // Optional Now Playing Pill
            _nowPlayingPill = MaterialLayout.CreateSdfPill(bar, "NowPlayingPill", MaterialTokens.GlassChip, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_nowPlayingPill, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_nowPlayingPill, spacing: 10f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(_nowPlayingPill, "music_note", 18f, MaterialTokens.Primary);
            _nowPlayingTxt = MaterialLayout.CreateText(_nowPlayingPill, string.Empty, 14.5f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(_nowPlayingTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_nowPlayingPill, CurrentlyPlaying);
            _nowPlayingPill.gameObject.SetActive(false);

            // Online / Audio Status Chip
            _statusChipPill = MaterialLayout.CreateSdfPill(bar, "StatusChip", MaterialTokens.GlassChip, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_statusChipPill, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_statusChipPill, spacing: 10f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleCenter);
            var dotRt = MaterialLayout.CreateStatusDot(_statusChipPill, MaterialTokens.StageSage, size: 9f);
            _statusDotImg = dotRt.GetComponent<Image>();
            _statusChipTxt = MaterialLayout.CreateText(_statusChipPill, "Online Co-Op Ready", 15f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(_statusChipTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_statusChipPill, OnOnlinePillClicked);

            // Active Account Pill
            _accountPill = MaterialLayout.CreateSdfPill(
                bar,
                "AccountPill",
                MaterialTokens.GlassChip,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.OutlineVariant, 0.55f),
                borderThickness: 1f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_accountPill, height: 58f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_accountPill, spacing: 14f, padding: new RectOffset(10, 22, 0, 0), align: TextAnchor.MiddleLeft);

            var avatar = MaterialLayout.CreateSdfPill(_accountPill, "Avatar", MaterialTokens.PrimaryContainer).rectTransform;
            MaterialLayout.SetLayout(avatar, width: 40f, height: 40f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(avatar, align: TextAnchor.MiddleCenter);
            _accountAvatarTxt = MaterialLayout.CreateDisplayText(avatar, "P", 18f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_accountAvatarTxt, width: 32f, height: 26f);

            var acctCol = MaterialLayout.CreateChild(_accountPill, "AcctCol");
            MaterialLayout.SetLayout(acctCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(acctCol, spacing: 1f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            _accountNameTxt = MaterialLayout.CreateText(acctCol, "Player 1", 16f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_accountNameTxt, height: 21f, flexW: 0f, flexH: 0f);

            _accountMetaTxt = MaterialLayout.CreateText(acctCol, "$0", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(_accountMetaTxt, height: 18f, flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(_accountPill, () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.AccountHub));
        }

        private void MountSecondaryPill(RectTransform parent, string id, string iconName, string label, Action action)
        {
            int idx = _secondaryPills.Count;
            var sdf = MaterialLayout.CreateSdfPill(parent, $"Sec_{id}", MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainer, 0.90f), raycastTarget: true);
            MaterialLayout.SetLayout(sdf, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(sdf, spacing: 10f, padding: new RectOffset(20, 22, 0, 0), align: TextAnchor.MiddleCenter);

            var icon = MaterialLayout.CreateIcon(sdf.rectTransform, iconName, 19f, MaterialTokens.OnSurfaceVariant);
            var txt = MaterialLayout.CreateText(sdf.rectTransform, label, 15.5f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(txt, height: 22f, flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(
                sdf.rectTransform,
                onClick: action,
                onHover: () =>
                {
                    _inSecondaryRow = true;
                    _secondaryFocusIdx = idx;
                    _navSpine.SetFocusHighlightVisible(false);
                    UpdateSecondaryPillFocusVisuals();
                });

            _secondaryPills.Add((id, sdf, icon, txt, action));
        }

        private void UpdateSecondaryPillFocusVisuals()
        {
            for (int i = 0; i < _secondaryPills.Count; i++)
            {
                bool focused = _inSecondaryRow && i == _secondaryFocusIdx;
                var (_, pill, icon, lbl, _) = _secondaryPills[i];
                if (focused)
                {
                    pill.color = MaterialTokens.FocusSurface;
                    pill.SetElevationShadow(22f, -8f, 0.48f);
                    lbl.color = MaterialTokens.OnFocusSurface;
                    lbl.fontWeight = FontWeight.Heavy;
                    if (icon != null) icon.color = MaterialTokens.OnPrimary;
                }
                else
                {
                    pill.color = MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainer, 0.90f);
                    pill.ClearShadow();
                    lbl.color = MaterialTokens.OnSurface;
                    lbl.fontWeight = FontWeight.SemiBold;
                    if (icon != null) icon.color = MaterialTokens.OnSurfaceVariant;
                }
            }
        }

        private void MountActiveCareerCard(RectTransform parent)
        {
            var card = new StageSurfaceCard(
                fillColor: MaterialTokens.GlassFloatingCard,
                radius: MaterialTokens.RadiusHeroCard,
                padding: new RectOffset(34, 34, 30, 30),
                spacing: 14f,
                shadowAlpha: 0.52f);
            card.Mount(parent);
            MaterialLayout.SetLayout(card.Root, flexW: 1f, flexH: 0f);

            var eyeRow = MaterialLayout.CreateChild(card.Root, "EyebrowRow");
            MaterialLayout.SetLayout(eyeRow, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(eyeRow, spacing: 8f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(eyeRow, "local_fire_department", 17f, MaterialTokens.Primary);
            _bandEyebrowTxt = MaterialLayout.CreateText(eyeRow, "ACTIVE CAREER", 13.5f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _bandEyebrowTxt.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(_bandEyebrowTxt, height: 20f, flexW: 1f, flexH: 0f);

            _heroTitleTxt = MaterialLayout.CreateDisplayText(card.Root, "Start Your Band Tour", 38f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(_heroTitleTxt, height: MaterialLayout.SafeLineHeight(38f), flexW: 1f, flexH: 0f);

            _heroSubTxt = MaterialLayout.CreateText(card.Root, string.Empty, 16.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(_heroSubTxt, flexW: 1f, flexH: 0f, minH: 26f);

            _eraProgressBar = new ProgressBar(barHeight: 10f, showCaptionRow: true);
            _eraProgressBar.Mount(card.Root);

            var footerRow = MaterialLayout.CreateChild(card.Root, "CardFooterRow");
            MaterialLayout.SetLayout(footerRow, height: 52f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(footerRow, spacing: 16f, align: TextAnchor.MiddleLeft);

            _resumeDetailTxt = MaterialLayout.CreateText(footerRow, string.Empty, 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_resumeDetailTxt, flexW: 1f, flexH: 0f);

            _resumeTourBtn = new FretActionButton(height: 50f, fontSize: 17f, padX: 24);
            _resumeTourBtn.Mount(footerRow);
        }

        private void MountBandSeatsStrip(RectTransform parent)
        {
            _seatsRowHost = MaterialLayout.CreateChild(parent, "BandSeatsStrip");
            MaterialLayout.SetLayout(_seatsRowHost, height: 68f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_seatsRowHost, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            var localBand = CouchSessionService.GetActiveBand();
            var band = ResolveMainMenuBand(localBand, out bool isOnlineGuestBand, out var passedGigIds);
            var activeAcct = CouchSessionService.GetActiveAccount();
            var catalogGigs = TourSessionManager.TourCatalog.Gigs;
            int totalSongs = SongContainer.Count;
            int playableCount = TourSessionManager.GetPlayableSongsForActiveBand().Count;
            int bandEra = band?.CurrentEra ?? 1;

            BindTopStatusAndAccount(activeAcct, band, totalSongs, dot);
            BindUpdateHeaderPill();
            BindNowPlaying();

            int lanCount = YARG.Online.OnlineSessionManager.DiscoveredLanLobbies.Count;
            int savedCount = YARG.Online.OnlineSessionManager.SavedHosts.Count;
            string onlineSub;
            if (YARG.Online.OnlineSessionManager.IsHost)
            {
                onlineSub = $"Hosting {band?.BandName ?? "Band"} {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}/4 Peers {dot} PIN {YARG.Online.OnlineSessionManager.SessionPin}";
            }
            else if (YARG.Online.OnlineSessionManager.IsClientConnected)
            {
                onlineSub = $"Connected to {YARG.Online.OnlineSessionManager.ActiveBandSnapshot?.BandName ?? "Host"} {dot} {YARG.Online.OnlineSessionManager.HostRttMs} ms";
            }
            else if (lanCount > 0)
            {
                onlineSub = $"Host or Join Friends {dot} {lanCount} LAN Room{(lanCount == 1 ? "" : "s")} Nearby";
            }
            else
            {
                onlineSub = savedCount > 0
                    ? $"Host or Join Friends {dot} {savedCount} Saved Friend{(savedCount == 1 ? "" : "s")}"
                    : "Host or Join Friends over Tailscale or LAN";
            }

            string bandNameStr = band?.BandName ?? "Create Band";
            int prevIdx = _navSpine.FocusedIndex;
            _navSpine.Bind(new[]
            {
                new SpineRowProps
                {
                    Id = "tour",
                    IconName = "stadium",
                    Title = "Band Tour",
                    Subtitle = isOnlineGuestBand
                        ? $"Following Host Band {dot} Era {bandEra} {dot} {catalogGigs.Count} Gigs"
                        : $"{bandNameStr} {dot} Era {bandEra} {dot} {TourSessionManager.TourCatalog.Tours.Count} Tours",
                },
                new SpineRowProps
                {
                    Id = "quickplay",
                    IconName = "library_music",
                    Title = "Quickplay",
                    Subtitle = $"{(playableCount > 0 ? playableCount : totalSongs):N0} Songs {dot} Instant Key & Capo Shift",
                },
                new SpineRowProps
                {
                    Id = "online_coop",
                    IconName = "groups",
                    Title = "Online Band Room",
                    Subtitle = onlineSub,
                },
                new SpineRowProps
                {
                    Id = "gear_shop",
                    IconName = "storefront",
                    Title = "Gear Shop",
                    Subtitle = "Guitars, Finishes & Stage Rigs",
                },
                new SpineRowProps
                {
                    Id = "practice_modes",
                    IconName = "school",
                    Title = "Practice Studio",
                    Subtitle = "Slowdown, Sections & Real Guitar Drills",
                },
            });
            _navSpine.SetFocusedIndex(prevIdx, notify: false, scrollToFocused: false);
            UpdateSecondaryPillFocusVisuals();

            BindBandHero(band, activeAcct, catalogGigs, passedGigIds, isOnlineGuestBand, dot);
            BindSeatedLineup();

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Open", OnFretGreen),
                    new FretHintItem(MaterialTokens.FretRedFill, "Exit", OnFretRed),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Switch Band", OnFretYellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Stage Dock", OnFretBlue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Gear Shop", OnFretOrange),
                    new FretHintItem(MaterialTokens.FretPillFill, "Instruments", Profiles, FretPromptKind.Start),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        private void BindTopStatusAndAccount(PlayerAccountRecord? acct, BandRecord? band, int totalSongs, string dot)
        {
            if (YARG.Online.OnlineSessionManager.IsHost)
            {
                _statusDotImg.color = MaterialTokens.StageSage;
                _statusChipTxt.text = $"Hosting {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}/4 Peers {dot} PIN {YARG.Online.OnlineSessionManager.SessionPin}";
            }
            else if (YARG.Online.OnlineSessionManager.IsClientConnected)
            {
                _statusDotImg.color = MaterialTokens.StageSage;
                _statusChipTxt.text = $"Online Band {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}/4 Peers {dot} {YARG.Online.OnlineSessionManager.HostRttMs} ms";
            }
            else if (YARG.Online.OnlineSessionManager.DiscoveredLanLobbies.Count > 0)
            {
                int n = YARG.Online.OnlineSessionManager.DiscoveredLanLobbies.Count;
                _statusDotImg.color = MaterialTokens.Primary;
                _statusChipTxt.text = $"{n} LAN Room{(n == 1 ? "" : "s")} Found {dot} Join";
            }
            else if (YARG.Online.OnlineSessionManager.TryGetClipboardInvite(out _))
            {
                _statusDotImg.color = MaterialTokens.Primary;
                _statusChipTxt.text = $"Invite in Clipboard {dot} Click to Join";
            }
            else
            {
                _statusDotImg.color = MaterialTokens.StageSage;
                _statusChipTxt.text = $"{totalSongs:N0} Songs Ready {dot} Online Co-Op";
            }

            string acctName = acct?.DisplayName ?? "Player 1";
            long cash = acct?.CurrencyBalance ?? 0L;
            int eraNum = band?.CurrentEra ?? 1;
            _accountAvatarTxt.text = MaterialTokens.BuildMonogram(acctName);
            _accountNameTxt.text = acctName;
            _accountMetaTxt.text = $"Era {eraNum} {dot} <color=#F5BC4E><b>${cash:N0}</b></color>";
        }

        private void BindNowPlaying()
        {
            var np = MusicPlayer.NowPlaying;
            if (np == null)
            {
                _nowPlayingPill.gameObject.SetActive(false);
                return;
            }

            _nowPlayingPill.gameObject.SetActive(true);
            string dot = MaterialTokens.MidDot();
            _nowPlayingTxt.text = $"<b>{np.Name}</b> <color=#B8B2A8>{dot} {np.Artist}</color>";
        }

        private void BindUpdateHeaderPill()
        {
            if (_updatePill == null)
            {
                return;
            }

            if (!UpdateService.HasInstance)
            {
                _updatePill.gameObject.SetActive(false);
                return;
            }

            var svc = UpdateService.Instance;
            bool shouldShow = svc.State is UpdateServiceState.UpdateAvailable
                or UpdateServiceState.Downloading
                or UpdateServiceState.Verifying
                or UpdateServiceState.ReadyToRestart
                or UpdateServiceState.LaunchingUpdater
                || (svc.State == UpdateServiceState.Error && svc.DeltaPlan != null);

            if (!shouldShow)
            {
                _updatePillGroup.DOKill();
                _updatePill.gameObject.SetActive(false);
                return;
            }

            bool wasHidden = !_updatePill.gameObject.activeSelf;
            string dot = MaterialTokens.MidDot();
            string ver = svc.TargetVersionString;

            if (svc.State is UpdateServiceState.ReadyToRestart or UpdateServiceState.LaunchingUpdater)
            {
                _updatePillBg.SetGradient(MaterialTokens.Primary, MaterialTokens.PrimaryGradientEnd, horizontal: false);
                _updatePillBg.SetBorder(1.5f, MaterialTokens.WithAlpha(Color.white, 0.35f));
                _updatePillBg.SetElevationShadow(16f, -5f, 0.34f, goldGlow: true);
                _updatePillTxt.color = MaterialTokens.OnPrimary;
                _updatePillTxt.text = $"Restart to Update {dot} v{ver}";
                SetUpdatePillIcon("restart_alt", MaterialTokens.OnPrimary);
            }
            else if (svc.State is UpdateServiceState.Downloading or UpdateServiceState.Verifying)
            {
                _updatePillBg.ClearGradient();
                _updatePillBg.color = MaterialTokens.PrimaryContainer;
                _updatePillBg.SetBorder(1.5f, MaterialTokens.Primary);
                _updatePillBg.SetElevationShadow(12f, -4f, 0.24f, goldGlow: true);
                _updatePillTxt.color = MaterialTokens.OnPrimaryContainer;
                int pct = Mathf.Clamp(Mathf.RoundToInt((float) ((svc.LatestProgress?.Fraction ?? 0.0) * 100.0)), 0, 100);
                _updatePillTxt.text = svc.State == UpdateServiceState.Verifying
                    ? $"Verifying v{ver} {dot} {pct}%"
                    : $"Downloading v{ver} {dot} {pct}%";
                SetUpdatePillIcon("sync", MaterialTokens.Primary);
            }
            else if (svc.State == UpdateServiceState.Error)
            {
                _updatePillBg.ClearGradient();
                _updatePillBg.color = MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.18f);
                _updatePillBg.SetBorder(1.5f, MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.65f));
                _updatePillBg.ClearShadow();
                _updatePillTxt.color = MaterialTokens.ErrorWarmCrimson;
                _updatePillTxt.text = $"Update Retry {dot} v{ver}";
                SetUpdatePillIcon("warning", MaterialTokens.ErrorWarmCrimson);
            }
            else
            {
                _updatePillBg.ClearGradient();
                _updatePillBg.color = MaterialTokens.PrimaryContainer;
                _updatePillBg.SetBorder(1.5f, MaterialTokens.Primary);
                _updatePillBg.SetElevationShadow(14f, -4f, 0.28f, goldGlow: true);
                _updatePillTxt.color = MaterialTokens.OnPrimaryContainer;
                _updatePillTxt.text = $"Update Available {dot} v{ver}";
                SetUpdatePillIcon("auto_awesome", MaterialTokens.Primary);
            }

            if (wasHidden)
            {
                _updatePillGroup.DOKill();
                _updatePill.gameObject.SetActive(true);
                if (!MaterialMotion.ReducedMotion && _updatePill.gameObject.activeInHierarchy)
                {
                    _updatePillGroup.alpha = 0f;
                    _updatePillGroup.DOFade(1f, 0.22f)
                        .SetEase(Ease.OutCubic)
                        .SetUpdate(true)
                        .SetLink(_updatePill.gameObject);
                }
                else
                {
                    _updatePillGroup.alpha = 1f;
                }
            }
        }

        private void SetUpdatePillIcon(string iconName, Color tint)
        {
            if (_updatePillIcon == null)
            {
                return;
            }

            Sprite? sp = V3AssetCache.GetIconSprite(iconName);
            if (sp != null)
            {
                _updatePillIcon.sprite = sp;
                _updatePillIcon.gameObject.SetActive(true);
            }
            _updatePillIcon.color = tint;
        }

        private static BandRecord? ResolveMainMenuBand(
            BandRecord? localBand,
            out bool isOnlineGuestBand,
            out HashSet<string> passedGigIds)
        {
            if (YARG.Online.OnlineSessionManager.IsClient && YARG.Online.OnlineSessionManager.ActiveBandSnapshot != null)
            {
                var snap = YARG.Online.OnlineSessionManager.ActiveBandSnapshot;
                isOnlineGuestBand = true;
                passedGigIds = new HashSet<string>(snap.PassedGigIds, StringComparer.OrdinalIgnoreCase);
                return new BandRecord
                {
                    Id = snap.BandId,
                    BandName = snap.BandName,
                    CurrentEra = snap.CurrentEra,
                    TransportTier = snap.TransportTier,
                    TotalFans = snap.TotalFans,
                    ArenaXp = snap.ArenaXp,
                    SessionProXp = snap.SessionProXp,
                    ActiveTourId = snap.ActiveTourId,
                    ActiveTourName = snap.ActiveTourName,
                };
            }

            isOnlineGuestBand = false;
            passedGigIds = localBand != null
                ? AccountContainer.GetPassedGigIds(localBand.Id)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return localBand;
        }

        private void OnOnlinePillClicked()
        {
            if (!YARG.Online.OnlineSessionManager.IsOnline &&
                YARG.Online.OnlineSessionManager.DiscoveredLanLobbies.Count == 0 &&
                YARG.Online.OnlineSessionManager.TryGetClipboardInvite(out _))
            {
                if (YARG.Online.OnlineSessionManager.JoinSession(GUIUtility.systemCopyBuffer))
                {
                    MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
                    return;
                }
            }

            MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
        }

        private void BindBandHero(
            BandRecord? band,
            PlayerAccountRecord? acct,
            IReadOnlyList<TourGigDefinition> catalogGigs,
            HashSet<string> passedIds,
            bool isOnlineGuestBand,
            string dot)
        {
            if (band == null)
            {
                _bandEyebrowTxt.text = "ACTIVE CAREER";
                _heroTitleTxt.text = "Create Your Band";
                _heroSubTxt.text = "Start an Era 1 club crew to unlock progressive venues, cash payouts, and tour gear.";
                _eraProgressBar.Bind(new ProgressBarProps(0f, "Era 1 Tour Progress", "0 Fans"));
                _resumeDetailTxt.text = "Ready to launch";
                _resumeTourBtn.Bind(new FretActionButtonProps(
                    "Start Tour",
                    FretButtonVariant.PrimaryCyan,
                    null,
                    () => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect),
                    iconName: "play_arrow"));
                return;
            }

            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            int cleared = catalogGigs.Count(g => passedIds.Contains(g.Id));
            int total = Math.Max(1, catalogGigs.Count);

            string prefix = isOnlineGuestBand ? "ONLINE HOST CAREER" : "ACTIVE CAREER";
            _bandEyebrowTxt.text = $"{prefix} {dot} {band.BandName.ToUpperInvariant()}";

            var nextGig = catalogGigs
                .FirstOrDefault(g => !g.IsWager && band.CurrentEra >= g.RequiredEra && !passedIds.Contains(g.Id))
                ?? catalogGigs.FirstOrDefault();

            if (nextGig != null)
            {
                _nextGigId = nextGig.Id;
                _nextGigCampaignId = nextGig.CampaignId;
                _heroTitleTxt.text = !string.IsNullOrWhiteSpace(nextGig.VenueName) ? nextGig.VenueName : nextGig.Name;
                string tourLabel = !string.IsNullOrWhiteSpace(band.ActiveTourName) ? band.ActiveTourName : nextGig.CampaignName;
                _heroSubTxt.text = $"{nextGig.Name} {dot} {nextGig.Slots.Count}-Song Setlist {dot} {tourLabel}";
            }
            else
            {
                _nextGigId = null;
                _nextGigCampaignId = null;
                _heroTitleTxt.text = band.BandName;
                _heroSubTxt.text = $"Era {era.EraNumber} {era.TransportName} {dot} Tour Ready";
            }

            float ratio = era.IsMaxEra
                ? 1f
                : Mathf.Clamp01((float) (band.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
            string rightProgress = era.IsMaxEra
                ? $"{cleared} / {total} Gigs"
                : $"{band.TotalFans:N0} / {era.NextEraMinFans:N0} Fans";
            _eraProgressBar.Bind(new ProgressBarProps(ratio, $"Era {era.EraNumber} Tour Progress", rightProgress));

            long cash = acct?.CurrencyBalance ?? 0L;
            _resumeDetailTxt.text = $"<color=#F6F3EC><b>{band.TotalFans:N0} Fans</b></color> {dot} Wallet ${cash:N0}";

            _resumeTourBtn.Bind(new FretActionButtonProps(
                !string.IsNullOrWhiteSpace(band.ActiveTourId) ? "Resume Tour" : "Enter Tour",
                FretButtonVariant.PrimaryCyan,
                null,
                () =>
                {
                    if (!string.IsNullOrWhiteSpace(_nextGigId))
                    {
                        YARG.Tour.UI.TourHubMenu.FocusGigOnNextOpen(_nextGigId, _nextGigCampaignId);
                    }
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                },
                iconName: "play_arrow"));
        }

        private void BindSeatedLineup()
        {
            _seatsRowHost.DestroyChildren();
            var remoteSeats = YARG.Online.OnlineSessionManager.IsOnline
                ? YARG.Online.OnlineSessionManager.GetRemoteSeats()
                : new List<YARG.Core.Networking.Protocol.NetSeatDescriptor>();
            var peerMap = YARG.Online.OnlineSessionManager.GetAllPeerSummaries()
                .ToDictionary(p => p.PeerId, p => p);
            string dot = MaterialTokens.MidDot();

            int maxLocalSlots = Math.Max(0, 4 - remoteSeats.Count);
            var rankedRigs = InstrumentRigService.GetRankedMainMenuRigs(maxLocalSlots, out int overflowCount);
            int filledSlots = rankedRigs.Count + remoteSeats.Count;

            for (int i = 0; i < rankedRigs.Count; i++)
            {
                var rigStatus = rankedRigs[i];
                var rigProfile = PlayerContainer.GetProfileById(rigStatus.ProfileId);
                bool isSeated = rigStatus.IsSeated;
                bool isStandby = rigStatus.ConnectionState == RigConnectionState.StandbyConnected;
                bool isUnplugged = rigStatus.ConnectionState is RigConnectionState.Unplugged or RigConnectionState.SeatedDisconnected;
                bool isAlert = rigStatus.ConnectionState == RigConnectionState.SeatedDisconnected;

                string iconName = rigStatus.GameMode is GameMode.Vocals or GameMode.PartyVocals
                    ? "mic"
                    : rigStatus.GameMode == GameMode.ProGuitar
                        ? "music_note"
                        : "album";

                bool isNeedsSetup = rigStatus.ConnectionState == RigConnectionState.NeedsSetup;
                Color cardBg = isSeated
                    ? MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerHigh, 0.92f)
                    : isStandby
                        ? MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainer, 0.88f)
                        : MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLow, 0.72f);

                Color? borderCol = isAlert
                    ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.78f)
                    : isSeated
                        ? MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.72f)
                        : isStandby
                            ? MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.65f)
                            : isNeedsSetup
                                ? MaterialTokens.WithAlpha(MaterialTokens.OutlineVariant, 0.55f)
                                : MaterialTokens.EmptySeatDashedBorder;

                var seatCard = MaterialLayout.CreateSdfSurface(
                    _seatsRowHost,
                    $"RigCard_{i}",
                    cardBg,
                    radius: 22f,
                    borderColor: borderCol,
                    borderThickness: isAlert || isSeated || isStandby ? 1.5f : 1f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(seatCard, width: 120f, flexW: 1f, flexH: 1f);
                if (isUnplugged && !isSeated)
                {
                    seatCard.gameObject.AddComponent<CanvasGroup>().alpha = 0.60f;
                }
                MaterialLayout.AddHLayout(seatCard, spacing: 12f, padding: new RectOffset(14, 16, 0, 0), align: TextAnchor.MiddleLeft);

                Color iconBg = isAlert
                    ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.22f)
                    : isSeated
                        ? MaterialTokens.TertiaryContainer
                        : isStandby
                            ? MaterialTokens.PrimaryContainer
                            : MaterialTokens.SurfaceContainerHigh;
                Color iconTint = isAlert
                    ? MaterialTokens.ErrorWarmCrimson
                    : isSeated
                        ? MaterialTokens.StageSage
                        : isStandby
                            ? MaterialTokens.Primary
                            : MaterialTokens.OnSurfaceVariant;

                var iconTile = MaterialLayout.CreateSdfSurface(seatCard, "SeatIcon", iconBg, radius: 14f).rectTransform;
                MaterialLayout.SetLayout(iconTile, width: 42f, height: 42f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(iconTile, align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateIcon(iconTile, iconName, 22f, iconTint);

                var col = MaterialLayout.CreateChild(seatCard, "Info");
                MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f, minW: 0f);
                MaterialLayout.AddVLayout(col, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                string topLine;
                string subLine;
                Color subColor;
                if (isSeated)
                {
                    var acc = rigStatus.ActiveAccountId.HasValue ? AccountContainer.GetAccount(rigStatus.ActiveAccountId.Value) : null;
                    var badge = acc != null ? AccountContainer.GetEquippedBadge(acc.Id) : null;
                    string badgeTag = badge != null ? $" [{badge.Tag}]" : string.Empty;
                    topLine = $"{rigStatus.ActiveAccountName}{badgeTag}";
                    subLine = isAlert
                        ? $"{rigStatus.RigName} {dot} Unplugged!"
                        : $"{rigStatus.RigName} {dot} Seated";
                    subColor = isAlert ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.StageSage;
                }
                else if (isStandby)
                {
                    topLine = rigStatus.RigName;
                    subLine = $"Last: {rigStatus.LastAccountName} {dot} Plugged In";
                    subColor = MaterialTokens.Primary;
                }
                else
                {
                    topLine = rigStatus.RigName;
                    subLine = isNeedsSetup
                        ? $"Needs Setup {dot} Click to Assign"
                        : $"Unplugged {dot} Check USB / Audio";
                    subColor = isNeedsSetup
                        ? MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.72f)
                        : MaterialTokens.OnSurfaceMuted;
                }

                var nm = MaterialLayout.CreateText(col, topLine, 15.5f, MaterialTokens.OnSurface, FontWeight.Bold);
                MaterialLayout.SetLayout(nm, height: 21f, flexW: 1f, flexH: 0f);

                var ins = MaterialLayout.CreateText(col, subLine, 12.8f, subColor, FontWeight.Medium);
                MaterialLayout.SetLayout(ins, height: 18f, flexW: 1f, flexH: 0f);

                Color dotCol = isAlert
                    ? MaterialTokens.ErrorWarmCrimson
                    : isSeated
                        ? MaterialTokens.StageSage
                        : isStandby
                            ? MaterialTokens.Primary
                            : MaterialTokens.OnSurfaceMuted;
                MaterialLayout.CreateStatusDot(seatCard, dotCol, size: 9f);

                var capturedProf = rigProfile;
                MaterialLayout.MakeInteractive(seatCard, () =>
                {
                    if (isSeated)
                    {
                        var dock = MenuManager.Instance?.Overshell?.StageDockOverlay;
                        if (dock != null)
                        {
                            dock.SetInitialDockMode(YARG.Menu.Overshell.StageDock10FtOverlay.DockMode.SeatDrawers);
                        }
                        MenuManager.Instance?.Overshell?.OpenStageDock();
                    }
                    else if (isStandby && capturedProf != null)
                    {
                        InstrumentRigService.SeatRig(capturedProf);
                        ToastManager.ToastSuccess($"Seated {rigStatus.RigName} ({rigStatus.LastAccountName})");
                        BindSeatedLineup();
                    }
                    else
                    {
                        YARG.Menu.ProfileList.ProfilesBindings10FtOverlay.RequestOpenEditorForProfile(capturedProf, openBindings: false);
                        MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.ProfileList);
                    }
                });
            }

            for (int r = 0; r < remoteSeats.Count && r + rankedRigs.Count < 4; r++)
            {
                var rs = remoteSeats[r];
                bool isHostSeat = rs.OwnerPeerId == YARG.Core.Networking.Transport.NetPeerId.Host.Value;
                peerMap.TryGetValue(rs.OwnerPeerId, out var peerInfo);
                string rttTag = isHostSeat
                    ? "Host"
                    : peerInfo != null && peerInfo.RttMs > 0
                        ? $"{peerInfo.RttMs} ms"
                        : "Online";

                var seatCard = MaterialLayout.CreateSdfSurface(
                    _seatsRowHost,
                    $"OnlineSeat_{rs.SeatId}",
                    MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerHigh, 0.92f),
                    radius: 22f,
                    borderColor: MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.35f),
                    borderThickness: 1.5f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(seatCard, width: 120f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(seatCard, spacing: 14f, padding: new RectOffset(14, 20, 0, 0), align: TextAnchor.MiddleLeft);

                var iconTile = MaterialLayout.CreateSdfSurface(seatCard, "SeatIcon", MaterialTokens.TertiaryContainer, radius: 14f).rectTransform;
                MaterialLayout.SetLayout(iconTile, width: 42f, height: 42f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(iconTile, align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateIcon(iconTile, "groups", 22f, MaterialTokens.StageSage);

                var col = MaterialLayout.CreateChild(seatCard, "Info");
                MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f, minW: 0f);
                MaterialLayout.AddVLayout(col, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                var nm = MaterialLayout.CreateText(col, $"{rs.DisplayName} ({rttTag})", 15.5f, MaterialTokens.OnSurface, FontWeight.Bold);
                MaterialLayout.SetLayout(nm, height: 21f, flexW: 1f, flexH: 0f);

                var ins = MaterialLayout.CreateText(col, $"{rs.Instrument} {dot} {rs.Difficulty}", 12.8f, MaterialTokens.StageSage, FontWeight.Medium);
                MaterialLayout.SetLayout(ins, height: 18f, flexW: 1f, flexH: 0f);

                MaterialLayout.MakeInteractive(seatCard, () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby));
            }

            for (int i = filledSlots; i < 4; i++)
            {
                var emptyCard = MaterialLayout.CreateSdfSurface(
                    _seatsRowHost,
                    $"EmptySeat_{i}",
                    MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLow, 0.72f),
                    radius: 22f,
                    borderColor: MaterialTokens.EmptySeatDashedBorder,
                    borderThickness: 1f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(emptyCard, width: 120f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(emptyCard, spacing: 14f, padding: new RectOffset(14, 18, 0, 0), align: TextAnchor.MiddleLeft);

                var iconTile = MaterialLayout.CreateSdfSurface(emptyCard, "AddIcon", MaterialTokens.OutlineVariant, radius: 14f).rectTransform;
                MaterialLayout.SetLayout(iconTile, width: 42f, height: 42f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(iconTile, align: TextAnchor.MiddleCenter);
                if (MaterialLayout.CreateIcon(iconTile, "add", 20f, MaterialTokens.OnSurfaceVariant) == null)
                {
                    var plus = MaterialLayout.CreateDisplayText(iconTile, "+", 22f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                    MaterialLayout.SetLayout(plus, width: 24f, height: 24f);
                }

                var col = MaterialLayout.CreateChild(emptyCard, "EmptyInfo");
                MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f, minW: 0f);
                MaterialLayout.AddVLayout(col, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                var prompt = MaterialLayout.CreateText(col, "Press Start to Join", 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
                MaterialLayout.SetLayout(prompt, height: 20f, flexW: 1f, flexH: 0f);

                var sub = MaterialLayout.CreateText(col, "Guitar, Drums, Mic or Online", 12.8f, MaterialTokens.OnSurfaceMuted, FontWeight.Regular);
                MaterialLayout.SetLayout(sub, height: 18f, flexW: 1f, flexH: 0f);

                MaterialLayout.MakeInteractive(emptyCard, ToggleOvershellLineup);
            }

            if (overflowCount > 0)
            {
                var morePill = MaterialLayout.CreateSdfPill(
                    _seatsRowHost,
                    "MoreRigsPill",
                    MaterialTokens.PrimaryContainer,
                    borderColor: MaterialTokens.PrimarySubtleRing,
                    borderThickness: 1f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(morePill, width: 108f, flexW: 0f, flexH: 1f);
                MaterialLayout.AddVLayout(morePill, spacing: 1f, align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);
                MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(morePill, $"+{overflowCount}", 22f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true), height: 26f);
                MaterialLayout.SetLayout(MaterialLayout.CreateText(morePill, "More Rigs", 12f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true), height: 16f);
                MaterialLayout.MakeInteractive(morePill, ToggleOvershellLineup);
            }
        }

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta)
        {
            if (_inSecondaryRow)
            {
                _inSecondaryRow = false;
                UpdateSecondaryPillFocusVisuals();
                _navSpine.SetFocusHighlightVisible(true);
                _navSpine.SetFocusedIndex(delta > 0 ? 0 : _navSpine.Count - 1, notify: true, scrollToFocused: false);
                return;
            }

            if (delta > 0 && _navSpine.FocusedIndex == _navSpine.Count - 1 && _secondaryPills.Count > 0)
            {
                _inSecondaryRow = true;
                _secondaryFocusIdx = 0;
                _navSpine.SetFocusHighlightVisible(false);
                UpdateSecondaryPillFocusVisuals();
                return;
            }

            if (delta < 0 && _navSpine.FocusedIndex == 0 && _secondaryPills.Count > 0)
            {
                _inSecondaryRow = true;
                _secondaryFocusIdx = 0;
                _navSpine.SetFocusHighlightVisible(false);
                UpdateSecondaryPillFocusVisuals();
                return;
            }

            _navSpine.SetFocusHighlightVisible(true);
            _navSpine.MoveFocus(delta);
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (!_inSecondaryRow || _secondaryPills.Count == 0)
            {
                return;
            }

            _secondaryFocusIdx = ((_secondaryFocusIdx + delta) % _secondaryPills.Count + _secondaryPills.Count) % _secondaryPills.Count;
            UpdateSecondaryPillFocusVisuals();
        }

        protected override void OnFretGreen()
        {
            if (_inSecondaryRow && _secondaryFocusIdx >= 0 && _secondaryFocusIdx < _secondaryPills.Count)
            {
                _secondaryPills[_secondaryFocusIdx].Action.Invoke();
                return;
            }

            _navSpine.ConfirmFocused();
        }

        protected override void OnFretRed() => ConfirmExit();

        private void ConfirmExit()
        {
            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            V3ModalSheet.ShowConfirm(
                "Exit FretShift?",
                "Are you sure you want to exit the game?",
                confirmLabel: "Exit",
                onConfirm: Exit,
                cancelLabel: "Cancel",
                isDanger: true);
        }

        protected override void OnFretYellow() => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
        protected override void OnFretBlue() => ToggleOvershellLineup();
        protected override void OnFretOrange() => MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop);
        protected override void OnFretSelect() => CurrentlyPlaying();

        private void OnNavItemConfirmed(int index)
        {
            switch (_navSpine.FocusedId)
            {
                case "tour":
                    if (YARG.Online.OnlineSessionManager.IsClient)
                    {
                        MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                    }
                    else
                    {
                        var band = CouchSessionService.GetActiveBand();
                        MenuManager.Instance.OpenOrFocusMenu(band != null ? MenuManager.Menu.TourHub : MenuManager.Menu.BandSelect);
                    }
                    break;
                case "quickplay":
                    QuickPlay();
                    break;
                case "online_coop":
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
                    break;
                case "gear_shop":
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop);
                    break;
                case "practice_modes":
                    GameModes();
                    break;
                case "accounts_shop":
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.AccountHub);
                    break;
                case "profiles":
                    Profiles();
                    break;
                case "settings":
                    Settings();
                    break;
            }
        }

        private void ToggleOvershellLineup()
        {
            var overshell = MenuManager.Instance?.Overshell;
            if (overshell == null) return;
            if (overshell.IsStageDockOpen)
            {
                overshell.CloseStageDock();
            }
            else
            {
                overshell.OpenStageDock();
            }
        }

        // Public API preserved for compatibility
        public void CurrentlyPlaying()
        {
            if (MusicPlayer.NowPlaying == null) return;
            MusicLibraryMenu.RequestGoToCurrentlyPlaying(MusicPlayer.NowPlaying);
            QuickPlay();
        }

        public void QuickPlay()
        {
            var menu = MenuManager.Instance.PushMenu(MenuManager.Menu.MusicLibrary, false);
            MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
            menu.gameObject.SetActive(true);
        }

        public void GameModes() => MenuManager.Instance.PushMenu(MenuManager.Menu.GameModes);
        public void Profiles() => MenuManager.Instance.PushMenu(MenuManager.Menu.ProfileList);
        public void Content() => MenuManager.Instance.PushMenu(MenuManager.Menu.Content);
        public void Credits() => MenuManager.Instance.PushMenu(MenuManager.Menu.Credits);

        public void Settings()
        {
            if (SettingsMenu.Instance != null)
            {
                SettingsMenu.Instance.gameObject.SetActive(true);
            }
        }

        public void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void OpenDiscord() => Application.OpenURL("https://discord.gg/sqpu4R552r");
        public void OpenTwitter() => Application.OpenURL("https://twitter.com/YARGGame");
        public void OpenGithub() => Application.OpenURL("https://github.com/Ty-lerCox/FretShift");
    }
}
