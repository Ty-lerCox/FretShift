#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Helpers.Extensions;
using YARG.Menu;
using YARG.Menu.Persistent;
using YARG.UI.Material10Ft;

namespace YARG.Tour.UI
{
    /// <summary>
    /// FretShift AAA UI v3 Screen V3-02 ("Select Your Band"):
    /// Saved band roster list-detail with Warm Alabaster (#F6F3EC) 10-foot inverted focus pills,
    /// high-res golden theater showcase banner, Band Era/Fans/Gigs stat tiles, 4-member Split Career
    /// lineup cards, Studio Gold Enter Band Tour CTA, and inline Recent Runs drawer on Orange Fret.
    /// </summary>
    public sealed class BandSelectMenu : MaterialScreenBase
    {
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private SplitStageLayout _split = null!;
        private TextMeshProUGUI _listKickerTxt = null!;
        private StrumSpineList _bandSpine = null!;

        // Right Stage: Band Showcase Card
        private RectTransform _bandShowroomHost = null!;
        private SdfRoundedRawImage _bannerArt = null!;
        private TextMeshProUGUI _stageEyebrow = null!;
        private TextMeshProUGUI _stageBandName = null!;
        private TextMeshProUGUI _stageNextStopSub = null!;
        private BadgePill _clearedPill = null!;

        private TextMeshProUGUI _statEraVal = null!;
        private TextMeshProUGUI _statFansVal = null!;
        private TextMeshProUGUI _statGigsVal = null!;

        private EraTransportStepper _eraStepper = null!;
        private ProgressBar _fansBar = null!;
        private RosterChipGrid _rosterGrid = null!;
        private FretActionButton _heroCta = null!;
        private FretActionButton _renameBtn = null!;

        // Right Stage: Form a New Band Preview
        private RectTransform _createPreviewHost = null!;
        private FretActionButton _createPreviewCta = null!;

        // Right Stage: Recent Runs Drawer (toggled via Orange)
        private RectTransform _recentRunsHost = null!;
        private TextMeshProUGUI _recentRunsTitle = null!;
        private ScrollRect _recentRunsScroll = null!;

        private List<BandRecord> _bands = new();
        private Guid? _lastFocusedBandId;
        private bool _wasOnCreateRow;
        private bool _showingRecentRuns;

        protected override bool UseV3Native1080pCanvas => true;

        private BandRecord? FocusedBand
        {
            get
            {
                int idx = _bandSpine != null ? _bandSpine.FocusedIndex : 0;
                return idx >= 0 && idx < _bands.Count ? _bands[idx] : null;
            }
        }

        private bool IsCreateRowFocused => _bandSpine != null && _bandSpine.FocusedIndex == _bands.Count;

        protected override void OnScreenOpened()
        {
            _showingRecentRuns = false;
            _lastFocusedBandId = null;
            _wasOnCreateRow = false;
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 84f,
                ShowSubBar = false,
                FooterHeight = 58f,
                HorizontalPadding = 68f,
                BackdropTexture = V3AssetCache.GetTourArenaBackdrop(),
                BackdropAlpha = 0.24f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.05f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 68);
            _header.Mount(_shell.TopBarSlot);

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 580f,
                Gap = 38f,
                Padding = new RectOffset(68, 68, 10, 20),
                CenterLeftVertically = false,
                MountStageCard = false,
            });
            _split.Mount(_shell.BodySlot);

            var leftCol = MaterialLayout.CreateChild(_split.LeftSlot, "LeftListCol");
            MaterialLayout.SetLayout(leftCol, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftCol, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _listKickerTxt = MaterialLayout.CreateText(
                leftCol,
                "Saved Bands",
                13.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Bold,
                uppercase: true,
                allowOverflow: true);
            _listKickerTxt.characterSpacing = 1.1f;
            MaterialLayout.SetLayout(_listKickerTxt, height: 20f, flexW: 1f, flexH: 0f);

            _bandSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 98f,
                FocusedRowHeight = 108f,
                Spacing = 13f,
                TitleFontSize = 26f,
                FocusedTitleFontSize = 30f,
                SubtitleFontSize = 14.5f,
                RowRadius = 28,
                FocusedRowRadius = 32,
                RowPadX = 26,
                UnfocusedAlpha = 0.94f,
            });
            _bandSpine.Mount(leftCol);
            _bandSpine.SelectionChanged += _ =>
            {
                _lastFocusedBandId = FocusedBand?.Id;
                _wasOnCreateRow = IsCreateRowFocused;
                BindRightStage();
            };
            _bandSpine.ItemConfirmed += OnBandSpineConfirmed;

            var stageCard = MaterialLayout.CreateSdfSurface(
                _split.RightSlot,
                "BandShowcaseCard",
                MaterialTokens.SurfaceContainerLow,
                radius: 38f,
                shadowSoftness: 32f,
                shadowOffsetY: -16f,
                shadowAlpha: 0.48f);
            MaterialLayout.SetLayout(stageCard, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(stageCard, spacing: 0f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            MountBandShowroom(stageCard.rectTransform);
            MountCreatePreview(stageCard.rectTransform);
            MountRecentRunsView(stageCard.rectTransform);
        }

        private void MountBandShowroom(RectTransform stageRoot)
        {
            _bandShowroomHost = MaterialLayout.CreateChild(stageRoot, "BandShowroomHost");
            MaterialLayout.SetLayout(_bandShowroomHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_bandShowroomHost, spacing: 0f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Upper 248px Golden Theater Venue Banner
            var banner = MaterialLayout.CreateChild(_bandShowroomHost, "VenueBanner");
            MaterialLayout.SetLayout(banner, height: 248f, flexW: 1f, flexH: 0f);

            _bannerArt = MaterialLayout.CreateSdfArt(
                banner,
                "VenuePhoto",
                radius: 36f,
                texture: V3AssetCache.GetVenueCardTexture(2),
                shadowSoftness: 0f,
                shadowAlpha: 0f);
            MaterialLayout.Stretch(_bannerArt.rectTransform);

            var bannerScrim = MaterialLayout.CreateSdfSurface(
                banner,
                "BannerScrim",
                MaterialTokens.WithAlpha(MaterialTokens.Surface, 0.22f),
                radius: 36f,
                gradientEndColor: MaterialTokens.SurfaceContainerLow,
                horizontalGradient: false,
                raycastTarget: false);
            MaterialLayout.Stretch(bannerScrim.rectTransform);

            var bannerContent = MaterialLayout.CreateChild(banner, "BannerTextWrap");
            MaterialLayout.Stretch(bannerContent);
            MaterialLayout.AddVLayout(
                bannerContent,
                spacing: 6f,
                padding: new RectOffset(38, 38, 24, 24),
                align: TextAnchor.LowerLeft,
                expandWidth: true,
                expandHeight: false);

            MaterialLayout.CreateSpacer(bannerContent, flexH: true);

            var topRow = MaterialLayout.CreateChild(bannerContent, "BannerBottomRow");
            MaterialLayout.SetLayout(topRow, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topRow, spacing: 16f, align: TextAnchor.LowerLeft);

            var titleCol = MaterialLayout.CreateChild(topRow, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 4f, align: TextAnchor.LowerLeft, expandWidth: true, expandHeight: false);

            _stageEyebrow = MaterialLayout.CreateText(titleCol, string.Empty, 13.5f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _stageEyebrow.characterSpacing = 1.1f;
            MaterialLayout.SetLayout(_stageEyebrow, height: 18f, flexW: 1f, flexH: 0f);

            _stageBandName = MaterialLayout.CreateDisplayText(titleCol, string.Empty, 48f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_stageBandName, height: MaterialLayout.SafeLineHeight(48f), flexW: 1f, flexH: 0f);

            _stageNextStopSub = MaterialLayout.CreateText(titleCol, string.Empty, 16f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_stageNextStopSub, height: 22f, flexW: 1f, flexH: 0f);

            _clearedPill = new BadgePill(fontSize: 14.5f, padX: 16, padY: 8, radius: MaterialTokens.RadiusFullPill, weight: FontWeight.Bold);
            _clearedPill.Mount(topRow);

            // Lower Body
            var body = MaterialLayout.CreateChild(_bandShowroomHost, "ShowcaseBody");
            MaterialLayout.SetLayout(body, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(
                body,
                spacing: 18f,
                padding: new RectOffset(38, 38, 18, 30),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            // 3 Stat Tiles Row
            var statsRow = MaterialLayout.CreateChild(body, "StatsRow");
            MaterialLayout.SetLayout(statsRow, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(statsRow, spacing: 16f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            _statEraVal = MountStatTile(statsRow, "Current Transport", MaterialTokens.Primary);
            _statFansVal = MountStatTile(statsRow, "Total Fans", MaterialTokens.OnSurface);
            _statGigsVal = MountStatTile(statsRow, "Classic Tour Gigs", MaterialTokens.StageSage);

            _eraStepper = new EraTransportStepper();
            _eraStepper.Mount(body);

            _fansBar = new ProgressBar(barHeight: 11f, showCaptionRow: true);
            _fansBar.Mount(body);

            _rosterGrid = new RosterChipGrid();
            _rosterGrid.Mount(body);

            MaterialLayout.CreateSpacer(body, flexH: true);

            var ctaRow = MaterialLayout.CreateChild(body, "CtaRow");
            MaterialLayout.SetLayout(ctaRow, height: 62f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctaRow, spacing: 14f, align: TextAnchor.MiddleLeft);

            _heroCta = new FretActionButton(height: 62f, fontSize: 22f, padX: 30, expandWidth: true);
            _heroCta.Mount(ctaRow);

            _renameBtn = new FretActionButton(height: 62f, fontSize: 16f, padX: 26, expandWidth: false);
            _renameBtn.Mount(ctaRow);
            _renameBtn.Bind(new FretActionButtonProps("Rename Band", FretButtonVariant.SecondaryTonal, null, PromptRenameFocusedBand, "edit"));
        }

        private static TextMeshProUGUI MountStatTile(RectTransform parent, string label, Color valColor)
        {
            var tile = MaterialLayout.CreateSdfSurface(parent, $"Stat_{label}", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(tile, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(tile, spacing: 4f, padding: new RectOffset(20, 20, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var lbl = MaterialLayout.CreateText(tile, label, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(lbl, height: 18f, flexW: 1f, flexH: 0f);

            var val = MaterialLayout.CreateDisplayText(tile, "-", 25f, valColor, FontWeight.Heavy);
            MaterialLayout.SetLayout(val, height: MaterialLayout.SafeLineHeight(25f), flexW: 1f, flexH: 0f);
            return val;
        }

        private void MountCreatePreview(RectTransform stageRoot)
        {
            _createPreviewHost = MaterialLayout.CreateChild(stageRoot, "CreateBandPreview");
            MaterialLayout.SetLayout(_createPreviewHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(
                _createPreviewHost,
                spacing: 20f,
                padding: new RectOffset(48, 48, 40, 40),
                align: TextAnchor.MiddleCenter,
                expandWidth: true,
                expandHeight: false);
            _createPreviewHost.gameObject.SetActive(false);

            MaterialLayout.CreateSpacer(_createPreviewHost, flexH: true);

            var plusBadge = MaterialLayout.CreateSdfSurface(_createPreviewHost, "PlusIcon", MaterialTokens.PrimaryContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(plusBadge, width: 78f, height: 78f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusBadge, align: TextAnchor.MiddleCenter);
            if (MaterialLayout.CreateIcon(plusBadge, "add_circle", 38f, MaterialTokens.Primary) == null)
            {
                var plusTxt = MaterialLayout.CreateDisplayText(plusBadge, "+", 40f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(plusTxt, flexW: 1f, flexH: 1f);
            }

            var heading = MaterialLayout.CreateDisplayText(_createPreviewHost, "Form a New Band", 42f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(heading, height: MaterialLayout.SafeLineHeight(42f), flexW: 1f, flexH: 0f);

            var desc = MaterialLayout.CreateText(
                _createPreviewHost,
                "Launch a fresh Era 1 Band for a new couch co-op session or solo Real Guitar tour without resetting any player's personal Wallet, Achievements, or Badges.",
                17f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                TextAlignmentOptions.Center,
                wrap: true);
            MaterialLayout.SetLayout(desc, width: 640f, flexW: 0f, flexH: 0f);

            var perksRow = MaterialLayout.CreateChild(_createPreviewHost, "PerksRow");
            MaterialLayout.SetLayout(perksRow, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(perksRow, spacing: 12f, align: TextAnchor.MiddleCenter);

            var p1 = new BadgePill(14f, 16, 7, MaterialTokens.RadiusFullPill); p1.Mount(perksRow); p1.Bind(new BadgePillProps("Starts at Era 1 Garage", MaterialTokens.SurfaceContainer, MaterialTokens.OnSurface));
            var p2 = new BadgePill(14f, 16, 7, MaterialTokens.RadiusFullPill); p2.Mount(perksRow); p2.Bind(new BadgePillProps("Split Career Ready", MaterialTokens.PrimaryContainer, MaterialTokens.OnPrimaryContainer));
            var p3 = new BadgePill(14f, 16, 7, MaterialTokens.RadiusFullPill); p3.Mount(perksRow); p3.Bind(new BadgePillProps("Keeps Personal Wallet", MaterialTokens.TertiaryContainer, MaterialTokens.StageSage));

            MaterialLayout.CreateSpacer(_createPreviewHost, flexH: true);

            _createPreviewCta = new FretActionButton(height: 62f, fontSize: 22f, padX: 32, expandWidth: true);
            _createPreviewCta.Mount(_createPreviewHost);
            _createPreviewCta.Bind(new FretActionButtonProps(
                "Form New Band",
                FretButtonVariant.PrimaryCyan,
                null,
                PromptCreateBand,
                "add_circle"));
        }

        private void MountRecentRunsView(RectTransform stageRoot)
        {
            _recentRunsHost = MaterialLayout.CreateChild(stageRoot, "RecentRunsHost");
            MaterialLayout.SetLayout(_recentRunsHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(
                _recentRunsHost,
                spacing: 16f,
                padding: new RectOffset(38, 38, 30, 30),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);
            _recentRunsHost.gameObject.SetActive(false);

            var top = MaterialLayout.CreateChild(_recentRunsHost, "RunsTop");
            MaterialLayout.SetLayout(top, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 14f, align: TextAnchor.MiddleLeft);

            _recentRunsTitle = MaterialLayout.CreateDisplayText(top, "Recent Band Runs", 32f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_recentRunsTitle, height: MaterialLayout.SafeLineHeight(32f), flexW: 1f, flexH: 0f);

            var backBtn = new FretActionButton(height: 44f, fontSize: 15.5f, padX: 20);
            backBtn.Mount(top);
            backBtn.Bind(new FretActionButtonProps("Back to Showcase", FretButtonVariant.SecondaryTonal, null, () =>
            {
                _showingRecentRuns = false;
                BindRightStage();
                BindFooter();
            }));

            _recentRunsScroll = MaterialLayout.CreateVerticalScrollView(_recentRunsHost, "RunsScroll", spacing: 10f, padding: new RectOffset(0, 6, 4, 6));
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            string star = MaterialTokens.StarGlyph();
            var activeBand = CouchSessionService.GetActiveBand();
            Guid? prevFocusedBandId = _lastFocusedBandId;
            bool wasOnCreate = _wasOnCreateRow;

            _bands = AccountContainer.GetAllBands()
                .OrderByDescending(b => activeBand != null && b.Id == activeBand.Id)
                .ThenByDescending(b => b.TotalFans)
                .ThenBy(b => b.BandName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var catalogGigs = TourSessionManager.TourCatalog.Gigs;
            int totalGigs = Math.Max(1, catalogGigs.Count);

            _header.Bind(new TopHeaderProps
            {
                Title = "Select Your Band",
                TitleFontSize = 38f,
                LeftSubtitle = "Choose an active career roster or form a new band for tonight's session",
                RightPills = new[]
                {
                    new HeaderPillItem("+ Form New Band", MaterialTokens.Primary, MaterialTokens.SurfaceContainer, PromptCreateBand),
                },
                OnBackClick = () => MenuManager.Instance?.PopMenu(),
            });

            _listKickerTxt.text = $"Saved Bands {dot} {_bands.Count} Active {(_bands.Count == 1 ? "Career" : "Careers")}";

            var spineItems = new List<SpineRowProps>(_bands.Count + 1);
            foreach (var band in _bands)
            {
                var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
                var passedIds = AccountContainer.GetPassedGigIds(band.Id);
                int cleared = catalogGigs.Count(g => passedIds.Contains(g.Id));
                int memberCount = Math.Max(1, AccountContainer.GetBandMembers(band.Id).Count);
                bool isActive = activeBand != null && band.Id == activeBand.Id;

                spineItems.Add(new SpineRowProps
                {
                    Id = band.Id.ToString(),
                    Title = band.BandName,
                    Subtitle = $"Era {era.EraNumber} {dot} {memberCount} {(memberCount == 1 ? "Member" : "Members")} {dot} {FormatRelativeDate(band.LastPlayedAt)}",
                    EmblemText = MaterialTokens.BuildMonogram(band.BandName),
                    EmblemBg = isActive ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh,
                    EmblemTextColor = isActive ? MaterialTokens.OnPrimaryContainer : MaterialTokens.Primary,
                    RightCueText = isActive ? $"Active {dot} {cleared} {star}" : $"{cleared} {star}",
                    RightCueColor = MaterialTokens.Primary,
                });
            }

            spineItems.Add(new SpineRowProps
            {
                Id = "__create__",
                Title = "Form a New Band",
                Subtitle = "Start fresh with shared Tour progress & individual wallets",
                EmblemText = "+",
                EmblemBg = MaterialTokens.SurfaceContainer,
                EmblemTextColor = MaterialTokens.OnSurfaceVariant,
                IsCreateActionRow = true,
            });

            _bandSpine.Bind(spineItems);

            int targetIdx = 0;
            if (wasOnCreate)
            {
                targetIdx = spineItems.Count - 1;
            }
            else if (prevFocusedBandId.HasValue)
            {
                int found = _bands.FindIndex(b => b.Id == prevFocusedBandId.Value);
                targetIdx = found >= 0 ? found : 0;
            }
            else if (activeBand != null)
            {
                int found = _bands.FindIndex(b => b.Id == activeBand.Id);
                targetIdx = found >= 0 ? found : 0;
            }
            _bandSpine.SetFocusedIndex(targetIdx, notify: false, scrollToFocused: false);
            _lastFocusedBandId = FocusedBand?.Id;
            _wasOnCreateRow = IsCreateRowFocused;

            BindRightStage();
            BindFooter();
        }

        private void BindRightStage()
        {
            var band = FocusedBand;
            if (_showingRecentRuns && band != null)
            {
                _bandShowroomHost.gameObject.SetActive(false);
                _createPreviewHost.gameObject.SetActive(false);
                _recentRunsHost.gameObject.SetActive(true);
                BindRecentRuns(band);
                return;
            }

            _recentRunsHost.gameObject.SetActive(false);

            if (band == null)
            {
                _bandShowroomHost.gameObject.SetActive(false);
                _createPreviewHost.gameObject.SetActive(true);
                return;
            }

            _createPreviewHost.gameObject.SetActive(false);
            _bandShowroomHost.gameObject.SetActive(true);

            string dot = MaterialTokens.MidDot();
            var catalogGigs = TourSessionManager.TourCatalog.Gigs;
            int totalGigs = Math.Max(1, catalogGigs.Count);
            var passedIds = AccountContainer.GetPassedGigIds(band.Id);
            int cleared = catalogGigs.Count(g => passedIds.Contains(g.Id));
            var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);

            _bannerArt.texture = V3AssetCache.GetVenueCardTexture(era.EraNumber + 1) ?? V3AssetCache.GetTourArenaBackdrop();

            bool isActive = CouchSessionService.GetActiveBand()?.Id == band.Id;
            _stageEyebrow.text = isActive
                ? $"Active Band {dot} Era {era.EraNumber} {era.TransportName}"
                : $"Saved Band {dot} {FormatRelativeDate(band.LastPlayedAt)}";
            _stageBandName.text = band.BandName;

            var nextGig = catalogGigs
                .FirstOrDefault(g => !g.IsWager && band.CurrentEra >= g.RequiredEra && !passedIds.Contains(g.Id))
                ?? catalogGigs.FirstOrDefault();
            _stageNextStopSub.text = !string.IsNullOrWhiteSpace(band.ActiveTourId)
                ? $"Committed Tour Active {dot} Ready to Resume"
                : nextGig != null
                    ? $"Next Recommended Stop: {nextGig.Name} ({nextGig.CampaignName})"
                    : $"All {totalGigs} Classic Tour Gigs Ready";

            _clearedPill.Bind(new BadgePillProps(
                $"{cleared} / {totalGigs} Gigs Cleared",
                MaterialTokens.TertiaryContainer,
                MaterialTokens.StageSage));

            _statEraVal.text = $"Era {era.EraNumber} {dot} {era.TransportName}";
            _statFansVal.text = $"{band.TotalFans:N0}";
            _statGigsVal.text = $"{cleared} / {totalGigs} {MaterialTokens.StarGlyph()}";

            _eraStepper.Bind(era.EraNumber);

            float fanRatio = era.IsMaxEra
                ? 1f
                : Mathf.Clamp01((float) (band.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
            int pct = Mathf.RoundToInt(fanRatio * 100f);
            string nextTransport = era.EraNumber switch
            {
                1 => "Tour Van",
                2 => "Tour Bus",
                3 => "Private Jet",
                _ => era.TransportName,
            };
            string leftFans = era.IsMaxEra
                ? $"Max Era Unlocked ({era.TransportName})"
                : $"Fans to Era {era.EraNumber + 1} ({nextTransport})";
            string rightFans = era.IsMaxEra
                ? $"{band.TotalFans:N0} Max"
                : $"{band.TotalFans:N0} / {era.NextEraMinFans:N0} ({pct}%)";
            _fansBar.Bind(new ProgressBarProps(fanRatio, leftFans, rightFans, MaterialTokens.PrimaryGradientEnd, MaterialTokens.Primary));

            var members = AccountContainer.GetBandMembers(band.Id);
            var chipItems = new List<RosterChipItem>();
            Color[] memberAccents = { MaterialTokens.Primary, MaterialTokens.StageSage, MaterialTokens.Sky, MaterialTokens.OnPrimaryContainer };
            for (int i = 0; i < members.Count; i++)
            {
                var m = members[i];
                var badge = AccountContainer.GetEquippedBadge(m.AccountId);
                string role = !string.IsNullOrWhiteSpace(m.RoleLabel) ? m.RoleLabel : "Bandmate";
                string sub = badge != null ? $"{role} {dot} {badge.Name}" : role;
                chipItems.Add(new RosterChipItem(m.DisplayName, sub, memberAccents[i % memberAccents.Length]));
            }

            _rosterGrid.Bind(new RosterChipGridProps
            {
                HeaderLabel = $"Band Lineup {dot} Split Personal & Shared Career ({members.Count})",
                Members = chipItems,
            });

            var capturedBand = band;
            _heroCta.Bind(new FretActionButtonProps(
                "Enter Band Tour",
                FretButtonVariant.PrimaryCyan,
                null,
                () => ActivateBandAndEnterTour(capturedBand),
                "play_arrow"));
        }

        private void BindRecentRuns(BandRecord band)
        {
            string dot = MaterialTokens.MidDot();
            string star = MaterialTokens.StarGlyph();
            var runs = AccountContainer.GetRecentBandRuns(band.Id, limit: 24);
            _recentRunsTitle.text = $"{band.BandName} {dot} Recent Runs ({runs.Count})";

            _recentRunsScroll.content.DestroyChildren();

            if (runs.Count == 0)
            {
                var empty = MaterialLayout.CreateSdfSurface(_recentRunsScroll.content, "EmptyRuns", MaterialTokens.SurfaceContainer, radius: 18f).rectTransform;
                MaterialLayout.SetLayout(empty, height: 88f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(empty, padding: new RectOffset(22, 22, 0, 0), align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateText(empty, "No completed songs recorded for this Band yet. Jump into a Tour Gig or Quickplay!", 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.Center, wrap: true);
                return;
            }

            foreach (var run in runs)
            {
                var row = MaterialLayout.CreateSdfSurface(_recentRunsScroll.content, "RunRow", MaterialTokens.SurfaceContainer, radius: 18f).rectTransform;
                MaterialLayout.SetLayout(row, height: 58f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 14f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);

                var mode = (CareerTrackMode) run.TrackMode;
                var (tag, col) = mode switch
                {
                    CareerTrackMode.SessionPro => ("Session Pro", MaterialTokens.StageSage),
                    CareerTrackMode.Hybrid => ("Hybrid", MaterialTokens.Primary),
                    _ => ("Arena", MaterialTokens.OnPrimaryContainer),
                };

                var badge = new BadgePill(13f, 12, 4, MaterialTokens.RadiusFullPill);
                badge.Mount(row);
                badge.Bind(new BadgePillProps(tag, MaterialTokens.WithAlpha(col, 0.16f), col));

                var song = MaterialLayout.CreateText(row, run.SongName, 17f, MaterialTokens.OnSurface, FontWeight.Bold);
                MaterialLayout.SetLayout(song, height: 24f, flexW: 1f, flexH: 0f);

                string starStr = run.BandStars >= 6 ? $"Gold {star}" : $"{run.BandStars} {star}";
                var stTxt = MaterialLayout.CreateText(row, starStr, 15f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(stTxt, height: 22f, flexW: 0f, flexH: 0f);

                var fTxt = MaterialLayout.CreateText(row, $"+{run.FansEarned:N0} Fans", 15f, MaterialTokens.StageSage, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(fTxt, height: 22f, flexW: 0f, flexH: 0f);
            }
        }

        private void BindFooter()
        {
            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, _showingRecentRuns ? "Close Runs" : "Enter Band Tour", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Game Modes", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Form New Band", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Rename Band", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, _showingRecentRuns ? "Showcase" : "Recent Runs", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = "Individual XP & Personal Wallets stay linked to each member's Account",
            });
        }

        protected override void OnNavigateVertical(int delta)
        {
            if (_showingRecentRuns) return;
            _bandSpine.MoveFocus(delta);
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            if (_showingRecentRuns)
            {
                MaterialLayout.StepScrollRect(_recentRunsScroll, direction, fastModifier ? 260f : 104f);
                return true;
            }

            MaterialLayout.ResetHoverGuardForNewScreen();
            _bandSpine.MoveFocus(direction);
            return true;
        }

        protected override void OnFretGreen()
        {
            if (_showingRecentRuns)
            {
                _showingRecentRuns = false;
                BindRightStage();
                BindFooter();
                return;
            }

            _bandSpine.ConfirmFocused();
        }

        protected override void OnFretRed()
        {
            if (_showingRecentRuns)
            {
                _showingRecentRuns = false;
                BindRightStage();
                BindFooter();
                return;
            }

            base.OnFretRed();
        }

        protected override void OnFretYellow() => PromptCreateBand();
        protected override void OnFretBlue() => PromptRenameFocusedBand();
        protected override void OnFretOrange()
        {
            if (FocusedBand == null) return;
            _showingRecentRuns = !_showingRecentRuns;
            BindRightStage();
            BindFooter();
        }

        private void OnBandSpineConfirmed(int index)
        {
            if (index >= 0 && index < _bands.Count)
            {
                ActivateBandAndEnterTour(_bands[index]);
            }
            else
            {
                PromptCreateBand();
            }
        }

        private void ActivateBandAndEnterTour(BandRecord band)
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Currently following the Online Host's Band - disconnect to run your own Band Tour.");
                if (MenuManager.Instance != null)
                {
                    MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                }
                return;
            }

            var active = CouchSessionService.GetActiveBand();
            if (active == null || active.Id != band.Id)
            {
                CouchSessionService.SetActiveBand(band.Id);
                ToastManager.ToastSuccess($"Active Band: {band.BandName}");
                if (YARG.Online.OnlineSessionManager.IsHost)
                {
                    YARG.Online.OnlineSessionManager.RefreshHostBandSnapshot();
                }
            }

            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
            }
        }

        private void PromptCreateBand()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            Guid founder = CouchSessionService.GetActiveAccountId();
            Guid? founderNullable = founder != Guid.Empty ? founder : null;

            AccountDialogs.ShowCreateBandDialog(founderNullable, _ =>
            {
                _showingRecentRuns = false;
                MarkDirty();
            });
        }

        private void PromptRenameFocusedBand()
        {
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            var target = FocusedBand ?? CouchSessionService.GetActiveBand();
            if (target == null)
            {
                ToastManager.ToastWarning("Create a Band first before renaming.");
                return;
            }

            AccountDialogs.ShowRenameBandDialog(target, MarkDirty);
        }

        private static string FormatRelativeDate(DateTime utcTime)
        {
            if (utcTime <= DateTime.MinValue.AddYears(1)) return "New Band";
            var span = DateTime.UtcNow - utcTime;
            if (span.TotalHours < 24) return "Last Played Today";
            if (span.TotalDays < 2) return "Played Yesterday";
            if (span.TotalDays < 30) return $"Played {(int) span.TotalDays}d Ago";
            return utcTime.ToLocalTime().ToString("MMM d");
        }
    }
}
