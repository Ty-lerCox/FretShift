#nullable enable
using System;
using System.Linq;
using UnityEngine;
using YARG.Menu.Data;
using YARG.Menu.Persistent;

namespace YARG.Accounts
{
    /// <summary>
    /// Native <see cref="DialogManager"/> dialogs for creating/renaming Player Accounts
    /// and browsing Achievements, Career Stats, and Wallet Ledger without modifying Unity scenes/prefabs.
    /// </summary>
    public static class AccountDialogs
    {
        private static readonly Color SUMMARY_ROW_COLOR = new(0.16f, 0.24f, 0.38f, 1f);
        private static readonly Color UNLOCKED_ROW_COLOR = new(0.14f, 0.42f, 0.24f, 1f);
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

        public static void ShowAchievementsDialog(PlayerAccountRecord account)
        {
            if (account == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var stats = AccountContainer.GetAggregateStats(latest.Id);
            var progress = AccountContainer.GetAchievementProgress(latest.Id);
            int unlockedCount = progress.Count(p => p.Unlocked);
            int linkedProfiles = AccountContainer.GetLinkedProfileCount(latest.Id);

            var dialog = DialogManager.Instance.ShowList(
                $"{latest.DisplayName} — ${latest.CurrencyBalance:N0} ({unlockedCount}/{progress.Count} Achievements)");

            var walletRow = dialog.AddListButton(
                $"Wallet: ${stats.CurrencyBalance:N0}  |  Lifetime Earned: ${stats.LifetimeCurrencyEarned:N0}  |  Linked Rigs: {linkedProfiles}",
                closeOnClick: false);
            walletRow.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            var careerRow = dialog.AddListButton(
                $"Songs: {stats.TotalSongsCompleted:N0} ({stats.UniqueSongsCompleted:N0} unique)  |  Stars: {stats.TotalBestStars:N0} ({stats.TotalGoldStarSongs:N0} Gold)  |  FCs: {stats.TotalFcSongs:N0}",
                closeOnClick: false);
            careerRow.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            var skillRow = dialog.AddListButton(
                $"Core-4 Instruments: {stats.CoreFourCount}/4  |  Best Streak: {stats.MaxNoteStreak:N0}  |  Best Band: {stats.BestBandScore:N0}",
                closeOnClick: false);
            skillRow.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            var ledgerBtn = dialog.AddListButton(
                "View Recent Wallet Ledger ->",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowWalletLedgerDialog(latest);
                },
                closeOnClick: false);
            ledgerBtn.SetBackgroundAndTextColor(MenuData.Colors.ConfirmButton);

            var unlockedItems = progress
                .Where(p => p.Unlocked)
                .OrderByDescending(p => p.UnlockedAt)
                .ThenBy(p => p.Definition.Name, StringComparer.CurrentCultureIgnoreCase);

            foreach (var item in unlockedItems)
            {
                var def = item.Definition;
                string rowText = $"[UNLOCKED +${def.RewardCurrency:N0}] {def.Name} — {def.Description}";
                var btn = dialog.AddListButton(rowText, closeOnClick: false);
                btn.SetBackgroundAndTextColor(UNLOCKED_ROW_COLOR);
            }

            var lockedItems = progress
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
                string rowText = $"{prefix} {def.Name} (+${def.RewardCurrency:N0}) — {def.Description}";
                dialog.AddListButton(rowText, closeOnClick: false);
            }
        }

        public static void ShowWalletLedgerDialog(PlayerAccountRecord account)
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
                    ShowAchievementsDialog(latest);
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
