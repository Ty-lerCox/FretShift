#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using YARG.Accounts;
using YARG.Core.Song;
using YARG.Helpers.Extensions;
using YARG.Menu;
using YARG.Menu.Persistent;
using YARG.Playlists;
using YARG.UI.Material10Ft;

namespace YARG.Tour.UI
{
    /// <summary>
    /// 10-Foot Guitar Material Screen 03B ("Band Tour Hub — Option A Calm 5-Campaign Hub"):
    /// Composed from Material10Ft reusable components — quiet 64px header, [BLUE] 5-campaign pivot rail,
    /// quiet 1D gig spine (zero duplicate payouts), calm 4-beat right stage with exception-only setlist
    /// highlighting, unified [YELLOW] Swap Songs + [GREEN] Start Gig actions, and inline 10-Foot song picker.
    /// </summary>
    public sealed class TourHubMenu : MaterialScreenBase
    {
        private sealed class CachedGigRoll
        {
            public List<RolledGigSlot> Slots = new();
            public Dictionary<string, SongEntry> SongsByHash = new(StringComparer.OrdinalIgnoreCase);
            public bool RerollUsed;
        }

        private static string? _pendingFocusGigId;
        private static string? _pendingCampaignFilter;

        public static void FocusGigOnNextOpen(string? gigId, string? campaignFilter = null)
        {
            _pendingFocusGigId = gigId;
            _pendingCampaignFilter = campaignFilter;
        }

        private readonly Dictionary<string, CachedGigRoll> _rollCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _filterIds = new();
        private readonly List<TourGigDefinition> _visibleGigs = new();
        private List<TourSongCandidate> _playablePool = new();
        private List<TourSongCandidate> _fullPool = new();
        private Dictionary<string, SongEntry> _playableByHash = new(StringComparer.OrdinalIgnoreCase);
        private List<TourSongCandidate> _pickerCandidates = new();
        private Dictionary<string, SongEntry> _pickerSongsByHash = new(StringComparer.OrdinalIgnoreCase);

        // Mounted Material10Ft Shell & Components
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private PivotPillRail _campaignRail = null!;
        private SplitStageLayout _split = null!;
        private StrumSpineList _gigSpine = null!;

        // Right Stage: Gig Detail View (Calm 4-Beat Hierarchy)
        private RectTransform _gigDetailHost = null!;
        private TextMeshProUGUI _detailKicker = null!;
        private TextMeshProUGUI _detailTitle = null!;
        private TextMeshProUGUI _detailVenueDesc = null!;
        private TextMeshProUGUI _rewardsTxt = null!;
        private RectTransform _stakesHost = null!;
        private ExceptionSetlistView _setlistView = null!;
        private FretActionButton _swapBtn = null!;
        private FretActionButton _startBtn = null!;

        // Right Stage: Inline Song Substitute / Player's Choice Picker
        private RectTransform _pickerHost = null!;
        private TextMeshProUGUI _pickerTitle = null!;
        private PivotPillRail _pickerSlotRail = null!;
        private TextMeshProUGUI _pickerMetaTxt = null!;
        private StrumSpineList _pickerSpine = null!;
        private FretActionButton _pickerAutoSubBtn = null!;
        private FretActionButton _pickerAssignBtn = null!;

        // State
        private string _activeFilterId = "all";
        private string? _selectedGigId;
        private bool _isSongPickerOpen;
        private int _pickerSlotIndex;

        private TourGigDefinition? CurrentGig
        {
            get
            {
                int idx = _gigSpine != null ? _gigSpine.FocusedIndex : 0;
                return idx >= 0 && idx < _visibleGigs.Count ? _visibleGigs[idx] : null;
            }
        }

        protected override void OnScreenOpened()
        {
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

            RefreshLibraryPools();
            YARG.Online.OnlineSessionManager.SetLocalActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity.InTourHub);
            YARG.Online.OnlineSessionManager.SessionStateChanged += OnOnlineSessionStateChanged;
        }

        protected override void OnScreenClosed()
        {
            YARG.Online.OnlineSessionManager.SessionStateChanged -= OnOnlineSessionStateChanged;
        }

        private void OnOnlineSessionStateChanged() => MarkDirty();

        private static BandRecord? ResolveDisplayBand(out HashSet<string> passedIds, out bool isRemoteReadOnly)
        {
            if (YARG.Online.OnlineSessionManager.IsClient && YARG.Online.OnlineSessionManager.ActiveBandSnapshot != null)
            {
                var snap = YARG.Online.OnlineSessionManager.ActiveBandSnapshot;
                isRemoteReadOnly = true;
                passedIds = new HashSet<string>(snap.PassedGigIds, StringComparer.OrdinalIgnoreCase);
                return new BandRecord
                {
                    Id = snap.BandId,
                    BandName = $"{snap.BandName} (HOST BAND)",
                    CurrentEra = snap.CurrentEra,
                    TransportTier = snap.TransportTier,
                    TotalFans = snap.TotalFans,
                    ArenaXp = snap.ArenaXp,
                    SessionProXp = snap.SessionProXp,
                    TotalSongsPlayed = snap.TotalSongsPlayed,
                    TotalGigsCompleted = snap.TotalGigsCompleted,
                    ActiveTourId = snap.ActiveTourId,
                    ActiveTourName = snap.ActiveTourName,
                    ActiveTourSnapshotJson = YARG.Online.OnlineSessionManager.Client?.ActiveDynamicTourJson ?? string.Empty,
                };
            }

            isRemoteReadOnly = false;
            var localBand = CouchSessionService.GetActiveBand();
            passedIds = localBand != null ? AccountContainer.GetPassedGigIds(localBand.Id) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return localBand;
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        internal void CaptureSelectFilter(string filterId)
        {
            _activeFilterId = filterId;
            _selectedGigId = null;
            _isSongPickerOpen = false;
            RefreshScreen();
        }

        internal void CaptureOpenSongPicker()
        {
            OpenSongPickerForBestSlot();
        }
#endif

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 64f,
                SubBarHeight = 46f,
                ShowSubBar = true,
                FooterHeight = 52f,
                HorizontalPadding = 36f,
                CyanGlowAlpha = 0.10f,
                GoldGlowAlpha = 0f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 36);
            _header.Mount(_shell.TopBarSlot);

            _campaignRail = new PivotPillRail(padX: 36);
            _campaignRail.Mount(_shell.SubBarSlot);
            _campaignRail.TabSelected += OnCampaignTabSelected;

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 456f,
                Gap = 28f,
                Padding = new RectOffset(36, 36, 12, 18),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(32, 32, 26, 26),
                StageSpacing = 16f,
                StageRadius = 22,
            });
            _split.Mount(_shell.BodySlot);

            _gigSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 96f,
                Spacing = 10f,
                TitleFontSize = 21.5f,
                SubtitleFontSize = 14f,
                RowRadius = 14,
                RowPadX = 20,
                UnfocusedAlpha = 0.68f,
            });
            _gigSpine.Mount(_split.LeftSlot);
            _gigSpine.SelectionChanged += OnGigSelectionChanged;
            _gigSpine.ItemConfirmed += _ =>
            {
                if (_isSongPickerOpen)
                {
                    _isSongPickerOpen = false;
                    BindRightStage();
                    BindFooter();
                }
                else
                {
                    TryStartCurrentGig();
                }
            };

            MountGigDetailStage(_split.StageCard!.Root);
            MountInlineSongPicker(_split.StageCard!.Root);
        }

        private void MountGigDetailStage(RectTransform stageRoot)
        {
            _gigDetailHost = MaterialLayout.CreateChild(stageRoot, "GigDetailHost");
            MaterialLayout.SetLayout(_gigDetailHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_gigDetailHost, spacing: 16f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Beat 1: Identity
            var idBlock = MaterialLayout.CreateChild(_gigDetailHost, "Beat1_Identity");
            MaterialLayout.SetLayout(idBlock, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(idBlock, spacing: 5f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _detailKicker = MaterialLayout.CreateText(idBlock, string.Empty, 13.5f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _detailKicker.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_detailKicker, height: 20f, flexW: 1f, flexH: 0f);

            _detailTitle = MaterialLayout.CreateText(idBlock, string.Empty, 42f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            _detailTitle.characterSpacing = 0.8f;
            MaterialLayout.SetLayout(_detailTitle, height: MaterialLayout.SafeLineHeight(42f), flexW: 1f, flexH: 0f);

            _detailVenueDesc = MaterialLayout.CreateText(idBlock, string.Empty, 15.5f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(_detailVenueDesc, height: 22f, flexW: 1f, flexH: 0f);

            // Beat 2: Quiet Typographic Rewards & Stakes Strip (Zero Pills!)
            var metaStrip = MaterialLayout.CreatePanel(_gigDetailHost, "Beat2_MetaStrip", MaterialTokens.Hex("#090E1A", 0.72f), radius: 14);
            MaterialLayout.SetLayout(metaStrip, height: 50f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(metaStrip, spacing: 16f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);

            _rewardsTxt = MaterialLayout.CreateText(metaStrip, string.Empty, 17f, MaterialTokens.Emerald, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_rewardsTxt, height: 24f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(metaStrip, flexW: true);

            _stakesHost = MaterialLayout.CreateChild(metaStrip, "StakesHost");
            MaterialLayout.SetLayout(_stakesHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_stakesHost, spacing: 16f, align: TextAnchor.MiddleRight);

            // Beat 3: Calm Exception-Only Setlist
            _setlistView = new ExceptionSetlistView();
            _setlistView.Mount(_gigDetailHost);
            _setlistView.SlotClicked += OpenSongPickerForSlot;

            // Beat 4: Clean 2-Button Action Row
            var actionRow = MaterialLayout.CreateChild(_gigDetailHost, "Beat4_ActionRow");
            MaterialLayout.SetLayout(actionRow, height: 56f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(actionRow, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _swapBtn = new FretActionButton(height: 56f, fontSize: 22f, padX: 22, expandWidth: false);
            _swapBtn.Mount(actionRow);

            _startBtn = new FretActionButton(height: 56f, fontSize: 26f, padX: 26, expandWidth: true);
            _startBtn.Mount(actionRow);
        }

        private void MountInlineSongPicker(RectTransform stageRoot)
        {
            _pickerHost = MaterialLayout.CreateChild(stageRoot, "InlineSongPickerHost");
            MaterialLayout.SetLayout(_pickerHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_pickerHost, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _pickerHost.gameObject.SetActive(false);

            var top = MaterialLayout.CreateChild(_pickerHost, "PickerTop");
            MaterialLayout.SetLayout(top, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 12f, align: TextAnchor.MiddleLeft);

            _pickerTitle = MaterialLayout.CreateText(top, "SWAP SETLIST SONG", 30f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_pickerTitle, height: MaterialLayout.SafeLineHeight(30f), flexW: 1f, flexH: 0f);

            var backBtn = new FretActionButton(height: 38f, fontSize: 15f, padX: 16);
            backBtn.Mount(top);
            backBtn.Bind(new FretActionButtonProps("BACK TO GIG", FretButtonVariant.SecondaryTonal, MaterialTokens.Crimson, () =>
            {
                _isSongPickerOpen = false;
                BindRightStage();
                BindFooter();
            }));

            var slotRailWrap = MaterialLayout.CreateChild(_pickerHost, "SlotRailWrap");
            MaterialLayout.SetLayout(slotRailWrap, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(slotRailWrap, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
            _pickerSlotRail = new PivotPillRail(padX: 0);
            _pickerSlotRail.Mount(slotRailWrap);
            _pickerSlotRail.TabSelected += id =>
            {
                if (int.TryParse(id, out int slotIdx))
                {
                    _pickerSlotIndex = slotIdx;
                    BindSongPicker();
                }
            };

            _pickerMetaTxt = MaterialLayout.CreateText(_pickerHost, string.Empty, MaterialTokens.TypeFloor, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true);
            _pickerMetaTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_pickerMetaTxt, height: 18f, flexW: 1f, flexH: 0f);

            _pickerSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 62f,
                Spacing = 8f,
                TitleFontSize = 18.5f,
                SubtitleFontSize = 13.5f,
                RowRadius = 11,
                RowPadX = 16,
                UnfocusedAlpha = 0.78f,
            });
            _pickerSpine.Mount(_pickerHost);
            _pickerSpine.ItemConfirmed += _ => ConfirmPickerSongSelection();

            var pickerActions = MaterialLayout.CreateChild(_pickerHost, "PickerActions");
            MaterialLayout.SetLayout(pickerActions, height: 52f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(pickerActions, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: true);

            _pickerAutoSubBtn = new FretActionButton(height: 52f, fontSize: 19f, padX: 20);
            _pickerAutoSubBtn.Mount(pickerActions);

            _pickerAssignBtn = new FretActionButton(height: 52f, fontSize: 23f, padX: 24, expandWidth: true);
            _pickerAssignBtn.Mount(pickerActions);
        }

        protected override void RefreshScreen()
        {
            RefreshLibraryPools();
            var band = ResolveDisplayBand(out var passedIds, out _);
            if (band == null)
            {
                OpenBandSelect();
                return;
            }

            var account = CouchSessionService.GetActiveAccount();
            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            string dot = MaterialTokens.MidDot();

            // 1. Quiet 64px Header
            string fansInline = era.IsMaxEra
                ? $"<color=#FFFFFF><b>{band.TotalFans:N0}</b></color> Fans (Max)"
                : $"<color=#FFFFFF><b>{band.TotalFans:N0} / {era.NextEraMinFans:N0}</b></color> Fans";

            _header.Bind(new TopHeaderProps
            {
                Title = band.BandName,
                TitleFontSize = 36f,
                LeftChipText = $"ERA {era.EraNumber} {dot} {era.TransportName.ToUpperInvariant()}",
                LeftChipBgColor = MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.12f),
                LeftChipTextColor = MaterialTokens.Cyan,
                LeftInlineRichText = fansInline,
                RightStats = new[]
                {
                    new HeaderStatItem("ONLINE",
                        YARG.Online.OnlineSessionManager.IsOnline ? $"{YARG.Online.OnlineSessionManager.ConnectedPeerCount}P" : "HOST/JOIN",
                        MaterialTokens.Cyan,
                        () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby)),
                    new HeaderStatItem("WALLET", $"${account?.CurrencyBalance ?? 0L:N0}", MaterialTokens.Emerald, OpenAccountHub),
                    new HeaderStatItem("FORGE", $"{account?.ForgeTokens ?? 0} FT", MaterialTokens.Gold, OpenGearShop),
                },
            });

            // 2. [BLUE] Campaign Pivot Rail
            BindCampaignPivotRail(band, passedIds);

            // 3. Left 1D Quiet Gig Spine
            BindGigSpine(band, passedIds, dot);

            // 4. Right Stage (Gig Detail OR Inline Song Picker) + Footer
            BindRightStage();
            BindFooter();
        }

        private static TourDefinition? ResolveDynamicTourIfAny(BandRecord? band)
        {
            if (YARG.Online.OnlineSessionManager.IsClient && YARG.Online.OnlineSessionManager.ActiveReplicatedDynamicTour != null)
            {
                return YARG.Online.OnlineSessionManager.ActiveReplicatedDynamicTour;
            }

            if (band != null && !string.IsNullOrWhiteSpace(band.ActiveTourId) &&
                TourSessionManager.TourCatalog.GetTour(band.ActiveTourId) == null)
            {
                return AccountContainer.TryRestoreActiveTour(band);
            }

            return null;
        }

        private void BindCampaignPivotRail(BandRecord band, HashSet<string> passedIds)
        {
            var dynTour = ResolveDynamicTourIfAny(band);
            var allGigs = dynTour != null
                ? dynTour.Gigs.Concat(TourSessionManager.TourCatalog.Gigs).ToList()
                : TourSessionManager.TourCatalog.Gigs.ToList();
            int totalCleared = allGigs.Count(g => passedIds.Contains(g.Id));

            _filterIds.Clear();
            var tabs = new List<PivotPillItem>
            {
                new("all", "All", $"{totalCleared}/{allGigs.Count}"),
            };
            _filterIds.Add("all");

            if (dynTour != null && dynTour.Gigs.Count > 0)
            {
                int dCleared = dynTour.Gigs.Count(g => passedIds.Contains(g.Id));
                tabs.Add(new PivotPillItem(dynTour.Id, ShortenCampaignTabName(dynTour.Name), $"{dCleared}/{dynTour.Gigs.Count}", MaterialTokens.Cyan));
                _filterIds.Add(dynTour.Id);
            }

            foreach (var c in TourSessionManager.TourCatalog.GetCampaigns(includeWagers: true))
            {
                var cGigs = TourSessionManager.TourCatalog.GetGigsForCampaign(c.Id);
                int cCleared = cGigs.Count(g => passedIds.Contains(g.Id));
                string shortName = ShortenCampaignTabName(c.Name);
                string count = c.IsWager ? $"{cGigs.Count}" : $"{cCleared}/{cGigs.Count}";
                Color? dotCol = c.IsWager ? MaterialTokens.Hex("#F87171") : null;

                tabs.Add(new PivotPillItem(c.Id, shortName, count, dotCol));
                _filterIds.Add(c.Id);
            }

            if (!_filterIds.Any(id => string.Equals(id, _activeFilterId, StringComparison.OrdinalIgnoreCase)))
            {
                _activeFilterId = "all";
            }

            _campaignRail.Bind(new PivotPillRailProps
            {
                Items = tabs,
                ActiveId = _activeFilterId,
                ShowBlueFretIndicator = true,
            });
        }

        private void BindGigSpine(BandRecord band, HashSet<string> passedIds, string dot)
        {
            var dynTour = ResolveDynamicTourIfAny(band);
            IReadOnlyList<TourGigDefinition> sourceGigs;
            if (dynTour != null && string.Equals(_activeFilterId, dynTour.Id, StringComparison.OrdinalIgnoreCase))
            {
                sourceGigs = dynTour.Gigs;
            }
            else if (string.Equals(_activeFilterId, "all", StringComparison.OrdinalIgnoreCase))
            {
                sourceGigs = dynTour != null
                    ? dynTour.Gigs.Concat(TourSessionManager.TourCatalog.Gigs).ToList()
                    : TourSessionManager.TourCatalog.Gigs;
            }
            else
            {
                sourceGigs = TourSessionManager.TourCatalog.GetGigsForCampaign(_activeFilterId);
            }

            _visibleGigs.Clear();
            _visibleGigs.AddRange(sourceGigs);

            string check = MaterialTokens.CheckGlyph();
            var rows = new List<SpineRowProps>(_visibleGigs.Count);

            foreach (var gig in _visibleGigs)
            {
                bool unlocked = band.CurrentEra >= gig.RequiredEra;
                bool cleared = passedIds.Contains(gig.Id);
                var readiness = EvaluateCachedOrLiveReadiness(gig);
                var (tag, _, _) = MaterialTokens.GetCampaignStyle(gig.CampaignId, isWager: gig.IsWager);

                string sub = gig.IsWager
                    ? $"Promoter Circuit {dot} ${MaterialTokens.FormatShortNumber(gig.WagerBuyIn)} Stake"
                    : $"{tag} {dot} {gig.VenueName}";

                string cueText;
                Color cueColor;
                Color? cueBg = null;
                Color? cueDot = null;

                if (!unlocked)
                {
                    cueText = $"Era {gig.RequiredEra} {dot} {MaterialTokens.FormatShortNumber(GetRequiredFansForEra(gig.RequiredEra))}";
                    cueColor = MaterialTokens.TextMuted;
                }
                else if (gig.IsWager)
                {
                    cueText = "WAGER";
                    cueColor = MaterialTokens.CrimsonSoft;
                    cueBg = MaterialTokens.WithAlpha(MaterialTokens.Crimson, 0.16f);
                }
                else if (cleared)
                {
                    cueText = $"{check} Cleared";
                    cueColor = MaterialTokens.EmeraldBright;
                }
                else if (readiness.MissingRequired > 0)
                {
                    int n = readiness.MissingRequired + readiness.InstalledWrongInstrument;
                    cueText = n == 1 ? "1 swap" : $"{n} swaps";
                    cueColor = MaterialTokens.AmberSoft;
                    cueDot = MaterialTokens.Amber;
                }
                else if (readiness.InstalledWrongInstrument > 0)
                {
                    cueText = "Switch";
                    cueColor = MaterialTokens.AmberSoft;
                    cueDot = MaterialTokens.Amber;
                }
                else
                {
                    cueText = $"{gig.Slots.Count} songs";
                    cueColor = MaterialTokens.TextMuted;
                }

                rows.Add(new SpineRowProps
                {
                    Id = gig.Id,
                    Title = gig.Name,
                    Subtitle = sub,
                    RightCueText = cueText,
                    RightCueColor = cueColor,
                    RightCueBg = cueBg,
                    RightCueDotColor = cueDot,
                });
            }

            _gigSpine.Bind(rows);

            int focusIdx = 0;
            if (!string.IsNullOrWhiteSpace(_selectedGigId))
            {
                int found = _visibleGigs.FindIndex(g => string.Equals(g.Id, _selectedGigId, StringComparison.OrdinalIgnoreCase));
                if (found >= 0) focusIdx = found;
            }
            else
            {
                int firstUnpassed = _visibleGigs.FindIndex(g => band.CurrentEra >= g.RequiredEra && !passedIds.Contains(g.Id));
                if (firstUnpassed >= 0) focusIdx = firstUnpassed;
            }

            _gigSpine.SetFocusedIndex(focusIdx, notify: false, scrollToFocused: false);
            _selectedGigId = CurrentGig?.Id;
        }

        private void BindRightStage()
        {
            var band = ResolveDisplayBand(out _, out bool isRemoteReadOnly);
            var gig = CurrentGig;
            if (band == null || gig == null)
            {
                _gigDetailHost.gameObject.SetActive(false);
                _pickerHost.gameObject.SetActive(false);
                return;
            }

            if (_isSongPickerOpen && !isRemoteReadOnly)
            {
                _gigDetailHost.gameObject.SetActive(false);
                _pickerHost.gameObject.SetActive(true);
                BindSongPicker();
                return;
            }

            _pickerHost.gameObject.SetActive(false);
            _gigDetailHost.gameObject.SetActive(true);

            string dot = MaterialTokens.MidDot();
            string dash = MaterialTokens.EmDash();
            string star = MaterialTokens.StarGlyph();
            var roll = GetOrCreateRoll(gig);
            bool unlocked = band.CurrentEra >= gig.RequiredEra;

            // Beat 1: Identity
            var campaignGigs = TourSessionManager.TourCatalog.GetGigsForCampaign(gig.CampaignId);
            int gigNum = Math.Max(1, campaignGigs.FindIndex(g => string.Equals(g.Id, gig.Id, StringComparison.OrdinalIgnoreCase)) + 1);
            string campNameShort = ShortenCampaignKicker(gig.CampaignName);
            string rightBadge = gig.IsWager
                ? $"<color=#FCA5A5>WAGER BUY-IN ${gig.WagerBuyIn:N0}</color>"
                : gig.IsHeadliner
                    ? $"<color=#FACC15>HEADLINER {dot} {gig.BandFormat.ToUpperInvariant()}</color>"
                    : $"<color=#A6B5C9>ERA {gig.RequiredEra} {dot} {gig.BandFormat.ToUpperInvariant()}</color>";

            _detailKicker.text = $"{campNameShort} {dot} GIG {gigNum} OF {Math.Max(1, campaignGigs.Count)}   <color=#64748B>•</color>   {rightBadge}";
            _detailTitle.text = gig.Name;
            _detailVenueDesc.text = !string.IsNullOrWhiteSpace(gig.Description)
                ? $"<color=#F8FAFC><b>{gig.VenueName}</b></color> {dash} {gig.Description}"
                : $"<color=#F8FAFC><b>{gig.VenueName}</b></color>";

            // Beat 2: Single Quiet Typographic Rewards & Stakes Strip
            string ftSegment = gig.ForgeTokenReward > 0
                ? $"  <color=#64748B>{dot}</color>  <color=#FACC15>+{gig.ForgeTokenReward} FT</color>"
                : string.Empty;
            string rewardPrefix = gig.IsWager ? "WIN " : string.Empty;
            _rewardsTxt.text = $"{rewardPrefix}+${gig.BonusCash:N0}  <color=#64748B>{dot}</color>  <color=#00D3FF>+{gig.BonusFans:N0} Fans</color>{ftSegment}";

            _stakesHost.DestroyChildren();
            bool hasStakes = false;
            if (gig.IsWager && gig.WagerBuyIn > 0)
            {
                AddStakeItem(_stakesHost, $"Buy-In ${gig.WagerBuyIn:N0}", MaterialTokens.CrimsonSoft, MaterialTokens.Crimson);
                hasStakes = true;
            }
            if (gig.MinAverageStars > 0f)
            {
                AddStakeItem(_stakesHost, $"{star} Label Scout >= {gig.MinAverageStars:0.0}{star}", MaterialTokens.GoldSoft, null);
                hasStakes = true;
            }
            if (gig.MinAveragePercent > 0f)
            {
                AddStakeItem(_stakesHost, $"Accuracy >= {gig.MinAveragePercent * 100f:0}%", MaterialTokens.Cyan, MaterialTokens.Cyan);
                hasStakes = true;
            }
            if (gig.Modifiers.Contains(GigModifierKind.RowdyCrowd))
            {
                AddStakeItem(_stakesHost, "Rowdy Crowd 1.5x", MaterialTokens.AmberSoft, MaterialTokens.Amber);
                hasStakes = true;
            }
            if (gig.Modifiers.Contains(GigModifierKind.NoSafetyNet))
            {
                AddStakeItem(_stakesHost, "Fail ON", MaterialTokens.CrimsonSoft, MaterialTokens.Crimson);
                hasStakes = true;
            }
            if (!hasStakes)
            {
                AddStakeItem(_stakesHost, "Standard Tour Rules", MaterialTokens.TextSecondary, null);
            }

            // Beat 3: Calm Exception-Only Setlist
            int unresolved = 0;
            var setlistRows = new List<ExceptionSetlistRowProps>(roll.Slots.Count);
            for (int i = 0; i < roll.Slots.Count; i++)
            {
                var slot = roll.Slots[i];
                if (slot.AssignedSong != null)
                {
                    var state = slot.IsSubstituted ? SetlistRowState.Substituted : SetlistRowState.Ready;
                    string? issueTitle = null;
                    string? issueSub = null;
                    if (YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
                    {
                        var hash = YARG.Core.Song.HashWrapper.FromString(slot.AssignedSong.SongHash.AsSpan());
                        var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(hash);
                        if (!own.AllPeersHaveSong)
                        {
                            unresolved++;
                            state = SetlistRowState.NotInstalled;
                            issueTitle = own.FormatShortBadge();
                            string detail = YARG.Online.OnlineSessionManager.FormatSongOwnershipDetail(hash);
                            issueSub = string.IsNullOrEmpty(detail) ? "Press Swap to pick a shared song" : detail;
                        }
                    }
                    setlistRows.Add(new ExceptionSetlistRowProps(
                        i,
                        slot.AssignedSong.Name,
                        slot.AssignedSong.Artist,
                        state,
                        issueTitle,
                        issueSub));
                }
                else if (slot.InstalledButUnplayableForBand)
                {
                    unresolved++;
                    setlistRows.Add(new ExceptionSetlistRowProps(
                        i,
                        slot.Rule.RequiredTitle ?? slot.Rule.Label,
                        slot.Rule.RequiredArtist ?? string.Empty,
                        SetlistRowState.SwitchInstrument,
                        "Switch Instrument",
                        $"Local chart is {gig.BandFormat} only"));
                }
                else
                {
                    unresolved++;
                    string title = slot.Rule.Kind == GigSlotKind.RequiredSong
                        ? slot.Rule.RequiredTitle ?? "Required Track"
                        : slot.Rule.Label;
                    string artist = slot.Rule.Kind == GigSlotKind.RequiredSong
                        ? slot.Rule.RequiredArtist ?? string.Empty
                        : "Pick any non-stock song";
                    setlistRows.Add(new ExceptionSetlistRowProps(
                        i,
                        title,
                        artist,
                        SetlistRowState.NotInstalled,
                        "Not Installed",
                        "Alternate song available"));
                }
            }

            string? attnRight = unresolved > 0
                ? (unresolved == 1 ? "1 song needs attention before launch" : $"{unresolved} songs need attention before launch")
                : null;
            _setlistView.Bind(new ExceptionSetlistProps
            {
                HeaderLeft = $"SETLIST {dot} {roll.Slots.Count} SONGS",
                HeaderAttentionRight = attnRight,
                HeaderAttentionColor = MaterialTokens.AmberSoft,
                Rows = setlistRows,
            });

            // Beat 4: Clean 2-Button Action Row
            if (isRemoteReadOnly)
            {
                _swapBtn.Bind(new FretActionButtonProps(
                    "ONLINE LOBBY",
                    FretButtonVariant.SecondaryTonal,
                    MaterialTokens.Cyan,
                    () => MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby)));

                var snap = YARG.Online.OnlineSessionManager.ActiveBandSnapshot;
                bool activeWager = (gig.IsWager && gig.WagerBuyIn > 0) || (snap != null && snap.ActiveGigIsWager && snap.ActiveGigWagerBuyIn > 0);
                if (activeWager)
                {
                    long buyIn = snap != null && snap.ActiveGigWagerBuyIn > 0 ? snap.ActiveGigWagerBuyIn : gig.WagerBuyIn;
                    bool optedIn = YARG.Online.OnlineSessionManager.Client?.OptedIntoGuestWager ?? false;
                    _startBtn.Bind(new FretActionButtonProps(
                        optedIn ? $"WAGER MATCHED (${buyIn:N0}) · CLICK TO REFUND" : $"MATCH ${buyIn:N0} WAGER BUY-IN (100% PAYOUT)",
                        optedIn ? FretButtonVariant.WarningAmber : FretButtonVariant.PrimaryCyan,
                        optedIn ? MaterialTokens.Amber : MaterialTokens.Gold,
                        () =>
                        {
                            YARG.Online.OnlineSessionManager.TryToggleGuestWagerMatch(!optedIn, out string msg);
                            if (!string.IsNullOrEmpty(msg)) ToastManager.ToastInformation(msg);
                            RefreshScreen();
                        }));
                }
                else
                {
                    _startBtn.Bind(new FretActionButtonProps(
                        "FOLLOWING HOST'S BAND TOUR",
                        FretButtonVariant.MutedLocked,
                        null,
                        TryStartCurrentGig));
                }
                return;
            }

            string swapLabel = unresolved > 0
                ? $"SWAP {unresolved} SONG{(unresolved == 1 ? "" : "S")}"
                : "SWAP / EDIT SETLIST";
            _swapBtn.Bind(new FretActionButtonProps(
                swapLabel,
                FretButtonVariant.SecondaryTonal,
                MaterialTokens.Gold,
                OpenSongPickerForBestSlot));

            if (!unlocked)
            {
                _startBtn.Bind(new FretActionButtonProps(
                    $"LOCKED {dot} ERA {gig.RequiredEra} ({MaterialTokens.FormatShortNumber(GetRequiredFansForEra(gig.RequiredEra))} FANS)",
                    FretButtonVariant.MutedLocked,
                    null,
                    TryStartCurrentGig));
            }
            else if (unresolved > 0)
            {
                _startBtn.Bind(new FretActionButtonProps(
                    $"AUTO-SUB {unresolved} & START",
                    FretButtonVariant.WarningAmber,
                    MaterialTokens.Emerald,
                    AutoSubstituteAndTryStart));
            }
            else if (gig.IsWager && gig.WagerBuyIn > 0)
            {
                var payer = CouchSessionService.GetActiveAccount();
                long wallet = payer?.CurrencyBalance ?? 0L;
                if (wallet < gig.WagerBuyIn)
                {
                    _startBtn.Bind(new FretActionButtonProps(
                        $"NEED ${gig.WagerBuyIn:N0} BUY-IN (${wallet:N0})",
                        FretButtonVariant.DangerCrimson,
                        null,
                        TryStartCurrentGig));
                }
                else
                {
                    _startBtn.Bind(new FretActionButtonProps(
                        $"PAY ${gig.WagerBuyIn:N0} & START WAGER",
                        FretButtonVariant.PrimaryCyan,
                        MaterialTokens.Emerald,
                        TryStartCurrentGig));
                }
            }
            else
            {
                _startBtn.Bind(new FretActionButtonProps(
                    $"START GIG {dot} {roll.Slots.Count} SONGS",
                    FretButtonVariant.PrimaryCyan,
                    MaterialTokens.Emerald,
                    TryStartCurrentGig));
            }
        }

        private static void AddStakeItem(RectTransform parent, string text, Color textColor, Color? dotColor)
        {
            var wrap = MaterialLayout.CreateChild(parent, "StakeItem");
            MaterialLayout.SetLayout(wrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(wrap, spacing: 7f, align: TextAnchor.MiddleRight);

            if (dotColor.HasValue)
            {
                MaterialLayout.CreateStatusDot(wrap, dotColor.Value, size: 8f);
            }

            var lbl = MaterialLayout.CreateText(wrap, text, 14.5f, textColor, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);
        }

        private void BindSongPicker()
        {
            var gig = CurrentGig;
            if (gig == null) return;

            string dot = MaterialTokens.MidDot();
            var roll = GetOrCreateRoll(gig);
            _pickerSlotIndex = Mathf.Clamp(_pickerSlotIndex, 0, Math.Max(0, roll.Slots.Count - 1));
            var targetSlot = roll.Slots[_pickerSlotIndex];

            _pickerTitle.text = $"SWAP SONG {dot} SLOT {_pickerSlotIndex + 1:00}";

            var slotTabs = new List<PivotPillItem>(roll.Slots.Count);
            for (int i = 0; i < roll.Slots.Count; i++)
            {
                bool issue = roll.Slots[i].AssignedSong == null;
                slotTabs.Add(new PivotPillItem(
                    i.ToString(),
                    $"Slot {i + 1:00}",
                    issue ? "!" : null,
                    issue ? MaterialTokens.Amber : null));
            }

            _pickerSlotRail.Bind(new PivotPillRailProps
            {
                Items = slotTabs,
                ActiveId = _pickerSlotIndex.ToString(),
                ShowBlueFretIndicator = false,
            });

            _pickerCandidates = TourSessionManager.GetSubstituteSongCandidates(
                roll.Slots,
                _pickerSlotIndex,
                out _pickerSongsByHash,
                maxResults: 160);

            bool onlineMulti = YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1;
            if (onlineMulti && _pickerCandidates.Count > 1)
            {
                _pickerCandidates = _pickerCandidates
                    .OrderByDescending(c => YARG.Online.OnlineSessionManager.IsSongOwnedByAllPeers(
                        YARG.Core.Song.HashWrapper.FromString(c.SongHash.AsSpan())))
                    .ToList();
            }

            _pickerMetaTxt.text = _pickerCandidates.Count == 0
                ? "NO PLAYABLE NON-STOCK SONGS FOUND FOR CURRENT SEATED INSTRUMENTS"
                : onlineMulti
                    ? $"{_pickerCandidates.Count} PLAYABLE SONGS (SHARED ONLINE SONGS FIRST · GREEN ASSIGN · LEFT/RIGHT SLOT)"
                    : $"{_pickerCandidates.Count} PLAYABLE NON-STOCK SONGS (STRUM UP/DOWN · GREEN ASSIGN · LEFT/RIGHT SLOT)";

            var pickerRows = new List<SpineRowProps>(_pickerCandidates.Count);
            foreach (var cand in _pickerCandidates)
            {
                bool isAssigned = targetSlot.AssignedSong != null &&
                    string.Equals(targetSlot.AssignedSong.SongHash, cand.SongHash, StringComparison.OrdinalIgnoreCase);

                string src = string.IsNullOrWhiteSpace(cand.Source) ? "CUSTOM" : cand.Source.ToUpperInvariant();
                string yearPart = cand.Year > 0 ? $" {dot} {cand.Year}" : string.Empty;
                string rgPart = cand.HasRealGuitar ? $" {dot} Real Guitar" : string.Empty;

                string cueText = isAssigned ? "CURRENT" : "ASSIGN";
                Color cueCol = isAssigned ? MaterialTokens.EmeraldBright : MaterialTokens.Cyan;
                Color cueBg = isAssigned
                    ? MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.16f)
                    : MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.14f);

                if (onlineMulti)
                {
                    var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(
                        YARG.Core.Song.HashWrapper.FromString(cand.SongHash.AsSpan()));
                    cueText = isAssigned ? $"CURRENT {own.FormatShortBadge()}" : own.FormatShortBadge();
                    cueCol = own.AllPeersHaveSong ? (isAssigned ? MaterialTokens.EmeraldBright : MaterialTokens.Cyan) : MaterialTokens.AmberSoft;
                    cueBg = MaterialTokens.WithAlpha(cueCol, 0.16f);
                }

                pickerRows.Add(new SpineRowProps
                {
                    Id = cand.SongHash,
                    Title = cand.Name,
                    Subtitle = $"{cand.Artist} {dot} {src}{yearPart}{rgPart}",
                    RightCueText = cueText,
                    RightCueColor = cueCol,
                    RightCueBg = cueBg,
                });
            }

            _pickerSpine.Bind(pickerRows);
            _pickerSpine.SetFocusedIndex(0, notify: false, scrollToFocused: false);

            int unresolved = roll.Slots.Count(s => s.AssignedSong == null);
            _pickerAutoSubBtn.SetVisible(unresolved > 0);
            if (unresolved > 0)
            {
                _pickerAutoSubBtn.Bind(new FretActionButtonProps(
                    $"AUTO-SUB ({unresolved})",
                    FretButtonVariant.SecondaryTonal,
                    MaterialTokens.Gold,
                    AutoSubstituteUnresolvedForCurrentGig));
            }

            _pickerAssignBtn.Bind(new FretActionButtonProps(
                _pickerCandidates.Count > 0 ? $"ASSIGN TO SLOT {_pickerSlotIndex + 1:00}" : "NO PLAYABLE SONGS",
                _pickerCandidates.Count > 0 ? FretButtonVariant.PrimaryCyan : FretButtonVariant.MutedLocked,
                _pickerCandidates.Count > 0 ? MaterialTokens.Emerald : null,
                ConfirmPickerSongSelection));
        }

        private void BindFooter()
        {
            string dot = MaterialTokens.MidDot();
            if (_isSongPickerOpen)
            {
                _shell.Footer.Bind(new FretFooterProps
                {
                    Hints = new[]
                    {
                        new FretHintItem(MaterialTokens.Emerald, "Assign Song", OnFretGreen),
                        new FretHintItem(MaterialTokens.Crimson, "Back to Gig", OnFretRed),
                        new FretHintItem(MaterialTokens.Gold, "Auto-Sub All", OnFretYellow),
                        new FretHintItem(MaterialTokens.Blue, "Next Slot", OnFretBlue),
                        new FretHintItem(MaterialTokens.Amber, "Gear Shop", OnFretOrange),
                    },
                    RightCaption = "INLINE SETLIST SWAPPER · NON-STOCK LIBRARY",
                });
                return;
            }

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "Start Gig", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Back", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Swap / Edit Setlist", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Next Campaign", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Gear Shop", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta)
        {
            if (_isSongPickerOpen)
            {
                _pickerSpine.MoveFocus(delta);
            }
            else
            {
                _gigSpine.MoveFocus(delta);
            }
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            MaterialLayout.ResetHoverGuardForNewScreen();
            OnNavigateVertical(direction);
            return true;
        }

        protected override void OnNavigateHorizontal(int delta) => CycleFilterOrPickerSlot(delta);
        protected override void OnFretSelect() => CycleFilterOrPickerSlot(1);

        protected override void OnFretGreen()
        {
            if (_isSongPickerOpen)
            {
                ConfirmPickerSongSelection();
            }
            else
            {
                TryStartCurrentGig();
            }
        }

        protected override void OnFretRed()
        {
            if (_isSongPickerOpen)
            {
                _isSongPickerOpen = false;
                BindRightStage();
                BindFooter();
                return;
            }

            base.OnFretRed();
        }

        protected override void OnFretYellow()
        {
            if (_isSongPickerOpen)
            {
                AutoSubstituteUnresolvedForCurrentGig();
            }
            else
            {
                OpenSongPickerForBestSlot();
            }
        }

        protected override void OnFretBlue() => CycleFilterOrPickerSlot(1);
        protected override void OnFretOrange() => OpenGearShop();

        private void OnCampaignTabSelected(string filterId)
        {
            if (string.Equals(_activeFilterId, filterId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _activeFilterId = filterId;
            _selectedGigId = null;
            _isSongPickerOpen = false;
            RefreshScreen();
        }

        private void OnGigSelectionChanged(int _)
        {
            _selectedGigId = CurrentGig?.Id;
            _isSongPickerOpen = false;
            BindRightStage();
            BindFooter();
        }

        private void CycleFilterOrPickerSlot(int delta)
        {
            if (_isSongPickerOpen)
            {
                var gig = CurrentGig;
                if (gig == null || gig.Slots.Count == 0) return;
                _pickerSlotIndex = ((_pickerSlotIndex + delta) % gig.Slots.Count + gig.Slots.Count) % gig.Slots.Count;
                BindSongPicker();
                return;
            }

            if (_filterIds.Count == 0) return;
            int idx = _filterIds.FindIndex(id => string.Equals(id, _activeFilterId, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) idx = 0;
            int next = ((idx + delta) % _filterIds.Count + _filterIds.Count) % _filterIds.Count;
            OnCampaignTabSelected(_filterIds[next]);
        }

        // ---- Tour Logic Helpers ----

        private void RefreshLibraryPools()
        {
            _playablePool = TourSessionManager.BuildSongCandidates(out _playableByHash);
            _fullPool = TourSessionManager.BuildFullLibraryCandidates(out _);
        }

        private CachedGigRoll GetOrCreateRoll(TourGigDefinition gig)
        {
            if (_rollCache.TryGetValue(gig.Id, out var cached)) return cached;

            var slots = TourSessionManager.RollSlotsForGig(gig, out var byHash);
            var created = new CachedGigRoll { Slots = slots, SongsByHash = byHash };
            _rollCache[gig.Id] = created;
            return created;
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

        private void OpenSongPickerForBestSlot()
        {
            var gig = CurrentGig;
            if (gig == null) return;

            var roll = GetOrCreateRoll(gig);
            int target = roll.Slots.FindIndex(s => s.AssignedSong == null);
            if (target < 0) target = roll.Slots.FindIndex(s => s.Rule.Kind == GigSlotKind.PlayerChoice);
            if (target < 0) target = 0;

            OpenSongPickerForSlot(target);
        }

        private void OpenSongPickerForSlot(int slotIndex)
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Following Host's Band Tour — only the Host edits the setlist.");
                return;
            }

            var gig = CurrentGig;
            if (gig == null || gig.Slots.Count == 0) return;

            _pickerSlotIndex = Mathf.Clamp(slotIndex, 0, gig.Slots.Count - 1);
            _isSongPickerOpen = true;
            BindRightStage();
            BindFooter();
        }

        private void ConfirmPickerSongSelection()
        {
            var gig = CurrentGig;
            if (gig == null || _pickerCandidates.Count == 0) return;

            int idx = Mathf.Clamp(_pickerSpine.FocusedIndex, 0, _pickerCandidates.Count - 1);
            var chosen = _pickerCandidates[idx];
            var roll = GetOrCreateRoll(gig);
            if (_pickerSlotIndex < 0 || _pickerSlotIndex >= roll.Slots.Count) return;

            var slot = roll.Slots[_pickerSlotIndex];
            slot.AssignedSong = chosen;
            if (slot.Rule.Kind != GigSlotKind.PlayerChoice)
            {
                slot.IsSubstituted = true;
            }
            slot.IsMissingRequiredSong = false;
            slot.InstalledButUnplayableForBand = false;

            if (_pickerSongsByHash.TryGetValue(chosen.SongHash, out var entry))
            {
                roll.SongsByHash[chosen.SongHash] = entry;
            }
            else if (_playableByHash.TryGetValue(chosen.SongHash, out var fb))
            {
                roll.SongsByHash[chosen.SongHash] = fb;
            }

            ToastManager.ToastSuccess($"Slot {_pickerSlotIndex + 1:00}: {chosen.Name} — {chosen.Artist}");

            int nextUnresolved = roll.Slots.FindIndex(s => s.AssignedSong == null);
            if (nextUnresolved >= 0 && nextUnresolved != _pickerSlotIndex)
            {
                _pickerSlotIndex = nextUnresolved;
                BindSongPicker();
            }
            else
            {
                _isSongPickerOpen = false;
                RefreshScreen();
            }
        }

        private void AutoSubstituteUnresolvedForCurrentGig()
        {
            var gig = CurrentGig;
            if (gig == null) return;

            var roll = GetOrCreateRoll(gig);
            int filled = TourSessionManager.AutoSubstituteUnresolvedSlots(roll.Slots, roll.SongsByHash);
            if (filled > 0)
            {
                ToastManager.ToastSuccess($"Auto-substituted {filled} slot(s) from your non-stock library.");
                _isSongPickerOpen = false;
                RefreshScreen();
            }
            else
            {
                ToastManager.ToastWarning("No playable non-stock substitutes available for current seated instruments.");
            }
        }

        private void AutoSubstituteAndTryStart()
        {
            var gig = CurrentGig;
            if (gig == null) return;

            var roll = GetOrCreateRoll(gig);
            int filled = TourSessionManager.AutoSubstituteUnresolvedSlots(roll.Slots, roll.SongsByHash);
            if (filled > 0)
            {
                RefreshScreen();
                if (roll.Slots.All(s => s.AssignedSong != null))
                {
                    TryStartCurrentGig();
                    return;
                }
            }

            OpenSongPickerForBestSlot();
        }

        private void TryStartCurrentGig()
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Following Host's Band Tour — waiting for Host to launch a gig.");
                return;
            }

            var band = CouchSessionService.GetActiveBand();
            var gig = CurrentGig;
            if (band == null)
            {
                OpenBandSelect();
                return;
            }

            if (gig == null) return;

            if (band.CurrentEra < gig.RequiredEra)
            {
                long reqFans = GetRequiredFansForEra(gig.RequiredEra);
                ToastManager.ToastWarning($"Locked until Era {gig.RequiredEra} ({reqFans:N0} Band Fans — currently {band.TotalFans:N0}).");
                return;
            }

            var payerId = CouchSessionService.GetActiveAccountId();
            var payer = AccountContainer.GetAccount(payerId);
            if (gig.IsWager && gig.WagerBuyIn > 0)
            {
                long wallet = payer?.CurrencyBalance ?? 0L;
                if (wallet < gig.WagerBuyIn)
                {
                    ToastManager.ToastWarning($"Need ${gig.WagerBuyIn:N0} in {payer?.DisplayName ?? "account"}'s wallet for Wager Buy-In (Current: ${wallet:N0}).");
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
                ToastManager.ToastInformation($"{unresolvedCount} slot(s) need a substitute or instrument change.");
                OpenSongPickerForBestSlot();
                return;
            }

            if (resolvedSongs.Count == 0)
            {
                ToastManager.ToastWarning("No playable songs found for your active band.");
                return;
            }

            if (!TourSessionManager.TryLaunchGig(band, gig, resolvedSongs, payerId, out string err))
            {
                ToastManager.ToastWarning(err);
                return;
            }

            if (YARG.Online.OnlineSessionManager.IsHost)
            {
                YARG.Online.OnlineSessionManager.RefreshHostBandSnapshot();
            }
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
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            var acc = CouchSessionService.GetActiveAccount();
            if (acc != null)
            {
                AccountDialogs.ShowAchievementsDialog(acc, onChanged: MarkDirty);
            }
        }

        private void OpenGearShop()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            var acc = CouchSessionService.GetActiveAccount();
            if (acc != null)
            {
                TourDialogs.ShowGearShopDialog(acc, categoryFilter: null, onChanged: MarkDirty, returnToTour: false);
            }
            else
            {
                ToastManager.ToastWarning("Create or select a Player Account first.");
            }
        }

        private static string ShortenCampaignTabName(string name)
        {
            if (name.Contains("Rock Band 1", StringComparison.OrdinalIgnoreCase)) return "RB1 World Tour";
            if (name.Contains("Rock Band 2", StringComparison.OrdinalIgnoreCase)) return "RB2 Challenge";
            if (name.Contains("Rock Band 3", StringComparison.OrdinalIgnoreCase)) return "RB3 Road";
            if (name.Contains("Guitar Hero", StringComparison.OrdinalIgnoreCase)) return "GH III Legends";
            if (name.Contains("Wager", StringComparison.OrdinalIgnoreCase)) return "Wagers";
            return name;
        }

        private static string ShortenCampaignKicker(string name)
        {
            if (name.Contains("Rock Band 1", StringComparison.OrdinalIgnoreCase)) return "ROCK BAND 1";
            if (name.Contains("Rock Band 2", StringComparison.OrdinalIgnoreCase)) return "ROCK BAND 2";
            if (name.Contains("Rock Band 3", StringComparison.OrdinalIgnoreCase)) return "ROCK BAND 3";
            if (name.Contains("Guitar Hero", StringComparison.OrdinalIgnoreCase)) return "GUITAR HERO III";
            if (name.Contains("Wager", StringComparison.OrdinalIgnoreCase)) return "PROMOTER WAGER CIRCUIT";
            return name.ToUpperInvariant();
        }

        private static long GetRequiredFansForEra(int era) => era switch
        {
            <= 1 => 0L,
            2 => 500L,
            3 => 2500L,
            _ => 10000L,
        };
    }
}
