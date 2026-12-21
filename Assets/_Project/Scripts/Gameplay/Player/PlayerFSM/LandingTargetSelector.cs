using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    // Main-thread physics query. Ties keep the first collider returned by Unity.
    internal static class LandingTargetSelector
    {
        private static readonly Collider[] scanBuffer = new Collider[24];

        internal static BaseVehicle Find(Vector3 ringCenter, float effectiveRadius,
            BaseVehicle abandonedVehicle, BaseVehicle recentTarget, int recentVersion, bool preferRecent)
        {
            int count = Physics.OverlapSphereNonAlloc(ringCenter, effectiveRadius + 4.5f, scanBuffer);
            BaseVehicle bestVehicle = null;
            float bestDistSq = float.MaxValue;
            float radiusSq = effectiveRadius * effectiveRadius;

            for (int i = 0; i < count; i++)
            {
                Collider col = scanBuffer[i];
                if (col == null) continue;

                BaseVehicle vehicle = col.GetComponentInParent<BaseVehicle>();
                if (vehicle == null || vehicle == abandonedVehicle || !vehicle.CanBeHijacked) continue;

                Bounds b = col.bounds;
                // Closest point on the vehicle's XZ bounding rectangle to the ring center
                float closestX = Mathf.Clamp(ringCenter.x, b.min.x, b.max.x);
                float closestZ = Mathf.Clamp(ringCenter.z, b.min.z, b.max.z);
                float dx = ringCenter.x - closestX;
                float dz = ringCenter.z - closestZ;
                float edgeDistSq = dx * dx + dz * dz;

                if (edgeDistSq <= radiusSq)
                {
                    // Prefer the aligned lane and the leading roof on close calls.
                    float cx = ringCenter.x - b.center.x;
                    float cz = ringCenter.z - b.center.z;
                    float centerDistSq = 1.4f*cx*cx + cz*cz + .35f*edgeDistSq;
                    if (cz > 0f) centerDistSq += Mathf.Min(2f, cz*.65f);
                    if (vehicle == recentTarget && vehicle.SpawnVersion == recentVersion &&
                        preferRecent) centerDistSq -= 2.5f;
                    if (centerDistSq < bestDistSq)
                    {
                        bestDistSq = centerDistSq;
                        bestVehicle = vehicle;
                    }
                }
            }

            return bestVehicle;
        }
    }
}
