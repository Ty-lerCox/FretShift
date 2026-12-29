#nullable enable
using UnityEngine;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Borderless M3 Expressive tonal surface container (<c>surfaceContainerLow</c> or <c>surfaceContainer</c>)
    /// rendered via <see cref="SdfRoundedImage"/> with optional ambient drop elevation shadow.
    /// </summary>
    public sealed class StageSurfaceCard : UiComponent
    {
        private readonly Color _fillColor;
        private readonly int _radius;
        private readonly RectOffset _padding;
        private readonly float _spacing;
        private readonly bool _expandHeight;
        private readonly float _shadowAlpha;

        private SdfRoundedImage _bg = null!;

        public StageSurfaceCard(
            Color? fillColor = null,
            int radius = MaterialTokens.RadiusStage,
            RectOffset? padding = null,
            float spacing = 18f,
            bool expandHeight = false,
            float shadowAlpha = 0.42f)
        {
            _fillColor = fillColor ?? MaterialTokens.SurfaceContainerLow;
            _radius = radius;
            _padding = padding ?? new RectOffset(32, 32, 28, 28);
            _spacing = spacing;
            _expandHeight = expandHeight;
            _shadowAlpha = shadowAlpha;
        }

        protected override RectTransform CreateRoot(Transform parent) =>
            MaterialLayout.CreateSdfSurface(
                parent,
                "StageSurfaceCard",
                _fillColor,
                radius: _radius,
                shadowSoftness: _shadowAlpha > 0.01f ? 32f : 0f,
                shadowOffsetY: -14f,
                shadowAlpha: _shadowAlpha).rectTransform;

        protected override void OnMount(RectTransform root)
        {
            _bg = root.GetComponent<SdfRoundedImage>();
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
