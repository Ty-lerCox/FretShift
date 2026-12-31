#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using YARG.Menu.Persistent;

namespace YARG.UI.Material10Ft
{
    public enum FretPromptKind
    {
        Green,
        Red,
        Yellow,
        Blue,
        Orange,
        Strum,
        Start,
        Select,
    }

    /// <summary>
    /// Single source of truth for the FretShift AAA UI v3 Design System:
    /// Google Material Design 3 Expressive (Warm Studio Dark, 1920x1080 base / 3840x2160 2x integer 4K).
    /// Synced 1:1 with <c>v3_tokens_and_assets.json</c> &amp; <c>DESIGN_V3_M3_EXPRESSIVE.md</c>.
    /// </summary>
    public static class MaterialTokens
    {
        // Native 1080p Reference Canvas (exact 2.0x integer scale on 3840x2160 4K TVs)
        public const float DESIGN_WIDTH = 1920f;
        public const float DESIGN_HEIGHT = 1080f;

        // Wave-2 transitional reference dimensions for screens not yet migrated to 1920x1080 layout metrics
        public const float LEGACY_DESIGN_WIDTH = 1440f;
        public const float LEGACY_DESIGN_HEIGHT = 810f;

        public const int OVERLAY_SORTING_ORDER = 106;

        // =========================================================================
        // A. M3 Warm Obsidian Tonal Surface Ramp (Zero 1px Wireframe Box Grids)
        // =========================================================================
        public static readonly Color SurfaceContainerLowest = Hex("#0F0E10");
        public static readonly Color Surface = Hex("#151417");
        public static readonly Color SurfaceDim = Hex("#151417");
        public static readonly Color SurfaceContainerLow = Hex("#1D1C20");
        public static readonly Color SurfaceContainer = Hex("#242328");
        public static readonly Color SurfaceContainerHigh = Hex("#2D2B32");
        public static readonly Color SurfaceContainerHighest = Hex("#38363E");

        public static readonly Color GlassModalLow = Hex("#1D1C20", 0.94f);
        public static readonly Color GlassFloatingCard = Hex("#1D1C20", 0.86f);
        public static readonly Color GlassChip = Hex("#1D1C20", 0.82f);
        public static readonly Color OutlineVariant = Hex("#F6F3EC", 0.08f);
        public static readonly Color EmptySeatDashedBorder = Hex("#F6F3EC", 0.14f);

        // =========================================================================
        // B. M3 Dynamic Seed Color (Studio Gold) & 10-Foot Inverted Focus Tokens
        // =========================================================================
        public static readonly Color Primary = Hex("#F5BC4E");
        public static readonly Color PrimaryGradientEnd = Hex("#D99226");
        public static readonly Color OnPrimary = Hex("#1F1400");
        public static readonly Color PrimaryContainer = Hex("#3F2E0D");
        public static readonly Color OnPrimaryContainer = Hex("#FFE2A8");
        public static readonly Color PrimarySubtleRing = Hex("#F5BC4E", 0.35f);

        public static readonly Color OnSurface = Hex("#F6F3EC");
        public static readonly Color OnSurfaceVariant = Hex("#B8B2A8");
        public static readonly Color OnSurfaceMuted = Hex("#8E887E");

        // Unmistakable 10-Foot Luminous Warm Alabaster Inverted Focus Pill
        public static readonly Color FocusSurface = Hex("#F6F3EC");
        public static readonly Color OnFocusSurface = Hex("#151417");
        public static readonly Color OnFocusSubtext = Hex("#4A453F");

        public static readonly Color StageSage = Hex("#7FD6A0");
        public static readonly Color TertiaryContainer = Hex("#7FD6A0", 0.16f);
        public static readonly Color ErrorWarmCrimson = Hex("#F26D63");

        // Dual Vocals & Harmony Singer Identity Tokens (RB4 3-Part Palette: H1 Lead = Cyan, H2 = Warm Orange, H3 = Golden Yellow)
        public static readonly Color Singer1Teal = Hex("#3FD8F5");
        public static readonly Color Singer1TealContainer = Hex("#103538");
        public static readonly Color OnSinger1TealContainer = Hex("#B8F6F8");
        public static readonly Color Singer2Gold = Primary; // #F5BC4E
        public static readonly Color Singer2GoldContainer = PrimaryContainer; // #3F2E0D
        public static readonly Color OnSinger2GoldContainer = OnPrimaryContainer; // #FFE2A8
        public static readonly Color Harmony2Orange = Hex("#F2852C");
        public static readonly Color Harmony3Gold = Hex("#F5C542");
        public static readonly Color Harmony3Sage = StageSage; // #7FD6A0

        // Preserved token aliases
        public static readonly Color Singer1Gold = Primary; // #F5BC4E
        public static readonly Color Singer1GoldContainer = PrimaryContainer;
        public static readonly Color OnSinger1GoldContainer = OnPrimaryContainer;
        public static readonly Color Singer2Teal = Singer1Teal;
        public static readonly Color Singer2TealContainer = Singer1TealContainer;
        public static readonly Color OnSinger2TealContainer = OnSinger1TealContainer;

        public static Color GetVocalistAccent(int vocalOrdinal) =>
            vocalOrdinal <= 0 ? Singer1Teal : Singer2Gold;

        public static Color GetVocalistContainer(int vocalOrdinal) =>
            vocalOrdinal <= 0 ? Singer1TealContainer : Singer2GoldContainer;

        public static Color GetOnVocalistContainer(int vocalOrdinal) =>
            vocalOrdinal <= 0 ? OnSinger1TealContainer : OnSinger2GoldContainer;

        public static string GetVocalistNeedleBadge(int vocalOrdinal) =>
            vocalOrdinal <= 0 ? "Teal Needle" : "Gold Needle";

        public static Color GetHarmonyPartAccent(int partIndex) => partIndex switch
        {
            0 => Singer1Teal,
            1 => Harmony2Orange,
            _ => Harmony3Gold,
        };

        // =========================================================================
        // C. Canonical 5-Fret Guitar Prompt Glyph Palette
        // =========================================================================
        public static readonly Color FretGreenFill = Hex("#4ADE80");
        public static readonly Color FretGreenInk = Hex("#072412");
        public static readonly Color FretRedFill = Hex("#F26D63");
        public static readonly Color FretRedInk = Hex("#2B0806");
        public static readonly Color FretYellowFill = Hex("#F5C542");
        public static readonly Color FretYellowInk = Hex("#241900");
        public static readonly Color FretBlueFill = Hex("#60A5FA");
        public static readonly Color FretBlueInk = Hex("#061B38");
        public static readonly Color FretOrangeFill = Hex("#FB923C");
        public static readonly Color FretOrangeInk = Hex("#2B1202");
        public static readonly Color FretPillFill = Hex("#2D2B32");
        public static readonly Color FretPillInk = Hex("#F6F3EC");

        // =========================================================================
        // D. Harmonized Semantic Aliases (Upgrades Wave-2 Screens to M3 Obsidian/Gold)
        // =========================================================================
        public static readonly Color BgCanvas = Surface;
        public static readonly Color BgTonal = SurfaceContainerLow;
        public static readonly Color BgTonalSoft = Hex("#1D1C20", 0.88f);
        public static readonly Color BgElevated = SurfaceContainerHigh;
        public static readonly Color BgWell = SurfaceContainer;
        public static readonly Color BgFooter = Hex("#151417", 0.92f);
        public static readonly Color BgChipIdle = SurfaceContainer;

        public static readonly Color Divider = OutlineVariant;
        public static readonly Color Hairline = OutlineVariant;
        public static readonly Color HairlineStrong = EmptySeatDashedBorder;

        public static readonly Color Cyan = Primary;
        public static readonly Color CyanDeep = PrimaryGradientEnd;
        public static readonly Color CyanDarkText = OnPrimary;
        public static readonly Color Gold = Primary;
        public static readonly Color GoldSoft = OnPrimaryContainer;
        public static readonly Color Emerald = FretGreenFill;
        public static readonly Color EmeraldBright = StageSage;
        public static readonly Color EmeraldMint = StageSage;
        public static readonly Color Amber = FretOrangeFill;
        public static readonly Color AmberSoft = Hex("#FDBA74");
        public static readonly Color Crimson = ErrorWarmCrimson;
        public static readonly Color CrimsonSoft = Hex("#FCA5A5");
        public static readonly Color Blue = FretBlueFill;
        public static readonly Color Sky = Hex("#7CB8F7");
        public static readonly Color SkySoft = Hex("#93C5FD");
        public static readonly Color Purple = Hex("#C4B5FD");
        public static readonly Color Pink = Hex("#F9A8D4");

        public static readonly Color TextPrimary = OnSurface;
        public static readonly Color TextBright = OnSurface;
        public static readonly Color TextSecondary = OnSurfaceVariant;
        public static readonly Color TextLight = OnSurface;
        public static readonly Color TextMuted = OnSurfaceMuted;

        // =========================================================================
        // E. M3 Expressive Type Scale (1920x1080 Base / 4K 2x Integer)
        // =========================================================================
        public const float TypeDisplayLarge = 56f;
        public const float TypeHeadlineLarge = 40f;
        public const float TypeHeadlineMedium = 32f;
        public const float TypeTitleLarge = 26f;
        public const float TypeTitleMedium = 20f;
        public const float TypeBodyLarge = 17f;
        public const float TypeLabelLarge = 15f;
        public const float TypeEyebrow = 13.5f;

        // Legacy compatibility constants
        public const float TypeHero = 46f;
        public const float TypeDisplay = 40f;
        public const float TypePageTitle = 36f;
        public const float TypeSectionTitle = 28f;
        public const float TypeRowTitle = 24f;
        public const float TypeBody = 16f;
        public const float TypeSub = 14.5f;
        public const float TypeMeta = 13.5f;
        public const float TypeFloor = 13.5f;

        // =========================================================================
        // F. M3 Expressive Radii (1080p Reference Pixels)
        // =========================================================================
        public const int RadiusPauseShell = 40;
        public const int RadiusInspector = 36;
        public const int RadiusHeroCard = 32;
        public const int RadiusFocusPill = 30;
        public const int RadiusCardLarge = 26;
        public const int RadiusSubCard = 20;
        public const int RadiusAlbumLarge = 26;
        public const int RadiusAlbumThumb = 16;
        public const int RadiusConnectedInner = 8;
        public const int RadiusFullPill = 9999;

        // Legacy compatibility radii upgraded to M3 Expressive curves
        public const int RadiusStage = 32;
        public const int RadiusCard = 24;
        public const int RadiusRow = 24;
        public const int RadiusChip = 16;
        public const int RadiusPill = 9999;

        private static TMP_FontAsset? _displayFontOutfit;
        private static TMP_FontAsset? _bodyFontJakarta;
        private static TMP_FontAsset? _fallbackBarlowFont;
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

        /// <summary>
        /// Resolves the primary living-room body/title/label font (<c>Plus Jakarta Sans</c>, 2048x2048 96px SDFAA,
        /// weights 400..800 + Unicode/CJK fallbacks).
        /// </summary>
        public static TMP_FontAsset? GetUiFont()
        {
            if (_bodyFontJakarta != null)
            {
                return _bodyFontJakarta;
            }

            _bodyFontJakarta = BuildMultiWeightSdfFontFamily(
                "Fonts/UI_V3/PlusJakartaSans",
                regularSuffix: "Regular",
                mediumSuffix: "Medium",
                semiBoldSuffix: "SemiBold",
                boldSuffix: "Bold",
                extraBoldSuffix: "ExtraBold",
                samplingSize: 88);

            if (_bodyFontJakarta != null)
            {
                return _bodyFontJakarta;
            }

            return GetFallbackBarlowFont();
        }

        /// <summary>
        /// Resolves the sculptural M3 Expressive Display &amp; Headline font (<c>Outfit</c>, 2048x2048 96px SDFAA,
        /// weights 400..800 + Unicode/CJK fallbacks).
        /// </summary>
        public static TMP_FontAsset? GetDisplayFont()
        {
            if (_displayFontOutfit != null)
            {
                return _displayFontOutfit;
            }

            _displayFontOutfit = BuildMultiWeightSdfFontFamily(
                "Fonts/UI_V3/Outfit",
                regularSuffix: "Regular",
                mediumSuffix: "Medium",
                semiBoldSuffix: "SemiBold",
                boldSuffix: "Bold",
                extraBoldSuffix: "ExtraBold",
                samplingSize: 96);

            if (_displayFontOutfit != null)
            {
                return _displayFontOutfit;
            }

            return GetUiFont();
        }

        private static TMP_FontAsset? BuildMultiWeightSdfFontFamily(
            string baseResourcePrefix,
            string regularSuffix,
            string mediumSuffix,
            string semiBoldSuffix,
            string boldSuffix,
            string extraBoldSuffix,
            int samplingSize)
        {
            var regTtf = Resources.Load<Font>($"{baseResourcePrefix}-{regularSuffix}");
            if (regTtf == null)
            {
                return null;
            }

            var rootAsset = CreateCrispSdfAsset(regTtf, samplingSize);
            if (rootAsset == null)
            {
                return null;
            }

            var medAsset = CreateCrispSdfAsset(Resources.Load<Font>($"{baseResourcePrefix}-{mediumSuffix}"), samplingSize) ?? rootAsset;
            var semiAsset = CreateCrispSdfAsset(Resources.Load<Font>($"{baseResourcePrefix}-{semiBoldSuffix}"), samplingSize) ?? medAsset;
            var boldAsset = CreateCrispSdfAsset(Resources.Load<Font>($"{baseResourcePrefix}-{boldSuffix}"), samplingSize) ?? semiAsset;
            var heavyAsset = CreateCrispSdfAsset(Resources.Load<Font>($"{baseResourcePrefix}-{extraBoldSuffix}"), samplingSize) ?? boldAsset;

            if (rootAsset.fontWeightTable != null && rootAsset.fontWeightTable.Length >= 10)
            {
                rootAsset.fontWeightTable[4].regularTypeface = rootAsset;
                rootAsset.fontWeightTable[5].regularTypeface = medAsset;
                rootAsset.fontWeightTable[6].regularTypeface = semiAsset;
                rootAsset.fontWeightTable[7].regularTypeface = boldAsset;
                rootAsset.fontWeightTable[8].regularTypeface = heavyAsset;
                rootAsset.fontWeightTable[9].regularTypeface = heavyAsset;
            }

            // Attach Barlow + Symbols + CJK fallbacks so ★, ✓, ·, →, ←, and international song titles always render
            var barlow = GetFallbackBarlowFont();
            if (barlow != null)
            {
                rootAsset.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!rootAsset.fallbackFontAssetTable.Contains(barlow))
                {
                    rootAsset.fallbackFontAssetTable.Add(barlow);
                }
            }

            return rootAsset;
        }

        private static TMP_FontAsset? CreateCrispSdfAsset(Font? ttf, int samplingSize)
        {
            if (ttf == null)
            {
                return null;
            }

            try
            {
                var asset = TMP_FontAsset.CreateFontAsset(
                    ttf,
                    samplingPointSize: samplingSize,
                    atlasPadding: 9,
                    renderMode: GlyphRenderMode.SDFAA,
                    atlasWidth: 2048,
                    atlasHeight: 2048,
                    atlasPopulationMode: AtlasPopulationMode.Dynamic,
                    enableMultiAtlasSupport: true);

                if (asset != null)
                {
                    asset.name = $"{ttf.name}_V3_SDF2048";
                    if (asset.atlasTextures != null)
                    {
                        foreach (var tex in asset.atlasTextures)
                        {
                            if (tex != null)
                            {
                                tex.filterMode = FilterMode.Bilinear;
                                tex.anisoLevel = 4;
                            }
                        }
                    }
                }
                return asset;
            }
            catch
            {
                return null;
            }
        }

        public static TMP_FontAsset? GetFallbackBarlowFont()
        {
            if (_fallbackBarlowFont != null)
            {
                return _fallbackBarlowFont;
            }

            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font != null && string.Equals(font.name, "Barlow", StringComparison.Ordinal))
                {
                    _fallbackBarlowFont = font;
                    return _fallbackBarlowFont;
                }
            }

            foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font != null && font.name.StartsWith("Barlow", StringComparison.OrdinalIgnoreCase))
                {
                    _fallbackBarlowFont = font;
                    return _fallbackBarlowFont;
                }
            }

            if (HelpBar.Instance != null)
            {
                var helpTmp = HelpBar.Instance.GetComponentInChildren<TextMeshProUGUI>(true);
                if (helpTmp != null && helpTmp.font != null)
                {
                    _fallbackBarlowFont = helpTmp.font;
                    return _fallbackBarlowFont;
                }
            }

            _fallbackBarlowFont = TMP_Settings.defaultFontAsset;
            return _fallbackBarlowFont;
        }

        /// <summary>
        /// High-resolution 256x256 dithered radial ambient bloom sprite for warm tungsten &amp; album-art washes.
        /// </summary>
        public static Sprite GetRadialGlowSprite()
        {
            if (_radialGlowSprite != null)
            {
                return _radialGlowSprite;
            }

            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Material10Ft_V3_RadialGlow256",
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
                    float dither = (Mathf.Repeat(52.9829189f * Mathf.Repeat(x * 0.06711056f + y * 0.00583715f, 1f), 1f) - 0.5f);
                    int a = Mathf.Clamp(Mathf.RoundToInt(smooth * smooth * 255f + dither), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte) a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _radialGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _radialGlowSprite;
        }

        /// <summary>
        /// Crisp 96x96 supersampled checkmark sprite (prefers V3 icon asset when available).
        /// </summary>
        public static Sprite GetCheckmarkSprite()
        {
            var iconSprite = V3AssetCache.GetIconSprite("check");
            if (iconSprite != null)
            {
                return iconSprite;
            }

            if (_checkmarkSprite != null)
            {
                return _checkmarkSprite;
            }

            const int size = 96;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Material10Ft_V3_Checkmark96",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8,
            };

            var pixels = new Color32[size * size];
            Vector2 p0 = new(21f, 47f);
            Vector2 p1 = new(40f, 28f);
            Vector2 p2 = new(76f, 67f);
            const float radius = 5.5f;
            const float aa = 1.5f;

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
            tex.Apply(true, true);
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

            const int width = 256;
            const int height = 16;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = $"Material10Ft_V3_Grad_{key}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            var pixels = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float t = x / (float) (width - 1);
                Color32 c32 = Color.Lerp(left, right, t);
                for (int y = 0; y < height; y++)
                {
                    pixels[y * width + x] = c32;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
            _gradientSprites[key] = sprite;
            return sprite;
        }

        public static (string Glyph, Color Fill, Color Ink, bool IsPill) ResolveFretPromptVisual(FretPromptKind kind)
        {
            return kind switch
            {
                FretPromptKind.Green => ("G", FretGreenFill, FretGreenInk, false),
                FretPromptKind.Red => ("R", FretRedFill, FretRedInk, false),
                FretPromptKind.Yellow => ("Y", FretYellowFill, FretYellowInk, false),
                FretPromptKind.Blue => ("B", FretBlueFill, FretBlueInk, false),
                FretPromptKind.Orange => ("O", FretOrangeFill, FretOrangeInk, false),
                FretPromptKind.Strum => ("Strum", FretPillFill, FretPillInk, true),
                FretPromptKind.Start => ("Start", FretPillFill, FretPillInk, true),
                _ => ("Select", FretPillFill, FretPillInk, true),
            };
        }

        public static FretPromptKind ClassifyFretColor(Color color)
        {
            float dG = ColorDistSq(color, FretGreenFill);
            float dR = ColorDistSq(color, FretRedFill);
            float dY = ColorDistSq(color, FretYellowFill);
            float dB = ColorDistSq(color, FretBlueFill);
            float dO = ColorDistSq(color, FretOrangeFill);

            float min = Mathf.Min(dG, Mathf.Min(dR, Mathf.Min(dY, Mathf.Min(dB, dO))));
            if (Mathf.Approximately(min, dG)) return FretPromptKind.Green;
            if (Mathf.Approximately(min, dR)) return FretPromptKind.Red;
            if (Mathf.Approximately(min, dY)) return FretPromptKind.Yellow;
            if (Mathf.Approximately(min, dB)) return FretPromptKind.Blue;
            return FretPromptKind.Orange;
        }

        private static float ColorDistSq(Color a, Color b)
        {
            float dr = a.r - b.r;
            float dg = a.g - b.g;
            float db = a.b - b.b;
            return dr * dr + dg * dg + db * db;
        }

        public static string CheckGlyph()
        {
            var font = GetFallbackBarlowFont() ?? GetUiFont();
            return font != null && font.HasCharacter('\u2713', true) ? "\u2713" : "OK";
        }

        public static string StarGlyph()
        {
            var font = GetFallbackBarlowFont() ?? GetUiFont();
            return font != null && font.HasCharacter('\u2605', true) ? "\u2605" : "*";
        }

        public static string EmptyStarGlyph()
        {
            var font = GetFallbackBarlowFont() ?? GetUiFont();
            return font != null && font.HasCharacter('\u2606', true) ? "\u2606" : "*";
        }

        public static string ArrowRight()
        {
            var font = GetFallbackBarlowFont() ?? GetUiFont();
            return font != null && font.HasCharacter('\u2192', true) ? "\u2192" : "->";
        }

        public static string ArrowLeft()
        {
            var font = GetFallbackBarlowFont() ?? GetUiFont();
            return font != null && font.HasCharacter('\u2190', true) ? "\u2190" : "<-";
        }

        public static string MidDot() => "\u00B7";

        // Strict V3 guardrail: ZERO em dashes in UI copy
        public static string EmDash() => "-";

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
            if (isWager ||
                string.Equals(campaignId, "wager_circuit", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(campaignId, "promoter_wagers", StringComparison.OrdinalIgnoreCase))
            {
                return ("Wager", WithAlpha(ErrorWarmCrimson, 0.18f), ErrorWarmCrimson);
            }

            string combined = $"{sourceHint} {campaignId}".ToLowerInvariant();
            if (combined.Contains("rb1")) return ("RB1", PrimaryContainer, OnPrimaryContainer);
            if (combined.Contains("rb2")) return ("RB2", PrimaryContainer, OnPrimaryContainer);
            if (combined.Contains("rb3")) return ("RB3", PrimaryContainer, OnPrimaryContainer);
            if (combined.Contains("gh80")) return ("GH80s", PrimaryContainer, OnPrimaryContainer);
            if (combined.Contains("gh2")) return ("GH2", PrimaryContainer, OnPrimaryContainer);
            if (combined.Contains("gh3") || combined.Contains("gh")) return ("GH3", PrimaryContainer, OnPrimaryContainer);

            return ("Curated", PrimaryContainer, OnPrimaryContainer);
        }
    }
}
