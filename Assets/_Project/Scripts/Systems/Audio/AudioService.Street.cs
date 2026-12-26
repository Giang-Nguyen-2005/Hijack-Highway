using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Gameplay.Vehicles.Subclasses;
using UnityEngine;

namespace HijackHighway.Systems.Audio
{
    public partial class AudioService
    {
        private AudioSource roadWind, districtBed, blades, accents;
        private AudioClip sportMotor, heavyMotor, tankMotor, policeMotor, quietMotor;
        private AudioClip rail, tunnel, surf, rainfall, shift, landing, boost, ping, emp, dodge, skid, jet, fireworks;
        private float nextPerfect, shiftWait, shiftDrop, lastSpeed, boostWait, motorTuning;
        private int gear, pingStep;
        private bool airborne;
        private static readonly float[] LockSteps={.15f,1f,1.7f,2.22f,2.60f,2.84f};

        private void PrepareStreetAudio()
        {
            AudioClip Load(string name)=>Resources.Load<AudioClip>("Audio/Street28/"+name);
            AudioSource Channel(AudioClip clip,int priority)
            {
                var source=gameObject.AddComponent<AudioSource>();
                source.playOnAwake=false;
                source.outputAudioMixerGroup=sfxSource.outputAudioMixerGroup;
                source.loop=clip!=null;
                source.clip=clip;
                source.volume=0;
                source.priority=priority;
                return source;
            }
            roadWind=Channel(Load("Wind"),200);
            districtBed=Channel(null,210);
            districtBed.loop=true;
            blades=Channel(Load("Rotor"),128);
            accents=Channel(null,96);
            sportMotor=Load("Sport"); heavyMotor=Load("Diesel"); tankMotor=Load("Crawler");
            policeMotor=Load("Interceptor"); quietMotor=Load("Cruiser");
            rail=Load("Rail"); tunnel=Load("Tunnel"); surf=Load("Shore"); rainfall=Load("Rain");
            shift=Load("Shift"); landing=Load("Land"); boost=Load("Boost"); ping=Load("Ping");
            emp=Load("Emp"); dodge=Load("Evade"); skid=Load("Skid");
            jet=Load("Flyby"); fireworks=Load("Fireworks");
            HighwayActionDirector.AirHit+=EmpSound;
            HighwayActionDirector.AirDodged+=DodgedSound;
            HighwayActionDirector.AirEscaped+=ClearSound;
            HighwayScenery.AircraftPassed+=JetSound;
            HighwayScenery.RecordBurst+=BurstSound;
            BaseVehicle.OnTurboPadBoostedGlobal+=PadSound;
        }

        private void StreetCue(AudioClip clip,float gain)
        {
            if(!clip || !accents || !IsSFXEnabled || sfxVolume<=0 ||
                GameSessionManager.Instance?.CurrentState!=SessionState.Playing) return;
            accents.volume=sfxVolume;
            accents.PlayOneShot(clip,gain);
        }

        private void JetSound()=>StreetCue(jet,.28f);
        private void BurstSound()=>StreetCue(fireworks,.26f);
        private void EmpSound()
        {
            StreetCue(emp,.62f);
            if(IsSFXEnabled) duckUntil=Mathf.Max(duckUntil,UnityEngine.Time.unscaledTime+.45f);
        }
        private void DodgedSound()=>StreetCue(dodge,.34f);
        private void ClearSound()=>StreetCue(turnGreat,.47f);
        private void PadSound(BaseVehicle v)
        {
            if(!v || !v.IsPlayerHijacked || boostWait>0) return;
            StreetCue(boost,.38f);
            boostWait=.85f;
        }

        private void SelectMotor(BaseVehicle v)
        {
            var sound=v is SportsCarVehicle ? sportMotor : v is TankVehicle ? tankMotor :
                v is PoliceCar ? policeMotor : v is VipGoldVehicle ? quietMotor :
                v.HeavyTraffic || v is Steamroller ? heavyMotor : motor;
            if(!sound) sound=motor;
            if(engine.clip!=sound)
            {
                engine.Stop();
                engine.clip=sound;
                engine.volume=0;
            }
            motorTuning=v is Steamroller ? .83f : v is IceCreamTruck ? 1.16f : 1;
            gear=1;
            lastSpeed=v.CurrentForwardSpeed;
            shiftWait=.18f;
            shiftDrop=0;
            airborne=v.IsRampAirborne;
        }

        private void UpdateMotor(BaseVehicle v,float speed,float dt)
        {
            float velocity=v.CurrentForwardSpeed;
            float pace=velocity/Mathf.Max(10,v.RoadPace);
            shiftWait=Mathf.Max(0,shiftWait-dt);
            shiftDrop=Mathf.MoveTowards(shiftDrop,0,dt*1.45f);
            if(gear==3 && pace<1.24f) gear=2;
            if(gear==2 && pace<.97f) gear=1;
            bool up=(gear==1 && pace>1.10f) || (gear==2 && pace>1.43f);
            if(up && !v.IsRampAirborne && shiftWait<=0 && velocity>=lastSpeed-.05f)
            {
                gear=pace>1.43f ? 3 : gear+1;
                shiftDrop=.24f;
                shiftWait=.85f;
                StreetCue(shift,.25f);
            }
            if(airborne && !v.IsRampAirborne) StreetCue(landing,.48f);
            airborne=v.IsRampAirborne;
            lastSpeed=velocity;
            float pitch=.73f+speed*.98f-.086f*(gear-1)-shiftDrop+(airborne ? .12f : 0);
            engine.pitch=Mathf.MoveTowards(engine.pitch,motorTuning*pitch,dt*3.6f);
        }

        private void FadeLoop(AudioSource source,float gain,float dt)
        {
            float target=IsSFXEnabled && source.clip ? sfxVolume*gain : 0;
            source.volume=Mathf.MoveTowards(source.volume,target,dt*.54f);
            if(target>0 && !source.isPlaying) source.Play();
            if(source.volume<=0 && source.isPlaying) source.Stop();
        }

        private void UpdateStreetAudio(BaseVehicle v,float dt)
        {
            boostWait=Mathf.Max(0,boostWait-dt);
            UpdateSharkLoops(dt);
            if(!IsSFXEnabled || sfxVolume<=0) return;
            var route=HighwayActionDirector.Instance;
            bool air=route && route.AirEvent;
            float seconds=air ? route.LockSeconds : 0;
            if(seconds<=0) pingStep=0;
            if(pingStep<LockSteps.Length && seconds>=LockSteps[pingStep])
            {
                StreetCue(ping,.21f+.033f*pingStep);
                do { pingStep++; } while(pingStep<LockSteps.Length && seconds>=LockSteps[pingStep]);
            }
            blades.panStereo=air ? route.RotorPan : 0;
            blades.pitch=.97f+seconds*.045f;
            FadeLoop(blades,air ? .25f*Mathf.Clamp01(route.AirSeconds) : 0,dt);

            bool jump=driver && driver.CurrentState==driver.JumpingState;
            float speed=v ? Mathf.InverseLerp(6,37,v.CurrentForwardSpeed) : 0;
            roadWind.pitch=.82f+.41f*speed;
            float wind=jump ? .21f : v && v.IsRampAirborne ? .24f : speed*.145f;
            var score=ScoreManager.Instance;
            var place=score && HighwayScenery.Available ? DistrictMesh.SoundAt(score.CurrentDistanceScore) :
                DistrictMesh.Soundscape.Street;
            AudioClip bed=place switch
            {
                DistrictMesh.Soundscape.Bridge => rail,
                DistrictMesh.Soundscape.Tunnel => tunnel,
                DistrictMesh.Soundscape.Coast => surf,
                DistrictMesh.Soundscape.Shower => rainfall,
                _ => null
            };
            if(air || (route && route.TurnInputActive)) wind*=.46f;
            FadeLoop(roadWind,wind,dt);
            if(bed!=districtBed.clip && districtBed.volume<=0)
            {
                districtBed.clip=bed;
                districtBed.panStereo=bed==rail ? -.48f : 0;
            }
            bool audible=bed && districtBed.clip==bed && (jump || v);
            FadeLoop(districtBed,audible ? air ? .045f : .12f : 0,dt);
        }

        private void StopStreetAudio()
        {
            if(roadWind) { roadWind.Stop(); roadWind.volume=0; }
            if(districtBed) { districtBed.Stop(); districtBed.volume=0; }
            if(blades) { blades.Stop(); blades.volume=0; }
            if(accents) accents.Stop();
            StopSharkLoops();
            pingStep=0;
        }

        private void DisposeStreetAudio()
        {
            HighwayActionDirector.AirHit-=EmpSound;
            HighwayActionDirector.AirDodged-=DodgedSound;
            HighwayActionDirector.AirEscaped-=ClearSound;
            HighwayScenery.AircraftPassed-=JetSound;
            HighwayScenery.RecordBurst-=BurstSound;
            BaseVehicle.OnTurboPadBoostedGlobal-=PadSound;
            Destroy(roadWind); Destroy(districtBed); Destroy(blades); Destroy(accents);
        }
    }
}
