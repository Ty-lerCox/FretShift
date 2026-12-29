#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using YARG.Accounts;
using YARG.Core.Networking.Protocol;
using YARG.Tour;

namespace YARG.Online
{
    /// <summary>
    /// Pure-C# bridge translating authoritative Online Co-Op Song/Gig packets into strictly localized
    /// accounts.db persistence:
    /// - Host settles authoritative Band progression + Host's local PlayerAccounts (remote seats use AccountId = Guid.Empty).
    /// - Clients settle ONLY their own local PlayerAccounts (zero foreign Band/BandMember/BandGig rows written locally).
    /// - Wager refunds restore CurrencyBalance without inflating LifetimeCurrencyEarned.
    /// </summary>
    public static class OnlineProgressionSettlement
    {
        public static NetworkBandSnapshotPacket BuildBandSnapshot(
            AccountDatabase db,
            Guid bandId,
            string founderDisplayName,
            TourGigDefinition? activeGig = null,
            int activeGigSongIndex = 0,
            IReadOnlyList<YARG.Core.Song.HashWrapper>? rolledSetlistHashes = null,
            TourCatalog? tourCatalog = null)
        {
            var band = db.GetBand(bandId);
            var passed = band != null ? db.GetPassedGigIds(band.Id) : new HashSet<string>();
            var completedTourIds = band != null ? db.GetBandCompletedTourIds(band.Id) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var completedTourTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string activeTourTag = string.Empty;
            bool activeTourIsDynamic = false;

            if (band != null)
            {
                if (!string.IsNullOrWhiteSpace(band.ActiveTourId))
                {
                    var fromCatalog = tourCatalog?.GetTour(band.ActiveTourId);
                    var resolvedActive = fromCatalog ?? TourProgressionService.TryRestoreActiveTour(band, tourCatalog);
                    if (resolvedActive != null)
                    {
                        activeTourTag = !string.IsNullOrWhiteSpace(resolvedActive.UnlockShopTag)
                            ? resolvedActive.UnlockShopTag!
                            : (resolvedActive.Tags.Count > 0 ? resolvedActive.Tags[0] : string.Empty);
                        activeTourIsDynamic = fromCatalog == null && !string.IsNullOrWhiteSpace(band.ActiveTourSnapshotJson);
                    }
                }

                foreach (var tid in completedTourIds)
                {
                    var ct = tourCatalog?.GetTour(tid);
                    if (ct != null)
                    {
                        if (!string.IsNullOrWhiteSpace(ct.UnlockShopTag)) completedTourTags.Add(ct.UnlockShopTag!);
                        for (int i = 0; i < ct.Tags.Count; i++)
                        {
                            if (!string.IsNullOrWhiteSpace(ct.Tags[i])) completedTourTags.Add(ct.Tags[i]);
                        }
                    }
                }
            }

            var snap = new NetworkBandSnapshotPacket
            {
                BandId = band?.Id ?? Guid.Empty,
                BandName = band?.BandName ?? "Online Band",
                FounderDisplayName = string.IsNullOrWhiteSpace(founderDisplayName) ? "Host" : founderDisplayName,
                CurrentEra = band?.CurrentEra ?? 1,
                TransportTier = band?.TransportTier ?? 0,
                TotalFans = band?.TotalFans ?? 0,
                ArenaXp = band?.ArenaXp ?? 0,
                SessionProXp = band?.SessionProXp ?? 0,
                TotalSongsPlayed = band?.TotalSongsPlayed ?? 0,
                TotalGigsCompleted = band?.TotalGigsCompleted ?? 0,
                PassedGigIds = passed.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList(),
                ActiveTourId = band?.ActiveTourId ?? string.Empty,
                ActiveTourName = band?.ActiveTourName ?? string.Empty,
                ActiveTourTag = activeTourTag,
                ActiveTourIsDynamic = activeTourIsDynamic,
                CompletedTourIds = completedTourIds.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList(),
                CompletedTourTags = completedTourTags.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList(),
            };

            if (activeGig != null)
            {
                snap.ActiveGigId = activeGig.Id;
                snap.ActiveGigName = activeGig.Name;
                snap.ActiveVenueId = activeGig.VenueId;
                snap.ActiveGigIsWager = activeGig.IsWager;
                snap.ActiveGigWagerBuyIn = activeGig.WagerBuyIn;
                snap.ActiveGigBonusCash = activeGig.BonusCash;
                snap.ActiveGigBonusFans = activeGig.BonusFans;
                snap.ActiveGigForgeTokens = activeGig.ForgeTokenReward;
                snap.ActiveGigSongIndex = Math.Max(0, activeGigSongIndex);
                snap.ActiveGigTotalSongs = rolledSetlistHashes?.Count ?? activeGig.Slots.Count;

                byte modMask = 0;
                for (int i = 0; i < activeGig.Modifiers.Count; i++)
                {
                    int bit = (int) activeGig.Modifiers[i];
                    if (bit >= 0 && bit < 8) modMask |= (byte) (1 << bit);
                }

                snap.ActiveGigModifiersMask = modMask;
                if (rolledSetlistHashes != null)
                {
                    for (int i = 0; i < rolledSetlistHashes.Count; i++) snap.RolledSetlistHashes.Add(rolledSetlistHashes[i]);
                }
            }

            return snap;
        }

        public static List<AccountRunRewards> SettleHostOnlineSong(
            AccountDatabase db,
            AchievementEngine engine,
            Guid hostBandId,
            SongOutcomePacket outcome,
            IReadOnlyDictionary<byte, Guid> hostLocalSeatToAccountId,
            float songSpeed,
            out BandRunProgressionResult? bandResult)
        {
            var ctx = new AccountSongRunContext
            {
                RunId = outcome.RunId != Guid.Empty ? outcome.RunId : Guid.NewGuid(),
                SongHash = outcome.SongHash.ToString(),
                SongName = outcome.SongName,
                SongSpeed = songSpeed,
                HumanBandSize = Math.Max(1, outcome.HumanBandSize),
                BandScore = outcome.BandScore,
                BandStars = outcome.BandStars,
                AllHumansFc = outcome.AllHumansFc,
                BandRevives = outcome.BandRevives,
                TotalUnisonPhrases = outcome.TotalUnisonPhrases,
                UnisonPhrasesHit = outcome.UnisonPhrasesHit,
                SetlistSongsCompleted = Math.Max(1, outcome.SetlistSongsCompleted),
            };

            for (int i = 0; i < outcome.AllSeatResults.Count; i++)
            {
                var s = outcome.AllSeatResults[i];
                // Only Host's own local seats map to Host's local PlayerAccounts.
                // Remote peers' seats pass Guid.Empty so remote AccountIds never pollute Host's accounts.db!
                Guid localAccId = hostLocalSeatToAccountId.TryGetValue(s.SeatId, out var mapped) ? mapped : Guid.Empty;
                ctx.Seats.Add(new AccountRunSeatSummary
                {
                    AccountId = localAccId,
                    ProfileId = Guid.Empty,
                    ProfileName = s.DisplayName,
                    Instrument = s.Instrument,
                    GameMode = s.GameMode,
                    Difficulty = s.Difficulty,
                    Score = s.PersonalScore,
                    Stars = s.Stars,
                    Percent = s.Percent,
                    MaxCombo = s.MaxCombo,
                    IsFc = s.IsFc,
                    StarPowerRevives = s.StarPowerRevives,
                    IsScoreValid = s.IsScoreValid,
                });
            }

            var rewards = AccountProgressionService.ProcessSongCompletionWithBand(
                db,
                engine,
                ctx,
                hostBandId != Guid.Empty ? hostBandId : (Guid?) null,
                out bandResult);

            if (bandResult != null)
            {
                outcome.HostFansEarned = bandResult.FansEarned;
                outcome.HostArenaXpEarned = bandResult.ArenaXpEarned;
                outcome.HostSessionProXpEarned = bandResult.SessionProXpEarned;
                outcome.HostNewEra = bandResult.NewEra;
            }

            return rewards;
        }

        public static List<AccountRunRewards> SettleClientOnlineSong(
            AccountDatabase db,
            AchievementEngine engine,
            SongOutcomePacket outcome,
            IReadOnlyDictionary<byte, Guid> clientLocalSeatToAccountId,
            float songSpeed)
        {
            var ctx = new AccountSongRunContext
            {
                RunId = outcome.RunId != Guid.Empty ? outcome.RunId : Guid.NewGuid(),
                SongHash = outcome.SongHash.ToString(),
                SongName = outcome.SongName,
                SongSpeed = songSpeed,
                HumanBandSize = Math.Max(1, outcome.HumanBandSize),
                BandScore = outcome.BandScore,
                BandStars = outcome.BandStars,
                AllHumansFc = outcome.AllHumansFc,
                BandRevives = outcome.BandRevives,
                TotalUnisonPhrases = outcome.TotalUnisonPhrases,
                UnisonPhrasesHit = outcome.UnisonPhrasesHit,
                SetlistSongsCompleted = Math.Max(1, outcome.SetlistSongsCompleted),
            };

            for (int i = 0; i < outcome.AllSeatResults.Count; i++)
            {
                var s = outcome.AllSeatResults[i];
                if (!clientLocalSeatToAccountId.TryGetValue(s.SeatId, out var localAccId) || localAccId == Guid.Empty)
                {
                    continue;
                }

                ctx.Seats.Add(new AccountRunSeatSummary
                {
                    AccountId = localAccId,
                    ProfileId = Guid.Empty,
                    ProfileName = s.DisplayName,
                    Instrument = s.Instrument,
                    GameMode = s.GameMode,
                    Difficulty = s.Difficulty,
                    Score = s.PersonalScore,
                    Stars = s.Stars,
                    Percent = s.Percent,
                    MaxCombo = s.MaxCombo,
                    IsFc = s.IsFc,
                    StarPowerRevives = s.StarPowerRevives,
                    IsScoreValid = s.IsScoreValid,
                });
            }

            if (ctx.Seats.Count == 0)
            {
                return new List<AccountRunRewards>();
            }

            // Personal Account path ONLY — strictly ZERO mutations to Client's local Bands tables!
            return AccountProgressionService.ProcessSongCompletion(db, engine, ctx);
        }

        public static TourGigResultPacket BuildTourGigResultPacket(
            TourGigDefinition gig,
            TourGigCompletionResult hostResult,
            bool aborted,
            int hostNewTransport)
        {
            long guestSessionCash = 0;
            int guestSessionTokens = 0;
            if (hostResult.Passed)
            {
                if (gig.IsWager)
                {
                    long netProfit = Math.Max(0, gig.BonusCash - gig.WagerBuyIn);
                    long rawCut = netProfit / 4;
                    guestSessionCash = Math.Max(50, ((rawCut + 2) / 5) * 5);
                    guestSessionTokens = gig.ForgeTokenReward > 0 ? 1 : 0;
                }
                else
                {
                    guestSessionCash = gig.BonusCash;
                    guestSessionTokens = gig.ForgeTokenReward;
                }
            }

            return new TourGigResultPacket
            {
                GigId = gig.Id,
                GigName = gig.Name,
                Passed = hostResult.Passed,
                Aborted = aborted,
                IsWager = gig.IsWager,
                WagerBuyIn = gig.WagerBuyIn,
                AverageStars = hostResult.AverageStars,
                AveragePercent = hostResult.AveragePercent,
                HostBonusCash = hostResult.BonusCashAwardedPerAccount,
                GuestSessionCutCash = guestSessionCash,
                BonusFans = hostResult.BonusFansAwarded,
                FullForgeTokensAwarded = hostResult.ForgeTokensAwarded,
                GuestSessionForgeTokens = guestSessionTokens,
                HostNewEra = hostResult.NewEra,
                HostNewTransport = hostNewTransport,
                TourCompleted = hostResult.TourCompleted,
                CompletedTourId = hostResult.CompletedTourId ?? string.Empty,
                CompletedTourName = hostResult.CompletedTourName ?? string.Empty,
                TourCompletionBonusCash = hostResult.TourCompletionBonusCash,
                TourCompletionBonusFans = hostResult.TourCompletionBonusFans,
                TourCompletionForgeTokens = hostResult.TourCompletionForgeTokens,
                UnlockedShopTag = hostResult.UnlockedShopTag ?? string.Empty,
            };
        }

        public static long SettleClientTourGigResult(
            AccountDatabase db,
            AchievementEngine achievements,
            TourGigResultPacket gigResult,
            IReadOnlyCollection<Guid> localParticipatingAccountIds,
            bool clientOptedIntoWagerMatch)
        {
            if (!gigResult.Passed)
            {
                return 0;
            }

            long cashPerAccount = gigResult.IsWager && !clientOptedIntoWagerMatch
                ? gigResult.GuestSessionCutCash
                : gigResult.HostBonusCash;

            int tokensPerAccount = gigResult.IsWager && !clientOptedIntoWagerMatch
                ? gigResult.GuestSessionForgeTokens
                : gigResult.FullForgeTokensAwarded;

            long tourBonusCash = gigResult.TourCompleted ? Math.Max(0, gigResult.TourCompletionBonusCash) : 0;
            int tourBonusTokens = gigResult.TourCompleted ? Math.Max(0, gigResult.TourCompletionForgeTokens) : 0;

            string source = gigResult.IsWager && clientOptedIntoWagerMatch ? "WagerWin" : "TourGig";
            string desc = gigResult.IsWager
                ? (clientOptedIntoWagerMatch ? $"Online Wager Win: {gigResult.GigName}" : $"Online Session Cut: {gigResult.GigName}")
                : $"Online Tour Clear: {gigResult.GigName}";

            var distinctAccounts = localParticipatingAccountIds
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToList();

            foreach (var accountId in distinctAccounts)
            {
                if (cashPerAccount > 0)
                {
                    db.TryApplyCurrencyDelta(accountId, cashPerAccount, source, gigResult.GigId, desc, out _);
                }

                if (tokensPerAccount > 0)
                {
                    db.AddForgeTokens(accountId, tokensPerAccount, out _);
                }

                if (gigResult.TourCompleted)
                {
                    if (tourBonusCash > 0)
                    {
                        db.TryApplyCurrencyDelta(
                            accountId,
                            tourBonusCash,
                            "TourComplete",
                            gigResult.CompletedTourId,
                            $"Online Tour Completed: {gigResult.CompletedTourName}",
                            out _);
                    }

                    if (tourBonusTokens > 0)
                    {
                        db.AddForgeTokens(accountId, tourBonusTokens, out _);
                    }

                    if (!string.IsNullOrWhiteSpace(gigResult.CompletedTourId))
                    {
                        db.RecordAccountTourUnlock(
                            accountId,
                            gigResult.CompletedTourId,
                            gigResult.CompletedTourName,
                            gigResult.UnlockedShopTag);
                    }
                }

                TourProgressionService.EvaluateCumulativeAchievements(db, achievements, accountId);
            }

            return cashPerAccount + tourBonusCash;
        }

        public static bool RefundGuestWagerEscrow(
            AccountDatabase db,
            Guid accountId,
            string gigId,
            string gigName,
            long escrowedBuyIn,
            string reason)
        {
            if (accountId == Guid.Empty || escrowedBuyIn <= 0)
            {
                return false;
            }

            return db.TryApplyCurrencyDelta(
                accountId,
                escrowedBuyIn,
                "WagerRefund",
                gigId ?? string.Empty,
                $"Wager Refund ({reason}): {gigName}",
                out _);
        }
    }
}
