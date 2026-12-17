#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Automatically imports and configures the Meshy "Masked Street Scout" character FBX:
    /// 1. Configures PBR Normal Map + creates URP Lit Material with Albedo/Normal/Metallic maps
    /// 2. Configures Mixamo Humanoid Rig & locks root motion In-Place on all 6 embedded clips
    /// 3. Generates ThiefAnimator.controller synced with PlayerVisualAnimator (Riding, Jumping, Landing, Falling)
    /// 4. Saves ready-to-spawn Assets/Resources/Characters/Thief_Visual.prefab
    /// </summary>
    [InitializeOnLoad]
    public static class ThiefCharacterSetupEditor
    {
        private const string THIEF_DIR = "Assets/Art/Characters/Thief";
        private const string FBX_NAME = "Meshy_AI_Masked_Street_Scout_20261211_animated_mixamo_All_animation.fbx";
        private const string FBX_PATH = THIEF_DIR + "/" + FBX_NAME;

        private const string ALBEDO_PATH = THIEF_DIR + "/Meshy_AI_Masked_Street_Scout_20261211_animated_mixamo_All_animation.png";
        private const string NORMAL_PATH = THIEF_DIR + "/Meshy_AI_Masked_Street_Scout_20261211_animated_mixamo_All_animation_normal.png";
        private const string METALLIC_PATH = THIEF_DIR + "/Meshy_AI_Masked_Street_Scout_20261211_animated_mixamo_All_animation_metallic.png";

        private const string MATERIAL_PATH = THIEF_DIR + "/Thief_URP_Mat.mat";
        private const string CONTROLLER_PATH = THIEF_DIR + "/ThiefAnimator.controller";
        private const string RESOURCES_CHAR_DIR = "Assets/Resources/Characters";
        private const string PREFAB_OUTPUT_PATH = RESOURCES_CHAR_DIR + "/Thief_Visual.prefab";

        private const string SETUP_VERSION_KEY = "HijackHighway_ThiefSetupVersion";
        private const int CURRENT_SETUP_VERSION = 1;

        static ThiefCharacterSetupEditor()
        {
            EditorApplication.delayCall += AutoSetupIfNeeded;
        }

        private static void AutoSetupIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(FBX_PATH)) return;

            int doneVersion = EditorPrefs.GetInt(SETUP_VERSION_KEY, 0);
            bool prefabExists = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_OUTPUT_PATH) != null;

            if (!prefabExists || doneVersion < CURRENT_SETUP_VERSION)
            {
                SetupThiefCharacterAndAnimator();
                EditorPrefs.SetInt(SETUP_VERSION_KEY, CURRENT_SETUP_VERSION);
            }
        }

        [MenuItem("Hijack Highway/Setup Thief Character & Animator")]
        public static void SetupThiefCharacterAndAnimator()
        {
            if (!File.Exists(FBX_PATH))
            {
                Debug.LogWarning($"[ThiefCharacterSetupEditor] FBX not found at {FBX_PATH}");
                return;
            }

            AssetDatabase.Refresh();

            // 1. Configure Normal Map texture importer
            ConfigureNormalMapTexture();

            // 2. Configure FBX Humanoid Rig & In-Place Loop Clips
            ConfigureFbxImporter();

            // 3. Create / Update URP PBR Material
            Material thiefMat = CreateOrUpdateUrpMaterial();

            // 4. Build AnimatorController from embedded FBX clips
            AnimatorController controller = BuildAnimatorController();

            // 5. Build Resources/Characters/Thief_Visual.prefab
            BuildThiefVisualPrefab(thiefMat, controller);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ThiefCharacterSetupEditor] Masked Street Scout character, URP Material, AnimatorController, and Thief_Visual prefab built successfully!");
        }

        private static void ConfigureNormalMapTexture()
        {
            var texImporter = AssetImporter.GetAtPath(NORMAL_PATH) as TextureImporter;
            if (texImporter != null && texImporter.textureType != TextureImporterType.NormalMap)
            {
                texImporter.textureType = TextureImporterType.NormalMap;
                texImporter.SaveAndReimport();
            }
        }

        private static void ConfigureFbxImporter()
        {
            var modelImporter = AssetImporter.GetAtPath(FBX_PATH) as ModelImporter;
            if (modelImporter == null) return;

            modelImporter.animationType = ModelImporterAnimationType.Human;
            modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            modelImporter.importAnimation = true;
            modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;

            // Configure all embedded animation clips to be cleanly In-Place on roof
            ModelImporterClipAnimation[] defaultClips = modelImporter.defaultClipAnimations;
            if (defaultClips != null && defaultClips.Length > 0)
            {
                for (int i = 0; i < defaultClips.Length; i++)
                {
                    var clip = defaultClips[i];
                    string lower = clip.name.ToLowerInvariant();

                    bool shouldLoop = lower.Contains("riding") ||
                                      lower.Contains("falling") ||
                                      lower.Contains("idle") ||
                                      lower.Contains("run") ||
                                      lower.Contains("walk");

                    clip.loopTime = shouldLoop;
                    clip.lockRootRotation = true;
                    clip.lockRootHeightY = true;
                    clip.lockRootPositionXZ = true;
                    clip.keepOriginalOrientation = true;
                    clip.keepOriginalPositionY = true;
                    clip.keepOriginalPositionXZ = true;
                }

                modelImporter.clipAnimations = defaultClips;
            }

            modelImporter.SaveAndReimport();
        }

        private static Material CreateOrUpdateUrpMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MATERIAL_PATH);
            }
            else
            {
                mat.shader = shader;
            }

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(ALBEDO_PATH);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NORMAL_PATH);
            Texture2D metallic = AssetDatabase.LoadAssetAtPath<Texture2D>(METALLIC_PATH);

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }

            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (metallic != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metallic);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.2f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static AnimatorController BuildAnimatorController()
        {
            // Collect all AnimationClips embedded in the FBX
            var clipLookup = new Dictionary<string, AnimationClip>();
            Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(FBX_PATH);
            AnimationClip firstValidClip = null;

            for (int i = 0; i < allAssets.Length; i++)
            {
                if (allAssets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    if (firstValidClip == null) firstValidClip = clip;
                    clipLookup[clip.name.ToLowerInvariant()] = clip;
                }
            }

            AnimationClip ridingClip = FindClip(clipLookup, "riding", "surf", "idle");
            if (ridingClip == null) ridingClip = firstValidClip;

            AnimationClip jumpClip = FindClip(clipLookup, "jump", "flip");
            if (jumpClip == null) jumpClip = ridingClip;

            AnimationClip landClip = FindClip(clipLookup, "land", "crouch");
            if (landClip == null) landClip = ridingClip;

            AnimationClip fallClip = FindClip(clipLookup, "fall", "death");
            if (fallClip == null) fallClip = ridingClip;

            // Recreate fresh clean AnimatorController
            if (File.Exists(CONTROLLER_PATH))
            {
                AssetDatabase.DeleteAsset(CONTROLLER_PATH);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(CONTROLLER_PATH);
            controller.AddParameter("IsRiding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsFalling", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Land", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState ridingState = sm.AddState("Riding", new Vector3(300, 120, 0));
            ridingState.motion = ridingClip;
            ridingState.speed = 1.0f;
            sm.defaultState = ridingState;

            AnimatorState jumpState = sm.AddState("Jumping", new Vector3(300, -20, 0));
            jumpState.motion = jumpClip;
            jumpState.speed = 1.35f;

            AnimatorState landState = sm.AddState("Landing", new Vector3(560, 120, 0));
            landState.motion = landClip;
            landState.speed = 1.6f;

            AnimatorState fallState = sm.AddState("Falling", new Vector3(300, 260, 0));
            fallState.motion = fallClip;
            fallState.speed = 1.0f;

            // AnyState -> Jumping (on Jump trigger)
            var toJump = sm.AddAnyStateTransition(jumpState);
            toJump.hasExitTime = false;
            toJump.duration = 0.06f;
            toJump.canTransitionToSelf = false;
            toJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            // AnyState -> Landing (on Land trigger)
            var toLand = sm.AddAnyStateTransition(landState);
            toLand.hasExitTime = false;
            toLand.duration = 0.05f;
            toLand.canTransitionToSelf = false;
            toLand.AddCondition(AnimatorConditionMode.If, 0f, "Land");

            // AnyState -> Falling (when IsFalling == true)
            var toFall = sm.AddAnyStateTransition(fallState);
            toFall.hasExitTime = false;
            toFall.duration = 0.08f;
            toFall.canTransitionToSelf = false;
            toFall.AddCondition(AnimatorConditionMode.If, 0f, "IsFalling");

            // Landing -> Riding (auto exit cleanly into car-surfing loop)
            var landToRide = landState.AddTransition(ridingState);
            landToRide.hasExitTime = true;
            landToRide.exitTime = 0.78f;
            landToRide.duration = 0.14f;

            // Jumping -> Riding (fallback if Land trigger isn't fired)
            var jumpToRide = jumpState.AddTransition(ridingState);
            jumpToRide.hasExitTime = false;
            jumpToRide.duration = 0.10f;
            jumpToRide.AddCondition(AnimatorConditionMode.If, 0f, "IsRiding");

            // Falling -> Riding (for Second-Chance Revive!)
            var fallToRide = fallState.AddTransition(ridingState);
            fallToRide.hasExitTime = false;
            fallToRide.duration = 0.10f;
            fallToRide.AddCondition(AnimatorConditionMode.If, 0f, "IsRiding");
            fallToRide.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsFalling");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimationClip FindClip(Dictionary<string, AnimationClip> lookup, params string[] keywords)
        {
            foreach (string kw in keywords)
            {
                foreach (var kv in lookup)
                {
                    if (kv.Key.Contains(kw)) return kv.Value;
                }
            }
            return null;
        }

        private static void BuildThiefVisualPrefab(Material thiefMat, AnimatorController controller)
        {
            if (!Directory.Exists(RESOURCES_CHAR_DIR))
            {
                Directory.CreateDirectory(RESOURCES_CHAR_DIR);
                AssetDatabase.Refresh();
            }

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FBX_PATH);
            if (fbxAsset == null) return;

            GameObject instance = Object.Instantiate(fbxAsset);
            try
            {
                instance.name = "Thief_Visual";
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;

                // Apply URP PBR material to all character renderers
                if (thiefMat != null)
                {
                    var renderers = instance.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] == null) continue;
                        int matCount = Mathf.Max(1, renderers[i].sharedMaterials.Length);
                        Material[] mats = new Material[matCount];
                        for (int m = 0; m < matCount; m++) mats[m] = thiefMat;
                        renderers[i].sharedMaterials = mats;
                    }
                }

                // Configure Animator explicitly (no ?? operator on UnityEngine.Object!)
                Animator anim = instance.GetComponent<Animator>();
                if (anim == null)
                {
                    anim = instance.AddComponent<Animator>();
                }
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.updateMode = AnimatorUpdateMode.UnscaledTime;

                PrefabUtility.SaveAsPrefabAsset(instance, PREFAB_OUTPUT_PATH);
            }
            finally
            {
                if (instance != null)
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }
    }
}
#endif
