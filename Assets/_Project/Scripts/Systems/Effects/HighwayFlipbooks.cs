using System.Collections.Generic;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HijackHighway.Systems.Effects
{
    internal enum RoadFx { DriftSmoke, CrashExplosion, ImpactBurst, NearMissSlash,
        CoinSparkle, FeverAura, EngineSmoke, Shockwave, Skid, Guard_Loop, Guard_Break, Energy_Ready }

    // A fixed pool of bursts, plus continuous effects attached to the current vehicle.
    // All quads using the same sheet share one mesh and material.
    internal sealed class HighwayFlipbooks
    {
        private const string Folder = "VFX/HighwayV1/";
        [System.Serializable] private class Grid { public int columns = 1, rows = 1; }
        [System.Serializable] private class Clip
        {
            public int frameCount = 1, fps = 1;
            public Grid sheet = new Grid();
            public Vector2 unityPivot = new Vector2(.5f,.5f);
        }

        private sealed class Batch
        {
            private readonly List<Vector3> points = new List<Vector3>(128);
            private readonly List<Vector2> uv = new List<Vector2>(128);
            private readonly List<Color32> colors = new List<Color32>(128);
            private readonly List<int> triangles = new List<int>(192);
            private readonly MeshIndexCache topology = new MeshIndexCache(192);
            private readonly Mesh mesh;
            private readonly MeshRenderer renderer;
            private readonly Material material;
            private readonly Clip clip;
            private readonly RoadFx effect;
            private readonly List<Vector3> original = new(128);
            private bool photoMode, previousHidden;

            internal void Photo(Camera camera)
            {
                if (!camera)
                {
                    if (!photoMode) return;
                    photoMode = false;
                    renderer.forceRenderingOff = previousHidden;
                    if (original.Count > 0)
                    {
                        mesh.SetVertices(original);
                        mesh.RecalculateBounds();
                        original.Clear();
                        points.Clear();
                    }
                    return;
                }
                if (!renderer.enabled || effect == RoadFx.Skid || photoMode) return;
                photoMode = true;
                previousHidden = renderer.forceRenderingOff;
                float scale = effect switch
                {
                    RoadFx.CrashExplosion => .49f,
                    RoadFx.EngineSmoke => .68f,
                    RoadFx.DriftSmoke => .56f,
                    _ => 0f
                };
                if (scale == 0) { renderer.forceRenderingOff = true; return; }
                mesh.GetVertices(original);
                Vector3 right = camera.transform.right, up = camera.transform.up;
                for (int i=0; i+3<original.Count; i+=4)
                {
                    Vector3 x = original[i+1]-original[i], y = original[i+3]-original[i];
                    Vector3 anchor = original[i]+x*clip.unityPivot.x+y*clip.unityPivot.y;
                    x = right*(x.magnitude*scale);
                    y = up*(y.magnitude*scale);
                    Vector3 p = anchor-x*clip.unityPivot.x-y*clip.unityPivot.y;
                    points.Add(p); points.Add(p+x); points.Add(p+x+y); points.Add(p+y);
                }
                mesh.SetVertices(points);
                mesh.RecalculateBounds();
            }
            private readonly Vector2 inset;
            public float Duration => clip.frameCount / (float)clip.fps;

            public Batch(Transform parent, Shader shader, RoadFx id, string castKey = null)
            {
                string key = castKey ?? (((int)id > (int)RoadFx.Skid ? "VFX/RideStatus/" : Folder) + id);
                effect = id;
                bool skid = id == RoadFx.Skid;
                if (skid)
                {
                    // Reserve enough space for every active mark and all 24 shards.
                    points.Capacity = uv.Capacity = colors.Capacity = (76 + 24) * 4;
                    triangles.Capacity = 76 * 6 + 24 * 12;
                }
                var tex = skid ? Texture2D.whiteTexture : Resources.Load<Texture2D>(key);
                clip = skid ? new Clip() : JsonUtility.FromJson<Clip>(Resources.Load<TextAsset>(key + "_clip").text);
                inset = new Vector2(.5f / tex.width,.5f / tex.height);
                var obj = new GameObject("FX " + (castKey ?? id.ToString()), typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(parent, false);
                mesh = new Mesh { name = obj.name };
                mesh.MarkDynamic();
                obj.GetComponent<MeshFilter>().sharedMesh = mesh;
                renderer = obj.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.enabled = false;
                renderer.sortingOrder = skid ? -3 : id == RoadFx.FeverAura ? -2 : id == RoadFx.CoinSparkle ? 2 : 0;
                material = new Material(shader) { mainTexture = tex, name = obj.name };
                // Camera-facing accents can cross the road plane at the bottom of the quad.
                if (id == RoadFx.CrashExplosion || id == RoadFx.ImpactBurst ||
                    id == RoadFx.NearMissSlash || id == RoadFx.CoinSparkle)
                    material.SetInt("_Depth",(int)CompareFunction.Always);
                renderer.sharedMaterial = material;
            }

            public void Add(Vector3 anchor, Vector3 x, Vector3 y, float age, Color32 color)
            {
                int f = (int)(age * clip.fps) % clip.frameCount;
                int cols = clip.sheet.columns, rows = clip.sheet.rows;
                float u = (f % cols) / (float)cols, v = 1f - (f / cols + 1f) / rows;
                Vector2 min = new Vector2(u,v) + inset;
                Vector2 max = new Vector2(u + 1f/cols, v + 1f/rows) - inset;
                Vector3 p = anchor - x * clip.unityPivot.x - y * clip.unityPivot.y;
                int i = points.Count;
                points.Add(p); points.Add(p+x); points.Add(p+x+y); points.Add(p+y);
                uv.Add(min); uv.Add(new Vector2(max.x,min.y)); uv.Add(max); uv.Add(new Vector2(min.x,max.y));
                for (int j=0;j<4;j++) colors.Add(color);
                triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
                triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
            }

            // The white skid atlas also accepts solid geometry. Reuse its existing draw.
            public void AddShard(Vector3 p, float c, float s, float size, Color32 tint)
            {
                Vector3 x = new Vector3(c, s*.8f, s*.6f)*.63f;
                Vector3 y = new Vector3(-s, c*.8f, c*.6f)*.36f;
                Vector3 z = new Vector3(0, -.6f, .8f)*(.24f*size);
                int k = points.Count;
                points.Add(p+x-z); points.Add(p-x-z);
                points.Add(p+y+z); points.Add(p-y+z);
                for (int j=0;j<4;j++) uv.Add(Vector2.zero);
                colors.Add(tint);
                colors.Add(new Color32((byte)(tint.r/2),(byte)(tint.g/2),(byte)(tint.b/2),255));
                colors.Add(tint.r > 200 ? new Color32(255,226,126,255) : new Color32(122,151,184,255));
                colors.Add(tint);
                triangles.Add(k); triangles.Add(k+2); triangles.Add(k+1);
                triangles.Add(k); triangles.Add(k+1); triangles.Add(k+3);
                triangles.Add(k); triangles.Add(k+3); triangles.Add(k+2);
                triangles.Add(k+1); triangles.Add(k+2); triangles.Add(k+3);
            }

            public void Flush()
            {
                if (points.Count == 0) { if (renderer.enabled) renderer.enabled = false; return; }
                bool same = topology.Matches(points.Count, triangles);
                if (!same) mesh.Clear();
                mesh.SetVertices(points); mesh.SetUVs(0,uv); mesh.SetColors(colors);
                if (same) mesh.RecalculateBounds();
                else
                {
                    mesh.SetTriangles(triangles,0);
                    topology.Remember(points.Count, triangles);
                }
                renderer.enabled = true;
                points.Clear(); uv.Clear(); colors.Clear(); triangles.Clear();
            }

            public void Dispose() { Object.Destroy(mesh); Object.Destroy(material); }
        }

        private struct Burst
        {
            public RoadFx id;
            public Vector3 position, track;
            public float size, age;
            public bool mirror;
            public Color32 tint;
        }

        private struct Chip
        {
            public Vector3 position, velocity;
            public float life, spin;
            public bool solid;
            public Color32 tint;
        }
        private readonly Chip[] debris = new Chip[24];
        private int nextChip;

        private void Scatter(Vector3 origin, int pieces, bool solid = false)
        {
            for (int i=0; i<pieces; i++)
            {
                float a = (i+.17f)*Mathf.PI*2f/pieces;
                ref Chip chip = ref debris[nextChip];
                nextChip = (nextChip+1) % debris.Length;
                chip.position = origin;
                chip.solid = solid;
                chip.velocity = new Vector3(Mathf.Cos(a)*6.4f, 3f+i%4, Mathf.Sin(a)*5.2f);
                chip.life = .76f;
                chip.spin = a;
                chip.tint = i%3 == 0 ? new Color32(255,146,26,255) : new Color32(39,52,78,255);
            }
        }

        private void DrawDebris(float dt, Vector3 right, Vector3 up)
        {
            for(int i=0;i<debris.Length;i++)
            {
                ref Chip chip = ref debris[i];
                if(chip.life <= 0f) continue;
                chip.life -= dt;
                chip.velocity.y -= dt*28f;
                chip.position += chip.velocity*dt;
                if(chip.position.y < .15f)
                {
                    chip.position.y = .15f;
                    chip.velocity.y = Mathf.Abs(chip.velocity.y)*.36f;
                    chip.velocity *= .77f;
                }
                chip.spin += dt*(i%2 == 0 ? 11f : -14f);
                float size = .26f*Mathf.Clamp01(chip.life*5f);
                float c = Mathf.Cos(chip.spin)*size, s = Mathf.Sin(chip.spin)*size;
                if (chip.solid)
                    Get(RoadFx.Skid).AddShard(chip.position,c,s,size,chip.tint);
                else
                    Get(RoadFx.Skid).Add(chip.position,right*c + up*s,(up*c - right*s)*.57f,0f,chip.tint);
            }
        }

        // One dynamic, unlit mesh for both exhausts, tapered tracks and camera-facing embers.
        private sealed class ExhaustJets
        {
            private readonly Mesh mesh;
            private readonly MeshRenderer renderer;
            private readonly Material material;
            private readonly List<Vector3> points = new List<Vector3>(256);
            private readonly List<Color32> colors = new List<Color32>(256);
            private readonly List<int> indices = new List<int>(576);
            private readonly MeshIndexCache topology = new MeshIndexCache(576);
            private readonly Vector3[] path = new Vector3[10];
            private readonly Vector3[] axes = new Vector3[10];
            private int samples, version;
            private BaseVehicle owner;
            private float power, phase, heat;
            private Color edge, glow, core;

            public ExhaustJets(Transform parent, Shader shader)
            {
                var obj = new GameObject("Twin nitro jets", typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(parent, false);
                mesh = new Mesh { name = "Nitro facets" };
                mesh.MarkDynamic();
                obj.GetComponent<MeshFilter>().sharedMesh = mesh;
                renderer = obj.GetComponent<MeshRenderer>();
                renderer.enabled = false;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.sortingOrder = 1;
                material = new Material(shader) { name = "Unlit nitro", mainTexture = Texture2D.whiteTexture };
                renderer.sharedMaterial = material;
            }

            private void Vertex(Vector3 p, Color c)
            {
                points.Add(p);
                colors.Add(c);
            }

            private void Triangle(int a, int b, int c)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
            }

            private void Flame(Vector3 origin, Vector3 right, Vector3 up, Vector3 back,
                float length, float radius, float t, Color baseTint, Color tipTint)
            {
                // Two staggered hexagonal rings with a wandering tip, 18 triangles per layer.
                int start = points.Count;
                Vector3 bend = right * (.38f * Mathf.Sin(t)) + up * (.26f * Mathf.Cos(t * 1.3f));
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * (Mathf.PI / 3f);
                    Vector3 spoke = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    float wave = Mathf.Sin(t + angle * 2f);
                    var face = (i & 1) == 0 ? baseTint : Color.Lerp(baseTint, tipTint, .36f);
                    Vertex(origin + spoke * (radius * .65f), face);
                    Vertex(origin + back * (length * (.34f + .065f * wave)) +
                        (spoke * (1f + .11f * wave) + bend * .35f) * radius, face);
                }
                int end = points.Count;
                Vertex(origin + back * length + bend * radius, tipTint);
                for (int i = 0; i < 6; i++)
                {
                    int a = start + 2*i, b = start + 2*((i+1)%6);
                    Triangle(a,b,a+1);
                    Triangle(a+1,b,b+1);
                    Triangle(a+1,b+1,end);
                }
            }

            private void Track(int side, float width)
            {
                for (int j = 0; j < samples; j++)
                {
                    float fade = 1f - j / (float)(samples - 1);
                    Vector3 center = path[j] + axes[j] * (side * width * .78f);
                    Vector3 span = axes[j] * (.085f * width * fade * power);
                    Color tint = glow;
                    tint.a = fade * power * .68f;
                    int n = points.Count;
                    Vertex(center - span, tint);
                    Vertex(center + span, tint);
                    if (j == 0) continue;
                    Triangle(n-2,n-1,n); Triangle(n,n-1,n+1);
                }
            }

            public void Tick(BaseVehicle car, bool fever, float dt, Transform camera)
            {
                if (car == null || car != owner || car.SpawnVersion != version)
                {
                    owner = car;
                    version = car != null ? car.SpawnVersion : -1;
                    samples = 0;
                    power = 0;
                    heat = fever ? 1f : 0f;
                }
                bool active = car != null && (fever || car.IsBoosting || car.IsRampAirborne);
                power = Mathf.MoveTowards(power, active ? 1f : 0f, dt * (active ? 10f : 4.5f));
                if (car == null || power <= .001f)
                {
                    samples = 0;
                    renderer.enabled = false;
                    return;
                }
                heat = Mathf.MoveTowards(heat, fever ? 1f : 0f, dt * 8f);
                phase = (phase + dt) % 60f;
                car.ExhaustPose(out var rear, out var pose, out float width);
                width = Mathf.Clamp(width, .65f, 1.65f);
                Vector3 right = pose * Vector3.right, up = pose * Vector3.up, back = pose * Vector3.back;
                float speed = Mathf.InverseLerp(12f, 44f, car.CurrentForwardSpeed);
                float scale = Mathf.Clamp(width, .85f, 1.27f);
                float reach = (1.25f + 1.12f * speed) * scale * power * (1f + .5f * heat);
                float radius = (.17f + .065f * heat) * scale * Mathf.Sqrt(power);
                edge = Color.Lerp(new Color(.045f,.22f,1f,.75f),new Color(1,.13f,.01f,.8f),heat);
                glow = Color.Lerp(new Color(.04f,.86f,1),new Color(1,.64f,.025f),heat);
                core = Color.Lerp(new Color(.88f,1,1),new Color(1,1,.76f),heat);
                points.Clear(); colors.Clear(); indices.Clear();
                Vector3 ground = new Vector3(rear.x,.08f,rear.z);
                if (car.IsRampAirborne || (samples > 0 && (ground-path[0]).sqrMagnitude > 16f)) samples = 0;
                if (!car.IsRampAirborne)
                {
                    if (samples == 0 || (ground-path[0]).sqrMagnitude > .16f)
                    {
                        samples = Mathf.Min(path.Length, samples+1);
                        for (int j = samples-1; j > 0; j--) { path[j]=path[j-1]; axes[j]=axes[j-1]; }
                        path[0]=ground;
                        axes[0]=Vector3.ProjectOnPlane(right, Vector3.up).normalized;
                    }
                    if (samples >= 2) { Track(-1,width); Track(1,width); }
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    var origin = rear + right * (side * width * .58f) - back * .13f;
                    float t = phase * 26f + side * 1.7f;
                    float len = reach * (1f + .085f * Mathf.Sin(t) + .045f * Mathf.Sin(2.7f*t));
                    Flame(origin,right,up,back,len,radius,t,glow,edge);
                    Flame(origin + up*radius*.13f,right,up,back,len*.76f,radius*.72f,t+.4f,core,glow);
                    Flame(origin + up*radius*.25f,right,up,back,len*.50f,radius*.42f,t-.35f,Color.white,core);
                    for (int i=0; i<6; i++)
                    {
                        float seed = i * 2.4f + side;
                        float age = Mathf.Repeat(phase * (3f + .2f*i) + seed, 1f);
                        float size = radius * (.12f + .08f*heat) * (1f-age);
                        Vector3 p = origin + back * reach * (.37f + age*1.13f) +
                            (right*Mathf.Sin(seed)*2.5f + up*(1.5f+Mathf.Cos(seed))) * (radius*age);
                        Vector3 cross = camera.right * size;
                        int n = points.Count;
                        Vertex(p-cross,core); Vertex(p+cross,glow);
                        Vertex(p-camera.up*size*4f,edge);
                        Triangle(n,n+1,n+2);
                    }
                }
                bool same = topology.Matches(points.Count, indices);
                if (!same) mesh.Clear(false);
                mesh.SetVertices(points);
                mesh.SetColors(colors);
                if (same) mesh.RecalculateBounds();
                else
                {
                    mesh.SetTriangles(indices, 0, true);
                    topology.Remember(points.Count, indices);
                }
                renderer.enabled = true;
            }

            public void Dispose()
            {
                Object.Destroy(mesh);
                Object.Destroy(material);
            }
        }

        private readonly ExhaustJets jets;
        private readonly BuffShell buffs = new BuffShell();
        private static HighwayFlipbooks current;
        internal static void Photo(Camera camera)
        {
            if (current == null) return;
            foreach (var b in current.batches) b.Photo(camera);
            current.activeCast?.Photo(camera);
        }
        private readonly Batch[] batches = new Batch[(int)RoadFx.Energy_Ready+1];
        private readonly Burst[] bursts = new Burst[112];
        private readonly GameObject root;
        private Camera view;
        private BaseVehicle previous;
        private int guardVersion;
        private bool guarded;
        private float breakAge = 1f;
        private VehicleRageController fuel;
        private Vector3 lastAxle;
        private float clock, smokeDelay, skidDelay, lastWave = -1f;
        private bool inFever, sliding;
        private int count;
        private static readonly Color32 White = new Color32(255,255,255,255);
        private Batch Get(RoadFx id) => batches[(int)id];

        private readonly Dictionary<string,Batch> casts = new Dictionary<string,Batch>();
        private Batch activeCast;
        private BaseVehicle castCar;
        private int castVersion;
        private float castAge;

        public bool PlayCast(BaseVehicle car)
        {
            string key = HijackHighway.Gameplay.Player.PlayerFSM.RideSkill.ArtKey(car);
            if (key == null) return false;
            if (!casts.TryGetValue(key, out var batch))
            {
                string sheet = key + "_Cast";
                if (!Resources.Load<Texture2D>(sheet) || !Resources.Load<TextAsset>(sheet + "_clip")) return false;
                batch = new Batch(root.transform, Resources.Load<Shader>(Folder + "Flipbook"), RoadFx.Shockwave, sheet);
                casts.Add(key, batch);
            }
            activeCast?.Flush();
            activeCast = batch;
            castCar = car;
            castVersion = car.SpawnVersion;
            castAge = 0f;
            return true;
        }

        private void DrawCast(BaseVehicle car, float dt)
        {
            if (activeCast == null) return;
            if (car == null || car != castCar || car.SpawnVersion != castVersion ||
                !car.IsPlayerHijacked || !car.IsOperational || castAge >= activeCast.Duration)
            {
                activeCast.Flush();
                activeCast = null;
                castCar = null;
                return;
            }
            // Art faces +Z. Keep the road projection clear of the rider.
            var center = car.transform.position + Vector3.up * .16f;
            activeCast.Add(center, Vector3.right * 8f, Vector3.forward * 10f, castAge, White);
            activeCast.Flush();
            castAge += dt;
        }

        public HighwayFlipbooks()
        {
            root = new GameObject("Highway | Flipbooks");
            var shader = Resources.Load<Shader>(Folder + "Flipbook");
            jets = new ExhaustJets(root.transform, shader);
            current = this;
            for (int i=0;i<batches.Length;i++) batches[i] = new Batch(root.transform, shader, (RoadFx)i);
        }

        public void Play(RoadFx id, Vector3 position, float size, bool mirror=false, Vector3 track=default, Color32? tint=null)
        {
            if (count >= bursts.Length || (id == RoadFx.Skid && count >= 76)) return;
            if (id == RoadFx.Shockwave)
            {
                if (Mathf.Abs(clock-lastWave) < .12f) return;
                lastWave = clock;
            }
            if (id == RoadFx.CrashExplosion) Scatter(position,6,solid:true);
            if (id == RoadFx.ImpactBurst) Scatter(position,5);
            bursts[count++] = new Burst { id=id, position=position, size=size, mirror=mirror, track=track, tint=tint ?? White };
        }

        public void Tick(PlayerController player)
        {
            if (view == null) view = Camera.main;
            if (view == null) return;
            float dt = UnityEngine.Time.deltaTime;
            clock = (clock + dt) % 120f;
            var car = player != null ? player.CurrentVehicle : null;
            bool driving = car != null && car.IsPlayerHijacked && car.IsOperational &&
                player.CurrentState == player.RidingState && BaseVehicle.GlobalSpeedScale > .05f;
            if (!driving || car != previous || car.SpawnVersion != guardVersion)
            {
                guarded = false;
                breakAge = 1f;
                guardVersion = car != null ? car.SpawnVersion : -1;
            }
            if (car != previous)
            {
                previous = car;
                fuel = car != null ? car.GetComponent<VehicleRageController>() : null;
                sliding = false;
                smokeDelay = 0f;
            }

            bool fever = CasualUpgradeHelper.ActiveFeverPowerupTimer > 0f;
            jets.Tick(driving ? car : null, fever, dt, view.transform);
            if (driving) VehicleEffects(car,fever,dt,player.RidingState.Skill.Progress);
            else sliding = false;
            inFever = driving && fever;
            Vector3 right = view.transform.right, up = view.transform.up;
            for (int i=count-1;i>=0;i--)
            {
                ref Burst fx = ref bursts[i];
                var batch = Get(fx.id);
                if (fx.age >= batch.Duration)
                {
                    bursts[i] = bursts[--count];
                    continue;
                }
                if (fx.id == RoadFx.Skid)
                    batch.Add(fx.position,Vector3.right*.19f,fx.track,0f,
                        new Color32(14,18,31,(byte)(134f*(1f-fx.age))));
                else
                {
                    bool ground = fx.id == RoadFx.Shockwave;
                    Vector3 x = ground ? Vector3.right : right;
                    Vector3 y = ground ? Vector3.forward : up;
                    batch.Add(fx.position,x*(fx.mirror ? -fx.size : fx.size),y*fx.size,fx.age,fx.tint);
                }
                fx.age += dt;
            }
            DrawDebris(dt,right,up);
            DrawCast(car, dt);
            foreach (var batch in batches) batch.Flush();
        }

        private void VehicleEffects(BaseVehicle car, bool fever, float dt, float energy)
        {
            var b = car.GetApproximateWorldBounds();
            var basePos = new Vector3(b.center.x, Mathf.Max(.075f,b.min.y+.06f), b.center.z);
            float width = Mathf.Clamp(b.extents.x,.65f,1.7f);
            float length = Mathf.Clamp(b.extents.z,1.15f,4.6f);
            buffs.Draw(car,b,fever,dt,view);
            if (fever)
            {
                if (!inFever) Play(RoadFx.Shockwave,basePos,7.8f,tint:new Color32(255,199,75,255));
                Get(RoadFx.FeverAura).Add(basePos,Vector3.right*(width*2f+2.6f),
                    Vector3.forward*(length*2f+2.85f),clock,White);
            }

            bool shield = !fever && (car.GuardHits > 0 || car.IsInvulnerable);
            if (guarded && !shield && !fever) breakAge = 0f;
            guarded = shield;
            var span = Vector3.right * (width * 2f + 2.1f);
            var depth = Vector3.forward * (length * 2f + 2.3f);
            if (shield || fever) breakAge = 1f;
            if (shield) Get(RoadFx.Guard_Loop).Add(basePos,span,depth,clock,White);
            else if (breakAge < Get(RoadFx.Guard_Break).Duration)
            {
                Get(RoadFx.Guard_Break).Add(basePos,span,depth,breakAge,White);
                breakAge += dt;
            }
            if (energy >= .8f && !fever && activeCast == null)
                Get(RoadFx.Energy_Ready).Add(basePos,span*1.14f,depth,clock,White);

            if (fuel != null && !fuel.FuelHeld && fuel.FuelNormalized <= .26f)
            {
                float size = fuel.FuelNormalized < .12f ? 3.7f : 2.65f;
                Get(RoadFx.EngineSmoke).Add(b.center+Vector3.forward*length*.7f+Vector3.up*.38f,
                    view.transform.right*size,view.transform.up*size,clock,
                    fuel.FuelNormalized <= .22f ? new Color32(255,92,72,255) : White);
            }

            if (dt <= 0f) return;
            var axle = basePos - Vector3.forward*length*.68f;
            axle.y = .052f;
            Vector3 delta = axle-lastAxle;
            bool drift = !car.IsRampAirborne && Mathf.Abs(car.Velocity.x)>4.5f;
            smokeDelay -= dt;
            skidDelay -= dt;
            if (drift && sliding && skidDelay > 0f) return;
            if (drift)
            {
                skidDelay = 1f / 30f;
                for (int s=-1;s<=1;s+=2)
                {
                    Vector3 tyre = axle + Vector3.right*(width*.78f*s);
                    if (sliding && delta.sqrMagnitude < 9f && delta.sqrMagnitude > .0001f)
                        Play(RoadFx.Skid,tyre-delta*.5f,1f,false,delta*1.05f);
                    if (smokeDelay <= 0f)
                        Play(RoadFx.DriftSmoke,tyre+Vector3.up*.42f,1.85f,s<0);
                }
                if (smokeDelay <= 0f) smokeDelay=.105f;
            }
            sliding = drift;
            lastAxle = axle;
        }

        public void Dispose()
        {
            if (current == this) current = null;
            jets.Dispose();
            buffs.Dispose();
            foreach(var cast in casts.Values) cast.Dispose();
            foreach(var batch in batches) batch.Dispose();
            Object.Destroy(root);
        }
    }
}
