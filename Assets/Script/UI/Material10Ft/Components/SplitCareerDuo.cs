#nullable enable
using TMPro;
using UnityEngine;
using YARG.Accounts;

namespace YARG.UI.Material10Ft
{
    public readonly struct SplitCareerProps
    {
        public readonly CareerRankInfo ArenaRank;
        public readonly CareerRankInfo SessionProRank;

        public SplitCareerProps(CareerRankInfo arenaRank, CareerRankInfo sessionProRank)
        {
            ArenaRank = arenaRank;
            SessionProRank = sessionProRank;
        }
    }

    /// <summary>
    /// Reusable 2-column Split Career readout (Arena Tour · Plastic &amp; Session Pro · Real Gtr)
    /// rendered in quiet borderless tonal wells (#090E1A@74%) across Screens 01b, 02b, and 04.
    /// </summary>
    public sealed class SplitCareerDuo : UiComponent<SplitCareerProps>
    {
        private readonly float _valueFontSize;
        private TextMeshProUGUI _arenaVal = null!;
        private TextMeshProUGUI _sessionVal = null!;

        public SplitCareerDuo(float valueFontSize = 24f)
        {
            _valueFontSize = valueFontSize;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, height: 82f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(root, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            string dot = MaterialTokens.MidDot();
            _arenaVal = MountWell(root, $"ARENA TOUR {dot} PLASTIC", MaterialTokens.Cyan);
            _sessionVal = MountWell(root, $"SESSION PRO {dot} REAL GTR", MaterialTokens.EmeraldMint);
        }

        private TextMeshProUGUI MountWell(RectTransform parent, string kicker, Color accent)
        {
            var well = MaterialLayout.CreatePanel(parent, $"SplitWell_{kicker}", MaterialTokens.BgWell, radius: 14);
            MaterialLayout.SetLayout(well, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(well, spacing: 4f, padding: new RectOffset(18, 18, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var k = MaterialLayout.CreateText(well, kicker, MaterialTokens.TypeFloor, accent, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(k, height: 18f, flexW: 1f, flexH: 0f);

            var v = MaterialLayout.CreateText(well, string.Empty, _valueFontSize, MaterialTokens.TextPrimary, FontWeight.Heavy, uppercase: true);
            v.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(v, height: MaterialLayout.SafeLineHeight(_valueFontSize), flexW: 1f, flexH: 0f);
            return v;
        }

        protected override void OnBind(SplitCareerProps props)
        {
            string dot = MaterialTokens.MidDot();
            _arenaVal.text = $"RANK {props.ArenaRank.Rank} {dot} {props.ArenaRank.Title}";
            _sessionVal.text = $"RANK {props.SessionProRank.Rank} {dot} {props.SessionProRank.Title}";
        }
    }
}
