#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Builds the Skyfang Striker skin from the Blender export (CharacterTexturing/Skyfang/scripts/u_export.py: 5969 triangles,
    /// 54 bones, 26 face shapes): Humanoid avatar, a copy of the runner controller playing Pixel Rogue's Riding, Jumping,
    /// Landing and Falling, a URP material and Skyfang_Visual.prefab. IntroRun keeps the clip of the copied controller; RunMoves.cs then puts in her own run clips (SkyfangRun.fbx).
    /// SkyfangShop.fbx holds one timeline, 60 frames a second: the entrance (0-276) and the 20 s waiting loop (276-1476),
    /// with the face curves on a stand-in mesh named like hers. The water around her is SkyfangTide.cs.
    /// </summary>
    public static class SkyfangSkinSetup
    {
        const string Folder = "Assets/Art/Characters/Skyfang/";
        const string Source = Folder+"Skyfang.fbx";
        const string Paint = Folder+"Skyfang_Color.png";
        const string Controller = Folder+"ThiefAnimator.controller"; // name gates RoofBalanceIK
        const string BaseController = "Assets/Art/Characters/StreetDive/ThiefAnimator.controller";
        const string Output = "Assets/Resources/Characters/Skyfang_Visual.prefab";
        const string Version = "Skyfang.Setup.1";
        const string ShopClips = "Assets/Resources/Characters/SkyfangShop.fbx";
        const string MotionSource = "Assets/Art/Characters/Rogue/Pixel_Rogue.fbx";
        static readonly string[] Motions = { "Riding", "Jumping", "Landing", "Falling" };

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

        // The avatar keeps the skeleton list from its first import; bones added later in Blender (fingers, eyes,
        // hair, skirt) are not in it and would be dropped. Same step as EmberSkinSetup.
        static void AddMissingSkeletonBones(ModelImporter importer)
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath);
            if (!model) return;
            var hd=importer.humanDescription;
            var known=new System.Collections.Generic.HashSet<string>(hd.skeleton.Select(b=>b.name));
            var added=model.GetComponentsInChildren<Transform>(true).Where(t=>!known.Contains(t.name))
                .Select(t=>new SkeletonBone { name=t.name, position=t.localPosition, rotation=t.localRotation, scale=t.localScale })
                .ToArray();
            if (added.Length==0) return;
            hd.skeleton=hd.skeleton.Concat(added).ToArray();
            importer.humanDescription=hd;
            importer.SaveAndReimport();
        }

        // Her eyes are plain bones: as Humanoid eyes they would only turn as far as the muscle limits allow.
        static void FreeEyes(ModelImporter importer)
        {
            var hd=importer.humanDescription;
            var kept=hd.human.Where(b=>b.humanName!="LeftEye" && b.humanName!="RightEye" && b.humanName!="Jaw").ToArray();
            if (kept.Length==hd.human.Length) return;
            hd.human=kept;
            importer.humanDescription=hd;
            importer.SaveAndReimport();
        }

        static void ConfigureClips(Avatar own)
        {
            var shop=AssetImporter.GetAtPath(ShopClips) as ModelImporter;
            if (!shop) { Debug.LogWarning("Skyfang skin: "+ShopClips+" is missing, the common clips are used."); return; }
            shop.animationType=ModelImporterAnimationType.Human;
            shop.avatarSetup=ModelImporterAvatarSetup.CopyFromOther;
            shop.sourceAvatar=own;
            shop.preserveHierarchy=true;           // keep the armature node the copied avatar expects above Hips
            shop.importAnimation=true;
            shop.importBlendShapes=true;
            shop.materialImportMode=ModelImporterMaterialImportMode.None;
            shop.animationCompression=ModelImporterAnimationCompression.Optimal;
            shop.animationRotationError=.05f;
            shop.animationPositionError=.05f;
            shop.animationScaleError=.5f;
            shop.SaveAndReimport();                // the take only exists once the rig imports cleanly
            var take=shop.defaultClipAnimations.FirstOrDefault();
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(ShopClips);
            if (take==null || !model) { Debug.LogError(ShopClips+": no take after the rig import."); return; }
            var mask=new AvatarMask();
            mask.AddTransformPath(model.transform,true);
            ModelImporterClipAnimation Cut(string name,float from,float to,bool loop)
            {
                var clip=new ModelImporterClipAnimation { name=name, takeName=take.takeName, firstFrame=from, lastFrame=to, loopTime=loop };
                clip.ConfigureClipFromMask(mask);
                clip.maskType=ClipAnimationMaskType.CreateFromThisModel;
                clip.lockRootRotation=clip.lockRootHeightY=clip.lockRootPositionXZ=true;
                clip.keepOriginalOrientation=clip.keepOriginalPositionY=clip.keepOriginalPositionXZ=true;
                return clip;
            }
            float start=take.firstFrame;
            shop.clipAnimations=new[] { Cut("Skyfang_SelectIntro",start,start+276,false), Cut("Skyfang_SelectIdle",start+276,start+1476,true) };
            shop.userData=Version;
            shop.SaveAndReimport();
        }

        [MenuItem("Hijack Highway/Rebuild Skyfang Skin")]
        public static void Build()
        {
            var importer=AssetImporter.GetAtPath(Source) as ModelImporter;
            if (!importer) return;
            importer.animationType=ModelImporterAnimationType.Human;
            importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation=false;
            importer.importBlendShapes=true;
            importer.importBlendShapeNormals=ModelImporterNormals.None;
            importer.materialImportMode=ModelImporterMaterialImportMode.None;
            importer.userData=Version;
            importer.SaveAndReimport();
            AddMissingSkeletonBones(importer);
            FreeEyes(importer);

            var src=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            var avatar=AssetDatabase.LoadAllAssetsAtPath(Source).OfType<Avatar>().FirstOrDefault(a=>a.isValid && a.isHuman);
            var clips=AssetDatabase.LoadAllAssetsAtPath(MotionSource).OfType<AnimationClip>()
                .Where(c=>!c.name.StartsWith("__preview__")).ToDictionary(c=>c.name);
            if (!src || !avatar || !src.GetComponentInChildren<SkinnedMeshRenderer>() ||
                Motions.Any(m=>!clips.ContainsKey(m)))
            {
                Debug.LogError("Skyfang skin: invalid humanoid, mesh or missing takes. Keeping previous skin.");
                return;
            }
            ConfigureClips(avatar);

            var graph=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!graph)
            {
                if (!AssetDatabase.CopyAsset(BaseController,Controller))
                    throw new System.InvalidOperationException("Skyfang skin: missing base controller.");
                graph=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            }
            var layers=graph.layers;
            layers[0].iKPass=true;
            graph.layers=layers;
            var sm=layers[0].stateMachine;
            foreach (var name in Motions)
            {
                var state=sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name==name);
                if (!state) state=sm.AddState(name);
                state.motion=clips[name];
                EditorUtility.SetDirty(state);
            }
            RunMoves.Apply("Skyfang",avatar,sm);       // her own run clips replace the shared ones
            EditorUtility.SetDirty(graph);

            var paint=AssetImporter.GetAtPath(Paint) as TextureImporter;
            if (paint)
            {
                paint.textureType=TextureImporterType.Default;
                paint.sRGBTexture=true;
                paint.maxTextureSize=1024;
                paint.mipmapEnabled=true;
                paint.isReadable=false;
                paint.SaveAndReimport();
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Skyfang.mat");
            if (!mat)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat,Folder+"Skyfang.mat");
            }
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Paint));
            mat.SetFloat("_Metallic",0f);
            mat.SetFloat("_Smoothness",.2f);
            EditorUtility.SetDirty(mat);

            var actor=Object.Instantiate(src);
            try
            {
                actor.name="Skyfang_Visual";
                var animator=actor.GetComponent<Animator>();
                if (!animator) animator=actor.AddComponent<Animator>();
                animator.avatar=avatar;
                animator.runtimeAnimatorController=graph;
                animator.applyRootMotion=false;
                animator.updateMode=AnimatorUpdateMode.UnscaledTime;
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.sharedMaterial=mat;
                PrefabUtility.SaveAsPrefabAsset(actor,Output);
                AssetDatabase.SaveAssets();
                Debug.Log("Skyfang skin: built "+Output);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
#endif
