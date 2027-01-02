#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Assets.Script.Gameplay.Player;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Chart.RealGuitar;
using YARG.Core.Game;
using YARG.Core.Song;
using YARG.Gameplay.Player;
using YARG.Helpers.Extensions;
using YARG.Player;
using YARG.Settings;
using YARG.Song;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    /// <summary>
    /// FretShift AAA UI v3 Unified Adaptive Pause Suite (Screens V3-13A Solo, V3-13B Local Couch Co-Op,
    /// V3-13C Online Host Authority, V3-13D Online Guest Live Menu):
    /// Floating frosted M3 Expressive studio sheet (<c>40px</c> SDF radius, <c>glassModalLow</c>) over the
    /// dimmed live highway, featuring max 1-2 context badges, Warm Alabaster (<c>#F6F3EC</c>) 10-foot inverted
    /// focus action rail, tactile M3 SDF sliders for Master / Singer / Real Guitar Monitor volumes,
    /// 0 ms Amp Tone Connected Button Group (<c>Dry | Clean Amp | Crunch | Acoustic</c>), Runtime Key Shift
    /// &amp; Smart Capo stepper, Online Host/Guest authority, and canonical 5-Fret Guitar legend.
    /// </summary>
    public sealed class PauseHud10FtOverlay : MaterialScreenBase
    {
        private readonly PauseKeyShiftController _keyShift = new();
        private static readonly LiveVocalMixerState _vocalMixer = new();
        private static readonly LiveGuitarMonitorState _guitarMixer = new();

        private CancellationTokenSource? _albumCts;
        private HashWrapper? _loadedSongHash;
        private bool _suppressSliderCallback;
        private CanvasGroup? _scrimGroup;
        private RectTransform? _sheetStage;
        private CanvasGroup? _sheetStageGroup;
        private string? _pendingInlinePulseTitle;

        // Top Sheet Song & Adaptive Mode Header
        private SdfRoundedRawImage _songAlbumArt = null!;
        private TextMeshProUGUI _modeKickerTxt = null!;
        private TextMeshProUGUI _songTitleTxt = null!;
        private TextMeshProUGUI _songMetaTxt = null!;
        private BadgePill _contextBadgePill = null!;
        private BadgePill _tourWagerPill = null!;

        // Left Column: Primary Pause Action Rail + Bandmates / Peers Strip
        private StrumSpineList _pauseSpine = null!;
        private RectTransform _bandmatesCard = null!;
        private TextMeshProUGUI _bandmatesTitleTxt = null!;
        private RectTransform _bandmatesListHost = null!;

        // Right Column: 1. Runtime Key Shift & Smart Capo Card
        private TextMeshProUGUI _keyShiftStatusTxt = null!;
        private RectTransform _keyStepControlsWrap = null!;
        private TextMeshProUGUI _keyShiftValueTxt = null!;
        private RectTransform _guestKeyLockedPill = null!;
        private RectTransform _smartCapoRow = null!;
        private TextMeshProUGUI _smartCapoBannerTxt = null!;
        private SdfRoundedImage _smartCapoModeChipBg = null!;
        private TextMeshProUGUI _smartCapoModeChipTxt = null!;
        private FretActionButton _applyKeyRestartBtn = null!;

        // Right Column: 2. Live Audio Mix Card (Tactile M3 Sliders, Zero Song Restart!)
        private Slider _masterSlider = null!;
        private TextMeshProUGUI _masterValTxt = null!;
        private Slider _vocalsSlider = null!;
        private TextMeshProUGUI _vocalsValTxt = null!;
        private SdfRoundedImage _muteSingerBtnBg = null!;
        private TextMeshProUGUI _muteSingerBtnTxt = null!;
        private RectTransform _onlineLiveAudioRow = null!;
        private RectTransform _onlineLiveAudioGroupHost = null!;
        private TextMeshProUGUI _audioOffsetValTxt = null!;
        private TextMeshProUGUI _videoOffsetValTxt = null!;

        // Right Column: 3B. Stage & Instrument Options Card (No-Fail + Live Instrument Controls)
        private RectTransform _stageOptionsCard = null!;
        private TextMeshProUGUI _stageOptionsTitleTxt = null!;
        private SdfRoundedImage _noFailPillBg = null!;
        private TextMeshProUGUI _noFailPillTxt = null!;
        private RectTransform _instrumentControlsRow = null!;

        // Right Column: 3. Live Real Guitar Monitor, 0 ms Amp Tone & Live Pitch/Capo Intonation Card
        private RectTransform _guitarMonitorCard = null!;
        private Slider _guitarSlider = null!;
        private TextMeshProUGUI _guitarVolTxt = null!;
        private SdfRoundedImage _muteGuitarBtnBg = null!;
        private TextMeshProUGUI _muteGuitarBtnTxt = null!;
        private RectTransform _ampToneConnectedHost = null!;
        private TextMeshProUGUI _pausePitchHealthTxt = null!;
        private SdfRoundedImage _pauseAutoTrimBtnBg = null!;
        private TextMeshProUGUI _pauseAutoTrimBtnTxt = null!;
        private double _pauseSuggestedTrimCents;
        private static readonly string[] PauseNoteNames = { "C", "Db", "D", "Eb", "E", "F", "Gb", "G", "Ab", "A", "Bb", "B" };

        // Right Column: 4. Playback Speed Connected Group (Solo / Practice)
        private RectTransform _speedCard = null!;
        private RectTransform _speedConnectedHost = null!;

        // Sheet Bottom Canonical 5-Fret Legend
        private FretFooterDock _footer = null!;

        public PauseMenuManager? Manager { get; set; }
        public GameManager? GameplayManager { get; set; }
#if UNITY_EDITOR || YARG_DEV_BUILD
        public string? QaTourAlertKicker { get; set; }
        public string? QaTourAlertName { get; set; }
        /// <summary>0 = Live, 1 = Solo (V3-13A), 2 = Couch Co-Op (V3-13B), 3 = Online Host (V3-13C), 4 = Online Guest (V3-13D).</summary>
        public int QaForcedPauseVariant { get; set; }
        public bool QaForceRealGuitarCard { get; set; }
#endif

        protected override int SortingOrder => 140;
        protected override bool UseV3Native1080pCanvas => true;
        protected override bool UseOpaqueTransitionBackdrop => false;

        protected override void OnScreenOpened()
        {
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = new CancellationTokenSource();
            _loadedSongHash = null;

            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            int activeTranspose = GameplayManager != null
                ? GameplayManager.SongTransposeSemitones
                : (song != null ? SongTransposeContainer.GetTransposeSemitones(song) : 0);

            bool activeSmartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            var activeRgPlayer = FindActiveProGuitarPlayer();
            if (activeRgPlayer != null)
            {
                activeSmartCapo = activeRgPlayer.ActiveTransposePlan.SmartCapoSubtraction;
                activeRgPlayer.Listener?.StartChromaticTuning();
            }

            _keyShift.Reset(activeTranspose, activeSmartCapo);
            if (SettingsManager.Settings != null)
            {
                _vocalMixer.SyncFromCurrent(SettingsManager.Settings.VocalsVolume.Value);
                _guitarMixer.SyncFromCurrent(SettingsManager.Settings.RealGuitarVolume.Value);
            }
            _pauseSpine?.SetFocusedIndex(0, notify: false, scrollToFocused: false);
        }

        protected override void OnScreenClosed()
        {
            FindActiveProGuitarPlayer()?.Listener?.StopTuning();
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = null;
        }

        protected override void Update()
        {
            base.Update();
            UpdateLivePausePitchReadout();
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            // Dimmed scrim over live paused 3D note highway (allows live stage/highway atmosphere underneath!)
            var scrimRt = MaterialLayout.CreateChild(host, "PauseDimScrim");
            MaterialLayout.Stretch(scrimRt);
            var scrim = scrimRt.gameObject.AddComponent<Image>();
            scrim.color = MaterialTokens.Hex("#0F0E10", 0.74f);
            scrim.raycastTarget = true;
            _scrimGroup = scrimRt.gameObject.AddComponent<CanvasGroup>();

            _sheetStage = MaterialLayout.CreateChild(host, "PauseSheetStage");
            MaterialLayout.Stretch(_sheetStage);
            _sheetStageGroup = _sheetStage.gameObject.AddComponent<CanvasGroup>();

            MaterialLayout.AddVLayout(
                _sheetStage,
                padding: new RectOffset(140, 140, 64, 54),
                align: TextAnchor.MiddleCenter,
                expandWidth: true,
                expandHeight: true);

            // Floating Frosted M3 Expressive Sheet (radius: 40px, deep ambient shadow)
            var sheetSdf = MaterialLayout.CreateSdfSurface(
                _sheetStage,
                "PauseFloatingSheet",
                MaterialTokens.GlassModalLow,
                radius: MaterialTokens.RadiusPauseShell,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f,
                shadowSoftness: 44f,
                shadowOffsetY: -20f,
                shadowAlpha: 0.68f,
                raycastTarget: true);
            var sheet = sheetSdf.rectTransform;
            MaterialLayout.SetLayout(sheet, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(
                sheet,
                spacing: 20f,
                padding: new RectOffset(44, 44, 34, 22),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            // 1. Top Adaptive Song & Session Header (Max 1-2 clean pills!)
            MountSheetHeader(sheet);

            MaterialLayout.CreateDivider(sheet, MaterialTokens.OutlineVariant, 1f);

            // 2. Main 2-Column Body (510px Left Pause Rail | Right Live Studio Mix & Key/Guitar Controls)
            var twoCol = MaterialLayout.CreateChild(sheet, "PauseTwoCol");
            MaterialLayout.SetLayout(twoCol, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(twoCol, spacing: 36f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            MountLeftPauseRail(twoCol);
            MountRightStudioControls(twoCol);

            // 3. Sheet Bottom Canonical 5-Fret Guitar Legend
            _footer = new FretFooterDock(height: 44f, padX: 4, transparent: true);
            _footer.Mount(sheet);
        }

        protected override void PlayScreenEntrance()
        {
            ResetScreenEntrance();
            if (MaterialMotion.ReducedMotion || !isActiveAndEnabled)
            {
                return;
            }

            if (_scrimGroup != null)
            {
                _scrimGroup.alpha = 0f;
                _scrimGroup.DOFade(1f, MaterialMotion.ModalScrimInSeconds)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_scrimGroup);
            }

            if (_sheetStage != null && _sheetStageGroup != null)
            {
                _sheetStageGroup.alpha = 0f;
                _sheetStage.localScale = new Vector3(0.96f, 0.96f, 1f);
                _sheetStage.anchoredPosition = new Vector2(0f, -18f);

                _sheetStageGroup.DOFade(1f, MaterialMotion.ModalCardInSeconds)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_sheetStageGroup);

                _sheetStage.DOScale(1f, MaterialMotion.ModalCardInSeconds)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_sheetStage);

                DOTween.To(
                        () => _sheetStage.anchoredPosition,
                        pos => _sheetStage.anchoredPosition = pos,
                        Vector2.zero,
                        MaterialMotion.ModalCardInSeconds)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_sheetStage);
            }
        }

        protected override void ResetScreenEntrance()
        {
            base.ResetScreenEntrance();

            if (_scrimGroup != null)
            {
                _scrimGroup.DOKill();
                _scrimGroup.alpha = 1f;
            }

            if (_sheetStageGroup != null)
            {
                _sheetStageGroup.DOKill();
                _sheetStageGroup.alpha = 1f;
            }

            if (_sheetStage != null)
            {
                _sheetStage.DOKill();
                _sheetStage.localScale = Vector3.one;
                _sheetStage.anchoredPosition = Vector2.zero;
            }
        }

        private void MountSheetHeader(RectTransform sheet)
        {
            var header = MaterialLayout.CreateChild(sheet, "SheetHeader");
            MaterialLayout.SetLayout(header, height: 80f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(header, spacing: 20f, align: TextAnchor.MiddleLeft);

            _songAlbumArt = MaterialLayout.CreateSdfArt(
                header,
                "PausedSongArt",
                radius: 18f,
                texture: V3AssetCache.GetFallbackAlbumTexture(),
                shadowSoftness: 16f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.42f);
            MaterialLayout.SetLayout(_songAlbumArt, width: 76f, height: 76f, flexW: 0f, flexH: 0f);

            var titleCol = MaterialLayout.CreateChild(header, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _modeKickerTxt = MaterialLayout.CreateText(titleCol, "PAUSED", 13.5f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _modeKickerTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_modeKickerTxt, height: 18f, flexW: 1f, flexH: 0f);

            _songTitleTxt = MaterialLayout.CreateDisplayText(titleCol, "Current Song", 34f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_songTitleTxt, height: MaterialLayout.SafeLineHeight(34f), flexW: 1f, flexH: 0f);

            _songMetaTxt = MaterialLayout.CreateText(titleCol, string.Empty, 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_songMetaTxt, height: 22f, flexW: 1f, flexH: 0f);

            // Right Header Pills (Max 1-2 meaningful badges!)
            var badgesCol = MaterialLayout.CreateChild(header, "BadgesHost");
            MaterialLayout.SetLayout(badgesCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(badgesCol, spacing: 10f, align: TextAnchor.MiddleRight);

            _tourWagerPill = new BadgePill(13.5f, 16, 7, MaterialTokens.RadiusFullPill);
            _tourWagerPill.Mount(badgesCol);
            _tourWagerPill.SetVisible(false);

            _contextBadgePill = new BadgePill(13.5f, 16, 7, MaterialTokens.RadiusFullPill);
            _contextBadgePill.Mount(badgesCol);
        }

        private void MountLeftPauseRail(RectTransform twoCol)
        {
            var leftCol = MaterialLayout.CreateChild(twoCol, "LeftPauseCol");
            MaterialLayout.SetLayout(leftCol, width: 510f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftCol, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _pauseSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = false,
                RowHeight = 66f,
                FocusedRowHeight = 76f,
                Spacing = 10f,
                TitleFontSize = 23f,
                FocusedTitleFontSize = 26f,
                SubtitleFontSize = 13.5f,
                RowRadius = 24,
                FocusedRowRadius = 28,
                RowPadX = 24,
                UnfocusedAlpha = 0.92f,
                UppercaseTitle = false,
                ShowFocusGoldArrowCta = true,
            });
            _pauseSpine.Mount(leftCol);
            _pauseSpine.ItemConfirmed += OnPauseOptionConfirmed;

            MaterialLayout.CreateSpacer(leftCol, flexH: true);

            // Adaptive Couch Co-Op / Online Bandmates Status Card (shown in V3-13B/C/D when >= 2 players/peers)
            _bandmatesCard = MaterialLayout.CreateSdfSurface(leftCol, "BandmatesStatusCard", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(_bandmatesCard, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_bandmatesCard, spacing: 8f, padding: new RectOffset(20, 20, 14, 14), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _bandmatesTitleTxt = MaterialLayout.CreateText(_bandmatesCard, "Active Bandmates", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold);
            MaterialLayout.SetLayout(_bandmatesTitleTxt, height: 19f, flexW: 1f, flexH: 0f);

            _bandmatesListHost = MaterialLayout.CreateChild(_bandmatesCard, "BandmatesList");
            MaterialLayout.SetLayout(_bandmatesListHost, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_bandmatesListHost, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            _bandmatesCard.gameObject.SetActive(false);
        }

        private void MountRightStudioControls(RectTransform twoCol)
        {
            var rightCol = MaterialLayout.CreateChild(twoCol, "RightStudioControls");
            MaterialLayout.SetLayout(rightCol, flexW: 1f, flexH: 1f, minW: 540f, minH: 0f);
            MaterialLayout.AddVLayout(rightCol, spacing: 11f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // -----------------------------------------------------------------
            // Card 1: Runtime Key Shift & Real Guitar Smart Capo
            // -----------------------------------------------------------------
            var keyCard = MaterialLayout.CreateSdfSurface(rightCol, "KeyShiftCard", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(keyCard, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(keyCard, spacing: 8f, padding: new RectOffset(22, 22, 13, 13), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var keyTopRow = MaterialLayout.CreateChild(keyCard, "KeyTopRow");
            MaterialLayout.SetLayout(keyTopRow, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(keyTopRow, spacing: 12f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(keyTopRow, "tune", 20f, MaterialTokens.Primary);
            var keyTxtCol = MaterialLayout.CreateChild(keyTopRow, "KeyTxtCol");
            MaterialLayout.SetLayout(keyTxtCol, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(keyTxtCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var kTitle = MaterialLayout.CreateText(keyTxtCol, "Runtime Key Shift", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(kTitle, height: 21f, flexW: 1f, flexH: 0f);
            _keyShiftStatusTxt = MaterialLayout.CreateText(keyTxtCol, "Original Key (0 st)", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_keyShiftStatusTxt, height: 18f, flexW: 1f, flexH: 0f);

            // Interactive Key Stepper (Host / Local)
            _keyStepControlsWrap = MaterialLayout.CreateSdfPill(keyTopRow, "KeyStepperPill", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(_keyStepControlsWrap, height: 40f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_keyStepControlsWrap, spacing: 8f, padding: new RectOffset(8, 8, 0, 0), align: TextAnchor.MiddleCenter);

            var kMinus = MaterialLayout.CreateSdfPill(_keyStepControlsWrap, "PauseKeyMinus", Color.clear, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(kMinus, width: 32f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(kMinus, align: TextAnchor.MiddleCenter);
            var kmTxt = MaterialLayout.CreateDisplayText(kMinus, "-", 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(kmTxt, width: 24f, height: 24f);
            MaterialLayout.MakeInteractive(kMinus, () => StepPendingKeyShift(-1));

            _keyShiftValueTxt = MaterialLayout.CreateDisplayText(_keyStepControlsWrap, "0 st", 17f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_keyShiftValueTxt, width: 64f, height: 24f, flexW: 0f, flexH: 0f);

            var kPlus = MaterialLayout.CreateSdfPill(_keyStepControlsWrap, "PauseKeyPlus", Color.clear, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(kPlus, width: 32f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(kPlus, align: TextAnchor.MiddleCenter);
            var kpTxt = MaterialLayout.CreateDisplayText(kPlus, "+", 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(kpTxt, width: 24f, height: 24f);
            MaterialLayout.MakeInteractive(kPlus, () => StepPendingKeyShift(1));

            // Read-only Lock Pill for V3-13D Online Guest
            _guestKeyLockedPill = MaterialLayout.CreateSdfPill(keyTopRow, "GuestKeyLockedPill", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(_guestKeyLockedPill, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_guestKeyLockedPill, spacing: 6f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(_guestKeyLockedPill, "lock", 15f, MaterialTokens.OnSurfaceVariant);
            var gkTxt = MaterialLayout.CreateText(_guestKeyLockedPill, "Synced to Host", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(gkTxt, height: 20f);
            _guestKeyLockedPill.gameObject.SetActive(false);

            // Smart Capo Sub-Row (shown when Real Guitar is active)
            _smartCapoRow = MaterialLayout.CreateChild(keyCard, "SmartCapoRow");
            MaterialLayout.SetLayout(_smartCapoRow, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_smartCapoRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            _smartCapoBannerTxt = MaterialLayout.CreateText(_smartCapoRow, "Keep Original Capo", 14f, MaterialTokens.OnPrimaryContainer, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_smartCapoBannerTxt, flexW: 1f, flexH: 0f);

            _smartCapoModeChipBg = MaterialLayout.CreateSdfPill(_smartCapoRow, "SmartCapoModeChip", MaterialTokens.PrimaryContainer, raycastTarget: true);
            MaterialLayout.SetLayout(_smartCapoModeChipBg, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_smartCapoModeChipBg, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _smartCapoModeChipTxt = MaterialLayout.CreateText(_smartCapoModeChipBg.rectTransform, "Keep Capo (Digital)", 13f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_smartCapoModeChipTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_smartCapoModeChipBg.rectTransform, ToggleSmartCapoMode);
            _smartCapoRow.gameObject.SetActive(false);

            _applyKeyRestartBtn = new FretActionButton(height: 46f, fontSize: 17f, padX: 22, expandWidth: true);
            _applyKeyRestartBtn.Mount(keyCard);
            _applyKeyRestartBtn.SetVisible(false);

            // -----------------------------------------------------------------
            // Card 2: Live Studio Mix & Calibration (Tactile M3 Sliders + Offset Steppers)
            // -----------------------------------------------------------------
            var mixCard = MaterialLayout.CreateSdfSurface(rightCol, "LiveAudioMixCard", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(mixCard, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(mixCard, spacing: 10f, padding: new RectOffset(22, 22, 13, 13), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Row A: Master Volume M3 Slider
            var mstRow = MaterialLayout.CreateChild(mixCard, "MasterVolRow");
            MaterialLayout.SetLayout(mstRow, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(mstRow, spacing: 14f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(mstRow, "volume_up", 20f, MaterialTokens.OnSurfaceVariant);
            var mstLbl = MaterialLayout.CreateText(mstRow, "Master Volume", 15.5f, MaterialTokens.OnSurface, FontWeight.SemiBold);
            MaterialLayout.SetLayout(mstLbl, width: 146f, height: 22f, flexW: 0f, flexH: 0f);

            _masterSlider = MaterialLayout.CreateSdfSlider(mstRow, "MasterVolSlider", 0f, 1f, 0.75f, OnMasterSliderChanged, trackHeight: 14f);

            _masterValTxt = MaterialLayout.CreateDisplayText(mstRow, "75%", 16f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_masterValTxt, width: 52f, height: 22f, flexW: 0f, flexH: 0f);

            // Row B: Singer / Vocals Volume M3 Slider + 1-Click Mute Singer Pill
            var vocRow = MaterialLayout.CreateChild(mixCard, "SingerVolRow");
            MaterialLayout.SetLayout(vocRow, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(vocRow, spacing: 14f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(vocRow, "mic", 20f, MaterialTokens.OnSurfaceVariant);
            var vocLbl = MaterialLayout.CreateText(vocRow, "Singer / Vocals", 15.5f, MaterialTokens.OnSurface, FontWeight.SemiBold);
            MaterialLayout.SetLayout(vocLbl, width: 146f, height: 22f, flexW: 0f, flexH: 0f);

            _vocalsSlider = MaterialLayout.CreateSdfSlider(vocRow, "SingerVolSlider", 0f, 1f, 1f, OnVocalsSliderChanged, trackHeight: 14f);

            _vocalsValTxt = MaterialLayout.CreateDisplayText(vocRow, "100%", 16f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_vocalsValTxt, width: 52f, height: 22f, flexW: 0f, flexH: 0f);

            _muteSingerBtnBg = MaterialLayout.CreateSdfPill(vocRow, "MuteSingerBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
            MaterialLayout.SetLayout(_muteSingerBtnBg, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_muteSingerBtnBg, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _muteSingerBtnTxt = MaterialLayout.CreateText(_muteSingerBtnBg.rectTransform, "Mute Singer", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_muteSingerBtnTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_muteSingerBtnBg.rectTransform, ToggleLiveSingerMute);

            // Row C: Online Bandmate Live Audio Connected Group (shown during Online Co-Op)
            _onlineLiveAudioRow = MaterialLayout.CreateChild(mixCard, "OnlineLiveAudioRow");
            MaterialLayout.SetLayout(_onlineLiveAudioRow, height: 40f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_onlineLiveAudioRow, spacing: 12f, align: TextAnchor.MiddleLeft);
            var rxLbl = MaterialLayout.CreateText(_onlineLiveAudioRow, "Bandmate Live Audio", 15f, MaterialTokens.OnSurface, FontWeight.SemiBold);
            MaterialLayout.SetLayout(rxLbl, flexW: 1f, flexH: 0f);
            _onlineLiveAudioGroupHost = MaterialLayout.CreateChild(_onlineLiveAudioRow, "LiveAudioConnectedHost");
            MaterialLayout.SetLayout(_onlineLiveAudioGroupHost, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_onlineLiveAudioGroupHost, align: TextAnchor.MiddleRight);
            _onlineLiveAudioRow.gameObject.SetActive(false);

            // Row D: Live Audio & Video Calibration Steppers (+/-5 ms, Zero Restart!)
            var calRow = MaterialLayout.CreateChild(mixCard, "LiveCalibrationRow");
            MaterialLayout.SetLayout(calRow, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(calRow, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _audioOffsetValTxt = MountCompactOffsetStepper(
                calRow,
                "AudioOffsetStepper",
                "Audio Offset",
                delta => StepLiveAudioOffset(delta));

            _videoOffsetValTxt = MountCompactOffsetStepper(
                calRow,
                "VideoOffsetStepper",
                "Video Offset",
                delta => StepLiveVideoOffset(delta));

            // -----------------------------------------------------------------
            // Card 3: Live Real Guitar Monitor & 0 ms Amp Tone Connected Group
            // -----------------------------------------------------------------
            _guitarMonitorCard = MaterialLayout.CreateSdfSurface(rightCol, "GuitarMonitorCard", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(_guitarMonitorCard, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_guitarMonitorCard, spacing: 9f, padding: new RectOffset(22, 22, 13, 13), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var gtrVolRow = MaterialLayout.CreateChild(_guitarMonitorCard, "GuitarVolRow");
            MaterialLayout.SetLayout(gtrVolRow, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(gtrVolRow, spacing: 14f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(gtrVolRow, "music_note", 20f, MaterialTokens.Primary);
            var gtrLbl = MaterialLayout.CreateText(gtrVolRow, "Guitar Monitor", 15.5f, MaterialTokens.OnSurface, FontWeight.SemiBold);
            MaterialLayout.SetLayout(gtrLbl, width: 146f, height: 22f, flexW: 0f, flexH: 0f);

            _guitarSlider = MaterialLayout.CreateSdfSlider(gtrVolRow, "GuitarVolSlider", 0f, LiveGuitarMonitorState.MAX_VOLUME, 0.8f, OnGuitarSliderChanged, trackHeight: 14f);

            _guitarVolTxt = MaterialLayout.CreateDisplayText(gtrVolRow, "80%", 16f, MaterialTokens.StageSage, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_guitarVolTxt, width: 52f, height: 22f, flexW: 0f, flexH: 0f);

            _muteGuitarBtnBg = MaterialLayout.CreateSdfPill(gtrVolRow, "MuteGuitarBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
            MaterialLayout.SetLayout(_muteGuitarBtnBg, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_muteGuitarBtnBg, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _muteGuitarBtnTxt = MaterialLayout.CreateText(_muteGuitarBtnBg.rectTransform, "Mute Guitar", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_muteGuitarBtnTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_muteGuitarBtnBg.rectTransform, ToggleLiveHearGuitar);

            var toneRow = MaterialLayout.CreateChild(_guitarMonitorCard, "AmpToneRow");
            MaterialLayout.SetLayout(toneRow, height: 40f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(toneRow, spacing: 12f, align: TextAnchor.MiddleLeft);

            var toneLbl = MaterialLayout.CreateText(toneRow, "0 ms Amp Tone", 15f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
            MaterialLayout.SetLayout(toneLbl, flexW: 1f, flexH: 0f);

            _ampToneConnectedHost = MaterialLayout.CreateChild(toneRow, "AmpToneConnectedGroup");
            MaterialLayout.SetLayout(_ampToneConnectedHost, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_ampToneConnectedHost, align: TextAnchor.MiddleRight);

            // Live Pitch & Capo Intonation Health Row (pluck any string while paused!)
            var pitchRow = MaterialLayout.CreateChild(_guitarMonitorCard, "LivePitchHealthRow");
            MaterialLayout.SetLayout(pitchRow, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(pitchRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(pitchRow, "straighten", 18f, MaterialTokens.Primary);
            _pausePitchHealthTxt = MaterialLayout.CreateText(pitchRow, "Live Tuner: Pluck any string to check intonation", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
            _pausePitchHealthTxt.richText = true;
            MaterialLayout.SetLayout(_pausePitchHealthTxt, height: 20f, flexW: 1f, flexH: 0f);

            _pauseAutoTrimBtnBg = MaterialLayout.CreateSdfPill(pitchRow, "PauseAutoTrimBtn", MaterialTokens.PrimaryContainer, raycastTarget: true);
            MaterialLayout.SetLayout(_pauseAutoTrimBtnBg, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_pauseAutoTrimBtnBg, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _pauseAutoTrimBtnTxt = MaterialLayout.CreateText(_pauseAutoTrimBtnBg.rectTransform, "Auto-Trim Capo", 12.5f, MaterialTokens.Primary, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_pauseAutoTrimBtnTxt, height: 18f);
            MaterialLayout.MakeInteractive(_pauseAutoTrimBtnBg.rectTransform, TogglePauseCapoAutoTrim);
            _pauseAutoTrimBtnBg.gameObject.SetActive(false);

            _guitarMonitorCard.gameObject.SetActive(false);

            // -----------------------------------------------------------------
            // Card 3B: Stage & Instrument Quick Options (No-Fail + Soloist Live Controls)
            // -----------------------------------------------------------------
            _stageOptionsCard = MaterialLayout.CreateSdfSurface(rightCol, "StageInstrumentOptionsCard", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(_stageOptionsCard, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_stageOptionsCard, spacing: 8f, padding: new RectOffset(22, 22, 12, 12), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var stageTopRow = MaterialLayout.CreateChild(_stageOptionsCard, "StageOptionsTopRow");
            MaterialLayout.SetLayout(stageTopRow, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(stageTopRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(stageTopRow, "tune", 18f, MaterialTokens.Primary);
            _stageOptionsTitleTxt = MaterialLayout.CreateText(stageTopRow, "Stage & Instrument Options", 15f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(_stageOptionsTitleTxt, height: 20f, flexW: 1f, flexH: 0f);

            _noFailPillBg = MaterialLayout.CreateSdfPill(stageTopRow, "NoFailModePill", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
            MaterialLayout.SetLayout(_noFailPillBg, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_noFailPillBg, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _noFailPillTxt = MaterialLayout.CreateText(_noFailPillBg.rectTransform, "No-Fail: Off", 13f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_noFailPillTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_noFailPillBg.rectTransform, CycleLiveNoFailMode);

            _instrumentControlsRow = MaterialLayout.CreateChild(_stageOptionsCard, "InstrumentControlsRow");
            MaterialLayout.SetLayout(_instrumentControlsRow, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_instrumentControlsRow, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            // -----------------------------------------------------------------
            // Card 4: Playback Speed Connected Group (Solo / Practice)
            // -----------------------------------------------------------------
            _speedCard = MaterialLayout.CreateSdfSurface(rightCol, "SpeedCard", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(_speedCard, height: 56f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_speedCard, spacing: 14f, padding: new RectOffset(22, 22, 0, 0), align: TextAnchor.MiddleLeft);

            var spdLbl = MaterialLayout.CreateText(_speedCard, "Playback Speed (Pitch-Locked)", 15.5f, MaterialTokens.OnSurface, FontWeight.SemiBold);
            MaterialLayout.SetLayout(spdLbl, flexW: 1f, flexH: 0f);

            _speedConnectedHost = MaterialLayout.CreateChild(_speedCard, "SpeedConnectedGroup");
            MaterialLayout.SetLayout(_speedConnectedHost, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_speedConnectedHost, align: TextAnchor.MiddleRight);
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            bool isPractice = GlobalVariables.State.IsPractice;
            bool isOnline = YARG.Online.OnlineSessionManager.IsOnline;
            bool isOnlineClient = YARG.Online.OnlineSessionManager.IsClient;
            int localPlayersCount = PlayerContainer.Players.Count(p => !p.Profile.IsBot);
            bool isLocalCouchCoop = !isOnline && localPlayersCount >= 2;
#if UNITY_EDITOR || YARG_DEV_BUILD
            if (QaForcedPauseVariant == 1) { isOnline = false; isOnlineClient = false; isLocalCouchCoop = false; }
            else if (QaForcedPauseVariant == 2) { isOnline = false; isOnlineClient = false; isLocalCouchCoop = true; localPlayersCount = Math.Max(2, localPlayersCount); }
            else if (QaForcedPauseVariant == 3) { isOnline = true; isOnlineClient = false; isLocalCouchCoop = false; }
            else if (QaForcedPauseVariant == 4) { isOnline = true; isOnlineClient = true; isLocalCouchCoop = false; }
#endif

            int audioCal = SettingsManager.Settings.AudioCalibration.Value;
            int transpose = _keyShift.ActiveSemitones;
            int pendingTranspose = _keyShift.PendingSemitones;
            bool hasPendingKey = _keyShift.HasPendingChange;
            int speedPct = Mathf.RoundToInt(GlobalVariables.State.SongSpeed * 100f);

            // Album Art
            if (song != null && (!_loadedSongHash.HasValue || !_loadedSongHash.Value.Equals(song.Hash)))
            {
                _loadedSongHash = song.Hash;
                var fallback = V3AssetCache.GetFallbackAlbumTexture();
                if (fallback != null)
                {
                    _songAlbumArt.texture = fallback;
                    _songAlbumArt.uvRect = new Rect(0f, 0f, 1f, 1f);
                    _songAlbumArt.color = Color.white;
                }
                if (_albumCts != null)
                {
                    _songAlbumArt.LoadAlbumCover(song, _albumCts.Token, 1f, fallback);
                }
            }

            // Adaptive Mode Header (V3-13A Solo, V3-13B Local Couch Co-Op, V3-13C Online Host, V3-13D Online Guest)
            if (isOnlineClient)
            {
                _modeKickerTxt.text = "ONLINE GUEST LIVE MENU";
                _contextBadgePill.Bind(new BadgePillProps(
                    $"Song Live {dot} Host Clock",
                    MaterialTokens.TertiaryContainer,
                    MaterialTokens.StageSage,
                    MaterialTokens.StageSage));
            }
            else if (isOnline)
            {
                int rtt = YARG.Online.OnlineSessionManager.GetMaxRemoteRttMs();
                _modeKickerTxt.text = "ONLINE HOST AUTHORITY PAUSE";
                _contextBadgePill.Bind(new BadgePillProps(
                    $"{YARG.Online.OnlineSessionManager.ConnectedPeerCount} Peers Synced {dot} {rtt} ms",
                    MaterialTokens.PrimaryContainer,
                    MaterialTokens.OnPrimaryContainer,
                    MaterialTokens.Primary));
            }
            else if (isLocalCouchCoop)
            {
                string leader = PlayerContainer.Players.FirstOrDefault(p => !p.Profile.IsBot) is { } p0
                    ? (AccountContainer.GetActiveAccount(p0.Profile.Id)?.DisplayName ?? p0.Profile.Name)
                    : "Leader";
                _modeKickerTxt.text = $"LOCAL COUCH CO-OP PAUSED {dot} {leader.ToUpperInvariant()}";
                _contextBadgePill.Bind(new BadgePillProps(
                    $"{localPlayersCount} Bandmates Seated",
                    MaterialTokens.PrimaryContainer,
                    MaterialTokens.OnPrimaryContainer));
            }
            else
            {
                _modeKickerTxt.text = isPractice ? $"PRACTICE STUDIO PAUSED {dot} {speedPct}% SPEED" : "GAMEPLAY PAUSED";
                _contextBadgePill.Bind(new BadgePillProps(
                    transpose == 0 ? "Original Key" : $"Key {transpose:+#;-#;0} st",
                    MaterialTokens.SurfaceContainerHigh,
                    MaterialTokens.OnSurface));
            }

            _songTitleTxt.text = song != null ? (song.Name.Original ?? "Current Song") : "Current Song";
            _songMetaTxt.text = song != null
                ? $"{song.Artist.Original} {dot} {song.Album.Original} {dot} Offset {audioCal:+#;-#;0} ms"
                : "Gameplay paused";

            // Single Clean Tour / Wager Alert Pill (if inside an active Tour or Wager gig)
            var session = TourSessionManager.ActiveSession;
            bool showTourAlert = session != null;
            bool isWager = session?.Gig.IsWager == true;
            if (session != null)
            {
                int songIdx = Math.Min(session.Outcomes.Count + 1, Math.Max(1, session.Songs.Count));
                string alertText = isWager
                    ? $"Wager {songIdx}/{session.Songs.Count} (${session.Gig.WagerBuyIn:N0})"
                    : $"Tour Gig {songIdx}/{session.Songs.Count}";
                _tourWagerPill.SetVisible(true);
                _tourWagerPill.Bind(new BadgePillProps(alertText, MaterialTokens.PrimaryContainer, MaterialTokens.Primary));
            }
#if UNITY_EDITOR || YARG_DEV_BUILD
            else if (!string.IsNullOrWhiteSpace(QaTourAlertName))
            {
                showTourAlert = true;
                isWager = true;
                _tourWagerPill.SetVisible(true);
                _tourWagerPill.Bind(new BadgePillProps(QaTourAlertName!, MaterialTokens.PrimaryContainer, MaterialTokens.Primary));
            }
#endif
            else
            {
                _tourWagerPill.SetVisible(false);
            }

            // Card 1: Runtime Key Shift & Smart Capo
            _keyStepControlsWrap.gameObject.SetActive(!isOnlineClient);
            _guestKeyLockedPill.gameObject.SetActive(isOnlineClient);
            _keyShiftStatusTxt.text = _keyShift.FormatCurrentVsPendingSummary();
            _keyShiftStatusTxt.color = hasPendingKey ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant;
            _keyShiftValueTxt.text = PauseKeyShiftController.FormatShortSemitones(pendingTranspose);

            BindSmartCapoBanner(song, pendingTranspose);

            string applyLabel = _keyShift.FormatApplyAndRestartLabel();
            bool showApplyBtn = hasPendingKey && !isOnlineClient;
            _applyKeyRestartBtn.SetVisible(showApplyBtn);
            if (showApplyBtn)
            {
                _applyKeyRestartBtn.Bind(new FretActionButtonProps(
                    applyLabel,
                    FretButtonVariant.PrimaryCyan,
                    null,
                    ApplyPendingKeyAndRestart,
                    iconName: "replay"));
            }

            // Card 2: Live Audio Mix Sliders & Live Calibration
            float mstVol = SettingsManager.Settings.MasterMusicVolume.Value;
            float vocVol = SettingsManager.Settings.VocalsVolume.Value;
            bool vocMuted = LiveVocalMixerState.IsMuted(vocVol);

            _suppressSliderCallback = true;
            _masterSlider.SetValueWithoutNotify(mstVol);
            _vocalsSlider.SetValueWithoutNotify(vocVol);
            _suppressSliderCallback = false;

            _masterValTxt.text = $"{Mathf.RoundToInt(mstVol * 100f)}%";
            _vocalsValTxt.text = LiveVocalMixerState.FormatPercentOrMuted(vocVol);
            _vocalsValTxt.color = vocMuted ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.OnSurface;

            _muteSingerBtnTxt.text = vocMuted ? "Unmute Singer" : "Mute Singer";
            _muteSingerBtnTxt.color = vocMuted ? MaterialTokens.OnPrimary : MaterialTokens.OnSurface;
            _muteSingerBtnBg.color = vocMuted ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHigh;

            if (_audioOffsetValTxt != null)
            {
                _audioOffsetValTxt.text = GameplayOvershellRules.FormatOffsetMs(audioCal);
            }
            if (_videoOffsetValTxt != null)
            {
                int videoCal = SettingsManager.Settings.VideoCalibration.Value;
                _videoOffsetValTxt.text = GameplayOvershellRules.FormatOffsetMs(videoCal);
            }

            // Online Live Audio Connected Group
            _onlineLiveAudioRow.gameObject.SetActive(isOnline);
            if (isOnline)
            {
                _onlineLiveAudioGroupHost.DestroyChildren();
                var curRx = SettingsManager.Settings.OnlineLiveAudioListenDefault.Value;
                var rxItems = new List<ConnectedButtonItem>
                {
                    new("Off", "Studio Stems", () => SetOnlineLiveAudioMode(YARG.Core.Networking.Protocol.LiveAudioListenMode.Off)),
                    new("Mix", "Mix 50%", () => SetOnlineLiveAudioMode(YARG.Core.Networking.Protocol.LiveAudioListenMode.Mix50)),
                    new("Live", "Live 100%", () => SetOnlineLiveAudioMode(YARG.Core.Networking.Protocol.LiveAudioListenMode.Live100)),
                };
                string activeRxId = curRx switch
                {
                    YARG.Core.Networking.Protocol.LiveAudioListenMode.Mix50 => "Mix",
                    YARG.Core.Networking.Protocol.LiveAudioListenMode.Live100 => "Live",
                    _ => "Off",
                };
                MaterialLayout.CreateConnectedButtonGroup(_onlineLiveAudioGroupHost, "LiveRxGroup", rxItems, activeRxId, height: 36f, fontSize: 13.5f, padX: 14);
            }

            // Card 3: Live Real Guitar Monitor & 0 ms Amp Tone Connected Group
            BindLiveGuitarMonitorCard();

            // Card 3B: Stage & Instrument Options (No-Fail + Soloist Live Instrument Controls)
            BindStageAndInstrumentOptionsCard(isOnline);

            // Card 4: Playback Speed Connected Group (shown in Solo / Practice when not Online)
            _speedCard.gameObject.SetActive(!isOnline);
            if (!isOnline)
            {
                _speedConnectedHost.DestroyChildren();
                int[] speeds = { 50, 75, 90, 100 };
                string activeSpdId = "100";
                var spdItems = new List<ConnectedButtonItem>(speeds.Length);
                foreach (int sp in speeds)
                {
                    if (Math.Abs(speedPct - sp) <= 3) activeSpdId = sp.ToString();
                    int capturedSpd = sp;
                    spdItems.Add(new ConnectedButtonItem(sp.ToString(), $"{sp}%", () =>
                    {
                        if (isPractice)
                        {
                            GlobalVariables.State.SongSpeed = capturedSpd / 100f;
                            RefreshScreen();
                        }
                    }));
                }
                MaterialLayout.CreateConnectedButtonGroup(_speedConnectedHost, "SpeedGroup", spdItems, activeSpdId, height: 36f, fontSize: 14f, padX: 16);
            }

            // Left Bandmates / Online Peers Card
            BindBandmatesStatusCard(isOnline, isLocalCouchCoop, dot);

            // Left Primary Pause Action Rail
            string quitTitle = isOnlineClient
                ? "Leave Online Band"
                : isOnline
                    ? (isWager && session != null ? $"Abort Online Wager (-${session.Gig.WagerBuyIn:N0})" : "Return Band to Lobby")
                    : isWager && session != null
                        ? $"Abort Wager (-${session.Gig.WagerBuyIn:N0})"
                        : isWager
                            ? "Abort Wager (-$500)"
                            : "Quit to Menu";

            int prevIdx = _pauseSpine.FocusedIndex;
            var spineRows = new List<SpineRowProps>(6);
            if (isOnlineClient)
            {
                spineRows.Add(new SpineRowProps { Id = "resume", IconName = "play_arrow", Title = "Close Local Menu", Subtitle = "Return to live Host-clocked song" });
                spineRows.Add(new SpineRowProps { Id = "quick_settings", IconName = "tune", Title = "Quick Audio & Offset", Subtitle = $"Audio Calibration {audioCal:+#;-#;0} ms" });
                spineRows.Add(new SpineRowProps { Id = "quit", IconName = "logout", Title = quitTitle, Subtitle = "Disconnect from online band session" });
            }
            else if (isOnline)
            {
                spineRows.Add(new SpineRowProps { Id = "resume", IconName = "play_arrow", Title = "Resume Band", Subtitle = "Synced countdown across all peers" });
                spineRows.Add(new SpineRowProps { Id = "quick_settings", IconName = "tune", Title = "Quick Audio & Offset", Subtitle = $"Audio Calibration {audioCal:+#;-#;0} ms" });
                spineRows.Add(new SpineRowProps { Id = "restart", IconName = "replay", Title = "Restart Band Song", Subtitle = "Restarts song for all connected bandmates" });
                spineRows.Add(new SpineRowProps { Id = "quit", IconName = "logout", Title = quitTitle, Subtitle = showTourAlert ? "Forfeits active gig progress" : "Return everyone to Online Band Room" });
            }
            else
            {
                if (hasPendingKey)
                {
                    spineRows.Add(new SpineRowProps
                    {
                        Id = "apply_key_restart",
                        IconName = "replay",
                        Title = applyLabel,
                        Subtitle = "Saves new per-song key and restarts cleanly",
                    });
                }
                spineRows.Add(new SpineRowProps { Id = "resume", IconName = "play_arrow", Title = "Resume Song", Subtitle = "Continue playing right where you paused" });
                spineRows.Add(new SpineRowProps { Id = "quick_settings", IconName = "tune", Title = "Quick Audio & Offset", Subtitle = $"Audio Calibration {audioCal:+#;-#;0} ms" });
                spineRows.Add(new SpineRowProps { Id = "restart", IconName = "replay", Title = "Restart Song", Subtitle = hasPendingKey ? "Restart keeping active key" : "Start song over from the beginning" });
                spineRows.Add(new SpineRowProps { Id = "practice", IconName = "school", Title = isPractice ? "Exit Practice Mode" : "Practice Section", Subtitle = "Select sections and loop tricky riffs" });
                spineRows.Add(new SpineRowProps { Id = "quit", IconName = "logout", Title = quitTitle, Subtitle = showTourAlert ? "Forfeits current Tour/Wager gig" : "Return to library" });
            }

            _pauseSpine.Bind(spineRows);
            _pauseSpine.SetFocusedIndex(Mathf.Clamp(prevIdx, 0, spineRows.Count - 1), notify: false, scrollToFocused: false);

            _footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Select", OnFretGreen),
                    new FretHintItem(MaterialTokens.FretRedFill, "Resume", OnFretRed),
                    new FretHintItem(MaterialTokens.FretYellowFill, hasPendingKey && !isOnlineClient ? "Apply Key" : "Restart", OnFretYellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Quick Audio", OnFretBlue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Practice", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        private void BindBandmatesStatusCard(bool isOnline, bool isLocalCouchCoop, string dot)
        {
            if (!isOnline && !isLocalCouchCoop)
            {
                _bandmatesCard.gameObject.SetActive(false);
                return;
            }

            _bandmatesCard.gameObject.SetActive(true);
            _bandmatesListHost.DestroyChildren();

            if (isOnline)
            {
                var peers = YARG.Online.OnlineSessionManager.GetAllPeerSummaries();
#if UNITY_EDITOR || YARG_DEV_BUILD
                if (peers.Count == 0 && (QaForcedPauseVariant == 3 || QaForcedPauseVariant == 4))
                {
                    _bandmatesTitleTxt.text = "Online Session (3 Connected)";
                    string[] simTags = { "Alex Mercer (Host)", "Session Lead (14 ms)", "Studio Vox (18 ms)" };
                    for (int si = 0; si < simTags.Length; si++)
                    {
                        var chip = MaterialLayout.CreateSdfPill(_bandmatesListHost, $"SimPeer_{si}", MaterialTokens.SurfaceContainerHigh).rectTransform;
                        MaterialLayout.SetLayout(chip, height: 32f, flexW: 0f, flexH: 0f);
                        MaterialLayout.AddHLayout(chip, spacing: 6f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
                        MaterialLayout.CreateStatusDot(chip, MaterialTokens.StageSage, size: 7f);
                        var txt = MaterialLayout.CreateText(chip, simTags[si], 13f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: true);
                        MaterialLayout.SetLayout(txt, height: 18f);
                    }
                    return;
                }
#endif
                _bandmatesTitleTxt.text = $"Online Session ({peers.Count} Connected)";
                foreach (var peer in peers)
                {
                    var chip = MaterialLayout.CreateSdfPill(_bandmatesListHost, $"Peer_{peer.PeerId}", MaterialTokens.SurfaceContainerHigh).rectTransform;
                    MaterialLayout.SetLayout(chip, height: 32f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(chip, spacing: 6f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
                    MaterialLayout.CreateStatusDot(chip, MaterialTokens.StageSage, size: 7f);
                    string tag = peer.PeerId == 0 ? $"{peer.DisplayName} (Host)" : $"{peer.DisplayName} ({peer.RttMs} ms)";
                    var txt = MaterialLayout.CreateText(chip, tag, 13f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: true);
                    MaterialLayout.SetLayout(txt, height: 18f);
                }
            }
            else
            {
                var seated = PlayerContainer.Players.Where(p => !p.Profile.IsBot).ToList();
                _bandmatesTitleTxt.text = $"Seated Couch Lineup ({seated.Count} Players)";
                foreach (var p in seated)
                {
                    var acc = AccountContainer.GetActiveAccount(p.Profile.Id);
                    var chip = MaterialLayout.CreateSdfPill(_bandmatesListHost, $"Seat_{p.Profile.Name}", MaterialTokens.SurfaceContainerHigh).rectTransform;
                    MaterialLayout.SetLayout(chip, height: 32f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(chip, spacing: 6f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
                    var txt = MaterialLayout.CreateText(chip, $"{acc?.DisplayName ?? p.Profile.Name} {dot} {p.Profile.CurrentInstrument}", 13f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: true);
                    MaterialLayout.SetLayout(txt, height: 18f);
                }
            }
        }

        protected override void OnNavigateVertical(int delta) => _pauseSpine.MoveFocus(delta);
        protected override void OnNavigateHorizontal(int delta) => StepPendingKeyShift(delta);
        protected override void OnFretGreen() => _pauseSpine.ConfirmFocused();
        protected override void OnFretRed() => ResumeKeepingActiveKey();
        protected override void OnFretYellow()
        {
            if (_keyShift.HasPendingChange && !YARG.Online.OnlineSessionManager.IsClient)
            {
                ApplyPendingKeyAndRestart();
                return;
            }

            Manager?.Restart();
        }
        protected override void OnFretBlue() => Manager?.PushMenu(PauseMenuManager.Menu.QuickSettings);
        protected override void OnFretOrange()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("Practice Mode is disabled during Online Co-Op.");
                return;
            }
            if (GlobalVariables.State.IsPractice)
            {
                Manager?.PushMenu(PauseMenuManager.Menu.SelectSections);
            }
            else if (GameplayManager != null)
            {
                GlobalVariables.State.IsPractice = true;
                Manager?.Restart();
            }
        }

        private void StepPendingKeyShift(int delta)
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("Key Shift is locked mid-song during Online Co-Op. Adjust it in Pre-Song Lobby.");
                return;
            }
            bool wasPending = _keyShift.HasPendingChange;
            _keyShift.StepPending(delta);

            if (!wasPending && _keyShift.HasPendingChange)
            {
                _pauseSpine.SetFocusedIndex(0, notify: false, scrollToFocused: false);
            }
            else if (wasPending && !_keyShift.HasPendingChange)
            {
                _pauseSpine.SetFocusedIndex(0, notify: false, scrollToFocused: false);
            }

            RefreshScreen();
            MaterialMotion.PulseValueText(_keyShiftValueTxt);
        }

        private void ApplyPendingKeyAndRestart()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                return;
            }
            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            int applied = _keyShift.CommitPendingForRestart(semitones =>
            {
                if (song != null)
                {
                    SongTransposeContainer.SetTransposeSemitones(
                        song.Hash.ToString(),
                        semitones,
                        song.RealGuitarDefaultTranspose);
                }
            });

            if (SettingsManager.Settings != null)
            {
                SettingsManager.Settings.RealGuitarSmartCapoSubtraction.Value = _keyShift.PendingSmartCapo;
                SettingsManager.SaveSettings();
            }

            Manager?.ApplyTransposeAndRestart(applied);
        }

        private void ResumeKeepingActiveKey()
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                gameObject.SetActive(false);
                return;
            }

            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            int active = _keyShift.SyncOnResume(semitones =>
            {
                if (song != null)
                {
                    SongTransposeContainer.SetTransposeSemitones(
                        song.Hash.ToString(),
                        semitones,
                        song.RealGuitarDefaultTranspose);
                }
            });

            Manager?.ResumeWithSyncedTranspose(active);
        }

        private void SetOnlineLiveAudioMode(YARG.Core.Networking.Protocol.LiveAudioListenMode mode)
        {
            SettingsManager.Settings.OnlineLiveAudioListenDefault.Value = mode;
            SettingsManager.SaveSettings();
            GameplayManager?.OnlineCoordinator?.ApplyLiveAudioListenModeToAllRemoteSeats(mode);
            RefreshScreen();
        }

        private void OnMasterSliderChanged(float val)
        {
            if (_suppressSliderCallback) return;
            float clamped = Mathf.Clamp01(val);
            SettingsManager.Settings.MasterMusicVolume.Value = clamped;
            GlobalAudioHandler.SetMasterVolume(clamped);
            SettingsManager.SaveSettings();
            _masterValTxt.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
        }

        private void OnVocalsSliderChanged(float val)
        {
            if (_suppressSliderCallback) return;
            ApplyLiveVocalsVolume(val);
        }

        private void OnGuitarSliderChanged(float val)
        {
            if (_suppressSliderCallback) return;
            bool hear = val > 0.01f;
            ApplyLiveGuitarMonitorState(hear, val);
        }

        private ProGuitarPlayer? FindActiveProGuitarPlayer()
        {
            if (GameplayManager?.Players == null)
            {
                return null;
            }

            for (int i = 0; i < GameplayManager.Players.Count; i++)
            {
                if (GameplayManager.Players[i] is ProGuitarPlayer pg && !pg.IsBot && !pg.Player.IsRemote)
                {
                    return pg;
                }
            }

            return null;
        }

        private void BindSmartCapoBanner(SongEntry? song, int pendingTranspose)
        {
            var rgPlayer = FindActiveProGuitarPlayer();
            bool hasSeatedRg = rgPlayer != null ||
                PlayerContainer.Players.Any(p => !p.Profile.IsBot && p.Profile.GameMode == GameMode.ProGuitar);

            RealGuitarArrangement? arr = rgPlayer?.ActiveArrangement;
            if (arr == null && hasSeatedRg && song != null)
            {
                arr = TryLoadFirstGuitarArrangement(song);
            }

            if (!hasSeatedRg)
            {
                _smartCapoRow.gameObject.SetActive(false);
                return;
            }

            _smartCapoRow.gameObject.SetActive(true);
            bool keepStandard = SettingsManager.Settings?.RealGuitarKeepStandardTuning?.Value ?? true;
            bool smartCapo = _keyShift.PendingSmartCapo;
            var plan = RealGuitarTranspose.ComputeForArrangement(arr, pendingTranspose, keepStandard, smartCapo);

            _smartCapoBannerTxt.text = plan.FormatPlainEnglishBanner();
            _smartCapoModeChipTxt.text = plan.FormatModeLabel();
            _smartCapoModeChipTxt.color = smartCapo ? MaterialTokens.OnPrimary : MaterialTokens.OnPrimaryContainer;
            _smartCapoModeChipBg.color = smartCapo ? MaterialTokens.Primary : MaterialTokens.PrimaryContainer;
        }

        private static RealGuitarArrangement? TryLoadFirstGuitarArrangement(SongEntry song)
        {
            var link = song.TryLoadRealGuitarLink();
            if (link == null || string.IsNullOrEmpty(link.SourcePath) || !System.IO.File.Exists(link.SourcePath))
            {
                return null;
            }

            try
            {
                var allArrs = RealGuitarArrangementFile.Load(link.SourcePath);
                string? targetName = !string.IsNullOrEmpty(link.Guitar) ? link.Guitar : link.Rhythm;
                RealGuitarArrangement? arr = !string.IsNullOrEmpty(targetName)
                    ? RealGuitarLink.FindArrangement(allArrs, targetName!)
                    : null;
                return arr ?? allArrs.FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        private void ToggleSmartCapoMode()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("Smart Capo mode is locked mid-song during Online Co-Op. Adjust it in Pre-Song Lobby.");
                return;
            }

            bool wasPending = _keyShift.HasPendingChange;
            bool next = _keyShift.TogglePendingSmartCapo();
            if (SettingsManager.Settings != null)
            {
                SettingsManager.Settings.RealGuitarSmartCapoSubtraction.Value = next;
                SettingsManager.SaveSettings();
            }

            if (!wasPending && _keyShift.HasPendingChange)
            {
                _pauseSpine.SetFocusedIndex(0, notify: false, scrollToFocused: false);
            }

            RefreshScreen();
        }

        private void ToggleLiveSingerMute()
        {
            float cur = SettingsManager.Settings.VocalsVolume.Value;
            float next = _vocalMixer.ToggleMuteVocals(cur);
            ApplyLiveVocalsVolume(next);
        }

        private void ApplyLiveVocalsVolume(float volume)
        {
            float clamped = Mathf.Clamp01(volume);
            SettingsManager.Settings.VocalsVolume.Value = clamped;
            GlobalAudioHandler.SetVolumeSetting(SongStem.Vocals, clamped);
            SettingsManager.SaveSettings();
            RefreshScreen();
        }

        private bool HasActiveRealGuitarPlayer(out ProGuitarPlayer? firstRgPlayer)
        {
            firstRgPlayer = FindActiveProGuitarPlayer();
            if (firstRgPlayer != null)
            {
                return true;
            }
#if UNITY_EDITOR || YARG_DEV_BUILD
            if (QaForceRealGuitarCard)
            {
                return true;
            }
#endif

            return PlayerContainer.Players.Any(p => !p.Profile.IsBot && !p.IsRemote && p.Profile.GameMode == GameMode.ProGuitar);
        }

        private bool ResolveCurrentHearGuitar(ProGuitarPlayer? rgPlayer)
        {
            if (rgPlayer != null)
            {
                return rgPlayer.IsHearingGuitar;
            }

            return SettingsManager.Settings?.RealGuitarHearGuitar?.Value ?? false;
        }

        private void BindLiveGuitarMonitorCard()
        {
            bool showGuitarCard = HasActiveRealGuitarPlayer(out var rgPlayer);
            _guitarMonitorCard.gameObject.SetActive(showGuitarCard);
            if (!showGuitarCard || SettingsManager.Settings == null)
            {
                return;
            }

            bool hearGuitar = ResolveCurrentHearGuitar(rgPlayer);
            float gtrVol = SettingsManager.Settings.RealGuitarVolume.Value;
            var tone = SettingsManager.Settings.RealGuitarMonitorTone.Value;
            bool audible = LiveGuitarMonitorState.IsAudible(hearGuitar, gtrVol);

            _suppressSliderCallback = true;
            _guitarSlider.SetValueWithoutNotify(hearGuitar ? gtrVol : 0f);
            _suppressSliderCallback = false;

            _guitarVolTxt.text = LiveGuitarMonitorState.FormatVolumePill(hearGuitar, gtrVol);
            _guitarVolTxt.color = audible ? MaterialTokens.StageSage : MaterialTokens.ErrorWarmCrimson;

            _muteGuitarBtnTxt.text = audible ? "Mute Guitar" : "Unmute Guitar";
            _muteGuitarBtnTxt.color = audible ? MaterialTokens.OnSurface : MaterialTokens.OnPrimary;
            _muteGuitarBtnBg.color = audible ? MaterialTokens.SurfaceContainerHigh : MaterialTokens.Primary;

            // M3 Expressive Connected Button Group: Dry | Clean Amp | Crunch | Acoustic
            _ampToneConnectedHost.DestroyChildren();
            var tones = new (RealGuitarMonitorTone Mode, string Label)[]
            {
                (RealGuitarMonitorTone.Dry, "Dry"),
                (RealGuitarMonitorTone.CleanAmp, "Clean Amp"),
                (RealGuitarMonitorTone.Crunch, "Crunch"),
                (RealGuitarMonitorTone.Acoustic, "Acoustic"),
            };
            var items = new List<ConnectedButtonItem>(tones.Length);
            foreach (var t in tones)
            {
                var captured = t.Mode;
                items.Add(new ConnectedButtonItem(t.Mode.ToString(), t.Label, () => SetLiveGuitarTone(captured)));
            }
            MaterialLayout.CreateConnectedButtonGroup(_ampToneConnectedHost, "AmpToneGroup", items, tone.ToString(), height: 36f, fontSize: 13.5f, padX: 15);
            UpdateLivePausePitchReadout();
        }

        private void UpdateLivePausePitchReadout()
        {
            if (_guitarMonitorCard == null || !_guitarMonitorCard.gameObject.activeSelf || _pausePitchHealthTxt == null)
            {
                return;
            }

            var rgPlayer = FindActiveProGuitarPlayer();
            if (rgPlayer == null || rgPlayer.Listener == null)
            {
                _pausePitchHealthTxt.text = "Live Pitch Check: Ready when guitar cable is active";
                _pauseAutoTrimBtnBg.gameObject.SetActive(false);
                return;
            }

            int effCapo = rgPlayer.ActiveTransposePlan.EffectiveCapo;
            double activeTrim = rgPlayer.ActiveCapoTrimCents;
            double heardMidi = rgPlayer.Listener.TunerMidi;
            double rollingBias = rgPlayer.Listener.RollingCentsBias;
            int rollingSamples = rgPlayer.Listener.RollingPitchSampleCount;

            if (double.IsFinite(heardMidi))
            {
                int nearest = (int) Math.Round(heardMidi);
                double rawCents = (heardMidi - nearest) * 100.0;
                double effectiveCents = effCapo > 0 ? rawCents - activeTrim : rawCents;
                int rc = (int) Math.Round(effectiveCents);
                string noteName = $"{PauseNoteNames[((nearest % 12) + 12) % 12]}{nearest / 12 - 1}";
                string colorHex = Math.Abs(rc) <= 15 ? "#7FD6A0" : (Math.Abs(rc) > 25 ? "#F26D63" : "#F5BC4E");
                string trimSuffix = effCapo > 0 && Math.Abs(activeTrim) >= 1.0 ? $" (Trim {activeTrim:+0;-0}c)" : string.Empty;
                _pausePitchHealthTxt.text = $"Live Pitch: <b>{noteName}</b> <color={colorHex}>({rc:+0;-0;0}c)</color>{trimSuffix}";
                if (effCapo > 0 && Math.Abs(rawCents) >= 6.0)
                {
                    _pauseSuggestedTrimCents = RealGuitarTranspose.ClampCapoTrimCents(Math.Round(rawCents));
                }
            }
            else if (rollingSamples >= 3)
            {
                int rb = (int) Math.Round(rollingBias);
                string colorHex = Math.Abs(rb) <= 15 ? "#7FD6A0" : "#F5BC4E";
                string trimPart = effCapo > 0 && Math.Abs(activeTrim) >= 1.0 ? $" \u00B7 Trim {activeTrim:+0;-0}c" : string.Empty;
                _pausePitchHealthTxt.text = $"In-Song Pitch Health: <color={colorHex}>{rb:+0;-0;0}c avg</color>{trimPart} (pluck string to test)";
                if (effCapo > 0 && Math.Abs(rollingBias) >= 6.0 && Math.Abs(activeTrim) < 1.0)
                {
                    _pauseSuggestedTrimCents = RealGuitarTranspose.ClampCapoTrimCents(Math.Round(rollingBias));
                }
            }
            else
            {
                string trimPart = effCapo > 0 && Math.Abs(activeTrim) >= 1.0 ? $" (Active Trim {activeTrim:+0;-0}c)" : string.Empty;
                _pausePitchHealthTxt.text = $"Live Tuner: Pluck any string to check pitch{trimPart}";
            }

            if (effCapo > 0)
            {
                if (Math.Abs(activeTrim) >= 1.0)
                {
                    _pauseAutoTrimBtnBg.gameObject.SetActive(true);
                    _pauseAutoTrimBtnBg.color = MaterialTokens.SurfaceContainerHigh;
                    _pauseAutoTrimBtnTxt.color = MaterialTokens.OnSurface;
                    _pauseAutoTrimBtnTxt.text = $"Reset Trim ({activeTrim:+0;-0}c)";
                }
                else if (Math.Abs(_pauseSuggestedTrimCents) >= 6.0)
                {
                    _pauseAutoTrimBtnBg.gameObject.SetActive(true);
                    _pauseAutoTrimBtnBg.color = MaterialTokens.PrimaryContainer;
                    _pauseAutoTrimBtnTxt.color = MaterialTokens.Primary;
                    _pauseAutoTrimBtnTxt.text = $"Auto-Trim Capo ({_pauseSuggestedTrimCents:+0;-0}c)";
                }
                else
                {
                    _pauseAutoTrimBtnBg.gameObject.SetActive(false);
                }
            }
            else
            {
                _pauseAutoTrimBtnBg.gameObject.SetActive(false);
            }
        }

        private void TogglePauseCapoAutoTrim()
        {
            var rgPlayer = FindActiveProGuitarPlayer();
            if (rgPlayer == null || rgPlayer.ActiveTransposePlan.EffectiveCapo <= 0)
            {
                return;
            }

            if (Math.Abs(rgPlayer.ActiveCapoTrimCents) >= 1.0)
            {
                rgPlayer.SetCapoTrimCents(0.0);
                _pauseSuggestedTrimCents = 0.0;
            }
            else if (Math.Abs(_pauseSuggestedTrimCents) >= 1.0)
            {
                rgPlayer.SetCapoTrimCents(_pauseSuggestedTrimCents);
            }
            UpdateLivePausePitchReadout();
        }

        private void ApplyLiveGuitarMonitorState(bool hearGuitar, float volume)
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            float clamped = Mathf.Clamp(volume, 0f, LiveGuitarMonitorState.MAX_VOLUME);
            SettingsManager.Settings.RealGuitarVolume.Value = clamped;
            SettingsManager.Settings.RealGuitarHearGuitar.Value = hearGuitar;

            if (GameplayManager?.Players != null)
            {
                for (int i = 0; i < GameplayManager.Players.Count; i++)
                {
                    if (GameplayManager.Players[i] is ProGuitarPlayer pg && !pg.IsBot && !pg.Player.IsRemote)
                    {
                        pg.SetMonitorVolume(clamped);
                        pg.SetHearGuitar(hearGuitar);
                    }
                }
            }

            SettingsManager.SaveSettings();
            RefreshScreen();
        }

        private void ToggleLiveHearGuitar()
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            HasActiveRealGuitarPlayer(out var rgPlayer);
            bool curHear = ResolveCurrentHearGuitar(rgPlayer);
            float curVol = SettingsManager.Settings.RealGuitarVolume.Value;
            var (nextHear, nextVol) = _guitarMixer.ToggleHearGuitar(curHear, curVol);
            ApplyLiveGuitarMonitorState(nextHear, nextVol);
        }

        private void SetLiveGuitarTone(RealGuitarMonitorTone nextTone)
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            SettingsManager.Settings.RealGuitarMonitorTone.Value = nextTone;

            if (GameplayManager?.Players != null)
            {
                for (int i = 0; i < GameplayManager.Players.Count; i++)
                {
                    if (GameplayManager.Players[i] is ProGuitarPlayer pg && !pg.IsBot && !pg.Player.IsRemote)
                    {
                        pg.SetMonitorTone(nextTone);
                    }
                }
            }

            SettingsManager.SaveSettings();
            RefreshScreen();
        }

        private TextMeshProUGUI MountCompactOffsetStepper(
            Transform parent,
            string name,
            string title,
            Action<int> onStep)
        {
            var container = MaterialLayout.CreateChild(parent, name);
            MaterialLayout.SetLayout(container, height: 36f, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddHLayout(container, spacing: 8f, align: TextAnchor.MiddleLeft);

            var lbl = MaterialLayout.CreateText(container, title, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
            MaterialLayout.SetLayout(lbl, height: 20f, flexW: 1f, flexH: 0f, minW: 0f);

            var pill = MaterialLayout.CreateSdfPill(container, $"{name}_Pill", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(pill, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(pill, spacing: 4f, padding: new RectOffset(6, 6, 0, 0), align: TextAnchor.MiddleCenter);

            var minusBtn = MaterialLayout.CreateSdfPill(pill, "Minus", Color.clear, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(minusBtn, width: 28f, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(minusBtn, align: TextAnchor.MiddleCenter);
            var minusTxt = MaterialLayout.CreateDisplayText(minusBtn, "-", 18f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(minusTxt, width: 22f, height: 22f);
            MaterialLayout.MakeInteractive(minusBtn, () => onStep(-1));

            var valTxt = MaterialLayout.CreateDisplayText(pill, "0 ms", 13.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(valTxt, width: 66f, height: 20f, flexW: 0f, flexH: 0f);

            var plusBtn = MaterialLayout.CreateSdfPill(pill, "Plus", Color.clear, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(plusBtn, width: 28f, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusBtn, align: TextAnchor.MiddleCenter);
            var plusTxt = MaterialLayout.CreateDisplayText(plusBtn, "+", 18f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(plusTxt, width: 22f, height: 22f);
            MaterialLayout.MakeInteractive(plusBtn, () => onStep(1));

            return valTxt;
        }

        private void StepLiveAudioOffset(int delta)
        {
            if (SettingsManager.Settings == null || delta == 0)
            {
                return;
            }

            int next = GameplayOvershellRules.StepCalibrationMs(SettingsManager.Settings.AudioCalibration.Value, delta);
            SettingsManager.Settings.AudioCalibration.Value = next;
            GameplayManager?.UpdateCalibration();
            SettingsManager.SaveSettings();
            RefreshScreen();
            MaterialMotion.PulseValueText(_audioOffsetValTxt);
        }

        private void StepLiveVideoOffset(int delta)
        {
            if (SettingsManager.Settings == null || delta == 0)
            {
                return;
            }

            int next = GameplayOvershellRules.StepCalibrationMs(SettingsManager.Settings.VideoCalibration.Value, delta);
            SettingsManager.Settings.VideoCalibration.Value = next;
            GameplayManager?.UpdateCalibration();
            SettingsManager.SaveSettings();
            RefreshScreen();
            MaterialMotion.PulseValueText(_videoOffsetValTxt);
        }

        private void CycleLiveNoFailMode()
        {
            if (GameplayManager == null)
            {
                return;
            }

            GameplayOvershellMenuBuilder.StepNoFailLive(GameplayManager, 1);
            RefreshScreen();
        }

        private BasePlayer? FindPrimaryLocalPlayer()
        {
            if (GameplayManager?.Players == null)
            {
                return null;
            }

            BasePlayer? firstBotFallback = null;
            for (int i = 0; i < GameplayManager.Players.Count; i++)
            {
                var p = GameplayManager.Players[i];
                if (p.IsActive && !p.Player.IsRemote)
                {
                    if (!p.IsBot)
                    {
                        return p;
                    }
                    firstBotFallback ??= p;
                }
            }

            return firstBotFallback;
        }

        private void BindStageAndInstrumentOptionsCard(bool isOnline)
        {
            if (_stageOptionsCard == null || SettingsManager.Settings == null)
            {
                return;
            }

            var primaryPlayer = FindPrimaryLocalPlayer();
            bool isReplay = GameplayManager?.IsReplay == true;
            bool isPractice = GameplayManager?.IsPractice == true;

            if (isReplay)
            {
                _stageOptionsCard.gameObject.SetActive(false);
                return;
            }

            _stageOptionsCard.gameObject.SetActive(true);

            // Card Title
            if (primaryPlayer != null)
            {
                string instTitle = GameplayOvershellRules.ResolveInstrumentOptionsLabel(
                    primaryPlayer.Player.Profile.GameMode,
                    primaryPlayer.Player.Profile.CurrentInstrument);
                _stageOptionsTitleTxt.text = $"Stage & {instTitle}";
            }
            else
            {
                _stageOptionsTitleTxt.text = "Stage Options";
            }

            // No-Fail Pill
            bool canToggleNoFail = GameplayOvershellRules.CanToggleNoFailInOvershell(
                isOnline,
                isReplay,
                isPractice,
                TourSessionManager.IsActiveGigForcingFail);
            int noFailMode = isOnline && YARG.Online.OnlineSessionManager.ActiveRunCommand != null
                ? YARG.Online.OnlineSessionManager.ActiveRunCommand.NoFailMode
                : (int) SettingsManager.Settings.NoFail.Value;
            _noFailPillTxt.text = GameplayOvershellMenuBuilder.FormatLiveNoFailLabel(isOnline);
            bool noFailOn = noFailMode != GameplayOvershellRules.NO_FAIL_OFF && !TourSessionManager.IsActiveGigForcingFail;
            _noFailPillBg.color = !canToggleNoFail
                ? MaterialTokens.SurfaceContainerLow
                : (noFailOn ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh);
            _noFailPillTxt.color = !canToggleNoFail
                ? MaterialTokens.OnSurfaceVariant
                : (noFailOn ? MaterialTokens.Primary : MaterialTokens.OnSurface);

            // Dynamic Instrument-Specific Controls Row
            _instrumentControlsRow.DestroyChildren();
            int added = 0;

            if (primaryPlayer is TrackPlayer tp)
            {
                if (tp.CanAdjustNoteSpeed)
                {
                    MountInlineStepperPill(
                        _instrumentControlsRow,
                        "Speed",
                        GameplayOvershellRules.FormatNoteSpeedValue(tp.Player.Profile.NoteSpeed),
                        delta =>
                        {
                            tp.StepLiveNoteSpeed(delta);
                            RefreshScreen();
                        });
                    added++;
                }

                if (tp.CanToggleLeftyFlip)
                {
                    bool lefty = tp.Player.Profile.LeftyFlip;
                    MountInlineTogglePill(
                        _instrumentControlsRow,
                        $"Lefty Flip: {(lefty ? "On" : "Off")}",
                        active: lefty,
                        enabled: true,
                        onClick: () =>
                        {
                            tp.ToggleLiveLeftyFlip();
                            RefreshScreen();
                        });
                    added++;
                }

                if (tp.CanChangeDifficulty)
                {
                    var diffs = tp.GetSwitchableDifficulties();
                    if (diffs.Count > 1)
                    {
                        var curDiff = tp.Player.Profile.CurrentDifficulty;
                        string diffLabel = curDiff == Difficulty.ExpertPlus ? "Expert+" : curDiff.ToString();
                        MountInlineTogglePill(
                            _instrumentControlsRow,
                            $"Diff: {diffLabel}",
                            active: false,
                            enabled: true,
                            onClick: () =>
                            {
                                int idx = -1;
                                for (int i = 0; i < diffs.Count; i++)
                                {
                                    if (diffs[i] == curDiff)
                                    {
                                        idx = i;
                                        break;
                                    }
                                }
                                var nextDiff = diffs[(idx + 1) % diffs.Count];
                                tp.ChangeDifficulty(nextDiff);
                                RefreshScreen();
                            });
                        added++;
                    }
                }

                if ((tp is ProKeysPlayer || tp is FiveLaneKeysPlayer) && GameplayManager != null)
                {
                    bool hasKeysStem = GameplayManager.HasIsolatedStem(SongStem.Keys);
                    if (hasKeysStem)
                    {
                        MountInlineStepperPill(
                            _instrumentControlsRow,
                            "Keys",
                            GameplayOvershellRules.FormatPercent(SettingsManager.Settings.KeysVolume.Value),
                            delta =>
                            {
                                GameplayOvershellMenuBuilder.StepStemVolume(GameplayManager, SongStem.Keys, delta);
                                RefreshScreen();
                            });
                    }
                    else
                    {
                        MountInlineTogglePill(_instrumentControlsRow, "Keys Stem: In Mix", active: false, enabled: false, onClick: null);
                    }
                    added++;
                }
                else if (tp is ProGuitarPlayer pg && GameplayManager != null)
                {
                    string stemTitle = pg.IsBassPart ? "Bass Stem" : "Guitar Stem";
                    if (GameplayManager.HasIsolatedStem(pg.ResolvedBackingStem))
                    {
                        float vol = GameplayOvershellMenuBuilder.GetStemVolumeSetting(pg.ResolvedBackingStem);
                        MountInlineStepperPill(
                            _instrumentControlsRow,
                            stemTitle,
                            GameplayOvershellRules.FormatPercent(vol),
                            delta =>
                            {
                                GameplayOvershellMenuBuilder.StepStemVolume(GameplayManager, pg.ResolvedBackingStem, delta);
                                RefreshScreen();
                            });
                    }
                    else
                    {
                        MountInlineTogglePill(_instrumentControlsRow, $"{stemTitle}: In Mix", active: false, enabled: false, onClick: null);
                    }
                    added++;
                }
            }
            else if (primaryPlayer is VocalsPlayer vp)
            {
                int curScrollMs = GameplayOvershellRules.NormalizeVocalScrollSpeedMs(
                    vp.Player?.Profile?.VocalScrollSpeedMs ?? GameplayOvershellRules.DEFAULT_VOCAL_SCROLL_SPEED_MS);
                MountInlineStepperPill(
                    _instrumentControlsRow,
                    "Scroll Speed",
                    GameplayOvershellRules.FormatVocalScrollSpeedShortValue(curScrollMs),
                    delta =>
                    {
                        vp.StepLiveVocalScrollSpeed(delta);
                        RefreshScreen();
                    });
                added++;

                bool staticLyrics = SettingsManager.Settings.StaticVocalsMode.Value;
                MountInlineTogglePill(
                    _instrumentControlsRow,
                    $"Static Lyrics: {(staticLyrics ? "On" : "Off")}",
                    active: staticLyrics,
                    enabled: true,
                    onClick: () =>
                    {
                        GameplayManager?.VocalTrack?.SetStaticVocalsModeLive(!staticLyrics, GameplayManager.VisualTime);
                        RefreshScreen();
                    });
                added++;

                bool anyMicHarmony = SettingsManager.Settings.AnyMicPlaysAnyHarmonyPart.Value;
                MountInlineTogglePill(
                    _instrumentControlsRow,
                    $"RB3 Harmony: {(anyMicHarmony ? "Any Part" : "Assigned")}",
                    active: anyMicHarmony,
                    enabled: true,
                    onClick: () =>
                    {
                        SettingsManager.Settings.AnyMicPlaysAnyHarmonyPart.Value = !anyMicHarmony;
                        SettingsManager.SaveSettings();
                        RefreshScreen();
                    });
                added++;

                MountInlineStepperPill(
                    _instrumentControlsRow,
                    "Mic Monitor",
                    GameplayOvershellRules.FormatPercent(SettingsManager.Settings.VocalMonitoring.Value),
                    delta =>
                    {
                        VocalsPlayer.StepLiveMicMonitor(delta);
                        RefreshScreen();
                    });
                added++;

                MountInlineStepperPill(
                    _instrumentControlsRow,
                    "Bleed Guard",
                    vp.FormatLiveBleedGuard(),
                    delta =>
                    {
                        vp.StepLiveBleedGuard(delta);
                        RefreshScreen();
                    });
                added++;
            }

            _instrumentControlsRow.gameObject.SetActive(added > 0);
        }

        private void MountInlineTogglePill(
            Transform parent,
            string label,
            bool active,
            bool enabled,
            Action? onClick)
        {
            Color bg = !enabled
                ? MaterialTokens.SurfaceContainerLow
                : (active ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh);
            Color fg = !enabled
                ? MaterialTokens.OnSurfaceVariant
                : (active ? MaterialTokens.Primary : MaterialTokens.OnSurface);

            var pill = MaterialLayout.CreateSdfPill(parent, $"InlineToggle_{label}", bg, raycastTarget: enabled);
            MaterialLayout.SetLayout(pill, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(pill, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var txt = MaterialLayout.CreateText(pill.rectTransform, label, 13f, fg, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(txt, height: 18f, flexW: 0f, flexH: 0f);

            if (!string.IsNullOrEmpty(_pendingInlinePulseTitle) &&
                label.StartsWith(_pendingInlinePulseTitle, StringComparison.Ordinal))
            {
                _pendingInlinePulseTitle = null;
                MaterialMotion.PulseValueText(txt);
            }

            if (enabled && onClick != null)
            {
                string pulsePrefix = label.StartsWith("Diff:", StringComparison.Ordinal) ? "Diff:" : label;
                MaterialLayout.MakeInteractive(pill.rectTransform, () =>
                {
                    _pendingInlinePulseTitle = pulsePrefix;
                    onClick();
                });
            }
        }

        private void MountInlineStepperPill(
            Transform parent,
            string title,
            string valueText,
            Action<int> onStep)
        {
            var pill = MaterialLayout.CreateSdfPill(parent, $"InlineStep_{title}", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(pill, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(pill, spacing: 5f, padding: new RectOffset(10, 8, 0, 0), align: TextAnchor.MiddleCenter);

            var titleTxt = MaterialLayout.CreateText(pill, title, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(titleTxt, height: 18f, flexW: 0f, flexH: 0f);

            var minusBtn = MaterialLayout.CreateSdfPill(pill, "Minus", Color.clear, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(minusBtn, width: 24f, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(minusBtn, align: TextAnchor.MiddleCenter);
            var minusTxt = MaterialLayout.CreateDisplayText(minusBtn, "-", 17f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(minusTxt, width: 20f, height: 20f);
            MaterialLayout.MakeInteractive(minusBtn, () =>
            {
                _pendingInlinePulseTitle = title;
                onStep(-1);
            });

            var valTxt = MaterialLayout.CreateDisplayText(pill, valueText, 13f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(valTxt, height: 18f, flexW: 0f, flexH: 0f);
            if (_pendingInlinePulseTitle == title)
            {
                _pendingInlinePulseTitle = null;
                MaterialMotion.PulseValueText(valTxt);
            }

            var plusBtn = MaterialLayout.CreateSdfPill(pill, "Plus", Color.clear, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(plusBtn, width: 24f, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusBtn, align: TextAnchor.MiddleCenter);
            var plusTxt = MaterialLayout.CreateDisplayText(plusBtn, "+", 17f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(plusTxt, width: 20f, height: 20f);
            MaterialLayout.MakeInteractive(plusBtn, () =>
            {
                _pendingInlinePulseTitle = title;
                onStep(1);
            });
        }

        private void OnPauseOptionConfirmed(int index)
        {
            switch (_pauseSpine.FocusedId)
            {
                case "apply_key_restart":
                    ApplyPendingKeyAndRestart();
                    break;
                case "resume":
                    ResumeKeepingActiveKey();
                    break;
                case "quick_settings":
                    Manager?.PushMenu(PauseMenuManager.Menu.QuickSettings);
                    break;
                case "restart":
                    SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
                    _keyShift.SyncOnResume(semitones =>
                    {
                        if (song != null)
                        {
                            SongTransposeContainer.SetTransposeSemitones(
                                song.Hash.ToString(),
                                semitones,
                                song.RealGuitarDefaultTranspose);
                        }
                    });
                    Manager?.Restart();
                    break;
                case "practice":
                    OnFretOrange();
                    break;
                case "quit":
                    if (TourSessionManager.HasActiveGig)
                    {
                        TourDialogs.ShowForfeitGigConfirmation(() => Manager?.Quit());
                    }
                    else
                    {
                        Manager?.Quit();
                    }
                    break;
            }
        }
    }
}
