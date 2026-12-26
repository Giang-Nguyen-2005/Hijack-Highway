using System;
using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Systems.Save;
using UnityEngine;

namespace HijackHighway.Gameplay.Managers
{
    /// Every map has cars of its own that carry a STEAL ME sticker there, one after the other. Hijack one often enough and it is yours.
    /// Buying it with coins in the garage stays possible.
    internal static class CarHunt
    {
        // The order of PlayerSaveData.carHijacks: new cars go to the end. The taxi is the free one.
        internal static readonly string[] Cars = { "Police Car", "Rescue Van", "Monster Truck", "Fire Truck",
            "Hyper Bolid", "VIP Limo", "Armored Military", "Taxi",
            "Street Muscle", "Beach Roadster", "Stripe Racer", "Cargo Hauler", "Ramen Truck", "Snowcat", "Dune Buggy" };
        internal static readonly int[] Needed = { 3, 4, 4, 5, 6, 6, 8, 0, 5, 4, 5, 6, 4, 5, 5 };
        private const int Taxi = 7;
        // By map theme: the car to hunt first and the one after it. The second of Blossom Street is the one that is
        // closest to being yours, Neon City has only one.
        private const int Surprise = -1, Nothing = -2;
        private static readonly int[] Home = { 0, 9, 5, 10, 11, 12, 13, 14 }, Second = { 8, 4, Nothing, 2, 3, Surprise, 1, 6 };
        // The car that belongs to the place also drives there as ordinary traffic.
        internal static readonly int[] Local = { 8, 9, 5, 10, 11, 12, 13, 14 };

        /// The cars after the taxi drive only on their own map: no snowcat in the desert.
        internal static bool StaysHome(string name) => Array.IndexOf(Cars, name) > Taxi;

        /// Its cell in Resources/UI/Cars.png, where the pictures of the closing events sit between the old cars and the new ones.
        internal static int Picture(int car) => car <= Taxi ? car : car + 8;

        internal const int PerMap = 2;              // wanted cars met in one map of one run

        internal static event Action<int, int> Hijacked;       // car, times so far

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => Hijacked = null;

        internal static JsonSaveService Save =>
            ServiceLocator.TryGet<ISaveService>(out var service) && service is JsonSaveService save && save && save.Data != null ? save : null;

        internal static int IndexOf(string vehicleName) => Array.IndexOf(Cars, vehicleName);

        internal static bool Owned(PlayerSaveData data, int car) =>
            car == Taxi || data != null && data.unlockedVehicleIds.Contains(Cars[car]);

        internal static int Times(PlayerSaveData data, int car) =>
            data == null ? 0 : Owned(data, car) ? Needed[car] : Mathf.Min(data.carHijacks[car], Needed[car]);

        /// The car to look for in this map, -1 when every car is yours.
        internal static int CarOf(PlayerSaveData data, int theme)
        {
            int car = Home[theme], other = Second[theme];
            if (other == Surprise) return Owned(data, car) ? Closest(data) : car;
            if (other == Nothing || Owned(data, other)) return car;
            // A hunt that has begun goes on.
            return Owned(data, car) || Times(data, car) == 0 && Times(data, other) > 0 ? other : car;
        }

        /// The map where this car drives.
        internal static int MapOf(int car) => Math.Max(Array.IndexOf(Home, car), Array.IndexOf(Second, car));

        internal static int Closest(PlayerSaveData data)
        {
            int best = -1;
            for (int car = 0; car < Cars.Length; car++)
                if (!Owned(data, car) && (best < 0 || Needed[car] - Times(data, car) < Needed[best] - Times(data, best))) best = car;
            return best;
        }

        /// What the end of a run asks for next: the hunt that is nearest to its end, or the car of this map while none has begun.
        internal static int Next(PlayerSaveData data, int theme)
        {
            int best = -1;
            for (int car = 0; car < Cars.Length; car++)
                if (!Owned(data, car) && Times(data, car) > 0 && (best < 0 || Needed[car] - Times(data, car) < Needed[best] - Times(data, best))) best = car;
            if (best >= 0) return best;
            int here = CarOf(data, theme);
            return here >= 0 && !Owned(data, here) ? here : Closest(data);
        }

        /// The player landed on a wanted car.
        internal static void Count(int car)
        {
            var save = Save;
            if (save == null || Owned(save.Data, car)) return;
            int times = ++save.Data.carHijacks[car];
            Hijacked?.Invoke(car, times);
            if (times >= Needed[car]) JsonSaveService.RecordCapture(Cars[car]);
            else save.SaveAll();
        }

        // ---- which maps the player has been to, and where a run starts

        internal static bool Reached(PlayerSaveData data, int theme) => theme == 0 || data != null && (data.seenMaps & 1 << theme) != 0;

        internal static int StartMap(PlayerSaveData data) =>
            data != null && data.startMap > 0 && data.startMap < HighwayZoneDirector.Route.Length && Reached(data, data.startMap) ? data.startMap : 0;
    }
}
