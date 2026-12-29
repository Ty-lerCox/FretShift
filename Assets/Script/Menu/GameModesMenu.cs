#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using YARG.Accounts;
using YARG.Helpers.Extensions;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Persistent;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Menu
{
    /// <summary>
    /// 10-Foot Guitar Material Screen 01B ("Game Modes"):
    /// Composed purely from reusable Material10Ft components — quiet top header, pure 1D Solid-Cyan
    /// Strum Spine (Band Tour, Career Lists, Practice, Replays &amp; History), spacious Active Band Preview
    /// Stage synced to core_tour.json (5 classic campaigns / 33 gigs), and locked 5-fret footer dock.
    /// </summary>
    public class GameModesMenu : MaterialScreenBase
    {
        [SerializeField]
        private TextMeshProUGUI? _versionText;

        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private SplitStageLayout _split = null!;
        private StrumSpineList _modeSpine = null!;

        // Right Stage mounted components (updated in-place via Bind)
        private TextMeshProUGUI _bandEyebrow = null!;
        private TextMeshProUGUI _bandNameTxt = null!;
        private BadgePill _eraPill = null!;
        private ProgressBar _fansBar = null!;
        private SplitCareerDuo _splitCareer = null!;
        private RectTransform _upNextWell = null!;
        private TextMeshProUGUI _upNextKicker = null!;
        private TextMeshProUGUI _upNextTitle = null!;
        private TextMeshProUGUI _upNextReward = null!;
        private RectTransform _upNextSongsGrid = null!;
        private TextMeshProUGUI _emptyStageTxt = null!;
        private RectTransform _bandStageContent = null!;

        private string? _nextGigId;
        private string? _nextGigCampaignId;

        protected override MenuManager.Menu? AutoConfigureMenuType => MenuManager.Menu.GameModes;

        private void Start()
        {
            if (_versionText != null && GlobalVariables.Instance != null)
            {
                _versionText.text = GlobalVariables.Instance.CurrentVersion;
            }
        }

        protected override void OnScreenOpened()
        {
            _modeSpine?.SetFocusedIndex(0, notify: false, scrollToFocused: false);
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 72f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 44f,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.06f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 44);
            _header.Mount(_shell.TopBarSlot);

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 470f,
                Gap = 44f,
                Padding = new RectOffset(44, 44, 12, 22),
                CenterLeftVertically = true,
                MountStageCard = true,
                StagePadding = new RectOffset(34, 34, 28, 28),
                StageSpacing = 18f,
                StageRadius = 24,
            });
            _split.Mount(_shell.BodySlot);

            _modeSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = false,
                RowHeight = 86f,
                FocusedRowHeight = 120f,
                Spacing = 12f,
                TitleFontSize = 32f,
                FocusedTitleFontSize = 38f,
                SubtitleFontSize = 15f,
                RowRadius = 18,
                RowPadX = 26,
                UnfocusedAlpha = 0.68f,
            });
            _modeSpine.Mount(_split.LeftSlot);
            _modeSpine.ItemConfirmed += OnModeConfirmed;

            MountRightBandStage(_split.StageCard!.Root);
        }

        private void MountRightBandStage(RectTransform stageRoot)
        {
            _emptyStageTxt = MaterialLayout.CreateText(
                stageRoot,
                "NO ACTIVE BAND YET — ENTER BAND TOUR TO START YOUR CREW.",
                20f,
                MaterialTokens.TextSecondary,
                FontWeight.Bold,
                TextAlignmentOptions.Center,
                wrap: true);
            MaterialLayout.SetLayout(_emptyStageTxt, flexW: 1f, flexH: 1f);
            _emptyStageTxt.gameObject.SetActive(false);

            _bandStageContent = MaterialLayout.CreateChild(stageRoot, "BandStageContent");
            MaterialLayout.SetLayout(_bandStageContent, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_bandStageContent, spacing: 20f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 1. Active Band Hero Header + Fans Bar
            var topBlock = MaterialLayout.CreateChild(_bandStageContent, "BandHeroBlock");
            MaterialLayout.SetLayout(topBlock, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(topBlock, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var headRow = MaterialLayout.CreateChild(topBlock, "HeadRow");
            MaterialLayout.SetLayout(headRow, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 14f, align: TextAnchor.UpperLeft);

            var titleCol = MaterialLayout.CreateChild(headRow, "BandTitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 4f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _bandEyebrow = MaterialLayout.CreateText(titleCol, string.Empty, MaterialTokens.TypeFloor, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _bandEyebrow.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_bandEyebrow, height: 18f, flexW: 1f, flexH: 0f);

            _bandNameTxt = MaterialLayout.CreateText(titleCol, string.Empty, 46f, MaterialTokens.TextPrimary, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            _bandNameTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(_bandNameTxt, height: MaterialLayout.SafeLineHeight(46f), flexW: 1f, flexH: 0f);

            _eraPill = new BadgePill(fontSize: 13.5f, padX: 14, padY: 6, radius: 16);
            _eraPill.Mount(headRow);

            _fansBar = new ProgressBar(barHeight: 9f, showCaptionRow: true);
            _fansBar.Mount(topBlock);

            MaterialLayout.CreateSpacer(_bandStageContent, flexH: true);

            // 2. Split Career Duo
            _splitCareer = new SplitCareerDuo(valueFontSize: 24f);
            _splitCareer.Mount(_bandStageContent);

            MaterialLayout.CreateSpacer(_bandStageContent, flexH: true);

            // 3. Up Next Recommended Classic Gig Well (2x2 clean song preview grid)
            _upNextWell = MaterialLayout.CreatePanel(_bandStageContent, "UpNextWell", MaterialTokens.Hex("#090E1A", 0.78f), radius: 16, raycastTarget: true);
            MaterialLayout.SetLayout(_upNextWell, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_upNextWell, spacing: 12f, padding: new RectOffset(22, 22, 18, 18), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var ngTop = MaterialLayout.CreateChild(_upNextWell, "NextGigTop");
            MaterialLayout.SetLayout(ngTop, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ngTop, spacing: 12f, align: TextAnchor.MiddleLeft);

            var ngTitles = MaterialLayout.CreateChild(ngTop, "Titles");
            MaterialLayout.SetLayout(ngTitles, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(ngTitles, spacing: 3f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _upNextKicker = MaterialLayout.CreateText(ngTitles, string.Empty, MaterialTokens.TypeFloor, MaterialTokens.Gold, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _upNextKicker.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_upNextKicker, height: 18f, flexW: 1f, flexH: 0f);

            _upNextTitle = MaterialLayout.CreateText(ngTitles, string.Empty, 28f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(_upNextTitle, height: MaterialLayout.SafeLineHeight(28f), flexW: 1f, flexH: 0f);

            _upNextReward = MaterialLayout.CreateText(ngTop, string.Empty, 14.5f, MaterialTokens.Emerald, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_upNextReward, height: 22f, flexW: 0f, flexH: 0f);

            _upNextSongsGrid = MaterialLayout.CreateChild(_upNextWell, "Songs2ColGrid");
            MaterialLayout.SetLayout(_upNextSongsGrid, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_upNextSongsGrid, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            MaterialLayout.MakeInteractive(_upNextWell, () =>
            {
                if (!string.IsNullOrWhiteSpace(_nextGigId))
                {
                    YARG.Tour.UI.TourHubMenu.FocusGigOnNextOpen(_nextGigId, _nextGigCampaignId);
                }
                if (MenuManager.Instance != null)
                {
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                }
            });
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            string arrow = MaterialTokens.ArrowRight();
            string star = MaterialTokens.StarGlyph();
            var account = CouchSessionService.GetActiveAccount();
            var activeBand = CouchSessionService.GetActiveBand();
            var catalogGigs = TourSessionManager.TourCatalog.Gigs;
            int totalGigs = Math.Max(1, catalogGigs.Count);

            // 1. Header
            var rightPills = new List<HeaderPillItem>();
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                string onlineTag = YARG.Online.OnlineSessionManager.IsHost
                    ? $"ONLINE HOST {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount}P"
                    : $"ONLINE {dot} {YARG.Online.OnlineSessionManager.HostRttMs} ms";
                rightPills.Add(new HeaderPillItem(
                    onlineTag,
                    MaterialTokens.Cyan,
                    MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.18f),
                    OpenOnlineLobby));
            }
            else
            {
                rightPills.Add(new HeaderPillItem(
                    "ONLINE CO-OP",
                    MaterialTokens.Cyan,
                    MaterialTokens.BgTonal,
                    OpenOnlineLobby));
            }

            if (account != null)
            {
                rightPills.Add(new HeaderPillItem(
                    $"{account.DisplayName} {dot} ${account.CurrencyBalance:N0}",
                    MaterialTokens.Emerald,
                    MaterialTokens.BgTonal,
                    OpenAccountHub));
                rightPills.Add(new HeaderPillItem(
                    $"{star} {account.ForgeTokens} Forge Tokens",
                    MaterialTokens.Gold,
                    MaterialTokens.BgTonal,
                    OpenGearShop));
            }

            _header.Bind(new TopHeaderProps
            {
                Title = "GAME MODES",
                TitleFontSize = 40f,
                LeftSubtitle = $"PLASTIC & REAL GUITAR UNIFIED",
                RightPills = rightPills,
            });

            // 2. Left 1D Strum Spine (4 modes)
            int prevIdx = _modeSpine.FocusedIndex;
            _modeSpine.Bind(new[]
            {
                new SpineRowProps
                {
                    Id = "band_tour",
                    Title = "BAND TOUR",
                    Subtitle = $"5 Classic RB & GH Campaigns {dot} {totalGigs} Gigs {dot} Wagers",
                    RightCueText = "TOUR",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.TextSecondary,
                },
                new SpineRowProps
                {
                    Id = "online_coop",
                    Title = "ONLINE CO-OP BAND",
                    Subtitle = YARG.Online.OnlineSessionManager.IsOnline
                        ? $"{YARG.Online.OnlineSessionManager.LastStatusMessage}"
                        : $"Tailscale & LAN Co-Op {dot} Host-Replicated Band Tour",
                    RightCueText = YARG.Online.OnlineSessionManager.IsOnline
                        ? $"{YARG.Online.OnlineSessionManager.ConnectedPeerCount}P LIVE"
                        : "ONLINE",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.Cyan,
                },
                new SpineRowProps
                {
                    Id = "career",
                    Title = "CAREER LISTS",
                    Subtitle = "Structured setlist tiers & milestone packs",
                    RightCueText = "TIERS",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.TextSecondary,
                },
                new SpineRowProps
                {
                    Id = "practice",
                    Title = "PRACTICE",
                    Subtitle = "A-B section loops, speed stepper & chord drill",
                    RightCueText = "LOOP",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.TextSecondary,
                },
                new SpineRowProps
                {
                    Id = "replays",
                    Title = "REPLAYS & HISTORY",
                    Subtitle = "Watch saved runs & hit-offset histograms",
                    RightCueText = "SAVED",
                    FocusedRightCueText = arrow,
                    RightCueColor = MaterialTokens.TextSecondary,
                },
            });
            _modeSpine.SetFocusedIndex(prevIdx, notify: false, scrollToFocused: false);

            // 3. Right Active Band Stage
            BindBandStage(activeBand, catalogGigs, totalGigs, dot);

            // 4. Locked 5-Fret Footer
            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "Enter Mode", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Back", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Switch Band", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Account Hub", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Gear Shop", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        private void BindBandStage(BandRecord? band, IReadOnlyList<TourGigDefinition> catalogGigs, int totalGigs, string dot)
        {
            if (band == null)
            {
                _emptyStageTxt.gameObject.SetActive(true);
                _bandStageContent.gameObject.SetActive(false);
                return;
            }

            _emptyStageTxt.gameObject.SetActive(false);
            _bandStageContent.gameObject.SetActive(true);

            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
            var arena = SplitCareerCalculator.GetArenaRank(band.ArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(band.SessionProXp);
            var passedIds = AccountContainer.GetPassedGigIds(band.Id);
            int clearedCount = catalogGigs.Count(g => passedIds.Contains(g.Id));

            _bandEyebrow.text = $"ACTIVE BAND {dot} {clearedCount} / {totalGigs} CLASSIC GIGS CLEARED";
            _bandNameTxt.text = band.BandName;
            _eraPill.Bind(new BadgePillProps(
                $"ERA {era.EraNumber} {dot} {era.TransportName.ToUpperInvariant()}",
                MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.16f),
                MaterialTokens.Cyan));

            float fanRatio = era.IsMaxEra
                ? 1f
                : Mathf.Clamp01((float) (band.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
            string nextTransport = era.EraNumber switch
            {
                1 => "Tour Van",
                2 => "Tour Bus",
                3 => "Private Jet",
                _ => era.TransportName,
            };
            string leftFans = era.IsMaxEra
                ? $"Max Era ({era.TransportName})"
                : $"Fans to Era {era.EraNumber + 1} ({nextTransport})";
            string rightFans = era.IsMaxEra
                ? $"{band.TotalFans:N0} MAX"
                : $"{band.TotalFans:N0} / {era.NextEraMinFans:N0}";
            _fansBar.Bind(new ProgressBarProps(fanRatio, leftFans, rightFans));

            _splitCareer.Bind(new SplitCareerProps(arena, session));

            // Up Next Recommended Gig (2-column compact song preview)
            var nextGig = catalogGigs
                .FirstOrDefault(g => !g.IsWager && band.CurrentEra >= g.RequiredEra && !passedIds.Contains(g.Id))
                ?? catalogGigs.FirstOrDefault(g => band.CurrentEra >= g.RequiredEra)
                ?? catalogGigs.FirstOrDefault();

            _upNextWell.gameObject.SetActive(nextGig != null);
            if (nextGig == null)
            {
                return;
            }

            _nextGigId = nextGig.Id;
            _nextGigCampaignId = nextGig.CampaignId;

            _upNextKicker.text = $"UP NEXT {dot} {nextGig.CampaignName.ToUpperInvariant()}";
            _upNextTitle.text = nextGig.Name;
            _upNextReward.text = nextGig.ForgeTokenReward > 0
                ? $"+${nextGig.BonusCash:N0} {dot} +{nextGig.ForgeTokenReward} FT"
                : $"+${nextGig.BonusCash:N0} {dot} +{nextGig.BonusFans:N0} Fans";

            var slots = TourSessionManager.RollSlotsForGig(nextGig, out _);
            _upNextSongsGrid.DestroyChildren();

            var previewSlots = slots.Take(4).ToList();
            RectTransform? rowRt = null;
            for (int i = 0; i < previewSlots.Count; i++)
            {
                if (i % 2 == 0)
                {
                    rowRt = MaterialLayout.CreateChild(_upNextSongsGrid, $"SongRow_{i / 2}");
                    MaterialLayout.SetLayout(rowRt, height: 38f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(rowRt, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
                }

                var slot = previewSlots[i];
                string songName = slot.AssignedSong != null
                    ? slot.AssignedSong.Name
                    : slot.Rule.RequiredTitle ?? slot.Rule.Label;

                string statusLabel;
                Color statusCol;
                if (slot.AssignedSong != null)
                {
                    statusLabel = "READY";
                    statusCol = MaterialTokens.EmeraldBright;
                }
                else if (slot.InstalledButUnplayableForBand)
                {
                    statusLabel = "SWITCH";
                    statusCol = MaterialTokens.AmberSoft;
                }
                else
                {
                    statusLabel = "SWAP";
                    statusCol = MaterialTokens.CrimsonSoft;
                }

                var cell = MaterialLayout.CreatePanel(rowRt!, $"SongCell_{i}", MaterialTokens.BgTonal, radius: 9);
                MaterialLayout.SetLayout(cell, width: 100f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(cell, spacing: 10f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);

                var sTxt = MaterialLayout.CreateText(cell, songName, 14.5f, MaterialTokens.TextPrimary, FontWeight.SemiBold);
                MaterialLayout.SetLayout(sTxt, height: 22f, flexW: 1f, flexH: 0f);

                var stTxt = MaterialLayout.CreateText(cell, statusLabel, MaterialTokens.TypeFloor, statusCol, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(stTxt, height: 20f, flexW: 0f, flexH: 0f);
            }

            if (previewSlots.Count % 2 == 1 && rowRt != null)
            {
                var filler = MaterialLayout.CreateChild(rowRt, "EmptyCell");
                MaterialLayout.SetLayout(filler, width: 100f, flexW: 1f, flexH: 1f);
            }
        }

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta) => _modeSpine.MoveFocus(delta);
        protected override void OnFretGreen() => _modeSpine.ConfirmFocused();
        protected override void OnFretRed() => Back();
        protected override void OnFretYellow() => SwitchBand();
        protected override void OnFretBlue() => OpenAccountHub();
        protected override void OnFretOrange() => OpenGearShop();

        private void OnModeConfirmed(int index)
        {
            switch (index)
            {
                case 0: BandTour(); break;
                case 1: OpenOnlineLobby(); break;
                case 2: CareerList(); break;
                case 3: Practice(); break;
                case 4: Replays(); break;
            }
        }

        public void OpenOnlineLobby()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
            }
        }

        // Public API preserved for legacy Unity buttons / callers
        public void BandTour()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
            }
        }

        public void SwitchBand() => BandTour();

        public void OpenAccountHub()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            var account = CouchSessionService.GetActiveAccount();
            if (account != null)
            {
                AccountDialogs.ShowAchievementsDialog(account, onChanged: MarkDirty);
            }
            else
            {
                AccountDialogs.ShowCreateAccountDialog(_ => MarkDirty());
            }
        }

        public void OpenGearShop()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            var account = CouchSessionService.GetActiveAccount();
            if (account != null)
            {
                TourDialogs.ShowGearShopDialog(account, categoryFilter: null, onChanged: MarkDirty, returnToTour: false);
            }
            else
            {
                ToastManager.ToastWarning("Create or select a Player Account first.");
            }
        }

        public void CareerList()
        {
            var menu = MenuManager.Instance.PushMenu(MenuManager.Menu.CareerList, false);
            menu.gameObject.SetActive(true);
        }

        public void Practice()
        {
            var menu = MenuManager.Instance.PushMenu(MenuManager.Menu.MusicLibrary, false);
            MusicLibraryMenu.LibraryMode = MusicLibraryMode.Practice;
            menu.gameObject.SetActive(true);
        }

        public void Replays()
        {
            MenuManager.Instance.PushMenu(MenuManager.Menu.History);
        }

        public void Back()
        {
            MenuManager.Instance.PopMenu();
        }
    }
}
