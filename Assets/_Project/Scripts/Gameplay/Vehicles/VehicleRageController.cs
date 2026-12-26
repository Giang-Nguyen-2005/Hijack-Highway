using System;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Core.Events;
using HijackHighway.Systems.Pool;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles
{
    /// <summary>
    /// Vehicle Rage Mechanic Controller.
    /// Manages fuel/durability decay while the Player is riding the vehicle.
    /// Fuel is budgeted once per ride so crossing a milestone never changes the gauge.
    /// </summary>
    [RequireComponent(typeof(BaseVehicle))]
    public class VehicleRageController : MonoBehaviour, IPoolable
    {
        [Header("Fuel Config")]
        [SerializeField] private float maxFuelSeconds = 10.0f;
        [SerializeField] private FloatEventChannelSO onFuelPercentChangedChannel;

        [Header("Burnout Grace Period")]
        [SerializeField] private float burnoutGraceSeconds = 3.0f;

        public static event Action<float> OnFuelChangedGlobal;

        private BaseVehicle vehicle;
        private float currentFuelSeconds;
        private bool isDepleted;
        private float burnoutTimer;
        private bool wasHijacked;

        public float EffectiveMaxFuel { get; private set; }
        private float graceDuration;
        internal bool FuelHeld => CasualUpgradeHelper.HoldFuel || HijackHighway.Gameplay.Environment.FirstDrive.Active;

        private void SetRideBudget()
        {
            // Preserve the relative tank ratings of the existing 9-15 second prefabs.
            float rating = Mathf.InverseLerp(9f, 15f, maxFuelSeconds);
            float seconds = Mathf.Lerp(4.6f, 6.4f, rating);
            int metres = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentDistanceScore : 0;
            if (ScoreManager.LearningControls) seconds += 1.4f;
            else seconds *= Mathf.Lerp(1f, .82f, Mathf.InverseLerp(880f, 2600f, metres));
            EffectiveMaxFuel = seconds * CasualUpgradeHelper.GetFuelDurationMultiplier();
            graceDuration = Mathf.Clamp(burnoutGraceSeconds, .1f, ScoreManager.LearningControls ? 1.6f : 1f);
            currentFuelSeconds = EffectiveMaxFuel;
        }
        public float MaxFuelSeconds => EffectiveMaxFuel;
        public float FuelNormalized => Mathf.Clamp01(currentFuelSeconds / Mathf.Max(0.1f, EffectiveMaxFuel));
        public bool IsDepleted => isDepleted;

        private void Awake()
        {
            vehicle = GetComponent<BaseVehicle>();
            SetRideBudget();
        }

        public void OnSpawn()
        {
            wasHijacked = false;
            RefillFuel();
        }

        public void OnDespawn()
        {
            wasHijacked = false;
        }

        private void Update()
        {
            if (vehicle == null) return;

            if (vehicle.IsPlayerHijacked && !wasHijacked)
            {
                RefillFuel();
            }
            wasHijacked = vehicle.IsPlayerHijacked;



            // Do not drain fuel while waiting on Tap-to-Start screen
            if (!vehicle.IsPlayerHijacked || !vehicle.IsOperational || BaseVehicle.GlobalSpeedScale <= 0.05f)
            {
                return;
            }

            // Keep exactly the remaining fuel, including a tank already in burnout.
            if (FuelHeld)
            {
                if (isDepleted)
                {
                    vehicle.SetBurnout(1f);
                    isDepleted = false;
                    burnoutTimer = 0f;
                }
                return;
            }
            if (HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.HasControl(vehicle)==true)
                return;

            if (!isDepleted)
            {
                // Once the exit is announced, keep a short reserve until steering returns.
                bool approaching = HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.OnExitApproach(vehicle) == true;
                // Never refill on launch. Hold only the final half-second until touchdown.
                float reserve = Mathf.Min(currentFuelSeconds,approaching ? 1.25f : vehicle.IsRampAirborne ? .5f : 0f);
                currentFuelSeconds = Mathf.Max(reserve, currentFuelSeconds - Time.deltaTime);
                float fuelPercent = FuelNormalized;

                if (onFuelPercentChangedChannel != null)
                {
                    onFuelPercentChangedChannel.RaiseEvent(fuelPercent);
                }
                OnFuelChangedGlobal?.Invoke(fuelPercent);

                if (currentFuelSeconds <= 0.0f)
                {
                    OnFuelDepleted();
                }
            }
            else
            {
                burnoutTimer += Time.deltaTime;
                float progress = Mathf.Clamp01(burnoutTimer / graceDuration);

                float speedMult = Mathf.Lerp(0.42f, 0.12f, progress);
                vehicle.SetBurnout(speedMult);

                OnFuelChangedGlobal?.Invoke(0.0f);

                if (burnoutTimer >= graceDuration)
                {
                    vehicle.FuelStop();
                }
            }
        }

        internal bool ApplyEmp()
        {
            if(!vehicle || !vehicle.IsPlayerHijacked || !vehicle.IsOperational ||
                vehicle.IsInvulnerable || FuelHeld || isDepleted || EffectiveMaxFuel<=0) return false;
            currentFuelSeconds=Mathf.Max(0,currentFuelSeconds-.25f*EffectiveMaxFuel);
            float value=FuelNormalized;
            onFuelPercentChangedChannel?.RaiseEvent(value);
            OnFuelChangedGlobal?.Invoke(value);
            if(currentFuelSeconds<=0) OnFuelDepleted();
            return true;
        }

        private void OnFuelDepleted()
        {
            isDepleted = true;
            currentFuelSeconds = 0.0f;
            burnoutTimer = 0.0f;

            vehicle.SetBurnout(0.42f);
            vehicle.NotifyFuelDepletedInternal();
        }

        public void InitializeFuel(float maxDuration)
        {
            maxFuelSeconds = Mathf.Max(3.0f, maxDuration);
            SetRideBudget();
            isDepleted = false;
            burnoutTimer = 0.0f;
        }

        public void RestoreFuel(float fraction)
        {
            if (vehicle == null || !vehicle.IsOperational || !vehicle.IsPlayerHijacked || fraction <= 0f) return;
            currentFuelSeconds = Mathf.Min(EffectiveMaxFuel, currentFuelSeconds + EffectiveMaxFuel * fraction);
            if (isDepleted) vehicle.SetBurnout(1f);
            isDepleted = false;
            burnoutTimer = 0f;
            float value = FuelNormalized;
            onFuelPercentChangedChannel?.RaiseEvent(value);
            OnFuelChangedGlobal?.Invoke(value);
        }

        public void RefillFuel()
        {
            SetRideBudget();
            isDepleted = false;
            burnoutTimer = 0.0f;
            if (vehicle != null && vehicle.IsOperational)
            {
                vehicle.SetBurnout(1.0f);
            }
            if (vehicle != null && vehicle.IsPlayerHijacked)
            {
                OnFuelChangedGlobal?.Invoke(1.0f);
            }
        }
    }
}
