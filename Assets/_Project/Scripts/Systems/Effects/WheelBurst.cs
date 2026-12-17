using UnityEngine;
using HijackHighway.Gameplay.Vehicles;

namespace HijackHighway.Systems.Effects
{
    internal sealed class WheelBurst
    {
        private struct Fragment
        {
            internal BaseVehicle owner;
            internal Transform node;
            internal MeshFilter mesh;
            internal MeshRenderer renderer;
            internal Vector3 velocity,scale,center,meshCenter;
            internal float life,spin;
        }
        private readonly Fragment[] pool;
        private readonly WreckPaint paint;
        private readonly bool debris;
        private readonly System.Collections.Generic.Dictionary<BaseVehicle, Detached> detached = new();
        private struct Detached { internal MeshRenderer first, second; }
        private int cursor;

        internal WheelBurst(Transform parent, bool damage, bool largeDebris, int limit)
        {
            paint = damage ? new WreckPaint() : null;
            debris = largeDebris;
            bool low = SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize <= 3072;
            pool = new Fragment[Mathf.Clamp(limit, 2, low ? 4 : 8)];
            BaseVehicle.Smashed += OnSmash;
            for(int i=0;i<pool.Length;i++)
            {
                var obj=new GameObject("Loose wheel",typeof(MeshFilter),typeof(MeshRenderer));
                obj.transform.SetParent(parent,false);
                obj.SetActive(false);
                pool[i]=new Fragment { node=obj.transform, mesh=obj.GetComponent<MeshFilter>(),
                    renderer=obj.GetComponent<MeshRenderer>() };
            }
        }

        private void OnSmash(BaseVehicle vehicle, Vector3 origin)
        {
            if (paint == null || detached.ContainsKey(vehicle)) return;
            Track(vehicle);
            paint.Apply(vehicle, vehicle.transform.InverseTransformPoint(origin).x < 0 ? -1 : 1, .65f);
        }

        private void Track(BaseVehicle vehicle)
        {
            detached.Add(vehicle, default);
            vehicle.ResetDamage += Restore;
        }

        private void Restore(BaseVehicle vehicle)
        {
            vehicle.ResetDamage -= Restore;
            if (!detached.Remove(vehicle, out var hidden)) return;
            if (hidden.first) hidden.first.enabled = true;
            if (hidden.second) hidden.second.enabled = true;
            paint?.Restore(vehicle);
            for (int i=0;i<pool.Length;i++)
            {
                ref var part = ref pool[i];
                if (part.owner != vehicle) continue;
                part.owner = null;
                part.life = 0;
                if (part.node) part.node.gameObject.SetActive(false);
            }
        }

        internal void Dispose()
        {
            BaseVehicle.Smashed -= OnSmash;
            foreach (var vehicle in new System.Collections.Generic.List<BaseVehicle>(detached.Keys))
                if (vehicle) Restore(vehicle);
            paint?.Dispose();
        }

        internal void Emit(BaseVehicle vehicle)
        {
            if (!vehicle || detached.ContainsKey(vehicle)) return;
            Track(vehicle);
            paint?.Apply(vehicle, vehicle.transform.position.x < 0 ? 1 : -1, 1f);
            if (!debris) return;
            Detached hidden = default;
            int emitted=0;
            for (int i=0;i<vehicle.Wheels.Count;i++)
            {
                var wheel = vehicle.Wheels[i];
                if(wheel==null || !wheel.TryGetComponent<MeshFilter>(out var mesh) || mesh.sharedMesh==null ||
                    !wheel.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                ref var part=ref pool[cursor];
                cursor=(cursor+1)%pool.Length;
                part.owner = vehicle;
                if (emitted == 0) hidden.first = renderer;
                else hidden.second = renderer;
                renderer.enabled = false;
                part.mesh.sharedMesh=mesh.sharedMesh;
                part.renderer.sharedMaterials=renderer.sharedMaterials;
                part.meshCenter = mesh.sharedMesh.bounds.center;
                part.center = wheel.TransformPoint(part.meshCenter);
                part.node.SetPositionAndRotation(wheel.position,wheel.rotation);
                part.scale=wheel.lossyScale;
                part.node.localScale=part.scale;
                int side=emitted==0 ? -1 : 1;
                part.velocity=new Vector3(side*5,7+side,6-side*3);
                part.spin=side*580;
                part.life=1.24f;
                part.node.gameObject.SetActive(true);
                if(++emitted >= (pool.Length <= 4 ? 1 : 2)) break;
            }
            detached[vehicle] = hidden;
        }

        internal void Tick(float dt)
        {
            for(int i=0;i<pool.Length;i++)
            {
                ref var part=ref pool[i];
                if(part.life<=0) continue;
                part.life-=dt;
                if(part.life<=0) { part.node.gameObject.SetActive(false); continue; }
                part.velocity.y-=23*dt;
                var p=part.center+dt*part.velocity;
                if(p.y<.32f && part.velocity.y<0)
                {
                    p.y=.32f;
                    part.velocity.y*=-.46f;
                    part.velocity*=.84f;
                }
                part.center=p;
                part.node.Rotate(part.spin*dt,0,85*dt);
                part.node.localScale=part.scale*Mathf.Clamp01(part.life*5);
                part.node.position=part.center-part.node.TransformVector(part.meshCenter);
            }
        }
    }
}