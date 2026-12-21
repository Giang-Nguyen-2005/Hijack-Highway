using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    /// Evaluates approaching pairs and obstacles against the spawner's live vehicle list.
    /// Only the spawner adds or removes vehicles. The concrete list keeps iteration allocation-free.
    internal sealed class TrafficAvoidance
    {
        private const float MinimumWarningDistance = 26f;
        private const float WarningSeconds = 1.45f;
        private const float OncomingInterval = .055f;
        private const float AvoidanceInterval = .12f;
        private const float IncidentCooldown = 12f;
        private readonly List<BaseVehicle> activeVehicles;
        private readonly HighwayPropSpawner props;
        private readonly PlayerController playerController;
        private readonly Transform playerTransform;
        private readonly RareRideController rewards;
        private readonly System.Func<float,float,BaseVehicle,bool> hasGap;
        private BaseVehicle MarkedRide => rewards.MarkedRide;
        private float nextAvoid;

        // Merge overlapping explosions into a short wave. Store positions, never pooled vehicle references.
        private Vector3 shock;
        private float shockStart, nextShock;
        private int reactionStep;
        private bool landingWave, dodgeUsed;
        internal void Listen()
        {
            BaseVehicle.Smashed += OnSmash;
            BaseVehicle.OnAnyVehicleCrashed += OnCrash;
            ExitCrash.Blast += OnBlast;
            SlowMoJumpingState.GrappleMoment += OnGrapple;
            PlayerController.OnPlayerDiedGlobal += ResetWave;
        }

        internal void StopListening()
        {
            BaseVehicle.Smashed -= OnSmash;
            BaseVehicle.OnAnyVehicleCrashed -= OnCrash;
            ExitCrash.Blast -= OnBlast;
            SlowMoJumpingState.GrappleMoment -= OnGrapple;
            PlayerController.OnPlayerDiedGlobal -= ResetWave;
        }

        private void ResetWave()
        {
            reactionStep = 0;
            nextShock = nextAvoid = nextOpposingScan = lastBrakeFlash = nextIncident = 0f;
            incident = null;
        }

        private void OnSmash(BaseVehicle v, Vector3 _) => QueueWave(v.transform.position, false);
        private void OnCrash(BaseVehicle v)
        {
            if (!v.IsPlayerHijacked) QueueWave(v.transform.position, false);
        }
        private void OnBlast(BaseVehicle v, Vector3 at, bool primary)
        {
            if (primary) QueueWave(at, false);
        }
        private void OnGrapple(Vector3 at, SlowMoJumpingState.GrapplePhase phase)
        {
            if (phase == SlowMoJumpingState.GrapplePhase.ComboLand) QueueWave(at, true);
        }

        private void QueueWave(Vector3 at, bool landing)
        {
            if (!playerController || !props || (!landing && Time.time < nextShock) ||
                ScoreManager.IntroRoute || ScoreManager.LearningControls ||
                GameSessionManager.Instance?.CurrentState != SessionState.Playing ||
                HighwayActionDirector.Instance?.JunctionLive == true) return;
            float dz = at.z - playerTransform.position.z;
            if (dz < -12f || dz > 92f) return;
            shock = at;
            shockStart = Time.time;
            nextShock = shockStart + .95f;
            landingWave = landing;
            reactionStep = 1;
            dodgeUsed = false;
        }

        private bool Protected(BaseVehicle v)
        {
            if (v == MarkedRide || v == playerController.CurrentVehicle || v.Bypassing ||
                (v.TryGetComponent<RodeoCaptureTag>(out var tag) && tag.IsActiveCaptureTarget)) return true;
            return playerController.CurrentState == playerController.JumpingState &&
                v == playerController.JumpingState.CurrentCatchCandidate;
        }

        private void React(float playerZ)
        {
            if (reactionStep == 0) return;
            var road = HighwayActionDirector.Instance;
            float age = Time.time - shockStart;
            if (age > .65f || road?.JunctionLive == true || road?.EscapeOpen == true ||
                GameSessionManager.Instance?.CurrentState != SessionState.Playing)
            {
                reactionStep = 0;
                return;
            }
            if (reactionStep == 2 && age < .19f) return;
            bool outer = reactionStep == 2;
            reactionStep = outer ? 0 : 2;
            int brakes = 0;
            var ride = playerController.CurrentVehicle;
            float pace = ride ? ride.CurrentForwardSpeed : 22f;
            foreach (var v in activeVehicles)
            {
                if (!v || !v.isActiveAndEnabled || !v.CanBeHijacked || v.IsPlayerHijacked ||
                    v.IsRampAirborne || v.Shifting || v.Passing) continue;
                var p = v.transform.position;
                float dz = p.z - shock.z, dx = Mathf.Abs(p.x - shock.x);
                if (dx > (landingWave ? 8f : 5.9f) || Mathf.Abs(dz) > (landingWave ? 32f : 27f) ||
                    (Mathf.Abs(dz) > 13f) != outer || p.z < playerZ - 11f ||
                    Protected(v) || road?.FeatureLane(p.x,p.z) == true) continue;
                float lead = p.z - playerZ;
                // Do not steer across the rider or move a roof during an airborne transfer.
                bool riding = playerController.CurrentState == playerController.RidingState;
                float warning = Mathf.Max(15f, (pace - v.CurrentForwardSpeed) * 1.25f + 6f);
                if (!dodgeUsed && riding && !v.HeavyTraffic && lead > warning &&
                    (dz < -10f || dz > 10f) && ShiftClear(v,p,true,shock.x))
                {
                    dodgeUsed = true;
                    continue;
                }
                // Following drivers brake in two beats. Keep the immediate catch corridor clear.
                if (brakes >= 2 || (!landingWave && dz > 0f && dx < 2f)) continue;
                if (lead > -3f && lead < warning && Mathf.Abs(p.x-playerTransform.position.x) < 3.2f) continue;
                if (!riding && lead > 0f && lead < 25f) continue;
                Brake(v);
                brakes++;
            }
        }

        internal TrafficAvoidance(List<BaseVehicle> vehicles, HighwayPropSpawner scenery,
            PlayerController player, Transform origin, RareRideController rareRides,
            System.Func<float,float,BaseVehicle,bool> laneClear)
        {
            activeVehicles = vehicles;
            props = scenery;
            playerController = player;
            playerTransform = origin;
            rewards = rareRides;
            hasGap = laneClear;
        }

        internal void Tick(float playerZ)
        {
            OpposingTraffic(playerZ);
            if (BaseVehicle.GlobalSpeedScale > .05f) React(playerZ);
            AvoidObstacles(playerZ);
        }

        private bool ShiftClear(BaseVehicle v,Vector3 p,bool evasive=false,float sourceX=0f)
        {
            foreach(float x in GameConstants.LANE_X_POSITIONS)
            {
                float dx=Mathf.Abs(x-p.x);
                if (evasive)
                {
                    if (dx < 3f || dx > 4.2f || Mathf.Abs(x-sourceX) <= Mathf.Abs(p.x-sourceX) ||
                        Mathf.Abs(x-playerTransform.position.x) < 2.8f ||
                        (x-playerTransform.position.x)*(p.x-playerTransform.position.x) < 0f) continue;
                    float endZ = p.z + Mathf.Max(6f, v.CurrentForwardSpeed);
                    if (!props.ClearForTruck(x,endZ) || HighwayActionDirector.Instance?.FeatureLane(x,endZ)==true ||
                        HighwayActionDirector.Instance?.Reserved(endZ)==true) continue;
                }
                if(dx<3 || dx>4.2f || !hasGap(x,p.z,v) || !props.ClearForTruck(x,p.z)) continue;
                if(HighwayActionDirector.Instance?.FeatureLane(x,p.z)==true) continue;
                bool clear=true;
                foreach(var other in activeVehicles)
                {
                    if(!other || other==v || !other.isActiveAndEnabled) continue;
                    var position = other.transform.position;
                    var gap = position - p;
                    if(Mathf.Abs(gap.z)<18 && (other.Shifting ||
                        (Mathf.Abs(position.x-x)<2.6f && other.IsOncomingTraffic)))
                    { clear=false; break; }
                }
                if(clear) { v.ChangeLane(x); return true; }
            }
            return false;
        }

        // Only one major incident may block traffic at a time. The pool can reuse an instance before the
        // player reaches it, so pair the reference with its spawn generation.
        internal static event System.Action<BaseVehicle,BaseVehicle,Vector3,bool> TrafficImpact;
        internal static event System.Action<BaseVehicle> TrafficBraking;
        private BaseVehicle incident;
        private int incidentVersion;
        private float nextIncident, nextOpposingScan, lastBrakeFlash;
        private bool incidentPaid, jumpedWreck, skimmedWreck;

        private bool LiveIncident => incident && incident.SpawnVersion==incidentVersion &&
            incident.isActiveAndEnabled && incident.TrafficWreck;

        private void CheckEscape()
        {
            if (incidentPaid || !LiveIncident || !playerController) return;
            var p = playerTransform.position;
            var delta = p - incident.transform.position;
            if (delta.z < -4f) return;
            bool jumping = playerController.CurrentState==playerController.JumpingState;
            var car = playerController.CurrentVehicle;
            if (Mathf.Abs(delta.z)<2.4f && Mathf.Abs(delta.x)<1.95f &&
                ((jumping && !playerController.JumpingState.IsRush && delta.y>1.5f) ||
                 (car && car.IsRampAirborne && car.RampLift>1.5f))) jumpedWreck=true;
            if (Mathf.Abs(delta.z)<1.1f && car && car.IsPlayerHijacked && !car.IsRampAirborne &&
                !jumping && Mathf.Abs(delta.x)>1.9f && Mathf.Abs(delta.x)<3.3f)
                skimmedWreck=true;
            if (delta.z<3f) return;
            if (playerController.CurrentState!=playerController.RidingState)
            {
                if (!jumping || delta.z>32f) incidentPaid=true;
                return;
            }
            incidentPaid=true;
            if (!car || !car.IsOperational || !car.IsPlayerHijacked) return;
            if (jumpedWreck) ScoreManager.Instance?.ShowExitBonus("CRASH ESCAPE",15);
            else if (skimmedWreck && !car.IsRampAirborne)
                ScoreManager.Instance?.ShowExitBonus("CLOSE CALL",8);
        }

        private bool EscapeLane(float z, float side, out float lane)
        {
            lane=0;
            if (!props) return false;
            // Prefer the adjacent central lane. Reserve space for the approach as well as the wreck.
            for (int i=0;i<2;i++)
            {
                float x=side*(i==0?1.9f:-1.9f);
                if (!props.ClearForTruck(x,z)) continue;
                bool open=true;
                foreach (var car in activeVehicles)
                {
                    if (!car || !car.isActiveAndEnabled || car.IsPlayerHijacked) continue;
                    var c=car.transform.position;
                    if (c.z<z-15f || c.z>z+9f) continue;
                    if (car.Shifting || Mathf.Abs(c.x-x)<2.1f) { open=false; break; }
                }
                if (open) { lane=x; return true; }
            }
            return false;
        }

        private void Brake(BaseVehicle car)
        {
            car.YieldTraffic();
            if (Time.time<lastBrakeFlash) return;
            lastBrakeFlash=Time.time+.35f;
            TrafficBraking?.Invoke(car);
        }

        private void OpposingTraffic(float playerZ)
        {
            if (BaseVehicle.GlobalSpeedScale<=.05f || !props || !playerController ||
                GameSessionManager.Instance?.CurrentState!=SessionState.Playing) return;
            CheckEscape();
            if (Time.time<nextOpposingScan) return;
            nextOpposingScan=Time.time + OncomingInterval;
            var road=HighwayActionDirector.Instance;
            var ride=playerController.CurrentVehicle;
            float warning=Mathf.Max(MinimumWarningDistance,ride ? ride.CurrentForwardSpeed*WarningSeconds : 32f);
            foreach (var incoming in activeVehicles)
            {
                if (!incoming || !incoming.isActiveAndEnabled || !incoming.IsOncomingTraffic ||
                    !incoming.IsOperational || incoming.IsRampAirborne || incoming.Bypassing) continue;
                Vector3 p=incoming.transform.position;
                if (p.z<playerZ-4 || p.z>playerZ+108) continue;
                BaseVehicle target=null;
                float nearest=34f;
                foreach (var other in activeVehicles)
                {
                    if (!other || !other.isActiveAndEnabled || other.IsOncomingTraffic ||
                        other.IsPlayerHijacked || other.IsRampAirborne ||
                        (!other.IsOperational && !other.TrafficWreck)) continue;
                    var d=p-other.transform.position;
                    if (d.z<0 || d.z>=nearest || Mathf.Abs(d.x)>2.35f) continue;
                    nearest=d.z;
                    target=other;
                }
                if (!target) continue;
                Vector3 q=target.transform.position;
                float closing=incoming.CurrentForwardSpeed + target.CurrentForwardSpeed;
                var a=incoming.GetApproximateWorldBounds();
                var b=target.GetApproximateWorldBounds();
                float gap=a.min.z-b.max.z;
                float side=Mathf.Sign(p.x);
                bool protectedRide=target.TrafficWreck || target.Passing || target==MarkedRide ||
                    (target.TryGetComponent<RodeoCaptureTag>(out var tag) && tag.IsActiveCaptureTarget) ||
                    (playerController.CurrentState==playerController.JumpingState &&
                        playerController.JumpingState.CurrentCatchCandidate==target);
                if (!protectedRide && !target.Shifting && !target.Passing && gap>closing*.8f && q.z-playerZ>17 &&
                    ShiftClear(target,q))
                {
                    Brake(target);
                    continue;
                }
                if (target.Shifting && gap>closing*.24f) continue;
                if (gap>Mathf.Max(10f,closing*.62f)) continue;
                bool safe=!protectedRide && !ScoreManager.IntroRoute && !ScoreManager.LearningControls &&
                    !LiveIncident && Time.time>=nextIncident && q.z-playerZ>=warning &&
                    Mathf.Abs(q.x)>4f && road?.JunctionLive!=true && road?.EscapeOpen!=true &&
                    road?.Reserved(q.z)!=true && playerController.CurrentState==playerController.RidingState;
                if (!safe || !EscapeLane(q.z,side,out float escapeX))
                {
                    incoming.PassOnShoulder(side);
                    continue;
                }
                if (!target.Shifting && gap>1f) Brake(target);
                if (gap>Mathf.Max(.4f,closing*.055f)) continue;
                Vector3 contact=new Vector3((p.x+q.x)*.5f,1f,(a.min.z+b.max.z)*.5f);
                if (Mathf.Abs(a.center.x-b.center.x) > (a.extents.x+b.extents.x)*.68f)
                {
                    incoming.PassOnShoulder(side);
                    TrafficImpact?.Invoke(target,incoming,contact,false);
                    continue;
                }
                bool bigFront=incoming.HeavyTraffic || a.size.z>5.7f;
                bool bigRear=target.HeavyTraffic || b.size.z>5.7f;
                bool truckWins=bigFront && !bigRear;
                incident=truckWins ? incoming : target;
                var loose=truckWins ? target : incoming;
                // A large truck stays grounded. Only roll the lighter vehicle.
                bool toss=bigFront!=bigRear || (!bigFront && closing>=11.5f);
                incident.StopInLane(side);
                loose.SpinToShoulder(side,toss);
                incidentVersion=incident.SpawnVersion;
                nextIncident=Time.time + IncidentCooldown;
                incidentPaid=jumpedWreck=skimmedWreck=false;
                QueueWave(contact,false);
                TrafficImpact?.Invoke(incident,loose,contact,true);
                if (Random.value<.5f) props.SpillTrafficCoins(escapeX,incident.transform.position.z);
            }
        }

        // One position read per eligible car per scan. Lane changes set a target
        // without moving the car until its next Update. Keep driver order intact.
        private const float CellLength = 20f;
        private const float DriverRange = 95f;
        private const float WreckRange = 19f;
        private readonly int[] heads = new int[6]; // covers 95 m + 19 m lookahead
        private readonly List<TrafficSample> samples = new List<TrafficSample>(32);

        private struct TrafficSample
        {
            public BaseVehicle Car;
            public Vector3 Position;
            public int Cell, Next;
            public bool Wreck;
            public float Speed;
        }

        private void IndexTraffic(float playerZ)
        {
            samples.Clear();
            for (int i = 0; i < heads.Length; i++) heads[i] = -1;
            foreach (var car in activeVehicles)
            {
                if (!car || !car.isActiveAndEnabled || car.IsRampAirborne || car.IsPlayerHijacked ||
                    (car.IsOncomingTraffic && !car.TrafficWreck)) continue;
                var position = car.transform.position;
                float ahead = position.z - playerZ;
                if (ahead < 0 || ahead >= heads.Length * CellLength) continue;
                int cell = (int)(ahead / CellLength);
                samples.Add(new TrafficSample { Car = car, Position = position, Cell = cell,
                    Next = heads[cell], Wreck = car.TrafficWreck, Speed = car.CurrentForwardSpeed });
                heads[cell] = samples.Count - 1;
            }
        }

        private void AvoidObstacles(float playerZ)
        {
            if(!props || Time.time<nextAvoid || BaseVehicle.GlobalSpeedScale<=.05f) return;
            nextAvoid=Time.time + AvoidanceInterval;
            IndexTraffic(playerZ);
            foreach (var driver in samples)
            {
                var v = driver.Car;
                var p = driver.Position;
                if (p.z < playerZ + 9 || p.z > playerZ + DriverRange ||
                    !v.CanBeHijacked || v.Shifting || v.Passing || (playerController && Protected(v))) continue;
                bool blocked = props.TrafficObstacle(p, v.HeavyTraffic, out float gap);
                bool closingFast = false;
                // Both following and wreck thresholds are shorter than a cell.
                for (int cell = driver.Cell; cell <= driver.Cell + 1 && cell < heads.Length; cell++)
                {
                    for (int i = heads[cell]; i >= 0; i = samples[i].Next)
                    {
                        var other = samples[i];
                        float dz = other.Position.z - p.z;
                        if (dz <= 0 || dz >= WreckRange) continue;
                        float dx = Mathf.Abs(other.Position.x - p.x);
                        if (other.Wreck && dx < 2.5f)
                        {
                            gap = Mathf.Min(gap, dz);
                            blocked = true;
                            if (dz < 10) Brake(v);
                        }
                        else if (dx < 2f && other.Car.IsOperational && !other.Car.Shifting &&
                                 driver.Speed - other.Speed > 2.5f &&
                                 dz < Mathf.Min(16f, 6f + (driver.Speed - other.Speed) * .95f))
                        {
                            // A braking leader propagates a slowdown, without another physics query.
                            closingFast = true;
                        }
                        else if (dz < gap && dx < 2 && dz < 9)
                        {
                            blocked = true;
                            gap = dz;
                        }
                    }
                }
                if (closingFast) Brake(v);
                if(!blocked) continue;
                if((gap>=9 || v.CurrentForwardSpeed<3) && ShiftClear(v,p)) continue;
                if(gap<8 && !v.HeavyTraffic) v.YieldTraffic();
            }
        }


        internal bool Scatter(float z)
        {
            if(!props) return false;
            foreach(var v in activeVehicles)
            {
                if(!v || !v.isActiveAndEnabled || !v.CanBeHijacked || v.IsPlayerHijacked || v.IsRampAirborne ||
                    v.Shifting || (playerController && Protected(v)) || v.Passing) continue;
                var p=v.transform.position;
                if(p.z-z<38 || p.z-z>60 || Mathf.Abs(p.x)<3) continue;
                v.RoadAccident();
                QueueWave(p, false);
                return true;
            }
            return false;
        }
    }
}
