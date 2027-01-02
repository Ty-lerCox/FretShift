#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Audio.BASS;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Game;
using YARG.Helpers.Extensions;
using YARG.Input;
using YARG.Input.Bindings;
using YARG.Menu.Persistent;
using YARG.Menu.ProfileList;
using YARG.Player;
using YARG.Settings;
using YARG.UI.Material10Ft;

namespace YARG.Menu.Overshell
{
    /// <summary>
    /// FretShift AAA UI v3 Unified Unlimited-Instrument Stage Dock Overshell.
    /// Scrollable full-height overlay displaying ALL configured hardware rigs (5, 6, 8+) in two sections:
    /// - Section 1: On Stage (unlimited seated rigs in responsive 4-per-row cards with 1-click Player Swap)
    /// - Section 2: Standby &amp; Unplugged Instruments (all remaining configured rigs + "+ Add Instrument")
    /// Zero hardcoded 4-player caps.
    /// </summary>
    public sealed class StageDock10FtOverlay : MaterialScreenBase
    {
        public enum DockMode
        {
            Join = 0,
            SeatDrawers = 1,
        }

        private sealed class LiveMicMeterEntry
        {
            public BassMicDevice Mic = null!;
            public RectTransform FillRt = null!;
            public RectTransform? GateTickRt;
            public float GateNormalized = 0.28f;
            public TextMeshProUGUI StatusTxt = null!;
            public float HoldDb = -60f;
        }

        private static readonly (GameMode Mode, Instrument Inst, string Label)[] QuickInstrumentOrder =
        {
            (GameMode.ProGuitar, Instrument.ProGuitar_22Fret, "Real Guitar 22"),
            (GameMode.FiveFretGuitar, Instrument.FiveFretGuitar, "5-Fret Lead"),
            (GameMode.FiveFretGuitar, Instrument.FiveFretBass, "5-Fret Bass"),
            (GameMode.ProKeys, Instrument.Keys, "5-Lane Keys"),
            (GameMode.ProKeys, Instrument.ProKeys, "Pro Keys"),
            (GameMode.FourLaneDrums, Instrument.ProDrums, "Pro Drums"),
            (GameMode.FourLaneDrums, Instrument.FourLaneDrums, "4-Lane Drums"),
            (GameMode.Vocals, Instrument.PartyVocals, "Vocals (Harmony)"),
        };

        private static readonly Difficulty[] QuickDifficulties =
        {
            Difficulty.Easy,
            Difficulty.Medium,
            Difficulty.Hard,
            Difficulty.Expert,
        };

        private DockMode _mode = DockMode.SeatDrawers;
        private readonly List<YargProfile> _availableProfiles = new();
        private readonly List<LiveMicMeterEntry> _liveMicMeters = new();
        private float _micPollTimer;

        private MaterialScreenShell _shell = null!;
        private CanvasGroup? _scrimGroup;
        private RectTransform? _dockSheetHost;
        private CanvasGroup? _dockSheetGroup;
        private string? _pendingOptionPulseKey;
        private TextMeshProUGUI _topLeftSubTxt = null!;
        private TextMeshProUGUI _topRightStatusTxt = null!;
        private ScrollRect _dockScroll = null!;
        private RectTransform _dockContent = null!;

        public Action? RequestClose;

        public void SetInitialDockMode(DockMode mode)
        {
            _mode = mode;
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        public DockMode CurrentDockMode => _mode;

        public void QaSetDockMode(DockMode mode)
        {
            _mode = mode;
            if (isActiveAndEnabled) RefreshScreen();
        }

        public int QaGetJoinProfileRowCount() => _availableProfiles.Count;

        public bool QaClickJoinProfile(int idx)
        {
            if (idx < 0 || idx >= _availableProfiles.Count) return false;
            JoinWithProfile(_availableProfiles[idx]);
            return true;
        }

        public bool QaCycleSeatInstrument(int seatIdx)
        {
            var seated = PlayerContainer.Players.ToList();
            if (seatIdx < 0 || seatIdx >= seated.Count) return false;
            CycleSeatInstrument(seated[seatIdx]);
            return true;
        }

        public bool QaDropOutSeat(int seatIdx)
        {
            var seated = PlayerContainer.Players.ToList();
            if (seatIdx < 0 || seatIdx >= seated.Count) return false;
            PlayerContainer.DisposePlayer(seated[seatIdx]);
            if (isActiveAndEnabled) RefreshScreen();
            return true;
        }
#endif

        protected override int SortingOrder => 180;
        protected override bool UseV3Native1080pCanvas => true;
        protected override bool UseOpaqueTransitionBackdrop => false;

        protected override void OnScreenOpened()
        {
            PlayerContainer.PlayerAdded += OnPlayersChanged;
            PlayerContainer.PlayerRemoved += OnPlayersChanged;
            InstrumentRigService.RigsChanged += MarkDirty;
            AccountContainer.AccountsChanged += MarkDirty;
        }

        protected override void OnScreenClosed()
        {
            PlayerContainer.PlayerAdded -= OnPlayersChanged;
            PlayerContainer.PlayerRemoved -= OnPlayersChanged;
            InstrumentRigService.RigsChanged -= MarkDirty;
            AccountContainer.AccountsChanged -= MarkDirty;
        }

        private void OnPlayersChanged(YargPlayer _) => MarkDirty();

        protected override void Update()
        {
            base.Update();

            if (_liveMicMeters.Count == 0) return;

            _micPollTimer += Time.unscaledDeltaTime;
            if (_micPollTimer < 0.06f) return;
            _micPollTimer = 0f;

            for (int i = 0; i < _liveMicMeters.Count; i++)
            {
                var entry = _liveMicMeters[i];
                if (entry.FillRt == null) continue;

                float peak = entry.Mic.TakePeakDisplayDbfs();
                if (float.IsFinite(peak))
                {
                    entry.HoldDb = Mathf.Max(peak, entry.HoldDb - 1.5f);
                }
                else
                {
                    entry.HoldDb = Mathf.Max(-60f, entry.HoldDb - 1.5f);
                }

                float clampedDb = Mathf.Clamp(entry.HoldDb, -60f, 0f);
                float frac = DualVocalsRules.MeterNormalizedFraction(clampedDb);
                entry.FillRt.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
                if (entry.GateTickRt != null)
                {
                    float g = Mathf.Clamp01(entry.GateNormalized);
                    entry.GateTickRt.anchorMin = new Vector2(g, -0.35f);
                    entry.GateTickRt.anchorMax = new Vector2(g, 1.35f);
                }
                entry.StatusTxt.text = clampedDb <= -59f ? "Silent" : $"{Mathf.RoundToInt(clampedDb)} dBFS";
            }
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            var scrimWrap = MaterialLayout.CreateChild(host, "StageDockScrimLayer");
            MaterialLayout.Stretch(scrimWrap);
            _scrimGroup = scrimWrap.gameObject.AddComponent<CanvasGroup>();

            var scrim = MaterialLayout.CreatePanel(
                scrimWrap,
                "StageDockDimScrim",
                new Color(6f / 255f, 5f / 255f, 5f / 255f, 0.985f),
                radius: 0,
                raycastTarget: true);
            MaterialLayout.Stretch(scrim);

            var topEdgeScrim = MaterialLayout.CreatePanel(
                scrimWrap,
                "StageDockTopEdgeScrim",
                new Color(5f / 255f, 4f / 255f, 4f / 255f, 0.99f),
                radius: 0,
                raycastTarget: false);
            topEdgeScrim.anchorMin = new Vector2(0f, 0.87f);
            topEdgeScrim.anchorMax = new Vector2(1f, 1f);
            topEdgeScrim.offsetMin = Vector2.zero;
            topEdgeScrim.offsetMax = Vector2.zero;

            var bottomEdgeScrim = MaterialLayout.CreatePanel(
                scrimWrap,
                "StageDockBottomEdgeScrim",
                new Color(5f / 255f, 4f / 255f, 4f / 255f, 0.99f),
                radius: 0,
                raycastTarget: false);
            bottomEdgeScrim.anchorMin = new Vector2(0f, 0f);
            bottomEdgeScrim.anchorMax = new Vector2(1f, 0.10f);
            bottomEdgeScrim.offsetMin = Vector2.zero;
            bottomEdgeScrim.offsetMax = Vector2.zero;

            _dockSheetHost = MaterialLayout.CreateChild(host, "StageDockSheetHost");
            MaterialLayout.Stretch(_dockSheetHost);
            _dockSheetGroup = _dockSheetHost.gameObject.AddComponent<CanvasGroup>();

            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 82f,
                ShowSubBar = false,
                FooterHeight = 56f,
                HorizontalPadding = 48f,
                BackdropTexture = null,
                BackdropAlpha = 0f,
                CyanGlowAlpha = 0f,
                GoldGlowAlpha = 0.04f,
                TransparentBackground = true,
                TransparentFooter = true,
            });
            _shell.Mount(_dockSheetHost);

            BuildTopStatusCapsules(_shell.TopBarSlot);

            MaterialLayout.AddVLayout(
                _shell.BodySlot,
                spacing: 0f,
                padding: new RectOffset(48, 48, 8, 12),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: true);

            _dockScroll = MaterialLayout.CreateVerticalScrollView(
                _shell.BodySlot,
                "UnifiedStageDockScroll",
                spacing: 22f,
                padding: new RectOffset(4, 12, 8, 24));
            MaterialLayout.SetLayout(_dockScroll.GetComponent<RectTransform>(), flexW: 1f, flexH: 1f, minH: 0f);
            _dockContent = _dockScroll.content;
        }

        protected override void PlayScreenEntrance()
        {
            ResetScreenEntrance();
            if (MaterialMotion.ReducedMotion || !isActiveAndEnabled)
            {
                return;
            }

            if (_scrimGroup != null)
            {
                _scrimGroup.alpha = 0f;
                _scrimGroup.DOFade(1f, MaterialMotion.ModalScrimInSeconds)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_scrimGroup);
            }

            if (_dockSheetHost != null && _dockSheetGroup != null)
            {
                _dockSheetGroup.alpha = 0f;
                _dockSheetHost.anchoredPosition = new Vector2(0f, -26f);

                _dockSheetGroup.DOFade(1f, MaterialMotion.ModalCardInSeconds)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_dockSheetGroup);

                DOTween.To(
                        () => _dockSheetHost.anchoredPosition,
                        pos => _dockSheetHost.anchoredPosition = pos,
                        Vector2.zero,
                        MaterialMotion.ModalCardInSeconds)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_dockSheetHost);
            }
        }

        protected override void ResetScreenEntrance()
        {
            base.ResetScreenEntrance();

            if (_scrimGroup != null)
            {
                _scrimGroup.DOKill();
                _scrimGroup.alpha = 1f;
            }

            if (_dockSheetGroup != null)
            {
                _dockSheetGroup.DOKill();
                _dockSheetGroup.alpha = 1f;
            }

            if (_dockSheetHost != null)
            {
                _dockSheetHost.DOKill();
                _dockSheetHost.anchoredPosition = Vector2.zero;
            }
        }

        private void BuildTopStatusCapsules(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "StageDockTopBar");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 16f, padding: new RectOffset(48, 48, 18, 0), align: TextAnchor.MiddleLeft);

            var leftPill = MaterialLayout.CreateSdfPill(
                bar,
                "StageDockLeftPill",
                new Color(26f / 255f, 24f / 255f, 22f / 255f, 0.94f),
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(leftPill, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(leftPill, spacing: 10f, padding: new RectOffset(18, 20, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(leftPill, "group_add", 18f, MaterialTokens.Primary);
            _topLeftSubTxt = MaterialLayout.CreateText(leftPill, "Stage Dock · All Configured Instruments", 13.5f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: true);
            MaterialLayout.SetLayout(_topLeftSubTxt, height: 20f);

            MaterialLayout.CreateSpacer(bar, flexW: true);

            var rightPill = MaterialLayout.CreateSdfPill(
                bar,
                "StageDockRightPill",
                new Color(26f / 255f, 24f / 255f, 22f / 255f, 0.94f),
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(rightPill, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(rightPill, spacing: 9f, padding: new RectOffset(18, 20, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateStatusDot(rightPill, MaterialTokens.StageSage, size: 9f);
            _topRightStatusTxt = MaterialLayout.CreateText(rightPill, "Scanning Hardware", 13.5f, MaterialTokens.StageSage, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_topRightStatusTxt, height: 20f);

            var closePill = MaterialLayout.CreateSdfPill(
                bar,
                "StageDockClosePill",
                MaterialTokens.SurfaceContainerHigh,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.OutlineVariant, 0.6f),
                borderThickness: 1f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(closePill, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(closePill, spacing: 8f, padding: new RectOffset(14, 16, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateFretPromptBadge(closePill, FretPromptKind.Red, 18f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(closePill, "Close", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true), height: 20f);
            MaterialLayout.MakeInteractive(closePill, OnFretRed);
        }

        protected override void RefreshScreen()
        {
            _liveMicMeters.Clear();
            _availableProfiles.Clear();
            _dockContent.DestroyChildren();

            string dot = MaterialTokens.MidDot();
            var seated = PlayerContainer.Players.ToList();
            var unseated = PlayerContainer.Profiles
                .Where(p => p != null && !PlayerContainer.IsProfileTaken(p))
                .ToList();
            _availableProfiles.AddRange(unseated);

            int totalRigs = seated.Count + unseated.Count;
            int micCount = MicrophoneWatcher.Connected.Count;
            int ctrlCount = InputSystem.devices.Count(d => d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d));

            _topLeftSubTxt.text = $"Stage Dock {dot} All Configured Instruments ({totalRigs} Rigs {dot} {seated.Count} On Stage)";
            _topRightStatusTxt.text = $"{ctrlCount} Controller(s) {dot} {micCount} Mic(s) Detected";

            // =================================================================
            // SECTION 1: ON STAGE (UNLIMITED SEATED RIGS, 4 CARDS PER ROW)
            // =================================================================
            MountSectionHeader(
                _dockContent,
                "stadium",
                $"On Stage ({seated.Count} Seated)",
                "Unlimited local rigs wrap automatically. Click Swap Player on any card to pass the instrument in 1 click.");

            if (seated.Count == 0)
            {
                var emptyLine = MaterialLayout.CreateSdfSurface(
                    _dockContent,
                    "EmptyStageLine",
                    MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainer, 0.85f),
                    radius: 22f,
                    borderColor: MaterialTokens.EmptySeatDashedBorder,
                    borderThickness: 1f).rectTransform;
                MaterialLayout.SetLayout(emptyLine, height: 64f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(emptyLine, spacing: 12f, padding: new RectOffset(22, 22, 0, 0), align: TextAnchor.MiddleLeft);
                MaterialLayout.CreateIcon(emptyLine, "info", 20f, MaterialTokens.Primary);
                MaterialLayout.SetLayout(
                    MaterialLayout.CreateText(emptyLine, "No instruments seated yet. Click any plugged-in instrument below to drop in.", 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium),
                    height: 22f, flexW: 1f, flexH: 0f);
            }
            else
            {
                const int perRow = 4;
                for (int rowStart = 0; rowStart < seated.Count; rowStart += perRow)
                {
                    var row = MaterialLayout.CreateChild(_dockContent, $"OnStageRow_{rowStart / perRow}");
                    MaterialLayout.SetLayout(row, height: 594f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(row, spacing: 16f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

                    int countInRow = Math.Min(perRow, seated.Count - rowStart);
                    for (int col = 0; col < countInRow; col++)
                    {
                        int seatIdx = rowStart + col;
                        MountSeatedRigCard(row, seatIdx, seated[seatIdx]);
                    }

                    // Keep column widths crisp when the final row has fewer than 4 seated cards
                    for (int pad = countInRow; pad < perRow; pad++)
                    {
                        var filler = MaterialLayout.CreateChild(row, $"RowSpacer_{pad}");
                        MaterialLayout.SetLayout(filler, width: 200f, flexW: 1f, flexH: 1f);
                    }
                }
            }

            // =================================================================
            // SECTION 2: STANDBY & UNPLUGGED INSTRUMENTS (ALL REMAINING RIGS)
            // =================================================================
            MountSectionHeader(
                _dockContent,
                "cable",
                $"Standby & Unplugged Instruments ({unseated.Count} Remaining)",
                "Click any plugged-in rig to seat it immediately (Seat 5, 6, 7+ supported). Unplugged rigs open Instruments & Audio.");

            int totalGridItems = unseated.Count + 1; // +1 for "+ Add Instrument"
            const int gridCols = 4;
            for (int rowStart = 0; rowStart < totalGridItems; rowStart += gridCols)
            {
                var row = MaterialLayout.CreateChild(_dockContent, $"StandbyRow_{rowStart / gridCols}");
                MaterialLayout.SetLayout(row, height: 92f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 16f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

                int countInRow = Math.Min(gridCols, totalGridItems - rowStart);
                for (int col = 0; col < countInRow; col++)
                {
                    int idx = rowStart + col;
                    if (idx < unseated.Count)
                    {
                        MountStandbyRigCard(row, unseated[idx]);
                    }
                    else
                    {
                        MountAddInstrumentCard(row);
                    }
                }

                for (int pad = countInRow; pad < gridCols; pad++)
                {
                    var filler = MaterialLayout.CreateChild(row, $"StandbySpacer_{pad}");
                    MaterialLayout.SetLayout(filler, width: 200f, flexW: 1f, flexH: 1f);
                }
            }

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretRedFill, "Close Stage Dock", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Add Instrument", OpenAddInstrumentModal, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Cycle Vocal Mic", CycleFirstVocalMic, FretPromptKind.Orange),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Instruments & Audio", () => OpenProfileEditorForSeat(PlayerContainer.Players.FirstOrDefault()?.Profile), FretPromptKind.Blue),
                },
                RightCaption = "Scroll vertically for all seated, standby, and unplugged instruments",
            });
        }

        private static void MountSectionHeader(RectTransform parent, string iconName, string title, string subtitle)
        {
            var wrap = MaterialLayout.CreateChild(parent, $"SecHead_{title}");
            MaterialLayout.SetLayout(wrap, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(wrap, spacing: 12f, padding: new RectOffset(4, 4, 4, 0), align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(wrap, iconName, 22f, MaterialTokens.Primary);
            var col = MaterialLayout.CreateChild(wrap, "Col");
            MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(col, spacing: 1f, expandWidth: true, expandHeight: false);
            MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(col, title, 22f, MaterialTokens.OnSurface, FontWeight.Heavy), height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(col, subtitle, 12.8f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium), height: 17f, flexW: 1f, flexH: 0f);
        }

        private void MountSeatedRigCard(RectTransform parent, int seatIdx, YargPlayer player)
        {
            var prof = player.Profile;
            var rigStatus = InstrumentRigService.BuildRigStatus(prof);
            var acc = AccountContainer.GetActiveAccount(prof.Id);
            bool isMic = prof.GameMode is GameMode.Vocals or GameMode.PartyVocals;
            bool isRg = prof.GameMode == GameMode.ProGuitar;
            int vocalOrdinal = isMic ? InstrumentRigService.GetSeatedVocalistOrdinal(prof) : -1;
            Color vocalAccent = isMic ? MaterialTokens.GetVocalistAccent(vocalOrdinal) : MaterialTokens.StageSage;
            Color vocalContainer = isMic ? MaterialTokens.GetVocalistContainer(vocalOrdinal) : MaterialTokens.TertiaryContainer;
            var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
            var boundMic = isMic ? devInfo?.Microphones.FirstOrDefault() : null;
            var boundCtrl = !isMic && !isRg ? devInfo?.Controllers.FirstOrDefault() : null;

            if (isMic)
            {
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
            }

            var settings = SettingsManager.Settings;
            string rgInputRaw = settings?.RealGuitarInput?.Value ?? RealGuitarInputs.AUTO;
            string rgResolvedName = string.Empty;
            bool rgConnected = isRg && InstrumentRigService.IsRealGuitarInputConnected(rgInputRaw, out rgResolvedName);
            bool rgMonitor = settings?.RealGuitarHearGuitar?.Value ?? false;
            string rgTone = settings?.RealGuitarMonitorTone?.Value.ToString() ?? "CleanAmp";

            string displayPlayer = rigStatus.IsExplicitGuest ? "Guest" : (acc?.DisplayName ?? rigStatus.ActiveAccountName);
            string hwTitle;
            string hwStatus;
            string hwSub;
            if (isMic)
            {
                hwTitle = boundMic != null ? MicrophoneWatcher.GetDisambiguatedDisplayName(boundMic) : "No Mic Bound";
                hwStatus = boundMic != null ? (vocalOrdinal == 1 ? "Singer 2" : "Singer 1") : "Unplugged";
                hwSub = boundMic != null ? "Click to cycle mic" : "Click to assign a mic";
            }
            else if (isRg)
            {
                hwTitle = rgResolvedName;
                hwStatus = !rgConnected ? "Unplugged" : (rgMonitor ? rgTone : "Ready");
                hwSub = rgConnected ? "Click to cycle monitor tone" : "Check Real Tone Cable / audio input";
            }
            else
            {
                hwTitle = boundCtrl != null ? boundCtrl.displayName : rigStatus.DeviceDisplayName;
                hwStatus = boundCtrl != null ? "Connected" : "Unplugged";
                hwSub = boundCtrl != null ? "Click to switch controller" : "Click to pick controller";
            }

            bool isAlert = rigStatus.ConnectionState == RigConnectionState.SeatedDisconnected;
            Color cardBorder = isAlert
                ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.78f)
                : isMic
                    ? MaterialTokens.WithAlpha(vocalAccent, 0.80f)
                    : MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.72f);
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                $"SeatDrawer_{seatIdx + 1}",
                new Color(26f / 255f, 24f / 255f, 22f / 255f, 0.97f),
                radius: 30f,
                borderColor: cardBorder,
                borderThickness: isMic ? 1.8f : 1.5f).rectTransform;
            MaterialLayout.SetLayout(card, width: 200f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(card, spacing: 8f, padding: new RectOffset(18, 18, 18, 16), expandWidth: true, expandHeight: false);

            // Header: Avatar + Player Name + Seat Badge + Rig Name
            var head = MaterialLayout.CreateChild(card, "Head");
            MaterialLayout.SetLayout(head, height: 48f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(head, spacing: 10f, align: TextAnchor.MiddleLeft);

            Color seatChipBg = isAlert
                ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.22f)
                : isMic
                    ? vocalContainer
                    : MaterialTokens.TertiaryContainer;
            Color seatChipFg = isAlert
                ? MaterialTokens.ErrorWarmCrimson
                : isMic
                    ? vocalAccent
                    : MaterialTokens.StageSage;

            var av = MaterialLayout.CreateSdfSurface(head, "Av", seatChipBg, radius: 13f).rectTransform;
            MaterialLayout.SetLayout(av, width: 42f, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
            var avTxt = MaterialLayout.CreateDisplayText(av, MaterialTokens.BuildMonogram(displayPlayer), 17f, seatChipFg, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(avTxt, flexW: 1f, flexH: 1f);

            var hCol = MaterialLayout.CreateChild(head, "HCol");
            MaterialLayout.SetLayout(hCol, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(hCol, spacing: 1f, expandWidth: true, expandHeight: false);
            MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(hCol, displayPlayer, 20f, MaterialTokens.OnSurface, FontWeight.Heavy), height: 25f, flexW: 1f, flexH: 0f);
            string subInst = isMic
                ? (prof.PartyVocalsChartPreference == PartyVocalsChartPreference.Solo ? "Vocals (Unison)" : "Vocals (Harmony)")
                : prof.CurrentInstrument.ToString();
            MaterialLayout.SetLayout(MaterialLayout.CreateText(hCol, $"{rigStatus.RigName} · {subInst}", 11.8f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium), height: 16f, flexW: 1f, flexH: 0f);

            var seatPill = MaterialLayout.CreateSdfPill(head, "SeatTag", seatChipBg).rectTransform;
            MaterialLayout.SetLayout(seatPill, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(seatPill, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            string seatTagLabel = isMic ? MaterialTokens.GetVocalistNeedleBadge(vocalOrdinal) : $"Seat {seatIdx + 1}";
            MaterialLayout.SetLayout(MaterialLayout.CreateText(seatPill, seatTagLabel, 11.2f, seatChipFg, FontWeight.Bold, allowOverflow: true), height: 16f);

            // 1-Click Swap Player row
            string walletLine = rigStatus.IsExplicitGuest
                ? "Guest (Click to Swap)"
                : (acc != null ? $"${acc.CurrencyBalance:N0} · Swap" : "Swap Player");
            AddSeatOptionRow(card, "Player", walletLine, valueColor: MaterialTokens.Primary, onClick: () => AccountDialogs.ShowSwapPlayerForRigDialog(prof, RefreshScreen));

            // Live Hardware Card
            bool showRealMicMeter = isMic && boundMic is BassMicDevice;
            var (hasCustomGate, customGateDbfs) = isMic ? AccountContainer.GetRigMicGate(prof.Id) : (false, DualVocalsRules.DEFAULT_BLEED_GUARD_DBFS);
            float globalSens = settings?.MicrophoneSensitivity?.Value ?? 2f;
            float effectiveGateDbfs = DualVocalsRules.ResolveEffectiveGateDbfs(hasCustomGate, customGateDbfs, globalSens);
            float gateNorm = DualVocalsRules.MeterNormalizedFraction(effectiveGateDbfs);

            Color hwBg = isAlert
                ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.14f)
                : isMic
                    ? MaterialTokens.WithAlpha(vocalAccent, 0.15f)
                    : isRg
                        ? MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.12f)
                        : MaterialTokens.SurfaceContainer;
            var hwCard = MaterialLayout.CreateSdfSurface(card, "HwCard", hwBg, radius: 16f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(hwCard, height: showRealMicMeter ? 92f : 72f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(hwCard, spacing: 3f, padding: new RectOffset(14, 14, 10, 8), expandWidth: true, expandHeight: false);

            var hkRow = MaterialLayout.CreateChild(hwCard, "HkRow");
            MaterialLayout.SetLayout(hkRow, height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(hkRow, align: TextAnchor.MiddleLeft);
            Color hkCol = isAlert ? MaterialTokens.ErrorWarmCrimson : isMic ? vocalAccent : MaterialTokens.Primary;
            MaterialLayout.SetLayout(MaterialLayout.CreateText(hkRow, isMic ? "MIC INPUT" : isRg ? "REAL GUITAR" : "HARDWARE", 10.8f, hkCol, FontWeight.Bold, uppercase: true), height: 15f, flexW: 1f, flexH: 0f);
            var statusTxt = MaterialLayout.CreateText(hkRow, hwStatus, 11f, hkCol, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(statusTxt, height: 15f);

            MaterialLayout.SetLayout(MaterialLayout.CreateText(hwCard, hwTitle, 13.8f, MaterialTokens.OnSurface, FontWeight.Bold), height: 19f, flexW: 1f, flexH: 0f);

            if (showRealMicMeter && boundMic is BassMicDevice bassMic)
            {
                var track = MaterialLayout.CreateSdfPill(hwCard, "MicMeterTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
                MaterialLayout.SetLayout(track, height: 6f, flexW: 1f, flexH: 0f);
                var fill = MaterialLayout.CreateSdfPill(track, "MicMeterFill", vocalAccent).rectTransform;
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(0f, 1f);
                fill.offsetMin = Vector2.zero;
                fill.offsetMax = Vector2.zero;

                var gateTick = MaterialLayout.CreatePanel(track, "GateTick", MaterialTokens.OnSurface, radius: 0);
                gateTick.anchorMin = new Vector2(gateNorm, -0.35f);
                gateTick.anchorMax = new Vector2(gateNorm, 1.35f);
                gateTick.pivot = new Vector2(0.5f, 0.5f);
                gateTick.sizeDelta = new Vector2(2f, 0f);
                gateTick.anchoredPosition = Vector2.zero;

                _liveMicMeters.Add(new LiveMicMeterEntry
                {
                    Mic = bassMic,
                    FillRt = fill,
                    GateTickRt = gateTick,
                    GateNormalized = gateNorm,
                    StatusTxt = statusTxt,
                });
            }

            MaterialLayout.SetLayout(MaterialLayout.CreateText(hwCard, hwSub, 11.2f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium), height: 15f, flexW: 1f, flexH: 0f);
            Action onHwClick = isMic
                ? () => CycleSeatMicrophone(player)
                : isRg
                    ? CycleRealGuitarMonitorTone
                    : () => OpenSeatControllerPicker(player);
            MaterialLayout.MakeInteractive(hwCard, onHwClick);

            // Compact Instrument / Difficulty / Bot Assist / Bleed Guard / Speed / Lefty Controls
            string instVal = isMic
                ? (prof.PartyVocalsChartPreference == PartyVocalsChartPreference.Solo ? "Vocals (Unison)" : "Vocals (Harmony)")
                : prof.CurrentInstrument.ToString();
            AddSeatOptionRow(card, "Instrument", instVal, onClick: () => CycleSeatInstrument(player), pulseKey: $"{prof.Id}:Instrument");
            AddSeatOptionRow(card, "Difficulty", prof.CurrentDifficulty.ToString(), onClick: () => CycleSeatDifficulty(prof), pulseKey: $"{prof.Id}:Difficulty");
            var capturedProf = prof;
            AddSeatOptionRow(
                card,
                "Bot Assist",
                prof.IsBot ? "On (Autoplay)" : "Off",
                valueColor: prof.IsBot ? MaterialTokens.Primary : MaterialTokens.OnSurface,
                onClick: () =>
                {
                    capturedProf.IsBot = !capturedProf.IsBot;
                    PlayerContainer.SaveProfiles();
                    _pendingOptionPulseKey = $"{capturedProf.Id}:BotAssist";
                    RefreshScreen();
                },
                pulseKey: $"{prof.Id}:BotAssist");
            if (isMic)
            {
                string gateLbl = DualVocalsRules.FormatBleedGuardLabel(hasCustomGate, customGateDbfs, globalSens);
                var capturedVocalProf = prof;
                AddSeatOptionRow(card, "Bleed Guard", gateLbl, valueColor: vocalAccent, onClick: () => StepSeatMicBleedGuard(capturedVocalProf), pulseKey: $"{prof.Id}:BleedGuard");
            }

            var spBox = MaterialLayout.CreateSdfSurface(card, "SpeedBox", MaterialTokens.SurfaceContainer, radius: 16f).rectTransform;
            MaterialLayout.SetLayout(spBox, height: 68f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(spBox, spacing: 6f, padding: new RectOffset(14, 14, 9, 8), expandWidth: true, expandHeight: false);
            var spHead = MaterialLayout.CreateChild(spBox, "SpHead");
            MaterialLayout.SetLayout(spHead, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(spHead, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(spHead, isMic ? "Scroll Speed" : "Note Speed", 12.2f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold), height: 17f, flexW: 1f, flexH: 0f);
            if (isMic)
            {
                int initialIdx = YARG.Gameplay.HUD.GameplayOvershellRules.GetVocalScrollSpeedPresetIndex(prof.VocalScrollSpeedMs);
                int initialMs = YARG.Gameplay.HUD.GameplayOvershellRules.VocalScrollSpeedPresetsMs[initialIdx];
                var spValTxt = MaterialLayout.CreateText(spHead, YARG.Gameplay.HUD.GameplayOvershellRules.FormatVocalScrollSpeedValue(initialMs), 12.2f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(spValTxt, height: 17f);
                MaterialLayout.CreateSdfSlider(spBox, "SeatVocalScrollSpeed", 0f, YARG.Gameplay.HUD.GameplayOvershellRules.VocalScrollSpeedPresetsMs.Length - 1, initialIdx, v =>
                {
                    int idx = Mathf.Clamp(Mathf.RoundToInt(v), 0, YARG.Gameplay.HUD.GameplayOvershellRules.VocalScrollSpeedPresetsMs.Length - 1);
                    int nextMs = YARG.Gameplay.HUD.GameplayOvershellRules.VocalScrollSpeedPresetsMs[idx];
                    string formatted = YARG.Gameplay.HUD.GameplayOvershellRules.FormatVocalScrollSpeedValue(nextMs);
                    if (!string.Equals(spValTxt.text, formatted, StringComparison.Ordinal))
                    {
                        spValTxt.text = formatted;
                        MaterialMotion.PulseValueText(spValTxt);
                    }
                    capturedProf.VocalScrollSpeedMs = nextMs;
                    AccountContainer.CaptureRigFeelToActivePlayer(capturedProf);
                    PlayerContainer.SaveProfiles();
                }, trackHeight: 8f, thumbHeight: 18f);
            }
            else
            {
                var spValTxt = MaterialLayout.CreateText(spHead, $"{prof.NoteSpeed:0.##}", 12.2f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(spValTxt, height: 17f);
                MaterialLayout.CreateSdfSlider(spBox, "SeatSpeed", 1f, 15f, Mathf.Clamp(prof.NoteSpeed, 1f, 15f), v =>
                {
                    float snapped = Mathf.Clamp(Mathf.Round(v * 4f) * 0.25f, 1f, 15f);
                    string formatted = $"{snapped:0.##}";
                    if (!string.Equals(spValTxt.text, formatted, StringComparison.Ordinal))
                    {
                        spValTxt.text = formatted;
                        MaterialMotion.PulseValueText(spValTxt);
                    }
                    capturedProf.NoteSpeed = snapped;
                    AccountContainer.CaptureRigFeelToActivePlayer(capturedProf);
                    PlayerContainer.SaveProfiles();
                }, trackHeight: 8f, thumbHeight: 18f);
            }

            if (!isMic)
            {
                AddSeatOptionRow(card, "Lefty Flip", prof.LeftyFlip ? "On" : "Off", onClick: () =>
                {
                    capturedProf.LeftyFlip = !capturedProf.LeftyFlip;
                    AccountContainer.CaptureRigFeelToActivePlayer(capturedProf);
                    PlayerContainer.SaveProfiles();
                    RefreshScreen();
                });
            }

            MaterialLayout.CreateSpacer(card, flexH: true);

            // Footer: Configure Hardware + Drop Out
            var edBtn = MaterialLayout.CreateSdfPill(card, "ConfigHwBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(edBtn, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(edBtn, spacing: 8f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(edBtn, "tune", 16f, MaterialTokens.OnSurface);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(edBtn, "Configure Hardware", 13f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true), height: 18f);
            MaterialLayout.MakeInteractive(edBtn, () => OpenProfileEditorForSeat(capturedProf));

            var dropBtn = MaterialLayout.CreateSdfPill(card, "DropOutBtn", MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.16f), raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(dropBtn, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(dropBtn, spacing: 8f, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(dropBtn, "person_remove", 16f, MaterialTokens.ErrorWarmCrimson);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(dropBtn, "Drop Out", 13f, MaterialTokens.ErrorWarmCrimson, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true), height: 18f);
            MaterialLayout.MakeInteractive(dropBtn, () =>
            {
                PlayerContainer.DisposePlayer(player);
                RefreshScreen();
            });
        }

        private void MountStandbyRigCard(RectTransform parent, YargProfile prof)
        {
            var rigStatus = InstrumentRigService.BuildRigStatus(prof);
            bool isStandby = rigStatus.ConnectionState == RigConnectionState.StandbyConnected;
            bool isNeedsSetup = rigStatus.ConnectionState == RigConnectionState.NeedsSetup;
            bool isUnplugged = rigStatus.ConnectionState == RigConnectionState.Unplugged;

            string iconName = rigStatus.GameMode switch
            {
                GameMode.ProGuitar => "music_note",
                GameMode.Vocals or GameMode.PartyVocals => "mic",
                GameMode.FourLaneDrums or GameMode.FiveLaneDrums or GameMode.EliteDrums => "sports_esports",
                GameMode.ProKeys => "piano",
                _ => "album",
            };

            Color cardBg = isStandby
                ? MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainer, 0.92f)
                : MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLow, 0.78f);
            Color borderCol = isStandby
                ? MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.65f)
                : isNeedsSetup
                    ? MaterialTokens.WithAlpha(MaterialTokens.OutlineVariant, 0.55f)
                    : MaterialTokens.EmptySeatDashedBorder;

            var card = MaterialLayout.CreateSdfSurface(
                parent,
                $"StandbyRig_{prof.Id}",
                cardBg,
                radius: 22f,
                borderColor: borderCol,
                borderThickness: isStandby ? 1.5f : 1f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(card, width: 200f, flexW: 1f, flexH: 1f);
            if (isUnplugged)
            {
                card.gameObject.AddComponent<CanvasGroup>().alpha = 0.60f;
            }
            MaterialLayout.AddHLayout(card, spacing: 12f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

            Color iconBg = isStandby
                ? MaterialTokens.PrimaryContainer
                : MaterialTokens.SurfaceContainerHigh;
            Color iconTint = isStandby
                ? MaterialTokens.Primary
                : MaterialTokens.OnSurfaceVariant;

            var iconTile = MaterialLayout.CreateSdfSurface(card, "Icon", iconBg, radius: 14f).rectTransform;
            MaterialLayout.SetLayout(iconTile, width: 44f, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(iconTile, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(iconTile, iconName, 22f, iconTint);

            var col = MaterialLayout.CreateChild(card, "Info");
            MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(col, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            MaterialLayout.SetLayout(MaterialLayout.CreateText(col, rigStatus.RigName, 16f, MaterialTokens.OnSurface, FontWeight.Bold), height: 21f, flexW: 1f, flexH: 0f);

            string dot = MaterialTokens.MidDot();
            string subLine = isStandby
                ? $"Plugged In · Click to Seat {dot} {rigStatus.LastAccountName}"
                : isNeedsSetup
                    ? "Needs Setup · Click to Configure"
                    : $"Unplugged · {rigStatus.LastAccountName}";
            Color subCol = isStandby
                ? MaterialTokens.Primary
                : isNeedsSetup
                    ? MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.72f)
                    : MaterialTokens.OnSurfaceMuted;
            MaterialLayout.SetLayout(MaterialLayout.CreateText(col, subLine, 12.2f, subCol, FontWeight.Medium), height: 17f, flexW: 1f, flexH: 0f);

            Color dotCol = isStandby
                ? MaterialTokens.Primary
                : MaterialTokens.OnSurfaceMuted;
            MaterialLayout.CreateStatusDot(card, dotCol, size: 9f);

            MaterialLayout.MakeInteractive(card, () =>
            {
                if (isStandby)
                {
                    JoinWithProfile(prof);
                }
                else
                {
                    OpenProfileEditorForSeat(prof);
                }
            });
        }

        private void MountAddInstrumentCard(RectTransform parent)
        {
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                "AddInstrumentCard",
                MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLow, 0.72f),
                radius: 22f,
                borderColor: MaterialTokens.EmptySeatDashedBorder,
                borderThickness: 1.5f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(card, width: 200f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(card, spacing: 12f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

            var iconTile = MaterialLayout.CreateSdfPill(card, "AddIcon", MaterialTokens.PrimaryContainer).rectTransform;
            MaterialLayout.SetLayout(iconTile, width: 44f, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(iconTile, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(iconTile, "add", 22f, MaterialTokens.Primary);

            var col = MaterialLayout.CreateChild(card, "Info");
            MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(col, spacing: 2f, expandWidth: true, expandHeight: false);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(col, "+ Add Instrument", 16f, MaterialTokens.OnSurface, FontWeight.Bold), height: 21f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(col, "Pair controller, mic, or Real Guitar", 12.2f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium), height: 17f, flexW: 1f, flexH: 0f);

            MaterialLayout.MakeInteractive(card, OpenAddInstrumentModal);
        }

        private void AddSeatOptionRow(
            RectTransform parent,
            string label,
            string val,
            Color? valueColor = null,
            Action? onClick = null,
            string? pulseKey = null)
        {
            var row = MaterialLayout.CreateSdfPill(
                parent,
                $"Opt_{label}",
                MaterialTokens.SurfaceContainer,
                raycastTarget: onClick != null).rectTransform;
            MaterialLayout.SetLayout(row, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 8f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);

            MaterialLayout.SetLayout(
                MaterialLayout.CreateText(row, label, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true),
                height: 17f);
            var valTxt = MaterialLayout.CreateText(row, val, 12.5f, valueColor ?? MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight);
            MaterialLayout.SetLayout(valTxt, height: 17f, flexW: 1f, flexH: 0f);

            if (pulseKey != null && _pendingOptionPulseKey == pulseKey)
            {
                _pendingOptionPulseKey = null;
                MaterialMotion.PulseValueText(valTxt);
            }

            if (onClick != null) MaterialLayout.MakeInteractive(row, onClick);
        }

        // =========================================================================
        // LIVE ACTIONS
        // =========================================================================

        private void JoinWithProfile(YargProfile prof)
        {
            string rigName = InstrumentRigService.BuildRigStatus(prof).RigName;
            var seated = InstrumentRigService.SeatRig(prof);
            if (seated != null)
            {
                ToastManager.ToastSuccess($"Joined Stage · {rigName}");
            }
            RefreshScreen();
        }

        private void OpenAddInstrumentModal()
        {
            var unconfigured = InstrumentRigService.GetUnconfiguredDetectedDevices();
            var options = new List<V3ModalOption>();
            foreach (var dev in unconfigured)
            {
                var captured = dev;
                string icon = captured.Kind == InstrumentHardwareKind.Microphone
                    ? "mic"
                    : captured.Kind == InstrumentHardwareKind.RealGuitarAudio
                        ? "music_note"
                        : "sports_esports";
                options.Add(new V3ModalOption(
                    captured.DisplayName,
                    subtitle: $"{captured.Detail} · Click to add & seat on stage",
                    iconName: icon,
                    badgeText: "Detected",
                    isHighlighted: true,
                    onSelect: () =>
                    {
                        var created = InstrumentRigService.CreateAndLinkRig(
                            captured.DisplayName,
                            captured.SuggestedGameMode,
                            accountId: null,
                            device: captured.Controller,
                            realGuitarInput: captured.RealGuitarInputValue,
                            seatImmediately: false);
                        if (captured.Microphone.HasValue)
                        {
                            var micVal = captured.Microphone.Value;
                            InstrumentRigService.ClearSuppressionForDevice(null, micDisplayName: captured.DisplayName, micId: micVal.Id);
                            AccountContainer.UpdateRigDeviceName(created.Id, captured.DisplayName);
                            BindingsContainer.GetDeviceInfoForProfile(created)?.RememberMicrophone(micVal);
                            BindingsContainer.SaveBindings();
                        }
                        var seatedPlayer = InstrumentRigService.SeatRig(created);
                        if (seatedPlayer != null)
                        {
                            ToastManager.ToastSuccess($"Added & seated '{captured.DisplayName}'");
                        }
                        else
                        {
                            ToastManager.ToastInformation($"Added '{captured.DisplayName}' in Standby");
                        }
                        if (isActiveAndEnabled) RefreshScreen();
                    }));
            }

            options.Add(new V3ModalOption(
                "Add Bot Assist / Autoplay Seat",
                subtitle: "Preview any charted instrument (Guitar, Drums, Keys, Vocals, Real Guitar) without hardware.",
                iconName: "smart_toy",
                badgeText: "Autoplay",
                isHighlighted: unconfigured.Count == 0,
                onSelect: () =>
                {
                    var botRig = InstrumentRigService.CreateAndLinkRig(
                        "Bot Assist Preview",
                        GameMode.FiveFretGuitar,
                        accountId: null,
                        seatImmediately: false);
                    botRig.IsBot = true;
                    PlayerContainer.SaveProfiles();
                    var seatedPlayer = InstrumentRigService.SeatRig(botRig);
                    if (seatedPlayer != null)
                    {
                        ToastManager.ToastSuccess("Added Bot Assist (Autoplay) Preview Seat");
                    }
                    if (isActiveAndEnabled) RefreshScreen();
                }));

            options.Add(new V3ModalOption(
                "Open Instruments & Audio",
                subtitle: "Configure calibration, bindings, or blank hardware rigs.",
                iconName: "tune",
                onSelect: () => OpenProfileEditorForSeat(null)));

            V3ModalSheet.ShowList(
                "Add Instrument Rig",
                "Select a detected device to add & seat immediately.",
                options);
        }

        private void StepSeatMicBleedGuard(YargProfile prof)
        {
            float globalSens = SettingsManager.Settings?.MicrophoneSensitivity?.Value ?? 2f;
            var (hasCustom, curGate) = AccountContainer.GetRigMicGate(prof.Id);
            float effective = DualVocalsRules.ResolveEffectiveGateDbfs(hasCustom, curGate, globalSens);

            if (!hasCustom)
            {
                float firstStep = DualVocalsRules.StepBleedGuardDbfs(effective, 1);
                AccountContainer.SetRigMicGate(prof.Id, hasCustomGate: true, firstStep);
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                ToastManager.ToastInformation($"Bleed Guard -> {firstStep:0} dB");
            }
            else if (curGate >= -24f)
            {
                AccountContainer.SetRigMicGate(prof.Id, hasCustomGate: false, DualVocalsRules.DEFAULT_BLEED_GUARD_DBFS);
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                ToastManager.ToastInformation("Bleed Guard -> Default");
            }
            else
            {
                float next = DualVocalsRules.StepBleedGuardDbfs(curGate, 1);
                AccountContainer.SetRigMicGate(prof.Id, hasCustomGate: true, next);
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
                ToastManager.ToastInformation($"Bleed Guard -> {next:0} dB");
            }

            _pendingOptionPulseKey = $"{prof.Id}:BleedGuard";
            RefreshScreen();
        }

        private void CycleSeatInstrument(YargPlayer player)
        {
            var prof = player.Profile;
            int idx = Array.FindIndex(QuickInstrumentOrder, o =>
                (DualVocalsRules.IsVocalMode(o.Mode) && DualVocalsRules.IsVocalMode(prof.GameMode)) ||
                (o.Mode == prof.GameMode && o.Inst == prof.CurrentInstrument));
            int nextIdx = (idx + 1) % QuickInstrumentOrder.Length;
            var next = QuickInstrumentOrder[nextIdx];

            if (DualVocalsRules.IsVocalMode(next.Mode) &&
                !DualVocalsRules.IsVocalMode(prof.GameMode) &&
                !InstrumentRigService.CanSeatAnotherVocalist(prof))
            {
                ToastManager.ToastWarning(DualVocalsRules.MAX_VOCALISTS_TOAST);
                next = QuickInstrumentOrder[(nextIdx + 1) % QuickInstrumentOrder.Length];
            }

            if (DualVocalsRules.IsVocalMode(next.Mode))
            {
                VocalProfileMigration.SelectVocals(prof);
                prof.PartyVocalsChartPreference = PartyVocalsChartPreference.Solo;
                InstrumentRigService.SyncVocalMicGateIfNeeded(prof);
            }
            else
            {
                prof.GameMode = next.Mode;
                prof.CurrentInstrument = next.Inst;
            }

            PlayerContainer.SaveProfiles();
            player.DeviceInfo?.RefreshGameMode();
            _pendingOptionPulseKey = $"{prof.Id}:Instrument";
            RefreshScreen();
        }

        private void CycleSeatDifficulty(YargProfile prof)
        {
            int idx = Array.IndexOf(QuickDifficulties, prof.CurrentDifficulty);
            prof.CurrentDifficulty = QuickDifficulties[(idx + 1) % QuickDifficulties.Length];
            prof.DifficultyFallback = prof.CurrentDifficulty;
            AccountContainer.CaptureRigFeelToActivePlayer(prof);
            PlayerContainer.SaveProfiles();
            _pendingOptionPulseKey = $"{prof.Id}:Difficulty";
            RefreshScreen();
        }

        private void CycleRealGuitarMonitorTone()
        {
            var settings = SettingsManager.Settings;
            if (settings == null) return;
            var tones = new[] { RealGuitarMonitorTone.Dry, RealGuitarMonitorTone.CleanAmp, RealGuitarMonitorTone.Crunch, RealGuitarMonitorTone.Acoustic };
            int idx = Array.IndexOf(tones, settings.RealGuitarMonitorTone.Value);
            var next = tones[(idx + 1) % tones.Length];
            settings.RealGuitarMonitorTone.Value = next;
            SettingsManager.SaveSettings();
            ToastManager.ToastSuccess($"Real Guitar Tone -> {next}");
            RefreshScreen();
        }

        private void OpenSeatControllerPicker(YargPlayer player)
        {
            if (V3ModalSheet.IsOpen) return;
            var detected = InputSystem.devices
                .Where(d => d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d))
                .ToList();
            if (detected.Count == 0)
            {
                ToastManager.ToastWarning("No controllers detected");
                return;
            }

            var devInfo = player.DeviceInfo;
            string rigName = InstrumentRigService.BuildRigStatus(player.Profile).RigName;
            var options = new List<V3ModalOption>(detected.Count);
            foreach (var dev in detected)
            {
                var captured = dev;
                bool isBound = devInfo != null && devInfo.ContainsController(captured);
                var otherOwner = PlayerContainer.GetControllerUser(captured);
                options.Add(new V3ModalOption(
                    captured.displayName,
                    subtitle: otherOwner != null && otherOwner != player
                        ? $"{captured.layout} · Currently on {InstrumentRigService.BuildRigStatus(otherOwner.Profile).RigName}"
                        : captured.layout,
                    iconName: captured is Keyboard ? "keyboard" : "sports_esports",
                    badgeText: isBound ? "Bound" : null,
                    isHighlighted: isBound,
                    onSelect: () =>
                    {
                        if (isBound)
                        {
                            devInfo?.RemoveController(captured);
                        }
                        else
                        {
                            var owner = PlayerContainer.GetControllerUser(captured);
                            if (owner != null && owner != player) owner.DeviceInfo.RemoveController(captured);
                            devInfo?.AddController(captured);
                            player.EnableInputs();
                        }
                        BindingsContainer.SaveBindings();
                        if (isActiveAndEnabled) RefreshScreen();
                    }));
            }

            V3ModalSheet.ShowList(
                $"Bind Controller: {rigName}",
                "Click a connected device to bind or unbind it.",
                options);
        }

        private void CycleFirstVocalMic()
        {
            var vox = PlayerContainer.Players.FirstOrDefault(p => p.Profile.GameMode is GameMode.Vocals or GameMode.PartyVocals);
            if (vox != null) CycleSeatMicrophone(vox);
        }

        private void CycleSeatMicrophone(YargPlayer player)
        {
            var connected = MicrophoneWatcher.Connected
                .OrderBy(info => MicrophoneClaim.IsBluetoothHandsFreeDevice(info.DisplayName) ? 1 : 0)
                .ThenBy(info => MicrophoneWatcher.GetDisambiguatedDisplayName(info), StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (connected.Count == 0)
            {
                ToastManager.ToastWarning("No microphones detected");
                return;
            }
            var curMic = player.DeviceInfo?.Microphones.FirstOrDefault();
            int idx = curMic != null
                ? connected.FindIndex(m => m.Id == curMic.Id)
                : -1;
            var next = connected[(idx + 1) % connected.Count];
            BindMicAsync(player, next).Forget();
        }

        private async UniTaskVoid BindMicAsync(YargPlayer player, InputDeviceInfo mic)
        {
            string dispName = MicrophoneWatcher.GetDisambiguatedDisplayName(mic);
            player.DeviceInfo?.RemoveAllMicrophones();
            bool unique = MicrophoneWatcher.Connected.Count(other => other.Id == mic.Id) == 1;
            var res = await MicrophoneClaim.TryClaimAsync(player, mic, matchSavedBinding: unique);
            if (res is MicrophoneClaimResult.Claimed or MicrophoneClaimResult.AlreadyHeld)
            {
                AccountContainer.UpdateRigDeviceName(player.Profile.Id, dispName);
                InstrumentRigService.SyncVocalMicGateIfNeeded(player.Profile);
                BindingsContainer.SaveBindings();
                ToastManager.ToastSuccess($"Switched Mic -> {dispName}");
            }
            else
            {
                ToastManager.ToastWarning($"Could not bind '{dispName}' ({res})");
            }
            if (isActiveAndEnabled) RefreshScreen();
        }

        private void OpenProfileEditorForSeat(YargProfile? prof)
        {
            RequestClose?.Invoke();
            ProfilesBindings10FtOverlay.RequestOpenEditorForProfile(prof, openBindings: false);
            MenuManager.Instance?.OpenOrFocusMenu(MenuManager.Menu.ProfileList);
        }

        protected override void OnNavigateVertical(int delta)
        {
            MaterialLayout.StepScrollRect(_dockScroll, delta, pixelsPerStep: 140f);
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            MaterialLayout.StepScrollRect(_dockScroll, direction, pixelsPerStep: fastModifier ? 260f : 120f);
            return true;
        }

        protected override void OnFretRed()
        {
            RequestClose?.Invoke();
        }

        protected override void OnFretYellow()
        {
            OpenAddInstrumentModal();
        }

        protected override void OnFretOrange()
        {
            CycleFirstVocalMic();
        }

        protected override void OnFretBlue()
        {
            var firstActive = PlayerContainer.Players.FirstOrDefault(p => p?.Profile != null);
            OpenProfileEditorForSeat(firstActive?.Profile);
        }
    }
}
