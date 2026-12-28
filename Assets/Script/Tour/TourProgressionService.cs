#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using YARG.Accounts;

namespace YARG.Tour
{
    /// <summary>
    /// Pure C# orchestration for Tour Gig completion payouts, Active Tour Commitment &amp; Completion,
    /// Promoter Wager buy-in escrows, and Tour-Gated Gear Shop purchases.
    /// Zero Unity dependencies so it runs directly inside headless unit tests.
    /// </summary>
    public static class TourProgressionService
    {
        public static bool CommitBandToTour(AccountDatabase db, Guid bandId, TourDefinition tour)
        {
            if (db == null || bandId == Guid.Empty || tour == null || string.IsNullOrWhiteSpace(tour.Id))
            {
                return false;
            }

            string snapshotJson = JsonConvert.SerializeObject(tour, Formatting.None);
            return db.CommitBandToTour(bandId, tour.Id, tour.Name, snapshotJson);
        }

        public static TourDefinition? TryRestoreActiveTour(BandRecord? band, TourCatalog? catalog = null)
        {
            if (band == null || string.IsNullOrWhiteSpace(band.ActiveTourId))
            {
                return null;
            }

            var fromCatalog = catalog?.GetTour(band.ActiveTourId);
            if (fromCatalog != null)
            {
                return fromCatalog;
            }

            if (!string.IsNullOrWhiteSpace(band.ActiveTourSnapshotJson))
            {
                try
                {
                    var restored = JsonConvert.DeserializeObject<TourDefinition>(band.ActiveTourSnapshotJson);
                    if (restored != null && !string.IsNullOrWhiteSpace(restored.Id))
                    {
                        return restored;
                    }
                }
                catch
                {
                    // Fall through to null if snapshot was corrupted
                }
            }

            return null;
        }
        public static bool TryEscrowWagerBuyIn(
            AccountDatabase db,
            Guid payerAccountId,
            TourGigDefinition gig,
            out string error)
        {
            error = string.Empty;
            if (db == null || gig == null || !gig.IsWager || gig.WagerBuyIn <= 0)
            {
                return true;
            }

            if (payerAccountId == Guid.Empty)
            {
                error = "Assign a Player Account to pay the Wager buy-in.";
                return false;
            }

            var account = db.GetAccount(payerAccountId);
            if (account == null)
            {
                error = "Selected Player Account was not found.";
                return false;
            }

            if (account.CurrencyBalance < gig.WagerBuyIn)
            {
                error = $"{account.DisplayName} needs ${gig.WagerBuyIn:N0} for the buy-in (Wallet: ${account.CurrencyBalance:N0}).";
                return false;
            }

            if (!db.TryApplyCurrencyDelta(
                payerAccountId,
                -gig.WagerBuyIn,
                "WagerBuyIn",
                gig.Id,
                $"Wager Buy-In: {gig.Name}",
                out _))
            {
                error = "Could not deduct Wager buy-in.";
                return false;
            }

            return true;
        }

        public static TourGigCompletionResult CompleteGig(
            AccountDatabase db,
            AchievementEngine achievements,
            Guid bandId,
            TourGigDefinition gig,
            IReadOnlyList<TourGigSongOutcome> outcomes,
            IReadOnlyCollection<Guid> participatingAccountIds,
            bool aborted = false,
            string? abortReason = null,
            TourDefinition? activeTour = null)
        {
            var bandBefore = db.GetBand(bandId);
            string bandName = bandBefore?.BandName ?? "Band";
            int prevEra = bandBefore?.CurrentEra ?? 1;

            bool passed;
            float avgStars;
            float avgPercent;
            string failureReason;

            if (aborted)
            {
                passed = false;
                avgStars = outcomes.Count > 0 ? (float) outcomes.Average(o => Math.Clamp(o.BandStars, 0, 6)) : 0f;
                avgPercent = outcomes.Count > 0 ? (float) outcomes.Average(o => Math.Clamp(o.AverageHumanPercent, 0f, 1f)) : 0f;
                failureReason = !string.IsNullOrWhiteSpace(abortReason) ? abortReason! : "Gig ended early.";
            }
            else
            {
                (passed, avgStars, avgPercent, failureReason) = TourSlotMatcher.EvaluateGigOutcomes(gig, outcomes);
            }

            long cashAwarded = passed ? Math.Max(0, gig.BonusCash) : 0;
            long fansAwarded = passed ? Math.Max(0, gig.BonusFans) : 0;
            int tokensAwarded = passed ? Math.Max(0, gig.ForgeTokenReward) : 0;

            var distinctAccounts = participatingAccountIds
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();

            if (passed)
            {
                foreach (var accountId in distinctAccounts)
                {
                    if (cashAwarded > 0)
                    {
                        db.TryApplyCurrencyDelta(
                            accountId,
                            cashAwarded,
                            gig.IsWager ? "WagerWin" : "TourGig",
                            gig.Id,
                            $"{(gig.IsWager ? "Wager Win" : "Gig Clear")}: {gig.Name}",
                            out _);
                    }

                    if (tokensAwarded > 0)
                    {
                        db.AddForgeTokens(accountId, tokensAwarded, out _);
                    }

                    // Re-evaluate cumulative achievements (e.g. Making Bank / High Roller after gig payout)
                    EvaluateCumulativeAchievements(db, achievements, accountId);
                }
            }

            long newTotalFans = (bandBefore?.TotalFans ?? 0) + fansAwarded;
            var newEraInfo = SplitCareerCalculator.GetEraForFans(newTotalFans);

            var gigRecord = new BandGigCompletionRecord
            {
                BandId = bandId,
                GigId = gig.Id,
                VenueId = gig.VenueId,
                EraNumber = gig.RequiredEra,
                GigName = gig.Name,
                IsWager = gig.IsWager,
                WagerBuyIn = gig.WagerBuyIn,
                Passed = passed,
                SongsCompleted = outcomes.Count,
                AverageStars = avgStars,
                AveragePercent = avgPercent,
                BonusCashPaid = cashAwarded,
                BonusFansPaid = fansAwarded,
                ForgeTokensAwarded = tokensAwarded,
                CompletedAt = DateTime.UtcNow,
            };

            var updatedBand = db.RecordBandGigCompletion(
                bandId,
                gigRecord,
                newEraInfo.EraNumber,
                newEraInfo.TransportTier);

            bool tourCompleted = false;
            string completedTourId = string.Empty;
            string completedTourName = string.Empty;
            long tourBonusCash = 0;
            long tourBonusFans = 0;
            int tourBonusTokens = 0;
            string? unlockedShopTag = null;

            // Auto-detect Whole-Tour Completion when all non-wager gigs of the Band's Active Tour are cleared!
            if (passed && !gig.IsWager)
            {
                var resolvedTour = activeTour ?? TryRestoreActiveTour(updatedBand ?? bandBefore);
                if (resolvedTour != null && !resolvedTour.IsWager && resolvedTour.Gigs.Count > 0)
                {
                    bool matchesActive = string.IsNullOrWhiteSpace(updatedBand?.ActiveTourId) ||
                        string.Equals(updatedBand!.ActiveTourId, resolvedTour.Id, StringComparison.OrdinalIgnoreCase);
                    bool gigBelongsToTour = resolvedTour.Gigs.Any(g =>
                        string.Equals(g.Id, gig.Id, StringComparison.OrdinalIgnoreCase));

                    if (matchesActive && gigBelongsToTour)
                    {
                        var passedIds = db.GetPassedGigIds(bandId);
                        var requiredTourGigs = resolvedTour.Gigs.Where(g => !g.IsWager).ToList();
                        int clearedInTour = requiredTourGigs.Count(g => passedIds.Contains(g.Id));

                        if (requiredTourGigs.Count > 0 && clearedInTour >= requiredTourGigs.Count)
                        {
                            tourCompleted = true;
                            completedTourId = resolvedTour.Id;
                            completedTourName = resolvedTour.Name;
                            tourBonusCash = Math.Max(0, resolvedTour.CompletionBonusCash);
                            tourBonusFans = Math.Max(0, resolvedTour.CompletionBonusFans);
                            tourBonusTokens = Math.Max(0, resolvedTour.CompletionForgeTokens);
                            unlockedShopTag = resolvedTour.UnlockShopTag;

                            updatedBand = db.RecordBandTourCompletion(
                                bandId,
                                resolvedTour.Id,
                                resolvedTour.Name,
                                resolvedTour.Category.ToString(),
                                clearedInTour,
                                requiredTourGigs.Count,
                                tourBonusCash,
                                tourBonusFans,
                                tourBonusTokens,
                                distinctAccounts) ?? updatedBand;

                            newEraInfo = SplitCareerCalculator.GetEraForFans(updatedBand?.TotalFans ?? newTotalFans);

                            foreach (var accountId in distinctAccounts)
                            {
                                EvaluateCumulativeAchievements(db, achievements, accountId);
                            }
                        }
                    }
                }
            }

            int finalEra = updatedBand?.CurrentEra ?? prevEra;
            return new TourGigCompletionResult
            {
                GigId = gig.Id,
                GigName = gig.Name,
                VenueName = gig.VenueName,
                BandName = bandName,
                Passed = passed,
                IsWager = gig.IsWager,
                WagerBuyIn = gig.WagerBuyIn,
                FailureReason = failureReason,
                SongsCompleted = outcomes.Count,
                AverageStars = avgStars,
                AveragePercent = avgPercent,
                BonusCashAwardedPerAccount = cashAwarded,
                BonusFansAwarded = fansAwarded,
                ForgeTokensAwarded = tokensAwarded,
                EraUpgraded = passed && finalEra > prevEra,
                NewEra = finalEra,
                NewEraName = newEraInfo.EraName,
                NewTransportName = newEraInfo.TransportName,
                TourCompleted = tourCompleted,
                CompletedTourId = completedTourId,
                CompletedTourName = completedTourName,
                TourCompletionBonusCash = tourBonusCash,
                TourCompletionBonusFans = tourBonusFans,
                TourCompletionForgeTokens = tourBonusTokens,
                UnlockedShopTag = unlockedShopTag,
            };
        }

        public static bool PurchaseShopItem(
            AccountDatabase db,
            AchievementEngine achievements,
            Guid accountId,
            int bandEra,
            ShopItemDefinition item,
            out string error,
            out List<AchievementDefinition> newlyUnlocked,
            BandRecord? band = null,
            string? activeTourTag = null,
            HashSet<string>? completedTourTags = null,
            IEnumerable<string>? extraCompletedTourIds = null)
        {
            error = string.Empty;
            newlyUnlocked = new List<AchievementDefinition>();

            if (db == null || accountId == Guid.Empty || item == null)
            {
                error = "Invalid account or shop item.";
                return false;
            }

            var account = db.GetAccount(accountId);
            if (account == null)
            {
                error = "Player Account not found.";
                return false;
            }

            if (item.UnlockScope != ShopUnlockScope.Core)
            {
                var completedIds = band != null
                    ? db.GetBandCompletedTourIds(band.Id)
                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var personalTourId in db.GetAccountCompletedTourIds(accountId))
                {
                    completedIds.Add(personalTourId);
                }
                if (extraCompletedTourIds != null)
                {
                    foreach (var extraId in extraCompletedTourIds)
                    {
                        if (!string.IsNullOrWhiteSpace(extraId)) completedIds.Add(extraId.Trim());
                    }
                }

                var mergedCompletedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (completedTourTags != null)
                {
                    foreach (var t in completedTourTags)
                    {
                        if (!string.IsNullOrWhiteSpace(t)) mergedCompletedTags.Add(t.Trim());
                    }
                }
                foreach (var personalTag in db.GetAccountUnlockedShopTags(accountId))
                {
                    mergedCompletedTags.Add(personalTag);
                }

                if (!ShopCatalog.IsItemUnlockedForBand(item, band, completedIds, activeTourTag, mergedCompletedTags, out string tourLock))
                {
                    error = tourLock;
                    return false;
                }
            }
            else if (bandEra < item.RequiredEra)
            {
                error = $"Requires Band Era {item.RequiredEra} (current Era {bandEra}).";
                return false;
            }

            if (db.OwnsUnlock(accountId, item.Category, item.Id))
            {
                error = "Item is already owned.";
                return false;
            }

            if (account.CurrencyBalance < item.Price)
            {
                error = $"Need ${item.Price:N0} (Wallet: ${account.CurrencyBalance:N0}).";
                return false;
            }

            if (!db.TryGrantUnlock(accountId, item.Category, item.Id, item.Price))
            {
                error = "Purchase failed.";
                return false;
            }

            newlyUnlocked = EvaluateCumulativeAchievements(db, achievements, accountId);
            return true;
        }

        public static List<AchievementDefinition> EvaluateCumulativeAchievements(
            AccountDatabase db,
            AchievementEngine achievements,
            Guid accountId)
        {
            var unlockedNow = new List<AchievementDefinition>();
            if (achievements == null)
            {
                return unlockedNow;
            }

            var emptySeats = Array.Empty<AccountRunSeatSummary>();
            for (int pass = 0; pass < 2; pass++)
            {
                var stats = db.ComputeAggregateStats(accountId);
                var existing = db.GetUnlockedAchievements(accountId).Keys.ToList();
                var newlySatisfied = achievements.EvaluateNewUnlocks(stats, null, emptySeats, existing);
                if (newlySatisfied.Count == 0)
                {
                    break;
                }

                bool any = false;
                foreach (var def in newlySatisfied)
                {
                    if (db.TryUnlockAchievement(accountId, def.Id, def.Name, def.RewardCurrency, out _))
                    {
                        any = true;
                        unlockedNow.Add(def);
                        if (def.RewardUnlockCategory != null && !string.IsNullOrWhiteSpace(def.RewardUnlockCategory) &&
                            def.RewardUnlockItemId != null && !string.IsNullOrWhiteSpace(def.RewardUnlockItemId))
                        {
                            db.TryGrantUnlock(accountId, def.RewardUnlockCategory.Trim(), def.RewardUnlockItemId.Trim(), cost: 0);
                        }
                    }
                }

                if (!any)
                {
                    break;
                }
            }

            return unlockedNow;
        }
    }
}
