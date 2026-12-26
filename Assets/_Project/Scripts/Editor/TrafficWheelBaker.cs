using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class TrafficWheelBaker
{
    const string Folder = "Assets/Resources/TrafficWheels";

    [MenuItem("Hijack Highway/Bake distant traffic wheels")]
    public static void Bake()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Resources", "TrafficWheels");

        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources/Vehicles/Traffic", "Assets/Resources/Vehicles/Maps" }))
        {
            var car = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (!car.name.StartsWith("Traffic_") && !car.name.StartsWith("Map_")) continue;
            var model = car.transform.Find("VisualModel");
            var wheels = new List<MeshFilter>();
            foreach (Transform child in model)
                if (child.name.ToLowerInvariant().Contains("wheel") && child.TryGetComponent(out MeshFilter filter))
                    wheels.Add(filter);
            if (wheels.Count < 4) continue;
            var parts = new CombineInstance[2];
            var sources = new CombineInstance[wheels.Count];
            var materials = wheels[0].GetComponent<MeshRenderer>().sharedMaterials;
            for (int slot = 0; slot < 2; slot++)
            {
                for (int i = 0; i < wheels.Count; i++)
                {
                    var wheel = wheels[i];
                    var paint = wheel.GetComponent<MeshRenderer>().sharedMaterials;
                    if (paint.Length != 2 || paint[slot] != materials[slot] || wheel.sharedMesh.subMeshCount != 2)
                        throw new System.InvalidOperationException(car.name + " needs matching wheel materials.");
                    sources[i] = new CombineInstance { mesh = wheel.sharedMesh, subMeshIndex = slot,
                        transform = model.worldToLocalMatrix * wheel.transform.localToWorldMatrix };
                }
                var group = new Mesh();
                group.CombineMeshes(sources);
                if (group.vertexCount == 0) throw new System.InvalidOperationException(car.name);
                parts[slot] = new CombineInstance { mesh = group };
            }
            var result = new Mesh { name = car.name };
            result.CombineMeshes(parts, false, false);
            foreach (var part in parts) Object.DestroyImmediate(part.mesh);
            var path = Folder + "/" + car.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(result, existing);
                Object.DestroyImmediate(result);
            }
            else AssetDatabase.CreateAsset(result, path);
            Debug.Log("[WheelBake] " + car.name + " " + wheels.Count);
        }
        AssetDatabase.SaveAssets();
    }
}
