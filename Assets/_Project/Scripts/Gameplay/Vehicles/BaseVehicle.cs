using System;
using System.Collections;
using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Systems.Pool;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles
{
    /// <summary>
    /// Base class for all vehicles in HIJACK HIGHWAY.
    /// Features:
    /// - Deterministic Kinematic Movement + Rigidbody stabilization (60 FPS mobile)
    /// - Forgiving Arcade Hitbox collision, Obstacle Smash & Near-Miss detection
    /// - Procedural suspension bounce, body roll/tilt, and real wheel mesh rotation
    /// - Post-hijack & Revive invulnerability shield
    /// - Full IPoolable lifecycle reset
    /// </summary>
    public class BaseVehicle : MonoBehaviour, IPoolable
    {
        [Header("Vehicle Performance Stats")]
        [SerializeField] protected float baseSpeed = 18.0f;
        [SerializeField] protected float steerSensitivity = 14.5f;
        [SerializeField] protected float minXLane = -6.8f;
        [SerializeField] protected float maxXLane = 6.8f;

        [Header("Skill Timing")]
        [SerializeField] protected string skillDisplayName = "";
        [SerializeField] protected float skillCooldownSeconds = 6.0f;

        [Header("Attachment & References")]
        [SerializeField] private Transform roofPivot;
        [SerializeField] private Transform visualModelTransform;

        [Header("Suspension & Body Roll (Visual Juice)")]
        [SerializeField] private bool enableSuspension = true;
        [SerializeField] private float bounceFrequency = 14.0f;
        [SerializeField] private float bounceAmplitude = 0.04f;
        [SerializeField] private float rollAngleMax = 8.5f;
        [SerializeField] private float yawAngleMax = 6.5f;
        [SerializeField] private float pitchAngleMax = 3.5f;
        [SerializeField] private float tiltSmoothSpeed = 12.0f;

        [Header("Wheel Dust & Friction Particle")]
        [SerializeField] private ParticleSystem wheelDustParticle;

        public event Action<BaseVehicle> OnVehicleCrashed;
        public event Action<BaseVehicle> OnVehicleFuelDepleted;

        public static event Action<BaseVehicle> OnAnyVehicleHijacked;
        public static event Action<BaseVehicle> OnAnyVehicleCrashed;
        public static event Action<BaseVehicle, Vector3> OnAnyObstacleSmashed;
        public static event Action<Vector3> OnNearMissTriggered;
        public static event Action<string> OnSkillActivatedGlobal;
        public static event Action<BaseVehicle> OnRampLaunchedGlobal;
        public static event Action<BaseVehicle> OnTurboPadBoostedGlobal;

        public bool IsPlayerHijacked { get; protected set; }
        public bool IsOperational { get; protected set; } = true;
        public bool IsOncomingTraffic { get; protected set; }
        public bool CanBeHijacked => IsOperational && !IsOncomingTraffic && !isSmashedAway;

        public virtual bool HasUniqueSkill => false;
        public virtual string SkillDisplayName => skillDisplayName;
        /// Cars that share a skill can give it a name of their own.
        protected string SkillNamed(string usual) => string.IsNullOrEmpty(skillDisplayName) ? usual : skillDisplayName;
        public bool IsSkillActive { get; protected set; }
        public float SkillCooldownNormalized => skillCooldownSeconds > 0.01f
            ? Mathf.Clamp01(1.0f - (skillCooldownTimer / skillCooldownSeconds))
            : 1.0f;
        public bool IsSkillReady => GlobalSpeedScale > 0.05f && Time.timeScale > 0f && HasUniqueSkill && !IsSkillActive && skillCooldownTimer <= 0.01f;

        public virtual bool CanSmashObstacles => invulnerableTimer > 0.0f || (IsPlayerHijacked && CasualUpgradeHelper.FeverProtection);
        public bool IsInvulnerable => invulnerableTimer > 0.0f || (IsPlayerHijacked && CasualUpgradeHelper.FeverProtection) || IsRampAirborne;
        public bool IsRampAirborne => rampAirTimer > 0.0f;
        internal float RampTimeLeft => Mathf.Max(0,rampAirTimer);
        internal float RampLift => IsRampAirborne ? Mathf.Max(0f,transform.position.y-baseGroundY) : 0f;
        public virtual int CoinMultiplier => 1;

        public float BaseSpeed => baseSpeed;
        internal float Handling => Mathf.Clamp(steerSensitivity,11.5f,16.5f);
        private float Agility => Mathf.InverseLerp(11.5f,15.5f,Handling);
        private float catchBoostRemaining;
        private float turboMultiplier = 1f;
        private float burnoutMultiplier = 1f;
        internal void SetBurnout(float factor) => burnoutMultiplier = factor;
        // Boost sources expire independently. A smaller boost cannot cancel a stronger one.
        private float DriveMultiplier
        {
            get
            {
                if (!IsPlayerHijacked) return 1f;
                if (burnoutMultiplier < 1f) return burnoutMultiplier;
                float boost = Mathf.Max(speedMultiplier, turboPadBoostTimer > 0f ? turboMultiplier : 1f);
                return CasualUpgradeHelper.ActiveFeverPowerupTimer > 0f
                    ? Mathf.Max(boost, CasualUpgradeHelper.FeverDrive) : boost;
            }
        }
        public bool IsBoosting => DriveMultiplier > 1.15f;
        public float ImpactForce { get; private set; }
        public float CurrentForwardSpeed => (IsPlayerHijacked ? playerActiveSpeed : trafficCruiseSpeed)
            * DriveMultiplier * GlobalSpeedScale * (IsPlayerHijacked && catchBoostRemaining > 0f ? CatchDrive : 1f);
        // Actual longitudinal acceleration. Keep the launch independent of camera and VFX.
        private float CatchDrive
        {
            get
            {
                float age=.72f-catchBoostRemaining;
                return 1f+.18f*Mathf.SmoothStep(0f,1f,age/.18f)*Mathf.SmoothStep(0f,1f,catchBoostRemaining/.36f);
            }
        }
        public Vector3 Velocity => new Vector3(currentSteerVelocity, 0.0f, (IsOncomingTraffic ? -1f : 1f) * CurrentForwardSpeed);

        public Transform RoofPivot => roofPivot != null ? roofPivot : transform;

        /// <summary>
        /// Global multiplier controlled by GameSessionManager (0 when waiting on Tap-to-Start, >1 as difficulty scales).
        /// </summary>
        public static float GlobalSpeedScale { get; set; } = 1.0f;

        protected float speedMultiplier = 1.0f;
        protected float currentSteerVelocity;
        protected float skillCooldownTimer;

        private float defaultBaseSpeed;
        private float playerActiveSpeed;
        private float trafficCruiseSpeed;
        private float requestedCruise;
        internal bool Passing {get;private set;}
        internal void RacePace(float speed)
        {
            Passing=speed>0;
            if(Passing) trafficCruiseSpeed=speed;
        }
        private float heldPace;
        /// Oncoming cars wait on the exit road until the driver has turned into it.
        internal void Hold(bool stop)
        {
            if(stop)
            {
                if(heldPace<=0) heldPace=trafficCruiseSpeed;
                trafficCruiseSpeed=Mathf.MoveTowards(trafficCruiseSpeed,0,18f*Time.deltaTime);
            }
            else if(heldPace>0) { trafficCruiseSpeed=heldPace; heldPace=0; }
        }
        private float shiftTime, shiftStart, shiftEnd, yieldUntil;
        internal bool Shifting => shiftTime>0;
        internal bool HeavyTraffic => this is Subclasses.FireTruckVehicle || this is Subclasses.TankVehicle ||
            this is Subclasses.IceCreamTruck || this is Subclasses.Steamroller && mainCollider && mainCollider.size.z > 3.5f;

        internal bool TrafficWreck { get; private set; }
        internal bool Bypassing { get; private set; }
        private float shoulderX, wreckAge, wreckSide;
        private Vector3 wreckStart;

        internal void PassOnShoulder(float side)
        {
            Bypassing=true;
            shoulderX=side*8.45f;
            shiftTime=shoveSpeed=0;
        }

        internal void StopInLane(float side)
        {
            // Keep the chassis in the normal player hit query, but never offer it as a landing.
            SetRemoteWheels(false);
            TrafficWreck=true;
            IsOperational=false;
            trafficCruiseSpeed=requestedCruise=shoveSpeed=shiftTime=0;
            wreckStart=transform.position;
            wreckAge=0;
            wreckSide=side;
        }

        private void TickWreck()
        {
            wreckAge+=Time.deltaTime;
            float t=Mathf.Clamp01(wreckAge/.48f);
            float ease=1-(1-t)*(1-t);
            Vector3 pos=wreckStart+new Vector3(wreckSide*.45f,.18f*Mathf.Sin(t*Mathf.PI),IsOncomingTraffic ? .65f : -.65f)*ease;
            // Clear a lingering obstruction towards the outside, never across another lane.
            if(wreckAge>2.8f)
            {
                float clear=Mathf.SmoothStep(0,1,(wreckAge-2.8f)/.65f);
                pos.x=Mathf.Lerp(pos.x,wreckSide*8.9f,clear);
                if(clear>=1 && mainCollider) mainCollider.enabled=false;
            }
            transform.SetPositionAndRotation(pos,Quaternion.Euler(6f*Mathf.Sin(t*Mathf.PI),
                (IsOncomingTraffic ? 180f : 0f)-wreckSide*19f*ease,0));
        }

        internal void SpinToShoulder(float side,bool flip)
        {
            BreakAway(transform.position - Vector3.right*side,false);
            smashFlyVelocity=new Vector3(side*(flip?5f:3.3f),flip?6f:3.5f,IsOncomingTraffic ? 2.8f : -2.8f);
            smashAngularVelocity=new Vector3(flip?75f:12f,side*235f,side*(flip?475f:42f));
        }

        internal void ChangeLane(float x)
        {
            shiftStart=transform.position.x;
            shiftEnd=x;
            shiftTime=.95f;
        }

        internal void YieldTraffic() => yieldUntil=Time.time+.25f;

        private float lastTrafficStep;

        internal void TrafficRamp(float dz)
        {
            if(IsPlayerHijacked || IsRampAirborne || !IsOperational || dz>3f || dz < -Mathf.Max(.6f, lastTrafficStep - 3f)) return;
            bool sport=this is Subclasses.SportsCarVehicle;
            baseGroundY=transform.position.y;
            bool monster=this is Subclasses.Steamroller && !HeavyTraffic;
            rampPeakHeight=monster ? 4.25f : HeavyTraffic ? 2.1f : sport ? 3.65f : 2.65f;
            rampAirTimer=rampAirDuration=monster ? 1.65f : sport ? 1.55f : 1.26f;
            shiftTime=0;
        }

        internal float RoadPace => defaultBaseSpeed;

        internal void MatchTrafficPace(float pace)
        {
            if(IsPlayerHijacked || IsOncomingTraffic || !IsOperational || coastRemaining>0 || requestedCruise<=0) return;
            float target=Mathf.Min(requestedCruise,Mathf.Min(pace+.45f,defaultBaseSpeed*.65f));
            if(Time.time<yieldUntil) target=0;
            trafficCruiseSpeed=Mathf.MoveTowards(trafficCruiseSpeed,target,18f*Time.deltaTime);
            if(shiftTime>0 && !IsRampAirborne)
            {
                shiftTime=Mathf.Max(0,shiftTime-Time.deltaTime);
                var p=transform.position;
                p.x=Mathf.SmoothStep(shiftStart,shiftEnd,1-shiftTime/.95f);
                transform.position=p;
            }
        }
        private float invulnerableTimer;
        private bool singleShield;
        protected int armorHits;
        protected virtual int StartingArmor => 0;
        public int GuardHits => armorHits + (singleShield ? 1 : 0);
        public void GrantShield() => singleShield = true;

        // Only consume a charge when an actual obstacle will be removed.
        internal bool AbsorbImpact()
        {
            if (CanSmashObstacles) return true;
            if (IsRampAirborne) return false;
            if (singleShield) singleShield = false;
            else if (armorHits > 0) armorHits--;
            else return false;
            return true;
        }
        private float slipTimer;
        internal void ApplyTurnPenalty() => slipTimer = Mathf.Max(slipTimer,.65f);
        private float rampAirTimer;
        private float rampAirDuration = 1.25f;
        private float rampPeakHeight = 5.2f;
        private float baseGroundY = 0.0f;
        private float turboPadBoostTimer;
        private bool isSmashedAway;
        internal bool Wrecked => isSmashedAway;
        internal int SpawnVersion {get; private set;}
        internal Transform DamageBody => visualModelTransform;
        internal BoxCollider Chassis => mainCollider;
        internal bool FuelFailure { get; private set; }
        internal event System.Action<BaseVehicle> ResetDamage;
        internal static event System.Action<BaseVehicle, Vector3> Smashed;
        internal IReadOnlyList<Transform> Wheels => wheelTransforms;
        private float coastRemaining;
        private float departureSide;
        private Vector3 smashFlyVelocity;
        private Vector3 smashAngularVelocity;

        private Vector3 initialVisualLocalPos;
        private float catchAge = 1f;
        private float catchDepth;
        private float catchOffset;
        private bool roofFollowsModel;

        public Vector3 RiderPosition => RoofPivot.position + (roofFollowsModel ? Vector3.zero : Vector3.up * catchOffset + RoofSway);

        // The roof point hangs on the root, so a leaning body used to slide away under a rider who stood still.
        private bool BodyLeans => IsPlayerHijacked && !roofFollowsModel && enableSuspension && visualModelTransform != null &&
            visualModelTransform.parent == transform;
        private Quaternion BodyLean => visualModelTransform.rotation * Quaternion.Inverse(transform.rotation * initialVisualLocalRot);
        private Vector3 RoofSway
        {
            get
            {
                if (!BodyLeans) return Vector3.zero;
                Vector3 arm = RoofPivot.position - transform.TransformPoint(initialVisualLocalPos);
                return BodyLean * arm - arm + Vector3.up * leanLift;
            }
        }
        /// Turns with the nose of the car and takes half of its roll. The rider's own lean adds the rest.
        internal Quaternion RiderRotation => !BodyLeans ? RoofPivot.rotation
            : RoofPivot.rotation * Quaternion.Euler(0f, leanYaw, leanRoll * .5f);

        public void PlayCatchLanding(float strength)
        {
            catchBoostRemaining = .72f;
            if (!enableSuspension || visualModelTransform == null || visualModelTransform == transform) return;
            catchAge = 0f;
            catchDepth = Mathf.Lerp(0.22f, 0.32f, strength);
        }

        private void UpdateCatchSuspension()
        {
            if (catchAge >= 0.30f) return;
            catchAge += Time.deltaTime;
            if (catchAge < 0.055f)
                catchOffset = -catchDepth * Mathf.Sin(catchAge / 0.055f * Mathf.PI * 0.5f);
            else if (catchAge < 0.15f)
                catchOffset = catchDepth * Mathf.SmoothStep(-1f, 0.43f, (catchAge - 0.055f) / 0.095f);
            else
                catchOffset = catchDepth * Mathf.SmoothStep(0.43f, 0f, (catchAge - 0.15f) / 0.15f);
        }
        private Quaternion initialVisualLocalRot = Quaternion.identity;
        private Quaternion targetVisualRotation = Quaternion.identity;
        private float bounceTimer;

        private BoxCollider mainCollider;
        private Rigidbody cachedRb;
        private readonly List<Transform> wheelTransforms = new List<Transform>(4);
        private struct Hub
        {
            public Vector3 center, scaledOffset;
            public Quaternion rest;
            public float degreesPerMetre;
        }
        private readonly List<Hub> hubs = new List<Hub>(4);
        private float wheelTravel;
        private readonly HashSet<int> nearMissedIds = new HashSet<int>();
        private static readonly Collider[] overlapBuffer = new Collider[16];

        protected virtual void Awake()
        {
            // Enforce widened 4-lane highway steering limits & sleek vehicle proportion
            minXLane = -GameConstants.HIGHWAY_STEER_LIMIT_X;
            maxXLane = GameConstants.HIGHWAY_STEER_LIMIT_X;
            // Preserve per-prefab steering. Older builds flattened every heavy vehicle to 14.5.
            if (steerSensitivity <= 0f) steerSensitivity = 14.5f;
            if (transform.localScale.x > 0.38f && transform.localScale.x < 0.45f)
            {
                transform.localScale = new Vector3(0.34f, 0.34f, 0.34f);
            }

            armorHits = StartingArmor;
            defaultBaseSpeed = baseSpeed;
            playerActiveSpeed = baseSpeed;
            trafficCruiseSpeed = baseSpeed * 0.72f;

            mainCollider = GetComponent<BoxCollider>();
            cachedRb = GetComponent<Rigidbody>();
            if (cachedRb != null)
            {
                cachedRb.isKinematic = true;
                cachedRb.useGravity = false;
                cachedRb.interpolation = RigidbodyInterpolation.None;
            }

            if (roofPivot == null)
            {
                Transform foundRoof = transform.Find("RoofPivot");
                if (foundRoof != null) roofPivot = foundRoof;
            }

            if (visualModelTransform == null && transform.childCount > 0)
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    var child = transform.GetChild(i);
                    if (child == roofPivot) continue;
                    if (child.GetComponent<ParticleSystem>() != null) continue;
                    visualModelTransform = child;
                    break;
                }
            }

            if (visualModelTransform != null)
            {
                roofFollowsModel = RoofPivot.IsChildOf(visualModelTransform);
                initialVisualLocalPos = visualModelTransform.localPosition;
                initialVisualLocalRot = visualModelTransform.localRotation;
            }

            if (wheelDustParticle != null)
                wheelDustParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            CacheWheelTransforms();
        }

        private void CacheWheelTransforms()
        {
            wheelTransforms.Clear();
            hubs.Clear();
            wheelTravel = 0f;
            var allChildren = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allChildren.Length; i++)
            {
                var t = allChildren[i];
                if (t == transform) continue;
                string lower = t.name.ToLowerInvariant();
                if (lower.Contains("wheel") || lower.Contains("tire"))
                {
                    if (!t.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                    // Some FBXs store all four wheels relative to the body origin.
                    // Keep each mesh centre fixed in its parent's suspension space.
                    Bounds bounds = filter.sharedMesh.bounds;
                    Vector3 offset = Vector3.Scale(bounds.center, t.localScale);
                    float radius = Mathf.Max(t.TransformVector(Vector3.up * bounds.extents.y).magnitude,
                                             t.TransformVector(Vector3.forward * bounds.extents.z).magnitude);
                    hubs.Add(new Hub
                    {
                        center = t.localPosition + t.localRotation * offset,
                        scaledOffset = offset,
                        rest = t.localRotation,
                        degreesPerMetre = radius > .05f ? Mathf.Rad2Deg / radius : 65f
                    });
                    wheelTransforms.Add(t);
                }
            }
        }

        public virtual void OnSpawn()
        {
            wheelObserver = null;
            SetRemoteWheels(false);
            ResetDamage?.Invoke(this);
            FuelFailure = false;
            SpawnVersion++;
            TrafficWreck=Bypassing=false;
            lastTrafficStep = 0f;
            armorHits = StartingArmor;
            singleShield = false;
            wheelTravel = 0;
            RotateWheels(0f, transform.position.z);
            coastRemaining=0;
            catchBoostRemaining = 0f;
            catchAge = 1f;
            catchOffset = 0f;
            IsOperational = true;
            IsPlayerHijacked = false;
            IsOncomingTraffic = false;
            IsSkillActive = false;
            isSmashedAway = false;
            speedMultiplier = 1.0f;
            currentSteerVelocity = 0.0f;
            ResetLean();
            skillCooldownTimer = 0.0f;
            invulnerableTimer = 0.0f;
            slipTimer = 0.0f;
            rampAirTimer = 0.0f;
            ClearStunts();
            ImpactForce = 0f;
            turboPadBoostTimer = 0.0f;
            burnoutMultiplier = turboMultiplier = 1f;
            baseGroundY = 0.45f;
            playerActiveSpeed = defaultBaseSpeed;
            Passing=false;
            shiftTime=yieldUntil=heldPace=0;
            requestedCruise=0;
            trafficCruiseSpeed = defaultBaseSpeed * UnityEngine.Random.Range(0.62f, 0.82f);
            nearMissedIds.Clear();

            transform.rotation = Quaternion.identity;
            if (visualModelTransform != null)
            {
                visualModelTransform.localPosition = initialVisualLocalPos;
                visualModelTransform.localRotation = initialVisualLocalRot;
            }

            if (mainCollider != null) mainCollider.enabled = true;

            var rage = GetComponent<VehicleRageController>();
            if (rage != null)
            {
                rage.RefillFuel();
            }
        }

        public virtual void OnDespawn()
        {
            wheelObserver = null;
            SetRemoteWheels(false);
            ResetDamage?.Invoke(this);
            FuelFailure = false;
            StopAllCoroutines();
            IsPlayerHijacked = false;
            IsSkillActive = false;
            isSmashedAway = false;
            nearMissedIds.Clear();
        }

        public void ConfigureStats(float customBaseSpeed, float customSteerSensitivity, float maxFuelSeconds)
        {
            defaultBaseSpeed = customBaseSpeed;
            baseSpeed = customBaseSpeed;
            playerActiveSpeed = customBaseSpeed;
            steerSensitivity = customSteerSensitivity;

            var rage = GetComponent<VehicleRageController>();
            if (rage != null)
            {
                rage.InitializeFuel(maxFuelSeconds);
            }
        }

        public void ConfigureAsTraffic(float cruiseSpeed, bool oncoming)
        {
            requestedCruise=oncoming ? 0 : cruiseSpeed;
            trafficCruiseSpeed = oncoming ? cruiseSpeed : Mathf.Min(cruiseSpeed,defaultBaseSpeed*.65f);
            IsOncomingTraffic = oncoming;
            transform.rotation = oncoming ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        }

        public void GrantTemporaryInvulnerability(float seconds)
        {
            invulnerableTimer = Mathf.Max(invulnerableTimer, seconds);
        }

        protected virtual void Update()
        {
            if (isSmashedAway)
            {
                UpdateSmashedFlight();
                return;
            }

            if (TrafficWreck) { TickWreck(); return; }
            if (!IsOperational) return;

            if (invulnerableTimer > 0.0f) invulnerableTimer -= Time.deltaTime;
            if (skillCooldownTimer > 0.0f) skillCooldownTimer -= Time.deltaTime;
            if (slipTimer > 0.0f) slipTimer -= Time.deltaTime;
            if (turboPadBoostTimer > 0f) turboPadBoostTimer -= Time.deltaTime;

            if(coastRemaining>0 && !IsPlayerHijacked)
            {
                coastRemaining-=Time.deltaTime;
                if(coastRemaining<=0) trafficCruiseSpeed=defaultBaseSpeed*.5f;
            }
            float previousZ = transform.position.z;
            MoveForward();
            if (Bypassing)
            {
                var p=transform.position;
                float step=Mathf.MoveTowards(p.x,shoulderX,11f*Time.deltaTime);
                float yaw=Mathf.Clamp((shoulderX-p.x)*10f,-24f,24f);
                p.x=step;
                transform.SetPositionAndRotation(p,Quaternion.Euler(0,180-yaw,0));
            }
            if (!IsPlayerHijacked && shoveSpeed != 0f)
            {
                var pos = transform.position;
                pos.x = Mathf.Clamp(pos.x + shoveSpeed * Time.deltaTime, minXLane, maxXLane);
                transform.position = pos;
                shoveSpeed = Mathf.MoveTowards(shoveSpeed,0,44f*Time.deltaTime);
            }
            if (catchBoostRemaining > 0f) catchBoostRemaining = Mathf.Max(0f, catchBoostRemaining - Time.deltaTime);
            UpdateRampAirborneArc();
            float wheelZ = transform.position.z;
            RotateWheels(Mathf.Abs(wheelZ - previousZ), wheelZ);
            UpdateVisualSuspensionAndTilt();

            if (IsPlayerHijacked && !IsRampAirborne &&
                HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.HasControl(this)!=true)
            {
                CheckPlayerVehicleCollisionsAndNearMisses();
            }
        }

        protected virtual void MoveForward()
        {
            float directionSign = IsOncomingTraffic ? -1.0f : 1.0f;
            float slipFactor = slipTimer > 0.0f ? 0.45f : 1.0f;
            float deltaZ = CurrentForwardSpeed * slipFactor * directionSign * Time.deltaTime;
            var route=HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance;
            if (IsPlayerHijacked && route!=null) deltaZ=route.Step(this,deltaZ);
            // Cover the ramp entrance even if one long frame crossed the whole trigger.
            lastTrafficStep = IsPlayerHijacked ? 0f : Mathf.Abs(deltaZ);
            transform.Translate(Vector3.forward * deltaZ, Space.World);


            if (IsPlayerHijacked && route!=null && route.HasControl(this)) LetGoOfWheel();
            else if (IsPlayerHijacked) FollowSteer();
            else currentSteerVelocity *= Mathf.Exp(-Time.deltaTime * Mathf.Lerp(5.8f,9f,Agility));
        }

        // Only civilian traffic prefabs have baked wheels. The player and wrecks
        // retain the original renderers and wheel transforms.
        private Transform wheelObserver;
        private MeshRenderer remoteWheels;
        // Owned by SetRemoteWheels, including pool resets. Keep paint checks live for wrecks/gold.
        private bool distantWheels;
        private MeshRenderer[] individualWheels;
        private bool checkedWheelMesh;

        internal void BindTrafficWheels(GameObject prefab, Transform observer)
        {
            wheelObserver = observer;
            if (checkedWheelMesh) return;
            checkedWheelMesh = true;
            string key = prefab.name;
            if (!key.StartsWith("Traffic_", StringComparison.Ordinal) && !key.StartsWith("Map_", StringComparison.Ordinal) || wheelTransforms.Count < 4) return;
            var mesh = Resources.Load<Mesh>("TrafficWheels/" + key);
            if (!mesh || mesh.subMeshCount != 2) return;

            individualWheels = new MeshRenderer[wheelTransforms.Count];
            for (int i = 0; i < wheelTransforms.Count; i++)
            {
                var wheel = wheelTransforms[i];
                if (wheel.parent != visualModelTransform ||
                    !wheel.TryGetComponent(out individualWheels[i])) return;
            }
            var group = new GameObject("Distant tyres") { layer = individualWheels[0].gameObject.layer };
            group.transform.SetParent(visualModelTransform, false);
            group.AddComponent<MeshFilter>().sharedMesh = mesh;
            remoteWheels = group.AddComponent<MeshRenderer>();
            remoteWheels.enabled = false;
            remoteWheels.sharedMaterials = individualWheels[0].sharedMaterials;
            remoteWheels.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            BindDistantBody(key, group.transform);
        }

        // A baked single-draw copy of body and wheels (Hijack Highway > Bake distant traffic bodies).
        // Used only while the body keeps its prefab paint and has no property block (wreck, gold).
        private MeshRenderer remoteBody;
        private MeshRenderer nearBody;
        private Material[] nearBodyPaint;
        private static readonly List<Material> paintProbe = new List<Material>(8);

        private void BindDistantBody(string key, Transform tyres)
        {
            var mesh = Resources.Load<Mesh>("TrafficFar/" + key);
            var paint = Resources.Load<Material>("TrafficFar/Paint");
            if (!mesh || !paint) return;
            foreach (var part in visualModelTransform.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (part.transform == tyres || Array.IndexOf(individualWheels, part) >= 0) continue;
                if (nearBody) return;
                nearBody = part;
            }
            if (!nearBody) return;
            nearBodyPaint = nearBody.sharedMaterials;
            var group = new GameObject("Distant body") { layer = nearBody.gameObject.layer };
            group.transform.SetParent(visualModelTransform, false);
            group.AddComponent<MeshFilter>().sharedMesh = mesh;
            remoteBody = group.AddComponent<MeshRenderer>();
            remoteBody.enabled = false;
            remoteBody.sharedMaterial = paint;
            remoteBody.shadowCastingMode = nearBody.shadowCastingMode;
            remoteBody.receiveShadows = nearBody.receiveShadows;
            remoteBody.lightProbeUsage = nearBody.lightProbeUsage;
            remoteBody.reflectionProbeUsage = nearBody.reflectionProbeUsage;
        }

        private bool BodyKeepsPrefabPaint()
        {
            if (nearBody.HasPropertyBlock()) return false;
            nearBody.GetSharedMaterials(paintProbe);
            if (paintProbe.Count != nearBodyPaint.Length) return false;
            for (int i = 0; i < nearBodyPaint.Length; i++)
                if (paintProbe[i] != nearBodyPaint[i]) return false;
            return true;
        }

        private void SetRemoteWheels(bool distant)
        {
            if (!remoteWheels) return;
            if (!distant && !distantWheels) return;
            bool showingBody = remoteBody && remoteBody.enabled;
            bool whole = distant && remoteBody &&
                (showingBody ? !nearBody.HasPropertyBlock() : BodyKeepsPrefabPaint());
            if (distantWheels == distant && showingBody == whole) return;
            if (showingBody != whole)
            {
                remoteBody.enabled = whole;
                nearBody.forceRenderingOff = whole;
            }
            bool tyres = distant && !whole;
            if (remoteWheels.enabled != tyres) remoteWheels.enabled = tyres;
            if (distantWheels == distant) return;
            distantWheels = distant;
            foreach (var part in individualWheels) part.forceRenderingOff = distant;
        }


        private void RotateWheels(float distance, float wheelZ)
        {
            wheelTravel += distance;
            if (remoteWheels)
            {
                // Hysteresis prevents flicker when matching an NPC's speed.
                float limit = distantWheels ? 20f : 25f;
                bool distant = !IsPlayerHijacked && wheelObserver &&
                    wheelZ - wheelObserver.position.z > limit;
                SetRemoteWheels(distant);
                if (distant) return;
            }
            float previousRate = 0f;
            Quaternion spin = Quaternion.identity;
            for (int i = 0; i < wheelTransforms.Count; i++)
            {
                var wheel = wheelTransforms[i];
                if (wheel == null) continue;
                var hub = hubs[i];
                // Only reuse identical angular travel. Different axle radii keep their own spin.
                if (hub.degreesPerMetre != previousRate)
                {
                    previousRate = hub.degreesPerMetre;
                    spin = Quaternion.AngleAxis((wheelTravel * previousRate) % 360f, Vector3.right);
                }
                var rotation = hub.rest * spin;
                wheel.SetLocalPositionAndRotation(hub.center - rotation * hub.scaledOffset, rotation);
            }
        }

        public virtual void Steer(float normalizedDeltaX)
        {
            if (!IsOperational || !IsPlayerHijacked) return;

            // The whole drag always arrives, at any frame rate. Nothing piles up behind the edge of the road,
            // so the car answers at once when the finger turns back.
            float x = transform.position.x;
            steerPending = Mathf.Clamp(x + steerPending + normalizedDeltaX * Handling, minXLane, maxXLane) - x;
        }

        private float steerPending;
        // No faster to the side than this. Without it one flick jumped over a whole lane between two frames, straight
        // through the car in it.
        private const float SideSpeed = 36f;

        // The car closes in on the finger within a few hundredths of a second: a body with weight, not a cursor.
        // Real time, because a finger does not slow down with the game.
        private void FollowSteer()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (Time.timeScale <= 0f || dt <= 0f) return;
            float step = Mathf.Clamp(steerPending * (1f - Mathf.Exp(-dt / Mathf.Lerp(.052f, .032f, Agility))), -SideSpeed * dt, SideSpeed * dt);
            steerPending -= step;
            Vector3 pos = transform.position;
            float x = Mathf.Clamp(pos.x + step, minXLane, maxXLane);
            float speed = (x - pos.x) / dt;
            if (step != 0f) transform.position = new Vector3(x, pos.y, pos.z);
            // Quick to build up and to turn round, slow to die out: camera, rider and tyre smoke read this.
            bool building = Mathf.Abs(speed) > Mathf.Abs(currentSteerVelocity) || speed * currentSteerVelocity < 0f;
            currentSteerVelocity = Mathf.Lerp(currentSteerVelocity, speed,
                1f - Mathf.Exp(-dt * (building ? 24f : Mathf.Lerp(5.8f, 9f, Agility))));
            // The body lets go sooner than the camera and the smoke.
            building = Mathf.Abs(speed) > Mathf.Abs(swerve) || speed * swerve < 0f;
            swerve = Mathf.Lerp(swerve, speed, 1f - Mathf.Exp(-dt * (building ? 24f : 16f)));
        }

        // The police exit drives the car itself and takes it off this road. Steering that kept running here pulled the
        // car back into the lanes, out of the picture, and saved up a dart for the moment the wheel came back.
        private void LetGoOfWheel()
        {
            steerPending = 0f;
            currentSteerVelocity *= Mathf.Exp(-Time.deltaTime * 9f);
            swerve *= Mathf.Exp(-Time.deltaTime * 16f);
        }

        internal float LeanYaw => leanYaw;
        private float swerve, leanYaw, leanYawSpeed, leanRoll, leanRollSpeed, leanLift;

        private void ResetLean() => steerPending = swerve = leanYaw = leanYawSpeed = leanRoll = leanRollSpeed = leanLift = 0f;

        // The nose swings toward the new lane first, the body rolls after it and settles without rocking: weaving all the time must not make anyone seasick.
        private void SpringLean()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (Time.timeScale <= 0f) return;
            float drift = Mathf.Abs(swerve);
            // A resting thumb trembles by a pixel. That must not shake the car.
            float push = swerve / (drift + 10f) * Mathf.InverseLerp(.2f, 2.2f, drift);
            float yaw = push * 16f * Mathf.Lerp(.78f, 1.1f, Agility);
            float roll = -push * 15f * Mathf.Lerp(.72f, 1.05f, Agility);
            float pace = Mathf.Lerp(.8f, 1.1f, Agility);
            for (float left = dt; left > 0f; left -= 1f / 120f)
            {
                float h = Mathf.Min(left, 1f / 120f);
                Spring(ref leanYaw, ref leanYawSpeed, yaw, 15f * pace, .85f, h);
                Spring(ref leanRoll, ref leanRollSpeed, roll, 11f * pace, .8f, h);
            }
            // Roll over the outer wheels instead of sinking them into the road.
            float half = mainCollider != null ? mainCollider.size.x * .5f * transform.lossyScale.x : 1f;
            leanLift = Mathf.Sin(Mathf.Abs(leanRoll) * Mathf.Deg2Rad) * half * .7f;
        }

        private static void Spring(ref float value, ref float speed, float goal, float rate, float damping, float h)
        {
            speed += (rate * rate * (goal - value) - 2f * damping * rate * speed) * h;
            value += speed * h;
        }

        /// <summary>
        /// Forgiving arcade collision check + Near-Miss detector for the currently ridden vehicle.
        /// </summary>
        private void CheckPlayerVehicleCollisionsAndNearMisses()
        {
            if (GlobalSpeedScale <= 0.05f || Time.timeScale <= 0f) return;

            Bounds worldBounds = GetApproximateWorldBounds();
            Vector3 center = worldBounds.center;
            Vector3 crashHalfExtents = new Vector3(
                worldBounds.extents.x * 0.76f,
                Mathf.Max(worldBounds.extents.y * 0.8f, 0.8f),
                worldBounds.extents.z * 0.80f
            );

            // 1. Inner Hitbox: Crash or Smash!
            int hitCount = Physics.OverlapBoxNonAlloc(center, crashHalfExtents, overlapBuffer, transform.rotation);
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = overlapBuffer[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;

                // Check other vehicles
                var otherVehicle = col.GetComponentInParent<BaseVehicle>();
                if (otherVehicle != null && otherVehicle != this && (otherVehicle.IsOperational || otherVehicle.TrafficWreck) && !otherVehicle.isSmashedAway)
                {
                    if(otherVehicle.Passing || otherVehicle.RampLift>1.65f) continue;
                    ImpactForce = Mathf.InverseLerp(2f, 32f, (Velocity - otherVehicle.Velocity).magnitude);
                    if (AbsorbImpact())
                    {
                        otherVehicle.SmashAway(transform.position);
                        OnAnyObstacleSmashed?.Invoke(this, otherVehicle.transform.position);
                    }
                    else if (!IsInvulnerable)
                    {
                        otherVehicle.SmashAway(transform.position);
                        Crash();
                        return;
                    }
                }
            }

            // 2. Outer Box: Near-Miss Bonus Detection!
            Vector3 nearMissHalfExtents = new Vector3(
                worldBounds.extents.x * 1.55f,
                crashHalfExtents.y,
                worldBounds.extents.z * 0.95f
            );

            int nearCount = Physics.OverlapBoxNonAlloc(center, nearMissHalfExtents, overlapBuffer, transform.rotation);
            for (int i = 0; i < nearCount; i++)
            {
                Collider col = overlapBuffer[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;

                var otherVehicle = col.GetComponentInParent<BaseVehicle>();
                if (otherVehicle != null && otherVehicle != this && otherVehicle.IsOperational)
                {
                    int id = otherVehicle.GetInstanceID();
                    if (!nearMissedIds.Contains(id))
                    {
                        nearMissedIds.Add(id);
                        OnNearMissTriggered?.Invoke(otherVehicle.transform.position + Vector3.up * 1.8f);
                    }
                }
            }
        }

        // Convert a point on the resting chassis to the current suspended body pose.
        internal void ExhaustPose(out Vector3 rear, out Quaternion rotation, out float halfWidth)
        {
            var body = transform;
            rotation = body.rotation;
            if (mainCollider != null)
            {
                var size = mainCollider.size;
                rear = body.TransformPoint(mainCollider.center + new Vector3(0, -.24f * size.y, -.5f * size.z));
                halfWidth = body.TransformVector(Vector3.right * size.x).magnitude * .5f;
            }
            else
            {
                var bounds = GetApproximateWorldBounds();
                halfWidth = bounds.extents.x;
                rear = bounds.center - body.forward * bounds.extents.z - body.up * (.48f * bounds.extents.y);
            }
            if (!enableSuspension || visualModelTransform == null || visualModelTransform == body ||
                visualModelTransform.parent != body) return;
            var delta = visualModelTransform.rotation * Quaternion.Inverse(rotation * initialVisualLocalRot);
            rear = visualModelTransform.position + delta * (rear - body.TransformPoint(initialVisualLocalPos));
            rotation = delta * rotation;
        }

        public Bounds GetApproximateWorldBounds()
        {
            if (mainCollider != null)
            {
                // A collider keeps the pose of the last physics step. In a quick swerve the crash box, the ground
                // shadow and the shield trailed metres behind the car on screen, so measure the ridden car as it stands.
                if (!IsPlayerHijacked || !mainCollider.enabled) return mainCollider.bounds;
                Matrix4x4 m = transform.localToWorldMatrix;
                Vector3 half = mainCollider.size * .5f;
                Vector3 x = m.MultiplyVector(new Vector3(half.x, 0f, 0f)), y = m.MultiplyVector(new Vector3(0f, half.y, 0f)),
                    z = m.MultiplyVector(new Vector3(0f, 0f, half.z));
                return new Bounds(m.MultiplyPoint3x4(mainCollider.center), 2f * new Vector3(
                    Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                    Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y),
                    Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z)));
            }

            var rend = GetComponentInChildren<Renderer>();
            if (rend != null)
            {
                return rend.bounds;
            }

            return new Bounds(transform.position + Vector3.up * 0.9f, new Vector3(2.2f, 1.8f, 4.4f));
        }

        /// <summary>
        /// Sends this vehicle flying off the highway when smashed by Steamroller, Police Boost, or Crash impact.
        /// </summary>
        public void SmashAway(Vector3 impactOrigin) => BreakAway(impactOrigin,true);
        internal void RoadAccident() => BreakAway(new Vector3(0,0,transform.position.z),false);

        private void BreakAway(Vector3 impactOrigin,bool credited)
        {
            SetRemoteWheels(false);
            if (isSmashedAway) return;
            TrafficWreck=false;
            if(credited)
            {
                ScoreManager.Instance?.RecordSmash();
                Smashed?.Invoke(this, impactOrigin);
            }

            IsOperational = false;
            IsPlayerHijacked = false;
            isSmashedAway = true;

            if (mainCollider != null) mainCollider.enabled = false;

            float sideDir = transform.position.x >= impactOrigin.x ? 1.0f : -1.0f;
            if (Mathf.Abs(transform.position.x - impactOrigin.x) < 0.2f)
            {
                sideDir = UnityEngine.Random.value > 0.5f ? 1f : -1f;
            }

            smashFlyVelocity = new Vector3(sideDir * UnityEngine.Random.Range(9f, 14f), UnityEngine.Random.Range(7f, 11f), CurrentForwardSpeed + 10f);
            smashAngularVelocity = new Vector3(UnityEngine.Random.Range(-260f, 260f), sideDir * 320f, -sideDir * 380f);
        }

        internal void SmashOnExit(Vector3 impact, bool glancing)
        {
            if (isSmashedAway) return;
            SmashAway(impact);
            float side = Mathf.Sign(smashFlyVelocity.x);
            // Glancing blows spin out low; a square collision vaults the rear axle.
            smashFlyVelocity.y = glancing ? 3.8f : 8.4f;
            smashAngularVelocity = glancing
                ? new Vector3(28f, side * 510f, -side * 48f)
                : new Vector3(425f, side * 95f, -side * 145f);
        }

        private void UpdateSmashedFlight()
        {
            smashFlyVelocity.y -= 24.0f * Time.deltaTime;
            transform.position += smashFlyVelocity * Time.deltaTime;
            transform.Rotate(smashAngularVelocity * Time.deltaTime, Space.World);
        }


        /// <summary>
        /// Gently nudges non-player traffic away from the given lane X (used by Police Siren).
        /// </summary>
        public void NudgeAwayFromLane(float sirenX, float strength = 6.0f)
        {
            if (IsPlayerHijacked || !IsOperational || isSmashedAway) return;
            float dir = transform.position.x >= sirenX ? 1.0f : -1.0f;
            Vector3 pos = transform.position;
            pos.x = Mathf.Clamp(pos.x + dir * strength * Time.deltaTime, minXLane, maxXLane);
            transform.position = pos;
        }

        private void UpdateVisualSuspensionAndTilt()
        {
            if (!enableSuspension || visualModelTransform == null) return;

            float speedFactor = CurrentForwardSpeed / Mathf.Max(baseSpeed, 1.0f);
            bounceTimer += Time.deltaTime * bounceFrequency * speedFactor;
            float bounceY = Mathf.Sin(bounceTimer) * bounceAmplitude;

            Vector3 currentLocalPos = initialVisualLocalPos;
            UpdateCatchSuspension();
            currentLocalPos.y += bounceY;
            if (catchOffset != 0f) currentLocalPos.y += catchOffset / Mathf.Max(0.01f, transform.lossyScale.y);
            if (IsPlayerHijacked)
            {
                SpringLean();
                currentLocalPos.y += leanLift / Mathf.Max(.01f, transform.lossyScale.y);
            }
            visualModelTransform.localPosition = currentLocalPos;

            float normalizedSteer = Mathf.Clamp(currentSteerVelocity / Mathf.Max(steerSensitivity, 1f), -1.5f, 1.5f);
            float response = Agility;
            float targetRollZ = -normalizedSteer * rollAngleMax * Mathf.Lerp(.62f,1.12f,response);
            float targetYawY = normalizedSteer * yawAngleMax * Mathf.Lerp(.7f,1.1f,response);
            float targetPitchX = (IsBoosting ? -pitchAngleMax : 0.0f);
            // A short tail step, visual only: keep the traffic sweep and landing lanes stable.
            if (!IsPlayerHijacked && coastRemaining > .38f && !IsRampAirborne)
            {
                float slide = Mathf.Sin(Mathf.PI * Mathf.Clamp01((.9f - coastRemaining) / .52f));
                targetYawY += departureSide * 11f * slide;
                targetRollZ -= departureSide * 4f * slide;
                targetPitchX += 3f * slide;
            }
            if (IsRampAirborne)
            {
                // Nose pitches up on takeoff and levels smoothly before landing!
                float airT = 1.0f - Mathf.Clamp01(rampAirTimer / Mathf.Max(0.1f, rampAirDuration));
                targetPitchX = Mathf.Lerp(-24.0f, 10.0f, airT);
            }

            // The ridden car leans on springs of its own (SpringLean). Traffic keeps the plain easing.
            if (IsPlayerHijacked) targetYawY = targetRollZ = 0f;
            else if (leanYaw != 0f || leanRoll != 0f)
            {
                // Just left behind in mid-swerve: straighten out from here, do not snap.
                targetVisualRotation = visualModelTransform.localRotation;
                ResetLean();
            }
            Quaternion desiredRot = initialVisualLocalRot * Quaternion.Euler(targetPitchX, targetYawY, targetRollZ);
            targetVisualRotation = Quaternion.Slerp(targetVisualRotation, desiredRot, 1f - Mathf.Exp(-Time.deltaTime * tiltSmoothSpeed * Mathf.Lerp(.8f,1.35f,response)));
            visualModelTransform.localRotation = IsPlayerHijacked
                ? Quaternion.Euler(0f, leanYaw, leanRoll) * targetVisualRotation : targetVisualRotation;
        }

        private float shoveSpeed;

        internal void PushFromPickup(float originX)
        {
            if (!IsOperational || IsPlayerHijacked || IsRampAirborne || Shifting || Passing) return;
            float dx = transform.position.x - originX;
            float side = Mathf.Abs(dx) < .15f ? (originX > 0 ? -1f : 1f) : Mathf.Sign(dx);
            shoveSpeed = side * 18f;
        }
        private MeshRenderer[] goldMeshes;
        private MaterialPropertyBlock[] oldPaint;
        private static readonly int BaseTint = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyTint = Shader.PropertyToID("_Color");
        public bool IsGoldenRide { get; private set; }
        public float LandingRadius { get; private set; }

        internal void ApplyLandingStunts()
        {
            int gold = CasualUpgradeHelper.StuntLevel(Stunt.Gold);
            if (gold > 0 && UnityEngine.Random.value < .1f * gold) PaintGold();
            int rank = CasualUpgradeHelper.StuntLevel(Stunt.Landing);
            if (rank == 0) return;
            LandingRadius = 3f + rank;
            Vector3 origin = transform.position;
            int count = Physics.OverlapSphereNonAlloc(origin,LandingRadius,overlapBuffer);
            for (int i=0;i<count;i++)
            {
                var other = overlapBuffer[i].GetComponentInParent<BaseVehicle>();
                if (other == null || other == this || !other.IsOperational || other.IsPlayerHijacked) continue;
                float dx = other.transform.position.x - origin.x;
                float side = Mathf.Abs(dx) < .1f ? (origin.x > 0 ? -1f : 1f) : Mathf.Sign(dx);
                other.shoveSpeed = side * (8f + 3f * rank);
            }
        }

        private void PaintGold()
        {
            IsGoldenRide = true;
            if (goldMeshes == null)
            {
                goldMeshes = GetComponentsInChildren<MeshRenderer>(true);
                oldPaint = new MaterialPropertyBlock[goldMeshes.Length];
            }
            var paint = new MaterialPropertyBlock();
            Color gold = new Color(1f,.67f,.09f);
            for (int i=0;i<goldMeshes.Length;i++)
            {
                var mesh = goldMeshes[i];
                if (!mesh) continue;
                if (oldPaint[i] == null) oldPaint[i] = new MaterialPropertyBlock();
                mesh.GetPropertyBlock(oldPaint[i]);
                mesh.GetPropertyBlock(paint);
                paint.SetColor(BaseTint,gold);
                paint.SetColor(LegacyTint,gold);
                mesh.SetPropertyBlock(paint);
            }
        }

        private void ClearStunts()
        {
            shoveSpeed = LandingRadius = 0f;
            if (!IsGoldenRide) return;
            IsGoldenRide = false;
            for (int i=0;i<goldMeshes.Length;i++)
                if (goldMeshes[i] && oldPaint[i] != null)
                    goldMeshes[i].SetPropertyBlock(oldPaint[i].isEmpty ? null : oldPaint[i]);
        }

        public virtual void OnHijacked()
        {
            ClearStunts();
            coastRemaining=0;
            slipTimer = currentSteerVelocity = 0f;
            ResetLean();
            targetVisualRotation = initialVisualLocalRot;
            if (visualModelTransform != null && visualModelTransform != transform)
                visualModelTransform.localRotation = initialVisualLocalRot;
            Passing=false;
            shiftTime=yieldUntil=0;
            SetRemoteWheels(false);
            IsPlayerHijacked = true;
            burnoutMultiplier = 1f;
            IsOncomingTraffic = false;
            transform.rotation = Quaternion.identity;
            playerActiveSpeed = defaultBaseSpeed;
            speedMultiplier = 1.0f;

            GrantTemporaryInvulnerability(.4f);

            OnAnyVehicleHijacked?.Invoke(this);
        }

        public virtual void OnAbandoned()
        {
            ClearStunts();
            requestedCruise=0;
            float carry=CurrentForwardSpeed/Mathf.Max(.1f,GlobalSpeedScale);
            catchBoostRemaining=0;
            IsPlayerHijacked=false;
            trafficCruiseSpeed=Mathf.Clamp(carry,defaultBaseSpeed*.85f,defaultBaseSpeed*1.65f);
            if (this is Subclasses.Steamroller && IsSkillActive)
                trafficCruiseSpeed = Mathf.Max(trafficCruiseSpeed, defaultBaseSpeed*1.65f);
            singleShield = false;
            coastRemaining=.9f;
            departureSide = Mathf.Abs(currentSteerVelocity) > .5f
                ? Mathf.Sign(currentSteerVelocity) : (transform.position.x < 0f ? -1f : 1f);
            if (enableSuspension && visualModelTransform != null && visualModelTransform != transform)
            {
                catchAge = 0f;
                catchDepth = .135f;
            }
        }

        internal void FuelStop()
        {
            if (!IsOperational) return;
            FuelFailure = true;
            Crash();
        }

        public virtual void Crash()
        {
            ClearStunts();
            if (!IsOperational) return;

            IsOperational = false;
            IsPlayerHijacked = false;
            OnVehicleCrashed?.Invoke(this);
            OnAnyVehicleCrashed?.Invoke(this);
        }

        /// <summary>
        /// Restores this vehicle after a Rewarded Ad / Second-Chance Revive.
        /// </summary>
        public void RestoreForRevive()
        {
            ResetDamage?.Invoke(this);
            FuelFailure = false;
            catchBoostRemaining = 0f;
            IsOperational = true;
            isSmashedAway = false;
            SetRemoteWheels(false);
            IsPlayerHijacked = true;
            speedMultiplier = 1.0f;
            if (mainCollider != null) mainCollider.enabled = true;
            GrantTemporaryInvulnerability(3.0f);

            var rage = GetComponent<VehicleRageController>();
            if (rage != null) rage.RefillFuel();
        }

        public void SetSpeedMultiplier(float multiplier)
        {
            speedMultiplier = Mathf.Max(0.1f, multiplier);
        }

        /// <summary>
        /// Launches this vehicle smoothly into a thrilling mid-air ramp jump over highway traffic!
        /// </summary>
        public void LaunchOffRamp(float peakHeight = 5.4f, float airDuration = 1.25f)
        {
            if (IsRampAirborne || !IsOperational) return;
            baseGroundY = transform.position.y;
            rampPeakHeight = peakHeight;
            rampAirDuration = airDuration;
            rampAirTimer = airDuration;
            GrantTemporaryInvulnerability(airDuration + 0.45f);
            turboMultiplier = Mathf.Max(turboPadBoostTimer > 0f ? turboMultiplier : 1f, 1.38f);
            turboPadBoostTimer = Mathf.Max(turboPadBoostTimer, airDuration + 0.35f);

            OnRampLaunchedGlobal?.Invoke(this);
        }

        /// <summary>
        /// Triggers a Turbo Speed Strip boost with brief impact shield.
        /// </summary>
        public void TriggerTurboPadBoost(float boostMult = 1.60f, float duration = 2.0f)
        {
            if (!IsOperational) return;
            turboMultiplier = Mathf.Max(turboPadBoostTimer > 0f ? turboMultiplier : 1f, boostMult);
            turboPadBoostTimer = Mathf.Max(turboPadBoostTimer, duration);
            GrantTemporaryInvulnerability(.4f);
            OnTurboPadBoostedGlobal?.Invoke(this);
        }

        /// <summary>
        /// Applies gentle centrifugal lateral drift during sweeping Highway Curve sections
        /// so the player actively counter-steers around the bend!
        /// </summary>
        public void ApplyCurveCentrifugalDrift(float lateralUnitsPerSecond)
        {
            if (!IsOperational || !IsPlayerHijacked || IsRampAirborne) return;
            Vector3 pos = transform.position;
            pos.x = Mathf.Clamp(pos.x + lateralUnitsPerSecond * Time.deltaTime, minXLane, maxXLane);
            transform.position = pos;
        }

        private void UpdateRampAirborneArc()
        {
            if (rampAirTimer <= 0.0f) return;

            rampAirTimer -= Time.deltaTime;
            float progress = 1.0f - Mathf.Clamp01(rampAirTimer / Mathf.Max(0.1f, rampAirDuration));
            float arcY = 4.0f * rampPeakHeight * progress * (1.0f - progress);

            Vector3 pos = transform.position;
            pos.y = baseGroundY + arcY;
            transform.position = pos;

            if (rampAirTimer <= 0.0f)
            {
                pos.y = baseGroundY;
                transform.position = pos;
                if (IsPlayerHijacked && HijackHighway.Gameplay.Mechanics.CameraController.Instance != null)
                {
                    HijackHighway.Gameplay.Mechanics.CameraController.Instance.PlayCatchImpulse(.45f);
                }
            }
        }

        public virtual void ActivateSkill()
        {
            // Base sedan/taxi has a mini Turbo Hop/Horn or no special skill
        }

        protected void StartSkillCooldown()
        {
            skillCooldownTimer = skillCooldownSeconds;
        }

        protected void RaiseSkillActivated(string label)
        {
            OnSkillActivatedGlobal?.Invoke(label);
        }

        internal void NotifyFuelDepletedInternal()
        {
            OnVehicleFuelDepleted?.Invoke(this);
        }
    }
}
