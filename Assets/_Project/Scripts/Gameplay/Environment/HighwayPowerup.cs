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
        FuelAndShield = 2
    }

    /// <summary>
    /// Fun, instant-gratification Casual Power-up Orb spawned on the highway:
    /// - Coin Magnet (8s): Sucks in all coins across all 4 lanes!
    /// - Fever Nitro (5s): Boosts speed, 1.5x coins, and smashes through any car/barrier!
    /// - Fuel + Shield: Restores 25% of tank capacity and grants one shield.
    /// </summary>
    public class HighwayPowerup : MonoBehaviour, IPoolable
    {
        public static event Action<CasualPowerupType, string> OnPowerupCollectedGlobal;

        private CasualPowerupType powerupType;
        private PlayerController playerController;
        private MeshRenderer coreRenderer;
        private MeshRenderer ringRenderer;
        private bool isCollected;

        public void Setup(CasualPowerupType type, PlayerController controller)
        {
            powerupType = type;
            playerController = controller;
            ApplyVisualColor();
        }

        public void OnSpawn()
        {
            isCollected = false;
        }

        public void OnDespawn()
        {
            isCollected = false;
        }

        private bool renderersCached;
        private MaterialPropertyBlock tint;
        internal static void ApplyTint(Renderer target, ref MaterialPropertyBlock block, Color color)
        {
            if (block == null) block = new MaterialPropertyBlock();
            target.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            target.SetPropertyBlock(block);
        }

        private void EnsureRenderers()
        {
            if (renderersCached) return;
            renderersCached = true;
            var renderers = GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length > 0) coreRenderer = renderers[0];
            if (renderers.Length > 1) ringRenderer = renderers[1];
        }

        private void ApplyVisualColor()
        {
            EnsureRenderers();

            Color col;
            switch (powerupType)
            {
                case CasualPowerupType.CoinMagnet:
                    col = new Color(0.15f, 0.88f, 1.0f); // Electric Cyan
                    break;
                case CasualPowerupType.FeverNitro:
                    col = new Color(1.0f, 0.25f, 0.78f); // Hot Magenta
                    break;
                default:
                    col = new Color(0.22f, 1.0f, 0.45f); // Emerald Green
                    break;
            }

            if (coreRenderer != null)
            {
                ApplyTint(coreRenderer, ref tint, col);
            }
            if (ringRenderer != null)
            {
                Color ringCol = Color.Lerp(col, Color.white, 0.45f);
                ApplyTint(ringRenderer, ref tint, ringCol);
            }
        }

        private void Update()
        {
            if (isCollected || Time.timeScale <= 0f || HijackHighway.Gameplay.Vehicles.BaseVehicle.GlobalSpeedScale <= 0.05f) return;

            transform.Rotate(new Vector3(25f, 140f, 35f) * Time.deltaTime, Space.Self);
            Vector3 pos = transform.position;
            pos.y = 1.35f + Mathf.Sin(Time.time * 5.0f) * 0.20f;
            transform.position = pos;

            if (playerController == null)
            {
                playerController = FindFirstObjectByType<PlayerController>();
                if (playerController == null) return;
            }

            Vector3 pPos = playerController.transform.position;
            float dx = Mathf.Abs(pPos.x - pos.x);
            float dz = Mathf.Abs(pPos.z - pos.z);

            if (dx < 2.2f && dz < 2.4f)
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
                    CasualUpgradeHelper.ActiveMagnetPowerupTimer = 8.5f;
                    OnPowerupCollectedGlobal?.Invoke(powerupType, "COIN MAGNET! (8s)");
                    break;

                case CasualPowerupType.FeverNitro:
                    CasualUpgradeHelper.StartFever(5.5f, 1.55f);
                    OnPowerupCollectedGlobal?.Invoke(powerupType, "FEVER SMASH MODE!");
                    break;

                case CasualPowerupType.FuelAndShield:
                    if (currentCar != null && currentCar.IsOperational)
                    {
                        currentCar.GrantShield();
                        var rage = currentCar.GetComponent<VehicleRageController>();
                        if (rage != null) rage.RestoreFuel(.25f);
                    }
                    OnPowerupCollectedGlobal?.Invoke(powerupType, "+25% FUEL + 1 SHIELD!");
                    break;
            }

            gameObject.SetActive(false);
        }
    }
}
