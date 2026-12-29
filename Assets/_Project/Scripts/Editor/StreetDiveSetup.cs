#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HijackHighway.Editor
{
    internal static class StreetDiveSetup
    {
        const string Folder = "Assets/Art/Characters/StreetDive/";
        const string Source = Folder+"StreetDive.fbx";
        const string Output = "Assets/Resources/Characters/StreetDive.prefab";
        const string Controller = Folder+"ThiefAnimator.controller";
        // 3: fingers, eyes, lids, brows and loose straps have bones of their own.
        const string Version = "StreetDive.BindPose.5";

        [InitializeOnLoadMethod]
        static void Schedule()
        {
            EditorApplication.delayCall += ImportOnce;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += ImportOnce;
            };
        }

        static void ImportOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var previous = AssetDatabase.LoadAssetAtPath<GameObject>(Output);
            if (previous && previous.GetComponent<Animator>() &&
                previous.GetComponent<Animator>().avatar &&
                AssetImporter.GetAtPath(Source)?.userData == Version) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Source)) Build();
        }

        static Texture2D Texture(string file, bool normal)
        {
            string path=Folder+file+".png";
            var t=(TextureImporter)AssetImporter.GetAtPath(path);
            t.textureType=normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture=!normal;
            t.maxTextureSize=normal ? 512 : 1024;
            t.mipmapEnabled=true;
            t.isReadable=false;
            t.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // The FBX Transform defaults are the first airborne frame. Recover the rest
        // transforms from mesh-space inverse bind matrices, irrespective of bone order.
        static SkeletonBone[] RestSkeleton(GameObject source)
        {
            var skin = source.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var bind = skin.sharedMesh.bindposes;
            var bones = skin.bones;
            if (bones.Length == 0 || bones.Length != bind.Length || bones.Any(t=>!t))
                throw new System.InvalidOperationException("StreetDive: incomplete bind skeleton.");
            return source.GetComponentsInChildren<Transform>(true).Select(t =>
            {
                var result = new SkeletonBone { name=t.name, position=t.localPosition,
                    rotation=t.localRotation, scale=t.localScale };
                int i = System.Array.IndexOf(bones,t);
                if (i < 0) return result;
                int parent = System.Array.IndexOf(bones,t.parent);
                var toParent = parent >= 0 ? bind[parent] :
                    t.parent.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                var local = toParent * bind[i].inverse;
                result.position = local.GetColumn(3);
                result.rotation = local.rotation;
                return result;
            }).ToArray();
        }

        // This export orders the spine from Spine02 (pelvis) up to Spine (shoulders).
        static void Configure(ModelImporter importer, GameObject input)
        {
            var map = new System.Collections.Generic.List<HumanBone>();
            void Bone(string humanoid,string name)
            {
                map.Add(new HumanBone {humanName=humanoid,boneName=name,limit=new HumanLimit {useDefaultValues=true}});
            }
            Bone("Hips","Hips"); Bone("Spine","Spine02"); Bone("Chest","Spine01");
            Bone("UpperChest","Spine"); Bone("Neck","neck"); Bone("Head","Head");
            foreach(var side in new[]{"Left","Right"})
            {
                Bone(side+"Shoulder",side+"Shoulder");
                Bone(side+"UpperArm",side+"Arm"); Bone(side+"LowerArm",side+"ForeArm");
                Bone(side+"Hand",side+"Hand"); Bone(side+"UpperLeg",side+"UpLeg");
                Bone(side+"LowerLeg",side+"Leg"); Bone(side+"Foot",side+"Foot");
                Bone(side+"Toes",side+"ToeBase");
                foreach(var (finger,bone) in new[]{("Thumb","Thumb"),("Index","Index"),("Middle","Middle"),("Ring","Ring"),("Little","Pinky")})
                {
                    Bone(side+" "+finger+" Proximal",side+"Hand"+bone+"1");
                    Bone(side+" "+finger+" Intermediate",side+"Hand"+bone+"2");
                    Bone(side+" "+finger+" Distal",side+"Hand"+bone+"3");
                }
            }
            importer.animationType=ModelImporterAnimationType.Human;
            importer.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation=true;
            importer.materialImportMode=ModelImporterMaterialImportMode.None;
            importer.optimizeGameObjects=false;
            var desc=importer.humanDescription;
            desc.human=map.ToArray();
            desc.skeleton=RestSkeleton(input);
            desc.upperArmTwist=desc.lowerArmTwist=desc.upperLegTwist=desc.lowerLegTwist=.5f;
            desc.armStretch=desc.legStretch=.05f;
            importer.humanDescription=desc;
            var clips=importer.defaultClipAnimations;
            if (clips.Length==0) throw new System.InvalidOperationException("StreetDive: missing FBX take.");
            var dive=clips[0];
            dive.name="AirDive";
            // Keep only the entry before the sideways roll; use the existing landing on contact.
            dive.lastFrame=Mathf.Min(dive.lastFrame,dive.firstFrame+7f);
            dive.loopTime=false;
            dive.lockRootHeightY=dive.lockRootPositionXZ=dive.lockRootRotation=true;
            dive.keepOriginalOrientation=true;
            dive.keepOriginalPositionY=dive.keepOriginalPositionXZ=false;
            importer.clipAnimations=new[]{dive};
            importer.userData=Version;
            importer.SaveAndReimport();
        }

        [MenuItem("Hijack Highway/Rebuild Street Dive Skin")]
        static void Build()
        {
            var src=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (!src) return;
            Configure((ModelImporter)AssetImporter.GetAtPath(Source),src);
            src=AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            var assets=AssetDatabase.LoadAllAssetsAtPath(Source);
            var clip=assets.OfType<AnimationClip>().FirstOrDefault(c=>c.name=="AirDive" && c.isHumanMotion);
            var avatar=assets.OfType<Avatar>().FirstOrDefault(a=>a.isValid && a.isHuman);
            if (!avatar || !clip || !src || !src.GetComponentInChildren<SkinnedMeshRenderer>())
            {
                Debug.LogError("StreetDive: invalid humanoid, mesh or AirDive. Keeping previous skin.");
                return;
            }
            var graph=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!graph)
            {
                if (!AssetDatabase.CopyAsset("Assets/Art/Characters/Thief/ThiefAnimator.controller",Controller))
                    throw new System.InvalidOperationException("StreetDive: missing base controller.");
                graph=AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            }
            var layers=graph.layers;
            layers[0].iKPass=true;
            graph.layers=layers;
            var sm=layers[0].stateMachine;
            var state=sm.states.Select(s=>s.state).FirstOrDefault(x=>x.name=="AirDive");
            if (!state) state=sm.AddState("AirDive");
            state.motion=clip;
            state.speed=clip.length/.205f;
            RunMoves.Apply("StreetDive",avatar,sm);                // his own landings, Tools/Blender/run_moves/graffiti_land.py
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(graph);

            var color=Texture("Color",false);
            var normal=Texture("Normal",true);
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Folder+"StreetDive.mat");
            if (!mat)
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat,Folder+"StreetDive.mat");
            }
            mat.SetTexture("_BaseMap",color);
            mat.SetTexture("_BumpMap",normal);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_BumpScale",.48f);
            mat.SetFloat("_Metallic",.04f);
            mat.SetFloat("_Smoothness",.24f);
            EditorUtility.SetDirty(mat);
            var actor=Object.Instantiate(src);
            try
            {
                // Runtime sizing runs before Animator evaluates, so the prefab must
                // also start in its neutral pose, not in the FBX take's first frame.
                var neutral=RestSkeleton(src).ToDictionary(b=>b.name);
                foreach(var t in actor.GetComponentsInChildren<Transform>(true))
                    if(t != actor.transform && neutral.TryGetValue(t.name,out var pose))
                        t.SetLocalPositionAndRotation(pose.position,pose.rotation);
                actor.name="StreetDive";
                var animator=actor.GetComponent<Animator>();
                if (!animator) animator=actor.AddComponent<Animator>();
                animator.avatar=avatar;
                animator.runtimeAnimatorController=graph;
                animator.applyRootMotion=false;
                animator.updateMode=AnimatorUpdateMode.UnscaledTime;
                foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skin.sharedMaterials=Enumerable.Repeat(mat,Mathf.Max(1,skin.sharedMaterials.Length)).ToArray();
                PrefabUtility.SaveAsPrefabAsset(actor,Output);
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(actor); }
            LobbyStanceSetup.Import("Graffiti","StreetDive");      // the lobby clips are read with the avatar made above
        }
    }
}
#endif
