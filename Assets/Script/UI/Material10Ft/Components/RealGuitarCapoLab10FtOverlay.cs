#nullable enable
using System;
using ManagedBass;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Audio.BASS;
using YARG.Core.Chart.RealGuitar;
using YARG.Core.Engine.ProGuitar.Detection;
using YARG.Gameplay.Player;
using YARG.Helpers.Extensions;
using YARG.Settings;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// FretShift 60-Second Interactive "Real Guitar Quick-Start &amp; Capo Lab" Guided Sandbox:
    /// Accessible from First-Time Real Guitar Onboarding, Pre-Song Lobby, Choose How to Play,
    /// Practice Studio, and Settings &gt; Sound &gt; Input &amp; Mic.
    /// Walks players hands-on through:
    ///   1. Plug In &amp; Signal Check (live dBFS meter, channel auto-lock, 0 ms Amp Tone audition)
    ///   2. Open-String Quick Tune (Capo OFF + Capo-Left-On Guard)
    ///   3. Capo Clamp &amp; Live Intonation Demo (auto-detects capo fret + 6-string cents pull vs +/-35c chord wall)
    ///   4. Live Drop-Pedal &amp; Transpose Playground (toggle 0 st / -3 st / -6 st &amp; Keep Capo vs Move Capo live!)
    /// </summary>
    public sealed class RealGuitarCapoLab10FtOverlay : MaterialScreenBase
    {
        private static readonly int[] OpenGuitarMidi = { 40, 45, 50, 55, 59, 64 };
        private static readonly string[] StringLabels = { "6 (Low E)", "5 (A)", "4 (D)", "3 (G)", "2 (B)", "1 (High e)" };
        private static readonly string[] NoteNames = { "C", "Db", "D", "Eb", "E", "F", "Gb", "G", "Ab", "A", "Bb", "B" };

        public static RealGuitarCapoLab10FtOverlay? ActiveInstance { get; private set; }

        private RealGuitarListener? _listener;
        private Action? _onClosed;
        private int _stepIndex;
        private int _openTuneIdx;
        private readonly bool[] _openDone = new bool[6];
        private float _openHold;

        private int _demoCapoFret = 4;
        private int _demoTranspose = -3;
        private bool _demoMovePhysicalCapo;
        private double _demoCapoTrimCents;
        private readonly double[] _measuredCapoCents = { double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN };

        // Procedural warm chord/groove backing loop for Step 4 Drop-Pedal Playground (zero external audio files needed)
        private int _loopStreamHandle;
        private bool _loopPlaying;
        private double _loopPhaseSample;
        private StreamProcedure? _loopStreamProc;

        // UI References
        private MaterialScreenShell _shell = null!;
        private readonly SdfRoundedImage[] _stepPills = new SdfRoundedImage[4];
        private readonly TextMeshProUGUI[] _stepPillTxts = new TextMeshProUGUI[4];

        private TextMeshProUGUI _stepKickerTxt = null!;
        private TextMeshProUGUI _stepTitleTxt = null!;
        private TextMeshProUGUI _stepDescTxt = null!;

        // Live Signal & Tone Strip (persistent across all 4 steps)
        private Image _sigDot = null!;
        private TextMeshProUGUI _sigDeviceTxt = null!;
        private RectTransform _sigMeterFill = null!;
        private TextMeshProUGUI _sigDbTxt = null!;
        private RectTransform _toneGroupHost = null!;

        // Step Dynamic Stage
        private RealGuitarCapoStripWidget _capoStrip = null!;
        private RectTransform _stringsRowHost = null!;
        private readonly SdfRoundedImage[] _strBoxes = new SdfRoundedImage[6];
        private readonly TextMeshProUGUI[] _strNoteTxts = new TextMeshProUGUI[6];
        private readonly TextMeshProUGUI[] _strCentsTxts = new TextMeshProUGUI[6];

        private TextMeshProUGUI _liveReadoutBigTxt = null!;
        private TextMeshProUGUI _liveCoachingTxt = null!;
        private RectTransform _needleRect = null!;
        private Image _needleImg = null!;

        // Step 3/4 Interactive Controls Row
        private RectTransform _playgroundControlsRow = null!;
        private SdfRoundedImage _capoStepPill = null!;
        private TextMeshProUGUI _capoStepTxt = null!;
        private SdfRoundedImage _keyStepPill = null!;
        private TextMeshProUGUI _keyStepTxt = null!;
        private SdfRoundedImage _modeTogglePill = null!;
        private TextMeshProUGUI _modeToggleTxt = null!;
        private SdfRoundedImage _backingLoopPill = null!;
        private TextMeshProUGUI _backingLoopTxt = null!;
        private SdfRoundedImage _autoTrimPill = null!;
        private TextMeshProUGUI _autoTrimTxt = null!;

        private FretActionButton _prevStepBtn = null!;
        private FretActionButton _nextStepBtn = null!;

        protected override int SortingOrder => 162;
        protected override bool UseV3Native1080pCanvas => true;
        protected override bool UseOpaqueTransitionBackdrop => false;

        public static RealGuitarCapoLab10FtOverlay Show(
            int initialCapoFret = 4,
            int initialTranspose = -3,
            Action? onClosed = null)
        {
            if (ActiveInstance != null)
            {
                return ActiveInstance;
            }

            if (SettingsManager.Settings != null && !SettingsManager.Settings.RealGuitarCapoLabSeen.Value)
            {
                SettingsManager.Settings.RealGuitarCapoLabSeen.Value = true;
                SettingsManager.SaveSettings();
            }

            var go = new GameObject("RealGuitarCapoLab10FtOverlay");
            var overlay = go.AddComponent<RealGuitarCapoLab10FtOverlay>();
            overlay._demoCapoFret = Mathf.Clamp(initialCapoFret > 0 ? initialCapoFret : 4, 1, 7);
            overlay._demoTranspose = Mathf.Clamp(initialTranspose != 0 ? initialTranspose : -3, -6, 6);
            overlay._demoMovePhysicalCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            overlay._onClosed = onClosed;
            overlay.ConfigureStep(0);
            return overlay;
        }

        protected override void OnScreenOpened()
        {
            ActiveInstance = this;
            OpenLabListener();
        }

        protected override void OnScreenClosed()
        {
            StopBackingLoop();
            CloseLabListener();
            if (ActiveInstance == this)
            {
                ActiveInstance = null;
            }
        }

        private void OpenLabListener()
        {
            CloseLabListener();
            try
            {
                bool exclusive = SettingsManager.Settings?.RealGuitarExclusive?.Value ?? true;
                _listener = new RealGuitarListener(exclusive, monitorPitchShiftSemitones: 0);
                _listener.SetHearGuitar(true);
                _listener.StartChromaticTuning();
            }
            catch
            {
                _listener = null;
            }
        }

        private void CloseLabListener()
        {
            if (_listener != null)
            {
                _listener.StopTuning();
                _listener.Dispose();
                _listener = null;
            }
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            var dim = host.gameObject.AddComponent<Image>();
            dim.color = MaterialTokens.Hex("#0F0E10", 0.92f);
            dim.raycastTarget = true;

            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 86f,
                ShowSubBar = false,
                FooterHeight = 56f,
                HorizontalPadding = 64f,
                BackdropTexture = V3AssetCache.GetQuickplayStudioBackdrop(),
                BackdropAlpha = 0.24f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.08f,
            });
            _shell.Mount(host);

            BuildTopStepperBar(_shell.TopBarSlot);

            MaterialLayout.AddVLayout(
                _shell.BodySlot,
                spacing: 14f,
                padding: new RectOffset(64, 64, 8, 12),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            BuildSignalAndToneBar(_shell.BodySlot);
            BuildMainInteractiveCard(_shell.BodySlot);
            BuildBottomNavRow(_shell.BodySlot);
        }

        private void BuildTopStepperBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "LabTopBar");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 14f, padding: new RectOffset(64, 64, 14, 4), align: TextAnchor.MiddleLeft);

            var closeBtn = MaterialLayout.CreateSdfPill(bar, "CloseLabBtn", MaterialTokens.SurfaceContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(closeBtn, width: 46f, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(closeBtn, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(closeBtn, "arrow_back", 22f, MaterialTokens.OnSurface);
            MaterialLayout.MakeInteractive(closeBtn, CloseLab);

            var titleCol = MaterialLayout.CreateChild(bar, "LabTitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 1f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);
            var eye = MaterialLayout.CreateText(titleCol, "60-SECOND INTERACTIVE GUIDE", 12f, MaterialTokens.Primary, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(eye, height: 16f);
            var ttl = MaterialLayout.CreateDisplayText(titleCol, "Real Guitar & Capo Lab", 28f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(ttl, height: 34f);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            string[] stepTitles =
            {
                "1. Plug In & Hear",
                "2. Open Tune",
                "3. Capo Intonation",
                "4. Drop-Pedal Lab",
            };
            for (int i = 0; i < 4; i++)
            {
                int captured = i;
                var pill = MaterialLayout.CreateSdfPill(bar, $"StepPill_{i}", MaterialTokens.SurfaceContainer, raycastTarget: true);
                MaterialLayout.SetLayout(pill, height: 40f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(pill, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
                var txt = MaterialLayout.CreateText(pill.rectTransform, stepTitles[i], 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(txt, height: 20f);
                MaterialLayout.MakeInteractive(pill.rectTransform, () => ConfigureStep(captured));
                _stepPills[i] = pill;
                _stepPillTxts[i] = txt;
            }
        }

        private void BuildSignalAndToneBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateSdfSurface(parent, "SignalAndToneBar", MaterialTokens.SurfaceContainerLow, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(bar, height: 64f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(bar, spacing: 16f, padding: new RectOffset(22, 22, 10, 10), align: TextAnchor.MiddleLeft);

            var dotRt = MaterialLayout.CreateStatusDot(bar, MaterialTokens.ErrorWarmCrimson, size: 10f);
            _sigDot = dotRt.GetComponent<Image>();

            _sigDeviceTxt = MaterialLayout.CreateText(bar, "Opening guitar cable...", 14.5f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_sigDeviceTxt, width: 320f, height: 22f, flexW: 0f, flexH: 0f);

            var meterTrack = MaterialLayout.CreateSdfPill(bar, "DbTrack", MaterialTokens.SurfaceContainerLowest).rectTransform;
            MaterialLayout.SetLayout(meterTrack, width: 220f, height: 14f, flexW: 0f, flexH: 0f);
            _sigMeterFill = MaterialLayout.CreateSdfPill(meterTrack, "DbFill", MaterialTokens.StageSage).rectTransform;
            _sigMeterFill.anchorMin = Vector2.zero;
            _sigMeterFill.anchorMax = new Vector2(0.02f, 1f);
            _sigMeterFill.offsetMin = Vector2.zero;
            _sigMeterFill.offsetMax = Vector2.zero;

            _sigDbTxt = MaterialLayout.CreateText(bar, "-60 dB", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(_sigDbTxt, width: 76f, height: 20f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            var toneLbl = MaterialLayout.CreateText(bar, "0 ms Amp:", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(toneLbl, height: 20f);

            _toneGroupHost = MaterialLayout.CreateChild(bar, "LabToneConnected");
            MaterialLayout.SetLayout(_toneGroupHost, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_toneGroupHost, align: TextAnchor.MiddleRight);
        }

        private void BuildMainInteractiveCard(RectTransform parent)
        {
            var card = MaterialLayout.CreateSdfSurface(parent, "LabStageCard", MaterialTokens.SurfaceContainerLow, radius: 32f).rectTransform;
            MaterialLayout.SetLayout(card, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 12f, padding: new RectOffset(30, 30, 22, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _stepKickerTxt = MaterialLayout.CreateText(card, "STEP 1 OF 4", 13f, MaterialTokens.Primary, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_stepKickerTxt, height: 18f, flexW: 1f, flexH: 0f);

            _stepTitleTxt = MaterialLayout.CreateDisplayText(card, "Plug In & Hear Your Guitar", 32f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_stepTitleTxt, height: MaterialLayout.SafeLineHeight(32f), flexW: 1f, flexH: 0f);

            _stepDescTxt = MaterialLayout.CreateText(card, string.Empty, 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(_stepDescTxt, minH: 38f, flexW: 1f, flexH: 0f);

            _capoStrip = new RealGuitarCapoStripWidget(compact: false);
            _capoStrip.Mount(card);

            // 6-String Readout Cards
            _stringsRowHost = MaterialLayout.CreateChild(card, "LabStringsRow");
            MaterialLayout.SetLayout(_stringsRowHost, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_stringsRowHost, spacing: 10f, expandWidth: true, expandHeight: true);

            for (int i = 0; i < 6; i++)
            {
                int captured = i;
                var box = MaterialLayout.CreateSdfSurface(_stringsRowHost, $"LabStr_{i}", MaterialTokens.SurfaceContainer, radius: 16f, borderColor: MaterialTokens.OutlineVariant, borderThickness: 1f, raycastTarget: true);
                MaterialLayout.SetLayout(box, width: 60f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(box, spacing: 3f, padding: new RectOffset(10, 10, 8, 8), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

                var sLbl = MaterialLayout.CreateText(box.rectTransform, StringLabels[i], 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(sLbl, height: 16f, flexW: 1f, flexH: 0f);

                _strNoteTxts[i] = MaterialLayout.CreateDisplayText(box.rectTransform, NoteNames[OpenGuitarMidi[i] % 12], 22f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(_strNoteTxts[i], height: 28f, flexW: 1f, flexH: 0f);

                _strCentsTxts[i] = MaterialLayout.CreateText(box.rectTransform, "-", 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(_strCentsTxts[i], height: 18f, flexW: 1f, flexH: 0f);

                MaterialLayout.MakeInteractive(box.rectTransform, () =>
                {
                    if (_stepIndex == 1)
                    {
                        _openTuneIdx = captured;
                        _listener?.StartTuning(OpenGuitarMidi[captured]);
                        RefreshScreen();
                    }
                });
                _strBoxes[i] = box;
            }

            // Live Pitch & Cents Intonation Bar (-50c .. 0 .. +50c with +/-35c Chord Hit Limit)
            var readoutRow = MaterialLayout.CreateChild(card, "LivePitchRow");
            MaterialLayout.SetLayout(readoutRow, height: 52f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(readoutRow, spacing: 20f, align: TextAnchor.MiddleLeft);

            _liveReadoutBigTxt = MaterialLayout.CreateDisplayText(readoutRow, "Strum Now", 30f, MaterialTokens.Primary, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_liveReadoutBigTxt, width: 230f, height: 40f, flexW: 0f, flexH: 0f);

            var meterWrap = MaterialLayout.CreateChild(readoutRow, "LabCentsMeter");
            MaterialLayout.SetLayout(meterWrap, width: 420f, height: 44f, flexW: 0f, flexH: 0f);
            var track = MaterialLayout.CreateSdfPill(meterWrap, "Track", MaterialTokens.SurfaceContainerLowest).rectTransform;
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(0f, 14f);

            var chordLimitZone = MaterialLayout.CreateSdfPill(track, "Limit35c", MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.22f)).rectTransform;
            chordLimitZone.anchorMin = new Vector2(0.15f, 0f);
            chordLimitZone.anchorMax = new Vector2(0.85f, 1f);
            chordLimitZone.offsetMin = Vector2.zero;
            chordLimitZone.offsetMax = Vector2.zero;

            var greenZone = MaterialLayout.CreateSdfPill(track, "Clean20c", MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.48f)).rectTransform;
            greenZone.anchorMin = new Vector2(0.35f, 0f);
            greenZone.anchorMax = new Vector2(0.70f, 1f);
            greenZone.offsetMin = Vector2.zero;
            greenZone.offsetMax = Vector2.zero;

            var zeroTick = MaterialLayout.CreateChild(meterWrap, "Zero");
            zeroTick.anchorMin = zeroTick.anchorMax = new Vector2(0.5f, 0.5f);
            zeroTick.sizeDelta = new Vector2(3f, 32f);
            zeroTick.gameObject.AddComponent<Image>().color = MaterialTokens.OnSurface;

            _needleRect = MaterialLayout.CreateSdfPill(meterWrap, "Needle", MaterialTokens.Primary).rectTransform;
            _needleRect.anchorMin = _needleRect.anchorMax = new Vector2(0.5f, 0.5f);
            _needleRect.sizeDelta = new Vector2(8f, 38f);
            _needleImg = _needleRect.GetComponent<Image>();
            _needleImg.enabled = false;

            _liveCoachingTxt = MaterialLayout.CreateText(readoutRow, "Pluck any string to watch live pitch & cents deviation.", 15f, MaterialTokens.OnSurface, FontWeight.SemiBold, wrap: true);
            _liveCoachingTxt.richText = true;
            MaterialLayout.SetLayout(_liveCoachingTxt, flexW: 1f, flexH: 0f);

            // Playground Action Pills Row (Step 3 & Step 4)
            _playgroundControlsRow = MaterialLayout.CreateChild(card, "PlaygroundControlsRow");
            MaterialLayout.SetLayout(_playgroundControlsRow, height: 46f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_playgroundControlsRow, spacing: 12f, align: TextAnchor.MiddleLeft);

            _capoStepPill = BuildInteractivePill(_playgroundControlsRow, "CapoFretPill", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, CycleDemoCapoFret, out _capoStepTxt);
            _keyStepPill = BuildInteractivePill(_playgroundControlsRow, "KeyShiftPill", MaterialTokens.PrimaryContainer, MaterialTokens.Primary, CycleDemoKeyShift, out _keyStepTxt);
            _modeTogglePill = BuildInteractivePill(_playgroundControlsRow, "CapoModePill", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, ToggleDemoCapoMode, out _modeToggleTxt);
            _backingLoopPill = BuildInteractivePill(_playgroundControlsRow, "BackingLoopPill", MaterialTokens.TertiaryContainer, MaterialTokens.StageSage, ToggleBackingLoop, out _backingLoopTxt);
            _autoTrimPill = BuildInteractivePill(_playgroundControlsRow, "AutoTrimDemoPill", MaterialTokens.Primary, MaterialTokens.OnPrimary, ApplyDemoAutoTrim, out _autoTrimTxt);
        }

        private static SdfRoundedImage BuildInteractivePill(
            Transform parent,
            string name,
            Color bg,
            Color ink,
            Action onClick,
            out TextMeshProUGUI labelOut)
        {
            var pill = MaterialLayout.CreateSdfPill(parent, name, bg, raycastTarget: true);
            MaterialLayout.SetLayout(pill, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(pill, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            labelOut = MaterialLayout.CreateText(pill.rectTransform, string.Empty, 14f, ink, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(labelOut, height: 20f);
            MaterialLayout.MakeInteractive(pill.rectTransform, onClick);
            return pill;
        }

        private void BuildBottomNavRow(RectTransform parent)
        {
            var row = MaterialLayout.CreateChild(parent, "LabBottomNav");
            MaterialLayout.SetLayout(row, height: 56f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 16f, align: TextAnchor.MiddleLeft);

            _prevStepBtn = new FretActionButton(height: 52f, fontSize: 18f, padX: 24, expandWidth: false);
            _prevStepBtn.Mount(row);

            MaterialLayout.CreateSpacer(row, flexW: true);

            _nextStepBtn = new FretActionButton(height: 54f, fontSize: 20f, padX: 30, expandWidth: false);
            _nextStepBtn.Mount(row);
        }

        private void ConfigureStep(int step)
        {
            _stepIndex = Mathf.Clamp(step, 0, 3);
            _demoCapoTrimCents = 0.0;

            if (_stepIndex != 3)
            {
                StopBackingLoop();
            }

            if (_listener != null)
            {
                switch (_stepIndex)
                {
                    case 0:
                        _listener.SetMonitorPitchShift(0);
                        _listener.StartChromaticTuning();
                        break;
                    case 1:
                        _listener.SetMonitorPitchShift(0);
                        _openTuneIdx = 0;
                        _openHold = 0f;
                        _listener.StartTuning(OpenGuitarMidi[_openTuneIdx]);
                        break;
                    case 2:
                        _listener.SetMonitorPitchShift(0);
                        ArmDemoCapoStrumTargets(_demoCapoFret);
                        break;
                    case 3:
                        SyncPlaygroundAudioShift();
                        StartBackingLoop();
                        break;
                }
            }

            RefreshScreen();
        }

        private void ArmDemoCapoStrumTargets(int capoFret)
        {
            Span<double> targets = stackalloc double[6];
            for (int s = 0; s < 6; s++)
            {
                targets[s] = OpenGuitarMidi[s] + capoFret;
                _measuredCapoCents[s] = double.NaN;
            }
            _listener?.StartCapoStrumCheck(targets);
        }

        private RealGuitarTransposePlan ComputeDemoPlan()
        {
            int origCapo = _stepIndex >= 2 ? _demoCapoFret : 0;
            int shift = _stepIndex == 3 ? _demoTranspose : 0;
            bool moveCapo = _stepIndex == 3 && _demoMovePhysicalCapo;
            return RealGuitarTranspose.Compute(origCapo, 0, shift, keepStandardTuning: true, smartCapoSubtraction: moveCapo);
        }

        private void SyncPlaygroundAudioShift()
        {
            var plan = ComputeDemoPlan();
            _listener?.SetMonitorPitchShift(plan.GuitarMonitorShift);
            if (plan.EffectiveCapo > 0)
            {
                ArmDemoCapoStrumTargets(plan.EffectiveCapo);
            }
            else
            {
                _listener?.StartChromaticTuning();
            }
        }

        protected override void Update()
        {
            base.Update();
            UpdateLiveTelemetry(Time.unscaledDeltaTime);
        }

        private void UpdateLiveTelemetry(float dt)
        {
            if (_listener == null)
            {
                _sigDot.color = MaterialTokens.ErrorWarmCrimson;
                _sigDeviceTxt.text = "No guitar cable opened (check Sound > Guitar Input)";
                return;
            }

            if (_listener.Opening)
            {
                _sigDeviceTxt.text = "Opening guitar input...";
                return;
            }

            if (_listener.InputFailed)
            {
                _sigDot.color = MaterialTokens.ErrorWarmCrimson;
                _sigDeviceTxt.text = "Input unavailable - check cable or exclusive lock";
                return;
            }

            double db = _listener.LevelDb;
            bool activeSig = db > -52.0;
            _sigDot.color = activeSig ? MaterialTokens.StageSage : MaterialTokens.Primary;
            string chInfo = _listener.InputChannels > 1 && _listener.ActiveWasapiChannel > 0
                ? $" (Ch {_listener.ActiveWasapiChannel} Locked)"
                : string.Empty;
            _sigDeviceTxt.text = $"{_listener.DeviceName}{chInfo}";

            float normDb = Mathf.Clamp01((float) ((db + 60.0) / 56.0));
            _sigMeterFill.anchorMax = new Vector2(Mathf.Max(0.02f, normDb), 1f);
            _sigDbTxt.text = db <= -90.0 ? "Silent" : $"{db:0} dB";

            if (_stepIndex == 0)
            {
                double midi = _listener.TunerMidi;
                if (double.IsFinite(midi))
                {
                    int nearest = (int) Math.Round(midi);
                    double cents = (midi - nearest) * 100.0;
                    _liveReadoutBigTxt.text = $"{NoteNames[((nearest % 12) + 12) % 12]}{nearest / 12 - 1}";
                    _liveCoachingTxt.text = $"Signal clear ({cents:+0;-0;0}c)! Try clicking Clean Amp / Crunch / Acoustic above, then press [GREEN] Next.";
                    MoveLabNeedle(cents, 20.0);
                }
            }
            else if (_stepIndex == 1)
            {
                double target = OpenGuitarMidi[_openTuneIdx];
                double raw = _listener.TunerRawMidi;
                double heard = _listener.TunerMidi;
                if (double.IsFinite(heard))
                {
                    int suspectedCapo = RealGuitarNoteDetector.DetectSuspectedCapoFret(target, raw);
                    if (suspectedCapo > 0)
                    {
                        _openHold = 0f;
                        _needleImg.enabled = false;
                        _liveReadoutBigTxt.text = $"CAPO {suspectedCapo}!";
                        _liveCoachingTxt.text = $"<color=#F5BC4E>Sounds like a Capo is clamped on Fret {suspectedCapo}! Take your capo OFF before tuning open strings.</color>";
                    }
                    else
                    {
                        double cents = (heard - target) * 100.0;
                        MoveLabNeedle(cents, 4.0);
                        int rc = (int) Math.Round(cents);
                        _liveReadoutBigTxt.text = $"{NoteNames[(int) target % 12]} ({rc:+0;-0;0}c)";
                        _strCentsTxts[_openTuneIdx].text = $"{rc:+0;-0;0}c";
                        if (Math.Abs(cents) <= 4.5)
                        {
                            _openHold += dt;
                            _liveCoachingTxt.text = "<color=#7FD6A0>In tune! Holding...</color>";
                            if (_openHold >= 0.30f)
                            {
                                _openDone[_openTuneIdx] = true;
                                _openHold = 0f;
                                int next = Array.IndexOf(_openDone, false);
                                if (next >= 0)
                                {
                                    _openTuneIdx = next;
                                    _listener.StartTuning(OpenGuitarMidi[_openTuneIdx]);
                                }
                                else
                                {
                                    _liveCoachingTxt.text = "<color=#7FD6A0>All 6 open strings verified! Press [GREEN] Next to clamp your capo.</color>";
                                }
                                RefreshScreen();
                            }
                        }
                        else
                        {
                            _openHold = 0f;
                            _liveCoachingTxt.text = rc < 0 ? $"{-rc}c flat - tighten tuning peg" : $"{rc}c sharp - loosen tuning peg";
                        }
                    }
                }
            }
            else if (_stepIndex == 2 || _stepIndex == 3)
            {
                var plan = ComputeDemoPlan();
                if (plan.EffectiveCapo > 0)
                {
                    int n = _listener.CopyCapoStrumCents(_measuredCapoCents);
                    var eval = RealGuitarNoteDetector.EvaluateCapoIntonation(_measuredCapoCents.AsSpan(0, n));
                    for (int i = 0; i < 6; i++)
                    {
                        double c = _measuredCapoCents[i];
                        if (!double.IsFinite(c)) continue;
                        double trimmed = c - _demoCapoTrimCents;
                        int rc = (int) Math.Round(trimmed);
                        bool warn = trimmed > 20.0 || trimmed < -15.0;
                        _strCentsTxts[i].text = $"{rc:+0;-0;0}c";
                        _strCentsTxts[i].color = warn ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.StageSage;
                    }

                    if (eval.MeasuredCount > 0)
                    {
                        double effectiveWorst = eval.WorstCents - _demoCapoTrimCents;
                        MoveLabNeedle(effectiveWorst, 20.0);
                        int wr = (int) Math.Round(effectiveWorst);
                        _liveReadoutBigTxt.text = $"Capo {plan.EffectiveCapo} ({wr:+0;-0;0}c)";
                        if (Math.Abs(effectiveWorst) > 20.0)
                        {
                            _liveCoachingTxt.text = $"<color=#F26D63>Capo pull is {wr:+0;-0}c (near +/-35c chord wall)!</color> Re-seat gently right behind Fret {plan.EffectiveCapo} wire, or click Auto-Trim below.";
                        }
                        else
                        {
                            _liveCoachingTxt.text = $"<color=#7FD6A0>Clean Capo Intonation ({wr:+0;-0;0}c max) - safely inside +/-35c chord window!</color>";
                        }
                    }
                }
                else
                {
                    double midi = _listener.TunerMidi;
                    if (double.IsFinite(midi))
                    {
                        int nearest = (int) Math.Round(midi);
                        double cents = (midi - nearest) * 100.0;
                        MoveLabNeedle(cents, 20.0);
                        _liveReadoutBigTxt.text = $"Open ({cents:+0;-0;0}c)";
                    }
                }
            }
        }

        private void MoveLabNeedle(double cents, double greenWindow)
        {
            double clamped = Math.Clamp(cents, -50.0, 50.0);
            _needleImg.enabled = true;
            _needleImg.color = Math.Abs(cents) <= greenWindow
                ? MaterialTokens.StageSage
                : Math.Abs(cents) > 30.0
                    ? MaterialTokens.ErrorWarmCrimson
                    : MaterialTokens.Primary;
            var parent = (RectTransform) _needleRect.parent;
            _needleRect.anchoredPosition = new Vector2((float) (clamped / 50.0) * parent.rect.width * 0.5f, 0f);
        }

        protected override void RefreshScreen()
        {
            for (int i = 0; i < 4; i++)
            {
                bool active = i == _stepIndex;
                _stepPills[i].color = active ? MaterialTokens.FocusSurface : MaterialTokens.SurfaceContainer;
                _stepPillTxts[i].color = active ? MaterialTokens.OnFocusSurface : MaterialTokens.OnSurfaceVariant;
                _stepPillTxts[i].fontWeight = active ? FontWeight.Heavy : FontWeight.SemiBold;
            }

            // Live 0 ms Amp Tone Group
            _toneGroupHost.DestroyChildren();
            var curTone = SettingsManager.Settings?.RealGuitarMonitorTone?.Value ?? RealGuitarMonitorTone.CleanAmp;
            var toneItems = new System.Collections.Generic.List<ConnectedButtonItem>
            {
                new("Dry", "Dry", () => SetLabTone(RealGuitarMonitorTone.Dry)),
                new("CleanAmp", "Clean Amp", () => SetLabTone(RealGuitarMonitorTone.CleanAmp)),
                new("Crunch", "Crunch", () => SetLabTone(RealGuitarMonitorTone.Crunch)),
                new("Acoustic", "Acoustic", () => SetLabTone(RealGuitarMonitorTone.Acoustic)),
            };
            MaterialLayout.CreateConnectedButtonGroup(_toneGroupHost, "ToneGrp", toneItems, curTone.ToString(), height: 34f, fontSize: 12.5f, padX: 12);

            var plan = ComputeDemoPlan();
            bool relFrets = SettingsManager.Settings?.RealGuitarCapoRelativeFrets?.Value ?? false;
            _capoStrip.SetVisible(_stepIndex >= 2);
            if (_stepIndex >= 2)
            {
                _capoStrip.Bind(plan, relFrets, _demoCapoTrimCents);
            }

            for (int i = 0; i < 6; i++)
            {
                int midi = OpenGuitarMidi[i] + (_stepIndex >= 2 ? plan.EffectiveCapo : 0);
                _strNoteTxts[i].text = NoteNames[((midi % 12) + 12) % 12];
                bool focusedOpen = _stepIndex == 1 && i == _openTuneIdx;
                bool doneOpen = _stepIndex == 1 && _openDone[i];
                _strBoxes[i].color = focusedOpen ? MaterialTokens.SurfaceContainerHigh : MaterialTokens.SurfaceContainer;
                _strBoxes[i].SetBorder(focusedOpen ? 2f : 1f, focusedOpen ? MaterialTokens.Primary : (doneOpen ? MaterialTokens.StageSage : MaterialTokens.OutlineVariant));
                if (_stepIndex == 1)
                {
                    _strCentsTxts[i].text = doneOpen ? "In tune" : (focusedOpen ? "Pluck" : "-");
                    _strCentsTxts[i].color = doneOpen ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant;
                }
            }

            _playgroundControlsRow.gameObject.SetActive(_stepIndex >= 2);
            _capoStepPill.gameObject.SetActive(_stepIndex >= 2);
            _capoStepTxt.text = $"Charted Capo: Fret {_demoCapoFret} (Click to Cycle)";

            _keyStepPill.gameObject.SetActive(_stepIndex == 3);
            _keyStepTxt.text = $"[Y] Song Key: {(_demoTranspose == 0 ? "0 st (Original)" : $"{_demoTranspose:+0;-0} st")}";

            _modeTogglePill.gameObject.SetActive(_stepIndex == 3);
            _modeToggleTxt.text = $"[B] Mode: {(_demoMovePhysicalCapo ? "Move Physical Capo" : $"Keep Capo on Fret {_demoCapoFret} (Drop Pedal)")}";

            _backingLoopPill.gameObject.SetActive(_stepIndex == 3);
            _backingLoopTxt.text = _loopPlaying ? "Backing Groove: Playing" : "Backing Groove: Muted";

            _autoTrimPill.gameObject.SetActive(_stepIndex == 2);
            _autoTrimTxt.text = Math.Abs(_demoCapoTrimCents) >= 1.0
                ? $"[Y] Reset Trim ({_demoCapoTrimCents:+0;-0}c Active)"
                : "[Y] Test 1-Click Auto-Trim";

            switch (_stepIndex)
            {
                case 0:
                    _stepKickerTxt.text = "STEP 1 OF 4 \u00B7 ~10 SECONDS";
                    _stepTitleTxt.text = "Plug In & Hear Your Guitar (0 ms Live Amp)";
                    _stepDescTxt.text = "Strum your guitar now. Verify the green dB signal bar moves and pick your favorite 0 ms headphone amp voicing above (Clean Amp, Crunch, or Acoustic).";
                    break;
                case 1:
                    _stepKickerTxt.text = "STEP 2 OF 4 \u00B7 ~15 SECONDS";
                    _stepTitleTxt.text = "Golden Rule #1: Tune Open Strings BEFORE Clamping Capo";
                    _stepDescTxt.text = "Leave your physical capo OFF and pluck each open string (Low E to High e). If you accidentally leave a capo clamped, FretShift catches it so you never detune your guitar!";
                    break;
                case 2:
                    _stepKickerTxt.text = "STEP 3 OF 4 \u00B7 ~15 SECONDS";
                    _stepTitleTxt.text = $"Clamp Capo on Fret {_demoCapoFret} & Watch Live Cents Intonation";
                    _stepDescTxt.text = $"Clamp your physical capo on Fret {_demoCapoFret} and strum all 6 strings. Tight spring capos pull strings +15c to +28c sharp toward the +/-35c chord hit wall - try seating gently right behind the metal fret wire, or test 1-click Auto-Trim!";
                    break;
                case 3:
                    _stepKickerTxt.text = "STEP 4 OF 4 \u00B7 ~20 SECONDS";
                    _stepTitleTxt.text = "Live Drop-Pedal vs. Move Physical Capo Playground";
                    _stepDescTxt.text = $"Strum along with the backing chord loop while pressing [YELLOW] Key Shift and [BLUE] Capo Mode! With 'Keep Capo on Fret {_demoCapoFret} (Drop Pedal)', your capo stays put while both the song and your headphones drop in pitch.";
                    break;
            }

            _prevStepBtn.SetVisible(_stepIndex > 0);
            _prevStepBtn.Bind(new FretActionButtonProps("Previous Step", FretButtonVariant.SecondaryTonal, null, () => ConfigureStep(_stepIndex - 1)));

            string nextLbl = _stepIndex < 3 ? $"Next: Step {_stepIndex + 2}" : "Finish & Ready to Rock";
            _nextStepBtn.Bind(new FretActionButtonProps(nextLbl, FretButtonVariant.PrimaryCyan, null, AdvanceOrFinish, _stepIndex < 3 ? "arrow_forward" : "check"));

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, _stepIndex < 3 ? "Next Step" : "Finish Lab", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Close Lab", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, _stepIndex == 3 ? "Cycle Key (0/-3/-6 st)" : (_stepIndex == 2 ? "Auto-Trim Capo" : "Cycle Amp Tone"), OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, _stepIndex == 3 ? "Keep vs Move Capo" : "Cycle Capo Fret", OnFretBlue, FretPromptKind.Blue),
                },
                RightCaption = "Note Detector Always Reads Raw 0 ms Guitar \u00B7 Headphones Shift via 12.7 ms WSOLA Drop Pedal",
            });
        }

        private void SetLabTone(RealGuitarMonitorTone tone)
        {
            if (SettingsManager.Settings != null)
            {
                SettingsManager.Settings.RealGuitarMonitorTone.Value = tone;
                SettingsManager.SaveSettings();
            }
            _listener?.SetMonitorTone(tone);
            RefreshScreen();
        }

        private void CycleDemoCapoFret()
        {
            _demoCapoFret = _demoCapoFret switch
            {
                2 => 4,
                4 => 1,
                1 => 3,
                _ => 2,
            };
            _demoCapoTrimCents = 0.0;
            if (_stepIndex == 2)
            {
                ArmDemoCapoStrumTargets(_demoCapoFret);
            }
            else if (_stepIndex == 3)
            {
                SyncPlaygroundAudioShift();
            }
            RefreshScreen();
        }

        private void CycleDemoKeyShift()
        {
            _demoTranspose = _demoTranspose switch
            {
                0 => -3,
                -3 => -6,
                _ => 0,
            };
            SyncPlaygroundAudioShift();
            RefreshScreen();
        }

        private void ToggleDemoCapoMode()
        {
            _demoMovePhysicalCapo = !_demoMovePhysicalCapo;
            SyncPlaygroundAudioShift();
            RefreshScreen();
        }

        private void ApplyDemoAutoTrim()
        {
            if (Math.Abs(_demoCapoTrimCents) >= 1.0)
            {
                _demoCapoTrimCents = 0.0;
            }
            else
            {
                var eval = RealGuitarNoteDetector.EvaluateCapoIntonation(_measuredCapoCents);
                _demoCapoTrimCents = eval.MeasuredCount > 0 && Math.Abs(eval.RecommendedTrimCents) >= 1.0
                    ? eval.RecommendedTrimCents
                    : 16.0;
            }
            RefreshScreen();
        }

        private void StartBackingLoop()
        {
            if (_loopStreamHandle != 0)
            {
                _loopPlaying = true;
                Bass.ChannelPlay(_loopStreamHandle);
                return;
            }

            try
            {
                _loopPhaseSample = 0;
                _loopStreamProc = GenerateBackingGroovePcm;
                _loopStreamHandle = Bass.CreateStream(48000, 2, BassFlags.Float, _loopStreamProc);
                if (_loopStreamHandle != 0)
                {
                    float mst = SettingsManager.Settings?.MasterMusicVolume?.Value ?? 0.75f;
                    Bass.ChannelSetAttribute(_loopStreamHandle, ChannelAttribute.Volume, Mathf.Clamp(mst * 0.28f, 0.05f, 0.40f));
                    Bass.ChannelPlay(_loopStreamHandle);
                    _loopPlaying = true;
                }
            }
            catch
            {
                _loopStreamHandle = 0;
                _loopPlaying = false;
            }
        }

        private void StopBackingLoop()
        {
            _loopPlaying = false;
            if (_loopStreamHandle != 0)
            {
                try
                {
                    Bass.ChannelStop(_loopStreamHandle);
                    Bass.StreamFree(_loopStreamHandle);
                }
                catch
                {
                    // Ignore audio teardown errors
                }
                _loopStreamHandle = 0;
            }
        }

        private void ToggleBackingLoop()
        {
            if (_loopPlaying)
            {
                StopBackingLoop();
            }
            else
            {
                StartBackingLoop();
            }
            RefreshScreen();
        }

        private unsafe int GenerateBackingGroovePcm(int handle, IntPtr buffer, int length, IntPtr user)
        {
            int floats = length / sizeof(float);
            int frames = floats / 2;
            float* dst = (float*) buffer;
            const double sr = 48000.0;
            const double beatSec = 0.60; // 100 BPM warm 2-chord groove (Capo 4 C-shape = E Major -> G-shape = B Major, shifted by _demoTranspose)

            // Base E Major triad (E3, G#3, B3) -> Badd4/E warm drone pad that shifts cleanly with _demoTranspose!
            int shift = _demoTranspose + (_demoCapoFret - 4);
            double rootMidi = 52.0 + shift;
            double thirdMidi = 56.0 + shift;
            double fifthMidi = 59.0 + shift;
            double f1 = 440.0 * Math.Pow(2.0, (rootMidi - 69.0) / 12.0);
            double f2 = 440.0 * Math.Pow(2.0, (thirdMidi - 69.0) / 12.0);
            double f3 = 440.0 * Math.Pow(2.0, (fifthMidi - 69.0) / 12.0);

            for (int i = 0; i < frames; i++)
            {
                double t = (_loopPhaseSample + i) / sr;
                double beatPos = (t % beatSec) / beatSec;
                double barEnv = 0.55 + 0.45 * Math.Exp(-beatPos * 3.2);

                double pad = (0.45 * Math.Sin(2.0 * Math.PI * f1 * t)
                            + 0.30 * Math.Sin(2.0 * Math.PI * f2 * t)
                            + 0.25 * Math.Sin(2.0 * Math.PI * f3 * t)) * barEnv * 0.42;

                // Soft studio kick pulse on each beat (unshifted, just like FretShift drum stems!)
                double kickT = t % beatSec;
                double kick = kickT < 0.09
                    ? Math.Sin(2.0 * Math.PI * (58.0 + 90.0 * Math.Exp(-kickT * 45.0)) * kickT) * Math.Exp(-kickT * 32.0) * 0.38
                    : 0.0;

                float sample = (float) Math.Clamp(pad + kick, -0.85, 0.85);
                dst[i * 2] = sample;
                dst[i * 2 + 1] = sample;
            }

            _loopPhaseSample += frames;
            return length;
        }

        private void AdvanceOrFinish()
        {
            if (_stepIndex < 3)
            {
                ConfigureStep(_stepIndex + 1);
            }
            else
            {
                CloseLab();
            }
        }

        private void CloseLab()
        {
            var cb = _onClosed;
            _onClosed = null;
            Destroy(gameObject);
            cb?.Invoke();
        }

        protected override void OnFretGreen() => AdvanceOrFinish();
        protected override void OnFretRed() => CloseLab();

        protected override void OnFretYellow()
        {
            if (_stepIndex == 3) CycleDemoKeyShift();
            else if (_stepIndex == 2) ApplyDemoAutoTrim();
            else
            {
                var cur = SettingsManager.Settings?.RealGuitarMonitorTone?.Value ?? RealGuitarMonitorTone.CleanAmp;
                SetLabTone(LiveGuitarMonitorState.CycleTone(cur));
            }
        }

        protected override void OnFretBlue()
        {
            if (_stepIndex == 3) ToggleDemoCapoMode();
            else CycleDemoCapoFret();
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (delta != 0)
            {
                ConfigureStep(Mathf.Clamp(_stepIndex + delta, 0, 3));
            }
        }
    }
}
