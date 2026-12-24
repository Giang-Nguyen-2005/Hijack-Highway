using System;

namespace HijackHighway.Gameplay.Managers
{
    // One instance per run, retained through revive. These watermarks track credits
    // applied to the in-memory profile. A disk retry only persists that profile.
    internal sealed class RunLedger
    {
        private readonly int[] credited = new int[6];
        private int paidCoins;
        private bool counted;
        internal int RecordBonus { get; private set; }

        internal int AwardRecord(bool ended, int metres, int previousBest)
        {
            if (!ended || RecordBonus != 0 || metres < 100 || metres <= previousBest) return 0;
            RecordBonus = 25 + 5 * Math.Min(10, (metres - previousBest) / 100);
            return RecordBonus;
        }

        internal void Apply(bool ended, int coins, int[] totals, int[] daily, int[] career,
            ref int wallet, ref int runs)
        {
            for (int i = 0; i < credited.Length; i++)
            {
                int delta = Math.Max(0, totals[i] - credited[i]);
                daily[i] += delta;
                career[i] += delta;
                credited[i] += delta;
            }
            if (coins > paidCoins)
            {
                wallet += coins - paidCoins;
                paidCoins = coins;
            }
            if (!ended || counted) return;
            runs++;
            counted = true;
        }
    }
}
