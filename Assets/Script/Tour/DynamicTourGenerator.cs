#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace YARG.Tour
{
    /// <summary>
    /// Pure, deterministic C# generator that synthesizes searchable virtual <see cref="TourDefinition"/>s
    /// directly from any installed song library:
    /// - Artist / Cover Band Tours (<c>artist_&lt;slug&gt;</c>) for every artist with >= 3 playable songs
    /// - Genre Tours (<c>genre_&lt;slug&gt;</c>) for every genre with >= 6 songs
    /// - Decade Tours (<c>decade_1970s</c>..<c>decade_2020s</c>) for every decade with >= 6 songs
    /// - Source / DLC Pack Tours (<c>source_&lt;slug&gt;</c>) for every source pack with >= 6 songs
    /// </summary>
    public static class DynamicTourGenerator
    {
        public const int MIN_ARTIST_SONGS = 3;
        public const int MIN_GENRE_SONGS = 6;
        public const int MIN_DECADE_SONGS = 6;
        public const int MIN_SOURCE_SONGS = 6;

        private static readonly int[] SupportedDecades = { 1970, 1980, 1990, 2000, 2010, 2020 };

        private static readonly string[] ProgressiveGigTitles =
        {
            "1. Opening Set",
            "2. Club Headliner",
            "3. Theater Showcase",
            "4. Arena Showcase",
            "5. Festival Mainstage",
            "6. Encore Finale",
        };

        private static readonly string[] ProgressiveVenueNames =
        {
            "Local Dive Stage",
            "Underground Club",
            "Downtown Theater",
            "Metro Arena",
            "Festival Mainstage",
            "World Stadium Dome",
        };

        private static readonly Dictionary<string, string> FriendlySourceNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["rb1"] = "Rock Band 1",
            ["rb2"] = "Rock Band 2",
            ["rb3"] = "Rock Band 3",
            ["rb4"] = "Rock Band 4",
            ["rbdlc"] = "Rock Band DLC",
            ["rb1dlc"] = "Rock Band 1 DLC",
            ["rb2dlc"] = "Rock Band 2 DLC",
            ["rb3dlc"] = "Rock Band 3 DLC",
            ["rb4dlc"] = "Rock Band 4 DLC",
            ["rbtp"] = "Rock Band Track Packs",
            ["rbn"] = "Rock Band Network",
            ["gh1"] = "Guitar Hero 1",
            ["gh2"] = "Guitar Hero II",
            ["gh3"] = "Guitar Hero III",
            ["ghwt"] = "Guitar Hero World Tour",
            ["gh5"] = "Guitar Hero 5",
            ["ghm"] = "Guitar Hero: Metallica",
            ["ghwor"] = "Guitar Hero: Warriors of Rock",
            ["ghsh"] = "Guitar Hero: Smash Hits",
            ["ghvh"] = "Guitar Hero: Van Halen",
            ["customs"] = "Community Customs",
            ["custom"] = "Community Customs",
            ["c3"] = "C3 Customs",
            ["yarg"] = "YARG Official Setlist",
            ["yargdlc"] = "YARG DLC",
        };

        public static List<TourDefinition> GenerateAll(IReadOnlyList<TourSongCandidate>? library)
        {
            var results = new List<TourDefinition>();
            if (library == null || library.Count == 0)
            {
                return results;
            }

            // Exclude meme/demo/tutorial tracks; exclude stock YARG tracks from Artist/Genre/Decade when custom/legacy tracks exist
            var cleanAll = library.Where(c => !IsNonTourUtilitySong(c)).ToList();
            bool hasNonStock = cleanAll.Any(c => !TourSlotMatcher.IsYargStockSong(c.Source));
            var primaryPool = hasNonStock
                ? cleanAll.Where(c => !TourSlotMatcher.IsYargStockSong(c.Source)).ToList()
                : cleanAll;

            GenerateArtistTours(primaryPool, results);
            GenerateGenreTours(primaryPool, results);
            GenerateDecadeTours(primaryPool, results);
            GenerateSourceTours(cleanAll, results);

            return results;
        }

        public static string Slugify(string? text)
        {
            string norm = TourSlotMatcher.NormalizeCore(text);
            if (string.IsNullOrEmpty(norm))
            {
                return "unknown";
            }

            var sb = new StringBuilder(norm.Length);
            bool lastUnderscore = false;
            for (int i = 0; i < norm.Length; i++)
            {
                char c = norm[i];
                if (char.IsLetterOrDigit(c))
                {
                    sb.Append(c);
                    lastUnderscore = false;
                }
                else if (!lastUnderscore && sb.Length > 0)
                {
                    sb.Append('_');
                    lastUnderscore = true;
                }
            }

            string slug = sb.ToString().Trim('_');
            if (slug.Length > 48)
            {
                slug = slug.Substring(0, 48).Trim('_');
            }
            return slug.Length > 0 ? slug : "unknown";
        }

        private static bool IsNonTourUtilitySong(TourSongCandidate c)
        {
            if (c == null || string.IsNullOrWhiteSpace(c.Name))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(c.Genre) &&
                string.Equals(c.Genre.Trim(), "Meme", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string name = c.Name;
            return name.IndexOf("mute test", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("4 ch test", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("basic 2 playing notes", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("basic 3 different notes", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("basic 4 durations", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("basic 5 chords", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("starpower 2 combos", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("whammy time", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void GenerateArtistTours(List<TourSongCandidate> pool, List<TourDefinition> target)
        {
            var byArtist = new Dictionary<string, List<TourSongCandidate>>(StringComparer.Ordinal);
            foreach (var song in pool)
            {
                string normArtist = TourSlotMatcher.NormalizeArtist(song.Artist);
                if (string.IsNullOrWhiteSpace(normArtist) || normArtist == "unknown artist" || normArtist == "various artists")
                {
                    continue;
                }

                if (!byArtist.TryGetValue(normArtist, out var list))
                {
                    list = new List<TourSongCandidate>();
                    byArtist[normArtist] = list;
                }
                list.Add(song);
            }

            var orderedGroups = byArtist
                .Where(kv => kv.Value.Count >= MIN_ARTIST_SONGS)
                .OrderByDescending(kv => kv.Value.Count)
                .ThenBy(kv => kv.Key, StringComparer.Ordinal);

            foreach (var kv in orderedGroups)
            {
                // Deduplicate identical titles per artist (prefer non-demo, highest metadata quality)
                var uniqueTracks = DeduplicateArtistTracks(kv.Value);
                if (uniqueTracks.Count < MIN_ARTIST_SONGS)
                {
                    continue;
                }

                string displayArtist = PickCanonicalArtistDisplayName(uniqueTracks);
                string slug = Slugify(kv.Key);
                string tourId = $"artist_{slug}";

                // Sort ascending by difficulty (fallback 2), then year, then title
                uniqueTracks.Sort((a, b) =>
                {
                    int da = a.BandDifficulty >= 0 ? a.BandDifficulty : 2;
                    int db = b.BandDifficulty >= 0 ? b.BandDifficulty : 2;
                    int cmp = da.CompareTo(db);
                    if (cmp != 0) return cmp;
                    cmp = a.Year.CompareTo(b.Year);
                    if (cmp != 0) return cmp;
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });

                // Cap at 24 ascending tracks (6 gigs x 4 songs max) so massive artists remain brisk & focused
                var selectedTracks = uniqueTracks.Count <= 24
                    ? uniqueTracks
                    : SampleAscendingSubset(uniqueTracks, 24);

                var chunks = ChunkIntoProgressiveGigs(selectedTracks);
                int gigCount = chunks.Count;
                var gigs = new List<TourGigDefinition>(gigCount);

                for (int i = 0; i < gigCount; i++)
                {
                    var chunk = chunks[i];
                    int era = ComputeEraForGigIndex(i, gigCount);
                    bool isFinale = i == gigCount - 1 && gigCount >= 2;
                    bool isHeadliner = isFinale || (gigCount >= 4 && i == gigCount / 2);

                    string gigTitle = gigCount == 1
                        ? "1. Tribute Showcase"
                        : isFinale
                            ? $"{i + 1}. Encore Finale"
                            : i < ProgressiveGigTitles.Length
                                ? ProgressiveGigTitles[i]
                                : $"{i + 1}. Setlist Stop #{i + 1}";

                    var slots = new List<GigSlotRule>(chunk.Count);
                    for (int s = 0; s < chunk.Count; s++)
                    {
                        var track = chunk[s];
                        slots.Add(new GigSlotRule
                        {
                            Kind = GigSlotKind.RequiredSong,
                            Label = s == chunk.Count - 1 && isFinale ? "Encore Closer" : $"Track {s + 1}",
                            RequiredTitle = track.Name,
                            RequiredArtist = displayArtist,
                            RequiredSourceHint = string.IsNullOrWhiteSpace(track.Source) ? null : track.Source,
                        });
                    }

                    var mods = new List<GigModifierKind>();
                    float minStars = 0f;
                    if (isHeadliner)
                    {
                        mods.Add(GigModifierKind.LabelScout);
                        minStars = era >= 3 ? 4.5f : 4.0f;
                    }
                    if (isFinale && era >= 3)
                    {
                        mods.Add(GigModifierKind.RowdyCrowd);
                    }

                    gigs.Add(new TourGigDefinition
                    {
                        Id = $"{tourId}_gig{i + 1}",
                        CampaignId = tourId,
                        CampaignName = $"{displayArtist} Tribute Tour",
                        BandFormat = "Full Band",
                        VenueId = $"dyn_venue_era{era}",
                        VenueName = ProgressiveVenueNames[Math.Clamp(i, 0, ProgressiveVenueNames.Length - 1)],
                        RequiredEra = era,
                        Name = gigTitle,
                        Description = $"Progressive {displayArtist} cover-band set ({chunk.Count} songs, Era {era}).",
                        IsHeadliner = isHeadliner,
                        BonusCash = 260 + era * 240 + (isHeadliner ? 220 : 0),
                        BonusFans = 110 + era * 150 + (isHeadliner ? 180 : 0),
                        ForgeTokenReward = isFinale ? 1 : 0,
                        MinAverageStars = minStars,
                        Modifiers = mods,
                        Slots = slots,
                    });
                }

                var tags = new List<string> { "dynamic_tribute", "artist_cover", slug };
                var topGenre = uniqueTracks
                    .Where(t => !string.IsNullOrWhiteSpace(t.Genre))
                    .GroupBy(t => t.Genre.Trim(), StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(g => g.Count())
                    .Select(g => g.Key)
                    .FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(topGenre))
                {
                    tags.Add(Slugify(topGenre));
                }

                var (artistUnlockTag, artistShopTags) = ResolveDynamicShopUnlockTags(
                    TourCategory.Artist, topGenre ?? displayArtist, uniqueTracks);
                foreach (string shopTag in artistShopTags)
                {
                    if (!tags.Contains(shopTag, StringComparer.OrdinalIgnoreCase))
                    {
                        tags.Add(shopTag);
                    }
                }

                target.Add(new TourDefinition
                {
                    Id = tourId,
                    Name = $"{displayArtist} Tribute Tour",
                    Subtitle = $"{uniqueTracks.Count} Installed Tracks · {gigCount} Progressive Gigs",
                    Description = $"Play through {displayArtist}'s catalog in ascending difficulty from Opening Set to Encore Finale.",
                    Category = TourCategory.Artist,
                    BandFormat = "Full Band",
                    Tags = tags,
                    DifficultyProgression = gigCount > 1 ? $"Era 1 -> Era {gigs[gigs.Count - 1].RequiredEra}" : "Era 1 Showcase",
                    CompletionBonusCash = 600 + gigCount * 250,
                    CompletionBonusFans = 350 + gigCount * 220,
                    CompletionForgeTokens = gigCount >= 3 ? 1 : 0,
                    UnlockShopTag = artistUnlockTag,
                    IsDynamic = true,
                    Gigs = gigs,
                });
            }
        }

        private static void GenerateGenreTours(List<TourSongCandidate> pool, List<TourDefinition> target)
        {
            var byGenre = new Dictionary<string, List<TourSongCandidate>>(StringComparer.OrdinalIgnoreCase);
            foreach (var song in pool)
            {
                string genre = (song.Genre ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(genre) ||
                    string.Equals(genre, "Unknown", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(genre, "Other", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!byGenre.TryGetValue(genre, out var list))
                {
                    list = new List<TourSongCandidate>();
                    byGenre[genre] = list;
                }
                list.Add(song);
            }

            foreach (var kv in byGenre
                .Where(g => g.Value.Count >= MIN_GENRE_SONGS)
                .OrderByDescending(g => g.Value.Count)
                .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
            {
                string genreName = kv.Key;
                int count = kv.Value.Count;
                string slug = Slugify(genreName);
                string tourId = $"genre_{slug}";
                int gigCount = count >= 24 ? 6 : count >= 14 ? 5 : 4;

                var gigs = BuildRuleBasedProgressiveGigs(
                    tourId,
                    $"{genreName} World Circuit",
                    gigCount,
                    $"Dynamic {genreName} setlist escalating in intensity.",
                    (slotIdx, minDiff, maxDiff) => new GigSlotRule
                    {
                        Kind = GigSlotKind.DynamicRule,
                        Label = $"{genreName} Pick #{slotIdx + 1}",
                        PreferredGenres = new List<string> { genreName },
                        MinDifficulty = minDiff,
                        MaxDifficulty = maxDiff,
                    });

                var genreTags = new List<string> { "genre_circuit", slug };
                var (genreUnlockTag, genreShopTags) = ResolveDynamicShopUnlockTags(
                    TourCategory.Genre, genreName, kv.Value);
                foreach (string shopTag in genreShopTags)
                {
                    if (!genreTags.Contains(shopTag, StringComparer.OrdinalIgnoreCase))
                    {
                        genreTags.Add(shopTag);
                    }
                }

                target.Add(new TourDefinition
                {
                    Id = tourId,
                    Name = $"{genreName} World Circuit",
                    Subtitle = $"{count} Library Tracks · {gigCount} Escalating Gigs",
                    Description = $"Dynamic progressive {genreName} tour generated directly from your installed song library.",
                    Category = TourCategory.Genre,
                    BandFormat = "Full Band",
                    Tags = genreTags,
                    DifficultyProgression = "Era 1 -> Era 4",
                    CompletionBonusCash = 1200 + gigCount * 200,
                    CompletionBonusFans = 800 + gigCount * 200,
                    CompletionForgeTokens = 1,
                    UnlockShopTag = genreUnlockTag,
                    IsDynamic = true,
                    Gigs = gigs,
                });
            }
        }

        private static void GenerateDecadeTours(List<TourSongCandidate> pool, List<TourDefinition> target)
        {
            foreach (int decade in SupportedDecades)
            {
                int yearMin = decade;
                int yearMax = decade + 9;
                var decadeTracks = pool.Where(s => s.Year >= yearMin && s.Year <= yearMax).ToList();
                int count = decadeTracks.Count;
                if (count < MIN_DECADE_SONGS)
                {
                    continue;
                }

                string tourId = $"decade_{decade}s";
                string tourName = $"{decade}s Era Anthology";
                int gigCount = count >= 24 ? 6 : count >= 14 ? 5 : 4;

                var gigs = BuildRuleBasedProgressiveGigs(
                    tourId,
                    tourName,
                    gigCount,
                    $"Ascending {decade}s hits ({yearMin}–{yearMax}) rolled from your library.",
                    (slotIdx, minDiff, maxDiff) => new GigSlotRule
                    {
                        Kind = GigSlotKind.DynamicRule,
                        Label = $"{decade}s Track #{slotIdx + 1}",
                        YearMin = yearMin,
                        YearMax = yearMax,
                        MinDifficulty = minDiff,
                        MaxDifficulty = maxDiff,
                    });

                var decadeTags = new List<string> { "decade_tour", $"{decade}s", $"decade_{decade}s" };
                var (decadeUnlockTag, decadeShopTags) = ResolveDynamicShopUnlockTags(
                    TourCategory.Decade, $"{decade}s", decadeTracks, decade: decade);
                foreach (string shopTag in decadeShopTags)
                {
                    if (!decadeTags.Contains(shopTag, StringComparer.OrdinalIgnoreCase))
                    {
                        decadeTags.Add(shopTag);
                    }
                }

                target.Add(new TourDefinition
                {
                    Id = tourId,
                    Name = tourName,
                    Subtitle = $"{count} Songs ({yearMin}–{yearMax}) · {gigCount} Progressive Gigs",
                    Description = $"Travel across the {decade}s from warm-up radio hits to stadium headliners.",
                    Category = TourCategory.Decade,
                    BandFormat = "Full Band",
                    Tags = decadeTags,
                    DifficultyProgression = "Era 1 -> Era 4",
                    CompletionBonusCash = 1500,
                    CompletionBonusFans = 1100,
                    CompletionForgeTokens = 1,
                    UnlockShopTag = decadeUnlockTag,
                    IsDynamic = true,
                    Gigs = gigs,
                });
            }
        }

        private static void GenerateSourceTours(List<TourSongCandidate> pool, List<TourDefinition> target)
        {
            var bySource = new Dictionary<string, List<TourSongCandidate>>(StringComparer.OrdinalIgnoreCase);
            foreach (var song in pool)
            {
                string src = (song.Source ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(src))
                {
                    continue;
                }

                if (!bySource.TryGetValue(src, out var list))
                {
                    list = new List<TourSongCandidate>();
                    bySource[src] = list;
                }
                list.Add(song);
            }

            foreach (var kv in bySource
                .Where(s => s.Value.Count >= MIN_SOURCE_SONGS)
                .OrderByDescending(s => s.Value.Count)
                .ThenBy(s => s.Key, StringComparer.OrdinalIgnoreCase))
            {
                string rawSource = kv.Key;
                int count = kv.Value.Count;
                string slug = Slugify(rawSource);
                string tourId = $"source_{slug}";
                string displaySource = FriendlySourceNames.TryGetValue(rawSource, out var friendly)
                    ? friendly
                    : rawSource.ToUpperInvariant();
                string tourName = $"{displaySource} Pack Tour";
                int gigCount = count >= 24 ? 6 : count >= 14 ? 5 : 4;

                var gigs = BuildRuleBasedProgressiveGigs(
                    tourId,
                    tourName,
                    gigCount,
                    $"Escalating setlist drawn from your installed {displaySource} collection.",
                    (slotIdx, minDiff, maxDiff) => new GigSlotRule
                    {
                        Kind = GigSlotKind.DynamicRule,
                        Label = $"{displaySource} Pick #{slotIdx + 1}",
                        RequiredSourceHint = rawSource,
                        MinDifficulty = minDiff,
                        MaxDifficulty = maxDiff,
                    });

                var sourceTags = new List<string> { "source_pack", slug, rawSource.ToLowerInvariant(), $"source_{slug}" };
                var (sourceUnlockTag, sourceShopTags) = ResolveDynamicShopUnlockTags(
                    TourCategory.GameAndDlc, displaySource, kv.Value, rawSource: rawSource);
                foreach (string shopTag in sourceShopTags)
                {
                    if (!sourceTags.Contains(shopTag, StringComparer.OrdinalIgnoreCase))
                    {
                        sourceTags.Add(shopTag);
                    }
                }

                target.Add(new TourDefinition
                {
                    Id = tourId,
                    Name = tourName,
                    Subtitle = $"{count} Installed Pack Tracks · {gigCount} Gigs",
                    Description = $"Auto-generated pack tour featuring {displaySource} tracks sorted from opener to finale.",
                    Category = TourCategory.GameAndDlc,
                    BandFormat = "Full Band",
                    Tags = sourceTags,
                    DifficultyProgression = "Era 1 -> Era 4",
                    CompletionBonusCash = 1400,
                    CompletionBonusFans = 1000,
                    CompletionForgeTokens = 1,
                    UnlockShopTag = sourceUnlockTag,
                    IsDynamic = true,
                    Gigs = gigs,
                });
            }
        }

        private static List<TourGigDefinition> BuildRuleBasedProgressiveGigs(
            string tourId,
            string tourName,
            int gigCount,
            string baseDescription,
            Func<int, int?, int?, GigSlotRule> ruleFactory)
        {
            var gigs = new List<TourGigDefinition>(gigCount);
            for (int i = 0; i < gigCount; i++)
            {
                int era = ComputeEraForGigIndex(i, gigCount);
                bool isFinale = i == gigCount - 1;
                bool isHeadliner = isFinale || i == gigCount / 2;
                int songCount = isFinale ? 4 : 3;

                // Escalate difficulty windows smoothly across gigs (0..2 -> 1..3 -> 2..4 -> 3..5 -> 4..6)
                int minDiff = Math.Min(4, i);
                int maxDiff = Math.Min(6, i + 2);

                var slots = new List<GigSlotRule>(songCount);
                for (int s = 0; s < songCount; s++)
                {
                    if (isFinale && s == songCount - 1)
                    {
                        slots.Add(new GigSlotRule
                        {
                            Kind = GigSlotKind.PlayerChoice,
                            Label = "Encore (Your Pick)",
                        });
                    }
                    else
                    {
                        slots.Add(ruleFactory(s, minDiff, maxDiff));
                    }
                }

                var mods = new List<GigModifierKind>();
                float minStars = 0f;
                if (isHeadliner)
                {
                    mods.Add(GigModifierKind.LabelScout);
                    minStars = era >= 3 ? 4.5f : 4.0f;
                }
                if (isFinale)
                {
                    mods.Add(GigModifierKind.RowdyCrowd);
                }

                gigs.Add(new TourGigDefinition
                {
                    Id = $"{tourId}_gig{i + 1}",
                    CampaignId = tourId,
                    CampaignName = tourName,
                    BandFormat = "Full Band",
                    VenueId = $"dyn_venue_era{era}",
                    VenueName = ProgressiveVenueNames[Math.Clamp(i, 0, ProgressiveVenueNames.Length - 1)],
                    RequiredEra = era,
                    Name = i < ProgressiveGigTitles.Length ? ProgressiveGigTitles[i] : $"{i + 1}. Setlist Stop #{i + 1}",
                    Description = baseDescription,
                    IsHeadliner = isHeadliner,
                    BonusCash = 300 + era * 350 + (isHeadliner ? 300 : 0),
                    BonusFans = 130 + era * 220 + (isHeadliner ? 250 : 0),
                    ForgeTokenReward = isFinale ? 1 : 0,
                    MinAverageStars = minStars,
                    Modifiers = mods,
                    Slots = slots,
                });
            }

            return gigs;
        }

        private static List<TourSongCandidate> DeduplicateArtistTracks(List<TourSongCandidate> songs)
        {
            var bestByTitle = new Dictionary<string, TourSongCandidate>(StringComparer.Ordinal);
            foreach (var s in songs)
            {
                string key = TourSlotMatcher.NormalizeCore(TourSlotMatcher.StripTrailingQualifiers(s.Name));
                if (string.IsNullOrEmpty(key)) continue;

                if (!bestByTitle.TryGetValue(key, out var existing))
                {
                    bestByTitle[key] = s;
                }
                else
                {
                    // Prefer chart with known band difficulty, Real Guitar, or shorter cleaner title
                    int scoreNew = (s.BandDifficulty >= 0 ? 10 : 0) + (s.HasRealGuitar ? 5 : 0) - (s.Name.Length / 10);
                    int scoreOld = (existing.BandDifficulty >= 0 ? 10 : 0) + (existing.HasRealGuitar ? 5 : 0) - (existing.Name.Length / 10);
                    if (scoreNew > scoreOld)
                    {
                        bestByTitle[key] = s;
                    }
                }
            }

            return bestByTitle.Values.ToList();
        }

        private static string PickCanonicalArtistDisplayName(List<TourSongCandidate> songs)
        {
            return songs
                .Where(s => !string.IsNullOrWhiteSpace(s.Artist))
                .GroupBy(s => TourSlotMatcher.StripTrailingQualifiers(s.Artist).Trim(), StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key.Length)
                .Select(g => g.Key)
                .FirstOrDefault() ?? "Artist";
        }

        private static List<TourSongCandidate> SampleAscendingSubset(List<TourSongCandidate> sorted, int targetCount)
        {
            var picked = new List<TourSongCandidate>(targetCount);
            double step = (double) (sorted.Count - 1) / Math.Max(1, targetCount - 1);
            var usedIdx = new HashSet<int>();
            for (int i = 0; i < targetCount; i++)
            {
                int idx = Math.Clamp((int) Math.Round(i * step), 0, sorted.Count - 1);
                while (usedIdx.Contains(idx) && idx < sorted.Count - 1) idx++;
                if (usedIdx.Add(idx))
                {
                    picked.Add(sorted[idx]);
                }
            }
            return picked;
        }

        private static List<List<TourSongCandidate>> ChunkIntoProgressiveGigs(List<TourSongCandidate> sorted)
        {
            int n = sorted.Count;
            int chunkSize = n <= 5 ? n : n <= 8 ? 3 : n <= 16 ? 3 : 4;
            var chunks = new List<List<TourSongCandidate>>();
            int cursor = 0;
            while (cursor < n)
            {
                int remaining = n - cursor;
                int take = remaining <= chunkSize + 1 && remaining <= 4 ? remaining : Math.Min(chunkSize, remaining);
                chunks.Add(sorted.GetRange(cursor, take));
                cursor += take;
            }
            return chunks;
        }

        private static int ComputeEraForGigIndex(int index, int totalGigs)
        {
            if (totalGigs <= 1) return 1;
            double pct = (double) index / (totalGigs - 1);
            if (pct <= 0.25) return 1;
            if (pct <= 0.55) return 2;
            if (pct <= 0.82) return 3;
            return 4;
        }

        /// <summary>
        /// Maps dynamically synthesized Artist, Genre, Decade, and Source tours onto real Tour Gear Shop
        /// unlock tags (<c>artist_cover</c>, <c>dynamic_tribute</c>, <c>90s_grunge</c>, <c>classic_rock</c>,
        /// <c>indie_pop</c>, <c>metal_shred</c>, <c>real_guitar</c>) so dynamic tours surface genuine
        /// Tour-Exclusive Shop Unlocks instead of 0 unlocks.
        /// </summary>
        public static (string UnlockShopTag, List<string> ShopTags) ResolveDynamicShopUnlockTags(
            TourCategory category,
            string? primaryLabel,
            IReadOnlyList<TourSongCandidate>? tracks,
            int? decade = null,
            string? rawSource = null)
        {
            var matched = new List<string>(4);
            void AddTag(string t)
            {
                if (!string.IsNullOrWhiteSpace(t) && !matched.Contains(t, StringComparer.OrdinalIgnoreCase))
                {
                    matched.Add(t);
                }
            }

            string label = (primaryLabel ?? string.Empty).Trim().ToLowerInvariant();
            string src = (rawSource ?? string.Empty).Trim().ToLowerInvariant();

            // Dominant genre & decade from the tour's track pool
            string topGenre = string.Empty;
            int tracks90s = 0;
            int tracks70s80s = 0;
            int tracksModern = 0;
            int realGuitarTracks = 0;
            int totalTracks = tracks?.Count ?? 0;

            if (tracks != null && totalTracks > 0)
            {
                var genreCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < totalTracks; i++)
                {
                    var tr = tracks[i];
                    if (tr.HasRealGuitar) realGuitarTracks++;
                    if (tr.Year is >= 1990 and <= 1999) tracks90s++;
                    else if (tr.Year is >= 1960 and <= 1989) tracks70s80s++;
                    else if (tr.Year >= 2010) tracksModern++;

                    string g = (tr.Genre ?? string.Empty).Trim();
                    if (g.Length > 0)
                    {
                        genreCounts.TryGetValue(g, out int prev);
                        genreCounts[g] = prev + 1;
                    }
                }

                int bestCount = 0;
                foreach (var kv in genreCounts)
                {
                    if (kv.Value > bestCount)
                    {
                        bestCount = kv.Value;
                        topGenre = kv.Key.ToLowerInvariant();
                    }
                }
            }

            string combinedGenre = $"{label} {topGenre}";

            if (category == TourCategory.Artist)
            {
                AddTag("artist_cover");
                AddTag("dynamic_tribute");
            }

            // Thematic Genre / Era / Source Shop Tag Classification
            bool isMetal = ContainsAny(combinedGenre, "metal", "thrash", "shred", "hardcore", "deathcore", "prog")
                || src == "ghm";
            bool isGrunge90s = ContainsAny(combinedGenre, "grunge", "alternative", "alt-rock", "alt rock", "punk", "emo", "skate")
                || decade == 1990
                || (totalTracks > 0 && tracks90s * 2 >= totalTracks && !ContainsAny(combinedGenre, "country", "pop", "dance"));
            bool isIndiePop = ContainsAny(combinedGenre, "indie", "pop", "folk", "acoustic", "synth", "new wave", "electronic", "dance", "r&b", "soul", "hip-hop", "hip hop", "rap")
                || decade is 2010 or 2020
                || (totalTracks > 0 && tracksModern * 2 >= totalTracks && !isMetal);
            bool isClassicRock = ContainsAny(combinedGenre, "classic rock", "rock", "blues", "southern", "country", "glam", "hard rock")
                || decade is 1970 or 1980 or 2000
                || (totalTracks > 0 && tracks70s80s * 2 >= totalTracks)
                || src is "rb1" or "rb2" or "gh1" or "gh2" or "gh3" or "ghwt" or "ghvh";

            // Put explicit genre match (e.g. Metal -> metal_shred) ahead of decade fallback (e.g. 1986 -> classic_rock)
            if (isMetal) AddTag("metal_shred");
            if (isGrunge90s) AddTag("90s_grunge");
            if (isIndiePop) AddTag("indie_pop");
            if (isClassicRock) AddTag("classic_rock");

            if (realGuitarTracks >= 2 || (totalTracks > 0 && realGuitarTracks * 2 >= totalTracks))
            {
                AddTag("real_guitar");
            }

            // Guarantee every dynamic tour has at least one shop-unlocking tag
            if (matched.Count == 0 || (category != TourCategory.Artist && !matched.Any(IsShopCatalogTag)))
            {
                AddTag(decade is 1990 ? "90s_grunge" : decade is 2010 or 2020 ? "indie_pop" : "classic_rock");
            }

            string primaryUnlock = category == TourCategory.Artist
                ? "artist_cover"
                : matched.FirstOrDefault(IsShopCatalogTag) ?? matched[0];

            return (primaryUnlock, matched);
        }

        private static bool IsShopCatalogTag(string tag) =>
            string.Equals(tag, "artist_cover", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tag, "90s_grunge", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tag, "classic_rock", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tag, "indie_pop", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tag, "metal_shred", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(tag, "real_guitar", StringComparison.OrdinalIgnoreCase);

        private static bool ContainsAny(string haystack, params string[] needles)
        {
            if (string.IsNullOrEmpty(haystack))
            {
                return false;
            }

            for (int i = 0; i < needles.Length; i++)
            {
                if (haystack.IndexOf(needles[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// Fast, pre-indexed unified search engine combining curated <see cref="TourCatalog"/> tours
    /// and dynamically generated <see cref="DynamicTourGenerator"/> tours. Smoothly searches 2,000+
    /// tours across Name, Subtitle, Artist, Genre, Decade, Tags, and Song Titles in &lt; 5 ms.
    /// </summary>
    public sealed class TourCatalogIndex
    {
        private readonly struct IndexedTour
        {
            public readonly TourDefinition Tour;
            public readonly string SearchHaystackLower;
            public readonly string NameLower;

            public IndexedTour(TourDefinition tour, string haystackLower, string nameLower)
            {
                Tour = tour;
                SearchHaystackLower = haystackLower;
                NameLower = nameLower;
            }
        }

        private readonly List<IndexedTour> _entries = new();
        private readonly Dictionary<string, TourDefinition> _byId = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, TourGigDefinition> _gigsById = new(StringComparer.OrdinalIgnoreCase);

        public int TotalTourCount => _entries.Count;
        public int CuratedTourCount { get; private set; }
        public int DynamicTourCount { get; private set; }

        public void Rebuild(
            IReadOnlyList<TourDefinition> curatedTours,
            IReadOnlyList<TourSongCandidate>? libraryCandidates)
        {
            _entries.Clear();
            _byId.Clear();
            _gigsById.Clear();
            CuratedTourCount = 0;
            DynamicTourCount = 0;

            if (curatedTours != null)
            {
                for (int i = 0; i < curatedTours.Count; i++)
                {
                    if (AddTourInternal(curatedTours[i]))
                    {
                        CuratedTourCount++;
                    }
                }
            }

            if (libraryCandidates != null && libraryCandidates.Count > 0)
            {
                var generated = DynamicTourGenerator.GenerateAll(libraryCandidates);
                for (int i = 0; i < generated.Count; i++)
                {
                    if (AddTourInternal(generated[i]))
                    {
                        DynamicTourCount++;
                    }
                }
            }
        }

        private bool AddTourInternal(TourDefinition? tour)
        {
            if (tour == null || string.IsNullOrWhiteSpace(tour.Id) || _byId.ContainsKey(tour.Id))
            {
                return false;
            }

            _byId[tour.Id] = tour;
            for (int i = 0; i < tour.Gigs.Count; i++)
            {
                var gig = tour.Gigs[i];
                if (!string.IsNullOrWhiteSpace(gig.Id))
                {
                    _gigsById[gig.Id] = gig;
                }
            }

            string nameLower = (tour.Name ?? string.Empty).ToLowerInvariant();
            var sb = new StringBuilder(256);
            sb.Append(nameLower).Append(' ');
            if (!string.IsNullOrWhiteSpace(tour.Subtitle)) sb.Append(tour.Subtitle.ToLowerInvariant()).Append(' ');
            if (!string.IsNullOrWhiteSpace(tour.Description)) sb.Append(tour.Description.ToLowerInvariant()).Append(' ');
            sb.Append(tour.Category.ToString().ToLowerInvariant()).Append(' ');
            if (!string.IsNullOrWhiteSpace(tour.UnlockShopTag)) sb.Append(tour.UnlockShopTag!.ToLowerInvariant()).Append(' ');

            for (int t = 0; t < tour.Tags.Count; t++)
            {
                if (!string.IsNullOrWhiteSpace(tour.Tags[t]))
                {
                    sb.Append(tour.Tags[t].ToLowerInvariant()).Append(' ');
                }
            }

            for (int g = 0; g < tour.Gigs.Count; g++)
            {
                var gig = tour.Gigs[g];
                if (!string.IsNullOrWhiteSpace(gig.Name)) sb.Append(gig.Name.ToLowerInvariant()).Append(' ');
                for (int s = 0; s < gig.Slots.Count; s++)
                {
                    var slot = gig.Slots[s];
                    if (!string.IsNullOrWhiteSpace(slot.RequiredTitle)) sb.Append(slot.RequiredTitle!.ToLowerInvariant()).Append(' ');
                    if (!string.IsNullOrWhiteSpace(slot.RequiredArtist)) sb.Append(slot.RequiredArtist!.ToLowerInvariant()).Append(' ');
                    if (!string.IsNullOrWhiteSpace(slot.RequiredSourceHint)) sb.Append(slot.RequiredSourceHint!.ToLowerInvariant()).Append(' ');
                    if (slot.PreferredGenres != null)
                    {
                        for (int pg = 0; pg < slot.PreferredGenres.Count; pg++)
                        {
                            if (!string.IsNullOrWhiteSpace(slot.PreferredGenres[pg]))
                            {
                                sb.Append(slot.PreferredGenres[pg].ToLowerInvariant()).Append(' ');
                            }
                        }
                    }
                }
            }

            _entries.Add(new IndexedTour(tour, sb.ToString(), nameLower));
            return true;
        }

        public TourDefinition? GetTour(string? tourId)
        {
            if (tourId == null || string.IsNullOrWhiteSpace(tourId))
            {
                return null;
            }

            return _byId.TryGetValue(tourId.Trim(), out var tour) ? tour : null;
        }

        public TourGigDefinition? GetGig(string? gigId)
        {
            if (gigId == null || string.IsNullOrWhiteSpace(gigId))
            {
                return null;
            }

            return _gigsById.TryGetValue(gigId.Trim(), out var gig) ? gig : null;
        }

        public List<TourDefinition> Search(
            string? query,
            TourCategory? categoryFilter = null,
            int maxResults = 250)
        {
            int limit = Math.Max(1, maxResults);
            string trimmed = (query ?? string.Empty).Trim().ToLowerInvariant();
            if (trimmed.Length == 0)
            {
                var unfiltered = new List<TourDefinition>(Math.Min(limit, _entries.Count));
                for (int i = 0; i < _entries.Count && unfiltered.Count < limit; i++)
                {
                    var tour = _entries[i].Tour;
                    if (categoryFilter.HasValue && tour.Category != categoryFilter.Value)
                    {
                        continue;
                    }
                    unfiltered.Add(tour);
                }
                return unfiltered;
            }

            string[] tokens = trimmed.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
            var titleMatches = new List<TourDefinition>();
            var otherMatches = new List<TourDefinition>();

            // Allocation-free linear scan over precomputed lowercase haystacks
            for (int i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                if (categoryFilter.HasValue && entry.Tour.Category != categoryFilter.Value)
                {
                    continue;
                }

                bool allMatched = true;
                for (int t = 0; t < tokens.Length; t++)
                {
                    if (entry.SearchHaystackLower.IndexOf(tokens[t], StringComparison.Ordinal) < 0)
                    {
                        allMatched = false;
                        break;
                    }
                }

                if (!allMatched)
                {
                    continue;
                }

                if (entry.NameLower.IndexOf(trimmed, StringComparison.Ordinal) >= 0)
                {
                    titleMatches.Add(entry.Tour);
                }
                else
                {
                    otherMatches.Add(entry.Tour);
                }
            }

            if (titleMatches.Count >= limit)
            {
                return titleMatches.GetRange(0, limit);
            }

            int takeOther = Math.Min(otherMatches.Count, limit - titleMatches.Count);
            for (int i = 0; i < takeOther; i++)
            {
                titleMatches.Add(otherMatches[i]);
            }

            return titleMatches;
        }
    }
}
