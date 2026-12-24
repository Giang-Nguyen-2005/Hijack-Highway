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
        private const int GrappleDuration = 9;
        internal const int WideStreak = 2;
        private readonly PlayerController playerController;
        private readonly Transform playerTransform;
        private readonly List<BaseVehicle> activeVehicles;

        internal RareRideController(PlayerController player, Transform origin, List<BaseVehicle> vehicles)
        {
            playerController = player;
            playerTransform = origin;
            activeVehicles = vehicles;
        }

        private enum Reward { None, Wings, Rush, Grapple }
        private static readonly Reward[] Rotation = { Reward.Rush, Reward.Wings, Reward.Grapple };
        private Reward reward, lastGiven;
        private BaseVehicle marked;
        private int version, wideRow;
        private float cooldownUntil, announceAt, wingsUntil, rushAt, grappleUntil, lastCatchX;
        private bool hasLastCatch;
        internal bool WingsActive => Time.time < wingsUntil;
        internal void UseWings() => wingsUntil = 0f;
        internal bool GrappleActive => Time.time < grappleUntil;
        internal void UseGrapple() => grappleUntil = 0f;
        internal bool RushOffer => reward == Reward.Rush;
        /// 0 none, 1 wings, 2 rush, 3 grapple.
        internal int OfferKind => (int)reward;
        internal BaseVehicle MarkedRide => marked != null && marked.isActiveAndEnabled &&
            marked.SpawnVersion == version && marked.CanBeHijacked ? marked : null;
        internal bool ReservedRide => marked != null || rushAt > 0 ||
            (playerController != null && playerController.JumpingState != null &&
             (playerController.JumpingState.IsRush || playerController.JumpingState.IsSwinging ||
              playerController.JumpingState.IsSkyfangFlight));

        internal void Reset()
        {
            reward = lastGiven = Reward.None;
            marked = null;
            wideRow = 0;
            hasLastCatch = false;
            wingsUntil = rushAt = cooldownUntil = grappleUntil = 0;
        }

        private bool CanOffer => !ScoreManager.IntroRoute && reward == Reward.None && Time.time >= cooldownUntil && rushAt <= 0;
        internal void PerfectEscapeReward()
        {
            if (CanOffer) Offer(Reward.Rush);
        }

        private void Offer(Reward kind)
        {
            reward = kind;
            wideRow = 0;
            announceAt = Time.time + 1.2f;
        }

        internal void OnCatch(CatchFeedback result)
        {
            // A wide catch lands a lane or more away from the previous ride.
            float x = result.Vehicle != null ? result.Vehicle.transform.position.x : 0f;
            bool wide = hasLastCatch && Mathf.Abs(x - lastCatchX) >= 3f;
            lastCatchX = x;
            hasLastCatch = true;
            if (result.Vehicle == MarkedRide && result.Vehicle != null)
            {
                var kind = reward;
                marked = null;
                reward = Reward.None;
                lastGiven = kind;
                cooldownUntil = Time.time + (kind == Reward.Rush ? 30f : 35f);
                switch (kind)
                {
                    case Reward.Wings:
                        wingsUntil = Time.time + WingsDuration;
                        HighwayActionDirector.RareMessage($"WINGSUIT {WingsDuration}s / DRAG & RELEASE", Color.cyan);
                        break;
                    case Reward.Grapple:
                        grappleUntil = Time.time + GrappleDuration;
                        GrappleRig.Ensure(playerController);
                        HighwayActionDirector.RareMessage("SKY SWING / RELEASE TO LAUNCH", GrappleTint);
                        break;
                    default:
                        rushAt = Time.time + .22f;
                        HighwayActionDirector.RareMessage("BOUNCE RUSH!", Color.yellow);
                        break;
                }
                return;
            }
            if (!CanOffer) { wideRow = 0; return; }
            wideRow = wide ? wideRow+1 : 0;
            bool rush = result.Combo >= RushChain, wings = result.PerfectRow >= PerfectStreak, grapple = wideRow >= WideStreak;
            // Rotate so a long combo cannot hand out Bounce Rush every time.
            int start = System.Array.IndexOf(Rotation, lastGiven) + 1;
            for (int i = 0; i < Rotation.Length; i++)
            {
                var kind = Rotation[(start + i) % Rotation.Length];
                if ((kind == Reward.Rush && rush) || (kind == Reward.Wings && wings) || (kind == Reward.Grapple && grapple))
                {
                    Offer(kind);
                    return;
                }
            }
        }

        internal static readonly Color GrappleTint = new Color(.55f, 1f, .3f);

        private static bool CanHook(BaseVehicle car, Vector3 from)
        {
            if (car == null || !car.isActiveAndEnabled || !car.CanBeHijacked ||
                car.IsPlayerHijacked || car.IsRampAirborne || car.RoofPivot == null) return false;
            Vector3 gap = car.RoofPivot.position - from;
            if (Mathf.Abs(gap.x) > 14f ||
                HighwayActionDirector.Instance?.Reserved(car.transform.position.z) == true) return false;
            return !car.TryGetComponent<RodeoCaptureTag>(out var tag) || !tag.IsActiveCaptureTarget;
        }

        internal BaseVehicle SkyLanding(Vector3 from)
        {
            BaseVehicle best = null;
            float cost = float.MaxValue;
            foreach (var car in activeVehicles)
            {
                if (car == null || car.RoofPivot == null) continue;
                Vector3 gap = car.RoofPivot.position - from;
                if (gap.z < 1f || gap.z > 60f || !CanHook(car, from)) continue;
                float weight = Mathf.Abs(gap.z - 14f) + Mathf.Abs(gap.x) * 1.4f;
                if (weight < cost) { best = car; cost = weight; }
            }
            return best;
        }

        internal void Tick()
        {
            if (playerController == null || Time.deltaTime <= 0 || GameSessionManager.Instance == null ||
                GameSessionManager.Instance.CurrentState != SessionState.Playing) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Test shortcuts: G grants Grapple, W grants Blue Wings at once.
            if (UnityEngine.InputSystem.Keyboard.current?.gKey.wasPressedThisFrame == true)
            {
                grappleUntil = Time.time + GrappleDuration;
                GrappleRig.Ensure(playerController);
                HighwayActionDirector.RareMessage("SKY SWING / RELEASE TO LAUNCH", GrappleTint);
            }
            if (UnityEngine.InputSystem.Keyboard.current?.wKey.wasPressedThisFrame == true)
            {
                wingsUntil = Time.time + WingsDuration;
                HighwayActionDirector.RareMessage($"WINGSUIT {WingsDuration}s / DRAG & RELEASE", Color.cyan);
            }
#endif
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
            if (reward == Reward.Grapple)
            {
                GrappleRig.Ensure(playerController);
                HighwayActionDirector.RareMessage("CATCH THE GREEN HOOK!", GrappleTint);
            }
            else HighwayActionDirector.RareMessage(RushOffer ? "CATCH THE GOLD BOLT!" : "CATCH THE BLUE WINGS!", RushOffer ? Color.yellow : Color.cyan);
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
