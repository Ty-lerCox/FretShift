#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YARG.Helpers.UI;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Strict, safe uGUI primitives backing all Material10Ft components.
    /// Guarantees non-expanding layout defaults, safe Barlow TMP heights, non-layout overlays,
    /// and movement-gated pointer hover so stationary cursors never steal keyboard/guitar focus.
    /// </summary>
    public static class MaterialLayout
    {
        public static void ConfigureOverlayCanvas(GameObject host, int sortingOrder = MaterialTokens.OVERLAY_SORTING_ORDER)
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
                AdditionalCanvasShaderChannels.Normal |
                AdditionalCanvasShaderChannels.Tangent;

            if (!host.TryGetComponent<CanvasScaler>(out var scaler))
            {
                scaler = host.AddComponent<CanvasScaler>();
            }

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(MaterialTokens.DESIGN_WIDTH, MaterialTokens.DESIGN_HEIGHT);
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
                le.preferredHeight = height.Value;
                le.minHeight = minH ?? height.Value;
            }
            else if (minH.HasValue)
            {
                le.minHeight = minH.Value;
            }

            le.flexibleWidth = flexW;
            le.flexibleHeight = flexH;
            return le;
        }

        public static RectTransform CreatePanel(
            Transform parent,
            string name,
            Color fillColor,
            int radius = MaterialTokens.RadiusCard,
            Color? borderColor = null,
            int borderThickness = 1,
            bool raycastTarget = false)
        {
            var rt = CreateChild(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            if (radius > 0)
            {
                img.sprite = SpriteHelper.GetRoundedRect(radius, 0);
                img.type = Image.Type.Sliced;
            }
            img.color = fillColor;
            img.raycastTarget = raycastTarget;

            if (borderColor.HasValue && borderThickness > 0)
            {
                AddBorderOverlay(rt, radius, borderThickness, borderColor.Value, "Border");
            }

            return rt;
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

            var img = borderRt.gameObject.AddComponent<Image>();
            img.sprite = SpriteHelper.GetRoundedRect(Mathf.Max(2, radius), Mathf.Max(1, thickness));
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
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

            var img = barRt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static GameObject AddFocusHalo(Transform parent, int radius = MaterialTokens.RadiusCard, Color? ringColor = null)
        {
            Color col = ringColor ?? MaterialTokens.Cyan;
            var container = CreateChild(parent, "FocusHalo");
            Stretch(container, -1f, -1f, -1f, -1f);
            SetLayout(container, ignoreLayout: true);

            AddBorderOverlay(container, radius + 3, 5, MaterialTokens.WithAlpha(col, 0.20f), "OuterGlow", expand: 2.5f);
            AddBorderOverlay(container, radius, 2, MaterialTokens.WithAlpha(col, 0.65f), "InnerRing", expand: 0f);

            container.gameObject.SetActive(false);
            return container.gameObject;
        }

        /// <summary>
        /// Creates a Barlow SDF label with safe single-line or wrapped overflow rules.
        /// Set <paramref name="allowOverflow"/> true on display titles &amp; pills so Barlow line-height never clips to blank.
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
            var rt = CreateChild(parent, "Label");
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();

            var font = MaterialTokens.GetUiFont();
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
        /// Computes a guaranteed-safe vertical height for a single-line Barlow label so TMP never clips.
        /// </summary>
        public static float SafeLineHeight(float fontSize) => Mathf.Ceil(fontSize * 1.32f);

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

        public static RectTransform CreateStatusDot(Transform parent, Color color, float size = 8f)
        {
            var dot = CreatePanel(parent, "Dot", color, radius: Mathf.Max(2, Mathf.RoundToInt(size * 0.5f)));
            SetLayout(dot, width: size, height: size, flexW: 0f, flexH: 0f);
            return dot;
        }

        public static RectTransform CreateFretDot(Transform parent, Color color, float width = 24f, float height = 14f)
        {
            var dot = CreatePanel(
                parent,
                "FretDot",
                color,
                radius: Mathf.Max(4, Mathf.RoundToInt(height * 0.5f)),
                borderColor: MaterialTokens.BgCanvas,
                borderThickness: 2);
            SetLayout(dot, width: width, height: height, flexW: 0f, flexH: 0f);
            return dot;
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

            AddVLayout(content, spacing: spacing, padding: padding ?? new RectOffset(4, 4, 4, 6), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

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

            return scroll;
        }

        public static void StepScrollRect(ScrollRect? scroll, int direction, float pixelsPerStep = 104f)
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
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition - deltaNorm);
        }

        public static void ScrollIntoView(ScrollRect? scroll, RectTransform? item, float margin = 12f)
        {
            if (scroll == null || item == null || scroll.viewport == null || scroll.content == null)
            {
                return;
            }

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);

            float contentHeight = scroll.content.rect.height;
            float viewportHeight = scroll.viewport.rect.height;
            if (contentHeight <= viewportHeight + 1f)
            {
                scroll.verticalNormalizedPosition = 1f;
                return;
            }

            Vector3 itemWorldTop = item.TransformPoint(new Vector3(0f, item.rect.yMax, 0f));
            Vector3 itemWorldBottom = item.TransformPoint(new Vector3(0f, item.rect.yMin, 0f));
            float topInContent = -scroll.content.InverseTransformPoint(itemWorldTop).y;
            float bottomInContent = -scroll.content.InverseTransformPoint(itemWorldBottom).y;

            float scrollable = contentHeight - viewportHeight;
            float currentOffset = (1f - scroll.verticalNormalizedPosition) * scrollable;

            float targetOffset = currentOffset;
            if (topInContent - margin < currentOffset)
            {
                targetOffset = Mathf.Max(0f, topInContent - margin);
            }
            else if (bottomInContent + margin > currentOffset + viewportHeight)
            {
                targetOffset = Mathf.Min(scrollable, bottomInContent + margin - viewportHeight);
            }

            scroll.verticalNormalizedPosition = Mathf.Clamp01(1f - targetOffset / scrollable);
        }

        public static Button MakeInteractive(RectTransform target, Action onClick, Action? onHover = null)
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
