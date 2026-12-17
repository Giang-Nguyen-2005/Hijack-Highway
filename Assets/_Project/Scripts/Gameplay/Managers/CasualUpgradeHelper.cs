using HijackHighway.Core;
using HijackHighway.Systems.Save;
using UnityEngine;

namespace HijackHighway.Gameplay.Managers
{
    public enum Stunt { Shoes, Gloves, Landing, Gold }

    /// <summary>
    /// Simple, ultra-accessible Casual Upgrade Helper (Voodoo / SayGames 3-Button Formula).
    /// Provides instant stat multipliers from PlayerSaveData:
    /// 1. Fuel Tank Duration (+3% per level)
    /// 2. Coin Magnet Radius (+1.25m per level, minimum 16m during Magnet)
    /// 3. Coin bonus (+20% for the first three upgrades, then +10%)
    /// </summary>
    public static class CasualUpgradeHelper
    {
        public static float ActiveMagnetPowerupTimer { get; set; }
        public static float ActiveFeverPowerupTimer { get; private set; }
        public static float FeverSpeed { get; private set; } = 1f;
        public static float FeverDuration { get; private set; } = 6f;
        // Ease back to cruising speed while protection is still active.
        internal static float FeverDrive => Mathf.SmoothStep(1f, FeverSpeed,
            Mathf.Clamp01(ActiveFeverPowerupTimer / .75f));
        private static float extension, exitGrace;
        internal static bool FeverProtection => ActiveFeverPowerupTimer > 0f || exitGrace > .45f;
        internal static bool HoldFuel => ActiveFeverPowerupTimer > 0f || exitGrace > 0f;

        public static void ResetFever()
        {
            ActiveFeverPowerupTimer = extension = exitGrace = 0f;
            FeverDuration = 6f;
            FeverSpeed = 1f;
        }

        public static void StartFever(float seconds, float speed)
        {
            if (ActiveFeverPowerupTimer <= 0f)
            {
                FeverDuration = seconds;
                FeverSpeed = speed;
                extension = 0f;
            }
            else
            {
                FeverDuration = Mathf.Max(FeverDuration, seconds);
                FeverSpeed = Mathf.Max(FeverSpeed, speed);
            }
            exitGrace = 0f;
            ActiveFeverPowerupTimer = Mathf.Max(ActiveFeverPowerupTimer, seconds);
        }

        public static void TickFever(float dt)
        {
            if (ActiveFeverPowerupTimer <= 0f)
            {
                exitGrace = Mathf.Max(0f, exitGrace-dt);
                return;
            }
            ActiveFeverPowerupTimer = Mathf.Max(0f,ActiveFeverPowerupTimer-dt);
            if (ActiveFeverPowerupTimer > 0f) return;
            // Switch both protections atomically, independent of vehicle Update order.
            exitGrace = 1f;
            FeverSpeed = 1f;
        }

        public static bool ExtendFever()
        {
            if (ActiveFeverPowerupTimer <= 0f || extension >= 2f) return false;
            extension += .25f;
            FeverDuration += .25f;
            ActiveFeverPowerupTimer += .25f;
            return true;
        }

        public static int StuntLevel(Stunt id)
        {
            if (!TryGetData(out var d)) return 0;
            int value = id switch {
                Stunt.Shoes => d.springShoes, Stunt.Gloves => d.magneticGloves,
                Stunt.Landing => d.explosiveLanding,
                Stunt.Gold => d.goldenTouch, _ => 0
            };
            return Mathf.Clamp(value, 0, MaxRank(id));
        }

        public static int MaxRank(Stunt id) => 3;

        public static int StuntPrice(Stunt id)
        {
            int price = id switch {
                Stunt.Shoes => 60, Stunt.Gloves => 75, Stunt.Landing => 125,
                Stunt.Gold => 150, _ => 0
            };
            return price * (1 + StuntLevel(id));
        }

        public static bool BuyStunt(Stunt id)
        {
            if (!ServiceLocator.TryGet<ISaveService>(out var service) ||
                !(service is JsonSaveService save) || save.Data == null) return false;
            var d = save.Data;
            int cost = StuntPrice(id), rank = StuntLevel(id);
            if (cost <= 0 || d.totalCoins < cost || rank >= MaxRank(id)) return false;
            switch (id)
            {
                case Stunt.Shoes: d.springShoes = rank+1; break;
                case Stunt.Gloves: d.magneticGloves = rank+1; break;
                case Stunt.Landing: d.explosiveLanding = rank+1; break;
                case Stunt.Gold: d.goldenTouch = rank+1; break;
                default: return false;
            }
            d.totalCoins -= cost;
            save.SaveAll();
            return true;
        }

        public static int GetFuelLevel()
        {
            if (TryGetData(out var d)) return Mathf.Max(1, d.fuelUpgradeLevel);
            return 1;
        }

        // All live coins query the same upgrade rank each frame.
        private static int magnetFrame = -1, magnetRank = 1;
        public static int GetMagnetLevel()
        {
            if (magnetFrame != Time.frameCount)
            {
                magnetFrame = Time.frameCount;
                magnetRank = TryGetData(out var d) ? Mathf.Max(1, d.magnetUpgradeLevel) : 1;
            }
            return magnetRank;
        }

        public static int GetIncomeLevel()
        {
            if (TryGetData(out var d)) return Mathf.Max(1, d.incomeUpgradeLevel);
            return 1;
        }

        public static int GetUpgradeCost(int currentLevel)
        {
            int rank = Mathf.Max(0, currentLevel - 1);
            return 35 + rank * 30 + rank * rank * 14;
        }

        public static int FuelBonusPercent(int level) => (Mathf.Clamp(level, 1, 10) - 1) * 3;

        public static float GetFuelDurationMultiplier()
        {
            return 1f + FuelBonusPercent(GetFuelLevel()) * .01f;
        }

        public static float GetEffectiveMagnetRadius(float baseRadius)
        {
            float upgraded = baseRadius + (GetMagnetLevel() - 1) * 1.25f;
            if (ActiveMagnetPowerupTimer > 0.0f)
            {
                return Mathf.Max(upgraded, 16.0f); // Pulls coins across all 4 lanes!
            }
            return upgraded;
        }

        internal static int IncomePercent(int level)
        {
            int ranks = Mathf.Clamp(level - 1, 0, 9);
            return 10 * (ranks + Mathf.Min(3, ranks));
        }

        // Tenths preserve fractional payouts on single coins.
        internal static int ApplyIncomeBonus(int rawCoins, bool golden, ref int carry)
        {
            int tenths = rawCoins * (10 + IncomePercent(GetIncomeLevel()) / 10);
            if (ActiveFeverPowerupTimer > 0f) tenths = tenths * 3 / 2;
            if (golden) tenths *= 2;
            tenths += carry;
            carry = tenths % 10;
            return tenths / 10;
        }

        private static bool TryGetData(out PlayerSaveData data)
        {
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave && jsonSave.Data != null)
            {
                data = jsonSave.Data;
                return true;
            }
            data = null;
            return false;
        }
    }
}
