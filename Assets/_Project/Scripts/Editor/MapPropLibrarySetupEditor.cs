#if UNITY_EDITOR
using System.IO;
using HijackHighway.Data;
using UnityEditor;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Auto-wires real low-poly 3D prop prefabs from SimplePoly City, Rgsdev Traffic,
    /// and Polygonal Particles into Resources/Config/MapPropLibrary.asset so zero runtime
    /// scripts need CreatePrimitive boxes or cylinders!
    /// </summary>
    [InitializeOnLoad]
    public static class MapPropLibrarySetupEditor
    {
        private const string CONFIG_DIR = "Assets/Resources/Config";
        private const string CONFIG_PATH = CONFIG_DIR + "/MapPropLibrary.asset";
        private const string SIMPLEPOLY_PROPS = "Assets/SimplePoly City - Low Poly Assets/Prefab/Props";
        private const string SIMPLEPOLY_ROADS = "Assets/SimplePoly City - Low Poly Assets/Prefab/Roads";
        private const string POLY_FX_ROOT = "Assets/Polygonal Particles/Assets/Prefabs";

        private const string VERSION_KEY = "HijackHighway_MapPropLibraryVersion";
        private const int CURRENT_VERSION = 1;

        static MapPropLibrarySetupEditor()
        {
            EditorApplication.delayCall += AutoSetupIfNeeded;
        }

        private static void AutoSetupIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            int done = EditorPrefs.GetInt(VERSION_KEY, 0);
            var existing = AssetDatabase.LoadAssetAtPath<MapPropLibrarySO>(CONFIG_PATH);
            if (existing == null || existing.trafficBarrierPrefab == null || done < CURRENT_VERSION)
            {
                SetupMapPropLibrary();
                EditorPrefs.SetInt(VERSION_KEY, CURRENT_VERSION);
            }
        }

        [MenuItem("HijackHighway/Map/Setup Real Map Prop Library")]
        public static void SetupMapPropLibrary()
        {
            if (!Directory.Exists(CONFIG_DIR))
            {
                Directory.CreateDirectory(CONFIG_DIR);
                AssetDatabase.Refresh();
            }

            MapPropLibrarySO lib = AssetDatabase.LoadAssetAtPath<MapPropLibrarySO>(CONFIG_PATH);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<MapPropLibrarySO>();
                AssetDatabase.CreateAsset(lib, CONFIG_PATH);
            }

            lib.overheadSignalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SIMPLEPOLY_PROPS}/Props_Traffic Signal_big.prefab");
            lib.trafficConePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SIMPLEPOLY_PROPS}/Props_Traffic cone.prefab");
            lib.trafficBarrierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SIMPLEPOLY_PROPS}/Props_Traffic Control Barrier Fence.prefab");
            lib.bridgeFencePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SIMPLEPOLY_PROPS}/Props_Fence.prefab");
            lib.streetLightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SIMPLEPOLY_PROPS}/Props_Street Light.prefab");
            lib.roadConcreteTilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SIMPLEPOLY_ROADS}/Road Concrete Tile Small.prefab");

            lib.rushTruckPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Vehicles/Rgsdev_LowPoly/Truck/Truck.fbx");

            lib.powerupAuraVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Environment/Fireflies_Mobile.prefab");
            lib.cannonFireballVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Fire/FireBall_Mobile.prefab");
            lib.waterCannonVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{POLY_FX_ROOT}/Water/Splash_Mobile.prefab");

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MapPropLibrarySetupEditor] Wired all real SimplePoly City, Truck, and Polygonal Particles prefabs into Resources/Config/MapPropLibrary.asset!");
        }
    }
}
#endif
