using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using YARG.Core.Audio;
using YARG.Core.Engine.Vocals;
using YARG.Core.Logging;
using YARG.Input.Bindings;
using YARG.Player;

namespace YARG.Input
{
    internal enum MicrophoneClaimResult
    {
        Claimed,
        AlreadyHeld,
        LimitReached,
        Failed,
    }

    /// <summary>
    /// Gives a connected microphone to a player, taking it from whoever holds it or has it saved.
    /// Provides both synchronous and non-blocking async claims plus Bluetooth HFP detection.
    /// </summary>
    internal static class MicrophoneClaim
    {
        /// <summary>
        /// Returns true for Windows Bluetooth Hands-Free Profile (HFP/SCO) microphone endpoints
        /// (e.g. "Headset (Pixel Buds Pro)", "Hands-Free AG Audio"), which can block WASAPI/BASS
        /// capture startup for ~5 seconds on the calling thread.
        /// </summary>
        public static bool IsBluetoothHandsFreeDevice(string? displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName))
            {
                return false;
            }

            return displayName.IndexOf("Headset (", StringComparison.OrdinalIgnoreCase) >= 0
                || displayName.IndexOf("Hands-Free", StringComparison.OrdinalIgnoreCase) >= 0
                || displayName.IndexOf("Hands Free", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static MicrophoneClaimResult TryClaim(YargPlayer player, InputDeviceInfo device, bool matchSavedBinding)
        {
            var claimant = PlayerContainer.GetMicrophoneUser(device, matchSavedBinding, out var claimedMic);
            bool playerHoldsIt = claimant == player && claimedMic != null;
            if (playerHoldsIt)
            {
                return MicrophoneClaimResult.AlreadyHeld;
            }

            if (IsAtLimit(player, device.Id))
            {
                return MicrophoneClaimResult.LimitReached;
            }

            if (claimedMic != null)
            {
                return claimant.DeviceInfo.TransferMicrophoneTo(claimedMic, player.DeviceInfo, matchSavedBinding)
                    ? MicrophoneClaimResult.Claimed
                    : MicrophoneClaimResult.Failed;
            }

            var created = GlobalAudioHandler.CreateInputDevice(device);
            if (created is null)
            {
                YargLogger.LogFormatWarning("Failed to initialize microphone `{0}`.", device.DisplayName);
                return MicrophoneClaimResult.Failed;
            }

            if (claimant != null)
            {
                var savedBinding = claimant.DeviceInfo.UnresolvedMicrophones.FirstOrDefault(saved => saved.Id == device.Id);
                if (savedBinding != null)
                {
                    claimant.DeviceInfo.RemoveMicrophone(savedBinding);
                }
            }

            player.DeviceInfo.AddMicrophone(created, matchSavedBinding);
            return MicrophoneClaimResult.Claimed;
        }

        /// <summary>
        /// Non-blocking async claim that opens the native BASS/WASAPI recording device off the Unity
        /// main thread via <see cref="GlobalAudioHandler.CreateInputDeviceAsync"/>, eliminating the
        /// 5-second main-thread freeze on slow Bluetooth or virtual audio endpoints.
        /// </summary>
        public static async UniTask<MicrophoneClaimResult> TryClaimAsync(
            YargPlayer player,
            InputDeviceInfo device,
            bool matchSavedBinding)
        {
            if (player == null || player.DeviceInfo == null)
            {
                return MicrophoneClaimResult.Failed;
            }

            var claimant = PlayerContainer.GetMicrophoneUser(device, matchSavedBinding, out var claimedMic);
            if (claimant == player && claimedMic != null)
            {
                return MicrophoneClaimResult.AlreadyHeld;
            }

            if (IsAtLimit(player, device.Id))
            {
                return MicrophoneClaimResult.LimitReached;
            }

            if (claimedMic != null)
            {
                return claimant.DeviceInfo.TransferMicrophoneTo(claimedMic, player.DeviceInfo, matchSavedBinding)
                    ? MicrophoneClaimResult.Claimed
                    : MicrophoneClaimResult.Failed;
            }

            MicDevice? created = null;
            try
            {
                created = await GlobalAudioHandler.CreateInputDeviceAsync(device);
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, $"Async microphone initialization failed for `{device.DisplayName}`");
            }

            await UniTask.SwitchToMainThread();

            if (created is null)
            {
                YargLogger.LogFormatWarning("Failed to initialize microphone `{0}`.", device.DisplayName);
                return MicrophoneClaimResult.Failed;
            }

            // Re-validate player & ownership after returning to main thread
            if (player.DeviceInfo == null || !PlayerContainer.Players.Contains(player) || IsAtLimit(player, device.Id))
            {
                created.Dispose();
                return MicrophoneClaimResult.Failed;
            }

            var currentClaimant = PlayerContainer.GetMicrophoneUser(device, matchSavedBinding, out var liveMic);
            if (liveMic != null)
            {
                created.Dispose();
                if (currentClaimant == player)
                {
                    return MicrophoneClaimResult.AlreadyHeld;
                }
                return currentClaimant.DeviceInfo.TransferMicrophoneTo(liveMic, player.DeviceInfo, matchSavedBinding)
                    ? MicrophoneClaimResult.Claimed
                    : MicrophoneClaimResult.Failed;
            }

            if (currentClaimant != null)
            {
                var savedBinding = currentClaimant.DeviceInfo.UnresolvedMicrophones.FirstOrDefault(saved => saved.Id == device.Id);
                if (savedBinding != null)
                {
                    currentClaimant.DeviceInfo.RemoveMicrophone(savedBinding);
                }
            }

            player.DeviceInfo.AddMicrophone(created, matchSavedBinding);
            return MicrophoneClaimResult.Claimed;
        }

        public static bool IsAtLimit(YargPlayer player, MicId id)
        {
            var deviceInfo = player.DeviceInfo;
            return PlayerDeviceInfo.UsesIndependentMicrophones(player.Profile) &&
                deviceInfo.MicrophoneCount >= VocalsEngineParameters.MAX_PARTY_MIC_COUNT &&
                !deviceInfo.HasSavedMicrophone(id);
        }
    }
}
