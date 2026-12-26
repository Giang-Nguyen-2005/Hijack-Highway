using UnityEngine;
using System.IO;

namespace HijackHighway.Gameplay.Environment
{
    // All mesh data is baked once from the three rigid FBX parts. No Animator or physics.
    internal sealed class PatrolAir
    {
        readonly Transform root, fuselage, rotor, tail, pool, shadow;
        readonly Mesh[] meshes=new Mesh[5];
        readonly Material paint, light;
        readonly Material shaft;
        readonly Mesh cone;
        readonly MeshRenderer beam;
        internal float Illumination {get;private set;}
        static readonly int Aim=Shader.PropertyToID("_Aim");
        static readonly int Power=Shader.PropertyToID("_Power");
        static readonly int Heat=Shader.PropertyToID("_Heat");
        float time, follow, charge, sweep, scanX;
        bool tracking;
        public PatrolAir(Transform parent)
        {
            var asset=Resources.Load<TextAsset>("VFX/AirPatrol");
            var shader=Resources.Load<Shader>("VFX/AirPatrolPaint");
            var lamp=Resources.Load<Shader>("VFX/AirPool");
            if(!asset || !shader || !lamp) return;
            paint=new Material(shader);
            light=new Material(lamp);
            root=new GameObject("Air support").transform;
            root.SetParent(parent,false);
            using(var reader=new BinaryReader(new MemoryStream(asset.bytes)))
            {
                fuselage=Part(reader,0,"Fuselage",root);
                rotor=Part(reader,1,"Rotor",fuselage);
                tail=Part(reader,2,"Tail rotor",fuselage);
                shadow=Part(reader,3,"Shadow",root);
                pool=Part(reader,4,"Spotlight",root);
            }
            fuselage.localScale=Vector3.one*.51f;
            var beamShader=Resources.Load<Shader>("VFX/PatrolBeam");
            if(beamShader && beamShader.isSupported)
            {
                var go=new GameObject("Chin searchlight",typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(root,false);
                cone=BuildBeam();
                go.GetComponent<MeshFilter>().sharedMesh=cone;
                beam=go.GetComponent<MeshRenderer>();
                beam.sharedMaterial=shaft=new Material(beamShader);
                beam.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                beam.receiveShadows=false;
            }
            Hide();
        }

        // A single static mesh. The shader shears its base to the moving ground ellipse.
        static Mesh BuildBeam()
        {
            const int n=32;
            var v=new Vector3[2*n+4];
            var ix=new int[6*n+6];
            for(int i=0;i<n;i++)
            {
                float a=2*Mathf.PI*i/n;
                int j=i*2, k=(j+2)%(2*n), t=i*6;
                v[j]=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                v[j+1]=v[j]+Vector3.up;
                ix[t]=j; ix[t+1]=k; ix[t+2]=j+1;
                ix[t+3]=j+1; ix[t+4]=k; ix[t+5]=k+1;
            }
            // Camera-facing lens, flagged with y=2.
            for(int i=0;i<4;i++) v[2*n+i]=new Vector3(i%2*2-1,2,i/2*2-1);
            int b=n*6;
            ix[b]=2*n; ix[b+1]=2*n+1; ix[b+2]=2*n+2;
            ix[b+3]=2*n+2; ix[b+4]=2*n+1; ix[b+5]=2*n+3;
            var mesh=new Mesh {name="Patrol searchlight",vertices=v,triangles=ix};
            mesh.bounds=new Bounds(Vector3.down*3, new Vector3(64,12,48));
            mesh.UploadMeshData(true);
            return mesh;
        }

        Transform Part(BinaryReader reader,int index,string name,Transform parent)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.transform.localPosition=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            int n=reader.ReadInt32();
            var pos=new Vector3[n];
            var colors=new Color32[n];
            var triangles=new int[n];
            for(int i=0;i<n;i++)
            {
                pos[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                colors[i]=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
                triangles[i]=i;
            }
            var mesh=meshes[index]=new Mesh {name=name,vertices=pos,colors32=colors,triangles=triangles};
            mesh.UploadMeshData(true);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.GetComponent<MeshRenderer>();
            r.sharedMaterial=index<3 ? paint : light;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows=false;
            return go.transform;
        }

        // The light finds the car, turns red and stays where it is, and a moment later it strikes. Three times.
        private const float ChargeSeconds=.8f, Reach=2.1f, BurstSeconds=.5f;
        internal const int Strikes=3;
        internal int Struck {get;private set;}
        internal bool Firing => pulse>0;
        internal Vector3 Spot => pool ? pool.position : Vector3.zero;
        private float recharge,pulse,departure,struckZ;
        internal bool Available => root!=null;
        internal bool Flying => root && root.gameObject.activeSelf;
        internal float Pan => sweep*.45f;
        /// 0 to 3 while the light is red. The warning tones follow it.
        internal float LockSeconds => 3f*Mathf.Clamp01(charge/ChargeSeconds);
        internal enum Signal { None, Miss, Fire }

        /// Changing cars shakes the light off.
        internal bool BreakLock()
        {
            bool earned=charge>0;
            charge=follow=0;
            if(earned) recharge=1;
            return earned;
        }

        public Signal Step(Vector3 player,bool enabled,bool diverted,bool riding,bool protectedRide,float dt)
        {
            if(!root) return Signal.None;
            if(!enabled)
            {
                if(!root.gameObject.activeSelf) return Signal.None;
                // Peel away over the verge at the end of the timed event.
                departure+=dt;
                if(departure>=1.05f) { Hide(); return Signal.None; }
                charge=0;
                Illumination=Mathf.MoveTowards(Illumination,0,dt*5);
                pool.localScale=Vector3.one*Illumination;
                if(beam)
                {
                    shaft.SetFloat(Power,Illumination);
                    beam.enabled=Illumination>0;
                }
                var delta=new Vector3(sweep*(6+30*departure),5,24)*dt;
                fuselage.position+=delta;
                fuselage.rotation=Quaternion.Euler(7,150-30*sweep,(7+18*departure)*sweep);
                shadow.position+=new Vector3(delta.x,0,delta.z);
                rotor.localRotation=Quaternion.AngleAxis((time+departure)*850,Vector3.up);
                tail.localRotation=Quaternion.AngleAxis((time+departure)*1190,Vector3.right);
                if(beam && beam.enabled)
                {
                    beam.transform.position=fuselage.TransformPoint(new Vector3(0,-.12f,2.35f));
                    shaft.SetVector(Aim,pool.position-beam.transform.position);
                }
                return Signal.None;
            }
            if(!root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(true);
                scanX=player.x;
            }
            time+=dt;
            float side=scanX>0 ? -1 : 1;
            if(!tracking) { sweep=side; tracking=true; }
            float x=sweep*(7.3f+Mathf.Sin(time*1.6f)+12*Mathf.Pow(Mathf.Clamp01(1-time/1.5f),2));
            float z=player.z+10+3*Mathf.Sin(time*.93f);
            fuselage.position=new Vector3(x,6+.4f*Mathf.Sin(time*2),z);
            fuselage.rotation=Quaternion.Euler(7,150-30*sweep,7*sweep);
            rotor.localRotation=Quaternion.AngleAxis(time*850,Vector3.up);
            tail.localRotation=Quaternion.AngleAxis(time*1190,Vector3.right);
            shadow.position=new Vector3(x,.055f,z);
            recharge=Mathf.Max(0,recharge-dt);
            pulse=Mathf.Max(0,pulse-dt);
            bool away=diverted || protectedRide;
            float approach=Mathf.Clamp01((time-.9f)/1.1f);
            float offset=(1-approach)*12;
            var signal=Signal.None;
            if(charge>0)
            {
                // One steer to the side is enough, but it has to happen now.
                if((charge+=dt)>=ChargeSeconds)
                {
                    signal=riding && !away && Mathf.Abs(scanX-player.x)<=Reach ? Signal.Fire : Signal.Miss;
                    pulse=BurstSeconds;
                    struckZ=player.z;
                    recharge=.7f;
                    charge=follow=0;
                    Struck++;
                }
            }
            else if(pulse<=0)
            {
                scanX=Mathf.MoveTowards(scanX,away ? 8*sweep : player.x,dt*(away ? 9 : 11));
                if(away || recharge>0 || offset>=1) follow=0;
                else if(riding && (follow+=dt)>=(Struck==0 ? .5f : .85f) && (Mathf.Abs(scanX-player.x)<1.4f || follow>1.7f)) charge=.001f;
            }
            // The burst stays on the spot it hit while the cars drive on.
            pool.position=new Vector3(scanX,.075f,pulse>0 ? struckZ : player.z+offset);
            float fade=Mathf.Clamp01((time-.65f)*3)*Mathf.Clamp01(1-recharge*2);
            float target=pulse>0 || away && charge<=0 ? 0 : fade;
            Illumination=Mathf.MoveTowards(Illumination,target,dt*(target>Illumination ? 4 : 6));
            pool.localScale=Vector3.one*(pulse>0 ? 1.25f : Illumination);
            if(beam)
            {
                beam.enabled=Illumination>.001f;
                if(beam.enabled)
                {
                    var source=fuselage.TransformPoint(new Vector3(0,-.12f,2.35f));
                    beam.transform.position=source;
                    shaft.SetVector(Aim,pool.position-source);
                    shaft.SetFloat(Power,Illumination);
                    shaft.SetFloat(Heat,charge>0 ? 1 : 0);
                }
            }
            light.SetFloat("_Lock",charge/ChargeSeconds);
            light.SetFloat("_Pulse",pulse/BurstSeconds);
            return signal;
        }

        public void Hide()
        {
            time=follow=charge=recharge=pulse=Illumination=departure=0;
            Struck=0;
            if(beam) beam.enabled=false;
            tracking=false;
            if(root) root.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            if(root) Object.Destroy(root.gameObject);
            foreach(var m in meshes) if(m) Object.Destroy(m);
            if(paint) Object.Destroy(paint);
            if(light) Object.Destroy(light);
            if(shaft) Object.Destroy(shaft);
            if(cone) Object.Destroy(cone);
        }
    }
}
