#nullable enable
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    public readonly struct BadgePillProps
    {
        public readonly string Text;
        public readonly Color BackgroundColor;
        public readonly Color TextColor;
        public readonly Color? LeadingDotColor;

        public BadgePillProps(string text, Color backgroundColor, Color textColor, Color? leadingDotColor = null)
        {
            Text = text;
            BackgroundColor = backgroundColor;
            TextColor = textColor;
            LeadingDotColor = leadingDotColor;
        }
    }

    /// <summary>
    /// Reusable M3 Expressive rounded stadium pill/chip atom rendered via <see cref="SdfRoundedImage"/>.
    /// </summary>
    public sealed class BadgePill : UiComponent<BadgePillProps>
    {
        private readonly float _fontSize;
        private readonly int _padX;
        private readonly int _padY;
        private readonly int _radius;
        private readonly FontWeight _weight;

        private SdfRoundedImage _bg = null!;
        private Image _dotImg = null!;
        private TextMeshProUGUI _label = null!;

        public BadgePill(
            float fontSize = MaterialTokens.TypeMeta,
            int padX = 14,
            int padY = 6,
            int radius = MaterialTokens.RadiusFullPill,
            FontWeight weight = FontWeight.Bold)
        {
            _fontSize = Mathf.Max(MaterialTokens.TypeFloor, fontSize);
            _padX = padX;
            _padY = padY;
            _radius = radius;
            _weight = weight;
        }

        protected override RectTransform CreateRoot(Transform parent) =>
            MaterialLayout.CreateSdfSurface(parent, "BadgePill", MaterialTokens.SurfaceContainer, radius: _radius).rectTransform;

        protected override void OnMount(RectTransform root)
        {
            _bg = root.GetComponent<SdfRoundedImage>();
            MaterialLayout.SetLayout(root, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(
                root,
                spacing: 8f,
                padding: new RectOffset(_padX, _padX, _padY, _padY),
                align: TextAnchor.MiddleCenter);

            var dot = MaterialLayout.CreateStatusDot(root, MaterialTokens.StageSage, size: 8f);
            _dotImg = dot.GetComponent<Image>();
            dot.gameObject.SetActive(false);

            _label = MaterialLayout.CreateText(
                root,
                string.Empty,
                _fontSize,
                MaterialTokens.OnSurface,
                _weight,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            _label.characterSpacing = 0.2f;
            MaterialLayout.SetLayout(_label, height: MaterialLayout.SafeLineHeight(_fontSize), flexW: 0f, flexH: 0f);
        }

        protected override void OnBind(BadgePillProps props)
        {
            _bg.color = props.BackgroundColor;
            _label.color = props.TextColor;
            _label.text = props.Text;

            bool hasDot = props.LeadingDotColor.HasValue;
            _dotImg.gameObject.SetActive(hasDot);
            if (hasDot)
            {
                _dotImg.color = props.LeadingDotColor!.Value;
            }
        }
    }
}
