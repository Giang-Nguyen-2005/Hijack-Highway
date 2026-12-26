using System.Collections.Generic;
using UnityEngine;

namespace HijackHighway.UI
{
    /// Kitsune's sleeves as cloth, for the acts in which he holds his arms as none of his other clips do (KitsuneFlames.Warmth and KitsuneFlames.Lanterns in
    /// Resources/Characters/KitsuneLobby). While one of them plays his renderer shows the body of Resources/Characters/KitsuneDress: the same one on the same bones, but every
    /// loose point of the sleeves has a bone of its own (KitsuneFold_*, children of the upper arms, only in this mesh). A table for each act tells where they are in every
    /// frame. It starts and ends in the shape his own sleeves have. Before and after nothing of him is changed.
    internal sealed class KitsuneSleeves
    {
        internal static readonly string[] Acts = { KitsuneFlames.Warmth, KitsuneFlames.Lanterns };
        private static readonly string[] Tables = { "Characters/KitsuneWarm", "Characters/KitsuneLanterns" };
        private const string Dress = "Characters/KitsuneDress";

        private readonly SkinnedMeshRenderer skin;
        private readonly Mesh own, dress;
        private readonly Transform[] ownBones, dressBones;
        private readonly List<Transform> folds;
        private readonly Table[] tables;
        private bool on;

        internal static KitsuneSleeves Create(GameObject actor)
        {
            var model = Resources.Load<GameObject>(Dress);
            var skin = actor ? actor.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            var body = model ? model.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (!body || !skin || !skin.sharedMesh || body.sharedMesh.subMeshCount != skin.sharedMesh.subMeshCount)
            {
                if (skin) Debug.LogWarning("KitsuneDress.fbx has no skinned body that fits him (Rig must be Generic): Kitsune skips his two acts with loose sleeves.");
                return null;
            }
            // The same skeleton, joint by joint; the folds are added under his own arms.
            var joints = new Dictionary<string, Transform>();
            foreach (var joint in actor.GetComponentsInChildren<Transform>(true)) joints[joint.name] = joint;
            var bones = new Transform[body.bones.Length];
            var folds = new List<Transform>();
            for (int i = 0; i < bones.Length; i++)
            {
                var like = body.bones[i];
                if (like && joints.TryGetValue(like.name, out bones[i])) continue;
                if (like && like.parent && joints.TryGetValue(like.parent.name, out var arm))
                {
                    var fold = new GameObject(like.name) { layer = arm.gameObject.layer }.transform;
                    fold.SetParent(arm, false);
                    fold.localPosition = like.localPosition;
                    fold.localRotation = like.localRotation;
                    fold.localScale = like.localScale;
                    folds.Add(bones[i] = fold);
                    continue;
                }
                Debug.LogWarning($"KitsuneDress.fbx has a bone he does not have ({(like ? like.name : "none")}): Kitsune skips his two acts with loose sleeves.");
                Remove(folds);
                return null;
            }
            return new KitsuneSleeves(skin, body.sharedMesh, bones, folds);
        }

        private KitsuneSleeves(SkinnedMeshRenderer skin, Mesh dress, Transform[] dressBones, List<Transform> folds)
        {
            this.skin = skin;
            this.dress = dress;
            this.dressBones = dressBones;
            this.folds = folds;
            own = skin.sharedMesh;
            ownBones = skin.bones;
            tables = new Table[Tables.Length];
            for (int i = 0; i < tables.Length; i++) tables[i] = new Table(Resources.Load<TextAsset>(Tables[i]), Tables[i], folds);
        }

        /// After the pose of this frame.
        internal void Tick(string playing, float t)
        {
            int act = System.Array.IndexOf(Acts, playing);
            if (act >= 0) tables[act].Pose(t);
            Wear(act >= 0);
        }

        private void Wear(bool cloth)
        {
            if (on == cloth) return;
            on = cloth;
            if (!skin) return;
            // Mesh and joints belong together: never one frame with the joints of the other.
            skin.sharedMesh = null;
            skin.bones = cloth ? dressBones : ownBones;
            skin.sharedMesh = cloth ? dress : own;
        }

        internal void Dispose()
        {
            Wear(false);
            Remove(folds);
        }

        private static void Remove(List<Transform> folds)
        {
            foreach (var fold in folds)
            {
                if (!fold) continue;
                fold.SetParent(null, false);         // Destroy waits for the end of the frame, and the next Create would find it under his arm
                Object.Destroy(fold.gameObject);
            }
        }

        /// Frames, bones; name and rest place of every bone; then all places beside the rest in 1/100 mm.
        /// Places are in the axes of the upper arm as Blender has them; here x points the other way.
        private sealed class Table
        {
            private const float Rate = 30, Unit = 1e-5f, Same = .002f;

            private readonly int frames;
            private readonly Vector3[] rest = System.Array.Empty<Vector3>();
            private readonly Transform[] bones = System.Array.Empty<Transform>();
            private readonly short[] places = System.Array.Empty<short>();

            internal Table(TextAsset file, string name, List<Transform> folds)
            {
                if (!file) return;
                var known = new Dictionary<string, Transform>();
                foreach (var fold in folds) known[fold.name] = fold;
                using var read = new System.IO.BinaryReader(new System.IO.MemoryStream(file.bytes));
                frames = read.ReadInt32();
                int count = read.ReadInt32();
                rest = new Vector3[count];
                bones = new Transform[count];
                for (int i = 0; i < count; i++)
                {
                    string bone = System.Text.Encoding.ASCII.GetString(read.ReadBytes(read.ReadByte()));
                    rest[i] = new Vector3(-read.ReadSingle(), read.ReadSingle(), read.ReadSingle());
                    // If the table was made for another body the fold stays at rest: a stiff sleeve.
                    if (known.TryGetValue(bone, out var fold) && (fold.localPosition - rest[i]).sqrMagnitude < Same * Same) bones[i] = fold;
                    else Debug.LogWarning($"{name}.bytes does not fit {bone} of KitsuneDress.fbx: export both again.");
                }
                places = new short[frames * count * 3];
                System.Buffer.BlockCopy(read.ReadBytes(places.Length * 2), 0, places, 0, places.Length * 2);
            }

            internal void Pose(float t)
            {
                if (frames < 2) return;
                float at = Mathf.Clamp(t * Rate, 0, frames - 1);
                int frame = Mathf.Min((int)at, frames - 2);
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i]) bones[i].localPosition = rest[i] + Vector3.Lerp(Beside(frame, i), Beside(frame + 1, i), at - frame);
            }

            private Vector3 Beside(int frame, int bone)
            {
                int k = (frame * bones.Length + bone) * 3;
                return new Vector3(-places[k], places[k + 1], places[k + 2]) * Unit;
            }
        }
    }
}
