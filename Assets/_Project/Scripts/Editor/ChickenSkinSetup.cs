#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Builds the Chicken Champion skin from the Blender export (Mixamo rig, 6 takes):
    /// Humanoid avatar, in-place clips, a copy of the runner controller with the chicken
    /// motions, a URP material and Resources/Characters/Chicken_Visual.prefab.
    /// </summary>
    public static class ChickenSkinSetup
    {
        const string Folder = "Assets/Art/Characters/Chicken/";
        const string Source = Folder+"Chicken_Champion_Animated.fbx";
        const string Controller = Folder+"ThiefAnimator.controller"; // name gates RoofBalanceIK
        const string BaseController = "Assets/Art/Characters/StreetDive/ThiefAnimator.controller";
        const string Output = "Assets/Resources/Characters/Chicken_Visual.prefab";
        const string Version = "Chicken.Setup.1";
        const string ShopClips = "Assets/Resources/Characters/ChickenShop.fbx";
        const string ShopVersion = "Chicken.Shop.4";

        // Animator state -> FBX take.
        static readonly (string state, string take, bool loop)[] Motions =
        {
            ("Riding","Riding",true), ("Jumping","Jumping",false), ("Landing","Landing",false),
            ("Falling","Falling",true), ("IntroRun","Running",true), ("AirDive","AirDive",true)
        };

        [InitializeOnLoadMethod]
        static void Schedule() => EditorApplication.delayCall += ImportOnce;

        static void ImportOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            ConfigureShopClips();
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(Source)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Output) &&
                AssetImporter.GetAtPath(Source)?.userData == Version) return;
            Build();
        }

        static Texture2D Texture(string file, bool normal)
        {
            string path=Folder+file+".png";
            var t=AssetImporter.GetAtPath(path) as TextureImporter;
            if (!t) return null;
            t.textureType=normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture=!normal;
            t.maxTextureSize=normal ? 512 : 1024;
            t.mipmapEnabled=true;
            t.isReadable=false;
            t.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Configure(ModelImporter importer)
        {
            importer.animationType=ModelImporterAnimationType.Human;
            importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation=true;
            importer.materialImportMode=ModelImporterMaterialImportMode.None;
            var clips=importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                // Blender names takes "Armature|Action".
                clip.name=clip.name.Substring(clip.name.LastIndexOf('|')+1);
                clip.loopTime=Motions.Any(m=>m.take==clip.name && m.loop);
                clip.lockRootRotation=clip.lockRootHeightY=clip.lockRootPositionXZ=true;
                clip.keepOriginalOrientation=clip.keepOriginalPositionY=clip.keepOriginalPositionXZ=true;
            }
            importer.clipAnimations=clips;
            importer.userData=Version;
            importer.SaveAndReimport();
        }

        // Skin Shop pair from chicken_select.py: Chicken_SelectIntro plays once and ends on frame 0 of the looping Chicken_SelectIdle.
        static void ConfigureShopClips()
        {
            var shop=AssetImporter.GetAtPath(ShopClips) as ModelImporter;
            if (!shop || shop.userData==ShopVersion) return;
            // Encode the takes with the skin's own avatar. An avatar built from this armature-only file
            // decoded differently on the chicken: legs straightened 5 cm and the talons tipped up.
            var own=AssetDatabase.LoadAllAssetsAtPath(Source).OfType<Avatar>().FirstOrDefault(a=>a.isValid && a.isHuman);
            if (!own) return;
            shop.animationType=ModelImporterAnimationType.Human;
            shop.avatarSetup=ModelImporterAvatarSetup.CopyFromOther;
            shop.sourceAvatar=own;
            shop.preserveHierarchy=true;           // keep the Chicken_Armature node the copied avatar expects above Hips
            shop.importAnimation=true;
            shop.materialImportMode=ModelImporterMaterialImportMode.None;
            // Keep every key: the intro must end exactly on the idle's first frame and planted feet must not drift.
            shop.animationCompression=ModelImporterAnimationCompression.Optimal;
            shop.animationRotationError=shop.animationPositionError=.05f;
            // The takes only exist once the rig imports cleanly, so import the rig first, then pick the clips.
            shop.SaveAndReimport();
            var clips=shop.defaultClipAnimations;
            if (clips.Length==0) { Debug.LogWarning("ChickenShop.fbx: no takes after the rig import."); return; }
            foreach (var clip in clips)
            {
                clip.name=clip.name.Substring(clip.name.LastIndexOf('|')+1);
                clip.loopTime=clip.name=="Chicken_SelectIdle";
                clip.lockRootRotation=clip.lockRootHeightY=clip.lockRootPositionXZ=true;
                clip.keepOriginalOrientation=clip.keepOriginalPositionY=clip.keepOriginalPositionXZ=true;
            }
            shop.clipAnimations=clips.Where(c=>c.name is "Chicken_SelectIntro" or "Chicken_SelectIdle").ToArray();
            shop.userData=ShopVersion;
            shop.SaveAndReimport();
        }

        [MenuItem("Hijack Highway/Rebuild Chicken Skin")]
        public static void Build()
        {
            var importer=AssetImporter.GetAtPath(Source) as ModelImporter;
            if (!importer) return;
            Configure(importer);
            var src=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            var assets=AssetDatabase.LoadAllAssetsAtPath(Source);
            var avatar=assets.OfType<Avatar>().FirstOrDefault(a=>a.isValid && a.isHuman);
            var clips=assets.OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__"))
                .ToDictionary(c=>c.name);
            if (!src || !avatar || !src.GetComponentInChildren<SkinnedMeshRenderer>() ||
                Motions.Any(m=>!clips.ContainsKey(m.take)))
            {
                Debug.LogError("Chicken skin: invalid humanoid, mesh or missing takes. Keeping previous skin.");
                return;
            }

            var graph=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!graph)
            {
                if (!AssetDatabase.CopyAsset(BaseController,Controller))
                    throw new System.InvalidOperationException("Chicken skin: missing base controller.");
                graph=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            }
            var layers=graph.layers;
            layers[0].iKPass=true;
            graph.layers=layers;
            var sm=layers[0].stateMachine;
            foreach (var (stateName,take,_) in Motions)
            {
                var state=sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name==stateName);
                if (!state) state=sm.AddState(stateName);
                state.motion=clips[take];
                if (stateName=="AirDive") state.speed=1f;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(graph);

            var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Chicken.mat");
            if (!mat)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat,Folder+"Chicken.mat");
            }
            var color=Texture("Color",false);
            var normal=Texture("Normal",true);
            if (color) mat.SetTexture("_BaseMap",color);
            if (normal)
            {
                mat.SetTexture("_BumpMap",normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Metallic",0f);
            mat.SetFloat("_Smoothness",.28f);
            EditorUtility.SetDirty(mat);

            var actor=Object.Instantiate(src);
            try
            {
                actor.name="Chicken_Visual";
                var animator=actor.GetComponent<Animator>();
                if (!animator) animator=actor.AddComponent<Animator>();
                animator.avatar=avatar;
                animator.runtimeAnimatorController=graph;
                animator.applyRootMotion=false;
                animator.updateMode=AnimatorUpdateMode.UnscaledTime;
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skin.sharedMaterials=Enumerable.Repeat(mat,Mathf.Max(1,skin.sharedMaterials.Length)).ToArray();
                PrefabUtility.SaveAsPrefabAsset(actor,Output);
                AssetDatabase.SaveAssets();
                Debug.Log("Chicken skin: built "+Output);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
#endif
