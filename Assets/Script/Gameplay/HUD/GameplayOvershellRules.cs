#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using YARG.Core;

namespace YARG.Gameplay.HUD
{
    /// <summary>
    /// Pure, Unity-decoupled rules for Pause Menu legacy visual suppression,
    /// RB3/RB3DX Local vs. Online Overshell pause semantics, instrument option labels,
    /// live No-Fail/Calibration/Volume stepping, and Note Speed stepping.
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

        // Must match FailMeter.cs NoFailMode enum integer values
        public const int NO_FAIL_OFF      = 0;
        public const int NO_FAIL_ON       = 1;
        public const int NO_FAIL_NO_METER = 2;

        public const float MIN_NOTE_SPEED     = 1.0f;
        public const float MAX_NOTE_SPEED     = 15.0f;
        public const float NOTE_SPEED_STEP    = 0.5f;
        public const float DEFAULT_NOTE_SPEED = 6.0f;

        public const int CALIBRATION_STEP_MS = 5;
        public const int MIN_CALIBRATION_MS  = -500;
        public const int MAX_CALIBRATION_MS  = 500;

        public const float VOLUME_STEP = 0.10f;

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
        /// Single source of truth for whether tapping Start opens a player's RB3/RB3DX
        /// Over-the-Track Overshell instead of pushing the full-screen Solo pause sheet.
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

        /// <summary>
        /// Classic RB3 pause-on-open applies ONLY in Local Multiplayer when <c>PauseOnMenuOpen</c> is enabled.
        /// Online Co-Op track and vocal overshells NEVER pause the live band stream.
        /// </summary>
        public static bool ShouldPauseOnOvershellOpen(bool isOnline, bool pauseOnMenuOpenSetting)
        {
            return !isOnline && pauseOnMenuOpenSetting;
        }

        /// <summary>
        /// Top-level <c>Pause Song</c> row is shown ONLY in Local Multiplayer when <c>PauseOnMenuOpen</c> is Off.
        /// Online Co-Op removes <c>Pause Song</c> and <c>Request Band Pause</c> from track overshells completely.
        /// </summary>
        public static bool ShouldShowPauseSongAction(bool isOnline, bool pauseOnMenuOpenSetting)
        {
            return !isOnline && !pauseOnMenuOpenSetting;
        }

        /// <summary>
        /// In Online Co-Op, a Guest pressing Escape opens their own non-pausing personal overshell
        /// instead of requesting a global band pause.
        /// </summary>
        public static bool ShouldGuestEscapeOpenOvershell(
            bool isOnline,
            bool isOnlineClient,
            bool isReplay,
            bool isPractice,
            bool playerHasFailed)
        {
            return isOnline && isOnlineClient && !isReplay && !isPractice && !playerHasFailed;
        }

        public static bool CanRestartInOvershell(bool isOnline, bool isOnlineHost, bool isReplay)
        {
            return !isReplay && (!isOnline || isOnlineHost);
        }

        public static bool CanExitToLibraryInOvershell(bool isOnline, bool isOnlineHost)
        {
            return !isOnline || isOnlineHost;
        }

        public static bool RequiresBandActionConfirm(bool isOnline, bool isOnlineHost)
        {
            return isOnline && isOnlineHost;
        }

        public static string ResolveExitToLibraryLabel(bool isOnline, bool isOnlineHost)
        {
            return isOnline && isOnlineHost ? "Return Band to Lobby" : "Back to Music Library";
        }

        public static string ResolveRestartLabel(bool isOnline, bool isOnlineHost)
        {
            return isOnline && isOnlineHost ? "Restart Band Song" : "Restart";
        }

        public static bool CanToggleNoFailInOvershell(
            bool isOnline,
            bool isReplay,
            bool isPractice,
            bool tourForcingFail)
        {
            return !isOnline && !isReplay && !isPractice && !tourForcingFail;
        }

        public static bool CanEscalateToStudioPause(bool isOnline, bool isReplay)
        {
            return !isOnline && !isReplay;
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
            return "Pause Song";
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

        public static string ResolveInstrumentOptionsLabel(GameMode mode, Instrument instrument)
        {
            if (mode == GameMode.ProGuitar)
            {
                return instrument is Instrument.ProBass_17Fret or Instrument.ProBass_22Fret
                    ? "Real Bass Options"
                    : "Real Guitar Options";
            }

            if (mode == GameMode.ProKeys ||
                instrument is Instrument.ProKeys or Instrument.Keys or Instrument.SixLaneKeys)
            {
                return "Keys Options";
            }

            if (mode is GameMode.Vocals or GameMode.PartyVocals)
            {
                return "Vocal Options";
            }

            if (mode is GameMode.FourLaneDrums or GameMode.FiveLaneDrums or GameMode.EliteDrums)
            {
                return "Drum Options";
            }

            if (instrument is Instrument.FiveFretBass or Instrument.SixFretBass)
            {
                return "Bass Options";
            }

            return "Guitar Options";
        }

        /// <summary>
        /// Deterministic RB3/RB3DX root menu action order across Local (Paused or Live) and Online (Host or Guest).
        /// </summary>
        public static IReadOnlyList<string> GetRootActionIds(
            bool isOnline,
            bool isOnlineHost,
            bool isOnlineClient,
            bool pauseOnMenuOpenSetting,
            bool isReplay,
            bool canChangeDifficulty,
            bool canDropOutLocal)
        {
            var ids = new List<string>(7)
            {
                "resume",
            };

            if (ShouldShowPauseSongAction(isOnline, pauseOnMenuOpenSetting))
            {
                ids.Add("pause_song");
            }

            if (CanRestartInOvershell(isOnline, isOnlineHost, isReplay))
            {
                ids.Add("restart");
            }

            if (canChangeDifficulty)
            {
                ids.Add("change_difficulty");
            }

            ids.Add("options");

            if (CanExitToLibraryInOvershell(isOnline, isOnlineHost))
            {
                ids.Add("exit_library");
            }

            if (!string.IsNullOrEmpty(ResolveDropOutOrLeaveLabel(canDropOutLocal, isOnlineClient)))
            {
                ids.Add("drop_or_leave");
            }

            return ids;
        }

        /// <summary>
        /// Cycles No-Fail in RB3-friendly order: Off (0) -> On Hide Meter (2) -> On Keep Meter (1) -> Off (0).
        /// </summary>
        public static int StepNoFailMode(int currentMode, int stepDelta)
        {
            int idx = currentMode switch
            {
                NO_FAIL_NO_METER => 1,
                NO_FAIL_ON       => 2,
                _                => 0,
            };

            int dir = stepDelta < 0 ? -1 : 1;
            int nextIdx = (idx + dir + 3) % 3;
            return nextIdx switch
            {
                1 => NO_FAIL_NO_METER,
                2 => NO_FAIL_ON,
                _ => NO_FAIL_OFF,
            };
        }

        public static string FormatNoFailValue(int mode, bool lockedByTour, bool lockedByOnline)
        {
            if (lockedByTour)
            {
                return "Locked (Wager)";
            }

            if (lockedByOnline)
            {
                return mode == NO_FAIL_OFF ? "Off (Lobby)" : "On (Lobby)";
            }

            return mode switch
            {
                NO_FAIL_NO_METER => "On (Hide Meter)",
                NO_FAIL_ON       => "On (Keep Meter)",
                _                => "Off",
            };
        }

        public static string FormatNoFailLabel(int mode, bool lockedByTour, bool lockedByOnline)
        {
            return $"No-Fail: {FormatNoFailValue(mode, lockedByTour, lockedByOnline)}";
        }

        public static int StepCalibrationMs(int currentMs, int stepDelta, int stepSize = CALIBRATION_STEP_MS)
        {
            int clamped = Math.Clamp(currentMs + (stepDelta * stepSize), MIN_CALIBRATION_MS, MAX_CALIBRATION_MS);
            return clamped;
        }

        public static string FormatOffsetMs(int ms)
        {
            if (ms == 0)
            {
                return "0 ms";
            }

            return ms > 0 ? $"+{ms} ms" : $"{ms} ms";
        }

        public static float StepVolume(float current, int stepDelta, float max = 1f, float step = VOLUME_STEP)
        {
            if (float.IsNaN(current) || float.IsInfinity(current))
            {
                current = 1f;
            }

            float raw = current + (stepDelta * step);
            float snapped = (float) Math.Round(raw * 20.0, MidpointRounding.AwayFromZero) / 20f;
            return Math.Clamp(snapped, 0f, max);
        }

        public static string FormatPercent(float volume)
        {
            if (float.IsNaN(volume) || float.IsInfinity(volume))
            {
                return "0%";
            }

            int pct = (int) Math.Round(Math.Clamp(volume, 0f, 2f) * 100.0, MidpointRounding.AwayFromZero);
            return $"{pct}%";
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
