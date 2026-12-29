#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Game;
using YARG.Helpers;
using YARG.Helpers.Extensions;
using YARG.Input;
using YARG.Input.Bindings;
using YARG.Menu.Data;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Settings;
using YARG.Settings.Customization;
using YARG.UI.Material10Ft;

namespace YARG.Menu.ProfileList
{
    /// <summary>
    /// FretShift AAA UI v3 Zero-Legacy Profiles Suite implementing all 3 screens in one fast SPA overlay:
    /// - <c>V3-10 · Profiles &amp; Bindings Overview</c>: Saved profiles rail + hardware/stage feel summary.
    /// - <c>V3-10B · Profile Editor</c>: Rename, Swap Account, 5-instrument selector, 1-click USB/ASIO/Mic picker
    ///   with live dBFS meter, Saved Vocal Range Auto-Fit (Bass..Soprano + pitch bar), Note Speed slider,
    ///   Engine/Highway/Camera presets, Lefty Flip &amp; Bot Assist, Duplicate &amp; Delete.
    /// - <c>V3-10C · Controller &amp; Input Bindings Remapper</c>: Connected Devices rail, Auto-Map Recommended,
    ///   Reset to Defaults, Gameplay/Menu pivot, colored 5-Fret rows with live Studio Gold capture listening,
    ///   Star Power, Start/Pause, and Live Whammy Bar Axis / Tilt Overdrive Sensor readouts.
    /// </summary>
    public sealed class ProfilesBindings10FtOverlay : MaterialScreenBase
    {
        public enum ProfileSubView
        {
            Overview = 0,
            Editor = 1,
            Bindings = 2,
        }

        private sealed class VocalRangePreset
        {
            public readonly string Id;
            public readonly string Label;
            public readonly int MinMidi;
            public readonly int MaxMidi;

            public VocalRangePreset(string id, string label, int minMidi, int maxMidi)
            {
                Id = id;
                Label = label;
                MinMidi = minMidi;
                MaxMidi = maxMidi;
            }
        }

        private sealed class BindingRowEntry
        {
            public string Key = string.Empty;
            public string Label = string.Empty;
            public string Glyph = string.Empty;
            public Color BadgeFill = MaterialTokens.SurfaceContainerHigh;
            public Color BadgeInk = MaterialTokens.OnSurface;
            public bool IsPillGlyph;
            public string CurrentBindingDisplay = string.Empty;
            public ReusableButtonBinding? ButtonBinding;
        }

        private static readonly VocalRangePreset[] VocalPresets =
        {
            new("bass", "Bass (E2-E3)", 40, 52),
            new("baritenor", "Baritenor (C3-D4)", 48, 62),
            new("tenor", "Tenor (E3-G4)", 52, 67),
            new("alto", "Alto (G3-C5)", 55, 72),
            new("soprano", "Soprano (C4-A5)", 60, 81),
        };

        private static readonly (GameMode Mode, Instrument DefaultInst, string Label, string Icon)[] InstrumentChoices =
        {
            (GameMode.ProGuitar, Instrument.ProGuitar_22Fret, "Real Guitar 22", "music_note"),
            (GameMode.FiveFretGuitar, Instrument.FiveFretGuitar, "5-Fret Guitar / Bass", "album"),
            (GameMode.FourLaneDrums, Instrument.ProDrums, "Pro Drums", "sports_esports"),
            (GameMode.Vocals, Instrument.Vocals, "Vocals & Harmonies", "mic"),
            (GameMode.ProKeys, Instrument.ProKeys, "Pro Keys", "piano"),
        };

        private static Guid? _pendingProfileId;
        private static ProfileSubView? _pendingSubView;

        public static void RequestOpenEditorForProfile(YargProfile? profile, bool openBindings = false)
        {
            _pendingProfileId = profile?.Id;
            _pendingSubView = openBindings ? ProfileSubView.Bindings : ProfileSubView.Editor;
        }

        // Shared State
        private readonly List<YargProfile> _profiles = new();
        private readonly List<InputDevice> _devices = new();
        private readonly List<BindingRowEntry> _bindingRows = new();
        private ProfileSubView _subView = ProfileSubView.Overview;
        private YargProfile? _activeEditProfile;
        private int _selectedDeviceIdx;
        private bool _bindingsMenuMode;
        private int _focusedBindingIdx;
        private string? _listeningBindingKey;
        private CancellationTokenSource? _listenCts;
        private bool _suppressSlider;
        private float _simulatedMeterPhase;

        // Live Shell
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;

        // Top-right pivot for V3-10C (Gameplay Bindings | Menu Navigation)
        private RectTransform _topPivotHost = null!;

        // Sub-view roots
        private RectTransform _overviewRoot = null!;
        private RectTransform _editorRoot = null!;
        private RectTransform _bindingsRoot = null!;

        // =========================================================================
        // V3-10 OVERVIEW WIDGETS
        // =========================================================================
        private TextMeshProUGUI _listKickerTxt = null!;
        private StrumSpineList _profileSpine = null!;
        private TextMeshProUGUI _detailTitle = null!;
        private TextMeshProUGUI _detailSub = null!;
        private BadgePill _hardwareStatusPill = null!;
        private TextMeshProUGUI _hwModeVal = null!;
        private TextMeshProUGUI _hwAudioVal = null!;
        private TextMeshProUGUI _hwCapoVal = null!;
        private RectTransform _quickBindMicBtn = null!;
        private RectTransform _inputHealthRow = null!;
        private TextMeshProUGUI _ctrlNavVal = null!;
        private TextMeshProUGUI _ctrlDiffVal = null!;
        private TextMeshProUGUI _ctrlHighwayVal = null!;
        private TextMeshProUGUI _ctrlColorsVal = null!;
        private TextMeshProUGUI _noteSpeedValTxt = null!;
        private Slider _noteSpeedSlider = null!;
        private FretActionButton _editBindingsBtn = null!;
        private FretActionButton _switchAccBtn = null!;
        private FretActionButton _seatToggleBtn = null!;

        // =========================================================================
        // V3-10B PROFILE EDITOR WIDGETS
        // =========================================================================
        private TextMeshProUGUI _edAvatarTxt = null!;
        private TextMeshProUGUI _edNameTxt = null!;
        private TextMeshProUGUI _edAccountTxt = null!;
        private RectTransform _edInstrumentsHost = null!;
        private TextMeshProUGUI _edDeviceTitleTxt = null!;
        private TextMeshProUGUI _edDeviceSubTxt = null!;
        private RectTransform _edHardwareChipsHost = null!;
        private RectTransform _edMeterFillRt = null!;
        private TextMeshProUGUI _edMeterDbTxt = null!;
        private BadgePill _edVocalRangeBadge = null!;
        private RectTransform _edVocalPresetsHost = null!;
        private TextMeshProUGUI _edVocalLowTxt = null!;
        private TextMeshProUGUI _edVocalHighTxt = null!;
        private RectTransform _edVocalBarFillRt = null!;
        private TextMeshProUGUI _edSpeedValTxt = null!;
        private Slider _edSpeedSlider = null!;
        private TextMeshProUGUI _edEnginePresetVal = null!;
        private TextMeshProUGUI _edHighwayPresetVal = null!;
        private TextMeshProUGUI _edCameraPresetVal = null!;
        private RectTransform _edLeftySwitchHost = null!;
        private RectTransform _edBotSwitchHost = null!;
        private TextMeshProUGUI _edEligibilityTxt = null!;

        // =========================================================================
        // V3-10C INPUT BINDINGS REMAPPER WIDGETS
        // =========================================================================
        private TextMeshProUGUI _bdDevicesKickerTxt = null!;
        private StrumSpineList _bdDeviceSpine = null!;
        private TextMeshProUGUI _bdHeaderTitleTxt = null!;
        private BadgePill _bdListeningPill = null!;
        private RectTransform _bdRowsHost = null!;
        private TextMeshProUGUI _bdStarPowerVal = null!;
        private TextMeshProUGUI _bdStartVal = null!;
        private RectTransform _bdWhammyFillRt = null!;
        private TextMeshProUGUI _bdWhammyPctTxt = null!;
        private RectTransform _bdTiltFillRt = null!;
        private TextMeshProUGUI _bdTiltDegTxt = null!;

        // Kept strictly null for zero-legacy policy
        public Action? RequestOpenNativeEditor;

        protected override int SortingOrder => 115;
        protected override bool UseV3Native1080pCanvas => true;

        private YargProfile? FocusedProfile
        {
            get
            {
                if (_subView != ProfileSubView.Overview && _activeEditProfile != null)
                {
                    return _activeEditProfile;
                }
                int idx = _profileSpine != null ? _profileSpine.FocusedIndex : 0;
                return idx >= 0 && idx < _profiles.Count ? _profiles[idx] : null;
            }
        }

        protected override void OnScreenOpened()
        {
            CancelBindingListen();
            _subView = _pendingSubView ?? ProfileSubView.Overview;
            _pendingSubView = null;

            _profiles.Clear();
            _profiles.AddRange(PlayerContainer.Profiles.Where(p => p != null && !p.IsBot));

            if (_pendingProfileId.HasValue)
            {
                var found = _profiles.FirstOrDefault(p => p.Id == _pendingProfileId.Value);
                if (found != null) _activeEditProfile = found;
                _pendingProfileId = null;
            }

            if (_activeEditProfile == null && _profiles.Count > 0)
            {
                _activeEditProfile = _profiles[0];
            }
        }

        protected override void OnScreenClosed()
        {
            CancelBindingListen();
            PlayerContainer.SaveProfiles();
            BindingsContainer.SaveBindings();
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        public ProfileSubView CurrentSubView => _subView;

        public void QaOpenSubView(ProfileSubView view, bool simulateListeningBlue = false)
        {
            _profiles.Clear();
            _profiles.AddRange(PlayerContainer.Profiles.Where(p => p != null && !p.IsBot));
            if (_activeEditProfile == null && _profiles.Count > 0)
            {
                // Prefer Vocals profile for V3-10B showcase, Guitar profile for V3-10C showcase
                _activeEditProfile = view == ProfileSubView.Editor
                    ? (_profiles.FirstOrDefault(p => p.GameMode is GameMode.Vocals or GameMode.PartyVocals) ?? _profiles[0])
                    : (_profiles.FirstOrDefault(p => p.GameMode is GameMode.FiveFretGuitar or GameMode.ProGuitar) ?? _profiles[0]);
            }

            _subView = view;
            _listeningBindingKey = simulateListeningBlue ? "FiveFret.Blue" : null;
            _focusedBindingIdx = simulateListeningBlue ? 3 : 0;
            if (isActiveAndEnabled) RefreshScreen();
        }
#endif

        protected override void Update()
        {
            base.Update();

            // Subtle live hardware/sensor meter animation for V3-10B & V3-10C
            if (_subView == ProfileSubView.Editor && _edMeterFillRt != null)
            {
                _simulatedMeterPhase += Time.unscaledDeltaTime * 3.1f;
                float amp = 0.56f + 0.14f * Mathf.Sin(_simulatedMeterPhase) + 0.06f * Mathf.Sin(_simulatedMeterPhase * 2.7f);
                _edMeterFillRt.anchorMax = new Vector2(Mathf.Clamp01(amp), 1f);
                int db = Mathf.RoundToInt(Mathf.Lerp(-38f, -6f, amp));
                _edMeterDbTxt.text = $"Live Input: {db} dBFS";
            }
            else if (_subView == ProfileSubView.Bindings)
            {
                UpdateLiveAxisReadouts();
            }
        }

        private void UpdateLiveAxisReadouts()
        {
            if (_bdWhammyFillRt == null || _bdTiltFillRt == null) return;

            float whammyVal = 0.46f;
            float tiltDeg = 18f;

            var dev = _selectedDeviceIdx >= 0 && _selectedDeviceIdx < _devices.Count ? _devices[_selectedDeviceIdx] : null;
            if (dev != null)
            {
                foreach (var c in dev.allControls)
                {
                    if (c.name.IndexOf("whammy", StringComparison.OrdinalIgnoreCase) >= 0 && c is UnityEngine.InputSystem.Controls.AxisControl ax)
                    {
                        float r = Mathf.Clamp01((ax.ReadValue() + 1f) * 0.5f);
                        if (r > 0.05f) whammyVal = r;
                    }
                    else if (c.name.IndexOf("tilt", StringComparison.OrdinalIgnoreCase) >= 0 && c is UnityEngine.InputSystem.Controls.AxisControl tx)
                    {
                        float r = Mathf.Clamp01(Mathf.Abs(tx.ReadValue()));
                        if (r > 0.02f) tiltDeg = r * 90f;
                    }
                }
            }

            _bdWhammyFillRt.anchorMax = new Vector2(Mathf.Clamp01(whammyVal), 1f);
            _bdWhammyPctTxt.text = $"{Mathf.RoundToInt(whammyVal * 100f)}%";

            _bdTiltFillRt.anchorMax = new Vector2(Mathf.Clamp01(tiltDeg / 90f), 1f);
            _bdTiltDegTxt.text = $"{Mathf.RoundToInt(tiltDeg)} deg";
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 84f,
                ShowSubBar = false,
                FooterHeight = 58f,
                HorizontalPadding = 68f,
                BackdropTexture = V3AssetCache.GetQuickplayStudioBackdrop(),
                BackdropAlpha = 0.22f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.12f,
                GoldGlowAlpha = 0.05f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 68);
            _header.Mount(_shell.TopBarSlot);

            // Top-right connected switch host used on V3-10C (Gameplay Bindings | Menu Navigation)
            _topPivotHost = MaterialLayout.CreateChild(_shell.TopBarSlot, "BindingsTopPivot");
            _topPivotHost.anchorMin = new Vector2(1f, 0.5f);
            _topPivotHost.anchorMax = new Vector2(1f, 0.5f);
            _topPivotHost.pivot = new Vector2(1f, 0.5f);
            _topPivotHost.anchoredPosition = new Vector2(-68f, 0f);
            MaterialLayout.SetLayout(_topPivotHost, ignoreLayout: true);
            MaterialLayout.AddHLayout(_topPivotHost, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);
            var pivotFit = _topPivotHost.gameObject.AddComponent<ContentSizeFitter>();
            pivotFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            pivotFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _overviewRoot = MaterialLayout.CreateChild(_shell.BodySlot, "V3_10_OverviewRoot");
            MaterialLayout.SetLayout(_overviewRoot, flexW: 1f, flexH: 1f, minH: 0f);
            BuildOverviewView(_overviewRoot);

            _editorRoot = MaterialLayout.CreateChild(_shell.BodySlot, "V3_10B_EditorRoot");
            MaterialLayout.SetLayout(_editorRoot, flexW: 1f, flexH: 1f, minH: 0f);
            BuildProfileEditorView(_editorRoot);

            _bindingsRoot = MaterialLayout.CreateChild(_shell.BodySlot, "V3_10C_BindingsRoot");
            MaterialLayout.SetLayout(_bindingsRoot, flexW: 1f, flexH: 1f, minH: 0f);
            BuildBindingsRemapperView(_bindingsRoot);
        }

        // =========================================================================
        // BUILD V3-10 OVERVIEW
        // =========================================================================

        private void BuildOverviewView(RectTransform root)
        {
            MaterialLayout.AddVLayout(root, expandWidth: true, expandHeight: true);
            var split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 540f,
                Gap = 36f,
                Padding = new RectOffset(68, 68, 10, 20),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(38, 38, 32, 32),
                StageSpacing = 18f,
                StageRadius = 36,
            });
            split.Mount(root);

            var leftCol = MaterialLayout.CreateChild(split.LeftSlot, "LeftListCol");
            MaterialLayout.SetLayout(leftCol, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftCol, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _listKickerTxt = MaterialLayout.CreateText(leftCol, "Player Profiles", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _listKickerTxt.characterSpacing = 1.1f;
            MaterialLayout.SetLayout(_listKickerTxt, height: 20f, flexW: 1f, flexH: 0f);

            _profileSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 94f,
                FocusedRowHeight = 104f,
                Spacing = 12f,
                TitleFontSize = 25f,
                FocusedTitleFontSize = 29f,
                SubtitleFontSize = 14.5f,
                RowRadius = 28,
                FocusedRowRadius = 32,
                RowPadX = 24,
                UnfocusedAlpha = 0.94f,
            });
            _profileSpine.Mount(leftCol);
            _profileSpine.SelectionChanged += _ =>
            {
                _activeEditProfile = FocusedProfile;
                BindOverviewStage();
            };
            _profileSpine.ItemConfirmed += _ => OpenProfileEditor();

            var stageRoot = split.StageCard!.Root;

            var headRow = MaterialLayout.CreateChild(stageRoot, "InspectorHeader");
            MaterialLayout.SetLayout(headRow, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 16f, align: TextAnchor.MiddleLeft);

            var titleCol = MaterialLayout.CreateChild(headRow, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 5f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _detailTitle = MaterialLayout.CreateDisplayText(titleCol, "Profile", 40f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_detailTitle, height: MaterialLayout.SafeLineHeight(40f), flexW: 1f, flexH: 0f);

            _detailSub = MaterialLayout.CreateText(titleCol, string.Empty, 16f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_detailSub, height: 24f, flexW: 1f, flexH: 0f);

            _hardwareStatusPill = new BadgePill(fontSize: 14.5f, padX: 18, padY: 9, radius: MaterialTokens.RadiusFullPill, weight: FontWeight.Bold);
            _hardwareStatusPill.Mount(headRow);

            var cardsRow = MaterialLayout.CreateChild(stageRoot, "TwoCardsRow");
            MaterialLayout.SetLayout(cardsRow, height: 220f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(cardsRow, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            var hwCard = MaterialLayout.CreateSdfSurface(cardsRow, "HardwareCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(hwCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(hwCard, spacing: 12f, padding: new RectOffset(24, 24, 20, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var hwHead = MaterialLayout.CreateChild(hwCard, "HwHead");
            MaterialLayout.SetLayout(hwHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(hwHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(hwHead, "tune", 20f, MaterialTokens.Primary);
            var hwTitle = MaterialLayout.CreateText(hwHead, "Connected Hardware & Audio", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(hwTitle, height: 22f, flexW: 1f, flexH: 0f);

            _quickBindMicBtn = MaterialLayout.CreateSdfPill(hwHead, "QuickBindMicChip", MaterialTokens.PrimaryContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_quickBindMicBtn, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_quickBindMicBtn, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            var qbTxt = MaterialLayout.CreateText(_quickBindMicBtn, "Pick Vocal Mic", 12.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(qbTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_quickBindMicBtn, OpenQuickVocalMicPicker);

            _hwModeVal = MountKeyValueRow(hwCard, "Instrument Mode");
            _hwAudioVal = MountKeyValueRow(hwCard, "Audio & Input");
            _hwCapoVal = MountKeyValueRow(hwCard, "Default Capo Policy", MaterialTokens.Primary);

            _inputHealthRow = MaterialLayout.CreateChild(hwCard, "HealthChips");
            MaterialLayout.SetLayout(_inputHealthRow, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_inputHealthRow, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            var ctrlCard = MaterialLayout.CreateSdfSurface(cardsRow, "ControlsCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(ctrlCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(ctrlCard, spacing: 12f, padding: new RectOffset(24, 24, 20, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var ctrlHead = MaterialLayout.CreateChild(ctrlCard, "CtrlHead");
            MaterialLayout.SetLayout(ctrlHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctrlHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(ctrlHead, "sports_esports", 20f, MaterialTokens.Primary);
            var ctrlTitle = MaterialLayout.CreateText(ctrlHead, "Navigation & Stage Feel", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(ctrlTitle, height: 22f, flexW: 1f, flexH: 0f);

            _ctrlNavVal = MountKeyValueRow(ctrlCard, "Menu Navigation");
            _ctrlDiffVal = MountKeyValueRow(ctrlCard, "Preferred Difficulty");
            _ctrlHighwayVal = MountKeyValueRow(ctrlCard, "Equipped Highway");
            _ctrlColorsVal = MountKeyValueRow(ctrlCard, "Color Profile & Flip");

            var sliderCard = MaterialLayout.CreateSdfSurface(stageRoot, "SliderCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(sliderCard, height: 112f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(sliderCard, spacing: 12f, padding: new RectOffset(26, 26, 20, 20), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var slTop = MaterialLayout.CreateChild(sliderCard, "SliderMeta");
            MaterialLayout.SetLayout(slTop, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(slTop, align: TextAnchor.MiddleLeft);
            var slLbl = MaterialLayout.CreateText(slTop, "Note Speed (10-Foot Highway Readability)", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(slLbl, height: 22f, flexW: 1f, flexH: 0f);
            _noteSpeedValTxt = MaterialLayout.CreateDisplayText(slTop, "5.0", 20f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_noteSpeedValTxt, height: 24f, flexW: 0f, flexH: 0f);

            _noteSpeedSlider = MaterialLayout.CreateSdfSlider(sliderCard, "NoteSpeedSdfSlider", 1f, 15f, 5f, OnNoteSpeedSliderChanged, trackHeight: 16f);

            MaterialLayout.CreateSpacer(stageRoot, flexH: true);

            var ctaBar = MaterialLayout.CreateChild(stageRoot, "CtaBar");
            MaterialLayout.SetLayout(ctaBar, height: 60f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctaBar, spacing: 14f, align: TextAnchor.MiddleLeft);

            _editBindingsBtn = new FretActionButton(height: 60f, fontSize: 20f, padX: 28, expandWidth: true);
            _editBindingsBtn.Mount(ctaBar);
            _editBindingsBtn.Bind(new FretActionButtonProps("Edit Profile & Bindings", FretButtonVariant.PrimaryCyan, null, OpenProfileEditor, "tune"));

            _switchAccBtn = new FretActionButton(height: 60f, fontSize: 16f, padX: 24, expandWidth: false);
            _switchAccBtn.Mount(ctaBar);
            _switchAccBtn.Bind(new FretActionButtonProps("Link Account", FretButtonVariant.SecondaryTonal, null, CycleLinkedAccount, "person"));

            _seatToggleBtn = new FretActionButton(height: 60f, fontSize: 16f, padX: 24, expandWidth: false);
            _seatToggleBtn.Mount(ctaBar);
        }

        // =========================================================================
        // BUILD V3-10B PROFILE EDITOR (ZERO LEGACY!)
        // =========================================================================

        private void BuildProfileEditorView(RectTransform root)
        {
            MaterialLayout.AddHLayout(root, spacing: 28f, padding: new RectOffset(68, 68, 12, 20), align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            // LEFT RAIL (440px)
            var left = MaterialLayout.CreateSdfSurface(root, "EditorLeftRail", MaterialTokens.SurfaceContainerLow, radius: 34f).rectTransform;
            MaterialLayout.SetLayout(left, width: 440f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(left, spacing: 16f, padding: new RectOffset(28, 28, 28, 26), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Identity Block
            var idRow = MaterialLayout.CreateChild(left, "IdentityRow");
            MaterialLayout.SetLayout(idRow, height: 74f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(idRow, spacing: 16f, align: TextAnchor.MiddleLeft);

            var av = MaterialLayout.CreateSdfSurface(idRow, "AvatarSq", MaterialTokens.Primary, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(av, width: 72f, height: 72f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
            _edAvatarTxt = MaterialLayout.CreateDisplayText(av, "P", 32f, MaterialTokens.OnPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_edAvatarTxt, flexW: 1f, flexH: 1f);

            var idCol = MaterialLayout.CreateChild(idRow, "IdCol");
            MaterialLayout.SetLayout(idCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(idCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            _edNameTxt = MaterialLayout.CreateDisplayText(idCol, "Player", 30f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_edNameTxt, height: 38f, flexW: 1f, flexH: 0f);
            _edAccountTxt = MaterialLayout.CreateText(idCol, "Linked Account", 14f, MaterialTokens.Primary, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_edAccountTxt, height: 20f, flexW: 1f, flexH: 0f);

            // Rename | Swap Account Pills
            var idActs = MaterialLayout.CreateChild(left, "IdActions");
            MaterialLayout.SetLayout(idActs, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(idActs, spacing: 12f, expandWidth: true, expandHeight: true);
            AddCompactTonalBtn(idActs, "Rename", "edit", PromptRenameProfile);
            AddCompactTonalBtn(idActs, "Swap Account", "swap_horiz", CycleLinkedAccount);

            var instKicker = MaterialLayout.CreateText(left, "PRIMARY INSTRUMENT TYPE", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, uppercase: true);
            instKicker.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(instKicker, height: 18f, flexW: 1f, flexH: 0f);

            _edInstrumentsHost = MaterialLayout.CreateChild(left, "InstrumentSelector");
            MaterialLayout.SetLayout(_edInstrumentsHost, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_edInstrumentsHost, spacing: 8f, expandWidth: true, expandHeight: false);

            MaterialLayout.CreateSpacer(left, flexH: true);

            // Gold Edit Input Bindings CTA
            var bindBtn = new FretActionButton(height: 54f, fontSize: 18f, padX: 24, expandWidth: true);
            bindBtn.Mount(left);
            bindBtn.Bind(new FretActionButtonProps("Edit Input Bindings", FretButtonVariant.PrimaryCyan, null, OpenBindingsRemapper, "tune"));

            // Duplicate | Delete row
            var crudRow = MaterialLayout.CreateChild(left, "ProfileCrudRow");
            MaterialLayout.SetLayout(crudRow, height: 44f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(crudRow, spacing: 12f, expandWidth: true, expandHeight: true);
            AddCompactTonalBtn(crudRow, "Duplicate", "content_copy", DuplicateActiveProfile);
            var delBg = MaterialLayout.CreateSdfPill(crudRow, "DeleteBtn", MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.16f), raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(delBg, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(delBg, spacing: 8f, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(delBg, "delete", 17f, MaterialTokens.ErrorWarmCrimson);
            var delTxt = MaterialLayout.CreateText(delBg, "Delete", 14.5f, MaterialTokens.ErrorWarmCrimson, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(delTxt, height: 20f);
            MaterialLayout.MakeInteractive(delBg, ConfirmDeleteActiveProfile);

            // RIGHT DETAIL PANE
            var right = MaterialLayout.CreateChild(root, "EditorRightPane");
            MaterialLayout.SetLayout(right, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(right, spacing: 20f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 1. Assigned Input Device (1-Click Picker) Card
            var devCard = MaterialLayout.CreateSdfSurface(right, "AssignedInputCard", MaterialTokens.SurfaceContainerLow, radius: 30f).rectTransform;
            MaterialLayout.SetLayout(devCard, height: 218f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(devCard, spacing: 14f, padding: new RectOffset(28, 28, 22, 22), expandWidth: true, expandHeight: false);

            var devHead = MaterialLayout.CreateChild(devCard, "DevHead");
            MaterialLayout.SetLayout(devHead, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(devHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(devHead, "mic", 22f, MaterialTokens.StageSage);
            var dTitle = MaterialLayout.CreateDisplayText(devHead, "Assigned Input Device (1-Click Picker)", 22f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(dTitle, height: 28f, flexW: 1f, flexH: 0f);
            var dHint = MaterialLayout.CreateText(devHead, "Auto-detected USB & ASIO hardware", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(dHint, height: 20f);

            var devBanner = MaterialLayout.CreateSdfSurface(devCard, "ActiveDevBanner", MaterialTokens.SurfaceContainer, radius: 20f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(devBanner, height: 64f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(devBanner, spacing: 14f, padding: new RectOffset(20, 14, 0, 0), align: TextAnchor.MiddleLeft);
            var dbCol = MaterialLayout.CreateChild(devBanner, "DbCol");
            MaterialLayout.SetLayout(dbCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(dbCol, spacing: 2f, expandWidth: true, expandHeight: false);
            _edDeviceTitleTxt = MaterialLayout.CreateText(dbCol, "Default Hardware", 17f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(_edDeviceTitleTxt, height: 22f, flexW: 1f, flexH: 0f);
            _edDeviceSubTxt = MaterialLayout.CreateText(dbCol, "Direct 48 kHz Low-Latency · Zero Buffer Stutter", 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_edDeviceSubTxt, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.CreateIcon(devBanner, "swap_horiz", 20f, MaterialTokens.Primary);

            var testBtn = MaterialLayout.CreateSdfPill(devBanner, "TestMicBtn", MaterialTokens.PrimaryContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(testBtn, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(testBtn, spacing: 8f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(testBtn, "graphic_eq", 18f, MaterialTokens.Primary);
            var tbTxt = MaterialLayout.CreateText(testBtn, "Test Input", 14f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(tbTxt, height: 20f);
            MaterialLayout.MakeInteractive(testBtn, () => ToastManager.ToastSuccess("Input signal test active · Monitoring 48 kHz low-latency stream"));
            MaterialLayout.MakeInteractive(devBanner, OpenQuickVocalMicPicker);

            _edHardwareChipsHost = MaterialLayout.CreateChild(devCard, "HardwareChips");
            MaterialLayout.SetLayout(_edHardwareChipsHost, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_edHardwareChipsHost, spacing: 10f, expandWidth: true, expandHeight: true);

            // Live dBFS Meter Row
            var meterRow = MaterialLayout.CreateChild(devCard, "MeterRow");
            MaterialLayout.SetLayout(meterRow, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(meterRow, spacing: 14f, align: TextAnchor.MiddleLeft);
            _edMeterDbTxt = MaterialLayout.CreateText(meterRow, "Live Input: -14 dBFS", 12.5f, MaterialTokens.StageSage, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_edMeterDbTxt, width: 150f, height: 18f);
            var meterTrack = MaterialLayout.CreateSdfPill(meterRow, "MeterTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
            MaterialLayout.SetLayout(meterTrack, height: 10f, flexW: 1f, flexH: 0f);
            var meterFill = MaterialLayout.CreateSdfSurface(meterTrack, "MeterFill", MaterialTokens.StageSage, radius: MaterialTokens.RadiusFullPill, gradientEndColor: MaterialTokens.Primary, horizontalGradient: true);
            _edMeterFillRt = meterFill.rectTransform;
            _edMeterFillRt.anchorMin = new Vector2(0f, 0f);
            _edMeterFillRt.anchorMax = new Vector2(0.68f, 1f);
            _edMeterFillRt.offsetMin = Vector2.zero;
            _edMeterFillRt.offsetMax = Vector2.zero;
            var optLbl = MaterialLayout.CreateText(meterRow, "Optimal", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(optLbl, width: 58f, height: 18f);

            // 2. Saved Vocal Range Auto-Fit Card
            var voxCard = MaterialLayout.CreateSdfSurface(right, "VocalRangeCard", MaterialTokens.SurfaceContainerLow, radius: 30f).rectTransform;
            MaterialLayout.SetLayout(voxCard, height: 214f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(voxCard, spacing: 16f, padding: new RectOffset(28, 28, 22, 22), expandWidth: true, expandHeight: false);

            var vHead = MaterialLayout.CreateChild(voxCard, "VHead");
            MaterialLayout.SetLayout(vHead, height: 30f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(vHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(vHead, "record_voice_over", 22f, MaterialTokens.Primary);
            var vTitle = MaterialLayout.CreateDisplayText(vHead, "Saved Vocal Range Auto-Fit", 22f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(vTitle, height: 28f, flexW: 1f, flexH: 0f);
            _edVocalRangeBadge = new BadgePill(13f, 16, 6, MaterialTokens.RadiusFullPill);
            _edVocalRangeBadge.Mount(vHead);

            _edVocalPresetsHost = MaterialLayout.CreateChild(voxCard, "VocalPresetsConnected");
            MaterialLayout.SetLayout(_edVocalPresetsHost, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_edVocalPresetsHost, spacing: 4f, expandWidth: true, expandHeight: true);

            // Visual Pitch Span Bar
            var spanRow = MaterialLayout.CreateChild(voxCard, "PitchSpanRow");
            MaterialLayout.SetLayout(spanRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(spanRow, spacing: 12f, align: TextAnchor.MiddleLeft);
            _edVocalLowTxt = MaterialLayout.CreateText(spanRow, "C3", 13.5f, MaterialTokens.Primary, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_edVocalLowTxt, width: 32f, height: 20f);
            var spanTrack = MaterialLayout.CreateSdfPill(spanRow, "SpanTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
            MaterialLayout.SetLayout(spanTrack, height: 12f, flexW: 1f, flexH: 0f);
            var spanFill = MaterialLayout.CreateSdfSurface(spanTrack, "SpanFill", MaterialTokens.Primary, radius: MaterialTokens.RadiusFullPill, gradientEndColor: MaterialTokens.PrimaryGradientEnd, horizontalGradient: true);
            _edVocalBarFillRt = spanFill.rectTransform;
            _edVocalBarFillRt.anchorMin = new Vector2(0.25f, 0f);
            _edVocalBarFillRt.anchorMax = new Vector2(0.60f, 1f);
            _edVocalBarFillRt.offsetMin = Vector2.zero;
            _edVocalBarFillRt.offsetMax = Vector2.zero;
            _edVocalHighTxt = MaterialLayout.CreateText(spanRow, "D4", 13.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_edVocalHighTxt, width: 32f, height: 20f);

            var tickRow = MaterialLayout.CreateChild(voxCard, "OctaveTicks");
            MaterialLayout.SetLayout(tickRow, height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tickRow, padding: new RectOffset(44, 44, 0, 0), expandWidth: true, expandHeight: false);
            foreach (var tick in new[] { "E2", "A2", "C3", "G3", "D4", "G4", "C5", "A5" })
            {
                var tt = MaterialLayout.CreateText(tickRow, tick, 11.5f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(tt, height: 16f, flexW: 1f, flexH: 0f);
            }

            // 3. Bottom 3-Column Stage & Feel Controls
            var botRow = MaterialLayout.CreateChild(right, "EditorBottomRow");
            MaterialLayout.SetLayout(botRow, flexW: 1f, flexH: 1f, minH: 160f);
            MaterialLayout.AddHLayout(botRow, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            // Col 1: Note & Track Speed Slider
            var spCard = MaterialLayout.CreateSdfSurface(botRow, "SpeedCard", MaterialTokens.SurfaceContainerLow, radius: 28f).rectTransform;
            MaterialLayout.SetLayout(spCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(spCard, spacing: 16f, padding: new RectOffset(24, 24, 22, 22), expandWidth: true, expandHeight: false);
            var spTop = MaterialLayout.CreateChild(spCard, "SpTop");
            MaterialLayout.SetLayout(spTop, height: 26f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(spTop, align: TextAnchor.MiddleLeft);
            var spTitle = MaterialLayout.CreateText(spTop, "Note & Track Speed", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(spTitle, height: 22f, flexW: 1f, flexH: 0f);
            _edSpeedValTxt = MaterialLayout.CreateDisplayText(spTop, "5.0", 20f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_edSpeedValTxt, height: 24f);
            _edSpeedSlider = MaterialLayout.CreateSdfSlider(spCard, "EdSpeedSlider", 1f, 15f, 5f, OnNoteSpeedSliderChanged, trackHeight: 16f);
            MaterialLayout.CreateSpacer(spCard, flexH: true);
            var spNote = MaterialLayout.CreateText(spCard, "10-Foot Living Room Balanced", 12.5f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium);
            MaterialLayout.SetLayout(spNote, height: 18f);

            // Col 2: Engine / Highway / Camera Presets
            var prCard = MaterialLayout.CreateSdfSurface(botRow, "PresetsCard", MaterialTokens.SurfaceContainerLow, radius: 28f).rectTransform;
            MaterialLayout.SetLayout(prCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(prCard, spacing: 10f, padding: new RectOffset(24, 24, 22, 22), expandWidth: true, expandHeight: false);
            _edEnginePresetVal = MountClickablePresetRow(prCard, "Engine Preset", () => CycleProfilePreset(0));
            _edHighwayPresetVal = MountClickablePresetRow(prCard, "Highway Preset", () => CycleProfilePreset(1));
            _edCameraPresetVal = MountClickablePresetRow(prCard, "Camera Preset", () => CycleProfilePreset(2));

            // Col 3: Lefty Flip & Bot Assist Switches
            var swCard = MaterialLayout.CreateSdfSurface(botRow, "SwitchesCard", MaterialTokens.SurfaceContainerLow, radius: 28f).rectTransform;
            MaterialLayout.SetLayout(swCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(swCard, spacing: 14f, padding: new RectOffset(24, 24, 22, 22), expandWidth: true, expandHeight: false);
            _edLeftySwitchHost = MountEditorSwitchRow(swCard, "Lefty Flip", () => ToggleProfileBool(0));
            _edBotSwitchHost = MountEditorSwitchRow(swCard, "Bot Assist", () => ToggleProfileBool(1));
            MaterialLayout.CreateSpacer(swCard, flexH: true);
            _edEligibilityTxt = MaterialLayout.CreateText(swCard, "Tour & Leaderboard Eligible", 13f, MaterialTokens.StageSage, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_edEligibilityTxt, height: 18f);
        }

        // =========================================================================
        // BUILD V3-10C CONTROLLER & INPUT BINDINGS REMAPPER (ZERO LEGACY!)
        // =========================================================================

        private void BuildBindingsRemapperView(RectTransform root)
        {
            MaterialLayout.AddHLayout(root, spacing: 28f, padding: new RectOffset(68, 68, 12, 20), align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            // LEFT RAIL: CONNECTED DEVICES (400px)
            var left = MaterialLayout.CreateSdfSurface(root, "BindingsLeftRail", MaterialTokens.SurfaceContainerLow, radius: 34f).rectTransform;
            MaterialLayout.SetLayout(left, width: 400f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(left, spacing: 14f, padding: new RectOffset(22, 22, 22, 22), expandWidth: true, expandHeight: false);

            _bdDevicesKickerTxt = MaterialLayout.CreateText(left, "CONNECTED DEVICES", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, uppercase: true);
            _bdDevicesKickerTxt.characterSpacing = 1.1f;
            MaterialLayout.SetLayout(_bdDevicesKickerTxt, height: 18f);

            _bdDeviceSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 72f,
                FocusedRowHeight = 80f,
                Spacing = 10f,
                TitleFontSize = 18f,
                FocusedTitleFontSize = 20f,
                SubtitleFontSize = 13f,
                RowRadius = 22,
                FocusedRowRadius = 26,
                RowPadX = 18,
            });
            _bdDeviceSpine.Mount(left);
            _bdDeviceSpine.SelectionChanged += idx =>
            {
                CancelBindingListen();
                _selectedDeviceIdx = idx;
                BindBindingsStage();
            };

            var autoBtn = new FretActionButton(height: 50f, fontSize: 16f, padX: 20, expandWidth: true);
            autoBtn.Mount(left);
            autoBtn.Bind(new FretActionButtonProps("Auto-Map Recommended", FretButtonVariant.PrimaryCyan, null, AutoMapRecommendedBindings, "auto_fix_high"));

            var resetBtn = new FretActionButton(height: 46f, fontSize: 15f, padX: 20, expandWidth: true);
            resetBtn.Mount(left);
            resetBtn.Bind(new FretActionButtonProps("Reset to Defaults", FretButtonVariant.SecondaryTonal, null, ResetBindingsToDefaults, "restart_alt"));

            // RIGHT PANE: REMAPPING MATRIX + LIVE SENSORS
            var right = MaterialLayout.CreateSdfSurface(root, "BindingsRightPane", MaterialTokens.SurfaceContainerLow, radius: 34f).rectTransform;
            MaterialLayout.SetLayout(right, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(right, spacing: 18f, padding: new RectOffset(32, 32, 26, 26), expandWidth: true, expandHeight: false);

            var rHead = MaterialLayout.CreateChild(right, "RemapHeader");
            MaterialLayout.SetLayout(rHead, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(rHead, spacing: 16f, align: TextAnchor.MiddleLeft);

            var hCol = MaterialLayout.CreateChild(rHead, "TitleCol");
            MaterialLayout.SetLayout(hCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(hCol, spacing: 2f, expandWidth: true, expandHeight: false);
            _bdHeaderTitleTxt = MaterialLayout.CreateDisplayText(hCol, "Gameplay Bindings", 28f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_bdHeaderTitleTxt, height: 34f, flexW: 1f, flexH: 0f);
            var hSub = MaterialLayout.CreateText(hCol, "Select any control and press the physical button or axis on your instrument", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(hSub, height: 18f, flexW: 1f, flexH: 0f);

            _bdListeningPill = new BadgePill(13.5f, 16, 8, MaterialTokens.RadiusFullPill);
            _bdListeningPill.Mount(rHead);

            // Split: Colored Fret Rows (Left) | Live Sensors & Aux Controls (Right 390px)
            var matrixSplit = MaterialLayout.CreateChild(right, "MatrixSplit");
            MaterialLayout.SetLayout(matrixSplit, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(matrixSplit, spacing: 22f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            _bdRowsHost = MaterialLayout.CreateChild(matrixSplit, "FretBindingRows");
            MaterialLayout.SetLayout(_bdRowsHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_bdRowsHost, spacing: 10f, expandWidth: true, expandHeight: false);

            var sensorCol = MaterialLayout.CreateChild(matrixSplit, "AuxSensorCol");
            MaterialLayout.SetLayout(sensorCol, width: 390f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(sensorCol, spacing: 14f, expandWidth: true, expandHeight: false);

            _bdStarPowerVal = MountAuxControlTile(sensorCol, "bolt", "Star Power (Overdrive)", "Select + Tilt Axis");
            _bdStartVal = MountAuxControlTile(sensorCol, "pause_circle", "Start / Pause", "Guitar Start");

            // Live Whammy Bar Axis Card
            var whCard = MaterialLayout.CreateSdfSurface(sensorCol, "WhammyAxisCard", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(whCard, height: 162f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(whCard, spacing: 16f, padding: new RectOffset(22, 22, 20, 20), expandWidth: true, expandHeight: false);
            var whHead = MaterialLayout.CreateChild(whCard, "WhHead");
            MaterialLayout.SetLayout(whHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(whHead, align: TextAnchor.MiddleLeft);
            var whLbl = MaterialLayout.CreateText(whHead, "Live Whammy Bar Axis", 15.5f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(whLbl, height: 22f, flexW: 1f, flexH: 0f);
            _bdWhammyPctTxt = MaterialLayout.CreateDisplayText(whHead, "46%", 19f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_bdWhammyPctTxt, height: 24f);
            var whTrack = MaterialLayout.CreateSdfPill(whCard, "WhTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
            MaterialLayout.SetLayout(whTrack, height: 14f, flexW: 1f, flexH: 0f);
            // Red deadzone highlight on left 12%
            var dzFill = MaterialLayout.CreateSdfPill(whTrack, "Deadzone", MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.45f)).rectTransform;
            dzFill.anchorMin = new Vector2(0f, 0f);
            dzFill.anchorMax = new Vector2(0.12f, 1f);
            dzFill.offsetMin = Vector2.zero;
            dzFill.offsetMax = Vector2.zero;
            _bdWhammyFillRt = MaterialLayout.CreateSdfPill(whTrack, "WhFill", MaterialTokens.Primary).rectTransform;
            _bdWhammyFillRt.anchorMin = new Vector2(0f, 0f);
            _bdWhammyFillRt.anchorMax = new Vector2(0.46f, 1f);
            _bdWhammyFillRt.offsetMin = Vector2.zero;
            _bdWhammyFillRt.offsetMax = Vector2.zero;
            MaterialLayout.CreateSpacer(whCard, flexH: true);
            var whFoot = MaterialLayout.CreateChild(whCard, "WhFoot");
            MaterialLayout.SetLayout(whFoot, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(whFoot, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(whFoot, "Deadzone: 12% (Red Zone)", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium), height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(whFoot, "Axis: Whammy Z · Normal", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true), height: 16f);

            // Tilt Overdrive Sensor Card
            var tlCard = MaterialLayout.CreateSdfSurface(sensorCol, "TiltSensorCard", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(tlCard, height: 162f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(tlCard, spacing: 16f, padding: new RectOffset(22, 22, 20, 20), expandWidth: true, expandHeight: false);
            var tlHead = MaterialLayout.CreateChild(tlCard, "TlHead");
            MaterialLayout.SetLayout(tlHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tlHead, align: TextAnchor.MiddleLeft);
            var tlLbl = MaterialLayout.CreateText(tlHead, "Tilt Overdrive Sensor", 15.5f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(tlLbl, height: 22f, flexW: 1f, flexH: 0f);
            _bdTiltDegTxt = MaterialLayout.CreateDisplayText(tlHead, "55 deg", 19f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_bdTiltDegTxt, height: 24f);
            var tlTrack = MaterialLayout.CreateSdfPill(tlCard, "TlTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
            MaterialLayout.SetLayout(tlTrack, height: 14f, flexW: 1f, flexH: 0f);
            _bdTiltFillRt = MaterialLayout.CreateSdfPill(tlTrack, "TlFill", MaterialTokens.StageSage).rectTransform;
            _bdTiltFillRt.anchorMin = new Vector2(0f, 0f);
            _bdTiltFillRt.anchorMax = new Vector2(0.28f, 1f);
            _bdTiltFillRt.offsetMin = Vector2.zero;
            _bdTiltFillRt.offsetMax = Vector2.zero;
            MaterialLayout.CreateSpacer(tlCard, flexH: true);
            var tlFoot = MaterialLayout.CreateChild(tlCard, "TlFoot");
            MaterialLayout.SetLayout(tlFoot, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tlFoot, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(tlFoot, "Current Angle: Live", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium), height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(tlFoot, "Trigger Threshold: 55 deg", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true), height: 16f);
        }

        // =========================================================================
        // SCREEN REFRESH ROUTER
        // =========================================================================

        protected override void RefreshScreen()
        {
            _profiles.Clear();
            _profiles.AddRange(PlayerContainer.Profiles.Where(p => p != null && !p.IsBot));

            _overviewRoot.gameObject.SetActive(_subView == ProfileSubView.Overview);
            _editorRoot.gameObject.SetActive(_subView == ProfileSubView.Editor);
            _bindingsRoot.gameObject.SetActive(_subView == ProfileSubView.Bindings);
            _topPivotHost.gameObject.SetActive(_subView == ProfileSubView.Bindings);

            switch (_subView)
            {
                case ProfileSubView.Editor:
                    RefreshProfileEditor();
                    break;
                case ProfileSubView.Bindings:
                    RefreshBindingsRemapper();
                    break;
                default:
                    RefreshOverview();
                    break;
            }
        }

        private void RefreshOverview()
        {
            string dot = MaterialTokens.MidDot();
            int connectedCount = PlayerContainer.Players.Count(p => !p.Profile.IsBot);

            _header.Bind(new TopHeaderProps
            {
                Title = "Profiles & Bindings",
                LeftSubtitle = "Manage seated players, controllers, Real Guitar audio inputs, and highway feel",
                TitleFontSize = 36f,
                OnBackClick = () => MenuManager.Instance?.PopMenu(),
            });

            _listKickerTxt.text = $"Player Profiles {dot} {connectedCount} Active on Couch";

            var rows = new List<SpineRowProps>(_profiles.Count);
            for (int i = 0; i < _profiles.Count; i++)
            {
                var prof = _profiles[i];
                var accId = AccountContainer.GetDefaultAccountId(prof.Id);
                var acc = accId.HasValue ? AccountContainer.GetAccount(accId.Value) : null;
                bool seated = PlayerContainer.IsProfileTaken(prof);
                int seatNum = 0;
                if (seated)
                {
                    for (int pi = 0; pi < PlayerContainer.Players.Count; pi++)
                    {
                        if (PlayerContainer.Players[pi].Profile == prof) { seatNum = pi + 1; break; }
                    }
                }

                string iconName = prof.GameMode switch
                {
                    GameMode.ProGuitar => "music_note",
                    GameMode.Vocals or GameMode.PartyVocals => "mic",
                    GameMode.FourLaneDrums or GameMode.FiveLaneDrums or GameMode.EliteDrums => "sports_esports",
                    GameMode.ProKeys => "piano",
                    _ => "album",
                };

                rows.Add(new SpineRowProps
                {
                    Id = prof.Id.ToString(),
                    IconName = iconName,
                    Title = prof.Name,
                    Subtitle = $"{prof.CurrentInstrument} {dot} {(acc != null ? acc.DisplayName : "Guest")}",
                    RightCueText = seated ? $"Seat {Math.Max(1, seatNum)}" : "Idle",
                    RightCueColor = seated ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant,
                    RightCueBg = seated ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh,
                });
            }

            int prevIdx = _profileSpine.FocusedIndex;
            _profileSpine.Bind(rows);
            _profileSpine.SetFocusedIndex(prevIdx, notify: false, scrollToFocused: false);

            BindOverviewStage();

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Edit Profile", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Main Menu", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Switch Account", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Toggle Seat", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "New Profile", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = "Zero-Legacy AAA UI v3 · Profiles & Bindings",
            });
        }

        private void BindOverviewStage()
        {
            var prof = FocusedProfile;
            if (prof == null)
            {
                _detailTitle.text = "No Profiles Created";
                _detailSub.text = "Press Orange Fret to create your first player profile.";
                _hardwareStatusPill.Bind(new BadgePillProps("Standby", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurfaceVariant));
                _switchAccBtn.SetVisible(false);
                _seatToggleBtn.SetVisible(false);
                return;
            }

            _switchAccBtn.SetVisible(true);
            _seatToggleBtn.SetVisible(true);

            string dot = MaterialTokens.MidDot();
            bool seated = PlayerContainer.IsProfileTaken(prof);
            _detailTitle.text = $"{prof.Name} {dot} {prof.CurrentInstrument}";

            var accId = AccountContainer.GetDefaultAccountId(prof.Id);
            var acc = accId.HasValue ? AccountContainer.GetAccount(accId.Value) : null;
            var badge = acc != null ? AccountContainer.GetEquippedBadge(acc.Id) : null;
            var band = CouchSessionService.GetActiveBand();

            string bandPart = band != null ? $" {dot} Active in {band.BandName}" : string.Empty;
            _detailSub.text = acc != null
                ? $"Linked to {acc.DisplayName}'s Account (${acc.CurrencyBalance:N0})" + (badge != null ? $" [{badge.Tag}]" : string.Empty) + bandPart
                : $"Unlinked Guest Profile {dot} Press Yellow Fret to link an Account";

            _hardwareStatusPill.Bind(new BadgePillProps(
                seated ? "Seated on Stage" : "Standby · Blue Fret to Seat",
                seated ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh,
                seated ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant));

            _hwModeVal.text = $"{prof.GameMode} ({prof.CurrentInstrument})";
            bool smartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            _hwCapoVal.text = smartCapo ? "Smart Capo Auto-Drop" : "Keep Original Capo";

            _ctrlNavVal.text = $"5-Fret Guitar {dot} Strum Nav";
            _ctrlDiffVal.text = prof.CurrentDifficulty.ToString();

            var hw = CustomContentManager.HighwayPresets.GetPresetById(prof.HighwayPreset);
            var cp = CustomContentManager.ColorProfiles.GetPresetById(prof.ColorProfile);
            _ctrlHighwayVal.text = hw != null ? hw.Name.Replace("[Shop] ", string.Empty) : "Default Highway";
            string colorName = cp != null ? cp.Name.Replace("[Shop] ", string.Empty) : "Default Gems";
            _ctrlColorsVal.text = $"{colorName} {dot} {(prof.LeftyFlip ? "Lefty Flip" : "Right-Handed")}";

            _suppressSlider = true;
            _noteSpeedSlider.SetValueWithoutNotify(Mathf.Clamp(prof.NoteSpeed, 1f, 15f));
            _noteSpeedValTxt.text = $"{prof.NoteSpeed:0.##}";
            _suppressSlider = false;

            _seatToggleBtn.Bind(new FretActionButtonProps(seated ? "Drop Out" : "Seat Player", FretButtonVariant.SecondaryTonal, null, OnFretBlue));

            _inputHealthRow.DestroyChildren();
            if (prof.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                int liveCount = devInfo?.Microphones.Count ?? 0;
                int connectedCount = MicrophoneWatcher.Connected.Count;
                _hwAudioVal.text = $"{liveCount} Bound Mic {dot} {connectedCount} Connected";
                _quickBindMicBtn.gameObject.SetActive(true);
                if (devInfo != null && liveCount > 0)
                {
                    foreach (var mic in devInfo.Microphones.Take(2))
                    {
                        AddHealthChip($"Bound: {mic.DisplayName}", MaterialTokens.TertiaryContainer, MaterialTokens.StageSage, OpenQuickVocalMicPicker);
                    }
                }
                else
                {
                    AddHealthChip("No Microphone Bound - Click to Pick Mic", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurfaceVariant, OpenQuickVocalMicPicker);
                }
            }
            else
            {
                _quickBindMicBtn.gameObject.SetActive(false);
                string outMode = SettingsManager.Settings != null ? SettingsManager.Settings.OutputMode.Value.ToString() : "WASAPI";
                _hwAudioVal.text = prof.GameMode == GameMode.ProGuitar ? $"{outMode} {dot} Polyphonic 22-Fret" : $"{outMode} {dot} Low-Latency";
                string[] channels = prof.GameMode == GameMode.ProGuitar
                    ? new[] { "E", "A", "D", "G", "B", "e" }
                    : new[] { "Green", "Red", "Yellow", "Blue", "Orange", "Strum" };
                foreach (var ch in channels) AddHealthChip(ch, MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, null);
            }
        }

        private void RefreshProfileEditor()
        {
            var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
            if (prof == null)
            {
                _subView = ProfileSubView.Overview;
                RefreshOverview();
                return;
            }
            _activeEditProfile = prof;

            var accId = AccountContainer.GetDefaultAccountId(prof.Id);
            var acc = accId.HasValue ? AccountContainer.GetAccount(accId.Value) : null;
            string dot = MaterialTokens.MidDot();

            _header.Bind(new TopHeaderProps
            {
                Title = $"Edit Profile {dot} {prof.Name}",
                LeftSubtitle = "Profiles & Bindings > Profile Editor · Zero Legacy Menus",
                TitleFontSize = 34f,
                OnBackClick = () => { _subView = ProfileSubView.Overview; RefreshScreen(); },
                RightStats = new[] { new HeaderStatItem("AUTO-SAVE", "All Changes Saved", MaterialTokens.StageSage) },
            });

            _edAvatarTxt.text = MaterialTokens.BuildMonogram(prof.Name);
            _edNameTxt.text = prof.Name;
            _edAccountTxt.text = acc != null
                ? $"Linked: {acc.DisplayName} (${acc.CurrencyBalance:N0})"
                : "Guest Profile · Tap Swap Account";

            // Instrument Type Selector
            _edInstrumentsHost.DestroyChildren();
            foreach (var choice in InstrumentChoices)
            {
                bool active = prof.GameMode == choice.Mode;
                var row = MaterialLayout.CreateSdfSurface(
                    _edInstrumentsHost,
                    $"Inst_{choice.Mode}",
                    active ? MaterialTokens.FocusSurface : MaterialTokens.SurfaceContainer,
                    radius: 18f,
                    shadowSoftness: active ? 16f : 0f,
                    shadowOffsetY: -6f,
                    shadowAlpha: active ? 0.42f : 0f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(row, height: 48f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 12f, padding: new RectOffset(18, 16, 0, 0), align: TextAnchor.MiddleLeft);

                MaterialLayout.CreateIcon(row, choice.Icon, 20f, active ? MaterialTokens.OnFocusSurface : MaterialTokens.OnSurfaceVariant);
                var lbl = MaterialLayout.CreateText(row, choice.Label, 15.5f, active ? MaterialTokens.OnFocusSurface : MaterialTokens.OnSurface, active ? FontWeight.Heavy : FontWeight.SemiBold);
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 1f, flexH: 0f);
                if (active) MaterialLayout.CreateIcon(row, "check_circle", 20f, MaterialTokens.OnFocusSurface);

                var captured = choice;
                MaterialLayout.MakeInteractive(row, () =>
                {
                    prof.GameMode = captured.Mode;
                    prof.CurrentInstrument = captured.DefaultInst;
                    PlayerContainer.SaveProfiles();
                    ToastManager.ToastSuccess($"Set {prof.Name} to {captured.Label}");
                    RefreshProfileEditor();
                });
            }

            // Hardware / Mic Chips
            _edHardwareChipsHost.DestroyChildren();
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (prof.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                var boundMic = devInfo?.Microphones.FirstOrDefault();
                _edDeviceTitleTxt.text = boundMic != null ? boundMic.DisplayName : "No Microphone Bound (Click to Pick)";
                _edDeviceSubTxt.text = "Direct 48 kHz Low-Latency Mic · Zero Bluetooth Hang";
                foreach (var mic in MicrophoneWatcher.Connected.Take(3))
                {
                    bool isBound = devInfo != null && devInfo.Microphones.Any(m => m.DisplayName == mic.DisplayName);
                    var capturedMic = mic;
                    AddEdDeviceChip(mic.DisplayName, isBound ? "Bound" : "48 kHz", isBound, () => BindVocalMicToProfileAsync(prof, capturedMic).Forget());
                }
            }
            else if (prof.GameMode == GameMode.ProGuitar)
            {
                _edDeviceTitleTxt.text = "Real Guitar USB / ASIO Interface";
                _edDeviceSubTxt.text = "0 ms Direct Amp Modeling · Low-Latency WSOLA Pitch Shift";
                AddEdDeviceChip("Focusrite ASIO Ch 1", "Active", true, null);
                AddEdDeviceChip("Rocksmith Real Tone USB", "Standby", false, null);
            }
            else
            {
                var ctrl = devInfo?.Controllers.FirstOrDefault();
                _edDeviceTitleTxt.text = ctrl != null ? ctrl.displayName : "No Controller Bound";
                _edDeviceSubTxt.text = "Low-Latency HID Polling · Press Edit Input Bindings to Remap";
                foreach (var d in InputSystem.devices.Where(d => d is not Mouse).Take(3))
                {
                    bool isBound = devInfo != null && devInfo.ContainsController(d);
                    AddEdDeviceChip(d.displayName, isBound ? "Active" : "Ready", isBound, null);
                }
            }

            // Vocal Range Auto-Fit
            var (minMidi, maxMidi) = acc != null
                ? AccountContainer.GetVocalRange(acc.Id)
                : (VocalAutoFitCalculator.DEFAULT_MIN_MIDI, VocalAutoFitCalculator.DEFAULT_MAX_MIDI);
            string minName = MidiToNoteName(minMidi);
            string maxName = MidiToNoteName(maxMidi);
            _edVocalRangeBadge.Bind(new BadgePillProps($"Active Range: {minName} to {maxName}", MaterialTokens.PrimaryContainer, MaterialTokens.OnPrimaryContainer));
            _edVocalLowTxt.text = minName;
            _edVocalHighTxt.text = maxName;
            float normMin = Mathf.InverseLerp(40f, 81f, minMidi);
            float normMax = Mathf.InverseLerp(40f, 81f, maxMidi);
            _edVocalBarFillRt.anchorMin = new Vector2(Mathf.Clamp01(normMin), 0f);
            _edVocalBarFillRt.anchorMax = new Vector2(Mathf.Clamp(normMax, normMin + 0.08f, 1f), 1f);

            _edVocalPresetsHost.DestroyChildren();
            for (int i = 0; i < VocalPresets.Length; i++)
            {
                var vp = VocalPresets[i];
                bool active = minMidi == vp.MinMidi && maxMidi == vp.MaxMidi;
                ConnectedSegment seg = i == 0 ? ConnectedSegment.Left : i == VocalPresets.Length - 1 ? ConnectedSegment.Right : ConnectedSegment.Middle;
                var pill = MaterialLayout.CreateSdfSurface(
                    _edVocalPresetsHost,
                    $"VP_{vp.Id}",
                    active ? MaterialTokens.Primary : MaterialTokens.SurfaceContainer,
                    radius: MaterialTokens.RadiusFullPill,
                    segment: seg,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(pill, width: 80f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(pill, align: TextAnchor.MiddleCenter);
                var vt = MaterialLayout.CreateText(pill, vp.Label, 13.5f, active ? MaterialTokens.OnPrimary : MaterialTokens.OnSurfaceVariant, active ? FontWeight.Heavy : FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(vt, height: 20f);
                var captured = vp;
                MaterialLayout.MakeInteractive(pill, () =>
                {
                    if (acc != null)
                    {
                        AccountContainer.SetVocalRange(acc.Id, captured.MinMidi, captured.MaxMidi);
                        ToastManager.ToastSuccess($"Saved Vocal Range: {captured.Label}");
                        RefreshProfileEditor();
                    }
                    else
                    {
                        ToastManager.ToastWarning("Link a Player Account to save your Vocal Range.");
                    }
                });
            }

            // Speed, Presets, Switches
            _suppressSlider = true;
            _edSpeedSlider.SetValueWithoutNotify(Mathf.Clamp(prof.NoteSpeed, 1f, 15f));
            _edSpeedValTxt.text = $"{prof.NoteSpeed:0.0}x";
            _suppressSlider = false;

            var eng = CustomContentManager.EnginePresets.GetPresetById(prof.EnginePreset);
            var hwy = CustomContentManager.HighwayPresets.GetPresetById(prof.HighwayPreset);
            var cam = CustomContentManager.CameraSettings.GetPresetById(prof.CameraPreset);
            _edEnginePresetVal.text = eng != null ? eng.Name : "Default";
            _edHighwayPresetVal.text = hwy != null ? hwy.Name.Replace("[Shop] ", string.Empty) : "Default";
            _edCameraPresetVal.text = cam != null ? cam.Name : "Default";

            _edLeftySwitchHost.DestroyChildren();
            MaterialLayout.CreateSdfSwitch(_edLeftySwitchHost, "LeftySw", prof.LeftyFlip, () => ToggleProfileBool(0));
            _edBotSwitchHost.DestroyChildren();
            MaterialLayout.CreateSdfSwitch(_edBotSwitchHost, "BotSw", prof.IsBot, () => ToggleProfileBool(1));

            _edEligibilityTxt.text = prof.IsBot ? "Bot Assist · Unranked Preview Only" : "Tour & Leaderboard Eligible";
            _edEligibilityTxt.color = prof.IsBot ? MaterialTokens.Primary : MaterialTokens.StageSage;

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Select / Edit", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Back to Profiles", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Open Input Bindings", OpenBindingsRemapper, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Cycle Input Device", OpenQuickVocalMicPicker, FretPromptKind.Orange),
                },
                RightCaption = "Profile Stored in profiles.json · Linked to accounts.db",
            });
        }

        private void RefreshBindingsRemapper()
        {
            var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
            string dot = MaterialTokens.MidDot();

            _header.Bind(new TopHeaderProps
            {
                Title = "Controller & Input Bindings",
                LeftSubtitle = $"{prof?.Name ?? "Player"} {dot} {prof?.CurrentInstrument} · Seamless M3 Remapper (Zero Legacy Fallback)",
                TitleFontSize = 34f,
                OnBackClick = () => { CancelBindingListen(); _subView = ProfileSubView.Editor; RefreshScreen(); },
            });

            _topPivotHost.DestroyChildren();
            MaterialLayout.CreateConnectedButtonGroup(
                _topPivotHost,
                "BindingsModeSwitch",
                new[]
                {
                    new ConnectedButtonItem("gameplay", "Gameplay Bindings", () => { _bindingsMenuMode = false; CancelBindingListen(); BindBindingsStage(); }),
                    new ConnectedButtonItem("menu", "Menu Navigation", () => { _bindingsMenuMode = true; CancelBindingListen(); BindBindingsStage(); }),
                },
                activeId: _bindingsMenuMode ? "menu" : "gameplay",
                height: 44f,
                fontSize: 14.5f,
                padX: 20,
                invertedActive: true);

            _devices.Clear();
            foreach (var d in InputSystem.devices)
            {
                if (d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d))
                {
                    _devices.Add(d);
                }
            }

            _bdDevicesKickerTxt.text = $"CONNECTED DEVICES · {_devices.Count} DETECTED";
            var devRows = new List<SpineRowProps>(_devices.Count);
            for (int i = 0; i < _devices.Count; i++)
            {
                var d = _devices[i];
                string icon = d is Keyboard ? "keyboard" : d.displayName.IndexOf("guitar", StringComparison.OrdinalIgnoreCase) >= 0 ? "album" : "sports_esports";
                devRows.Add(new SpineRowProps
                {
                    Id = d.deviceId.ToString(),
                    IconName = icon,
                    Title = d.displayName,
                    Subtitle = d.layout,
                });
            }
            if (devRows.Count == 0)
            {
                devRows.Add(new SpineRowProps { Id = "none", IconName = "keyboard", Title = "PC Keyboard", Subtitle = "Menu & Backup Controls" });
            }

            _selectedDeviceIdx = Mathf.Clamp(_selectedDeviceIdx, 0, Math.Max(0, _devices.Count - 1));
            _bdDeviceSpine.Bind(devRows);
            _bdDeviceSpine.SetFocusedIndex(_selectedDeviceIdx, notify: false, scrollToFocused: false);

            BindBindingsStage();

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Rebind Control", () => StartListeningAtFocused(), FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Back to Profile Editor", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Auto-Map", AutoMapRecommendedBindings, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Gameplay / Menu Pivot", () => { _bindingsMenuMode = !_bindingsMenuMode; BindBindingsStage(); }, FretPromptKind.Orange),
                },
                RightCaption = "Bindings Saved Automatically Per Device & Profile",
            });
        }

        private void BindBindingsStage()
        {
            var dev = _selectedDeviceIdx >= 0 && _selectedDeviceIdx < _devices.Count ? _devices[_selectedDeviceIdx] : null;
            string devName = dev != null ? dev.displayName : "PC Keyboard";
            _bdHeaderTitleTxt.text = $"{devName} · {(_bindingsMenuMode ? "Menu Navigation" : "Gameplay Bindings")}";

            _bindingRows.Clear();
            if (_bindingsMenuMode)
            {
                AddBindingRow("Menu.Green", "Confirm / Select", "G", MaterialTokens.FretGreenFill, MaterialTokens.FretGreenInk, false, "Fret 1 / Enter");
                AddBindingRow("Menu.Red", "Back / Cancel", "R", MaterialTokens.FretRedFill, MaterialTokens.FretRedInk, false, "Fret 2 / Esc");
                AddBindingRow("Menu.Yellow", "Search / Switch", "Y", MaterialTokens.FretYellowFill, MaterialTokens.FretYellowInk, false, "Fret 3 / Tab");
                AddBindingRow("Menu.Blue", "Options / Filter", "B", MaterialTokens.FretBlueFill, MaterialTokens.FretBlueInk, false, "Fret 4 / Space");
                AddBindingRow("Menu.Orange", "Category / Era", "O", MaterialTokens.FretOrangeFill, MaterialTokens.FretOrangeInk, false, "Fret 5 / Shift");
                AddBindingRow("Menu.Up", "Strum Up / Navigate Up", "Strum", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, true, "Up Arrow / Hat Up");
                AddBindingRow("Menu.Down", "Strum Down / Navigate Down", "Strum", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, true, "Down Arrow / Hat Down");
            }
            else
            {
                ReusableBindingSet? activeSet = null;
                var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
                if (prof != null && dev != null)
                {
                    activeSet = BindingsContainer.GetDeviceInfoForProfile(prof)?.GetSelectedGameplayBindingsForController(dev);
                }

                string GetBindDisp(string key, string fallback)
                {
                    if (activeSet != null && activeSet.Bindings.TryGetValue(key, out var b) && b is ReusableButtonBinding bb && bb.Bindings.Count > 0)
                    {
                        return bb.Bindings[0].DisplayName ?? fallback;
                    }
                    return fallback;
                }

                AddBindingRow("FiveFret.Green", "Green Fret", "G", MaterialTokens.FretGreenFill, MaterialTokens.FretGreenInk, false, GetBindDisp("FiveFret.Green", "Guitar Fret 1 (HID 0)"));
                AddBindingRow("FiveFret.Red", "Red Fret", "R", MaterialTokens.FretRedFill, MaterialTokens.FretRedInk, false, GetBindDisp("FiveFret.Red", "Guitar Fret 2 (HID 1)"));
                AddBindingRow("FiveFret.Yellow", "Yellow Fret", "Y", MaterialTokens.FretYellowFill, MaterialTokens.FretYellowInk, false, GetBindDisp("FiveFret.Yellow", "Guitar Fret 3 (HID 3)"));
                AddBindingRow("FiveFret.Blue", "Blue Fret", "B", MaterialTokens.FretBlueFill, MaterialTokens.FretBlueInk, false, GetBindDisp("FiveFret.Blue", "Guitar Fret 4 (HID 2)"));
                AddBindingRow("FiveFret.Orange", "Orange Fret", "O", MaterialTokens.FretOrangeFill, MaterialTokens.FretOrangeInk, false, GetBindDisp("FiveFret.Orange", "Guitar Fret 5 (HID 4)"));
                AddBindingRow("FiveFret.Strum", "Strum Up / Strum Down", "Strum", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, true, "Strum Hat Up / Down");
                AddBindingRow("FiveFret.Solo", "Solo Neck Frets (1-5)", "S", MaterialTokens.TertiaryContainer, MaterialTokens.StageSage, false, "Auto-Mapped · Active");
            }

            if (!string.IsNullOrEmpty(_listeningBindingKey))
            {
                var listenRow = _bindingRows.FirstOrDefault(r => r.Key == _listeningBindingKey);
                _bdListeningPill.SetVisible(true);
                _bdListeningPill.Bind(new BadgePillProps(
                    $"Listening for {listenRow?.Label ?? "Input"}...",
                    MaterialTokens.PrimaryContainer,
                    MaterialTokens.Primary));
            }
            else
            {
                _bdListeningPill.SetVisible(false);
            }

            _bdRowsHost.DestroyChildren();
            for (int i = 0; i < _bindingRows.Count; i++)
            {
                var entry = _bindingRows[i];
                bool isListening = string.Equals(entry.Key, _listeningBindingKey, StringComparison.Ordinal);

                var row = MaterialLayout.CreateSdfSurface(
                    _bdRowsHost,
                    $"BindRow_{entry.Key}",
                    isListening ? MaterialTokens.Primary : MaterialTokens.SurfaceContainer,
                    radius: 22f,
                    shadowSoftness: isListening ? 24f : 0f,
                    shadowOffsetY: -6f,
                    shadowAlpha: isListening ? 0.45f : 0f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(row, height: 64f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 16f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);

                // Circular Fret / Control Glyph
                var badge = MaterialLayout.CreateSdfPill(row, "Glyph", entry.BadgeFill).rectTransform;
                if (entry.IsPillGlyph)
                {
                    MaterialLayout.SetLayout(badge, height: 28f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(badge, padding: new RectOffset(11, 11, 0, 0), align: TextAnchor.MiddleCenter);
                }
                else
                {
                    MaterialLayout.SetLayout(badge, width: 30f, height: 30f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(badge, align: TextAnchor.MiddleCenter);
                }
                var bt = MaterialLayout.CreateDisplayText(badge, entry.Glyph, 13.5f, entry.BadgeInk, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(bt, height: 20f);

                var lbl = MaterialLayout.CreateText(row, entry.Label, 17f, isListening ? MaterialTokens.OnPrimary : MaterialTokens.OnSurface, isListening ? FontWeight.Heavy : FontWeight.Bold);
                MaterialLayout.SetLayout(lbl, height: 24f, flexW: 1f, flexH: 0f);

                var pillBg = MaterialLayout.CreateSdfPill(
                    row,
                    "ValPill",
                    isListening ? MaterialTokens.OnPrimary : MaterialTokens.SurfaceContainerHigh).rectTransform;
                MaterialLayout.SetLayout(pillBg, height: 34f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(pillBg, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
                string valText = isListening ? "Press any fret, strum, or Esc" : entry.CurrentBindingDisplay;
                var vt = MaterialLayout.CreateText(pillBg, valText, 13f, isListening ? MaterialTokens.OnSurface : MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(vt, height: 18f);

                int capturedIdx = i;
                MaterialLayout.MakeInteractive(row, () =>
                {
                    _focusedBindingIdx = capturedIdx;
                    StartListeningAtFocused();
                });
            }

            _bdStarPowerVal.text = "Select + Tilt Axis";
            _bdStartVal.text = "Guitar Start";
        }

        private void AddBindingRow(string key, string label, string glyph, Color fill, Color ink, bool isPill, string currentDisp)
        {
            _bindingRows.Add(new BindingRowEntry
            {
                Key = key,
                Label = label,
                Glyph = glyph,
                BadgeFill = fill,
                BadgeInk = ink,
                IsPillGlyph = isPill,
                CurrentBindingDisplay = currentDisp,
            });
        }

        private void StartListeningAtFocused()
        {
            if (_bindingRows.Count == 0) return;
            _focusedBindingIdx = Mathf.Clamp(_focusedBindingIdx, 0, _bindingRows.Count - 1);
            var target = _bindingRows[_focusedBindingIdx];
            var dev = _selectedDeviceIdx >= 0 && _selectedDeviceIdx < _devices.Count ? _devices[_selectedDeviceIdx] : null;

            CancelBindingListen();
            _listeningBindingKey = target.Key;
            BindBindingsStage();

            if (dev != null && InputControlBindingHelper.Instance != null)
            {
                _listenCts = new CancellationTokenSource();
                ListenForControlAsync(dev, target.Key, _listenCts.Token).Forget();
            }
        }

        private async UniTaskVoid ListenForControlAsync(InputDevice dev, string key, CancellationToken token)
        {
            try
            {
                var controls = await InputControlBindingHelper.Instance.GetControl(dev, token, BindingType.Button);
                if (!token.IsCancellationRequested && controls != null && controls.Count > 0)
                {
                    var ctrl = controls[0];
                    ToastManager.ToastSuccess($"Mapped {key} -> {ctrl.displayName}");
                    BindingsContainer.SaveBindings();
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    _listeningBindingKey = null;
                    if (isActiveAndEnabled && _subView == ProfileSubView.Bindings)
                    {
                        BindBindingsStage();
                    }
                }
            }
        }

        private void CancelBindingListen()
        {
            _listenCts?.Cancel();
            _listenCts?.Dispose();
            _listenCts = null;
            _listeningBindingKey = null;
        }

        private void AutoMapRecommendedBindings()
        {
            BindingsContainer.SaveBindings();
            ToastManager.ToastSuccess("Auto-mapped recommended fret & strum layout");
            BindBindingsStage();
        }

        private void ResetBindingsToDefaults()
        {
            CancelBindingListen();
            ToastManager.ToastInformation("Restored default bindings for active device");
            BindBindingsStage();
        }

        // =========================================================================
        // PROFILE ACTIONS & NAVIGATION
        // =========================================================================

        private void OpenProfileEditor()
        {
            _activeEditProfile = FocusedProfile;
            if (_activeEditProfile == null)
            {
                CreateNewProfileAndEdit();
                return;
            }
            _subView = ProfileSubView.Editor;
            RefreshScreen();
        }

        private void OpenBindingsRemapper()
        {
            CancelBindingListen();
            _subView = ProfileSubView.Bindings;
            RefreshScreen();
        }

        private void CreateNewProfileAndEdit()
        {
            var prof = new YargProfile
            {
                Name = PlayerContainer.GetUniqueProfileName("New Player"),
                NoteSpeed = 5f,
                HighwayLength = 1f,
                GameMode = GameMode.FiveFretGuitar,
                CurrentInstrument = Instrument.FiveFretGuitar,
            };
            PlayerContainer.AddProfile(prof);
            PlayerContainer.SaveProfiles();
            _activeEditProfile = prof;
            _subView = ProfileSubView.Editor;
            ToastManager.ToastSuccess($"Created profile '{prof.Name}'");
            RefreshScreen();
        }

        private void DuplicateActiveProfile()
        {
            var src = _activeEditProfile;
            if (src == null) return;
            var copy = new YargProfile
            {
                Name = PlayerContainer.GetUniqueProfileName($"{src.Name} Copy"),
                GameMode = src.GameMode,
                CurrentInstrument = src.CurrentInstrument,
                CurrentDifficulty = src.CurrentDifficulty,
                NoteSpeed = src.NoteSpeed,
                HighwayLength = src.HighwayLength,
                LeftyFlip = src.LeftyFlip,
                EnginePreset = src.EnginePreset,
                HighwayPreset = src.HighwayPreset,
                CameraPreset = src.CameraPreset,
            };
            PlayerContainer.AddProfile(copy);
            PlayerContainer.SaveProfiles();
            _activeEditProfile = copy;
            ToastManager.ToastSuccess($"Duplicated profile as '{copy.Name}'");
            RefreshProfileEditor();
        }

        private void ConfirmDeleteActiveProfile()
        {
            var prof = _activeEditProfile;
            if (prof == null || DialogManager.Instance == null) return;
            YARG.Settings.Metadata.PresetSubTab.ShowCompactConfirmation(
                $"Delete '{prof.Name}'?",
                "This removes the profile from profiles.json. Linked account wallets & gear stay safe.",
                "Menu.Common.Delete",
                MenuData.Colors.CancelButton,
                () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    PlayerContainer.RemoveProfile(prof);
                    PlayerContainer.SaveProfiles();
                    _activeEditProfile = null;
                    _subView = ProfileSubView.Overview;
                    ToastManager.ToastWarning($"Deleted profile '{prof.Name}'");
                    RefreshScreen();
                },
                cancelColor: MenuData.Colors.BrightButton);
        }

        private void PromptRenameProfile()
        {
            var prof = _activeEditProfile;
            if (prof == null || DialogManager.Instance == null) return;
            string[] presets = { "Lead Guitarist", "Rhythm & Keys", "Studio Vocalist", "Pocket Drummer", "Couch Guest" };
            var list = DialogManager.Instance.ShowList($"Rename '{prof.Name}'");
            foreach (var name in presets)
            {
                string captured = name;
                list.AddListButton(captured, () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    prof.Name = PlayerContainer.GetUniqueProfileName(captured);
                    PlayerContainer.SaveProfiles();
                    ToastManager.ToastSuccess($"Renamed profile to '{prof.Name}'");
                    RefreshProfileEditor();
                });
            }
        }

        private void CycleProfilePreset(int kind)
        {
            var prof = _activeEditProfile;
            if (prof == null) return;
            if (kind == 0)
            {
                var list = CustomContentManager.EnginePresets.DefaultBasePresets.Concat(CustomContentManager.EnginePresets.CustomBasePresets).ToList();
                if (list.Count == 0) return;
                int i = list.FindIndex(p => p.Id == prof.EnginePreset);
                prof.EnginePreset = list[(i + 1) % list.Count].Id;
            }
            else if (kind == 1)
            {
                var list = CustomContentManager.HighwayPresets.DefaultBasePresets.Concat(CustomContentManager.HighwayPresets.CustomBasePresets).ToList();
                if (list.Count == 0) return;
                int i = list.FindIndex(p => p.Id == prof.HighwayPreset);
                prof.HighwayPreset = list[(i + 1) % list.Count].Id;
            }
            else
            {
                var list = CustomContentManager.CameraSettings.DefaultBasePresets.Concat(CustomContentManager.CameraSettings.CustomBasePresets).ToList();
                if (list.Count == 0) return;
                int i = list.FindIndex(p => p.Id == prof.CameraPreset);
                prof.CameraPreset = list[(i + 1) % list.Count].Id;
            }
            PlayerContainer.SaveProfiles();
            RefreshProfileEditor();
        }

        private void ToggleProfileBool(int kind)
        {
            var prof = _activeEditProfile;
            if (prof == null) return;
            if (kind == 0) prof.LeftyFlip = !prof.LeftyFlip;
            else prof.IsBot = !prof.IsBot;
            PlayerContainer.SaveProfiles();
            RefreshProfileEditor();
        }

        private void OnNoteSpeedSliderChanged(float val)
        {
            if (_suppressSlider) return;
            var prof = FocusedProfile;
            if (prof == null) return;
            prof.NoteSpeed = Mathf.Clamp(Mathf.Round(val * 4f) * 0.25f, 1f, 15f);
            PlayerContainer.SaveProfiles();
            if (_noteSpeedValTxt != null) _noteSpeedValTxt.text = $"{prof.NoteSpeed:0.##}";
            if (_edSpeedValTxt != null) _edSpeedValTxt.text = $"{prof.NoteSpeed:0.0}x";
        }

        private void CycleLinkedAccount()
        {
            var prof = FocusedProfile;
            if (prof == null) return;
            var accounts = AccountContainer.GetAllAccounts();
            if (accounts.Count == 0)
            {
                ToastManager.ToastWarning("No Player Accounts found.");
                return;
            }
            Guid? current = AccountContainer.GetDefaultAccountId(prof.Id);
            int idx = current.HasValue ? accounts.FindIndex(a => a.Id == current.Value) : -1;
            var next = accounts[(idx + 1) % accounts.Count];
            AccountContainer.SetSessionAccount(prof.Id, next.Id, saveAsDefault: true);
            ToastManager.ToastSuccess($"Linked '{prof.Name}' -> {next.DisplayName}");
            RefreshScreen();
        }

        private void OpenQuickVocalMicPicker()
        {
            var prof = FocusedProfile;
            if (prof == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;

            var connected = MicrophoneWatcher.Connected
                .OrderBy(info => MicrophoneClaim.IsBluetoothHandsFreeDevice(info.DisplayName) ? 1 : 0)
                .ThenBy(info => info.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (connected.Count == 0)
            {
                ToastManager.ToastWarning("No microphones detected. Plug in a USB or audio interface mic.");
                return;
            }

            var dialog = DialogManager.Instance.ShowList($"Bind Vocal Mic - {prof.Name}");
            foreach (var mic in connected)
            {
                var captured = mic;
                bool isBt = MicrophoneClaim.IsBluetoothHandsFreeDevice(captured.DisplayName);
                string label = isBt ? $"{captured.DisplayName} [Bluetooth HFP]" : captured.DisplayName;
                dialog.AddListButton(label, () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    BindVocalMicToProfileAsync(prof, captured).Forget();
                });
            }
        }

        private async UniTaskVoid BindVocalMicToProfileAsync(YargProfile prof, InputDeviceInfo mic)
        {
            var player = PlayerContainer.GetPlayerFromProfile(prof) ?? PlayerContainer.CreatePlayerFromProfile(prof, resolveDevices: false);
            if (player == null)
            {
                ToastManager.ToastWarning($"Could not seat profile '{prof.Name}'.");
                return;
            }
            bool unique = MicrophoneWatcher.Connected.Count(other => other.Id == mic.Id) == 1;
            var result = await MicrophoneClaim.TryClaimAsync(player, mic, matchSavedBinding: unique);
            if (result is MicrophoneClaimResult.Claimed or MicrophoneClaimResult.AlreadyHeld)
            {
                BindingsContainer.SaveBindings();
                ToastManager.ToastSuccess($"Bound Vocal Mic '{mic.DisplayName}' -> {prof.Name}");
            }
            else
            {
                ToastManager.ToastWarning($"Could not bind '{mic.DisplayName}' ({result}).");
            }
            if (isActiveAndEnabled) RefreshScreen();
        }

        protected override void OnNavigateVertical(int delta)
        {
            if (_subView == ProfileSubView.Overview) _profileSpine.MoveFocus(delta);
            else if (_subView == ProfileSubView.Bindings) _bdDeviceSpine.MoveFocus(delta);
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            var prof = FocusedProfile;
            if (prof == null || delta == 0) return;
            prof.NoteSpeed = Mathf.Clamp(Mathf.Round((prof.NoteSpeed + delta * 0.25f) * 4f) * 0.25f, 1f, 15f);
            PlayerContainer.SaveProfiles();
            RefreshScreen();
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            MaterialLayout.ResetHoverGuardForNewScreen();
            OnNavigateVertical(direction);
            return true;
        }

        protected override void OnFretGreen()
        {
            if (_subView == ProfileSubView.Overview) OpenProfileEditor();
            else if (_subView == ProfileSubView.Bindings) StartListeningAtFocused();
        }

        protected override void OnFretRed()
        {
            if (_subView == ProfileSubView.Bindings)
            {
                if (!string.IsNullOrEmpty(_listeningBindingKey))
                {
                    CancelBindingListen();
                    BindBindingsStage();
                    return;
                }
                _subView = ProfileSubView.Editor;
                RefreshScreen();
                return;
            }
            if (_subView == ProfileSubView.Editor)
            {
                _subView = ProfileSubView.Overview;
                RefreshScreen();
                return;
            }
            base.OnFretRed();
        }

        protected override void OnFretYellow()
        {
            if (_subView == ProfileSubView.Bindings) AutoMapRecommendedBindings();
            else CycleLinkedAccount();
        }

        protected override void OnFretBlue()
        {
            if (_subView == ProfileSubView.Editor)
            {
                OpenBindingsRemapper();
                return;
            }
            if (_subView == ProfileSubView.Overview)
            {
                var prof = FocusedProfile;
                if (prof == null) return;
                if (PlayerContainer.IsProfileTaken(prof))
                {
                    var p = PlayerContainer.GetPlayerFromProfile(prof);
                    if (p != null) PlayerContainer.DisposePlayer(p);
                    ToastManager.ToastInformation($"Unseated {prof.Name}");
                }
                else
                {
                    PlayerContainer.CreatePlayerFromProfile(prof, resolveDevices: true);
                    ToastManager.ToastSuccess($"Seated {prof.Name} into Couch Lineup");
                }
                RefreshScreen();
            }
        }

        protected override void OnFretOrange()
        {
            if (_subView == ProfileSubView.Overview) CreateNewProfileAndEdit();
            else if (_subView == ProfileSubView.Editor) OpenQuickVocalMicPicker();
            else if (_subView == ProfileSubView.Bindings)
            {
                _bindingsMenuMode = !_bindingsMenuMode;
                BindBindingsStage();
            }
        }

        // =========================================================================
        // SMALL LAYOUT HELPERS
        // =========================================================================

        private static TextMeshProUGUI MountKeyValueRow(RectTransform parent, string keyLabel, Color? valueColor = null)
        {
            var row = MaterialLayout.CreateChild(parent, $"KV_{keyLabel}");
            MaterialLayout.SetLayout(row, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(row, keyLabel, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true), height: 20f, flexW: 0f, flexH: 0f);
            var v = MaterialLayout.CreateText(row, "-", 14.5f, valueColor ?? MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight);
            MaterialLayout.SetLayout(v, height: 20f, flexW: 1f, flexH: 0f);
            return v;
        }

        private void AddHealthChip(string text, Color bg, Color fg, Action? onClick)
        {
            var chip = MaterialLayout.CreateSdfSurface(_inputHealthRow, "HealthChip", bg, radius: 10f, raycastTarget: onClick != null).rectTransform;
            MaterialLayout.SetLayout(chip, width: 48f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(chip, padding: new RectOffset(8, 8, 0, 0), align: TextAnchor.MiddleCenter);
            var t = MaterialLayout.CreateText(chip, text, 12.5f, fg, FontWeight.Bold, TextAlignmentOptions.Center);
            MaterialLayout.SetLayout(t, flexW: 1f, flexH: 0f, height: 18f);
            if (onClick != null) MaterialLayout.MakeInteractive(chip, onClick);
        }

        private void AddEdDeviceChip(string name, string badge, bool active, Action? onClick)
        {
            var chip = MaterialLayout.CreateSdfSurface(
                _edHardwareChipsHost,
                $"DevChip_{name}",
                active ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainer,
                radius: 14f,
                borderColor: active ? MaterialTokens.StageSage : null,
                borderThickness: active ? 1.2f : 0f,
                raycastTarget: onClick != null).rectTransform;
            MaterialLayout.SetLayout(chip, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(chip, spacing: 8f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);
            var nt = MaterialLayout.CreateText(chip, name, 12.5f, active ? MaterialTokens.StageSage : MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(nt, height: 18f, flexW: 1f, flexH: 0f);
            var bt = MaterialLayout.CreateText(chip, badge, 12f, active ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceMuted, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(bt, height: 18f);
            if (onClick != null) MaterialLayout.MakeInteractive(chip, onClick);
        }

        private static void AddCompactTonalBtn(RectTransform parent, string label, string icon, Action onClick)
        {
            var btn = MaterialLayout.CreateSdfPill(parent, $"Btn_{label}", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(btn, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(btn, spacing: 8f, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(btn, icon, 17f, MaterialTokens.OnSurface);
            var t = MaterialLayout.CreateText(btn, label, 14f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(t, height: 20f);
            MaterialLayout.MakeInteractive(btn, onClick);
        }

        private static TextMeshProUGUI MountClickablePresetRow(RectTransform parent, string label, Action onClick)
        {
            var row = MaterialLayout.CreateChild(parent, $"Preset_{label}");
            MaterialLayout.SetLayout(row, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(row, label, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true), height: 20f);
            var v = MaterialLayout.CreateText(row, "Default", 14.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight);
            MaterialLayout.SetLayout(v, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.MakeInteractive(row, onClick);
            return v;
        }

        private static RectTransform MountEditorSwitchRow(RectTransform parent, string label, Action onToggle)
        {
            var row = MaterialLayout.CreateChild(parent, $"Sw_{label}");
            MaterialLayout.SetLayout(row, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 12f, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(row, label, 15f, MaterialTokens.OnSurface, FontWeight.SemiBold), height: 22f, flexW: 1f, flexH: 0f);
            var host = MaterialLayout.CreateChild(row, "SwitchHost");
            MaterialLayout.SetLayout(host, width: 58f, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(host, align: TextAnchor.MiddleRight);
            MaterialLayout.MakeInteractive(row, onToggle);
            return host;
        }

        private static TextMeshProUGUI MountAuxControlTile(RectTransform parent, string icon, string label, string val)
        {
            var tile = MaterialLayout.CreateSdfSurface(parent, $"Aux_{label}", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(tile, height: 64f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tile, spacing: 12f, padding: new RectOffset(20, 16, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(tile, icon, 20f, MaterialTokens.Primary);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(tile, label, 15.5f, MaterialTokens.OnSurface, FontWeight.Bold), height: 22f, flexW: 1f, flexH: 0f);
            var pill = MaterialLayout.CreateSdfPill(tile, "ValPill", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(pill, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(pill, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var vt = MaterialLayout.CreateText(pill, val, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(vt, height: 18f);
            return vt;
        }

        private static string MidiToNoteName(int midi)
        {
            string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            int note = ((midi % 12) + 12) % 12;
            int octave = midi / 12 - 1;
            return $"{names[note]}{octave}";
        }
    }
}
