using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    // Every jump catches on press. With the wingsuit a press beside a car steers instead, and letting go lands as well.
    public partial class SlowMoJumpingState : PlayerBaseState
    {
        private const float AIR_GLIDE_DURATION = 1.60f;
        private const float AIR_GLIDE_DISTANCE = 25.0f;
        private const float AIR_PEAK_HEIGHT = 4.9f;
        private const float LANDING_RING_RADIUS = 3.05f;
        private const float RING_EDGE_FORGIVENESS = 0.50f;
        private const float RING_FORWARD_LEAD = 3.0f;
        private float diveDuration = .205f, diveArch;
        private const float TOUCH_ARM_DELAY = 0.08f, WingTakeoff = .30f;

        private BaseVehicle abandonedVehicle;
        private BaseVehicle explicitTarget;
        private BaseVehicle lockedDiveTarget;

        private Vector3 startJumpPos;
        private Vector3 diveStartPos;
        private float airTimer;
        private bool exitShield;
        private const float EarlyCatch = .12f, LateCatch = .10f;
        private float catchBuffer, beginnerGrace;
        // A guided release is a single intent, never a permanent auto-catch.
        private bool HasRecentRoof(float age, float window) =>
            recentTarget != null && recentTarget.SpawnVersion == recentVersion &&
            recentTarget.isActiveAndEnabled && recentTarget.CanBeHijacked &&
            recentTarget != abandonedVehicle && age >= lastLockTime && age - lastLockTime <= window;

        private void RememberRoof(float age)
        {
            if (!CurrentCatchCandidate) return;
            recentTarget = CurrentCatchCandidate;
            recentVersion = recentTarget.SpawnVersion;
            lastLockTime = age;
        }
        private BaseVehicle recentTarget;
        private int recentVersion;
        private float lastLockTime;
        private float diveTimer;
        private bool isDiving;
        private bool isSubscribed;


        public Vector3 LandingRingCenter { get; private set; }
        private float rangeScale, gloveBonus, desiredX, glideDuration;
        private int wingRank, targetVersion;
        public bool IsRush { get; private set; }
        internal int RushHops => rushHits;
        internal float RushHopSeconds => .48f - .042f*rushHits;
        private int rushHits;
        private float hopAge;
        internal static event System.Action<Vector3,bool> RushImpact;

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
                var replacement = Controller.Traffic?.NextStuntCar(Controller.transform.position);
                if (replacement != null) { AimRush(replacement); return; }
                // If traffic was cleared, give control back in a normal jump.
                IsRush = false;
                hopAge = 0f;
                Bank = 0f;
                desiredX = Controller.transform.position.x;
                // The original Rush target can already be pooled. Drop all direct-dive state.
                explicitTarget = null;
                CurrentCatchCandidate = null;
                Controller.transform.rotation = Quaternion.identity;
                startJumpPos = Controller.transform.position;
                LandingRingCenter = new Vector3(startJumpPos.x,.09f,startJumpPos.z + RING_FORWARD_LEAD);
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

            var next = rushHits < 4 ? Controller.Traffic.NextStuntCar(roof) : null;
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

        public bool HasWings => wingRank > 0 || skyfangFlight;
        public float Bank { get; private set; }
        public float LandingRingRadius => LANDING_RING_RADIUS + gloveBonus + (FinalDrop || IsSkyfangFinalDrop ? 1.5f : 0f);
        public float LaunchSpeed { get; private set; }
        public float AirPressure => IsRush || IsSkyfangBreach ? 1f : Mathf.Clamp01(
            .14f + .34f * LaunchSpeed + .2f * FlightLift + .52f * DiveProgress);
        public float GlideSeconds => FinalDrop ? glideAge : (IsSkyfangFinalDrop ? phaseAge : airTimer);
        // Lock the grade at the tap, before the dive starts.
        public bool PerfectWindow => isDiving ? pendingCatch.Perfect :
            FinalDrop ? earnedPerfect : IsSkyfangFinalDrop ? true :
            // The wingsuit flies longer. The beat a player knows from the normal jump stays Perfect there.
            airTimer >= (HasWings ? AIR_GLIDE_DURATION : glideDuration) * .5f - .145f && airTimer <= glideDuration * .5f + .145f;
        public float FlightLift => IsSkyfangFlight ? (IsSkyfangBreach ? 0.35f : 0.85f) * (1f - DiveProgress)
            : Mathf.Sin(Mathf.PI*Mathf.Clamp01(airTimer/Mathf.Max(.01f,glideDuration)))*(1-DiveProgress);
        public BaseVehicle CurrentCatchCandidate { get; private set; }
        public bool IsDivingToTarget => isDiving;
        internal bool CatchArmed => !IsSwinging && !IsSkyfangFlight && !isDiving && !IsRush && airTimer >= TOUCH_ARM_DELAY;
        private float airborneSeconds;
        private CatchLock pendingCatch;
        internal float LockTime => pendingCatch.TimeStamp;
        internal int DiveStunt => pendingCatch.Stunt;
        public float DiveProgress => isDiving ? Mathf.Clamp01(diveTimer / diveDuration) : 0.0f;
        public bool HadCatchOpportunity => isDiving || CurrentCatchCandidate != null ||
            HasRecentRoof(FinalDrop ? glideAge : airTimer, .65f);
        public BaseVehicle LastMissedVehicle
        {
            get
            {
                if (lockedDiveTarget != null) return lockedDiveTarget;
                if (CurrentCatchCandidate != null) return CurrentCatchCandidate;
                if (recentTarget != null && recentTarget.SpawnVersion == recentVersion) return recentTarget;
                return abandonedVehicle;
            }
        }

        public SlowMoJumpingState(PlayerController controller) : base(controller) { }

        public void SetExplicitTarget(BaseVehicle target)
        {
            explicitTarget = target;
        }

        /// The icon picked up on the road decides what this jump is. Without a roof in reach a bounce waits for the next one,
        /// and near a police exit every skill stays in hand: a long flight would miss the turn.
        private void TakeRoadSkill()
        {
            var traffic = Controller.Traffic;
            wingRank = 0;
            if (traffic == null || HighwayActionDirector.Instance?.JunctionLive == true) return;
            if (traffic.BounceActive)
            {
                var first = explicitTarget != null && explicitTarget.CanBeHijacked ? explicitTarget : traffic.NextStuntCar(Controller.transform.position);
                if (first == null) return;
                traffic.UseBounce();
                IsRush = true;
                rushHits = 0;
                explicitTarget = first;
            }
            else if (traffic.WingsActive)
            {
                wingRank = 3;
                explicitTarget = null;
            }
        }

        public override void Enter()
        {
            SetTimeScale(GameConstants.DEFAULT_SLOWMO_TIMESCALE);
            TakeRoadSkill();

            abandonedVehicle = Controller.CurrentVehicle;
            LaunchSpeed = abandonedVehicle == null ? 0f :
                Mathf.InverseLerp(12f, 38f, abandonedVehicle.CurrentForwardSpeed);
            var exit = IsRush ? RideSkill.Exit.None : Controller.RidingState.Skill.TakeExit(abandonedVehicle, explicitTarget != null);
            if (abandonedVehicle != null)
            {
                abandonedVehicle.OnAbandoned();
            }

            startJumpPos = Controller.transform.position;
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

            pendingCatch = default;
            airborneSeconds = 0f;
            beginnerGrace = 0f;
            if (IsRush) { AimRush(explicitTarget); return; }
            if (TryBeginSwing()) return;
            if (TryBeginSkyfangFlight()) return;
            if (wingRank > 0)
            {
                Controller.Traffic.UseWings();
                HighwayActionDirector.RareMessage("DRAG TO GLIDE / TAP TO LAND", Color.cyan);
            }
            if (wingRank == 0 && explicitTarget == null)
            {
                float assist = ScoreManager.BeginnerCatchAssist;
                gloveBonus += .65f * assist;
                beginnerGrace = .08f * assist;
            }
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
            swingLanding = false;
            ClearSkyfangState();
            UnsubscribeInput();
            SetTimeScale(1.0f);
            Controller.transform.rotation = Quaternion.identity;
            IsRush = false;
            IsSwinging = false;
            attached = -1;
            slowUntil = 0f;
            EndSwingInput();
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
            // Active real time, independent of tutorial speed and the Perfect timing clock.
            airborneSeconds += Time.unscaledDeltaTime;
            if (IsSwinging) { UpdateSwing(); return; }
            if (isDiving)
            {
                UpdateDivePhase();
            }
            else if (IsSkyfangFlight)
            {
                UpdateSkyfangFlight();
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

            RememberRoof(airTimer);
            if (catchBuffer > 0f)
            {
                if (CatchArmed && CurrentCatchCandidate != null)
                {
                    BeginDiveOntoVehicle(CurrentCatchCandidate);
                    return;
                }
                catchBuffer = Mathf.Max(0f, catchBuffer - Time.unscaledDeltaTime);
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
                // So are the first jump of a player and every wingsuit flight, wherever they end: a reward must not kill.
                var sure = !HasWings ? FirstDrive.Live?.Target : CurrentCatchCandidate ? CurrentCatchCandidate :
                    Controller.Traffic?.SkyLanding(playerPos);
                if (sure != null) BeginDiveOntoVehicle(sure);
                else Controller.TransitionToState(Controller.FallingState);
            }
        }

        private void UpdateDivePhase()
        {
            if (skyfangLanding) FollowToss();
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
                // LandCatch transitions out of this state. Snapshot the reward before Exit clears it.
                bool fromSwing = swingLanding;
                bool fromSkyfang = skyfangLanding;
                int streak = bestSwing;
                Controller.LandCatch(landing, pendingCatch, airborneSeconds);
                if (fromSwing)
                {
                    bool combo = streak >= 2;
                    GrappleMoment?.Invoke(targetRoof, combo ? GrapplePhase.ComboLand : GrapplePhase.Land);
                    if (combo) HighwayCoin.CollectSky(targetRoof, streak * 3);
                    // Grade the full swing only once the roof catch has completed.
                    if (swingBeats > 0 && perfectBeats * 100 >= swingBeats * 70)
                        SwingGraded?.Invoke();
                }
                if (fromSkyfang)
                {
                    hunt.Splash(targetRoof, 2.2f, 1.2f, 13, 14, landing.CurrentForwardSpeed);
                    landing.GrantTemporaryInvulnerability(1.5f);
                    landing.GrantShield();
                }
                if (exitShield) landing.GrantShield();
            }
        }

        private void SteerGlider(float delta)
        {
            if (Time.timeScale <= 0 || isDiving || IsSkyfangFlight && !SkyfangSteers) return;
            float limit = GameConstants.HIGHWAY_STEER_LIMIT_X;
            desiredX = Mathf.Clamp(desiredX + delta * (13f + wingRank), -limit, limit);
        }

        private void HandleCatchInput()
        {
            if (Time.timeScale <= 0f || IsRush || IsSwinging || isDiving) return;
            if (IsSkyfangFlight)
            {
                HandleSkyfangRelease();
                return;
            }
            // Do not rescan on input and pick a different car than the one drawn last frame.
            if (CatchArmed && HasRecentRoof(airTimer, LateCatch + beginnerGrace))
            {
                BeginDiveOntoVehicle(recentTarget);
                return;
            }
            // Even a tap during the takeoff guard must wait for a valid, armed ring.
            if (catchBuffer <= 0f) catchBuffer = EarlyCatch + beginnerGrace;
        }

        private void BeginDiveOntoVehicle(BaseVehicle target)
        {
            UnsubscribeInput();
            bool perfect = swingLanding ? earnedPerfect : PerfectWindow;
            isDiving = true;
            bool allowStunt = !HasWings && !IsRush && !IsSwinging && !swingLanding && explicitTarget == null;
            var score = ScoreManager.Instance;
            pendingCatch = score != null
                ? score.LockCatch(perfect, allowStunt)
                : new CatchLock(Time.time, 1, perfect ? 1 : 0, false);
            if (!HasWings && !IsRush) Controller.VisualAnimator?.BeginAirDive();
            diveTimer = 0.0f;
            diveStartPos = Controller.transform.position;
            Vector3 gap = target.RoofPivot.position - diveStartPos;
            float distance = new Vector2(gap.x, gap.z).magnitude;
            float reach = Mathf.InverseLerp(2f, 21f, distance);
            bool direct = explicitTarget != null;
            diveDuration = direct ? Mathf.Lerp(.23f,.39f,reach) : Mathf.Lerp(.18f,.26f,reach);
            diveArch = direct ? Mathf.Lerp(.85f,2.35f,reach) : Mathf.Lerp(.24f,.55f,reach);
            // The end of a long flight may have to reach farther than any catch by hand.
            float extra = Mathf.Clamp(distance - 21f, 0f, 40f);
            diveDuration += .012f * extra;
            diveArch += .03f * extra;
            targetVersion = target.SpawnVersion;
            lockedDiveTarget = target;
            CurrentCatchCandidate = target;
            SetTimeScale(1.0f);
        }

        private BaseVehicle FindVehicleInLandingRing(Vector3 ringCenter, float effectiveRadius)
        {
            float clock = FinalDrop ? glideAge : (IsSkyfangFlight ? skyfangAge : airTimer);
            return LandingTargetSelector.Find(ringCenter, effectiveRadius, abandonedVehicle,
                recentTarget, recentVersion, clock - lastLockTime <= LateCatch);
        }

        internal void CancelBufferedInput()
        {
            // Disabling mobile input clears the finger without a real release.
            // Never treat that edge as a Perfect or as consent to land after resume.
            prevHold = false;
            pressBuffer = catchBuffer = 0f;
        }

        private void SubscribeInput()
        {
            if (isSubscribed || Controller.InputService == null) return;
            if (SkyCast)
            {
                Controller.InputService.OnSteerInput += SteerGlider;
                isSubscribed = true;
                return;
            }
            if (HasWings)
            {
                Controller.InputService.OnSteerInput += SteerGlider;
                Controller.InputService.OnTouchStarted += HandleWingPress;
            }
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
            Controller.InputService.OnTouchStarted -= HandleWingPress;
            Controller.InputService.OnJumpRequested -= HandleReleaseOrSpace;
            isSubscribed = false;
        }

        private void HandleWingPress()
        {
            if (IsSkyfangFlight || airTimer < WingTakeoff || !HasRecentRoof(airTimer, LateCatch)) return;
            HandleCatchInput();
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
