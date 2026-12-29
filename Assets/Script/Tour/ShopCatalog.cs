#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using YARG.Accounts;

namespace YARG.Tour
{
    /// <summary>
    /// Loads Era-gated Gear Shop cosmetics & prestige items from <c>StreamingAssets/shop_catalog.json</c>.
    /// </summary>
    public sealed class ShopCatalog
    {
        private readonly List<ShopItemDefinition> _items;
        private readonly Dictionary<string, AccountBadgeInfo> _shopBadgesById;

        public IReadOnlyList<ShopItemDefinition> Items => _items;

        public ShopCatalog(IEnumerable<ShopItemDefinition> items)
        {
            _items = items.Where(i => !string.IsNullOrWhiteSpace(i.Id)).ToList();
            _shopBadgesById = BuildShopBadgeLookup(_items);
        }

        public ShopItemDefinition? GetItem(string? itemId)
        {
            if (itemId == null || string.IsNullOrWhiteSpace(itemId))
            {
                return null;
            }

            return _items.FirstOrDefault(i => string.Equals(i.Id, itemId.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public AccountBadgeInfo? GetShopBadgeInfo(string? badgeId)
        {
            if (badgeId == null || string.IsNullOrWhiteSpace(badgeId))
            {
                return null;
            }

            return _shopBadgesById.TryGetValue(badgeId.Trim(), out var info) ? info : null;
        }

        public IReadOnlyList<AccountBadgeInfo> GetAllShopBadges()
        {
            return _shopBadgesById.Values
                .OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public List<ShopItemDefinition> GetItemsByCategory(string? category)
        {
            if (category == null || string.IsNullOrWhiteSpace(category))
            {
                return _items.OrderBy(i => i.RequiredEra).ThenBy(i => i.Price).ToList();
            }

            string filter = category.Trim();
            return _items
                .Where(i => MatchesCategoryFilter(i.Category, filter))
                .OrderBy(i => i.RequiredEra)
                .ThenBy(i => i.Price)
                .ToList();
        }

        private static bool MatchesCategoryFilter(string? itemCategory, string filter)
        {
            if (string.IsNullOrWhiteSpace(itemCategory))
            {
                return false;
            }

            if (string.Equals(filter, "Venue", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(filter, "VenueBackdrop", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(itemCategory!.Trim(), "Venue", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(itemCategory.Trim(), "VenueBackdrop", StringComparison.OrdinalIgnoreCase);
            }

            if (string.Equals(filter, "Character", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(filter, "Characters", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(itemCategory!.Trim(), "Character", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(itemCategory.Trim(), "Characters", StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(itemCategory!.Trim(), filter, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Evaluates whether a shop item is unlocked for purchase by the specified band given its
        /// current Era, committed Active Tour, active-tour gig clears, and Completed Tour history.
        /// </summary>
        public static bool IsItemUnlockedForBand(
            ShopItemDefinition item,
            BandRecord? band,
            IReadOnlyCollection<string>? completedTourIds,
            string? activeTourTag,
            IReadOnlyCollection<string>? completedTourTags,
            out string lockReason,
            int activeTourGigsCleared = 0,
            int activeTourTotalGigs = 0)
        {
            lockReason = string.Empty;
            if (item == null)
            {
                lockReason = "Invalid shop item.";
                return false;
            }

            int bandEra = band?.CurrentEra ?? 1;
            if (item.UnlockScope == ShopUnlockScope.Core)
            {
                if (bandEra < item.RequiredEra)
                {
                    lockReason = $"Requires Band Era {item.RequiredEra} (current Era {bandEra}).";
                    return false;
                }
                return true;
            }

            bool matchesActive = MatchesActiveTour(item, band?.ActiveTourId, activeTourTag);
            bool matchesCompleted = MatchesCompletedTours(item, completedTourIds, completedTourTags);

            if (item.UnlockScope == ShopUnlockScope.ActiveOrCompletedTour)
            {
                if (matchesCompleted)
                {
                    return true;
                }

                if (matchesActive)
                {
                    int requiredGigs = item.GetEffectiveRequiredTourGigs(activeTourTotalGigs);
                    int clearedGigs = Math.Max(0, activeTourGigsCleared);
                    if (requiredGigs > 0 && clearedGigs < requiredGigs)
                    {
                        string gigNoun = requiredGigs == 1 ? "Gig" : "Gigs";
                        lockReason = $"Clear {requiredGigs} {gigNoun} in This Tour to Unlock ({clearedGigs}/{requiredGigs} Cleared).";
                        return false;
                    }

                    return true;
                }

                string target = !string.IsNullOrWhiteSpace(item.RequiredTourId)
                    ? item.RequiredTourId!
                    : (item.RequiredTourTag ?? "a matching tour");
                lockReason = $"Start or complete tour '{target}' to unlock this gear.";
                return false;
            }

            if (item.UnlockScope == ShopUnlockScope.CompletedTourOnly)
            {
                if (matchesCompleted)
                {
                    return true;
                }

                string target = !string.IsNullOrWhiteSpace(item.RequiredTourId)
                    ? item.RequiredTourId!
                    : (item.RequiredTourTag ?? "a matching tour");
                lockReason = $"Complete tour '{target}' to unlock this trophy gear.";
                return false;
            }

            return true;
        }

        private static bool IsItemContextuallyVisibleForBand(
            ShopItemDefinition item,
            BandRecord? band,
            IReadOnlyCollection<string>? completedTourIds,
            string? activeTourTag,
            IReadOnlyCollection<string>? completedTourTags)
        {
            int bandEra = band?.CurrentEra ?? 1;
            if (item.UnlockScope == ShopUnlockScope.Core)
            {
                return bandEra >= item.RequiredEra;
            }

            bool matchesCompleted = MatchesCompletedTours(item, completedTourIds, completedTourTags);
            if (matchesCompleted)
            {
                return true;
            }

            if (item.UnlockScope == ShopUnlockScope.ActiveOrCompletedTour)
            {
                return MatchesActiveTour(item, band?.ActiveTourId, activeTourTag);
            }

            return false;
        }

        /// <summary>
        /// Contextual Tour-Gated store filter: hides locked items from tours the band is NOT currently
        /// playing and has NOT completed. Shows ONLY:
        /// 1. Items already owned by the shopper,
        /// 2. Core items unlocked for the band's current Era,
        /// 3. ActiveOrCompletedTour items matching the band's Active Tour (including higher gig tiers with lock status) or Completed Tours,
        /// 4. CompletedTourOnly items permanently unlocked by Completed Tours.
        /// </summary>
        public List<ShopItemDefinition> GetVisibleItemsForBand(
            BandRecord? band,
            HashSet<string>? completedTourIds,
            HashSet<string>? ownedItemIds,
            string? activeTourTag = null,
            HashSet<string>? completedTourTags = null,
            string? categoryFilter = null)
        {
            var visible = new List<ShopItemDefinition>();

            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                if (!string.IsNullOrWhiteSpace(categoryFilter) &&
                    !MatchesCategoryFilter(item.Category, categoryFilter!.Trim()))
                {
                    continue;
                }

                bool owned = ownedItemIds != null && ownedItemIds.Contains(item.Id);
                if (owned || IsItemContextuallyVisibleForBand(item, band, completedTourIds, activeTourTag, completedTourTags))
                {
                    visible.Add(item);
                }
            }

            return visible
                .OrderByDescending(i => i.UnlockScope != ShopUnlockScope.Core)
                .ThenBy(i => i.RequiredTourGigsCleared)
                .ThenBy(i => i.RequiredEra)
                .ThenBy(i => i.Price)
                .ToList();
        }

        /// <summary>
        /// Returns all tour-gated shop items (both <c>ActiveOrCompletedTour</c> and <c>CompletedTourOnly</c>)
        /// associated with a specific <see cref="TourDefinition"/> via its <c>Id</c>, <c>UnlockShopTag</c>,
        /// or <c>Tags</c>. Used by Screen 03C (Tour Catalog Unlocks Strip) and Screen 03D / 05B counters.
        /// </summary>
        public List<ShopItemDefinition> GetItemsForTour(TourDefinition? tour)
        {
            var matched = new List<ShopItemDefinition>();
            if (tour == null)
            {
                return matched;
            }

            var tagSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(tour.UnlockShopTag))
            {
                tagSet.Add(tour.UnlockShopTag!.Trim());
            }
            if (tour.Tags != null)
            {
                for (int t = 0; t < tour.Tags.Count; t++)
                {
                    if (!string.IsNullOrWhiteSpace(tour.Tags[t]))
                    {
                        tagSet.Add(tour.Tags[t].Trim());
                    }
                }
            }

            if (tour.Category == TourCategory.Artist ||
                (!string.IsNullOrWhiteSpace(tour.Id) && tour.Id.StartsWith("artist_", StringComparison.OrdinalIgnoreCase)) ||
                tagSet.Contains("artist_cover") ||
                tagSet.Contains("dynamic_tribute"))
            {
                tagSet.Add("artist_cover");
                tagSet.Add("dynamic_tribute");
            }

            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                if (item.UnlockScope == ShopUnlockScope.Core)
                {
                    continue;
                }

                bool idMatch = !string.IsNullOrWhiteSpace(item.RequiredTourId) &&
                    string.Equals(item.RequiredTourId!.Trim(), tour.Id, StringComparison.OrdinalIgnoreCase);
                bool tagMatch = item.EnumerateRequiredTourTags().Any(t => tagSet.Contains(t));

                if (idMatch || tagMatch)
                {
                    matched.Add(item);
                }
            }

            return matched
                .OrderBy(i => i.UnlockScope == ShopUnlockScope.CompletedTourOnly ? 1 : 0)
                .ThenBy(i => GetCategoryDisplaySortOrder(i.Category))
                .ThenBy(i => i.Price)
                .ToList();
        }

        /// <summary>
        /// Returns items currently highlighted under the "Active Tour Exclusives" tab in Screen 05B
        /// (items matching the band's active tour that are unlockable right now during the tour, plus
        /// completed-tour unlocks if desired).
        /// </summary>
        public List<ShopItemDefinition> GetActiveTourExclusiveItems(
            BandRecord? band,
            HashSet<string>? completedTourIds,
            string? activeTourTag,
            HashSet<string>? completedTourTags)
        {
            var list = new List<ShopItemDefinition>();
            if (band == null)
            {
                return list;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                if (item.UnlockScope == ShopUnlockScope.Core)
                {
                    continue;
                }

                bool activeMatch = item.UnlockScope == ShopUnlockScope.ActiveOrCompletedTour &&
                    MatchesActiveTour(item, band.ActiveTourId, activeTourTag);
                bool completedMatch = MatchesCompletedTours(item, completedTourIds, completedTourTags);

                if (activeMatch || completedMatch)
                {
                    list.Add(item);
                }
            }

            return list
                .OrderByDescending(i => i.UnlockScope == ShopUnlockScope.ActiveOrCompletedTour && MatchesActiveTour(i, band.ActiveTourId, activeTourTag))
                .ThenBy(i => i.RequiredTourGigsCleared)
                .ThenBy(i => GetCategoryDisplaySortOrder(i.Category))
                .ThenBy(i => i.Price)
                .ToList();
        }

        private static int GetCategoryDisplaySortOrder(string? category)
        {
            if (string.Equals(category, "Character", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(category, "Characters", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(category, "Guitar", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(category, "Bass", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(category, "Vocals", StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            if (string.Equals(category, "Venue", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(category, "VenueBackdrop", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            if (string.Equals(category, "Highway", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            return 3;
        }

        private static bool IsArtistTributeTag(string? tag) =>
            string.Equals(tag, "artist_cover", StringComparison.OrdinalIgnoreCase)
            || string.Equals(tag, "dynamic_tribute", StringComparison.OrdinalIgnoreCase);

        private static bool MatchesActiveTour(ShopItemDefinition item, string? activeTourId, string? activeTourTag)
        {
            if (!string.IsNullOrWhiteSpace(item.RequiredTourId) && !string.IsNullOrWhiteSpace(activeTourId))
            {
                if (string.Equals(item.RequiredTourId!.Trim(), activeTourId!.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            var activeTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(activeTourTag))
            {
                foreach (var part in activeTourTag!.Split(','))
                {
                    string t = part.Trim();
                    if (t.Length > 0)
                    {
                        activeTags.Add(t);
                    }
                }
            }

            bool activeIsTribute = (!string.IsNullOrWhiteSpace(activeTourId) &&
                    activeTourId!.Trim().StartsWith("artist_", StringComparison.OrdinalIgnoreCase))
                || activeTags.Contains("artist_cover")
                || activeTags.Contains("dynamic_tribute");

            if (activeIsTribute)
            {
                activeTags.Add("artist_cover");
                activeTags.Add("dynamic_tribute");
            }

            if (activeTags.Count == 0)
            {
                return false;
            }

            foreach (var reqTag in item.EnumerateRequiredTourTags())
            {
                if (activeTags.Contains(reqTag))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesCompletedTours(
            ShopItemDefinition item,
            IReadOnlyCollection<string>? completedTourIds,
            IReadOnlyCollection<string>? completedTourTags)
        {
            bool completedAnyTribute = false;
            if (completedTourIds != null)
            {
                string? reqId = string.IsNullOrWhiteSpace(item.RequiredTourId) ? null : item.RequiredTourId!.Trim();
                foreach (var id in completedTourIds)
                {
                    string? cleanId = id?.Trim();
                    if (string.IsNullOrEmpty(cleanId)) continue;

                    if (reqId != null && string.Equals(cleanId, reqId, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    if (cleanId!.StartsWith("artist_", StringComparison.OrdinalIgnoreCase))
                    {
                        completedAnyTribute = true;
                    }
                }
            }

            if (completedTourTags != null)
            {
                foreach (var t in completedTourTags)
                {
                    if (!string.IsNullOrWhiteSpace(t) && IsArtistTributeTag(t.Trim()))
                    {
                        completedAnyTribute = true;
                        break;
                    }
                }
            }

            foreach (var reqTag in item.EnumerateRequiredTourTags())
            {
                if (completedAnyTribute && IsArtistTributeTag(reqTag))
                {
                    return true;
                }

                if (completedTourTags != null)
                {
                    foreach (var tag in completedTourTags)
                    {
                        if (string.Equals(tag?.Trim(), reqTag, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        public static ShopCatalog LoadFromFileOrDefault(string? jsonPath)
        {
            if (jsonPath != null && !string.IsNullOrWhiteSpace(jsonPath) && File.Exists(jsonPath))
            {
                try
                {
                    var text = File.ReadAllText(jsonPath);
                    var file = JsonConvert.DeserializeObject<ShopCatalogFile>(text);
                    if (file?.Items != null && file.Items.Count > 0)
                    {
                        return new ShopCatalog(file.Items);
                    }
                }
                catch
                {
                    // Fall back to built-in items
                }
            }

            return new ShopCatalog(CreateFallbackItems());
        }

        private static Dictionary<string, AccountBadgeInfo> BuildShopBadgeLookup(IEnumerable<ShopItemDefinition> items)
        {
            var map = new Dictionary<string, AccountBadgeInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in items)
            {
                if (!string.Equals(item.Category, "Badge", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string tag = item.BadgeTag != null && !string.IsNullOrWhiteSpace(item.BadgeTag)
                    ? item.BadgeTag.Trim()
                    : item.Name.ToUpperInvariant();
                string color = item.BadgeColor != null && !string.IsNullOrWhiteSpace(item.BadgeColor)
                    ? item.BadgeColor.Trim()
                    : "#FACC15";

                map[item.Id] = new AccountBadgeInfo
                {
                    Id = item.Id,
                    Name = item.Name,
                    Tag = tag,
                    ColorHex = color,
                    SourceAchievementId = "shop",
                    Description = item.Description,
                    IconPath = !string.IsNullOrWhiteSpace(item.BadgeIcon) ? item.BadgeIcon : item.GetEffectivePreviewImage(),
                };
            }
            return map;
        }

        private static List<ShopItemDefinition> CreateFallbackItems() => new()
        {
            new ShopItemDefinition
            {
                Id = "shop_hw_garage_wood",
                Name = "Garage Woodgrain Highway",
                Description = "Warm analog amber highway with vintage woodgrain contrast.",
                Category = "Highway",
                Price = 300,
                RequiredEra = 1,
                Highway = new ShopHighwayPalette
                {
                    StarPower = "#F59E0B",
                    Base1 = "#1F140E",
                    Base2 = "#4A3122",
                    Pattern = "#6B4423",
                    Groove1 = "#2E1A0F",
                    Groove2 = "#8C5225",
                    GroovePattern = "#C97A2B",
                },
            },
            new ShopItemDefinition
            {
                Id = "shop_badge_garage_punk",
                Name = "Garage Punk Pin",
                Description = "Classic analog dive-bar nameplate badge.",
                Category = "Badge",
                Price = 250,
                RequiredEra = 1,
                BadgeTag = "GARAGE PUNK",
                BadgeColor = "#FB923C",
            },
        };
    }
}
