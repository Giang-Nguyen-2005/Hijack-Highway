using HijackHighway.Core;
using HijackHighway.Core.Input;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    /// <summary>
    /// Player state when riding on top of a vehicle.
    /// Enforces a brief 1.15s post-landing grip rhythm so players actually drive each hijacked car
    /// instead of spamming mid-air jumps continuously.
    /// </summary>
    public class RidingState : PlayerBaseState
    {
        internal readonly RideSkill Skill = new RideSkill();
        private bool isSubscribed;
        private float rideElapsedUnscaled;
        private const float ReleaseWindow = .12f;
        // Lifting a finger that held the wheel this long always jumps: right away, or as soon as the grip ends.
        private const float DriveHold = .2f;
        private float heldOnRide;
        private BaseVehicle pendingRide;
        private int pendingVersion;

        private BaseVehicle queuedTarget;
        private int queuedVersion;

        internal void CancelRelease()
        {
            pendingRide = queuedTarget = null;
        }

        private void ConsumeRelease()
        {
            if (!pendingRide) return;
            var input=Controller.InputService;
            if (Controller.CurrentVehicle!=pendingRide || pendingVersion!=pendingRide.SpawnVersion ||
                !pendingRide.IsOperational || !pendingRide.IsPlayerHijacked ||
                input==null || !input.IsInputEnabled || input.IsHoldingTouch ||
                HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.TurnInputActive==true)
            {
                CancelRelease();
                return;
            }
            if (!IsJumpReady) return;
            var target = queuedTarget;
            CancelRelease();
            if (target && target.SpawnVersion == queuedVersion && InTapRange(target))
                Controller.JumpToVehicle(target);
            else if (ReferenceEquals(target, null))
                HandleJumpRequested();
            // A recycled or departed target cancels the tap instead of forcing a blind jump.
        }
        private float lastHijackRemainingFuelRatio = 1.0f;

        public float LastHijackRemainingFuelRatio => lastHijackRemainingFuelRatio;
        public bool IsJumpReady => rideElapsedUnscaled >= GameConstants.POST_LANDING_JUMP_COOLDOWN;

        public RidingState(PlayerController controller) : base(controller) { }

        public override void Enter()
        {
            CancelRelease();
            heldOnRide = 0f;
            rideElapsedUnscaled = 0.0f;
            Skill.Reset(Controller.CurrentVehicle);

            if (Controller.CurrentVehicle != null)
            {
                Controller.CurrentVehicle.OnHijacked();
                Controller.CurrentVehicle.OnVehicleCrashed += HandleVehicleCrashed;
            }

            SubscribeInput();
        }

        public override void Exit()
        {
            CancelRelease();
            if (Controller.CurrentVehicle != null)
            {
                var rage = Controller.CurrentVehicle.GetComponent<VehicleRageController>();
                lastHijackRemainingFuelRatio = rage != null ? rage.FuelNormalized : 1.0f;
                Controller.CurrentVehicle.OnVehicleCrashed -= HandleVehicleCrashed;
            }
            UnsubscribeInput();
        }

        private void HandleVehicleCrashed(BaseVehicle vehicle)
        {
            Controller.TransitionToState(Controller.FallingState);
        }

        public override void Update()
        {
            if (!isSubscribed && Controller.InputService != null)
            {
                SubscribeInput();
            }

            if (BaseVehicle.GlobalSpeedScale > 0.05f && Time.timeScale > 0f)
            {
                rideElapsedUnscaled += Time.unscaledDeltaTime;
                if (Controller.InputService?.IsHoldingTouch == true) heldOnRide += Time.unscaledDeltaTime;
                Skill.Tick(Controller);
            }

            if (Controller.CurrentVehicle != null)
            {
                Controller.transform.position = Controller.CurrentVehicle.RiderPosition;
                Controller.transform.rotation = Controller.CurrentVehicle.RiderRotation;
            }
            if (Time.timeScale > 0f && BaseVehicle.GlobalSpeedScale > .05f &&
                Controller.CurrentState == this) ConsumeRelease();
        }

        private void SubscribeInput()
        {
            if (isSubscribed || Controller.InputService == null) return;

            Controller.InputService.OnSteerInput += HandleSteerInput;
            Controller.InputService.OnTouchStarted += HandleTouchStarted;
            Controller.InputService.OnJumpRequested += HandleJumpRequested;
            Controller.InputService.OnVehicleClicked += HandleVehicleClicked;
            isSubscribed = true;
        }

        private void UnsubscribeInput()
        {
            if (!isSubscribed || Controller.InputService == null) return;

            Controller.InputService.OnSteerInput -= HandleSteerInput;
            Controller.InputService.OnTouchStarted -= HandleTouchStarted;
            Controller.InputService.OnJumpRequested -= HandleJumpRequested;
            Controller.InputService.OnVehicleClicked -= HandleVehicleClicked;
            isSubscribed = false;
        }

        private void HandleTouchStarted()
        {
            CancelRelease();
            heldOnRide = 0f;
        }

        private void HandleSteerInput(float deltaX)
        {
            if (HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.TryTurn(deltaX) == true) return;
            if (Time.timeScale > 0f && Controller.CurrentVehicle != null)
            {
                Controller.CurrentVehicle.Steer(deltaX * ThumbGain(deltaX));
            }
        }

        private float swipeSpeed, lastSwipe;

        // Lifting the finger jumps, so a thumb can never take a second grip: the whole road has to fit in one short swipe.
        // A slow drag stays fine for lining up behind a car, a quick one reaches further. Keys keep their own speed.
        private float ThumbGain(float deltaX)
        {
            if (Controller.InputService?.IsHoldingTouch != true) return 1f;
            float now = Time.unscaledTime;
            float speed = Mathf.Abs(deltaX) / Mathf.Clamp(Time.unscaledDeltaTime, .008f, .05f);
            swipeSpeed = now - lastSwipe > .12f ? speed * .5f : Mathf.Lerp(swipeSpeed, speed, .5f);
            lastSwipe = now;
            return Mathf.Lerp(1.2f, 1.85f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.3f, 1.6f, swipeSpeed)));
        }

        private void HandleJumpRequested()
        {
            if (HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.TurnInputActive == true) return;
            if (BaseVehicle.GlobalSpeedScale <= 0.05f || HijackHighway.Gameplay.Environment.FirstDrive.HoldsJump) return;

            if (!CanLeaveNow())
            {
                // Preserve the cooldown. Remember the end of a drive, or a tap just before the grip ends.
                if ((heldOnRide >= DriveHold ||
                     GameConstants.POST_LANDING_JUMP_COOLDOWN - rideElapsedUnscaled <= ReleaseWindow) &&
                    Controller.CurrentVehicle)
                {
                    pendingRide = Controller.CurrentVehicle;
                    pendingVersion = pendingRide.SpawnVersion;
                }
                return;
            }

            Controller.TransitionToState(Controller.JumpingState);
        }

        private bool CanLeaveNow()
        {
            if (IsJumpReady) return true;
            var car = Controller.CurrentVehicle;
            return car && car.TryGetComponent<VehicleRageController>(out var tank) &&
                tank.FuelNormalized <= .25f;
        }

        private bool InTapRange(BaseVehicle car)
        {
            if (!car || !car.isActiveAndEnabled || car == Controller.CurrentVehicle || !car.CanBeHijacked)
                return false;
            Vector3 gap = car.transform.position - Controller.transform.position;
            return Mathf.Abs(gap.x) <= 5.2f && gap.z > 1.5f && gap.z <= GameConstants.CONE_SWEEP_RADIUS_METERS;
        }

        private void HandleVehicleClicked(BaseVehicle clickedVehicle)
        {
            if (HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.TurnInputActive==true ||
                HijackHighway.Gameplay.Environment.FirstDrive.Active) return;
            if (Time.timeScale <= 0f || BaseVehicle.GlobalSpeedScale <= .05f || !InTapRange(clickedVehicle)) return;
            if (CanLeaveNow())
            {
                Controller.JumpToVehicle(clickedVehicle);
                return;
            }
            // MobileInputService sends the release immediately after a tap if still riding.
            // Preserve its selected car for the same short window as a normal release.
            if (GameConstants.POST_LANDING_JUMP_COOLDOWN - rideElapsedUnscaled <= ReleaseWindow)
            {
                queuedTarget = clickedVehicle;
                queuedVersion = clickedVehicle.SpawnVersion;
            }
        }
    }
}
