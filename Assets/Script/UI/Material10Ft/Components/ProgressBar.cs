#nullable enable
using DG.Tweening;
using TMPro;
using UnityEngine;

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
            FillLeft = fillLeft ?? MaterialTokens.PrimaryGradientEnd;
            FillRight = fillRight ?? MaterialTokens.Primary;
        }
    }

    /// <summary>
    /// M3 Expressive SDF pill progress bar (<c>surfaceContainerHighest</c> track + Studio Gold horizontal SDF gradient fill).
    /// Zero low-res gradient bitmap textures; razor-sharp rounded caps at any 4K DPI scale.
    /// </summary>
    public sealed class ProgressBar : UiComponent<ProgressBarProps>
    {
        private readonly float _barHeight;
        private readonly bool _showCaptionRow;

        private RectTransform? _captionRow;
        private TextMeshProUGUI? _leftTxt;
        private TextMeshProUGUI? _rightTxt;
        private RectTransform _fillRt = null!;
        private SdfRoundedImage _fillSdf = null!;
        private bool _hasBoundOnce;
        private float _lastRatio = -1f;

        public ProgressBar(float barHeight = 10f, bool showCaptionRow = true)
        {
            _barHeight = barHeight;
            _showCaptionRow = showCaptionRow;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(root, spacing: 9f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            if (_showCaptionRow)
            {
                _captionRow = MaterialLayout.CreateChild(root, "CaptionRow");
                MaterialLayout.SetLayout(_captionRow, height: 22f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(_captionRow, spacing: 10f, align: TextAnchor.MiddleLeft);

                _leftTxt = MaterialLayout.CreateText(_captionRow, string.Empty, 15f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true);
                MaterialLayout.SetLayout(_leftTxt, height: 22f, flexW: 1f, flexH: 0f);

                _rightTxt = MaterialLayout.CreateText(_captionRow, string.Empty, 15f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
                MaterialLayout.SetLayout(_rightTxt, height: 22f, flexW: 0f, flexH: 0f);
            }

            var track = MaterialLayout.CreateSdfPill(root, "Track", MaterialTokens.SurfaceContainerHighest);
            MaterialLayout.SetLayout(track, height: _barHeight, flexW: 1f, flexH: 0f);

            _fillSdf = MaterialLayout.CreateSdfSurface(
                track.rectTransform,
                "Fill",
                MaterialTokens.PrimaryGradientEnd,
                radius: MaterialTokens.RadiusFullPill,
                gradientEndColor: MaterialTokens.Primary,
                horizontalGradient: true);
            _fillRt = _fillSdf.rectTransform;
            _fillRt.anchorMin = new Vector2(0f, 0f);
            _fillRt.anchorMax = new Vector2(0f, 1f);
            _fillRt.offsetMin = Vector2.zero;
            _fillRt.offsetMax = Vector2.zero;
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
            bool ratioChanged = !_hasBoundOnce || !Mathf.Approximately(_lastRatio, ratio);
            bool wasBoundBefore = _hasBoundOnce;
            _hasBoundOnce = true;
            _lastRatio = ratio;

            _fillRt.DOKill();

            if (ratio <= 0.002f)
            {
                if (wasBoundBefore &&
                    ratioChanged &&
                    !MaterialMotion.ReducedMotion &&
                    _fillRt.gameObject.activeInHierarchy)
                {
                    DOTween.To(
                            () => _fillRt.anchorMax.x,
                            x => _fillRt.anchorMax = new Vector2(x, 1f),
                            0.02f,
                            MaterialMotion.ProgressFillSeconds)
                        .SetEase(Ease.OutCubic)
                        .SetUpdate(true)
                        .SetLink(_fillRt.gameObject)
                        .SetTarget(_fillRt)
                        .OnComplete(() =>
                        {
                            if (_fillRt != null && _lastRatio <= 0.002f)
                            {
                                _fillRt.gameObject.SetActive(false);
                            }
                        });
                }
                else
                {
                    _fillRt.anchorMax = new Vector2(0f, 1f);
                    _fillRt.gameObject.SetActive(false);
                }
                return;
            }

            float targetX = Mathf.Max(0.03f, ratio);
            _fillSdf.SetGradient(props.FillLeft, props.FillRight, horizontal: true);
            bool wasInactive = !_fillRt.gameObject.activeSelf;
            if (wasInactive)
            {
                _fillRt.gameObject.SetActive(true);
            }

            if (wasBoundBefore &&
                ratioChanged &&
                !MaterialMotion.ReducedMotion &&
                _fillRt.gameObject.activeInHierarchy)
            {
                float startX = wasInactive ? 0.03f : Mathf.Max(0.03f, _fillRt.anchorMax.x);
                _fillRt.anchorMax = new Vector2(startX, 1f);
                DOTween.To(
                        () => _fillRt.anchorMax.x,
                        x => _fillRt.anchorMax = new Vector2(x, 1f),
                        targetX,
                        MaterialMotion.ProgressFillSeconds)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(_fillRt.gameObject)
                    .SetTarget(_fillRt);
            }
            else
            {
                _fillRt.anchorMax = new Vector2(targetX, 1f);
            }
        }
    }
}
