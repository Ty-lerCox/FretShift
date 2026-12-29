#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using YARG.Accounts;
using YARG.Core;

namespace YARG.Tour
{
    public sealed class GeneratedForgeSpec
    {
        public string Title { get; set; } = string.Empty;
        public string LoreInscription { get; set; } = string.Empty;
        public string BadgeTag { get; set; } = "1-OF-1";
        public string RarityTier { get; set; } = ForgedRarityTiers.Signature;
        public string PrimaryColorHex { get; set; } = "#00D3FF";
        public string AccentColorHex { get; set; } = "#FACC15";
        public string Perk1Kind { get; set; } = string.Empty;
        public float Perk1Value { get; set; }
        public string Perk1Filter { get; set; } = string.Empty;
        public string Perk2Kind { get; set; } = string.Empty;
        public float Perk2Value { get; set; }
        public string Perk2Filter { get; set; } = string.Empty;
        public byte[] PngBytes { get; set; } = Array.Empty<byte>();
        public bool UsedGeminiCloud { get; set; }
    }

    public sealed class GeminiCloudForgeResponse
    {
        public string? Title { get; set; }
        public string? LoreInscription { get; set; }
        public string? BadgeTag { get; set; }
        public string? PrimaryColorHex { get; set; }
        public string? AccentColorHex { get; set; }
        public byte[]? ImagePngBytes { get; set; }
    }

    public interface IGeminiForgeClient
    {
        GeminiCloudForgeResponse? TryGenerateWithGemini(
            string apiKey,
            string itemType,
            string rarityTier,
            ForgedGigProvenance provenance);
    }

    /// <summary>
    /// Dual-mode 1-of-1 Signature Gear Forging Pipeline for Milestone 6:
    /// - Cloud Mode: Calls Gemini Interactions API (<c>gemini-helium</c> + <c>gemini-nano-banana-3</c>)
    ///   when <c>GEMINI_API_KEY</c> (or account meta <c>GeminiApiKey</c>) is configured.
    /// - Offline Mode: 100% deterministic, instant procedural Stage Noir / genre-themed title, lore,
    ///   palette, Tour-only perks, and lossless RGBA32 PNG texture generation.
    /// Guarantees atomic Forge Token deduction and idempotent rollback on any error.
    /// </summary>
    public static class AiForgeService
    {
        public const string ForgedDirectoryName = "forged";
        public const string LatestProvenanceAccountMetaPrefix = "LatestForgeProvenance:";
        public const string LatestProvenanceBandMetaPrefix = "LatestForgeProvenanceBand:";
        public const string GeminiApiKeyMetaKey = "GeminiApiKey";

        internal static readonly byte[] PngSignature = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        public static IGeminiForgeClient DefaultGeminiClient { get; set; } = new HttpGeminiForgeClient();

        private static readonly (string Name, string PrimaryHex, string AccentHex, string[] GenreHints)[] Palettes =
        {
            ("Stage Noir Cyan", "#00D3FF", "#FACC15", new[] { "electronic", "synth", "wave", "dance" }),
            ("Seattle Flannel Ember", "#D97706", "#FDE047", new[] { "grunge", "alternative", "90s", "alt" }),
            ("Obsidian Shred Crimson", "#EF4444", "#F97316", new[] { "metal", "thrash", "hardcore", "prog" }),
            ("Custom Shop Torrefied Gold", "#F59E0B", "#34D399", new[] { "classic", "blues", "southern", "country", "acoustic" }),
            ("Neon Indie Ultraviolet", "#A855F7", "#EC4899", new[] { "indie", "pop", "new wave", "disco" }),
            ("Basement Riot Emerald", "#22C55E", "#38BDF8", new[] { "punk", "ska", "garage", "emo" }),
            ("Stadium Sapphire Midnight", "#3B82F6", "#00D3FF", new[] { "rock", "arena" }),
        };

        private static readonly string[] ArenaPrefixes =
        {
            "Stage Noir", "Obsidian", "Pyro", "Neon", "Amplified", "High-Voltage", "Encore", "Midnight"
        };

        private static readonly string[] SessionProPrefixes =
        {
            "Custom Shop", "Torrefied", "Nitro-Relic", "Hand-Wound", "Luthier", "Sunburst", "Vintage", "Boutique"
        };

        private static readonly string[] HighwayNouns =
        {
            "Fretboard", "Runway", "Deck", "Expressway", "Soundboard", "Avenue", "Monolith", " Horizon"
        };

        private static readonly string[] FinishNouns =
        {
            "Burnout", "Burst", "Top", "Caster", "Virtuoso", "Shredder", "Standard", "Signature"
        };

        private static readonly string[] BadgeNouns =
        {
            "Crest", "Medallion", "Pin", "Emblem", "Insignia", "Trophy", "Crown", "Seal"
        };

        public static string? ResolveGeminiApiKey(AccountDatabase? db = null, string? explicitOverride = null)
        {
            if (explicitOverride != null && !string.IsNullOrWhiteSpace(explicitOverride))
            {
                return explicitOverride.Trim();
            }

            string? envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            if (!string.IsNullOrWhiteSpace(envKey))
            {
                return envKey!.Trim();
            }

            string? metaKey = db?.GetMeta(GeminiApiKeyMetaKey);
            if (!string.IsNullOrWhiteSpace(metaKey))
            {
                return metaKey!.Trim();
            }

            return null;
        }

        public static ForgedGigProvenance BuildLatestProvenanceForAccount(
            AccountDatabase db,
            Guid accountId,
            Guid? bandId = null,
            TourCatalog? tourCatalog = null)
        {
            if (db != null)
            {
                if (accountId != Guid.Empty)
                {
                    string? accJson = db.GetMeta(LatestProvenanceAccountMetaPrefix + accountId.ToString("D"));
                    var parsedAcc = TryDeserializeProvenance(accJson);
                    if (parsedAcc != null)
                    {
                        return parsedAcc;
                    }
                }

                Guid? resolvedBandId = bandId ?? db.GetActiveBandId();
                if (resolvedBandId.HasValue && resolvedBandId.Value != Guid.Empty)
                {
                    string? bandJson = db.GetMeta(LatestProvenanceBandMetaPrefix + resolvedBandId.Value.ToString("D"));
                    var parsedBand = TryDeserializeProvenance(bandJson);
                    if (parsedBand != null)
                    {
                        return parsedBand;
                    }
                }

                // Synthesize provenance from latest BandGigCompletions + AccountSongCompletions
                var band = resolvedBandId.HasValue ? db.GetBand(resolvedBandId.Value) : null;
                var latestGig = band != null
                    ? db.GetBandGigCompletions(band.Id, limit: 10).FirstOrDefault(g => g.Passed)
                    : null;
                var recentSongs = accountId != Guid.Empty
                    ? db.GetRecentAccountSongCompletions(accountId, limit: 5)
                    : new List<AccountSongCompletionRecord>();

                var gigDef = (latestGig != null && tourCatalog != null)
                    ? tourCatalog.GetGig(latestGig.GigId)
                    : null;

                var prov = new ForgedGigProvenance
                {
                    BandName = band?.BandName ?? "The House Band",
                    GigId = latestGig?.GigId ?? string.Empty,
                    GigName = latestGig != null && !string.IsNullOrWhiteSpace(latestGig.GigName)
                        ? latestGig.GigName
                        : "Headliner Session",
                    TourName = gigDef?.CampaignName ?? (band?.ActiveTourName ?? string.Empty),
                    VenueId = latestGig?.VenueId ?? (gigDef?.VenueId ?? "velvet_dive"),
                    VenueName = gigDef != null && !string.IsNullOrWhiteSpace(gigDef.VenueName)
                        ? gigDef.VenueName
                        : FormatVenueIdFallback(latestGig?.VenueId),
                    Era = latestGig != null && latestGig.EraNumber > 0
                        ? latestGig.EraNumber
                        : (band?.CurrentEra ?? 1),
                    IsHeadliner = gigDef?.IsHeadliner ?? (latestGig != null && latestGig.ForgeTokensAwarded > 0 && !latestGig.IsWager),
                    IsWager = latestGig?.IsWager ?? false,
                    IsTourBoss = (latestGig?.EraNumber ?? (band?.CurrentEra ?? 1)) >= 4 && (latestGig?.ForgeTokensAwarded ?? 0) > 0,
                    AverageStars = latestGig != null && latestGig.AverageStars > 0f
                        ? latestGig.AverageStars
                        : (recentSongs.Count > 0 ? (float) recentSongs.Average(s => s.Stars) : 5.0f),
                    AverageAccuracy = latestGig != null && latestGig.AveragePercent > 0f
                        ? latestGig.AveragePercent
                        : (recentSongs.Count > 0 ? (float) recentSongs.Average(s => NormalizePercent(s.Percent)) : 0.96f),
                };

                if (recentSongs.Count > 0)
                {
                    bool anyRg = recentSongs.Any(IsRealGuitarRecord);
                    bool anyPlastic = recentSongs.Any(s => !IsRealGuitarRecord(s));
                    prov.TrackMode = anyRg && anyPlastic ? "Hybrid" : (anyRg ? "SessionPro" : "Arena");
                    prov.DominantInstrument = FormatInstrumentName((Instrument) recentSongs[0].Instrument, (GameMode) recentSongs[0].GameMode);
                    prov.IsFullCombo = recentSongs.Take(Math.Max(1, latestGig?.SongsCompleted ?? Math.Min(3, recentSongs.Count))).All(s => s.IsFc);

                    int takeCount = Math.Min(recentSongs.Count, Math.Max(1, latestGig?.SongsCompleted ?? 3));
                    for (int i = 0; i < takeCount; i++)
                    {
                        var s = recentSongs[i];
                        prov.Songs.Add(new ForgedSongProvenance
                        {
                            Title = string.IsNullOrWhiteSpace(s.SongName) ? "Untitled Track" : s.SongName,
                            Stars = s.Stars,
                            Accuracy = NormalizePercent(s.Percent),
                            IsFc = s.IsFc,
                        });
                    }
                }

                return prov;
            }

            return new ForgedGigProvenance();
        }

        public static void SaveLatestProvenance(
            AccountDatabase db,
            Guid bandId,
            IEnumerable<Guid>? accountIds,
            ForgedGigProvenance provenance)
        {
            if (db == null || provenance == null)
            {
                return;
            }

            string json = JsonConvert.SerializeObject(provenance, Formatting.None);
            if (bandId != Guid.Empty)
            {
                db.SetMeta(LatestProvenanceBandMetaPrefix + bandId.ToString("D"), json);
            }

            if (accountIds != null)
            {
                foreach (var accId in accountIds)
                {
                    if (accId != Guid.Empty)
                    {
                        db.SetMeta(LatestProvenanceAccountMetaPrefix + accId.ToString("D"), json);
                    }
                }
            }
        }

        public static string DetermineRarityTier(ForgedGigProvenance provenance)
        {
            if (provenance == null)
            {
                return ForgedRarityTiers.Signature;
            }

            if (provenance.IsTourBoss || (provenance.Era >= 4 && (provenance.IsHeadliner || provenance.IsWager)))
            {
                return ForgedRarityTiers.TourBoss;
            }

            if (provenance.IsWager ||
                provenance.Era >= 3 ||
                provenance.IsFullCombo ||
                provenance.AverageStars >= 5.5f ||
                provenance.DisplayAccuracyPercent >= 98.5f)
            {
                return ForgedRarityTiers.Mythic;
            }

            return ForgedRarityTiers.Signature;
        }

        /// <summary>
        /// Forges a 1-of-1 Signature Gear item, writes its PNG texture under <c>&lt;PersistentDataPath&gt;/forged/&lt;id&gt;.png</c>,
        /// deducts <see cref="ForgeRequest.TokenCost"/> atomically in <c>accounts.db</c>, and optionally auto-equips it.
        /// Any error during generation, disk write, or DB commit performs a clean rollback with zero token loss and zero orphan files.
        /// </summary>
        public static ForgeOutcome TryForgeSignatureItem(
            AccountDatabase db,
            ForgeRequest request,
            IGeminiForgeClient? geminiClient = null,
            Action? faultAfterAssetWriteForTest = null)
        {
            if (db == null || request == null || request.AccountId == Guid.Empty)
            {
                return new ForgeOutcome
                {
                    Succeeded = false,
                    ErrorMessage = "Invalid player account for AI Forge.",
                };
            }

            if (string.IsNullOrWhiteSpace(request.PersistentDataPath))
            {
                return new ForgeOutcome
                {
                    Succeeded = false,
                    ErrorMessage = "PersistentDataPath is required to store forged artwork.",
                };
            }

            int tokenCost = Math.Max(0, request.TokenCost);
            var account = db.GetAccount(request.AccountId);
            if (account == null)
            {
                return new ForgeOutcome
                {
                    Succeeded = false,
                    ErrorMessage = "Player Account was not found.",
                };
            }

            if (tokenCost > 0 && account.ForgeTokens < tokenCost)
            {
                return new ForgeOutcome
                {
                    Succeeded = false,
                    RemainingForgeTokens = account.ForgeTokens,
                    ErrorMessage = $"Need {tokenCost} AI Forge Token (Balance: {account.ForgeTokens} FT). Clear a Venue Headliner, Tour, or Promoter Wager!",
                };
            }

            Guid resolvedBandId = request.BandId != Guid.Empty
                ? request.BandId
                : (db.GetActiveBandId() ?? Guid.Empty);
            var provenance = CloneProvenance(
                request.Provenance ?? BuildLatestProvenanceForAccount(db, request.AccountId, resolvedBandId));

            int existingCount = db.GetForgedItems(request.AccountId).Count;
            string itemType = !string.IsNullOrWhiteSpace(request.RequestedItemType)
                ? ForgedItemTypes.Normalize(request.RequestedItemType)
                : ForgedItemTypes.All[existingCount % ForgedItemTypes.All.Length];

            int nonce = request.DeterministicNonceOverride ?? existingCount;
            GeneratedForgeSpec spec = GenerateDualModeSpec(
                db,
                request.AccountId,
                resolvedBandId,
                itemType,
                provenance,
                nonce,
                request.ForceOfflineProcedural,
                request.GeminiApiKeyOverride,
                geminiClient ?? DefaultGeminiClient);

            provenance.SuggestedBadgeTag = spec.BadgeTag;
            provenance.GeneratorMode = spec.UsedGeminiCloud ? "GeminiCloud" : "ProceduralOffline";

            Guid itemId = Guid.NewGuid();
            string relPath = ForgedDirectoryName + "/" + itemId.ToString("D") + ".png";
            string forgedDir = Path.Combine(request.PersistentDataPath, ForgedDirectoryName);
            string fullAssetPath = Path.Combine(forgedDir, itemId.ToString("D") + ".png");
            string tempAssetPath = fullAssetPath + ".tmp";

            try
            {
                Directory.CreateDirectory(forgedDir);
                File.WriteAllBytes(tempAssetPath, spec.PngBytes);
                if (File.Exists(fullAssetPath))
                {
                    File.Delete(fullAssetPath);
                }
                File.Move(tempAssetPath, fullAssetPath);

                // Optional fault-injection hook for verifying idempotent rollback in automated tests
                faultAfterAssetWriteForTest?.Invoke();

                var record = new ForgedItemRecord
                {
                    Id = itemId,
                    AccountId = request.AccountId,
                    BandId = resolvedBandId,
                    ItemType = itemType,
                    Title = spec.Title,
                    LoreInscription = spec.LoreInscription,
                    RarityTier = spec.RarityTier,
                    SeedJson = JsonConvert.SerializeObject(provenance, Formatting.None),
                    AssetRelativePath = relPath,
                    PrimaryColorHex = spec.PrimaryColorHex,
                    AccentColorHex = spec.AccentColorHex,
                    Perk1Kind = spec.Perk1Kind,
                    Perk1Value = spec.Perk1Value,
                    Perk1Filter = spec.Perk1Filter,
                    Perk2Kind = spec.Perk2Kind,
                    Perk2Value = spec.Perk2Value,
                    Perk2Filter = spec.Perk2Filter,
                    IsEquipped = false,
                    ForgedAt = DateTime.UtcNow,
                };

                if (!db.TryCommitForgedItem(
                    request.AccountId,
                    record,
                    tokenCost,
                    request.AutoEquip,
                    out int remainingTokens,
                    out string commitErr))
                {
                    SafeDeleteFile(tempAssetPath);
                    SafeDeleteFile(fullAssetPath);
                    return new ForgeOutcome
                    {
                        Succeeded = false,
                        RemainingForgeTokens = remainingTokens,
                        ErrorMessage = commitErr,
                    };
                }

                var saved = db.GetForgedItem(itemId) ?? record;
                return new ForgeOutcome
                {
                    Succeeded = true,
                    Item = saved,
                    RemainingForgeTokens = remainingTokens,
                    UsedGeminiCloud = spec.UsedGeminiCloud,
                    FullAssetPath = fullAssetPath,
                };
            }
            catch (Exception ex)
            {
                SafeDeleteFile(tempAssetPath);
                SafeDeleteFile(fullAssetPath);
                int currentTokens = db.GetAccount(request.AccountId)?.ForgeTokens ?? account.ForgeTokens;
                return new ForgeOutcome
                {
                    Succeeded = false,
                    RemainingForgeTokens = currentTokens,
                    ErrorMessage = $"AI Forge rolled back safely: {ex.Message}",
                };
            }
        }

        public static GeneratedForgeSpec GenerateDualModeSpec(
            AccountDatabase? db,
            Guid accountId,
            Guid bandId,
            string itemType,
            ForgedGigProvenance provenance,
            int deterministicNonce = 0,
            bool forceOfflineProcedural = false,
            string? apiKeyOverride = null,
            IGeminiForgeClient? geminiClient = null)
        {
            string cleanType = ForgedItemTypes.Normalize(itemType);
            var procedural = GenerateProceduralSpec(accountId, bandId, cleanType, provenance, deterministicNonce);

            if (forceOfflineProcedural)
            {
                return procedural;
            }

            string? apiKey = ResolveGeminiApiKey(db, apiKeyOverride);
            if (apiKey == null || string.IsNullOrWhiteSpace(apiKey))
            {
                return procedural;
            }

            var client = geminiClient ?? DefaultGeminiClient;
            try
            {
                var cloud = client.TryGenerateWithGemini(apiKey, cleanType, procedural.RarityTier, provenance);
                if (cloud == null)
                {
                    return procedural;
                }

                bool usedCloud = false;
                if (!string.IsNullOrWhiteSpace(cloud.Title))
                {
                    procedural.Title = SanitizeSingleLine(cloud.Title!, 48);
                    usedCloud = true;
                }

                if (!string.IsNullOrWhiteSpace(cloud.LoreInscription))
                {
                    procedural.LoreInscription = SanitizeSingleLine(cloud.LoreInscription!, 220);
                    usedCloud = true;
                }

                if (!string.IsNullOrWhiteSpace(cloud.BadgeTag))
                {
                    procedural.BadgeTag = SanitizeSingleLine(cloud.BadgeTag!, 12).ToUpperInvariant();
                }

                if (IsValidHexColor(cloud.PrimaryColorHex))
                {
                    procedural.PrimaryColorHex = NormalizeHexColor(cloud.PrimaryColorHex!);
                }

                if (IsValidHexColor(cloud.AccentColorHex))
                {
                    procedural.AccentColorHex = NormalizeHexColor(cloud.AccentColorHex!);
                }

                if (cloud.ImagePngBytes != null && HasValidPngHeader(cloud.ImagePngBytes))
                {
                    procedural.PngBytes = cloud.ImagePngBytes;
                    usedCloud = true;
                }
                else if (usedCloud)
                {
                    // Re-render procedural PNG with Gemini's chosen hex palette so art matches palette!
                    byte[] seed = ComputeDeterministicSeed(accountId, bandId, cleanType, provenance, deterministicNonce);
                    procedural.PngBytes = ProceduralForgePngWriter.RenderItemPng(
                        cleanType,
                        procedural.PrimaryColorHex,
                        procedural.AccentColorHex,
                        seed);
                }

                procedural.UsedGeminiCloud = usedCloud;
            }
            catch
            {
                // Seamless fallback to offline procedural spec on any cloud/network failure
                procedural.UsedGeminiCloud = false;
            }

            return procedural;
        }

        /// <summary>
        /// 100% deterministic, zero-network Stage Noir procedural generator for titles, gig-seeded lore,
        /// color palettes, Tour-only perks, and lossless PNG textures.
        /// </summary>
        public static GeneratedForgeSpec GenerateProceduralSpec(
            Guid accountId,
            Guid bandId,
            string itemType,
            ForgedGigProvenance provenance,
            int deterministicNonce = 0)
        {
            string cleanType = ForgedItemTypes.Normalize(itemType);
            var prov = provenance ?? new ForgedGigProvenance();
            string rarity = DetermineRarityTier(prov);
            byte[] seed = ComputeDeterministicSeed(accountId, bandId, cleanType, prov, deterministicNonce);

            var (primaryHex, accentHex, themeWord) = SelectPalette(prov, seed);
            string decadeTag = ResolveDecadeTag(prov);
            string title = BuildProceduralTitle(cleanType, prov, themeWord, decadeTag, seed);
            string lore = BuildProceduralLore(cleanType, rarity, prov);
            string badgeTag = BuildProceduralBadgeTag(prov, decadeTag, themeWord);

            RollTourOnlyPerks(rarity, prov, seed,
                out string p1Kind, out float p1Val, out string p1Filter,
                out string p2Kind, out float p2Val, out string p2Filter);

            byte[] png = ProceduralForgePngWriter.RenderItemPng(cleanType, primaryHex, accentHex, seed);

            return new GeneratedForgeSpec
            {
                Title = title,
                LoreInscription = lore,
                BadgeTag = badgeTag,
                RarityTier = rarity,
                PrimaryColorHex = primaryHex,
                AccentColorHex = accentHex,
                Perk1Kind = p1Kind,
                Perk1Value = p1Val,
                Perk1Filter = p1Filter,
                Perk2Kind = p2Kind,
                Perk2Value = p2Val,
                Perk2Filter = p2Filter,
                PngBytes = png,
                UsedGeminiCloud = false,
            };
        }

        public static bool HasValidPngHeader(byte[]? bytes)
        {
            if (bytes == null || bytes.Length < 24)
            {
                return false;
            }

            for (int i = 0; i < PngSignature.Length; i++)
            {
                if (bytes[i] != PngSignature[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static byte[] ComputeDeterministicSeed(
            Guid accountId,
            Guid bandId,
            string itemType,
            ForgedGigProvenance prov,
            int nonce)
        {
            var sb = new StringBuilder(512);
            sb.Append(accountId.ToString("D")).Append('|');
            sb.Append(bandId.ToString("D")).Append('|');
            sb.Append(itemType).Append('|');
            sb.Append(nonce.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(prov.BandName ?? string.Empty).Append('|');
            sb.Append(prov.GigId ?? string.Empty).Append('|');
            sb.Append(prov.VenueName ?? string.Empty).Append('|');
            sb.Append(prov.Era.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(prov.TrackMode ?? string.Empty).Append('|');
            sb.Append(prov.DominantInstrument ?? string.Empty).Append('|');
            sb.Append(prov.IsFullCombo ? '1' : '0').Append('|');
            sb.Append(Math.Round(prov.AverageStars, 2).ToString("0.00", CultureInfo.InvariantCulture)).Append('|');
            if (prov.Songs != null)
            {
                for (int i = 0; i < prov.Songs.Count; i++)
                {
                    var s = prov.Songs[i];
                    sb.Append(s.Title ?? string.Empty).Append('/')
                      .Append(s.Artist ?? string.Empty).Append('/')
                      .Append(s.Genre ?? string.Empty).Append('/')
                      .Append(s.Year.ToString(CultureInfo.InvariantCulture)).Append(';');
                }
            }

            using var sha = SHA256.Create();
            return sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        private static (string PrimaryHex, string AccentHex, string ThemeWord) SelectPalette(
            ForgedGigProvenance prov,
            byte[] seed)
        {
            string combinedGenres = prov.Songs != null
                ? string.Join(" ", prov.Songs.Select(s => s.Genre ?? string.Empty)) + " " + (prov.TourName ?? string.Empty)
                : (prov.TourName ?? string.Empty);

            for (int i = 0; i < Palettes.Length; i++)
            {
                var p = Palettes[i];
                for (int h = 0; h < p.GenreHints.Length; h++)
                {
                    if (combinedGenres.IndexOf(p.GenreHints[h], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        string word = p.GenreHints[0];
                        return (p.PrimaryHex, p.AccentHex, CultureInfo.InvariantCulture.TextInfo.ToTitleCase(word));
                    }
                }
            }

            int pick = seed[0] % Palettes.Length;
            var fallback = Palettes[pick];
            string fbWord = string.Equals(prov.TrackMode, "SessionPro", StringComparison.OrdinalIgnoreCase)
                ? "Virtuoso"
                : "Noir";
            return (fallback.PrimaryHex, fallback.AccentHex, fbWord);
        }

        private static string ResolveDecadeTag(ForgedGigProvenance prov)
        {
            if (prov.Songs != null)
            {
                var validYears = prov.Songs.Where(s => s.Year >= 1950 && s.Year <= 2035).Select(s => s.Year).ToList();
                if (validYears.Count > 0)
                {
                    int avgYear = (int) Math.Round(validYears.Average());
                    int twoDigit = (avgYear % 100) / 10 * 10;
                    return string.Format(CultureInfo.InvariantCulture, "'{0:00}s", twoDigit);
                }
            }

            return string.Empty;
        }

        private static string BuildProceduralTitle(
            string itemType,
            ForgedGigProvenance prov,
            string themeWord,
            string decadeTag,
            byte[] seed)
        {
            bool isSession = string.Equals(prov.TrackMode, "SessionPro", StringComparison.OrdinalIgnoreCase) ||
                (prov.DominantInstrument != null && prov.DominantInstrument.IndexOf("Real", StringComparison.OrdinalIgnoreCase) >= 0);

            string[] prefixes = isSession ? SessionProPrefixes : ArenaPrefixes;
            string prefix = prefixes[seed[1] % prefixes.Length];

            string[] nouns = itemType switch
            {
                ForgedItemTypes.Badge => BadgeNouns,
                ForgedItemTypes.GuitarFinish => FinishNouns,
                _ => HighwayNouns,
            };
            string noun = nouns[seed[2] % nouns.Length].Trim();

            string venueFirstWord = ExtractSalientWord(prov.VenueName);
            string core = !string.IsNullOrWhiteSpace(venueFirstWord) && (seed[3] & 1) == 0
                ? venueFirstWord
                : themeWord;

            if (!string.IsNullOrEmpty(decadeTag))
            {
                return SanitizeSingleLine($"The {decadeTag} {core} {noun}", 46);
            }

            return SanitizeSingleLine($"{prefix} {core} {noun}", 46);
        }

        private static string BuildProceduralLore(
            string itemType,
            string rarity,
            ForgedGigProvenance prov)
        {
            string band = !string.IsNullOrWhiteSpace(prov.BandName) ? prov.BandName : "The House Band";
            string venue = !string.IsNullOrWhiteSpace(prov.VenueName) ? prov.VenueName : "Velvet Dive";
            string starStr = string.Format(CultureInfo.InvariantCulture, "{0:0.0}*", prov.AverageStars);
            string accStr = string.Format(CultureInfo.InvariantCulture, "{0:0}%", prov.DisplayAccuracyPercent);
            string perfTag = prov.IsFullCombo
                ? $"{starStr} Full-Combo"
                : $"{starStr} ({accStr})";

            string modeLabel = string.Equals(prov.TrackMode, "SessionPro", StringComparison.OrdinalIgnoreCase)
                ? "Session Pro"
                : (prov.IsWager ? "High-Stakes Wager" : (prov.IsHeadliner ? "Headliner" : "Tour"));

            string artifactWord = itemType switch
            {
                ForgedItemTypes.Badge => "commemorative cloisonne crest",
                ForgedItemTypes.GuitarFinish => "1-of-1 custom luthier finish",
                _ => "1-of-1 Stage Noir highway deck",
            };

            if (prov.Songs != null && prov.Songs.Count > 0)
            {
                string setLine = prov.FormatSetlistLine(maxSongs: 2);
                return $"Forged for {band} at {venue} — {rarity} {artifactWord} commemorating a {perfTag} {modeLabel} clear featuring {setLine}.";
            }

            return $"Forged for {band} at {venue} — {rarity} {artifactWord} commemorating a {perfTag} {prov.DominantInstrument} {modeLabel} triumph.";
        }

        private static string BuildProceduralBadgeTag(ForgedGigProvenance prov, string decadeTag, string themeWord)
        {
            if (prov.IsTourBoss)
            {
                return "TOUR BOSS";
            }

            if (prov.IsFullCombo)
            {
                return !string.IsNullOrEmpty(decadeTag)
                    ? $"{decadeTag.TrimStart('\'').ToUpperInvariant()} FC"
                    : "1-OF-1 FC";
            }

            if (string.Equals(prov.TrackMode, "SessionPro", StringComparison.OrdinalIgnoreCase))
            {
                return "1-OF-1 PRO";
            }

            string upperTheme = (themeWord ?? "NOIR").ToUpperInvariant();
            if (upperTheme.Length > 7)
            {
                upperTheme = upperTheme.Substring(0, 7);
            }
            return $"1/1 {upperTheme}";
        }

        private static void RollTourOnlyPerks(
            string rarity,
            ForgedGigProvenance prov,
            byte[] seed,
            out string perk1Kind,
            out float perk1Val,
            out string perk1Filter,
            out string perk2Kind,
            out float perk2Val,
            out string perk2Filter)
        {
            string[] allKinds =
            {
                ForgedPerkKinds.TourCashBonus,
                ForgedPerkKinds.TourFansBonus,
                ForgedPerkKinds.TourCrowdDrainShield,
            };

            int k1Idx = seed[4] % allKinds.Length;
            perk1Kind = allKinds[k1Idx];

            bool isBoss = string.Equals(rarity, ForgedRarityTiers.TourBoss, StringComparison.OrdinalIgnoreCase);
            bool isMythic = string.Equals(rarity, ForgedRarityTiers.Mythic, StringComparison.OrdinalIgnoreCase);

            float[] tierValues = isBoss
                ? new[] { 0.15f, 0.15f }
                : isMythic
                    ? new[] { 0.12f, 0.14f, 0.15f }
                    : new[] { 0.10f, 0.11f, 0.12f, 0.15f };

            perk1Val = prov.IsFullCombo && !isBoss
                ? 0.15f
                : tierValues[seed[5] % tierValues.Length];
            perk1Filter = ChoosePerkFilter(perk1Kind, prov, isBoss, seed[6]);

            if (isBoss || isMythic)
            {
                int k2Idx = (k1Idx + 1 + (seed[7] % (allKinds.Length - 1))) % allKinds.Length;
                perk2Kind = allKinds[k2Idx];
                perk2Val = tierValues[seed[8] % tierValues.Length];
                perk2Filter = ChoosePerkFilter(perk2Kind, prov, isBoss, seed[9]);
            }
            else
            {
                perk2Kind = string.Empty;
                perk2Val = 0f;
                perk2Filter = string.Empty;
            }
        }

        private static string ChoosePerkFilter(string perkKind, ForgedGigProvenance prov, bool isBoss, byte seedByte)
        {
            if (string.Equals(perkKind, ForgedPerkKinds.TourCrowdDrainShield, StringComparison.OrdinalIgnoreCase))
            {
                return isBoss ? "All" : "RowdyOrWager";
            }

            if (isBoss)
            {
                return "All";
            }

            if (prov.IsWager)
            {
                return "Wager";
            }

            if (string.Equals(prov.TrackMode, "SessionPro", StringComparison.OrdinalIgnoreCase) ||
                (prov.DominantInstrument != null && prov.DominantInstrument.IndexOf("Real", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return "RealGuitar";
            }

            string decade = ResolveDecadeFilterKey(prov);
            string genre = ResolveDominantGenreFilterKey(prov);

            if (!string.IsNullOrEmpty(decade) && !string.IsNullOrEmpty(genre))
            {
                return (seedByte & 1) == 0 ? decade : genre;
            }

            if (!string.IsNullOrEmpty(genre))
            {
                return genre;
            }

            if (!string.IsNullOrEmpty(decade))
            {
                return decade;
            }

            return prov.IsHeadliner ? "Headliner" : "All";
        }

        private static string ResolveDecadeFilterKey(ForgedGigProvenance prov)
        {
            if (prov.Songs == null || prov.Songs.Count == 0)
            {
                return string.Empty;
            }

            var yrs = prov.Songs.Where(s => s.Year >= 1960 && s.Year <= 2029).Select(s => s.Year).ToList();
            if (yrs.Count == 0)
            {
                return string.Empty;
            }

            int avg = (int) Math.Round(yrs.Average());
            if (avg >= 1960 && avg <= 1969) return "60s";
            if (avg >= 1970 && avg <= 1979) return "70s";
            if (avg >= 1980 && avg <= 1989) return "80s";
            if (avg >= 1990 && avg <= 1999) return "90s";
            if (avg >= 2000 && avg <= 2009) return "2000s";
            if (avg >= 2010 && avg <= 2019) return "2010s";
            if (avg >= 2020 && avg <= 2029) return "2020s";
            return string.Empty;
        }

        private static string ResolveDominantGenreFilterKey(ForgedGigProvenance prov)
        {
            if (prov.Songs == null || prov.Songs.Count == 0)
            {
                return string.Empty;
            }

            string[] canonical = { "Rock", "Metal", "Grunge", "Alternative", "Punk", "Indie", "Pop", "Blues", "Classic" };
            foreach (var s in prov.Songs)
            {
                if (string.IsNullOrWhiteSpace(s.Genre)) continue;
                for (int i = 0; i < canonical.Length; i++)
                {
                    if (s.Genre.IndexOf(canonical[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return canonical[i];
                    }
                }
            }

            return string.Empty;
        }

        private static string ExtractSalientWord(string? raw)
        {
            if (raw == null || string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var parts = raw.Split(new[] { ' ', '-', '_', '\'', '"' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var p in parts)
            {
                if (p.Length < 3) continue;
                if (string.Equals(p, "The", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p, "And", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(p, "Club", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                return p;
            }

            return string.Empty;
        }

        private static ForgedGigProvenance? TryDeserializeProvenance(string? json)
        {
            if (json == null || string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                return JsonConvert.DeserializeObject<ForgedGigProvenance>(json);
            }
            catch
            {
                return null;
            }
        }

        private static ForgedGigProvenance CloneProvenance(ForgedGigProvenance src)
        {
            string json = JsonConvert.SerializeObject(src, Formatting.None);
            return JsonConvert.DeserializeObject<ForgedGigProvenance>(json) ?? new ForgedGigProvenance();
        }

        private static bool IsRealGuitarRecord(AccountSongCompletionRecord rec)
        {
            var mode = (GameMode) rec.GameMode;
            var inst = (Instrument) rec.Instrument;
            return mode == GameMode.ProGuitar ||
                inst == Instrument.ProGuitar_17Fret ||
                inst == Instrument.ProGuitar_22Fret ||
                inst == Instrument.ProBass_17Fret ||
                inst == Instrument.ProBass_22Fret;
        }

        private static string FormatInstrumentName(Instrument inst, GameMode mode)
        {
            if (mode == GameMode.ProGuitar ||
                inst == Instrument.ProGuitar_17Fret ||
                inst == Instrument.ProGuitar_22Fret)
            {
                return "Real Guitar";
            }

            if (inst == Instrument.ProBass_17Fret || inst == Instrument.ProBass_22Fret)
            {
                return "Real Bass";
            }

            if (inst == Instrument.FiveFretBass || inst == Instrument.SixFretBass) return "Bass";
            if (inst == Instrument.FourLaneDrums || inst == Instrument.FiveLaneDrums ||
                inst == Instrument.ProDrums || inst == Instrument.EliteDrums) return "Drums";
            if (inst == Instrument.Vocals || inst == Instrument.Harmony || inst == Instrument.PartyVocals) return "Vocals";
            if (inst == Instrument.Keys || inst == Instrument.ProKeys || inst == Instrument.SixLaneKeys) return "Keys";
            return "Guitar";
        }

        private static float NormalizePercent(float raw)
        {
            if (raw > 1.01f)
            {
                return Math.Clamp(raw / 100f, 0f, 1f);
            }

            return Math.Clamp(raw, 0f, 1f);
        }

        private static string FormatVenueIdFallback(string? venueId)
        {
            if (venueId == null || string.IsNullOrWhiteSpace(venueId))
            {
                return "Velvet Dive";
            }

            string spaced = venueId.Trim().Replace('_', ' ').Replace('-', ' ');
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(spaced);
        }

        private static string SanitizeSingleLine(string raw, int maxLen)
        {
            string clean = (raw ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
            if (clean.Length > maxLen)
            {
                clean = clean.Substring(0, maxLen).Trim();
            }

            return clean;
        }

        private static bool IsValidHexColor(string? hex)
        {
            if (hex == null || string.IsNullOrWhiteSpace(hex))
            {
                return false;
            }

            string clean = hex.Trim().TrimStart('#');
            if (clean.Length != 6)
            {
                return false;
            }

            return int.TryParse(clean, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _);
        }

        private static string NormalizeHexColor(string hex)
        {
            return "#" + hex.Trim().TrimStart('#').ToUpperInvariant();
        }

        private static void SafeDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignore best-effort cleanup failure
            }
        }
    }

    /// <summary>
    /// HTTP client calling the Gemini Interactions API (<c>POST /v1beta/interactions</c>) with
    /// <c>gemini-helium</c> for structured JSON lore/palette and <c>gemini-nano-banana-3</c> for PNG artwork.
    /// </summary>
    public sealed class HttpGeminiForgeClient : IGeminiForgeClient
    {
        private const string InteractionsEndpoint = "https://generativelanguage.googleapis.com/v1beta/interactions";
        private const string DefaultTextModel = "gemini-helium";
        private const string DefaultImageModel = "gemini-nano-banana-3";

        private static readonly HttpClient SharedClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(45),
        };

        public GeminiCloudForgeResponse? TryGenerateWithGemini(
            string apiKey,
            string itemType,
            string rarityTier,
            ForgedGigProvenance provenance)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return null;
            }

            var response = new GeminiCloudForgeResponse();

            // 1. Metadata & Lore via gemini-helium structured JSON output
            string textModel = Environment.GetEnvironmentVariable("YARG_GEMINI_TEXT_MODEL") ?? DefaultTextModel;
            string setlistDesc = provenance.FormatSetlistLine(maxSongs: 5);
            string lorePrompt =
                $"Design a 1-of-1 commemorative rhythm-game {itemType} ({rarityTier} tier) in FretShift Stage Noir aesthetic. " +
                $"Band: '{provenance.BandName}', Venue: '{provenance.VenueName}' (Era {provenance.Era}), " +
                $"Track: {provenance.TrackMode}, Instrument: {provenance.DominantInstrument}, " +
                $"Performance: {provenance.AverageStars:0.0} stars, {provenance.DisplayAccuracyPercent:0}% accuracy, FC={provenance.IsFullCombo}. " +
                $"Setlist: {setlistDesc}. " +
                "Return concise JSON with title (<= 42 chars), loreInscription (1 vivid commemorative sentence <= 190 chars), " +
                "badgeTag (<= 10 uppercase chars), primaryColorHex (#RRGGBB), accentColorHex (#RRGGBB).";

            var textPayload = new JObject
            {
                ["model"] = textModel,
                ["store"] = false,
                ["input"] = lorePrompt,
                ["response_format"] = new JObject
                {
                    ["type"] = "text",
                    ["mime_type"] = "application/json",
                    ["schema"] = new JObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JObject
                        {
                            ["title"] = new JObject { ["type"] = "string" },
                            ["loreInscription"] = new JObject { ["type"] = "string" },
                            ["badgeTag"] = new JObject { ["type"] = "string" },
                            ["primaryColorHex"] = new JObject { ["type"] = "string" },
                            ["accentColorHex"] = new JObject { ["type"] = "string" },
                        },
                        ["required"] = new JArray("title", "loreInscription", "badgeTag", "primaryColorHex", "accentColorHex"),
                    },
                },
            };

            var textResp = PostInteractionJson(apiKey, textPayload);
            string? jsonText = ExtractInteractionText(textResp);
            if (!string.IsNullOrWhiteSpace(jsonText))
            {
                try
                {
                    var parsed = JObject.Parse(jsonText!);
                    response.Title = parsed["title"]?.ToString();
                    response.LoreInscription = parsed["loreInscription"]?.ToString();
                    response.BadgeTag = parsed["badgeTag"]?.ToString();
                    response.PrimaryColorHex = parsed["primaryColorHex"]?.ToString();
                    response.AccentColorHex = parsed["accentColorHex"]?.ToString();
                }
                catch
                {
                    // Proceed to image or procedural fallback if text JSON was unexpected
                }
            }

            // 2. Custom PNG Artwork via gemini-nano-banana-3
            string imageModel = Environment.GetEnvironmentVariable("YARG_GEMINI_IMAGE_MODEL") ?? DefaultImageModel;
            string aspectRatio = itemType switch
            {
                ForgedItemTypes.Badge => "1:1",
                ForgedItemTypes.GuitarFinish => "16:9",
                _ => "9:16",
            };
            string artSubject = itemType switch
            {
                ForgedItemTypes.Badge => "cloisonne enamel stage pin badge emblem, dark navy metallic bezel, crisp vector-clean geometry, no text",
                ForgedItemTypes.GuitarFinish => "custom shop electric guitar figured wood & anodized Stage Noir body finish close-up studio hero card, no text",
                _ => "seamless vertical rhythm-game fretboard highway deck texture, dark Stage Noir carbon navy base with subtle glowing side rails and harmonic inlay pattern, top-down orthographic, no text",
            };
            string paletteCue = !string.IsNullOrWhiteSpace(response.PrimaryColorHex)
                ? $"Primary accent {response.PrimaryColorHex}, secondary highlight {response.AccentColorHex}."
                : "Stage Noir deep navy #090E1A with cyan #00D3FF and gold #FACC15 accents.";

            var imgPayload = new JObject
            {
                ["model"] = imageModel,
                ["store"] = false,
                ["input"] = $"{artSubject}. Inspired by {setlistDesc} at {provenance.VenueName}. {paletteCue}",
                ["response_modalities"] = new JArray("image"),
                ["response_format"] = new JObject
                {
                    ["type"] = "image",
                    ["mime_type"] = "image/png",
                    ["aspect_ratio"] = aspectRatio,
                    ["image_size"] = "1K",
                },
            };

            var imgResp = PostInteractionJson(apiKey, imgPayload);
            response.ImagePngBytes = ExtractInteractionImageBytes(imgResp);

            return response;
        }

        private static JObject? PostInteractionJson(string apiKey, JObject payload)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, InteractionsEndpoint);
            req.Headers.Add("x-goog-api-key", apiKey);
            req.Content = new StringContent(payload.ToString(Formatting.None), Encoding.UTF8, "application/json");

            using var resp = SharedClient.SendAsync(req).GetAwaiter().GetResult();
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }

            string body = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            return string.IsNullOrWhiteSpace(body) ? null : JObject.Parse(body);
        }

        private static string? ExtractInteractionText(JObject? root)
        {
            var steps = root?["steps"] as JArray;
            if (steps == null)
            {
                return null;
            }

            var sb = new StringBuilder();
            foreach (var step in steps)
            {
                if (!string.Equals(step?["type"]?.ToString(), "model_output", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var contentArr = step?["content"] as JArray;
                if (contentArr == null) continue;
                foreach (var item in contentArr)
                {
                    if (string.Equals(item?["type"]?.ToString(), "text", StringComparison.OrdinalIgnoreCase))
                    {
                        string? t = item?["text"]?.ToString();
                        if (!string.IsNullOrEmpty(t)) sb.Append(t);
                    }
                }
            }

            return sb.Length > 0 ? sb.ToString() : null;
        }

        private static byte[]? ExtractInteractionImageBytes(JObject? root)
        {
            var steps = root?["steps"] as JArray;
            if (steps == null)
            {
                return null;
            }

            foreach (var step in steps)
            {
                if (!string.Equals(step?["type"]?.ToString(), "model_output", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var contentArr = step?["content"] as JArray;
                if (contentArr == null) continue;
                foreach (var item in contentArr)
                {
                    if (string.Equals(item?["type"]?.ToString(), "image", StringComparison.OrdinalIgnoreCase))
                    {
                        string? b64 = item?["data"]?.ToString();
                        if (!string.IsNullOrWhiteSpace(b64))
                        {
                            try
                            {
                                return Convert.FromBase64String(b64!);
                            }
                            catch
                            {
                                return null;
                            }
                        }
                    }
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Self-contained, pure C# lossless RGBA32 PNG encoder &amp; deterministic Stage Noir procedural texture synthesizer.
    /// Zero Unity or platform-specific GDI+ dependencies so it executes identically in Unity and headless .NET tests.
    /// </summary>
    public static class ProceduralForgePngWriter
    {
        private static readonly uint[] CrcTable = BuildCrc32Table();

        public static byte[] RenderItemPng(
            string itemType,
            string primaryHex,
            string accentHex,
            byte[] seed)
        {
            ParseHexRgb(primaryHex, 0, 211, 255, out byte pr, out byte pg, out byte pb);
            ParseHexRgb(accentHex, 250, 204, 21, out byte ar, out byte ag, out byte ab);

            string norm = ForgedItemTypes.Normalize(itemType);
            if (norm == ForgedItemTypes.Badge)
            {
                const int size = 192;
                byte[] rgba = RenderBadgePixels(size, pr, pg, pb, ar, ag, ab, seed);
                return EncodeRgbaPng(size, size, rgba);
            }

            if (norm == ForgedItemTypes.GuitarFinish)
            {
                const int w = 256;
                const int h = 144;
                byte[] rgba = RenderGuitarFinishPixels(w, h, pr, pg, pb, ar, ag, ab, seed);
                return EncodeRgbaPng(w, h, rgba);
            }

            const int hwW = 192;
            const int hwH = 384;
            byte[] hwRgba = RenderHighwayPixels(hwW, hwH, pr, pg, pb, ar, ag, ab, seed);
            return EncodeRgbaPng(hwW, hwH, hwRgba);
        }

        private static byte[] RenderHighwayPixels(
            int width,
            int height,
            byte pr, byte pg, byte pb,
            byte ar, byte ag, byte ab,
            byte[] seed)
        {
            byte[] buf = new byte[width * height * 4];
            int waveFreq = 2 + (seed[10] % 4);
            int chevronPeriod = 32 << (seed[11] % 2); // 32 or 64 divides 384 cleanly -> 100% seamless vertical tile!
            float phase = (seed[12] / 255f) * (float) (Math.PI * 2.0);

            for (int y = 0; y < height; y++)
            {
                double v = (double) y / height;
                double wave = Math.Sin(v * Math.PI * 2.0 * waveFreq + phase);

                for (int x = 0; x < width; x++)
                {
                    float u = x / (float) (width - 1);
                    float centerDist = Math.Abs(u - 0.5f) * 2f; // 0 at center, 1 at edge

                    // Base Stage Noir carbon navy (#080D18 -> #121B2E)
                    int weave = ((x >> 2) ^ (y >> 2)) & 1;
                    float r = 9f + weave * 4f + (1f - centerDist) * 7f;
                    float g = 14f + weave * 6f + (1f - centerDist) * 11f;
                    float b = 26f + weave * 9f + (1f - centerDist) * 18f;

                    // 5 Fret Lane Subtle Divider Guides
                    for (int lane = 1; lane <= 4; lane++)
                    {
                        float laneU = lane * 0.2f;
                        float dLane = Math.Abs(u - laneU);
                        if (dLane < 0.008f)
                        {
                            float t = 1f - (dLane / 0.008f);
                            r = Lerp(r, pr, t * 0.28f);
                            g = Lerp(g, pg, t * 0.28f);
                            b = Lerp(b, pb, t * 0.28f);
                        }
                    }

                    // SeamlessGig-Seeded Harmonic Chevron Inlay down the deck
                    int chevY = (y + (int) Math.Round(centerDist * chevronPeriod * 0.45f)) % chevronPeriod;
                    if (chevY < 4)
                    {
                        float inlayStrength = (1f - chevY / 4f) * (0.22f + 0.12f * (float) (0.5 + 0.5 * wave));
                        r = Lerp(r, ar, inlayStrength);
                        g = Lerp(g, ag, inlayStrength);
                        b = Lerp(b, ab, inlayStrength);
                    }

                    // Glowing Anodized Side Rails
                    if (centerDist > 0.88f)
                    {
                        float railT = Math.Clamp((centerDist - 0.88f) / 0.12f, 0f, 1f);
                        r = Lerp(r, pr, railT * 0.85f);
                        g = Lerp(g, pg, railT * 0.85f);
                        b = Lerp(b, pb, railT * 0.85f);
                    }
                    else if (centerDist > 0.83f)
                    {
                        float innerRail = 1f - Math.Abs(centerDist - 0.855f) / 0.025f;
                        r = Lerp(r, ar, Math.Clamp(innerRail, 0f, 1f) * 0.55f);
                        g = Lerp(g, ag, Math.Clamp(innerRail, 0f, 1f) * 0.55f);
                        b = Lerp(b, ab, Math.Clamp(innerRail, 0f, 1f) * 0.55f);
                    }

                    int idx = (y * width + x) * 4;
                    buf[idx] = ClampByte(r);
                    buf[idx + 1] = ClampByte(g);
                    buf[idx + 2] = ClampByte(b);
                    buf[idx + 3] = 255;
                }
            }

            return buf;
        }

        private static byte[] RenderBadgePixels(
            int size,
            byte pr, byte pg, byte pb,
            byte ar, byte ag, byte ab,
            byte[] seed)
        {
            byte[] buf = new byte[size * size * 4];
            float half = (size - 1) * 0.5f;
            int rays = 6 + (seed[13] % 7) * 2;
            double rotOffset = (seed[14] / 255.0) * Math.PI;

            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dist = (float) Math.Sqrt(dx * dx + dy * dy);
                    int idx = (y * size + x) * 4;

                    if (dist > 0.96f)
                    {
                        buf[idx] = 0;
                        buf[idx + 1] = 0;
                        buf[idx + 2] = 0;
                        buf[idx + 3] = 0;
                        continue;
                    }

                    float edgeAlpha = dist > 0.92f ? Math.Clamp((0.96f - dist) / 0.04f, 0f, 1f) : 1f;
                    double angle = Math.Atan2(dy, dx) + rotOffset;
                    float facet = (float) (0.5 + 0.5 * Math.Cos(angle * rays));

                    // Dark Stage Noir cloisonne enamel well
                    float r = 11f + (1f - dist) * 18f;
                    float g = 17f + (1f - dist) * 24f;
                    float b = 32f + (1f - dist) * 38f;

                    // Outer metallic Accent bezel
                    if (dist >= 0.80f)
                    {
                        float bezelShade = 0.72f + 0.28f * facet;
                        r = ar * bezelShade;
                        g = ag * bezelShade;
                        b = ab * bezelShade;
                    }
                    else if (dist >= 0.74f)
                    {
                        r = pr * 0.85f;
                        g = pg * 0.85f;
                        b = pb * 0.85f;
                    }
                    else
                    {
                        // Inner starburst + diamond crest
                        float diamond = Math.Abs(dx) + Math.Abs(dy);
                        if (diamond < 0.44f)
                        {
                            float coreT = 1f - (diamond / 0.44f);
                            r = Lerp(pr, ar, coreT * 0.75f);
                            g = Lerp(pg, ag, coreT * 0.75f);
                            b = Lerp(pb, ab, coreT * 0.75f);
                        }
                        else
                        {
                            float rayGlow = facet * (1f - dist / 0.74f) * 0.48f;
                            r = Lerp(r, pr, rayGlow);
                            g = Lerp(g, pg, rayGlow);
                            b = Lerp(b, pb, rayGlow);
                        }
                    }

                    buf[idx] = ClampByte(r);
                    buf[idx + 1] = ClampByte(g);
                    buf[idx + 2] = ClampByte(b);
                    buf[idx + 3] = ClampByte(edgeAlpha * 255f);
                }
            }

            return buf;
        }

        private static byte[] RenderGuitarFinishPixels(
            int width,
            int height,
            byte pr, byte pg, byte pb,
            byte ar, byte ag, byte ab,
            byte[] seed)
        {
            byte[] buf = new byte[width * height * 4];
            float flameFreq = 18f + (seed[15] % 14);
            float slant = ((seed[16] % 21) - 10) * 0.03f;

            for (int y = 0; y < height; y++)
            {
                float ny = (y / (float) (height - 1)) * 2f - 1f;
                for (int x = 0; x < width; x++)
                {
                    float nx = (x / (float) (width - 1)) * 2f - 1f;
                    float radial = (float) Math.Sqrt(nx * nx * 0.72f + ny * ny * 1.15f);

                    // Figured flame-maple wave
                    float flame = (float) (0.5 + 0.5 * Math.Sin((nx + ny * slant) * flameFreq + Math.Sin(ny * 6.0) * 1.2));
                    float centerBurst = Math.Clamp(1f - radial * 0.85f, 0f, 1f);

                    float r = Lerp(10f, pr, Math.Clamp(centerBurst * 1.15f, 0f, 1f));
                    float g = Lerp(15f, pg, Math.Clamp(centerBurst * 1.15f, 0f, 1f));
                    float b = Lerp(28f, pb, Math.Clamp(centerBurst * 1.15f, 0f, 1f));

                    // Warm center sunburst highlight + figured grain stripes
                    float accentMix = centerBurst * centerBurst * 0.68f + flame * centerBurst * 0.22f;
                    r = Lerp(r, ar, Math.Clamp(accentMix, 0f, 1f));
                    g = Lerp(g, ag, Math.Clamp(accentMix, 0f, 1f));
                    b = Lerp(b, ab, Math.Clamp(accentMix, 0f, 1f));

                    // Subtle horizontal guitar string sheen lines across center
                    for (int s = -2; s <= 3; s++)
                    {
                        float stringY = (s - 0.5f) * 0.14f;
                        if (Math.Abs(ny - stringY) < 0.012f)
                        {
                            r = Lerp(r, 240f, 0.35f);
                            g = Lerp(g, 245f, 0.35f);
                            b = Lerp(b, 255f, 0.35f);
                        }
                    }

                    int idx = (y * width + x) * 4;
                    buf[idx] = ClampByte(r);
                    buf[idx + 1] = ClampByte(g);
                    buf[idx + 2] = ClampByte(b);
                    buf[idx + 3] = 255;
                }
            }

            return buf;
        }

        public static byte[] EncodeRgbaPng(int width, int height, byte[] rgbaPixels)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width));
            }

            if (rgbaPixels == null || rgbaPixels.Length < width * height * 4)
            {
                throw new ArgumentException("RGBA buffer is smaller than width * height * 4.", nameof(rgbaPixels));
            }

            // Prepare scanlines with PNG filter byte 0 (None) at start of each row
            int stride = width * 4;
            byte[] rawScanlines = new byte[height * (stride + 1)];
            int srcOffset = 0;
            int dstOffset = 0;
            for (int y = 0; y < height; y++)
            {
                rawScanlines[dstOffset++] = 0; // Filter type 0
                Buffer.BlockCopy(rgbaPixels, srcOffset, rawScanlines, dstOffset, stride);
                srcOffset += stride;
                dstOffset += stride;
            }

            byte[] zlibData = CompressZlib(rawScanlines);

            using var png = new MemoryStream(zlibData.Length + 64);
            png.Write(AiForgeService.PngSignature, 0, AiForgeService.PngSignature.Length);

            // IHDR (13 bytes): Width(4), Height(4), BitDepth(8), ColorType(6=RGBA), Comp(0), Filter(0), Interlace(0)
            byte[] ihdr = new byte[13];
            WriteBigEndianUInt32(ihdr, 0, (uint) width);
            WriteBigEndianUInt32(ihdr, 4, (uint) height);
            ihdr[8] = 8;
            ihdr[9] = 6;
            ihdr[10] = 0;
            ihdr[11] = 0;
            ihdr[12] = 0;
            WriteChunk(png, "IHDR", ihdr);
            WriteChunk(png, "IDAT", zlibData);
            WriteChunk(png, "IEND", Array.Empty<byte>());

            return png.ToArray();
        }

        private static byte[] CompressZlib(byte[] raw)
        {
            using var ms = new MemoryStream();
            // Standard zlib header (CMF = 0x78, FLG = 0x01 -> 32K window, fastest/default deflate, valid header checksum)
            ms.WriteByte(0x78);
            ms.WriteByte(0x01);

            using (var deflate = new DeflateStream(ms, CompressionLevel.Fastest, leaveOpen: true))
            {
                deflate.Write(raw, 0, raw.Length);
            }

            uint adler = ComputeAdler32(raw);
            byte[] adlerBytes = new byte[4];
            WriteBigEndianUInt32(adlerBytes, 0, adler);
            ms.Write(adlerBytes, 0, 4);
            return ms.ToArray();
        }

        private static void WriteChunk(Stream output, string asciiType, byte[] data)
        {
            byte[] lenBytes = new byte[4];
            WriteBigEndianUInt32(lenBytes, 0, (uint) data.Length);
            output.Write(lenBytes, 0, 4);

            byte[] typeBytes = Encoding.ASCII.GetBytes(asciiType);
            output.Write(typeBytes, 0, 4);
            if (data.Length > 0)
            {
                output.Write(data, 0, data.Length);
            }

            uint crc = 0xFFFFFFFFu;
            crc = UpdateCrc32(crc, typeBytes, 0, 4);
            if (data.Length > 0)
            {
                crc = UpdateCrc32(crc, data, 0, data.Length);
            }
            crc ^= 0xFFFFFFFFu;

            byte[] crcBytes = new byte[4];
            WriteBigEndianUInt32(crcBytes, 0, crc);
            output.Write(crcBytes, 0, 4);
        }

        private static void WriteBigEndianUInt32(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte) ((value >> 24) & 0xFF);
            buffer[offset + 1] = (byte) ((value >> 16) & 0xFF);
            buffer[offset + 2] = (byte) ((value >> 8) & 0xFF);
            buffer[offset + 3] = (byte) (value & 0xFF);
        }

        private static uint ComputeAdler32(byte[] data)
        {
            const uint mod = 65521;
            uint a = 1;
            uint b = 0;
            for (int i = 0; i < data.Length; i++)
            {
                a = (a + data[i]) % mod;
                b = (b + a) % mod;
            }
            return (b << 16) | a;
        }

        private static uint[] BuildCrc32Table()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
                }
                table[n] = c;
            }
            return table;
        }

        private static uint UpdateCrc32(uint crc, byte[] buf, int offset, int length)
        {
            uint c = crc;
            for (int i = 0; i < length; i++)
            {
                c = CrcTable[(c ^ buf[offset + i]) & 0xFF] ^ (c >> 8);
            }
            return c;
        }

        private static void ParseHexRgb(string? hex, byte fbR, byte fbG, byte fbB, out byte r, out byte g, out byte b)
        {
            r = fbR;
            g = fbG;
            b = fbB;
            if (hex == null || string.IsNullOrWhiteSpace(hex))
            {
                return;
            }

            string clean = hex.Trim().TrimStart('#');
            if (clean.Length == 6 &&
                byte.TryParse(clean.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte pr) &&
                byte.TryParse(clean.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte pg) &&
                byte.TryParse(clean.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte pb))
            {
                r = pr;
                g = pg;
                b = pb;
            }
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static byte ClampByte(float v)
        {
            int rounded = (int) Math.Round(v);
            if (rounded < 0) return 0;
            if (rounded > 255) return 255;
            return (byte) rounded;
        }
    }
}
