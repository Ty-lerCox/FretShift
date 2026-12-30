#nullable enable
using System;
using SQLite;

namespace YARG.Accounts
{
    /// <summary>
    /// Represents a human player account independent of any individual instrument profile/controller rig.
    /// Owns currency, career/tour fans, achievements, and unlocked items across all linked instruments.
    /// </summary>
    [Table("PlayerAccounts")]
    public sealed class PlayerAccountRecord
    {
        [PrimaryKey]
        public Guid Id { get; set; }

        public string DisplayName { get; set; } = string.Empty;

        public long CurrencyBalance { get; set; }

        public long LifetimeCurrencyEarned { get; set; }

        public long TotalFans { get; set; }

        public string EquippedBadgeId { get; set; } = string.Empty;

        public int ForgeTokens { get; set; }

        public int VocalRangeMinMidi { get; set; } = VocalAutoFitCalculator.DEFAULT_MIN_MIDI;

        public int VocalRangeMaxMidi { get; set; } = VocalAutoFitCalculator.DEFAULT_MAX_MIDI;

        public string EquippedForgedHighwayId { get; set; } = string.Empty;

        public string EquippedForgedBadgeId { get; set; } = string.Empty;

        public string EquippedForgedPerkId { get; set; } = string.Empty;

        // Unified Instruments & Players (strictly additive human identity, feel & cosmetic loadout)
        public string ScorePlayerId { get; set; } = string.Empty;

        public bool LeftyFlip { get; set; }

        public float DefaultNoteSpeed { get; set; } = 6f;

        public float DefaultHighwayLength { get; set; } = 1f;

        public string HighwayPresetId { get; set; } = string.Empty;

        public string ColorProfileId { get; set; } = string.Empty;

        public string CameraPresetId { get; set; } = string.Empty;

        public string EnginePresetId { get; set; } = string.Empty;

        public string ThemePresetId { get; set; } = string.Empty;

        public string RockMeterPresetId { get; set; } = string.Empty;

        public string CustomCharacter { get; set; } = string.Empty;

        public string CustomInstrumentsJson { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public DateTime LastPlayedAt { get; set; }
    }

    /// <summary>
    /// Maps an instrument rig (<see cref="YARG.Core.Game.YargProfile.Id"/>) to its default owner
    /// <see cref="PlayerAccountRecord"/>. Multiple instrument profiles can link to one account.
    /// </summary>
    [Table("AccountProfileLinks")]
    public sealed class AccountProfileLinkRecord
    {
        [PrimaryKey]
        public Guid ProfileId { get; set; }

        [Indexed]
        public Guid AccountId { get; set; }

        public DateTime LinkedAt { get; set; }
    }

    /// <summary>
    /// Append-only audit trail of every currency credit or spend on an account.
    /// </summary>
    [Table("CurrencyLedger")]
    public sealed class CurrencyLedgerRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public Guid AccountId { get; set; }

        public long Delta { get; set; }

        public long BalanceAfter { get; set; }

        public string Source { get; set; } = string.Empty;

        public string ReferenceId { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public DateTime Timestamp { get; set; }
    }

    /// <summary>
    /// Records one completed instrument performance credited to an account.
    /// Dual-wielding seats in the same song share <see cref="RunId"/> so total songs completed
    /// is never double-counted while preserving per-instrument history.
    /// </summary>
    [Table("AccountSongCompletions")]
    public sealed class AccountSongCompletionRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public Guid AccountId { get; set; }

        [Indexed]
        public Guid RunId { get; set; }

        [Indexed]
        public string SongHash { get; set; } = string.Empty;

        public string SongName { get; set; } = string.Empty;

        public int Instrument { get; set; }

        public int GameMode { get; set; }

        public int Difficulty { get; set; }

        public int Score { get; set; }

        public int BandScore { get; set; }

        /// <summary>0..6 where 6 represents Gold Stars.</summary>
        public int Stars { get; set; }

        /// <summary>0..6 where 6 represents Gold Stars.</summary>
        public int BandStars { get; set; }

        public float Percent { get; set; }

        public int MaxCombo { get; set; }

        public bool IsFc { get; set; }

        public int HumanBandSize { get; set; }

        public bool DualWielding { get; set; }

        public int BandRevives { get; set; }

        public int SetlistSongsCompleted { get; set; }

        public DateTime CompletedAt { get; set; }
    }

    /// <summary>
    /// Records an unlocked achievement for an account. Enforced unique on (AccountId, AchievementId).
    /// </summary>
    [Table("AccountAchievements")]
    public sealed class AccountAchievementRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public Guid AccountId { get; set; }

        [Indexed]
        public string AchievementId { get; set; } = string.Empty;

        public long RewardCurrency { get; set; }

        public DateTime UnlockedAt { get; set; }
    }

    /// <summary>
    /// Records an unlocked shop/tour item owned by an account (venues, instruments, characters, themes, badges).
    /// </summary>
    [Table("AccountUnlocks")]
    public sealed class AccountUnlockRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public Guid AccountId { get; set; }

        public string Category { get; set; } = string.Empty;

        public string ItemId { get; set; } = string.Empty;

        public long CostPaid { get; set; }

        public DateTime UnlockedAt { get; set; }
    }

    /// <summary>
    /// Computed cross-instrument progression snapshot for one <see cref="PlayerAccountRecord"/>.
    /// </summary>
    public sealed class AccountAggregateStats
    {
        public Guid AccountId { get; set; }
        public long CurrencyBalance { get; set; }
        public long LifetimeCurrencyEarned { get; set; }
        public long TotalFans { get; set; }
        public long PersonalArenaXp { get; set; }
        public long PersonalSessionProXp { get; set; }

        public int TotalSongsCompleted { get; set; }
        public int UniqueSongsCompleted { get; set; }
        public int TotalBestStars { get; set; }
        public int TotalGoldStarSongs { get; set; }
        public int TotalFiveStarSongs { get; set; }
        public int TotalFcSongs { get; set; }

        public bool HasGuitar { get; set; }
        public bool HasBass { get; set; }
        public bool HasDrums { get; set; }
        public bool HasVocals { get; set; }
        public bool HasKeys { get; set; }
        public bool HasRealGuitar { get; set; }

        public int CoreFourCount =>
            (HasGuitar ? 1 : 0) + (HasBass ? 1 : 0) + (HasDrums ? 1 : 0) + (HasVocals ? 1 : 0);

        public int DistinctInstrumentFamiliesCount =>
            CoreFourCount + (HasKeys ? 1 : 0) + (HasRealGuitar ? 1 : 0);

        public bool HasFiveStarMedium { get; set; }
        public bool HasFiveStarHard { get; set; }
        public bool HasFiveStarExpert { get; set; }

        public int DifficultyLadderCount =>
            (HasFiveStarMedium ? 1 : 0) + (HasFiveStarHard ? 1 : 0) + (HasFiveStarExpert ? 1 : 0);

        public int MaxNoteStreak { get; set; }
        public int BestSongScore { get; set; }
        public int BestBandScore { get; set; }
        public int TotalRevives { get; set; }
        public int MaxSetlistLength { get; set; }
        public int UnlockedItemsCount { get; set; }
        public int UnlockedAchievementsCount { get; set; }
    }
}
