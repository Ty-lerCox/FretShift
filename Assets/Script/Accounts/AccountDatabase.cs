#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SQLite;
using YARG.Core;
using YARG.Tour;

namespace YARG.Accounts
{
    /// <summary>
    /// Thread-safe SQLite store (<c>accounts.db</c>) for player accounts, instrument profile links,
    /// currency ledgers, cross-instrument completion history, achievements, and unlocks.
    /// Kept separate from <c>scores.db</c> so upstream schema migrations never collide.
    /// </summary>
    public sealed class AccountDatabase : IDisposable
    {
        private readonly object _lock = new();
        private readonly SQLiteConnection _db;
        private bool _disposed;

        public AccountDatabase(string path)
        {
            _db = new SQLiteConnection(path);
            _db.CreateTable<PlayerAccountRecord>();
            _db.CreateTable<AccountProfileLinkRecord>();
            _db.CreateTable<CurrencyLedgerRecord>();
            _db.CreateTable<AccountSongCompletionRecord>();
            _db.CreateTable<AccountAchievementRecord>();
            _db.CreateTable<AccountUnlockRecord>();
            _db.CreateTable<BandRecord>();
            _db.CreateTable<BandMemberRecord>();
            _db.CreateTable<BandSongRunRecord>();
            _db.CreateTable<BandGigCompletionRecord>();
            _db.CreateTable<BandCompletedTourRecord>();
            _db.CreateTable<AccountTourUnlockRecord>();
            _db.CreateTable<AccountMetaRecord>();

            EnsureAdditiveMigrations();

            _db.Execute(
                @"CREATE UNIQUE INDEX IF NOT EXISTS UX_AccountAchievements_Account_Ach
                  ON AccountAchievements(AccountId, AchievementId)");
            _db.Execute(
                @"CREATE UNIQUE INDEX IF NOT EXISTS UX_AccountUnlocks_Account_Cat_Item
                  ON AccountUnlocks(AccountId, Category, ItemId)");
            _db.Execute(
                @"CREATE INDEX IF NOT EXISTS IX_AccountSongCompletions_Account_Song
                  ON AccountSongCompletions(AccountId, SongHash)");
            _db.Execute(
                @"CREATE UNIQUE INDEX IF NOT EXISTS UX_BandMembers_Band_Account
                  ON BandMembers(BandId, AccountId)");
            _db.Execute(
                @"CREATE INDEX IF NOT EXISTS IX_BandSongRuns_Band
                  ON BandSongRuns(BandId, CompletedAt)");
            _db.Execute(
                @"CREATE INDEX IF NOT EXISTS IX_BandGigCompletions_Band
                  ON BandGigCompletions(BandId, CompletedAt)");
            _db.Execute(
                @"CREATE UNIQUE INDEX IF NOT EXISTS UX_BandCompletedTours_Band_Tour
                  ON BandCompletedTours(BandId, TourId)");
            _db.Execute(
                @"CREATE UNIQUE INDEX IF NOT EXISTS UX_AccountTourUnlocks_Acc_Tour
                  ON AccountTourUnlocks(AccountId, TourId)");
        }

        public List<PlayerAccountRecord> GetAllAccounts()
        {
            lock (_lock)
            {
                return _db.Table<PlayerAccountRecord>()
                    .OrderBy(a => a.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
        }

        public PlayerAccountRecord? GetAccount(Guid accountId)
        {
            if (accountId == Guid.Empty)
            {
                return null;
            }

            lock (_lock)
            {
                return _db.Find<PlayerAccountRecord>(accountId);
            }
        }

        public PlayerAccountRecord CreateAccount(string displayName)
        {
            string cleanName = SanitizeName(displayName);
            lock (_lock)
            {
                var now = DateTime.UtcNow;
                var record = new PlayerAccountRecord
                {
                    Id = Guid.NewGuid(),
                    DisplayName = cleanName,
                    CurrencyBalance = 0,
                    LifetimeCurrencyEarned = 0,
                    TotalFans = 0,
                    CreatedAt = now,
                    LastPlayedAt = now,
                };
                _db.Insert(record);
                return record;
            }
        }

        public bool RenameAccount(Guid accountId, string newName)
        {
            string cleanName = SanitizeName(newName);
            if (string.IsNullOrWhiteSpace(cleanName))
            {
                return false;
            }

            lock (_lock)
            {
                var account = _db.Find<PlayerAccountRecord>(accountId);
                if (account == null)
                {
                    return false;
                }

                account.DisplayName = cleanName;
                _db.Update(account);
                return true;
            }
        }

        public Guid? GetDefaultAccountIdForProfile(Guid profileId)
        {
            if (profileId == Guid.Empty)
            {
                return null;
            }

            lock (_lock)
            {
                var link = _db.Find<AccountProfileLinkRecord>(profileId);
                if (link == null)
                {
                    return null;
                }

                // Verify target account still exists
                return _db.Find<PlayerAccountRecord>(link.AccountId) != null
                    ? link.AccountId
                    : null;
            }
        }

        public void LinkProfileToAccount(Guid profileId, Guid accountId)
        {
            if (profileId == Guid.Empty || accountId == Guid.Empty)
            {
                return;
            }

            lock (_lock)
            {
                if (_db.Find<PlayerAccountRecord>(accountId) == null)
                {
                    return;
                }

                _db.InsertOrReplace(new AccountProfileLinkRecord
                {
                    ProfileId = profileId,
                    AccountId = accountId,
                    LinkedAt = DateTime.UtcNow,
                });
            }
        }

        public void UnlinkProfile(Guid profileId)
        {
            if (profileId == Guid.Empty)
            {
                return;
            }

            lock (_lock)
            {
                _db.Delete<AccountProfileLinkRecord>(profileId);
            }
        }

        public List<Guid> GetLinkedProfileIds(Guid accountId)
        {
            lock (_lock)
            {
                return _db.Table<AccountProfileLinkRecord>()
                    .Where(l => l.AccountId == accountId)
                    .Select(l => l.ProfileId)
                    .ToList();
            }
        }

        public int GetBestStarsForSong(Guid accountId, string songHash)
        {
            if (accountId == Guid.Empty || string.IsNullOrEmpty(songHash))
            {
                return 0;
            }

            lock (_lock)
            {
                var rows = _db.Table<AccountSongCompletionRecord>()
                    .Where(c => c.AccountId == accountId && c.SongHash == songHash)
                    .ToList();
                return rows.Count == 0 ? 0 : rows.Max(r => r.Stars);
            }
        }

        public void RecordSongCompletion(AccountSongCompletionRecord record)
        {
            lock (_lock)
            {
                _db.RunInTransaction(() =>
                {
                    _db.Insert(record);
                    var account = _db.Find<PlayerAccountRecord>(record.AccountId);
                    if (account != null)
                    {
                        account.LastPlayedAt = record.CompletedAt;
                        _db.Update(account);
                    }
                });
            }
        }

        /// <summary>
        /// Credits or debits currency atomically and appends an entry to <see cref="CurrencyLedgerRecord"/>.
        /// Rejects spends that would drop balance below zero.
        /// </summary>
        public bool TryApplyCurrencyDelta(Guid accountId, long delta, string source, string referenceId,
            string description, out long newBalance)
        {
            newBalance = 0;
            if (accountId == Guid.Empty)
            {
                return false;
            }

            lock (_lock)
            {
                bool succeeded = false;
                long updatedBalance = 0;
                _db.RunInTransaction(() =>
                {
                    var account = _db.Find<PlayerAccountRecord>(accountId);
                    if (account == null)
                    {
                        return;
                    }

                    long candidate = account.CurrencyBalance + delta;
                    if (candidate < 0)
                    {
                        updatedBalance = account.CurrencyBalance;
                        return;
                    }

                    account.CurrencyBalance = candidate;
                    bool isRefund = string.Equals(source, "WagerRefund", StringComparison.OrdinalIgnoreCase);
                    if (delta > 0 && !isRefund)
                    {
                        account.LifetimeCurrencyEarned += delta;
                    }

                    account.LastPlayedAt = DateTime.UtcNow;
                    _db.Update(account);

                    if (delta != 0)
                    {
                        _db.Insert(new CurrencyLedgerRecord
                        {
                            AccountId = accountId,
                            Delta = delta,
                            BalanceAfter = candidate,
                            Source = source ?? string.Empty,
                            ReferenceId = referenceId ?? string.Empty,
                            Description = description ?? string.Empty,
                            Timestamp = DateTime.UtcNow,
                        });
                    }

                    updatedBalance = candidate;
                    succeeded = true;
                });

                newBalance = updatedBalance;
                return succeeded;
            }
        }

        public Dictionary<string, AccountAchievementRecord> GetUnlockedAchievements(Guid accountId)
        {
            lock (_lock)
            {
                var list = _db.Table<AccountAchievementRecord>()
                    .Where(a => a.AccountId == accountId)
                    .ToList();
                var map = new Dictionary<string, AccountAchievementRecord>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in list)
                {
                    map[item.AchievementId] = item;
                }
                return map;
            }
        }

        public int GetUnlockedAchievementCount(Guid accountId)
        {
            lock (_lock)
            {
                return _db.Table<AccountAchievementRecord>()
                    .Count(a => a.AccountId == accountId);
            }
        }

        /// <summary>
        /// Atomically records an achievement unlock if not already owned, and credits its currency reward.
        /// Returns true only on the first unlock.
        /// </summary>
        public bool TryUnlockAchievement(Guid accountId, string achievementId, string achievementName,
            long rewardCurrency, out long newBalance)
        {
            newBalance = 0;
            if (accountId == Guid.Empty || string.IsNullOrWhiteSpace(achievementId))
            {
                return false;
            }

            lock (_lock)
            {
                bool unlocked = false;
                long balance = 0;
                _db.RunInTransaction(() =>
                {
                    var account = _db.Find<PlayerAccountRecord>(accountId);
                    if (account == null)
                    {
                        return;
                    }

                    var existing = _db.Table<AccountAchievementRecord>()
                        .FirstOrDefault(a => a.AccountId == accountId && a.AchievementId == achievementId);
                    if (existing != null)
                    {
                        balance = account.CurrencyBalance;
                        return;
                    }

                    var now = DateTime.UtcNow;
                    _db.Insert(new AccountAchievementRecord
                    {
                        AccountId = accountId,
                        AchievementId = achievementId,
                        RewardCurrency = rewardCurrency,
                        UnlockedAt = now,
                    });

                    if (rewardCurrency > 0)
                    {
                        account.CurrencyBalance += rewardCurrency;
                        account.LifetimeCurrencyEarned += rewardCurrency;
                        account.LastPlayedAt = now;
                        _db.Update(account);

                        _db.Insert(new CurrencyLedgerRecord
                        {
                            AccountId = accountId,
                            Delta = rewardCurrency,
                            BalanceAfter = account.CurrencyBalance,
                            Source = "Achievement",
                            ReferenceId = achievementId,
                            Description = $"Achievement: {achievementName}",
                            Timestamp = now,
                        });
                    }

                    balance = account.CurrencyBalance;
                    unlocked = true;
                });

                newBalance = balance;
                return unlocked;
            }
        }

        public bool TryGrantUnlock(Guid accountId, string category, string itemId, long cost)
        {
            if (accountId == Guid.Empty || string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(itemId))
            {
                return false;
            }

            lock (_lock)
            {
                bool granted = false;
                _db.RunInTransaction(() =>
                {
                    var account = _db.Find<PlayerAccountRecord>(accountId);
                    if (account == null)
                    {
                        return;
                    }

                    var existing = _db.Table<AccountUnlockRecord>()
                        .FirstOrDefault(u => u.AccountId == accountId && u.Category == category && u.ItemId == itemId);
                    if (existing != null)
                    {
                        return;
                    }

                    if (cost > 0)
                    {
                        if (account.CurrencyBalance < cost)
                        {
                            return;
                        }

                        account.CurrencyBalance -= cost;
                        _db.Update(account);
                        _db.Insert(new CurrencyLedgerRecord
                        {
                            AccountId = accountId,
                            Delta = -cost,
                            BalanceAfter = account.CurrencyBalance,
                            Source = "Shop",
                            ReferenceId = $"{category}:{itemId}",
                            Description = $"Unlocked {category}: {itemId}",
                            Timestamp = DateTime.UtcNow,
                        });
                    }

                    _db.Insert(new AccountUnlockRecord
                    {
                        AccountId = accountId,
                        Category = category,
                        ItemId = itemId,
                        CostPaid = Math.Max(0, cost),
                        UnlockedAt = DateTime.UtcNow,
                    });
                    granted = true;
                });

                return granted;
            }
        }

        public List<AccountUnlockRecord> GetUnlocks(Guid accountId)
        {
            lock (_lock)
            {
                return _db.Table<AccountUnlockRecord>()
                    .Where(u => u.AccountId == accountId)
                    .ToList();
            }
        }

        public List<AccountUnlockRecord> GetOwnedBadges(Guid accountId)
        {
            lock (_lock)
            {
                return _db.Table<AccountUnlockRecord>()
                    .Where(u => u.AccountId == accountId && u.Category == "Badge")
                    .OrderByDescending(u => u.UnlockedAt)
                    .ToList();
            }
        }

        public bool OwnsUnlock(Guid accountId, string category, string itemId)
        {
            if (accountId == Guid.Empty || string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(itemId))
            {
                return false;
            }

            lock (_lock)
            {
                return _db.Table<AccountUnlockRecord>()
                    .FirstOrDefault(u => u.AccountId == accountId && u.Category == category && u.ItemId == itemId) != null;
            }
        }

        public bool SetEquippedBadge(Guid accountId, string? badgeId)
        {
            if (accountId == Guid.Empty)
            {
                return false;
            }

            string normalized = (badgeId ?? string.Empty).Trim();
            lock (_lock)
            {
                var account = _db.Find<PlayerAccountRecord>(accountId);
                if (account == null)
                {
                    return false;
                }

                if (normalized.Length > 0)
                {
                    var owned = _db.Table<AccountUnlockRecord>()
                        .FirstOrDefault(u => u.AccountId == accountId && u.Category == "Badge" && u.ItemId == normalized);
                    if (owned == null)
                    {
                        return false;
                    }
                }

                account.EquippedBadgeId = normalized;
                _db.Update(account);
                return true;
            }
        }

        private void EnsureAdditiveMigrations()
        {
            var columns = _db.GetTableInfo("PlayerAccounts");
            bool hasBadgeCol = columns.Any(c => string.Equals(c.Name, "EquippedBadgeId", StringComparison.OrdinalIgnoreCase));
            if (!hasBadgeCol)
            {
                _db.Execute("ALTER TABLE PlayerAccounts ADD COLUMN EquippedBadgeId TEXT NOT NULL DEFAULT ''");
            }
            else
            {
                // sqlite-net's CreateTable ADD COLUMN leaves pre-existing rows NULL; normalize cleanly
                _db.Execute("UPDATE PlayerAccounts SET EquippedBadgeId = '' WHERE EquippedBadgeId IS NULL");
            }

            bool hasForgeCol = columns.Any(c => string.Equals(c.Name, "ForgeTokens", StringComparison.OrdinalIgnoreCase));
            if (!hasForgeCol)
            {
                _db.Execute("ALTER TABLE PlayerAccounts ADD COLUMN ForgeTokens INTEGER NOT NULL DEFAULT 0");
            }
            else
            {
                _db.Execute("UPDATE PlayerAccounts SET ForgeTokens = 0 WHERE ForgeTokens IS NULL");
            }

            // Strictly additive Active Tour Commitment columns on Bands
            var bandColumns = _db.GetTableInfo("Bands");
            EnsureAdditiveTextColumn("Bands", bandColumns, "ActiveTourId");
            EnsureAdditiveTextColumn("Bands", bandColumns, "ActiveTourName");
            EnsureAdditiveTextColumn("Bands", bandColumns, "ActiveTourSnapshotJson");
        }

        private void EnsureAdditiveTextColumn(string tableName, List<SQLiteConnection.ColumnInfo> existingCols, string colName)
        {
            bool exists = existingCols.Any(c => string.Equals(c.Name, colName, StringComparison.OrdinalIgnoreCase));
            if (!exists)
            {
                _db.Execute($"ALTER TABLE {tableName} ADD COLUMN {colName} TEXT NOT NULL DEFAULT ''");
            }
            else
            {
                _db.Execute($"UPDATE {tableName} SET {colName} = '' WHERE {colName} IS NULL");
            }
        }

        public bool AddForgeTokens(Guid accountId, int delta, out int newTokenBalance)
        {
            newTokenBalance = 0;
            if (accountId == Guid.Empty)
            {
                return false;
            }

            lock (_lock)
            {
                bool ok = false;
                int updated = 0;
                _db.RunInTransaction(() =>
                {
                    var account = _db.Find<PlayerAccountRecord>(accountId);
                    if (account == null)
                    {
                        return;
                    }

                    int candidate = account.ForgeTokens + delta;
                    if (candidate < 0)
                    {
                        updated = account.ForgeTokens;
                        return;
                    }

                    account.ForgeTokens = candidate;
                    _db.Update(account);
                    updated = candidate;
                    ok = true;
                });
                newTokenBalance = updated;
                return ok;
            }
        }

        public Dictionary<string, int> GetSongPlayCountsForAccounts(IEnumerable<Guid> accountIds)
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var idSet = new HashSet<Guid>(accountIds.Where(id => id != Guid.Empty));
            if (idSet.Count == 0)
            {
                return counts;
            }

            lock (_lock)
            {
                var rows = _db.Table<AccountSongCompletionRecord>().ToList();
                var seenRunsBySong = new Dictionary<string, HashSet<Guid>>(StringComparer.OrdinalIgnoreCase);
                foreach (var row in rows)
                {
                    if (!idSet.Contains(row.AccountId) || string.IsNullOrEmpty(row.SongHash))
                    {
                        continue;
                    }

                    if (!seenRunsBySong.TryGetValue(row.SongHash, out var runs))
                    {
                        runs = new HashSet<Guid>();
                        seenRunsBySong[row.SongHash] = runs;
                    }

                    runs.Add(row.RunId != Guid.Empty ? row.RunId : Guid.NewGuid());
                }

                foreach (var kv in seenRunsBySong)
                {
                    counts[kv.Key] = kv.Value.Count;
                }
            }

            return counts;
        }

        public BandRecord? RecordBandGigCompletion(
            Guid bandId,
            BandGigCompletionRecord gigRecord,
            int newEra,
            int newTransportTier)
        {
            if (bandId == Guid.Empty)
            {
                return null;
            }

            lock (_lock)
            {
                BandRecord? updated = null;
                _db.RunInTransaction(() =>
                {
                    var band = _db.Find<BandRecord>(bandId);
                    if (band == null)
                    {
                        return;
                    }

                    if (gigRecord.Passed)
                    {
                        band.TotalFans += Math.Max(0, gigRecord.BonusFansPaid);
                        band.TotalGigsCompleted += 1;
                        band.CurrentEra = Math.Max(band.CurrentEra, newEra);
                        band.TransportTier = Math.Max(band.TransportTier, newTransportTier);
                    }

                    band.LastPlayedAt = gigRecord.CompletedAt;
                    _db.Update(band);
                    _db.Insert(gigRecord);
                    updated = band;
                });
                return updated;
            }
        }

        public List<BandGigCompletionRecord> GetBandGigCompletions(Guid bandId, int limit = 50)
        {
            if (bandId == Guid.Empty)
            {
                return new List<BandGigCompletionRecord>();
            }

            lock (_lock)
            {
                return _db.Table<BandGigCompletionRecord>()
                    .Where(g => g.BandId == bandId)
                    .OrderByDescending(g => g.Id)
                    .Take(limit)
                    .ToList();
            }
        }

        public HashSet<string> GetPassedGigIds(Guid bandId)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (bandId == Guid.Empty)
            {
                return set;
            }

            lock (_lock)
            {
                var passed = _db.Table<BandGigCompletionRecord>()
                    .Where(g => g.BandId == bandId && g.Passed)
                    .ToList();
                foreach (var item in passed)
                {
                    set.Add(item.GigId);
                }
            }

            return set;
        }

        // ---- Active Tour Commitment & Completed Tour History ----

        public bool CommitBandToTour(Guid bandId, string tourId, string tourName, string snapshotJson)
        {
            if (bandId == Guid.Empty || string.IsNullOrWhiteSpace(tourId))
            {
                return false;
            }

            lock (_lock)
            {
                var band = _db.Find<BandRecord>(bandId);
                if (band == null)
                {
                    return false;
                }

                band.ActiveTourId = tourId.Trim();
                band.ActiveTourName = (tourName ?? tourId).Trim();
                band.ActiveTourSnapshotJson = snapshotJson ?? string.Empty;
                band.LastPlayedAt = DateTime.UtcNow;
                _db.Update(band);
                return true;
            }
        }

        public bool AbandonBandActiveTour(Guid bandId)
        {
            if (bandId == Guid.Empty)
            {
                return false;
            }

            lock (_lock)
            {
                var band = _db.Find<BandRecord>(bandId);
                if (band == null)
                {
                    return false;
                }

                band.ActiveTourId = string.Empty;
                band.ActiveTourName = string.Empty;
                band.ActiveTourSnapshotJson = string.Empty;
                _db.Update(band);
                return true;
            }
        }

        public BandRecord? RecordBandTourCompletion(
            Guid bandId,
            string tourId,
            string tourName,
            string tourCategory,
            int gigsCompleted,
            int totalGigs,
            long bonusCashPerAccount,
            long bonusFans,
            int bonusForgeTokens,
            IReadOnlyCollection<Guid>? participatingAccountIds)
        {
            if (bandId == Guid.Empty || string.IsNullOrWhiteSpace(tourId))
            {
                return null;
            }

            string cleanTourId = tourId.Trim();
            string cleanTourName = string.IsNullOrWhiteSpace(tourName) ? cleanTourId : tourName.Trim();
            string cleanCat = (tourCategory ?? string.Empty).Trim();

            lock (_lock)
            {
                BandRecord? updated = null;
                var now = DateTime.UtcNow;

                _db.RunInTransaction(() =>
                {
                    var band = _db.Find<BandRecord>(bandId);
                    if (band == null)
                    {
                        return;
                    }

                    var existing = _db.Table<BandCompletedTourRecord>()
                        .FirstOrDefault(r => r.BandId == bandId && r.TourId == cleanTourId);
                    if (existing != null)
                    {
                        existing.TourName = cleanTourName;
                        existing.TourCategory = cleanCat;
                        existing.GigsCompleted = Math.Max(existing.GigsCompleted, gigsCompleted);
                        existing.TotalGigs = Math.Max(existing.TotalGigs, totalGigs);
                        existing.CompletedAt = now;
                        existing.TimesCompleted += 1;
                        _db.Update(existing);
                    }
                    else
                    {
                        _db.Insert(new BandCompletedTourRecord
                        {
                            BandId = bandId,
                            TourId = cleanTourId,
                            TourName = cleanTourName,
                            TourCategory = cleanCat,
                            GigsCompleted = gigsCompleted,
                            TotalGigs = totalGigs,
                            CompletedAt = now,
                            TimesCompleted = 1,
                        });
                    }

                    if (bonusFans > 0)
                    {
                        band.TotalFans += bonusFans;
                        var eraInfo = SplitCareerCalculator.GetEraForFans(band.TotalFans);
                        band.CurrentEra = Math.Max(band.CurrentEra, eraInfo.EraNumber);
                        band.TransportTier = Math.Max(band.TransportTier, eraInfo.TransportTier);
                    }

                    // Clear active tour commitment now that the band has finished this tour!
                    if (string.Equals(band.ActiveTourId, cleanTourId, StringComparison.OrdinalIgnoreCase))
                    {
                        band.ActiveTourId = string.Empty;
                        band.ActiveTourName = string.Empty;
                        band.ActiveTourSnapshotJson = string.Empty;
                    }

                    band.LastPlayedAt = now;
                    _db.Update(band);

                    if (participatingAccountIds != null)
                    {
                        foreach (var accountId in participatingAccountIds.Where(id => id != Guid.Empty).Distinct())
                        {
                            var acc = _db.Find<PlayerAccountRecord>(accountId);
                            if (acc == null) continue;

                            if (bonusCashPerAccount > 0)
                            {
                                acc.CurrencyBalance += bonusCashPerAccount;
                                acc.LifetimeCurrencyEarned += bonusCashPerAccount;
                                _db.Insert(new CurrencyLedgerRecord
                                {
                                    AccountId = accountId,
                                    Delta = bonusCashPerAccount,
                                    BalanceAfter = acc.CurrencyBalance,
                                    Source = "TourComplete",
                                    ReferenceId = cleanTourId,
                                    Description = $"Tour Completed: {cleanTourName}",
                                    Timestamp = now,
                                });
                            }

                            if (bonusForgeTokens > 0)
                            {
                                acc.ForgeTokens += bonusForgeTokens;
                            }

                            acc.LastPlayedAt = now;
                            _db.Update(acc);
                        }
                    }

                    updated = band;
                });

                return updated;
            }
        }

        public List<BandCompletedTourRecord> GetBandCompletedTours(Guid bandId)
        {
            if (bandId == Guid.Empty)
            {
                return new List<BandCompletedTourRecord>();
            }

            lock (_lock)
            {
                return _db.Table<BandCompletedTourRecord>()
                    .Where(t => t.BandId == bandId)
                    .OrderByDescending(t => t.CompletedAt)
                    .ToList();
            }
        }

        public HashSet<string> GetBandCompletedTourIds(Guid bandId)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (bandId == Guid.Empty)
            {
                return set;
            }

            lock (_lock)
            {
                var rows = _db.Table<BandCompletedTourRecord>()
                    .Where(t => t.BandId == bandId)
                    .ToList();
                foreach (var r in rows)
                {
                    if (!string.IsNullOrWhiteSpace(r.TourId))
                    {
                        set.Add(r.TourId.Trim());
                    }
                }
            }

            return set;
        }

        public bool IsTourCompletedByBand(Guid bandId, string? tourId)
        {
            if (bandId == Guid.Empty || tourId == null || string.IsNullOrWhiteSpace(tourId))
            {
                return false;
            }

            string clean = tourId.Trim();
            lock (_lock)
            {
                return _db.Table<BandCompletedTourRecord>()
                    .FirstOrDefault(t => t.BandId == bandId && t.TourId == clean) != null;
            }
        }

        // ---- Personal Account-Level Tour Unlock Credits (Online Guest & Solo Shop Parity) ----

        public bool RecordAccountTourUnlock(Guid accountId, string tourId, string tourName, string? shopTag)
        {
            if (accountId == Guid.Empty || string.IsNullOrWhiteSpace(tourId))
            {
                return false;
            }

            string cleanTourId = tourId.Trim();
            string cleanTourName = string.IsNullOrWhiteSpace(tourName) ? cleanTourId : tourName.Trim();
            string cleanTag = (shopTag ?? string.Empty).Trim();

            lock (_lock)
            {
                var existing = _db.Table<AccountTourUnlockRecord>()
                    .FirstOrDefault(r => r.AccountId == accountId && r.TourId == cleanTourId);
                if (existing != null)
                {
                    if (string.IsNullOrWhiteSpace(existing.ShopTag) && !string.IsNullOrWhiteSpace(cleanTag))
                    {
                        existing.ShopTag = cleanTag;
                        _db.Update(existing);
                    }
                    return true;
                }

                _db.Insert(new AccountTourUnlockRecord
                {
                    AccountId = accountId,
                    TourId = cleanTourId,
                    TourName = cleanTourName,
                    ShopTag = cleanTag,
                    UnlockedAt = DateTime.UtcNow,
                });
                return true;
            }
        }

        public HashSet<string> GetAccountCompletedTourIds(Guid accountId)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (accountId == Guid.Empty)
            {
                return set;
            }

            lock (_lock)
            {
                var rows = _db.Table<AccountTourUnlockRecord>()
                    .Where(r => r.AccountId == accountId)
                    .ToList();
                foreach (var r in rows)
                {
                    if (!string.IsNullOrWhiteSpace(r.TourId))
                    {
                        set.Add(r.TourId.Trim());
                    }
                }
            }

            return set;
        }

        public HashSet<string> GetAccountUnlockedShopTags(Guid accountId)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (accountId == Guid.Empty)
            {
                return set;
            }

            lock (_lock)
            {
                var rows = _db.Table<AccountTourUnlockRecord>()
                    .Where(r => r.AccountId == accountId)
                    .ToList();
                foreach (var r in rows)
                {
                    if (!string.IsNullOrWhiteSpace(r.ShopTag))
                    {
                        set.Add(r.ShopTag.Trim());
                    }
                }
            }

            return set;
        }

        public List<CurrencyLedgerRecord> GetRecentLedger(Guid accountId, int limit = 20)
        {
            lock (_lock)
            {
                return _db.Table<CurrencyLedgerRecord>()
                    .Where(l => l.AccountId == accountId)
                    .OrderByDescending(l => l.Id)
                    .Take(limit)
                    .ToList();
            }
        }

        // ---- Band Entity & Meta CRUD ----

        public List<BandRecord> GetAllBands()
        {
            lock (_lock)
            {
                return _db.Table<BandRecord>()
                    .ToList()
                    .OrderByDescending(b => b.LastPlayedAt)
                    .ThenBy(b => b.BandName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
        }

        public BandRecord? GetBand(Guid bandId)
        {
            if (bandId == Guid.Empty)
            {
                return null;
            }

            lock (_lock)
            {
                return _db.Find<BandRecord>(bandId);
            }
        }

        public BandRecord CreateBand(string bandName)
        {
            string cleanName = SanitizeBandName(bandName);
            lock (_lock)
            {
                var now = DateTime.UtcNow;
                var band = new BandRecord
                {
                    Id = Guid.NewGuid(),
                    BandName = cleanName,
                    CurrentEra = 1,
                    TransportTier = 0,
                    TotalFans = 0,
                    ArenaXp = 0,
                    SessionProXp = 0,
                    TotalSongsPlayed = 0,
                    TotalGigsCompleted = 0,
                    CreatedAt = now,
                    LastPlayedAt = now,
                };
                _db.Insert(band);
                return band;
            }
        }

        public bool RenameBand(Guid bandId, string newName)
        {
            string cleanName = SanitizeBandName(newName);
            if (bandId == Guid.Empty || string.IsNullOrWhiteSpace(cleanName))
            {
                return false;
            }

            lock (_lock)
            {
                var band = _db.Find<BandRecord>(bandId);
                if (band == null)
                {
                    return false;
                }

                band.BandName = cleanName;
                _db.Update(band);
                return true;
            }
        }

        public Guid? GetActiveBandId()
        {
            lock (_lock)
            {
                var meta = _db.Find<AccountMetaRecord>("ActiveBandId");
                if (meta != null && Guid.TryParse(meta.Value, out var id) && _db.Find<BandRecord>(id) != null)
                {
                    return id;
                }

                var first = _db.Table<BandRecord>().FirstOrDefault();
                return first?.Id;
            }
        }

        public bool SetActiveBandId(Guid bandId)
        {
            if (bandId == Guid.Empty)
            {
                return false;
            }

            lock (_lock)
            {
                if (_db.Find<BandRecord>(bandId) == null)
                {
                    return false;
                }

                _db.InsertOrReplace(new AccountMetaRecord
                {
                    Key = "ActiveBandId",
                    Value = bandId.ToString("D"),
                });
                return true;
            }
        }

        public void EnsureBandMember(Guid bandId, Guid accountId, string roleLabel)
        {
            if (bandId == Guid.Empty || accountId == Guid.Empty)
            {
                return;
            }

            string cleanRole = string.IsNullOrWhiteSpace(roleLabel) ? "Member" : roleLabel.Trim();
            lock (_lock)
            {
                if (_db.Find<BandRecord>(bandId) == null || _db.Find<PlayerAccountRecord>(accountId) == null)
                {
                    return;
                }

                var existing = _db.Table<BandMemberRecord>()
                    .FirstOrDefault(m => m.BandId == bandId && m.AccountId == accountId);
                if (existing == null)
                {
                    _db.Insert(new BandMemberRecord
                    {
                        BandId = bandId,
                        AccountId = accountId,
                        RoleLabel = cleanRole,
                        JoinedAt = DateTime.UtcNow,
                    });
                }
                else if (!string.Equals(existing.RoleLabel, cleanRole, StringComparison.OrdinalIgnoreCase))
                {
                    // If a member plays a different role than before, promote label cleanly (or combine)
                    if (existing.RoleLabel == "Member")
                    {
                        existing.RoleLabel = cleanRole;
                    }
                    else if (!existing.RoleLabel.Contains(cleanRole, StringComparison.OrdinalIgnoreCase))
                    {
                        existing.RoleLabel = existing.RoleLabel.Contains("/")
                            ? "Multi-Instrument"
                            : $"{existing.RoleLabel} / {cleanRole}";
                    }
                    _db.Update(existing);
                }
            }
        }

        public List<BandMemberView> GetBandMembers(Guid bandId)
        {
            if (bandId == Guid.Empty)
            {
                return new List<BandMemberView>();
            }

            lock (_lock)
            {
                var links = _db.Table<BandMemberRecord>()
                    .Where(m => m.BandId == bandId)
                    .OrderBy(m => m.JoinedAt)
                    .ToList();

                var views = new List<BandMemberView>(links.Count);
                foreach (var link in links)
                {
                    var acc = _db.Find<PlayerAccountRecord>(link.AccountId);
                    if (acc == null)
                    {
                        continue;
                    }

                    views.Add(new BandMemberView
                    {
                        AccountId = acc.Id,
                        DisplayName = acc.DisplayName,
                        EquippedBadgeId = acc.EquippedBadgeId ?? string.Empty,
                        RoleLabel = link.RoleLabel,
                        JoinedAt = link.JoinedAt,
                    });
                }
                return views;
            }
        }

        public List<BandSongRunRecord> GetRecentBandRuns(Guid bandId, int limit = 20)
        {
            if (bandId == Guid.Empty)
            {
                return new List<BandSongRunRecord>();
            }

            lock (_lock)
            {
                return _db.Table<BandSongRunRecord>()
                    .Where(r => r.BandId == bandId)
                    .OrderByDescending(r => r.Id)
                    .Take(limit)
                    .ToList();
            }
        }

        public BandRecord? ApplyBandRunProgression(
            Guid bandId,
            BandSongRunRecord runRecord,
            int newEra,
            int newTransportTier)
        {
            if (bandId == Guid.Empty)
            {
                return null;
            }

            lock (_lock)
            {
                BandRecord? updated = null;
                _db.RunInTransaction(() =>
                {
                    var band = _db.Find<BandRecord>(bandId);
                    if (band == null)
                    {
                        return;
                    }

                    band.TotalFans += Math.Max(0, runRecord.FansEarned);
                    band.ArenaXp += Math.Max(0, runRecord.ArenaXpEarned);
                    band.SessionProXp += Math.Max(0, runRecord.SessionProXpEarned);
                    band.TotalSongsPlayed += 1;
                    band.CurrentEra = Math.Max(band.CurrentEra, newEra);
                    band.TransportTier = Math.Max(band.TransportTier, newTransportTier);
                    band.LastPlayedAt = runRecord.CompletedAt;

                    _db.Update(band);
                    _db.Insert(runRecord);
                    updated = band;
                });
                return updated;
            }
        }

        private static string SanitizeBandName(string? name)
        {
            string trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length > 36)
            {
                trimmed = trimmed.Substring(0, 36).Trim();
            }
            return trimmed.Length > 0 ? trimmed : "The House Band";
        }

        public AccountAggregateStats ComputeAggregateStats(Guid accountId)
        {
            lock (_lock)
            {
                var account = _db.Find<PlayerAccountRecord>(accountId);
                var completions = _db.Table<AccountSongCompletionRecord>()
                    .Where(c => c.AccountId == accountId)
                    .ToList();
                int unlocks = _db.Table<AccountUnlockRecord>().Count(u => u.AccountId == accountId && u.CostPaid > 0);
                int achievements = _db.Table<AccountAchievementRecord>().Count(a => a.AccountId == accountId);

                var stats = new AccountAggregateStats
                {
                    AccountId = accountId,
                    CurrencyBalance = account?.CurrencyBalance ?? 0,
                    LifetimeCurrencyEarned = account?.LifetimeCurrencyEarned ?? 0,
                    TotalFans = account?.TotalFans ?? 0,
                    UnlockedItemsCount = unlocks,
                    UnlockedAchievementsCount = achievements,
                };

                if (completions.Count == 0)
                {
                    return stats;
                }

                var distinctRuns = new HashSet<Guid>();
                var bestStarsBySong = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var fcSongs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var c in completions)
                {
                    distinctRuns.Add(c.RunId != Guid.Empty ? c.RunId : Guid.NewGuid());

                    if (!bestStarsBySong.TryGetValue(c.SongHash, out int prevStars) || c.Stars > prevStars)
                    {
                        bestStarsBySong[c.SongHash] = c.Stars;
                    }

                    if (c.IsFc)
                    {
                        fcSongs.Add(c.SongHash);
                    }

                    if (c.MaxCombo > stats.MaxNoteStreak)
                    {
                        stats.MaxNoteStreak = c.MaxCombo;
                    }

                    if (c.Score > stats.BestSongScore)
                    {
                        stats.BestSongScore = c.Score;
                    }

                    if (c.BandScore > stats.BestBandScore)
                    {
                        stats.BestBandScore = c.BandScore;
                    }

                    if (c.SetlistSongsCompleted > stats.MaxSetlistLength)
                    {
                        stats.MaxSetlistLength = c.SetlistSongsCompleted;
                    }

                    stats.TotalRevives += Math.Max(0, c.BandRevives);

                    var instrument = (Instrument) c.Instrument;
                    var mode = (GameMode) c.GameMode;
                    ClassifyInstrumentFamily(instrument, mode, stats);

                    var difficulty = (Difficulty) c.Difficulty;
                    if (c.Stars >= 5)
                    {
                        if (difficulty == Difficulty.Medium) stats.HasFiveStarMedium = true;
                        else if (difficulty == Difficulty.Hard) stats.HasFiveStarHard = true;
                        else if (difficulty is Difficulty.Expert or Difficulty.ExpertPlus) stats.HasFiveStarExpert = true;
                    }
                }

                stats.TotalSongsCompleted = distinctRuns.Count;
                stats.UniqueSongsCompleted = bestStarsBySong.Count;
                stats.TotalBestStars = bestStarsBySong.Values.Sum();
                stats.TotalGoldStarSongs = bestStarsBySong.Values.Count(s => s >= 6);
                stats.TotalFiveStarSongs = bestStarsBySong.Values.Count(s => s >= 5);
                stats.TotalFcSongs = fcSongs.Count;

                var (personalArenaXp, personalSessionXp) = SplitCareerCalculator.ComputePersonalSplitXp(completions);
                stats.PersonalArenaXp = personalArenaXp;
                stats.PersonalSessionProXp = personalSessionXp;

                return stats;
            }
        }

        private static void ClassifyInstrumentFamily(Instrument instrument, GameMode mode, AccountAggregateStats stats)
        {
            if (mode == GameMode.ProGuitar ||
                instrument is Instrument.ProGuitar_17Fret or Instrument.ProGuitar_22Fret or Instrument.ProBass_17Fret or Instrument.ProBass_22Fret)
            {
                stats.HasRealGuitar = true;
                if (instrument is Instrument.ProBass_17Fret or Instrument.ProBass_22Fret)
                {
                    stats.HasBass = true;
                }
                else
                {
                    stats.HasGuitar = true;
                }
                return;
            }

            switch (instrument)
            {
                case Instrument.FiveFretGuitar:
                case Instrument.SixFretGuitar:
                case Instrument.FiveFretRhythm:
                case Instrument.SixFretRhythm:
                case Instrument.FiveFretCoopGuitar:
                case Instrument.SixFretCoopGuitar:
                    stats.HasGuitar = true;
                    break;

                case Instrument.FiveFretBass:
                case Instrument.SixFretBass:
                    stats.HasBass = true;
                    break;

                case Instrument.FourLaneDrums:
                case Instrument.FiveLaneDrums:
                case Instrument.ProDrums:
                case Instrument.EliteDrums:
                    stats.HasDrums = true;
                    break;

                case Instrument.Vocals:
                case Instrument.Harmony:
                case Instrument.PartyVocals:
                    stats.HasVocals = true;
                    break;

                case Instrument.Keys:
                case Instrument.ProKeys:
                case Instrument.SixLaneKeys:
                    stats.HasKeys = true;
                    break;
            }
        }

        private static string SanitizeName(string? name)
        {
            string trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length > 32)
            {
                trimmed = trimmed.Substring(0, 32).Trim();
            }
            return trimmed.Length > 0 ? trimmed : "Player";
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            lock (_lock)
            {
                _db.Close();
                _db.Dispose();
            }
        }
    }
}
