#nullable enable
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    public sealed class MaterialScreenShellOptions
    {
        public float TopBarHeight = 72f;
        public float SubBarHeight = 46f;
        public bool ShowSubBar = false;
        public float FooterHeight = 52f;
        public float HorizontalPadding = 40f;
        public float CyanGlowAlpha = 0.13f;
        public float GoldGlowAlpha = 0.05f;
    }

    /// <summary>
    /// Master 1440x810 page shell (Angular AppShell / PageLayout equivalent) shared across all 12 screens.
    /// Provides named slots (<see cref="TopBarSlot"/>, <see cref="SubBarSlot"/>, <see cref="BodySlot"/>)
    /// and a mounted <see cref="Footer"/> with smooth radial ambient glow overlays.
    /// </summary>
    public sealed class MaterialScreenShell : UiComponent
    {
        private readonly MaterialScreenShellOptions _options;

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
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = MaterialTokens.BgCanvas;
            bg.raycastTarget = true;

            // Smooth procedural radial ambient glows (strictly ignoreLayout = true)
            var radial = MaterialTokens.GetRadialGlowSprite();

            if (_options.CyanGlowAlpha > 0.001f)
            {
                var cyanGlow = MaterialLayout.CreateChild(root, "AmbientCyanGlow");
                cyanGlow.anchorMin = new Vector2(0.32f, 0.25f);
                cyanGlow.anchorMax = new Vector2(1.22f, 1.25f);
                cyanGlow.offsetMin = Vector2.zero;
                cyanGlow.offsetMax = Vector2.zero;
                MaterialLayout.SetLayout(cyanGlow, ignoreLayout: true);
                var img = cyanGlow.gameObject.AddComponent<Image>();
                img.sprite = radial;
                img.type = Image.Type.Simple;
                img.color = MaterialTokens.WithAlpha(MaterialTokens.Cyan, _options.CyanGlowAlpha);
                img.raycastTarget = false;
            }

            if (_options.GoldGlowAlpha > 0.001f)
            {
                var goldGlow = MaterialLayout.CreateChild(root, "AmbientGoldGlow");
                goldGlow.anchorMin = new Vector2(-0.12f, -0.22f);
                goldGlow.anchorMax = new Vector2(0.55f, 0.52f);
                goldGlow.offsetMin = Vector2.zero;
                goldGlow.offsetMax = Vector2.zero;
                MaterialLayout.SetLayout(goldGlow, ignoreLayout: true);
                var img = goldGlow.gameObject.AddComponent<Image>();
                img.sprite = radial;
                img.type = Image.Type.Simple;
                img.color = MaterialTokens.WithAlpha(MaterialTokens.Gold, _options.GoldGlowAlpha);
                img.raycastTarget = false;
            }

            MaterialLayout.AddVLayout(root, spacing: 0f, padding: null, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // 1. TopBar Slot
            TopBarSlot = MaterialLayout.CreateChild(root, "TopBarSlot");
            MaterialLayout.SetLayout(TopBarSlot, height: _options.TopBarHeight, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(TopBarSlot, spacing: 0f, padding: null, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);

            // 2. Optional SubBar Slot (PivotPillRail or SeatedPlayerSwitcher)
            SubBarSlot = MaterialLayout.CreateChild(root, "SubBarSlot");
            MaterialLayout.SetLayout(SubBarSlot, height: _options.SubBarHeight, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(SubBarSlot, spacing: 0f, padding: null, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
            SubBarSlot.gameObject.SetActive(_options.ShowSubBar);

            // 3. Body Slot (absorbs all remaining vertical height cleanly)
            BodySlot = MaterialLayout.CreateChild(root, "BodySlot");
            MaterialLayout.SetLayout(BodySlot, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(BodySlot, spacing: 0f, padding: null, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);

            // 4. Locked 5-Fret Footer Dock
            Footer = new FretFooterDock(_options.FooterHeight, Mathf.RoundToInt(_options.HorizontalPadding));
            Footer.Mount(root);
        }

        public void SetSubBarVisible(bool visible)
        {
            if (SubBarSlot != null && SubBarSlot.gameObject.activeSelf != visible)
            {
                SubBarSlot.gameObject.SetActive(visible);
            }
        }
    }
}
