#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace YARG.Tour
{
    /// <summary>
    /// Loads Tour Eras, Venues, Standard Gigs, Headliners, and Promoter Wager Gigs from
    /// <c>StreamingAssets/tours/core_tour.json</c> with a built-in fallback catalog.
    /// </summary>
    public sealed class TourCatalog
    {
        private readonly List<TourGigDefinition> _gigs;

        public IReadOnlyList<TourGigDefinition> Gigs => _gigs;

        public TourCatalog(IEnumerable<TourGigDefinition> gigs)
        {
            _gigs = gigs.Where(g => !string.IsNullOrWhiteSpace(g.Id)).ToList();
        }

        public TourGigDefinition? GetGig(string? gigId)
        {
            if (gigId == null || string.IsNullOrWhiteSpace(gigId))
            {
                return null;
            }

            return _gigs.FirstOrDefault(g => string.Equals(g.Id, gigId.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public List<TourGigDefinition> GetStandardGigsForEra(int era)
        {
            return _gigs.Where(g => !g.IsWager && g.RequiredEra == era).ToList();
        }

        public List<TourGigDefinition> GetWagerGigs()
        {
            return _gigs.Where(g => g.IsWager).OrderBy(g => g.WagerBuyIn).ToList();
        }

        public static TourCatalog LoadFromFileOrDefault(string? jsonPath)
        {
            if (jsonPath != null && !string.IsNullOrWhiteSpace(jsonPath) && File.Exists(jsonPath))
            {
                try
                {
                    var text = File.ReadAllText(jsonPath);
                    var file = JsonConvert.DeserializeObject<TourCatalogFile>(text);
                    if (file?.Gigs != null && file.Gigs.Count > 0)
                    {
                        return new TourCatalog(file.Gigs);
                    }
                }
                catch
                {
                    // Fall back to built-in catalog
                }
            }

            return new TourCatalog(CreateFallbackGigs());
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
