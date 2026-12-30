#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Audio.BASS;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Game;
using YARG.Helpers;
using YARG.Helpers.Extensions;
using YARG.Input;
using YARG.Input.Bindings;
using YARG.Localization;
using YARG.Menu.Data;
using YARG.Menu.Persistent;
using YARG.Menu.Settings;
using YARG.Player;
using YARG.Scores;
using YARG.Settings;
using YARG.Settings.Customization;
using YARG.UI.Material10Ft;

namespace YARG.Menu.ProfileList
{
    /// <summary>
    /// FretShift AAA UI v3 Zero-Legacy Profiles Suite implementing all 3 screens in one SPA overlay
    /// backed 100% by real YARG profile, device, audio, microphone, and reusable binding APIs:
    /// - V3-10 · Profiles &amp; Bindings Overview
    /// - V3-10B · Profile Editor (instrument-aware device pickers, real Rename modal, conditional Vocal Range)
    /// - V3-10C · Controller &amp; Input Bindings Remapper (dynamic template rows, copy-on-write, real capture/clear/reset)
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
            public string CurrentBindingDisplay = "Unbound";
            public InputActionInfo ActionInfo;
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
        private bool _renameModalOpen;
        private string _lastPressedControlText = string.Empty;
        private float _lastPressedControlTimer;
        private float _micPeakDbHold = -60f;
        private float _micPollTimer;

        // Live Shell
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private RectTransform _topPivotHost = null!;

        // Sub-view roots
        private RectTransform _overviewRoot = null!;
        private RectTransform _editorRoot = null!;
        private RectTransform _bindingsRoot = null!;

        // Rename Modal Overlay
        private RectTransform _renameModalRoot = null!;
        private TMP_InputField _renameInputField = null!;
        private TextMeshProUGUI _renameErrorTxt = null!;
        private TextMeshProUGUI _renameTitleTxt = null!;

        // V3-10 Overview Widgets
        private TextMeshProUGUI _listKickerTxt = null!;
        private StrumSpineList _profileSpine = null!;
        private TextMeshProUGUI _detailTitle = null!;
        private TextMeshProUGUI _detailSub = null!;
        private BadgePill _hardwareStatusPill = null!;
        private TextMeshProUGUI _hwModeVal = null!;
        private TextMeshProUGUI _hwAudioVal = null!;
        private TextMeshProUGUI _hwCapoVal = null!;
        private RectTransform _quickBindBtn = null!;
        private TextMeshProUGUI _quickBindBtnTxt = null!;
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

        // V3-10B Profile Editor Widgets
        private TextMeshProUGUI _edAvatarTxt = null!;
        private TextMeshProUGUI _edNameTxt = null!;
        private TextMeshProUGUI _edAccountTxt = null!;
        private RectTransform _edInstrumentsHost = null!;
        private TextMeshProUGUI _edDeviceCardHeaderTxt = null!;
        private TextMeshProUGUI _edDeviceCardHintTxt = null!;
        private Image? _edDeviceIconImg;
        private TextMeshProUGUI _edDeviceTitleTxt = null!;
        private TextMeshProUGUI _edDeviceSubTxt = null!;
        private RectTransform _edDeviceActionBtn = null!;
        private TextMeshProUGUI _edDeviceActionTxt = null!;
        private RectTransform _edHardwareChipsHost = null!;
        private RectTransform _edMeterRow = null!;
        private TextMeshProUGUI _edMeterTxt = null!;
        private RectTransform _edMeterTrack = null!;
        private RectTransform _edMeterFillRt = null!;
        private TextMeshProUGUI _edMeterRightLbl = null!;
        private RectTransform _edVocalRangeCardRt = null!;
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
        private TextMeshProUGUI _edCalibVal = null!;
        private RectTransform _edLeftySwitchHost = null!;
        private RectTransform _edBotSwitchHost = null!;
        private TextMeshProUGUI _edEligibilityTxt = null!;

        // V3-10C Input Bindings Remapper Widgets
        private TextMeshProUGUI _bdDevicesKickerTxt = null!;
        private StrumSpineList _bdDeviceSpine = null!;
        private FretActionButton _bdBindToggleBtn = null!;
        private FretActionButton _bdResetBtn = null!;
        private TextMeshProUGUI _bdHeaderTitleTxt = null!;
        private TextMeshProUGUI _bdHeaderSubTxt = null!;
        private BadgePill _bdListeningPill = null!;
        private RectTransform _bdMatrixSplit = null!;
        private RectTransform _bdProGuitarInfoCard = null!;
        private TextMeshProUGUI _bdProGuitarInfoTxt = null!;
        private ScrollRect _bdRowsScroll = null!;
        private RectTransform _bdRowsHost = null!;
        private RectTransform _bdSensorCol = null!;
        private RectTransform _bdStarPowerTile = null!;
        private TextMeshProUGUI _bdStarPowerVal = null!;
        private RectTransform _bdStartTile = null!;
        private TextMeshProUGUI _bdStartVal = null!;
        private RectTransform _bdWhammyCard = null!;
        private RectTransform _bdWhammyFillRt = null!;
        private TextMeshProUGUI _bdWhammyPctTxt = null!;
        private TextMeshProUGUI _bdWhammyAxisLbl = null!;
        private RectTransform _bdTiltCard = null!;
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

        private GameMode EffectiveBindingsMode
        {
            get
            {
                var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
                if (_bindingsMenuMode || prof == null) return GameMode.Menu;
                return prof.GameMode;
            }
        }

        protected override void OnScreenOpened()
        {
            CancelBindingListen();
            CloseRenameModal();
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

            InstrumentRigService.RigsChanged += MarkDirty;
        }

        protected override void OnScreenClosed()
        {
            InstrumentRigService.RigsChanged -= MarkDirty;
            CancelBindingListen();
            CloseRenameModal();
            PlayerContainer.SaveProfiles();
            BindingsContainer.SaveBindings();
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        public ProfileSubView CurrentSubView => _subView;

        public void QaSelectProfile(YargProfile? prof)
        {
            _activeEditProfile = prof;
            if (isActiveAndEnabled) RefreshScreen();
        }

        public void QaOpenSubView(ProfileSubView view, bool simulateListeningBlue = false)
        {
            _profiles.Clear();
            _profiles.AddRange(PlayerContainer.Profiles.Where(p => p != null && !p.IsBot));
            if (_activeEditProfile == null && _profiles.Count > 0)
            {
                _activeEditProfile = view == ProfileSubView.Editor
                    ? (_profiles.FirstOrDefault(p => p.GameMode is GameMode.Vocals or GameMode.PartyVocals) ?? _profiles[0])
                    : (_profiles.FirstOrDefault(p => p.GameMode is GameMode.FiveFretGuitar or GameMode.ProGuitar) ?? _profiles[0]);
            }

            _subView = view;
            _bindingsMenuMode = false;
            _listeningBindingKey = simulateListeningBlue ? ActionStrings.FIVE_FRET_BLUE : null;
            if (isActiveAndEnabled) RefreshScreen();
        }

        public void QaOpenRenameModal() => PromptRenameProfile();

        public bool QaIsRenameModalOpen() => _renameModalOpen;

        public bool QaSubmitRename(string newName)
        {
            if (!_renameModalOpen) PromptRenameProfile();
            _renameInputField.text = newName;
            return SubmitRenameModal();
        }

        public bool QaIsVocalRangeCardVisible() =>
            _edVocalRangeCardRt != null && _edVocalRangeCardRt.gameObject.activeSelf;

        public string QaGetDevicePickerKindForActiveProfile()
        {
            var prof = FocusedProfile;
            if (prof == null) return "None";
            if (prof.GameMode is GameMode.Vocals or GameMode.PartyVocals) return "Mic";
            if (prof.GameMode == GameMode.ProGuitar) return "RealGuitar";
            return "Controller";
        }

        public bool QaBindControllerForTest(InputDevice dev)
        {
            var prof = _activeEditProfile ?? FocusedProfile;
            if (prof == null || dev == null) return false;
            BindControllerToProfile(prof, dev, silent: true);
            RefreshDevicesList();
            int idx = _devices.IndexOf(dev);
            if (idx >= 0) _selectedDeviceIdx = idx;
            if (isActiveAndEnabled) RefreshScreen();
            return true;
        }

        public bool QaUnbindControllerForTest(InputDevice dev)
        {
            var prof = _activeEditProfile ?? FocusedProfile;
            if (prof == null || dev == null) return false;
            UnbindControllerFromProfile(prof, dev, silent: true);
            if (isActiveAndEnabled) RefreshScreen();
            return true;
        }

        public bool QaMutateBindingForTest(InputDevice dev, string actionKey, string controlPath, string displayName)
        {
            var prof = _activeEditProfile ?? FocusedProfile;
            if (prof == null || dev == null) return false;
            var mode = EffectiveBindingsMode;
            var set = GetOrEnsureWritableBindingSet(prof, dev, mode, out var devInfo);
            if (set == null || devInfo == null) return false;
            var template = ReusableBindingSetTemplates.GetTemplate(mode);
            if (!template.TryGetValue(actionKey, out var info)) return false;

            ApplyCapturedControlToBindingSet(set, dev, actionKey, info, controlPath, displayName);
            FinalizeBindingSetMutation(prof, dev, devInfo, set, mode);
            if (isActiveAndEnabled && _subView == ProfileSubView.Bindings) BindBindingsStage();
            return true;
        }

        public bool QaClearBindingForTest(InputDevice dev, string actionKey)
        {
            var prof = _activeEditProfile ?? FocusedProfile;
            if (prof == null || dev == null) return false;
            ClearBindingForAction(prof, dev, actionKey, silent: true);
            if (isActiveAndEnabled && _subView == ProfileSubView.Bindings) BindBindingsStage();
            return true;
        }

        public bool QaResetBindingsForTest(InputDevice dev)
        {
            var prof = _activeEditProfile ?? FocusedProfile;
            if (prof == null || dev == null) return false;
            ResetBindingsForDevice(prof, dev, silent: true);
            if (isActiveAndEnabled && _subView == ProfileSubView.Bindings) BindBindingsStage();
            return true;
        }

        public string QaGetBindingDisplay(string actionKey)
        {
            var row = _bindingRows.FirstOrDefault(r => string.Equals(r.Key, actionKey, StringComparison.Ordinal));
            return row != null ? row.CurrentBindingDisplay : "Missing";
        }

        public int QaGetActiveBindingCount() => _bindingRows.Count;
#endif

        protected override void Update()
        {
            base.Update();

            if (_renameModalOpen)
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.escapeKey.wasPressedThisFrame)
                    {
                        CloseRenameModal();
                        return;
                    }
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    {
                        SubmitRenameModal();
                        return;
                    }
                }
                return;
            }

            if (_subView == ProfileSubView.Editor)
            {
                UpdateEditorLiveReadout();
            }
            else if (_subView == ProfileSubView.Bindings)
            {
                UpdateLiveAxisReadouts();
            }
        }

        private void UpdateEditorLiveReadout()
        {
            var prof = _activeEditProfile;
            if (prof == null || _edMeterTxt == null) return;

            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (prof.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                var boundMic = devInfo?.Microphones.FirstOrDefault();
                if (boundMic == null)
                {
                    _edMeterTxt.text = "No Microphone Bound";
                    _edMeterTxt.color = MaterialTokens.OnSurfaceVariant;
                    _edMeterTrack.gameObject.SetActive(false);
                    _edMeterRightLbl.text = string.Empty;
                    return;
                }

                _edMeterTrack.gameObject.SetActive(true);
                _micPollTimer += Time.unscaledDeltaTime;
                if (_micPollTimer >= 0.06f)
                {
                    _micPollTimer = 0f;
                    if (boundMic is BassMicDevice bassMic)
                    {
                        float peak = bassMic.TakePeakDecibels();
                        if (float.IsFinite(peak))
                        {
                            _micPeakDbHold = Mathf.Max(peak, _micPeakDbHold - 1.5f);
                        }
                        else
                        {
                            _micPeakDbHold = Mathf.Max(-60f, _micPeakDbHold - 1.5f);
                        }
                    }
                    else
                    {
                        _micPeakDbHold = -60f;
                    }
                }

                float clampedDb = Mathf.Clamp(_micPeakDbHold, -60f, 0f);
                float frac = Mathf.InverseLerp(-60f, 0f, clampedDb);
                _edMeterFillRt.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
                _edMeterTxt.text = clampedDb <= -59f ? "Mic Level: Silent" : $"Mic Level: {Mathf.RoundToInt(clampedDb)} dBFS";
                _edMeterTxt.color = clampedDb > -6f
                    ? MaterialTokens.ErrorWarmCrimson
                    : clampedDb > -48f
                        ? MaterialTokens.StageSage
                        : MaterialTokens.OnSurfaceVariant;
                _edMeterRightLbl.text = clampedDb > -6f ? "Hot" : clampedDb > -48f ? "Active" : "Idle";
            }
            else if (prof.GameMode == GameMode.ProGuitar)
            {
                _edMeterTrack.gameObject.SetActive(false);
                var settings = SettingsManager.Settings;
                string inputName = settings != null
                    ? RealGuitarInputs.DisplayName(settings.RealGuitarInput.Value)
                    : "Auto";
                bool monitorOn = settings?.RealGuitarHearGuitar?.Value ?? false;
                string tone = settings?.RealGuitarMonitorTone?.Value.ToString() ?? "CleanAmp";
                _edMeterTxt.text = $"Input: {inputName} | Monitor: {(monitorOn ? $"On ({tone})" : "Off")}";
                _edMeterTxt.color = MaterialTokens.OnSurfaceVariant;
                _edMeterRightLbl.text = string.Empty;
            }
            else
            {
                _edMeterTrack.gameObject.SetActive(false);
                var controllers = devInfo?.Controllers;
                if (controllers == null || controllers.Count == 0)
                {
                    _edMeterTxt.text = "No Controller Bound";
                    _edMeterTxt.color = MaterialTokens.OnSurfaceVariant;
                    _edMeterRightLbl.text = string.Empty;
                    return;
                }

                string pressedNow = string.Empty;
                foreach (var dev in controllers)
                {
                    if (dev == null) continue;
                    foreach (var ctrl in dev.allControls)
                    {
                        if (ctrl is ButtonControl btn && btn.isPressed)
                        {
                            pressedNow = $"{dev.displayName}: {btn.displayName}";
                            break;
                        }
                    }
                    if (!string.IsNullOrEmpty(pressedNow)) break;
                }

                if (!string.IsNullOrEmpty(pressedNow))
                {
                    _lastPressedControlText = pressedNow;
                    _lastPressedControlTimer = 1.25f;
                }
                else if (_lastPressedControlTimer > 0f)
                {
                    _lastPressedControlTimer = Mathf.Max(0f, _lastPressedControlTimer - Time.unscaledDeltaTime);
                }

                if (_lastPressedControlTimer > 0f && !string.IsNullOrEmpty(_lastPressedControlText))
                {
                    _edMeterTxt.text = $"Active: {_lastPressedControlText}";
                    _edMeterTxt.color = MaterialTokens.StageSage;
                    _edMeterRightLbl.text = "Pressed";
                }
                else
                {
                    _edMeterTxt.text = $"Press any button on {controllers[0].displayName} to verify";
                    _edMeterTxt.color = MaterialTokens.OnSurfaceVariant;
                    _edMeterRightLbl.text = "Ready";
                }
            }
        }

        private void UpdateLiveAxisReadouts()
        {
            var dev = GetSelectedDevice();
            var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
            if (dev == null || prof == null) return;

            var activeSet = GetActiveBindingSet(prof, dev, EffectiveBindingsMode);
            if (activeSet == null) return;

            if (_bdWhammyCard != null && _bdWhammyCard.gameObject.activeSelf &&
                activeSet.Bindings.TryGetValue(ActionStrings.GUITAR_WHAMMY, out var wb) &&
                wb is ReusableAxisBinding whammyAxis &&
                whammyAxis.Bindings.Count > 0)
            {
                float val = 0f;
                var ctrl = whammyAxis.Bindings[0].FindControl(dev);
                if (ctrl is ButtonControl btn)
                {
                    val = btn.isPressed ? 1f : 0f;
                }
                else if (ctrl is AxisControl ax)
                {
                    val = Mathf.Clamp01((ax.ReadValue() + 1f) * 0.5f);
                }
                _bdWhammyFillRt.anchorMax = new Vector2(val, 1f);
                _bdWhammyPctTxt.text = $"{Mathf.RoundToInt(val * 100f)}%";
            }

            if (_bdTiltCard != null && _bdTiltCard.gameObject.activeSelf)
            {
                float tiltNorm = 0f;
                foreach (var kvp in activeSet.Bindings)
                {
                    if (kvp.Key.IndexOf("Tilt", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        kvp.Value is ReusableAxisBinding ab &&
                        ab.Bindings.Count > 0 &&
                        ab.Bindings[0].FindControl(dev) is AxisControl tx)
                    {
                        tiltNorm = Mathf.Clamp01(Mathf.Abs(tx.ReadValue()));
                        break;
                    }
                }
                _bdTiltFillRt.anchorMax = new Vector2(tiltNorm, 1f);
                _bdTiltDegTxt.text = $"{Mathf.RoundToInt(tiltNorm * 90f)} deg";
            }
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

            BuildRenameModal(host);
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
            MaterialLayout.SetLayout(hwHead, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(hwHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(hwHead, "tune", 20f, MaterialTokens.Primary);
            var hwTitle = MaterialLayout.CreateText(hwHead, "Connected Hardware & Audio", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(hwTitle, height: 22f, flexW: 1f, flexH: 0f);

            _quickBindBtn = MaterialLayout.CreateSdfPill(hwHead, "QuickBindChip", MaterialTokens.PrimaryContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_quickBindBtn, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_quickBindBtn, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            _quickBindBtnTxt = MaterialLayout.CreateText(_quickBindBtn, "Pick Device", 12.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_quickBindBtnTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_quickBindBtn, OpenInstrumentDevicePicker);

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
            var slLbl = MaterialLayout.CreateText(slTop, "Highway Note Speed (Default: 5)", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(slLbl, height: 22f, flexW: 1f, flexH: 0f);
            _noteSpeedValTxt = MaterialLayout.CreateDisplayText(slTop, "5", 20f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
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
        // BUILD V3-10B PROFILE EDITOR
        // =========================================================================

        private void BuildProfileEditorView(RectTransform root)
        {
            MaterialLayout.AddHLayout(root, spacing: 28f, padding: new RectOffset(68, 68, 12, 20), align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            // LEFT RAIL (440px)
            var left = MaterialLayout.CreateSdfSurface(root, "EditorLeftRail", MaterialTokens.SurfaceContainerLow, radius: 34f).rectTransform;
            MaterialLayout.SetLayout(left, width: 440f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(left, spacing: 16f, padding: new RectOffset(28, 28, 28, 26), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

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

            var bindBtn = new FretActionButton(height: 54f, fontSize: 18f, padX: 24, expandWidth: true);
            bindBtn.Mount(left);
            bindBtn.Bind(new FretActionButtonProps("Edit Input Bindings", FretButtonVariant.PrimaryCyan, null, OpenBindingsRemapper, "tune"));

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

            // 1. Instrument-Aware Assigned Input Device Card
            var devCard = MaterialLayout.CreateSdfSurface(right, "AssignedInputCard", MaterialTokens.SurfaceContainerLow, radius: 30f).rectTransform;
            MaterialLayout.SetLayout(devCard, height: 222f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(devCard, spacing: 14f, padding: new RectOffset(28, 28, 22, 22), expandWidth: true, expandHeight: false);

            var devHead = MaterialLayout.CreateChild(devCard, "DevHead");
            MaterialLayout.SetLayout(devHead, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(devHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            _edDeviceIconImg = MaterialLayout.CreateIcon(devHead, "sports_esports", 22f, MaterialTokens.StageSage);
            _edDeviceCardHeaderTxt = MaterialLayout.CreateDisplayText(devHead, "Assigned Input Device", 22f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_edDeviceCardHeaderTxt, height: 28f, flexW: 1f, flexH: 0f);
            _edDeviceCardHintTxt = MaterialLayout.CreateText(devHead, "Click banner or chip to configure", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_edDeviceCardHintTxt, height: 20f);

            var devBanner = MaterialLayout.CreateSdfSurface(devCard, "ActiveDevBanner", MaterialTokens.SurfaceContainer, radius: 20f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(devBanner, height: 64f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(devBanner, spacing: 14f, padding: new RectOffset(20, 14, 0, 0), align: TextAnchor.MiddleLeft);
            var dbCol = MaterialLayout.CreateChild(devBanner, "DbCol");
            MaterialLayout.SetLayout(dbCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(dbCol, spacing: 2f, expandWidth: true, expandHeight: false);
            _edDeviceTitleTxt = MaterialLayout.CreateText(dbCol, "No Device Bound", 17f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(_edDeviceTitleTxt, height: 22f, flexW: 1f, flexH: 0f);
            _edDeviceSubTxt = MaterialLayout.CreateText(dbCol, string.Empty, 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_edDeviceSubTxt, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.CreateIcon(devBanner, "swap_horiz", 20f, MaterialTokens.Primary);

            _edDeviceActionBtn = MaterialLayout.CreateSdfPill(devBanner, "DeviceActionBtn", MaterialTokens.PrimaryContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_edDeviceActionBtn, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_edDeviceActionBtn, spacing: 8f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(_edDeviceActionBtn, "tune", 18f, MaterialTokens.Primary);
            _edDeviceActionTxt = MaterialLayout.CreateText(_edDeviceActionBtn, "Pick Device", 14f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_edDeviceActionTxt, height: 20f);
            MaterialLayout.MakeInteractive(_edDeviceActionBtn, OnDevicePrimaryActionClick);
            MaterialLayout.MakeInteractive(devBanner, OpenInstrumentDevicePicker);

            _edHardwareChipsHost = MaterialLayout.CreateChild(devCard, "HardwareChips");
            MaterialLayout.SetLayout(_edHardwareChipsHost, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_edHardwareChipsHost, spacing: 10f, expandWidth: true, expandHeight: true);

            // Real Live Readout / Mic Meter Row
            _edMeterRow = MaterialLayout.CreateChild(devCard, "MeterRow");
            MaterialLayout.SetLayout(_edMeterRow, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_edMeterRow, spacing: 14f, align: TextAnchor.MiddleLeft);
            _edMeterTxt = MaterialLayout.CreateText(_edMeterRow, string.Empty, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_edMeterTxt, height: 18f, flexW: 1f, flexH: 0f);
            _edMeterTrack = MaterialLayout.CreateSdfPill(_edMeterRow, "MeterTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
            MaterialLayout.SetLayout(_edMeterTrack, width: 300f, height: 10f, flexW: 0f, flexH: 0f);
            var meterFill = MaterialLayout.CreateSdfSurface(_edMeterTrack, "MeterFill", MaterialTokens.StageSage, radius: MaterialTokens.RadiusFullPill, gradientEndColor: MaterialTokens.Primary, horizontalGradient: true);
            _edMeterFillRt = meterFill.rectTransform;
            _edMeterFillRt.anchorMin = new Vector2(0f, 0f);
            _edMeterFillRt.anchorMax = new Vector2(0f, 1f);
            _edMeterFillRt.offsetMin = Vector2.zero;
            _edMeterFillRt.offsetMax = Vector2.zero;
            _edMeterRightLbl = MaterialLayout.CreateText(_edMeterRow, string.Empty, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_edMeterRightLbl, width: 72f, height: 18f);

            // 2. Saved Vocal Range Auto-Fit Card (SHOWN ONLY FOR VOCALS / PARTY VOCALS!)
            _edVocalRangeCardRt = MaterialLayout.CreateSdfSurface(right, "VocalRangeCard", MaterialTokens.SurfaceContainerLow, radius: 30f).rectTransform;
            MaterialLayout.SetLayout(_edVocalRangeCardRt, height: 214f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_edVocalRangeCardRt, spacing: 16f, padding: new RectOffset(28, 28, 22, 22), expandWidth: true, expandHeight: false);

            var vHead = MaterialLayout.CreateChild(_edVocalRangeCardRt, "VHead");
            MaterialLayout.SetLayout(vHead, height: 30f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(vHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(vHead, "record_voice_over", 22f, MaterialTokens.Primary);
            var vTitle = MaterialLayout.CreateDisplayText(vHead, "Saved Vocal Range Auto-Fit", 22f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(vTitle, height: 28f, flexW: 1f, flexH: 0f);
            _edVocalRangeBadge = new BadgePill(13f, 16, 6, MaterialTokens.RadiusFullPill);
            _edVocalRangeBadge.Mount(vHead);

            _edVocalPresetsHost = MaterialLayout.CreateChild(_edVocalRangeCardRt, "VocalPresetsConnected");
            MaterialLayout.SetLayout(_edVocalPresetsHost, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_edVocalPresetsHost, spacing: 4f, expandWidth: true, expandHeight: true);

            var spanRow = MaterialLayout.CreateChild(_edVocalRangeCardRt, "PitchSpanRow");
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

            var tickRow = MaterialLayout.CreateChild(_edVocalRangeCardRt, "OctaveTicks");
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

            var spCard = MaterialLayout.CreateSdfSurface(botRow, "SpeedCard", MaterialTokens.SurfaceContainerLow, radius: 28f).rectTransform;
            MaterialLayout.SetLayout(spCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(spCard, spacing: 16f, padding: new RectOffset(24, 24, 22, 22), expandWidth: true, expandHeight: false);
            var spTop = MaterialLayout.CreateChild(spCard, "SpTop");
            MaterialLayout.SetLayout(spTop, height: 26f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(spTop, align: TextAnchor.MiddleLeft);
            var spTitle = MaterialLayout.CreateText(spTop, "Highway Note Speed (Default: 5)", 15f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(spTitle, height: 22f, flexW: 1f, flexH: 0f);
            _edSpeedValTxt = MaterialLayout.CreateDisplayText(spTop, "5", 20f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_edSpeedValTxt, height: 24f);
            _edSpeedSlider = MaterialLayout.CreateSdfSlider(spCard, "EdSpeedSlider", 1f, 15f, 5f, OnNoteSpeedSliderChanged, trackHeight: 16f);
            MaterialLayout.CreateSpacer(spCard, flexH: true);
            var spNote = MaterialLayout.CreateText(spCard, "Scale 1 to 15 (Higher = faster scroll)", 12.5f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium);
            MaterialLayout.SetLayout(spNote, height: 18f);

            var prCard = MaterialLayout.CreateSdfSurface(botRow, "PresetsCard", MaterialTokens.SurfaceContainerLow, radius: 28f).rectTransform;
            MaterialLayout.SetLayout(prCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(prCard, spacing: 10f, padding: new RectOffset(24, 24, 22, 22), expandWidth: true, expandHeight: false);
            _edEnginePresetVal = MountClickablePresetRow(prCard, "Engine Preset", () => CycleProfilePreset(0));
            _edHighwayPresetVal = MountClickablePresetRow(prCard, "Highway Preset", () => CycleProfilePreset(1));
            _edCameraPresetVal = MountClickablePresetRow(prCard, "Camera Preset", () => CycleProfilePreset(2));
            _edCalibVal = MountClickablePresetRow(prCard, "Input Calibration", StepInputCalibration);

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
        // BUILD V3-10C CONTROLLER & INPUT BINDINGS REMAPPER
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

            _bdBindToggleBtn = new FretActionButton(height: 50f, fontSize: 16f, padX: 20, expandWidth: true);
            _bdBindToggleBtn.Mount(left);
            _bdBindToggleBtn.Bind(new FretActionButtonProps("Bind Device to Profile", FretButtonVariant.PrimaryCyan, null, ToggleSelectedDeviceBinding, "link"));

            _bdResetBtn = new FretActionButton(height: 46f, fontSize: 15f, padX: 20, expandWidth: true);
            _bdResetBtn.Mount(left);
            _bdResetBtn.Bind(new FretActionButtonProps("Reset to Device Defaults", FretButtonVariant.SecondaryTonal, null, ResetBindingsToDefaults, "restart_alt"));

            // RIGHT PANE: REMAPPING MATRIX + CONDITIONAL LIVE SENSORS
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
            _bdHeaderSubTxt = MaterialLayout.CreateText(hCol, "Select any action to capture a physical control, or clear it with X", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_bdHeaderSubTxt, height: 18f, flexW: 1f, flexH: 0f);

            _bdListeningPill = new BadgePill(13.5f, 16, 8, MaterialTokens.RadiusFullPill);
            _bdListeningPill.Mount(rHead);

            // Real Guitar gameplay info card (shown when mode == ProGuitar & !_bindingsMenuMode)
            _bdProGuitarInfoCard = MaterialLayout.CreateSdfSurface(right, "ProGuitarInfoCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(_bdProGuitarInfoCard, flexW: 1f, flexH: 1f, minH: 220f);
            MaterialLayout.AddVLayout(_bdProGuitarInfoCard, spacing: 18f, padding: new RectOffset(32, 32, 36, 36), align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);
            MaterialLayout.CreateIcon(_bdProGuitarInfoCard, "graphic_eq", 40f, MaterialTokens.Primary);
            MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(_bdProGuitarInfoCard, "Real Guitar Uses Direct Audio Input", 24f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center), height: 32f, width: 640f);
            _bdProGuitarInfoTxt = MaterialLayout.CreateText(_bdProGuitarInfoCard, string.Empty, 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.Center, wrap: true);
            MaterialLayout.SetLayout(_bdProGuitarInfoTxt, height: 52f, width: 660f);
            var rgBtnRow = MaterialLayout.CreateChild(_bdProGuitarInfoCard, "RgBtnRow");
            MaterialLayout.SetLayout(rgBtnRow, height: 50f, width: 620f);
            MaterialLayout.AddHLayout(rgBtnRow, spacing: 14f, align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);
            var openRgSettingsBtn = new FretActionButton(height: 50f, fontSize: 15.5f, padX: 24, expandWidth: false);
            openRgSettingsBtn.Mount(rgBtnRow);
            openRgSettingsBtn.Bind(new FretActionButtonProps("Open Real Guitar Audio Settings", FretButtonVariant.PrimaryCyan, null, OpenSoundRealGuitarSettings, "settings"));
            var toMenuNavBtn = new FretActionButton(height: 50f, fontSize: 15.5f, padX: 22, expandWidth: false);
            toMenuNavBtn.Mount(rgBtnRow);
            toMenuNavBtn.Bind(new FretActionButtonProps("Edit Menu Navigation", FretButtonVariant.SecondaryTonal, null, () => { _bindingsMenuMode = true; RefreshBindingsRemapper(); }, "gamepad"));

            // Matrix Split: Scrollable Dynamic Binding Rows (Left) | Real Aux & Conditional Axis Sensors (Right 380px)
            _bdMatrixSplit = MaterialLayout.CreateChild(right, "MatrixSplit");
            MaterialLayout.SetLayout(_bdMatrixSplit, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(_bdMatrixSplit, spacing: 22f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            _bdRowsScroll = MaterialLayout.CreateVerticalScrollView(_bdMatrixSplit, "BindingRowsScroll", spacing: 10f, padding: new RectOffset(2, 10, 2, 12));
            MaterialLayout.SetLayout(_bdRowsScroll.GetComponent<RectTransform>(), flexW: 1f, flexH: 1f, minH: 0f);
            _bdRowsHost = _bdRowsScroll.content;

            _bdSensorCol = MaterialLayout.CreateChild(_bdMatrixSplit, "AuxSensorCol");
            MaterialLayout.SetLayout(_bdSensorCol, width: 380f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_bdSensorCol, spacing: 14f, expandWidth: true, expandHeight: false);

            (_bdStarPowerTile, _bdStarPowerVal) = MountAuxControlTile(_bdSensorCol, "bolt", "Star Power (Overdrive)", "Unbound", () => StartListeningForAuxAction(ActionStrings.GUITAR_STAR_POWER));
            (_bdStartTile, _bdStartVal) = MountAuxControlTile(_bdSensorCol, "pause_circle", "Start / Pause (Menu)", "Unbound", () => StartListeningForAuxAction(ActionStrings.MENU_START));

            // Conditional Live Whammy Bar Axis Card (only visible when real axis binding exists)
            _bdWhammyCard = MaterialLayout.CreateSdfSurface(_bdSensorCol, "WhammyAxisCard", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(_bdWhammyCard, height: 152f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_bdWhammyCard, spacing: 14f, padding: new RectOffset(22, 22, 18, 18), expandWidth: true, expandHeight: false);
            var whHead = MaterialLayout.CreateChild(_bdWhammyCard, "WhHead");
            MaterialLayout.SetLayout(whHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(whHead, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(whHead, "Live Whammy Axis", 15.5f, MaterialTokens.OnSurface, FontWeight.Bold), height: 22f, flexW: 1f, flexH: 0f);
            _bdWhammyPctTxt = MaterialLayout.CreateDisplayText(whHead, "0%", 19f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_bdWhammyPctTxt, height: 24f);
            var whTrack = MaterialLayout.CreateSdfPill(_bdWhammyCard, "WhTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
            MaterialLayout.SetLayout(whTrack, height: 14f, flexW: 1f, flexH: 0f);
            _bdWhammyFillRt = MaterialLayout.CreateSdfPill(whTrack, "WhFill", MaterialTokens.Primary).rectTransform;
            _bdWhammyFillRt.anchorMin = new Vector2(0f, 0f);
            _bdWhammyFillRt.anchorMax = new Vector2(0f, 1f);
            _bdWhammyFillRt.offsetMin = Vector2.zero;
            _bdWhammyFillRt.offsetMax = Vector2.zero;
            MaterialLayout.CreateSpacer(_bdWhammyCard, flexH: true);
            _bdWhammyAxisLbl = MaterialLayout.CreateText(_bdWhammyCard, "Bound Control: -", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium);
            MaterialLayout.SetLayout(_bdWhammyAxisLbl, height: 18f);

            // Conditional Tilt Overdrive Sensor Card (only visible when real tilt axis binding exists)
            _bdTiltCard = MaterialLayout.CreateSdfSurface(_bdSensorCol, "TiltSensorCard", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(_bdTiltCard, height: 152f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_bdTiltCard, spacing: 14f, padding: new RectOffset(22, 22, 18, 18), expandWidth: true, expandHeight: false);
            var tlHead = MaterialLayout.CreateChild(_bdTiltCard, "TlHead");
            MaterialLayout.SetLayout(tlHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tlHead, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(tlHead, "Tilt Sensor Axis", 15.5f, MaterialTokens.OnSurface, FontWeight.Bold), height: 22f, flexW: 1f, flexH: 0f);
            _bdTiltDegTxt = MaterialLayout.CreateDisplayText(tlHead, "0 deg", 19f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_bdTiltDegTxt, height: 24f);
            var tlTrack = MaterialLayout.CreateSdfPill(_bdTiltCard, "TlTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
            MaterialLayout.SetLayout(tlTrack, height: 14f, flexW: 1f, flexH: 0f);
            _bdTiltFillRt = MaterialLayout.CreateSdfPill(tlTrack, "TlFill", MaterialTokens.StageSage).rectTransform;
            _bdTiltFillRt.anchorMin = new Vector2(0f, 0f);
            _bdTiltFillRt.anchorMax = new Vector2(0f, 1f);
            _bdTiltFillRt.offsetMin = Vector2.zero;
            _bdTiltFillRt.offsetMax = Vector2.zero;
            MaterialLayout.CreateSpacer(_bdTiltCard, flexH: true);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(_bdTiltCard, "Live angle from bound tilt axis", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium), height: 18f);
        }

        // =========================================================================
        // BUILD REAL GPU-SDF RENAME MODAL
        // =========================================================================

        private void BuildRenameModal(RectTransform host)
        {
            _renameModalRoot = MaterialLayout.CreateChild(host, "RenameProfileModal");
            MaterialLayout.Stretch(_renameModalRoot);

            var scrim = MaterialLayout.CreatePanel(
                _renameModalRoot,
                "RenameScrim",
                new Color(8f / 255f, 7f / 255f, 6f / 255f, 0.78f),
                radius: 0,
                raycastTarget: true);
            MaterialLayout.Stretch(scrim);
            MaterialLayout.MakeInteractive(scrim, CloseRenameModal);

            var card = MaterialLayout.CreateSdfSurface(
                _renameModalRoot,
                "RenameCard",
                MaterialTokens.SurfaceContainer,
                radius: 32f,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1.5f,
                shadowSoftness: 36f,
                shadowOffsetY: -12f,
                shadowAlpha: 0.65f,
                raycastTarget: true).rectTransform;
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(620f, 300f);
            card.anchoredPosition = Vector2.zero;
            MaterialLayout.AddVLayout(card, spacing: 18f, padding: new RectOffset(34, 34, 30, 28), expandWidth: true, expandHeight: false);

            _renameTitleTxt = MaterialLayout.CreateDisplayText(card, "Rename Profile", 28f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_renameTitleTxt, height: 36f, flexW: 1f, flexH: 0f);

            var sub = MaterialLayout.CreateText(card, "Type any custom name (1 to 32 characters). Press Enter to save or Esc to cancel.", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(sub, height: 22f, flexW: 1f, flexH: 0f);

            var inputBg = MaterialLayout.CreateSdfSurface(
                card,
                "RenameInputFrame",
                MaterialTokens.SurfaceContainerLowest,
                radius: 18f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1.2f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(inputBg, height: 56f, flexW: 1f, flexH: 0f);

            var textArea = MaterialLayout.CreateChild(inputBg, "TextArea");
            textArea.anchorMin = Vector2.zero;
            textArea.anchorMax = Vector2.one;
            textArea.offsetMin = new Vector2(18f, 6f);
            textArea.offsetMax = new Vector2(-18f, -6f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var uiFont = MaterialTokens.GetUiFont();

            var placeholder = MaterialLayout.CreateChild(textArea, "Placeholder");
            MaterialLayout.Stretch(placeholder);
            var phTxt = placeholder.gameObject.AddComponent<TextMeshProUGUI>();
            if (uiFont != null) phTxt.font = uiFont;
            phTxt.text = "Enter profile name...";
            phTxt.fontSize = 20f;
            phTxt.fontWeight = FontWeight.Medium;
            phTxt.color = MaterialTokens.OnSurfaceMuted;
            phTxt.alignment = TextAlignmentOptions.MidlineLeft;
            phTxt.raycastTarget = false;

            var textGo = MaterialLayout.CreateChild(textArea, "Text");
            MaterialLayout.Stretch(textGo);
            var valTxt = textGo.gameObject.AddComponent<TextMeshProUGUI>();
            if (uiFont != null) valTxt.font = uiFont;
            valTxt.text = string.Empty;
            valTxt.fontSize = 20f;
            valTxt.fontWeight = FontWeight.SemiBold;
            valTxt.color = MaterialTokens.OnSurface;
            valTxt.alignment = TextAlignmentOptions.MidlineLeft;
            valTxt.textWrappingMode = TextWrappingModes.NoWrap;
            valTxt.raycastTarget = false;

            _renameInputField = inputBg.gameObject.AddComponent<TMP_InputField>();
            _renameInputField.textViewport = textArea;
            _renameInputField.textComponent = valTxt;
            _renameInputField.placeholder = phTxt;
            _renameInputField.characterLimit = 32;
            _renameInputField.lineType = TMP_InputField.LineType.SingleLine;
            _renameInputField.customCaretColor = true;
            _renameInputField.caretColor = MaterialTokens.Primary;
            _renameInputField.caretWidth = 3;
            _renameInputField.selectionColor = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.35f);
            _renameInputField.onSubmit.AddListener(_ => SubmitRenameModal());
            _renameInputField.onValueChanged.AddListener(_ =>
            {
                if (_renameErrorTxt != null) _renameErrorTxt.text = string.Empty;
            });

            _renameErrorTxt = MaterialLayout.CreateText(card, string.Empty, 13f, MaterialTokens.ErrorWarmCrimson, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_renameErrorTxt, height: 18f, flexW: 1f, flexH: 0f);

            var btnRow = MaterialLayout.CreateChild(card, "RenameBtnRow");
            MaterialLayout.SetLayout(btnRow, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(btnRow, spacing: 14f, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

            var cancelBtn = new FretActionButton(height: 48f, fontSize: 15.5f, padX: 26, expandWidth: false);
            cancelBtn.Mount(btnRow);
            cancelBtn.Bind(new FretActionButtonProps("Cancel", FretButtonVariant.SecondaryTonal, null, CloseRenameModal));

            var saveBtn = new FretActionButton(height: 48f, fontSize: 15.5f, padX: 28, expandWidth: false);
            saveBtn.Mount(btnRow);
            saveBtn.Bind(new FretActionButtonProps("Save Name", FretButtonVariant.PrimaryCyan, null, () => SubmitRenameModal(), "check"));

            _renameModalRoot.gameObject.SetActive(false);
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
                Title = "Instruments & Audio",
                LeftSubtitle = "Hardware rigs, live connection status, Real Guitar audio inputs, calibration & bindings",
                TitleFontSize = 36f,
                OnBackClick = () => MenuManager.Instance?.PopMenu(),
            });

            var unconfigured = InstrumentRigService.GetUnconfiguredDetectedDevices();
            _listKickerTxt.text = unconfigured.Count > 0
                ? $"Configured Instruments {dot} {connectedCount} Seated {dot} +{unconfigured.Count} Detected"
                : $"Configured Instruments {dot} {connectedCount} Seated on Stage";

            var rows = new List<SpineRowProps>(_profiles.Count + (unconfigured.Count > 0 ? 1 : 0));
            for (int i = 0; i < _profiles.Count; i++)
            {
                var prof = _profiles[i];
                var rigStatus = InstrumentRigService.BuildRigStatus(prof);
                bool seated = rigStatus.IsSeated;
                string stateLabel = InstrumentRigService.FormatConnectionBadge(rigStatus);
                Color cueCol = rigStatus.ConnectionState switch
                {
                    RigConnectionState.SeatedConnected => MaterialTokens.StageSage,
                    RigConnectionState.SeatedDisconnected => MaterialTokens.ErrorWarmCrimson,
                    RigConnectionState.StandbyConnected => MaterialTokens.Primary,
                    _ => MaterialTokens.OnSurfaceMuted,
                };
                Color cueBg = rigStatus.ConnectionState switch
                {
                    RigConnectionState.SeatedConnected => MaterialTokens.TertiaryContainer,
                    RigConnectionState.SeatedDisconnected => MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.20f),
                    RigConnectionState.StandbyConnected => MaterialTokens.PrimaryContainer,
                    _ => MaterialTokens.SurfaceContainerHigh,
                };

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
                    Title = rigStatus.RigName,
                    Subtitle = $"{prof.CurrentInstrument} {dot} {(rigStatus.IsExplicitGuest ? "Guest" : $"Last: {rigStatus.LastAccountName}")}",
                    RightCueText = stateLabel,
                    RightCueColor = cueCol,
                    RightCueBg = cueBg,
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
                    new FretHintItem(MaterialTokens.FretGreenFill, "Edit Instrument", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Main Menu", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Default Player", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Toggle Seat", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Add Instrument", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = "Instruments persist hardware & calibration · Players own feel & wallets",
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
                _quickBindBtn.gameObject.SetActive(false);
                _inputHealthRow.DestroyChildren();
                return;
            }

            _switchAccBtn.SetVisible(true);
            _seatToggleBtn.SetVisible(true);
            _quickBindBtn.gameObject.SetActive(true);

            string dot = MaterialTokens.MidDot();
            var rigStatus = InstrumentRigService.BuildRigStatus(prof);
            bool seated = rigStatus.IsSeated;
            _detailTitle.text = $"{rigStatus.RigName} {dot} {prof.CurrentInstrument}";

            var accId = AccountContainer.GetDefaultAccountId(prof.Id);
            var acc = accId.HasValue ? AccountContainer.GetAccount(accId.Value) : null;
            var badge = acc != null ? AccountContainer.GetEquippedBadge(acc.Id) : null;
            var band = CouchSessionService.GetActiveBand();

            string bandPart = band != null ? $" {dot} Active in {band.BandName}" : string.Empty;
            _detailSub.text = acc != null
                ? $"Default Player: {acc.DisplayName} (${acc.CurrencyBalance:N0})" + (badge != null ? $" [{badge.Tag}]" : string.Empty) + bandPart
                : $"Guest {dot} Press Yellow Fret to assign a default Player";

            bool isAlert = rigStatus.ConnectionState == RigConnectionState.SeatedDisconnected;
            bool isReady = rigStatus.ConnectionState is RigConnectionState.SeatedConnected or RigConnectionState.StandbyConnected;
            _hardwareStatusPill.Bind(new BadgePillProps(
                InstrumentRigService.FormatConnectionBadge(rigStatus),
                isAlert ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.22f)
                    : isReady ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh,
                isAlert ? MaterialTokens.ErrorWarmCrimson
                    : isReady ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceMuted));

            _hwModeVal.text = $"{prof.GameMode} ({prof.CurrentInstrument})";
            bool smartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            _hwCapoVal.text = smartCapo ? "Smart Capo Auto-Drop" : "Keep Original Capo";

            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            _ctrlNavVal.text = devInfo != null && devInfo.Controllers.Count > 0
                ? devInfo.Controllers[0].displayName
                : "Keyboard / Unbound";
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
                _quickBindBtnTxt.text = "Pick Vocal Mic";
                int liveCount = devInfo?.Microphones.Count ?? 0;
                int connectedCount = MicrophoneWatcher.Connected.Count;
                _hwAudioVal.text = $"{liveCount} Bound Mic {dot} {connectedCount} Detected";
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
            else if (prof.GameMode == GameMode.ProGuitar)
            {
                _quickBindBtnTxt.text = "Guitar Audio";
                var settings = SettingsManager.Settings;
                var rigRec = AccountContainer.GetInstrumentRig(prof.Id);
                string rgRaw = !string.IsNullOrEmpty(rigRec?.RealGuitarInputValue)
                    ? rigRec!.RealGuitarInputValue
                    : (settings?.RealGuitarInput?.Value ?? RealGuitarInputs.AUTO);
                bool rgLive = InstrumentRigService.IsRealGuitarInputConnected(rgRaw, out string rgResolved);
                string tone = settings?.RealGuitarMonitorTone?.Value.ToString() ?? "CleanAmp";
                bool monitorOn = settings?.RealGuitarHearGuitar?.Value ?? false;
                _hwAudioVal.text = rgResolved;
                AddHealthChip(
                    rgLive ? $"Connected: {rgResolved}" : $"Unplugged: {rgResolved}",
                    rgLive ? MaterialTokens.TertiaryContainer : MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.20f),
                    rgLive ? MaterialTokens.StageSage : MaterialTokens.ErrorWarmCrimson,
                    OpenRealGuitarInputPicker);
                AddHealthChip(monitorOn ? $"Monitor: {tone}" : "Monitor: Off", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, OpenSoundRealGuitarSettings);
            }
            else
            {
                _quickBindBtnTxt.text = "Pick Controller";
                int ctrlCount = devInfo?.Controllers.Count ?? 0;
                int availCount = InputSystem.devices.Count(d => d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d));
                _hwAudioVal.text = $"{ctrlCount} Bound {dot} {availCount} Detected";
                if (devInfo != null && ctrlCount > 0)
                {
                    foreach (var c in devInfo.Controllers.Take(2))
                    {
                        AddHealthChip($"Bound: {c.displayName}", MaterialTokens.TertiaryContainer, MaterialTokens.StageSage, OpenControllerPicker);
                    }
                }
                else
                {
                    AddHealthChip("No Controller Bound - Click to Pick", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurfaceVariant, OpenControllerPicker);
                }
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
                    PlayerContainer.GetPlayerFromProfile(prof)?.DeviceInfo?.RefreshGameMode();
                    ToastManager.ToastSuccess($"Set {prof.Name} to {captured.Label}");
                    RefreshProfileEditor();
                });
            }

            // Instrument-Aware Hardware / Mic / Real Guitar Chips
            _edHardwareChipsHost.DestroyChildren();
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            bool isVocals = prof.GameMode is GameMode.Vocals or GameMode.PartyVocals;

            if (isVocals)
            {
                var boundMic = devInfo?.Microphones.FirstOrDefault();
                _edDeviceCardHeaderTxt.text = "Assigned Microphone";
                _edDeviceCardHintTxt.text = "Click banner or chip to bind / unbind";
                SetIconGlyph(_edDeviceIconImg, "mic");
                _edDeviceTitleTxt.text = boundMic != null ? boundMic.DisplayName : "No Microphone Bound";
                _edDeviceSubTxt.text = boundMic != null
                    ? "Bound to this profile · Live peak monitor below"
                    : $"{MicrophoneWatcher.Connected.Count} microphone(s) detected · Click to pick";
                _edDeviceActionTxt.text = boundMic != null ? "Unbind Mic" : "Pick Mic";

                var connectedMics = MicrophoneWatcher.Connected
                    .OrderBy(info => MicrophoneClaim.IsBluetoothHandsFreeDevice(info.DisplayName) ? 1 : 0)
                    .ThenBy(info => info.DisplayName, StringComparer.OrdinalIgnoreCase)
                    .Take(3)
                    .ToList();

                if (connectedMics.Count == 0)
                {
                    AddEdDeviceChip("No Microphones Detected", "Rescan", false, () =>
                    {
                        BindingsContainer.RefreshMicrophones();
                        RefreshProfileEditor();
                    });
                }
                else
                {
                    foreach (var mic in connectedMics)
                    {
                        bool isBound = devInfo != null && devInfo.Microphones.Any(m => m.DisplayName == mic.DisplayName);
                        var capturedMic = mic;
                        AddEdDeviceChip(mic.DisplayName, isBound ? "Bound" : "Bind", isBound, () =>
                        {
                            if (isBound) UnbindMicFromProfile(prof, capturedMic.DisplayName);
                            else BindVocalMicToProfileAsync(prof, capturedMic).Forget();
                        });
                    }
                }
            }
            else if (prof.GameMode == GameMode.ProGuitar)
            {
                var settings = SettingsManager.Settings;
                string currentInput = settings?.RealGuitarInput?.Value ?? RealGuitarInputs.AUTO;
                string currentName = RealGuitarInputs.DisplayName(currentInput);
                bool monitorOn = settings?.RealGuitarHearGuitar?.Value ?? false;
                string tone = settings?.RealGuitarMonitorTone?.Value.ToString() ?? "CleanAmp";

                _edDeviceCardHeaderTxt.text = "Real Guitar Audio Input";
                _edDeviceCardHintTxt.text = "Audio settings apply globally to Real Guitar";
                SetIconGlyph(_edDeviceIconImg, "music_note");
                _edDeviceTitleTxt.text = currentName;
                _edDeviceSubTxt.text = $"Monitor: {(monitorOn ? $"On ({tone})" : "Off")} · Click banner to pick input";
                _edDeviceActionTxt.text = "Sound Settings";

                AddEdDeviceChip("Pick Audio Input", "Cycle", true, OpenRealGuitarInputPicker);
                AddEdDeviceChip($"Tone: {tone}", "Cycle", monitorOn, CycleRealGuitarMonitorTone);
                AddEdDeviceChip("Rescan Inputs", "Refresh", false, () =>
                {
                    SettingsManager.Settings?.RescanRealGuitarInputs();
                    ToastManager.ToastInformation("Rescanned Real Guitar audio inputs");
                    RefreshProfileEditor();
                });
            }
            else
            {
                var boundCtrls = devInfo?.Controllers ?? new List<InputDevice>();
                var primaryCtrl = boundCtrls.FirstOrDefault();
                _edDeviceCardHeaderTxt.text = "Assigned Controller";
                _edDeviceCardHintTxt.text = "Click banner or chip to bind / unbind";
                SetIconGlyph(_edDeviceIconImg, "sports_esports");
                _edDeviceTitleTxt.text = primaryCtrl != null ? primaryCtrl.displayName : "No Controller Bound";
                _edDeviceSubTxt.text = primaryCtrl != null
                    ? $"{boundCtrls.Count} bound controller(s) · Press Edit Input Bindings to remap"
                    : "Click Pick Controller to assign a guitar, drum kit, keyboard, or pad";
                _edDeviceActionTxt.text = primaryCtrl != null ? "Switch Controller" : "Pick Controller";

                var detected = InputSystem.devices
                    .Where(d => d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d))
                    .Take(3)
                    .ToList();

                if (detected.Count == 0)
                {
                    AddEdDeviceChip("No Controllers Detected", "Pick", false, OpenControllerPicker);
                }
                else
                {
                    foreach (var d in detected)
                    {
                        bool isBound = devInfo != null && devInfo.ContainsController(d);
                        var capturedDev = d;
                        AddEdDeviceChip(d.displayName, isBound ? "Bound" : "Bind", isBound, () =>
                        {
                            if (isBound) UnbindControllerFromProfile(prof, capturedDev);
                            else BindControllerToProfile(prof, capturedDev);
                            RefreshProfileEditor();
                        });
                    }
                }
            }

            // Conditional Vocal Range Auto-Fit Card (Vocals / PartyVocals ONLY!)
            _edVocalRangeCardRt.gameObject.SetActive(isVocals);
            if (isVocals)
            {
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
            }

            // Speed, Presets, Switches
            _suppressSlider = true;
            _edSpeedSlider.SetValueWithoutNotify(Mathf.Clamp(prof.NoteSpeed, 1f, 15f));
            _edSpeedValTxt.text = $"{prof.NoteSpeed:0.##}";
            _suppressSlider = false;

            var eng = CustomContentManager.EnginePresets.GetPresetById(prof.EnginePreset);
            var hwy = CustomContentManager.HighwayPresets.GetPresetById(prof.HighwayPreset);
            var cam = CustomContentManager.CameraSettings.GetPresetById(prof.CameraPreset);
            _edEnginePresetVal.text = eng != null ? eng.Name : "Default";
            _edHighwayPresetVal.text = hwy != null ? hwy.Name.Replace("[Shop] ", string.Empty) : "Default";
            _edCameraPresetVal.text = cam != null ? cam.Name : "Default";
            _edCalibVal.text = prof.InputCalibrationMilliseconds == 0
                ? "0 ms"
                : $"{prof.InputCalibrationMilliseconds:+#;-#;0} ms";

            _edLeftySwitchHost.DestroyChildren();
            MaterialLayout.CreateSdfSwitch(_edLeftySwitchHost, "LeftySw", prof.LeftyFlip, () => ToggleProfileBool(0));
            _edBotSwitchHost.DestroyChildren();
            MaterialLayout.CreateSdfSwitch(_edBotSwitchHost, "BotSw", prof.IsBot, () => ToggleProfileBool(1));

            _edEligibilityTxt.text = prof.IsBot ? "Bot Assist · Unranked Preview Only" : "Tour & Leaderboard Eligible";
            _edEligibilityTxt.color = prof.IsBot ? MaterialTokens.Primary : MaterialTokens.StageSage;

            UpdateEditorLiveReadout();

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Rename / Edit", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Back to Profiles", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Open Input Bindings", OpenBindingsRemapper, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, isVocals ? "Pick Vocal Mic" : prof.GameMode == GameMode.ProGuitar ? "Guitar Audio" : "Pick Controller", OpenInstrumentDevicePicker, FretPromptKind.Orange),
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
                LeftSubtitle = $"{prof?.Name ?? "Player"} {dot} {prof?.CurrentInstrument} · Dynamic Binding Set Editor",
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

            RefreshDevicesList();

            var devInfo = prof != null ? BindingsContainer.GetDeviceInfoForProfile(prof) : null;
            _bdDevicesKickerTxt.text = $"CONNECTED DEVICES {dot} {_devices.Count} DETECTED";
            var devRows = new List<SpineRowProps>(Math.Max(1, _devices.Count));
            for (int i = 0; i < _devices.Count; i++)
            {
                var d = _devices[i];
                bool bound = devInfo != null && devInfo.ContainsController(d);
                string icon = d is Keyboard ? "keyboard" : d.displayName.IndexOf("guitar", StringComparison.OrdinalIgnoreCase) >= 0 ? "album" : "sports_esports";
                devRows.Add(new SpineRowProps
                {
                    Id = d.deviceId.ToString(),
                    IconName = icon,
                    Title = d.displayName,
                    Subtitle = d.layout,
                    RightCueText = bound ? "Bound" : "Available",
                    RightCueColor = bound ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant,
                    RightCueBg = bound ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh,
                });
            }
            if (devRows.Count == 0)
            {
                devRows.Add(new SpineRowProps { Id = "none", IconName = "sports_esports", Title = "No Input Devices Detected", Subtitle = "Connect a controller or keyboard" });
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
                    new FretHintItem(MaterialTokens.FretYellowFill, "Reset Defaults", ResetBindingsToDefaults, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Gameplay / Menu Pivot", () => { _bindingsMenuMode = !_bindingsMenuMode; BindBindingsStage(); }, FretPromptKind.Orange),
                },
                RightCaption = "Changes Copy Hardcoded Defaults & Save to bindings.json",
            });
        }

        private void RefreshDevicesList()
        {
            _devices.Clear();
            foreach (var d in InputSystem.devices)
            {
                if (d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d))
                {
                    _devices.Add(d);
                }
            }
        }

        private InputDevice? GetSelectedDevice() =>
            _selectedDeviceIdx >= 0 && _selectedDeviceIdx < _devices.Count ? _devices[_selectedDeviceIdx] : null;

        private void BindBindingsStage()
        {
            var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
            var dev = GetSelectedDevice();
            var devInfo = prof != null ? BindingsContainer.GetDeviceInfoForProfile(prof) : null;
            bool isBound = dev != null && devInfo != null && devInfo.ContainsController(dev);

            _bdBindToggleBtn.Bind(new FretActionButtonProps(
                isBound ? "Unbind Device from Profile" : "Bind Device to Profile",
                isBound ? FretButtonVariant.SecondaryTonal : FretButtonVariant.PrimaryCyan,
                null,
                ToggleSelectedDeviceBinding,
                isBound ? null : "link"));

            var mode = EffectiveBindingsMode;
            string devName = dev != null ? dev.displayName : "No Device Selected";
            _bdHeaderTitleTxt.text = $"{devName} · {(_bindingsMenuMode ? "Menu Navigation" : $"{mode} Bindings")}";

            // Honest ProGuitar gameplay info screen (Real Guitar uses audio input, not HID controller bindings)
            bool showProGuitarBanner = !_bindingsMenuMode && prof != null && prof.GameMode == GameMode.ProGuitar;
            _bdProGuitarInfoCard.gameObject.SetActive(showProGuitarBanner);
            _bdMatrixSplit.gameObject.SetActive(!showProGuitarBanner);
            _bdResetBtn.SetVisible(!showProGuitarBanner);

            if (showProGuitarBanner)
            {
                _bdListeningPill.SetVisible(false);
                var settings = SettingsManager.Settings;
                string rgInput = settings != null ? RealGuitarInputs.DisplayName(settings.RealGuitarInput.Value) : "Auto";
                string rgTone = settings?.RealGuitarMonitorTone?.Value.ToString() ?? "CleanAmp";
                bool monitor = settings?.RealGuitarHearGuitar?.Value ?? false;
                _bdProGuitarInfoTxt.text =
                    $"Active Input: {rgInput}  |  Monitor: {(monitor ? $"On ({rgTone})" : "Off")}\n" +
                    "Use Sound Settings to adjust audio interface, channel, or tone. Switch to Menu Navigation to remap buttons for menus.";
                _bdHeaderSubTxt.text = "Audio-tracked instrument · Remap Menu Navigation separately";
                return;
            }

            _bdHeaderSubTxt.text = "Select any action to capture a physical control, or clear it with X";

            _bindingRows.Clear();
            var activeSet = prof != null && dev != null ? GetActiveBindingSet(prof, dev, mode) : null;
            var template = ReusableBindingSetTemplates.GetTemplate(mode);

            foreach (var kvp in template)
            {
                string key = kvp.Key;
                var info = kvp.Value;
                string label = ResolveLocalizedActionLabel(info.Key, key);
                var (glyph, fill, ink, isPill) = ResolveGlyphStyleForAction(key);
                string disp = FormatBindingDisplay(activeSet, key);

                _bindingRows.Add(new BindingRowEntry
                {
                    Key = key,
                    Label = label,
                    Glyph = glyph,
                    BadgeFill = fill,
                    BadgeInk = ink,
                    IsPillGlyph = isPill,
                    CurrentBindingDisplay = disp,
                    ActionInfo = info,
                });
            }

            if (!string.IsNullOrEmpty(_listeningBindingKey))
            {
                var listenRow = _bindingRows.FirstOrDefault(r => r.Key == _listeningBindingKey);
                _bdListeningPill.SetVisible(true);
                _bdListeningPill.Bind(new BadgePillProps(
                    $"Listening for {listenRow?.Label ?? _listeningBindingKey}...",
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
                bool isUnbound = string.Equals(entry.CurrentBindingDisplay, "Unbound", StringComparison.Ordinal);

                var row = MaterialLayout.CreateSdfSurface(
                    _bdRowsHost,
                    $"BindRow_{entry.Key}",
                    isListening ? MaterialTokens.Primary : MaterialTokens.SurfaceContainer,
                    radius: 22f,
                    shadowSoftness: isListening ? 20f : 0f,
                    shadowOffsetY: -6f,
                    shadowAlpha: isListening ? 0.42f : 0f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(row, height: 60f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 14f, padding: new RectOffset(18, 14, 0, 0), align: TextAnchor.MiddleLeft);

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
                var bt = MaterialLayout.CreateDisplayText(badge, entry.Glyph, 13f, entry.BadgeInk, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(bt, height: 20f);

                var lbl = MaterialLayout.CreateText(row, entry.Label, 16.5f, isListening ? MaterialTokens.OnPrimary : MaterialTokens.OnSurface, isListening ? FontWeight.Heavy : FontWeight.Bold);
                MaterialLayout.SetLayout(lbl, height: 24f, flexW: 1f, flexH: 0f);

                var pillBg = MaterialLayout.CreateSdfPill(
                    row,
                    "ValPill",
                    isListening ? MaterialTokens.OnPrimary : MaterialTokens.SurfaceContainerHigh).rectTransform;
                MaterialLayout.SetLayout(pillBg, height: 34f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(pillBg, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
                string valText = isListening ? "Press control or Esc" : entry.CurrentBindingDisplay;
                Color valColor = isListening
                    ? MaterialTokens.OnSurface
                    : isUnbound
                        ? MaterialTokens.OnSurfaceMuted
                        : MaterialTokens.OnSurfaceVariant;
                var vt = MaterialLayout.CreateText(pillBg, valText, 13f, valColor, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(vt, height: 18f);

                int capturedIdx = i;
                MaterialLayout.MakeInteractive(row, () =>
                {
                    _focusedBindingIdx = capturedIdx;
                    StartListeningAtFocused();
                });

                // Real Clear / Unbind button on each row
                var clearBtn = MaterialLayout.CreateSdfPill(
                    row,
                    $"Clear_{entry.Key}",
                    isListening
                        ? MaterialTokens.WithAlpha(MaterialTokens.OnPrimary, 0.25f)
                        : MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.14f),
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(clearBtn, width: 34f, height: 34f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(clearBtn, align: TextAnchor.MiddleCenter);
                var clearTxt = MaterialLayout.CreateDisplayText(
                    clearBtn,
                    "X",
                    14.5f,
                    isListening ? MaterialTokens.OnPrimary : MaterialTokens.ErrorWarmCrimson,
                    FontWeight.Heavy,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(clearTxt, flexW: 1f, flexH: 1f);
                string capturedKey = entry.Key;
                MaterialLayout.MakeInteractive(clearBtn, () =>
                {
                    if (prof == null || dev == null) return;
                    CancelBindingListen();
                    ClearBindingForAction(prof, dev, capturedKey, silent: false);
                    BindBindingsStage();
                });
            }

            // Auxiliary tiles show REAL binding values from active sets
            var gpSet = prof != null && dev != null ? GetActiveBindingSet(prof, dev, prof.GameMode) : null;
            var menuSet = prof != null && dev != null ? GetActiveBindingSet(prof, dev, GameMode.Menu) : null;

            string spKey = prof?.GameMode switch
            {
                GameMode.Vocals or GameMode.PartyVocals => ActionStrings.VOCAL_STAR_POWER,
                GameMode.ProKeys => ActionStrings.KEYS_STAR_POWER,
                _ => ActionStrings.GUITAR_STAR_POWER,
            };
            bool hasSp = gpSet != null && ReusableBindingSetTemplates.GetTemplate(prof?.GameMode).ContainsKey(spKey);
            _bdStarPowerTile.gameObject.SetActive(hasSp);
            if (hasSp) _bdStarPowerVal.text = FormatBindingDisplay(gpSet, spKey);
            _bdStartVal.text = FormatBindingDisplay(menuSet, ActionStrings.MENU_START);

            // Conditional Whammy / Tilt Axis Cards (ONLY visible when real axis bindings exist!)
            bool hasWhammy = activeSet != null &&
                             activeSet.Bindings.TryGetValue(ActionStrings.GUITAR_WHAMMY, out var wb) &&
                             wb is ReusableAxisBinding whammyAxis &&
                             whammyAxis.Bindings.Count > 0;
            _bdWhammyCard.gameObject.SetActive(hasWhammy);
            if (hasWhammy)
            {
                _bdWhammyAxisLbl.text = $"Bound Control: {FormatBindingDisplay(activeSet, ActionStrings.GUITAR_WHAMMY)}";
                _bdWhammyFillRt.anchorMax = new Vector2(0f, 1f);
                _bdWhammyPctTxt.text = "0%";
            }

            bool hasTilt = activeSet != null &&
                           activeSet.Bindings.Any(kvp =>
                               kvp.Key.IndexOf("Tilt", StringComparison.OrdinalIgnoreCase) >= 0 &&
                               kvp.Value is ReusableAxisBinding ab &&
                               ab.Bindings.Count > 0);
            _bdTiltCard.gameObject.SetActive(hasTilt);
            if (hasTilt)
            {
                _bdTiltFillRt.anchorMax = new Vector2(0f, 1f);
                _bdTiltDegTxt.text = "0 deg";
            }
        }

        // =========================================================================
        // REAL BINDINGS HELPERS (COPY-ON-WRITE, CAPTURE, CLEAR, RESET)
        // =========================================================================

        private static ReusableBindingSet? GetActiveBindingSet(YargProfile prof, InputDevice dev, GameMode mode)
        {
            var family = LayoutHelper.InputDeviceToControllerFamily(dev);
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (devInfo != null)
            {
                var current = mode == GameMode.Menu
                    ? devInfo.GetActiveMenuBindingsForController(dev)
                    : devInfo.GetSelectedGameplayBindingsForController(dev);
                if (current != null) return current;

                var preferred = devInfo.AllPreferredBindingSets
                    .FirstOrDefault(s => s != null && s.Mode == mode && s.ControllerFamily == family);
                if (preferred != null) return preferred;
            }

            return BindingsContainer.GetBindingSetsForControllerInMode(family, mode).FirstOrDefault();
        }

        private static ReusableBindingSet? GetOrEnsureWritableBindingSet(
            YargProfile prof,
            InputDevice dev,
            GameMode mode,
            out PlayerDeviceInfo? devInfo)
        {
            devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (devInfo == null) return null;

            var set = mode == GameMode.Menu
                ? devInfo.GetActiveMenuBindingsForController(dev)
                : devInfo.GetSelectedGameplayBindingsForController(dev);

            if (set == null)
            {
                var family = LayoutHelper.InputDeviceToControllerFamily(dev);
                set = BindingsContainer.GetBindingSetsForControllerInMode(family, mode).FirstOrDefault()
                      ?? ReusableBindingSetTemplates.MakeBlankBindingSet(mode, family);
            }

            if (set.IsHardcoded)
            {
                var copy = new ReusableBindingSet(set);
                BindingsContainer.AddBindingSet(copy);
                if (mode == GameMode.Menu)
                {
                    devInfo.SetMenuBindingsForController(dev, copy);
                    devInfo.SetActiveMenuBindingsForController(dev, copy);
                }
                else
                {
                    devInfo.SetGameplayBindingsForController(dev, copy);
                }
                set = copy;
            }

            return set;
        }

        private static void ApplyCapturedControlToBindingSet(
            ReusableBindingSet set,
            InputDevice dev,
            string key,
            InputActionInfo info,
            string controlPath,
            string displayName)
        {
            var family = LayoutHelper.InputDeviceToControllerFamily(dev);
            string layout = LayoutHelper.ControllerFamilyToLayoutString(family);

            if (!set.Bindings.TryGetValue(key, out var existing))
            {
                existing = info.Type switch
                {
                    BindingType.Axis => new ReusableAxisBinding(info),
                    BindingType.Integer => new ReusableIntegerBinding(info),
                    _ => new ReusableButtonBinding(info),
                };
                set.AddBinding(key, existing);
            }

            if (existing is ReusableButtonBinding bb)
            {
                bb.ClearBindings();
                var cfg = new ReusableSingleButtonBindingConfig(family, controlPath)
                {
                    DisplayName = displayName,
                };
                bb.AddBinding(new ReusableSingleButtonBinding(cfg));
            }
            else if (existing is ReusableAxisBinding ab)
            {
                ab.ClearBindings();
                var cfg = new ReusableSingleAxisBindingConfig(family, controlPath)
                {
                    DisplayName = displayName,
                };
                ab.AddBinding(new ReusableSingleAxisBinding(cfg));
            }
            else if (existing is ReusableIntegerBinding ib)
            {
                ib.ClearBindings();
                ib.AddBinding(new ReusableSingleIntegerBinding(controlPath, displayName, layout));
            }
        }

        private static void FinalizeBindingSetMutation(
            YargProfile prof,
            InputDevice dev,
            PlayerDeviceInfo devInfo,
            ReusableBindingSet set,
            GameMode mode)
        {
            if (mode == GameMode.Menu)
            {
                devInfo.SetMenuBindingsForController(dev, set);
                devInfo.SetActiveMenuBindingsForController(dev, set);
            }
            else
            {
                devInfo.SetGameplayBindingsForController(dev, set);
            }

            BindingsContainer.SaveBindings();

            var player = PlayerContainer.GetPlayerFromProfile(prof);
            if (player != null)
            {
                player.EnableInputs();
                if (mode == GameMode.Menu) devInfo.ActivateMenuBindings();
                else devInfo.ActivateGameplayBindings();
            }
        }

        private void ClearBindingForAction(YargProfile prof, InputDevice dev, string actionKey, bool silent)
        {
            var mode = EffectiveBindingsMode;
            var set = GetOrEnsureWritableBindingSet(prof, dev, mode, out var devInfo);
            if (set == null || devInfo == null) return;

            if (set.Bindings.TryGetValue(actionKey, out var existing))
            {
                if (existing is ReusableButtonBinding bb) bb.ClearBindings();
                else if (existing is ReusableAxisBinding ab) ab.ClearBindings();
                else if (existing is ReusableIntegerBinding ib) ib.ClearBindings();
            }

            FinalizeBindingSetMutation(prof, dev, devInfo, set, mode);
            if (!silent)
            {
                ToastManager.ToastInformation($"Cleared binding for {actionKey}");
            }
        }

        private void ResetBindingsToDefaults()
        {
            var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
            var dev = GetSelectedDevice();
            if (prof == null || dev == null)
            {
                ToastManager.ToastWarning("Select a connected device first.");
                return;
            }
            CancelBindingListen();
            ResetBindingsForDevice(prof, dev, silent: false);
            BindBindingsStage();
        }

        private void ResetBindingsForDevice(YargProfile prof, InputDevice dev, bool silent)
        {
            var mode = EffectiveBindingsMode;
            var family = LayoutHelper.InputDeviceToControllerFamily(dev);
            var defaultSet = BindingsContainer.GetBindingSetsForControllerInMode(family, mode)
                .FirstOrDefault(s => s.IsHardcoded);
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (defaultSet == null || devInfo == null)
            {
                if (!silent) ToastManager.ToastWarning($"No built-in defaults found for {dev.displayName} in {mode}.");
                return;
            }

            FinalizeBindingSetMutation(prof, dev, devInfo, defaultSet, mode);
            if (!silent)
            {
                ToastManager.ToastSuccess($"Restored default {mode} bindings for {dev.displayName}");
            }
        }

        private void StartListeningForAuxAction(string actionKey)
        {
            bool wantsMenu = actionKey == ActionStrings.MENU_START;
            if (_bindingsMenuMode != wantsMenu)
            {
                _bindingsMenuMode = wantsMenu;
                BindBindingsStage();
            }
            int idx = _bindingRows.FindIndex(r => string.Equals(r.Key, actionKey, StringComparison.Ordinal));
            if (idx >= 0)
            {
                _focusedBindingIdx = idx;
                StartListeningAtFocused();
            }
        }

        private void StartListeningAtFocused()
        {
            if (_bindingRows.Count == 0) return;
            _focusedBindingIdx = Mathf.Clamp(_focusedBindingIdx, 0, _bindingRows.Count - 1);
            var target = _bindingRows[_focusedBindingIdx];
            var dev = GetSelectedDevice();
            if (dev == null)
            {
                ToastManager.ToastWarning("Select a connected controller to bind.");
                return;
            }

            CancelBindingListen();
            _listeningBindingKey = target.Key;
            BindBindingsStage();

            if (InputControlBindingHelper.Instance != null)
            {
                _listenCts = new CancellationTokenSource();
                ListenForControlAsync(dev, target, EffectiveBindingsMode, _listenCts.Token).Forget();
            }
        }

        private async UniTaskVoid ListenForControlAsync(
            InputDevice dev,
            BindingRowEntry target,
            GameMode mode,
            CancellationToken token)
        {
            try
            {
                var controls = await InputControlBindingHelper.Instance.GetControl(dev, token, target.ActionInfo.Type);
                if (!token.IsCancellationRequested && controls != null && controls.Count > 0)
                {
                    var ctrl = controls[0];
                    var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
                    if (prof != null)
                    {
                        var set = GetOrEnsureWritableBindingSet(prof, dev, mode, out var devInfo);
                        if (set != null && devInfo != null)
                        {
                            string path = BindingSetHelper.TrimControllerName(ctrl, dev);
                            string disp = !string.IsNullOrWhiteSpace(ctrl.displayName) ? ctrl.displayName : path;
                            ApplyCapturedControlToBindingSet(set, dev, target.Key, target.ActionInfo, path, disp);
                            FinalizeBindingSetMutation(prof, dev, devInfo, set, mode);
                            ToastManager.ToastSuccess($"Mapped {target.Label} -> {disp}");
                        }
                    }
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

        private void ToggleSelectedDeviceBinding()
        {
            var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
            var dev = GetSelectedDevice();
            if (prof == null || dev == null) return;
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (devInfo != null && devInfo.ContainsController(dev))
            {
                UnbindControllerFromProfile(prof, dev);
            }
            else
            {
                BindControllerToProfile(prof, dev);
            }
            RefreshBindingsRemapper();
        }

        private static string FormatBindingDisplay(ReusableBindingSet? set, string key)
        {
            if (set == null || !set.Bindings.TryGetValue(key, out var b))
                return "Unbound";

            if (b is ReusableButtonBinding bb && bb.Bindings.Count > 0)
                return string.Join(" / ", bb.Bindings.Select(s => string.IsNullOrWhiteSpace(s.DisplayName) ? s.ControlPath : s.DisplayName));
            if (b is ReusableAxisBinding ab && ab.Bindings.Count > 0)
                return string.Join(" / ", ab.Bindings.Select(s => string.IsNullOrWhiteSpace(s.DisplayName) ? s.ControlPath : s.DisplayName));
            if (b is ReusableIntegerBinding ib && ib.Bindings.Count > 0)
                return string.Join(" / ", ib.Bindings.Select(s => string.IsNullOrWhiteSpace(s.DisplayName) ? s.ControlPath : s.DisplayName));

            return "Unbound";
        }

        private static string ResolveLocalizedActionLabel(string locKey, string fallbackKey)
        {
            try
            {
                string localized = Localize.Key("Bindings", locKey);
                if (!string.IsNullOrWhiteSpace(localized) && !string.Equals(localized, locKey, StringComparison.Ordinal))
                    return localized;
            }
            catch { }

            int dot = fallbackKey.IndexOf('.');
            return dot >= 0 && dot + 1 < fallbackKey.Length ? fallbackKey[(dot + 1)..] : fallbackKey;
        }

        private static (string Glyph, Color Fill, Color Ink, bool IsPill) ResolveGlyphStyleForAction(string key) => key switch
        {
            ActionStrings.FIVE_FRET_GREEN or ActionStrings.MENU_GREEN or ActionStrings.FIVE_FRET_SOLO_GREEN or ActionStrings.KEYS_FIVE_LANE_GREEN
                => ("G", MaterialTokens.FretGreenFill, MaterialTokens.FretGreenInk, false),
            ActionStrings.FIVE_FRET_RED or ActionStrings.MENU_RED or ActionStrings.FIVE_FRET_SOLO_RED or ActionStrings.KEYS_FIVE_LANE_RED
                => ("R", MaterialTokens.FretRedFill, MaterialTokens.FretRedInk, false),
            ActionStrings.FIVE_FRET_YELLOW or ActionStrings.MENU_YELLOW or ActionStrings.FIVE_FRET_SOLO_YELLOW or ActionStrings.KEYS_FIVE_LANE_YELLOW
                => ("Y", MaterialTokens.FretYellowFill, MaterialTokens.FretYellowInk, false),
            ActionStrings.FIVE_FRET_BLUE or ActionStrings.MENU_BLUE or ActionStrings.FIVE_FRET_SOLO_BLUE or ActionStrings.KEYS_FIVE_LANE_BLUE
                => ("B", MaterialTokens.FretBlueFill, MaterialTokens.FretBlueInk, false),
            ActionStrings.FIVE_FRET_ORANGE or ActionStrings.MENU_ORANGE or ActionStrings.FIVE_FRET_SOLO_ORANGE or ActionStrings.KEYS_FIVE_LANE_ORANGE
                => ("O", MaterialTokens.FretOrangeFill, MaterialTokens.FretOrangeInk, false),
            ActionStrings.GUITAR_STRUM_UP => ("Up", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, true),
            ActionStrings.GUITAR_STRUM_DOWN => ("Down", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, true),
            ActionStrings.GUITAR_WHAMMY => ("Axis", MaterialTokens.PrimaryContainer, MaterialTokens.Primary, true),
            ActionStrings.GUITAR_STAR_POWER or ActionStrings.VOCAL_STAR_POWER or ActionStrings.KEYS_STAR_POWER
                => ("SP", MaterialTokens.TertiaryContainer, MaterialTokens.StageSage, true),
            ActionStrings.MENU_START => ("Start", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, true),
            ActionStrings.MENU_SELECT => ("Sel", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, true),
            _ => ("Key", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurfaceVariant, true),
        };

        // =========================================================================
        // PROFILE & DEVICE ACTIONS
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
            var unconfigured = InstrumentRigService.GetUnconfiguredDetectedDevices();
            if (unconfigured.Count > 0 && DialogManager.Instance != null && !DialogManager.Instance.IsDialogShowing)
            {
                var dlg = DialogManager.Instance.ShowList("Add Instrument Rig");
                foreach (var dev in unconfigured)
                {
                    var captured = dev;
                    dlg.AddListButton($"Set Up: {captured.DisplayName} ({captured.Detail})", () =>
                    {
                        DialogManager.Instance?.ClearDialog();
                        var created = InstrumentRigService.CreateAndLinkRig(
                            captured.DisplayName,
                            captured.SuggestedGameMode,
                            accountId: null,
                            device: captured.Controller,
                            realGuitarInput: captured.RealGuitarInputValue,
                            seatImmediately: false);
                        if (captured.Microphone.HasValue)
                        {
                            BindingsContainer.GetDeviceInfoForProfile(created)?.RememberMicrophone(captured.Microphone.Value);
                            BindingsContainer.SaveBindings();
                        }
                        _activeEditProfile = created;
                        _subView = ProfileSubView.Editor;
                        ToastManager.ToastSuccess($"Added Instrument '{captured.DisplayName}'");
                        if (isActiveAndEnabled) RefreshScreen();
                    });
                }
                dlg.AddListButton("Create Blank 5-Fret Guitar Rig", () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    var blank = InstrumentRigService.CreateAndLinkRig(
                        PlayerContainer.GetUniqueProfileName("5-Fret Rig"),
                        GameMode.FiveFretGuitar,
                        accountId: null,
                        seatImmediately: false);
                    _activeEditProfile = blank;
                    _subView = ProfileSubView.Editor;
                    if (isActiveAndEnabled) RefreshScreen();
                });
                return;
            }

            var prof = InstrumentRigService.CreateAndLinkRig(
                PlayerContainer.GetUniqueProfileName("5-Fret Rig"),
                GameMode.FiveFretGuitar,
                accountId: null,
                seatImmediately: false);
            _activeEditProfile = prof;
            _subView = ProfileSubView.Editor;
            ToastManager.ToastSuccess($"Added Instrument '{prof.Name}'");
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
            if (prof == null) return;
            _renameTitleTxt.text = $"Rename '{prof.Name}'";
            _renameErrorTxt.text = string.Empty;
            _renameInputField.SetTextWithoutNotify(prof.Name);
            _renameModalRoot.gameObject.SetActive(true);
            _renameModalRoot.SetAsLastSibling();
            _renameModalOpen = true;
            _renameInputField.Select();
            _renameInputField.ActivateInputField();
            _renameInputField.caretPosition = prof.Name.Length;
        }

        private bool SubmitRenameModal()
        {
            var prof = _activeEditProfile;
            if (prof == null)
            {
                CloseRenameModal();
                return false;
            }

            string trimmed = (_renameInputField.text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                _renameErrorTxt.text = "Profile name cannot be empty.";
                _renameInputField.ActivateInputField();
                return false;
            }

            prof.Name = trimmed;
            var rigRec = AccountContainer.GetInstrumentRig(prof.Id);
            if (rigRec != null)
            {
                rigRec.RigName = trimmed;
                AccountContainer.UpsertInstrumentRig(rigRec);
            }
            ScoreContainer.RecordPlayerInfo(prof.Id, prof.Name);
            PlayerContainer.SaveProfiles();
            CloseRenameModal();
            ToastManager.ToastSuccess($"Renamed instrument to '{trimmed}'");
            RefreshScreen();
            return true;
        }

        private void CloseRenameModal()
        {
            _renameModalOpen = false;
            if (_renameModalRoot != null)
            {
                _renameModalRoot.gameObject.SetActive(false);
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

        private void StepInputCalibration()
        {
            var prof = _activeEditProfile;
            if (prof == null) return;
            long[] steps = { -25, -15, -10, -5, 0, 5, 10, 15, 25 };
            int idx = Array.IndexOf(steps, prof.InputCalibrationMilliseconds);
            prof.InputCalibrationMilliseconds = idx < 0 ? 0 : steps[(idx + 1) % steps.Length];
            PlayerContainer.SaveProfiles();
            ToastManager.ToastInformation($"Input Calibration -> {prof.InputCalibrationMilliseconds:+#;-#;0} ms");
            RefreshProfileEditor();
        }

        private void ToggleProfileBool(int kind)
        {
            var prof = _activeEditProfile;
            if (prof == null) return;
            if (kind == 0) prof.LeftyFlip = !prof.LeftyFlip;
            else prof.IsBot = !prof.IsBot;
            if (kind == 0) AccountContainer.CaptureRigFeelToActivePlayer(prof);
            PlayerContainer.SaveProfiles();
            RefreshProfileEditor();
        }

        private void OnNoteSpeedSliderChanged(float val)
        {
            if (_suppressSlider) return;
            var prof = FocusedProfile;
            if (prof == null) return;
            prof.NoteSpeed = Mathf.Clamp(Mathf.Round(val * 4f) * 0.25f, 1f, 15f);
            AccountContainer.CaptureRigFeelToActivePlayer(prof);
            PlayerContainer.SaveProfiles();
            if (_noteSpeedValTxt != null) _noteSpeedValTxt.text = $"{prof.NoteSpeed:0.##}";
            if (_edSpeedValTxt != null) _edSpeedValTxt.text = $"{prof.NoteSpeed:0.##}";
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
            AccountContainer.UpdateRigLastAccount(prof.Id, next.Id);
            AccountContainer.ProjectActivePlayerOntoProfile(prof);
            PlayerContainer.SaveProfiles();
            ToastManager.ToastSuccess($"Default Player -> {next.DisplayName}");
            RefreshScreen();
        }

        private void OnDevicePrimaryActionClick()
        {
            var prof = _activeEditProfile;
            if (prof == null) return;
            if (prof.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                var boundMic = BindingsContainer.GetDeviceInfoForProfile(prof)?.Microphones.FirstOrDefault();
                if (boundMic != null)
                {
                    UnbindMicFromProfile(prof, boundMic.DisplayName);
                }
                else
                {
                    OpenQuickVocalMicPicker();
                }
            }
            else if (prof.GameMode == GameMode.ProGuitar)
            {
                OpenSoundRealGuitarSettings();
            }
            else
            {
                OpenControllerPicker();
            }
        }

        private void OpenInstrumentDevicePicker()
        {
            var prof = FocusedProfile;
            if (prof == null) return;
            if (prof.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                OpenQuickVocalMicPicker();
            }
            else if (prof.GameMode == GameMode.ProGuitar)
            {
                OpenRealGuitarInputPicker();
            }
            else
            {
                OpenControllerPicker();
            }
        }

        private void OpenControllerPicker()
        {
            var prof = FocusedProfile;
            if (prof == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;

            var detected = InputSystem.devices
                .Where(d => d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d))
                .ToList();
            if (detected.Count == 0)
            {
                ToastManager.ToastWarning("No controllers detected. Connect a guitar, drum kit, gamepad, or keyboard.");
                return;
            }

            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            var dialog = DialogManager.Instance.ShowList($"Bind Controller - {prof.Name}");
            foreach (var dev in detected)
            {
                var captured = dev;
                bool isBound = devInfo != null && devInfo.ContainsController(captured);
                var otherOwner = PlayerContainer.GetControllerUser(captured);
                string ownerNote = isBound
                    ? " [Bound]"
                    : (otherOwner != null && otherOwner.Profile != prof ? $" [In use by {otherOwner.Profile.Name}]" : string.Empty);

                dialog.AddListButton($"{captured.displayName}{ownerNote}", () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    if (isBound) UnbindControllerFromProfile(prof, captured);
                    else BindControllerToProfile(prof, captured);
                    if (isActiveAndEnabled) RefreshScreen();
                });
            }
        }

        private void BindControllerToProfile(YargProfile prof, InputDevice dev, bool silent = false)
        {
            var existingOwner = PlayerContainer.GetControllerUser(dev);
            if (existingOwner != null && existingOwner.Profile != prof)
            {
                existingOwner.DeviceInfo.RemoveController(dev);
            }

            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (devInfo == null) return;
            devInfo.AddController(dev);
            BindingsContainer.SaveBindings();

            var player = PlayerContainer.GetPlayerFromProfile(prof);
            if (player != null)
            {
                player.EnableInputs();
                devInfo.ActivateGameplayBindings();
                devInfo.ActivateMenuBindings();
            }

            if (!silent) ToastManager.ToastSuccess($"Bound '{dev.displayName}' -> {prof.Name}");
        }

        private void UnbindControllerFromProfile(YargProfile prof, InputDevice dev, bool silent = false)
        {
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (devInfo == null) return;
            devInfo.RemoveController(dev);
            BindingsContainer.SaveBindings();
            if (!silent) ToastManager.ToastInformation($"Unbound '{dev.displayName}' from {prof.Name}");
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

        private void UnbindMicFromProfile(YargProfile prof, string displayName)
        {
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (devInfo == null) return;
            var mic = devInfo.Microphones.FirstOrDefault(m => string.Equals(m.DisplayName, displayName, StringComparison.OrdinalIgnoreCase));
            if (mic != null)
            {
                devInfo.RemoveMicrophone(mic);
                BindingsContainer.SaveBindings();
                ToastManager.ToastInformation($"Unbound microphone '{displayName}'");
            }
            RefreshScreen();
        }

        private void OpenRealGuitarInputPicker()
        {
            var settings = SettingsManager.Settings;
            if (settings == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;

            var inputs = RealGuitarInputs.List();
            if (inputs.Count == 0)
            {
                inputs.Add(RealGuitarInputs.AUTO);
            }

            var dialog = DialogManager.Instance.ShowList("Real Guitar Audio Input");
            foreach (var val in inputs)
            {
                string captured = val;
                bool active = string.Equals(settings.RealGuitarInput.Value, captured, StringComparison.Ordinal);
                string label = RealGuitarInputs.DisplayName(captured) + (active ? " [Active]" : string.Empty);
                dialog.AddListButton(label, () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    settings.RealGuitarInput.Value = captured;
                    SettingsManager.SaveSettings();
                    var focusedRig = FocusedProfile;
                    if (focusedRig != null && focusedRig.GameMode == GameMode.ProGuitar)
                    {
                        var rigRec = AccountContainer.GetInstrumentRig(focusedRig.Id);
                        if (rigRec != null)
                        {
                            rigRec.RealGuitarInputValue = captured;
                            AccountContainer.UpsertInstrumentRig(rigRec);
                        }
                    }
                    InstrumentRigService.RefreshRealGuitarPresenceCache(force: true);
                    ToastManager.ToastSuccess($"Real Guitar Input -> {RealGuitarInputs.DisplayName(captured)}");
                    if (isActiveAndEnabled) RefreshScreen();
                });
            }
        }

        private void CycleRealGuitarMonitorTone()
        {
            var settings = SettingsManager.Settings;
            if (settings == null) return;
            var tones = new[] { RealGuitarMonitorTone.Dry, RealGuitarMonitorTone.CleanAmp, RealGuitarMonitorTone.Crunch, RealGuitarMonitorTone.Acoustic };
            int idx = Array.IndexOf(tones, settings.RealGuitarMonitorTone.Value);
            var next = tones[(idx + 1) % tones.Length];
            settings.RealGuitarMonitorTone.Value = next;
            SettingsManager.SaveSettings();
            ToastManager.ToastSuccess($"Real Guitar Tone -> {next}");
            RefreshScreen();
        }

        private void OpenSoundRealGuitarSettings()
        {
            if (SettingsMenu.Instance == null) return;
            SettingsMenu.Instance.gameObject.SetActive(true);
            SettingsMenu.Instance.SelectTabByName("Sound");
        }

        protected override void OnNavigateVertical(int delta)
        {
            if (_renameModalOpen) return;
            if (_subView == ProfileSubView.Overview) _profileSpine.MoveFocus(delta);
            else if (_subView == ProfileSubView.Bindings) _bdDeviceSpine.MoveFocus(delta);
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (_renameModalOpen) return;
            var prof = FocusedProfile;
            if (prof == null || delta == 0) return;
            prof.NoteSpeed = Mathf.Clamp(Mathf.Round((prof.NoteSpeed + delta * 0.25f) * 4f) * 0.25f, 1f, 15f);
            PlayerContainer.SaveProfiles();
            RefreshScreen();
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            if (_renameModalOpen) return true;
            MaterialLayout.ResetHoverGuardForNewScreen();
            if (_subView == ProfileSubView.Bindings && _bdRowsScroll != null)
            {
                MaterialLayout.StepScrollRect(_bdRowsScroll, direction);
                return true;
            }
            OnNavigateVertical(direction);
            return true;
        }

        protected override void OnFretGreen()
        {
            if (_renameModalOpen) return;
            if (_subView == ProfileSubView.Overview) OpenProfileEditor();
            else if (_subView == ProfileSubView.Editor) PromptRenameProfile();
            else if (_subView == ProfileSubView.Bindings) StartListeningAtFocused();
        }

        protected override void OnFretRed()
        {
            if (_renameModalOpen)
            {
                CloseRenameModal();
                return;
            }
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
            if (_renameModalOpen) return;
            if (_subView == ProfileSubView.Bindings) ResetBindingsToDefaults();
            else CycleLinkedAccount();
        }

        protected override void OnFretBlue()
        {
            if (_renameModalOpen) return;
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
                    InstrumentRigService.SeatRig(prof);
                    ToastManager.ToastSuccess($"Seated {prof.Name} into Couch Lineup");
                }
                RefreshScreen();
            }
        }

        protected override void OnFretOrange()
        {
            if (_renameModalOpen) return;
            if (_subView == ProfileSubView.Overview) CreateNewProfileAndEdit();
            else if (_subView == ProfileSubView.Editor) OpenInstrumentDevicePicker();
            else if (_subView == ProfileSubView.Bindings)
            {
                _bindingsMenuMode = !_bindingsMenuMode;
                BindBindingsStage();
            }
        }

        // =========================================================================
        // SMALL LAYOUT HELPERS
        // =========================================================================

        private static void SetIconGlyph(Image? iconImg, string glyphName)
        {
            if (iconImg == null) return;
            var spr = V3AssetCache.GetIconSprite(glyphName);
            if (spr != null) iconImg.sprite = spr;
        }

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

        private void AddHealthChip(string text, Color bg, Color fg, Action onClick)
        {
            var chip = MaterialLayout.CreateSdfSurface(_inputHealthRow, "HealthChip", bg, radius: 10f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(chip, width: 48f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(chip, padding: new RectOffset(8, 8, 0, 0), align: TextAnchor.MiddleCenter);
            var t = MaterialLayout.CreateText(chip, text, 12.5f, fg, FontWeight.Bold, TextAlignmentOptions.Center);
            MaterialLayout.SetLayout(t, flexW: 1f, flexH: 0f, height: 18f);
            MaterialLayout.MakeInteractive(chip, onClick);
        }

        private void AddEdDeviceChip(string name, string badge, bool active, Action onClick)
        {
            var chip = MaterialLayout.CreateSdfSurface(
                _edHardwareChipsHost,
                $"DevChip_{name}",
                active ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainer,
                radius: 14f,
                borderColor: active ? MaterialTokens.StageSage : null,
                borderThickness: active ? 1.2f : 0f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(chip, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(chip, spacing: 8f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);
            var nt = MaterialLayout.CreateText(chip, name, 12.5f, active ? MaterialTokens.StageSage : MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(nt, height: 18f, flexW: 1f, flexH: 0f);
            var bt = MaterialLayout.CreateText(chip, badge, 12f, active ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceMuted, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(bt, height: 18f);
            MaterialLayout.MakeInteractive(chip, onClick);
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

        private static (RectTransform Tile, TextMeshProUGUI Val) MountAuxControlTile(RectTransform parent, string icon, string label, string val, Action onClick)
        {
            var tile = MaterialLayout.CreateSdfSurface(parent, $"Aux_{label}", MaterialTokens.SurfaceContainer, radius: 22f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(tile, height: 64f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tile, spacing: 12f, padding: new RectOffset(20, 16, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(tile, icon, 20f, MaterialTokens.Primary);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(tile, label, 15.5f, MaterialTokens.OnSurface, FontWeight.Bold), height: 22f, flexW: 1f, flexH: 0f);
            var pill = MaterialLayout.CreateSdfPill(tile, "ValPill", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(pill, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(pill, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var vt = MaterialLayout.CreateText(pill, val, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(vt, height: 18f);
            MaterialLayout.MakeInteractive(tile, onClick);
            return (tile, vt);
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
