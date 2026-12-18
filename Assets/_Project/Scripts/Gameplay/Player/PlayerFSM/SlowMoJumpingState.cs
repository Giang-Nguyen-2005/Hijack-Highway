using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    // Standard jump catches on press. Wingsuit reserves the drag for steering and catches on release.
    public class SlowMoJumpingState : PlayerBaseState
    {
        private const float AIR_GLIDE_DURATION = 1.60f;
        private const float AIR_GLIDE_DISTANCE = 25.0f;
        private const float AIR_PEAK_HEIGHT = 4.9f;
        private const float LANDING_RING_RADIUS = 3.05f;
        private const float RING_EDGE_FORGIVENESS = 0.50f;
        private const float RING_FORWARD_LEAD = 3.0f;
        private float diveDuration = .205f, diveArch;
        private const float TOUCH_ARM_DELAY = 0.08f;

        private BaseVehicle abandonedVehicle;
        private BaseVehicle explicitTarget;
        private BaseVehicle lockedDiveTarget;

        private Vector3 startJumpPos;
        private Vector3 diveStartPos;
        private float airTimer;
        private bool exitShield;
        private float catchBuffer;
        private BaseVehicle recentTarget;
        private int recentVersion;
        private float lastLockTime;
        private float diveTimer;
        private bool isDiving;
        private bool isSubscribed;

        private static readonly Collider[] scanBuffer = new Collider[24];

        public Vector3 LandingRingCenter { get; private set; }
        private float rangeScale, gloveBonus, desiredX, glideDuration;
        private int wingRank, targetVersion;
        public bool IsRush { get; private set; }
        internal int RushHops => rushHits;
        internal float RushHopSeconds => .48f - .042f*rushHits;
        private int rushHits;
        private float hopAge;
        internal static event System.Action<Vector3,bool> RushImpact;

        internal void StartRush(BaseVehicle first)
        {
            IsRush = true;
            rushHits = 0;
            explicitTarget = first;
            Controller.TransitionToState(this);
        }

        private void AimRush(BaseVehicle car)
        {
            SetTimeScale(1f);
            startJumpPos = Controller.transform.position;
            CurrentCatchCandidate = car;
            targetVersion = car.SpawnVersion;
            hopAge = 0;
        }

        private void UpdateRush()
        {
            var car = CurrentCatchCandidate;
            if (car == null || !car.isActiveAndEnabled || car.SpawnVersion != targetVersion || !car.CanBeHijacked)
            {
                var replacement = Controller.Traffic.NextStuntCar(Controller.transform.position,false);
                if (replacement != null) { AimRush(replacement); return; }
                // If traffic was cleared, give control back in a normal jump.
                IsRush = false;
                startJumpPos = Controller.transform.position;
                SetTimeScale(GameConstants.DEFAULT_SLOWMO_TIMESCALE);
                SubscribeInput();
                return;
            }
            hopAge += Time.deltaTime;
            float t = Mathf.Clamp01(hopAge / RushHopSeconds);
            Vector3 roof = car.RoofPivot.position;
            Vector3 pos = Vector3.Lerp(startJumpPos,roof,t);
            pos.y += 4f*t*(1-t)*(rushHits == 4 ? 5.2f : 3.4f);
            Controller.transform.position = pos;
            Controller.transform.rotation = Quaternion.Euler(0,0,Mathf.Sin(t*Mathf.PI)*Mathf.Clamp((startJumpPos.x-roof.x)*4,-27,27));
            LandingRingCenter = new Vector3(roof.x,.09f,roof.z);
            if (t < 1f) return;

            var next = rushHits < 4 ? Controller.Traffic.NextStuntCar(roof,false) : null;
            // Reward each automatic hop without feeding the manual combo counter.
            if (ScoreManager.Instance) ScoreManager.Instance.AddCoins(rushHits + 1);
            RushImpact?.Invoke(roof,next == null);
            if (next == null)
            {
                // The automatic landing must not advance the manual hijack or Perfect chains.
                Controller.SetCurrentVehicle(car);
                Controller.TransitionToState(Controller.RidingState);
                car.PlayCatchLanding(1f);
                car.GrantTemporaryInvulnerability(1.5f);
                return;
            }
            car.SmashAway(startJumpPos);
            rushHits++;
            AimRush(next);
        }

        public bool HasWings => wingRank > 0;
        public float Bank { get; private set; }
        public float LandingRingRadius => LANDING_RING_RADIUS + gloveBonus;
        public float LaunchSpeed { get; private set; }
        public float AirPressure => IsRush ? 1f : Mathf.Clamp01(
            .14f + .34f * LaunchSpeed + .2f * FlightLift + .52f * DiveProgress);
        public float GlideSeconds => airTimer;
        // Lock the grade at the tap, before the dive starts.
        public bool PerfectWindow => Mathf.Abs(airTimer - glideDuration * .5f) <= .145f;
        public float FlightLift => Mathf.Sin(Mathf.PI*Mathf.Clamp01(airTimer/Mathf.Max(.01f,glideDuration)))*(1-DiveProgress);
        public BaseVehicle CurrentCatchCandidate { get; private set; }
        public bool IsDivingToTarget => isDiving;
        internal bool CatchArmed => !isDiving && !IsRush && airTimer >= TOUCH_ARM_DELAY;
        public float DiveProgress => isDiving ? Mathf.Clamp01(diveTimer / diveDuration) : 0.0f;
        public bool HadCatchOpportunity => isDiving || CurrentCatchCandidate != null ||
            (recentTarget != null && airTimer - lastLockTime <= 0.65f);
        public BaseVehicle LastMissedVehicle
        {
            get
            {
                if (lockedDiveTarget != null) return lockedDiveTarget;
                if (CurrentCatchCandidate != null) return CurrentCatchCandidate;
                if (recentTarget != null) return recentTarget;
                return abandonedVehicle;
            }
        }

        public SlowMoJumpingState(PlayerController controller) : base(controller) { }

        public void SetExplicitTarget(BaseVehicle target)
        {
            explicitTarget = target;
        }

        public override void Enter()
        {
            SetTimeScale(GameConstants.DEFAULT_SLOWMO_TIMESCALE);

            abandonedVehicle = Controller.CurrentVehicle;
            LaunchSpeed = abandonedVehicle == null ? 0f :
                Mathf.InverseLerp(12f, 38f, abandonedVehicle.CurrentForwardSpeed);
            var exit = IsRush ? RideSkill.Exit.None : Controller.RidingState.Skill.TakeExit(abandonedVehicle, explicitTarget != null);
            if (abandonedVehicle != null)
            {
                abandonedVehicle.OnAbandoned();
            }

            startJumpPos = Controller.transform.position;
            wingRank = !IsRush && Controller.Traffic?.WingsActive == true ? 3 : 0;
            glideDuration = AIR_GLIDE_DURATION + wingRank * .30f;
            desiredX = startJumpPos.x;
            Bank = 0;
            rangeScale = 1f + .08f * CasualUpgradeHelper.StuntLevel(Stunt.Shoes);
            gloveBonus = .4f * CasualUpgradeHelper.StuntLevel(Stunt.Gloves);
            if (exit == RideSkill.Exit.Reach) rangeScale += .16f;
            if (exit == RideSkill.Exit.Grip) gloveBonus += .8f;
            exitShield = exit == RideSkill.Exit.Shield;
            airTimer = 0.0f;
            catchBuffer = 0f;
            recentTarget = null;
            diveTimer = 0.0f;
            isDiving = false;
            lockedDiveTarget = null;
            CurrentCatchCandidate = null;
            LandingRingCenter = new Vector3(startJumpPos.x, 0.09f, startJumpPos.z + RING_FORWARD_LEAD);

            if (IsRush) { AimRush(explicitTarget); return; }
            // If player directly tapped a specific vehicle from RidingState, dive straight onto it
            if (explicitTarget != null && explicitTarget.CanBeHijacked && explicitTarget != abandonedVehicle)
            {
                BeginDiveOntoVehicle(explicitTarget);
            }
            else
            {
                SubscribeInput();
            }
        }

        public override void Exit()
        {
            UnsubscribeInput();
            SetTimeScale(1.0f);
            Controller.transform.rotation = Quaternion.identity;
            IsRush = false;
            explicitTarget = null;
            lockedDiveTarget = null;
            CurrentCatchCandidate = null;
            abandonedVehicle = null;
            isDiving = false;
        }

        public override void Update()
        {
            // Pause jump progression if game is paused via UI (Time.timeScale == 0)
            if (Time.timeScale <= 0.001f) return;

            if (IsRush) { UpdateRush(); return; }
            if (isDiving)
            {
                UpdateDivePhase();
            }
            else
            {
                UpdateFloatingGlidePhase();
            }
        }

        private void UpdateFloatingGlidePhase()
        {
            // Match the moving catch window to tutorial traffic, including Perfect timing.
            float glideStep = Time.unscaledDeltaTime * Mathf.Clamp01(Time.timeScale / GameConstants.DEFAULT_SLOWMO_TIMESCALE);
            airTimer += glideStep;
            float t = Mathf.Clamp01(airTimer / glideDuration);

            // Smooth parabolic float arc moving forward along the highway
            float currentZ = startJumpPos.z + (AIR_GLIDE_DISTANCE * rangeScale * t * (glideDuration / AIR_GLIDE_DURATION));
            float baseGroundY = Mathf.Lerp(startJumpPos.y, 0.25f, t);
            // Keep the same reach and apex time. A brisk takeoff eases into the catch window.
            float lift = 4f*t*(1f-t);
            float arcLift = lift * (1f + .14f*(1f-lift)) * AIR_PEAK_HEIGHT * rangeScale;
            float x = startJumpPos.x;
            if (HasWings)
            {
                float dx = desiredX - Controller.transform.position.x;
                Bank = Mathf.Lerp(Bank,Mathf.Clamp(dx*1.3f,-1f,1f),1f-Mathf.Exp(-14f*Time.unscaledDeltaTime));
                x = Mathf.MoveTowards(Controller.transform.position.x,desiredX,(10f + wingRank*2f)*Time.unscaledDeltaTime);
            }
            Vector3 playerPos = new Vector3(x, baseGroundY + arcLift, currentZ);
            Controller.transform.position = playerPos;

            // Keep Landing Ring projected slightly ahead of player feet on the road
            float lead = Mathf.Lerp(RING_FORWARD_LEAD, 0.8f, t);
            LandingRingCenter = new Vector3(playerPos.x, 0.09f, playerPos.z + lead);

            // Scan for any hijackable vehicle inside or touching the edge of the Landing Ring
            CurrentCatchCandidate = FindVehicleInLandingRing(LandingRingCenter, LandingRingRadius + RING_EDGE_FORGIVENESS);

            if (CurrentCatchCandidate != null)
            {
                recentTarget = CurrentCatchCandidate;
                recentVersion = recentTarget.SpawnVersion;
                lastLockTime = airTimer;
            }
            if (catchBuffer > 0f)
            {
                if (CurrentCatchCandidate != null)
                {
                    BeginDiveOntoVehicle(CurrentCatchCandidate);
                    return;
                }
                // An early tap expires without cancelling the rest of the jump.
                catchBuffer = Mathf.Max(0f, catchBuffer - glideStep);
            }

            // Face forward cleanly
            bool hasJumpAnimation = Controller.VisualAnimator != null && Controller.VisualAnimator.HasAnimatedVisual;
            Controller.transform.rotation = HasWings
                ? Quaternion.Euler(26f*lift, Bank*11f, -Bank*24f)
                : hasJumpAnimation
                ? Quaternion.identity
                : Quaternion.Euler(t * 280.0f, 0f, 0f);

            // A valid target under the glider at touchdown is a safe automatic landing.
            if (t >= 1.0f)
            {
                if (HasWings && CurrentCatchCandidate != null)
                    BeginDiveOntoVehicle(CurrentCatchCandidate);
                else Controller.TransitionToState(Controller.FallingState);
            }
        }

        private void UpdateDivePhase()
        {
            diveTimer += Time.unscaledDeltaTime;
            float t = DiveProgress;

            if (lockedDiveTarget == null || !lockedDiveTarget.isActiveAndEnabled || lockedDiveTarget.SpawnVersion != targetVersion || !lockedDiveTarget.CanBeHijacked)
            {
                Controller.TransitionToState(Controller.FallingState);
                return;
            }

            Vector3 targetRoof = lockedDiveTarget.RoofPivot.position;
            LandingRingCenter = new Vector3(targetRoof.x, 0.09f, targetRoof.z);

            // Ease horizontal travel into the moving roof, then compress the suspension.
            float easeT = t * (.55f + t * (1.9f - 1.45f*t));
            Vector3 pos = Vector3.Lerp(diveStartPos, targetRoof, easeT);
            float vertical = t * (.28f + .72f*t);
            pos.y = Mathf.Lerp(diveStartPos.y, targetRoof.y, vertical) + 4f*t*(1f-t)*diveArch;
            Controller.transform.position = pos;
            Controller.transform.rotation = Quaternion.identity;

            if (t >= 1.0f)
            {
                var landing = lockedDiveTarget;
                Controller.LandCatch(landing);
                if (exitShield) landing.GrantShield();
            }
        }

        private void SteerGlider(float delta)
        {
            if (Time.timeScale <= 0 || isDiving) return;
            float limit = GameConstants.HIGHWAY_STEER_LIMIT_X;
            desiredX = Mathf.Clamp(desiredX + delta * (13f + wingRank), -limit, limit);
        }

        private void HandleCatchInput()
        {
            if (Time.timeScale <= 0 || !CatchArmed) return;
            CurrentCatchCandidate = FindVehicleInLandingRing(LandingRingCenter, LandingRingRadius + RING_EDGE_FORGIVENESS);
            if (CurrentCatchCandidate != null) BeginDiveOntoVehicle(CurrentCatchCandidate);
            else if (recentTarget != null && recentTarget.isActiveAndEnabled &&
                     recentTarget.SpawnVersion == recentVersion && recentTarget.CanBeHijacked &&
                     airTimer - lastLockTime <= .10f)
                BeginDiveOntoVehicle(recentTarget);
            else if (catchBuffer <= 0f) catchBuffer = .12f;
        }

        private void BeginDiveOntoVehicle(BaseVehicle target)
        {
            UnsubscribeInput();
            isDiving = true;
            if (!HasWings && !IsRush) Controller.VisualAnimator?.BeginAirDive();
            diveTimer = 0.0f;
            diveStartPos = Controller.transform.position;
            Vector3 gap = target.RoofPivot.position - diveStartPos;
            float reach = Mathf.InverseLerp(2f, 21f, new Vector2(gap.x, gap.z).magnitude);
            bool direct = explicitTarget != null;
            diveDuration = direct ? Mathf.Lerp(.23f,.39f,reach) : Mathf.Lerp(.18f,.26f,reach);
            diveArch = direct ? Mathf.Lerp(.85f,2.35f,reach) : Mathf.Lerp(.24f,.55f,reach);
            targetVersion = target.SpawnVersion;
            lockedDiveTarget = target;
            CurrentCatchCandidate = target;
            SetTimeScale(1.0f);
        }

        /// <summary>
        /// Forgiving Circle-vs-AABB (XZ) check: succeeds if ANY part of the vehicle's collider
        /// lies inside or touches the edge of the Landing Ring!
        /// </summary>
        private BaseVehicle FindVehicleInLandingRing(Vector3 ringCenter, float effectiveRadius)
        {
            int count = Physics.OverlapSphereNonAlloc(ringCenter, effectiveRadius + 4.5f, scanBuffer);
            BaseVehicle bestVehicle = null;
            float bestDistSq = float.MaxValue;
            float radiusSq = effectiveRadius * effectiveRadius;

            for (int i = 0; i < count; i++)
            {
                Collider col = scanBuffer[i];
                if (col == null) continue;

                BaseVehicle vehicle = col.GetComponentInParent<BaseVehicle>();
                if (vehicle == null || vehicle == abandonedVehicle || !vehicle.CanBeHijacked) continue;

                Bounds b = col.bounds;
                // Closest point on the vehicle's XZ bounding rectangle to the ring center
                float closestX = Mathf.Clamp(ringCenter.x, b.min.x, b.max.x);
                float closestZ = Mathf.Clamp(ringCenter.z, b.min.z, b.max.z);
                float dx = ringCenter.x - closestX;
                float dz = ringCenter.z - closestZ;
                float edgeDistSq = dx * dx + dz * dz;

                if (edgeDistSq <= radiusSq)
                {
                    // Prefer the aligned lane and the leading roof on close calls.
                    float cx = ringCenter.x - b.center.x;
                    float cz = ringCenter.z - b.center.z;
                    float centerDistSq = 1.4f*cx*cx + cz*cz + .35f*edgeDistSq;
                    if (cz > 0f) centerDistSq += Mathf.Min(2f, cz*.65f);
                    if (vehicle == recentTarget && vehicle.SpawnVersion == recentVersion &&
                        airTimer-lastLockTime <= .10f) centerDistSq -= 2.5f;
                    if (centerDistSq < bestDistSq)
                    {
                        bestDistSq = centerDistSq;
                        bestVehicle = vehicle;
                    }
                }
            }

            return bestVehicle;
        }

        private void SubscribeInput()
        {
            if (isSubscribed || Controller.InputService == null) return;
            if (HasWings) Controller.InputService.OnSteerInput += SteerGlider;
            else Controller.InputService.OnTouchStarted += HandleCatchInput;
            // Also allow Spacebar in Editor/Desktop to catch
            Controller.InputService.OnJumpRequested += HandleReleaseOrSpace;
            isSubscribed = true;
        }

        private void UnsubscribeInput()
        {
            if (!isSubscribed || Controller.InputService == null) return;
            Controller.InputService.OnSteerInput -= SteerGlider;
            Controller.InputService.OnTouchStarted -= HandleCatchInput;
            Controller.InputService.OnJumpRequested -= HandleReleaseOrSpace;
            isSubscribed = false;
        }

        private void HandleReleaseOrSpace()
        {
            // Touch release and keyboard Space share this input event.
            if (Controller.InputService != null && !Controller.InputService.IsHoldingTouch)
            {
                HandleCatchInput();
            }
        }

        private void SetTimeScale(float scale)
        {
            Time.timeScale = scale;
            Time.fixedDeltaTime = GameConstants.DEFAULT_FIXED_DELTA_TIME * Mathf.Max(scale, 0.05f);
        }
    }
}
