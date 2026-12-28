#nullable enable
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace YARG.Tour
{
    public sealed class ShopHighwayPalette
    {
        public string StarPower { get; set; } = "#FF9800";
        public string Base1 { get; set; } = "#0F0F0F";
        public string Base2 { get; set; } = "#4B4B4B";
        public string Pattern { get; set; } = "#575757";
        public string Groove1 { get; set; } = "#000933";
        public string Groove2 { get; set; } = "#2333C4";
        public string GroovePattern { get; set; } = "#2C499E";
        public float BaseWaviness { get; set; } = 0.01f;
        public float SideWaviness { get; set; } = 0.01f;
    }

    public sealed class ShopGemPalette
    {
        public string Green { get; set; } = "#22C55E";
        public string Red { get; set; } = "#EF4444";
        public string Yellow { get; set; } = "#FACC15";
        public string Blue { get; set; } = "#3B82F6";
        public string Orange { get; set; } = "#F97316";
        public string Open { get; set; } = "#A855F7";
        public string StarPower { get; set; } = "#38BDF8";
    }

    public sealed class ShopItemDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        /// <summary>"Highway", "ColorProfile", or "Badge".</summary>
        public string Category { get; set; } = "Highway";
        public long Price { get; set; }
        public int RequiredEra { get; set; } = 1;
        public bool IsPrestige { get; set; }

        public string? BadgeTag { get; set; }
        public string? BadgeColor { get; set; }
        public ShopHighwayPalette? Highway { get; set; }
        public ShopGemPalette? Gems { get; set; }

        public Guid GetDeterministicPresetGuid()
        {
            using var md5 = MD5.Create();
            byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes($"YARG.Shop.{Category}.{Id}"));
            return new Guid(hash);
        }
    }

    public sealed class ShopCatalogFile
    {
        public int Version { get; set; } = 1;
        public List<ShopItemDefinition> Items { get; set; } = new();
    }
}
