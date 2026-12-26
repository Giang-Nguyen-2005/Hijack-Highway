using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Audio;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    public partial class HighwayActionDirector
    {
        private enum Feature { None, MoneyTruck, Carrier, Convoy, Rain, WrongWay, RampRelay, StreetRace, Chaos, AirPatrol, Heist }
        internal static event System.Action AirDodged,AirHit,AirEscaped;
        internal static event System.Action AirStarted;
        internal float RotorPan => airUnit?.Pan ?? 0;
        private PatrolAir airUnit;
        internal float Searchlight => airUnit?.Illumination ?? 0;
        internal float LockSeconds => airUnit?.LockSeconds ?? 0f;
        internal int AirStrikesLeft => Gunning ? ShotsMax-shots : airUnit!=null ? Mathf.Max(0,PatrolAir.Strikes-airUnit.Struck) : 0;

        /// Every strike shakes the road, and whoever still drives under it is thrown off.
        private void AirStrike()
        {
            Vector3 at=airUnit.Spot;
            HijackHighway.Gameplay.Mechanics.CameraController.Instance?.TriggerShake(.28f,.42f);
            var cars=featureTraffic ? featureTraffic.Vehicles : null;
            if(cars==null) return;
            for(int i=0;i<cars.Count;i++)
            {
                var v=cars[i];
                if(!v || !v.isActiveAndEnabled || !v.IsOperational || v.IsPlayerHijacked) continue;
                Vector3 gap=v.transform.position-at;
                if(Mathf.Abs(gap.x)<2.6f && gap.z>-7f && gap.z<9f) v.SpinToShoulder(v.transform.position.x<0 ? -1 : 1,true);
            }
        }
        private int nextAir=(int)DifficultyCurve.HelicopterFrom;
        private float airDuration,airDiversion;
        private bool airPaid;
        internal bool AirEvent => feature==Feature.AirPatrol || Gunning;
        internal float AirSeconds => AirEvent ? Mathf.Max(0,airDuration-featureAge) : 0;
        internal float AirFraction => AirEvent ? AirSeconds/airDuration : 0;

        private void StartAir()
        {
            feature=Feature.AirPatrol;
            airDuration=14f;       // at most: it leaves after its last strike
            airPaid=false;
            featureAge=airDiversion=0;
            airUnit.Hide();
            AirStarted?.Invoke();
            if(ServiceLocator.TryGet<IAudioService>(out var audio) && audio.IsSFXEnabled)
                audio.PlaySFX(signal,.55f);
            OnActionBannerGlobal?.Invoke("HELICOPTER! / GET OUT OF THE RED LIGHT",Color.yellow);
        }

        private void TickAir(ScoreManager score,BaseVehicle car,bool riding,float dt)
        {
            airDiversion=Mathf.Max(0,airDiversion-dt);
            if(airUnit.Struck>=PatrolAir.Strikes && !airUnit.Firing) airDuration=Mathf.Min(airDuration,featureAge);
            bool active=AirSeconds>0;
            bool safe=CasualUpgradeHelper.HoldFuel || (car && car.IsRampAirborne) ||
                (riding && car.IsInvulnerable);
            var result=airUnit.Step(playerController.transform.position,active,
                airDiversion>0,riding,safe,dt);
            if(result!=PatrolAir.Signal.None) AirStrike();
            if(result==PatrolAir.Signal.Miss) AirDodged?.Invoke();
            else if(result==PatrolAir.Signal.Fire && riding &&
                car.TryGetComponent<VehicleRageController>(out var tank) && tank.ApplyEmp())
            {
                AirHit?.Invoke();
                car.ApplyTurnPenalty();
                OnActionBannerGlobal?.Invoke("HIT! / YOU LOST FUEL",new Color(1,.38f,.1f));
            }
            if(active) return;
            if(!airPaid)
            {
                airPaid=true;
                AirEscaped?.Invoke();
                int reward=score.AddCoinsWithMultiplier(50);
                OnActionBannerGlobal?.Invoke($"HELICOPTER GONE  +{reward}",Color.cyan);
            }
            if(featureAge>=airDuration+1.05f) StopFeature();
        }

        private int racers;
        private int wave;
        private bool firstRampHit;
        internal bool CashSpilling => feature==Feature.MoneyTruck && triggered && featureAge<.75f;
        internal int EscapeCount { get; private set; }
        private Feature feature, lastFeature;
        private int nextFeature;
        private float featureAge, featureX, featureZ, previousGap, retryAt;
        private bool triggered;
        private TrafficSpawner featureTraffic;
        private HighwayPropSpawner featureProps;
        private FeatureVehicles display;
        private GameObject sports;
        private AudioClip signal;
        private readonly BaseVehicle[] convoy=new BaseVehicle[3];
        private readonly int[] versions=new int[3];

        private void PrepareFeatures()
        {
            airUnit=new PatrolAir(transform);
            BuildFinale();
            featureTraffic=FindFirstObjectByType<TrafficSpawner>();
            featureProps=FindFirstObjectByType<HighwayPropSpawner>();
            sports=Resources.Load<GameObject>("Vehicles/SportsBolid_Vehicle");
            nextFeature=Random.Range(210,301);
            const int rate=22050;
            float[] samples=new float[rate/2];
            for(int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate;
                float pulse=t<.18f ? t : t-.18f;
                float phase=2*Mathf.PI*(t<.18f ? 392 : 587)*pulse;
                samples[i]=Mathf.Sin(Mathf.Min(pulse/.014f,1)*1.57f)*Mathf.Exp(-pulse*13)*
                    (.56f*Mathf.Sin(phase)+.16f*Mathf.Sin(phase*2));
            }
            signal=AudioClip.Create("Road event",samples.Length,1,rate,false);
            signal.SetData(samples,0);
        }

        internal bool FeatureLane(float x,float z)
        {
            if(RowLane(x,z)) return true;
            if(feature!=Feature.Carrier && feature!=Feature.MoneyTruck && feature!=Feature.RampRelay) return false;
            return Mathf.Abs(featureX-x)<2.8f && z>featureZ-14 && z<featureZ+18;
        }

        private bool TickFeature()
        {
            var session=GameSessionManager.Instance;
            var score=ScoreManager.Instance;
            if(session==null || session.CurrentState!=SessionState.Playing || score==null || playerController==null)
            {
                if(session==null || session.CurrentState!=SessionState.Paused) StopFeature();
                return false;
            }
            if(Time.deltaTime<=0) return feature!=Feature.None;
            TickLeavers();
            var car=playerController.CurrentVehicle;
            bool riding=car!=null && car.IsPlayerHijacked && car.IsOperational &&
                playerController.CurrentState==playerController.RidingState;
            float z=playerController.transform.position.z;
            if(playerController.CurrentState==playerController.FallingState ||
                playerController.CurrentState==playerController.DeadState) { StopFeature(); return false; }
            if(feature==Feature.None) TryFinale(score,car,riding,z);
            if(feature==Feature.Heist) { TickFinale(score,car,riding,z); return true; }
            if(feature==Feature.None && FinaleNear) return false;
            // The helicopter owns the event slot. Ground pursuit and junctions wait
            // until the fly-out is complete. Never interrupt an existing encounter.
            if(feature==Feature.None && score.CurrentDistanceScore>=nextAir &&
                airUnit!=null && airUnit.Available && !gunLeaves && !pursuing && !JunctionLive && !drifting &&
                !isEventRunning && activeCurveTimer<=0 && cooldown<=0 && wanted<100 &&
                riding && !car.IsRampAirborne && playerController.Traffic?.SkillBusy!=true)
                StartAir();
            if(AirEvent)
            {
                featureAge+=Time.deltaTime;
                TickAir(score,car,riding,Time.deltaTime);
                return true;
            }
            if(feature==Feature.None)
            {
                if(playerController.Traffic?.SkillBusy == true || score.CurrentDistanceScore<nextFeature || Time.time<retryAt || !riding || car.IsRampAirborne ||
                    pursuing || drifting || (wanted>=100 && score.CurrentDistanceScore>=500) || isEventRunning || activeCurveTimer>0 ||
                    featureTraffic==null || featureProps==null || !HighwayScenery.Available) return false;
                if(!TryStartFeature(car,z)) { retryAt=Time.time+.45f; return false; }
                lastFeature=feature;
                nextFeature=score.CurrentDistanceScore+Random.Range(250,451);
                featureAge=0;
                wave=0;
                firstRampHit=false;
                triggered=false;
                previousGap=featureZ-z;
                if(ServiceLocator.TryGet<IAudioService>(out var audio) && audio.IsSFXEnabled)
                    audio.PlaySFX(signal,.55f);
                string lane=featureX<0 ? "ON THE LEFT" : "ON THE RIGHT";
                string text=feature==Feature.StreetRace ? "STREET RACE / CATCH A RACER" :
                    feature==Feature.Chaos ? "CRASH AHEAD / FIND THE GAP" : feature==Feature.Rain ? "MONEY RAIN" :
                    feature==Feature.WrongWay ? "ONCOMING TRAFFIC / STAY IN THE MIDDLE" :
                    feature==Feature.RampRelay ? "DOUBLE RAMP / "+lane :
                    feature==Feature.Convoy ? "SUPERCARS AHEAD / JUMP TO STEAL ONE" :
                    feature==Feature.Carrier ? "RAMP AHEAD / "+lane : "CASH TRUCK / "+lane;
                OnActionBannerGlobal?.Invoke(text,feature==Feature.WrongWay ? new Color(1,.42f,.27f) :
                    feature==Feature.Carrier || feature==Feature.RampRelay ? Color.cyan : new Color(1,.84f,.25f));
            }
            float dt=Time.deltaTime;
            featureAge+=dt;
            if(feature==Feature.Chaos)
            {
                if(featureAge>3) StopFeature();
                return true;
            }
            if(feature==Feature.StreetRace)
            {
                bool active=false;
                for(int i=0;i<racers;i++)
                {
                    var racer=convoy[i];
                    if(!racer || racer.SpawnVersion!=versions[i] || !racer.isActiveAndEnabled ||
                        racer.IsPlayerHijacked || !racer.IsOperational || !racer.Passing) continue;
                    if(racer.transform.position.z>z+14+i*7) racer.RacePace(0);
                    else
                    {
                        active=true;
                        racer.RacePace(Mathf.Clamp((riding ? car.CurrentForwardSpeed : 20)+12,30,50));
                    }
                }
                if(!active || featureAge>6) StopFeature();
                return true;
            }
            if(feature==Feature.Rain)
            {
                if(wave<3 && z>=featureZ)
                {
                    float lead=Mathf.Clamp((riding ? car.CurrentForwardSpeed : 24f)*.85f,22f,55f);
                    featureProps.RainWave(z+lead,wave%2==0 ? 1 : -1);
                    featureZ=z+20f;
                    wave++;
                    if(wave==3) featureZ+=lead;
                }
                if((wave==3 && z>featureZ) || featureAge>10f) StopFeature();
                return true;
            }
            if(feature==Feature.Convoy || feature==Feature.WrongWay)
            {
                bool ahead=false;
                for(int i=0;i<convoy.Length;i++)
                {
                    var v=convoy[i];
                    if(v!=null && v.isActiveAndEnabled && v.SpawnVersion==versions[i] && v.IsOperational &&
                       !v.IsPlayerHijacked && v.transform.position.z>z-8) ahead=true;
                }
                if(!ahead || featureAge>(feature==Feature.Convoy ? 23f : 9f)) StopFeature();
                return true;
            }
            int side=featureX>0 ? 1 : -1;
            if(feature==Feature.MoneyTruck)
            {
                if(!triggered) featureZ+=dt*6;
                if(!triggered && featureZ-z<36)
                {
                    triggered=true;
                    featureAge=0;
                    featureProps.SpillCash(new Vector3(featureX,2,featureZ-2.8f),side);
                    OnActionBannerGlobal?.Invoke("CASH SPILL",new Color(1,.83f,.2f));
                }
                float roll=triggered ? Mathf.Clamp01(featureAge/.66f) : 0;
                display.Roll(featureX,featureZ,side,roll);
                if(roll>=1 && previousGap>0)
                {
                    previousGap=-1;
                    if(ServiceLocator.TryGet<HijackHighway.Systems.Effects.EffectManager>(out var fx))
                        fx.PlayCrashEffect(new Vector3(7*side,1,featureZ));
                }
            }
            else
            {
                featureZ+=dt*4;
                display.MoveRamp(featureX,featureZ);
                featureTraffic.LaunchTraffic(new Vector3(featureX,0,featureZ));
                float gap=featureZ-z;
                if(!triggered && riding && !car.IsRampAirborne && previousGap>=-2 && gap<=1.4f &&
                    Mathf.Abs(car.transform.position.x-featureX)<1.62f)
                {
                    triggered=true;
                    float duration=Mathf.Clamp(36f/Mathf.Max(15,car.CurrentForwardSpeed*1.38f),.66f,1.42f);
                    car.LaunchOffRamp(5.8f,duration);
                    featureProps.SkyTrail(car.transform.position,car.CurrentForwardSpeed*duration);
                    if(feature==Feature.RampRelay && wave==1 && firstRampHit)
                    {
                        int bonus=score.AddCoinsWithMultiplier(30);
                        OnActionBannerGlobal?.Invoke($"DOUBLE AIR  +{bonus}",Color.cyan);
                    }
                }
                previousGap=gap;
                if(feature==Feature.RampRelay && wave==0 && gap < -24f)
                {
                    float next=Mathf.Max(featureTraffic.EntryZ,z+Mathf.Clamp((riding ? car.CurrentForwardSpeed : 28f)*2f,55,98));
                    int index=System.Array.IndexOf(GameConstants.LANE_X_POSITIONS,featureX);
                    for(int k=1;k<=4;k++)
                    {
                        float x=GameConstants.LANE_X_POSITIONS[(index+k)%4];
                        if(Mathf.Abs(x-featureX)>4f || !featureTraffic.ClearForTruck(x,next) ||
                           !featureProps.ClearForTruck(x,next)) continue;
                        firstRampHit=triggered;
                        triggered=false;
                        wave=1;
                        featureAge=0;
                        featureX=x;
                        featureZ=next;
                        previousGap=next-z;
                        display.MoveRamp(x,next);
                        OnActionBannerGlobal?.Invoke(x<0 ? "SECOND RAMP / ON THE LEFT" : "SECOND RAMP / ON THE RIGHT",Color.cyan);
                        break;
                    }
                    if(wave==0) StopFeature();
                }
            }
            if(z>featureZ+35 || featureAge>22) StopFeature();
            return true;
        }

        private bool TryStartFeature(BaseVehicle car,float z)
        {
            int options=ScoreManager.Instance.CurrentDistanceScore>=1000 ? 8 : ScoreManager.Instance.CurrentDistanceScore>=650 ? 6 : 4;
            int first=Random.Range(0,options);
            for(int k=0;k<options;k++)
            {
                var selected=(Feature)(1+(first+k)%options);
                if(selected==lastFeature) continue;
                if(selected==Feature.WrongWay && ScoreManager.Instance.CurrentDistanceScore<DifficultyCurve.OncomingFrom) continue;
                // The small cash truck would give the big one away.
                if(selected==Feature.MoneyTruck && finaleMap<0) continue;
                float lead=Mathf.Clamp(car.CurrentForwardSpeed*2.35f,52,102);
                if(selected==Feature.StreetRace)
                {
                    racers=featureTraffic.RacePair(sports,convoy,z);
                    if(racers==0) continue;
                    for(int i=0;i<racers;i++) versions[i]=convoy[i].SpawnVersion;
                }
                else if(selected==Feature.Chaos)
                {
                    if(!featureTraffic.Scatter(z)) continue;
                }
                else if(selected==Feature.Rain)
                {
                    featureZ=z;
                }
                else if(selected==Feature.WrongWay)
                {
                    float edge=Random.value<.5f ? 5.7f : -5.7f;
                    float at=Mathf.Max(featureTraffic.EntryZ,z+Mathf.Max(78f,lead+20f));
                    if(!featureTraffic.TryWrongWay(at,edge,convoy) && !featureTraffic.TryWrongWay(at,-edge,convoy)) continue;
                    for(int i=0;i<3;i++) versions[i]=convoy[i]!=null ? convoy[i].SpawnVersion : -1;
                }
                else if(selected==Feature.Convoy)
                {
                    if(sports==null || !featureTraffic.TryConvoy(sports,Mathf.Max(featureTraffic.EntryZ,z+lead),convoy)) continue;
                    for(int i=0;i<3;i++) versions[i]=convoy[i].SpawnVersion;
                }
                else
                {
                    if(display==null) display=new FeatureVehicles();
                    bool carrier=selected==Feature.Carrier || selected==Feature.RampRelay;
                    int side=Random.value<.5f ? -1 : 1;
                    bool found=false;
                    for(int i=0;i<4;i++)
                    {
                        float x=side*(i%2==0 ? 1 : -1)*(carrier && i<2 ? 1.9f : 5.7f);
                        float at=Mathf.Max(featureTraffic.EntryZ,z+lead)+(i>=2 ? 10 : 0);
                        if(!featureTraffic.ClearForTruck(x,at) || !featureProps.ClearForTruck(x,at)) continue;
                        featureX=x;
                        featureZ=at;
                        found=true;
                        break;
                    }
                    if(!found) continue;
                    display.Show(carrier);
                }
                feature=selected;
                return true;
            }
            return false;
        }

        private void StopFeature()
        {
            if(feature==Feature.None) return;
            if(feature==Feature.AirPatrol)
            {
                airUnit?.Hide();
                int metres=ScoreManager.Instance ? ScoreManager.Instance.CurrentDistanceScore : 0;
                nextAir=metres+Random.Range(1600,2401);
                nextFeature=Mathf.Max(nextFeature,metres+140);
                cooldown=Mathf.Max(cooldown,4);
            }
            if(feature==Feature.StreetRace)
                for(int i=0;i<racers;i++)
                {
                    var r=convoy[i];
                    if(r && r.SpawnVersion==versions[i] && r.Passing) r.RacePace(0);
                }
            if(feature==Feature.Heist) ClearStage();
            display?.Hide();
            feature=Feature.None;
        }

        private void DisposeFeatures()
        {
            airUnit?.Dispose();
            DisposeFinale();
            display?.Dispose();
            if(signal!=null) Destroy(signal);
        }
    }
}