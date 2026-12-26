using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Player
{
    /// Green Hook hybrid VFX:
    /// - Waiting / transforming ring: sculpted 3D airfoil mesh (Resources/Grapple/AeroRing/AeroRing_Core.bytes)
    ///   with SkyfangInk-style inverted-hull ink outline, sleek orbiting wind-arcs, and 4-Beat Crown Ignition
    ///   Sky -> Gold transformation (12h star -> twin 3D-bulge gold waves + riding sparks -> 6h clash + gold halo).
    /// - Pass-through & runner-attached slipstream: verbatim 2D Paper-Cut flipbook using existing Unity sheets
    ///   (Resources/Grapple/PaperRing/SkyPaperRing.png & GoldPaperRing.png Rows 1..6 + PaperRingFlipbook.shader):
    ///   Rows 1-2 frontal impact cut + Mach-Cone, Rows 3-5 crossed longitudinal wake, Row 6 runner wrap R0 + boost R1..R3.
    internal sealed class PaperRingVFX
    {
        private const string PaperFolder = "Grapple/PaperRing/";
        private const string AeroFolder = "Grapple/AeroRing/";
        private const float Reach = 9f;
        private const float RingFitScale = 1.04f;
        private const float PaperRadius = 3.25f;
        private const float MissSeconds = .26f;
        private const float Lean = 26f, LeanClosed = 36f;

        // Exact non-linear anime beat timing matching the verified V9 2D PaperRing slipstream (+0.55s end-tail = 0.720s total).
        private static readonly float[] KfTimes =
        {
            0.000f, 0.032f, 0.068f, 0.115f, 0.170f,
            0.2195f, 0.2855f, 0.3625f, 0.4505f, 0.5385f, 0.6320f, 0.7200f
        };

        private static readonly int InkId = Shader.PropertyToID("_Ink");
        private static readonly int CullId = Shader.PropertyToID("_Cull");
        private static readonly int ClockId = Shader.PropertyToID("_Clock");
        private static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");
        private static readonly int GoldProgId = Shader.PropertyToID("_GoldProg");
        private static readonly int WavePosId = Shader.PropertyToID("_WavePos");
        private static readonly int WaveAmpId = Shader.PropertyToID("_WaveAmp");
        private static readonly int InkWidthId = Shader.PropertyToID("_InkWidth");
        private static readonly int InkPushId = Shader.PropertyToID("_InkPush");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int DimId = Shader.PropertyToID("_Dim");
        private static readonly int ScrollId = Shader.PropertyToID("_Scroll");
        private static readonly int TileId = Shader.PropertyToID("_Tile");
        private static readonly int ErodeId = Shader.PropertyToID("_Erode");
        private static readonly int GoldMixId = Shader.PropertyToID("_GoldMix");
        private static readonly int WrapUId = Shader.PropertyToID("_WrapU");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int RectId = Shader.PropertyToID("_Rect");
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        private static readonly Color StarCrownColor = new Color(1.00f, 0.97f, 0.74f, 1f);
        private static readonly Color StarWaveColor = new Color(1.00f, 0.94f, 0.48f, 1f);
        private static readonly Color StarClashColor = new Color(1.00f, 0.98f, 0.82f, 1f);
        private static readonly Color StarGlintColor = new Color(1.00f, 0.94f, 0.56f, 1f);

        private struct Gone { public Vector3 point; public float age, scale; public bool gold, missed; }

        private readonly List<Object> owned = new List<Object>(14);
        private readonly Material celMat, inkMat, ribbonMat, starMat, skyPaperMat, goldPaperMat;
        private readonly Mesh ringMesh, windArcsMesh, shockMesh, starMesh;
        private readonly CardBatch skyBatch, goldBatch;
        private readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
        private readonly Gone[] gone = new Gone[8];

        internal bool Ready => celMat != null && ringMesh != null && skyPaperMat != null && goldPaperMat != null;

        internal bool Busy
        {
            get
            {
                float maxLife = KfTimes[KfTimes.Length - 1];
                for (int i = 0; i < gone.Length; i++)
                    if (gone[i].age < (gone[i].missed ? MissSeconds : maxLife)) return true;
                return false;
            }
        }

        internal PaperRingVFX()
        {
            for (int i = 0; i < gone.Length; i++) gone[i].age = 9f;

            var ringShader = Resources.Load<Shader>(AeroFolder + "AeroRingCel");
            var ribbonShader = Resources.Load<Shader>(AeroFolder + "AeroRingRibbon");
            var starShader = Resources.Load<Shader>(AeroFolder + "AeroStarFlare");
            var flowTex = Resources.Load<Texture2D>(AeroFolder + "AeroVFX_FlowErode");
            var ringBytes = Resources.Load<TextAsset>(AeroFolder + "AeroRing_Core");

            var paperShader = Resources.Load<Shader>(PaperFolder + "PaperRingFlipbook");
            var skyTex = Resources.Load<Texture2D>(PaperFolder + "SkyPaperRing");
            var goldTex = Resources.Load<Texture2D>(PaperFolder + "GoldPaperRing");

            if (ringShader == null || !ringShader.isSupported || flowTex == null || ringBytes == null ||
                paperShader == null || !paperShader.isSupported || skyTex == null || goldTex == null)
                return;

            ringMesh = Own(LoadAeroRingMesh(ringBytes.bytes));
            if (ringMesh == null) return;

            celMat = Own(new Material(ringShader) { name = "Aero ring cel" });
            celMat.SetTexture("_FlowTex", flowTex);
            celMat.SetFloat(InkId, 0f);
            celMat.SetFloat(CullId, (float)CullMode.Back);

            inkMat = Own(new Material(ringShader) { name = "Aero ring ink" });
            inkMat.SetTexture("_FlowTex", flowTex);
            inkMat.SetFloat(InkId, 1f);
            inkMat.SetFloat(CullId, (float)CullMode.Front);

            if (ribbonShader != null && ribbonShader.isSupported)
            {
                ribbonMat = Own(new Material(ribbonShader) { name = "Aero ring ribbon" });
                ribbonMat.SetTexture("_FlowTex", flowTex);
                windArcsMesh = Own(BuildWindArcs());
                shockMesh = Own(BuildShockHalo());
            }

            if (starShader != null && starShader.isSupported)
            {
                starMat = Own(new Material(starShader) { name = "Aero ring star" });
                starMesh = Own(BuildStarFlare());
            }

            skyPaperMat = Own(new Material(paperShader) { name = "Sky paper pass-through" });
            skyPaperMat.SetTexture("_MainTex", skyTex);
            skyPaperMat.SetVector(RectId, new Vector4(0f, 0f, 1f, 1f));
            skyPaperMat.SetColor(TintId, Color.white);

            goldPaperMat = Own(new Material(paperShader) { name = "Gold paper pass-through" });
            goldPaperMat.SetTexture("_MainTex", goldTex);
            goldPaperMat.SetVector(RectId, new Vector4(0f, 0f, 1f, 1f));
            goldPaperMat.SetColor(TintId, Color.white);

            skyBatch = new CardBatch(Own(new Mesh { name = "Sky paper slipstream" }));
            goldBatch = new CardBatch(Own(new Mesh { name = "Gold paper slipstream" }));
        }

        internal void Dispose()
        {
            foreach (var o in owned) if (o != null) Object.Destroy(o);
            owned.Clear();
        }

        private T Own<T>(T o) where T : Object
        {
            if (o != null) owned.Add(o);
            return o;
        }

        /// How closed the ring is around a rider this far in front of it, 0 to 1.
        internal static float Closing(float ahead) => Mathf.Clamp01(1f - ahead / Reach);

        /// turn: 0..0.70 while cue sweeps Sky->Gold, 0.70..1.00 during Beat 3 Lock-In; gold=true with turn<=0 means already Gold Mythic.
        internal void Draw(Camera view, int layer, Vector3 center, bool gold, float fade, float scale, float turn, float closing)
        {
            if (!Ready || view == null || fade <= .01f) return;

            float goldProg = gold ? (turn > .001f ? Mathf.Clamp01(turn) : 1f) : Mathf.Clamp01(turn);
            float clock = Time.unscaledTime;

            float surgeT = Mathf.Clamp01((goldProg - .04f) / .68f);
            float frontPos = Mathf.Lerp(-.08f, 1.14f, surgeT * surgeT * (1.8f - .8f * surgeT));
            float waveAmp = (goldProg > .02f && goldProg < .78f)
                ? Mathf.Sin(Mathf.Clamp01(goldProg / .78f) * Mathf.PI) * .24f : 0f;

            float lockBounce = 1f;
            if (goldProg >= .71f && goldProg < 1f)
            {
                float lk = (goldProg - .71f) / .29f;
                lockBounce = 1f + .13f * Mathf.Exp(-lk * 4.5f) * Mathf.Sin(lk * Mathf.PI * 2.2f);
            }

            float tight = closing * closing * (3f - 2f * closing);
            float approachScale = 1f + .06f * Mathf.Sin(closing * Mathf.PI) - .14f * tight * tight;
            float ringScale = RingFitScale * scale * lockBounce * approachScale;
            float leanDeg = Mathf.Lerp(Lean, LeanClosed, tight);
            Quaternion ringRot = Quaternion.Euler(leanDeg, 0f, 0f);
            Matrix4x4 ringMat = Matrix4x4.TRS(center, ringRot, Vector3.one * ringScale);
            float flowSpeed = .42f + closing * .85f + (goldProg > .70f ? .30f : 0f);

            RenderAeroRing(view, layer, center, ringMat, clock, flowSpeed, goldProg, frontPos, waveAmp, ringScale, fade, 0f);

            // 4-Beat Crown Ignition Stars & Golden Lock-In Equatorial Resonance Halo
            if (starMat != null && starMesh != null)
            {
                Vector3 RingPt(float lx, float ly) => center + ringRot * new Vector3(lx * ringScale, ly * ringScale, 0f);

                // Beat 1: 12 o'clock Crown Ignition Strike Star
                if (goldProg > .01f && goldProg < .26f)
                {
                    float k = (goldProg - .01f) / .25f;
                    DrawStar(view, layer, RingPt(0f, 2.55f), Mathf.Sin(k * Mathf.PI) * 1.35f * scale, k * 86f, StarCrownColor, fade);
                }
                // Beat 2: Twin Golden Spark Flares physically riding LEFT & RIGHT wave fronts (12h -> 6h)
                if (goldProg > .06f && goldProg < .74f && frontPos >= 0f && frontPos <= 1f)
                {
                    float theta = frontPos * Mathf.PI;
                    float rSp = 2.48f;
                    float sy = Mathf.Cos(theta) * rSp, sx = Mathf.Sin(theta) * rSp;
                    float spSz = (.94f + .18f * Mathf.Sin(clock * 34f)) * scale;
                    DrawStar(view, layer, RingPt(sx, sy), spSz, clock * 340f, StarWaveColor, fade);
                    DrawStar(view, layer, RingPt(-sx, sy), spSz, -clock * 340f, StarWaveColor, fade);
                }
                // Beat 3: 6 o'clock Collision Clash Star + Expanding Golden Equatorial Shock Halo
                if (goldProg >= .70f && goldProg < .99f)
                {
                    float lk = (goldProg - .70f) / .29f;
                    if (lk < .65f)
                        DrawStar(view, layer, RingPt(0f, -2.55f), Mathf.Sin((lk / .65f) * Mathf.PI) * 1.55f * scale, lk * 115f, StarClashColor, fade);

                    if (ribbonMat != null && shockMesh != null)
                    {
                        float resS = Mathf.Lerp(.98f, 1.48f, 1f - Mathf.Pow(1f - lk, 3f)) * ringScale;
                        Matrix4x4 resMat = Matrix4x4.TRS(center, ringRot * Quaternion.Euler(0f, 0f, lk * 80f), new Vector3(resS, resS, 1f));
                        DrawRibbon(view, layer, shockMesh, center, resMat, clock, 3f, 3f, Mathf.Lerp(.18f, .94f, lk * lk), 1f, fade, 1f);
                    }
                }
                // Beat 4: Prestige Orbiting Golden Diamond Glints once Golden Mythic
                if (goldProg >= .76f)
                {
                    float env = Mathf.Clamp01((goldProg - .76f) / .14f);
                    for (int g = 0; g < 3; g++)
                    {
                        float ga = clock * 1.8f + g * (Mathf.PI * 2f / 3f);
                        float pulse = (.30f + .22f * Mathf.Sin(clock * 7.5f + g * 2.1f)) * env * scale;
                        DrawStar(view, layer, RingPt(Mathf.Cos(ga) * 2.80f, Mathf.Sin(ga) * 2.80f), pulse, ga * Mathf.Rad2Deg, StarGlintColor, fade);
                    }
                }
            }

            // Sleek Orbiting Aero Wind-Arcs
            if (ribbonMat != null && windArcsMesh != null)
            {
                float ribGold = Mathf.SmoothStep(0f, 1f, (goldProg - .35f) / .42f);
                float spinDeg = clock * (68f + closing * 115f);
                Matrix4x4 ribMat = Matrix4x4.TRS(center, ringRot * Quaternion.Euler(0f, 0f, spinDeg), Vector3.one * ringScale);
                DrawRibbon(view, layer, windArcsMesh, center, ribMat, clock, 1.6f + closing * 2.2f, 1.6f, .18f, ribGold, fade, 0f);
            }
        }

        internal void Pass(Vector3 point, bool gold, float scale) => Add(new Gone { point = point, gold = gold, scale = scale });
        internal void Miss(Vector3 point, bool gold, float scale) => Add(new Gone { point = point, gold = gold, scale = scale, missed = true });

        private void Add(Gone item)
        {
            int slot = 0;
            for (int i = 1; i < gone.Length; i++) if (gone[i].age > gone[slot].age) slot = i;
            gone[slot] = item;
        }

        internal void DrawGone(Camera view, int layer, float dt, Vector3 runnerCenter)
        {
            if (!Ready || view == null) return;
            skyBatch.Clear();
            goldBatch.Clear();
            float maxLife = KfTimes[KfTimes.Length - 1];
            float clock = Time.unscaledTime;
            Vector3 camRight = view.transform.right;
            Vector3 camUp = view.transform.up;

            for (int i = 0; i < gone.Length; i++)
            {
                ref Gone g = ref gone[i];
                float limit = g.missed ? MissSeconds : maxLife;
                if (g.age >= limit) { g.age = 9f; continue; }
                float t = g.age;
                g.age += dt;

                if (g.missed)
                {
                    float k = t / MissSeconds;
                    float s = RingFitScale * g.scale * (1f - .28f * k);
                    Vector3 p = g.point + Vector3.down * (3f * k * k);
                    Matrix4x4 m = Matrix4x4.TRS(p, Quaternion.Euler(Lean, 0f, 0f), Vector3.one * s);
                    RenderAeroRing(view, layer, p, m, clock, .35f, g.gold ? 1f : 0f, -1f, 0f, s, 1f - k * k, k);
                    continue;
                }

                int kf = AgeToKf(t);
                if (kf < 0 || kf >= 11) continue;

                CardBatch batch = g.gold ? goldBatch : skyBatch;
                Vector3 o = g.point;
                float r = PaperRadius * g.scale;
                float goldBoost = g.gold ? 1.07f : 1f;

                // 1. Frontal 2D Paper Impact Cut + Paper Mach-Cone (Rows 1..2 of SkyPaperRing / GoldPaperRing)
                int frontKf = kf <= 3 ? kf : Mathf.Min(7, 3 + Mathf.FloorToInt((kf - 3) * .65f));
                if (frontKf < 7)
                {
                    int fCol = frontKf % 4;
                    int fRow = 1 + frontKf / 4;
                    float popScale = frontKf == 0 ? 1.12f : frontKf == 1 ? 1.22f : 1.26f + (frontKf - 2) * .03f;
                    float fZ = o.z + (frontKf == 0 ? .14f : .28f);
                    batch.AddTile(new Vector3(o.x, o.y, fZ), Vector3.right * (r * popScale), Vector3.up * (r * popScale), fCol, fRow);
                }
                if (kf >= 1 && kf <= 3)
                {
                    int mStep = kf - 1;
                    float mZ = o.z - .65f - mStep * .92f;
                    float mScale = (.86f + mStep * .19f) * goldBoost;
                    batch.AddTile(new Vector3(o.x, o.y, mZ), Vector3.right * (r * mScale), Vector3.up * (r * mScale), mStep + 1, 1);
                }

                // 2. Crossed Longitudinal 2D Paper-Cut Wake + Stepped End-Tail (Rows 3..5, F0..F10)
                int wCol = kf % 4;
                int wRow = 3 + kf / 4;
                float stepAge = KfTimes[kf];
                float uEnd = Mathf.Clamp01(stepAge / maxLife);
                float headZ = Mathf.Max(o.z - .15f, runnerCenter.z - .35f - 5.6f * Mathf.Pow(uEnd, .85f));
                float wakeLen = 5.4f * g.scale * (g.gold ? 1.08f : 1f) * (1f + (kf > 3 ? (kf - 3) * .03f : 0f));
                float halfLen = wakeLen * .5f;
                float midZ = headZ - halfLen;
                float wakeHalfW = 2.95f * g.scale * (g.gold ? 1.06f : 1f);
                Vector3 axisZ = new Vector3(0f, 0f, -halfLen);
                Vector3 axisYA = new Vector3(Mathf.Cos(.36f) * wakeHalfW, Mathf.Sin(.36f) * wakeHalfW, 0f);
                Vector3 axisYB = new Vector3(Mathf.Cos(-1.22f) * wakeHalfW, Mathf.Sin(-1.22f) * wakeHalfW, 0f);
                float wy = Mathf.Lerp(o.y, runnerCenter.y, .72f);
                Vector3 wakeCenter = new Vector3(runnerCenter.x, wy, midZ);
                batch.AddTile(wakeCenter, axisZ, axisYA, wCol, wRow);
                batch.AddTile(wakeCenter, axisZ, axisYB, wCol, wRow);

                // 3. Runner-Attached 2D Paper Slipstream Wrap & Boost Tail (Row 6: R0 wrap + R1..R3 boost ribbons!)
                if (kf <= 7)
                {
                    if (kf <= 1)
                    {
                        float sc = (kf == 0 ? 1.80f : 2.20f) * g.scale * (g.gold ? 1.08f : 1f);
                        batch.AddTile(runnerCenter + Vector3.forward * .06f, camRight * sc, camUp * sc, 0, 6);
                    }
                    if (kf >= 1)
                    {
                        int rCol = kf <= 3 ? 1 : kf <= 5 ? 2 : 3;
                        float boostLen = (kf <= 3 ? 4.2f : kf <= 5 ? 4.6f : 3.9f) * g.scale * (g.gold ? 1.12f : 1f);
                        float bHalfLen = boostLen * .5f;
                        float bHalfW = (kf <= 3 ? 1.52f : 1.40f) * g.scale * (g.gold ? 1.08f : 1f);
                        Vector3 bCenter = new Vector3(runnerCenter.x, runnerCenter.y, runnerCenter.z + .12f - bHalfLen);
                        Vector3 bAxisZ = new Vector3(0f, 0f, -bHalfLen);
                        batch.AddTile(bCenter, bAxisZ, new Vector3(Mathf.Cos(.28f) * bHalfW, Mathf.Sin(.28f) * bHalfW, 0f), rCol, 6);
                        batch.AddTile(bCenter, bAxisZ, new Vector3(Mathf.Cos(-1.25f) * bHalfW, Mathf.Sin(-1.25f) * bHalfW, 0f), rCol, 6);
                    }
                }
            }

            skyBatch.Flush(view, layer, skyPaperMat);
            goldBatch.Flush(view, layer, goldPaperMat);
        }

        private static int AgeToKf(float age)
        {
            if (age < 0f) return -1;
            if (age >= KfTimes[11]) return 12;
            for (int k = 10; k >= 0; k--) if (age >= KfTimes[k]) return k;
            return 0;
        }

        private void RenderAeroRing(Camera view, int layer, Vector3 center, Matrix4x4 matrix, float clock,
            float flowSpeed, float goldProg, float wavePos, float waveAmp, float ringScale, float alpha, float dim)
        {
            props.Clear();
            props.SetFloat(ClockId, clock);
            props.SetFloat(FlowSpeedId, flowSpeed);
            props.SetFloat(GoldProgId, goldProg);
            props.SetFloat(WavePosId, wavePos);
            props.SetFloat(WaveAmpId, waveAmp);
            props.SetFloat(InkWidthId, .070f * ringScale);
            props.SetFloat(InkPushId, .06f);
            props.SetFloat(AlphaId, alpha);
            props.SetFloat(DimId, dim);

            var bounds = new Bounds(center, Vector3.one * (8.5f * Mathf.Max(1f, ringScale)));
            var rpInk = MakeParams(inkMat, view, layer, bounds);
            Graphics.RenderMesh(rpInk, ringMesh, 0, matrix);
            var rpCel = MakeParams(celMat, view, layer, bounds);
            Graphics.RenderMesh(rpCel, ringMesh, 0, matrix);
        }

        private void DrawRibbon(Camera view, int layer, Mesh mesh, Vector3 center, Matrix4x4 matrix,
            float clock, float scroll, float tile, float erode, float goldMix, float alpha, float wrapU)
        {
            props.Clear();
            props.SetFloat(ClockId, clock);
            props.SetFloat(ScrollId, scroll);
            props.SetFloat(TileId, tile);
            props.SetFloat(ErodeId, erode);
            props.SetFloat(GoldMixId, goldMix);
            props.SetFloat(AlphaId, alpha);
            props.SetFloat(WrapUId, wrapU);
            Graphics.RenderMesh(MakeParams(ribbonMat, view, layer, new Bounds(center, Vector3.one * 12f)), mesh, 0, matrix);
        }

        private void DrawStar(Camera view, int layer, Vector3 worldPos, float size, float rollDeg, Color coreColor, float alpha)
        {
            if (size <= .03f || alpha <= .02f) return;
            Vector3 towardCam = (view.transform.position - worldPos).normalized;
            Vector3 p = worldPos + towardCam * .68f;
            Quaternion rot = view.transform.rotation * Quaternion.Euler(0f, 0f, rollDeg);
            props.Clear();
            props.SetColor(ColorId, coreColor);
            props.SetFloat(AlphaId, alpha);
            Graphics.RenderMesh(MakeParams(starMat, view, layer, new Bounds(p, Vector3.one * (size * 3f))),
                starMesh, 0, Matrix4x4.TRS(p, rot, Vector3.one * size));
        }

        private RenderParams MakeParams(Material mat, Camera view, int layer, Bounds bounds)
        {
            return new RenderParams(mat)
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

        private static Mesh LoadAeroRingMesh(byte[] data)
        {
            if (data == null || data.Length < 12) return null;
            if (data[0] != (byte)'A' || data[1] != (byte)'R' || data[2] != (byte)'N' || data[3] != (byte)'G') return null;
            int vertCount = System.BitConverter.ToInt32(data, 4);
            int indexCount = System.BitConverter.ToInt32(data, 8);
            if (vertCount <= 0 || indexCount <= 0 || data.Length < 12 + vertCount * 32 + indexCount * 2) return null;

            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            int off = 12;
            for (int i = 0; i < vertCount; i++)
            {
                verts[i] = new Vector3(
                    System.BitConverter.ToSingle(data, off),
                    System.BitConverter.ToSingle(data, off + 4),
                    System.BitConverter.ToSingle(data, off + 8));
                norms[i] = new Vector3(
                    System.BitConverter.ToSingle(data, off + 12),
                    System.BitConverter.ToSingle(data, off + 16),
                    System.BitConverter.ToSingle(data, off + 20));
                uvs[i] = new Vector2(
                    System.BitConverter.ToSingle(data, off + 24),
                    System.BitConverter.ToSingle(data, off + 28));
                off += 32;
            }
            var tris = new int[indexCount];
            for (int i = 0; i < indexCount; i++)
            {
                tris[i] = System.BitConverter.ToUInt16(data, off);
                off += 2;
            }

            var mesh = new Mesh { name = "AeroRing Core" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static Mesh BuildWindArcs()
        {
            const int segs = 28;
            var verts = new List<Vector3>(2 * (segs + 1) * 2);
            var uvs = new List<Vector2>(2 * (segs + 1) * 2);
            var tris = new List<int>(2 * segs * 6);
            for (int arc = 0; arc < 2; arc++)
            {
                float aStart = arc * Mathf.PI + .15f, aSpan = 1.45f;
                float zOff = arc == 0 ? -.26f : .24f, rBase = 2.86f;
                int baseV = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float a = aStart + aSpan * u;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float r = rBase + .14f * Mathf.Sin(u * Mathf.PI);
                    float hw = .16f * Mathf.Sin(u * Mathf.PI);
                    float zz = zOff + .22f * Mathf.Sin(u * Mathf.PI * 2f);
                    verts.Add(new Vector3(ca * (r - hw), sa * (r - hw), zz));
                    verts.Add(new Vector3(ca * (r + hw), sa * (r + hw), zz));
                    uvs.Add(new Vector2(u, 0f));
                    uvs.Add(new Vector2(u, 1f));
                }
                for (int i = 0; i < segs; i++)
                {
                    int v = baseV + i * 2;
                    tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
                    tris.Add(v); tris.Add(v + 3); tris.Add(v + 1);
                }
            }
            var mesh = new Mesh { name = "AeroRing Wind Arcs" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static Mesh BuildShockHalo()
        {
            const int segs = 44;
            const float rIn = 2.34f, rOut = 2.72f;
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts[i * 2] = new Vector3(ca * rIn, sa * rIn, 0f);
                verts[i * 2 + 1] = new Vector3(ca * rOut, sa * rOut, 0f);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }
            int k = 0;
            for (int i = 0; i < segs; i++)
            {
                int v = i * 2;
                tris[k++] = v; tris[k++] = v + 2; tris[k++] = v + 3;
                tris[k++] = v; tris[k++] = v + 3; tris[k++] = v + 1;
            }
            var mesh = new Mesh { name = "AeroRing Shock Halo" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// Single-draw-call 4-point anime star flare (outer ink silhouette + inner core packed by vertex color r = 0 / 1).
        private static Mesh BuildStarFlare()
        {
            var verts = new List<Vector3>(18);
            var cols = new List<Color32>(18);
            var tris = new List<int>(48);
            void AddLayer(float scale, float z, byte layerFlag)
            {
                int centerIdx = verts.Count;
                var c = new Color32(layerFlag, layerFlag, layerFlag, 255);
                verts.Add(new Vector3(0f, 0f, z));
                cols.Add(c);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * .25f;
                    float r = ((i & 1) == 0 ? 1f : .18f) * scale;
                    verts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z));
                    cols.Add(c);
                }
                for (int i = 0; i < 8; i++)
                {
                    int a = centerIdx + 1 + i;
                    int b = centerIdx + 1 + ((i + 1) & 7);
                    tris.Add(centerIdx); tris.Add(a); tris.Add(b);
                }
            }
            AddLayer(1.24f, .02f, 0);
            AddLayer(1.00f, 0f, 255);
            var mesh = new Mesh { name = "AeroRing Star Flare" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// Pre-allocated per-frame quad batcher for 2D PaperRing pass-through & runner-attached slipstream cards.
        private sealed class CardBatch
        {
            private readonly Mesh mesh;
            private readonly List<Vector3> verts = new List<Vector3>(64);
            private readonly List<Vector2> uvs = new List<Vector2>(64);
            private readonly List<int> tris = new List<int>(96);
            private Vector3 min, max;

            internal CardBatch(Mesh target)
            {
                mesh = target;
                mesh.MarkDynamic();
            }

            internal void Clear()
            {
                verts.Clear();
                uvs.Clear();
                tris.Clear();
            }

            internal void AddTile(Vector3 center, Vector3 axisX, Vector3 axisY, int colIdx, int rowIdx)
            {
                const float eps = .0018f;
                float u0 = colIdx * .25f + eps, u1 = (colIdx + 1) * .25f - eps;
                // Unity Texture2D v=1 is top row (rowIdx=0), v=0 is bottom row (rowIdx=6).
                float vBot = (6 - rowIdx) / 7f + eps;
                float vTop = (7 - rowIdx) / 7f - eps;

                Vector3 tl = center - axisX + axisY;
                Vector3 tr = center + axisX + axisY;
                Vector3 br = center + axisX - axisY;
                Vector3 bl = center - axisX - axisY;

                int i = verts.Count;
                if (i == 0) { min = max = tl; }
                Expand(tl); Expand(tr); Expand(br); Expand(bl);

                verts.Add(tl); verts.Add(tr); verts.Add(br); verts.Add(bl);
                uvs.Add(new Vector2(u0, vTop));
                uvs.Add(new Vector2(u1, vTop));
                uvs.Add(new Vector2(u1, vBot));
                uvs.Add(new Vector2(u0, vBot));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            private void Expand(Vector3 p)
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }

            internal void Flush(Camera view, int layer, Material mat)
            {
                if (verts.Count == 0 || mat == null) return;
                mesh.Clear(false);
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                var bounds = new Bounds((min + max) * .5f, max - min + Vector3.one);
                mesh.bounds = bounds;
                Graphics.RenderMesh(new RenderParams(mat)
                {
                    camera = view,
                    layer = layer,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = false,
                    lightProbeUsage = LightProbeUsage.Off,
                    reflectionProbeUsage = ReflectionProbeUsage.Off,
                    worldBounds = bounds
                }, mesh, 0, Matrix4x4.identity);
            }
        }
    }
}