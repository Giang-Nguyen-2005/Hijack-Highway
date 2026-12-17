#if UNITY_EDITOR
using System.IO;
using HijackHighway.Data;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Store-Polish Editor Automation Tool:
    /// 1. Configures 9-slice borders on Kenney UI Pack (Double 2x) glossy buttons & panels + 2x Game Icons
    /// 2. Generates Assets/Resources/UI/UIThemeConfig.asset for zero-manual-wiring runtime skinning
    /// 3. Renders clean 512x512 transparent 3/4 studio PNG thumbnails for every VehicleDataSO prefab
    ///    and automatically assigns them to VehicleDataSO.vehicleIcon!
    /// </summary>
    [InitializeOnLoad]
    public static class UIThemeAndThumbnailBakerEditor
    {
        private const string UI_PACK_ROOT = "Assets/Art/UI/kenney_ui-pack/PNG";
        private const string ICONS_ROOT = "Assets/Art/UI/kenney_game-icons/PNG/White/2x";
        private const string FONT_PATH = "Assets/Art/UI/Luckiest_Guy/LuckiestGuy SDF.asset";

        private const string RESOURCES_UI_DIR = "Assets/Resources/UI";
        private const string THEME_ASSET_PATH = RESOURCES_UI_DIR + "/UIThemeConfig.asset";
        private const string VEHICLE_ICONS_DIR = "Assets/Art/UI/VehicleIcons";

        private const string BAKER_VERSION_KEY = "HijackHighway_UIThemeBakerVersion";
        private const int CURRENT_BAKER_VERSION = 5;

        static UIThemeAndThumbnailBakerEditor()
        {
            EditorApplication.delayCall += AutoBakeIfNeeded;
        }

        private static void AutoBakeIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            int doneVersion = EditorPrefs.GetInt(BAKER_VERSION_KEY, 0);
            bool themeExists = AssetDatabase.LoadAssetAtPath<UIThemeAssetSO>(THEME_ASSET_PATH) != null;

            if (!themeExists || doneVersion < CURRENT_BAKER_VERSION)
            {
                BakeStoreUIThemeAndVehicleIcons();
                EditorPrefs.SetInt(BAKER_VERSION_KEY, CURRENT_BAKER_VERSION);
            }
        }

        [MenuItem("Hijack Highway/Bake Store UI Theme & 3D Vehicle Icons")]
        public static void BakeStoreUIThemeAndVehicleIcons()
        {
            // Ensure all 8 vehicle prefabs & VehicleDataSO assets exist before baking their 3D thumbnails!
            MarketReadyPrefabBuilder.BuildAndWireAllVehicles();

            if (!Directory.Exists(RESOURCES_UI_DIR)) Directory.CreateDirectory(RESOURCES_UI_DIR);
            if (!Directory.Exists(VEHICLE_ICONS_DIR)) Directory.CreateDirectory(VEHICLE_ICONS_DIR);
            AssetDatabase.Refresh();

            // 1. Build UIThemeConfig.asset with 9-sliced Kenney sprites
            BuildUIThemeAsset();

            // 2. Render 512x512 transparent studio thumbnails for all VehicleDataSO items
            BakeAllVehicleThumbnails();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[UIThemeAndThumbnailBakerEditor] Store UI Theme (9-slice Kenney) and 3D Vehicle Thumbnails baked successfully!");
        }

        private static void BuildUIThemeAsset()
        {
            UIThemeAssetSO theme = AssetDatabase.LoadAssetAtPath<UIThemeAssetSO>(THEME_ASSET_PATH);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UIThemeAssetSO>();
                AssetDatabase.CreateAsset(theme, THEME_ASSET_PATH);
            }

            // Repair LuckiestGuy font asset first if its atlas/material was missing
            FontAssetCreatorHelper.EnsureValidLuckiestGuyFontAsset();

            TMP_FontAsset luckiest = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FONT_PATH);
            theme.arcadeFont = FontAssetCreatorHelper.IsFontAssetValid(luckiest)
                ? luckiest
                : TMP_Settings.defaultFontAsset;

            // 9-slice borders tuned for Kenney UI Pack Double (2x) glossy depth sprites
            Vector4 rectDepthBorder = new Vector4(26f, 34f, 26f, 26f);
            Vector4 squareCardBorder = new Vector4(26f, 32f, 26f, 26f);
            Vector4 pillBorder = new Vector4(24f, 24f, 24f, 24f);

            theme.blueButton = LoadConfiguredSprite($"{UI_PACK_ROOT}/Blue/Double/button_rectangle_depth_gloss.png", rectDepthBorder);
            theme.greenButton = LoadConfiguredSprite($"{UI_PACK_ROOT}/Green/Double/button_rectangle_depth_gloss.png", rectDepthBorder);
            theme.yellowButton = LoadConfiguredSprite($"{UI_PACK_ROOT}/Yellow/Double/button_rectangle_depth_gloss.png", rectDepthBorder);
            theme.redButton = LoadConfiguredSprite($"{UI_PACK_ROOT}/Red/Double/button_rectangle_depth_gloss.png", rectDepthBorder);
            theme.greyButton = LoadConfiguredSprite($"{UI_PACK_ROOT}/Grey/Double/button_rectangle_depth_gloss.png", rectDepthBorder);

            theme.roundBlueButton = LoadConfiguredSprite($"{UI_PACK_ROOT}/Blue/Double/button_round_depth_gloss.png", Vector4.zero);
            theme.roundGreyButton = LoadConfiguredSprite($"{UI_PACK_ROOT}/Grey/Double/button_round_depth_gloss.png", Vector4.zero);
            theme.cardPanel = LoadConfiguredSprite($"{UI_PACK_ROOT}/Grey/Double/button_square_depth_flat.png", squareCardBorder);
            theme.pillBadge = LoadConfiguredSprite($"{UI_PACK_ROOT}/Grey/Double/button_rectangle_flat.png", pillBorder);

            // Crisp 2x White Icons
            theme.iconPause = LoadConfiguredSprite($"{ICONS_ROOT}/pause.png", Vector4.zero);
            theme.iconGear = LoadConfiguredSprite($"{ICONS_ROOT}/gear.png", Vector4.zero);
            theme.iconHome = LoadConfiguredSprite($"{ICONS_ROOT}/home.png", Vector4.zero);
            theme.iconReplay = LoadConfiguredSprite($"{ICONS_ROOT}/return.png", Vector4.zero);
            theme.iconShop = LoadConfiguredSprite($"{ICONS_ROOT}/shoppingCart.png", Vector4.zero);
            theme.iconTrophy = LoadConfiguredSprite($"{ICONS_ROOT}/trophy.png", Vector4.zero);
            theme.iconStar = LoadConfiguredSprite($"{ICONS_ROOT}/star.png", Vector4.zero);
            theme.iconVideo = LoadConfiguredSprite($"{ICONS_ROOT}/video.png", Vector4.zero);
            theme.iconMusicOn = LoadConfiguredSprite($"{ICONS_ROOT}/musicOn.png", Vector4.zero);
            theme.iconMusicOff = LoadConfiguredSprite($"{ICONS_ROOT}/musicOff.png", Vector4.zero);
            theme.iconSfxOn = LoadConfiguredSprite($"{ICONS_ROOT}/audioOn.png", Vector4.zero);
            theme.iconSfxOff = LoadConfiguredSprite($"{ICONS_ROOT}/audioOff.png", Vector4.zero);
            theme.iconHaptics = LoadConfiguredSprite($"{ICONS_ROOT}/phone.png", Vector4.zero);
            theme.iconSkill = LoadConfiguredSprite($"{ICONS_ROOT}/fastForward.png", Vector4.zero);
            theme.iconWrench = LoadConfiguredSprite($"{ICONS_ROOT}/wrench.png", Vector4.zero);
            theme.iconArrowLeft = LoadConfiguredSprite($"{ICONS_ROOT}/arrowLeft.png", Vector4.zero);
            theme.iconArrowRight = LoadConfiguredSprite($"{ICONS_ROOT}/arrowRight.png", Vector4.zero);
            theme.iconLocked = LoadConfiguredSprite($"{ICONS_ROOT}/locked.png", Vector4.zero);
            theme.iconCheck = LoadConfiguredSprite($"{ICONS_ROOT}/checkmark.png", Vector4.zero);

            EditorUtility.SetDirty(theme);
        }

        private static Sprite LoadConfiguredSprite(string assetPath, Vector4 border)
        {
            if (!File.Exists(assetPath)) return null;

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    dirty = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    dirty = true;
                }
                if (border != Vector4.zero && importer.spriteBorder != border)
                {
                    importer.spriteBorder = border;
                    dirty = true;
                }
                if (!importer.alphaIsTransparency)
                {
                    importer.alphaIsTransparency = true;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        // =========================================================================
        // 3D VEHICLE STUDIO THUMBNAIL BAKER (Transparent 512x512 PNG Sprites!)
        // =========================================================================
        private static void BakeAllVehicleThumbnails()
        {
            string[] dataGuids = AssetDatabase.FindAssets("t:VehicleDataSO", new[] { "Assets/Resources/Data" });
            if (dataGuids == null || dataGuids.Length == 0) return;

            const int previewLayer = 31;
            const int size = 512;

            // Create isolated studio stage far outside playable world
            GameObject stageRoot = new GameObject("[TempVehicleThumbnailStage]");
            stageRoot.transform.position = new Vector3(4500f, 500f, 4500f);

            GameObject camObj = new GameObject("StudioCamera");
            camObj.transform.SetParent(stageRoot.transform, false);
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.cullingMask = 1 << previewLayer;
            cam.orthographic = false;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.allowHDR = false;
            cam.allowMSAA = true;

            GameObject keyLightObj = new GameObject("StudioKeyLight");
            keyLightObj.transform.SetParent(stageRoot.transform, false);
            keyLightObj.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            Light keyLight = keyLightObj.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.35f;
            keyLight.color = new Color(1.0f, 0.98f, 0.94f);
            keyLight.cullingMask = 1 << previewLayer;

            RenderTexture rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;

            RenderTexture prevActive = RenderTexture.active;

            try
            {
                foreach (string guid in dataGuids)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                    VehicleDataSO data = AssetDatabase.LoadAssetAtPath<VehicleDataSO>(assetPath);
                    if (data == null || data.VehiclePrefab == null) continue;

                    string safeName = data.VehicleName.Replace(" ", "_");
                    string pngPath = $"{VEHICLE_ICONS_DIR}/{safeName}_Icon.png";

                    GameObject carInst = Object.Instantiate(data.VehiclePrefab, stageRoot.transform);
                    try
                    {
                        carInst.transform.localPosition = Vector3.zero;
                        carInst.transform.localRotation = Quaternion.Euler(0f, 142f, 0f); // Heroic 3/4 front-right studio angle

                        // Disable particles so smoke doesn't blur the thumbnail
                        var particles = carInst.GetComponentsInChildren<ParticleSystem>(true);
                        for (int p = 0; p < particles.Length; p++)
                        {
                            if (particles[p] != null) particles[p].gameObject.SetActive(false);
                        }

                        SetLayerRecursive(carInst, previewLayer);

                        Bounds bounds = ComputeCombinedRendererBounds(carInst);
                        float radius = Mathf.Max(bounds.extents.magnitude, 1.0f);
                        float dist = (radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * 1.12f;

                        Vector3 camOffset = new Vector3(0f, dist * 0.34f, -dist * 0.94f);
                        camObj.transform.position = bounds.center + camOffset;
                        camObj.transform.LookAt(bounds.center);

                        cam.Render();

                        RenderTexture.active = rt;
                        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                        tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                        tex.Apply();

                        byte[] pngBytes = tex.EncodeToPNG();
                        File.WriteAllBytes(pngPath, pngBytes);
                        Object.DestroyImmediate(tex);
                    }
                    finally
                    {
                        if (carInst != null) Object.DestroyImmediate(carInst);
                    }

                    AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
                    Sprite bakedSprite = LoadConfiguredSprite(pngPath, Vector4.zero);

                    if (bakedSprite != null)
                    {
                        var so = new SerializedObject(data);
                        var iconProp = so.FindProperty("vehicleIcon");
                        if (iconProp != null)
                        {
                            iconProp.objectReferenceValue = bakedSprite;
                            so.ApplyModifiedPropertiesWithoutUndo();
                            EditorUtility.SetDirty(data);
                        }
                    }
                }
            }
            finally
            {
                RenderTexture.active = prevActive;
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(stageRoot);
            }
        }

        private static void SetLayerRecursive(GameObject obj, int layer)
        {
            obj.layer = layer;
            Transform t = obj.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
            }
        }

        private static Bounds ComputeCombinedRendererBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(root.transform.position, Vector3.one);
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || !renderers[i].enabled) continue;
                if (!hasBounds)
                {
                    b = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    b.Encapsulate(renderers[i].bounds);
                }
            }
            return b;
        }
    }
}
#endif
