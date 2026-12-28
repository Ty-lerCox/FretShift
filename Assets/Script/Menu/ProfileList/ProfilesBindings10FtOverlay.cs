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
using YARG.Settings.Customization;
using YARG.UI.Material10Ft;

namespace YARG.Menu.ProfileList
{
    /// <summary>
    /// 10-Foot Guitar Material Screen 10 ("Profiles &amp; Bindings — Account Links"):
    /// Composed on Material10Ft as the primary 10-foot overview for ProfilesMenu, showing
    /// all controller profiles (profiles.json) in a 1D left spine, live [YELLOW] Default Linked
    /// Player Account switching, Note Speed / Equipped Cosmetics / Connected status cards, and
    /// 1-click [GREEN] drop-through into YARG's full native binding recorder whenever needed.
    /// </summary>
    public sealed class ProfilesBindings10FtOverlay : MaterialScreenBase
    {
        private readonly List<YargProfile> _profiles = new();

        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private SplitStageLayout _split = null!;
        private StrumSpineList _profileSpine = null!;

        // Right Stage elements
        private TextMeshProUGUI _stageKicker = null!;
        private TextMeshProUGUI _stageTitle = null!;
        private TextMeshProUGUI _linkedAccVal = null!;
        private TextMeshProUGUI _speedVal = null!;
        private TextMeshProUGUI _speedSub = null!;
        private TextMeshProUGUI _cosmeticsVal = null!;
        private TextMeshProUGUI _cosmeticsSub = null!;
        private TextMeshProUGUI _statusVal = null!;
        private TextMeshProUGUI _statusSub = null!;
        private TextMeshProUGUI _inputHealthTitle = null!;
        private RectTransform _quickBindMicBtn = null!;
        private RectTransform _inputHealthRow = null!;
        private FretActionButton _editBindingsBtn = null!;

        public Action? RequestOpenNativeEditor;

        private YargProfile? FocusedProfile
        {
            get
            {
                int idx = _profileSpine != null ? _profileSpine.FocusedIndex : 0;
                return idx >= 0 && idx < _profiles.Count ? _profiles[idx] : null;
            }
        }

        protected override int SortingOrder => 115;

        protected override void OnScreenOpened()
        {
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 68f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 36f,
                CyanGlowAlpha = 0.12f,
                GoldGlowAlpha = 0.03f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 36);
            _header.Mount(_shell.TopBarSlot);

            _split = new SplitStageLayout(new SplitStageLayoutOptions
            {
                LeftWidth = 456f,
                Gap = 28f,
                Padding = new RectOffset(36, 36, 8, 16),
                CenterLeftVertically = false,
                MountStageCard = true,
                StagePadding = new RectOffset(30, 30, 26, 26),
                StageSpacing = 18f,
                StageRadius = 22,
            });
            _split.Mount(_shell.BodySlot);

            _profileSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.CyanLeftBarHalo,
                Scrollable = true,
                RowHeight = 96f,
                Spacing = 10f,
                TitleFontSize = 23f,
                SubtitleFontSize = 13.5f,
                RowRadius = 15,
                RowPadX = 20,
                UnfocusedAlpha = 0.70f,
            });
            _profileSpine.Mount(_split.LeftSlot);
            _profileSpine.SelectionChanged += _ => BindProfileStage();
            _profileSpine.ItemConfirmed += _ => EnterNativeBindingEditor();

            MountProfileStage(_split.StageCard!.Root);
        }

        private void MountProfileStage(RectTransform stageRoot)
        {
            var top = MaterialLayout.CreateChild(stageRoot, "ProfileTop");
            MaterialLayout.SetLayout(top, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(top, spacing: 4f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _stageKicker = MaterialLayout.CreateText(top, "CONTROLLER PROFILE (PROFILES.JSON)", 13f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _stageKicker.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_stageKicker, height: 18f, flexW: 1f, flexH: 0f);

            _stageTitle = MaterialLayout.CreateText(top, "PROFILE", 42f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(_stageTitle, height: MaterialLayout.SafeLineHeight(42f), flexW: 1f, flexH: 0f);

            // Default Linked Player Account Banner ([YELLOW] SWITCH)
            var linkCard = MaterialLayout.CreatePanel(stageRoot, "LinkedAccountCard", MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.11f), radius: 14, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.34f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(linkCard, height: 78f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(linkCard, spacing: 14f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);

            var linkCol = MaterialLayout.CreateChild(linkCard, "LinkCol");
            MaterialLayout.SetLayout(linkCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(linkCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var lkEye = MaterialLayout.CreateText(linkCol, "DEFAULT LINKED PLAYER ACCOUNT", 12.5f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true, allowOverflow: true);
            lkEye.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(lkEye, height: 17f, flexW: 1f, flexH: 0f);

            _linkedAccVal = MaterialLayout.CreateText(linkCol, "Unlinked (Guest)", 21f, MaterialTokens.TextBright, FontWeight.Heavy);
            MaterialLayout.SetLayout(_linkedAccVal, height: 28f, flexW: 1f, flexH: 0f);

            var swTxt = MaterialLayout.CreateText(linkCard, "[YELLOW] SWITCH", 13.5f, MaterialTokens.Gold, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(swTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(linkCard, CycleLinkedAccount);

            // 3 Stat Cards Row
            var statsRow = MaterialLayout.CreateChild(stageRoot, "ProfileStatsRow");
            MaterialLayout.SetLayout(statsRow, height: 96f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(statsRow, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            MountStatWell(statsRow, "NOTE SPEED & ENGINE", MaterialTokens.TextBright, out _speedVal, out _speedSub);
            MountStatWell(statsRow, "EQUIPPED COSMETICS", MaterialTokens.Cyan, out _cosmeticsVal, out _cosmeticsSub);
            MountStatWell(statsRow, "LINEUP STATUS", MaterialTokens.EmeraldMint, out _statusVal, out _statusSub);

            // Live Input / Vocal Microphone Status Well
            var healthWell = MaterialLayout.CreatePanel(stageRoot, "InputHealthWell", MaterialTokens.BgWell, radius: 14);
            MaterialLayout.SetLayout(healthWell, height: 92f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(healthWell, spacing: 8f, padding: new RectOffset(18, 18, 12, 12), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var hHead = MaterialLayout.CreateChild(healthWell, "HealthHeader");
            MaterialLayout.SetLayout(hHead, height: 24f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(hHead, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            _inputHealthTitle = MaterialLayout.CreateText(hHead, "INPUT & HARDWARE CHANNELS", 13f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true, allowOverflow: false);
            MaterialLayout.SetLayout(_inputHealthTitle, width: 0f, height: 18f, flexW: 1f, flexH: 0f, minW: 0f);

            _quickBindMicBtn = MaterialLayout.CreatePanel(hHead, "QuickBindMicChip", MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.16f), radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.45f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(_quickBindMicBtn, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_quickBindMicBtn, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            var qbTxt = MaterialLayout.CreateText(_quickBindMicBtn, "QUICK BIND VOCAL MIC", 11.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(qbTxt, height: 16f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_quickBindMicBtn, OpenQuickVocalMicPicker);

            _inputHealthRow = MaterialLayout.CreateChild(healthWell, "HealthChips");
            MaterialLayout.SetLayout(_inputHealthRow, height: 34f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_inputHealthRow, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            MaterialLayout.CreateSpacer(stageRoot, flexH: true);

            _editBindingsBtn = new FretActionButton(height: 54f, fontSize: 23f, padX: 24, expandWidth: true);
            _editBindingsBtn.Mount(stageRoot);
            _editBindingsBtn.Bind(new FretActionButtonProps(
                "OPEN BINDINGS & PROFILE EDITOR",
                FretButtonVariant.PrimaryCyan,
                MaterialTokens.Emerald,
                EnterNativeBindingEditor));
        }

        private static void MountStatWell(RectTransform parent, string kicker, Color valColor, out TextMeshProUGUI val, out TextMeshProUGUI sub)
        {
            var well = MaterialLayout.CreatePanel(parent, $"Well_{kicker}", MaterialTokens.BgWell, radius: 13);
            MaterialLayout.SetLayout(well, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(well, spacing: 3f, padding: new RectOffset(16, 16, 12, 12), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var k = MaterialLayout.CreateText(well, kicker, 12f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(k, height: 16f, flexW: 1f, flexH: 0f);

            val = MaterialLayout.CreateText(well, "-", 22f, valColor, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(val, height: MaterialLayout.SafeLineHeight(22f), flexW: 1f, flexH: 0f);

            sub = MaterialLayout.CreateText(well, string.Empty, 13f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(sub, height: 18f, flexW: 1f, flexH: 0f);
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            _profiles.Clear();
            _profiles.AddRange(PlayerContainer.Profiles.Where(p => p != null && !p.IsBot));

            int connectedCount = PlayerContainer.Players.Count(p => !p.Profile.IsBot);

            _header.Bind(new TopHeaderProps
            {
                Title = "PROFILES & BINDINGS",
                TitleFontSize = 36f,
                LeftChipText = $"CONTROLLER PROFILES ({_profiles.Count})",
                RightPills = new[]
                {
                    new HeaderPillItem($"{connectedCount} SEATED IN LINEUP", MaterialTokens.EmeraldBright, MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.16f)),
                },
            });

            var rows = new List<SpineRowProps>(_profiles.Count);
            foreach (var prof in _profiles)
            {
                var accId = AccountContainer.GetDefaultAccountId(prof.Id);
                var acc = accId.HasValue ? AccountContainer.GetAccount(accId.Value) : null;
                bool seated = PlayerContainer.IsProfileTaken(prof);

                rows.Add(new SpineRowProps
                {
                    Id = prof.Id.ToString(),
                    Title = prof.Name,
                    Subtitle = $"{prof.GameMode} {dot} {prof.CurrentInstrument}" + (seated ? $" {dot} Seated" : string.Empty),
                    RightCueText = acc != null ? acc.DisplayName.ToUpperInvariant() : "GUEST",
                    RightCueColor = acc != null ? MaterialTokens.Cyan : MaterialTokens.TextMuted,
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
                    new FretHintItem(MaterialTokens.Emerald, "Edit Bindings", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Back", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Switch Linked Account", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Toggle Seat", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "New Profile", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        private void BindProfileStage()
        {
            var prof = FocusedProfile;
            if (prof == null)
            {
                _stageTitle.text = "NO PROFILES CREATED";
                _linkedAccVal.text = "Press [ORANGE] to create a controller profile";
                return;
            }

            string dot = MaterialTokens.MidDot();
            bool seated = PlayerContainer.IsProfileTaken(prof);
            _stageKicker.text = $"CONTROLLER PROFILE (PROFILES.JSON) {dot} {prof.GameMode.ToString().ToUpperInvariant()}";
            _stageTitle.text = $"{prof.Name} ({prof.CurrentInstrument})";

            var accId = AccountContainer.GetDefaultAccountId(prof.Id);
            var acc = accId.HasValue ? AccountContainer.GetAccount(accId.Value) : null;
            var badge = acc != null ? AccountContainer.GetEquippedBadge(acc.Id) : null;
            _linkedAccVal.text = acc != null
                ? $"{acc.DisplayName}" + (badge != null ? $" <color={badge.ColorHex}>[{badge.Tag}]</color>" : string.Empty) + $"  <size=72%><color=#A6B5C9>{dot} Saves Cash & Trophies</color></size>"
                : "Unlinked (Guest) · Press [YELLOW] to link an Account";

            _speedVal.text = $"{prof.NoteSpeed:0.0} SPEED";
            _speedSub.text = $"Difficulty: {prof.CurrentDifficulty}";

            var hw = CustomContentManager.HighwayPresets.GetPresetById(prof.HighwayPreset);
            var cp = CustomContentManager.ColorProfiles.GetPresetById(prof.ColorProfile);
            _cosmeticsVal.text = hw != null ? hw.Name.Replace("[Shop] ", string.Empty) : "Default Highway";
            _cosmeticsSub.text = cp != null ? $"+ {cp.Name.Replace("[Shop] ", string.Empty)}" : "+ Default Gems";

            _statusVal.text = seated ? "CONNECTED" : "STANDBY";
            _statusSub.text = seated ? "Active in Couch Lineup" : "Press [BLUE] to seat";

            _inputHealthRow.DestroyChildren();
            if (prof.GameMode == GameMode.Vocals)
            {
                var devInfo = BindingsContainer.GetDeviceInfoForProfile(prof);
                int liveCount = devInfo?.Microphones.Count ?? 0;
                int savedCount = devInfo?.UnresolvedMicrophones.Count ?? 0;
                int connectedCount = MicrophoneWatcher.Connected.Count;
                _inputHealthTitle.text = $"VOCAL MICROPHONE ({liveCount} LIVE · {connectedCount} CONNECTED)";
                _quickBindMicBtn.gameObject.SetActive(true);

                if (devInfo != null && liveCount > 0)
                {
                    foreach (var mic in devInfo.Microphones.Take(3))
                    {
                        var chip = MaterialLayout.CreatePanel(_inputHealthRow, "BoundMic", MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.18f), radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.45f), borderThickness: 1, raycastTarget: true);
                        MaterialLayout.SetLayout(chip, width: 60f, flexW: 1f, flexH: 1f);
                        MaterialLayout.AddHLayout(chip, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
                        var t = MaterialLayout.CreateText(chip, $"BOUND: {mic.DisplayName}", 12.5f, MaterialTokens.EmeraldBright, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: false);
                        MaterialLayout.SetLayout(t, width: 0f, height: 18f, flexW: 1f, flexH: 0f, minW: 0f);
                        MaterialLayout.MakeInteractive(chip, OpenQuickVocalMicPicker);
                    }
                }
                else if (devInfo != null && savedCount > 0)
                {
                    string savedName = devInfo.UnresolvedMicrophones[0].Name;
                    var chip = MaterialLayout.CreatePanel(_inputHealthRow, "SavedMic", MaterialTokens.WithAlpha(MaterialTokens.Amber, 0.16f), radius: 8, raycastTarget: true);
                    MaterialLayout.SetLayout(chip, width: 60f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(chip, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
                    var t = MaterialLayout.CreateText(chip, $"SAVED (UNPLUGGED): {savedName} — CLICK TO REBIND", 12.5f, MaterialTokens.Gold, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: false);
                    MaterialLayout.SetLayout(t, width: 0f, height: 18f, flexW: 1f, flexH: 0f, minW: 0f);
                    MaterialLayout.MakeInteractive(chip, OpenQuickVocalMicPicker);
                }
                else
                {
                    var chip = MaterialLayout.CreatePanel(_inputHealthRow, "NoMic", MaterialTokens.BgTonal, radius: 8, raycastTarget: true);
                    MaterialLayout.SetLayout(chip, width: 60f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(chip, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
                    var t = MaterialLayout.CreateText(chip, "NO MICROPHONE BOUND — CLICK HERE TO PICK A MICROPHONE", 12.5f, MaterialTokens.TextSecondary, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: false);
                    MaterialLayout.SetLayout(t, width: 0f, height: 18f, flexW: 1f, flexH: 0f, minW: 0f);
                    MaterialLayout.MakeInteractive(chip, OpenQuickVocalMicPicker);
                }
            }
            else
            {
                _inputHealthTitle.text = "INPUT & HARDWARE CHANNELS";
                _quickBindMicBtn.gameObject.SetActive(false);

                string[] channels = prof.GameMode == GameMode.ProGuitar
                    ? new[] { "E · OK", "A · OK", "D · OK", "G · OK", "B · OK", "e · OK" }
                    : new[] { "GREEN", "RED", "YELLOW", "BLUE", "ORANGE", "STRUM" };
                foreach (var ch in channels)
                {
                    var chip = MaterialLayout.CreatePanel(_inputHealthRow, $"Ch_{ch}", MaterialTokens.BgTonal, radius: 8);
                    MaterialLayout.SetLayout(chip, width: 60f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddHLayout(chip, align: TextAnchor.MiddleCenter);
                    var t = MaterialLayout.CreateText(chip, ch, 12.5f, MaterialTokens.TextLight, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                    MaterialLayout.SetLayout(t, height: 18f, flexW: 0f, flexH: 0f);
                }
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
                ToastManager.ToastWarning("No microphones detected. Plug in a USB/audio interface mic and try again.");
                return;
            }

            var dialog = DialogManager.Instance.ShowList($"Bind Vocal Mic — {prof.Name}");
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

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta) => _profileSpine.MoveFocus(delta);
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
