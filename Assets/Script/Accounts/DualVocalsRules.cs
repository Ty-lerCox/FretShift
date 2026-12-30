#nullable enable
using System;
using System.Collections.Generic;
using YARG.Core;

namespace YARG.Accounts
{
    /// <summary>
    /// Pure C# rules, hard-cap enforcement, and Bleed Guard (Noise Gate) dBFS calibration math
    /// for FretShift Phase 1 Dual Vocals (Max 2 Simultaneous Vocalists).
    /// Zero UnityEngine dependency so standalone C# test harnesses can fuzz and validate directly.
    /// </summary>
    public static class DualVocalsRules
    {
        public const int MAX_SIMULTANEOUS_VOCALISTS = 2;
        public const string MAX_VOCALISTS_TOAST = "Max 2 vocalists on stage (unseat one to swap)";

        /// <summary>
        /// BassMicAnalyzer multiplies raw linear RMS by CALIBRATION_GAIN = 180f (20 * log10(180) = +45.10545 dB).
        /// Subtracting this offset maps YARG calibrated dB onto true [-60..0 dBFS] meter units.
        /// </summary>
        public const float CALIBRATION_GAIN_OFFSET_DB = 45.10545f;

        public const float DEFAULT_BLEED_GUARD_DBFS = -43f;
        public const float MIN_BLEED_GUARD_DBFS = -54f;
        public const float MAX_BLEED_GUARD_DBFS = -18f;
        public const float BLEED_GUARD_STEP_DBFS = 3f;

        public const float METER_MIN_DBFS = -60f;
        public const float METER_MAX_DBFS = 0f;

        public static bool IsVocalMode(GameMode mode) =>
            mode is GameMode.Vocals or GameMode.PartyVocals;

        public static bool IsVocalInstrument(Instrument instrument) =>
            instrument is Instrument.Vocals or Instrument.Harmony or Instrument.PartyVocals;

        public static bool CanSeatVocalist(
            int activeLocalVocalists,
            int activeRemoteVocalists = 0,
            bool isAlreadySeatedVocalist = false)
        {
            int total = Math.Max(0, activeLocalVocalists) + Math.Max(0, activeRemoteVocalists);
            return isAlreadySeatedVocalist
                ? total <= MAX_SIMULTANEOUS_VOCALISTS
                : total < MAX_SIMULTANEOUS_VOCALISTS;
        }

        public static float ClampBleedGuardDbfs(float dbfs)
        {
            if (!float.IsFinite(dbfs))
            {
                return DEFAULT_BLEED_GUARD_DBFS;
            }

            float rounded = (float) Math.Round(dbfs);
            return Math.Clamp(rounded, MIN_BLEED_GUARD_DBFS, MAX_BLEED_GUARD_DBFS);
        }

        public static float StepBleedGuardDbfs(float currentDbfs, int deltaSteps)
        {
            float baseVal = ClampBleedGuardDbfs(currentDbfs);
            return ClampBleedGuardDbfs(baseVal + (deltaSteps * BLEED_GUARD_STEP_DBFS));
        }

        public static float DisplayDbfsToCalibratedDb(float displayDbfs)
        {
            return ClampBleedGuardDbfs(displayDbfs) + CALIBRATION_GAIN_OFFSET_DB;
        }

        public static float CalibratedDbToDisplayDbfs(float calibratedDb)
        {
            if (!float.IsFinite(calibratedDb) || calibratedDb <= -150f)
            {
                return METER_MIN_DBFS;
            }

            return Math.Clamp(calibratedDb - CALIBRATION_GAIN_OFFSET_DB, METER_MIN_DBFS, METER_MAX_DBFS);
        }

        public static float MeterNormalizedFraction(float displayDbfs)
        {
            if (!float.IsFinite(displayDbfs))
            {
                return 0f;
            }

            float clamped = Math.Clamp(displayDbfs, METER_MIN_DBFS, METER_MAX_DBFS);
            return (clamped - METER_MIN_DBFS) / (METER_MAX_DBFS - METER_MIN_DBFS);
        }

        public static float ResolveEffectiveGateDbfs(
            bool hasCustomGate,
            float customGateDbfs,
            float globalCalibratedSensitivityDb = 2f)
        {
            if (hasCustomGate)
            {
                return ClampBleedGuardDbfs(customGateDbfs);
            }

            return ClampBleedGuardDbfs(CalibratedDbToDisplayDbfs(globalCalibratedSensitivityDb));
        }

        public static float? ResolveCustomCalibratedThreshold(bool hasCustomGate, float customGateDbfs)
        {
            return hasCustomGate ? DisplayDbfsToCalibratedDb(customGateDbfs) : null;
        }

        public static string FormatBleedGuardLabel(
            bool hasCustomGate,
            float customGateDbfs,
            float globalCalibratedSensitivityDb = 2f)
        {
            float effective = ResolveEffectiveGateDbfs(hasCustomGate, customGateDbfs, globalCalibratedSensitivityDb);
            return hasCustomGate
                ? $"{effective:0} dB"
                : $"Default ({effective:0} dB)";
        }

        /// <summary>
        /// Determines which active vocalist index should own the shared VocalTrack countdown timer
        /// after a vocalist drops out mid-song. Returns -1 when no active vocalists remain.
        /// </summary>
        public static int ResolveCountdownOwnerIndex(IReadOnlyList<bool>? activeVocalistFlags, int currentOwnerIndex)
        {
            if (activeVocalistFlags == null || activeVocalistFlags.Count == 0)
            {
                return -1;
            }

            if (currentOwnerIndex >= 0 &&
                currentOwnerIndex < activeVocalistFlags.Count &&
                activeVocalistFlags[currentOwnerIndex])
            {
                return currentOwnerIndex;
            }

            for (int i = 0; i < activeVocalistFlags.Count; i++)
            {
                if (activeVocalistFlags[i])
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
