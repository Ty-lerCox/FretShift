#nullable enable
using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using SQLite;

namespace YARG.Tour
{
    [JsonConverter(typeof(StringEnumConverter))]
    public enum GigSlotKind
    {
        DynamicRule,
        BlindAudition,
        PlayerChoice,
        RequiredSong,
    }

    [JsonConverter(typeof(StringEnumConverter))]
    public enum GigModifierKind
    {
        None,
        RowdyCrowd,      // 1.5x fail-meter miss/overhit drain (+30% bonus)
        LabelScout,      // Must meet target average stars across the set
        NoSafetyNet,     // Disables No Fail for this gig (+40% bonus)
        AccuracyGate,    // Must meet target average note accuracy across the set
        BlindBonus,      // +50% payout for sight-reading 0-play songs
    }

    public sealed class GigSlotRule
    {
        public GigSlotKind Kind { get; set; } = GigSlotKind.DynamicRule;
        public string Label { get; set; } = "Dynamic Pick";
        public string? RequiredTitle { get; set; }
        public string? RequiredArtist { get; set; }
        public string? RequiredSourceHint { get; set; }
        public List<string>? PreferredGenres { get; set; }
        public int? YearMin { get; set; }
        public int? YearMax { get; set; }
        public int? MinDifficulty { get; set; }
        public int? MaxDifficulty { get; set; }
        public bool PreferRealGuitar { get; set; }
        public bool PreferOfficialSetlist { get; set; }
    }

    public sealed class TourCampaignSummary
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string BandFormat { get; set; } = "Full Band";
        public bool IsWager { get; set; }
        public int GigCount { get; set; }
        public int MinEra { get; set; } = 1;
        public int MaxEra { get; set; } = 4;
    }

    public sealed class TourGigDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string CampaignId { get; set; } = "rb1_world_tour";
        public string CampaignName { get; set; } = "Rock Band 1 — World Tour";
        public string BandFormat { get; set; } = "Full Band";
        public string VenueId { get; set; } = string.Empty;
        public string VenueName { get; set; } = string.Empty;
        public int RequiredEra { get; set; } = 1;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsHeadliner { get; set; }
        public bool IsWager { get; set; }
        public long WagerBuyIn { get; set; }
        public long BonusCash { get; set; }
        public long BonusFans { get; set; }
        public int ForgeTokenReward { get; set; }
        public float MinAverageStars { get; set; }
        public float MinAveragePercent { get; set; }
        public List<GigModifierKind> Modifiers { get; set; } = new();
        public List<GigSlotRule> Slots { get; set; } = new();
    }

    public sealed class TourCatalogFile
    {
        public int Version { get; set; } = 1;
        public List<TourGigDefinition> Gigs { get; set; } = new();
    }

    /// <summary>
    /// Pure C# lightweight song metadata snapshot for deterministic dynamic gig slot matching.
    /// </summary>
    public sealed class TourSongCandidate
    {
        public string SongHash { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public string Genre { get; set; } = string.Empty;
        public int Year { get; set; }
        public string Source { get; set; } = string.Empty;
        public int BandDifficulty { get; set; } = -1;
        public bool HasRealGuitar { get; set; }
        public int PlayCount { get; set; }
        public bool IsOfficialSetlist { get; set; }
    }

    public sealed class RolledGigSlot
    {
        public int SlotIndex { get; set; }
        public GigSlotRule Rule { get; set; } = new();
        public TourSongCandidate? AssignedSong { get; set; }
        public bool MatchedAllPreferences { get; set; }
        public bool UsedFallback { get; set; }
        public bool IsMissingRequiredSong { get; set; }
        public bool InstalledButUnplayableForBand { get; set; }
        public string? InstalledUnplayableLabel { get; set; }
        public bool IsSubstituted { get; set; }
    }

    public sealed class TourGigReadiness
    {
        public int TotalSlots { get; set; }
        public int RequiredSlots { get; set; }
        public int InstalledPlayable { get; set; }
        public int InstalledWrongInstrument { get; set; }
        public int MissingRequired { get; set; }

        public bool IsFullyReady => MissingRequired == 0 && InstalledWrongInstrument == 0;
    }

    public sealed class TourGigSongOutcome
    {
        public string SongHash { get; set; } = string.Empty;
        public string SongName { get; set; } = string.Empty;
        public int BandStars { get; set; }
        public float AverageHumanPercent { get; set; }
        public bool Failed { get; set; }
    }

    public sealed class TourGigCompletionResult
    {
        public string GigId { get; set; } = string.Empty;
        public string GigName { get; set; } = string.Empty;
        public string VenueName { get; set; } = string.Empty;
        public string BandName { get; set; } = string.Empty;
        public bool Passed { get; set; }
        public bool IsWager { get; set; }
        public long WagerBuyIn { get; set; }
        public string FailureReason { get; set; } = string.Empty;
        public int SongsCompleted { get; set; }
        public float AverageStars { get; set; }
        public float AveragePercent { get; set; }
        public long BonusCashAwardedPerAccount { get; set; }
        public long BonusFansAwarded { get; set; }
        public int ForgeTokensAwarded { get; set; }
        public bool EraUpgraded { get; set; }
        public int NewEra { get; set; }
        public string NewEraName { get; set; } = string.Empty;
        public string NewTransportName { get; set; } = string.Empty;
    }

    /// <summary>
    /// Persistent history of completed (or failed wager) Tour Gigs for a Band inside <c>accounts.db</c>.
    /// </summary>
    [Table("BandGigCompletions")]
    public sealed class BandGigCompletionRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public Guid BandId { get; set; }

        [Indexed]
        public string GigId { get; set; } = string.Empty;

        public string VenueId { get; set; } = string.Empty;

        public int EraNumber { get; set; }

        public string GigName { get; set; } = string.Empty;

        public bool IsWager { get; set; }

        public long WagerBuyIn { get; set; }

        public bool Passed { get; set; }

        public int SongsCompleted { get; set; }

        public float AverageStars { get; set; }

        public float AveragePercent { get; set; }

        public long BonusCashPaid { get; set; }

        public long BonusFansPaid { get; set; }

        public int ForgeTokensAwarded { get; set; }

        public DateTime CompletedAt { get; set; }
    }
}
