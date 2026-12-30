#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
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
using YARG.Settings.Customization;
using YARG.UI.Material10Ft;

namespace YARG.Menu.Overshell
{
    /// <summary>
    /// FretShift AAA UI v3 Stage Dock Overshell backed 100% by real YARG player seating,
    /// device ownership, microphone dBFS polling, and Real Guitar audio settings:
    /// - V3-14A · Press Start to Join (scrollable profile list + real detected hardware bar)
    /// - V3-14B · Active Player Seat Drawers (up to 4 simultaneous live seats)
    /// </summary>
    public sealed class StageDock10FtOverlay : MaterialScreenBase
    {
        public enum DockMode
        {
            Join = 0,
            SeatDrawers = 1,
        }

        private sealed class SeatCardViewModel
        {
            public string Name = string.Empty;
            public string RoleSub = string.Empty;
            public string SeatBadge = string.Empty;
            public string HwKicker = string.Empty;
            public string HwStatus = string.Empty;
            public string HwTitle = string.Empty;
            public string HwSub = string.Empty;
            public string Instrument = string.Empty;
            public string Difficulty = string.Empty;
            public string ExtraLabel = string.Empty;
            public string ExtraValue = string.Empty;
            public float NoteSpeed = 5f;
            public string SpeedLabel = "Note Speed";
            public string ToggleRowLabel = "Lefty Flip · Bot";
            public string ToggleRowVal = "Off · Off";
            public string HighwayCamera = string.Empty;
            public string WalletLine = string.Empty;
            public bool IsMicCard;
            public bool IsRealGuitarCard;
            public bool HasBoundMic;
            public bool IsFocused;
            public BassMicDevice? MicDevice;
        }

        private sealed class LiveMicMeterEntry
        {
            public BassMicDevice Mic = null!;
            public RectTransform FillRt = null!;
            public TextMeshProUGUI StatusTxt = null!;
            public float HoldDb = -60f;
        }

        private static readonly (GameMode Mode, Instrument Inst, string Label)[] QuickInstrumentOrder =
        {
            (GameMode.ProGuitar, Instrument.ProGuitar_22Fret, "Real Guitar 22"),
            (GameMode.FiveFretGuitar, Instrument.FiveFretGuitar, "5-Fret Lead"),
            (GameMode.FiveFretGuitar, Instrument.FiveFretBass, "5-Fret Bass"),
            (GameMode.FourLaneDrums, Instrument.ProDrums, "Pro Drums"),
            (GameMode.Vocals, Instrument.Vocals, "Lead Vocals"),
        };

        private static readonly Difficulty[] QuickDifficulties =
        {
            Difficulty.Easy,
            Difficulty.Medium,
            Difficulty.Hard,
            Difficulty.Expert,
        };

        private DockMode _mode = DockMode.Join;
        private int _activeJoinSeatIdx;
        private int _joinProfileFocusIdx;
        private readonly List<YargProfile> _availableProfiles = new();
        private readonly List<RectTransform> _joinProfileRowRts = new();
        private readonly List<LiveMicMeterEntry> _liveMicMeters = new();
        private float _micPollTimer;

        private MaterialScreenShell _shell = null!;
        private TextMeshProUGUI _topLeftSubTxt = null!;
        private TextMeshProUGUI _topRightStatusTxt = null!;
        private RectTransform _dockRowHost = null!;
        private ScrollRect? _joinListScroll;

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

        public int QaGetJoinProfileRowCount() => _joinProfileRowRts.Count;

        public bool QaClickJoinProfile(int idx)
        {
            if (idx < 0 || idx >= _availableProfiles.Count) return false;
            JoinWithProfile(_availableProfiles[idx]);
            return true;
        }

        public bool QaCycleSeatInstrument(int seatIdx)
        {
            var seated = PlayerContainer.Players.Where(p => !p.Profile.IsBot).ToList();
            if (seatIdx < 0 || seatIdx >= seated.Count) return false;
            CycleSeatInstrument(seated[seatIdx]);
            return true;
        }

        public bool QaDropOutSeat(int seatIdx)
        {
            var seated = PlayerContainer.Players.Where(p => !p.Profile.IsBot).ToList();
            if (seatIdx < 0 || seatIdx >= seated.Count) return false;
            PlayerContainer.DisposePlayer(seated[seatIdx]);
            if (isActiveAndEnabled) RefreshScreen();
            return true;
        }
#endif

        protected override int SortingOrder => 180;
        protected override bool UseV3Native1080pCanvas => true;

        protected override void OnScreenOpened()
        {
            PlayerContainer.PlayerAdded += OnPlayersChanged;
            PlayerContainer.PlayerRemoved += OnPlayersChanged;
            InstrumentRigService.RigsChanged += MarkDirty;

            int seatedCount = PlayerContainer.Players.Count(p => !p.Profile.IsBot);
            if (_mode != DockMode.Join && _mode != DockMode.SeatDrawers)
            {
                _mode = seatedCount > 0 ? DockMode.SeatDrawers : DockMode.Join;
            }
            _activeJoinSeatIdx = Mathf.Clamp(seatedCount, 0, 3);
            _joinProfileFocusIdx = 0;
        }

        protected override void OnScreenClosed()
        {
            PlayerContainer.PlayerAdded -= OnPlayersChanged;
            PlayerContainer.PlayerRemoved -= OnPlayersChanged;
            InstrumentRigService.RigsChanged -= MarkDirty;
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

                float peak = entry.Mic.TakePeakDecibels();
                if (float.IsFinite(peak))
                {
                    entry.HoldDb = Mathf.Max(peak, entry.HoldDb - 1.5f);
                }
                else
                {
                    entry.HoldDb = Mathf.Max(-60f, entry.HoldDb - 1.5f);
                }

                float clampedDb = Mathf.Clamp(entry.HoldDb, -60f, 0f);
                float frac = Mathf.InverseLerp(-60f, 0f, clampedDb);
                entry.FillRt.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
                entry.StatusTxt.text = clampedDb <= -59f ? "Silent" : $"{Mathf.RoundToInt(clampedDb)} dBFS";
            }
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            var scrim = MaterialLayout.CreatePanel(
                host,
                "StageDockDimScrim",
                new Color(14f / 255f, 12f / 255f, 11f / 255f, 0.96f),
                radius: 0,
                raycastTarget: true);
            MaterialLayout.Stretch(scrim);

            var topEdgeScrim = MaterialLayout.CreatePanel(
                host,
                "StageDockTopEdgeScrim",
                new Color(12f / 255f, 10f / 255f, 9f / 255f, 0.97f),
                radius: 0,
                raycastTarget: false);
            topEdgeScrim.anchorMin = new Vector2(0f, 0.87f);
            topEdgeScrim.anchorMax = new Vector2(1f, 1f);
            topEdgeScrim.offsetMin = Vector2.zero;
            topEdgeScrim.offsetMax = Vector2.zero;

            var bottomEdgeScrim = MaterialLayout.CreatePanel(
                host,
                "StageDockBottomEdgeScrim",
                new Color(12f / 255f, 10f / 255f, 9f / 255f, 0.98f),
                radius: 0,
                raycastTarget: false);
            bottomEdgeScrim.anchorMin = new Vector2(0f, 0f);
            bottomEdgeScrim.anchorMax = new Vector2(1f, 0.10f);
            bottomEdgeScrim.offsetMin = Vector2.zero;
            bottomEdgeScrim.offsetMax = Vector2.zero;

            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 82f,
                ShowSubBar = false,
                FooterHeight = 56f,
                HorizontalPadding = 44f,
                BackdropTexture = null,
                BackdropAlpha = 0f,
                CyanGlowAlpha = 0f,
                GoldGlowAlpha = 0.04f,
                TransparentBackground = true,
                TransparentFooter = true,
            });
            _shell.Mount(host);

            BuildTopStatusCapsules(_shell.TopBarSlot);

            MaterialLayout.AddVLayout(
                _shell.BodySlot,
                spacing: 0f,
                padding: new RectOffset(44, 44, 8, 18),
                align: TextAnchor.LowerLeft,
                expandWidth: true,
                expandHeight: false);

            MaterialLayout.CreateSpacer(_shell.BodySlot, flexH: true);

            _dockRowHost = MaterialLayout.CreateChild(_shell.BodySlot, "StageDockRow");
            MaterialLayout.SetLayout(_dockRowHost, flexW: 1f, flexH: 0f, minH: 200f);
            MaterialLayout.AddHLayout(
                _dockRowHost,
                spacing: 18f,
                align: TextAnchor.LowerLeft,
                expandWidth: false,
                expandHeight: false);
        }

        private void BuildTopStatusCapsules(RectTransform parent)
        {
            var bar = MaterialLayout.CreateChild(parent, "StageDockTopBar");
            MaterialLayout.SetLayout(bar, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(bar, spacing: 16f, padding: new RectOffset(44, 44, 18, 0), align: TextAnchor.MiddleLeft);

            var leftPill = MaterialLayout.CreateSdfPill(
                bar,
                "StageDockLeftPill",
                new Color(26f / 255f, 24f / 255f, 22f / 255f, 0.94f),
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(leftPill, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(leftPill, spacing: 10f, padding: new RectOffset(18, 20, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(leftPill, "group_add", 18f, MaterialTokens.Primary);
            _topLeftSubTxt = MaterialLayout.CreateText(leftPill, "Stage Dock Overshell · Drop In or Switch Bandmates From Any Menu", 13.5f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: true);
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
        }

        protected override void RefreshScreen()
        {
            _liveMicMeters.Clear();
            _joinProfileRowRts.Clear();
            _joinListScroll = null;
            _dockRowHost.DestroyChildren();

            if (_mode == DockMode.Join)
            {
                BuildLiveJoinDock();
            }
            else
            {
                BuildLiveSeatDrawers();
            }
        }

        // =========================================================================
        // V3-14A · PRESS START TO JOIN (SCROLLABLE PROFILE LIST)
        // =========================================================================

        private void BuildLiveJoinDock()
        {
            string dot = MaterialTokens.MidDot();
            int micCount = MicrophoneWatcher.Connected.Count;
            int ctrlCount = InputSystem.devices.Count(d => d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d));
            var rgInputRaw = SettingsManager.Settings?.RealGuitarInput?.Value ?? RealGuitarInputs.AUTO;
            string rgDisplay = RealGuitarInputs.DisplayName(rgInputRaw);

            _topLeftSubTxt.text = $"Stage Dock Overshell {dot} Drop In or Switch Bandmates From Any Menu";
            _topRightStatusTxt.text = $"{ctrlCount} Controller(s) {dot} {micCount} Mic(s) Detected";

            _availableProfiles.Clear();
            _availableProfiles.AddRange(PlayerContainer.Profiles.Where(p => p != null && !p.IsBot && !PlayerContainer.IsProfileTaken(p)));
            _joinProfileFocusIdx = Mathf.Clamp(_joinProfileFocusIdx, 0, Math.Max(0, _availableProfiles.Count - 1));

            var seated = PlayerContainer.Players.Where(p => !p.Profile.IsBot).Take(4).ToList();

            string hwLine = micCount > 0 || ctrlCount > 0
                ? $"{ctrlCount} Controller(s) {dot} {micCount} Mic(s) Ready"
                : "No Controllers or Mics Detected";
            string hwSub = $"Real Guitar Input: {rgDisplay}";
            string statusBadge = (ctrlCount + micCount) > 0 ? "Detected" : "Check USB";

            MountJoinDrawerCard(
                _dockRowHost,
                seatNumber: _activeJoinSeatIdx + 1,
                hwLine: hwLine,
                hwSub: hwSub,
                hwBadge: statusBadge,
                profiles: _availableProfiles,
                focusIdx: _joinProfileFocusIdx,
                onPickProfile: JoinWithProfile,
                onQuickCreate: QuickCreateAndJoinProfile);

            int slotsRemaining = 3;
            for (int i = 0; i < seated.Count && slotsRemaining > 0; i++)
            {
                var p = seated[i];
                var acc = AccountContainer.GetActiveAccount(p.Profile.Id);
                MountCompactReadySeat(
                    _dockRowHost,
                    seatNumber: i + 1,
                    name: acc?.DisplayName ?? p.Profile.Name,
                    sub: $"{p.Profile.CurrentInstrument} {dot} {p.Profile.CurrentDifficulty}",
                    meta: $"Speed {p.Profile.NoteSpeed:0.##}",
                    onClick: () => { _mode = DockMode.SeatDrawers; RefreshScreen(); });
                slotsRemaining--;
            }

            int nextOpenNum = seated.Count + 2;
            while (slotsRemaining > 0)
            {
                int targetSeat = Math.Min(4, nextOpenNum++) - 1;
                MountOpenDashedSeat(_dockRowHost, targetSeat + 1, () =>
                {
                    _activeJoinSeatIdx = targetSeat;
                    _mode = DockMode.Join;
                    RefreshScreen();
                });
                slotsRemaining--;
            }

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Join Selected Profile", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Close Stage Dock", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Quick New Profile", QuickCreateAndJoinProfile, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.SurfaceContainerHigh, "Toggle Seat Options", () => { _mode = DockMode.SeatDrawers; RefreshScreen(); }, FretPromptKind.Start),
                },
                RightCaption = "Stage Dock Available on Main Menu, Quickplay & Band Tour",
            });
        }

        private void MountJoinDrawerCard(
            RectTransform parent,
            int seatNumber,
            string hwLine,
            string hwSub,
            string hwBadge,
            IReadOnlyList<YargProfile> profiles,
            int focusIdx,
            Action<YargProfile> onPickProfile,
            Action onQuickCreate)
        {
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                "ActiveJoinDrawer",
                new Color(26f / 255f, 24f / 255f, 22f / 255f, 0.96f),
                radius: 36f,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1.5f,
                shadowSoftness: 32f,
                shadowOffsetY: -12f,
                shadowAlpha: 0.62f).rectTransform;
            MaterialLayout.SetLayout(card, width: 560f, height: 616f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 14f, padding: new RectOffset(28, 28, 26, 22), expandWidth: true, expandHeight: false);

            var head = MaterialLayout.CreateChild(card, "JoinHead");
            MaterialLayout.SetLayout(head, height: 54f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(head, align: TextAnchor.UpperLeft);

            var hCol = MaterialLayout.CreateChild(head, "HCol");
            MaterialLayout.SetLayout(hCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(hCol, spacing: 2f, expandWidth: true, expandHeight: false);
            var kicker = MaterialLayout.CreateText(hCol, $"PRESS START TO JOIN · {profiles.Count} AVAILABLE", 12f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true);
            kicker.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(kicker, height: 17f);
            var kTitle = MaterialLayout.CreateDisplayText(hCol, "Choose an Instrument", 30f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(kTitle, height: 38f);

            var seatPill = MaterialLayout.CreateSdfPill(head, "SeatActivePill", MaterialTokens.PrimaryContainer).rectTransform;
            MaterialLayout.SetLayout(seatPill, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(seatPill, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var st = MaterialLayout.CreateText(seatPill, $"Seat {seatNumber} · Active", 12.5f, MaterialTokens.Primary, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(st, height: 18f);

            // Real Detected Hardware Bar
            var hwBar = MaterialLayout.CreateSdfSurface(card, "HwLiveBar", MaterialTokens.SurfaceContainer, radius: 20f).rectTransform;
            MaterialLayout.SetLayout(hwBar, height: 64f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(hwBar, spacing: 12f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);

            var hwIc = MaterialLayout.CreateSdfPill(hwBar, "HwIcon", MaterialTokens.TertiaryContainer).rectTransform;
            MaterialLayout.SetLayout(hwIc, width: 38f, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(hwIc, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(hwIc, "cable", 19f, MaterialTokens.StageSage);

            var hwCol = MaterialLayout.CreateChild(hwBar, "HwCol");
            MaterialLayout.SetLayout(hwCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(hwCol, spacing: 2f, expandWidth: true, expandHeight: false);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(hwCol, hwLine, 14.5f, MaterialTokens.OnSurface, FontWeight.Bold), height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(hwCol, hwSub, 12.2f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium), height: 17f, flexW: 1f, flexH: 0f);

            var badgePill = MaterialLayout.CreateSdfPill(hwBar, "HwStatusPill", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(badgePill, height: 26f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(badgePill, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(badgePill, hwBadge, 12f, MaterialTokens.StageSage, FontWeight.Bold, allowOverflow: true), height: 16f);

            // Scrollable Profile List showing ALL available profiles (zero truncation!)
            _joinListScroll = MaterialLayout.CreateVerticalScrollView(card, "JoinProfileScroll", spacing: 10f, padding: new RectOffset(2, 8, 2, 6));
            MaterialLayout.SetLayout(_joinListScroll.GetComponent<RectTransform>(), flexW: 1f, flexH: 1f, minH: 220f);
            var listHost = _joinListScroll.content;

            if (profiles.Count == 0)
            {
                var emptyRow = MaterialLayout.CreateSdfSurface(listHost, "EmptyProfilesRow", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
                MaterialLayout.SetLayout(emptyRow, height: 90f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddVLayout(emptyRow, spacing: 4f, padding: new RectOffset(20, 20, 18, 18), align: TextAnchor.MiddleCenter);
                MaterialLayout.SetLayout(MaterialLayout.CreateText(emptyRow, "All Profiles Already Seated", 17f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center), height: 22f);
                MaterialLayout.SetLayout(MaterialLayout.CreateText(emptyRow, "Use Quick New Profile below to create another bandmate.", 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.Center), height: 18f);
            }
            else
            {
                for (int i = 0; i < profiles.Count; i++)
                {
                    var p = profiles[i];
                    bool focused = i == focusIdx;
                    var rigStatus = InstrumentRigService.BuildRigStatus(p);
                    string stateLabel = rigStatus.ConnectionState == RigConnectionState.StandbyConnected
                        ? "Standby"
                        : rigStatus.ConnectionState == RigConnectionState.Unplugged
                            ? "Unplugged"
                            : "Setup";
                    Color stateCol = rigStatus.ConnectionState == RigConnectionState.StandbyConnected
                        ? MaterialTokens.StageSage
                        : MaterialTokens.OnSurfaceMuted;
                    string sub = $"{p.CurrentInstrument} · Last: {rigStatus.LastAccountName} · {stateLabel}";
                    string rightCue = stateLabel;

                    var row = MaterialLayout.CreateSdfSurface(
                        listHost,
                        $"JoinProf_{i}",
                        focused ? MaterialTokens.FocusSurface : MaterialTokens.SurfaceContainer,
                        radius: 26f,
                        shadowSoftness: focused ? 20f : 0f,
                        shadowOffsetY: -8f,
                        shadowAlpha: focused ? 0.48f : 0f,
                        raycastTarget: true).rectTransform;
                    MaterialLayout.SetLayout(row, height: focused ? 84f : 74f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(row, spacing: 14f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleLeft);

                    var av = MaterialLayout.CreateSdfSurface(row, "Av", focused ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHigh, radius: 14f).rectTransform;
                    MaterialLayout.SetLayout(av, width: 44f, height: 44f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
                    var at = MaterialLayout.CreateDisplayText(av, MaterialTokens.BuildMonogram(rigStatus.RigName), 18f, focused ? MaterialTokens.OnPrimary : MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                    MaterialLayout.SetLayout(at, flexW: 1f, flexH: 1f);

                    var col = MaterialLayout.CreateChild(row, "TextCol");
                    MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddVLayout(col, spacing: 2f, expandWidth: true, expandHeight: false);
                    var nm = MaterialLayout.CreateDisplayText(col, rigStatus.RigName, focused ? 21f : 18f, focused ? MaterialTokens.OnFocusSurface : MaterialTokens.OnSurface, FontWeight.Heavy);
                    MaterialLayout.SetLayout(nm, height: MaterialLayout.SafeLineHeight(focused ? 21f : 18f), flexW: 1f, flexH: 0f);
                    var sb = MaterialLayout.CreateText(col, sub, 12.2f, focused ? MaterialTokens.OnFocusSubtext : stateCol, FontWeight.Medium);
                    MaterialLayout.SetLayout(sb, height: 18f, flexW: 1f, flexH: 0f);

                    if (focused)
                    {
                        var joinPill = MaterialLayout.CreateSdfPill(row, "JoinBtn", MaterialTokens.OnFocusSurface).rectTransform;
                        MaterialLayout.SetLayout(joinPill, height: 34f, flexW: 0f, flexH: 0f);
                        MaterialLayout.AddHLayout(joinPill, spacing: 6f, padding: new RectOffset(8, 14, 0, 0), align: TextAnchor.MiddleCenter);
                        MaterialLayout.CreateFretPromptBadge(joinPill, FretPromptKind.Green, 20f);
                        MaterialLayout.SetLayout(MaterialLayout.CreateText(joinPill, "Join", 13.5f, MaterialTokens.FocusSurface, FontWeight.Bold, allowOverflow: true), height: 18f);
                    }
                    else
                    {
                        MaterialLayout.SetLayout(MaterialLayout.CreateText(row, rightCue, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true), height: 20f);
                    }

                    var captured = p;
                    MaterialLayout.MakeInteractive(row, () => onPickProfile(captured));
                    _joinProfileRowRts.Add(row);
                }
            }

            // [Y] Quick New Profile Row
            var quickNew = MaterialLayout.CreateSdfPill(
                card,
                "QuickNewProfileBtn",
                MaterialTokens.PrimaryContainer,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(quickNew, height: 52f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(quickNew, spacing: 12f, padding: new RectOffset(18, 16, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(quickNew, "person_add", 20f, MaterialTokens.Primary);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(quickNew, "Quick New Profile", 15.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold), height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.CreateFretPromptBadge(quickNew, FretPromptKind.Yellow, 22f);
            MaterialLayout.MakeInteractive(quickNew, onQuickCreate);

            var foot = MaterialLayout.CreateChild(card, "JoinCardFoot");
            MaterialLayout.SetLayout(foot, height: 26f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(foot, spacing: 12f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateFretPromptBadge(foot, FretPromptKind.Green, 20f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(foot, "Join Seat", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true), height: 18f);
            MaterialLayout.CreateFretPromptBadge(foot, FretPromptKind.Red, 20f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(foot, "Cancel", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true), height: 18f);
            MaterialLayout.CreateSpacer(foot, flexW: true);
            string autoLinkName = profiles.Count > 0 ? profiles[Mathf.Clamp(focusIdx, 0, profiles.Count - 1)].Name : "New Bandmate";
            MaterialLayout.SetLayout(MaterialLayout.CreateText(foot, $"Scroll for all {profiles.Count} profile(s) · Focus: {autoLinkName}", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true), height: 18f);
        }

        private void MountCompactReadySeat(RectTransform parent, int seatNumber, string name, string sub, string meta, Action onClick)
        {
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                $"ReadySeat_{seatNumber}",
                new Color(26f / 255f, 24f / 255f, 22f / 255f, 0.94f),
                radius: 28f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(card, width: 260f, height: 186f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 12f, padding: new RectOffset(22, 22, 20, 20), expandWidth: true, expandHeight: false);

            var top = MaterialLayout.CreateChild(card, "Top");
            MaterialLayout.SetLayout(top, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, align: TextAnchor.MiddleLeft);
            var av = MaterialLayout.CreateSdfSurface(top, "Av", MaterialTokens.PrimaryContainer, radius: 13f).rectTransform;
            MaterialLayout.SetLayout(av, width: 40f, height: 40f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
            var at = MaterialLayout.CreateDisplayText(av, MaterialTokens.BuildMonogram(name), 16f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(at, flexW: 1f, flexH: 1f);
            MaterialLayout.CreateSpacer(top, flexW: true);

            var rd = MaterialLayout.CreateSdfPill(top, "ReadyPill", MaterialTokens.TertiaryContainer).rectTransform;
            MaterialLayout.SetLayout(rd, height: 26f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(rd, spacing: 6f, padding: new RectOffset(10, 12, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(rd, "check_circle", 14f, MaterialTokens.StageSage);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(rd, "Ready", 12f, MaterialTokens.StageSage, FontWeight.Bold, allowOverflow: true), height: 16f);

            MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(card, name, 24f, MaterialTokens.OnSurface, FontWeight.Heavy), height: 30f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(card, sub, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium), height: 18f, flexW: 1f, flexH: 0f);

            var foot = MaterialLayout.CreateChild(card, "Foot");
            MaterialLayout.SetLayout(foot, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(foot, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(foot, $"Seat {seatNumber} · {meta}", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium), height: 16f, flexW: 1f, flexH: 0f);
            var optPill = MaterialLayout.CreateSdfPill(foot, "StartOpt", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(optPill, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(optPill, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(optPill, "Options", 11.5f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true), height: 16f);

            MaterialLayout.MakeInteractive(card, onClick);
        }

        private void MountOpenDashedSeat(RectTransform parent, int seatNumber, Action onClick)
        {
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                $"OpenSeat_{seatNumber}",
                new Color(22f / 255f, 20f / 255f, 18f / 255f, 0.72f),
                radius: 28f,
                borderColor: MaterialTokens.EmptySeatDashedBorder,
                borderThickness: 1.5f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(card, width: 260f, height: 204f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 10f, padding: new RectOffset(22, 22, 26, 24), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

            var plusRow = MaterialLayout.CreateChild(card, "PlusRow");
            MaterialLayout.SetLayout(plusRow, height: 46f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(plusRow, align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);
            var plusBg = MaterialLayout.CreateSdfPill(plusRow, "Plus", MaterialTokens.PrimaryContainer).rectTransform;
            MaterialLayout.SetLayout(plusBg, width: 46f, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusBg, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(plusBg, "add", 22f, MaterialTokens.Primary);

            MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(card, "Press Start to Join", 20f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center), height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(card, $"Seat {seatNumber} Open · Click to seat a profile", 12.5f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.Center, wrap: true), height: 38f, flexW: 1f, flexH: 0f);

            MaterialLayout.MakeInteractive(card, onClick);
        }

        // =========================================================================
        // V3-14B · ACTIVE PLAYER SEAT DRAWERS (LIVE 4P COUCH CO-OP)
        // =========================================================================

        private void BuildLiveSeatDrawers()
        {
            string dot = MaterialTokens.MidDot();
            var seated = PlayerContainer.Players.Where(p => !p.Profile.IsBot).Take(4).ToList();
            var band = CouchSessionService.GetActiveBand();

            _topLeftSubTxt.text = $"Active Band Seat Drawers {dot} Adjust All 4 Bandmates Simultaneously";
            _topRightStatusTxt.text = $"{seated.Count} of 4 Bandmates Seated {dot} {band?.BandName ?? "Couch Band"}";

            for (int i = 0; i < seated.Count; i++)
            {
                var player = seated[i];
                var prof = player.Profile;
                var rigStatus = InstrumentRigService.BuildRigStatus(prof);
                var acc = AccountContainer.GetActiveAccount(prof.Id);
                bool isMic = prof.GameMode is GameMode.Vocals or GameMode.PartyVocals;
                bool isRg = prof.GameMode == GameMode.ProGuitar;
                var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                var boundMic = isMic ? devInfo?.Microphones.FirstOrDefault() : null;
                var boundCtrl = !isMic && !isRg ? devInfo?.Controllers.FirstOrDefault() : null;

                var settings = SettingsManager.Settings;
                string rgInputRaw = settings?.RealGuitarInput?.Value ?? RealGuitarInputs.AUTO;
                string rgResolvedName = string.Empty;
                bool rgConnected = isRg && InstrumentRigService.IsRealGuitarInputConnected(rgInputRaw, out rgResolvedName);
                bool rgMonitor = settings?.RealGuitarHearGuitar?.Value ?? false;
                string rgTone = settings?.RealGuitarMonitorTone?.Value.ToString() ?? "CleanAmp";

                string hwTitle;
                string hwStatus;
                string hwSub;
                if (isMic)
                {
                    hwTitle = boundMic != null ? boundMic.DisplayName : "No Mic Bound - Click to Pick";
                    hwStatus = boundMic != null ? "Connected" : "Unplugged";
                    hwSub = boundMic != null ? "Click card or Orange to cycle mic" : "Click to assign a connected microphone";
                }
                else if (isRg)
                {
                    hwTitle = rgResolvedName;
                    hwStatus = !rgConnected ? "Unplugged" : (rgMonitor ? rgTone : "Ready");
                    hwSub = rgConnected ? "Click card to cycle monitor tone" : "Plug in Real Tone Cable or pick ASIO/WASAPI input";
                }
                else
                {
                    hwTitle = boundCtrl != null ? boundCtrl.displayName : rigStatus.DeviceDisplayName;
                    hwStatus = boundCtrl != null ? "Connected" : "Unplugged";
                    hwSub = boundCtrl != null ? "Click card to switch controller" : "Reconnect USB or click to assign controller";
                }

                string extraLabel = string.Empty;
                string extraValue = string.Empty;
                if (isMic && acc != null)
                {
                    var (minMidi, maxMidi) = AccountContainer.GetVocalRange(acc.Id);
                    extraLabel = "Vocal Range";
                    extraValue = $"{MidiToNoteName(minMidi)}-{MidiToNoteName(maxMidi)}";
                }

                var data = new SeatCardViewModel
                {
                    Name = rigStatus.IsExplicitGuest ? "Guest" : (acc?.DisplayName ?? prof.Name),
                    RoleSub = $"{rigStatus.RigName} · {prof.CurrentInstrument}",
                    SeatBadge = i == 0 ? $"Seat {i + 1} · Host" : $"Seat {i + 1}",
                    HwKicker = isMic ? "1-CLICK MIC PICKER" : isRg ? "REAL GUITAR INPUT" : "ASSIGNED CONTROLLER",
                    HwStatus = hwStatus,
                    HwTitle = hwTitle,
                    HwSub = hwSub,
                    Instrument = prof.CurrentInstrument.ToString(),
                    Difficulty = prof.CurrentDifficulty.ToString(),
                    ExtraLabel = extraLabel,
                    ExtraValue = extraValue,
                    NoteSpeed = prof.NoteSpeed,
                    SpeedLabel = isMic ? "Track Scroll" : "Note Speed",
                    ToggleRowLabel = isMic ? "Static Lyrics · Bot" : "Lefty Flip · Bot",
                    ToggleRowVal = $"{(prof.LeftyFlip ? "On" : "Off")} · {(prof.IsBot ? "On" : "Off")}",
                    HighwayCamera = isMic ? string.Empty : (CustomContentManager.HighwayPresets.GetPresetById(prof.HighwayPreset)?.Name.Replace("[Shop] ", string.Empty) ?? "Default"),
                    WalletLine = rigStatus.IsExplicitGuest ? "Guest (Swap)" : (acc != null ? $"{acc.DisplayName} · ${acc.CurrencyBalance:N0} (Swap)" : "Assign Player (Swap)"),
                    IsMicCard = isMic,
                    IsRealGuitarCard = isRg,
                    HasBoundMic = boundMic != null,
                    IsFocused = i == 0,
                    MicDevice = boundMic as BassMicDevice,
                };

                var capturedProf = prof;
                var capturedPlayer = player;
                Action onHwClick = isMic
                    ? () => CycleSeatMicrophone(capturedPlayer)
                    : isRg
                        ? CycleRealGuitarMonitorTone
                        : () => OpenSeatControllerPicker(capturedPlayer);

                MountActiveSeatDrawerCard(
                    _dockRowHost,
                    seatIndex: i + 1,
                    d: data,
                    onCycleInst: () => CycleSeatInstrument(capturedPlayer),
                    onCycleDiff: () => CycleSeatDifficulty(capturedProf),
                    onHwClick: onHwClick,
                    onSpeedChanged: v =>
                    {
                        capturedProf.NoteSpeed = Mathf.Clamp(Mathf.Round(v * 4f) * 0.25f, 1f, 15f);
                        AccountContainer.CaptureRigFeelToActivePlayer(capturedProf);
                        PlayerContainer.SaveProfiles();
                    },
                    onToggleLefty: () =>
                    {
                        capturedProf.LeftyFlip = !capturedProf.LeftyFlip;
                        AccountContainer.CaptureRigFeelToActivePlayer(capturedProf);
                        PlayerContainer.SaveProfiles();
                        RefreshScreen();
                    },
                    onSwapPlayer: () => AccountDialogs.ShowSwapPlayerForRigDialog(capturedProf, RefreshScreen),
                    onEditProfile: () => OpenProfileEditorForSeat(capturedProf),
                    onDropOut: () =>
                    {
                        PlayerContainer.DisposePlayer(capturedPlayer);
                        RefreshScreen();
                    });
            }

            for (int i = seated.Count; i < 4; i++)
            {
                int targetSeat = i;
                MountOpenDashedSeat(_dockRowHost, i + 1, () =>
                {
                    _activeJoinSeatIdx = targetSeat;
                    _mode = DockMode.Join;
                    RefreshScreen();
                });
            }

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Cycle / Select", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Close Stage Dock", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "1-Click Mic / Input Switch", () =>
                    {
                        var vox = PlayerContainer.Players.FirstOrDefault(p => p.Profile.GameMode is GameMode.Vocals or GameMode.PartyVocals);
                        if (vox != null) CycleSeatMicrophone(vox);
                    }, FretPromptKind.Orange),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Edit Full Profile", () => OpenProfileEditorForSeat(PlayerContainer.Players.FirstOrDefault()?.Profile), FretPromptKind.Blue),
                },
                RightCaption = "Every Seat Change Auto-Saves to Your Profile Immediately",
            });
        }

        private void MountActiveSeatDrawerCard(
            RectTransform parent,
            int seatIndex,
            SeatCardViewModel d,
            Action onCycleInst,
            Action onCycleDiff,
            Action onHwClick,
            Action<float> onSpeedChanged,
            Action onToggleLefty,
            Action onSwapPlayer,
            Action onEditProfile,
            Action onDropOut)
        {
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                $"SeatDrawer_{seatIndex}",
                new Color(26f / 255f, 24f / 255f, 22f / 255f, 0.96f),
                radius: 34f,
                borderColor: d.IsFocused ? MaterialTokens.PrimarySubtleRing : MaterialTokens.OutlineVariant,
                borderThickness: d.IsFocused ? 1.5f : 1f,
                shadowSoftness: 28f,
                shadowOffsetY: -10f,
                shadowAlpha: 0.56f).rectTransform;
            MaterialLayout.SetLayout(card, width: 200f, height: 678f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 11f, padding: new RectOffset(20, 20, 22, 18), expandWidth: true, expandHeight: false);

            var head = MaterialLayout.CreateChild(card, "Head");
            MaterialLayout.SetLayout(head, height: 50f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(head, spacing: 12f, align: TextAnchor.MiddleLeft);

            var av = MaterialLayout.CreateSdfSurface(head, "Av", d.IsFocused ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHigh, radius: 14f).rectTransform;
            MaterialLayout.SetLayout(av, width: 46f, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
            var avTxt = MaterialLayout.CreateDisplayText(av, MaterialTokens.BuildMonogram(d.Name), 18f, d.IsFocused ? MaterialTokens.OnPrimary : MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(avTxt, flexW: 1f, flexH: 1f);

            var hCol = MaterialLayout.CreateChild(head, "HCol");
            MaterialLayout.SetLayout(hCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(hCol, spacing: 1f, expandWidth: true, expandHeight: false);
            MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(hCol, d.Name, 22f, MaterialTokens.OnSurface, FontWeight.Heavy), height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(hCol, d.RoleSub, 12.2f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium), height: 17f, flexW: 1f, flexH: 0f);

            var seatPill = MaterialLayout.CreateSdfPill(head, "SeatTag", d.IsFocused ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(seatPill, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(seatPill, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(seatPill, d.SeatBadge, 11.2f, d.IsFocused ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true), height: 16f);

            // Real Instrument-Aware Hardware Card (clickable for ALL instrument types!)
            Color hwBg = d.IsMicCard
                ? MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.14f)
                : d.IsRealGuitarCard
                    ? MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.12f)
                    : MaterialTokens.SurfaceContainer;
            bool showRealMicMeter = d.IsMicCard && d.HasBoundMic && d.MicDevice != null;
            var hwCard = MaterialLayout.CreateSdfSurface(card, "HwCard", hwBg, radius: 18f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(hwCard, height: showRealMicMeter ? 98f : 78f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(hwCard, spacing: 4f, padding: new RectOffset(14, 14, 12, 10), expandWidth: true, expandHeight: false);

            var hkRow = MaterialLayout.CreateChild(hwCard, "HkRow");
            MaterialLayout.SetLayout(hkRow, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(hkRow, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(hkRow, d.HwKicker, 11f, d.IsMicCard ? MaterialTokens.StageSage : MaterialTokens.Primary, FontWeight.Bold, uppercase: true), height: 16f, flexW: 1f, flexH: 0f);
            var statusTxt = MaterialLayout.CreateText(hkRow, d.HwStatus, 11.5f, d.IsMicCard ? MaterialTokens.StageSage : MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(statusTxt, height: 16f);

            MaterialLayout.SetLayout(MaterialLayout.CreateText(hwCard, d.HwTitle, 14.5f, MaterialTokens.OnSurface, FontWeight.Bold), height: 20f, flexW: 1f, flexH: 0f);

            if (showRealMicMeter && d.MicDevice != null)
            {
                var track = MaterialLayout.CreateSdfPill(hwCard, "MicMeterTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
                MaterialLayout.SetLayout(track, height: 6f, flexW: 1f, flexH: 0f);
                var fill = MaterialLayout.CreateSdfPill(track, "MicMeterFill", MaterialTokens.StageSage).rectTransform;
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(0f, 1f);
                fill.offsetMin = Vector2.zero;
                fill.offsetMax = Vector2.zero;
                _liveMicMeters.Add(new LiveMicMeterEntry
                {
                    Mic = d.MicDevice,
                    FillRt = fill,
                    StatusTxt = statusTxt,
                });
            }

            MaterialLayout.SetLayout(MaterialLayout.CreateText(hwCard, d.HwSub, 11.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium), height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.MakeInteractive(hwCard, onHwClick);

            AddSeatOptionRow(card, "Instrument", d.Instrument, invertedFocus: d.IsFocused, onClick: onCycleInst);
            AddSeatOptionRow(card, "Difficulty", d.Difficulty, invertedFocus: false, onClick: onCycleDiff);
            if (!string.IsNullOrEmpty(d.ExtraLabel))
            {
                AddSeatOptionRow(card, d.ExtraLabel, d.ExtraValue, invertedFocus: false, valueColor: MaterialTokens.Primary, onClick: onEditProfile);
            }

            // Real YARG Highway Note Speed (1..15 plain scale, NO "x" suffix!)
            var spBox = MaterialLayout.CreateSdfSurface(card, "SpeedBox", MaterialTokens.SurfaceContainer, radius: 18f).rectTransform;
            MaterialLayout.SetLayout(spBox, height: 76f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(spBox, spacing: 8f, padding: new RectOffset(14, 14, 11, 10), expandWidth: true, expandHeight: false);
            var spHead = MaterialLayout.CreateChild(spBox, "SpHead");
            MaterialLayout.SetLayout(spHead, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(spHead, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(spHead, d.SpeedLabel, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold), height: 18f, flexW: 1f, flexH: 0f);
            var spValTxt = MaterialLayout.CreateText(spHead, $"{d.NoteSpeed:0.##}", 12.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(spValTxt, height: 18f);
            MaterialLayout.CreateSdfSlider(spBox, "SeatSpeed", 1f, 15f, Mathf.Clamp(d.NoteSpeed, 1f, 15f), v =>
            {
                float snapped = Mathf.Clamp(Mathf.Round(v * 4f) * 0.25f, 1f, 15f);
                spValTxt.text = $"{snapped:0.##}";
                onSpeedChanged(snapped);
            }, trackHeight: 8f, thumbHeight: 20f);

            AddSeatOptionRow(card, d.ToggleRowLabel, d.ToggleRowVal, invertedFocus: false, onClick: onToggleLefty);
            if (!string.IsNullOrEmpty(d.HighwayCamera))
            {
                AddSeatOptionRow(card, "Highway", d.HighwayCamera, invertedFocus: false, onClick: onEditProfile);
            }
            AddSeatOptionRow(card, "Player (1-Click Swap)", d.WalletLine, invertedFocus: false, valueColor: MaterialTokens.Primary, onClick: onSwapPlayer);

            MaterialLayout.CreateSpacer(card, flexH: true);

            var edBtn = MaterialLayout.CreateSdfPill(card, "EditProfJumpBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(edBtn, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(edBtn, spacing: 8f, padding: new RectOffset(14, 10, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(edBtn, "tune", 17f, MaterialTokens.OnSurface);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(edBtn, "Edit Profile & Bindings", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold), height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.CreateFretPromptBadge(edBtn, FretPromptKind.Blue, 20f);
            MaterialLayout.MakeInteractive(edBtn, onEditProfile);

            var dropBtn = MaterialLayout.CreateSdfPill(card, "DropOutBtn", MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.16f), raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(dropBtn, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(dropBtn, spacing: 8f, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(dropBtn, "person_remove", 17f, MaterialTokens.ErrorWarmCrimson);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(dropBtn, $"Drop Out Seat {seatIndex}", 13.5f, MaterialTokens.ErrorWarmCrimson, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true), height: 18f);
            MaterialLayout.MakeInteractive(dropBtn, onDropOut);
        }

        private static void AddSeatOptionRow(
            RectTransform parent,
            string label,
            string val,
            bool invertedFocus,
            Color? valueColor = null,
            Action? onClick = null)
        {
            var row = MaterialLayout.CreateSdfPill(
                parent,
                $"Opt_{label}",
                invertedFocus ? MaterialTokens.FocusSurface : MaterialTokens.SurfaceContainer,
                raycastTarget: onClick != null).rectTransform;
            MaterialLayout.SetLayout(row, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 8f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

            MaterialLayout.SetLayout(
                MaterialLayout.CreateText(row, label, 13f, invertedFocus ? MaterialTokens.OnFocusSubtext : MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true),
                height: 18f);
            MaterialLayout.SetLayout(
                MaterialLayout.CreateText(row, val, 13f, invertedFocus ? MaterialTokens.OnFocusSurface : (valueColor ?? MaterialTokens.OnSurface), FontWeight.Bold, TextAlignmentOptions.MidlineRight),
                height: 18f, flexW: 1f, flexH: 0f);

            if (onClick != null) MaterialLayout.MakeInteractive(row, onClick);
        }

        // =========================================================================
        // LIVE ACTIONS
        // =========================================================================

        private void JoinWithProfile(YargProfile prof)
        {
            InstrumentRigService.SeatRig(prof);
            ToastManager.ToastSuccess($"Joined Stage · {prof.Name}");
            _mode = DockMode.SeatDrawers;
            RefreshScreen();
        }

        private void QuickCreateAndJoinProfile()
        {
            var prof = InstrumentRigService.CreateAndLinkRig(
                PlayerContainer.GetUniqueProfileName("5-Fret Rig"),
                GameMode.FiveFretGuitar,
                accountId: null,
                seatImmediately: true);
            ToastManager.ToastSuccess($"Created & Seated · {prof.Name}");
            _mode = DockMode.SeatDrawers;
            RefreshScreen();
        }

        private void CycleSeatInstrument(YargPlayer player)
        {
            var prof = player.Profile;
            int idx = Array.FindIndex(QuickInstrumentOrder, o => o.Mode == prof.GameMode && o.Inst == prof.CurrentInstrument);
            var next = QuickInstrumentOrder[(idx + 1) % QuickInstrumentOrder.Length];
            prof.GameMode = next.Mode;
            prof.CurrentInstrument = next.Inst;
            PlayerContainer.SaveProfiles();
            player.DeviceInfo?.RefreshGameMode();
            RefreshScreen();
        }

        private void CycleSeatDifficulty(YargProfile prof)
        {
            int idx = Array.IndexOf(QuickDifficulties, prof.CurrentDifficulty);
            prof.CurrentDifficulty = QuickDifficulties[(idx + 1) % QuickDifficulties.Length];
            prof.DifficultyFallback = prof.CurrentDifficulty;
            AccountContainer.CaptureRigFeelToActivePlayer(prof);
            PlayerContainer.SaveProfiles();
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
            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            var detected = InputSystem.devices
                .Where(d => d != null && d is not Mouse && !IgnoredDevices.IsIgnored(d))
                .ToList();
            if (detected.Count == 0)
            {
                ToastManager.ToastWarning("No controllers detected");
                return;
            }

            var devInfo = player.DeviceInfo;
            var dialog = DialogManager.Instance.ShowList($"Bind Controller - {player.Profile.Name}");
            foreach (var dev in detected)
            {
                var captured = dev;
                bool isBound = devInfo != null && devInfo.ContainsController(captured);
                dialog.AddListButton($"{captured.displayName}{(isBound ? " [Bound]" : string.Empty)}", () =>
                {
                    DialogManager.Instance?.ClearDialog();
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
                });
            }
        }

        private void CycleSeatMicrophone(YargPlayer player)
        {
            var connected = MicrophoneWatcher.Connected
                .OrderBy(info => MicrophoneClaim.IsBluetoothHandsFreeDevice(info.DisplayName) ? 1 : 0)
                .ThenBy(info => info.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (connected.Count == 0)
            {
                ToastManager.ToastWarning("No microphones detected");
                return;
            }
            var cur = player.DeviceInfo?.Microphones.FirstOrDefault()?.DisplayName;
            int idx = connected.FindIndex(m => string.Equals(m.DisplayName, cur, StringComparison.OrdinalIgnoreCase));
            var next = connected[(idx + 1) % connected.Count];
            BindMicAsync(player, next).Forget();
        }

        private async UniTaskVoid BindMicAsync(YargPlayer player, InputDeviceInfo mic)
        {
            bool unique = MicrophoneWatcher.Connected.Count(other => other.Id == mic.Id) == 1;
            var res = await MicrophoneClaim.TryClaimAsync(player, mic, matchSavedBinding: unique);
            if (res is MicrophoneClaimResult.Claimed or MicrophoneClaimResult.AlreadyHeld)
            {
                BindingsContainer.SaveBindings();
                ToastManager.ToastSuccess($"Switched Mic -> {mic.DisplayName}");
            }
            else
            {
                ToastManager.ToastWarning($"Could not bind '{mic.DisplayName}' ({res})");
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
            if (_mode == DockMode.Join && _availableProfiles.Count > 0)
            {
                _joinProfileFocusIdx = ((_joinProfileFocusIdx + delta) % _availableProfiles.Count + _availableProfiles.Count) % _availableProfiles.Count;
                RefreshScreen();
                if (_joinListScroll != null && _joinProfileFocusIdx >= 0 && _joinProfileFocusIdx < _joinProfileRowRts.Count)
                {
                    MaterialLayout.ScrollIntoView(_joinListScroll, _joinProfileRowRts[_joinProfileFocusIdx]);
                }
            }
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            if (_mode == DockMode.Join && _joinListScroll != null)
            {
                MaterialLayout.StepScrollRect(_joinListScroll, direction);
                return true;
            }
            return false;
        }

        protected override void OnFretGreen()
        {
            if (_mode == DockMode.Join && _availableProfiles.Count > 0)
            {
                JoinWithProfile(_availableProfiles[Mathf.Clamp(_joinProfileFocusIdx, 0, _availableProfiles.Count - 1)]);
            }
        }

        protected override void OnFretRed()
        {
            RequestClose?.Invoke();
        }

        protected override void OnFretYellow()
        {
            if (_mode == DockMode.Join)
            {
                QuickCreateAndJoinProfile();
            }
        }

        protected override void OnFretBlue()
        {
            if (_mode == DockMode.SeatDrawers)
            {
                var firstActive = PlayerContainer.Players.FirstOrDefault(p => p?.Profile != null && !p.Profile.IsBot);
                OpenProfileEditorForSeat(firstActive?.Profile);
            }
        }

        private static string MidiToNoteName(int midi)
        {
            string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
            int note = ((midi % 12) + 12) % 12;
            int octave = midi / 12 - 1;
            return $"{names[note]}{octave}";
        }
    }
}
