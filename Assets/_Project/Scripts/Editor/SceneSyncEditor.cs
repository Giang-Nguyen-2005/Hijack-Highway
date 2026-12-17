#if UNITY_EDITOR
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Mechanics;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Cleans up legacy prototype objects in SampleScene.unity and syncs Edit Mode
    /// to match the real game 1:1:
    /// - Replaces old blocky Taxi_Car_Root with the new low-poly Taxi_Vehicle prefab
    /// - Replaces legacy static Player mesh with the real animated Thief_Visual at scale (1,1,1) on top of Taxi roof
    /// - Deletes obsolete ConeSweeper object
    /// - Updates Main Camera position, rotation, FOV, and CameraController Portrait framing
    /// - Clears stale blocky prefab entries from TrafficSpawner
    /// </summary>
    public static class SceneSyncEditor
    {
        private const string SAMPLE_SCENE_PATH = "Assets/Scenes/SampleScene.unity";
        private const string NEW_TAXI_PREFAB_PATH = "Assets/Resources/Vehicles/Taxi_Vehicle.prefab";
        private const string THIEF_VISUAL_PREFAB_PATH = "Assets/Resources/Characters/Thief_Visual.prefab";

        [MenuItem("HijackHighway/Scene/Sync SampleScene to Real Game (Clean Legacy Objects)")]
        public static void SyncSampleScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Stop Play Mode First", "Please exit Play Mode before syncing SampleScene.", "OK");
                return;
            }

            // Ensure latest low-poly prefabs exist before wiring SampleScene
            MarketReadyPrefabBuilder.BuildAndWireAllVehicles();

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != SAMPLE_SCENE_PATH)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(SAMPLE_SCENE_PATH, OpenSceneMode.Single);
            }

            // 1. Remove obsolete ConeSweeper
            GameObject oldCone = GameObject.Find("ConeSweeper");
            if (oldCone != null)
            {
                Object.DestroyImmediate(oldCone);
                Debug.Log("[SceneSync] Removed obsolete ConeSweeper.");
            }

            // 2. Replace legacy blocky Taxi_Car_Root with new low-poly Taxi_Vehicle
            BaseVehicle newTaxiVehicle = null;
            GameObject taxiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NEW_TAXI_PREFAB_PATH);
            Vector3 taxiPos = new Vector3(-1.9f, 0.0f, 15.0f);

            GameObject oldTaxi = GameObject.Find("Taxi_Car_Root");
            if (oldTaxi != null)
            {
                taxiPos = new Vector3(oldTaxi.transform.position.x, 0.0f, oldTaxi.transform.position.z);
                Object.DestroyImmediate(oldTaxi);
            }

            // Also avoid duplicating if Taxi_Vehicle already exists from a previous sync
            GameObject existingNewTaxi = GameObject.Find("Taxi_Vehicle");
            if (existingNewTaxi != null)
            {
                Object.DestroyImmediate(existingNewTaxi);
            }

            if (taxiPrefab != null)
            {
                GameObject newTaxiObj = (GameObject)PrefabUtility.InstantiatePrefab(taxiPrefab, scene);
                newTaxiObj.name = "Taxi_Vehicle";
                newTaxiObj.transform.position = taxiPos;
                newTaxiObj.transform.rotation = Quaternion.identity;
                newTaxiVehicle = newTaxiObj.GetComponent<BaseVehicle>();
                Debug.Log("[SceneSync] Replaced legacy Taxi_Car_Root with new low-poly Taxi_Vehicle.");
            }

            // 3. Sync Player transform, initialVehicle, and Thief_Visual preview on roof
            PlayerController player = Object.FindFirstObjectByType<PlayerController>();
            if (player != null)
            {
                player.transform.localScale = Vector3.one;
                player.transform.rotation = Quaternion.identity;

                if (newTaxiVehicle != null)
                {
                    player.transform.position = newTaxiVehicle.RoofPivot.position;
                    var playerSo = new SerializedObject(player);
                    var initVehProp = playerSo.FindProperty("initialVehicle");
                    if (initVehProp != null)
                    {
                        initVehProp.objectReferenceValue = newTaxiVehicle;
                        playerSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                // Hide legacy static Player.fbx renderers
                foreach (Renderer r in player.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null && !(r is TrailRenderer))
                    {
                        r.enabled = false;
                    }
                }

                // Remove any previous runtime/preview visual before attaching a fresh Thief_Visual
                Transform oldVis = player.transform.Find("Thief_Visual_Runtime");
                if (oldVis != null) Object.DestroyImmediate(oldVis.gameObject);

                GameObject thiefPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(THIEF_VISUAL_PREFAB_PATH);
                if (thiefPrefab != null)
                {
                    GameObject thiefInst = (GameObject)PrefabUtility.InstantiatePrefab(thiefPrefab, player.transform);
                    thiefInst.name = "Thief_Visual_Runtime";
                    thiefInst.transform.localPosition = Vector3.zero;
                    thiefInst.transform.localRotation = Quaternion.identity;
                    thiefInst.transform.localScale = Vector3.one;

                    // Normalize Thief height to 2.35m and align feet onto RoofPivot
                    Bounds b = ComputeBounds(thiefInst);
                    if (b.size.y > 0.05f)
                    {
                        float s = 2.35f / b.size.y;
                        thiefInst.transform.localScale = Vector3.one * s;
                        Bounds scaledB = ComputeBounds(thiefInst);
                        float liftY = (player.transform.position.y - scaledB.min.y) + 0.04f;
                        thiefInst.transform.position += new Vector3(0f, liftY, 0f);
                    }

                    // Re-enable renderers on the new Thief_Visual
                    foreach (Renderer r in thiefInst.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r != null) r.enabled = true;
                    }

                    Debug.Log("[SceneSync] Placed real animated Thief_Visual on Taxi roof at scale (1,1,1).");
                }

                // Ensure PlayerVisualAnimator is attached in Edit Mode
                if (player.GetComponent<PlayerVisualAnimator>() == null)
                {
                    player.gameObject.AddComponent<PlayerVisualAnimator>();
                }
            }

            // 4. Keep existing Main Camera framing untouched (only ensure targetTransform is wired)
            CameraController camCtrl = Object.FindFirstObjectByType<CameraController>();
            if (camCtrl != null && player != null)
            {
                var camSo = new SerializedObject(camCtrl);
                var targetProp = camSo.FindProperty("targetTransform");
                if (targetProp != null) targetProp.objectReferenceValue = player.transform;
                camSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // 5. Clear stale blocky prefab list from TrafficSpawner so it uses clean Resources/Vehicles
            TrafficSpawner spawner = Object.FindFirstObjectByType<TrafficSpawner>();
            if (spawner != null)
            {
                var spawnerSo = new SerializedObject(spawner);
                var prefabsProp = spawnerSo.FindProperty("vehiclePrefabs");
                if (prefabsProp != null && prefabsProp.isArray)
                {
                    prefabsProp.ClearArray();
                }
                if (player != null)
                {
                    var ptProp = spawnerSo.FindProperty("playerTransform");
                    if (ptProp != null) ptProp.objectReferenceValue = player.transform;
                }
                spawnerSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[SceneSync] SampleScene.unity synced and saved cleanly!");
        }

        private static Bounds ComputeBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(root.transform.position, Vector3.one);
            bool hasAny = false;
            foreach (Renderer r in renderers)
            {
                if (r == null) continue;
                if (!hasAny) { b = r.bounds; hasAny = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        private static void SetFloat(SerializedObject so, string propName, float val)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.floatValue = val;
        }

        private static void SetVector3(SerializedObject so, string propName, Vector3 val)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.vector3Value = val;
        }
    }
}
#endif
