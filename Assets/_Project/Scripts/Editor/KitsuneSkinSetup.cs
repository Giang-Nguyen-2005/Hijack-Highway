#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Builds the Kitsune Striker skin from the Blender export (static Meshy mesh reduced to 4.2k triangles,
    /// colours painted from views and baked to one 1024 texture, rigged by Tools/Blender/kitsune_rig.py on
    /// Pixel Rogue's Mixamo skeleton with two-joint fingers and bones for sleeves, sash and hair): Humanoid avatar, a copy of the runner controller playing
    /// Pixel Rogue's Riding, Jumping, Landing and Falling, a URP material and Kitsune_Visual.prefab.
    /// IntroRun keeps the Thief clip of the copied controller; RunMoves.cs then puts in his own run clips (KitsuneRun.fbx).
    /// The menus play his own takes from KitsuneShop.fbx (Tools/Blender/kitsune_select.py, kitsune_shop_export.py).
    /// </summary>
    public static class KitsuneSkinSetup
    {
        const string Folder = "Assets/Art/Characters/Kitsune/";
        const string Source = Folder+"Kitsune.fbx";
        const string Controller = Folder+"ThiefAnimator.controller"; // name gates RoofBalanceIK
        const string BaseController = "Assets/Art/Characters/StreetDive/ThiefAnimator.controller";
        const string Output = "Assets/Resources/Characters/Kitsune_Visual.prefab";
        const string Version = "Kitsune.Setup.2";
        const string GameplayClips = Folder+"KitsuneGameplay.fbx"; // CharacterTexturing/blender/kitsune_gameplay.py
        const string ShopClips = "Assets/Resources/Characters/KitsuneShop.fbx";
        const string MotionSource = "Assets/Art/Characters/Rogue/Pixel_Rogue.fbx";
        static readonly string[] Motions = { "Riding", "Jumping", "Landing", "Falling" };
        // Pixel Rogue rides with the right hand on her hip; these shorts are wider, so the hand sank into the cloth.
        const string RidingClip = Folder+"Kitsune_Riding.anim";
        const float RightArmOut = .2f;                          // added to the "Right Arm Down-Up" muscle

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

        // Copy of the Riding take with the right arm held a little further from the body. Rewritten in place,
        // so the controller keeps its reference.
        static AnimationClip Riding(AnimationClip take)
        {
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(RidingClip);
            bool fresh=!clip;
            if (fresh) clip=new AnimationClip();
            clip.ClearCurves();
            clip.frameRate=take.frameRate;
            foreach (var binding in AnimationUtility.GetCurveBindings(take))
            {
                var curve=AnimationUtility.GetEditorCurve(take,binding);
                if (binding.propertyName=="Right Arm Down-Up")
                {
                    var keys=curve.keys;
                    for (int i=0;i<keys.Length;i++) keys[i].value+=RightArmOut;
                    curve.keys=keys;
                }
                AnimationUtility.SetEditorCurve(clip,binding,curve);
            }
            AnimationUtility.SetAnimationClipSettings(clip,AnimationUtility.GetAnimationClipSettings(take));
            if (fresh) AssetDatabase.CreateAsset(clip,RidingClip);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        // The avatar keeps the skeleton list from its first import; bones added later in Blender (fingers, sleeves,
        // sash, hair) are not in it and would be dropped. Same step as EmberSkinSetup.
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

        // Encoded with the skin's own avatar and with every transform on so cloth and hair move too.
        static void ConfigureClips(string path,Avatar own)
        {
            var shop=AssetImporter.GetAtPath(path) as ModelImporter;
            if (!shop) { Debug.LogWarning("Kitsune skin: "+path+" is missing, the common clips are used."); return; }
            shop.animationType=ModelImporterAnimationType.Human;
            shop.avatarSetup=ModelImporterAvatarSetup.CopyFromOther;
            shop.sourceAvatar=own;
            shop.preserveHierarchy=true;           // keep the armature node the copied avatar expects above Hips
            shop.importAnimation=true;
            shop.materialImportMode=ModelImporterMaterialImportMode.None;
            // Less than a fifth of the memory; no joint moves more than 6 mm in the menus or 21 mm in a run.
            shop.animationCompression=ModelImporterAnimationCompression.Optimal;
            shop.animationRotationError=shop.animationPositionError=.05f;
            shop.SaveAndReimport();                // the takes only exist once the rig imports cleanly
            var clips=shop.defaultClipAnimations;
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (clips.Length==0 || !model) { Debug.LogError(path+": no takes after the rig import."); return; }
            var mask=new AvatarMask();
            mask.AddTransformPath(model.transform,true);
            foreach (var clip in clips)
            {
                clip.ConfigureClipFromMask(mask);
                clip.maskType=ClipAnimationMaskType.CreateFromThisModel;
                clip.name=clip.name.Substring(clip.name.LastIndexOf('|')+1);
                clip.loopTime=clip.name=="Kitsune_SelectIdle" || clip.name=="Kitsune_Riding" || clip.name=="Kitsune_Glide";
                clip.lockRootRotation=clip.lockRootHeightY=clip.lockRootPositionXZ=true;
                clip.keepOriginalOrientation=clip.keepOriginalPositionY=clip.keepOriginalPositionXZ=true;
            }
            shop.clipAnimations=clips.Where(c=>c.name.StartsWith("Kitsune_")).ToArray();
            shop.userData=Version;
            shop.SaveAndReimport();
        }

        // One state per take of the rope swing. PlayerVisualAnimator cross-fades to them by name; the two swing
        // takes are scrubbed by the angle of the rope instead of played.
        static void AddSwingStates(AnimatorController graph,AnimatorStateMachine sm,System.Collections.Generic.Dictionary<string,AnimationClip> own)
        {
            if (graph.parameters.All(p=>p.name!="SwingPhase")) graph.AddParameter("SwingPhase",AnimatorControllerParameterType.Float);
            var riding=sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name=="Riding");
            int row=0;
            foreach (var clip in own.Values.OrderBy(c=>c.name))
            {
                if (clip.name=="Kitsune_Riding" || clip.name=="Kitsune_Hijack") continue;
                var state=sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name==clip.name);
                if (!state) state=sm.AddState(clip.name,new Vector3(1100+240*(row%2),-240+50*(row/2)));
                row++;
                state.motion=clip;
                if (clip.name.StartsWith("Kitsune_Swing_"))
                {
                    state.timeParameterActive=true;
                    state.timeParameter="SwingPhase";
                }
                if (clip.name=="Kitsune_SwingLand" && riding && state.transitions.Length==0)
                {
                    var back=state.AddTransition(riding);
                    back.hasExitTime=true;
                    back.exitTime=.85f;
                    back.duration=.12f;
                }
                EditorUtility.SetDirty(state);
            }
        }

        [MenuItem("Hijack Highway/Rebuild Kitsune Skin")]
        public static void Build()
        {
            var importer=AssetImporter.GetAtPath(Source) as ModelImporter;
            if (!importer) return;
            importer.animationType=ModelImporterAnimationType.Human;
            importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation=false;
            importer.materialImportMode=ModelImporterMaterialImportMode.None;
            importer.userData=Version;
            var rig=importer.humanDescription;
            if (rig.human.Length>0 && !rig.human.Any(b=>b.humanName.Contains("Index")))
            {                                           // the first version had no fingers: map the bones again
                rig.human=new HumanBone[0];
                rig.skeleton=new SkeletonBone[0];
                importer.humanDescription=rig;
            }
            importer.SaveAndReimport();
            AddMissingSkeletonBones(importer);

            var src=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            var avatar=AssetDatabase.LoadAllAssetsAtPath(Source).OfType<Avatar>().FirstOrDefault(a=>a.isValid && a.isHuman);
            var clips=AssetDatabase.LoadAllAssetsAtPath(MotionSource).OfType<AnimationClip>()
                .Where(c=>!c.name.StartsWith("__preview__")).ToDictionary(c=>c.name);
            if (!src || !avatar || !src.GetComponentInChildren<SkinnedMeshRenderer>() ||
                Motions.Any(m=>!clips.ContainsKey(m)))
            {
                Debug.LogError("Kitsune skin: invalid humanoid, mesh or missing takes. Keeping previous skin.");
                return;
            }
            ConfigureClips(ShopClips,avatar);
            ConfigureClips(GameplayClips,avatar);
            var own=AssetDatabase.LoadAllAssetsAtPath(GameplayClips).OfType<AnimationClip>()
                .Where(c=>!c.name.StartsWith("__preview__")).ToDictionary(c=>c.name);

            var graph=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!graph)
            {
                if (!AssetDatabase.CopyAsset(BaseController,Controller))
                    throw new System.InvalidOperationException("Kitsune skin: missing base controller.");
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
                state.motion=name!="Riding" ? clips[name] : own.TryGetValue("Kitsune_Riding",out var surf) ? surf : Riding(clips[name]);
                EditorUtility.SetDirty(state);
            }
            AddSwingStates(graph,sm,own);
            RunMoves.Apply("Kitsune",avatar,sm);       // his own run clips replace the shared ones
            EditorUtility.SetDirty(graph);

            var paint=AssetImporter.GetAtPath(Folder+"Color_Baked.png") as TextureImporter;
            if (paint)
            {
                paint.textureType=TextureImporterType.Default;
                paint.sRGBTexture=true;
                paint.maxTextureSize=1024;
                paint.mipmapEnabled=true;
                paint.isReadable=false;
                paint.SaveAndReimport();
            }
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Kitsune.mat");
            if (!mat)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat,Folder+"Kitsune.mat");
            }
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Color_Baked.png"));
            mat.SetFloat("_Metallic",0f);
            mat.SetFloat("_Smoothness",.2f);
            EditorUtility.SetDirty(mat);

            var actor=Object.Instantiate(src);
            try
            {
                actor.name="Kitsune_Visual";
                var animator=actor.GetComponent<Animator>();
                if (!animator) animator=actor.AddComponent<Animator>();
                animator.avatar=avatar;
                animator.runtimeAnimatorController=graph;
                animator.applyRootMotion=false;
                animator.updateMode=AnimatorUpdateMode.UnscaledTime;
                foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.sharedMaterial=mat;
                PrefabUtility.SaveAsPrefabAsset(actor,Output);
                AssetDatabase.SaveAssets();
                Debug.Log("Kitsune skin: built "+Output);
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
#endif
