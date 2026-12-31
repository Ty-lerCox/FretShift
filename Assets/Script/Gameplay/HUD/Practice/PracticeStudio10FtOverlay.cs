#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Assets.Script.Helpers;
using YARG.Core.Chart;
using YARG.Core.Chart.RealGuitar;
using YARG.Core.Song;
using YARG.Helpers.Extensions;
using YARG.Player;
using YARG.Settings;
using YARG.Song;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    /// <summary>
    /// FretShift AAA UI v3 Screen V3-12 ("Practice Studio &amp; Real Guitar Drill"):
    /// Full-screen M3 Expressive Practice Studio overlay mounted over <c>PauseMenuManager.Menu.SelectSections</c>
    /// (and standalone QA previews), featuring horizontal Song Section Loop selector with Warm Alabaster
    /// (#F6F3EC) inverted focus, pitch-preserved Speed slider + quick presets, live Real Guitar Monitor
    /// toggle, tactile 6-string fretboard tab preview, and Start Section Loop Studio Gold CTA.
    /// </summary>
    public sealed class PracticeStudio10FtOverlay : MaterialScreenBase
    {
        private static readonly float[] SpeedPresets = { 0.60f, 0.75f, 0.85f, 0.95f, 1.00f };

        private CancellationTokenSource? _albumCts;
        private bool _suppressSlider;
        private bool _autoRampOnCleanPass = true;

        private readonly List<(string Name, double StartTime, double EndTime)> _displaySections = new();
        private List<Section> _liveSections = new();
        private int _startSecIdx;
        private int _endSecIdx;
        private int _cursorSecIdx;
        private bool _pickingEndSection;

        private MaterialScreenShell _shell = null!;

        // Top Bar
        private SdfRoundedRawImage _songArt = null!;
        private TextMeshProUGUI _songTitleTxt = null!;
        private TextMeshProUGUI _songSubTxt = null!;
        private BadgePill _capoBadgePill = null!;

        // Timeline Section Loop Bar
        private TextMeshProUGUI _timelineMetaTxt = null!;
        private SdfRoundedImage _setAbTogglePill = null!;
        private TextMeshProUGUI _setAbToggleTxt = null!;
        private RectTransform _sectionsBarHost = null!;

        // Left Tempo & Loop Controls
        private TextMeshProUGUI _speedValTxt = null!;
        private Slider _speedSlider = null!;
        private RectTransform _speedPresetsHost = null!;
        private RectTransform _autoRampSwitchHost = null!;
        private RectTransform _monitorSwitchHost = null!;
        private FretActionButton _startLoopCta = null!;

        // Right 6-String Fretboard Drill Stage
        private TextMeshProUGUI _drillTitleTxt = null!;
        private BadgePill _drillBestPill = null!;
        private RectTransform _fretboardHost = null!;
        private TextMeshProUGUI _metricTempoVal = null!;
        private TextMeshProUGUI _metricSpanVal = null!;
        private TextMeshProUGUI _metricGoalVal = null!;

        public PauseMenuManager? Manager { get; set; }
        public GameManager? GameplayManager { get; set; }

        protected override int SortingOrder => 142;
        protected override bool UseV3Native1080pCanvas => true;

        protected override void OnScreenOpened()
        {
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = new CancellationTokenSource();

            _pickingEndSection = false;
            LoadChartSections();
        }

        protected override void OnScreenClosed()
        {
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = null;
        }

        private void LoadChartSections()
        {
            _displaySections.Clear();
            _liveSections.Clear();

            if (GameplayManager?.Chart?.Sections != null && GameplayManager.Chart.Sections.Count > 0)
            {
                _liveSections = GameplayManager.Chart.Sections.ToList();
                foreach (var s in _liveSections)
                {
                    _displaySections.Add((PracticeSectionHelper.ParseSectionName(s.Name), s.Time, s.TimeEnd));
                }
            }
            else
            {
                var secMenu = Manager != null ? Manager.GetComponentInChildren<PracticeSectionMenu>(true) : null;
                if (secMenu != null && secMenu.Sections != null && secMenu.Sections.Count > 0)
                {
                    _liveSections = secMenu.Sections.ToList();
                    foreach (var s in _liveSections)
                    {
                        _displaySections.Add((PracticeSectionHelper.ParseSectionName(s.Name), s.Time, s.TimeEnd));
                    }
                }
                else
                {
                    var song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
                    if (song != null)
                    {
                        try
                        {
                            var chart = song.LoadChart();
                            if (chart?.Sections != null && chart.Sections.Count > 0)
                            {
                                _liveSections = chart.Sections.ToList();
                                foreach (var s in _liveSections)
                                {
                                    _displaySections.Add((PracticeSectionHelper.ParseSectionName(s.Name), s.Time, s.TimeEnd));
                                }
                            }
                        }
                        catch
                        {
                            // Fall through to clean representative sections
                        }
                    }
                }
            }

            if (_displaySections.Count == 0 || (_displaySections.Count == 1 && Manager == null))
            {
                _displaySections.Clear();
                _displaySections.Add(("Intro Riff", 0, 34));
                _displaySections.Add(("Verse 1", 34, 72));
                _displaySections.Add(("Chorus 1", 72, 138));
                _displaySections.Add(("Bridge", 138, 174));
                _displaySections.Add(("Guitar Solo", 174, 222));
                _displaySections.Add(("Final Chorus", 222, 270));
            }

            if (GameplayManager?.PracticeManager != null &&
                GameplayManager.PracticeManager.HasSelectedSection &&
                _displaySections.Count > 0)
            {
                _startSecIdx = Mathf.Clamp(GameplayManager.PracticeManager.SelectedStartSectionIndex, 0, _displaySections.Count - 1);
                _endSecIdx = Mathf.Clamp(GameplayManager.PracticeManager.SelectedEndSectionIndex, _startSecIdx, _displaySections.Count - 1);
                _cursorSecIdx = _startSecIdx;
                return;
            }

            int soloIdx = _displaySections.FindIndex(s => s.Name.IndexOf("Solo", StringComparison.OrdinalIgnoreCase) >= 0);
            _cursorSecIdx = soloIdx >= 0 ? soloIdx : 0;
            _startSecIdx = _cursorSecIdx;
            _endSecIdx = _cursorSecIdx;
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 92f,
                ShowSubBar = false,
                FooterHeight = 56f,
                HorizontalPadding = 64f,
                BackdropTexture = V3AssetCache.GetGearShopStudioBackdrop(),
                BackdropAlpha = 0.22f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.05f,
            });
            _shell.Mount(host);

            BuildTopBar(_shell.TopBarSlot);

            MaterialLayout.AddVLayout(
                _shell.BodySlot,
                spacing: 20f,
                padding: new RectOffset(64, 64, 6, 16),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            BuildSectionTimelineCard(_shell.BodySlot);
            BuildMainSplit(_shell.BodySlot);
        }

        private void BuildTopBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "PracticeTopBar");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 18f, padding: new RectOffset(64, 64, 12, 4), align: TextAnchor.MiddleLeft);

            var backBtn = MaterialLayout.CreateSdfPill(bar, "BackBtn", MaterialTokens.SurfaceContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(backBtn, width: 48f, height: 48f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(backBtn, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(backBtn, "arrow_back", 22f, MaterialTokens.OnSurface);
            MaterialLayout.MakeInteractive(backBtn, OnFretRed);

            var songChip = MaterialLayout.CreateSdfSurface(bar, "SongChip", MaterialTokens.SurfaceContainerLow, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(songChip, height: 74f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(songChip, spacing: 16f, padding: new RectOffset(10, 24, 9, 9), align: TextAnchor.MiddleLeft);

            _songArt = MaterialLayout.CreateSdfArt(songChip, "Art", radius: 14f, texture: V3AssetCache.GetFallbackAlbumTexture());
            MaterialLayout.SetLayout(_songArt, width: 56f, height: 56f, flexW: 0f, flexH: 0f);

            var titleCol = MaterialLayout.CreateChild(songChip, "Text");
            MaterialLayout.SetLayout(titleCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            _songTitleTxt = MaterialLayout.CreateDisplayText(titleCol, "Practice Studio", 26f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_songTitleTxt, height: 32f, flexW: 0f, flexH: 0f);

            _songSubTxt = MaterialLayout.CreateText(titleCol, "Real Guitar 22 · Section Loop & Tab Drill", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(_songSubTxt, height: 20f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            _capoBadgePill = new BadgePill(14.5f, 20, 10, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            _capoBadgePill.Mount(bar);

            var labPill = MaterialLayout.CreateSdfPill(bar, "PracticeCapoLabPill", MaterialTokens.PrimaryContainer, borderColor: MaterialTokens.PrimarySubtleRing, borderThickness: 1f, raycastTarget: true);
            MaterialLayout.SetLayout(labPill, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(labPill, spacing: 6f, padding: new RectOffset(16, 18, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(labPill.rectTransform, "tune", 16f, MaterialTokens.Primary);
            var labTxt = MaterialLayout.CreateText(labPill.rectTransform, "60s Capo Lab", 13.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(labTxt, height: 20f);
            MaterialLayout.MakeInteractive(labPill.rectTransform, () => RealGuitarCapoLab10FtOverlay.Show(4, 0, RefreshScreen));
        }

        private void BuildSectionTimelineCard(RectTransform parent)
        {
            var card = MaterialLayout.CreateSdfSurface(parent, "TimelineCard", MaterialTokens.SurfaceContainerLow, radius: 30f).rectTransform;
            MaterialLayout.SetLayout(card, height: 150f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 14f, padding: new RectOffset(28, 28, 20, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var head = MaterialLayout.CreateChild(card, "Head");
            MaterialLayout.SetLayout(head, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(head, spacing: 12f, align: TextAnchor.MiddleLeft);

            var title = MaterialLayout.CreateDisplayText(head, "Select Song Section Range (Set A / B)", 22f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(title, height: 28f, flexW: 1f, flexH: 0f);

            _timelineMetaTxt = MaterialLayout.CreateText(head, string.Empty, 14.5f, MaterialTokens.Primary, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_timelineMetaTxt, height: 22f, flexW: 0f, flexH: 0f);

            _setAbTogglePill = MaterialLayout.CreateSdfPill(
                head,
                "SetAbRangePill",
                MaterialTokens.SurfaceContainerHigh,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1f,
                raycastTarget: true);
            MaterialLayout.SetLayout(_setAbTogglePill, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_setAbTogglePill, spacing: 6f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _setAbToggleTxt = MaterialLayout.CreateText(
                _setAbTogglePill.rectTransform,
                "B · Set A / B",
                13f,
                MaterialTokens.OnSurface,
                FontWeight.Bold,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.SetLayout(_setAbToggleTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_setAbTogglePill.rectTransform, ToggleSetAbRangeMode);

            _sectionsBarHost = MaterialLayout.CreateChild(card, "SectionsBar");
            MaterialLayout.SetLayout(_sectionsBarHost, height: 68f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_sectionsBarHost, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
        }

        private void BuildMainSplit(RectTransform parent)
        {
            var grid = MaterialLayout.CreateChild(parent, "PracticeMainGrid");
            MaterialLayout.SetLayout(grid, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(grid, spacing: 26f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            // Left Card: Loop & Tempo Controls (548px)
            var left = MaterialLayout.CreateSdfSurface(grid, "LoopControlsCard", MaterialTokens.SurfaceContainerLow, radius: 34f).rectTransform;
            MaterialLayout.SetLayout(left, width: 548f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(left, spacing: 16f, padding: new RectOffset(30, 30, 26, 26), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var lHead = MaterialLayout.CreateDisplayText(left, "Loop & Tempo Controls", 26f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(lHead, height: 34f, flexW: 1f, flexH: 0f);

            // Speed Slider Box
            var slBox = MaterialLayout.CreateSdfSurface(left, "SpeedSliderBox", MaterialTokens.SurfaceContainer, radius: 24f).rectTransform;
            MaterialLayout.SetLayout(slBox, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(slBox, spacing: 12f, padding: new RectOffset(22, 22, 18, 18), expandWidth: true, expandHeight: false);

            var slTop = MaterialLayout.CreateChild(slBox, "SlTop");
            MaterialLayout.SetLayout(slTop, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(slTop, align: TextAnchor.MiddleLeft);
            var slLbl = MaterialLayout.CreateText(slTop, "Playback Speed (Pitch Preserved)", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(slLbl, height: 24f, flexW: 1f, flexH: 0f);
            _speedValTxt = MaterialLayout.CreateDisplayText(slTop, "85%", 28f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_speedValTxt, height: 34f, flexW: 0f, flexH: 0f);

            _speedSlider = MaterialLayout.CreateSdfSlider(slBox, "SpeedSdfSlider", 0.50f, 1.25f, 0.85f, OnSpeedSliderChanged, trackHeight: 16f);

            _speedPresetsHost = MaterialLayout.CreateChild(slBox, "SpeedPresets");
            MaterialLayout.SetLayout(_speedPresetsHost, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_speedPresetsHost, spacing: 8f, expandWidth: true, expandHeight: true);

            // Toggle 1: Auto-Ramp
            _autoRampSwitchHost = MountToggleCard(
                left,
                "Auto-Ramp Speed on Clean Pass",
                "+5% speed automatically after a 95%+ run",
                () =>
                {
                    _autoRampOnCleanPass = !_autoRampOnCleanPass;
                    RefreshScreen();
                });

            // Toggle 2: Live Real Guitar Monitor
            _monitorSwitchHost = MountToggleCard(
                left,
                "Live Real Guitar Monitor",
                "0 ms Direct Amp Tone + Low-Latency Pitch Shift",
                () =>
                {
                    if (SettingsManager.Settings != null)
                    {
                        float cur = SettingsManager.Settings.RealGuitarVolume.Value;
                        SettingsManager.Settings.RealGuitarVolume.Value = cur > 0.05f ? 0f : 0.90f;
                        SettingsManager.SaveSettings();
                        RefreshScreen();
                    }
                });

            MaterialLayout.CreateSpacer(left, flexH: true);

            _startLoopCta = new FretActionButton(height: 60f, fontSize: 21f, padX: 28, expandWidth: true);
            _startLoopCta.Mount(left);
            _startLoopCta.Bind(new FretActionButtonProps("Start Section Loop", FretButtonVariant.PrimaryCyan, null, ConfirmAndStartLoop, "replay"));

            // Right Stage: 6-String Octave Phrase & Metrics
            var right = MaterialLayout.CreateSdfSurface(grid, "DrillStageCard", MaterialTokens.SurfaceContainerLow, radius: 34f).rectTransform;
            MaterialLayout.SetLayout(right, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(right, spacing: 18f, padding: new RectOffset(34, 34, 26, 26), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var rHead = MaterialLayout.CreateChild(right, "DrillHead");
            MaterialLayout.SetLayout(rHead, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(rHead, spacing: 12f, align: TextAnchor.MiddleLeft);

            _drillTitleTxt = MaterialLayout.CreateDisplayText(rHead, "6-String Fretboard Phrase Preview", 26f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_drillTitleTxt, height: 34f, flexW: 1f, flexH: 0f);

            _drillBestPill = new BadgePill(13.5f, 16, 7, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            _drillBestPill.Mount(rHead);

            _fretboardHost = MaterialLayout.CreateSdfSurface(right, "FretboardDiagram", MaterialTokens.SurfaceContainerLowest, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(_fretboardHost, flexW: 1f, flexH: 1f, minH: 220f);
            MaterialLayout.AddVLayout(_fretboardHost, spacing: 14f, padding: new RectOffset(28, 28, 22, 22), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            var metricsRow = MaterialLayout.CreateChild(right, "DrillMetricsRow");
            MaterialLayout.SetLayout(metricsRow, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(metricsRow, spacing: 16f, expandWidth: true, expandHeight: true);

            _metricTempoVal = MountMetricTile(metricsRow, "Effective Speed", MaterialTokens.OnSurface);
            _metricSpanVal = MountMetricTile(metricsRow, "Loop Duration", MaterialTokens.OnSurface);
            _metricGoalVal = MountMetricTile(metricsRow, "Next Speed Goal", MaterialTokens.Primary);
        }

        private static RectTransform MountToggleCard(RectTransform parent, string title, string sub, Action onToggle)
        {
            var row = MaterialLayout.CreateSdfSurface(parent, $"Toggle_{title}", MaterialTokens.SurfaceContainer, radius: 22f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(row, height: 74f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 14f, padding: new RectOffset(20, 18, 12, 12), align: TextAnchor.MiddleLeft);

            var textCol = MaterialLayout.CreateChild(row, "Text");
            MaterialLayout.SetLayout(textCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(textCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var t = MaterialLayout.CreateText(textCol, title, 15.5f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(t, height: 22f, flexW: 1f, flexH: 0f);
            var s = MaterialLayout.CreateText(textCol, sub, 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(s, height: 18f, flexW: 1f, flexH: 0f);

            var swHost = MaterialLayout.CreateChild(row, "SwitchHost");
            MaterialLayout.SetLayout(swHost, width: 58f, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(swHost, align: TextAnchor.MiddleRight);

            MaterialLayout.MakeInteractive(row, onToggle);
            return swHost;
        }

        private static TextMeshProUGUI MountMetricTile(RectTransform parent, string label, Color valColor)
        {
            var tile = MaterialLayout.CreateSdfSurface(parent, $"Metric_{label}", MaterialTokens.SurfaceContainer, radius: 20f).rectTransform;
            MaterialLayout.SetLayout(tile, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(tile, spacing: 4f, padding: new RectOffset(20, 20, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var l = MaterialLayout.CreateText(tile, label, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(l, height: 18f, flexW: 1f, flexH: 0f);

            var v = MaterialLayout.CreateDisplayText(tile, "-", 24f, valColor, FontWeight.Heavy);
            MaterialLayout.SetLayout(v, height: 30f, flexW: 1f, flexH: 0f);
            return v;
        }

        private void OnSpeedSliderChanged(float val)
        {
            if (_suppressSlider) return;
            float snapped = Mathf.Clamp(Mathf.Round(val * 20f) * 0.05f, 0.50f, 1.25f);
            string prevText = _speedValTxt != null ? _speedValTxt.text : string.Empty;
            GlobalVariables.State.SongSpeed = snapped;
            if (GameplayManager != null)
            {
                GameplayManager.SetSongSpeed(snapped);
            }
            RefreshScreen();
            if (_speedValTxt != null && !string.Equals(prevText, _speedValTxt.text, StringComparison.Ordinal))
            {
                MaterialMotion.PulseValueText(_speedValTxt);
            }
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            var song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            var primaryPlayer = PlayerContainer.Players.FirstOrDefault(p => !p.Profile.IsBot);

            if (song != null)
            {
                _songTitleTxt.text = $"Practice Studio {dot} {song.Name.Original}";
                var fallback = V3AssetCache.GetFallbackAlbumTexture();
                if (_albumCts != null)
                {
                    _songArt.LoadAlbumCover(song, _albumCts.Token, 1f, fallback);
                }
            }
            else
            {
                _songTitleTxt.text = "Practice Studio";
            }

            _songSubTxt.text = primaryPlayer != null
                ? $"{primaryPlayer.Profile.Name} {dot} {primaryPlayer.Profile.CurrentInstrument} {dot} {primaryPlayer.Profile.CurrentDifficulty} Drill"
                : $"Section Loop {dot} Pitch-Preserved Speed & Tab Drill";

            int shift = song != null ? SongTransposeContainer.GetTransposeSemitones(song) : 0;
            bool smartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            string shiftLabel = shift == 0 ? "0 st" : $"{shift:+#;-#;0} st";
            _capoBadgePill.Bind(new BadgePillProps(
                $"{(smartCapo ? "Move Physical Capo" : "Keep Capo (Drop Pedal)")} {dot} {shiftLabel}",
                MaterialTokens.PrimaryContainer,
                MaterialTokens.OnPrimaryContainer));

            // Timeline Sections
            int lo = Math.Min(_startSecIdx, _endSecIdx);
            int hi = Math.Max(_startSecIdx, _endSecIdx);
            lo = Mathf.Clamp(lo, 0, Math.Max(0, _displaySections.Count - 1));
            hi = Mathf.Clamp(hi, lo, Math.Max(0, _displaySections.Count - 1));

            var secStart = _displaySections[lo];
            var secEnd = _displaySections[hi];
            double durationSec = Math.Max(4.0, secEnd.EndTime - secStart.StartTime);
            string rangeName = lo == hi ? secStart.Name : $"{secStart.Name} -> {secEnd.Name}";
            _timelineMetaTxt.text = _pickingEndSection
                ? $"Pick End Section B: {rangeName} ({FormatTime(secStart.StartTime)} to {FormatTime(secEnd.EndTime)} {dot} {durationSec:0} sec)"
                : $"Active Loop: {rangeName} ({FormatTime(secStart.StartTime)} to {FormatTime(secEnd.EndTime)} {dot} {durationSec:0} sec)";

            if (_setAbTogglePill != null && _setAbToggleTxt != null)
            {
                _setAbTogglePill.color = _pickingEndSection ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHigh;
                _setAbToggleTxt.color = _pickingEndSection ? MaterialTokens.OnPrimary : MaterialTokens.OnSurface;
                _setAbToggleTxt.text = _pickingEndSection ? "B · Lock End B" : "B · Set A / B";
            }

            BindTimelineSegments(lo, hi);

            // Speed Slider & Presets
            float spd = Mathf.Clamp(GlobalVariables.State.SongSpeed > 0.05f ? GlobalVariables.State.SongSpeed : 0.85f, 0.50f, 1.25f);
            int spdPct = Mathf.RoundToInt(spd * 100f);
            _suppressSlider = true;
            _speedSlider.SetValueWithoutNotify(spd);
            _speedValTxt.text = $"{spdPct}%";
            _suppressSlider = false;

            _speedPresetsHost.DestroyChildren();
            foreach (float p in SpeedPresets)
            {
                bool active = Mathf.Abs(spd - p) < 0.025f;
                var chip = MaterialLayout.CreateSdfPill(
                    _speedPresetsHost,
                    $"Preset_{p:0.00}",
                    active ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(chip, width: 40f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(chip, align: TextAnchor.MiddleCenter);
                var pt = MaterialLayout.CreateText(chip, $"{Mathf.RoundToInt(p * 100f)}%", 13.5f, active ? MaterialTokens.OnPrimaryContainer : MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(pt, flexW: 1f, flexH: 1f);
                float captured = p;
                MaterialLayout.MakeInteractive(chip, () => OnSpeedSliderChanged(captured));
            }

            _autoRampSwitchHost.DestroyChildren();
            MaterialLayout.CreateSdfSwitch(_autoRampSwitchHost, "AutoRampSw", _autoRampOnCleanPass, () =>
            {
                _autoRampOnCleanPass = !_autoRampOnCleanPass;
                RefreshScreen();
            });

            bool monOn = (SettingsManager.Settings?.RealGuitarVolume?.Value ?? 0.9f) > 0.05f;
            _monitorSwitchHost.DestroyChildren();
            MaterialLayout.CreateSdfSwitch(_monitorSwitchHost, "MonSw", monOn, () =>
            {
                if (SettingsManager.Settings != null)
                {
                    SettingsManager.Settings.RealGuitarVolume.Value = monOn ? 0f : 0.90f;
                    SettingsManager.SaveSettings();
                    RefreshScreen();
                }
            });

            // Right Drill Fretboard
            _drillTitleTxt.text = $"{secStart.Name} {dot} 6-String Phrase Preview";
            _drillBestPill.Bind(new BadgePillProps(
                $"Loop Ready at {spdPct}% Speed",
                MaterialTokens.TertiaryContainer,
                MaterialTokens.StageSage));

            BindFretboardDiagram(song, secStart.StartTime);

            _metricTempoVal.text = $"{spdPct}% Pitch-Locked";
            _metricSpanVal.text = $"{durationSec:0} sec Loop";
            _metricGoalVal.text = spdPct < 100 ? $"{Math.Min(100, spdPct + 5)}% Speed" : "Full 100% Tempo";

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Start Loop", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, _pickingEndSection ? "Cancel End B" : "Back", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Speed (-/+ 5%)", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, _pickingEndSection ? "Lock End B" : "Set A / B Range", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Next Section", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = "Time-Stretch DSP Active · Multi-Section A/B Loop",
            });
        }

        private void BindTimelineSegments(int lo, int hi)
        {
            _sectionsBarHost.DestroyChildren();

            // Window up to 6 visible sections centered around _cursorSecIdx so 30-section songs stay legible
            int total = _displaySections.Count;
            int winCount = Math.Min(6, total);
            int winStart = Mathf.Clamp(_cursorSecIdx - winCount / 2, 0, Math.Max(0, total - winCount));

            for (int i = 0; i < winCount; i++)
            {
                int secIdx = winStart + i;
                var sec = _displaySections[secIdx];
                bool inLoop = secIdx >= lo && secIdx <= hi;
                bool focused = secIdx == _cursorSecIdx;

                var seg = MaterialLayout.CreateSdfSurface(
                    _sectionsBarHost,
                    $"Sec_{secIdx}",
                    inLoop ? MaterialTokens.FocusSurface : MaterialTokens.SurfaceContainer,
                    radius: 20f,
                    borderColor: focused && !inLoop ? MaterialTokens.Primary : null,
                    borderThickness: focused && !inLoop ? 2f : 0f,
                    shadowSoftness: inLoop ? 20f : 0f,
                    shadowOffsetY: -6f,
                    shadowAlpha: inLoop ? 0.45f : 0f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(seg, width: 80f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(seg, spacing: 3f, padding: new RectOffset(16, 16, 12, 10), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                var st = MaterialLayout.CreateText(
                    seg,
                    sec.Name,
                    15.5f,
                    inLoop ? MaterialTokens.OnFocusSurface : MaterialTokens.OnSurface,
                    inLoop ? FontWeight.Heavy : FontWeight.Bold);
                MaterialLayout.SetLayout(st, height: 22f, flexW: 1f, flexH: 0f);

                string marker = (secIdx == lo && secIdx == hi)
                    ? "A+B · Looping"
                    : (secIdx == lo ? "A · Loop Start" : (secIdx == hi ? "B · Loop End" : (inLoop ? "Looping" : string.Empty)));
                string sub = string.IsNullOrEmpty(marker) ? FormatTime(sec.StartTime) : $"{FormatTime(sec.StartTime)} · {marker}";
                var ss = MaterialLayout.CreateText(
                    seg,
                    sub,
                    12.5f,
                    inLoop ? MaterialTokens.OnFocusSubtext : MaterialTokens.OnSurfaceVariant,
                    FontWeight.SemiBold);
                MaterialLayout.SetLayout(ss, height: 18f, flexW: 1f, flexH: 0f);

                int captured = secIdx;
                MaterialLayout.MakeInteractive(seg, () =>
                {
                    bool shiftExtend = UnityEngine.InputSystem.Keyboard.current != null &&
                                       (UnityEngine.InputSystem.Keyboard.current.leftShiftKey.isPressed ||
                                        UnityEngine.InputSystem.Keyboard.current.rightShiftKey.isPressed);
                    _cursorSecIdx = captured;
                    if (_pickingEndSection || shiftExtend)
                    {
                        _endSecIdx = captured;
                        _pickingEndSection = false;
                    }
                    else
                    {
                        _startSecIdx = captured;
                        _endSecIdx = captured;
                    }
                    RefreshScreen();
                });
            }
        }

        private void BindFretboardDiagram(SongEntry? song, double sectionStartSec)
        {
            _fretboardHost.DestroyChildren();

            // 6 strings top-to-bottom: high e (string 5) down to low E (string 0), 6 beat slots
            string[] stringNames = { "e", "B", "G", "D", "A", "E" };
            int?[,] grid = new int?[6, 6];

            bool loadedRealNotes = false;
            var link = song?.TryLoadRealGuitarLink();
            if (link != null && System.IO.File.Exists(link.SourcePath))
            {
                try
                {
                    var arrs = RealGuitarArrangementFile.Load(link.SourcePath);
                    var arr = arrs.FirstOrDefault();
                    if (arr != null)
                    {
                        var evts = arr.GetEvents(1.0)
                            .Where(e => e.Time >= sectionStartSec && e.Notes.Count > 0)
                            .Take(6)
                            .ToList();
                        if (evts.Count > 0)
                        {
                            loadedRealNotes = true;
                            for (int col = 0; col < evts.Count; col++)
                            {
                                foreach (var n in evts[col].Notes)
                                {
                                    int row = Mathf.Clamp(5 - n.String, 0, 5);
                                    grid[row, col] = n.Fret;
                                }
                            }
                        }
                    }
                }
                catch
                {
                    loadedRealNotes = false;
                }
            }

            if (!loadedRealNotes)
            {
                // Representative octave & melodic solo drill phrase
                grid[0, 2] = 14; grid[0, 3] = 16; grid[0, 4] = 19;
                grid[1, 1] = 12; grid[1, 5] = 17;
                grid[2, 0] = 9;  grid[2, 1] = 11; grid[2, 2] = 13; grid[2, 4] = 16;
                grid[3, 3] = 11; grid[3, 5] = 14;
                grid[4, 0] = 7;  grid[4, 1] = 9;  grid[4, 2] = 11; grid[4, 4] = 14;
                grid[5, 0] = 0;  grid[5, 5] = 0;
            }

            for (int r = 0; r < 6; r++)
            {
                var strRow = MaterialLayout.CreateChild(_fretboardHost, $"String_{stringNames[r]}");
                MaterialLayout.SetLayout(strRow, height: 30f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(strRow, spacing: 16f, align: TextAnchor.MiddleLeft);

                var lbl = MaterialLayout.CreateDisplayText(strRow, stringNames[r], 17f, MaterialTokens.OnSurfaceVariant, FontWeight.Heavy);
                MaterialLayout.SetLayout(lbl, width: 26f, height: 24f, flexW: 0f, flexH: 0f);

                var wireWrap = MaterialLayout.CreateChild(strRow, "WireWrap");
                MaterialLayout.SetLayout(wireWrap, flexW: 1f, flexH: 1f);

                var wire = MaterialLayout.CreateChild(wireWrap, "WireLine");
                wire.anchorMin = new Vector2(0f, 0.5f);
                wire.anchorMax = new Vector2(1f, 0.5f);
                wire.sizeDelta = new Vector2(0f, r >= 4 ? 3f : 2f);
                var wireImg = wire.gameObject.AddComponent<Image>();
                wireImg.color = MaterialTokens.WithAlpha(MaterialTokens.OnSurface, 0.16f);
                wireImg.raycastTarget = false;

                var pillsRow = MaterialLayout.CreateChild(wireWrap, "NotesRow");
                MaterialLayout.Stretch(pillsRow);
                MaterialLayout.AddHLayout(pillsRow, spacing: 12f, padding: new RectOffset(24, 24, 0, 0), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

                for (int c = 0; c < 6; c++)
                {
                    var slot = MaterialLayout.CreateChild(pillsRow, $"Slot_{c}");
                    MaterialLayout.SetLayout(slot, width: 46f, height: 30f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(slot, align: TextAnchor.MiddleCenter);

                    if (grid[r, c].HasValue)
                    {
                        int fret = grid[r, c]!.Value;
                        bool isGold = fret >= 15 || (c == 0 && fret > 0);
                        bool isSage = r == 0 && fret >= 12 && !isGold;
                        Color pillBg = isGold ? MaterialTokens.Primary : isSage ? MaterialTokens.StageSage : MaterialTokens.SurfaceContainerHigh;
                        Color pillInk = isGold ? MaterialTokens.OnPrimary : isSage ? MaterialTokens.Hex("#0F2318") : MaterialTokens.OnSurface;

                        var pill = MaterialLayout.CreateSdfSurface(slot, "FretNote", pillBg, radius: 10f, shadowSoftness: 8f, shadowOffsetY: -3f, shadowAlpha: 0.40f).rectTransform;
                        MaterialLayout.SetLayout(pill, width: 44f, height: 30f, flexW: 0f, flexH: 0f);
                        MaterialLayout.AddHLayout(pill, align: TextAnchor.MiddleCenter);
                        var ft = MaterialLayout.CreateDisplayText(pill, fret.ToString(), 16.5f, pillInk, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                        MaterialLayout.SetLayout(ft, flexW: 1f, flexH: 1f);
                    }
                }
            }
        }

        private static string FormatTime(double sec)
        {
            if (sec < 0) sec = 0;
            var ts = TimeSpan.FromSeconds(sec);
            return $"{(int) ts.TotalMinutes}:{ts.Seconds:00}";
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (_displaySections.Count == 0 || delta == 0) return;
            _cursorSecIdx = Mathf.Clamp(_cursorSecIdx + delta, 0, _displaySections.Count - 1);
            if (!_pickingEndSection)
            {
                _startSecIdx = _cursorSecIdx;
                _endSecIdx = _cursorSecIdx;
            }
            else
            {
                _endSecIdx = _cursorSecIdx;
            }
            RefreshScreen();
        }

        protected override void OnNavigateVertical(int delta) => OnNavigateHorizontal(delta);

        private void ToggleSetAbRangeMode()
        {
            if (_displaySections.Count == 0)
            {
                return;
            }

            if (!_pickingEndSection)
            {
                _startSecIdx = Mathf.Clamp(_cursorSecIdx, 0, _displaySections.Count - 1);
                _endSecIdx = Mathf.Max(_endSecIdx, _startSecIdx);
                _pickingEndSection = true;
            }
            else
            {
                _endSecIdx = Mathf.Clamp(_cursorSecIdx, 0, _displaySections.Count - 1);
                _pickingEndSection = false;
            }

            RefreshScreen();
        }

        protected override void OnFretBlue() => ToggleSetAbRangeMode();

        protected override void OnFretOrange()
        {
            if (_displaySections.Count == 0) return;
            _cursorSecIdx = (_cursorSecIdx + 1) % _displaySections.Count;
            if (_pickingEndSection)
            {
                _endSecIdx = _cursorSecIdx;
            }
            else
            {
                _startSecIdx = _cursorSecIdx;
                _endSecIdx = _cursorSecIdx;
            }
            RefreshScreen();
        }

        protected override void OnFretYellow()
        {
            float cur = GlobalVariables.State.SongSpeed > 0.05f ? GlobalVariables.State.SongSpeed : 0.85f;
            float next = cur + 0.05f;
            if (next > 1.02f) next = 0.60f;
            OnSpeedSliderChanged(next);
        }

        protected override void OnFretGreen() => ConfirmAndStartLoop();

        protected override void OnFretRed()
        {
            if (_pickingEndSection)
            {
                _pickingEndSection = false;
                _endSecIdx = _startSecIdx;
                _cursorSecIdx = _startSecIdx;
                RefreshScreen();
                return;
            }

            if (GameplayManager != null && Manager != null)
            {
                if (GameplayManager.PracticeManager != null && GameplayManager.PracticeManager.HasSelectedSection)
                {
                    Manager.PopMenu();
                    Manager.PushMenu(PauseMenuManager.Menu.PracticePause);
                }
                else
                {
                    GameplayManager.ForceQuitSong();
                }
                return;
            }

            base.OnFretRed();
        }

        private void ConfirmAndStartLoop()
        {
            _pickingEndSection = false;
            if (GameplayManager != null && GameplayManager.PracticeManager != null && _liveSections.Count > 0)
            {
                int lo = Mathf.Clamp(Math.Min(_startSecIdx, _endSecIdx), 0, _liveSections.Count - 1);
                int hi = Mathf.Clamp(Math.Max(_startSecIdx, _endSecIdx), lo, _liveSections.Count - 1);
                GameplayManager.PracticeManager.SetPracticeSection(_liveSections[lo], _liveSections[hi]);
                if (Manager != null)
                {
                    Manager.PopAllMenus();
                }
                GameplayManager.Resume();
            }
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        public int QaSectionCount => _liveSections.Count > 0 ? _liveSections.Count : _displaySections.Count;
        public int QaSelectedStartIndex => Math.Min(_startSecIdx, _endSecIdx);
        public int QaSelectedEndIndex => Math.Max(_startSecIdx, _endSecIdx);

        public void QaSelectSectionRange(int startIdx, int endIdx)
        {
            if (_displaySections.Count == 0) return;
            _startSecIdx = Mathf.Clamp(startIdx, 0, _displaySections.Count - 1);
            _pickingEndSection = true;
            _cursorSecIdx = Mathf.Clamp(endIdx, 0, _displaySections.Count - 1);
            _endSecIdx = _cursorSecIdx;
            _pickingEndSection = false;
            RefreshScreen();
        }

        public void QaConfirmLoop() => ConfirmAndStartLoop();
#endif
    }
}
