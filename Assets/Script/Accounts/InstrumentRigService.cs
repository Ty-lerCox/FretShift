#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using ManagedBass.Wasapi;
using UnityEngine;
using UnityEngine.InputSystem;
using YARG.Audio.BASS;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Helpers;
using YARG.Input;
using YARG.Input.Bindings;
using YARG.Input.Serialization;
using YARG.Menu;
using YARG.Menu.Persistent;
using YARG.Menu.ProfileList;
using YARG.Player;
using YARG.Settings;
using YARG.UI.Material10Ft;

namespace YARG.Accounts
{
    public sealed class DetectedUnconfiguredDevice
    {
        public string DisplayName = string.Empty;
        public string Detail = string.Empty;
        public InstrumentHardwareKind Kind;
        public GameMode SuggestedGameMode;
        public InputDevice? Controller;
        public InputDeviceInfo? Microphone;
        public string? RealGuitarInputValue;
        public bool IsAmbiguousGamepad;
    }

    /// <summary>
    /// Live runtime service managing Configured Instruments (Hardware Rigs), truthful 4-state
    /// connection detection (Seated / Standby / Unplugged / NeedsSetup), zero-config auto-provisioning
    /// of unambiguous plug-and-play gear, standard Gamepad Start-press onboarding, and 1-click
    /// pass-the-instrument player swaps.
    /// </summary>
    public static class InstrumentRigService
    {
        private static bool _initialized;
        private static bool _gamepadDialogShowing;
        private static readonly HashSet<int> _menuOnlySessionDeviceIds = new();
        private static readonly HashSet<string> _dismissedControllerKeys = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _dismissedMicNames = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<MicId> _dismissedMicIds = new();
        private static bool _dismissedRealGuitarAuto;
        private static readonly HashSet<string> _dismissedRealGuitarInputs = new(StringComparer.OrdinalIgnoreCase);

        private static double _nextRgScanTime;
        private static bool _cachedRgAutoConnected;
        private static string _cachedRgAutoName = string.Empty;
        private static readonly Dictionary<string, (bool Connected, string Name)> _cachedRgInputs = new(StringComparer.Ordinal);

        public static event Action? RigsChanged;

        public static void NotifyRigsChanged() => RigsChanged?.Invoke();

        private static string BuildControllerSuppressionKey(InputDevice dev) =>
            $"{dev.layout}|{dev.displayName}|{dev.description.serial}";

        /// <summary>
        /// Suppresses auto-provisioning for the physical hardware attached to a user-removed rig
        /// so deleting a plugged-in mic, controller, or Real Tone Cable never ghosts back on refresh.
        /// Explicitly adding an instrument via "+ Add Instrument" clears the suppression.
        /// </summary>
        public static void SuppressRemovedRigDevices(YargProfile profile, PlayerDeviceInfo? devInfo, InstrumentRigRecord? rigRec)
        {
            if (profile.GameMode == GameMode.ProGuitar)
            {
                string rgVal = !string.IsNullOrEmpty(rigRec?.RealGuitarInputValue)
                    ? rigRec!.RealGuitarInputValue
                    : (SettingsManager.Settings?.RealGuitarInput?.Value ?? RealGuitarInputs.AUTO);
                var choice = RealGuitarInputs.Parse(rgVal);
                if (choice.Kind == RealGuitarInputs.Kind.Auto)
                {
                    _dismissedRealGuitarAuto = true;
                }
                else
                {
                    _dismissedRealGuitarInputs.Add(rgVal);
                }
            }

            if (devInfo != null)
            {
                foreach (var ctrl in devInfo.Controllers)
                {
                    if (ctrl != null)
                    {
                        _dismissedControllerKeys.Add(BuildControllerSuppressionKey(ctrl));
                    }
                }
                foreach (var mic in devInfo.Microphones)
                {
                    if (mic != null)
                    {
                        _dismissedMicIds.Add(mic.Id);
                        if (!string.IsNullOrWhiteSpace(mic.DisplayName))
                        {
                            _dismissedMicNames.Add(MicrophoneWatcher.GetDisambiguatedDisplayName(mic));
                        }
                    }
                }
                foreach (var um in devInfo.UnresolvedMicrophones)
                {
                    _dismissedMicIds.Add(um.Id);
                    if (!string.IsNullOrWhiteSpace(um.Id.BaseName))
                    {
                        _dismissedMicNames.Add(MicrophoneWatcher.GetDisplayName(um.Id.BaseName, um.Id));
                    }
                }
            }

            if (rigRec != null && !string.IsNullOrWhiteSpace(rigRec.LastKnownDeviceName))
            {
                if (profile.GameMode is GameMode.Vocals or GameMode.PartyVocals)
                {
                    _dismissedMicNames.Add(rigRec.LastKnownDeviceName);
                }
                else if (profile.GameMode == GameMode.ProGuitar)
                {
                    _dismissedRealGuitarAuto = true;
                }
            }
        }

        public static void ClearSuppressionForDevice(InputDevice? device, string? micDisplayName = null, string? realGuitarInput = null, GameMode? mode = null, MicId? micId = null)
        {
            if (device != null)
            {
                _dismissedControllerKeys.Remove(BuildControllerSuppressionKey(device));
            }
            if (micId.HasValue)
            {
                _dismissedMicIds.Remove(micId.Value);
            }
            if (!string.IsNullOrWhiteSpace(micDisplayName))
            {
                _dismissedMicNames.Remove(micDisplayName!);
            }
            if (!string.IsNullOrWhiteSpace(realGuitarInput))
            {
                var choice = RealGuitarInputs.Parse(realGuitarInput);
                if (choice.Kind == RealGuitarInputs.Kind.Auto)
                {
                    _dismissedRealGuitarAuto = false;
                }
                else
                {
                    _dismissedRealGuitarInputs.Remove(realGuitarInput!);
                }
            }
            else if (mode == GameMode.ProGuitar)
            {
                _dismissedRealGuitarAuto = false;
            }
        }

        public static void Init()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _menuOnlySessionDeviceIds.Clear();

            InputManager.DeviceAdded += OnDeviceAdded;
            InputManager.DeviceRemoved += OnDeviceRemoved;
            MicrophoneWatcher.MicrophonesChanged += OnMicrophonesChanged;
            PlayerContainer.PlayerAdded += OnPlayerLineupChanged;
            PlayerContainer.PlayerRemoved += OnPlayerLineupChanged;
            AccountContainer.AccountsChanged += OnAccountsChanged;
            InputManager.AddUnclaimedDeviceHandler(HandleUnclaimedDevice);

            RefreshRealGuitarPresenceCache(force: true);
            AutoProvisionUnclaimedHardware();
            RigsChanged?.Invoke();
        }

        public static void Destroy()
        {
            if (!_initialized)
            {
                return;
            }

            _initialized = false;
            InputManager.DeviceAdded -= OnDeviceAdded;
            InputManager.DeviceRemoved -= OnDeviceRemoved;
            MicrophoneWatcher.MicrophonesChanged -= OnMicrophonesChanged;
            PlayerContainer.PlayerAdded -= OnPlayerLineupChanged;
            PlayerContainer.PlayerRemoved -= OnPlayerLineupChanged;
            AccountContainer.AccountsChanged -= OnAccountsChanged;
            InputManager.RemoveUnclaimedDeviceHandler(HandleUnclaimedDevice);
            _menuOnlySessionDeviceIds.Clear();
            _dismissedControllerKeys.Clear();
            _dismissedMicNames.Clear();
            _dismissedMicIds.Clear();
            _dismissedRealGuitarAuto = false;
            _dismissedRealGuitarInputs.Clear();
            _gamepadDialogShowing = false;
        }

        private static void OnDeviceAdded(InputDevice device)
        {
            if (device != null && !IgnoredDevices.IsIgnored(device))
            {
                // Keep LastKnownDeviceName fresh on whichever rig matches this device
                foreach (var prof in PlayerContainer.Profiles)
                {
                    if (prof == null || prof.IsBot) continue;
                    var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                    if (devInfo != null && (devInfo.ContainsController(device) || devInfo.MatchesController(device)))
                    {
                        AccountContainer.UpdateRigDeviceName(prof.Id, device.displayName);
                    }
                }

                TryAutoProvisionController(device);
            }

            RigsChanged?.Invoke();
        }

        private static void OnDeviceRemoved(InputDevice device)
        {
            if (device != null)
            {
                _menuOnlySessionDeviceIds.Remove(device.deviceId);
            }
            RigsChanged?.Invoke();
        }

        private static void OnMicrophonesChanged()
        {
            RefreshRealGuitarPresenceCache(force: true);
            AutoProvisionUnclaimedMicrophonesAndRealGuitar();
            RigsChanged?.Invoke();
        }

        private static void OnPlayerLineupChanged(YargPlayer _) => RigsChanged?.Invoke();
        private static void OnAccountsChanged() => RigsChanged?.Invoke();

        // =========================================================================
        // 4-STATE LIVE HARDWARE STATUS (NON-BLOCKING)
        // =========================================================================

        public static void RefreshRealGuitarPresenceCache(bool force = false)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (!force && now < _nextRgScanTime)
            {
                return;
            }

            _nextRgScanTime = now + 2.5;
            _cachedRgAutoConnected = false;
            _cachedRgAutoName = string.Empty;
            _cachedRgInputs.Clear();

            try
            {
                for (int i = 0; BassWasapi.GetDeviceInfo(i, out var info); i++)
                {
                    if (!info.IsInput || info.IsLoopback || !info.IsEnabled || string.IsNullOrEmpty(info.ID))
                    {
                        continue;
                    }

                    string key = RealGuitarInputs.Wasapi(info.ID);
                    _cachedRgInputs[key] = (true, info.Name);

                    if (!_cachedRgAutoConnected && RealToneCable.IsCable(info.Name))
                    {
                        _cachedRgAutoConnected = true;
                        _cachedRgAutoName = info.Name;
                    }
                }
            }
            catch (Exception ex)
            {
                YargLogger.LogWarning($"[RigService] Could not scan WASAPI inputs: {ex.Message}");
            }
        }

        /// <summary>
        /// Truthful non-blocking Real Guitar connection check (never opens ASIO drivers in menus).
        /// </summary>
        public static bool IsRealGuitarInputConnected(string? inputValue, out string resolvedName)
        {
            RefreshRealGuitarPresenceCache(force: false);

            var choice = RealGuitarInputs.Parse(inputValue);
            if (choice.Kind == RealGuitarInputs.Kind.Auto)
            {
                resolvedName = _cachedRgAutoConnected ? _cachedRgAutoName : "Real Tone Cable (Not Detected)";
                return _cachedRgAutoConnected;
            }

            if (choice.Kind == RealGuitarInputs.Kind.Wasapi)
            {
                string key = RealGuitarInputs.Wasapi(choice.Device);
                if (_cachedRgInputs.TryGetValue(key, out var hit))
                {
                    resolvedName = hit.Name;
                    return hit.Connected;
                }

                resolvedName = "Windows Audio Input (Unplugged)";
                return false;
            }

            // ASIO: strictly lightweight BassAsio.GetDeviceInfo check (never BassAsio.Init!)
            int driverIdx = RealGuitarInputs.FindAsioDriver(choice.Device);
            if (driverIdx >= 0)
            {
                resolvedName = $"ASIO: {choice.Device} · In {choice.Channel + 1}";
                return true;
            }

            resolvedName = $"ASIO: {choice.Device} (Not Detected)";
            return false;
        }

        public static RigStatusSnapshot BuildRigStatus(YargProfile profile)
        {
            var rig = AccountContainer.GetInstrumentRig(profile.Id);
            var player = PlayerContainer.GetPlayerFromProfile(profile);
            var devInfo = player?.DeviceInfo ?? BindingsContainer.GetDeviceInfoForProfile(profile);
            bool seated = player != null;
            int seatIndex = -1;
            if (seated)
            {
                int idx = 0;
                foreach (var p in PlayerContainer.Players)
                {
                    if (p == player) { seatIndex = idx; break; }
                    idx++;
                }
            }

            bool isExplicitGuest = AccountContainer.IsExplicitGuestOverride(profile.Id);
            Guid? activeAccId = AccountContainer.GetActiveAccountId(profile.Id);
            var activeAcc = activeAccId.HasValue ? AccountContainer.GetAccount(activeAccId.Value) : null;

            Guid? lastAccId = rig != null && rig.LastAccountId != Guid.Empty
                ? rig.LastAccountId
                : AccountContainer.GetDefaultAccountId(profile.Id);
            var lastAcc = lastAccId.HasValue ? AccountContainer.GetAccount(lastAccId.Value) : null;

            string rigName = rig != null && !string.IsNullOrWhiteSpace(rig.RigName)
                ? rig.RigName
                : RigProjectionEngine.DeriveRigName(profile.Name, profile.GameMode, rig?.LastKnownDeviceName);

            var hwKind = rig != null
                ? (InstrumentHardwareKind) rig.HardwareKind
                : RigProjectionEngine.InferHardwareKind(profile.GameMode, rig?.LastKnownDeviceName);

            RigConnectionState connState;
            string deviceDisplay;

            if (profile.IsBot)
            {
                deviceDisplay = "Bot Assist (Autoplay)";
                connState = seated ? RigConnectionState.SeatedConnected : RigConnectionState.StandbyConnected;
            }
            else if (profile.GameMode == GameMode.ProGuitar)
            {
                string rgVal = !string.IsNullOrEmpty(rig?.RealGuitarInputValue)
                    ? rig!.RealGuitarInputValue
                    : (SettingsManager.Settings?.RealGuitarInput?.Value ?? RealGuitarInputs.AUTO);
                bool rgConnected = IsRealGuitarInputConnected(rgVal, out deviceDisplay);
                connState = seated
                    ? (rgConnected ? RigConnectionState.SeatedConnected : RigConnectionState.SeatedDisconnected)
                    : (rgConnected ? RigConnectionState.StandbyConnected : RigConnectionState.Unplugged);
            }
            else if (profile.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                var liveMic = devInfo?.Microphones.FirstOrDefault();
                if (liveMic != null)
                {
                    deviceDisplay = MicrophoneWatcher.GetDisambiguatedDisplayName(liveMic);
                    connState = seated ? RigConnectionState.SeatedConnected : RigConnectionState.StandbyConnected;
                }
                else
                {
                    bool foundConnectedMic = false;
                    InputDeviceInfo matchingConnected = default;
                    if (devInfo != null)
                    {
                        foreach (var m in MicrophoneWatcher.Connected)
                        {
                            if (!string.IsNullOrWhiteSpace(m.DisplayName) && devInfo.HasSavedMicrophone(m.Id))
                            {
                                matchingConnected = m;
                                foundConnectedMic = true;
                                break;
                            }
                        }
                    }

                    if (foundConnectedMic)
                    {
                        deviceDisplay = MicrophoneWatcher.GetDisambiguatedDisplayName(matchingConnected);
                        connState = seated ? RigConnectionState.SeatedConnected : RigConnectionState.StandbyConnected;
                    }
                    else if (devInfo != null && devInfo.UnresolvedMicrophones.Count > 0)
                    {
                        var um = devInfo.UnresolvedMicrophones[0];
                        deviceDisplay = MicrophoneWatcher.GetDisplayName(um.Id.BaseName, um.Id);
                        connState = seated ? RigConnectionState.SeatedDisconnected : RigConnectionState.Unplugged;
                    }
                    else
                    {
                        deviceDisplay = !string.IsNullOrWhiteSpace(rig?.LastKnownDeviceName)
                            ? $"{rig!.LastKnownDeviceName} (Unplugged)"
                            : "No Mic Assigned";
                        connState = !string.IsNullOrWhiteSpace(rig?.LastKnownDeviceName)
                            ? (seated ? RigConnectionState.SeatedDisconnected : RigConnectionState.Unplugged)
                            : RigConnectionState.NeedsSetup;
                    }
                }
            }
            else
            {
                var liveCtrl = devInfo?.Controllers.FirstOrDefault();
                if (liveCtrl != null)
                {
                    deviceDisplay = liveCtrl.displayName;
                    connState = seated ? RigConnectionState.SeatedConnected : RigConnectionState.StandbyConnected;
                }
                else
                {
                    InputDevice? matchingLive = null;
                    if (devInfo != null)
                    {
                        foreach (var dev in InputSystem.devices)
                        {
                            if (dev == null || IgnoredDevices.IsIgnored(dev)) continue;
                            if (devInfo.MatchesController(dev))
                            {
                                matchingLive = dev;
                                break;
                            }
                        }
                    }

                    if (matchingLive != null)
                    {
                        deviceDisplay = matchingLive.displayName;
                        connState = seated ? RigConnectionState.SeatedConnected : RigConnectionState.StandbyConnected;
                    }
                    else if (!string.IsNullOrWhiteSpace(rig?.LastKnownDeviceName))
                    {
                        deviceDisplay = $"{rig!.LastKnownDeviceName} (Unplugged)";
                        connState = seated ? RigConnectionState.SeatedDisconnected : RigConnectionState.Unplugged;
                    }
                    else
                    {
                        deviceDisplay = "No Controller Assigned";
                        connState = RigConnectionState.NeedsSetup;
                    }
                }
            }

            return new RigStatusSnapshot
            {
                ProfileId = profile.Id,
                RigName = rigName,
                GameMode = profile.GameMode,
                InstrumentFamily = InstrumentFamilyHelper.FromGameMode(profile.GameMode),
                HardwareKind = hwKind,
                ConnectionState = connState,
                DeviceDisplayName = deviceDisplay,
                ActiveAccountId = isExplicitGuest ? null : activeAcc?.Id,
                ActiveAccountName = isExplicitGuest
                    ? "Guest"
                    : (activeAcc?.DisplayName ?? lastAcc?.DisplayName ?? "Player 1"),
                LastAccountId = lastAcc?.Id,
                LastAccountName = lastAcc?.DisplayName ?? "Player 1",
                IsExplicitGuest = isExplicitGuest,
                IsSeated = seated,
                SeatIndex = seatIndex,
                LastUsedUtc = profile.LastUsed.Kind == DateTimeKind.Utc ? profile.LastUsed : profile.LastUsed.ToUniversalTime(),
                SortOrder = rig?.SortOrder ?? 100,
                IsPinned = rig?.IsPinned ?? true,
            };
        }

        public static List<RigStatusSnapshot> GetAllRigStatuses()
        {
            var list = new List<RigStatusSnapshot>();
            foreach (var profile in PlayerContainer.Profiles)
            {
                if (profile == null) continue;
                list.Add(BuildRigStatus(profile));
            }
            return list;
        }

        public static List<RigStatusSnapshot> GetRankedMainMenuRigs(int maxVisible, out int overflowCount)
        {
            var (visible, overflow) = RigProjectionEngine.RankRigsForStrip(GetAllRigStatuses(), maxVisible);
            overflowCount = overflow;
            return visible;
        }

        public static string FormatConnectionBadge(RigStatusSnapshot status) => status.ConnectionState switch
        {
            RigConnectionState.SeatedConnected => status.SeatIndex >= 0 ? $"Seat {status.SeatIndex + 1} · Ready" : "Seated",
            RigConnectionState.SeatedDisconnected => "Unplugged!",
            RigConnectionState.StandbyConnected => "Standby",
            RigConnectionState.Unplugged => "Unplugged",
            _ => "Setup",
        };

        // =========================================================================
        // ZERO-CONFIG AUTO-PROVISIONING & UNCLAIMED GAMEPAD PROMPT (DECISION #2)
        // =========================================================================

        public static void AutoProvisionUnclaimedHardware()
        {
            if (!AccountContainer.IsInitialized)
            {
                return;
            }

            try
            {
                foreach (var dev in InputSystem.devices)
                {
                    if (dev == null || !dev.enabled || IgnoredDevices.IsIgnored(dev)) continue;
                    TryAutoProvisionController(dev);
                }
            }
            catch (Exception ex)
            {
                YargLogger.LogWarning($"[RigService] Controller auto-provision skipped: {ex.Message}");
            }

            AutoProvisionUnclaimedMicrophonesAndRealGuitar();
        }

        private static bool IsDeviceClaimedByAnyRig(InputDevice device)
        {
            if (PlayerContainer.IsControllerTaken(device))
            {
                return true;
            }

            foreach (var profile in PlayerContainer.Profiles)
            {
                if (profile == null || profile.IsBot) continue;
                var devInfo = BindingsContainer.GetDeviceInfoForProfile(profile);
                if (devInfo != null && (devInfo.ContainsController(device) || devInfo.MatchesController(device)))
                {
                    return true;
                }
            }

            return false;
        }

        private static void TryAutoProvisionController(InputDevice device)
        {
            if (device is Keyboard or Mouse or Pen) return;
            if (_dismissedControllerKeys.Contains(BuildControllerSuppressionKey(device))) return;
            if (IsDeviceClaimedByAnyRig(device)) return;

            var family = LayoutHelper.InputDeviceToControllerFamily(device);
            var policy = RigProjectionEngine.ClassifyUnclaimedDevice(
                family.ToString(),
                device.displayName,
                isKeyboard: device is Keyboard,
                isMouse: device is Mouse,
                isRealToneCable: false,
                isNonBluetoothMic: false);

            if (policy != UnclaimedDevicePolicy.AutoProvisionRig)
            {
                return;
            }

            var typicalModes = BindingsContainer.GetTypicalGameModesForControllerFamily(family);
            var mode = typicalModes.Count > 0 ? typicalModes[0] : GameMode.FiveFretGuitar;
            var primary = ResolvePrimaryAccount();
            string rigName = RigProjectionEngine.DeriveRigName(null, mode, device.displayName);

            CreateAndLinkRig(rigName, mode, primary?.Id, device: device, seatImmediately: false);
            YargLogger.LogInfo($"[RigService] Auto-provisioned Rig '{rigName}' ({mode}) linked to '{primary?.DisplayName ?? "None"}'.");
        }

        private static void AutoProvisionUnclaimedMicrophonesAndRealGuitar()
        {
            if (!AccountContainer.IsInitialized)
            {
                return;
            }

            var primary = ResolvePrimaryAccount();

            // 1. Real Tone Cable auto-provisioning if physically present and no ProGuitar rig exists yet
            bool hasProGuitarRig = PlayerContainer.Profiles.Any(p => p != null && !p.IsBot && p.GameMode == GameMode.ProGuitar);
            if (!hasProGuitarRig && _cachedRgAutoConnected && !_dismissedRealGuitarAuto)
            {
                string rigName = string.IsNullOrWhiteSpace(_cachedRgAutoName) ? "Real Guitar Cable" : _cachedRgAutoName;
                CreateAndLinkRig(rigName, GameMode.ProGuitar, primary?.Id, realGuitarInput: RealGuitarInputs.AUTO, seatImmediately: false);
                YargLogger.LogInfo($"[RigService] Auto-provisioned Real Guitar Rig '{rigName}'.");
            }

            // 2. Non-Bluetooth USB Microphone auto-provisioning (up to MAX_SIMULTANEOUS_VOCALISTS = 2 physical Channel 0 mics)
            int existingVocalsRigCount = PlayerContainer.Profiles.Count(p =>
                p != null && !p.IsBot && DualVocalsRules.IsVocalMode(p.GameMode));

            if (existingVocalsRigCount < DualVocalsRules.MAX_SIMULTANEOUS_VOCALISTS)
            {
                foreach (var m in MicrophoneWatcher.Connected)
                {
                    if (existingVocalsRigCount >= DualVocalsRules.MAX_SIMULTANEOUS_VOCALISTS)
                    {
                        break;
                    }

                    // Only auto-provision primary physical endpoints (Channel 0); multi-channel XLR inputs (Channel >= 1)
                    // remain cleanly available in 1-click "+ Add Instrument" without cluttering single-mic setups.
                    if (m.Channel != 0 ||
                        string.IsNullOrWhiteSpace(m.DisplayName) ||
                        _dismissedMicIds.Contains(m.Id) ||
                        MicrophoneClaim.IsBluetoothHandsFreeDevice(m.DisplayName) ||
                        RealToneCable.IsCable(m.DisplayName))
                    {
                        continue;
                    }

                    string disambiguatedName = MicrophoneWatcher.GetDisambiguatedDisplayName(m);
                    if (_dismissedMicNames.Contains(disambiguatedName))
                    {
                        continue;
                    }

                    bool alreadyClaimed = PlayerContainer.Profiles.Any(p =>
                    {
                        if (p == null || p.IsBot) return false;
                        var di = BindingsContainer.GetDeviceInfoForProfile(p);
                        return di != null && (di.Microphones.Any(live => live.Id == m.Id) || di.HasSavedMicrophone(m.Id));
                    });
                    if (alreadyClaimed)
                    {
                        continue;
                    }

                    var prof = CreateAndLinkRig(disambiguatedName, GameMode.Vocals, primary?.Id, seatImmediately: false);
                    AccountContainer.UpdateRigDeviceName(prof.Id, disambiguatedName);
                    var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                    devInfo?.RememberMicrophone(m);
                    BindingsContainer.SaveBindings();
                    existingVocalsRigCount++;
                    YargLogger.LogInfo($"[RigService] Auto-provisioned Vocal Mic Rig '{disambiguatedName}'.");
                }
            }
        }

        public static List<DetectedUnconfiguredDevice> GetUnconfiguredDetectedDevices()
        {
            var results = new List<DetectedUnconfiguredDevice>();

            try
            {
                foreach (var dev in InputSystem.devices)
                {
                    if (dev == null || !dev.enabled || dev is Keyboard or Mouse or Pen || IgnoredDevices.IsIgnored(dev))
                    {
                        continue;
                    }
                    if (IsDeviceClaimedByAnyRig(dev)) continue;

                    var family = LayoutHelper.InputDeviceToControllerFamily(dev);
                    var modes = BindingsContainer.GetTypicalGameModesForControllerFamily(family);
                    var suggestedMode = modes.Count > 0 ? modes[0] : GameMode.FiveFretGuitar;
                    results.Add(new DetectedUnconfiguredDevice
                    {
                        DisplayName = dev.displayName,
                        Detail = family.ToString(),
                        Kind = family == ControllerFamily.Gamepad ? InstrumentHardwareKind.Gamepad : InstrumentHardwareKind.Controller,
                        SuggestedGameMode = suggestedMode,
                        Controller = dev,
                        IsAmbiguousGamepad = family == ControllerFamily.Gamepad,
                    });
                }
            }
            catch
            {
                // Ignore InputSystem unavailability during headless/shutdown transitions
            }

            foreach (var mic in MicrophoneWatcher.Connected)
            {
                if (MicrophoneClaim.IsBluetoothHandsFreeDevice(mic.DisplayName) || RealToneCable.IsCable(mic.DisplayName))
                {
                    continue;
                }

                bool claimed = PlayerContainer.Profiles.Any(p =>
                {
                    if (p == null || p.IsBot) return false;
                    var di = BindingsContainer.GetDeviceInfoForProfile(p);
                    return di != null && (di.Microphones.Any(m => m.Id == mic.Id) || di.HasSavedMicrophone(mic.Id));
                });
                if (claimed) continue;

                results.Add(new DetectedUnconfiguredDevice
                {
                    DisplayName = MicrophoneWatcher.GetDisambiguatedDisplayName(mic),
                    Detail = mic.ChannelCount > 1
                        ? $"Audio Interface Channel {mic.Channel + 1} of {mic.ChannelCount}"
                        : "USB / Interface Mic",
                    Kind = InstrumentHardwareKind.Microphone,
                    SuggestedGameMode = GameMode.Vocals,
                    Microphone = mic,
                });
            }

            RefreshRealGuitarPresenceCache(force: false);
            if (_cachedRgAutoConnected && !PlayerContainer.Profiles.Any(p => p != null && !p.IsBot && p.GameMode == GameMode.ProGuitar))
            {
                results.Add(new DetectedUnconfiguredDevice
                {
                    DisplayName = string.IsNullOrWhiteSpace(_cachedRgAutoName) ? "Real Tone Cable" : _cachedRgAutoName,
                    Detail = "Real Guitar Audio Input",
                    Kind = InstrumentHardwareKind.RealGuitarAudio,
                    SuggestedGameMode = GameMode.ProGuitar,
                    RealGuitarInputValue = RealGuitarInputs.AUTO,
                });
            }

            return results;
        }

        private static bool HandleUnclaimedDevice(InputDevice device)
        {
            if (device == null || device is Keyboard or Mouse or Pen || IgnoredDevices.IsIgnored(device))
            {
                return false;
            }

            if (_menuOnlySessionDeviceIds.Contains(device.deviceId))
            {
                return false;
            }

            // If an existing unseated Rig matches this device, seat it immediately!
            var matchingProfile = PlayerContainer.GetProfileForDevice(device);
            if (matchingProfile != null)
            {
                SeatRig(matchingProfile);
                ToastManager.ToastSuccess($"Joined: {matchingProfile.Name}");
                return true;
            }

            // Decision #2: Standard Xbox/PS Gamepads wait for Start press and ask Menu-Only vs Instrument Rig
            var family = LayoutHelper.InputDeviceToControllerFamily(device);
            var policy = RigProjectionEngine.ClassifyUnclaimedDevice(
                family.ToString(),
                device.displayName,
                isKeyboard: device is Keyboard,
                isMouse: device is Mouse,
                isRealToneCable: false,
                isNonBluetoothMic: false);

            if (policy == UnclaimedDevicePolicy.PromptGamepadOnStart &&
                !V3ModalSheet.IsOpen &&
                !_gamepadDialogShowing)
            {
                ShowGamepadOnboardingDialog(device);
                return true;
            }

            return false;
        }

        private static void ShowGamepadOnboardingDialog(InputDevice device)
        {
            _gamepadDialogShowing = true;
            var options = new List<V3ModalOption>
            {
                new(
                    "Use as Menu Controller Only",
                    subtitle: "Keep this gamepad out of the Instrument Rig strip for this session.",
                    iconName: "sports_esports",
                    onSelect: () =>
                    {
                        _menuOnlySessionDeviceIds.Add(device.deviceId);
                        _gamepadDialogShowing = false;
                        ToastManager.ToastInformation($"{device.displayName} set to Menu Navigation only.");
                    }),
                new(
                    "Set Up as 5-Fret / Instrument Rig",
                    subtitle: "Create and immediately seat a playable rig linked to this controller.",
                    iconName: "album",
                    badgeText: "Seat Now",
                    isHighlighted: true,
                    onSelect: () =>
                    {
                        _gamepadDialogShowing = false;
                        var primary = ResolvePrimaryAccount();
                        var prof = CreateAndLinkRig(device.displayName, GameMode.FiveFretGuitar, primary?.Id, device: device, seatImmediately: true);
                        var rigName = BuildRigStatus(prof).RigName;
                        ToastManager.ToastSuccess($"Created & seated '{rigName}'");
                        MenuManager.Instance?.Overshell?.OpenStageDock();
                    }),
                new(
                    "Open Instruments & Audio",
                    subtitle: "Configure instrument type, calibration, and button bindings manually.",
                    iconName: "tune",
                    onSelect: () =>
                    {
                        _gamepadDialogShowing = false;
                        MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.ProfileList);
                    }),
            };

            V3ModalSheet.ShowList(
                $"Controller Detected: {device.displayName}",
                "How should FretShift use this controller?",
                options,
                onCancel: () => _gamepadDialogShowing = false);
        }

        // =========================================================================
        // 1-CLICK SEAT, CREATE & PASS-THE-INSTRUMENT PLAYER SWAP
        // =========================================================================

        public static int CountSeatedLocalVocalists()
        {
            int count = 0;
            foreach (var p in PlayerContainer.Players)
            {
                if (p != null && DualVocalsRules.IsVocalMode(p.Profile.GameMode))
                {
                    count++;
                }
            }
            return count;
        }

        public static int CountActiveRemoteVocalists()
        {
            if (!YARG.Online.OnlineSessionManager.IsOnline)
            {
                return 0;
            }

            int count = 0;
            var remote = YARG.Online.OnlineSessionManager.GetRemoteSeats();
            for (int i = 0; i < remote.Count; i++)
            {
                if (YARG.Core.Networking.Session.OnlineHostController.IsVocalSeat(remote[i]))
                {
                    count++;
                }
            }
            return count;
        }

        public static bool CanSeatAnotherVocalist(YargProfile? candidateProfile = null)
        {
            bool alreadySeatedVocal = candidateProfile != null &&
                PlayerContainer.GetPlayerFromProfile(candidateProfile) != null &&
                DualVocalsRules.IsVocalMode(candidateProfile.GameMode);

            return DualVocalsRules.CanSeatVocalist(
                CountSeatedLocalVocalists(),
                CountActiveRemoteVocalists(),
                alreadySeatedVocal);
        }

        public static int GetSeatedVocalistOrdinal(YargProfile? profile)
        {
            if (profile == null || !DualVocalsRules.IsVocalMode(profile.GameMode))
            {
                return -1;
            }

            int ordinal = 0;
            foreach (var p in PlayerContainer.Players)
            {
                if (p == null || !DualVocalsRules.IsVocalMode(p.Profile.GameMode))
                {
                    continue;
                }

                if (p.Profile.Id == profile.Id)
                {
                    return ordinal;
                }
                ordinal++;
            }

            return -1;
        }

        public static void SyncVocalMicGateIfNeeded(YargProfile? profile)
        {
            if (profile == null || !DualVocalsRules.IsVocalMode(profile.GameMode))
            {
                return;
            }

            var (hasCustom, gateDbfs) = AccountContainer.GetRigMicGate(profile.Id);
            float? customCalDb = DualVocalsRules.ResolveCustomCalibratedThreshold(hasCustom, gateDbfs);

            var devInfo = PlayerContainer.GetPlayerFromProfile(profile)?.DeviceInfo
                ?? BindingsContainer.GetDeviceInfoForProfile(profile);
            if (devInfo == null)
            {
                return;
            }

            foreach (var mic in devInfo.Microphones)
            {
                if (mic != null)
                {
                    mic.CustomSensitivityDb = customCalDb;
                }
            }
        }

        public static YargPlayer? SeatRig(YargProfile rigProfile)
        {
            if (rigProfile == null) return null;
            var existing = PlayerContainer.GetPlayerFromProfile(rigProfile);
            if (existing != null)
            {
                SyncRealGuitarSettingIfNeeded(rigProfile);
                SyncVocalMicGateIfNeeded(rigProfile);
                return existing;
            }

            if (DualVocalsRules.IsVocalMode(rigProfile.GameMode) && !CanSeatAnotherVocalist(rigProfile))
            {
                ToastManager.ToastWarning(DualVocalsRules.MAX_VOCALISTS_TOAST);
                return null;
            }

            // Ensure rig remembers a player and projects their human feel before seating
            var rig = AccountContainer.GetInstrumentRig(rigProfile.Id);
            if (!AccountContainer.IsExplicitGuestOverride(rigProfile.Id) &&
                rig != null && rig.LastAccountId != Guid.Empty &&
                AccountContainer.GetAccount(rig.LastAccountId) != null)
            {
                AccountContainer.SetSessionAccount(rigProfile.Id, rig.LastAccountId, saveAsDefault: false);
            }

            AccountContainer.ProjectActivePlayerOntoProfile(rigProfile);
            var player = PlayerContainer.CreatePlayerFromProfile(rigProfile, resolveDevices: true);
            SyncRealGuitarSettingIfNeeded(rigProfile);
            SyncVocalMicGateIfNeeded(rigProfile);
            RigsChanged?.Invoke();
            return player;
        }

        /// <summary>
        /// Swaps which human Player (or Guest) holds a Hardware Rig in 1 click without touching
        /// physical USB/mic bindings or calling <see cref="PlayerContainer.SwapPlayerToProfile"/>.
        /// </summary>
        public static void SwapRigPlayer(
            Guid profileId,
            Guid? newAccountId,
            bool isExplicitGuest,
            bool persistLastUsed = true)
        {
            var rigProfile = PlayerContainer.GetProfileById(profileId);
            if (rigProfile == null)
            {
                return;
            }

            if (isExplicitGuest)
            {
                // Leave InstrumentRigs.LastAccountId intact so next boot returns to the main owner!
                AccountContainer.SetSessionAccount(profileId, null, saveAsDefault: false);
            }
            else if (newAccountId.HasValue && newAccountId.Value != Guid.Empty)
            {
                AccountContainer.SetSessionAccount(profileId, newAccountId.Value, saveAsDefault: false);
                if (persistLastUsed)
                {
                    AccountContainer.UpdateRigLastAccount(profileId, newAccountId.Value);
                }
            }

            AccountContainer.ProjectActivePlayerOntoProfile(rigProfile);
            var activePlayer = PlayerContainer.GetPlayerFromProfile(rigProfile);
            activePlayer?.RefreshPresets();

            PlayerContainer.NotifyProfileChanged(rigProfile);
            PlayerContainer.SaveProfiles();

            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Online.OnlineSessionManager.SyncLocalSeatsToSession();
            }

            RigsChanged?.Invoke();
        }

        /// <summary>
        /// Creates a new Configured Instrument Rig, always linked to a real Player Account
        /// (eliminating the unlinked "$0" Guest trap).
        /// </summary>
        public static YargProfile CreateAndLinkRig(
            string rigName,
            GameMode mode,
            Guid? accountId = null,
            InputDevice? device = null,
            string? realGuitarInput = null,
            bool seatImmediately = false)
        {
            var owner = accountId.HasValue && accountId.Value != Guid.Empty
                ? AccountContainer.GetAccount(accountId.Value)
                : ResolvePrimaryAccount();

            string cleanName = string.IsNullOrWhiteSpace(rigName)
                ? RigProjectionEngine.DeriveRigName(null, mode, device?.displayName)
                : rigName.Trim();

            var prof = new YargProfile
            {
                Name = PlayerContainer.GetUniqueProfileName(owner?.DisplayName ?? cleanName),
                GameMode = mode,
                CurrentInstrument = InstrumentFamilyHelper.DefaultInstrumentFor(mode),
                CurrentDifficulty = Difficulty.Medium,
                DifficultyFallback = Difficulty.Medium,
                NoteSpeed = 6f,
                HighwayLength = 1f,
            };

            if (DualVocalsRules.IsVocalMode(mode))
            {
                VocalProfileMigration.SelectVocals(prof);
                prof.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
            }

            PlayerContainer.AddProfile(prof);

            var rigRecord = new InstrumentRigRecord
            {
                ProfileId = prof.Id,
                RigName = cleanName,
                HardwareKind = (int) RigProjectionEngine.InferHardwareKind(mode, device?.displayName),
                LastKnownDeviceName = device?.displayName ?? string.Empty,
                RealGuitarInputValue = realGuitarInput ?? string.Empty,
                LastAccountId = owner?.Id ?? Guid.Empty,
                IsPinned = true,
                SortOrder = AccountContainer.GetAllInstrumentRigs().Count,
                UpdatedAt = DateTime.UtcNow,
            };
            AccountContainer.UpsertInstrumentRig(rigRecord);

            if (owner != null)
            {
                AccountContainer.SetSessionAccount(prof.Id, owner.Id, saveAsDefault: true);
                AccountContainer.ProjectActivePlayerOntoProfile(prof);
            }

            ClearSuppressionForDevice(device, realGuitarInput: realGuitarInput, mode: mode);
            if (device != null)
            {
                var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                devInfo?.AddController(device);
                BindingsContainer.SaveBindings();
            }

            PlayerContainer.SaveProfiles();

            if (seatImmediately)
            {
                SeatRig(prof);
            }

            RigsChanged?.Invoke();
            return prof;
        }

        public static void SyncRealGuitarSettingIfNeeded(YargProfile profile)
        {
            if (profile.GameMode != GameMode.ProGuitar || SettingsManager.Settings == null)
            {
                return;
            }

            var rig = AccountContainer.GetInstrumentRig(profile.Id);
            if (rig != null && !string.IsNullOrWhiteSpace(rig.RealGuitarInputValue))
            {
                if (!string.Equals(SettingsManager.Settings.RealGuitarInput.Value, rig.RealGuitarInputValue, StringComparison.Ordinal))
                {
                    SettingsManager.Settings.RealGuitarInput.Value = rig.RealGuitarInputValue;
                    SettingsManager.SaveSettings();
                }
            }
        }

        public static PlayerAccountRecord? ResolvePrimaryAccount()
        {
            var all = AccountContainer.GetAllAccounts();
            if (all.Count == 0)
            {
                return null;
            }

            return all
                .OrderByDescending(a => a.LifetimeCurrencyEarned)
                .ThenBy(a => a.CreatedAt)
                .FirstOrDefault();
        }
    }
}
