#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Builds the Pixel Rogue skin from the Blender export (Meshy Mixamo rig with head and hair
    /// reweighted to Head and knees moved forward so Humanoid IK bends them the right way;
    /// rogue takes from Tools/Blender/rogue_clips.py for Riding, Jumping, Landing and Falling;
    /// IntroRun and AirDive keep the Thief / Street Dive clips of the copied controller):
    /// Humanoid avatar, in-place clips, a copy of the runner controller with the rogue
    /// motions, a URP material and Resources/Characters/Rogue_Visual.prefab.
    /// </summary>
    public static class RogueSkinSetup
    {
        const string Folder = "Assets/Art/Characters/Rogue/";
        const string Source = Folder+"Pixel_Rogue.fbx";
        const string Controller = Folder+"ThiefAnimator.controller"; // name gates RoofBalanceIK
        const string BaseController = "Assets/Art/Characters/StreetDive/ThiefAnimator.controller";
        const string Output = "Assets/Resources/Characters/Rogue_Visual.prefab";
        const string Version = "Rogue.Setup.6";
        const string ShopClips = "Assets/Resources/Characters/RogueShop.fbx";

        // Animator state -> FBX take.
        static readonly (string state, string take, bool loop)[] Motions =
        {
            ("Riding","Riding",true), ("Jumping","Jumping",false), ("Landing","Landing",false),
            ("Falling","Falling",true)
        };

        [InitializeOnLoadMethod]
        static void Schedule() => EditorApplication.delayCall += ImportOnce;

        static void ImportOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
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
            // Keep small motions (weight shifts, breathing): the 0.5 default error flattens moves of 1-2 degrees.
            importer.animationCompression=ModelImporterAnimationCompression.KeyframeReduction;
            importer.animationRotationError=.1f;
            importer.animationPositionError=.1f;
            importer.animationScaleError=.5f;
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

        // The Skin Shop plays Rogue_SelectIntro then loops Rogue_SelectIdle, and Rogue_Victory on purchase.
        static void ConfigureShopClips()
        {
            var shop=AssetImporter.GetAtPath(ShopClips) as ModelImporter;
            if (!shop || shop.userData==Version) return;
            shop.animationType=ModelImporterAnimationType.Human;
            shop.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            shop.importAnimation=true;
            shop.materialImportMode=ModelImporterMaterialImportMode.None;
            // Keep every key: the select intro must end exactly on the idle's first frame and planted feet must not drift.
            shop.animationCompression=ModelImporterAnimationCompression.Optimal;
            shop.animationRotationError=shop.animationPositionError=.05f;
            var clips=shop.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name=clip.name.Substring(clip.name.LastIndexOf('|')+1);
                clip.loopTime=clip.name=="Rogue_SelectIdle";
                clip.lockRootRotation=clip.lockRootHeightY=clip.lockRootPositionXZ=true;
                clip.keepOriginalOrientation=clip.keepOriginalPositionY=clip.keepOriginalPositionXZ=true;
            }
            shop.clipAnimations=clips.Where(c=>c.name is "Rogue_Victory" or "Rogue_SelectIntro" or "Rogue_SelectIdle").ToArray();
            shop.userData=Version;
            shop.SaveAndReimport();
        }

        [MenuItem("Hijack Highway/Rebuild Rogue Skin")]
        public static void Build()
        {
            ConfigureShopClips();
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
                Debug.LogError("Rogue skin: invalid humanoid, mesh or missing takes. Keeping previous skin.");
                return;
            }

            var graph=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!graph)
            {
                if (!AssetDatabase.CopyAsset(BaseController,Controller))
                    throw new System.InvalidOperationException("Rogue skin: missing base controller.");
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
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(graph);

            var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Rogue.mat");
            if (!mat)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat,Folder+"Rogue.mat");
            }
            var color=Texture("Color",false);
            var normal=Texture("Normal",true);
            var blink=Texture("Color_Blink",false); // closed-eye copy for FaceBlink
            if (color) mat.SetTexture("_BaseMap",color);
            if (normal)
            {
                mat.SetTexture("_BumpMap",normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Metallic",0f);
            mat.SetFloat("_Smoothness",.25f);
            EditorUtility.SetDirty(mat);

            var actor=Object.Instantiate(src);
            try
            {
                actor.name="Rogue_Visual";
                var animator=actor.GetComponent<Animator>();
                if (!animator) animator=actor.AddComponent<Animator>();
                animator.avatar=avatar;
                animator.runtimeAnimatorController=graph;
                animator.applyRootMotion=false;
                animator.updateMode=AnimatorUpdateMode.UnscaledTime;
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skin.sharedMaterials=Enumerable.Repeat(mat,Mathf.Max(1,skin.sharedMaterials.Length)).ToArray();
                var faceMesh=actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (blink && faceMesh) actor.AddComponent<HijackHighway.Gameplay.Player.FaceBlink>().Setup(faceMesh,blink);
                PrefabUtility.SaveAsPrefabAsset(actor,Output);
                AssetDatabase.SaveAssets();
                Debug.Log("Rogue skin: built "+Output);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
#endif
