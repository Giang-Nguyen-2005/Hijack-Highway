using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// Telegraphed traffic moves: a car flashes its indicator before it changes lane, and a bus on an
    /// outer lane can pull up at a stop with hazards on while the car behind it signals and moves out.
    /// Every move is checked so at least one other lane stays open around the car.
    internal sealed class TrafficSignals
    {
        /// side: -1 left, +1 right, 0 hazards (both sides).
        internal static event System.Action<BaseVehicle, float> Signal;

        private const float StartMetres = 600f;
        private const float ShiftSeconds = .95f;
        private const float FlashEvery = .28f;
        private const float BusStopSeconds = 3.2f;
        private const float Band = 14f;

        private readonly List<BaseVehicle> cars;
        private readonly HighwayPropSpawner props;
        private readonly PlayerController player;
        private readonly Transform origin;
        private readonly RareRideController rewards;
        private readonly System.Func<float, float, BaseVehicle, bool> hasGap;

        private BaseVehicle mover, bus;
        private int moverVersion, busVersion;
        private float moverX, warnLeft, nextFlash, busLeft, nextBusFlash, nextPick = -1f;

        internal TrafficSignals(List<BaseVehicle> vehicles, HighwayPropSpawner scenery, PlayerController controller,
            Transform playerTransform, RareRideController rareRides, System.Func<float, float, BaseVehicle, bool> laneClear)
        {
            cars = vehicles;
            props = scenery;
            player = controller;
            origin = playerTransform;
            rewards = rareRides;
            hasGap = laneClear;
        }

        internal void Reset()
        {
            mover = bus = null;
            nextPick = -1f;
        }

        internal void Tick(float playerZ, float metres)
        {
            if (!props || !player || BaseVehicle.GlobalSpeedScale <= .05f || metres < StartMetres ||
                ScoreManager.LearningSkills || ScoreManager.IntroRoute ||
                GameSessionManager.Instance?.CurrentState != SessionState.Playing)
            {
                Reset();
                return;
            }
            TickBus();
            if (mover != null)
            {
                TickMover();
                return;
            }
            if (DifficultyCurve.Breather(metres) > 0f) return;
            float level = DifficultyCurve.Level(metres);
            if (nextPick < 0f) nextPick = Time.time + 4f;
            if (Time.time < nextPick) return;
            nextPick = Time.time + Mathf.Lerp(9f, 3.5f, Mathf.InverseLerp(.5f, DifficultyCurve.Max, level)) * Random.Range(.8f, 1.2f);
            // Warning shortens a little with distance but never below 1.1 s.
            float warning = Mathf.Lerp(1.5f, 1.1f, DifficultyCurve.Late(metres));
            if (bus == null && Random.value < .3f && TryBusStop(playerZ, warning)) return;
            TryLaneChange(playerZ, warning);
        }

        private bool Usable(BaseVehicle v) =>
            v && v.isActiveAndEnabled && v.CanBeHijacked && !v.IsPlayerHijacked && !v.IsRampAirborne &&
            !v.Shifting && !v.Passing && !v.Bypassing && !v.TrafficWreck && v != rewards?.MarkedRide;

        private float ClosingSpeed(BaseVehicle v)
        {
            var ride = player.CurrentVehicle;
            float own = ride ? ride.CurrentForwardSpeed : 0f;
            return Mathf.Max(.5f, own - v.CurrentForwardSpeed);
        }

        private static float NearestLane(float x)
        {
            float best = x, gap = float.MaxValue;
            foreach (float lane in GameConstants.LANE_X_POSITIONS)
                if (Mathf.Abs(lane - x) < gap) { gap = Mathf.Abs(lane - x); best = lane; }
            return best;
        }

        // The move is allowed only when the target lane is free and another lane stays open around it.
        private bool MoveClear(BaseVehicle v, float fromX, float toX, float z)
        {
            if (!hasGap(toX, z, v) || !props.ClearForTruck(toX, z)) return false;
            var road = HighwayActionDirector.Instance;
            if (road != null && (road.FeatureLane(toX, z) || road.Reserved(z) || road.ShowingTurn)) return false;
            foreach (var other in cars)
            {
                if (!other || other == v || !other.isActiveAndEnabled) continue;
                var q = other.transform.position;
                if (Mathf.Abs(q.z - z) < 18f && other.Shifting) return false;
                // Oncoming traffic in the target lane closes fast. Look further ahead for it.
                if (other.IsOncomingTraffic && Mathf.Abs(q.x - toX) < 2.6f && q.z > z - 10f && q.z < z + 55f) return false;
            }
            return HasEscapeLane(v, fromX, toX, z);
        }

        private bool HasEscapeLane(BaseVehicle v, float fromX, float toX, float z)
        {
            foreach (float lane in GameConstants.LANE_X_POSITIONS)
            {
                if (Mathf.Abs(lane - fromX) < 1f || Mathf.Abs(lane - toX) < 1f) continue;
                if (!props.ClearForTruck(lane, z)) continue;
                bool open = true;
                foreach (var other in cars)
                {
                    if (!other || other == v || !other.isActiveAndEnabled || other.IsPlayerHijacked) continue;
                    var q = other.transform.position;
                    if (Mathf.Abs(q.x - lane) < 2.1f && Mathf.Abs(q.z - z) < Band) { open = false; break; }
                }
                if (open) return true;
            }
            return false;
        }

        private bool EnoughWarning(BaseVehicle v, float dz, float warning) =>
            dz / ClosingSpeed(v) >= warning + ShiftSeconds + .9f;

        private bool TryLaneChange(float playerZ, float warning)
        {
            int count = cars.Count;
            if (count == 0) return false;
            int start = Random.Range(0, count);
            for (int n = 0; n < count; n++)
            {
                var v = cars[(start + n) % count];
                if (!Usable(v)) continue;
                var p = v.transform.position;
                float dz = p.z - playerZ;
                if (dz < 20f || dz > 70f || !EnoughWarning(v, dz, warning)) continue;
                if (BeginMove(v, p, warning, Random.value < .5f ? -1f : 1f)) return true;
            }
            return false;
        }

        private bool BeginMove(BaseVehicle v, Vector3 p, float warning, float firstSide)
        {
            float fromX = NearestLane(p.x);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? firstSide : -firstSide;
                float toX = fromX + side * 3.8f;
                if (Mathf.Abs(toX) > 6f || !MoveClear(v, fromX, toX, p.z)) continue;
                mover = v;
                moverVersion = v.SpawnVersion;
                moverX = toX;
                warnLeft = warning;
                nextFlash = 0f;
                return true;
            }
            return false;
        }

        private void TickMover()
        {
            if (!mover || mover.SpawnVersion != moverVersion || !Usable(mover))
            {
                mover = null;
                return;
            }
            var p = mover.transform.position;
            float side = Mathf.Sign(moverX - p.x);
            if (Time.time >= nextFlash)
            {
                nextFlash = Time.time + FlashEvery;
                Signal?.Invoke(mover, side);
            }
            warnLeft -= Time.deltaTime;
            if (warnLeft > 0f) return;
            // Re-check at the moment of the move. If the lane filled, the driver cancels.
            if (MoveClear(mover, NearestLane(p.x), moverX, p.z)) mover.ChangeLane(moverX);
            mover = null;
        }

        private bool TryBusStop(float playerZ, float warning)
        {
            foreach (var v in cars)
            {
                if (!Usable(v) || !v.name.StartsWith("Traffic_Bus")) continue;
                var p = v.transform.position;
                float dz = p.z - playerZ;
                if (Mathf.Abs(p.x) < 4f || dz < 35f || dz > 80f || !EnoughWarning(v, dz, warning)) continue;
                // The inner lane next to the stop must be open, plus one more lane.
                float inner = Mathf.Sign(p.x) * 1.9f;
                if (!MoveClear(v, NearestLane(p.x), inner, p.z)) continue;
                bus = v;
                busVersion = v.SpawnVersion;
                busLeft = BusStopSeconds;
                nextBusFlash = 0f;
                FollowerMovesOut(p, inner, warning);
                return true;
            }
            return false;
        }

        private void FollowerMovesOut(Vector3 busPos, float inner, float warning)
        {
            if (mover != null) return;
            BaseVehicle best = null;
            float bestDz = 26f;
            foreach (var v in cars)
            {
                if (!Usable(v) || v == bus) continue;
                var q = v.transform.position;
                float dz = busPos.z - q.z;
                if (dz > 2f && dz < bestDz && Mathf.Abs(q.x - busPos.x) < 1.5f) { best = v; bestDz = dz; }
            }
            if (best == null) return;
            var at = best.transform.position;
            if (!MoveClear(best, NearestLane(at.x), inner, at.z)) return;
            mover = best;
            moverVersion = best.SpawnVersion;
            moverX = inner;
            warnLeft = warning;
            nextFlash = 0f;
        }

        private void TickBus()
        {
            if (bus == null) return;
            if (!bus || bus.SpawnVersion != busVersion || !bus.isActiveAndEnabled || bus.IsPlayerHijacked || !bus.IsOperational)
            {
                bus = null;
                return;
            }
            busLeft -= Time.deltaTime;
            if (busLeft <= 0f)
            {
                bus = null;
                return;
            }
            bus.YieldTraffic();
            if (Time.time >= nextBusFlash)
            {
                nextBusFlash = Time.time + FlashEvery;
                Signal?.Invoke(bus, 0f);
            }
        }
    }
}
