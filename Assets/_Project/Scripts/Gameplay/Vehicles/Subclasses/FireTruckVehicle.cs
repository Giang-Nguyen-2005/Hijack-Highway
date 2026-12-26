using System.Collections;
using HijackHighway.Data;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles.Subclasses
{
    /// <summary>
    /// Fire Truck Vehicle Subclass:
    /// - ACTIVE SKILL (HYDRO CANNON): Fires real Polygonal Particles water bursts ahead for 3.6s
    ///   that push traffic cleanly off to the sides AND cools the engine (35% tank recovery)!
    /// </summary>
    public class FireTruckVehicle : BaseVehicle
    {
        [Header("Optional Custom Water VFX")]
        [SerializeField] private GameObject waterCannonVfxPrefab;

        private static readonly Collider[] sprayBuffer = new Collider[16];

        public override bool HasUniqueSkill => true;
        public override string SkillDisplayName => "HYDRO CANNON";

        protected override void Awake()
        {
            base.Awake();
            skillCooldownSeconds = 6.0f;
            if (waterCannonVfxPrefab == null)
            {
                MapPropLibrarySO lib = Resources.Load<MapPropLibrarySO>("Config/MapPropLibrary");
                if (lib != null) waterCannonVfxPrefab = lib.waterCannonVfxPrefab;
            }
        }

        public override void ActivateSkill()
        {
            if (!IsSkillReady || !IsPlayerHijacked || !IsOperational) return;
            StartCoroutine(HydroCannonRoutine());
        }

        private IEnumerator HydroCannonRoutine()
        {
            IsSkillActive = true;
            SetSpeedMultiplier(1.30f);
            RaiseSkillActivated("HYDRO CANNON / +35% FUEL");

            var rage = GetComponent<VehicleRageController>();
            if (rage != null) rage.RestoreFuel(.35f);

            float elapsed = 0f;
            float splashTimer = 0f;

            while (elapsed < 3.6f && IsPlayerHijacked && IsOperational)
            {
                elapsed += Time.deltaTime;
                splashTimer += Time.deltaTime;

                if (splashTimer >= 0.22f)
                {
                    splashTimer = 0f;
                    SpawnWaterBurst(transform.position + Vector3.up * 1.4f + Vector3.forward * 6.5f);
                }

                Vector3 sprayCenter = transform.position + Vector3.forward * 14f;
                int count = Physics.OverlapSphereNonAlloc(sprayCenter, 12.0f, sprayBuffer);
                for (int i = 0; i < count; i++)
                {
                    if (sprayBuffer[i] == null) continue;
                    var other = sprayBuffer[i].GetComponentInParent<BaseVehicle>();
                    if (other != null && other != this && other.IsOperational)
                    {
                        other.NudgeAwayFromLane(transform.position.x, 15.0f);
                    }
                }
                yield return null;
            }

            if (IsOperational) SetSpeedMultiplier(1.0f);
            IsSkillActive = false;
            StartSkillCooldown();
        }

        private void SpawnWaterBurst(Vector3 pos)
        {
            if (waterCannonVfxPrefab == null) return;
            GameObject fx = Instantiate(waterCannonVfxPrefab, pos, Quaternion.identity);
            fx.transform.localScale = Vector3.one * 1.15f;
            Destroy(fx, 1.1f);
        }
    }
}
