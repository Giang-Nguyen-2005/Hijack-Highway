using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// Bounce, wingsuit and hook ride in the bed of a pickup truck. Whoever steals that truck makes the next jump that skill.
    /// A truck that got away is followed by another one with the same load.
    internal sealed class RoadSkills
    {
        internal enum Skill { None, Bounce, Wings, Hook }
        private const float Rest = 18f, Again = 5f, FirstMetres = 80f;
        internal static readonly Color HookTint = new Color(.55f, 1f, .3f);

        private readonly PlayerController player;
        private readonly Transform origin, home;
        private readonly List<BaseVehicle> cars;
        private SkillIcon icon;
        private Skill loaded, armed;            // what the truck carries, what the next jump is
        private BaseVehicle truck;
        private int version;
        private float nextAt, giftAt;
        private bool gift;
        private static int turn = -1;           // carries over from run to run, so a short run does not always start with the same one

        internal RoadSkills(PlayerController controller, Transform playerTransform, Transform parent, List<BaseVehicle> vehicles)
        {
            player = controller;
            origin = playerTransform;
            home = parent;
            cars = vehicles;
            // Built while the scene loads. In the middle of the drive it would be a hitch.
            icon = SkillIcon.Create(home);
            GrappleRig.Ensure(controller);
        }

        internal Skill Armed => armed;
        /// The truck on the road that carries a skill, or null.
        internal BaseVehicle Truck => truck;
        /// How often a skill was won. The HUD shows it.
        internal int Picks { get; private set; }
        /// The skill in hand, or in the air, is one the player has never used before.
        internal bool New { get; private set; }

        private static int Bit(Skill skill) => ScoreManager.SkillLesson << ((int)skill - 1);
        private bool Running => player && player.JumpingState != null &&
            (player.JumpingState.IsRush || player.JumpingState.IsSwinging || player.JumpingState.IsSkyfangFlight);

        /// Road events and the police exit wait while a loaded truck is ahead, its skill is in hand or runs.
        internal bool Busy => truck || armed != Skill.None || Running;

        /// The traffic asks before it sends its next row.
        internal bool Due => armed == Skill.None && !truck && !gift && Time.time >= nextAt && !Running &&
            ScoreManager.SkillsOpen && ScoreManager.Instance.CurrentDistanceScore >= FirstMetres &&
            GameSessionManager.Instance?.CurrentState == SessionState.Playing &&
            HighwayActionDirector.Instance?.RareRoadBusy != true;

        internal void Reset()
        {
            loaded = armed = Skill.None;
            truck = null;
            nextAt = 0f;
            gift = New = false;
            if (icon) icon.Hide();
        }

        /// A perfect police exit hands out a bounce without a truck.
        internal void PerfectEscapeReward()
        {
            gift = true;
            giftAt = Time.time + 1.2f;
        }

        internal void Spend()
        {
            if (armed != Skill.None) ScoreManager.Instance?.MarkHint(Bit(armed));
            armed = Skill.None;
            nextAt = Time.time + Rest;
            if (icon) icon.Hide();
        }

        /// This truck has just joined the traffic, out of sight. It carries the next skill.
        internal void Load(BaseVehicle car)
        {
            if (turn < 0) turn = ScoreManager.SkillLessons == 7 ? Random.Range(0, 3) : 0;
            truck = car;
            version = car.SpawnVersion;
            loaded = Upcoming();
            ConvoyPaint.MarkSkillTruck(car);
            if (icon) icon.OnTruck((int)loaded - 1, car);
        }

        // A skill the player has not met yet comes first, easiest first.
        private static Skill Upcoming()
        {
            for (int i = 0; i < 3; i++)
                if ((ScoreManager.SkillLessons & (1 << i)) == 0) return (Skill)(i + 1);
            return (Skill)(turn % 3 + 1);
        }

        internal void Tick()
        {
            if (!player || Time.deltaTime <= 0f || GameSessionManager.Instance == null ||
                GameSessionManager.Instance.CurrentState != SessionState.Playing) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Test shortcuts: B, V and G hand out bounce, wingsuit and hook at once.
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys?.bKey.wasPressedThisFrame == true) Take(Skill.Bounce);
            if (keys?.vKey.wasPressedThisFrame == true) Take(Skill.Wings);
            if (keys?.gKey.wasPressedThisFrame == true) Take(Skill.Hook);
#endif
            if (Running) nextAt = Mathf.Max(nextAt, Time.time + Rest);
            if (New && armed == Skill.None && player.CurrentState == player.RidingState) New = false;
            bool driving = player.CurrentState == player.RidingState;
            if (gift && Time.time >= giftAt && driving && armed == Skill.None && !Running)
            {
                gift = false;
                truck = null;
                Take(Skill.Bounce);
                return;
            }
            if (!truck) return;
            bool same = truck.SpawnVersion == version && truck.isActiveAndEnabled;
            if (same && truck.IsPlayerHijacked)
            {
                if (!driving || player.CurrentVehicle != truck) return;
                truck = null;
                turn++;
                ScoreManager.Instance?.MarkHint(ScoreManager.TruckLesson);
                Take(loaded);
            }
            else if (!same || !truck.CanBeHijacked || origin.position.z - truck.transform.position.z > 6f)
            {
                truck = null;
                nextAt = Mathf.Max(nextAt, Time.time + Again);
            }
        }

        internal static string Label(Skill skill) => skill == Skill.Bounce ? "BOUNCE" : skill == Skill.Hook ? "HOOK" :
            RunnerLooks.HasSkyfangWings(RunnerLooks.Selected) ? "SHARK" : "WINGSUIT";

        private void Take(Skill skill)
        {
            armed = skill;
            Picks++;
            New = ScoreManager.Instance && !ScoreManager.Instance.Knows(Bit(skill));
            if (icon) icon.OnRider((int)skill - 1, origin);
            HighwayPowerup.Announce(CasualPowerupType.Bounce + ((int)skill - 1),
                Label(skill) + (skill == Skill.Bounce ? " READY / RELEASE TO JUMP" :
                skill == Skill.Hook ? " READY / RELEASE TO SWING" : " READY / RELEASE TO FLY"));
        }

        private static bool CanHook(BaseVehicle car, Vector3 from)
        {
            if (car == null || !car.isActiveAndEnabled || !car.CanBeHijacked ||
                car.IsPlayerHijacked || car.IsRampAirborne || car.RoofPivot == null) return false;
            Vector3 gap = car.RoofPivot.position - from;
            if (Mathf.Abs(gap.x) > 14f ||
                HighwayActionDirector.Instance?.Reserved(car.transform.position.z) == true) return false;
            return !car.TryGetComponent<RodeoCaptureTag>(out var tag) || !tag.IsActiveCaptureTarget;
        }

        /// The car a swing or a shark ride can end on.
        internal BaseVehicle SkyLanding(Vector3 from)
        {
            BaseVehicle best = null;
            float cost = float.MaxValue;
            foreach (var car in cars)
            {
                if (car == null || car.RoofPivot == null) continue;
                Vector3 gap = car.RoofPivot.position - from;
                if (gap.z < 1f || gap.z > 60f || !CanHook(car, from)) continue;
                float weight = Mathf.Abs(gap.z - 14f) + Mathf.Abs(gap.x) * 1.4f;
                if (weight < cost) { best = car; cost = weight; }
            }
            return best;
        }

        /// The next roof of a bounce. Only visible, existing traffic: never materialize a car under a jump.
        internal BaseVehicle NextStuntCar(Vector3 from)
        {
            BaseVehicle best = null;
            float cost = float.MaxValue;
            var road = HighwayActionDirector.Instance;
            foreach (var v in cars)
            {
                if (v == null || !v.isActiveAndEnabled || !v.CanBeHijacked || v.IsPlayerHijacked ||
                    v == player.CurrentVehicle || road?.Reserved(v.transform.position.z) == true) continue;
                Vector3 delta = v.transform.position - from;
                if (delta.z < 6f || delta.z > 28f) continue;
                if (v.TryGetComponent<RodeoCaptureTag>(out var tag) && tag.IsActiveCaptureTarget) continue;
                float weight = Mathf.Abs(delta.z - 12f) + Mathf.Abs(delta.x) * 1.25f;
                if (weight < cost) { best = v; cost = weight; }
            }
            return best;
        }
    }
}
