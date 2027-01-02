#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Assets.Script.Helpers;
using YARG.Core.Chart;
using YARG.Core.Song;
using YARG.Helpers;
using YARG.Helpers.Extensions;
using YARG.Menu.Persistent;
using YARG.Settings;
using YARG.Song;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    /// <summary>
    /// Full-screen Stage Noir V3 Song Failed screen mounted over <see cref="PauseMenuManager.Menu.FailPause"/>.
    /// Completely covers gameplay HUD elements with zero overlap, displays Song Title, Artist, % Complete,
    /// current Section Name, a clean SONG FAILED hero banner, and the 5 RB3-parity actions starting with
    /// post-fail free-play "Continue Song".
    /// </summary>
    public sealed class SongFailed10FtOverlay : MaterialScreenBase
    {
        private CancellationTokenSource? _albumCts;

        private SdfRoundedRawImage _songAlbumArt = null!;
        private TextMeshProUGUI _songTitleTxt = null!;
        private TextMeshProUGUI _songArtistTxt = null!;
        private TextMeshProUGUI _percentCompleteTxt = null!;
        private SdfRoundedImage _sectionChipBg = null!;
        private TextMeshProUGUI _sectionNameTxt = null!;
        private RectTransform _progressFillRt = null!;
        private TextMeshProUGUI _bannerSubtitleTxt = null!;
        private StrumSpineList _actionSpine = null!;
        private FretFooterDock _footer = null!;

        public PauseMenuManager? Manager { get; set; }
        public GameManager? GameplayManager { get; set; }

        protected override int SortingOrder => 144;
        protected override bool UseV3Native1080pCanvas => true;
        protected override bool UseOpaqueTransitionBackdrop => true;

        protected override void OnScreenOpened()
        {
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = new CancellationTokenSource();

            RefreshScreen(resetFocusToContinue: true);
        }

        protected override void OnScreenClosed()
        {
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = null;
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            // Full-screen opaque Stage Noir base surface guaranteeing 0% bleed from underlying Vocal HUD / Highway
            var bgRt = MaterialLayout.CreateChild(host, "OpaqueStageNoirBackdrop");
            MaterialLayout.Stretch(bgRt);
            var bgImg = bgRt.gameObject.AddComponent<Image>();
            bgImg.color = MaterialTokens.Surface;
            bgImg.raycastTarget = true;

            // Subtle warm crimson upper-center stage wash
            var glowSdf = MaterialLayout.CreateSdfSurface(
                host,
                "CrimsonAmbientWash",
                MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.08f),
                radius: 260f,
                raycastTarget: false);
            var glowRt = glowSdf.rectTransform;
            glowRt.anchorMin = new Vector2(0.5f, 0.68f);
            glowRt.anchorMax = new Vector2(0.5f, 0.68f);
            glowRt.pivot = new Vector2(0.5f, 0.5f);
            glowRt.sizeDelta = new Vector2(1280f, 520f);

            var stage = MaterialLayout.CreateChild(host, "SongFailedStage");
            MaterialLayout.Stretch(stage);
            MaterialLayout.AddVLayout(
                stage,
                spacing: 18f,
                padding: new RectOffset(220, 220, 56, 36),
                align: TextAnchor.UpperCenter,
                expandWidth: true,
                expandHeight: true);

            // 1. Top Song Identity + % Complete + Section Card
            var metaCard = MaterialLayout.CreateSdfSurface(
                stage,
                "SongMetaHeaderCard",
                MaterialTokens.SurfaceContainerLow,
                radius: 28f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1.2f).rectTransform;
            MaterialLayout.SetLayout(metaCard, height: 146f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(
                metaCard,
                spacing: 22f,
                padding: new RectOffset(24, 28, 20, 20),
                align: TextAnchor.MiddleLeft,
                expandWidth: true,
                expandHeight: true);

            _songAlbumArt = MaterialLayout.CreateSdfArt(
                metaCard,
                "AlbumArt",
                radius: 18f,
                texture: V3AssetCache.GetFallbackAlbumTexture(),
                shadowSoftness: 16f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.44f);
            MaterialLayout.SetLayout(_songAlbumArt, width: 104f, height: 104f, flexW: 0f, flexH: 0f);

            var titleCol = MaterialLayout.CreateChild(metaCard, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 1f, flexH: 1f, minW: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 6f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _songTitleTxt = MaterialLayout.CreateDisplayText(titleCol, "Song Title", 32f, MaterialTokens.OnSurface, FontWeight.Heavy);
            _songTitleTxt.overflowMode = TextOverflowModes.Ellipsis;
            _songTitleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            MaterialLayout.SetLayout(_songTitleTxt, height: 40f, flexW: 1f, flexH: 0f);

            _songArtistTxt = MaterialLayout.CreateText(titleCol, "Artist", 18f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
            _songArtistTxt.overflowMode = TextOverflowModes.Ellipsis;
            _songArtistTxt.textWrappingMode = TextWrappingModes.NoWrap;
            MaterialLayout.SetLayout(_songArtistTxt, height: 24f, flexW: 1f, flexH: 0f);

            // Progress track bar inside title column
            var progTrack = MaterialLayout.CreateSdfPill(titleCol, "FailProgressTrack", MaterialTokens.SurfaceContainerHighest).rectTransform;
            MaterialLayout.SetLayout(progTrack, height: 8f, flexW: 1f, flexH: 0f);
            var progFill = MaterialLayout.CreateSdfPill(progTrack, "FailProgressFill", MaterialTokens.ErrorWarmCrimson, raycastTarget: false);
            _progressFillRt = progFill.rectTransform;
            _progressFillRt.anchorMin = new Vector2(0f, 0f);
            _progressFillRt.anchorMax = new Vector2(0f, 1f);
            _progressFillRt.pivot = new Vector2(0f, 0.5f);
            _progressFillRt.anchoredPosition = Vector2.zero;
            _progressFillRt.sizeDelta = new Vector2(0f, 0f);

            // Right % Complete + Section Name Column
            var statsCol = MaterialLayout.CreateChild(metaCard, "ProgressStatsCol");
            MaterialLayout.SetLayout(statsCol, width: 290f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(statsCol, spacing: 8f, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

            _percentCompleteTxt = MaterialLayout.CreateDisplayText(
                statsCol,
                "0% COMPLETE",
                26f,
                MaterialTokens.OnSurface,
                FontWeight.Heavy,
                TextAlignmentOptions.MidlineRight,
                allowOverflow: true);
            MaterialLayout.SetLayout(_percentCompleteTxt, height: 34f, flexW: 0f, flexH: 0f);

            _sectionChipBg = MaterialLayout.CreateSdfPill(
                statsCol,
                "CurrentSectionPill",
                MaterialTokens.SurfaceContainerHigh,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.38f),
                borderThickness: 1.2f,
                raycastTarget: false);
            MaterialLayout.SetLayout(_sectionChipBg, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_sectionChipBg, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
            _sectionNameTxt = MaterialLayout.CreateDisplayText(
                _sectionChipBg.rectTransform,
                "VERSE 1",
                14.5f,
                MaterialTokens.Primary,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.SetLayout(_sectionNameTxt, height: 22f, flexW: 0f, flexH: 0f);

            // 2. Clean SONG FAILED Hero Banner
            var heroBanner = MaterialLayout.CreateSdfSurface(
                stage,
                "SongFailedHeroBanner",
                MaterialTokens.SurfaceContainer,
                radius: 26f,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.45f),
                borderThickness: 1.6f,
                shadowSoftness: 28f,
                shadowOffsetY: -10f,
                shadowAlpha: 0.48f).rectTransform;
            MaterialLayout.SetLayout(heroBanner, height: 122f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(
                heroBanner,
                spacing: 20f,
                padding: new RectOffset(30, 30, 18, 18),
                align: TextAnchor.MiddleLeft,
                expandWidth: false,
                expandHeight: false);

            var accentBar = MaterialLayout.CreateSdfPill(heroBanner, "CrimsonAccentBar", MaterialTokens.ErrorWarmCrimson, raycastTarget: false);
            MaterialLayout.SetLayout(accentBar, width: 7f, height: 74f, flexW: 0f, flexH: 0f);

            var heroTextCol = MaterialLayout.CreateChild(heroBanner, "HeroTextCol");
            MaterialLayout.SetLayout(heroTextCol, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(heroTextCol, spacing: 4f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var heroHeadline = MaterialLayout.CreateDisplayText(
                heroTextCol,
                "SONG FAILED",
                46f,
                MaterialTokens.ErrorWarmCrimson,
                FontWeight.Heavy,
                TextAlignmentOptions.MidlineLeft,
                allowOverflow: true);
            heroHeadline.characterSpacing = 2.0f;
            MaterialLayout.SetLayout(heroHeadline, height: 54f, flexW: 1f, flexH: 0f);

            _bannerSubtitleTxt = MaterialLayout.CreateText(
                heroTextCol,
                "Crowd meter drained - continue in free-play mode, restart, or jump into Practice Studio.",
                15.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium);
            MaterialLayout.SetLayout(_bannerSubtitleTxt, height: 22f, flexW: 1f, flexH: 0f);

            // 3. 5-Option Action Spine in Exact Required Order
            var spineWrap = MaterialLayout.CreateChild(stage, "ActionSpineWrap");
            MaterialLayout.SetLayout(spineWrap, width: 920f, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(spineWrap, spacing: 0f, align: TextAnchor.UpperCenter, expandWidth: true, expandHeight: false);

            _actionSpine = new StrumSpineList(new StrumSpineOptions
            {
                FocusStyle = SpineFocusStyle.SolidCyanPill,
                Scrollable = false,
                RowHeight = 64f,
                FocusedRowHeight = 74f,
                Spacing = 10f,
                TitleFontSize = 22f,
                FocusedTitleFontSize = 25f,
                SubtitleFontSize = 13.5f,
                RowRadius = 22,
                FocusedRowRadius = 26,
                RowPadX = 24,
                UnfocusedAlpha = 0.94f,
                UppercaseTitle = false,
                ShowFocusGoldArrowCta = false,
            });
            _actionSpine.Mount(spineWrap);
            _actionSpine.ItemConfirmed += OnActionRowConfirmed;

            MaterialLayout.CreateSpacer(stage, flexH: true);

            // 4. Canonical 5-Fret Footer Legend
            _footer = new FretFooterDock(height: 52f, padX: 8, transparent: true);
            _footer.Mount(stage);
        }

        protected override void RefreshScreen()
        {
            RefreshScreen(resetFocusToContinue: false);
        }

        public void RefreshScreen(bool resetFocusToContinue)
        {
            SongEntry? song = GameplayManager?.Song ?? GlobalVariables.State.CurrentSong;
            if (song != null)
            {
                _songTitleTxt.text = song.Name.Original ?? "Unknown Song";
                _songArtistTxt.text = song.Artist.Original ?? string.Empty;
                if (_albumCts != null)
                {
                    _songAlbumArt.LoadAlbumCover(song, _albumCts.Token, 1f, V3AssetCache.GetFallbackAlbumTexture());
                }
            }
            else
            {
                _songTitleTxt.text = "Unknown Song";
                _songArtistTxt.text = string.Empty;
            }

            double songLen = GameplayManager != null ? GameplayManager.SongLength : 0.0;
            double failTime = GameplayManager != null ? Math.Clamp(GameplayManager.SongTime, 0.0, Math.Max(0.0, songLen)) : 0.0;
            float progress01 = songLen > 0.001 ? Mathf.Clamp01((float) (failTime / songLen)) : 0f;
            int pctComplete = Mathf.Clamp(Mathf.FloorToInt(progress01 * 100f), 0, 99);
            _percentCompleteTxt.text = $"{pctComplete}% COMPLETE";

            Canvas.ForceUpdateCanvases();
            float trackWidth = _progressFillRt.parent is RectTransform prt && prt.rect.width > 1f ? prt.rect.width : 640f;
            _progressFillRt.sizeDelta = new Vector2(trackWidth * progress01, 0f);

            string sectionName = ResolveCurrentSectionLabel(GameplayManager);
            if (!string.IsNullOrEmpty(sectionName))
            {
                _sectionChipBg.gameObject.SetActive(true);
                _sectionNameTxt.text = sectionName;
            }
            else
            {
                _sectionChipBg.gameObject.SetActive(false);
            }

            bool isOnline = YARG.Online.OnlineSessionManager.IsOnline;
            bool isOnlineClient = YARG.Online.OnlineSessionManager.IsClient;
            bool forcingFail = TourSessionManager.IsActiveGigForcingFail;
            bool noFailLocked = isOnline || forcingFail;
            bool isNoFailOn = SettingsManager.Settings != null && SettingsManager.Settings.NoFail.Value != NoFailMode.Off;

            _bannerSubtitleTxt.text = forcingFail
                ? "Active No Safety Net gig - use Restart to retry the gig, or Continue Song to finish in unranked free-play."
                : "Crowd meter drained - continue in free-play mode, restart, or jump into Practice Studio.";

            int prevIdx = resetFocusToContinue ? 0 : Mathf.Clamp(_actionSpine.FocusedIndex, 0, 4);

            var rows = new List<SpineRowProps>(5)
            {
                new()
                {
                    Id = "continue_song",
                    IconName = "play_arrow",
                    Title = "Continue Song",
                    Subtitle = isOnline
                        ? "Disabled in Online Co-Op - Host can Restart or exit to lobby"
                        : "Finish the song in free-play (no score gained, score box hidden, timer visible)",
                    IsLockedRow = isOnline,
                },
                new()
                {
                    Id = "restart",
                    IconName = "replay",
                    Title = "Restart",
                    Subtitle = isOnlineClient
                        ? "Only the Online Host can restart the band"
                        : "Start the song over from the beginning",
                    IsLockedRow = isOnlineClient,
                },
                new()
                {
                    Id = "practice",
                    IconName = "school",
                    Title = "Practice",
                    Subtitle = isOnline
                        ? "Disabled during Online Co-Op"
                        : "Open Practice Studio to isolate and drill sections",
                    IsLockedRow = isOnline,
                },
                new()
                {
                    Id = "no_fail_toggle",
                    IconName = "shield",
                    Title = "No-Fail Mode",
                    Subtitle = forcingFail
                        ? "Locked Off during No Safety Net Tour Gigs"
                        : (isOnline ? "Locked during Online Co-Op" : "Applies on Restart and future songs"),
                    RightCueText = isNoFailOn ? "ON" : "OFF",
                    FocusedRightCueText = isNoFailOn ? "ON" : "OFF",
                    RightCueColor = isNoFailOn ? MaterialTokens.OnPrimary : MaterialTokens.OnSurfaceVariant,
                    RightCueBg = isNoFailOn ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHighest,
                    IsLockedRow = noFailLocked,
                },
                new()
                {
                    Id = "back_to_library",
                    IconName = "library_music",
                    Title = "Back to Music Library",
                    Subtitle = TourSessionManager.HasActiveGig
                        ? "Exit gameplay and forfeit active Tour Gig"
                        : "Exit gameplay and return to your music library",
                },
            };

            _actionSpine.Bind(rows);
            _actionSpine.SetFocusedIndex(prevIdx, notify: false, scrollToFocused: false);

            _footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Select", OnFretGreen),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Restart", () => TriggerActionById("restart")),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Practice", () => TriggerActionById("practice")),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        private static string ResolveCurrentSectionLabel(GameManager? gm)
        {
            var sections = gm?.Chart?.Sections;
            if (sections == null || sections.Count == 0 || gm == null)
            {
                return string.Empty;
            }

            double failTime = gm.SongTime;
            Section chosen = sections[0];
            for (int i = sections.Count - 1; i >= 0; i--)
            {
                if (failTime >= sections[i].Time)
                {
                    chosen = sections[i];
                    break;
                }
            }

            string parsed = PracticeSectionHelper.ParseSectionName(chosen.Name);
            return string.IsNullOrWhiteSpace(parsed) ? string.Empty : parsed.Trim().ToUpperInvariant();
        }

        protected override void OnNavigateVertical(int delta) => _actionSpine.MoveFocus(delta);

        protected override void OnNavigateHorizontal(int delta)
        {
            if (_actionSpine.FocusedId == "no_fail_toggle")
            {
                TogglePersistentNoFailMode();
            }
        }

        protected override void OnFretGreen() => _actionSpine.ConfirmFocused();
        protected override void OnFretYellow() => TriggerActionById("restart");
        protected override void OnFretOrange() => TriggerActionById("practice");

        private void OnActionRowConfirmed(int index)
        {
            TriggerActionById(_actionSpine.FocusedId);
        }

        private void TriggerActionById(string? id)
        {
            switch (id)
            {
                case "continue_song":
                    HandleContinueSong();
                    break;
                case "restart":
                    HandleRestart();
                    break;
                case "practice":
                    HandlePractice();
                    break;
                case "no_fail_toggle":
                    TogglePersistentNoFailMode();
                    break;
                case "back_to_library":
                    HandleBackToLibrary();
                    break;
            }
        }

        private void HandleContinueSong()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                ToastManager.ToastWarning("Mid-song Continue is disabled in Online Co-Op - use Restart or Back to Music Library.");
                return;
            }

            if (GameplayManager == null)
            {
                return;
            }

            if (TourSessionManager.HasActiveGig)
            {
                TourDialogs.ShowForfeitGigConfirmation(() => GameplayManager.ContinueSongAfterFail());
                return;
            }

            GameplayManager.ContinueSongAfterFail();
        }

        private void HandleRestart()
        {
            Manager?.Restart();
        }

        private void HandlePractice()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                ToastManager.ToastWarning("Practice Mode is disabled during Online Co-Op.");
                return;
            }

            if (TourSessionManager.HasActiveGig)
            {
                TourDialogs.ShowForfeitGigConfirmation(() =>
                {
                    TourSessionManager.AbortActiveGig("Entered Practice Mode from Song Failed screen.");
                    Playlists.Setlist.EndShow();
                    GlobalVariables.State.IsPractice = true;
                    GlobalVariables.State.SavedInputTime = null;
                    Manager?.Restart();
                });
                return;
            }

            GlobalVariables.State.IsPractice = true;
            GlobalVariables.State.SavedInputTime = null;
            Manager?.Restart();
        }

        private void TogglePersistentNoFailMode()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                ToastManager.ToastWarning("No-Fail Mode cannot be changed mid-song in Online Co-Op.");
                return;
            }

            if (TourSessionManager.IsActiveGigForcingFail)
            {
                ToastManager.ToastWarning("No-Fail Mode is locked Off during a No Safety Net Tour Gig.");
                return;
            }

            if (SettingsManager.Settings == null)
            {
                return;
            }

            bool currentlyOn = SettingsManager.Settings.NoFail.Value != NoFailMode.Off;
            SettingsManager.Settings.NoFail.Value = currentlyOn ? NoFailMode.Off : NoFailMode.On;
            SettingsManager.SaveSettings();
            RefreshScreen(resetFocusToContinue: false);
        }

        private void HandleBackToLibrary()
        {
            if (TourSessionManager.HasActiveGig)
            {
                TourDialogs.ShowForfeitGigConfirmation(() => Manager?.Quit());
                return;
            }

            Manager?.Quit();
        }
    }
}
