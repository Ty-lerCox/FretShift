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
    /// Reusable 2-column Split Career readout (Arena Tour · Plastic &amp; Session Pro · Real Guitar)
    /// rendered in warm tonal M3 containers.
    /// </summary>
    public sealed class SplitCareerDuo : UiComponent<SplitCareerProps>
    {
        private readonly float _valueFontSize;
        private TextMeshProUGUI _arenaVal = null!;
        private TextMeshProUGUI _sessionVal = null!;

        public SplitCareerDuo(float valueFontSize = 23f)
        {
            _valueFontSize = valueFontSize;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(root, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            string dot = MaterialTokens.MidDot();
            _arenaVal = MountWell(root, $"Arena Tour {dot} Plastic", MaterialTokens.Primary);
            _sessionVal = MountWell(root, $"Session Pro {dot} Real Guitar", MaterialTokens.StageSage);
        }

        private TextMeshProUGUI MountWell(RectTransform parent, string kicker, Color accent)
        {
            var well = MaterialLayout.CreateSdfSurface(parent, $"SplitWell_{kicker}", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(well, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(well, spacing: 4f, padding: new RectOffset(20, 20, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var k = MaterialLayout.CreateText(well, kicker, 13.5f, accent, FontWeight.Bold, uppercase: true, allowOverflow: true);
            k.characterSpacing = 1.0f;
            MaterialLayout.SetLayout(k, height: 18f, flexW: 1f, flexH: 0f);

            var v = MaterialLayout.CreateDisplayText(well, string.Empty, _valueFontSize, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(v, height: MaterialLayout.SafeLineHeight(_valueFontSize), flexW: 1f, flexH: 0f);
            return v;
        }

        protected override void OnBind(SplitCareerProps props)
        {
            string dot = MaterialTokens.MidDot();
            _arenaVal.text = $"Rank {props.ArenaRank.Rank} {dot} {props.ArenaRank.Title}";
            _sessionVal.text = $"Rank {props.SessionProRank.Rank} {dot} {props.SessionProRank.Title}";
        }
    }
}
