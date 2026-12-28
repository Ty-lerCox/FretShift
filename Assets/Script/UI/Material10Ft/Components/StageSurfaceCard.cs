#nullable enable
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Borderless Material 3 tonal surface container (#11192B stage or #090E1A nested well)
    /// replacing legacy hairline-border box soup with calm tonal separation.
    /// </summary>
    public sealed class StageSurfaceCard : UiComponent
    {
        private readonly Color _fillColor;
        private readonly int _radius;
        private readonly RectOffset _padding;
        private readonly float _spacing;
        private readonly bool _expandHeight;

        private Image _bg = null!;

        public StageSurfaceCard(
            Color? fillColor = null,
            int radius = MaterialTokens.RadiusStage,
            RectOffset? padding = null,
            float spacing = 16f,
            bool expandHeight = false)
        {
            _fillColor = fillColor ?? MaterialTokens.BgTonal;
            _radius = radius;
            _padding = padding ?? new RectOffset(28, 28, 24, 24);
            _spacing = spacing;
            _expandHeight = expandHeight;
        }

        protected override RectTransform CreateRoot(Transform parent) =>
            MaterialLayout.CreatePanel(parent, "StageSurfaceCard", _fillColor, radius: _radius);

        protected override void OnMount(RectTransform root)
        {
            _bg = root.GetComponent<Image>();
            MaterialLayout.AddVLayout(
                root,
                spacing: _spacing,
                padding: _padding,
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: _expandHeight);
        }

        public void SetFillColor(Color color)
        {
            if (_bg != null)
            {
                _bg.color = color;
            }
        }
    }
}
