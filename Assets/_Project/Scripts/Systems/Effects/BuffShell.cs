using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HijackHighway.Systems.Effects
{
    /// Shows the player's buffs on the car itself: a shield bubble per guard hit (it pops when a hit is
    /// absorbed) and a flame shell during Fever that blinks in its last two seconds.
    /// One shared procedural sphere, four materials, drawn with RenderMesh: no GameObjects and no
    /// per-frame allocation. At most three extra draw calls, only while a buff is active.
    internal sealed class BuffShell : System.IDisposable
    {
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int PopId = Shader.PropertyToID("_Pop");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int FlameId = Shader.PropertyToID("_Flame");
        private const float PopSeconds = .35f;
        private const float WarnSeconds = 2f;
        private const bool ShowShield = false;

        private readonly Mesh mesh;
        private readonly Material outer, inner, burst, flame;
        private BaseVehicle owner;
        private int version = -1, lastHits;
        private float shieldFade, flameFade, popAge = PopSeconds;
        private Vector3 size, offset, smoothCenter;

        internal BuffShell()
        {
            var shader = Resources.Load<Shader>("VFX/BuffShell");
            if (shader == null || !shader.isSupported) return;
            mesh = BuildSphere(18, 12);
            var cyan = new Color(.35f, .9f, 1f, 1f);
            outer = Make(shader, cyan, 0f, "Buff shield");
            inner = Make(shader, new Color(.55f, 1f, .8f, 1f), 0f, "Buff shield inner");
            burst = Make(shader, cyan, 0f, "Buff shield pop");
            flame = Make(shader, new Color(1f, .6f, .15f, 1f), 1f, "Buff fever");
        }

        private static Material Make(Shader shader, Color tint, float flameMode, string name)
        {
            var m = new Material(shader) { name = name, renderQueue = (int)RenderQueue.Transparent + 5 };
            m.SetColor(TintId, tint);
            m.SetFloat(FlameId, flameMode);
            return m;
        }

        internal void Draw(BaseVehicle car, Bounds bounds, bool fever, float dt, Camera view)
        {
            if (mesh == null || car == null) return;
            int hits = car.GuardHits;
            if (car != owner || car.SpawnVersion != version)
            {
                owner = car;
                version = car.SpawnVersion;
                lastHits = hits;
                shieldFade = flameFade = 0f;
                popAge = PopSeconds;
                // Measure once per car. Per-frame collider bounds wobble with body roll and bounce.
                size = bounds.size + new Vector3(.5f, .45f, .6f);
                size.x = Mathf.Clamp(size.x, 2.2f, 4f);
                size.y = Mathf.Clamp(size.y, 1.8f, 4f);
                size.z = Mathf.Clamp(size.z, 3.8f, 10f);
                offset = bounds.center - car.transform.position;
                offset.x = 0f;
                smoothCenter = car.transform.position + offset;
            }

            // Follow the car's root, ignoring its vertical bob, and smooth what remains.
            Vector3 target = car.transform.position + offset;
            target.y = offset.y + Mathf.Max(0f, car.transform.position.y);
            smoothCenter = Vector3.Lerp(smoothCenter, target, 1f - Mathf.Exp(-30f * dt));
            smoothCenter.z = target.z;
            Vector3 center = smoothCenter;
            Quaternion yaw = Quaternion.identity;
            var shell = Matrix4x4.TRS(center, yaw, size);

            // A lost guard hit pops the outer layer, even if that was the last one.
            if (hits < lastHits && !fever && ShowShield) popAge = 0f;
            lastHits = hits;

            var rp = new RenderParams(outer)
            {
                camera = view,
                layer = car.gameObject.layer,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off,
                worldBounds = new Bounds(center, size * 1.4f)
            };

            // Shield bubble removed by request; the ground guard ring still shows shields.
            bool shield = false;
            shieldFade = Mathf.MoveTowards(shieldFade, shield ? 1f : 0f, dt * 7f);
            if (shieldFade > .001f)
            {
                outer.SetFloat(AlphaId, shieldFade);
                outer.SetFloat(PopId, 0f);
                Graphics.RenderMesh(rp, mesh, 0, shell);
                if (hits >= 2)
                {
                    inner.SetFloat(AlphaId, shieldFade * .7f);
                    inner.SetFloat(PopId, 0f);
                    rp.material = inner;
                    Graphics.RenderMesh(rp, mesh, 0, Matrix4x4.TRS(center, yaw, size * .86f));
                }
            }

            if (popAge < PopSeconds)
            {
                popAge += dt;
                burst.SetFloat(AlphaId, 1f);
                burst.SetFloat(PopId, Mathf.Clamp01(popAge / PopSeconds));
                rp.material = burst;
                Graphics.RenderMesh(rp, mesh, 0, shell);
            }

            float timer = CasualUpgradeHelper.ActiveFeverPowerupTimer;
            flameFade = Mathf.MoveTowards(flameFade, fever ? 1f : 0f, dt * 6f);
            if (flameFade > .001f)
            {
                float alpha = flameFade;
                if (fever && timer < WarnSeconds)
                {
                    // Blink faster as Fever runs out.
                    float rate = Mathf.Lerp(16f, 6f, timer / WarnSeconds);
                    alpha *= Mathf.Sin(UnityEngine.Time.time * rate) > 0f ? 1f : .25f;
                }
                flame.SetFloat(AlphaId, alpha);
                rp.material = flame;
                Graphics.RenderMesh(rp, mesh, 0, Matrix4x4.TRS(center, yaw, size * 1.05f));
            }
        }

        private static Mesh BuildSphere(int segments, int rings)
        {
            int count = (segments + 1) * (rings + 1);
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var indices = new int[segments * rings * 6];
            int v = 0;
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                float y = Mathf.Cos(phi), ring = Mathf.Sin(phi);
                for (int s = 0; s <= segments; s++)
                {
                    float theta = 2f * Mathf.PI * s / segments;
                    var n = new Vector3(ring * Mathf.Cos(theta), y, ring * Mathf.Sin(theta));
                    normals[v] = n;
                    vertices[v++] = n * .5f;
                }
            }
            int i = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * (segments + 1) + s, b = a + segments + 1;
                    indices[i++] = a; indices[i++] = a + 1; indices[i++] = b;
                    indices[i++] = a + 1; indices[i++] = b + 1; indices[i++] = b;
                }
            }
            var mesh = new Mesh { name = "Buff shell" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = indices;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        public void Dispose()
        {
            if (mesh != null) Object.Destroy(mesh);
            if (outer != null) Object.Destroy(outer);
            if (inner != null) Object.Destroy(inner);
            if (burst != null) Object.Destroy(burst);
            if (flame != null) Object.Destroy(flame);
        }
    }
}
