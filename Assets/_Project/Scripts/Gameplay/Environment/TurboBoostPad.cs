using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Pool;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// <summary>
    /// Neon Turbo Boost Strip on the highway asphalt.
    /// Driving over it gives an instant adrenaline speed burst + brief impact shield!
    /// </summary>
    public class TurboBoostPad : MonoBehaviour, IPoolable
    {
        private PlayerController playerController;
        private bool hasTriggered;
        private MeshRenderer padRenderer;
        private MaterialPropertyBlock tint;

        public void Initialize(PlayerController controller)
        {
            playerController = controller;
        }

        public void OnSpawn()
        {
            hasTriggered = false;
        }

        public void OnDespawn()
        {
            hasTriggered = false;
        }

        private void Awake()
        {
            padRenderer = GetComponentInChildren<MeshRenderer>();
        }

        private void Update()
        {
            // Pulsing neon cyan glow
            if (padRenderer != null)
            {
                float pulse = 0.72f + Mathf.Sin(Time.time * 10f) * 0.25f;
                Color col = new Color(0.15f * pulse, 0.92f * pulse, 1.0f, 0.92f);
                HighwayPowerup.ApplyTint(padRenderer, ref tint, col);
            }

            if (hasTriggered) return;

            if (playerController == null)
            {
                playerController = FindFirstObjectByType<PlayerController>();
                if (playerController == null) return;
            }

            BaseVehicle car = playerController.CurrentVehicle;
            if (car == null || !car.IsPlayerHijacked || !car.IsOperational || car.IsRampAirborne) return;

            Vector3 carPos = car.transform.position;
            float dx = Mathf.Abs(carPos.x - transform.position.x);
            float dz = Mathf.Abs(carPos.z - transform.position.z);

            if (dx < 1.8f && dz < 3.4f)
            {
                hasTriggered = true;
                car.TriggerTurboPadBoost(1.65f, 2.2f);
            }
        }
    }
}
