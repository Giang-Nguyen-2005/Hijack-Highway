using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Player
{
    /// The comic paper rings of the rope swing. The drawing is the hand-made sheet; its movement is computed every frame,
    /// so it swells, closes around the rider, springs open behind him and breaks without stepping from picture to picture.
    internal sealed class PaperRingVFX
    {
        private const string Folder = "Grapple/PaperRing/";
        private const float Size = 6.50f;                                   // metres across the whole drawing
        private const float Reach = 9f;                                     // the ring starts to answer him this far out
        private const float CrackAt = .07f, BreakAt = .15f, BreakSeconds = .26f, MissSeconds = .26f;
        private const int Pieces = 6, Steps = 14;
        private static readonly int ShapeId = Shader.PropertyToID("_Shape"), StateId = Shader.PropertyToID("_State"),
            DimId = Shader.PropertyToID("_Dim");
        // It leans back toward the lens: its lower rim passes in front of the rider, its upper rim behind him.
        private const float Lean = 26f, LeanClosed = 36f;

        private struct Gone { public Vector3 point; public float age, scale; public bool gold, missed; }

        private readonly Material paint;
        private readonly Mesh band;
        private readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
        private readonly Gone[] gone = new Gone[8];

        internal bool Ready => paint != null && band != null;

        internal bool Busy
        {
            get
            {
                for (int i = 0; i < gone.Length; i++) if (gone[i].age < BreakAt + BreakSeconds) return true;
                return false;
            }
        }

        internal PaperRingVFX()
        {
            for (int i = 0; i < gone.Length; i++) gone[i].age = 9f;
            var shader = Resources.Load<Shader>(Folder + "PaperRingSmooth");
            var green = Resources.Load<Texture2D>(Folder + "SkyPaperRing");
            var gold = Resources.Load<Texture2D>(Folder + "GoldPaperRing");
            if (shader == null || !shader.isSupported || green == null || gold == null) return;
            paint = new Material(shader) { name = "Paper ring" };
            paint.SetTexture("_MainTex", green);
            paint.SetTexture("_GoldTex", gold);
            band = Build();
        }

        internal void Dispose()
        {
            if (paint != null) Object.Destroy(paint);
            if (band != null) Object.Destroy(band);
        }

        /// How closed the ring is around a rider this far in front of it, 0 to 1.
        internal static float Closing(float ahead) => Mathf.Clamp01(1f - ahead / Reach);

        /// turn: how far gold has swept round a green ring. closing: 0 waiting, 1 tight around the rider.
        internal void Draw(Camera view, int layer, Vector3 center, bool gold, float fade, float scale, float turn, float closing)
        {
            if (!Ready || view == null || fade <= .01f) return;
            // A small swell first, then it draws together, quicker and quicker.
            float tight = closing * closing * (3f - 2f * closing);
            float hole = 1f + .10f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, closing * 2f)) - .38f * tight * tight;
            Render(view, layer, center, scale, Mathf.Lerp(Lean, LeanClosed, tight), hole, 1f + .30f * tight, 1f, 1f,
                gold ? 1f : Mathf.Min(turn, 1f) * .93f, 0f, 0f, fade, 0f);
        }

        internal void Pass(Vector3 point, bool gold, float scale) => Add(new Gone { point = point, gold = gold, scale = scale });
        internal void Miss(Vector3 point, bool gold, float scale) => Add(new Gone { point = point, gold = gold, scale = scale, missed = true });

        private void Add(Gone item)
        {
            int slot = 0;
            for (int i = 1; i < gone.Length; i++) if (gone[i].age > gone[slot].age) slot = i;
            gone[slot] = item;
        }

        internal void DrawGone(Camera view, int layer, float dt)
        {
            if (!Ready || view == null) return;
            for (int i = 0; i < gone.Length; i++)
            {
                ref Gone g = ref gone[i];
                if (g.age >= (g.missed ? MissSeconds : BreakAt + BreakSeconds)) { g.age = 9f; continue; }
                float t = g.age;
                g.age += dt;
                if (g.missed)
                {
                    float k = t / MissSeconds;
                    Render(view, layer, g.point + Vector3.down * (3f * k * k), g.scale, Lean, 1f - .25f * k, 1f - .3f * k, 1f, 1f,
                        g.gold ? 1f : 0f, 0f, 0f, 1f - k * k, k);
                    continue;
                }
                // It stands where it is while he goes on: springs open past its size, swings back, cracks, falls apart.
                float spring = Mathf.Exp(-t * 15f), swing = Mathf.Cos(t * 34f);
                float hole = 1.10f - .48f * spring * swing, thick = .94f + .36f * spring * swing;
                float skew = .12f * spring * Mathf.Sin(t * 34f);
                Render(view, layer, g.point, g.scale, LeanClosed, hole, thick, 1f + skew, 1f - skew, g.gold ? 1f : 0f,
                    Mathf.Clamp01((t - CrackAt) / (BreakAt - CrackAt)), Mathf.Clamp01((t - BreakAt) / BreakSeconds), 1f, 0f);
            }
        }

        private void Render(Camera view, int layer, Vector3 center, float scale, float lean, float hole, float thick,
            float wide, float high, float sweep, float crack, float apart, float alpha, float dim)
        {
            props.SetVector(ShapeId, new Vector4(hole, thick, wide, high));
            props.SetVector(StateId, new Vector4(sweep, crack, apart, alpha));
            props.SetFloat(DimId, dim);
            var rp = new RenderParams(paint)
            {
                camera = view,
                layer = layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                worldBounds = new Bounds(center, Vector3.one * (Size * 2.6f)),
                matProps = props
            };
            Graphics.RenderMesh(rp, band, 0, Matrix4x4.TRS(center, Quaternion.Euler(lean, 0f, 0f), Vector3.one * (Size * scale)));
        }

        /// A flat band in six pieces of uneven length; the shader places it.
        private static Mesh Build()
        {
            var dirs = new List<Vector3>(); var a = new List<Vector4>(); var b = new List<Vector2>(); var tris = new List<int>();
            float[] cuts = { 0f, .15f, .34f, .48f, .67f, .81f, 1f };
            for (int p = 0; p < Pieces; p++)
            {
                float middle = (cuts[p] + cuts[p + 1]) * Mathf.PI;
                var out2 = new Vector2(Mathf.Sin(middle), Mathf.Cos(middle));
                float seed = (p * 5 % Pieces) / (Pieces - 1f);
                for (int i = 0; i <= Steps; i++)
                {
                    float across = i / (float)Steps, turn = Mathf.Lerp(cuts[p], cuts[p + 1], across), angle = turn * Mathf.PI * 2f;
                    for (int side = 0; side < 2; side++)
                    {
                        dirs.Add(new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), side == 0 ? .255f : .485f));
                        a.Add(new Vector4(turn, across, out2.x, out2.y));
                        b.Add(new Vector2(seed, 0f));
                    }
                    if (i == Steps) continue;
                    int v = dirs.Count - 2;
                    tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                    tris.Add(v + 2); tris.Add(v + 1); tris.Add(v + 3);
                }
            }
            var mesh = new Mesh { name = "Paper ring band" };
            mesh.SetVertices(dirs);
            mesh.SetUVs(0, a);
            mesh.SetUVs(1, b);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 3f);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}