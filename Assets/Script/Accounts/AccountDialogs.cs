#nullable enable
using System;
using System.Linq;
using UnityEngine;
using YARG.Menu.Data;
using YARG.Menu.Persistent;

namespace YARG.Accounts
{
    /// <summary>
    /// Native <see cref="DialogManager"/> dialogs for creating/renaming Player Accounts,
    /// browsing Achievements & Per-Instrument Mastery Tracks, equipping Flex Badges, and viewing the Wallet Ledger.
    /// </summary>
    public static class AccountDialogs
    {
        private static readonly Color SUMMARY_ROW_COLOR = new(0.16f, 0.24f, 0.38f, 1f);
        private static readonly Color UNLOCKED_ROW_COLOR = new(0.14f, 0.42f, 0.24f, 1f);
        private static readonly Color ACTION_ROW_COLOR = new(0.22f, 0.32f, 0.52f, 1f);
        private static readonly Color LEDGER_CREDIT_COLOR = new(0.15f, 0.36f, 0.22f, 1f);
        private static readonly Color LEDGER_DEBIT_COLOR = new(0.45f, 0.20f, 0.20f, 1f);

        public static void ShowCreateAccountDialog(Action<PlayerAccountRecord> onCreated)
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            DialogManager.Instance.ShowRenameDialog("New Player Account", input =>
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
            if (account == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            DialogManager.Instance.ShowRenameDialog($"Rename {account.DisplayName}", input =>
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

        public static void ShowAchievementsDialog(PlayerAccountRecord account, string? trackFilter = null, Action? onChanged = null)
        {
            if (account == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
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

            var dialog = DialogManager.Instance.ShowList(
                $"{latest.DisplayName}{badgeSuffix} — {scopeTitle} ({unlockedCount}/{filtered.Count})");

            var walletRow = dialog.AddListButton(
                $"Wallet: ${stats.CurrencyBalance:N0}  |  Lifetime: ${stats.LifetimeCurrencyEarned:N0}  |  Linked Rigs: {linkedProfiles}",
                closeOnClick: false);
            walletRow.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            var careerRow = dialog.AddListButton(
                $"Songs: {stats.TotalSongsCompleted:N0} ({stats.UniqueSongsCompleted:N0} unique)  |  Stars: {stats.TotalBestStars:N0} ({stats.TotalGoldStarSongs:N0} Gold)  |  FCs: {stats.TotalFcSongs:N0}",
                closeOnClick: false);
            careerRow.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            var tracksBtn = dialog.AddListButton(
                trackFilter == null
                    ? "Filter by Instrument Mastery Track ->"
                    : $"Mastery Filter: {scopeTitle} (Click to Change) ->",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowMasteryTracksDialog(latest, onChanged);
                },
                closeOnClick: false);
            tracksBtn.SetBackgroundAndTextColor(ACTION_ROW_COLOR);

            string badgeBtnLabel = equippedBadge != null
                ? $"Equip Flex Badge: [{equippedBadge.Tag}] ({ownedBadges.Count}/{totalBadges} owned) ->"
                : $"Equip Flex Badge: None ({ownedBadges.Count}/{totalBadges} owned) ->";
            var badgeBtn = dialog.AddListButton(
                badgeBtnLabel,
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowBadgePickerDialog(latest, onChanged, returnToAchievements: true, returnTrackFilter: trackFilter);
                },
                closeOnClick: false);
            badgeBtn.SetBackgroundAndTextColor(ACTION_ROW_COLOR);

            var ledgerBtn = dialog.AddListButton(
                "View Recent Wallet Ledger ->",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowWalletLedgerDialog(latest, onChanged);
                },
                closeOnClick: false);
            ledgerBtn.SetBackgroundAndTextColor(MenuData.Colors.ConfirmButton);

            var unlockedItems = filtered
                .Where(p => p.Unlocked)
                .OrderByDescending(p => p.UnlockedAt)
                .ThenBy(p => p.Definition.Name, StringComparer.CurrentCultureIgnoreCase);

            foreach (var item in unlockedItems)
            {
                var def = item.Definition;
                string dropTag = !string.IsNullOrWhiteSpace(def.RewardBadgeTag) ? $" [BADGE: {def.RewardBadgeTag}]" : string.Empty;
                string rowText = $"[UNLOCKED +${def.RewardCurrency:N0}]{dropTag} {def.Name} — {def.Description}";
                var btn = dialog.AddListButton(rowText, closeOnClick: false);
                btn.SetBackgroundAndTextColor(UNLOCKED_ROW_COLOR);
            }

            var lockedItems = filtered
                .Where(p => !p.Unlocked)
                .OrderByDescending(p => p.TargetValue > 0 ? (double) p.CurrentValue / p.TargetValue : 0.0)
                .ThenBy(p => p.Definition.RewardCurrency)
                .ThenBy(p => p.Definition.Name, StringComparer.CurrentCultureIgnoreCase);

            foreach (var item in lockedItems)
            {
                var def = item.Definition;
                string prefix = item.TargetValue > 1
                    ? $"[{item.CurrentValue:N0}/{item.TargetValue:N0}]"
                    : "[LOCKED]";
                string dropTag = !string.IsNullOrWhiteSpace(def.RewardBadgeTag) ? $" [BADGE: {def.RewardBadgeTag}]" : string.Empty;
                string rowText = $"{prefix}{dropTag} {def.Name} (+${def.RewardCurrency:N0}) — {def.Description}";
                dialog.AddListButton(rowText, closeOnClick: false);
            }
        }

        public static void ShowMasteryTracksDialog(PlayerAccountRecord account, Action? onChanged = null)
        {
            if (account == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var allProgress = AccountContainer.GetAchievementProgress(latest.Id);
            var tracks = AccountContainer.GetTrackSummaries(latest.Id);
            int totalUnlocked = allProgress.Count(p => p.Unlocked);
            int totalPct = allProgress.Count > 0 ? (int) Math.Round(100.0 * totalUnlocked / allProgress.Count) : 0;

            var dialog = DialogManager.Instance.ShowList(
                $"{latest.DisplayName} — Per-Instrument & Career Mastery");

            var allBtn = dialog.AddListButton(
                $"All Achievements — {totalUnlocked}/{allProgress.Count} ({totalPct}%)",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowAchievementsDialog(latest, trackFilter: null, onChanged: onChanged);
                },
                closeOnClick: false);
            allBtn.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            foreach (var track in tracks)
            {
                string capturedId = track.TrackId;
                string status = track.UnlockedCount == track.TotalCount && track.TotalCount > 0
                    ? "[MASTERED] "
                    : string.Empty;
                var btn = dialog.AddListButton(
                    $"{status}{track.DisplayName} — {track.UnlockedCount}/{track.TotalCount} ({track.Percent}%)",
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        ShowAchievementsDialog(latest, trackFilter: capturedId, onChanged: onChanged);
                    },
                    closeOnClick: false);

                if (track.UnlockedCount == track.TotalCount && track.TotalCount > 0)
                {
                    btn.SetBackgroundAndTextColor(UNLOCKED_ROW_COLOR);
                }
            }
        }

        public static void ShowBadgePickerDialog(
            PlayerAccountRecord account,
            Action? onChanged = null,
            bool returnToAchievements = false,
            string? returnTrackFilter = null)
        {
            if (account == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var owned = AccountContainer.GetOwnedBadges(latest.Id);
            var allBadges = AccountContainer.GetAllBadges();
            string currentId = latest.EquippedBadgeId ?? string.Empty;

            var dialog = DialogManager.Instance.ShowList(
                $"{latest.DisplayName} — Equip Flex Badge ({owned.Count}/{allBadges.Count} Unlocked)");

            if (returnToAchievements)
            {
                var backBtn = dialog.AddListButton(
                    "<- Back to Achievements",
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        ShowAchievementsDialog(latest, trackFilter: returnTrackFilter, onChanged: onChanged);
                    },
                    closeOnClick: false);
                backBtn.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);
            }

            bool noneEquipped = string.IsNullOrWhiteSpace(currentId);
            var noneBtn = dialog.AddListButton(
                noneEquipped ? "[EQUIPPED] None (Hide Badge)" : "None (Hide Badge)",
                () =>
                {
                    AccountContainer.SetEquippedBadge(latest.Id, null);
                    ToastManager.ToastSuccess($"Unequipped badge for {latest.DisplayName}");
                    onChanged?.Invoke();
                    DialogManager.Instance.ClearDialog();
                    if (returnToAchievements)
                    {
                        ShowAchievementsDialog(latest, trackFilter: returnTrackFilter, onChanged: onChanged);
                    }
                },
                closeOnClick: false);
            if (noneEquipped)
            {
                noneBtn.SetBackgroundAndTextColor(UNLOCKED_ROW_COLOR);
            }

            if (owned.Count == 0)
            {
                var empty = dialog.AddListButton(
                    "No badges unlocked yet — complete your first song to earn [ROOKIE]!",
                    closeOnClick: false);
                empty.DisableButton();
            }
            else
            {
                foreach (var badge in owned)
                {
                    bool isEquipped = string.Equals(currentId, badge.Id, StringComparison.OrdinalIgnoreCase);
                    string prefix = isEquipped ? "[EQUIPPED] " : string.Empty;
                    string capturedId = badge.Id;
                    string capturedTag = badge.Tag;
                    var btn = dialog.AddListButton(
                        $"{prefix}[{badge.Tag}] {badge.Name} — {badge.Description}",
                        () =>
                        {
                            if (AccountContainer.SetEquippedBadge(latest.Id, capturedId))
                            {
                                ToastManager.ToastSuccess($"{latest.DisplayName} equipped [{capturedTag}]");
                                onChanged?.Invoke();
                            }

                            DialogManager.Instance.ClearDialog();
                            if (returnToAchievements)
                            {
                                ShowAchievementsDialog(latest, trackFilter: returnTrackFilter, onChanged: onChanged);
                            }
                        },
                        closeOnClick: false);

                    if (isEquipped)
                    {
                        btn.SetBackgroundAndTextColor(UNLOCKED_ROW_COLOR);
                    }
                }
            }

            // Show locked badges below as chase goals
            var ownedIds = owned.Select(b => b.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var locked in allBadges.Where(b => !ownedIds.Contains(b.Id)))
            {
                var lockedBtn = dialog.AddListButton(
                    $"[LOCKED] [{locked.Tag}] {locked.Name} — {locked.Description}",
                    closeOnClick: false);
                lockedBtn.DisableButton();
            }
        }

        public static void ShowWalletLedgerDialog(PlayerAccountRecord account, Action? onChanged = null)
        {
            if (account == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var entries = AccountContainer.GetRecentLedger(latest.Id, limit: 30);

            var dialog = DialogManager.Instance.ShowList(
                $"{latest.DisplayName} — Wallet Ledger (${latest.CurrencyBalance:N0})");

            var backBtn = dialog.AddListButton(
                "<- Back to Achievements & Stats",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowAchievementsDialog(latest, onChanged: onChanged);
                },
                closeOnClick: false);
            backBtn.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            if (entries.Count == 0)
            {
                var empty = dialog.AddListButton("No wallet transactions yet. Complete a song to start earning!", closeOnClick: false);
                empty.DisableButton();
                return;
            }

            foreach (var entry in entries)
            {
                string sign = entry.Delta >= 0 ? "+" : "-";
                string date = entry.Timestamp.ToLocalTime().ToString("MMM d HH:mm");
                string text = $"{sign}${Math.Abs(entry.Delta):N0}  ({entry.Source})  {entry.Description}  [Bal: ${entry.BalanceAfter:N0}]  {date}";
                var row = dialog.AddListButton(text, closeOnClick: false);
                row.SetBackgroundAndTextColor(entry.Delta >= 0 ? LEDGER_CREDIT_COLOR : LEDGER_DEBIT_COLOR);
            }
        }
    }
}
