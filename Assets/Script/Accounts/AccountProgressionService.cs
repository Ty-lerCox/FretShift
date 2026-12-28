#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace YARG.Accounts
{
    /// <summary>
    /// Pure C# song-completion progression pipeline: records completions per account,
    /// awards difficulty/star-scaled currency, and evaluates multi-pass achievement unlocks.
    /// Free of Unity dependencies so it can be exercised directly by headless unit tests.
    /// </summary>
    public static class AccountProgressionService
    {
        private const int MAX_ACHIEVEMENT_PASSES = 3;

        public static List<AccountRunRewards> ProcessSongCompletionWithBand(
            AccountDatabase db,
            AchievementEngine engine,
            AccountSongRunContext run,
            Guid? activeBandId,
            out BandRunProgressionResult? bandResult)
        {
            bandResult = null;
            var accountRewards = ProcessSongCompletion(db, engine, run);

            if (db == null || run == null || run.SongSpeed < 1.0f || !activeBandId.HasValue || activeBandId.Value == Guid.Empty)
            {
                return accountRewards;
            }

            var validSeats = run.Seats.Where(s => s.IsScoreValid).ToList();
            if (validSeats.Count == 0)
            {
                return accountRewards;
            }

            var bandBefore = db.GetBand(activeBandId.Value);
            if (bandBefore == null)
            {
                return accountRewards;
            }

            var (trackMode, fansEarned, arenaXp, sessionXp) = SplitCareerCalculator.ComputeRunBreakdown(run);
            if (fansEarned <= 0 && arenaXp <= 0 && sessionXp <= 0)
            {
                return accountRewards;
            }

            int prevEra = bandBefore.CurrentEra;
            var prevArenaRank = SplitCareerCalculator.GetArenaRank(bandBefore.ArenaXp);
            var prevSessionRank = SplitCareerCalculator.GetSessionProRank(bandBefore.SessionProXp);

            long newFans = bandBefore.TotalFans + fansEarned;
            var newEraInfo = SplitCareerCalculator.GetEraForFans(newFans);

            foreach (var seat in validSeats)
            {
                if (seat.AccountId != Guid.Empty)
                {
                    string role = SplitCareerCalculator.FormatRoleLabel(seat.Instrument, seat.GameMode);
                    db.EnsureBandMember(bandBefore.Id, seat.AccountId, role);
                }
            }

            var runRecord = new BandSongRunRecord
            {
                BandId = bandBefore.Id,
                RunId = run.RunId != Guid.Empty ? run.RunId : Guid.NewGuid(),
                GigId = string.Empty,
                SongHash = run.SongHash ?? string.Empty,
                SongName = string.IsNullOrWhiteSpace(run.SongName) ? "Song" : run.SongName,
                TrackMode = (int) trackMode,
                HumanBandSize = run.HumanBandSize,
                BandScore = run.BandScore,
                BandStars = Math.Clamp(run.BandStars, 0, 6),
                FansEarned = fansEarned,
                ArenaXpEarned = arenaXp,
                SessionProXpEarned = sessionXp,
                CompletedAt = DateTime.UtcNow,
            };

            var updated = db.ApplyBandRunProgression(
                bandBefore.Id,
                runRecord,
                newEraInfo.EraNumber,
                newEraInfo.TransportTier);

            if (updated != null)
            {
                var newArenaRank = SplitCareerCalculator.GetArenaRank(updated.ArenaXp);
                var newSessionRank = SplitCareerCalculator.GetSessionProRank(updated.SessionProXp);

                bandResult = new BandRunProgressionResult
                {
                    BandId = updated.Id,
                    BandName = updated.BandName,
                    TrackMode = trackMode,
                    FansEarned = fansEarned,
                    ArenaXpEarned = arenaXp,
                    SessionProXpEarned = sessionXp,
                    TotalFansAfter = updated.TotalFans,
                    PreviousEra = prevEra,
                    NewEra = updated.CurrentEra,
                    NewEraName = newEraInfo.EraName,
                    NewTransportName = newEraInfo.TransportName,
                    PreviousArenaRank = prevArenaRank.Rank,
                    NewArenaRank = newArenaRank.Rank,
                    ArenaRankTitle = newArenaRank.Title,
                    PreviousSessionProRank = prevSessionRank.Rank,
                    NewSessionProRank = newSessionRank.Rank,
                    SessionProRankTitle = newSessionRank.Title,
                };
            }

            return accountRewards;
        }

        public static List<AccountRunRewards> ProcessSongCompletion(
            AccountDatabase db,
            AchievementEngine engine,
            AccountSongRunContext run)
        {
            var results = new List<AccountRunRewards>();
            if (db == null || engine == null || run == null || run.Seats.Count == 0)
            {
                return results;
            }

            if (run.SongSpeed < 1.0f)
            {
                return results;
            }

            if (run.RunId == Guid.Empty)
            {
                run.RunId = Guid.NewGuid();
            }

            var seatsByAccount = run.Seats
                .Where(s => s.AccountId != Guid.Empty && s.IsScoreValid)
                .GroupBy(s => s.AccountId)
                .ToList();

            if (seatsByAccount.Count == 0)
            {
                return results;
            }

            var now = DateTime.UtcNow;
            string songTitle = string.IsNullOrWhiteSpace(run.SongName) ? "Song" : run.SongName;
            bool anyRunSeatHasRevives = run.Seats.Any(s => s.StarPowerRevives > 0);

            foreach (var group in seatsByAccount)
            {
                Guid accountId = group.Key;
                var account = db.GetAccount(accountId);
                if (account == null)
                {
                    continue;
                }

                var seats = group.ToList();
                string songHash = run.SongHash ?? string.Empty;
                int priorBestStars = db.GetBestStarsForSong(accountId, songHash);

                var payoutInputs = new List<SeatPayoutInput>(seats.Count);
                foreach (var seat in seats)
                {
                    payoutInputs.Add(new SeatPayoutInput(
                        seat.Instrument,
                        seat.GameMode,
                        seat.Difficulty,
                        seat.Stars,
                        seat.IsFc));
                }

                long songPayout = CurrencyPayoutCalculator.ComputeSongPayout(
                    payoutInputs,
                    run.HumanBandSize,
                    priorBestStars,
                    run.SongSpeed);

                bool dualWielding = seats.Count >= 2;
                for (int i = 0; i < seats.Count; i++)
                {
                    var seat = seats[i];
                    int recordedRevives = anyRunSeatHasRevives
                        ? Math.Max(0, seat.StarPowerRevives)
                        : (i == 0 ? Math.Max(0, run.BandRevives) : 0);
                    db.RecordSongCompletion(new AccountSongCompletionRecord
                    {
                        AccountId = accountId,
                        RunId = run.RunId,
                        SongHash = run.SongHash ?? string.Empty,
                        SongName = songTitle,
                        Instrument = (int) seat.Instrument,
                        GameMode = (int) seat.GameMode,
                        Difficulty = (int) seat.Difficulty,
                        Score = seat.Score,
                        BandScore = run.BandScore,
                        Stars = Math.Clamp(seat.Stars, 0, 6),
                        BandStars = Math.Clamp(run.BandStars, 0, 6),
                        Percent = seat.Percent,
                        MaxCombo = seat.MaxCombo,
                        IsFc = seat.IsFc,
                        HumanBandSize = run.HumanBandSize,
                        DualWielding = dualWielding,
                        BandRevives = recordedRevives,
                        SetlistSongsCompleted = Math.Max(0, run.SetlistSongsCompleted),
                        CompletedAt = now,
                    });
                }

                long balance = account.CurrencyBalance;
                long creditedSongPayout = 0;
                if (songPayout > 0 && db.TryApplyCurrencyDelta(
                    accountId,
                    songPayout,
                    "SongCompletion",
                    run.RunId.ToString(),
                    $"Completed {songTitle}",
                    out long postSongBalance))
                {
                    creditedSongPayout = songPayout;
                    balance = postSongBalance;
                }

                var rewards = new AccountRunRewards
                {
                    AccountId = accountId,
                    AccountName = account.DisplayName,
                    SongCurrencyEarned = creditedSongPayout,
                    NewBalance = balance,
                };

                // Re-evaluate up to MAX_ACHIEVEMENT_PASSES times so currency awarded by an achievement
                // immediately triggers LifetimeCurrency achievements like Making Bank.
                for (int pass = 0; pass < MAX_ACHIEVEMENT_PASSES; pass++)
                {
                    var stats = db.ComputeAggregateStats(accountId);
                    var alreadyUnlocked = db.GetUnlockedAchievements(accountId).Keys.ToList();
                    var newlySatisfied = engine.EvaluateNewUnlocks(stats, run, seats, alreadyUnlocked);

                    if (newlySatisfied.Count == 0)
                    {
                        break;
                    }

                    bool anyUnlockedThisPass = false;
                    foreach (var def in newlySatisfied)
                    {
                        if (db.TryUnlockAchievement(
                            accountId,
                            def.Id,
                            def.Name,
                            def.RewardCurrency,
                            out long postAchBalance))
                        {
                            anyUnlockedThisPass = true;
                            balance = postAchBalance;
                            rewards.AchievementCurrencyEarned += def.RewardCurrency;
                            rewards.NewlyUnlocked.Add(def);

                            GrantAchievementItemDrop(db, accountId, def, rewards);
                        }
                    }

                    if (!anyUnlockedThisPass)
                    {
                        break;
                    }
                }

                rewards.NewBalance = balance;
                results.Add(rewards);
            }

            return results;
        }

        /// <summary>
        /// Ensures any account that unlocked achievements before Milestone 2 receives newly attached
        /// item/badge drops without charging currency or double-paying achievement rewards.
        /// </summary>
        public static int BackfillAchievementUnlocks(AccountDatabase db, AchievementEngine engine, Guid accountId)
        {
            if (db == null || engine == null || accountId == Guid.Empty)
            {
                return 0;
            }

            var unlocked = db.GetUnlockedAchievements(accountId);
            if (unlocked.Count == 0)
            {
                return 0;
            }

            int granted = 0;
            foreach (var def in engine.Definitions)
            {
                if (!unlocked.ContainsKey(def.Id))
                {
                    continue;
                }

                if (def.RewardUnlockCategory == null || string.IsNullOrWhiteSpace(def.RewardUnlockCategory) ||
                    def.RewardUnlockItemId == null || string.IsNullOrWhiteSpace(def.RewardUnlockItemId))
                {
                    continue;
                }

                if (db.TryGrantUnlock(accountId, def.RewardUnlockCategory.Trim(), def.RewardUnlockItemId.Trim(), cost: 0))
                {
                    granted++;
                    if (string.Equals(def.RewardUnlockCategory, "Badge", StringComparison.OrdinalIgnoreCase))
                    {
                        var latest = db.GetAccount(accountId);
                        if (latest != null && string.IsNullOrWhiteSpace(latest.EquippedBadgeId))
                        {
                            db.SetEquippedBadge(accountId, def.RewardUnlockItemId.Trim());
                        }
                    }
                }
            }

            return granted;
        }

        private static void GrantAchievementItemDrop(
            AccountDatabase db,
            Guid accountId,
            AchievementDefinition def,
            AccountRunRewards rewards)
        {
            if (def.RewardUnlockCategory == null || string.IsNullOrWhiteSpace(def.RewardUnlockCategory) ||
                def.RewardUnlockItemId == null || string.IsNullOrWhiteSpace(def.RewardUnlockItemId))
            {
                return;
            }

            string category = def.RewardUnlockCategory.Trim();
            string itemId = def.RewardUnlockItemId.Trim();

            if (!db.TryGrantUnlock(accountId, category, itemId, cost: 0))
            {
                return;
            }

            rewards.NewlyGrantedUnlockIds.Add(itemId);

            if (string.Equals(category, "Badge", StringComparison.OrdinalIgnoreCase))
            {
                var latest = db.GetAccount(accountId);
                if (latest != null && string.IsNullOrWhiteSpace(latest.EquippedBadgeId))
                {
                    if (db.SetEquippedBadge(accountId, itemId))
                    {
                        rewards.AutoEquippedBadgeId = itemId;
                    }
                }
            }
        }
    }
}
