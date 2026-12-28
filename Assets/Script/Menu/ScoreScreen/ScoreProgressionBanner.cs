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
        public DateTime RecordedAtUtc = DateTime.UtcNow;
    }

    /// <summary>
    /// 10-Foot Guitar Material Screen 06 ("Score Screen Progression Summary"):
    /// Compact high-contrast progression strip mounted cleanly inside ScoreScreenMenu above the
    /// 4-player score cards, displaying Band Fans &amp; Era bar, Split Career (Arena vs. Session Pro) XP,
    /// Gig / Cash payout status, and per-player Cash/Badge highlights while preserving the strict
    /// max-2-toast post-song notification cap.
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
            var rt = MaterialLayout.CreatePanel(parent, "ScoreProgressionBanner", MaterialTokens.Hex("#11192B", 0.94f), radius: 14, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.25f), borderThickness: 1);
            return rt;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(root, spacing: 18f, padding: new RectOffset(20, 20, 10, 10), align: TextAnchor.MiddleLeft);

            // Section 1: Band Fans & Era Fill
            var sec1 = MaterialLayout.CreateChild(root, "BandFansSection");
            MaterialLayout.SetLayout(sec1, width: 280f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(sec1, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _bandHeaderTxt = MaterialLayout.CreateText(sec1, "ACTIVE BAND · ERA 1", 12.5f, MaterialTokens.TextSecondary, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _bandHeaderTxt.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(_bandHeaderTxt, height: 17f, flexW: 1f, flexH: 0f);

            _fansEarnedTxt = MaterialLayout.CreateText(sec1, "+0 FANS", 20f, MaterialTokens.EmeraldBright, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_fansEarnedTxt, height: 24f, flexW: 1f, flexH: 0f);

            _fansBar = new ProgressBar(barHeight: 6f, showCaptionRow: false);
            _fansBar.Mount(sec1);

            AddVerticalDivider(root);

            // Section 2: Split Career XP (Arena + Session Pro)
            var sec2 = MaterialLayout.CreateChild(root, "SplitCareerSection");
            MaterialLayout.SetLayout(sec2, width: 286f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(sec2, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _splitKickerTxt = MaterialLayout.CreateText(sec2, "SPLIT CAREER", 12.5f, MaterialTokens.Gold, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _splitKickerTxt.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(_splitKickerTxt, height: 17f, flexW: 1f, flexH: 0f);

            _splitXpTxt = MaterialLayout.CreateText(sec2, "ARENA +0 · PRO +0", 21f, MaterialTokens.Cyan, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_splitXpTxt, height: 25f, flexW: 1f, flexH: 0f);

            _splitRanksTxt = MaterialLayout.CreateText(sec2, string.Empty, 13f, MaterialTokens.TextSecondary, FontWeight.Medium);
            MaterialLayout.SetLayout(_splitRanksTxt, height: 18f, flexW: 1f, flexH: 0f);

            AddVerticalDivider(root);

            // Section 3: Gig Pace / Total Cash Payout
            var sec3 = MaterialLayout.CreateChild(root, "GigPayoutSection");
            MaterialLayout.SetLayout(sec3, width: 250f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(sec3, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _gigKickerTxt = MaterialLayout.CreateText(sec3, "SONG PAYOUT", 12.5f, MaterialTokens.EmeraldMint, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _gigKickerTxt.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(_gigKickerTxt, height: 17f, flexW: 1f, flexH: 0f);

            _gigValueTxt = MaterialLayout.CreateText(sec3, "+$0 CASH", 21f, MaterialTokens.TextBright, FontWeight.Heavy, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_gigValueTxt, height: 25f, flexW: 1f, flexH: 0f);

            _gigSubTxt = MaterialLayout.CreateText(sec3, string.Empty, 13f, MaterialTokens.TextSecondary, FontWeight.Medium);
            MaterialLayout.SetLayout(_gigSubTxt, height: 18f, flexW: 1f, flexH: 0f);

            AddVerticalDivider(root);

            // Section 4: Per-Player Cash & Unlocks Strip
            _playersChipsHost = MaterialLayout.CreateChild(root, "PlayerPayouts");
            MaterialLayout.SetLayout(_playersChipsHost, flexW: 1f, flexH: 1f, minW: 200f);
            MaterialLayout.AddVLayout(_playersChipsHost, spacing: 5f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
        }

        private static void AddVerticalDivider(RectTransform parent)
        {
            var div = MaterialLayout.CreateChild(parent, "VDiv");
            MaterialLayout.SetLayout(div, width: 1f, height: 54f, flexW: 0f, flexH: 0f);
            var img = div.gameObject.AddComponent<Image>();
            img.color = MaterialTokens.Hairline;
            img.raycastTarget = false;
        }

        protected override void OnBind(SongProgressionSnapshot snap)
        {
            string dot = MaterialTokens.MidDot();
            string star = MaterialTokens.StarGlyph();
            var bandRes = snap.BandResult;
            var activeBand = AccountContainer.GetActiveBand();

            // 1. Band Fans
            if (bandRes != null)
            {
                var era = SplitCareerCalculator.GetEraForFans(bandRes.TotalFansAfter);
                string eraTag = bandRes.EraUpgraded ? $"ERA {bandRes.NewEra} UNLOCKED!" : $"ERA {era.EraNumber}";
                _bandHeaderTxt.text = $"{bandRes.BandName.ToUpperInvariant()} {dot} {eraTag}";
                _bandHeaderTxt.color = bandRes.EraUpgraded ? MaterialTokens.Gold : MaterialTokens.TextSecondary;

                string cap = era.IsMaxEra
                    ? $"({bandRes.TotalFansAfter:N0} MAX)"
                    : $"({bandRes.TotalFansAfter:N0} / {era.NextEraMinFans:N0})";
                _fansEarnedTxt.text = $"+{bandRes.FansEarned:N0} FANS  <size=72%><color=#A6B5C9>{cap}</color></size>";

                float ratio = era.IsMaxEra
                    ? 1f
                    : Mathf.Clamp01((float) (bandRes.TotalFansAfter - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
                _fansBar.Bind(new ProgressBarProps(ratio));

                // 2. Split Career
                bool rankedUp = bandRes.ArenaRankedUp || bandRes.SessionProRankedUp;
                _splitKickerTxt.text = rankedUp ? $"SPLIT CAREER {dot} RANK UP!" : "SPLIT CAREER XP";
                _splitKickerTxt.color = rankedUp ? MaterialTokens.Gold : MaterialTokens.TextSecondary;

                _splitXpTxt.text = $"<color=#00D3FF>ARENA +{bandRes.ArenaXpEarned:N0}</color> <color=#64748B>{dot}</color> <color=#34D399>PRO +{bandRes.SessionProXpEarned:N0}</color>";
                _splitRanksTxt.text = $"Arena Rank {bandRes.NewArenaRank} ({bandRes.ArenaRankTitle}) {dot} Pro Rank {bandRes.NewSessionProRank}";
            }
            else if (activeBand != null)
            {
                var era = SplitCareerCalculator.GetEraForFans(activeBand.TotalFans);
                var arena = SplitCareerCalculator.GetArenaRank(activeBand.ArenaXp);
                var session = SplitCareerCalculator.GetSessionProRank(activeBand.SessionProXp);

                _bandHeaderTxt.text = $"{activeBand.BandName.ToUpperInvariant()} {dot} ERA {era.EraNumber}";
                _fansEarnedTxt.text = $"{activeBand.TotalFans:N0} FANS";
                float ratio = era.IsMaxEra ? 1f : Mathf.Clamp01((float) (activeBand.TotalFans - era.MinFans) / Math.Max(1L, era.NextEraMinFans - era.MinFans));
                _fansBar.Bind(new ProgressBarProps(ratio));

                _splitKickerTxt.text = "SPLIT CAREER";
                _splitXpTxt.text = $"ARENA R{arena.Rank} {dot} PRO R{session.Rank}";
                _splitRanksTxt.text = $"{arena.Title} {dot} {session.Title}";
            }

            // 3. Gig / Cash Summary
            long totalCash = snap.PlayerRewards.Sum(r => r.TotalCurrencyEarned);
            int totalUnlocks = snap.PlayerRewards.Sum(r => r.NewlyUnlocked.Count);

            if (!string.IsNullOrWhiteSpace(snap.ActiveGigName))
            {
                _gigKickerTxt.text = snap.TourFailed ? "TOUR GIG FAILED" : $"TOUR GIG {dot} {snap.ActiveGigName!.ToUpperInvariant()}";
                _gigKickerTxt.color = snap.TourFailed ? MaterialTokens.CrimsonSoft : MaterialTokens.EmeraldMint;
                _gigValueTxt.text = snap.GigAvgStars > 0f
                    ? $"{snap.GigAvgStars:0.00}{star} AVG {dot} +${totalCash:N0}"
                    : $"+${totalCash:N0} CASH";
                _gigSubTxt.text = snap.GigSongTotal > 0
                    ? $"Song {snap.GigSongIndex} / {snap.GigSongTotal} {dot} {snap.PlayerRewards.Count}P Payout"
                    : snap.TourCompletionSummary ?? "Tour Contract Active";
            }
            else
            {
                _gigKickerTxt.text = "BAND PAYOUT SUMMARY";
                _gigKickerTxt.color = MaterialTokens.EmeraldMint;
                _gigValueTxt.text = $"+${totalCash:N0} TOTAL CASH";
                _gigSubTxt.text = totalUnlocks > 0
                    ? $"{snap.PlayerRewards.Count} Player(s) {dot} {totalUnlocks} Achievement Unlock(s)"
                    : $"{snap.PlayerRewards.Count} Player(s) Credited";
            }

            // 4. Compact Per-Player Payout Pills (strict max 2 lines — zero clutter!)
            _playersChipsHost.DestroyChildren();
            if (snap.PlayerRewards.Count > 0)
            {
                var line1Parts = snap.PlayerRewards.Take(4)
                    .Select(r => $"<b>{r.AccountName}</b> <color=#4ADE80>+${r.TotalCurrencyEarned:N0}</color>");
                var l1 = MaterialLayout.CreateText(_playersChipsHost, string.Join($"  <color=#64748B>{dot}</color>  ", line1Parts), 14f, MaterialTokens.TextPrimary, FontWeight.Medium);
                MaterialLayout.SetLayout(l1, height: 22f, flexW: 1f, flexH: 0f);

                var unlockNames = snap.PlayerRewards
                    .SelectMany(r => r.NewlyUnlocked.Select(a => !string.IsNullOrWhiteSpace(a.RewardBadgeTag) ? $"[{a.RewardBadgeTag}]" : a.Name))
                    .Take(3)
                    .ToList();
                string l2Text = unlockNames.Count > 0
                    ? $"<color=#FACC15><b>Unlocked:</b></color> {string.Join(", ", unlockNames)}"
                    : !string.IsNullOrWhiteSpace(snap.TourCompletionSummary)
                        ? snap.TourCompletionSummary!
                        : "Max-2-toast post-song summary active · FRETSHIFT";
                var l2 = MaterialLayout.CreateText(_playersChipsHost, l2Text, 13f, MaterialTokens.TextSecondary, FontWeight.Medium);
                MaterialLayout.SetLayout(l2, height: 20f, flexW: 1f, flexH: 0f);
            }
            else
            {
                var info = MaterialLayout.CreateText(_playersChipsHost, "FRETSHIFT · A YARG FORK", 13.5f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true);
                MaterialLayout.SetLayout(info, height: 20f, flexW: 1f, flexH: 0f);
            }
        }
    }
}
