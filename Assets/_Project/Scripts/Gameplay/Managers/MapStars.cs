using System;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Systems.Save;
using UnityEngine;

namespace HijackHighway.Gameplay.Managers
{
    /// Three stars in every map: drive to its end, win its closing event, hijack ten cars in it.
    /// Every third star opens a chest on the rewards page.
    internal static class MapStars
    {
        internal const int Finish = 1, Event = 2, Hijacks = 4;
        internal const int HijackGoal = 10, PerChest = 3, Maps = 8, All = Maps * 3;

        internal static event Action<int, int> Won;             // map theme, star

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => Won = null;

        internal static int Of(PlayerSaveData data, int theme) => data == null ? 0 : data.mapStars[theme];

        internal static int Bits(int stars) => (stars & 1) + (stars >> 1 & 1) + (stars >> 2 & 1);

        internal static int Count(PlayerSaveData data)
        {
            int sum = 0;
            for (int i = 0; i < Maps; i++) sum += Bits(Of(data, i));
            return sum;
        }

        /// Written with the next checkpoint of the run.
        internal static void Win(int theme, int star)
        {
            var data = CarHunt.Save?.Data;
            if (data == null || (data.mapStars[theme] & star) != 0) return;
            data.mapStars[theme] |= star;
            Won?.Invoke(theme, star);
        }

        internal static void Hijack()
        {
            var data = CarHunt.Save?.Data;
            var maps = HighwayZoneDirector.Instance;
            if (data == null || !maps) return;
            if (++data.mapHijacks[maps.ActiveTheme] >= HijackGoal) Win(maps.ActiveTheme, Hijacks);
        }

        // ---- chests

        internal static int Prize(int chest) => 300 + 150 * chest;

        internal static bool ChestReady(PlayerSaveData data) => data != null && data.starChests < Count(data) / PerChest;

        internal static int ChestsWaiting(PlayerSaveData data) => data == null ? 0 : Mathf.Max(0, Count(data) / PerChest - data.starChests);

        internal static bool Open(JsonSaveService save)
        {
            if (!save || save.ReadBlocked || !ChestReady(save.Data)) return false;
            var data = save.Data;
            int coins = Prize(data.starChests);
            data.starChests++;
            data.totalCoins += coins;
            if (save.TrySave()) return true;
            data.totalCoins -= coins;
            data.starChests--;
            return false;
        }
    }
}
