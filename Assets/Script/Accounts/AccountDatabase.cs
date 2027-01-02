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
            _db.CreateTable<ForgedItemRecord>();
            _db.CreateTable<InstrumentRigRecord>();
            _db.CreateTable<AccountModePreferenceRecord>();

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
            _db.Execute(
                @"CREATE INDEX IF NOT EXISTS IX_ForgedItems_Account
                  ON ForgedItems(AccountId, ForgedAt)");
            _db.Execute(
                @"CREATE INDEX IF NOT EXISTS IX_AccountModePreferences_Account
                  ON AccountModePreferences(AccountId)");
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
                    VocalRangeMinMidi = VocalAutoFitCalculator.DEFAULT_MIN_MIDI,
                    VocalRangeMaxMidi = VocalAutoFitCalculator.DEFAULT_MAX_MIDI,
                    DefaultNoteSpeed = 6f,
                    DefaultHighwayLength = 1f,
                    CreatedAt = now,
                    LastPlayedAt = now,
                };
                record.ScorePlayerId = record.Id.ToString("D");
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
            if (ForgedItemRecord.TryParseEquippedBadgeKey(normalized, out Guid forgedBadgeId))
            {
                return SetForgedItemEquipped(accountId, forgedBadgeId, equipped: true);
            }

            lock (_lock)
            {
                bool ok = false;
                _db.RunInTransaction(() =>
                {
                    var account = _db.Find<PlayerAccountRecord>(accountId);
                    if (account == null)
                    {
                        return;
                    }

                    if (normalized.Length > 0)
                    {
                        var owned = _db.Table<AccountUnlockRecord>()
                            .FirstOrDefault(u => u.AccountId == accountId && u.Category == "Badge" && u.ItemId == normalized);
                        if (owned == null)
                        {
                            return;
                        }
                    }

                    // If switching away from an equipped 1-of-1 Forged Badge, unequip that forged badge cleanly
                    var forgedBadges = _db.Table<ForgedItemRecord>()
                        .Where(f => f.AccountId == accountId && f.IsEquipped && f.ItemType == ForgedItemTypes.Badge)
                        .ToList();
                    foreach (var fb in forgedBadges)
                    {
                        fb.IsEquipped = false;
                        _db.Update(fb);
                        if (string.Equals(account.EquippedForgedPerkId, fb.Id.ToString("D"), StringComparison.OrdinalIgnoreCase))
                        {
                            var nextEquipped = _db.Table<ForgedItemRecord>()
                                .FirstOrDefault(f => f.AccountId == accountId && f.IsEquipped && f.Id != fb.Id);
                            account.EquippedForgedPerkId = nextEquipped != null ? nextEquipped.Id.ToString("D") : string.Empty;
                        }
                    }

                    account.EquippedForgedBadgeId = string.Empty;
                    account.EquippedBadgeId = normalized;
                    _db.Update(account);
                    ok = true;
                });
                return ok;
            }
        }

        public bool SetVocalRange(Guid accountId, int minMidi, int maxMidi)
        {
            if (accountId == Guid.Empty)
            {
                return false;
            }

            var (normMin, normMax) = VocalAutoFitCalculator.NormalizeRange(minMidi, maxMidi);
            lock (_lock)
            {
                var account = _db.Find<PlayerAccountRecord>(accountId);
                if (account == null)
                {
                    return false;
                }

                account.VocalRangeMinMidi = normMin;
                account.VocalRangeMaxMidi = normMax;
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

            EnsureAdditiveIntColumn("PlayerAccounts", columns, "VocalRangeMinMidi", VocalAutoFitCalculator.DEFAULT_MIN_MIDI, minValidValue: 1);
            EnsureAdditiveIntColumn("PlayerAccounts", columns, "VocalRangeMaxMidi", VocalAutoFitCalculator.DEFAULT_MAX_MIDI, minValidValue: 1);

            // Milestone 6: Strictly additive Forged Gear equip slots on PlayerAccounts
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "EquippedForgedHighwayId");
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "EquippedForgedBadgeId");
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "EquippedForgedPerkId");

            // Unified Instruments & Players: Strictly additive human feel, cosmetic loadout & score identity
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "ScorePlayerId");
            EnsureAdditiveIntColumn("PlayerAccounts", columns, "LeftyFlip", 0);
            EnsureAdditiveRealColumn("PlayerAccounts", columns, "DefaultNoteSpeed", 6.0, minValidValue: 0.5);
            EnsureAdditiveRealColumn("PlayerAccounts", columns, "DefaultHighwayLength", 1.0, minValidValue: 0.1);
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "HighwayPresetId");
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "ColorProfileId");
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "CameraPresetId");
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "EnginePresetId");
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "ThemePresetId");
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "RockMeterPresetId");
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "CustomCharacter");
            EnsureAdditiveTextColumn("PlayerAccounts", columns, "CustomInstrumentsJson");

            var rigColumns = _db.GetTableInfo("InstrumentRigs");
            if (rigColumns.Count > 0)
            {
                EnsureAdditiveTextColumn("InstrumentRigs", rigColumns, "RigName");
                EnsureAdditiveTextColumn("InstrumentRigs", rigColumns, "LastKnownDeviceName");
                EnsureAdditiveTextColumn("InstrumentRigs", rigColumns, "RealGuitarInputValue");
                EnsureAdditiveIntColumn("InstrumentRigs", rigColumns, "RealGuitarWasapiChannel", 0);
                EnsureAdditiveIntColumn("InstrumentRigs", rigColumns, "RealGuitarMonitorEnabled", 0);
                EnsureAdditiveIntColumn("InstrumentRigs", rigColumns, "RealGuitarMonitorTone", 1);
                EnsureAdditiveIntColumn("InstrumentRigs", rigColumns, "HasCustomMicGate", 0);
                EnsureAdditiveRealColumn("InstrumentRigs", rigColumns, "MicGateDbfs", DualVocalsRules.DEFAULT_BLEED_GUARD_DBFS);
                EnsureAdditiveIntColumn("InstrumentRigs", rigColumns, "IsPinned", 1);
                EnsureAdditiveIntColumn("InstrumentRigs", rigColumns, "SortOrder", 0);
            }

            var modePrefColumns = _db.GetTableInfo("AccountModePreferences");
            if (modePrefColumns.Count > 0)
            {
                EnsureAdditiveIntColumn("AccountModePreferences", modePrefColumns, "PreferredDifficulty", (int) YARG.Core.Difficulty.Expert);
                EnsureAdditiveRealColumn("AccountModePreferences", modePrefColumns, "NoteSpeed", 6.0, minValidValue: 0.5);
                EnsureAdditiveIntColumn("AccountModePreferences", modePrefColumns, "VocalScrollSpeedMs", 2300, minValidValue: 1000);
                EnsureAdditiveRealColumn("AccountModePreferences", modePrefColumns, "HighwayLength", 1.0, minValidValue: 0.1);
                EnsureAdditiveIntColumn("AccountModePreferences", modePrefColumns, "StarPowerActivationType", 0);
                EnsureAdditiveIntColumn("AccountModePreferences", modePrefColumns, "HarmonyIndex", 0);
                EnsureAdditiveIntColumn("AccountModePreferences", modePrefColumns, "PartyVocalsChartPreference", 0);
            }

            // Strictly additive Active Tour Commitment columns on Bands
            var bandColumns = _db.GetTableInfo("Bands");
            EnsureAdditiveTextColumn("Bands", bandColumns, "ActiveTourId");
            EnsureAdditiveTextColumn("Bands", bandColumns, "ActiveTourName");
            EnsureAdditiveTextColumn("Bands", bandColumns, "ActiveTourSnapshotJson");

            // Ensure ForgedItems text columns have non-null defaults if upgraded across schema tweaks
            var forgedColumns = _db.GetTableInfo("ForgedItems");
            if (forgedColumns.Count > 0)
            {
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "ItemType");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "Title");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "LoreInscription");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "RarityTier");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "SeedJson");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "AssetRelativePath");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "PrimaryColorHex");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "AccentColorHex");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "Perk1Kind");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "Perk1Filter");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "Perk2Kind");
                EnsureAdditiveTextColumn("ForgedItems", forgedColumns, "Perk2Filter");
            }
        }

        private void EnsureAdditiveIntColumn(
            string tableName,
            List<SQLiteConnection.ColumnInfo> existingCols,
            string colName,
            int defaultValue,
            int? minValidValue = null)
        {
            bool exists = existingCols.Any(c => string.Equals(c.Name, colName, StringComparison.OrdinalIgnoreCase));
            if (!exists)
            {
                _db.Execute($"ALTER TABLE {tableName} ADD COLUMN {colName} INTEGER NOT NULL DEFAULT {defaultValue}");
            }
            else if (minValidValue.HasValue)
            {
                _db.Execute($"UPDATE {tableName} SET {colName} = {defaultValue} WHERE {colName} IS NULL OR {colName} < {minValidValue.Value}");
            }
            else
            {
                _db.Execute($"UPDATE {tableName} SET {colName} = {defaultValue} WHERE {colName} IS NULL");
            }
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

        private void EnsureAdditiveRealColumn(
            string tableName,
            List<SQLiteConnection.ColumnInfo> existingCols,
            string colName,
            double defaultValue,
            double? minValidValue = null)
        {
            bool exists = existingCols.Any(c => string.Equals(c.Name, colName, StringComparison.OrdinalIgnoreCase));
            string defaultSql = defaultValue.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
            if (!exists)
            {
                _db.Execute($"ALTER TABLE {tableName} ADD COLUMN {colName} REAL NOT NULL DEFAULT {defaultSql}");
            }
            else if (minValidValue.HasValue)
            {
                string minSql = minValidValue.Value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
                _db.Execute($"UPDATE {tableName} SET {colName} = {defaultSql} WHERE {colName} IS NULL OR {colName} < {minSql}");
            }
            else
            {
                _db.Execute($"UPDATE {tableName} SET {colName} = {defaultSql} WHERE {colName} IS NULL");
            }
        }

        // ---- Unified Instruments & Players CRUD ----

        public Guid GetEffectiveScorePlayerId(Guid accountId)
        {
            if (accountId == Guid.Empty)
            {
                return Guid.Empty;
            }

            lock (_lock)
            {
                var account = _db.Find<PlayerAccountRecord>(accountId);
                if (account == null)
                {
                    return accountId;
                }

                if (!string.IsNullOrWhiteSpace(account.ScorePlayerId) &&
                    Guid.TryParse(account.ScorePlayerId, out var parsed) &&
                    parsed != Guid.Empty)
                {
                    return parsed;
                }

                return account.Id;
            }
        }

        public bool UpdateAccountFeelAndPresets(Guid accountId, Action<PlayerAccountRecord> mutator)
        {
            if (accountId == Guid.Empty || mutator == null)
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

                mutator(account);
                _db.Update(account);
                return true;
            }
        }

        public List<InstrumentRigRecord> GetAllInstrumentRigs()
        {
            lock (_lock)
            {
                return _db.Table<InstrumentRigRecord>()
                    .ToList()
                    .OrderBy(r => r.SortOrder)
                    .ThenBy(r => r.RigName, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
        }

        public InstrumentRigRecord? GetInstrumentRig(Guid profileId)
        {
            if (profileId == Guid.Empty)
            {
                return null;
            }

            lock (_lock)
            {
                return _db.Find<InstrumentRigRecord>(profileId);
            }
        }

        public void UpsertInstrumentRig(InstrumentRigRecord rig)
        {
            if (rig == null || rig.ProfileId == Guid.Empty)
            {
                return;
            }

            rig.RigName = SanitizeName(rig.RigName);
            rig.UpdatedAt = DateTime.UtcNow;
            lock (_lock)
            {
                _db.InsertOrReplace(rig);
            }
        }

        public void DeleteInstrumentRig(Guid profileId)
        {
            if (profileId == Guid.Empty)
            {
                return;
            }

            lock (_lock)
            {
                _db.Delete<InstrumentRigRecord>(profileId);
            }
        }

        public bool UpdateRigLastAccount(Guid profileId, Guid accountId)
        {
            if (profileId == Guid.Empty)
            {
                return false;
            }

            lock (_lock)
            {
                var rig = _db.Find<InstrumentRigRecord>(profileId);
                if (rig == null)
                {
                    return false;
                }

                rig.LastAccountId = accountId;
                rig.UpdatedAt = DateTime.UtcNow;
                _db.Update(rig);
                return true;
            }
        }

        public bool UpdateRigDeviceName(Guid profileId, string? deviceName)
        {
            if (profileId == Guid.Empty || string.IsNullOrWhiteSpace(deviceName))
            {
                return false;
            }

            lock (_lock)
            {
                var rig = _db.Find<InstrumentRigRecord>(profileId);
                if (rig == null)
                {
                    return false;
                }

                string clean = deviceName!.Trim();
                if (string.Equals(rig.LastKnownDeviceName, clean, StringComparison.Ordinal))
                {
                    return false;
                }

                rig.LastKnownDeviceName = clean;
                rig.UpdatedAt = DateTime.UtcNow;
                _db.Update(rig);
                return true;
            }
        }

        public bool SetRigMicGate(Guid profileId, bool hasCustomGate, float gateDbfs)
        {
            if (profileId == Guid.Empty)
            {
                return false;
            }

            float clamped = DualVocalsRules.ClampBleedGuardDbfs(gateDbfs);
            lock (_lock)
            {
                var rig = _db.Find<InstrumentRigRecord>(profileId);
                if (rig == null)
                {
                    return false;
                }

                rig.HasCustomMicGate = hasCustomGate;
                rig.MicGateDbfs = clamped;
                rig.UpdatedAt = DateTime.UtcNow;
                _db.Update(rig);
                return true;
            }
        }

        public AccountModePreferenceRecord? GetModePreference(Guid accountId, InstrumentFamily family)
        {
            if (accountId == Guid.Empty)
            {
                return null;
            }

            string key = AccountModePreferenceRecord.BuildKey(accountId, family);
            lock (_lock)
            {
                return _db.Find<AccountModePreferenceRecord>(key);
            }
        }

        public List<AccountModePreferenceRecord> GetAllModePreferences(Guid accountId)
        {
            if (accountId == Guid.Empty)
            {
                return new List<AccountModePreferenceRecord>();
            }

            lock (_lock)
            {
                return _db.Table<AccountModePreferenceRecord>()
                    .Where(p => p.AccountId == accountId)
                    .OrderBy(p => p.InstrumentFamily)
                    .ToList();
            }
        }

        public void UpsertModePreference(AccountModePreferenceRecord pref)
        {
            if (pref == null || pref.AccountId == Guid.Empty)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(pref.PreferenceKey))
            {
                pref.PreferenceKey = AccountModePreferenceRecord.BuildKey(pref.AccountId, (InstrumentFamily) pref.InstrumentFamily);
            }
            pref.UpdatedAt = DateTime.UtcNow;

            lock (_lock)
            {
                _db.InsertOrReplace(pref);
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

        // ---- Milestone 6: 1-of-1 AI-Forged Signature Gear CRUD & AtomicEquip ----

        public string? GetMeta(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return null;
            }

            lock (_lock)
            {
                var rec = _db.Find<AccountMetaRecord>(key.Trim());
                return rec?.Value;
            }
        }

        public void SetMeta(string key, string? value)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return;
            }

            lock (_lock)
            {
                _db.InsertOrReplace(new AccountMetaRecord
                {
                    Key = key.Trim(),
                    Value = value ?? string.Empty,
                });
            }
        }

        public List<AccountSongCompletionRecord> GetRecentAccountSongCompletions(Guid accountId, int limit = 10)
        {
            if (accountId == Guid.Empty)
            {
                return new List<AccountSongCompletionRecord>();
            }

            lock (_lock)
            {
                return _db.Table<AccountSongCompletionRecord>()
                    .Where(c => c.AccountId == accountId)
                    .OrderByDescending(c => c.Id)
                    .Take(Math.Max(1, limit))
                    .ToList();
            }
        }

        public bool TryCommitForgedItem(
            Guid accountId,
            ForgedItemRecord item,
            int tokenCost,
            bool autoEquip,
            out int remainingTokens,
            out string error)
        {
            remainingTokens = 0;
            error = string.Empty;
            if (accountId == Guid.Empty || item == null)
            {
                error = "Invalid account or forged item.";
                return false;
            }

            int cost = Math.Max(0, tokenCost);
            lock (_lock)
            {
                bool succeeded = false;
                int finalTokens = 0;
                string failMsg = string.Empty;

                _db.RunInTransaction(() =>
                {
                    var account = _db.Find<PlayerAccountRecord>(accountId);
                    if (account == null)
                    {
                        failMsg = "Player Account was not found.";
                        return;
                    }

                    if (cost > 0 && account.ForgeTokens < cost)
                    {
                        finalTokens = account.ForgeTokens;
                        failMsg = $"Need {cost} AI Forge Token (Balance: {account.ForgeTokens} FT).";
                        return;
                    }

                    if (item.Id == Guid.Empty)
                    {
                        item.Id = Guid.NewGuid();
                    }

                    item.AccountId = accountId;
                    item.ItemType = ForgedItemTypes.Normalize(item.ItemType);
                    item.RarityTier = ForgedRarityTiers.Normalize(item.RarityTier);
                    if (item.ForgedAt == default)
                    {
                        item.ForgedAt = DateTime.UtcNow;
                    }

                    account.ForgeTokens -= cost;
                    account.LastPlayedAt = DateTime.UtcNow;

                    if (autoEquip)
                    {
                        ApplyForgedEquipInTransaction(account, item, equip: true, insertNewItem: true);
                    }
                    else
                    {
                        item.IsEquipped = false;
                        _db.Insert(item);
                        _db.Update(account);
                    }

                    finalTokens = account.ForgeTokens;
                    succeeded = true;
                });

                remainingTokens = finalTokens;
                error = failMsg;
                return succeeded;
            }
        }

        public List<ForgedItemRecord> GetForgedItems(Guid accountId)
        {
            if (accountId == Guid.Empty)
            {
                return new List<ForgedItemRecord>();
            }

            lock (_lock)
            {
                return _db.Table<ForgedItemRecord>()
                    .Where(f => f.AccountId == accountId)
                    .ToList()
                    .OrderByDescending(f => f.ForgedAt)
                    .ThenByDescending(f => f.IsEquipped)
                    .ToList();
            }
        }

        public ForgedItemRecord? GetForgedItem(Guid forgedItemId)
        {
            if (forgedItemId == Guid.Empty)
            {
                return null;
            }

            lock (_lock)
            {
                return _db.Find<ForgedItemRecord>(forgedItemId);
            }
        }

        public List<ForgedItemRecord> GetEquippedForgedItems(Guid accountId)
        {
            if (accountId == Guid.Empty)
            {
                return new List<ForgedItemRecord>();
            }

            lock (_lock)
            {
                return _db.Table<ForgedItemRecord>()
                    .Where(f => f.AccountId == accountId && f.IsEquipped)
                    .ToList();
            }
        }

        public List<ForgedItemRecord> GetEquippedForgedItemsForAccounts(IEnumerable<Guid> accountIds)
        {
            var result = new List<ForgedItemRecord>();
            if (accountIds == null)
            {
                return result;
            }

            var idSet = new HashSet<Guid>(accountIds.Where(id => id != Guid.Empty));
            if (idSet.Count == 0)
            {
                return result;
            }

            lock (_lock)
            {
                var allEquipped = _db.Table<ForgedItemRecord>()
                    .Where(f => f.IsEquipped)
                    .ToList();
                foreach (var item in allEquipped)
                {
                    if (idSet.Contains(item.AccountId))
                    {
                        result.Add(item);
                    }
                }
            }

            return result;
        }

        public bool SetForgedItemEquipped(Guid accountId, Guid forgedItemId, bool equipped)
        {
            if (accountId == Guid.Empty || forgedItemId == Guid.Empty)
            {
                return false;
            }

            lock (_lock)
            {
                bool ok = false;
                _db.RunInTransaction(() =>
                {
                    var account = _db.Find<PlayerAccountRecord>(accountId);
                    var target = _db.Find<ForgedItemRecord>(forgedItemId);
                    if (account == null || target == null || target.AccountId != accountId)
                    {
                        return;
                    }

                    ApplyForgedEquipInTransaction(account, target, equipped, insertNewItem: false);
                    ok = true;
                });
                return ok;
            }
        }

        public int UnequipAllForgedItems(Guid accountId)
        {
            if (accountId == Guid.Empty)
            {
                return 0;
            }

            lock (_lock)
            {
                int count = 0;
                _db.RunInTransaction(() =>
                {
                    var account = _db.Find<PlayerAccountRecord>(accountId);
                    if (account == null)
                    {
                        return;
                    }

                    var equippedList = _db.Table<ForgedItemRecord>()
                        .Where(f => f.AccountId == accountId && f.IsEquipped)
                        .ToList();
                    foreach (var item in equippedList)
                    {
                        item.IsEquipped = false;
                        _db.Update(item);
                        count++;
                    }

                    if (ForgedItemRecord.TryParseEquippedBadgeKey(account.EquippedBadgeId, out _))
                    {
                        account.EquippedBadgeId = string.Empty;
                    }

                    account.EquippedForgedHighwayId = string.Empty;
                    account.EquippedForgedBadgeId = string.Empty;
                    account.EquippedForgedPerkId = string.Empty;
                    _db.Update(account);
                });
                return count;
            }
        }

        public AccountBadgeInfo? GetForgedBadgeInfo(string? badgeId)
        {
            if (!ForgedItemRecord.TryParseEquippedBadgeKey(badgeId, out Guid forgedId))
            {
                return null;
            }

            var item = GetForgedItem(forgedId);
            if (item == null || !string.Equals(item.ItemType, ForgedItemTypes.Badge, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return BuildBadgeInfoFromForgedItem(item);
        }

        public static AccountBadgeInfo BuildBadgeInfoFromForgedItem(ForgedItemRecord item)
        {
            return new AccountBadgeInfo
            {
                Id = ForgedItemRecord.ToEquippedBadgeKey(item.Id),
                Name = item.Title,
                Tag = item.GetEffectiveBadgeTag(),
                ColorHex = !string.IsNullOrWhiteSpace(item.AccentColorHex) ? item.AccentColorHex : "#FACC15",
                SourceAchievementId = $"forged:{item.RarityTier}",
                Description = item.LoreInscription,
                IconPath = !string.IsNullOrWhiteSpace(item.AssetRelativePath)
                    ? "persistent:" + item.AssetRelativePath
                    : null,
            };
        }

        private void ApplyForgedEquipInTransaction(
            PlayerAccountRecord account,
            ForgedItemRecord target,
            bool equip,
            bool insertNewItem)
        {
            string cleanType = ForgedItemTypes.Normalize(target.ItemType);
            target.ItemType = cleanType;
            string idStr = target.Id.ToString("D");

            if (equip)
            {
                // Unequip any other forged item occupying the same ItemType slot on this account
                var sameSlot = _db.Table<ForgedItemRecord>()
                    .Where(f => f.AccountId == account.Id && f.IsEquipped && f.ItemType == cleanType)
                    .ToList();
                foreach (var other in sameSlot)
                {
                    if (other.Id == target.Id) continue;
                    other.IsEquipped = false;
                    _db.Update(other);
                }

                target.IsEquipped = true;
                if (insertNewItem)
                {
                    _db.Insert(target);
                }
                else
                {
                    _db.Update(target);
                }

                if (cleanType == ForgedItemTypes.Highway)
                {
                    account.EquippedForgedHighwayId = idStr;
                }
                else if (cleanType == ForgedItemTypes.Badge)
                {
                    account.EquippedForgedBadgeId = idStr;
                    account.EquippedBadgeId = ForgedItemRecord.ToEquippedBadgeKey(target.Id);
                }

                account.EquippedForgedPerkId = idStr;
                _db.Update(account);
            }
            else
            {
                target.IsEquipped = false;
                if (insertNewItem)
                {
                    _db.Insert(target);
                }
                else
                {
                    _db.Update(target);
                }

                if (cleanType == ForgedItemTypes.Highway &&
                    string.Equals(account.EquippedForgedHighwayId, idStr, StringComparison.OrdinalIgnoreCase))
                {
                    account.EquippedForgedHighwayId = string.Empty;
                }
                else if (cleanType == ForgedItemTypes.Badge)
                {
                    if (string.Equals(account.EquippedForgedBadgeId, idStr, StringComparison.OrdinalIgnoreCase))
                    {
                        account.EquippedForgedBadgeId = string.Empty;
                    }

                    string badgeKey = ForgedItemRecord.ToEquippedBadgeKey(target.Id);
                    if (string.Equals(account.EquippedBadgeId, badgeKey, StringComparison.OrdinalIgnoreCase))
                    {
                        account.EquippedBadgeId = string.Empty;
                    }
                }

                if (string.Equals(account.EquippedForgedPerkId, idStr, StringComparison.OrdinalIgnoreCase))
                {
                    var next = _db.Table<ForgedItemRecord>()
                        .FirstOrDefault(f => f.AccountId == account.Id && f.IsEquipped && f.Id != target.Id);
                    account.EquippedForgedPerkId = next != null ? next.Id.ToString("D") : string.Empty;
                }

                _db.Update(account);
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
