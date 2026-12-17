using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Player
{
    public enum CatchGrade { Safe, Sweet, Redline }

    public readonly struct CatchFeedback
    {
        public readonly BaseVehicle Vehicle;
        public readonly CatchGrade Grade;
        public readonly int Combo;
        public readonly bool Perfect;
        public readonly float Strength;

        public static CatchGrade Classify(float previousFuel)
        {
            return previousFuel <= 0.20f ? CatchGrade.Redline :
                previousFuel <= 0.45f ? CatchGrade.Sweet : CatchGrade.Safe;
        }

        public CatchFeedback(BaseVehicle vehicle, float previousFuel, int combo, bool perfect = false)
        {
            Vehicle = vehicle;
            Grade = Classify(previousFuel);
            Combo = combo;
            Perfect = perfect;
            float accent = Grade == CatchGrade.Redline ? 0.8f : 0.38f;
            float power = Grade == CatchGrade.Safe ? .16f : accent;
            Strength = Mathf.Clamp01(Mathf.Max(power, perfect ? .87f : 0f) + Mathf.Clamp(combo - 1, 0, 5) * .09f);
        }
    }
}
