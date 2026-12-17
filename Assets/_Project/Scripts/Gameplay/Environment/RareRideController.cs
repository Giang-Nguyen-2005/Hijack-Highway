using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// Owns the offer, marked vehicle generation and activation window for one run.
    internal sealed class RareRideController
    {
        internal const int RushChain = 4;
        internal const int PerfectStreak = 3;
        private const int WingsDuration = 8;
        private readonly PlayerController playerController;
        private readonly Transform playerTransform;
        private readonly List<BaseVehicle> activeVehicles;

        internal RareRideController(PlayerController player, Transform origin, List<BaseVehicle> vehicles)
        {
            playerController = player;
            playerTransform = origin;
            activeVehicles = vehicles;
        }

        private enum Reward { None, Wings, Rush }
        private Reward reward;
        private BaseVehicle marked;
        private int version, perfectRow;
        private float cooldownUntil, announceAt, wingsUntil, rushAt;
        internal bool WingsActive => Time.time < wingsUntil;
        internal bool RushOffer => reward == Reward.Rush;
        internal BaseVehicle MarkedRide => marked != null && marked.isActiveAndEnabled &&
            marked.SpawnVersion == version && marked.CanBeHijacked ? marked : null;
        internal bool ReservedRide => marked != null || rushAt > 0 || (playerController != null && playerController.JumpingState.IsRush);

        internal void Reset()
        {
            reward = Reward.None;
            marked = null;
            perfectRow = 0;
            wingsUntil = rushAt = cooldownUntil = 0;
        }

        private bool CanOffer => !ScoreManager.IntroRoute && reward == Reward.None && Time.time >= cooldownUntil && rushAt <= 0;
        internal void PerfectEscapeReward()
        {
            if (CanOffer) Offer(Reward.Rush);
        }

        private void Offer(Reward kind)
        {
            reward = kind;
            perfectRow = 0;
            announceAt = Time.time + 1.2f;
        }

        internal void OnCatch(CatchFeedback result)
        {
            if (result.Vehicle == MarkedRide && result.Vehicle != null)
            {
                bool wings = reward == Reward.Wings;
                marked = null;
                reward = Reward.None;
                cooldownUntil = Time.time + (wings ? 35f : 30f);
                if (wings) wingsUntil = Time.time + WingsDuration;
                else rushAt = Time.time + .22f;
                HighwayActionDirector.RareMessage(wings ? $"WINGSUIT {WingsDuration}s / DRAG & RELEASE" : "BOUNCE RUSH!",wings ? Color.cyan : Color.yellow);
                return;
            }
            if (!CanOffer) { perfectRow = 0; return; }
            perfectRow = result.Perfect ? perfectRow+1 : 0;
            if (result.Combo >= RushChain) Offer(Reward.Rush);
            else if (perfectRow >= PerfectStreak) Offer(Reward.Wings);
        }

        internal void Tick()
        {
            if (playerController == null || Time.deltaTime <= 0 || GameSessionManager.Instance == null ||
                GameSessionManager.Instance.CurrentState != SessionState.Playing) return;
            var road = HighwayActionDirector.Instance;
            bool riding = playerController.CurrentState == playerController.RidingState &&
                playerController.CurrentVehicle != null && !playerController.CurrentVehicle.IsRampAirborne;
            if (rushAt > 0 && Time.time >= rushAt && riding && road?.TurnInputActive != true)
            {
                var first = NextStuntCar(playerTransform.position,false);
                if (first == null) return;
                rushAt = 0;
                playerController.JumpingState.StartRush(first);
                return;
            }
            if (reward == Reward.None || Time.time < announceAt) return;
            if (marked != null)
            {
                if (MarkedRide == null || marked.transform.position.z < playerTransform.position.z - 5f)
                {
                    marked = null;
                    cooldownUntil = Time.time + (RushOffer ? 8f : 35f);
                    reward = Reward.None;
                }
                return;
            }
            if (!riding || road?.RareRoadBusy == true) return;
            marked = NextStuntCar(playerTransform.position,true);
            if (marked == null) { announceAt = Time.time + .3f; return; }
            version = marked.SpawnVersion;
            HighwayActionDirector.RareMessage(RushOffer ? "CATCH THE GOLD BOLT!" : "CATCH THE BLUE WINGS!", RushOffer ? Color.yellow : Color.cyan);
        }

        // Only target visible, existing traffic. Never materialize a car under a jump.
        internal BaseVehicle NextStuntCar(Vector3 from, bool offer)
        {
            BaseVehicle best = null;
            float cost = float.MaxValue;
            float goal = offer ? 25f : 12f;
            var road = HighwayActionDirector.Instance;
            foreach (var v in activeVehicles)
            {
                if (v == null || !v.isActiveAndEnabled || !v.CanBeHijacked || v.IsPlayerHijacked ||
                    v == playerController.CurrentVehicle || road?.Reserved(v.transform.position.z) == true) continue;
                Vector3 delta = v.transform.position - from;
                if (delta.z < (offer ? 19 : 6) || delta.z > (offer ? 34 : 28)) continue;
                if (v.TryGetComponent<RodeoCaptureTag>(out var tag) && tag.IsActiveCaptureTarget) continue;
                if(offer && RushOffer && NextStuntCar(v.transform.position,false)==null) continue;
                float weight = Mathf.Abs(delta.z-goal) + Mathf.Abs(delta.x)*1.25f;
                if (weight < cost) { best = v; cost = weight; }
            }
            return best;
        }
    }
}
