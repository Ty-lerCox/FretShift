#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using YARG.Core.Chart.RealGuitar;
using YARG.Core.Engine.ProGuitar.Detection;
using YARG.Core.Input;
using YARG.Core.Logging;
using YARG.Gameplay.Player;
using YARG.Menu.Navigation;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    /// <summary>
    /// FretShift V3 M3 Expressive 2-Step Real Guitar Tuner &amp; Post-Capo Intonation Check:
    /// - Step 1: Open-String Tune (Capo OFF) with automatic Capo-Left-On Guard (warns if a capo is clamped on Frets 1..7).
    /// - Step 2: Clamp Capo on Fret N &amp; Fast 3-Second 6-String Strum Check (evaluates per-string cent offsets against
    ///   expected capo pitch, auto-starts when clean within [-15c, +20c], and holds with physical seating coaching +
    ///   1-click [YELLOW] Auto-Trim Capo Pitch capped at +/-30c only when a string exceeds +20c sharp or -15c flat).
    /// - Also tracks <c>LastCapoByInput</c> alongside <c>LastTuned</c> so switching between Open Neck and Capo songs
    ///   always prompts to clamp, move, or remove the physical capo.
    /// </summary>
    public sealed class RealGuitarTuner : MonoBehaviour
    {
        private const double IN_TUNE_CENTS = 4.0;
        private const float HOLD_IN_TUNE = 0.35f;
        private const float START_DELAY = 0.75f;
        private const float CAPO_CLEAN_HOLD = 0.65f;
        private const float REMOVE_CAPO_AUTO_SECONDS = 2.6f;
        private const double HEARD_DB = -50.0;

        private enum TunerPhase
        {
            OpenTune,
            CapoStrumCheck,
            RemoveCapoPrompt,
            Done,
        }

        // Open-string tuning key last verified per input device during this session
        private static readonly Dictionary<string, string> LastTuned = new();
        // Effective physical capo fret last verified per input device during this session
        private static readonly Dictionary<string, int> LastCapoByInput = new();

        private static readonly string[] NoteNames = { "C", "Db", "D", "Eb", "E", "F", "Gb", "G", "Ab", "A", "Bb", "B" };

        private static Color[] StringColors
        {
            get
            {
                var colors = new Color[6];
                for (int i = 0; i < colors.Length; i++)
                {
                    colors[i] = YARG.Settings.SettingsManager.SettingContainer.GetRealGuitarStringColor(i);
                }
                return colors;
            }
        }

        private sealed class Panel
        {
            public ProGuitarPlayer Player = null!;
            public RealGuitarListener? Listener => Player.Listener;
            public RealGuitarListener? TuningOn;
            public string OpenKey = string.Empty;
            public int EffectiveCapo;
            public int PreviousCapo;
            public double[] OpenTargets = Array.Empty<double>();
            public double[] CapoTargets = Array.Empty<double>();
            public double[] MeasuredCapoCents = new double[6];
            public bool[] OpenDone = Array.Empty<bool>();

            public TunerPhase Phase;
            public int Current;
            public float InTuneFor;
            public float PhaseReadyTimer;
            public double ShownCents = double.NaN;
            public bool Heard;
            public int SuspectedCapoFrames;
            public int SuspectedCapoFret;
            public double RecommendedTrimCents;
            public bool HasSharpCapoHold;

            public TextMeshProUGUI StepBadgeTxt = null!;
            public SdfRoundedImage StepBadgeBg = null!;
            public TextMeshProUGUI TitleTxt = null!;
            public TextMeshProUGUI SubBannerTxt = null!;
            public Image Dot = null!;
            public TextMeshProUGUI InputText = null!;
            public SdfRoundedImage[] Boxes = Array.Empty<SdfRoundedImage>();
            public Image[] BoxStripes = Array.Empty<Image>();
            public TextMeshProUGUI[] BoxNotes = Array.Empty<TextMeshProUGUI>();
            public TextMeshProUGUI[] BoxStatus = Array.Empty<TextMeshProUGUI>();
            public TextMeshProUGUI Prompt = null!;
            public TextMeshProUGUI BigNote = null!;
            public TextMeshProUGUI CentsText = null!;
            public RectTransform NeedleRect = null!;
            public Image NeedleImage = null!;
            public SdfRoundedImage AutoTrimBtn = null!;
            public TextMeshProUGUI AutoTrimBtnTxt = null!;
            public SdfRoundedImage RestrumBtn = null!;
            public TextMeshProUGUI Footer = null!;

            public bool AllDone => Phase == TunerPhase.Done && Listener != null;
        }

        /// <summary>The tuner on screen, if any (the pause button skips it instead of pausing).</summary>
        public static RealGuitarTuner? Active { get; private set; }

        private readonly List<Panel> _panels = new();
        private GameManager _gameManager = null!;
        private float _allDoneFor = -1f;
        private bool _finished;

        public static void ShowIfNeeded(GameManager gameManager, IEnumerable<BasePlayer> players)
        {
            var needed = new List<(ProGuitarPlayer Guitar, bool NeedsOpenTune, int LastCapo)>();
            foreach (var player in players)
            {
                if (player is not ProGuitarPlayer guitar || !guitar.WantsListening)
                {
                    continue;
                }

                if (guitar.Listener == null)
                {
                    needed.Add((guitar, true, 0));
                    continue;
                }

                string openKey = TuningKey(guitar.GetTuningTargets());
                int effCapo = Math.Max(0, guitar.ActiveTransposePlan.EffectiveCapo);
                bool openAlreadyTuned = LastTuned.TryGetValue(guitar.InputName, out var lastKey) && lastKey == openKey;
                int prevCapo = LastCapoByInput.TryGetValue(guitar.InputName, out int lc) ? lc : 0;
                bool capoMatches = LastCapoByInput.ContainsKey(guitar.InputName)
                    ? prevCapo == effCapo
                    : effCapo == 0;

                if (openAlreadyTuned && capoMatches)
                {
                    continue;
                }

                needed.Add((guitar, !openAlreadyTuned, prevCapo));
            }

            if (needed.Count == 0)
            {
                return;
            }

            var host = new GameObject("Real Guitar Tuner");
            var tuner = host.AddComponent<RealGuitarTuner>();
            tuner.Begin(gameManager, needed);
        }

        private void Begin(GameManager gameManager, List<(ProGuitarPlayer Guitar, bool NeedsOpenTune, int LastCapo)> entries)
        {
            _gameManager = gameManager;
            _gameManager.OverridePause();
            Active = this;

            Navigator.Instance.PushSchemeImmediate(new NavigationScheme(new()
            {
                new NavigationScheme.Entry(MenuAction.Green, "Menu.Common.Confirm", () => Finish(skipped: true)),
                new NavigationScheme.Entry(MenuAction.Yellow, "Menu.Common.Select", ApplyAutoTrimForActivePanels),
                new NavigationScheme.Entry(MenuAction.Blue, "Menu.Common.Select", ResetStrumCheckForActivePanels),
                new NavigationScheme.Entry(MenuAction.Red, "Menu.Common.Back", QuitSong),
            }, false));
            YargLogger.LogFormatInfo("Real guitar: guided tuner/capo check before song ({0} player(s))", entries.Count);

            EnsureEventSystem();
            MaterialLayout.ConfigureOverlayCanvas(gameObject, sortingOrder: 500, useV3Native1080p: true);
            var root = (RectTransform) transform;

            var dim = MaterialLayout.CreateChild(root, "DimScrim");
            MaterialLayout.Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = MaterialTokens.Hex("#0F0E10", 0.76f);

            var row = MaterialLayout.CreateChild(root, "PlayersRow");
            MaterialLayout.Stretch(row, 48f, 40f, 48f, 40f);
            MaterialLayout.AddHLayout(row, spacing: 32f, align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);

            foreach (var (guitar, needsOpen, prevCapo) in entries)
            {
                var openTargets = guitar.GetTuningTargets();
                var capoTargets = guitar.GetCapoTuningTargets();
                int effCapo = Math.Max(0, guitar.ActiveTransposePlan.EffectiveCapo);

                TunerPhase initialPhase = needsOpen
                    ? TunerPhase.OpenTune
                    : (effCapo > 0 ? TunerPhase.CapoStrumCheck : TunerPhase.RemoveCapoPrompt);

                var panel = new Panel
                {
                    Player = guitar,
                    OpenKey = TuningKey(openTargets),
                    EffectiveCapo = effCapo,
                    PreviousCapo = prevCapo,
                    OpenTargets = openTargets,
                    CapoTargets = capoTargets,
                    MeasuredCapoCents = new double[openTargets.Length],
                    OpenDone = new bool[openTargets.Length],
                    Phase = initialPhase,
                };
                for (int i = 0; i < panel.MeasuredCapoCents.Length; i++)
                {
                    panel.MeasuredCapoCents[i] = double.NaN;
                }

                BuildPanel(row, panel);
                _panels.Add(panel);
                if (panel.Listener != null)
                {
                    EnterPhase(panel, initialPhase);
                }
                else
                {
                    ShowMissingInput(panel);
                }
            }
        }

        private void Update()
        {
            if (_finished)
            {
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                {
                    Finish(skipped: true);
                    return;
                }
                if (keyboard.yKey.wasPressedThisFrame)
                {
                    ApplyAutoTrimForActivePanels();
                }
                if (keyboard.rKey.wasPressedThisFrame)
                {
                    ResetStrumCheckForActivePanels();
                }
            }

            float dt = Time.unscaledDeltaTime;
            bool allDone = true;
            foreach (var panel in _panels)
            {
                UpdatePanel(panel, dt);
                if (!panel.AllDone) allDone = false;
            }

            if (allDone)
            {
                if (_allDoneFor < 0f) _allDoneFor = 0f;
                _allDoneFor += dt;
                if (_allDoneFor >= START_DELAY)
                {
                    Finish(skipped: false);
                }
            }
        }

        public void OnPausePressed() => Finish(skipped: true);

        private void QuitSong()
        {
            Finish(skipped: true, quitting: true);
            _gameManager.ForceQuitSong();
        }

        private void ApplyAutoTrimForActivePanels()
        {
            foreach (var panel in _panels)
            {
                if (panel.Phase == TunerPhase.CapoStrumCheck && panel.EffectiveCapo > 0 && Math.Abs(panel.RecommendedTrimCents) >= 1.0)
                {
                    ApplyPanelAutoTrim(panel);
                }
            }
        }

        private void ApplyPanelAutoTrim(Panel panel)
        {
            double applied = RealGuitarTranspose.ClampCapoTrimCents(panel.RecommendedTrimCents);
            panel.Player.SetCapoTrimCents(applied);
            if (!string.IsNullOrEmpty(panel.Player.InputName))
            {
                LastCapoByInput[panel.Player.InputName] = panel.EffectiveCapo;
            }
            panel.HasSharpCapoHold = false;
            panel.AutoTrimBtn.gameObject.SetActive(false);
            panel.RestrumBtn.gameObject.SetActive(false);
            panel.CentsText.text = $"<color=#7FD6A0>Auto-Trim {applied:+0;-0}c Applied - Chord Hit Window Centered!</color>";
            panel.Footer.text = "Starting the song...";
            panel.Phase = TunerPhase.Done;
        }

        private void ResetStrumCheckForActivePanels()
        {
            foreach (var panel in _panels)
            {
                if (panel.Phase == TunerPhase.CapoStrumCheck)
                {
                    EnterPhase(panel, TunerPhase.CapoStrumCheck);
                }
            }
        }

        private void EnterPhase(Panel panel, TunerPhase phase)
        {
            panel.Phase = phase;
            panel.PhaseReadyTimer = 0f;
            panel.InTuneFor = 0f;
            panel.ShownCents = double.NaN;
            panel.SuspectedCapoFrames = 0;
            panel.SuspectedCapoFret = 0;
            panel.HasSharpCapoHold = false;
            panel.RecommendedTrimCents = 0.0;
            panel.AutoTrimBtn.gameObject.SetActive(false);
            panel.RestrumBtn.gameObject.SetActive(false);
            panel.NeedleImage.enabled = false;

            var plan = panel.Player.ActiveTransposePlan;
            var standard = new double[panel.OpenTargets.Length];
            for (int s = 0; s < standard.Length; s++)
            {
                standard[s] = (panel.Player.IsBassPart ? new[] { 28, 33, 38, 43 } : new[] { 40, 45, 50, 55, 59, 64 })[s];
            }
            string baseTuningName = TuningName(panel.OpenTargets, standard);

            switch (phase)
            {
                case TunerPhase.OpenTune:
                {
                    panel.StepBadgeBg.color = panel.EffectiveCapo > 0 ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh;
                    panel.StepBadgeTxt.color = panel.EffectiveCapo > 0 ? MaterialTokens.Primary : MaterialTokens.OnSurface;
                    panel.StepBadgeTxt.text = panel.EffectiveCapo > 0
                        ? "STEP 1 OF 2: TAKE CAPO OFF FIRST"
                        : "OPEN-STRING TUNE (NO CAPO)";
                    panel.TitleTxt.text = $"{baseTuningName} (Tune Open Strings)";
                    panel.SubBannerTxt.text = panel.EffectiveCapo > 0
                        ? $"Tune open strings first, then Step 2 checks Capo Fret {panel.EffectiveCapo} intonation"
                        : plan.FormatPlainEnglishBanner();

                    for (int i = 0; i < panel.OpenTargets.Length; i++)
                    {
                        panel.BoxNotes[i].text = NoteName(panel.OpenTargets[i]);
                    }
                    SelectOpenString(panel, 0);
                    break;
                }

                case TunerPhase.CapoStrumCheck:
                {
                    panel.StepBadgeBg.color = MaterialTokens.Primary;
                    panel.StepBadgeTxt.color = MaterialTokens.OnPrimary;
                    panel.StepBadgeTxt.text = $"STEP 2: CLAMP CAPO ON FRET {panel.EffectiveCapo}";
                    panel.TitleTxt.text = $"Clamp Capo on Fret {panel.EffectiveCapo} & Quick Strum";
                    panel.SubBannerTxt.text = plan.FormatPlainEnglishBanner();
                    panel.BigNote.text = $"CAPO {panel.EffectiveCapo}";
                    panel.Prompt.text = $"Brush or strum all {panel.CapoTargets.Length} strings once to verify capo intonation (~3 sec)";
                    panel.CentsText.text = "Listening for capoed strings...";
                    panel.Footer.text = "[GREEN] Skip & Start Now  \u00B7  [RED] Leave Song";
                    panel.RestrumBtn.gameObject.SetActive(true);

                    for (int i = 0; i < panel.CapoTargets.Length; i++)
                    {
                        panel.MeasuredCapoCents[i] = double.NaN;
                        panel.BoxNotes[i].text = NoteName(panel.CapoTargets[i]);
                        panel.BoxStatus[i].text = "Strum";
                        panel.BoxStatus[i].color = MaterialTokens.OnSurfaceVariant;
                        panel.Boxes[i].color = MaterialTokens.SurfaceContainer;
                        panel.Boxes[i].SetBorder(1.5f, MaterialTokens.PrimarySubtleRing);
                        var stripe = StringColors[i % StringColors.Length];
                        stripe.a = 0.85f;
                        panel.BoxStripes[i].color = stripe;
                    }

                    if (panel.Listener != null)
                    {
                        panel.Listener.StartCapoStrumCheck(panel.CapoTargets);
                        panel.TuningOn = panel.Listener;
                    }
                    break;
                }

                case TunerPhase.RemoveCapoPrompt:
                {
                    panel.StepBadgeBg.color = MaterialTokens.TertiaryContainer;
                    panel.StepBadgeTxt.color = MaterialTokens.StageSage;
                    panel.StepBadgeTxt.text = "OPEN NECK CHECK";
                    panel.TitleTxt.text = "Take Your Capo OFF (Open Neck Song)";
                    panel.SubBannerTxt.text = panel.PreviousCapo > 0
                        ? $"Previous song used Capo Fret {panel.PreviousCapo} \u00B7 {plan.FormatPlainEnglishBanner()}"
                        : plan.FormatPlainEnglishBanner();
                    panel.BigNote.text = "OPEN";
                    panel.Prompt.text = "Remove your physical capo - strumming open or starting automatically...";
                    panel.CentsText.text = "<color=#7FD6A0>Open tuning already verified</color>";

                    for (int i = 0; i < panel.OpenTargets.Length; i++)
                    {
                        panel.MeasuredCapoCents[i] = double.NaN;
                        panel.BoxNotes[i].text = NoteName(panel.OpenTargets[i]);
                        panel.BoxStatus[i].text = "Open";
                        panel.BoxStatus[i].color = MaterialTokens.StageSage;
                        panel.Boxes[i].color = MaterialTokens.SurfaceContainer;
                    }

                    if (panel.Listener != null)
                    {
                        panel.Listener.StartCapoStrumCheck(panel.OpenTargets);
                        panel.TuningOn = panel.Listener;
                    }
                    break;
                }

                case TunerPhase.Done:
                {
                    panel.NeedleImage.enabled = false;
                    panel.AutoTrimBtn.gameObject.SetActive(false);
                    panel.RestrumBtn.gameObject.SetActive(false);
                    break;
                }
            }
        }

        private void UpdatePanel(Panel panel, float dt)
        {
            panel.Player.RefreshInput();
            var listener = panel.Listener;
            if (listener != null && listener.Opening)
            {
                panel.InputText.text = "Opening guitar input...";
                panel.NeedleImage.enabled = false;
                return;
            }
            if (listener == null || listener.InputFailed)
            {
                if (panel.Heard || panel.TuningOn != null)
                {
                    panel.Heard = false;
                    panel.TuningOn = null;
                    panel.Dot.color = MaterialTokens.ErrorWarmCrimson;
                }
                panel.InputText.text = listener == null ? "Can't open guitar input" : "Lost guitar input";
                panel.Prompt.text = "Plug your guitar in, check Settings > Sound > Guitar Input, and close any other app using it.";
                panel.NeedleImage.enabled = false;
                return;
            }

            if (panel.TuningOn != listener)
            {
                panel.InputText.text = "Waiting for guitar signal...";
                EnterPhase(panel, panel.Phase == TunerPhase.Done ? TunerPhase.OpenTune : panel.Phase);
            }

            if (!panel.Heard && listener.LevelDb > HEARD_DB)
            {
                panel.Heard = true;
                panel.Dot.color = MaterialTokens.StageSage;
                panel.InputText.text = "Hearing your guitar";
            }

            switch (panel.Phase)
            {
                case TunerPhase.OpenTune:
                    UpdateOpenTuneStep(panel, listener, dt);
                    break;
                case TunerPhase.CapoStrumCheck:
                    UpdateCapoStrumStep(panel, listener, dt);
                    break;
                case TunerPhase.RemoveCapoPrompt:
                    UpdateRemoveCapoStep(panel, listener, dt);
                    break;
            }
        }

        private void UpdateOpenTuneStep(Panel panel, RealGuitarListener listener, float dt)
        {
            double target = panel.OpenTargets[panel.Current];
            double rawHeard = listener.TunerRawMidi;
            double heard = listener.TunerMidi;
            if (double.IsNaN(heard))
            {
                panel.InTuneFor = 0f;
                return;
            }

            // Capo-Left-On Guard: warn immediately if raw pitch sits +1..+7 semitones above open string!
            int suspectedCapo = RealGuitarNoteDetector.DetectSuspectedCapoFret(target, rawHeard);
            if (suspectedCapo > 0)
            {
                panel.SuspectedCapoFret = suspectedCapo;
                panel.SuspectedCapoFrames = Math.Min(10, panel.SuspectedCapoFrames + 1);
                if (panel.SuspectedCapoFrames >= 2)
                {
                    panel.InTuneFor = 0f;
                    panel.NeedleImage.enabled = false;
                    panel.CentsText.text = $"<color=#F5BC4E>Sounds like a Capo is clamped on Fret {suspectedCapo}! Take capo OFF first.</color>";
                    return;
                }
            }
            else
            {
                panel.SuspectedCapoFrames = 0;
            }

            double cents = (heard - target) * 100.0;
            panel.ShownCents = double.IsNaN(panel.ShownCents) ? cents : panel.ShownCents + (cents - panel.ShownCents) * 0.35;
            PositionNeedle(panel, panel.ShownCents, IN_TUNE_CENTS);

            bool inTune = Math.Abs(panel.ShownCents) <= IN_TUNE_CENTS;
            int rounded = (int) Math.Round(panel.ShownCents);
            panel.CentsText.text = inTune
                ? "<color=#7FD6A0>In tune</color>"
                : rounded < 0
                    ? $"{-rounded} cents flat - tighten peg"
                    : $"{rounded} cents sharp - loosen peg";

            if (inTune)
            {
                panel.InTuneFor += dt;
                if (panel.InTuneFor >= HOLD_IN_TUNE)
                {
                    panel.OpenDone[panel.Current] = true;
                    int next = Array.IndexOf(panel.OpenDone, false);
                    if (next >= 0)
                    {
                        SelectOpenString(panel, next);
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(panel.Player.InputName))
                        {
                            LastTuned[panel.Player.InputName] = panel.OpenKey;
                        }
                        RefreshOpenBoxes(panel);

                        if (panel.EffectiveCapo > 0)
                        {
                            EnterPhase(panel, TunerPhase.CapoStrumCheck);
                        }
                        else
                        {
                            if (!string.IsNullOrEmpty(panel.Player.InputName))
                            {
                                LastCapoByInput[panel.Player.InputName] = 0;
                            }
                            panel.Player.SetCapoTrimCents(0.0);
                            panel.Footer.text = "All strings in tune - starting the song!";
                            panel.Phase = TunerPhase.Done;
                        }
                    }
                }
            }
            else
            {
                panel.InTuneFor = 0f;
            }
        }

        private void UpdateCapoStrumStep(Panel panel, RealGuitarListener listener, float dt)
        {
            int count = listener.CopyCapoStrumCents(panel.MeasuredCapoCents);
            if (count <= 0)
            {
                return;
            }

            var eval = RealGuitarNoteDetector.EvaluateCapoIntonation(
                panel.MeasuredCapoCents.AsSpan(0, count),
                sharpHoldCents: RealGuitarTranspose.STRUM_CHECK_HOLD_SHARP_CENTS,
                flatHoldCents: RealGuitarTranspose.STRUM_CHECK_HOLD_FLAT_CENTS,
                maxTrimCents: RealGuitarTranspose.MAX_CAPO_TRIM_CENTS);

            for (int i = 0; i < count && i < panel.Boxes.Length; i++)
            {
                double c = panel.MeasuredCapoCents[i];
                if (!double.IsFinite(c))
                {
                    panel.BoxStatus[i].text = "Strum";
                    panel.BoxStatus[i].color = MaterialTokens.OnSurfaceMuted;
                    panel.Boxes[i].color = MaterialTokens.SurfaceContainer;
                    continue;
                }

                int rc = (int) Math.Round(c);
                bool warn = c > RealGuitarTranspose.STRUM_CHECK_HOLD_SHARP_CENTS ||
                            c < RealGuitarTranspose.STRUM_CHECK_HOLD_FLAT_CENTS;
                bool mild = !warn && Math.Abs(c) > 12.0;

                panel.BoxStatus[i].text = $"{rc:+0;-0;0}c";
                panel.BoxStatus[i].color = warn
                    ? MaterialTokens.ErrorWarmCrimson
                    : mild
                        ? MaterialTokens.Primary
                        : MaterialTokens.StageSage;
                panel.Boxes[i].color = warn
                    ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.14f)
                    : MaterialTokens.SurfaceContainerHigh;
                panel.Boxes[i].SetBorder(1.5f, warn ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.StageSage);
            }

            if (eval.MeasuredCount == 0)
            {
                return;
            }

            PositionNeedle(panel, eval.WorstCents, RealGuitarTranspose.STRUM_CHECK_HOLD_SHARP_CENTS);
            panel.RecommendedTrimCents = eval.RecommendedTrimCents;

            if (eval.NeedsAttention)
            {
                panel.PhaseReadyTimer = 0f;
                panel.HasSharpCapoHold = true;
                int worstStrNum = count - eval.WorstStringIndex;
                string worstNote = eval.WorstStringIndex >= 0 && eval.WorstStringIndex < panel.CapoTargets.Length
                    ? NoteName(panel.CapoTargets[eval.WorstStringIndex])
                    : "String";
                int worstRounded = (int) Math.Round(eval.WorstCents);
                int trimRounded = (int) Math.Round(eval.RecommendedTrimCents);

                panel.CentsText.text = worstRounded > 0
                    ? $"<color=#F26D63>String {worstStrNum} ({worstNote}) pulled +{worstRounded}c sharp by capo!</color>"
                    : $"<color=#F26D63>String {worstStrNum} ({worstNote}) reading {worstRounded}c flat!</color>";
                panel.Prompt.text = $"Seat capo straight down right behind Fret {panel.EffectiveCapo} wire & re-strum, OR apply 1-click Auto-Trim:";

                bool canTrim = Math.Abs(trimRounded) >= 1;
                panel.AutoTrimBtn.gameObject.SetActive(canTrim);
                if (canTrim)
                {
                    panel.AutoTrimBtnTxt.text = $"[Y] Auto-Trim Capo Pitch ({trimRounded:+0;-0}c)";
                }
                panel.Footer.text = "[YELLOW] Auto-Trim Capo Pitch  \u00B7  [BLUE] Clear & Re-Strum  \u00B7  [GREEN] Start Anyway";
                return;
            }

            panel.AutoTrimBtn.gameObject.SetActive(false);
            int avgRounded = (int) Math.Round(eval.AverageCents);
            if (eval.StrumQuorumReached)
            {
                panel.PhaseReadyTimer += dt;
                panel.CentsText.text = $"<color=#7FD6A0>Capo Fret {panel.EffectiveCapo} Seated Cleanly ({avgRounded:+0;-0;0}c avg)!</color>";
                if (panel.PhaseReadyTimer >= CAPO_CLEAN_HOLD)
                {
                    panel.Player.SetCapoTrimCents(0.0);
                    if (!string.IsNullOrEmpty(panel.Player.InputName))
                    {
                        LastCapoByInput[panel.Player.InputName] = panel.EffectiveCapo;
                    }
                    panel.Footer.text = "Capo intonation verified - starting the song!";
                    panel.Phase = TunerPhase.Done;
                }
            }
            else
            {
                panel.CentsText.text = $"Heard {eval.MeasuredCount}/{count} strings ({avgRounded:+0;-0;0}c avg) - finish brushing across strings";
            }
        }

        private void UpdateRemoveCapoStep(Panel panel, RealGuitarListener listener, float dt)
        {
            panel.PhaseReadyTimer += dt;
            int count = listener.CopyCapoStrumCents(panel.MeasuredCapoCents);
            int cleanOpenHeard = 0;
            for (int i = 0; i < count; i++)
            {
                if (double.IsFinite(panel.MeasuredCapoCents[i]) && Math.Abs(panel.MeasuredCapoCents[i]) <= 25.0)
                {
                    cleanOpenHeard++;
                }
            }

            if (cleanOpenHeard >= 1 || panel.PhaseReadyTimer >= REMOVE_CAPO_AUTO_SECONDS)
            {
                panel.Player.SetCapoTrimCents(0.0);
                if (!string.IsNullOrEmpty(panel.Player.InputName))
                {
                    LastCapoByInput[panel.Player.InputName] = 0;
                }
                panel.Footer.text = "Open neck ready - starting the song!";
                panel.Phase = TunerPhase.Done;
            }
        }

        private static void PositionNeedle(Panel panel, double cents, double greenWindowCents)
        {
            double clamped = Math.Clamp(cents, -50.0, 50.0);
            bool green = Math.Abs(cents) <= greenWindowCents;
            panel.NeedleImage.enabled = true;
            panel.NeedleImage.color = green
                ? MaterialTokens.StageSage
                : Math.Abs(cents) > 30.0
                    ? MaterialTokens.ErrorWarmCrimson
                    : MaterialTokens.Primary;
            var parent = (RectTransform) panel.NeedleRect.parent;
            float width = parent.rect.width;
            panel.NeedleRect.anchoredPosition = new Vector2((float) (clamped / 50.0) * width / 2f, 0f);
        }

        private static void ShowMissingInput(Panel panel)
        {
            panel.InputText.text = "Can't open guitar input";
            panel.BigNote.text = "-";
            panel.Prompt.text = "Plug your guitar in, check Settings > Sound > Guitar Input, and close any other program using it.";
            panel.Footer.text = "Press [GREEN] or Enter to play without guitar audio detection";
            panel.NeedleImage.enabled = false;
            panel.AutoTrimBtn.gameObject.SetActive(false);
            panel.RestrumBtn.gameObject.SetActive(false);
        }

        private void SelectOpenString(Panel panel, int stringIndex)
        {
            if (panel.Listener == null)
            {
                return;
            }

            panel.Current = stringIndex;
            panel.InTuneFor = 0f;
            panel.ShownCents = double.NaN;
            panel.SuspectedCapoFrames = 0;
            panel.NeedleImage.enabled = false;
            panel.CentsText.text = " ";
            panel.Listener.StartTuning(panel.OpenTargets[stringIndex]);
            panel.TuningOn = panel.Listener;
            panel.BigNote.text = NoteName(panel.OpenTargets[stringIndex]);

            int count = panel.OpenTargets.Length;
            string openSuffix = panel.EffectiveCapo > 0 ? "open (keep capo OFF for Step 1)" : "open";
            panel.Prompt.text = stringIndex == 0
                ? $"Pluck the low string, {openSuffix}"
                : stringIndex == count - 1
                    ? $"Pluck the high string, {openSuffix}"
                    : $"Pluck string {count - stringIndex}, {openSuffix}";
            RefreshOpenBoxes(panel);
        }

        private static void RefreshOpenBoxes(Panel panel)
        {
            for (int i = 0; i < panel.Boxes.Length; i++)
            {
                bool current = i == panel.Current && panel.Phase == TunerPhase.OpenTune;
                bool done = panel.OpenDone[i];
                panel.Boxes[i].color = current ? MaterialTokens.SurfaceContainerHigh : MaterialTokens.SurfaceContainer;
                panel.Boxes[i].SetBorder(
                    current ? 2f : 1f,
                    current ? StringColors[i % StringColors.Length] : (done ? MaterialTokens.StageSage : MaterialTokens.OutlineVariant));
                var stripe = StringColors[i % StringColors.Length];
                stripe.a = done || current ? 1f : 0.4f;
                panel.BoxStripes[i].color = stripe;
                panel.BoxStatus[i].text = done ? "In tune" : current ? "Pluck" : " ";
                panel.BoxStatus[i].color = done ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant;
            }
        }

        private void Finish(bool skipped, bool quitting = false)
        {
            if (_finished)
            {
                return;
            }
            _finished = true;
            if (Active == this)
            {
                Active = null;
            }
            Navigator.Instance.PopScheme();

            foreach (var panel in _panels)
            {
                panel.Listener?.StopTuning();
                panel.Player.OnTuningFinished();
                if (!skipped && panel.Listener != null && !string.IsNullOrEmpty(panel.Player.InputName))
                {
                    LastTuned[panel.Player.InputName] = panel.OpenKey;
                    LastCapoByInput[panel.Player.InputName] = panel.EffectiveCapo;
                }
            }

            YargLogger.LogInfo(quitting
                ? "Real guitar: left the song from the tuner"
                : skipped
                    ? "Real guitar: tuner/capo check skipped"
                    : "Real guitar: open tuning & capo intonation verified, starting song");
            if (!quitting)
            {
                _gameManager.OverrideResume();
            }
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
                Navigator.Instance?.PopScheme();
            }
            if (!_finished && _gameManager != null)
            {
                foreach (var panel in _panels)
                {
                    panel.Listener?.StopTuning();
                }
            }
        }

        public static string TuningKey(double[] targets)
        {
            var parts = new string[targets.Length];
            for (int i = 0; i < targets.Length; i++)
            {
                parts[i] = Math.Round(targets[i] * 100).ToString();
            }
            return string.Join(",", parts);
        }

        private static string NoteName(double midi)
        {
            int note = (int) Math.Round(midi);
            return NoteNames[((note % 12) + 12) % 12];
        }

        /// <summary>"E standard", "Eb standard", "Drop D", or the notes, low to high.</summary>
        public static string TuningName(double[] targets, double[] standard)
        {
            int count = targets.Length;
            var offsets = new int[count];
            for (int i = 0; i < count; i++)
            {
                offsets[i] = (int) Math.Round(targets[i]) - (int) Math.Round(standard[i]);
            }

            bool allSame = true;
            for (int i = 1; i < count; i++) if (offsets[i] != offsets[0]) allSame = false;
            if (allSame)
            {
                return NoteName(standard[0] + offsets[0]) + " standard";
            }

            bool drop = offsets[0] == offsets[1] - 2;
            for (int i = 2; i < count; i++) if (offsets[i] != offsets[1]) drop = false;
            if (drop)
            {
                return "Drop " + NoteName(targets[0]);
            }

            var names = new string[count];
            for (int i = 0; i < count; i++) names[i] = NoteName(targets[i]);
            return string.Join(" ", names);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }
            var go = new GameObject("Real Guitar Tuner Events");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildPanel(RectTransform parent, Panel panel)
        {
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                "TunerPanelV3",
                MaterialTokens.GlassModalLow,
                radius: 36f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1.5f,
                shadowSoftness: 38f,
                shadowOffsetY: -16f,
                shadowAlpha: 0.65f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(card, width: 860f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 14f, padding: new RectOffset(36, 36, 30, 28), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Top Row: Step Pill + Input Signal Status
            var topRow = MaterialLayout.CreateChild(card, "TopStatusRow");
            MaterialLayout.SetLayout(topRow, height: 32f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topRow, spacing: 12f, align: TextAnchor.MiddleLeft);

            panel.StepBadgeBg = MaterialLayout.CreateSdfPill(topRow, "StepBadge", MaterialTokens.PrimaryContainer);
            MaterialLayout.SetLayout(panel.StepBadgeBg, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(panel.StepBadgeBg, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            panel.StepBadgeTxt = MaterialLayout.CreateText(panel.StepBadgeBg.rectTransform, "STEP 1", 12.5f, MaterialTokens.Primary, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(panel.StepBadgeTxt, height: 18f);

            MaterialLayout.CreateSpacer(topRow, flexW: true);

            var statusPill = MaterialLayout.CreateSdfPill(topRow, "SignalPill", MaterialTokens.SurfaceContainer).rectTransform;
            MaterialLayout.SetLayout(statusPill, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(statusPill, spacing: 8f, padding: new RectOffset(12, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var dotRt = MaterialLayout.CreateStatusDot(statusPill, MaterialTokens.ErrorWarmCrimson, size: 9f);
            panel.Dot = dotRt.GetComponent<Image>();
            panel.InputText = MaterialLayout.CreateText(statusPill, "Waiting for guitar signal...", 13.5f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(panel.InputText, height: 19f);

            // Title & Plain-English Capo/Drop-Pedal Subtitle
            var titleCol = MaterialLayout.CreateChild(card, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 4f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var whoTxt = MaterialLayout.CreateText(titleCol, $"{panel.Player.Player.Profile.Name} \u00B7 Real Guitar Setup", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
            MaterialLayout.SetLayout(whoTxt, height: 19f, flexW: 1f, flexH: 0f);

            panel.TitleTxt = MaterialLayout.CreateDisplayText(titleCol, "E standard", 34f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(panel.TitleTxt, height: MaterialLayout.SafeLineHeight(34f), flexW: 1f, flexH: 0f);

            panel.SubBannerTxt = MaterialLayout.CreateText(titleCol, string.Empty, 15f, MaterialTokens.Primary, FontWeight.SemiBold);
            MaterialLayout.SetLayout(panel.SubBannerTxt, height: 22f, flexW: 1f, flexH: 0f);

            // 6-String Interactive Boxes
            var stringsRow = MaterialLayout.CreateChild(card, "StringsRow");
            MaterialLayout.SetLayout(stringsRow, height: 96f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(stringsRow, spacing: 10f, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);

            int count = panel.OpenTargets.Length;
            panel.Boxes = new SdfRoundedImage[count];
            panel.BoxStripes = new Image[count];
            panel.BoxNotes = new TextMeshProUGUI[count];
            panel.BoxStatus = new TextMeshProUGUI[count];

            for (int i = 0; i < count; i++)
            {
                int capturedIdx = i;
                var box = MaterialLayout.CreateSdfSurface(
                    stringsRow,
                    $"StringBox_{i + 1}",
                    MaterialTokens.SurfaceContainer,
                    radius: 18f,
                    borderColor: MaterialTokens.OutlineVariant,
                    borderThickness: 1f,
                    raycastTarget: true);
                MaterialLayout.SetLayout(box, width: 60f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(box, spacing: 4f, padding: new RectOffset(10, 10, 10, 10), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

                var stripeRt = MaterialLayout.CreateChild(box.rectTransform, "ColorStripe");
                MaterialLayout.SetLayout(stripeRt, height: 6f, flexW: 1f, flexH: 0f);
                panel.BoxStripes[i] = stripeRt.gameObject.AddComponent<Image>();
                panel.BoxStripes[i].color = StringColors[i % StringColors.Length];

                panel.BoxNotes[i] = MaterialLayout.CreateDisplayText(box.rectTransform, NoteName(panel.OpenTargets[i]), 26f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(panel.BoxNotes[i], height: 34f, flexW: 1f, flexH: 0f);

                panel.BoxStatus[i] = MaterialLayout.CreateText(box.rectTransform, " ", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(panel.BoxStatus[i], height: 20f, flexW: 1f, flexH: 0f);

                MaterialLayout.MakeInteractive(box.rectTransform, () =>
                {
                    if (panel.Phase == TunerPhase.OpenTune)
                    {
                        SelectOpenString(panel, capturedIdx);
                    }
                });
                panel.Boxes[i] = box;
            }

            // Center Target / Capo Readout + Coaching Prompt
            panel.Prompt = MaterialLayout.CreateText(card, " ", 17f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.Center, wrap: true);
            MaterialLayout.SetLayout(panel.Prompt, minH: 24f, flexW: 1f, flexH: 0f);

            panel.BigNote = MaterialLayout.CreateDisplayText(card, " ", 64f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(panel.BigNote, height: 74f, flexW: 1f, flexH: 0f);

            panel.CentsText = MaterialLayout.CreateText(card, " ", 19f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, wrap: true);
            panel.CentsText.richText = true;
            MaterialLayout.SetLayout(panel.CentsText, minH: 26f, flexW: 1f, flexH: 0f);

            // Cents Intonation Bar (-50c .. 0c .. +50c, showing +/-35c Chord Hit Boundary!)
            var meterWrap = MaterialLayout.CreateChild(card, "CentsMeterWrap");
            MaterialLayout.SetLayout(meterWrap, height: 54f, flexW: 1f, flexH: 0f);

            var track = MaterialLayout.CreateSdfPill(meterWrap, "MeterTrack", MaterialTokens.SurfaceContainerLowest).rectTransform;
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(0f, 14f);

            var hitZone = MaterialLayout.CreateSdfPill(track, "ChordHitWindow35c", MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.20f)).rectTransform;
            hitZone.anchorMin = new Vector2(0.15f, 0f); // -35c
            hitZone.anchorMax = new Vector2(0.85f, 1f); // +35c
            hitZone.offsetMin = Vector2.zero;
            hitZone.offsetMax = Vector2.zero;

            var cleanZone = MaterialLayout.CreateSdfPill(track, "CleanGreenZone", MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.48f)).rectTransform;
            cleanZone.anchorMin = new Vector2(0.35f, 0f); // -15c
            cleanZone.anchorMax = new Vector2(0.70f, 1f); // +20c
            cleanZone.offsetMin = Vector2.zero;
            cleanZone.offsetMax = Vector2.zero;

            var centerTick = MaterialLayout.CreateChild(meterWrap, "CenterZeroTick");
            centerTick.anchorMin = centerTick.anchorMax = new Vector2(0.5f, 0.5f);
            centerTick.sizeDelta = new Vector2(3f, 38f);
            centerTick.gameObject.AddComponent<Image>().color = MaterialTokens.WithAlpha(MaterialTokens.OnSurface, 0.65f);

            var needle = MaterialLayout.CreateSdfPill(meterWrap, "LiveNeedle", MaterialTokens.Primary).rectTransform;
            needle.anchorMin = needle.anchorMax = new Vector2(0.5f, 0.5f);
            needle.sizeDelta = new Vector2(8f, 46f);
            panel.NeedleRect = needle;
            panel.NeedleImage = needle.GetComponent<Image>();
            panel.NeedleImage.enabled = false;

            var flatLbl = MaterialLayout.CreateText(meterWrap, "-35c Chord Limit (Flat)", 12.5f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, allowOverflow: true);
            flatLbl.rectTransform.anchorMin = flatLbl.rectTransform.anchorMax = new Vector2(0f, 0f);
            flatLbl.rectTransform.pivot = new Vector2(0f, 0f);
            flatLbl.rectTransform.anchoredPosition = Vector2.zero;

            var sharpLbl = MaterialLayout.CreateText(meterWrap, "+35c Chord Limit (Sharp)", 12.5f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.Right, allowOverflow: true);
            sharpLbl.rectTransform.anchorMin = sharpLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            sharpLbl.rectTransform.pivot = new Vector2(1f, 0f);
            sharpLbl.rectTransform.anchoredPosition = Vector2.zero;

            // Action Buttons Row (1-click Auto-Trim + Re-Strum + Skip)
            var actionsRow = MaterialLayout.CreateChild(card, "TunerActionsRow");
            MaterialLayout.SetLayout(actionsRow, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(actionsRow, spacing: 12f, align: TextAnchor.MiddleLeft);

            panel.AutoTrimBtn = MaterialLayout.CreateSdfPill(
                actionsRow,
                "AutoTrimCapoBtn",
                MaterialTokens.Primary,
                shadowSoftness: 16f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.35f,
                shadowIsGoldGlow: true,
                raycastTarget: true);
            MaterialLayout.SetLayout(panel.AutoTrimBtn, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(panel.AutoTrimBtn, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleCenter);
            panel.AutoTrimBtnTxt = MaterialLayout.CreateText(panel.AutoTrimBtn.rectTransform, "Auto-Trim Capo Pitch", 15f, MaterialTokens.OnPrimary, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(panel.AutoTrimBtnTxt, height: 22f);
            MaterialLayout.MakeInteractive(panel.AutoTrimBtn.rectTransform, () => ApplyPanelAutoTrim(panel));
            panel.AutoTrimBtn.gameObject.SetActive(false);

            panel.RestrumBtn = MaterialLayout.CreateSdfPill(actionsRow, "RestrumBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
            MaterialLayout.SetLayout(panel.RestrumBtn, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(panel.RestrumBtn, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            var rsTxt = MaterialLayout.CreateText(panel.RestrumBtn.rectTransform, "Clear & Re-Strum", 14.5f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(rsTxt, height: 20f);
            MaterialLayout.MakeInteractive(panel.RestrumBtn.rectTransform, () => EnterPhase(panel, TunerPhase.CapoStrumCheck));
            panel.RestrumBtn.gameObject.SetActive(false);

            var skipBtn = MaterialLayout.CreateSdfPill(actionsRow, "SkipTunerBtn", MaterialTokens.SurfaceContainer, raycastTarget: true);
            MaterialLayout.SetLayout(skipBtn, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(skipBtn, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            var skTxt = MaterialLayout.CreateText(skipBtn.rectTransform, "Skip Check", 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(skTxt, height: 20f);
            MaterialLayout.MakeInteractive(skipBtn.rectTransform, () => Finish(skipped: true));

            panel.Footer = MaterialLayout.CreateText(actionsRow, "Song starts once strings are verified ([GREEN] skips, [RED] leaves)", 14f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium);
            MaterialLayout.SetLayout(panel.Footer, height: 22f, flexW: 1f, flexH: 0f);
        }
    }
}
