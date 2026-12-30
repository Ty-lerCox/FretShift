#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Helpers.Extensions;
using YARG.Menu.MusicLibrary;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Song;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Menu
{
    /// <summary>
    /// FretShift AAA UI v3 Screen V3-01B ("Choose How to Play" - Game Modes):
    /// 4 sculptural M3 Expressive media cards with high-DPI photographic upper windows for
    /// Band Tour, Quickplay, Online Band, and Practice Studio, Warm Alabaster (#F6F3EC) 10-foot
    /// inverted focus lift, quick top pills for Career Lists / Replays / Account / Shop,
    /// and canonical 5-Fret Guitar legend.
    /// </summary>
    public class GameModesMenu : MaterialScreenBase
    {
        private sealed class ModeCardRefs
        {
            public int Index;
            public RectTransform Root = null!;
            public SdfRoundedImage CardBg = null!;
            public SdfRoundedRawImage MediaArt = null!;
            public SdfRoundedImage IconBadgeBg = null!;
            public Image? IconImg;
            public TextMeshProUGUI KickerTxt = null!;
            public TextMeshProUGUI TitleTxt = null!;
            public TextMeshProUGUI DescTxt = null!;
            public SdfRoundedImage StatPillBg = null!;
            public Image? StatIconImg;
            public TextMeshProUGUI StatTxt = null!;
            public RectTransform FocusCtaRoot = null!;
            public TextMeshProUGUI FocusCtaTxt = null!;
            public string CtaLabel = string.Empty;
            public Action? OnConfirm;
        }

        [SerializeField]
        private TextMeshProUGUI? _versionText;

        private MaterialScreenShell _shell = null!;
        private TopHeaderBar _header = null!;
        private readonly List<ModeCardRefs> _cards = new(4);
        private int _focusedIndex;

        protected override MenuManager.Menu? AutoConfigureMenuType => MenuManager.Menu.GameModes;
        protected override bool UseV3Native1080pCanvas => true;

        private void Start()
        {
            if (_versionText != null && GlobalVariables.Instance != null)
            {
                _versionText.text = GlobalVariables.Instance.CurrentVersion;
            }
        }

        protected override void OnScreenOpened()
        {
            _focusedIndex = 0;
        }

        protected override void OnBuildScreen(RectTransform host)
        {
            _shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 84f,
                ShowSubBar = false,
                FooterHeight = 58f,
                HorizontalPadding = 68f,
                BackdropTexture = V3AssetCache.GetMainMenuStageBackdrop(),
                BackdropAlpha = 0.34f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.14f,
                GoldGlowAlpha = 0.06f,
            });
            _shell.Mount(host);

            _header = new TopHeaderBar(padX: 68);
            _header.Mount(_shell.TopBarSlot);

            var grid = MaterialLayout.CreateChild(_shell.BodySlot, "Modes4ColGrid");
            MaterialLayout.SetLayout(grid, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(
                grid,
                spacing: 26f,
                padding: new RectOffset(68, 68, 22, 24),
                align: TextAnchor.MiddleCenter,
                expandWidth: true,
                expandHeight: true);

            _cards.Clear();
            _cards.Add(BuildModeCard(
                grid, 0,
                "Continue Career", "Band Tour",
                "Headline classic venues across 5 eras, commit to curated or artist tours, and grow your fanbase.",
                "stadium", "star", V3AssetCache.GetVenueCardTexture(3),
                "Enter Tour", BandTour));

            _cards.Add(BuildModeCard(
                grid, 1,
                "Full Library", "Quickplay",
                "Jump straight into any song with saved per-song runtime key transpose and original capo preservation.",
                "library_music", "queue_music", V3AssetCache.GetQuickplayStudioBackdrop(),
                "Open Library", OpenQuickplay));

            _cards.Add(BuildModeCard(
                grid, 2,
                "Co-Op Multiplayer", "Online Band",
                "Host a room with a 1-click invite link or join friends over Tailscale, Direct IP, or local LAN.",
                "groups", "wifi_tethering", V3AssetCache.GetOnlineStageBackdrop(),
                "Open Band Room", OpenOnlineLobby));

            _cards.Add(BuildModeCard(
                grid, 3,
                "Woodshedding", "Practice Studio",
                "Loop tough riffs at 50% to 100% speed with pitch-preserved audio and Real Guitar fret drills.",
                "school", "speed", V3AssetCache.GetGearShopStudioBackdrop(),
                "Enter Practice", Practice));
        }

        private ModeCardRefs BuildModeCard(
            RectTransform parent,
            int index,
            string kicker,
            string title,
            string description,
            string badgeIcon,
            string statIcon,
            Texture? mediaTex,
            string ctaLabel,
            Action onConfirm)
        {
            var cardSdf = MaterialLayout.CreateSdfSurface(
                parent,
                $"ModeCard_{index}_{title}",
                MaterialTokens.SurfaceContainerLow,
                radius: 36f,
                shadowSoftness: 30f,
                shadowOffsetY: -14f,
                shadowAlpha: 0.44f,
                raycastTarget: true);
            MaterialLayout.SetLayout(cardSdf, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(
                cardSdf,
                spacing: 0f,
                padding: new RectOffset(18, 18, 18, 18),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            // Upper Photographic Media Window (288px)
            var mediaWrap = MaterialLayout.CreateChild(cardSdf.rectTransform, "MediaWindow");
            MaterialLayout.SetLayout(mediaWrap, height: 288f, flexW: 1f, flexH: 0f);

            var art = MaterialLayout.CreateSdfArt(
                mediaWrap,
                "Photo",
                radius: 26f,
                texture: mediaTex ?? V3AssetCache.GetTourArenaBackdrop(),
                shadowSoftness: 0f,
                shadowAlpha: 0f);
            MaterialLayout.Stretch(art.rectTransform);

            var fade = MaterialLayout.CreateSdfSurface(
                mediaWrap,
                "MediaFade",
                MaterialTokens.WithAlpha(MaterialTokens.Surface, 0.10f),
                radius: 26f,
                gradientEndColor: MaterialTokens.WithAlpha(MaterialTokens.Surface, 0.50f),
                horizontalGradient: false,
                raycastTarget: false);
            MaterialLayout.Stretch(fade.rectTransform);

            var badgeSdf = MaterialLayout.CreateSdfSurface(
                mediaWrap,
                "IconBadge",
                MaterialTokens.GlassChip,
                radius: 20f,
                raycastTarget: false);
            badgeSdf.rectTransform.anchorMin = new Vector2(0f, 1f);
            badgeSdf.rectTransform.anchorMax = new Vector2(0f, 1f);
            badgeSdf.rectTransform.pivot = new Vector2(0f, 1f);
            badgeSdf.rectTransform.anchoredPosition = new Vector2(16f, -16f);
            badgeSdf.rectTransform.sizeDelta = new Vector2(56f, 56f);
            MaterialLayout.AddHLayout(badgeSdf, align: TextAnchor.MiddleCenter);
            var iconImg = MaterialLayout.CreateIcon(badgeSdf.rectTransform, badgeIcon, 28f, MaterialTokens.Primary);

            // Lower Card Body
            var body = MaterialLayout.CreateChild(cardSdf.rectTransform, "Body");
            MaterialLayout.SetLayout(body, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(
                body,
                spacing: 10f,
                padding: new RectOffset(14, 14, 22, 10),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            var kickerTxt = MaterialLayout.CreateText(body, kicker, 13.5f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true, allowOverflow: true);
            kickerTxt.characterSpacing = 1.1f;
            MaterialLayout.SetLayout(kickerTxt, height: 18f, flexW: 1f, flexH: 0f);

            var titleTxt = MaterialLayout.CreateDisplayText(body, title, 36f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(titleTxt, height: MaterialLayout.SafeLineHeight(36f), flexW: 1f, flexH: 0f);

            var descTxt = MaterialLayout.CreateText(body, description, 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(descTxt, flexW: 1f, flexH: 0f, minH: 64f);

            MaterialLayout.CreateSpacer(body, flexH: true);

            // Live Telemetry Stat Pill
            var statSdf = MaterialLayout.CreateSdfSurface(body, "StatPill", MaterialTokens.SurfaceContainer, radius: 18f);
            MaterialLayout.SetLayout(statSdf, height: 44f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(statSdf, spacing: 10f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);
            var statIconImg = MaterialLayout.CreateIcon(statSdf.rectTransform, statIcon, 19f, MaterialTokens.Primary);
            var statTxt = MaterialLayout.CreateText(statSdf.rectTransform, string.Empty, 14f, MaterialTokens.OnSurface, FontWeight.SemiBold);
            MaterialLayout.SetLayout(statTxt, height: 22f, flexW: 1f, flexH: 0f);

            // Focused Studio Gold CTA Pill
            var ctaSdf = MaterialLayout.CreateSdfSurface(
                body,
                "FocusedGoldCta",
                MaterialTokens.Primary,
                radius: MaterialTokens.RadiusFullPill,
                gradientEndColor: MaterialTokens.PrimaryGradientEnd,
                shadowSoftness: 18f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.28f,
                shadowIsGoldGlow: true);
            MaterialLayout.SetLayout(ctaSdf, height: 52f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(ctaSdf, spacing: 8f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(ctaSdf.rectTransform, "play_arrow", 22f, MaterialTokens.OnPrimary);
            var ctaTxt = MaterialLayout.CreateDisplayText(ctaSdf.rectTransform, ctaLabel, 19f, MaterialTokens.OnPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(ctaTxt, height: 26f, flexW: 0f, flexH: 0f);

            var refs = new ModeCardRefs
            {
                Index = index,
                Root = cardSdf.rectTransform,
                CardBg = cardSdf,
                MediaArt = art,
                IconBadgeBg = badgeSdf,
                IconImg = iconImg,
                KickerTxt = kickerTxt,
                TitleTxt = titleTxt,
                DescTxt = descTxt,
                StatPillBg = statSdf,
                StatIconImg = statIconImg,
                StatTxt = statTxt,
                FocusCtaRoot = ctaSdf.rectTransform,
                FocusCtaTxt = ctaTxt,
                CtaLabel = ctaLabel,
                OnConfirm = onConfirm,
            };

            int captured = index;
            MaterialLayout.MakeInteractive(
                cardSdf.rectTransform,
                onClick: () =>
                {
                    _focusedIndex = captured;
                    ApplyFocusVisuals();
                    _cards[captured].OnConfirm?.Invoke();
                },
                onHover: () =>
                {
                    if (_focusedIndex != captured)
                    {
                        _focusedIndex = captured;
                        ApplyFocusVisuals();
                    }
                });

            return refs;
        }

        protected override void RefreshScreen()
        {
            string dot = MaterialTokens.MidDot();
            var account = CouchSessionService.GetActiveAccount();
            var activeBand = CouchSessionService.GetActiveBand();
            var catalogGigs = TourSessionManager.TourCatalog.Gigs;
            int totalGigs = Math.Max(1, catalogGigs.Count);

            var seatedPlayers = PlayerContainer.Players.Where(p => !p.Profile.IsBot).ToList();
            string seatedSummary = seatedPlayers.Count > 0
                ? $"{seatedPlayers.Count} Seated {dot} " + string.Join(", ", seatedPlayers.Take(3).Select(p => $"{p.Profile.Name} ({p.Profile.CurrentInstrument})"))
                : $"Plastic & Real Guitar Unified {dot} Press Start to seat players";

            var rightPills = new List<HeaderPillItem>
            {
                new HeaderPillItem("60s Guitar & Capo Lab", MaterialTokens.Primary, MaterialTokens.PrimaryContainer, () => RealGuitarCapoLab10FtOverlay.Show(4, -3, MarkDirty)),
                new HeaderPillItem("Career Lists", MaterialTokens.OnSurfaceVariant, MaterialTokens.SurfaceContainerLow, CareerList),
                new HeaderPillItem("Replays", MaterialTokens.OnSurfaceVariant, MaterialTokens.SurfaceContainerLow, Replays),
            };

            if (activeBand != null)
            {
                var era = SplitCareerCalculator.GetEraForFans(activeBand.TotalFans);
                rightPills.Add(new HeaderPillItem(
                    $"Active Band: {activeBand.BandName} {dot} Era {era.EraNumber}",
                    MaterialTokens.Primary,
                    MaterialTokens.GlassChip,
                    SwitchBand));
            }

            if (account != null)
            {
                rightPills.Add(new HeaderPillItem(
                    $"{account.DisplayName} {dot} ${account.CurrencyBalance:N0}",
                    MaterialTokens.StageSage,
                    MaterialTokens.GlassChip,
                    OpenAccountHub));
            }

            _header.Bind(new TopHeaderProps
            {
                Title = "Choose How to Play",
                TitleFontSize = 40f,
                LeftSubtitle = seatedSummary,
                RightPills = rightPills,
                OnBackClick = Back,
            });

            // 1. Band Tour stat
            if (activeBand != null)
            {
                var era = SplitCareerCalculator.GetEraForFans(activeBand.TotalFans);
                var passedIds = AccountContainer.GetPassedGigIds(activeBand.Id);
                int cleared = catalogGigs.Count(g => passedIds.Contains(g.Id));
                _cards[0].StatTxt.text = $"Era {era.EraNumber} {dot} {cleared} / {totalGigs} Classic Gigs {dot} {activeBand.BandName}";
            }
            else
            {
                _cards[0].StatTxt.text = $"5 Classic Campaigns {dot} {totalGigs} Gigs {dot} Start Your Band";
            }

            // 2. Quickplay stat
            int totalSongs = SongContainer.Count;
            int rgSongs = SongContainer.Songs.Count(s => s.HasRealGuitarLink || s.HasInstrument(Instrument.ProGuitar_22Fret) || s.HasInstrument(Instrument.ProGuitar_17Fret));
            _cards[1].StatTxt.text = rgSongs > 0
                ? $"{totalSongs:N0} Songs {dot} {rgSongs:N0} Real Guitar Charts"
                : $"{totalSongs:N0} Songs Indexed {dot} Runtime Key Shift";

            // 3. Online Band stat
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                _cards[2].StatTxt.text = YARG.Online.OnlineSessionManager.IsHost
                    ? $"Hosting Room {dot} {YARG.Online.OnlineSessionManager.ConnectedPeerCount} Connected"
                    : $"Connected {dot} {YARG.Online.OnlineSessionManager.HostRttMs} ms Ping";
            }
            else
            {
                int lanCount = YARG.Online.OnlineSessionManager.DiscoveredLanLobbies.Count;
                _cards[2].StatTxt.text = lanCount > 0
                    ? $"{lanCount} LAN Room Nearby {dot} Ready to Join"
                    : $"Tailscale, LAN & Direct UDP {dot} Ready";
            }

            // 4. Practice Studio stat
            var currentSong = GlobalVariables.State.CurrentSong;
            _cards[3].StatTxt.text = currentSong != null
                ? $"Ready: {currentSong.Name.Original} {dot} Section Loop"
                : $"50% to 100% Pitch-Preserved Speed {dot} Tab Drill";

            ApplyFocusVisuals();

            _shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Open Mode", OnFretGreen, FretPromptKind.Green),
                    new FretHintItem(MaterialTokens.FretRedFill, "Main Menu", OnFretRed, FretPromptKind.Red),
                    new FretHintItem(MaterialTokens.FretYellowFill, "Switch Band", OnFretYellow, FretPromptKind.Yellow),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Account Hub", OnFretBlue, FretPromptKind.Blue),
                    new FretHintItem(MaterialTokens.FretOrangeFill, "Gear Shop", OnFretOrange, FretPromptKind.Orange),
                },
                RightCaption = $"FretShift {dot} Split Career & Band Progression",
            });
        }

        private void ApplyFocusVisuals()
        {
            _focusedIndex = Mathf.Clamp(_focusedIndex, 0, _cards.Count - 1);
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                bool focused = i == _focusedIndex;

                if (focused)
                {
                    c.CardBg.color = MaterialTokens.FocusSurface;
                    c.CardBg.SetElevationShadow(38f, -18f, 0.62f);
                    c.IconBadgeBg.color = MaterialTokens.Primary;
                    if (c.IconImg != null) c.IconImg.color = MaterialTokens.OnPrimary;
                    c.KickerTxt.color = MaterialTokens.Hex("#8B5700");
                    c.TitleTxt.color = MaterialTokens.OnFocusSurface;
                    c.DescTxt.color = MaterialTokens.OnFocusSubtext;
                    c.StatPillBg.color = MaterialTokens.SurfaceContainerLow;
                    c.StatTxt.color = MaterialTokens.OnSurface;
                    c.FocusCtaRoot.gameObject.SetActive(true);
                }
                else
                {
                    c.CardBg.color = MaterialTokens.SurfaceContainerLow;
                    c.CardBg.SetElevationShadow(24f, -12f, 0.42f);
                    c.IconBadgeBg.color = MaterialTokens.GlassChip;
                    if (c.IconImg != null) c.IconImg.color = MaterialTokens.Primary;
                    c.KickerTxt.color = MaterialTokens.Primary;
                    c.TitleTxt.color = MaterialTokens.OnSurface;
                    c.DescTxt.color = MaterialTokens.OnSurfaceVariant;
                    c.StatPillBg.color = MaterialTokens.SurfaceContainer;
                    c.StatTxt.color = MaterialTokens.OnSurface;
                    c.FocusCtaRoot.gameObject.SetActive(false);
                }
            }
        }

        protected override void OnNavigateHorizontal(int delta)
        {
            if (_cards.Count == 0 || delta == 0) return;
            _focusedIndex = ((_focusedIndex + delta) % _cards.Count + _cards.Count) % _cards.Count;
            ApplyFocusVisuals();
        }

        protected override void OnNavigateVertical(int delta) => OnNavigateHorizontal(delta);

        protected override bool OnMouseWheelScroll(int direction, bool fastModifier)
        {
            OnNavigateHorizontal(direction);
            return true;
        }

        protected override void OnFretGreen()
        {
            if (_focusedIndex >= 0 && _focusedIndex < _cards.Count)
            {
                _cards[_focusedIndex].OnConfirm?.Invoke();
            }
        }

        protected override void OnFretRed() => Back();
        protected override void OnFretYellow() => SwitchBand();
        protected override void OnFretBlue() => OpenAccountHub();
        protected override void OnFretOrange() => OpenGearShop();

        public void OpenQuickplay()
        {
            if (MenuManager.Instance == null) return;
            MusicLibraryMenu.LibraryMode = MusicLibraryMode.QuickPlay;
            var menu = MenuManager.Instance.PushMenu(MenuManager.Menu.MusicLibrary, false);
            menu.gameObject.SetActive(true);
        }

        public void OpenOnlineLobby()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.OnlineLobby);
            }
        }

        // Public API preserved for legacy Unity buttons / callers
        public void BandTour()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
            }
        }

        public void SwitchBand() => BandTour();

        public void OpenAccountHub()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.AccountHub);
                return;
            }

            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            var account = CouchSessionService.GetActiveAccount();
            if (account != null)
            {
                AccountDialogs.ShowAchievementsDialog(account, onChanged: MarkDirty);
            }
            else
            {
                AccountDialogs.ShowCreateAccountDialog(_ => MarkDirty());
            }
        }

        public void OpenGearShop()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GearShop);
                return;
            }

            if (DialogManager.Instance == null || DialogManager.Instance.IsDialogShowing) return;
            var account = CouchSessionService.GetActiveAccount();
            if (account != null)
            {
                TourDialogs.ShowGearShopDialog(account, categoryFilter: null, onChanged: MarkDirty, returnToTour: false);
            }
            else
            {
                ToastManager.ToastWarning("Create or select a Player Account first.");
            }
        }

        public void CareerList()
        {
            var menu = MenuManager.Instance.PushMenu(MenuManager.Menu.CareerList, false);
            menu.gameObject.SetActive(true);
        }

        public void Practice()
        {
            var menu = MenuManager.Instance.PushMenu(MenuManager.Menu.MusicLibrary, false);
            MusicLibraryMenu.LibraryMode = MusicLibraryMode.Practice;
            menu.gameObject.SetActive(true);
        }

        public void Replays()
        {
            MenuManager.Instance.PushMenu(MenuManager.Menu.History);
        }

        public void Back()
        {
            MenuManager.Instance.PopMenu();
        }
    }
}
