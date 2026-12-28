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
    /// Reusable rounded pill/badge atom honoring the >= 13px 10-Foot typography floor,
    /// supporting in-place <see cref="UiComponent{TProps}.Bind"/> updates.
    /// </summary>
    public sealed class BadgePill : UiComponent<BadgePillProps>
    {
        private readonly float _fontSize;
        private readonly int _padX;
        private readonly int _padY;
        private readonly int _radius;
        private readonly FontWeight _weight;

        private Image _bg = null!;
        private Image _dotImg = null!;
        private TextMeshProUGUI _label = null!;

        public BadgePill(
            float fontSize = MaterialTokens.TypeMeta,
            int padX = 12,
            int padY = 5,
            int radius = MaterialTokens.RadiusPill,
            FontWeight weight = FontWeight.Bold)
        {
            _fontSize = Mathf.Max(MaterialTokens.TypeFloor, fontSize);
            _padX = padX;
            _padY = padY;
            _radius = radius;
            _weight = weight;
        }

        protected override RectTransform CreateRoot(Transform parent) =>
            MaterialLayout.CreatePanel(parent, "BadgePill", MaterialTokens.BgTonal, radius: _radius);

        protected override void OnMount(RectTransform root)
        {
            _bg = root.GetComponent<Image>();
            MaterialLayout.SetLayout(root, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(
                root,
                spacing: 7f,
                padding: new RectOffset(_padX, _padX, _padY, _padY),
                align: TextAnchor.MiddleCenter);

            var dot = MaterialLayout.CreateStatusDot(root, MaterialTokens.Cyan, size: 7f);
            _dotImg = dot.GetComponent<Image>();
            dot.gameObject.SetActive(false);

            _label = MaterialLayout.CreateText(
                root,
                string.Empty,
                _fontSize,
                MaterialTokens.TextPrimary,
                _weight,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            _label.characterSpacing = 1.2f;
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
