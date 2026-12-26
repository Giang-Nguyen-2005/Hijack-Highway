using System.Collections.Generic;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// The first drive of a new player. Steer, jump and hijack come one by one, each only after the last one was done.
    /// Nothing on this road can end the run: the cars keep their distance, no fuel is used and no metres are counted.
    internal sealed class FirstDrive
    {
        internal enum Step { Steer, Jump, Catch }
        internal static FirstDrive Live { get; private set; }
        internal static bool Active => Live != null;

        /// A lifted finger only jumps when there is a car to land on.
        internal static bool HoldsJump => Live != null && !(Live.Now == Step.Jump && Live.LinedUp);

        internal const float Lead = 46f, Spacing = 23f;     // the cars start this far ahead of the player and of each other
        private const float Close = 12.5f, Reach = 16f;     // the gap a jump is made for, and the longest one that is offered
        private const int CoinGoal = 5;

        private readonly PlayerController player;
        private readonly List<BaseVehicle> cars;
        private int coins;
        private float inLane, steady;

        internal Step Now { get; private set; }
        internal BaseVehicle Target => cars[0];
        /// The coins and the first car use this lane, one beside the player's own.
        internal float Lane { get; }
        internal float Progress => Now == Step.Steer ? Mathf.Clamp01(Mathf.Max(coins / (float)CoinGoal, inLane / 2f)) : 1f;
        /// How far the car has to move sideways to be behind the target.
        internal float Side => Lane - player.transform.position.x;
        internal bool LinedUp { get; private set; }
        /// The landing ring is round the car, so a tap catches it.
        internal bool InRing { get; private set; }

        internal FirstDrive(PlayerController controller, List<BaseVehicle> convoy, float lane)
        {
            player = controller;
            cars = convoy;
            Lane = lane;
            Live = this;
            HighwayCoin.OnCoinCollectedGlobal += Collect;
            PlayerController.OnCatchLanded += Landed;
        }

        internal void End()
        {
            if (Live != this) return;
            Live = null;
            HighwayCoin.OnCoinCollectedGlobal -= Collect;
            PlayerController.OnCatchLanded -= Landed;
            foreach (var car in cars) if (car) car.RacePace(0f);
        }

        private void Collect(Vector3 at, int amount)
        {
            if (Mathf.Abs(Side) < 1.7f) coins++;
        }

        private void Landed(CatchFeedback feedback)
        {
            if (player.CurrentVehicle) player.CurrentVehicle.GrantTemporaryInvulnerability(3f);
            End();
        }

        internal void Tick()
        {
            if (BaseVehicle.GlobalSpeedScale < .05f) return;       // the lobby and the intro
            var ride = player.CurrentVehicle;
            bool flying = player.CurrentState == player.JumpingState;
            if (!ride || !Target || !Target.isActiveAndEnabled || !flying && player.CurrentState != player.RidingState) { End(); return; }
            float gap = Target.transform.position.z - player.transform.position.z;

            if (Now == Step.Steer)
            {
                if (!flying && Mathf.Abs(Side) < 1.3f) inLane += Time.deltaTime;
                if (Progress >= 1f) Now = Step.Jump;
            }
            // Easier to stay lined up than to get there, and neither for one moment only,
            // or a trembling thumb would switch the line on and off.
            bool ready = Now == Step.Jump && !flying && player.RidingState.IsJumpReady;
            bool behind = Mathf.Abs(Side) < (LinedUp ? 2.1f : 1.6f) && gap < (LinedUp ? Reach + 1.5f : Reach);
            steady = behind == LinedUp ? 0f : steady + Time.unscaledDeltaTime;
            if (!ready) { LinedUp = false; steady = 0f; }
            else if (steady > (LinedUp ? .35f : .12f)) { LinedUp = behind; steady = 0f; }
            if (flying) Now = Step.Catch;
            var jump = player.JumpingState;
            InRing = Now == Step.Catch && jump.CatchArmed && jump.CurrentCatchCandidate == Target &&
                jump.LandingRingCenter.z > Target.transform.position.z - .9f;

            // The convoy drives with the player and lets him close up once he can steer. In the air it runs like any traffic.
            float own = ride.CurrentForwardSpeed / BaseVehicle.GlobalSpeedScale;
            float pace = flying ? 9f : own + Mathf.Clamp((Now == Step.Steer ? Lead : Close) - gap, -12f, 8f);
            Target.RacePace(Mathf.Max(3f, pace));
            for (int i = 1; i < cars.Count; i++)
                if (cars[i]) cars[i].RacePace(Mathf.Max(3f, pace +
                    Mathf.Clamp(Target.transform.position.z + Spacing * i - cars[i].transform.position.z, -8f, 8f)));
        }
    }
}
