using System;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Pool;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// <summary>
    /// Destructible highway roadblock / traffic barrier.
    /// Forces lane weaving; can be smashed through by Steamroller, Police Siren Boost, or Invulnerable vehicles.
    /// </summary>
    public class RoadHazard : MonoBehaviour, IPoolable
    {
        public static event Action<Vector3> OnHazardSmashedGlobal;

        private Transform playerTransform;
        private PlayerController playerController;
        private bool isSmashed;
        internal float HalfWidth = 1.35f;
        private Vector3 flyVelocity;
        private Vector3 spinVelocity;

        public void Initialize(PlayerController controller)
        {
            playerController = controller;
            playerTransform = controller != null ? controller.transform : null;
        }

        public void OnSpawn()
        {
            isSmashed = false;
            transform.rotation = Quaternion.identity;
        }

        public void OnDespawn()
        {
            isSmashed = false;
        }

        private void Update()
        {
            if (isSmashed)
            {
                flyVelocity.y -= 26f * Time.deltaTime;
                transform.position += flyVelocity * Time.deltaTime;
                transform.Rotate(spinVelocity * Time.deltaTime, Space.World);
                return;
            }

            if (playerController == null)
            {
                playerController = FindFirstObjectByType<PlayerController>();
                if (playerController != null) playerTransform = playerController.transform;
                if (playerController == null) return;
            }

            BaseVehicle currentCar = playerController.CurrentVehicle;
            if (currentCar == null || !currentCar.IsPlayerHijacked || !currentCar.IsOperational) return;

            Vector3 carPos = currentCar.transform.position;
            float dz = Mathf.Abs(carPos.z - transform.position.z);
            float dx = Mathf.Abs(carPos.x - transform.position.x);

            if (dz < 2.2f && dx < HalfWidth)
            {
                if (currentCar.AbsorbImpact())
                {
                    SmashHazard(carPos);
                    OnHazardSmashedGlobal?.Invoke(transform.position);
                }
                else if (!currentCar.IsInvulnerable)
                {
                    SmashHazard(carPos);
                    currentCar.Crash();
                }
            }
        }

        private void SmashHazard(Vector3 origin)
        {
            isSmashed = true;
            float side = transform.position.x >= origin.x ? 1f : -1f;
            flyVelocity = new Vector3(side * UnityEngine.Random.Range(6f, 11f), UnityEngine.Random.Range(8f, 13f), 22f);
            spinVelocity = new Vector3(360f, side * 280f, -side * 420f);
        }
    }
}
