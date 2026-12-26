using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Systems.Audio;
using UnityEngine;

namespace HijackHighway.UI
{
    /// A rider plays innocent in the lobby: a siren, he runs back to the car behind him and was only ever washing it.
    /// The clip is <rider>_LobbyCarWash (Graffiti Kid had it first), runs included; this adds the mark over his head, the rag, the police car with its
    /// lights and siren, the steps a car of another shape asks for, and the real height of that car under his hand.
    internal sealed class GraffitiWash
    {
        internal const string Take = "_LobbyCarWash";
        internal string Clip { get; }
        private const float ClipHeight = .908f;                 // where the clip has its bonnet, in lobby metres

        // The flat spot he wipes on every car, for a car of the length GarageStage.Fit gives it in the lobby:
        // how far ahead of the middle, how far out the side is there, how high the metal is.
        // A car that is not listed (the fire truck is too tall) keeps its usual place and he keeps his other acts.
        private static readonly Dictionary<string, Vector3> Spots = new Dictionary<string, Vector3>
        {
            { "Taxi_Vehicle", new Vector3(1.5f, 1f, 1.1f) }, { "PoliceCar_Vehicle", new Vector3(1.5f, 1f, 1.1f) },
            { "SportsBolid_Vehicle", new Vector3(1.4f, .92f, .92f) }, { "Map_BeachRoadster", new Vector3(1.4f, .92f, .92f) },
            { "Map_StreetMuscle", new Vector3(1.4f, .92f, .94f) }, { "Map_StripeRacer", new Vector3(1.4f, .92f, .94f) },
            { "VipLimo_Vehicle", new Vector3(0f, .45f, .92f) }, { "BattleTank_Vehicle", new Vector3(1.65f, 1f, 1.16f) },
            { "IceCreamTruck_Vehicle", new Vector3(2f, .88f, 1.19f) }, { "Steamroller_Vehicle", new Vector3(1.1f, 1.38f, 1.12f) },
            { "Map_DuneBuggy", new Vector3(1.1f, 1.16f, .94f) }, { "Map_RamenTruck", new Vector3(1.75f, .85f, 1.22f) },
            { "Map_Snowcat", new Vector3(0f, 1.21f, 1f) }, { "Map_CargoHauler", new Vector3(1.9f, .49f, 1.12f) },
        };

        internal static bool Fits(string car) => car != null && Spots.ContainsKey(car);

        // The spot the runs of the clip lead to, on a car parked where LobbyStreet parks it.
        private const float ClipAhead = 1.4f, ClipSide = .95f;
        private readonly Vector3 further;

        /// How far he is off his usual stand, on top of what the clip moves him, to reach the spot on this car.
        internal Vector3 Shift { get; private set; }

        /// The floor below him.
        internal Vector3 Under { get; private set; }

        private readonly Transform hips, upper, lower, hand, knuckle;
        private readonly float palmAt = .8f;                    // the middle of the palm, from the wrist to that bone
        private readonly GameObject rag;
        private readonly NoticeMark mark;
        private readonly Mesh cloth;
        private readonly Material paint;
        private readonly List<(Material material, Color own)> lit = new List<(Material, Color)>();
        private readonly float height;
        // The police car comes in at the left of the picture, crosses where he stood before and leaves at the right.
        // It is on his old stand at Level: he salutes it while it comes, and looks after it once it is past.
        private const float Level = 4.95f, Speed = 7.2f, Across = 35f;
        private static readonly Vector3 Crossing = new Vector3(.5f, 0f, -.16f);
        private readonly GameObject patrol;
        private readonly List<Transform> wheels = new List<Transform>();
        private readonly List<(Material material, Color own, bool red)> flashers = new List<(Material, Color, bool)>();
        private static AudioClip siren;
        private bool heard;

        internal static GraffitiWash Create(string clip, GameObject actor, GameObject car, string name, GameObject patrol, int layer)
        {
            var rig = actor.GetComponentInChildren<Animator>();
            return Fits(name) && rig && rig.isHuman && rig.GetBoneTransform(HumanBodyBones.LeftHand)
                ? new GraffitiWash(clip, rig, actor, car, Spots[name], patrol, layer) : null;
        }

        private GraffitiWash(string clip, Animator rig, GameObject actor, GameObject car, Vector3 spot, GameObject patrol, int layer)
        {
            Clip = clip;
            height = spot.z;
            further = Quaternion.Euler(0f, LobbyStreet.Parked, 0f) * new Vector3(spot.y - ClipSide, 0f, spot.x - ClipAhead);
            this.patrol = patrol;
            if (patrol)
            {
                foreach (var part in patrol.GetComponentsInChildren<Transform>(true))
                    if (part.name.ToLowerInvariant().Contains("wheel")) wheels.Add(part);
                foreach (var renderer in patrol.GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials)
                        if (material && material.name.StartsWith("Stage ") && material.name.Contains("siren") && !flashers.Exists(f => f.material == material))
                            flashers.Add((material, material.GetColor("_BaseColor"), material.name.Contains("red")));
            }
            hips = rig.GetBoneTransform(HumanBodyBones.Hips);
            mark = new NoticeMark(actor.transform.parent, rig.GetBoneTransform(HumanBodyBones.Head), layer);
            upper = rig.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lower = rig.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            hand = rig.GetBoneTransform(HumanBodyBones.LeftHand);
            knuckle = rig.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            if (!knuckle && hand.childCount > 0)                // the Street Thief has one bone for the whole hand, up to the finger tips
            {
                knuckle = hand.GetChild(0);
                palmAt = .42f;
            }
            foreach (var root in new[] { actor, car })
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials)
                        // Only the copies the stage made for itself, never a material of the project.
                        if (material && material.name.StartsWith("Stage ") && !lit.Exists(l => l.material == material))
                            lit.Add((material, material.GetColor("_BaseColor")));
            var shader = Resources.Load<Shader>("HighwayUI/Showroom");
            if (!shader || !shader.isSupported) return;
            paint = new Material(shader) { name = "Rag" };
            paint.SetFloat("_Part", 6f);
            paint.SetColor("_BaseColor", new Color(1f, .93f, .72f));
            cloth = Cloth();
            rag = new GameObject("Rag", typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
            rag.transform.SetParent(actor.transform.parent, false);
            rag.GetComponent<MeshFilter>().sharedMesh = cloth;
            var look = rag.GetComponent<MeshRenderer>();
            look.sharedMaterial = paint;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rag.SetActive(false);
        }

        // A small wrinkled square with a front and a back.
        private static Mesh Cloth()
        {
            const int n = 5;
            var points = new List<Vector3>();
            var tris = new List<int>();
            for (int side = 0; side < 2; side++)
                for (int z = 0; z < n; z++)
                    for (int x = 0; x < n; x++)
                        points.Add(new Vector3((x / (n - 1f) - .5f) * .36f + .012f * Mathf.Sin(z * 2.1f), .009f * Mathf.Sin(x * 2.3f + z * 1.7f), (z / (n - 1f) - .5f) * .32f + .012f * Mathf.Sin(x * 1.9f)));
            for (int z = 0; z < n - 1; z++)
                for (int x = 0; x < n - 1; x++)
                {
                    int a = z * n + x, b = a + 1, c = a + n, d = c + 1, back = n * n;
                    tris.AddRange(new[] { a, c, b, b, c, d, back + a, back + b, back + c, back + b, back + d, back + c });
                }
            var mesh = new Mesh { name = "Rag" };
            mesh.SetVertices(points);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static float Ramp(float t, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        /// After the pose of this frame: lifts or lowers the hand to the metal, then lays the rag under it.
        internal void Tick(string playing, float t, Vector3 stand, Quaternion view)
        {
            float floor = stand.y;
            bool on = playing == Clip;
            // Both runs of the clip take the difference with them.
            Shift = on ? further * (Ramp(t, 1.3f, 2.5f) * (1f - Ramp(t, 7.8f, 9.3f))) : Vector3.zero;
            float away = on ? Ramp(t, 1f, 1.3f) * (1f - Ramp(t, 9.3f, 9.8f)) : 0f;
            Under = Vector3.Lerp(stand, new Vector3(hips.position.x, floor, hips.position.z), away);
            mark.Tick(on, t, view);
            Pass(on, t, stand);
            Lights(on ? Ramp(t, 3.2f, 3.9f) * (1f - Ramp(t, 5.6f, 6.4f)) : 0f, t);
            float touch = on ? Ramp(t, 2.42f, 2.62f) * (1f - Ramp(t, 7.15f, 7.4f)) : 0f;
            if (touch > 0f) Bend(hand.position + Vector3.up * ((height - ClipHeight) * touch));
            if (!rag) return;
            bool shown = on && t > 1.55f && t < 7.62f;
            if (rag.activeSelf != shown) rag.SetActive(shown);
            if (!shown) return;
            var palm = knuckle ? Vector3.Lerp(hand.position, knuckle.position, palmAt) : hand.position;
            var flat = new Vector3(palm.x, floor + height + .014f, palm.z);
            var along = Vector3.ProjectOnPlane(palm - hand.position, Vector3.up);
            var lying = along.sqrMagnitude > .0001f ? Quaternion.LookRotation(along) : Quaternion.identity;
            rag.transform.SetPositionAndRotation(Vector3.Lerp(palm + Vector3.down * .1f, flat, touch),
                Quaternion.Slerp(lying * Quaternion.Euler(80f, 0f, 0f), lying, touch));
        }

        // Two bones and a hinge: the elbow keeps its side, the hand keeps its angle.
        private void Bend(Vector3 target)
        {
            if (!upper || !lower) return;
            var pose = hand.rotation;
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            float ab = (b - a).magnitude, bc = (c - b).magnitude;
            var way = target - a;
            float reach = Mathf.Clamp(way.magnitude, Mathf.Abs(ab - bc) + .01f, (ab + bc) * .995f);
            var pole = Vector3.ProjectOnPlane(b - a, way).normalized;
            float cos = Mathf.Clamp((ab * ab + reach * reach - bc * bc) / (2f * ab * reach), -1f, 1f);
            var elbow = a + way.normalized * (ab * cos) + pole * (ab * Mathf.Sqrt(1f - cos * cos));
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, a + way.normalized * reach - lower.position) * lower.rotation;
            hand.rotation = pose;
        }

        private void Pass(bool on, float t, Vector3 stand)
        {
            if (!on) heard = false;
            else if (!heard && t > .1f && t < 1f)
            {
                heard = true;
                if (ServiceLocator.TryGet<IAudioService>(out var sound)) sound.PlaySFX(siren ? siren : siren = Siren(), .3f);
            }
            if (!patrol) return;
            bool shown = on && t > 3.8f && t < 6.6f;
            if (patrol.activeSelf != shown) patrol.SetActive(shown);
            bool first = Mathf.Repeat(t * 3.2f, 1f) < .5f;
            foreach (var (material, own, red) in flashers)
                if (material) material.SetColor("_BaseColor", !shown ? own : first != red ? own * .5f : red ? new Color(1.6f, .25f, .3f) : new Color(.25f, .6f, 1.8f));
            if (!shown) return;
            var way = Quaternion.Euler(0f, Across, 0f);
            float gone = Speed * (t - Level);
            patrol.transform.SetPositionAndRotation(stand + Crossing + way * Vector3.forward * gone, way);
            foreach (var wheel in wheels) if (wheel) wheel.Rotate(way * Vector3.right, Speed * Time.unscaledDeltaTime / .33f * Mathf.Rad2Deg, Space.World);
        }

        // Far off when he hears it, loudest beside him, lower once it has passed.
        private static AudioClip Siren()
        {
            const int rate = 22050;
            const float start = .1f, length = 7.4f;
            var wave = new float[(int)(rate * length)];
            float phase = 0f;
            for (int i = 0; i < wave.Length; i++)
            {
                float t = start + (float)i / rate, off = t - Level;
                float pitch = 1f - .06f * Mathf.Clamp(off * 2f, -1f, 1f);
                phase += 2f * Mathf.PI * pitch * (760f - 250f * Mathf.Cos(2f * Mathf.PI * t * 1.15f)) / rate;
                float near = 1f / (1f + off * off * .9f);
                wave[i] = (.6f * Mathf.Sin(phase) + .14f * Mathf.Sin(2f * phase)) * (.2f + .8f * near) * Mathf.Clamp01((t - start) * 5f) * Mathf.Clamp01((start + length - t) * 1.6f);
            }
            var clip = AudioClip.Create("Lobby siren", wave.Length, 1, rate, false);
            clip.SetData(wave, 0);
            return clip;
        }

        // The lights of the police car run over him and the car he washes.
        private void Lights(float weight, float t)
        {
            var tint = Mathf.Repeat(t * 3.2f, 1f) < .5f ? new Color(1.35f, .62f, .66f) : new Color(.6f, .78f, 1.45f);
            foreach (var (material, own) in lit)
                if (material) material.SetColor("_BaseColor", weight > 0f ? Color.Lerp(own, own * tint, weight * .8f) : own);
        }

        internal void Dispose()
        {
            Lights(0f, 0f);
            Pass(false, 0f, Vector3.zero);
            mark.Dispose();
            foreach (var made in new Object[] { rag, cloth, paint })
                if (made) Object.Destroy(made);
        }
    }
}
