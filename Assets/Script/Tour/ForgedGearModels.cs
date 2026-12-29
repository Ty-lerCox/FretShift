#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Newtonsoft.Json;
using SQLite;

namespace YARG.Tour
{
    public static class ForgedItemTypes
    {
        public const string Highway = "Highway";
        public const string Badge = "Badge";
        public const string GuitarFinish = "GuitarFinish";

        public static readonly string[] All = new[]
        {
            Highway,
            GuitarFinish,
            Badge,
        };

        public static string Normalize(string? itemType)
        {
            if (string.IsNullOrWhiteSpace(itemType))
            {
                return Highway;
            }

            string trimmed = itemType!.Trim();
            if (string.Equals(trimmed, Badge, StringComparison.OrdinalIgnoreCase))
            {
                return Badge;
            }

            if (string.Equals(trimmed, GuitarFinish, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "Guitar", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "ColorProfile", StringComparison.OrdinalIgnoreCase))
            {
                return GuitarFinish;
            }

            return Highway;
        }

        public static string GetDisplayLabel(string? itemType)
        {
            string norm = Normalize(itemType);
            return norm switch
            {
                Badge => "1-of-1 Enamel Flex Badge",
                GuitarFinish => "1-of-1 Signature Guitar Finish",
                _ => "1-of-1 Custom Highway",
            };
        }
    }

    public static class ForgedRarityTiers
    {
        public const string Signature = "Signature";
        public const string Mythic = "Mythic";
        public const string TourBoss = "Tour Boss";

        public static string Normalize(string? rarity)
        {
            if (string.IsNullOrWhiteSpace(rarity))
            {
                return Signature;
            }

            string trimmed = rarity!.Trim();
            if (string.Equals(trimmed, TourBoss, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "TourBoss", StringComparison.OrdinalIgnoreCase))
            {
                return TourBoss;
            }

            if (string.Equals(trimmed, Mythic, StringComparison.OrdinalIgnoreCase))
            {
                return Mythic;
            }

            return Signature;
        }

        public static string GetRarityColorHex(string? rarity)
        {
            string norm = Normalize(rarity);
            return norm switch
            {
                TourBoss => "#FACC15",
                Mythic => "#A855F7",
                _ => "#00D3FF",
            };
        }
    }

    public static class ForgedPerkKinds
    {
        public const string None = "";
        public const string TourCashBonus = "TourCashBonus";
        public const string TourFansBonus = "TourFansBonus";
        public const string TourCrowdDrainShield = "TourCrowdDrainShield";
    }

    /// <summary>
    /// Persistent 1-of-1 AI-forged or deterministic procedurally-forged commemorative gear record
    /// stored additively inside <c>accounts.db</c> (<c>ForgedItems</c> table).
    /// </summary>
    [Table("ForgedItems")]
    public sealed class ForgedItemRecord
    {
        public const string EquippedBadgePrefix = "forged:";

        [PrimaryKey]
        public Guid Id { get; set; }

        [Indexed]
        public Guid AccountId { get; set; }

        [Indexed]
        public Guid BandId { get; set; }

        /// <summary>"Highway", "Badge", or "GuitarFinish".</summary>
        public string ItemType { get; set; } = ForgedItemTypes.Highway;

        public string Title { get; set; } = string.Empty;

        public string LoreInscription { get; set; } = string.Empty;

        /// <summary>"Signature", "Mythic", or "Tour Boss".</summary>
        public string RarityTier { get; set; } = ForgedRarityTiers.Signature;

        /// <summary>Serialized <see cref="ForgedGigProvenance"/> capturing gig setlist &amp; performance context.</summary>
        public string SeedJson { get; set; } = string.Empty;

        /// <summary>Relative path under <c>PersistentDataPath</c>, e.g. <c>forged/&lt;guid&gt;.png</c>.</summary>
        public string AssetRelativePath { get; set; } = string.Empty;

        public string PrimaryColorHex { get; set; } = "#00D3FF";

        public string AccentColorHex { get; set; } = "#FACC15";

        public string Perk1Kind { get; set; } = string.Empty;

        public float Perk1Value { get; set; }

        public string Perk1Filter { get; set; } = string.Empty;

        public string Perk2Kind { get; set; } = string.Empty;

        public float Perk2Value { get; set; }

        public string Perk2Filter { get; set; } = string.Empty;

        public bool IsEquipped { get; set; }

        public DateTime ForgedAt { get; set; }

        public static string ToEquippedBadgeKey(Guid forgedItemId)
        {
            return EquippedBadgePrefix + forgedItemId.ToString("D");
        }

        public static bool TryParseEquippedBadgeKey(string? badgeId, out Guid forgedItemId)
        {
            forgedItemId = Guid.Empty;
            if (badgeId == null || string.IsNullOrWhiteSpace(badgeId))
            {
                return false;
            }

            string trimmed = badgeId.Trim();
            if (!trimmed.StartsWith(EquippedBadgePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string rawGuid = trimmed.Substring(EquippedBadgePrefix.Length).Trim();
            return Guid.TryParse(rawGuid, out forgedItemId) && forgedItemId != Guid.Empty;
        }

        public string GetEffectiveBadgeTag()
        {
            var prov = TryParseProvenance();
            if (prov != null && !string.IsNullOrWhiteSpace(prov.SuggestedBadgeTag))
            {
                return SanitizeBadgeTag(prov.SuggestedBadgeTag!);
            }

            if (string.IsNullOrWhiteSpace(Title))
            {
                return "1-OF-1";
            }

            var words = Title.Split(new[] { ' ', '-', '\'', '"' }, StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder();
            foreach (var w in words)
            {
                if (string.Equals(w, "The", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(w, "Of", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(w, "At", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (sb.Length == 0 && w.Length <= 8)
                {
                    sb.Append(w.ToUpperInvariant());
                }
                else if (sb.Length + 1 + w.Length <= 11)
                {
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(w.ToUpperInvariant());
                    break;
                }
            }

            return sb.Length > 0 ? SanitizeBadgeTag(sb.ToString()) : "1-OF-1";
        }

        public ForgedGigProvenance? TryParseProvenance()
        {
            if (string.IsNullOrWhiteSpace(SeedJson))
            {
                return null;
            }

            try
            {
                return JsonConvert.DeserializeObject<ForgedGigProvenance>(SeedJson);
            }
            catch
            {
                return null;
            }
        }

        private static string SanitizeBadgeTag(string raw)
        {
            string clean = raw.Trim().Trim('[', ']').ToUpperInvariant();
            if (clean.Length > 12)
            {
                clean = clean.Substring(0, 12).Trim();
            }

            return clean.Length > 0 ? clean : "1-OF-1";
        }
    }

    public sealed class ForgedSongProvenance
    {
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public string Genre { get; set; } = string.Empty;
        public int Year { get; set; }
        public int Stars { get; set; }
        public float Accuracy { get; set; }
        public bool IsFc { get; set; }
    }

    /// <summary>
    /// Complete gig-seeded context serialized into <see cref="ForgedItemRecord.SeedJson"/>.
    /// </summary>
    public sealed class ForgedGigProvenance
    {
        public string BandName { get; set; } = "The House Band";
        public string GigId { get; set; } = string.Empty;
        public string GigName { get; set; } = "Studio Showcase";
        public string TourId { get; set; } = string.Empty;
        public string TourName { get; set; } = string.Empty;
        public string VenueId { get; set; } = string.Empty;
        public string VenueName { get; set; } = "Velvet Dive";
        public int Era { get; set; } = 1;
        /// <summary>"Arena", "SessionPro", or "Hybrid".</summary>
        public string TrackMode { get; set; } = "Arena";
        public string DominantInstrument { get; set; } = "Guitar";
        public bool IsHeadliner { get; set; }
        public bool IsWager { get; set; }
        public bool IsTourBoss { get; set; }
        public float AverageStars { get; set; } = 5.0f;
        /// <summary>Normalized 0..1 accuracy fraction (e.g. 0.98 = 98%).</summary>
        public float AverageAccuracy { get; set; } = 0.95f;
        public bool IsFullCombo { get; set; }
        public string? SuggestedBadgeTag { get; set; }
        public string GeneratorMode { get; set; } = "ProceduralOffline";
        public List<ForgedSongProvenance> Songs { get; set; } = new List<ForgedSongProvenance>();

        [JsonIgnore]
        public float DisplayAccuracyPercent =>
            AverageAccuracy <= 1.01f ? AverageAccuracy * 100f : AverageAccuracy;

        public string FormatCompactSummary(string separator = " · ")
        {
            string starStr = string.Format(CultureInfo.InvariantCulture, "{0:0.0}*", AverageStars);
            string accStr = string.Format(CultureInfo.InvariantCulture, "{0:0}%", DisplayAccuracyPercent);
            string fcPart = IsFullCombo ? " FC" : string.Empty;
            string venue = !string.IsNullOrWhiteSpace(VenueName) ? VenueName : "Stage Noir";
            string band = !string.IsNullOrWhiteSpace(BandName) ? BandName : "Solo Act";

            if (Songs != null && Songs.Count > 0)
            {
                string firstSong = Songs[0].Title;
                string extra = Songs.Count > 1 ? $" +{Songs.Count - 1}" : string.Empty;
                return $"{band}{separator}{venue} (Era {Math.Max(1, Era)}){separator}{firstSong}{extra}{separator}{starStr} ({accStr}{fcPart})";
            }

            return $"{band}{separator}{venue} (Era {Math.Max(1, Era)}){separator}{DominantInstrument}{separator}{starStr} ({accStr}{fcPart})";
        }

        public string FormatSetlistLine(int maxSongs = 3)
        {
            if (Songs == null || Songs.Count == 0)
            {
                return !string.IsNullOrWhiteSpace(GigName) ? GigName : "Freestyle Showcase";
            }

            var parts = new List<string>(Math.Min(maxSongs, Songs.Count));
            int limit = Math.Min(maxSongs, Songs.Count);
            for (int i = 0; i < limit; i++)
            {
                var s = Songs[i];
                if (!string.IsNullOrWhiteSpace(s.Artist))
                {
                    parts.Add($"{s.Title} ({s.Artist})");
                }
                else
                {
                    parts.Add(s.Title);
                }
            }

            if (Songs.Count > limit)
            {
                parts.Add($"+{Songs.Count - limit} more");
            }

            return string.Join(", ", parts);
        }
    }

    public sealed class ForgeRequest
    {
        public Guid AccountId { get; set; }
        public Guid BandId { get; set; }
        public string? RequestedItemType { get; set; }
        public ForgedGigProvenance? Provenance { get; set; }
        public string PersistentDataPath { get; set; } = string.Empty;
        public int TokenCost { get; set; } = 1;
        public bool AutoEquip { get; set; } = true;
        public string? GeminiApiKeyOverride { get; set; }
        public bool ForceOfflineProcedural { get; set; }
        public int? DeterministicNonceOverride { get; set; }
    }

    public sealed class ForgeOutcome
    {
        public bool Succeeded { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public ForgedItemRecord? Item { get; set; }
        public int RemainingForgeTokens { get; set; }
        public bool UsedGeminiCloud { get; set; }
        public string FullAssetPath { get; set; } = string.Empty;
    }
}
