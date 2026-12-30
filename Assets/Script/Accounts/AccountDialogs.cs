#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using YARG.Menu;
using YARG.Menu.Persistent;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Accounts
{
    /// <summary>
    /// AAA UI v3 modal sheets (<see cref="V3ModalSheet"/>) for creating/renaming Player Accounts,
    /// browsing Achievements &amp; Per-Instrument Mastery Tracks, equipping Flex Badges, viewing
    /// the Wallet Ledger, managing Bands, and 1-click "Pass the Instrument" player swapping.
    /// </summary>
    public static class AccountDialogs
    {
        public static void ShowCreateAccountDialog(Action<PlayerAccountRecord> onCreated)
        {
            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            V3ModalSheet.ShowTextInput(
                "New Player Account",
                "Create a human Player Account with its own wallet, badges, vocal range, and speed preferences.",
                placeholder: "e.g. Alex, Sam, Jordan...",
                initialValue: string.Empty,
                submitLabel: "Create Player",
                onSubmit: input =>
                {
                    string trimmed = (input ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(trimmed))
                    {
                        return;
                    }

                    var created = AccountContainer.CreateAccount(trimmed);
                    if (created != null)
                    {
                        ToastManager.ToastSuccess($"Created account: {created.DisplayName}");
                        onCreated?.Invoke(created);
                    }
                });
        }

        public static void ShowRenameAccountDialog(PlayerAccountRecord account, Action onRenamed)
        {
            if (account == null || V3ModalSheet.IsOpen)
            {
                return;
            }

            V3ModalSheet.ShowTextInput(
                $"Rename {account.DisplayName}",
                "Update this Player Account's display name (1 to 32 characters).",
                placeholder: "Player display name...",
                initialValue: account.DisplayName,
                submitLabel: "Save Name",
                onSubmit: input =>
                {
                    string trimmed = (input ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(trimmed))
                    {
                        return;
                    }

                    if (AccountContainer.RenameAccount(account.Id, trimmed))
                    {
                        ToastManager.ToastSuccess($"Renamed account to {trimmed}");
                        onRenamed?.Invoke();
                    }
                });
        }

        private static async UniTaskVoid OpenFullScreenAccountHubAsync(Action? onChanged)
        {
            await UniTask.Yield();
            V3ModalSheet.Close();
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.AccountHub);
            }

            onChanged?.Invoke();
        }

        public static void ShowAchievementsDialog(PlayerAccountRecord account, string? trackFilter = null, Action? onChanged = null)
        {
            if (account != null && MenuManager.Instance != null)
            {
                CouchSessionService.SetActiveAccount(account.Id);
                OpenFullScreenAccountHubAsync(onChanged).Forget();
                return;
            }

            if (account == null || V3ModalSheet.IsOpen)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var stats = AccountContainer.GetAggregateStats(latest.Id);
            var allProgress = AccountContainer.GetAchievementProgress(latest.Id);
            var filtered = trackFilter != null && !string.IsNullOrWhiteSpace(trackFilter)
                ? allProgress.Where(p => string.Equals(
                    AchievementEngine.ResolveMasteryTrack(p.Definition),
                    trackFilter,
                    StringComparison.OrdinalIgnoreCase)).ToList()
                : allProgress;

            int unlockedCount = filtered.Count(p => p.Unlocked);
            int linkedProfiles = AccountContainer.GetLinkedProfileCount(latest.Id);
            var equippedBadge = AccountContainer.GetEquippedBadge(latest.Id);
            var ownedBadges = AccountContainer.GetOwnedBadges(latest.Id);
            int totalBadges = AccountContainer.GetAllBadges().Count;

            string scopeTitle = trackFilter != null && !string.IsNullOrWhiteSpace(trackFilter)
                ? AchievementEngine.FormatTrackDisplayName(trackFilter)
                : "All Achievements";
            string badgeSuffix = equippedBadge != null ? $" [{equippedBadge.Tag}]" : string.Empty;

            var personalArena = SplitCareerCalculator.GetArenaRank(stats.PersonalArenaXp);
            var personalSession = SplitCareerCalculator.GetSessionProRank(stats.PersonalSessionProXp);

            var options = new List<V3ModalOption>
            {
                new(
                    $"Wallet: ${stats.CurrencyBalance:N0} (Lifetime ${stats.LifetimeCurrencyEarned:N0})",
                    subtitle: $"Songs: {stats.TotalSongsCompleted:N0} ({stats.UniqueSongsCompleted:N0} unique) · Stars: {stats.TotalBestStars:N0} · FCs: {stats.TotalFcSongs:N0} · Linked Rigs: {linkedProfiles}",
                    iconName: "payments",
                    isDisabled: true),
                new(
                    $"Arena Rank {personalArena.Rank}: {personalArena.Title} · Session Pro Rank {personalSession.Rank}: {personalSession.Title}",
                    iconName: "military_tech",
                    isDisabled: true),
                new(
                    trackFilter == null ? "Filter by Instrument Mastery Track" : $"Mastery Filter: {scopeTitle}",
                    subtitle: "Choose a specific instrument or career track.",
                    iconName: "filter_list",
                    badgeText: "Tracks",
                    onSelect: () => ShowMasteryTracksDialog(latest, onChanged)),
                new(
                    equippedBadge != null ? $"Equip Flex Badge: [{equippedBadge.Tag}]" : "Equip Flex Badge: None",
                    subtitle: $"{ownedBadges.Count}/{totalBadges} unlocked badges",
                    iconName: "workspace_premium",
                    badgeText: "Badges",
                    onSelect: () => ShowBadgePickerDialog(latest, onChanged, returnToAchievements: true, returnTrackFilter: trackFilter)),
                new(
                    "View Recent Wallet Ledger",
                    subtitle: "Recent earnings, shop purchases, and wager payouts.",
                    iconName: "receipt_long",
                    badgeText: "Ledger",
                    onSelect: () => ShowWalletLedgerDialog(latest, onChanged)),
            };

            var unlockedItems = filtered
                .Where(p => p.Unlocked)
                .OrderByDescending(p => p.UnlockedAt)
                .ThenBy(p => p.Definition.Name, StringComparer.CurrentCultureIgnoreCase);

            foreach (var item in unlockedItems)
            {
                var def = item.Definition;
                string dropTag = !string.IsNullOrWhiteSpace(def.RewardBadgeTag) ? $" [BADGE: {def.RewardBadgeTag}]" : string.Empty;
                options.Add(new V3ModalOption(
                    $"{def.Name}{dropTag}",
                    subtitle: def.Description,
                    iconName: "check_circle",
                    badgeText: $"+${def.RewardCurrency:N0}",
                    isHighlighted: true,
                    isDisabled: true));
            }

            var lockedItems = filtered
                .Where(p => !p.Unlocked)
                .OrderByDescending(p => p.TargetValue > 0 ? (double) p.CurrentValue / p.TargetValue : 0.0)
                .ThenBy(p => p.Definition.RewardCurrency)
                .ThenBy(p => p.Definition.Name, StringComparer.CurrentCultureIgnoreCase);

            foreach (var item in lockedItems)
            {
                var def = item.Definition;
                string progressTag = item.TargetValue > 1 ? $"{item.CurrentValue:N0}/{item.TargetValue:N0}" : "Locked";
                options.Add(new V3ModalOption(
                    $"{def.Name} (+${def.RewardCurrency:N0})",
                    subtitle: def.Description,
                    iconName: "lock",
                    badgeText: progressTag,
                    isDisabled: true));
            }

            V3ModalSheet.ShowList(
                $"{latest.DisplayName}{badgeSuffix}: {scopeTitle}",
                $"{unlockedCount}/{filtered.Count} achievements unlocked",
                options);
        }

        public static void ShowMasteryTracksDialog(PlayerAccountRecord account, Action? onChanged = null)
        {
            if (account == null || V3ModalSheet.IsOpen)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var allProgress = AccountContainer.GetAchievementProgress(latest.Id);
            var tracks = AccountContainer.GetTrackSummaries(latest.Id);
            int totalUnlocked = allProgress.Count(p => p.Unlocked);
            int totalPct = allProgress.Count > 0 ? (int) Math.Round(100.0 * totalUnlocked / allProgress.Count) : 0;

            var options = new List<V3ModalOption>
            {
                new(
                    "All Achievements",
                    subtitle: $"{totalUnlocked}/{allProgress.Count} unlocked",
                    iconName: "emoji_events",
                    badgeText: $"{totalPct}%",
                    isHighlighted: true,
                    onSelect: () => ShowAchievementsDialog(latest, trackFilter: null, onChanged: onChanged)),
            };

            foreach (var track in tracks)
            {
                string capturedId = track.TrackId;
                bool mastered = track.UnlockedCount == track.TotalCount && track.TotalCount > 0;
                options.Add(new V3ModalOption(
                    track.DisplayName,
                    subtitle: $"{track.UnlockedCount}/{track.TotalCount} unlocked",
                    iconName: mastered ? "verified" : "track_changes",
                    badgeText: mastered ? "Mastered" : $"{track.Percent}%",
                    isHighlighted: mastered,
                    onSelect: () => ShowAchievementsDialog(latest, trackFilter: capturedId, onChanged: onChanged)));
            }

            V3ModalSheet.ShowList(
                $"{latest.DisplayName}: Mastery Tracks",
                "Select a track to filter achievements.",
                options);
        }

        public static void ShowBadgePickerDialog(
            PlayerAccountRecord account,
            Action? onChanged = null,
            bool returnToAchievements = false,
            string? returnTrackFilter = null)
        {
            if (account == null || V3ModalSheet.IsOpen)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var owned = AccountContainer.GetOwnedBadges(latest.Id);
            var allBadges = AccountContainer.GetAllBadges();
            string currentId = latest.EquippedBadgeId ?? string.Empty;

            var options = new List<V3ModalOption>();

            if (returnToAchievements)
            {
                options.Add(new V3ModalOption(
                    "Back to Achievements",
                    iconName: "arrow_back",
                    onSelect: () => ShowAchievementsDialog(latest, trackFilter: returnTrackFilter, onChanged: onChanged)));
            }

            bool noneEquipped = string.IsNullOrWhiteSpace(currentId);
            options.Add(new V3ModalOption(
                "None (Hide Badge)",
                subtitle: "Display your player name without a flex badge tag.",
                iconName: "visibility_off",
                badgeText: noneEquipped ? "Equipped" : null,
                isHighlighted: noneEquipped,
                onSelect: () =>
                {
                    AccountContainer.SetEquippedBadge(latest.Id, null);
                    ToastManager.ToastSuccess($"Unequipped badge for {latest.DisplayName}");
                    onChanged?.Invoke();
                    if (returnToAchievements)
                    {
                        ShowAchievementsDialog(latest, trackFilter: returnTrackFilter, onChanged: onChanged);
                    }
                }));

            if (owned.Count == 0)
            {
                options.Add(new V3ModalOption(
                    "No badges unlocked yet",
                    subtitle: "Complete your first song to earn [ROOKIE]!",
                    iconName: "info",
                    isDisabled: true));
            }
            else
            {
                foreach (var badge in owned)
                {
                    bool isEquipped = string.Equals(currentId, badge.Id, StringComparison.OrdinalIgnoreCase);
                    string capturedId = badge.Id;
                    string capturedTag = badge.Tag;
                    options.Add(new V3ModalOption(
                        $"[{badge.Tag}] {badge.Name}",
                        subtitle: badge.Description,
                        iconName: "workspace_premium",
                        badgeText: isEquipped ? "Equipped" : "Equip",
                        isHighlighted: isEquipped,
                        onSelect: () =>
                        {
                            if (AccountContainer.SetEquippedBadge(latest.Id, capturedId))
                            {
                                ToastManager.ToastSuccess($"{latest.DisplayName} equipped [{capturedTag}]");
                                onChanged?.Invoke();
                            }

                            if (returnToAchievements)
                            {
                                ShowAchievementsDialog(latest, trackFilter: returnTrackFilter, onChanged: onChanged);
                            }
                        }));
                }
            }

            var ownedIds = owned.Select(b => b.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var locked in allBadges.Where(b => !ownedIds.Contains(b.Id)))
            {
                options.Add(new V3ModalOption(
                    $"[{locked.Tag}] {locked.Name}",
                    subtitle: locked.Description,
                    iconName: "lock",
                    badgeText: "Locked",
                    isDisabled: true));
            }

            V3ModalSheet.ShowList(
                $"{latest.DisplayName}: Equip Flex Badge",
                $"{owned.Count}/{allBadges.Count} unlocked badges",
                options);
        }

        public static void ShowWalletLedgerDialog(PlayerAccountRecord account, Action? onChanged = null)
        {
            if (account == null || V3ModalSheet.IsOpen)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var entries = AccountContainer.GetRecentLedger(latest.Id, limit: 30);

            var options = new List<V3ModalOption>
            {
                new(
                    "Back to Achievements & Stats",
                    iconName: "arrow_back",
                    onSelect: () => ShowAchievementsDialog(latest, onChanged: onChanged)),
            };

            if (entries.Count == 0)
            {
                options.Add(new V3ModalOption(
                    "No wallet transactions yet",
                    subtitle: "Complete a song to start earning!",
                    iconName: "receipt_long",
                    isDisabled: true));
            }
            else
            {
                foreach (var entry in entries)
                {
                    string sign = entry.Delta >= 0 ? "+" : "-";
                    string date = entry.Timestamp.ToLocalTime().ToString("MMM d HH:mm");
                    options.Add(new V3ModalOption(
                        $"{sign}${Math.Abs(entry.Delta):N0} ({entry.Source})",
                        subtitle: $"{entry.Description} · Bal: ${entry.BalanceAfter:N0} · {date}",
                        iconName: entry.Delta >= 0 ? "trending_up" : "trending_down",
                        isHighlighted: entry.Delta >= 0,
                        isDanger: entry.Delta < 0,
                        isDisabled: true));
                }
            }

            V3ModalSheet.ShowList(
                $"{latest.DisplayName}: Wallet Ledger",
                $"Current Balance: ${latest.CurrencyBalance:N0}",
                options);
        }

        // ---- Band Hub & Split Career Dialogs (Milestone 3) ----

        public static void ShowBandHubDialog(Action? onChanged = null, Guid? founderAccountId = null)
        {
            if (MenuManager.Instance != null)
            {
                OpenFullScreenBandSelectAsync(onChanged).Forget();
                return;
            }

            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            var band = AccountContainer.GetActiveBand();
            if (band == null)
            {
                ShowCreateBandDialog(founderAccountId, _ => onChanged?.Invoke());
                return;
            }

            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            var arena = SplitCareerCalculator.GetArenaRank(band.ArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(band.SessionProXp);
            var members = AccountContainer.GetBandMembers(band.Id);

            string fanGoal = era.IsMaxEra
                ? $"{band.TotalFans:N0} Fans (Max Era)"
                : $"{band.TotalFans:N0} / {era.NextEraMinFans:N0} Fans to Era {era.EraNumber + 1}";

            var options = new List<V3ModalOption>
            {
                new(
                    $"Era {era.EraNumber}: {era.EraName} ({era.TransportName})",
                    subtitle: $"{fanGoal} · Arena Rank {arena.Rank} · Session Pro Rank {session.Rank}",
                    iconName: "stadium",
                    isDisabled: true),
                new(
                    "Switch / Create / Rename Band",
                    iconName: "groups",
                    badgeText: "Manage",
                    onSelect: () => ShowBandPickerDialog(onChanged, founderAccountId)),
                new(
                    "Open Era Tour Mode & Wager Gigs",
                    subtitle: $"{band.TotalGigsCompleted} Gigs Cleared",
                    iconName: "tour",
                    badgeText: "Tour",
                    isHighlighted: true,
                    onSelect: () => TourDialogs.ShowTourHubDialog(onChanged)),
            };

            var shopAccount = AccountContainer.GetAccount(founderAccountId ?? TourSessionManager.ResolvePrimarySeatedAccountId());
            if (shopAccount != null)
            {
                options.Add(new V3ModalOption(
                    "Open Gear Shop",
                    subtitle: $"{shopAccount.DisplayName}: ${shopAccount.CurrencyBalance:N0}",
                    iconName: "storefront",
                    badgeText: "Shop",
                    onSelect: () => TourDialogs.ShowGearShopDialog(shopAccount, categoryFilter: null, onChanged: onChanged)));
            }

            options.Add(new V3ModalOption(
                "Recent Band Runs",
                subtitle: $"{band.TotalSongsPlayed:N0} songs played",
                iconName: "history",
                onSelect: () => ShowBandRunsDialog(band, onChanged, founderAccountId)));

            if (members.Count == 0)
            {
                options.Add(new V3ModalOption(
                    "No roster members yet",
                    subtitle: "Complete a song with a Player Account to join this Band.",
                    iconName: "person",
                    isDisabled: true));
            }
            else
            {
                foreach (var member in members)
                {
                    var badge = AccountContainer.GetBadgeInfo(member.EquippedBadgeId);
                    string badgeTag = badge != null ? $" [{badge.Tag}]" : string.Empty;
                    options.Add(new V3ModalOption(
                        $"{member.DisplayName}{badgeTag}",
                        subtitle: member.RoleLabel,
                        iconName: "person",
                        isDisabled: true));
                }
            }

            V3ModalSheet.ShowList(
                $"Band Hub: {band.BandName}",
                $"Era {era.EraNumber}: {era.EraName}",
                options);
        }

        private static async UniTaskVoid OpenFullScreenBandSelectAsync(Action? onChanged)
        {
            await UniTask.Yield();
            V3ModalSheet.Close();
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
                onChanged?.Invoke();
            }
        }

        public static void ShowBandPickerDialog(Action? onChanged = null, Guid? founderAccountId = null)
        {
            if (MenuManager.Instance != null)
            {
                OpenFullScreenBandSelectAsync(onChanged).Forget();
                return;
            }

            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            var bands = AccountContainer.GetAllBands();
            var activeBand = AccountContainer.GetActiveBand();

            var options = new List<V3ModalOption>
            {
                new(
                    "Back to Band Hub",
                    iconName: "arrow_back",
                    onSelect: () => ShowBandHubDialog(onChanged, founderAccountId)),
            };

            foreach (var band in bands)
            {
                bool isActive = activeBand != null && band.Id == activeBand.Id;
                var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
                Guid capturedId = band.Id;
                string capturedName = band.BandName;

                options.Add(new V3ModalOption(
                    band.BandName,
                    subtitle: $"Era {era.EraNumber} ({era.TransportName}) · {band.TotalFans:N0} Fans",
                    iconName: "groups",
                    badgeText: isActive ? "Active" : "Switch",
                    isHighlighted: isActive,
                    onSelect: () =>
                    {
                        AccountContainer.SetActiveBand(capturedId);
                        ToastManager.ToastSuccess($"Active Band: {capturedName}");
                        onChanged?.Invoke();
                        ShowBandHubDialog(onChanged, founderAccountId);
                    }));
            }

            if (activeBand != null)
            {
                options.Add(new V3ModalOption(
                    $"Rename '{activeBand.BandName}'",
                    iconName: "edit",
                    onSelect: () => ShowRenameBandDialog(activeBand, () => onChanged?.Invoke())));
            }

            options.Add(new V3ModalOption(
                "+ Create New Band",
                iconName: "add",
                badgeText: "New",
                onSelect: () => ShowCreateBandDialog(founderAccountId, _ => onChanged?.Invoke())));

            V3ModalSheet.ShowList(
                "Select or Manage Band",
                "Switch active band, rename, or form a new crew.",
                options);
        }

        public static void ShowCreateBandDialog(Guid? founderAccountId, Action<BandRecord> onCreated)
        {
            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            V3ModalSheet.ShowTextInput(
                "New Band Name",
                "Create a new Band career (starts in Era 1).",
                placeholder: "e.g. The House Band, Midnight Static...",
                initialValue: string.Empty,
                submitLabel: "Create Band",
                onSubmit: input =>
                {
                    string trimmed = (input ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(trimmed))
                    {
                        return;
                    }

                    var created = AccountContainer.CreateBand(trimmed, founderAccountId);
                    if (created != null)
                    {
                        ToastManager.ToastSuccess($"Created & activated Band: {created.BandName}");
                        onCreated?.Invoke(created);
                    }
                });
        }

        public static void ShowRenameBandDialog(BandRecord band, Action onRenamed)
        {
            if (band == null || V3ModalSheet.IsOpen)
            {
                return;
            }

            V3ModalSheet.ShowTextInput(
                $"Rename {band.BandName}",
                "Enter a new Band name (1 to 32 characters).",
                placeholder: "Band name...",
                initialValue: band.BandName,
                submitLabel: "Save Name",
                onSubmit: input =>
                {
                    string trimmed = (input ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(trimmed))
                    {
                        return;
                    }

                    if (AccountContainer.RenameBand(band.Id, trimmed))
                    {
                        ToastManager.ToastSuccess($"Renamed Band to {trimmed}");
                        onRenamed?.Invoke();
                    }
                });
        }

        public static void ShowBandRunsDialog(BandRecord band, Action? onChanged = null, Guid? founderAccountId = null)
        {
            if (band == null || V3ModalSheet.IsOpen)
            {
                return;
            }

            var runs = AccountContainer.GetRecentBandRuns(band.Id, limit: 25);
            var options = new List<V3ModalOption>
            {
                new(
                    "Back to Band Hub",
                    iconName: "arrow_back",
                    onSelect: () => ShowBandHubDialog(onChanged, founderAccountId)),
            };

            if (runs.Count == 0)
            {
                options.Add(new V3ModalOption(
                    "No songs completed with this Band yet!",
                    iconName: "music_note",
                    isDisabled: true));
            }
            else
            {
                foreach (var run in runs)
                {
                    string trackTag = (CareerTrackMode) run.TrackMode switch
                    {
                        CareerTrackMode.SessionPro => "Session Pro",
                        CareerTrackMode.Hybrid => "Hybrid",
                        _ => "Arena",
                    };
                    string starText = run.BandStars >= 6 ? "GOLD*" : $"{run.BandStars}*";
                    string xpPart = run.ArenaXpEarned > 0 && run.SessionProXpEarned > 0
                        ? $"Arena +{run.ArenaXpEarned} / Session +{run.SessionProXpEarned} XP"
                        : run.SessionProXpEarned > 0
                            ? $"Session +{run.SessionProXpEarned} XP"
                            : $"Arena +{run.ArenaXpEarned} XP";
                    string date = run.CompletedAt.ToLocalTime().ToString("MMM d HH:mm");

                    options.Add(new V3ModalOption(
                        $"{run.SongName} ({starText})",
                        subtitle: $"{trackTag} · +{run.FansEarned:N0} Fans · {xpPart} · {date}",
                        iconName: "music_note",
                        badgeText: trackTag,
                        isHighlighted: true,
                        isDisabled: true));
                }
            }

            V3ModalSheet.ShowList(
                $"{band.BandName}: Recent Runs",
                $"{runs.Count} most recent songs",
                options);
        }

        /// <summary>
        /// Reusable 1-click "Pass the Instrument" modal sheet for Pre-Song Lobby and Stage Dock.
        /// Lists all Players (with wallet &amp; badge), Play as Guest, and + Quick New Player.
        /// </summary>
        public static void ShowSwapPlayerForRigDialog(YARG.Core.Game.YargProfile rigProfile, Action? onSwapped = null)
        {
            if (rigProfile == null || V3ModalSheet.IsOpen)
            {
                return;
            }

            var rigStatus = InstrumentRigService.BuildRigStatus(rigProfile);
            var activeId = AccountContainer.GetActiveAccountId(rigProfile.Id);
            bool isGuest = AccountContainer.IsExplicitGuestOverride(rigProfile.Id);
            var accounts = AccountContainer.GetAllAccounts();

            var options = new List<V3ModalOption>(accounts.Count + 2);
            foreach (var acc in accounts)
            {
                var captured = acc;
                bool isCurrent = !isGuest && activeId.HasValue && activeId.Value == captured.Id;
                var badge = AccountContainer.GetEquippedBadge(captured.Id);
                string badgePart = badge != null ? $" [{badge.Tag}]" : string.Empty;

                options.Add(new V3ModalOption(
                    $"{captured.DisplayName}{badgePart}",
                    subtitle: $"Wallet: ${captured.CurrencyBalance:N0} · Personal speed & difficulty auto-load",
                    iconName: "person",
                    badgeText: isCurrent ? "Playing" : $"${captured.CurrencyBalance:N0}",
                    isHighlighted: isCurrent,
                    onSelect: () =>
                    {
                        InstrumentRigService.SwapRigPlayer(rigProfile.Id, captured.Id, isExplicitGuest: false, persistLastUsed: true);
                        ToastManager.ToastSuccess($"{rigStatus.RigName} -> {captured.DisplayName}");
                        onSwapped?.Invoke();
                    }));
            }

            options.Add(new V3ModalOption(
                "Play as Guest",
                subtitle: "Contributes to Band Score & Fans without writing solo high scores.",
                iconName: "person_outline",
                badgeText: isGuest ? "Playing" : "Guest",
                isHighlighted: isGuest,
                onSelect: () =>
                {
                    InstrumentRigService.SwapRigPlayer(rigProfile.Id, null, isExplicitGuest: true, persistLastUsed: false);
                    ToastManager.ToastInformation($"{rigStatus.RigName} -> Guest");
                    onSwapped?.Invoke();
                }));

            options.Add(new V3ModalOption(
                "+ Quick New Player",
                subtitle: "Create a new Player Account and hand them this instrument immediately.",
                iconName: "person_add",
                badgeText: "New",
                onSelect: () =>
                {
                    ShowCreateAccountDialog(created =>
                    {
                        var band = AccountContainer.GetActiveBand();
                        if (band != null)
                        {
                            AccountContainer.Database?.EnsureBandMember(
                                band.Id,
                                created.Id,
                                SplitCareerCalculator.FormatRoleLabel(rigProfile.CurrentInstrument, rigProfile.GameMode));
                        }

                        InstrumentRigService.SwapRigPlayer(rigProfile.Id, created.Id, isExplicitGuest: false, persistLastUsed: true);
                        onSwapped?.Invoke();
                    });
                }));

            V3ModalSheet.ShowList(
                $"Who Is Playing {rigStatus.RigName}?",
                "Swap players in 1 click without touching hardware bindings.",
                options);
        }
    }
}
