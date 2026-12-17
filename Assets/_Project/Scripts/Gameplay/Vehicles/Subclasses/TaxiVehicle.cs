using System.Collections;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles.Subclasses
{
    public sealed class TaxiVehicle : BaseVehicle
    {
        public override bool HasUniqueSkill => true;
        public override string SkillDisplayName => "RUSH FARE";
        public override int CoinMultiplier => IsSkillActive ? 2 : 1;

        protected override void Awake()
        {
            base.Awake();
            skillCooldownSeconds = 5f;
        }

        public override void ActivateSkill()
        {
            if (!IsPlayerHijacked || !IsOperational || !IsSkillReady) return;
            StartCoroutine(RushFare());
        }

        private IEnumerator RushFare()
        {
            IsSkillActive = true;
            RaiseSkillActivated("RUSH FARE! 2x COINS + NEAR MISSES");
            float left = 3f;
            while (left > 0f && IsPlayerHijacked && IsOperational)
            {
                yield return null;
                left -= Time.deltaTime;
            }
            IsSkillActive = false;
            StartSkillCooldown();
        }
    }
}
