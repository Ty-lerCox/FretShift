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
        public readonly string? IconName;

        public FretActionButtonProps(
            string label,
            FretButtonVariant variant = FretButtonVariant.PrimaryCyan,
            Color? fretDotColor = null,
            Action? onClick = null,
            string? iconName = null)
        {
            Label = label;
            Variant = variant;
            FretDotColor = fretDotColor;
            OnClick = onClick;
            IconName = iconName;
        }
    }

    /// <summary>
    /// M3 Expressive 10-Foot hero CTA or secondary stadium pill button (<c>9999px</c> SDF radius).
    /// Primary actions render with Studio Gold (<c>#F5BC4E -> #D99226</c>) gradient, dark espresso ink,
    /// warm gold SDF drop glow, and crisp <c>Outfit</c> ExtraBold typography.
    /// </summary>
    public sealed class FretActionButton : UiComponent<FretActionButtonProps>
    {
        private readonly float _height;
        private readonly float _fontSize;
        private readonly int _padX;
        private readonly bool _expandWidth;
        private readonly float? _minWidth;

        private SdfRoundedImage _bg = null!;
        private Image _iconImg = null!;
        private RectTransform _fretHost = null!;
        private TextMeshProUGUI _label = null!;
        private Action? _currentClick;
        private FretPromptKind? _lastPromptKind;

        public FretActionButton(
            float height = 60f,
            float fontSize = 22f,
            int padX = 28,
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
            MaterialLayout.CreateSdfPill(parent, "FretActionButton", MaterialTokens.Primary, raycastTarget: true).rectTransform;

        protected override void OnMount(RectTransform root)
        {
            _bg = root.GetComponent<SdfRoundedImage>();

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

            var iconRt = MaterialLayout.CreateChild(root, "LeadIcon");
            MaterialLayout.SetLayout(iconRt, width: 24f, height: 24f, flexW: 0f, flexH: 0f);
            _iconImg = iconRt.gameObject.AddComponent<Image>();
            _iconImg.preserveAspect = true;
            _iconImg.raycastTarget = false;
            iconRt.gameObject.SetActive(false);

            _fretHost = MaterialLayout.CreateChild(root, "FretBadgeHost");
            MaterialLayout.SetLayout(_fretHost, width: 24f, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_fretHost, align: TextAnchor.MiddleCenter);
            _fretHost.gameObject.SetActive(false);

            _label = MaterialLayout.CreateDisplayText(
                root,
                string.Empty,
                _fontSize,
                MaterialTokens.OnPrimary,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                uppercase: false,
                allowOverflow: true);
            _label.characterSpacing = 0.2f;
            MaterialLayout.SetLayout(_label, height: MaterialLayout.SafeLineHeight(_fontSize), flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(root, () => _currentClick?.Invoke());
        }

        protected override void OnBind(FretActionButtonProps props)
        {
            _currentClick = props.OnClick;
            _label.text = props.Label;

            switch (props.Variant)
            {
                case FretButtonVariant.PrimaryCyan:
                    _bg.SetGradient(MaterialTokens.Primary, MaterialTokens.PrimaryGradientEnd, horizontal: false);
                    _bg.SetBorder(1f, MaterialTokens.WithAlpha(Color.white, 0.16f));
                    _bg.SetElevationShadow(10f, -4f, 0.22f, goldGlow: false);
                    _label.color = MaterialTokens.OnPrimary;
                    break;

                case FretButtonVariant.SecondaryTonal:
                    _bg.ClearGradient();
                    _bg.color = MaterialTokens.SurfaceContainerHigh;
                    _bg.SetBorder(0f, Color.clear);
                    _bg.ClearShadow();
                    _label.color = MaterialTokens.OnSurface;
                    break;

                case FretButtonVariant.WarningAmber:
                    _bg.SetGradient(MaterialTokens.FretOrangeFill, MaterialTokens.PrimaryGradientEnd, horizontal: false);
                    _bg.SetBorder(1f, MaterialTokens.WithAlpha(Color.white, 0.16f));
                    _bg.SetElevationShadow(10f, -4f, 0.22f, goldGlow: false);
                    _label.color = MaterialTokens.OnPrimary;
                    break;

                case FretButtonVariant.DangerCrimson:
                    _bg.ClearGradient();
                    _bg.color = MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.18f);
                    _bg.SetBorder(1.5f, MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.45f));
                    _bg.ClearShadow();
                    _label.color = MaterialTokens.ErrorWarmCrimson;
                    break;

                default:
                    _bg.ClearGradient();
                    _bg.color = MaterialTokens.SurfaceContainer;
                    _bg.SetBorder(0f, Color.clear);
                    _bg.ClearShadow();
                    _label.color = MaterialTokens.OnSurfaceMuted;
                    break;
            }

            string? resolvedIcon = props.IconName;
            if (string.IsNullOrWhiteSpace(resolvedIcon) && props.Variant == FretButtonVariant.PrimaryCyan && !props.FretDotColor.HasValue)
            {
                resolvedIcon = "play_arrow";
            }

            Sprite? iconSprite = !string.IsNullOrWhiteSpace(resolvedIcon)
                ? V3AssetCache.GetIconSprite(resolvedIcon)
                : null;

            if (iconSprite != null)
            {
                _iconImg.sprite = iconSprite;
                _iconImg.color = _label.color;
                _iconImg.gameObject.SetActive(true);
                _fretHost.gameObject.SetActive(false);
            }
            else
            {
                _iconImg.gameObject.SetActive(false);
                bool hasFret = props.FretDotColor.HasValue;
                _fretHost.gameObject.SetActive(hasFret);
                if (hasFret)
                {
                    var kind = MaterialTokens.ClassifyFretColor(props.FretDotColor!.Value);
                    if (_lastPromptKind != kind)
                    {
                        _lastPromptKind = kind;
                        for (int i = _fretHost.childCount - 1; i >= 0; i--)
                        {
                            UnityEngine.Object.Destroy(_fretHost.GetChild(i).gameObject);
                        }
                        MaterialLayout.CreateFretPromptBadge(_fretHost, kind, size: 24f);
                    }
                }
            }
        }
    }
}
