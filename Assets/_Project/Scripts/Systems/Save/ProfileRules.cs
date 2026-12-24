using System;

namespace HijackHighway.Systems.Save
{
    internal static class ProfileRules
    {
        // Existing profiles use their lifetime totals. Ownership is the claim record.
        internal static readonly (string id, string name, int goal, bool tuning)[] Milestones =
        {
            ("rogue", "PIXEL ROGUE", 24, false)
        };

        // Recoloured skins that left the game. Old saves may still own or wear one.
        internal static bool Retired(string look) => look is "frost" or "pulse" or "gold";

        internal static string GrantLooks(System.Collections.Generic.List<string> owned, int missions, int upgrades)
        {
            string unlocked = null;
            foreach (var m in Milestones)
            {
                if ((m.tuning ? upgrades : missions) < m.goal || owned.Contains(m.id)) continue;
                owned.Add(m.id);
                unlocked = m.name;
            }
            return unlocked;
        }

        internal static bool RefundLegacyJump(ref int coins, ref int rank)
        {
            if (rank <= 0) return false;
            int level = Math.Min(rank, 3);
            long refund = 350L * level * (level + 1) / 2;
            coins = (int)Math.Min(int.MaxValue, coins + refund);
            rank = 0;
            return true;
        }

        internal static bool BuyLevel(ref int coins, ref int level, int next, int cost, Func<bool> persist)
        {
            if (cost <= 0 || coins < cost || next <= level) return false;
            int previous = level;
            level = next;
            coins -= cost;
            bool saved = false;
            try { return saved = persist(); }
            finally
            {
                if (!saved)
                {
                    level = previous;
                    coins += cost;
                }
            }
        }
    }
}
