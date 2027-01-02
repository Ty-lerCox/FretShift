#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using YARG.Core;
using YARG.Core.Game;
using YARG.Core.Song;

namespace YARG.Menu.DifficultySelect
{
    public enum RealGuitarChartKind
    {
        None = 0,
        TabRealGuitar = 1,
        Rb3ProGuitar = 2,
    }

    /// <summary>
    /// Pure C# song-part auto-resolver &amp; part-switcher rules for Pre-Song Lobby (Screen 09)
    /// and Music Library (Screen 08). Ensures RB3 17-fret Pro Guitar/Bass songs never leave a
    /// 22-fret profile stranded on an empty track, provides friendly 10-foot part labels, and
    /// flags genuinely uncharted seats as <c>NOT CHARTED · SITTING OUT</c>.
    /// </summary>
    public static class LobbyInstrumentResolver
    {
        private static readonly Difficulty[] StandardDifficultyOrder =
        {
            Difficulty.Expert,
            Difficulty.Hard,
            Difficulty.Medium,
            Difficulty.Easy,
            Difficulty.Beginner,
        };

        public static RealGuitarChartKind ClassifyRealGuitarBadge(
            bool hasRealGuitarLink,
            bool hasProGuitar22,
            bool hasProGuitar17,
            bool hasProBass22,
            bool hasProBass17)
        {
            bool anyPro = hasRealGuitarLink || hasProGuitar22 || hasProGuitar17 || hasProBass22 || hasProBass17;
            if (!anyPro)
            {
                return RealGuitarChartKind.None;
            }

            return hasRealGuitarLink
                ? RealGuitarChartKind.TabRealGuitar
                : RealGuitarChartKind.Rb3ProGuitar;
        }

        public static RealGuitarChartKind ClassifyRealGuitarBadge(SongEntry? song)
        {
            if (song == null)
            {
                return RealGuitarChartKind.None;
            }

            return ClassifyRealGuitarBadge(
                song.HasRealGuitarLink,
                song.HasInstrument(Instrument.ProGuitar_22Fret),
                song.HasInstrument(Instrument.ProGuitar_17Fret),
                song.HasInstrument(Instrument.ProBass_22Fret),
                song.HasInstrument(Instrument.ProBass_17Fret));
        }

        public static string FormatRealGuitarBadgeLabel(RealGuitarChartKind kind) => kind switch
        {
            RealGuitarChartKind.TabRealGuitar => "TAB REAL GUITAR",
            RealGuitarChartKind.Rb3ProGuitar => "RB3 PRO GUITAR",
            _ => string.Empty,
        };

        public static int GetBestRealGuitarIntensity(SongEntry? song)
        {
            if (song == null)
            {
                return -1;
            }

            if (song.HasInstrument(Instrument.ProGuitar_22Fret))
            {
                return Math.Clamp((int) song[Instrument.ProGuitar_22Fret].Intensity, 0, 6);
            }

            if (song.HasInstrument(Instrument.ProGuitar_17Fret))
            {
                return Math.Clamp((int) song[Instrument.ProGuitar_17Fret].Intensity, 0, 6);
            }

            if (song.HasInstrument(Instrument.ProBass_22Fret))
            {
                return Math.Clamp((int) song[Instrument.ProBass_22Fret].Intensity, 0, 6);
            }

            if (song.HasInstrument(Instrument.ProBass_17Fret))
            {
                return Math.Clamp((int) song[Instrument.ProBass_17Fret].Intensity, 0, 6);
            }

            return -1;
        }

        public static bool SongHasPlayableInstrument(SongEntry? song, Instrument instrument)
        {
            if (song == null)
            {
                return false;
            }

            if (instrument == Instrument.PartyVocals)
            {
                return song.HasInstrument(Instrument.Vocals) || song.HasInstrument(Instrument.Harmony);
            }

            if (song.HasInstrument(instrument))
            {
                return true;
            }

            // Allow YARG's native 4-lane <-> 5-lane drum conversions
            if (instrument is Instrument.FourLaneDrums or Instrument.ProDrums)
            {
                return song.HasInstrument(Instrument.FiveLaneDrums);
            }

            if (instrument == Instrument.FiveLaneDrums)
            {
                return song.HasInstrument(Instrument.ProDrums);
            }

            return false;
        }

        public static bool HasPlayableDifficulty(SongEntry? song, Instrument instrument, Difficulty difficulty)
        {
            if (song == null)
            {
                return false;
            }

            if (instrument is Instrument.Vocals or Instrument.Harmony or Instrument.PartyVocals)
            {
                return difficulty != Difficulty.ExpertPlus && SongHasPlayableInstrument(song, instrument);
            }

            if (instrument == Instrument.ProKeys && difficulty == Difficulty.Beginner)
            {
                return false;
            }

            if (song[instrument][difficulty])
            {
                return true;
            }

            if (instrument is Instrument.FourLaneDrums or Instrument.ProDrums &&
                song[Instrument.FiveLaneDrums][difficulty])
            {
                return true;
            }

            if (instrument == Instrument.FiveLaneDrums &&
                song[Instrument.ProDrums][difficulty])
            {
                return true;
            }

            return false;
        }

        public static Difficulty ResolvePlayableDifficulty(
            SongEntry? song,
            Instrument instrument,
            Difficulty currentDifficulty,
            Difficulty fallbackDifficulty)
        {
            if (song == null || HasPlayableDifficulty(song, instrument, currentDifficulty))
            {
                return currentDifficulty;
            }

            if (HasPlayableDifficulty(song, instrument, fallbackDifficulty))
            {
                return fallbackDifficulty;
            }

            int start = (int) currentDifficulty;
            for (int d = start; d >= (int) Difficulty.Easy; d--)
            {
                var cand = (Difficulty) d;
                if (HasPlayableDifficulty(song, instrument, cand))
                {
                    return cand;
                }
            }

            for (int d = start + 1; d <= (int) Difficulty.Expert; d++)
            {
                var cand = (Difficulty) d;
                if (HasPlayableDifficulty(song, instrument, cand))
                {
                    return cand;
                }
            }

            foreach (var cand in StandardDifficultyOrder)
            {
                if (HasPlayableDifficulty(song, instrument, cand))
                {
                    return cand;
                }
            }

            return currentDifficulty;
        }

        public static Instrument[] GetProGuitarPriorityOrder(Instrument currentInstrument, Instrument preferredInstrument = default)
        {
            bool hasExplicitPreferred = preferredInstrument is Instrument.ProGuitar_22Fret
                or Instrument.ProGuitar_17Fret
                or Instrument.ProBass_22Fret
                or Instrument.ProBass_17Fret;

            Instrument anchor = hasExplicitPreferred ? preferredInstrument : currentInstrument;
            bool wantsBass = anchor is Instrument.ProBass_22Fret or Instrument.ProBass_17Fret;

            if (!wantsBass)
            {
                return anchor == Instrument.ProGuitar_17Fret && hasExplicitPreferred
                    ? new[]
                    {
                        Instrument.ProGuitar_17Fret,
                        Instrument.ProGuitar_22Fret,
                        Instrument.ProBass_22Fret,
                        Instrument.ProBass_17Fret,
                    }
                    : new[]
                    {
                        Instrument.ProGuitar_22Fret,
                        Instrument.ProGuitar_17Fret,
                        Instrument.ProBass_22Fret,
                        Instrument.ProBass_17Fret,
                    };
            }

            return anchor == Instrument.ProBass_17Fret && hasExplicitPreferred
                ? new[]
                {
                    Instrument.ProBass_17Fret,
                    Instrument.ProBass_22Fret,
                    Instrument.ProGuitar_22Fret,
                    Instrument.ProGuitar_17Fret,
                }
                : new[]
                {
                    Instrument.ProBass_22Fret,
                    Instrument.ProBass_17Fret,
                    Instrument.ProGuitar_22Fret,
                    Instrument.ProGuitar_17Fret,
                };
        }

        /// <summary>
        /// Returns all instruments actually charted (or convertible) on <paramref name="song"/> for
        /// <paramref name="mode"/>, ordered by best match for the player's current/preferred part.
        /// For Vocals / PartyVocals, returns the charted vocal parts (<c>Vocals</c>, <c>Harmony</c>).
        /// </summary>
        public static List<Instrument> GetChartedInstrumentsForMode(
            SongEntry? song,
            GameMode mode,
            Instrument currentInstrument,
            Instrument preferredInstrument = default)
        {
            var results = new List<Instrument>(4);
            if (song == null || mode == GameMode.Menu)
            {
                return results;
            }

            if (mode is GameMode.Vocals or GameMode.PartyVocals)
            {
                bool prefersHarmony = currentInstrument == Instrument.Harmony || preferredInstrument == Instrument.Harmony;
                Instrument[] vocalOrder = prefersHarmony
                    ? new[] { Instrument.Harmony, Instrument.Vocals }
                    : new[] { Instrument.Vocals, Instrument.Harmony };

                foreach (var v in vocalOrder)
                {
                    if (song.HasInstrument(v))
                    {
                        results.Add(v);
                    }
                }
                return results;
            }

            if (mode == GameMode.ProGuitar)
            {
                foreach (var cand in GetProGuitarPriorityOrder(currentInstrument, preferredInstrument))
                {
                    if (SongHasPlayableInstrument(song, cand) && !results.Contains(cand))
                    {
                        results.Add(cand);
                    }
                }
                return results;
            }

            var possible = mode.PossibleInstrumentsForSong(song);
            if (possible.Contains(preferredInstrument) && SongHasPlayableInstrument(song, preferredInstrument))
            {
                results.Add(preferredInstrument);
            }

            if (possible.Contains(currentInstrument) &&
                SongHasPlayableInstrument(song, currentInstrument) &&
                !results.Contains(currentInstrument))
            {
                results.Add(currentInstrument);
            }

            for (int i = 0; i < possible.Length; i++)
            {
                var cand = possible[i];
                if (SongHasPlayableInstrument(song, cand) && !results.Contains(cand))
                {
                    results.Add(cand);
                }
            }

            return results;
        }

        /// <summary>
        /// Ensures <paramref name="profile"/>'s <c>CurrentInstrument</c> (and <c>CurrentDifficulty</c>) points
        /// to a real charted track on <paramref name="song"/> without clobbering <c>PreferredInstrument</c>.
        /// Returns <c>false</c> when the song has zero charted parts for <c>profile.GameMode</c>.
        /// </summary>
        public static bool AutoResolveProfileForSong(
            SongEntry? song,
            YargProfile? profile,
            out List<Instrument> availableParts,
            out bool profileMutated)
        {
            profileMutated = false;
            availableParts = new List<Instrument>();
            if (song == null || profile == null)
            {
                return false;
            }

            if (profile.IsBot)
            {
                var allTargets = GetAllChartedBotPreviewTargets(song);
                if (allTargets.Count == 0)
                {
                    return false;
                }

                bool currentModeCharted;
                if (profile.GameMode is GameMode.Vocals or GameMode.PartyVocals)
                {
                    currentModeCharted = song.HasInstrument(Instrument.Vocals) || song.HasInstrument(Instrument.Harmony);
                }
                else
                {
                    currentModeCharted = GetChartedInstrumentsForMode(
                        song,
                        profile.GameMode,
                        profile.CurrentInstrument,
                        profile.PreferredInstrument).Count > 0;
                }

                if (!currentModeCharted)
                {
                    ApplyBotPreviewTarget(song, profile, allTargets[0]);
                    profileMutated = true;
                }
            }

            if (profile.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                Instrument vocalHint = profile.PartyVocalsChartPreference == PartyVocalsChartPreference.Solo
                    ? Instrument.Vocals
                    : Instrument.Harmony;
                availableParts = GetChartedInstrumentsForMode(song, profile.GameMode, vocalHint, vocalHint);
                if (availableParts.Count == 0)
                {
                    return false;
                }

                // Keep PartyVocals intact on unified vocal profiles; only adjust non-PartyVocals CurrentInstrument if unplayable
                if (profile.CurrentInstrument != Instrument.PartyVocals &&
                    !song.HasInstrument(profile.CurrentInstrument))
                {
                    profile.CurrentInstrument = availableParts[0];
                    profileMutated = true;
                }
                return true;
            }

            availableParts = GetChartedInstrumentsForMode(
                song,
                profile.GameMode,
                profile.CurrentInstrument,
                profile.PreferredInstrument);

            if (availableParts.Count == 0)
            {
                return false;
            }

            // If current instrument isn't playable on this song, OR if PreferredInstrument IS playable (e.g. snapping back
            // from RB3 17-fret to 22-fret on the next song), resolve to availableParts[0]!
            bool currentPlayable = availableParts.Contains(profile.CurrentInstrument);
            bool shouldSnapBackToPreferred = availableParts[0] != profile.CurrentInstrument &&
                (profile.PreferredInstrument == availableParts[0] ||
                 (profile.GameMode == GameMode.ProGuitar &&
                  profile.CurrentInstrument == Instrument.ProGuitar_17Fret &&
                  availableParts[0] == Instrument.ProGuitar_22Fret) ||
                 (profile.GameMode == GameMode.ProGuitar &&
                  profile.CurrentInstrument == Instrument.ProBass_17Fret &&
                  availableParts[0] == Instrument.ProBass_22Fret));

            if (!currentPlayable || shouldSnapBackToPreferred)
            {
                profile.CurrentInstrument = availableParts[0];
                profileMutated = true;
            }

            var resolvedDiff = ResolvePlayableDifficulty(
                song,
                profile.CurrentInstrument,
                profile.CurrentDifficulty,
                profile.DifficultyFallback);
            if (resolvedDiff != profile.CurrentDifficulty)
            {
                profile.CurrentDifficulty = resolvedDiff;
                profileMutated = true;
            }

            return true;
        }

        public readonly struct BotPreviewTarget : IEquatable<BotPreviewTarget>
        {
            public readonly GameMode Mode;
            public readonly Instrument Instrument;
            public readonly PartyVocalsChartPreference VocalPreference;

            public BotPreviewTarget(GameMode mode, Instrument instrument, PartyVocalsChartPreference vocalPreference = PartyVocalsChartPreference.Harmony)
            {
                Mode = mode;
                Instrument = instrument;
                VocalPreference = vocalPreference;
            }

            public bool Equals(BotPreviewTarget other) =>
                Mode == other.Mode &&
                Instrument == other.Instrument &&
                VocalPreference == other.VocalPreference;

            public override bool Equals(object? obj) => obj is BotPreviewTarget other && Equals(other);

            public override int GetHashCode() => HashCode.Combine((int) Mode, (int) Instrument, (int) VocalPreference);
        }

        public static List<BotPreviewTarget> GetAllChartedBotPreviewTargets(SongEntry? song)
        {
            var targets = new List<BotPreviewTarget>(12);
            if (song == null)
            {
                return targets;
            }

            void AddIfPlayable(GameMode mode, Instrument inst)
            {
                if (SongHasPlayableInstrument(song, inst))
                {
                    var cand = new BotPreviewTarget(mode, inst);
                    if (!targets.Contains(cand))
                    {
                        targets.Add(cand);
                    }
                }
            }

            AddIfPlayable(GameMode.FiveFretGuitar, Instrument.FiveFretGuitar);
            AddIfPlayable(GameMode.FiveFretGuitar, Instrument.FiveFretBass);
            AddIfPlayable(GameMode.FiveFretGuitar, Instrument.FiveFretRhythm);
            AddIfPlayable(GameMode.FiveFretGuitar, Instrument.FiveFretCoopGuitar);

            AddIfPlayable(GameMode.FourLaneDrums, Instrument.ProDrums);
            AddIfPlayable(GameMode.FourLaneDrums, Instrument.FourLaneDrums);
            AddIfPlayable(GameMode.FiveLaneDrums, Instrument.FiveLaneDrums);
            AddIfPlayable(GameMode.EliteDrums, Instrument.EliteDrums);

            AddIfPlayable(GameMode.ProKeys, Instrument.Keys);
            AddIfPlayable(GameMode.ProKeys, Instrument.ProKeys);

            bool hasSoloVocals = song.HasInstrument(Instrument.Vocals);
            bool hasHarmonyVocals = song.HasInstrument(Instrument.Harmony);
            if (hasSoloVocals || hasHarmonyVocals)
            {
                targets.Add(new BotPreviewTarget(GameMode.Vocals, Instrument.PartyVocals, PartyVocalsChartPreference.Solo));
            }
            if (hasHarmonyVocals)
            {
                targets.Add(new BotPreviewTarget(GameMode.Vocals, Instrument.PartyVocals, PartyVocalsChartPreference.Harmony));
            }

            AddIfPlayable(GameMode.ProGuitar, Instrument.ProGuitar_22Fret);
            AddIfPlayable(GameMode.ProGuitar, Instrument.ProGuitar_17Fret);
            AddIfPlayable(GameMode.ProGuitar, Instrument.ProBass_22Fret);
            AddIfPlayable(GameMode.ProGuitar, Instrument.ProBass_17Fret);

            AddIfPlayable(GameMode.SixFretGuitar, Instrument.SixFretGuitar);
            AddIfPlayable(GameMode.SixFretGuitar, Instrument.SixFretBass);
            AddIfPlayable(GameMode.SixFretGuitar, Instrument.SixFretRhythm);
            AddIfPlayable(GameMode.SixFretGuitar, Instrument.SixFretCoopGuitar);

            return targets;
        }

        public static void ApplyBotPreviewTarget(SongEntry song, YargProfile profile, BotPreviewTarget target)
        {
            profile.GameMode = target.Mode;
            EnsureSafeEnginePresetForMode(profile, target.Mode);

            if (target.Mode is GameMode.Vocals or GameMode.PartyVocals)
            {
                VocalProfileMigration.SelectVocals(profile);
                profile.PartyVocalsChartPreference = target.VocalPreference;
                return;
            }

            profile.CurrentInstrument = target.Instrument;
            profile.PreferredInstrument = target.Instrument;
            profile.CurrentDifficulty = ResolvePlayableDifficulty(
                song,
                target.Instrument,
                profile.CurrentDifficulty,
                profile.DifficultyFallback);
        }

        private static void EnsureSafeEnginePresetForMode(YargProfile profile, GameMode mode)
        {
            Guid preset = profile.EnginePreset;
            bool allowed = true;
            if (preset == EnginePreset.SoloTaps.Id)
            {
                allowed = mode == GameMode.FiveFretGuitar;
            }
            else if (preset == EnginePreset.Casual.Id)
            {
                allowed = mode is GameMode.FiveFretGuitar or GameMode.Vocals or GameMode.SixFretGuitar;
            }
            else if (preset == EnginePreset.Precision.Id)
            {
                allowed = mode != GameMode.ProKeys;
            }

            if (!allowed)
            {
                profile.EnginePreset = EnginePreset.Default.Id;
            }
        }

        /// <summary>
        /// Cycles <paramref name="profile"/> to the next charted instrument for its <c>GameMode</c> on
        /// <paramref name="song"/> (or across ALL charted instruments on <paramref name="song"/> when
        /// <c>profile.IsBot</c> Bot Assist / Autoplay is enabled).
        /// </summary>
        public static bool CyclePartForProfile(SongEntry? song, YargProfile? profile, out string newPartLabel)
        {
            newPartLabel = string.Empty;
            if (song == null || profile == null)
            {
                return false;
            }

            if (profile.IsBot)
            {
                var allTargets = GetAllChartedBotPreviewTargets(song);
                if (allTargets.Count <= 1)
                {
                    newPartLabel = FormatSeatPartLabel(song, profile);
                    return false;
                }

                int curIdx = -1;
                for (int i = 0; i < allTargets.Count; i++)
                {
                    var t = allTargets[i];
                    if (profile.GameMode is GameMode.Vocals or GameMode.PartyVocals)
                    {
                        if (t.Mode == GameMode.Vocals && t.VocalPreference == profile.PartyVocalsChartPreference)
                        {
                            curIdx = i;
                            break;
                        }
                    }
                    else if (t.Mode == profile.GameMode && t.Instrument == profile.CurrentInstrument)
                    {
                        curIdx = i;
                        break;
                    }
                }

                int nextBotIdx = curIdx < 0 ? 0 : (curIdx + 1) % allTargets.Count;
                ApplyBotPreviewTarget(song, profile, allTargets[nextBotIdx]);
                newPartLabel = FormatSeatPartLabel(song, profile);
                return true;
            }

            if (profile.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                bool hasSolo = song.HasInstrument(Instrument.Vocals);
                bool hasHarmony = song.HasInstrument(Instrument.Harmony);
                if (!hasSolo && !hasHarmony)
                {
                    newPartLabel = FormatSeatPartLabel(song, profile);
                    return false;
                }

                // Only Solo charted: cannot switch to multi-part Harmonies
                if (hasSolo && !hasHarmony)
                {
                    profile.PartyVocalsChartPreference = PartyVocalsChartPreference.Solo;
                    newPartLabel = FormatSeatPartLabel(song, profile);
                    return false;
                }

                bool currentlySolo = profile.PartyVocalsChartPreference == PartyVocalsChartPreference.Solo ||
                    (profile.CurrentInstrument == Instrument.Vocals && profile.CurrentInstrument != Instrument.PartyVocals);
                profile.PartyVocalsChartPreference = currentlySolo
                    ? PartyVocalsChartPreference.Harmony
                    : PartyVocalsChartPreference.Solo;

                if (profile.CurrentInstrument != Instrument.PartyVocals)
                {
                    Instrument nextVocalInst = currentlySolo
                        ? Instrument.Harmony
                        : (hasSolo ? Instrument.Vocals : Instrument.Harmony);
                    profile.CurrentInstrument = nextVocalInst;
                    profile.PreferredInstrument = nextVocalInst;
                }

                newPartLabel = FormatSeatPartLabel(song, profile);
                return true;
            }

            // Use mode-canonical order so cycling visits every charted part deterministically
            var canonicalParts = GetCanonicalChartedParts(song, profile.GameMode);
            if (canonicalParts.Count <= 1)
            {
                newPartLabel = FormatSeatPartLabel(song, profile);
                return false;
            }

            int idx = canonicalParts.IndexOf(profile.CurrentInstrument);
            int nextIdx = idx < 0 ? 0 : (idx + 1) % canonicalParts.Count;
            Instrument nextInst = canonicalParts[nextIdx];

            profile.CurrentInstrument = nextInst;
            profile.PreferredInstrument = nextInst;
            profile.CurrentDifficulty = ResolvePlayableDifficulty(
                song,
                nextInst,
                profile.CurrentDifficulty,
                profile.DifficultyFallback);

            newPartLabel = FormatSeatPartLabel(song, profile);
            return true;
        }

        public static List<Instrument> GetCanonicalChartedParts(SongEntry? song, GameMode mode)
        {
            var list = new List<Instrument>(4);
            if (song == null || mode == GameMode.Menu)
            {
                return list;
            }

            if (mode is GameMode.Vocals or GameMode.PartyVocals)
            {
                if (song.HasInstrument(Instrument.Vocals)) list.Add(Instrument.Vocals);
                if (song.HasInstrument(Instrument.Harmony))
                {
                    // Even on Harmony-only songs, Unison (HARM1) and Harmony Vocals are both selectable
                    if (!list.Contains(Instrument.Vocals)) list.Add(Instrument.Vocals);
                    list.Add(Instrument.Harmony);
                }
                return list;
            }

            if (mode == GameMode.ProGuitar)
            {
                Instrument[] order =
                {
                    Instrument.ProGuitar_22Fret,
                    Instrument.ProGuitar_17Fret,
                    Instrument.ProBass_22Fret,
                    Instrument.ProBass_17Fret,
                };
                foreach (var inst in order)
                {
                    if (SongHasPlayableInstrument(song, inst))
                    {
                        list.Add(inst);
                    }
                }
                return list;
            }

            foreach (var inst in mode.PossibleInstrumentsForSong(song))
            {
                if (SongHasPlayableInstrument(song, inst) && !list.Contains(inst))
                {
                    list.Add(inst);
                }
            }

            return list;
        }

        public static string FormatFriendlyInstrumentLabel(Instrument instrument) => instrument switch
        {
            Instrument.ProGuitar_22Fret => "REAL GUITAR (LEAD 22)",
            Instrument.ProGuitar_17Fret => "REAL GUITAR (RB3 17)",
            Instrument.ProBass_22Fret => "REAL BASS (22)",
            Instrument.ProBass_17Fret => "REAL BASS (RB3 17)",
            Instrument.FiveFretGuitar => "5-FRET GUITAR",
            Instrument.FiveFretBass => "5-FRET BASS",
            Instrument.FiveFretRhythm => "5-FRET RHYTHM",
            Instrument.FiveFretCoopGuitar => "5-FRET CO-OP",
            Instrument.SixFretGuitar => "6-FRET GUITAR",
            Instrument.SixFretBass => "6-FRET BASS",
            Instrument.SixFretRhythm => "6-FRET RHYTHM",
            Instrument.SixFretCoopGuitar => "6-FRET CO-OP",
            Instrument.FourLaneDrums => "4-LANE DRUMS",
            Instrument.ProDrums => "PRO DRUMS",
            Instrument.FiveLaneDrums => "5-LANE DRUMS",
            Instrument.EliteDrums => "ELITE DRUMS",
            Instrument.Keys => "5-LANE KEYS",
            Instrument.ProKeys => "PRO KEYS",
            Instrument.SixLaneKeys => "6-LANE KEYS",
            Instrument.Vocals => "SOLO VOCALS",
            Instrument.Harmony => "HARMONY VOCALS",
            Instrument.PartyVocals => "VOCALS",
            _ => instrument.ToString().ToUpperInvariant(),
        };

        public static string FormatSeatPartLabel(SongEntry? song, YargProfile profile)
        {
            if (profile.GameMode is GameMode.Vocals or GameMode.PartyVocals)
            {
                if (song != null)
                {
                    bool hasSolo = song.HasInstrument(Instrument.Vocals);
                    bool hasHarm = song.HasInstrument(Instrument.Harmony);
                    if (!hasSolo && !hasHarm)
                    {
                        return "NO VOCALS CHARTED";
                    }
                    if (hasSolo && !hasHarm)
                    {
                        return "SAME TRACK (UNISON)";
                    }
                    if (!hasSolo && hasHarm)
                    {
                        return profile.PartyVocalsChartPreference == PartyVocalsChartPreference.Solo
                            ? "SAME TRACK (UNISON)"
                            : "HARMONY VOCALS";
                    }
                }

                return profile.PartyVocalsChartPreference == PartyVocalsChartPreference.Solo
                    ? "SAME TRACK (UNISON)"
                    : "HARMONY VOCALS";
            }

            return FormatFriendlyInstrumentLabel(profile.CurrentInstrument);
        }
    }
}
