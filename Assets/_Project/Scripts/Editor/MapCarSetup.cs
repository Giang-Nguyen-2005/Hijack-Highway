#if UNITY_EDITOR
using HijackHighway.Data;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Gameplay.Vehicles.Subclasses;
using UnityEditor;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// The seven cars that belong to one map (CarHunt.Local): four of the Rgsdev pack and three from Tools/Blender/map_cars.py.
    /// Builds Resources/Vehicles/Maps/Map_*.prefab and their garage data, then bakes the meshes for distant cars again.
    /// </summary>
    internal static class MapCarSetup
    {
        private const string Pack = "Assets/Art/Models/Vehicles/Rgsdev_LowPoly/", Own = "Assets/Art/Models/Vehicles/MapCars/",
            Prefabs = "Assets/Resources/Vehicles/Maps", Data = "Assets/Resources/Data/";

        [MenuItem("Hijack Highway/Build Map Cars")]
        internal static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Prefabs)) AssetDatabase.CreateFolder("Assets/Resources/Vehicles", "Maps");
            foreach (string name in new[] { "Ramen Truck", "Snowcat", "Dune Buggy" }) Paint(Own + name + ".fbx");

            // speed, steering, fuel, width in metres, price, name of the skill
            Car<SportsCarVehicle>(Pack + "Muscle/Muscle.fbx", "Street Muscle", 21.5f, 13.5f, 9.5f, 2.18f, 42000, "V8 BURST");
            Car<TaxiVehicle>(Pack + "Roadster/Roadster.fbx", "Beach Roadster", 21f, 15f, 10f, 2.15f, 15000, "HOLIDAY PAY", new Vector2(1.679f, 1.207f));
            Car<SportsCarVehicle>(Pack + "Muscle 2/Muscle 2.fbx", "Stripe Racer", 23f, 15f, 9f, 2.18f, 64000, "");
            Car<Steamroller>(Pack + "Truck with trailer/Truck with trailer.fbx", "Cargo Hauler", 16f, 11.5f, 15f, 2.42f, 62000, "FULL LOAD");
            Car<TaxiVehicle>(Own + "Ramen Truck.fbx", "Ramen Truck", 17.5f, 13.5f, 13f, 2.6f, 28000, "RUSH ORDER", new Vector2(.5f, 2.885f), 2.2f);
            Car<Steamroller>(Own + "Snowcat.fbx", "Snowcat", 16.5f, 12f, 14f, 2.6f, 48000, "SNOW PLOUGH", new Vector2(-.44f, 2.72f), 2.4f);
            Car<SportsCarVehicle>(Own + "Dune Buggy.fbx", "Dune Buggy", 22f, 15.5f, 9.5f, 2.5f, 72000, "DUNE DASH", new Vector2(.2f, 2.51f), 2.3f);
            AssetDatabase.SaveAssets();
            TrafficWheelBaker.Bake();
            TrafficFarBaker.Bake();
        }

        /// The models carry the material names of the pack, so they get its materials.
        private static void Paint(string path)
        {
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) { Debug.LogError(path + " is missing."); return; }
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.importAnimation = importer.importCameras = importer.importLights = false;
            foreach (var part in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (part is not Material m) continue;
                var paint = AssetDatabase.LoadAssetAtPath<Material>(Pack + "Materials/Rgs_" + m.name.Replace(' ', '_') + ".mat");
                if (paint) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), paint);
                else Debug.LogError(path + " has no paint for " + m.name);
            }
            importer.SaveAndReimport();
        }

        /// stand: where the rider stands, in the units of the model (towards the tail, up). hull: width of the body without roof and mirrors.
        private static void Car<T>(string model, string name, float speed, float steer, float fuel, float width, int price, string skill,
            Vector2? stand = null, float hull = 0f) where T : BaseVehicle
        {
            string path = Prefabs + "/Map_" + name.Replace(" ", "") + ".prefab";
            if (!MarketReadyPrefabBuilder.CreateConfiguredVehiclePrefab<T>(model, path, speed, steer, fuel, width)) return;
            var car = PrefabUtility.LoadPrefabContents(path);
            var body = car.transform.Find("VisualModel");
            var box = car.GetComponent<BoxCollider>();
            if (stand is { } at)
            {
                // The model sits with the middle of its bounds over the origin of the prefab.
                float scale = body.localScale.x;
                var roof = body.localPosition + scale * new Vector3(0f, at.y, -at.x);
                car.transform.Find("RoofPivot").localPosition = new Vector3(0f, roof.y + .03f, roof.z);
                if (at.y > 1.5f)                    // lamps, flags and a bowl of noodles are no part of the hull
                {
                    box.size = new Vector3(hull, roof.y, box.size.z);
                    box.center = new Vector3(0f, roof.y * .5f, box.center.z);
                }
            }
            var data = new SerializedObject(car.GetComponent<BaseVehicle>());
            data.FindProperty("skillDisplayName").stringValue = skill;
            data.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[MapCar] {name} box {box.size} roof {car.transform.Find("RoofPivot").localPosition} scale {body.localScale.x:0.000}");
            var prefab = PrefabUtility.SaveAsPrefabAsset(car, path);
            PrefabUtility.UnloadPrefabContents(car);
            MarketReadyPrefabBuilder.EnsureAndWireDataAsset(Data + name.Replace(" ", "") + "_Data.asset", name, VehicleUnlockTier.ShopExclusive, price, 0f,
                speed, steer, fuel, prefab.GetComponent<BaseVehicle>().SkillDisplayName, prefab);
        }
    }
}
#endif
