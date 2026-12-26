using System.Collections.Generic;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Environment
{
    // Models of the closing events, made of flat quads with their light in the vertex colours.
    public partial class HighwayActionDirector
    {
        private GameObject shelf;
        private readonly Dictionary<string, GameObject> trucks = new Dictionary<string, GameObject>();
        private readonly Mesh[] loads = new Mesh[4];
        private readonly List<Object> owned = new List<Object>();
        private Mesh lampRed, lampBlue;

        private void BuildFinale()
        {
            var shader = Resources.Load<Shader>("VFX/HighwayPalette");
            if (!shader) return;
            shelf = new GameObject("Finale models");
            shelf.SetActive(false);                    // nothing on it wakes up
            shelf.transform.SetParent(transform, false);
            safePaint = new Material(shader) { name = "Finale paint" };
            safePaint.SetFloat("_Cull", (float)CullMode.Back);
            markMesh = MarkMesh();
            owned.Add(safePaint);
            owned.Add(markMesh);
            for (int i = 0; i < safes.Length; i++)
            {
                safes[i].Body = new GameObject("Load").transform;
                safes[i].Body.SetParent(transform, false);
                Thing("Shape", null).SetParent(safes[i].Body, false);
                safes[i].Mark = Thing("Load mark", markMesh);
                safes[i].Hit = safes[i].Body.gameObject.AddComponent<RoadHazard>();
            }
            HideSafes();
        }

        private void DisposeFinale()
        {
            foreach (var thing in owned) if (thing) Destroy(thing);
            owned.Clear();
        }

        private void SetSafes(Load load)
        {
            ref var mesh = ref loads[(int)load];
            if (!mesh)
            {
                mesh = load switch { Load.Rocket => RocketMesh(), Load.Snow => SnowMesh(), Load.Shell => ShellMesh(), _ => SafeMesh() };
                owned.Add(mesh);
            }
            foreach (var safe in safes)
            {
                if (!safe.Body) continue;
                var shape = safe.Body.GetChild(0);
                shape.GetComponent<MeshFilter>().sharedMesh = mesh;
                // A ball turns around its middle.
                shape.SetLocalPositionAndRotation(load == Load.Snow ? Vector3.up * BallSize : Vector3.zero, Quaternion.identity);
            }
        }

        /// A car of the traffic with another body. Cars spawned from it can be hijacked like all others.
        private GameObject TruckModel(Load load)
        {
            string id = load.ToString();
            if (trucks.TryGetValue(id, out var model)) return model;
            model = shelf ? load == Load.Safe ? CashTruck() : LoadTruck(load) : null;
            trucks[id] = model;
            return model;
        }

        private GameObject CashTruck()
        {
            var source = Resources.Load<GameObject>("Vehicles/Traffic/Traffic_Van");
            var shape = Resources.Load<GameObject>("EventTrucks/DollarVault");
            var paint = Resources.Load<Material>("EventTrucks/DollarVaultSurface");
            if (!source || !shape || !paint) return null;
            var model = Instantiate(source, shelf.transform);
            model.name = "Heist_Truck";
            model.transform.localPosition = Vector3.zero;
            var body = model.transform.Find("VisualModel");
            var roof = model.transform.Find("RoofPivot");
            if (!body || !roof || !model.TryGetComponent<BoxCollider>(out var box)) return null;
            foreach (var part in model.GetComponentsInChildren<MeshFilter>(true)) part.sharedMesh = null;
            const float size = 1.1f;
            var vault = Instantiate(shape, body, false).transform;
            vault.localScale = Vector3.one * (size / body.localScale.x);
            vault.position = model.transform.position;
            foreach (var part in vault.GetComponentsInChildren<MeshRenderer>(true)) part.sharedMaterial = paint;
            box.size = new Vector3(2.5f, 2.9f, 6f);
            box.center = new Vector3(0f, 1.45f, 0f);
            roof.localPosition = new Vector3(0f, 2.72f * size + .04f, -.3f);
            return model;
        }

        /// The tractor of the traffic, larger, in a colour of its own and with a load on its bed.
        private GameObject LoadTruck(Load load)
        {
            var source = Resources.Load<GameObject>("Vehicles/Traffic/Traffic_Truck");
            if (!source) return null;
            var model = Instantiate(source, shelf.transform);
            model.name = load == Load.Rocket ? "Firework_Truck" : "Snow_Truck";
            model.transform.localPosition = Vector3.zero;
            var body = model.transform.Find("VisualModel");
            var roof = model.transform.Find("RoofPivot");
            if (!body || !roof || !model.TryGetComponent<BoxCollider>(out var box)) return null;
            const float size = 1.25f;
            body.localScale *= size;
            body.localPosition *= size;
            box.size *= size;
            box.center *= size;
            roof.localPosition = new Vector3(0f, roof.localPosition.y * size, .95f);
            var tint = load == Load.Rocket ? new Color32(214, 40, 48, 255) : new Color32(44, 132, 226, 255);
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var skins = part.sharedMaterials;
                for (int i = 0; i < skins.Length; i++)
                {
                    if (!skins[i] || !skins[i].name.ToLowerInvariant().Contains("green")) continue;
                    skins[i] = new Material(skins[i]) { name = model.name, color = tint };
                    owned.Add(skins[i]);
                }
                part.sharedMaterials = skins;
            }
            var mesh = load == Load.Rocket ? RocketRack() : SnowBed();
            owned.Add(mesh);
            var cargo = Thing("Cargo", mesh);
            cargo.SetParent(body, false);
            cargo.localScale = Vector3.one / body.localScale.x;
            cargo.position = model.transform.position;
            return model;
        }

        private void BuildRows()
        {
            if (rowsBuilt || !safePaint) return;
            var prefab = Resources.Load<GameObject>("Vehicles/PoliceCar_Vehicle");
            var model = prefab ? prefab.transform.Find("VisualModel") : null;
            if (!model) return;
            lampRed = LampMesh(0xff2f3c, 0x173a86);
            lampBlue = LampMesh(0x7a1426, 0x3fa2ff);
            owned.Add(lampRed);
            owned.Add(lampBlue);
            for (int i = 0; i < blockers.Length; i++)
            {
                var root = new GameObject("Police row").transform;
                root.SetParent(transform, false);
                root.gameObject.SetActive(false);
                Instantiate(model, root, false);
                var lamps = Thing("Lamps", lampRed);
                lamps.SetParent(root, false);
                blockerLamps[i] = lamps.GetComponent<MeshFilter>();
                blockerHits[i] = root.gameObject.AddComponent<RoadHazard>();
                blockerHits[i].HalfWidth = 2.2f;       // it stands across the lane
                blockers[i] = root;
            }
            rowsBuilt = true;
        }

        // ---------------------------------------------------------------- pieces

        private const int Ink = 0x141a31;
        private const float BallSize = .95f;

        private static int Mix(int a, int b, float t)
        {
            int C(int shift) => Mathf.RoundToInt(Mathf.Lerp(a >> shift & 255, b >> shift & 255, t)) << shift;
            return C(16) | C(8) | C(0);
        }

        // Three flat tones, the light from the upper left.
        private static int Tone(Vector3 normal, int light, int dark)
        {
            float l = Vector3.Dot(normal.normalized, new Vector3(-.42f, .78f, -.46f));
            return Mix(dark, light, l > .45f ? 1f : l > -.1f ? .55f : 0f);
        }

        /// An upright piece with round sides, wider or narrower at its top. With inside set only its ink line.
        private static void Tube(Vector3 foot, float low, float high, float height, int sides, int light, int dark, bool inside = false)
        {
            Vector3 At(int i, float r, float y) =>
                foot + new Vector3(Mathf.Cos(i * 2f * Mathf.PI / sides) * r, y, Mathf.Sin(i * 2f * Mathf.PI / sides) * r);
            for (int i = 0; i < sides; i++)
            {
                float a = (i + .5f) * 2f * Mathf.PI / sides;
                var normal = new Vector3(Mathf.Cos(a), (low - high) / height, Mathf.Sin(a));
                int rgb = inside ? Ink : Tone(normal, light, dark);
                if (inside) Quad(At(i + 1, low, 0f), At(i + 1, high, height), At(i, high, height), At(i, low, 0f), rgb);
                else Quad(At(i, low, 0f), At(i, high, height), At(i + 1, high, height), At(i + 1, low, 0f), rgb);
            }
            for (int i = 0; i < sides && high > .01f; i += 2)
                if (!inside) Quad(foot + Vector3.up * height, At(i + 2, high, height), At(i + 1, high, height), At(i, high, height), light);
                else Quad(At(i, high, height), At(i + 1, high, height), At(i + 2, high, height), foot + Vector3.up * height, Ink);
        }

        private static void Ball(Vector3 middle, float size, int light, int dark, float ink = .07f)
        {
            const int around = 8, rings = 5;
            Vector3 Out(int i, int k)
            {
                float a = (i + k * .5f) * 2f * Mathf.PI / around, b = Mathf.PI * (k / (float)rings - .5f);
                return new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
            }
            for (int k = 0; k < rings; k++)
                for (int i = 0; i < around; i++)
                {
                    Vector3 a = Out(i, k), b = Out(i, k + 1), c = Out(i + 1, k + 1), d = Out(i + 1, k);
                    Quad(middle + a * size, middle + b * size, middle + c * size, middle + d * size, Tone(a + b + c + d, light, dark));
                    if (ink <= 0f) continue;
                    float r = size + ink;
                    Quad(middle + d * r, middle + c * r, middle + b * r, middle + a * r, Ink);
                }
        }

        private static readonly int[] Festive = { 0xffc42e, 0x2fd0e8, 0xf0418f, 0xff6a3c, 0x7be06a };

        private static void Firework(Vector3 foot, float size, int which)
        {
            int paint = Festive[which % Festive.Length], tip = Festive[(which + 2) % Festive.Length];
            Tube(foot + Vector3.down * .05f, size + .07f, size + .07f, 1.1f * size / .3f * .3f + .85f, 8, Ink, Ink, true);
            Tube(foot, size, size, 1f, 8, paint, Mix(paint, Ink, .35f));
            Tube(foot + Vector3.up * .42f, size + .012f, size + .012f, .2f, 8, 0xfff4dc, 0xd8c8b0);
            Tube(foot + Vector3.up * 1f, size * 1.25f, .02f, size * 1.9f, 8, tip, Mix(tip, Ink, .35f));
        }

        private static Mesh RocketRack()
        {
            Crate(new Vector3(-1.44f, .74f, -2.44f), new Vector3(1.44f, 1.52f, .06f), Ink, Ink, Ink, true);
            Crate(new Vector3(-1.38f, .8f, -2.38f), new Vector3(1.38f, 1.46f, 0f), 0x8c1c2c, 0x4a1020, 0x6e1626);
            Crate(new Vector3(-1.4f, 1.3f, -2.42f), new Vector3(1.4f, 1.48f, -2.3f), 0xffc42e, 0xffe08a, 0xd89a1e);
            for (int i = 0; i < 6; i++)
                Firework(new Vector3((i % 3 - 1) * .86f, 1.1f, i < 3 ? -1.85f : -.75f), .34f, i);
            return Bake("Firework rack");
        }

        private static Mesh SnowBed()
        {
            Crate(new Vector3(-1.46f, .74f, -2.46f), new Vector3(1.46f, 1.42f, .06f), Ink, Ink, Ink, true);
            Crate(new Vector3(-1.4f, .8f, -2.4f), new Vector3(1.4f, 1.36f, 0f), 0x2c84e2, 0xe9f6ff, 0x1d5fb0);
            foreach (var at in new[] { new Vector3(-.7f, 1.75f, -1.75f), new Vector3(.7f, 1.75f, -1.75f), new Vector3(-.7f, 1.75f, -.6f),
                new Vector3(.7f, 1.75f, -.6f), new Vector3(0f, 2.45f, -1.2f) })
                Ball(at, .66f, 0xffffff, 0x9cc6ee);
            // The plough in front.
            Crate(new Vector3(-1.72f, .12f, 2.42f), new Vector3(1.72f, 1.22f, 2.78f), Ink, Ink, Ink, true);
            Crate(new Vector3(-1.66f, .18f, 2.48f), new Vector3(1.66f, 1.16f, 2.72f), 0xe59a1e, 0xffd34d, 0xe59a1e);
            return Bake("Snow bed");
        }

        // Nose down in the road.
        private static Mesh RocketMesh()
        {
            Tube(new Vector3(0f, -.05f, 0f), .1f, .76f, .87f, 8, Ink, Ink, true);
            Tube(new Vector3(0f, .74f, 0f), .6f, .6f, 1.22f, 8, Ink, Ink, true);
            Tube(Vector3.zero, .04f, .68f, .8f, 8, 0xff6a3c, 0xc2341f);
            Tube(new Vector3(0f, .8f, 0f), .52f, .52f, 1.1f, 8, 0x2fd0e8, 0x1581ad);
            Tube(new Vector3(0f, 1.05f, 0f), .535f, .535f, .2f, 8, 0xfff4dc, 0xd8c8b0);
            Tube(new Vector3(0f, 1.42f, 0f), .535f, .535f, .2f, 8, 0xffc42e, 0xd8921a);
            Tube(new Vector3(0f, 1.9f, 0f), .09f, .09f, .95f, 4, 0xe0b080, 0x8a5a34);
            return Bake("Firework");
        }

        private static Mesh SnowMesh()
        {
            Ball(Vector3.zero, BallSize, 0xffffff, 0x8fbdec);
            return Bake("Snowball");
        }

        private static Mesh ShellMesh()
        {
            Tube(new Vector3(0f, -.05f, 0f), .1f, .72f, 1f, 8, Ink, Ink, true);
            Tube(new Vector3(0f, .9f, 0f), .7f, .7f, 1.07f, 8, Ink, Ink, true);
            Tube(Vector3.zero, .04f, .62f, .92f, 8, 0xff5a3c, 0xb02a22);
            Tube(new Vector3(0f, .92f, 0f), .62f, .62f, .98f, 8, 0x8ea05a, 0x4c5c34);
            Tube(new Vector3(0f, 1.2f, 0f), .635f, .635f, .22f, 8, 0xffc42e, 0xd8921a);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? .9f : .07f, z = i == 0 ? .07f : .9f;
                Crate(new Vector3(-x - .05f, 1.65f, -z - .05f), new Vector3(x + .05f, 2.4f, z + .05f), Ink, Ink, Ink, true);
                Crate(new Vector3(-x, 1.7f, -z), new Vector3(x, 2.35f, z), 0x6f8046, 0xa7b86e, 0x55653a);
            }
            return Bake("Shell");
        }

        private static Mesh LampMesh(int left, int right)
        {
            Crate(new Vector3(-.88f, 1.58f, -.28f), new Vector3(.88f, 1.98f, .28f), Ink, Ink, Ink, true);
            Crate(new Vector3(-.82f, 1.62f, -.22f), new Vector3(0f, 1.94f, .22f), left, left, left);
            Crate(new Vector3(0f, 1.62f, -.22f), new Vector3(.82f, 1.94f, .22f), right, right, right);
            return Bake("Police lamps");
        }

        private static readonly List<Vector3> corners = new List<Vector3>();
        private static readonly List<Color32> inks = new List<Color32>();
        private static readonly List<int> order = new List<int>();

        private static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int rgb)
        {
            int n = corners.Count;
            corners.Add(a); corners.Add(b); corners.Add(c); corners.Add(d);
            var paint = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            for (int i = 0; i < 4; i++) inks.Add(paint);
            order.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
        }

        private static Mesh Bake(string label)
        {
            var mesh = new Mesh { name = label };
            mesh.SetVertices(corners);
            mesh.SetColors(inks);
            mesh.SetTriangles(order, 0);
            mesh.UploadMeshData(true);
            corners.Clear();
            inks.Clear();
            order.Clear();
            return mesh;
        }

        // Clockwise seen from outside. With inside set the box shows its inner faces, which makes the ink line.
        private static void Crate(Vector3 low, Vector3 high, int back, int top, int side, bool inside = false)
        {
            Vector3 P(int x, int y, int z) => new Vector3(x > 0 ? high.x : low.x, y > 0 ? high.y : low.y, z > 0 ? high.z : low.z);
            void F(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int rgb) { if (inside) Quad(d, c, b, a, rgb); else Quad(a, b, c, d, rgb); }
            F(P(0, 0, 0), P(0, 1, 0), P(1, 1, 0), P(1, 0, 0), back);
            F(P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), P(0, 0, 1), back);
            F(P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), P(1, 1, 0), top);
            F(P(0, 0, 1), P(0, 1, 1), P(0, 1, 0), P(0, 0, 0), side);
            F(P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), P(1, 0, 1), side);
        }

        // Upright with its face to the driver, or lying flat with its face to the sky.
        private static void Disc(Vector3 centre, float radius, int sides, int rgb, bool flat = false)
        {
            for (int i = 0; i < sides; i += 2)
            {
                Vector3 At(int k)
                {
                    float x = -Mathf.Cos(k * 2f * Mathf.PI / sides), up = Mathf.Sin(k * 2f * Mathf.PI / sides);
                    return centre + (flat ? new Vector3(x, 0f, up) : new Vector3(x, up, 0f)) * radius;
                }
                Quad(centre, At(i), At(i + 1), At(i + 2), rgb);
            }
        }

        private static Mesh SafeMesh()
        {
            const int ink = 0x141a31;
            Crate(new Vector3(-.93f, -.07f, -.75f), new Vector3(.93f, 1.67f, .75f), ink, ink, ink, true);
            Crate(new Vector3(-.85f, .12f, -.67f), new Vector3(.85f, 1.59f, .67f), 0xe23a35, 0xff7358, 0xa8262c);
            // The door faces the driver.
            Quad(new Vector3(-.68f, .28f, -.68f), new Vector3(-.68f, 1.43f, -.68f), new Vector3(.68f, 1.43f, -.68f), new Vector3(.68f, .28f, -.68f), ink);
            Quad(new Vector3(-.6f, .36f, -.69f), new Vector3(-.6f, 1.35f, -.69f), new Vector3(.6f, 1.35f, -.69f), new Vector3(.6f, .36f, -.69f), 0xffc42e);
            Disc(new Vector3(0f, .86f, -.7f), .38f, 10, ink);
            Disc(new Vector3(0f, .86f, -.71f), .29f, 10, 0xfff1d0);
            Quad(new Vector3(-.05f, .6f, -.72f), new Vector3(-.05f, 1.12f, -.72f), new Vector3(.05f, 1.12f, -.72f), new Vector3(.05f, .6f, -.72f), ink);
            Quad(new Vector3(-.26f, .81f, -.72f), new Vector3(-.26f, .91f, -.72f), new Vector3(.26f, .91f, -.72f), new Vector3(.26f, .81f, -.72f), ink);
            // A second dial on top, which is the side the camera sees most of.
            Quad(new Vector3(-.62f, 1.6f, -.46f), new Vector3(-.62f, 1.6f, .46f), new Vector3(.62f, 1.6f, .46f), new Vector3(.62f, 1.6f, -.46f), 0xffc42e);
            Disc(new Vector3(0f, 1.61f, 0f), .42f, 10, ink, true);
            Disc(new Vector3(0f, 1.62f, 0f), .32f, 10, 0xfff1d0, true);
            Quad(new Vector3(-.05f, 1.63f, -.28f), new Vector3(-.05f, 1.63f, .28f), new Vector3(.05f, 1.63f, .28f), new Vector3(.05f, 1.63f, -.28f), ink);
            Quad(new Vector3(-.28f, 1.63f, -.05f), new Vector3(-.28f, 1.63f, .05f), new Vector3(.28f, 1.63f, .05f), new Vector3(.28f, 1.63f, -.05f), ink);
            for (int i = -1; i <= 1; i += 2)
                Crate(new Vector3(i * .55f - .2f, 0f, -.5f), new Vector3(i * .55f + .2f, .14f, .5f), ink, ink, ink);
            return Bake("Safe");
        }

        // A comic burst painted on the road where the load comes down: ink, red and a light heart.
        private static Mesh MarkMesh()
        {
            const int points = 11;
            void Star(float size, float height, int rgb)
            {
                Vector3 At(int k)
                {
                    k %= points * 2;
                    float a = k * Mathf.PI / points, far = size * (k % 2 == 0 ? k % 4 == 0 ? 1f : .9f : .68f);
                    return new Vector3(Mathf.Sin(a) * 2f * far, height, Mathf.Cos(a) * 2.6f * far);
                }
                for (int i = 0; i < points * 2; i += 2) Quad(new Vector3(0f, height, 0f), At(i), At(i + 1), At(i + 2), rgb);
            }
            Star(1.08f, 0f, 0x141a31);
            Star(.94f, .015f, 0xff3b30);
            Star(.64f, .03f, 0xfff1d0);
            return Bake("Load mark");
        }
    }
}
