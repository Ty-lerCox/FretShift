#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YARG.Accounts;
using YARG.Core.Song;
using YARG.Menu;
using YARG.Menu.Data;
using YARG.Menu.Persistent;
using YARG.Tour.UI;

namespace YARG.Tour
{
    /// <summary>
    /// Native <see cref="DialogManager"/> dialogs for Milestone 4 (Era Tour Mode, Dynamic Gig Contracts,
    /// Player's Choice Song Picker, Reroll, and Gig History) and Milestone 5 (Gear Shop, Cosmetics Locker,
    /// and Promoter Wager Gigs).
    /// </summary>
    public static class TourDialogs
    {
        private static readonly Color SUMMARY_COLOR = new(0.16f, 0.24f, 0.38f, 1f);
        private static readonly Color CLEARED_COLOR = new(0.14f, 0.42f, 0.24f, 1f);
        private static readonly Color ACTION_COLOR = new(0.22f, 0.32f, 0.52f, 1f);
        private static readonly Color WAGER_COLOR = new(0.48f, 0.20f, 0.14f, 1f);
        private static readonly Color PRESTIGE_COLOR = new(0.48f, 0.36f, 0.10f, 1f);

        /// <summary>
        /// Displays an explicit Full-Gig Commitment confirmation before forfeiting an in-progress Tour Gig.
        /// Never clears the band's committed <c>ActiveTourId</c> — only forfeits the current gig attempt.
        /// </summary>
        public static void ShowForfeitGigConfirmation(Action onForfeit)
        {
            if (DialogManager.Instance == null)
            {
                onForfeit();
                return;
            }

            if (DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var session = TourSessionManager.ActiveSession;
            string wagerWarning = session != null && session.Gig.IsWager && session.Gig.WagerBuyIn > 0
                ? $" Your ${session.Gig.WagerBuyIn:N0} wager buy-in will also be forfeited."
                : string.Empty;

            var btn = YARG.Settings.Metadata.PresetSubTab.ShowCompactConfirmation(
                "Forfeit Tour Gig?",
                $"You're in the middle of a Tour Gig — quitting early forfeits gig rewards!{wagerWarning}\nFinish the set or confirm Forfeit Gig.",
                "Menu.Common.Confirm",
                MenuData.Colors.CancelButton,
                () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    onForfeit();
                },
                cancelColor: MenuData.Colors.BrightButton);

            if (btn != null && btn.Text != null)
            {
                btn.Text.text = "Forfeit Gig";
            }
        }

        // ---- Milestone 4: Tour Mode Hub ----

        public static void ShowTourHubDialog(Action? onChanged = null)
        {
            if (MenuManager.Instance != null)
            {
                OpenFullScreenTourFlowAsync(onChanged).Forget();
                return;
            }

            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var band = AccountContainer.GetActiveBand();
            if (band == null)
            {
                ToastManager.ToastWarning("Create or select a Band first.");
                return;
            }

            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            var passedIds = AccountContainer.GetPassedGigIds(band.Id);
            var primaryAccount = AccountContainer.GetAccount(TourSessionManager.ResolvePrimarySeatedAccountId());
            int forgeTokens = primaryAccount?.ForgeTokens ?? 0;

            var dialog = DialogManager.Instance.ShowList(
                $"Tour Mode — {band.BandName} (Era {era.EraNumber}: {era.EraName})");

            string fanText = era.IsMaxEra
                ? $"{band.TotalFans:N0} Fans (MAX ERA)"
                : $"{band.TotalFans:N0} / {era.NextEraMinFans:N0} Fans to Era {era.EraNumber + 1}";
            var statusRow = dialog.AddListButton(
                $"Transport: {era.TransportName}  |  {fanText}  |  Gigs Cleared: {band.TotalGigsCompleted}  |  Forge Tokens: {forgeTokens}",
                closeOnClick: false);
            statusRow.SetBackgroundAndTextColor(SUMMARY_COLOR);

            var last = TourSessionManager.LastCompletedResult;
            if (last != null)
            {
                string outcomeTag = last.Passed ? "LAST GIG CLEARED" : "LAST GIG FAILED";
                var lastRow = dialog.AddListButton(
                    $"{outcomeTag}: {last.GigName} ({last.AverageStars:0.0}* avg, {last.AveragePercent * 100f:0}%)",
                    closeOnClick: false);
                lastRow.SetBackgroundAndTextColor(last.Passed ? CLEARED_COLOR : WAGER_COLOR);
            }

            // Classic Rock Band & Guitar Hero Tour Campaigns
            var campaigns = TourSessionManager.TourCatalog.GetCampaigns(includeWagers: false);
            foreach (var campaign in campaigns)
            {
                var capturedCampaign = campaign;
                var campaignGigs = TourSessionManager.TourCatalog.GetGigsForCampaign(campaign.Id);
                int cleared = campaignGigs.Count(g => passedIds.Contains(g.Id));
                int unlockedCount = campaignGigs.Count(g => band.CurrentEra >= g.RequiredEra);

                var btn = dialog.AddListButton(
                    $"{campaign.Name} [{campaign.BandFormat}]  —  {cleared}/{campaignGigs.Count} Gigs Cleared ({unlockedCount} Unlocked) ->",
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        ShowCampaignGigsDialog(band, capturedCampaign, onChanged);
                    },
                    closeOnClick: false);
                btn.SetBackgroundAndTextColor(cleared == campaignGigs.Count && campaignGigs.Count > 0 ? CLEARED_COLOR : ACTION_COLOR);
            }

            // Milestone 5: Promoter Wager Gigs
            var wagerGigs = TourSessionManager.TourCatalog.GetWagerGigs();
            var wagerBtn = dialog.AddListButton(
                $"Promoter Wager Gigs ({wagerGigs.Count} High-Stakes Contracts — Win Big Cash, Fans & Forge Tokens) ->",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowWagerGigsDialog(band, onChanged);
                },
                closeOnClick: false);
            wagerBtn.SetBackgroundAndTextColor(WAGER_COLOR);

            // Gear Shop & Band Hub shortcuts
            if (primaryAccount != null)
            {
                var shopBtn = dialog.AddListButton(
                    $"Gear Shop & Cosmetics ({primaryAccount.DisplayName}: ${primaryAccount.CurrencyBalance:N0}) ->",
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        ShowGearShopDialog(primaryAccount, categoryFilter: null, onChanged: onChanged, returnToTour: true);
                    },
                    closeOnClick: false);
                shopBtn.SetBackgroundAndTextColor(PRESTIGE_COLOR);
            }

            var bandBtn = dialog.AddListButton(
                "Band Hub (Split Career Ranks, Roster & Switch Band) ->",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    AccountDialogs.ShowBandHubDialog(onChanged);
                },
                closeOnClick: false);
            bandBtn.SetBackgroundAndTextColor(SUMMARY_COLOR);
        }

        private static async UniTaskVoid OpenFullScreenTourFlowAsync(Action? onChanged)
        {
            // Defer one frame so callers inside Overshell or Dialog callbacks finish cleanly before switching menus
            await UniTask.Yield();
            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                DialogManager.Instance.ClearDialog();
            }

            if (MenuManager.Instance == null)
            {
                return;
            }

            var band = AccountContainer.GetActiveBand();
            MenuManager.Instance.OpenOrFocusMenu(
                band != null ? MenuManager.Menu.TourHub : MenuManager.Menu.BandSelect);
            onChanged?.Invoke();
        }

        private static async UniTaskVoid OpenFullScreenGearShopAsync(Action? onChanged)
        {
            await UniTask.Yield();
            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                DialogManager.Instance.ClearDialog();
            }

            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop);
            }

            onChanged?.Invoke();
        }

        public static void ShowCampaignGigsDialog(BandRecord band, TourCampaignSummary campaign, Action? onChanged = null)
        {
            if (MenuManager.Instance != null)
            {
                TourHubMenu.FocusGigOnNextOpen(null, campaign.Id);
                OpenFullScreenTourFlowAsync(onChanged).Forget();
                return;
            }

            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var gigs = TourSessionManager.TourCatalog.GetGigsForCampaign(campaign.Id);
            var passedIds = AccountContainer.GetPassedGigIds(band.Id);
            var playablePool = TourSessionManager.BuildSongCandidates(out _);
            var fullPool = TourSessionManager.BuildFullLibraryCandidates(out _);

            var dialog = DialogManager.Instance.ShowList(
                $"{campaign.Name} [{campaign.BandFormat}] — {band.BandName} (Era {band.CurrentEra})");

            var backBtn = dialog.AddListButton(
                "<- Back to Tour Hub",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowTourHubDialog(onChanged);
                },
                closeOnClick: false);
            backBtn.SetBackgroundAndTextColor(SUMMARY_COLOR);

            foreach (var gig in gigs)
            {
                var capturedGig = gig;
                bool unlocked = band.CurrentEra >= gig.RequiredEra;
                bool cleared = passedIds.Contains(gig.Id);
                var readiness = TourSlotMatcher.EvaluateGigReadiness(gig, playablePool, fullPool);

                string readyTag;
                if (readiness.RequiredSlots == 0 || readiness.IsFullyReady)
                {
                    readyTag = "[READY]";
                }
                else if (readiness.MissingRequired > 0)
                {
                    readyTag = $"[{readiness.MissingRequired} MISSING]";
                }
                else
                {
                    readyTag = $"[SWITCH INSTRUMENTS {readiness.InstalledPlayable}/{readiness.RequiredSlots}]";
                }

                if (!unlocked)
                {
                    long reqFans = gig.RequiredEra switch
                    {
                        2 => 500L,
                        3 => 2_500L,
                        4 => 10_000L,
                        _ => 0L,
                    };
                    var locked = dialog.AddListButton(
                        $"[ERA {gig.RequiredEra} — {reqFans:N0} FANS] {gig.Name} ({gig.VenueName}, {gig.Slots.Count} songs) {readyTag}",
                        closeOnClick: false);
                    locked.DisableButton();
                    continue;
                }

                string prefix = cleared ? "[CLEARED] " : gig.IsHeadliner ? "[HEADLINER] " : string.Empty;
                string tokenPart = gig.ForgeTokenReward > 0 ? $" | +{gig.ForgeTokenReward} Forge Token" : string.Empty;
                string modPart = TourCatalog.FormatModifierSummary(gig);

                var btn = dialog.AddListButton(
                    $"{prefix}[Era {gig.RequiredEra}] {gig.Name} ({gig.VenueName}) {readyTag}  |  +${gig.BonusCash:N0}, +{gig.BonusFans:N0} Fans{tokenPart}  [{modPart}]",
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        var rolled = TourSessionManager.RollSlotsForGig(capturedGig, out var byHash);
                        ShowGigContractDialog(band, capturedGig, rolled, byHash, rerollUsed: false, onChanged: onChanged);
                    },
                    closeOnClick: false);

                if (cleared)
                {
                    btn.SetBackgroundAndTextColor(CLEARED_COLOR);
                }
                else if (gig.IsHeadliner)
                {
                    btn.SetBackgroundAndTextColor(PRESTIGE_COLOR);
                }
            }
        }

        public static void ShowEraGigsDialog(BandRecord band, int eraNumber, string eraTitle, Action? onChanged = null)
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var gigs = TourSessionManager.TourCatalog.GetStandardGigsForEra(eraNumber);
            var passedIds = AccountContainer.GetPassedGigIds(band.Id);

            var dialog = DialogManager.Instance.ShowList($"{band.BandName} — {eraTitle}");

            var backBtn = dialog.AddListButton(
                "<- Back to Tour Hub",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowTourHubDialog(onChanged);
                },
                closeOnClick: false);
            backBtn.SetBackgroundAndTextColor(SUMMARY_COLOR);

            foreach (var gig in gigs)
            {
                var capturedGig = gig;
                bool cleared = passedIds.Contains(gig.Id);
                string prefix = cleared ? "[CLEARED] " : gig.IsHeadliner ? "[HEADLINER] " : string.Empty;
                string tokenPart = gig.ForgeTokenReward > 0 ? $" | +{gig.ForgeTokenReward} Forge Token" : string.Empty;
                string modPart = TourCatalog.FormatModifierSummary(gig);

                var btn = dialog.AddListButton(
                    $"{prefix}{gig.Name} ({gig.VenueName}, {gig.Slots.Count} songs)  |  +${gig.BonusCash:N0}, +{gig.BonusFans:N0} Fans{tokenPart}  [{modPart}]",
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        var rolled = TourSessionManager.RollSlotsForGig(capturedGig, out var byHash);
                        ShowGigContractDialog(band, capturedGig, rolled, byHash, rerollUsed: false, onChanged: onChanged);
                    },
                    closeOnClick: false);

                if (cleared)
                {
                    btn.SetBackgroundAndTextColor(CLEARED_COLOR);
                }
                else if (gig.IsHeadliner)
                {
                    btn.SetBackgroundAndTextColor(PRESTIGE_COLOR);
                }
            }
        }

        public static void ShowWagerGigsDialog(BandRecord band, Action? onChanged = null)
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var payer = AccountContainer.GetAccount(TourSessionManager.ResolvePrimarySeatedAccountId());
            long wallet = payer?.CurrencyBalance ?? 0;
            var wagers = TourSessionManager.TourCatalog.GetWagerGigs();

            var dialog = DialogManager.Instance.ShowList(
                $"Promoter Wager Circuit — {payer?.DisplayName ?? "No Account"} (${wallet:N0})");

            var backBtn = dialog.AddListButton(
                "<- Back to Tour Hub",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowTourHubDialog(onChanged);
                },
                closeOnClick: false);
            backBtn.SetBackgroundAndTextColor(SUMMARY_COLOR);

            var infoRow = dialog.AddListButton(
                "High-risk cash sinks: Pay the Buy-In upfront. Pass all conditions to win huge Cash, Fans & AI Forge Tokens — fail or quit early and forfeit your buy-in!",
                closeOnClick: false);
            infoRow.SetBackgroundAndTextColor(WAGER_COLOR);

            foreach (var gig in wagers)
            {
                var capturedGig = gig;
                bool eraOk = band.CurrentEra >= gig.RequiredEra;
                bool canAfford = wallet >= gig.WagerBuyIn;
                string modPart = TourCatalog.FormatModifierSummary(gig);

                if (!eraOk)
                {
                    var locked = dialog.AddListButton(
                        $"[ERA {gig.RequiredEra} REQUIRED] {gig.Name} — Buy-In: ${gig.WagerBuyIn:N0} -> Win: ${gig.BonusCash:N0} + {gig.ForgeTokenReward} Forge Tokens",
                        closeOnClick: false);
                    locked.DisableButton();
                    continue;
                }

                string status = canAfford ? $"[BUY-IN ${gig.WagerBuyIn:N0}]" : $"[NEED ${gig.WagerBuyIn:N0}]";
                var btn = dialog.AddListButton(
                    $"{status} {gig.Name} ({gig.Slots.Count} songs) -> Win +${gig.BonusCash:N0}, +{gig.BonusFans:N0} Fans, +{gig.ForgeTokenReward} Forge Tokens [{modPart}]",
                    () =>
                    {
                        if (!canAfford)
                        {
                            ToastManager.ToastWarning($"Need ${capturedGig.WagerBuyIn:N0} in {payer?.DisplayName ?? "account"}'s wallet (Current: ${wallet:N0}).");
                            return;
                        }

                        DialogManager.Instance.ClearDialog();
                        var rolled = TourSessionManager.RollSlotsForGig(capturedGig, out var byHash);
                        ShowGigContractDialog(band, capturedGig, rolled, byHash, rerollUsed: false, onChanged: onChanged);
                    },
                    closeOnClick: false);
                if (canAfford)
                {
                    btn.SetBackgroundAndTextColor(WAGER_COLOR);
                }
            }
        }

        public static void ShowGigContractDialog(
            BandRecord band,
            TourGigDefinition gig,
            List<RolledGigSlot> rolledSlots,
            Dictionary<string, SongEntry> songsByHash,
            bool rerollUsed,
            Action? onChanged = null)
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var payerId = TourSessionManager.ResolvePrimarySeatedAccountId();
            var payer = AccountContainer.GetAccount(payerId);

            var dialog = DialogManager.Instance.ShowList(
                $"{gig.Name} — {gig.VenueName} ({gig.Slots.Count} Songs)");

            var descRow = dialog.AddListButton(gig.Description, closeOnClick: false);
            descRow.SetBackgroundAndTextColor(SUMMARY_COLOR);

            string rewardLine = gig.IsWager
                ? $"BUY-IN: ${gig.WagerBuyIn:N0} ({payer?.DisplayName ?? "None"})  |  WIN: +${gig.BonusCash:N0}, +{gig.BonusFans:N0} Fans, +{gig.ForgeTokenReward} Forge Tokens"
                : $"REWARD: +${gig.BonusCash:N0} Cash, +{gig.BonusFans:N0} Fans{(gig.ForgeTokenReward > 0 ? $", +{gig.ForgeTokenReward} Forge Token(s)" : string.Empty)}";
            var rewardRow = dialog.AddListButton(
                $"{rewardLine}  |  {TourCatalog.FormatModifierSummary(gig)}",
                closeOnClick: false);
            rewardRow.SetBackgroundAndTextColor(gig.IsWager ? WAGER_COLOR : SUMMARY_COLOR);

            // Rolled setlist slots
            for (int i = 0; i < rolledSlots.Count; i++)
            {
                var slot = rolledSlots[i];
                int slotIdx = i;

                if (slot.Rule.Kind == GigSlotKind.RequiredSong)
                {
                    string expectedLabel = $"{slot.Rule.RequiredTitle} — {slot.Rule.RequiredArtist}";
                    string packTag = !string.IsNullOrWhiteSpace(slot.Rule.RequiredSourceHint)
                        ? slot.Rule.RequiredSourceHint!.ToUpperInvariant()
                        : "CLASSIC";

                    if (slot.AssignedSong != null && !slot.IsSubstituted)
                    {
                        var okBtn = dialog.AddListButton(
                            $"Song {i + 1} [INSTALLED — {packTag}]: {slot.AssignedSong.Name} — {slot.AssignedSong.Artist}",
                            closeOnClick: false);
                        okBtn.SetBackgroundAndTextColor(CLEARED_COLOR);
                    }
                    else if (slot.AssignedSong != null && slot.IsSubstituted)
                    {
                        var subBtn = dialog.AddListButton(
                            $"Song {i + 1} [SUBSTITUTE — Click to Change]: {slot.AssignedSong.Name} — {slot.AssignedSong.Artist}",
                            () =>
                            {
                                DialogManager.Instance.ClearDialog();
                                ShowPlayerChoiceSongPicker(band, gig, rolledSlots, songsByHash, slotIdx, rerollUsed, onChanged, isSubstitute: true);
                            },
                            closeOnClick: false);
                        subBtn.SetBackgroundAndTextColor(ACTION_COLOR);
                    }
                    else if (slot.InstalledButUnplayableForBand)
                    {
                        var switchBtn = dialog.AddListButton(
                            $"Song {i + 1} [SWITCH INSTRUMENTS or Click to Substitute]: {slot.InstalledUnplayableLabel ?? expectedLabel} ({gig.BandFormat})",
                            () =>
                            {
                                DialogManager.Instance.ClearDialog();
                                ShowPlayerChoiceSongPicker(band, gig, rolledSlots, songsByHash, slotIdx, rerollUsed, onChanged, isSubstitute: true);
                            },
                            closeOnClick: false);
                        switchBtn.SetBackgroundAndTextColor(PRESTIGE_COLOR);
                    }
                    else
                    {
                        var missingBtn = dialog.AddListButton(
                            $"Song {i + 1} [MISSING — Needs {packTag} Import | Click to Substitute]: {expectedLabel}",
                            () =>
                            {
                                DialogManager.Instance.ClearDialog();
                                ShowPlayerChoiceSongPicker(band, gig, rolledSlots, songsByHash, slotIdx, rerollUsed, onChanged, isSubstitute: true);
                            },
                            closeOnClick: false);
                        missingBtn.SetBackgroundAndTextColor(WAGER_COLOR);
                    }

                    continue;
                }

                string songTitle = slot.AssignedSong != null
                    ? $"{slot.AssignedSong.Name} — {slot.AssignedSong.Artist}"
                    : "(No playable songs found!)";

                if (slot.Rule.Kind == GigSlotKind.PlayerChoice)
                {
                    var pickBtn = dialog.AddListButton(
                        $"Song {i + 1} [PLAYER'S CHOICE — Click to Change]: {songTitle}",
                        () =>
                        {
                            DialogManager.Instance.ClearDialog();
                            ShowPlayerChoiceSongPicker(band, gig, rolledSlots, songsByHash, slotIdx, rerollUsed, onChanged, isSubstitute: false);
                        },
                        closeOnClick: false);
                    pickBtn.SetBackgroundAndTextColor(ACTION_COLOR);
                }
                else
                {
                    string kindTag = slot.Rule.Kind == GigSlotKind.BlindAudition ? "BLIND" : slot.Rule.Label;
                    dialog.AddListButton($"Song {i + 1} [{kindTag}]: {songTitle}", closeOnClick: false);
                }
            }

            // 1 Free Reroll button (only shown when the gig includes dynamic or blind slots)
            bool hasDynamicSlots = rolledSlots.Any(s =>
                s.Rule.Kind == GigSlotKind.DynamicRule || s.Rule.Kind == GigSlotKind.BlindAudition);
            if (hasDynamicSlots)
            {
                if (!rerollUsed)
                {
                    var rerollBtn = dialog.AddListButton(
                        "Reroll Dynamic Slots (1 Free Reroll)",
                        () =>
                        {
                            var prevHashes = rolledSlots
                                .Where(s => s.AssignedSong != null)
                                .Select(s => s.AssignedSong!.SongHash)
                                .ToList();
                            var newRoll = TourSessionManager.RollSlotsForGig(gig, out var newMap, prevHashes);
                            // Preserve any PlayerChoice or substituted songs the user already picked
                            for (int idx = 0; idx < Math.Min(newRoll.Count, rolledSlots.Count); idx++)
                            {
                                if ((rolledSlots[idx].Rule.Kind == GigSlotKind.PlayerChoice || rolledSlots[idx].IsSubstituted) &&
                                    rolledSlots[idx].AssignedSong != null)
                                {
                                    newRoll[idx].AssignedSong = rolledSlots[idx].AssignedSong;
                                    newRoll[idx].IsSubstituted = rolledSlots[idx].IsSubstituted;
                                    newRoll[idx].IsMissingRequiredSong = false;
                                    newRoll[idx].InstalledButUnplayableForBand = false;
                                }
                            }

                            DialogManager.Instance.ClearDialog();
                            ShowGigContractDialog(band, gig, newRoll, newMap, rerollUsed: true, onChanged: onChanged);
                        },
                        closeOnClick: false);
                    rerollBtn.SetBackgroundAndTextColor(ACTION_COLOR);
                }
                else
                {
                    var spent = dialog.AddListButton("Free Reroll Used for This Contract", closeOnClick: false);
                    spent.DisableButton();
                }
            }

            // START GIG button
            var resolvedSongs = new List<SongEntry>();
            int unresolvedCount = 0;
            foreach (var slot in rolledSlots)
            {
                if (slot.AssignedSong != null && songsByHash.TryGetValue(slot.AssignedSong.SongHash, out var entry))
                {
                    resolvedSongs.Add(entry);
                }
                else
                {
                    unresolvedCount++;
                }
            }

            string startLabel = unresolvedCount > 0
                ? $"MISSING {unresolvedCount} SONG(S) — Import Required Track or Click Slot to Substitute"
                : gig.IsWager
                    ? $"PAY ${gig.WagerBuyIn:N0} BUY-IN & START WAGER GIG! ({resolvedSongs.Count} Songs)"
                    : $"START GIG! ({resolvedSongs.Count} Songs)";
            var startBtn = dialog.AddListButton(
                startLabel,
                () =>
                {
                    if (unresolvedCount > 0)
                    {
                        ToastManager.ToastWarning(
                            $"Cannot start yet: {unresolvedCount} required song(s) are missing or need a different band instrument. Click any highlighted slot to substitute.");
                        return;
                    }

                    if (resolvedSongs.Count == 0)
                    {
                        ToastManager.ToastWarning("No playable songs found for your active band. Scan songs or adjust instruments.");
                        return;
                    }

                    DialogManager.Instance.ClearDialog();
                    if (!TourSessionManager.TryLaunchGig(band, gig, resolvedSongs, payerId, out string err))
                    {
                        ToastManager.ToastWarning(err);
                    }
                    else
                    {
                        onChanged?.Invoke();
                    }
                },
                closeOnClick: false);
            startBtn.SetBackgroundAndTextColor(unresolvedCount > 0 ? WAGER_COLOR : MenuData.Colors.ConfirmButton);

            var backBtn = dialog.AddListButton(
                "<- Back to Tour Hub",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowTourHubDialog(onChanged);
                },
                closeOnClick: false);
            backBtn.SetBackgroundAndTextColor(SUMMARY_COLOR);
        }

        private static void ShowPlayerChoiceSongPicker(
            BandRecord band,
            TourGigDefinition gig,
            List<RolledGigSlot> rolledSlots,
            Dictionary<string, SongEntry> songsByHash,
            int slotIndex,
            bool rerollUsed,
            Action? onChanged,
            bool isSubstitute = false)
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var usedElsewhere = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rolledSlots.Count; i++)
            {
                if (i != slotIndex && rolledSlots[i].AssignedSong != null)
                {
                    usedElsewhere.Add(rolledSlots[i].AssignedSong!.SongHash);
                }
            }

            var candidates = TourSessionManager.BuildSongCandidates(out var freshMap)
                .OrderByDescending(c => c.HasRealGuitar)
                .ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(80)
                .ToList();

            string pickerTitle = isSubstitute
                ? $"Substitute Local Song (Slot {slotIndex + 1})"
                : $"Pick Player's Choice Song (Slot {slotIndex + 1})";
            var dialog = DialogManager.Instance.ShowList(pickerTitle);

            var backBtn = dialog.AddListButton(
                "<- Back to Gig Contract",
                () =>
                {
                    DialogManager.Instance.ClearDialog();
                    ShowGigContractDialog(band, gig, rolledSlots, songsByHash, rerollUsed, onChanged);
                },
                closeOnClick: false);
            backBtn.SetBackgroundAndTextColor(SUMMARY_COLOR);

            foreach (var cand in candidates)
            {
                if (usedElsewhere.Contains(cand.SongHash))
                {
                    continue;
                }

                var captured = cand;
                string rgTag = cand.HasRealGuitar ? "[RG] " : string.Empty;
                var btn = dialog.AddListButton(
                    $"{rgTag}{cand.Name} — {cand.Artist}",
                    () =>
                    {
                        rolledSlots[slotIndex].AssignedSong = captured;
                        if (isSubstitute)
                        {
                            rolledSlots[slotIndex].IsSubstituted = true;
                            rolledSlots[slotIndex].IsMissingRequiredSong = false;
                            rolledSlots[slotIndex].InstalledButUnplayableForBand = false;
                        }

                        if (freshMap.TryGetValue(captured.SongHash, out var entry))
                        {
                            songsByHash[captured.SongHash] = entry;
                        }

                        DialogManager.Instance.ClearDialog();
                        ShowGigContractDialog(band, gig, rolledSlots, songsByHash, rerollUsed, onChanged);
                    },
                    closeOnClick: false);

                if (rolledSlots[slotIndex].AssignedSong?.SongHash == cand.SongHash)
                {
                    btn.SetBackgroundAndTextColor(CLEARED_COLOR);
                }
            }
        }

        // ---- Milestone 5: Gear Shop & Cosmetics Locker ----

        public static void ShowGearShopDialog(
            PlayerAccountRecord account,
            string? categoryFilter = null,
            Action? onChanged = null,
            bool returnToTour = false)
        {
            if (account != null && MenuManager.Instance != null)
            {
                YARG.UI.Material10Ft.CouchSessionService.SetActiveAccount(account.Id);
                OpenFullScreenGearShopAsync(onChanged).Forget();
                return;
            }

            if (account == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var band = AccountContainer.GetActiveBand();
            int bandEra = band?.CurrentEra ?? 1;

            var items = TourSessionManager.ShopCatalog.GetItemsByCategory(categoryFilter);
            string filterTitle = string.IsNullOrWhiteSpace(categoryFilter) ? "All Items" : categoryFilter!;

            var dialog = DialogManager.Instance.ShowList(
                $"Gear Shop — {latest.DisplayName} (${latest.CurrencyBalance:N0} | Band Era {bandEra}) [{filterTitle}]");

            if (returnToTour)
            {
                var backBtn = dialog.AddListButton(
                    "<- Back to Tour Hub",
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        ShowTourHubDialog(onChanged);
                    },
                    closeOnClick: false);
                backBtn.SetBackgroundAndTextColor(SUMMARY_COLOR);
            }

            var walletRow = dialog.AddListButton(
                $"Wallet: ${latest.CurrencyBalance:N0}  |  AI Forge Tokens: {latest.ForgeTokens}  |  Active Band: {band?.BandName ?? "None"} (Era {bandEra})",
                closeOnClick: false);
            walletRow.SetBackgroundAndTextColor(SUMMARY_COLOR);

            // Category filter switchers
            var categories = new (string? Id, string Label)[]
            {
                (null, "Show: All Shop Items"),
                ("Highway", "Filter: Highway Themes"),
                ("ColorProfile", "Filter: Gem & Fret Palettes"),
                ("Badge", "Filter: Flex Badges"),
            };

            foreach (var (catId, catLabel) in categories)
            {
                bool isSelected = string.Equals(categoryFilter ?? string.Empty, catId ?? string.Empty, StringComparison.OrdinalIgnoreCase);
                if (isSelected) continue;

                string? capturedCat = catId;
                var catBtn = dialog.AddListButton(
                    catLabel,
                    () =>
                    {
                        DialogManager.Instance.ClearDialog();
                        ShowGearShopDialog(latest, capturedCat, onChanged, returnToTour);
                    },
                    closeOnClick: false);
                catBtn.SetBackgroundAndTextColor(ACTION_COLOR);
            }

            var resetBtn = dialog.AddListButton(
                "Reset Highway & Gem Colors to Default",
                () =>
                {
                    ShopCosmeticApplier.ResetAccountCosmeticsToDefault(latest.Id);
                    ToastManager.ToastInformation($"Reset highway & gem colors to default for {latest.DisplayName}.");
                    onChanged?.Invoke();
                },
                closeOnClick: false);
            resetBtn.SetBackgroundAndTextColor(SUMMARY_COLOR);

            // Shop items
            foreach (var item in items)
            {
                var captured = item;
                bool owned = AccountContainer.OwnsUnlock(latest.Id, item.Category, item.Id);
                bool eraUnlocked = bandEra >= item.RequiredEra;
                bool canAfford = latest.CurrencyBalance >= item.Price;
                string prestigeTag = item.IsPrestige ? "[PRESTIGE] " : string.Empty;

                if (owned)
                {
                    var btn = dialog.AddListButton(
                        $"[OWNED — CLICK TO EQUIP] {prestigeTag}{item.Name} ({item.Category}) — {item.Description}",
                        () =>
                        {
                            if (ShopCosmeticApplier.ApplyItemToAccount(latest.Id, captured, out string msg))
                            {
                                ToastManager.ToastSuccess(msg);
                                onChanged?.Invoke();
                            }
                        },
                        closeOnClick: false);
                    btn.SetBackgroundAndTextColor(CLEARED_COLOR);
                }
                else if (!eraUnlocked)
                {
                    var locked = dialog.AddListButton(
                        $"[ERA {item.RequiredEra} REQUIRED] {prestigeTag}{item.Name} (${item.Price:N0}) — {item.Description}",
                        closeOnClick: false);
                    locked.DisableButton();
                }
                else
                {
                    string pricePrefix = canAfford ? $"[BUY ${item.Price:N0}]" : $"[NEED ${item.Price:N0}]";
                    var btn = dialog.AddListButton(
                        $"{pricePrefix} {prestigeTag}{item.Name} ({item.Category}) — {item.Description}",
                        () =>
                        {
                            if (AccountContainer.PurchaseShopItem(latest.Id, bandEra, captured, out string err, out var unlockedAchs))
                            {
                                ShopCosmeticApplier.ApplyItemToAccount(latest.Id, captured, out string equipMsg);
                                ToastManager.ToastSuccess($"Purchased {captured.Name} for ${captured.Price:N0}! {equipMsg}");
                                foreach (var ach in unlockedAchs)
                                {
                                    ToastManager.ToastSuccess(
                                        $"Achievement Unlocked ({latest.DisplayName}): {ach.Name} (+${ach.RewardCurrency:N0})");
                                }

                                onChanged?.Invoke();
                                DialogManager.Instance.ClearDialog();
                                ShowGearShopDialog(latest, categoryFilter, onChanged, returnToTour);
                            }
                            else
                            {
                                ToastManager.ToastWarning(err);
                            }
                        },
                        closeOnClick: false);

                    if (canAfford && item.IsPrestige)
                    {
                        btn.SetBackgroundAndTextColor(PRESTIGE_COLOR);
                    }
                }
            }
        }
    }
}
