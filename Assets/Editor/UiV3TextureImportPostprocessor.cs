using System;
using UnityEditor;
using UnityEngine;

namespace Editor
{
    /// <summary>
    /// Ensures all FretShift AAA UI v3 high-DPI artwork imported under <c>Assets/Resources/UI_V3/</c>
    /// preserves exact pixel resolution (no NPOT stretching, 4096 max size, lossless uncompressed RGBA32/RGB24,
    /// Kaiser-filtered mipmaps, Trilinear filtering, and anisotropic level 8) for razor-sharp 4K rendering.
    /// </summary>
    public sealed class UiV3TextureImportPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.StartsWith("Assets/Resources/UI_V3/", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var importer = (TextureImporter) assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.isReadable = false;
        }
    }
}
