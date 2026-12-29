#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using YARG.Core.Logging;
using YARG.Helpers;

namespace YARG.Tour.UI
{
    /// <summary>
    /// High-DPI mipmapped static cache for Gear Shop, Enamel Badge, and 1-of-1 AI-Forged PNG artwork
    /// stored under <c>StreamingAssets</c> or <c>PersistentDataPath/forged/</c>.
    /// Automatically keys out uniform dark studio backdrop boxes around 3D instrument renders via
    /// 4-border flood-fill so 3D guitars/basses float cleanly over the Gran Turismo 7 cyclorama stage.
    /// </summary>
    public static class ShopArtCache
    {
        public const string PersistentPrefix = "persistent:";

        private static readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);

        public static Texture2D? GetTexture(string? relativeOrTaggedPath)
        {
            if (string.IsNullOrWhiteSpace(relativeOrTaggedPath))
            {
                return null;
            }

            string trimmed = relativeOrTaggedPath!.Trim();
            if (trimmed.StartsWith(PersistentPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return GetPersistentTexture(trimmed.Substring(PersistentPrefix.Length));
            }

            string norm = trimmed.Replace('\\', '/');
            string key = "sa:" + norm;
            if (_textures.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            string fullPath = Path.Combine(PathHelper.StreamingAssetsPath, trimmed.Replace('/', Path.DirectorySeparatorChar));
            bool repeatWrap = norm.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0;
            bool keyStudioBox = !repeatWrap &&
                norm.IndexOf("venue", StringComparison.OrdinalIgnoreCase) < 0 &&
                norm.IndexOf("badge", StringComparison.OrdinalIgnoreCase) < 0;
            return LoadAndCache(key, fullPath, repeatWrap, keyStudioBox);
        }

        public static Texture2D? GetPersistentTexture(string? relativePersistentPath)
        {
            if (string.IsNullOrWhiteSpace(relativePersistentPath))
            {
                return null;
            }

            string clean = relativePersistentPath!.Trim().Replace('\\', '/');
            string key = "pd:" + clean;
            if (_textures.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            string fullPath = Path.Combine(PathHelper.PersistentDataPath, clean.Replace('/', Path.DirectorySeparatorChar));
            bool repeatWrap = clean.IndexOf("highway", StringComparison.OrdinalIgnoreCase) >= 0;
            return LoadAndCache(key, fullPath, repeatWrap, keyStudioBox: false);
        }

        public static void InvalidatePersistentTexture(string? relativePersistentPath)
        {
            if (string.IsNullOrWhiteSpace(relativePersistentPath))
            {
                return;
            }

            string key = "pd:" + relativePersistentPath!.Trim().Replace('\\', '/');
            if (_textures.TryGetValue(key, out var old) && old != null)
            {
                UnityEngine.Object.Destroy(old);
            }
            _textures.Remove(key);
        }

        private static Texture2D? LoadAndCache(string cacheKey, string fullPath, bool repeatWrap, bool keyStudioBox)
        {
            if (!File.Exists(fullPath))
            {
                return null;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true);
                tex.name = Path.GetFileNameWithoutExtension(fullPath);
                if (!tex.LoadImage(bytes, markNonReadable: !keyStudioBox))
                {
                    UnityEngine.Object.Destroy(tex);
                    _textures[cacheKey] = null;
                    return null;
                }

                if (keyStudioBox)
                {
                    TryFloodKeyUniformDarkBackground(tex);
                    tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
                }

                tex.filterMode = FilterMode.Trilinear;
                tex.wrapMode = repeatWrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                tex.anisoLevel = 8;
                _textures[cacheKey] = tex;
                return tex;
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, $"Failed to load shop/forged artwork '{fullPath}'");
                _textures[cacheKey] = null;
                return null;
            }
        }

        /// <summary>
        /// Performs a 4-border flood-fill on uniform dark render-studio backgrounds (#03060E) so only
        /// exterior background pixels become transparent (preserving dark pickups, fretboards, and bodies),
        /// with a 1-pixel anti-aliased silhouette feather.
        /// </summary>
        private static void TryFloodKeyUniformDarkBackground(Texture2D tex)
        {
            int w = tex.width;
            int h = tex.height;
            if (w < 16 || h < 16) return;

            Color32[] pixels = tex.GetPixels32();
            Color32 c0 = pixels[0];
            Color32 c1 = pixels[w - 1];
            Color32 c2 = pixels[(h - 1) * w];
            Color32 c3 = pixels[h * w - 1];

            // Only key if corners are opaque and uniform dark studio backdrop
            if (c0.a < 245 || Math.Max(c0.r, Math.Max(c0.g, c0.b)) > 36) return;
            if (ColorDiffMax(c0, c1) > 12 || ColorDiffMax(c0, c2) > 12 || ColorDiffMax(c0, c3) > 12) return;

            const int floodTol = 18;
            const int featherTol = 42;
            int total = w * h;
            var bgMask = new byte[total]; // 0 = unvisited, 1 = exterior background
            var queue = new int[total];
            int head = 0;
            int tail = 0;

            void TryEnqueue(int idx)
            {
                if (bgMask[idx] != 0) return;
                if (ColorDiffMax(pixels[idx], c0) <= floodTol)
                {
                    bgMask[idx] = 1;
                    queue[tail++] = idx;
                }
            }

            for (int x = 0; x < w; x++)
            {
                TryEnqueue(x);
                TryEnqueue((h - 1) * w + x);
            }
            for (int y = 1; y < h - 1; y++)
            {
                TryEnqueue(y * w);
                TryEnqueue(y * w + (w - 1));
            }

            while (head < tail)
            {
                int idx = queue[head++];
                int x = idx % w;
                int y = idx / w;

                if (x > 0) TryEnqueue(idx - 1);
                if (x < w - 1) TryEnqueue(idx + 1);
                if (y > 0) TryEnqueue(idx - w);
                if (y < h - 1) TryEnqueue(idx + w);
            }

            for (int i = 0; i < total; i++)
            {
                if (bgMask[i] == 1)
                {
                    var p = pixels[i];
                    p.a = 0;
                    pixels[i] = p;
                    continue;
                }

                // 1px silhouette anti-aliasing for foreground pixels touching exterior background
                int x = i % w;
                int y = i / w;
                bool touchesBg =
                    (x > 0 && bgMask[i - 1] == 1) ||
                    (x < w - 1 && bgMask[i + 1] == 1) ||
                    (y > 0 && bgMask[i - w] == 1) ||
                    (y < h - 1 && bgMask[i + w] == 1);

                if (touchesBg)
                {
                    int diff = ColorDiffMax(pixels[i], c0);
                    if (diff < featherTol)
                    {
                        float t = Mathf.InverseLerp(floodTol * 0.6f, featherTol, diff);
                        var p = pixels[i];
                        p.a = (byte) Mathf.Clamp(Mathf.RoundToInt(p.a * t), 0, 255);
                        pixels[i] = p;
                    }
                }
            }

            tex.SetPixels32(pixels);
        }

        private static int ColorDiffMax(Color32 a, Color32 b)
        {
            int dr = Math.Abs(a.r - b.r);
            int dg = Math.Abs(a.g - b.g);
            int db = Math.Abs(a.b - b.b);
            return Math.Max(dr, Math.Max(dg, db));
        }
    }
}
