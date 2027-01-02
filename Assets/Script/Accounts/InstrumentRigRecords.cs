#nullable enable
using System;
using SQLite;
using YARG.Core;
using YARG.Core.Game;

namespace YARG.Accounts
{
    public enum InstrumentHardwareKind
    {
        Controller = 0,
        Microphone = 1,
        RealGuitarAudio = 2,
        Keyboard = 3,
        Gamepad = 4,
    }

    public enum RigConnectionState
    {
        SeatedConnected = 0,
        SeatedDisconnected = 1,
        StandbyConnected = 2,
        Unplugged = 3,
        NeedsSetup = 4,
    }

    public enum InstrumentFamily
    {
        FiveFret = 0,
        RealGuitar = 1,
        Drums = 2,
        Keys = 3,
        Vocals = 4,
    }

    public enum UnclaimedDevicePolicy
    {
        Ignore = 0,
        AutoProvisionRig = 1,
        PromptGamepadOnStart = 2,
    }

    public static class InstrumentFamilyHelper
    {
        public static InstrumentFamily FromGameMode(GameMode mode) => mode switch
        {
            GameMode.ProGuitar => InstrumentFamily.RealGuitar,
            GameMode.FourLaneDrums or GameMode.FiveLaneDrums or GameMode.EliteDrums => InstrumentFamily.Drums,
            GameMode.ProKeys => InstrumentFamily.Keys,
            GameMode.Vocals or GameMode.PartyVocals => InstrumentFamily.Vocals,
            _ => InstrumentFamily.FiveFret,
        };

        public static Instrument DefaultInstrumentFor(GameMode mode) => mode switch
        {
            GameMode.ProGuitar => Instrument.ProGuitar_22Fret,
            GameMode.SixFretGuitar => Instrument.SixFretGuitar,
            GameMode.FourLaneDrums => Instrument.ProDrums,
            GameMode.FiveLaneDrums => Instrument.FiveLaneDrums,
            GameMode.EliteDrums => Instrument.EliteDrums,
            GameMode.ProKeys => Instrument.ProKeys,
            GameMode.Vocals => Instrument.PartyVocals,
            GameMode.PartyVocals => Instrument.PartyVocals,
            _ => Instrument.FiveFretGuitar,
        };

        public static string FormatFamilyLabel(InstrumentFamily family) => family switch
        {
            InstrumentFamily.RealGuitar => "Real Guitar",
            InstrumentFamily.Drums => "Drums",
            InstrumentFamily.Keys => "Keys",
            InstrumentFamily.Vocals => "Vocals",
            _ => "5-Fret",
        };

        public static string FormatShortFamilyLabel(InstrumentFamily family) => family switch
        {
            InstrumentFamily.RealGuitar => "Real Gtr",
            InstrumentFamily.Drums => "Drums",
            InstrumentFamily.Keys => "Keys",
            InstrumentFamily.Vocals => "Vocals",
            _ => "5-Fret",
        };

        public static string FormatShortDifficulty(Difficulty diff) => diff switch
        {
            Difficulty.Easy => "Easy",
            Difficulty.Medium => "Med",
            Difficulty.Hard => "Hard",
            Difficulty.ExpertPlus => "Exp+",
            _ => "Exp",
        };
    }

    /// <summary>
    /// Persistent metadata for a Configured Instrument (Hardware Rig), mapped 1:1 by
    /// <see cref="ProfileId"/> to a stable <see cref="YargProfile.Id"/> in profiles.json
    /// and its hardware bindings in bindings.json.
    /// </summary>
    [Table("InstrumentRigs")]
    public sealed class InstrumentRigRecord
    {
        [PrimaryKey]
        public Guid ProfileId { get; set; }

        public string RigName { get; set; } = string.Empty;

        public int HardwareKind { get; set; }

        public string LastKnownDeviceName { get; set; } = string.Empty;

        public string RealGuitarInputValue { get; set; } = string.Empty;

        public int RealGuitarWasapiChannel { get; set; }

        public bool RealGuitarMonitorEnabled { get; set; }

        /// <summary>Maps to RealGuitarMonitorTone (default 1 = CleanAmp).</summary>
        public int RealGuitarMonitorTone { get; set; } = 1;

        /// <summary>Whether per-rig Bleed Guard (Noise Gate) overrides global MicrophoneSensitivity.</summary>
        public bool HasCustomMicGate { get; set; }

        /// <summary>Per-rig Bleed Guard threshold in display dBFS ([-54..-18], default -43 dBFS).</summary>
        public float MicGateDbfs { get; set; } = DualVocalsRules.DEFAULT_BLEED_GUARD_DBFS;

        public Guid LastAccountId { get; set; }

        public bool IsPinned { get; set; } = true;

        public int SortOrder { get; set; }

        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>
    /// Per-instrument-family gameplay feel preferences owned by a human
    /// <see cref="PlayerAccountRecord"/> (e.g. Expert @ 7.5 on 5-Fret, Medium @ 5.0 on Real Guitar).
    /// </summary>
    [Table("AccountModePreferences")]
    public sealed class AccountModePreferenceRecord
    {
        [PrimaryKey]
        public string PreferenceKey { get; set; } = string.Empty;

        [Indexed]
        public Guid AccountId { get; set; }

        public int InstrumentFamily { get; set; }

        public int PreferredDifficulty { get; set; } = (int) Difficulty.Expert;

        public float NoteSpeed { get; set; } = 6f;

        public int VocalScrollSpeedMs { get; set; } = 2300;

        public float HighwayLength { get; set; } = 1f;

        public long SavedModifiers { get; set; }

        public int StarPowerActivationType { get; set; } = (int) YARG.Core.StarPowerActivationType.RightmostNote;

        public int HarmonyIndex { get; set; }

        public int PartyVocalsChartPreference { get; set; } = (int) YARG.Core.PartyVocalsChartPreference.Harmony;

        public DateTime UpdatedAt { get; set; }

        public static string BuildKey(Guid accountId, InstrumentFamily family) =>
            $"{accountId:N}:{(int) family}";
    }

    /// <summary>
    /// Pure DTO representing live hardware connection &amp; seating status of one Configured Instrument Rig
    /// for ranking and 10-foot UI display.
    /// </summary>
    public sealed class RigStatusSnapshot
    {
        public Guid ProfileId { get; set; }
        public string RigName { get; set; } = string.Empty;
        public GameMode GameMode { get; set; }
        public InstrumentFamily InstrumentFamily { get; set; }
        public InstrumentHardwareKind HardwareKind { get; set; }
        public RigConnectionState ConnectionState { get; set; }
        public string DeviceDisplayName { get; set; } = string.Empty;
        public Guid? ActiveAccountId { get; set; }
        public string ActiveAccountName { get; set; } = string.Empty;
        public Guid? LastAccountId { get; set; }
        public string LastAccountName { get; set; } = string.Empty;
        public bool IsExplicitGuest { get; set; }
        public bool IsSeated { get; set; }
        public int SeatIndex { get; set; } = -1;
        public DateTime LastUsedUtc { get; set; }
        public int SortOrder { get; set; }
        public bool IsPinned { get; set; } = true;
    }

    /// <summary>
    /// Metadata captured when a Guest completes a song so the Score Screen can offer
    /// a 1-click "Save Guest Score as Player" action without polluting scores.db beforehand.
    /// </summary>
    public sealed class GuestScoreClaimCandidate
    {
        public Guid RigProfileId { get; set; }
        public string RigName { get; set; } = string.Empty;
        public string SongHash { get; set; } = string.Empty;
        public string SongName { get; set; } = string.Empty;
        public float SongSpeed { get; set; } = 1f;
        public int BandScore { get; set; }
        public int BandStars { get; set; }
        public int HumanBandSize { get; set; } = 1;
        public Instrument Instrument { get; set; }
        public GameMode GameMode { get; set; }
        public Difficulty Difficulty { get; set; }
        public int Score { get; set; }
        public int Stars { get; set; }
        public float Percent { get; set; }
        public int NotesHit { get; set; }
        public int NotesMissed { get; set; }
        public int MaxCombo { get; set; }
        public bool IsFc { get; set; }
        public Guid EnginePresetId { get; set; }
        public byte[] SongChecksum { get; set; } = Array.Empty<byte>();
        public string SongArtist { get; set; } = string.Empty;
        public string SongCharter { get; set; } = string.Empty;
        public bool Claimed { get; set; }
    }
}
