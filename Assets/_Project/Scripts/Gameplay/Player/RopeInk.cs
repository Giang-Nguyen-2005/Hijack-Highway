using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Player
{
    /// A brush-drawn outline behind the swing rope: a thin dark edge everywhere, and a few stretches where the ink
    /// swells, frays into bristles and throws small drops. One mesh facing the lens, drawn just behind the rope.
    internal sealed class RopeInk
    {
        private const int Samples = 96, Drops = 18;
        private readonly Vector3[] verts = new Vector3[Samples * 2 + Drops * 4];
        private readonly Mesh mesh;
        private readonly Material paint;

        internal RopeInk(Shader toon)
        {
            paint = new Material(toon) { name = "Rope ink" };
            paint.SetColor("_Color", GrappleComicFX.Ink);
            paint.SetColor("_Glow", Color.black);
            paint.SetFloat("_Stripe", 0f);
            mesh = new Mesh { name = "Rope ink" };
            mesh.MarkDynamic();
            var tris = new int[(Samples - 1) * 6 + Drops * 6];
            int k = 0;
            for (int i = 0; i < Samples - 1; i++)
            {
                int a = i * 2;
                tris[k++] = a; tris[k++] = a + 2; tris[k++] = a + 1;
                tris[k++] = a + 1; tris[k++] = a + 2; tris[k++] = a + 3;
            }
            for (int i = 0; i < Drops; i++)
            {
                int a = Samples * 2 + i * 4;
                tris[k++] = a; tris[k++] = a + 1; tris[k++] = a + 2;
                tris[k++] = a; tris[k++] = a + 2; tris[k++] = a + 3;
            }
            var normals = new Vector3[verts.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.triangles = tris;
        }

        internal void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(paint);
        }

        private static float Hash(float n)
        {
            n = Mathf.Sin(n * 12.9898f) * 43758.547f;
            return n - Mathf.Floor(n);
        }

        /// How much the ink swells here. metres is counted from the hook, so the strokes stay on the rope as it reels in.
        private static float Swell(float metres, int side) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, .85f,
            Mathf.Sin(metres * (side < 0 ? 1.15f : .87f) + (side < 0 ? .6f : 2.9f))));

        /// path runs from the hand to the hook.
        internal void Draw(Vector3[] path, int count, float radius, Camera view, int layer)
        {
            if (view == null || count < 2) return;
            Vector3 eye = view.transform.position, min = path[0], max = path[0];
            float length = Vector3.Distance(path[0], path[count - 1]);
            float redraw = Mathf.Floor(Time.unscaledTime * 9f) % 4f;           // redrawn like a hand-inked cel
            for (int i = 0; i < Samples; i++)
            {
                float t = i / (Samples - 1f);
                Vector3 c = Point(path, count, t), way = Point(path, count, t + .02f) - Point(path, count, t - .02f);
                Vector3 look = (c - eye).normalized, side = Vector3.Cross(way, look).normalized;
                c += look * (radius * 1.5f);
                float metres = (1f - t) * length, calm = Mathf.SmoothStep(0f, 1f, t / .14f);   // keep his hand clear
                for (int e = -1; e <= 1; e += 2)
                {
                    float bristle = Hash(i * 1.7f + e * 31f + redraw * 7.3f);
                    float w = radius * (1.42f + .16f * bristle + calm * Swell(metres, e) * (.75f + 1.5f * bristle * bristle));
                    verts[i * 2 + (e < 0 ? 0 : 1)] = c + side * (e * w);
                }
                min = Vector3.Min(min, c); max = Vector3.Max(max, c);
            }
            for (int i = 0; i < Drops; i++)
            {
                int a = Samples * 2 + i * 4, e = (i & 1) == 0 ? -1 : 1;
                float t = .16f + .82f * (i + Hash(i + 3f)) / Drops;
                Vector3 c = Point(path, count, t), way = (Point(path, count, t + .02f) - Point(path, count, t - .02f)).normalized;
                Vector3 look = (c - eye).normalized, side = Vector3.Cross(way, look).normalized;
                float size = radius * (.30f + .55f * Hash(i * 5f + 1f)) * Swell((1f - t) * length, e);
                c += look * (radius * 1.5f) + side * (e * radius * (3.3f + 2.2f * Hash(i * 9f + redraw)));
                verts[a] = c - way * (size * 1.7f); verts[a + 1] = c + side * size;
                verts[a + 2] = c + way * (size * 1.7f); verts[a + 3] = c - side * size;
            }
            mesh.vertices = verts;
            var bounds = new Bounds((min + max) * .5f, max - min + Vector3.one * (radius * 14f));
            mesh.bounds = bounds;
            Graphics.RenderMesh(new RenderParams(paint)
            {
                camera = view, layer = layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off, worldBounds = bounds
            }, mesh, 0, Matrix4x4.identity);
        }

        private static Vector3 Point(Vector3[] path, int count, float t)
        {
            float f = Mathf.Clamp01(t) * (count - 1);
            int i = Mathf.Min((int)f, count - 2);
            return Vector3.Lerp(path[i], path[i + 1], f - i);
        }
    }
}