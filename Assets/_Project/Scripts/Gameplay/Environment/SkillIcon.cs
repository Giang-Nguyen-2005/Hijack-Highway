using System.Collections.Generic;
using System.IO;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Environment
{
    /// The load of a skill truck: a tall spring, a winged jet pack or a crane with a hook stands in its bed and moves with the drive.
    /// Once the truck is stolen the skill hops to the rider's shoulder as a small token.
    /// Tools/Blender/skill_pickups.py bakes the meshes with their light and ink line into Resources/VFX/SkillPickups.bytes.
    [DefaultExecutionOrder(85)]     // after the cars have moved
    internal sealed class SkillIcon : MonoBehaviour
    {
        private const float TokenSize = .30f, FlySeconds = .30f, FarGrowth = 1.3f;
        private readonly Mesh[] tokens = new Mesh[3], still = new Mesh[3], moving = new Mesh[3];
        private readonly Vector3[] pivots = new Vector3[3];
        private Material paint;
        private Transform load;
        private MeshFilter token, frame, part, twin;        // the twin is the second wing
        private int kind, version;
        private Vector3 spot;
        private BaseVehicle truck;
        private Transform body, rider;
        private float since;
        private Camera view;

        internal static SkillIcon Create(Transform parent)
        {
            var data = Resources.Load<TextAsset>("VFX/SkillPickups");
            var shader = Resources.Load<Shader>("VFX/HighwayPalette");
            if (!data || !shader) return null;
            var icon = new GameObject("Skill load").AddComponent<SkillIcon>();
            icon.transform.SetParent(parent, false);
            icon.paint = new Material(shader) { name = "Skill load ink" };
            icon.paint.SetFloat("_Cull", (float)CullMode.Back);        // the ink line is a hull that shows only its inside
            using (var reader = new BinaryReader(new MemoryStream(data.bytes)))
                for (int i = 0; i < 3; i++)
                {
                    icon.tokens[i] = new Sheet(reader).Whole("Skill " + i);
                    icon.still[i] = new Sheet(reader).Whole("Load " + i);
                    icon.moving[i] = new Sheet(reader).Whole("Moving load " + i);
                    icon.pivots[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                }
            icon.load = new GameObject("Load").transform;
            icon.load.SetParent(icon.transform, false);
            icon.token = icon.Part("Token", icon.transform);
            icon.frame = icon.Part("Frame", icon.load);
            icon.part = icon.Part("Part", icon.load);
            icon.twin = icon.Part("Twin", icon.load);
            icon.Hide();
            return icon;
        }

        private sealed class Sheet
        {
            internal readonly List<Vector3> Points = new List<Vector3>();
            internal readonly List<Color32> Colors = new List<Color32>();
            internal readonly List<ushort> Indices = new List<ushort>();

            internal Sheet(BinaryReader reader)
            {
                int count = reader.ReadInt32(), length = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    Points.Add(new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
                    Colors.Add(new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte()));
                }
                for (int i = 0; i < length; i++) Indices.Add(reader.ReadUInt16());
            }

            internal Mesh Whole(string label)
            {
                var mesh = new Mesh { name = label };
                mesh.SetVertices(Points);
                mesh.SetColors(Colors);
                mesh.SetTriangles(Indices, 0);
                mesh.UploadMeshData(true);
                return mesh;
            }
        }

        private MeshFilter Part(string label, Transform parent)
        {
            var piece = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            piece.transform.SetParent(parent, false);
            var skin = piece.GetComponent<MeshRenderer>();
            skin.sharedMaterial = paint;
            skin.shadowCastingMode = ShadowCastingMode.Off;
            skin.receiveShadows = false;
            return piece.GetComponent<MeshFilter>();
        }

        internal void OnTruck(int skill, BaseVehicle car)
        {
            kind = skill;
            frame.sharedMesh = still[kind];
            part.sharedMesh = twin.sharedMesh = moving[kind];
            truck = car;
            version = car.SpawnVersion;
            body = car.transform.Find("VisualModel");
            if (!body) body = car.transform;
            rider = null;
            Show(true, false);
            twin.gameObject.SetActive(kind == 1);
            LateUpdate();
        }

        /// Hops over to the rider and stays at the shoulder until the jump that spends it.
        internal void OnRider(int skill, Transform owner)
        {
            kind = skill;
            token.sharedMesh = tokens[kind];
            if (!truck) spot = owner.position + Vector3.up * 2f;
            truck = null;
            rider = owner;
            since = Time.time;
            Show(false, true);
            LateUpdate();
        }

        internal void Hide()
        {
            truck = null;
            rider = null;
            Show(false, false);
        }

        private void Show(bool onTruck, bool onRider)
        {
            load.gameObject.SetActive(onTruck);
            token.gameObject.SetActive(onRider);
        }

        private void LateUpdate()
        {
            float t = Time.time;
            if (rider)
            {
                float fly = Mathf.SmoothStep(0f, 1f, (t - since) / FlySeconds);
                Vector3 at = Vector3.Lerp(spot, rider.position + new Vector3(1.3f, 2f + .07f * Mathf.Sin(t * 4f), 0f), fly);
                at.y += 1.3f * Mathf.Sin(fly * Mathf.PI);
                token.transform.SetPositionAndRotation(at, Quaternion.Euler(14f, 24f * Mathf.Sin(t * 2.4f), 5f * Mathf.Sin(t * 3.1f)));
                token.transform.localScale = Vector3.one * Mathf.Lerp(TokenSize * 2f, TokenSize, fly);
                return;
            }
            if (!truck || !body) return;
            // A truck that got away or crashed keeps its load for as long as it can be seen.
            if (!truck.isActiveAndEnabled || truck.SpawnVersion != version) { Hide(); return; }
            load.SetPositionAndRotation(body.position, body.rotation);
            spot = body.TransformPoint(0f, 2.6f, -1.5f);
            // A little larger far away, so it can be told apart before the lane has to be chosen.
            float size = 1f;
            if (view || (view = Camera.main))
                size = Mathf.Lerp(1f, FarGrowth, Mathf.InverseLerp(30f, 90f, Vector3.Distance(view.transform.position, spot)));
            load.localScale = new Vector3(size, size, 1f);
            Vector3 pivot = pivots[kind];
            Quaternion turn = Quaternion.identity;
            Vector3 stretch = Vector3.one;
            if (kind == 0)
            {
                float squeeze = .18f * (1f - Mathf.Abs(Mathf.Sin(t * 5.5f)));       // quick at the bottom, slow at the top
                stretch = new Vector3(1f + squeeze * .35f, 1f - squeeze, 1f + squeeze * .35f);
            }
            else if (kind == 1) turn = Quaternion.Euler(0f, 0f, -3f + 13f * Mathf.Sin(t * 7f));
            else turn = Quaternion.Euler(5f * Mathf.Sin(t * 3.7f), 0f, 13f * Mathf.Sin(t * 3f));
            part.transform.SetLocalPositionAndRotation(pivot, turn);
            part.transform.localScale = stretch;
            if (kind != 1) return;
            twin.transform.SetLocalPositionAndRotation(new Vector3(-pivot.x, pivot.y, pivot.z), Quaternion.Inverse(turn));
            twin.transform.localScale = new Vector3(-1f, 1f, 1f);
        }

        private void OnDestroy()
        {
            foreach (var set in new[] { tokens, still, moving })
                foreach (var mesh in set) if (mesh) Destroy(mesh);
            if (paint) Destroy(paint);
        }
    }
}
