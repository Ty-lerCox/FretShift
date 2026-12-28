#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SQLite;
using YARG.Core;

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
                    if (delta > 0)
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
