#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using YARG.Menu.Persistent;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Single source of truth for the YARG "10-Foot Guitar Material" Design System (DESIGN.md v6).
    /// Tonal dark-navy elevation ramp, semantic 5-fret &amp; progression accents, >= 13px typography floor,
    /// font resolution, glyph checks, and cached procedural gradient/glow sprites.
    /// </summary>
    public static class MaterialTokens
    {
        public const float DESIGN_WIDTH = 1440f;
        public const float DESIGN_HEIGHT = 810f;
        public const int OVERLAY_SORTING_ORDER = 106;

        // Material 3 Tonal Elevation Surfaces (Kill Box Soup)
        public static readonly Color BgCanvas = Hex("#090E1A");
        public static readonly Color BgTonal = Hex("#11192B");
        public static readonly Color BgTonalSoft = Hex("#11192B", 0.68f);
        public static readonly Color BgElevated = Hex("#1B2740");
        public static readonly Color BgWell = Hex("#090E1A", 0.76f);
        public static readonly Color BgFooter = Hex("#05080F", 0.94f);
        public static readonly Color BgChipIdle = new(1f, 1f, 1f, 0.055f);

        // Subtle dividers & borders (used sparingly, never heavy box soup)
        public static readonly Color Divider = new(1f, 1f, 1f, 0.06f);
        public static readonly Color Hairline = new(1f, 1f, 1f, 0.10f);
        public static readonly Color HairlineStrong = new(1f, 1f, 1f, 0.18f);

        // Semantic Accents & Locked 5-Fret Colors
        public static readonly Color Cyan = Hex("#00D3FF");
        public static readonly Color CyanDeep = Hex("#0284C7");
        public static readonly Color CyanDarkText = Hex("#04131E");
        public static readonly Color Gold = Hex("#FACC15");
        public static readonly Color GoldSoft = Hex("#FDE047");
        public static readonly Color Emerald = Hex("#22C55E");
        public static readonly Color EmeraldBright = Hex("#4ADE80");
        public static readonly Color EmeraldMint = Hex("#34D399");
        public static readonly Color Amber = Hex("#F97316");
        public static readonly Color AmberSoft = Hex("#FDBA74");
        public static readonly Color Crimson = Hex("#EF4444");
        public static readonly Color CrimsonSoft = Hex("#FCA5A5");
        public static readonly Color Blue = Hex("#3B82F6");
        public static readonly Color Sky = Hex("#38BDF8");
        public static readonly Color SkySoft = Hex("#60A5FA");
        public static readonly Color Purple = Hex("#A855F7");
        public static readonly Color Pink = Hex("#EC4899");

        // Text Ramp (high-contrast 10-foot readability)
        public static readonly Color TextPrimary = Hex("#F8FAFC");
        public static readonly Color TextBright = Color.white;
        public static readonly Color TextSecondary = Hex("#A6B5C9");
        public static readonly Color TextLight = Hex("#E2E8F0");
        public static readonly Color TextMuted = Hex("#64748B");

        // 10-Foot Typography Floor (>= 13px)
        public const float TypeHero = 46f;
        public const float TypeDisplay = 40f;
        public const float TypePageTitle = 36f;
        public const float TypeSectionTitle = 28f;
        public const float TypeRowTitle = 24f;
        public const float TypeBodyLarge = 17f;
        public const float TypeBody = 15f;
        public const float TypeSub = 14f;
        public const float TypeMeta = 13.5f;
        public const float TypeFloor = 13f;

        // Radii
        public const int RadiusStage = 22;
        public const int RadiusCard = 16;
        public const int RadiusRow = 14;
        public const int RadiusChip = 10;
        public const int RadiusPill = 18;

        private static TMP_FontAsset? _cachedFont;
        private static Sprite? _radialGlowSprite;
        private static Sprite? _checkmarkSprite;
        private static readonly Dictionary<string, Sprite> _gradientSprites = new();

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

        public static Sprite GetRadialGlowSprite()
        {
            if (_radialGlowSprite != null)
            {
                return _radialGlowSprite;
            }

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Material10Ft_RadialGlow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Clamp01(1f - dist);
                    float smooth = falloff * falloff * (3f - 2f * falloff);
                    byte a = (byte) Mathf.RoundToInt(smooth * smooth * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            _radialGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _radialGlowSprite;
        }

        /// <summary>
        /// Crisp procedural 32x32 anti-aliased checkmark sprite independent of font glyph tables.
        /// </summary>
        public static Sprite GetCheckmarkSprite()
        {
            if (_checkmarkSprite != null)
            {
                return _checkmarkSprite;
            }

            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Material10Ft_Checkmark",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            var pixels = new Color32[size * size];
            // Two line segments in [0..31] space (y=0 bottom, y=31 top): (6,16)->(13,9) and (13,9)->(26,23)
            Vector2 p0 = new(6.5f, 15.5f);
            Vector2 p1 = new(13.0f, 9.0f);
            Vector2 p2 = new(25.5f, 22.5f);
            const float radius = 2.0f;
            const float aa = 1.25f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(DistToSegment(p, p0, p1), DistToSegment(p, p1, p2));
                    float alpha = Mathf.Clamp01((radius + aa * 0.5f - d) / aa);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte) Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            _checkmarkSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _checkmarkSprite;
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-5f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }

        public static Sprite GetHorizontalGradientSprite(Color left, Color right, int radius = 0)
        {
            string key = $"{ColorUtility.ToHtmlStringRGBA(left)}_{ColorUtility.ToHtmlStringRGBA(right)}_{radius}";
            if (_gradientSprites.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            const int width = 64;
            const int height = 16;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = $"Material10Ft_Grad_{key}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float t = x / (float) (width - 1);
                Color c = Color.Lerp(left, right, t);
                Color32 c32 = c;
                for (int y = 0; y < height; y++)
                {
                    pixels[y * width + x] = c32;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
            _gradientSprites[key] = sprite;
            return sprite;
        }

        public static string CheckGlyph()
        {
            var font = GetUiFont();
            return font != null && font.HasCharacter('\u2713', true) ? "\u2713" : "OK";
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

        public static string MidDot()
        {
            var font = GetUiFont();
            return font != null && font.HasCharacter('\u00B7', true) ? "\u00B7" : "|";
        }

        public static string EmDash()
        {
            var font = GetUiFont();
            return font != null && font.HasCharacter('\u2014', true) ? "\u2014" : "-";
        }

        public static string BuildMonogram(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "BD";
            }

            var rawParts = name!.Trim().Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            var words = new List<string>(rawParts.Length);
            foreach (var part in rawParts)
            {
                foreach (char ch in part)
                {
                    if (char.IsLetterOrDigit(ch))
                    {
                        words.Add(part);
                        break;
                    }
                }
            }

            if (words.Count >= 2)
            {
                int first = string.Equals(words[0], "The", StringComparison.OrdinalIgnoreCase) && words.Count >= 3 ? 1 : 0;
                char c1 = FirstAlphaNum(words[first]);
                char c2 = FirstAlphaNum(words[first + 1]);
                return $"{c1}{c2}";
            }

            if (words.Count == 1)
            {
                string word = words[0].ToUpperInvariant();
                return word.Length >= 2 ? word[..2] : word;
            }

            return "BD";
        }

        private static char FirstAlphaNum(string s)
        {
            foreach (char ch in s)
            {
                if (char.IsLetterOrDigit(ch)) return char.ToUpperInvariant(ch);
            }
            return 'B';
        }

        public static string FormatShortNumber(long value)
        {
            if (value >= 1000000) return $"{value / 1000000.0:0.#}M";
            if (value >= 1000) return $"{value / 1000.0:0.#}K";
            return value.ToString("N0");
        }

        public static (string Tag, Color Bg, Color Text) GetCampaignStyle(string? campaignId, string? sourceHint = null, bool isWager = false)
        {
            if (!string.IsNullOrWhiteSpace(sourceHint))
            {
                string hint = sourceHint!.ToLowerInvariant();
                if (hint.Contains("rb1")) return ("RB1", WithAlpha(Blue, 0.20f), Hex("#93C5FD"));
                if (hint.Contains("rb2")) return ("RB2", WithAlpha(Sky, 0.20f), Hex("#7DD3FC"));
                if (hint.Contains("rb3")) return ("RB3", WithAlpha(Purple, 0.20f), Hex("#D8B4FE"));
                if (hint.Contains("gh80")) return ("GH80s", WithAlpha(Pink, 0.20f), Hex("#F9A8D4"));
                if (hint.Contains("gh2")) return ("GH2", WithAlpha(Amber, 0.20f), AmberSoft);
                if (hint.Contains("gh3") || hint.Contains("gh")) return ("GH3", WithAlpha(Amber, 0.20f), AmberSoft);
            }

            if (isWager ||
                string.Equals(campaignId, "wager_circuit", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(campaignId, "promoter_wagers", StringComparison.OrdinalIgnoreCase))
            {
                return ("WAGER", WithAlpha(Crimson, 0.18f), CrimsonSoft);
            }

            string key = (campaignId ?? string.Empty).ToLowerInvariant();
            if (key.Contains("rb1")) return ("RB1", WithAlpha(Blue, 0.20f), Hex("#93C5FD"));
            if (key.Contains("rb2")) return ("RB2", WithAlpha(Sky, 0.20f), Hex("#7DD3FC"));
            if (key.Contains("rb3")) return ("RB3", WithAlpha(Purple, 0.20f), Hex("#D8B4FE"));
            if (key.Contains("gh80")) return ("GH80s", WithAlpha(Pink, 0.20f), Hex("#F9A8D4"));
            if (key.Contains("gh2")) return ("GH2", WithAlpha(Amber, 0.20f), AmberSoft);
            if (key.Contains("gh3") || key.Contains("gh")) return ("GH3", WithAlpha(Amber, 0.20f), AmberSoft);

            return ("TOUR", WithAlpha(Cyan, 0.16f), Cyan);
        }
    }
}
