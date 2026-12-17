using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Fixes URP Simple Lit materials (GPU Instancing, no pink shaders) for both
    /// Rgsdev_LowPoly and Awb_MobileCars packs, and builds a side-by-side preview scene
    /// displaying every vehicle with its triangle count next to the Thief character.
    /// </summary>
    public static class VehiclePackPreviewEditor
    {
        private const string RgsdevRoot = "Assets/Art/Models/Vehicles/Rgsdev_LowPoly";
        private const string AwbRoot = "Assets/Art/Models/Vehicles/Awb_MobileCars";
        private const string AwbTexPath = "Assets/Art/Models/Vehicles/Awb_MobileCars/Texture/Color.png";
        private const string AwbMatDir = "Assets/Art/Models/Vehicles/Awb_MobileCars/Materials";
        private const string AwbMatPath = "Assets/Art/Models/Vehicles/Awb_MobileCars/Materials/Awb_Color_URP.mat";
        private const string RgsdevMatDir = "Assets/Art/Models/Vehicles/Rgsdev_LowPoly/Materials";
        private const string PreviewScenePath = "Assets/_Project/Scenes/VehiclePackPreview.unity";
        private const string ThiefPrefabPath = "Assets/Resources/Characters/Thief_Visual.prefab";

        [MenuItem("HijackHighway/Vehicles/1. Fix URP Materials & Open Preview Scene")]
        public static void FixMaterialsAndBuildPreviewScene()
        {
            FixAwbMaterials();
            FixRgsdevMaterials();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            BuildAndOpenPreviewScene();
        }

        [MenuItem("HijackHighway/Vehicles/Fix URP Materials Only (No Scene Switch)")]
        public static void FixMaterialsOnly()
        {
            FixAwbMaterials();
            FixRgsdevMaterials();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VehiclePackPreview] Fixed URP Simple Lit materials for Rgsdev_LowPoly and Awb_MobileCars.");
        }

        private static Shader FindUrpSimpleLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            return s;
        }

        private static void FixAwbMaterials()
        {
            if (!Directory.Exists(AwbRoot)) return;
            if (!Directory.Exists(AwbMatDir)) Directory.CreateDirectory(AwbMatDir);

            // Configure Color.png as crisp low-poly palette texture (no blur/compression artifacts)
            TextureImporter texImporter = AssetImporter.GetAtPath(AwbTexPath) as TextureImporter;
            if (texImporter != null)
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.filterMode = FilterMode.Point;
                texImporter.mipmapEnabled = false;
                texImporter.maxTextureSize = 512;
                texImporter.SaveAndReimport();
            }

            Texture2D colorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AwbTexPath);
            Material awbMat = AssetDatabase.LoadAssetAtPath<Material>(AwbMatPath);
            Shader urpShader = FindUrpSimpleLitShader();

            if (awbMat == null)
            {
                awbMat = new Material(urpShader);
                awbMat.name = "Awb_Color_URP";
                AssetDatabase.CreateAsset(awbMat, AwbMatPath);
            }
            else if (awbMat.shader != urpShader)
            {
                awbMat.shader = urpShader;
            }

            if (colorTex != null)
            {
                if (awbMat.HasProperty("_BaseMap")) awbMat.SetTexture("_BaseMap", colorTex);
                if (awbMat.HasProperty("_MainTex")) awbMat.SetTexture("_MainTex", colorTex);
            }
            if (awbMat.HasProperty("_BaseColor")) awbMat.SetColor("_BaseColor", Color.white);
            if (awbMat.HasProperty("_Smoothness")) awbMat.SetFloat("_Smoothness", 0.22f);
            if (awbMat.HasProperty("_SpecularHighlights")) awbMat.SetFloat("_SpecularHighlights", 0f);
            awbMat.enableInstancing = true;
            EditorUtility.SetDirty(awbMat);

            // Remap all Awb FBX materials to Awb_Color_URP
            string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { AwbRoot });
            foreach (string guid in fbxGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.isReadable = false;
                importer.importAnimation = false;
                importer.importCameras = false;
                importer.importLights = false;

                // Remap every embedded material name on this FBX to our single URP palette material
                Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
                bool changed = false;
                foreach (Object sub in subAssets)
                {
                    if (sub is Material subMat)
                    {
                        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), subMat.name);
                        importer.AddRemap(id, awbMat);
                        changed = true;
                    }
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        private static void FixRgsdevMaterials()
        {
            if (!Directory.Exists(RgsdevRoot)) return;
            if (!Directory.Exists(RgsdevMatDir)) Directory.CreateDirectory(RgsdevMatDir);

            Shader urpShader = FindUrpSimpleLitShader();
            string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { RgsdevRoot });

            foreach (string guid in fbxGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;

                bool needsReimport = false;
                if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                    needsReimport = true;
                }
                if (importer.importAnimation || importer.importCameras || importer.importLights)
                {
                    importer.importAnimation = false;
                    importer.importCameras = false;
                    importer.importLights = false;
                    needsReimport = true;
                }
                if (needsReimport)
                {
                    importer.SaveAndReimport();
                }

                // Extract shared materials once into Rgsdev_LowPoly/Materials so we can enforce URP Simple Lit + GPU Instancing
                Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
                bool remapped = false;
                foreach (Object sub in subAssets)
                {
                    if (sub is Material subMat)
                    {
                        string safeName = MakeSafeFileName(subMat.name);
                        string matPath = $"{RgsdevMatDir}/Rgs_{safeName}.mat";
                        Material sharedMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (sharedMat == null)
                        {
                            Color baseColor = ExtractColor(subMat);
                            sharedMat = new Material(urpShader);
                            sharedMat.name = $"Rgs_{safeName}";
                            if (sharedMat.HasProperty("_BaseColor")) sharedMat.SetColor("_BaseColor", baseColor);
                            if (sharedMat.HasProperty("_Color")) sharedMat.SetColor("_Color", baseColor);
                            if (sharedMat.HasProperty("_Smoothness")) sharedMat.SetFloat("_Smoothness", 0.25f);
                            if (sharedMat.HasProperty("_SpecularHighlights")) sharedMat.SetFloat("_SpecularHighlights", 0f);
                            sharedMat.enableInstancing = true;
                            AssetDatabase.CreateAsset(sharedMat, matPath);
                        }

                        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), subMat.name);
                        importer.AddRemap(id, sharedMat);
                        remapped = true;
                    }
                }

                if (remapped)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        private static Color ExtractColor(Material mat)
        {
            if (mat == null) return Color.gray;
            if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
            if (mat.HasProperty("_Color")) return mat.GetColor("_Color");
            return Color.gray;
        }

        private static string MakeSafeFileName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Default";
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                raw = raw.Replace(c, '_');
            }
            return raw.Replace(' ', '_').Replace('.', '_');
        }

        private static void BuildAndOpenPreviewScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Configure Camera for clean showroom overview
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = new Vector3(0f, 14f, -18f);
                cam.transform.rotation = Quaternion.Euler(28f, 0f, 0f);
                cam.backgroundColor = new Color(0.16f, 0.19f, 0.25f, 1f);
                cam.clearFlags = CameraClearFlags.SolidColor;
            }

            // Ground plane for visual scale reference
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Showroom_Floor";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(8f, 1f, 8f);
            Shader urpShader = FindUrpSimpleLitShader();
            Renderer groundRenderer = ground.GetComponent<Renderer>();
            if (groundRenderer != null && urpShader != null)
            {
                Material floorMat = new Material(urpShader);
                if (floorMat.HasProperty("_BaseColor")) floorMat.SetColor("_BaseColor", new Color(0.24f, 0.27f, 0.32f, 1f));
                groundRenderer.sharedMaterial = floorMat;
            }

            // Spawn Thief reference character at center (X = 0, Z = -2)
            GameObject thiefPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ThiefPrefabPath);
            if (thiefPrefab != null)
            {
                GameObject thief = (GameObject)PrefabUtility.InstantiatePrefab(thiefPrefab);
                thief.name = "REF_Thief_Character";
                thief.transform.position = new Vector3(0f, 0f, -2f);
                CreateLabel(thief.transform, "THIEF (Ref)", new Vector3(0f, 2.5f, 0f), Color.cyan);
            }

            // Left Section: Rgsdev_LowPoly (21 cars)
            GameObject rgsGroup = new GameObject("PACK_1_Rgsdev_LowPoly (21 Cars - CC0)");
            CreateLabel(rgsGroup.transform, "PACK 1: RGSDEV (21 CARS - CC0)", new Vector3(-16f, 4.5f, -3f), new Color(1f, 0.85f, 0.25f), 0.35f);
            SpawnPackGrid(RgsdevRoot, rgsGroup.transform, startX: -6f, dirX: -1f, cols: 4, spacingX: 6.5f, spacingZ: 8.5f);

            // Right Section: Awb_MobileCars (10 cars)
            GameObject awbGroup = new GameObject("PACK_2_Awb_MobileCars (10 Cars - 1 Atlas)");
            CreateLabel(awbGroup.transform, "PACK 2: AWB MOBILE (10 CARS - 1 ATLAS)", new Vector3(14f, 4.5f, -3f), new Color(0.45f, 1f, 0.6f), 0.35f);
            SpawnPackGrid(AwbRoot, awbGroup.transform, startX: 6f, dirX: 1f, cols: 3, spacingX: 6.5f, spacingZ: 8.5f);

            string sceneDir = Path.GetDirectoryName(PreviewScenePath);
            if (!string.IsNullOrEmpty(sceneDir) && !Directory.Exists(sceneDir))
            {
                Directory.CreateDirectory(sceneDir);
            }

            EditorSceneManager.SaveScene(scene, PreviewScenePath);
            Debug.Log($"[VehiclePackPreview] Created showroom scene at {PreviewScenePath}. Compare Rgsdev (left) vs Awb (right) next to Thief!");
        }

        private static void SpawnPackGrid(string folderPath, Transform parent, float startX, float dirX, int cols, float spacingX, float spacingZ)
        {
            if (!Directory.Exists(folderPath)) return;

            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { folderPath });
            List<string> paths = new List<string>();
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                {
                    paths.Add(p);
                }
            }
            paths.Sort();

            for (int i = 0; i < paths.Count; i++)
            {
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (model == null) continue;

                int col = i % cols;
                int row = i / cols;

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                instance.transform.SetParent(parent, false);
                instance.transform.position = new Vector3(startX + dirX * col * spacingX, 0f, row * spacingZ);

                int tris = CountTriangles(instance);
                Bounds bounds = CalculateWorldBounds(instance);
                // Sit cleanly on Y = 0
                if (bounds.size.sqrMagnitude > 0.0001f)
                {
                    float liftY = -bounds.min.y;
                    instance.transform.position += new Vector3(0f, liftY, 0f);
                }

                string label = $"{model.name}\n{tris:N0} tris | {bounds.size.x:F1}x{bounds.size.y:F1}x{bounds.size.z:F1}m";
                CreateLabel(instance.transform, label, new Vector3(0f, Mathf.Max(2.6f, bounds.size.y + 0.8f), 0f), Color.white, 0.16f);
            }
        }

        private static int CountTriangles(GameObject root)
        {
            int total = 0;
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter mf in filters)
            {
                if (mf != null && mf.sharedMesh != null)
                {
                    total += mf.sharedMesh.triangles.Length / 3;
                }
            }
            SkinnedMeshRenderer[] skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer smr in skins)
            {
                if (smr != null && smr.sharedMesh != null)
                {
                    total += smr.sharedMesh.triangles.Length / 3;
                }
            }
            return total;
        }

        private static Bounds CalculateWorldBounds(GameObject root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.transform.position, Vector3.one);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }

        private static void CreateLabel(Transform parent, string text, Vector3 localPos, Color color, float charSize = 0.2f)
        {
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(parent, false);
            labelObj.transform.localPosition = localPos;
            TextMesh tm = labelObj.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 48;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
        }
    }
}
