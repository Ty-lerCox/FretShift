#nullable enable
using System;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YARG.Menu;
using YARG.Menu.Data;
using YARG.Menu.Persistent;
using YARG.Tour;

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

        private static async Cysharp.Threading.Tasks.UniTaskVoid OpenFullScreenAccountHubAsync(Action? onChanged)
        {
            await Cysharp.Threading.Tasks.UniTask.Yield();
            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                DialogManager.Instance.ClearDialog();
            }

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
                YARG.UI.Material10Ft.CouchSessionService.SetActiveAccount(account.Id);
                OpenFullScreenAccountHubAsync(onChanged).Forget();
                return;
            }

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

            var personalArena = SplitCareerCalculator.GetArenaRank(stats.PersonalArenaXp);
            var personalSession = SplitCareerCalculator.GetSessionProRank(stats.PersonalSessionProXp);
            var splitRow = dialog.AddListButton(
                $"Personal Arena: Rank {personalArena.Rank} ({personalArena.Title})  |  Session Pro: Rank {personalSession.Rank} ({personalSession.Title})",
                closeOnClick: false);
            splitRow.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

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

        // ---- Band Hub & Split Career Dialogs (Milestone 3) ----

        public static void ShowBandHubDialog(Action? onChanged = null, Guid? founderAccountId = null)
        {
            if (MenuManager.Instance != null)
            {
                OpenFullScreenBandSelectAsync(onChanged).Forget();
                return;
            }

            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var band = AccountContainer.GetActiveBand();
            if (band == null)
            {
                ShowCreateBandDialog(founderAccountId, _ =>
                {
                    onChanged?.Invoke();
                });
                return;
            }

            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            var arena = SplitCareerCalculator.GetArenaRank(band.ArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(band.SessionProXp);
            var members = AccountContainer.GetBandMembers(band.Id);

            var dialog = DialogManager.Instance.ShowList(
                $"Band Hub — {band.BandName} (Era {era.EraNumber}: {era.EraName})");

            string fanGoal = era.IsMaxEra
                ? $"{band.TotalFans:N0} Fans (MAX ERA)"
                : $"{band.TotalFans:N0} / {era.NextEraMinFans:N0} Fans to Era {era.EraNumber + 1}";
            var eraRow = dialog.AddListButton(
                $"Era {era.EraNumber}: {era.EraName}  |  Transport: {era.TransportName}  |  {fanGoal}",
                closeOnClick: false);
            eraRow.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            string arenaProgress = arena.IsMaxRank
                ? $"{arena.CurrentXp:N0} XP (MAX)"
                : $"{arena.CurrentXp:N0} / {arena.NextRankXp:N0} XP";
            var arenaRow = dialog.AddListButton(
                $"Arena Tour (Plastic): Rank {arena.Rank} — {arena.Title}  [{arenaProgress}]",
                closeOnClick: false);
            arenaRow.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            string sessionProgress = session.IsMaxRank
                ? $"{session.CurrentXp:N0} XP (MAX)"
                : $"{session.CurrentXp:N0} / {session.NextRankXp:N0} XP";
            var sessionRow = dialog.AddListButton(
                $"Session Pro (Real Inst): Rank {session.Rank} — {session.Title}  [{sessionProgress}]",
                closeOnClick: false);
            sessionRow.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            var switchBtn = dialog.AddListButton(
                "Switch / Create / Rename Band ->",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowBandPickerDialog(onChanged, founderAccountId);
                },
                closeOnClick: false);
            switchBtn.SetBackgroundAndTextColor(ACTION_ROW_COLOR);

            var tourBtn = dialog.AddListButton(
                $"Open Era Tour Mode & Wager Gigs ({band.TotalGigsCompleted} Gigs Cleared) ->",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    TourDialogs.ShowTourHubDialog(onChanged);
                },
                closeOnClick: false);
            tourBtn.SetBackgroundAndTextColor(MenuData.Colors.ConfirmButton);

            var shopAccount = AccountContainer.GetAccount(founderAccountId ?? TourSessionManager.ResolvePrimarySeatedAccountId());
            if (shopAccount != null)
            {
                var shopBtn = dialog.AddListButton(
                    $"Open Gear Shop ({shopAccount.DisplayName}: ${shopAccount.CurrencyBalance:N0}) ->",
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        TourDialogs.ShowGearShopDialog(shopAccount, categoryFilter: null, onChanged: onChanged);
                    },
                    closeOnClick: false);
                shopBtn.SetBackgroundAndTextColor(ACTION_ROW_COLOR);
            }

            var runsBtn = dialog.AddListButton(
                $"Recent Band Runs ({band.TotalSongsPlayed:N0} songs played) ->",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowBandRunsDialog(band, onChanged, founderAccountId);
                },
                closeOnClick: false);
            runsBtn.SetBackgroundAndTextColor(MenuData.Colors.ConfirmButton);

            if (members.Count == 0)
            {
                var empty = dialog.AddListButton("Roster: Complete a song with a Player Account to join this Band.", closeOnClick: false);
                empty.DisableButton();
            }
            else
            {
                foreach (var member in members)
                {
                    var badge = AccountContainer.GetBadgeInfo(member.EquippedBadgeId);
                    string badgeTag = badge != null ? $" [{badge.Tag}]" : string.Empty;
                    var mRow = dialog.AddListButton(
                        $"Member: {member.DisplayName}{badgeTag}  —  {member.RoleLabel}",
                        closeOnClick: false);
                    mRow.SetBackgroundAndTextColor(UNLOCKED_ROW_COLOR);
                }
            }
        }

        private static async UniTaskVoid OpenFullScreenBandSelectAsync(Action? onChanged)
        {
            await UniTask.Yield();
            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                DialogManager.Instance.ClearDialog();
            }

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

            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var bands = AccountContainer.GetAllBands();
            var activeBand = AccountContainer.GetActiveBand();

            var dialog = DialogManager.Instance.ShowList("Select or Manage Band");

            var backBtn = dialog.AddListButton(
                "<- Back to Band Hub",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowBandHubDialog(onChanged, founderAccountId);
                },
                closeOnClick: false);
            backBtn.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            foreach (var band in bands)
            {
                bool isActive = activeBand != null && band.Id == activeBand.Id;
                var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
                string prefix = isActive ? "[ACTIVE] " : string.Empty;
                Guid capturedId = band.Id;
                string capturedName = band.BandName;

                var btn = dialog.AddListButton(
                    $"{prefix}{band.BandName} — Era {era.EraNumber} ({era.TransportName}) | {band.TotalFans:N0} Fans",
                    () =>
                    {
                        AccountContainer.SetActiveBand(capturedId);
                        ToastManager.ToastSuccess($"Active Band: {capturedName}");
                        onChanged?.Invoke();
                        DialogManager.Instance.ClearDialog();
                        ShowBandHubDialog(onChanged, founderAccountId);
                    },
                    closeOnClick: false);

                if (isActive)
                {
                    btn.SetBackgroundAndTextColor(UNLOCKED_ROW_COLOR);
                }
            }

            if (activeBand != null)
            {
                var renameBtn = dialog.AddListButton(
                    $"Rename '{activeBand.BandName}'",
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        ShowRenameBandDialog(activeBand, () =>
                        {
                            onChanged?.Invoke();
                        });
                    },
                    closeOnClick: false);
                renameBtn.SetBackgroundAndTextColor(ACTION_ROW_COLOR);
            }

            var newBtn = dialog.AddListButton(
                "+ Create New Band",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowCreateBandDialog(founderAccountId, _ =>
                    {
                        onChanged?.Invoke();
                    });
                },
                closeOnClick: false);
            newBtn.SetBackgroundAndTextColor(MenuData.Colors.ConfirmButton);
        }

        public static void ShowCreateBandDialog(Guid? founderAccountId, Action<BandRecord> onCreated)
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            DialogManager.Instance.ShowRenameDialog("New Band Name", input =>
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
            if (band == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            DialogManager.Instance.ShowRenameDialog($"Rename {band.BandName}", input =>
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
            if (band == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var runs = AccountContainer.GetRecentBandRuns(band.Id, limit: 25);
            var dialog = DialogManager.Instance.ShowList($"{band.BandName} — Recent Runs");

            var backBtn = dialog.AddListButton(
                "<- Back to Band Hub",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowBandHubDialog(onChanged, founderAccountId);
                },
                closeOnClick: false);
            backBtn.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);

            if (runs.Count == 0)
            {
                var empty = dialog.AddListButton("No songs completed with this Band yet!", closeOnClick: false);
                empty.DisableButton();
                return;
            }

            foreach (var run in runs)
            {
                string trackTag = (CareerTrackMode) run.TrackMode switch
                {
                    CareerTrackMode.SessionPro => "[SESSION PRO]",
                    CareerTrackMode.Hybrid     => "[HYBRID]",
                    _                          => "[ARENA]",
                };
                string starText = run.BandStars >= 6 ? "GOLD*" : $"{run.BandStars}*";
                string xpPart = run.ArenaXpEarned > 0 && run.SessionProXpEarned > 0
                    ? $"Arena +{run.ArenaXpEarned} / Session +{run.SessionProXpEarned} XP"
                    : run.SessionProXpEarned > 0
                        ? $"Session +{run.SessionProXpEarned} XP"
                        : $"Arena +{run.ArenaXpEarned} XP";
                string date = run.CompletedAt.ToLocalTime().ToString("MMM d HH:mm");

                var row = dialog.AddListButton(
                    $"{trackTag} {run.SongName} ({starText})  |  +{run.FansEarned:N0} Fans  |  {xpPart}  [{date}]",
                    closeOnClick: false);
                row.SetBackgroundAndTextColor(LEDGER_CREDIT_COLOR);
            }
        }

        /// <summary>
        /// Reusable 1-click "Pass the Instrument" dialog for Pre-Song Lobby and Stage Dock.
        /// Lists all Players (with wallet &amp; badge), Play as Guest, and + Quick New Player.
        /// </summary>
        public static void ShowSwapPlayerForRigDialog(YARG.Core.Game.YargProfile rigProfile, Action? onSwapped = null)
        {
            if (rigProfile == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var rigStatus = InstrumentRigService.BuildRigStatus(rigProfile);
            var activeId = AccountContainer.GetActiveAccountId(rigProfile.Id);
            bool isGuest = AccountContainer.IsExplicitGuestOverride(rigProfile.Id);

            var dialog = DialogManager.Instance.ShowList($"Who Is Playing {rigStatus.RigName}?");
            var accounts = AccountContainer.GetAllAccounts();

            foreach (var acc in accounts)
            {
                var captured = acc;
                bool isCurrent = !isGuest && activeId.HasValue && activeId.Value == captured.Id;
                var badge = AccountContainer.GetEquippedBadge(captured.Id);
                string badgePart = badge != null ? $" [{badge.Tag}]" : string.Empty;
                string label = $"{captured.DisplayName}{badgePart}  |  ${captured.CurrencyBalance:N0}{(isCurrent ? "  [Playing]" : string.Empty)}";

                var btn = dialog.AddListButton(label, () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    InstrumentRigService.SwapRigPlayer(rigProfile.Id, captured.Id, isExplicitGuest: false, persistLastUsed: true);
                    ToastManager.ToastSuccess($"{rigStatus.RigName} -> {captured.DisplayName}");
                    onSwapped?.Invoke();
                });
                if (isCurrent)
                {
                    btn.SetBackgroundAndTextColor(UNLOCKED_ROW_COLOR);
                }
            }

            var guestBtn = dialog.AddListButton(
                $"Play as Guest (Band Score Only){(isGuest ? "  [Playing]" : string.Empty)}",
                () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    InstrumentRigService.SwapRigPlayer(rigProfile.Id, null, isExplicitGuest: true, persistLastUsed: false);
                    ToastManager.ToastInformation($"{rigStatus.RigName} -> Guest");
                    onSwapped?.Invoke();
                });
            if (isGuest)
            {
                guestBtn.SetBackgroundAndTextColor(SUMMARY_ROW_COLOR);
            }

            var newBtn = dialog.AddListButton("+ Quick New Player", () =>
            {
                DialogManager.Instance?.ClearDialog();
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
            });
            newBtn.SetBackgroundAndTextColor(ACTION_ROW_COLOR);
        }
    }
}
