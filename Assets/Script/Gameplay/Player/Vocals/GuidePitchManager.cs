using System;
using System.Collections.Generic;
using UnityEngine;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Chart;
using YARG.Core.Logging;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.Player
{
    public enum GuidePitchSelectionKind
    {
        Off,
        SoloOn,
        Lead,
        Harmony1,
        Harmony2,
        Harmony3,
        All,
    }

    public readonly struct GuidePitchOption
    {
        public readonly GuidePitchSelectionKind Kind;
        public readonly string Label;
        public readonly Color AccentColor;
        public readonly int HarmonyPartIndex;

        public GuidePitchOption(GuidePitchSelectionKind kind, string label, Color accentColor, int harmonyPartIndex = -1)
        {
            Kind = kind;
            Label = label;
            AccentColor = accentColor;
            HarmonyPartIndex = harmonyPartIndex;
        }
    }

    /// <summary>
    /// Manages the Per-Harmony Guide Pitch feature for vocals practice mode.
    /// Solo vocals cycles: Off -> On.
    /// Harmonies cycles:   Off -> Lead -> Harm 1 -> Harm 2 [-> Harm 3] -> All
    /// (wired to sample-accurate <see cref="ToneChannel"/> schedules and decoupled from visual View Track isolation).
    /// </summary>
    public sealed class GuidePitchManager : IDisposable
    {
        private const double VOLUME_SINGLE = 0.35;
        private const double VOLUME_CHORD_VOICE = 0.22;
        private const double FADE_SECONDS = 0.015;

        private readonly ToneChannel _primaryChannel;
        private readonly List<ToneChannel> _chordChannels = new();
        private readonly VocalTrack _vocalTrack;
        private readonly VocalsTrack _vocalsTrack;
        private readonly VocalsPart _leadVocalPart;
        private readonly List<GuidePitchOption> _options = new();
        private readonly Action<string, Color> _statusChanged;

        private int _selectedOptionIndex;

        public bool IsHarmonyMode { get; }
        public IReadOnlyList<GuidePitchOption> Options => _options;
        public int SelectedOptionIndex => _selectedOptionIndex;
        public GuidePitchOption CurrentOption => _options[_selectedOptionIndex];
        public string CurrentLabel => _options[_selectedOptionIndex].Label;

        public static GuidePitchManager Create(
            StemMixer mixer,
            VocalTrack vocalTrack,
            SongChart chart,
            Action<string, Color> statusChanged)
        {
            if (mixer == null || vocalTrack == null || !vocalTrack.gameObject.activeSelf || vocalTrack.OriginalVocalsTrack == null)
            {
                return null;
            }

            var primaryChannel = mixer.CreateToneChannel(VOLUME_SINGLE, FADE_SECONDS);
            if (primaryChannel == null)
            {
                return null;
            }

            var manager = new GuidePitchManager(mixer, primaryChannel, vocalTrack, vocalTrack.OriginalVocalsTrack, chart, statusChanged);
            manager.NotifyStatusChanged();
            return manager;
        }

        private GuidePitchManager(
            StemMixer mixer,
            ToneChannel primaryChannel,
            VocalTrack vocalTrack,
            VocalsTrack vocalsTrack,
            SongChart chart,
            Action<string, Color> statusChanged)
        {
            _primaryChannel = primaryChannel;
            _vocalTrack = vocalTrack;
            _vocalsTrack = vocalsTrack;
            _statusChanged = statusChanged;

            if (chart?.Vocals?.Parts != null && chart.Vocals.Parts.Count > 0 && chart.Vocals.Parts[0].NotePhrases.Count > 0)
            {
                _leadVocalPart = chart.Vocals.Parts[0];
            }
            else if (vocalsTrack.Parts.Count > 0)
            {
                _leadVocalPart = vocalsTrack.Parts[0];
            }

            int activeHarmParts = 0;
            for (int i = 0; i < vocalsTrack.Parts.Count; i++)
            {
                if (vocalsTrack.Parts[i].NotePhrases.Count > 0)
                {
                    activeHarmParts++;
                }
            }

            IsHarmonyMode = (vocalsTrack.Instrument is Instrument.Harmony or Instrument.PartyVocals) && activeHarmParts >= 2;

            Color offColor = MaterialTokens.Hex("#A5ABB8");
            Color teal = MaterialTokens.GetHarmonyPartAccent(0);
            Color gold = MaterialTokens.GetHarmonyPartAccent(1);
            Color sage = MaterialTokens.GetHarmonyPartAccent(2);
            Color allColor = MaterialTokens.Hex("#F6F3EC");

            _options.Add(new GuidePitchOption(GuidePitchSelectionKind.Off, "Off", offColor, -1));

            if (!IsHarmonyMode)
            {
                _options.Add(new GuidePitchOption(GuidePitchSelectionKind.SoloOn, "On", teal, 0));
            }
            else
            {
                // In Rock Band harmonies, Lead IS Harm 1 (HARM1) - expose a single unified Harm 1 option
                if (vocalsTrack.Parts.Count > 0 && vocalsTrack.Parts[0].NotePhrases.Count > 0)
                {
                    _options.Add(new GuidePitchOption(GuidePitchSelectionKind.Harmony1, "Harm 1", teal, 0));
                }
                if (vocalsTrack.Parts.Count > 1 && vocalsTrack.Parts[1].NotePhrases.Count > 0)
                {
                    _options.Add(new GuidePitchOption(GuidePitchSelectionKind.Harmony2, "Harm 2", gold, 1));
                }
                if (vocalsTrack.Parts.Count > 2 && vocalsTrack.Parts[2].NotePhrases.Count > 0)
                {
                    _options.Add(new GuidePitchOption(GuidePitchSelectionKind.Harmony3, "Harm 3", sage, 2));
                }

                _options.Add(new GuidePitchOption(GuidePitchSelectionKind.All, "All", allColor, -1));

                // Allocate multi-voice tone channels for simultaneous "All" harmony chord playback
                for (int i = 0; i < vocalsTrack.Parts.Count; i++)
                {
                    if (vocalsTrack.Parts[i].NotePhrases.Count == 0)
                    {
                        continue;
                    }

                    var ch = mixer.CreateToneChannel(VOLUME_CHORD_VOICE, FADE_SECONDS);
                    if (ch != null)
                    {
                        _chordChannels.Add(ch);
                    }
                }
            }

            _selectedOptionIndex = 0;
        }

        public void ToggleGuidePitch()
        {
            SelectOptionIndex((_selectedOptionIndex + 1) % _options.Count);
        }

        public void SelectOptionIndex(int index)
        {
            if (_options.Count == 0)
            {
                return;
            }

            int clamped = Mathf.Clamp(index, 0, _options.Count - 1);
            _selectedOptionIndex = clamped;
            PublishSchedule();
            NotifyStatusChanged();
        }

        public void Dispose()
        {
            if (_vocalTrack != null)
            {
                _vocalTrack.SetGuidePitchPart(-1);
            }

            _primaryChannel?.Dispose();
            foreach (var ch in _chordChannels)
            {
                ch?.Dispose();
            }
            _chordChannels.Clear();
        }

        private void ClearAllSchedules()
        {
            _primaryChannel.SetSchedule(ReadOnlySpan<ToneSegment>.Empty);
            foreach (var ch in _chordChannels)
            {
                ch.SetSchedule(ReadOnlySpan<ToneSegment>.Empty);
            }
        }

        private void PublishSchedule()
        {
            ClearAllSchedules();

            var opt = _options[_selectedOptionIndex];
            switch (opt.Kind)
            {
                case GuidePitchSelectionKind.Off:
                    return;

                case GuidePitchSelectionKind.SoloOn:
                {
                    var part = _vocalsTrack.Parts.Count > 0 ? _vocalsTrack.Parts[0] : _leadVocalPart;
                    PublishSinglePart(part);
                    return;
                }

                case GuidePitchSelectionKind.Lead:
                {
                    var part = _leadVocalPart ?? (_vocalsTrack.Parts.Count > 0 ? _vocalsTrack.Parts[0] : null);
                    PublishSinglePart(part);
                    return;
                }

                case GuidePitchSelectionKind.Harmony1:
                case GuidePitchSelectionKind.Harmony2:
                case GuidePitchSelectionKind.Harmony3:
                {
                    int idx = opt.HarmonyPartIndex;
                    var part = (idx >= 0 && idx < _vocalsTrack.Parts.Count) ? _vocalsTrack.Parts[idx] : null;
                    PublishSinglePart(part);
                    return;
                }

                case GuidePitchSelectionKind.All:
                {
                    int chIdx = 0;
                    bool anySucceeded = false;
                    for (int p = 0; p < _vocalsTrack.Parts.Count; p++)
                    {
                        var part = _vocalsTrack.Parts[p];
                        if (part.NotePhrases.Count == 0)
                        {
                            continue;
                        }

                        var schedule = VocalToneSchedule.Build(part);
                        if (chIdx < _chordChannels.Count)
                        {
                            if (_chordChannels[chIdx].SetSchedule(schedule))
                            {
                                anySucceeded = true;
                            }
                            chIdx++;
                        }
                        else if (!anySucceeded)
                        {
                            anySucceeded = _primaryChannel.SetSchedule(schedule);
                        }
                    }

                    if (!anySucceeded)
                    {
                        YargLogger.LogWarning("Could not update All-harmony guide pitch schedule; disabling it.");
                        _selectedOptionIndex = 0;
                        ClearAllSchedules();
                    }
                    return;
                }
            }
        }

        private void PublishSinglePart(VocalsPart part)
        {
            if (part != null && _primaryChannel.SetSchedule(VocalToneSchedule.Build(part)))
            {
                return;
            }

            YargLogger.LogWarning("Could not update the guide pitch schedule; disabling it.");
            _selectedOptionIndex = 0;
            ClearAllSchedules();
        }

        private void NotifyStatusChanged()
        {
            var opt = _options[_selectedOptionIndex];
            _vocalTrack?.SetGuidePitchPart(opt.HarmonyPartIndex);
            _statusChanged?.Invoke(opt.Label, opt.AccentColor);
        }
    }
}
