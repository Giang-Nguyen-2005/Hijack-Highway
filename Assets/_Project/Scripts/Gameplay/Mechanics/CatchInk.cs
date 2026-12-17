using System.Collections.Generic;
using HijackHighway.Systems.Effects;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Mechanics
{
    // One reusable, vertex-coloured mesh for the targeting, wind and landing accents.
    internal sealed class CatchInk
    {
        private readonly List<Vector3> points = new List<Vector3>(2048);
        private readonly List<Color32> colors = new List<Color32>(2048);
        private readonly List<Vector2> edges = new List<Vector2>(2048);
        private readonly List<int> indices = new List<int>(6144);
        private readonly MeshIndexCache topology = new MeshIndexCache(6144);
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly MeshRenderer renderer;
        private readonly Transform root;
        private Vector3 origin;

        public CatchInk(Transform owner, Shader shader)
        {
            root = new GameObject("Catch | Ink", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            root.SetParent(owner, true);
            mesh = new Mesh { name = "Catch | Strokes" };
            mesh.MarkDynamic();
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(shader) { name = "Catch | Ink" };
            root.gameObject.layer = 5; // Exclude targeting overlay from crash photos.
            renderer = root.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.enabled = false;
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root.gameObject);
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        public void Hide() => renderer.enabled = false;

        public void Begin(Vector3 center)
        {
            origin = center;
            root.position = center;
            points.Clear();
            colors.Clear();
            edges.Clear();
            indices.Clear();
        }

        public void Flush()
        {
            if (indices.Count == 0) { Hide(); return; }
            bool same = topology.Matches(points.Count, indices);
            if (!same) mesh.Clear(false);
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, edges);
            if (same) mesh.RecalculateBounds();
            else
            {
                mesh.SetTriangles(indices, 0, true);
                topology.Remember(points.Count, indices);
            }
            renderer.enabled = true;
        }

        private void Vertex(Vector3 p, Color c, float edge)
        {
            points.Add(p - origin);
            colors.Add(c);
            edges.Add(new Vector2(edge, 0f));
        }

        private void Triangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        // Pairs are joined into a ribbon. Width and colour can change at every point.
        public void Pair(Vector3 p, Vector3 halfWidth, Color color, bool first)
        {
            int n = points.Count;
            Vertex(p - halfWidth, color, -1f);
            Vertex(p + halfWidth, color, 1f);
            if (first) return;
            Triangle(n - 2, n - 1, n);
            Triangle(n, n - 1, n + 1);
        }

        public static Vector3 Radial(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        public void Arc(Vector3 center, float radius, float start, float sweep, float width,
            Color color, int steps, float taper = 0f)
        {
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                var dir = Radial(start + t * sweep);
                Pair(center + radius * dir, dir * (0.5f * width * (1f - taper * t)), color, i == 0);
            }
        }

        public void Corner(Vector3 center, Vector3 outer, float arm, float width, Color color)
        {
            float radius = arm * 0.45f;
            Vector3 x = Vector3.right * Mathf.Sign(outer.x);
            Vector3 z = Vector3.forward * Mathf.Sign(outer.z);
            Vector3 bend = center + outer - (x + z) * radius;
            Pair(bend + x * radius - z * (arm - radius), x * (0.5f * width), color, true);
            for (int i = 0; i <= 6; i++)
            {
                float a = i * Mathf.PI / 12f;
                Vector3 normal = x * Mathf.Cos(a) + z * Mathf.Sin(a);
                Pair(bend + normal * radius, normal * (0.5f * width), color, false);
            }
            Pair(bend + z * radius - x * (arm - radius), z * (0.5f * width), color, false);
        }

        // A scallop of dust, or a concave four-pointed glint, in the supplied plane.
        public void Stamp(Vector3 p, Vector3 x, Vector3 y, Color color, bool star = false)
        {
            int start = points.Count;
            Vertex(p, color, 0f);
            int count = star ? 8 : 14;
            for (int i = 0; i <= count; i++)
            {
                float a = i * (2f * Mathf.PI / count);
                float r = star && (i & 1) == 1 ? 0.31f : 1f;
                Vertex(p + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r, color, 1f);
                if (i > 0) Triangle(start, start + i, start + i + 1);
            }
        }
    }
}
