using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Systems.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Player
{
    /// Draws the grapple: the wrist launcher while Grapple is active, a tensioned rope from the right hand to the
    /// hook, and the hook head. Plays the grapple sounds.
    /// Comic feedback (lock mark, gates, impact star, launch, landing) lives in GrappleComicFX.
    /// Everything is drawn with RenderMesh:
    /// no extra GameObjects, no per-frame allocation, and nothing runs while Grapple is idle.
    [DisallowMultipleComponent]
    internal sealed class GrappleRig : MonoBehaviour
    {
        private const int Points = 24, Sides = 8, Ring = Sides + 1;
        private static readonly Vector2[] Section = MakeSection();
        private static Vector2[] MakeSection()
        {
            var section = new Vector2[Ring];
            for (int s = 0; s < Sides; s++)
            {
                float angle = s * 2f * Mathf.PI / Sides;
                section[s] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            section[Sides] = section[0];
            return section;
        }

        private const float RopeRadius = .088f, RetractSeconds = .19f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int StripeId = Shader.PropertyToID("_Stripe");
        private static readonly int NightId = Shader.PropertyToID("_CableNight");
        private static readonly int FlowId = Shader.PropertyToID("_Flow");
        private static readonly int PerfectId = Shader.PropertyToID("_Perfect");
        private static readonly int VertexTintId = Shader.PropertyToID("_VertexTint");
        private static readonly int InkId = Shader.PropertyToID("_Ink");
        private static readonly int CullId = Shader.PropertyToID("_Cull");
        private static readonly int InkWidthId = Shader.PropertyToID("_InkWidth");
        private static readonly int InkPushId = Shader.PropertyToID("_InkPush");
        private static readonly int ClockId = Shader.PropertyToID("_Clock");
        private static readonly int ScrollId = Shader.PropertyToID("_Scroll");
        private static readonly int TileId = Shader.PropertyToID("_Tile");
        private static readonly int ErodeId = Shader.PropertyToID("_Erode");
        private static readonly int GoldMixId = Shader.PropertyToID("_GoldMix");
        private static readonly int WrapUId = Shader.PropertyToID("_WrapU");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        private PlayerController player;
        private Camera view;
        private Mesh rope, launcherMesh, beacon, helixMesh, anchorShockMesh;
        private Material cueMat, holdMat, cableInkMat, cableFxMat;
        private MaterialPropertyBlock cableProps;
        private readonly Vector3[] helixVerts = new Vector3[2 * Points * 2];
        private bool ropePerfect;
        private static readonly int PulseId = Shader.PropertyToID("_Pulse");
        private static readonly int LengthId = Shader.PropertyToID("_CableLength");
        private float waveAge, flow;
        private bool wasLatched;
        private Material ropeMat, hookMat, launcherMat, artMat;
        internal Vector3 RopeOrigin { get; private set; }
        private readonly List<Object> owned = new List<Object>(8);
        private readonly Vector3[] pos = new Vector3[Points];
        private readonly Vector3[] verts = new Vector3[Points * Ring], norms = new Vector3[Points * Ring];
        private bool simLive;
        private float retract = 1f;
        private Vector3 retractFrom;
        private AudioClip fireSound, latchSound, landSound;
        // Comic feedback (lock mark, gates, stars, launch, landing). Null when its art or shaders are missing,
        // in which case the older beacon, hoops and flipbooks below are used.
        private GrappleComicFX comic;
        private static readonly int GoldPulseId = Shader.PropertyToID("_GoldPulse");
        private bool wasPerfectWindow;
        private float goldPulseAge = 9f;
        private RopeInk ink;
        private bool[] skySeen, arcSeen, skyMissed, arcMissed;

        internal static GrappleRig Ensure(PlayerController controller)
        {
            if (controller == null) return null;
            var rig = controller.GetComponent<GrappleRig>();
            return rig != null ? rig : controller.gameObject.AddComponent<GrappleRig>();
        }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            var shader = Resources.Load<Shader>("VFX/GrappleRope");
            if (shader != null && shader.isSupported)
            {
                ropeMat = Own(new Material(shader) { name = "Grapple rope" });
                ropeMat.SetColor(ColorId, new Color(.47f, 1f, .07f));
                ropeMat.SetFloat(StripeId, 1f);
                hookMat = launcherMat = Own(new Material(shader) { name = "Grapple metal" });
                hookMat.SetColor(ColorId, new Color(.22f, .25f, .27f));
                hookMat.SetFloat(StripeId, 0f);
                // The art is vertex coloured; this toon material reads COLOR, which URP Lit ignores.
                artMat = Own(new Material(shader) { name = "Grapple art" });
                artMat.SetColor(ColorId, Color.white);
                artMat.SetFloat(StripeId, 0f);
                artMat.SetFloat(VertexTintId, 1f);
                cueMat = Own(new Material(shader) { name = "Socket cyan" });
                cueMat.SetColor(ColorId, new Color(.03f,.9f,1f));
                holdMat = Own(new Material(shader) { name = "Socket locked" });
                cueMat.SetFloat(VertexTintId, 1f);
                holdMat.SetFloat(VertexTintId, 1f);
                ink = new RopeInk(shader);
            }
            rope = Own(BuildRope());
            beacon = Own(BuildBeacon());
            PrepareCableFX();
            if (ropeMat != null) PreparePrizes();
            comic = new GrappleComicFX();
            if (!comic.Ready) { comic.Dispose(); comic = null; }
            LoadArt();
            var skyline = Resources.Load<Shader>("Grapple/Skyline/Skyline");
            if (skyline && skyline.isSupported)
            {
                partProps = new MaterialPropertyBlock();
                skylineMat = Own(new Material(skyline));
                for (int i = 0; i < mechanisms.Length; i++)
                    mechanisms[i] = Own(SkylineModel.Get((SkySite)i).CreateMovingMesh());
            }
            fireSound = Resources.Load<AudioClip>("Audio/Street28/Flyby");
            latchSound = Resources.Load<AudioClip>("Audio/Street28/Ping");
            landSound = Resources.Load<AudioClip>("Audio/Street28/Land");
            SlowMoJumpingState.GrappleMoment += OnMoment;
        }

        private void OnDestroy()
        {
            SlowMoJumpingState.GrappleMoment -= OnMoment;
            foreach (var o in owned) if (o != null) Destroy(o);
            owned.Clear();
            ink?.Dispose();
            comic?.Dispose();
            comic = null;
        }

        private T Own<T>(T o) where T : Object
        {
            owned.Add(o);
            return o;
        }

        private readonly Mesh[] jaws = new Mesh[11];
        private Mesh flashQuad;
        private Material lockFx, perfectFx;
        private float lockAge = 1f, perfectAge = 1f;
        private Vector3 lockPoint, perfectPoint;
        private static readonly int FrameId = Shader.PropertyToID("_Frame");

        private void LoadArt()
        {
            if (artMat == null) return;
            ropeMat.SetTexture("_Helix", Resources.Load<Texture2D>("Grapple/V2/Helix"));
            launcherMesh = Own(new GreenHookGeometry("Launcher").Create());
            launcherMat = hookMat = artMat;
            var talons = new GreenHookGeometry("Talons");
            for (int i = 0; i < jaws.Length; i++) jaws[i] = Own(talons.Create(i));

            if (comic != null) return; // the comic lock mark and impact star replace the V2 flash sheets
            var shader = Resources.Load<Shader>("Grapple/V2/HookFlash");
            if (!shader || !shader.isSupported) return;
            flashQuad = Own(new Mesh {name = "Hook flash"});
            flashQuad.vertices = new[] {new Vector3(-.5f,-.5f,0f), new Vector3(.5f,-.5f,0f),
                new Vector3(.5f,.5f,0f), new Vector3(-.5f,.5f,0f)};
            flashQuad.uv = new[] {Vector2.zero, Vector2.right, Vector2.one, Vector2.up};
            flashQuad.triangles = new[] {0,1,2,0,2,3};
            lockFx = Own(new Material(shader));
            perfectFx = Own(new Material(shader));
            lockFx.SetTexture("_MainTex", Resources.Load<Texture2D>("Grapple/V2/Lock"));
            perfectFx.SetTexture("_MainTex", Resources.Load<Texture2D>("Grapple/V2/Perfect"));
        }

        private void DrawFlash(Material fx, Vector3 point, ref float age, float size, float dt)
        {
            if (!fx || !view || age >= .6f) return;
            fx.SetFloat(FrameId, Mathf.Floor(age * 25f));
            Vector3 center = point - view.transform.forward * .65f;
            Graphics.RenderMesh(Params(fx, new Bounds(center, Vector3.one * size)), flashQuad, 0,
                Matrix4x4.TRS(center, view.transform.rotation, Vector3.one * size));
            age += dt;
        }

        private void OnMoment(Vector3 point, SlowMoJumpingState.GrapplePhase phase)
        {
            if (comic != null)
            {
                if (phase == SlowMoJumpingState.GrapplePhase.Latch || phase == SlowMoJumpingState.GrapplePhase.SuperLaunch)
                    comic.Perfect(phase == SlowMoJumpingState.GrapplePhase.SuperLaunch && (player.VisualAnimator == null || player.VisualAnimator.Foxfire == null));
                else if (phase == SlowMoJumpingState.GrapplePhase.Land || phase == SlowMoJumpingState.GrapplePhase.ComboLand)
                    comic.Land(point, phase == SlowMoJumpingState.GrapplePhase.ComboLand);
            }
            else if (phase == SlowMoJumpingState.GrapplePhase.Latch ||
                phase == SlowMoJumpingState.GrapplePhase.SuperLaunch)
            {
                perfectPoint = point + Vector3.up * .85f;
                perfectAge = .12f; // impact frame 3 on release
            }
            if (!ServiceLocator.TryGet<IAudioService>(out var audio) || !audio.IsSFXEnabled) return;
            // Kitsune Striker's rope has its own sounds (KitsuneFoxfire); only the landing thump is shared.
            if (player.VisualAnimator != null && player.VisualAnimator.Foxfire != null &&
                phase != SlowMoJumpingState.GrapplePhase.Land && phase != SlowMoJumpingState.GrapplePhase.ComboLand) return;
            var clip = phase == SlowMoJumpingState.GrapplePhase.Fire ? fireSound :
                (phase == SlowMoJumpingState.GrapplePhase.Latch || phase == SlowMoJumpingState.GrapplePhase.SuperLaunch) ? latchSound : landSound;
            if (clip != null) audio.PlaySFX(clip, phase == SlowMoJumpingState.GrapplePhase.Fire ? .45f : .65f);
        }

        private RenderParams Params(Material material, Bounds bounds)
        {
            return new RenderParams(material)
            {
                camera = view,
                layer = gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                worldBounds = bounds
            };
        }

        private void Draw(Mesh mesh, Material material, Matrix4x4 matrix)
        {
            if (mesh == null || material == null) return;
            var center = matrix.GetColumn(3);
            Graphics.RenderMesh(Params(material, new Bounds(center, Vector3.one * 3f)), mesh, 0, matrix);
        }

#if UNITY_EDITOR
        private const string GateMenu = "Hijack Highway/Debug/Green Hook Gates";
        private static bool gateDebug, gateHit, gateTriggered;
        private static Vector3 lastGate, crossing;
        private static string gateResult, previewStatus;
        private static float previewUntil;

        [UnityEditor.MenuItem(GateMenu)]
        private static void ToggleGateDebug()
        {
            gateDebug = !gateDebug;
            gateResult = null;
            previewUntil = 0f;
        }

        [UnityEditor.MenuItem(GateMenu, true)]
        private static bool CheckGateDebug()
        {
            UnityEditor.Menu.SetChecked(GateMenu, gateDebug);
            return true;
        }

        internal static void RecordGateCrossing(Vector3 point, Vector3 delta, bool gold, bool missed)
        {
            if (!gateDebug) return;
            lastGate = point;
            crossing = point + delta;
            gateHit = !missed;
            gateTriggered = false;
            string result = missed ? "GATE MISS" : gold ? "GATE HIT +6" : "GATE HIT +3";
            gateResult = $"{result}  |  {(gold ? "GOLD" : "GREEN")}  |  {delta.magnitude:F3} m";
            Debug.Log($"[Green Hook] {gateResult}  dx {delta.x:F3}  dy {delta.y:F3}  z {point.z:F2}");
        }

        private static void DrawGateArea(Vector3 center)
        {
            var scale = new Vector3(SlowMoJumpingState.GateRadius * ringScale, SlowMoJumpingState.GateHeightRadius * ringScale, 1f);
            using (new UnityEditor.Handles.DrawingScope(Matrix4x4.TRS(center, Quaternion.identity, scale)))
                UnityEditor.Handles.DrawWireDisc(Vector3.zero, Vector3.forward, 1f);
        }

        private void OnDrawGizmos()
        {
            if (!gateDebug || !Application.isPlaying || player == null) return;
            Color old = UnityEditor.Handles.color;
            if (player.CurrentState is SlowMoJumpingState jump && jump.IsSwinging && !jump.FinalDrop)
            {
                foreach (var item in jump.skyRoute)
                {
                    if (item.taken || item.position.z < player.transform.position.z) continue;
                    if (item.kind != SlowMoJumpingState.SkyPrize.Ring && item.kind != SlowMoJumpingState.SkyPrize.Gold) continue;
                    UnityEditor.Handles.color = Color.cyan;
                    DrawGateArea(item.position);
                }
            }
            if (gateResult != null)
            {
                UnityEditor.Handles.color = gateHit ? Color.green : Color.red;
                DrawGateArea(lastGate);
                UnityEditor.Handles.DrawLine(lastGate, crossing);
                UnityEditor.Handles.DrawWireDisc(crossing, Vector3.forward, .12f);
            }
            UnityEditor.Handles.color = old;
        }

        private void OnGUI()
        {
            if (!gateDebug || Event.current.type != EventType.Repaint) return;
            float width = Mathf.Min(420f, Screen.width - 12f);
            float x = (Screen.width - width) * .5f, y = Screen.height * .17f;
            var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp((int)(width / 25f), 10, 16), fontStyle = FontStyle.Bold };
            Color old = GUI.color;
            GUI.color = new Color(.02f, .03f, .08f, .92f);
            GUI.DrawTexture(new Rect(x, y, width, 78), Texture2D.whiteTexture);
            GUI.color = Color.white;
            void Line(int row, string message, Color tint)
            {
                style.normal.textColor = tint;
                GUI.Label(new Rect(x, y + 2 + 24 * row, width, 24), message, style);
            }
            Line(0, "GREEN HOOK   /   F8 OFF   /   F9 TEST", Color.white);
            Line(1, gateResult ?? "WAITING FOR GATE", gateResult == null ? Color.white : gateHit ? Color.green : Color.red);
            Line(2, Time.unscaledTime < previewUntil ? previewStatus :
                gateResult == null || !gateHit ? "2.4 m" :
                gateTriggered ? "VFX TRIGGERED" : "VFX NOT TRIGGERED", Color.yellow);
            GUI.color = old;
        }
#endif

        private void LateUpdate()
        {
            if (player == null || ropeMat == null) return;
#if UNITY_EDITOR
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys != null && keys.f8Key.wasPressedThisFrame) ToggleGateDebug();
            bool previewGate = gateDebug && keys != null && keys.f9Key.wasPressedThisFrame;
            if (previewGate)
            {
                previewUntil = Time.unscaledTime + 1.2f;
                previewStatus = "TEST / SWING FIRST";
            }
#endif
            var traffic = player.Traffic;
            var jump = player.CurrentState as SlowMoJumpingState;
            bool swinging = jump != null && jump.IsSwinging;
            bool active = traffic != null && traffic.GrappleActive;
            // Kitsune Striker throws fire from his hands: KitsuneFoxfire draws the rope, without launcher and hook.
            bool flames = player.VisualAnimator != null && player.VisualAnimator.Foxfire != null;
            if (!swinging && !active && !simLive && (!lockFx || (lockAge >= .6f && perfectAge >= .6f))
                && (comic == null || !comic.Busy)) return;
            if (view == null) view = Camera.main;
            float dt = Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
            bool comicOn = comic != null && view != null;
            if (comicOn) comic.Begin(view, gameObject.layer, transform.position, dt);

            Vector3 hand = player.JumpingState.HandPosition;
            RopeOrigin = hand;
            if (!flames && (active || swinging || simLive)) DrawLauncher(hand);
            hand = RopeOrigin;

#if UNITY_EDITOR
            if (previewGate && swinging)
            {
                previewStatus = "TEST / VFX UNAVAILABLE";
                if (comicOn)
                {
                    bool gold = keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed;
                    var savedRandom = Random.state;
                    try { comic.TearGate(transform.position + Vector3.up * .85f, gold, 1f); }
                    finally { Random.state = savedRandom; }
                    previewStatus = gold ? "TEST / GOLD VFX" : "TEST / GREEN VFX";
                }
            }
#endif
            if (swinging && !jump.FinalDrop) DrawPrizes(jump);
            if (swinging)
            {
                DrawMechanisms(jump);
                if (comicOn) comic.Anchor(jump, dt);
                else DrawBeacon(jump);
            }
            else if (comicOn) comic.AnchorOff();
            if (comicOn) comic.Transient(dt, !flames && jump != null && jump.SuperLaunching);
            DrawFlash(perfectFx, perfectPoint, ref perfectAge, 4.8f, dt);
            if (!flames && swinging && jump.SkyCast && !jump.HookLatched)
            {
                lockPoint = jump.Pole(jump.AttachedPole);
                lockAge = .12f * jump.HookTravel;
            }
            else if (!flames && swinging && jump.HookLatched && !wasLatched)
            {
                lockPoint = jump.Pole(jump.AttachedPole);
                lockAge = .12f;
            }
            else if (!wasLatched && lockAge < .12f) lockAge = 1f;
            DrawFlash(lockFx, lockPoint, ref lockAge, 4.2f, dt);
            flow = Mathf.Repeat(flow + dt * 1.7f, 1f);
            if (!flames && swinging && jump.HookVisible)
            {
                // Sample both endpoints after the animated wrist has moved.
                Vector3 anchor = jump.Pole(jump.AttachedPole);
                // Talons pivot at the cable end, 35 cm behind the contact point.
                Vector3 hook = Vector3.Lerp(hand, anchor - (anchor - hand).normalized * .35f, jump.HookTravel);
                if (!jump.HookLatched || !wasLatched || !simLive) waveAge = 0f;
                else waveAge += dt;
                simLive = true;
                wasLatched = jump.HookLatched;
                bool perfectNow = jump.InPerfectWindow;
                ropePerfect = perfectNow;
                Simulate(hand, hook, jump.HookLatched, false, perfectNow);
                retract = 0f;
                retractFrom = hook;
                // The rope flashes gold while a release would be Perfect; a gold pulse runs anchor to wrist as it opens.
                ropeMat.SetColor(ColorId, CableColor(jump));
                ropeMat.SetFloat(PerfectId, perfectNow ? 1f : 0f);
                if (perfectNow && !wasPerfectWindow) goldPulseAge = 0f;
                wasPerfectWindow = perfectNow;
                goldPulseAge += dt;
                ropeMat.SetFloat(GoldPulseId, goldPulseAge < .22f ? 1.05f - goldPulseAge / .22f * 1.15f : -1f);
                DrawRope();
                DrawCableFX(anchor, jump.HookLatched, perfectNow);
                if (comicOn) comic.Rope(pos, Points, jump.HookLatched, jump.HookTravel, waveAge, perfectNow);
            }
            else if (simLive)
            {
                // Reel the hook back into the launcher.
                if (retract <= 0f && comicOn) comic.Release(pos, Points);
                wasLatched = wasPerfectWindow = ropePerfect = false;
                ropeMat.SetFloat(PerfectId, 0f);
                ropeMat.SetFloat(GoldPulseId, -1f);
                retract += dt / RetractSeconds;
                if (retract >= 1f) { simLive = false; return; }
                Simulate(hand, Vector3.Lerp(retractFrom, hand, Mathf.SmoothStep(0f, 1f, retract)), false, true, false);
                DrawRope();
            }
        }

        private static readonly Color RopeLime = new Color(.47f, 1f, .07f), RopeGold = new Color(1f, .78f, .1f);
        // The static housing is part of DistrictMesh. Highlight only one usable socket.
        private Mesh skyCoin, skyHoop, skyBag;
        private Material coinPaint, mintPaint, goldPaint, bagPaint;
        private Matrix4x4 bagFit;

        private void PreparePrizes()
        {
            skyCoin = Own(HighwayPropSpawner.BuildLowPolyCoinMesh(.58f, .14f));
            skyHoop = Own(BuildHoop());
            coinPaint = Own(HighwayPropSpawner.CreateCoinMaterial());
            mintPaint = Own(new Material(hookMat) {name = "Sky gate"});
            mintPaint.SetColor(ColorId, new Color(.06f,1f,.68f));
            mintPaint.SetFloat(VertexTintId, 1f);
            goldPaint = Own(new Material(mintPaint) {name = "Gold gate"});
            goldPaint.SetColor(ColorId, new Color(1f,.67f,.04f));
            var bag = Resources.Load<GameObject>("Heist/MoneyBag");
            bagPaint = Resources.Load<Material>("Heist/MoneyBagSurface");
            var filter = bag != null ? bag.GetComponentInChildren<MeshFilter>(true) : null;
            if (filter == null || !filter.sharedMesh || !bagPaint) return;
            skyBag = filter.sharedMesh;
            Bounds bounds = skyBag.bounds;
            Vector3 size = bounds.size;
            float scale = 2.2f / Mathf.Max(.001f, Mathf.Max(size.x, Mathf.Max(size.y, size.z)));
            bagFit = Matrix4x4.TRS(Vector3.zero, filter.transform.rotation, Vector3.one * scale)
                * Matrix4x4.Translate(-bounds.center);
        }

        private static Mesh BuildHoop()
        {
            // Bevel the inner and outer rims and break the bright band with four dark ticks.
            const int sides = 32;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var colors = new List<Color>();
            float[] radii = {2.4f, 2.48f, 2.73f, 2.83f, 2.73f, 2.48f};
            float[] depth = {0f,-.15f,-.15f,0f,.15f,.15f};
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i+1) * Mathf.PI * 2f / sides;
                Vector3 u = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 w = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f);
                for (int j = 0; j < radii.Length; j++)
                {
                    int k = (j+1) % radii.Length, n = vertices.Count;
                    vertices.Add(u*radii[j] + Vector3.forward*depth[j]);
                    vertices.Add(w*radii[j] + Vector3.forward*depth[j]);
                    vertices.Add(w*radii[k] + Vector3.forward*depth[k]);
                    vertices.Add(u*radii[k] + Vector3.forward*depth[k]);
                    Color c = i % 8 == 0 || j == 2 ? new Color(.12f,.15f,.22f) : Color.white;
                    for (int q = 0; q < 4; q++) colors.Add(c);
                    triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
                    triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
                }
            }
            Mesh mesh = new Mesh {name = "Sky hoop"};
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Color CableColor(SlowMoJumpingState jump) =>
            jump.InPerfectWindow ? RopeGold : jump.NineTails ? (jump.PinkForm ? new Color(1f,.6f,.76f) : new Color(.25f,.72f,1f)) : jump.SwingCombo >= 2 ? new Color(.05f,1f,.79f) : RopeLime;

        private static float ringScale = 1f;                        // larger for looks that ask for it
        private int cueRing = -1;
        private float cueProgress, cueSince;
        private bool cueNow;
        private void DrawPrizes(SlowMoJumpingState jump)
        {
            ringScale = jump.GateScale;
            cueRing = jump.CueRing;
            cueProgress = jump.CueProgress;
            cueNow = cueRing >= 0 && jump.InPerfectWindow;
            DrawRoute(jump.skyRoute, ref skySeen, ref skyMissed);
            cueRing = -1;
            if (jump.HasBonusArc) DrawRoute(jump.bonusArc, ref arcSeen, ref arcMissed);
        }

        private void DrawRoute(SlowMoJumpingState.SkyPickup[] route, ref bool[] seen, ref bool[] missed)
        {
            float z = player.transform.position.z;
            float clock = Time.time;
            bool ringAhead = false;
            if (seen == null || seen.Length != route.Length) seen = new bool[route.Length];
            if (missed == null || missed.Length != route.Length) missed = new bool[route.Length];
            for (int index = 0; index < route.Length; index++)
            {
                var item = route[index];
                Vector3 p = item.position;
                if (p.z - z > 64f) break;
                if (item.taken)
                {
                    // Gameplay already paid the prize; just tear the gate the frame it goes.
                    if (!seen[index] && comic != null && view != null && item.kind != SlowMoJumpingState.SkyPrize.Coin
                        && Mathf.Abs(p.z - z) < 14f)
                    {
                        comic.TearGate(p, item.kind != SlowMoJumpingState.SkyPrize.Ring,
                            item.kind == SlowMoJumpingState.SkyPrize.Bag ? .68f : ringScale);
#if UNITY_EDITOR
                        if (gateDebug && gateResult != null && gateHit && lastGate == p)
                        {
                            gateTriggered = true;
                            Debug.Log($"[Green Hook] VFX TRIGGERED  z {p.z:F2}");
                        }
#endif
                    }
                    seen[index] = true;
                    missed[index] = false;
                    continue;
                }
                seen[index] = false;
                bool bag = item.kind == SlowMoJumpingState.SkyPrize.Bag;
                bool gold = bag || item.kind == SlowMoJumpingState.SkyPrize.Gold;
                // Trigger smooth dim-and-fade once an untaken ring passes behind the player
                // instead of abruptly disappearing at z - 4f right in the middle of the camera view!
                if (item.kind != SlowMoJumpingState.SkyPrize.Coin && p.z < z - .65f)
                {
                    if (!missed[index] && comic != null && view != null && p.z > z - 14f)
                        comic.MissGate(p, gold, bag ? .68f : ringScale);
                    missed[index] = true;
                    continue;
                }
                missed[index] = false;
                if (p.z < z - 22f) continue;
                float fade = Mathf.SmoothStep(0f, 1f, (64f - (p.z-z)) / 10f);
                if (item.kind != SlowMoJumpingState.SkyPrize.Coin)
                {
                    // Only the ring he is flying to stands out; the ones after it wait, faint.
                    if (ringAhead) fade *= .38f;
                    ringAhead = true;
                }
                if (item.kind == SlowMoJumpingState.SkyPrize.Coin)
                {
                    Draw(skyCoin, coinPaint, Matrix4x4.TRS(p, Quaternion.Euler(0,clock*160f+p.z*4f,0), Vector3.one*fade));
                    continue;
                }
                float size = bag ? .68f : ringScale, turn = 0f;
                if (index == cueRing && comic != null && view != null)
                {
                    // 4-Beat Crown Ignition: 0..0.70 while swinging up (12h strike + twin 3D-bulge gold waves),
                    // 0.70..1.00 over 0.28s once Perfect opens (6h clash star + elastic bounce + gold halo).
                    cueSince = cueNow ? cueSince + Time.unscaledDeltaTime : 0f;
                    if (cueNow)
                    {
                        gold = true;
                        turn = .70f + Mathf.Clamp01(cueSince / .28f) * .30f;
                    }
                    else turn = Mathf.Clamp01(cueProgress) * .70f;
                }
                Vector3 off = player.transform.position + Vector3.up * .9f - p;
                // It only closes around a rider who is lined up with it.
                float lined = bag ? 0f : 1f - Mathf.Clamp01((new Vector2(off.x, off.y).magnitude - 1.7f) / 1.3f);
                if (comic != null && view != null) comic.Gate(p, gold, fade, size, turn, PaperRingVFX.Closing(-off.z) * lined);
                else
                {
                    var spin = Quaternion.AngleAxis(clock * (gold ? 58f : -30f), Vector3.forward);
                    var paint = gold ? goldPaint : mintPaint;
                    Graphics.RenderMesh(Params(paint, new Bounds(p, Vector3.one*6f)), skyHoop, 0,
                        Matrix4x4.TRS(p, spin, Vector3.one * fade * (bag ? .68f : ringScale)));
                }
                if (bag)
                {
                    Matrix4x4 model = Matrix4x4.TRS(p, Quaternion.Euler(0,clock*90f,0), Vector3.one*fade);
                    if (skyBag) Draw(skyBag, bagPaint, model * bagFit);
                    else Draw(skyCoin, coinPaint, model * Matrix4x4.Scale(Vector3.one*1.8f));
                }
            }
        }

        private readonly Mesh[] mechanisms = new Mesh[6];
        private readonly Matrix4x4[] partMatrices = new Matrix4x4[8];
        private MaterialPropertyBlock partProps;
        private static readonly int PartsId = Shader.PropertyToID("_Part");
        private static readonly int SignalId = Shader.PropertyToID("_Signal");
        private Material skylineMat;

        private void DrawMechanisms(SlowMoJumpingState jump)
        {
            if (!skylineMat) return;
            float z = player.transform.position.z;
            int next = jump.NextPole;
            for (int i = 0; i < jump.anchors.Length; i++)
            {
                SkyAnchor a = jump.anchors[i];
                float dz = a.world.m23 - z;
                if (a.visibility <= .001f || dz > 78f || (dz < -28f && i != jump.AttachedPole)) continue;
                var model = SkylineModel.Get(a.site);
                bool drone = a.site == SkySite.Courier;
                for (int j = 0; j < model.poses.Length; j++)
                {
                    bool rotor = drone && j >= 1 && j <= 4;
                    partMatrices[j] = rotor ? partMatrices[0] * model.Sample(j, a.spin) : model.Sample(j, a.frame);
                }
                // Fold into the housing on approach. The root of the hoist stays on its pulley.
                if (a.visibility < 1f)
                {
                    var pivot = drone ? Vector3.zero : partMatrices[0].MultiplyPoint3x4(Vector3.zero);
                    var grow = Matrix4x4.TRS(pivot * (1f-a.visibility), Quaternion.identity,
                        Vector3.one * a.visibility);
                    for (int j = 0; j < model.poses.Length; j++) partMatrices[j] = grow * partMatrices[j];
                }
                // A courier behind the rider is right in front of the lens: shrink it onto its own hook, out of the way.
                bool held = i == jump.AttachedPole;
                if (drone && (dz < -1f || held))
                {
                    float left = Mathf.Max(held ? .3f : 0f, 1f - Mathf.SmoothStep(0f, 1f, (-1f - dz) / 5f));
                    if (held) left = Mathf.Min(left, Mathf.Lerp(1f, .5f, jump.CueProgress));       // and off the ring that is about to turn gold
                    if (left <= .001f) continue;
                    var hook = a.world.inverse.MultiplyPoint3x4(jump.Pole(i));
                    var fold = Matrix4x4.TRS(hook * (1f - left), Quaternion.identity, Vector3.one * left);
                    for (int j = 0; j < model.poses.Length; j++) partMatrices[j] = fold * partMatrices[j];
                }
                // Only the anchor to take is lit lime; the rest stay a quiet ink blue.
                Color signal = jump.AttachedPole == i ? CableColor(jump) :
                    i == next ? (comic != null ? GrappleComicFX.Lime : new Color(.12f,1f,1f))
                    : (comic != null ? new Color(.16f,.3f,.42f) : new Color(.09f,.46f,.64f));
                partProps.SetMatrixArray(PartsId, partMatrices);
                if (i != jump.AttachedPole)
                    signal = Color.Lerp(signal, new Color(.64f, 1f, .36f), a.Pulse);
                partProps.SetColor(SignalId,signal);
                var rp = Params(skylineMat, new Bounds(jump.Pole(i),Vector3.one * 14f));
                rp.matProps = partProps;
                Graphics.RenderMesh(rp,mechanisms[(int)a.site],0,a.world);
            }
        }

        private void DrawBeacon(SlowMoJumpingState jump)
        {
            int held = jump.AttachedPole;
            int index = held >= 0 ? held : jump.NextPole;
            if (index < 0) return;
            bool locked = jump.HookLatched;
            Vector3 socket = jump.Pole(index);
            Quaternion facing = view != null ? view.transform.rotation : Quaternion.identity;
            float depth = view != null ? Vector3.Dot(socket - view.transform.position, view.transform.forward) : 25f;
            if (depth <= 0f) return;
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 7f);
            float size = locked ? (jump.InPerfectWindow ? 1.16f : .84f) : 1.08f + .14f * pulse;
            float radius = Mathf.Clamp(depth * .041f, .82f, 2.4f) * size;
            if (locked) holdMat.SetColor(ColorId, CableColor(jump));
            // Face the lens just ahead of the moving socket.
            Vector3 center = socket - facing * Vector3.forward * .52f;
            Material mat = locked ? holdMat : cueMat;
            if (mat == null) return;
            Graphics.RenderMesh(Params(mat, new Bounds(center, Vector3.one * (4f * radius))), beacon, 0,
                Matrix4x4.TRS(center, facing, Vector3.one * radius));
        }

        private static Mesh BuildBeacon()
        {
            // One vertex-tinted mesh for both outlines, the four brackets and the locator arrow.
            var v = new List<Vector3>();
            var t = new List<int>();
            var colors = new List<Color>();
            Color ink = new Color(.025f, .035f, .07f);
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint)
            {
                int n = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                for (int j = 0; j < 4; j++) colors.Add(tint);
                t.Add(n); t.Add(n+1); t.Add(n+2);
                t.Add(n); t.Add(n+2); t.Add(n+3);
            }
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI / 16f, b = (i+1) * Mathf.PI / 16f;
                Vector3 u = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                Vector3 w = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0);
                Quad(u*.56f, w*.56f, w*.68f, u*.68f, ink);
                Quad(u*.68f, w*.68f, w*.92f, u*.92f, i % 8 == 0 ? ink : Color.white);
                Quad(u*.92f, w*.92f, w, u, ink);
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 edge = Vector3.right * sign;
                Quad(Vector3.up * 1.03f, edge*.54f + Vector3.up*1.4f,
                    edge*.54f + Vector3.up*1.71f, Vector3.up*1.4f, ink);
                Vector3 front = Vector3.back * .015f;
                Quad(front + Vector3.up*1.13f, front + edge*.46f + Vector3.up*1.44f,
                    front + edge*.46f + Vector3.up*1.59f, front + Vector3.up*1.29f, Color.white);
            }
            var mesh = new Mesh {name="Grapple socket indicator"};
            mesh.SetVertices(v); mesh.SetColors(colors); mesh.SetTriangles(t,0); mesh.RecalculateNormals();
            return mesh;
        }

        private void DrawLauncher(Vector3 hand)
        {
            // Strap the launcher along the forearm, just behind the hand (Astra: 0.048 m toward the wrist).
            var forearm = player.VisualAnimator != null ? player.VisualAnimator.RightForearm : null;
            Vector3 arm = forearm != null ? hand - forearm.position : transform.forward;
            if (arm.sqrMagnitude < 1e-4f) arm = transform.forward;
            arm.Normalize();
            Vector3 at = hand - arm * .048f;
            var up = Vector3.ProjectOnPlane(transform.up + transform.right * .55f, arm);
            if (up.sqrMagnitude < .001f) up = transform.forward;
            Quaternion rotation = Quaternion.LookRotation(arm, up);
            Draw(launcherMesh, launcherMat, Matrix4x4.TRS(at, rotation, Vector3.one));
            // The rope leaves the muzzle: 0.143 m forward and 0.09 m up from the launcher pivot.
            RopeOrigin = at + rotation * new Vector3(0f, .09f, .143f);
        }

        private void PrepareCableFX()
        {
            cableProps = new MaterialPropertyBlock();
            var flowTex = Resources.Load<Texture2D>("Grapple/AeroRing/AeroVFX_FlowErode");
            var inkShader = Resources.Load<Shader>("Grapple/AeroRing/AeroRingCel");
            if (inkShader != null && inkShader.isSupported)
            {
                cableInkMat = Own(new Material(inkShader) { name = "Grapple cable ink" });
                if (flowTex != null) cableInkMat.SetTexture("_FlowTex", flowTex);
                cableInkMat.SetFloat(InkId, 1f);
                cableInkMat.SetFloat(CullId, (float)CullMode.Front);
                cableInkMat.SetFloat(InkWidthId, .042f);
                cableInkMat.SetFloat(InkPushId, .03f);
                cableInkMat.SetFloat(AlphaId, 1f);
            }
            var ribShader = Resources.Load<Shader>("Grapple/AeroRing/AeroRingRibbon");
            if (ribShader != null && ribShader.isSupported && flowTex != null)
            {
                cableFxMat = Own(new Material(ribShader) { name = "Grapple cable ribbon" });
                cableFxMat.SetTexture("_FlowTex", flowTex);
                helixMesh = Own(BuildHelixMesh());
                anchorShockMesh = Own(BuildAnchorShockMesh());
            }
        }

        private void Simulate(Vector3 from, Vector3 to, bool taut, bool returning, bool perfect)
        {
            float length = Vector3.Distance(from, to);
            Vector3 side = Vector3.Cross(to - from, Vector3.up);
            side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
            float strength = Mathf.Clamp01(length / 5f);
            // Razor-straight taut tension on Perfect Window; damped guitar-string pluck vibration right on latch!
            float sag = perfect ? 0f : taut ? .08f : returning ? .54f : .26f;
            float pluck = taut ? Mathf.Exp(-waveAge * 13f) * Mathf.Cos(waveAge * 54f) * .28f : 0f;
            float clock = Time.unscaledTime;
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                float envelope = 4f * t * (1f - t) * strength;
                float bend = returning ? .48f * Mathf.Sin(8f * t + retract * 9f) :
                    taut ? pluck :
                    .32f * Mathf.Sin(10f * t - clock * 28f);
                pos[i] = Vector3.Lerp(from, to, t) + (side * bend - Vector3.up * sag) * envelope;
            }
            ropeMat.SetFloat(PulseId, taut ? 1.15f - waveAge * 4.5f : -1f);
            ropeMat.SetFloat(LengthId, length);
        }

        /// The brush outline, also used by KitsuneFoxfire for his rope of fire.
        internal void InkRope(Vector3[] path, int count, float radius)
        {
            if (view == null) view = Camera.main;
            ink?.Draw(path, count, radius, view, gameObject.layer);
        }

        private void DrawRope()
        {
            const int Last = Points - 1;
            Vector3 min = pos[0], max = pos[0];
            var district = HighwayZoneDirector.Instance;
            float night = district != null ? Mathf.Clamp01(district.HeadlightWeight) : 0f;
            float radius = RopeRadius * (ropePerfect ? 1.12f : 1f) * (1.06f + .26f * night) * (retract > 0f ? 1f - retract * .55f : 1f);
            ropeMat.SetFloat(NightId, night);
            if (cableInkMat == null) InkRope(pos, Points, radius);
            Vector3 normal = transform.right;
            for (int i = 0; i < Points; i++)
            {
                Vector3 p = pos[i];
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
                Vector3 tangent = (i == 0 ? pos[1] - pos[0] : i == Last ? pos[Last] - pos[Last - 1] : pos[i + 1] - pos[i - 1]).normalized;
                // Parallel transport keeps the braid from flipping at vertical.
                Vector3 n = Vector3.ProjectOnPlane(normal, tangent);
                if (n.sqrMagnitude < .0001f) n = Vector3.Cross(tangent, Vector3.up);
                n.Normalize();
                normal = n;
                Vector3 b = Vector3.Cross(tangent, n);
                for (int s = 0; s < Ring; s++)
                {
                    Vector3 dir = n * Section[s].x + b * Section[s].y;
                    verts[i * Ring + s] = p + dir * radius;
                    norms[i * Ring + s] = dir;
                }
            }
            rope.vertices = verts;
            rope.normals = norms;
            var bounds = new Bounds((min + max) * .5f, max - min + Vector3.one * (radius * 2.5f));
            rope.bounds = bounds;
            if (cableInkMat != null)
                Graphics.RenderMesh(Params(cableInkMat, bounds), rope, 0, Matrix4x4.identity);
            ropeMat.SetFloat(FlowId, flow);
            Graphics.RenderMesh(Params(ropeMat, bounds), rope, 0, Matrix4x4.identity);

            Vector3 end = pos[Last] - pos[Last - 1];
            if (end.sqrMagnitude < 1e-6f) end = Vector3.forward;
            var rot = Quaternion.LookRotation(end, normal);
            // Baked Blender poses 1,6..10,14..18. Hold open until the cable retracts.
            int pose = wasLatched ? Mathf.Clamp(3 + Mathf.FloorToInt(waveAge * 30f), 3, 5)
                : retract > 0f ? Mathf.Clamp(6 + Mathf.FloorToInt(retract * 5f), 6, 10)
                : Mathf.Clamp(Mathf.FloorToInt(player.JumpingState.HookTravel * 3f), 0, 2);
            Draw(jaws[pose], hookMat, Matrix4x4.TRS(pos[Last], rot, Vector3.one));
        }

        private void DrawCableFX(Vector3 anchor, bool latched, bool perfect)
        {
            if (cableFxMat == null || view == null) return;
            float clock = Time.unscaledTime;

            // 1. Two sleek 3D golden helical wind-strands coiling along the cable during Perfect Window
            if (perfect && helixMesh != null)
            {
                const int Last = Points - 1;
                Vector3 min = pos[0], max = pos[0];
                for (int strand = 0; strand < 2; strand++)
                {
                    float phase0 = strand * Mathf.PI + clock * 10f;
                    int baseV = strand * Points * 2;
                    for (int i = 0; i < Points; i++)
                    {
                        float u = i / (float)Last;
                        Vector3 c = pos[i];
                        Vector3 t = (i == 0 ? pos[1] - pos[0] : i == Last ? pos[Last] - pos[Last - 1] : pos[i + 1] - pos[i - 1]).normalized;
                        Vector3 rx = Vector3.Cross(t, Vector3.up);
                        rx = rx.sqrMagnitude > 1e-5f ? rx.normalized : Vector3.right;
                        Vector3 bx = Vector3.Cross(t, rx);
                        float env = Mathf.Sin(u * Mathf.PI);
                        float ang = phase0 + u * 18f;
                        float coilR = RopeRadius * 2.45f * env;
                        Vector3 pt = c + (rx * Mathf.Cos(ang) + bx * Mathf.Sin(ang)) * coilR;
                        float hw = .095f * env;
                        helixVerts[baseV + i * 2] = pt - rx * hw;
                        helixVerts[baseV + i * 2 + 1] = pt + rx * hw;
                        min = Vector3.Min(min, pt); max = Vector3.Max(max, pt);
                    }
                }
                helixMesh.vertices = helixVerts;
                var hBounds = new Bounds((min + max) * .5f, max - min + Vector3.one);
                helixMesh.bounds = hBounds;
                cableProps.Clear();
                cableProps.SetFloat(ClockId, clock);
                cableProps.SetFloat(ScrollId, 3.2f);
                cableProps.SetFloat(TileId, 2.5f);
                cableProps.SetFloat(ErodeId, .14f);
                cableProps.SetFloat(GoldMixId, 1f);
                cableProps.SetFloat(WrapUId, 0f);
                cableProps.SetFloat(AlphaId, 1f);
                var rp = Params(cableFxMat, hBounds);
                rp.matProps = cableProps;
                Graphics.RenderMesh(rp, helixMesh, 0, Matrix4x4.identity);
            }

            // 2. Anchor Latch Shock Ring (0..0.26s) & Pulsing Perfect Lock Ring at socket
            if (anchorShockMesh == null) return;
            Quaternion face = view.transform.rotation;
            if (latched && waveAge >= 0f && waveAge < .26f)
            {
                float k = waveAge / .26f;
                float s = Mathf.Lerp(.18f, .95f, 1f - Mathf.Pow(1f - k, 3f));
                cableProps.Clear();
                cableProps.SetFloat(ClockId, clock);
                cableProps.SetFloat(ScrollId, 2f);
                cableProps.SetFloat(TileId, 2f);
                cableProps.SetFloat(ErodeId, Mathf.Lerp(.10f, .92f, k));
                cableProps.SetFloat(GoldMixId, perfect ? 1f : 0f);
                cableProps.SetFloat(WrapUId, 1f);
                cableProps.SetFloat(AlphaId, 1f);
                var rp = Params(cableFxMat, new Bounds(anchor, Vector3.one * 6f));
                rp.matProps = cableProps;
                Graphics.RenderMesh(rp, anchorShockMesh, 0, Matrix4x4.TRS(anchor, face * Quaternion.Euler(0f, 0f, k * 115f), Vector3.one * s));
            }
            if (perfect)
            {
                float ps = .50f + .11f * Mathf.Sin(clock * 18f);
                cableProps.Clear();
                cableProps.SetFloat(ClockId, clock);
                cableProps.SetFloat(ScrollId, 2.2f);
                cableProps.SetFloat(TileId, 2f);
                cableProps.SetFloat(ErodeId, .20f);
                cableProps.SetFloat(GoldMixId, 1f);
                cableProps.SetFloat(WrapUId, 1f);
                cableProps.SetFloat(AlphaId, 1f);
                var rp = Params(cableFxMat, new Bounds(anchor, Vector3.one * 5f));
                rp.matProps = cableProps;
                Graphics.RenderMesh(rp, anchorShockMesh, 0, Matrix4x4.TRS(anchor, face * Quaternion.Euler(0f, 0f, clock * 170f), Vector3.one * ps));
            }
        }

        private static Mesh BuildHelixMesh()
        {
            var mesh = new Mesh { name = "Grapple perfect helix" };
            mesh.MarkDynamic();
            var uvs = new Vector2[2 * Points * 2];
            var tris = new int[2 * (Points - 1) * 6];
            int k = 0;
            for (int strand = 0; strand < 2; strand++)
            {
                int baseV = strand * Points * 2;
                for (int i = 0; i < Points; i++)
                {
                    float u = i / (Points - 1f);
                    uvs[baseV + i * 2] = new Vector2(u, 0f);
                    uvs[baseV + i * 2 + 1] = new Vector2(u, 1f);
                }
                for (int i = 0; i < Points - 1; i++)
                {
                    int v = baseV + i * 2;
                    tris[k++] = v; tris[k++] = v + 2; tris[k++] = v + 3;
                    tris[k++] = v; tris[k++] = v + 3; tris[k++] = v + 1;
                }
            }
            mesh.vertices = new Vector3[2 * Points * 2];
            mesh.uv = uvs;
            mesh.triangles = tris;
            return mesh;
        }

        private static Mesh BuildAnchorShockMesh()
        {
            const int segs = 32;
            const float rIn = 1.85f, rOut = 2.35f;
            var v = new Vector3[(segs + 1) * 2];
            var uv = new Vector2[(segs + 1) * 2];
            var t = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                v[i * 2] = new Vector3(ca * rIn, sa * rIn, 0f);
                v[i * 2 + 1] = new Vector3(ca * rOut, sa * rOut, 0f);
                uv[i * 2] = new Vector2(u, 0f);
                uv[i * 2 + 1] = new Vector2(u, 1f);
            }
            int k = 0;
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2;
                t[k++] = a; t[k++] = a + 2; t[k++] = a + 3;
                t[k++] = a; t[k++] = a + 3; t[k++] = a + 1;
            }
            var mesh = new Mesh { name = "Grapple anchor shock" };
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = t;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static Mesh BuildRope()
        {
            var mesh = new Mesh { name = "Grapple rope" };
            mesh.MarkDynamic();
            var uv = new Vector2[Points * Ring];
            for (int i = 0; i < Points; i++)
                for (int s = 0; s < Ring; s++)
                    uv[i * Ring + s] = new Vector2(s / (float)Sides, i / (Points - 1f));
            var tris = new int[(Points - 1) * Sides * 6];
            int k = 0;
            for (int i = 0; i < Points - 1; i++)
            {
                for (int s = 0; s < Sides; s++)
                {
                    int a = i * Ring + s, b = a + Ring;
                    // Outward CW winding in Unity left-handed space so CullMode.Front draws a clean inverted-hull ink outline.
                    tris[k++] = a; tris[k++] = a + 1; tris[k++] = b;
                    tris[k++] = a + 1; tris[k++] = b + 1; tris[k++] = b;
                }
            }
            mesh.vertices = new Vector3[Points * Ring];
            mesh.normals = new Vector3[Points * Ring];
            mesh.uv = uv;
            mesh.triangles = tris;
            return mesh;
        }

    }
}
