using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Player
{
    public enum CatchGrade { Safe, Sweet, Redline }

    // Predicted at lock, committed only after verifying the same pooled vehicle on landing.
    internal readonly struct CatchLock
    {
        internal readonly int Combo, PerfectRow, Stunt;
        internal readonly float TimeStamp;
        internal bool Perfect => PerfectRow > 0;

        internal CatchLock(float timeStamp, int combo, int row, bool allowStunt)
        {
            TimeStamp = timeStamp;
            Combo = combo;
            PerfectRow = row;
            Stunt = allowStunt && (row == 2 || row == 3 || row == 5) ? row : 0;
        }
    }

    public readonly struct CatchFeedback
    {
        public readonly BaseVehicle Vehicle;
        public readonly CatchGrade Grade;
        public readonly int Combo, PerfectRow;
        public readonly bool Perfect;
        public readonly int Stunt;
        public readonly float Strength;

        public static CatchGrade Classify(float previousFuel)
        {
            return previousFuel <= 0.20f ? CatchGrade.Redline :
                previousFuel <= 0.45f ? CatchGrade.Sweet : CatchGrade.Safe;
        }

        public CatchFeedback(BaseVehicle vehicle, float previousFuel, int combo, bool perfect = false, int stunt = 0, int perfectRow = 0)
        {
            Vehicle = vehicle;
            Grade = Classify(previousFuel);
            Combo = combo;
            Perfect = perfect;
            Stunt = stunt;
            PerfectRow = perfectRow;
            float accent = Grade == CatchGrade.Redline ? 0.8f : 0.38f;
            float power = Grade == CatchGrade.Safe ? .16f : accent;
            Strength = Mathf.Clamp01(Mathf.Max(power, perfect ? .87f : 0f) + Mathf.Clamp(combo - 1, 0, 5) * .09f);
        }
    }
}
