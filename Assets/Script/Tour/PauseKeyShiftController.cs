#nullable enable
using System;
using System.Collections.Generic;

namespace YARG.Tour
{
    /// <summary>
    /// Pure C# controller for Pause Menu live Runtime Key Shift staging (<c>-6..+6 st</c>),
    /// "Apply Key &amp; Restart" commit, Resume sync, and Active Tour Gig session preservation
    /// across mid-song key-change restarts.
    /// </summary>
    public sealed class PauseKeyShiftController
    {
        public const int MIN_SEMITONES = -6;
        public const int MAX_SEMITONES = 6;

        public int ActiveSemitones { get; private set; }
        public int PendingSemitones { get; private set; }
        public bool ActiveSmartCapo { get; private set; } = true;
        public bool PendingSmartCapo { get; private set; } = true;
        public bool HasPendingKeyChange => PendingSemitones != ActiveSemitones;
        public bool HasPendingCapoChange => PendingSmartCapo != ActiveSmartCapo;
        public bool HasPendingChange => HasPendingKeyChange || HasPendingCapoChange;

        public void Reset(int activeSemitones, bool activeSmartCapo = true)
        {
            int clamped = Math.Clamp(activeSemitones, MIN_SEMITONES, MAX_SEMITONES);
            ActiveSemitones = clamped;
            PendingSemitones = clamped;
            ActiveSmartCapo = activeSmartCapo;
            PendingSmartCapo = activeSmartCapo;
        }

        public bool SetPendingSmartCapo(bool smartCapoSubtraction)
        {
            PendingSmartCapo = smartCapoSubtraction;
            return PendingSmartCapo;
        }

        public bool TogglePendingSmartCapo()
        {
            PendingSmartCapo = !PendingSmartCapo;
            return PendingSmartCapo;
        }

        public int StepPending(int delta)
        {
            PendingSemitones = Math.Clamp(PendingSemitones + delta, MIN_SEMITONES, MAX_SEMITONES);
            return PendingSemitones;
        }

        public int SetPending(int semitones)
        {
            PendingSemitones = Math.Clamp(semitones, MIN_SEMITONES, MAX_SEMITONES);
            return PendingSemitones;
        }

        public static string FormatShortSemitones(int semitones)
        {
            int clamped = Math.Clamp(semitones, MIN_SEMITONES, MAX_SEMITONES);
            return clamped == 0 ? "0 ST" : $"{clamped:+#;-#;0} ST";
        }

        public string FormatCurrentVsPendingSummary()
        {
            if (!HasPendingChange)
            {
                return ActiveSemitones == 0
                    ? "Active: Original Key (0 st) · Adjust -/+ to shift"
                    : $"Active: {ActiveSemitones:+#;-#;0} st · Adjust -/+ to shift";
            }

            string curr = ActiveSemitones == 0 ? "0 st" : $"{ActiveSemitones:+#;-#;0} st";
            string next = PendingSemitones == 0 ? "0 st (Original)" : $"{PendingSemitones:+#;-#;0} st";
            return $"Current: {curr}  ->  Pending: {next}";
        }

        public string FormatApplyAndRestartLabel()
        {
            if (!HasPendingKeyChange && HasPendingCapoChange)
            {
                string modeLbl = PendingSmartCapo ? "AUTO-DROP" : "KEEP CAPO";
                return $"APPLY CAPO ({modeLbl}) & RESTART";
            }
            return $"APPLY KEY ({FormatShortSemitones(PendingSemitones)}) & RESTART";
        }

        /// <summary>
        /// Saves <see cref="PendingSemitones"/> to the transpose store, promotes it to
        /// <see cref="ActiveSemitones"/>, and returns the newly applied key shift for an immediate
        /// Tour-preserving gameplay reload.
        /// </summary>
        public int CommitPendingForRestart(Action<int>? persistTranspose)
        {
            int applied = PendingSemitones;
            persistTranspose?.Invoke(applied);
            ActiveSemitones = applied;
            ActiveSmartCapo = PendingSmartCapo;
            return applied;
        }

        /// <summary>
        /// Discards any unapplied pending key shift on Resume and guarantees the persisted song
        /// transpose store remains synced to <see cref="ActiveSemitones"/>.
        /// </summary>
        public int SyncOnResume(Action<int>? persistTranspose)
        {
            PendingSemitones = ActiveSemitones;
            PendingSmartCapo = ActiveSmartCapo;
            persistTranspose?.Invoke(ActiveSemitones);
            return ActiveSemitones;
        }
    }

    /// <summary>
    /// Pure C# controller for live Singer / Guide Vocals volume stepping (10% steps), 1-click mute/unmute
    /// with remembered non-zero restore level, Master Volume stepping (5% steps), and Pre-Song Lobby
    /// Guide Vocals preset cycling (100% -> 50% -> 25% -> MUTE -> 100%).
    /// </summary>
    public sealed class LiveVocalMixerState
    {
        public const float VOCALS_STEP = 0.10f;
        public const float MASTER_STEP = 0.05f;
        private const float MUTE_EPSILON = 0.001f;

        public static readonly float[] LobbyGuideVocalPresets = { 1.0f, 0.50f, 0.25f, 0.0f };

        public float LastNonZeroVocalsVolume { get; private set; } = 1.0f;

        public static bool IsMuted(float volume) => volume <= MUTE_EPSILON;

        public void SyncFromCurrent(float currentVocalsVolume)
        {
            float clamped = Math.Clamp(currentVocalsVolume, 0f, 1f);
            if (!IsMuted(clamped))
            {
                LastNonZeroVocalsVolume = clamped;
            }
        }

        public float StepVocalsVolume(float currentVocalsVolume, int deltaSteps)
        {
            float next = SnapToStep(Math.Clamp(currentVocalsVolume + deltaSteps * VOCALS_STEP, 0f, 1f), 0.05f);
            if (!IsMuted(next))
            {
                LastNonZeroVocalsVolume = next;
            }
            return next;
        }

        public float ToggleMuteVocals(float currentVocalsVolume)
        {
            float clamped = Math.Clamp(currentVocalsVolume, 0f, 1f);
            if (!IsMuted(clamped))
            {
                LastNonZeroVocalsVolume = clamped;
                return 0f;
            }

            return !IsMuted(LastNonZeroVocalsVolume) ? LastNonZeroVocalsVolume : 1.0f;
        }

        public float StepMasterVolume(float currentMasterVolume, int deltaSteps)
        {
            return SnapToStep(Math.Clamp(currentMasterVolume + deltaSteps * MASTER_STEP, 0f, 1f), 0.05f);
        }

        public float CycleLobbyGuideVocalsPreset(float currentVocalsVolume)
        {
            float clamped = Math.Clamp(currentVocalsVolume, 0f, 1f);
            for (int i = 0; i < LobbyGuideVocalPresets.Length; i++)
            {
                if (Math.Abs(clamped - LobbyGuideVocalPresets[i]) <= 0.03f)
                {
                    float nextPreset = LobbyGuideVocalPresets[(i + 1) % LobbyGuideVocalPresets.Length];
                    if (!IsMuted(nextPreset))
                    {
                        LastNonZeroVocalsVolume = nextPreset;
                    }
                    return nextPreset;
                }
            }

            // Snap down to the next lower preset when starting from an arbitrary custom slider value
            for (int i = 0; i < LobbyGuideVocalPresets.Length; i++)
            {
                if (LobbyGuideVocalPresets[i] < clamped - 0.02f)
                {
                    float snapped = LobbyGuideVocalPresets[i];
                    if (!IsMuted(snapped))
                    {
                        LastNonZeroVocalsVolume = snapped;
                    }
                    return snapped;
                }
            }

            LastNonZeroVocalsVolume = 1.0f;
            return 1.0f;
        }

        public static string FormatPercentOrMuted(float volume)
        {
            return IsMuted(volume) ? "MUTED" : $"{(int) Math.Round(Math.Clamp(volume, 0f, 1f) * 100f)}%";
        }

        public static string FormatGuideVocalsPill(float volume)
        {
            return IsMuted(volume)
                ? "GUIDE VOCALS: MUTE"
                : $"GUIDE VOCALS: {(int) Math.Round(Math.Clamp(volume, 0f, 1f) * 100f)}%";
        }

        private static float SnapToStep(float value, float step)
        {
            if (step <= 0f)
            {
                return Math.Clamp(value, 0f, 1f);
            }

            return Math.Clamp((float) (Math.Round(value / step) * step), 0f, 1f);
        }
    }

    /// <summary>
    /// Pure C# guard tracking whether a scene reload / setlist notification is occurring inside a
    /// non-destructive mid-song restart (such as "Apply Key &amp; Restart" from Pause), ensuring an
    /// active Tour Gig or Promoter Wager Gig is never forfeited or reset on key-change restart.
    /// </summary>
    public sealed class TourGigRestartScope
    {
        private int _restartDepth;

        public bool IsRestartInProgress => _restartDepth > 0;

        public void ExecutePreservingGig(Action restartAction)
        {
            if (restartAction == null)
            {
                return;
            }

            _restartDepth++;
            try
            {
                restartAction();
            }
            finally
            {
                _restartDepth--;
            }
        }

        /// <summary>
        /// Evaluates whether an unexpected setlist teardown should cancel/abort an active Tour Gig.
        /// Always returns <c>false</c> while a mid-song restart or key-change reload is in progress,
        /// or while the setlist is still actively playing.
        /// </summary>
        public bool ShouldTerminateGigOnSetlistChange(bool isSetlistPlaying, bool hasActiveGig)
        {
            if (!hasActiveGig || isSetlistPlaying || IsRestartInProgress)
            {
                return false;
            }

            return true;
        }
    }
}
