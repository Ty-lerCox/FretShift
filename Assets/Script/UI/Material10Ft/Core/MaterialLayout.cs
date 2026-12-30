#nullable enable
using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    public readonly struct ConnectedButtonItem
    {
        public readonly string Id;
        public readonly string Label;
        public readonly Action? OnClick;

        public ConnectedButtonItem(string id, string label, Action? onClick = null)
        {
            Id = id;
            Label = label;
            OnClick = onClick;
        }
    }

    /// <summary>
    /// High-DPI GPU-SDF uGUI primitives backing all FretShift AAA UI v3 (Material 3 Expressive) screens.
    /// Every surface, pill, connected button group, circular 5-fret prompt, slider, switch, and rounded
    /// artwork container renders through <see cref="SdfRoundedImage"/> / <see cref="SdfRoundedRawImage"/>
    /// (<c>UI/FretShiftRoundedRectSDF</c>) for sub-pixel anti-aliasing at 1080p, 1440p, and 4K.
    /// </summary>
    public static class MaterialLayout
    {
        public static void ConfigureOverlayCanvas(
            GameObject host,
            int sortingOrder = MaterialTokens.OVERLAY_SORTING_ORDER,
            bool useV3Native1080p = true)
        {
            if (!host.TryGetComponent<Canvas>(out var canvas))
            {
                canvas = host.AddComponent<Canvas>();
            }

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            canvas.additionalShaderChannels =
                AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.TexCoord2 |
                AdditionalCanvasShaderChannels.TexCoord3 |
                AdditionalCanvasShaderChannels.Normal |
                AdditionalCanvasShaderChannels.Tangent;

            if (!host.TryGetComponent<CanvasScaler>(out var scaler))
            {
                scaler = host.AddComponent<CanvasScaler>();
            }

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = useV3Native1080p
                ? new Vector2(MaterialTokens.DESIGN_WIDTH, MaterialTokens.DESIGN_HEIGHT)
                : new Vector2(MaterialTokens.LEGACY_DESIGN_WIDTH, MaterialTokens.LEGACY_DESIGN_HEIGHT);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (!host.TryGetComponent<GraphicRaycaster>(out _))
            {
                host.AddComponent<GraphicRaycaster>();
            }
        }

        public static RectTransform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform) go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static HorizontalLayoutGroup AddHLayout(
            Component target,
            float spacing = 0f,
            RectOffset? padding = null,
            TextAnchor align = TextAnchor.MiddleLeft,
            bool expandWidth = false,
            bool expandHeight = false)
        {
            if (!target.TryGetComponent<HorizontalLayoutGroup>(out var hlg))
            {
                hlg = target.gameObject.AddComponent<HorizontalLayoutGroup>();
            }

            hlg.padding = padding ?? new RectOffset(0, 0, 0, 0);
            hlg.spacing = spacing;
            hlg.childAlignment = align;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = expandWidth;
            hlg.childForceExpandHeight = expandHeight;
            return hlg;
        }

        public static VerticalLayoutGroup AddVLayout(
            Component target,
            float spacing = 0f,
            RectOffset? padding = null,
            TextAnchor align = TextAnchor.UpperLeft,
            bool expandWidth = true,
            bool expandHeight = false)
        {
            if (!target.TryGetComponent<VerticalLayoutGroup>(out var vlg))
            {
                vlg = target.gameObject.AddComponent<VerticalLayoutGroup>();
            }

            vlg.padding = padding ?? new RectOffset(0, 0, 0, 0);
            vlg.spacing = spacing;
            vlg.childAlignment = align;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = expandWidth;
            vlg.childForceExpandHeight = expandHeight;
            return vlg;
        }

        public static LayoutElement SetLayout(
            Component target,
            float? width = null,
            float? height = null,
            float flexW = 0f,
            float flexH = 0f,
            float? minW = null,
            float? minH = null,
            bool ignoreLayout = false)
        {
            if (!target.TryGetComponent<LayoutElement>(out var le))
            {
                le = target.gameObject.AddComponent<LayoutElement>();
            }

            le.ignoreLayout = ignoreLayout;
            if (ignoreLayout)
            {
                return le;
            }

            if (width.HasValue)
            {
                le.preferredWidth = width.Value;
                le.minWidth = minW ?? width.Value;
            }
            else if (minW.HasValue)
            {
                le.minWidth = minW.Value;
            }

            if (height.HasValue)
            {
                float hVal = height.Value;
                if (hVal > 0f && target is TMP_Text tmp && tmp.textWrappingMode == TextWrappingModes.NoWrap)
                {
                    float minLineH = Mathf.Ceil(tmp.fontSize * 1.40f);
                    if (hVal < minLineH)
                    {
                        hVal = minLineH;
                    }
                }
                le.preferredHeight = hVal;
                le.minHeight = minH ?? hVal;
            }
            else if (minH.HasValue)
            {
                le.minHeight = minH.Value;
            }

            le.flexibleWidth = flexW;
            le.flexibleHeight = flexH;
            return le;
        }

        /// <summary>
        /// Creates a mathematical GPU-SDF rounded surface (<see cref="SdfRoundedImage"/>).
        /// Transparently upgrades all Material10Ft panels and cards across both Wave 1 and Wave 2 screens.
        /// </summary>
        public static RectTransform CreatePanel(
            Transform parent,
            string name,
            Color fillColor,
            int radius = MaterialTokens.RadiusCard,
            Color? borderColor = null,
            int borderThickness = 1,
            bool raycastTarget = false)
        {
            var sdf = CreateSdfSurface(
                parent,
                name,
                fillColor,
                radius: radius,
                borderColor: borderColor,
                borderThickness: borderColor.HasValue ? borderThickness : 0f,
                raycastTarget: raycastTarget);
            return sdf.rectTransform;
        }

        public static SdfRoundedImage CreateSdfSurface(
            Transform parent,
            string name,
            Color fillColor,
            float radius = MaterialTokens.RadiusCard,
            ConnectedSegment segment = ConnectedSegment.Single,
            Color? gradientEndColor = null,
            bool horizontalGradient = false,
            Color? borderColor = null,
            float borderThickness = 0f,
            float shadowSoftness = 0f,
            float shadowOffsetY = -12f,
            float shadowAlpha = 0f,
            bool shadowIsGoldGlow = false,
            bool raycastTarget = false)
        {
            var rt = CreateChild(parent, name);
            var sdf = rt.gameObject.AddComponent<SdfRoundedImage>();
            sdf.color = fillColor;
            sdf.raycastTarget = raycastTarget;

            if (segment != ConnectedSegment.Single)
            {
                sdf.SetConnectedSegmentRadius(segment, MaterialTokens.RadiusConnectedInner, radius >= 999f ? 9999f : radius);
            }
            else
            {
                sdf.SetUniformRadius(radius);
            }

            if (gradientEndColor.HasValue)
            {
                sdf.SetGradient(fillColor, gradientEndColor.Value, horizontalGradient);
            }

            if (borderColor.HasValue && borderThickness > 0.01f)
            {
                sdf.SetBorder(borderThickness, borderColor.Value);
            }

            if (shadowSoftness > 0.25f && shadowAlpha > 0.002f)
            {
                sdf.SetElevationShadow(shadowSoftness, shadowOffsetY, shadowAlpha, shadowIsGoldGlow);
            }

            return sdf;
        }

        public static SdfRoundedImage CreateSdfPill(
            Transform parent,
            string name,
            Color fillColor,
            Color? borderColor = null,
            float borderThickness = 0f,
            float shadowSoftness = 0f,
            float shadowOffsetY = -10f,
            float shadowAlpha = 0f,
            bool shadowIsGoldGlow = false,
            bool raycastTarget = false)
        {
            return CreateSdfSurface(
                parent,
                name,
                fillColor,
                radius: MaterialTokens.RadiusFullPill,
                borderColor: borderColor,
                borderThickness: borderThickness,
                shadowSoftness: shadowSoftness,
                shadowOffsetY: shadowOffsetY,
                shadowAlpha: shadowAlpha,
                shadowIsGoldGlow: shadowIsGoldGlow,
                raycastTarget: raycastTarget);
        }

        public static SdfRoundedImage CreateSdfButton(
            Transform parent,
            string name,
            string label,
            Action onClick,
            bool isPrimaryGold = false,
            bool isFocusedInverted = false,
            string? iconName = null,
            float height = 56f,
            float fontSize = 18f,
            int padX = 24)
        {
            Color bg = isFocusedInverted
                ? MaterialTokens.FocusSurface
                : isPrimaryGold
                    ? MaterialTokens.Primary
                    : MaterialTokens.SurfaceContainerHigh;
            Color ink = isFocusedInverted
                ? MaterialTokens.OnFocusSurface
                : isPrimaryGold
                    ? MaterialTokens.OnPrimary
                    : MaterialTokens.OnSurface;

            var pill = CreateSdfSurface(
                parent,
                name,
                bg,
                radius: MaterialTokens.RadiusFullPill,
                gradientEndColor: isPrimaryGold ? MaterialTokens.PrimaryGradientEnd : null,
                shadowSoftness: isFocusedInverted ? 28f : isPrimaryGold ? 22f : 0f,
                shadowOffsetY: isFocusedInverted ? -12f : isPrimaryGold ? -8f : 0f,
                shadowAlpha: isFocusedInverted ? 0.50f : isPrimaryGold ? 0.28f : 0f,
                shadowIsGoldGlow: isPrimaryGold,
                raycastTarget: true);

            SetLayout(pill, height: height, flexW: 0f, flexH: 0f);
            AddHLayout(pill, spacing: 10f, padding: new RectOffset(padX, padX, 0, 0), align: TextAnchor.MiddleCenter);

            if (!string.IsNullOrWhiteSpace(iconName))
            {
                CreateIcon(pill.rectTransform, iconName!, Mathf.Round(fontSize * 1.15f), ink);
            }

            var txt = isPrimaryGold || isFocusedInverted
                ? CreateDisplayText(pill.rectTransform, label, fontSize, ink, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true)
                : CreateText(pill.rectTransform, label, fontSize, ink, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            SetLayout(txt, height: SafeLineHeight(fontSize), flexW: 0f, flexH: 0f);

            MakeInteractive(pill.rectTransform, onClick);
            return pill;
        }

        public static SdfRoundedRawImage CreateSdfArt(
            Transform parent,
            string name,
            float radius = MaterialTokens.RadiusAlbumThumb,
            Texture? texture = null,
            float shadowSoftness = 16f,
            float shadowOffsetY = -8f,
            float shadowAlpha = 0.38f)
        {
            var rt = CreateChild(parent, name);
            var raw = rt.gameObject.AddComponent<SdfRoundedRawImage>();
            raw.SetUniformRadius(radius);
            raw.texture = texture;
            raw.color = texture != null ? Color.white : MaterialTokens.SurfaceContainerHigh;
            raw.raycastTarget = false;
            if (shadowSoftness > 0.25f && shadowAlpha > 0.002f)
            {
                raw.SetElevationShadow(shadowSoftness, shadowOffsetY, shadowAlpha);
            }
            return raw;
        }

        /// <summary>
        /// Creates a crisp high-DPI icon from <see cref="V3AssetCache"/> (4x-supersampled PNG with Trilinear mipmaps).
        /// </summary>
        public static Image? CreateIcon(
            Transform parent,
            string iconName,
            float size,
            Color tint,
            string? objectName = null)
        {
            var sprite = V3AssetCache.GetIconSprite(iconName);
            if (sprite == null)
            {
                return null;
            }

            var rt = CreateChild(parent, objectName ?? $"Icon_{iconName}");
            SetLayout(rt, width: size, height: size, flexW: 0f, flexH: 0f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Creates an authentic V3 circular 5-Fret Guitar badge (Green G, Red R, Yellow Y, Blue B, Orange O)
        /// or rounded pill prompt (Strum, Start).
        /// </summary>
        public static RectTransform CreateFretPromptBadge(
            Transform parent,
            FretPromptKind kind,
            float size = 26f)
        {
            var (glyph, fill, ink, isPill) = MaterialTokens.ResolveFretPromptVisual(kind);

            var badge = CreateSdfPill(
                parent,
                $"FretBadge_{glyph}",
                fill,
                shadowSoftness: 8f,
                shadowOffsetY: -3f,
                shadowAlpha: 0.40f,
                raycastTarget: false);

            if (isPill)
            {
                SetLayout(badge, height: size, flexW: 0f, flexH: 0f);
                AddHLayout(badge, padding: new RectOffset(11, 11, 0, 0), align: TextAnchor.MiddleCenter);
                var lbl = CreateText(badge.rectTransform, glyph, Mathf.Max(12.5f, size * 0.50f), ink, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                SetLayout(lbl, height: size, flexW: 0f, flexH: 0f);
            }
            else
            {
                SetLayout(badge, width: size, height: size, flexW: 0f, flexH: 0f);
                AddHLayout(badge, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
                var lbl = CreateDisplayText(badge.rectTransform, glyph, Mathf.Max(12.5f, size * 0.52f), ink, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                SetLayout(lbl, flexW: 1f, flexH: 1f);
            }

            return badge.rectTransform;
        }

        /// <summary>
        /// Builds an M3 Expressive Connected Button Group (pill outer ends + 8px inner joints).
        /// </summary>
        public static RectTransform CreateConnectedButtonGroup(
            Transform parent,
            string name,
            IReadOnlyList<ConnectedButtonItem> items,
            string activeId,
            float height = 46f,
            float fontSize = 15f,
            int padX = 22,
            bool invertedActive = false)
        {
            var group = CreateChild(parent, name);
            SetLayout(group, height: height, flexW: 0f, flexH: 0f);
            AddHLayout(group, spacing: 4f, align: TextAnchor.MiddleLeft);

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                bool active = string.Equals(item.Id, activeId, StringComparison.OrdinalIgnoreCase);
                ConnectedSegment seg = items.Count == 1
                    ? ConnectedSegment.Single
                    : i == 0
                        ? ConnectedSegment.Left
                        : i == items.Count - 1
                            ? ConnectedSegment.Right
                            : ConnectedSegment.Middle;

                Color bg = active
                    ? (invertedActive ? MaterialTokens.FocusSurface : MaterialTokens.PrimaryContainer)
                    : MaterialTokens.SurfaceContainer;
                Color ink = active
                    ? (invertedActive ? MaterialTokens.OnFocusSurface : MaterialTokens.OnPrimaryContainer)
                    : MaterialTokens.OnSurfaceVariant;

                var btn = CreateSdfSurface(
                    group,
                    $"Seg_{item.Id}",
                    bg,
                    radius: MaterialTokens.RadiusFullPill,
                    segment: seg,
                    raycastTarget: item.OnClick != null);
                SetLayout(btn, height: height, flexW: 0f, flexH: 0f);
                AddHLayout(btn, padding: new RectOffset(padX, padX, 0, 0), align: TextAnchor.MiddleCenter);

                var txt = CreateText(
                    btn.rectTransform,
                    item.Label,
                    fontSize,
                    ink,
                    active ? FontWeight.Heavy : FontWeight.SemiBold,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                SetLayout(txt, height: SafeLineHeight(fontSize), flexW: 0f, flexH: 0f);

                if (item.OnClick != null)
                {
                    var click = item.OnClick;
                    MakeInteractive(btn.rectTransform, click);
                }
            }

            return group;
        }

        /// <summary>
        /// Creates a tactile M3 Expressive slider (16px rounded track, Studio Gold fill, and crisp 6x32px vertical pill handle).
        /// </summary>
        public static Slider CreateSdfSlider(
            Transform parent,
            string name,
            float minValue,
            float maxValue,
            float initialValue,
            Action<float>? onValueChanged = null,
            float trackHeight = 16f,
            float thumbHeight = 24f)
        {
            var host = CreateChild(parent, name);
            SetLayout(host, height: Mathf.Max(26f, Mathf.Max(trackHeight + 12f, thumbHeight + 6f)), flexW: 1f, flexH: 0f);

            var bgImg = host.gameObject.AddComponent<Image>();
            bgImg.color = Color.clear;
            bgImg.raycastTarget = true;

            var track = CreateSdfPill(host, "Track", MaterialTokens.SurfaceContainerHighest);
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(0f, trackHeight);
            track.rectTransform.anchoredPosition = Vector2.zero;

            var fillArea = CreateChild(host, "FillArea");
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(-4f, trackHeight);
            fillArea.anchoredPosition = Vector2.zero;

            var fill = CreateSdfSurface(
                fillArea,
                "Fill",
                MaterialTokens.PrimaryGradientEnd,
                radius: MaterialTokens.RadiusFullPill,
                gradientEndColor: MaterialTokens.Primary,
                horizontalGradient: true);
            Stretch(fill.rectTransform);

            var handleSlideArea = CreateChild(host, "HandleSlideArea");
            Stretch(handleSlideArea, 4f, 0f, 4f, 0f);

            var handle = CreateSdfPill(
                handleSlideArea,
                "Handle",
                MaterialTokens.FocusSurface,
                shadowSoftness: 8f,
                shadowOffsetY: -2f,
                shadowAlpha: 0.45f,
                raycastTarget: true);
            handle.rectTransform.sizeDelta = new Vector2(8f, thumbHeight);

            var thumbHalo = AttachSliderThumbFeedback(host.gameObject, handle.rectTransform);
            _ = thumbHalo;

            var slider = host.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.transition = Selectable.Transition.None;
            slider.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            slider.minValue = minValue;
            slider.maxValue = maxValue;
            slider.SetValueWithoutNotify(Mathf.Clamp(initialValue, minValue, maxValue));

            if (onValueChanged != null)
            {
                slider.onValueChanged.AddListener(v => onValueChanged(v));
            }

            return slider;
        }

        /// <summary>
        /// Attaches a translucent Studio Gold M3 halo and smooth 100 ms <c>OutQuad</c> hover/drag thumb scale
        /// (<c>1.0 -&gt; 1.18</c>) to any uGUI slider track + thumb handle pair.
        /// </summary>
        public static SdfRoundedImage AttachSliderThumbFeedback(GameObject pointerHost, RectTransform thumbRt)
        {
            var haloRt = CreateChild(thumbRt, "M3ThumbGoldHalo");
            Stretch(haloRt, -6f, -5f, -6f, -5f);
            SetLayout(haloRt, ignoreLayout: true);

            var haloSdf = haloRt.gameObject.AddComponent<SdfRoundedImage>();
            haloSdf.IsPill = true;
            haloSdf.raycastTarget = false;
            haloSdf.EnableDither = false;
            haloSdf.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0f);
            haloSdf.SetBorder(2f, MaterialTokens.WithAlpha(MaterialTokens.Primary, 0f));

            if (!pointerHost.TryGetComponent<SliderThumbFeedbackRelay>(out var relay))
            {
                relay = pointerHost.AddComponent<SliderThumbFeedbackRelay>();
            }
            relay.Bind(thumbRt, haloSdf);
            return haloSdf;
        }

        public static void PulseSliderThumbStep(GameObject? pointerHost)
        {
            if (pointerHost != null && pointerHost.TryGetComponent<SliderThumbFeedbackRelay>(out var relay))
            {
                relay.PulseStep();
            }
        }

        /// <summary>
        /// Creates an M3 Expressive 56x32px toggle switch with an explicitly anchored 24px circular thumb
        /// (<c>x = 16</c> Off, <c>x = 40</c> On), smooth 160 ms <c>OutBack</c> glide, track color interpolation,
        /// brief thumb width stretch, and checkmark scale pop.
        /// </summary>
        public static RectTransform CreateSdfSwitch(
            Transform parent,
            string name,
            bool isOn,
            Action? onToggle = null)
        {
            bool hasPreviousState = false;
            bool previousIsOn = isOn;
            if (parent.gameObject.activeInHierarchy)
            {
                if (!parent.TryGetComponent<SwitchHostStateMemory>(out var mem))
                {
                    mem = parent.gameObject.AddComponent<SwitchHostStateMemory>();
                }
                hasPreviousState = mem.TryRecordAndDiff(name, isOn, out previousIsOn);
            }

            bool animateTransition = hasPreviousState && previousIsOn != isOn && !MaterialMotion.ReducedMotion;
            bool initialVisualOn = animateTransition ? previousIsOn : isOn;

            var track = CreateSdfPill(
                parent,
                name,
                initialVisualOn ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHighest,
                borderColor: initialVisualOn ? null : MaterialTokens.EmptySeatDashedBorder,
                borderThickness: initialVisualOn ? 0f : 1.5f,
                raycastTarget: onToggle != null);
            SetLayout(track, width: 56f, height: 32f, flexW: 0f, flexH: 0f);

            var thumb = CreateSdfPill(
                track.rectTransform,
                "Thumb",
                initialVisualOn ? MaterialTokens.OnPrimary : MaterialTokens.OnSurfaceVariant);
            var thumbRt = thumb.rectTransform;
            thumbRt.anchorMin = new Vector2(0f, 0.5f);
            thumbRt.anchorMax = new Vector2(0f, 0.5f);
            thumbRt.pivot = new Vector2(0.5f, 0.5f);
            thumbRt.sizeDelta = new Vector2(24f, 24f);
            thumbRt.anchoredPosition = new Vector2(initialVisualOn ? 40f : 16f, 0f);

            var chk = CreateChild(thumbRt, "Check");
            chk.anchorMin = new Vector2(0.5f, 0.5f);
            chk.anchorMax = new Vector2(0.5f, 0.5f);
            chk.pivot = new Vector2(0.5f, 0.5f);
            chk.sizeDelta = new Vector2(14f, 14f);
            chk.anchoredPosition = Vector2.zero;
            var chkImg = chk.gameObject.AddComponent<Image>();
            chkImg.sprite = MaterialTokens.GetCheckmarkSprite();
            chkImg.preserveAspect = true;
            chkImg.color = MaterialTokens.Primary;
            chkImg.raycastTarget = false;
            chk.localScale = initialVisualOn ? Vector3.one : Vector3.zero;
            chk.gameObject.SetActive(initialVisualOn);

            if (animateTransition)
            {
                MaterialMotion.ApplySwitchVisualState(track, thumb, chk, isOn, animate: true);
            }

            if (onToggle != null)
            {
                MakeInteractive(track.rectTransform, onToggle);
            }

            return track.rectTransform;
        }

        public static Image AddBorderOverlay(
            Transform parent,
            int radius,
            int thickness,
            Color color,
            string name = "BorderOverlay",
            float expand = 0f)
        {
            var borderRt = CreateChild(parent, name);
            borderRt.anchorMin = Vector2.zero;
            borderRt.anchorMax = Vector2.one;
            borderRt.offsetMin = new Vector2(-expand, -expand);
            borderRt.offsetMax = new Vector2(expand, expand);
            SetLayout(borderRt, ignoreLayout: true);

            var sdf = borderRt.gameObject.AddComponent<SdfRoundedImage>();
            sdf.color = Color.clear;
            sdf.SetUniformRadius(Mathf.Max(2, radius));
            sdf.SetBorder(Mathf.Max(1, thickness), color);
            sdf.raycastTarget = false;
            return sdf;
        }

        public static Image AddLeftEdgeBar(
            Transform parent,
            float width,
            Color color,
            string name = "LeftEdgeBar",
            float verticalInset = 0f)
        {
            var barRt = CreateChild(parent, name);
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.offsetMin = new Vector2(0f, verticalInset);
            barRt.offsetMax = new Vector2(width, -verticalInset);
            SetLayout(barRt, ignoreLayout: true);

            var sdf = barRt.gameObject.AddComponent<SdfRoundedImage>();
            sdf.color = color;
            sdf.SetUniformRadius(width * 0.5f);
            sdf.raycastTarget = false;
            return sdf;
        }

        public static GameObject AddFocusHalo(Transform parent, int radius = MaterialTokens.RadiusCard, Color? ringColor = null)
        {
            Color col = ringColor ?? MaterialTokens.Primary;
            var container = CreateChild(parent, "FocusHalo");
            Stretch(container, -1f, -1f, -1f, -1f);
            SetLayout(container, ignoreLayout: true);

            AddBorderOverlay(container, radius + 3, 4, MaterialTokens.WithAlpha(col, 0.22f), "OuterGlow", expand: 2f);
            AddBorderOverlay(container, radius, 2, MaterialTokens.WithAlpha(col, 0.70f), "InnerRing", expand: 0f);

            container.gameObject.SetActive(false);
            return container.gameObject;
        }

        /// <summary>
        /// Creates a sculptural M3 Expressive <c>Outfit</c> Display/Headline label.
        /// </summary>
        public static TextMeshProUGUI CreateDisplayText(
            Transform parent,
            string text,
            float fontSize,
            Color color,
            FontWeight weight = FontWeight.Bold,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft,
            bool wrap = false,
            bool uppercase = false,
            bool allowOverflow = false)
        {
            return CreateTextInternal(
                parent,
                text,
                fontSize,
                color,
                weight,
                alignment,
                wrap,
                uppercase,
                allowOverflow,
                useDisplayFont: true);
        }

        /// <summary>
        /// Creates a crisp <c>Plus Jakarta Sans</c> (or <c>Outfit</c> for large titles) SDF label.
        /// </summary>
        public static TextMeshProUGUI CreateText(
            Transform parent,
            string text,
            float fontSize,
            Color color,
            FontWeight weight = FontWeight.Regular,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft,
            bool wrap = false,
            bool uppercase = false,
            bool allowOverflow = false)
        {
            bool autoDisplay = fontSize >= 24f && weight >= FontWeight.Bold;
            return CreateTextInternal(
                parent,
                text,
                fontSize,
                color,
                weight,
                alignment,
                wrap,
                uppercase,
                allowOverflow,
                useDisplayFont: autoDisplay);
        }

        private static TextMeshProUGUI CreateTextInternal(
            Transform parent,
            string text,
            float fontSize,
            Color color,
            FontWeight weight,
            TextAlignmentOptions alignment,
            bool wrap,
            bool uppercase,
            bool allowOverflow,
            bool useDisplayFont)
        {
            var rt = CreateChild(parent, "Label");
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();

            var font = useDisplayFont ? MaterialTokens.GetDisplayFont() : MaterialTokens.GetUiFont();
            if (font != null)
            {
                tmp.font = font;
                if (font.material != null)
                {
                    tmp.fontSharedMaterial = font.material;
                }
            }

            tmp.enableAutoSizing = false;
            tmp.fontSize = fontSize;
            tmp.fontWeight = weight;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.richText = true;
            tmp.raycastTarget = false;
            tmp.extraPadding = wrap || allowOverflow;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = (wrap || allowOverflow) ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            if (uppercase)
            {
                tmp.fontStyle = FontStyles.UpperCase;
            }

            tmp.text = text;
            return tmp;
        }

        /// <summary>
        /// Computes a guaranteed-safe vertical height for a single-line Outfit / Plus Jakarta Sans label.
        /// </summary>
        public static float SafeLineHeight(float fontSize) => Mathf.Ceil(fontSize * 1.42f);

        public static RectTransform CreateSpacer(Transform parent, bool flexW = false, bool flexH = false, float width = 0f, float height = 0f)
        {
            var sp = CreateChild(parent, "Spacer");
            var le = sp.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = flexW ? 1f : 0f;
            le.flexibleHeight = flexH ? 1f : 0f;
            if (width > 0f) le.preferredWidth = width;
            if (height > 0f) le.preferredHeight = height;
            return sp;
        }

        public static RectTransform CreateStatusDot(Transform parent, Color color, float size = 9f)
        {
            var dot = CreateSdfPill(parent, "Dot", color);
            SetLayout(dot, width: size, height: size, flexW: 0f, flexH: 0f);
            return dot.rectTransform;
        }

        public static RectTransform CreateFretDot(Transform parent, Color color, float width = 24f, float height = 24f)
        {
            var kind = MaterialTokens.ClassifyFretColor(color);
            float diameter = Mathf.Max(18f, Mathf.Max(width, height));
            return CreateFretPromptBadge(parent, kind, size: diameter);
        }

        public static RectTransform CreateDivider(Transform parent, Color? color = null, float thickness = 1f)
        {
            var div = CreateChild(parent, "Divider");
            SetLayout(div, height: thickness, flexW: 1f, flexH: 0f);
            var img = div.gameObject.AddComponent<Image>();
            img.color = color ?? MaterialTokens.Divider;
            img.raycastTarget = false;
            return div;
        }

        public static ScrollRect CreateVerticalScrollView(
            Transform parent,
            string name,
            float spacing = 10f,
            RectOffset? padding = null)
        {
            var scrollRt = CreateChild(parent, name);
            SetLayout(scrollRt, flexW: 1f, flexH: 1f, minH: 0f);

            var scrollImg = scrollRt.gameObject.AddComponent<Image>();
            scrollImg.color = Color.clear;
            scrollImg.raycastTarget = true;

            var viewport = CreateChild(scrollRt, "Viewport");
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;

            var content = CreateChild(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            AddVLayout(content, spacing: spacing, padding: padding ?? new RectOffset(6, 8, 6, 12), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var csf = content.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            scrollRt.gameObject.AddComponent<ScrollWheelHoverGuard>();
            scrollRt.gameObject.AddComponent<ScrollTweenTracker>();

            return scroll;
        }

        public static void StepScrollRect(ScrollRect? scroll, int direction, float pixelsPerStep = 104f, bool instant = false)
        {
            if (scroll == null || scroll.viewport == null || scroll.content == null)
            {
                return;
            }

            float contentHeight = scroll.content.rect.height;
            float viewportHeight = scroll.viewport.rect.height;
            float scrollable = contentHeight - viewportHeight;
            if (scrollable <= 1f)
            {
                return;
            }

            ResetHoverGuardForNewScreen();
            float deltaNorm = (pixelsPerStep * direction) / scrollable;

            var tracker = GetOrAddScrollTracker(scroll);
            float baseNorm = tracker.HasActiveTarget ? tracker.TargetNormalized : scroll.verticalNormalizedPosition;
            float targetNorm = Mathf.Clamp01(baseNorm - deltaNorm);
            tracker.TweenToVertical(scroll, targetNorm, instant);
        }

        public static void ScrollIntoView(ScrollRect? scroll, RectTransform? item, float margin = 12f, bool instant = false)
        {
            if (scroll == null || item == null || scroll.viewport == null || scroll.content == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);

            var tracker = GetOrAddScrollTracker(scroll);
            float contentHeight = scroll.content.rect.height;
            float viewportHeight = scroll.viewport.rect.height;
            if (contentHeight <= viewportHeight + 1f)
            {
                tracker.KillActiveTween();
                scroll.verticalNormalizedPosition = 1f;
                return;
            }

            Vector3 itemWorldTop = item.TransformPoint(new Vector3(0f, item.rect.yMax, 0f));
            Vector3 itemWorldBottom = item.TransformPoint(new Vector3(0f, item.rect.yMin, 0f));
            float topInContent = -scroll.content.InverseTransformPoint(itemWorldTop).y;
            float bottomInContent = -scroll.content.InverseTransformPoint(itemWorldBottom).y;

            float scrollable = contentHeight - viewportHeight;
            float referenceNorm = tracker.HasActiveTarget ? tracker.TargetNormalized : scroll.verticalNormalizedPosition;
            float currentOffset = (1f - referenceNorm) * scrollable;

            float targetOffset = currentOffset;
            if (topInContent - margin < currentOffset)
            {
                targetOffset = Mathf.Max(0f, topInContent - margin);
            }
            else if (bottomInContent + margin > currentOffset + viewportHeight)
            {
                targetOffset = Mathf.Min(scrollable, bottomInContent + margin - viewportHeight);
            }

            float targetNorm = Mathf.Clamp01(1f - targetOffset / scrollable);
            tracker.TweenToVertical(scroll, targetNorm, instant);
        }

        private static ScrollTweenTracker GetOrAddScrollTracker(ScrollRect scroll)
        {
            if (!scroll.TryGetComponent<ScrollTweenTracker>(out var tracker))
            {
                tracker = scroll.gameObject.AddComponent<ScrollTweenTracker>();
            }
            return tracker;
        }

        public static Button MakeInteractive(
            RectTransform target,
            Action onClick,
            Action? onHover = null,
            bool tactileFeedback = true)
        {
            if (!target.TryGetComponent<Graphic>(out var graphic))
            {
                var addedImg = target.gameObject.AddComponent<Image>();
                if (addedImg != null)
                {
                    addedImg.color = Color.clear;
                    graphic = addedImg;
                }
            }

            if (graphic != null)
            {
                graphic.raycastTarget = true;
            }

            if (!target.TryGetComponent<Button>(out var btn))
            {
                btn = target.gameObject.AddComponent<Button>();
            }
            btn.targetGraphic = graphic;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => onClick());

            if (tactileFeedback)
            {
                if (!target.TryGetComponent<MaterialInteractiveFeedback>(out var feedback))
                {
                    feedback = target.gameObject.AddComponent<MaterialInteractiveFeedback>();
                }
                feedback.FeedbackEnabled = true;
            }
            else if (target.TryGetComponent<MaterialInteractiveFeedback>(out var existingFeedback))
            {
                existingFeedback.FeedbackEnabled = false;
            }

            if (onHover != null)
            {
                if (!target.TryGetComponent<HoverGuard>(out var relay))
                {
                    relay = target.gameObject.AddComponent<HoverGuard>();
                }
                relay.Hovered = onHover;
            }

            return btn;
        }

        public static void ResetHoverGuardForNewScreen() => HoverGuard.ResetForNewMenu();

        private sealed class SwitchHostStateMemory : MonoBehaviour
        {
            private readonly Dictionary<string, bool> _states = new(StringComparer.Ordinal);

            public bool TryRecordAndDiff(string key, bool newState, out bool previousState)
            {
                if (_states.TryGetValue(key, out previousState))
                {
                    _states[key] = newState;
                    return true;
                }

                previousState = newState;
                _states[key] = newState;
                return false;
            }

            private void OnDisable()
            {
                _states.Clear();
            }
        }

        private sealed class SliderThumbFeedbackRelay :
            MonoBehaviour,
            IPointerEnterHandler,
            IPointerExitHandler,
            IPointerDownHandler,
            IPointerUpHandler,
            IBeginDragHandler,
            IEndDragHandler
        {
            private RectTransform? _thumbRt;
            private SdfRoundedImage? _haloSdf;
            private bool _hovered;
            private bool _dragging;

            public void Bind(RectTransform thumbRt, SdfRoundedImage haloSdf)
            {
                _thumbRt = thumbRt;
                _haloSdf = haloSdf;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                _hovered = true;
                UpdateThumbState();
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _hovered = false;
                UpdateThumbState();
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Left)
                {
                    _dragging = true;
                    UpdateThumbState();
                }
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Left)
                {
                    _dragging = false;
                    UpdateThumbState();
                }
            }

            public void OnBeginDrag(PointerEventData eventData)
            {
                _dragging = true;
                UpdateThumbState();
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                _dragging = false;
                UpdateThumbState();
            }

            public void PulseStep()
            {
                if (_thumbRt == null || _haloSdf == null || MaterialMotion.ReducedMotion || !isActiveAndEnabled)
                {
                    return;
                }

                _thumbRt.DOKill();
                _haloSdf.DOKill();

                DOTween.Sequence()
                    .Append(_thumbRt.DOScale(1.18f, 0.06f).SetEase(Ease.OutQuad))
                    .Append(_thumbRt.DOScale(_hovered || _dragging ? 1.18f : 1f, 0.09f).SetEase(Ease.OutQuad))
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_thumbRt);

                float restAlpha = _dragging ? 0.30f : (_hovered ? 0.20f : 0f);
                float restBorder = _dragging ? 0.54f : (_hovered ? 0.36f : 0f);
                DOTween.Sequence()
                    .Append(DOTween.To(
                        () => _haloSdf.color.a,
                        a =>
                        {
                            _haloSdf.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, a);
                            _haloSdf.BorderColor = MaterialTokens.WithAlpha(MaterialTokens.Primary, Mathf.Clamp01(a * 1.8f));
                        },
                        0.28f,
                        0.06f).SetEase(Ease.OutQuad))
                    .Append(DOTween.To(
                        () => _haloSdf.color.a,
                        a =>
                        {
                            _haloSdf.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, a);
                            _haloSdf.BorderColor = MaterialTokens.WithAlpha(MaterialTokens.Primary, restAlpha > 0f ? restBorder : Mathf.Clamp01(a * 1.8f));
                        },
                        restAlpha,
                        0.10f).SetEase(Ease.OutQuad))
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_haloSdf);
            }

            private void UpdateThumbState()
            {
                if (_thumbRt == null || _haloSdf == null)
                {
                    return;
                }

                bool active = _hovered || _dragging;
                float targetScale = active ? 1.18f : 1f;
                float targetFillAlpha = _dragging ? 0.30f : (_hovered ? 0.20f : 0f);
                float targetBorderAlpha = _dragging ? 0.54f : (_hovered ? 0.36f : 0f);

                _thumbRt.DOKill();
                _haloSdf.DOKill();

                if (MaterialMotion.ReducedMotion || !isActiveAndEnabled)
                {
                    _thumbRt.localScale = new Vector3(targetScale, targetScale, 1f);
                    _haloSdf.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, targetFillAlpha);
                    _haloSdf.BorderColor = MaterialTokens.WithAlpha(MaterialTokens.Primary, targetBorderAlpha);
                    return;
                }

                _thumbRt.DOScale(targetScale, MaterialMotion.SliderHaloSeconds)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_thumbRt);

                float startFill = _haloSdf.color.a;
                float startBorder = _haloSdf.BorderColor.a;
                DOTween.To(
                        () => 0f,
                        t =>
                        {
                            _haloSdf.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, Mathf.Lerp(startFill, targetFillAlpha, t));
                            _haloSdf.BorderColor = MaterialTokens.WithAlpha(MaterialTokens.Primary, Mathf.Lerp(startBorder, targetBorderAlpha, t));
                        },
                        1f,
                        MaterialMotion.SliderHaloSeconds)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_haloSdf);
            }

            private void OnDisable()
            {
                _hovered = false;
                _dragging = false;
                if (_thumbRt != null)
                {
                    _thumbRt.DOKill();
                    _thumbRt.localScale = Vector3.one;
                }
                if (_haloSdf != null)
                {
                    _haloSdf.DOKill();
                    _haloSdf.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0f);
                    _haloSdf.BorderColor = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0f);
                }
            }
        }

        private sealed class ScrollTweenTracker :
            MonoBehaviour,
            IBeginDragHandler,
            IPointerDownHandler,
            IScrollHandler
        {
            private Tweener? _activeTween;

            public bool HasActiveTarget { get; private set; }
            public float TargetNormalized { get; private set; }

            public void TweenToVertical(ScrollRect scroll, float targetNormalized, bool instant)
            {
                targetNormalized = Mathf.Clamp01(targetNormalized);
                if (instant || MaterialMotion.ReducedMotion || !scroll.gameObject.activeInHierarchy)
                {
                    KillActiveTween();
                    scroll.velocity = Vector2.zero;
                    scroll.verticalNormalizedPosition = targetNormalized;
                    return;
                }

                if (Mathf.Abs(scroll.verticalNormalizedPosition - targetNormalized) < 0.0005f && !HasActiveTarget)
                {
                    scroll.verticalNormalizedPosition = targetNormalized;
                    return;
                }

                _activeTween?.Kill();
                scroll.velocity = Vector2.zero;
                HasActiveTarget = true;
                TargetNormalized = targetNormalized;

                _activeTween = DOTween.To(
                        () => scroll.verticalNormalizedPosition,
                        v => scroll.verticalNormalizedPosition = v,
                        targetNormalized,
                        MaterialMotion.ScrollTrackSeconds)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(scroll.gameObject)
                    .SetTarget(this)
                    .OnComplete(() =>
                    {
                        HasActiveTarget = false;
                        _activeTween = null;
                    })
                    .OnKill(() =>
                    {
                        HasActiveTarget = false;
                        _activeTween = null;
                    });
            }

            public void KillActiveTween()
            {
                if (_activeTween != null)
                {
                    _activeTween.Kill();
                    _activeTween = null;
                }
                HasActiveTarget = false;
            }

            public void OnBeginDrag(PointerEventData eventData) => KillActiveTween();
            public void OnPointerDown(PointerEventData eventData) => KillActiveTween();
            public void OnScroll(PointerEventData eventData) => KillActiveTween();

            private void OnDisable() => KillActiveTween();
        }

        private sealed class ScrollWheelHoverGuard : MonoBehaviour, IScrollHandler
        {
            public void OnScroll(PointerEventData eventData)
            {
                if (Mathf.Abs(eventData.scrollDelta.y) >= 0.01f)
                {
                    HoverGuard.ResetForNewMenu();
                }
            }
        }

        private sealed class HoverGuard : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler
        {
            private static bool _requirePointerMove;
            private static bool _hasBaselinePos;
            private static Vector2 _baselinePos;

            public Action? Hovered;

            public static void ResetForNewMenu()
            {
                _requirePointerMove = true;
                _hasBaselinePos = false;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (_requirePointerMove)
                {
                    if (!_hasBaselinePos)
                    {
                        _baselinePos = eventData.position;
                        _hasBaselinePos = true;
                        return;
                    }

                    if ((eventData.position - _baselinePos).sqrMagnitude < 4f)
                    {
                        return;
                    }

                    _requirePointerMove = false;
                }

                Hovered?.Invoke();
            }

            public void OnPointerMove(PointerEventData eventData)
            {
                if (!_requirePointerMove)
                {
                    return;
                }

                if (!_hasBaselinePos)
                {
                    _baselinePos = eventData.position;
                    _hasBaselinePos = true;
                    return;
                }

                if ((eventData.position - _baselinePos).sqrMagnitude >= 4f)
                {
                    _requirePointerMove = false;
                    Hovered?.Invoke();
                }
            }
        }
    }
}
