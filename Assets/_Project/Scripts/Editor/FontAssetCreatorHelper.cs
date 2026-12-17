#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using TMPro;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Editor utility to generate and repair the Luckiest Guy TextMeshPro SDF Font Asset
    /// ensuring both Material and AtlasTextures are validly assigned (prevents UnassignedReferenceException).
    /// </summary>
    [InitializeOnLoad]
    public static class FontAssetCreatorHelper
    {
        public const string LUCKIEST_FONT_ASSET_PATH = "Assets/Art/UI/Luckiest_Guy/LuckiestGuy SDF.asset";
        private const string LUCKIEST_TTF_PATH = "Assets/Art/UI/Luckiest_Guy/LuckiestGuy-Regular.ttf";

        static FontAssetCreatorHelper()
        {
            EditorApplication.delayCall += EnsureValidLuckiestGuyFontAsset;
        }

        [MenuItem("Tools/Hijack Highway/Generate or Repair LuckiestGuy Font Asset")]
        public static void EnsureValidLuckiestGuyFontAsset()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LUCKIEST_FONT_ASSET_PATH);
            if (IsFontAssetValid(existing))
            {
                return;
            }

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(LUCKIEST_TTF_PATH);
            if (sourceFont == null)
            {
                return;
            }

            Shader sdfShader = Shader.Find("TextMeshPro/Distance Field");
            if (sdfShader == null) sdfShader = Shader.Find("TextMeshPro/Mobile/Distance Field");
            if (sdfShader == null)
            {
                Debug.LogWarning("[FontAssetCreatorHelper] TMP Distance Field shader not found yet. Will retry on next reload.");
                return;
            }

            // Delete broken asset first so sub-assets are created cleanly
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(LUCKIEST_FONT_ASSET_PATH);
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);

            if (fontAsset == null) return;

            // Ensure material and atlas texture exist & are bound properly
            Texture2D atlasTex = fontAsset.atlasTexture;
            if (atlasTex == null && fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 0)
            {
                atlasTex = fontAsset.atlasTextures[0];
            }
            if (atlasTex == null)
            {
                atlasTex = new Texture2D(1024, 1024, TextureFormat.Alpha8, false);
                atlasTex.name = "LuckiestGuy SDF Atlas";
                fontAsset.atlasTextures = new Texture2D[] { atlasTex };
            }

            Material mat = fontAsset.material;
            if (mat == null)
            {
                mat = new Material(sdfShader);
                mat.name = "LuckiestGuy SDF Material";
                fontAsset.material = mat;
            }
            mat.SetTexture(ShaderUtilities.ID_MainTex, atlasTex);

            AssetDatabase.CreateAsset(fontAsset, LUCKIEST_FONT_ASSET_PATH);
            AssetDatabase.AddObjectToAsset(atlasTex, fontAsset);
            AssetDatabase.AddObjectToAsset(mat, fontAsset);

            // Pre-populate standard ASCII characters so atlas renders crisply immediately
            fontAsset.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 !?:+-/%().,'\"|<>");

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FontAssetCreatorHelper] Rebuilt valid LuckiestGuy SDF Font Asset with Material & AtlasTexture!");
        }

        public static bool IsFontAssetValid(TMP_FontAsset font)
        {
            if (font == null || font.material == null) return false;
            var textures = font.atlasTextures;
            if (textures == null || textures.Length == 0 || textures[0] == null) return false;
            if (textures[0].width <= 4) return false;
            return true;
        }
    }
}
#endif
