using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Pool;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// <summary>
    /// Highway Launch Ramp! Driving over it blasts the player's car 5.4m into the air over traffic
    /// to grab a sky rainbow of gold coins and trigger Airtime Stunt + Fever bonus!
    /// </summary>
    public class HighwayRamp : MonoBehaviour, IPoolable
    {
        private PlayerController playerController;
        private bool hasTriggered;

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

        private void Update()
        {
            if(Time.deltaTime<=0) return;
            var traffic=playerController ? playerController.Traffic : null;
            if(traffic && HighwayActionDirector.Instance?.ShowingTurn!=true)
            {
                traffic.LaunchTraffic(transform.position);
                HighwayActionDirector.Instance?.PatrolRamp(transform.position);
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

            if (dx < 1.85f && dz < 3.0f)
            {
                hasTriggered = true;
                car.LaunchOffRamp(5.5f, 1.25f);
            }
        }
    }
}
