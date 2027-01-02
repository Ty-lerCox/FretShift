#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Chart.RealGuitar;
using YARG.Core.Game;
using YARG.Core.Song;
using YARG.Helpers.Extensions;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Playlists;
using YARG.Settings;
using YARG.Song;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Menu.DifficultySelect
{
    /// <summary>
    /// FretShift AAA UI v3 Screen V3-09 ("Pre-Song Lobby &amp; Capo Setup"):
    /// 4-column 1-click difficulty ready flow with SDF-rounded album art header, Keep Original Capo
    /// default, opt-in Smart Capo Auto-Drop M3 toggle switch, 1-click Vocalist Auto-Fit, Guide Vocals
    /// quick toggle, Start Song Now Studio Gold CTA, and canonical 5-Fret Guitar legend.
    /// </summary>
    public class DifficultySelectMenu : MaterialScreenBase
    {
        private const float MIN_SPEED_PERCENT = 10f;
        private const float MAX_SPEED_PERCENT = 5000f;
        private const float DEFAULT_SPEED_PERCENT = 100f;
        private static readonly float[] SPEED_STEPS = { 1.0f, 0.90f, 0.80f, 0.75f, 1.10f };

        private static float _songSpeed = 1f;
        private static readonly LiveVocalMixerState _lobbyVocalMixer = new();
        private static readonly Dictionary<string, SongVocalPitchProfile> _vocalProfileCache = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _vocalProfileLoading = new(StringComparer.OrdinalIgnoreCase);

        // Legacy serialized fields preserved intact so scene prefab bindings never break
        [SerializeField] private TextMeshProUGUI? _subHeader;
        [SerializeField] private DifficultyRing? _difficultyRing;
        [SerializeField] private TMP_InputField? _speedInput;
        [SerializeField] private TextMeshProUGUI? _loadingPhrase;
        [Space]
        [SerializeField] private TextMeshProUGUI? _songTitleText;
        [SerializeField] private TextMeshProUGUI? _artistText;
        [SerializeField] private Image? _sourceIcon;
        [Space]
        [SerializeField] private TextMeshProUGUI? _headerText;

        private readonly HashSet<Guid> _sittingOutProfileIds = new();
        private readonly HashSet<Guid> _unchartedProfileIds = new();
        private List<YargPlayer> _humanPlayers = new();
        private int _focusedSeatIndex;
        private int _currentTranspose;
        private string _lastAutoResolvedSongHash = string.Empty;
        private Guid? _pendingDiffPulseProfileId;
        private CancellationTokenSource? _albumCts;
        private HashWrapper? _loadedAlbumHash;

        private bool IsSeatSittingOut(Guid profileId) =>
            _sittingOutProfileIds.Contains(profileId) || _unchartedProfileIds.Contains(profileId);

        private MaterialScreenShell _shell = null!;

        // Top Song & Capo Banner
        private SdfRoundedRawImage _songAlbumArt = null!;
        private TextMeshProUGUI _bannerKickerTxt = null!;
        private TextMeshProUGUI _bannerTitleTxt = null!;
        private TextMeshProUGUI _bannerSubTxt = null!;

        private TextMeshProUGUI _keyCapoLabelTxt = null!;
        private TextMeshProUGUI _keyCapoValTxt = null!;
        private TextMeshProUGUI _keyCapoNoteTxt = null!;

        private TextMeshProUGUI _vocalFitValTxt = null!;
        private TextMeshProUGUI _vocalFitSubTxt = null!;

        // Dual Vocals (V3-DV-02): Duet Key Shift & Range Fit Pitch Ruler Bar (mounted below SongBanner when 2 vocalists active)
        private RectTransform _duetRangeBar = null!;
        private TextMeshProUGUI _duetStatusTxt = null!;
        private RectTransform _duetFitBothBtn = null!;
        private SdfRoundedImage _duetFitBothImg = null!;
        private TextMeshProUGUI _duetFitBothTxt = null!;
        private RectTransform _duetFitS1Btn = null!;
        private TextMeshProUGUI _duetFitS1Txt = null!;
        private RectTransform _duetFitS2Btn = null!;
        private TextMeshProUGUI _duetFitS2Txt = null!;
        private TextMeshProUGUI _duetS1LegendTxt = null!;
        private TextMeshProUGUI _duetS2LegendTxt = null!;
        private TextMeshProUGUI _duetMelodyLblTxt = null!;
        private RectTransform _duetMelodySpanRt = null!;
        private RectTransform _duetS1BracketRt = null!;
        private RectTransform _duetS2BracketRt = null!;

        private TextMeshProUGUI _smartCapoSubTxt = null!;
        private RectTransform _smartCapoSwitchHost = null!;
        private RealGuitarCapoStripWidget _capoNeckStrip = null!;
        private RectTransform _firstTimeCapoLabBanner = null!;

        // Responsive Seat Columns Strip (stretches evenly for <=4 seats, scrolls horizontally for 5+)
        private ScrollRect _columnsScroll = null!;
        private RectTransform _columnsHost = null!;
        private ContentSizeFitter _columnsCsf = null!;
        private HorizontalLayoutGroup _columnsLayout = null!;

        // Bottom Launch Bar
        private TextMeshProUGUI _launchReadyTxt = null!;
        private BadgePill _guideVocalsPill = null!;
        private BadgePill _speedPill = null!;
        private FretActionButton _startSongBtn = null!;

        private static bool _userExplicitlyToggledVocalModeInSession;

        protected override int SortingOrder => 115;
        protected override MenuManager.Menu? AutoConfigureMenuType => MenuManager.Menu.DifficultySelect;
        protected override bool UseV3Native1080pCanvas => true;

        protected override void OnScreenOpened()
        {
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = new CancellationTokenSource();
            _loadedAlbumHash = null;

            _sittingOutProfileIds.Clear();
            _unchartedProfileIds.Clear();
            _lastAutoResolvedSongHash = string.Empty;
            _focusedSeatIndex = 0;

            var song = GlobalVariables.State.CurrentSong;
            if (YARG.Online.OnlineSessionManager.IsClient &&
                YARG.Online.OnlineSessionManager.CurrentSongState is { HasSong: true } cs)
            {
                _currentTranspose = cs.TransposeSemitones;
                _songSpeed = cs.SongSpeed;
            }
            else
            {
                _currentTranspose = song != null ? YARG.Online.OnlineSessionManager.GetActiveTransposeOrDefault(song) : 0;
            }

            if (SettingsManager.Settings != null)
            {
                _lobbyVocalMixer.SyncFromCurrent(SettingsManager.Settings.VocalsVolume.Value);
            }

            AutoResolveSeatsForSong(song);
            if (song != null)
            {
                EnsureVocalProfileLoadedAsync(song).Forget();
                if (YARG.Online.OnlineSessionManager.IsHost)
                {
                    YARG.Online.OnlineSessionManager.NotifyHostSelectedSong(
                        song,
                        _songSpeed,
                        _currentTranspose,
                        (byte) YARG.Settings.SettingsManager.Settings.NoFail.Value,
                        YARG.Tour.TourSessionManager.HasActiveGig);
                }
            }

            YARG.Online.OnlineSessionManager.SetLocalActivity(YARG.Core.Networking.Protocol.OnlinePeerActivity.InDifficultySelect);
            YARG.Online.OnlineSessionManager.SessionStateChanged += OnOnlineSessionStateChanged;
        }

        private void AutoResolveSeatsForSong(SongEntry? song)
        {
            _unchartedProfileIds.Clear();
            _lastAutoResolvedSongHash = song != null ? song.Hash.ToString() : string.Empty;
            if (song == null)
            {
                return;
            }

            bool anyMutated = false;
            int activeRemoteVocals = YARG.Online.OnlineSessionManager.IsOnline
                ? YARG.Online.OnlineSessionManager.GetRemoteSeats().Count(YARG.Core.Networking.Session.OnlineHostController.IsVocalSeat)
                : 0;
            int activeLocalVocals = 0;

            foreach (var p in PlayerContainer.Players)
            {
                bool hasChartedPart = LobbyInstrumentResolver.AutoResolveProfileForSong(
                    song,
                    p.Profile,
                    out _,
                    out bool mutated);

                if (mutated)
                {
                    anyMutated = true;
                }

                if (!hasChartedPart)
                {
                    _unchartedProfileIds.Add(p.Profile.Id);
                    continue;
                }

                if (DualVocalsRules.IsVocalMode(p.Profile.GameMode) && !_sittingOutProfileIds.Contains(p.Profile.Id))
                {
                    if (activeRemoteVocals + activeLocalVocals >= DualVocalsRules.MAX_SIMULTANEOUS_VOCALISTS)
                    {
                        _sittingOutProfileIds.Add(p.Profile.Id);
                    }
                    else
                    {
                        activeLocalVocals++;
                    }
                }
            }

            // When 2 vocalists are seated on a harmony-charted song and the player has not explicitly
            // switched to Unison in this session, default both vocal seats to HARMONY VOCALS so players
            // upgrading from older Solo-default saves automatically get multi-part Harmonies.
            if (song.HasInstrument(Instrument.Harmony) &&
                (activeRemoteVocals + activeLocalVocals) >= 2 &&
                !_userExplicitlyToggledVocalModeInSession)
            {
                foreach (var p in PlayerContainer.Players)
                {
                    if (!DualVocalsRules.IsVocalMode(p.Profile.GameMode))
                    {
                        continue;
                    }

                    if (p.Profile.PartyVocalsChartPreference != PartyVocalsChartPreference.Harmony)
                    {
                        p.Profile.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                        anyMutated = true;
                    }
                }
            }

            if (anyMutated)
            {
                PlayerContainer.SaveProfiles();
                if (YARG.Online.OnlineSessionManager.IsOnline)
                {
                    YARG.Online.OnlineSessionManager.SyncLocalSeatsToSession();
                }
            }
        }

        protected override void OnScreenClosed()
        {
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = null;

            YARG.Online.OnlineSessionManager.SessionStateChanged -= OnOnlineSessionStateChanged;
            if (MenuManager.Instance?.Overshell != null)
            {
                MenuManager.Instance.Overshell.CloseStrip();
            }
        }

        private void OnOnlineSessionStateChanged()
        {
            if (YARG.Online.OnlineSessionManager.IsClient &&
                YARG.Online.OnlineSessionManager.CurrentSongState is { HasSong: true } cs)
            {
                _currentTranspose = cs.TransposeSemitones;
                _songSpeed = cs.SongSpeed;
                if (SongContainer.SongsByHash.TryGetValue(cs.SongHash, out var list) && list.Count > 0 &&
                    (GlobalVariables.State.CurrentSong == null || !GlobalVariables.State.CurrentSong.Hash.Equals(list[0].Hash)))
                {
                    GlobalVariables.State.SetPlaybackSong(list[0]);
                }
            }

            MarkDirty();
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 14f,
                ShowSubBar = false,
                FooterHeight = 56f,
                HorizontalPadding = 64f,
                BackdropTexture = V3AssetCache.GetQuickplayStudioBackdrop(),
                BackdropAlpha = 0.24f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.05f,
            });
            _shell.Mount(host);

            MaterialLayout.AddVLayout(
                _shell.BodySlot,
                spacing: 14f,
                padding: new RectOffset(64, 64, 16, 12),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            BuildSongAndCapoBanner(_shell.BodySlot);
            BuildDuetVocalRangeBar(_shell.BodySlot);
            BuildFirstTimeCapoLabInvite(_shell.BodySlot);

            _capoNeckStrip = new RealGuitarCapoStripWidget(compact: false);
            _capoNeckStrip.Mount(_shell.BodySlot);
            _capoNeckStrip.SetVisible(false);

            var scrollRt = MaterialLayout.CreateChild(_shell.BodySlot, "SeatColumnsScroll");
            MaterialLayout.SetLayout(scrollRt, flexW: 1f, flexH: 1f, minH: 0f);
            var scrollImg = scrollRt.gameObject.AddComponent<Image>();
            scrollImg.color = Color.clear;
            scrollImg.raycastTarget = true;

            var viewport = MaterialLayout.CreateChild(scrollRt, "Viewport");
            MaterialLayout.Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;

            _columnsHost = MaterialLayout.CreateChild(viewport, "SeatColumnsGrid");
            _columnsHost.anchorMin = new Vector2(0f, 0f);
            _columnsHost.anchorMax = new Vector2(1f, 1f);
            _columnsHost.pivot = new Vector2(0f, 0.5f);
            _columnsHost.offsetMin = Vector2.zero;
            _columnsHost.offsetMax = Vector2.zero;
            _columnsLayout = MaterialLayout.AddHLayout(_columnsHost, spacing: 18f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);
            _columnsCsf = _columnsHost.gameObject.AddComponent<ContentSizeFitter>();
            _columnsCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            _columnsCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            _columnsScroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            _columnsScroll.viewport = viewport;
            _columnsScroll.content = _columnsHost;
            _columnsScroll.horizontal = false;
            _columnsScroll.vertical = false;
            _columnsScroll.movementType = ScrollRect.MovementType.Clamped;
            _columnsScroll.scrollSensitivity = 36f;

            BuildBottomLaunchBar(_shell.BodySlot);
        }

        private void BuildSongAndCapoBanner(RectTransform parent)
        {
            var banner = MaterialLayout.CreateSdfSurface(
                parent,
                "SongBanner",
                MaterialTokens.SurfaceContainerLow,
                radius: 32f,
                shadowSoftness: 24f,
                shadowOffsetY: -10f,
                shadowAlpha: 0.40f).rectTransform;
            MaterialLayout.SetLayout(banner, height: 132f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(banner, spacing: 18f, padding: new RectOffset(24, 26, 18, 18), align: TextAnchor.MiddleLeft);

            // Circular Back Button
            var backBtn = MaterialLayout.CreateSdfPill(banner, "BackBtn", MaterialTokens.SurfaceContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(backBtn, width: 48f, height: 48f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(backBtn, align: TextAnchor.MiddleCenter);
            if (MaterialLayout.CreateIcon(backBtn, "arrow_back", 22f, MaterialTokens.OnSurface) == null)
            {
                var arr = MaterialLayout.CreateDisplayText(backBtn, MaterialTokens.ArrowLeft(), 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(arr, width: 24f, height: 24f);
            }
            MaterialLayout.MakeInteractive(backBtn, OnFretRed);

            // 88x88 SDF Album Cover
            _songAlbumArt = MaterialLayout.CreateSdfArt(
                banner,
                "AlbumCover",
                radius: 20f,
                texture: V3AssetCache.GetFallbackAlbumTexture(),
                shadowSoftness: 16f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.45f);
            MaterialLayout.SetLayout(_songAlbumArt, width: 88f, height: 88f, flexW: 0f, flexH: 0f);

            // Song Title & Metadata
            var songCol = MaterialLayout.CreateChild(banner, "SongTitleCol");
            MaterialLayout.SetLayout(songCol, flexW: 1f, flexH: 0f, minW: 260f);
            MaterialLayout.AddVLayout(songCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _bannerKickerTxt = MaterialLayout.CreateText(songCol, "Pre-Song Lobby · One-Click Difficulty Ready", 13f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _bannerKickerTxt.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(_bannerKickerTxt, height: 18f, flexW: 1f, flexH: 0f);

            _bannerTitleTxt = MaterialLayout.CreateDisplayText(songCol, "Pre-Song Lobby", 34f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_bannerTitleTxt, height: MaterialLayout.SafeLineHeight(34f), flexW: 1f, flexH: 0f);

            _bannerSubTxt = MaterialLayout.CreateText(songCol, string.Empty, 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_bannerSubTxt, height: 22f, flexW: 1f, flexH: 0f);

            // Right Tile 1: Key & Capo Stepper
            var keyCard = MaterialLayout.CreateSdfSurface(banner, "KeyCapoCard", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(keyCard, width: 342f, height: 92f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(keyCard, spacing: 10f, padding: new RectOffset(14, 14, 10, 10), align: TextAnchor.MiddleLeft);

            var minusBtn = MaterialLayout.CreateSdfPill(keyCard, "KeyMinus", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(minusBtn, width: 34f, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(minusBtn, align: TextAnchor.MiddleCenter);
            var mTxt = MaterialLayout.CreateDisplayText(minusBtn, "-", 20f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(mTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(minusBtn, () => StepTranspose(-1));

            var keyCenter = MaterialLayout.CreateChild(keyCard, "KeyCenter");
            MaterialLayout.SetLayout(keyCenter, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(keyCenter, spacing: 2f, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);
            MaterialLayout.MakeInteractive(keyCenter, () => StepTranspose(1));

            _keyCapoLabelTxt = MaterialLayout.CreateText(keyCenter, "Key & Capo", 12f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_keyCapoLabelTxt, height: 16f, flexW: 1f, flexH: 0f);

            _keyCapoValTxt = MaterialLayout.CreateDisplayText(keyCenter, "Original Key · 0 st", 18.5f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center);
            MaterialLayout.SetLayout(_keyCapoValTxt, height: 24f, flexW: 1f, flexH: 0f);

            _keyCapoNoteTxt = MaterialLayout.CreateText(keyCenter, "Drums unshifted", 12f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.Center);
            MaterialLayout.SetLayout(_keyCapoNoteTxt, height: 16f, flexW: 1f, flexH: 0f);

            var plusBtn = MaterialLayout.CreateSdfPill(keyCard, "KeyPlus", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(plusBtn, width: 34f, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusBtn, align: TextAnchor.MiddleCenter);
            var pTxt = MaterialLayout.CreateDisplayText(plusBtn, "+", 20f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(pTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(plusBtn, () => StepTranspose(1));

            // Right Tile 2: Vocalist Auto-Fit 1-Click Card
            var voxCard = MaterialLayout.CreateSdfSurface(banner, "VocalFitCard", MaterialTokens.SurfaceContainer, radius: 22f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(voxCard, width: 236f, height: 92f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(voxCard, spacing: 3f, padding: new RectOffset(16, 16, 12, 12), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            var voxLbl = MaterialLayout.CreateText(voxCard, "Vocal Range Fit", 12f, MaterialTokens.StageSage, FontWeight.Bold, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(voxLbl, height: 16f, flexW: 1f, flexH: 0f);
            _vocalFitValTxt = MaterialLayout.CreateDisplayText(voxCard, "Auto-Fit Voice", 18f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(_vocalFitValTxt, height: 24f, flexW: 1f, flexH: 0f);
            _vocalFitSubTxt = MaterialLayout.CreateText(voxCard, "Click to fit C3 to D4", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_vocalFitSubTxt, height: 17f, flexW: 1f, flexH: 0f);
            MaterialLayout.MakeInteractive(voxCard, ApplyVocalAutoFit);

            // Right Tile 3: Smart Capo Auto-Drop M3 Switch Pill
            var scCard = MaterialLayout.CreateSdfSurface(banner, "SmartCapoPill", MaterialTokens.SurfaceContainer, radius: 22f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(scCard, width: 292f, height: 92f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(scCard, spacing: 12f, padding: new RectOffset(18, 16, 12, 12), align: TextAnchor.MiddleLeft);

            var scCol = MaterialLayout.CreateChild(scCard, "ScText");
            MaterialLayout.SetLayout(scCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(scCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            var scTitle = MaterialLayout.CreateText(scCol, "Move Physical Capo", 14.5f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(scTitle, height: 20f, flexW: 1f, flexH: 0f);
            _smartCapoSubTxt = MaterialLayout.CreateText(scCol, "Off · Keep Capo (Drop Pedal)", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_smartCapoSubTxt, height: 17f, flexW: 1f, flexH: 0f);

            _smartCapoSwitchHost = MaterialLayout.CreateChild(scCard, "SwitchHost");
            MaterialLayout.SetLayout(_smartCapoSwitchHost, width: 58f, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_smartCapoSwitchHost, align: TextAnchor.MiddleRight);
            MaterialLayout.MakeInteractive(scCard, ToggleLobbySmartCapoMode);
        }

        private void BuildDuetVocalRangeBar(RectTransform parent)
        {
            _duetRangeBar = MaterialLayout.CreateSdfSurface(
                parent,
                "DuetVocalRangeBar",
                MaterialTokens.SurfaceContainerLow,
                radius: 26f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f,
                shadowSoftness: 18f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.30f).rectTransform;
            MaterialLayout.SetLayout(_duetRangeBar, height: 96f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_duetRangeBar, spacing: 6f, padding: new RectOffset(20, 20, 9, 9), expandWidth: true, expandHeight: false);

            // Top Row: Title + Live Duet Summary + 1-Click Fit Pills (Fit Both, Fit Singer 1, Fit Singer 2, - / +)
            var topRow = MaterialLayout.CreateChild(_duetRangeBar, "DuetTopRow");
            MaterialLayout.SetLayout(topRow, height: 32f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(topRow, "mic", 18f, MaterialTokens.GetVocalistAccent(0));
            var kicker = MaterialLayout.CreateText(topRow, "DUET RANGE FIT", 12.5f, MaterialTokens.Primary, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            kicker.characterSpacing = 0.9f;
            MaterialLayout.SetLayout(kicker, height: 18f, flexW: 0f, flexH: 0f);

            _duetStatusTxt = MaterialLayout.CreateText(topRow, "Analyzing duet pitch brackets...", 13.5f, MaterialTokens.OnSurface, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_duetStatusTxt, height: 20f, flexW: 1f, flexH: 0f);

            _duetFitBothImg = MaterialLayout.CreateSdfPill(topRow, "FitBothBtn", MaterialTokens.Primary, raycastTarget: true);
            _duetFitBothBtn = _duetFitBothImg.rectTransform;
            MaterialLayout.SetLayout(_duetFitBothBtn, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_duetFitBothBtn, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
            _duetFitBothTxt = MaterialLayout.CreateText(_duetFitBothBtn, "Fit Both", 12.8f, MaterialTokens.OnPrimary, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_duetFitBothTxt, height: 18f);
            MaterialLayout.MakeInteractive(_duetFitBothBtn, () => ApplyDuetTargetFit(targetSingerOrdinal: -1));

            Color s1Accent = MaterialTokens.GetVocalistAccent(0);
            Color s1Container = MaterialTokens.GetVocalistContainer(0);
            Color s2Accent = MaterialTokens.GetVocalistAccent(1);
            Color s2Container = MaterialTokens.GetVocalistContainer(1);

            var s1Pill = MaterialLayout.CreateSdfPill(
                topRow,
                "FitSinger1Btn",
                s1Container,
                borderColor: MaterialTokens.WithAlpha(s1Accent, 0.65f),
                borderThickness: 1.2f,
                raycastTarget: true);
            _duetFitS1Btn = s1Pill.rectTransform;
            MaterialLayout.SetLayout(_duetFitS1Btn, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_duetFitS1Btn, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _duetFitS1Txt = MaterialLayout.CreateText(_duetFitS1Btn, "Fit Singer 1", 12.5f, s1Accent, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_duetFitS1Txt, height: 18f);
            MaterialLayout.MakeInteractive(_duetFitS1Btn, () => ApplyDuetTargetFit(targetSingerOrdinal: 0));

            var s2Pill = MaterialLayout.CreateSdfPill(
                topRow,
                "FitSinger2Btn",
                s2Container,
                borderColor: MaterialTokens.WithAlpha(s2Accent, 0.65f),
                borderThickness: 1.2f,
                raycastTarget: true);
            _duetFitS2Btn = s2Pill.rectTransform;
            MaterialLayout.SetLayout(_duetFitS2Btn, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_duetFitS2Btn, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _duetFitS2Txt = MaterialLayout.CreateText(_duetFitS2Btn, "Fit Singer 2", 12.5f, s2Accent, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_duetFitS2Txt, height: 18f);
            MaterialLayout.MakeInteractive(_duetFitS2Btn, () => ApplyDuetTargetFit(targetSingerOrdinal: 1));

            var minusMini = MaterialLayout.CreateSdfPill(topRow, "DuetKeyMinus", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(minusMini, width: 32f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(minusMini, align: TextAnchor.MiddleCenter);
            MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(minusMini, "-", 18f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true), flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(minusMini, () => StepTranspose(-1));

            var plusMini = MaterialLayout.CreateSdfPill(topRow, "DuetKeyPlus", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(plusMini, width: 32f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusMini, align: TextAnchor.MiddleCenter);
            MaterialLayout.SetLayout(MaterialLayout.CreateDisplayText(plusMini, "+", 18f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true), flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(plusMini, () => StepTranspose(1));

            // Bottom Row: Singer 1 Teal Legend + Visual Pitch Ruler (Melody + Teal Bracket + Gold Bracket) + Singer 2 Gold Legend
            var rulerRow = MaterialLayout.CreateChild(_duetRangeBar, "DuetRulerRow");
            MaterialLayout.SetLayout(rulerRow, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(rulerRow, spacing: 14f, align: TextAnchor.MiddleLeft);

            var s1Legend = MaterialLayout.CreateSdfPill(rulerRow, "S1Legend", s1Container).rectTransform;
            MaterialLayout.SetLayout(s1Legend, width: 224f, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(s1Legend, spacing: 7f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateStatusDot(s1Legend, s1Accent, size: 8f);
            _duetS1LegendTxt = MaterialLayout.CreateText(s1Legend, "Singer 1", 12f, s1Accent, FontWeight.Bold);
            MaterialLayout.SetLayout(_duetS1LegendTxt, height: 16f, flexW: 1f, flexH: 0f);

            var rulerTrack = MaterialLayout.CreateSdfSurface(
                rulerRow,
                "PitchRulerTrack",
                MaterialTokens.SurfaceContainer,
                radius: 14f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(rulerTrack, height: 34f, flexW: 1f, flexH: 0f);

            // Octave guide labels along the [C2=36 .. C6=84] pitch ruler
            (int Midi, string Note)[] ticks =
            {
                (36, "C2"),
                (48, "C3"),
                (60, "C4"),
                (72, "C5"),
                (84, "C6"),
            };
            foreach (var (m, lbl) in ticks)
            {
                float xNorm = Mathf.InverseLerp(36f, 84f, m);
                var tickLbl = MaterialLayout.CreateText(rulerTrack, lbl, 10f, MaterialTokens.WithAlpha(MaterialTokens.OnSurfaceMuted, 0.72f), FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
                var trt = tickLbl.rectTransform;
                trt.anchorMin = new Vector2(xNorm, 0f);
                trt.anchorMax = new Vector2(xNorm, 0f);
                trt.pivot = new Vector2(0.5f, 0f);
                trt.sizeDelta = new Vector2(26f, 12f);
                trt.anchoredPosition = new Vector2(Mathf.Approximately(xNorm, 0f) ? 14f : (Mathf.Approximately(xNorm, 1f) ? -14f : 0f), 1f);
            }

            // Song Melody Span Bar (middle band)
            _duetMelodySpanRt = MaterialLayout.CreateSdfPill(
                rulerTrack,
                "SongMelodySpan",
                MaterialTokens.WithAlpha(MaterialTokens.FocusSurface, 0.24f),
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.FocusSurface, 0.55f),
                borderThickness: 1f).rectTransform;
            _duetMelodySpanRt.anchorMin = new Vector2(0.25f, 0.24f);
            _duetMelodySpanRt.anchorMax = new Vector2(0.55f, 0.76f);
            _duetMelodySpanRt.offsetMin = Vector2.zero;
            _duetMelodySpanRt.offsetMax = Vector2.zero;
            _duetMelodyLblTxt = MaterialLayout.CreateText(_duetMelodySpanRt, "Melody", 10.5f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.Stretch(_duetMelodyLblTxt.rectTransform);

            // Singer 1 Comfort Bracket (top Teal bar)
            _duetS1BracketRt = MaterialLayout.CreateSdfPill(rulerTrack, "Singer1Bracket", MaterialTokens.WithAlpha(s1Accent, 0.90f)).rectTransform;
            _duetS1BracketRt.anchorMin = new Vector2(0.25f, 0.76f);
            _duetS1BracketRt.anchorMax = new Vector2(0.55f, 0.94f);
            _duetS1BracketRt.offsetMin = Vector2.zero;
            _duetS1BracketRt.offsetMax = Vector2.zero;

            // Singer 2 Comfort Bracket (bottom Gold bar)
            _duetS2BracketRt = MaterialLayout.CreateSdfPill(rulerTrack, "Singer2Bracket", MaterialTokens.WithAlpha(s2Accent, 0.90f)).rectTransform;
            _duetS2BracketRt.anchorMin = new Vector2(0.30f, 0.06f);
            _duetS2BracketRt.anchorMax = new Vector2(0.65f, 0.24f);
            _duetS2BracketRt.offsetMin = Vector2.zero;
            _duetS2BracketRt.offsetMax = Vector2.zero;

            var s2Legend = MaterialLayout.CreateSdfPill(rulerRow, "S2Legend", s2Container).rectTransform;
            MaterialLayout.SetLayout(s2Legend, width: 224f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(s2Legend, spacing: 7f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateStatusDot(s2Legend, s2Accent, size: 8f);
            _duetS2LegendTxt = MaterialLayout.CreateText(s2Legend, "Singer 2", 12f, s2Accent, FontWeight.Bold);
            MaterialLayout.SetLayout(_duetS2LegendTxt, height: 16f, flexW: 1f, flexH: 0f);

            _duetRangeBar.gameObject.SetActive(false);
        }

        private void BuildFirstTimeCapoLabInvite(RectTransform parent)
        {
            _firstTimeCapoLabBanner = MaterialLayout.CreateSdfSurface(
                parent,
                "FirstTimeCapoLabInvite",
                MaterialTokens.PrimaryContainer,
                radius: 22f,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1.5f).rectTransform;
            MaterialLayout.SetLayout(_firstTimeCapoLabBanner, height: 56f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_firstTimeCapoLabBanner, spacing: 14f, padding: new RectOffset(20, 18, 8, 8), align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(_firstTimeCapoLabBanner, "school", 20f, MaterialTokens.Primary);
            var txt = MaterialLayout.CreateText(
                _firstTimeCapoLabBanner,
                "<b>New to Real Guitar?</b> Take the 60-second interactive Setup, Capo Intonation & Drop-Pedal Lab before your first song.",
                14f,
                MaterialTokens.OnPrimaryContainer,
                FontWeight.Medium);
            txt.richText = true;
            MaterialLayout.SetLayout(txt, height: 22f, flexW: 1f, flexH: 0f);

            var startBtn = MaterialLayout.CreateSdfPill(_firstTimeCapoLabBanner, "StartLabInviteBtn", MaterialTokens.Primary, raycastTarget: true);
            MaterialLayout.SetLayout(startBtn, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(startBtn, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);
            var stTxt = MaterialLayout.CreateText(startBtn.rectTransform, "Start 60s Capo Lab", 13.5f, MaterialTokens.OnPrimary, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(stTxt, height: 20f);
            MaterialLayout.MakeInteractive(startBtn.rectTransform, () => RealGuitarCapoLab10FtOverlay.Show(4, _currentTranspose, RefreshScreen));

            var dismissBtn = MaterialLayout.CreateSdfPill(_firstTimeCapoLabBanner, "DismissLabInviteBtn", MaterialTokens.SurfaceContainer, raycastTarget: true);
            MaterialLayout.SetLayout(dismissBtn, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(dismissBtn, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var dmTxt = MaterialLayout.CreateText(dismissBtn.rectTransform, "Dismiss", 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(dmTxt, height: 18f);
            MaterialLayout.MakeInteractive(dismissBtn.rectTransform, () =>
            {
                if (SettingsManager.Settings != null)
                {
                    SettingsManager.Settings.RealGuitarCapoLabSeen.Value = true;
                    SettingsManager.SaveSettings();
                }
                RefreshScreen();
            });
            _firstTimeCapoLabBanner.gameObject.SetActive(false);
        }

        private void BuildBottomLaunchBar(RectTransform parent)
        {
            var bar = MaterialLayout.CreateSdfSurface(parent, "LaunchBar", MaterialTokens.SurfaceContainerLow, radius: 28f).rectTransform;
            MaterialLayout.SetLayout(bar, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(bar, spacing: 16f, padding: new RectOffset(26, 26, 12, 12), align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(bar, "graphic_eq", 26f, MaterialTokens.Primary);

            _launchReadyTxt = MaterialLayout.CreateText(bar, string.Empty, 16f, MaterialTokens.OnSurface, FontWeight.Medium);
            MaterialLayout.SetLayout(_launchReadyTxt, height: 26f, flexW: 1f, flexH: 0f);

            _guideVocalsPill = new BadgePill(13.5f, 16, 8, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            _guideVocalsPill.Mount(bar);
            MaterialLayout.MakeInteractive(_guideVocalsPill.Root, CycleLobbyGuideVocals);

            _speedPill = new BadgePill(13.5f, 16, 8, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            _speedPill.Mount(bar);
            MaterialLayout.MakeInteractive(_speedPill.Root, CycleSongSpeed);

            _startSongBtn = new FretActionButton(height: 58f, fontSize: 22f, padX: 34, expandWidth: false);
            _startSongBtn.Mount(bar);
            _startSongBtn.Bind(new FretActionButtonProps("Start Song Now", FretButtonVariant.PrimaryCyan, null, LoadGameplay, "play_arrow"));
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            var song = GlobalVariables.State.CurrentSong;
            string songHash = song != null ? song.Hash.ToString() : string.Empty;
            if (!string.Equals(songHash, _lastAutoResolvedSongHash, StringComparison.Ordinal))
            {
                AutoResolveSeatsForSong(song);
            }

            _humanPlayers = PlayerContainer.Players.ToList();
            if (_humanPlayers.Count > 0)
            {
                _focusedSeatIndex = Mathf.Clamp(_focusedSeatIndex, 0, _humanPlayers.Count - 1);
            }

            int readyCount = _humanPlayers.Count(p => !IsSeatSittingOut(p.Profile.Id));
            var remoteSeats = YARG.Online.OnlineSessionManager.IsOnline
                ? YARG.Online.OnlineSessionManager.GetRemoteSeats()
                : new List<YARG.Core.Networking.Protocol.NetSeatDescriptor>();
            int totalSeatsReady = readyCount + remoteSeats.Count(s => s.IsReady);
            int totalSeatsCount = Math.Max(1, _humanPlayers.Count + remoteSeats.Count);

            // Album Art & Song Banner
            if (song != null)
            {
                if (!_loadedAlbumHash.HasValue || !_loadedAlbumHash.Value.Equals(song.Hash))
                {
                    _loadedAlbumHash = song.Hash;
                    var fallback = V3AssetCache.GetFallbackAlbumTexture();
                    _songAlbumArt.texture = fallback;
                    if (_albumCts != null)
                    {
                        _songAlbumArt.LoadAlbumCover(song, _albumCts.Token, 1f, fallback);
                    }
                    _shell.SetAmbientWashColor(V3AssetCache.ResolveAmbientTint(fallback, song.Name.Original.GetHashCode()), 0.16f);
                }

                int validYear = song.YearAsNumber > 0 && song.YearAsNumber < 3000 ? song.YearAsNumber : 0;
                string yearPart = validYear > 0 ? $" ({validYear})" : string.Empty;
                string sessionMode = YARG.Online.OnlineSessionManager.IsOnline
                    ? "Online Band Session"
                    : YARG.Tour.TourSessionManager.HasActiveGig
                        ? "Active Tour Gig"
                        : GlobalVariables.State.IsPractice
                            ? "Practice Studio"
                            : "Quickplay Session";

                _bannerKickerTxt.text = $"Pre-Song Lobby {dot} One-Click Difficulty Ready";
                _bannerTitleTxt.text = song.Name.Original;
                _bannerSubTxt.text = $"{song.Artist.Original}{yearPart} {dot} {TimeSpan.FromSeconds(song.SongLengthSeconds):m\\:ss} {dot} {sessionMode}";
            }
            else
            {
                _bannerTitleTxt.text = "Pre-Song Lobby";
                _bannerSubTxt.text = "Select difficulty and press Start Song Now";
            }

            BindTransposeAndCapoBanner(song, dot);
            BindSeatColumns(song, dot);

            // Launch Bar
            float guideVocVol = SettingsManager.Settings?.VocalsVolume?.Value ?? 1f;
            bool guideMuted = LiveVocalMixerState.IsMuted(guideVocVol);
            _guideVocalsPill.Bind(new BadgePillProps(
                LiveVocalMixerState.FormatGuideVocalsPill(guideVocVol),
                guideMuted ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainer,
                guideMuted ? MaterialTokens.OnPrimaryContainer : MaterialTokens.StageSage));

            int spdPct = Mathf.RoundToInt(_songSpeed * 100f);
            bool ranked = spdPct >= 100 && !GlobalVariables.State.IsPractice;
            _speedPill.Bind(new BadgePillProps(
                ranked ? $"Speed {spdPct}% Ranked" : $"Speed {spdPct}% Practice",
                ranked ? MaterialTokens.SurfaceContainer : MaterialTokens.PrimaryContainer,
                ranked ? MaterialTokens.OnSurface : MaterialTokens.OnPrimaryContainer));

            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                _launchReadyTxt.text = $"<b>{totalSeatsReady} of {totalSeatsCount} Bandmates Ready</b>  <color=#B8B2A8>{dot} Waiting for Online Host to start the song</color>";
                _startSongBtn.Bind(new FretActionButtonProps(
                    YARG.Online.OnlineSessionManager.LocalReady ? "Ready (Waiting for Host)" : "Toggle Ready",
                    YARG.Online.OnlineSessionManager.LocalReady ? FretButtonVariant.SecondaryTonal : FretButtonVariant.PrimaryCyan,
                    null,
                    () => YARG.Online.OnlineSessionManager.ToggleLocalReady()));
            }
            else
            {
                _launchReadyTxt.text = $"<b>{totalSeatsReady} of {totalSeatsCount} Bandmates Ready</b>  <color=#B8B2A8>{dot} Last-played difficulties remembered {dot} Green Fret launches immediately</color>";
                _startSongBtn.Bind(new FretActionButtonProps("Start Song Now", FretButtonVariant.PrimaryCyan, null, LoadGameplay, "play_arrow"));
            }

            string backLabel = YARG.Tour.TourSessionManager.HasStartedGigSetlist
                ? "Forfeit Gig"
                : YARG.Tour.TourSessionManager.HasActiveGig
                    ? "Cancel Gig"
                    : "Change Song";

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Start Song", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, backLabel, OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Adjust Key Shift", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Song Speed", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Sit Out Song", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = "Click any Player name to pass the instrument in 1 click",
            });
        }

        private void BindTransposeAndCapoBanner(SongEntry? song, string dot)
        {
            bool keepStandard = SettingsManager.Settings?.RealGuitarKeepStandardTuning?.Value ?? true;
            bool smartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            bool relFrets = SettingsManager.Settings?.RealGuitarCapoRelativeFrets?.Value ?? false;
            bool hasSeatedRg = _humanPlayers.Any(p => p.Profile.GameMode == GameMode.ProGuitar);
            bool labSeen = SettingsManager.Settings?.RealGuitarCapoLabSeen?.Value ?? false;
            _firstTimeCapoLabBanner.gameObject.SetActive(hasSeatedRg && !labSeen);

            _smartCapoSwitchHost.DestroyChildren();
            MaterialLayout.CreateSdfSwitch(_smartCapoSwitchHost, "SmartCapoSwitch", smartCapo, ToggleLobbySmartCapoMode);
            _smartCapoSubTxt.text = smartCapo ? "On · Slide or Remove Capo" : "Off · Keep Capo (Drop Pedal)";

            string shiftPart = _currentTranspose == 0 ? "0 st" : $"{_currentTranspose:+#;-#;0} st";
            var link = song?.TryLoadRealGuitarLink();
            if (link != null)
            {
                RealGuitarArrangement? arr = null;
                try
                {
                    if (System.IO.File.Exists(link.SourcePath))
                    {
                        var allArrs = RealGuitarArrangementFile.Load(link.SourcePath);
                        string? targetName = !string.IsNullOrEmpty(link.Guitar) ? link.Guitar : link.Rhythm;
                        if (!string.IsNullOrEmpty(targetName))
                        {
                            arr = RealGuitarLink.FindArrangement(allArrs, targetName!);
                        }
                        arr ??= allArrs.FirstOrDefault();
                    }
                }
                catch
                {
                    arr = null;
                }

                var plan = RealGuitarTranspose.ComputeForArrangement(arr, _currentTranspose, keepStandard, smartCapo);
                _keyCapoLabelTxt.text = smartCapo ? "Key & Move Capo" : "Key & Drop Pedal (Default)";
                _keyCapoValTxt.text = $"{plan.FormatPhysicalCapoAction()} {dot} {shiftPart}";
                _keyCapoNoteTxt.text = plan.FormatDropPedalSummary();

                _capoNeckStrip.SetVisible(true);
                int labCapo = plan.OriginalCapo > 0 ? plan.OriginalCapo : 4;
                _capoNeckStrip.Bind(
                    plan,
                    relFrets,
                    activeTrimCents: 0.0,
                    onOpenCapoLab: () => RealGuitarCapoLab10FtOverlay.Show(labCapo, _currentTranspose, RefreshScreen));
            }
            else
            {
                _keyCapoLabelTxt.text = YARG.Online.OnlineSessionManager.IsClient ? "Host Key Shift" : "Runtime Key Shift";
                _keyCapoValTxt.text = _currentTranspose == 0
                    ? $"Original Key {dot} 0 st"
                    : $"Key Shift {dot} {shiftPart}";
                _keyCapoNoteTxt.text = $"Pitch DSP Active {dot} Drums unshifted";

                if (hasSeatedRg)
                {
                    var fallbackPlan = RealGuitarTranspose.Compute(0, 0, _currentTranspose, keepStandard, smartCapo);
                    _capoNeckStrip.SetVisible(true);
                    _capoNeckStrip.Bind(
                        fallbackPlan,
                        relFrets,
                        activeTrimCents: 0.0,
                        onOpenCapoLab: () => RealGuitarCapoLab10FtOverlay.Show(4, _currentTranspose, RefreshScreen));
                }
                else
                {
                    _capoNeckStrip.SetVisible(false);
                }
            }

            bool hasVocals = song != null && (song.HasInstrument(Instrument.Vocals) || song.HasInstrument(Instrument.Harmony));
            BindVocalAutoFitTile(song, hasVocals, dot);
        }

        private void BindSeatColumns(SongEntry? song, string dot)
        {
            _columnsHost.DestroyChildren();

            if (_humanPlayers.Count == 0)
            {
                _columnsScroll.horizontal = false;
                _columnsCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                _columnsHost.anchorMin = Vector2.zero;
                _columnsHost.anchorMax = Vector2.one;
                _columnsHost.offsetMin = Vector2.zero;
                _columnsHost.offsetMax = Vector2.zero;
                _columnsLayout.childForceExpandWidth = true;

                var empty = MaterialLayout.CreateSdfSurface(_columnsHost, "NoSeatedPlayers", MaterialTokens.SurfaceContainerLow, radius: 32f).rectTransform;
                MaterialLayout.SetLayout(empty, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(empty, spacing: 16f, padding: new RectOffset(48, 48, 40, 40), align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);

                MaterialLayout.CreateDisplayText(empty, "No Instruments Seated Yet", 34f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.CreateText(empty, "Open the Stage Dock or Instruments & Audio to seat a controller before launching.", 17f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.Center, wrap: true);

                var joinBtn = new FretActionButton(height: 58f, fontSize: 21f, padX: 30);
                joinBtn.Mount(empty);
                joinBtn.Bind(new FretActionButtonProps("Open Instruments & Audio", FretButtonVariant.PrimaryCyan, null, () => MenuManager.Instance.PushMenu(MenuManager.Menu.ProfileList)));

                if (!YARG.Tour.TourSessionManager.HasActiveGig && !YARG.Online.OnlineSessionManager.IsOnline)
                {
                    var botBtn = new FretActionButton(height: 48f, fontSize: 17f, padX: 24);
                    botBtn.Mount(empty);
                    botBtn.Bind(new FretActionButtonProps("Preview with Bot Assist (Autoplay)", FretButtonVariant.SecondaryTonal, null, () =>
                    {
                        var botRig = InstrumentRigService.CreateAndLinkRig(
                            "Bot Assist Preview",
                            GameMode.FiveFretGuitar,
                            accountId: null,
                            seatImmediately: false);
                        botRig.IsBot = true;
                        if (song != null)
                        {
                            LobbyInstrumentResolver.AutoResolveProfileForSong(song, botRig, out _, out _);
                        }
                        PlayerContainer.SaveProfiles();
                        InstrumentRigService.SeatRig(botRig);
                        RefreshScreen();
                    }, "smart_toy"));
                }
                return;
            }

            int remoteCount = YARG.Online.OnlineSessionManager.IsOnline
                ? YARG.Online.OnlineSessionManager.GetRemoteSeats().Count
                : 0;
            bool scrollHorizontally = (_humanPlayers.Count + remoteCount) > 4;
            _columnsScroll.horizontal = scrollHorizontally;
            _columnsCsf.horizontalFit = scrollHorizontally ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            _columnsLayout.childForceExpandWidth = !scrollHorizontally;
            if (scrollHorizontally)
            {
                _columnsHost.anchorMin = new Vector2(0f, 0f);
                _columnsHost.anchorMax = new Vector2(0f, 1f);
                _columnsHost.pivot = new Vector2(0f, 0.5f);
                _columnsHost.offsetMin = Vector2.zero;
                _columnsHost.offsetMax = Vector2.zero;
            }
            else
            {
                _columnsHost.anchorMin = Vector2.zero;
                _columnsHost.anchorMax = Vector2.one;
                _columnsHost.pivot = new Vector2(0.5f, 0.5f);
                _columnsHost.offsetMin = Vector2.zero;
                _columnsHost.offsetMax = Vector2.zero;
            }

            var standardDiffs = new (Difficulty Diff, string Label, string Sub)[]
            {
                (Difficulty.Expert, "Expert", "Full Chart"),
                (Difficulty.Hard, "Hard", "5-Fret"),
                (Difficulty.Medium, "Medium", "Balanced"),
                (Difficulty.Easy, "Easy", "Relaxed"),
            };
            var proGuitarDiffs = new (Difficulty Diff, string Label, string Sub)[]
            {
                (Difficulty.Expert, "Expert (All 22 Frets)", "Full Tab"),
                (Difficulty.Hard, "Hard", "Simplified Solos"),
                (Difficulty.Medium, "Medium", "Core Chords"),
                (Difficulty.Easy, "Easy", "Root Notes"),
            };

            int renderedCols = 0;
            var activeLobbyVocalists = ResolveActiveLobbyVocalists();
            bool isDuetLobby = activeLobbyVocalists.Count >= 2;
            string songKeyForSeats = song != null ? song.Hash.ToString() : string.Empty;
            _vocalProfileCache.TryGetValue(songKeyForSeats, out var cachedPitchProfForSeats);

            for (int i = 0; i < _humanPlayers.Count; i++)
            {
                renderedCols++;
                var player = _humanPlayers[i];
                var profile = player.Profile;
                var account = AccountContainer.GetActiveAccount(profile.Id);
                var badge = account != null ? AccountContainer.GetEquippedBadge(account.Id) : null;
                bool isFocusedCol = i == _focusedSeatIndex;
                bool isUncharted = _unchartedProfileIds.Contains(profile.Id);
                bool sittingOut = IsSeatSittingOut(profile.Id);
                bool isVocalSeat = DualVocalsRules.IsVocalMode(profile.GameMode) || DualVocalsRules.IsVocalInstrument(profile.CurrentInstrument);
                int duetVocalOrdinal = -1;
                if (isDuetLobby && isVocalSeat && !sittingOut)
                {
                    duetVocalOrdinal = activeLobbyVocalists.FindIndex(v => v.LocalProfileId == profile.Id);
                }

                var canonicalParts = LobbyInstrumentResolver.GetCanonicalChartedParts(song, profile.GameMode);
                bool canSwitchParts = !isUncharted &&
                    (profile.IsBot
                        ? LobbyInstrumentResolver.GetAllChartedBotPreviewTargets(song).Count > 1
                        : canonicalParts.Count > 1);

                Color? ringCol = duetVocalOrdinal >= 0
                    ? MaterialTokens.WithAlpha(MaterialTokens.GetVocalistAccent(duetVocalOrdinal), isFocusedCol ? 0.85f : 0.58f)
                    : isFocusedCol
                        ? MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.50f)
                        : !sittingOut
                            ? MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.34f)
                            : null;

                var colCard = MaterialLayout.CreateSdfSurface(
                    _columnsHost,
                    $"SeatCol_{i}",
                    isFocusedCol ? MaterialTokens.SurfaceContainer : MaterialTokens.SurfaceContainerLow,
                    radius: 32f,
                    borderColor: ringCol,
                    borderThickness: isFocusedCol ? 2f : (ringCol.HasValue ? 1.5f : 0f),
                    shadowSoftness: isFocusedCol ? 28f : 16f,
                    shadowOffsetY: -10f,
                    shadowAlpha: isFocusedCol ? 0.45f : 0.25f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(colCard, width: scrollHorizontally ? 416f : 100f, flexW: scrollHorizontally ? 0f : 1f, flexH: 1f, minW: scrollHorizontally ? 416f : 0f);
                var cg = colCard.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = sittingOut ? 0.58f : 1f;

                bool compactSeat = isDuetLobby;
                MaterialLayout.AddVLayout(
                    colCard,
                    spacing: compactSeat ? 7f : 10f,
                    padding: compactSeat ? new RectOffset(22, 22, 16, 14) : new RectOffset(24, 24, 22, 20),
                    align: TextAnchor.UpperLeft,
                    expandWidth: true,
                    expandHeight: false);

                // Top Row: Avatar + Ready Pill
                var topRow = MaterialLayout.CreateChild(colCard, "TopRow");
                MaterialLayout.SetLayout(topRow, height: compactSeat ? 46f : 52f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(topRow, spacing: 10f, align: TextAnchor.MiddleLeft);

                string seatDisplayName = account?.DisplayName ?? profile.Name;
                string init = !string.IsNullOrWhiteSpace(seatDisplayName) ? seatDisplayName.Trim()[..1].ToUpperInvariant() : "P";
                Color avatarBg = duetVocalOrdinal >= 0
                    ? MaterialTokens.GetVocalistContainer(duetVocalOrdinal)
                    : (isFocusedCol ? MaterialTokens.Primary : (!sittingOut ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh));
                Color avatarFg = duetVocalOrdinal >= 0
                    ? MaterialTokens.GetVocalistAccent(duetVocalOrdinal)
                    : (isFocusedCol ? MaterialTokens.OnPrimary : (!sittingOut ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant));
                var av = MaterialLayout.CreateSdfSurface(
                    topRow,
                    "Avatar",
                    avatarBg,
                    radius: 18f).rectTransform;
                MaterialLayout.SetLayout(av, width: 52f, height: 52f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
                var avTxt = MaterialLayout.CreateDisplayText(
                    av,
                    init,
                    23f,
                    avatarFg,
                    FontWeight.Heavy,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(avTxt, flexW: 1f, flexH: 1f);

                MaterialLayout.CreateSpacer(topRow, flexW: true);

                var statusPill = new BadgePill(13f, 14, 6, MaterialTokens.RadiusFullPill, FontWeight.Bold);
                statusPill.Mount(topRow);
                string statusText = isUncharted ? "Not Charted" : sittingOut ? "Sitting Out" : "Ready";
                statusPill.Bind(new BadgePillProps(
                    statusText,
                    sittingOut ? MaterialTokens.PrimaryContainer : MaterialTokens.TertiaryContainer,
                    sittingOut ? MaterialTokens.OnPrimaryContainer : MaterialTokens.StageSage));

                // Hardware Rig Top Strip (always-visible connection status + 1-click Bot Assist toggle)
                var rigStatus = InstrumentRigService.BuildRigStatus(profile);
                bool rigAlert = !profile.IsBot && rigStatus.ConnectionState == RigConnectionState.SeatedDisconnected;
                var rigStrip = MaterialLayout.CreateSdfPill(
                    colCard,
                    "RigStatusStrip",
                    profile.IsBot
                        ? MaterialTokens.PrimaryContainer
                        : (rigAlert ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.16f) : MaterialTokens.SurfaceContainer),
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(rigStrip, height: 28f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(rigStrip, spacing: 8f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);
                MaterialLayout.CreateStatusDot(
                    rigStrip,
                    profile.IsBot ? MaterialTokens.Primary : (rigAlert ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.StageSage),
                    size: 8f);
                string rigStripLabel = profile.IsBot
                    ? $"Bot Assist (Autoplay) {dot} Any Instrument"
                    : (rigAlert ? $"{rigStatus.RigName} {dot} Unplugged!" : rigStatus.RigName);
                var rigTxt = MaterialLayout.CreateText(
                    rigStrip,
                    rigStripLabel,
                    12f,
                    profile.IsBot ? MaterialTokens.Primary : (rigAlert ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.OnSurfaceVariant),
                    FontWeight.Bold);
                MaterialLayout.SetLayout(rigTxt, height: 16f, flexW: 1f, flexH: 0f);
                var capturedProfForBotToggle = profile;
                MaterialLayout.MakeInteractive(rigStrip, () =>
                {
                    if (YARG.Online.OnlineSessionManager.IsOnline)
                    {
                        ToastManager.ToastWarning("Bot Assist cannot be toggled during Online Co-Op.");
                        return;
                    }
                    capturedProfForBotToggle.IsBot = !capturedProfForBotToggle.IsBot;
                    if (capturedProfForBotToggle.IsBot && song != null)
                    {
                        LobbyInstrumentResolver.AutoResolveProfileForSong(song, capturedProfForBotToggle, out _, out _);
                    }
                    PlayerContainer.SaveProfiles();
                    ToastManager.ToastInformation(capturedProfForBotToggle.IsBot
                        ? "Bot Assist (Autoplay) ON - click Switch Part to preview any instrument"
                        : "Bot Assist OFF");
                    RefreshScreen();
                });

                // 1-Click Pass-the-Instrument Player Switcher Pill
                string nameLine = rigStatus.IsExplicitGuest
                    ? "Guest"
                    : (badge != null ? $"{seatDisplayName} [{badge.Tag}]" : seatDisplayName);
                var playerSwapPill = MaterialLayout.CreateSdfPill(
                    colCard,
                    "PlayerSwapPill",
                    MaterialTokens.SurfaceContainerHigh,
                    borderColor: isFocusedCol ? MaterialTokens.PrimarySubtleRing : MaterialTokens.OutlineVariant,
                    borderThickness: 1f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(playerSwapPill, height: 46f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(playerSwapPill, spacing: 8f, padding: new RectOffset(14, 12, 0, 0), align: TextAnchor.MiddleLeft);
                var nm = MaterialLayout.CreateDisplayText(playerSwapPill, nameLine, 22f, MaterialTokens.OnSurface, FontWeight.Heavy);
                MaterialLayout.SetLayout(nm, height: 28f, flexW: 1f, flexH: 0f);
                var swapTag = MaterialLayout.CreateText(playerSwapPill, "Swap", 12.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(swapTag, height: 18f, flexW: 0f, flexH: 0f);
                var capturedProfForSwap = profile;
                MaterialLayout.MakeInteractive(playerSwapPill, () =>
                {
                    AccountDialogs.ShowSwapPlayerForRigDialog(capturedProfForSwap, () =>
                    {
                        _sittingOutProfileIds.Remove(capturedProfForSwap.Id);
                        RefreshScreen();
                    });
                });

                string partLabel = isUncharted
                    ? $"No {profile.GameMode} Part"
                    : LobbyInstrumentResolver.FormatSeatPartLabel(song, profile);
                var partRow = MaterialLayout.CreateSdfPill(
                    colCard,
                    "PartSwitcherPill",
                    canSwitchParts ? MaterialTokens.SurfaceContainerHigh : Color.clear,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(partRow, height: 30f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(partRow, spacing: 6f, padding: new RectOffset(canSwitchParts ? 12 : 2, 10, 0, 0), align: TextAnchor.MiddleLeft);

                var instTxt = MaterialLayout.CreateText(
                    partRow,
                    canSwitchParts ? $"{partLabel} (Switch Part)" : partLabel,
                    14.5f,
                    isUncharted ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant,
                    FontWeight.SemiBold);
                MaterialLayout.SetLayout(instTxt, height: 22f, flexW: 1f, flexH: 0f);

                int capturedColIdx = i;
                var capturedProfForPart = profile;
                string capturedSeatName = seatDisplayName;
                MaterialLayout.MakeInteractive(partRow, () =>
                {
                    _focusedSeatIndex = capturedColIdx;
                    if (isUncharted)
                    {
                        ToastManager.ToastInformation($"No {capturedProfForPart.GameMode} part is charted on this song.");
                        return;
                    }

                    if (LobbyInstrumentResolver.CyclePartForProfile(song, capturedProfForPart, out string nextPartLbl))
                    {
                        _sittingOutProfileIds.Remove(capturedProfForPart.Id);
                        if (DualVocalsRules.IsVocalMode(capturedProfForPart.GameMode))
                        {
                            _userExplicitlyToggledVocalModeInSession = true;
                            var syncedPref = capturedProfForPart.PartyVocalsChartPreference;
                            foreach (var peer in PlayerContainer.Players)
                            {
                                if (peer != null && !peer.Profile.IsBot && DualVocalsRules.IsVocalMode(peer.Profile.GameMode))
                                {
                                    peer.Profile.PartyVocalsChartPreference = syncedPref;
                                    AccountContainer.CaptureRigFeelToActivePlayer(peer.Profile);
                                }
                            }
                        }
                        PlayerContainer.SaveProfiles();
                        ToastManager.ToastInformation($"{capturedSeatName}: {nextPartLbl}");
                        RefreshScreen();
                    }
                    else
                    {
                        ToastManager.ToastInformation($"Only {nextPartLbl} is charted for {capturedSeatName} on this song.");
                    }
                });

                // Vertical 4-Difficulty Pill Stack
                var diffWrap = MaterialLayout.CreateChild(colCard, "DiffStack");
                MaterialLayout.SetLayout(diffWrap, flexW: 1f, flexH: 0f);
                MaterialLayout.AddVLayout(diffWrap, spacing: compactSeat ? 6f : 9f, padding: new RectOffset(0, 0, compactSeat ? 3 : 6, compactSeat ? 2 : 4), expandWidth: true, expandHeight: false);

                var diffs = profile.GameMode == GameMode.ProGuitar ? proGuitarDiffs : standardDiffs;
                foreach (var (diff, lbl, subHint) in diffs)
                {
                    bool diffCharted = !isUncharted && (song == null || LobbyInstrumentResolver.HasPlayableDifficulty(song, profile.CurrentInstrument, diff));
                    bool selected = !isUncharted && profile.CurrentDifficulty == diff;
                    bool invertedFocus = selected && isFocusedCol;

                    Color pillBg = invertedFocus
                        ? MaterialTokens.FocusSurface
                        : selected
                            ? MaterialTokens.SurfaceContainerHigh
                            : MaterialTokens.SurfaceContainer;
                    Color? pillBorder = selected && !invertedFocus ? MaterialTokens.StageSage : null;

                    var btn = MaterialLayout.CreateSdfSurface(
                        diffWrap,
                        $"Diff_{diff}",
                        pillBg,
                        radius: 20f,
                        borderColor: pillBorder,
                        borderThickness: pillBorder.HasValue ? 2f : 0f,
                        shadowSoftness: invertedFocus ? 18f : 0f,
                        shadowOffsetY: -6f,
                        shadowAlpha: invertedFocus ? 0.42f : 0f,
                        raycastTarget: diffCharted).rectTransform;
                    MaterialLayout.SetLayout(btn, height: compactSeat ? 43f : 50f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(btn, spacing: 8f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleLeft);
                    if (!diffCharted)
                    {
                        btn.gameObject.AddComponent<CanvasGroup>().alpha = 0.34f;
                    }

                    var dLbl = MaterialLayout.CreateText(
                        btn,
                        lbl,
                        17f,
                        invertedFocus ? MaterialTokens.OnFocusSurface : (selected ? MaterialTokens.OnSurface : MaterialTokens.OnSurfaceVariant),
                        selected ? FontWeight.Heavy : FontWeight.Bold);
                    MaterialLayout.SetLayout(dLbl, height: 24f, flexW: 1f, flexH: 0f);

                    if (selected)
                    {
                        MaterialLayout.CreateIcon(btn, "check_circle", 20f, invertedFocus ? MaterialTokens.OnFocusSurface : MaterialTokens.StageSage);
                    }
                    else
                    {
                        var dSub = MaterialLayout.CreateText(btn, subHint, 13f, MaterialTokens.OnSurfaceMuted, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                        MaterialLayout.SetLayout(dSub, height: 18f, flexW: 0f, flexH: 0f);
                    }

                    if (selected && _pendingDiffPulseProfileId.HasValue && _pendingDiffPulseProfileId.Value == profile.Id)
                    {
                        _pendingDiffPulseProfileId = null;
                        MaterialMotion.PulseValueText(dLbl);
                    }

                    if (diffCharted)
                    {
                        var capturedDiff = diff;
                        var capturedProf = profile;
                        MaterialLayout.MakeInteractive(btn, () =>
                        {
                            _focusedSeatIndex = capturedColIdx;
                            if (_sittingOutProfileIds.Contains(capturedProf.Id) &&
                                DualVocalsRules.IsVocalMode(capturedProf.GameMode) &&
                                CountActiveLobbyVocalists() >= DualVocalsRules.MAX_SIMULTANEOUS_VOCALISTS)
                            {
                                ToastManager.ToastWarning(DualVocalsRules.MAX_VOCALISTS_TOAST);
                                return;
                            }
                            _sittingOutProfileIds.Remove(capturedProf.Id);
                            capturedProf.CurrentDifficulty = capturedDiff;
                            capturedProf.DifficultyFallback = capturedDiff;
                            AccountContainer.CaptureRigFeelToActivePlayer(capturedProf);
                            PlayerContainer.SaveProfiles();
                            if (YARG.Online.OnlineSessionManager.IsOnline)
                            {
                                YARG.Online.OnlineSessionManager.SyncLocalSeatsToSession();
                            }
                            _pendingDiffPulseProfileId = capturedProf.Id;
                            RefreshScreen();
                        });
                    }
                }

                MaterialLayout.CreateSpacer(colCard, flexH: true);
                MaterialLayout.CreateDivider(colCard, MaterialTokens.OutlineVariant, 1f);

                // Seat Footer
                var seatFoot = MaterialLayout.CreateChild(colCard, "SeatFoot");
                MaterialLayout.SetLayout(seatFoot, height: 24f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(seatFoot, spacing: 8f, align: TextAnchor.MiddleLeft);

                string footLeft;
                if (isUncharted)
                {
                    footLeft = "Uncharted on this song";
                }
                else if (profile.GameMode == GameMode.ProGuitar)
                {
                    footLeft = "Live Monitor (0 ms Amp)";
                }
                else if (isVocalSeat)
                {
                    int vScrollMs = YARG.Gameplay.HUD.GameplayOvershellRules.NormalizeVocalScrollSpeedMs(profile.VocalScrollSpeedMs);
                    var (sMin, sMax) = account != null
                        ? AccountContainer.GetVocalRange(account.Id)
                        : (VocalAutoFitCalculator.DEFAULT_MIN_MIDI, VocalAutoFitCalculator.DEFAULT_MAX_MIDI);
                    string rNotes = VocalAutoFitCalculator.FormatRange(sMin, sMax).Replace("–", "-");
                    if (cachedPitchProfForSeats != null && cachedPitchProfForSeats.HasPitchedVocals)
                    {
                        var seatFit = VocalAutoFitCalculator.Evaluate(cachedPitchProfForSeats, sMin, sMax, _currentTranspose);
                        footLeft = $"Range {rNotes} ({seatFit.CurrentFitPercent}%) {dot} Scroll Speed {vScrollMs}";
                    }
                    else
                    {
                        footLeft = $"Range {rNotes} {dot} Scroll Speed {vScrollMs}";
                    }
                }
                else
                {
                    footLeft = $"Note Speed {profile.NoteSpeed:0.#}";
                }

                string footRight = sittingOut
                    ? "Sitting Out"
                    : (profile.IsBot ? "Autoplay" : (duetVocalOrdinal >= 0 ? MaterialTokens.GetVocalistNeedleBadge(duetVocalOrdinal) : $"Seat {i + 1}"));
                Color footRightCol = (!sittingOut && duetVocalOrdinal >= 0 && !profile.IsBot)
                    ? MaterialTokens.GetVocalistAccent(duetVocalOrdinal)
                    : MaterialTokens.Primary;

                var fl = MaterialLayout.CreateText(seatFoot, footLeft, 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
                MaterialLayout.SetLayout(fl, height: 20f, flexW: 1f, flexH: 0f);
                var fr = MaterialLayout.CreateText(seatFoot, footRight, 13f, footRightCol, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(fr, height: 20f, flexW: 0f, flexH: 0f);

                if (isVocalSeat)
                {
                    var capturedVocalSeatProf = profile;
                    MaterialLayout.MakeInteractive(seatFoot, () =>
                    {
                        int nextMs = YARG.Gameplay.HUD.GameplayOvershellRules.StepVocalScrollSpeedMs(
                            capturedVocalSeatProf.VocalScrollSpeedMs,
                            1);
                        if (nextMs == capturedVocalSeatProf.VocalScrollSpeedMs)
                        {
                            // Wrap from fastest (1700) back to slowest (3000) on single-click lobby cycle
                            nextMs = YARG.Gameplay.HUD.GameplayOvershellRules.VocalScrollSpeedPresetsMs[0];
                        }
                        capturedVocalSeatProf.VocalScrollSpeedMs = nextMs;
                        AccountContainer.CaptureRigFeelToActivePlayer(capturedVocalSeatProf);
                        PlayerContainer.SaveProfiles();
                        ToastManager.ToastInformation(YARG.Gameplay.HUD.GameplayOvershellRules.FormatVocalScrollSpeedLabel(nextMs));
                        RefreshScreen();
                    });
                }
            }

            // Append read-only Remote Bandmate seat cards during Online Co-Op
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                var remoteSeats = YARG.Online.OnlineSessionManager.GetRemoteSeats();
                for (int r = 0; r < remoteSeats.Count; r++)
                {
                    renderedCols++;
                    var rs = remoteSeats[r];
                    bool isHostSeat = rs.OwnerPeerId == YARG.Core.Networking.Transport.NetPeerId.Host.Value;

                    var rCard = MaterialLayout.CreateSdfSurface(
                        _columnsHost,
                        $"RemoteSeatCol_{rs.SeatId}",
                        MaterialTokens.SurfaceContainerLow,
                        radius: 32f,
                        borderColor: MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.34f),
                        borderThickness: 1.5f).rectTransform;
                    MaterialLayout.SetLayout(rCard, width: scrollHorizontally ? 416f : 100f, flexW: scrollHorizontally ? 0f : 1f, flexH: 1f, minW: scrollHorizontally ? 416f : 0f);
                    MaterialLayout.AddVLayout(rCard, spacing: 10f, padding: new RectOffset(24, 24, 22, 20), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

                    var rHead = MaterialLayout.CreateChild(rCard, "RemoteHead");
                    MaterialLayout.SetLayout(rHead, height: 52f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(rHead, spacing: 10f, align: TextAnchor.MiddleLeft);

                    var av = MaterialLayout.CreateSdfSurface(rHead, "Avatar", MaterialTokens.TertiaryContainer, radius: 18f).rectTransform;
                    MaterialLayout.SetLayout(av, width: 52f, height: 52f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter);
                    string init = !string.IsNullOrWhiteSpace(rs.DisplayName) ? rs.DisplayName.Trim()[..1].ToUpperInvariant() : "O";
                    var avTxt = MaterialLayout.CreateDisplayText(av, init, 23f, MaterialTokens.StageSage, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                    MaterialLayout.SetLayout(avTxt, flexW: 1f, flexH: 1f);

                    MaterialLayout.CreateSpacer(rHead, flexW: true);

                    var rPill = new BadgePill(13f, 14, 6, MaterialTokens.RadiusFullPill, FontWeight.Bold);
                    rPill.Mount(rHead);
                    rPill.Bind(new BadgePillProps(
                        rs.IsReady ? (isHostSeat ? "Host Ready" : "Ready") : "Picking...",
                        rs.IsReady ? MaterialTokens.TertiaryContainer : MaterialTokens.PrimaryContainer,
                        rs.IsReady ? MaterialTokens.StageSage : MaterialTokens.OnPrimaryContainer));

                    var rName = MaterialLayout.CreateDisplayText(rCard, rs.DisplayName, 28f, MaterialTokens.OnSurface, FontWeight.Heavy);
                    MaterialLayout.SetLayout(rName, height: MaterialLayout.SafeLineHeight(28f), flexW: 1f, flexH: 0f);

                    var rInst = MaterialLayout.CreateText(rCard, $"{rs.Instrument} {dot} Online", 14.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
                    MaterialLayout.SetLayout(rInst, height: 22f, flexW: 1f, flexH: 0f);

                    var rDiffs = rs.GameMode == GameMode.ProGuitar ? proGuitarDiffs : standardDiffs;
                    foreach (var (diff, lbl, _) in rDiffs)
                    {
                        bool sel = rs.Difficulty == diff;
                        var row = MaterialLayout.CreateSdfSurface(
                            rCard,
                            $"RemoteDiff_{diff}",
                            sel ? MaterialTokens.SurfaceContainerHigh : MaterialTokens.SurfaceContainer,
                            radius: 20f,
                            borderColor: sel ? MaterialTokens.StageSage : null,
                            borderThickness: sel ? 2f : 0f).rectTransform;
                        MaterialLayout.SetLayout(row, height: 50f, flexW: 1f, flexH: 0f);
                        MaterialLayout.AddHLayout(row, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleLeft);

                        var rowTxt = MaterialLayout.CreateText(row, lbl, 17f, sel ? MaterialTokens.OnSurface : MaterialTokens.OnSurfaceMuted, sel ? FontWeight.Heavy : FontWeight.SemiBold);
                        MaterialLayout.SetLayout(rowTxt, height: 24f, flexW: 1f, flexH: 0f);
                    }

                    MaterialLayout.CreateSpacer(rCard, flexH: true);
                }
            }

            // Fill remaining up to 4 columns with subtle open couch seat slots so cards keep balanced 10-foot width
            while (renderedCols < 4)
            {
                renderedCols++;
                int seatNum = renderedCols;
                var openCol = MaterialLayout.CreateSdfSurface(
                    _columnsHost,
                    $"OpenCouchCol_{seatNum}",
                    MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLow, 0.45f),
                    radius: 32f,
                    borderColor: MaterialTokens.EmptySeatDashedBorder,
                    borderThickness: 1.5f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(openCol, width: 100f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(openCol, spacing: 12f, padding: new RectOffset(24, 24, 24, 24), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: false);

                MaterialLayout.CreateSpacer(openCol, flexH: true);
                var ring = MaterialLayout.CreateSdfPill(openCol, "OpenIcon", MaterialTokens.SurfaceContainer).rectTransform;
                MaterialLayout.SetLayout(ring, width: 62f, height: 62f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(ring, align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateIcon(ring, "person", 28f, MaterialTokens.OnSurfaceVariant);

                var ot = MaterialLayout.CreateDisplayText(openCol, $"Open Seat {seatNum}", 22f, MaterialTokens.WithAlpha(MaterialTokens.OnSurface, 0.80f), FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(ot, height: 28f, flexW: 1f, flexH: 0f);

                var os = MaterialLayout.CreateText(openCol, "Click to open Instruments & Audio or press Start on another controller.", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Regular, TextAlignmentOptions.Center, wrap: true);
                MaterialLayout.SetLayout(os, flexW: 1f, flexH: 0f, minH: 40f);
                MaterialLayout.CreateSpacer(openCol, flexH: true);

                MaterialLayout.MakeInteractive(openCol, () => MenuManager.Instance.PushMenu(MenuManager.Menu.ProfileList));
            }
        }

        protected override void OnNavigateVertical(int delta)
        {
            if (_humanPlayers.Count == 0) return;
            var profile = _humanPlayers[_focusedSeatIndex].Profile;
            if (_unchartedProfileIds.Contains(profile.Id)) return;
            var song = GlobalVariables.State.CurrentSong;
            Difficulty[] order = { Difficulty.Expert, Difficulty.Hard, Difficulty.Medium, Difficulty.Easy };
            var chartedOrder = order
                .Where(d => song == null || LobbyInstrumentResolver.HasPlayableDifficulty(song, profile.CurrentInstrument, d))
                .ToArray();
            if (chartedOrder.Length == 0) return;

            int idx = Array.IndexOf(chartedOrder, profile.CurrentDifficulty);
            if (idx < 0) idx = 0;
            int next = Mathf.Clamp(idx + delta, 0, chartedOrder.Length - 1);
            if (profile.CurrentDifficulty != chartedOrder[next])
            {
                profile.CurrentDifficulty = chartedOrder[next];
                profile.DifficultyFallback = chartedOrder[next];
                AccountContainer.CaptureRigFeelToActivePlayer(profile);
                PlayerContainer.SaveProfiles();
                if (YARG.Online.OnlineSessionManager.IsOnline)
                {
                    YARG.Online.OnlineSessionManager.SyncLocalSeatsToSession();
                }
                _pendingDiffPulseProfileId = profile.Id;
                RefreshScreen();
            }
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (_humanPlayers.Count <= 1)
            {
                StepTranspose(delta);
                return;
            }
            _focusedSeatIndex = ((_focusedSeatIndex + delta) % _humanPlayers.Count + _humanPlayers.Count) % _humanPlayers.Count;
            RefreshScreen();
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            StepTranspose(direction < 0 ? 1 : -1);
            return true;
        }

        protected override void OnFretRed()
        {
            if (YARG.Tour.TourSessionManager.HasStartedGigSetlist)
            {
                YARG.Tour.TourDialogs.ShowForfeitGigConfirmation(() =>
                {
                    YARG.Tour.TourSessionManager.AbortActiveGig("Ended setlist early between gig songs.");
                    YARG.Playlists.Setlist.EndShow();
                    MenuManager.Instance.PopMenu();
                });
                return;
            }

            if (YARG.Tour.TourSessionManager.HasActiveGig)
            {
                YARG.Playlists.Setlist.EndShow();
            }

            base.OnFretRed();
        }

        protected override void OnFretGreen() => LoadGameplay();
        protected override void OnFretYellow() => StepTranspose(1);
        protected override void OnFretBlue() => CycleSongSpeed();

        protected override void OnFretOrange()
        {
            if (_humanPlayers.Count == 0) return;
            var prof = _humanPlayers[_focusedSeatIndex].Profile;
            if (_unchartedProfileIds.Contains(prof.Id))
            {
                ToastManager.ToastWarning($"No {prof.GameMode} part is charted on this song - seat is sitting out.");
                return;
            }

            if (_sittingOutProfileIds.Contains(prof.Id))
            {
                if (DualVocalsRules.IsVocalMode(prof.GameMode) &&
                    CountActiveLobbyVocalists() >= DualVocalsRules.MAX_SIMULTANEOUS_VOCALISTS)
                {
                    ToastManager.ToastWarning(DualVocalsRules.MAX_VOCALISTS_TOAST);
                    return;
                }
                _sittingOutProfileIds.Remove(prof.Id);
            }
            else
            {
                int readyCount = _humanPlayers.Count(p => !IsSeatSittingOut(p.Profile.Id));
                if (readyCount <= 1)
                {
                    ToastManager.ToastWarning("At least one player with a charted part must remain ready to start!");
                    return;
                }
                _sittingOutProfileIds.Add(prof.Id);
            }
            RefreshScreen();
        }

        private void StepTranspose(int delta)
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Key Shift is controlled by the Online Host.");
                return;
            }

            _currentTranspose += delta;
            if (_currentTranspose > 6) _currentTranspose = -6;
            if (_currentTranspose < -6) _currentTranspose = 6;

            var song = GlobalVariables.State.CurrentSong;
            if (song != null)
            {
                SongTransposeContainer.SetTransposeSemitones(song.Hash.ToString(), _currentTranspose, song.RealGuitarDefaultTranspose);
            }

            if (YARG.Online.OnlineSessionManager.IsHost)
            {
                YARG.Online.OnlineSessionManager.NotifyHostSongSettingsChanged(
                    _songSpeed,
                    _currentTranspose,
                    (byte) YARG.Settings.SettingsManager.Settings.NoFail.Value);
            }

            RefreshScreen();
            MaterialMotion.PulseValueText(_keyCapoValTxt);
        }

        private (PlayerAccountRecord? Account, int MinMidi, int MaxMidi) ResolveLobbyVocalistRange()
        {
            var seatedSinger = _humanPlayers.FirstOrDefault(p =>
                !IsSeatSittingOut(p.Profile.Id) &&
                (p.Profile.GameMode is GameMode.Vocals or GameMode.PartyVocals ||
                 p.Profile.CurrentInstrument is Instrument.Vocals or Instrument.Harmony));
            if (seatedSinger != null)
            {
                var singerAcc = AccountContainer.GetActiveAccount(seatedSinger.Profile.Id);
                if (singerAcc != null)
                {
                    var (min, max) = AccountContainer.GetVocalRange(singerAcc.Id);
                    return (singerAcc, min, max);
                }
            }

            foreach (var p in _humanPlayers)
            {
                var acc = AccountContainer.GetActiveAccount(p.Profile.Id);
                if (acc != null)
                {
                    var (min, max) = AccountContainer.GetVocalRange(acc.Id);
                    return (acc, min, max);
                }
            }

            var couchAcc = CouchSessionService.GetActiveAccount();
            if (couchAcc != null)
            {
                var (min, max) = AccountContainer.GetVocalRange(couchAcc.Id);
                return (couchAcc, min, max);
            }

            return (null, VocalAutoFitCalculator.DEFAULT_MIN_MIDI, VocalAutoFitCalculator.DEFAULT_MAX_MIDI);
        }

        private async UniTaskVoid EnsureVocalProfileLoadedAsync(SongEntry song)
        {
            bool hasVocals = song.HasInstrument(Instrument.Vocals) || song.HasInstrument(Instrument.Harmony);
            if (!hasVocals)
            {
                return;
            }

            string hashKey = song.Hash.ToString();
            if (_vocalProfileCache.ContainsKey(hashKey) || !_vocalProfileLoading.Add(hashKey))
            {
                return;
            }

            try
            {
                var profile = await UniTask.RunOnThreadPool(() =>
                {
                    try
                    {
                        var chart = song.LoadChart();
                        return VocalAutoFitCalculator.ExtractPitchProfile(chart);
                    }
                    catch
                    {
                        return SongVocalPitchProfile.Empty;
                    }
                });

                _vocalProfileCache[hashKey] = profile;
            }
            finally
            {
                _vocalProfileLoading.Remove(hashKey);
            }

            if (this != null && isActiveAndEnabled && GlobalVariables.State.CurrentSong == song)
            {
                RefreshScreen();
            }
        }

        private readonly struct LobbyVocalistEntry
        {
            public readonly Guid LocalProfileId;
            public readonly Guid AccountId;
            public readonly string DisplayName;
            public readonly int MinMidi;
            public readonly int MaxMidi;

            public LobbyVocalistEntry(Guid localProfileId, Guid accountId, string displayName, int minMidi, int maxMidi)
            {
                LocalProfileId = localProfileId;
                AccountId = accountId;
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Singer" : displayName.Trim();
                var (lo, hi) = VocalAutoFitCalculator.NormalizeRange(minMidi, maxMidi);
                MinMidi = lo;
                MaxMidi = hi;
            }
        }

        private int CountActiveLobbyVocalists() => ResolveActiveLobbyVocalists().Count;

        private List<LobbyVocalistEntry> ResolveActiveLobbyVocalists()
        {
            var list = new List<LobbyVocalistEntry>(2);

            foreach (var p in _humanPlayers)
            {
                if (IsSeatSittingOut(p.Profile.Id)) continue;
                if (!DualVocalsRules.IsVocalMode(p.Profile.GameMode) && !DualVocalsRules.IsVocalInstrument(p.Profile.CurrentInstrument))
                {
                    continue;
                }

                var acc = AccountContainer.GetActiveAccount(p.Profile.Id);
                var (min, max) = acc != null
                    ? AccountContainer.GetVocalRange(acc.Id)
                    : (VocalAutoFitCalculator.DEFAULT_MIN_MIDI, VocalAutoFitCalculator.DEFAULT_MAX_MIDI);
                string name = acc?.DisplayName ?? p.Profile.Name;
                list.Add(new LobbyVocalistEntry(p.Profile.Id, acc?.Id ?? Guid.Empty, name, min, max));
                if (list.Count >= DualVocalsRules.MAX_SIMULTANEOUS_VOCALISTS)
                {
                    return list;
                }
            }

            if (YARG.Online.OnlineSessionManager.IsOnline && list.Count < DualVocalsRules.MAX_SIMULTANEOUS_VOCALISTS)
            {
                var remoteSeats = YARG.Online.OnlineSessionManager.GetRemoteSeats();
                for (int i = 0; i < remoteSeats.Count && list.Count < DualVocalsRules.MAX_SIMULTANEOUS_VOCALISTS; i++)
                {
                    var rs = remoteSeats[i];
                    if (!YARG.Core.Networking.Session.OnlineHostController.IsVocalSeat(rs)) continue;
                    int rMin = rs.VocalMinMidi > 0 ? rs.VocalMinMidi : VocalAutoFitCalculator.DEFAULT_MIN_MIDI;
                    int rMax = rs.VocalMaxMidi > 0 ? rs.VocalMaxMidi : VocalAutoFitCalculator.DEFAULT_MAX_MIDI;
                    list.Add(new LobbyVocalistEntry(Guid.Empty, Guid.Empty, rs.DisplayName, rMin, rMax));
                }
            }

            return list;
        }

        private void BindVocalAutoFitTile(SongEntry? song, bool hasVocals, string dot)
        {
            var activeVocalists = ResolveActiveLobbyVocalists();
            bool isDuet = activeVocalists.Count >= 2 && hasVocals && song != null;
            if (_duetRangeBar != null)
            {
                _duetRangeBar.gameObject.SetActive(isDuet);
            }

            if (song == null || !hasVocals)
            {
                _vocalFitValTxt.text = "Instrumental";
                _vocalFitValTxt.color = MaterialTokens.OnSurfaceVariant;
                _vocalFitSubTxt.text = "No vocal chart on track";
                return;
            }

            string hashKey = song.Hash.ToString();
            if (!_vocalProfileCache.TryGetValue(hashKey, out var profile))
            {
                EnsureVocalProfileLoadedAsync(song).Forget();
                if (isDuet)
                {
                    _vocalFitValTxt.text = "Scanning Duet...";
                    _vocalFitValTxt.color = MaterialTokens.OnSurface;
                    _vocalFitSubTxt.text = $"{activeVocalists[0].DisplayName} + {activeVocalists[1].DisplayName}";
                    _duetStatusTxt.text = "Analyzing vocal melody against both singers...";
                }
                else
                {
                    var (_, minMidi, maxMidi) = ResolveLobbyVocalistRange();
                    string rangeStr = VocalAutoFitCalculator.FormatRange(minMidi, maxMidi).Replace("–", " to ");
                    _vocalFitValTxt.text = $"Scanning ({rangeStr})";
                    _vocalFitValTxt.color = MaterialTokens.OnSurface;
                    _vocalFitSubTxt.text = "Analyzing vocal melody...";
                }
                return;
            }

            if (!profile.HasPitchedVocals)
            {
                _vocalFitValTxt.text = "Talkies Only";
                _vocalFitValTxt.color = MaterialTokens.StageSage;
                _vocalFitSubTxt.text = "Any key fits 100%";
                if (isDuet)
                {
                    _duetStatusTxt.text = "Unpitched / Talkie track · Every key fits both singers 100%";
                }
                return;
            }

            if (isDuet)
            {
                BindDuetVocalRangeBar(song, profile, activeVocalists, dot);
                return;
            }

            var (_, soloMin, soloMax) = ResolveLobbyVocalistRange();
            string soloRangeStr = VocalAutoFitCalculator.FormatRange(soloMin, soloMax).Replace("–", " to ");
            var fit = VocalAutoFitCalculator.Evaluate(profile, soloMin, soloMax, _currentTranspose);
            if (_currentTranspose == fit.BestSemitones)
            {
                _vocalFitValTxt.text = $"{fit.CurrentFitPercent}% Optimal Fit";
                _vocalFitValTxt.color = MaterialTokens.StageSage;
                _vocalFitSubTxt.text = $"Range {soloRangeStr} locked";
            }
            else
            {
                _vocalFitValTxt.text = $"{fit.CurrentFitPercent}% -> {fit.BestFitPercent}% ({fit.BestSemitones:+#;-#;0} st)";
                _vocalFitValTxt.color = MaterialTokens.Primary;
                _vocalFitSubTxt.text = $"1-Click fits {soloRangeStr}";
            }
        }

        private void BindDuetVocalRangeBar(
            SongEntry song,
            SongVocalPitchProfile profile,
            List<LobbyVocalistEntry> vocalists,
            string dot)
        {
            var s1 = vocalists[0];
            var s2 = vocalists[1];
            var targets = new[]
            {
                new DuetSingerTarget(s1.AccountId, s1.DisplayName, s1.MinMidi, s1.MaxMidi),
                new DuetSingerTarget(s2.AccountId, s2.DisplayName, s2.MinMidi, s2.MaxMidi),
            };

            var duetFit = VocalAutoFitCalculator.EvaluateDuet(profile, targets, _currentTranspose);
            var s1SoloFit = VocalAutoFitCalculator.Evaluate(profile, s1.MinMidi, s1.MaxMidi, _currentTranspose);
            var s2SoloFit = VocalAutoFitCalculator.Evaluate(profile, s2.MinMidi, s2.MaxMidi, _currentTranspose);

            // Top Banner compact tile mirrors Duet Fit status
            if (_currentTranspose == duetFit.BestSemitones)
            {
                _vocalFitValTxt.text = $"{duetFit.CurrentMinFitPercent}% Duet Fit";
                _vocalFitValTxt.color = MaterialTokens.StageSage;
                _vocalFitSubTxt.text = $"{s1.DisplayName} + {s2.DisplayName} locked";
            }
            else
            {
                _vocalFitValTxt.text = $"{duetFit.CurrentMinFitPercent}% -> {duetFit.BestMinFitPercent}% ({duetFit.BestSemitones:+#;-#;0} st)";
                _vocalFitValTxt.color = MaterialTokens.Primary;
                _vocalFitSubTxt.text = $"1-Click Fit Both ({s1.DisplayName} + {s2.DisplayName})";
            }

            var curS1 = duetFit.CurrentSingers.Count > 0 ? duetFit.CurrentSingers[0] : null;
            var curS2 = duetFit.CurrentSingers.Count > 1 ? duetFit.CurrentSingers[1] : null;
            string s1OctTag = curS1 != null && curS1.OctaveOffset != 0 ? $" ({curS1.OctaveOffset:+#;-#;0} oct)" : string.Empty;
            string s2OctTag = curS2 != null && curS2.OctaveOffset != 0 ? $" ({curS2.OctaveOffset:+#;-#;0} oct)" : string.Empty;
            string curShiftStr = _currentTranspose == 0 ? "0 st" : $"{_currentTranspose:+#;-#;0} st";

            _duetStatusTxt.text =
                $"{duetFit.CurrentMinFitPercent}% Min Fit at {curShiftStr} {dot} " +
                $"{s1.DisplayName} {curS1?.FitPercent ?? 100}%{s1OctTag} {dot} " +
                $"{s2.DisplayName} {curS2?.FitPercent ?? 100}%{s2OctTag}";

            bool bothLocked = _currentTranspose == duetFit.BestSemitones;
            _duetFitBothImg.color = bothLocked ? MaterialTokens.TertiaryContainer : MaterialTokens.Primary;
            _duetFitBothTxt.color = bothLocked ? MaterialTokens.StageSage : MaterialTokens.OnPrimary;
            string bothShift = duetFit.BestSemitones == 0 ? "0 st" : $"{duetFit.BestSemitones:+#;-#;0} st";
            _duetFitBothTxt.text = bothLocked
                ? $"Both Locked ({duetFit.CurrentMinFitPercent}%)"
                : $"Fit Both ({bothShift})";

            string s1Shift = s1SoloFit.BestSemitones == 0 ? "0 st" : $"{s1SoloFit.BestSemitones:+#;-#;0} st";
            string s2Shift = s2SoloFit.BestSemitones == 0 ? "0 st" : $"{s2SoloFit.BestSemitones:+#;-#;0} st";
            _duetFitS1Txt.text = $"Fit {TruncateShortName(s1.DisplayName)} ({s1Shift})";
            _duetFitS2Txt.text = $"Fit {TruncateShortName(s2.DisplayName)} ({s2Shift})";

            string s1Notes = VocalAutoFitCalculator.FormatRange(s1.MinMidi, s1.MaxMidi).Replace("–", "-");
            string s2Notes = VocalAutoFitCalculator.FormatRange(s2.MinMidi, s2.MaxMidi).Replace("–", "-");
            _duetS1LegendTxt.text = $"{TruncateShortName(s1.DisplayName)} {s1Notes}{s1OctTag} {dot} {curS1?.FitPercent ?? 100}%";
            _duetS2LegendTxt.text = $"{TruncateShortName(s2.DisplayName)} {s2Notes}{s2OctTag} {dot} {curS2?.FitPercent ?? 100}%";

            // Position Pitch Ruler Spans onto [36..84] MIDI Highway Domain
            const float rulerMinMidi = 36f;
            const float rulerMaxMidi = 84f;

            int shiftedMin = Mathf.Clamp(profile.SongMinMidi + _currentTranspose, 36, 84);
            int shiftedMax = Mathf.Clamp(profile.SongMaxMidi + _currentTranspose, 36, 84);
            float melStart = Mathf.InverseLerp(rulerMinMidi, rulerMaxMidi, shiftedMin);
            float melEnd = Mathf.Max(melStart + 0.04f, Mathf.InverseLerp(rulerMinMidi, rulerMaxMidi, shiftedMax));
            _duetMelodySpanRt.anchorMin = new Vector2(Mathf.Clamp01(melStart), 0.24f);
            _duetMelodySpanRt.anchorMax = new Vector2(Mathf.Clamp01(melEnd), 0.76f);
            _duetMelodyLblTxt.text = $"Melody {VocalAutoFitCalculator.FormatMidiNote(shiftedMin)}-{VocalAutoFitCalculator.FormatMidiNote(shiftedMax)}";

            // Fold each singer's comfort bracket by (-12 * OctaveOffset) onto the written melody octave so overlap is directly visible
            int s1Fold = (curS1?.OctaveOffset ?? 0) * 12;
            float s1Start = Mathf.InverseLerp(rulerMinMidi, rulerMaxMidi, s1.MinMidi - s1Fold);
            float s1End = Mathf.Max(s1Start + 0.03f, Mathf.InverseLerp(rulerMinMidi, rulerMaxMidi, s1.MaxMidi - s1Fold));
            _duetS1BracketRt.anchorMin = new Vector2(Mathf.Clamp01(s1Start), 0.77f);
            _duetS1BracketRt.anchorMax = new Vector2(Mathf.Clamp01(s1End), 0.94f);

            int s2Fold = (curS2?.OctaveOffset ?? 0) * 12;
            float s2Start = Mathf.InverseLerp(rulerMinMidi, rulerMaxMidi, s2.MinMidi - s2Fold);
            float s2End = Mathf.Max(s2Start + 0.03f, Mathf.InverseLerp(rulerMinMidi, rulerMaxMidi, s2.MaxMidi - s2Fold));
            _duetS2BracketRt.anchorMin = new Vector2(Mathf.Clamp01(s2Start), 0.06f);
            _duetS2BracketRt.anchorMax = new Vector2(Mathf.Clamp01(s2End), 0.23f);
        }

        private static string TruncateShortName(string? name)
        {
            string clean = (name ?? "Singer").Trim();
            return clean.Length <= 11 ? clean : clean[..10].Trim() + ".";
        }

        private void ApplyVocalAutoFit()
        {
            if (ResolveActiveLobbyVocalists().Count >= 2)
            {
                ApplyDuetTargetFit(targetSingerOrdinal: -1);
                return;
            }

            var song = GlobalVariables.State.CurrentSong;
            if (song == null)
            {
                return;
            }

            bool hasVocals = song.HasInstrument(Instrument.Vocals) || song.HasInstrument(Instrument.Harmony);
            if (!hasVocals)
            {
                ToastManager.ToastInformation("This track has no vocal chart to auto-fit.");
                return;
            }

            string hashKey = song.Hash.ToString();
            if (!_vocalProfileCache.TryGetValue(hashKey, out var profile))
            {
                try
                {
                    profile = VocalAutoFitCalculator.ExtractPitchProfile(song.LoadChart());
                    _vocalProfileCache[hashKey] = profile;
                }
                catch
                {
                    profile = SongVocalPitchProfile.Empty;
                }
            }

            if (!profile.HasPitchedVocals)
            {
                ToastManager.ToastInformation("Talkie / unpitched vocal track - all keys fit 100%!");
                return;
            }

            var (_, minMidi, maxMidi) = ResolveLobbyVocalistRange();
            string rangeStr = VocalAutoFitCalculator.FormatRange(minMidi, maxMidi).Replace("–", " to ");
            var fit = VocalAutoFitCalculator.Evaluate(profile, minMidi, maxMidi, _currentTranspose);

            if (_currentTranspose == fit.BestSemitones)
            {
                ToastManager.ToastInformation($"Already at optimal key for {rangeStr} ({fit.BestFitPercent}% fit at {_currentTranspose:+#;-#;0} st).");
                return;
            }

            int beforePct = fit.CurrentFitPercent;
            ApplyLobbyKeyShift(song, fit.BestSemitones);

            string keyText = _currentTranspose == 0 ? "Original Key (0 st)" : $"{_currentTranspose:+#;-#;0} st";
            ToastManager.ToastSuccess($"Auto-Fit Voice ({rangeStr}): {keyText} ({beforePct}% -> {fit.BestFitPercent}% fit)!");
        }

        private void ApplyDuetTargetFit(int targetSingerOrdinal)
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Key Shift is controlled by the Online Host.");
                return;
            }

            var song = GlobalVariables.State.CurrentSong;
            if (song == null) return;
            bool hasVocals = song.HasInstrument(Instrument.Vocals) || song.HasInstrument(Instrument.Harmony);
            if (!hasVocals)
            {
                ToastManager.ToastInformation("This track has no vocal chart to auto-fit.");
                return;
            }

            string hashKey = song.Hash.ToString();
            if (!_vocalProfileCache.TryGetValue(hashKey, out var profile))
            {
                try
                {
                    profile = VocalAutoFitCalculator.ExtractPitchProfile(song.LoadChart());
                    _vocalProfileCache[hashKey] = profile;
                }
                catch
                {
                    profile = SongVocalPitchProfile.Empty;
                }
            }

            if (!profile.HasPitchedVocals)
            {
                ToastManager.ToastInformation("Talkie / unpitched vocal track - all keys fit 100%!");
                return;
            }

            var vocalists = ResolveActiveLobbyVocalists();
            if (vocalists.Count == 0) return;

            if (targetSingerOrdinal >= 0 && targetSingerOrdinal < vocalists.Count)
            {
                var target = vocalists[targetSingerOrdinal];
                var soloFit = VocalAutoFitCalculator.Evaluate(profile, target.MinMidi, target.MaxMidi, _currentTranspose);
                ApplyLobbyKeyShift(song, soloFit.BestSemitones);
                string shiftTxt = _currentTranspose == 0 ? "Original Key (0 st)" : $"{_currentTranspose:+#;-#;0} st";
                ToastManager.ToastSuccess($"Fit {target.DisplayName}: {shiftTxt} ({soloFit.BestFitPercent}% fit)");
                return;
            }

            var duetTargets = vocalists
                .Select(v => new DuetSingerTarget(v.AccountId, v.DisplayName, v.MinMidi, v.MaxMidi))
                .ToArray();
            var duetFit = VocalAutoFitCalculator.EvaluateDuet(profile, duetTargets, _currentTranspose);
            ApplyLobbyKeyShift(song, duetFit.BestSemitones);
            string duetShiftTxt = _currentTranspose == 0 ? "Original Key (0 st)" : $"{_currentTranspose:+#;-#;0} st";
            ToastManager.ToastSuccess($"Duet Auto-Fit: {duetShiftTxt} ({duetFit.BestMinFitPercent}% min fit across both singers)");
        }

        private void ApplyLobbyKeyShift(SongEntry song, int newSemitones)
        {
            _currentTranspose = Mathf.Clamp(newSemitones, -6, 6);
            SongTransposeContainer.SetTransposeSemitones(song.Hash.ToString(), _currentTranspose, song.RealGuitarDefaultTranspose);
            if (YARG.Online.OnlineSessionManager.IsHost)
            {
                YARG.Online.OnlineSessionManager.NotifyHostSongSettingsChanged(
                    _songSpeed,
                    _currentTranspose,
                    (byte) YARG.Settings.SettingsManager.Settings.NoFail.Value);
            }
            RefreshScreen();
            MaterialMotion.PulseValueText(_keyCapoValTxt);
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        public int QaCurrentTranspose => _currentTranspose;
        public bool QaIsDuetBarVisible => _duetRangeBar != null && _duetRangeBar.gameObject.activeSelf;
        public string QaDuetStatusText => _duetStatusTxt != null ? _duetStatusTxt.text : string.Empty;
        public void QaTriggerDuetFit(int targetSingerOrdinal = -1) => ApplyDuetTargetFit(targetSingerOrdinal);
        public void QaStepTranspose(int delta) => StepTranspose(delta);
        public void QaLaunchGameplay() => LoadGameplay();
#endif

        private void CycleSongSpeed()
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Song Speed is controlled by the Online Host.");
                return;
            }

            int idx = Array.FindIndex(SPEED_STEPS, s => Mathf.Approximately(s, _songSpeed));
            _songSpeed = SPEED_STEPS[(idx + 1) % SPEED_STEPS.Length];

            if (YARG.Online.OnlineSessionManager.IsHost)
            {
                YARG.Online.OnlineSessionManager.NotifyHostSongSettingsChanged(
                    _songSpeed,
                    _currentTranspose,
                    (byte) YARG.Settings.SettingsManager.Settings.NoFail.Value);
            }

            RefreshScreen();
        }

        private void CycleLobbyGuideVocals()
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            float cur = SettingsManager.Settings.VocalsVolume.Value;
            float next = _lobbyVocalMixer.CycleLobbyGuideVocalsPreset(cur);
            SettingsManager.Settings.VocalsVolume.Value = next;
            GlobalAudioHandler.SetVolumeSetting(SongStem.Vocals, next);
            SettingsManager.SaveSettings();
            RefreshScreen();
        }

        private void ToggleLobbySmartCapoMode()
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            bool next = !SettingsManager.Settings.RealGuitarSmartCapoSubtraction.Value;
            SettingsManager.Settings.RealGuitarSmartCapoSubtraction.Value = next;
            SettingsManager.SaveSettings();
            ToastManager.ToastInformation(next
                ? "Move Physical Capo enabled (slides or removes capo first on downward key shifts)"
                : "Keep Capo (Drop Pedal) enabled (leave capo in place, shift headphones digitally)");
            RefreshScreen();
        }

        private void LoadGameplay()
        {
            var song = GlobalVariables.State.CurrentSong;
            if (song == null)
            {
                ToastManager.ToastWarning("No song selected.");
                return;
            }

            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                ToastManager.ToastInformation("Waiting for Online Host to launch the song...");
                return;
            }

            AutoResolveSeatsForSong(song);

            if (_humanPlayers.Count == 0)
            {
                ToastManager.ToastWarning("Seat at least one player profile before launching a song.");
                return;
            }

            int activeReady = _humanPlayers.Count(p => !IsSeatSittingOut(p.Profile.Id));
            if (activeReady <= 0)
            {
                ToastManager.ToastWarning("No seated player has a charted part on this song - switch game mode or pick another song.");
                return;
            }

            if (YARG.Tour.TourSessionManager.HasActiveGig &&
                !_humanPlayers.Any(p => !IsSeatSittingOut(p.Profile.Id) && !p.Profile.IsBot))
            {
                ToastManager.ToastWarning("Ranked Tour Gigs require at least one non-bot player - disable Bot Assist to start gig.");
                return;
            }

            foreach (var p in _humanPlayers)
            {
                p.SittingOut = IsSeatSittingOut(p.Profile.Id);
            }

            if (YARG.Online.OnlineSessionManager.IsHost &&
                !YARG.Online.OnlineSessionManager.TryHostLaunchGameplay(song, _songSpeed, _currentTranspose, out _))
            {
                return;
            }

            GlobalVariables.State.SongSpeed = _songSpeed;
            GlobalVariables.Instance.LoadScene(SceneIndex.Gameplay);
        }

        public void QaSetVocalChartPreference(PartyVocalsChartPreference preference)
        {
            _userExplicitlyToggledVocalModeInSession = true;
            foreach (var peer in PlayerContainer.Players)
            {
                if (peer != null && DualVocalsRules.IsVocalMode(peer.Profile.GameMode))
                {
                    peer.Profile.PartyVocalsChartPreference = preference;
                }
            }
            PlayerContainer.SaveProfiles();
            RefreshScreen();
        }

        public void SongSpeedEndEdit(string text)
        {
            string typed = text.TrimEnd('%');
            float percent = float.TryParse(typed, NumberStyles.Number, null, out float parsed)
                ? Mathf.Clamp(parsed, MIN_SPEED_PERCENT, MAX_SPEED_PERCENT)
                : DEFAULT_SPEED_PERCENT;
            _songSpeed = percent / 100f;
            if (_speedInput != null)
            {
                _speedInput.SetTextWithoutNotify($"{(int) percent}%");
            }
        }
    }
}
