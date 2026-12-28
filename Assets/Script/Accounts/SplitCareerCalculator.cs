#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using YARG.Core;

namespace YARG.Accounts
{
    /// <summary>
    /// Pure C# Split Career calculator for Bands and Accounts:
    /// computes Era/Transport unlocks from Band Fans, Arena Tour (plastic showmanship) XP & ranks,
    /// and Session Pro (real instrument virtuosity) XP & ranks.
    /// </summary>
    public static class SplitCareerCalculator
    {
        private static readonly (int Era, int Transport, string Name, string TransportName, long MinFans)[] ERA_TIERS =
        {
            (1, 0, "Analog & Garage",          "Local Garage", 0),
            (2, 1, "Club & Indie Circuit",     "Tour Van",     500),
            (3, 2, "Arena & Festival Rock",    "Tour Bus",     2_500),
            (4, 3, "Stadium & Future Legends", "Private Jet",  10_000),
        };

        private static readonly (long MinXp, string Title)[] ARENA_RANKS =
        {
            (0,      "Open Mic Act"),
            (250,    "Local Opener"),
            (650,    "Bar Circuit"),
            (1_300,  "Indie Buzz"),
            (2_200,  "Club Headliner"),
            (3_500,  "Festival Draw"),
            (5_200,  "Arena Showstopper"),
            (7_500,  "Stadium Anthem"),
            (10_500, "Rock Royalty"),
            (15_000, "Hall of Fame"),
        };

        private static readonly (long MinXp, string Title)[] SESSION_PRO_RANKS =
        {
            (0,      "Bedroom Strummer"),
            (250,    "Garage Jammer"),
            (650,    "Open Mic Acoustic"),
            (1_300,  "Session Apprentice"),
            (2_200,  "Rhythm Specialist"),
            (3_500,  "Studio Hired Gun"),
            (5_200,  "Touring Guitarist"),
            (7_500,  "Custom Shop Artist"),
            (10_500, "Master Luthier"),
            (15_000, "Living Virtuoso"),
        };

        public static bool IsRealInstrument(Instrument instrument, GameMode mode)
        {
            return mode == GameMode.ProGuitar ||
                instrument is Instrument.ProGuitar_17Fret or Instrument.ProGuitar_22Fret
                    or Instrument.ProBass_17Fret or Instrument.ProBass_22Fret;
        }

        public static string FormatRoleLabel(Instrument instrument, GameMode mode)
        {
            if (IsRealInstrument(instrument, mode))
            {
                return instrument is Instrument.ProBass_17Fret or Instrument.ProBass_22Fret
                    ? "Real Bass"
                    : "Real Guitar";
            }

            return instrument switch
            {
                Instrument.FiveFretBass or Instrument.SixFretBass => "Bass",
                Instrument.FourLaneDrums or Instrument.FiveLaneDrums or Instrument.ProDrums or Instrument.EliteDrums => "Drums",
                Instrument.Vocals or Instrument.Harmony or Instrument.PartyVocals => "Vocals",
                Instrument.Keys or Instrument.ProKeys or Instrument.SixLaneKeys => "Keys",
                _ => "Guitar",
            };
        }

        public static EraTierInfo GetEraForFans(long totalFans)
        {
            long fans = Math.Max(0, totalFans);
            int idx = 0;
            for (int i = ERA_TIERS.Length - 1; i >= 0; i--)
            {
                if (fans >= ERA_TIERS[i].MinFans)
                {
                    idx = i;
                    break;
                }
            }

            var current = ERA_TIERS[idx];
            bool isMax = idx >= ERA_TIERS.Length - 1;
            long nextMin = isMax ? current.MinFans : ERA_TIERS[idx + 1].MinFans;

            return new EraTierInfo
            {
                EraNumber = current.Era,
                TransportTier = current.Transport,
                EraName = current.Name,
                TransportName = current.TransportName,
                MinFans = current.MinFans,
                NextEraMinFans = nextMin,
                IsMaxEra = isMax,
            };
        }

        public static CareerRankInfo GetArenaRank(long xp) => BuildRankInfo("Arena Tour (Plastic)", ARENA_RANKS, xp);

        public static CareerRankInfo GetSessionProRank(long xp) => BuildRankInfo("Session Pro (Real Inst)", SESSION_PRO_RANKS, xp);

        private static CareerRankInfo BuildRankInfo(string trackName, (long MinXp, string Title)[] ladder, long rawXp)
        {
            long xp = Math.Max(0, rawXp);
            int idx = 0;
            for (int i = ladder.Length - 1; i >= 0; i--)
            {
                if (xp >= ladder[i].MinXp)
                {
                    idx = i;
                    break;
                }
            }

            bool isMax = idx >= ladder.Length - 1;
            return new CareerRankInfo
            {
                TrackName = trackName,
                Rank = idx + 1,
                Title = ladder[idx].Title,
                CurrentXp = xp,
                RankFloorXp = ladder[idx].MinXp,
                NextRankXp = isMax ? ladder[idx].MinXp : ladder[idx + 1].MinXp,
                IsMaxRank = isMax,
            };
        }

        public static (CareerTrackMode Mode, long FansEarned, long ArenaXp, long SessionProXp) ComputeRunBreakdown(
            AccountSongRunContext run)
        {
            if (run == null || run.SongSpeed < 1.0f || run.Seats.Count == 0)
            {
                return (CareerTrackMode.Arena, 0, 0, 0);
            }

            var validSeats = run.Seats.Where(s => s.IsScoreValid).ToList();
            if (validSeats.Count == 0)
            {
                return (CareerTrackMode.Arena, 0, 0, 0);
            }

            bool hasArena = false;
            bool hasReal = false;
            double arenaXpTotal = 0.0;
            double sessionXpTotal = 0.0;
            double fanSeatSum = 0.0;

            foreach (var seat in validSeats)
            {
                bool isReal = IsRealInstrument(seat.Instrument, seat.GameMode);
                double diffMult = DifficultyMultiplier(seat.Difficulty);
                int clampedStars = Math.Clamp(seat.Stars, 0, 6);

                if (isReal)
                {
                    hasReal = true;
                    double starXp = clampedStars switch
                    {
                        <= 0 => 15.0,
                        1    => 30.0,
                        2    => 50.0,
                        3    => 75.0,
                        4    => 105.0,
                        5    => 140.0,
                        _    => 185.0,
                    };

                    double accuracyBonus = seat.IsFc ? 220.0
                        : seat.Percent >= 0.98f ? 150.0
                        : seat.Percent >= 0.95f ? 100.0
                        : seat.Percent >= 0.90f ? 55.0
                        : seat.Percent >= 0.85f ? 25.0
                        : 0.0;

                    double streakBonus = Math.Min(100.0, seat.MaxCombo * 0.25);
                    sessionXpTotal += (starXp + accuracyBonus + streakBonus) * diffMult;
                }
                else
                {
                    hasArena = true;
                    double starXp = clampedStars switch
                    {
                        <= 0 => 10.0,
                        1    => 25.0,
                        2    => 45.0,
                        3    => 70.0,
                        4    => 95.0,
                        5    => 125.0,
                        _    => 165.0,
                    };

                    double showmanship = Math.Min(180.0, seat.Score / 2000.0)
                        + seat.StarPowerActivations * 15.0
                        + (seat.IsFc ? 65.0 : 0.0);
                    arenaXpTotal += (starXp + showmanship) * diffMult;
                }

                // Fan contribution per seat
                double baseFans = clampedStars switch
                {
                    <= 0 => 10.0,
                    1    => 20.0,
                    2    => 35.0,
                    3    => 60.0,
                    4    => 95.0,
                    5    => 140.0,
                    _    => 200.0,
                };
                double seatBonus = 1.0 + (seat.IsFc ? 0.25 : 0.0) + (isReal ? 0.15 : 0.0);
                fanSeatSum += baseFans * diffMult * seatBonus;
            }

            if (hasArena && run.UnisonPhrasesHit > 0)
            {
                arenaXpTotal += run.UnisonPhrasesHit * 30.0;
            }

            double avgSeatFans = fanSeatSum / validSeats.Count;
            double bandSizeMult = 1.0 + Math.Clamp(run.HumanBandSize - 1, 0, 3) * 0.25;
            double allFcMult = (run.HumanBandSize >= 2 && run.AllHumansFc) ? 1.25 : 1.0;

            long fansEarned = Math.Max(10, (long) Math.Round((avgSeatFans * bandSizeMult * allFcMult) / 5.0) * 5);
            long arenaXp = hasArena ? Math.Max(15, (long) Math.Round(arenaXpTotal)) : 0;
            long sessionXp = hasReal ? Math.Max(15, (long) Math.Round(sessionXpTotal)) : 0;

            var mode = (hasArena, hasReal) switch
            {
                (true, true)   => CareerTrackMode.Hybrid,
                (false, true)  => CareerTrackMode.SessionPro,
                _              => CareerTrackMode.Arena,
            };

            return (mode, fansEarned, arenaXp, sessionXp);
        }

        public static (long ArenaXp, long SessionProXp) ComputePersonalSplitXp(
            IEnumerable<AccountSongCompletionRecord> completions)
        {
            double arena = 0.0;
            double session = 0.0;

            foreach (var c in completions)
            {
                var inst = (Instrument) c.Instrument;
                var mode = (GameMode) c.GameMode;
                var diff = (Difficulty) c.Difficulty;
                double diffMult = DifficultyMultiplier(diff);
                int stars = Math.Clamp(c.Stars, 0, 6);

                if (IsRealInstrument(inst, mode))
                {
                    double starXp = stars * 28.0 + 15.0;
                    double accBonus = c.IsFc ? 200.0
                        : c.Percent >= 0.95f ? 90.0
                        : c.Percent >= 0.90f ? 45.0
                        : 0.0;
                    session += (starXp + accBonus) * diffMult;
                }
                else
                {
                    double starXp = stars * 24.0 + 10.0;
                    double showXp = Math.Min(150.0, c.Score / 2500.0) + (c.IsFc ? 60.0 : 0.0);
                    arena += (starXp + showXp) * diffMult;
                }
            }

            return ((long) Math.Round(arena), (long) Math.Round(session));
        }

        private static double DifficultyMultiplier(Difficulty difficulty) => difficulty switch
        {
            Difficulty.Beginner   => 0.60,
            Difficulty.Easy       => 0.80,
            Difficulty.Medium     => 1.00,
            Difficulty.Hard       => 1.40,
            Difficulty.Expert     => 1.80,
            Difficulty.ExpertPlus => 1.90,
            _                     => 1.00,
        };
    }
}
