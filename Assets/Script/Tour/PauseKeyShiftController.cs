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
        public bool HasPendingChange => PendingSemitones != ActiveSemitones;

        public void Reset(int activeSemitones)
        {
            int clamped = Math.Clamp(activeSemitones, MIN_SEMITONES, MAX_SEMITONES);
            ActiveSemitones = clamped;
            PendingSemitones = clamped;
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
            return applied;
        }

        /// <summary>
        /// Discards any unapplied pending key shift on Resume and guarantees the persisted song
        /// transpose store remains synced to <see cref="ActiveSemitones"/>.
        /// </summary>
        public int SyncOnResume(Action<int>? persistTranspose)
        {
            PendingSemitones = ActiveSemitones;
            persistTranspose?.Invoke(ActiveSemitones);
            return ActiveSemitones;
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
