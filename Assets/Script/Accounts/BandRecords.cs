#nullable enable
using System;
using SQLite;

namespace YARG.Accounts
{
    public enum CareerTrackMode
    {
        Arena = 0,       // Plastic instruments / arcade showmanship
        SessionPro = 1,  // Real instruments / musical virtuosity
        Hybrid = 2,      // Mixed band (both plastic and real instruments in the same run)
    }

    /// <summary>
    /// Represents a persistent Band entity that owns Tour Era, Transport tier, Fans,
    /// and separate Arena (Plastic) vs. Session Pro (Real Instrument) progression tracks.
    /// Kept separate from <see cref="PlayerAccountRecord"/> so couch co-op players can join/drop out freely.
    /// </summary>
    [Table("Bands")]
    public sealed class BandRecord
    {
        [PrimaryKey]
        public Guid Id { get; set; }

        public string BandName { get; set; } = string.Empty;

        /// <summary>1 = Analog & Garage, 2 = Club & Indie Circuit, 3 = Arena & Festival Rock, 4 = Stadium & Future Legends.</summary>
        public int CurrentEra { get; set; } = 1;

        /// <summary>0 = Local Garage, 1 = Tour Van, 2 = Tour Bus, 3 = Private Jet.</summary>
        public int TransportTier { get; set; }

        public long TotalFans { get; set; }

        public long ArenaXp { get; set; }

        public long SessionProXp { get; set; }

        public int TotalSongsPlayed { get; set; }

        public int TotalGigsCompleted { get; set; }

        /// <summary>Committed active tour ID (empty when band is browsing between tours).</summary>
        public string ActiveTourId { get; set; } = string.Empty;

        /// <summary>Display name of the band's committed active tour.</summary>
        public string ActiveTourName { get; set; } = string.Empty;

        /// <summary>Serialized TourDefinition snapshot so dynamic cover-band/library tours survive app restarts.</summary>
        public string ActiveTourSnapshotJson { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public DateTime LastPlayedAt { get; set; }
    }

    /// <summary>
    /// Persistent history of fully completed Tours for a Band inside <c>accounts.db</c>.
    /// Permanently unlocks tour-gated Gear Shop items for this band.
    /// </summary>
    [Table("BandCompletedTours")]
    public sealed class BandCompletedTourRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public Guid BandId { get; set; }

        [Indexed]
        public string TourId { get; set; } = string.Empty;

        public string TourName { get; set; } = string.Empty;

        public string TourCategory { get; set; } = string.Empty;

        public int GigsCompleted { get; set; }

        public int TotalGigs { get; set; }

        public DateTime CompletedAt { get; set; }

        public int TimesCompleted { get; set; } = 1;
    }

    /// <summary>
    /// Personal Account-level Tour Completion &amp; Shop Tag credit earned locally (including when playing
    /// as a Guest in an Online Co-Op Band Tour) without ever polluting local Bands with foreign rows.
    /// </summary>
    [Table("AccountTourUnlocks")]
    public sealed class AccountTourUnlockRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public Guid AccountId { get; set; }

        [Indexed]
        public string TourId { get; set; } = string.Empty;

        public string TourName { get; set; } = string.Empty;

        public string ShopTag { get; set; } = string.Empty;

        public DateTime UnlockedAt { get; set; }
    }

    /// <summary>
    /// Many-to-many roster link between a <see cref="BandRecord"/> and a <see cref="PlayerAccountRecord"/>.
    /// </summary>
    [Table("BandMembers")]
    public sealed class BandMemberRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public Guid BandId { get; set; }

        [Indexed]
        public Guid AccountId { get; set; }

        public string RoleLabel { get; set; } = string.Empty;

        public DateTime JoinedAt { get; set; }
    }

    /// <summary>
    /// History of songs completed under a Band (Quickplay or Tour Gig), tracking Fans and Split Career XP earned.
    /// </summary>
    [Table("BandSongRuns")]
    public sealed class BandSongRunRecord
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }

        [Indexed]
        public Guid BandId { get; set; }

        [Indexed]
        public Guid RunId { get; set; }

        public string GigId { get; set; } = string.Empty;

        public string SongHash { get; set; } = string.Empty;

        public string SongName { get; set; } = string.Empty;

        public int TrackMode { get; set; }

        public int HumanBandSize { get; set; }

        public int BandScore { get; set; }

        public int BandStars { get; set; }

        public long FansEarned { get; set; }

        public long ArenaXpEarned { get; set; }

        public long SessionProXpEarned { get; set; }

        public DateTime CompletedAt { get; set; }
    }

    /// <summary>
    /// Simple persistent metadata table inside <c>accounts.db</c> (e.g., ActiveBandId).
    /// </summary>
    [Table("AccountMeta")]
    public sealed class AccountMetaRecord
    {
        [PrimaryKey]
        public string Key { get; set; } = string.Empty;

        public string Value { get; set; } = string.Empty;
    }

    public sealed class BandMemberView
    {
        public Guid AccountId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public string EquippedBadgeId { get; set; } = string.Empty;
        public string RoleLabel { get; set; } = string.Empty;
        public DateTime JoinedAt { get; set; }
    }

    public sealed class EraTierInfo
    {
        public int EraNumber { get; set; }
        public int TransportTier { get; set; }
        public string EraName { get; set; } = string.Empty;
        public string TransportName { get; set; } = string.Empty;
        public long MinFans { get; set; }
        public long NextEraMinFans { get; set; }
        public bool IsMaxEra { get; set; }
    }

    public sealed class CareerRankInfo
    {
        public string TrackName { get; set; } = string.Empty;
        public int Rank { get; set; }
        public string Title { get; set; } = string.Empty;
        public long CurrentXp { get; set; }
        public long RankFloorXp { get; set; }
        public long NextRankXp { get; set; }
        public bool IsMaxRank { get; set; }
    }

    public sealed class BandRunProgressionResult
    {
        public Guid BandId { get; set; }
        public string BandName { get; set; } = string.Empty;
        public CareerTrackMode TrackMode { get; set; }
        public long FansEarned { get; set; }
        public long ArenaXpEarned { get; set; }
        public long SessionProXpEarned { get; set; }
        public long TotalFansAfter { get; set; }

        public int PreviousEra { get; set; }
        public int NewEra { get; set; }
        public bool EraUpgraded => NewEra > PreviousEra;
        public string NewEraName { get; set; } = string.Empty;
        public string NewTransportName { get; set; } = string.Empty;

        public int PreviousArenaRank { get; set; }
        public int NewArenaRank { get; set; }
        public bool ArenaRankedUp => NewArenaRank > PreviousArenaRank;
        public string ArenaRankTitle { get; set; } = string.Empty;

        public int PreviousSessionProRank { get; set; }
        public int NewSessionProRank { get; set; }
        public bool SessionProRankedUp => NewSessionProRank > PreviousSessionProRank;
        public string SessionProRankTitle { get; set; } = string.Empty;
    }
}
