#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using HijackHighway.Data;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Gameplay.Vehicles.Subclasses;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Editor Automation Pipeline that builds all Mobile-Optimized Low-Poly Vehicle Prefabs
    /// from Rgsdev_LowPoly (CC0) and Awb_MobileCars (1-Atlas), normalizes them to true 1:1 lane scale,
    /// disables expensive realtime shadow casting, and wires them into Resources/Data VehicleDataSO assets
    /// with Hybrid Unlock Tiers (StarterFree, CivilianTraffic, RodeoCapture, ShopExclusive).
    /// </summary>
    [InitializeOnLoad]
    public static class MarketReadyPrefabBuilder
    {
        private const string RESOURCES_VEHICLES_DIR = "Assets/Resources/Vehicles";
        private const string TRAFFIC_VEHICLES_DIR = "Assets/Resources/Vehicles/Traffic";
        private const string RESOURCES_DATA_DIR = "Assets/Resources/Data";
        private const string RGSDEV_DIR = "Assets/Art/Models/Vehicles/Rgsdev_LowPoly";
        private const string AWB_DIR = "Assets/Art/Models/Vehicles/Awb_MobileCars/Models";
        private const string SMOKE_PREFAB_PATH = "Assets/Polygonal Particles/Assets/Prefabs/Smoke/Smoke03_Mobile.prefab";
        private const string PREFAB_VERSION_KEY = "HijackHighway_VehiclePrefabVersion";
        private const int CURRENT_PREFAB_VERSION = 6;

        static MarketReadyPrefabBuilder()
        {
            EditorApplication.delayCall += AutoBuildIfMissing;
        }

        private static void AutoBuildIfMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var taxiData = AssetDatabase.LoadAssetAtPath<VehicleDataSO>($"{RESOURCES_DATA_DIR}/Taxi_Data.asset");
            int builtVersion = EditorPrefs.GetInt(PREFAB_VERSION_KEY, 0);
            if ((taxiData != null && taxiData.VehiclePrefab == null) || builtVersion < CURRENT_PREFAB_VERSION)
            {
                BuildAndWireAllVehicles();
                EditorPrefs.SetInt(PREFAB_VERSION_KEY, CURRENT_PREFAB_VERSION);
            }
        }

        [MenuItem("HijackHighway/Vehicles/2. Build Low-Poly Fleet & Wire Hybrid Shop")]
        public static void BuildAndWireAllVehicles()
        {
            CleanupAnyOrphanBuilderClonesInScene();

            // Ensure URP Simple Lit materials are fixed first so zero vehicles appear pink
            VehiclePackPreviewEditor.FixMaterialsOnly();

            if (!Directory.Exists(RESOURCES_VEHICLES_DIR)) Directory.CreateDirectory(RESOURCES_VEHICLES_DIR);
            if (!Directory.Exists(TRAFFIC_VEHICLES_DIR)) Directory.CreateDirectory(TRAFFIC_VEHICLES_DIR);
            if (!Directory.Exists(RESOURCES_DATA_DIR)) Directory.CreateDirectory(RESOURCES_DATA_DIR);
            AssetDatabase.Refresh();

            // ================= 1. STARTER VEHICLE (FREE) =================
            GameObject taxiPrefab = CreateConfiguredVehiclePrefab<TaxiVehicle>(
                $"{RGSDEV_DIR}/Taxi/Taxi.fbx",
                $"{RESOURCES_VEHICLES_DIR}/Taxi_Vehicle.prefab",
                speed: 18f, steer: 14.5f, fuelSeconds: 12f, targetWidth: 2.15f);
            EnsureAndWireDataAsset(
                $"{RESOURCES_DATA_DIR}/Taxi_Data.asset", "Taxi",
                VehicleUnlockTier.StarterFree, unlockCoins: 0, captureHoldSeconds: 0f,
                18f, 14.5f, 12f, "RUSH FARE", taxiPrefab);

            // ================= 2. RODEO CAPTURE VEHICLES (NEW! ON ROAD 180m+, HOLD 4.5s OR BUY EARLY) =================
            GameObject policePrefab = CreateConfiguredVehiclePrefab<PoliceCar>(
                $"{RGSDEV_DIR}/Police Sedan/Police Sedan.fbx",
                $"{RESOURCES_VEHICLES_DIR}/PoliceCar_Vehicle.prefab",
                speed: 22f, steer: 14.5f, fuelSeconds: 9.5f, targetWidth: 2.18f);
            EnsureAndWireDataAsset(
                $"{RESOURCES_DATA_DIR}/PoliceCar_Data.asset", "Police Car",
                VehicleUnlockTier.RodeoCapture, unlockCoins: 3300, captureHoldSeconds: 4.5f,
                22f, 14.5f, 9.5f, "Siren Clear", policePrefab);

            GameObject rescuePrefab = CreateConfiguredVehiclePrefab<IceCreamTruck>(
                $"{RGSDEV_DIR}/Ambulance/Ambulance.fbx",
                $"{RESOURCES_VEHICLES_DIR}/IceCreamTruck_Vehicle.prefab",
                speed: 17.5f, steer: 13.5f, fuelSeconds: 12.5f, targetWidth: 2.25f);
            EnsureAndWireDataAsset(
                $"{RESOURCES_DATA_DIR}/IceCreamTruck_Data.asset", "Rescue Van",
                VehicleUnlockTier.RodeoCapture, unlockCoins: 10500, captureHoldSeconds: 4.5f,
                17.5f, 13.5f, 12.5f, "Coin Magnet + Bonus", rescuePrefab);

            // ================= 3. SHOP EXCLUSIVE VEHICLES (PREMIUM SKILLS) =================
            GameObject monsterPrefab = CreateConfiguredVehiclePrefab<Steamroller>(
                $"{RGSDEV_DIR}/Monster Truck/Monster Truck.fbx",
                $"{RESOURCES_VEHICLES_DIR}/Steamroller_Vehicle.prefab",
                speed: 16.5f, steer: 12.0f, fuelSeconds: 13.5f, targetWidth: 2.45f);
            EnsureAndWireDataAsset(
                $"{RESOURCES_DATA_DIR}/Steamroller_Data.asset", "Monster Truck",
                VehicleUnlockTier.ShopExclusive, unlockCoins: 36000, captureHoldSeconds: 0f,
                16.5f, 12.0f, 13.5f, "Crush Obstacles", monsterPrefab);

            GameObject firePrefab = CreateConfiguredVehiclePrefab<FireTruckVehicle>(
                $"{RGSDEV_DIR}/Firetruck/Firetruck.fbx",
                $"{RESOURCES_VEHICLES_DIR}/FireTruck_Vehicle.prefab",
                speed: 18.5f, steer: 12.5f, fuelSeconds: 13f, targetWidth: 2.40f);
            EnsureAndWireDataAsset(
                $"{RESOURCES_DATA_DIR}/FireTruck_Data.asset", "Fire Truck",
                VehicleUnlockTier.ShopExclusive, unlockCoins: 59000, captureHoldSeconds: 0f,
                18.5f, 12.5f, 13f, "Hydro Cannon + Refuel", firePrefab);

            GameObject sportsPrefab = CreateConfiguredVehiclePrefab<SportsCarVehicle>(
                $"{RGSDEV_DIR}/Sports/Sports.fbx",
                $"{RESOURCES_VEHICLES_DIR}/SportsBolid_Vehicle.prefab",
                speed: 24f, steer: 15.5f, fuelSeconds: 9f, targetWidth: 2.15f);
            EnsureAndWireDataAsset(
                $"{RESOURCES_DATA_DIR}/SportsCar_Data.asset", "Hyper Bolid",
                VehicleUnlockTier.ShopExclusive, unlockCoins: 79000, captureHoldSeconds: 0f,
                24f, 15.5f, 9f, "Hyper Nitro + 2x Coins", sportsPrefab);

            GameObject vipPrefab = CreateConfiguredVehiclePrefab<VipGoldVehicle>(
                $"{RGSDEV_DIR}/Limousine/Limousine.fbx",
                $"{RESOURCES_VEHICLES_DIR}/VipLimo_Vehicle.prefab",
                speed: 19.5f, steer: 12.5f, fuelSeconds: 15f, targetWidth: 2.20f);
            EnsureAndWireDataAsset(
                $"{RESOURCES_DATA_DIR}/VipLimo_Data.asset", "VIP Limo",
                VehicleUnlockTier.ShopExclusive, unlockCoins: 103000, captureHoldSeconds: 0f,
                19.5f, 12.5f, 15f, "Money Printer + Magnet", vipPrefab);

            GameObject militaryPrefab = CreateConfiguredVehiclePrefab<TankVehicle>(
                $"{AWB_DIR}/Military Vehicle_3.fbx",
                $"{RESOURCES_VEHICLES_DIR}/BattleTank_Vehicle.prefab",
                speed: 17f, steer: 11.5f, fuelSeconds: 14.5f, targetWidth: 2.38f);
            EnsureAndWireDataAsset(
                $"{RESOURCES_DATA_DIR}/BattleTank_Data.asset", "Armored Military",
                VehicleUnlockTier.ShopExclusive, unlockCoins: 128000, captureHoldSeconds: 0f,
                17f, 11.5f, 14.5f, "Armor + Cannon Blast", militaryPrefab);

            // ================= 4. CIVILIAN TRAFFIC FLEET (FREE ON ROAD, NOT IN SHOP) =================
            CreateConfiguredVehiclePrefab<BaseVehicle>(
                $"{RGSDEV_DIR}/Sedan/Sedan.fbx",
                $"{TRAFFIC_VEHICLES_DIR}/Traffic_Sedan.prefab",
                speed: 18f, steer: 14.5f, fuelSeconds: 11f, targetWidth: 2.12f);

            CreateConfiguredVehiclePrefab<BaseVehicle>(
                $"{RGSDEV_DIR}/Hatchback/Hatchback.fbx",
                $"{TRAFFIC_VEHICLES_DIR}/Traffic_Hatchback.prefab",
                speed: 18.5f, steer: 15.0f, fuelSeconds: 10.5f, targetWidth: 2.05f);

            CreateConfiguredVehiclePrefab<BaseVehicle>(
                $"{RGSDEV_DIR}/SUV/SUV.fbx",
                $"{TRAFFIC_VEHICLES_DIR}/Traffic_SUV.prefab",
                speed: 17.5f, steer: 13.5f, fuelSeconds: 12.5f, targetWidth: 2.22f);

            CreateConfiguredVehiclePrefab<BaseVehicle>(
                $"{RGSDEV_DIR}/Pickup/Pickup.fbx",
                $"{TRAFFIC_VEHICLES_DIR}/Traffic_Pickup.prefab",
                speed: 17.5f, steer: 13.5f, fuelSeconds: 12f, targetWidth: 2.20f);

            CreateConfiguredVehiclePrefab<BaseVehicle>(
                $"{RGSDEV_DIR}/Van/Van.fbx",
                $"{TRAFFIC_VEHICLES_DIR}/Traffic_Van.prefab",
                speed: 16.5f, steer: 13.0f, fuelSeconds: 13f, targetWidth: 2.22f);

            CreateConfiguredVehiclePrefab<BaseVehicle>(
                $"{RGSDEV_DIR}/Bus/Bus.fbx",
                $"{TRAFFIC_VEHICLES_DIR}/Traffic_Bus.prefab",
                speed: 15.5f, steer: 11.5f, fuelSeconds: 14f, targetWidth: 2.38f);

            CreateConfiguredVehiclePrefab<BaseVehicle>(
                $"{RGSDEV_DIR}/Truck/Truck.fbx",
                $"{TRAFFIC_VEHICLES_DIR}/Traffic_Truck.prefab",
                speed: 15.5f, steer: 11.5f, fuelSeconds: 14f, targetWidth: 2.38f);

            // Remove old blocky sedan prefab if present so it never spawns in traffic
            string legacyRedSedan = $"{RESOURCES_VEHICLES_DIR}/RedSedan_Vehicle.prefab";
            if (File.Exists(legacyRedSedan))
            {
                AssetDatabase.DeleteAsset(legacyRedSedan);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MarketReadyPrefabBuilder] Built & wired 8 Playable Vehicles (Starter + Rodeo Capture + Shop Exclusive) + 7 Civilian Low-Poly Traffic Vehicles!");
        }

        private static void CleanupAnyOrphanBuilderClonesInScene()
        {
            string[] tempNames =
            {
                "Taxi_Vehicle",
                "PoliceCar_Vehicle",
                "IceCreamTruck_Vehicle",
                "Steamroller_Vehicle",
                "SportsBolid_Vehicle",
                "FireTruck_Vehicle",
                "VipLimo_Vehicle",
                "BattleTank_Vehicle",
                "RedSedan_Vehicle"
            };

            foreach (string tempName in tempNames)
            {
                GameObject stray = GameObject.Find(tempName);
                if (stray != null && stray.GetComponent<BaseVehicle>() == null)
                {
                    Object.DestroyImmediate(stray);
                }
            }
        }

        /// <summary>
        /// Where the rider stands: forward of the middle and up, in metres of the finished prefab, measured on the mesh.
        /// The top of the bounds over the middle of the car is no roof on a truck (its bed), and too high under a sign, a light bar, roof rails or a ladder.
        /// </summary>
        private static readonly Dictionary<string, Vector2> RoofStands = new Dictionary<string, Vector2>
        {
            { "Military Vehicle_3", new Vector2(-0.3f, 1.93f) }, { "Firetruck", new Vector2(0f, 2.38f) }, { "Ambulance", new Vector2(-0.3f, 2.3f) }, { "Roadster", new Vector2(-1.4f, 1.05f) },
            { "Truck with trailer", new Vector2(0f, 2.88f) }, { "Muscle", new Vector2(-0.12f, 1.5f) }, { "Muscle 2", new Vector2(-0.12f, 1.5f) }, { "Police Sedan", new Vector2(-0.52f, 1.58f) },
            { "Sports", new Vector2(-0.14f, 1.46f) }, { "Monster Truck", new Vector2(0.12f, 1.81f) }, { "Taxi", new Vector2(-0.32f, 1.56f) }, { "Bus", new Vector2(0f, 2.69f) },
            { "Hatchback", new Vector2(-0.3f, 1.48f) }, { "Pickup", new Vector2(-0.05f, 1.75f) }, { "Sedan", new Vector2(-0.3f, 1.53f) }, { "SUV", new Vector2(-0.3f, 1.66f) },
            { "Truck", new Vector2(1f, 2.26f) }, { "Van", new Vector2(-0.15f, 2.16f) }, { "Limousine", new Vector2(0f, 1.59f) }
        };

        internal static GameObject CreateConfiguredVehiclePrefab<TVehicle>(
            string sourceModelPath,
            string outputPrefabPath,
            float speed,
            float steer,
            float fuelSeconds,
            float targetWidth) where TVehicle : BaseVehicle
        {
            GameObject artSource = AssetDatabase.LoadAssetAtPath<GameObject>(sourceModelPath);
            if (artSource == null)
            {
                Debug.LogWarning($"[MarketReadyPrefabBuilder] Source model missing at: {sourceModelPath}");
                return null;
            }

            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(outputPrefabPath));
            try
            {
                root.layer = 6; // Vehicle layer
                root.transform.position = Vector3.zero;
                root.transform.rotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                // Instantiate clean low-poly visual mesh as child
                GameObject visual = Object.Instantiate(artSource, root.transform);
                visual.name = "VisualModel";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                // Mobile optimization: disable heavy realtime shadow casting on traffic meshes
                Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
                foreach (Renderer r in renderers)
                {
                    if (r == null) continue;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = true;
                }

                // Measure raw mesh bounds
                Bounds rawBounds = ComputeCombinedBounds(renderers);
                if (rawBounds.size.x > rawBounds.size.z * 1.15f)
                {
                    // Rotate so vehicle length always aligns along +Z
                    visual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    rawBounds = ComputeCombinedBounds(renderers);
                }

                // Normalize scale to exact realistic lane width (e.g. ~2.15m inside 3.8m lane)
                float scaleFactor = rawBounds.size.x > 0.05f ? (targetWidth / rawBounds.size.x) : 1.0f;
                visual.transform.localScale = Vector3.one * scaleFactor;

                // Re-measure normalized bounds and center bottom-middle at (0, 0, 0)
                Bounds normBounds = ComputeCombinedBounds(renderers);
                visual.transform.localPosition = new Vector3(
                    -normBounds.center.x,
                    -normBounds.min.y,
                    -normBounds.center.z);

                Bounds finalBounds = ComputeCombinedBounds(renderers);

                // BoxCollider sized cleanly to vehicle body
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.center = finalBounds.center;
                box.size = finalBounds.size;

                // Kinematic Rigidbody
                Rigidbody rb = root.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;

                // RoofPivot on the roof the rider stands on
                GameObject roofObj = new GameObject("RoofPivot");
                roofObj.transform.SetParent(root.transform, false);
                bool measured = RoofStands.TryGetValue(Path.GetFileNameWithoutExtension(sourceModelPath), out Vector2 stand);
                roofObj.transform.localPosition = measured
                    ? new Vector3(0f, stand.y, stand.x)
                    : new Vector3(0f, finalBounds.max.y + 0.04f, 0f);

                // Keep vehicle prefabs clean and smoke-free (overheat smoke is handled cleanly by EffectManager)
                ParticleSystem smokePs = null;

                // Add Vehicle Component & Rage Controller
                TVehicle vehicleComp = root.AddComponent<TVehicle>();
                root.AddComponent<VehicleRageController>();
                vehicleComp.ConfigureStats(speed, steer, fuelSeconds);

                var so = new SerializedObject(vehicleComp);
                var roofProp = so.FindProperty("roofPivot");
                if (roofProp != null) roofProp.objectReferenceValue = roofObj.transform;
                var visualProp = so.FindProperty("visualModelTransform");
                if (visualProp != null) visualProp.objectReferenceValue = visual.transform;
                if (smokePs != null)
                {
                    var dustProp = so.FindProperty("wheelDustParticle");
                    if (dustProp != null) dustProp.objectReferenceValue = smokePs;
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                return PrefabUtility.SaveAsPrefabAsset(root, outputPrefabPath);
            }
            finally
            {
                if (root != null)
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        private static Bounds ComputeCombinedBounds(Renderer[] renderers)
        {
            Bounds b = new Bounds(Vector3.up * 0.85f, new Vector3(2.15f, 1.7f, 4.4f));
            bool hasAny = false;
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                if (!hasAny)
                {
                    b = r.bounds;
                    hasAny = true;
                }
                else
                {
                    b.Encapsulate(r.bounds);
                }
            }
            return b;
        }

        internal static void EnsureAndWireDataAsset(
            string dataAssetPath,
            string displayName,
            VehicleUnlockTier tier,
            int unlockCoins,
            float captureHoldSeconds,
            float baseSpeed,
            float steerSensitivity,
            float fuelSeconds,
            string skillName,
            GameObject vehiclePrefab)
        {
            if (!Directory.Exists(RESOURCES_DATA_DIR)) Directory.CreateDirectory(RESOURCES_DATA_DIR);

            var dataAsset = AssetDatabase.LoadAssetAtPath<VehicleDataSO>(dataAssetPath);
            if (dataAsset == null)
            {
                dataAsset = ScriptableObject.CreateInstance<VehicleDataSO>();
                AssetDatabase.CreateAsset(dataAsset, dataAssetPath);
            }

            var so = new SerializedObject(dataAsset);
            SetPropString(so, "vehicleName", displayName);
            SetPropEnum(so, "unlockTier", (int)tier);
            SetPropInt(so, "unlockPriceCoins", unlockCoins);
            SetPropFloat(so, "captureHoldSeconds", captureHoldSeconds);
            SetPropFloat(so, "baseSpeed", baseSpeed);
            SetPropFloat(so, "steerSensitivity", steerSensitivity);
            SetPropFloat(so, "maxFuelDurationSeconds", fuelSeconds);
            SetPropString(so, "skillName", skillName);
            if (vehiclePrefab != null)
            {
                var prefabProp = so.FindProperty("vehiclePrefab");
                if (prefabProp != null) prefabProp.objectReferenceValue = vehiclePrefab;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(dataAsset);
        }

        private static void SetPropString(SerializedObject so, string name, string val)
        {
            var p = so.FindProperty(name);
            if (p != null) p.stringValue = val;
        }

        private static void SetPropInt(SerializedObject so, string name, int val)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = val;
        }

        private static void SetPropEnum(SerializedObject so, string name, int enumIndex)
        {
            var p = so.FindProperty(name);
            if (p != null) p.enumValueIndex = enumIndex;
        }

        private static void SetPropFloat(SerializedObject so, string name, float val)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = val;
        }
    }
}
#endif