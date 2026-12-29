#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Game;
using YARG.Helpers.Extensions;
using YARG.Input;
using YARG.Input.Bindings;
using YARG.Menu.Data;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Settings;
using YARG.Settings.Customization;
using YARG.UI.Material10Ft;

namespace YARG.Menu.ProfileList
{
    /// <summary>
    /// FretShift AAA UI v3 Screen V3-10 ("Profiles &amp; Bindings"):
    /// Player profile list-detail with Warm Alabaster (#F6F3EC) 10-foot inverted focus pills,
    /// ASIO / Real Guitar USB / Vocal Microphone status, 5-Fret Guitar navigation controls,
    /// tactile M3 Note Speed slider, Account linking, and 1-click Bindings &amp; Profile Editor launch.
    /// </summary>
    public sealed class ProfilesBindings10FtOverlay : MaterialScreenBase
    {
        private readonly List<YargProfile> _profiles = new();
        private bool _suppressSlider;

        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private SplitStageLayout _split = null!;
        private TextMeshProUGUI _listKickerTxt = null!;
        private StrumSpineList _profileSpine = null!;

        // Right Inspector elements
        private TextMeshProUGUI _detailTitle = null!;
        private TextMeshProUGUI _detailSub = null!;
        private BadgePill _hardwareStatusPill = null!;

        // Left Sub-Card: Hardware & Audio
        private TextMeshProUGUI _hwModeVal = null!;
        private TextMeshProUGUI _hwAudioVal = null!;
        private TextMeshProUGUI _hwCapoVal = null!;
        private RectTransform _quickBindMicBtn = null!;
        private RectTransform _inputHealthRow = null!;

        // Right Sub-Card: Stage Controls & Cosmetics
        private TextMeshProUGUI _ctrlNavVal = null!;
        private TextMeshProUGUI _ctrlDiffVal = null!;
        private TextMeshProUGUI _ctrlHighwayVal = null!;
        private TextMeshProUGUI _ctrlColorsVal = null!;

        // Tactile M3 Note Speed Slider Card
        private TextMeshProUGUI _noteSpeedValTxt = null!;
        private Slider _noteSpeedSlider = null!;

        // Bottom CTA Row
        private FretActionButton _editBindingsBtn = null!;
        private FretActionButton _switchAccBtn = null!;
        private FretActionButton _seatToggleBtn = null!;

        public Action? RequestOpenNativeEditor;

        protected override int SortingOrder => 115;
        protected override bool UseV3Native1080pCanvas => true;

        private YargProfile? FocusedProfile
        {
            get
            {
                int idx = _profileSpine != null ? _profileSpine.FocusedIndex : 0;
                return idx >= 0 && idx < _profiles.Count ? _profiles[idx] : null;
            }
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 84f,
                ShowSubBar = false,
                FooterHeight = 58f,
                HorizontalPadding = 68f,
                BackdropTexture = V3AssetCache.GetQuickplayStudioBackdrop(),
                BackdropAlpha = 0.24f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.12f,
                GoldGlowAlpha = 0.05f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 68);
            _header.Mount(_shell.TopBarSlot);

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 540f,
                Gap = 36f,
                Padding = new RectOffset(68, 68, 10, 20),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(38, 38, 32, 32),
                StageSpacing = 18f,
                StageRadius = 36,
            });
            _split.Mount(_shell.BodySlot);

            var leftCol = MaterialLayout.CreateChild(_split.LeftSlot, "LeftListCol");
            MaterialLayout.SetLayout(leftCol, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(leftCol, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _listKickerTxt = MaterialLayout.CreateText(
                leftCol,
                "Player Profiles",
                13.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Bold,
                uppercase: true,
                allowOverflow: true);
            _listKickerTxt.characterSpacing = 1.1f;
            MaterialLayout.SetLayout(_listKickerTxt, height: 20f, flexW: 1f, flexH: 0f);

            _profileSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 94f,
                FocusedRowHeight = 104f,
                Spacing = 12f,
                TitleFontSize = 25f,
                FocusedTitleFontSize = 29f,
                SubtitleFontSize = 14.5f,
                RowRadius = 28,
                FocusedRowRadius = 32,
                RowPadX = 24,
                UnfocusedAlpha = 0.94f,
            });
            _profileSpine.Mount(leftCol);
            _profileSpine.SelectionChanged += _ => BindProfileStage();
            _profileSpine.ItemConfirmed += _ => EnterNativeBindingEditor();

            MountProfileStage(_split.StageCard!.Root);
        }

        private void MountProfileStage(RectTransform stageRoot)
        {
            // 1. Inspector Header
            var headRow = MaterialLayout.CreateChild(stageRoot, "InspectorHeader");
            MaterialLayout.SetLayout(headRow, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 16f, align: TextAnchor.MiddleLeft);

            var titleCol = MaterialLayout.CreateChild(headRow, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 5f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _detailTitle = MaterialLayout.CreateDisplayText(titleCol, "Profile", 40f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_detailTitle, height: MaterialLayout.SafeLineHeight(40f), flexW: 1f, flexH: 0f);

            _detailSub = MaterialLayout.CreateText(titleCol, string.Empty, 16f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_detailSub, height: 24f, flexW: 1f, flexH: 0f);

            _hardwareStatusPill = new BadgePill(fontSize: 14.5f, padX: 18, padY: 9, radius: MaterialTokens.RadiusFullPill, weight: FontWeight.Bold);
            _hardwareStatusPill.Mount(headRow);

            // 2. Two-Column Hardware & Controls Cards
            var cardsRow = MaterialLayout.CreateChild(stageRoot, "TwoCardsRow");
            MaterialLayout.SetLayout(cardsRow, height: 220f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(cardsRow, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            // Left Card: Connected Hardware & Audio
            var hwCard = MaterialLayout.CreateSdfSurface(cardsRow, "HardwareCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(hwCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(hwCard, spacing: 12f, padding: new RectOffset(24, 24, 20, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var hwHead = MaterialLayout.CreateChild(hwCard, "HwHead");
            MaterialLayout.SetLayout(hwHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(hwHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(hwHead, "tune", 20f, MaterialTokens.Primary);
            var hwTitle = MaterialLayout.CreateText(hwHead, "Connected Hardware & Audio", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(hwTitle, height: 22f, flexW: 1f, flexH: 0f);

            _quickBindMicBtn = MaterialLayout.CreateSdfPill(hwHead, "QuickBindMicChip", MaterialTokens.PrimaryContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_quickBindMicBtn, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_quickBindMicBtn, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            var qbTxt = MaterialLayout.CreateText(_quickBindMicBtn, "Pick Vocal Mic", 12.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(qbTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_quickBindMicBtn, OpenQuickVocalMicPicker);

            _hwModeVal = MountKeyValueRow(hwCard, "Instrument Mode");
            _hwAudioVal = MountKeyValueRow(hwCard, "Audio & Input");
            _hwCapoVal = MountKeyValueRow(hwCard, "Default Capo Policy", MaterialTokens.Primary);

            _inputHealthRow = MaterialLayout.CreateChild(hwCard, "HealthChips");
            MaterialLayout.SetLayout(_inputHealthRow, height: 32f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_inputHealthRow, spacing: 6f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            // Right Card: Navigation, Stage Controls & Cosmetics
            var ctrlCard = MaterialLayout.CreateSdfSurface(cardsRow, "ControlsCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(ctrlCard, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(ctrlCard, spacing: 12f, padding: new RectOffset(24, 24, 20, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var ctrlHead = MaterialLayout.CreateChild(ctrlCard, "CtrlHead");
            MaterialLayout.SetLayout(ctrlHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctrlHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(ctrlHead, "sports_esports", 20f, MaterialTokens.Primary);
            var ctrlTitle = MaterialLayout.CreateText(ctrlHead, "Navigation & Stage Feel", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(ctrlTitle, height: 22f, flexW: 1f, flexH: 0f);

            _ctrlNavVal = MountKeyValueRow(ctrlCard, "Menu Navigation");
            _ctrlDiffVal = MountKeyValueRow(ctrlCard, "Preferred Difficulty");
            _ctrlHighwayVal = MountKeyValueRow(ctrlCard, "Equipped Highway");
            _ctrlColorsVal = MountKeyValueRow(ctrlCard, "Color Profile & Flip");

            // 3. Tactile M3 Expressive Note Speed Slider Group
            var sliderCard = MaterialLayout.CreateSdfSurface(stageRoot, "SliderCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(sliderCard, height: 112f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(sliderCard, spacing: 12f, padding: new RectOffset(26, 26, 20, 20), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var slTop = MaterialLayout.CreateChild(sliderCard, "SliderMeta");
            MaterialLayout.SetLayout(slTop, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(slTop, align: TextAnchor.MiddleLeft);

            var slLbl = MaterialLayout.CreateText(slTop, "Note Speed (10-Foot Highway Readability)", 16f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(slLbl, height: 22f, flexW: 1f, flexH: 0f);

            _noteSpeedValTxt = MaterialLayout.CreateDisplayText(slTop, "5.0", 20f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_noteSpeedValTxt, height: 24f, flexW: 0f, flexH: 0f);

            _noteSpeedSlider = MaterialLayout.CreateSdfSlider(sliderCard, "NoteSpeedSdfSlider", 1f, 15f, 5f, OnNoteSpeedSliderChanged, trackHeight: 16f);

            MaterialLayout.CreateSpacer(stageRoot, flexH: true);

            // 4. Bottom CTA Bar
            var ctaBar = MaterialLayout.CreateChild(stageRoot, "CtaBar");
            MaterialLayout.SetLayout(ctaBar, height: 60f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctaBar, spacing: 14f, align: TextAnchor.MiddleLeft);

            _editBindingsBtn = new FretActionButton(height: 60f, fontSize: 20f, padX: 28, expandWidth: true);
            _editBindingsBtn.Mount(ctaBar);
            _editBindingsBtn.Bind(new FretActionButtonProps(
                "Open Bindings & Profile Editor",
                FretButtonVariant.PrimaryCyan,
                null,
                EnterNativeBindingEditor,
                "tune"));

            _switchAccBtn = new FretActionButton(height: 60f, fontSize: 16f, padX: 24, expandWidth: false);
            _switchAccBtn.Mount(ctaBar);
            _switchAccBtn.Bind(new FretActionButtonProps(
                "Link Account",
                FretButtonVariant.SecondaryTonal,
                null,
                CycleLinkedAccount,
                "person"));

            _seatToggleBtn = new FretActionButton(height: 60f, fontSize: 16f, padX: 24, expandWidth: false);
            _seatToggleBtn.Mount(ctaBar);
        }

        private static TextMeshProUGUI MountKeyValueRow(RectTransform parent, string keyLabel, Color? valueColor = null)
        {
            var row = MaterialLayout.CreateChild(parent, $"KV_{keyLabel}");
            MaterialLayout.SetLayout(row, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 10f, align: TextAnchor.MiddleLeft);

            var k = MaterialLayout.CreateText(row, keyLabel, 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(k, height: 20f, flexW: 0f, flexH: 0f);

            var v = MaterialLayout.CreateText(row, "-", 14.5f, valueColor ?? MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight);
            MaterialLayout.SetLayout(v, height: 20f, flexW: 1f, flexH: 0f);
            return v;
        }

        private void OnNoteSpeedSliderChanged(float val)
        {
            if (_suppressSlider) return;
            var prof = FocusedProfile;
            if (prof == null) return;

            float snapped = Mathf.Round(val * 4f) * 0.25f;
            prof.NoteSpeed = snapped;
            _noteSpeedValTxt.text = $"{snapped:0.##}";
            PlayerContainer.SaveProfiles();
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            _profiles.Clear();
            _profiles.AddRange(PlayerContainer.Profiles.Where(p => p != null && !p.IsBot));

            int connectedCount = PlayerContainer.Players.Count(p => !p.Profile.IsBot);

            _header.Bind(new TopHeaderProps
            {
                Title = "Profiles & Bindings",
                TitleFontSize = 38f,
                LeftSubtitle = "Manage seated players, controllers, Real Guitar audio inputs, and highway feel",
                RightPills = new[]
                {
                    new HeaderPillItem("+ Create / Edit Profiles", MaterialTokens.Primary, MaterialTokens.SurfaceContainer, EnterNativeBindingEditor),
                },
                OnBackClick = () => MenuManager.Instance?.PopMenu(),
            });

            _listKickerTxt.text = $"Player Profiles {dot} {connectedCount} Active on Couch";

            var rows = new List<SpineRowProps>(_profiles.Count);
            for (int i = 0; i < _profiles.Count; i++)
            {
                var prof = _profiles[i];
                var accId = AccountContainer.GetDefaultAccountId(prof.Id);
                var acc = accId.HasValue ? AccountContainer.GetAccount(accId.Value) : null;
                bool seated = PlayerContainer.IsProfileTaken(prof);
                int seatNum = 0;
                if (seated)
                {
                    for (int pi = 0; pi < PlayerContainer.Players.Count; pi++)
                    {
                        if (PlayerContainer.Players[pi].Profile == prof)
                        {
                            seatNum = pi + 1;
                            break;
                        }
                    }
                }

                string iconName = prof.GameMode switch
                {
                    GameMode.ProGuitar => "music_note",
                    GameMode.Vocals or GameMode.PartyVocals => "mic",
                    GameMode.FourLaneDrums or GameMode.FiveLaneDrums or GameMode.EliteDrums => "sports_esports",
                    _ => "album",
                };

                rows.Add(new SpineRowProps
                {
                    Id = prof.Id.ToString(),
                    IconName = iconName,
                    Title = prof.Name,
                    Subtitle = $"{prof.CurrentInstrument} {dot} {(acc != null ? acc.DisplayName : "Guest")}",
                    RightCueText = seated ? $"Seat {Math.Max(1, seatNum)}" : "Idle",
                    RightCueColor = seated ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant,
                    RightCueBg = seated ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh,
                });
            }

            int prevIdx = _profileSpine.FocusedIndex;
            _profileSpine.Bind(rows);
            _profileSpine.SetFocusedIndex(prevIdx, notify: false, scrollToFocused: false);

            BindProfileStage();

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Open Bindings Editor", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Main Menu", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Switch Linked Account", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Toggle Seat", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Create Profile", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = "ASIO, Rocksmith Real Tone USB & 5-Fret Guitar Ready",
            });
        }

        private void BindProfileStage()
        {
            var prof = FocusedProfile;
            if (prof == null)
            {
                _detailTitle.text = "No Profiles Created";
                _detailSub.text = "Press Orange Fret or click Open Bindings & Profile Editor to create a profile.";
                _hardwareStatusPill.Bind(new BadgePillProps("Standby", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurfaceVariant));
                _switchAccBtn.SetVisible(false);
                _seatToggleBtn.SetVisible(false);
                return;
            }

            _switchAccBtn.SetVisible(true);
            _seatToggleBtn.SetVisible(true);

            string dot = MaterialTokens.MidDot();
            bool seated = PlayerContainer.IsProfileTaken(prof);
            _detailTitle.text = $"{prof.Name} {dot} {prof.CurrentInstrument}";

            var accId = AccountContainer.GetDefaultAccountId(prof.Id);
            var acc = accId.HasValue ? AccountContainer.GetAccount(accId.Value) : null;
            var badge = acc != null ? AccountContainer.GetEquippedBadge(acc.Id) : null;
            var band = CouchSessionService.GetActiveBand();

            string bandPart = band != null ? $" {dot} Active in {band.BandName}" : string.Empty;
            _detailSub.text = acc != null
                ? $"Linked to {acc.DisplayName}'s Account (${acc.CurrencyBalance:N0})" + (badge != null ? $" [{badge.Tag}]" : string.Empty) + bandPart
                : $"Unlinked Guest Profile {dot} Press Yellow Fret to link an Account";

            _hardwareStatusPill.Bind(new BadgePillProps(
                seated ? "Seated on Stage" : "Standby · Blue Fret to Seat",
                seated ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh,
                seated ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant));

            _hwModeVal.text = $"{prof.GameMode} ({prof.CurrentInstrument})";
            bool smartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            _hwCapoVal.text = smartCapo ? "Smart Capo Auto-Drop" : "Keep Original Capo";

            _ctrlNavVal.text = $"5-Fret Guitar {dot} Strum Nav";
            _ctrlDiffVal.text = prof.CurrentDifficulty.ToString();

            var hw = CustomContentManager.HighwayPresets.GetPresetById(prof.HighwayPreset);
            var cp = CustomContentManager.ColorProfiles.GetPresetById(prof.ColorProfile);
            _ctrlHighwayVal.text = hw != null ? hw.Name.Replace("[Shop] ", string.Empty) : "Default Highway";
            string colorName = cp != null ? cp.Name.Replace("[Shop] ", string.Empty) : "Default Gems";
            _ctrlColorsVal.text = $"{colorName} {dot} {(prof.LeftyFlip ? "Lefty Flip" : "Right-Handed")}";

            _suppressSlider = true;
            _noteSpeedSlider.SetValueWithoutNotify(Mathf.Clamp(prof.NoteSpeed, 1f, 15f));
            _noteSpeedValTxt.text = $"{prof.NoteSpeed:0.##}";
            _suppressSlider = false;

            _seatToggleBtn.Bind(new FretActionButtonProps(
                seated ? "Drop Out" : "Seat Player",
                FretButtonVariant.SecondaryTonal,
                null,
                OnFretBlue));

            _inputHealthRow.DestroyChildren();
            if (prof.GameMode == GameMode.Vocals || prof.GameMode == GameMode.PartyVocals)
            {
                var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                int liveCount = devInfo?.Microphones.Count ?? 0;
                int savedCount = devInfo?.UnresolvedMicrophones.Count ?? 0;
                int connectedCount = MicrophoneWatcher.Connected.Count;
                _hwAudioVal.text = $"{liveCount} Bound Mic {dot} {connectedCount} Connected";
                _quickBindMicBtn.gameObject.SetActive(true);

                if (devInfo != null && liveCount > 0)
                {
                    foreach (var mic in devInfo.Microphones.Take(2))
                    {
                        AddHealthChip($"Bound: {mic.DisplayName}", MaterialTokens.TertiaryContainer, MaterialTokens.StageSage, OpenQuickVocalMicPicker);
                    }
                }
                else if (devInfo != null && savedCount > 0)
                {
                    string savedName = devInfo.UnresolvedMicrophones[0].Name;
                    AddHealthChip($"Unplugged: {savedName} - Click to Rebind", MaterialTokens.PrimaryContainer, MaterialTokens.OnPrimaryContainer, OpenQuickVocalMicPicker);
                }
                else
                {
                    AddHealthChip("No Microphone Bound - Click to Pick Mic", MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurfaceVariant, OpenQuickVocalMicPicker);
                }
            }
            else
            {
                _quickBindMicBtn.gameObject.SetActive(false);
                string outMode = SettingsManager.Settings != null ? SettingsManager.Settings.OutputMode.Value.ToString() : "WASAPI";
                _hwAudioVal.text = prof.GameMode == GameMode.ProGuitar
                    ? $"{outMode} {dot} Polyphonic 22-Fret Ready"
                    : $"{outMode} {dot} Low-Latency Polling";

                string[] channels = prof.GameMode == GameMode.ProGuitar
                    ? new[] { "E", "A", "D", "G", "B", "e" }
                    : new[] { "Green", "Red", "Yellow", "Blue", "Orange", "Strum" };
                foreach (var ch in channels)
                {
                    AddHealthChip(ch, MaterialTokens.SurfaceContainerHigh, MaterialTokens.OnSurface, null);
                }
            }
        }

        private void AddHealthChip(string text, Color bg, Color fg, Action? onClick)
        {
            var chip = MaterialLayout.CreateSdfSurface(_inputHealthRow, "HealthChip", bg, radius: 10f, raycastTarget: onClick != null).rectTransform;
            MaterialLayout.SetLayout(chip, width: 48f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(chip, padding: new RectOffset(8, 8, 0, 0), align: TextAnchor.MiddleCenter);
            var t = MaterialLayout.CreateText(chip, text, 12.5f, fg, FontWeight.Bold, TextAlignmentOptions.Center);
            MaterialLayout.SetLayout(t, flexW: 1f, flexH: 0f, height: 18f);
            if (onClick != null)
            {
                MaterialLayout.MakeInteractive(chip, onClick);
            }
        }

        private void OpenQuickVocalMicPicker()
        {
            var prof = FocusedProfile;
            if (prof == null || DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            var connected = MicrophoneWatcher.Connected
                .OrderBy(info => MicrophoneClaim.IsBluetoothHandsFreeDevice(info.DisplayName) ? 1 : 0)
                .ThenBy(info => info.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (connected.Count == 0)
            {
                ToastManager.ToastWarning("No microphones detected. Plug in a USB or audio interface mic and try again.");
                return;
            }

            var dialog = DialogManager.Instance.ShowList($"Bind Vocal Mic - {prof.Name}");
            foreach (var mic in connected)
            {
                var captured = mic;
                bool isBt = MicrophoneClaim.IsBluetoothHandsFreeDevice(captured.DisplayName);
                string label = isBt ? $"{captured.DisplayName} [Bluetooth HFP]" : captured.DisplayName;
                var btn = dialog.AddListButton(label, () =>
                {
                    DialogManager.Instance?.ClearDialog();
                    BindVocalMicToProfileAsync(prof, captured).Forget();
                });
                if (btn != null && isBt)
                {
                    btn.SetBackgroundAndTextColor(MenuData.Colors.DarkButton);
                }
            }
        }

        private async UniTaskVoid BindVocalMicToProfileAsync(YargProfile prof, InputDeviceInfo mic)
        {
            var player = PlayerContainer.GetPlayerFromProfile(prof);
            if (player == null)
            {
                player = PlayerContainer.CreatePlayerFromProfile(prof, resolveDevices: false);
            }

            if (player == null)
            {
                ToastManager.ToastWarning($"Could not seat profile '{prof.Name}'.");
                return;
            }

            bool unique = MicrophoneWatcher.Connected.Count(other => other.Id == mic.Id) == 1;
            var result = await MicrophoneClaim.TryClaimAsync(player, mic, matchSavedBinding: unique);
            if (result is MicrophoneClaimResult.Claimed or MicrophoneClaimResult.AlreadyHeld)
            {
                BindingsContainer.SaveBindings();
                ToastManager.ToastSuccess($"Bound Vocal Mic '{mic.DisplayName}' -> {prof.Name}");
            }
            else
            {
                ToastManager.ToastWarning($"Could not bind '{mic.DisplayName}' ({result}).");
            }

            if (isActiveAndEnabled)
            {
                RefreshScreen();
            }
        }

        protected override void OnNavigateVertical(int delta) => _profileSpine.MoveFocus(delta);

        protected override void OnNavigateHorizontal(int delta)
        {
            var prof = FocusedProfile;
            if (prof == null || delta == 0) return;
            prof.NoteSpeed = Mathf.Clamp(Mathf.Round((prof.NoteSpeed + delta * 0.25f) * 4f) * 0.25f, 1f, 15f);
            PlayerContainer.SaveProfiles();
            BindProfileStage();
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            MaterialLayout.ResetHoverGuardForNewScreen();
            _profileSpine.MoveFocus(direction);
            return true;
        }

        protected override void OnFretGreen() => EnterNativeBindingEditor();
        protected override void OnFretYellow() => CycleLinkedAccount();

        protected override void OnFretBlue()
        {
            var prof = FocusedProfile;
            if (prof == null) return;
            if (PlayerContainer.IsProfileTaken(prof))
            {
                var p = PlayerContainer.GetPlayerFromProfile(prof);
                if (p != null) PlayerContainer.DisposePlayer(p);
                ToastManager.ToastInformation($"Unseated {prof.Name}");
            }
            else
            {
                PlayerContainer.CreatePlayerFromProfile(prof, resolveDevices: true);
                ToastManager.ToastSuccess($"Seated {prof.Name} into Couch Lineup!");
            }
            RefreshScreen();
        }

        protected override void OnFretOrange() => EnterNativeBindingEditor();

        private void CycleLinkedAccount()
        {
            var prof = FocusedProfile;
            if (prof == null) return;

            var accounts = AccountContainer.GetAllAccounts();
            if (accounts.Count == 0)
            {
                ToastManager.ToastWarning("No Player Accounts found.");
                return;
            }

            Guid? current = AccountContainer.GetDefaultAccountId(prof.Id);
            int idx = current.HasValue ? accounts.FindIndex(a => a.Id == current.Value) : -1;
            var next = accounts[(idx + 1) % accounts.Count];
            AccountContainer.SetSessionAccount(prof.Id, next.Id, saveAsDefault: true);
            ToastManager.ToastSuccess($"Linked '{prof.Name}' -> {next.DisplayName}");
            RefreshScreen();
        }

        private void EnterNativeBindingEditor()
        {
            RequestOpenNativeEditor?.Invoke();
        }
    }
}
