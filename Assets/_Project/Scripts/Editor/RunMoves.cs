#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// The clips a skin plays during a run, authored on its own skeleton (Tools/Blender/run_moves, one pose file per skin).
    /// Clips borrowed from another skin's rig turned the feet more than 100 degrees sideways on landing.
    /// &lt;Look&gt;Run.fbx holds takes named &lt;Look&gt;_Riding, _Jumping, _AirDive, _Hijack (the landing), _Falling and, for Kitsune, _SwingLand; Graffiti Kid (StreetDive) and Street Thief (Thief, thief_land.py) have only their two landings, _Hijack and _GrappleLand; a missing take keeps the state's clip.
    /// </summary>
    internal static class RunMoves
    {
        static readonly string[] States = { "Riding", "Jumping", "AirDive", "Hijack", "Falling", "SwingLand", "GrappleLand" };
        static readonly string[] Loops = { "_Riding", "_Falling", "_HuntGlide", "_HuntSurf" };

        internal static string PathOf(string look) => "Assets/Art/Characters/"+look+"/"+look+"Run.fbx";
        /// Clips of a skin's own skill (Skyfang's shark hunt): every take becomes a state named after it.
        static string SkillPathOf(string look) => "Assets/Art/Characters/"+look+"/"+look+"Hunt.fbx";

        /// Tricks through the rings of the Green Hook: <Look>_RingDart and so on (run_moves/ring.py).
        static string RingPathOf(string look) => "Assets/Art/Characters/"+look+"/"+look+"Ring.fbx";
        const string RingVersion = "ring1";

        /// The ring clips of the look that wears this controller, imported with its own avatar the first time.
        internal static IEnumerable<AnimationClip> Rings(string look,AnimatorController graph)
        {
            var path=RingPathOf(look);
            if (AssetImporter.GetAtPath(path) is ModelImporter importer && importer.userData!=RingVersion)
            {
                var rider=Resources.LoadAll<GameObject>("Characters").Select(p=>p.GetComponentInChildren<Animator>(true))
                    .FirstOrDefault(a=>a && a.avatar && a.runtimeAnimatorController==graph);
                if (!rider || !Import(look,path,rider.avatar,false)) return Enumerable.Empty<AnimationClip>();
                importer.userData=RingVersion;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>c.name.StartsWith(look+"_Ring"));
        }

        internal static AnimationClip Take(string look,string state) =>
            AssetDatabase.LoadAllAssetsAtPath(PathOf(look)).OfType<AnimationClip>().FirstOrDefault(c=>c.name==look+"_"+state);

        /// <summary>Import with the skin's own avatar, every transform on, so hair and cloth move too.</summary>
        static bool Import(string look,string path,Avatar own,bool loose=true)
        {
            var importer=AssetImporter.GetAtPath(path) as ModelImporter;
            if (!importer) return false;
            importer.animationType=ModelImporterAnimationType.Human;
            importer.avatarSetup=ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar=own;
            importer.preserveHierarchy=true;
            importer.importAnimation=true;
            importer.materialImportMode=ModelImporterMaterialImportMode.None;
            importer.animationCompression=ModelImporterAnimationCompression.Optimal;
            importer.animationRotationError=.1f;
            importer.animationPositionError=.1f;
            importer.SaveAndReimport();            // the takes only exist once the rig imports cleanly
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var clips=importer.defaultClipAnimations;
            if (!model || clips.Length==0) { Debug.LogError(path+": no takes after the rig import."); return false; }
            var mask=new AvatarMask();
            mask.AddTransformPath(model.transform,true);
            var kept=new List<ModelImporterClipAnimation>();
            foreach (var clip in clips)
            {
                clip.name=clip.name.Substring(clip.name.LastIndexOf('|')+1);
                if (!clip.name.StartsWith(look+"_")) continue;
                // Graffiti Kid: his Riding moves the human bones only, and the backpack and straps of his model must stay where they hang.
                if (loose && look!="StreetDive")
                {
                    clip.ConfigureClipFromMask(mask);
                    clip.maskType=ClipAnimationMaskType.CreateFromThisModel;
                }
                else clip.maskType=ClipAnimationMaskType.None;
                clip.loopTime=Loops.Any(clip.name.EndsWith);
                clip.lockRootRotation=clip.lockRootHeightY=clip.lockRootPositionXZ=true;
                clip.keepOriginalOrientation=clip.keepOriginalPositionY=clip.keepOriginalPositionXZ=true;
                kept.Add(clip);
            }
            importer.clipAnimations=kept.ToArray();
            importer.SaveAndReimport();
            return true;
        }

        internal static void Apply(string look,Avatar own,AnimatorStateMachine sm)
        {
            if (!Import(look,PathOf(look),own)) { Debug.LogWarning(look+": "+PathOf(look)+" is missing, the shared run clips stay."); return; }
            foreach (var name in States)
            {
                var clip=Take(look,name);
                var state=sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name==name || s.name==look+"_"+name);
                if (!clip || !state) continue;
                state.motion=clip;
                if (name=="AirDive") state.speed=1f;   // the shared dive was a 7-frame cut
                EditorUtility.SetDirty(state);
            }
            if (!AssetImporter.GetAtPath(SkillPathOf(look)) || !Import(look,SkillPathOf(look),own)) return;
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(SkillPathOf(look)).OfType<AnimationClip>().Where(c=>c.name.StartsWith(look+"_")))
            {
                var name=clip.name.Substring(look.Length+1);
                var state=sm.states.Select(s=>s.state).FirstOrDefault(s=>s.name==name);
                if (!state) state=sm.AddState(name);
                state.motion=clip;
                EditorUtility.SetDirty(state);
            }
        }
    }
}
#endif
