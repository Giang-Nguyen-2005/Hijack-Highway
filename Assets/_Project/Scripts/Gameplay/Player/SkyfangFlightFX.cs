using System.Collections.Generic;
using HijackHighway.Gameplay.Player.PlayerFSM;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Player
{
    /// <summary>
    /// Draws Skyfang Striker's flight in the cel print of SkyfangInk.shader: her ink wings, the shark (shadow under the road,
    /// back fin, body with a mouth that opens), the water round it, splashes, splinters, the dark before the leap and the speed lines.
    /// Everything is one mesh rebuilt each frame from SkyfangHunt.cs, only while the skill is on screen.
    /// Runs after PlayerVisualAnimator and the camera, so bones and lens are final for the frame.
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(20)]
    internal sealed class SkyfangFlightFX : MonoBehaviour
    {
        const float Pi = Mathf.PI, Tau = Mathf.PI * 2f, Length = SkyfangHunt.Length;

        // Linear colours of the print, the same as in SkyfangInk.shader.
        static readonly Color Ink = new(.0029f, .0254f, .1011f), Deep = new(.0050f, .0564f, .1975f), Mid = new(.0242f, .2158f, .4878f);
        static readonly Color Pale = new(.3297f, .6800f, .8277f), Foam = new(1f, .957f, .8745f), White = new(.95f, .95f, .92f);
        static readonly Color Aqua = new(.0582f, .5605f, .7969f), Blue = new(.0242f, .2801f, .5605f), Dark = new(.0097f, .1220f, .3250f), Sea = new(.0342f, .4151f, .6941f);
        static readonly Color Gold = new(1f, .52f, .06f), Red = new(.13f, .004f, .018f), Rose = new(.62f, .05f, .07f);
        static readonly Color Shape = new(.0016f, .0140f, .0556f), Curl = new(.0412f, .3882f, .6424f);
        static readonly Color WInk = Ink;

        static float Ss(float a, float b, float x) => SkyfangHunt.Ease(a, b, x);
        static float Pow(float x, float p) => Mathf.Pow(Mathf.Max(0f, x), p);
        static float Frac(float x) => x - Mathf.Floor(x);
        static float Hump(float t) => Mathf.Max(0f, Mathf.Sin(t * Pi));
        static float Dice(int seed, int k)
        {
            uint h = unchecked((uint)(seed * 374761393 + k * 668265263));
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
        }
        static Vector3 Unit(Vector3 v) => SkyfangHunt.Unit(v);
        static Vector3 Spline(float[] t, Vector3[] k, float u)
        {
            int n = t.Length, i = 0;
            while (i < n - 2 && u >= t[i + 1]) i++;
            Vector3 M(int q)
            {
                if (q == 0) return (k[1] - k[0]) / (t[1] - t[0]);
                if (q == n - 1) return (k[n - 1] - k[n - 2]) / (t[n - 1] - t[n - 2]);
                float a = t[q] - t[q - 1], b = t[q + 1] - t[q];
                return (a * a * k[q + 1] + (b * b - a * a) * k[q] - b * b * k[q - 1]) / (a * b * (a + b));
            }
            float h = t[i + 1] - t[i], x = (u - t[i]) / h, x2 = x * x, x3 = x2 * x;
            return (2 * x3 - 3 * x2 + 1) * k[i] + (x3 - 2 * x2 + x) * h * M(i) + (3 * x2 - 2 * x3) * k[i + 1] + (x3 - x2) * h * M(i + 1);
        }


        // ------------------------------------------------------------------ foam ball
        static readonly Vector3[] BallPoints;
        static readonly int[] BallFaces;
        static SkyfangFlightFX()
        {
            float g = (1f + Mathf.Sqrt(5f)) * .5f;
            var p = new List<Vector3>
            {
                new(-1,g,0), new(1,g,0), new(-1,-g,0), new(1,-g,0),
                new(0,-1,g), new(0,1,g), new(0,-1,-g), new(0,1,-g),
                new(g,0,-1), new(g,0,1), new(-g,0,-1), new(-g,0,1)
            };
            for (int i = 0; i < 12; i++) p[i] = p[i].normalized;
            int[] f =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            // Keep 12-vertex icosahedron (20 tris) for super-fast mobile foam balls!
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 a = p[f[i]], b = p[f[i + 1]], c = p[f[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a) < 0f)
                    (f[i + 1], f[i + 2]) = (f[i + 2], f[i + 1]);
            }
            BallPoints = p.ToArray();
            BallFaces = f;
        }

        // ------------------------------------------------------------------ one mesh: print, ink lines, veil
        readonly List<Vector3> verts = new(7000), norms = new(7000);
        readonly List<Color> cols = new(7000);
        readonly List<Vector4> uv0 = new(7000);
        readonly List<Vector2> uv1 = new(7000);
        readonly List<int> tris = new(16000), inkTris = new(10000), veilTris = new(5000);

        GameObject fxNode;
        Mesh mesh;
        MeshRenderer meshView;
        Material solidMat, inkMat, veilMat;
        bool visible;
        int prime = 2;

        PlayerController controller;
        Transform hips, neck, chest, upL, upR;
        readonly Transform[] armL = new Transform[4], armR = new Transform[4];

        Vector3 origin, eyePos, eyeRight, eyeUp, eyeForward;
        float clock;
        SkyfangHunt hunt;

        struct TipMark { internal float t; internal Vector3 left, right; }
        readonly List<TipMark> tipTrail = new(20);

        // Scratch, so nothing is allocated while flying.
        readonly Vector3[] line = new Vector3[80], bandA = new Vector3[80], bandB = new Vector3[80];
        readonly float[] wide = new float[80];
        readonly Vector3[] L = new Vector3[4], R = new Vector3[4], wingKey = new Vector3[6], wingEdge = new Vector3[19];
        readonly Vector3[] grid = new Vector3[24 * 19], sheet = new Vector3[6 * 48], ways = new Vector3[48], sides = new Vector3[48];
        readonly float[] walls = new float[48];

        internal static SkyfangFlightFX Attach(PlayerController player, Animator rig)
        {
            if (player == null || rig == null || !rig.isHuman) return null;
            var fx = player.GetComponent<SkyfangFlightFX>();
            if (fx == null) fx = player.gameObject.AddComponent<SkyfangFlightFX>();
            fx.Bind(player, rig);
            return fx;
        }

        internal static void Detach(PlayerController player)
        {
            if (player == null) return;
            var fx = player.GetComponent<SkyfangFlightFX>();
            if (fx != null) Destroy(fx);
        }

        private void Bind(PlayerController player, Animator rig)
        {
            controller = player;
            Transform B(HumanBodyBones b) => rig.GetBoneTransform(b);
            hips = B(HumanBodyBones.Hips);
            neck = B(HumanBodyBones.Neck) ?? B(HumanBodyBones.Head);
            chest = B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine);
            upL = B(HumanBodyBones.LeftUpperLeg);
            upR = B(HumanBodyBones.RightUpperLeg);
            armL[0] = B(HumanBodyBones.LeftUpperArm); armL[1] = B(HumanBodyBones.LeftLowerArm);
            armL[2] = B(HumanBodyBones.LeftHand);     armL[3] = B(HumanBodyBones.LeftMiddleProximal) ?? armL[2];
            armR[0] = B(HumanBodyBones.RightUpperArm); armR[1] = B(HumanBodyBones.RightLowerArm);
            armR[2] = B(HumanBodyBones.RightHand);     armR[3] = B(HumanBodyBones.RightMiddleProximal) ?? armR[2];

            if (fxNode != null) return;
            var shader = Resources.Load<Shader>("VFX/SkyfangInk");
            if (shader == null || !shader.isSupported) return;

            HijackHighway.Systems.Audio.AudioService.LoadShark();

            // After the road and the cars; the veil darkens those first, the print goes on top of it.
            veilMat = new Material(shader) { name = "Skyfang Flight Veil", renderQueue = 2508 };
            veilMat.SetFloat("_Src", (float)BlendMode.SrcAlpha);
            veilMat.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
            veilMat.SetFloat("_ZWrite", 0f);
            solidMat = new Material(shader) { name = "Skyfang Flight Print", renderQueue = 2510 };
            inkMat = new Material(shader) { name = "Skyfang Flight Ink", renderQueue = 2511 };
            inkMat.SetFloat("_Ink", 1f);
            inkMat.SetFloat("_Cull", (float)CullMode.Front);

            mesh = new Mesh { name = "Skyfang Flight FX" };
            mesh.MarkDynamic();
            fxNode = new GameObject("SkyfangFlightFX");
            fxNode.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshView = fxNode.AddComponent<MeshRenderer>();
            meshView.sharedMaterials = new[] { solidMat, inkMat, veilMat };
            meshView.shadowCastingMode = ShadowCastingMode.Off;
            meshView.receiveShadows = false;
            meshView.lightProbeUsage = LightProbeUsage.Off;
            meshView.reflectionProbeUsage = ReflectionProbeUsage.Off;
            meshView.enabled = false;
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (solidMat != null) Destroy(solidMat);
            if (inkMat != null) Destroy(inkMat);
            if (veilMat != null) Destroy(veilMat);
            if (fxNode != null) Destroy(fxNode);
        }

        private void LateUpdate()
        {
            if (fxNode == null || controller == null || hips == null) return;
            if (prime > 0) { Prime(); return; }
            var jump = controller.JumpingState;
            hunt = jump?.Hunt;
            if (hunt == null) return;
            bool flying = controller.CurrentState == jump && jump.IsSkyfangFlight;
            float real = Time.timeScale > 0f ? Mathf.Min(.05f, Time.unscaledDeltaTime) : 0f, world = Mathf.Min(.05f, Time.deltaTime);
            if (flying || hunt.Sinking || hunt.Wet)
            {
                hunt.Tick(real, world);
                hunt.StepSink(world);                                 // goes on after she has landed
            }
            if (flying) jump.PoseHeldCar();
            else tipTrail.Clear();
            var cam = Camera.main;
            if (cam == null || !flying && !hunt.Sinking && !hunt.Wet) { HideMesh(); return; }

            // Local height equals height over the road, so the shader cuts the shark off cleanly at the surface.
            var at = controller.transform.position;
            origin = new Vector3(at.x, 0f, at.z);
            fxNode.transform.SetPositionAndRotation(origin, Quaternion.identity);
            var lens = cam.transform;
            eyePos = lens.position; eyeRight = lens.right; eyeUp = lens.up; eyeForward = lens.forward;
            clock = hunt.Clock;
            solidMat.SetFloat("_Clock", clock);

            ClearMesh();
            Draw(jump, flying);
            UploadMesh();
        }

        // The first draw with a shader waits until the driver has compiled it (0.1 s on a laptop). That wait is spent here,
        // on one empty triangle while the lobby loads, instead of in the frame where she takes off.
        private void Prime()
        {
            if (Camera.main == null) return;
            if (prime-- < 2) { HideMesh(); return; }
            fxNode.transform.position = origin = controller.transform.position;
            ClearMesh();
            int dot = Add(origin, Vector3.up, Color.black);
            for (int i = 0; i < 3; i++) { tris.Add(dot); inkTris.Add(dot); veilTris.Add(dot); }
            UploadMesh();
        }

        private void Draw(SlowMoJumpingState jump, bool flying)
        {
            if (flying)
            {
                DrawVeil();
                DrawWings(jump);
                if (hunt.Shadow) DrawShadow();
            }
            if (hunt.Body || hunt.Sinking)
            {
                float open = hunt.Sinking ? 1f - Ss(.75f, 1.1f, hunt.SinkAge) : hunt.Riding ? 1f : Ss(134f, 142f, hunt.Beat);
                if (open > .01f) DrawPool(open);
                if (hunt.Beat >= 180f || hunt.Sinking) DrawWake();
                DrawSunk();
                DrawShark();
            }
            for (int i = 0; i < hunt.Crowns.Length; i++) if (hunt.Crowns[i].age > 0f) DrawCrown(hunt.Crowns[i]);
            for (int i = 0; i < hunt.Wreckage.Length; i++) if (hunt.Wreckage[i].age > 0f) DrawChips(hunt.Wreckage[i]);
            if (flying) DrawStrike(jump);
        }

        // ------------------------------------------------------------------ low-level mesh pieces
        void ClearMesh() { verts.Clear(); norms.Clear(); cols.Clear(); uv0.Clear(); uv1.Clear(); tris.Clear(); inkTris.Clear(); veilTris.Clear(); }
        void HideMesh() { if (!visible) return; visible = meshView.enabled = false; }

        int Add(Vector3 worldPos, Vector3 worldNorm, Color tint, Vector4 data = default, float inkW = 0f, float inkBack = 0f)
        {
            verts.Add(worldPos - origin);
            norms.Add(worldNorm);
            cols.Add(tint);
            uv0.Add(data);
            uv1.Add(new Vector2(inkW, inkBack));
            return verts.Count - 1;
        }
        void Tri(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); }
        void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        void Sheet(int first, int rows, int wideCols, bool closed, bool outlined)
        {
            int m = (rows / 2) * wideCols + first - (rows > 1 ? wideCols : 0);
            int w = closed ? wideCols : wideCols - 1;
            var q = Vector3.Cross(verts[m + 1] - verts[m], verts[m + wideCols] - verts[m]);
            bool turn = Vector3.Dot(q, norms[m] + norms[m + 1]) < 0f;
            for (int i = 0; i < rows - 1; i++)
                for (int j = 0; j < w; j++)
                {
                    int a = first + i * wideCols + j;
                    int b = first + i * wideCols + (j + 1) % wideCols;
                    int e = b + wideCols, f = a + wideCols;
                    if (turn) Quad(a, f, e, b); else Quad(a, b, e, f);
                    if (!outlined) continue;
                    inkTris.Add(a); inkTris.Add(turn ? f : b); inkTris.Add(e);
                    inkTris.Add(a); inkTris.Add(e); inkTris.Add(turn ? b : f);
                }
        }

        Vector3 TowardEye(Vector3 worldP, float lift) => worldP + Unit(eyePos - worldP) * lift;

        void Stroke(int n, Color tint, float lift, float ink = 0f)
        {
            for (int pass = ink > 0f ? 0 : 1; pass < 2; pass++)
            {
                int first = verts.Count;
                for (int i = 0; i < n; i++)
                {
                    var dir = line[Mathf.Min(n - 1, i + 1)] - line[Mathf.Max(0, i - 1)];
                    var side = Unit(Vector3.Cross(dir, eyePos - line[i])) * (wide[i] + (pass == 0 ? ink : 0f));
                    float l = pass == 0 ? lift - .008f : lift;
                    Color c = pass == 0 ? WInk : tint;
                    Add(TowardEye(line[i] + side, l), default, c);
                    Add(TowardEye(line[i] - side, l), default, c);
                    if (i > 0) Quad(first + 2 * i - 2, first + 2 * i, first + 2 * i + 1, first + 2 * i - 1);
                }
            }
        }

        /// A flat coloured strip between two edges already filled in bandA and bandB.
        void Strip(int n, Color tint)
        {
            int first = verts.Count;
            for (int i = 0; i < n; i++)
            {
                Add(bandA[i], Vector3.up, tint);
                Add(bandB[i], Vector3.up, tint);
                if (i > 0) Quad(first + 2 * i - 2, first + 2 * i, first + 2 * i + 1, first + 2 * i - 1);
            }
        }
        void Fan(int n, Color tint)
        {
            int first = verts.Count;
            for (int i = 0; i < n; i++) { Add(line[i], Vector3.up, tint); if (i > 1) Tri(first, first + i - 1, first + i); }
        }
        void Ball(Vector3 at, float r, Color tint, float inkW = .045f)
        {
            int first = verts.Count;
            for (int i = 0; i < BallPoints.Length; i++) Add(at + BallPoints[i] * r, BallPoints[i], tint, default, Mathf.Min(inkW, r * .45f));
            for (int i = 0; i < BallFaces.Length; i += 3)
            {
                int a = first + BallFaces[i], b = first + BallFaces[i + 1], c = first + BallFaces[i + 2];
                Tri(a, b, c);
                inkTris.Add(a); inkTris.Add(b); inkTris.Add(c);
            }
        }

        void UploadMesh()
        {
            if (verts.Count == 0) { HideMesh(); return; }
            visible = meshView.enabled = true;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(tris, 0, false);
            mesh.SetTriangles(inkTris, 1, false);
            mesh.SetTriangles(veilTris, 2, false);
            mesh.bounds = new Bounds(Vector3.up * 5f, Vector3.one * 90f);
        }

        // ------------------------------------------------------------------ her ink wings
        static readonly float[] KeyT = { 0f, .28f, .52f, .66f, .84f, 1f };
        static readonly float[] CutV = { 0f, .30f, .56f, .80f, 1f };

        void DrawWings(SlowMoJumpingState jump)
        {
            if (armL[0] == null || armR[0] == null || neck == null || upL == null || upR == null) return;
            float spread = jump.SkyfangWings;
            if (jump.IsSkyfangFinalDrop || spread < .05f) { tipTrail.Clear(); return; }
            float age = jump.SkyfangWingOpenAge;
            float open = spread * (age > 0f ? 1f - Mathf.Exp(-16f * age) * Mathf.Cos(23f * age) : 1f);
            if (open < .05f) return;
            for (int i = 0; i < 4; i++) { L[i] = armL[i].position; R[i] = armR[i].position; }
            Vector3 side = Unit(upL.position - upR.position), down = Unit(hips.position - neck.position), back = Unit(Vector3.Cross(down, side));
            float big = open * 1.55f, now = Time.unscaledTime;
            Vector3 body = hips.position;                             // the trail is kept from her body, so it bends with the arms and not with the road
            var mark = new TipMark { t = now };
            const int Nu = 19;

            for (int s = 1; s >= -1; s -= 2)
            {
                var b = s > 0 ? L : R;
                Vector3 armDir = Unit(b[2] - b[0]), chord = Unit(down * .94f + back * .2f - armDir * .05f);
                Vector3 finTip = b[3] + armDir * (.62f * big) + chord * (.72f * big);
                Vector3 finRoot = b[0] - side * (s * .03f) + (chord * .66f + down * .10f) * big + back * .05f;
                wingKey[0] = b[0] + back * .06f;
                wingKey[1] = b[1] + back * .06f + chord * (.03f * big);
                wingKey[2] = b[2] + back * .06f + chord * (.03f * big);
                wingKey[3] = b[3] + armDir * (.20f * big) + chord * (.05f * big);
                wingKey[4] = b[3] + armDir * (.46f * big) + chord * (.30f * big);
                wingKey[5] = finTip;
                if (s > 0) mark.left = finTip - body; else mark.right = finTip - body;

                Vector3 OnFin(float u, float v)
                {
                    u = Mathf.Clamp01(u);
                    var lead = Spline(KeyT, wingKey, u);
                    var trail = finRoot * (1f - u) + finTip * u - chord * (big * Mathf.Sin(Mathf.Pow(u, 1.25f) * Pi) * .24f);
                    float wave = Mathf.Sin(u * 7.5f - clock * .75f + s) * .05f * open * v * Mathf.Sqrt(Hump(Mathf.Clamp01(u * 1.1f)));
                    return lead + (trail - lead) * v + back * (Hump(v) * .06f * Hump(u) + wave);
                }
                for (int i = 0; i < Nu; i++)
                {
                    float u = i / (Nu - 1f);
                    wingEdge[i] = OnFin(u, 1f) + (chord * .9f + armDir * .7f) *
                        (.17f * Mathf.Pow(Frac(u * 5.2f - clock * .055f), 2.2f) * Mathf.Sqrt(Hump(Mathf.Min(1f, u * 1.25f))) * Mathf.Min(1.2f, open));
                }
                Vector3 Cut(int i, int k)
                {
                    float u = i / (Nu - 1f), v = CutV[k];
                    return k == 0 ? OnFin(u, 0f) : k == 4 ? wingEdge[i]
                        : OnFin(u, v + .05f * Mathf.Sin(u * (17f - v * 6f) - clock * .35f + v * 9f) * Mathf.Sin(u * Pi));
                }
                for (int k = 0; k < 4; k++)
                {
                    for (int i = 0; i < Nu; i++) { bandA[i] = Cut(i, k); bandB[i] = Cut(i, k + 1); }
                    Strip(Nu, k == 0 ? Dark : k == 1 ? Blue : k == 2 ? Sea : Aqua);
                }
                line[0] = OnFin(0f, 0f); wide[0] = .024f;
                for (int i = 0; i < Nu; i++) { line[i + 1] = wingEdge[i]; wide[i + 1] = .024f * Mathf.Clamp((1f - i / (Nu - 1f)) / .12f, .05f, 1f); }
                Stroke(Nu + 1, Ink, .010f);
                for (int g = 0; g < 3; g++)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float v = Mathf.Lerp(.35f + .03f * g, .74f - .04f * g, i / 5f);
                        line[i] = OnFin(.20f + .065f * g + .03f * Mathf.Sin(v * 3f), v);
                        wide[i] = .024f * Hump(i / 5f) * open;
                    }
                    Stroke(6, Ink, .016f);
                }
                // White leading edge that runs on into the trail behind the tip.
                int n = 0;
                for (int i = 1; i < Nu; i++)
                {
                    float u = i / (Nu - 1f);
                    line[n] = OnFin(u, .02f);
                    wide[n++] = (.014f + .040f * Mathf.Sin(u * Pi * .62f + .12f)) * open;
                }
                float tipW = wide[n - 1];
                for (int i = jump.IsSkyfangDive || age < .2f ? -1 : tipTrail.Count - 1; i >= 0 && n < 40; i--)
                {
                    float past = now - tipTrail[i].t;
                    if (past <= .002f || past > .16f) continue;
                    line[n] = body + (s > 0 ? tipTrail[i].left : tipTrail[i].right) - Vector3.forward * (10f * past);
                    wide[n++] = tipW * Pow(1f - past / .16f, .8f);
                }
                Stroke(n, Foam, .020f, .018f);
            }
            tipTrail.Add(mark);
            while (tipTrail.Count > 18 || now - tipTrail[0].t > .18f) tipTrail.RemoveAt(0);
        }

        // ------------------------------------------------------------------ the hunter under the road
        static readonly float[] TopA = { 0, .012f, .05f, .11f, .19f, .29f, .40f, .53f, .68f, .80f, .90f, .95f };
        static readonly float[] TopW = { 0, .016f, .040f, .062f, .080f, .088f, .080f, .058f, .034f, .019f, .012f, .010f };
        // Fins from above, root to tip: front edge and back edge as (along, out) pairs.
        static readonly Vector2[][] FloorFins =
        {
            new Vector2[] { new(.235f, .070f), new(.270f, .118f), new(.318f, .165f), new(.375f, .206f), new(.445f, .240f) },
            new Vector2[] { new(.370f, .070f), new(.372f, .112f), new(.388f, .155f), new(.413f, .200f), new(.445f, .240f) },
            new Vector2[] { new(.60f, .040f), new(.645f, .072f), new(.705f, .100f) },
            new Vector2[] { new(.665f, .034f), new(.680f, .062f), new(.705f, .100f) },
            new Vector2[] { new(.90f, 0f), new(.945f, .052f), new(.995f, .110f), new(1.06f, .165f) },
            new Vector2[] { new(.965f, 0f), new(.985f, .038f), new(1.015f, .090f), new(1.06f, .165f) }
        };
        float floorLen;
        // Where the shark has been: x at every half metre of road, so its body bends along its own track and the
        // water it broke stays on the road behind it instead of sliding along.
        const int TrackMarks = 64;
        const float TrackStep = .5f;
        readonly Vector2[] track = new Vector2[TrackMarks];
        int trackNow, trackLen;
        void NoteTrack()
        {
            var at = new Vector2(hunt.ShadowAt.x, hunt.ShadowAt.z);
            float gone = trackLen == 0 ? 99f : at.y - track[trackNow].y;
            if (gone > 5f || gone < -4f) trackLen = 0;
            else if (gone < TrackStep) return;
            trackNow = (trackNow + 1) % TrackMarks;
            track[trackNow] = at;
            trackLen = Mathf.Min(TrackMarks, trackLen + 1);
        }
        float TrackX(float z)
        {
            var near = new Vector2(hunt.ShadowAt.x, hunt.ShadowAt.z);
            for (int i = 0; i < trackLen; i++)
            {
                var far = track[(trackNow - i + TrackMarks) % TrackMarks];
                if (z >= far.y) return z >= near.y ? near.x : Mathf.Lerp(far.x, near.x, (z - far.y) / Mathf.Max(.01f, near.y - far.y));
                near = far;
            }
            return near.x;
        }

        Vector2 FloorWay(float a)
        {
            float z = hunt.ShadowAt.z + (.35f - a) * floorLen;
            return new Vector2(TrackX(z) + Mathf.Sin(clock * .13f - a * 4.4f) * .050f * floorLen * (.15f + Pow(a, 1.4f)), z);
        }
        Vector3 OnFloor(float a, float x, float y)
        {
            Vector2 p = FloorWay(a), d = FloorWay(a - .03f) - FloorWay(a + .03f);
            d /= d.magnitude + 1e-6f;
            return new Vector3(p.x + d.y * x * floorLen, y, p.y - d.x * x * floorLen);
        }
        /// A point below the road, drawn on the road where the eye sees it: it slides under the lane marks like something deep.
        Vector3 Below(float a, float x, float depth)
        {
            var p = OnFloor(a, x, -depth);
            p = eyePos + (p - eyePos) * ((eyePos.y - SeeThrough) / Mathf.Max(1f, eyePos.y + depth));
            p.y = SeeThrough;
            return p;
        }

        const float SeeThrough = .045f, Deepness = .45f;
        readonly float[] fadeA = new float[80], fadeB = new float[80];
        float glaze = 1f;
        /// A see-through strip between bandA and bandB; the road and its lane marks stay visible under it.
        void Glaze(int n, Color tint)
        {
            int first = verts.Count;
            for (int i = 0; i < n; i++)
            {
                tint.a = fadeA[i] * glaze; Add(bandA[i], Vector3.up, tint);
                tint.a = fadeB[i] * glaze; Add(bandB[i], Vector3.up, tint);
                if (i == 0) continue;
                int q = first + 2 * i;
                veilTris.Add(q - 2); veilTris.Add(q); veilTris.Add(q + 1);
                veilTris.Add(q - 2); veilTris.Add(q + 1); veilTris.Add(q - 1);
            }
        }

        void DrawShadow()
        {
            float g = hunt.ShadowSize;
            glaze = 1f - Ss(127f, 136.5f, hunt.Beat);                 // melts away as the real shark comes up
            float rise = hunt.FinRise * glaze;
            floorLen = Length * g;
            NoteTrack();
            float cutZ = hunt.ShadowAt.z + .03f * floorLen, big = g / .5f;

            // Water stirred up around it, thinning out along the way it came.
            const int n = 36;
            float ahead = .60f * floorLen, reach = ahead + 1.5f * floorLen;
            for (int side = -1; side <= 1; side++)
            {
                for (int i = 0; i < n; i++)
                {
                    float v = i / (n - 1f), z = hunt.ShadowAt.z + ahead - v * reach, x = TrackX(z);
                    float half = .27f * floorLen * Pow(Mathf.Sin(Mathf.Min(1f, v * 3.4f) * Pi * .5f), .6f) * (1f - .58f * v * v);
                    half *= 1f + .16f * Mathf.Min(1f, 1.25f / big) * Mathf.Sin(z * 1.9f) + .10f * Mathf.Clamp01(2.2f - big) * Mathf.Sin(z * 4.3f + 1f);      // tied to the road, not to the shark
                    float fade = .74f * Mathf.Min(1f, v * 14f) * Pow(1f - v, 1.5f);
                    float from = side == 0 ? -.76f : .76f * side, to = side == 0 ? .76f : side;
                    bandA[i] = new Vector3(x + from * half, SeeThrough, z);
                    bandB[i] = new Vector3(x + to * half, SeeThrough, z);
                    fadeA[i] = side == 0 ? fade : fade * .55f;
                    fadeB[i] = side == 0 ? fade : fade * .30f;
                }
                Glaze(n, Mid);
            }

            // The shark deep in it.
            for (int i = 0; i < 26; i++)
            {
                float a = .92f * Mathf.Pow(i / 25f, 1.2f), w = SkyfangHunt.Read(a, TopA, TopW) * 1.12f;
                bandA[i] = Below(a, w, Deepness * big);
                bandB[i] = Below(a, -w, Deepness * big);
                fadeA[i] = fadeB[i] = .95f - .20f * a;
            }
            Glaze(26, Shape);
            for (int f = 0; f < 6; f += 2)
                for (int s = 1; s >= -1; s -= 2)
                {
                    Vector2[] front = FloorFins[f], rear = FloorFins[f + 1];
                    for (int i = 0; i < front.Length; i++)
                    {
                        float inA = front[i].y, inB = rear[i].y;
                        if (i == 0 && f < 4) { inA = SkyfangHunt.Read(front[0].x, TopA, TopW) * 1.12f; inB = SkyfangHunt.Read(rear[0].x, TopA, TopW) * 1.12f; }
                        bandA[i] = Below(front[i].x, s * inA, Deepness * big);
                        bandB[i] = Below(rear[i].x, s * inB, Deepness * big);
                        fadeA[i] = fadeB[i] = (.95f - .20f * front[0].x) * (1f - .25f * i / (front.Length - 1f));
                    }
                    Glaze(front.Length, Shape);
                }

            // Two lines of foam left on the road, opening and breaking up.
            float tail = 1.75f * floorLen;
            for (int s = 1; s >= -1; s -= 2)
            {
                for (int i = 0; i < n; i++)
                {
                    float v = i / (n - 1f), b = v * tail, z = cutZ - b;
                    float x = TrackX(z) + s * (.14f * big + .19f * b * (1f - .25f * v));
                    float broken = .72f + .28f * Mathf.Sin(z * 1.7f + s);
                    float w = .11f * Pow(1f - v, .8f) * big * broken * rise;
                    bandA[i] = new Vector3(x - w, SeeThrough + .01f, z);
                    bandB[i] = new Vector3(x + w, SeeThrough + .01f, z);
                    fadeA[i] = fadeB[i] = .85f * (1f - v);
                }
                Glaze(n, Pale);
            }

            Blade(.30f, .50f, 1.75f * Pow(big, .75f) * rise, .13f * big, .20f);

            // Water thrown up where the back fin cuts the road.
            const int m = 10;
            for (int s = 1; s >= -1; s -= 2)
            {
                for (int i = 0; i < m; i++)
                {
                    float b = Mathf.Lerp(-.10f, 2.3f, i / (m - 1f)) * big, z = cutZ - b;
                    float tall = .46f * big * rise * Mathf.Sin(Mathf.Clamp01((b / big + .10f) / .6f) * Pi * .5f) * Mathf.Exp(-Mathf.Max(0f, b / big - .4f) * 1.15f) * (1f + .22f * Mathf.Sin(z * 5.3f + s));
                    var foot = new Vector3(TrackX(z) + s * (.04f + .20f * (b + .10f * big)), .05f, z);
                    for (int k = 0; k < 4; k++) sheet[k * 48 + i] = foot + new Vector3(s * SprayX[k] * tall, SprayY[k] * tall, 0f);
                    line[i] = sheet[3 * 48 + i];
                    wide[i] = .035f * Mathf.Min(1f, tall * 4f);
                }
                for (int k = 0; k < 3; k++)
                {
                    for (int i = 0; i < m; i++) { bandA[i] = sheet[k * 48 + i]; bandB[i] = sheet[(k + 1) * 48 + i]; }
                    Strip(m, k == 0 ? Mid : k == 1 ? Pale : Foam);
                }
                Stroke(m, Ink, .01f);
                for (int j = 0; j < 3; j++)
                {
                    float t = Frac(clock * .045f + j * .37f + (s > 0 ? 0f : .5f)), r = .085f * big * rise * (1f - t);
                    if (r > .02f) Ball(sheet[3 * 48 + 2 + j] + new Vector3(s * t * .8f, .7f * Mathf.Sin(t * Pi), -t * .6f) * big, r, Foam, .03f);
                }
            }
        }
        static readonly float[] SprayX = { 0f, .28f, .80f, 1.25f }, SprayY = { 0f, .62f, 1f, .78f };

        /// A fin standing out of the road.
        void Blade(float from, float to, float tall, float thick, float lean)
        {
            const int m = 8;
            Vector3 Lead(float k) => OnFloor(from + lean * Mathf.Pow(k, 1.5f), 0f, tall * k + .05f);
            Vector3 Rear(float k) => OnFloor(Mathf.Lerp(to, from + lean, k) - .20f * (to - from) * Mathf.Sin(k * Pi), 0f, tall * k + .05f);
            for (int s = 1; s >= -1; s -= 2)
                for (int half = 0; half < 2; half++)
                    for (int part = 0; part < 3; part++)
                    {
                        int first = part * 3, last = Mathf.Min(m, first + 3);
                        for (int i = first; i <= last; i++)
                        {
                            float k = i / (float)m;
                            Vector3 l = Lead(k), r = Rear(k), c = (l + r) * .5f + Vector3.right * (s * thick * (1f - k));
                            bandA[i - first] = half == 0 ? l : c;
                            bandB[i - first] = half == 0 ? c : r;
                        }
                        Strip(last - first + 1, part == 0 ? Dark : part == 1 ? Blue : Aqua);
                    }
            for (int e = 0; e < 2; e++)
            {
                for (int i = 0; i <= m; i++) { line[i] = e == 0 ? Lead(i / (float)m) : Rear(i / (float)m); wide[i] = Mathf.Min(.05f, .4f * thick); }
                Stroke(m + 1, Ink, .02f);
            }
        }

        // ------------------------------------------------------------------ the shark
        Vector3 Skin(float a, float angle, int part = 0, float k = 1f) => hunt.Stage + hunt.Skin(a, angle, part, k);
        Vector3 Inside(float a, float x, float h, int part = 0) => hunt.Stage + hunt.At(a, x, h, part);

        void Tube(float a0, float a1, int n, float t0, float t1, int m, int part, bool whole)
        {
            for (int i = 0; i < n; i++)
            {
                float a = a0 + (a1 - a0) * Mathf.Pow(i / (n - 1f), part != 0 ? 1.6f : 1f);
                for (int j = 0; j < m; j++) grid[i * m + j] = Skin(a, Mathf.Lerp(t0, t1, j / (m - 1f)), part);
            }
            int first = verts.Count, half = n / 2 * m + m / 2;
            float mid = a0 + (a1 - a0) * Mathf.Pow(n / 2 / (n - 1f), part != 0 ? 1.6f : 1f);
            float turn = Vector3.Dot(GridNormal(n / 2, m / 2, n, m, whole), grid[half] - Inside(mid, 0f, 0f, part)) < 0f ? -1f : 1f;
            for (int i = 0; i < n; i++)
            {
                float a = a0 + (a1 - a0) * Mathf.Pow(i / (n - 1f), part != 0 ? 1.6f : 1f);
                for (int j = 0; j < m; j++)
                    Add(grid[i * m + j], GridNormal(i, j, n, m, whole) * turn, Blue, new Vector4(3f, a, Mathf.Asin(Mathf.Clamp(Mathf.Sin(Mathf.Lerp(t0, t1, j / (m - 1f))), -1f, 1f)), 9f), .085f);
            }
            Sheet(first, n, m, false, true);
        }

        static readonly Vector2[] EyeRim = { new(.088f, .22f), new(.104f, .62f), new(.158f, .74f), new(.150f, .36f), new(.118f, .16f) };
        static readonly Vector2[] EyeGold = { new(.099f, .25f), new(.112f, .47f), new(.148f, .56f), new(.142f, .36f), new(.118f, .21f) };
        static readonly Vector2[] EyeSlit = { new(.116f, .25f), new(.119f, .47f), new(.130f, .49f), new(.128f, .27f) };

        void DrawShark()
        {
            const float lip = SkyfangHunt.Lip;
            Tube(.2f, 1f, 22, 0f, Tau, 17, 0, true);
            Tube(0f, .245f, 10, lip, Pi - lip, 13, 1, false);
            Tube(.025f, .245f, 9, Pi - lip, Tau + lip, 9, -1, false);
            bool agape = hunt.Jaw > .03f;
            if (agape)
                for (int part = 1; part >= -1; part -= 2)            // palate, floor and tongue
                {
                    const int n = 8, m = 7;
                    int first = verts.Count;
                    float a0 = part > 0 ? .002f : .028f;
                    for (int i = 0; i < n; i++)
                        for (int j = 0; j < m; j++)
                        {
                            float a = Mathf.Lerp(a0, .235f, i / (n - 1f)), x = j / 3f - 1f, tall = SkyfangHunt.Read(a, SkyfangHunt.Along, SkyfangHunt.Tall);
                            bool tongue = part < 0 && a > .06f && Mathf.Abs(x) < .55f;
                            float w = SkyfangHunt.Read(a, SkyfangHunt.Along, SkyfangHunt.Wide) * Mathf.Cos(lip) * .97f;
                            Add(Inside(a, x * w, tall * Mathf.Sin(lip) * .86f + part * (1f - x * x) * tall * .45f + (tongue ? .012f : 0f), part), Vector3.up, tongue ? Rose : Red);
                            if (i > 0 && j > 0) { int q = first + i * m + j; Quad(q - m - 1, q - 1, q, q - m); }
                        }
                }
            for (int part = 1; part >= -1; part -= 2)                // teeth
            {
                int n = part > 0 ? 10 : 8;
                float a0 = part > 0 ? .012f : .036f, size = part > 0 ? .040f : .032f, step = (.165f - a0) / (n - 1);
                for (int s = 1; s >= -1; s -= 2)
                    for (int i = 0; i < n; i++)
                    {
                        float a = a0 + step * i, z = size * (1f - .45f * i / n) * (i == 1 || i == 2 ? 1.25f : 1f) * (part > 0 ? 1f : Mathf.Lerp(.25f, 1f, hunt.Jaw * 3f)), an = s > 0 ? lip : Pi - lip;
                        float w = SkyfangHunt.Read(a, SkyfangHunt.Along, SkyfangHunt.Wide) * Mathf.Cos(lip) * s, h = SkyfangHunt.Read(a, SkyfangHunt.Along, SkyfangHunt.Tall) * Mathf.Sin(lip) * .86f;
                        int q = Add(Skin(a - step * .56f, an, part, .96f), Vector3.up, White);
                        Add(Skin(a + step * .56f, an, part, .96f), Vector3.up, White);
                        Add(Inside(a, w * .90f, h - part * z, part), Vector3.up, White);
                        Add(Inside(a, w * .80f, h, part), Vector3.up, White);
                        Tri(q, q + 1, q + 2); Tri(q + 1, q + 3, q + 2); Tri(q + 3, q, q + 2);
                    }
            }
            for (int s = 1; s >= -1; s -= 2)
            {
                float A(float x) => s > 0 ? x : Pi - x;
                for (int p = 0; p < 3; p++)
                {
                    var pts = p == 0 ? EyeRim : p == 1 ? EyeGold : EyeSlit;
                    for (int i = 0; i < pts.Length; i++) line[i] = Skin(pts[i].x, A(pts[i].y), 1, p == 0 ? 1.02f : p == 1 ? 1.045f : 1.06f);
                    Fan(pts.Length, p == 1 ? Gold : Ink);
                }
                for (int g = 0; g < 4; g++)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        float x = i / 2.5f - 1f, a = .262f + .024f * g + .012f * x * x, w = .0045f * Pow(1f - x * x, .6f);
                        bandA[i] = Skin(a - w, A(.10f + x * .42f), 0, 1.014f);
                        bandB[i] = Skin(a + w, A(.10f + x * .42f), 0, 1.014f);
                    }
                    Strip(6, Ink);
                }
            }
            Fin(.33f, .47f, 0f, .115f, 0f, 1f, .150f, .115f, 0f);
            Fin(.87f, .985f, 0f, .004f, 0f, 1f, .200f, .130f, .6f);
            Fin(.87f, .985f, 0f, -.004f, 0f, -1f, .125f, .085f, 1.4f);
            Fin(.30f, .43f, .115f, -.045f, .95f, -.30f, .215f, .165f, 1.1f);
            Fin(.30f, .43f, -.115f, -.045f, -.95f, -.30f, .215f, .165f, -1.1f);
        }

        void Fin(float a0, float a1, float x, float h, float outX, float outH, float span, float sweep, float phase)
        {
            const int n = 7, k = 5;
            float mid = (a0 + a1) * .5f, bend = Mathf.Sin(hunt.Swim * .16f + phase) * .10f;
            var p = hunt.Stage + hunt.Frame(mid, out var d, out var s, out var u);
            Vector3 o = Unit(s * outX + u * outH), nr = Unit(Vector3.Cross(d, o)), root = p + (s * x + u * h) * Length;
            for (int face = 1; face >= -1; face -= 2)
            {
                for (int i = 0; i < n; i++)
                {
                    float q = i / (n - 1f), front = a0 + sweep * Mathf.Pow(q, 1.25f), rear = a1 + (a0 + sweep - a1) * Mathf.Pow(q, .72f);
                    for (int j = 0; j < k; j++)
                    {
                        float r = j / (k - 1f), thick = face * .016f * Pow(1f - q, .7f) * Mathf.Sin(Pi * Mathf.Clamp01(r * .9f + .08f));
                        grid[i * k + j] = root + (d * (mid - Mathf.Lerp(front, rear, r)) + o * (span * q) + nr * (thick + bend * q * q * span)) * Length;
                    }
                }
                int first = verts.Count;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < k; j++)
                    {
                        float q = i / (n - 1f), r = j / (k - 1f);
                        var v = GridNormal(i, j, n, k, false);
                        if (Vector3.Dot(v, nr) * face < 0f) v = -v;
                        Add(grid[i * k + j], v, Blue, new Vector4(7f, q, q + .05f * Mathf.Sin(r * 7f + q * 5f), 9f), .070f);
                    }
                Sheet(first, n, k, false, true);
            }
        }

        // ------------------------------------------------------------------ water
        /// Track of the shark flattened onto the road: ways[] and the direction to its right, sides[].
        void Trace(int n, float a0, float a1)
        {
            for (int i = 0; i < n; i++) ways[i] = hunt.Behind(Mathf.Lerp(a0, a1, i / (n - 1f)) * Length);
            for (int i = 0; i < n; i++)
            {
                var d = ways[Mathf.Max(0, i - 1)] - ways[Mathf.Min(n - 1, i + 1)];
                d.y = 0f; d.z += 1e-5f;
                d = Unit(d);
                sides[i] = new Vector3(d.z, 0f, -d.x);
            }
        }

        static readonly float[] PoolE = { .55f, .42f, .10f, -.10f, -.65f };
        void DrawPool(float open)
        {
            const int n = 34;
            Trace(n, -.12f, 1.55f);
            float rim = hunt.Sinking ? 1f : hunt.Riding ? hunt.Dip : 0f;     // the foam edge grows in with the ride
            if (rim < .02f) return;                                          // the leap brings its own splash
            for (int k = 0; k < 5; k++)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(-.12f, 1.55f, i / (n - 1f)), y = ways[i].y, on = (1f - Ss(1.8f, 3.8f, y)) * (1f - Ss(6f, 10f, -y)) * open;
                    float half = 2.9f * Pow(Mathf.Sin(Mathf.Clamp01((a + .12f) / .5f) * Pi * .5f), .6f) * (1f - .35f * Ss(.5f, 1.55f, a)) * (1f - .9f * Ss(1.2f, 1.55f, a)) * on;
                    var at = hunt.Stage + new Vector3(ways[i].x, 0f, ways[i].z);
                    at.y = .062f + .008f * k;
                    float Edge(int s) => half < .05f ? 0f : Mathf.Max(0f, half + on * (PoolE[k] * (k < 3 ? rim : 1f) + .16f * Mathf.Sin(a * 21f + clock * .22f + s + k * .3f) + .10f * Mathf.Sin(a * 37f + clock * .31f + k)));
                    bandA[i] = at - sides[i] * Edge(-1);
                    bandB[i] = at + sides[i] * Edge(1);
                }
                Strip(n, k == 0 ? Ink : k == 1 ? Foam : k == 2 ? Pale : k == 3 ? Mid : Deep);
            }
        }

        static readonly float[] CurlX = { 0f, .30f, .62f, 1.02f, 1.44f, 1.72f }, CurlY = { 0f, .30f, .62f, .88f, .96f, .74f };
        /// Riding: the sunk half of the body as a dark shape in the water, and foam where the back goes under.
        void DrawSunk()
        {
            const float level = .10f;
            const int n = 18;
            if (hunt.Dip < .05f) return;
            for (int part = 0; part < 3; part++)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(.34f, part == 0 ? .97f : .80f, i / (n - 1f));
                    var p = hunt.Stage + hunt.Frame(a, out var d, out _, out _);
                    var side = Unit(new Vector3(d.z, 0f, -d.x));
                    float w = SkyfangHunt.Read(a, SkyfangHunt.Along, SkyfangHunt.Wide) * Length, tall = SkyfangHunt.Read(a, SkyfangHunt.Along, SkyfangHunt.Tall) * Length, q = (level - p.y) / tall;
                    float cut = w * Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)), rim = cut + (.20f + .09f * Mathf.Sin(a * 60f - clock * .3f + part * 2f)) * Mathf.Min(1f, cut * 2.5f) * hunt.Dip;
                    p.y = part == 0 ? level + .004f : level + .014f;
                    bandA[i] = p + side * (part == 0 ? w * 1.06f * hunt.Dip : part == 1 ? rim : -cut * .9f);
                    bandB[i] = p + side * (part == 0 ? -w * 1.06f * hunt.Dip : part == 1 ? cut * .9f : -rim);
                }
                Strip(n, part == 0 ? Ink : Foam);
            }
        }

        /// Two curling walls of water beside the swimming body.
        void DrawWake()
        {
            const int n = 26;
            Trace(n, .02f, 1.35f);
            float top = 0f;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(.02f, 1.35f, i / (n - 1f)), y = ways[i].y;
                walls[i] = 1.25f * Pow(Mathf.Sin(Mathf.Clamp01(a / .26f) * Pi * .5f), 1.2f) * Mathf.Exp(-Mathf.Max(0f, a - .26f) * 1.5f) * (1f - Ss(1.3f, 3f, y)) * (1f - Ss(.8f, 3.5f, -y)) *
                    (1f + .16f * Mathf.Sin(a * 26f - clock * .33f)) * (1f - Ss(1.1f, 1.35f, a));
                top = Mathf.Max(top, walls[i]);
            }
            if (top < .06f) return;
            for (int s = 1; s >= -1; s -= 2)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Lerp(.02f, 1.35f, i / (n - 1f)), off = SkyfangHunt.Read(a, SkyfangHunt.Along, SkyfangHunt.Wide) * Length * .82f + .10f + .55f * Mathf.Max(0f, a - .1f);
                    float torn = 1f + .30f * Pow(Mathf.Abs(Mathf.Sin(a * 19f - clock * .2f + s)), 3f);
                    var at = hunt.Stage + new Vector3(ways[i].x, .105f, ways[i].z);
                    for (int k = 0; k < 6; k++)
                        sheet[k * 48 + i] = at + sides[i] * (s * (off + CurlX[k] * walls[i] * .75f * (k > 3 ? torn : 1f))) + Vector3.up * (CurlY[k] * walls[i]);
                }
                for (int k = 0; k < 5; k++)
                {
                    for (int i = 0; i < n; i++) { bandA[i] = sheet[k * 48 + i]; bandB[i] = sheet[(k + 1) * 48 + i]; }
                    Strip(n, k == 0 ? Deep : k == 1 ? Mid : k == 2 ? Curl : k == 3 ? Pale : Foam);
                }
                for (int i = 0; i < n; i++) { line[i] = sheet[5 * 48 + i]; wide[i] = Mathf.Min(.055f, walls[i] * .1f); }
                Stroke(n, Ink, .01f);
                for (int j = 0; j < 6; j++)
                {
                    int i = 3 + (int)(Frac(j / 6f + clock * .013f) * (n - 10));
                    float t = Frac(clock * .05f + j * .37f), r = .15f * (1f - t) * Mathf.Min(1f, walls[i]);
                    if (r > .02f) Ball(sheet[5 * 48 + i] + sides[i] * (s * t * 1.1f) + Vector3.up * (.5f * walls[i] * Mathf.Sin(t * Pi) + .1f), r, Foam);
                }
            }
        }

        // Water thrown up by a hit. Every ring of it leaves the road a moment after the one before and flies freely from
        // then on, so the wall rises, hangs, curls over and pours down by itself. Rows below are those moments.
        const int Around = 56;
        const float Fly = .60f;
        static readonly float[] Rows = { 0f, .012f, .030f, .055f, .088f, .13f, .19f, .30f };
        readonly float[] crAn = new float[Around], crPull = new float[Around], crUp = new float[Around], crOut = new float[Around];
        readonly float[] crCut = new float[Around], crEnd = new float[Around], crCap = new float[Around];
        readonly bool[] crInside = new bool[Around];

        void DrawCrown(in SkyfangHunt.Crown c)
        {
            float age = c.age, t = age + .40f * Fly / Tau * Mathf.Sin(Mathf.Min(1f, age / Fly) * Tau);      // quick up, a breath at the top
            float size = c.size, tall = c.height, scale = c.size / 2.4f, along = c.pace > 0f ? 1.32f : 1.08f;
            float kick = 4f * tall / Fly, fall = 2f * kick / Fly, foot = size * .52f, away = size * .62f / Fly;
            bool landing = c.pace > 0f, wave = landing && tall < 1f;
            int seed = c.seed * 17, lobes = 6 + c.fingers / 5;
            var mid = c.at;
            float Rand(int k, int i) => Dice(seed + k, i);
            Vector3 On(float an, float r, float y) => mid + new Vector3(Mathf.Cos(an) * r, y, Mathf.Sin(an) * r * along);

            // Where water that left the road at moment row is now.
            Vector3 At(int i, float row)
            {
                float a = Mathf.Max(0f, t - row), up = kick * crUp[i] * Mathf.Exp(-row / .13f);
                float r = foot * (1.40f - .40f * Mathf.Exp(-row * 9f)) + away * crOut[i] * Mathf.Exp(-row / .22f) * a * (.55f + .85f * a / Fly);
                return On(crAn[i] + crPull[i] * Ss(.08f, .95f * Fly, a), r, Mathf.Max(.03f, up * a - .5f * fall * a * a));
            }

            // ---- the lip: round lobes of different width; water draws together towards the middle of each
            float turn = c.seed * 1.7f, sum = 0f, from = 0f, rough = wave ? 1f : 0f;
            for (int k = 0; k < lobes; k++) sum += .65f + .7f * Rand(1, k);
            int lobe = 0;
            float wide0 = (.65f + .7f * Rand(1, 0)) / sum;
            for (int i = 0; i < Around; i++)
            {
                float u = (i + .5f) / Around;
                while (u > from + wide0 && lobe < lobes - 1) { from += wide0; lobe++; wide0 = (.65f + .7f * Rand(1, lobe)) / sum; }
                float x = Mathf.Clamp((u - from) / wide0 * 2f - 1f, -1f, 1f), round = Mathf.Pow(Mathf.Cos(x * Pi * .5f), .55f), part = .5f - .5f * round;
                int next = (lobe + (x > 0f ? 1 : lobes - 1)) % lobes;                                  // lobes run into each other
                crAn[i] = u * Tau + turn;
                crPull[i] = -x * wide0 * Pi * .20f;
                crUp[i] = (.80f + .30f * Mathf.Lerp(Rand(2, lobe), Rand(2, next), part)) * (.83f + .17f * round);
                // Round a car it stays lower on the side of the lens, so the crushed roof and the rider stay in view.
                if (landing && !wave) { var eye = Unit(new Vector3(eyePos.x - mid.x, 0f, eyePos.z - mid.z)); crUp[i] *= 1f - .26f * Ss(-.3f, 1f, eye.x * Mathf.Cos(crAn[i]) + eye.z * Mathf.Sin(crAn[i])); }
                crOut[i] = (.85f + .40f * Mathf.Lerp(Rand(3, lobe), Rand(3, next), part)) * (.84f + .16f * round);
                crCut[i] = (1f - round) * .07f * Ss(.20f, .55f, t) + .06f * Ss(.33f, .54f, t);          // the edge draws back and leaves its beads flying
                // The foot lets go of the road and the wall tears from below.
                float end = Mathf.Min(t, .30f), tear = .30f * (1f - Ss(.27f, .60f, t + .07f * Mathf.Sin(u * Tau * 5f + seed)));
                for (float row = crCut[i]; row < end; row += .01f)
                    if (t - row > Fly * crUp[i] * Mathf.Exp(-row / .13f)) { end = row; break; }
                crEnd[i] = Mathf.Min(end, tear);
                // The low wave runs out unevenly, thick here and nearly gone there.
                float swell = rough * (.5f + .5f * Mathf.Sin(u * Tau * 3f + seed) * Mathf.Sin(u * Tau * 2f + seed * .6f));
                crOut[i] *= 1f + .30f * swell;
                crUp[i] *= 1f - .42f * rough + .55f * swell;
                // White water at the top, deepest on the lobes.
                float step = (At(i, crCut[i] + .006f) - At(i, crCut[i])).magnitude;
                crCap[i] = crCut[i] + .006f * scale * (.09f + .20f * round * (.7f + .6f * Rand(4, lobe))) * Mathf.Min(1f, t / .10f) / Mathf.Max(.01f, step);
                var look = eyePos - On(crAn[i], foot * 1.4f, tall * .5f);
                crInside[i] = look.x * Mathf.Cos(crAn[i]) + look.z * Mathf.Sin(crAn[i]) < 0f;
            }

            // ---- the wall: bands of colour that ride with the water, darker where it shows its inside
            for (int k = -1; k < Rows.Length - 1; k++)
            {
                bool any = false;
                for (int i = 0; i < Around; i++)
                {
                    float Row(int q) => q <= 0 ? 0f : Rows[q] * (1f + .16f * Mathf.Sin(crAn[i] * 3f + q * 2f) + .08f * Mathf.Sin(crAn[i] * 7f + q));
                    float lo = Mathf.Min(crEnd[i], k < 0 ? crCut[i] : Mathf.Max(crCap[i], Row(k))), hi = Mathf.Max(lo, Mathf.Min(crEnd[i], k < 0 ? crCap[i] : Row(k + 1)));
                    any |= hi - lo > 1e-4f;
                    bandA[i] = At(i, lo);
                    bandB[i] = At(i, hi);
                }
                if (!any) continue;
                bandA[Around] = bandA[0];
                bandB[Around] = bandB[0];
                int first = verts.Count;
                for (int i = 0; i <= Around; i++)
                {
                    Color tint = k < 0 ? Foam : crInside[i % Around] ? (k == 0 ? Aqua : (k & 1) == 1 ? Blue : Mid) : (k == 0 ? Pale : (k & 1) == 1 ? Aqua : Blue);
                    Add(bandA[i], Vector3.up, tint);
                    Add(bandB[i], Vector3.up, tint);
                    if (i > 0) Quad(first + 2 * i - 2, first + 2 * i, first + 2 * i + 1, first + 2 * i - 1);
                }
            }

            // ---- one thin ink line along the top, in as many pieces as the water is in
            int start = 0, run = 0;
            for (int i = 0; i < Around; i++) if (crEnd[i] - crCut[i] < .003f) { start = i; break; }
            for (int i = 0; i <= Around; i++)
            {
                int q = (start + i) % Around;
                float body = crEnd[q] - crCut[q];
                if (body >= .003f)
                {
                    line[run] = At(q, crCut[q]);
                    wide[run++] = .020f * Mathf.Sqrt(scale) * Mathf.Min(1f, body / .02f);
                }
                if ((body < .003f || i == Around) && run > 0)
                {
                    if (run > 1) Stroke(run, Ink, .02f);
                    run = 0;
                }
            }

            // ---- beads: one at the tip of each lobe, left flying when the wall under it is gone
            from = 0f;
            for (int k = 0; k < lobes; k++)
            {
                wide0 = (.65f + .7f * Rand(1, k)) / sum;
                int i = Mathf.Min(Around - 1, (int)((from + wide0 * .5f) * Around));
                from += wide0;
                float land = Fly * crUp[i], r = scale * (.11f + .10f * Rand(5, k)) * Ss(.30f, .42f, t) * (1f - Ss(.82f * land, 1.02f * land, t));
                if (r > .015f) Drop(At(i, 0f), new Vector3(Mathf.Cos(crAn[i]) * away, kick * crUp[i] - fall * t, Mathf.Sin(crAn[i]) * away), r, Rand(6, k) < .5f ? Foam : Aqua);
            }

            // ---- loose drops, each on its own path
            int drops = Mathf.Min(14, c.drops);
            for (int k = 0; k < drops; k++)
            {
                float a = t - .05f * Rand(20, k), an = (k + Rand(21, k)) / drops * Tau, up = kick * Mathf.Lerp(.75f, 1.35f, Rand(22, k)), go = away * Mathf.Lerp(.7f, 1.7f, Rand(23, k));
                float y = up * a - .5f * fall * a * a, land = 2f * up / fall, r = scale * Mathf.Lerp(.05f, .13f, Rand(24, k) * Rand(24, k)) * Ss(0f, .08f, a) * (1f - Ss(.55f * land, land, a));
                if (a > 0f && y > .03f && r > .015f) Drop(On(an, foot * 1.1f + go * a, y), new Vector3(Mathf.Cos(an) * go, up - fall * a, Mathf.Sin(an) * go), r, k % 3 == 0 ? Foam : Aqua);
            }

            // ---- on the road: a see-through wet patch, and a thin line of foam that runs out and breaks up
            if (wave) return;
            float spread = 1f - Mathf.Exp(-age * (landing ? 9f : 5.5f)), gone = Ss(.30f, .74f, age);
            glaze = 1f;
            for (int pass = 0; pass < (landing ? 2 : 3); pass++)                        // round a landing the low wave is the foam
            {
                for (int i = 0; i <= Around; i++)
                {
                    float an = i / (float)Around * Tau, soft = 1f + .07f * Mathf.Sin(an * 3f + seed) + .05f * Mathf.Sin(an * 5f - seed) + .03f * Mathf.Sin(an * 8f + 2f * seed);
                    float rim = size * (.45f + (landing ? .92f : .68f) * spread) * soft;
                    if (pass < 2)
                    {
                        bandA[i] = On(an, 0f, SeeThrough);
                        bandB[i] = On(an, rim * (pass == 0 ? 1f : .74f), SeeThrough);
                        fadeA[i] = fadeB[i] = (pass == 0 ? .42f : .34f) * (1f - gone);
                    }
                    else
                    {
                        float hold = .50f + .30f * Mathf.Sin(an * 4f + seed * 2f) + .20f * Mathf.Sin(an * 7f + seed), w = .11f * scale * (1f - .5f * Ss(0f, .7f, age)) * Mathf.Clamp01((hold - .12f - .9f * Ss(.02f, .55f, age)) * 2.2f);
                        bandA[i] = On(an, rim - w, SeeThrough);
                        bandB[i] = On(an, rim + w, SeeThrough);
                        fadeA[i] = fadeB[i] = .95f;
                    }
                }
                Glaze(Around + 1, pass == 0 ? Sea : pass == 1 ? Mid : Foam);
            }
        }

        /// A drop facing the lens: round, drawn out behind by its speed, with a thin ink line.
        void Drop(Vector3 at, Vector3 way, float r, Color tint)
        {
            var toEye = Unit(eyePos - at);
            way -= toEye * Vector3.Dot(way, toEye);
            float tail = 1f + Mathf.Min(1.1f, way.magnitude * .09f);
            way = Unit(way + eyeUp * .01f);
            var side = Vector3.Cross(toEye, way);
            for (int pass = 0; pass < 2; pass++)
            {
                float fat = pass == 0 ? r + .022f + .06f * r : r;
                int first = verts.Count;
                for (int i = 0; i < 9; i++)
                {
                    float an = i / 9f * Tau, x = Mathf.Cos(an), z = Mathf.Sin(an);
                    Add(at + (way * (x < 0f ? x * tail : x) + side * (x < 0f ? z * (1f + .28f * x) : z)) * fat + toEye * (pass * .01f), Vector3.up, pass == 0 ? Ink : tint);
                    if (i > 1) Tri(first, first + i - 1, first + i);
                }
            }
        }

        static readonly int[] BoxFaces = { 0, 1, 3, 2, 4, 6, 7, 5, 0, 4, 5, 1, 2, 3, 7, 6, 0, 2, 6, 4, 1, 5, 7, 3 };
        void DrawChips(in SkyfangHunt.Chips c)
        {
            float t = c.age, fade = 1f - Ss(.42f, .62f, t);
            int seed = c.seed;
            for (int i = 0; i < c.count; i++)
            {
                float D(int k) => Dice(seed + k * 7, i);
                var at = c.at + (new Vector3(Mathf.Lerp(-9f, 9f, D(0)), Mathf.Lerp(5f, 12f, D(1)), Mathf.Lerp(-9f, 3f, D(2))) + c.push) * t + Vector3.down * (13f * t * t);
                if (at.y < 0f) continue;
                var turn = Quaternion.Euler(t * Mathf.Lerp(-800f, 800f, D(3)), t * Mathf.Lerp(-800f, 800f, D(4)), i * 57f);
                float s = Mathf.Lerp(.15f, .36f, D(5)) * fade;
                var size = i % 3 != 0 ? new Vector3(s, s * .16f, s * .7f) : new Vector3(.25f, .11f, .25f) * fade;
                int first = verts.Count;
                for (int q = 0; q < 8; q++)
                    Add(at + turn * new Vector3((q & 4) != 0 ? size.x : -size.x, (q & 1) != 0 ? size.y : -size.y, (q & 2) != 0 ? size.z : -size.z), Vector3.up, i % 3 != 0 ? c.tint : Ink);
                for (int q = 0; q < BoxFaces.Length; q += 4) Quad(first + BoxFaces[q], first + BoxFaces[q + 1], first + BoxFaces[q + 2], first + BoxFaces[q + 3]);
            }
        }

        // ------------------------------------------------------------------ on the lens
        void DrawVeil()
        {
            float shade = Mathf.Max(.62f * hunt.Dark, hunt.Struck ? .78f : 0f);
            if (shade < .01f) return;
            var c = Ink;
            c.a = shade;
            var at = eyePos + eyeForward * .5f;
            int q = Add(at - eyeRight - eyeUp, Vector3.up, c);
            Add(at - eyeRight + eyeUp, Vector3.up, c);
            Add(at + eyeRight + eyeUp, Vector3.up, c);
            Add(at + eyeRight - eyeUp, Vector3.up, c);
            veilTris.Add(q); veilTris.Add(q + 1); veilTris.Add(q + 2);
            veilTris.Add(q); veilTris.Add(q + 2); veilTris.Add(q + 3);
        }

        /// Speed lines toward the hit and a burst star on it.
        void DrawStrike(SlowMoJumpingState jump)
        {
            float since = hunt.SinceKick, power = Mathf.Max(jump.SkyfangRush, since < 9f && hunt.Power >= .7f ? 1f - since / 9f : 0f);
            var focus = hunt.Focus - eyePos;
            float deep = Vector3.Dot(focus, eyeForward);
            if (power > .05f && deep > 1f)
            {
                float fx = Vector3.Dot(focus, eyeRight) / deep, fy = Vector3.Dot(focus, eyeUp) / deep;
                int beat = (int)(hunt.Swim * .5f), count = (int)(12f + 18f * power);
                for (int i = 0; i < count; i++)
                {
                    float an = (i + Dice(beat, i)) / count * Tau, r = Mathf.Lerp(.42f, .70f, Dice(beat + 31, i)) / (.6f + .4f * power), w = Mathf.Lerp(.004f, .012f, Dice(beat + 57, i)) * power;
                    Vector3 d = eyeRight * Mathf.Cos(an) + eyeUp * Mathf.Sin(an), side = eyeUp * Mathf.Cos(an) - eyeRight * Mathf.Sin(an);
                    var at = eyePos + eyeForward * .52f + (eyeRight * fx + eyeUp * fy) * .52f;
                    int q = Add(at + d * (r * .52f), Vector3.up, Foam);
                    Add(at + d * 1.4f + side * (w * 1.4f), Vector3.up, Foam);
                    Add(at + d * 1.4f - side * (w * 1.4f), Vector3.up, Foam);
                    Tri(q, q + 1, q + 2);
                }
            }
            if (since > 7f || hunt.Power < .7f || deep < 1f) return;
            float size = (.75f + .35f * hunt.Power) * (.55f + .45f * Ss(0f, 2f, since)) * (1f - Ss(4f, 7f, since));
            var heart = TowardEye(hunt.Focus, 2.2f);
            for (int pass = 0; pass < 3; pass++)
            {
                float k = pass == 0 ? 1.14f : pass == 1 ? 1f : .55f;
                int c0 = Add(TowardEye(heart, .02f * pass), Vector3.up, pass == 0 ? Ink : pass == 1 ? Foam : Pale);
                for (int i = 0; i <= 28; i++)
                {
                    float an = i / 28f * Tau, r = size * k * ((i & 1) == 0 ? .42f : .85f + .35f * Dice(3, i % 28));
                    Add(TowardEye(heart + (eyeRight * Mathf.Cos(an) + eyeUp * Mathf.Sin(an)) * r, .02f * pass), Vector3.up, pass == 0 ? Ink : pass == 1 ? Foam : Pale);
                    if (i > 0) Tri(c0, c0 + i, c0 + i + 1);
                }
            }
        }

        Vector3 GridNormal(int i, int j, int rows, int cols, bool wrap)
        {
            int jl = wrap ? (j == 0 ? cols - 2 : j - 1) : Mathf.Max(0, j - 1);
            int jr = wrap ? (j == cols - 1 ? 1 : j + 1) : Mathf.Min(cols - 1, j + 1);
            return Unit(Vector3.Cross(
                grid[i * cols + jr] - grid[i * cols + jl],
                grid[Mathf.Min(rows - 1, i + 1) * cols + j] - grid[Mathf.Max(0, i - 1) * cols + j]));
        }
    }
}
