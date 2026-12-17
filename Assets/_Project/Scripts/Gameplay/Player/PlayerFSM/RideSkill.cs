using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Gameplay.Vehicles.Subclasses;
using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    // Owned by RidingState. Energy belongs to the player for this run, not the pooled vehicle.
    internal sealed class RideSkill
    {
        internal enum Exit { None, Reach, Grip, Shield }
        internal float Progress => energy * .01f;
        internal bool HeavyExit { get; private set; }
        BaseVehicle car;
        int version, pickups, energy;
        bool earned;

        internal static string ArtKey(BaseVehicle car) => car switch
        {
            TaxiVehicle => "VFX/AutoSkills/Taxi_RushFare",
            PoliceCar => "VFX/AutoSkills/Police_SirenBoost",
            Steamroller => "VFX/AutoSkills/Monster_CrushBoost",
            SportsCarVehicle => "VFX/AutoSkills/Sports_HyperNitro",
            FireTruckVehicle => "VFX/AutoSkills/Fire_HydroCannon",
            IceCreamTruck => "VFX/AutoSkills/Rescue_Pulse",
            TankVehicle => "VFX/AutoSkills/Tank_CannonBlast",
            VipGoldVehicle => "VFX/AutoSkills/VIP_GoldMagnet",
            _ => null
        };

        internal static Texture2D Icon(BaseVehicle car)
        {
            string key = ArtKey(car);
            return key == null ? null : Resources.Load<Texture2D>(key + "_Icon");
        }

        internal static string Hint(BaseVehicle v) => v switch
        {
            TaxiVehicle => "2X COINS",
            PoliceCar => "CLEAR LANES",
            Steamroller => "2 HITS",
            SportsCarVehicle => "SPEED ONLY",
            FireTruckVehicle => "COOL ENGINE",
            IceCreamTruck => "SHIELD + COINS",
            TankVehicle => "2 ARMOR",
            VipGoldVehicle => "PULL COINS",
            _ => "AUTO"
        };

        internal void Reset(BaseVehicle ride)
        {
            car = ride;
            version = car != null ? car.SpawnVersion : -1;
            earned = HeavyExit = false;
        }

        void Add(int value)
        {
            if (!ScoreManager.LearningControls) energy = Mathf.Min(100, energy + value);
        }

        internal void Pickup()
        {
            if (++pickups < 10) return;
            pickups = 0;
            Add(3);
        }

        internal void NearMiss() => Add(8);
        internal void Catch(bool perfect) => Add(perfect ? 22 : 8);

        internal void Tick(PlayerController player)
        {
            if (ScoreManager.LearningControls || energy < 100 || car == null || car != player.CurrentVehicle ||
                car.SpawnVersion != version || !car.IsOperational || !car.IsPlayerHijacked ||
                !car.IsSkillReady || GameSessionManager.Instance?.CurrentState != SessionState.Playing ||
                HighwayActionDirector.Instance?.TurnInputActive == true || car.IsRampAirborne) return;
            car.ActivateSkill();
            if (!car.IsSkillActive) return;
            energy = 0;
            earned = true;
        }

        static Exit Shield(ScoreManager score)
        {
            score?.ShowExitBonus("LANDING SHIELD");
            return Exit.Shield;
        }

        internal Exit TakeExit(BaseVehicle source, bool targeted)
        {
            HeavyExit = false;
            if (!earned || source == null || source != car || source.SpawnVersion != version) return Exit.None;
            earned = false;
            var score = ScoreManager.Instance;
            switch (source)
            {
                case TaxiVehicle _: score?.ShowExitBonus("FARE BONUS",5); break;
                case VipGoldVehicle _:
                    CasualUpgradeHelper.ActiveMagnetPowerupTimer = Mathf.Max(2.5f,CasualUpgradeHelper.ActiveMagnetPowerupTimer);
                    score?.ShowExitBonus("MAGNET CARRY");
                    break;
                case Steamroller _:
                case TankVehicle _:
                    HeavyExit = true;
                    score?.ShowExitBonus("CHAIN CRASH READY");
                    break;
                case SportsCarVehicle _:
                    if (targeted) return Shield(score);
                    score?.ShowExitBonus("LONG JUMP");
                    return Exit.Reach;
                case PoliceCar _:
                case FireTruckVehicle _:
                    if (targeted) return Shield(score);
                    score?.ShowExitBonus("WIDER CATCH");
                    return Exit.Grip;
                case IceCreamTruck _:
                    return Shield(score);
            }
            return Exit.None;
        }
    }
}
