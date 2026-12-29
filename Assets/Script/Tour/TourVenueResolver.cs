#nullable enable
using System;
using System.Collections.Generic;
using System.IO;

namespace YARG.Tour
{
    public sealed class TourVenueDescriptor
    {
        public int Tier { get; }
        public string VenueId { get; }
        public string DisplayName { get; }
        public string BundleFileName { get; }
        public string PreviewResourceKey { get; }

        public TourVenueDescriptor(
            int tier,
            string venueId,
            string displayName,
            string bundleFileName,
            string previewResourceKey)
        {
            Tier = tier;
            VenueId = venueId;
            DisplayName = displayName;
            BundleFileName = bundleFileName;
            PreviewResourceKey = previewResourceKey;
        }
    }

    /// <summary>
    /// Pure C# deterministic resolver mapping every curated Band Tour gig and DynamicTourGenerator stop
    /// to one of the 6 bundled URP 3D concert stage venues (Tiers 1..6), keeping 2D editorial cards
    /// and live 3D gameplay stages synchronized 1:1.
    /// </summary>
    public static class TourVenueResolver
    {
        public const string BUNDLED_VENUES_SUBDIR = "venues";
        public const string CATALOG_FILE_NAME = "venues_catalog.json";

        private static readonly TourVenueDescriptor[] Venues =
        {
            new(1, "fretshift_venue_01_coffeehouse", "The Brick & Edison Coffeehouse", "fretshift_venue_01_coffeehouse.yarground", "UI_V3/Venues/venue_01_coffeehouse"),
            new(2, "fretshift_venue_02_indie_club", "The Underground Brick Club", "fretshift_venue_02_indie_club.yarground", "UI_V3/Venues/venue_02_indie_club"),
            new(3, "fretshift_venue_03_theater", "The Grand Velvet Proscenium", "fretshift_venue_03_theater.yarground", "UI_V3/Venues/venue_03_theater"),
            new(4, "fretshift_venue_04_arena", "The Obsidian Truss Arena", "fretshift_venue_04_arena.yarground", "UI_V3/Venues/venue_04_arena"),
            new(5, "fretshift_venue_05_festival", "Sunset Mainstage Open-Air", "fretshift_venue_05_festival.yarground", "UI_V3/Venues/venue_05_festival"),
            new(6, "fretshift_venue_06_stadium", "World Legends Night Stadium", "fretshift_venue_06_stadium.yarground", "UI_V3/Venues/venue_06_stadium"),
        };

        public static IReadOnlyList<TourVenueDescriptor> AllVenues => Venues;

        public static TourVenueDescriptor GetByTier(int tier)
        {
            int idx = tier - 1;
            if (idx < 0) idx = 0;
            if (idx >= Venues.Length) idx = Venues.Length - 1;
            return Venues[idx];
        }

        public static int ResolveTier(TourGigDefinition? gig)
        {
            if (gig == null)
            {
                return 1;
            }

            return ResolveTier(gig.VenueId, gig.VenueName, gig.RequiredEra, gig.IsHeadliner);
        }

        public static int ResolveTier(string? venueId, string? venueName, int requiredEra, bool isHeadliner)
        {
            string combined = $"{venueId ?? string.Empty} {venueName ?? string.Empty}".ToLowerInvariant();

            // Priority 1: Deterministic keyword matching ordered from highest spectacle tier to intimate stages.
            if (ContainsAny(combined, "dome", "wembley", "stonehenge", "inferno", "valhalla", "bloodstone", "legends_stadium", "world stadium") ||
                (combined.Contains("stadium") && (requiredEra >= 4 || ContainsAny(combined, "mega", "legends", "world"))))
            {
                return 6;
            }

            if (ContainsAny(combined, "festival", "mainstage", "open-air", "amphitheater", "summer", "desert", "harbor", "island", "wacken") ||
                (combined.Contains("tent") && requiredEra >= 3))
            {
                return 5;
            }

            if (ContainsAny(combined, "arena", "forum", "abbey_studio") ||
                (combined.Contains("soundstage") && requiredEra >= 4) ||
                (combined.Contains("auditorium") && requiredEra >= 4) ||
                (combined.Contains("promoter_vault") && requiredEra >= 3))
            {
                return 4;
            }

            if (ContainsAny(combined, "theater", "ballroom", "symphony", "odeon", "palace", "concert_hall", "sunset_strip") ||
                (combined.Contains("promoter_vault") && requiredEra == 2))
            {
                return 3;
            }

            if (ContainsAny(combined, "coffeehouse", "unplugged", "vinyl", "record_shop", "loft", "rooftop", "lounge", "roadhouse", "writers", "nashville_stage", "backyard", "basement_party", "boston_dive", "local dive"))
            {
                return 1;
            }

            if (ContainsAny(combined, "club", "subway", "underground", "cellar", "bar", "foundry", "mosh", "crocodile", "basement", "neon", "hall", "studio"))
            {
                return 2;
            }

            // Priority 2: Era + headliner progression fallback.
            if (requiredEra <= 1)
            {
                return isHeadliner ? 2 : 1;
            }

            if (requiredEra == 2)
            {
                return isHeadliner ? 3 : 2;
            }

            if (requiredEra == 3)
            {
                return isHeadliner ? 5 : 4;
            }

            return 6;
        }

        public static TourVenueDescriptor Resolve(TourGigDefinition? gig)
        {
            return GetByTier(ResolveTier(gig));
        }

        public static string GetBundledVenuesDirectory(string streamingAssetsPath)
        {
            return Path.Combine(streamingAssetsPath, BUNDLED_VENUES_SUBDIR);
        }

        public static string? ResolveBundledVenuePath(TourGigDefinition? gig, string? streamingAssetsPath)
        {
            if (gig == null || string.IsNullOrWhiteSpace(streamingAssetsPath))
            {
                return null;
            }

            string dir = GetBundledVenuesDirectory(streamingAssetsPath!);
            if (!Directory.Exists(dir))
            {
                return null;
            }

            var descriptor = Resolve(gig);
            string primary = Path.Combine(dir, descriptor.BundleFileName);
            if (File.Exists(primary))
            {
                return primary;
            }

            string alt = Path.ChangeExtension(primary, ".yargvenue");
            if (File.Exists(alt))
            {
                return alt;
            }

            return null;
        }

        private static bool ContainsAny(string haystack, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
            {
                if (haystack.Contains(needles[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
