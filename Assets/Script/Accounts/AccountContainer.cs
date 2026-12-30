#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Helpers;
using YARG.Player;
using YARG.Tour;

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
        internal static AccountDatabase? Database => _db;
        internal static AchievementEngine Achievements => _achievements;
        internal static void NotifyAccountsChanged() => AccountsChanged?.Invoke();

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
                SeedInitialBandIfEmpty();
                BackfillInstrumentRigsAndPreferences();

                foreach (var acc in _db.GetAllAccounts())
                {
                    AccountProgressionService.BackfillAchievementUnlocks(_db, _achievements, acc.Id);
                }

                TourSessionManager.Init();

                string catalogSource = File.Exists(catalogPath) ? catalogPath : "built-in defaults";
                YargLogger.LogInfo(
                    $"AccountContainer initialized ({_db.GetAllAccounts().Count} accounts, {_db.GetAllBands().Count} bands, {_achievements.Definitions.Count} achievements loaded from {catalogSource})");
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
            InstrumentRigService.Destroy();
            TourSessionManager.Destroy();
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

        private static void SeedInitialBandIfEmpty()
        {
            if (_db == null)
            {
                return;
            }

            var bands = _db.GetAllBands();
            if (bands.Count == 0)
            {
                var band = _db.CreateBand("The House Band");
                _db.SetActiveBandId(band.Id);
                var accounts = _db.GetAllAccounts();
                if (accounts.Count > 0)
                {
                    _db.EnsureBandMember(band.Id, accounts[0].Id, "Founder");
                }

                YargLogger.LogInfo($"Seeded default Band '{band.BandName}' ({band.Id})");
            }
            else if (!_db.GetActiveBandId().HasValue)
            {
                _db.SetActiveBandId(bands[0].Id);
            }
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

        public static bool IsExplicitGuestOverride(Guid profileId)
        {
            if (profileId == Guid.Empty)
            {
                return false;
            }

            return _sessionOverrides.TryGetValue(profileId, out Guid overrideId) && overrideId == Guid.Empty;
        }

        public static Guid? GetActiveScorePlayerId(YargProfile? profile)
        {
            if (profile == null || profile.IsBot)
            {
                return null;
            }

            if (_db == null)
            {
                return IsExplicitGuestOverride(profile.Id) ? null : profile.Id;
            }

            bool isGuest = IsExplicitGuestOverride(profile.Id);
            Guid? activeAccountId = GetActiveAccountId(profile.Id);
            return RigProjectionEngine.ResolveEffectiveScorePlayerId(_db, profile.Id, activeAccountId, isGuest);
        }

        public static int BackfillInstrumentRigsAndPreferences()
        {
            if (_db == null)
            {
                return 0;
            }

            int created = RigProjectionEngine.BackfillRigsAndPreferences(
                _db,
                PlayerContainer.Profiles,
                deviceNameLookup: profileId =>
                {
                    var profile = PlayerContainer.GetProfileById(profileId);
                    if (profile == null) return null;
                    var devInfo = YARG.Input.Bindings.BindingsContainer.GetDeviceInfoForProfile(profile);
                    if (devInfo == null) return null;
                    if (devInfo.Controllers.Count > 0) return devInfo.Controllers[0].displayName;
                    if (devInfo.Microphones.Count > 0) return devInfo.Microphones[0].DisplayName;
                    return null;
                });

            // Project active/default Player feel onto every non-bot rig profile once on startup
            foreach (var profile in PlayerContainer.Profiles)
            {
                if (profile == null || profile.IsBot) continue;
                ProjectActivePlayerOntoProfile(profile);
            }

            return created;
        }

        public static InstrumentRigRecord? GetInstrumentRig(Guid profileId)
        {
            return _db?.GetInstrumentRig(profileId);
        }

        public static List<InstrumentRigRecord> GetAllInstrumentRigs()
        {
            return _db?.GetAllInstrumentRigs() ?? new List<InstrumentRigRecord>();
        }

        public static void UpsertInstrumentRig(InstrumentRigRecord rig)
        {
            if (_db == null || rig == null) return;
            _db.UpsertInstrumentRig(rig);
            NotifyChanged();
        }

        public static void DeleteInstrumentRig(Guid profileId)
        {
            if (_db == null || profileId == Guid.Empty) return;
            _db.DeleteInstrumentRig(profileId);
            NotifyChanged();
        }

        public static bool UpdateRigLastAccount(Guid profileId, Guid accountId)
        {
            if (_db == null) return false;
            bool ok = _db.UpdateRigLastAccount(profileId, accountId);
            if (ok) NotifyChanged();
            return ok;
        }

        public static bool UpdateRigDeviceName(Guid profileId, string? deviceName)
        {
            if (_db == null) return false;
            return _db.UpdateRigDeviceName(profileId, deviceName);
        }

        public static (bool HasCustomGate, float GateDbfs) GetRigMicGate(Guid profileId)
        {
            var rig = _db?.GetInstrumentRig(profileId);
            if (rig == null)
            {
                return (false, DualVocalsRules.DEFAULT_BLEED_GUARD_DBFS);
            }

            return (rig.HasCustomMicGate, DualVocalsRules.ClampBleedGuardDbfs(rig.MicGateDbfs));
        }

        public static bool SetRigMicGate(Guid profileId, bool hasCustomGate, float gateDbfs)
        {
            if (_db == null) return false;
            bool ok = _db.SetRigMicGate(profileId, hasCustomGate, gateDbfs);
            if (ok) NotifyChanged();
            return ok;
        }

        public static AccountModePreferenceRecord? GetModePreference(Guid accountId, InstrumentFamily family)
        {
            return _db?.GetModePreference(accountId, family);
        }

        public static List<AccountModePreferenceRecord> GetAllModePreferences(Guid accountId)
        {
            return _db?.GetAllModePreferences(accountId) ?? new List<AccountModePreferenceRecord>();
        }

        public static bool UpdateAccountFeelAndPresets(Guid accountId, Action<PlayerAccountRecord> mutator)
        {
            if (_db == null) return false;
            bool ok = _db.UpdateAccountFeelAndPresets(accountId, mutator);
            if (ok) NotifyChanged();
            return ok;
        }

        public static void ProjectActivePlayerOntoProfile(YargProfile? rigProfile)
        {
            if (_db == null || rigProfile == null || rigProfile.IsBot)
            {
                return;
            }

            bool isGuest = IsExplicitGuestOverride(rigProfile.Id);
            Guid? activeAccountId = GetActiveAccountId(rigProfile.Id);
            string? rigName = _db.GetInstrumentRig(rigProfile.Id)?.RigName;
            RigProjectionEngine.ProjectPlayerOntoProfile(_db, rigProfile, activeAccountId, isGuest, rigName);
        }

        public static void CaptureRigFeelToActivePlayer(YargProfile? rigProfile)
        {
            if (_db == null || rigProfile == null || rigProfile.IsBot)
            {
                return;
            }

            bool isGuest = IsExplicitGuestOverride(rigProfile.Id);
            Guid? activeAccountId = GetActiveAccountId(rigProfile.Id);
            RigProjectionEngine.CaptureProfileFeelToAccount(_db, rigProfile, activeAccountId, isGuest);
        }

        public static PlayerAccountRecord? ClaimGuestRunAsNewPlayer(
            string displayName,
            GuestScoreClaimCandidate candidate,
            out Guid scorePlayerId)
        {
            scorePlayerId = Guid.Empty;
            if (_db == null || candidate == null || candidate.Claimed)
            {
                return null;
            }

            var created = _db.CreateAccount(displayName);
            scorePlayerId = _db.GetEffectiveScorePlayerId(created.Id);

            var activeBand = GetActiveBand();
            if (activeBand != null)
            {
                string role = SplitCareerCalculator.FormatRoleLabel(candidate.Instrument, candidate.GameMode);
                _db.EnsureBandMember(activeBand.Id, created.Id, role);
            }

            // Record the song completion & rewards retroactively onto the brand-new Player Account
            var runCtx = new AccountSongRunContext
            {
                RunId = Guid.NewGuid(),
                SongHash = candidate.SongHash,
                SongName = candidate.SongName,
                SongSpeed = candidate.SongSpeed,
                BandScore = candidate.BandScore,
                BandStars = candidate.BandStars,
                HumanBandSize = Math.Max(1, candidate.HumanBandSize),
                Seats = new List<AccountRunSeatSummary>
                {
                    new()
                    {
                        AccountId = created.Id,
                        ProfileId = candidate.RigProfileId,
                        ProfileName = created.DisplayName,
                        Instrument = candidate.Instrument,
                        GameMode = candidate.GameMode,
                        Difficulty = candidate.Difficulty,
                        Score = candidate.Score,
                        Stars = candidate.Stars,
                        Percent = candidate.Percent,
                        MaxCombo = candidate.MaxCombo,
                        IsFc = candidate.IsFc,
                        IsScoreValid = true,
                    },
                },
            };

            AccountProgressionService.ProcessSongCompletion(_db, _achievements, runCtx);

            if (candidate.RigProfileId != Guid.Empty)
            {
                SetSessionAccount(candidate.RigProfileId, created.Id, saveAsDefault: true);
                _db.UpdateRigLastAccount(candidate.RigProfileId, created.Id);
                var rigProf = PlayerContainer.GetProfileById(candidate.RigProfileId);
                if (rigProf != null)
                {
                    ProjectActivePlayerOntoProfile(rigProf);
                    PlayerContainer.SaveProfiles();
                }
            }

            candidate.Claimed = true;
            NotifyChanged();
            return created;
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
            return _db?.GetForgedBadgeInfo(badgeId)
                ?? _achievements.GetBadgeInfo(badgeId)
                ?? TourSessionManager.ShopCatalog.GetShopBadgeInfo(badgeId);
        }

        public static IReadOnlyList<AccountBadgeInfo> GetAllBadges()
        {
            var combined = new Dictionary<string, AccountBadgeInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var b in _achievements.GetAllBadges())
            {
                combined[b.Id] = b;
            }

            foreach (var b in TourSessionManager.ShopCatalog.GetAllShopBadges())
            {
                combined[b.Id] = b;
            }

            return combined.Values
                .OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public static AccountBadgeInfo? GetEquippedBadge(Guid accountId)
        {
            var account = GetAccount(accountId);
            return account != null ? GetBadgeInfo(account.EquippedBadgeId) : null;
        }

        public static List<AccountBadgeInfo> GetOwnedBadges(Guid accountId)
        {
            if (_db == null || accountId == Guid.Empty)
            {
                return new List<AccountBadgeInfo>();
            }

            var badges = new List<AccountBadgeInfo>();
            foreach (var forged in _db.GetForgedItems(accountId))
            {
                if (string.Equals(forged.ItemType, ForgedItemTypes.Badge, StringComparison.OrdinalIgnoreCase))
                {
                    badges.Add(AccountDatabase.BuildBadgeInfoFromForgedItem(forged));
                }
            }

            var ownedRecords = _db.GetOwnedBadges(accountId);
            foreach (var rec in ownedRecords)
            {
                var info = GetBadgeInfo(rec.ItemId);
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

        public static (int MinMidi, int MaxMidi) GetVocalRange(Guid accountId)
        {
            var account = GetAccount(accountId);
            return account != null
                ? VocalAutoFitCalculator.NormalizeRange(account.VocalRangeMinMidi, account.VocalRangeMaxMidi)
                : (VocalAutoFitCalculator.DEFAULT_MIN_MIDI, VocalAutoFitCalculator.DEFAULT_MAX_MIDI);
        }

        public static bool SetVocalRange(Guid accountId, int minMidi, int maxMidi)
        {
            if (_db == null || accountId == Guid.Empty)
            {
                return false;
            }

            bool ok = _db.SetVocalRange(accountId, minMidi, maxMidi);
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

            var badge = GetBadgeInfo(account.EquippedBadgeId);
            if (badge == null)
            {
                return account.DisplayName;
            }

            return $"{account.DisplayName} <size=65%><color={badge.ColorHex}>[{badge.Tag}]</color></size>";
        }

        // ---- Tour & Gear Shop Facade APIs (Milestones 4 & 5) ----

        public static bool OwnsUnlock(Guid accountId, string category, string itemId)
        {
            return _db?.OwnsUnlock(accountId, category, itemId) ?? false;
        }

        public static Dictionary<string, int> GetSongPlayCounts(IEnumerable<Guid> accountIds)
        {
            return _db?.GetSongPlayCountsForAccounts(accountIds)
                ?? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        public static HashSet<string> GetPassedGigIds(Guid bandId)
        {
            return _db?.GetPassedGigIds(bandId)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public static bool CommitBandToTour(Guid bandId, TourDefinition tour)
        {
            if (_db == null || bandId == Guid.Empty || tour == null)
            {
                return false;
            }

            bool ok = TourProgressionService.CommitBandToTour(_db, bandId, tour);
            if (ok)
            {
                NotifyChanged();
                if (YARG.Online.OnlineSessionManager.IsHost)
                {
                    YARG.Online.OnlineSessionManager.RefreshHostBandSnapshot();
                }
            }
            return ok;
        }

        public static bool AbandonBandActiveTour(Guid bandId)
        {
            if (_db == null || bandId == Guid.Empty)
            {
                return false;
            }

            bool ok = _db.AbandonBandActiveTour(bandId);
            if (ok)
            {
                NotifyChanged();
                if (YARG.Online.OnlineSessionManager.IsHost)
                {
                    YARG.Online.OnlineSessionManager.RefreshHostBandSnapshot();
                }
            }
            return ok;
        }

        public static List<BandCompletedTourRecord> GetBandCompletedTours(Guid bandId)
        {
            return _db?.GetBandCompletedTours(bandId) ?? new List<BandCompletedTourRecord>();
        }

        public static HashSet<string> GetBandCompletedTourIds(Guid bandId)
        {
            return _db?.GetBandCompletedTourIds(bandId)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public static bool IsTourCompletedByBand(Guid bandId, string? tourId)
        {
            return _db?.IsTourCompletedByBand(bandId, tourId) ?? false;
        }

        public static HashSet<string> GetAccountCompletedTourIds(Guid accountId)
        {
            return _db?.GetAccountCompletedTourIds(accountId)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public static HashSet<string> GetAccountUnlockedShopTags(Guid accountId)
        {
            return _db?.GetAccountUnlockedShopTags(accountId)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        public static TourDefinition? TryRestoreActiveTour(BandRecord? band)
        {
            return TourProgressionService.TryRestoreActiveTour(band, TourSessionManager.TourCatalog);
        }

        public static (int ClearedGigs, int TotalGigs) GetActiveTourGigProgress(BandRecord? band, TourDefinition? activeTour = null)
        {
            return TourProgressionService.ComputeActiveTourGigProgress(_db, band, activeTour, TourSessionManager.TourCatalog);
        }

        public static HashSet<string> GetOwnedUnlockItemIds(Guid accountId)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_db == null || accountId == Guid.Empty)
            {
                return set;
            }

            foreach (var u in _db.GetUnlocks(accountId))
            {
                if (!string.IsNullOrWhiteSpace(u.ItemId))
                {
                    set.Add(u.ItemId.Trim());
                }
            }
            return set;
        }

        public static bool TryEscrowWagerBuyIn(Guid payerAccountId, TourGigDefinition gig, out string error)
        {
            if (_db == null)
            {
                error = "Account database is not initialized.";
                return false;
            }

            bool ok = TourProgressionService.TryEscrowWagerBuyIn(_db, payerAccountId, gig, out error);
            if (ok)
            {
                NotifyChanged();
            }
            return ok;
        }

        public static void RefundWagerBuyIn(Guid payerAccountId, TourGigDefinition gig)
        {
            if (_db == null || payerAccountId == Guid.Empty || gig == null || !gig.IsWager || gig.WagerBuyIn <= 0)
            {
                return;
            }

            if (_db.TryApplyCurrencyDelta(
                payerAccountId,
                gig.WagerBuyIn,
                "WagerRefund",
                gig.Id,
                $"Refunded Buy-In: {gig.Name}",
                out _))
            {
                NotifyChanged();
            }
        }

        public static TourGigCompletionResult? CompleteTourGig(
            Guid bandId,
            TourGigDefinition gig,
            IReadOnlyList<TourGigSongOutcome> outcomes,
            IReadOnlyCollection<Guid> participatingAccountIds,
            bool aborted = false,
            string? abortReason = null,
            TourDefinition? activeTour = null,
            ForgedPerkContext? explicitPerkContext = null,
            IReadOnlyCollection<Guid>? wagerEscrowAccountIds = null)
        {
            if (_db == null)
            {
                return null;
            }

            var resolvedTour = activeTour;
            if (resolvedTour == null)
            {
                var band = _db.GetBand(bandId);
                resolvedTour = TourProgressionService.TryRestoreActiveTour(band, TourSessionManager.TourCatalog)
                    ?? TourSessionManager.TourCatalog.GetTourForGig(gig.Id);
            }

            var result = TourProgressionService.CompleteGig(
                _db,
                _achievements,
                bandId,
                gig,
                outcomes,
                participatingAccountIds,
                aborted,
                abortReason,
                resolvedTour,
                explicitPerkContext,
                wagerEscrowAccountIds);
            NotifyChanged();
            return result;
        }

        public static bool PurchaseShopItem(
            Guid accountId,
            int bandEra,
            ShopItemDefinition item,
            out string error,
            out List<AchievementDefinition> newlyUnlocked,
            BandRecord? band = null,
            string? activeTourTag = null,
            HashSet<string>? completedTourTags = null,
            IEnumerable<string>? extraCompletedTourIds = null,
            TourDefinition? activeTour = null)
        {
            newlyUnlocked = new List<AchievementDefinition>();
            if (_db == null)
            {
                error = "Account database is not initialized.";
                return false;
            }

            bool ok = TourProgressionService.PurchaseShopItem(
                _db,
                _achievements,
                accountId,
                bandEra,
                item,
                out error,
                out newlyUnlocked,
                band,
                activeTourTag,
                completedTourTags,
                extraCompletedTourIds,
                activeTour);
            if (ok)
            {
                NotifyChanged();
            }
            return ok;
        }

        // ---- Milestone 6: 1-of-1 AI-Forged Signature Gear & Trophy Wall APIs ----

        public static List<ForgedItemRecord> GetForgedItems(Guid accountId)
        {
            return _db?.GetForgedItems(accountId) ?? new List<ForgedItemRecord>();
        }

        public static ForgedItemRecord? GetForgedItem(Guid forgedItemId)
        {
            return _db?.GetForgedItem(forgedItemId);
        }

        public static List<ForgedItemRecord> GetEquippedForgedItems(Guid accountId)
        {
            return _db?.GetEquippedForgedItems(accountId) ?? new List<ForgedItemRecord>();
        }

        public static List<ForgedItemRecord> GetEquippedForgedItemsForAccounts(IEnumerable<Guid> accountIds)
        {
            return _db?.GetEquippedForgedItemsForAccounts(accountIds) ?? new List<ForgedItemRecord>();
        }

        public static bool SetForgedItemEquipped(Guid accountId, Guid forgedItemId, bool equipped)
        {
            if (_db == null)
            {
                return false;
            }

            bool ok = _db.SetForgedItemEquipped(accountId, forgedItemId, equipped);
            if (ok)
            {
                NotifyChanged();
            }
            return ok;
        }

        public static int UnequipAllForgedItems(Guid accountId)
        {
            if (_db == null)
            {
                return 0;
            }

            int count = _db.UnequipAllForgedItems(accountId);
            if (count > 0)
            {
                NotifyChanged();
            }
            return count;
        }

        public static void SaveLatestForgeProvenance(
            Guid bandId,
            IEnumerable<Guid>? accountIds,
            ForgedGigProvenance provenance)
        {
            if (_db == null || provenance == null)
            {
                return;
            }

            AiForgeService.SaveLatestProvenance(_db, bandId, accountIds, provenance);
        }

        public static ForgedGigProvenance GetLatestForgeProvenance(Guid accountId, Guid? bandId = null)
        {
            if (_db == null)
            {
                return new ForgedGigProvenance();
            }

            return AiForgeService.BuildLatestProvenanceForAccount(
                _db,
                accountId,
                bandId,
                TourSessionManager.TourCatalog);
        }

        public static ForgeOutcome TryForgeSignatureItem(
            Guid accountId,
            Guid bandId,
            string? requestedItemType = null,
            ForgedGigProvenance? provenance = null,
            bool autoEquip = true)
        {
            if (_db == null)
            {
                return new ForgeOutcome
                {
                    Succeeded = false,
                    ErrorMessage = "Account database is not initialized.",
                };
            }

            var resolvedProv = provenance ?? GetLatestForgeProvenance(accountId, bandId != Guid.Empty ? bandId : (Guid?) null);
            var outcome = AiForgeService.TryForgeSignatureItem(
                _db,
                new ForgeRequest
                {
                    AccountId = accountId,
                    BandId = bandId,
                    RequestedItemType = requestedItemType,
                    Provenance = resolvedProv,
                    PersistentDataPath = PathHelper.PersistentDataPath,
                    TokenCost = 1,
                    AutoEquip = autoEquip,
                });

            if (outcome.Succeeded)
            {
                NotifyChanged();
            }

            return outcome;
        }

        // ---- Band Hub APIs ----

        public static List<BandRecord> GetAllBands()
        {
            return _db?.GetAllBands() ?? new List<BandRecord>();
        }

        public static BandRecord? GetActiveBand()
        {
            if (_db == null)
            {
                return null;
            }

            Guid? id = _db.GetActiveBandId();
            return id.HasValue ? _db.GetBand(id.Value) : null;
        }

        public static BandRecord? GetBand(Guid bandId)
        {
            return _db?.GetBand(bandId);
        }

        public static bool SetActiveBand(Guid bandId)
        {
            if (_db == null)
            {
                return false;
            }

            bool ok = _db.SetActiveBandId(bandId);
            if (ok)
            {
                NotifyChanged();
            }
            return ok;
        }

        public static BandRecord? CreateBand(string bandName, Guid? founderAccountId = null)
        {
            if (_db == null)
            {
                return null;
            }

            var created = _db.CreateBand(bandName);
            _db.SetActiveBandId(created.Id);
            if (founderAccountId.HasValue && founderAccountId.Value != Guid.Empty)
            {
                _db.EnsureBandMember(created.Id, founderAccountId.Value, "Founder");
            }
            NotifyChanged();
            return created;
        }

        public static bool RenameBand(Guid bandId, string newName)
        {
            if (_db == null)
            {
                return false;
            }

            bool ok = _db.RenameBand(bandId, newName);
            if (ok)
            {
                NotifyChanged();
            }
            return ok;
        }

        public static List<BandMemberView> GetBandMembers(Guid bandId)
        {
            return _db?.GetBandMembers(bandId) ?? new List<BandMemberView>();
        }

        public static List<BandSongRunRecord> GetRecentBandRuns(Guid bandId, int limit = 20)
        {
            return _db?.GetRecentBandRuns(bandId, limit) ?? new List<BandSongRunRecord>();
        }

        public static List<AccountRunRewards> RecordSongCompletion(AccountSongRunContext run)
        {
            return RecordSongCompletion(run, out _);
        }

        public static List<AccountRunRewards> RecordSongCompletion(
            AccountSongRunContext run,
            out BandRunProgressionResult? bandResult)
        {
            bandResult = null;
            if (_db == null)
            {
                return new List<AccountRunRewards>();
            }

            Guid? activeBandId = _db.GetActiveBandId();
            var rewards = AccountProgressionService.ProcessSongCompletionWithBand(
                _db, _achievements, run, activeBandId, out bandResult);
            if (rewards.Count > 0 || bandResult != null)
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
