#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
    /// 10-Foot Guitar Material Screen 09 ("Pre-Song Lobby: Difficulty, Runtime Transpose &amp; Smart Capo"):
    /// Enforces fast 1-Click Ready Up with last-played difficulties pre-selected, live [YELLOW]
    /// Runtime Key Shift + Smart Capo Subtraction strip, [BLUE] Song Speed toggle, quiet [ORANGE]
    /// Sit Out This Song fallback, and 1-press [GREEN] launch straight into gameplay.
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

        private bool IsSeatSittingOut(Guid profileId) =>
            _sittingOutProfileIds.Contains(profileId) || _unchartedProfileIds.Contains(profileId);

        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;

        // 4-Card Transpose / Vocal / Smart Capo / Speed Strip
        private TextMeshProUGUI _keyShiftVal = null!;
        private TextMeshProUGUI _keyShiftSub = null!;
        private TextMeshProUGUI _vocalKicker = null!;
        private TextMeshProUGUI _vocalVal = null!;
        private TextMeshProUGUI _vocalSub = null!;
        private TextMeshProUGUI _capoVal = null!;
        private TextMeshProUGUI _capoSub = null!;
        private Image _capoModeChipBg = null!;
        private TextMeshProUGUI _capoModeChipTxt = null!;
        private TextMeshProUGUI _speedVal = null!;
        private TextMeshProUGUI _speedSub = null!;

        // 4-Column Connected Seat Grid
        private RectTransform _columnsHost = null!;

        protected override int SortingOrder => 115;
        protected override MenuManager.Menu? AutoConfigureMenuType => MenuManager.Menu.DifficultySelect;

        protected override void OnScreenOpened()
        {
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
            foreach (var p in PlayerContainer.Players)
            {
                if (p.Profile.IsBot)
                {
                    continue;
                }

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
                TopBarHeight = 66f,
                ShowSubBar = false,
                FooterHeight = 52f,
                HorizontalPadding = 32f,
                CyanGlowAlpha = 0.13f,
                GoldGlowAlpha = 0.03f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 32);
            _header.Mount(_shell.TopBarSlot);

            MaterialLayout.AddVLayout(_shell.BodySlot, spacing: 14f, padding: new RectOffset(32, 32, 6, 16), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 1. 4-Card Runtime Key Shift, Vocal Range, Smart Capo & Song Speed Strip (94px)
            var strip = MaterialLayout.CreateChild(_shell.BodySlot, "TransposeCapoStrip");
            MaterialLayout.SetLayout(strip, height: 94f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(strip, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            MountKeyShiftTile(strip, out _keyShiftVal, out _keyShiftSub);
            MountVocalAutoFitTile(strip, out _vocalKicker, out _vocalVal, out _vocalSub, ApplyVocalAutoFit);
            MountSmartCapoTile(strip, out _capoVal, out _capoSub, out _capoModeChipBg, out _capoModeChipTxt, ToggleLobbySmartCapoMode);
            MountInfoTile(strip, "SONG SPEED [BLUE]", MaterialTokens.TextSecondary, out _speedVal, out _speedSub, CycleSongSpeed);

            // 2. Multi-Seat Ready Columns (flexH = 1)
            _columnsHost = MaterialLayout.CreateChild(_shell.BodySlot, "SeatColumnsGrid");
            MaterialLayout.SetLayout(_columnsHost, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(_columnsHost, spacing: 14f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);
        }

        private void MountKeyShiftTile(
            RectTransform parent,
            out TextMeshProUGUI valTxt,
            out TextMeshProUGUI subTxt)
        {
            var tile = MaterialLayout.CreatePanel(
                parent,
                "Tile_RuntimeKeyShift",
                MaterialTokens.BgTonal,
                radius: 14,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.34f),
                borderThickness: 1,
                raycastTarget: false);
            MaterialLayout.SetLayout(tile, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(tile, spacing: 3f, padding: new RectOffset(14, 14, 9, 9), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var k = MaterialLayout.CreateText(tile, "RUNTIME KEY SHIFT [-/+ · WHEEL]", 11.5f, MaterialTokens.Cyan, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(k, height: 15f, flexW: 1f, flexH: 0f);

            var ctrlRow = MaterialLayout.CreateChild(tile, "KeyShiftControls");
            MaterialLayout.SetLayout(ctrlRow, height: 32f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctrlRow, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            var minusBtn = MaterialLayout.CreatePanel(ctrlRow, "KeyShiftMinus", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.40f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(minusBtn, width: 32f, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(minusBtn, align: TextAnchor.MiddleCenter);
            var minusTxt = MaterialLayout.CreateText(minusBtn, "-", 20f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(minusTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(minusBtn, () => StepTranspose(-1));

            var valBtn = MaterialLayout.CreateChild(ctrlRow, "KeyShiftValueHitbox");
            MaterialLayout.SetLayout(valBtn, width: 0f, height: 30f, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddHLayout(valBtn, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            MaterialLayout.MakeInteractive(valBtn, () => StepTranspose(1));

            valTxt = MaterialLayout.CreateText(valBtn, string.Empty, 19f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: false);
            valTxt.raycastTarget = false;
            MaterialLayout.SetLayout(valTxt, width: 0f, height: 28f, flexW: 1f, flexH: 0f, minW: 0f);

            var plusBtn = MaterialLayout.CreatePanel(ctrlRow, "KeyShiftPlus", MaterialTokens.BgElevated, radius: 8, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.40f), borderThickness: 1, raycastTarget: true);
            MaterialLayout.SetLayout(plusBtn, width: 32f, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(plusBtn, align: TextAnchor.MiddleCenter);
            var plusTxt = MaterialLayout.CreateText(plusBtn, "+", 20f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(plusTxt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(plusBtn, () => StepTranspose(1));

            subTxt = MaterialLayout.CreateText(tile, string.Empty, 12.5f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(subTxt, height: 17f, flexW: 1f, flexH: 0f);
        }

        private static void MountVocalAutoFitTile(
            RectTransform parent,
            out TextMeshProUGUI kickerTxt,
            out TextMeshProUGUI valTxt,
            out TextMeshProUGUI subTxt,
            Action onClick)
        {
            var tile = MaterialLayout.CreatePanel(
                parent,
                "Tile_VocalistAutoFit",
                MaterialTokens.BgTonal,
                radius: 14,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.Sky, 0.42f),
                borderThickness: 1,
                raycastTarget: true);
            MaterialLayout.SetLayout(tile, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(tile, spacing: 3f, padding: new RectOffset(16, 16, 11, 10), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            kickerTxt = MaterialLayout.CreateText(tile, "VOCALIST RANGE · 1-CLICK AUTO-FIT", 11.5f, MaterialTokens.Sky, FontWeight.Bold, uppercase: true, allowOverflow: true);
            kickerTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(kickerTxt, height: 16f, flexW: 1f, flexH: 0f);

            valTxt = MaterialLayout.CreateText(tile, string.Empty, 21f, MaterialTokens.Sky, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(valTxt, height: MaterialLayout.SafeLineHeight(21f), flexW: 1f, flexH: 0f);

            subTxt = MaterialLayout.CreateText(tile, string.Empty, 12.5f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(subTxt, height: 18f, flexW: 1f, flexH: 0f);

            MaterialLayout.MakeInteractive(tile, onClick);
        }

        private static void MountSmartCapoTile(
            RectTransform parent,
            out TextMeshProUGUI valTxt,
            out TextMeshProUGUI subTxt,
            out Image modeChipBg,
            out TextMeshProUGUI modeChipTxt,
            Action onToggleMode)
        {
            var tile = MaterialLayout.CreatePanel(
                parent,
                "Tile_SmartCapo",
                MaterialTokens.BgTonal,
                radius: 14,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.EmeraldMint, 0.34f),
                borderThickness: 1,
                raycastTarget: true);
            MaterialLayout.SetLayout(tile, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(tile, spacing: 3f, padding: new RectOffset(14, 14, 9, 9), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var topRow = MaterialLayout.CreateChild(tile, "SmartCapoHead");
            MaterialLayout.SetLayout(topRow, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topRow, spacing: 6f, align: TextAnchor.MiddleLeft);

            var k = MaterialLayout.CreateText(topRow, "REAL GUITAR CAPO", 11.5f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(k, height: 16f, flexW: 1f, flexH: 0f);

            var chip = MaterialLayout.CreatePanel(topRow, "CapoModeChip", MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.20f), radius: 7);
            modeChipBg = chip.GetComponent<Image>();
            MaterialLayout.SetLayout(chip, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(chip, padding: new RectOffset(7, 7, 0, 0), align: TextAnchor.MiddleCenter);
            modeChipTxt = MaterialLayout.CreateText(chip, "KEEP CAPO", 10.5f, MaterialTokens.EmeraldBright, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(modeChipTxt, height: 14f, flexW: 0f, flexH: 0f);

            valTxt = MaterialLayout.CreateText(tile, string.Empty, 20f, MaterialTokens.EmeraldMint, FontWeight.Heavy, uppercase: true, allowOverflow: false);
            valTxt.enableAutoSizing = true;
            valTxt.fontSizeMin = 13.5f;
            valTxt.fontSizeMax = 20.5f;
            MaterialLayout.SetLayout(valTxt, height: MaterialLayout.SafeLineHeight(21f), flexW: 1f, flexH: 0f);

            subTxt = MaterialLayout.CreateText(tile, string.Empty, 12.5f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(subTxt, height: 18f, flexW: 1f, flexH: 0f);

            MaterialLayout.MakeInteractive(tile, onToggleMode);
        }

        private static void MountInfoTile(
            RectTransform parent,
            string kicker,
            Color accent,
            out TextMeshProUGUI valTxt,
            out TextMeshProUGUI subTxt,
            Action? onClick)
        {
            var tile = MaterialLayout.CreatePanel(
                parent,
                $"Tile_{kicker}",
                MaterialTokens.BgTonal,
                radius: 14,
                borderColor: MaterialTokens.WithAlpha(accent, 0.34f),
                borderThickness: 1,
                raycastTarget: onClick != null);
            MaterialLayout.SetLayout(tile, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(tile, spacing: 3f, padding: new RectOffset(16, 16, 11, 10), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var k = MaterialLayout.CreateText(tile, kicker, 12f, accent, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(k, height: 16f, flexW: 1f, flexH: 0f);

            valTxt = MaterialLayout.CreateText(tile, string.Empty, 23f, accent == MaterialTokens.TextSecondary ? MaterialTokens.TextBright : accent, FontWeight.Heavy, uppercase: true);
            MaterialLayout.SetLayout(valTxt, height: MaterialLayout.SafeLineHeight(23f), flexW: 1f, flexH: 0f);

            subTxt = MaterialLayout.CreateText(tile, string.Empty, 13f, MaterialTokens.TextSecondary, FontWeight.Regular);
            MaterialLayout.SetLayout(subTxt, height: 18f, flexW: 1f, flexH: 0f);

            if (onClick != null)
            {
                MaterialLayout.MakeInteractive(tile, onClick);
            }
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

            _humanPlayers = PlayerContainer.Players.Where(p => !p.Profile.IsBot).ToList();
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

            int validYear = song != null && song.YearAsNumber > 0 && song.YearAsNumber < 3000 ? song.YearAsNumber : 0;
            string titleStr = song != null
                ? $"{song.Name.Original}  —  {song.Artist.Original}" + (validYear > 0 ? $" ({validYear})" : string.Empty)
                : "PRE-SONG LOBBY";

            float guideVocVol = SettingsManager.Settings?.VocalsVolume?.Value ?? 1f;
            bool guideMuted = LiveVocalMixerState.IsMuted(guideVocVol);
            Color guideCol = guideMuted
                ? MaterialTokens.Amber
                : guideVocVol < 0.95f
                    ? MaterialTokens.Sky
                    : MaterialTokens.EmeraldMint;

            string pillLabel = YARG.Online.OnlineSessionManager.IsOnline
                ? $"ONLINE BAND {dot} {totalSeatsReady} / {totalSeatsCount} READY"
                : $"1-CLICK READY {dot} {readyCount} / {Math.Max(1, _humanPlayers.Count)} READY";

            var headerPills = new List<HeaderPillItem>
            {
                new HeaderPillItem(
                    LiveVocalMixerState.FormatGuideVocalsPill(guideVocVol),
                    guideCol,
                    MaterialTokens.WithAlpha(guideCol, 0.16f),
                    CycleLobbyGuideVocals),
            };
            if (song != null && YARG.Online.OnlineSessionManager.IsOnline && YARG.Online.OnlineSessionManager.ConnectedPeerCount > 1)
            {
                var own = YARG.Online.OnlineSessionManager.EvaluateSongOwnership(song.Hash);
                if (!own.RealGuitarTabConsistent)
                {
                    headerPills.Add(new HeaderPillItem(
                        "DIFF REAL GUITAR TAB · CHECK VERSION",
                        MaterialTokens.AmberSoft,
                        MaterialTokens.WithAlpha(MaterialTokens.Amber, 0.20f)));
                }
            }

            headerPills.Add(new HeaderPillItem(
                pillLabel,
                YARG.Online.OnlineSessionManager.IsOnline && !YARG.Online.OnlineSessionManager.LocalReady
                    ? MaterialTokens.AmberSoft
                    : MaterialTokens.EmeraldBright,
                MaterialTokens.WithAlpha(
                    YARG.Online.OnlineSessionManager.IsOnline && !YARG.Online.OnlineSessionManager.LocalReady
                        ? MaterialTokens.Amber
                        : MaterialTokens.Emerald,
                    0.16f),
                YARG.Online.OnlineSessionManager.IsOnline ? () => YARG.Online.OnlineSessionManager.ToggleLocalReady() : (Action?) null));

            _header.Bind(new TopHeaderProps
            {
                Title = titleStr,
                TitleFontSize = 32f,
                RightPills = headerPills,
            });

            BindTransposeAndCapoStrip(song, dot);
            BindSeatColumns(song, dot);

            string backLabel = YARG.Tour.TourSessionManager.HasStartedGigSetlist
                ? "Forfeit Gig"
                : YARG.Tour.TourSessionManager.HasActiveGig
                    ? "Cancel Gig"
                    : "Back to Library";

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.Emerald, "1-Click Ready / Start", OnFretGreen),
                    new FretHintItem(MaterialTokens.Crimson, backLabel, OnFretRed),
                    new FretHintItem(MaterialTokens.Gold, "Key Shift (-/+)", OnFretYellow),
                    new FretHintItem(MaterialTokens.Blue, "Song Speed", OnFretBlue),
                    new FretHintItem(MaterialTokens.Amber, "Sit Out This Song", OnFretOrange),
                },
                RightCaption = FretShiftBranding.FooterAttribution,
            });
        }

        private void BindTransposeAndCapoStrip(SongEntry? song, string dot)
        {
            _keyShiftVal.text = _currentTranspose == 0
                ? "ORIGINAL KEY (0 ST)"
                : $"{_currentTranspose:+#;-#;0} SEMITONES";
            _keyShiftSub.text = "FretShift Runtime DSP · Drums unshifted";

            bool hasVocals = song != null && (song.HasInstrument(Instrument.Vocals) || song.HasInstrument(Instrument.Harmony));
            BindVocalAutoFitTile(song, hasVocals, dot);

            bool keepStandard = SettingsManager.Settings?.RealGuitarKeepStandardTuning?.Value ?? true;
            bool smartCapo = SettingsManager.Settings?.RealGuitarSmartCapoSubtraction?.Value ?? false;
            _capoModeChipTxt.text = smartCapo ? "AUTO-DROP" : "KEEP CAPO";
            _capoModeChipTxt.color = smartCapo ? MaterialTokens.CyanDarkText : MaterialTokens.EmeraldBright;
            _capoModeChipBg.color = smartCapo ? MaterialTokens.Gold : MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.22f);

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
                if (!smartCapo)
                {
                    _capoVal.text = plan.FormatCapoStatusBanner();
                    _capoVal.color = MaterialTokens.EmeraldMint;
                    _capoSub.text = plan.OriginalCapo > 0
                        ? $"Keep Capo on Fret {plan.OriginalCapo} {dot} Original shapes (Click for Auto-Drop)"
                        : $"Pure Digital Transpose {dot} Click for Smart Capo Auto-Drop";
                }
                else
                {
                    _capoVal.text = plan.FormatCapoStatusBanner();
                    _capoVal.color = plan.CapoDrop > 0 ? MaterialTokens.Gold : MaterialTokens.EmeraldMint;
                    _capoSub.text = $"Chart Capo {plan.OriginalCapo} + {_currentTranspose:+#;-#;0} st -> Monitor {plan.GuitarMonitorShift:+#;-#;0} st";
                }
            }
            else
            {
                _capoVal.text = _currentTranspose == 0
                    ? "STANDARD E · DIRECT"
                    : $"OPEN NECK · DIGITAL SHIFT {_currentTranspose:+#;-#;0} ST";
                _capoVal.color = smartCapo ? MaterialTokens.Gold : MaterialTokens.EmeraldMint;
                _capoSub.text = smartCapo
                    ? $"Smart Capo: Auto-Drop ON {dot} Click for Keep Capo"
                    : $"Keep Original Capo (Digital Shift) {dot} Click for Auto-Drop";
            }

            int spdPct = Mathf.RoundToInt(_songSpeed * 100f);
            bool ranked = spdPct >= 100 && !GlobalVariables.State.IsPractice;
            _speedVal.text = ranked ? $"{spdPct}% RANKED" : $"{spdPct}% {(GlobalVariables.State.IsPractice ? "PRACTICE" : "UNRANKED")}";
            _speedSub.text = ranked ? $"Cash & Trophies ON {dot} Click/[BLUE] to change" : "Practice / reduced speed mode";
        }

        private void BindSeatColumns(SongEntry? song, string dot)
        {
            _columnsHost.DestroyChildren();

            if (_humanPlayers.Count == 0)
            {
                var empty = MaterialLayout.CreatePanel(_columnsHost, "NoSeatedPlayers", MaterialTokens.BgTonal, radius: 18);
                MaterialLayout.SetLayout(empty, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(empty, spacing: 14f, padding: new RectOffset(40, 40, 40, 40), align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);

                MaterialLayout.CreateText(empty, "NO HUMAN PLAYERS SEATED YET", 30f, MaterialTokens.TextPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
                MaterialLayout.CreateText(empty, "Press [START] at Main Menu or open Profiles & Bindings to connect a controller before starting.", 16f, MaterialTokens.TextSecondary, FontWeight.Regular, TextAlignmentOptions.Center, wrap: true);

                var joinBtn = new FretActionButton(height: 54f, fontSize: 22f, padX: 28);
                joinBtn.Mount(empty);
                joinBtn.Bind(new FretActionButtonProps("OPEN PROFILES & LINEUP", FretButtonVariant.PrimaryCyan, MaterialTokens.Emerald, () => MenuManager.Instance.PushMenu(MenuManager.Menu.ProfileList)));
                return;
            }

            Color[] seatAccents = { MaterialTokens.EmeraldMint, MaterialTokens.Gold, MaterialTokens.Cyan, MaterialTokens.SkySoft };
            var standardDiffs = new (Difficulty Diff, string Label)[]
            {
                (Difficulty.Easy, "EASY"),
                (Difficulty.Medium, "MEDIUM"),
                (Difficulty.Hard, "HARD"),
                (Difficulty.Expert, "EXPERT"),
            };
            var proGuitarDiffs = new (Difficulty Diff, string Label)[]
            {
                (Difficulty.Easy, "BEGINNER"),
                (Difficulty.Medium, "MEDIUM"),
                (Difficulty.Hard, "HARD"),
                (Difficulty.Expert, "EXPERT TAB"),
            };

            for (int i = 0; i < _humanPlayers.Count; i++)
            {
                var player = _humanPlayers[i];
                var profile = player.Profile;
                var account = AccountContainer.GetActiveAccount(profile.Id);
                var badge = account != null ? AccountContainer.GetEquippedBadge(account.Id) : null;
                bool isFocusedCol = i == _focusedSeatIndex;
                bool isUncharted = _unchartedProfileIds.Contains(profile.Id);
                bool sittingOut = IsSeatSittingOut(profile.Id);
                Color accent = seatAccents[i % seatAccents.Length];
                var canonicalParts = LobbyInstrumentResolver.GetCanonicalChartedParts(song, profile.GameMode);
                bool canSwitchParts = !isUncharted && canonicalParts.Count > 1;

                var colCard = MaterialLayout.CreatePanel(
                    _columnsHost,
                    $"SeatCol_{i}",
                    MaterialTokens.BgTonal,
                    radius: 18,
                    borderColor: isFocusedCol ? MaterialTokens.Cyan : MaterialTokens.Hairline,
                    borderThickness: isFocusedCol ? 2 : 1,
                    raycastTarget: true);
                MaterialLayout.SetLayout(colCard, width: 100f, flexW: 1f, flexH: 1f);
                var cg = colCard.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = sittingOut ? 0.54f : 1f;

                MaterialLayout.AddVLayout(colCard, spacing: 9f, padding: new RectOffset(18, 18, 15, 15), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

                // Seat Header: Player Name + Badge
                var head = MaterialLayout.CreateChild(colCard, "Head");
                MaterialLayout.SetLayout(head, height: 32f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(head, spacing: 8f, align: TextAnchor.MiddleLeft);

                string seatDisplayName = account?.DisplayName ?? profile.Name;
                var nm = MaterialLayout.CreateText(head, seatDisplayName, 23f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
                MaterialLayout.SetLayout(nm, height: MaterialLayout.SafeLineHeight(23f), flexW: 1f, flexH: 0f);

                if (badge != null)
                {
                    var bTxt = MaterialLayout.CreateText(head, badge.Tag, 12.5f, MaterialTokens.Hex(badge.ColorHex), FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
                    MaterialLayout.SetLayout(bTxt, height: 20f, flexW: 0f, flexH: 0f);
                }

                // Clickable Part Switcher Pill (cycles ONLY instruments actually charted for this GameMode on this song!)
                Color partCol = isUncharted ? MaterialTokens.AmberSoft : accent;
                var partPill = MaterialLayout.CreatePanel(
                    colCard,
                    "PartSwitcherPill",
                    MaterialTokens.BgWell,
                    radius: 9,
                    borderColor: MaterialTokens.WithAlpha(partCol, canSwitchParts ? 0.52f : 0.24f),
                    borderThickness: 1,
                    raycastTarget: true);
                MaterialLayout.SetLayout(partPill, height: 32f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(partPill, spacing: 6f, padding: new RectOffset(11, 11, 0, 0), align: TextAnchor.MiddleLeft);

                string partLabel = isUncharted
                    ? $"NO {profile.GameMode.ToString().ToUpperInvariant()} PART"
                    : LobbyInstrumentResolver.FormatSeatPartLabel(song, profile);
                var instTxt = MaterialLayout.CreateText(
                    partPill,
                    canSwitchParts ? $"{partLabel}  ▾" : partLabel,
                    12.5f,
                    partCol,
                    FontWeight.Heavy,
                    uppercase: true);
                instTxt.characterSpacing = 0.8f;
                MaterialLayout.SetLayout(instTxt, height: 18f, flexW: 1f, flexH: 0f);

                if (canSwitchParts)
                {
                    int activePartIdx = profile.GameMode is GameMode.Vocals or GameMode.PartyVocals
                        ? (profile.PartyVocalsChartPreference == PartyVocalsChartPreference.Solo ? 0 : 1)
                        : Math.Max(0, canonicalParts.IndexOf(profile.CurrentInstrument));
                    var partCountTxt = MaterialLayout.CreateText(
                        partPill,
                        $"PART {Math.Min(activePartIdx + 1, canonicalParts.Count)}/{canonicalParts.Count}",
                        10.5f,
                        MaterialTokens.TextSecondary,
                        FontWeight.Bold,
                        TextAlignmentOptions.MidlineRight,
                        uppercase: true,
                        allowOverflow: true);
                    MaterialLayout.SetLayout(partCountTxt, height: 16f, flexW: 0f, flexH: 0f);
                }

                int capturedColIdx = i;
                var capturedProfForPart = profile;
                string capturedSeatName = seatDisplayName;
                MaterialLayout.MakeInteractive(partPill, () =>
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
                        PlayerContainer.SaveProfiles();
                        ToastManager.ToastInformation($"{capturedSeatName}: {nextPartLbl}");
                        RefreshScreen();
                    }
                    else
                    {
                        ToastManager.ToastInformation($"Only {nextPartLbl} is charted for {capturedSeatName} on this song.");
                    }
                });

                // Vertical Difficulty Stack
                var diffs = profile.GameMode == GameMode.ProGuitar ? proGuitarDiffs : standardDiffs;
                foreach (var (diff, lbl) in diffs)
                {
                    bool diffCharted = !isUncharted && (song == null || LobbyInstrumentResolver.HasPlayableDifficulty(song, profile.CurrentInstrument, diff));
                    bool selected = !isUncharted && profile.CurrentDifficulty == diff;
                    var btn = MaterialLayout.CreatePanel(
                        colCard,
                        $"Diff_{diff}",
                        selected ? MaterialTokens.Cyan : MaterialTokens.BgWell,
                        radius: 11,
                        raycastTarget: diffCharted);
                    MaterialLayout.SetLayout(btn, height: 50f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(btn, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);
                    if (!diffCharted)
                    {
                        btn.gameObject.AddComponent<CanvasGroup>().alpha = 0.34f;
                    }

                    var dLbl = MaterialLayout.CreateText(
                        btn,
                        lbl,
                        20.5f,
                        selected ? MaterialTokens.CyanDarkText : MaterialTokens.TextLight,
                        FontWeight.Heavy,
                        uppercase: true);
                    MaterialLayout.SetLayout(dLbl, height: 26f, flexW: 1f, flexH: 0f);

                    if (diffCharted)
                    {
                        var capturedDiff = diff;
                        var capturedProf = profile;
                        MaterialLayout.MakeInteractive(btn, () =>
                        {
                            _focusedSeatIndex = capturedColIdx;
                            _sittingOutProfileIds.Remove(capturedProf.Id);
                            capturedProf.CurrentDifficulty = capturedDiff;
                            capturedProf.DifficultyFallback = capturedDiff;
                            PlayerContainer.SaveProfiles();
                            if (YARG.Online.OnlineSessionManager.IsOnline)
                            {
                                YARG.Online.OnlineSessionManager.SyncLocalSeatsToSession();
                            }
                            RefreshScreen();
                        });
                    }
                }

                MaterialLayout.CreateSpacer(colCard, flexH: true);

                // Engine / Note well
                var noteWell = MaterialLayout.CreatePanel(colCard, "EngineNote", MaterialTokens.BgWell, radius: 10);
                MaterialLayout.SetLayout(noteWell, height: 44f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(noteWell, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);

                string noteStr = isUncharted
                    ? "No charted part for this mode on this track"
                    : profile.GameMode == GameMode.ProGuitar
                        ? (song != null && song.HasRealGuitarLink
                            ? "Tab Real Guitar · Capo & DSP Ready"
                            : "RB3 Pro Guitar Chart · Full Notes Ready")
                        : profile.CurrentInstrument == Instrument.FourLaneDrums || profile.CurrentInstrument == Instrument.ProDrums
                            ? "Drums stem exempt from pitch shift"
                            : "Default Engine · Press [GREEN] to launch";
                var noteTxt = MaterialLayout.CreateText(noteWell, noteStr, 12.5f, isUncharted ? MaterialTokens.AmberSoft : MaterialTokens.TextSecondary, FontWeight.Regular, wrap: true);
                MaterialLayout.SetLayout(noteTxt, flexW: 1f, flexH: 0f);

                // Bottom READY / SITTING OUT / NOT CHARTED · SITTING OUT Bar
                var readyBar = MaterialLayout.CreatePanel(
                    colCard,
                    "ReadyBar",
                    sittingOut ? MaterialTokens.WithAlpha(MaterialTokens.Amber, 0.18f) : MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.22f),
                    radius: 10,
                    raycastTarget: true);
                MaterialLayout.SetLayout(readyBar, height: 44f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(readyBar, spacing: 8f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);

                if (!sittingOut)
                {
                    var ck = MaterialLayout.CreateChild(readyBar, "CheckIcon");
                    MaterialLayout.SetLayout(ck, width: 16f, height: 16f, flexW: 0f, flexH: 0f);
                    var ckImg = ck.gameObject.AddComponent<Image>();
                    ckImg.sprite = MaterialTokens.GetCheckmarkSprite();
                    ckImg.color = MaterialTokens.EmeraldBright;
                    ckImg.raycastTarget = false;
                }

                string readyText = isUncharted
                    ? "NOT CHARTED · SITTING OUT"
                    : sittingOut
                        ? "SITTING OUT"
                        : "READY";
                var rTxt = MaterialLayout.CreateText(
                    readyBar,
                    readyText,
                    isUncharted ? 14.5f : 18f,
                    sittingOut ? MaterialTokens.AmberSoft : MaterialTokens.EmeraldBright,
                    FontWeight.Heavy,
                    TextAlignmentOptions.Center,
                    uppercase: true,
                    allowOverflow: true);
                rTxt.characterSpacing = isUncharted ? 1.1f : 2.0f;
                MaterialLayout.SetLayout(rTxt, height: 24f, flexW: 0f, flexH: 0f);

                MaterialLayout.MakeInteractive(readyBar, () =>
                {
                    _focusedSeatIndex = capturedColIdx;
                    LoadGameplay();
                });
            }

            // Append read-only Remote Bandmate seat cards during Online Co-Op
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                var remoteSeats = YARG.Online.OnlineSessionManager.GetRemoteSeats();
                for (int r = 0; r < remoteSeats.Count; r++)
                {
                    var rs = remoteSeats[r];
                    Color rAccent = seatAccents[(_humanPlayers.Count + r) % seatAccents.Length];
                    bool isHostSeat = rs.OwnerPeerId == YARG.Core.Networking.Transport.NetPeerId.Host.Value;

                    var rCard = MaterialLayout.CreatePanel(
                        _columnsHost,
                        $"RemoteSeatCol_{rs.SeatId}",
                        MaterialTokens.BgWell,
                        radius: 18,
                        borderColor: MaterialTokens.WithAlpha(rAccent, 0.48f),
                        borderThickness: 1,
                        raycastTarget: false);
                    MaterialLayout.SetLayout(rCard, width: 100f, flexW: 1f, flexH: 1f);
                    MaterialLayout.AddVLayout(rCard, spacing: 10f, padding: new RectOffset(18, 18, 16, 16), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

                    var rHead = MaterialLayout.CreateChild(rCard, "RemoteHead");
                    MaterialLayout.SetLayout(rHead, height: 34f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(rHead, spacing: 8f, align: TextAnchor.MiddleLeft);

                    var rName = MaterialLayout.CreateText(rHead, rs.DisplayName, 22f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true);
                    MaterialLayout.SetLayout(rName, height: MaterialLayout.SafeLineHeight(22f), flexW: 1f, flexH: 0f);

                    var rRole = MaterialLayout.CreateText(rHead, isHostSeat ? "HOST" : "ONLINE", 12f, MaterialTokens.Cyan, FontWeight.Bold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
                    MaterialLayout.SetLayout(rRole, height: 20f, flexW: 0f, flexH: 0f);

                    var rInst = MaterialLayout.CreateText(rCard, rs.Instrument.ToString().ToUpperInvariant(), 13f, rAccent, FontWeight.Bold, uppercase: true);
                    rInst.characterSpacing = 1.2f;
                    MaterialLayout.SetLayout(rInst, height: 18f, flexW: 1f, flexH: 0f);

                    var rDiffs = rs.GameMode == GameMode.ProGuitar ? proGuitarDiffs : standardDiffs;
                    foreach (var (diff, lbl) in rDiffs)
                    {
                        bool sel = rs.Difficulty == diff;
                        var row = MaterialLayout.CreatePanel(
                            rCard,
                            $"RemoteDiff_{diff}",
                            sel ? MaterialTokens.WithAlpha(rAccent, 0.28f) : MaterialTokens.WithAlpha(MaterialTokens.BgTonal, 0.6f),
                            radius: 11,
                            raycastTarget: false);
                        MaterialLayout.SetLayout(row, height: 48f, flexW: 1f, flexH: 0f);
                        MaterialLayout.AddHLayout(row, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);

                        var rowTxt = MaterialLayout.CreateText(row, lbl, 19f, sel ? MaterialTokens.TextBright : MaterialTokens.TextMuted, FontWeight.Heavy, uppercase: true);
                        MaterialLayout.SetLayout(rowTxt, height: 24f, flexW: 1f, flexH: 0f);
                    }

                    MaterialLayout.CreateSpacer(rCard, flexH: true);

                    var rBar = MaterialLayout.CreatePanel(
                        rCard,
                        "RemoteReadyBar",
                        rs.IsReady
                            ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.16f)
                            : MaterialTokens.WithAlpha(MaterialTokens.Amber, 0.18f),
                        radius: 10,
                        raycastTarget: false);
                    MaterialLayout.SetLayout(rBar, height: 44f, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(rBar, spacing: 8f, align: TextAnchor.MiddleCenter);

                    string statusLbl = !rs.IsReady
                        ? "NOT READY"
                        : (isHostSeat ? "ONLINE HOST READY" : "REMOTE READY");
                    var rStatus = MaterialLayout.CreateText(rBar, statusLbl, 16f, rs.IsReady ? MaterialTokens.Cyan : MaterialTokens.AmberSoft, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
                    rStatus.characterSpacing = 1.6f;
                    MaterialLayout.SetLayout(rStatus, height: 22f, flexW: 0f, flexH: 0f);
                }
            }
        }

        // ---- Locked 5-Fret Actions ----

        protected override void OnNavigateVertical(int delta)
        {
            if (_humanPlayers.Count == 0) return;
            var profile = _humanPlayers[_focusedSeatIndex].Profile;
            if (_unchartedProfileIds.Contains(profile.Id)) return;
            var song = GlobalVariables.State.CurrentSong;
            Difficulty[] order = { Difficulty.Easy, Difficulty.Medium, Difficulty.Hard, Difficulty.Expert };
            var chartedOrder = order
                .Where(d => song == null || LobbyInstrumentResolver.HasPlayableDifficulty(song, profile.CurrentInstrument, d))
                .ToArray();
            if (chartedOrder.Length == 0) return;

            int idx = Array.IndexOf(chartedOrder, profile.CurrentDifficulty);
            if (idx < 0) idx = chartedOrder.Length - 1;
            int next = Mathf.Clamp(idx + delta, 0, chartedOrder.Length - 1);
            if (profile.CurrentDifficulty != chartedOrder[next])
            {
                profile.CurrentDifficulty = chartedOrder[next];
                profile.DifficultyFallback = chartedOrder[next];
                PlayerContainer.SaveProfiles();
                if (YARG.Online.OnlineSessionManager.IsOnline)
                {
                    YARG.Online.OnlineSessionManager.SyncLocalSeatsToSession();
                }
                RefreshScreen();
            }
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (_humanPlayers.Count <= 1)
            {
                // Single-player ergonomic Left/Right direct Key Shift stepping
                StepTranspose(delta);
                return;
            }
            _focusedSeatIndex = ((_focusedSeatIndex + delta) % _humanPlayers.Count + _humanPlayers.Count) % _humanPlayers.Count;
            RefreshScreen();
        }

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            // Scroll Up (direction < 0) raises pitch (+1 st), Scroll Down (direction > 0) lowers pitch (-1 st)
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
                // Backing out before Song #1 cancels only this single gig attempt cleanly (keeps ActiveTourId intact!)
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
                ToastManager.ToastWarning($"No {prof.GameMode} part is charted on this song — seat is sitting out.");
                return;
            }

            if (!_sittingOutProfileIds.Remove(prof.Id))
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
        }

        private (PlayerAccountRecord? Account, int MinMidi, int MaxMidi) ResolveLobbyVocalistRange()
        {
            // 1. Prefer an active seated human Vocals / PartyVocals player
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

            // 2. Fall back to primary seated human player or active CouchSession account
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

        private void BindVocalAutoFitTile(SongEntry? song, bool hasVocals, string dot)
        {
            if (song == null || !hasVocals)
            {
                _vocalKicker.text = "VOCALIST RANGE";
                _vocalVal.text = "INSTRUMENTAL";
                _vocalVal.color = MaterialTokens.TextSecondary;
                _vocalSub.text = "No vocal chart on this track";
                return;
            }

            var (singerAcc, minMidi, maxMidi) = ResolveLobbyVocalistRange();
            string rangeStr = VocalAutoFitCalculator.FormatRange(minMidi, maxMidi);
            string hashKey = song.Hash.ToString();

            if (!_vocalProfileCache.TryGetValue(hashKey, out var profile))
            {
                EnsureVocalProfileLoadedAsync(song).Forget();
                _vocalKicker.text = $"VOCALIST RANGE {dot} {rangeStr}";
                _vocalVal.text = _currentTranspose == 0 ? $"SCANNING ({rangeStr})..." : $"SHIFTED {_currentTranspose:+#;-#;0} ST";
                _vocalVal.color = MaterialTokens.Sky;
                _vocalSub.text = "Analyzing vocal melody pitches...";
                return;
            }

            if (!profile.HasPitchedVocals)
            {
                _vocalKicker.text = "VOCALIST RANGE";
                _vocalVal.text = "TALKIES ONLY";
                _vocalVal.color = MaterialTokens.Sky;
                _vocalSub.text = "Unpitched / rap vocal chart (any key fits)";
                return;
            }

            var fit = VocalAutoFitCalculator.Evaluate(profile, minMidi, maxMidi, _currentTranspose);
            string octHint = fit.RecommendedOctaveOffset != 0
                ? $" ({fit.RecommendedOctaveOffset:+#;-#;0} oct)"
                : string.Empty;

            if (_currentTranspose == fit.BestSemitones)
            {
                _vocalKicker.text = singerAcc != null
                    ? $"AUTO-FIT OPTIMAL {dot} {singerAcc.DisplayName.ToUpperInvariant()}"
                    : $"AUTO-FIT OPTIMAL {dot} {rangeStr}";
                _vocalVal.text = _currentTranspose == 0
                    ? $"{fit.CurrentFitPercent}% IN RANGE ({rangeStr})"
                    : $"{fit.CurrentFitPercent}% FIT ({_currentTranspose:+#;-#;0} ST)";
                _vocalVal.color = MaterialTokens.EmeraldBright;
                string songSpan = VocalAutoFitCalculator.FormatRange(
                    Math.Clamp(fit.SongMinMidi + _currentTranspose, 0, 127),
                    Math.Clamp(fit.SongMaxMidi + _currentTranspose, 0, 127));
                _vocalSub.text = $"Melody {songSpan}{octHint} {dot} Optimal for {rangeStr}";
            }
            else
            {
                _vocalKicker.text = $"VOCALIST RANGE {dot} CLICK TO AUTO-FIT";
                _vocalVal.text = $"{fit.CurrentFitPercent}% -> {fit.BestFitPercent}% FIT ({fit.BestSemitones:+#;-#;0} ST)";
                _vocalVal.color = MaterialTokens.Sky;
                _vocalSub.text = $"{rangeStr}{octHint} {dot} 1-Click applies {fit.BestSemitones:+#;-#;0} st";
            }
        }

        private void ApplyVocalAutoFit()
        {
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
                // Synchronous fallback if clicked within the first few milliseconds before background scan finishes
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
                ToastManager.ToastInformation("Talkie / unpitched vocal track — all keys fit 100%!");
                return;
            }

            var (_, minMidi, maxMidi) = ResolveLobbyVocalistRange();
            string rangeStr = VocalAutoFitCalculator.FormatRange(minMidi, maxMidi);
            var fit = VocalAutoFitCalculator.Evaluate(profile, minMidi, maxMidi, _currentTranspose);

            if (_currentTranspose == fit.BestSemitones)
            {
                ToastManager.ToastInformation($"Already at optimal key for {rangeStr} ({fit.BestFitPercent}% fit at {_currentTranspose:+#;-#;0} st).");
                return;
            }

            int beforePct = fit.CurrentFitPercent;
            _currentTranspose = fit.BestSemitones;
            SongTransposeContainer.SetTransposeSemitones(hashKey, _currentTranspose, song.RealGuitarDefaultTranspose);
            RefreshScreen();

            string keyText = _currentTranspose == 0 ? "Original Key (0 st)" : $"{_currentTranspose:+#;-#;0} st";
            ToastManager.ToastSuccess($"Auto-Fit My Voice ({rangeStr}): {keyText} ({beforePct}% -> {fit.BestFitPercent}% fit)!");
        }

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
                ? "Smart Capo: AUTO-DROP enabled (lowers capo fret first on negative key shifts)"
                : "Keep Original Capo (Pure Digital Transpose — keep capo in place, full monitor shift)");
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
                ToastManager.ToastWarning("No seated player has a charted part on this song — switch game mode or pick another song.");
                return;
            }

            // Apply sitting-out state cleanly for this song (including any seat with zero charted parts)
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
