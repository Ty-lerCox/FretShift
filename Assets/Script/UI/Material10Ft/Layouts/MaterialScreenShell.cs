#nullable enable
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    public sealed class MaterialScreenShellOptions
    {
        public float TopBarHeight = 76f;
        public float SubBarHeight = 50f;
        public bool ShowSubBar = false;
        public float FooterHeight = 58f;
        public float HorizontalPadding = 64f;
        public float CyanGlowAlpha = 0.14f;
        public float GoldGlowAlpha = 0.05f;

        // V3 M3 Expressive Backdrop & Scrim Controls
        public Color? BackgroundColor;
        public Texture? BackdropTexture;
        public float BackdropAlpha = 0.92f;
        public float BackdropTopNormalized = 1f;
        public float BackdropBottomNormalized = 0f;
        public bool ShowLeftStageScrim = false;
        public bool ShowBottomFadeScrim = false;
        public bool TransparentFooter = true;
        public bool TransparentBackground = false;
    }

    /// <summary>
    /// Master AAA UI v3 M3 Expressive page shell shared across all FretShift screens.
    /// Supports full-bleed 4K editorial concert/venue/studio backdrops, dithered directional stage scrims,
    /// dynamic album-art ambient radial washes, and the canonical 5-Fret Guitar legend dock.
    /// </summary>
    public sealed class MaterialScreenShell : UiComponent
    {
        private readonly MaterialScreenShellOptions _options;

        private Image _bgImage = null!;
        private RawImage? _backdropRaw;
        private Image? _primaryAmbientGlow;

        public RectTransform TopBarSlot { get; private set; } = null!;
        public RectTransform SubBarSlot { get; private set; } = null!;
        public RectTransform BodySlot { get; private set; } = null!;
        public FretFooterDock Footer { get; private set; } = null!;

        public MaterialScreenShell(MaterialScreenShellOptions? options = null)
        {
            _options = options ?? new MaterialScreenShellOptions();
        }

        protected override RectTransform CreateRoot(Transform parent)
        {
            var frame = MaterialLayout.CreateChild(parent, "MaterialScreenShell");
            MaterialLayout.Stretch(frame);
            return frame;
        }

        protected override void OnMount(RectTransform root)
        {
            _bgImage = root.gameObject.AddComponent<Image>();
            _bgImage.color = _options.TransparentBackground
                ? Color.clear
                : (_options.BackgroundColor ?? MaterialTokens.Surface);
            _bgImage.raycastTarget = !_options.TransparentBackground;

            // Optional 4K Photographic Concert / Venue / Studio Backdrop (strictly ignoreLayout = true)
            var backdropRt = MaterialLayout.CreateChild(root, "EditorialBackdrop");
            backdropRt.anchorMin = new Vector2(0f, _options.BackdropBottomNormalized);
            backdropRt.anchorMax = new Vector2(1f, _options.BackdropTopNormalized);
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            MaterialLayout.SetLayout(backdropRt, ignoreLayout: true);

            _backdropRaw = backdropRt.gameObject.AddComponent<RawImage>();
            _backdropRaw.raycastTarget = false;
            SetBackdropTexture(_options.BackdropTexture, _options.BackdropAlpha);

            if (_options.ShowLeftStageScrim)
            {
                var leftScrim = MaterialLayout.CreateSdfSurface(
                    root,
                    "LeftStageScrim",
                    MaterialTokens.Surface,
                    radius: 0f,
                    gradientEndColor: MaterialTokens.WithAlpha(MaterialTokens.Surface, 0.08f),
                    horizontalGradient: true,
                    raycastTarget: false);
                leftScrim.rectTransform.anchorMin = new Vector2(0f, 0f);
                leftScrim.rectTransform.anchorMax = new Vector2(0.72f, 1f);
                leftScrim.rectTransform.offsetMin = Vector2.zero;
                leftScrim.rectTransform.offsetMax = Vector2.zero;
                MaterialLayout.SetLayout(leftScrim, ignoreLayout: true);
            }

            if (_options.ShowBottomFadeScrim)
            {
                var botScrim = MaterialLayout.CreateSdfSurface(
                    root,
                    "BottomFadeScrim",
                    MaterialTokens.WithAlpha(MaterialTokens.Surface, 0.16f),
                    radius: 0f,
                    gradientEndColor: MaterialTokens.Surface,
                    horizontalGradient: false,
                    raycastTarget: false);
                botScrim.rectTransform.anchorMin = new Vector2(0f, 0f);
                botScrim.rectTransform.anchorMax = new Vector2(1f, 1f);
                botScrim.rectTransform.offsetMin = Vector2.zero;
                botScrim.rectTransform.offsetMax = Vector2.zero;
                MaterialLayout.SetLayout(botScrim, ignoreLayout: true);
            }

            // Smooth 256x256 dithered radial ambient washes (warm Studio Amber / Album Art tint)
            var radial = MaterialTokens.GetRadialGlowSprite();

            if (_options.CyanGlowAlpha > 0.001f)
            {
                var warmGlow = MaterialLayout.CreateChild(root, "AmbientPrimaryWash");
                warmGlow.anchorMin = new Vector2(0.38f, 0.18f);
                warmGlow.anchorMax = new Vector2(1.16f, 1.18f);
                warmGlow.offsetMin = Vector2.zero;
                warmGlow.offsetMax = Vector2.zero;
                MaterialLayout.SetLayout(warmGlow, ignoreLayout: true);
                _primaryAmbientGlow = warmGlow.gameObject.AddComponent<Image>();
                _primaryAmbientGlow.sprite = radial;
                _primaryAmbientGlow.type = Image.Type.Simple;
                _primaryAmbientGlow.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, _options.CyanGlowAlpha);
                _primaryAmbientGlow.raycastTarget = false;
            }

            if (_options.GoldGlowAlpha > 0.001f)
            {
                var secondaryGlow = MaterialLayout.CreateChild(root, "AmbientSecondaryWash");
                secondaryGlow.anchorMin = new Vector2(-0.14f, -0.22f);
                secondaryGlow.anchorMax = new Vector2(0.52f, 0.50f);
                secondaryGlow.offsetMin = Vector2.zero;
                secondaryGlow.offsetMax = Vector2.zero;
                MaterialLayout.SetLayout(secondaryGlow, ignoreLayout: true);
                var img = secondaryGlow.gameObject.AddComponent<Image>();
                img.sprite = radial;
                img.type = Image.Type.Simple;
                img.color = MaterialTokens.WithAlpha(MaterialTokens.PrimaryGradientEnd, _options.GoldGlowAlpha);
                img.raycastTarget = false;
            }

            MaterialLayout.AddVLayout(root, spacing: 0f, padding: null, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 1. TopBar Slot
            TopBarSlot = MaterialLayout.CreateChild(root, "TopBarSlot");
            MaterialLayout.SetLayout(TopBarSlot, height: _options.TopBarHeight, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(TopBarSlot, spacing: 0f, padding: null, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            // 2. Optional SubBar Slot
            SubBarSlot = MaterialLayout.CreateChild(root, "SubBarSlot");
            MaterialLayout.SetLayout(SubBarSlot, height: _options.SubBarHeight, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(SubBarSlot, spacing: 0f, padding: null, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
            SubBarSlot.gameObject.SetActive(_options.ShowSubBar);

            // 3. Body Slot (absorbs all remaining vertical height cleanly)
            BodySlot = MaterialLayout.CreateChild(root, "BodySlot");
            MaterialLayout.SetLayout(BodySlot, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(BodySlot, spacing: 0f, padding: null, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            // 4. Canonical 5-Fret Guitar Legend Footer Dock
            Footer = new FretFooterDock(_options.FooterHeight, Mathf.RoundToInt(_options.HorizontalPadding), _options.TransparentFooter);
            Footer.Mount(root);
        }

        public void SetSubBarVisible(bool visible)
        {
            if (SubBarSlot != null && SubBarSlot.gameObject.activeSelf != visible)
            {
                SubBarSlot.gameObject.SetActive(visible);
            }
        }

        public void SetBackdropTexture(Texture? tex, float alpha = 0.92f)
        {
            if (_backdropRaw == null)
            {
                return;
            }

            bool hasTex = tex != null;
            _backdropRaw.gameObject.SetActive(hasTex);
            if (hasTex)
            {
                _backdropRaw.texture = tex;
                _backdropRaw.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        public void SetAmbientWashColor(Color tint, float alpha = 0.18f)
        {
            if (_primaryAmbientGlow != null)
            {
                _primaryAmbientGlow.color = MaterialTokens.WithAlpha(tint, alpha);
            }
        }
    }
}
