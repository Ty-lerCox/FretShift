#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core.Input;
using YARG.Core.Song;
using YARG.Helpers.Extensions;
using YARG.Menu;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Playlists;

namespace YARG.Tour.UI
{
    /// <summary>
    /// Full-screen Stitch Screen #3 ("03 · Band Tour Hub — List-Detail"):
    /// Material-You List-Detail Tour Hub backed by the 5 classic campaigns in <c>core_tour.json</c>
    /// (RB1, RB2, RB3, GH3, and Promoter Wager Circuit — 33 gigs), with 3-state slot readiness
    /// ([INSTALLED], [SWITCH INSTRUMENTS], [MISSING]), inline Song Substitute / Player's Choice picker,
    /// 1-click Auto-Substitute, Reroll, and live Tour Gig launch.
    /// </summary>
    public sealed class TourHubMenu : MonoBehaviour
    {
        private sealed class CachedGigRoll
        {
            public List<RolledGigSlot> Slots = new();
            public Dictionary<string, SongEntry> SongsByHash = new(StringComparer.OrdinalIgnoreCase);
            public bool RerollUsed;
        }

        private sealed class FilterTab
        {
            public string Id = string.Empty; // "all" or campaignId
            public string Label = string.Empty;
            public string CountText = string.Empty;
            public bool IsWager;
        }

        private sealed class GigListRow
        {
            public TourGigDefinition Gig = null!;
            public RectTransform Root = null!;
            public GameObject FocusRing = null!;
        }

        private sealed class PickerRow
        {
            public TourSongCandidate Candidate = null!;
            public RectTransform Root = null!;
            public GameObject FocusRing = null!;
        }

        private static string? _pendingFocusGigId;
        private static string? _pendingCampaignFilter;

        public static void FocusGigOnNextOpen(string? gigId, string? campaignFilter = null)
        {
            _pendingFocusGigId = gigId;
            _pendingCampaignFilter = campaignFilter;
        }

        private readonly Dictionary<string, CachedGigRoll> _rollCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<FilterTab> _filters = new();
        private readonly List<GigListRow> _gigRows = new();
        private readonly List<PickerRow> _pickerRows = new();

        private NavigationScheme? _scheme;
        private ScrollRect? _gigListScroll;
        private ScrollRect? _pickerScroll;
        private RectTransform? _detailHost;

        private string _activeFilterId = "all";
        private string? _selectedGigId;
        private int _selectedGigIndex;

        // Inline Song Substitute / Player's Choice Picker state
        private bool _isSongPickerOpen;
        private int _pickerSlotIndex;
        private int _pickerSongIndex;
        private Dictionary<string, SongEntry> _pickerSongsByHash = new(StringComparer.OrdinalIgnoreCase);

        // Cached library pools during active view
        private List<TourSongCandidate> _playablePool = new();
        private List<TourSongCandidate> _fullPool = new();
        private Dictionary<string, SongEntry> _playableByHash = new(StringComparer.OrdinalIgnoreCase);

        private bool _wasDialogOpen;
        private bool _dirty;

        private void Awake()
        {
            TourUiTheme.ConfigureOverlayCanvas(gameObject);
        }

        private void OnEnable()
        {
            // If player backed out of DifficultySelect before starting Song #1, end the unstarted Setlist
            // so TourSessionManager cancels cleanly and refunds any escrowed Wager buy-in.
            if (Setlist.IsPlaying)
            {
                Setlist.EndShow();
            }

            _isSongPickerOpen = false;
            _rollCache.Clear();

            if (!string.IsNullOrWhiteSpace(_pendingCampaignFilter))
            {
                _activeFilterId = _pendingCampaignFilter!;
                _pendingCampaignFilter = null;
            }

            if (!string.IsNullOrWhiteSpace(_pendingFocusGigId))
            {
                _selectedGigId = _pendingFocusGigId;
                _pendingFocusGigId = null;
            }

            AccountContainer.AccountsChanged += OnAccountsChanged;
            PushNavigationScheme();
            RefreshLibraryPools();
            RebuildAll();
        }

        private void OnDisable()
        {
            AccountContainer.AccountsChanged -= OnAccountsChanged;
            if (_scheme != null && Navigator.Instance != null)
            {
                Navigator.Instance.RemoveScheme(_scheme);
                _scheme = null;
            }
        }

        private void Update()
        {
            bool dialogNow = DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing;
            if (_wasDialogOpen && !dialogNow)
            {
                _dirty = true;
            }
            _wasDialogOpen = dialogNow;

            if (_dirty && !dialogNow)
            {
                _dirty = false;
                RefreshLibraryPools();
                RebuildAll();
            }
        }

        private void OnAccountsChanged()
        {
            _dirty = true;
        }

        private void RefreshLibraryPools()
        {
            _playablePool = TourSessionManager.BuildSongCandidates(out _playableByHash);
            _fullPool = TourSessionManager.BuildFullLibraryCandidates(out _);
        }

        private void PushNavigationScheme()
        {
            if (Navigator.Instance == null)
            {
                return;
            }

            if (_scheme != null)
            {
                Navigator.Instance.RemoveScheme(_scheme);
            }

            _scheme = new NavigationScheme(new List<NavigationScheme.Entry>
            {
                new(MenuAction.Green, "Menu.Common.Confirm", OnGreenPressed),
                new(MenuAction.Red, "Menu.Common.Back", OnRedPressed),
                new(MenuAction.Yellow, "Menu.Common.Select", OnYellowPressed),
                new(MenuAction.Blue, "Menu.Common.Select", OnBluePressed),
                new(MenuAction.Orange, "Menu.Common.Select", OnOrangePressed),
                new(MenuAction.Select, "Menu.Common.Select", () => CycleFilterOrPickerSlot(1)),
                new(MenuAction.Up, "Menu.Common.Up", _ => OnVerticalMove(-1)),
                new(MenuAction.Down, "Menu.Common.Down", _ => OnVerticalMove(1)),
                new(MenuAction.Left, "Menu.Common.Left", _ => CycleFilterOrPickerSlot(-1)),
                new(MenuAction.Right, "Menu.Common.Right", _ => CycleFilterOrPickerSlot(1)),
            }, allowsMusicPlayer: false, suppressHelpBar: true);

            Navigator.Instance.PushSchemeImmediate(_scheme);
        }

        private TourGigDefinition? CurrentGig =>
            _selectedGigIndex >= 0 && _selectedGigIndex < _gigRows.Count
                ? _gigRows[_selectedGigIndex].Gig
                : null;

        private CachedGigRoll GetOrCreateRoll(TourGigDefinition gig)
        {
            if (_rollCache.TryGetValue(gig.Id, out var cached))
            {
                return cached;
            }

            var slots = TourSessionManager.RollSlotsForGig(gig, out var byHash);
            var created = new CachedGigRoll
            {
                Slots = slots,
                SongsByHash = byHash,
                RerollUsed = false,
            };
            _rollCache[gig.Id] = created;
            return created;
        }

        // ---- Input Actions ----

        private void OnVerticalMove(int delta)
        {
            if (_isSongPickerOpen)
            {
                if (_pickerRows.Count == 0) return;
                _pickerSongIndex = ((_pickerSongIndex + delta) % _pickerRows.Count + _pickerRows.Count) % _pickerRows.Count;
                RefreshPickerFocus();
                return;
            }

            if (_gigRows.Count == 0)
            {
                return;
            }

            _selectedGigIndex = ((_selectedGigIndex + delta) % _gigRows.Count + _gigRows.Count) % _gigRows.Count;
            _selectedGigId = _gigRows[_selectedGigIndex].Gig.Id;
            RefreshGigListFocus();
            RebuildDetailPane();
        }

        private void CycleFilterOrPickerSlot(int delta)
        {
            if (_isSongPickerOpen)
            {
                var gig = CurrentGig;
                if (gig == null || gig.Slots.Count == 0) return;
                _pickerSlotIndex = ((_pickerSlotIndex + delta) % gig.Slots.Count + gig.Slots.Count) % gig.Slots.Count;
                _pickerSongIndex = 0;
                RebuildDetailPane();
                return;
            }

            if (_filters.Count == 0)
            {
                return;
            }

            int idx = _filters.FindIndex(f => string.Equals(f.Id, _activeFilterId, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) idx = 0;
            int nextIdx = ((idx + delta) % _filters.Count + _filters.Count) % _filters.Count;
            _activeFilterId = _filters[nextIdx].Id;
            _selectedGigId = null;
            RebuildAll();
        }

        private void OnGreenPressed()
        {
            if (_isSongPickerOpen)
            {
                ConfirmPickerSongSelection();
                return;
            }

            TryStartCurrentGig();
        }

        private void OnRedPressed()
        {
            if (_isSongPickerOpen)
            {
                _isSongPickerOpen = false;
                RebuildDetailPane();
                return;
            }

            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.PopMenu();
            }
        }

        private void OnYellowPressed()
        {
            if (_isSongPickerOpen)
            {
                AutoSubstituteUnresolvedForCurrentGig();
                return;
            }

            OpenBandSelect();
        }

        private void OnBluePressed()
        {
            if (_isSongPickerOpen)
            {
                CycleFilterOrPickerSlot(1);
                return;
            }

            OpenSongPickerForBestSlot();
        }

        private void OnOrangePressed()
        {
            if (_isSongPickerOpen)
            {
                _isSongPickerOpen = false;
                RebuildDetailPane();
                return;
            }

            OpenGearShop();
        }

        private void OpenBandSelect()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
            }
        }

        private void OpenAccountHub()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var account = AccountContainer.GetAccount(TourSessionManager.ResolvePrimarySeatedAccountId());
            if (account != null)
            {
                AccountDialogs.ShowAchievementsDialog(account, onChanged: () => _dirty = true);
            }
            else
            {
                AccountDialogs.ShowCreateAccountDialog(_ => _dirty = true);
            }
        }

        private void OpenGearShop()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var account = AccountContainer.GetAccount(TourSessionManager.ResolvePrimarySeatedAccountId());
            if (account != null)
            {
                TourDialogs.ShowGearShopDialog(account, categoryFilter: null, onChanged: () => _dirty = true, returnToTour: false);
            }
            else
            {
                ToastManager.ToastWarning("Create or select a Player Account first.");
            }
        }

        private void OpenSongPickerForSlot(int slotIndex)
        {
            var gig = CurrentGig;
            if (gig == null || gig.Slots.Count == 0)
            {
                return;
            }

            _pickerSlotIndex = Mathf.Clamp(slotIndex, 0, gig.Slots.Count - 1);
            _pickerSongIndex = 0;
            _isSongPickerOpen = true;
            RebuildDetailPane();
        }

        private void OpenSongPickerForBestSlot()
        {
            var gig = CurrentGig;
            if (gig == null || gig.Slots.Count == 0)
            {
                return;
            }

            var roll = GetOrCreateRoll(gig);

            // Priority 1: first unresolved (missing or wrong-instrument) slot
            int unresolvedIdx = roll.Slots.FindIndex(s => s.AssignedSong == null);
            if (unresolvedIdx >= 0)
            {
                OpenSongPickerForSlot(unresolvedIdx);
                return;
            }

            // Priority 2: first Player's Choice or already-substituted slot
            int choiceIdx = roll.Slots.FindIndex(s => s.Rule.Kind == GigSlotKind.PlayerChoice || s.IsSubstituted);
            if (choiceIdx >= 0)
            {
                OpenSongPickerForSlot(choiceIdx);
                return;
            }

            // Priority 3: allow substituting Slot 01 directly
            OpenSongPickerForSlot(0);
        }

        private void AutoSubstituteUnresolvedForCurrentGig()
        {
            var gig = CurrentGig;
            if (gig == null) return;

            var roll = GetOrCreateRoll(gig);
            var candidates = TourSessionManager.BuildSongCandidates(out var freshMap);
            if (candidates.Count == 0)
            {
                ToastManager.ToastWarning("No playable non-stock songs available in your library for active seats.");
                return;
            }

            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var slot in roll.Slots)
            {
                if (slot.AssignedSong != null)
                {
                    used.Add(slot.AssignedSong.SongHash);
                }
            }

            int subbed = 0;
            foreach (var slot in roll.Slots)
            {
                if (slot.AssignedSong != null) continue;

                var replacement = candidates
                    .OrderByDescending(c => c.HasRealGuitar)
                    .ThenBy(c => Math.Abs(c.BandDifficulty - gig.RequiredEra))
                    .FirstOrDefault(c => !used.Contains(c.SongHash))
                    ?? candidates.FirstOrDefault();

                if (replacement != null)
                {
                    slot.AssignedSong = replacement;
                    slot.IsSubstituted = true;
                    slot.IsMissingRequiredSong = false;
                    slot.InstalledButUnplayableForBand = false;
                    used.Add(replacement.SongHash);
                    if (freshMap.TryGetValue(replacement.SongHash, out var entry))
                    {
                        roll.SongsByHash[replacement.SongHash] = entry;
                    }
                    subbed++;
                }
            }

            if (subbed > 0)
            {
                ToastManager.ToastSuccess($"Auto-substituted {subbed} playable library song(s) for '{gig.Name}'.");
                _isSongPickerOpen = false;
                RebuildAll();
            }
        }

        private void RerollDynamicSlotsForCurrentGig()
        {
            var gig = CurrentGig;
            if (gig == null) return;

            var roll = GetOrCreateRoll(gig);
            if (roll.RerollUsed)
            {
                ToastManager.ToastInformation("Free reroll already used for this gig contract.");
                return;
            }

            var prevHashes = roll.Slots
                .Where(s => s.AssignedSong != null)
                .Select(s => s.AssignedSong!.SongHash)
                .ToList();

            var newSlots = TourSessionManager.RollSlotsForGig(gig, out var newMap, prevHashes);
            for (int i = 0; i < Math.Min(newSlots.Count, roll.Slots.Count); i++)
            {
                if ((roll.Slots[i].Rule.Kind == GigSlotKind.PlayerChoice || roll.Slots[i].IsSubstituted) &&
                    roll.Slots[i].AssignedSong != null)
                {
                    newSlots[i].AssignedSong = roll.Slots[i].AssignedSong;
                    newSlots[i].IsSubstituted = roll.Slots[i].IsSubstituted;
                    newSlots[i].IsMissingRequiredSong = false;
                    newSlots[i].InstalledButUnplayableForBand = false;
                    if (roll.SongsByHash.TryGetValue(roll.Slots[i].AssignedSong!.SongHash, out var keptEntry))
                    {
                        newMap[keptEntry.Hash.ToString()] = keptEntry;
                    }
                }
            }

            roll.Slots = newSlots;
            roll.SongsByHash = newMap;
            roll.RerollUsed = true;
            ToastManager.ToastInformation("Rerolled dynamic setlist slots.");
            RebuildDetailPane();
        }

        private void ConfirmPickerSongSelection()
        {
            var gig = CurrentGig;
            if (gig == null || _pickerSongIndex < 0 || _pickerSongIndex >= _pickerRows.Count)
            {
                return;
            }

            var chosen = _pickerRows[_pickerSongIndex].Candidate;
            var roll = GetOrCreateRoll(gig);
            if (_pickerSlotIndex < 0 || _pickerSlotIndex >= roll.Slots.Count)
            {
                return;
            }

            var targetSlot = roll.Slots[_pickerSlotIndex];
            targetSlot.AssignedSong = chosen;
            if (targetSlot.Rule.Kind != GigSlotKind.PlayerChoice)
            {
                targetSlot.IsSubstituted = true;
            }
            targetSlot.IsMissingRequiredSong = false;
            targetSlot.InstalledButUnplayableForBand = false;

            if (_pickerSongsByHash.TryGetValue(chosen.SongHash, out var entry))
            {
                roll.SongsByHash[chosen.SongHash] = entry;
            }
            else if (_playableByHash.TryGetValue(chosen.SongHash, out var fallbackEntry))
            {
                roll.SongsByHash[chosen.SongHash] = fallbackEntry;
            }

            ToastManager.ToastSuccess($"Slot {_pickerSlotIndex + 1:00}: {chosen.Name} — {chosen.Artist}");

            // If another slot is still unresolved, advance to it automatically; otherwise close picker
            int nextUnresolved = roll.Slots.FindIndex(s => s.AssignedSong == null);
            if (nextUnresolved >= 0 && nextUnresolved != _pickerSlotIndex)
            {
                _pickerSlotIndex = nextUnresolved;
                _pickerSongIndex = 0;
                RebuildDetailPane();
            }
            else
            {
                _isSongPickerOpen = false;
                RebuildAll();
            }
        }

        private void TryStartCurrentGig()
        {
            var band = AccountContainer.GetActiveBand();
            var gig = CurrentGig;
            if (band == null)
            {
                OpenBandSelect();
                return;
            }

            if (gig == null)
            {
                return;
            }

            if (band.CurrentEra < gig.RequiredEra)
            {
                long reqFans = GetRequiredFansForEra(gig.RequiredEra);
                ToastManager.ToastWarning(
                    $"Locked until Era {gig.RequiredEra} ({reqFans:N0} Band Fans — currently {band.TotalFans:N0}).");
                return;
            }

            var payerId = TourSessionManager.ResolvePrimarySeatedAccountId();
            var payer = AccountContainer.GetAccount(payerId);
            if (gig.IsWager && gig.WagerBuyIn > 0)
            {
                long wallet = payer?.CurrencyBalance ?? 0L;
                if (wallet < gig.WagerBuyIn)
                {
                    ToastManager.ToastWarning(
                        $"Need ${gig.WagerBuyIn:N0} in {payer?.DisplayName ?? "account"}'s wallet for Wager Buy-In (Current: ${wallet:N0}).");
                    return;
                }
            }

            var roll = GetOrCreateRoll(gig);
            var resolvedSongs = new List<SongEntry>();
            int unresolvedCount = 0;
            foreach (var slot in roll.Slots)
            {
                if (slot.AssignedSong != null &&
                    (roll.SongsByHash.TryGetValue(slot.AssignedSong.SongHash, out var entry) ||
                     _playableByHash.TryGetValue(slot.AssignedSong.SongHash, out entry)))
                {
                    resolvedSongs.Add(entry);
                }
                else
                {
                    unresolvedCount++;
                }
            }

            if (unresolvedCount > 0)
            {
                ToastManager.ToastInformation(
                    $"{unresolvedCount} slot(s) need a local substitute or instrument change — pick a substitute song.");
                OpenSongPickerForBestSlot();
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
        }

        // ---- UI Building ----

        private void RebuildAll()
        {
            transform.DestroyChildren();
            _filters.Clear();
            _gigRows.Clear();
            _pickerRows.Clear();
            _gigListScroll = null;
            _pickerScroll = null;
            _detailHost = null;

            var band = AccountContainer.GetActiveBand();
            if (band == null)
            {
                // Auto-route to Band Select if somehow no active band exists
                var frameEmpty = TourUiTheme.CreateScreenFrame(transform, "EmptyTourFrame");
                TourUiTheme.CreateText(frameEmpty, "Select or create a Band to begin your Tour...", 22f, TourUiTheme.TextSecondary, TMPro.FontWeight.SemiBold, TMPro.TextAlignmentOptions.Center);
                OpenBandSelect();
                return;
            }

            var passedIds = AccountContainer.GetPassedGigIds(band.Id);
            var primaryAcc = AccountContainer.GetAccount(TourSessionManager.ResolvePrimarySeatedAccountId());
            string dot = TourUiTheme.MidDot();

            var frame = TourUiTheme.CreateScreenFrame(transform, "TourHubFrame");

            // 1. Top Hero Bar (70px)
            BuildTopHeroBar(frame, band, primaryAcc, dot);

            // 2. Live 5-Campaign Filter Chips Bar (44px)
            BuildCampaignFilterBar(frame, band, passedIds);

            // 3. Material-You List-Detail Body
            var listDetail = TourUiTheme.CreateChild(frame, "ListDetailBody");
            var ldLe = listDetail.gameObject.AddComponent<LayoutElement>();
            ldLe.flexibleWidth = 1f;
            ldLe.flexibleHeight = 1f;
            ldLe.minHeight = 0f;

            var ldHlg = listDetail.gameObject.AddComponent<HorizontalLayoutGroup>();
            ldHlg.padding = new RectOffset(24, 24, 11, 11);
            ldHlg.spacing = 16f;
            ldHlg.childControlWidth = true;
            ldHlg.childControlHeight = true;
            ldHlg.childForceExpandWidth = false;
            ldHlg.childForceExpandHeight = true;

            // Left Pane (488px fixed)
            BuildLeftGigListPane(listDetail, band, passedIds, dot);

            // Right Pane (flex 1)
            _detailHost = TourUiTheme.CreatePanel(
                listDetail,
                "DetailPane",
                TourUiTheme.BgSurface,
                radius: 14,
                borderColor: TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.26f),
                borderThickness: 1);
            var detailLe = _detailHost.gameObject.AddComponent<LayoutElement>();
            detailLe.flexibleWidth = 1f;
            detailLe.flexibleHeight = 1f;
            detailLe.minWidth = 400f;
            detailLe.minHeight = 0f;

            var detailVlg = _detailHost.gameObject.AddComponent<VerticalLayoutGroup>();
            detailVlg.childControlWidth = true;
            detailVlg.childControlHeight = true;
            detailVlg.childForceExpandWidth = true;
            detailVlg.childForceExpandHeight = false;
            detailVlg.spacing = 0f;

            RebuildDetailPane();
            RefreshGigListFocus();

            // 4. Persistent 46px 5-Fret Footer Dock
            TourUiTheme.CreateFooterDock(
                frame,
                new[]
                {
                    new TourUiTheme.FretHint(TourUiTheme.Emerald, "Start Gig", OnGreenPressed),
                    new TourUiTheme.FretHint(TourUiTheme.Crimson, "Back", OnRedPressed),
                    new TourUiTheme.FretHint(TourUiTheme.Gold, "Switch Band", OnYellowPressed),
                    new TourUiTheme.FretHint(TourUiTheme.Blue, "Swap Alt Song", OnBluePressed),
                    new TourUiTheme.FretHint(TourUiTheme.Amber, "Gear Shop", OnOrangePressed),
                },
                $"LEFT / RIGHT: FILTER 5 CLASSIC CAMPAIGNS ({TourSessionManager.TourCatalog.Gigs.Count} GIGS) {dot} ZERO STOCK SONGS",
                height: 46f);
        }

        private void BuildTopHeroBar(RectTransform parent, BandRecord band, PlayerAccountRecord? account, string dot)
        {
            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            var arena = SplitCareerCalculator.GetArenaRank(band.ArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(band.SessionProXp);

            var hero = TourUiTheme.CreatePanel(parent, "TopHeroBar", TourUiTheme.Hex("#0B101B", 0.94f), radius: 0);
            var heroLe = hero.gameObject.AddComponent<LayoutElement>();
            heroLe.preferredHeight = 70f;
            heroLe.minHeight = 70f;

            var divider = TourUiTheme.CreateChild(hero, "BottomDivider");
            divider.anchorMin = new Vector2(0f, 0f);
            divider.anchorMax = new Vector2(1f, 0f);
            divider.offsetMin = Vector2.zero;
            divider.offsetMax = new Vector2(0f, 1f);
            divider.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            divider.gameObject.AddComponent<Image>().color = TourUiTheme.BorderSubtle;

            var hlg = hero.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(24, 24, 8, 8);
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Left: Band Identity + Era + Fans Bar
            var bandBlock = TourUiTheme.CreateChild(hero, "BandBlock");
            var bbHlg = bandBlock.gameObject.AddComponent<HorizontalLayoutGroup>();
            bbHlg.spacing = 12f;
            bbHlg.childAlignment = TextAnchor.MiddleLeft;
            bbHlg.childControlWidth = true;
            bbHlg.childControlHeight = true;
            bbHlg.childForceExpandWidth = false;
            bandBlock.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var avatar = TourUiTheme.CreatePanel(
                bandBlock,
                "BandAvatar",
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.22f),
                radius: 10,
                borderColor: TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.45f));
            var avLe = avatar.gameObject.AddComponent<LayoutElement>();
            avLe.preferredWidth = 44f;
            avLe.preferredHeight = 44f;
            var avHlg = avatar.gameObject.AddComponent<HorizontalLayoutGroup>();
            avHlg.childAlignment = TextAnchor.MiddleCenter;
            avHlg.childControlWidth = true;
            avHlg.childControlHeight = true;
            TourUiTheme.CreateText(avatar, TourUiTheme.BuildMonogram(band.BandName), 19.5f, TourUiTheme.Cyan, TMPro.FontWeight.Heavy, TMPro.TextAlignmentOptions.Center);

            var infoCol = TourUiTheme.CreateChild(bandBlock, "BandInfo");
            var icVlg = infoCol.gameObject.AddComponent<VerticalLayoutGroup>();
            icVlg.spacing = 4f;
            icVlg.childControlWidth = true;
            icVlg.childControlHeight = true;
            icVlg.childForceExpandWidth = false;

            var nameRow = TourUiTheme.CreateChild(infoCol, "NameRow");
            var nrHlg = nameRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            nrHlg.spacing = 8f;
            nrHlg.childAlignment = TextAnchor.MiddleLeft;
            nrHlg.childControlWidth = true;
            nrHlg.childControlHeight = true;
            nrHlg.childForceExpandWidth = false;

            TourUiTheme.CreateText(nameRow, band.BandName, 24f, TourUiTheme.TextPrimary, TMPro.FontWeight.Heavy, uppercase: true);
            TourUiTheme.CreatePill(
                nameRow,
                $"ERA {era.EraNumber} {dot} {era.TransportName.ToUpperInvariant()}",
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.14f),
                TourUiTheme.Cyan,
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.35f),
                fontSize: 9.5f,
                padX: 8,
                padY: 2);

            var fansRow = TourUiTheme.CreateChild(infoCol, "FansRow");
            var frHlg = fansRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            frHlg.spacing = 8f;
            frHlg.childAlignment = TextAnchor.MiddleLeft;
            frHlg.childControlWidth = true;
            frHlg.childControlHeight = true;
            frHlg.childForceExpandWidth = false;

            float fanRatio = era.IsMaxEra
                ? 1f
                : Mathf.Clamp01((float) (band.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
            var barWrap = TourUiTheme.CreateChild(fansRow, "BarWrap");
            var bwLe = barWrap.gameObject.AddComponent<LayoutElement>();
            bwLe.preferredWidth = 128f;
            bwLe.preferredHeight = 6f;
            var bwLayout = barWrap.gameObject.AddComponent<HorizontalLayoutGroup>();
            bwLayout.childControlWidth = true;
            bwLayout.childControlHeight = true;
            bwLayout.childForceExpandWidth = true;
            TourUiTheme.CreateProgressBar(barWrap, fanRatio, TourUiTheme.Cyan, height: 6f);

            string fansCap = era.IsMaxEra
                ? $"<color=#E2E8F0><b>{band.TotalFans:N0}</b></color> Fans (Max Era)"
                : $"<color=#E2E8F0><b>{band.TotalFans:N0} / {era.NextEraMinFans:N0}</b></color> Fans to Era {era.EraNumber + 1}";
            TourUiTheme.CreateText(fansRow, fansCap, 11f, TourUiTheme.TextSecondary, TMPro.FontWeight.Medium);

            // Center: Split Career Pills
            BuildHeroRankPill(hero, $"ARENA TOUR {dot} PLASTIC", $"Rank {arena.Rank} {dot} {arena.Title}", TourUiTheme.Cyan);
            BuildHeroRankPill(hero, $"SESSION PRO {dot} REAL", $"Rank {session.Rank} {dot} {session.Title}", TourUiTheme.Emerald);

            // Right: Economy & Quick Action Buttons
            string accName = account != null ? account.DisplayName : "Guest";
            long cash = account?.CurrencyBalance ?? 0L;
            int tokens = account?.ForgeTokens ?? 0;

            var walletBox = BuildHeroEconBox(hero, $"WALLET ({accName})", $"${cash:N0}", TourUiTheme.Emerald);
            TourUiTheme.MakeInteractive(walletBox, OpenAccountHub);

            BuildHeroEconBox(hero, "FORGE TOKENS", $"{tokens} FT", TourUiTheme.Gold);

            TourUiTheme.CreateActionButton(
                hero,
                "Switch Band",
                TourUiTheme.BgElevated,
                TourUiTheme.TextPrimary,
                TourUiTheme.BorderStrong,
                height: 40f,
                fontSize: 12f,
                onClick: OpenBandSelect,
                padX: 12,
                radius: 8,
                weight: TMPro.FontWeight.SemiBold);

            TourUiTheme.CreateActionButton(
                hero,
                "Gear Shop",
                TourUiTheme.BgElevated,
                TourUiTheme.Gold,
                TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.38f),
                height: 40f,
                fontSize: 12f,
                onClick: OpenGearShop,
                padX: 12,
                radius: 8,
                weight: TMPro.FontWeight.SemiBold);
        }

        private static void BuildHeroRankPill(Transform parent, string kicker, string value, Color accent)
        {
            var box = TourUiTheme.CreatePanel(parent, "HeroRank", TourUiTheme.BgSurface, radius: 8, borderColor: TourUiTheme.BorderSubtle);
            var le = box.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 42f;

            var vlg = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(11, 11, 4, 4);
            vlg.spacing = 0f;
            vlg.childAlignment = TextAnchor.MiddleLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false;

            var k = TourUiTheme.CreateText(box, kicker, 8.5f, accent, TMPro.FontWeight.Bold, uppercase: true);
            k.characterSpacing = 2.5f;
            TourUiTheme.CreateText(box, value, 14.5f, TourUiTheme.TextPrimary, TMPro.FontWeight.Bold, uppercase: true);
        }

        private static RectTransform BuildHeroEconBox(Transform parent, string kicker, string value, Color valueColor)
        {
            var box = TourUiTheme.CreatePanel(parent, $"Econ_{kicker}", TourUiTheme.BgSurface, radius: 8, borderColor: TourUiTheme.BorderSubtle, raycastTarget: true);
            var le = box.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 42f;

            var vlg = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(11, 11, 4, 4);
            vlg.spacing = 0f;
            vlg.childAlignment = TextAnchor.MiddleLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = false;

            var k = TourUiTheme.CreateText(box, kicker, 8.5f, TourUiTheme.TextMuted, TMPro.FontWeight.Bold, uppercase: true);
            k.characterSpacing = 2f;
            TourUiTheme.CreateText(box, value, 13.5f, valueColor, TMPro.FontWeight.Bold);
            return box;
        }

        private void BuildCampaignFilterBar(RectTransform parent, BandRecord band, HashSet<string> passedIds)
        {
            var allGigs = TourSessionManager.TourCatalog.Gigs;
            int totalCleared = allGigs.Count(g => passedIds.Contains(g.Id));

            _filters.Add(new FilterTab
            {
                Id = "all",
                Label = "All Campaigns",
                CountText = $"{totalCleared}/{allGigs.Count}",
                IsWager = false,
            });

            var campaigns = TourSessionManager.TourCatalog.GetCampaigns(includeWagers: true);
            foreach (var c in campaigns)
            {
                var cGigs = TourSessionManager.TourCatalog.GetGigsForCampaign(c.Id);
                int cCleared = cGigs.Count(g => passedIds.Contains(g.Id));
                _filters.Add(new FilterTab
                {
                    Id = c.Id,
                    Label = ShortenCampaignChipName(c.Name),
                    CountText = c.IsWager ? $"{cGigs.Count}" : $"{cCleared}/{cGigs.Count}",
                    IsWager = c.IsWager,
                });
            }

            if (!_filters.Any(f => string.Equals(f.Id, _activeFilterId, StringComparison.OrdinalIgnoreCase)))
            {
                _activeFilterId = "all";
            }

            var bar = TourUiTheme.CreatePanel(parent, "CampaignFilterBar", TourUiTheme.Hex("#101726", 0.80f), radius: 0);
            var barLe = bar.gameObject.AddComponent<LayoutElement>();
            barLe.preferredHeight = 44f;
            barLe.minHeight = 44f;

            var divider = TourUiTheme.CreateChild(bar, "BottomDivider");
            divider.anchorMin = new Vector2(0f, 0f);
            divider.anchorMax = new Vector2(1f, 0f);
            divider.offsetMin = Vector2.zero;
            divider.offsetMax = new Vector2(0f, 1f);
            divider.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            divider.gameObject.AddComponent<Image>().color = TourUiTheme.BorderSubtle;

            var hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(24, 24, 6, 6);
            hlg.spacing = 7f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            foreach (var tab in _filters)
            {
                bool active = string.Equals(tab.Id, _activeFilterId, StringComparison.OrdinalIgnoreCase);
                Color bg = active
                    ? (tab.IsWager ? TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.24f) : TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.17f))
                    : (tab.IsWager ? TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.08f) : new Color(1f, 1f, 1f, 0.04f));
                Color border = active
                    ? (tab.IsWager ? TourUiTheme.Crimson : TourUiTheme.Cyan)
                    : (tab.IsWager ? TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.38f) : TourUiTheme.BorderSubtle);
                Color txtCol = active
                    ? Color.white
                    : (tab.IsWager ? TourUiTheme.Hex("#FCA5A5") : TourUiTheme.TextSecondary);
                string countHex = active ? (tab.IsWager ? "#FECACA" : "#00D3FF") : "#94A3B8";

                var chip = TourUiTheme.CreatePanel(bar, $"Chip_{tab.Id}", bg, radius: 14, borderColor: border, borderThickness: active ? 2 : 1, raycastTarget: true);
                var chipLe = chip.gameObject.AddComponent<LayoutElement>();
                chipLe.preferredHeight = 29f;

                var chipHlg = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
                chipHlg.padding = new RectOffset(11, 11, 0, 0);
                chipHlg.spacing = 5f;
                chipHlg.childAlignment = TextAnchor.MiddleCenter;
                chipHlg.childControlWidth = true;
                chipHlg.childControlHeight = true;
                chipHlg.childForceExpandWidth = false;

                TourUiTheme.CreateText(
                    chip,
                    $"{tab.Label}  <size=88%><color={countHex}><b>{tab.CountText}</b></color></size>",
                    11f,
                    txtCol,
                    active ? TMPro.FontWeight.Bold : TMPro.FontWeight.SemiBold);

                string capturedId = tab.Id;
                TourUiTheme.MakeInteractive(chip, () =>
                {
                    if (!string.Equals(_activeFilterId, capturedId, StringComparison.OrdinalIgnoreCase))
                    {
                        _activeFilterId = capturedId;
                        _selectedGigId = null;
                        _isSongPickerOpen = false;
                        RebuildAll();
                    }
                });
            }

            var spacer = TourUiTheme.CreateChild(bar, "Spacer");
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var last = TourSessionManager.LastCompletedResult;
            if (last != null)
            {
                Color lastCol = last.Passed ? TourUiTheme.Emerald : TourUiTheme.Crimson;
                string tag = last.Passed ? "LAST GIG CLEARED" : "LAST GIG FAILED";
                TourUiTheme.CreatePill(
                    bar,
                    $"{tag}: {last.GigName} ({last.AverageStars:0.0}{TourUiTheme.StarGlyph()})",
                    TourUiTheme.WithAlpha(lastCol, 0.14f),
                    lastCol,
                    TourUiTheme.WithAlpha(lastCol, 0.36f),
                    fontSize: 9.5f,
                    padX: 8,
                    padY: 3);
            }
            else
            {
                TourUiTheme.CreateText(
                    bar,
                    $"<color=#22C55E>{TourUiTheme.BulletDot()}</color> 0 YARG Stock Songs",
                    10.5f,
                    TourUiTheme.TextSecondary,
                    TMPro.FontWeight.SemiBold,
                    TMPro.TextAlignmentOptions.MidlineRight);
            }
        }

        private void BuildLeftGigListPane(RectTransform parent, BandRecord band, HashSet<string> passedIds, string dot)
        {
            var pane = TourUiTheme.CreatePanel(parent, "LeftListPane", TourUiTheme.BgPane, radius: 14, borderColor: TourUiTheme.BorderSubtle);
            var paneLe = pane.gameObject.AddComponent<LayoutElement>();
            paneLe.preferredWidth = 486f;
            paneLe.minWidth = 486f;
            paneLe.flexibleHeight = 1f;

            var paneVlg = pane.gameObject.AddComponent<VerticalLayoutGroup>();
            paneVlg.padding = new RectOffset(12, 12, 10, 10);
            paneVlg.spacing = 6f;
            paneVlg.childControlWidth = true;
            paneVlg.childControlHeight = true;
            paneVlg.childForceExpandWidth = true;
            paneVlg.childForceExpandHeight = false;

            var filteredGigs = GetFilteredGigs(band, passedIds, out string? recommendedNextId);

            int humanSeats = PlayerContainer.Players.Count(p => !p.Profile.IsBot);
            string seatsText = humanSeats > 0 ? $"{humanSeats} Seat{(humanSeats == 1 ? "" : "s")}" : "Solo Ready";

            var headRow = TourUiTheme.CreateChild(pane, "PaneHeader");
            var headHlg = headRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            headHlg.padding = new RectOffset(4, 4, 1, 3);
            headHlg.childControlWidth = true;
            headHlg.childControlHeight = true;
            headHlg.childForceExpandWidth = false;

            string leftHead = string.Equals(_activeFilterId, "all", StringComparison.OrdinalIgnoreCase)
                ? $"5 CLASSIC CAMPAIGNS {dot} {filteredGigs.Count} GIGS"
                : $"{filteredGigs.Count} GIGS IN CAMPAIGN";
            var lh = TourUiTheme.CreateText(headRow, leftHead, 9.5f, TourUiTheme.TextMuted, TMPro.FontWeight.Bold, uppercase: true);
            lh.characterSpacing = 2.5f;
            lh.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var rh = TourUiTheme.CreateText(
                headRow,
                $"ERA 1–{band.CurrentEra} UNLOCKED {dot} {seatsText.ToUpperInvariant()}",
                9.5f,
                TourUiTheme.TextMuted,
                TMPro.FontWeight.Bold,
                TMPro.TextAlignmentOptions.MidlineRight);
            rh.characterSpacing = 2f;

            _gigListScroll = TourUiTheme.CreateVerticalScrollView(pane, "GigListScroll", spacing: 6f);

            // Resolve initial selection
            int resolvedIndex = 0;
            if (!string.IsNullOrWhiteSpace(_selectedGigId))
            {
                int found = filteredGigs.FindIndex(g => string.Equals(g.Id, _selectedGigId, StringComparison.OrdinalIgnoreCase));
                if (found >= 0) resolvedIndex = found;
            }
            else if (!string.IsNullOrWhiteSpace(recommendedNextId))
            {
                int recIdx = filteredGigs.FindIndex(g => string.Equals(g.Id, recommendedNextId, StringComparison.OrdinalIgnoreCase));
                if (recIdx >= 0) resolvedIndex = recIdx;
            }

            _selectedGigIndex = filteredGigs.Count > 0 ? Mathf.Clamp(resolvedIndex, 0, filteredGigs.Count - 1) : -1;
            _selectedGigId = _selectedGigIndex >= 0 ? filteredGigs[_selectedGigIndex].Id : null;

            for (int i = 0; i < filteredGigs.Count; i++)
            {
                var gig = filteredGigs[i];
                bool isNext = !string.IsNullOrWhiteSpace(recommendedNextId) &&
                    string.Equals(gig.Id, recommendedNextId, StringComparison.OrdinalIgnoreCase);
                var row = BuildGigListItem(_gigListScroll.content, band, gig, passedIds.Contains(gig.Id), isNext, i, dot);
                _gigRows.Add(row);
            }
        }

        private List<TourGigDefinition> GetFilteredGigs(BandRecord band, HashSet<string> passedIds, out string? recommendedNextId)
        {
            List<TourGigDefinition> list;
            if (string.Equals(_activeFilterId, "all", StringComparison.OrdinalIgnoreCase))
            {
                // Show unlocked uncleared standard gigs first (sorted by Era, readiness, then campaign order),
                // then unlocked wagers, then cleared gigs, then Era-locked gigs!
                list = TourSessionManager.TourCatalog.Gigs
                    .OrderBy(g =>
                    {
                        bool unlocked = band.CurrentEra >= g.RequiredEra;
                        bool cleared = passedIds.Contains(g.Id);
                        if (unlocked && !cleared && !g.IsWager) return 0;
                        if (unlocked && !cleared && g.IsWager) return 1;
                        if (unlocked && cleared) return 2;
                        return 3;
                    })
                    .ThenBy(g => g.RequiredEra)
                    .ToList();
            }
            else
            {
                list = TourSessionManager.TourCatalog.GetGigsForCampaign(_activeFilterId);
            }

            recommendedNextId = list.FirstOrDefault(g => !g.IsWager && band.CurrentEra >= g.RequiredEra && !passedIds.Contains(g.Id))?.Id
                ?? list.FirstOrDefault(g => band.CurrentEra >= g.RequiredEra && !passedIds.Contains(g.Id))?.Id;

            return list;
        }

        private GigListRow BuildGigListItem(
            RectTransform parent,
            BandRecord band,
            TourGigDefinition gig,
            bool cleared,
            bool isNext,
            int rowIndex,
            string dot)
        {
            bool unlocked = band.CurrentEra >= gig.RequiredEra;
            var readiness = EvaluateCachedOrLiveReadiness(gig);

            Color fill = gig.IsWager
                ? TourUiTheme.Hex("#221218", 0.78f)
                : cleared
                    ? TourUiTheme.Hex("#12211B", 0.62f)
                    : !unlocked
                        ? TourUiTheme.Hex("#101521", 0.58f)
                        : TourUiTheme.Hex("#161E2E", 0.88f);
            Color border = gig.IsWager
                ? TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.32f)
                : cleared
                    ? TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.24f)
                    : TourUiTheme.BorderSubtle;

            var item = TourUiTheme.CreatePanel(parent, $"Gig_{gig.Id}", fill, radius: 10, borderColor: border, raycastTarget: true);
            var focusRing = TourUiTheme.AddFocusRing(item, radius: 10);

            var vlg = item.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(11, 11, 8, 8);
            vlg.spacing = 3.5f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Top line: Campaign tag + Gig Title + Status Pills
            var top = TourUiTheme.CreateChild(item, "Top");
            var topHlg = top.gameObject.AddComponent<HorizontalLayoutGroup>();
            topHlg.spacing = 6f;
            topHlg.childAlignment = TextAnchor.MiddleLeft;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;

            var (campTag, campBg, campTxt, campBorder) = TourUiTheme.GetCampaignTagStyle(gig.CampaignId, isWager: gig.IsWager);
            TourUiTheme.CreatePill(top, campTag, campBg, campTxt, campBorder, fontSize: 8.5f, padX: 5, padY: 2, radius: 4);

            var title = TourUiTheme.CreateText(
                top,
                gig.Name,
                16.5f,
                unlocked ? TourUiTheme.TextPrimary : TourUiTheme.TextMuted,
                TMPro.FontWeight.Heavy,
                uppercase: true);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            if (!unlocked)
            {
                TourUiTheme.CreatePill(
                    top,
                    $"ERA {gig.RequiredEra} · {FormatShortNumber(GetRequiredFansForEra(gig.RequiredEra))}".Replace("·", dot),
                    new Color(1f, 1f, 1f, 0.05f),
                    TourUiTheme.TextMuted,
                    TourUiTheme.BorderSubtle,
                    fontSize: 8.5f,
                    padX: 6,
                    padY: 2,
                    radius: 5);
            }
            else
            {
                if (isNext)
                {
                    TourUiTheme.CreatePill(top, "NEXT", TourUiTheme.Cyan, TourUiTheme.CyanDarkText, null, 8.5f, 6, 2, 5);
                }

                if (cleared)
                {
                    TourUiTheme.CreatePill(
                        top,
                        "CLEARED",
                        TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.18f),
                        TourUiTheme.Emerald,
                        TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.38f),
                        8.5f, 6, 2, 5);
                }

                if (gig.IsWager)
                {
                    TourUiTheme.CreatePill(
                        top,
                        $"BUY-IN ${FormatShortNumber(gig.WagerBuyIn)}",
                        TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.22f),
                        TourUiTheme.Hex("#FCA5A5"),
                        TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.44f),
                        8.5f, 6, 2, 5);
                }
                else if (gig.IsHeadliner)
                {
                    TourUiTheme.CreatePill(
                        top,
                        "HEADLINER",
                        TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.18f),
                        TourUiTheme.Gold,
                        TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.38f),
                        8.5f, 6, 2, 5);
                }

                AddReadinessPill(top, readiness, gig.Slots.Count);
            }

            // Subtitle line 1: Venue + Song Count + Format
            var sub1 = TourUiTheme.CreateChild(item, "Sub1");
            var s1Hlg = sub1.gameObject.AddComponent<HorizontalLayoutGroup>();
            s1Hlg.spacing = 6f;
            s1Hlg.childControlWidth = true;
            s1Hlg.childControlHeight = true;
            s1Hlg.childForceExpandWidth = false;

            string subLeft = $"{gig.VenueName} {dot} {gig.Slots.Count} Songs {dot} {gig.BandFormat}";
            var s1Txt = TourUiTheme.CreateText(sub1, subLeft, 11f, TourUiTheme.TextSecondary, TMPro.FontWeight.Medium);
            s1Txt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            string ftPart = gig.ForgeTokenReward > 0 ? $" {dot} +{gig.ForgeTokenReward} FT" : string.Empty;
            Color rewColor = gig.IsWager ? TourUiTheme.Hex("#FCA5A5") : TourUiTheme.Emerald;
            string rewPrefix = gig.IsWager ? "WIN " : string.Empty;
            TourUiTheme.CreateText(
                sub1,
                $"{rewPrefix}+${gig.BonusCash:N0} {dot} +{gig.BonusFans:N0} Fans{ftPart}",
                10.5f,
                rewColor,
                TMPro.FontWeight.Bold,
                TMPro.TextAlignmentOptions.MidlineRight);

            // Subtitle line 2 (shown when modifiers are active or headliner/wager)
            if (gig.Modifiers.Count > 0 || gig.MinAverageStars > 0f || gig.MinAveragePercent > 0f)
            {
                TourUiTheme.CreateText(
                    item,
                    TourCatalog.FormatModifierSummary(gig),
                    10f,
                    gig.IsWager ? TourUiTheme.Hex("#FCA5A5") : TourUiTheme.Hex("#FDBA74"),
                    TMPro.FontWeight.SemiBold);
            }

            int capturedIdx = rowIndex;
            TourUiTheme.MakeInteractive(item, () =>
            {
                if (_selectedGigIndex != capturedIdx)
                {
                    _selectedGigIndex = capturedIdx;
                    _selectedGigId = gig.Id;
                    _isSongPickerOpen = false;
                    RefreshGigListFocus();
                    RebuildDetailPane();
                }
            });

            return new GigListRow
            {
                Gig = gig,
                Root = item,
                FocusRing = focusRing,
            };
        }

        private TourGigReadiness EvaluateCachedOrLiveReadiness(TourGigDefinition gig)
        {
            if (_rollCache.TryGetValue(gig.Id, out var cached))
            {
                int total = cached.Slots.Count;
                int playable = cached.Slots.Count(s => s.AssignedSong != null);
                int wrongInst = cached.Slots.Count(s => s.AssignedSong == null && s.InstalledButUnplayableForBand);
                int missing = cached.Slots.Count(s => s.AssignedSong == null && !s.InstalledButUnplayableForBand);
                return new TourGigReadiness
                {
                    TotalSlots = total,
                    RequiredSlots = total,
                    InstalledPlayable = playable,
                    InstalledWrongInstrument = wrongInst,
                    MissingRequired = missing,
                };
            }

            return TourSlotMatcher.EvaluateGigReadiness(gig, _playablePool, _fullPool);
        }

        private static void AddReadinessPill(Transform parent, TourGigReadiness readiness, int slotCount)
        {
            int total = Math.Max(slotCount, readiness.TotalSlots);
            if (readiness.IsFullyReady)
            {
                TourUiTheme.CreatePill(
                    parent,
                    $"READY {total}/{total}",
                    TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.15f),
                    TourUiTheme.Hex("#4ADE80"),
                    TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.32f),
                    8.5f, 6, 2, 5);
            }
            else if (readiness.MissingRequired > 0)
            {
                TourUiTheme.CreatePill(
                    parent,
                    $"{readiness.MissingRequired} MISSING",
                    TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.18f),
                    TourUiTheme.Hex("#FCA5A5"),
                    TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.38f),
                    8.5f, 6, 2, 5);
            }
            else
            {
                TourUiTheme.CreatePill(
                    parent,
                    $"SWITCH {readiness.InstalledPlayable}/{Math.Max(1, readiness.RequiredSlots)}",
                    TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.18f),
                    TourUiTheme.Hex("#FDBA74"),
                    TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.38f),
                    8.5f, 6, 2, 5);
            }
        }

        private void RefreshGigListFocus()
        {
            for (int i = 0; i < _gigRows.Count; i++)
            {
                bool selected = i == _selectedGigIndex;
                if (_gigRows[i].FocusRing != null)
                {
                    _gigRows[i].FocusRing.SetActive(selected);
                }
            }

            if (_selectedGigIndex >= 0 && _selectedGigIndex < _gigRows.Count)
            {
                TourUiTheme.ScrollIntoView(_gigListScroll, _gigRows[_selectedGigIndex].Root);
            }
        }

        private void RebuildDetailPane()
        {
            if (_detailHost == null)
            {
                return;
            }

            _detailHost.DestroyChildren();
            _pickerRows.Clear();
            _pickerScroll = null;

            var band = AccountContainer.GetActiveBand();
            var gig = CurrentGig;
            if (band == null || gig == null)
            {
                TourUiTheme.CreateText(_detailHost, "No gig selected.", 16f, TourUiTheme.TextSecondary, TMPro.FontWeight.Medium, TMPro.TextAlignmentOptions.Center);
                return;
            }

            if (_isSongPickerOpen)
            {
                BuildInlineSongPickerPane(_detailHost, gig);
                return;
            }

            string dot = TourUiTheme.MidDot();
            string star = TourUiTheme.StarGlyph();
            var roll = GetOrCreateRoll(gig);
            bool unlocked = band.CurrentEra >= gig.RequiredEra;
            bool cleared = AccountContainer.GetPassedGigIds(band.Id).Contains(gig.Id);

            // 1. Detail Hero Header
            var hero = TourUiTheme.CreatePanel(_detailHost, "DetailHero", TourUiTheme.Hex("#111D30", 0.96f), radius: 0);
            var heroVlg = hero.gameObject.AddComponent<VerticalLayoutGroup>();
            heroVlg.padding = new RectOffset(22, 22, 13, 12);
            heroVlg.spacing = 4f;
            heroVlg.childControlWidth = true;
            heroVlg.childControlHeight = true;
            heroVlg.childForceExpandWidth = true;
            heroVlg.childForceExpandHeight = false;

            var kickerRow = TourUiTheme.CreateChild(hero, "KickerRow");
            var krHlg = kickerRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            krHlg.spacing = 6f;
            krHlg.childAlignment = TextAnchor.MiddleLeft;
            krHlg.childControlWidth = true;
            krHlg.childControlHeight = true;
            krHlg.childForceExpandWidth = false;

            var (_, campBg, campTxt, campBorder) = TourUiTheme.GetCampaignTagStyle(gig.CampaignId, isWager: gig.IsWager);
            TourUiTheme.CreatePill(kickerRow, gig.CampaignName.ToUpperInvariant(), campBg, campTxt, campBorder, 9f, 7, 2, 4);

            if (gig.IsWager)
            {
                TourUiTheme.CreatePill(
                    kickerRow,
                    $"WAGER BUY-IN ${gig.WagerBuyIn:N0}",
                    TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.22f),
                    TourUiTheme.Hex("#FCA5A5"),
                    TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.45f),
                    9f, 7, 2, 5);
            }
            else if (gig.IsHeadliner)
            {
                TourUiTheme.CreatePill(
                    kickerRow,
                    $"HEADLINER {dot} {gig.BandFormat.ToUpperInvariant()}",
                    TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.18f),
                    TourUiTheme.Gold,
                    TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.38f),
                    9f, 7, 2, 5);
            }
            else
            {
                TourUiTheme.CreatePill(
                    kickerRow,
                    gig.BandFormat.ToUpperInvariant(),
                    new Color(1f, 1f, 1f, 0.06f),
                    TourUiTheme.Hex("#CBD5E1"),
                    TourUiTheme.BorderSubtle,
                    9f, 7, 2, 5);
            }

            TourUiTheme.CreatePill(
                kickerRow,
                $"ERA {gig.RequiredEra}",
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.14f),
                TourUiTheme.Cyan,
                TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.35f),
                9f, 7, 2, 9);

            if (cleared)
            {
                TourUiTheme.CreatePill(
                    kickerRow,
                    "CLEARED",
                    TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.18f),
                    TourUiTheme.Emerald,
                    TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.38f),
                    9f, 7, 2, 5);
            }

            var kSpacer = TourUiTheme.CreateChild(kickerRow, "Spacer");
            kSpacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var campaignGigs = TourSessionManager.TourCatalog.GetGigsForCampaign(gig.CampaignId);
            int posInCampaign = campaignGigs.FindIndex(g => g.Id == gig.Id) + 1;
            string gigIndexText = posInCampaign > 0 && campaignGigs.Count > 0
                ? $"GIG {posInCampaign} OF {campaignGigs.Count} {dot} {gig.Slots.Count} SONGS (~{gig.Slots.Count * 4} MIN)"
                : $"{gig.Slots.Count} SONGS (~{gig.Slots.Count * 4} MIN)";
            TourUiTheme.CreateText(kickerRow, gigIndexText, 10.5f, TourUiTheme.TextSecondary, TMPro.FontWeight.Bold, TMPro.TextAlignmentOptions.MidlineRight);

            TourUiTheme.CreateText(hero, gig.Name, 30f, TourUiTheme.TextPrimary, TMPro.FontWeight.Heavy, uppercase: true);
            TourUiTheme.CreateText(
                hero,
                $"Venue: <color=#E2E8F0><b>{gig.VenueName}</b></color> {dot} {gig.Description}",
                12f,
                TourUiTheme.TextSecondary,
                TMPro.FontWeight.Medium);

            AddHorizontalDivider(_detailHost);

            // 2. Modifiers & Clear Rewards Grid
            var metaGrid = TourUiTheme.CreatePanel(_detailHost, "MetaGrid", TourUiTheme.Hex("#0B101B", 0.50f), radius: 0);
            var mgHlg = metaGrid.gameObject.AddComponent<HorizontalLayoutGroup>();
            mgHlg.padding = new RectOffset(22, 22, 9, 9);
            mgHlg.spacing = 14f;
            mgHlg.childAlignment = TextAnchor.MiddleLeft;
            mgHlg.childControlWidth = true;
            mgHlg.childControlHeight = true;
            mgHlg.childForceExpandWidth = false;

            var modCol = TourUiTheme.CreateChild(metaGrid, "ModifiersCol");
            modCol.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1.35f;
            var modVlg = modCol.gameObject.AddComponent<VerticalLayoutGroup>();
            modVlg.spacing = 5f;
            modVlg.childControlWidth = true;
            modVlg.childControlHeight = true;
            modVlg.childForceExpandWidth = false;

            var modTitle = TourUiTheme.CreateText(modCol, "CONTRACT CONDITIONS & MODIFIERS", 9f, TourUiTheme.TextMuted, TMPro.FontWeight.Bold, uppercase: true);
            modTitle.characterSpacing = 2.5f;

            var modChips = TourUiTheme.CreateChild(modCol, "ModChips");
            var mcHlg = modChips.gameObject.AddComponent<HorizontalLayoutGroup>();
            mcHlg.spacing = 6f;
            mcHlg.childControlWidth = true;
            mcHlg.childControlHeight = true;
            mcHlg.childForceExpandWidth = false;

            PopulateModifierChips(modChips, gig, star, dot);

            var rewCol = TourUiTheme.CreateChild(metaGrid, "RewardsCol");
            rewCol.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var rewVlg = rewCol.gameObject.AddComponent<VerticalLayoutGroup>();
            rewVlg.spacing = 5f;
            rewVlg.childControlWidth = true;
            rewVlg.childControlHeight = true;
            rewVlg.childForceExpandWidth = true;

            var rewTitle = TourUiTheme.CreateText(rewCol, "CLEAR REWARDS (PER ACCOUNT)", 9f, TourUiTheme.TextMuted, TMPro.FontWeight.Bold, uppercase: true);
            rewTitle.characterSpacing = 2.5f;

            var rewBoxes = TourUiTheme.CreateChild(rewCol, "RewardBoxes");
            var rbHlg = rewBoxes.gameObject.AddComponent<HorizontalLayoutGroup>();
            rbHlg.spacing = 8f;
            rbHlg.childControlWidth = true;
            rbHlg.childControlHeight = true;
            rbHlg.childForceExpandWidth = true;

            BuildRewardBox(rewBoxes, $"+${gig.BonusCash:N0}", "BONUS CASH", TourUiTheme.Emerald);
            BuildRewardBox(rewBoxes, $"+{gig.BonusFans:N0}", "BAND FANS", TourUiTheme.Cyan);
            BuildRewardBox(
                rewBoxes,
                gig.ForgeTokenReward > 0 ? $"+{gig.ForgeTokenReward} FT" : "0 FT",
                "FORGE TOKEN",
                gig.ForgeTokenReward > 0 ? TourUiTheme.Gold : TourUiTheme.TextMuted);

            AddHorizontalDivider(_detailHost);

            // 3. Curated Setlist Section
            var setlistWrap = TourUiTheme.CreateChild(_detailHost, "SetlistWrap");
            var swLe = setlistWrap.gameObject.AddComponent<LayoutElement>();
            swLe.flexibleHeight = 1f;
            swLe.flexibleWidth = 1f;
            swLe.minHeight = 0f;

            var swVlg = setlistWrap.gameObject.AddComponent<VerticalLayoutGroup>();
            swVlg.padding = new RectOffset(22, 22, 10, 8);
            swVlg.spacing = 6f;
            swVlg.childControlWidth = true;
            swVlg.childControlHeight = true;
            swVlg.childForceExpandWidth = true;
            swVlg.childForceExpandHeight = false;

            int installedCount = roll.Slots.Count(s => s.AssignedSong != null && !s.IsSubstituted);
            int subbedCount = roll.Slots.Count(s => s.AssignedSong != null && s.IsSubstituted);
            int switchCount = roll.Slots.Count(s => s.AssignedSong == null && s.InstalledButUnplayableForBand);
            int missingCount = roll.Slots.Count(s => s.AssignedSong == null && !s.InstalledButUnplayableForBand);
            int unresolvedTotal = switchCount + missingCount;

            var slHead = TourUiTheme.CreateChild(setlistWrap, "SetlistHeader");
            var slHlg = slHead.gameObject.AddComponent<HorizontalLayoutGroup>();
            slHlg.childControlWidth = true;
            slHlg.childControlHeight = true;
            slHlg.childForceExpandWidth = false;

            string setHeading = gig.IsWager
                ? $"DYNAMIC CONTRACT SETLIST {dot} CLASSIC & LIBRARY TRACKS"
                : $"REQUIRED SETLIST {dot} {gig.CampaignName.ToUpperInvariant()}";
            var slTitle = TourUiTheme.CreateText(slHead, setHeading, 13.5f, TourUiTheme.TextSecondary, TMPro.FontWeight.Bold, uppercase: true);
            slTitle.characterSpacing = 2.5f;
            slTitle.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var legendParts = new List<string>();
            if (installedCount > 0) legendParts.Add($"<color=#22C55E>{installedCount} INSTALLED</color>");
            if (subbedCount > 0) legendParts.Add($"<color=#00D3FF>{subbedCount} SUBSTITUTED</color>");
            if (switchCount > 0) legendParts.Add($"<color=#FDBA74>{switchCount} SWITCH INST</color>");
            if (missingCount > 0) legendParts.Add($"<color=#FCA5A5>{missingCount} MISSING</color>");
            TourUiTheme.CreateText(slHead, string.Join($" {dot} ", legendParts), 10f, TourUiTheme.TextMuted, TMPro.FontWeight.Bold, TMPro.TextAlignmentOptions.MidlineRight);

            var slotsScroll = TourUiTheme.CreateVerticalScrollView(setlistWrap, "SetlistScroll", spacing: 5.5f);
            for (int i = 0; i < roll.Slots.Count; i++)
            {
                BuildSetlistSongRow(slotsScroll.content, gig, roll, roll.Slots[i], i, dot);
            }

            // Callout note banner when Era-locked or unresolved slots exist
            if (!unlocked)
            {
                long reqFans = GetRequiredFansForEra(gig.RequiredEra);
                BuildCalloutBanner(
                    setlistWrap,
                    $"<b>Era {gig.RequiredEra} Locked:</b> Reach <b>{reqFans:N0} Band Fans</b> (currently {band.TotalFans:N0}) to unlock this venue tier.",
                    "ERA LOCKED",
                    TourUiTheme.Amber);
            }
            else if (unresolvedTotal > 0)
            {
                BuildCalloutBanner(
                    setlistWrap,
                    $"<b>Readiness Check:</b> Adjust seated instruments or click <b>SWAP ALT</b> / <b>Auto-Sub Unplayable</b> to substitute any playable non-stock song.",
                    "NON-STOCK MATCHER",
                    TourUiTheme.Amber);
            }

            // 4. Primary Action Bar (62px pinned at bottom of Detail Pane)
            BuildPrimaryActionBar(_detailHost, band, gig, roll, unlocked, unresolvedTotal, dot);
        }

        private static void PopulateModifierChips(Transform parent, TourGigDefinition gig, string star, string dot)
        {
            bool any = false;
            if (gig.IsWager && gig.WagerBuyIn > 0)
            {
                TourUiTheme.CreatePill(
                    parent,
                    $"Buy-In ${gig.WagerBuyIn:N0} Upfront",
                    TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.16f),
                    TourUiTheme.Hex("#FCA5A5"),
                    TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.42f),
                    10.5f, 9, 4, 6);
                any = true;
            }

            foreach (var mod in gig.Modifiers)
            {
                any = true;
                switch (mod)
                {
                    case GigModifierKind.LabelScout:
                        string scout = gig.MinAverageStars > 0f
                            ? $"Label Scout {dot} {gig.MinAverageStars:0.0}{star} Avg"
                            : "Label Scout";
                        TourUiTheme.CreatePill(parent, scout, TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.12f), TourUiTheme.Hex("#FDE047"), TourUiTheme.WithAlpha(TourUiTheme.Gold, 0.36f), 10.5f, 9, 4, 6);
                        break;
                    case GigModifierKind.RowdyCrowd:
                        TourUiTheme.CreatePill(parent, $"Rowdy Crowd {dot} 1.5x Drain", TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.13f), TourUiTheme.Hex("#FDBA74"), TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.36f), 10.5f, 9, 4, 6);
                        break;
                    case GigModifierKind.NoSafetyNet:
                        TourUiTheme.CreatePill(parent, $"No Safety Net {dot} Fail ON", TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.15f), TourUiTheme.Hex("#FCA5A5"), TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.42f), 10.5f, 9, 4, 6);
                        break;
                    case GigModifierKind.AccuracyGate:
                        string acc = gig.MinAveragePercent > 0f
                            ? $"Accuracy Gate {dot} {Mathf.RoundToInt(gig.MinAveragePercent * 100f)}%"
                            : "Accuracy Gate";
                        TourUiTheme.CreatePill(parent, acc, TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.14f), TourUiTheme.Emerald, TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.36f), 10.5f, 9, 4, 6);
                        break;
                    case GigModifierKind.BlindBonus:
                        TourUiTheme.CreatePill(parent, $"Blind Audition {dot} +50%", TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.14f), TourUiTheme.Cyan, TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.36f), 10.5f, 9, 4, 6);
                        break;
                }
            }

            if (!any)
            {
                TourUiTheme.CreatePill(
                    parent,
                    $"Standard Tour Rules {dot} Complete Full Setlist",
                    new Color(1f, 1f, 1f, 0.05f),
                    TourUiTheme.TextLight,
                    TourUiTheme.BorderSubtle,
                    10.5f, 9, 4, 6,
                    TMPro.FontWeight.SemiBold);
            }
        }

        private static void BuildRewardBox(Transform parent, string value, string label, Color valueColor)
        {
            var box = TourUiTheme.CreatePanel(parent, $"RBox_{label}", TourUiTheme.Hex("#161E2E", 0.92f), radius: 8, borderColor: TourUiTheme.BorderSubtle);
            box.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var vlg = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 5, 5);
            vlg.spacing = 1f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            TourUiTheme.CreateText(box, value, 14f, valueColor, TMPro.FontWeight.Bold);
            TourUiTheme.CreateText(box, label, 8.5f, TourUiTheme.TextMuted, TMPro.FontWeight.Bold, uppercase: true);
        }

        private void BuildSetlistSongRow(
            RectTransform parent,
            TourGigDefinition gig,
            CachedGigRoll roll,
            RolledGigSlot slot,
            int slotIndex,
            string dot)
        {
            bool isInstalled = slot.AssignedSong != null && !slot.IsSubstituted;
            bool isSubstituted = slot.AssignedSong != null && slot.IsSubstituted;
            bool isSwitchInst = slot.AssignedSong == null && slot.InstalledButUnplayableForBand;
            bool isMissing = slot.AssignedSong == null && !slot.InstalledButUnplayableForBand;
            bool isChoice = slot.Rule.Kind == GigSlotKind.PlayerChoice;

            Color rowFill = isMissing
                ? TourUiTheme.Hex("#2D1418", 0.50f)
                : isSwitchInst
                    ? TourUiTheme.Hex("#2E1D0E", 0.46f)
                    : isChoice || isSubstituted
                        ? TourUiTheme.Hex("#122234", 0.62f)
                        : TourUiTheme.Hex("#0B101B", 0.76f);
            Color rowBorder = isMissing
                ? TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.38f)
                : isSwitchInst
                    ? TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.40f)
                    : isChoice || isSubstituted
                        ? TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.30f)
                        : TourUiTheme.BorderSubtle;

            var row = TourUiTheme.CreatePanel(parent, $"SongSlot_{slotIndex + 1}", rowFill, radius: 9, borderColor: rowBorder);
            var rowLe = row.gameObject.AddComponent<LayoutElement>();
            rowLe.preferredHeight = 48f;
            rowLe.minHeight = 46f;

            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 6, 6);
            hlg.spacing = 9f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            Color idxColor = isMissing ? TourUiTheme.Hex("#FCA5A5") : isSwitchInst ? TourUiTheme.Hex("#FDBA74") : isChoice ? TourUiTheme.Cyan : TourUiTheme.TextMuted;
            var idxTxt = TourUiTheme.CreateText(row, $"{slotIndex + 1:00}", 12f, idxColor, TMPro.FontWeight.Bold, TMPro.TextAlignmentOptions.Center);
            idxTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 24f;

            string sourceHint = slot.IsSubstituted
                ? (slot.AssignedSong?.Source ?? "CUSTOM")
                : (!string.IsNullOrWhiteSpace(slot.Rule.RequiredSourceHint) ? slot.Rule.RequiredSourceHint! : slot.AssignedSong?.Source ?? gig.CampaignId);
            var (srcTag, srcBg, srcTxt, srcBorder) = isChoice
                ? ("CHOICE", TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.18f), TourUiTheme.Cyan, TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.42f))
                : isSubstituted
                    ? ("SUB", TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.18f), TourUiTheme.Cyan, TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.42f))
                    : TourUiTheme.GetCampaignTagStyle(gig.CampaignId, sourceHint, isWager: false);

            var srcPill = TourUiTheme.CreatePill(row, srcTag, srcBg, srcTxt, srcBorder, 9.5f, 6, 3, 5);
            srcPill.gameObject.AddComponent<LayoutElement>().preferredWidth = 52f;

            // Song title + artist/genre subtitle
            var mainCol = TourUiTheme.CreateChild(row, "SongMain");
            mainCol.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var mcVlg = mainCol.gameObject.AddComponent<VerticalLayoutGroup>();
            mcVlg.spacing = 1f;
            mcVlg.childControlWidth = true;
            mcVlg.childControlHeight = true;

            string songTitle;
            string songSub;
            if (slot.AssignedSong != null)
            {
                songTitle = slot.AssignedSong.Name;
                string yearPart = slot.AssignedSong.Year > 0 ? $" {dot} {slot.AssignedSong.Year}" : string.Empty;
                string genrePart = !string.IsNullOrWhiteSpace(slot.AssignedSong.Genre) ? $" {dot} {slot.AssignedSong.Genre}" : string.Empty;
                string subNote = slot.IsSubstituted && !string.IsNullOrWhiteSpace(slot.Rule.RequiredTitle)
                    ? $" (Sub for {slot.Rule.RequiredTitle})"
                    : string.Empty;
                songSub = $"{slot.AssignedSong.Artist} {dot} {slot.Rule.Label}{yearPart}{genrePart}{subNote}";
            }
            else if (slot.Rule.Kind == GigSlotKind.RequiredSong)
            {
                songTitle = slot.Rule.RequiredTitle ?? "Required Track";
                string artist = slot.Rule.RequiredArtist ?? "Classic Artist";
                songSub = isSwitchInst
                    ? $"{artist} {dot} Installed in library, lacks active seated instrument ({gig.BandFormat})"
                    : $"{artist} {dot} {slot.Rule.Label} {dot} Needs {srcTag} Pack or Substitute";
            }
            else
            {
                songTitle = "No Matching Song";
                songSub = $"{slot.Rule.Label} {dot} Click SWAP ALT to pick any song";
            }

            TourUiTheme.CreateText(mainCol, songTitle, 13.5f, TourUiTheme.TextPrimary, TMPro.FontWeight.Bold);
            TourUiTheme.CreateText(mainCol, songSub, 10.5f, TourUiTheme.TextSecondary, TMPro.FontWeight.Regular);

            // Slot Role Indicator
            string roleText;
            Color roleColor;
            if (slot.AssignedSong != null && slot.AssignedSong.HasRealGuitar)
            {
                roleText = $"{TourUiTheme.BulletDot()} Real Guitar + Band";
                roleColor = TourUiTheme.Hex("#34D399");
            }
            else if (isChoice)
            {
                roleText = "Player's Choice";
                roleColor = TourUiTheme.Cyan;
            }
            else if (slot.Rule.Kind == GigSlotKind.BlindAudition)
            {
                roleText = "Blind Audition (+50%)";
                roleColor = TourUiTheme.Gold;
            }
            else if (isSwitchInst)
            {
                roleText = $"{gig.BandFormat} Chart";
                roleColor = TourUiTheme.Hex("#FDBA74");
            }
            else if (isMissing)
            {
                roleText = "Required Slot";
                roleColor = TourUiTheme.Hex("#FCA5A5");
            }
            else
            {
                roleText = $"{gig.BandFormat} Ready";
                roleColor = TourUiTheme.TextMuted;
            }

            var roleLbl = TourUiTheme.CreateText(row, roleText, 9.5f, roleColor, TMPro.FontWeight.Bold, TMPro.TextAlignmentOptions.MidlineRight, uppercase: true);
            roleLbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 132f;

            // Library Readiness Pill
            if (isInstalled)
            {
                TourUiTheme.CreatePill(row, "INSTALLED", TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.16f), TourUiTheme.Emerald, TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.34f), 9f, 8, 4, 10);
            }
            else if (isSubstituted)
            {
                TourUiTheme.CreatePill(row, "SUBSTITUTED", TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.16f), TourUiTheme.Cyan, TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.36f), 9f, 8, 4, 10);
            }
            else if (isSwitchInst)
            {
                TourUiTheme.CreatePill(row, "SWITCH INSTRUMENTS", TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.18f), TourUiTheme.Hex("#FDBA74"), TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.44f), 8.5f, 8, 4, 10);
            }
            else
            {
                TourUiTheme.CreatePill(row, "MISSING", TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.20f), TourUiTheme.Hex("#FCA5A5"), TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.44f), 9f, 8, 4, 10);
            }

            // Right Action Button on Row ("LOCKED", "SWAP", or "SWAP ALT")
            bool lockedRequired = slot.Rule.Kind == GigSlotKind.RequiredSong && isInstalled;
            int capturedSlot = slotIndex;
            if (lockedRequired)
            {
                var lockedPill = TourUiTheme.CreateActionButton(
                    row,
                    "SWAP ALT",
                    new Color(1f, 1f, 1f, 0.04f),
                    TourUiTheme.TextMuted,
                    TourUiTheme.BorderSubtle,
                    height: 28f,
                    fontSize: 10.5f,
                    onClick: () => OpenSongPickerForSlot(capturedSlot),
                    padX: 10,
                    radius: 6,
                    uppercase: true,
                    weight: TMPro.FontWeight.Bold);
                lockedPill.GetComponent<LayoutElement>().preferredWidth = 84f;
            }
            else
            {
                Color btnBg = isMissing
                    ? TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.22f)
                    : isSwitchInst
                        ? TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.20f)
                        : TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.16f);
                Color btnBorder = isMissing
                    ? TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.50f)
                    : isSwitchInst
                        ? TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.50f)
                        : TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.45f);
                Color btnText = isMissing
                    ? TourUiTheme.Hex("#FECACA")
                    : isSwitchInst
                        ? TourUiTheme.Hex("#FED7AA")
                        : TourUiTheme.Cyan;
                string btnLabel = isChoice ? "SWAP" : "SWAP ALT";

                var swapBtn = TourUiTheme.CreateActionButton(
                    row,
                    btnLabel,
                    btnBg,
                    btnText,
                    btnBorder,
                    height: 28f,
                    fontSize: 11f,
                    onClick: () => OpenSongPickerForSlot(capturedSlot),
                    padX: 10,
                    radius: 6,
                    uppercase: true,
                    weight: TMPro.FontWeight.Heavy);
                swapBtn.GetComponent<LayoutElement>().preferredWidth = 84f;
            }
        }

        private static void BuildCalloutBanner(Transform parent, string message, string rightTag, Color accent)
        {
            var banner = TourUiTheme.CreatePanel(
                parent,
                "CalloutBanner",
                TourUiTheme.WithAlpha(accent, 0.09f),
                radius: 8,
                borderColor: TourUiTheme.WithAlpha(accent, 0.28f));

            var hlg = banner.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 12, 6, 6);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            var msg = TourUiTheme.CreateText(banner, message, 11f, TourUiTheme.Hex("#FED7AA"), TMPro.FontWeight.Medium);
            msg.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var tag = TourUiTheme.CreateText(banner, rightTag, 9.5f, TourUiTheme.Cyan, TMPro.FontWeight.Bold, TMPro.TextAlignmentOptions.MidlineRight, uppercase: true);
            tag.characterSpacing = 2f;
        }

        private void BuildPrimaryActionBar(
            RectTransform parent,
            BandRecord band,
            TourGigDefinition gig,
            CachedGigRoll roll,
            bool unlocked,
            int unresolvedTotal,
            string dot)
        {
            AddHorizontalDivider(parent);

            var bar = TourUiTheme.CreatePanel(parent, "ActionBar", TourUiTheme.Hex("#070B14", 0.88f), radius: 0);
            var barLe = bar.gameObject.AddComponent<LayoutElement>();
            barLe.preferredHeight = 62f;
            barLe.minHeight = 62f;

            var hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(22, 22, 9, 9);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            bool hasDynamicSlots = roll.Slots.Any(s =>
                s.Rule.Kind == GigSlotKind.DynamicRule || s.Rule.Kind == GigSlotKind.BlindAudition);

            if (unresolvedTotal > 0)
            {
                TourUiTheme.CreateActionButton(
                    bar,
                    $"Auto-Sub Unplayable ({unresolvedTotal})",
                    TourUiTheme.BgSurface,
                    TourUiTheme.Hex("#FED7AA"),
                    TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.45f),
                    height: 42f,
                    fontSize: 12f,
                    onClick: AutoSubstituteUnresolvedForCurrentGig,
                    padX: 14,
                    radius: 9,
                    weight: TMPro.FontWeight.Bold);
            }
            else if (hasDynamicSlots)
            {
                TourUiTheme.CreateActionButton(
                    bar,
                    roll.RerollUsed ? "Reroll Used" : "Reroll Dynamic (1 Left)",
                    TourUiTheme.BgSurface,
                    roll.RerollUsed ? TourUiTheme.TextMuted : TourUiTheme.Gold,
                    TourUiTheme.BorderStrong,
                    height: 42f,
                    fontSize: 12f,
                    onClick: RerollDynamicSlotsForCurrentGig,
                    padX: 14,
                    radius: 9,
                    weight: TMPro.FontWeight.SemiBold);
            }

            TourUiTheme.CreateActionButton(
                bar,
                unresolvedTotal > 0 ? "Pick Substitute Song" : "Swap Alt Song",
                TourUiTheme.BgSurface,
                TourUiTheme.TextPrimary,
                TourUiTheme.BorderStrong,
                height: 42f,
                fontSize: 12f,
                onClick: OpenSongPickerForBestSlot,
                padX: 14,
                radius: 9,
                weight: TMPro.FontWeight.SemiBold);

            var spacer = TourUiTheme.CreateChild(bar, "Spacer");
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            string ctaLabel;
            Color ctaBg;
            Color ctaText;
            Color? ctaBorder = null;

            if (!unlocked)
            {
                ctaLabel = $"LOCKED {dot} ERA {gig.RequiredEra} ({FormatShortNumber(GetRequiredFansForEra(gig.RequiredEra))} FANS)";
                ctaBg = TourUiTheme.BgSurface;
                ctaText = TourUiTheme.TextMuted;
                ctaBorder = TourUiTheme.BorderSubtle;
            }
            else if (unresolvedTotal > 0)
            {
                ctaLabel = $"SUBSTITUTE {unresolvedTotal} SONG{(unresolvedTotal == 1 ? "" : "S")} TO START";
                ctaBg = TourUiTheme.WithAlpha(TourUiTheme.Amber, 0.90f);
                ctaText = TourUiTheme.CyanDarkText;
            }
            else if (gig.IsWager && gig.WagerBuyIn > 0)
            {
                ctaLabel = $"PAY ${gig.WagerBuyIn:N0} & START WAGER {dot} {roll.Slots.Count} SONGS";
                ctaBg = TourUiTheme.Cyan;
                ctaText = TourUiTheme.CyanDarkText;
            }
            else
            {
                ctaLabel = $"START GIG {dot} {roll.Slots.Count} SONGS";
                ctaBg = TourUiTheme.Cyan;
                ctaText = TourUiTheme.CyanDarkText;
            }

            var startBtn = TourUiTheme.CreateActionButton(
                bar,
                ctaLabel,
                ctaBg,
                ctaText,
                ctaBorder,
                height: 44f,
                fontSize: 18f,
                onClick: TryStartCurrentGig,
                padX: 24,
                radius: 10,
                uppercase: true,
                weight: TMPro.FontWeight.Heavy);
            startBtn.GetComponent<LayoutElement>().minWidth = 310f;
        }

        private void BuildInlineSongPickerPane(RectTransform parent, TourGigDefinition gig)
        {
            string dot = TourUiTheme.MidDot();
            var roll = GetOrCreateRoll(gig);
            _pickerSlotIndex = Mathf.Clamp(_pickerSlotIndex, 0, Math.Max(0, roll.Slots.Count - 1));
            var targetSlot = roll.Slots[_pickerSlotIndex];

            // Header
            var header = TourUiTheme.CreatePanel(parent, "PickerHeader", TourUiTheme.Hex("#111D30", 0.96f), radius: 0);
            var hVlg = header.gameObject.AddComponent<VerticalLayoutGroup>();
            hVlg.padding = new RectOffset(22, 22, 13, 12);
            hVlg.spacing = 7f;
            hVlg.childControlWidth = true;
            hVlg.childControlHeight = true;
            hVlg.childForceExpandWidth = true;

            var topRow = TourUiTheme.CreateChild(header, "TopRow");
            var trHlg = topRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            trHlg.spacing = 10f;
            trHlg.childAlignment = TextAnchor.MiddleLeft;
            trHlg.childControlWidth = true;
            trHlg.childControlHeight = true;
            trHlg.childForceExpandWidth = false;

            string modeTitle = targetSlot.Rule.Kind == GigSlotKind.PlayerChoice
                ? $"PICK PLAYER'S CHOICE SONG {dot} SLOT {_pickerSlotIndex + 1:00}"
                : $"SUBSTITUTE LOCAL SONG {dot} SLOT {_pickerSlotIndex + 1:00}";
            var heading = TourUiTheme.CreateText(topRow, modeTitle, 23f, TourUiTheme.TextPrimary, TMPro.FontWeight.Heavy, uppercase: true);
            heading.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            TourUiTheme.CreateActionButton(
                topRow,
                $"{TourUiTheme.ArrowLeft()} Back to Setlist",
                TourUiTheme.BgSurface,
                TourUiTheme.TextLight,
                TourUiTheme.BorderStrong,
                height: 34f,
                fontSize: 12f,
                onClick: () =>
                {
                    _isSongPickerOpen = false;
                    RebuildDetailPane();
                },
                padX: 12,
                radius: 8);

            // Slot switcher chips (Left/Right or click)
            var slotTabs = TourUiTheme.CreateChild(header, "SlotTabs");
            var stHlg = slotTabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            stHlg.spacing = 6f;
            stHlg.childAlignment = TextAnchor.MiddleLeft;
            stHlg.childControlWidth = true;
            stHlg.childControlHeight = true;
            stHlg.childForceExpandWidth = false;

            for (int i = 0; i < roll.Slots.Count; i++)
            {
                bool activeSlot = i == _pickerSlotIndex;
                var s = roll.Slots[i];
                bool unresolved = s.AssignedSong == null;
                Color chipBg = activeSlot
                    ? TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.20f)
                    : unresolved
                        ? TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.14f)
                        : new Color(1f, 1f, 1f, 0.05f);
                Color chipBorder = activeSlot
                    ? TourUiTheme.Cyan
                    : unresolved
                        ? TourUiTheme.WithAlpha(TourUiTheme.Crimson, 0.40f)
                        : TourUiTheme.BorderSubtle;
                Color chipTxt = activeSlot ? Color.white : unresolved ? TourUiTheme.Hex("#FCA5A5") : TourUiTheme.TextSecondary;

                string slotCap = $"Slot {i + 1:00}" + (unresolved ? " (!)" : "");
                int captured = i;
                var chip = TourUiTheme.CreateActionButton(
                    slotTabs,
                    slotCap,
                    chipBg,
                    chipTxt,
                    chipBorder,
                    height: 28f,
                    fontSize: 11f,
                    onClick: () =>
                    {
                        _pickerSlotIndex = captured;
                        _pickerSongIndex = 0;
                        RebuildDetailPane();
                    },
                    padX: 10,
                    radius: 12);
                _ = chip;
            }

            AddHorizontalDivider(parent);

            // Candidate list (playable non-stock songs excluding hashes already assigned to other slots)
            var usedElsewhere = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < roll.Slots.Count; i++)
            {
                if (i != _pickerSlotIndex && roll.Slots[i].AssignedSong != null)
                {
                    usedElsewhere.Add(roll.Slots[i].AssignedSong!.SongHash);
                }
            }

            var candidates = TourSessionManager.BuildSongCandidates(out _pickerSongsByHash)
                .Where(c => !usedElsewhere.Contains(c.SongHash))
                .OrderByDescending(c => c.HasRealGuitar)
                .ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(160)
                .ToList();

            var listBody = TourUiTheme.CreateChild(parent, "PickerBody");
            var lbLe = listBody.gameObject.AddComponent<LayoutElement>();
            lbLe.flexibleHeight = 1f;
            lbLe.flexibleWidth = 1f;
            lbLe.minHeight = 0f;

            var lbVlg = listBody.gameObject.AddComponent<VerticalLayoutGroup>();
            lbVlg.padding = new RectOffset(22, 22, 10, 10);
            lbVlg.spacing = 6f;
            lbVlg.childControlWidth = true;
            lbVlg.childControlHeight = true;
            lbVlg.childForceExpandWidth = true;
            lbVlg.childForceExpandHeight = false;

            TourUiTheme.CreateText(
                listBody,
                $"SHOWING {candidates.Count} PLAYABLE NON-STOCK SONGS FOR SEATED INSTRUMENTS (UP/DOWN TO BROWSE, GREEN TO ASSIGN, LEFT/RIGHT TO SWITCH SLOT)",
                9.5f,
                TourUiTheme.TextMuted,
                TMPro.FontWeight.Bold);

            _pickerScroll = TourUiTheme.CreateVerticalScrollView(listBody, "PickerScroll", spacing: 5f);

            if (candidates.Count == 0)
            {
                TourUiTheme.CreateText(_pickerScroll.content, "No playable songs found for your seated instruments.", 14f, TourUiTheme.TextSecondary, TMPro.FontWeight.Medium);
                return;
            }

            _pickerSongIndex = Mathf.Clamp(_pickerSongIndex, 0, candidates.Count - 1);

            for (int i = 0; i < candidates.Count; i++)
            {
                var cand = candidates[i];
                bool isCurrentAssigned = targetSlot.AssignedSong != null &&
                    string.Equals(targetSlot.AssignedSong.SongHash, cand.SongHash, StringComparison.OrdinalIgnoreCase);

                var row = TourUiTheme.CreatePanel(
                    _pickerScroll.content,
                    $"Pick_{i}",
                    isCurrentAssigned ? TourUiTheme.Hex("#132820", 0.80f) : TourUiTheme.Hex("#0B101B", 0.78f),
                    radius: 8,
                    borderColor: isCurrentAssigned ? TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.40f) : TourUiTheme.BorderSubtle,
                    raycastTarget: true);
                var rowLe = row.gameObject.AddComponent<LayoutElement>();
                rowLe.preferredHeight = 42f;
                rowLe.minHeight = 42f;

                var focusRing = TourUiTheme.AddFocusRing(row, radius: 8);

                var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(12, 12, 5, 5);
                hlg.spacing = 10f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;

                if (cand.HasRealGuitar)
                {
                    TourUiTheme.CreatePill(row, "RG", TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.18f), TourUiTheme.Emerald, TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.38f), 9f, 6, 2, 4);
                }

                string src = string.IsNullOrWhiteSpace(cand.Source) ? "CUSTOM" : cand.Source.ToUpperInvariant();
                if (src.Length > 7) src = src[..7];
                TourUiTheme.CreatePill(row, src, new Color(1f, 1f, 1f, 0.06f), TourUiTheme.TextSecondary, TourUiTheme.BorderSubtle, 8.5f, 6, 2, 4);

                var titleLbl = TourUiTheme.CreateText(row, $"{cand.Name}  <color=#94A3B8>— {cand.Artist}</color>", 13.5f, TourUiTheme.TextPrimary, TMPro.FontWeight.Bold);
                titleLbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

                string meta = cand.Year > 0 ? $"{cand.Year}" : string.Empty;
                if (!string.IsNullOrWhiteSpace(meta))
                {
                    TourUiTheme.CreateText(row, meta, 11f, TourUiTheme.TextMuted, TMPro.FontWeight.SemiBold);
                }

                TourUiTheme.CreatePill(
                    row,
                    isCurrentAssigned ? "CURRENT" : "ASSIGN",
                    isCurrentAssigned ? TourUiTheme.WithAlpha(TourUiTheme.Emerald, 0.20f) : TourUiTheme.WithAlpha(TourUiTheme.Cyan, 0.16f),
                    isCurrentAssigned ? TourUiTheme.Emerald : TourUiTheme.Cyan,
                    null,
                    9f, 8, 3, 5);

                int capturedIdx = i;
                TourUiTheme.MakeInteractive(
                    row,
                    onClick: () =>
                    {
                        _pickerSongIndex = capturedIdx;
                        ConfirmPickerSongSelection();
                    },
                    onHover: () =>
                    {
                        if (_pickerSongIndex != capturedIdx)
                        {
                            _pickerSongIndex = capturedIdx;
                            RefreshPickerFocus();
                        }
                    });

                _pickerRows.Add(new PickerRow
                {
                    Candidate = cand,
                    Root = row,
                    FocusRing = focusRing,
                });
            }

            RefreshPickerFocus();
        }

        private void RefreshPickerFocus()
        {
            for (int i = 0; i < _pickerRows.Count; i++)
            {
                bool selected = i == _pickerSongIndex;
                if (_pickerRows[i].FocusRing != null)
                {
                    _pickerRows[i].FocusRing.SetActive(selected);
                }
            }

            if (_pickerSongIndex >= 0 && _pickerSongIndex < _pickerRows.Count)
            {
                TourUiTheme.ScrollIntoView(_pickerScroll, _pickerRows[_pickerSongIndex].Root);
            }
        }

        private static void AddHorizontalDivider(Transform parent)
        {
            var div = TourUiTheme.CreateChild(parent, "Divider");
            var le = div.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 1f;
            le.minHeight = 1f;
            var img = div.gameObject.AddComponent<Image>();
            img.color = TourUiTheme.BorderSubtle;
            img.raycastTarget = false;
        }

        private static string ShortenCampaignChipName(string fullName)
        {
            if (fullName.StartsWith("Rock Band 1", StringComparison.OrdinalIgnoreCase))
                return "Rock Band 1 — World Tour";
            if (fullName.StartsWith("Rock Band 2", StringComparison.OrdinalIgnoreCase))
                return "Rock Band 2 — Tour Challenge";
            if (fullName.StartsWith("Rock Band 3", StringComparison.OrdinalIgnoreCase))
                return "Rock Band 3 — Road Challenges";
            if (fullName.StartsWith("Guitar Hero III", StringComparison.OrdinalIgnoreCase))
                return "Guitar Hero III — Legends";
            if (fullName.Contains("Wager", StringComparison.OrdinalIgnoreCase))
                return "Promoter Wager Circuit";
            return fullName;
        }

        private static long GetRequiredFansForEra(int era) => era switch
        {
            2 => 500L,
            3 => 2_500L,
            4 => 10_000L,
            _ => 0L,
        };

        private static string FormatShortNumber(long val)
        {
            if (val >= 10_000 && val % 1000 == 0) return $"{val / 1000}K";
            if (val >= 1_000) return $"{val / 1000.0:0.#}K";
            return val.ToString("N0");
        }
    }
}
