using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Bakes one single-submesh mesh per civilian traffic model for distant cars.
// Every flat Simple Lit colour becomes one texel of a shared palette, so the
// distant car keeps the same shader, lighting and specular in one draw call.
public static class TrafficFarBaker
{
    const string Folder = "Assets/Resources/TrafficFar";
    const string Simple = "Universal Render Pipeline/Simple Lit";

    [MenuItem("Hijack Highway/Bake distant traffic bodies")]
    public static void Bake()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Resources", "TrafficFar");

        var cars = new List<(GameObject car, Transform model, List<MeshRenderer> parts)>();
        var palette = new List<Material>();
        Material template = null;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources/Vehicles/Traffic", "Assets/Resources/Vehicles/Maps" }))
        {
            var car = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (!car.name.StartsWith("Traffic_") && !car.name.StartsWith("Map_")) continue;
            var model = car.transform.Find("VisualModel");
            var parts = new List<MeshRenderer>();
            bool valid = model != null;
            if (valid)
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is not MeshRenderer mr || !r.TryGetComponent(out MeshFilter f) || !f.sharedMesh ||
                        f.sharedMesh.subMeshCount != r.sharedMaterials.Length) { valid = false; break; }
                    foreach (var m in r.sharedMaterials)
                    {
                        if (!Flat(m, ref template)) { valid = false; break; }
                        if (!palette.Contains(m)) palette.Add(m);
                    }
                    parts.Add(mr);
                }
            if (!valid || parts.Count < 2)
            {
                Debug.LogWarning("[FarBake] skipped " + car.name);
                continue;
            }
            cars.Add((car, model, parts));
        }
        if (template == null || palette.Count == 0) throw new System.InvalidOperationException("No flat traffic materials.");

        var albedo = Store(new Texture2D(palette.Count, 1, TextureFormat.RGBA32, false, false), "Palette");
        var gloss = Store(new Texture2D(palette.Count, 1, TextureFormat.RGBA32, false, false), "Gloss");
        for (int i = 0; i < palette.Count; i++)
        {
            Color b = palette[i].GetColor("_BaseColor");
            Color s = palette[i].GetColor("_SpecColor");
            albedo.SetPixel(i, 0, new Color(b.r, b.g, b.b, 1f));
            // Simple Lit reads smoothness from the specular alpha.
            gloss.SetPixel(i, 0, new Color(s.r, s.g, s.b, palette[i].GetFloat("_Smoothness")));
        }
        foreach (var t in new[] { albedo, gloss })
        {
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.Apply(false, false);
            EditorUtility.SetDirty(t);
        }

        var path = Folder + "/Paint.mat";
        var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!paint) { paint = new Material(template); AssetDatabase.CreateAsset(paint, path); }
        else paint.CopyPropertiesFromMaterial(template);
        paint.name = "Paint";
        paint.SetTexture("_BaseMap", albedo);
        paint.SetColor("_BaseColor", Color.white);
        paint.SetTexture("_SpecGlossMap", gloss);
        paint.SetColor("_SpecColor", Color.white);
        paint.SetFloat("_Smoothness", 1f);
        paint.SetFloat("_SmoothnessSource", 0f);
        paint.DisableKeyword("_SPECULAR_COLOR");
        paint.EnableKeyword("_SPECGLOSSMAP");
        EditorUtility.SetDirty(paint);

        foreach (var (car, model, parts) in cars)
        {
            var mesh = Combine(model, parts, palette);
            mesh.name = car.name;
            var meshPath = Folder + "/" + car.name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing) { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            Debug.Log($"[FarBake] {car.name} parts={parts.Count}");
        }
        AssetDatabase.SaveAssets();
    }

    static bool Flat(Material m, ref Material template)
    {
        if (!m || m.shader.name != Simple || m.GetTexture("_BaseMap") || m.GetTexture("_SpecGlossMap") ||
            m.GetTexture("_BumpMap") || m.GetTexture("_EmissionMap") || m.GetFloat("_Surface") != 0f ||
            m.GetFloat("_AlphaClip") != 0f || m.GetFloat("_SpecularHighlights") != 0f) return false;
        foreach (var k in m.shaderKeywords) if (k != "_SPECULAR_COLOR") return false;
        if (!m.IsKeywordEnabled("_SPECULAR_COLOR")) return false;
        if (template == null) { template = m; return true; }
        return m.renderQueue == template.renderQueue && m.GetFloat("_Cull") == template.GetFloat("_Cull") &&
            m.GetFloat("_ReceiveShadows") == template.GetFloat("_ReceiveShadows");
    }

    static Texture2D Store(Texture2D fresh, string name)
    {
        var path = Folder + "/" + name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing && existing.width == fresh.width && existing.format == fresh.format)
        {
            Object.DestroyImmediate(fresh);
            return existing;
        }
        if (existing) AssetDatabase.DeleteAsset(path);
        fresh.name = name;
        AssetDatabase.CreateAsset(fresh, path);
        return fresh;
    }

    static Mesh Combine(Transform model, List<MeshRenderer> parts, List<Material> palette)
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var indices = new List<int>();
        var remap = new Dictionary<int, int>();
        var sourcePositions = new List<Vector3>();
        var sourceNormals = new List<Vector3>();
        foreach (var part in parts)
        {
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var matrix = model.worldToLocalMatrix * part.transform.localToWorldMatrix;
            var normalMatrix = matrix.inverse.transpose;
            bool mirrored = matrix.determinant < 0f;
            mesh.GetVertices(sourcePositions);
            mesh.GetNormals(sourceNormals);
            if (sourceNormals.Count != sourcePositions.Count)
                throw new System.InvalidOperationException(part.name + " needs normals.");
            var materials = part.sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles)
                    throw new System.InvalidOperationException(part.name + " needs triangles.");
                var uv = new Vector2((palette.IndexOf(materials[s]) + .5f) / palette.Count, .5f);
                remap.Clear();
                var triangles = mesh.GetTriangles(s);
                if (mirrored)
                    for (int t = 0; t < triangles.Length; t += 3)
                        (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
                foreach (int index in triangles)
                {
                    if (!remap.TryGetValue(index, out int mapped))
                    {
                        mapped = positions.Count;
                        remap[index] = mapped;
                        positions.Add(matrix.MultiplyPoint3x4(sourcePositions[index]));
                        normals.Add(normalMatrix.MultiplyVector(sourceNormals[index]).normalized);
                        uvs.Add(uv);
                    }
                    indices.Add(mapped);
                }
            }
        }
        var result = new Mesh
        {
            indexFormat = positions.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
        };
        result.SetVertices(positions);
        result.SetNormals(normals);
        result.SetUVs(0, uvs);
        result.SetTriangles(indices, 0, true);
        return result;
    }
}
