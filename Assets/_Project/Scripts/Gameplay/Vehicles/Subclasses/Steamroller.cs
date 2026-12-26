using System.Collections;
using HijackHighway.Gameplay.Mechanics;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles.Subclasses
{
    /// <summary>
    /// Monster Truck / Heavy Crusher vehicle subclass (compatible with Steamroller save/prefab type).
    /// Skill: CRUSH BOOST -> Absorbs up to two impacts during the boost.
    /// </summary>
    public class Steamroller : BaseVehicle
    {
        [Header("Monster Truck Specs")]
        [SerializeField] private float plowDurationSeconds = 4.5f;
        [SerializeField] private float plowSpeedBoost = 1.38f;

        public bool IsPlowingActive => IsSkillActive;
        public override bool HasUniqueSkill => true;
        public override string SkillDisplayName => SkillNamed("CRUSH BOOST");

        protected override void Awake()
        {
            base.Awake();
            skillCooldownSeconds = 6.0f;
        }

        public override void OnAbandoned()
        {
            armorHits = 0;
            base.OnAbandoned();
        }

        public override void ActivateSkill()
        {
            if (!IsSkillReady || !IsPlayerHijacked || !IsOperational) return;
            StartCoroutine(CrushBoostRoutine());
        }

        private IEnumerator CrushBoostRoutine()
        {
            armorHits = 2;
            IsSkillActive = true;
            SetSpeedMultiplier(plowSpeedBoost);
            RaiseSkillActivated(SkillDisplayName + " / SMASH THROUGH TRAFFIC");

            if (CameraController.Instance != null)
            {
                CameraController.Instance.TriggerShake(0.22f, 0.30f);
            }

            float elapsed = 0f;
            while (armorHits > 0 && elapsed < plowDurationSeconds && IsPlayerHijacked && IsOperational)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (IsOperational) SetSpeedMultiplier(1.0f);
            armorHits = 0;
            IsSkillActive = false;
            StartSkillCooldown();
        }
    }
}
