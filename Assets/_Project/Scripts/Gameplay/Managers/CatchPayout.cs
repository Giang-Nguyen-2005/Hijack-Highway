using HijackHighway.Gameplay.Player;
using UnityEngine;

namespace HijackHighway.Gameplay.Managers
{
    // Calculated from one committed catch. ScoreManager owns multipliers, events and persistence.
    internal readonly struct CatchPayout
    {
        internal readonly int Coins;
        internal readonly int ChainBonus;
        internal readonly float FeverCharge;
        private readonly string tag;
        private readonly int stunt;
        private readonly float airSeconds;

        private CatchPayout(int coins, int chainBonus, float charge, string tag, int stunt, float airSeconds)
        {
            Coins = coins;
            ChainBonus = chainBonus;
            FeverCharge = charge;
            this.tag = tag;
            this.stunt = stunt;
            this.airSeconds = airSeconds;
        }

        internal static CatchPayout Calculate(CatchLock locked, float fuel, float airborneSeconds)
        {
            int chainBonus = locked.Combo switch { 3 => 3, 5 => 5, 8 => 8, _ => 0 };
            int links = Mathf.Clamp(locked.Combo - 1, 0, 5);
            var grade = CatchFeedback.Classify(fuel);
            bool red = grade == CatchGrade.Redline;
            bool safe = grade == CatchGrade.Safe;
            int air = Mathf.Clamp(Mathf.FloorToInt(airborneSeconds * 5f), 0, 16);
            int coins = (safe ? 1 : red ? 11 : 7) + air + links * 2 + (locked.Perfect ? 8 : 0) + chainBonus;
            float charge = (safe ? .08f : red ? .48f : .34f) + links * .015f + (locked.Perfect ? .15f : 0f);
            string gradeTag = locked.Perfect ? "PERFECT" : red ? "REDLINE" : safe ? "HIJACK" : "SWEET";
            var (bonus, tag) = locked.Stunt switch
            {
                2 => (2, "SPIN 360"),
                3 => (4, "BACKFLIP"),
                5 => (8, "CORKSCREW"),
                _ => (0, gradeTag)
            };
            return new CatchPayout(coins + bonus, chainBonus, charge, tag,
                bonus > 0 ? locked.Stunt : 0, air > 0 ? airborneSeconds : 0f);
        }

        internal string Label(int reward, bool goldenRide)
        {
            string chain = stunt > 0 ? $" x{stunt}" : ChainBonus > 0 ? "  CHAIN BONUS" : "";
            string flight = goldenRide ? "  GOLD 2X" : airSeconds > 0f ? $"  AIR {airSeconds:0.0}s" : "";
            return $"{tag}{chain}{flight}  +{reward}";
        }
    }
}
