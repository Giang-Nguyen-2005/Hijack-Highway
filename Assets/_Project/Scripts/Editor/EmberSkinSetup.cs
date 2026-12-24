#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Builds the Ember Gearheart skin from the Blender export (Meshy Mixamo rig reweighted by
    /// Tools/Blender/ember_rig.py, faceted by ember_lowpoly.py, recoloured by ember_regrade.py;
    /// takes from ember_clips.py for Riding, Jumping, Landing and Falling; IntroRun and AirDive
    /// keep the Thief / Street Dive clips of the copied controller): Humanoid avatar, in-place
    /// clips, a copy of the runner controller, a URP material and Resources/Characters/Ember_Visual.prefab.
    /// </summary>
    public static class EmberSkinSetup
    {
        const string Folder = "Assets/Art/Characters/Ember/";
        const string Source = Folder+"Ember.fbx";
        const string Controller = Folder+"ThiefAnimator.controller"; // name gates RoofBalanceIK
        const string BaseController = "Assets/Art/Characters/StreetDive/ThiefAnimator.controller";
        const string Output = "Assets/Resources/Characters/Ember_Visual.prefab";
        const string Version = "Ember.Setup.8";
        // Fallback only: RunMoves.cs replaces these with her own run clips (EmberRun.fbx).
        const string MotionSource = "Assets/Art/Characters/Rogue/Pixel_Rogue.fbx";
        const string ShopClips = "Assets/Resources/Characters/EmberShop.fbx";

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

        static Texture2D Texture(string file, bool normal, int maxSize=1024, bool linear=false)
        {
            string path=Folder+file+".png";
            var t=AssetImporter.GetAtPath(path) as TextureImporter;
            if (!t) return null;
            t.textureType=normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture=!normal && !linear;
            t.maxTextureSize=normal ? 512 : maxSize;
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
            AddMissingSkeletonBones(importer);
        }

        // The avatar keeps the skeleton list from its first import, so bones added later in Blender (EmberGoggles,
        // EmberJaw, EmberMouth_L/R) are not in it and their curves are dropped from every Humanoid take.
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
            Debug.Log($"Ember skin: added {added.Length} bones to the avatar skeleton ({string.Join(", ",added.Select(b=>b.name))}).");
        }

        // The Skin Shop plays Ember_SelectIntro once, then loops Ember_SelectIdle (ember_select.py; Ember_Victory stays
        // in the file unused). Encode it with the skin's own avatar:
        // an avatar built from the armature-only file decodes legs and feet differently (see ChickenSkinSetup).
        static void ConfigureShopClips()
        {
            var shop=AssetImporter.GetAtPath(ShopClips) as ModelImporter;
            if (!shop || shop.userData==Version) return;
            var own=AssetDatabase.LoadAllAssetsAtPath(Source).OfType<Avatar>().FirstOrDefault(a=>a.isValid && a.isHuman);
            if (!own) return;
            shop.animationType=ModelImporterAnimationType.Human;
            shop.avatarSetup=ModelImporterAvatarSetup.CopyFromOther;
            shop.sourceAvatar=own;
            shop.preserveHierarchy=true;           // keep the Ember_Armature node the copied avatar expects above Hips
            shop.importAnimation=true;
            shop.materialImportMode=ModelImporterMaterialImportMode.None;
            shop.animationCompression=ModelImporterAnimationCompression.Optimal;
            shop.animationRotationError=shop.animationPositionError=.05f;
            shop.SaveAndReimport();                // the takes only exist once the rig imports cleanly
            var clips=shop.defaultClipAnimations;
            if (clips.Length==0) { Debug.LogWarning("EmberShop.fbx: no takes after the rig import."); return; }
            // With no mask a Humanoid take keeps only the muscle curves, so the goggles, jaw, mouth corners and pigtails
            // would stand still. A mask built from this model with every transform on keeps their rotation curves.
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(ShopClips);
            var mask=new AvatarMask();
            if (model) mask.AddTransformPath(model.transform,true);
            else Debug.LogWarning("EmberShop.fbx: model not loaded, extra bones will not animate.");
            foreach (var clip in clips)
            {
                if (model)
                {
                    clip.ConfigureClipFromMask(mask);
                    clip.maskType=ClipAnimationMaskType.CreateFromThisModel;
                }
                clip.name=clip.name.Substring(clip.name.LastIndexOf('|')+1);
                clip.loopTime=clip.name=="Ember_SelectIdle";
                clip.lockRootRotation=clip.lockRootHeightY=clip.lockRootPositionXZ=true;
                clip.keepOriginalOrientation=clip.keepOriginalPositionY=clip.keepOriginalPositionXZ=true;
            }
            shop.clipAnimations=clips.Where(c=>c.name is "Ember_SelectIntro" or "Ember_SelectIdle" or "Ember_Victory").ToArray();
            shop.userData=Version;
            shop.SaveAndReimport();
        }

        [MenuItem("Hijack Highway/Rebuild Ember Skin")]
        public static void Build()
        {
            var importer=AssetImporter.GetAtPath(Source) as ModelImporter;
            if (!importer) return;
            Configure(importer);
            ConfigureShopClips();
            var src=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            var assets=AssetDatabase.LoadAllAssetsAtPath(Source);
            var avatar=assets.OfType<Avatar>().FirstOrDefault(a=>a.isValid && a.isHuman);
            var clips=AssetDatabase.LoadAllAssetsAtPath(MotionSource).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__"))
                .ToDictionary(c=>c.name);
            if (!src || !avatar || !src.GetComponentInChildren<SkinnedMeshRenderer>() ||
                Motions.Any(m=>!clips.ContainsKey(m.take)))
            {
                Debug.LogError("Ember skin: invalid humanoid, mesh or missing takes. Keeping previous skin.");
                return;
            }

            var graph=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!graph)
            {
                if (!AssetDatabase.CopyAsset(BaseController,Controller))
                    throw new System.InvalidOperationException("Ember skin: missing base controller.");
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
            RunMoves.Apply("Ember",avatar,sm);       // her own run clips replace the shared ones
            EditorUtility.SetDirty(graph);

            var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Ember.mat");
            if (!mat)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat,Folder+"Ember.mat");
            }
            // Color_Baked.png: the regraded colours baked from the smooth Meshy mesh onto the faceted mesh's own
            // UVs (Tools/Blender/ember_bake.py). 4096 on disk, 2048 in game: at 1024 the faceted body went soft.
            var color=Texture("Color_Baked",false,2048);
            if (color) mat.SetTexture("_BaseMap",color);
            // Ember_Mask.png (Tools/Blender/ember_mask.py): R metallic, A smoothness per part, so the hair
            // gets a satin sheen, the buckles read as metal and the canvas stays matte in one material.
            var mask=Texture("Ember_Mask",false,1024,true);
            if (mask)
            {
                mat.SetTexture("_MetallicGlossMap",mask);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_SmoothnessTextureChannel",0f);   // smoothness from the mask's alpha
                mat.SetFloat("_Metallic",1f);
                mat.SetFloat("_Smoothness",1f);                 // URP scales the mask's alpha by this
            }
            else
            {
                mat.SetFloat("_Metallic",0f);
                mat.SetFloat("_Smoothness",.25f);
            }
            EditorUtility.SetDirty(mat);

            // Goggle lenses have their own submesh (Blender material Ember_Lens): glossy amber, no texture.
            var lens=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Ember_Lens.mat");
            if (!lens)
            {
                lens=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(lens,Folder+"Ember_Lens.mat");
            }
            lens.SetColor("_BaseColor",new Color(1f,.55f,.12f));
            lens.SetFloat("_Metallic",0f);
            lens.SetFloat("_Smoothness",.9f);
            lens.SetColor("_SpecColor",Color.white);
            EditorUtility.SetDirty(lens);

            var actor=Object.Instantiate(src);
            try
            {
                actor.name="Ember_Visual";
                var animator=actor.GetComponent<Animator>();
                if (!animator) animator=actor.AddComponent<Animator>();
                animator.avatar=avatar;
                animator.runtimeAnimatorController=graph;
                animator.applyRootMotion=false;
                animator.updateMode=AnimatorUpdateMode.UnscaledTime;
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh=skin.sharedMesh;
                    int count=mesh ? Mathf.Max(1,mesh.subMeshCount) : 1;
                    var mats=Enumerable.Repeat(mat,count).ToArray();
                    if (count>1)                    // the smallest submesh is the lens set (a handful of triangles)
                    {
                        int small=0;
                        for (int i=1;i<count;i++) if (mesh.GetIndexCount(i)<mesh.GetIndexCount(small)) small=i;
                        mats[small]=lens;
                    }
                    skin.sharedMaterials=mats;
                }
                PrefabUtility.SaveAsPrefabAsset(actor,Output);
                AssetDatabase.SaveAssets();
                Debug.Log("Ember skin: built "+Output);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
#endif
