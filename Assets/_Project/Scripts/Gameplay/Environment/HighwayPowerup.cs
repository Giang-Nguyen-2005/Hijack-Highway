using System;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Pool;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    public enum CasualPowerupType
    {
        CoinMagnet = 0,
        FeverNitro = 1,
        FuelAndShield = 2,
        Shield = 3,
        Shockwave = 4,
        // Skill icons, see RoadSkills
        Bounce = 5,
        Wingsuit = 6,
        Hook = 7
    }

    /// <summary>
    /// Pooled road and ramp pickups. Legacy fuel and nitro IDs remain compatible.
    /// </summary>
    public class HighwayPowerup : MonoBehaviour, IPoolable
    {
        public static event Action<CasualPowerupType, string> OnPowerupCollectedGlobal;
        internal static void Announce(CasualPowerupType type, string message) => OnPowerupCollectedGlobal?.Invoke(type, message);

        internal static Color32 Tint(CasualPowerupType type) => type switch
        {
            CasualPowerupType.Shield => new Color32(87, 255, 158, 255),
            CasualPowerupType.Shockwave => new Color32(255, 134, 219, 255),
            CasualPowerupType.Bounce => new Color32(255, 200, 56, 255),
            CasualPowerupType.Hook => new Color32(140, 255, 77, 255),
            _ => new Color32(79, 232, 255, 255)
        };

        private CasualPowerupType powerupType;
        private PlayerController playerController;
        private bool isCollected, rampOnly;
        private MeshFilter model;
        internal const float ShockRadius = 9f;

        internal void Setup(CasualPowerupType type, PlayerController controller, bool rampOnly, Mesh mesh)
        {
            this.rampOnly = rampOnly;
            powerupType = type;
            playerController = controller;
            if (!model) model = GetComponent<MeshFilter>();
            model.sharedMesh = mesh;
            isCollected = false;
            AnimatePickup();
        }

        public void OnSpawn()
        {
            isCollected = false;
        }

        public void OnDespawn()
        {
            isCollected = false;
        }

        internal static void ApplyTint(Renderer target, ref MaterialPropertyBlock block, Color color)
        {
            if (block == null) block = new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            target.SetPropertyBlock(block);
        }

        private void AnimatePickup()
        {
            // Keep the wide face legible from above, including when the junction projects the road.
            float t = Time.time;
            float tilt = powerupType == CasualPowerupType.CoinMagnet ? -14f : 0f;
            Vector3 pos = transform.position;
            pos.y = (rampOnly ? 5.5f : 1.65f) + Mathf.Sin(t * 3.8f) * .16f;
            var facing = Quaternion.Euler(29f + 4f*Mathf.Sin(t*2f), 28f*Mathf.Sin(t*2.6f),
                tilt + 6f*Mathf.Sin(t*3.1f));
            transform.SetPositionAndRotation(pos, facing);
        }

        private void Update()
        {
            if (isCollected || Time.deltaTime <= 0f || BaseVehicle.GlobalSpeedScale <= .05f) return;
            AnimatePickup();
            Vector3 pos = transform.position;

            if (playerController == null)
            {
                playerController = FindFirstObjectByType<PlayerController>();
                if (playerController == null) return;
            }

            var car = playerController.CurrentVehicle;
            if (!car || !car.IsOperational || !car.IsPlayerHijacked ||
                car.IsRampAirborne != rampOnly || playerController.CurrentState != playerController.RidingState) return;
            Vector3 pPos = car.transform.position;
            float dx = Mathf.Abs(pPos.x - pos.x);
            float dz = Mathf.Abs(pPos.z - pos.z);

            if (dx < 1.85f && dz < 2.4f)
            {
                Collect();
            }
        }

        private void Collect()
        {
            isCollected = true;
            BaseVehicle currentCar = playerController != null ? playerController.CurrentVehicle : null;

            switch (powerupType)
            {
                case CasualPowerupType.CoinMagnet:
                    CasualUpgradeHelper.ActiveMagnetPowerupTimer = Mathf.Max(8f, CasualUpgradeHelper.ActiveMagnetPowerupTimer);
                    OnPowerupCollectedGlobal?.Invoke(powerupType, "COIN MAGNET / 8 SECONDS");
                    break;

                case CasualPowerupType.FeverNitro:
                    CasualUpgradeHelper.StartFever(5.5f, 1.55f);
                    OnPowerupCollectedGlobal?.Invoke(powerupType, "FEVER / SMASH THROUGH TRAFFIC");
                    break;

                case CasualPowerupType.Shield:
                    currentCar.GrantShield();
                    OnPowerupCollectedGlobal?.Invoke(powerupType, "SHIELD / BLOCKS ONE CRASH");
                    break;

                case CasualPowerupType.Shockwave:
                    var traffic = playerController.Traffic;
                    if (traffic)
                    {
                        Vector3 origin = currentCar.transform.position;
                        var cars = traffic.Vehicles;
                        for (int i = 0; i < cars.Count; i++)
                        {
                            var other = cars[i];
                            if (!other || !other.isActiveAndEnabled || other == currentCar || !other.CanBeHijacked) continue;
                            if ((other.transform.position - origin).sqrMagnitude <= ShockRadius * ShockRadius)
                                other.PushFromPickup(origin.x);
                        }
                    }
                    OnPowerupCollectedGlobal?.Invoke(powerupType, "SHOCKWAVE / TRAFFIC PUSHED ASIDE");
                    break;

                case CasualPowerupType.FuelAndShield:
                    if (currentCar != null && currentCar.IsOperational)
                    {
                        currentCar.GrantShield();
                        var rage = currentCar.GetComponent<VehicleRageController>();
                        if (rage != null) rage.RestoreFuel(.25f);
                    }
                    OnPowerupCollectedGlobal?.Invoke(powerupType, "FUEL AND SHIELD / +25% FUEL, BLOCKS ONE CRASH");
                    break;
            }

            gameObject.SetActive(false);
        }
    }
}
