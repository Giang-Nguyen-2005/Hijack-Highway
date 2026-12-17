using UnityEditor;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Automatically configures texture import settings for the Police Evidence crash photography pack
    /// under Assets/Resources/UI/CrashPhotos/ (crisp mobile UI sprites and non-mipmapped 4x4 flipbooks).
    /// </summary>
    public sealed class CrashPhotosAssetPostprocessor : AssetPostprocessor
    {
        private const string CRASH_PHOTOS_ROOT = "Assets/Resources/UI/CrashPhotos/";

        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith(CRASH_PHOTOS_ROOT)) return;

            var importer = assetImporter as TextureImporter;
            if (importer == null) return;

            bool isFlipbook = assetPath.EndsWith("_Cast.png");

            importer.textureType = isFlipbook ? TextureImporterType.Default : TextureImporterType.Sprite;
            if (!isFlipbook)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
            }

            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.maxTextureSize = isFlipbook ? 1024 : 1024;
        }
    }
}
