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
    /// FretShift AAA UI v3 Hardware-Only Instruments &amp; Audio Suite implementing all 3 screens in one SPA overlay
    /// backed 100% by real YARG rig, device, audio, microphone, and reusable binding APIs:
    /// - V3-10 · Configured Instruments Overview (Hardware Only)
    /// - V3-10B · Instrument Editor (instrument-aware device pickers, calibration, Capo policy, RigName rename/remove)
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

        private static readonly (GameMode Mode, Instrument DefaultInst, string Label, string Icon)[] InstrumentChoices =
        {
            (GameMode.ProGuitar, Instrument.ProGuitar_22Fret, "Real Guitar 22", "music_note"),
            (GameMode.FiveFretGuitar, Instrument.FiveFretGuitar, "5-Fret Guitar / Bass", "album"),
            (GameMode.FourLaneDrums, Instrument.ProDrums, "Pro Drums", "sports_esports"),
            (GameMode.Vocals, Instrument.PartyVocals, "Vocals & Harmonies", "mic"),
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
        private RectTransform _hwCapoRow = null!;
        private RectTransform _quickBindBtn = null!;
        private TextMeshProUGUI _quickBindBtnTxt = null!;
        private RectTransform _inputHealthRow = null!;
        private TextMeshProUGUI _ctrlDeviceVal = null!;
        private TextMeshProUGUI _ctrlCalibVal = null!;
        private TextMeshProUGUI _ctrlBotVal = null!;
        private FretActionButton _editBindingsBtn = null!;
        private FretActionButton _renameOverviewBtn = null!;
        private FretActionButton _removeOverviewBtn = null!;
        private FretActionButton _seatToggleBtn = null!;

        // V3-10B Instrument Editor Widgets
        private TextMeshProUGUI _edAvatarTxt = null!;
        private TextMeshProUGUI _edNameTxt = null!;
        private TextMeshProUGUI _edTypeSubTxt = null!;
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
        private RectTransform _edMeterGateTickRt = null!;
        private TextMeshProUGUI _edMeterRightLbl = null!;
        private TextMeshProUGUI _edCalCardTitleTxt = null!;
        private TextMeshProUGUI _edCalibVal = null!;
        private TextMeshProUGUI _edCapoPolicyVal = null!;
        private RectTransform _edCapoPolicyRow = null!;
        private RectTransform _edBleedGuardRow = null!;
        private TextMeshProUGUI _edBleedGuardVal = null!;
        private RectTransform _edBotSwitchHost = null!;
        private TextMeshProUGUI _edEligibilityTxt = null!;
        private TextMeshProUGUI _edDeviceSummaryTxt = null!;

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

        public bool QaIsVocalRangeCardVisible() => false;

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
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                _micPollTimer += Time.unscaledDeltaTime;
                if (_micPollTimer >= 0.06f)
                {
                    _micPollTimer = 0f;
                    if (boundMic is BassMicDevice bassMic)
                    {
                        float peak = bassMic.TakePeakDisplayDbfs();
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

                var (hasCustomGate, customGateDbfs) = AccountContainer.GetRigMicGate(prof.Id);
                float globalSens = SettingsManager.Settings?.MicrophoneSensitivity?.Value ?? 2f;
                float gateDbfs = DualVocalsRules.ResolveEffectiveGateDbfs(hasCustomGate, customGateDbfs, globalSens);
                float gateNorm = DualVocalsRules.MeterNormalizedFraction(gateDbfs);
                if (_edMeterGateTickRt != null)
                {
                    _edMeterGateTickRt.gameObject.SetActive(true);
                    _edMeterGateTickRt.anchorMin = new Vector2(gateNorm, -0.35f);
                    _edMeterGateTickRt.anchorMax = new Vector2(gateNorm, 1.35f);
                }

                float clampedDb = Mathf.Clamp(_micPeakDbHold, -60f, 0f);
                float frac = DualVocalsRules.MeterNormalizedFraction(clampedDb);
                _edMeterFillRt.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
                _edMeterTxt.text = clampedDb <= -59f
                    ? $"Mic Level: Silent (Gate {gateDbfs:0} dB)"
                    : $"Mic Level: {Mathf.RoundToInt(clampedDb)} dBFS";
                _edMeterTxt.color = clampedDb > -6f
                    ? MaterialTokens.ErrorWarmCrimson
                    : clampedDb >= gateDbfs
                        ? MaterialTokens.StageSage
                        : MaterialTokens.OnSurfaceVariant;
                _edMeterRightLbl.text = clampedDb > -6f ? "Hot" : clampedDb >= gateDbfs ? "Gate Open" : $"Gate {gateDbfs:0} dB";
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
            MaterialLayout.AddVLayout(root, spacing: 14f, padding: new RectOffset(68, 68, 6, 18), expandWidth: true, expandHeight: false);

            MountHardwareOnlyBanner(root);

            var split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 540f,
                Gap = 36f,
                Padding = new RectOffset(0, 0, 0, 0),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(38, 38, 30, 30),
                StageSpacing = 18f,
                StageRadius = 36,
            });
            split.Mount(root);

            var leftCol = MaterialLayout.CreateChild(split.LeftSlot, "LeftListCol");
            MaterialLayout.SetLayout(leftCol, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftCol, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _listKickerTxt = MaterialLayout.CreateText(leftCol, "Configured Instruments", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, uppercase: true, allowOverflow: true);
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

            _detailTitle = MaterialLayout.CreateDisplayText(titleCol, "Instrument", 38f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_detailTitle, height: MaterialLayout.SafeLineHeight(38f), flexW: 1f, flexH: 0f);

            _detailSub = MaterialLayout.CreateText(titleCol, string.Empty, 16f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_detailSub, height: 24f, flexW: 1f, flexH: 0f);

            _hardwareStatusPill = new BadgePill(fontSize: 14.5f, padX: 18, padY: 9, radius: MaterialTokens.RadiusFullPill, weight: FontWeight.Bold);
            _hardwareStatusPill.Mount(headRow);

            var cardsRow = MaterialLayout.CreateChild(stageRoot, "TwoCardsRow");
            MaterialLayout.SetLayout(cardsRow, height: 236f, flexW: 1f, flexH: 0f);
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

            _hwModeVal = MountKeyValueRow(hwCard, "Instrument Type");
            _hwAudioVal = MountKeyValueRow(hwCard, "Audio & Input");
            (_hwCapoRow, _hwCapoVal) = MountKeyValueRowWithRoot(hwCard, "Default Capo Policy", MaterialTokens.Primary);

            _inputHealthRow = MaterialLayout.CreateChild(hwCard, "HealthChips");
            MaterialLayout.SetLayout(_inputHealthRow, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_inputHealthRow, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            var ctrlCard = MaterialLayout.CreateSdfSurface(cardsRow, "RigSettingsCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(ctrlCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(ctrlCard, spacing: 12f, padding: new RectOffset(24, 24, 20, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var ctrlHead = MaterialLayout.CreateChild(ctrlCard, "CtrlHead");
            MaterialLayout.SetLayout(ctrlHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctrlHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(ctrlHead, "sports_esports", 20f, MaterialTokens.Primary);
            var ctrlTitle = MaterialLayout.CreateText(ctrlHead, "Hardware Settings & Calibration", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(ctrlTitle, height: 22f, flexW: 1f, flexH: 0f);

            _ctrlDeviceVal = MountKeyValueRow(ctrlCard, "Assigned Device");
            _ctrlCalibVal = MountClickablePresetRow(ctrlCard, "Input Calibration", StepInputCalibrationFocused);
            _ctrlBotVal = MountClickablePresetRow(ctrlCard, "Bot Assist (Testing)", ToggleBotAssistFocused);

            MaterialLayout.CreateSpacer(stageRoot, flexH: true);

            var sepInfo = MaterialLayout.CreateSdfSurface(stageRoot, "SeparateNote", MaterialTokens.SurfaceContainer, radius: 20f).rectTransform;
            MaterialLayout.SetLayout(sepInfo, height: 60f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(sepInfo, spacing: 12f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(sepInfo, "info", 20f, MaterialTokens.OnSurfaceVariant);
            var sepTxt = MaterialLayout.CreateText(
                sepInfo,
                "Human preferences (wallets, note speed, vocal range, lefty flip, difficulty) stay on each Player Account in Players & Badges and swap automatically on the Stage Dock or Pre-Song Lobby.",
                13.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                wrap: true);
            MaterialLayout.SetLayout(sepTxt, height: 38f, flexW: 1f, flexH: 0f);

            var ctaBar = MaterialLayout.CreateChild(stageRoot, "CtaBar");
            MaterialLayout.SetLayout(ctaBar, height: 58f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctaBar, spacing: 12f, align: TextAnchor.MiddleLeft);

            _editBindingsBtn = new FretActionButton(height: 58f, fontSize: 18f, padX: 24, expandWidth: true);
            _editBindingsBtn.Mount(ctaBar);
            _editBindingsBtn.Bind(new FretActionButtonProps("Edit Instrument & Bindings", FretButtonVariant.PrimaryCyan, null, OpenProfileEditor, "tune"));

            _renameOverviewBtn = new FretActionButton(height: 58f, fontSize: 15.5f, padX: 20, expandWidth: false);
            _renameOverviewBtn.Mount(ctaBar);
            _renameOverviewBtn.Bind(new FretActionButtonProps("Rename", FretButtonVariant.SecondaryTonal, null, () => { _activeEditProfile = FocusedProfile; PromptRenameProfile(); }, "edit"));

            _seatToggleBtn = new FretActionButton(height: 58f, fontSize: 15.5f, padX: 20, expandWidth: false);
            _seatToggleBtn.Mount(ctaBar);

            _removeOverviewBtn = new FretActionButton(height: 58f, fontSize: 15.5f, padX: 20, expandWidth: false);
            _removeOverviewBtn.Mount(ctaBar);
            _removeOverviewBtn.Bind(new FretActionButtonProps("Remove", FretButtonVariant.DangerCrimson, null, () => { _activeEditProfile = FocusedProfile; ConfirmDeleteActiveProfile(); }, "delete"));
        }

        // =========================================================================
        // BUILD V3-10B INSTRUMENT EDITOR (HARDWARE ONLY)
        // =========================================================================

        private void BuildProfileEditorView(RectTransform root)
        {
            MaterialLayout.AddVLayout(root, spacing: 14f, padding: new RectOffset(68, 68, 6, 18), expandWidth: true, expandHeight: false);

            MountHardwareOnlyBanner(root);

            var bodyRow = MaterialLayout.CreateChild(root, "EditorBodyRow");
            MaterialLayout.SetLayout(bodyRow, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(bodyRow, spacing: 28f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            // LEFT RAIL (440px)
            var left = MaterialLayout.CreateSdfSurface(bodyRow, "EditorLeftRail", MaterialTokens.SurfaceContainerLow, radius: 34f).rectTransform;
            MaterialLayout.SetLayout(left, width: 440f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(left, spacing: 16f, padding: new RectOffset(28, 28, 28, 26), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var idRow = MaterialLayout.CreateChild(left, "IdentityRow");
            MaterialLayout.SetLayout(idRow, height: 74f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(idRow, spacing: 16f, align: TextAnchor.MiddleLeft);

            var av = MaterialLayout.CreateSdfSurface(idRow, "AvatarSq", MaterialTokens.Primary, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(av, width: 72f, height: 72f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
            _edAvatarTxt = MaterialLayout.CreateDisplayText(av, "I", 32f, MaterialTokens.OnPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_edAvatarTxt, flexW: 1f, flexH: 1f);

            var idCol = MaterialLayout.CreateChild(idRow, "IdCol");
            MaterialLayout.SetLayout(idCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(idCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            _edNameTxt = MaterialLayout.CreateDisplayText(idCol, "Instrument", 28f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_edNameTxt, height: 36f, flexW: 1f, flexH: 0f);
            _edTypeSubTxt = MaterialLayout.CreateText(idCol, "Hardware Rig", 14f, MaterialTokens.Primary, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_edTypeSubTxt, height: 20f, flexW: 1f, flexH: 0f);

            var idActs = MaterialLayout.CreateChild(left, "IdActions");
            MaterialLayout.SetLayout(idActs, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(idActs, spacing: 12f, expandWidth: true, expandHeight: true);
            AddCompactTonalBtn(idActs, "Rename", "edit", PromptRenameProfile);
            var delBg = MaterialLayout.CreateSdfPill(idActs, "RemoveBtn", MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.16f), raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(delBg, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(delBg, spacing: 8f, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(delBg, "delete", 17f, MaterialTokens.ErrorWarmCrimson);
            var delTxt = MaterialLayout.CreateText(delBg, "Remove", 14.5f, MaterialTokens.ErrorWarmCrimson, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(delTxt, height: 20f);
            MaterialLayout.MakeInteractive(delBg, ConfirmDeleteActiveProfile);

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

            var crudRow = MaterialLayout.CreateChild(left, "InstrumentCrudRow");
            MaterialLayout.SetLayout(crudRow, height: 44f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(crudRow, spacing: 12f, expandWidth: true, expandHeight: true);
            AddCompactTonalBtn(crudRow, "Duplicate", "content_copy", DuplicateActiveProfile);

            // RIGHT DETAIL PANE (STRICTLY HARDWARE / AUDIO / CALIBRATION)
            var right = MaterialLayout.CreateChild(bodyRow, "EditorRightPane");
            MaterialLayout.SetLayout(right, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(right, spacing: 20f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 1. Instrument-Aware Assigned Input Device Card
            var devCard = MaterialLayout.CreateSdfSurface(right, "AssignedInputCard", MaterialTokens.SurfaceContainerLow, radius: 30f).rectTransform;
            MaterialLayout.SetLayout(devCard, height: 236f, flexW: 1f, flexH: 0f);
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
            MaterialLayout.SetLayout(_edMeterRow, height: 22f, flexW: 1f, flexH: 0f);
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
            _edMeterGateTickRt = MaterialLayout.CreatePanel(_edMeterTrack, "MeterGateTick", MaterialTokens.OnSurface, radius: 0);
            _edMeterGateTickRt.anchorMin = new Vector2(0.28f, -0.35f);
            _edMeterGateTickRt.anchorMax = new Vector2(0.28f, 1.35f);
            _edMeterGateTickRt.pivot = new Vector2(0.5f, 0.5f);
            _edMeterGateTickRt.sizeDelta = new Vector2(2.5f, 0f);
            _edMeterGateTickRt.anchoredPosition = Vector2.zero;
            _edMeterRightLbl = MaterialLayout.CreateText(_edMeterRow, string.Empty, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_edMeterRightLbl, width: 92f, height: 18f);

            // 2. Hardware Calibration, Capo Policy, Bleed Guard & Testing Row
            var botRow = MaterialLayout.CreateChild(right, "EditorBottomRow");
            MaterialLayout.SetLayout(botRow, flexW: 1f, flexH: 1f, minH: 180f);
            MaterialLayout.AddHLayout(botRow, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            var calCard = MaterialLayout.CreateSdfSurface(botRow, "CalibrationCard", MaterialTokens.SurfaceContainerLow, radius: 28f).rectTransform;
            MaterialLayout.SetLayout(calCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(calCard, spacing: 12f, padding: new RectOffset(26, 26, 22, 22), expandWidth: true, expandHeight: false);
            var calHead = MaterialLayout.CreateChild(calCard, "CalHead");
            MaterialLayout.SetLayout(calHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(calHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(calHead, "tune", 20f, MaterialTokens.Primary);
            _edCalCardTitleTxt = MaterialLayout.CreateText(calHead, "Calibration & Real Guitar Audio", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(_edCalCardTitleTxt, height: 22f, flexW: 1f, flexH: 0f);
            _edCalibVal = MountClickablePresetRow(calCard, "Input Calibration", StepInputCalibration);
            (_edCapoPolicyRow, _edCapoPolicyVal) = MountClickablePresetRowWithRoot(calCard, "Default Capo Policy", ToggleRealGuitarCapoPolicy);
            (_edBleedGuardRow, _edBleedGuardVal) = MountClickablePresetRowWithRoot(calCard, "Bleed Guard (Noise Gate)", StepEditorMicBleedGuard);
            _edDeviceSummaryTxt = MaterialLayout.CreateText(calCard, "Click Input Calibration to step between -25 ms and +25 ms.", 13f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(_edDeviceSummaryTxt, height: 36f, flexW: 1f, flexH: 0f);

            var swCard = MaterialLayout.CreateSdfSurface(botRow, "TestingCard", MaterialTokens.SurfaceContainerLow, radius: 28f).rectTransform;
            MaterialLayout.SetLayout(swCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(swCard, spacing: 14f, padding: new RectOffset(26, 26, 22, 22), expandWidth: true, expandHeight: false);
            var swHead = MaterialLayout.CreateChild(swCard, "SwHead");
            MaterialLayout.SetLayout(swHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(swHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(swHead, "verified", 20f, MaterialTokens.StageSage);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(swHead, "Testing & Eligibility", 16f, MaterialTokens.OnSurface, FontWeight.Bold), height: 22f, flexW: 1f, flexH: 0f);
            _edBotSwitchHost = MountEditorSwitchRow(swCard, "Bot Assist (Preview Only)", ToggleBotAssistFocused);
            MaterialLayout.CreateSpacer(swCard, flexH: true);
            _edEligibilityTxt = MaterialLayout.CreateText(swCard, "Tour & Leaderboard Eligible", 13f, MaterialTokens.StageSage, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_edEligibilityTxt, height: 18f);
        }

        private static void MountHardwareOnlyBanner(RectTransform parent)
        {
            var banner = MaterialLayout.CreateSdfSurface(
                parent,
                "HardwareOnlyBanner",
                MaterialTokens.PrimaryContainer,
                radius: 22f,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(banner, height: 68f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(banner, spacing: 14f, padding: new RectOffset(22, 22, 10, 10), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(banner, "hardware", 24f, MaterialTokens.Primary);
            var col = MaterialLayout.CreateChild(banner, "BannerTextCol");
            MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(col, spacing: 2f, expandWidth: true, expandHeight: false);
            MaterialLayout.SetLayout(
                MaterialLayout.CreateText(col, "Hardware Setup Only (Separate From Player Accounts)", 15f, MaterialTokens.OnPrimaryContainer, FontWeight.Heavy),
                height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(
                MaterialLayout.CreateText(col, "Configure physical instruments, audio interfaces, mics, calibration, and button bindings here. Player Accounts (wallets, note speed, vocal range, lefty flip, and who plays each instrument) live in Players & Badges, the Stage Dock, and Pre-Song Lobby.", 12.8f, MaterialTokens.OnSurface, FontWeight.Medium, wrap: true),
                height: 30f, flexW: 1f, flexH: 0f);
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
            _bdBindToggleBtn.Bind(new FretActionButtonProps("Bind Device to Instrument", FretButtonVariant.PrimaryCyan, null, ToggleSelectedDeviceBinding, "link"));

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

        private CanvasGroup? _renameScrimGroup;
        private RectTransform? _renameCardRt;
        private CanvasGroup? _renameCardGroup;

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
            _renameScrimGroup = scrim.gameObject.AddComponent<CanvasGroup>();
            MaterialLayout.MakeInteractive(scrim, CloseRenameModal, tactileFeedback: false);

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
            _renameCardRt = card;
            _renameCardGroup = card.gameObject.AddComponent<CanvasGroup>();
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(620f, 300f);
            card.anchoredPosition = Vector2.zero;
            MaterialLayout.AddVLayout(card, spacing: 18f, padding: new RectOffset(34, 34, 30, 28), expandWidth: true, expandHeight: false);

            _renameTitleTxt = MaterialLayout.CreateDisplayText(card, "Rename Instrument", 28f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_renameTitleTxt, height: 36f, flexW: 1f, flexH: 0f);

            var sub = MaterialLayout.CreateText(card, "Name this physical rig (1 to 32 characters). Press Enter to save or Esc to cancel.", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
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
            phTxt.text = "e.g. Riffmaster Guitar, Studio Mic, Real Guitar...";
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
                bool isVocalRig = DualVocalsRules.IsVocalMode(prof.GameMode);
                int voxOrdinal = isVocalRig && seated ? InstrumentRigService.GetSeatedVocalistOrdinal(prof) : -1;
                string stateLabel = isVocalRig && voxOrdinal >= 0
                    ? MaterialTokens.GetVocalistNeedleBadge(voxOrdinal)
                    : InstrumentRigService.FormatConnectionBadge(rigStatus);
                Color cueCol = rigStatus.ConnectionState switch
                {
                    RigConnectionState.SeatedConnected => isVocalRig && voxOrdinal >= 0 ? MaterialTokens.GetVocalistAccent(voxOrdinal) : MaterialTokens.StageSage,
                    RigConnectionState.SeatedDisconnected => MaterialTokens.ErrorWarmCrimson,
                    RigConnectionState.StandbyConnected => MaterialTokens.Primary,
                    _ => MaterialTokens.OnSurfaceMuted,
                };
                Color cueBg = rigStatus.ConnectionState switch
                {
                    RigConnectionState.SeatedConnected => isVocalRig && voxOrdinal >= 0 ? MaterialTokens.GetVocalistContainer(voxOrdinal) : MaterialTokens.TertiaryContainer,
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
                    Subtitle = $"{FormatInstrumentTypeLabel(prof.GameMode)} {dot} {rigStatus.DeviceDisplayName}",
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
                    new FretHintItem(MaterialTokens.FretYellowFill, "Rename Rig", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Toggle Seat", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Add Instrument", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = "Hardware rigs save to profiles.json & bindings.json · Players stay separate in Players & Badges",
            });
        }

        private void BindOverviewStage()
        {
            var prof = FocusedProfile;
            if (prof == null)
            {
                _detailTitle.text = "No Instruments Configured";
                _detailSub.text = "Press Orange Fret or + Add Instrument to configure your first hardware rig.";
                _hardwareStatusPill.Bind(new BadgePillProps("Standby", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurfaceVariant));
                _renameOverviewBtn.SetVisible(false);
                _removeOverviewBtn.SetVisible(false);
                _seatToggleBtn.SetVisible(false);
                _quickBindBtn.gameObject.SetActive(false);
                _inputHealthRow.DestroyChildren();
                return;
            }

            _renameOverviewBtn.SetVisible(true);
            _removeOverviewBtn.SetVisible(true);
            _seatToggleBtn.SetVisible(true);
            _quickBindBtn.gameObject.SetActive(true);

            string dot = MaterialTokens.MidDot();
            var rigStatus = InstrumentRigService.BuildRigStatus(prof);
            bool seated = rigStatus.IsSeated;
            _detailTitle.text = rigStatus.RigName;
            _detailSub.text = $"{FormatInstrumentTypeLabel(prof.GameMode)} {dot} {rigStatus.DeviceDisplayName}";

            bool isAlert = rigStatus.ConnectionState == RigConnectionState.SeatedDisconnected;
            bool isReady = rigStatus.ConnectionState is RigConnectionState.SeatedConnected or RigConnectionState.StandbyConnected;
            _hardwareStatusPill.Bind(new BadgePillProps(
                InstrumentRigService.FormatConnectionBadge(rigStatus),
                isAlert ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.22f)
                    : isReady ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh,
                isAlert ? MaterialTokens.ErrorWarmCrimson
                    : isReady ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceMuted));

            _hwModeVal.text = FormatInstrumentTypeLabel(prof.GameMode);
            bool isProGuitar = prof.GameMode == GameMode.ProGuitar;
            _hwCapoRow.gameObject.SetActive(isProGuitar);
            if (isProGuitar)
            {
                bool smartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
                _hwCapoVal.text = smartCapo ? "Move Physical Capo" : "Keep Original Capo (Drop Pedal)";
            }

            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            _ctrlDeviceVal.text = rigStatus.DeviceDisplayName;
            _ctrlCalibVal.text = prof.InputCalibrationMilliseconds == 0
                ? "0 ms (Click to Step)"
                : $"{prof.InputCalibrationMilliseconds:+#;-#;0} ms (Click to Step)";
            _ctrlBotVal.text = prof.IsBot ? "On (Unranked Preview)" : "Off";

            _seatToggleBtn.Bind(new FretActionButtonProps(seated ? "Unseat" : "Seat Rig", FretButtonVariant.SecondaryTonal, null, OnFretBlue));

            _inputHealthRow.DestroyChildren();
            if (prof.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                _quickBindBtnTxt.text = "Pick Vocal Mic";
                int liveCount = devInfo?.Microphones.Count ?? 0;
                int connectedCount = MicrophoneWatcher.Connected.Count;
                _hwAudioVal.text = $"{liveCount} Bound Mic {dot} {connectedCount} Detected";
                if (devInfo != null && liveCount > 0)
                {
                    int voxOrd = InstrumentRigService.GetSeatedVocalistOrdinal(prof);
                    Color chipBg = voxOrd >= 0 ? MaterialTokens.GetVocalistContainer(voxOrd) : MaterialTokens.TertiaryContainer;
                    Color chipFg = voxOrd >= 0 ? MaterialTokens.GetVocalistAccent(voxOrd) : MaterialTokens.StageSage;
                    foreach (var mic in devInfo.Microphones.Take(2))
                    {
                        AddHealthChip($"Bound: {MicrophoneWatcher.GetDisambiguatedDisplayName(mic)}", chipBg, chipFg, OpenQuickVocalMicPicker);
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

            var rigStatus = InstrumentRigService.BuildRigStatus(prof);
            string dot = MaterialTokens.MidDot();

            _header.Bind(new TopHeaderProps
            {
                Title = $"Edit Instrument {dot} {rigStatus.RigName}",
                LeftSubtitle = "Instruments & Audio > Hardware Rig Editor",
                TitleFontSize = 34f,
                OnBackClick = () => { _subView = ProfileSubView.Overview; RefreshScreen(); },
                RightStats = new[] { new HeaderStatItem("AUTO-SAVE", "Hardware Saved", MaterialTokens.StageSage) },
            });

            _edAvatarTxt.text = MaterialTokens.BuildMonogram(rigStatus.RigName);
            _edNameTxt.text = rigStatus.RigName;
            _edTypeSubTxt.text = $"{FormatInstrumentTypeLabel(prof.GameMode)} {dot} {InstrumentRigService.FormatConnectionBadge(rigStatus)}";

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
                    bool targetVocals = DualVocalsRules.IsVocalMode(captured.Mode);
                    bool currentlyVocals = DualVocalsRules.IsVocalMode(prof.GameMode);
                    if (targetVocals && !currentlyVocals && PlayerContainer.IsProfileTaken(prof) && !InstrumentRigService.CanSeatAnotherVocalist(prof))
                    {
                        ToastManager.ToastWarning(DualVocalsRules.MAX_VOCALISTS_TOAST);
                        return;
                    }

                    if (targetVocals)
                    {
                        VocalProfileMigration.SelectVocals(prof);
                        prof.PartyVocalsChartPreference = PartyVocalsChartPreference.Solo;
                        InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                    }
                    else
                    {
                        prof.GameMode = captured.Mode;
                        prof.CurrentInstrument = captured.DefaultInst;
                    }

                    PlayerContainer.SaveProfiles();
                    PlayerContainer.GetPlayerFromProfile(prof)?.DeviceInfo?.RefreshGameMode();
                    ToastManager.ToastSuccess($"Set {rigStatus.RigName} to {captured.Label}");
                    RefreshProfileEditor();
                });
            }

            // Instrument-Aware Hardware / Mic / Real Guitar Chips
            _edHardwareChipsHost.DestroyChildren();
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            bool isVocals = prof.GameMode is GameMode.Vocals or GameMode.PartyVocals;

            if (isVocals)
            {
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                var boundMic = devInfo?.Microphones.FirstOrDefault();
                string? savedFallbackName = boundMic == null && devInfo != null && devInfo.UnresolvedMicrophones.Count > 0
                    ? MicrophoneWatcher.GetDisplayName(devInfo.UnresolvedMicrophones[0].Id.BaseName, devInfo.UnresolvedMicrophones[0].Id)
                    : null;
                _edDeviceCardHeaderTxt.text = "Assigned Microphone";
                _edDeviceCardHintTxt.text = "1 Mic per Vocal Rig · Click banner or chip to bind";
                int voxOrd = InstrumentRigService.GetSeatedVocalistOrdinal(prof);
                if (_edDeviceIconImg != null)
                {
                    _edDeviceIconImg.color = voxOrd >= 0 ? MaterialTokens.GetVocalistAccent(voxOrd) : MaterialTokens.StageSage;
                }
                SetIconGlyph(_edDeviceIconImg, "mic");
                _edDeviceTitleTxt.text = boundMic != null
                    ? MicrophoneWatcher.GetDisambiguatedDisplayName(boundMic)
                    : (savedFallbackName != null ? $"{savedFallbackName} (Saved)" : "No Microphone Bound");
                _edDeviceSubTxt.text = boundMic != null
                    ? "Bound to this instrument · Live dBFS & Bleed Guard monitor below"
                    : $"{MicrophoneWatcher.Connected.Count} microphone(s) detected · Click to pick";
                _edDeviceActionTxt.text = (boundMic != null || savedFallbackName != null) ? "Unbind Mic" : "Pick Mic";

                var connectedMics = MicrophoneWatcher.Connected
                    .OrderBy(info => MicrophoneClaim.IsBluetoothHandsFreeDevice(info.DisplayName) ? 1 : 0)
                    .ThenBy(info => MicrophoneWatcher.GetDisambiguatedDisplayName(info), StringComparer.OrdinalIgnoreCase)
                    .Take(2)
                    .ToList();

                foreach (var mic in connectedMics)
                {
                    bool isBound = devInfo != null && (devInfo.Microphones.Any(m => m.Id == mic.Id) || devInfo.HasSavedMicrophone(mic.Id));
                    var otherClaimant = !isBound ? FindOtherProfileClaimingMic(prof, mic.Id) : null;
                    string dispName = MicrophoneWatcher.GetDisambiguatedDisplayName(mic);
                    string badge = isBound
                        ? "Bound"
                        : (otherClaimant != null ? $"On {InstrumentRigService.BuildRigStatus(otherClaimant).RigName}" : "Bind");
                    var capturedMic = mic;
                    AddEdDeviceChip(dispName, badge, isBound, () =>
                    {
                        if (isBound) UnbindMicFromProfile(prof, capturedMic.Id);
                        else BindVocalMicToProfileAsync(prof, capturedMic).Forget();
                    });
                }

                AddEdDeviceChip("Rescan Audio Channels", "Refresh", false, () => RescanVocalAudioChannelsAsync().Forget());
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

            // Hardware Calibration, Capo Policy, Bleed Guard & Testing
            bool isProGuitar = prof.GameMode == GameMode.ProGuitar;
            _edCalCardTitleTxt.text = isVocals
                ? "Calibration & Bleed Guard"
                : "Calibration & Real Guitar Audio";
            _edCalibVal.text = prof.InputCalibrationMilliseconds == 0
                ? "0 ms"
                : $"{prof.InputCalibrationMilliseconds:+#;-#;0} ms";
            _edCapoPolicyRow.gameObject.SetActive(isProGuitar);
            if (isProGuitar)
            {
                bool smartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
                _edCapoPolicyVal.text = smartCapo ? "Move Physical Capo" : "Keep Original Capo";
            }
            _edBleedGuardRow.gameObject.SetActive(isVocals);
            if (isVocals)
            {
                var (hasCustomGate, customGateDbfs) = AccountContainer.GetRigMicGate(prof.Id);
                float globalSens = SettingsManager.Settings?.MicrophoneSensitivity?.Value ?? 2f;
                _edBleedGuardVal.text = $"{DualVocalsRules.FormatBleedGuardLabel(hasCustomGate, customGateDbfs, globalSens)} (Click to Step)";
            }
            _edDeviceSummaryTxt.text = isVocals
                ? "Raise Bleed Guard (for example -34 dB) when two couch vocalists sit close together to reject room bleed."
                : isProGuitar
                    ? "Click Input Calibration (-25 to +25 ms) or Default Capo Policy to adjust global Real Guitar feel."
                    : "Click Input Calibration to step between -25 ms and +25 ms for this hardware rig.";

            _edBotSwitchHost.DestroyChildren();
            MaterialLayout.CreateSdfSwitch(_edBotSwitchHost, "BotSw", prof.IsBot, ToggleBotAssistFocused);

            _edEligibilityTxt.text = prof.IsBot ? "Bot Assist · Unranked Preview Only" : "Tour & Leaderboard Eligible";
            _edEligibilityTxt.color = prof.IsBot ? MaterialTokens.Primary : MaterialTokens.StageSage;

            UpdateEditorLiveReadout();

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Rename Instrument", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Back to Instruments", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Edit Input Bindings", OpenBindingsRemapper, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, isVocals ? "Pick Vocal Mic" : prof.GameMode == GameMode.ProGuitar ? "Guitar Audio" : "Pick Controller", OpenInstrumentDevicePicker, FretPromptKind.Orange),
                },
                RightCaption = "Hardware rigs save to profiles.json & bindings.json · Players stay separate in Players & Badges",
            });
        }

        private void RefreshBindingsRemapper()
        {
            var prof = _activeEditProfile ?? _profiles.FirstOrDefault();
            string dot = MaterialTokens.MidDot();

            var rigTitleName = prof != null ? InstrumentRigService.BuildRigStatus(prof).RigName : "Instrument";
            _header.Bind(new TopHeaderProps
            {
                Title = "Controller & Input Bindings",
                LeftSubtitle = $"{rigTitleName} {dot} {FormatInstrumentTypeLabel(prof?.GameMode ?? GameMode.FiveFretGuitar)} · Hardware Binding Editor",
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
                    new FretHintItem(MaterialTokens.FretRedFill, "Back to Instrument", OnFretRed, FretPromptKind.Red),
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
                isBound ? "Unbind Device from Instrument" : "Bind Device to Instrument",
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
            if (unconfigured.Count > 0 && !V3ModalSheet.IsOpen)
            {
                var options = new List<V3ModalOption>();
                foreach (var dev in unconfigured)
                {
                    var captured = dev;
                    string icon = captured.Kind == InstrumentHardwareKind.Microphone
                        ? "mic"
                        : captured.Kind == InstrumentHardwareKind.RealGuitarAudio
                            ? "music_note"
                            : "sports_esports";
                    options.Add(new V3ModalOption(
                        captured.DisplayName,
                        subtitle: $"{captured.Detail} · Suggested: {FormatInstrumentTypeLabel(captured.SuggestedGameMode)}",
                        iconName: icon,
                        badgeText: "Detected",
                        isHighlighted: true,
                        onSelect: () =>
                        {
                            var created = InstrumentRigService.CreateAndLinkRig(
                                captured.DisplayName,
                                captured.SuggestedGameMode,
                                accountId: null,
                                device: captured.Controller,
                                realGuitarInput: captured.RealGuitarInputValue,
                                seatImmediately: false);
                            if (captured.Microphone.HasValue)
                            {
                                var micVal = captured.Microphone.Value;
                                InstrumentRigService.ClearSuppressionForDevice(null, micDisplayName: captured.DisplayName, micId: micVal.Id);
                                AccountContainer.UpdateRigDeviceName(created.Id, captured.DisplayName);
                                BindingsContainer.GetDeviceInfoForProfile(created)?.RememberMicrophone(micVal);
                                BindingsContainer.SaveBindings();
                            }
                            _activeEditProfile = created;
                            _subView = ProfileSubView.Editor;
                            ToastManager.ToastSuccess($"Added Instrument '{captured.DisplayName}'");
                            if (isActiveAndEnabled) RefreshScreen();
                        }));
                }

                options.Add(new V3ModalOption(
                    "Create Blank 5-Fret Guitar Rig",
                    subtitle: "Add an unassigned rig and pick hardware later.",
                    iconName: "add",
                    onSelect: () =>
                    {
                        var blank = InstrumentRigService.CreateAndLinkRig(
                            PlayerContainer.GetUniqueProfileName("5-Fret Rig"),
                            GameMode.FiveFretGuitar,
                            accountId: null,
                            seatImmediately: false);
                        _activeEditProfile = blank;
                        _subView = ProfileSubView.Editor;
                        if (isActiveAndEnabled) RefreshScreen();
                    }));

                V3ModalSheet.ShowList(
                    "Add Instrument Rig",
                    "Select a detected device or create a blank hardware rig.",
                    options);
                return;
            }

            var prof = InstrumentRigService.CreateAndLinkRig(
                PlayerContainer.GetUniqueProfileName("5-Fret Rig"),
                GameMode.FiveFretGuitar,
                accountId: null,
                seatImmediately: false);
            _activeEditProfile = prof;
            _subView = ProfileSubView.Editor;
            ToastManager.ToastSuccess($"Added Instrument '{InstrumentRigService.BuildRigStatus(prof).RigName}'");
            RefreshScreen();
        }

        private void DuplicateActiveProfile()
        {
            var src = _activeEditProfile;
            if (src == null) return;
            var srcRig = InstrumentRigService.BuildRigStatus(src);
            string dupName = $"{srcRig.RigName} Copy";
            var copy = InstrumentRigService.CreateAndLinkRig(
                dupName,
                src.GameMode,
                accountId: null,
                seatImmediately: false);
            copy.InputCalibrationMilliseconds = src.InputCalibrationMilliseconds;
            PlayerContainer.SaveProfiles();
            _activeEditProfile = copy;
            ToastManager.ToastSuccess($"Duplicated instrument as '{dupName}'");
            RefreshProfileEditor();
        }

        private void ConfirmDeleteActiveProfile()
        {
            var prof = _activeEditProfile ?? FocusedProfile;
            if (prof == null || V3ModalSheet.IsOpen) return;
            string rigName = InstrumentRigService.BuildRigStatus(prof).RigName;
            V3ModalSheet.ShowConfirm(
                $"Remove Instrument '{rigName}'?",
                "Removes this hardware rig and its bindings only. Player Accounts, wallets, scores, and unlocked gear are never deleted.",
                confirmLabel: "Remove Instrument",
                onConfirm: () =>
                {
                    var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                    var rigRec = AccountContainer.GetInstrumentRig(prof.Id);

                    // 1. Unseat first if currently seated (otherwise RemoveProfile returns false!)
                    var seatedPlayer = PlayerContainer.GetPlayerFromProfile(prof);
                    if (seatedPlayer != null)
                    {
                        PlayerContainer.DisposePlayer(seatedPlayer);
                    }

                    // 2. Suppress auto-provisioning for the removed rig's physical hardware
                    InstrumentRigService.SuppressRemovedRigDevices(prof, devInfo, rigRec);

                    // 3. Remove hardware profile and verify removal succeeded
                    bool removed = PlayerContainer.RemoveProfile(prof);
                    if (!removed)
                    {
                        ToastManager.ToastWarning($"Could not remove instrument '{rigName}'.");
                        RefreshScreen();
                        return;
                    }

                    // 4. Delete rig metadata only (never touch PlayerAccounts!)
                    AccountContainer.DeleteInstrumentRig(prof.Id);
                    PlayerContainer.SaveProfiles();
                    BindingsContainer.SaveBindings();

                    _activeEditProfile = null;
                    _subView = ProfileSubView.Overview;
                    InstrumentRigService.NotifyRigsChanged();
                    ToastManager.ToastWarning($"Removed instrument '{rigName}'");
                    RefreshScreen();
                },
                cancelLabel: "Cancel",
                isDanger: true);
        }

        private void PromptRenameProfile()
        {
            var prof = _activeEditProfile ?? FocusedProfile;
            if (prof == null) return;
            _activeEditProfile = prof;
            string rigName = InstrumentRigService.BuildRigStatus(prof).RigName;
            _renameTitleTxt.text = $"Rename Instrument '{rigName}'";
            _renameErrorTxt.text = string.Empty;
            _renameInputField.SetTextWithoutNotify(rigName);
            _renameModalRoot.gameObject.SetActive(true);
            _renameModalRoot.SetAsLastSibling();
            _renameModalOpen = true;
            MaterialMotion.PlayModalEntrance(_renameScrimGroup, _renameCardRt, _renameCardGroup);
            _renameInputField.Select();
            _renameInputField.ActivateInputField();
            _renameInputField.caretPosition = rigName.Length;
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
                _renameErrorTxt.text = "Instrument name cannot be empty.";
                _renameInputField.ActivateInputField();
                return false;
            }

            var existingRig = AccountContainer.GetInstrumentRig(prof.Id);
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            string fallbackDevName = devInfo?.Controllers.FirstOrDefault()?.displayName
                ?? devInfo?.Microphones.FirstOrDefault()?.DisplayName
                ?? string.Empty;

            var rigRecord = existingRig ?? new InstrumentRigRecord
            {
                ProfileId = prof.Id,
                HardwareKind = (int) RigProjectionEngine.InferHardwareKind(prof.GameMode, fallbackDevName),
                LastKnownDeviceName = fallbackDevName,
                RealGuitarInputValue = prof.GameMode == GameMode.ProGuitar
                    ? (SettingsManager.Settings?.RealGuitarInput?.Value ?? RealGuitarInputs.AUTO)
                    : string.Empty,
                LastAccountId = AccountContainer.GetDefaultAccountId(prof.Id) ?? Guid.Empty,
                IsPinned = true,
                SortOrder = AccountContainer.GetAllInstrumentRigs().Count,
            };

            rigRecord.RigName = trimmed;
            rigRecord.UpdatedAt = DateTime.UtcNow;
            AccountContainer.UpsertInstrumentRig(rigRecord);
            PlayerContainer.SaveProfiles();
            CloseRenameModal();
            InstrumentRigService.NotifyRigsChanged();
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

        private void StepInputCalibrationFocused()
        {
            var prof = FocusedProfile;
            if (prof == null) return;
            _activeEditProfile = prof;
            StepInputCalibration();
        }

        private void StepInputCalibration()
        {
            var prof = _activeEditProfile ?? FocusedProfile;
            if (prof == null) return;
            long[] steps = { -25, -15, -10, -5, 0, 5, 10, 15, 25 };
            int idx = Array.IndexOf(steps, prof.InputCalibrationMilliseconds);
            prof.InputCalibrationMilliseconds = idx < 0 ? 0 : steps[(idx + 1) % steps.Length];
            PlayerContainer.SaveProfiles();
            ToastManager.ToastInformation($"Input Calibration -> {prof.InputCalibrationMilliseconds:+#;-#;0} ms");
            RefreshScreen();
            MaterialMotion.PulseValueText(_edCalibVal);
        }

        private void ToggleBotAssistFocused()
        {
            var prof = _subView == ProfileSubView.Editor ? (_activeEditProfile ?? FocusedProfile) : FocusedProfile;
            if (prof == null) return;
            prof.IsBot = !prof.IsBot;
            PlayerContainer.SaveProfiles();
            RefreshScreen();
        }

        private void ToggleRealGuitarCapoPolicy()
        {
            var settings = SettingsManager.Settings;
            if (settings == null) return;
            bool next = !settings.RealGuitarSmartCapoSubtraction.Value;
            settings.RealGuitarSmartCapoSubtraction.Value = next;
            SettingsManager.SaveSettings();
            ToastManager.ToastInformation(next
                ? "Default Capo Policy: Move Physical Capo"
                : "Default Capo Policy: Keep Original Capo (Drop Pedal)");
            RefreshScreen();
            MaterialMotion.PulseValueText(_edCapoPolicyVal);
        }

        private static string FormatInstrumentTypeLabel(GameMode mode) => mode switch
        {
            GameMode.ProGuitar => "Real Guitar 22",
            GameMode.FiveFretGuitar => "5-Fret Guitar / Bass",
            GameMode.FourLaneDrums or GameMode.FiveLaneDrums or GameMode.EliteDrums => "Pro Drums",
            GameMode.Vocals or GameMode.PartyVocals => "Vocals & Harmonies",
            GameMode.ProKeys => "Pro Keys",
            _ => mode.ToString(),
        };

        private void OnDevicePrimaryActionClick()
        {
            var prof = _activeEditProfile;
            if (prof == null) return;
            if (prof.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                var boundMic = devInfo?.Microphones.FirstOrDefault();
                if (boundMic != null)
                {
                    UnbindMicFromProfile(prof, boundMic.Id);
                }
                else if (devInfo != null && devInfo.UnresolvedMicrophones.Count > 0)
                {
                    UnbindMicFromProfile(prof, devInfo.UnresolvedMicrophones[0].Id);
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
            if (prof == null || V3ModalSheet.IsOpen) return;

            var detected = InputSystem.devices
                .Where(d => d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d))
                .ToList();
            if (detected.Count == 0)
            {
                ToastManager.ToastWarning("No controllers detected. Connect a guitar, drum kit, gamepad, or keyboard.");
                return;
            }

            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            string rigName = InstrumentRigService.BuildRigStatus(prof).RigName;
            var options = new List<V3ModalOption>(detected.Count);
            foreach (var dev in detected)
            {
                var captured = dev;
                bool isBound = devInfo != null && devInfo.ContainsController(captured);
                var otherOwner = PlayerContainer.GetControllerUser(captured);
                string? badge = isBound
                    ? "Bound"
                    : (otherOwner != null && otherOwner.Profile != prof ? "In Use" : null);
                string sub = otherOwner != null && otherOwner.Profile != prof
                    ? $"{captured.layout} · Currently assigned to {InstrumentRigService.BuildRigStatus(otherOwner.Profile).RigName}"
                    : captured.layout;

                options.Add(new V3ModalOption(
                    captured.displayName,
                    subtitle: sub,
                    iconName: captured is Keyboard ? "keyboard" : "sports_esports",
                    badgeText: badge,
                    isHighlighted: isBound,
                    onSelect: () =>
                    {
                        if (isBound) UnbindControllerFromProfile(prof, captured);
                        else BindControllerToProfile(prof, captured);
                        if (isActiveAndEnabled) RefreshScreen();
                    }));
            }

            V3ModalSheet.ShowList(
                $"Pick Controller for {rigName}",
                "Click a connected device to bind or unbind it.",
                options);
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

            string rigName = InstrumentRigService.BuildRigStatus(prof).RigName;
            if (!silent) ToastManager.ToastSuccess($"Bound '{dev.displayName}' -> {rigName}");
        }

        private void UnbindControllerFromProfile(YargProfile prof, InputDevice dev, bool silent = false)
        {
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (devInfo == null) return;
            devInfo.RemoveController(dev);
            BindingsContainer.SaveBindings();
            string rigName = InstrumentRigService.BuildRigStatus(prof).RigName;
            if (!silent) ToastManager.ToastInformation($"Unbound '{dev.displayName}' from {rigName}");
        }

        private static YargProfile? FindOtherProfileClaimingMic(YargProfile currentProfile, MicId micId)
        {
            foreach (var other in PlayerContainer.Profiles)
            {
                if (other == null || other.IsBot || other.Id == currentProfile.Id) continue;
                var di = BindingsContainer.GetDeviceInfoForProfile(other);
                if (di != null && (di.Microphones.Any(m => m.Id == micId) || di.HasSavedMicrophone(micId)))
                {
                    return other;
                }
            }
            return null;
        }

        private async UniTaskVoid RescanVocalAudioChannelsAsync()
        {
            BindingsContainer.RefreshMicrophones();
            await MicrophoneWatcher.RefreshNowAsync();
            ToastManager.ToastInformation($"Rescanned audio channels ({MicrophoneWatcher.Connected.Count} mic input(s) detected)");
            if (isActiveAndEnabled) RefreshScreen();
        }

        private void StepEditorMicBleedGuard()
        {
            var prof = _activeEditProfile ?? FocusedProfile;
            if (prof == null || !DualVocalsRules.IsVocalMode(prof.GameMode)) return;

            float globalSens = SettingsManager.Settings?.MicrophoneSensitivity?.Value ?? 2f;
            var (hasCustom, curGate) = AccountContainer.GetRigMicGate(prof.Id);
            float effective = DualVocalsRules.ResolveEffectiveGateDbfs(hasCustom, curGate, globalSens);

            if (!hasCustom)
            {
                float firstStep = DualVocalsRules.StepBleedGuardDbfs(effective, 1);
                AccountContainer.SetRigMicGate(prof.Id, hasCustomGate: true, firstStep);
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                ToastManager.ToastInformation($"Bleed Guard -> {firstStep:0} dB");
            }
            else if (curGate >= -24f)
            {
                AccountContainer.SetRigMicGate(prof.Id, hasCustomGate: false, DualVocalsRules.DEFAULT_BLEED_GUARD_DBFS);
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                ToastManager.ToastInformation("Bleed Guard -> Default");
            }
            else
            {
                float next = DualVocalsRules.StepBleedGuardDbfs(curGate, 1);
                AccountContainer.SetRigMicGate(prof.Id, hasCustomGate: true, next);
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                ToastManager.ToastInformation($"Bleed Guard -> {next:0} dB");
            }

            RefreshScreen();
            MaterialMotion.PulseValueText(_edBleedGuardVal);
        }

        private void OpenQuickVocalMicPicker()
        {
            var prof = FocusedProfile;
            if (prof == null || V3ModalSheet.IsOpen) return;

            var connected = MicrophoneWatcher.Connected
                .OrderBy(info => MicrophoneClaim.IsBluetoothHandsFreeDevice(info.DisplayName) ? 1 : 0)
                .ThenBy(info => MicrophoneWatcher.GetDisambiguatedDisplayName(info), StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (connected.Count == 0)
            {
                ToastManager.ToastWarning("No microphones detected. Plug in a USB or audio interface mic.");
                return;
            }

            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            string rigName = InstrumentRigService.BuildRigStatus(prof).RigName;
            var options = new List<V3ModalOption>(connected.Count + 1);
            foreach (var mic in connected)
            {
                var captured = mic;
                string dispName = MicrophoneWatcher.GetDisambiguatedDisplayName(captured);
                bool isBt = MicrophoneClaim.IsBluetoothHandsFreeDevice(captured.DisplayName);
                bool isBound = devInfo != null && (devInfo.Microphones.Any(m => m.Id == captured.Id) || devInfo.HasSavedMicrophone(captured.Id));
                var otherOwner = !isBound ? FindOtherProfileClaimingMic(prof, captured.Id) : null;
                string otherOwnerRig = otherOwner != null ? InstrumentRigService.BuildRigStatus(otherOwner).RigName : string.Empty;
                string subtitle = otherOwner != null
                    ? $"Assigned to {otherOwnerRig} · Click to transfer to {rigName}"
                    : isBt
                        ? "Bluetooth HFP (higher latency)"
                        : captured.ChannelCount > 1
                            ? $"Audio Interface Channel {captured.Channel + 1} of {captured.ChannelCount}"
                            : "USB / Audio Interface Microphone";
                string badge = isBound
                    ? "Bound"
                    : otherOwner != null
                        ? "In Use"
                        : (isBt ? "BT" : "Ready");

                options.Add(new V3ModalOption(
                    dispName,
                    subtitle: subtitle,
                    iconName: "mic",
                    badgeText: badge,
                    isHighlighted: isBound,
                    onSelect: () => BindVocalMicToProfileAsync(prof, captured).Forget()));
            }

            options.Add(new V3ModalOption(
                "Rescan Audio Interface Channels",
                subtitle: "Re-probe multi-channel USB / XLR audio interfaces (Channel 1, Channel 2+).",
                iconName: "refresh",
                onSelect: () => RescanVocalAudioChannelsAsync().Forget()));

            V3ModalSheet.ShowList(
                $"Pick Vocal Mic for {rigName}",
                "Each Vocal Rig owns 1 independent microphone. USB and XLR interfaces have the lowest latency.",
                options);
        }

        private async UniTaskVoid BindVocalMicToProfileAsync(YargProfile prof, InputDeviceInfo mic)
        {
            string rigName = InstrumentRigService.BuildRigStatus(prof).RigName;
            string dispName = MicrophoneWatcher.GetDisambiguatedDisplayName(mic);
            InstrumentRigService.ClearSuppressionForDevice(null, micDisplayName: dispName, micId: mic.Id);

            var existingPlayer = PlayerContainer.GetPlayerFromProfile(prof);
            if (existingPlayer == null && !InstrumentRigService.CanSeatAnotherVocalist(prof))
            {
                // Stage already has 2 active vocalists: save binding onto this standby rig without seating a 3rd vocalist!
                var otherOwner = FindOtherProfileClaimingMic(prof, mic.Id);
                if (otherOwner != null)
                {
                    BindingsContainer.GetDeviceInfoForProfile(otherOwner)?.RemoveMicrophone(mic.Id);
                }
                var standbyDevInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                standbyDevInfo?.RemoveAllMicrophones();
                standbyDevInfo?.RememberMicrophone(mic);
                AccountContainer.UpdateRigDeviceName(prof.Id, dispName);
                BindingsContainer.SaveBindings();
                ToastManager.ToastSuccess($"Saved Mic '{dispName}' -> {rigName} (Standby)");
                if (isActiveAndEnabled) RefreshScreen();
                return;
            }

            var player = existingPlayer ?? InstrumentRigService.SeatRig(prof);
            if (player == null)
            {
                return;
            }

            // Replace-not-accumulate: 1 Vocal Rig = 1 independent microphone
            player.DeviceInfo?.RemoveAllMicrophones();
            bool unique = MicrophoneWatcher.Connected.Count(other => other.Id == mic.Id) == 1;
            var result = await MicrophoneClaim.TryClaimAsync(player, mic, matchSavedBinding: unique);
            if (result is MicrophoneClaimResult.Claimed or MicrophoneClaimResult.AlreadyHeld)
            {
                AccountContainer.UpdateRigDeviceName(prof.Id, dispName);
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                BindingsContainer.SaveBindings();
                ToastManager.ToastSuccess($"Bound Vocal Mic '{dispName}' -> {rigName}");
            }
            else
            {
                ToastManager.ToastWarning($"Could not bind '{dispName}' ({result}).");
            }
            if (isActiveAndEnabled) RefreshScreen();
        }

        private void UnbindMicFromProfile(YargProfile prof, MicId? micId = null)
        {
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            if (devInfo == null) return;
            if (micId.HasValue)
            {
                if (devInfo.RemoveMicrophone(micId.Value))
                {
                    BindingsContainer.SaveBindings();
                    ToastManager.ToastInformation($"Unbound microphone from {InstrumentRigService.BuildRigStatus(prof).RigName}");
                }
            }
            else
            {
                devInfo.RemoveAllMicrophones();
                BindingsContainer.SaveBindings();
                ToastManager.ToastInformation($"Unbound microphone from {InstrumentRigService.BuildRigStatus(prof).RigName}");
            }
            RefreshScreen();
        }

        private void OpenRealGuitarInputPicker()
        {
            var settings = SettingsManager.Settings;
            if (settings == null || V3ModalSheet.IsOpen) return;

            var inputs = RealGuitarInputs.List();
            if (inputs.Count == 0)
            {
                inputs.Add(RealGuitarInputs.AUTO);
            }

            var options = new List<V3ModalOption>(inputs.Count);
            foreach (var val in inputs)
            {
                string captured = val;
                bool active = string.Equals(settings.RealGuitarInput.Value, captured, StringComparison.Ordinal);
                bool live = InstrumentRigService.IsRealGuitarInputConnected(captured, out string resolved);
                options.Add(new V3ModalOption(
                    RealGuitarInputs.DisplayName(captured),
                    subtitle: live ? $"Detected: {resolved}" : "Not currently detected",
                    iconName: "music_note",
                    badgeText: active ? "Active" : (live ? "Ready" : "Offline"),
                    isHighlighted: active,
                    onSelect: () =>
                    {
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
                    }));
            }

            V3ModalSheet.ShowList(
                "Real Guitar Audio Input",
                "Select your Real Tone Cable, WASAPI input, or ASIO interface channel.",
                options);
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
            if (_renameModalOpen || delta == 0) return;
            var prof = FocusedProfile;
            if (prof == null) return;
            StepInputCalibration();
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
            else
            {
                _activeEditProfile = FocusedProfile;
                PromptRenameProfile();
            }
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
                string rigName = InstrumentRigService.BuildRigStatus(prof).RigName;
                if (PlayerContainer.IsProfileTaken(prof))
                {
                    var p = PlayerContainer.GetPlayerFromProfile(prof);
                    if (p != null) PlayerContainer.DisposePlayer(p);
                    ToastManager.ToastInformation($"Unseated {rigName}");
                }
                else
                {
                    var seated = InstrumentRigService.SeatRig(prof);
                    if (seated != null)
                    {
                        ToastManager.ToastSuccess($"Seated {rigName} into Couch Lineup");
                    }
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
            return MountKeyValueRowWithRoot(parent, keyLabel, valueColor).Val;
        }

        private static (RectTransform Row, TextMeshProUGUI Val) MountKeyValueRowWithRoot(RectTransform parent, string keyLabel, Color? valueColor = null)
        {
            var row = MaterialLayout.CreateChild(parent, $"KV_{keyLabel}");
            MaterialLayout.SetLayout(row, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(row, keyLabel, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true), height: 20f, flexW: 0f, flexH: 0f);
            var v = MaterialLayout.CreateText(row, "-", 14.5f, valueColor ?? MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight);
            MaterialLayout.SetLayout(v, height: 20f, flexW: 1f, flexH: 0f);
            return (row, v);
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
            return MountClickablePresetRowWithRoot(parent, label, onClick).Val;
        }

        private static (RectTransform Row, TextMeshProUGUI Val) MountClickablePresetRowWithRoot(RectTransform parent, string label, Action onClick)
        {
            var row = MaterialLayout.CreateChild(parent, $"Preset_{label}");
            MaterialLayout.SetLayout(row, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(row, label, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true), height: 20f);
            var v = MaterialLayout.CreateText(row, "Default", 14.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight);
            MaterialLayout.SetLayout(v, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.MakeInteractive(row, onClick);
            return (row, v);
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
