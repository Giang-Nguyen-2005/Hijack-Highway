#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// Adds the gameplay clips from GameplayMotions.fbx to every runner controller:
    /// Wingsuit, RushFlip and Hijack on the base layer, and an additive upper-body
    /// "Reactions" layer for the near-miss flinch and the look-back. Runs on each load
    /// and only writes when something is missing, so a rebuilt controller is patched again.
    /// </summary>
    internal static class GameplayMotionsSetup
    {
        const string Folder = "Assets/Art/Characters/Gameplay/";
        const string Source = Folder+"GameplayMotions.fbx";
        const string MaskPath = Folder+"UpperBody.mask";
        static readonly string[] Controllers =
        {
            "Assets/Art/Characters/Thief/ThiefAnimator.controller",
            "Assets/Art/Characters/StreetDive/ThiefAnimator.controller",
            "Assets/Art/Characters/Chicken/ThiefAnimator.controller",
            "Assets/Art/Characters/Rabbit/ThiefAnimator.controller",
            "Assets/Art/Characters/Rogue/ThiefAnimator.controller",
            "Assets/Art/Characters/Ember/ThiefAnimator.controller",
            "Assets/Art/Characters/Kitsune/ThiefAnimator.controller",
            "Assets/Art/Characters/Skyfang/ThiefAnimator.controller",
        };

        [InitializeOnLoadMethod]
        static void Schedule()
        {
            EditorApplication.delayCall += Apply;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += Apply;
            };
        }

        [MenuItem("Hijack Highway/Patch Gameplay Motions")]
        static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EnsureGrappleClips()) return; // Apply runs again after the reimport.
            var clips = AssetDatabase.LoadAllAssetsAtPath(Source).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            if (!clips.ContainsKey("Wingsuit_Glide") || !clips.ContainsKey("LookBack")) return;
            var mask = UpperBody();
            bool saved = false;
            foreach (var path in Controllers)
            {
                var graph = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if (graph && Patch(graph,clips,mask))
                {
                    EditorUtility.SetDirty(graph);
                    saved = true;
                }
            }
            if (saved) AssetDatabase.SaveAssets();
        }

        // Grapple takes arrive in GameplayMotions.fbx without clip import entries. Add them once, copying the
        // humanoid settings of Hijack_Grab and using each take's own time range. Only Swing loops.
        static bool EnsureGrappleClips()
        {
            if (!(AssetImporter.GetAtPath(Source) is ModelImporter importer)) return false;
            var list = importer.clipAnimations.ToList();
            var template = list.FirstOrDefault(c => c.name == "Hijack_Grab");
            if (template == null) return false;
            bool added = false;
            foreach (var take in importer.importedTakeInfos)
            {
                if (!take.name.StartsWith("Grapple_") || list.Any(c => c.takeName == take.name)) continue;
                bool loop = take.name == "Grapple_Swing";
                list.Add(new ModelImporterClipAnimation
                {
                    name = take.name,
                    takeName = take.name,
                    firstFrame = Mathf.Round(take.startTime * take.sampleRate),
                    lastFrame = Mathf.Round(take.stopTime * take.sampleRate),
                    loopTime = loop,
                    loopPose = false,
                    lockRootRotation = template.lockRootRotation,
                    lockRootHeightY = template.lockRootHeightY,
                    lockRootPositionXZ = template.lockRootPositionXZ,
                    keepOriginalOrientation = template.keepOriginalOrientation,
                    keepOriginalPositionY = template.keepOriginalPositionY,
                    keepOriginalPositionXZ = template.keepOriginalPositionXZ,
                    heightFromFeet = template.heightFromFeet,
                    maskType = template.maskType,
                    wrapMode = loop ? WrapMode.Loop : WrapMode.Default,
                });
                added = true;
            }
            if (!added) return false;
            importer.clipAnimations = list.ToArray();
            importer.SaveAndReimport();
            EditorApplication.delayCall += Apply;
            return true;
        }

        static AvatarMask UpperBody()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
            if (mask) return mask;
            mask = new AvatarMask();
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
                mask.SetHumanoidBodyPartActive(part,part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head ||
                    part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                    part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
            AssetDatabase.CreateAsset(mask,MaskPath);
            return mask;
        }

        static bool Patch(AnimatorController graph, Dictionary<string,AnimationClip> clips, AvatarMask mask)
        {
            bool changed = false;
            if (graph.parameters.All(p => p.name != "ActionRate"))
            {
                graph.AddParameter(new AnimatorControllerParameter
                    { name = "ActionRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                changed = true;
            }
            if (graph.parameters.All(p => p.name != "ReactMirror"))
            {
                graph.AddParameter("ReactMirror",AnimatorControllerParameterType.Bool);
                changed = true;
            }

            var root = graph.layers[0].stateMachine;
            var riding = Find(root,"Riding");
            var wing = Ensure(root,"Wingsuit",clips["Wingsuit_Glide"],new Vector3(620,-60),ref changed);
            var flip = Ensure(root,"RushFlip",clips["Rush_Flip"],new Vector3(620,0),ref changed);
            if (!flip.speedParameterActive)
            {
                flip.speedParameterActive = true;
                flip.speedParameter = "ActionRate";
                changed = true;
            }
            // The rabbit lands in a one-knee hero pose; every other look keeps the palm-slap grab.
            // Looks with their own rig get a landing baked on that rig (Gameplay/<Look>Hijack.fbx), so the
            // rise ends exactly in their own Riding pose and the feet stay parallel. Others share Hijack_Grab.
            var look = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(graph)));
            var own = AssetDatabase.LoadAllAssetsAtPath(Folder+look+"Hijack.fbx").OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (!own) own = RunMoves.Take(look,"Hijack");
            // Kitsune Striker keeps all his takes in one file.
            if (!own) own = AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Characters/"+look+"/"+look+"Gameplay.fbx").OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == look+"_Hijack");
            var landing = own ? own : clips["Hijack_Grab"];
            var hijack = Ensure(root,"Hijack",landing,new Vector3(620,60),ref changed);
            if (riding && hijack.transitions.Length == 0)
            {
                var back = hijack.AddTransition(riding);
                back.hasExitTime = true;
                back.exitTime = .84f;
                back.duration = .14f;
                changed = true;
            }

            // Grapple clips are optional until the art lands in GameplayMotions.fbx.
            if (clips.TryGetValue("Grapple_Fire",out var fireClip) && clips.TryGetValue("Grapple_Swing",out var swingClip) &&
                clips.TryGetValue("Grapple_Land",out var landClip))
            {
                var fire = Ensure(root,"GrappleFire",fireClip,new Vector3(860,-60),ref changed);
                var swing = Ensure(root,"GrappleSwing",swingClip,new Vector3(860,0),ref changed);
                var ownLand = RunMoves.Take(look,"GrappleLand");
                var land = Ensure(root,"GrappleLand",ownLand ? ownLand : landClip,new Vector3(860,60),ref changed);
                if (fire.transitions.Length == 0)
                {
                    var next = fire.AddTransition(swing);
                    next.hasExitTime = true;
                    next.exitTime = .9f;
                    next.duration = .06f;
                    changed = true;
                }
                if (riding && land.transitions.Length == 0)
                {
                    var back = land.AddTransition(riding);
                    back.hasExitTime = true;
                    back.exitTime = .85f;
                    back.duration = .12f;
                    changed = true;
                }
            }

            int ring = 0;
            foreach (var clip in RunMoves.Rings(look,graph))
                Ensure(root,clip.name.Substring(look.Length+1),clip,new Vector3(1100,-120+60*ring++),ref changed);

            int index = System.Array.FindIndex(graph.layers,l => l.name == "Reactions");
            if (index < 0)
            {
                graph.AddLayer("Reactions");
                index = graph.layers.Length-1;
                changed = true;
            }
            var layers = graph.layers;
            var layer = layers[index];
            if (layer.blendingMode != AnimatorLayerBlendingMode.Additive || layer.avatarMask != mask || layer.defaultWeight < 1f)
            {
                layer.blendingMode = AnimatorLayerBlendingMode.Additive;
                layer.avatarMask = mask;
                layer.defaultWeight = 1f;
                graph.layers = layers;
                changed = true;
            }
            var sm = layer.stateMachine;
            var empty = Find(sm,"Empty");
            if (!empty)
            {
                empty = sm.AddState("Empty",new Vector3(300,0));
                sm.defaultState = empty;
                changed = true;
            }
            foreach (var (name,clip) in new[] { ("NearMiss","NearMiss_Dodge"), ("LookBack","LookBack") })
            {
                var state = Ensure(sm,name,clips[clip],new Vector3(560,name == "NearMiss" ? -50 : 50),ref changed);
                if (!state.mirrorParameterActive)
                {
                    state.mirrorParameterActive = true;
                    state.mirrorParameter = "ReactMirror";
                    changed = true;
                }
                if (state.transitions.Length == 0)
                {
                    var done = state.AddTransition(empty);
                    done.hasExitTime = true;
                    done.exitTime = .92f;
                    done.duration = .08f;
                    changed = true;
                }
            }
            return changed;
        }

        static AnimatorState Find(AnimatorStateMachine sm, string name) =>
            sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name);

        static AnimatorState Ensure(AnimatorStateMachine sm, string name, Motion motion, Vector3 at, ref bool changed)
        {
            var state = Find(sm,name);
            if (!state)
            {
                state = sm.AddState(name,at);
                changed = true;
            }
            if (state.motion != motion)
            {
                state.motion = motion;
                changed = true;
            }
            return state;
        }
    }
}
#endif
