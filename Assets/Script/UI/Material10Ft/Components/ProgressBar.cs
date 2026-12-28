#nullable enable
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    public readonly struct ProgressBarProps
    {
        public readonly float Ratio;
        public readonly string? LeftLabel;
        public readonly string? RightLabel;
        public readonly Color FillLeft;
        public readonly Color FillRight;

        public ProgressBarProps(
            float ratio,
            string? leftLabel = null,
            string? rightLabel = null,
            Color? fillLeft = null,
            Color? fillRight = null)
        {
            Ratio = Mathf.Clamp01(ratio);
            LeftLabel = leftLabel;
            RightLabel = rightLabel;
            FillLeft = fillLeft ?? MaterialTokens.CyanDeep;
            FillRight = fillRight ?? MaterialTokens.Cyan;
        }
    }

    /// <summary>
    /// Reusable horizontal gradient progress bar with optional 10-foot caption row
    /// (Fans progress, Era fill, XP fill, Achievement progress). Updates smoothly in-place.
    /// </summary>
    public sealed class ProgressBar : UiComponent<ProgressBarProps>
    {
        private readonly float _barHeight;
        private readonly bool _showCaptionRow;

        private RectTransform? _captionRow;
        private TextMeshProUGUI? _leftTxt;
        private TextMeshProUGUI? _rightTxt;
        private RectTransform _fillRt = null!;
        private Image _fillImg = null!;

        public ProgressBar(float barHeight = 10f, bool showCaptionRow = true)
        {
            _barHeight = barHeight;
            _showCaptionRow = showCaptionRow;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(root, spacing: 7f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            if (_showCaptionRow)
            {
                _captionRow = MaterialLayout.CreateChild(root, "CaptionRow");
                MaterialLayout.SetLayout(_captionRow, height: 22f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(_captionRow, spacing: 10f, align: TextAnchor.MiddleLeft);

                _leftTxt = MaterialLayout.CreateText(_captionRow, string.Empty, 15.5f, MaterialTokens.TextSecondary, FontWeight.Medium, allowOverflow: true);
                MaterialLayout.SetLayout(_leftTxt, height: 22f, flexW: 1f, flexH: 0f);

                _rightTxt = MaterialLayout.CreateText(_captionRow, string.Empty, 15.5f, MaterialTokens.TextBright, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(_rightTxt, height: 22f, flexW: 0f, flexH: 0f);
            }

            int rad = Mathf.Max(3, Mathf.RoundToInt(_barHeight * 0.5f));
            var track = MaterialLayout.CreatePanel(root, "Track", new Color(1f, 1f, 1f, 0.09f), radius: rad);
            MaterialLayout.SetLayout(track, height: _barHeight, flexW: 1f, flexH: 0f);

            var mask = track.gameObject.AddComponent<RectMask2D>();
            mask.padding = Vector4.zero;

            _fillRt = MaterialLayout.CreateChild(track, "Fill");
            _fillRt.anchorMin = new Vector2(0f, 0f);
            _fillRt.anchorMax = new Vector2(0f, 1f);
            _fillRt.offsetMin = Vector2.zero;
            _fillRt.offsetMax = Vector2.zero;

            _fillImg = _fillRt.gameObject.AddComponent<Image>();
            _fillImg.type = Image.Type.Simple;
            _fillImg.raycastTarget = false;
        }

        protected override void OnBind(ProgressBarProps props)
        {
            if (_captionRow != null && _leftTxt != null && _rightTxt != null)
            {
                bool anyLabel = !string.IsNullOrWhiteSpace(props.LeftLabel) || !string.IsNullOrWhiteSpace(props.RightLabel);
                _captionRow.gameObject.SetActive(anyLabel);
                if (anyLabel)
                {
                    _leftTxt.text = props.LeftLabel ?? string.Empty;
                    _rightTxt.text = props.RightLabel ?? string.Empty;
                }
            }

            float ratio = props.Ratio;
            _fillRt.gameObject.SetActive(ratio > 0.002f);
            if (ratio > 0.002f)
            {
                _fillRt.anchorMax = new Vector2(Mathf.Max(0.025f, ratio), 1f);
                _fillImg.sprite = MaterialTokens.GetHorizontalGradientSprite(props.FillLeft, props.FillRight);
                _fillImg.color = Color.white;
            }
        }
    }
}
