using System;
using HijackHighway.Core;
using HijackHighway.Core.Events;
using HijackHighway.Core.Input;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.CrashPhotos;
using UnityEngine;

namespace HijackHighway.Gameplay.Player
{
    /// <summary>
    /// Player Controller context class managing Finite State Machine (FSM).
    /// Supports dynamic starting vehicle swapping, mid-air stunt trail, and Second-Chance Revive.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        [Header("Starting Vehicle")]
        [SerializeField] private BaseVehicle initialVehicle;

        [Header("Event Channels")]
        [SerializeField] private VoidEventChannelSO onPlayerDiedChannel;

        public static event Action OnPlayerDiedGlobal;
        public static event Action<PlayerController, CrashFailureReason, BaseVehicle> OnPlayerFailedGlobal;
        public static event Action OnPlayerJumpedGlobal;
        public static event Action<CatchFeedback> OnCatchLanded;
        public static event Action OnPlayerRevivedGlobal;

        internal TrafficSpawner Traffic { get; set; }
        public BaseVehicle CurrentVehicle { get; private set; }
        public IInputService InputService { get; private set; }

        public PlayerBaseState CurrentState { get; private set; }
        public RidingState RidingState { get; private set; }
        public SlowMoJumpingState JumpingState { get; private set; }
        public FallingState FallingState { get; private set; }
        public DeadState DeadState { get; private set; }

        public event Action<PlayerBaseState> OnStateChanged;

        public PlayerVisualAnimator VisualAnimator { get; private set; }

        private Vector3 initialLocalScale;

        private void Awake()
        {
            initialLocalScale = transform.localScale;
            RidingState = new RidingState(this);
            JumpingState = new SlowMoJumpingState(this);
            FallingState = new FallingState(this);
            DeadState = new DeadState(this);

            if (TryGetComponent<TrailRenderer>(out var legacyTrail)) legacyTrail.enabled = false;

            VisualAnimator = GetComponent<PlayerVisualAnimator>();
            if (VisualAnimator == null)
            {
                VisualAnimator = gameObject.AddComponent<PlayerVisualAnimator>();
            }
        }

        // Only the completed dive enters here. Spawning, swapping and reviving also
        // enter RidingState, but must never play a landing or eject a driver.
        internal void LandCatch(BaseVehicle vehicle, CatchLock locked, float airborneSeconds)
        {
            SetCurrentVehicle(vehicle);
            TransitionToState(RidingState);
            // Score completed transfers only. Spawn and revive also enter RidingState.
            var score = ScoreManager.Instance;
            vehicle.ApplyLandingStunts();
            float fuel = RidingState.LastHijackRemainingFuelRatio;
            bool perfect = locked.Perfect;
            if (score != null) score.RecordCatch(fuel, airborneSeconds, locked);
            var result = new CatchFeedback(vehicle, fuel, locked.Combo, perfect, locked.Stunt, locked.PerfectRow);
            if (VisualAnimator)
            {
                VisualAnimator.LandingPower = result.Strength;
                VisualAnimator.PerfectLanding = perfect;
            }
            vehicle.PlayCatchLanding(result.Strength);
            OnCatchLanded?.Invoke(result);
            if (CurrentState == RidingState) RidingState.Skill.Catch(perfect);
        }

        private void Start()
        {
            EnsureDependencies();
        }

        private void Update()
        {
            if (CurrentState == null)
            {
                EnsureDependencies();
            }

            CurrentState?.Update();

            // Subtle breathing/crouch bob only when using legacy static mesh (disabled when real Animator is active)
            bool hasAnimator = VisualAnimator != null && VisualAnimator.HasAnimatedVisual;
            if (!hasAnimator && CurrentState == RidingState && BaseVehicle.GlobalSpeedScale > 0.05f)
            {
                float squash = 1.0f + Mathf.Sin(Time.time * 14f) * 0.035f;
                transform.localScale = new Vector3(initialLocalScale.x, initialLocalScale.y * squash, initialLocalScale.z);
            }
            else
            {
                transform.localScale = initialLocalScale;
            }
        }

        private void FixedUpdate()
        {
            CurrentState?.FixedUpdate();
        }

        public void EnsureDependencies()
        {
            if (InputService == null)
            {
                if (ServiceLocator.TryGet<IInputService>(out var input))
                {
                    InputService = input;
                }
                else
                {
                    var existing = FindFirstObjectByType<MobileInputService>();
                    InputService = existing != null ? existing : gameObject.AddComponent<MobileInputService>();
                }
            }

            if (CurrentVehicle == null)
            {
                if (initialVehicle != null)
                {
                    SetCurrentVehicle(initialVehicle);
                }
                else
                {
                    var allVehicles = FindObjectsByType<BaseVehicle>(FindObjectsSortMode.None);
                    if (allVehicles != null && allVehicles.Length > 0)
                    {
                        BaseVehicle closest = null;
                        float minDst = float.MaxValue;
                        foreach (var v in allVehicles)
                        {
                            if (!v.CanBeHijacked) continue;
                            float d = Vector3.Distance(transform.position, v.transform.position);
                            if (d < minDst)
                            {
                                minDst = d;
                                closest = v;
                            }
                        }

                        if (closest != null)
                        {
                            initialVehicle = closest;
                            SetCurrentVehicle(closest);
                        }
                    }
                }
            }

            if (CurrentVehicle != null && CurrentState == null)
            {
                TransitionToState(RidingState);
            }
        }

        public void SwapStartingVehicle(BaseVehicle newStartVehicle)
        {
            if (newStartVehicle == null) return;
            // RidingState.Exit removes the crash listener from the current car.
            bool riding = CurrentState == RidingState;
            if (riding) RidingState.Exit();
            initialVehicle = newStartVehicle;
            SetCurrentVehicle(newStartVehicle);
            if (riding) RidingState.Enter();
            else TransitionToState(RidingState);
        }

        public void JumpToVehicle(BaseVehicle target)
        {
            if (BaseVehicle.GlobalSpeedScale <= 0.05f) return;
            if (target == null || !target.CanBeHijacked || target == CurrentVehicle) return;

            JumpingState.SetExplicitTarget(target);
            TransitionToState(JumpingState);
        }

        internal string RunEndReason { get; private set; } = "RUN OVER";
        public CrashFailureReason LastFailureReason { get; private set; } = CrashFailureReason.Collision;

        internal void FailPoliceExit()
        {
            if (CurrentState == DeadState || CurrentState == FallingState) return;
            TransitionToState(FallingState, true);
        }

        public void TransitionToState(PlayerBaseState newState) => TransitionToState(newState, false);

        private void TransitionToState(PlayerBaseState newState, bool missedExit)
        {
            if (newState == null || newState == CurrentState) return;

            bool enteringFailure = newState == FallingState;
            BaseVehicle missedVehicle = null;

            if (enteringFailure)
            {
                if (missedExit)
                {
                    LastFailureReason = CrashFailureReason.Collision;
                    RunEndReason = "MISSED EXIT";
                }
                else if (CurrentState == JumpingState)
                {
                    missedVehicle = JumpingState.LastMissedVehicle;
                    if (JumpingState.HadCatchOpportunity)
                    {
                        LastFailureReason = CrashFailureReason.MissedCatch;
                        RunEndReason = "MISSED THE CATCH";
                    }
                    else
                    {
                        LastFailureReason = CrashFailureReason.FailedJump;
                        RunEndReason = "FAILED JUMP";
                    }
                }
                else
                {
                    var fuel = CurrentVehicle != null ? CurrentVehicle.GetComponent<VehicleRageController>() : null;
                    if (fuel != null && (fuel.IsDepleted || fuel.FuelNormalized <= 0.001f))
                    {
                        LastFailureReason = CrashFailureReason.OutOfFuel;
                        RunEndReason = "OUT OF FUEL";
                    }
                    else
                    {
                        LastFailureReason = CrashFailureReason.Collision;
                        RunEndReason = "VEHICLE CRASHED";
                    }
                }
            }

            CurrentState?.Exit();
            CurrentState = newState;
            CurrentState.Enter();

            if (newState == JumpingState)
            {
                OnPlayerJumpedGlobal?.Invoke();
            }

            OnStateChanged?.Invoke(CurrentState);

            if (enteringFailure)
            {
                OnPlayerFailedGlobal?.Invoke(this, LastFailureReason, missedVehicle);
            }
        }

        private int rideGeneration;

        public void SetCurrentVehicle(BaseVehicle vehicle)
        {
            CurrentVehicle = vehicle;
            rideGeneration = vehicle != null ? vehicle.SpawnVersion : -1;
        }

        public void NotifyPlayerDied()
        {
            if (onPlayerDiedChannel != null)
            {
                onPlayerDiedChannel.RaiseEvent();
            }
            OnPlayerDiedGlobal?.Invoke();
        }

        /// <summary>
        /// Second-Chance Revive: Places player back onto an operational vehicle with 3s shield.
        /// </summary>
        internal bool TryRevivePlayer()
        {
            if (CurrentState != DeadState) return false;
            BaseVehicle car = CurrentVehicle;
            // A pooled instance can already represent a different car, or be far from the crash.
            if (car == null || !car.isActiveAndEnabled || car.SpawnVersion != rideGeneration ||
                car.Wrecked || car.IsOncomingTraffic || car.IsRampAirborne ||
                Mathf.Abs(car.transform.position.z - transform.position.z) > 5f)
            {
                var spawner = Traffic != null ? Traffic : FindFirstObjectByType<TrafficSpawner>();
                car = spawner != null ? spawner.SpawnEmergencyReviveVehicle(transform.position) : null;
            }
            if (car == null || !car.isActiveAndEnabled || car.Wrecked) return false;
            SetCurrentVehicle(car);
            car.RestoreForRevive();
            transform.SetPositionAndRotation(car.RiderPosition, Quaternion.identity);
            TransitionToState(RidingState);
            OnPlayerRevivedGlobal?.Invoke();
            return true;
        }
    }
}
