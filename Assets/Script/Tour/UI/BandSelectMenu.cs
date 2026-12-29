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
    /// 10-Foot Guitar Material Screen 02B ("Select Your Band"):
    /// Replaces the old 2x2 grid with a pure 1D Strum Left Band Spine + 65% Band Showroom Stage
    /// (4-Era Transport Ladder, Fans Progress, Split Career Duo, 4-Column Band Roster, Hero Enter CTA,
    /// plus inline Recent Runs view on Orange).
    /// </summary>
    public sealed class BandSelectMenu : MaterialScreenBase
    {
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private SplitStageLayout _split = null!;
        private StrumSpineList _bandSpine = null!;

        // Right Stage: Band Showroom Content
        private RectTransform _bandShowroomHost = null!;
        private TextMeshProUGUI _stageEyebrow = null!;
        private TextMeshProUGUI _stageBandName = null!;
        private BadgePill _clearedPill = null!;
        private EraTransportStepper _eraStepper = null!;
        private ProgressBar _fansBar = null!;
        private SplitCareerDuo _splitCareer = null!;
        private RosterChipGrid _rosterGrid = null!;
        private FretActionButton _heroCta = null!;

        // Right Stage: Create New Band Preview Content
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
                TopBarHeight = 74f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 40f,
                CyanGlowAlpha = 0.13f,
                GoldGlowAlpha = 0.03f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 40);
            _header.Mount(_shell.TopBarSlot);

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 470f,
                Gap = 32f,
                Padding = new RectOffset(40, 40, 4, 20),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(34, 34, 28, 28),
                StageSpacing = 16f,
                StageRadius = 24,
            });
            _split.Mount(_shell.BodySlot);

            _bandSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 114f,
                Spacing = 12f,
                TitleFontSize = 27f,
                SubtitleFontSize = 14.5f,
                RowRadius = 16,
                RowPadX = 22,
                UnfocusedAlpha = 0.70f,
            });
            _bandSpine.Mount(_split.LeftSlot);
            _bandSpine.SelectionChanged += _ =>
            {
                _lastFocusedBandId = FocusedBand?.Id;
                _wasOnCreateRow = IsCreateRowFocused;
                BindRightStage();
            };
            _bandSpine.ItemConfirmed += OnBandSpineConfirmed;

            MountBandShowroom(_split.StageCard!.Root);
            MountCreatePreview(_split.StageCard!.Root);
            MountRecentRunsView(_split.StageCard!.Root);
        }

        private void MountBandShowroom(RectTransform stageRoot)
        {
            _bandShowroomHost = MaterialLayout.CreateChild(stageRoot, "BandShowroomHost");
            MaterialLayout.SetLayout(_bandShowroomHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_bandShowroomHost, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Top: Selected Band Eyebrow + Hero Name + Gigs Cleared Pill
            var topRow = MaterialLayout.CreateChild(_bandShowroomHost, "StageTop");
            MaterialLayout.SetLayout(topRow, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topRow, spacing: 16f, align: TextAnchor.UpperLeft);

            var titleCol = MaterialLayout.CreateChild(topRow, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 4f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _stageEyebrow = MaterialLayout.CreateText(titleCol, string.Empty, MaterialTokens.TypeFloor, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _stageEyebrow.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_stageEyebrow, height: 18f, flexW: 1f, flexH: 0f);

            _stageBandName = MaterialLayout.CreateText(titleCol, string.Empty, 48f, MaterialTokens.TextPrimary, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            _stageBandName.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(_stageBandName, height: MaterialLayout.SafeLineHeight(48f), flexW: 1f, flexH: 0f);

            _clearedPill = new BadgePill(fontSize: 14.5f, padX: 15, padY: 7, radius: 17, weight: FontWeight.Heavy);
            _clearedPill.Mount(topRow);

            // 4-Era Transport Ladder
            _eraStepper = new EraTransportStepper();
            _eraStepper.Mount(_bandShowroomHost);

            // Fans Progress
            _fansBar = new ProgressBar(barHeight: 10f, showCaptionRow: true);
            _fansBar.Mount(_bandShowroomHost);

            // Split Career Duo
            _splitCareer = new SplitCareerDuo(valueFontSize: 25f);
            _splitCareer.Mount(_bandShowroomHost);

            // Band Roster 4-Column Chip Grid
            _rosterGrid = new RosterChipGrid();
            _rosterGrid.Mount(_bandShowroomHost);

            MaterialLayout.CreateSpacer(_bandShowroomHost, flexH: true);

            // Hero Full-Width Cyan CTA
            _heroCta = new FretActionButton(height: 58f, fontSize: 27f, padX: 28, expandWidth: true);
            _heroCta.Mount(_bandShowroomHost);
        }

        private void MountCreatePreview(RectTransform stageRoot)
        {
            _createPreviewHost = MaterialLayout.CreateChild(stageRoot, "CreateBandPreview");
            MaterialLayout.SetLayout(_createPreviewHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_createPreviewHost, spacing: 18f, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);
            _createPreviewHost.gameObject.SetActive(false);

            MaterialLayout.CreateSpacer(_createPreviewHost, flexH: true);

            var plusBadge = MaterialLayout.CreatePanel(_createPreviewHost, "PlusIcon", MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.16f), radius: 34);
            MaterialLayout.SetLayout(plusBadge, width: 68f, height: 68f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusBadge, align: TextAnchor.MiddleCenter);
            var plusTxt = MaterialLayout.CreateText(plusBadge, "+", 40f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(plusTxt, height: 48f, flexW: 0f, flexH: 0f);

            var heading = MaterialLayout.CreateText(_createPreviewHost, "START A NEW GARAGE CREW", 36f, MaterialTokens.TextPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(heading, height: MaterialLayout.SafeLineHeight(36f), flexW: 1f, flexH: 0f);

            var desc = MaterialLayout.CreateText(
                _createPreviewHost,
                "Launch a fresh Era 1 Band for a new couch co-op session or solo Real Guitar tour without resetting any player's personal Cash, Achievements, or Badges.",
                16f,
                MaterialTokens.TextSecondary,
                FontWeight.Regular,
                TextAlignmentOptions.Center,
                wrap: true);
            MaterialLayout.SetLayout(desc, width: 580f, flexW: 0f, flexH: 0f);

            var perksRow = MaterialLayout.CreateChild(_createPreviewHost, "PerksRow");
            MaterialLayout.SetLayout(perksRow, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(perksRow, spacing: 10f, align: TextAnchor.MiddleCenter);

            var p1 = new BadgePill(13.5f, 14, 6, 14); p1.Mount(perksRow); p1.Bind(new BadgePillProps("STARTS: ERA 1 GARAGE", MaterialTokens.BgWell, MaterialTokens.TextLight));
            var p2 = new BadgePill(13.5f, 14, 6, 14); p2.Mount(perksRow); p2.Bind(new BadgePillProps("SPLIT CAREER READY", MaterialTokens.BgWell, MaterialTokens.Cyan));
            var p3 = new BadgePill(13.5f, 14, 6, 14); p3.Mount(perksRow); p3.Bind(new BadgePillProps("KEEPS PERSONAL WALLET", MaterialTokens.BgWell, MaterialTokens.EmeraldBright));

            MaterialLayout.CreateSpacer(_createPreviewHost, flexH: true);

            _createPreviewCta = new FretActionButton(height: 58f, fontSize: 27f, padX: 28, expandWidth: true);
            _createPreviewCta.Mount(_createPreviewHost);
            _createPreviewCta.Bind(new FretActionButtonProps(
                "CREATE NEW BAND",
                FretButtonVariant.PrimaryCyan,
                MaterialTokens.Emerald,
                PromptCreateBand));
        }

        private void MountRecentRunsView(RectTransform stageRoot)
        {
            _recentRunsHost = MaterialLayout.CreateChild(stageRoot, "RecentRunsHost");
            MaterialLayout.SetLayout(_recentRunsHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_recentRunsHost, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _recentRunsHost.gameObject.SetActive(false);

            var top = MaterialLayout.CreateChild(_recentRunsHost, "RunsTop");
            MaterialLayout.SetLayout(top, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 12f, align: TextAnchor.MiddleLeft);

            _recentRunsTitle = MaterialLayout.CreateText(top, "RECENT BAND RUNS", 30f, MaterialTokens.TextPrimary, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_recentRunsTitle, height: MaterialLayout.SafeLineHeight(30f), flexW: 1f, flexH: 0f);

            var backBtn = new FretActionButton(height: 38f, fontSize: 15f, padX: 16);
            backBtn.Mount(top);
            backBtn.Bind(new FretActionButtonProps("SHOWROOM", FretButtonVariant.SecondaryTonal, MaterialTokens.Crimson, () =>
            {
                _showingRecentRuns = false;
                BindRightStage();
                BindFooter();
            }));

            _recentRunsScroll = MaterialLayout.CreateVerticalScrollView(_recentRunsHost, "RunsScroll", spacing: 8f, padding: new RectOffset(0, 4, 2, 4));
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            var activeBand = CouchSessionService.GetActiveBand();
            Guid? prevFocusedBandId = _lastFocusedBandId;
            bool wasOnCreate = _wasOnCreateRow;

            // Keep the active band pinned at the top of the 1D spine for immediate 10-foot clarity
            _bands = AccountContainer.GetAllBands()
                .OrderByDescending(b => activeBand != null && b.Id == activeBand.Id)
                .ThenByDescending(b => b.TotalFans)
                .ThenBy(b => b.BandName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var catalogGigs = TourSessionManager.TourCatalog.Gigs;
            int totalGigs = Math.Max(1, catalogGigs.Count);

            // 1. Header
            _header.Bind(new TopHeaderProps
            {
                Title = "SELECT YOUR BAND",
                TitleFontSize = 40f,
                RightSubtitle = $"Bands own Tour Maps, Fans & Eras {dot} Accounts keep personal Cash & Badges",
            });

            // 2. Left 1D Strum Spine (Bands + Create New Band Row)
            var spineItems = new List<SpineRowProps>(_bands.Count + 1);
            foreach (var band in _bands)
            {
                var era = SplitCareerCalculator.GetEraForFans(band.TotalFans);
                var passedIds = AccountContainer.GetPassedGigIds(band.Id);
                int cleared = catalogGigs.Count(g => passedIds.Contains(g.Id));
                bool isActive = activeBand != null && band.Id == activeBand.Id;

                Color embBg = isActive
                    ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.22f)
                    : era.EraNumber >= 3
                        ? MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.18f)
                        : new Color(148f / 255f, 163f / 255f, 184f / 255f, 0.16f);
                Color embCol = isActive ? MaterialTokens.Cyan : era.EraNumber >= 3 ? MaterialTokens.Gold : MaterialTokens.Hex("#CBD5E1");

                string pillText = isActive ? "ACTIVE" : era.EraNumber >= 3 ? "WAGERS" : "SOLO / CO-OP";
                Color pillBg = isActive
                    ? MaterialTokens.Cyan
                    : era.EraNumber >= 3
                        ? MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.16f)
                        : new Color(1f, 1f, 1f, 0.08f);
                Color pillTxtCol = isActive ? MaterialTokens.CyanDarkText : era.EraNumber >= 3 ? MaterialTokens.Gold : MaterialTokens.Hex("#CBD5E1");

                spineItems.Add(new SpineRowProps
                {
                    Id = band.Id.ToString(),
                    Title = band.BandName,
                    Subtitle = $"Era {era.EraNumber} {dot} {era.TransportName} {dot} {cleared} / {totalGigs} Gigs",
                    EmblemText = MaterialTokens.BuildMonogram(band.BandName),
                    EmblemBg = embBg,
                    EmblemTextColor = embCol,
                    RightCueText = pillText,
                    RightCueColor = pillTxtCol,
                    RightCueBg = pillBg,
                });
            }

            spineItems.Add(new SpineRowProps
            {
                Id = "__create__",
                Title = "CREATE NEW BAND",
                Subtitle = $"Fresh Era 1 Garage Crew {dot} Keeps Cash",
                EmblemText = "+",
                EmblemBg = new Color(1f, 1f, 1f, 0.06f),
                EmblemTextColor = MaterialTokens.Cyan,
                RightCueText = "NEW",
                RightCueColor = MaterialTokens.Cyan,
                RightCueBg = MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.14f),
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

            // 3. Right Showroom Stage + Footer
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
            var arena = SplitCareerCalculator.GetArenaRank(band.ArenaXp);
            var session = SplitCareerCalculator.GetSessionProRank(band.SessionProXp);

            _stageEyebrow.text = $"SELECTED BAND {dot} {FormatRelativeDate(band.LastPlayedAt).ToUpperInvariant()}";
            _stageBandName.text = band.BandName;
            _clearedPill.Bind(new BadgePillProps(
                $"{cleared} / {totalGigs} GIGS CLEARED",
                MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.16f),
                MaterialTokens.EmeraldBright));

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
                : $"Fans Progress to Era {era.EraNumber + 1} ({nextTransport})";
            string rightFans = era.IsMaxEra
                ? $"{band.TotalFans:N0} MAX"
                : $"{band.TotalFans:N0} / {era.NextEraMinFans:N0} ({pct}%)";
            _fansBar.Bind(new ProgressBarProps(fanRatio, leftFans, rightFans));

            _splitCareer.Bind(new SplitCareerProps(arena, session));

            // Band Roster 4-Column Chip Grid
            var members = AccountContainer.GetBandMembers(band.Id);
            var chipItems = new List<RosterChipItem>();
            Color[] memberAccents = { MaterialTokens.EmeraldMint, MaterialTokens.Gold, MaterialTokens.Cyan, MaterialTokens.SkySoft };
            for (int i = 0; i < members.Count; i++)
            {
                var m = members[i];
                var badge = AccountContainer.GetEquippedBadge(m.AccountId);
                string role = !string.IsNullOrWhiteSpace(m.RoleLabel) ? m.RoleLabel : "Member";
                string sub = badge != null ? $"{role} {dot} {badge.Name}" : role;
                chipItems.Add(new RosterChipItem(m.DisplayName, sub, memberAccents[i % memberAccents.Length]));
            }

            string rosterHeader = members.Count == 1 ? "BAND ROSTER (1 MEMBER)" : $"BAND ROSTER ({members.Count} MEMBERS)";
            _rosterGrid.Bind(new RosterChipGridProps
            {
                HeaderLabel = rosterHeader,
                Members = chipItems,
            });

            var capturedBand = band;
            _heroCta.Bind(new FretActionButtonProps(
                "ENTER BAND TOUR",
                FretButtonVariant.PrimaryCyan,
                MaterialTokens.Emerald,
                () => ActivateBandAndEnterTour(capturedBand)));
        }

        private void BindRecentRuns(BandRecord band)
        {
            string dot = MaterialTokens.MidDot();
            string star = MaterialTokens.StarGlyph();
            var runs = AccountContainer.GetRecentBandRuns(band.Id, limit: 24);
            _recentRunsTitle.text = $"{band.BandName} {dot} RECENT RUNS ({runs.Count})";

            _recentRunsScroll.content.DestroyChildren();

            if (runs.Count == 0)
            {
                var empty = MaterialLayout.CreatePanel(_recentRunsScroll.content, "EmptyRuns", MaterialTokens.BgWell, radius: 12);
                MaterialLayout.SetLayout(empty, height: 84f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(empty, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateText(empty, "No completed songs recorded for this Band yet. Jump into a Tour Gig or Quickplay!", 15f, MaterialTokens.TextSecondary, FontWeight.Medium, TextAlignmentOptions.Center, wrap: true);
                return;
            }

            foreach (var run in runs)
            {
                var row = MaterialLayout.CreatePanel(_recentRunsScroll.content, "RunRow", MaterialTokens.BgWell, radius: 11);
                MaterialLayout.SetLayout(row, height: 52f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 12f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

                var mode = (CareerTrackMode) run.TrackMode;
                var (tag, col) = mode switch
                {
                    CareerTrackMode.SessionPro => ("SESSION PRO", MaterialTokens.EmeraldMint),
                    CareerTrackMode.Hybrid => ("HYBRID", MaterialTokens.Gold),
                    _ => ("ARENA", MaterialTokens.Cyan),
                };

                var badge = new BadgePill(13f, 10, 4, 8);
                badge.Mount(row);
                badge.Bind(new BadgePillProps(tag, MaterialTokens.WithAlpha(col, 0.16f), col));

                var song = MaterialLayout.CreateText(row, run.SongName, 16f, MaterialTokens.TextPrimary, FontWeight.Bold);
                MaterialLayout.SetLayout(song, height: 24f, flexW: 1f, flexH: 0f);

                string starStr = run.BandStars >= 6 ? $"GOLD {star}" : $"{run.BandStars}{star}";
                var stTxt = MaterialLayout.CreateText(row, starStr, 14f, MaterialTokens.Gold, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(stTxt, height: 20f, flexW: 0f, flexH: 0f);

                var fTxt = MaterialLayout.CreateText(row, $"+{run.FansEarned:N0} Fans", 14f, MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(fTxt, height: 20f, flexW: 0f, flexH: 0f);
            }
        }

        private void BindFooter()
        {
            string dot = MaterialTokens.MidDot();
            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, _showingRecentRuns ? "Close Runs" : "Open Band Tour", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Back", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Create New Band", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Rename Band", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, _showingRecentRuns ? "Showroom" : "Recent Runs", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        // ---- Locked 5-Fret Actions ----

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
                ToastManager.ToastInformation("Currently following the Online Host's Band — disconnect to run your own Band Tour.");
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
            if (span.TotalHours < 24) return "Played Today";
            if (span.TotalDays < 2) return "Yesterday";
            if (span.TotalDays < 30) return $"{(int) span.TotalDays}d Ago";
            return utcTime.ToLocalTime().ToString("MMM d");
        }
    }
}
