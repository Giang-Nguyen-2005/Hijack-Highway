#if UNITY_EDITOR
using System.IO;
using HijackHighway.Data;
using UnityEditor;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Automatically wires all URP-ready Mobile particle prefabs from 'Polygonal Particles'
    /// into Assets/Resources/VFX/VFXLibraryConfig.asset!
    /// </summary>
    [InitializeOnLoad]
    public static class VFXLibrarySetupEditor
    {
        private const string POLY_FX_ROOT = "Assets/Polygonal Particles/Assets/Prefabs";
        private const string RESOURCES_VFX_DIR = "Assets/Resources/VFX";
        private const string CONFIG_PATH = RESOURCES_VFX_DIR + "/VFXLibraryConfig.asset";

        private const string VERSION_KEY = "HijackHighway_VFXLibraryVersion";
        private const int CURRENT_VERSION = 2;

        static VFXLibrarySetupEditor()
        {
            EditorApplication.delayCall += AutoSetupIfNeeded;
        }

        private static void AutoSetupIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            int done = EditorPrefs.GetInt(VERSION_KEY, 0);
            var existing = AssetDatabase.LoadAssetAtPath<VFXLibrarySO>(CONFIG_PATH);

            if (existing == null || existing.crashExplosionFx == null || done < CURRENT_VERSION)
            {
                SetupVFXLibrary();
                EditorPrefs.SetInt(VERSION_KEY, CURRENT_VERSION);
            }
        }

        [MenuItem("Hijack Highway/Setup Polygonal Particles VFX Library")]
        public static void SetupVFXLibrary()
        {
            if (!Directory.Exists(RESOURCES_VFX_DIR))
            {
                Directory.CreateDirectory(RESOURCES_VFX_DIR);
                AssetDatabase.Refresh();
            }

            VFXLibrarySO lib = AssetDatabase.LoadAssetAtPath<VFXLibrarySO>(CONFIG_PATH);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<VFXLibrarySO>();
                AssetDatabase.CreateAsset(lib, CONFIG_PATH);
            }

            lib.crashExplosionFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Explosions/Explosion01_Mobile.prefab");
            lib.smashExplosionFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Explosions/Explosion02_Mobile.prefab");
            lib.hijackBurstFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Explosions/Puff_Mobile.prefab");
            lib.barrierDebrisFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Hit Particles/HitRock01_Mobile.prefab");
            lib.rampLaunchPuffFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Explosions/Puff_Mobile.prefab");
            lib.coinSparkleFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Explosions/Puff_Mobile.prefab");
            lib.waterSplashFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Water/Splash_Mobile.prefab");

            lib.engineSmokeLoopFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Smoke/Smoke01_Mobile.prefab");
            lib.engineFireLoopFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Fire/Fire01_Mobile.prefab");
            lib.feverFlameLoopFx = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Fire/Flame_Mobile.prefab");

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VFXLibrarySetupEditor] Wired all Polygonal Particles Mobile VFX prefabs into Resources/VFX/VFXLibraryConfig.asset!");
        }
    }
}
#endif
