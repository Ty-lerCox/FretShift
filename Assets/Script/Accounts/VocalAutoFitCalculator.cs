#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using YARG.Core.Chart;

namespace YARG.Accounts
{
    /// <summary>
    /// Named vocal range preset (inclusive MIDI pitch bounds).
    /// </summary>
    public sealed class VocalRangePreset
    {
        public string Id { get; }
        public string Name { get; }
        public int MinMidi { get; }
        public int MaxMidi { get; }
        public bool IsDefault { get; }

        public string RangeNotes => VocalAutoFitCalculator.FormatRange(MinMidi, MaxMidi);

        public string DisplayLabel => IsDefault
            ? $"{Name} {RangeNotes} [Default]"
            : $"{Name} {RangeNotes}";

        public string ShortLabel => $"{Name} ({RangeNotes})";

        public VocalRangePreset(string id, string name, int minMidi, int maxMidi, bool isDefault = false)
        {
            Id = id;
            Name = name;
            MinMidi = minMidi;
            MaxMidi = maxMidi;
            IsDefault = isDefault;
        }
    }

    /// <summary>
    /// Duration- or count-weighted MIDI pitch bucket extracted from a vocal chart.
    /// </summary>
    public readonly struct WeightedVocalPitch
    {
        public int Midi { get; }
        public double Weight { get; }

        public WeightedVocalPitch(int midi, double weight = 1.0)
        {
            Midi = midi;
            Weight = weight > 0.0 ? weight : 1.0;
        }
    }

    /// <summary>
    /// Cached, lightweight (<c>&lt; 300 bytes</c>) pitch distribution summary for a song's lead vocal part.
    /// </summary>
    public sealed class SongVocalPitchProfile
    {
        public static readonly SongVocalPitchProfile Empty = new(Array.Empty<WeightedVocalPitch>(), 0, 0, 0);

        public IReadOnlyList<WeightedVocalPitch> Buckets { get; }
        public int TotalPitchedNotes { get; }
        public int SongMinMidi { get; }
        public int SongMaxMidi { get; }
        public bool HasPitchedVocals => TotalPitchedNotes > 0 && Buckets.Count > 0;

        public SongVocalPitchProfile(
            IReadOnlyList<WeightedVocalPitch> buckets,
            int totalPitchedNotes,
            int songMinMidi,
            int songMaxMidi)
        {
            Buckets = buckets;
            TotalPitchedNotes = totalPitchedNotes;
            SongMinMidi = songMinMidi;
            SongMaxMidi = songMaxMidi;
        }
    }

    /// <summary>
    /// Result of evaluating all runtime key shifts <c>s ∈ [-6, +6]</c> against a singer's target MIDI range.
    /// </summary>
    public sealed class VocalAutoFitResult
    {
        public bool HasPitchedVocals { get; set; }
        public int TargetMinMidi { get; set; }
        public int TargetMaxMidi { get; set; }
        public int SongMinMidi { get; set; }
        public int SongMaxMidi { get; set; }
        public int TotalPitchedNotes { get; set; }
        public int OriginalFitPercent { get; set; }
        public int CurrentSemitones { get; set; }
        public int CurrentFitPercent { get; set; }
        public int BestSemitones { get; set; }
        public int BestFitPercent { get; set; }
        public int RecommendedOctaveOffset { get; set; }
        public string Label { get; set; } = string.Empty;
    }

    /// <summary>
    /// Pure C# vocal range preset catalog, musical note formatter, and 1-Click "Auto-Fit My Voice" calculator.
    /// Completely Unity-independent so standalone C# validation harnesses can unit-test every path directly.
    /// </summary>
    public static class VocalAutoFitCalculator
    {
        public const int DEFAULT_MIN_MIDI = 48; // C3
        public const int DEFAULT_MAX_MIDI = 62; // D4

        public const int MIN_ALLOWED_MIDI = 33; // A1
        public const int MAX_ALLOWED_MIDI = 88; // E6
        public const int MIN_RANGE_SPAN = 2;

        public const int CHART_HIGHWAY_MIN_MIDI = 36; // C2 (VocalNote.TransposePitch lower clamp)
        public const int CHART_HIGHWAY_MAX_MIDI = 84; // C6 (VocalNote.TransposePitch upper clamp)

        public const int MIN_SHIFT_SEMITONES = -6;
        public const int MAX_SHIFT_SEMITONES = 6;

        private static readonly string[] _noteNames =
        {
            "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"
        };

        private static readonly VocalRangePreset[] _presets =
        {
            new("bass", "Bass", 40, 52),                           // E2–E3
            new("baritone", "Baritone", 43, 55),                   // G2–G3
            new("baritenor", "Baritenor", 48, 62, isDefault: true),// C3–D4 [Default]
            new("tenor", "Tenor", 48, 67),                         // C3–G4
            new("alto", "Alto", 53, 77),                           // F3–F5
            new("soprano", "Soprano", 60, 84),                     // C4–C6
        };

        private static readonly int[] _octaveCandidates = { 0, -1, 1, -2, 2 };
        private static readonly int[] _exactOctaveOnly = { 0 };

        public static IReadOnlyList<VocalRangePreset> Presets => _presets;
        public static VocalRangePreset DefaultPreset => _presets[2];

        public static string FormatMidiNote(int midi)
        {
            int clamped = Math.Clamp(midi, 0, 127);
            int octave = (clamped / 12) - 1;
            int pitchClass = clamped % 12;
            return $"{_noteNames[pitchClass]}{octave}";
        }

        public static string FormatRange(int minMidi, int maxMidi)
        {
            var (normMin, normMax) = NormalizeRange(minMidi, maxMidi);
            return $"{FormatMidiNote(normMin)}–{FormatMidiNote(normMax)}";
        }

        public static (int MinMidi, int MaxMidi) NormalizeRange(int minMidi, int maxMidi)
        {
            int cleanMin = minMidi <= 0 ? DEFAULT_MIN_MIDI : minMidi;
            int cleanMax = maxMidi <= 0 ? DEFAULT_MAX_MIDI : maxMidi;

            cleanMin = Math.Clamp(cleanMin, MIN_ALLOWED_MIDI, MAX_ALLOWED_MIDI - MIN_RANGE_SPAN);
            cleanMax = Math.Clamp(cleanMax, MIN_ALLOWED_MIDI + MIN_RANGE_SPAN, MAX_ALLOWED_MIDI);

            if (cleanMax < cleanMin + MIN_RANGE_SPAN)
            {
                if (cleanMin + MIN_RANGE_SPAN <= MAX_ALLOWED_MIDI)
                {
                    cleanMax = cleanMin + MIN_RANGE_SPAN;
                }
                else
                {
                    cleanMin = cleanMax - MIN_RANGE_SPAN;
                }
            }

            return (cleanMin, cleanMax);
        }

        public static int StepMinMidi(int currentMin, int currentMax, int delta)
        {
            var (normMin, normMax) = NormalizeRange(currentMin, currentMax);
            return Math.Clamp(normMin + delta, MIN_ALLOWED_MIDI, normMax - MIN_RANGE_SPAN);
        }

        public static int StepMaxMidi(int currentMin, int currentMax, int delta)
        {
            var (normMin, normMax) = NormalizeRange(currentMin, currentMax);
            return Math.Clamp(normMax + delta, normMin + MIN_RANGE_SPAN, MAX_ALLOWED_MIDI);
        }

        public static VocalRangePreset? FindMatchingPreset(int minMidi, int maxMidi)
        {
            var (normMin, normMax) = NormalizeRange(minMidi, maxMidi);
            for (int i = 0; i < _presets.Length; i++)
            {
                if (_presets[i].MinMidi == normMin && _presets[i].MaxMidi == normMax)
                {
                    return _presets[i];
                }
            }

            return null;
        }

        public static string FormatPresetOrCustom(int minMidi, int maxMidi)
        {
            var (normMin, normMax) = NormalizeRange(minMidi, maxMidi);
            var preset = FindMatchingPreset(normMin, normMax);
            return preset != null
                ? preset.DisplayLabel
                : $"Custom {FormatMidiNote(normMin)}–{FormatMidiNote(normMax)}";
        }

        public static string FormatShortPresetOrCustom(int minMidi, int maxMidi)
        {
            var (normMin, normMax) = NormalizeRange(minMidi, maxMidi);
            var preset = FindMatchingPreset(normMin, normMax);
            return preset != null
                ? $"{preset.Name} {FormatMidiNote(normMin)}–{FormatMidiNote(normMax)}"
                : $"Custom {FormatMidiNote(normMin)}–{FormatMidiNote(normMax)}";
        }

        public static VocalRangePreset CyclePreset(int currentMin, int currentMax, int delta = 1)
        {
            var (normMin, normMax) = NormalizeRange(currentMin, currentMax);
            int idx = -1;
            for (int i = 0; i < _presets.Length; i++)
            {
                if (_presets[i].MinMidi == normMin && _presets[i].MaxMidi == normMax)
                {
                    idx = i;
                    break;
                }
            }

            if (idx < 0)
            {
                return DefaultPreset;
            }

            int next = ((idx + delta) % _presets.Length + _presets.Length) % _presets.Length;
            return _presets[next];
        }

        /// <summary>
        /// Extracts a duration-weighted pitch distribution from <see cref="SongChart.Vocals"/>
        /// (falling back to <see cref="SongChart.Harmony"/> lead part <c>HARM1</c> if solo vocals are empty),
        /// excluding talkies, percussion hits, and phrase markers.
        /// </summary>
        public static SongVocalPitchProfile ExtractPitchProfile(SongChart? chart)
        {
            if (chart == null)
            {
                return SongVocalPitchProfile.Empty;
            }

            var profile = ExtractFromTrack(chart.Vocals);
            if (profile.HasPitchedVocals)
            {
                return profile;
            }

            return ExtractFromTrack(chart.Harmony);
        }

        public static SongVocalPitchProfile ExtractHarmonyPartPitchProfile(SongChart? chart, int partIndex)
        {
            if (chart?.Harmony == null || partIndex < 0 || partIndex >= chart.Harmony.Parts.Count)
            {
                return SongVocalPitchProfile.Empty;
            }

            return ExtractFromPart(chart.Harmony.Parts[partIndex]);
        }

        public static SongVocalPitchProfile ExtractFromTrack(VocalsTrack? track)
        {
            if (track == null || track.Parts.Count == 0)
            {
                return SongVocalPitchProfile.Empty;
            }

            // Use lead vocal part (Part 0 = SOLO VOCALS or HARM1)
            var leadPart = track.Parts.FirstOrDefault(p => p != null && p.NotePhrases.Count > 0);
            return ExtractFromPart(leadPart);
        }

        public static SongVocalPitchProfile ExtractFromPart(VocalsPart? part)
        {
            if (part == null || part.NotePhrases.Count == 0)
            {
                return SongVocalPitchProfile.Empty;
            }

            double[] weightsByMidi = new double[128];
            var visited = new HashSet<VocalNote>();
            int count = 0;
            int minMidi = int.MaxValue;
            int maxMidi = int.MinValue;

            foreach (var phrase in part.NotePhrases)
            {
                if (phrase?.PhraseParentNote == null)
                {
                    continue;
                }

                CollectPitchedNotesRecursive(
                    phrase.PhraseParentNote,
                    visited,
                    weightsByMidi,
                    ref count,
                    ref minMidi,
                    ref maxMidi);
            }

            if (count == 0)
            {
                return SongVocalPitchProfile.Empty;
            }

            var buckets = new List<WeightedVocalPitch>(32);
            for (int m = 0; m < weightsByMidi.Length; m++)
            {
                if (weightsByMidi[m] > 0.0)
                {
                    buckets.Add(new WeightedVocalPitch(m, weightsByMidi[m]));
                }
            }

            return new SongVocalPitchProfile(buckets, count, minMidi, maxMidi);
        }

        private static void CollectPitchedNotesRecursive(
            VocalNote note,
            HashSet<VocalNote> visited,
            double[] weightsByMidi,
            ref int totalCount,
            ref int minMidi,
            ref int maxMidi)
        {
            if (!visited.Add(note))
            {
                return;
            }

            if (!note.IsPhrase && !note.IsPercussion && !note.IsNonPitched && note.Pitch >= 0f)
            {
                int midi = Math.Clamp((int) Math.Round(note.Pitch), 0, 127);
                double weight = note.TimeLength > 0.001
                    ? note.TimeLength
                    : (note.TickLength > 0 ? note.TickLength / 480.0 : 1.0);

                weightsByMidi[midi] += weight;
                totalCount++;
                if (midi < minMidi) minMidi = midi;
                if (midi > maxMidi) maxMidi = midi;
            }

            foreach (var child in note.ChildNotes)
            {
                CollectPitchedNotesRecursive(child, visited, weightsByMidi, ref totalCount, ref minMidi, ref maxMidi);
            }
        }

        public static SongVocalPitchProfile BuildPitchProfile(IEnumerable<int>? midiPitches)
        {
            if (midiPitches == null)
            {
                return SongVocalPitchProfile.Empty;
            }

            return BuildPitchProfile(midiPitches.Select(m => new WeightedVocalPitch(m, 1.0)));
        }

        public static SongVocalPitchProfile BuildPitchProfile(IEnumerable<WeightedVocalPitch>? pitches)
        {
            if (pitches == null)
            {
                return SongVocalPitchProfile.Empty;
            }

            double[] weightsByMidi = new double[128];
            int count = 0;
            int minMidi = int.MaxValue;
            int maxMidi = int.MinValue;

            foreach (var p in pitches)
            {
                if (p.Midi < 0 || p.Midi > 127)
                {
                    continue;
                }

                double w = p.Weight > 0.0 ? p.Weight : 1.0;
                weightsByMidi[p.Midi] += w;
                count++;
                if (p.Midi < minMidi) minMidi = p.Midi;
                if (p.Midi > maxMidi) maxMidi = p.Midi;
            }

            if (count == 0)
            {
                return SongVocalPitchProfile.Empty;
            }

            var buckets = new List<WeightedVocalPitch>(32);
            for (int m = 0; m < weightsByMidi.Length; m++)
            {
                if (weightsByMidi[m] > 0.0)
                {
                    buckets.Add(new WeightedVocalPitch(m, weightsByMidi[m]));
                }
            }

            return new SongVocalPitchProfile(buckets, count, minMidi, maxMidi);
        }

        public static VocalAutoFitResult EvaluateChart(
            SongChart? chart,
            int targetMinMidi,
            int targetMaxMidi,
            int currentSemitones = 0,
            bool allowOctaveTranspose = true)
        {
            return Evaluate(
                ExtractPitchProfile(chart),
                targetMinMidi,
                targetMaxMidi,
                currentSemitones,
                allowOctaveTranspose);
        }

        public static VocalAutoFitResult EvaluateMidiPitches(
            IEnumerable<int>? midiPitches,
            int targetMinMidi,
            int targetMaxMidi,
            int currentSemitones = 0,
            bool allowOctaveTranspose = true)
        {
            return Evaluate(
                BuildPitchProfile(midiPitches),
                targetMinMidi,
                targetMaxMidi,
                currentSemitones,
                allowOctaveTranspose);
        }

        public static VocalAutoFitResult EvaluateWeightedPitches(
            IReadOnlyList<WeightedVocalPitch>? pitches,
            int targetMinMidi,
            int targetMaxMidi,
            int currentSemitones = 0,
            bool allowOctaveTranspose = true)
        {
            return Evaluate(
                BuildPitchProfile(pitches),
                targetMinMidi,
                targetMaxMidi,
                currentSemitones,
                allowOctaveTranspose);
        }

        /// <summary>
        /// Evaluates every runtime key shift <c>s ∈ [-6, +6]</c> (and optional consistent whole-song
        /// octave register <c>k ∈ {-1, 0, +1}</c>, matching <c>YargVocalsEngine</c>'s octave-invariant pitch matching)
        /// against <c>[targetMinMidi, targetMaxMidi]</c>.
        /// Prioritizes highest % of notes cleanly inside range (without slamming notes into the MIDI 36..84
        /// highway clamp wall), then minimal max overshoot, minimal average overshoot, native octave, and smallest <c>|s|</c>.
        /// </summary>
        public static VocalAutoFitResult Evaluate(
            SongVocalPitchProfile? profile,
            int targetMinMidi,
            int targetMaxMidi,
            int currentSemitones = 0,
            bool allowOctaveTranspose = true)
        {
            var (minMidi, maxMidi) = NormalizeRange(targetMinMidi, targetMaxMidi);
            int clampedCurrent = Math.Clamp(currentSemitones, MIN_SHIFT_SEMITONES, MAX_SHIFT_SEMITONES);
            string rangeStr = FormatRange(minMidi, maxMidi);

            if (profile == null || !profile.HasPitchedVocals)
            {
                return new VocalAutoFitResult
                {
                    HasPitchedVocals = false,
                    TargetMinMidi = minMidi,
                    TargetMaxMidi = maxMidi,
                    SongMinMidi = 0,
                    SongMaxMidi = 0,
                    TotalPitchedNotes = 0,
                    OriginalFitPercent = 100,
                    CurrentSemitones = clampedCurrent,
                    CurrentFitPercent = 100,
                    BestSemitones = 0,
                    BestFitPercent = 100,
                    RecommendedOctaveOffset = 0,
                    Label = "Instrumental",
                };
            }

            double totalWeight = 0.0;
            var buckets = profile.Buckets;
            for (int i = 0; i < buckets.Count; i++)
            {
                totalWeight += buckets[i].Weight;
            }

            if (totalWeight <= 0.0)
            {
                totalWeight = 1.0;
            }

            int[] octaves = allowOctaveTranspose ? _octaveCandidates : _exactOctaveOnly;

            ShiftScore origScore = EvaluateBestOctaveForShift(buckets, totalWeight, minMidi, maxMidi, 0, octaves);
            ShiftScore currScore = clampedCurrent == 0
                ? origScore
                : EvaluateBestOctaveForShift(buckets, totalWeight, minMidi, maxMidi, clampedCurrent, octaves);

            ShiftScore best = origScore;
            for (int s = MIN_SHIFT_SEMITONES; s <= MAX_SHIFT_SEMITONES; s++)
            {
                if (s == 0)
                {
                    continue;
                }

                ShiftScore candidate = EvaluateBestOctaveForShift(buckets, totalWeight, minMidi, maxMidi, s, octaves);
                if (IsBetterCandidate(candidate, best))
                {
                    best = candidate;
                }
            }

            int origPct = ToPercent(origScore.FitRatio);
            int currPct = ToPercent(currScore.FitRatio);
            int bestPct = ToPercent(best.FitRatio);

            string octNote = best.OctaveOffset != 0
                ? $" ({best.OctaveOffset:+#;-#;0} oct)"
                : string.Empty;
            string shiftPart = best.Semitones == 0
                ? $"{bestPct}% Fit (0 st)"
                : $"{bestPct}% Fit at {best.Semitones:+#;-#;0} st";

            return new VocalAutoFitResult
            {
                HasPitchedVocals = true,
                TargetMinMidi = minMidi,
                TargetMaxMidi = maxMidi,
                SongMinMidi = profile.SongMinMidi,
                SongMaxMidi = profile.SongMaxMidi,
                TotalPitchedNotes = profile.TotalPitchedNotes,
                OriginalFitPercent = origPct,
                CurrentSemitones = clampedCurrent,
                CurrentFitPercent = currPct,
                BestSemitones = best.Semitones,
                BestFitPercent = bestPct,
                RecommendedOctaveOffset = best.OctaveOffset,
                Label = $"{rangeStr} · {shiftPart}{octNote}",
            };
        }

        private readonly struct ShiftScore
        {
            public readonly int Semitones;
            public readonly int OctaveOffset;
            public readonly double FitRatio;
            public readonly int MaxOvershoot;
            public readonly double AvgOvershoot;
            public readonly double ClampedRatio;

            public ShiftScore(
                int semitones,
                int octaveOffset,
                double fitRatio,
                int maxOvershoot,
                double avgOvershoot,
                double clampedRatio)
            {
                Semitones = semitones;
                OctaveOffset = octaveOffset;
                FitRatio = fitRatio;
                MaxOvershoot = maxOvershoot;
                AvgOvershoot = avgOvershoot;
                ClampedRatio = clampedRatio;
            }
        }

        private static ShiftScore EvaluateBestOctaveForShift(
            IReadOnlyList<WeightedVocalPitch> buckets,
            double totalWeight,
            int minMidi,
            int maxMidi,
            int semitones,
            int[] octaves)
        {
            ShiftScore bestForShift = EvaluateCandidate(buckets, totalWeight, minMidi, maxMidi, semitones, octaves[0]);
            for (int i = 1; i < octaves.Length; i++)
            {
                ShiftScore cand = EvaluateCandidate(buckets, totalWeight, minMidi, maxMidi, semitones, octaves[i]);
                if (IsBetterCandidate(cand, bestForShift))
                {
                    bestForShift = cand;
                }
            }

            return bestForShift;
        }

        private static ShiftScore EvaluateCandidate(
            IReadOnlyList<WeightedVocalPitch> buckets,
            double totalWeight,
            int minMidi,
            int maxMidi,
            int semitones,
            int octaveOffset)
        {
            double inRangeWeight = 0.0;
            double clampedWeight = 0.0;
            double weightedOvershoot = 0.0;
            int maxOvershoot = 0;

            for (int i = 0; i < buckets.Count; i++)
            {
                var b = buckets[i];
                int chartShifted = b.Midi + semitones;

                // VocalNote.TransposePitch clamps chart targets to MIDI [36, 84] while BassStemChannel
                // shifts audio across all frequencies. Any note pushed past [36, 84] by a non-zero shift
                // desyncs chart pitch from audio pitch, so never count clamped notes as cleanly in-range.
                bool hitsHighwayClamp =
                    (semitones < 0 && chartShifted < CHART_HIGHWAY_MIN_MIDI) ||
                    (semitones > 0 && chartShifted > CHART_HIGHWAY_MAX_MIDI);

                int clampDist = 0;
                if (hitsHighwayClamp)
                {
                    clampedWeight += b.Weight;
                    clampDist = chartShifted < CHART_HIGHWAY_MIN_MIDI
                        ? CHART_HIGHWAY_MIN_MIDI - chartShifted
                        : chartShifted - CHART_HIGHWAY_MAX_MIDI;
                }

                int effectiveMidi = chartShifted + (12 * octaveOffset);
                if (!hitsHighwayClamp && effectiveMidi >= minMidi && effectiveMidi <= maxMidi)
                {
                    inRangeWeight += b.Weight;
                }
                else
                {
                    int rangeDist = effectiveMidi < minMidi
                        ? minMidi - effectiveMidi
                        : (effectiveMidi > maxMidi ? effectiveMidi - maxMidi : 0);
                    int penaltyDist = Math.Max(rangeDist, clampDist);
                    if (penaltyDist > maxOvershoot)
                    {
                        maxOvershoot = penaltyDist;
                    }
                    weightedOvershoot += penaltyDist * b.Weight;
                }
            }

            return new ShiftScore(
                semitones,
                octaveOffset,
                inRangeWeight / totalWeight,
                maxOvershoot,
                weightedOvershoot / totalWeight,
                clampedWeight / totalWeight);
        }

        private static bool IsBetterCandidate(in ShiftScore cand, in ShiftScore incumbent)
        {
            const double EPS = 1e-6;

            // 1. Highest % of notes cleanly inside [minMidi, maxMidi]
            if (Math.Abs(cand.FitRatio - incumbent.FitRatio) > EPS)
            {
                return cand.FitRatio > incumbent.FitRatio;
            }

            // 2. Smallest worst-note overshoot outside [minMidi, maxMidi]
            if (cand.MaxOvershoot != incumbent.MaxOvershoot)
            {
                return cand.MaxOvershoot < incumbent.MaxOvershoot;
            }

            // 3. Smallest duration-weighted average overshoot
            if (Math.Abs(cand.AvgOvershoot - incumbent.AvgOvershoot) > EPS)
            {
                return cand.AvgOvershoot < incumbent.AvgOvershoot;
            }

            // 4. Zero / minimal [36, 84] chart highway clamping
            if (Math.Abs(cand.ClampedRatio - incumbent.ClampedRatio) > EPS)
            {
                return cand.ClampedRatio < incumbent.ClampedRatio;
            }

            // 5. Prefer native written octave (k = 0) over octave transposition when fit is identical
            int candAbsOct = Math.Abs(cand.OctaveOffset);
            int incAbsOct = Math.Abs(incumbent.OctaveOffset);
            if (candAbsOct != incAbsOct)
            {
                return candAbsOct < incAbsOct;
            }

            // 6. Tie-break toward smaller absolute semitone shift (|s| smaller)
            int candAbsShift = Math.Abs(cand.Semitones);
            int incAbsShift = Math.Abs(incumbent.Semitones);
            if (candAbsShift != incAbsShift)
            {
                return candAbsShift < incAbsShift;
            }

            // 7. Deterministic symmetric tie-breaker: prefer lowering pitch (reduces strain & enables Smart Capo drop)
            if (cand.Semitones != incumbent.Semitones)
            {
                return cand.Semitones < incumbent.Semitones;
            }

            return cand.OctaveOffset < incumbent.OctaveOffset;
        }

        private static int ToPercent(double ratio)
        {
            return Math.Clamp((int) Math.Round(ratio * 100.0), 0, 100);
        }

        // =====================================================================
        // DUET VOCAL AUTO-FIT (MAXIMIN FAIRNESS + PER-SINGER OCTAVE FOLDING)
        // =====================================================================

        public static DuetVocalAutoFitResult EvaluateDuet(
            SongVocalPitchProfile? leadProfile,
            IReadOnlyList<DuetSingerTarget>? singers,
            int currentSemitones = 0,
            bool allowOctaveTranspose = true)
        {
            int clampedCurrent = Math.Clamp(currentSemitones, MIN_SHIFT_SEMITONES, MAX_SHIFT_SEMITONES);
            if (singers == null || singers.Count == 0)
            {
                var soloFallback = Evaluate(leadProfile, DEFAULT_MIN_MIDI, DEFAULT_MAX_MIDI, clampedCurrent, allowOctaveTranspose);
                return new DuetVocalAutoFitResult
                {
                    HasPitchedVocals = soloFallback.HasPitchedVocals,
                    SongMinMidi = soloFallback.SongMinMidi,
                    SongMaxMidi = soloFallback.SongMaxMidi,
                    CurrentSemitones = soloFallback.CurrentSemitones,
                    CurrentMinFitPercent = soloFallback.CurrentFitPercent,
                    CurrentAvgFitPercent = soloFallback.CurrentFitPercent,
                    BestSemitones = soloFallback.BestSemitones,
                    BestMinFitPercent = soloFallback.BestFitPercent,
                    BestAvgFitPercent = soloFallback.BestFitPercent,
                    Label = soloFallback.Label,
                };
            }

            int n = singers.Count;
            var normMin = new int[n];
            var normMax = new int[n];
            var profiles = new SongVocalPitchProfile[n];
            var totalWeights = new double[n];
            bool anyPitched = false;
            int songMin = int.MaxValue;
            int songMax = int.MinValue;

            for (int i = 0; i < n; i++)
            {
                var (lo, hi) = NormalizeRange(singers[i].MinMidi, singers[i].MaxMidi);
                normMin[i] = lo;
                normMax[i] = hi;

                var effProf = singers[i].PartProfileOverride ?? leadProfile ?? SongVocalPitchProfile.Empty;
                profiles[i] = effProf;
                if (effProf.HasPitchedVocals)
                {
                    anyPitched = true;
                    if (effProf.SongMinMidi < songMin) songMin = effProf.SongMinMidi;
                    if (effProf.SongMaxMidi > songMax) songMax = effProf.SongMaxMidi;

                    double w = 0.0;
                    for (int b = 0; b < effProf.Buckets.Count; b++)
                    {
                        w += effProf.Buckets[b].Weight;
                    }
                    totalWeights[i] = w > 0.0 ? w : 1.0;
                }
                else
                {
                    totalWeights[i] = 1.0;
                }
            }

            if (!anyPitched)
            {
                var fullSingers = new List<DuetSingerEvaluation>(n);
                for (int i = 0; i < n; i++)
                {
                    fullSingers.Add(new DuetSingerEvaluation
                    {
                        AccountId = singers[i].AccountId,
                        DisplayName = singers[i].DisplayName,
                        TargetMinMidi = normMin[i],
                        TargetMaxMidi = normMax[i],
                        FitPercent = 100,
                        OctaveOffset = 0,
                        MaxOvershoot = 0,
                        AvgOvershoot = 0.0,
                    });
                }

                return new DuetVocalAutoFitResult
                {
                    HasPitchedVocals = false,
                    SongMinMidi = 0,
                    SongMaxMidi = 0,
                    CurrentSemitones = clampedCurrent,
                    CurrentMinFitPercent = 100,
                    CurrentAvgFitPercent = 100,
                    CurrentSingers = fullSingers,
                    BestSemitones = 0,
                    BestMinFitPercent = 100,
                    BestAvgFitPercent = 100,
                    BestSingers = fullSingers,
                    Label = "Instrumental",
                };
            }

            int[] octaves = allowOctaveTranspose ? _octaveCandidates : _exactOctaveOnly;

            DuetShiftScore EvaluateJointShift(int s)
            {
                var perSinger = new ShiftScore[n];
                double minFit = 1.0;
                double sumFit = 0.0;
                int worstMaxOver = 0;
                double sumAvgOver = 0.0;
                double maxClamp = 0.0;
                int sumAbsOct = 0;
                int pitchedCount = 0;

                for (int i = 0; i < n; i++)
                {
                    if (!profiles[i].HasPitchedVocals)
                    {
                        perSinger[i] = new ShiftScore(s, 0, 1.0, 0, 0.0, 0.0);
                        continue;
                    }

                    pitchedCount++;
                    var sc = EvaluateBestOctaveForShift(profiles[i].Buckets, totalWeights[i], normMin[i], normMax[i], s, octaves);
                    perSinger[i] = sc;
                    if (sc.FitRatio < minFit) minFit = sc.FitRatio;
                    sumFit += sc.FitRatio;
                    if (sc.MaxOvershoot > worstMaxOver) worstMaxOver = sc.MaxOvershoot;
                    sumAvgOver += sc.AvgOvershoot;
                    if (sc.ClampedRatio > maxClamp) maxClamp = sc.ClampedRatio;
                    sumAbsOct += Math.Abs(sc.OctaveOffset);
                }

                double denom = Math.Max(1, pitchedCount);
                return new DuetShiftScore(
                    s,
                    minFit,
                    sumFit / denom,
                    worstMaxOver,
                    sumAvgOver / denom,
                    maxClamp,
                    sumAbsOct,
                    perSinger);
            }

            DuetShiftScore orig = EvaluateJointShift(0);
            DuetShiftScore curr = clampedCurrent == 0 ? orig : EvaluateJointShift(clampedCurrent);
            DuetShiftScore best = orig;

            for (int s = MIN_SHIFT_SEMITONES; s <= MAX_SHIFT_SEMITONES; s++)
            {
                if (s == 0) continue;
                DuetShiftScore cand = EvaluateJointShift(s);
                if (IsBetterDuetCandidate(in cand, in best))
                {
                    best = cand;
                }
            }

            List<DuetSingerEvaluation> BuildEvaluations(in DuetShiftScore joint)
            {
                var list = new List<DuetSingerEvaluation>(n);
                for (int i = 0; i < n; i++)
                {
                    var sc = joint.SingerScores[i];
                    list.Add(new DuetSingerEvaluation
                    {
                        AccountId = singers[i].AccountId,
                        DisplayName = singers[i].DisplayName,
                        TargetMinMidi = normMin[i],
                        TargetMaxMidi = normMax[i],
                        FitPercent = ToPercent(sc.FitRatio),
                        OctaveOffset = sc.OctaveOffset,
                        MaxOvershoot = sc.MaxOvershoot,
                        AvgOvershoot = sc.AvgOvershoot,
                    });
                }
                return list;
            }

            var currSingers = BuildEvaluations(in curr);
            var bestSingers = BuildEvaluations(in best);
            int currMinPct = ToPercent(curr.MinFitRatio);
            int currAvgPct = ToPercent(curr.AvgFitRatio);
            int bestMinPct = ToPercent(best.MinFitRatio);
            int bestAvgPct = ToPercent(best.AvgFitRatio);

            string shiftLabel = best.Semitones == 0 ? "0 st" : $"{best.Semitones:+#;-#;0} st";
            var singerParts = new List<string>(n);
            for (int i = 0; i < bestSingers.Count; i++)
            {
                var se = bestSingers[i];
                string octPart = se.OctaveOffset != 0 ? $" ({se.OctaveOffset:+#;-#;0} oct)" : string.Empty;
                singerParts.Add($"{se.DisplayName} {se.FitPercent}%{octPart}");
            }

            return new DuetVocalAutoFitResult
            {
                HasPitchedVocals = true,
                SongMinMidi = songMin == int.MaxValue ? 0 : songMin,
                SongMaxMidi = songMax == int.MinValue ? 0 : songMax,
                CurrentSemitones = clampedCurrent,
                CurrentMinFitPercent = currMinPct,
                CurrentAvgFitPercent = currAvgPct,
                CurrentSingers = currSingers,
                BestSemitones = best.Semitones,
                BestMinFitPercent = bestMinPct,
                BestAvgFitPercent = bestAvgPct,
                BestSingers = bestSingers,
                Label = $"Duet {bestMinPct}% Min Fit ({shiftLabel}) \u00B7 {string.Join(" \u00B7 ", singerParts)}",
            };
        }

        private readonly struct DuetShiftScore
        {
            public readonly int Semitones;
            public readonly double MinFitRatio;
            public readonly double AvgFitRatio;
            public readonly int WorstMaxOvershoot;
            public readonly double AvgOvershoot;
            public readonly double MaxClampedRatio;
            public readonly int SumAbsOctave;
            public readonly ShiftScore[] SingerScores;

            public DuetShiftScore(
                int semitones,
                double minFitRatio,
                double avgFitRatio,
                int worstMaxOvershoot,
                double avgOvershoot,
                double maxClampedRatio,
                int sumAbsOctave,
                ShiftScore[] singerScores)
            {
                Semitones = semitones;
                MinFitRatio = minFitRatio;
                AvgFitRatio = avgFitRatio;
                WorstMaxOvershoot = worstMaxOvershoot;
                AvgOvershoot = avgOvershoot;
                MaxClampedRatio = maxClampedRatio;
                SumAbsOctave = sumAbsOctave;
                SingerScores = singerScores;
            }
        }

        private static bool IsBetterDuetCandidate(in DuetShiftScore cand, in DuetShiftScore inc)
        {
            const double EPS = 1e-6;

            // 1. Maximin fairness: maximize the lowest-fit singer's % of notes in range
            if (Math.Abs(cand.MinFitRatio - inc.MinFitRatio) > EPS)
            {
                return cand.MinFitRatio > inc.MinFitRatio;
            }

            // 2. Maximize average fit across all active singers
            if (Math.Abs(cand.AvgFitRatio - inc.AvgFitRatio) > EPS)
            {
                return cand.AvgFitRatio > inc.AvgFitRatio;
            }

            // 3. Minimize worst single-note overshoot across all singers
            if (cand.WorstMaxOvershoot != inc.WorstMaxOvershoot)
            {
                return cand.WorstMaxOvershoot < inc.WorstMaxOvershoot;
            }

            // 4. Minimize average duration-weighted overshoot across all singers
            if (Math.Abs(cand.AvgOvershoot - inc.AvgOvershoot) > EPS)
            {
                return cand.AvgOvershoot < inc.AvgOvershoot;
            }

            // 5. Avoid slamming notes into the MIDI [36, 84] chart highway clamp wall
            if (Math.Abs(cand.MaxClampedRatio - inc.MaxClampedRatio) > EPS)
            {
                return cand.MaxClampedRatio < inc.MaxClampedRatio;
            }

            // 6. Prefer native written octave where possible
            if (cand.SumAbsOctave != inc.SumAbsOctave)
            {
                return cand.SumAbsOctave < inc.SumAbsOctave;
            }

            // 7. Smallest absolute semitone key shift (|s|)
            int candAbs = Math.Abs(cand.Semitones);
            int incAbs = Math.Abs(inc.Semitones);
            if (candAbs != incAbs)
            {
                return candAbs < incAbs;
            }

            // 8. Symmetric tie-breaker: prefer lowering pitch
            return cand.Semitones < inc.Semitones;
        }
    }

    public readonly struct DuetSingerTarget
    {
        public Guid AccountId { get; }
        public string DisplayName { get; }
        public int MinMidi { get; }
        public int MaxMidi { get; }
        public SongVocalPitchProfile? PartProfileOverride { get; }

        public DuetSingerTarget(
            Guid accountId,
            string displayName,
            int minMidi,
            int maxMidi,
            SongVocalPitchProfile? partProfileOverride = null)
        {
            AccountId = accountId;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Singer" : displayName.Trim();
            MinMidi = minMidi;
            MaxMidi = maxMidi;
            PartProfileOverride = partProfileOverride;
        }
    }

    public sealed class DuetSingerEvaluation
    {
        public Guid AccountId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public int TargetMinMidi { get; set; }
        public int TargetMaxMidi { get; set; }
        public int FitPercent { get; set; }
        public int OctaveOffset { get; set; }
        public int MaxOvershoot { get; set; }
        public double AvgOvershoot { get; set; }
    }

    public sealed class DuetVocalAutoFitResult
    {
        public bool HasPitchedVocals { get; set; }
        public int SongMinMidi { get; set; }
        public int SongMaxMidi { get; set; }
        public int CurrentSemitones { get; set; }
        public int CurrentMinFitPercent { get; set; }
        public int CurrentAvgFitPercent { get; set; }
        public IReadOnlyList<DuetSingerEvaluation> CurrentSingers { get; set; } = Array.Empty<DuetSingerEvaluation>();
        public int BestSemitones { get; set; }
        public int BestMinFitPercent { get; set; }
        public int BestAvgFitPercent { get; set; }
        public IReadOnlyList<DuetSingerEvaluation> BestSingers { get; set; } = Array.Empty<DuetSingerEvaluation>();
        public string Label { get; set; } = string.Empty;
    }
}
