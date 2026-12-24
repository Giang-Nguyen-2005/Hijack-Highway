using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Systems.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Player
{
    /// Everything that burns around Kitsune Striker while he swings: the flame rope, the tails, the fire of each trick,
    /// the flame fox (blue, then pink) and his own hooks. Rules live in SlowMoJumpingState.Kitsune.cs, clips in
    /// PlayerVisualAnimator. Two meshes are rebuilt from plain functions of time; nothing runs outside a swing.
    /// Runs after PlayerVisualAnimator so the rope arm is aimed last.
    [DisallowMultipleComponent, DefaultExecutionOrder(20)]
    internal sealed class KitsuneFoxfire : MonoBehaviour
    {
        const float Tau = Mathf.PI * 2f, F = 60f;                  // shapes were timed in 1/60 s frames
        const float CurlSeconds = 9f / F, WaveFrom = 13f, WaveTo = 40f, FoxSize = 2.15f;

        // Linear colours: hot core, middle, edge, darkest.
        static readonly Color[] Blues = { new(.86f, .97f, 1f), new(.25f, .72f, 1f), new(.05f, .28f, .95f), new(.03f, .07f, .45f) };
        static readonly Color[] Pinks = { new(1f, .96f, .97f), new(1f, .60f, .76f), new(.97f, .20f, .46f), new(.42f, .03f, .16f) };
        static readonly Color Gold = new(1f, .62f, .06f), GoldCore = new(1f, .95f, .62f);

        static Color Heat(float x, Color[] p)
        {
            x = Mathf.Clamp01(x);
            return x < .4f ? Color.LerpUnclamped(p[0], p[1], x / .4f) : Color.LerpUnclamped(p[1], p[2], (x - .4f) / .6f);
        }
        static float Ss(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
        static float Interp(float x, float[] at, float[] v)
        {
            if (x <= at[0]) return v[0];
            for (int i = 1; i < at.Length; i++) if (x <= at[i]) return Mathf.Lerp(v[i - 1], v[i], (x - at[i - 1]) / (at[i] - at[i - 1]));
            return v[v.Length - 1];
        }
        static Vector3 Side(Vector3 d, Vector3 up)
        {
            var s = Vector3.Cross(up, d);
            return s.sqrMagnitude > 1e-6f ? s.normalized : Vector3.right;
        }

        // ------------------------------------------------------------------ meshes
        sealed class Flames
        {
            readonly KitsuneFoxfire owner;
            readonly List<Vector3> v = new(4096);
            readonly List<Color> c = new(4096);
            readonly List<Vector2> uv = new(4096);
            readonly List<int> t = new(16384);
            internal readonly Mesh mesh;
            internal Flames(KitsuneFoxfire o, string name)
            {
                owner = o;
                mesh = new Mesh { name = name };
                mesh.MarkDynamic();
            }
            internal int Count => v.Count;
            internal void Clear() { v.Clear(); c.Clear(); uv.Clear(); t.Clear(); }
            /// A flame point: heat 0 is the white core, 1 the coloured edge. The wave decides blue or pink.
            internal int Hot(Vector3 p, float heat, float a)
            {
                float k = owner.PinkAt(p, out float burn);
                var col = k <= 0f ? Heat(heat, Blues) : k >= 1f ? Heat(heat, Pinks) : Color.LerpUnclamped(Heat(heat, Blues), Heat(heat, Pinks), k);
                if (burn > .01f) col = Color.LerpUnclamped(col, new Color(1f, .97f, .92f), burn);
                return Raw(p, col, a, k);
            }
            internal int Raw(Vector3 p, Color col, float a, float k = 0f)
            {
                col.a = Mathf.Clamp01(a);
                v.Add(p - owner.origin); c.Add(col); uv.Add(new Vector2(k, 0f));
                return v.Count - 1;
            }
            internal void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
            internal void Quad(int a, int b, int d, int e) { Tri(a, b, d); Tri(a, d, e); }
            /// One ring of a tube; rings with k sides are joined to the previous one.
            internal void Ring(Vector3 at, Vector3 side, Vector3 up, float w, float h, float heat, float a, int k, bool join, Color[] fix = null, float fixHeat = 0f)
            {
                int first = v.Count;
                for (int j = 0; j < k; j++)
                {
                    float an = j * Tau / k;
                    var p = at + side * (Mathf.Cos(an) * w) + up * (Mathf.Sin(an) * h);
                    if (fix == null) Hot(p, heat, a); else Raw(p, Heat(fixHeat, fix), a);
                }
                if (!join) return;
                for (int j = 0; j < k; j++) { int q = (j + 1) % k; Quad(first - k + j, first - k + q, first + q, first + j); }
            }
            internal void Spike(Vector3 foot, Vector3 tip, float r, Vector3 side, Vector3 up, float h0, float h1, float a, int k = 4)
            {
                int first = v.Count;
                Ring(foot, side, up, r, r, h0, a, k, false);
                Hot(tip, h1, a);
                for (int j = 0; j < k; j++) Tri(first + j, first + (j + 1) % k, first + k);
            }
            internal void Spike(Vector3 foot, Vector3 tip, float r, Vector3 side, Vector3 up, Color c0, Color c1, float a, int k = 4)
            {
                int first = v.Count;
                for (int j = 0; j < k; j++) { float an = j * Tau / k; Raw(foot + side * (Mathf.Cos(an) * r) + up * (Mathf.Sin(an) * r), c0, a); }
                Raw(tip, c1, a);
                for (int j = 0; j < k; j++) Tri(first + j, first + (j + 1) % k, first + k);
            }
            internal void Upload()
            {
                mesh.Clear();
                if (v.Count == 0) return;
                mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(v); mesh.SetColors(c); mesh.SetUVs(0, uv);
                mesh.SetTriangles(t, 0, false);
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 260f);
            }
        }

        static readonly Vector3[] Ico = MakeIco();
        static readonly int[] IcoFaces = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        static Vector3[] MakeIco()
        {
            float g = (1f + Mathf.Sqrt(5f)) * .5f;
            var p = new Vector3[] { new(-1,g,0), new(1,g,0), new(-1,-g,0), new(1,-g,0), new(0,-1,g), new(0,1,g), new(0,-1,-g), new(0,1,-g), new(g,0,-1), new(g,0,1), new(-g,0,-1), new(-g,0,1) };
            for (int i = 0; i < p.Length; i++) p[i].Normalize();
            return p;
        }

        // ------------------------------------------------------------------ who he is
        PlayerController player;
        Animator rig;
        Transform hips, handL, handR, armL, armR, toeL, toeR;
        Renderer[] skins;
        Quaternion hipsRest = Quaternion.identity;
        Material solidMat, fxMat;
        Flames solid, fx;
        Camera view;
        Vector3 origin, eye;
        readonly System.Random dice = new(7);                       // own dice: the traffic's random numbers stay untouched
        struct Spark { internal Vector3 way; internal float speed, size, life, spin; }
        readonly Spark[] sparks = new Spark[52];
        struct Petal { internal Vector3 at, drift, way, side, face; internal float born, spread, turn, size; }
        readonly List<Petal> petals = new(160);

        // The last second of motion: a point on a tail follows the pose the body had a moment earlier.
        const int History = 96;
        struct Sample { internal float t; internal Vector3 body, handL, handR, toeL, toeR; internal Quaternion rot; }
        readonly Sample[] past = new Sample[History];
        int newest = -1, stored;

        // ------------------------------------------------------------------ what happens
        float clock, near;
        internal static float Near { get; private set; }            // how much closer the camera comes, 0..1
        readonly float[] grown = new float[9];
        int tails, beat, step;
        bool live, wasLive, foxHidden;
        float foxAt = -9f, backAt = -9f, pinkAt = -9f, hitAt = -9f, missAt = -9f, landAt = -9f, endAt = -9f, castAt = -9f, letGoAt = -9f;
        bool foxOn, pinkOn;
        int pole = -1, dash, dashes, passed;
        readonly float[] rowGateAt = new float[SlowMoJumpingState.GateCount], gateAt = new float[(SlowMoJumpingState.PoleCount - 1) * 4 + 1];
        bool ropeLeft;
        Vector3 hitFrom, hitBody, ropeFrom, ropeTo, foxBody, landPoint, flight = Vector3.forward;
        float speed;
        float petalDebt;

        Vector3 body; Quaternion turn;                               // now
        Vector3 dir, foxSide, foxUp, nose;                           // the fox now
        float petalWave;

        internal bool RopeLeft => ropeLeft;
        internal bool FoxShown => foxHidden;
        internal Vector3 RopeHand => foxHidden ? nose : ropeLeft ? handL.position : handR.position;

        internal static KitsuneFoxfire Attach(PlayerController who, Transform visual, Animator animator)
        {
            var fire = who.GetComponent<KitsuneFoxfire>();
            if (!fire) fire = who.gameObject.AddComponent<KitsuneFoxfire>();
            fire.enabled = fire.Bind(who, visual, animator);
            return fire.enabled ? fire : null;
        }
        internal static void Detach(PlayerController who)
        {
            var fire = who.GetComponent<KitsuneFoxfire>();
            if (fire) { fire.Stop(); fire.enabled = false; }
        }

        bool Bind(PlayerController who, Transform visual, Animator animator)
        {
            player = who; rig = animator;
            var shader = Resources.Load<Shader>("VFX/FoxfireBody");
            if (!shader || !shader.isSupported || !rig || !rig.isHuman) return false;
            hips = rig.GetBoneTransform(HumanBodyBones.Hips);
            handL = rig.GetBoneTransform(HumanBodyBones.LeftHand); handR = rig.GetBoneTransform(HumanBodyBones.RightHand);
            armL = rig.GetBoneTransform(HumanBodyBones.LeftUpperArm); armR = rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            toeL = rig.GetBoneTransform(HumanBodyBones.LeftToes) ?? rig.GetBoneTransform(HumanBodyBones.LeftFoot);
            toeR = rig.GetBoneTransform(HumanBodyBones.RightToes) ?? rig.GetBoneTransform(HumanBodyBones.RightFoot);
            if (!hips || !handL || !handR || !armL || !armR || !toeL || !toeR) return false;
            AudioService.LoadFox();
            skins = visual.GetComponentsInChildren<Renderer>(true);
            var skin = visual.GetComponentInChildren<SkinnedMeshRenderer>(true);
            int bone = skin ? System.Array.IndexOf(skin.bones, hips) : -1;
            // Bind pose of the pelvis in his own axes, whatever pose the prefab was saved in.
            hipsRest = bone >= 0 ? Quaternion.Inverse(visual.rotation) * skin.transform.rotation * skin.sharedMesh.bindposes[bone].inverse.rotation
                : Quaternion.Inverse(visual.rotation) * hips.rotation;
            if (solid == null)
            {
                solidMat = new Material(shader) { name = "Foxfire body", renderQueue = 2450 };
                fxMat = new Material(shader) { name = "Foxfire flames", renderQueue = 3010 };
                fxMat.SetFloat("_Rim", 0f); fxMat.SetFloat("_ZWrite", 0f);
                fxMat.SetFloat("_Src", (float)BlendMode.SrcAlpha); fxMat.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
                solid = new Flames(this, "Foxfire body"); fx = new Flames(this, "Foxfire flames");
                for (int i = 0; i < sparks.Length; i++)
                    sparks[i] = new Spark { way = Way(), speed = Roll(3f, 9f), size = Roll(.07f, .19f), life = Roll(.3f, .65f), spin = Roll(0f, Tau) };
            }
            Stop();
            return true;
        }

        float Roll(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
        Vector3 Way() { float h = Roll(-1f, 1f), an = Roll(0f, Tau), r = Mathf.Sqrt(1f - h * h); return new Vector3(r * Mathf.Cos(an), h, r * Mathf.Sin(an)); }

        void OnDestroy()
        {
            Near = 0f;
            if (solid != null) { Destroy(solid.mesh); Destroy(fx.mesh); }
            if (solidMat) Destroy(solidMat);
            if (fxMat) Destroy(fxMat);
        }
        void OnDisable() { Show(true); Near = 0f; AudioService.FoxFire(0f, 9f); }

        void Stop()
        {
            Show(true);
            live = wasLive = foxOn = pinkOn = latched = cue = dropped = false;
            foxAt = backAt = pinkAt = hitAt = missAt = landAt = endAt = castAt = letGoAt = -9f;
            clock = near = Near = petalDebt = 0f; tails = beat = step = dash = dashes = passed = stored = 0; newest = pole = -1;
            petals.Clear();
            for (int q = 0; q < gateAt.Length; q++) gateAt[q] = -9f;
        }
        void Show(bool on)
        {
            if (foxHidden == !on) return;
            foxHidden = !on;
            if (skins == null) return;
            foreach (var s in skins) if (s) s.enabled = on;
        }

        void LateUpdate()
        {
            var jump = player ? player.CurrentState as SlowMoJumpingState : null;
            live = jump != null && jump.NineTails;
            if (!live && !wasLive && clock - endAt > 1.6f) { if (foxHidden) Show(true); Near = 0f; return; }
            if (live && !wasLive) { Stop(); live = true; }
            float dt = Time.timeScale > 0f ? Mathf.Min(.05f, Time.unscaledDeltaTime) : 0f;
            clock += dt;
            if (view == null) view = Camera.main;
            eye = view ? view.transform.position : player.transform.position + new Vector3(0f, 8f, -12f);

            if (live) { Follow(jump); Listen(jump); }
            else if (wasLive)
            {
                endAt = clock;
                if (player.CurrentState == player.RidingState) { landAt = clock; landPoint = player.transform.position; AudioService.Fox("LandFire", .60f); }
                if (foxOn) { foxOn = false; backAt = clock; }
                pole = -1;
            }
            wasLive = live;
            AudioService.FoxFire(!live || dt <= 0f ? 0f : foxOn ? jump.FoxDashing ? .42f : .28f : pole >= 0 ? .16f : .02f * tails, Time.unscaledDeltaTime);
            bool shown = foxOn && clock - foxAt >= CurlSeconds;
            Show(!shown);
            if (live && jump.AttachedPole >= 0 && !shown) Aim(jump);

            Record(dt);
            if (shown || clock - backAt < .3f) FoxFrame(jump);
            origin = body;
            float goal = !live ? 0f : foxOn ? pinkOn && clock - pinkAt < 44f / F ? .60f : jump.FoxDashing ? .30f : .42f
                : clock - backAt < 3f ? .16f : tails == 0 ? 0f : .03f + .03f * tails;
            near = Mathf.Lerp(near, goal, 1f - Mathf.Exp(-6f * dt));
            Near = near;

            solid.Clear(); fx.Clear();
            Rope(jump);
            Trick();
            if (jump != null && live) Gates(jump);
            LandingRing();
            if (shown) Fox(jump); else Tails(solid, 1f - Ss(.35f, 1.4f, landAt > 0f ? clock - landAt : endAt > 0f ? (clock - endAt) * 2f : 0f), 1f, body, turn, .92f, .62f, false);
            Blast(foxAt + CurlSeconds, 1.25f);
            Blast(backAt, 1f);
            Smoke();
            Awaken();
            Petals(dt);
            solid.Upload(); fx.Upload();
            Draw(solid, solidMat); Draw(fx, fxMat);
        }

        void Draw(Flames f, Material m)
        {
            if (f.Count == 0) return;
            Graphics.RenderMesh(new RenderParams(m)
            {
                layer = gameObject.layer, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off, worldBounds = new Bounds(origin, Vector3.one * 260f)
            }, f.mesh, 0, Matrix4x4.Translate(origin));
        }

        // ------------------------------------------------------------------ following the swing
        void Follow(SlowMoJumpingState jump)
        {
            flight = jump.Flight;
            int now = jump.AttachedPole;
            if (now != pole)
            {
                if (now >= 0)
                {
                    castAt = clock;
                    ropeLeft = jump.RopeLeft;
                    latched = false;
                    AudioService.Fox("Cast", .50f);
                }
                else { letGoAt = clock; ropeFrom = RopeHand; ropeTo = jump.Pole(pole); }
                pole = now;
            }
            if (jump.Beat != beat)
            {
                beat = jump.Beat;
                signLeft = jump.NextLeft;
                if (jump.BeatPerfect)
                {
                    hitAt = clock; hitFrom = RopeHand; hitBody = hips.position; dash++;
                    step = jump.FoxForm ? 5 : (jump.TailCount + 1) / 2;
                    if (jump.FoxForm && !foxOn) { foxOn = true; foxAt = clock; dash = 0; AudioService.Fox("FoxForm", .95f, 1f, 1.1f); }
                    else AudioService.Fox("Tail", .62f, Step(step - 1));
                }
                else { missAt = clock; pinkOn = false; pinkAt = -9f; AudioService.Fox("Miss", .55f); }   // the tails he keeps burn blue again
            }
            if (jump.PinkForm && !pinkOn) { pinkOn = true; pinkAt = clock; petalDebt = 0f; AudioService.Fox("PinkForm", 1f, 1f, 1.4f); }
            if (jump.FoxDashes > dashes)                             // one roll and a burst at the start of every dash
            {
                if (dashes > 0) { hitAt = clock; hitFrom = nose; hitBody = hips.position; dash++; AudioService.Fox("Dash", .70f); }
            }
            dashes = jump.FoxDashes;
            if (foxOn && !jump.FoxForm) { foxOn = false; backAt = clock; AudioService.Fox("FoxEnd", .60f); }
            int want = jump.TailCount;
            for (int i = tails; i < want; i++) grown[i] = clock;
            tails = want;
        }

        /// The clip already points the rope arm roughly at the hook; the last degrees are done here.
        void Aim(SlowMoJumpingState jump)
        {
            var arm = ropeLeft ? armL : armR; var hand = ropeLeft ? handL : handR;
            var target = jump.Pole(jump.AttachedPole);
            float w = Ss(0f, .10f, clock - castAt);
            var a = hand.position - arm.position; var b = target - arm.position;
            if (a.sqrMagnitude < 1e-5f || b.sqrMagnitude < 1e-5f) return;
            arm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(a, b), w) * arm.rotation;
        }

        void Record(float dt)
        {
            body = hips.position;
            turn = hips.rotation * Quaternion.Inverse(hipsRest);
            if (dt <= 0f && stored > 0) return;
            newest = (newest + 1) % History; stored = Mathf.Min(History, stored + 1);
            past[newest] = new Sample { t = clock, body = body, rot = turn, handL = handL.position, handR = handR.position, toeL = toeL.position, toeR = toeR.position };
            float real = flight.magnitude * Time.timeScale;
            speed = live ? real : 0f;
        }
        Sample Before(float seconds)
        {
            float t = clock - seconds; int i = newest;
            for (int n = 1; n < stored; n++)
            {
                int o = (i - 1 + History) % History;
                if (past[o].t <= t)
                {
                    float k = Mathf.InverseLerp(past[o].t, past[i].t, t);
                    return new Sample
                    {
                        t = t, body = Vector3.Lerp(past[o].body, past[i].body, k), rot = Quaternion.Slerp(past[o].rot, past[i].rot, k),
                        handL = Vector3.Lerp(past[o].handL, past[i].handL, k), handR = Vector3.Lerp(past[o].handR, past[i].handR, k),
                        toeL = Vector3.Lerp(past[o].toeL, past[i].toeL, k), toeR = Vector3.Lerp(past[o].toeR, past[i].toeR, k)
                    };
                }
                i = o;
            }
            return past[i];
        }

        // ------------------------------------------------------------------ blue to pink
        float WaveRadius()
        {
            float a = (clock - pinkAt) * F;
            return a < WaveFrom ? -1f : 5.2f * Ss(WaveFrom - 4f, WaveTo + 2f, a) + 130f * Sq(Mathf.Max(0f, (a - WaveTo) / 34f));
        }
        static float Sq(float x) => x * x;
        bool Changing => pinkAt > 0f && clock - pinkAt < 76f / F;
        float waveR;
        /// 0 blue, 1 pink at a point. Inside the sphere of the wave everything is pink; its rim burns white.
        float PinkAt(Vector3 p, out float burn)
        {
            burn = 0f;
            if (pinkAt < 0f) return 0f;
            if (!Changing) return 1f;
            float d = (p - nose).magnitude;
            if (waveR > 0f && waveR < 9f) burn = Mathf.Exp(-Sq((d - waveR) / .30f));
            return 1f - Ss(waveR - .55f, waveR + .10f, d);
        }

        // ------------------------------------------------------------------ rope
        void Rope(SlowMoJumpingState jump)
        {
            waveR = pinkAt > 0f ? WaveRadius() : -1f;
            float gone = (clock - letGoAt) * F / 11f;
            if (gone >= 0f && gone < 1f && letGoAt > 0f && pole < 0)
            {
                for (int q = 0; q < 14; q++)                         // burns away from the hand
                {
                    float w = Mathf.Lerp(Mathf.Pow(gone, .7f), 1f, q / 13f);
                    var c = Vector3.Lerp(ropeFrom, ropeTo, w) + Vector3.right * (Mathf.Sin(w * 9f + clock * F) * .22f * gone * (1f - w));
                    var d0 = (ropeTo - ropeFrom).normalized; var s0 = Side(d0, Vector3.up);
                    fx.Ring(c, s0, Vector3.Cross(d0, s0), .085f * (1f - gone), .085f * (1f - gone), .9f - .7f * q / 13f, .9f * (1f - gone), 5, q > 0);
                }
            }
            if (jump == null || !live || jump.AttachedPole < 0) return;
            Vector3 start = RopeHand, end = jump.Pole(jump.AttachedPole);
            float go = jump.HookTravel, age = (clock - castAt) * F;
            var tip = Vector3.Lerp(start, end, go); var d = (tip - start).normalized; var side = Side(d, Vector3.up); var up = Vector3.Cross(d, side);
            float slack = (1f - go) * .45f + .03f + .16f * Mathf.Exp(-age / 5f), i = clock * F;
            bool gold = jump.InPerfectWindow;
            const int n = 26;
            for (int pass = 0; pass < 2; pass++)
                for (int q = 0; q < n; q++)
                {
                    float w = q / (n - 1f), env = Mathf.Sin(w * Mathf.PI) * slack;
                    var c = Vector3.Lerp(start, tip, w) + side * (env * Mathf.Sin(w * 13f - i * .9f)) + up * (env * Mathf.Cos(w * 11f - i * .8f));
                    if (pass == 0) ropePath[q] = c;
                    float r = (gold ? .135f : .12f) * (.42f + .58f * Ss(0f, .30f, w)) * (1f + .22f * Mathf.Sin(w * 30f - i * 1.5f));
                    var m = pass == 0 ? solid : fx;
                    if (gold) m.Ring(c, side, up, pass == 0 ? r : r * 2f, pass == 0 ? r : r * 2f, 0f, pass == 0 ? 1f : .38f, 5, q > 0, GoldRamp, pass == 0 ? 0f : 1f);
                    else m.Ring(c, side, up, pass == 0 ? r : r * 2f, pass == 0 ? r : r * 2f, pass == 0 ? .12f : .62f, pass == 0 ? 1f : .38f, 5, q > 0);
                    if (pass == 0 && q >= 2 && q < n - 2 && (q - 2) % 3 == 0)
                    {
                        float an = q * 2.4f + i * .55f; var o = side * Mathf.Cos(an) + up * Mathf.Sin(an);
                        if (gold) fx.Spike(c + o * .06f, c + o * .30f - d * .34f, .06f, side, up, GoldCore, Gold, .85f, 3);
                        else fx.Spike(c + o * .06f, c + o * .30f - d * .34f, .06f, side, up, .3f, .8f, .85f, 3);
                    }
                }
            if (!inkRig) inkRig = GrappleRig.Ensure(player);
            inkRig.InkRope(ropePath, n, gold ? .15f : .135f);
            float k = age - 7f;
            if (k >= 0f && k < 12f) Star(end, k / 12f, 1f, 10, null, null);
        }
        readonly Vector3[] ropePath = new Vector3[26];
        GrappleRig inkRig;
        static readonly Color[] GoldRamp = { GoldCore, Gold, Gold, Gold };

        void Star(Vector3 p, float x, float size, int n, Color? c0, Color? c1)
        {
            var vd = (eye - p).normalized; var s1 = Side(vd, Vector3.up); var u1 = Vector3.Cross(vd, s1);
            for (int j = 0; j < n; j++)
            {
                float an = j / (float)n * Tau + .2f; var d = s1 * Mathf.Cos(an) + u1 * Mathf.Sin(an); var q = Vector3.Cross(vd, d) * (.09f * size * (1f - x));
                float r0 = size * (.15f + .9f * (1f - Mathf.Pow(1f - x, 3f))), l = size * (j % 2 == 1 ? .9f : .5f) * (1f - x), a = 1f - x * x;
                int f = c0.HasValue ? fx.Raw(p + d * r0 + q, c0.Value, a) : fx.Hot(p + d * r0 + q, 0f, a);
                if (c0.HasValue) { fx.Raw(p + d * r0 - q, c0.Value, a); fx.Raw(p + d * (r0 + l), c1.Value, a); }
                else { fx.Hot(p + d * r0 - q, 0f, a); fx.Hot(p + d * (r0 + l), .4f, a); }
                fx.Tri(f, f + 1, f + 2);
            }
        }

        // ------------------------------------------------------------------ tails
        static readonly float[] TailAt = { 0f, .15f, .45f, .70f, .87f, 1f }, TailWide = { .018f, .045f, .115f, .165f, .110f, .003f };
        static readonly float[] TailHeatAt = { 0f, .45f, .70f, .86f, 1f }, TailHeat = { .95f, .75f, .45f, .06f, 0f };
        static readonly int[] Order = { 0, 1, -1, 2, -2, 3, -3, 4, -4 };   // the middle tail first, then pairs outward
        const int TailPoints = 15;
        readonly Vector3[] line = new Vector3[TailPoints], ways = new Vector3[TailPoints];

        /// he: x left, y back, z up, as the shapes were drawn.
        static Vector3 Own(Quaternion r, float left, float back, float up) => r * new Vector3(-left, up, -back);

        void Tails(Flames m, float size, float spread, Vector3 root, Quaternion frame, float lift, float back, bool stiff)
        {
            if (tails == 0 || size <= .02f || newest < 0) return;
            var wind = speed > .1f ? -flight.normalized * Mathf.Min(1f, speed / 34f) : Vector3.zero;
            float t = clock;
            for (int a = 0; a < tails; a++)
            {
                float age = (t - grown[a]) * F, g = Ss(0f, 16f, age) * (1f + .22f * Mathf.Sin(Mathf.Min(1f, age / 26f) * Mathf.PI)) * size;
                if (g < .02f) continue;
                int j = Order[a]; float phi = 21f * Mathf.Deg2Rad * j * spread, L = (1.95f - .10f * Mathf.Abs(j)) * g;
                var at = root + Own(frame, Mathf.Sin(phi) * .084f, stiff ? 0f : .18f, .024f);
                for (int q = 0; q < TailPoints; q++)
                {
                    float w = q / (TailPoints - 1f);
                    var r = stiff ? frame : Before(w * 11f / F).rot;
                    float curl = phi * (.45f + .75f * w) + .34f * Mathf.Sin(w * 4.4f - t * 11f + a * 1.3f) * w;
                    var d = Own(r, Mathf.Sin(curl), back + .25f * w, Mathf.Cos(curl) * lift).normalized;
                    ways[q] = (d * (1f - .35f * w) + wind * (.62f * Mathf.Pow(w, 1.2f))).normalized;
                    line[q] = at;
                    at += ways[q] * (L / (TailPoints - 1f));
                }
                var backWay = Own(frame, 0f, 1f, 0f);
                for (int q = 0; q < TailPoints; q++)
                {
                    float w = q / (TailPoints - 1f);
                    var tan = (line[Mathf.Min(TailPoints - 1, q + 1)] - line[Mathf.Max(0, q - 1)]).normalized;
                    var side = Vector3.Cross(tan, backWay); side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
                    var up = Vector3.Cross(side, tan);
                    float wide = Interp(w, TailAt, TailWide) * (.4f + .6f * Mathf.Min(g, 1.1f)) * (1f + .10f * Mathf.Sin(w * 20f - t * 30f + a));
                    m.Ring(line[q], side, up, wide, wide * .55f, Interp(w, TailHeatAt, TailHeat), 1f, 5, q > 0);
                    ways[q] = side * wide;
                }
                for (int e = 0; e < 3; e++)                          // licks along the edge
                {
                    int q = 7 + 2 * e; float sg = e == 1 ? -1f : 1f;
                    var tan = (line[q + 1] - line[q - 1]).normalized; var side = ways[q].normalized; var b = line[q] + ways[q] * (sg * .75f);
                    m.Spike(b, b + tan * (.26f * g) + side * (sg * .13f * g), .05f * g, Vector3.Cross(side, tan), tan, .45f, .95f, 1f);
                }
            }
        }

        // ------------------------------------------------------------------ the fire of each trick
        delegate Vector3 Pick(Sample s);
        static readonly Pick ToeLeft = s => s.toeL, ToeRight = s => s.toeR, HandLeft = s => s.handL, HandRight = s => s.handR;

        /// Streak behind a hand or foot. The forward travel is shortened so the curl of the move shows.
        void Trail(Pick pick, float back, float width)
        {
            int n = Mathf.Min(16, Mathf.FloorToInt(back) + 1);
            if (n < 4 || width <= 0f) return;
            var vd = (eye - body).normalized; int first = fx.Count;
            for (int q = 0; q < n; q++)
            {
                float age = q / (n - 1f); var s = Before(age * back / F); var s2 = Before((age * back + 1f) / F);
                var c = pick(s) + (body - s.body) * .70f; var c2 = pick(s2) + (body - s2.body) * .70f;
                var sd = Vector3.Cross(c - c2, vd); sd = sd.sqrMagnitude > 1e-9f ? sd.normalized : Vector3.up;
                float w = width * Mathf.Pow(1f - age, .8f), a = .8f * (1f - age);
                fx.Hot(c + sd * w, .02f + .8f * age, a); fx.Hot(c - sd * w, .02f + .8f * age, a);
                if (q > 0) { int k = first + (q - 1) * 2; fx.Quad(k, k + 1, k + 3, k + 2); }
            }
        }

        void Trick()
        {
            float u = clock - hitAt, i = clock * F;
            if (hitAt < 0f || u > .6f) return;
            if (u < .30f)
                Star(hitFrom + (body - hitBody) * .55f, u / .30f, step < 5 ? 1.15f : 1.6f, 12, new Color(1f, .93f, .55f), step < 5 ? Gold : Heat(.4f, pinkOn ? Pinks : Blues));
            if (foxOn || step > 4 || !live) return;
            var d = flight.normalized; var s1 = Side(d, Vector3.up); var u1 = Vector3.Cross(d, s1);
            if (step == 1 && u < .50f)
            {
                float k = 1f - Ss(.38f, .5f, u), back = Mathf.Min(15f, u * F + 1f);
                Trail(ropeLeft ? ToeLeft : ToeRight, back, .17f * k); Trail(HandLeft, back, .09f * k); Trail(HandRight, back, .09f * k);
            }
            if (step == 2 && u < .52f)                               // drill: three blades wound round him, meeting at the point
            {
                float fade = 1f - Ss(.40f, .52f, u), open = Ss(.03f, .13f, u);
                for (int b = 0; b < 3; b++)
                {
                    int first = fx.Count;
                    for (int q = 0; q < 30; q++)
                    {
                        float w = q / 29f, an = b * Tau / 3f + w * 9.5f - i * .75f, r = (.06f + .80f * Mathf.Pow(w, .8f)) * open;
                        var o = s1 * Mathf.Cos(an) + u1 * Mathf.Sin(an); var c = body + d * (1.75f - 3.3f * w) + o * r;
                        float wd = .20f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(w * 1.05f) * Mathf.PI)), .6f) * fade, a = .85f * fade * (1f - w * w * w);
                        fx.Hot(c + o * wd, .05f + .9f * w, a); fx.Hot(c - o * (wd * .5f) - d * wd, .05f + .9f * w, a);
                        if (q > 0) { int k = first + (q - 1) * 2; fx.Quad(k, k + 1, k + 3, k + 2); }
                    }
                }
            }
            if (step == 3 && u > .06f && u < .50f)                    // fire ball: tongues running round him the way he rolls
            {
                float g = Ss(.06f, .16f, u) * (1f - Ss(.38f, .5f, u));
                for (int b = 0; b < 5; b++)
                    for (int q = 0; q < 16; q++)
                    {
                        float w = q / 15f, an = b * 1.2566f + w * 1.5f - i * .55f, r = (.74f + .34f * w) * g * 1.1f;
                        var ring = d * Mathf.Cos(an) - u1 * Mathf.Sin(an);
                        float wd = .20f * Mathf.Max(0f, Mathf.Sin(Mathf.Pow(1f - w, .7f) * Mathf.PI * .93f)) * g;
                        solid.Ring(body + ring * r + s1 * ((b - 2) * .17f) + Vector3.up * .1f, s1, ring, wd * 1.25f, wd * .55f, .85f - .85f * w, 1f, 5, q > 0);
                    }
                for (int b = 0; b < 8; b++)
                {
                    float an = b * .785f + i * .9f; var q = body - d * (.5f + .25f * (b % 3)) + (s1 * Mathf.Cos(an) + u1 * Mathf.Sin(an)) * (.6f * g);
                    fx.Spike(q, q - d * ((1.3f + .5f * Mathf.Sin(i * 1.3f + b)) * g), .14f * g, s1, u1, .3f, 1f, .8f);
                }
            }
            if (step == 4 && u < .55f)                               // the fox sign
            {
                float g = Ss(.10f, .20f, u) * (1f - Ss(.42f, .55f, u));
                if (g <= .01f) return;
                var p = (signLeft ? handL : handR).position + Vector3.up * .12f; var vd = (eye - p).normalized; var a1 = Side(vd, Vector3.up); var b1 = Vector3.Cross(vd, a1);
                for (int ring = 0; ring < 2; ring++)
                {
                    float r = (ring == 0 ? .62f : .44f) * (.6f + .4f * g), wd = ring == 0 ? .05f : .03f; int first = fx.Count;
                    for (int q = 0; q <= 32; q++)
                    {
                        float an = q * Tau / 32f; var o = a1 * Mathf.Cos(an) + b1 * Mathf.Sin(an);
                        fx.Hot(p + o * ((r + wd) * (q % 4 == 0 ? 1.1f : 1f)), .4f, .9f * g); fx.Hot(p + o * r, 0f, .9f * g);
                        if (q > 0) { int k = first + (q - 1) * 2; fx.Quad(k, k + 1, k + 3, k + 2); }
                    }
                }
                for (int b = 0; b < 6; b++)
                {
                    float an = i * .12f + b * 1.047f;
                    Ball(solid, p + (a1 * Mathf.Cos(an) + b1 * Mathf.Sin(an)) * .86f, Vector3.one * (.10f * g), .25f, .5f, 1f);
                }
            }
        }
        bool signLeft;                                               // the hand that throws next makes the fox sign

        void Ball(Flames m, Vector3 at, Vector3 r, float heat, float top, float a)
        {
            int first = m.Count;
            for (int q = 0; q < Ico.Length; q++) m.Hot(at + Vector3.Scale(Ico[q], r), heat + top * Ico[q].y, a);
            for (int q = 0; q < IcoFaces.Length; q += 3) m.Tri(first + IcoFaces[q], first + IcoFaces[q + 1], first + IcoFaces[q + 2]);
        }

        // ------------------------------------------------------------------ the flame fox
        // Stations: distance behind the nose, half width, half height, height of the centre.
        static readonly float[] Along = { 0f, .05f, .095f, .13f, .18f, .24f, .32f, .42f, .50f, .58f, .64f };
        static readonly float[] Wide = { .0163f, .0398f, .0711f, .1400f, .1258f, .1063f, .1259f, .1108f, .0945f, .0920f, .0449f };
        static readonly float[] Tall = { .0163f, .0361f, .0644f, .1095f, .1171f, .1208f, .1334f, .1143f, .0974f, .0960f, .0528f };
        static readonly float[] Rise = { .325f, .330f, .343f, .357f, .357f, .330f, .287f, .275f, .275f, .275f, .287f };
        readonly Vector3[] at = new Vector3[11], sideAt = new Vector3[11], upAt = new Vector3[11];

        float Awake01 { get { float a = (clock - pinkAt) * F; return pinkAt < 0f ? 0f : Ss(4f, 16f, a) * (1f - Ss(36f, 54f, a)); } }

        void FoxFrame(SlowMoJumpingState jump)
        {
            var want = flight.sqrMagnitude > .01f ? flight.normalized : Vector3.forward;
            foxBody = foxBody == Vector3.zero || clock - foxAt < CurlSeconds + .02f ? want : Vector3.Slerp(foxBody, want, 1f - Mathf.Exp(-14f * Mathf.Min(.05f, Time.unscaledDeltaTime)));
            dir = foxBody; dir.y *= 1.15f; dir.Normalize();
            dir = (dir + Vector3.up * (.85f * Awake01)).normalized;
            var sd = Side(dir, Vector3.up); var up = Vector3.Cross(dir, sd);   // sd is his right
            float roll = 0f;
            if (jump != null && live && jump.AttachedPole >= 0)
                roll = .35f * Mathf.Sign(jump.Pole(jump.AttachedPole).x - body.x) * Mathf.Sin(jump.HookTravel * Mathf.PI * .5f);
            float u = (clock - hitAt) * F / 24f;                      // a flame dash: one roll about his own length
            if (dash > 0 && u > 0f && u < 1f && !(pinkOn && Mathf.Abs(hitAt - pinkAt) < .01f)) roll += Tau * Ss(0f, 1f, u) * (dash % 2 == 0 ? 1f : -1f);
            float c = Mathf.Cos(roll), s = Mathf.Sin(roll);
            foxSide = sd * c - up * s; foxUp = up * c + sd * s;
            nose = body + dir * (.62f * FoxSize) + foxUp * .02f;
        }

        void Fox(SlowMoJumpingState jump)
        {
            float i = clock * F, a = (clock - foxAt) * F - CurlSeconds * F, grow = Ss(-1f, 7f, a) * (1f + .25f * Mathf.Exp(-Mathf.Max(0f, a) / 6f)), aw = Awake01;
            bool hang = jump != null && live && jump.AttachedPole >= 0;
            float leap = 1f - Ss(14f, 26f, (clock - hitAt) * F), tuck = hang ? Mathf.Clamp01(1f - Mathf.Abs(jump.SwingAngle) / 45f) : 0f;
            float arch = .16f * tuck + .035f * Mathf.Sin(clock * 13f), thick = 1.06f * FoxSize * grow, K = FoxSize * grow;
            Vector3 d = dir;
            for (int q = 0; q < at.Length; q++)
            {
                float bend = Mathf.Clamp01(Along[q] / .95f);
                at[q] = nose - d * (Along[q] * K) + foxUp * ((Rise[q] - .33f) * K + arch * Mathf.Sin(bend * Mathf.PI) * .8f * grow) + foxSide * (.05f * Mathf.Sin(clock * 15f - Along[q] * 6f) * bend);
            }
            float white = 1f - .62f * (pinkAt < 0f ? 0f : Ss(WaveFrom, WaveTo, (clock - pinkAt) * F));
            const int kk = 10; int first = solid.Count;
            for (int q = 0; q < at.Length; q++)
            {
                var tan = (at[Mathf.Max(0, q - 1)] - at[Mathf.Min(at.Length - 1, q + 1)]).normalized;
                sideAt[q] = Vector3.Cross(foxUp, tan).normalized; upAt[q] = Vector3.Cross(tan, sideAt[q]);
                for (int j = 0; j < kk; j++)                         // white under him, deep colour along the back
                {
                    float an = j * Tau / kk, sv = Mathf.Sin(an);
                    float shade = Mathf.Clamp01(.42f + .42f * sv - (Along[q] < .14f ? .30f : 0f) + .10f * (q % 2)) * white;
                    solid.Hot(at[q] + sideAt[q] * (Mathf.Cos(an) * Wide[q] * thick) + upAt[q] * (sv * Tall[q] * thick), shade, 1f);
                }
                if (q > 0) for (int j = 0; j < kk; j++) { int r = first + (q - 1) * kk, j2 = (j + 1) % kk; solid.Quad(r + j, r + j2, r + kk + j2, r + kk + j); }
            }
            for (int j = 1; j < kk - 1; j++) { solid.Tri(first, first + j, first + j + 1); int e = first + (at.Length - 1) * kk; solid.Tri(e, e + j, e + j + 1); }
            Vector3 H(int k, float s, float h, float e = 0f) => at[k] + (sideAt[k] * s + upAt[k] * h + d * e) * thick;
            var ink = pinkOn ? Pinks[3] : Blues[3];
            for (int sg = -1; sg <= 1; sg += 2)
            {
                var b = H(4, sg * .066f, .070f); solid.Spike(b, b + (upAt[4] * .190f + sideAt[4] * (sg * .070f) - d * .060f) * thick, .052f * thick, sideAt[4], d, .55f, 1f, 1f);
                b = H(4, sg * .064f, .080f, .022f); solid.Spike(b, b + (upAt[4] * .110f + sideAt[4] * (sg * .040f) - d * .028f) * thick, .028f * thick, sideAt[4], d, ink, ink, 1f);
                b = H(3, sg * .090f, -.03f); solid.Spike(b, b + (sideAt[3] * (sg * .090f) - d * .150f - upAt[3] * .04f) * thick, .046f * thick, upAt[3], d, 0f, .35f, 1f);
                var e0 = H(3, sg * .098f, .052f, .034f);              // slanted dark eyes and the red mask stroke
                int n = solid.Raw(e0 + (d * .034f - upAt[3] * .008f) * thick, ink * .4f, 1f);
                solid.Raw(e0 + (-d * .030f + upAt[3] * .026f + sideAt[3] * (sg * .016f)) * thick, ink * .4f, 1f); solid.Raw(e0 + (-d * .012f - upAt[3] * .006f + sideAt[3] * (sg * .016f)) * thick, ink * .4f, 1f); solid.Tri(n, n + 1, n + 2);
                var red = new Color(.9f, .06f, .10f);
                n = solid.Raw(e0 + (d * .044f + upAt[3] * .002f) * thick, red, 1f, 1f);
                solid.Raw(e0 + (-d * .046f + upAt[3] * .046f + sideAt[3] * (sg * .018f)) * thick, red, 1f, 1f); solid.Raw(e0 + (-d * .030f + upAt[3] * .030f + sideAt[3] * (sg * .019f)) * thick, red, 1f, 1f); solid.Tri(n, n + 1, n + 2);
                for (int hind = 0; hind < 2; hind++)
                {
                    int k = hind == 1 ? 10 : 6; var hip = H(k, sg * .045f, -.030f); float ph = sg * .30f + (hind == 1 ? .5f : 0f);
                    float stretch = (hind == 0 ? 1f : -1f) * (1f - tuck), swing = .12f * Mathf.Sin(clock * 12f + ph * 3f);
                    var foot = hip + (d * (stretch * .26f + swing * .4f + (hind == 1 ? -.04f : .10f) * tuck) - upAt[k] * (.10f + .10f * tuck + .02f * sg) + sideAt[k] * (sg * .03f)) * thick;
                    var v = foot - hip; float l1 = .155f * thick, L = Mathf.Min(v.magnitude, 2f * l1 - .004f); var vn = v.normalized; foot = hip + vn * L;
                    var pr = hind == 1 ? d : -d; pr = (pr - vn * Vector3.Dot(pr, vn)).normalized;
                    var joint = hip + vn * (L * .5f) + pr * Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - L * L * .25f)); var fr = Vector3.Cross(vn, sideAt[k]);
                    solid.Ring(hip, sideAt[k], fr, .056f * thick, .066f * thick, .3f, 1f, 5, false);
                    solid.Ring(joint, sideAt[k], fr, .034f * thick, .038f * thick, .5f, 1f, 5, true);
                    solid.Ring(foot, sideAt[k], fr, .024f * thick, .026f * thick, .8f, 1f, 5, true);
                    solid.Ring(foot + (v + d * .1f).normalized * (.06f * thick), sideAt[k], fr, .012f * thick, .012f * thick, .95f, 1f, 5, true);
                }
            }
            for (int q = 5; q < at.Length; q++)                       // mane and back of flames
            {
                float fl = .6f + .4f * Mathf.Sin(i * .9f + q * 2.1f); var b = at[q] + upAt[q] * (Tall[q] * thick * .85f);
                fx.Spike(b, b + (upAt[q] * (.07f + .05f * fl) - d * (.14f + .06f * fl)) * thick, .034f * thick, sideAt[q], d, .35f, 1f, .92f);
            }
            Tails(solid, (1.12f + .28f * aw) * grow, 1f + .30f * aw, at[10], Quaternion.LookRotation(d, foxUp), .55f + .45f * aw, 1.05f - .65f * aw, true);
            for (int b = 0; b < 4; b++)                              // streaks off the paws
            {
                float an = b * 1.571f + .6f; var o = body + foxSide * (Mathf.Cos(an) * .55f) + foxUp * (Mathf.Sin(an) * .40f);
                for (int q = 0; q < 18; q++)
                {
                    float w = q / 17f, r = .042f * (1f - w) * (.4f + leap);
                    fx.Ring(o + d * (-.3f - w * (2.6f + 1.6f * leap)) + foxUp * (.12f * Mathf.Sin(w * 8f - i * .8f + b)), foxSide, foxUp, r, r, .35f + .65f * w, .55f * (1f - w) * (.35f + .65f * leap), 4, q > 0);
                }
            }
        }

        // ------------------------------------------------------------------ changes of form
        void Blast(float when, float size)
        {
            float a = clock - when;
            if (when < 0f || a < -.04f || a >= .7f) return;
            float now = Mathf.Max(a, 0f);
            foreach (var s in sparks)
            {
                float x = now / s.life;
                if (x >= 1f) continue;
                var p = body + s.way * (s.speed * size * (1f - Mathf.Exp(-now * 7f)) / 7f * 1.3f); float q = s.size * size * Mathf.Pow(1f - x, .7f);
                var s1 = Vector3.Cross(s.way, new Vector3(Mathf.Cos(s.spin), .3f, Mathf.Sin(s.spin))).normalized;
                fx.Spike(p, p + s.way * (q * (3f + 3f * Mathf.Exp(-now * 12f))), q * .55f, s1, Vector3.Cross(s.way, s1), .05f + .6f * x, .5f + .5f * x, 1f - x * x, 3);
            }
            for (int j = 0; j < 16; j++)                              // puffs that cover the change
            {
                float x = (a + .04f) / (.20f + .018f * j);
                if (x < 0f || x >= 1f) continue;
                float r = sparks[j].size * 3.6f * size * Mathf.Min(1f, .4f + x * 4f) * (1f - Mathf.Pow(x, 2.2f));
                var at0 = body + Vector3.Scale(sparks[j].way, new Vector3(.8f, 1.1f, .8f)) * ((.28f + .9f * x) * size); int first = solid.Count;
                for (int q = 0; q < Ico.Length; q++) { float hi = Mathf.Max(0f, Ico[q].y); var v = Ico[q] * r; v.y *= 1f + .9f * hi; solid.Hot(at0 + v, x + .3f * hi, 1f); }
                for (int q = 0; q < IcoFaces.Length; q += 3) solid.Tri(first + IcoFaces[q], first + IcoFaces[q + 1], first + IcoFaces[q + 2]);
            }
            if (a >= 0f) Star(body, Mathf.Min(1f, a / .45f), 2.4f * size, 16, null, null);
        }

        /// A miss: two tails burst into dull sparks.
        void Smoke()
        {
            float a = (clock - missAt) * 2f;
            if (missAt < 0f || a >= 1f) return;
            for (int j = 0; j < 18; j++)
            {
                var s = sparks[j]; var way = new Vector3(s.way.x, s.way.y + .2f, s.way.z * .4f - .8f).normalized;
                var p = body + way * (.4f + s.speed * .22f * a) - flight.normalized * (2.2f * a); float r = s.size * .9f * (1f - a), k = .2f * (1f - a); int first = fx.Count;
                for (int q = 0; q < Ico.Length; q++) fx.Raw(p + Ico[q] * r, new Color(.10f + k, .14f + k, .24f + k), .75f * (1f - a));
                for (int q = 0; q < IcoFaces.Length; q += 3) fx.Tri(first + IcoFaces[q], first + IcoFaces[q + 1], first + IcoFaces[q + 2]);
            }
        }

        static readonly float[] LeafAt = { 0f, .12f, .45f, .75f, .92f, 1f }, LeafWide = { .05f, .28f, .86f, 1f, .62f, .30f };
        /// Blue to pink: blue fire is drawn in, a flower of pink fire opens behind him, the old flame peels off.
        void Awaken()
        {
            float a = (clock - pinkAt) * F;
            if (pinkAt < 0f || a >= 66f || !foxOn) return;
            var o = body + Vector3.up * .1f; var vd = (eye - o).normalized; var s1 = Side(vd, Vector3.up); var u1 = Vector3.Cross(vd, s1);
            for (int j = 0; j < 40; j++)
            {
                float x = (a - j % 8) / 11f;
                if (x <= 0f || x >= 1f) continue;
                var w = sparks[j].way; var q = (w + Vector3.Cross(w, vd) * (.5f * (1f - x))).normalized; var p = o + q * (.35f + 3.9f * Mathf.Pow(1f - x, 1.6f)); var sd = Side(q, new Vector3(.3f, 1f, .2f));
                fx.Spike(p, p + q * (.5f + 1.1f * (1f - x)), sparks[j].size * .75f * (.3f + x), sd, Vector3.Cross(q, sd), Heat(.05f, Blues), Heat(.9f, Blues), Mathf.Min(1f, x * 3f), 3);
            }
            float y = (a - 11f) / 14f;
            if (y >= 0f && y < 1f)                                   // spark at the turn
                for (int j = 0; j < 8; j++)
                {
                    float an = j * .7854f + .3f, l = (j % 2 == 0 ? 3.6f : 1.7f) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, y * 1.15f + .12f)); var q = s1 * Mathf.Cos(an) + u1 * Mathf.Sin(an);
                    var n = Vector3.Cross(vd, q) * (.11f * (1f - y)); var c0 = o + vd * .9f; int f = fx.Raw(c0 + n, Color.white, 1f - y * y); fx.Raw(c0 - n, Color.white, 1f - y * y); fx.Raw(c0 + q * l, Pinks[1], 1f - y * y); fx.Tri(f, f + 1, f + 2);
                }
            y = (a - 13f) / 26f;
            for (int ring = 0; ring < 2 && y >= 0f && y < 1f; ring++)
            {
                float z = ring == 0 ? y : (y - .14f) / .86f;
                if (z <= 0f) continue;
                var pal = ring == 0 ? Pinks : Blues; float R = 4.6f * (1f - Mathf.Pow(1f - z, 3f)), w = (ring == 0 ? .20f : .10f) * (1f - z), al = .95f * Mathf.Pow(1f - z, .7f); int first = fx.Count;
                for (int q = 0; q <= 48; q++)
                {
                    float an = q * Tau / 48f; var c = s1 * Mathf.Cos(an) + u1 * Mathf.Sin(an);
                    fx.Raw(o + c * (R + w), Heat(.55f, pal), al); fx.Raw(o + c * Mathf.Max(0f, R - w), Heat(.02f, pal), al);
                    if (q > 0) { int k = first + (q - 1) * 2; fx.Quad(k, k + 1, k + 3, k + 2); }
                }
            }
            y = (a - 14f) / 48f;
            if (y >= 0f && y < 1f)                                   // five flame petals behind him
            {
                float op = Ss(0f, .30f, y) * (1f + .12f * Mathf.Sin(Mathf.Min(1f, y / .42f) * Mathf.PI)), stay = 1f - Ss(.58f, 1f, y); var c0 = o - vd * 1.7f;
                for (int ring = 0; ring < 2; ring++)
                    for (int j = 0; j < 5; j++)
                    {
                        float ln = ring == 0 ? 2.65f : 1.65f, wd = ring == 0 ? 1.02f : .60f, al = (ring == 0 ? .74f : .88f) * stay;
                        float an = j * 1.2566f + (ring == 0 ? 0f : .628f) + Mathf.PI * .5f + (.5f * y - .25f) * (ring == 0 ? -1f : 1f); var q = s1 * Mathf.Cos(an) + u1 * Mathf.Sin(an); var n = Vector3.Cross(vd, q); int first = fx.Count;
                        for (int k = 0; k < 12; k++)
                        {
                            float w = k / 11f, half = wd * Interp(w, LeafAt, LeafWide) * op * (.6f + .4f * stay), L = ln * op * (1f + .25f * (1f - stay)) * w, alpha = al * (.62f + .38f * w);
                            var edge = Heat(.12f + .80f * (1f - w * w * w), Pinks); var mid = Heat(.40f + .60f * (1f - w), Pinks);
                            fx.Raw(c0 + q * L + n * half, edge, alpha); fx.Raw(c0 + q * (L - (k == 11 ? .13f * ln * op : 0f)), mid, alpha); fx.Raw(c0 + q * L - n * half, edge, alpha);
                            if (k > 0) { int e = first + (k - 1) * 3; fx.Quad(e, e + 1, e + 4, e + 3); fx.Quad(e + 1, e + 2, e + 5, e + 4); }
                        }
                    }
            }
            for (int j = 0; j < 44; j++)                              // the blue flame torn off behind the wave
            {
                float x = (a - (WaveFrom + 1f + j * .58f)) / 17f;
                if (x <= 0f || x >= 1f) continue;
                var s = sparks[j]; float along = .55f - 3f * (j / 44f), r = s.size * 1.35f * Mathf.Pow(1f - x, .8f);
                var p = body + dir * (along * FoxSize * .62f) + (foxSide * s.way.x + foxUp * Mathf.Abs(s.way.y)) * (.25f + 1.5f * x) - dir * (2.6f * x) + Vector3.up * (.7f * x * x); var lick = (foxUp - dir).normalized; int first = fx.Count;
                for (int q = 0; q < Ico.Length; q++) { float hi = Mathf.Max(0f, Ico[q].y); fx.Raw(p + Ico[q] * r + lick * (hi * s.size * 1.8f * (1f - x)), Heat(.15f + .5f * x + .4f * hi, Blues), .95f * (1f - x * x)); }
                for (int q = 0; q < IcoFaces.Length; q += 3) fx.Tri(first + IcoFaces[q], first + IcoFaces[q + 1], first + IcoFaces[q + 2]);
            }
        }

        /// Blossom petals whirl off the pink fox and off the tails afterwards.
        void Petals(float dt)
        {
            float since = (clock - pinkAt) * F;
            if (pinkAt > 0f && since > 14f && (live || clock - endAt < .4f))
            {
                petalDebt += dt * F * (since < 21f ? 6f : 1f);
                for (; petalDebt >= 1f && petals.Count < 150; petalDebt -= 1f)
                {
                    var a = Way();
                    petals.Add(new Petal { at = body, drift = flight * (Time.timeScale * 1.05f / 2.2f), way = a, side = Way(), face = Way(), born = clock, spread = since < 21f ? 3.4f : 1.5f, turn = Roll(5f, 11f), size = Roll(.10f, .19f) });
                }
                petalDebt = Mathf.Min(petalDebt, 1f);
            }
            for (int q = petals.Count - 1; q >= 0; q--)
            {
                var e = petals[q]; float a = clock - e.born, x = a * F / 44f;
                if (x >= 1f) { petals.RemoveAt(q); continue; }
                var p = e.at + e.drift * (1f - Mathf.Exp(-a * 2.2f)) + e.way * (.5f + e.spread * (1f - Mathf.Exp(-a * 4f))) + Vector3.down * (.7f * a * a);
                var s1 = Quaternion.AngleAxis(a * e.turn * Mathf.Rad2Deg, e.face) * Side(e.face, e.side); var u1 = Vector3.Cross(s1, e.side).normalized; float r = e.size * (1f - x * x * x), al = .95f * (1f - x * x * x);
                int f = fx.Raw(p - s1 * r, Pinks[2], al); fx.Raw(p + u1 * (r * .55f), Pinks[1], al); fx.Raw(p + s1 * (r * .8f), Pinks[0], al); fx.Raw(p - u1 * (r * .55f), Pinks[1], al); fx.Quad(f, f + 1, f + 2, f + 3);
            }
        }

        // ------------------------------------------------------------------ shrine gates, and the landing
        static readonly Color GateRed = new(1f, .13f, .025f), GatePale = new(1f, .62f, .70f), GateInk = new(.025f, .02f, .06f), GateGold = new(1f, .55f, .05f);

        /// On the hooks he flies through the same paper rings as everyone (GrappleRig draws them); only the fox gets gates.
        void Gates(SlowMoJumpingState jump)
        {
            for (int q = 0; q < jump.skyRoute.Length && !jump.FinalDrop; q++)
            {
                var item = jump.skyRoute[q];
                if (item.kind == SlowMoJumpingState.SkyPrize.Coin) continue;
                if (item.taken && gateAt[q] < 0f) { gateAt[q] = clock; Chime(4, false); }
            }
            if (jump.GatesPassed != passed)
            {
                for (int q = passed; q < jump.GatesPassed; q++)
                {
                    rowGateAt[q] = clock;
                    bool last = jump.foxGates[q].last;
                    Chime(q, last);
                    HijackHighway.Gameplay.Mechanics.CameraController.Instance?.TriggerShake(last ? .20f : .10f, last ? .24f : .13f);
                }
                passed = jump.GatesPassed;
            }
            if (!jump.FoxForm && passed == 0) return;
            for (int q = 0; q < jump.foxGates.Length; q++)
            {
                var gate = jump.foxGates[q];
                if (!gate.taken && !jump.FoxRunning) continue;
                Torii(gate.position + Vector3.up * GateLift, 2.5f, 1f, gate.taken ? clock - rowGateAt[q] : -1f, Color.Lerp(GateRed, GatePale, PinkAt(gate.position, out _)), gate.last);
            }
            if (!jump.FoxDashing) return;
            for (int j = 0; j < 14; j++)                             // air rushing past him
            {
                float w = Mathf.Repeat(clock * 3.2f + j * .381f, 1f), an = j * 2.4f, r = 2.2f + 1.5f * ((j * 7) % 5) / 5f;
                var c = body + new Vector3(Mathf.Cos(an) * r, Mathf.Sin(an) * r, 11f - 20f * w);
                fx.Spike(c, c + Vector3.back * 3.4f, .045f, Vector3.right, Vector3.up, .05f, .6f, .75f * Mathf.Sin(w * Mathf.PI), 3);
            }
        }

        /// One gate around c: w is half the opening, s the size of the timber. Passed: seconds since he burst through it, or -1.
        /// It swings open like a door the moment he is in it, so its beam never covers him. Only the last gate of a
        /// row bursts; the others just flick aside and keep the run clean.
        const float GateLift = 1.2f;
        void Torii(Vector3 c, float w, float s, float passed, Color paint, bool burst)
        {
            float ahead = c.z - body.z;
            float lasts = burst ? .34f : .20f;
            if (ahead > 74f || ahead < -14f || passed > lasts) return;
            float x = passed < 0f ? 0f : passed / lasts, open = 1f - (1f - x) * (1f - x), i = clock * F;
            float size = Ss(0f, 12f, 74f - ahead) * (passed < 0f ? Mathf.Clamp01(1f + ahead / 4f) : 1f - x * x * x);
            if (size <= .02f) return;
            float flash = passed <= 0f ? 0f : (burst ? .6f : .25f) * Mathf.Exp(-passed * 12f), burn = passed < 0f ? 0f : (burst ? .75f : .35f) * x, pinkness = PinkAt(c, out _);
            var fire = Heat(.45f, pinkness > .5f ? Pinks : Blues);
            for (int sg = -1; sg <= 1; sg += 2)
            {
                var turnOut = Quaternion.Euler(0f, sg * 30f * open, -sg * 55f * open);
                var shift = c + new Vector3(sg * 4.2f * open, 1.0f * open, 4.5f * open);
                Vector3 At(float px, float py, float pz) => shift + turnOut * (new Vector3(sg * px, py, pz) * size);
                Color Tone(Color col, float k)
                {
                    col = new Color(Mathf.Min(1f, col.r * k), Mathf.Min(1f, col.g * k), Mathf.Min(1f, col.b * k));
                    return Color.LerpUnclamped(Color.LerpUnclamped(col, fire, burn), Color.white, flash);
                }
                void Face(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color col)
                {
                    int f = solid.Raw(p0, col, 1f, pinkness); solid.Raw(p1, col, 1f, pinkness); solid.Raw(p2, col, 1f, pinkness); solid.Raw(p3, col, 1f, pinkness);
                    solid.Quad(f, f + 1, f + 2, f + 3);
                }
                // Half a beam from the middle outward, rising toward its end.
                void Beam(float reach, float y, float rise, float high, float deep, Color col, int parts)
                {
                    for (int q = 0; q < parts; q++)
                    {
                        float t0 = q / (float)parts, t1 = (q + 1f) / parts, x0 = reach * t0, x1 = reach * t1;
                        float y0 = y + rise * Mathf.Pow(t0, 2.2f), y1 = y + rise * Mathf.Pow(t1, 2.2f);
                        Face(At(x0, y0 - high, -deep), At(x1, y1 - high, -deep), At(x1, y1 + high, -deep), At(x0, y0 + high, -deep), Tone(col, 1f));
                        Face(At(x0, y0 + high, -deep), At(x1, y1 + high, -deep), At(x1, y1 + high, deep), At(x0, y0 + high, deep), Tone(col, 1.5f));
                        Face(At(x0, y0 - high, -deep), At(x1, y1 - high, -deep), At(x1, y1 - high, deep), At(x0, y0 - high, deep), Tone(col, .35f));
                    }
                    float ye = y + rise;
                    Face(At(reach, ye - high, -deep), At(reach, ye + high, -deep), At(reach, ye + high, deep), At(reach, ye - high, deep), Tone(col, .55f));
                }
                void Post(float x0, float y0, float x1, float y1, float r0, float r1, Color col)
                {
                    for (int q = 0; q < 8; q++)
                    {
                        float a0 = q * Tau / 8f, a1 = (q + 1) * Tau / 8f, mid = (a0 + a1) * .5f;
                        Face(At(x0 + Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0), At(x0 + Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0),
                            At(x1 + Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1), At(x1 + Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1),
                            Tone(col, .62f - .38f * Mathf.Sin(mid) + .12f * sg * Mathf.Cos(mid)));
                    }
                }
                float low = -2.5f * s, wide = w + 1.15f * s;
                Post(w * 1.10f, low, w, 2f * s, .30f * s, .25f * s, paint);
                Post(w * 1.105f, low - .05f * s, w * 1.09f, low + .65f * s, .37f * s, .35f * s, GateInk);
                Beam(w + .55f * s, 1.15f * s, 0f, .17f * s, .17f * s, paint, 1);
                Beam(wide, 2.12f * s, .42f * s, .20f * s, .27f * s, paint, 4);
                Beam(wide * 1.05f, 2.45f * s, .42f * s, .14f * s, .40f * s, GateInk, 4);
                Beam(.32f * s, 1.66f * s, 0f, .36f * s, .24f * s, GateGold, 1);
                for (int j = 0; j < 5; j++)                          // fire at the foot, and one flame on the tip of the roof
                {
                    float an = j * Tau / 5f + i * .04f, lick = 1.1f + .3f * Mathf.Sin(i * .7f + j * 2f + c.z);
                    fx.Spike(At(w * 1.1f + Mathf.Cos(an) * .3f * s, low + .5f * s, Mathf.Sin(an) * .3f * s),
                        At(w * 1.1f + Mathf.Cos(an) * .6f * s, low + (.5f + lick) * s, Mathf.Sin(an) * .5f * s - .25f), .17f * s * size, Vector3.right, Vector3.forward, .1f, 1f, .92f);
                }
                fx.Spike(At(wide * 1.05f, 2.9f * s, 0f), At(wide * 1.05f + .25f * s, (3.9f + .2f * Mathf.Sin(i * .8f + c.z)) * s, -.3f), .20f * s * size, Vector3.right, Vector3.forward, .1f, 1f, .92f);
                if (passed < 0f || !burst) continue;
                for (int j = 0; j < 9; j++)                          // splinters of fire thrown off this half
                {
                    var spark = sparks[(j * 5 + (sg > 0 ? 3 : 0)) % sparks.Length];
                    var way = new Vector3(sg * (.6f + Mathf.Abs(spark.way.x)), spark.way.y, spark.way.z * .5f + .3f).normalized;
                    var from = c + new Vector3(sg * w, spark.way.z * 2.2f * s, 0f) + way * (spark.speed * .9f * open);
                    fx.Spike(from, from + way * (1.3f * (1f - x)), spark.size * (1f - x), Vector3.right, Vector3.up, .05f, .8f, 1f - x * x, 3);
                }
            }
            if (burst && passed > 0f && passed < .22f) Star(c - Vector3.up * GateLift, passed / .22f, w * .85f, 12, null, null);
        }

        // Each gate rings one step higher than the last, so a row plays a little rising tune.
        static readonly int[] Tune = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };
        static float Step(int n) => Mathf.Pow(2f, Tune[Mathf.Clamp(n, 0, Tune.Length - 1)] / 12f);
        void Chime(int step, bool last)
        {
            AudioService.Fox(last ? "GateLast" : "Gate", last ? .80f : .50f);
            AudioService.Fox("GateNote", .55f, .667f * Step(step < 8 ? step : 3 + (step - 8) % 8));
        }

        bool latched, cue, dropped;
        /// Sounds that follow a state rather than a single event.
        void Listen(SlowMoJumpingState jump)
        {
            if (pole >= 0 && !latched && clock - castAt >= 7f / F) { latched = true; AudioService.Fox("Latch", .45f); }
            if (jump.TapCue && !cue) AudioService.Fox("Ready", .40f);
            cue = jump.TapCue;
            if (jump.FinalDrop && !dropped && backAt < 0f) AudioService.Fox("Dash", .40f);   // opens the last glide
            dropped = jump.FinalDrop;
        }

        void LandingRing()
        {
            float x = (clock - landAt) / .55f;
            if (landAt < 0f || x >= 1f) return;
            const int k = 40; float r1 = .5f + 1.9f * (1f - Mathf.Pow(1f - x, 3f)), r0 = r1 - .42f * (1f - x); int first = fx.Count;
            var o = player.transform.position + Vector3.up * .07f;
            for (int q = 0; q <= k; q++)
            {
                float an = q * Tau / k; var d = new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an));
                fx.Hot(o + d * r0, .7f, .9f * (1f - x)); fx.Hot(o + d * (r1 * (q % 2 == 0 ? 1.05f : .95f)), .15f, .9f * (1f - x));
                if (q > 0) { int e = first + (q - 1) * 2; fx.Quad(e, e + 1, e + 3, e + 2); }
            }
        }
    }
}
