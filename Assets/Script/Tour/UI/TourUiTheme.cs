#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YARG.Helpers.UI;
using YARG.Menu.Persistent;

namespace YARG.Tour.UI
{
    /// <summary>
    /// Shared Stitch dark-navy/obsidian Material-You visual tokens, Barlow font lookup,
    /// rounded 9-slice uGUI builders, and persistent 5-fret footer dock for the Tour Mode UI flow.
    /// </summary>
    internal static class TourUiTheme
    {
        public const float DESIGN_WIDTH = 1440f;
        public const float DESIGN_HEIGHT = 810f;
        public const int OVERLAY_SORTING_ORDER = 106;

        // Elevation surfaces
        public static readonly Color BgVoid = Hex("#070B14");
        public static readonly Color BgBase = Hex("#0B101B");
        public static readonly Color BgPane = Hex("#101726", 0.94f);
        public static readonly Color BgSurface = Hex("#161E2E", 0.94f);
        public static readonly Color BgSurfaceDark = Hex("#0B101B", 0.76f);
        public static readonly Color BgElevated = Hex("#1D273B", 0.96f);
        public static readonly Color BgTopBar = Hex("#070B14", 0.86f);
        public static readonly Color BgFooter = Hex("#05080F", 0.96f);

        // Structural borders
        public static readonly Color BorderSubtle = new(1f, 1f, 1f, 0.08f);
        public static readonly Color BorderStrong = new(1f, 1f, 1f, 0.16f);

        // Semantic accents
        public static readonly Color Cyan = Hex("#00D3FF");
        public static readonly Color CyanDarkText = Hex("#05131E");
        public static readonly Color Gold = Hex("#FACC15");
        public static readonly Color Emerald = Hex("#22C55E");
        public static readonly Color Crimson = Hex("#EF4444");
        public static readonly Color Amber = Hex("#F97316");
        public static readonly Color Blue = Hex("#3B82F6");
        public static readonly Color Sky = Hex("#38BDF8");
        public static readonly Color Purple = Hex("#A855F7");
        public static readonly Color Pink = Hex("#EC4899");

        // Text ramp
        public static readonly Color TextPrimary = Hex("#F8FAFC");
        public static readonly Color TextLight = Hex("#E2E8F0");
        public static readonly Color TextSecondary = Hex("#94A3B8");
        public static readonly Color TextMuted = Hex("#64748B");

        private static TMP_FontAsset? _cachedFont;

        public static Color Hex(string hex, float alpha = 1f)
        {
            if (!string.IsNullOrWhiteSpace(hex))
            {
                string clean = hex.Trim();
                if (!clean.StartsWith("#", StringComparison.Ordinal))
                {
                    clean = "#" + clean;
                }

                if (ColorUtility.TryParseHtmlString(clean, out var parsed))
                {
                    parsed.a = alpha;
                    return parsed;
                }
            }

            return new Color(1f, 1f, 1f, alpha);
        }

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static TMP_FontAsset? GetUiFont()
        {
            if (_cachedFont != null)
            {
                return _cachedFont;
            }

            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font != null && string.Equals(font.name, "Barlow", StringComparison.Ordinal))
                {
                    _cachedFont = font;
                    return _cachedFont;
                }
            }

            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font != null && font.name.StartsWith("Barlow", StringComparison.OrdinalIgnoreCase))
                {
                    _cachedFont = font;
                    return _cachedFont;
                }
            }

            if (HelpBar.Instance != null)
            {
                var helpTmp = HelpBar.Instance.GetComponentInChildren<TextMeshProUGUI>(true);
                if (helpTmp != null && helpTmp.font != null)
                {
                    _cachedFont = helpTmp.font;
                    return _cachedFont;
                }
            }

            _cachedFont = TMP_Settings.defaultFontAsset;
            return _cachedFont;
        }

        public static string StarGlyph()
        {
            var font = GetUiFont();
            return font != null && font.HasCharacter('\u2605', true) ? "\u2605" : "*";
        }

        public static string ArrowRight()
        {
            var font = GetUiFont();
            return font != null && font.HasCharacter('\u2192', true) ? "\u2192" : "->";
        }

        public static string ArrowLeft()
        {
            var font = GetUiFont();
            return font != null && font.HasCharacter('\u2190', true) ? "\u2190" : "<-";
        }

        public static string BulletDot()
        {
            var font = GetUiFont();
            return font != null && font.HasCharacter('\u25CF', true) ? "\u25CF" : "*";
        }

        public static string MidDot()
        {
            var font = GetUiFont();
            return font != null && font.HasCharacter('\u00B7', true) ? "\u00B7" : "|";
        }

        public static void ConfigureOverlayCanvas(GameObject host)
        {
            if (!host.TryGetComponent<Canvas>(out var canvas))
            {
                canvas = host.AddComponent<Canvas>();
            }

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = OVERLAY_SORTING_ORDER;
            canvas.additionalShaderChannels =
                AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.Normal |
                AdditionalCanvasShaderChannels.Tangent;

            if (!host.TryGetComponent<CanvasScaler>(out var scaler))
            {
                scaler = host.AddComponent<CanvasScaler>();
            }

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DESIGN_WIDTH, DESIGN_HEIGHT);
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
            go.layer = 5; // UI layer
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

        public static RectTransform CreateScreenFrame(Transform canvasTransform, string name)
        {
            var frame = CreateChild(canvasTransform, name);
            Stretch(frame);

            var bg = frame.gameObject.AddComponent<Image>();
            bg.color = BgBase;
            bg.raycastTarget = true;

            // Subtle ambient top-left cyan glow & bottom-right gold/emerald accent panels
            var topGlow = CreateChild(frame, "AmbientCyanGlow");
            topGlow.anchorMin = new Vector2(0f, 0.45f);
            topGlow.anchorMax = new Vector2(0.65f, 1f);
            topGlow.offsetMin = Vector2.zero;
            topGlow.offsetMax = Vector2.zero;
            var topGlowImg = topGlow.gameObject.AddComponent<Image>();
            topGlowImg.sprite = SpriteHelper.GetRoundedRect(24, 0);
            topGlowImg.type = Image.Type.Sliced;
            topGlowImg.color = WithAlpha(Cyan, 0.045f);
            topGlowImg.raycastTarget = false;

            var bottomGlow = CreateChild(frame, "AmbientAccentGlow");
            bottomGlow.anchorMin = new Vector2(0.48f, 0f);
            bottomGlow.anchorMax = new Vector2(1f, 0.52f);
            bottomGlow.offsetMin = Vector2.zero;
            bottomGlow.offsetMax = Vector2.zero;
            var bottomGlowImg = bottomGlow.gameObject.AddComponent<Image>();
            bottomGlowImg.sprite = SpriteHelper.GetRoundedRect(24, 0);
            bottomGlowImg.type = Image.Type.Sliced;
            bottomGlowImg.color = WithAlpha(Gold, 0.025f);
            bottomGlowImg.raycastTarget = false;

            var vlg = frame.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.spacing = 0f;

            return frame;
        }

        public static RectTransform CreatePanel(
            Transform parent,
            string name,
            Color fillColor,
            int radius = 12,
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

            var le = borderRt.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            var img = borderRt.gameObject.AddComponent<Image>();
            img.sprite = SpriteHelper.GetRoundedRect(Mathf.Max(2, radius), Mathf.Max(1, thickness));
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static GameObject AddFocusRing(Transform parent, int radius = 12)
        {
            var container = CreateChild(parent, "FocusRing");
            Stretch(container, -2f, -2f, -2f, -2f);
            var le = container.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            // Outer soft glow
            AddBorderOverlay(container, radius + 2, 4, WithAlpha(Cyan, 0.22f), "OuterGlow", expand: 2f);
            // Crisp 2px cyan focus border
            AddBorderOverlay(container, radius, 2, Cyan, "InnerRing", expand: 0f);

            container.gameObject.SetActive(false);
            return container.gameObject;
        }

        public static TextMeshProUGUI CreateText(
            Transform parent,
            string text,
            float fontSize,
            Color color,
            FontWeight weight = FontWeight.Regular,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft,
            bool wrap = false,
            bool uppercase = false)
        {
            var rt = CreateChild(parent, "Label");
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();

            var font = GetUiFont();
            if (font != null)
            {
                tmp.font = font;
                if (font.material != null)
                {
                    tmp.fontSharedMaterial = font.material;
                }
            }

            // Set fontSize immediately on creation so MenuFontScaler captures the exact baseline size
            tmp.enableAutoSizing = false;
            tmp.fontSize = fontSize;
            tmp.fontWeight = weight;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.richText = true;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            tmp.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            if (uppercase)
            {
                tmp.fontStyle = FontStyles.UpperCase;
            }

            tmp.text = text;
            return tmp;
        }

        public static RectTransform CreatePill(
            Transform parent,
            string text,
            Color bgColor,
            Color textColor,
            Color? borderColor = null,
            float fontSize = 10.5f,
            int padX = 8,
            int padY = 3,
            int radius = 10,
            FontWeight weight = FontWeight.Bold)
        {
            var pill = CreatePanel(parent, "Pill", bgColor, radius: radius, borderColor: borderColor, borderThickness: 1);
            var hlg = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(padX, padX, padY, padY);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var lbl = CreateText(pill, text, fontSize, textColor, weight, TextAlignmentOptions.Center);
            lbl.characterSpacing = 2.5f;
            return pill;
        }

        public static RectTransform CreateProgressBar(
            Transform parent,
            float ratio,
            Color fillColor,
            float height = 7f,
            Color? trackColor = null)
        {
            float clamped = Mathf.Clamp01(ratio);
            var track = CreatePanel(
                parent,
                "ProgressBar",
                trackColor ?? new Color(1f, 1f, 1f, 0.09f),
                radius: Mathf.Max(3, Mathf.RoundToInt(height * 0.5f)));

            var le = track.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            le.flexibleWidth = 1f;

            if (clamped > 0.004f)
            {
                var fill = CreatePanel(
                    track,
                    "Fill",
                    fillColor,
                    radius: Mathf.Max(3, Mathf.RoundToInt(height * 0.5f)));
                fill.anchorMin = new Vector2(0f, 0f);
                fill.anchorMax = new Vector2(Mathf.Max(0.025f, clamped), 1f);
                fill.offsetMin = Vector2.zero;
                fill.offsetMax = Vector2.zero;
            }

            return track;
        }

        public static Button MakeInteractive(
            RectTransform target,
            Action onClick,
            Action? onHover = null)
        {
            if (!target.TryGetComponent<Image>(out var img))
            {
                img = target.gameObject.AddComponent<Image>();
                img.color = Color.clear;
            }
            img.raycastTarget = true;

            if (!target.TryGetComponent<Button>(out var btn))
            {
                btn = target.gameObject.AddComponent<Button>();
            }
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => onClick());

            if (onHover != null)
            {
                var relay = target.gameObject.AddComponent<HoverRelay>();
                relay.Hovered = onHover;
            }

            return btn;
        }

        public static RectTransform CreateActionButton(
            Transform parent,
            string label,
            Color bgColor,
            Color textColor,
            Color? borderColor,
            float height,
            float fontSize,
            Action onClick,
            int padX = 16,
            int radius = 9,
            bool uppercase = false,
            FontWeight weight = FontWeight.Bold)
        {
            var btnRt = CreatePanel(parent, $"Btn_{label}", bgColor, radius: radius, borderColor: borderColor, borderThickness: 1, raycastTarget: true);
            var le = btnRt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var hlg = btnRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(padX, padX, 0, 0);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var txt = CreateText(btnRt, label, fontSize, textColor, weight, TextAlignmentOptions.Center, uppercase: uppercase);
            if (uppercase)
            {
                txt.characterSpacing = 3.5f;
            }

            MakeInteractive(btnRt, onClick);
            return btnRt;
        }

        public static ScrollRect CreateVerticalScrollView(
            Transform parent,
            string name,
            float spacing = 8f,
            RectOffset? padding = null)
        {
            var scrollRt = CreateChild(parent, name);
            var scrollLe = scrollRt.gameObject.AddComponent<LayoutElement>();
            scrollLe.flexibleWidth = 1f;
            scrollLe.flexibleHeight = 1f;
            scrollLe.minHeight = 0f;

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

            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = padding ?? new RectOffset(2, 2, 2, 4);
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = content.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            return scroll;
        }

        public static void ScrollIntoView(ScrollRect? scroll, RectTransform? item)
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

            // Convert item bounds into content local space (pivot at top: y <= 0)
            Vector3 itemWorldTop = item.TransformPoint(new Vector3(0f, item.rect.yMax, 0f));
            Vector3 itemWorldBottom = item.TransformPoint(new Vector3(0f, item.rect.yMin, 0f));
            float topInContent = -scroll.content.InverseTransformPoint(itemWorldTop).y;
            float bottomInContent = -scroll.content.InverseTransformPoint(itemWorldBottom).y;

            float scrollable = contentHeight - viewportHeight;
            float currentOffset = (1f - scroll.verticalNormalizedPosition) * scrollable;
            const float margin = 10f;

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

        public readonly struct FretHint
        {
            public readonly Color Color;
            public readonly string Label;
            public readonly Action? OnClick;

            public FretHint(Color color, string label, Action? onClick = null)
            {
                Color = color;
                Label = label;
                OnClick = onClick;
            }
        }

        public static RectTransform CreateFooterDock(
            Transform parent,
            FretHint[] hints,
            string rightCaption,
            float height = 46f)
        {
            var footer = CreatePanel(parent, "FooterDock", BgFooter, radius: 0, raycastTarget: true);
            var le = footer.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            // Top 1px divider
            var topLine = CreateChild(footer, "TopDivider");
            topLine.anchorMin = new Vector2(0f, 1f);
            topLine.anchorMax = new Vector2(1f, 1f);
            topLine.offsetMin = new Vector2(0f, -1f);
            topLine.offsetMax = Vector2.zero;
            var lineLe = topLine.gameObject.AddComponent<LayoutElement>();
            lineLe.ignoreLayout = true;
            var lineImg = topLine.gameObject.AddComponent<Image>();
            lineImg.color = BorderSubtle;
            lineImg.raycastTarget = false;

            var hlg = footer.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(28, 28, 0, 0);
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var hintsRow = CreateChild(footer, "FretHints");
            var hintsLayout = hintsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hintsLayout.spacing = 18f;
            hintsLayout.childAlignment = TextAnchor.MiddleLeft;
            hintsLayout.childControlWidth = true;
            hintsLayout.childControlHeight = true;
            hintsLayout.childForceExpandWidth = false;
            hintsLayout.childForceExpandHeight = false;

            foreach (var hint in hints)
            {
                var item = CreatePanel(hintsRow, $"Hint_{hint.Label}", Color.clear, radius: 6, raycastTarget: hint.OnClick != null);
                var itemLayout = item.gameObject.AddComponent<HorizontalLayoutGroup>();
                itemLayout.padding = new RectOffset(4, 6, 4, 4);
                itemLayout.spacing = 7f;
                itemLayout.childAlignment = TextAnchor.MiddleLeft;
                itemLayout.childControlWidth = true;
                itemLayout.childControlHeight = true;
                itemLayout.childForceExpandWidth = false;
                itemLayout.childForceExpandHeight = false;

                var dot = CreatePanel(item, "FretDot", hint.Color, radius: 7, borderColor: BgBase, borderThickness: 1);
                var dotLe = dot.gameObject.AddComponent<LayoutElement>();
                dotLe.preferredWidth = 22f;
                dotLe.preferredHeight = 13f;

                var lbl = CreateText(item, hint.Label, 13.5f, Hex("#CBD5E1"), FontWeight.Bold, TextAlignmentOptions.MidlineLeft, uppercase: true);
                lbl.characterSpacing = 3f;

                if (hint.OnClick != null)
                {
                    var captured = hint.OnClick;
                    MakeInteractive(item, captured);
                }
            }

            var spacer = CreateChild(footer, "Spacer");
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var rightTxt = CreateText(footer, rightCaption, 10.5f, TextMuted, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, uppercase: true);
            rightTxt.characterSpacing = 2.5f;

            return footer;
        }

        public static string BuildMonogram(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "BD";
            }

            var parts = name!.Trim().Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2)
            {
                // Skip leading "The" if there are more words
                int first = string.Equals(parts[0], "The", StringComparison.OrdinalIgnoreCase) && parts.Length >= 3 ? 1 : 0;
                char c1 = char.ToUpperInvariant(parts[first][0]);
                char c2 = char.ToUpperInvariant(parts[first + 1][0]);
                return $"{c1}{c2}";
            }

            string word = parts[0].ToUpperInvariant();
            return word.Length >= 2 ? word[..2] : word;
        }

        public static (string Tag, Color Bg, Color Text, Color Border) GetCampaignTagStyle(string? campaignId, string? sourceHint = null, bool isWager = false)
        {
            if (isWager || string.Equals(campaignId, "promoter_wagers", StringComparison.OrdinalIgnoreCase))
            {
                return ("WAGER", WithAlpha(Crimson, 0.22f), Hex("#FCA5A5"), WithAlpha(Crimson, 0.45f));
            }

            string key = (!string.IsNullOrWhiteSpace(sourceHint) ? sourceHint! : campaignId ?? string.Empty).ToLowerInvariant();
            if (key.Contains("rb1"))
            {
                return ("RB1", WithAlpha(Blue, 0.22f), Hex("#93C5FD"), WithAlpha(Blue, 0.42f));
            }
            if (key.Contains("rb2"))
            {
                return ("RB2", WithAlpha(Sky, 0.22f), Hex("#7DD3FC"), WithAlpha(Sky, 0.42f));
            }
            if (key.Contains("rb3"))
            {
                return ("RB3", WithAlpha(Purple, 0.22f), Hex("#D8B4FE"), WithAlpha(Purple, 0.42f));
            }
            if (key.Contains("gh80"))
            {
                return ("GH80s", WithAlpha(Pink, 0.22f), Hex("#F9A8D4"), WithAlpha(Pink, 0.42f));
            }
            if (key.Contains("gh2"))
            {
                return ("GH2", WithAlpha(Amber, 0.22f), Hex("#FDBA74"), WithAlpha(Amber, 0.42f));
            }
            if (key.Contains("gh3") || key.Contains("gh"))
            {
                return ("GH3", WithAlpha(Amber, 0.22f), Hex("#FDBA74"), WithAlpha(Amber, 0.42f));
            }

            return ("TOUR", WithAlpha(Cyan, 0.16f), Cyan, WithAlpha(Cyan, 0.38f));
        }

        private sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler
        {
            public Action? Hovered;

            public void OnPointerEnter(PointerEventData eventData)
            {
                Hovered?.Invoke();
            }
        }
    }
}
