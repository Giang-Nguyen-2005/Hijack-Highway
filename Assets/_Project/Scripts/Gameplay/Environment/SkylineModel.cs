using System.IO;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    internal enum SkySite { Downtown, Coast, Industrial, Neon, Highway, Courier }

    // Compact rigid parts exported by Tools/Blender/Skyline/bake_game.py.
    internal sealed class SkylineModel
    {
        internal sealed class Shape
        {
            internal readonly Vector3[] points;
            internal readonly Color32[] colors;
            internal readonly int[] indices;

            internal Shape(BinaryReader r)
            {
                points = new Vector3[r.ReadInt32()];
                colors = new Color32[points.Length];
                indices = new int[r.ReadInt32()];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    colors[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                }
                for (int i = 0; i < indices.Length; i++) indices[i] = r.ReadUInt16();
            }
        }

        private static readonly SkylineModel[] cache = new SkylineModel[6];
        internal static SkylineModel Get(SkySite site) => cache[(int)site] ??= new SkylineModel(site);
        internal readonly Shape body, moving;
        internal readonly int socket;
        private readonly Vector3[] contacts = new Vector3[61];
        internal readonly Matrix4x4[][] poses;
        private SkylineModel(SkySite site)
        {
            var data = Resources.Load<TextAsset>("Grapple/Skyline/" + site);
            using var r = new BinaryReader(new MemoryStream(data.bytes));
            body = new Shape(r);
            moving = new Shape(r);
            poses = new Matrix4x4[r.ReadInt32()][];
            socket = r.ReadInt32();
            for (int part = 0; part < poses.Length; part++)
            {
                var frames = poses[part] = new Matrix4x4[61];
                for (int f = 0; f <= 60; f++)
                {
                    var matrix = Matrix4x4.identity;
                    for (int k = 0; k < 12; k++) matrix[k / 4,k % 4] = r.ReadSingle();
                    // Rotor spin runs continuously, even when hovering between authored beats.
                    if (site == SkySite.Courier && part >= 1 && part <= 4)
                        matrix = poses[0][f].inverse * matrix;
                    frames[f] = matrix;
                }
            }
            for (int f = 0; f < contacts.Length; f++)
                contacts[f] = poses[socket][f].MultiplyPoint3x4(Vector3.back * .36f);
        }

        internal Vector3 SocketAt(float frame)
        {
            int f = Mathf.Clamp((int)frame, 0, 59);
            return Vector3.Lerp(contacts[f], contacts[f+1], frame - f);
        }

        internal Mesh CreateMovingMesh()
        {
            var uv = new Vector2[moving.points.Length];
            for (int i = 0; i < uv.Length; i++) uv[i].x = moving.colors[i].a;
            return new Mesh {name = "Skyline mechanism", vertices = moving.points,
                colors32 = moving.colors, uv = uv, triangles = moving.indices};
        }

        internal Matrix4x4 Sample(int part, float frame)
        {
            var track = poses[part];
            int f = Mathf.Clamp((int)frame, 0, 59);
            float t = Mathf.Clamp01(frame - f);
            if (t <= 0f) return track[f];
            if (t >= 1f) return track[f+1];
            var m = track[f];
            for (int row = 0; row < 3; row++)
                m.SetRow(row, Vector4.LerpUnclamped(m.GetRow(row), track[f+1].GetRow(row), t));
            return m;
        }
    }

    internal struct SkyAnchor
    {
        internal SkySite site;
        internal Matrix4x4 world;
        internal float frame, visibility, spin, load;
        private bool released;
        private float exitScale;
        internal float Pulse => released ? 0f : Mathf.Clamp01(1f - Mathf.Abs(frame - 16f) / 5f);

        internal Vector3 Contact()
        {
            var model = SkylineModel.Get(site);
            return world.MultiplyPoint3x4(model.SocketAt(frame));
        }

        internal void Animate(float age, float dt, float dz, bool attached, bool latched, bool passed, int order)
        {
            bool drone = site == SkySite.Courier;
            if (frame == 20f && !drone && !passed && !released) return;
            float open = Mathf.Clamp01((77f - dz) / 23f);
            if (order > 0) open = Mathf.Min(open, Mathf.Clamp01((age - .08f * order) / .36f));
            if (attached || order == 0) open = 1f;
            if (!released && !attached && passed)
            {
                released = true;
                exitScale = visibility;
                if (frame >= 19f) frame = 43f;
            }
            if (released)
            {
                if (frame >= 43f)
                {
                    frame = Mathf.MoveTowards(frame, 60f, dt * 31f);
                    visibility = exitScale * (1f - Mathf.SmoothStep(0f,1f,(frame-49f)/11f));
                }
                else visibility = Mathf.MoveTowards(visibility, 0f, dt * 5f);
            }
            else
            {
                visibility = Mathf.SmoothStep(0f,1f,open * 2f);
                float target = 20f * open;
                if (latched) load += dt;
                if (drone && latched) target = Mathf.Min(43f, 24f + load * 30f);
                frame = Mathf.MoveTowards(frame, target, dt * 42f);
            }
            // 7 full turns in a period at the baked 0.79 radians per frame.
            if (drone) spin = Mathf.Repeat(age * 30f, 14f * Mathf.PI / .79f);
        }
    }
}
