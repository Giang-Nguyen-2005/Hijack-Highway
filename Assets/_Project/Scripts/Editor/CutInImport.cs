using UnityEditor;

namespace HijackHighway.Editor
{
    /// New layers of the cut-in strips get the settings of the old ones: their own size, no mipmaps, clean edges.
    internal sealed class CutInImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/HighwayUI/CutinsV3/")) return;
            var texture = (TextureImporter)assetImporter;
            if (!texture.importSettingsMissing) return;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.mipmapEnabled = false;
            texture.alphaIsTransparency = true;
            texture.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            texture.maxTextureSize = 1024;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
