using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Mechanics
{
    /// <summary>
    /// Action-Packed Portrait Mobile Camera Controller:
    /// - SmoothDamp tracking along X and Z axes
    /// - Dynamic FOV Kick (60 -> 74 deg) during Boost, Fever Rush, Sports Car speed, and Ramp Jumps!
    /// - Smooth Roll Banking when steering hard or drifting through sweeping Highway Curves
    /// - Procedural Camera Shake for hijacks, ramp landings, cannon blasts, and crashes
    /// </summary>
    public class CameraController : MonoBehaviour
    {
        public static CameraController Instance { get; private set; }

        [Header("Target Tracking")]
        [SerializeField] private Transform targetTransform;
        [SerializeField] private Vector3 offset = new Vector3(0.0f, 8.0f, -10.0f);
        [SerializeField] private float smoothTimeZ = 0.15f;
        [SerializeField] private float smoothTimeX = 0.25f;

        [Header("Dynamic Speed Feel (FOV & Banking)")]
        [SerializeField] private float baseFov = 60.0f;
        [SerializeField] private float maxBoostFov = 74.0f;
        [SerializeField] private float fovSmoothSpeed = 5.5f;
        [SerializeField] private float maxBankRollAngle = 4.5f;

        [Header("Camera Shake Config")]
        [SerializeField] private float defaultShakeDuration = 0.3f;
        [SerializeField] private float defaultShakeMagnitude = 0.4f;

        private Camera cachedCamera;
        [Header("Rope swing view"), Range(0f, .5f)]
        [SerializeField] private float ropeCloser = .24f;
        private float ropeNear;
        private PlayerController playerController;
        private Vector3 velocity;
        private float shakeTimer, shakeDuration;
        private float recordPulse;
        public void CelebrateRecord() => recordPulse = .55f;
        private float currentShakeMagnitude;
        private float basePitchEuler;
        private float baseYawEuler;
        private float chaseLift, routeLift, leadX, leadZ, verticalTrim, skyPitch, skyYaw;
        private bool inFlight => playerController != null && playerController.JumpingState != null &&
            playerController.CurrentState == playerController.JumpingState;
        private float currentBankRoll;
        private float externalCurveBankTarget;
        private float catchTime = 1f;
        private float catchStrength;
        private Vector3 previousImpulse;

        // Where the lens rides behind the runner; the shark skill hands it back there.
        internal Vector3 HomeOffset => offset;
        internal Vector3 HomeForward => Quaternion.Euler(basePitchEuler, baseYawEuler, 0f) * Vector3.forward;
        internal float HomeFov => baseFov;

        public void PlayCatchImpulse(float strength)
        {
            catchStrength = Mathf.Clamp01(strength);
            catchTime = 0f;
        }

        private void Awake()
        {
            Instance = this;
            cachedCamera = GetComponent<Camera>();
            if (cachedCamera != null) baseFov = cachedCamera.fieldOfView;

            Vector3 euler = transform.rotation.eulerAngles;
            basePitchEuler = euler.x;
            baseYawEuler = euler.y;
        }

        private void Start()
        {
            playerController = FindFirstObjectByType<PlayerController>();
            if (targetTransform == null && playerController != null)
            {
                targetTransform = playerController.transform;
            }
        }

        internal void ResetTurnVelocity()
        {
            previousImpulse=velocity=Vector3.zero;
            currentBankRoll=shakeTimer=leadX=leadZ=verticalTrim=skyPitch=skyYaw=0;
            catchTime=1;
        }

        private void LateUpdate()
        {
            if (HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.ShowingTurn == true) return;
            if (targetTransform == null) return;
            bool frozen = Time.timeScale <= 0f;
            if (frozen && (GameSessionManager.Instance == null || !GameSessionManager.Instance.IsImpactFrozen)) return;
            if (inFlight && playerController.JumpingState.IsSkyfangFlight) { FollowShark(playerController.JumpingState.Hunt, frozen); return; }
            // Remove the last presentation offset before smoothing the next frame.
            Vector3 follow = transform.position - previousImpulse;
            previousImpulse = Vector3.zero;

            // 1. Compute smoothed target follow position (raise Y gently when car launches off a Ramp!)
            var police = HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance;
            float ease = 1-Mathf.Exp(-Time.deltaTime*3.8f);
            chaseLift = Mathf.Lerp(chaseLift,police!=null && police.InPursuit ? 1 : 0,ease);
            routeLift = Mathf.Lerp(routeLift,police!=null && police.EscapeOpen ? 1 : 0,ease);
            // Ordinary flight advances in real time even at .22 game speed.
            // Keep the road and landing ring framed without copying the whole vertical arc.
            var ride = playerController != null ? playerController.CurrentVehicle : null;
            bool riding = ride != null && ride.IsPlayerHijacked && playerController.CurrentState == playerController.RidingState;
            bool flying = inFlight;
            float dt = frozen ? 0f : Mathf.Min(.055f,Time.unscaledDeltaTime);
            float lateral = 0f, forward = 0f, trim = 0f;
            if (flying)
            {
                var jump = playerController.JumpingState;
                lateral = Mathf.Clamp(jump.Bank,-1f,1f)*.7f;
                forward = jump.IsRush ? 1.6f : 1.05f + .7f*jump.LaunchSpeed;
                trim = jump.FlightLift * 2.55f;
                if (jump.IsSwinging)
                {
                    // Preserve the horizon across alternating anchors. Leave room on the outside lane.
                    float cine = jump.ChaseBlend;
                    float shoulder = 2.35f * cine;
                    float roadBias = Mathf.Clamp(targetTransform.position.x * .23f, -1.55f, 1.55f);
                    lateral = jump.Bank * .55f + shoulder - roadBias * cine;
                    forward = Mathf.Lerp(.55f, -4.9f, cine) - .95f * jump.SwingLaunch
                        + 1.05f * jump.OpeningSweep;
                    trim = Mathf.Max(0f, targetTransform.position.y - 2f) * .66f
                        - 1.9f * cine + .4f * jump.SwingLoad - .32f * jump.SwingLaunch
                        + .85f * jump.OpeningSweep + .24f * jump.LiftKick;
                }
                if (jump.IsDivingToTarget)
                {
                    Vector3 toRoof = jump.LandingRingCenter - targetTransform.position;
                    lateral = Mathf.Clamp(toRoof.x*.38f,-1.45f,1.45f);
                    forward += Mathf.Clamp(toRoof.z*.18f,0f,2.6f);
                    forward *= 1f - .65f*jump.DiveProgress;
                }
            }
            else if (riding)
            {
                lateral = Mathf.Clamp(ride.Velocity.x*.057f,-.78f,.78f);
                forward = Mathf.InverseLerp(18f,41f,ride.CurrentForwardSpeed)*1.8f;
                trim = ride.RampLift*.46f;
            }
            leadX = Mathf.Lerp(leadX,lateral,1f-Mathf.Exp(-dt*7f));
            leadZ = Mathf.Lerp(leadZ,forward,1f-Mathf.Exp(-dt*4.8f));
            verticalTrim = Mathf.Lerp(verticalTrim,trim,1f-Mathf.Exp(-dt*14f));
            Vector3 desiredPosition = targetTransform.position + offset +
                new Vector3(leadX,1.35f*chaseLift+1.9f*routeLift-verticalTrim,leadZ-2.2f*chaseLift);
            bool closing = flying && playerController.JumpingState.IsDivingToTarget;
            float newX = frozen ? follow.x : Mathf.SmoothDamp(follow.x,desiredPosition.x,ref velocity.x,
                closing ? smoothTimeX*.45f : flying ? smoothTimeX*.7f : smoothTimeX,Mathf.Infinity,dt);
            float newZ = frozen ? follow.z : Mathf.SmoothDamp(follow.z,desiredPosition.z,ref velocity.z,
                closing ? smoothTimeZ*.65f : smoothTimeZ,Mathf.Infinity,dt);
            float newY = Mathf.Lerp(follow.y,desiredPosition.y,1f-Mathf.Exp(-dt*7.5f));

            Vector3 smoothedPos = new Vector3(newX, newY, newZ);

            // 2. Apply Camera Shake offset
            if (shakeTimer > 0f)
            {
                float decay = Mathf.Clamp01(shakeTimer / Mathf.Max(.001f, shakeDuration));
                // Continuous shake avoids frame-to-frame jumps and leaves gameplay RNG alone.
                float phase = (shakeDuration-shakeTimer)*Mathf.PI*2f;
                var shakeOffset = new Vector3(Mathf.Sin(phase*14f),.65f*Mathf.Sin(phase*19f),0)
                    * (Mathf.Min(currentShakeMagnitude,.34f)*decay*decay);
                previousImpulse += shakeOffset;
                shakeTimer -= Time.unscaledDeltaTime;
            }

            if (catchTime < 0.24f)
            {
                catchTime += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(catchTime / 0.24f);
                float punch = Mathf.Sin(2f * Mathf.PI * Mathf.Sqrt(t)) * (1f - t);
                previousImpulse += (-transform.up + transform.forward * 1.75f)
                    * (Mathf.Lerp(.22f, .55f, catchStrength) * punch);
            }
            // Kitsune Striker's tails and fox bring the lens closer along the same line of sight.
            // On the rope the lens keeps its angle and only steps closer, so the rider reads better inside a ring.
            bool roping = inFlight && playerController != null && playerController.JumpingState.IsSwinging && !playerController.JumpingState.FinalDrop;
            ropeNear = Mathf.MoveTowards(ropeNear, roping ? 1f : 0f, Time.unscaledDeltaTime / .7f);
            previousImpulse += (targetTransform.position + Vector3.up - smoothedPos) * Mathf.Max(HijackHighway.Gameplay.Player.KitsuneFoxfire.Near, ropeCloser * Mathf.SmoothStep(0f, 1f, ropeNear));
            transform.position = smoothedPos + previousImpulse;

            // 3. Dynamic FOV & Banking based on current vehicle speed, ramp airtime, Fever, and Highway Curves
            UpdateDynamicFovAndBank();
        }

        /// Skyfang Striker's skill films itself (SkyfangHunt.cs). The follow values are kept in step, so the usual view eases in from here.
        private void FollowShark(SkyfangHunt hunt, bool frozen)
        {
            if (frozen) return;
            previousImpulse = hunt.Shake;
            transform.SetPositionAndRotation(hunt.Eye + previousImpulse,
                Quaternion.LookRotation(hunt.Look - hunt.Eye) * Quaternion.Euler(0f, 0f, hunt.Bank));
            if (cachedCamera != null) cachedCamera.fieldOfView = hunt.Fov + hunt.Punch;
            var euler = transform.eulerAngles;
            skyPitch = Mathf.DeltaAngle(basePitchEuler, euler.x);
            skyYaw = Mathf.DeltaAngle(baseYawEuler, euler.y);
            currentBankRoll = hunt.Bank;
            velocity = hunt.EyeSpeed;
            leadX = leadZ = verticalTrim = shakeTimer = 0f;
            catchTime = 1f;
        }

        private void UpdateDynamicFovAndBank()
        {
            float targetFov = baseFov;
            float targetBank = externalCurveBankTarget;

            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            BaseVehicle currentCar = playerController != null ? playerController.CurrentVehicle : null;

            if (currentCar != null && currentCar.IsPlayerHijacked && !inFlight && BaseVehicle.GlobalSpeedScale > 0.05f)
            {
                float speed = currentCar.CurrentForwardSpeed;
                float speedRatio = Mathf.Clamp01((speed - 17.0f) / 22.0f);
                targetFov = Mathf.Lerp(baseFov, maxBoostFov, speedRatio);

                if (CasualUpgradeHelper.ActiveFeverPowerupTimer > 0f || currentCar.IsRampAirborne)
                {
                    targetFov = Mathf.Max(targetFov, baseFov + 10.5f);
                }

                // Subtle bank roll into turns
                float steerRoll = -Mathf.Clamp(currentCar.Velocity.x / 16f, -1f, 1f) * 1.3f;
                // Ease small steering corrections and add a little lean at highway speed.
                targetBank += steerRoll * Mathf.Lerp(.68f, 1.23f, speedRatio);
            }

            if (inFlight)
            {
                if (playerController.JumpingState.IsRush) targetFov = baseFov + 16f;
                var swing = playerController.JumpingState;
                if (swing.IsSwinging)
                {
                    float speedKick = Mathf.Max(3.2f * swing.SwingLoad, 2.6f * swing.SwingLaunch);
                    targetFov = baseFov + 3f + 4.5f * swing.ChaseBlend + swing.SkyLift
                        + speedKick + (swing.SuperLaunching ? 4f : 0f)
                        + 1.8f * swing.OpeningSweep + .9f * swing.LiftKick;
                    targetBank -= 1.45f * swing.AnchorSide * swing.SwingLoad;
                }
                float dive = playerController.JumpingState.DiveProgress;
                var flight = playerController.JumpingState;
                if (!flight.IsRush && !flight.IsSwinging)
                    targetFov += (3f + 7f * flight.LaunchSpeed + 4f * flight.FlightLift) *
                        (1f - .55f*Mathf.SmoothStep(0f,1f,dive));
                targetBank -= flight.Bank * 1.6f;
            }
            else if(playerController!=null && playerController.CurrentState==playerController.FallingState)
            {
                targetFov=baseFov-6;
                targetBank*=.3f;
            }

            targetFov = Mathf.Min(maxBoostFov+4,targetFov+4*chaseLift);
            if (recordPulse > 0f)
            {
                recordPulse = Mathf.Max(0f,recordPulse-Time.unscaledDeltaTime);
                if (playerController != null && playerController.CurrentState == playerController.RidingState)
                    targetFov += 2.6f*Mathf.Sin(Mathf.PI*recordPulse/.55f);
            }
            if (cachedCamera != null)
            {
                bool flying = inFlight;
                // Follow real-time flight and recoil even during the short impact slowdown.
                float step = flying || catchTime < .24f ? Time.unscaledDeltaTime : Time.deltaTime;
                if (catchTime < .18f && !flying)
                    targetFov -= 3.8f * catchStrength * Mathf.Sin(Mathf.PI * catchTime / .18f);
                cachedCamera.fieldOfView = Mathf.Lerp(cachedCamera.fieldOfView, targetFov,
                    1f - Mathf.Exp(-step * (flying ? 7f : catchTime < .24f ? 14f : fovSmoothSpeed)));
            }

            targetBank = Mathf.Clamp(targetBank, -maxBankRollAngle, maxBankRollAngle);
            currentBankRoll = Mathf.Lerp(currentBankRoll, targetBank, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 5.4f));
            float overhead = inFlight && playerController.JumpingState.FinalDrop ?
                Mathf.Sin(Mathf.PI * playerController.JumpingState.SwingProgress) : 0f;
            // While swinging, tilt up a little so the rider reads as high above the traffic, not skimming the roofs.
            bool swingCam = inFlight && playerController.JumpingState.IsSwinging;
            float framing = swingCam ? playerController.JumpingState.ChaseBlend : 0f;
            float pitchTarget = swingCam ? -1.7f * framing - 1.4f * playerController.JumpingState.SwingLoad
                + .9f * playerController.JumpingState.SwingLaunch + overhead * 4f
                : 0f;
            float turnEase = 1f - Mathf.Exp(-Time.unscaledDeltaTime * (framing < .99f ? 8f : 5f));
            skyPitch = Mathf.Lerp(skyPitch, pitchTarget, turnEase);
            skyYaw = Mathf.Lerp(skyYaw, -6.5f * framing, turnEase);
            transform.rotation = Quaternion.Euler(basePitchEuler + skyPitch, baseYawEuler + skyYaw, currentBankRoll);
        }

        /// <summary>
        /// Sets gentle banking angle when driving through a Highway Curve Event (-1 left, +1 right, 0 straight).
        /// </summary>
        public void SetCurveBankDirection(float normalizedCurveDir)
        {
            externalCurveBankTarget = -normalizedCurveDir * 3.8f;
        }

        public void TriggerShake(float duration = -1f, float magnitude = -1f)
        {
            shakeDuration = shakeTimer = duration > 0 ? duration : defaultShakeDuration;
            currentShakeMagnitude = magnitude > 0 ? magnitude : defaultShakeMagnitude;
        }

        public void SetTarget(Transform newTarget)
        {
            targetTransform = newTarget;
        }
    }
}
