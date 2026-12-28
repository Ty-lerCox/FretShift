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

        public List<TourCampaignSummary> GetCampaigns(bool includeWagers = false)
        {
            var seen = new Dictionary<string, TourCampaignSummary>(StringComparer.OrdinalIgnoreCase);
            var ordered = new List<TourCampaignSummary>();

            foreach (var gig in _gigs)
            {
                if (!includeWagers && gig.IsWager)
                {
                    continue;
                }

                string id = string.IsNullOrWhiteSpace(gig.CampaignId) ? "classic_tour" : gig.CampaignId.Trim();
                if (!seen.TryGetValue(id, out var summary))
                {
                    summary = new TourCampaignSummary
                    {
                        Id = id,
                        Name = string.IsNullOrWhiteSpace(gig.CampaignName) ? id : gig.CampaignName.Trim(),
                        BandFormat = string.IsNullOrWhiteSpace(gig.BandFormat) ? "Full Band" : gig.BandFormat.Trim(),
                        IsWager = gig.IsWager,
                        GigCount = 0,
                        MinEra = gig.RequiredEra,
                        MaxEra = gig.RequiredEra,
                    };
                    seen[id] = summary;
                    ordered.Add(summary);
                }

                summary.GigCount++;
                if (gig.RequiredEra < summary.MinEra) summary.MinEra = gig.RequiredEra;
                if (gig.RequiredEra > summary.MaxEra) summary.MaxEra = gig.RequiredEra;
            }

            return ordered;
        }

        public List<TourGigDefinition> GetGigsForCampaign(string? campaignId)
        {
            if (campaignId == null || string.IsNullOrWhiteSpace(campaignId))
            {
                return new List<TourGigDefinition>();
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
