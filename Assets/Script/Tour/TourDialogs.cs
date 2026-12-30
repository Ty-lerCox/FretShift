#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using YARG.Accounts;
using YARG.Core.Song;
using YARG.Menu;
using YARG.Menu.Persistent;
using YARG.Tour.UI;
using YARG.UI.Material10Ft;

namespace YARG.Tour
{
    /// <summary>
    /// AAA UI v3 modal sheets (<see cref="V3ModalSheet"/>) for Milestone 4 (Era Tour Mode, Dynamic Gig Contracts,
    /// Player's Choice Song Picker, Reroll, and Gig History) and Milestone 5 (Gear Shop, Cosmetics Locker,
    /// and Promoter Wager Gigs).
    /// </summary>
    public static class TourDialogs
    {
        /// <summary>
        /// Displays an explicit Full-Gig Commitment confirmation before forfeiting an in-progress Tour Gig.
        /// Never clears the band's committed <c>ActiveTourId</c>: only forfeits the current gig attempt.
        /// </summary>
        public static void ShowForfeitGigConfirmation(Action onForfeit)
        {
            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            var session = TourSessionManager.ActiveSession;
            string wagerWarning = session != null && session.Gig.IsWager && session.Gig.WagerBuyIn > 0
                ? $" Your ${session.Gig.WagerBuyIn:N0} wager buy-in will also be forfeited."
                : string.Empty;

            V3ModalSheet.ShowConfirm(
                "Forfeit Tour Gig?",
                $"You're in the middle of a Tour Gig. Quitting early forfeits gig rewards!{wagerWarning}\nFinish the set or confirm Forfeit Gig.",
                confirmLabel: "Forfeit Gig",
                onConfirm: onForfeit,
                cancelLabel: "Keep Playing",
                isDanger: true);
        }

        // ---- Milestone 4: Tour Mode Hub ----

        public static void ShowTourHubDialog(Action? onChanged = null)
        {
            if (MenuManager.Instance != null)
            {
                OpenFullScreenTourFlowAsync(onChanged).Forget();
                return;
            }

            if (V3ModalSheet.IsOpen)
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

            string fanText = era.IsMaxEra
                ? $"{band.TotalFans:N0} Fans (Max Era)"
                : $"{band.TotalFans:N0} / {era.NextEraMinFans:N0} Fans to Era {era.EraNumber + 1}";

            var options = new List<V3ModalOption>
            {
                new(
                    $"Transport: {era.TransportName} · {band.TotalGigsCompleted} Gigs Cleared",
                    subtitle: $"{fanText} · Forge Tokens: {forgeTokens}",
                    iconName: "stadium",
                    isDisabled: true),
            };

            var last = TourSessionManager.LastCompletedResult;
            if (last != null)
            {
                string outcomeTag = last.Passed ? "Cleared" : "Failed";
                options.Add(new V3ModalOption(
                    $"Last Gig ({outcomeTag}): {last.GigName}",
                    subtitle: $"{last.AverageStars:0.0}* avg · {last.AveragePercent * 100f:0}%",
                    iconName: last.Passed ? "check_circle" : "error",
                    isHighlighted: last.Passed,
                    isDanger: !last.Passed,
                    isDisabled: true));
            }

            var campaigns = TourSessionManager.TourCatalog.GetCampaigns(includeWagers: false);
            foreach (var campaign in campaigns)
            {
                var capturedCampaign = campaign;
                var campaignGigs = TourSessionManager.TourCatalog.GetGigsForCampaign(campaign.Id);
                int cleared = campaignGigs.Count(g => passedIds.Contains(g.Id));
                int unlockedCount = campaignGigs.Count(g => band.CurrentEra >= g.RequiredEra);

                options.Add(new V3ModalOption(
                    $"{campaign.Name} [{campaign.BandFormat}]",
                    subtitle: $"{cleared}/{campaignGigs.Count} Gigs Cleared ({unlockedCount} Unlocked)",
                    iconName: "tour",
                    badgeText: $"{cleared}/{campaignGigs.Count}",
                    isHighlighted: cleared == campaignGigs.Count && campaignGigs.Count > 0,
                    onSelect: () => ShowCampaignGigsDialog(band, capturedCampaign, onChanged)));
            }

            var wagerGigs = TourSessionManager.TourCatalog.GetWagerGigs();
            options.Add(new V3ModalOption(
                "Promoter Wager Gigs",
                subtitle: $"{wagerGigs.Count} high-stakes contracts for Cash, Fans & Forge Tokens",
                iconName: "local_fire_department",
                badgeText: "Wager",
                isDanger: true,
                onSelect: () => ShowWagerGigsDialog(band, onChanged)));

            if (primaryAccount != null)
            {
                options.Add(new V3ModalOption(
                    "Gear Shop & Cosmetics",
                    subtitle: $"{primaryAccount.DisplayName}: ${primaryAccount.CurrencyBalance:N0}",
                    iconName: "storefront",
                    badgeText: "Shop",
                    onSelect: () => ShowGearShopDialog(primaryAccount, categoryFilter: null, onChanged: onChanged, returnToTour: true)));
            }

            options.Add(new V3ModalOption(
                "Band Hub",
                subtitle: "Split Career Ranks, Roster & Switch Band",
                iconName: "groups",
                onSelect: () => AccountDialogs.ShowBandHubDialog(onChanged)));

            V3ModalSheet.ShowList(
                $"Tour Mode: {band.BandName}",
                $"Era {era.EraNumber}: {era.EraName}",
                options);
        }

        private static async UniTaskVoid OpenFullScreenTourFlowAsync(Action? onChanged)
        {
            await UniTask.Yield();
            V3ModalSheet.Close();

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
            V3ModalSheet.Close();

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

            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            var gigs = TourSessionManager.TourCatalog.GetGigsForCampaign(campaign.Id);
            var passedIds = AccountContainer.GetPassedGigIds(band.Id);
            var playablePool = TourSessionManager.BuildSongCandidates(out _);
            var fullPool = TourSessionManager.BuildFullLibraryCandidates(out _);

            var options = new List<V3ModalOption>
            {
                new("Back to Tour Hub", iconName: "arrow_back", onSelect: () => ShowTourHubDialog(onChanged)),
            };

            foreach (var gig in gigs)
            {
                var capturedGig = gig;
                bool unlocked = band.CurrentEra >= gig.RequiredEra;
                bool cleared = passedIds.Contains(gig.Id);
                var readiness = TourSlotMatcher.EvaluateGigReadiness(gig, playablePool, fullPool);

                string readyTag = readiness.RequiredSlots == 0 || readiness.IsFullyReady
                    ? "Ready"
                    : readiness.MissingRequired > 0
                        ? $"{readiness.MissingRequired} Missing"
                        : $"{readiness.InstalledPlayable}/{readiness.RequiredSlots}";

                if (!unlocked)
                {
                    long reqFans = gig.RequiredEra switch
                    {
                        2 => 500L,
                        3 => 2_500L,
                        4 => 10_000L,
                        _ => 0L,
                    };
                    options.Add(new V3ModalOption(
                        $"{gig.Name} ({gig.VenueName})",
                        subtitle: $"Era {gig.RequiredEra} required ({reqFans:N0} Fans) · {gig.Slots.Count} songs · {readyTag}",
                        iconName: "lock",
                        badgeText: $"Era {gig.RequiredEra}",
                        isDisabled: true));
                    continue;
                }

                string tokenPart = gig.ForgeTokenReward > 0 ? $" · +{gig.ForgeTokenReward} Forge Token" : string.Empty;
                string modPart = TourCatalog.FormatModifierSummary(gig);

                options.Add(new V3ModalOption(
                    gig.Name,
                    subtitle: $"{gig.VenueName} · +${gig.BonusCash:N0}, +{gig.BonusFans:N0} Fans{tokenPart} · {modPart}",
                    iconName: cleared ? "check_circle" : gig.IsHeadliner ? "star" : "music_note",
                    badgeText: cleared ? "Cleared" : readyTag,
                    isHighlighted: cleared || gig.IsHeadliner,
                    onSelect: () =>
                    {
                        var rolled = TourSessionManager.RollSlotsForGig(capturedGig, out var byHash);
                        ShowGigContractDialog(band, capturedGig, rolled, byHash, rerollUsed: false, onChanged: onChanged);
                    }));
            }

            V3ModalSheet.ShowList(
                $"{campaign.Name} [{campaign.BandFormat}]",
                $"{band.BandName} (Era {band.CurrentEra})",
                options);
        }

        public static void ShowEraGigsDialog(BandRecord band, int eraNumber, string eraTitle, Action? onChanged = null)
        {
            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            var gigs = TourSessionManager.TourCatalog.GetStandardGigsForEra(eraNumber);
            var passedIds = AccountContainer.GetPassedGigIds(band.Id);

            var options = new List<V3ModalOption>
            {
                new("Back to Tour Hub", iconName: "arrow_back", onSelect: () => ShowTourHubDialog(onChanged)),
            };

            foreach (var gig in gigs)
            {
                var capturedGig = gig;
                bool cleared = passedIds.Contains(gig.Id);
                string tokenPart = gig.ForgeTokenReward > 0 ? $" · +{gig.ForgeTokenReward} Forge Token" : string.Empty;
                string modPart = TourCatalog.FormatModifierSummary(gig);

                options.Add(new V3ModalOption(
                    gig.Name,
                    subtitle: $"{gig.VenueName} · {gig.Slots.Count} songs · +${gig.BonusCash:N0}, +{gig.BonusFans:N0} Fans{tokenPart} · {modPart}",
                    iconName: cleared ? "check_circle" : gig.IsHeadliner ? "star" : "music_note",
                    badgeText: cleared ? "Cleared" : gig.IsHeadliner ? "Headliner" : "Play",
                    isHighlighted: cleared || gig.IsHeadliner,
                    onSelect: () =>
                    {
                        var rolled = TourSessionManager.RollSlotsForGig(capturedGig, out var byHash);
                        ShowGigContractDialog(band, capturedGig, rolled, byHash, rerollUsed: false, onChanged: onChanged);
                    }));
            }

            V3ModalSheet.ShowList(
                $"{band.BandName}: {eraTitle}",
                "Select a gig contract.",
                options);
        }

        public static void ShowWagerGigsDialog(BandRecord band, Action? onChanged = null)
        {
            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            var payer = AccountContainer.GetAccount(TourSessionManager.ResolvePrimarySeatedAccountId());
            long wallet = payer?.CurrencyBalance ?? 0;
            var wagers = TourSessionManager.TourCatalog.GetWagerGigs();

            var options = new List<V3ModalOption>
            {
                new("Back to Tour Hub", iconName: "arrow_back", onSelect: () => ShowTourHubDialog(onChanged)),
                new(
                    "High-Risk Promoter Contracts",
                    subtitle: "Pay the buy-in upfront. Pass all conditions to win huge Cash, Fans & Forge Tokens. Fail or quit early and forfeit your buy-in!",
                    iconName: "warning",
                    isDanger: true,
                    isDisabled: true),
            };

            foreach (var gig in wagers)
            {
                var capturedGig = gig;
                bool eraOk = band.CurrentEra >= gig.RequiredEra;
                bool canAfford = wallet >= gig.WagerBuyIn;
                string modPart = TourCatalog.FormatModifierSummary(gig);

                if (!eraOk)
                {
                    options.Add(new V3ModalOption(
                        gig.Name,
                        subtitle: $"Era {gig.RequiredEra} required · Buy-In: ${gig.WagerBuyIn:N0} · Win: ${gig.BonusCash:N0} + {gig.ForgeTokenReward} Forge Tokens",
                        iconName: "lock",
                        badgeText: $"Era {gig.RequiredEra}",
                        isDisabled: true));
                    continue;
                }

                options.Add(new V3ModalOption(
                    gig.Name,
                    subtitle: $"{gig.Slots.Count} songs · Win +${gig.BonusCash:N0}, +{gig.BonusFans:N0} Fans, +{gig.ForgeTokenReward} Forge Tokens · {modPart}",
                    iconName: "local_fire_department",
                    badgeText: canAfford ? $"Buy-In ${gig.WagerBuyIn:N0}" : $"Need ${gig.WagerBuyIn:N0}",
                    isDanger: canAfford,
                    isDisabled: !canAfford,
                    onSelect: () =>
                    {
                        var rolled = TourSessionManager.RollSlotsForGig(capturedGig, out var byHash);
                        ShowGigContractDialog(band, capturedGig, rolled, byHash, rerollUsed: false, onChanged: onChanged);
                    }));
            }

            V3ModalSheet.ShowList(
                "Promoter Wager Circuit",
                $"{payer?.DisplayName ?? "No Account"} (${wallet:N0})",
                options);
        }

        public static void ShowGigContractDialog(
            BandRecord band,
            TourGigDefinition gig,
            List<RolledGigSlot> rolledSlots,
            Dictionary<string, SongEntry> songsByHash,
            bool rerollUsed,
            Action? onChanged = null)
        {
            if (V3ModalSheet.IsOpen)
            {
                return;
            }

            var payerId = TourSessionManager.ResolvePrimarySeatedAccountId();
            var payer = AccountContainer.GetAccount(payerId);

            string rewardLine = gig.IsWager
                ? $"Buy-In: ${gig.WagerBuyIn:N0} ({payer?.DisplayName ?? "None"}) · Win: +${gig.BonusCash:N0}, +{gig.BonusFans:N0} Fans, +{gig.ForgeTokenReward} Forge Tokens"
                : $"Reward: +${gig.BonusCash:N0} Cash, +{gig.BonusFans:N0} Fans{(gig.ForgeTokenReward > 0 ? $", +{gig.ForgeTokenReward} Forge Token(s)" : string.Empty)}";

            var options = new List<V3ModalOption>
            {
                new(
                    rewardLine,
                    subtitle: $"{gig.Description} · {TourCatalog.FormatModifierSummary(gig)}",
                    iconName: gig.IsWager ? "local_fire_department" : "emoji_events",
                    isDanger: gig.IsWager,
                    isDisabled: true),
            };

            for (int i = 0; i < rolledSlots.Count; i++)
            {
                var slot = rolledSlots[i];
                int slotIdx = i;

                if (slot.Rule.Kind == GigSlotKind.RequiredSong)
                {
                    string expectedLabel = $"{slot.Rule.RequiredTitle} ({slot.Rule.RequiredArtist})";
                    string packTag = !string.IsNullOrWhiteSpace(slot.Rule.RequiredSourceHint)
                        ? slot.Rule.RequiredSourceHint!.ToUpperInvariant()
                        : "CLASSIC";

                    if (slot.AssignedSong != null && !slot.IsSubstituted)
                    {
                        options.Add(new V3ModalOption(
                            $"Song {i + 1}: {slot.AssignedSong.Name}",
                            subtitle: $"{slot.AssignedSong.Artist} · Installed ({packTag})",
                            iconName: "check_circle",
                            badgeText: "Ready",
                            isHighlighted: true,
                            isDisabled: true));
                    }
                    else if (slot.AssignedSong != null && slot.IsSubstituted)
                    {
                        options.Add(new V3ModalOption(
                            $"Song {i + 1}: {slot.AssignedSong.Name}",
                            subtitle: $"{slot.AssignedSong.Artist} · Substituted (click to change)",
                            iconName: "swap_horiz",
                            badgeText: "Sub",
                            onSelect: () => ShowPlayerChoiceSongPicker(band, gig, rolledSlots, songsByHash, slotIdx, rerollUsed, onChanged, isSubstitute: true)));
                    }
                    else if (slot.InstalledButUnplayableForBand)
                    {
                        options.Add(new V3ModalOption(
                            $"Song {i + 1}: {slot.InstalledUnplayableLabel ?? expectedLabel}",
                            subtitle: $"Switch instruments for {gig.BandFormat} or click to substitute",
                            iconName: "warning",
                            badgeText: "Swap",
                            onSelect: () => ShowPlayerChoiceSongPicker(band, gig, rolledSlots, songsByHash, slotIdx, rerollUsed, onChanged, isSubstitute: true)));
                    }
                    else
                    {
                        options.Add(new V3ModalOption(
                            $"Song {i + 1}: {expectedLabel}",
                            subtitle: $"Missing {packTag} track · Click to substitute a local song",
                            iconName: "error",
                            badgeText: "Missing",
                            isDanger: true,
                            onSelect: () => ShowPlayerChoiceSongPicker(band, gig, rolledSlots, songsByHash, slotIdx, rerollUsed, onChanged, isSubstitute: true)));
                    }
                    continue;
                }

                string songTitle = slot.AssignedSong != null
                    ? $"{slot.AssignedSong.Name} ({slot.AssignedSong.Artist})"
                    : "(No playable songs found)";

                if (slot.Rule.Kind == GigSlotKind.PlayerChoice)
                {
                    options.Add(new V3ModalOption(
                        $"Song {i + 1}: {songTitle}",
                        subtitle: "Player's Choice · Click to swap song",
                        iconName: "library_music",
                        badgeText: "Pick",
                        onSelect: () => ShowPlayerChoiceSongPicker(band, gig, rolledSlots, songsByHash, slotIdx, rerollUsed, onChanged, isSubstitute: false)));
                }
                else
                {
                    string kindTag = slot.Rule.Kind == GigSlotKind.BlindAudition ? "Blind" : slot.Rule.Label;
                    options.Add(new V3ModalOption(
                        $"Song {i + 1}: {songTitle}",
                        subtitle: kindTag,
                        iconName: "music_note",
                        badgeText: kindTag,
                        isDisabled: true));
                }
            }

            bool hasDynamicSlots = rolledSlots.Any(s =>
                s.Rule.Kind == GigSlotKind.DynamicRule || s.Rule.Kind == GigSlotKind.BlindAudition);
            if (hasDynamicSlots)
            {
                if (!rerollUsed)
                {
                    options.Add(new V3ModalOption(
                        "Reroll Dynamic Slots",
                        subtitle: "1 free reroll for this contract",
                        iconName: "casino",
                        badgeText: "Free",
                        onSelect: () =>
                        {
                            var prevHashes = rolledSlots
                                .Where(s => s.AssignedSong != null)
                                .Select(s => s.AssignedSong!.SongHash)
                                .ToList();
                            var newRoll = TourSessionManager.RollSlotsForGig(gig, out var newMap, prevHashes);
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

                            ShowGigContractDialog(band, gig, newRoll, newMap, rerollUsed: true, onChanged: onChanged);
                        }));
                }
                else
                {
                    options.Add(new V3ModalOption(
                        "Free Reroll Used",
                        iconName: "casino",
                        isDisabled: true));
                }
            }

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
                ? $"Missing {unresolvedCount} Song(s): Substitute First"
                : gig.IsWager
                    ? $"Pay ${gig.WagerBuyIn:N0} Buy-In & Start Wager Gig"
                    : $"Start Gig ({resolvedSongs.Count} Songs)";
            options.Add(new V3ModalOption(
                startLabel,
                iconName: "play_arrow",
                badgeText: unresolvedCount > 0 ? "Blocked" : "Play",
                isHighlighted: unresolvedCount == 0 && !gig.IsWager,
                isDanger: unresolvedCount > 0 || gig.IsWager,
                onSelect: () =>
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

                    if (!TourSessionManager.TryLaunchGig(band, gig, resolvedSongs, payerId, out string err))
                    {
                        ToastManager.ToastWarning(err);
                    }
                    else
                    {
                        onChanged?.Invoke();
                    }
                }));

            options.Add(new V3ModalOption(
                "Back to Tour Hub",
                iconName: "arrow_back",
                onSelect: () => ShowTourHubDialog(onChanged)));

            V3ModalSheet.ShowList(
                $"{gig.Name}: {gig.VenueName}",
                $"{gig.Slots.Count} Songs",
                options);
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
            if (V3ModalSheet.IsOpen)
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

            var options = new List<V3ModalOption>
            {
                new(
                    "Back to Gig Contract",
                    iconName: "arrow_back",
                    onSelect: () => ShowGigContractDialog(band, gig, rolledSlots, songsByHash, rerollUsed, onChanged)),
            };

            foreach (var cand in candidates)
            {
                if (usedElsewhere.Contains(cand.SongHash))
                {
                    continue;
                }

                var captured = cand;
                bool isCurrent = rolledSlots[slotIndex].AssignedSong?.SongHash == cand.SongHash;
                options.Add(new V3ModalOption(
                    cand.Name,
                    subtitle: cand.Artist,
                    iconName: cand.HasRealGuitar ? "music_note" : "album",
                    badgeText: isCurrent ? "Selected" : (cand.HasRealGuitar ? "Real Guitar" : null),
                    isHighlighted: isCurrent,
                    onSelect: () =>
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

                        ShowGigContractDialog(band, gig, rolledSlots, songsByHash, rerollUsed, onChanged);
                    }));
            }

            string pickerTitle = isSubstitute
                ? $"Substitute Song (Slot {slotIndex + 1})"
                : $"Pick Player's Choice Song (Slot {slotIndex + 1})";
            V3ModalSheet.ShowList(pickerTitle, "Select a song from your local library.", options);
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
                CouchSessionService.SetActiveAccount(account.Id);
                OpenFullScreenGearShopAsync(onChanged).Forget();
                return;
            }

            if (account == null || V3ModalSheet.IsOpen)
            {
                return;
            }

            var latest = AccountContainer.GetAccount(account.Id) ?? account;
            var band = AccountContainer.GetActiveBand();
            int bandEra = band?.CurrentEra ?? 1;

            var items = TourSessionManager.ShopCatalog.GetItemsByCategory(categoryFilter);
            string filterTitle = string.IsNullOrWhiteSpace(categoryFilter) ? "All Items" : categoryFilter!;

            var options = new List<V3ModalOption>();
            if (returnToTour)
            {
                options.Add(new V3ModalOption(
                    "Back to Tour Hub",
                    iconName: "arrow_back",
                    onSelect: () => ShowTourHubDialog(onChanged)));
            }

            options.Add(new V3ModalOption(
                $"Wallet: ${latest.CurrencyBalance:N0} · Forge Tokens: {latest.ForgeTokens}",
                subtitle: $"Active Band: {band?.BandName ?? "None"} (Era {bandEra})",
                iconName: "payments",
                isDisabled: true));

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
                options.Add(new V3ModalOption(
                    catLabel,
                    iconName: "filter_list",
                    onSelect: () => ShowGearShopDialog(latest, capturedCat, onChanged, returnToTour)));
            }

            options.Add(new V3ModalOption(
                "Reset Highway & Gem Colors to Default",
                iconName: "restart_alt",
                onSelect: () =>
                {
                    ShopCosmeticApplier.ResetAccountCosmeticsToDefault(latest.Id);
                    ToastManager.ToastInformation($"Reset highway & gem colors to default for {latest.DisplayName}.");
                    onChanged?.Invoke();
                }));

            foreach (var item in items)
            {
                var captured = item;
                bool owned = AccountContainer.OwnsUnlock(latest.Id, item.Category, item.Id);
                bool eraUnlocked = bandEra >= item.RequiredEra;
                bool canAfford = latest.CurrencyBalance >= item.Price;
                string prestigeTag = item.IsPrestige ? "[Prestige] " : string.Empty;

                if (owned)
                {
                    options.Add(new V3ModalOption(
                        $"{prestigeTag}{item.Name}",
                        subtitle: $"{item.Category} · {item.Description}",
                        iconName: "check_circle",
                        badgeText: "Equip",
                        isHighlighted: true,
                        onSelect: () =>
                        {
                            if (ShopCosmeticApplier.ApplyItemToAccount(latest.Id, captured, out string msg))
                            {
                                ToastManager.ToastSuccess(msg);
                                onChanged?.Invoke();
                            }
                        }));
                }
                else if (!eraUnlocked)
                {
                    options.Add(new V3ModalOption(
                        $"{prestigeTag}{item.Name} (${item.Price:N0})",
                        subtitle: $"{item.Description}",
                        iconName: "lock",
                        badgeText: $"Era {item.RequiredEra}",
                        isDisabled: true));
                }
                else
                {
                    options.Add(new V3ModalOption(
                        $"{prestigeTag}{item.Name}",
                        subtitle: $"{item.Category} · {item.Description}",
                        iconName: "shopping_bag",
                        badgeText: canAfford ? $"Buy ${item.Price:N0}" : $"Need ${item.Price:N0}",
                        isHighlighted: canAfford && item.IsPrestige,
                        isDisabled: !canAfford,
                        onSelect: () =>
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
                                ShowGearShopDialog(latest, categoryFilter, onChanged, returnToTour);
                            }
                            else
                            {
                                ToastManager.ToastWarning(err);
                            }
                        }));
                }
            }

            V3ModalSheet.ShowList(
                $"Gear Shop: {filterTitle}",
                $"{latest.DisplayName} (${latest.CurrencyBalance:N0} · Era {bandEra})",
                options);
        }
    }
}
