#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YARG.Tour
{
    /// <summary>
    /// Pure C# Tour setlist matcher, YARG stock-song detector, normalized RequiredSong resolver,
    /// and gig completion evaluator.
    /// </summary>
    public static class TourSlotMatcher
    {
        private static readonly HashSet<string> YargStockSources = new(StringComparer.OrdinalIgnoreCase)
        {
            "yarg",
            "yargdlc",
            "yarn",
        };

        private static readonly Regex TrailingBracketRegex =
            new(@"\s*(\([^)]*\)|\[[^\]]*\])\s*$", RegexOptions.Compiled);

        private static readonly Regex ArtistCoverTagRegex =
            new(@"\s*\((wavegroup|steve ouimette|harmonix|neversoft|cover|live|rb\d.*|gh\d.*)\)\s*",
                RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly string[] DisqualifiedTitleMarkers =
        {
            "2017 edition",
            "mute test",
            "4 ch test",
            "basic 2 playing notes",
            "basic 3 different notes",
            "basic 4 durations",
            "basic 5 chords",
            "starpower 2 combos",
            "starpower 3 whammy",
            "starpower 4 wail",
            "starpower 5 hammer",
            "starpower 6 pull",
            "whammy time",
        };

        /// <summary>
        /// Returns true when the song's <c>source</c> / <c>icon</c> identifies a stock YARG / YARN setlist track.
        /// </summary>
        public static bool IsYargStockSong(string? source)
        {
            if (source == null || string.IsNullOrWhiteSpace(source))
            {
                return false;
            }

            return YargStockSources.Contains(source.Trim());
        }

        public static string NormalizeCore(string? text)
        {
            if (text == null || string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            string decomposed = text.Trim().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length + 8);
            bool lastWasSpace = true;

            for (int i = 0; i < decomposed.Length; i++)
            {
                char c = decomposed[i];
                var cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                if (c == '&')
                {
                    if (!lastWasSpace)
                    {
                        sb.Append(' ');
                    }
                    sb.Append("and ");
                    lastWasSpace = true;
                    continue;
                }

                if (c == '\'' || c == '\u2019' || c == '`')
                {
                    // Drop apostrophes inside contractions ("Ain't" -> "aint", "Don't" -> "dont")
                    continue;
                }

                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(char.ToLowerInvariant(c));
                    lastWasSpace = false;
                }
                else if (!lastWasSpace)
                {
                    sb.Append(' ');
                    lastWasSpace = true;
                }
            }

            return sb.ToString().Trim();
        }

        public static string StripTrailingQualifiers(string? text)
        {
            if (text == null || string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            string current = text.Trim();
            while (TrailingBracketRegex.IsMatch(current))
            {
                string next = TrailingBracketRegex.Replace(current, string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(next) || next.Length == current.Length)
                {
                    break;
                }

                current = next;
            }

            return current;
        }

        public static string NormalizeArtist(string? artist)
        {
            if (artist == null || string.IsNullOrWhiteSpace(artist))
            {
                return string.Empty;
            }

            string cleaned = ArtistCoverTagRegex.Replace(artist, " ");
            cleaned = StripTrailingQualifiers(cleaned);
            string norm = NormalizeCore(cleaned);
            if (norm.StartsWith("the ", StringComparison.Ordinal) && norm.Length > 4)
            {
                norm = norm.Substring(4);
            }

            return norm;
        }

        private static bool IsDisqualifiedCandidate(TourSongCandidate cand)
        {
            if (IsYargStockSong(cand.Source))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(cand.Genre) &&
                string.Equals(cand.Genre.Trim(), "Meme", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string name = cand.Name ?? string.Empty;
            for (int i = 0; i < DisqualifiedTitleMarkers.Length; i++)
            {
                if (name.IndexOf(DisqualifiedTitleMarkers[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Resolves a classic game <see cref="GigSlotKind.RequiredSong"/> against installed songs using
        /// diacritic/punctuation-insensitive Title + Artist matching and smart preference scoring.
        /// Never returns a YARG stock song or meme/demo/mute-test variant when a real chart exists.
        /// </summary>
        public static TourSongCandidate? MatchRequiredSong(
            GigSlotRule rule,
            IReadOnlyList<TourSongCandidate> pool,
            HashSet<string>? usedHashes = null)
        {
            if (rule == null || pool == null || pool.Count == 0 || string.IsNullOrWhiteSpace(rule.RequiredTitle))
            {
                return null;
            }

            string reqExactTitle = NormalizeCore(rule.RequiredTitle);
            string reqStrippedTitle = NormalizeCore(StripTrailingQualifiers(rule.RequiredTitle));
            string reqArtist = NormalizeArtist(rule.RequiredArtist);
            bool hasArtistReq = !string.IsNullOrWhiteSpace(reqArtist);
            string sourceHint = (rule.RequiredSourceHint ?? string.Empty).Trim();

            TourSongCandidate? best = null;
            int bestScore = int.MinValue;

            for (int i = 0; i < pool.Count; i++)
            {
                var cand = pool[i];
                if (usedHashes != null && usedHashes.Contains(cand.SongHash))
                {
                    continue;
                }

                if (IsDisqualifiedCandidate(cand))
                {
                    continue;
                }

                string candExactTitle = NormalizeCore(cand.Name);
                string candStrippedTitle = NormalizeCore(StripTrailingQualifiers(cand.Name));

                int score = 0;
                if (candExactTitle == reqExactTitle)
                {
                    score += 140;
                }
                else if (!string.IsNullOrWhiteSpace(reqStrippedTitle) &&
                         (candStrippedTitle == reqStrippedTitle ||
                          candExactTitle == reqStrippedTitle ||
                          candStrippedTitle == reqExactTitle))
                {
                    score += 100;
                }
                else
                {
                    continue;
                }

                if (hasArtistReq)
                {
                    string candArtist = NormalizeArtist(cand.Artist);
                    if (candArtist == reqArtist)
                    {
                        score += 140;
                    }
                    else if (!string.IsNullOrWhiteSpace(candArtist) &&
                             (candArtist.StartsWith(reqArtist, StringComparison.Ordinal) ||
                              reqArtist.StartsWith(candArtist, StringComparison.Ordinal)))
                    {
                        score += 75;
                    }
                    else
                    {
                        continue;
                    }
                }

                if (!string.IsNullOrWhiteSpace(sourceHint) &&
                    string.Equals((cand.Source ?? string.Empty).Trim(), sourceHint, StringComparison.OrdinalIgnoreCase))
                {
                    score += 80;
                }

                // Prefer standard master charts over special/co-op/demo/convert variants
                string rawName = cand.Name ?? string.Empty;
                if (rawName.IndexOf("vocal version", StringComparison.OrdinalIgnoreCase) >= 0) score -= 120;
                if (rawName.IndexOf("(co-op)", StringComparison.OrdinalIgnoreCase) >= 0) score -= 60;
                if (rawName.IndexOf("demo)", StringComparison.OrdinalIgnoreCase) >= 0) score -= 150;
                if (rawName.IndexOf("convert)", StringComparison.OrdinalIgnoreCase) >= 0) score -= 25;

                if (cand.BandDifficulty >= 0) score += 20;
                if (cand.HasRealGuitar) score += 5;

                if (best == null || score > bestScore ||
                    (score == bestScore && rawName.Length < (best.Name?.Length ?? int.MaxValue)))
                {
                    best = cand;
                    bestScore = score;
                }
            }

            return best;
        }

        public static TourGigReadiness EvaluateGigReadiness(
            TourGigDefinition gig,
            IReadOnlyList<TourSongCandidate> playablePool,
            IReadOnlyList<TourSongCandidate>? fullLibraryPool = null)
        {
            var readiness = new TourGigReadiness
            {
                TotalSlots = gig.Slots.Count,
            };

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rule in gig.Slots)
            {
                if (rule.Kind != GigSlotKind.RequiredSong)
                {
                    continue;
                }

                readiness.RequiredSlots++;
                var playableMatch = MatchRequiredSong(rule, playablePool, used);
                if (playableMatch != null)
                {
                    used.Add(playableMatch.SongHash);
                    readiness.InstalledPlayable++;
                    continue;
                }

                if (fullLibraryPool != null)
                {
                    var installedElsewhere = MatchRequiredSong(rule, fullLibraryPool, used);
                    if (installedElsewhere != null)
                    {
                        readiness.InstalledWrongInstrument++;
                        continue;
                    }
                }

                readiness.MissingRequired++;
            }

            return readiness;
        }

        public static List<RolledGigSlot> RollSetlist(
            TourGigDefinition gig,
            IReadOnlyList<TourSongCandidate> playablePool,
            Random rng,
            IReadOnlyCollection<string>? avoidHashesFromPreviousRoll = null,
            IReadOnlyList<TourSongCandidate>? fullLibraryPool = null)
        {
            var rolled = new List<RolledGigSlot>(gig.Slots.Count);
            if (gig.Slots.Count == 0)
            {
                return rolled;
            }

            // Exclude YARG stock songs & meme/tutorial entries from Tour rolling whenever non-stock songs exist
            var rawPool = playablePool ?? Array.Empty<TourSongCandidate>();
            var nonStockPool = rawPool.Where(c => !IsDisqualifiedCandidate(c)).ToList();
            var dynamicPool = nonStockPool.Count > 0 ? nonStockPool : rawPool.ToList();

            var usedHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // First pass: resolve fixed RequiredSong slots so Dynamic/PlayerChoice slots never collide with them
            var preResolved = new TourSongCandidate?[gig.Slots.Count];
            var missingFlags = new bool[gig.Slots.Count];
            var wrongInstFlags = new bool[gig.Slots.Count];
            var wrongInstLabels = new string?[gig.Slots.Count];

            for (int i = 0; i < gig.Slots.Count; i++)
            {
                var rule = gig.Slots[i];
                if (rule.Kind != GigSlotKind.RequiredSong)
                {
                    continue;
                }

                var match = MatchRequiredSong(rule, nonStockPool, usedHashes);
                if (match != null)
                {
                    usedHashes.Add(match.SongHash);
                    preResolved[i] = match;
                }
                else
                {
                    var installedOther = fullLibraryPool != null
                        ? MatchRequiredSong(rule, fullLibraryPool, usedHashes)
                        : null;
                    if (installedOther != null)
                    {
                        wrongInstFlags[i] = true;
                        wrongInstLabels[i] = $"{installedOther.Name} — {installedOther.Artist}";
                    }
                    else
                    {
                        missingFlags[i] = true;
                    }
                }
            }

            for (int i = 0; i < gig.Slots.Count; i++)
            {
                var rule = gig.Slots[i];
                if (rule.Kind == GigSlotKind.RequiredSong)
                {
                    rolled.Add(new RolledGigSlot
                    {
                        SlotIndex = i,
                        Rule = rule,
                        AssignedSong = preResolved[i],
                        MatchedAllPreferences = preResolved[i] != null,
                        UsedFallback = false,
                        IsMissingRequiredSong = missingFlags[i],
                        InstalledButUnplayableForBand = wrongInstFlags[i],
                        InstalledUnplayableLabel = wrongInstLabels[i],
                    });
                    continue;
                }

                if (dynamicPool.Count == 0)
                {
                    rolled.Add(new RolledGigSlot
                    {
                        SlotIndex = i,
                        Rule = rule,
                        AssignedSong = null,
                        MatchedAllPreferences = false,
                        UsedFallback = true,
                    });
                    continue;
                }

                var song = PickCandidate(
                    dynamicPool,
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

            if (!string.IsNullOrWhiteSpace(rule.RequiredSourceHint))
            {
                string hint = rule.RequiredSourceHint!.Trim();
                string src = (song.Source ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(src) ||
                    src.IndexOf(hint, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }

            if (!string.IsNullOrWhiteSpace(rule.RequiredArtist))
            {
                string reqArtist = NormalizeArtist(rule.RequiredArtist);
                string candArtist = NormalizeArtist(song.Artist);
                if (string.IsNullOrEmpty(candArtist) ||
                    (candArtist != reqArtist &&
                     !candArtist.StartsWith(reqArtist, StringComparison.Ordinal) &&
                     !reqArtist.StartsWith(candArtist, StringComparison.Ordinal)))
                {
                    return false;
                }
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
            if (!string.IsNullOrWhiteSpace(rule.RequiredSourceHint))
            {
                string hint = rule.RequiredSourceHint!.Trim();
                string src = (song.Source ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(src) &&
                    src.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            if (!string.IsNullOrWhiteSpace(rule.RequiredArtist))
            {
                string reqArtist = NormalizeArtist(rule.RequiredArtist);
                string candArtist = NormalizeArtist(song.Artist);
                if (!string.IsNullOrEmpty(candArtist) &&
                    (candArtist == reqArtist ||
                     candArtist.StartsWith(reqArtist, StringComparison.Ordinal) ||
                     reqArtist.StartsWith(candArtist, StringComparison.Ordinal)))
                {
                    return true;
                }
            }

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
