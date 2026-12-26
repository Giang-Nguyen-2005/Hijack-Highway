using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Vehicles.Subclasses;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Mechanics;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Audio;
using UnityEngine;

namespace HijackHighway.Systems.Effects
{
    /// <summary>Routes vehicle events to the shared Highway flipbook batches.</summary>
    public class EffectManager : MonoBehaviour, IService
    {
        [SerializeField] private GameObject ejectedDriverPrefab;
        private HighwayFlipbooks artwork;
        [SerializeField] private bool enableVehicleDamage = true;
        [SerializeField] private bool enableLargeDebris = true;
        [SerializeField, Range(2, 8)] private int maximumActiveFragments = 8;
        private WheelBurst wheels;
        private CameraController cameraController;
        private HapticService hapticService;
        private PlayerController playerController;

        private Light nightHeadlight;

        private GameObject runtimeDriverPrefab;
        private readonly Stack<EjectedDriverInstance> idleDrivers = new Stack<EjectedDriverInstance>(4);
        private readonly List<EjectedDriverInstance> activeDrivers = new List<EjectedDriverInstance>(8);

        private class EjectedDriverInstance
        {
            public Transform Root;
            public Vector3 Velocity;
            public Vector3 Spin;
            public float Timer;
        }

        private void Awake()
        {
            ServiceLocator.Register<EffectManager>(this);
            artwork = new HighwayFlipbooks();
            wheels = new WheelBurst(transform, enableVehicleDamage, enableLargeDebris, maximumActiveFragments);
            BuildBlockyDriverTemplate();
            BuildDynamicVehicleAuras();
        }

        private void Start()
        {
            BaseVehicle.OnSkillActivatedGlobal += SkillPulse;
            ServiceLocator.TryGet<HapticService>(out hapticService);
            cameraController = FindFirstObjectByType<CameraController>();
            playerController = FindFirstObjectByType<PlayerController>();

            ExitCrash.Blast += ExitBlast;
            TrafficAvoidance.TrafficImpact += TrafficImpact;
            TrafficAvoidance.TrafficBraking += BrakeLights;
            TrafficSignals.Signal += Indicator;
            PlayerController.OnPlayerJumpedGlobal += Takeoff;
            PlayerController.OnCatchLanded += HandleCatchLanded;
            SlowMoJumpingState.RushImpact += PlayRushImpact;
            SlowMoJumpingState.GrappleMoment += GrappleMoment;
            BaseVehicle.OnAnyVehicleCrashed += HandleVehicleCrashed;
            BaseVehicle.OnAnyObstacleSmashed += HandleObstacleSmashed;
            BaseVehicle.OnNearMissTriggered += HandleNearMiss;
            BaseVehicle.OnRampLaunchedGlobal += HandleRampLaunched;
            BaseVehicle.OnTurboPadBoostedGlobal += HandleTurboPadBoosted;
            RoadHazard.OnHazardSmashedGlobal += HandleHazardSmashed;
            HighwayCoin.OnCoinCollectedGlobal += HandleCoinCollected;
            HighwayPowerup.OnPowerupCollectedGlobal += HandlePowerupCollected;
        }

        private void OnDestroy()
        {
            wheels?.Dispose();
            ExitCrash.Blast -= ExitBlast;
            TrafficAvoidance.TrafficImpact -= TrafficImpact;
            TrafficAvoidance.TrafficBraking -= BrakeLights;
            TrafficSignals.Signal -= Indicator;
            PlayerController.OnPlayerJumpedGlobal -= Takeoff;
            PlayerController.OnCatchLanded -= HandleCatchLanded;
            SlowMoJumpingState.RushImpact -= PlayRushImpact;
            SlowMoJumpingState.GrappleMoment -= GrappleMoment;
            BaseVehicle.OnAnyVehicleCrashed -= HandleVehicleCrashed;
            BaseVehicle.OnAnyObstacleSmashed -= HandleObstacleSmashed;
            BaseVehicle.OnNearMissTriggered -= HandleNearMiss;
            BaseVehicle.OnRampLaunchedGlobal -= HandleRampLaunched;
            BaseVehicle.OnTurboPadBoostedGlobal -= HandleTurboPadBoosted;
            RoadHazard.OnHazardSmashedGlobal -= HandleHazardSmashed;
            HighwayCoin.OnCoinCollectedGlobal -= HandleCoinCollected;
            HighwayPowerup.OnPowerupCollectedGlobal -= HandlePowerupCollected;

            BaseVehicle.OnSkillActivatedGlobal -= SkillPulse;
            artwork?.Dispose();
            ServiceLocator.Unregister<EffectManager>();
        }

        private void Update()
        {
            if (GameSessionManager.Instance?.CurrentState == SessionState.Paused ||
                GameSessionManager.Instance?.CurrentState == SessionState.GameOver) return;
            wheels.Tick(UnityEngine.Time.deltaTime);
            UpdateEjectedDrivers();
            UpdateDynamicVehicleAuras();
        }

        private void LateUpdate()
        {
            // Reuse the last submitted meshes while frozen instead of rebuilding each frame.
            var session = GameSessionManager.Instance;
            if (session != null && session.CurrentState != SessionState.Playing) return;
            artwork.Tick(playerController);
        }

        private void SkillPulse(string label)
        {
            if (playerController == null || playerController.CurrentVehicle == null) return;
            var car = playerController.CurrentVehicle;
            if (artwork.PlayCast(car)) return;
            Vector3 origin = car.transform.position;
            if (car is SportsCarVehicle)
            {
                for (int side=-1;side<=1;side+=2)
                    artwork.Play(RoadFx.NearMissSlash, origin+Vector3.right*side*1.7f+Vector3.up, 4f, side<0);
                return;
            }
            if (car is Steamroller)
                artwork.Play(RoadFx.ImpactBurst,origin+Vector3.forward*2f+Vector3.up,3.6f);
            bool gold = car is TaxiVehicle || car is VipGoldVehicle;
            var tint = gold ? new Color32(255,186,54,255) :
                car is IceCreamTruck ? new Color32(88,255,145,255) : new Color32(255,255,255,255);
            artwork.Play(RoadFx.Shockwave,origin+Vector3.up*.11f,car is PoliceCar ? 8f : 5.8f,tint:tint);
            if (gold) artwork.Play(RoadFx.CoinSparkle,car.RoofPivot.position+Vector3.up*1.3f,2.6f);
        }

        private void UpdateEjectedDrivers()
        {
            for (int i = activeDrivers.Count - 1; i >= 0; i--)
            {
                var d = activeDrivers[i];
                if (d.Root == null)
                {
                    activeDrivers.RemoveAt(i);
                    continue;
                }

                d.Timer += UnityEngine.Time.deltaTime;
                d.Velocity.y -= 22.0f * UnityEngine.Time.deltaTime;
                d.Root.position += d.Velocity * UnityEngine.Time.deltaTime;
                d.Root.Rotate(d.Spin * UnityEngine.Time.deltaTime, Space.World);

                if (d.Root.position.y < 0.35f && d.Velocity.y < 0f)
                {
                    Vector3 p = d.Root.position;
                    p.y = 0.35f;
                    d.Root.position = p;
                    d.Velocity.y = Mathf.Abs(d.Velocity.y) * 0.42f;
                    d.Velocity.z *= 0.6f;
                }

                if (d.Timer >= 2.4f)
                {
                    d.Root.gameObject.SetActive(false);
                    idleDrivers.Push(d);
                    activeDrivers.RemoveAt(i);
                }
            }
        }

        private void UpdateDynamicVehicleAuras()
        {
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            BaseVehicle car = playerController != null ? playerController.CurrentVehicle : null;
            bool activeDrive = car != null && car.IsPlayerHijacked && car.IsOperational && BaseVehicle.GlobalSpeedScale > 0.05f;

            if (!activeDrive)
            {
                if (nightHeadlight != null) nightHeadlight.enabled = false;
                return;
            }
            Vector3 carPos = car.transform.position;
            // The single player light follows the same fade as the traffic lamps.
            if (nightHeadlight != null)
            {
                float darkness = HighwayZoneDirector.Instance != null ? HighwayZoneDirector.Instance.HeadlightWeight : 0f;
                bool isNight = darkness > .1f;
                nightHeadlight.intensity = 4.2f*darkness;
                nightHeadlight.enabled = isNight;
                if (isNight)
                {
                    nightHeadlight.transform.position = carPos + new Vector3(0f, 1.6f, 6.5f);
                }
            }
        }

        private void GrappleMoment(Vector3 point, SlowMoJumpingState.GrapplePhase phase)
        {
            var lime = new Color32(140,255,77,255);
            if (phase == SlowMoJumpingState.GrapplePhase.Latch)
            {
                // GrappleRig plays the V2 Perfect sheet at release.
                EnsureCamera()?.TriggerShake(.06f,.09f);
            }
            else if (phase == SlowMoJumpingState.GrapplePhase.SuperLaunch)
            {
                // GrappleComicFX draws the launch star, frame and trail when its kit is loaded.
                if (!GrappleComicFX.Active)
                    artwork.Play(RoadFx.ImpactBurst, point, 4.1f, tint:new Color32(255,202,52,255));
                EnsureCamera()?.TriggerShake(.09f,.12f);
            }
            else if (phase == SlowMoJumpingState.GrapplePhase.Land || phase == SlowMoJumpingState.GrapplePhase.ComboLand)
            {
                bool combo = phase == SlowMoJumpingState.GrapplePhase.ComboLand;
                if (combo) lime = new Color32(255,202,52,255);
                EnsureHaptics()?.TriggerImpactHaptic(false);
                // GrappleComicFX paints the brush shockwave, dust and ink shards when its kit is loaded.
                if (!GrappleComicFX.Active)
                {
                    artwork.Play(RoadFx.ImpactBurst,point+Vector3.up*.3f,3.2f,tint:lime);
                    point.y = .12f;
                    artwork.Play(RoadFx.Shockwave,point,combo ? 9f : 6.2f,tint:lime);
                }
                EnsureCamera()?.TriggerShake(.12f,.16f);
            }
        }

        private void PlayRushImpact(Vector3 point,bool final)
        {
            if (final) EnsureHaptics()?.TriggerImpactHaptic();
            if (!final) artwork.Play(RoadFx.CrashExplosion,point,4.8f);
            else artwork.Play(RoadFx.ImpactBurst,point,5f);
            point.y = .12f;
            artwork.Play(RoadFx.Shockwave,point,final ? 8f : 4.5f,tint:new Color32(255,201,65,255));
            EnsureCamera()?.TriggerShake(final ? .22f : .09f,final ? .34f : .12f);
        }

        private void Takeoff()
        {
            var car = playerController != null ? playerController.CurrentVehicle : null;
            if (car == null || artwork == null || playerController.JumpingState.IsRush) return;
            var bounds = car.GetApproximateWorldBounds();
            var rear = new Vector3(bounds.center.x, .14f, bounds.min.z);
            for (int side = -1; side <= 1; side += 2)
            {
                var wheel = rear + Vector3.right * (side * bounds.extents.x * .78f);
                artwork.Play(RoadFx.DriftSmoke, wheel, 1.55f, side < 0, tint:new Color32(255,255,255,155));
                artwork.Play(RoadFx.Skid, wheel, 1f, track:Vector3.back * 2.4f);
            }
        }

        private void HandleCatchLanded(CatchFeedback result)
        {
            var vehicle = result.Vehicle;
            EnsureHaptics()?.TriggerImpactHaptic(result.Perfect);
            // Keep steering live through normal catches, emphasize a timed landing.
            if (GameSessionManager.Instance != null)
                GameSessionManager.Instance.BeginImpact(result.Perfect ? .072f : .026f, result.Perfect ? .08f : .7f);
            // Brief tyre contact on ordinary catches. Stunt landings already have a burst.
            if (vehicle.LandingRadius <= 0 && result.Combo<3 && !result.Perfect)
            {
                var contact=vehicle.transform.position-vehicle.transform.forward*.75f;
                contact.y=.22f;
                for(int side=-1;side<=1;side+=2)
                    artwork.Play(RoadFx.DriftSmoke,contact+vehicle.transform.right*(side*.85f),
                        .85f+.4f*result.Strength,side<0,tint:new Color32(255,242,221,158));
            }
            if (vehicle.LandingRadius > 0)
            {
                var center = vehicle.transform.position;
                center.y = .12f;
                artwork.Play(RoadFx.Shockwave,center,2f*vehicle.LandingRadius,tint:new Color32(255,148,62,255));
                artwork.Play(RoadFx.ImpactBurst,center+Vector3.up*.5f,3f);
            }
            else if (result.Perfect || result.Combo >= 2)
            {
                Color tint = result.Perfect ? new Color(1f,.76f,.2f) : new Color(.24f,1f,.84f);
                artwork.Play(RoadFx.Shockwave, vehicle.transform.position + Vector3.up*.1f,
                    2.8f + Mathf.Min(result.Combo,6)*.45f, tint:tint);
            }
            if (result.Perfect || result.Combo >= 3)
            {
                float chain = Mathf.InverseLerp(1f, 8f, result.Combo);
                var accent = result.Perfect ? new Color32(255,218,99,230) :
                    result.Combo>=8 ? new Color32(255,99,76,225) :
                    result.Combo>=5 ? new Color32(255,174,66,215) : new Color32(116,255,235,175);
                var roof = vehicle.RoofPivot.position;
                if (result.Stunt == 5 && vehicle.LandingRadius <= 0f)
                    artwork.Play(RoadFx.ImpactBurst, roof, 2.65f, tint:accent);
                for (int side = -1; side <= 1; side += 2)
                    artwork.Play(RoadFx.NearMissSlash, roof + Vector3.right * side * (1.25f + chain * .45f),
                        1.45f + chain * 1.2f, side < 0, tint:accent);
            }
            if (result.Perfect || vehicle.IsGoldenRide)
                artwork.Play(RoadFx.CoinSparkle,vehicle.RoofPivot.position+Vector3.up,vehicle.IsGoldenRide ? 4f : 2.6f);
            var cam = EnsureCamera();
            if (cam != null) cam.PlayCatchImpulse(result.Strength);
            SpawnEjectedDriver(vehicle.transform.position, vehicle.CurrentForwardSpeed);
        }

        private void BrakeLights(BaseVehicle car)
        {
            car.ExhaustPose(out var rear,out var rotation,out float halfWidth);
            rear+=Vector3.up*.42f-rotation*Vector3.forward*.09f;
            Vector3 offset=rotation*Vector3.right*(halfWidth*.77f);
            var red=new Color32(255,40,26,230);
            artwork.Play(RoadFx.ImpactBurst,rear+offset,.62f,tint:red);
            artwork.Play(RoadFx.ImpactBurst,rear-offset,.62f,tint:red);
        }

        // Amber indicator on one side, or hazards on both when side is 0.
        private void Indicator(BaseVehicle car, float side)
        {
            if (!car) return;
            car.ExhaustPose(out var rear,out var rotation,out float halfWidth);
            rear+=Vector3.up*.42f-rotation*Vector3.forward*.09f;
            Vector3 offset=rotation*Vector3.right*(halfWidth*.82f);
            var amber=new Color32(255,176,24,235);
            if (side >= 0f) artwork.Play(RoadFx.ImpactBurst,rear+offset,.55f,tint:amber);
            if (side <= 0f) artwork.Play(RoadFx.ImpactBurst,rear-offset,.55f,tint:amber);
        }

        private void TrafficImpact(BaseVehicle stopped, BaseVehicle incoming,Vector3 point,bool major)
        {
            // No camera kick, hit stop, player haptics or smash credit for an NPC accident.
            artwork.Play(RoadFx.ImpactBurst,point,major ? 3.6f : 1.5f);
            artwork.Play(RoadFx.DriftSmoke,point,major ? 3.4f : 1.2f);
            if (!major) return;
            wheels.Emit(stopped);
            wheels.Emit(incoming);
            artwork.Play(RoadFx.EngineSmoke,point+Vector3.up*.45f,2.4f);
        }

        private void ExitBlast(BaseVehicle vehicle,Vector3 position,bool primary)
        {
            position.y=.92f;
            artwork.Play(RoadFx.CrashExplosion,position,primary ? 5.8f : 3.9f);
            artwork.Play(RoadFx.DriftSmoke,position+Vector3.up*.62f,primary ? 4.4f : 2.7f);
            if(!primary) return;
            EnsureHaptics()?.TriggerImpactHaptic();
            wheels.Emit(vehicle);
            artwork.Play(RoadFx.Shockwave,new Vector3(position.x,.07f,position.z),6.3f);
            var camera=EnsureCamera();
            if(camera!=null) camera.TriggerShake(.17f,.23f);
        }

        private void HandleVehicleCrashed(BaseVehicle vehicle)
        {
            if (vehicle == null) return;

            if (vehicle.FuelFailure)
            {
                artwork.Play(RoadFx.EngineSmoke, vehicle.transform.position + Vector3.up, 1.4f);
                return;
            }
            wheels.Emit(vehicle);
            float force = vehicle.ImpactForce;
            Vector3 center = vehicle.transform.position + Vector3.up * .9f;
            artwork.Play(RoadFx.CrashExplosion,center,4.3f + 2.5f*force);
            ImpactSparks(center,force);
            var cam = EnsureCamera();
            if (cam != null) cam.TriggerShake(.17f + .24f*force, .18f + .42f*force);
            var hap = EnsureHaptics();
            if (hap != null) hap.TriggerImpactHaptic();
        }

        private void ImpactSparks(Vector3 center, float force)
        {
            artwork.Play(RoadFx.ImpactBurst,center,2.6f + 2.4f*force);
            if (GameSessionManager.Instance != null)
                GameSessionManager.Instance.BeginImpact(.024f + .044f*force, .14f*(1f-force));
        }

        private void HandleObstacleSmashed(BaseVehicle source, Vector3 hitPos)
        {
            float force = source != null ? source.ImpactForce : .5f;
            ImpactSparks(hitPos + Vector3.up*.9f,force);
            var cam = EnsureCamera();
            if (cam != null) cam.TriggerShake(.1f + .16f*force,.1f + .36f*force);
            var hap = EnsureHaptics();
            if (hap != null) hap.TriggerImpactHaptic();
        }

        private void HandleHazardSmashed(Vector3 hitPos)
        {
            artwork.Play(RoadFx.ImpactBurst, hitPos + Vector3.up*.7f, 3.6f);

            var cam = EnsureCamera();
            if (cam != null) cam.TriggerShake(0.15f, 0.24f);
        }

        private void HandleRampLaunched(BaseVehicle car)
        {
            if (car == null) return;
            artwork.Play(RoadFx.DriftSmoke, car.transform.position + Vector3.up*.6f, 3.6f);
            var cam = EnsureCamera();
            if (cam != null) cam.TriggerShake(0.18f, 0.28f);
        }

        private void HandleTurboPadBoosted(BaseVehicle car)
        {
            if (car == null) return;
            artwork.Play(RoadFx.Shockwave, car.transform.position + Vector3.up*.1f, 5.4f);
        }

        private void HandlePowerupCollected(CasualPowerupType type, string msg)
        {
            if (playerController == null || type == CasualPowerupType.FeverNitro) return;
            var car = playerController.CurrentVehicle;
            Vector3 point = car ? car.transform.position : playerController.transform.position;
            if (type == CasualPowerupType.Shockwave)
                artwork.Play(RoadFx.Shockwave, point + Vector3.up * .12f, 2f * HighwayPowerup.ShockRadius, tint:new Color32(255,104,217,255));
            else
            {
                var tint = HighwayPowerup.Tint(type);
                artwork.Play(RoadFx.Shockwave, point + Vector3.up * .14f, 4.2f, tint:tint);
                artwork.Play(RoadFx.CoinSparkle, point + Vector3.up * 1.4f, 3.4f);
            }
        }

        private void HandleNearMiss(Vector3 worldPos)
        {
            if (playerController == null || playerController.CurrentVehicle == null) return;
            Bounds b = playerController.CurrentVehicle.GetApproximateWorldBounds();
            float side = Mathf.Sign(worldPos.x - b.center.x);
            Vector3 edge = b.center + Vector3.right * side * (b.extents.x + .46f);
            artwork.Play(RoadFx.NearMissSlash, edge + Vector3.up*.46f, 3.8f, side < 0);
        }

        private void HandleCoinCollected(Vector3 pos, int amount)
            => artwork.Play(RoadFx.CoinSparkle, pos, 2.0f);

        public void PlayHijackEffect(Vector3 position)
            => artwork.Play(RoadFx.CoinSparkle, position, 3f);

        public void PlayCrashEffect(Vector3 position)
            => artwork.Play(RoadFx.CrashExplosion, position, 6.5f);

        /// A snowball bursts in white puffs, not in fire.
        public void PlaySnowBurst(Vector3 position)
        {
            artwork.Play(RoadFx.DriftSmoke, position + Vector3.up * .3f, 4.6f);
            artwork.Play(RoadFx.DriftSmoke, position + new Vector3(-1.1f, 0f, .3f), 3.2f);
            artwork.Play(RoadFx.DriftSmoke, position + new Vector3(1.1f, 0f, .3f), 3.2f, true);
        }

        private void BuildDynamicVehicleAuras()
        {
            // 3. Night Headlight Point Light for Zone 3+ (Neon Midnight)
            GameObject lightObj = new GameObject("NightHighwayHeadlight");
            lightObj.transform.SetParent(transform, false);
            nightHeadlight = lightObj.AddComponent<Light>();
            nightHeadlight.type = LightType.Point;
            nightHeadlight.color = new Color(1.0f, 0.94f, 0.72f);
            nightHeadlight.range = 24.0f;
            nightHeadlight.intensity = 4.2f;
            nightHeadlight.enabled = false;
        }

        private void SpawnEjectedDriver(Vector3 carPos, float forwardSpeed)
        {
            if (runtimeDriverPrefab == null) return;

            float side = Random.value > 0.5f ? 1f : -1f;
            Vector3 spawnPos = carPos + new Vector3(side * 0.9f, 1.2f, 0f);
            EjectedDriverInstance d;
            if (idleDrivers.Count > 0) d = idleDrivers.Pop();
            else
            {
                if (activeDrivers.Count >= 6) return;
                d = new EjectedDriverInstance { Root = Instantiate(runtimeDriverPrefab, spawnPos, Quaternion.identity, transform).transform };
            }
            d.Root.SetPositionAndRotation(spawnPos, Quaternion.identity);
            d.Velocity = new Vector3(side * Random.Range(5.5f,8.5f), Random.Range(7.5f,10.5f), forwardSpeed*.45f);
            d.Spin = new Vector3(Random.Range(-420f,420f), side*360f, -side*520f);
            d.Timer = 0f;
            d.Root.gameObject.SetActive(true);
            activeDrivers.Add(d);
        }

        private void BuildBlockyDriverTemplate()
        {
            // Only spawn ejected driver when a real handcrafted NPC driver prefab is assigned (no primitive cubes!)
            runtimeDriverPrefab = ejectedDriverPrefab;
        }

        private CameraController EnsureCamera()
        {
            if (cameraController == null) cameraController = FindFirstObjectByType<CameraController>();
            return cameraController;
        }

        private HapticService EnsureHaptics()
        {
            if (hapticService == null) ServiceLocator.TryGet<HapticService>(out hapticService);
            return hapticService;
        }
    }
}
