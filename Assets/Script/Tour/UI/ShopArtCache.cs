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
    /// Lightweight static cache for Gear Shop &amp; Badge PNG artwork stored under <c>StreamingAssets</c>.
    /// </summary>
    public static class ShopArtCache
    {
        private static readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);

        public static Texture2D? GetTexture(string? relativeStreamingPath)
        {
            if (string.IsNullOrWhiteSpace(relativeStreamingPath))
            {
                return null;
            }

            string key = relativeStreamingPath.Trim().Replace('\\', '/');
            if (_textures.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            string fullPath = Path.Combine(PathHelper.StreamingAssetsPath, key.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
            {
                _textures[key] = null;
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
                    _textures[key] = null;
                    return null;
                }

                tex.filterMode = FilterMode.Trilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.anisoLevel = 4;
                _textures[key] = tex;
                return tex;
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, $"Failed to load shop artwork '{fullPath}'");
                _textures[key] = null;
                return null;
            }
        }
    }
}
