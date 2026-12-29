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

            return _items
                .Where(i => string.Equals(i.Category, category.Trim(), StringComparison.OrdinalIgnoreCase))
                .OrderBy(i => i.RequiredEra)
                .ThenBy(i => i.Price)
                .ToList();
        }

        /// <summary>
        /// Evaluates whether a shop item is unlocked for purchase by the specified band given its
        /// current Era, committed Active Tour, and Completed Tour history.
        /// </summary>
        public static bool IsItemUnlockedForBand(
            ShopItemDefinition item,
            BandRecord? band,
            IReadOnlyCollection<string>? completedTourIds,
            string? activeTourTag,
            IReadOnlyCollection<string>? completedTourTags,
            out string lockReason)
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
                if (matchesActive || matchesCompleted)
                {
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

        /// <summary>
        /// Contextual Tour-Gated store filter: hides locked items from tours the band is NOT currently
        /// playing and has NOT completed. Shows ONLY:
        /// 1. Items already owned by the shopper,
        /// 2. Core items unlocked for the band's current Era,
        /// 3. ActiveOrCompletedTour items matching the band's Active Tour or Completed Tours,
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
                    !string.Equals(item.Category, categoryFilter!.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool owned = ownedItemIds != null && ownedItemIds.Contains(item.Id);
                if (owned || IsItemUnlockedForBand(item, band, completedTourIds, activeTourTag, completedTourTags, out _))
                {
                    visible.Add(item);
                }
            }

            return visible
                .OrderByDescending(i => i.UnlockScope != ShopUnlockScope.Core)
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

            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                if (item.UnlockScope == ShopUnlockScope.Core)
                {
                    continue;
                }

                bool idMatch = !string.IsNullOrWhiteSpace(item.RequiredTourId) &&
                    string.Equals(item.RequiredTourId!.Trim(), tour.Id, StringComparison.OrdinalIgnoreCase);
                bool tagMatch = !string.IsNullOrWhiteSpace(item.RequiredTourTag) &&
                    tagSet.Contains(item.RequiredTourTag!.Trim());

                if (idMatch || tagMatch)
                {
                    matched.Add(item);
                }
            }

            return matched
                .OrderBy(i => i.UnlockScope == ShopUnlockScope.CompletedTourOnly ? 1 : 0)
                .ThenBy(i => i.Category == "Guitar" || i.Category == "Bass" ? 0 : i.Category == "Highway" ? 1 : 2)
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
                .ThenBy(i => i.Category == "Guitar" || i.Category == "Bass" ? 0 : i.Category == "Highway" ? 1 : 2)
                .ThenBy(i => i.Price)
                .ToList();
        }

        private static bool MatchesActiveTour(ShopItemDefinition item, string? activeTourId, string? activeTourTag)
        {
            if (!string.IsNullOrWhiteSpace(item.RequiredTourId) && !string.IsNullOrWhiteSpace(activeTourId))
            {
                if (string.Equals(item.RequiredTourId!.Trim(), activeTourId!.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            if (!string.IsNullOrWhiteSpace(item.RequiredTourTag) && !string.IsNullOrWhiteSpace(activeTourTag))
            {
                string req = item.RequiredTourTag!.Trim();
                if (activeTourTag!.IndexOf(',') >= 0)
                {
                    string[] parts = activeTourTag.Split(',');
                    for (int i = 0; i < parts.Length; i++)
                    {
                        if (string.Equals(parts[i].Trim(), req, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
                else if (string.Equals(req, activeTourTag.Trim(), StringComparison.OrdinalIgnoreCase))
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
            if (!string.IsNullOrWhiteSpace(item.RequiredTourId) && completedTourIds != null)
            {
                string reqId = item.RequiredTourId!.Trim();
                foreach (var id in completedTourIds)
                {
                    if (string.Equals(id?.Trim(), reqId, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(item.RequiredTourTag) && completedTourTags != null)
            {
                string reqTag = item.RequiredTourTag!.Trim();
                foreach (var tag in completedTourTags)
                {
                    if (string.Equals(tag?.Trim(), reqTag, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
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
