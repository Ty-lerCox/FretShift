#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Core.Song;
using YARG.Helpers;
using YARG.Menu;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Playlists;
using YARG.Song;

namespace YARG.Tour
{
    public sealed class ActiveTourGigSession
    {
        public Guid BandId { get; set; }
        public TourGigDefinition Gig { get; set; } = new();
        public List<SongEntry> Songs { get; set; } = new();
        public List<TourGigSongOutcome> Outcomes { get; set; } = new();
        public HashSet<Guid> ParticipatingAccounts { get; set; } = new();
        public HashSet<Guid> WagerEscrowAccounts { get; set; } = new();
        public Guid WagerPayerAccountId { get; set; }
    }

    /// <summary>
    /// Runtime manager for Milestone 4 Tour Mode (Era gigs, dynamic song rolling, live Setlist execution,
    /// Gig Modifiers) and Milestone 5 Gear Shop + Promoter Wager Gigs.
    /// </summary>
    public static class TourSessionManager
    {
        private const string TOUR_CATALOG_DIR_RELATIVE = "tours";
        private const string TOUR_CATALOG_LEGACY_RELATIVE = "tours/core_tour.json";
        private const string SHOP_CATALOG_RELATIVE = "shop_catalog.json";

        private static readonly System.Random _rng = new();
        private static readonly TourCatalogIndex _tourIndex = new();
        private static int _indexedLibraryRevision = -1;

        public static TourCatalog TourCatalog { get; private set; } = TourCatalog.LoadFromFileOrDefault(null);
        public static ShopCatalog ShopCatalog { get; private set; } = ShopCatalog.LoadFromFileOrDefault(null);

        public static ActiveTourGigSession? ActiveSession { get; private set; }
        public static TourGigCompletionResult? LastCompletedResult { get; private set; }
        public static TourGigRestartScope RestartScope { get; } = new();
        public static ForgedGigProvenance? PendingForgePromptProvenance { get; private set; }

        public static bool HasActiveGig => ActiveSession != null;
        public static bool HasPendingForgePrompt => PendingForgePromptProvenance != null;

        public static string? ResolveActiveTourVenueBundlePath()
        {
            var session = ActiveSession;
            if (session == null)
            {
                return null;
            }

            return TourVenueResolver.ResolveBundledVenuePath(session.Gig, PathHelper.StreamingAssetsPath);
        }

        public static ForgedGigProvenance? ConsumePendingForgePrompt()
        {
            var p = PendingForgePromptProvenance;
            PendingForgePromptProvenance = null;
            return p;
        }

        /// <summary>True once at least one song of the active multi-song gig has completed (mid-setlist).</summary>
        public static bool HasStartedGigSetlist => ActiveSession != null && ActiveSession.Outcomes.Count > 0;

        public static bool IsActiveGigForcingFail =>
            (ActiveSession != null && ActiveSession.Gig.Modifiers.Contains(GigModifierKind.NoSafetyNet)) ||
            (YARG.Online.OnlineSessionManager.ActiveRunCommand?.ForceNoSafetyNet ?? false);

        public static bool HasRowdyCrowdModifier =>
            (ActiveSession != null && ActiveSession.Gig.Modifiers.Contains(GigModifierKind.RowdyCrowd)) ||
            (YARG.Online.OnlineSessionManager.ActiveRunCommand?.RowdyCrowd ?? false);

        public static TourCatalogIndex GetOrRebuildTourIndex(bool forceRebuild = false)
        {
            int rev = SongContainer.LibraryRevision;
            if (forceRebuild || _indexedLibraryRevision != rev || _tourIndex.TotalTourCount == 0)
            {
                var candidates = BuildFullLibraryCandidates(out _);
                _tourIndex.Rebuild(TourCatalog.Tours, candidates);
                _indexedLibraryRevision = rev;
            }

            return _tourIndex;
        }

        public static void Init()
        {
            try
            {
                string tourDir = Path.Combine(PathHelper.StreamingAssetsPath, TOUR_CATALOG_DIR_RELATIVE);
                string customTourDir = Path.Combine(PathHelper.PersistentDataPath, "custom", "tours");
                string legacyTourPath = Path.Combine(PathHelper.StreamingAssetsPath, TOUR_CATALOG_LEGACY_RELATIVE);
                string shopPath = Path.Combine(PathHelper.StreamingAssetsPath, SHOP_CATALOG_RELATIVE);

                TourCatalog = TourCatalog.LoadFromDirectoriesOrDefault(tourDir, customTourDir, legacyTourPath);
                ShopCatalog = ShopCatalog.LoadFromFileOrDefault(shopPath);
                _indexedLibraryRevision = -1;

                Setlist.Changed -= OnSetlistChanged;
                Setlist.Changed += OnSetlistChanged;

                YargLogger.LogInfo(
                    $"TourSessionManager initialized ({TourCatalog.Tours.Count} curated tours, {TourCatalog.Gigs.Count} gigs, {ShopCatalog.Items.Count} shop items)");
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "Failed to initialize TourSessionManager");
            }
        }

        public static void Destroy()
        {
            Setlist.Changed -= OnSetlistChanged;
            ActiveSession = null;
            LastCompletedResult = null;
            PendingForgePromptProvenance = null;
        }

        public static void ExecutePreservingActiveGigRestart(Action restartAction)
        {
            RestartScope.ExecutePreservingGig(restartAction);
        }

        private static void OnSetlistChanged()
        {
            var session = ActiveSession;
            if (session == null || !RestartScope.ShouldTerminateGigOnSetlistChange(Setlist.IsPlaying, hasActiveGig: true))
            {
                return;
            }
            if (session.Outcomes.Count == 0)
            {
                // Player backed out of Difficulty Select before starting song #1 - cancel cleanly & refund wager buy-in
                ActiveSession = null;
                if (session.Gig.IsWager && session.Gig.WagerBuyIn > 0 && session.WagerPayerAccountId != Guid.Empty)
                {
                    AccountContainer.RefundWagerBuyIn(session.WagerPayerAccountId, session.Gig);
                    ToastManager.ToastInformation(
                        $"Cancelled '{session.Gig.Name}' - refunded ${session.Gig.WagerBuyIn:N0} buy-in.");
                }
                else
                {
                    ToastManager.ToastInformation($"Cancelled Tour Gig '{session.Gig.Name}'.");
                }
            }
            else
            {
                AbortActiveGig("Setlist ended before finishing all gig songs.");
            }
        }

        public static RockMeterPreset GetEffectiveRockMeterPreset(RockMeterPreset basePreset)
        {
            if (basePreset == null)
            {
                basePreset = RockMeterPreset.Normal;
            }

            // HARD INVARIANT: Outside active Tour Mode (Quickplay, Practice, Replays, standalone Setlists),
            // return basePreset 100% untouched - Forged Gear perks NEVER apply to Quickplay!
            var session = ActiveSession;
            if (session == null)
            {
                return basePreset;
            }

            bool hasRowdy = HasRowdyCrowdModifier;
            var equipped = AccountContainer.GetEquippedForgedItemsForAccounts(session.ParticipatingAccounts);
            var perkEval = ForgedPerkEvaluator.Evaluate(equipped, BuildLiveSessionPerkContext(session));

            if (!hasRowdy && perkEval.CrowdDrainReductionFraction <= 0f)
            {
                return basePreset;
            }

            float rowdyMult = hasRowdy ? 1.5f : 1.0f;
            float effectiveMult = perkEval.ApplyCrowdDamageMultiplier(rowdyMult);
            string suffix = hasRowdy && perkEval.CrowdDrainReductionFraction > 0f
                ? " (Rowdy Crowd + Signature Shield)"
                : hasRowdy
                    ? " (Rowdy Crowd)"
                    : " (Signature Crowd Shield)";

            var modified = (RockMeterPreset) basePreset.CopyWithNewName($"{basePreset.Name}{suffix}");
            modified.MissDamageMultiplier = basePreset.MissDamageMultiplier * effectiveMult;
            modified.OverhitDamageMultiplier = basePreset.OverhitDamageMultiplier * effectiveMult;
            modified.VocalsMissDamageMultiplier = basePreset.VocalsMissDamageMultiplier * effectiveMult;
            return modified;
        }

        public static List<SongEntry> GetPlayableSongsForActiveBand()
        {
            var playableCategories = SongContainer.GetSortedCategory(SortAttribute.Playable);
            var list = new List<SongEntry>();
            var seen = new HashSet<HashWrapper>();
            foreach (var cat in playableCategories)
            {
                foreach (var song in cat.Songs)
                {
                    if (seen.Add(song.Hash))
                    {
                        list.Add(song);
                    }
                }
            }

            if (list.Count == 0)
            {
                foreach (var song in SongContainer.Songs)
                {
                    if (seen.Add(song.Hash))
                    {
                        list.Add(song);
                    }
                }
            }

            if (YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
            {
                var shared = list.Where(s => YARG.Online.OnlineSessionManager.IsSongOwnedByAllPeers(s.Hash)).ToList();
                if (shared.Count > 0)
                {
                    return shared;
                }
            }

            return list;
        }

        public static List<TourSongCandidate> BuildSongCandidates(out Dictionary<string, SongEntry> byHash)
        {
            return BuildCandidatesFromEntries(GetPlayableSongsForActiveBand(), out byHash);
        }

        public static List<TourSongCandidate> BuildFullLibraryCandidates(out Dictionary<string, SongEntry> byHash)
        {
            var all = new List<SongEntry>();
            var seen = new HashSet<HashWrapper>();
            foreach (var song in SongContainer.Songs)
            {
                if (seen.Add(song.Hash))
                {
                    all.Add(song);
                }
            }

            return BuildCandidatesFromEntries(all, out byHash);
        }

        private static List<TourSongCandidate> BuildCandidatesFromEntries(
            List<SongEntry> sourceSongs,
            out Dictionary<string, SongEntry> byHash)
        {
            byHash = new Dictionary<string, SongEntry>(StringComparer.OrdinalIgnoreCase);

            var activeAccountIds = new List<Guid>();
            foreach (var player in PlayerContainer.Players)
            {
                if (player.Profile.IsBot) continue;
                var accId = AccountContainer.GetActiveAccountId(player.Profile.Id);
                if (accId.HasValue) activeAccountIds.Add(accId.Value);
            }

            if (activeAccountIds.Count == 0)
            {
                var firstAcc = AccountContainer.GetAllAccounts().FirstOrDefault();
                if (firstAcc != null) activeAccountIds.Add(firstAcc.Id);
            }

            var playCounts = AccountContainer.GetSongPlayCounts(activeAccountIds);
            bool hasNonStock = sourceSongs.Any(s => !TourSlotMatcher.IsYargStockSong(s.Source.Original));
            var candidates = new List<TourSongCandidate>(sourceSongs.Count);

            foreach (var song in sourceSongs)
            {
                string sourceStr = song.Source.Original ?? string.Empty;
                if (hasNonStock && TourSlotMatcher.IsYargStockSong(sourceStr))
                {
                    continue;
                }

                string hashStr = song.Hash.ToString();
                if (byHash.ContainsKey(hashStr))
                {
                    continue;
                }

                byHash[hashStr] = song;

                bool isOfficial = TourSlotMatcher.IsYargStockSong(sourceStr);

                bool hasRealGuitar = song.HasInstrument(Instrument.ProGuitar_22Fret) ||
                    song.HasInstrument(Instrument.ProGuitar_17Fret) ||
                    song.HasInstrument(Instrument.ProBass_22Fret);

                int bandDiff = song[Instrument.Band].Intensity;
                if (bandDiff < 0)
                {
                    bandDiff = song[Instrument.FiveFretGuitar].Intensity;
                }

                playCounts.TryGetValue(hashStr, out int plays);

                candidates.Add(new TourSongCandidate
                {
                    SongHash = hashStr,
                    Name = song.Name.Original ?? "Unknown Song",
                    Artist = song.Artist.Original ?? "Unknown Artist",
                    Genre = song.Genre.Original ?? string.Empty,
                    Year = song.YearAsNumber,
                    Source = sourceStr,
                    BandDifficulty = bandDiff,
                    HasRealGuitar = hasRealGuitar,
                    PlayCount = plays,
                    IsOfficialSetlist = isOfficial,
                });
            }

            return candidates;
        }

        public static List<RolledGigSlot> RollSlotsForGig(
            TourGigDefinition gig,
            out Dictionary<string, SongEntry> byHash,
            IReadOnlyCollection<string>? avoidPrevious = null)
        {
            var playableCandidates = BuildSongCandidates(out byHash);
            var fullCandidates = BuildFullLibraryCandidates(out _);
            return TourSlotMatcher.RollSetlist(gig, playableCandidates, _rng, avoidPrevious, fullCandidates);
        }

        public static List<RolledGigSlot> RollSlotsForGigCached(
            TourGigDefinition gig,
            IReadOnlyList<TourSongCandidate> playableCandidates,
            IReadOnlyList<TourSongCandidate> fullCandidates,
            IReadOnlyCollection<string>? avoidPrevious = null)
        {
            return TourSlotMatcher.RollSetlist(gig, playableCandidates, _rng, avoidPrevious, fullCandidates);
        }

        /// <summary>
        /// Returns playable non-stock song candidates suitable for substituting into a specific gig slot,
        /// excluding songs already assigned to other slots in the setlist.
        /// </summary>
        public static List<TourSongCandidate> GetSubstituteSongCandidates(
            List<RolledGigSlot> slots,
            int slotIndex,
            out Dictionary<string, SongEntry> byHash,
            int maxResults = 160)
        {
            var playable = BuildSongCandidates(out byHash);
            var usedOtherHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < slots.Count; i++)
            {
                if (i == slotIndex) continue;
                var assigned = slots[i].AssignedSong;
                if (assigned != null && !string.IsNullOrWhiteSpace(assigned.SongHash))
                {
                    usedOtherHashes.Add(assigned.SongHash);
                }
            }

            string sourceHint = slotIndex >= 0 && slotIndex < slots.Count
                ? slots[slotIndex].Rule.RequiredSourceHint ?? string.Empty
                : string.Empty;

            return playable
                .Where(c => !usedOtherHashes.Contains(c.SongHash))
                .OrderByDescending(c => !string.IsNullOrWhiteSpace(sourceHint) &&
                    !string.IsNullOrWhiteSpace(c.Source) &&
                    c.Source.IndexOf(sourceHint, StringComparison.OrdinalIgnoreCase) >= 0)
                .ThenByDescending(c => c.HasRealGuitar)
                .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Take(Math.Max(1, maxResults))
                .ToList();
        }

        /// <summary>
        /// Automatically fills any unresolved (missing or switch-instrument) slots in a rolled gig
        /// using unique playable non-stock songs from the active band's library.
        /// </summary>
        public static int AutoSubstituteUnresolvedSlots(
            List<RolledGigSlot> slots,
            Dictionary<string, SongEntry> songsByHash)
        {
            var playable = BuildSongCandidates(out var liveByHash);
            if (playable.Count == 0)
            {
                return 0;
            }

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in slots)
            {
                if (s.AssignedSong != null && !string.IsNullOrWhiteSpace(s.AssignedSong.SongHash))
                {
                    used.Add(s.AssignedSong.SongHash);
                }
            }

            int filled = 0;
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot.AssignedSong != null) continue;

                string hint = slot.Rule.RequiredSourceHint ?? string.Empty;
                var pick = playable
                    .Where(c => !used.Contains(c.SongHash))
                    .OrderByDescending(c => !string.IsNullOrWhiteSpace(hint) &&
                        !string.IsNullOrWhiteSpace(c.Source) &&
                        c.Source.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ThenByDescending(c => c.HasRealGuitar)
                    .ThenBy(_ => _rng.Next())
                    .FirstOrDefault();

                if (pick == null) break;

                used.Add(pick.SongHash);
                slot.AssignedSong = pick;
                if (slot.Rule.Kind != GigSlotKind.PlayerChoice)
                {
                    slot.IsSubstituted = true;
                }
                slot.IsMissingRequiredSong = false;
                slot.InstalledButUnplayableForBand = false;

                if (liveByHash.TryGetValue(pick.SongHash, out var entry))
                {
                    songsByHash[pick.SongHash] = entry;
                }

                filled++;
            }

            return filled;
        }

        public static bool TryLaunchGig(
            BandRecord band,
            TourGigDefinition gig,
            List<SongEntry> songs,
            Guid? wagerPayerAccountId,
            out string error)
        {
            error = string.Empty;
            if (band == null || gig == null || songs == null || songs.Count == 0)
            {
                error = "No playable songs are available for this gig.";
                return false;
            }

            if (MenuManager.Instance == null)
            {
                error = "Tour gigs can only be started from the menu.";
                return false;
            }

            if (gig.IsWager && gig.WagerBuyIn > 0)
            {
                Guid payer = wagerPayerAccountId ?? ResolvePrimarySeatedAccountId();
                if (!AccountContainer.TryEscrowWagerBuyIn(payer, gig, out error))
                {
                    return false;
                }

                ToastManager.ToastInformation($"Escrowed ${gig.WagerBuyIn:N0} buy-in for '{gig.Name}'!");
                wagerPayerAccountId = payer;
            }

            // Configure YARG's native Setlist with the rolled gig tracks
            Setlist.Reset();
            foreach (var song in songs)
            {
                Setlist.Playlist.AddSong(song);
            }

            if (!Setlist.TryStart(out var firstSong))
            {
                error = "Failed to start setlist for this gig.";
                return false;
            }

            // Do NOT pre-seed ParticipatingAccounts before Song 1's Pre-Song Lobby:
            // participants are recorded strictly as each song actually finishes so pass-the-instrument
            // swaps before Song 1 never award phantom bonuses.
            var initialEscrow = new HashSet<Guid>();
            if (gig.IsWager && wagerPayerAccountId.HasValue && wagerPayerAccountId.Value != Guid.Empty)
            {
                initialEscrow.Add(wagerPayerAccountId.Value);
            }

            ActiveSession = new ActiveTourGigSession
            {
                BandId = band.Id,
                Gig = gig,
                Songs = new List<SongEntry>(songs),
                ParticipatingAccounts = new HashSet<Guid>(),
                WagerEscrowAccounts = initialEscrow,
                WagerPayerAccountId = wagerPayerAccountId ?? Guid.Empty,
            };
            LastCompletedResult = null;

            GlobalVariables.State.IsPractice = false;
            GlobalVariables.State.SetPlaybackSong(firstSong);
            MenuManager.Instance.PushMenu(MenuManager.Menu.DifficultySelect);

            ToastManager.ToastSuccess($"Tour Gig Started: {gig.Name} ({songs.Count} songs at {gig.VenueName})");
            return true;
        }

        public static string? OnGameplaySongCompleted(
            SongEntry song,
            int bandStars,
            float avgHumanPercent,
            IEnumerable<Guid> participatingAccounts,
            out bool isFailureWarning,
            bool suppressToasts = false)
        {
            isFailureWarning = false;
            var session = ActiveSession;
            if (session == null)
            {
                return null;
            }

            foreach (var id in participatingAccounts)
            {
                if (id != Guid.Empty)
                {
                    session.ParticipatingAccounts.Add(id);
                }
            }

            session.Outcomes.Add(new TourGigSongOutcome
            {
                SongHash = song.Hash.ToString(),
                SongName = song.Name.Original ?? string.Empty,
                BandStars = bandStars,
                AverageHumanPercent = avgHumanPercent,
                Failed = false,
            });

            int done = session.Outcomes.Count;
            int total = session.Songs.Count;

            if (done < total)
            {
                string starText = bandStars >= 6 ? "GOLD*" : $"{bandStars}*";
                string progressMsg = $"Gig [{done}/{total}] ({starText}, {avgHumanPercent * 100f:0}%) - {total - done} left";
                if (!suppressToasts)
                {
                    ToastManager.ToastInformation($"Tour {progressMsg}");
                }
                return progressMsg;
            }

            // Final song of the Tour Gig finished - settle bonuses, Tour-only perks, Forge Tokens, and Era progression!
            var livePerkContext = BuildLiveSessionPerkContext(session);
            var result = AccountContainer.CompleteTourGig(
                session.BandId,
                session.Gig,
                session.Outcomes,
                session.ParticipatingAccounts,
                aborted: false,
                explicitPerkContext: livePerkContext,
                wagerEscrowAccountIds: session.WagerEscrowAccounts);

            if (result != null && result.Passed)
            {
                var provenance = BuildSessionForgeProvenance(session, result, livePerkContext);
                AccountContainer.SaveLatestForgeProvenance(session.BandId, session.ParticipatingAccounts, provenance);
                if (result.EligibleForAiForge)
                {
                    PendingForgePromptProvenance = provenance;
                }
            }

            LastCompletedResult = result;
            ActiveSession = null;

            if (result == null)
            {
                return null;
            }

            isFailureWarning = !result.Passed;
            string summary = FormatCompactGigResult(result);
            if (!suppressToasts)
            {
                if (result.Passed) ToastManager.ToastSuccess(summary);
                else ToastManager.ToastWarning(summary);
            }

            return summary;
        }

        public static string FormatCompactGigResult(TourGigCompletionResult result)
        {
            if (result.Passed)
            {
                int totalTokens = result.ForgeTokensAwarded + result.TourCompletionForgeTokens;
                string tokenText = totalTokens > 0
                    ? $", +{totalTokens} Forge Token (AI Forge Ready!)"
                    : string.Empty;
                string eraText = result.EraUpgraded
                    ? $" | ERA {result.NewEra}: {result.NewTransportName}!"
                    : string.Empty;
                string tourText = result.TourCompleted
                    ? $" | TOUR COMPLETE: {result.CompletedTourName} (+${result.TourCompletionBonusCash:N0})!"
                    : string.Empty;
                return $"GIG CLEARED! {result.GigName} ({result.AverageStars:0.0}*) +${result.BonusCashAwardedPerAccount:N0}, +{result.BonusFansAwarded:N0} Fans{tokenText}{eraText}{tourText}";
            }

            string wagerNote = result.IsWager && result.WagerBuyIn > 0
                ? $" (Lost ${result.WagerBuyIn:N0})"
                : string.Empty;
            return $"Gig Failed: {result.GigName} - {result.FailureReason}{wagerNote}";
        }

        public static void AbortActiveGig(string reason)
        {
            var session = ActiveSession;
            if (session == null)
            {
                return;
            }

            var result = AccountContainer.CompleteTourGig(
                session.BandId,
                session.Gig,
                session.Outcomes,
                session.ParticipatingAccounts,
                aborted: true,
                abortReason: reason);

            LastCompletedResult = result;
            ActiveSession = null;

            if (result != null)
            {
                EmitGigCompletionToasts(result);
            }
        }

        private static void EmitGigCompletionToasts(TourGigCompletionResult result)
        {
            if (result.Passed)
            {
                string tokenText = result.ForgeTokensAwarded > 0
                    ? $" | +{result.ForgeTokensAwarded} AI Forge Token(s)!"
                    : string.Empty;
                ToastManager.ToastSuccess(
                    $"GIG CLEARED! {result.GigName} ({result.AverageStars:0.0}* avg) - +${result.BonusCashAwardedPerAccount:N0} Cash | +{result.BonusFansAwarded:N0} Fans{tokenText}");

                if (result.EraUpgraded)
                {
                    ToastManager.ToastSuccess(
                        $"NEW ERA UNLOCKED! {result.BandName} reached Era {result.NewEra}: {result.NewEraName} ({result.NewTransportName})!");
                }

                if (result.TourCompleted)
                {
                    string shopUnlockNote = !string.IsNullOrWhiteSpace(result.UnlockedShopTag)
                        ? " New Tour Gear unlocked in Shop!"
                        : string.Empty;
                    ToastManager.ToastSuccess(
                        $"TOUR COMPLETED! {result.CompletedTourName} - +${result.TourCompletionBonusCash:N0} Bonus Cash | +{result.TourCompletionBonusFans:N0} Fans!{shopUnlockNote}");
                }
            }
            else
            {
                string wagerNote = result.IsWager && result.WagerBuyIn > 0
                    ? $" (Forfeited ${result.WagerBuyIn:N0} Wager Buy-In)"
                    : string.Empty;
                ToastManager.ToastWarning(
                    $"Gig Failed: {result.GigName} - {result.FailureReason}{wagerNote}");
            }
        }

        public static Guid ResolvePrimarySeatedAccountId()
        {
            foreach (var player in PlayerContainer.Players)
            {
                if (player.Profile.IsBot) continue;
                var accId = AccountContainer.GetActiveAccountId(player.Profile.Id);
                if (accId.HasValue) return accId.Value;
            }

            // When no player is seated yet, prefer the active band's founder / primary member
            var activeBand = AccountContainer.GetActiveBand();
            if (activeBand != null)
            {
                var members = AccountContainer.GetBandMembers(activeBand.Id);
                var preferredMember = members
                    .Select(m => (Member: m, Account: AccountContainer.GetAccount(m.AccountId)))
                    .Where(x => x.Account != null)
                    .OrderByDescending(x => x.Member.RoleLabel != null &&
                        x.Member.RoleLabel.IndexOf("Founder", StringComparison.OrdinalIgnoreCase) >= 0)
                    .ThenByDescending(x => x.Account!.LifetimeCurrencyEarned)
                    .ThenByDescending(x => x.Account!.CurrencyBalance)
                    .FirstOrDefault();

                if (preferredMember.Account != null)
                {
                    return preferredMember.Account.Id;
                }
            }

            var best = AccountContainer.GetAllAccounts()
                .OrderByDescending(a => a.LifetimeCurrencyEarned)
                .ThenByDescending(a => a.CurrencyBalance)
                .ThenByDescending(a => a.LastPlayedAt)
                .ThenBy(a => a.CreatedAt)
                .FirstOrDefault();
            return best?.Id ?? Guid.Empty;
        }

        private static ForgedPerkContext BuildLiveSessionPerkContext(ActiveTourGigSession session)
        {
            var genres = new List<string>(session.Songs.Count);
            var years = new List<int>(session.Songs.Count);
            foreach (var song in session.Songs)
            {
                string g = song.Genre.Original ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(g)) genres.Add(g);
                if (song.YearAsNumber > 1900) years.Add(song.YearAsNumber);
            }

            bool anyRg = false;
            bool anyPlastic = false;
            foreach (var p in PlayerContainer.Players)
            {
                if (p.Profile.IsBot) continue;
                if (p.Profile.GameMode == GameMode.ProGuitar)
                {
                    anyRg = true;
                }
                else
                {
                    anyPlastic = true;
                }
            }

            string trackMode = anyRg && anyPlastic ? "Hybrid" : (anyRg ? "SessionPro" : "Arena");
            return new ForgedPerkContext
            {
                IsTourMode = true,
                IsWager = session.Gig.IsWager,
                IsHeadliner = session.Gig.IsHeadliner,
                HasRowdyCrowd = session.Gig.Modifiers != null && session.Gig.Modifiers.Contains(GigModifierKind.RowdyCrowd),
                TrackMode = trackMode,
                UsesRealGuitar = anyRg,
                Genres = genres,
                SongYears = years,
                CampaignOrTourTags = $"{session.Gig.CampaignId} {session.Gig.CampaignName}",
            };
        }

        private static ForgedGigProvenance BuildSessionForgeProvenance(
            ActiveTourGigSession session,
            TourGigCompletionResult result,
            ForgedPerkContext perkContext)
        {
            string domInst = "Guitar";
            foreach (var p in PlayerContainer.Players)
            {
                if (p.Profile.IsBot) continue;
                if (p.Profile.GameMode == GameMode.ProGuitar)
                {
                    domInst = p.Profile.CurrentInstrument is Instrument.ProBass_17Fret or Instrument.ProBass_22Fret
                        ? "Real Bass"
                        : "Real Guitar";
                    break;
                }
                domInst = p.Profile.CurrentInstrument switch
                {
                    Instrument.FiveFretBass or Instrument.SixFretBass => "Bass",
                    Instrument.FourLaneDrums or Instrument.FiveLaneDrums or Instrument.ProDrums or Instrument.EliteDrums => "Drums",
                    Instrument.Vocals or Instrument.Harmony or Instrument.PartyVocals => "Vocals",
                    Instrument.Keys or Instrument.ProKeys or Instrument.SixLaneKeys => "Keys",
                    _ => "Guitar",
                };
                break;
            }

            var songs = new List<ForgedSongProvenance>(session.Songs.Count);
            bool allPerfectAccuracy = session.Outcomes.Count > 0;
            for (int i = 0; i < session.Songs.Count; i++)
            {
                var s = session.Songs[i];
                var outcome = i < session.Outcomes.Count ? session.Outcomes[i] : null;
                float acc = outcome?.AverageHumanPercent ?? result.AveragePercent;
                if (acc < 0.9999f) allPerfectAccuracy = false;

                songs.Add(new ForgedSongProvenance
                {
                    Title = s.Name.Original ?? "Song",
                    Artist = s.Artist.Original ?? string.Empty,
                    Genre = s.Genre.Original ?? string.Empty,
                    Year = s.YearAsNumber,
                    Stars = outcome?.BandStars ?? (int) Math.Round(result.AverageStars),
                    Accuracy = acc,
                    IsFc = acc >= 0.9999f,
                });
            }

            return new ForgedGigProvenance
            {
                BandName = result.BandName,
                GigId = session.Gig.Id,
                GigName = session.Gig.Name,
                TourId = result.TourCompleted ? result.CompletedTourId : session.Gig.CampaignId,
                TourName = result.TourCompleted ? result.CompletedTourName : session.Gig.CampaignName,
                VenueId = session.Gig.VenueId,
                VenueName = session.Gig.VenueName,
                Era = Math.Max(1, session.Gig.RequiredEra),
                TrackMode = string.IsNullOrWhiteSpace(perkContext.TrackMode) ? "Arena" : perkContext.TrackMode,
                DominantInstrument = domInst,
                IsHeadliner = session.Gig.IsHeadliner,
                IsWager = session.Gig.IsWager,
                IsTourBoss = result.TourCompleted || (session.Gig.IsHeadliner && session.Gig.RequiredEra >= 4),
                AverageStars = result.AverageStars,
                AverageAccuracy = result.AveragePercent,
                IsFullCombo = allPerfectAccuracy,
                Songs = songs,
            };
        }
    }
}
