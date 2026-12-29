#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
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
    /// 10-Foot Guitar Material Screen 12 ("Practice Loop &amp; Tour-Aware Pause HUD"):
    /// Calm Stage Noir gameplay pause &amp; practice overlay mounted cleanly on <see cref="PauseMenuManager"/>
    /// whenever QuickPlayPause, PracticePause, or SetlistPause is active. Displays Tour/Wager contract
    /// alerts, Runtime Key-Shift / Practice status, and a 1D Solid-Cyan pause action rail while letting
    /// native QuickSettings / SelectSections submenus render cleanly on top.
    /// </summary>
    public sealed class PauseHud10FtOverlay : MaterialScreenBase
    {
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private readonly PauseKeyShiftController _keyShift = new();
        private static readonly LiveVocalMixerState _vocalMixer = new();
        private static readonly LiveGuitarMonitorState _guitarMixer = new();

        // Left Practice / Song Info Pane
        private TextMeshProUGUI _leftKicker = null!;
        private TextMeshProUGUI _leftSongTitle = null!;
        private TextMeshProUGUI _leftSongMeta = null!;

        // Live Audio Mixer Strip (Zero Song Restart!)
        private Image _vocalsValBg = null!;
        private TextMeshProUGUI _vocalsValTxt = null!;
        private Image _muteSingerBtnBg = null!;
        private TextMeshProUGUI _muteSingerBtnTxt = null!;
        private TextMeshProUGUI _masterValTxt = null!;

        // Live Real Guitar Monitor Strip (Zero Song Restart! Shown whenever Real Guitar is active)
        private RectTransform _guitarMonitorWell = null!;
        private Image _guitarVolBg = null!;
        private TextMeshProUGUI _guitarVolTxt = null!;
        private Image _muteGuitarBtnBg = null!;
        private TextMeshProUGUI _muteGuitarBtnTxt = null!;
        private Image _guitarToneBtnBg = null!;
        private TextMeshProUGUI _guitarToneBtnTxt = null!;

        // Runtime Key Shift + Smart Capo Live Instruction Banner
        private TextMeshProUGUI _keyShiftStatusTxt = null!;
        private Image _keyShiftValueBg = null!;
        private TextMeshProUGUI _keyShiftValueTxt = null!;
        private RectTransform _smartCapoBannerWell = null!;
        private Image _smartCapoBannerBg = null!;
        private TextMeshProUGUI _smartCapoBannerTxt = null!;
        private Image _smartCapoModeChipBg = null!;
        private TextMeshProUGUI _smartCapoModeChipTxt = null!;
        private FretActionButton _applyKeyRestartBtn = null!;
        private RectTransform _speedChipsHost = null!;

        // Right Pause Rail Pane
        private TextMeshProUGUI _pausedMetaTxt = null!;
        private RectTransform _tourAlertBox = null!;
        private TextMeshProUGUI _tourAlertKicker = null!;
        private TextMeshProUGUI _tourAlertName = null!;
        private StrumSpineList _pauseSpine = null!;

        public PauseMenuManager? Manager { get; set; }
        public GameManager? GameplayManager { get; set; }
#if UNITY_EDITOR || YARG_DEV_BUILD
        public string? QaTourAlertKicker { get; set; }
        public string? QaTourAlertName { get; set; }
#endif

        protected override int SortingOrder => 140;

        protected override void OnScreenOpened()
        {
            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            int activeTranspose = GameplayManager != null
                ? GameplayManager.SongTransposeSemitones
                : (song != null ? SongTransposeContainer.GetTransposeSemitones(song) : 0);

            bool activeSmartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            var activeRgPlayer = FindActiveProGuitarPlayer();
            if (activeRgPlayer != null)
            {
                activeSmartCapo = activeRgPlayer.ActiveTransposePlan.SmartCapoSubtraction;
            }

            _keyShift.Reset(activeTranspose, activeSmartCapo);
            if (SettingsManager.Settings != null)
            {
                _vocalMixer.SyncFromCurrent(SettingsManager.Settings.VocalsVolume.Value);
                _guitarMixer.SyncFromCurrent(SettingsManager.Settings.RealGuitarVolume.Value);
            }
            _pauseSpine?.SetFocusedIndex(0, notify: false, scrollToFocused: false);
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 64f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 36f,
                CyanGlowAlpha = 0.10f,
                GoldGlowAlpha = 0.04f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 36);
            _header.Mount(_shell.TopBarSlot);

            var body = MaterialLayout.CreateChild(_shell.BodySlot, "PauseTwoCol");
            MaterialLayout.SetLayout(body, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(body, spacing: 28f, padding: new RectOffset(36, 36, 12, 18), align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            // Left Card (56%): Practice & Song Telemetry Stage
            var leftCard = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 20, padding: new RectOffset(26, 26, 22, 22), spacing: 11f);
            leftCard.Mount(body);
            MaterialLayout.SetLayout(leftCard.Root, flexW: 1.25f, flexH: 1f, minW: 480f, minH: 0f);

            _leftKicker = MaterialLayout.CreateText(leftCard.Root, "GAMEPLAY TELEMETRY", 13f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _leftKicker.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_leftKicker, height: 18f, flexW: 1f, flexH: 0f);

            _leftSongTitle = MaterialLayout.CreateText(leftCard.Root, "SONG TITLE", 34f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(_leftSongTitle, height: MaterialLayout.SafeLineHeight(34f), flexW: 1f, flexH: 0f);

            _leftSongMeta = MaterialLayout.CreateText(leftCard.Root, string.Empty, 15f, MaterialTokens.TextSecondary, FontWeight.Regular, wrap: true);
            MaterialLayout.SetLayout(_leftSongMeta, flexW: 1f, flexH: 0f, minH: 42f);

            MaterialLayout.CreateSpacer(leftCard.Root, flexH: true);

            // Live Audio Mixer Strip (Zero Song Restart! Immediate Singer/Vocals Mute + Master Volume)
            MountLiveAudioMixerStrip(leftCard.Root);

            // Runtime Key Shift (-6..+6 st) Stepper Well + Smart Capo Live Banner + Apply & Restart Action
            var keyWell = MaterialLayout.CreatePanel(
                leftCard.Root,
                "KeyShiftWell",
                MaterialTokens.BgWell,
                radius: 14,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.30f),
                borderThickness: 1);
            MaterialLayout.SetLayout(keyWell, height: 70f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(keyWell, spacing: 14f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleLeft);

            var kLblCol = MaterialLayout.CreateChild(keyWell, "KeyLabelCol");
            MaterialLayout.SetLayout(kLblCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(kLblCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            var kk = MaterialLayout.CreateText(kLblCol, "RUNTIME KEY SHIFT (-6..+6 ST)", 12f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(kk, height: 15f, flexW: 1f, flexH: 0f);
            _keyShiftStatusTxt = MaterialLayout.CreateText(kLblCol, "Active: Original Key (0 st)", 14.5f, MaterialTokens.TextBright, FontWeight.Bold);
            MaterialLayout.SetLayout(_keyShiftStatusTxt, height: 21f, flexW: 1f, flexH: 0f);

            var kCtrlRow = MaterialLayout.CreateChild(keyWell, "KeyStepControls");
            MaterialLayout.SetLayout(kCtrlRow, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(kCtrlRow, spacing: 8f, align: TextAnchor.MiddleRight);

            var kMinus = MaterialLayout.CreatePanel(kCtrlRow, "PauseKeyMinus", MaterialTokens.BgElevated, radius: 9, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.42f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(kMinus, width: 38f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(kMinus, align: TextAnchor.MiddleCenter);
            var kmTxt = MaterialLayout.CreateText(kMinus, "-", 21f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(kmTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(kMinus, () => StepPendingKeyShift(-1));

            var kValPill = MaterialLayout.CreatePanel(kCtrlRow, "PauseKeyValPill", MaterialTokens.BgTonal, radius: 9, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.35f), borderThickness: 1);
            MaterialLayout.SetLayout(kValPill, width: 88f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(kValPill, align: TextAnchor.MiddleCenter);
            _keyShiftValueBg = kValPill.GetComponent<Image>();
            _keyShiftValueTxt = MaterialLayout.CreateText(kValPill, "0 ST", 16.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_keyShiftValueTxt, height: 22f, flexW: 0f, flexH: 0f);

            var kPlus = MaterialLayout.CreatePanel(kCtrlRow, "PauseKeyPlus", MaterialTokens.BgElevated, radius: 9, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.42f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(kPlus, width: 38f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(kPlus, align: TextAnchor.MiddleCenter);
            var kpTxt = MaterialLayout.CreateText(kPlus, "+", 21f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(kpTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(kPlus, () => StepPendingKeyShift(1));

            // Smart Capo Live Status Banner (right above APPLY KEY & RESTART)
            _smartCapoBannerWell = MaterialLayout.CreatePanel(
                leftCard.Root,
                "SmartCapoLiveBanner",
                MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.14f),
                radius: 12,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.44f),
                borderThickness: 1);
            _smartCapoBannerBg = _smartCapoBannerWell.GetComponent<Image>();
            MaterialLayout.SetLayout(_smartCapoBannerWell, height: 50f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_smartCapoBannerWell, spacing: 10f, padding: new RectOffset(16, 12, 0, 0), align: TextAnchor.MiddleLeft);

            _smartCapoBannerTxt = MaterialLayout.CreateText(
                _smartCapoBannerWell,
                "SMART CAPO: DIRECT",
                14f,
                MaterialTokens.Gold,
                FontWeight.Heavy,
                uppercase: false,
                allowOverflow: false);
            MaterialLayout.SetLayout(_smartCapoBannerTxt, width: 0f, height: 22f, flexW: 1f, flexH: 0f, minW: 0f);

            var capoModeChip = MaterialLayout.CreatePanel(
                _smartCapoBannerWell,
                "SmartCapoModeChip",
                MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.22f),
                radius: 9,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.45f),
                borderThickness: 1,
                raycastTarget: true);
            _smartCapoModeChipBg = capoModeChip.GetComponent<Image>();
            MaterialLayout.SetLayout(capoModeChip, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(capoModeChip, padding: new RectOffset(11, 11, 0, 0), align: TextAnchor.MiddleCenter);
            _smartCapoModeChipTxt = MaterialLayout.CreateText(
                capoModeChip,
                "Smart Capo: AUTO-DROP",
                12f,
                MaterialTokens.EmeraldBright,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.SetLayout(_smartCapoModeChipTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(capoModeChip, ToggleSmartCapoMode);
            _smartCapoBannerWell.gameObject.SetActive(false);

            _applyKeyRestartBtn = new FretActionButton(height: 48f, fontSize: 18.5f, padX: 22, expandWidth: true);
            _applyKeyRestartBtn.Mount(leftCard.Root);
            MaterialLayout.SetLayout(_applyKeyRestartBtn.Root, height: 48f, flexW: 1f, flexH: 0f);
            _applyKeyRestartBtn.SetVisible(false);

            // Speed Stepper Well
            var speedWell = MaterialLayout.CreatePanel(leftCard.Root, "SpeedWell", MaterialTokens.BgWell, radius: 14);
            MaterialLayout.SetLayout(speedWell, height: 66f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(speedWell, spacing: 14f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleLeft);

            var sLblCol = MaterialLayout.CreateChild(speedWell, "SpdLabel");
            MaterialLayout.SetLayout(sLblCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(sLblCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            var sk = MaterialLayout.CreateText(sLblCol, "PLAYBACK SPEED", 12.5f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(sk, height: 16f, flexW: 1f, flexH: 0f);
            var sv = MaterialLayout.CreateText(sLblCol, "Audio Pitch-Locked DSP", 15.5f, MaterialTokens.TextBright, FontWeight.Bold);
            MaterialLayout.SetLayout(sv, height: 22f, flexW: 1f, flexH: 0f);

            _speedChipsHost = MaterialLayout.CreateChild(speedWell, "SpeedChips");
            MaterialLayout.SetLayout(_speedChipsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_speedChipsHost, spacing: 8f, align: TextAnchor.MiddleRight);

            // Right Card (44%): Gameplay Paused + Tour Alert + 1D Pause Rail
            var rightCard = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 20, padding: new RectOffset(28, 28, 24, 24), spacing: 16f);
            rightCard.Mount(body);
            MaterialLayout.SetLayout(rightCard.Root, flexW: 1f, flexH: 1f, minW: 420f, minH: 0f);

            _pausedMetaTxt = MaterialLayout.CreateText(rightCard.Root, "PAUSED", 13f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _pausedMetaTxt.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_pausedMetaTxt, height: 18f, flexW: 1f, flexH: 0f);

            var pHeading = MaterialLayout.CreateText(rightCard.Root, "GAMEPLAY PAUSED", 38f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(pHeading, height: MaterialLayout.SafeLineHeight(38f), flexW: 1f, flexH: 0f);

            // Tour / Wager Contract Alert Banner
            _tourAlertBox = MaterialLayout.CreatePanel(rightCard.Root, "TourAlertBox", MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.12f), radius: 13, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.36f), borderThickness: 1);
            MaterialLayout.SetLayout(_tourAlertBox, height: 74f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_tourAlertBox, spacing: 3f, padding: new RectOffset(18, 18, 12, 12), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _tourAlertKicker = MaterialLayout.CreateText(_tourAlertBox, "ACTIVE TOUR GIG", 12.5f, MaterialTokens.Gold, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_tourAlertKicker, height: 17f, flexW: 1f, flexH: 0f);

            _tourAlertName = MaterialLayout.CreateText(_tourAlertBox, string.Empty, 18f, MaterialTokens.TextBright, FontWeight.Heavy);
            MaterialLayout.SetLayout(_tourAlertName, height: 24f, flexW: 1f, flexH: 0f);

            _pauseSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = false,
                RowHeight = 60f,
                FocusedRowHeight = 68f,
                Spacing = 10f,
                TitleFontSize = 22f,
                FocusedTitleFontSize = 24f,
                SubtitleFontSize = 13f,
                RowRadius = 13,
                RowPadX = 20,
                UnfocusedAlpha = 0.78f,
            });
            _pauseSpine.Mount(rightCard.Root);
            _pauseSpine.ItemConfirmed += OnPauseOptionConfirmed;
        }

        private void MountLiveAudioMixerStrip(RectTransform parent)
        {
            var mixerWell = MaterialLayout.CreatePanel(
                parent,
                "LiveAudioMixerWell",
                MaterialTokens.BgWell,
                radius: 14,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.Sky, 0.30f),
                borderThickness: 1);
            MaterialLayout.SetLayout(mixerWell, height: 74f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(mixerWell, spacing: 12f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

            // 1. Singer / Vocals Vol (- / + 10% + 1-Click MUTE SINGER)
            var vocZone = MaterialLayout.CreateChild(mixerWell, "SingerVolZone");
            MaterialLayout.SetLayout(vocZone, flexW: 1.35f, flexH: 1f, minW: 0f);
            MaterialLayout.AddVLayout(vocZone, spacing: 4f, padding: new RectOffset(0, 0, 8, 8), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var vocLbl = MaterialLayout.CreateText(vocZone, "SINGER / VOCALS VOL (LIVE · 0 RESTART)", 11f, MaterialTokens.Sky, FontWeight.Bold, uppercase: true, allowOverflow: true);
            vocLbl.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(vocLbl, height: 14f, flexW: 1f, flexH: 0f);

            var vocCtrls = MaterialLayout.CreateChild(vocZone, "SingerCtrls");
            MaterialLayout.SetLayout(vocCtrls, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(vocCtrls, spacing: 6f, align: TextAnchor.MiddleLeft);

            var vMinus = MaterialLayout.CreatePanel(vocCtrls, "VocMinus", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Sky, 0.40f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(vMinus, width: 34f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(vMinus, align: TextAnchor.MiddleCenter);
            var vmTxt = MaterialLayout.CreateText(vMinus, "-", 19f, MaterialTokens.Sky, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(vmTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(vMinus, () => StepLiveVocalsVolume(-1));

            var vValPill = MaterialLayout.CreatePanel(vocCtrls, "VocValPill", MaterialTokens.BgTonal, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Sky, 0.32f), borderThickness: 1);
            _vocalsValBg = vValPill.GetComponent<Image>();
            MaterialLayout.SetLayout(vValPill, width: 68f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(vValPill, align: TextAnchor.MiddleCenter);
            _vocalsValTxt = MaterialLayout.CreateText(vValPill, "100%", 14.5f, MaterialTokens.Sky, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_vocalsValTxt, height: 20f, flexW: 0f, flexH: 0f);

            var vPlus = MaterialLayout.CreatePanel(vocCtrls, "VocPlus", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Sky, 0.40f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(vPlus, width: 34f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(vPlus, align: TextAnchor.MiddleCenter);
            var vpTxt = MaterialLayout.CreateText(vPlus, "+", 19f, MaterialTokens.Sky, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(vpTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(vPlus, () => StepLiveVocalsVolume(1));

            var muteBtn = MaterialLayout.CreatePanel(vocCtrls, "MuteSingerBtn", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Amber, 0.45f), borderThickness: 1, raycastTarget: true);
            _muteSingerBtnBg = muteBtn.GetComponent<Image>();
            MaterialLayout.SetLayout(muteBtn, height: 32f, flexW: 1f, flexH: 0f, minW: 104f);
            MaterialLayout.AddHLayout(muteBtn, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            _muteSingerBtnTxt = MaterialLayout.CreateText(muteBtn, "MUTE SINGER", 12.5f, MaterialTokens.Amber, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_muteSingerBtnTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(muteBtn, ToggleLiveSingerMute);

            // Vertical Divider
            var vDiv = MaterialLayout.CreatePanel(mixerWell, "MixerDivider", MaterialTokens.Hairline, radius: 1);
            MaterialLayout.SetLayout(vDiv, width: 1f, height: 48f, flexW: 0f, flexH: 0f);

            // 2. Master Volume (- / + 5%)
            var mstZone = MaterialLayout.CreateChild(mixerWell, "MasterVolZone");
            MaterialLayout.SetLayout(mstZone, flexW: 0.85f, flexH: 1f, minW: 0f);
            MaterialLayout.AddVLayout(mstZone, spacing: 4f, padding: new RectOffset(2, 0, 8, 8), align: TextAnchor.MiddleRight, expandWidth: true, expandHeight: false);

            var mstLbl = MaterialLayout.CreateText(mstZone, "MASTER VOL", 11f, MaterialTokens.EmeraldMint, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            mstLbl.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(mstLbl, height: 14f, flexW: 1f, flexH: 0f);

            var mstCtrls = MaterialLayout.CreateChild(mstZone, "MasterCtrls");
            MaterialLayout.SetLayout(mstCtrls, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(mstCtrls, spacing: 6f, align: TextAnchor.MiddleRight);

            var mMinus = MaterialLayout.CreatePanel(mstCtrls, "MstMinus", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.40f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(mMinus, width: 34f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(mMinus, align: TextAnchor.MiddleCenter);
            var mmTxt = MaterialLayout.CreateText(mMinus, "-", 19f, MaterialTokens.EmeraldMint, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(mmTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(mMinus, () => StepLiveMasterVolume(-1));

            var mValPill = MaterialLayout.CreatePanel(mstCtrls, "MstValPill", MaterialTokens.BgTonal, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.32f), borderThickness: 1);
            MaterialLayout.SetLayout(mValPill, width: 64f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(mValPill, align: TextAnchor.MiddleCenter);
            _masterValTxt = MaterialLayout.CreateText(mValPill, "75%", 14.5f, MaterialTokens.EmeraldBright, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_masterValTxt, height: 20f, flexW: 0f, flexH: 0f);

            var mPlus = MaterialLayout.CreatePanel(mstCtrls, "MstPlus", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.40f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(mPlus, width: 34f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(mPlus, align: TextAnchor.MiddleCenter);
            var mpTxt = MaterialLayout.CreateText(mPlus, "+", 19f, MaterialTokens.EmeraldMint, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(mpTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(mPlus, () => StepLiveMasterVolume(1));

            // 3. Live Real Guitar Monitor Strip (Shown whenever >= 1 Real Guitar player is active; 0 song restart!)
            _guitarMonitorWell = MaterialLayout.CreatePanel(
                parent,
                "LiveGuitarMonitorWell",
                MaterialTokens.BgWell,
                radius: 14,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.34f),
                borderThickness: 1);
            MaterialLayout.SetLayout(_guitarMonitorWell, height: 74f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_guitarMonitorWell, spacing: 12f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

            var gtrZone = MaterialLayout.CreateChild(_guitarMonitorWell, "GuitarMonVolZone");
            MaterialLayout.SetLayout(gtrZone, flexW: 1.35f, flexH: 1f, minW: 0f);
            MaterialLayout.AddVLayout(gtrZone, spacing: 4f, padding: new RectOffset(0, 0, 8, 8), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var gtrLbl = MaterialLayout.CreateText(gtrZone, "GUITAR MON VOL (LIVE · 0 RESTART)", 11f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true, allowOverflow: true);
            gtrLbl.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(gtrLbl, height: 14f, flexW: 1f, flexH: 0f);

            var gtrCtrls = MaterialLayout.CreateChild(gtrZone, "GuitarMonCtrls");
            MaterialLayout.SetLayout(gtrCtrls, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(gtrCtrls, spacing: 6f, align: TextAnchor.MiddleLeft);

            var gMinus = MaterialLayout.CreatePanel(gtrCtrls, "GtrMonMinus", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.42f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(gMinus, width: 34f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(gMinus, align: TextAnchor.MiddleCenter);
            var gmTxt = MaterialLayout.CreateText(gMinus, "-", 19f, MaterialTokens.EmeraldMint, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(gmTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(gMinus, () => StepLiveGuitarMonitorVolume(-1));

            var gValPill = MaterialLayout.CreatePanel(gtrCtrls, "GtrMonValPill", MaterialTokens.BgTonal, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.34f), borderThickness: 1);
            _guitarVolBg = gValPill.GetComponent<Image>();
            MaterialLayout.SetLayout(gValPill, width: 68f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(gValPill, align: TextAnchor.MiddleCenter);
            _guitarVolTxt = MaterialLayout.CreateText(gValPill, "80%", 14.5f, MaterialTokens.EmeraldBright, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_guitarVolTxt, height: 20f, flexW: 0f, flexH: 0f);

            var gPlus = MaterialLayout.CreatePanel(gtrCtrls, "GtrMonPlus", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.42f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(gPlus, width: 34f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(gPlus, align: TextAnchor.MiddleCenter);
            var gpTxt = MaterialLayout.CreateText(gPlus, "+", 19f, MaterialTokens.EmeraldMint, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(gpTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(gPlus, () => StepLiveGuitarMonitorVolume(1));

            var muteGtrBtn = MaterialLayout.CreatePanel(gtrCtrls, "ToggleHearGuitarBtn", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.48f), borderThickness: 1, raycastTarget: true);
            _muteGuitarBtnBg = muteGtrBtn.GetComponent<Image>();
            MaterialLayout.SetLayout(muteGtrBtn, height: 32f, flexW: 1f, flexH: 0f, minW: 108f);
            MaterialLayout.AddHLayout(muteGtrBtn, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            _muteGuitarBtnTxt = MaterialLayout.CreateText(muteGtrBtn, "MUTE GUITAR", 12.5f, MaterialTokens.EmeraldBright, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_muteGuitarBtnTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(muteGtrBtn, ToggleLiveHearGuitar);

            var gDiv = MaterialLayout.CreatePanel(_guitarMonitorWell, "GuitarMonDivider", MaterialTokens.Hairline, radius: 1);
            MaterialLayout.SetLayout(gDiv, width: 1f, height: 48f, flexW: 0f, flexH: 0f);

            var toneZone = MaterialLayout.CreateChild(_guitarMonitorWell, "GuitarToneZone");
            MaterialLayout.SetLayout(toneZone, flexW: 0.90f, flexH: 1f, minW: 0f);
            MaterialLayout.AddVLayout(toneZone, spacing: 4f, padding: new RectOffset(2, 0, 8, 8), align: TextAnchor.MiddleRight, expandWidth: true, expandHeight: false);

            var toneLbl = MaterialLayout.CreateText(toneZone, "AMP TONE (0 MS)", 11f, MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            toneLbl.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(toneLbl, height: 14f, flexW: 1f, flexH: 0f);

            var toneBtn = MaterialLayout.CreatePanel(toneZone, "CycleGuitarToneBtn", MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.16f), radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.45f), borderThickness: 1, raycastTarget: true);
            _guitarToneBtnBg = toneBtn.GetComponent<Image>();
            MaterialLayout.SetLayout(toneBtn, height: 32f, flexW: 1f, flexH: 0f, minW: 138f);
            MaterialLayout.AddHLayout(toneBtn, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            _guitarToneBtnTxt = MaterialLayout.CreateText(toneBtn, "TONE: CLEAN AMP", 12.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_guitarToneBtnTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(toneBtn, CycleLiveGuitarTone);
            _guitarMonitorWell.gameObject.SetActive(false);
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            bool isPractice = GlobalVariables.State.IsPractice;
            int audioCal = SettingsManager.Settings.AudioCalibration.Value;
            int transpose = _keyShift.ActiveSemitones;
            int pendingTranspose = _keyShift.PendingSemitones;
            bool hasPendingKey = _keyShift.HasPendingChange;
            int speedPct = Mathf.RoundToInt(GlobalVariables.State.SongSpeed * 100f);

            string keyPillStr = hasPendingKey && !YARG.Online.OnlineSessionManager.IsOnline
                ? $"SPEED {speedPct}% {dot} KEY {transpose:+#;-#;0} -> {pendingTranspose:+#;-#;0} ST"
                : (transpose == 0 ? $"SPEED {speedPct}% {dot} 0 ST" : $"SPEED {speedPct}% {dot} KEY {transpose:+#;-#;0} ST");

            var headerPills = new List<HeaderPillItem>
            {
                new HeaderPillItem(
                    keyPillStr,
                    hasPendingKey && !YARG.Online.OnlineSessionManager.IsOnline ? MaterialTokens.Gold : MaterialTokens.EmeraldBright,
                    MaterialTokens.WithAlpha(hasPendingKey && !YARG.Online.OnlineSessionManager.IsOnline ? MaterialTokens.Gold : MaterialTokens.Emerald, 0.16f)),
            };
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                int rtt = YARG.Online.OnlineSessionManager.GetMaxRemoteRttMs();
                var (qLabel, qCol) = YARG.Online.OnlineSessionManager.GetConnectionQuality(rtt);
                string role = YARG.Online.OnlineSessionManager.IsHost ? "HOST" : "ONLINE";
                headerPills.Add(new HeaderPillItem(
                    $"{role} {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}P {dot} {rtt} MS ({qLabel})",
                    qCol,
                    MaterialTokens.WithAlpha(qCol, 0.16f)));
            }

            _header.Bind(new TopHeaderProps
            {
                Title = isPractice ? "PRACTICE LOOP & PAUSE HUD" : "PAUSE HUD",
                TitleFontSize = 32f,
                RightPills = headerPills,
            });

            _leftKicker.text = isPractice
                ? $"PRACTICE MODE {dot} PITCH-LOCKED LOOP"
                : $"LIVE STAGE {dot} FRETSHIFT RUNTIME DSP";
            _leftSongTitle.text = song != null ? (song.Name.Original ?? "CURRENT SONG") : "CURRENT SONG";
            _leftSongMeta.text = song != null
                ? $"{song.Artist.Original} {dot} {song.Album.Original}\nRuntime Key Shift: {(transpose == 0 ? "Original Key (0 st)" : $"{transpose:+#;-#;0} Semitones")} {dot} Audio Offset: {audioCal:+#;-#;0}ms"
                : "Gameplay paused.";

            // Live Audio Mixer Strip Bindings
            float vocVol = SettingsManager.Settings.VocalsVolume.Value;
            float mstVol = SettingsManager.Settings.MasterMusicVolume.Value;
            bool vocMuted = LiveVocalMixerState.IsMuted(vocVol);
            _vocalsValTxt.text = LiveVocalMixerState.FormatPercentOrMuted(vocVol);
            _vocalsValTxt.color = vocMuted ? MaterialTokens.CrimsonSoft : MaterialTokens.Sky;
            _vocalsValBg.color = vocMuted ? MaterialTokens.WithAlpha(MaterialTokens.Crimson, 0.20f) : MaterialTokens.BgTonal;

            _muteSingerBtnTxt.text = vocMuted ? "UNMUTE SINGER" : "MUTE SINGER";
            _muteSingerBtnTxt.color = vocMuted ? MaterialTokens.CyanDarkText : MaterialTokens.Amber;
            _muteSingerBtnBg.color = vocMuted ? MaterialTokens.Amber : MaterialTokens.BgElevated;

            _masterValTxt.text = $"{Mathf.RoundToInt(mstVol * 100f)}%";

            // Live Real Guitar Monitor Strip Bindings
            BindLiveGuitarMonitorStrip();

            _keyShiftStatusTxt.text = _keyShift.FormatCurrentVsPendingSummary();
            _keyShiftStatusTxt.color = hasPendingKey ? MaterialTokens.Gold : MaterialTokens.TextBright;
            _keyShiftValueTxt.text = PauseKeyShiftController.FormatShortSemitones(pendingTranspose);
            _keyShiftValueTxt.color = _keyShift.HasPendingKeyChange ? MaterialTokens.CyanDarkText : MaterialTokens.Cyan;
            _keyShiftValueBg.color = _keyShift.HasPendingKeyChange ? MaterialTokens.Gold : MaterialTokens.BgTonal;

            // Smart Capo Live Instruction Banner (shown whenever Real Guitar is seated or song has RG arrangement)
            BindSmartCapoBanner(song, pendingTranspose);

            string applyLabel = _keyShift.FormatApplyAndRestartLabel();
            _applyKeyRestartBtn.SetVisible(hasPendingKey);
            if (hasPendingKey)
            {
                _applyKeyRestartBtn.Bind(new FretActionButtonProps(
                    applyLabel,
                    FretButtonVariant.PrimaryCyan,
                    MaterialTokens.Gold,
                    ApplyPendingKeyAndRestart));
            }

            _speedChipsHost.DestroyChildren();
            int[] speeds = { 50, 75, 90, 100 };
            foreach (int sp in speeds)
            {
                bool active = Math.Abs(speedPct - sp) <= 2;
                var pill = new BadgePill(13.5f, 12, 6, 9, FontWeight.Heavy);
                pill.Mount(_speedChipsHost);
                pill.Bind(new BadgePillProps(
                    $"{sp}%",
                    active ? MaterialTokens.Cyan : MaterialTokens.BgTonal,
                    active ? MaterialTokens.CyanDarkText : MaterialTokens.TextSecondary));
            }

            // Tour / Wager Alert
            var session = TourSessionManager.ActiveSession;
            bool showAlert = session != null;
            bool isWager = session?.Gig.IsWager == true;
            if (session != null)
            {
                int songIdx = Math.Min(session.Outcomes.Count + 1, Math.Max(1, session.Songs.Count));
                _tourAlertKicker.text = isWager
                    ? $"ACTIVE WAGER {dot} SONG {songIdx} / {session.Songs.Count} {dot} ${session.Gig.WagerBuyIn:N0} BUY-IN"
                    : $"ACTIVE TOUR GIG {dot} SONG {songIdx} / {session.Songs.Count}";
                _tourAlertName.text = session.Gig.Name;
            }
#if UNITY_EDITOR || YARG_DEV_BUILD
            else if (!string.IsNullOrWhiteSpace(QaTourAlertName))
            {
                showAlert = true;
                isWager = true;
                _tourAlertKicker.text = QaTourAlertKicker ?? "ACTIVE WAGER";
                _tourAlertName.text = QaTourAlertName!;
            }
#endif
            _tourAlertBox.gameObject.SetActive(showAlert);

            bool isOnline = YARG.Online.OnlineSessionManager.IsOnline;
            bool isOnlineClient = YARG.Online.OnlineSessionManager.IsClient;
            _pausedMetaTxt.text = isOnline
                ? $"ONLINE CO-OP PAUSED {dot} {(isOnlineClient ? "GUEST (FOLLOWING HOST)" : "HOST AUTHORITY")}"
                : $"PAUSED {dot} {FretShiftBranding.DISPLAY_NAME.ToUpperInvariant()}";

            string quitTitle = isOnlineClient
                ? "LEAVE ONLINE BAND"
                : isOnline
                    ? (isWager && session != null ? $"ABORT ONLINE WAGER (-${session.Gig.WagerBuyIn:N0})" : "RETURN BAND TO LOBBY")
                    : isWager && session != null
                        ? $"ABORT WAGER (-${session.Gig.WagerBuyIn:N0})"
                        : isWager
                            ? "ABORT WAGER (-$500)"
                            : "QUIT TO MENU";

            int prevIdx = _pauseSpine.FocusedIndex;
            var liveRxMode = SettingsManager.Settings.OnlineLiveAudioListenDefault.Value;
            string liveRxLabel = YARG.Online.OnlineSessionManager.FormatLiveAudioListenMode(liveRxMode);
            Color liveRxColor = liveRxMode == YARG.Core.Networking.Protocol.LiveAudioListenMode.Off
                ? MaterialTokens.TextSecondary
                : MaterialTokens.Cyan;

            var spineRows = new List<SpineRowProps>(6);
            if (isOnlineClient)
            {
                spineRows.Add(new SpineRowProps { Id = "resume", Title = "WAITING FOR HOST TO RESUME", Subtitle = "Only the Online Host can unpause the band", RightCueText = "HOST", FocusedRightCueText = "LOCKED", RightCueColor = MaterialTokens.TextMuted });
                spineRows.Add(new SpineRowProps { Id = "live_audio_rx", Title = $"LIVE AUDIO: {liveRxLabel}", Subtitle = "1-click switch between Studio Stems, Mix 50%, or Live 100%", RightCueText = liveRxLabel, FocusedRightCueText = "CYCLE", RightCueColor = liveRxColor });
                spineRows.Add(new SpineRowProps { Id = "quick_settings", Title = "QUICK AUDIO & OFFSET", RightCueText = $"{audioCal:+#;-#;0} MS", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary });
                spineRows.Add(new SpineRowProps { Id = "quit", Title = quitTitle, RightCueText = "EXIT", FocusedRightCueText = "CONFIRM", RightCueColor = MaterialTokens.CrimsonSoft });
            }
            else if (isOnline)
            {
                spineRows.Add(new SpineRowProps { Id = "resume", Title = "RESUME BAND", RightCueText = "[GREEN]", FocusedRightCueText = "[GREEN]", RightCueColor = MaterialTokens.Cyan });
                spineRows.Add(new SpineRowProps { Id = "live_audio_rx", Title = $"LIVE AUDIO: {liveRxLabel}", Subtitle = "1-click switch between Studio Stems, Mix 50%, or Live 100%", RightCueText = liveRxLabel, FocusedRightCueText = "CYCLE", RightCueColor = liveRxColor });
                spineRows.Add(new SpineRowProps { Id = "quick_settings", Title = "QUICK AUDIO & OFFSET", RightCueText = $"{audioCal:+#;-#;0} MS", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary });
                spineRows.Add(new SpineRowProps { Id = "restart", Title = "RESTART BAND SONG", RightCueText = "[YELLOW]", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary });
                spineRows.Add(new SpineRowProps { Id = "quit", Title = quitTitle, RightCueText = "EXIT", FocusedRightCueText = "CONFIRM", RightCueColor = MaterialTokens.CrimsonSoft });
            }
            else
            {
                if (hasPendingKey)
                {
                    spineRows.Add(new SpineRowProps
                    {
                        Id = "apply_key_restart",
                        Title = applyLabel,
                        RightCueText = "[YELLOW]",
                        FocusedRightCueText = "[GREEN]",
                        RightCueColor = MaterialTokens.Gold,
                    });
                }
                spineRows.Add(new SpineRowProps { Id = "resume", Title = "RESUME SONG", RightCueText = "[GREEN]", FocusedRightCueText = "[GREEN]", RightCueColor = MaterialTokens.Cyan });
                spineRows.Add(new SpineRowProps { Id = "quick_settings", Title = "QUICK AUDIO & OFFSET", RightCueText = $"{audioCal:+#;-#;0} MS", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary });
                spineRows.Add(new SpineRowProps { Id = "restart", Title = "RESTART SONG", RightCueText = hasPendingKey ? "KEEP KEY" : "[YELLOW]", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary });
                spineRows.Add(new SpineRowProps { Id = "practice", Title = isPractice ? "EXIT PRACTICE MODE" : "PRACTICE THIS SECTION", RightCueText = "->", FocusedRightCueText = "->", RightCueColor = MaterialTokens.TextSecondary });
                spineRows.Add(new SpineRowProps { Id = "quit", Title = quitTitle, RightCueText = "EXIT", FocusedRightCueText = "CONFIRM", RightCueColor = MaterialTokens.CrimsonSoft });
            }

            _pauseSpine.Bind(spineRows);
            _pauseSpine.SetFocusedIndex(Mathf.Clamp(prevIdx, 0, spineRows.Count - 1), notify: false, scrollToFocused: false);

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "Resume / Select", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Resume", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, hasPendingKey ? applyLabel : "Restart", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Quick Settings", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Practice", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        protected override void OnNavigateVertical(int delta) => _pauseSpine.MoveFocus(delta);
        protected override void OnNavigateHorizontal(int delta) => StepPendingKeyShift(delta);
        protected override void OnFretGreen() => _pauseSpine.ConfirmFocused();
        protected override void OnFretRed() => ResumeKeepingActiveKey();
        protected override void OnFretYellow()
        {
            if (_keyShift.HasPendingChange)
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

            if (TourSessionManager.HasActiveGig)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("Practice Mode is disabled during an active Tour Gig.");
                return;
            }

            GlobalVariables.State.IsPractice = !GlobalVariables.State.IsPractice;
            Manager?.Restart();
        }

        private void StepPendingKeyShift(int delta)
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("Key Shift is locked mid-song during Online Co-Op to keep every player in the same pitch.");
                return;
            }

            bool wasPending = _keyShift.HasPendingChange;
            int before = _keyShift.PendingSemitones;
            int after = _keyShift.StepPending(delta);
            if (after == before)
            {
                return;
            }

            if (!wasPending && _keyShift.HasPendingChange)
            {
                // Auto-focus the newly surfaced "APPLY KEY & RESTART" row at index 0 for 1-press confirm
                _pauseSpine.SetFocusedIndex(0, notify: false, scrollToFocused: false);
            }

            RefreshScreen();
        }

        private void ApplyPendingKeyAndRestart()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("Key Shift is locked mid-song during Online Co-Op.");
                return;
            }

            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            if (SettingsManager.Settings != null)
            {
                SettingsManager.Settings.RealGuitarSmartCapoSubtraction.Value = _keyShift.PendingSmartCapo;
                SettingsManager.SaveSettings();
            }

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

            Manager?.ApplyTransposeAndRestart(applied);
        }

        private void ResumeKeepingActiveKey()
        {
            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            if (SettingsManager.Settings != null && _keyShift.HasPendingCapoChange)
            {
                SettingsManager.Settings.RealGuitarSmartCapoSubtraction.Value = _keyShift.ActiveSmartCapo;
                SettingsManager.SaveSettings();
            }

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

            if (!hasSeatedRg && arr == null)
            {
                _smartCapoBannerWell.gameObject.SetActive(false);
                return;
            }

            bool keepStandard = SettingsManager.Settings?.RealGuitarKeepStandardTuning?.Value ?? true;
            bool smartCapo = _keyShift.PendingSmartCapo;
            var plan = RealGuitarTranspose.ComputeForArrangement(arr, pendingTranspose, keepStandard, smartCapo);

            // Surface whenever Real Guitar is seated so the guitarist always sees active Capo & Digital Shift mode
            bool showBanner = hasSeatedRg;
            _smartCapoBannerWell.gameObject.SetActive(showBanner);
            if (!showBanner)
            {
                return;
            }

            bool requiresPhysicalCapoMove = smartCapo && plan.CapoDrop > 0;
            bool highlightGold = requiresPhysicalCapoMove || _keyShift.HasPendingChange;
            _smartCapoBannerTxt.text = plan.FormatCapoStatusBanner();
            _smartCapoBannerTxt.color = highlightGold ? MaterialTokens.Gold : MaterialTokens.Cyan;
            _smartCapoBannerBg.color = highlightGold
                ? MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.14f)
                : MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.12f);

            _smartCapoModeChipTxt.text = smartCapo ? "SMART CAPO: AUTO-DROP" : "KEEP CAPO (DIGITAL)";
            _smartCapoModeChipTxt.color = smartCapo ? MaterialTokens.CyanDarkText : MaterialTokens.EmeraldBright;
            _smartCapoModeChipBg.color = smartCapo
                ? MaterialTokens.Gold
                : MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.22f);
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

        private void StepLiveVocalsVolume(int deltaSteps)
        {
            float cur = SettingsManager.Settings.VocalsVolume.Value;
            float next = _vocalMixer.StepVocalsVolume(cur, deltaSteps);
            ApplyLiveVocalsVolume(next);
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
            // Push immediately onto active playing BassSong SongStem.Vocals channel with ZERO song restart!
            GlobalAudioHandler.SetVolumeSetting(SongStem.Vocals, clamped);
            SettingsManager.SaveSettings();
            RefreshScreen();
        }

        private void StepLiveMasterVolume(int deltaSteps)
        {
            float cur = SettingsManager.Settings.MasterMusicVolume.Value;
            float next = _vocalMixer.StepMasterVolume(cur, deltaSteps);
            SettingsManager.Settings.MasterMusicVolume.Value = next;
            GlobalAudioHandler.SetMasterVolume(next);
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

        private void BindLiveGuitarMonitorStrip()
        {
            bool showGuitarStrip = HasActiveRealGuitarPlayer(out var rgPlayer);
            _guitarMonitorWell.gameObject.SetActive(showGuitarStrip);
            if (!showGuitarStrip || SettingsManager.Settings == null)
            {
                return;
            }

            bool hearGuitar = ResolveCurrentHearGuitar(rgPlayer);
            float gtrVol = SettingsManager.Settings.RealGuitarVolume.Value;
            var tone = SettingsManager.Settings.RealGuitarMonitorTone.Value;
            bool audible = LiveGuitarMonitorState.IsAudible(hearGuitar, gtrVol);

            _guitarVolTxt.text = LiveGuitarMonitorState.FormatVolumePill(hearGuitar, gtrVol);
            _guitarVolTxt.color = audible ? MaterialTokens.EmeraldBright : MaterialTokens.CrimsonSoft;
            _guitarVolBg.color = audible
                ? MaterialTokens.BgTonal
                : MaterialTokens.WithAlpha(MaterialTokens.Crimson, 0.20f);

            _muteGuitarBtnTxt.text = LiveGuitarMonitorState.FormatToggleButtonLabel(hearGuitar, gtrVol);
            _muteGuitarBtnTxt.color = audible ? MaterialTokens.EmeraldBright : MaterialTokens.CyanDarkText;
            _muteGuitarBtnBg.color = audible ? MaterialTokens.BgElevated : MaterialTokens.Amber;

            _guitarToneBtnTxt.text = LiveGuitarMonitorState.FormatToneChip(tone);
            bool isCrunch = tone == RealGuitarMonitorTone.Crunch;
            _guitarToneBtnTxt.color = isCrunch ? MaterialTokens.Gold : MaterialTokens.Cyan;
            _guitarToneBtnBg.color = isCrunch
                ? MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.18f)
                : MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.16f);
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

        private void StepLiveGuitarMonitorVolume(int deltaSteps)
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            HasActiveRealGuitarPlayer(out var rgPlayer);
            bool curHear = ResolveCurrentHearGuitar(rgPlayer);
            float curVol = SettingsManager.Settings.RealGuitarVolume.Value;
            var (nextHear, nextVol) = _guitarMixer.StepVolume(curHear, curVol, deltaSteps);
            ApplyLiveGuitarMonitorState(nextHear, nextVol);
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

        private void CycleLiveGuitarTone()
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            var nextTone = LiveGuitarMonitorState.CycleTone(SettingsManager.Settings.RealGuitarMonitorTone.Value);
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
                case "live_audio_rx":
                {
                    var next = YARG.Online.OnlineSessionManager.CycleDefaultLiveAudioListenMode();
                    GameplayManager?.OnlineCoordinator?.ApplyLiveAudioListenModeToAllRemoteSeats(next);
                    YARG.Menu.Persistent.ToastManager.ToastInformation($"Online Live Audio: {YARG.Online.OnlineSessionManager.FormatLiveAudioListenMode(next)}");
                    RefreshScreen();
                    break;
                }
                case "quick_settings":
                    Manager?.PushMenu(PauseMenuManager.Menu.QuickSettings);
                    break;
                case "restart":
                    // Keep active key cleanly synced if player clicked plain Restart instead of Apply Key & Restart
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
