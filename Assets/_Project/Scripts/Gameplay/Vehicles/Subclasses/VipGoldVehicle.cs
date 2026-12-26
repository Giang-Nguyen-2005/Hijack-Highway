using System.Collections;
using HijackHighway.Gameplay.Managers;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles.Subclasses
{
    /// <summary>
    /// VIP Limousine Vehicle Subclass:
    /// - PASSIVE: Extra-long landing roof + Money Printer (+3 passive bonus coins every 1.4s while riding!)
    /// - ACTIVE SKILL (GOLDEN MAGNET): Activates 4.5s full-highway Coin Magnet vacuum!
    /// </summary>
    public class VipGoldVehicle : BaseVehicle
    {
        private float moneyPrinterTimer;

        public override bool HasUniqueSkill => true;
        public override string SkillDisplayName => "GOLD MAGNET";

        protected override void Awake()
        {
            base.Awake();
            skillCooldownSeconds = 6.5f;
        }

        protected override void Update()
        {
            base.Update();

            // Passive Money Printer while Player rides the VIP Limo!
            if (IsPlayerHijacked && IsOperational && GlobalSpeedScale > 0.05f)
            {
                moneyPrinterTimer += Time.deltaTime;
                if (moneyPrinterTimer >= 1.4f)
                {
                    moneyPrinterTimer = 0f;
                    if (ScoreManager.Instance != null)
                    {
                        ScoreManager.Instance.AddCoins(3);
                    }
                }
            }
        }

        public override void ActivateSkill()
        {
            if (!IsSkillReady || !IsPlayerHijacked || !IsOperational) return;
            StartCoroutine(GoldenMagnetRoutine());
        }

        private IEnumerator GoldenMagnetRoutine()
        {
            IsSkillActive = true;
            CasualUpgradeHelper.ActiveMagnetPowerupTimer = Mathf.Max(CasualUpgradeHelper.ActiveMagnetPowerupTimer, 5.0f);
            RaiseSkillActivated("GOLD MAGNET / PULLS IN EVERY COIN NEARBY");

            yield return new WaitForSeconds(4.5f);

            IsSkillActive = false;
            StartSkillCooldown();
        }
    }
}
