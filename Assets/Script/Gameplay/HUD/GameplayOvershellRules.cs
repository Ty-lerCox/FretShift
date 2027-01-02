#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using YARG.Core;
using YARG.Core.Chart;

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
                or MENU_SELECT_SECTIONS
                or MENU_FAIL_PAUSE;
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

        // =====================================================================
        // RB3DX Vocal Scroll Speed (3000 ms slowest .. 2300 ms default .. 1700 ms fastest)
        // =====================================================================

        public const int DEFAULT_VOCAL_SCROLL_SPEED_MS = 2300;

        public static readonly int[] VocalScrollSpeedPresetsMs =
        {
            3000, 2750, 2600, 2450, 2300, 2150, 2000, 1850, 1700
        };

        public static int GetVocalScrollSpeedPresetIndex(int ms)
        {
            if (ms <= 0)
            {
                return 4; // 2300 (Default)
            }

            int bestIdx = 4;
            int bestDist = int.MaxValue;
            for (int i = 0; i < VocalScrollSpeedPresetsMs.Length; i++)
            {
                int dist = Math.Abs(VocalScrollSpeedPresetsMs[i] - ms);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }

        public static int NormalizeVocalScrollSpeedMs(int ms)
        {
            return VocalScrollSpeedPresetsMs[GetVocalScrollSpeedPresetIndex(ms)];
        }

        /// <summary>
        /// Steps through RB3DX vocal scroll speed presets where <c>+1</c> moves faster (lower ms)
        /// and <c>-1</c> moves slower (higher ms).
        /// </summary>
        public static int StepVocalScrollSpeedMs(int currentMs, int stepDelta)
        {
            int idx = GetVocalScrollSpeedPresetIndex(currentMs);
            int nextIdx = Math.Clamp(idx + stepDelta, 0, VocalScrollSpeedPresetsMs.Length - 1);
            return VocalScrollSpeedPresetsMs[nextIdx];
        }

        public static float GetVocalScrollSpeedScale(int ms)
        {
            int normalized = NormalizeVocalScrollSpeedMs(ms);
            return (float) DEFAULT_VOCAL_SCROLL_SPEED_MS / normalized;
        }

        public static string FormatVocalScrollSpeedValue(int ms)
        {
            int normalized = NormalizeVocalScrollSpeedMs(ms);
            return normalized switch
            {
                3000 => "3000 (Slowest)",
                2300 => "2300 (Normal)",
                1700 => "1700 (Fastest)",
                _ => normalized.ToString(CultureInfo.InvariantCulture),
            };
        }

        public static string FormatVocalScrollSpeedShortValue(int ms)
        {
            return NormalizeVocalScrollSpeedMs(ms).ToString(CultureInfo.InvariantCulture);
        }

        public static string FormatVocalScrollSpeedLabel(int ms)
        {
            return $"Scroll Speed: {FormatVocalScrollSpeedValue(ms)}";
        }

        // =====================================================================
        // Vocal Phrase Rating Callouts (99% vs 100% Perfect! + Double / Triple)
        // =====================================================================

        /// <summary>
        /// Clamps a normalized phrase hit ratio (<c>0..1+</c>) to a HUD percentage (<c>0..100</c>),
        /// guaranteeing any ratio strictly below <c>1.0</c> caps at <c>99.9%</c> so <c>{0:0.0}%</c>
        /// never rounds a near-miss or sub-100% phrase up to <c>"100.0%"</c>.
        /// </summary>
        public static float ClampVocalDisplayPercent(double normalizedHitRatio)
        {
            if (double.IsNaN(normalizedHitRatio) || normalizedHitRatio <= 0.0)
            {
                return 0f;
            }

            if (normalizedHitRatio >= 1.0)
            {
                return 100f;
            }

            float raw = (float) (normalizedHitRatio * 100.0);
            return Math.Clamp(Math.Min(raw, 99.9f), 0f, 99.9f);
        }

        public static string GetVocalPerformanceKey(double normalizedHitRatio)
        {
            return normalizedHitRatio switch
            {
                >= 1.00 => "Perfect",
                >= 0.90 => "Awesome",
                >= 0.80 => "Strong",
                >= 0.70 => "Good",
                >= 0.60 => "Okay",
                >= 0.10 => "Messy",
                _ => "Awful",
            };
        }

        public static string EvaluateHarmonyPhraseCalloutKey(IReadOnlyList<double> partRatios)
        {
            if (partRatios == null || partRatios.Count == 0)
            {
                return "Awful";
            }

            int perfectCount = 0;
            int awesomeCount = 0;
            double bestRatio = 0.0;

            for (int i = 0; i < partRatios.Count; i++)
            {
                double r = partRatios[i];
                if (r > bestRatio)
                {
                    bestRatio = r;
                }

                if (r >= 1.0)
                {
                    perfectCount++;
                    awesomeCount++;
                }
                else if (r >= 0.90)
                {
                    awesomeCount++;
                }
            }

            if (perfectCount >= 3) return "TriplePerfect";
            if (awesomeCount >= 3) return "TripleAwesome";
            if (perfectCount == 2) return "DoublePerfect";
            if (awesomeCount == 2) return "DoubleAwesome";
            if (perfectCount == 1) return "Perfect";
            if (awesomeCount == 1) return "Awesome";
            return GetVocalPerformanceKey(bestRatio);
        }

        // =====================================================================
        // Harmony 2 / Harmony 3 Combined-Lane Duplicate Lyric Suppression
        // =====================================================================

        public static string NormalizeLyricForHarmonyComparison(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            Span<char> buf = stackalloc char[text.Length];
            int len = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsLetterOrDigit(c))
                {
                    buf[len++] = char.ToLowerInvariant(c);
                }
            }
            return len == 0 ? string.Empty : new string(buf[..len]);
        }

        /// <summary>
        /// Identifies <c>HARM3</c> (<paramref name="harm3"/>) <see cref="LyricEvent"/>s that are redundant
        /// in combined 2-lane harmony mode because <c>HARM2</c> (<paramref name="harm2"/>) sings the exact
        /// same lyric syllable at the same note timing and duration.
        /// </summary>
        public static HashSet<LyricEvent> BuildSuppressedCombinedHarm3Lyrics(VocalsPart? harm2, VocalsPart? harm3)
        {
            var suppressed = new HashSet<LyricEvent>();
            if (harm2?.NotePhrases == null || harm3?.NotePhrases == null)
            {
                return suppressed;
            }

            const double TIME_TOLERANCE_SEC = 0.14;
            const double DURATION_TOLERANCE_SEC = 0.22;

            var h2Entries = new List<(LyricEvent Lyric, string Norm, double Time, double NoteDur)>();
            for (int p = 0; p < harm2.NotePhrases.Count; p++)
            {
                var phrase = harm2.NotePhrases[p];
                if (phrase == null) continue;
                for (int l = 0; l < phrase.Lyrics.Count; l++)
                {
                    var lyr = phrase.Lyrics[l];
                    if (lyr == null) continue;
                    string norm = NormalizeLyricForHarmonyComparison(lyr.Text);
                    if (string.IsNullOrEmpty(norm)) continue;
                    double dur = FindClosestVocalNoteDuration(phrase, lyr.Time);
                    h2Entries.Add((lyr, norm, lyr.Time, dur));
                }
            }

            if (h2Entries.Count == 0)
            {
                return suppressed;
            }

            for (int p = 0; p < harm3.NotePhrases.Count; p++)
            {
                var phrase = harm3.NotePhrases[p];
                if (phrase == null) continue;
                for (int l = 0; l < phrase.Lyrics.Count; l++)
                {
                    var lyr3 = phrase.Lyrics[l];
                    if (lyr3 == null) continue;
                    string norm3 = NormalizeLyricForHarmonyComparison(lyr3.Text);
                    if (string.IsNullOrEmpty(norm3)) continue;
                    double dur3 = FindClosestVocalNoteDuration(phrase, lyr3.Time);

                    for (int i = 0; i < h2Entries.Count; i++)
                    {
                        var e2 = h2Entries[i];
                        if (Math.Abs(e2.Time - lyr3.Time) > TIME_TOLERANCE_SEC)
                        {
                            continue;
                        }

                        if (!string.Equals(e2.Norm, norm3, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        bool bothHaveNotes = e2.NoteDur >= 0.0 && dur3 >= 0.0;
                        if (!bothHaveNotes || Math.Abs(e2.NoteDur - dur3) <= DURATION_TOLERANCE_SEC)
                        {
                            suppressed.Add(lyr3);
                            break;
                        }
                    }
                }
            }

            return suppressed;
        }

        private static double FindClosestVocalNoteDuration(VocalsPhrase phrase, double lyricTime)
        {
            var children = phrase.PhraseParentNote?.ChildNotes;
            if (children == null || children.Count == 0)
            {
                return -1.0;
            }

            double bestDist = double.MaxValue;
            double bestDur = -1.0;
            for (int i = 0; i < children.Count; i++)
            {
                var n = children[i];
                if (n.IsPercussion) continue;
                double dist = Math.Abs(n.Time - lyricTime);
                if (dist <= 0.14 && dist < bestDist)
                {
                    bestDist = dist;
                    bestDur = n.TotalTimeLength;
                }
            }
            return bestDur;
        }
    }
}
