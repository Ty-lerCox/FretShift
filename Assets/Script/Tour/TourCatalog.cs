#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace YARG.Tour
{
    /// <summary>
    /// Loads modular per-tour JSON files from <c>StreamingAssets/tours/*.json</c> (plus optional
    /// user drop-in tours from <c>&lt;PersistentDataPath&gt;/custom/tours/*.json</c>), while staying
    /// 100% backward-compatible with legacy single-file <c>core_tour.json</c> payloads.
    /// </summary>
    public sealed class TourCatalog
    {
        private readonly List<TourDefinition> _tours;
        private readonly List<TourGigDefinition> _gigs;
        private readonly Dictionary<string, TourDefinition> _toursById;
        private readonly Dictionary<string, TourGigDefinition> _gigsById;
        private readonly Dictionary<string, TourDefinition> _tourByGigId;

        public IReadOnlyList<TourDefinition> Tours => _tours;
        public IReadOnlyList<TourGigDefinition> Gigs => _gigs;

        public TourCatalog(IEnumerable<TourGigDefinition> gigs)
            : this(GroupLegacyGigsIntoTours(gigs))
        {
        }

        public TourCatalog(IEnumerable<TourDefinition> tours)
        {
            _tours = new List<TourDefinition>();
            _gigs = new List<TourGigDefinition>();
            _toursById = new Dictionary<string, TourDefinition>(StringComparer.OrdinalIgnoreCase);
            _gigsById = new Dictionary<string, TourGigDefinition>(StringComparer.OrdinalIgnoreCase);
            _tourByGigId = new Dictionary<string, TourDefinition>(StringComparer.OrdinalIgnoreCase);

            foreach (var raw in tours)
            {
                if (raw == null || string.IsNullOrWhiteSpace(raw.Id))
                {
                    continue;
                }

                var tour = NormalizeTour(raw);
                if (tour.Gigs.Count == 0)
                {
                    continue;
                }

                // Allow later definitions (e.g. user drop-in overrides) to replace earlier ones with the same ID
                if (_toursById.TryGetValue(tour.Id, out var existing))
                {
                    int idx = _tours.IndexOf(existing);
                    if (idx >= 0) _tours[idx] = tour;
                    else _tours.Add(tour);
                }
                else
                {
                    _tours.Add(tour);
                }

                _toursById[tour.Id] = tour;
            }

            foreach (var tour in _tours)
            {
                foreach (var gig in tour.Gigs)
                {
                    _gigs.Add(gig);
                    _gigsById[gig.Id] = gig;
                    _tourByGigId[gig.Id] = tour;
                }
            }
        }

        public TourDefinition? GetTour(string? tourId)
        {
            if (tourId == null || string.IsNullOrWhiteSpace(tourId))
            {
                return null;
            }

            return _toursById.TryGetValue(tourId.Trim(), out var tour) ? tour : null;
        }

        public TourDefinition? GetTourForGig(string? gigId)
        {
            if (gigId == null || string.IsNullOrWhiteSpace(gigId))
            {
                return null;
            }

            return _tourByGigId.TryGetValue(gigId.Trim(), out var tour) ? tour : null;
        }

        public TourGigDefinition? GetGig(string? gigId)
        {
            if (gigId == null || string.IsNullOrWhiteSpace(gigId))
            {
                return null;
            }

            return _gigsById.TryGetValue(gigId.Trim(), out var gig) ? gig : null;
        }

        public List<TourDefinition> GetToursByCategory(TourCategory? category = null)
        {
            if (!category.HasValue)
            {
                return _tours.ToList();
            }

            return _tours.Where(t => t.Category == category.Value).ToList();
        }

        public List<TourGigDefinition> GetStandardGigsForEra(int era)
        {
            return _gigs.Where(g => !g.IsWager && g.RequiredEra == era).ToList();
        }

        public List<TourGigDefinition> GetWagerGigs()
        {
            return _gigs.Where(g => g.IsWager).OrderBy(g => g.WagerBuyIn).ToList();
        }

        public List<TourCampaignSummary> GetCampaigns(bool includeWagers = false)
        {
            var ordered = new List<TourCampaignSummary>(_tours.Count);
            foreach (var tour in _tours)
            {
                if (!includeWagers && tour.IsWager)
                {
                    continue;
                }

                ordered.Add(new TourCampaignSummary
                {
                    Id = tour.Id,
                    Name = tour.Name,
                    Subtitle = tour.Subtitle,
                    Category = tour.Category,
                    BandFormat = tour.BandFormat,
                    IsWager = tour.IsWager,
                    IsDynamic = tour.IsDynamic,
                    GigCount = tour.Gigs.Count,
                    MinEra = tour.MinEra,
                    MaxEra = tour.MaxEra,
                    UnlockShopTag = tour.UnlockShopTag,
                });
            }

            return ordered;
        }

        public List<TourGigDefinition> GetGigsForCampaign(string? campaignId)
        {
            if (campaignId == null || string.IsNullOrWhiteSpace(campaignId))
            {
                return new List<TourGigDefinition>();
            }

            if (_toursById.TryGetValue(campaignId.Trim(), out var tour))
            {
                return tour.Gigs.ToList();
            }

            return _gigs
                .Where(g => string.Equals(g.CampaignId, campaignId.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        public List<(string Title, string Artist, string SourceHint)> GetRequiredSongsManifest()
        {
            var list = new List<(string Title, string Artist, string SourceHint)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var gig in _gigs)
            {
                foreach (var slot in gig.Slots)
                {
                    if (slot.Kind != GigSlotKind.RequiredSong || string.IsNullOrWhiteSpace(slot.RequiredTitle))
                    {
                        continue;
                    }

                    string title = slot.RequiredTitle!.Trim();
                    string artist = (slot.RequiredArtist ?? string.Empty).Trim();
                    string hint = (slot.RequiredSourceHint ?? string.Empty).Trim();
                    string key = $"{hint}|{title}|{artist}";
                    if (seen.Add(key))
                    {
                        list.Add((title, artist, hint));
                    }
                }
            }

            return list;
        }

        /// <summary>
        /// Loads all modular <c>*.json</c> tour files from <paramref name="primaryDir"/> (sorted cleanly
        /// with classic Featured/GameAndDlc tours ordered first) plus any optional user drop-in tours in
        /// <paramref name="customDropInDir"/>. Falls back to <paramref name="legacySingleFilePath"/> or
        /// built-in fallback tours if no modular files exist.
        /// </summary>
        public static TourCatalog LoadFromDirectoriesOrDefault(
            string? primaryDir,
            string? customDropInDir = null,
            string? legacySingleFilePath = null)
        {
            var collected = new List<TourDefinition>();

            LoadDirectoryInto(primaryDir, collected, skipLegacyCoreIfModularExists: true);
            LoadDirectoryInto(customDropInDir, collected, skipLegacyCoreIfModularExists: false);

            if (collected.Count == 0 && !string.IsNullOrWhiteSpace(legacySingleFilePath) && File.Exists(legacySingleFilePath))
            {
                TryParseTourFile(legacySingleFilePath!, collected);
            }

            if (collected.Count > 0)
            {
                var ordered = collected
                    .OrderBy(t => GetCatalogSortOrder(t))
                    .ThenBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return new TourCatalog(ordered);
            }

            return new TourCatalog(CreateFallbackGigs());
        }

        /// <summary>
        /// Backward-compatible loader accepting either a directory path (<c>StreamingAssets/tours</c>)
        /// OR a single JSON path (modular or legacy <c>core_tour.json</c>).
        /// </summary>
        public static TourCatalog LoadFromFileOrDefault(string? jsonOrDirPath)
        {
            if (jsonOrDirPath != null && !string.IsNullOrWhiteSpace(jsonOrDirPath))
            {
                if (Directory.Exists(jsonOrDirPath))
                {
                    return LoadFromDirectoriesOrDefault(jsonOrDirPath);
                }

                if (File.Exists(jsonOrDirPath))
                {
                    var parsed = new List<TourDefinition>();
                    if (TryParseTourFile(jsonOrDirPath, parsed) && parsed.Count > 0)
                    {
                        return new TourCatalog(parsed);
                    }
                }
                else
                {
                    // Legacy caller passed ".../tours/core_tour.json" after splitting into modular files
                    string? parentDir = Path.GetDirectoryName(jsonOrDirPath);
                    if (!string.IsNullOrWhiteSpace(parentDir) && Directory.Exists(parentDir))
                    {
                        return LoadFromDirectoriesOrDefault(parentDir);
                    }
                }
            }

            return new TourCatalog(CreateFallbackGigs());
        }

        private static void LoadDirectoryInto(
            string? dirPath,
            List<TourDefinition> target,
            bool skipLegacyCoreIfModularExists)
        {
            if (dirPath == null || string.IsNullOrWhiteSpace(dirPath) || !Directory.Exists(dirPath))
            {
                return;
            }

            string[] files;
            try
            {
                files = Directory.GetFiles(dirPath, "*.json", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
                return;
            }

            bool hasModular = files.Any(f =>
                !string.Equals(Path.GetFileName(f), "core_tour.json", StringComparison.OrdinalIgnoreCase));

            foreach (var file in files)
            {
                string fileName = Path.GetFileName(file);
                if (skipLegacyCoreIfModularExists && hasModular &&
                    string.Equals(fileName, "core_tour.json", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                TryParseTourFile(file, target);
            }
        }

        private static bool TryParseTourFile(string path, List<TourDefinition> target)
        {
            try
            {
                string text = File.ReadAllText(path);
                var file = JsonConvert.DeserializeObject<TourCatalogFile>(text);
                if (file == null)
                {
                    return false;
                }

                if (file.Tour != null && !string.IsNullOrWhiteSpace(file.Tour.Id))
                {
                    file.Tour.SourceFile = Path.GetFileName(path);
                    target.Add(file.Tour);
                    return true;
                }

                if (!string.IsNullOrWhiteSpace(file.Id) && file.Gigs != null && file.Gigs.Count > 0)
                {
                    var tour = new TourDefinition
                    {
                        Id = file.Id!.Trim(),
                        Name = !string.IsNullOrWhiteSpace(file.Name) ? file.Name!.Trim() : file.Id!.Trim(),
                        Subtitle = file.Subtitle?.Trim() ?? string.Empty,
                        Description = file.Description?.Trim() ?? string.Empty,
                        Category = file.Category ?? (file.IsWager ? TourCategory.Wager : TourCategory.GameAndDlc),
                        BandFormat = !string.IsNullOrWhiteSpace(file.BandFormat) ? file.BandFormat!.Trim() : "Full Band",
                        Tags = file.Tags != null ? new List<string>(file.Tags) : new List<string>(),
                        DifficultyProgression = !string.IsNullOrWhiteSpace(file.DifficultyProgression)
                            ? file.DifficultyProgression!.Trim()
                            : "Era 1 -> Era 4",
                        CompletionBonusCash = file.CompletionBonusCash,
                        CompletionBonusFans = file.CompletionBonusFans,
                        CompletionForgeTokens = file.CompletionForgeTokens,
                        UnlockShopTag = file.UnlockShopTag?.Trim(),
                        IsWager = file.IsWager || file.Category == TourCategory.Wager || file.Gigs.All(g => g.IsWager),
                        IsDynamic = false,
                        SourceFile = Path.GetFileName(path),
                        Gigs = file.Gigs,
                    };
                    target.Add(tour);
                    return true;
                }

                if (file.Gigs != null && file.Gigs.Count > 0)
                {
                    var grouped = GroupLegacyGigsIntoTours(file.Gigs, Path.GetFileName(path));
                    target.AddRange(grouped);
                    return grouped.Count > 0;
                }
            }
            catch
            {
                // Ignore malformed drop-in JSON rather than crashing startup
            }

            return false;
        }

        private static int GetCatalogSortOrder(TourDefinition tour)
        {
            string id = tour.Id.ToLowerInvariant();
            return id switch
            {
                "rb1_world_tour" => 10,
                "rb2_tour" => 20,
                "rb3_tour" => 30,
                "rb4_rivaltour" => 35,
                "rb_dlc_essentials" => 38,
                "gh1_garage_origins" => 40,
                "gh2_encore_run" => 45,
                "gh3_career" => 50,
                "acoustic_real_guitar_showcase" => 60,
                "classic_rock_world_tour" => 70,
                "90s_grunge_alt_circuit" => 75,
                "metal_shred_gauntlet" => 80,
                "indie_pop_spotlight" => 85,
                "wager_circuit" => 95,
                _ => tour.Category switch
                {
                    TourCategory.Featured => 55,
                    TourCategory.GameAndDlc => 58,
                    TourCategory.RealGuitar => 65,
                    TourCategory.Decade => 72,
                    TourCategory.Genre => 82,
                    TourCategory.Artist => 90,
                    TourCategory.Wager => 96,
                    _ => 99,
                },
            };
        }

        private static TourDefinition NormalizeTour(TourDefinition source)
        {
            string id = source.Id.Trim();
            string name = string.IsNullOrWhiteSpace(source.Name) ? id : source.Name.Trim();
            string format = string.IsNullOrWhiteSpace(source.BandFormat) ? "Full Band" : source.BandFormat.Trim();
            bool isWager = source.IsWager || source.Category == TourCategory.Wager;

            var validGigs = new List<TourGigDefinition>();
            if (source.Gigs != null)
            {
                foreach (var gig in source.Gigs)
                {
                    if (gig == null || string.IsNullOrWhiteSpace(gig.Id))
                    {
                        continue;
                    }

                    gig.Id = gig.Id.Trim();
                    gig.CampaignId = id;
                    gig.CampaignName = name;
                    if (string.IsNullOrWhiteSpace(gig.BandFormat))
                    {
                        gig.BandFormat = format;
                    }
                    if (isWager)
                    {
                        gig.IsWager = true;
                    }
                    gig.RequiredEra = Math.Clamp(gig.RequiredEra, 1, 4);
                    validGigs.Add(gig);
                }
            }

            source.Id = id;
            source.Name = name;
            source.BandFormat = format;
            source.IsWager = isWager || (validGigs.Count > 0 && validGigs.All(g => g.IsWager));
            source.Gigs = validGigs;
            source.Tags ??= new List<string>();
            return source;
        }

        private static List<TourDefinition> GroupLegacyGigsIntoTours(
            IEnumerable<TourGigDefinition> gigs,
            string? sourceFile = null)
        {
            var map = new Dictionary<string, TourDefinition>(StringComparer.OrdinalIgnoreCase);
            var ordered = new List<TourDefinition>();

            foreach (var gig in gigs)
            {
                if (gig == null || string.IsNullOrWhiteSpace(gig.Id))
                {
                    continue;
                }

                string cid = string.IsNullOrWhiteSpace(gig.CampaignId) ? "classic_tour" : gig.CampaignId.Trim();
                if (!map.TryGetValue(cid, out var tour))
                {
                    tour = new TourDefinition
                    {
                        Id = cid,
                        Name = string.IsNullOrWhiteSpace(gig.CampaignName) ? cid : gig.CampaignName.Trim(),
                        Subtitle = gig.IsWager ? "High-Stakes Promoter Contracts" : "Classic Campaign Tour",
                        Description = gig.IsWager
                            ? "Escrow your personal cash for massive payout multipliers and Forge Tokens."
                            : "Progress through classic venues and setlists from Garage to Stadium.",
                        Category = gig.IsWager ? TourCategory.Wager : TourCategory.GameAndDlc,
                        BandFormat = string.IsNullOrWhiteSpace(gig.BandFormat) ? "Full Band" : gig.BandFormat.Trim(),
                        Tags = new List<string> { cid },
                        CompletionBonusCash = gig.IsWager ? 0 : 1500,
                        CompletionBonusFans = gig.IsWager ? 0 : 1200,
                        CompletionForgeTokens = gig.IsWager ? 0 : 1,
                        UnlockShopTag = cid,
                        IsWager = gig.IsWager,
                        SourceFile = sourceFile,
                        Gigs = new List<TourGigDefinition>(),
                    };
                    map[cid] = tour;
                    ordered.Add(tour);
                }

                tour.Gigs.Add(gig);
            }

            return ordered;
        }

        public static string FormatModifierSummary(TourGigDefinition gig)
        {
            var parts = new List<string>();
            foreach (var mod in gig.Modifiers)
            {
                switch (mod)
                {
                    case GigModifierKind.RowdyCrowd:
                        parts.Add("Rowdy Crowd (1.5x drain)");
                        break;
                    case GigModifierKind.NoSafetyNet:
                        parts.Add("No Safety Net (Fail ON)");
                        break;
                    case GigModifierKind.LabelScout:
                        parts.Add(gig.MinAverageStars > 0f
                            ? $"Label Scout ({gig.MinAverageStars:0.#}* avg)"
                            : "Label Scout");
                        break;
                    case GigModifierKind.AccuracyGate:
                        parts.Add(gig.MinAveragePercent > 0f
                            ? $"Accuracy Gate ({Math.Round(gig.MinAveragePercent * 100f)}%)"
                            : "Accuracy Gate");
                        break;
                    case GigModifierKind.BlindBonus:
                        parts.Add("Blind Audition (+50%)");
                        break;
                }
            }

            if (gig.MinAverageStars > 0f && !gig.Modifiers.Contains(GigModifierKind.LabelScout))
            {
                parts.Add($"Goal: {gig.MinAverageStars:0.#}* avg");
            }

            if (gig.MinAveragePercent > 0f && !gig.Modifiers.Contains(GigModifierKind.AccuracyGate))
            {
                parts.Add($"Goal: {Math.Round(gig.MinAveragePercent * 100f)}% acc");
            }

            return parts.Count == 0 ? "Standard Rules" : string.Join(" | ", parts);
        }

        private static List<TourGigDefinition> CreateFallbackGigs() => new()
        {
            new TourGigDefinition
            {
                Id = "era1_open_mic",
                VenueId = "basement_dive",
                VenueName = "The Basement Dive",
                RequiredEra = 1,
                Name = "Open Mic Night",
                Description = "One warm-up song to get your band on the board.",
                BonusCash = 150,
                BonusFans = 50,
                Slots = new()
                {
                    new GigSlotRule { Kind = GigSlotKind.DynamicRule, Label = "Warm-Up Opener", MaxDifficulty = 3 },
                },
            },
            new TourGigDefinition
            {
                Id = "era1_headliner",
                VenueId = "basement_dive",
                VenueName = "The Basement Dive",
                RequiredEra = 1,
                Name = "Friday Night Headliner",
                Description = "3-song headline set. Average 4 stars to earn your first AI Forge Token.",
                IsHeadliner = true,
                BonusCash = 450,
                BonusFans = 200,
                ForgeTokenReward = 1,
                MinAverageStars = 4.0f,
                Modifiers = new() { GigModifierKind.LabelScout },
                Slots = new()
                {
                    new GigSlotRule { Kind = GigSlotKind.DynamicRule, Label = "Opener" },
                    new GigSlotRule { Kind = GigSlotKind.DynamicRule, Label = "Mid-Set Rocker" },
                    new GigSlotRule { Kind = GigSlotKind.PlayerChoice, Label = "Player's Choice Encore" },
                },
            },
        };
    }
}
