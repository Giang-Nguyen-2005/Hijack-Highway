using System.Collections.Generic;
using HijackHighway.Gameplay.Player.PlayerFSM;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Player
{
    /// Green Hook comic feedback, owned and driven by GrappleRig: the manga lock mark on the one anchor worth
    /// taking, speedlines / tension ink / release slash on the rope, Sky and Golden speed gates that tear like
    /// paper when crossed, the Perfect impact star, the Super Launch frame and trail, and the brush landing.
    /// Art: Resources/Grapple/Comic (ComicFX atlas made by Tools/VFX/grapple_comic_atlas.py, GrappleComic and
    /// GrappleComicScreen shaders). Every pool is a fixed array, every mesh and material is made once in the
    /// constructor, and nothing allocates per frame. Visual only: it reads gameplay state, never writes it.
    internal sealed class GrappleComicFX
    {
        internal static readonly Color Ink = new Color32(0x10, 0x18, 0x2B, 255);
        internal static readonly Color Lime = new Color32(0x8C, 0xFF, 0x4D, 255);
        internal static readonly Color Ivory = new Color32(0xFF, 0xF0, 0xD2, 255);
        internal static readonly Color Gold = new Color32(0xFF, 0xCE, 0x32, 255);
        internal static readonly Color Vermilion = new Color32(0xFF, 0x4B, 0x32, 255);

        /// True while the comic kit is loaded, so EffectManager can leave out the old grapple flipbooks.
        internal static bool Active { get; private set; }

        // Atlas cells, uv x/y/w/h with the origin bottom left (see the atlas script).
        private static readonly Vector4 LockCell = new Vector4(0f, .625f, .375f, .375f);
        private static readonly Vector4 StarCell = new Vector4(.375f, .625f, .375f, .375f);
        private static readonly Vector4 GlintCell = new Vector4(.75f, .75f, .25f, .25f);
        private static readonly Vector4 TicksCell = new Vector4(.75f, .5f, .25f, .125f);
        private static readonly Vector4 SpeedCell = new Vector4(0f, .5f, .75f, .125f);
        private static readonly Vector4 RibbonCell = new Vector4(0f, .375f, .75f, .125f);
        private static readonly Vector4 ShockCell = new Vector4(0f, 0f, .375f, .375f);
        private static readonly Vector4 GateCell = new Vector4(.375f, 0f, .1875f, .375f);
        private static readonly Vector4 GoldGateCell = new Vector4(.5625f, 0f, .1875f, .375f);
        private static readonly Vector4[] ShardCells =
        {
            new Vector4(.75f, .625f, .0625f, .125f), new Vector4(.8125f, .625f, .0625f, .125f),
            new Vector4(.875f, .625f, .0625f, .125f), new Vector4(.9375f, .625f, .0625f, .125f)
        };

        private static readonly int RectId = Shader.PropertyToID("_Rect");
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int AccentId = Shader.PropertyToID("_Accent");
        private static readonly int RevealId = Shader.PropertyToID("_Reveal");
        private static readonly int ErodeId = Shader.PropertyToID("_Erode");
        private static readonly int InkifyId = Shader.PropertyToID("_Inkify");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int FocusId = Shader.PropertyToID("_Focus");
        private static readonly int PhaseId = Shader.PropertyToID("_Phase");
        private static readonly int ImpactId = Shader.PropertyToID("_Impact");

        private readonly List<Object> owned = new List<Object>(10);
        private readonly Material spriteMat, screenMat, dustMat;
        private readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
        private readonly Mesh quad, frame, chunk;
        private readonly PaperRingVFX paperRings;
        private Camera view;
        private int layer;
        private Vector3 player, playerVelocity;
        private bool havePlayer;
        private int lastFrame = -10;

        internal bool Ready => spriteMat != null;

        internal bool Busy =>
            outAge < OutSeconds || slashAge < SlashSeconds || launchAge < LaunchSeconds || trailFade < TrailFadeSeconds ||
            shockAge < ShockSeconds || AnyLive(tears) || AnyLive(stars) || AnyLive(shards) || AnyLive(dust)
            || (paperRings != null && paperRings.Busy);

        internal GrappleComicFX()
        {
            var atlas = Resources.Load<Texture2D>("Grapple/Comic/ComicFX");
            var spriteShader = Resources.Load<Shader>("Grapple/Comic/GrappleComic");
            if (atlas == null || spriteShader == null || !spriteShader.isSupported) return;
            spriteMat = Own(new Material(spriteShader) { name = "Grapple comic" });
            spriteMat.SetTexture("_MainTex", atlas);
            spriteMat.SetColor("_Ink", Ink);
            spriteMat.SetColor(FillId, Ivory);

            var screenShader = Resources.Load<Shader>("Grapple/Comic/GrappleComicScreen");
            if (screenShader != null && screenShader.isSupported)
            {
                screenMat = Own(new Material(screenShader) { name = "Grapple launch frame" });
                screenMat.SetColor("_Ink", Ink);
                screenMat.SetColor(FillId, Ivory);
                screenMat.SetColor(AccentId, Gold);
                screenMat.SetColor("_Hot", Vermilion);
            }
            var toon = Resources.Load<Shader>("VFX/GrappleRope");
            if (toon != null && toon.isSupported)
            {
                dustMat = Own(new Material(toon) { name = "Grapple landing dust" });
                dustMat.SetFloat("_Stripe", 0f);
                dustMat.SetColor("_Glow", Ink);
            }
            quad = Own(BuildQuad());
            frame = Own(BuildFrame());
            chunk = Own(BuildChunk());
            paperRings = new PaperRingVFX();
            if (!paperRings.Ready) { paperRings.Dispose(); paperRings = null; }
            trail = new Ribbon(TrailPoints, Own(new Mesh { name = "Launch trail" }));
            slash = new Ribbon(SlashPoints, Own(new Mesh { name = "Release slash" }));
            for (int i = 0; i < tears.Length; i++) tears[i].age = 9f;
            for (int i = 0; i < stars.Length; i++) stars[i].age = 9f;
            for (int i = 0; i < shards.Length; i++) shards[i].age = 9f;
            for (int i = 0; i < dust.Length; i++) dust[i].age = 9f;
            Active = true;
        }

        internal void Dispose()
        {
            paperRings?.Dispose();
            foreach (var o in owned) if (o != null) Object.Destroy(o);
            owned.Clear();
            Active = false;
        }

        private T Own<T>(T o) where T : Object
        {
            owned.Add(o);
            return o;
        }

        /// Called first every frame the rig draws. dt is unscaled (the swing runs in slow motion).
        internal void Begin(Camera camera, int renderLayer, Vector3 playerPosition, float dt)
        {
            view = camera;
            layer = renderLayer;
            // Only trust the delta between consecutive frames; after an idle gap start fresh.
            bool consecutive = havePlayer && Time.frameCount == lastFrame + 1;
            if (consecutive && dt > 0f)
                playerVelocity = Vector3.Lerp(playerVelocity, (playerPosition - player) / dt, .5f);
            else if (!consecutive) playerVelocity = Vector3.zero;
            player = playerPosition;
            havePlayer = true;
            lastFrame = Time.frameCount;
        }

        private Quaternion Face => view.transform.rotation;

        // ------------------------------------------------------------------ drawing helpers

        private RenderParams Params(Material material, Bounds bounds)
        {
            return new RenderParams(material)
            {
                camera = view,
                layer = layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                worldBounds = bounds,
                matProps = props
            };
        }

        private void Paint(Vector4 cell, Color accent, float reveal, float erode, float inkify, float alpha)
        {
            props.SetVector(RectId, cell);
            props.SetColor(FillId, Ivory);
            props.SetColor(AccentId, accent);
            props.SetFloat(RevealId, reveal);
            props.SetFloat(ErodeId, erode);
            props.SetFloat(InkifyId, Mathf.Clamp01(inkify));
            props.SetFloat(AlphaId, Mathf.Clamp01(alpha));
        }

        private void Sprite(Vector4 cell, Matrix4x4 m, Color accent, float reveal = 2f, float erode = -1f,
            float inkify = 0f, float alpha = 1f)
        {
            if (alpha <= .003f || reveal <= 0f || erode >= 1f) return;
            Paint(cell, accent, reveal, erode, inkify, alpha);
            Vector3 c = m.GetColumn(3);
            float size = ((Vector3)m.GetColumn(0)).magnitude + ((Vector3)m.GetColumn(1)).magnitude;
            Graphics.RenderMesh(Params(spriteMat, new Bounds(c, Vector3.one * (size + .5f))), quad, 0, m);
        }

        /// A quad stretched along a world direction and turned toward the lens around that axis.
        private Matrix4x4 Along(Vector3 center, Vector3 axis, float length, float height)
        {
            Vector3 toCam = view.transform.position - center;
            Vector3 side = Vector3.Cross(axis, toCam);
            if (side.sqrMagnitude < 1e-6f) side = view.transform.up;
            side.Normalize();
            Vector3 normal = Vector3.Cross(side, axis).normalized;
            return new Matrix4x4(axis * length, side * height, normal, new Vector4(center.x, center.y, center.z, 1f));
        }

        // ------------------------------------------------------------------ 1. anchor lock mark

        private const float OutSeconds = .12f;
        private int markIndex = -1;
        private float markAge, lockAge = 9f, glintAge = 9f, outAge = 9f;
        private bool markLatched, markPerfect;
        private Matrix4x4 lastMark, outMark;
        private Color outAccent;

        /// Draws the lock mark on the single anchor the player should take (the held one, else the next).
        internal void Anchor(SlowMoJumpingState jump, float dt)
        {
            int held = jump.AttachedPole;
            int index = held >= 0 ? held : jump.NextPole;
            if (index != markIndex) SwitchMark(index);
            if (index < 0) return;
            markAge += dt;
            bool latched = jump.HookLatched;
            bool perfect = latched && jump.InPerfectWindow;
            if (latched && !markLatched) lockAge = 0f;
            if (perfect && !markPerfect) glintAge = 0f;
            markLatched = latched;
            markPerfect = perfect;
            lockAge += dt;
            glintAge += dt;

            Vector3 socket = jump.Pole(index);
            float depth = Vector3.Dot(socket - view.transform.position, view.transform.forward);
            if (depth <= 0f) return;
            float size = Mathf.Clamp(depth * .041f, .82f, 2.4f) * 2.8f;
            float scale;
            if (latched)
            {
                // Strokes snap into the point, then spring back a touch smaller: the hook bit.
                float k = lockAge;
                scale = k < .06f ? Mathf.Lerp(.84f, .62f, k / .06f)
                    : .86f - .24f * Mathf.Exp(-(k - .06f) * 15f) * Mathf.Cos((k - .06f) * 32f);
                if (perfect) scale *= 1.08f;
            }
            else if (jump.SkyCast) scale = Mathf.Lerp(1f, .84f, jump.HookTravel);
            else scale = 1f + .035f * Mathf.Sin(Time.unscaledTime * 6.5f);

            Color accent = perfect ? Gold : Lime;
            float roll = (index * 53 % 40) - 20f;
            Vector3 center = socket - view.transform.forward * .52f;
            Quaternion rotation = Face * Quaternion.Euler(0f, 0f, roll);
            lastMark = Matrix4x4.TRS(center, rotation, Vector3.one * (size * scale));
            outAccent = accent;
            // A fast brush sweep draws the mark in (the order channel runs stroke by stroke).
            Sprite(LockCell, lastMark, accent, markAge / .15f * 1.05f);

            if (!perfect) return;
            float pop = glintAge < .08f ? glintAge / .08f * 1.3f : 1f + .1f * Mathf.Sin(Time.unscaledTime * 15f);
            Vector3 glintAt = center + rotation * new Vector3(.3f, .3f, -.05f) * size;
            Sprite(GlintCell, Matrix4x4.TRS(glintAt, Face * Quaternion.Euler(0f, 0f, 9f + 8f * Mathf.Sin(Time.unscaledTime * 4f)),
                Vector3.one * (size * .46f * pop)), Gold);
        }

        /// The rig stopped swinging: let the last mark flick away.
        internal void AnchorOff()
        {
            if (markIndex >= 0) SwitchMark(-1);
        }

        private void SwitchMark(int index)
        {
            if (markIndex >= 0 && markAge > .05f)
            {
                outMark = lastMark;
                outAge = 0f;
            }
            markIndex = index;
            markAge = 0f;
            markLatched = markPerfect = false;
            lockAge = glintAge = 9f;
        }

        // ------------------------------------------------------------------ 2. rope

        private const int SlashPoints = 12, TrailPoints = 14;
        private const float SlashSeconds = .26f;
        private float slashAge = 9f, perfectStamp = -9f;
        private bool slashGold;
        private readonly Vector3[] slashLine = new Vector3[SlashPoints];
        private Ribbon trail, slash;

        /// Shot speedlines while the hook flies, a few pressure ticks when the cable snaps taut.
        internal void Rope(Vector3[] pos, int count, bool latched, float travel, float waveAge, bool perfect)
        {
            Vector3 hand = pos[0], hook = pos[count - 1];
            Vector3 dir = hook - hand;
            float length = dir.magnitude;
            if (length < .6f) return;
            dir /= length;
            if (!latched)
            {
                // A window that slides along the lines from the wrist to the hook head.
                float reveal = travel * 2.3f, erode = travel * 1.9f - .85f;
                Vector3 mid = Vector3.Lerp(hand, hook, .55f);
                Vector3 side = Vector3.Cross(dir, view.transform.position - mid).normalized;
                float span = Mathf.Min(length * .8f, 5.5f);
                for (int s = -1; s <= 1; s += 2)
                    Sprite(SpeedCell, Along(mid + side * (.4f * s), dir, span, .5f * s), Lime, reveal, erode);
                return;
            }
            if (waveAge > .34f) return;
            for (int k = 0; k < 2; k++)
            {
                int i = Mathf.Clamp(Mathf.RoundToInt((count - 1) * (k == 0 ? .36f : .7f)), 1, count - 2);
                Vector3 tangent = (pos[i + 1] - pos[i - 1]).normalized;
                Vector3 side = Vector3.Cross(tangent, view.transform.position - pos[i]).normalized;
                float sign = k == 0 ? 1f : -1f;
                float age = waveAge - k * .04f;
                Sprite(TicksCell, Along(pos[i] + side * (.42f * sign), tangent, 1.05f, .52f * sign),
                    perfect ? Gold : Lime, age / .07f * 1.05f, (age - .16f) / .16f);
            }
        }

        /// The hook let go: leave a curved slash along the cable, bowed the way the rider is flying.
        internal void Release(Vector3[] pos, int count)
        {
            Vector3 drift = playerVelocity.sqrMagnitude > .01f ? playerVelocity.normalized : Vector3.forward;
            for (int i = 0; i < SlashPoints; i++)
            {
                float t = i / (SlashPoints - 1f);
                slashLine[i] = pos[Mathf.RoundToInt(t * (count - 1))] + drift * (Mathf.Sin(Mathf.PI * t) * .9f);
            }
            slashAge = 0f;
            slashGold = Time.unscaledTime - perfectStamp < .2f;
        }

        // ------------------------------------------------------------------ 3. Sky and Golden gates

        private struct Tear { public Vector3 point; public float age, scale, roll; public bool gold; }
        private readonly Tear[] tears = new Tear[4];
        private const float TearSeconds = .34f;

        /// A speed gate: V9 2D Paper-Cut diorama ring (falls back to legacy chevron banks if sheet is missing).
        internal void Gate(Vector3 p, bool gold, float fade, float scale, float turn = 0f, float closing = 0f)
        {
            if (fade <= .01f) return;
            if (paperRings != null)
            {
                paperRings.Draw(view, layer, p, gold, fade, scale, turn, closing);
                return;
            }
            float h = 5.2f * scale, w = h * .5f;
            float breathe = .06f * scale * Mathf.Sin(Time.unscaledTime * 7f + p.z * .3f);
            float off = 2.05f * scale + .36f * w + breathe;
            Vector4 cell = gold ? GoldGateCell : GateCell;
            Color accent = gold ? Gold : Lime;
            Quaternion face = Face;
            Vector3 right = face * Vector3.right;
            float reveal = fade * 1.15f;
            Sprite(cell, Matrix4x4.TRS(p - right * off, face, new Vector3(w, h, 1f)), accent, reveal, -1f, 0f, fade);
            Sprite(cell, Matrix4x4.TRS(p + right * off, face, new Vector3(-w, h, 1f)), accent, reveal, -1f, 0f, fade);
            if (gold)
            {
                Vector3 cap = p + face * new Vector3(off + .17f * w, h * .39f, -.1f);
                Sprite(GlintCell, Matrix4x4.TRS(cap, face * Quaternion.Euler(0f, 0f, Time.unscaledTime * 40f),
                    Vector3.one * (1.1f * scale)), Gold, 2f, -1f, 0f, fade);
            }
        }


        /// The rider crossed a gate: fires V8 Concept 1 WOW pass-through + runner slipstream wrap.
        internal void TearGate(Vector3 p, bool gold, float scale)
        {
            if (paperRings != null)
            {
                paperRings.Pass(p, gold, scale);
                return;
            }
            int slot = Oldest(tears);
            tears[slot] = new Tear { point = p, gold = gold, scale = scale, age = 0f, roll = Random.Range(14f, 26f) };
        }

        /// The rider flew past a gate without collecting it: fades the ring without grading the swing.
        internal void MissGate(Vector3 p, bool gold, float scale)
        {
            paperRings?.Miss(p, gold, scale);
        }

        private void DrawTears(float dt)
        {
            Quaternion face = Face;
            Vector3 right = face * Vector3.right, up = face * Vector3.up;
            for (int i = 0; i < tears.Length; i++)
            {
                ref Tear t = ref tears[i];
                if (t.age >= TearSeconds) continue;
                t.age += dt;
                float k = Mathf.Clamp01(t.age / TearSeconds);
                float ease = 1f - (1f - k) * (1f - k);
                float h = 5.2f * t.scale * (1f + .08f * ease), w = h * .5f;
                float off = 2.05f * t.scale + .36f * w + 2.6f * ease;
                Vector4 cell = t.gold ? GoldGateCell : GateCell;
                Color accent = t.gold ? Gold : Lime;
                float erode = k * 1.08f - .05f, inkify = k * 2.6f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 at = t.point + right * (off * s) - up * (.5f * ease) * (s < 0 ? 1f : .6f);
                    var rot = face * Quaternion.Euler(0f, 0f, -s * t.roll * ease * (s < 0 ? 1f : 1.3f));
                    Sprite(cell, Matrix4x4.TRS(at, rot, new Vector3(w * s, h, 1f)), accent, 2f, erode, inkify);
                }
            }
        }

        // ------------------------------------------------------------------ 4. Perfect star, Super Launch

        private struct Star { public Vector3 point; public float age, life, size, roll; public bool follow; }
        private readonly Star[] stars = new Star[3];
        private const float LaunchSeconds = .55f, TrailFadeSeconds = .3f;
        private float launchAge = 9f, trailFade = 9f, trailClock;
        private readonly Vector3[] trailLine = new Vector3[TrailPoints];
        private int trailCount;

        internal void Perfect(bool superLaunch)
        {
            perfectStamp = Time.unscaledTime;
            AddStar(Vector3.zero, superLaunch ? 5.2f : 1.9f, superLaunch ? .26f : .14f, true);   // small, so it does not cover him
            if (!superLaunch) return;
            launchAge = 0f;
            trailFade = 0f;
            trailCount = 0;
        }

        private void AddStar(Vector3 point, float size, float life, bool follow)
        {
            int slot = Oldest(stars);
            stars[slot] = new Star { point = point, size = size, life = life, follow = follow, age = 0f,
                roll = Random.Range(-28f, 28f) };
        }

        private void DrawStars(float dt)
        {
            for (int i = 0; i < stars.Length; i++)
            {
                ref Star s = ref stars[i];
                if (s.age >= s.life) continue;
                s.age += dt;
                float k = Mathf.Clamp01(s.age / s.life);
                // Hit hard on the first frames, hold, then break apart from the core outward.
                float scale = k < .22f ? Mathf.Lerp(.55f, 1.14f, k / .22f) : Mathf.Lerp(1.14f, 1f, (k - .22f) / .78f);
                Vector3 at = (s.follow ? player + Vector3.up * .85f : s.point) - view.transform.forward * 1.2f;
                Sprite(StarCell, Matrix4x4.TRS(at, Face * Quaternion.Euler(0f, 0f, s.roll), Vector3.one * (s.size * scale)),
                    Gold, 2f, (k - .45f) / .55f * 1.05f);
            }
        }

        private void DrawLaunch(float dt, bool launching)
        {
            // Energy trail: a ribbon through the last positions, fed while the launch boost lasts.
            if (launching || launchAge < LaunchSeconds)
            {
                trailFade = 0f;
                trailClock += dt;
                Vector3 head = player + Vector3.up * .9f;
                if (trailCount == 0 || trailClock >= 1f / 50f)
                {
                    trailClock = 0f;
                    for (int i = Mathf.Min(trailCount, TrailPoints - 1); i > 0; i--) trailLine[i] = trailLine[i - 1];
                    trailCount = Mathf.Min(trailCount + 1, TrailPoints);
                }
                trailLine[0] = head;
            }
            else trailFade += dt;
            if (trailCount >= 3 && trailFade < TrailFadeSeconds)
            {
                // Head (u = 1) at the rider, dry tail behind; fade the tail toward the lens.
                trail.Build(trailLine, trailCount, view, .42f, true);
                Paint(RibbonCell, Lime, 2f, trailFade / TrailFadeSeconds * 1.05f, 0f, 1f);
                Graphics.RenderMesh(Params(spriteMat, trail.bounds), trail.mesh, 0, Matrix4x4.identity);
            }

            if (launchAge >= LaunchSeconds) return;
            launchAge += dt;
            if (screenMat == null) return;
            float k = launchAge / LaunchSeconds;
            Vector3 vp = view.WorldToViewportPoint(player + Vector3.up * .9f);
            props.SetVector(FocusId, new Vector4(vp.x * 2f - 1f, vp.y * 2f - 1f, 1f / Mathf.Max(.1f, view.aspect), 0f));
            props.SetFloat(PhaseId, launchAge * 2.4f);
            // One heavy impact frame, then the lines and dots thin out.
            props.SetFloat(ImpactId, launchAge < .05f ? 1f : Mathf.Clamp01(1f - (launchAge - .05f) / .07f));
            props.SetFloat(AlphaId, k < .55f ? 1f : 1f - (k - .55f) / .45f);
            var center = view.transform.position + view.transform.forward * 2f;
            Graphics.RenderMesh(Params(screenMat, new Bounds(center, Vector3.one * 8f)), frame, 0, Matrix4x4.identity);
        }

        // ------------------------------------------------------------------ 5. landing

        private const float ShockSeconds = .38f;
        private struct Bit { public Vector3 point, velocity; public float age, life, size, spin; public int look; }
        private readonly Bit[] shards = new Bit[10];
        private readonly Bit[] dust = new Bit[12];
        private float shockAge = 9f, shockRoll, shockSize;
        private bool shockGold;
        private Vector3 shockPoint;

        internal void Land(Vector3 roof, bool combo)
        {
            shockAge = 0f;
            shockGold = combo;
            shockRoll = Random.Range(0f, 360f);
            shockSize = combo ? 10.5f : 7.6f;
            shockPoint = new Vector3(roof.x, .12f, roof.z);
            Vector3 carry = new Vector3(0f, 0f, Mathf.Max(0f, playerVelocity.z));
            int count = combo ? 8 : 5;
            for (int n = 0; n < count; n++)
            {
                int slot = Oldest(shards);
                float side = Random.Range(-1f, 1f);
                shards[slot] = new Bit
                {
                    point = roof + new Vector3(side * .9f, .3f, Random.Range(-.4f, .8f)),
                    velocity = carry * .85f + Vector3.forward * Random.Range(2.5f, 7f) + Vector3.right * (side * Random.Range(3f, 7f))
                        + Vector3.up * Random.Range(3f, 6.5f),
                    age = 0f, life = Random.Range(.38f, .52f), size = Random.Range(.32f, .5f) * (combo ? 1.2f : 1f),
                    look = n % ShardCells.Length
                };
            }
            if (dustMat != null)
            {
                int puffs = combo ? 10 : 6;
                for (int n = 0; n < puffs; n++)
                {
                    int slot = Oldest(dust);
                    float a = (n + Random.value * .6f) / puffs * Mathf.PI * 2f;
                    Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    dust[slot] = new Bit
                    {
                        point = shockPoint + outward * 1.3f + Vector3.up * .25f,
                        velocity = carry * .5f + outward * Random.Range(3f, 6f) + Vector3.up * Random.Range(1.5f, 3.5f),
                        age = 0f, life = Random.Range(.42f, .6f), size = Random.Range(.22f, .42f) * (combo ? 1.25f : 1f),
                        spin = Random.Range(-540f, 540f), look = n
                    };
                }
            }
            if (combo) AddStar(roof + Vector3.up * .8f, 2.8f, .22f, false);
        }

        private void DrawLanding(float dt)
        {
            if (shockAge < ShockSeconds)
            {
                shockAge += dt;
                float k = Mathf.Clamp01(shockAge / ShockSeconds);
                float grow = 1f - Mathf.Pow(1f - k, 3f);
                // Brush ring painted fast onto the asphalt, then the fill drains and the ink breaks up.
                Sprite(ShockCell, Matrix4x4.TRS(shockPoint, Quaternion.Euler(90f, shockRoll, 0f),
                        Vector3.one * Mathf.Lerp(2.6f, shockSize, grow)), shockGold ? Gold : Lime,
                    k * 5f, (k - .4f) / .6f * 1.05f, (k - .45f) * 2.2f);
            }
            for (int i = 0; i < shards.Length; i++)
            {
                ref Bit b = ref shards[i];
                if (b.age >= b.life) continue;
                b.age += dt;
                b.velocity.y -= 18f * dt;
                b.point += b.velocity * dt;
                float k = b.age / b.life;
                Vector3 local = view.transform.InverseTransformDirection(b.velocity);
                float roll = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg - 90f;
                Sprite(ShardCells[b.look], Matrix4x4.TRS(b.point, Face * Quaternion.Euler(0f, 0f, roll),
                    new Vector3(b.size, b.size * 2f, 1f)), Ivory, 2f, (k - .35f) / .65f);
            }
            if (dustMat == null) return;
            for (int i = 0; i < dust.Length; i++)
            {
                ref Bit b = ref dust[i];
                if (b.age >= b.life) continue;
                b.age += dt;
                b.velocity.y -= 12f * dt;
                b.velocity *= 1f - 2.2f * dt;
                b.point += b.velocity * dt;
                if (b.point.y < .15f) { b.point.y = .15f; b.velocity.y = Mathf.Abs(b.velocity.y) * .25f; }
                float k = b.age / b.life;
                float size = b.size * (k < .15f ? k / .15f : 1f - (k - .15f) / .85f);
                if (size <= .01f) continue;
                props.Clear();
                props.SetColor(ColorId, Color.Lerp(Ivory, new Color(.62f, .64f, .7f), (b.look % 3) * .4f));
                var rot = Quaternion.Euler(b.look * 37f + b.spin * b.age, b.look * 71f, b.spin * .5f * b.age);
                Graphics.RenderMesh(Params(dustMat, new Bounds(b.point, Vector3.one * 2f)), chunk, 0,
                    Matrix4x4.TRS(b.point, rot, Vector3.one * size));
            }
            props.Clear();
        }

        // ------------------------------------------------------------------ per frame transients

        /// Everything that outlives the swing: tears, stars, slash, launch, landing, the outgoing mark.
        internal void Transient(float dt, bool launching)
        {
            if (!Ready || view == null) return;
            if (outAge < OutSeconds)
            {
                outAge += dt;
                float k = outAge / OutSeconds;
                Sprite(LockCell, outMark, outAccent, 2f, k * 1.05f, k * 2f);
            }
            if (slashAge < SlashSeconds)
            {
                slashAge += dt;
                Vector3 drift = playerVelocity * (.22f * dt);
                for (int i = 0; i < SlashPoints; i++) slashLine[i] += drift;
                slash.Build(slashLine, SlashPoints, view, .3f, false);
                Paint(RibbonCell, slashGold ? Gold : Lime, 2f, slashAge / SlashSeconds * 1.05f, slashAge / SlashSeconds, 1f);
                Graphics.RenderMesh(Params(spriteMat, slash.bounds), slash.mesh, 0, Matrix4x4.identity);
            }
            paperRings?.DrawGone(view, layer, dt, player + Vector3.up * .85f);
            DrawTears(dt);
            DrawLaunch(dt, launching);
            DrawStars(dt);
            DrawLanding(dt);
        }

        // ------------------------------------------------------------------ helpers

        private static bool AnyLive(Tear[] pool)
        {
            for (int i = 0; i < pool.Length; i++) if (pool[i].age < TearSeconds) return true;
            return false;
        }

        private static bool AnyLive(Star[] pool)
        {
            for (int i = 0; i < pool.Length; i++) if (pool[i].age < pool[i].life) return true;
            return false;
        }

        private static bool AnyLive(Bit[] pool)
        {
            for (int i = 0; i < pool.Length; i++) if (pool[i].age < pool[i].life) return true;
            return false;
        }

        private static int Oldest(Tear[] pool)
        {
            int best = 0;
            for (int i = 1; i < pool.Length; i++) if (pool[i].age > pool[best].age) best = i;
            return best;
        }

        private static int Oldest(Star[] pool)
        {
            int best = 0;
            for (int i = 1; i < pool.Length; i++) if (pool[i].age / pool[i].life > pool[best].age / pool[best].life) best = i;
            return best;
        }

        private static int Oldest(Bit[] pool)
        {
            int best = 0;
            for (int i = 1; i < pool.Length; i++) if (pool[i].age / pool[i].life > pool[best].age / pool[best].life) best = i;
            return best;
        }

        /// Camera-facing strip with fixed buffers; u runs along the line (0 dry tail, 1 solid head).
        private sealed class Ribbon
        {
            internal readonly Mesh mesh;
            internal Bounds bounds;
            private readonly Vector3[] vertices;
            private readonly Color32[] colors;
            private readonly int points;

            internal Ribbon(int count, Mesh target)
            {
                points = count;
                mesh = target;
                mesh.MarkDynamic();
                vertices = new Vector3[count * 2];
                colors = new Color32[count * 2];
                var uv = new Vector2[count * 2];
                var tris = new int[(count - 1) * 6];
                for (int i = 0; i < count; i++)
                {
                    float u = i / (count - 1f);
                    uv[i * 2] = new Vector2(u, 0f);
                    uv[i * 2 + 1] = new Vector2(u, 1f);
                }
                for (int i = 0, k = 0; i < count - 1; i++)
                {
                    int a = i * 2;
                    tris[k++] = a; tris[k++] = a + 2; tris[k++] = a + 1;
                    tris[k++] = a + 1; tris[k++] = a + 2; tris[k++] = a + 3;
                }
                mesh.vertices = vertices;
                mesh.colors32 = colors;
                mesh.uv = uv;
                mesh.triangles = tris;
            }

            /// headFirst: line[0] is the head (trail). Otherwise line[last] is the head (slash toward the hook).
            internal void Build(Vector3[] line, int used, Camera view, float width, bool headFirst)
            {
                Vector3 eye = view.transform.position;
                Vector3 min = line[0], max = line[0];
                for (int i = 0; i < points; i++)
                {
                    // Spread the used points over the whole strip so the texture never stretches oddly.
                    float u = i / (points - 1f);
                    float f = (headFirst ? 1f - u : u) * (used - 1);
                    int j = Mathf.Min(Mathf.FloorToInt(f), used - 2);
                    Vector3 p = Vector3.Lerp(line[j], line[j + 1], f - j);
                    Vector3 tangent = line[j + 1] - line[j];
                    if (tangent.sqrMagnitude < 1e-6f) tangent = Vector3.forward;
                    Vector3 side = Vector3.Cross(tangent, eye - p);
                    side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.up;
                    // Blunt head, long tapering tail.
                    float w = width * Mathf.Sqrt(Mathf.Clamp01(u * 1.15f)) * (u > .9f ? Mathf.Lerp(1f, .55f, (u - .9f) / .1f) : 1f);
                    vertices[i * 2] = p + side * w;
                    vertices[i * 2 + 1] = p - side * w;
                    byte alpha = (byte)(255f * Mathf.Clamp01(.25f + u * 1.2f));
                    colors[i * 2] = colors[i * 2 + 1] = new Color32(255, 255, 255, alpha);
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                mesh.vertices = vertices;
                mesh.colors32 = colors;
                bounds = new Bounds((min + max) * .5f, max - min + Vector3.one * (width * 2f + .2f));
                mesh.bounds = bounds;
            }
        }

        private static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "Comic quad" };
            mesh.vertices = new[] { new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, -.5f, 0f), new Vector3(.5f, .5f, 0f), new Vector3(-.5f, .5f, 0f) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            mesh.colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// Hollow screen frame in clip space: only the border is shaded, the middle 65 x 60 % is never touched.
        private static Mesh BuildFrame()
        {
            const float ox = 1.02f, oy = 1.02f, ix = .65f, iy = .6f;
            var mesh = new Mesh { name = "Launch frame" };
            mesh.vertices = new[]
            {
                new Vector3(-ox, -oy, 0f), new Vector3(ox, -oy, 0f), new Vector3(ox, oy, 0f), new Vector3(-ox, oy, 0f),
                new Vector3(-ix, -iy, 0f), new Vector3(ix, -iy, 0f), new Vector3(ix, iy, 0f), new Vector3(-ix, iy, 0f)
            };
            mesh.triangles = new[] { 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e4f);
            return mesh;
        }

        /// A faceted, slightly lopsided rock for the low-poly dust.
        private static Mesh BuildChunk()
        {
            Vector3[] c =
            {
                new Vector3(0f, .62f, .05f), new Vector3(.55f, .05f, .1f), new Vector3(-.1f, 0f, .6f),
                new Vector3(-.6f, .1f, -.05f), new Vector3(.05f, -.05f, -.55f), new Vector3(.1f, -.5f, 0f)
            };
            int[] faces = { 0,2,1, 0,3,2, 0,4,3, 0,1,4, 5,1,2, 5,2,3, 5,3,4, 5,4,1 };
            var v = new Vector3[faces.Length];
            var t = new int[faces.Length];
            var col = new Color32[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                v[i] = c[faces[i]];
                t[i] = i;
                col[i] = new Color32(255, 255, 255, 255);
            }
            var mesh = new Mesh { name = "Landing dust chunk", vertices = v, triangles = t, colors32 = col };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
