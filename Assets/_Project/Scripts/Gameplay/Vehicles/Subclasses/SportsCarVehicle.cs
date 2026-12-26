using System.Collections;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles.Subclasses
{
    /// <summary>
    /// Hyper Sports Bolid Subclass:
    /// - PASSIVE: Blazing top speed + 2X Coin Value on every coin collected!
    /// - ACTIVE SKILL (OVERDRIVE NITRO): Blasts to 1.95x hyper-speed without collision protection.
    /// </summary>
    public class SportsCarVehicle : BaseVehicle
    {
        public override bool HasUniqueSkill => true;
        public override string SkillDisplayName => SkillNamed("HYPER NITRO");
        public override int CoinMultiplier => 2; // Passive 2x Coins!

        protected override void Awake()
        {
            base.Awake();
            skillCooldownSeconds = 5.5f;
        }

        public override void ActivateSkill()
        {
            if (!IsSkillReady || !IsPlayerHijacked || !IsOperational) return;
            StartCoroutine(HyperNitroRoutine());
        }

        private IEnumerator HyperNitroRoutine()
        {
            IsSkillActive = true;
            SetSpeedMultiplier(1.95f);
            RaiseSkillActivated(SkillDisplayName);

            yield return new WaitForSeconds(3.0f);

            if (IsOperational) SetSpeedMultiplier(1.0f);
            IsSkillActive = false;
            StartSkillCooldown();
        }
    }
}
