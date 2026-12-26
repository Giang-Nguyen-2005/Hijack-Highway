using System.Collections;
using HijackHighway.Data;
using HijackHighway.Gameplay.Managers;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles.Subclasses
{
    /// <summary>
    /// Rescue Van (Ambulance) vehicle subclass (compatible with IceCreamTruck save/prefab type).
    /// Rescue Pulse protects the rider and grants bonus coins while driving.
    /// </summary>
    public class IceCreamTruck : BaseVehicle
    {
        [Header("Rescue Van Specs")]
        [SerializeField] private float pulseDurationSeconds = 4.0f;
        [SerializeField] private GameObject pulseVfxPrefab;


        public override bool HasUniqueSkill => true;
        public override string SkillDisplayName => "RESCUE PULSE";

        protected override void Awake()
        {
            base.Awake();
            skillCooldownSeconds = 5.5f;
            if (pulseVfxPrefab == null)
            {
                VFXLibrarySO vfxLib = Resources.Load<VFXLibrarySO>("VFX/VFXLibraryConfig");
                if (vfxLib != null) pulseVfxPrefab = vfxLib.rampLaunchPuffFx;
            }
        }

        public override void ActivateSkill()
        {
            if (!IsSkillReady || !IsPlayerHijacked || !IsOperational) return;
            StartCoroutine(RescuePulseRoutine());
        }

        private IEnumerator RescuePulseRoutine()
        {
            IsSkillActive = true;
            SetSpeedMultiplier(1.28f);
            GrantShield();
            RaiseSkillActivated("RESCUE PULSE / A SHIELD AND BONUS COINS");

            float elapsed = 0f;
            float tickTimer = 0f;

            while (elapsed < pulseDurationSeconds && IsPlayerHijacked && IsOperational)
            {
                elapsed += Time.deltaTime;
                tickTimer += Time.deltaTime;

                if (tickTimer >= 0.35f)
                {
                    tickTimer = 0f;
                    if (pulseVfxPrefab != null)
                    {
                        GameObject fx = Instantiate(pulseVfxPrefab, transform.position + Vector3.up * 0.5f - Vector3.forward * 2.2f, Quaternion.identity);
                        fx.transform.localScale = Vector3.one * 0.6f;
                        Destroy(fx, 0.9f);
                    }

                    if (ScoreManager.Instance != null)
                    {
                        ScoreManager.Instance.AddCoins(3);
                    }
                }

                yield return null;
            }

            if (IsOperational) SetSpeedMultiplier(1.0f);
            IsSkillActive = false;
            StartSkillCooldown();
        }
    }
}
