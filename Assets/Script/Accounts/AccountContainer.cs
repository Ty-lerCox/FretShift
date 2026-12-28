#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Helpers;
using YARG.Player;

namespace YARG.Accounts
{
    /// <summary>
    /// Persistent container managing human <see cref="PlayerAccountRecord"/> identities,
    /// many-to-one instrument profile links, per-session couch co-op account overrides,
    /// currency wallet/ledger, and data-driven Rock Band–style achievements.
    /// </summary>
    public static class AccountContainer
    {
        private const string DATABASE_FILE_NAME = "accounts.db";
        private const string ACHIEVEMENTS_FILE_NAME = "achievements.json";

        private static AccountDatabase? _db;
        private static AchievementEngine _achievements = AchievementEngine.LoadFromFileOrDefault(null);

        // Key: YargProfile.Id. Value: PlayerAccountRecord.Id, or Guid.Empty for explicit Guest override.
        private static readonly Dictionary<Guid, Guid> _sessionOverrides = new();

        public static event Action? AccountsChanged;

        public static string DatabasePath { get; private set; } = string.Empty;
        public static bool IsInitialized => _db != null;
        public static int TotalAchievementsCount => _achievements.Definitions.Count;

        public static void Init()
        {
            if (_db != null)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(PathHelper.PersistentDataPath);
                DatabasePath = Path.Combine(PathHelper.PersistentDataPath, DATABASE_FILE_NAME);
                _db = new AccountDatabase(DatabasePath);

                string catalogPath = Path.Combine(PathHelper.StreamingAssetsPath, ACHIEVEMENTS_FILE_NAME);
                _achievements = AchievementEngine.LoadFromFileOrDefault(catalogPath);

                SeedInitialAccountIfEmpty();

                foreach (var acc in _db.GetAllAccounts())
                {
                    AccountProgressionService.BackfillAchievementUnlocks(_db, _achievements, acc.Id);
                }

                string catalogSource = File.Exists(catalogPath) ? catalogPath : "built-in defaults";
                YargLogger.LogInfo(
                    $"AccountContainer initialized ({_db.GetAllAccounts().Count} accounts, {_achievements.Definitions.Count} achievements loaded from {catalogSource})");
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "Failed to initialize AccountContainer");
                _db?.Dispose();
                _db = null;
            }
        }

        public static void Destroy()
        {
            _sessionOverrides.Clear();
            _db?.Dispose();
            _db = null;
        }

        private static void SeedInitialAccountIfEmpty()
        {
            if (_db == null)
            {
                return;
            }

            if (_db.GetAllAccounts().Count > 0)
            {
                return;
            }

            var primary = _db.CreateAccount("Player 1");
            int linked = 0;
            foreach (var profile in PlayerContainer.Profiles)
            {
                if (profile == null || profile.IsBot)
                {
                    continue;
                }

                _db.LinkProfileToAccount(profile.Id, primary.Id);
                linked++;
            }

            YargLogger.LogInfo(
                $"Seeded default Player Account '{primary.DisplayName}' ({primary.Id}) linked to {linked} instrument profile(s)");
        }

        public static List<PlayerAccountRecord> GetAllAccounts()
        {
            return _db?.GetAllAccounts() ?? new List<PlayerAccountRecord>();
        }

        public static PlayerAccountRecord? GetAccount(Guid accountId)
        {
            return _db?.GetAccount(accountId);
        }

        public static Guid? GetDefaultAccountId(Guid profileId)
        {
            return _db?.GetDefaultAccountIdForProfile(profileId);
        }

        public static Guid? GetActiveAccountId(Guid profileId)
        {
            if (_db == null || profileId == Guid.Empty)
            {
                return null;
            }

            if (_sessionOverrides.TryGetValue(profileId, out Guid overrideId))
            {
                if (overrideId == Guid.Empty)
                {
                    return null;
                }

                return _db.GetAccount(overrideId) != null ? overrideId : null;
            }

            return _db.GetDefaultAccountIdForProfile(profileId);
        }

        public static PlayerAccountRecord? GetActiveAccount(Guid profileId)
        {
            Guid? activeId = GetActiveAccountId(profileId);
            return activeId.HasValue ? _db?.GetAccount(activeId.Value) : null;
        }

        public static bool HasSessionOverride(Guid profileId)
        {
            if (_db == null || profileId == Guid.Empty)
            {
                return false;
            }

            return GetActiveAccountId(profileId) != GetDefaultAccountId(profileId);
        }

        public static void SetSessionAccount(Guid profileId, Guid? accountId, bool saveAsDefault = false)
        {
            if (_db == null || profileId == Guid.Empty)
            {
                return;
            }

            Guid? normalized = accountId.HasValue && accountId.Value != Guid.Empty ? accountId : null;

            if (saveAsDefault)
            {
                if (normalized.HasValue)
                {
                    _db.LinkProfileToAccount(profileId, normalized.Value);
                }
                else
                {
                    _db.UnlinkProfile(profileId);
                }

                _sessionOverrides.Remove(profileId);
            }
            else
            {
                Guid? defaultId = _db.GetDefaultAccountIdForProfile(profileId);
                if (defaultId == normalized)
                {
                    _sessionOverrides.Remove(profileId);
                }
                else
                {
                    _sessionOverrides[profileId] = normalized ?? Guid.Empty;
                }
            }

            NotifyChanged();
        }

        public static void SaveActiveAsDefault(Guid profileId)
        {
            SetSessionAccount(profileId, GetActiveAccountId(profileId), saveAsDefault: true);
        }

        public static PlayerAccountRecord? CreateAccount(string displayName)
        {
            if (_db == null)
            {
                return null;
            }

            var created = _db.CreateAccount(displayName);
            NotifyChanged();
            return created;
        }

        public static bool RenameAccount(Guid accountId, string newName)
        {
            if (_db == null)
            {
                return false;
            }

            bool renamed = _db.RenameAccount(accountId, newName);
            if (renamed)
            {
                NotifyChanged();
            }

            return renamed;
        }

        public static List<AchievementProgress> GetAchievementProgress(Guid accountId)
        {
            if (_db == null || accountId == Guid.Empty)
            {
                return new List<AchievementProgress>();
            }

            var stats = _db.ComputeAggregateStats(accountId);
            var unlocked = _db.GetUnlockedAchievements(accountId);
            return _achievements.BuildProgressList(stats, unlocked);
        }

        public static AccountAggregateStats GetAggregateStats(Guid accountId)
        {
            if (_db == null || accountId == Guid.Empty)
            {
                return new AccountAggregateStats { AccountId = accountId };
            }

            return _db.ComputeAggregateStats(accountId);
        }

        public static int GetUnlockedCount(Guid accountId)
        {
            if (_db == null || accountId == Guid.Empty)
            {
                return 0;
            }

            return _db.GetUnlockedAchievementCount(accountId);
        }

        public static int GetLinkedProfileCount(Guid accountId)
        {
            if (_db == null || accountId == Guid.Empty)
            {
                return 0;
            }

            return _db.GetLinkedProfileIds(accountId).Count;
        }

        public static List<CurrencyLedgerRecord> GetRecentLedger(Guid accountId, int limit = 25)
        {
            if (_db == null || accountId == Guid.Empty)
            {
                return new List<CurrencyLedgerRecord>();
            }

            return _db.GetRecentLedger(accountId, limit);
        }

        public static AccountBadgeInfo? GetBadgeInfo(string? badgeId)
        {
            return _achievements.GetBadgeInfo(badgeId);
        }

        public static IReadOnlyList<AccountBadgeInfo> GetAllBadges()
        {
            return _achievements.GetAllBadges();
        }

        public static AccountBadgeInfo? GetEquippedBadge(Guid accountId)
        {
            var account = GetAccount(accountId);
            return account != null ? _achievements.GetBadgeInfo(account.EquippedBadgeId) : null;
        }

        public static List<AccountBadgeInfo> GetOwnedBadges(Guid accountId)
        {
            if (_db == null || accountId == Guid.Empty)
            {
                return new List<AccountBadgeInfo>();
            }

            var ownedRecords = _db.GetOwnedBadges(accountId);
            var badges = new List<AccountBadgeInfo>(ownedRecords.Count);
            foreach (var rec in ownedRecords)
            {
                var info = _achievements.GetBadgeInfo(rec.ItemId);
                if (info != null)
                {
                    badges.Add(info);
                }
            }
            return badges;
        }

        public static bool SetEquippedBadge(Guid accountId, string? badgeId)
        {
            if (_db == null)
            {
                return false;
            }

            bool ok = _db.SetEquippedBadge(accountId, badgeId);
            if (ok)
            {
                NotifyChanged();
            }
            return ok;
        }

        public static List<AchievementTrackSummary> GetTrackSummaries(Guid accountId)
        {
            var progress = GetAchievementProgress(accountId);
            return _achievements.BuildTrackSummaries(progress);
        }

        /// <summary>
        /// Formats a player's display name for Score Screen cards and Gameplay highway nameplates,
        /// showing their active Player Account name and colored equipped flex badge when present.
        /// </summary>
        public static string FormatPlayerDisplayName(YargProfile profile, bool isReplay)
        {
            if (profile == null)
            {
                return string.Empty;
            }

            if (profile.IsBot || isReplay || _db == null)
            {
                return profile.Name;
            }

            var account = GetActiveAccount(profile.Id);
            if (account == null)
            {
                return profile.Name;
            }

            var badge = _achievements.GetBadgeInfo(account.EquippedBadgeId);
            if (badge == null)
            {
                return account.DisplayName;
            }

            return $"{account.DisplayName} <size=65%><color={badge.ColorHex}>[{badge.Tag}]</color></size>";
        }

        public static List<AccountRunRewards> RecordSongCompletion(AccountSongRunContext run)
        {
            if (_db == null)
            {
                return new List<AccountRunRewards>();
            }

            var rewards = AccountProgressionService.ProcessSongCompletion(_db, _achievements, run);
            if (rewards.Count > 0)
            {
                NotifyChanged();
            }

            return rewards;
        }

        private static void NotifyChanged()
        {
            var handlers = AccountsChanged;
            if (handlers == null)
            {
                return;
            }

            foreach (var handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action) handler)();
                }
                catch (Exception ex)
                {
                    YargLogger.LogException(ex, "AccountContainer.AccountsChanged handler failed");
                }
            }
        }
    }
}
