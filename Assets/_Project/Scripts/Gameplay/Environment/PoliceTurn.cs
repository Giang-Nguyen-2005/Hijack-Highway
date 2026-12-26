using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Mechanics;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    public partial class HighwayActionDirector
    {
        internal static event System.Action<int> TurnPrompted;
        internal static event System.Action ExitRefueled;
        internal static event System.Action<int> TurnResolved;
        private PoliceJunction junction;
        private float steer, lastInput, turnClock, centre, startX, approachSpeed, patrolZ;
        private int turnSide, grade;
        private bool drifting, choosing, missed;
        private const float BrakeDistance=22f, PerfectWindow=.46f, Bend=.83f, Runout=.8f;
        internal const float InputDuration=1.12f;
        private float commitDistance,commitX;
        private BaseVehicle approachCar;
        private CameraController chase;
        private Vector3 entryOffset;
        private Quaternion entryRotation;
        private float startHeight;

        public bool TurnInputActive => drifting || (choosing && !missed);
        public bool ShowingTurn => drifting;
        public string TurnHint { get; private set; }
        public Color TurnColor { get; private set; }
        internal float TrackZ => drifting ? centre-10 + 20*Mathf.Clamp01(turnClock/Bend)
            + 14*Mathf.Clamp01((turnClock-Bend)/Runout) + 12*Mathf.Pow(Mathf.Clamp01((turnClock-Bend)/Runout),2)
            : playerController.transform.position.z;
        internal bool JunctionLive => turnSide!=0;
        internal float Centre => centre;
        internal int ExitSide => missed ? 0 : turnSide;
        internal bool OnExitApproach(BaseVehicle car) => car == approachCar && JunctionLive && !missed;
        internal bool HasControl(BaseVehicle car) => car==approachCar && TurnInputActive;
        public bool Prompt => choosing && grade==0;
        internal bool Reserved(float z) => JunctionLive && z>=centre-33 && z<=centre+46;

        // Cars ahead of the driver take the exit as well, in plain sight (PoliceJunction bends their road). They speed up
        // together, so the last one is out of the junction when the driver comes through, and slow down on the new road.
        private readonly List<(BaseVehicle car,int version)> leaving=new List<(BaseVehicle,int)>();
        private const float ClearRoad=22f;
        private float leavePace;
        private bool exitSet;
        /// Oncoming cars too close behind the corner to stop there leave while the exit is still in the fog.
        internal bool ExitJustSet(float z) => exitSet && z>centre-12 && z<centre+58;

        internal void GuideTraffic(IReadOnlyList<BaseVehicle> cars)
        {
            if(!JunctionLive || missed || playerController==null) return;
            float driver=playerController.transform.position.z, last=float.MaxValue;
            float remaining=Mathf.Max(0,centre-10-driver);
            float fork=drifting ? 0 : Mathf.Max(0,remaining-BrakeDistance)/Mathf.Max(8,approachSpeed);
            for(int i=0;i<cars.Count;i++)
            {
                var v=cars[i];
                if(!v || !v.isActiveAndEnabled || v.IsPlayerHijacked || !v.IsOperational) continue;
                float z=v.transform.position.z;
                if(v.IsOncomingTraffic) { v.Hold(z>centre && z<centre+70); continue; }
                if(!v.Passing && !v.Shifting && !drifting && z>driver+(choosing ? 3 : 6) &&
                    z+v.CurrentForwardSpeed*fork>centre-10-BrakeDistance-9)
                {
                    leaving.Add((v,v.SpawnVersion));
                    if(leaving.Count==1) leavePace=v.CurrentForwardSpeed;
                    v.RacePace(1);
                }
            }
            foreach(var (car,version) in leaving)
                if(car && car.SpawnVersion==version && !car.IsPlayerHijacked) last=Mathf.Min(last,car.transform.position.z);
            // Reckon with the quickest way round: the swipe comes at once.
            float left=(drifting ? Mathf.Max(.1f,Bend+Runout-turnClock) : fork+Mathf.Min(remaining,BrakeDistance)/30f+Bend+Runout);
            float pace=Mathf.Clamp((centre+36+ClearRoad-last)/left,9f*BaseVehicle.GlobalSpeedScale,38f);
            leavePace=Mathf.MoveTowards(leavePace,pace,24f*Time.deltaTime);
            foreach(var (car,version) in leaving)
                if(car && car.SpawnVersion==version && !car.IsPlayerHijacked)
                    car.RacePace(Mathf.Max(1f,leavePace/Mathf.Max(.1f,BaseVehicle.GlobalSpeedScale)));
        }

        private void ReleaseTraffic()
        {
            foreach(var (car,version) in leaving)
                if(car && car.SpawnVersion==version) car.RacePace(0);
            leaving.Clear();
            var cars=playerController && playerController.Traffic ? playerController.Traffic.Vehicles : null;
            if(cars!=null) for(int i=0;i<cars.Count;i++) if(cars[i]) cars[i].Hold(false);
        }

        // Forget the partial swipe, never undo a turn that was already committed.
        internal void CancelTurnInput()
        {
            steer = 0f;
            lastInput = -1f;
        }

        public bool TryTurn(float dx)
        {
            if (!TurnInputActive) return false;
            if (drifting || grade!=0 || Time.timeScale<=0) return true;
            if (Time.unscaledTime-lastInput>.16f || dx*steer<0) steer=0;
            lastInput=Time.unscaledTime;
            steer+=dx;
            if (Mathf.Abs(steer)<.065f) return true;
            bool correct=steer*turnSide>0;
            steer=0;
            if (!correct) { TurnColor=new Color(1,.32f,.26f); return true; }
            if(!approachCar) return true;
            commitX=approachCar.transform.position.x;
            commitDistance=Mathf.Max(.01f,centre-10-approachCar.transform.position.z);
            grade=commitDistance<=BrakeDistance*PerfectWindow/InputDuration ? 3 : 2;
            TurnResolved?.Invoke(grade);
            return true;
        }

        // The road stays fixed. Limit the approach speed, never move the checkpoint
        // toward the driver when a powerup expires or the player changes cars.
        internal float Step(BaseVehicle car,float dz)
        {
            if (car!=approachCar || missed || !JunctionLive) return dz;
            if (drifting) return 0;
            float remaining=Mathf.Max(0,centre-10-car.transform.position.z);
            float speed=choosing ? BrakeDistance/InputDuration : approachSpeed;
            if(choosing && grade!=0)
            {
                // Commit immediately. The front axle lines up with the exit as speed returns.
                speed=grade==3 ? 34f : 30f;
                var p=car.transform.position;
                float f=1-Mathf.Clamp01(remaining/commitDistance);
                float aim=Mathf.MoveTowards(commitX,turnSide*2.2f,Mathf.Min(2.4f,commitDistance*.15f));
                p.x=Mathf.SmoothStep(commitX,aim,f);
                car.transform.position=p;
            }
            float step=choosing ? speed*Time.deltaTime : Mathf.Min(dz,speed*Time.deltaTime);
            // Keep the same intersection through a ramp launch. Touch down before the bend.
            if(car.IsRampAirborne)
                step=Mathf.Min(step,remaining*Time.deltaTime/Mathf.Max(.01f,car.RampTimeLeft));
            return Mathf.Min(remaining,step);
        }

        private void MissExit()
        {
            if (missed) return;
            missed = true;
            choosing = false;
            TurnHint = null;
            TurnResolved?.Invoke(0);
            // Missing the exit ends the run independently of vehicle damage protection.
            playerController.FailPoliceExit();
        }

        private bool TickBlock()
        {
            exitSet=false;
            var session=GameSessionManager.Instance;
            var score=ScoreManager.Instance;
            if(session==null || score==null || playerController==null || session.CurrentState!=SessionState.Playing)
            {
                if(session==null || session.CurrentState!=SessionState.Paused)
                {
                    ClearBlock();
                    if(pursuing || wanted>0 || cooldown>0) ResetChase();
                }
                return false;
            }
            if(Time.timeScale<=0) return true;
            if(drifting)
            {
                if(approachCar==null || !approachCar.IsOperational || chase==null) { ClearBlock(); return true; }
                DriveBend(score);
                return true;
            }
            var current=playerController.CurrentVehicle;
            bool riding=current!=null && current.IsOperational && current.IsPlayerHijacked &&
                playerController.CurrentState==playerController.RidingState;
            bool ready=riding && !current.IsRampAirborne;
            ChaseStep(current,ready);
            if(!pursuing) return false;
            if (missed) return true;
            if(playerController.Traffic?.SkillBusy == true && !JunctionLive) return true;
            if(!EscapeOpen || CameraController.Instance==null || !HighwayScenery.Available) return true;
            // Ramp flight remains a ride. A manual jump keeps the route until the actual fork.
            if(!riding)
            {
                if(JunctionLive && playerController.transform.position.z>=centre-10)
                    MissExit();
                return true;
            }
            if(!JunctionLive && !ready) return true;
            float z=current.transform.position.z;
            if(!JunctionLive)
            {
                // Avoid announcing a long exit as a nearly empty vehicle is about to expire.
                if(current.TryGetComponent<VehicleRageController>(out var fuel) &&
                    fuel.FuelNormalized*fuel.EffectiveMaxFuel<2.5f)
                {
                    ObjectiveText="HIJACK A CAR TO REACH THE EXIT";
                    return true;
                }
                if(Time.timeScale<.9f) return true;
                if(junction==null) junction=new PoliceJunction();
                turnSide=Random.value<.5f ? -1 : 1;
                float v=Mathf.Clamp(current.CurrentForwardSpeed,15,36);
                float origin=score.DistanceOriginZ;
                centre=origin+10+20*Mathf.Ceil((z+BrakeDistance+v*3.6f-origin)/20);
                approachSpeed=(centre-10-BrakeDistance-z)/3.6f;
                junction.Show(centre,turnSide,HighwayZoneDirector.ThemeAt(Mathf.FloorToInt((centre-origin)/HighwayZoneDirector.METERS_PER_ZONE)));
                ObjectiveText="EXIT AHEAD";
                exitSet=true;
            }
            approachCar=current;
            float remaining=centre-10-z;
            if(!choosing && remaining<=BrakeDistance)
            {
                choosing=true;
                TurnPrompted?.Invoke(turnSide);
                current.GrantTemporaryInvulnerability(InputDuration);
            }
            approachClock=remaining>BrakeDistance ? InputDuration+(remaining-BrakeDistance)/
                Mathf.Max(1,Mathf.Min(approachSpeed,current.CurrentForwardSpeed)) :
                Mathf.Max(0,remaining*InputDuration/BrakeDistance);
            bool right=turnSide>0;
            if(grade!=0)
            {
                TurnHint=grade==3 ? "PERFECT!" : "CLEAN EXIT!";
                TurnColor=Color.cyan;
            }
            else if(!choosing)
            {
                TurnHint=right ? "EXIT RIGHT  ››" : "‹‹  EXIT LEFT";
                TurnColor=new Color(1,.85f,.27f);
            }
            else
            {
                // The key only helps players who have one.
                TurnHint=Application.isMobilePlatform ? right ? "SWIPE RIGHT  ››" : "‹‹  SWIPE LEFT"
                    : right ? "SWIPE RIGHT OR PRESS D  ››" : "‹‹  SWIPE LEFT OR PRESS A";
                if(Time.unscaledTime-lastInput>.15f || TurnColor.g>.5f)
                    TurnColor=approachClock<=PerfectWindow ? Color.cyan : new Color(.45f,1,.62f);
            }
            junction.Guide(current.transform.position,choosing,grade!=0);
            if(remaining>.002f || current.IsRampAirborne) return true;
            choosing=false;
            TurnHint=null;
            if(grade==0)
            {
                MissExit();
                return true;
            }
            drifting=true;
            startX=current.transform.position.x;
            startHeight=current.transform.position.y;
            chase=CameraController.Instance;
            entryOffset=chase.transform.position-current.transform.position;
            entryRotation=chase.transform.rotation;
            patrolZ=z;
            junction.Begin();
            return true;
        }

        private void DriveBend(ScoreManager score)
        {
            turnClock+=Time.deltaTime;
            float t=Mathf.Clamp01(turnClock/Bend);
            float exit=Mathf.Clamp01((turnClock-Bend)/Runout);
            float angle=t*Mathf.PI*.5f;
            float slide=Mathf.Sin(angle*2);
            float x=10-(10-startX*turnSide)*Mathf.Cos(angle)+exit*(14+12*exit);
            Vector3 pos=new Vector3(turnSide*x,startHeight,centre-10+10*Mathf.Sin(angle));
            var car=approachCar.transform;
            car.SetPositionAndRotation(pos,Quaternion.Euler(0,turnSide*(90*t+(grade==3 ? 29 : 21)*slide),-3*turnSide*slide));
            SyncRider();
            junction.Drift(car,turnClock);
            patrol.Overshoot(turnClock*(1.05f/Bend),patrolZ,centre);
            float yaw=Mathf.SmoothStep(0,90,Mathf.Clamp01((turnClock-.09f)/(Bend+.16f)));
            Quaternion rotation=Quaternion.Euler(0,turnSide*yaw,0);
            chase.transform.SetPositionAndRotation(pos+rotation*entryOffset,
                rotation*entryRotation*Quaternion.Euler(0,0,-turnSide*5*slide));
            if(exit<1) return;

            // Rebase the outgoing road and the camera together, once the junction
            // is behind the camera. All endless-runner spawners keep their +Z axis.
            int result=grade;
            Rebase();
            approachCar.GrantTemporaryInvulnerability(1.1f);
            if (approachCar.TryGetComponent<VehicleRageController>(out var tank))
            {
                tank.RefillFuel();
                ExitRefueled?.Invoke();
            }
            ClearBlock();
            Escaped(score,result);
        }

        private void SyncRider()
        {
            playerController.transform.SetPositionAndRotation(approachCar.RiderPosition,approachCar.RoofPivot.rotation);
        }

        private void Rebase()
        {
            var pivot=Vector3.forward*centre;
            var inverse=Quaternion.Euler(0,-90*turnSide,0);
            if(chase!=null)
            {
                var view=chase.transform;
                view.SetPositionAndRotation(pivot+inverse*(view.position-pivot),inverse*view.rotation);
                chase.ResetTurnVelocity();
            }
            approachCar.transform.SetPositionAndRotation(pivot+Vector3.forward*36+Vector3.up*startHeight,Quaternion.identity);
            SyncRider();
            drifting=false;
        }

        private void ClearBlock()
        {
            choosing=false;
            if(drifting && approachCar!=null && playerController!=null) Rebase();
            if(JunctionLive) { junction?.Hide(); ReleaseTraffic(); }
            drifting=missed=false;
            approachCar=null;
            turnSide=grade=0;
            lastInput=-1;
            steer=turnClock=0;
            TurnHint=null;
        }

        private void OnDestroy()
        {
            if (warningLineMaterial != null) Destroy(warningLineMaterial);
            if (rushVisual != null) Destroy(rushVisual);
            DisposeFeatures();
            patrol?.Dispose();
            junction?.Dispose();
            if(Instance==this) Instance=null;
        }
    }
}
