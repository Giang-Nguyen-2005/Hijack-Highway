// Temporary probe (delete after use): rebuilds the Ember skin, then samples the Ember shop clips the way MenuPerformer
// plays them (humanoid, foot IK on) and writes Temp/ember_probe.txt.
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HijackHighway.EditorTools
{
    [InitializeOnLoad]
    static class ZZEmberProbe
    {
        static ZZEmberProbe() { EditorApplication.delayCall += () => { if (!File.Exists("Temp/ember_probe.go")) return; File.Delete("Temp/ember_probe.go"); Run(); }; }

        [MenuItem("Hijack Highway/ZZ Ember Probe")]
        public static void Run()
        {
            var sb=new StringBuilder();
            try {
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/Characters/EmberShop.fbx"))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) {
                        int jaw = 0, mouth = 0, fing = 0, tail = 0, gog = 0;
                        foreach (var b in AnimationUtility.GetCurveBindings(c)) {
                            if (b.path.EndsWith("EmberJaw")) jaw++;
                            if (b.path.Contains("EmberMouth")) mouth++;
                            if (b.propertyName.Contains("Index")) fing++;
                            if (b.path.Contains("EmberTail")) tail++;
                            if (b.path.EndsWith("EmberGoggles")) gog++;
                        }
                        var other = new System.Collections.Generic.HashSet<string>();
                        foreach (var b in AnimationUtility.GetCurveBindings(c)) if (b.type != typeof(Animator)) other.Add(b.type.Name + ":" + b.path.Substring(b.path.LastIndexOf('/') + 1));
                        sb.AppendLine("  non-muscle: " + string.Join(", ", other));
                        sb.AppendLine($"clip {c.name} len={c.length:F2} human={c.humanMotion} jawCurves={jaw} mouthCurves={mouth} indexCurves={fing} tail={tail} gog={gog}");
                    }
            }
            catch (System.Exception e) { sb.AppendLine("ERR " + e); }
            try {
                var mi = (ModelImporter)AssetImporter.GetAtPath("Assets/Resources/Characters/EmberShop.fbx");
                foreach (var ca in mi.clipAnimations) sb.AppendLine($"import {ca.name} maskType={ca.maskType}");
                sb.AppendLine($"anim={mi.animationType} avatarSetup={mi.avatarSetup} src={mi.sourceAvatar} skel={mi.humanDescription.skeleton.Length}");
            } catch (System.Exception e) { sb.AppendLine("ERR2 " + e); }
            try { Probe(sb); }
            catch (System.Exception e) { sb.AppendLine(e.ToString()); }
            File.WriteAllText("Temp/ember_probe.txt",sb.ToString());
        }

        static void Probe(StringBuilder sb)
        {
            var prefab=Resources.Load<GameObject>("Characters/Ember_Visual");
            var scene=EditorSceneManager.NewPreviewScene();
            var go=Object.Instantiate(prefab);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
            go.transform.position=Vector3.zero; go.transform.rotation=Quaternion.identity;
            var anim=go.GetComponentInChildren<Animator>();
            var skin=go.GetComponentInChildren<SkinnedMeshRenderer>();
            anim.runtimeAnimatorController=null; anim.applyRootMotion=false;
            var mats=skin.sharedMaterials;
            sb.AppendLine($"materials: {string.Join(", ",mats.Select(m=>m? $"{m.name}(mask={(m.HasProperty("_MetallicGlossMap")?m.GetTexture("_MetallicGlossMap")?.name:"-")}, kw={m.IsKeywordEnabled("_METALLICSPECGLOSSMAP")}, sm={m.GetFloat("_Smoothness"):F2})":"null"))}");
            var clips=Resources.LoadAll<AnimationClip>("Characters/EmberShop");
            sb.AppendLine("shop clips: "+string.Join(", ",clips.Select(c=>$"{c.name} {c.length:F2}s loop={c.isLooping} human={c.humanMotion} curves={AnimationUtility.GetCurveBindings(c).Length} gogCurves={AnimationUtility.GetCurveBindings(c).Count(b=>b.path.Contains("EmberGoggles"))}")));
            sb.AppendLine($"animator enabled={anim.enabled} active={anim.gameObject.activeInHierarchy} hasBoundPlayables={anim.hasBoundPlayables}");
            var bones=skin.bones; var bw=skin.sharedMesh.boneWeights;
            Transform B(HumanBodyBones h)=>anim.GetBoneTransform(h);
            var head=B(HumanBodyBones.Head); var hips=B(HumanBodyBones.Hips);
            var gog=bones.FirstOrDefault(b=>b.name.EndsWith("EmberGoggles"));
            var tailL=bones.FirstOrDefault(b=>b.name.EndsWith("EmberTail_L"));
            sb.AppendLine($"root forward={anim.transform.forward} nose-ish={(head.position)}");
            sb.AppendLine($"avatar={anim.avatar?.name} human={anim.isHuman} goggles bone={(gog?gog.name:"MISSING")}");
            foreach (var c in clips) {
                var gb = AnimationUtility.GetCurveBindings(c).FirstOrDefault(b => b.path.EndsWith("EmberGoggles"));
                sb.AppendLine($"PATH clip={gb.path}");
                sb.AppendLine($"PATH model={(gog ? AnimationUtility.CalculateTransformPath(gog, anim.transform) : "-")}");
                var r0 = gog.localRotation; float mx = 0, at = 0;
                for (float t = 0; t <= c.length; t += 0.1f) { c.SampleAnimation(anim.gameObject, t); float a = Quaternion.Angle(r0, gog.localRotation); if (a > mx) { mx = a; at = t; } }
                sb.AppendLine($"SAMPLE {c.name} goggles max turn={mx:F1}deg at {at:F1}s");
            }
            var gogRest=gog?gog.localRotation:Quaternion.identity; var tailRest=tailL?tailL.localRotation:Quaternion.identity;
            var footSet=new HashSet<Transform>{B(HumanBodyBones.LeftFoot),B(HumanBodyBones.LeftToes),B(HumanBodyBones.RightFoot),B(HumanBodyBones.RightToes)};
            var faceSet=new HashSet<Transform>{head};
            var handL=new HashSet<Transform>(B(HumanBodyBones.LeftHand).GetComponentsInChildren<Transform>());
            var handR=new HashSet<Transform>(B(HumanBodyBones.RightHand).GetComponentsInChildren<Transform>());
            int Dom(int i)=>bw[i].boneIndex0;
            var mesh=new Mesh();
            foreach (var name in new[]{"Ember_SelectIntro","Ember_SelectIdle"})
            {
                var clip=clips.FirstOrDefault(c=>c.name==name); if(!clip){ sb.AppendLine(name+" MISSING"); continue; }
                var g=PlayableGraph.Create("probe"); g.SetTimeUpdateMode(DirectorUpdateMode.Manual); anim.enabled=true; anim.Rebind();
                var cp=AnimationClipPlayable.Create(g,clip); cp.SetApplyFootIK(true);
                AnimationPlayableOutput.Create(g,"o",anim).SetSourcePlayable(cp);
                int frames=Mathf.RoundToInt(clip.length*30f);
                Vector3? foot0=null; float worstSlide=0; int slideF=0; float minY=1e9f; int minYF=0; float maxLift=0; int liftF=0;
                float faceHandMin=1e9f; int faceF=0; float gogMax=0; int gogF=0; float tailMax=0;
                sb.AppendLine($"== {name} frames={frames}");
                for (int f=0;f<=frames;f++)
                {
                    cp.SetTime(f/30f); g.Evaluate(0); if (f==0) sb.AppendLine($" graph valid={g.IsValid()} playing={g.IsPlaying()} bound={anim.hasBoundPlayables}");
                    skin.BakeMesh(mesh,true);
                    var v=mesh.vertices; var m=skin.transform.localToWorldMatrix;
                    Vector3 fc=Vector3.zero; int fn=0; float fy=1e9f, all=1e9f;
                    var face=new List<Vector3>(); var hands=new List<Vector3>();
                    var fwd=Vector3.ProjectOnPlane(B(HumanBodyBones.Hips).position-B(HumanBodyBones.Spine).position,Vector3.up); fwd=anim.transform.forward;
                    for (int i=0;i<v.Length;i++)
                    {
                        var b=bones[Dom(i)]; var w=m.MultiplyPoint3x4(v[i]);
                        all=Mathf.Min(all,w.y);
                        if (footSet.Contains(b)) { fy=Mathf.Min(fy,w.y); if (w.y<0.04f){ fc+=w; fn++; } }
                        else if (faceSet.Contains(b) && w.y>1.40f && Vector3.Dot(w-head.position,fwd)>0.04f) face.Add(w);
                        else if (handR.Contains(b)) hands.Add(w);
                    }
                    if (fn>0) fc/=fn;
                    if (f>=10 && fn>0) { if (foot0==null) foot0=fc; var d=new Vector2(fc.x-foot0.Value.x,fc.z-foot0.Value.z).magnitude; if(d>worstSlide){worstSlide=d;slideF=f;} }
                    if (f>=8 && fy<minY){minY=fy;minYF=f;}
                    if (f>=8 && fy>maxLift){maxLift=fy;liftF=f;}
                    if (face.Count>0 && hands.Count>0)
                    {
                        float dmin=1e9f; foreach(var h in hands) foreach(var p in face){ var d=(h-p).sqrMagnitude; if(d<dmin)dmin=d; }
                        dmin=Mathf.Sqrt(dmin); if(dmin<faceHandMin){faceHandMin=dmin;faceF=f;}
                    }
                    if (gog){ var a=Quaternion.Angle(gogRest,gog.localRotation); if(a>gogMax){gogMax=a;gogF=f;} }
                    if (tailL) tailMax=Mathf.Max(tailMax,Quaternion.Angle(tailRest,tailL.localRotation));
                    if (f%10==0 || f==frames)
                        sb.AppendLine($" f{f}: hips=({hips.position.x:F3},{hips.position.y:F3},{hips.position.z:F3}) feetLow={fy:F3} meshLow={all:F3} gog={(gog?Quaternion.Angle(gogRest,gog.localRotation):-1):F1} rHand=({B(HumanBodyBones.RightHand).position.x:F2},{B(HumanBodyBones.RightHand).position.y:F2},{B(HumanBodyBones.RightHand).position.z:F2})");
                }
                sb.AppendLine($" planted-foot slide max={worstSlide*1000:F1}mm @f{slideF}; feet lowest={minY:F3} @f{minYF}, highest-low={maxLift:F3} @f{liftF}");
                sb.AppendLine($" right hand vertex to front-of-face vertex min={faceHandMin*1000:F1}mm @f{faceF}; goggles max turn={gogMax:F1} @f{gogF}; left pigtail max swing={tailMax:F1}");
                g.Destroy();
            }
            Object.DestroyImmediate(go); EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
