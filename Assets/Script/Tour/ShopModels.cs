#nullable enable
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace YARG.Tour
{
    [JsonConverter(typeof(StringEnumConverter))]
    public enum ShopUnlockScope
    {
        Core,
        ActiveOrCompletedTour,
        CompletedTourOnly,
    }

    public static class ShopCategory
    {
        public const string Highway = "Highway";
        public const string ColorProfile = "ColorProfile";
        public const string Badge = "Badge";
        public const string Guitar = "Guitar";
        public const string Bass = "Bass";
        public const string Vocals = "Vocals";
        public const string Venue = "Venue";
        public const string Character = "Character";
    }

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

        /// <summary>Optional relative path under StreamingAssets for a custom highway background.png texture.</summary>
        public string? BackgroundTexture { get; set; }
        /// <summary>Optional relative path under StreamingAssets for a custom highway side.png texture.</summary>
        public string? SideTexture { get; set; }
        public int? Base2Alpha { get; set; }
        public int? PatternAlpha { get; set; }
        public int? Groove2Alpha { get; set; }
        public int? GroovePatternAlpha { get; set; }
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
        /// <summary>"Highway", "ColorProfile", "Badge", "Guitar", "Bass", "Vocals", "Character", or "Venue".</summary>
        public string Category { get; set; } = "Highway";
        public long Price { get; set; }
        public int RequiredEra { get; set; } = 1;
        public int RequiredTourGigsCleared { get; set; }
        public bool IsPrestige { get; set; }

        public string? BadgeTag { get; set; }
        public string? BadgeColor { get; set; }
        public string? BadgeIcon { get; set; }
        public string? PreviewImage { get; set; }
        public string? HeroImagePath { get; set; }
        public string? InstrumentPackage { get; set; }
        public string? InstrumentBundleFile { get; set; }
        public string? InstrumentRole { get; set; }
        public string? CharacterPackage { get; set; }
        public string? CharacterBundleFile { get; set; }
        public string? VenueBackdropFile { get; set; }

        /// <summary>Contextual tour visibility &amp; unlock scope (defaults to Core).</summary>
        public ShopUnlockScope UnlockScope { get; set; } = ShopUnlockScope.Core;
        public string? RequiredTourId { get; set; }
        public string? RequiredTourTag { get; set; }
        public List<string>? RequiredTourTags { get; set; }

        public ShopHighwayPalette? Highway { get; set; }
        public ShopGemPalette? Gems { get; set; }

        public string? GetEffectivePreviewImage() =>
            !string.IsNullOrWhiteSpace(HeroImagePath) ? HeroImagePath : PreviewImage;

        public string? GetEffectiveInstrumentPackage() =>
            !string.IsNullOrWhiteSpace(InstrumentBundleFile) ? InstrumentBundleFile : InstrumentPackage;

        public string? GetEffectiveCharacterPackage() =>
            !string.IsNullOrWhiteSpace(CharacterBundleFile) ? CharacterBundleFile : CharacterPackage;

        public string? GetEffectiveVenueBackdrop() =>
            !string.IsNullOrWhiteSpace(VenueBackdropFile) ? VenueBackdropFile : GetEffectivePreviewImage();

        public int GetEffectiveRequiredTourGigs(int activeTourTotalGigs = 0)
        {
            int raw = Math.Max(0, RequiredTourGigsCleared);
            if (raw <= 0 || activeTourTotalGigs <= 0)
            {
                return raw;
            }

            return Math.Min(raw, Math.Max(0, activeTourTotalGigs - 1));
        }

        public IEnumerable<string> EnumerateRequiredTourTags()
        {
            if (!string.IsNullOrWhiteSpace(RequiredTourTag))
            {
                foreach (var part in RequiredTourTag!.Split(','))
                {
                    string trimmed = part.Trim();
                    if (trimmed.Length > 0)
                    {
                        yield return trimmed;
                    }
                }
            }

            if (RequiredTourTags != null)
            {
                for (int i = 0; i < RequiredTourTags.Count; i++)
                {
                    string? raw = RequiredTourTags[i];
                    if (!string.IsNullOrWhiteSpace(raw))
                    {
                        yield return raw!.Trim();
                    }
                }
            }
        }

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
