using System.Collections.Generic;
using UnityEngine;
using HijackHighway.Gameplay.Vehicles;

namespace HijackHighway.Systems.Effects
{
    // Keep imported meshes read-only. Use the collider as a stable coordinate system across models.
    internal sealed class WreckPaint
    {
        private sealed class Skin
        {
            internal MeshRenderer body;
            internal readonly List<Material> clean = new(), damaged = new();
            internal readonly MaterialPropertyBlock saved = new();
        }

        private readonly Dictionary<BaseVehicle, Skin> active = new();
        private readonly Stack<Skin> free = new();
        private readonly List<MeshRenderer> parts = new(16);
        private readonly Dictionary<Material, Material> variants = new();
        private readonly MaterialPropertyBlock block = new();
        private readonly Shader shader = Resources.Load<Shader>("VFX/VehicleWreck");
        private static readonly Unity.Profiling.ProfilerMarker marker = new("Vehicle.WreckPaint");

        private Material Variant(Material source)
        {
            if (!source) return source;
            if (variants.TryGetValue(source, out var cached)) return cached;
            var mat = new Material(shader);
            string map = source.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
            if (source.HasProperty(map))
            {
                mat.SetTexture("_BaseMap", source.GetTexture(map));
                mat.SetTextureScale("_BaseMap", source.GetTextureScale(map));
                mat.SetTextureOffset("_BaseMap", source.GetTextureOffset(map));
            }
            mat.SetColor("_BaseColor", source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
                : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);
            variants[source] = mat;
            return mat;
        }

        internal void Apply(BaseVehicle car, float side, float strength)
        {
            using var sample = marker.Auto();
            var box = car.Chassis;
            if (!shader || !box || !car.DamageBody || active.ContainsKey(car)) return;
            car.DamageBody.GetComponentsInChildren(false, parts);
            MeshRenderer body = null;
            float best = 0;
            foreach (var part in parts)
            {
                if (!part.enabled) continue;
                bool wheel = false;
                for (int i=0; i<car.Wheels.Count; i++)
                    if (part.transform == car.Wheels[i]) { wheel = true; break; }
                float size = part.bounds.size.sqrMagnitude;
                if (wheel || size <= best) continue;
                best = size;
                body = part;
            }
            if (!body) return;
            var skin = free.Count > 0 ? free.Pop() : new Skin();
            skin.body = body;
            body.GetSharedMaterials(skin.clean);
            foreach (var mat in skin.clean) skin.damaged.Add(Variant(mat));
            body.GetPropertyBlock(skin.saved);
            active.Add(car, skin);
            var chassis = box.transform.localToWorldMatrix * Matrix4x4.TRS(box.center, Quaternion.identity, box.size);
            var toBox = chassis.inverse * body.transform.localToWorldMatrix;
            block.SetMatrix("_ToBox", toBox);
            block.SetMatrix("_ToModel", toBox.inverse);
            block.SetVector("_Hit", new Vector4(side, strength, 0, 0));
            body.SetSharedMaterials(skin.damaged);
            body.SetPropertyBlock(block);
        }

        internal void Restore(BaseVehicle car)
        {
            if (!active.Remove(car, out var skin)) return;
            if (skin.body)
            {
                skin.body.SetSharedMaterials(skin.clean);
                skin.body.SetPropertyBlock(skin.saved.isEmpty ? null : skin.saved);
            }
            skin.body = null;
            skin.clean.Clear();
            skin.damaged.Clear();
            skin.saved.Clear();
            free.Push(skin);
        }

        internal void Dispose()
        {
            foreach (var mat in variants.Values) Object.Destroy(mat);
            variants.Clear();
        }
    }
}
