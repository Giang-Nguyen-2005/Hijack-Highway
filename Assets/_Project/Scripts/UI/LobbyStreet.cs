using System.Collections.Generic;
using HijackHighway.Gameplay.Environment;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HijackHighway.UI
{
    /// The street behind the thief in the lobby: a few blocks of the map the next run starts in, under its own sky,
    /// with the thief in front of his car, both with an ink line around them.
    internal sealed class LobbyStreet
    {
        private const int Blocks = 6;
        private const float Unit = .000468f;                    // tangent of the view for one unit of the 1040 wide layout
        private const float Yaw = -28f, Pitch = -4f;
        private static readonly Vector3 Eye = new Vector3(-.18f, 1.5f, -1.7f);
        internal static readonly Vector3 Stand = new Vector3(-3.7f, .02f, 3.56f), Park = new Vector3(-5.35f, .02f, 9.95f);
        internal const float Facing = 154f, Parked = 128f;

        private readonly GameObject root;
        private readonly Transform room;
        private readonly int layer;
        private readonly Material paint;
        private readonly Shader ink;
        private readonly DistrictMesh builder = new DistrictMesh();
        private readonly Mesh[] blocks = new Mesh[Blocks];
        private readonly Mesh shade = new Mesh { name = "Lobby shade" }, under = new Mesh { name = "Rider shade" }, moving = new Mesh { name = "Police shade" };
        private readonly Transform pool, shadeSpot;
        private readonly List<Material> lines = new List<Material>();
        private int theme = -1;

        internal LobbyStreet(Transform room, int layer, Shader palette)
        {
            this.room = room;
            this.layer = layer;
            ink = Resources.Load<Shader>("HighwayUI/Ink");
            paint = new Material(palette) { name = "Lobby street" };
            root = new GameObject("Street") { layer = layer };
            root.transform.SetParent(room, false);
            for (int i = 0; i < Blocks; i++)
            {
                blocks[i] = new Mesh { name = "Lobby block " + i };
                Part("Block", blocks[i], paint).localPosition = new Vector3(0f, 0f, (i - 1) * 20f);
            }
            shadeSpot = Part("Shade", shade, paint);
            Pool(under, new Vector2(.5f, .42f), 1f, .02f);
            pool = Part("Rider shade", under, paint);
            pool.localPosition = Stand;
        }

        private Transform Part(string id, Mesh mesh, Material material)
        {
            var part = new GameObject(id, typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
            part.transform.SetParent(root.transform, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            Quiet(part.GetComponent<MeshRenderer>(), material);
            return part.transform;
        }

        private static void Quiet(Renderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        internal void Show(bool on) { if (root.activeSelf != on) root.SetActive(on); }

        internal void Build(int map)
        {
            if (map == theme) return;
            theme = map;
            // Block 1 starts at the camera's feet: block 0 has the gap for the bank.
            for (int i = 0; i < Blocks; i++) builder.Build(blocks[i], map, i + 1, false);
        }

        /// The flat dark pool under the parked car, half sizes in metres. The rider has one of his own, because he can walk.
        internal void Shade(Vector2 car)
        {
            Pool(shade, car, .55f, .01f);
            shadeSpot.localPosition = Park;
            shadeSpot.localRotation = Quaternion.Euler(0f, Parked, 0f);
        }

        /// Keeps the rider's pool under him.
        internal void Follow(Vector3 point) => pool.position = point;

        /// One more pool like that of the rider, for somebody who runs with him.
        internal Transform PoolForAnother() => Part("Runner shade", under, paint);

        /// A dark pool of its own for a car that moves.
        internal void PoolUnder(Transform car, Vector2 half)
        {
            Pool(moving, half, .55f, .025f);
            Part("Pool", moving, paint).SetParent(car, false);
        }

        private static void Pool(Mesh mesh, Vector2 half, float round, float lift)
        {
            var points = new List<Vector3> { Vector3.up * lift };
            var colors = new List<Color32> { new Color32(33, 40, 74, 0) };
            var tris = new List<int>();
            const int steps = 32;
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps, x = Mathf.Cos(a), z = Mathf.Sin(a);
                points.Add(new Vector3(Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), round) * half.x, lift, Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z), round) * half.y));
                colors.Add(colors[0]);
                tris.Add(0);
                tris.Add(1 + (i + 1) % steps);
                tris.Add(1 + i);
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0, true);
        }

        internal Vector3 ThiefPoint => room.TransformPoint(Stand);

        /// size is the picture in units of the layout, focus where the middle of the view sits, from the middle of the picture.
        internal void Aim(Camera lens, Vector2 size, Vector2 focus, float clock)
        {
            float sway = Mathf.Sin(clock * .5f);
            lens.orthographic = false;
            lens.nearClipPlane = .3f;
            lens.farClipPlane = 130f;
            lens.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            lens.transform.localPosition = Eye + new Vector3(.06f * sway, .02f * Mathf.Sin(clock * .8f), 0f);
            lens.transform.localRotation = Quaternion.Euler(Pitch, Yaw + .45f * sway, 0f);
            float k = Unit * lens.nearClipPlane;
            lens.projectionMatrix = Matrix4x4.Frustum((-size.x * .5f - focus.x) * k, (size.x * .5f - focus.x) * k,
                (-size.y * .5f - focus.y) * k, (size.y * .5f - focus.y) * k, lens.nearClipPlane, lens.farClipPlane);
        }

        /// An ink line around every solid part of a model.
        internal void Outline(GameObject model, float width)
        {
            if (!ink || !ink.isSupported) return;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                {
                    var line = Line(width);
                    var slots = new List<Material>(skin.sharedMaterials);
                    // One extra slot draws the last part of the mesh again, which is the whole body on every runner.
                    if (skin.sharedMesh.subMeshCount == 1)
                    {
                        slots.Add(line);
                        skin.sharedMaterials = slots.ToArray();
                        continue;
                    }
                    // A mesh of several parts (Ember) gets a second renderer on the same bones.
                    var twin = new GameObject("Ink", typeof(SkinnedMeshRenderer)) { layer = layer }.GetComponent<SkinnedMeshRenderer>();
                    twin.transform.SetParent(skin.transform, false);
                    twin.sharedMesh = skin.sharedMesh;
                    twin.bones = skin.bones;
                    twin.rootBone = skin.rootBone;
                    twin.localBounds = skin.localBounds;
                    twin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    twin.receiveShadows = false;
                    var parts = new Material[skin.sharedMesh.subMeshCount];
                    for (int i = 0; i < parts.Length; i++) parts[i] = line;
                    twin.sharedMaterials = parts;
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                {
                    var mesh = filter.sharedMesh;
                    var line = Line(width);
                    var box = mesh.bounds;
                    line.SetVector("_Centre", new Vector4(box.center.x, box.center.y, box.center.z, 1f));
                    line.SetVector("_Size", Vector3.Max(box.extents, Vector3.one * .0001f));
                    var shell = new GameObject("Ink", typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
                    shell.transform.SetParent(renderer.transform, false);
                    shell.GetComponent<MeshFilter>().sharedMesh = mesh;
                    Quiet(shell.GetComponent<MeshRenderer>(), line);
                    var all = new Material[mesh.subMeshCount];
                    for (int i = 0; i < all.Length; i++) all[i] = line;
                    shell.GetComponent<MeshRenderer>().sharedMaterials = all;
                }
            }
        }

        private Material Line(float width)
        {
            var line = new Material(ink);
            line.SetFloat("_Line", width);
            lines.Add(line);
            return line;
        }

        internal void Dispose()
        {
            foreach (var mesh in blocks) Object.Destroy(mesh);
            Object.Destroy(shade);
            Object.Destroy(under);
            Object.Destroy(moving);
            Object.Destroy(paint);
            foreach (var line in lines) Object.Destroy(line);
        }
    }
}
