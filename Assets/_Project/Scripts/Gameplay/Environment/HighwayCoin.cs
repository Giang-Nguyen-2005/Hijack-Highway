using System;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Systems.Pool;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// <summary>
    /// Collectible Highway Gold Coin supporting both ground trails and high-altitude Ramp Sky Rainbow arcs!
    /// Applies vehicle CoinMultiplier (e.g., Hyper Sports Bolid x2) and magnetic pull upgrades.
    /// </summary>
    public class HighwayCoin : MonoBehaviour, IPoolable
    {
        public static event Action<Vector3, int> OnCoinCollectedGlobal;

        [SerializeField] private int coinValue = 1;
        [SerializeField] private float spinSpeed = 165f;
        [SerializeField] private float pickupRadius = 2.8f;
        [SerializeField] private float magnetRadius = 5.4f;
        [SerializeField] private float magnetPullSpeed = 26f;

        private PlayerController playerController;
        private Transform playerTransform;
        private bool isCollected;
        private Vector3 originalScale;
        private bool attracted;
        private float pullLeft;
        private Vector3 spillStart, spillEnd;
        private float spillTime, spillLength;

        internal void ScatterTo(Vector3 end,float duration)
        {
            spillStart=transform.position;
            spillEnd=end;
            spawnBaseY=end.y;
            spillTime=0;
            spillLength=duration;
        }
        private float bobOffset;
        private float spawnBaseY = 1.05f;

        public bool IsCollected => isCollected;

        internal void BindPlayer(PlayerController player)
        {
            playerController = player;
            playerTransform = player != null ? player.transform : null;
        }

        public void SetPlayerTarget(Transform target)
        {
            playerTransform = target;
            if (target != null) playerController = target.GetComponent<PlayerController>();
        }

        public void OnSpawn()
        {
            isCollected = false;
            spillLength=0;
            bobOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            spawnBaseY = transform.position.y;
        }

        // Collect disables the object directly, before the pool reclaims it.
        private void OnDisable() => ResetPull();

        public void OnDespawn()
        {
            isCollected = false;
            ResetPull();
        }

        private void ResetPull()
        {
            pullLeft = 0f;
            if (attracted) transform.localScale = originalScale;
            attracted = false;
        }

        private void Update()
        {
            if (isCollected || Time.timeScale <= 0f || HijackHighway.Gameplay.Vehicles.BaseVehicle.GlobalSpeedScale <= 0.05f) return;

            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);

            if (playerTransform == null)
            {
                playerController = FindFirstObjectByType<PlayerController>();
                if (playerController != null) playerTransform = playerController.transform;
                if (playerTransform == null) return;
            }

            if(spillTime<spillLength)
            {
                spillTime+=Time.deltaTime;
                float t=Mathf.Clamp01(spillTime/spillLength);
                transform.position=Vector3.Lerp(spillStart,spillEnd,t*(2-t))+Vector3.up*(6*t*(1-t));
            }
            Vector3 targetCenter = playerTransform.position;
            float sqrDist = (targetCenter - transform.position).sqrMagnitude;

            if (sqrDist <= pickupRadius * pickupRadius)
            {
                Collect();
                return;
            }

            // Commit once in range. A moving target cannot outrun the last part of the pull.
            if (!attracted)
            {
                float radius = CasualUpgradeHelper.GetEffectiveMagnetRadius(magnetRadius);
                if (sqrDist <= radius * radius)
                {
                    attracted = true;
                    spillLength = 0f;
                    originalScale = transform.localScale;
                    if (CasualUpgradeHelper.GetMagnetLevel() > 1)
                        transform.localScale = originalScale * 1.24f;
                    float speed = CasualUpgradeHelper.ActiveMagnetPowerupTimer > 0f ? 40f : magnetPullSpeed;
                    pullLeft = Mathf.Clamp(Mathf.Sqrt(sqrDist) / Mathf.Max(1f, speed), .08f, .25f);
                }
            }
            if (attracted)
            {
                float dt = Time.deltaTime;
                Vector3 next = Vector3.Lerp(transform.position, targetCenter, dt / pullLeft);
                pullLeft -= dt;
                transform.position = next;
                if (pullLeft <= 0f || (targetCenter-next).sqrMagnitude <= pickupRadius*pickupRadius)
                    Collect();
            }
            else if(spillTime>=spillLength)
            {
                Vector3 pos = transform.position;
                pos.y = spawnBaseY + Mathf.Sin(Time.time * 4.5f + bobOffset) * 0.14f;
                transform.position = pos;
            }
        }

        internal static void CollectSky(Vector3 position, int amount)
        {
            if (ScoreManager.Instance == null) return;
            ScoreManager.Instance.AddCoins(amount);
            OnCoinCollectedGlobal?.Invoke(position, amount);
        }

        private void Collect()
        {
            if (isCollected) return;
            isCollected = true;

            int carMult = (playerController != null && playerController.CurrentVehicle != null)
                ? playerController.CurrentVehicle.CoinMultiplier
                : 1;

            int totalRaw = coinValue * carMult;
            if (ScoreManager.Instance != null)
            {
                ScoreManager.Instance.AddCoins(totalRaw);
            }

            if (playerController != null && playerController.RidingState != null &&
                (playerController.CurrentState == playerController.RidingState || playerController.CurrentState == playerController.JumpingState))
                playerController.RidingState.Skill.Pickup();
            OnCoinCollectedGlobal?.Invoke(transform.position, totalRaw);
            gameObject.SetActive(false);
        }
    }
}
