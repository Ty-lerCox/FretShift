#nullable enable
using System;
using System.Globalization;

namespace YARG.Gameplay.HUD
{
    /// <summary>
    /// Pure, Unity-decoupled rules for Pause Menu legacy visual suppression,
    /// RB3/RB4 Multiplayer-Only Over-the-Track Overshell gating, and live Note Speed stepping.
    /// </summary>
    public static class GameplayOvershellRules
    {
        // Must match PauseMenuManager.Menu enum integer values
        public const int MENU_NONE             = 0;
        public const int MENU_QUICK_PLAY_PAUSE = 1;
        public const int MENU_PRACTICE_PAUSE   = 2;
        public const int MENU_SELECT_SECTIONS  = 3;
        public const int MENU_REPLAY_PAUSE     = 4;
        public const int MENU_QUICK_SETTINGS   = 5;
        public const int MENU_SETTINGS_MENU    = 6;
        public const int MENU_SETLIST_PAUSE    = 7;
        public const int MENU_FAIL_PAUSE       = 8;

        public const float MIN_NOTE_SPEED     = 1.0f;
        public const float MAX_NOTE_SPEED     = 15.0f;
        public const float NOTE_SPEED_STEP    = 0.5f;
        public const float DEFAULT_NOTE_SPEED = 6.0f;

        /// <summary>
        /// Returns true when the top pause stack menu is rendered by a FretShift V3 10-foot overlay
        /// (<c>PauseHud10FtOverlay</c> or <c>PracticeStudio10FtOverlay</c>), requiring the underlying
        /// legacy <c>PauseMenuManager</c> visuals to stay completely hidden.
        /// </summary>
        public static bool UsesV3PauseOverlay(int topMenuId)
        {
            return topMenuId is MENU_QUICK_PLAY_PAUSE
                or MENU_PRACTICE_PAUSE
                or MENU_SETLIST_PAUSE
                or MENU_SELECT_SECTIONS;
        }

        /// <summary>
        /// Returns true when legacy <c>PauseMenuManager</c> visuals (<c>CanvasGroup</c> alpha/raycasts)
        /// should be visible (e.g. <c>QuickSettings</c>, <c>SettingsMenu</c>, <c>FailPause</c>, <c>ReplayPause</c>,
        /// or default reset state when all menus pop).
        /// </summary>
        public static bool ShouldShowLegacyPauseVisuals(int topMenuId)
        {
            return !UsesV3PauseOverlay(topMenuId);
        }

        /// <summary>
        /// Single source of truth for whether tapping Start opens a player's non-pausing RB3/RB4
        /// Over-the-Track Overshell instead of pausing the entire song immediately.
        /// Active only in Multiplayer (2+ non-bot players locally, or any Online Co-Op session),
        /// and disabled in Replays, Practice Mode, and after song failure.
        /// </summary>
        public static bool IsMultiplayerOvershellActive(
            bool isReplay,
            bool isPractice,
            bool playerHasFailed,
            bool isOnline,
            int humanPlayerCount)
        {
            return !isReplay &&
                !isPractice &&
                !playerHasFailed &&
                (isOnline || humanPlayerCount > 1);
        }

        public static bool CanDropOutLocal(
            int localActivePlayerCount,
            bool isOnline,
            bool isReplay,
            bool isPractice,
            bool playingAShow)
        {
            return localActivePlayerCount > 1 &&
                !isOnline &&
                !isReplay &&
                !isPractice &&
                !playingAShow;
        }

        /// <summary>
        /// Mid-song difficulty splicing is supported in local multiplayer Quickplay/Setlists,
        /// and guarded in Online Co-Op because remote visual highways replay 30 Hz raw GameInput
        /// streams against each seat's start-barrier chart difficulty and star thresholds.
        /// </summary>
        public static bool CanChangeDifficultyInOvershell(
            bool isOnline,
            bool isReplay,
            bool isPractice)
        {
            return !isOnline && !isReplay && !isPractice;
        }

        public static string ResolvePauseActionLabel(bool isOnlineClient)
        {
            return isOnlineClient ? "Request Band Pause" : "Pause Song";
        }

        public static string? ResolveDropOutOrLeaveLabel(bool canDropOutLocal, bool isOnlineClient)
        {
            if (isOnlineClient)
            {
                return "Leave Band";
            }

            if (canDropOutLocal)
            {
                return "Drop Out";
            }

            return null;
        }

        public static float ClampNoteSpeed(float speed)
        {
            if (float.IsNaN(speed) || float.IsInfinity(speed))
            {
                return DEFAULT_NOTE_SPEED;
            }

            float rounded = (float) Math.Round(speed * 20.0, MidpointRounding.AwayFromZero) / 20f;
            return Math.Clamp(rounded, MIN_NOTE_SPEED, MAX_NOTE_SPEED);
        }

        public static float StepNoteSpeed(float currentSpeed, int stepDelta)
        {
            float baseSpeed = ClampNoteSpeed(currentSpeed);
            return ClampNoteSpeed(baseSpeed + (stepDelta * NOTE_SPEED_STEP));
        }

        public static string FormatNoteSpeedValue(float speed)
        {
            float clamped = ClampNoteSpeed(speed);
            bool isTenth = Math.Abs((clamped * 10f) - Math.Round(clamped * 10f)) < 0.01f;
            return clamped.ToString(isTenth ? "0.0" : "0.##", CultureInfo.InvariantCulture);
        }

        public static string FormatNoteSpeedLabel(float speed)
        {
            return $"Note Speed: {FormatNoteSpeedValue(speed)}";
        }
    }
}
