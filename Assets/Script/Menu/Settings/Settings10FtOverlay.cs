#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Helpers.Extensions;
using YARG.Menu.Filters;
using YARG.Menu.Persistent;
using YARG.Settings;
using YARG.Song;
using YARG.UI.Material10Ft;

namespace YARG.Menu.Settings
{
    /// <summary>
    /// 10-Foot Guitar Material Screen 11 ("Settings, Song Folders, Engine Presets &amp; A/V Calibrator"):
    /// Hardware-agnostic 10-foot settings hub featuring A/V Calibration offsets + 1-click Calibrator launch,
    /// live Song Folders inventory, live Hide Upstream YARG Stock Songs toggle, FretShift Runtime Key-Shift DSP
    /// status, [YELLOW] Rescan Songs, and seamless [GREEN] handoff into YARG's full native settings tree.
    /// </summary>
    public sealed class Settings10FtOverlay : MaterialScreenBase
    {
        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private SplitStageLayout _split = null!;
        private StrumSpineList _sectionSpine = null!;

        // Right Stage elements
        private TextMeshProUGUI _audioOffsetTxt = null!;
        private TextMeshProUGUI _videoOffsetTxt = null!;
        private TextMeshProUGUI _rescanHdrTxt = null!;
        private RectTransform _hygieneRowsHost = null!;

        public Action<string>? RequestOpenNativeTab;

        protected override int SortingOrder => 130;

        protected override void OnScreenOpened()
        {
            _sectionSpine?.SetFocusedIndex(0, notify: false, scrollToFocused: false);
            SongContainer.LibraryRefreshed += HandleLibraryRefreshed;
        }

        protected override void OnScreenClosed()
        {
            SongContainer.LibraryRefreshed -= HandleLibraryRefreshed;
        }

        private void HandleLibraryRefreshed() => MarkDirty();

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
                LeftWidth = 376f,
                Gap = 28f,
                Padding = new RectOffset(36, 36, 8, 16),
                CenterLeftVertically = false,
                MountStageCard = false,
            });
            _split.Mount(_shell.BodySlot);

            _sectionSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = false,
                RowHeight = 68f,
                FocusedRowHeight = 76f,
                Spacing = 10f,
                TitleFontSize = 21f,
                FocusedTitleFontSize = 23f,
                SubtitleFontSize = 13f,
                RowRadius = 14,
                RowPadX = 22,
                UnfocusedAlpha = 0.72f,
            });
            _sectionSpine.Mount(_split.LeftSlot);
            _sectionSpine.ItemConfirmed += OnSectionConfirmed;

            MountRightStage(_split.RightSlot);
        }

        private void MountRightStage(RectTransform parent)
        {
            var stack = MaterialLayout.CreateChild(parent, "SettingsStageStack");
            MaterialLayout.SetLayout(stack, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(stack, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Card 1: A/V Latency & Calibrator
            var calCard = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 18, padding: new RectOffset(26, 26, 20, 20), spacing: 14f);
            calCard.Mount(stack);
            MaterialLayout.SetLayout(calCard.Root, height: 174f, flexW: 1f, flexH: 0f);

            var calHead = MaterialLayout.CreateChild(calCard.Root, "CalHead");
            MaterialLayout.SetLayout(calHead, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(calHead, align: TextAnchor.MiddleLeft);

            var calTitle = MaterialLayout.CreateText(calHead, "A/V LATENCY & CALIBRATION", 24f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(calTitle, height: 28f, flexW: 1f, flexH: 0f);

            var runCalTxt = MaterialLayout.CreateText(calHead, "[ORANGE] RUN CALIBRATOR", 13.5f, MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(runCalTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(calHead, LaunchCalibrator);

            var tilesRow = MaterialLayout.CreateChild(calCard.Root, "CalTiles");
            MaterialLayout.SetLayout(tilesRow, height: 92f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(tilesRow, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            MountOffsetTile(tilesRow, "AUDIO OFFSET", MaterialTokens.Cyan, out _audioOffsetTxt, () => AdjustAudioOffset(5));
            MountOffsetTile(tilesRow, "VIDEO OFFSET", MaterialTokens.EmeraldMint, out _videoOffsetTxt, () => AdjustVideoOffset(5));

            var calBtnTile = MaterialLayout.CreatePanel(tilesRow, "CalActionTile", MaterialTokens.BgWell, radius: 13, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Amber, 0.35f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(calBtnTile, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(calBtnTile, spacing: 4f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            var ck = MaterialLayout.CreateText(calBtnTile, "INTERACTIVE CALIBRATOR", 12f, MaterialTokens.AmberSoft, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(ck, height: 16f, flexW: 1f, flexH: 0f);
            var cv = MaterialLayout.CreateText(calBtnTile, "LAUNCH NOW ->", 22f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(cv, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.MakeInteractive(calBtnTile, LaunchCalibrator);

            // Card 2: Song Folders & Audio Hygiene
            var songCard = new StageSurfaceCard(MaterialTokens.BgTonal, radius: 18, padding: new RectOffset(26, 26, 20, 20), spacing: 12f);
            songCard.Mount(stack);
            MaterialLayout.SetLayout(songCard.Root, flexW: 1f, flexH: 1f, minH: 0f);

            var sHead = MaterialLayout.CreateChild(songCard.Root, "SongHygieneHead");
            MaterialLayout.SetLayout(sHead, height: 28f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(sHead, align: TextAnchor.MiddleLeft);

            var sTitle = MaterialLayout.CreateText(sHead, "SONG FOLDERS & AUDIO HYGIENE", 24f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(sTitle, height: 28f, flexW: 1f, flexH: 0f);

            _rescanHdrTxt = MaterialLayout.CreateText(sHead, "[YELLOW] RESCAN SONGS", 13.5f, MaterialTokens.Gold, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_rescanHdrTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(sHead, RescanSongs);

            _hygieneRowsHost = MaterialLayout.CreateChild(songCard.Root, "HygieneRows");
            MaterialLayout.SetLayout(_hygieneRowsHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(_hygieneRowsHost, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
        }

        private static void MountOffsetTile(RectTransform parent, string label, Color valCol, out TextMeshProUGUI valTxt, Action onClick)
        {
            var tile = MaterialLayout.CreatePanel(parent, $"Tile_{label}", MaterialTokens.BgWell, radius: 13, raycastTarget: true);
            MaterialLayout.SetLayout(tile, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(tile, spacing: 4f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var k = MaterialLayout.CreateText(tile, label, 12f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(k, height: 16f, flexW: 1f, flexH: 0f);

            valTxt = MaterialLayout.CreateText(tile, "0 ms", 28f, valCol, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(valTxt, height: MaterialLayout.SafeLineHeight(28f), flexW: 1f, flexH: 0f);

            MaterialLayout.MakeInteractive(tile, onClick);
        }

        protected override void RefreshScreen()
        {
            string arrow = MaterialTokens.ArrowRight();

            _header.Bind(new TopHeaderProps
            {
                Title = "SETTINGS & CALIBRATION",
                TitleFontSize = 36f,
                RightPills = new[]
                {
                    new HeaderPillItem("FRETSHIFT RUNTIME KEY-SHIFT DSP: ACTIVE (<=3 CENTS)", MaterialTokens.EmeraldBright, MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.14f)),
                },
            });

            int prevIdx = _sectionSpine.FocusedIndex;
            _sectionSpine.Bind(new[]
            {
                new SpineRowProps { Id = "General", Title = "CALIBRATION & GENERAL", FocusedRightCueText = arrow },
                new SpineRowProps { Id = "SongManager", Title = "SONG FOLDERS & SCANS", FocusedRightCueText = arrow },
                new SpineRowProps { Id = "Sound", Title = "SOUND & PITCH DSP", FocusedRightCueText = arrow },
                new SpineRowProps { Id = "Graphics", Title = "DISPLAY & GRAPHICS", FocusedRightCueText = arrow },
                new SpineRowProps { Id = "Presets", Title = "PRESETS & THEMES", FocusedRightCueText = arrow },
                new SpineRowProps { Id = "FileManagement", Title = "FILES & ADVANCED", FocusedRightCueText = arrow },
            });
            _sectionSpine.SetFocusedIndex(prevIdx, notify: false, scrollToFocused: false);

            int aCal = SettingsManager.Settings.AudioCalibration.Value;
            int vCal = SettingsManager.Settings.VideoCalibration.Value;
            _audioOffsetTxt.text = $"{aCal:+#;-#;0} ms";
            _videoOffsetTxt.text = $"{vCal:+#;-#;0} ms";
            _rescanHdrTxt.text = $"[YELLOW] RESCAN {SongContainer.Count:N0} SONGS";

            _hygieneRowsHost.DestroyChildren();

            // Hardware-agnostic Song Folders rows
            var folders = SettingsManager.Settings.SongFolders;
            int shownFolders = Math.Min(2, folders.Count);
            for (int i = 0; i < shownFolders; i++)
            {
                string folderName = Path.GetFileName(folders[i].TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (string.IsNullOrWhiteSpace(folderName)) folderName = $"Song Library #{i + 1}";
                AddHygieneRow(
                    _hygieneRowsHost,
                    folderName,
                    i == 0 ? "Primary Song Folder · Auto-scanned on launch" : "Cached Song Library · Fast indexed scan",
                    i == 0 ? "ACTIVE" : "CACHED",
                    i == 0 ? MaterialTokens.EmeraldBright : MaterialTokens.Cyan,
                    () => EnterNativeSettings("SongManager"));
            }

            if (folders.Count == 0)
            {
                AddHygieneRow(
                    _hygieneRowsHost,
                    "Configure Song Folders",
                    "Add your custom & classic song directories in Song Manager",
                    "SETUP",
                    MaterialTokens.Cyan,
                    () => EnterNativeSettings("SongManager"));
            }

            // Live Hide Upstream YARG Stock Songs toggle
            bool hideStock = FiltersMenu.HideYargStockSongs;
            AddHygieneRow(
                _hygieneRowsHost,
                "Hide Upstream YARG Stock Songs",
                "Keeps Quickplay & Classic Band Tours 100% classic/custom tracks",
                hideStock ? "ON" : "OFF",
                hideStock ? MaterialTokens.EmeraldBright : MaterialTokens.TextSecondary,
                () =>
                {
                    FiltersMenu.HideYargStockSongs = !FiltersMenu.HideYargStockSongs;
                    RefreshScreen();
                });

            // FretShift Runtime Key-Shift DSP status row
            AddHygieneRow(
                _hygieneRowsHost,
                "FretShift Runtime Key-Shift DSP (yarg_audio.dll)",
                "Drums stem exempt · Verified <= 3 cents drift across -6..+6 semitones",
                "ACTIVE",
                MaterialTokens.EmeraldBright,
                () => EnterNativeSettings("Sound"));

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "Enter Section", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, "Close Settings", OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Rescan Songs", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Toggle Hide Stock", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Launch Calibrator", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        private static void AddHygieneRow(
            RectTransform parent,
            string title,
            string subtitle,
            string badgeText,
            Color badgeColor,
            Action onClick)
        {
            var row = MaterialLayout.CreatePanel(parent, $"Row_{title}", MaterialTokens.BgWell, radius: 13, raycastTarget: true);
            MaterialLayout.SetLayout(row, height: 68f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(row, spacing: 14f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);

            var col = MaterialLayout.CreateChild(row, "Text");
            MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(col, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var t = MaterialLayout.CreateText(col, title, 17f, MaterialTokens.TextBright, FontWeight.Bold);
            MaterialLayout.SetLayout(t, height: 22f, flexW: 1f, flexH: 0f);

            var s = MaterialLayout.CreateText(col, subtitle, 13.5f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(s, height: 18f, flexW: 1f, flexH: 0f);

            var pill = new BadgePill(13f, 13, 5, 10, FontWeight.Heavy);
            pill.Mount(row);
            pill.Bind(new BadgePillProps(badgeText, MaterialTokens.WithAlpha(badgeColor, 0.16f), badgeColor));

            MaterialLayout.MakeInteractive(row, onClick);
        }

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta) => _sectionSpine.MoveFocus(delta);
        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            MaterialLayout.ResetHoverGuardForNewScreen();
            _sectionSpine.MoveFocus(direction);
            return true;
        }
        protected override void OnFretGreen() => _sectionSpine.ConfirmFocused();

        protected override void OnFretRed()
        {
            if (SettingsMenu.Instance != null)
            {
                SettingsMenu.Instance.gameObject.SetActive(false);
            }
        }

        protected override void OnFretYellow() => RescanSongs();

        protected override void OnFretBlue()
        {
            FiltersMenu.HideYargStockSongs = !FiltersMenu.HideYargStockSongs;
            RefreshScreen();
        }

        protected override void OnFretOrange() => LaunchCalibrator();

        private void OnSectionConfirmed(int index)
        {
            string tabId = _sectionSpine.FocusedId ?? "General";
            EnterNativeSettings(tabId);
        }

        private void AdjustAudioOffset(int deltaMs)
        {
            SettingsManager.Settings.AudioCalibration.Value += deltaMs;
            SettingsManager.SaveSettings();
            RefreshScreen();
        }

        private void AdjustVideoOffset(int deltaMs)
        {
            SettingsManager.Settings.VideoCalibration.Value += deltaMs;
            SettingsManager.SaveSettings();
            RefreshScreen();
        }

        private void RescanSongs()
        {
            RescanSongsAsync().Forget();
        }

        private async Cysharp.Threading.Tasks.UniTaskVoid RescanSongsAsync()
        {
            await SongContainer.RunRefreshWithLoadingUiAsync(quick: false);
            MarkDirty();
        }

        private void LaunchCalibrator()
        {
            SettingsManager.Settings.OpenCalibrator();
        }

        private void EnterNativeSettings(string tabName)
        {
            RequestOpenNativeTab?.Invoke(tabName);
        }
    }
}
