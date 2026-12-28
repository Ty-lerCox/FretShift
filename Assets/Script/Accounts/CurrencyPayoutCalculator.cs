#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using YARG.Core;

namespace YARG.Accounts
{
    public readonly struct SeatPayoutInput
    {
        public readonly Instrument Instrument;
        public readonly GameMode GameMode;
        public readonly Difficulty Difficulty;
        public readonly int Stars; // 0..6 (6 = Gold Stars)
        public readonly bool IsFc;

        public SeatPayoutInput(Instrument instrument, GameMode gameMode, Difficulty difficulty, int stars, bool isFc)
        {
            Instrument = instrument;
            GameMode = gameMode;
            Difficulty = difficulty;
            Stars = Math.Clamp(stars, 0, 6);
            IsFc = isFc;
        }
    }

    /// <summary>
    /// Computes Rock Band–inspired difficulty- and star-scaled currency payouts for an account's
    /// seat(s) in a completed song. Supports dual-wielding (e.g. Real Guitar + Vocals on one account).
    /// </summary>
    public static class CurrencyPayoutCalculator
    {
        public static long ComputeSongPayout(
            IReadOnlyList<SeatPayoutInput> seats,
            int humanBandSize,
            int priorBestStarsOnSong,
            float songSpeed)
        {
            if (seats == null || seats.Count == 0 || songSpeed < 1.0f)
            {
                return 0;
            }

            var perSeat = new List<double>(seats.Count);
            int maxStarsThisRun = 0;

            foreach (var seat in seats)
            {
                if (seat.Stars > maxStarsThisRun)
                {
                    maxStarsThisRun = seat.Stars;
                }

                double basePay = BaseForStars(seat.Stars);
                double diffMult = MultiplierForDifficulty(seat.Difficulty);
                double bonusMult = 1.0;

                if (seat.IsFc)
                {
                    bonusMult += 0.25;
                }

                if (seat.GameMode == GameMode.ProGuitar)
                {
                    bonusMult += 0.10;
                }

                int extraBandmates = Math.Clamp(humanBandSize - 1, 0, 3);
                bonusMult += extraBandmates * 0.15;

                perSeat.Add(basePay * diffMult * bonusMult);
            }

            // Highest-paying seat gets 100%; any simultaneous dual-wield seat adds a +50% multi-task bonus.
            perSeat.Sort((a, b) => b.CompareTo(a));
            double total = perSeat[0];
            for (int i = 1; i < perSeat.Count; i++)
            {
                total += perSeat[i] * 0.50;
            }

            // First completion of a song (or beating your prior best star rating) earns 100%;
            // ordinary repeat plays earn 60% so exploring new songs & harder difficulties pays best.
            bool improvedOrFirst = priorBestStarsOnSong == 0 || maxStarsThisRun > priorBestStarsOnSong;
            if (!improvedOrFirst)
            {
                total *= 0.60;
            }

            return Math.Max(10, (long) Math.Round(total / 5.0) * 5);
        }

        private static double BaseForStars(int stars) => stars switch
        {
            <= 0 => 10.0,
            1    => 25.0,
            2    => 50.0,
            3    => 100.0,
            4    => 175.0,
            5    => 275.0,
            _    => 400.0, // Gold Stars (6)
        };

        private static double MultiplierForDifficulty(Difficulty difficulty) => difficulty switch
        {
            Difficulty.Beginner   => 0.50,
            Difficulty.Easy       => 0.75,
            Difficulty.Medium     => 1.00,
            Difficulty.Hard       => 1.35,
            Difficulty.Expert     => 1.75,
            Difficulty.ExpertPlus => 1.85,
            _                     => 1.00,
        };
    }
}
