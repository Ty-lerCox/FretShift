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
                    IconPath = !string.IsNullOrWhiteSpace(item.BadgeIcon) ? item.BadgeIcon : item.PreviewImage,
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
