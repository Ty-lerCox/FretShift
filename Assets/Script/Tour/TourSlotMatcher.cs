#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace YARG.Tour
{
    /// <summary>
    /// Pure C# dynamic gig setlist generator and gig completion evaluator.
    /// Blends Official Setlist tracks and custom local songs via flexible slot rules with graceful fallback,
    /// guaranteeing every rolled setlist is playable and deduplicated.
    /// </summary>
    public static class TourSlotMatcher
    {
        public static List<RolledGigSlot> RollSetlist(
            TourGigDefinition gig,
            IReadOnlyList<TourSongCandidate> playablePool,
            Random rng,
            IReadOnlyCollection<string>? avoidHashesFromPreviousRoll = null)
        {
            var rolled = new List<RolledGigSlot>(gig.Slots.Count);
            if (playablePool == null || playablePool.Count == 0)
            {
                return rolled;
            }

            var usedHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < gig.Slots.Count; i++)
            {
                var rule = gig.Slots[i];
                if (rule.Kind == GigSlotKind.PlayerChoice)
                {
                    // Pre-fill with a smart default suggestion that the player can freely swap before starting!
                    var pick = PickCandidate(
                        playablePool,
                        usedHashes,
                        avoidHashesFromPreviousRoll,
                        rule,
                        rng,
                        out bool matchedAll,
                        out bool usedFallback);
                    if (pick != null)
                    {
                        usedHashes.Add(pick.SongHash);
                    }

                    rolled.Add(new RolledGigSlot
                    {
                        SlotIndex = i,
                        Rule = rule,
                        AssignedSong = pick,
                        MatchedAllPreferences = matchedAll,
                        UsedFallback = usedFallback,
                    });
                    continue;
                }

                var song = PickCandidate(
                    playablePool,
                    usedHashes,
                    avoidHashesFromPreviousRoll,
                    rule,
                    rng,
                    out bool fullMatch,
                    out bool fallback);
                if (song != null)
                {
                    usedHashes.Add(song.SongHash);
                }

                rolled.Add(new RolledGigSlot
                {
                    SlotIndex = i,
                    Rule = rule,
                    AssignedSong = song,
                    MatchedAllPreferences = fullMatch,
                    UsedFallback = fallback,
                });
            }

            return rolled;
        }

        private static TourSongCandidate? PickCandidate(
            IReadOnlyList<TourSongCandidate> pool,
            HashSet<string> usedHashes,
            IReadOnlyCollection<string>? avoidPrevious,
            GigSlotRule rule,
            Random rng,
            out bool matchedAll,
            out bool usedFallback)
        {
            matchedAll = true;
            usedFallback = false;

            var unused = pool.Where(s => !usedHashes.Contains(s.SongHash)).ToList();
            if (unused.Count == 0)
            {
                // Tiny library (< setlist size): allow reuse rather than returning empty
                unused = pool.ToList();
                usedFallback = true;
            }

            // On reroll, prefer songs not in the previous roll when alternatives exist
            var fresh = (avoidPrevious != null && avoidPrevious.Count > 0)
                ? unused.Where(s => !avoidPrevious.Contains(s.SongHash)).ToList()
                : unused;
            var baseCandidates = fresh.Count > 0 ? fresh : unused;

            if (rule.Kind == GigSlotKind.BlindAudition)
            {
                var unplayed = baseCandidates.Where(s => s.PlayCount == 0).ToList();
                if (unplayed.Count > 0)
                {
                    return PickWeighted(unplayed, rule, rng);
                }

                // Fallback: pick among lowest play counts
                usedFallback = true;
                matchedAll = false;
                int minPlays = baseCandidates.Min(s => s.PlayCount);
                var leastPlayed = baseCandidates.Where(s => s.PlayCount == minPlays).ToList();
                return PickWeighted(leastPlayed, rule, rng);
            }

            // Tier 1: Strict match on all requested rule filters (genre + year + difficulty + real guitar)
            var strict = baseCandidates.Where(s => MatchesStrict(s, rule)).ToList();
            if (strict.Count > 0)
            {
                return PickWeighted(strict, rule, rng);
            }

            // Tier 2: Relax difficulty / year, keep genre or real guitar preference
            usedFallback = true;
            matchedAll = false;
            var soft = baseCandidates.Where(s => MatchesSoft(s, rule)).ToList();
            if (soft.Count > 0)
            {
                return PickWeighted(soft, rule, rng);
            }

            // Tier 3: Any unused playable song (blended Official + Custom so a player is NEVER walled!)
            return PickWeighted(baseCandidates, rule, rng);
        }

        private static bool MatchesStrict(TourSongCandidate song, GigSlotRule rule)
        {
            if (rule.PreferRealGuitar && !song.HasRealGuitar)
            {
                return false;
            }

            if (rule.PreferredGenres != null && rule.PreferredGenres.Count > 0)
            {
                bool genreOk = rule.PreferredGenres.Any(g =>
                    !string.IsNullOrWhiteSpace(song.Genre) &&
                    song.Genre.IndexOf(g, StringComparison.OrdinalIgnoreCase) >= 0);
                if (!genreOk)
                {
                    return false;
                }
            }

            if (rule.YearMin.HasValue && (song.Year <= 0 || song.Year < rule.YearMin.Value))
            {
                return false;
            }

            if (rule.YearMax.HasValue && (song.Year <= 0 || song.Year > rule.YearMax.Value))
            {
                return false;
            }

            if (rule.MinDifficulty.HasValue && song.BandDifficulty >= 0 && song.BandDifficulty < rule.MinDifficulty.Value)
            {
                return false;
            }

            if (rule.MaxDifficulty.HasValue && song.BandDifficulty >= 0 && song.BandDifficulty > rule.MaxDifficulty.Value)
            {
                return false;
            }

            return true;
        }

        private static bool MatchesSoft(TourSongCandidate song, GigSlotRule rule)
        {
            if (rule.PreferRealGuitar && song.HasRealGuitar)
            {
                return true;
            }

            if (rule.PreferredGenres != null && rule.PreferredGenres.Count > 0)
            {
                if (rule.PreferredGenres.Any(g =>
                    !string.IsNullOrWhiteSpace(song.Genre) &&
                    song.Genre.IndexOf(g, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    return true;
                }
            }

            if (rule.YearMin.HasValue || rule.YearMax.HasValue)
            {
                int min = rule.YearMin ?? 1900;
                int max = rule.YearMax ?? 2100;
                if (song.Year >= min && song.Year <= max)
                {
                    return true;
                }
            }

            return false;
        }

        private static TourSongCandidate PickWeighted(
            List<TourSongCandidate> candidates,
            GigSlotRule rule,
            Random rng)
        {
            // Light weighting that blends Official Setlist + custom songs smoothly without excluding either
            var weighted = new List<(TourSongCandidate Song, int Weight)>(candidates.Count);
            int totalWeight = 0;
            foreach (var c in candidates)
            {
                int w = 10;
                if (rule.PreferOfficialSetlist && c.IsOfficialSetlist) w += 8;
                if (rule.PreferRealGuitar && c.HasRealGuitar) w += 15;
                if (c.PlayCount == 0) w += 4;
                weighted.Add((c, w));
                totalWeight += w;
            }

            int roll = rng.Next(0, Math.Max(1, totalWeight));
            int acc = 0;
            foreach (var item in weighted)
            {
                acc += item.Weight;
                if (roll < acc)
                {
                    return item.Song;
                }
            }

            return candidates[rng.Next(candidates.Count)];
        }

        public static (bool Passed, float AvgStars, float AvgPercent, string FailureReason) EvaluateGigOutcomes(
            TourGigDefinition gig,
            IReadOnlyList<TourGigSongOutcome> outcomes)
        {
            if (outcomes == null || outcomes.Count == 0)
            {
                return (false, 0f, 0f, "No songs completed.");
            }

            float avgStars = (float) outcomes.Average(o => Math.Clamp(o.BandStars, 0, 6));
            float avgPercent = (float) outcomes.Average(o => Math.Clamp(o.AverageHumanPercent, 0f, 1f));

            if (outcomes.Any(o => o.Failed))
            {
                return (false, avgStars, avgPercent, "Failed out during the set.");
            }

            if (gig.MinAverageStars > 0f && avgStars + 0.001f < gig.MinAverageStars)
            {
                return (false, avgStars, avgPercent,
                    $"Average rating {avgStars:0.0}* fell short of {gig.MinAverageStars:0.0}* requirement.");
            }

            if (gig.MinAveragePercent > 0f && avgPercent + 0.0005f < gig.MinAveragePercent)
            {
                return (false, avgStars, avgPercent,
                    $"Average accuracy {avgPercent * 100f:0.0}% fell short of {gig.MinAveragePercent * 100f:0.0}% requirement.");
            }

            return (true, avgStars, avgPercent, string.Empty);
        }
    }
}
