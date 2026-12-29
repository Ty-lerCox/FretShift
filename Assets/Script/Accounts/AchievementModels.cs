#nullable enable
using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using YARG.Core;

namespace YARG.Accounts
{
    [JsonConverter(typeof(StringEnumConverter))]
    public enum AchievementRuleType
    {
        SongsCompleted,
        UniqueSongsCompleted,
        TotalStars,
        GoldStarSongs,
        FiveStarSongs,
        FcSongs,
        SingleRunPerformance,
        NoteStreak,
        BandScore,
        StarPowerActivations,
        TimeInStarPower,
        FullBandFc,
        UnisonMaster,
        BandRevive,
        CoreFourInstruments,
        DistinctInstrumentFamilies,
        DualWield,
        DifficultyLadder,
        SetlistLength,
        LifetimeCurrency,
        UnlocksOwned,
    }

    public sealed class AchievementDefinition
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Category { get; set; } = "General";
        public long RewardCurrency { get; set; }
        public AchievementRuleType RuleType { get; set; }
        public long TargetValue { get; set; } = 1;

        // Optional filters for SingleRunPerformance / instrument-specific rules
        public string? InstrumentFilter { get; set; }
        public string? MinDifficulty { get; set; }
        public int MinBandSize { get; set; }
        public int MinStars { get; set; }
        public float MinPercent { get; set; }
        public bool RequireFc { get; set; }

        // Optional item/badge drop automatically granted into AccountUnlocks on unlock
        public string? RewardUnlockCategory { get; set; }
        public string? RewardUnlockItemId { get; set; }
        public string? RewardUnlockName { get; set; }
        public string? RewardBadgeTag { get; set; }
        public string? RewardBadgeColor { get; set; }
        public string? RewardBadgeIcon { get; set; }

        // Optional mastery track override (Guitar, Bass, Drums, Vocals, Keys, RealGuitar, Band, MultiInstrument, etc.)
        public string? MasteryTrack { get; set; }
    }

    public sealed class AccountBadgeInfo
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public string ColorHex { get; set; } = "#FACC15";
        public string SourceAchievementId { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? IconPath { get; set; }
    }

    public sealed class AchievementTrackSummary
    {
        public string TrackId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public int UnlockedCount { get; set; }
        public int TotalCount { get; set; }
        public int Percent => TotalCount <= 0 ? 0 : (int) Math.Round(100.0 * UnlockedCount / TotalCount);
    }

    public sealed class AchievementCatalogFile
    {
        public int Version { get; set; } = 1;
        public List<AchievementDefinition> Achievements { get; set; } = new();
    }

    /// <summary>
    /// Snapshot of one human instrument seat in a completed song.
    /// </summary>
    public sealed class AccountRunSeatSummary
    {
        public Guid AccountId { get; set; }
        public Guid ProfileId { get; set; }
        public string ProfileName { get; set; } = string.Empty;
        public Instrument Instrument { get; set; }
        public GameMode GameMode { get; set; }
        public Difficulty Difficulty { get; set; }
        public int Score { get; set; }
        public int Stars { get; set; } // 0..6 (6 = Gold Stars)
        public float Percent { get; set; }
        public int MaxCombo { get; set; }
        public bool IsFc { get; set; }
        public int StarPowerActivations { get; set; }
        public double TimeInStarPower { get; set; }
        public int StarPowerRevives { get; set; }
        public bool IsScoreValid { get; set; }
    }

    /// <summary>
    /// Complete context of a finished song passed into <see cref="AccountContainer.RecordSongCompletion"/>.
    /// </summary>
    public sealed class AccountSongRunContext
    {
        public Guid RunId { get; set; } = Guid.NewGuid();
        public string SongHash { get; set; } = string.Empty;
        public string SongName { get; set; } = string.Empty;
        public float SongSpeed { get; set; } = 1f;
        public int BandScore { get; set; }
        public int BandStars { get; set; } // 0..6
        public int HumanBandSize { get; set; }
        public bool AllHumansFc { get; set; }
        public int BandRevives { get; set; }
        public int TotalUnisonPhrases { get; set; }
        public int UnisonPhrasesHit { get; set; }
        public int SetlistSongsCompleted { get; set; }
        public List<AccountRunSeatSummary> Seats { get; set; } = new();
    }

    public sealed class AchievementProgress
    {
        public AchievementDefinition Definition { get; set; } = new();
        public bool Unlocked { get; set; }
        public DateTime? UnlockedAt { get; set; }
        public long CurrentValue { get; set; }
        public long TargetValue { get; set; }
    }

    public sealed class AccountRunRewards
    {
        public Guid AccountId { get; set; }
        public string AccountName { get; set; } = string.Empty;
        public long SongCurrencyEarned { get; set; }
        public long AchievementCurrencyEarned { get; set; }
        public long TotalCurrencyEarned => SongCurrencyEarned + AchievementCurrencyEarned;
        public long NewBalance { get; set; }
        public List<AchievementDefinition> NewlyUnlocked { get; set; } = new();
        public List<string> NewlyGrantedUnlockIds { get; set; } = new();
        public string? AutoEquippedBadgeId { get; set; }
    }
}
