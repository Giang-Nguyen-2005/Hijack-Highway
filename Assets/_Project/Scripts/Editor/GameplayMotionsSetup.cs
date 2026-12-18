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
