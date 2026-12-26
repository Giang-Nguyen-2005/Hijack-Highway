#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HijackHighway.Editor
{
    /// <summary>
    /// The lobby stance, the look around and the nod of Graffiti Kid, the Street Thief and Rabbit Runner,
    /// authored on each rider's own skeleton by Tools/Blender/lobby_idle.py and read with that rider's own avatar.
    /// </summary>
    internal static class LobbyStanceSetup
    {
        static readonly (string look, string rider)[] Sets = { ("Graffiti", "StreetDive"), ("Thief", "Thief_Visual"), ("Rabbit", "Rabbit_Visual") };

        [MenuItem("Hijack Highway/Import Lobby Stances")]
        internal static void Apply()
        {
            foreach (var (look, rider) in Sets) Import(look, rider);
        }

        internal static void Import(string look, string rider)
        {
            string path = "Assets/Resources/Characters/" + look + "Lobby.fbx";
            var prefab = Resources.Load<GameObject>("Characters/" + rider);
            var avatar = prefab ? prefab.GetComponentInChildren<Animator>(true)?.avatar : null;
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer || !avatar) { Debug.LogError(path + " or the avatar of " + rider + " is missing."); return; }
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = avatar;
            importer.preserveHierarchy = true;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            importer.animationRotationError = importer.animationPositionError = .1f;
            importer.SaveAndReimport();            // the takes only exist once the rig imports cleanly
            var clips = importer.defaultClipAnimations.Where(c => c.name.Contains(look + "_Lobby")).ToArray();
            // Graffiti Kid also moves bones a Humanoid clip drops without a mask: eyes, lids, brows and loose straps.
            var model = look == "Graffiti" ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
            var mask = new AvatarMask();
            if (model) mask.AddTransformPath(model.transform, true);
            foreach (var clip in clips)
            {
                if (model)
                {
                    clip.ConfigureClipFromMask(mask);
                    clip.maskType = ClipAnimationMaskType.CreateFromThisModel;
                }
                clip.name = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                clip.loopTime = clip.name.EndsWith("Idle");
                clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = clip.keepOriginalPositionY = clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")))
                Debug.Log("[LobbyStance] " + path + " " + clip.name + " " + clip.length.ToString("0.00") + " s, human " + clip.isHumanMotion);
        }
    }
}
#endif
