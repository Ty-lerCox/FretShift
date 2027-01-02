using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using YARG.Core;
using YARG.Core.Chart;
using YARG.Core.Input;
using YARG.Gameplay.HUD;
using YARG.Gameplay.Player;
using YARG.Menu.Navigation;
using YARG.Settings;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay
{
    public readonly struct ViewTrackIsolationOption
    {
        public readonly string Label;
        public readonly int IsolatedHarmonyPart;
        public readonly Color AccentColor;

        public ViewTrackIsolationOption(string label, int isolatedHarmonyPart, Color accentColor)
        {
            Label = label;
            IsolatedHarmonyPart = isolatedHarmonyPart;
            AccentColor = accentColor;
        }
    }

    public class PracticeManager : GameplayBehaviour
    {
        private const double SECTION_RESTART_DELAY = 2;
        private const double PRACTICE_ENTRY_LOOKBACK = 10; // seconds

        [Header("References")]
        [SerializeField]
        private PauseMenuManager _pauseMenu;
        [SerializeField]
        private PracticeHud _practiceHud;
        [SerializeField]
        private GameObject _scoreDisplayObject;

        private SongChart _chart;
        private GuidePitchManager _guidePitchManager;
        private readonly List<ViewTrackIsolationOption> _viewTrackOptions = new();
        private int _viewTrackOptionIndex;

        public double TimeStart { get; private set; }
        public double TimeEnd   { get; private set; }

        private uint   _sectionStartTick;
        private uint   _sectionEndTick;
        private double _sectionStartTime;
        private double _sectionEndTime;

        private uint _tickStart;
        private uint _tickEnd;

        private uint _lastTick;

        private bool _isPickingLiveEndSection;
        private int _liveAnchorStartSectionIndex;
        private int _pendingLiveEndSectionIndex;

        public bool HasSelectedSection    { get; private set; }
        public bool HasUpdatedAbPositions { get; private set; }

        public int SelectedStartSectionIndex { get; private set; }
        public int SelectedEndSectionIndex   { get; private set; }
        public int LoopPassCount             { get; private set; } = 1;

        public bool IsPickingLiveEndSection => _isPickingLiveEndSection;
        public int PendingLiveStartSectionIndex => _isPickingLiveEndSection ? _liveAnchorStartSectionIndex : SelectedStartSectionIndex;
        public int PendingLiveEndSectionIndex => _isPickingLiveEndSection ? _pendingLiveEndSectionIndex : SelectedEndSectionIndex;

        public GuidePitchManager GuidePitch => _guidePitchManager;
        public IReadOnlyList<ViewTrackIsolationOption> ViewTrackOptions => _viewTrackOptions;
        public int SelectedViewTrackOptionIndex => _viewTrackOptionIndex;
        public string CurrentViewTrackLabel =>
            _viewTrackOptions.Count > 0 ? _viewTrackOptions[_viewTrackOptionIndex].Label : "Lead Vocal";
        public IReadOnlyList<Section> AllChartSections => _chart != null ? _chart.Sections : Array.Empty<Section>();

        private void Start()
        {
            if (!GameManager.IsPractice)
            {
                Destroy(this);
                return;
            }

            Navigator.Instance.NavigationEvent += OnNavigationEvent;
            _practiceHud.GuidePitchToggleRequested += OnGuidePitchToggleRequested;
            _practiceHud.BindPracticeManager(this);
            _practiceHud.gameObject.SetActive(true);
            _scoreDisplayObject.SetActive(false);
        }

        protected override void OnSongStarted()
        {
            _guidePitchManager = GuidePitchManager.Create(
                GameManager.Mixer,
                GameManager.VocalTrack,
                _chart,
                _practiceHud.SetGuidePitchPartText);

            BuildViewTrackIsolationOptions();
            _practiceHud.BindPracticeManager(this);
            _practiceHud.RefreshVocalControlsState();
        }

        private void BuildViewTrackIsolationOptions()
        {
            _viewTrackOptions.Clear();
            _viewTrackOptionIndex = 0;

            var vt = GameManager.VocalTrack;
            var orig = vt != null ? vt.OriginalVocalsTrack : null;
            int activeHarmParts = 0;
            if (orig != null)
            {
                for (int i = 0; i < orig.Parts.Count; i++)
                {
                    if (orig.Parts[i].NotePhrases.Count > 0)
                    {
                        activeHarmParts++;
                    }
                }
            }

            bool isHarmony = orig != null &&
                             (orig.Instrument is Instrument.Harmony or Instrument.PartyVocals) &&
                             activeHarmParts >= 2;

            Color allColor = MaterialTokens.Hex("#F6F3EC");
            Color teal = MaterialTokens.GetHarmonyPartAccent(0);
            Color gold = MaterialTokens.GetHarmonyPartAccent(1);
            Color sage = MaterialTokens.GetHarmonyPartAccent(2);

            if (!isHarmony)
            {
                _viewTrackOptions.Add(new ViewTrackIsolationOption("Lead Vocal", -1, teal));
                return;
            }

            _viewTrackOptions.Add(new ViewTrackIsolationOption("Lead & Harmonies", -1, allColor));

            if (orig.Parts.Count > 0 && orig.Parts[0].NotePhrases.Count > 0)
            {
                _viewTrackOptions.Add(new ViewTrackIsolationOption("Harm 1 (Lead)", 0, teal));
            }
            if (orig.Parts.Count > 1 && orig.Parts[1].NotePhrases.Count > 0)
            {
                _viewTrackOptions.Add(new ViewTrackIsolationOption("Harm 2 Only", 1, gold));
            }
            if (orig.Parts.Count > 2 && orig.Parts[2].NotePhrases.Count > 0)
            {
                _viewTrackOptions.Add(new ViewTrackIsolationOption("Harm 3 Only", 2, sage));
            }
        }

        public void CycleGuidePitch()
        {
            if (GameManager.Paused) return;
            _guidePitchManager?.ToggleGuidePitch();
            _practiceHud?.RefreshVocalControlsState();
        }

        public void SelectGuidePitchOption(int index)
        {
            if (GameManager.Paused) return;
            _guidePitchManager?.SelectOptionIndex(index);
            _practiceHud?.RefreshVocalControlsState();
        }

        public void CycleViewTrackIsolation(int step = 1)
        {
            if (_viewTrackOptions.Count <= 1)
            {
                return;
            }

            int next = (_viewTrackOptionIndex + step) % _viewTrackOptions.Count;
            if (next < 0) next += _viewTrackOptions.Count;
            SelectViewTrackIsolationIndex(next);
        }

        public void SelectViewTrackIsolationIndex(int index)
        {
            if (_viewTrackOptions.Count == 0)
            {
                return;
            }

            _viewTrackOptionIndex = Mathf.Clamp(index, 0, _viewTrackOptions.Count - 1);
            var opt = _viewTrackOptions[_viewTrackOptionIndex];
            GameManager.VocalTrack?.SetIsolatedHarmonyPart(opt.IsolatedHarmonyPart);
            _practiceHud?.RefreshVocalControlsState();
        }

        public bool SelectViewTrackIsolationByLabel(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                return false;
            }

            string normalized = (string.Equals(label, "Harm 1 Only", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(label, "Lead Only", StringComparison.OrdinalIgnoreCase))
                ? "Harm 1 (Lead)"
                : label;

            for (int i = 0; i < _viewTrackOptions.Count; i++)
            {
                if (string.Equals(_viewTrackOptions[i].Label, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    SelectViewTrackIsolationIndex(i);
                    return true;
                }
            }
            return false;
        }

        public void ToggleLiveSetAbRange()
        {
            if (_chart == null || _chart.Sections.Count == 0)
            {
                return;
            }

            if (!_isPickingLiveEndSection)
            {
                int currentIdx = FindCurrentPlayingSectionIndex();
                _liveAnchorStartSectionIndex = currentIdx;
                _pendingLiveEndSectionIndex = Mathf.Max(SelectedEndSectionIndex, currentIdx);
                _isPickingLiveEndSection = true;
                _practiceHud?.RefreshVocalControlsState();
            }
            else
            {
                int startIdx = _liveAnchorStartSectionIndex;
                int endIdx = _pendingLiveEndSectionIndex;
                _isPickingLiveEndSection = false;
                SetSectionRangeByIndices(startIdx, endIdx);
            }
        }

        public void StepLiveEndSection(int delta)
        {
            if (!_isPickingLiveEndSection || _chart == null || _chart.Sections.Count == 0)
            {
                return;
            }

            _pendingLiveEndSectionIndex = Mathf.Clamp(_pendingLiveEndSectionIndex + delta, 0, _chart.Sections.Count - 1);
            _practiceHud?.RefreshVocalControlsState();
        }

        public void SetSectionRangeByIndices(int startIndex, int endIndex)
        {
            if (_chart == null || _chart.Sections.Count == 0)
            {
                return;
            }

            int lo = Mathf.Clamp(Math.Min(startIndex, endIndex), 0, _chart.Sections.Count - 1);
            int hi = Mathf.Clamp(Math.Max(startIndex, endIndex), lo, _chart.Sections.Count - 1);
            _isPickingLiveEndSection = false;
            SetPracticeSection(_chart.Sections[lo], _chart.Sections[hi]);
            if (GameManager.Paused)
            {
                GameManager.Resume();
            }
        }

        public void OpenSectionSelectorOverlay()
        {
            if (_pauseMenu == null)
            {
                return;
            }

            _isPickingLiveEndSection = false;
            GameManager.Pause(showMenu: false);
            _pauseMenu.PopAllMenus();
            _pauseMenu.PushMenu(PauseMenuManager.Menu.SelectSections);
        }

        private int FindCurrentPlayingSectionIndex()
        {
            if (_chart == null || _chart.Sections.Count == 0)
            {
                return 0;
            }

            double t = GameManager.SongTime;
            for (int i = _chart.Sections.Count - 1; i >= 0; i--)
            {
                if (t >= _chart.Sections[i].Time)
                {
                    return Mathf.Clamp(i, SelectedStartSectionIndex, SelectedEndSectionIndex);
                }
            }

            return SelectedStartSectionIndex;
        }

        protected override void GameplayDestroy()
        {
            if (Navigator.Instance != null)
            {
                Navigator.Instance.NavigationEvent -= OnNavigationEvent;
            }

            if (_practiceHud != null)
            {
                _practiceHud.GuidePitchToggleRequested -= OnGuidePitchToggleRequested;
            }

            _guidePitchManager?.Dispose();
        }

        private void OnGuidePitchToggleRequested()
        {
            CycleGuidePitch();
        }

        private void Update()
        {
            if (GameManager.Paused)
            {
                return;
            }

            double endPoint = TimeEnd + (SECTION_RESTART_DELAY * GameManager.SongSpeed);
            if (HasUpdatedAbPositions || GameManager.SongTime >= endPoint)
            {
                LoopPassCount++;
                ResetPractice();
            }
        }

        protected override void OnChartLoaded(SongChart chart)
        {
            _chart = chart;
            _lastTick = chart.GetLastTick();
        }

        private void OnNavigationEvent(NavigationContext ctx)
        {
            if (GameManager.Paused)
            {
                return;
            }

            bool isVocalistAction = ctx.Action is MenuAction.Orange or MenuAction.Blue or MenuAction.Yellow;
            if (ctx.IsFromRestrictedPlayer && !isVocalistAction)
            {
                return;
            }

            bool isVocalPlayer = ctx.Player?.Profile.CurrentInstrument is Instrument.Vocals or Instrument.Harmony or Instrument.PartyVocals;

            switch (ctx.Action)
            {
                case MenuAction.Left:
                    if (_isPickingLiveEndSection)
                    {
                        StepLiveEndSection(-1);
                    }
                    else
                    {
                        GameManager.AdjustSongSpeedInPlace(-0.05f);
                        _practiceHud.ResetStats();
                    }
                    break;
                case MenuAction.Right:
                    if (_isPickingLiveEndSection)
                    {
                        StepLiveEndSection(1);
                    }
                    else
                    {
                        GameManager.AdjustSongSpeedInPlace(0.05f);
                        _practiceHud.ResetStats();
                    }
                    break;
                case MenuAction.Select:
                    ResetPractice();
                    break;
                case MenuAction.Yellow:
                    if (isVocalPlayer || _practiceHud.IsVocalPracticeMode)
                    {
                        ToggleLiveSetAbRange();
                    }
                    break;
                case MenuAction.Blue:
                    if (isVocalPlayer || _practiceHud.IsVocalPracticeMode)
                    {
                        CycleViewTrackIsolation(1);
                    }
                    break;
                case MenuAction.Orange:
                    if (isVocalPlayer || _practiceHud.IsVocalPracticeMode)
                    {
                        CycleGuidePitch();
                    }
                    break;
            }
        }

        public void DisplayPracticeMenu()
        {
            GameManager.Pause(showMenu: false);

            var savedInputTime = GlobalVariables.State.SavedInputTime;
            GlobalVariables.State.SavedInputTime = null;
            if (savedInputTime.HasValue)
            {
                double endTime = savedInputTime.Value;
                double startTime = Math.Max(0.0, endTime - PRACTICE_ENTRY_LOOKBACK);

                var sections = _chart.Sections;
                if (startTime < endTime && sections.Count > 0)
                {
                    var startSection = FindSectionAtTime(startTime);
                    var endSection = FindSectionAtTime(endTime);
                    SetPracticeSection(startSection, endSection);
                    SetAPosition(startTime);
                    SetBPosition(endTime);
                    double restartDelay = SettingsManager.Settings.PracticeRestartDelay.Value;
                    GameManager.SetSongTime(TimeStart, restartDelay);
                    _pauseMenu.PushMenu(PauseMenuManager.Menu.PracticePause);
                    return;
                }
            }

            _pauseMenu.PushMenu(PauseMenuManager.Menu.SelectSections);
        }

        public void SetPracticeSection(Section start, Section end)
        {
            if (start.Time > end.Time)
            {
                (start, end) = (end, start);
            }

            if (_chart != null && _chart.Sections.Count > 0)
            {
                int sIdx = _chart.Sections.IndexOf(start);
                int eIdx = _chart.Sections.IndexOf(end);
                SelectedStartSectionIndex = sIdx >= 0 ? sIdx : Math.Max(0, _chart.Sections.FindLastIndex(s => s.Tick <= start.Tick));
                SelectedEndSectionIndex = eIdx >= 0 ? eIdx : Math.Max(SelectedStartSectionIndex, _chart.Sections.FindLastIndex(s => s.Tick <= end.Tick));
            }

            bool includesLastSection = _chart.Sections[^1] == end;

            _sectionStartTick = start.Tick;
            _sectionStartTime = start.Time;

            _sectionEndTick = end.TickEnd;
            _sectionEndTime = end.TimeEnd;

            if (end.Tick == _lastTick || includesLastSection)
            {
                _sectionEndTick += 1;
                _sectionEndTime += 0.01;
            }

            LoopPassCount = 1;
            SetPracticeSection(_sectionStartTick, _sectionEndTick, _sectionStartTime, _sectionEndTime);
        }

        public void SetPracticeSection(uint tickStart, uint tickEnd, double timeStart, double timeEnd)
        {
            if (timeStart > timeEnd)
            {
                (timeStart, timeEnd) = (timeEnd, timeStart);
                (tickStart, tickEnd) = (tickEnd, tickStart);
            }

            _tickStart = tickStart;
            _tickEnd = tickEnd;
            TimeStart = timeStart;
            TimeEnd = timeEnd;

            EndStarPowerEffects();

            // Engines are all recreated, so reset everything here
            GameManager.EngineManager.Reset();

            bool allowPracticeSP = SettingsManager.Settings.EnablePracticeSP.Value;
            foreach (var player in GameManager.Players)
            {
                player.SetPracticeSection(tickStart, tickEnd);
                player.BaseEngine.AllowStarPower(allowPracticeSP);
            }

            GameManager.VocalTrack.AllowStarPower = allowPracticeSP;
            GameManager.VocalTrack.SetPracticeSection(tickStart, tickEnd);

            GameManager.SetSongTime(timeStart, SettingsManager.Settings.PracticeRestartDelay.Value);

            _practiceHud.SetSections(GetSectionsInPractice(_tickStart, _tickEnd));
            HasSelectedSection = true;
            _practiceHud.RefreshVocalControlsState();
        }

        public void SetAPosition(double time)
        {
            uint tick = _chart.SyncTrack.TimeToTick(time);
            double startTime = _chart.SyncTrack.TickToTime(tick);

            _tickStart = tick;
            TimeStart = startTime;

            if (TimeStart > TimeEnd)
            {
                TimeStart = TimeEnd;
                _tickStart = _tickEnd;
            }

            HasUpdatedAbPositions = true;
        }

        public void SetBPosition(double time)
        {
            uint tick = _chart.SyncTrack.TimeToTick(time);
            double endTime = _chart.SyncTrack.TickToTime(tick);

            _tickEnd = tick;
            TimeEnd = endTime;

            if (TimeEnd < TimeStart)
            {
                TimeEnd = TimeStart;
                _tickEnd = _tickStart;
            }

            HasUpdatedAbPositions = true;
        }

        public void ResetAbPositions()
        {
            _tickStart = _sectionStartTick;
            TimeStart = _sectionStartTime;

            _tickEnd = _sectionEndTick;
            TimeEnd = _sectionEndTime;

            HasUpdatedAbPositions = true;
        }

        public void ResetPractice()
        {
            _practiceHud.ResetPractice();

            if (HasUpdatedAbPositions)
            {
                SetPracticeSection(_tickStart, _tickEnd, TimeStart, TimeEnd);
                GameManager.Resume();
                HasUpdatedAbPositions = false;
                return;
            }

            EndStarPowerEffects();
            GameManager.EngineManager.ResetState();

            foreach (var player in GameManager.Players)
            {
                player.ResetPracticeSection();
            }
            GameManager.VocalTrack.ResetPracticeSection();

            GameManager.SetSongTime(TimeStart, SettingsManager.Settings.PracticeRestartDelay.Value);
            GameManager.Resume();
        }

        private void EndStarPowerEffects()
        {
            foreach (var player in GameManager.Players)
            {
                player.EndStarPowerEffects();
            }
        }

        private Section[] GetSectionsInPractice(uint start, uint end)
        {
            var sections = _chart.Sections;
            int firstIndex = Math.Max(0, sections.FindLastIndex(s => s.Tick <= start));
            int lastIndex = Math.Max(firstIndex, sections.FindLastIndex(s => s.Tick < end));
            return sections.GetRange(firstIndex, lastIndex - firstIndex + 1).ToArray();
        }

        private Section FindSectionAtTime(double time)
        {
            var sections = _chart.Sections;
            return sections[0].Time <= time
                ? sections.Last(s => s.Time <= time)
                : sections[0];
        }
    }
}
