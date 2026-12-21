using HijackHighway.Core;
using HijackHighway.Systems.Audio;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HijackHighway.Gameplay.Environment
{
    // Visual-only units stay out of the traffic pool and cannot be selected as landing targets.
    internal sealed class Patrol
    {
        private readonly GameObject root = new GameObject("Pursuit units");
        private readonly Transform[] cars = new Transform[2];
        private readonly Renderer[] lamps = new Renderer[4];
        private readonly float[] spin = new float[2];
        private readonly Material[] colors = new Material[2];
        private readonly AudioClip siren;
        private float soundTimer, pursuitClock;
        private float laneCheck, leftRoom, rightRoom, flankBias;

        // Sample only the short strip occupied by the two visual patrol cars.
        private void ReadFlanks(TrafficSpawner traffic, Vector3 player, float pressure, float dt)
        {
            laneCheck -= dt;
            if (laneCheck <= 0f)
            {
                laneCheck = .18f;
                float centre = Mathf.Clamp(player.x,-4.4f,4.4f);
                float spacing = Mathf.Lerp(4.3f,2.45f,pressure);
                float left = Mathf.Max(-7f,centre-spacing), right = Mathf.Min(7f,centre+spacing);
                leftRoom = player.x-left < 2.25f ? 0f : 1f;
                rightRoom = right-player.x < 2.25f ? 0f : 1f;
                var vehicles = traffic ? traffic.Vehicles : null;
                if (vehicles != null)
                {
                    for (int j=0; j<vehicles.Count; j++)
                    {
                        var vehicle = vehicles[j];
                        if (!vehicle || vehicle.IsPlayerHijacked || !vehicle.isActiveAndEnabled ||
                            (!vehicle.IsOperational && !vehicle.TrafficWreck)) continue;
                        Vector3 p = vehicle.transform.position;
                        if (p.z < player.z-10f || p.z > player.z+8f) continue;
                        float clearance = vehicle.Shifting || vehicle.HeavyTraffic ? 3.6f : 2.45f;
                        if (Mathf.Abs(p.x-left) < clearance) leftRoom = 0f;
                        if (Mathf.Abs(p.x-right) < clearance) rightRoom = 0f;
                        if (leftRoom + rightRoom == 0f) break;
                    }
                }
            }
            flankBias = Mathf.MoveTowards(flankBias, rightRoom-leftRoom, dt*3f);
        }
        private readonly float[] flight=new float[2];
        internal void TryRamp(Vector3 ramp)
        {
            for(int i=0;i<2;i++)
            {
                if(!cars[i] || spin[i]>0 || flight[i]>0) continue;
                Vector3 d=ramp-cars[i].position;
                if(d.z>=-1 && d.z<=3 && Mathf.Abs(d.x)<1.85f) flight[i]=.96f;
            }
        }
        private int bait;
        public bool Flanking => spin[0]<=0 && spin[1]<=0;

        public Patrol()
        {
            var prefab=Resources.Load<GameObject>("Vehicles/PoliceCar_Vehicle");
            var model=prefab!=null ? prefab.transform.Find("VisualModel") : null;
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if (shader==null) shader=Resources.Load<Shader>("VFX/PatrolLamp");
            for(int i=0;i<2;i++)
            {
                colors[i]=new Material(shader);
                colors[i].color=i==0 ? new Color(1,.04f,.06f) : new Color(.04f,.42f,1);
            }
            for(int i=0;i<2;i++)
            {
                cars[i]=new GameObject("Interceptor").transform;
                cars[i].SetParent(root.transform,false);
                if(model!=null) Object.Instantiate(model,cars[i],false);
                else Block(i,Vector3.up*.7f,new Vector3(2,1.1f,4),i);
                for(int k=0;k<2;k++)
                    lamps[2*i+k]=Block(i,new Vector3(k*.82f-.41f,1.78f,0),
                        new Vector3(.82f,.26f,.44f),k);
            }
            const int rate=22050;
            // Reuse a small buffer where partial writes are supported. SetData offsets are mono sample frames.
            const int total = rate * 2;
#if UNITY_WEBGL && !UNITY_EDITOR
            // Web audio needs a single complete buffer, with no partial writes.
            var samples = new float[total];
#else
            var samples = new float[total / 10];
#endif
            siren = AudioClip.Create("Patrol yelp", total, 1, rate, false);
            float phase = 0;
            for (int offset = 0; offset < total; offset += samples.Length)
            {
                for (int i = 0; i < samples.Length; i++)
                {
                    float t = (float)(offset + i) / rate;
                    phase += Mathf.PI * 2 * (715 - 230 * Mathf.Cos(2 * Mathf.PI * t)) / rate;
                    samples[i] = (.35f * Mathf.Sin(phase) + .065f * Mathf.Sin(phase * 2)) *
                        Mathf.Clamp01(Mathf.Min(t, 2 - t) * 8);
                }
                siren.SetData(samples, offset);
            }
        }

        private Renderer Block(int i,Vector3 p,Vector3 scale,int color)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var collider=go.GetComponent<Collider>();
            collider.enabled=false;
            Object.Destroy(collider);
            go.transform.SetParent(cars[i],false);
            go.transform.localPosition=p;
            go.transform.localScale=scale;
            var r=go.GetComponent<Renderer>();
            r.sharedMaterial=colors[color];
            return r;
        }

        public void Start(Vector3 p)
        {
            root.SetActive(true);
            pursuitClock=laneCheck=flankBias=0f;
            soundTimer=0;
            for(int i=0;i<2;i++)
            {
                spin[i]=flight[i]=0;
                cars[i].SetPositionAndRotation(new Vector3(i==0?-4:4,0,p.z-9),Quaternion.identity);
            }
        }

        public void Lure(Vector3 p)
        {
            bait = (cars[0].position-p).sqrMagnitude < (cars[1].position-p).sqrMagnitude ? 0 : 1;
            if(spin[bait]>0) bait=1-bait;
        }

        public int DisableClosest()
        {
            int hits=0;
            for(int i=0;i<2;i++)
                if(spin[i]<=0) { spin[i]=2.7f; hits++; }
            return hits;
        }

        private void Flash()
        {
            int phase=Mathf.FloorToInt(Time.unscaledTime*8)%2;
            for(int i=0;i<4;i++) lamps[i].enabled=(i+i/2)%2==phase;
        }

        public bool Follow(Vector3 player,BaseVehicle target,float pressure,float dt,TrafficSpawner traffic)
        {
            Flash();
            pursuitClock+=dt;
            ReadFlanks(traffic,player,pressure,dt);
            soundTimer-=dt;
            if(soundTimer<=0)
            {
                if(ServiceLocator.TryGet<IAudioService>(out var audio) && audio.IsSFXEnabled)
                    audio.PlaySFX(siren,Mathf.Lerp(.23f,.44f,pressure));
                soundTimer=Mathf.Lerp(6.2f,3.7f,pressure);
            }
            bool hit=false;
            for(int i=0;i<2;i++)
            {
                var car=cars[i];
                float side=i==0?-1:1;
                if(spin[i]>0)
                {
                    flight[i]=0;
                    spin[i]-=dt;
                    car.Rotate(0,side*260*dt,0);
                    car.position+=new Vector3(side*2,0,-2)*dt;
                    if(spin[i]<=0) car.SetPositionAndRotation(new Vector3(side*5,0,player.z-12),Quaternion.identity);
                    continue;
                }
                bool lure=target!=null && i==bait;
                float x=Mathf.Clamp(Mathf.Clamp(player.x,-4.4f,4.4f)+side*Mathf.Lerp(4.3f,2.45f,pressure),-7,7);
                // Alternate the lead patrol unit. Keep the centre lane visibly open.
                float alternate = Mathf.Sin(pursuitClock*2.1f);
                float lead=.5f+.5f*side*Mathf.Lerp(alternate,flankBias,Mathf.Abs(flankBias));
                float flank=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,1,pressure));
                float z=player.z-Mathf.Lerp(7f,2.6f,pressure)+flank*(lead*3.1f-.55f);
                if (Mathf.Abs(player.x-x)<2.25f) z=player.z-5.2f;
                if ((i==0 ? leftRoom : rightRoom) < .5f)
                {
                    // Fall back on a blocked flank. Decoy pursuit below still takes precedence.
                    z = player.z - 10.5f - i*1.8f;
                }
                if(lure)
                {
                    x=target.transform.position.x;
                    z=target.transform.position.z;
                }
                Vector3 pos=car.position;
                float delta=x-pos.x;
                pos.x=Mathf.MoveTowards(pos.x,x,dt*10);
                float followRate = lure ? 18f : (i==0 ? leftRoom : rightRoom) < .5f ? 8f : 12f;
                pos.z=Mathf.Lerp(pos.z,z,1-Mathf.Exp(-dt*followRate));
                flight[i]=Mathf.Max(0,flight[i]-dt);
                float t=1-flight[i]/.96f;
                pos.y=12*t*(1-t);
                float pitch=flight[i]>0 ? 16*Mathf.Sin((t-.5f)*Mathf.PI) : 0;
                car.SetPositionAndRotation(pos,Quaternion.Euler(pitch,Mathf.Clamp(delta*6,-15,15),0));
                if(lure && Mathf.Abs(pos.x-x)<1.4f && Mathf.Abs(pos.z-z)<3.4f)
                {
                    spin[i]=2.7f;
                    hit=true;
                }
            }
            return hit;
        }

        public void Overshoot(float t,float start,float centre)
        {
            Flash();
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                float elapsed=Mathf.Max(0,t-.09f*i);
                float hit=Mathf.Clamp01((elapsed-.91f)*4);
                float blend=Mathf.Clamp01(Time.deltaTime*9);
                Vector3 point=new Vector3(side*3,Mathf.Sin(hit*Mathf.PI)*.88f,
                    Mathf.Lerp(start-3,centre+4.6f,elapsed/.91f)-hit);
                cars[i].SetPositionAndRotation(Vector3.Lerp(cars[i].position,point,blend),
                    Quaternion.Euler(0,side*hit*68,side*hit*13));
            }
        }

        public void Hide() { if (root) root.SetActive(false); }
        public void Dispose()
        {
            Object.Destroy(root);
            foreach(var m in colors) Object.Destroy(m);
            Object.Destroy(siren);
        }
    }
}
