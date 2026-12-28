#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    public enum FretButtonVariant
    {
        PrimaryCyan,
        SecondaryTonal,
        WarningAmber,
        DangerCrimson,
        MutedLocked,
    }

    public readonly struct FretActionButtonProps
    {
        public readonly string Label;
        public readonly FretButtonVariant Variant;
        public readonly Color? FretDotColor;
        public readonly Action? OnClick;

        public FretActionButtonProps(
            string label,
            FretButtonVariant variant = FretButtonVariant.PrimaryCyan,
            Color? fretDotColor = null,
            Action? onClick = null)
        {
            Label = label;
            Variant = variant;
            FretDotColor = fretDotColor;
            OnClick = onClick;
        }
    }

    /// <summary>
    /// Reusable 10-Foot hero CTA or secondary action button with an optional inline colored fret capsule
    /// (e.g., [●] ENTER BAND TOUR, [●] START GIG · 4 SONGS, [●] SWAP 2 SONGS).
    /// Auto-sizes cleanly around its label with generous padding so text never overflows.
    /// </summary>
    public sealed class FretActionButton : UiComponent<FretActionButtonProps>
    {
        private readonly float _height;
        private readonly float _fontSize;
        private readonly int _padX;
        private readonly bool _expandWidth;
        private readonly float? _minWidth;

        private Image _bg = null!;
        private Image _border = null!;
        private RectTransform _fretDot = null!;
        private Image _fretDotImg = null!;
        private TextMeshProUGUI _label = null!;
        private Action? _currentClick;

        public FretActionButton(
            float height = 56f,
            float fontSize = 25f,
            int padX = 24,
            bool expandWidth = false,
            float? minWidth = null)
        {
            _height = height;
            _fontSize = fontSize;
            _padX = padX;
            _expandWidth = expandWidth;
            _minWidth = minWidth;
        }

        protected override RectTransform CreateRoot(Transform parent) =>
            MaterialLayout.CreatePanel(parent, "FretActionButton", MaterialTokens.Cyan, radius: 14, raycastTarget: true);

        protected override void OnMount(RectTransform root)
        {
            _bg = root.GetComponent<Image>();
            _border = MaterialLayout.AddBorderOverlay(root, radius: 14, thickness: 1, Color.clear, "BtnBorder");

            MaterialLayout.SetLayout(
                root,
                height: _height,
                flexW: _expandWidth ? 1f : 0f,
                flexH: 0f,
                minW: _minWidth);
            MaterialLayout.AddHLayout(
                root,
                spacing: 12f,
                padding: new RectOffset(_padX, _padX, 0, 0),
                align: TextAnchor.MiddleCenter);

            _fretDot = MaterialLayout.CreateFretDot(root, MaterialTokens.Emerald, width: 20f, height: 13f);
            _fretDotImg = _fretDot.GetComponent<Image>();

            _label = MaterialLayout.CreateText(
                root,
                string.Empty,
                _fontSize,
                MaterialTokens.CyanDarkText,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                uppercase: true,
                allowOverflow: true);
            _label.characterSpacing = 2.4f;
            MaterialLayout.SetLayout(_label, height: MaterialLayout.SafeLineHeight(_fontSize), flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(root, () => _currentClick?.Invoke());
        }

        protected override void OnBind(FretActionButtonProps props)
        {
            _currentClick = props.OnClick;
            _label.text = props.Label;

            var (bgCol, txtCol, borderCol) = props.Variant switch
            {
                FretButtonVariant.PrimaryCyan => (MaterialTokens.Cyan, MaterialTokens.CyanDarkText, Color.clear),
                FretButtonVariant.SecondaryTonal => (MaterialTokens.BgElevated, MaterialTokens.TextPrimary, Color.clear),
                FretButtonVariant.WarningAmber => (MaterialTokens.Amber, MaterialTokens.CyanDarkText, Color.clear),
                FretButtonVariant.DangerCrimson => (MaterialTokens.WithAlpha(MaterialTokens.Crimson, 0.22f), MaterialTokens.CrimsonSoft, MaterialTokens.WithAlpha(MaterialTokens.Crimson, 0.50f)),
                _ => (MaterialTokens.BgElevated, MaterialTokens.TextMuted, MaterialTokens.Hairline),
            };

            _bg.color = bgCol;
            _label.color = txtCol;
            _border.color = borderCol;
            _border.gameObject.SetActive(borderCol.a > 0.01f);

            bool hasDot = props.FretDotColor.HasValue;
            _fretDot.gameObject.SetActive(hasDot);
            if (hasDot)
            {
                _fretDotImg.color = props.FretDotColor!.Value;
            }
        }
    }
}
