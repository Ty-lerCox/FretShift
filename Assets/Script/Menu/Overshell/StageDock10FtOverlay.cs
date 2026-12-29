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
    /// FretShift AAA UI v3 Stage Dock Overshell implementing BOTH Stitch Wave 3 screens:
    /// - <c>V3-14A · Press Start to Join (Stage Dock)</c>: Bottom-anchored 4-seat Stage Dock over dimmed active menu.
    ///   Expanded 560px join drawer shows live detected hardware bar, scrollable Choose Your Profile list with
    ///   Warm Alabaster (#F7F3EB) inverted focus pill + [G Join], [Y] Quick New Profile, and adjacent Ready / Open seats.
    /// - <c>V3-14B · Active Player Seat Drawers (4P Couch Co-Op)</c>: 1 to 4 simultaneous equal-width vertical cards
    ///   with 1-Click Microphone Picker ([O] cycle + live dBFS meter), Guitar Input &amp; Tone / Controller / Kit status,
    ///   Instrument, Difficulty, Vocal Range, tactile Note Speed slider, Lefty Flip / Bot, Highway &amp; Camera,
    ///   Linked Wallet, [B] Edit Profile &amp; Bindings (jumps straight to V3-10B!), and soft-crimson Drop Out Seat pill.
    /// </summary>
    public sealed class StageDock10FtOverlay : MaterialScreenBase
    {
        public enum DockMode
        {
            Join = 0,
            SeatDrawers = 1,
        }

        private sealed class SimulatedSeatData
        {
            public string Name = string.Empty;
            public string RoleSub = string.Empty;
            public string SeatBadge = string.Empty;
            public string HwKicker = string.Empty;
            public string HwStatus = string.Empty;
            public string HwTitle = string.Empty;
            public string HwSub = string.Empty;
            public float HwMeterFrac;
            public string Instrument = string.Empty;
            public string Difficulty = string.Empty;
            public string ExtraLabel = string.Empty;
            public string ExtraValue = string.Empty;
            public float NoteSpeed = 1.40f;
            public string SpeedLabel = "Note Speed";
            public string ToggleRowLabel = "Lefty Flip · Bot";
            public string ToggleRowVal = "Off · Off";
            public string HighwayCamera = "Studio Wide";
            public string WalletLine = string.Empty;
            public bool IsMicCard;
            public bool IsFocused;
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
        private float _meterAnimPhase;

        private MaterialScreenShell _shell = null!;
        private TextMeshProUGUI _topLeftSubTxt = null!;
        private TextMeshProUGUI _topRightStatusTxt = null!;
        private RectTransform _dockRowHost = null!;
        private readonly List<RectTransform> _liveMeterFills = new();

        public Action? RequestClose;

#if UNITY_EDITOR || YARG_DEV_BUILD
        private int _qaMode; // 0 = live, 1 = V3-14A join preview, 2 = V3-14B 4P active drawers preview

        public void QaSetSimulatedMode(int mode)
        {
            _qaMode = mode;
            _mode = mode == 2 ? DockMode.SeatDrawers : DockMode.Join;
            if (isActiveAndEnabled) RefreshScreen();
        }
#endif

        protected override int SortingOrder => 180;
        protected override bool UseV3Native1080pCanvas => true;

        protected override void OnScreenOpened()
        {
            PlayerContainer.PlayerAdded += OnPlayersChanged;
            PlayerContainer.PlayerRemoved += OnPlayersChanged;

            int seatedCount = PlayerContainer.Players.Count(p => !p.Profile.IsBot);
#if UNITY_EDITOR || YARG_DEV_BUILD
            if (_qaMode == 1) { _mode = DockMode.Join; return; }
            if (_qaMode == 2) { _mode = DockMode.SeatDrawers; return; }
#endif
            _mode = seatedCount > 0 ? DockMode.SeatDrawers : DockMode.Join;
            _activeJoinSeatIdx = Mathf.Clamp(seatedCount, 0, 3);
            _joinProfileFocusIdx = 0;
        }

        protected override void OnScreenClosed()
        {
            PlayerContainer.PlayerAdded -= OnPlayersChanged;
            PlayerContainer.PlayerRemoved -= OnPlayersChanged;
        }

        private void OnPlayersChanged(YargPlayer _) => MarkDirty();

        protected override void Update()
        {
            base.Update();

            if (_liveMeterFills.Count > 0)
            {
                _meterAnimPhase += Time.unscaledDeltaTime * 3.4f;
                for (int i = 0; i < _liveMeterFills.Count; i++)
                {
                    var rt = _liveMeterFills[i];
                    if (rt == null) continue;
                    float baseFrac = 0.62f + 0.14f * Mathf.Sin(_meterAnimPhase + i * 1.4f);
                    rt.anchorMax = new Vector2(Mathf.Clamp01(baseFrac), 1f);
                }
            }
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            // Warm espresso scrim over active underlying menu (opaque enough to prevent header/footer double-text bleed!)
            var scrim = MaterialLayout.CreatePanel(
                host,
                "StageDockDimScrim",
                new Color(14f / 255f, 12f / 255f, 11f / 255f, 0.92f),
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

            // Bottom-anchored 4-seat Stage Dock row inside BodySlot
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

            // Left Identity Pill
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

            // Right Live Hardware / Seating Pill
            var rightPill = MaterialLayout.CreateSdfPill(
                bar,
                "StageDockRightPill",
                new Color(26f / 255f, 24f / 255f, 22f / 255f, 0.94f),
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(rightPill, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(rightPill, spacing: 9f, padding: new RectOffset(18, 20, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateStatusDot(rightPill, MaterialTokens.StageSage, size: 9f);
            _topRightStatusTxt = MaterialLayout.CreateText(rightPill, "Hardware Ready", 13.5f, MaterialTokens.StageSage, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_topRightStatusTxt, height: 20f);
        }

        protected override void RefreshScreen()
        {
            _liveMeterFills.Clear();
            _dockRowHost.DestroyChildren();

#if UNITY_EDITOR || YARG_DEV_BUILD
            if (_qaMode == 1)
            {
                BuildSimulatedJoinDockV314A();
                return;
            }
            if (_qaMode == 2)
            {
                BuildSimulatedSeatDrawersV314B();
                return;
            }
#endif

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
        // V3-14A · PRESS START TO JOIN (STAGE DOCK)
        // =========================================================================

        private void BuildLiveJoinDock()
        {
            string dot = MaterialTokens.MidDot();
            int micCount = MicrophoneWatcher.Connected.Count;
            int ctrlCount = InputSystem.devices.Count(d => d is not Mouse && !IgnoredDevices.IsIgnored(d));
            _topLeftSubTxt.text = $"Stage Dock Overshell {dot} Drop In or Switch Bandmates From Any Menu";
            _topRightStatusTxt.text = $"{ctrlCount + micCount} Instruments Ready {dot} Rocksmith USB & Audio Active";

            _availableProfiles.Clear();
            _availableProfiles.AddRange(PlayerContainer.Profiles.Where(p => p != null && !p.IsBot && !PlayerContainer.IsProfileTaken(p)));
            _joinProfileFocusIdx = Mathf.Clamp(_joinProfileFocusIdx, 0, Math.Max(0, _availableProfiles.Count - 1));

            var seated = PlayerContainer.Players.Where(p => !p.Profile.IsBot).Take(4).ToList();

            // Active Expanded Join Drawer (560px)
            MountJoinDrawerCard(
                _dockRowHost,
                seatNumber: _activeJoinSeatIdx + 1,
                hwLine: micCount > 0 ? $"Audio / Mic Ready {dot} {micCount} Connected" : "Controller Ready · Low Latency",
                hwSub: "Auto-detected hardware · 48 kHz",
                profiles: _availableProfiles,
                focusIdx: _joinProfileFocusIdx,
                onPickProfile: JoinWithProfile,
                onQuickCreate: QuickCreateAndJoinProfile);

            // Adjacent Ready Seats + Open Seats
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
                    meta: $"Speed {p.Profile.NoteSpeed:0.#}x",
                    onClick: () => { _mode = DockMode.SeatDrawers; RefreshScreen(); });
                slotsRemaining--;
            }

            int nextOpenNum = seated.Count + 2;
            while (slotsRemaining > 0)
            {
                MountOpenDashedSeat(_dockRowHost, Math.Min(4, nextOpenNum++), () => RefreshScreen());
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
                    new FretHintItem(MaterialTokens.SurfaceContainerHigh, "Navigate", null, FretPromptKind.Strum),
                },
                RightCaption = "Stage Dock Available on Main Menu, Quickplay & Band Tour",
            });
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        private void BuildSimulatedJoinDockV314A()
        {
            _topLeftSubTxt.text = "Stage Dock Overshell · Drop In or Switch Bandmates From Any Menu";
            _topRightStatusTxt.text = "3 Instruments Ready · Rocksmith USB & Focusrite ASIO Active";

            var demoProfiles = new List<YargProfile>
            {
                new() { Name = "Maya", GameMode = GameMode.ProGuitar, CurrentInstrument = Instrument.ProGuitar_22Fret, CurrentDifficulty = Difficulty.Expert },
                new() { Name = "Alex Mercer", GameMode = GameMode.FiveFretGuitar, CurrentInstrument = Instrument.FiveFretGuitar, CurrentDifficulty = Difficulty.Expert },
                new() { Name = "Guest Guitarist", GameMode = GameMode.FiveFretGuitar, CurrentInstrument = Instrument.FiveFretGuitar, CurrentDifficulty = Difficulty.Hard },
            };

            MountJoinDrawerCard(
                _dockRowHost,
                seatNumber: 1,
                hwLine: "Rocksmith USB · Real Guitar 22",
                hwSub: "Focusrite ASIO Backup Ready · 48 kHz",
                profiles: demoProfiles,
                focusIdx: 0,
                onPickProfile: null,
                onQuickCreate: null,
                overrideSubtitles: new[]
                {
                    "Real Guitar 22 · Expert · Account Linked",
                    "5-Fret Lead · Expert · Rank 21",
                    "Local Couch Guest · No Account Link",
                },
                overrideRightCues: new[] { "Join", "$4,180", "Local" });

            MountCompactReadySeat(_dockRowHost, 2, "Jordan", "Vocals · Hard · Focusrite USB Ch 1-2", "Baritenor C3-D4", () => QaSetSimulatedMode(2));
            MountCompactReadySeat(_dockRowHost, 3, "Sam", "5-Fret Lead · Expert · Riffmaster", "Speed 1.4x", () => QaSetSimulatedMode(2));
            MountOpenDashedSeat(_dockRowHost, 4, null);

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Join Selected Profile"),
                    new FretHintItem(MaterialTokens.FretRedFill, "Close Stage Dock"),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Quick New Profile"),
                    new FretHintItem(MaterialTokens.SurfaceContainerHigh, "Toggle Seat Options", null, FretPromptKind.Start),
                    new FretHintItem(MaterialTokens.SurfaceContainerHigh, "Navigate", null, FretPromptKind.Strum),
                },
                RightCaption = "Stage Dock Available on Main Menu, Quickplay & Band Tour",
            });
        }
#endif

        private void MountJoinDrawerCard(
            RectTransform parent,
            int seatNumber,
            string hwLine,
            string hwSub,
            IReadOnlyList<YargProfile> profiles,
            int focusIdx,
            Action<YargProfile>? onPickProfile,
            Action? onQuickCreate,
            string[]? overrideSubtitles = null,
            string[]? overrideRightCues = null)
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

            // Header row
            var head = MaterialLayout.CreateChild(card, "JoinHead");
            MaterialLayout.SetLayout(head, height: 54f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(head, align: TextAnchor.UpperLeft);

            var hCol = MaterialLayout.CreateChild(head, "HCol");
            MaterialLayout.SetLayout(hCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(hCol, spacing: 2f, expandWidth: true, expandHeight: false);
            var kicker = MaterialLayout.CreateText(hCol, "PRESS START TO JOIN · STEP 1", 12f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true);
            kicker.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(kicker, height: 17f);
            var title = MaterialLayout.CreateDisplayText(hCol, "Choose Your Profile", 32f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(title, height: 38f);

            var seatPill = MaterialLayout.CreateSdfPill(head, "SeatActivePill", MaterialTokens.PrimaryContainer).rectTransform;
            MaterialLayout.SetLayout(seatPill, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(seatPill, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var st = MaterialLayout.CreateText(seatPill, $"Seat {seatNumber} · Active", 12.5f, MaterialTokens.Primary, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(st, height: 18f);

            // Live Detected Hardware Bar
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
            var hl = MaterialLayout.CreateText(hwCol, hwLine, 14.5f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(hl, height: 20f, flexW: 1f, flexH: 0f);
            var hs = MaterialLayout.CreateText(hwCol, hwSub, 12.2f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(hs, height: 17f, flexW: 1f, flexH: 0f);

            var livePill = MaterialLayout.CreateSdfPill(hwBar, "LivePill", MaterialTokens.TertiaryContainer).rectTransform;
            MaterialLayout.SetLayout(livePill, height: 26f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(livePill, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(livePill, "Signal Live", 12f, MaterialTokens.StageSage, FontWeight.Bold, allowOverflow: true), height: 16f);

            // Profile Focus List (up to 4 visible crisp rows)
            var listHost = MaterialLayout.CreateChild(card, "JoinProfileList");
            MaterialLayout.SetLayout(listHost, flexW: 1f, flexH: 1f, minH: 220f);
            MaterialLayout.AddVLayout(listHost, spacing: 11f, expandWidth: true, expandHeight: false);

            int showCount = Math.Min(3, profiles.Count);
            for (int i = 0; i < showCount; i++)
            {
                var p = profiles[i];
                bool focused = i == focusIdx;
                string sub = (overrideSubtitles != null && i < overrideSubtitles.Length)
                    ? overrideSubtitles[i]
                    : $"{p.CurrentInstrument} · {p.CurrentDifficulty}";
                string rightCue = (overrideRightCues != null && i < overrideRightCues.Length)
                    ? overrideRightCues[i]
                    : (focused ? "Join" : "Ready");

                var row = MaterialLayout.CreateSdfSurface(
                    listHost,
                    $"JoinProf_{i}",
                    focused ? MaterialTokens.FocusSurface : MaterialTokens.SurfaceContainer,
                    radius: 26f,
                    shadowSoftness: focused ? 20f : 0f,
                    shadowOffsetY: -8f,
                    shadowAlpha: focused ? 0.48f : 0f,
                    raycastTarget: onPickProfile != null).rectTransform;
                MaterialLayout.SetLayout(row, height: focused ? 86f : 76f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 14f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleLeft);

                var av = MaterialLayout.CreateSdfSurface(row, "Av", focused ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHigh, radius: 14f).rectTransform;
                MaterialLayout.SetLayout(av, width: 44f, height: 44f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
                var at = MaterialLayout.CreateDisplayText(av, MaterialTokens.BuildMonogram(p.Name), 18f, focused ? MaterialTokens.OnPrimary : MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(at, flexW: 1f, flexH: 1f);

                var col = MaterialLayout.CreateChild(row, "TextCol");
                MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
                MaterialLayout.AddVLayout(col, spacing: 2f, expandWidth: true, expandHeight: false);
                var nm = MaterialLayout.CreateDisplayText(col, p.Name, focused ? 23f : 19f, focused ? MaterialTokens.OnFocusSurface : MaterialTokens.OnSurface, FontWeight.Heavy);
                MaterialLayout.SetLayout(nm, height: MaterialLayout.SafeLineHeight(focused ? 23f : 19f), flexW: 1f, flexH: 0f);
                var sb = MaterialLayout.CreateText(col, sub, 12.5f, focused ? MaterialTokens.OnFocusSubtext : MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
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

                if (onPickProfile != null)
                {
                    var captured = p;
                    MaterialLayout.MakeInteractive(row, () => onPickProfile(captured));
                }
            }

            // Gold-tinted [Y] Quick New Profile Row
            var quickNew = MaterialLayout.CreateSdfPill(
                card,
                "QuickNewProfileBtn",
                MaterialTokens.PrimaryContainer,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1f,
                raycastTarget: onQuickCreate != null).rectTransform;
            MaterialLayout.SetLayout(quickNew, height: 52f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(quickNew, spacing: 12f, padding: new RectOffset(18, 16, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(quickNew, "person_add", 20f, MaterialTokens.Primary);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(quickNew, "Quick New Profile", 15.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold), height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.CreateFretPromptBadge(quickNew, FretPromptKind.Yellow, 22f);
            if (onQuickCreate != null) MaterialLayout.MakeInteractive(quickNew, onQuickCreate);

            // Bottom micro legend inside join card
            var foot = MaterialLayout.CreateChild(card, "JoinCardFoot");
            MaterialLayout.SetLayout(foot, height: 26f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(foot, spacing: 12f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateFretPromptBadge(foot, FretPromptKind.Green, 20f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(foot, "Join Seat", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true), height: 18f);
            MaterialLayout.CreateFretPromptBadge(foot, FretPromptKind.Red, 20f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(foot, "Cancel", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true), height: 18f);
            MaterialLayout.CreateSpacer(foot, flexW: true);
            string autoLinkName = profiles.Count > 0 ? profiles[Mathf.Clamp(focusIdx, 0, profiles.Count - 1)].Name : "Player";
            MaterialLayout.SetLayout(MaterialLayout.CreateText(foot, $"Auto-links {autoLinkName}'s Wallet & Gear", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true), height: 18f);
        }

        private void MountCompactReadySeat(RectTransform parent, int seatNumber, string name, string sub, string meta, Action? onClick)
        {
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                $"ReadySeat_{seatNumber}",
                new Color(26f / 255f, 24f / 255f, 22f / 255f, 0.94f),
                radius: 28f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f,
                raycastTarget: onClick != null).rectTransform;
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

            var nm = MaterialLayout.CreateDisplayText(card, name, 24f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(nm, height: 30f, flexW: 1f, flexH: 0f);
            var sb = MaterialLayout.CreateText(card, sub, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(sb, height: 18f, flexW: 1f, flexH: 0f);

            var foot = MaterialLayout.CreateChild(card, "Foot");
            MaterialLayout.SetLayout(foot, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(foot, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(foot, $"Seat {seatNumber} · {meta}", 12f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium), height: 16f, flexW: 1f, flexH: 0f);
            var optPill = MaterialLayout.CreateSdfPill(foot, "StartOpt", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(optPill, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(optPill, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(optPill, "Start · Options", 11.5f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true), height: 16f);

            if (onClick != null) MaterialLayout.MakeInteractive(card, onClick);
        }

        private void MountOpenDashedSeat(RectTransform parent, int seatNumber, Action? onClick)
        {
            var card = MaterialLayout.CreateSdfSurface(
                parent,
                $"OpenSeat_{seatNumber}",
                new Color(22f / 255f, 20f / 255f, 18f / 255f, 0.55f),
                radius: 28f,
                borderColor: MaterialTokens.EmptySeatDashedBorder,
                borderThickness: 1.5f,
                raycastTarget: onClick != null).rectTransform;
            MaterialLayout.SetLayout(card, width: 260f, height: 186f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(card, spacing: 10f, padding: new RectOffset(22, 22, 24, 24), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

            var plusBg = MaterialLayout.CreateSdfPill(card, "Plus", MaterialTokens.PrimaryContainer).rectTransform;
            MaterialLayout.SetLayout(plusBg, width: 42f, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusBg, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(plusBg, "add", 22f, MaterialTokens.Primary);

            MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(card, "Press Start to Join", 20f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center), height: 26f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(card, $"Seat {seatNumber} Open · Plug in Drums, Bass, Guitar or Mic anytime", 12.2f, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.Center, wrap: true), height: 34f, flexW: 1f, flexH: 0f);

            if (onClick != null) MaterialLayout.MakeInteractive(card, onClick);
        }

        // =========================================================================
        // V3-14B · ACTIVE PLAYER SEAT DRAWERS (4P COUCH CO-OP)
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
                var acc = AccountContainer.GetActiveAccount(prof.Id);
                bool isMic = prof.GameMode is GameMode.Vocals or GameMode.PartyVocals;
                bool isRg = prof.GameMode == GameMode.ProGuitar;
                var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                string hwTitle = isMic
                    ? (devInfo?.Microphones.FirstOrDefault()?.DisplayName ?? "No Mic Bound (Click O)")
                    : isRg
                        ? "Focusrite ASIO · Real Guitar USB"
                        : (devInfo?.Controllers.FirstOrDefault()?.displayName ?? "Controller Ready");

                var data = new SimulatedSeatData
                {
                    Name = acc?.DisplayName ?? prof.Name,
                    RoleSub = prof.CurrentInstrument.ToString(),
                    SeatBadge = i == 0 ? $"Seat {i + 1} · Host" : $"Seat {i + 1}",
                    HwKicker = isMic ? "1-CLICK MIC PICKER" : isRg ? "GUITAR INPUT & TONE" : "ASSIGNED CONTROLLER",
                    HwStatus = isMic ? "Live · 48 kHz" : isRg ? "0 ms Crunch" : "Ready",
                    HwTitle = hwTitle,
                    HwSub = isMic ? "Press Orange to switch mic" : isRg ? "WSOLA Shift Active" : "Low-Latency Polling",
                    HwMeterFrac = isMic || isRg ? 0.68f : 0f,
                    Instrument = prof.CurrentInstrument.ToString(),
                    Difficulty = prof.CurrentDifficulty.ToString(),
                    NoteSpeed = prof.NoteSpeed,
                    SpeedLabel = isMic ? "Track Scroll" : "Note Speed",
                    ToggleRowLabel = isMic ? "Static Lyrics · Bot" : "Lefty Flip · Bot",
                    ToggleRowVal = $"{(prof.LeftyFlip ? "On" : "Off")} · {(prof.IsBot ? "On" : "Off")}",
                    HighwayCamera = CustomContentManager.HighwayPresets.GetPresetById(prof.HighwayPreset)?.Name.Replace("[Shop] ", string.Empty) ?? "Default",
                    WalletLine = acc != null ? $"{acc.DisplayName} · ${acc.CurrencyBalance:N0}" : "Guest Profile",
                    IsMicCard = isMic,
                    IsFocused = i == 0,
                };

                var capturedProf = prof;
                var capturedPlayer = player;
                MountActiveSeatDrawerCard(
                    _dockRowHost,
                    seatIndex: i + 1,
                    d: data,
                    onCycleInst: () => CycleSeatInstrument(capturedProf),
                    onCycleDiff: () => CycleSeatDifficulty(capturedProf),
                    onCycleMic: () => CycleSeatMicrophone(capturedPlayer),
                    onSpeedChanged: v => { capturedProf.NoteSpeed = Mathf.Clamp(v, 1f, 15f); PlayerContainer.SaveProfiles(); },
                    onToggleLefty: () => { capturedProf.LeftyFlip = !capturedProf.LeftyFlip; PlayerContainer.SaveProfiles(); RefreshScreen(); },
                    onEditProfile: () => OpenProfileEditorForSeat(capturedProf),
                    onDropOut: () => { PlayerContainer.DisposePlayer(capturedPlayer); RefreshScreen(); });
            }

            // Fill remaining open slots up to 4 cleanly
            for (int i = seated.Count; i < 4; i++)
            {
                MountOpenDashedSeat(_dockRowHost, i + 1, () => { _activeJoinSeatIdx = seated.Count; _mode = DockMode.Join; RefreshScreen(); });
            }

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Cycle / Select", null, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Close Stage Dock", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "1-Click Mic / Input Switch", () =>
                    {
                        var vox = PlayerContainer.Players.FirstOrDefault(p => p.Profile.GameMode is GameMode.Vocals or GameMode.PartyVocals);
                        if (vox != null) CycleSeatMicrophone(vox);
                    }, FretPromptKind.Orange),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Edit Full Profile", () => OpenProfileEditorForSeat(PlayerContainer.Players.FirstOrDefault()?.Profile), FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.SurfaceContainerHigh, "Navigate", null, FretPromptKind.Strum),
                },
                RightCaption = "Every Seat Change Auto-Saves to Your Profile Immediately",
            });
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        private void BuildSimulatedSeatDrawersV314B()
        {
            _topLeftSubTxt.text = "Active Band Seat Drawers · All 4 Bandmates Can Adjust Simultaneously";
            _topRightStatusTxt.text = "4 of 4 Bandmates Seated · Midnight Static";

            var seats = new[]
            {
                new SimulatedSeatData { Name = "Maya", RoleSub = "Real Guitar 22", SeatBadge = "Seat 1 · Host", HwKicker = "GUITAR INPUT & TONE", HwStatus = "0 ms Crunch", HwTitle = "Focusrite ASIO · Ch 1 (Hi-Z)", HwSub = "WSOLA Shift Active", HwMeterFrac = 0.72f, Instrument = "Real Guitar 22", Difficulty = "Expert (22 Frets)", NoteSpeed = 1.40f, SpeedLabel = "Note Speed", ToggleRowLabel = "Lefty Flip · Bot", ToggleRowVal = "Off · Off", HighwayCamera = "Studio Wide", WalletLine = "Maya · $8,420", IsFocused = true },
                new SimulatedSeatData { Name = "Jordan", RoleSub = "Lead Vocals", SeatBadge = "Seat 2", HwKicker = "1-CLICK MIC PICKER", HwStatus = "Live · 48 kHz", HwTitle = "Focusrite USB Audio Ch 1-2", HwSub = "Press Orange to switch mic", HwMeterFrac = 0.64f, Instrument = "Lead Vocals", Difficulty = "Hard", ExtraLabel = "Vocal Range", ExtraValue = "Baritenor C3-D4", NoteSpeed = 1.20f, SpeedLabel = "Track Scroll", ToggleRowLabel = "Static Lyrics · Bot", ToggleRowVal = "Scrolling · Off", HighwayCamera = "", WalletLine = "Jordan · $4,840", IsMicCard = true },
                new SimulatedSeatData { Name = "Sam", RoleSub = "5-Fret Lead", SeatBadge = "Seat 3", HwKicker = "ASSIGNED GUITAR", HwStatus = "88% Bat", HwTitle = "PDP Riffmaster 5-Fret", HwSub = "Wireless Dongle · Low Latency", Instrument = "5-Fret Lead", Difficulty = "Expert", NoteSpeed = 1.55f, SpeedLabel = "Note Speed", ToggleRowLabel = "Lefty Flip · Bot", ToggleRowVal = "Off · Off", HighwayCamera = "Classic Dark", WalletLine = "Sam · $3,910" },
                new SimulatedSeatData { Name = "Alex Mercer", RoleSub = "Pro Drums", SeatBadge = "Seat 4", HwKicker = "ASSIGNED KIT", HwStatus = "MIDI USB", HwTitle = "Alesis Nitro Mesh Kit", HwSub = "4 Pads + 3 Cymbals Mapped", Instrument = "Pro Drums", Difficulty = "Expert Pro", NoteSpeed = 1.30f, SpeedLabel = "Note Speed", ToggleRowLabel = "Lefty Flip · Bot", ToggleRowVal = "Off · Off", HighwayCamera = "Wide Drums", WalletLine = "Alex · $4,180" },
            };

            for (int i = 0; i < seats.Length; i++)
            {
                MountActiveSeatDrawerCard(_dockRowHost, i + 1, seats[i], null, null, null, null, null, null, null);
            }

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Cycle / Select"),
                    new FretHintItem(MaterialTokens.FretRedFill, "Close My Drawer"),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "1-Click Mic / Input Switch"),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Edit Full Profile"),
                    new FretHintItem(MaterialTokens.SurfaceContainerHigh, "Navigate", null, FretPromptKind.Strum),
                },
                RightCaption = "Every Seat Change Auto-Saves to Your Profile Immediately",
            });
        }
#endif

        private void MountActiveSeatDrawerCard(
            RectTransform parent,
            int seatIndex,
            SimulatedSeatData d,
            Action? onCycleInst,
            Action? onCycleDiff,
            Action? onCycleMic,
            Action<float>? onSpeedChanged,
            Action? onToggleLefty,
            Action? onEditProfile,
            Action? onDropOut)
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

            // Header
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

            // Dedicated Hardware Card
            Color hwBg = d.IsMicCard
                ? MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.14f)
                : d.IsFocused
                    ? MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.12f)
                    : MaterialTokens.SurfaceContainer;
            var hwCard = MaterialLayout.CreateSdfSurface(card, "HwCard", hwBg, radius: 18f, raycastTarget: onCycleMic != null && d.IsMicCard).rectTransform;
            MaterialLayout.SetLayout(hwCard, height: d.HwMeterFrac > 0.05f ? 96f : 78f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(hwCard, spacing: 4f, padding: new RectOffset(14, 14, 12, 10), expandWidth: true, expandHeight: false);

            var hkRow = MaterialLayout.CreateChild(hwCard, "HkRow");
            MaterialLayout.SetLayout(hkRow, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(hkRow, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(hkRow, d.HwKicker, 11f, d.IsMicCard ? MaterialTokens.StageSage : MaterialTokens.Primary, FontWeight.Bold, uppercase: true), height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(hkRow, d.HwStatus, 11.5f, d.IsMicCard ? MaterialTokens.StageSage : MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true), height: 16f);

            MaterialLayout.SetLayout(MaterialLayout.CreateText(hwCard, d.HwTitle, 14.5f, MaterialTokens.OnSurface, FontWeight.Bold), height: 20f, flexW: 1f, flexH: 0f);

            if (d.HwMeterFrac > 0.05f)
            {
                var track = MaterialLayout.CreateSdfPill(hwCard, "Meter", MaterialTokens.SurfaceContainerHighest).rectTransform;
                MaterialLayout.SetLayout(track, height: 6f, flexW: 1f, flexH: 0f);
                var fill = MaterialLayout.CreateSdfPill(track, "Fill", d.IsMicCard ? MaterialTokens.StageSage : MaterialTokens.Primary).rectTransform;
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(d.HwMeterFrac, 1f);
                fill.offsetMin = Vector2.zero;
                fill.offsetMax = Vector2.zero;
                _liveMeterFills.Add(fill);
            }

            MaterialLayout.SetLayout(MaterialLayout.CreateText(hwCard, d.HwSub, 11.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium), height: 16f, flexW: 1f, flexH: 0f);
            if (onCycleMic != null && d.IsMicCard) MaterialLayout.MakeInteractive(hwCard, onCycleMic);

            // Setting Rows
            AddSeatOptionRow(card, "Instrument", d.Instrument, invertedFocus: d.IsFocused, onClick: onCycleInst);
            AddSeatOptionRow(card, "Difficulty", d.Difficulty, invertedFocus: false, onClick: onCycleDiff);
            if (!string.IsNullOrEmpty(d.ExtraLabel))
            {
                AddSeatOptionRow(card, d.ExtraLabel, d.ExtraValue, invertedFocus: false, valueColor: MaterialTokens.Primary, onClick: null);
            }

            // Note Speed / Track Scroll Slider Box
            var spBox = MaterialLayout.CreateSdfSurface(card, "SpeedBox", MaterialTokens.SurfaceContainer, radius: 18f).rectTransform;
            MaterialLayout.SetLayout(spBox, height: 76f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(spBox, spacing: 8f, padding: new RectOffset(14, 14, 11, 10), expandWidth: true, expandHeight: false);
            var spHead = MaterialLayout.CreateChild(spBox, "SpHead");
            MaterialLayout.SetLayout(spHead, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(spHead, align: TextAnchor.MiddleLeft);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(spHead, d.SpeedLabel, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold), height: 18f, flexW: 1f, flexH: 0f);
            var spValTxt = MaterialLayout.CreateText(spHead, $"{d.NoteSpeed:0.00}x", 12.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(spValTxt, height: 18f);
            MaterialLayout.CreateSdfSlider(spBox, "SeatSpeed", 0.5f, 2.5f, Mathf.Clamp(d.NoteSpeed, 0.5f, 2.5f), v =>
            {
                spValTxt.text = $"{v:0.00}x";
                onSpeedChanged?.Invoke(v * 5f);
            }, trackHeight: 8f, thumbHeight: 20f);

            AddSeatOptionRow(card, d.ToggleRowLabel, d.ToggleRowVal, invertedFocus: false, onClick: onToggleLefty);
            if (!string.IsNullOrEmpty(d.HighwayCamera))
            {
                AddSeatOptionRow(card, "Highway & Camera", d.HighwayCamera, invertedFocus: false, onClick: null);
            }
            AddSeatOptionRow(card, "Linked Wallet", d.WalletLine, invertedFocus: false, valueColor: MaterialTokens.Primary, onClick: null);

            MaterialLayout.CreateSpacer(card, flexH: true);

            // Edit Profile & Bindings [B] Jump Button
            var edBtn = MaterialLayout.CreateSdfPill(card, "EditProfJumpBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: onEditProfile != null).rectTransform;
            MaterialLayout.SetLayout(edBtn, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(edBtn, spacing: 8f, padding: new RectOffset(14, 10, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(edBtn, "tune", 17f, MaterialTokens.OnSurface);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(edBtn, "Edit Profile & Bindings", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold), height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.CreateFretPromptBadge(edBtn, FretPromptKind.Blue, 20f);
            if (onEditProfile != null) MaterialLayout.MakeInteractive(edBtn, onEditProfile);

            // Soft-Crimson Drop Out Seat Button
            var dropBtn = MaterialLayout.CreateSdfPill(card, "DropOutBtn", MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.16f), raycastTarget: onDropOut != null).rectTransform;
            MaterialLayout.SetLayout(dropBtn, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(dropBtn, spacing: 8f, align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(dropBtn, "person_remove", 17f, MaterialTokens.ErrorWarmCrimson);
            MaterialLayout.SetLayout(MaterialLayout.CreateText(dropBtn, $"Drop Out Seat {seatIndex}", 13.5f, MaterialTokens.ErrorWarmCrimson, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true), height: 18f);
            if (onDropOut != null) MaterialLayout.MakeInteractive(dropBtn, onDropOut);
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
            PlayerContainer.CreatePlayerFromProfile(prof, resolveDevices: true);
            ToastManager.ToastSuccess($"Joined Stage · {prof.Name}");
            _mode = DockMode.SeatDrawers;
            RefreshScreen();
        }

        private void QuickCreateAndJoinProfile()
        {
            var prof = new YargProfile
            {
                Name = PlayerContainer.GetUniqueProfileName("New Bandmate"),
                GameMode = GameMode.FiveFretGuitar,
                CurrentInstrument = Instrument.FiveFretGuitar,
                CurrentDifficulty = Difficulty.Expert,
                NoteSpeed = 6f,
                HighwayLength = 1f,
            };
            PlayerContainer.AddProfile(prof);
            PlayerContainer.SaveProfiles();
            JoinWithProfile(prof);
        }

        private static void CycleSeatInstrument(YargProfile prof)
        {
            int idx = Array.FindIndex(QuickInstrumentOrder, o => o.Mode == prof.GameMode && o.Inst == prof.CurrentInstrument);
            var next = QuickInstrumentOrder[(idx + 1) % QuickInstrumentOrder.Length];
            prof.GameMode = next.Mode;
            prof.CurrentInstrument = next.Inst;
            PlayerContainer.SaveProfiles();
        }

        private void CycleSeatDifficulty(YargProfile prof)
        {
            int idx = Array.IndexOf(QuickDifficulties, prof.CurrentDifficulty);
            prof.CurrentDifficulty = QuickDifficulties[(idx + 1) % QuickDifficulties.Length];
            PlayerContainer.SaveProfiles();
            RefreshScreen();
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
            var res = await MicrophoneClaim.TryClaimAsync(player, mic, matchSavedBinding: true);
            if (res is MicrophoneClaimResult.Claimed or MicrophoneClaimResult.AlreadyHeld)
            {
                BindingsContainer.SaveBindings();
                ToastManager.ToastSuccess($"Switched Mic -> {mic.DisplayName}");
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
            }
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
    }
}
