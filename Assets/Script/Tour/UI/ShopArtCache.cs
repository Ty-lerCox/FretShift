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
    /// Lightweight static cache for Gear Shop, Enamel Badge, and 1-of-1 AI-Forged PNG artwork
    /// stored under <c>StreamingAssets</c> or <c>PersistentDataPath/forged/</c>.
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

            string key = "sa:" + trimmed.Replace('\\', '/');
            if (_textures.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            string fullPath = Path.Combine(PathHelper.StreamingAssetsPath, trimmed.Replace('/', Path.DirectorySeparatorChar));
            return LoadAndCache(key, fullPath);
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
            return LoadAndCache(key, fullPath);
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

        private static Texture2D? LoadAndCache(string cacheKey, string fullPath)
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
                if (!tex.LoadImage(bytes, markNonReadable: true))
                {
                    UnityEngine.Object.Destroy(tex);
                    _textures[cacheKey] = null;
                    return null;
                }

                tex.filterMode = FilterMode.Trilinear;
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.anisoLevel = 4;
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
    }
}
