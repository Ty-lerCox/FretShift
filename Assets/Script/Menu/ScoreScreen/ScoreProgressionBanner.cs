#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Helpers.Extensions;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Menu.ScoreScreen
{
    public sealed class SongProgressionSnapshot
    {
        public string SongTitle = string.Empty;
        public string SongArtist = string.Empty;
        public BandRunProgressionResult? BandResult;
        public List<AccountRunRewards> PlayerRewards = new();
        public string? ActiveGigName;
        public int GigSongIndex;
        public int GigSongTotal;
        public float GigAvgStars;
        public string? TourCompletionSummary;
        public bool TourFailed;
        public GuestScoreClaimCandidate? GuestClaim;
        public Action? OnSwapPlayersLobby;
        public Action? OnClaimGuestScore;
        public DateTime RecordedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// FretShift AAA UI v3 Screen V3-06 ("4-Player Score Summary Progression Deck"):
    /// Warm M3 Expressive frosted obsidian progression ribbon mounted cleanly inside ScoreScreenMenu,
    /// displaying Band Bank &amp; Payout, New Fans &amp; Era progress, Split Career XP, and per-player
    /// Wallet &amp; Achievement highlights in crisp Outfit tabular numerals.
    /// </summary>
    public sealed class ScoreProgressionBanner : UiComponent<SongProgressionSnapshot>
    {
        public static SongProgressionSnapshot? LastSnapshot { get; set; }

        private TextMeshProUGUI _bandHeaderTxt = null!;
        private TextMeshProUGUI _fansEarnedTxt = null!;
        private ProgressBar _fansBar = null!;

        private TextMeshProUGUI _splitKickerTxt = null!;
        private TextMeshProUGUI _splitXpTxt = null!;
        private TextMeshProUGUI _splitRanksTxt = null!;

        private TextMeshProUGUI _gigKickerTxt = null!;
        private TextMeshProUGUI _gigValueTxt = null!;
        private TextMeshProUGUI _gigSubTxt = null!;

        private RectTransform _playersChipsHost = null!;

        protected override RectTransform CreateRoot(Transform parent)
        {
            return MaterialLayout.CreateSdfSurface(
                parent,
                "ScoreProgressionBanner",
                MaterialTokens.GlassModalLow,
                radius: 26f,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1.5f,
                shadowSoftness: 24f,
                shadowOffsetY: -10f,
                shadowAlpha: 0.42f).rectTransform;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, height: 112f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(root, spacing: 22f, padding: new RectOffset(28, 28, 12, 12), align: TextAnchor.MiddleLeft);

            // Section 1: New Fans & Band Era
            var sec1 = MaterialLayout.CreateChild(root, "BandFansSection");
            MaterialLayout.SetLayout(sec1, width: 320f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(sec1, spacing: 4f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _bandHeaderTxt = MaterialLayout.CreateText(sec1, "Active Band · Era 1", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_bandHeaderTxt, height: 18f, flexW: 1f, flexH: 0f);

            _fansEarnedTxt = MaterialLayout.CreateDisplayText(sec1, "+0 Fans", 23f, MaterialTokens.StageSage, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_fansEarnedTxt, height: 28f, flexW: 1f, flexH: 0f);

            _fansBar = new ProgressBar(barHeight: 7f, showCaptionRow: false);
            _fansBar.Mount(sec1);

            AddVerticalDivider(root);

            // Section 2: Split Career XP
            var sec2 = MaterialLayout.CreateChild(root, "SplitCareerSection");
            MaterialLayout.SetLayout(sec2, width: 340f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(sec2, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _splitKickerTxt = MaterialLayout.CreateText(sec2, "Split Career XP", 13.5f, MaterialTokens.Primary, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_splitKickerTxt, height: 18f, flexW: 1f, flexH: 0f);

            _splitXpTxt = MaterialLayout.CreateDisplayText(sec2, "Arena +0 · Pro +0", 22f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_splitXpTxt, height: 28f, flexW: 1f, flexH: 0f);

            _splitRanksTxt = MaterialLayout.CreateText(sec2, string.Empty, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_splitRanksTxt, height: 18f, flexW: 1f, flexH: 0f);

            AddVerticalDivider(root);

            // Section 3: Band Bank & Gig Payout
            var sec3 = MaterialLayout.CreateChild(root, "GigPayoutSection");
            MaterialLayout.SetLayout(sec3, width: 300f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(sec3, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _gigKickerTxt = MaterialLayout.CreateText(sec3, "Band Bank Added", 13.5f, MaterialTokens.StageSage, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(_gigKickerTxt, height: 18f, flexW: 1f, flexH: 0f);

            _gigValueTxt = MaterialLayout.CreateDisplayText(sec3, "+$0", 23f, MaterialTokens.Primary, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_gigValueTxt, height: 28f, flexW: 1f, flexH: 0f);

            _gigSubTxt = MaterialLayout.CreateText(sec3, string.Empty, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_gigSubTxt, height: 18f, flexW: 1f, flexH: 0f);

            AddVerticalDivider(root);

            // Section 4: Per-Player Wallet & Milestone Highlights
            _playersChipsHost = MaterialLayout.CreateChild(root, "PlayerPayouts");
            MaterialLayout.SetLayout(_playersChipsHost, flexW: 1f, flexH: 1f, minW: 240f);
            MaterialLayout.AddVLayout(_playersChipsHost, spacing: 5f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
        }

        private static void AddVerticalDivider(RectTransform parent)
        {
            var div = MaterialLayout.CreateChild(parent, "VDiv");
            MaterialLayout.SetLayout(div, width: 1.5f, height: 58f, flexW: 0f, flexH: 0f);
            var img = div.gameObject.AddComponent<Image>();
            img.color = MaterialTokens.OutlineVariant;
            img.raycastTarget = false;
        }

        protected override void OnBind(SongProgressionSnapshot snap)
        {
            string dot = MaterialTokens.MidDot();
            string star = MaterialTokens.StarGlyph();
            var bandRes = snap.BandResult;
            var activeBand = AccountContainer.GetActiveBand();

            if (bandRes != null)
            {
                var era = SplitCareerCalculator.GetEraForFans(bandRes.TotalFansAfter);
                string eraTag = bandRes.EraUpgraded ? $"Era {bandRes.NewEra} Unlocked!" : $"Era {era.EraNumber}";
                _bandHeaderTxt.text = $"{bandRes.BandName} {dot} {eraTag}";
                _bandHeaderTxt.color = bandRes.EraUpgraded ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant;

                string cap = era.IsMaxEra
                    ? $"({bandRes.TotalFansAfter:N0} Max)"
                    : $"({bandRes.TotalFansAfter:N0} / {era.NextEraMinFans:N0})";
                _fansEarnedTxt.text = $"+{bandRes.FansEarned:N0} Fans  <size=70%><color=#B8B2A8>{cap}</color></size>";

                float ratio = era.IsMaxEra
                    ? 1f
                    : Mathf.Clamp01((float) (bandRes.TotalFansAfter - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
                _fansBar.Bind(new ProgressBarProps(ratio, fillLeft: MaterialTokens.PrimaryGradientEnd, fillRight: MaterialTokens.Primary));

                bool rankedUp = bandRes.ArenaRankedUp || bandRes.SessionProRankedUp;
                _splitKickerTxt.text = rankedUp ? $"Split Career {dot} Rank Up!" : "Split Career XP";
                _splitKickerTxt.color = rankedUp ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant;

                _splitXpTxt.text = $"<color=#F5BC4E>Arena +{bandRes.ArenaXpEarned:N0}</color> <color=#8E887E>{dot}</color> <color=#7FD6A0>Pro +{bandRes.SessionProXpEarned:N0}</color>";
                _splitRanksTxt.text = $"Arena Rank {bandRes.NewArenaRank} ({bandRes.ArenaRankTitle}) {dot} Pro Rank {bandRes.NewSessionProRank}";
            }
            else if (activeBand != null)
            {
                var era = SplitCareerCalculator.GetEraForFans(activeBand.TotalFans);
                var arena = SplitCareerCalculator.GetArenaRank(activeBand.ArenaXp);
                var session = SplitCareerCalculator.GetSessionProRank(activeBand.SessionProXp);

                _bandHeaderTxt.text = $"{activeBand.BandName} {dot} Era {era.EraNumber}";
                _fansEarnedTxt.text = $"{activeBand.TotalFans:N0} Fans";
                float ratio = era.IsMaxEra ? 1f : Mathf.Clamp01((float) (activeBand.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
                _fansBar.Bind(new ProgressBarProps(ratio, fillLeft: MaterialTokens.PrimaryGradientEnd, fillRight: MaterialTokens.Primary));

                _splitKickerTxt.text = "Split Career";
                _splitXpTxt.text = $"Arena R{arena.Rank} {dot} Pro R{session.Rank}";
                _splitRanksTxt.text = $"{arena.Title} {dot} {session.Title}";
            }

            long totalCash = snap.PlayerRewards.Sum(r => r.TotalCurrencyEarned);
            int totalUnlocks = snap.PlayerRewards.Sum(r => r.NewlyUnlocked.Count);

            if (!string.IsNullOrWhiteSpace(snap.ActiveGigName))
            {
                _gigKickerTxt.text = snap.TourFailed ? "Tour Gig Failed" : $"Tour Gig {dot} {snap.ActiveGigName}";
                _gigKickerTxt.color = snap.TourFailed ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.StageSage;
                _gigValueTxt.text = snap.GigAvgStars > 0f
                    ? $"{snap.GigAvgStars:0.00} {star} Avg {dot} +${totalCash:N0}"
                    : $"+${totalCash:N0} Wallet";
                _gigSubTxt.text = snap.GigSongTotal > 0
                    ? $"Song {snap.GigSongIndex} of {snap.GigSongTotal} {dot} {snap.PlayerRewards.Count}P Payout"
                    : snap.TourCompletionSummary ?? "Tour Contract Active";
            }
            else
            {
                _gigKickerTxt.text = "Band Bank Added";
                _gigKickerTxt.color = MaterialTokens.StageSage;
                _gigValueTxt.text = $"+${totalCash:N0} Total";
                _gigSubTxt.text = totalUnlocks > 0
                    ? $"{snap.PlayerRewards.Count} Bandmate(s) {dot} {totalUnlocks} Milestone(s)"
                    : $"{snap.PlayerRewards.Count} Bandmate(s) Credited";
            }

            _playersChipsHost.DestroyChildren();
            if (snap.PlayerRewards.Count > 0)
            {
                var line1Parts = snap.PlayerRewards.Take(4)
                    .Select(r => $"<b>{r.AccountName}</b> <color=#F5BC4E>+${r.TotalCurrencyEarned:N0}</color>");
                var l1 = MaterialLayout.CreateText(_playersChipsHost, string.Join($"  <color=#8E887E>{dot}</color>  ", line1Parts), 15f, MaterialTokens.OnSurface, FontWeight.SemiBold);
                MaterialLayout.SetLayout(l1, height: 22f, flexW: 1f, flexH: 0f);

                var unlockNames = snap.PlayerRewards
                    .SelectMany(r => r.NewlyUnlocked.Select(a => !string.IsNullOrWhiteSpace(a.RewardBadgeTag) ? $"[{a.RewardBadgeTag}]" : a.Name))
                    .Take(3)
                    .ToList();
                string l2Text = unlockNames.Count > 0
                    ? $"<color=#F5BC4E><b>Milestone:</b></color> {string.Join(", ", unlockNames)}"
                    : !string.IsNullOrWhiteSpace(snap.TourCompletionSummary)
                        ? snap.TourCompletionSummary!
                        : $"Scores, Wallets & Tour Stars Saved {dot} FretShift";
                var l2 = MaterialLayout.CreateText(_playersChipsHost, l2Text, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
                MaterialLayout.SetLayout(l2, height: 20f, flexW: 1f, flexH: 0f);
            }
            else
            {
                var info = MaterialLayout.CreateText(_playersChipsHost, $"Scores & Career Progress Saved {dot} FretShift", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold);
                MaterialLayout.SetLayout(info, height: 20f, flexW: 1f, flexH: 0f);
            }

            if (snap.OnSwapPlayersLobby != null || (snap.GuestClaim != null && !snap.GuestClaim.Claimed && snap.OnClaimGuestScore != null))
            {
                var actionRow = MaterialLayout.CreateChild(_playersChipsHost, "BannerQuickActions");
                MaterialLayout.SetLayout(actionRow, height: 30f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(actionRow, spacing: 10f, align: TextAnchor.MiddleLeft);

                if (snap.OnSwapPlayersLobby != null)
                {
                    var swapBtn = MaterialLayout.CreateSdfPill(
                        actionRow,
                        "SwapPlayersLobbyBtn",
                        MaterialTokens.SurfaceContainerHigh,
                        borderColor: MaterialTokens.OutlineVariant,
                        borderThickness: 1f,
                        raycastTarget: true).rectTransform;
                    MaterialLayout.SetLayout(swapBtn, height: 28f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(swapBtn, spacing: 6f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
                    MaterialLayout.SetLayout(MaterialLayout.CreateText(swapBtn, "Swap Players / Lobby", 12f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true), height: 16f);
                    var swapAction = snap.OnSwapPlayersLobby;
                    MaterialLayout.MakeInteractive(swapBtn, () => swapAction());
                }

                if (snap.GuestClaim != null && !snap.GuestClaim.Claimed && snap.OnClaimGuestScore != null)
                {
                    var claimBtn = MaterialLayout.CreateSdfPill(
                        actionRow,
                        "ClaimGuestScoreBtn",
                        MaterialTokens.PrimaryContainer,
                        borderColor: MaterialTokens.PrimarySubtleRing,
                        borderThickness: 1f,
                        raycastTarget: true).rectTransform;
                    MaterialLayout.SetLayout(claimBtn, height: 28f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(claimBtn, spacing: 6f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
                    MaterialLayout.SetLayout(MaterialLayout.CreateText(claimBtn, "Save Guest Score as Player", 12f, MaterialTokens.Primary, FontWeight.Bold, allowOverflow: true), height: 16f);
                    var claimAction = snap.OnClaimGuestScore;
                    MaterialLayout.MakeInteractive(claimBtn, () => claimAction());
                }
            }
        }
    }
}
