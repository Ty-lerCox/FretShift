#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// High-DPI texture, icon, backdrop, venue-card, and fallback album-art cache for FretShift AAA UI v3.
    /// Resolves all 151 assets from <c>Assets/Resources/UI_V3/</c> (66 exact Stitch Material Symbols Rounded
    /// 256x256 white-tintable icons, 37 core 256x256 icons, 5 tactile 5-fret gems, 5 dithered 2560x1440 backdrops,
    /// 6 1280x720 venue cards, 1024x1024 vinyl cover, and 512x512 Studio Gold brand mark).
    /// </summary>
    public static class V3AssetCache
    {
        private static readonly Dictionary<string, Sprite?> _iconSprites = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, Color> _ambientTintCache = new();

        private static readonly string[] VenueCardKeys =
        {
            "UI_V3/Venues/venue_01_coffeehouse",
            "UI_V3/Venues/venue_02_indie_club",
            "UI_V3/Venues/venue_03_theater",
            "UI_V3/Venues/venue_04_arena",
            "UI_V3/Venues/venue_05_festival",
            "UI_V3/Venues/venue_06_stadium",
        };

        private static readonly Dictionary<string, string> IconAliases = new(StringComparer.OrdinalIgnoreCase)
        {
            ["stadium"] = "band_tour",
            ["library_music"] = "quickplay",
            ["groups"] = "online_coop",
            ["storefront"] = "gear_shop",
            ["school"] = "practice",
            ["person"] = "accounts",
            ["tune"] = "tune",
            ["sports_esports"] = "guitar_5fret",
            ["arrow_back"] = "back",
            ["arrow_forward"] = "play",
            ["chevron_right"] = "play",
            ["play_arrow"] = "play",
            ["pause_circle"] = "pause",
            ["replay"] = "restart",
            ["undo"] = "back",
            ["search"] = "search",
            ["sort"] = "filter",
            ["filter_list"] = "filter",
            ["check"] = "check",
            ["check_circle"] = "check",
            ["lock"] = "lock",
            ["star"] = "star",
            ["workspace_premium"] = "star_gold",
            ["emoji_events"] = "trophy",
            ["auto_awesome"] = "forge_spark",
            ["local_fire_department"] = "forge_spark",
            ["casino"] = "crown",
            ["payments"] = "star_gold",
            ["shopping_bag"] = "gear_shop",
            ["360"] = "swap",
            ["sync"] = "swap",
            ["swap_horiz"] = "swap",
            ["mic"] = "mic",
            ["mic_off"] = "mic_off",
            ["music_note"] = "guitar_real",
            ["album"] = "quickplay",
            ["graphic_eq"] = "key_shift",
            ["equalizer"] = "key_shift",
            ["volume_up"] = "volume_up",
            ["volume_off"] = "volume_off",
            ["wifi_tethering"] = "wifi_good",
            ["warning"] = "warning",
            ["settings"] = "settings",
            ["confirmation_number"] = "band_tour",
            ["add"] = "forge_spark",
        };

        public static Sprite? GetIconSprite(string? iconName)
        {
            if (string.IsNullOrWhiteSpace(iconName))
            {
                return null;
            }

            string key = iconName!.Trim();
            if (_iconSprites.TryGetValue(key, out var cached))
            {
                return cached;
            }

            // 1. Prefer exact 256x256 Stitch Material Symbols Rounded glyph first
            Texture2D? tex = LoadHighDpiResourceTexture($"UI_V3/Icons/MaterialSymbols/{key}")
                ?? LoadHighDpiResourceTexture($"UI_V3/Icons/{key}");

            // 2. Fall back to core icon alias
            if (tex == null && IconAliases.TryGetValue(key, out var alias))
            {
                tex = LoadHighDpiResourceTexture($"UI_V3/Icons/{alias}")
                    ?? LoadHighDpiResourceTexture($"UI_V3/Icons/MaterialSymbols/{alias}");
            }

            if (tex == null)
            {
                _iconSprites[key] = null;
                return null;
            }

            var sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect);
            _iconSprites[key] = sprite;
            return sprite;
        }

        public static Sprite? GetFretGemSprite(FretPromptKind kind)
        {
            string? name = kind switch
            {
                FretPromptKind.Green => "fret_green",
                FretPromptKind.Red => "fret_red",
                FretPromptKind.Yellow => "fret_yellow",
                FretPromptKind.Blue => "fret_blue",
                FretPromptKind.Orange => "fret_orange",
                _ => null,
            };
            return name != null ? GetIconSprite(name) : null;
        }

        private static bool _prewarmed;

        public static void PrewarmCoreAssets()
        {
            if (_prewarmed)
            {
                return;
            }
            _prewarmed = true;

            GetMainMenuStageBackdrop();
            GetQuickplayStudioBackdrop();
            GetTourArenaBackdrop();
            GetGearShopStudioBackdrop();
            GetOnlineStageBackdrop();
            GetFallbackAlbumTexture();
            for (int i = 1; i <= VenueCardKeys.Length; i++)
            {
                GetVenueCardTexture(i);
            }
        }

        public static Texture2D? GetMainMenuStageBackdrop() =>
            LoadHighDpiResourceTexture("UI_V3/Backdrops/backdrop_main_menu_stage");

        public static Texture2D? GetQuickplayStudioBackdrop() =>
            LoadHighDpiResourceTexture("UI_V3/Backdrops/backdrop_quickplay_studio");

        public static Texture2D? GetTourArenaBackdrop() =>
            LoadHighDpiResourceTexture("UI_V3/Backdrops/backdrop_tour_arena");

        public static Texture2D? GetGearShopStudioBackdrop() =>
            LoadHighDpiResourceTexture("UI_V3/Backdrops/backdrop_gear_shop_studio");

        public static Texture2D? GetOnlineStageBackdrop() =>
            LoadHighDpiResourceTexture("UI_V3/Backdrops/backdrop_online_stage");

        public static Texture2D? GetScoreConcertBackdrop() =>
            GetTourArenaBackdrop();

        public static Texture2D? GetGameplayStageBackdrop() =>
            GetMainMenuStageBackdrop();

        public static Texture2D? GetVenueCardTexture(int eraOrTierIndex)
        {
            int idx = Mathf.Clamp(eraOrTierIndex - 1, 0, VenueCardKeys.Length - 1);
            return LoadHighDpiResourceTexture(VenueCardKeys[idx]) ?? GetTourArenaBackdrop();
        }

        public static Texture2D? GetFallbackAlbumTexture(int deterministicSeed = 0)
        {
            return LoadHighDpiResourceTexture("UI_V3/Albums/default_album_cover")
                ?? LoadHighDpiResourceTexture("UI_V3/Icons/default_album_cover");
        }

        public static Texture2D? LoadHighDpiResourceTexture(string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath))
            {
                return null;
            }

            if (_textures.TryGetValue(resourcePath, out var cached))
            {
                return cached;
            }

            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                ApplyHighDpiSampling(tex);
            }

            _textures[resourcePath] = tex;
            return tex;
        }

        public static void ApplyHighDpiSampling(Texture? tex)
        {
            if (tex == null)
            {
                return;
            }

            tex.wrapMode = TextureWrapMode.Clamp;
            if (tex is Texture2D t2d && t2d.mipmapCount > 1)
            {
                t2d.filterMode = FilterMode.Trilinear;
                t2d.anisoLevel = 8;
            }
            else
            {
                tex.filterMode = FilterMode.Bilinear;
                tex.anisoLevel = 4;
            }
        }

        /// <summary>
        /// Computes a warm, studio-balanced ambient wash color from a song/album seed or texture
        /// (blended toward Studio Amber so dark living-room screens never flash harsh neon).
        /// </summary>
        public static Color ResolveAmbientTint(Texture? albumTex, int fallbackSeed = 0)
        {
            if (albumTex is Texture2D t2d)
            {
                int id = t2d.GetInstanceID();
                if (_ambientTintCache.TryGetValue(id, out var cached))
                {
                    return cached;
                }

                if (t2d.isReadable)
                {
                    try
                    {
                        Color avg = SampleAverageWarmTint(t2d);
                        _ambientTintCache[id] = avg;
                        return avg;
                    }
                    catch
                    {
                        // Non-readable GPU texture; fall through to deterministic warm palette
                    }
                }
            }

            Color[] studioWashes =
            {
                MaterialTokens.Hex("#F5A64E"), // Golden Horizon Amber
                MaterialTokens.Hex("#E8B858"), // Champagne Arena Gold
                MaterialTokens.Hex("#6C92B4"), // Seattle Rain Slate
                MaterialTokens.Hex("#D9863B"), // Vintage Tube Amp
                MaterialTokens.Hex("#C95B4B"), // Crimson Sunset
                MaterialTokens.Hex("#7A79B8"), // Twilight Indigo
            };
            return studioWashes[Mathf.Abs(fallbackSeed) % studioWashes.Length];
        }

        private static Color SampleAverageWarmTint(Texture2D tex)
        {
            int w = tex.width;
            int h = tex.height;
            float r = 0f, g = 0f, b = 0f, weightSum = 0f;

            const int grid = 6;
            for (int gy = 1; gy <= grid; gy++)
            {
                int py = Mathf.Clamp((gy * h) / (grid + 1), 0, h - 1);
                for (int gx = 1; gx <= grid; gx++)
                {
                    int px = Mathf.Clamp((gx * w) / (grid + 1), 0, w - 1);
                    Color c = tex.GetPixel(px, py);
                    Color.RGBToHSV(c, out _, out float s, out float v);
                    float wgt = 0.25f + s * 1.5f + v * 0.5f;
                    r += c.r * wgt;
                    g += c.g * wgt;
                    b += c.b * wgt;
                    weightSum += wgt;
                }
            }

            if (weightSum <= 0.001f)
            {
                return MaterialTokens.Primary;
            }

            Color raw = new(r / weightSum, g / weightSum, b / weightSum, 1f);
            Color blended = Color.Lerp(raw, MaterialTokens.Primary, 0.30f);
            Color.RGBToHSV(blended, out float bh, out float bs, out float bv);
            return Color.HSVToRGB(bh, Mathf.Clamp(bs, 0.25f, 0.72f), Mathf.Clamp(bv, 0.55f, 0.92f));
        }
    }
}
