using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HijackHighway.Systems.Audio;

namespace HijackHighway.UI
{
    /// <summary>
    /// Everything of water and ink round Skyfang Striker in the Skin Shop, timed to her own clips: the fin wings of the dive,
    /// the wave and the shark that leap over her as she lands, and the fin that circles her while she waits. SkyfangTide.Lobby.cs has the scene of the lobby.
    /// A port of the approved Blender video (CharacterTexturing/Skyfang/scripts, r_preview.py and what it runs):
    /// plain functions of the clip frame, so nothing is stored and nothing runs outside those moments.
    /// Shapes are laid out in the Blender space of the clips: metres, z up, she faces -y. Frames are 30 a second. Colours are linear.
    /// </summary>
    internal sealed partial class SkyfangTide
    {
        internal const string Intro="Skyfang_SelectIntro";
        /// <summary>Turn of the actor that shows her to the camera as in the video.</summary>
        internal const float Facing=191.3f;
        const float Land=50, Slid=66, End=138, LeapFrom=50.5f, LeapTo=71, Pi=Mathf.PI, Tau=Mathf.PI*2;

        static readonly Color Ink=new(.0029f,.0254f,.1011f), Deep=new(.005f,.0564f,.1975f), Mid=new(.0242f,.2158f,.4878f), Pale=new(.3297f,.68f,.8277f),
            Foam=new(1,.9574f,.8751f), WInk=new(.0037f,.0104f,.0385f), WDeep=new(.0097f,.122f,.325f), WBlue=new(.0242f,.2801f,.5605f),
            WMid=new(.0342f,.4151f,.6941f), WAqua=new(.0582f,.5605f,.7969f), WIce=new(.5924f,.8832f,.9574f), White=new(.82f,.8434f,.8671f);

        // ------------------------------------------------------------------ small maths, same names as the draft
        static float Ss(float a,float b,float x) { float t=Mathf.Clamp01((x-a)/(b-a)); return t*t*(3-2*t); }
        static float Sin(float x)=>Mathf.Sin(x);
        static float Cos(float x)=>Mathf.Cos(x);
        static float Pow(float x,float p)=>Mathf.Pow(Mathf.Max(0,x),p);
        static float Frac(float x)=>x-Mathf.Floor(x);
        /// <summary>Half sine over n points, thin at both ends.</summary>
        static float Hump(float t,float p=.8f)=>Pow(Sin(t*Pi),p);
        static float Dice(int seed,int k) { uint h=(uint)(seed*374761393+k*668265263); h=(h^(h>>13))*1274126177u; return ((h^(h>>16))&0xffffff)/16777216f; }
        static float Interp(float x,float[] at,float[] v)
        {
            if (x<=at[0]) return v[0];
            for (int i=1;i<at.Length;i++) if (x<=at[i]) return Mathf.Lerp(v[i-1],v[i],(x-at[i-1])/(at[i]-at[i-1]));
            return v[v.Length-1];
        }
        static Vector3 V(float x,float y,float z)=>new(x,y,z);
        static Vector3 Cross(Vector3 a,Vector3 b)=>Vector3.Cross(a,b);
        static Vector3 Unit(Vector3 v)=>v/(v.magnitude+1e-9f);
        static Vector3 ToUnity(Vector3 p)=>new(-p.x,p.z,-p.y);
        static Vector3 ToDraft(Vector3 p)=>new(-p.x,-p.z,p.y);

        /// <summary>Smooth curve through keys at uneven times, tangents as numpy.gradient gives them.</summary>
        static Vector3 Spline(float[] t,Vector3[] k,float u)
        {
            int n=t.Length,i=0;
            while (i<n-2 && u>=t[i+1]) i++;
            Vector3 M(int q)
            {
                if (q==0) return (k[1]-k[0])/(t[1]-t[0]);
                if (q==n-1) return (k[n-1]-k[n-2])/(t[n-1]-t[n-2]);
                float a=t[q]-t[q-1], b=t[q+1]-t[q];
                return (a*a*k[q+1]+(b*b-a*a)*k[q]-b*b*k[q-1])/(a*b*(a+b));
            }
            float h=t[i+1]-t[i], x=(u-t[i])/h, x2=x*x, x3=x2*x;
            return (2*x3-3*x2+1)*k[i]+(x3-2*x2+x)*h*M(i)+(3*x2-2*x3)*k[i+1]+(x3-x2)*h*M(i+1);
        }

        /// <summary>A line measured by its length, with the direction that points out of the bend.</summary>
        sealed class Lane
        {
            readonly Vector3[] p, up;
            internal readonly float[] s;
            internal Lane(Vector3[] p,Vector3[] up)
            {
                this.p=p; this.up=up; s=new float[p.Length];
                for (int i=1;i<p.Length;i++) s[i]=s[i-1]+(p[i]-p[i-1]).magnitude;
            }
            internal float Length=>s[s.Length-1];
            float Find(float x,out int a)
            {
                a=0; int b=s.Length-1;
                if (x<=0) return 0;
                if (x>=s[b]) { a=b-1; return 1; }
                while (b-a>1) { int m=(a+b)/2; if (s[m]<=x) a=m; else b=m; }
                return (x-s[a])/Mathf.Max(1e-6f,s[a+1]-s[a]);
            }
            internal Vector3 At(float x) { float t=Find(x,out int a); return Vector3.LerpUnclamped(p[a],p[a+1],t); }
            internal Vector3 Up(float x) { float t=Find(x,out int a); return Unit(Vector3.LerpUnclamped(up[a],up[a+1],t)); }
        }

        // ------------------------------------------------------------------ mesh
        sealed class Shape
        {
            readonly List<Vector3> v=new(12000), n=new(12000);
            readonly List<Color> c=new(12000);
            readonly List<Vector4> d=new(12000);
            readonly List<Vector2> k=new(12000);
            readonly List<int> t=new(40000), line=new(30000);
            internal readonly Mesh mesh;
            readonly MeshRenderer view;
            readonly bool inked;
            bool shown;
            internal Shape(Transform root,string name,int layer,params Material[] paints)
            {
                mesh=new Mesh { name=name };
                mesh.MarkDynamic();
                inked=paints.Length>1;
                var node=new GameObject(name) { layer=layer };
                node.transform.SetParent(root,false);
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                view=node.AddComponent<MeshRenderer>();
                view.sharedMaterials=paints;
                view.shadowCastingMode=ShadowCastingMode.Off;
                view.receiveShadows=false;
                view.lightProbeUsage=LightProbeUsage.Off;
                view.enabled=false;
            }
            internal int Count=>v.Count;
            internal void Clear() { v.Clear(); n.Clear(); c.Clear(); d.Clear(); k.Clear(); t.Clear(); line.Clear(); }
            internal int Add(Vector3 p,Vector3 normal,Color tint,Vector4 data=default,float ink=0,float back=0)
            {
                v.Add(ToUnity(p)); n.Add(ToUnity(normal)); c.Add(tint); d.Add(data); k.Add(new Vector2(ink,back));
                return v.Count-1;
            }
            internal void Tri(int a,int b,int e) { t.Add(a); t.Add(b); t.Add(e); }
            internal void Quad(int a,int b,int e,int f) { Tri(a,b,e); Tri(a,e,f); }
            /// <summary>Rows of "wide" points added one after another from "first". The line copy needs its faces turned outwards.</summary>
            internal void Sheet(int first,int rows,int wide,bool closed,bool outlined)
            {
                int m=(rows/2)*wide+first-(rows>1 ? wide : 0), w=closed ? wide : wide-1;
                var q=Cross(v[m+1]-v[m],v[m+wide]-v[m]);
                bool turn=Vector3.Dot(q,n[m]+n[m+1])<0;
                for (int i=0;i<rows-1;i++)
                    for (int j=0;j<w;j++)
                    {
                        int a=first+i*wide+j, b=first+i*wide+(j+1)%wide, e=b+wide, f=a+wide;
                        if (turn) Quad(a,f,e,b); else Quad(a,b,e,f);
                        if (!outlined) continue;
                        line.Add(a); line.Add(turn ? f : b); line.Add(e);
                        line.Add(a); line.Add(e); line.Add(turn ? b : f);
                    }
            }
            internal void Ball(Vector3 at,float r,Vector3 squash,float ink,float back)
            {
                int first=v.Count;
                foreach (var q in BallPoints) Add(at+Vector3.Scale(q,squash)*r,q,White,new Vector4(1,0,0,0),ink,back);
                for (int i=0;i<BallFaces.Length;i+=3)
                {
                    int a=first+BallFaces[i], b=first+BallFaces[i+1], e=first+BallFaces[i+2];
                    Tri(a,b,e);
                    if (ink>0) { line.Add(a); line.Add(b); line.Add(e); }
                }
            }
            internal void Upload()
            {
                bool some=v.Count>0;
                if (!some && !shown) return;
                shown=view.enabled=some;
                if (!some) return;
                mesh.Clear();
                mesh.indexFormat=v.Count>65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetColors(c); mesh.SetUVs(0,d); mesh.SetUVs(1,k);
                mesh.subMeshCount=inked ? 2 : 1;
                mesh.SetTriangles(t,0,false);
                if (inked) mesh.SetTriangles(line,1,false);
                mesh.bounds=new Bounds(Vector3.up*2,Vector3.one*24);
            }
        }

        static readonly Vector3[] BallPoints;
        static readonly int[] BallFaces;
        static readonly Lane Arc, Current, Round;
        static readonly float ArcIn, ArcOut, RoundFrom=200*Mathf.Deg2Rad, RoundTo=-340*Mathf.Deg2Rad;
        static SkyfangTide()
        {
            float g=(1+Mathf.Sqrt(5))*.5f;
            var p=new List<Vector3> { new(-1,g,0), new(1,g,0), new(-1,-g,0), new(1,-g,0), new(0,-1,g), new(0,1,g), new(0,-1,-g), new(0,1,-g), new(g,0,-1), new(g,0,1), new(-g,0,-1), new(-g,0,1) };
            for (int i=0;i<12;i++) p[i]=p[i].normalized;
            int[] f={ 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var made=new Dictionary<int,int>();
            var o=new List<int>();
            int Half(int a,int b)
            {
                int key=Mathf.Min(a,b)*100+Mathf.Max(a,b);
                if (!made.TryGetValue(key,out int q)) { p.Add((p[a]+p[b]).normalized); made[key]=q=p.Count-1; }
                return q;
            }
            for (int i=0;i<f.Length;i+=3)
            {
                int a=f[i], b=f[i+1], c=f[i+2], x=Half(a,b), y=Half(b,c), z=Half(c,a);
                o.AddRange(new[] { a,x,z, x,b,y, z,y,c, x,y,z });
            }
            BallPoints=p.ToArray(); BallFaces=o.ToArray();
            for (int i=0;i<BallFaces.Length;i+=3)                    // faces outwards after the change of axes
            {
                Vector3 a=ToUnity(BallPoints[BallFaces[i]]), b=ToUnity(BallPoints[BallFaces[i+1]]), c=ToUnity(BallPoints[BallFaces[i+2]]);
                if (Vector3.Dot(Cross(b-a,c-a),a)<0) (BallFaces[i+1],BallFaces[i+2])=(BallFaces[i+2],BallFaces[i+1]);
            }

            const int N=240;
            Vector3[] q0=new Vector3[N], u0=new Vector3[N], q1=new Vector3[N], u1=new Vector3[N], q2=new Vector3[N], u2=new Vector3[N];
            float A(int i,float a,float b)=>Mathf.Lerp(a,b,i/(N-1f))*Pi;
            for (int i=0;i<N;i++)
            {
                float a=A(i,-.75f,1.75f), u=Mathf.Clamp(a/Pi,-.2f,1.2f);
                q0[i]=V(-.05f+.84f*Cos(a),1.28f-.48f*u,.08f+1.66f*Sin(a)); u0[i]=V(Cos(a)/.9f,0,Sin(a)/1.5f);
                a=A(i,-.06f,1.06f);
                q1[i]=V(-.04f+.74f*Cos(a),1.40f-.25f*a/Pi,-.05f+1.40f*Mathf.Sign(Sin(a))*Pow(Mathf.Abs(Sin(a)),.92f)); u1[i]=V(Cos(a)/.8f,0,Sin(a)/1.3f);
                a=Mathf.Lerp(RoundFrom,RoundTo,i/(N-1f));
                q2[i]=V(.04f+.62f*Cos(a),.04f+.52f*Sin(a),0); u2[i]=V(0,0,1);
            }
            Arc=new Lane(q0,u0); Current=new Lane(q1,u1); Round=new Lane(q2,u2);
            float On(float turn) { float x=(turn+.75f)/2.5f*(N-1); int i=(int)x; return Mathf.Lerp(Arc.s[i],Arc.s[i+1],x-i); }
            ArcIn=On(-.05f); ArcOut=On(1.04f);
        }

        // ------------------------------------------------------------------ drawing tools
        readonly Vector3[] line=new Vector3[64];
        readonly float[] wide=new float[64];
        Vector3 eye, eyeX, eyeY, eyeZ;                               // the camera in the space of the draft

        Vector3 Toward(Vector3 p,float lift)=>p+Unit(eye-p)*lift;
        /// <summary>Tapered ribbon along line[0..n) that always faces the camera; wide holds half widths.</summary>
        void Stroke(Shape sh,int n,Color tint,float lift,float ink=0)
        {
            for (int pass=ink>0 ? 0 : 1;pass<2;pass++)
            {
                int first=sh.Count;
                for (int i=0;i<n;i++)
                {
                    var dir=line[Mathf.Min(n-1,i+1)]-line[Mathf.Max(0,i-1)];
                    var side=Unit(Cross(dir,eye-line[i]))*(wide[i]+(pass==0 ? ink : 0));
                    float l=pass==0 ? lift-.004f : lift;
                    sh.Add(Toward(line[i]+side,l),default,pass==0 ? WInk : tint);
                    sh.Add(Toward(line[i]-side,l),default,pass==0 ? WInk : tint);
                    if (i>0) sh.Quad(first+2*i-2,first+2*i,first+2*i+1,first+2*i-1);
                }
            }
        }
        /// <summary>Ribbon lying on the floor at height z.</summary>
        void Flat(Shape sh,int n,Color tint,float z)
        {
            int first=sh.Count;
            for (int i=0;i<n;i++)
            {
                var dir=line[Mathf.Min(n-1,i+1)]-line[Mathf.Max(0,i-1)];
                float l=Mathf.Sqrt(dir.x*dir.x+dir.y*dir.y)+1e-9f, x=-dir.y/l*wide[i], y=dir.x/l*wide[i];
                sh.Add(V(line[i].x+x,line[i].y+y,z),default,tint);
                sh.Add(V(line[i].x-x,line[i].y-y,z),default,tint);
                if (i>0) sh.Quad(first+2*i-2,first+2*i,first+2*i+1,first+2*i-1);
            }
        }
        void Disc(Shape sh,Vector3 at,float a,float b,Vector3 x,Vector3 y,Color tint,float lift)
        {
            int mid=sh.Add(Toward(at,lift),default,tint);
            for (int i=0;i<10;i++) { float an=i*Tau/10; sh.Add(Toward(at+x*(Cos(an)*a)+y*(Sin(an)*b),lift),default,tint); }
            for (int i=0;i<10;i++) sh.Tri(mid,mid+1+i,mid+1+(i+1)%10);
        }
        /// <summary>Solid tapering finger along line[0..n). blue: how far up from its foot it is water instead of foam.</summary>
        void Horn(Shape sh,int n,float ink=.0055f,float blue=0,float back=0,int k=6)
        {
            int first=sh.Count;
            for (int i=0;i<n;i++)
            {
                var dir=Unit(line[Mathf.Min(n-1,i+1)]-line[Mathf.Max(0,i-1)]);
                var side=Unit(Cross(dir,V(.12f,1,.07f))); var top=Cross(dir,side);
                float edge=ink*Mathf.Min(1,.25f+wide[i]/.02f);
                for (int j=0;j<k;j++)
                {
                    float an=j*Tau/k;
                    var nr=side*Cos(an)+top*Sin(an);
                    sh.Add(line[i]+nr*wide[i],nr,Foam,blue>0 ? new Vector4(5,i/(n-1f),blue,an) : new Vector4(1,0,0,0),edge,back);
                }
            }
            sh.Sheet(first,n,k,true,true);
        }
        /// <summary>Fills line[0..n): starts along d and rolls over towards side.</summary>
        void Hook(Vector3 p,Vector3 d,Vector3 side,float length,float turn,int n)
        {
            d=Unit(d); side=Unit(side);
            for (int i=0;i<n;i++)
            {
                line[i]=p;
                float a=turn*Mathf.Pow((i+.35f)/(n-1),1.25f);
                p+=(d*Cos(a)+side*Sin(a))*(length/(n-1));
            }
        }
        void Taper(int n,float w,float[] at,float[] v) { for (int i=0;i<n;i++) wide[i]=w*Interp(i/(n-1f),at,v); }
        static readonly float[] T4={0,.35f,.7f,1}, T4b={0,.3f,.7f,1}, T3={0,.5f,1}, ClawW={1.1f,1,.62f,.05f}, ClawW2={1,.75f,.06f}, CrownW={1.25f,.95f,.55f,.04f}, FootW={1.1f,1,.55f,.04f};

        // ------------------------------------------------------------------ who she is
        readonly Transform root, hips, neck, chest, upL, upR;
        readonly Transform[] armL=new Transform[4], armR=new Transform[4];
        readonly Material solid, ink, mist;
        readonly Shape water, veil;
        readonly SkinnedMeshRenderer[] skins;
        float f;                                                     // clip frame

        internal static SkyfangTide Create(GameObject actor,int layer)
        {
            var shader=Resources.Load<Shader>("VFX/SkyfangInk");
            var rig=actor.GetComponentInChildren<Animator>();
            return shader && shader.isSupported && rig && rig.isHuman ? new SkyfangTide(actor,rig,shader,layer) : null;
        }

        SkyfangTide(GameObject actor,Animator rig,Shader shader,int layer)
        {
            var node=new GameObject("Tide") { layer=layer };
            root=node.transform;
            root.SetParent(actor.transform,false);
            Transform B(HumanBodyBones b)=>rig.GetBoneTransform(b);
            hips=B(HumanBodyBones.Hips); neck=B(HumanBodyBones.Neck); upL=B(HumanBodyBones.LeftUpperLeg); upR=B(HumanBodyBones.RightUpperLeg);
            chest=B(HumanBodyBones.UpperChest) ?? B(HumanBodyBones.Chest) ?? B(HumanBodyBones.Spine);
            armL[0]=B(HumanBodyBones.LeftUpperArm); armL[1]=B(HumanBodyBones.LeftLowerArm); armL[2]=B(HumanBodyBones.LeftHand); armL[3]=B(HumanBodyBones.LeftMiddleProximal) ?? armL[2];
            armR[0]=B(HumanBodyBones.RightUpperArm); armR[1]=B(HumanBodyBones.RightLowerArm); armR[2]=B(HumanBodyBones.RightHand); armR[3]=B(HumanBodyBones.RightMiddleProximal) ?? armR[2];
            if (!neck) neck=B(HumanBodyBones.Head);
            solid=new Material(shader) { name="Tide", renderQueue=2450 };
            ink=new Material(shader) { name="Tide line", renderQueue=2451 };
            ink.SetFloat("_Ink",1); ink.SetFloat("_Cull",(float)CullMode.Front);
            mist=new Material(shader) { name="Tide shade", renderQueue=3000 };
            mist.SetFloat("_ZWrite",0); mist.SetFloat("_Src",(float)BlendMode.SrcAlpha); mist.SetFloat("_Dst",(float)BlendMode.OneMinusSrcAlpha);
            water=new Shape(root,"Tide water",layer,solid,ink);
            veil=new Shape(root,"Tide shade",layer,mist);
            skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var skin in skins) skin.updateWhenOffscreen=true;  // the dive starts far from where she stands
        }

        internal void Dispose()
        {
            if (heard>=0) AudioService.SharkHush();
            Object.Destroy(water.mesh); Object.Destroy(veil.mesh);
            Object.Destroy(solid); Object.Destroy(ink); Object.Destroy(mist);
            if (root) Object.Destroy(root.gameObject);
        }

        Vector3 At(Transform t)=>ToDraft(root.InverseTransformPoint(t.position));

        // ------------------------------------------------------------------ sounds of the entrance, at its marks
        /// <summary>Seconds, sound, gain, pitch. Tools/Audio/skyfang_takes.py mixes the same list for listening.</summary>
        static readonly (float at,string sound,float gain,float pitch)[] Cues={
            (.10f,"MenuSwim",.5f,1), (.467f,"MenuFunk",1,1), (.62f,"MenuWings",.8f,1), (.80f,"MenuSwoop",.7f,1),
            (1.667f,"MenuLand",.8f,1), (1.71f,"MenuSkid",.6f,1), (1.72f,"MenuSplash",.8f,1), (2.15f,"MenuDive",.7f,1),
            (3.44f,"MenuSnap",1,1), (3.67f,"MenuSnap",1,1.15f) };
        float heard=-1;
        void Listen((float at,string sound,float gain,float pitch)[] cues,bool entrance,float t)
        {
            bool on=cues!=null;
            if (!on || t<heard) heard=-1;
            if (!on || !root.gameObject.activeInHierarchy) return;
            if (heard<0 && entrance) AudioService.SharkStage(End/30-t);
            foreach (var cue in cues) if (cue.at>heard && cue.at<=t) AudioService.Shark(cue.sound,cue.gain,cue.pitch);
            heard=t;
        }

        /// <summary>Call after the pose and the camera of this frame are set. clip is null while only the idle plays.</summary>
        internal void Tick(string clip,float seconds,float idleSeconds,Transform camera,bool shop)
        {
            water.Clear(); veil.Clear();
            bool entrance=shop && clip==Intro;
            bool act=!shop && Plays(clip);
            Listen(entrance ? Cues : act ? Score(clip) : null,entrance,seconds);
            if (!entrance) trail.Clear();
            float wait=idleSeconds*30;
            if (act || entrance || shop && clip==null && wait>222 && wait<345)
            {
                eye=ToDraft(root.InverseTransformPoint(camera.position));
                eyeX=Unit(ToDraft(root.InverseTransformDirection(camera.right)));
                eyeY=Unit(ToDraft(root.InverseTransformDirection(camera.up)));
                eyeZ=-Unit(ToDraft(root.InverseTransformDirection(camera.forward)));
                f=act || entrance ? seconds*30 : wait;
                solid.SetFloat("_Clock",f);
                young=false; plump=1;
                if (act) Lobby(clip,seconds); else if (entrance) Entrance(); else Visit();
            }
            water.Upload(); veil.Upload();
        }

        void Entrance()
        {
            Pose();
            Shade(); Marks(); Wind();
            Wings();
            Flicks();
            if (f<=LeapFrom || f>=80) return;
            Puddle(PIn,.95f,.52f,.42f*Ss(56,60,f)*(1-Ss(68,79,f)),1);
            Puddle(POut,.66f,.42f,.42f*Ss(67,70,f)*(1-Ss(73,79.5f,f)),4);
            Basin(PIn,.82f,.46f,Ss(50.4f,55,f),Ss(59,68,f),1);
            Basin(POut,.60f,.38f,Ss(FallAt-1,FallAt+3,f),Ss(69,76,f),4);
            Crown(RiseAt-.4f,PIn+V(.02f,-.02f,0),1,10.5f,12,1);
            Crown(FallAt-.6f,POut,.86f,10,11,2);
            Wave();
            Drops(RiseAt+1,PIn+V(-.1f,-.3f,.25f),V(-.35f,-1.9f,3.1f),5,7,.030f,17);
            Drops(FallAt+.6f,POut+V(0,-.1f,.2f),V(.1f,-.7f,2.4f),4,8,.024f,10);
            Feet();
            if (f<LeapTo+4)
            {
                float at=Nose(f), sp=(at-ArcIn)/(ArcOut-ArcIn);
                Shark(Arc,at,Long,0,-.30f+.85f*Ss(.1f,1.1f,sp));
                SharkBody();
            }
            for (int j=0;j<9;j++)                                    // water running off him
            {
                float f0=55+j*1.25f;
                if (f<=f0 || f>=f0+12) continue;
                var p=Arc.At(Nose(f0)-Long*(.55f+.4f*Dice(70+j,0)));
                Drops(f0,p-V(0,0,.08f),Unit(Arc.At(Nose(f0)+.05f)-Arc.At(Nose(f0)-.05f))*1.3f+V(0,-.2f,.3f),1,90+j,.024f,12);
            }
        }

        // ------------------------------------------------------------------ her pose now
        struct Mark { internal float at; internal Vector3 left, right; }
        readonly List<Mark> trail=new(24);
        readonly Vector3[] L=new Vector3[4], R=new Vector3[4];
        Vector3 hip, lastHip, flight, down, side, back, heart;
        float lastAt=-1;
        void Pose()
        {
            hip=At(hips); heart=At(chest);
            for (int i=0;i<4;i++) { L[i]=At(armL[i]); R[i]=At(armR[i]); }
            down=Unit(hip-At(neck)); side=Unit(At(upL)-At(upR)); back=Unit(Cross(side,down));
            if (f>lastAt+.01f && f<lastAt+6 && (hip-lastHip).sqrMagnitude>1e-8f) flight=Unit(hip-lastHip);
            else if (f<lastAt || lastAt<0) flight=Unit(V(.55f,-.5f,-.67f));
            lastHip=hip; lastAt=f;
        }

        /// <summary>How far the dark patch under her has to move from the stand, and its size there.</summary>
        internal Vector3 Ground(Vector3 stand,ref Vector2 size)
        {
            var at=hips.position-stand;
            float up=at.y/root.lossyScale.y;
            size*=Mathf.Max(.02f,1-Ss(1.05f,2.2f,up))*(1+.55f*(1-Ss(.45f,.85f,up)));
            return new Vector3(at.x,0,at.z);
        }

        // ------------------------------------------------------------------ road marks, shadow, wind
        static readonly Vector2[] Belly={ new(.64f,0), new(.60f,.032f), new(.52f,.062f), new(.40f,.092f), new(.24f,.108f), new(.08f,.100f), new(-.10f,.076f), new(-.28f,.048f), new(-.44f,.026f), new(-.56f,.017f) };
        static readonly Vector2[] FinA={ new(.093f,.26f), new(.21f,.10f), new(.345f,-.09f), new(.215f,-.03f), new(.092f,.02f) }, FinB={ new(.060f,-.20f), new(.125f,-.32f), new(.050f,-.27f) };
        static readonly Vector2[] LobeA={ new(0,-.52f), new(.09f,-.66f), new(.235f,-.86f), new(.10f,-.76f), new(0,-.66f) }, LobeB={ new(0,-.52f), new(-.07f,-.65f), new(-.150f,-.76f), new(-.06f,-.72f), new(0,-.66f) };
        static readonly float[] ShadeT={ -10,-4,3,10,17,24,31,38,45,50 };
        static readonly Vector3[] ShadeP={ new(2.6f,2.2f), new(1.6f,1.5f), new(.60f,.55f), new(-.45f,-.25f), new(-.95f,.35f), new(-.55f,1.15f), new(.05f,1.35f), new(.62f,1.05f), new(.80f,.80f), new(.62f,.56f) };
        static readonly float[] SizeT={0,20,40,50}, SizeV={1.7f,1.55f,1.2f,.8f};
        /// <summary>The shark's shadow that swims over the floor before she arrives.</summary>
        void Shade()
        {
            if (f>53) return;
            var dark=new Color(.012f,.018f,.035f,.62f*Ss(0,5,f)*(1-Ss(48,51,f)));
            float size=Interp(f,SizeT,SizeV);
            int P(float x,float y)
            {
                float g=Mathf.Clamp(f-(.64f-y)*4.2f,-10,50);
                var d=Unit(Spline(ShadeT,ShadeP,Mathf.Min(50,g+.4f))-Spline(ShadeT,ShadeP,Mathf.Max(-10,g-.4f)));
                var q=Spline(ShadeT,ShadeP,g)+V(d.y,-d.x,0)*((x+.10f*Sin(f*.60f+y*4.5f)*Mathf.Max(0,.25f-y))*size);
                return veil.Add(V(q.x,q.y,.006f),default,dark);
            }
            for (int i=0;i<Belly.Length;i++) { int a=P(Belly[i].y,Belly[i].x); P(-Belly[i].y,Belly[i].x); if (i>0) veil.Quad(a-2,a,a+1,a-1); }
            void Fan(Vector2[] pts,float s) { int a=P(pts[0].x*s,pts[0].y); for (int i=1;i<pts.Length;i++) { P(pts[i].x*s,pts[i].y); if (i>1) veil.Tri(a,a+i-1,a+i); } }
            for (int s=-1;s<=1;s+=2) { Fan(FinA,s); Fan(FinB,s); }
            foreach (var lobe in new[] { LobeA,LobeB }) { int a=P(lobe[0].x,lobe[0].y); for (int i=1;i<5;i++) P(lobe[i].x,lobe[i].y); veil.Tri(a,a+1,a+3); veil.Tri(a+1,a+2,a+3); veil.Tri(a,a+3,a+4); }
        }
        static Vector3 Slide(float at) { float x=1-Mathf.Clamp01((at-Land)/(Slid-Land)); return V(.62f,.56f,0)*(x*x); }
        void Marks()
        {
            float a=.55f*(1-Ss(68,82,f));
            if (f<Land || a<.01f) return;
            for (int foot=0;foot<2;foot++)
            {
                for (int i=0;i<10;i++)
                {
                    float t=Mathf.Lerp(Land,Mathf.Min(f,Slid),i/9f);
                    line[i]=Slide(t)+(foot==0 ? V(-.40f-Mathf.Clamp01((t-50)/5)*.12f,-.12f,0) : V(.24f,.02f,0));
                    wide[i]=(foot==0 ? .042f : .032f)*Sin(Mathf.Lerp(.35f,2.6f,i/9f));
                }
                Flat(veil,10,new Color(.02f,.02f,.028f,a),.005f);
            }
        }
        void Puddle(Vector3 at,float rx,float ry,float a,float seed)
        {
            if (a<.02f) return;
            var tint=new Color(.02f,.035f,.06f,a);
            int mid=veil.Add(V(at.x,at.y,.003f),default,tint);
            for (int i=0;i<30;i++) { float t=i*Tau/30, r=1+.10f*Sin(2*t+seed)+.07f*Sin(3*t+1.7f*seed); veil.Add(V(at.x+Cos(t)*rx*r,at.y+Sin(t)*ry*r,.003f),default,tint); veil.Tri(mid,mid+1+i,mid+1+(i+1)%30); }
        }
        void Wind()
        {
            float k=.6f*Ss(6,12,f)*(1-Ss(41,46,f));
            if (f<6 || k<.01f) return;
            var view=Unit(eye-hip); var a=Unit(Cross(flight,view)); var b=Cross(flight,a);
            var tint=new Color(White.r,White.g,White.b,k);
            for (int i=0;i<12;i++)
            {
                float ph=Frac(f*.085f+i*.37f), an=i*2.4f, r=.38f+.32f*((i*7)%5)/5f, l=.34f*Sin(ph*Pi);
                var c=hip+a*(r*Cos(an)*1.5f)+b*(r*Sin(an))+flight*(1-2.4f*ph);
                int q=veil.Add(c-flight*l,default,tint); veil.Add(c+a*.006f,default,tint); veil.Add(c+flight*l,default,tint); veil.Add(c-a*.006f,default,tint);
                veil.Quad(q,q+1,q+2,q+3);
            }
        }

        // ------------------------------------------------------------------ wings: two fins of ink that snap open on her arms
        const float Gone=53.2f;
        readonly Vector3[] key=new Vector3[6], bones=new Vector3[4];
        static readonly float[] KeyT={0,.28f,.52f,.70f,.86f,1}, ArmT={0,.42f,.8f,1};
        Vector3 finRoot, finTip, chord, armDir;
        float open, ripple, hand;
        static float OpenAt(int s)=>s>0 ? 18.6f : 20.2f;
        float Opened(int s)
        {
            float x=(f-OpenAt(s))/30;
            return x<=0 ? 0 : (1-Mathf.Exp(-13*x)*Cos(21*x))*(1-Ss(49.3f,53,f));
        }
        void Fin(int s)
        {
            var b=s>0 ? L : R;
            open=Opened(s); hand=s;
            float brake=Ss(35.5f,41,f), beat=brake+.22f*Sin(Mathf.Clamp01((f-40)/7)*Pi), a=(62-50*beat)*Mathf.Deg2Rad, big=open*(1+.08f*brake);
            chord=down*Cos(a)+back*Sin(a); armDir=Unit(b[2]-b[0]);
            finTip=b[3]+armDir*(.40f*big)+chord*(.62f*big);
            finRoot=b[0]-side*(s*.02f)+(chord*.54f+down*.05f)*open+back*.05f;
            key[0]=b[0]+back*.08f;
            key[1]=b[1]+back*(.085f-.025f*brake)+chord*((.02f-.07f*brake)*open);
            key[2]=b[2]+back*(.095f-.05f*brake)+chord*((.02f-.10f*brake)*open);
            key[3]=b[3]+armDir*(.15f*big)+chord*(.05f*open)+back*(.05f*(1-brake));
            key[4]=b[3]+armDir*(.31f*big)+chord*(.29f*big);
            key[5]=finTip;
            ripple=(.030f+.035f*brake)*open;
        }
        /// <summary>u: shoulder to tip, v: leading to trailing edge.</summary>
        Vector3 OnFin(float u,float v)
        {
            u=Mathf.Clamp01(u);
            var lead=Spline(KeyT,key,u);
            var trailing=finRoot*(1-u)+finTip*u-chord*(open*Sin(Mathf.Pow(u,1.25f)*Pi)*.26f);
            float wave=Sin(u*7.5f-f*.72f+hand)*ripple*v*Mathf.Sqrt(Mathf.Max(0,Sin(Mathf.Clamp01(u*1.1f)*Pi)));
            return lead+(trailing-lead)*v+back*(Sin(Mathf.Clamp01(v)*Pi)*.05f*Sin(u*Pi)+wave);
        }
        const int Nu=25;
        readonly Vector3[] edge=new Vector3[Nu];
        static readonly float[] CutV={0,.30f,.56f,.80f,1}, WindV={.20f,.44f,.66f,.86f,.55f}, WindW={.006f,.010f,.012f,.008f,.007f};
        void Wings()
        {
            if (f>=Gone) return;
            Gusts();
            var now=new Mark { at=f };
            for (int s=1;s>=-1;s-=2)
            {
                Gather(s);
                Fin(s);
                if (s>0) now.left=finTip; else now.right=finTip;
                if (open<.03f) continue;
                float o1=Mathf.Min(1,open);
                for (int i=0;i<Nu;i++)
                {
                    float u=i/(Nu-1f);
                    edge[i]=OnFin(u,1)+(chord*.9f+armDir*.7f)*(.11f*Mathf.Pow(Frac(u*5.2f-f*.045f),2.2f)*Mathf.Sqrt(Mathf.Max(0,Sin(Mathf.Min(1,u*1.25f)*Pi)))*o1);
                }
                Vector3 Cut(int i,int k)
                {
                    float u=i/(Nu-1f), v=CutV[k];
                    return k==0 ? OnFin(u,0) : k==4 ? edge[i] : OnFin(u,v+.05f*Sin(u*(17-v*6)-f*.33f+v*9)*Sin(u*Pi));
                }
                for (int k=0;k<4;k++)                                // four flat bands
                {
                    var tint=k==0 ? WDeep : k==1 ? WBlue : k==2 ? WMid : WAqua;
                    int a=water.Count;
                    for (int i=0;i<Nu;i++) { water.Add(Cut(i,k),default,tint); water.Add(Cut(i,k+1),default,tint); if (i>0) water.Quad(a+2*i-2,a+2*i,a+2*i+1,a+2*i-1); }
                }
                line[0]=OnFin(0,0); wide[0]=.0085f;
                for (int i=0;i<Nu;i++) { line[i+1]=edge[i]; wide[i+1]=.0085f*Mathf.Clamp((1-i/(Nu-1f))/.12f,.05f,1); }
                Stroke(water,Nu+1,WInk,.006f);
                for (int j=0;j<5;j++)                                // wind running from shoulder to tip
                {
                    float p=(f*.052f+j*.31f)%1.35f, a=Mathf.Clamp(p-.52f,.05f,.985f), b=Mathf.Clamp(p,.05f,.985f);
                    if (b-a<.06f) continue;
                    for (int i=0;i<16;i++) { float u=Mathf.Clamp(p-.52f+.52f*i/15f,.05f,.985f); line[i]=OnFin(u,WindV[j]+.045f*Sin(u*9+WindV[j]*7-f*.25f)); wide[i]=WindW[j]*Hump(i/15f)*o1; }
                    Stroke(water,16,WIce,.008f);
                }
                for (int g=0;g<3;g++)
                {
                    for (int i=0;i<8;i++) { float v=Mathf.Lerp(.36f+.03f*g,.74f-.04f*g,i/7f); line[i]=OnFin(.20f+.065f*g+.03f*Sin(v*3),v); wide[i]=.0125f*Hump(i/7f)*o1; }
                    Stroke(water,8,WInk,.010f);
                }
                if (f>OpenAt(s)+3)
                    for (int j=0;j<5;j++)                            // wisps torn off the trailing edge
                    {
                        float p=Frac(f*.085f+j*.37f);
                        var from=OnFin(.20f+.155f*j+.05f*p,1.12f); var dir=Unit(chord*.7f+armDir*.35f-flight);
                        for (int i=0;i<10;i++) { float t=i/9f; line[i]=from+dir*(.10f*p+(.16f+.05f*j)*t*(.4f+.6f*p))+armDir*(Sin(t*3)*.035f); wide[i]=.0155f*Hump(t)*Pow(Sin(p*Pi),.6f); }
                        Stroke(water,10,j%2==0 ? Foam : WAqua,.004f,.005f);
                    }
                Edge(s,o1);
            }
            if (trail.Count==0 || trail[trail.Count-1].at<f) trail.Add(now);
            while (trail.Count>20 || trail.Count>0 && trail[0].at<f-6.5f) trail.RemoveAt(0);
        }
        /// <summary>Bright leading edge that runs on into the tip's own path.</summary>
        void Edge(int s,float o1)
        {
            int n=0;
            for (int i=1;i<Nu;i++) { float u=i/(Nu-1f); line[n]=OnFin(u,.02f); wide[n++]=.005f+.017f*Sin(u*Pi*.62f+.12f); }
            int bend=n-1; float last=wide[bend];
            for (int i=trail.Count-1;i>=0 && n<60;i--)
            {
                var m=trail[i];
                if (m.at>=f || m.at<Mathf.Max(OpenAt(s)+.5f,f-6.5f) || f>48 && (m.at>48 || m.at<41+(f-48)*5)) continue;
                line[n]=s>0 ? m.left : m.right; wide[n++]=last*Pow(1-(f-m.at)/6.5f,.8f);
            }
            if (n>bend+3)
            {
                float k=Ss(-.1f,.6f,Vector3.Dot(Unit(line[bend]-line[bend-3]),Unit(line[bend+2]-line[bend])));   // soft bend: round it, sharp turn: pinch it
                for (int pass=0;pass<3;pass++)
                {
                    var before=line[bend-5];
                    for (int i=bend-4;i<n-1;i++) { var at=line[i]; line[i]=Vector3.Lerp(at,before*.25f+at*.5f+line[i+1]*.25f,k); before=at; }
                }
                for (int i=0;i<n;i++) { float q=(i-bend)/2.6f; wide[i]*=1-.92f*(1-k)*Mathf.Exp(-q*q); }
            }
            for (int i=0;i<n;i++) wide[i]*=o1;
            Stroke(water,n,Foam,.014f,.0065f);
        }
        /// <summary>Wind collecting along the arm just before the fin snaps open.</summary>
        void Gather(int s)
        {
            float x=(f-(OpenAt(s)-9))/9;
            if (x<=0 || x>=1.25f) return;
            var arm=s>0 ? L : R;
            for (int j=0;j<4;j++)
            {
                float p=x*1.5f-j*.16f;
                if (Mathf.Clamp01(p)-Mathf.Clamp01(p-.42f)<.04f) continue;
                for (int i=0;i<14;i++) { float u=Mathf.Clamp01(p-.42f+.42f*i/13f), an=u*7+j*1.6f+s; line[i]=Spline(ArmT,arm,u)+(back*Cos(an)+down*Sin(an))*.085f; wide[i]=.013f*Hump(i/13f); }
                Stroke(water,14,j%2==0 ? Foam : WAqua,.02f,.005f);
            }
        }
        /// <summary>Air knocked out as the fins snap open, and air caught under them as she brakes.</summary>
        void Gusts()
        {
            float x=(f-20)/8;
            if (x>0 && x<1)
                for (int i=0;i<18;i++)
                {
                    float an=i/18f*Tau+.13f*Sin(i*5.1f), r=.55f+.85f*(1-Pow(1-x,2.5f))+.05f*Sin(i*3.7f), l=(.10f+.08f*(i%3))*Pow(Sin(x*Pi),.7f);
                    var d=eyeX*Cos(an)+eyeY*(Sin(an)*.8f);
                    for (int q=0;q<5;q++) { line[q]=heart+d*(r+l*q/4f); wide[q]=.026f*Pow(1-x,.7f)*Mathf.Lerp(1,.05f,q/4f); }
                    Stroke(water,5,i%2==0 ? Foam : WAqua,0,.005f);
                }
            if (f<=38 || f>=49.5f) return;
            for (int s=1;s>=-1;s-=2)
                for (int q=0;q<3;q++)
                {
                    float p=Frac((f-38)*.16f+q/3f);
                    var c=hip+eyeX*(s*(.42f+.10f*q))-eyeY*(.62f-.42f*p);
                    c-=Unit(eye-c)*.10f;
                    for (int i=0;i<12;i++) { float t=Mathf.Lerp(.15f,Pi-.15f,i/11f); line[i]=c+eyeX*(s*Cos(t)*.17f)-eyeY*(Sin(t)*.085f); wide[i]=.013f*Hump(i/11f)*Sin(p*Pi)*Ss(38,40,f)*(1-Ss(47,49.5f,f)); }
                    Stroke(water,12,Foam,0,.005f);
                }
        }

        // ------------------------------------------------------------------ water
        const float Long=1.36f, RiseAt=LeapFrom+.2f, FallAt=64.4f;
        static readonly Vector3 PIn=new(.70f,1.38f,0), POut=new(-.80f,1.00f,0);
        static readonly float[] HeadT={50.6f,53,56,59,62,65,67}, HeadV={0,.20f,.42f,.60f,.78f,.97f,1.04f}, RearT={58,61,64,67,70,72.5f}, RearV={-.10f,.08f,.32f,.62f,.90f,1.05f};
        static readonly float[] ThickT={0,.18f,.5f,1}, ThickV={1.25f,1.05f,1,.92f};
        static float Nose(float at) { float x=(at-LeapFrom)/(LeapTo-LeapFrom); x+=.045f*Sin(Tau*x); return ArcIn+(ArcOut+Long*1.45f-ArcIn)*x; }

        const int MostRings=84, MostWide=29;
        readonly Vector3[] mid=new Vector3[MostRings], outward=new Vector3[MostRings], across=new Vector3[MostRings], along=new Vector3[MostRings];
        readonly float[] far=new float[MostRings], thick=new float[MostRings];
        readonly Vector3[] grid=new Vector3[MostRings*MostWide];

        Vector3 GridNormal(int i,int j,int rows,int cols,bool wrap)
        {
            int jl=wrap ? (j==0 ? cols-2 : j-1) : Mathf.Max(0,j-1), jr=wrap ? (j==cols-1 ? 1 : j+1) : Mathf.Min(cols-1,j+1);
            return Unit(Cross(grid[i*cols+jr]-grid[i*cols+jl],grid[Mathf.Min(rows-1,i+1)*cols+j]-grid[Mathf.Max(0,i-1)*cols+j]));
        }

        /// <summary>One rope of the current. Returns its number of rings; the frames stay in mid, outward, across and along.</summary>
        int Strand(float a0,float off,float size,float lag,float seed,bool foam)
        {
            float len=Current.Length;
            return Rope(Current,Mathf.Min(Interp(f,HeadT,HeadV)*len,len)-lag,Interp(f,RearT,RearV)*len-lag*.6f,a0,off,size,seed,foam);
        }
        /// <summary>Water that runs along a way, from "raw" (below 0: it still comes out of the floor) to "h".</summary>
        int Rope(Lane way,float h,float raw,float a0,float off,float size,float seed,bool foam)
        {
            float len=way.Length, r=Mathf.Max(0,raw), ln=h-r;
            bool gone=raw>0;
            if (ln<.12f) return 0;
            int n=Mathf.Clamp((int)(ln*(foam ? 24 : 17)),14,MostRings), m=foam ? 29 : 17;
            for (int i=0;i<n;i++) { far[i]=h-ln*Mathf.Pow(1-i/(n-1f),1.4f); mid[i]=way.At(far[i]); }
            Vector3 T(int i)=>Unit(mid[Mathf.Min(n-1,i+1)]-mid[Mathf.Max(0,i-1)]);
            for (int i=0;i<n;i++) { along[i]=T(i); var u=way.Up(far[i]); across[i]=Unit(Cross(along[i],u)); outward[i]=Cross(across[i],along[i]); }
            for (int i=0;i<n;i++)
            {
                float s=far[i], w=a0+s*1.5f-f*.05f, op=(.6f+.4f*Sin(s*2.3f+seed))*off*Ss(0,.3f,s);
                mid[i]+=outward[i]*(Cos(w)*op+.030f*Sin(s*4.2f-f*.5f+seed)*Mathf.Clamp01(s/.5f))+across[i]*(Sin(w)*op);
            }
            for (int i=0;i<n;i++)
            {
                float s=far[i];
                along[i]=T(i); outward[i]=Unit(outward[i]-along[i]*Vector3.Dot(outward[i],along[i])); across[i]=Cross(along[i],outward[i]);
                float foot=1+(gone ? 0 : foam ? .55f*Mathf.Exp(-s/.16f) : .9f*Mathf.Exp(-s/.12f));
                float tip=Mathf.Sqrt(Mathf.Clamp(1-Mathf.Pow(Mathf.Clamp01(1-(h-s)/(foam ? .20f : .55f)),foam ? 2 : 1.3f),.0004f,1));
                thick[i]=size*Interp(s/len,ThickT,ThickV)*foot*Mathf.Min(1,.45f+ln*.8f)*tip*(gone ? Mathf.Pow(Mathf.Clamp((s-r)/.85f,.012f,1),.9f) : 1)*(1+.10f*Sin(s*6.5f-f*.7f+seed)+.06f*Sin(s*13-f*1.1f));
                for (int j=0;j<m;j++)
                {
                    float ph=j*Tau/(m-1), tw=ph-(s*1.9f-f*.03f+seed), rr=thick[i]*(1+.085f*Sin(3*ph)+.040f*Sin(5*ph-s*5+f*.5f));
                    grid[i*m+j]=mid[i]+(outward[i]*(Cos(tw)*.82f)+across[i]*Sin(tw))*rr;
                }
            }
            int first=water.Count, lines=foam ? 9 : 5;
            float turn=Vector3.Dot(GridNormal(n/2,0,n,m,true),grid[n/2*m]-mid[n/2])<0 ? -1 : 1;
            for (int i=0;i<n;i++)
                for (int j=0;j<m;j++)
                    water.Add(grid[i*m+j],GridNormal(i,j,n,m,true)*turn,Mid,new Vector4(foam ? 2 : 6,lines*j/(m-1f)+.25f,far[i]*2.6f,0),.0080f*Mathf.Min(1,thick[i]/.06f));
            water.Sheet(first,n,m,false,true);
            return n;
        }

        void Wave()
        {
            if (f<50.6f) return;
            Strand(.4f,.17f,.085f,.34f,1,false);
            Strand(2.7f,.19f,.070f,.60f,4,false);
            int n=Strand(0,0,.185f,0,0,true);
            if (n==0) return;
            float h=far[n-1], ln=h-far[0], rear=Interp(f,RearT,RearV)*Current.Length, big=Mathf.Min(1,.35f+ln*.5f)*(1-Ss(65.5f,69,f));
            int Ring(float e) { int i=0; while (i<n-1 && far[i]<h-e) i++; return i; }
            Vector3 Out(int i,float a)=>outward[i]*(Cos(a)*.82f)+across[i]*Sin(a);
            if (rear<.02f)
                for (int j=0;j<15;j++) { float a=j/15f*Tau, r=thick[0]*1.02f; water.Ball(V(mid[0].x+Cos(a)*r,mid[0].y+Sin(a)*r,.015f),(.052f+.030f*Dice(3,j))*(1+.15f*Sin(f*.6f+j*2))*Mathf.Min(1,.3f+ln),V(1.25f,1.1f,.8f),.006f,.05f); }
            if (big<.05f) return;
            for (int j=0;j<46;j++)                                   // foam: thick on the lip, a crest of it runs back along the outside
            {
                float x=j/46f; bool crest=j>20;
                int i=Ring((crest ? .10f+1.15f*(x-.43f)/.57f : .02f+.352f*x)*Mathf.Min(1,ln));
                float a=(Dice(5,j)*2-1)*(crest ? .34f : Pi), r=(.074f-(crest ? .045f*(x-.43f)/.57f : 0)+.022f*Dice(6,j))*big*(1+.12f*Sin(f*.55f+j*2.1f));
                water.Ball(mid[i]+Out(i,a)*(thick[i]*(crest ? .97f : .80f))+along[i]*(crest ? 0 : .05f),r,V(1,1,.92f),.006f,.09f);
            }
            for (int j=0;j<20;j++)                                   // claws: along the under edge and round the lip, each rolls right in
            {
                bool lip=j>=12;
                float x=lip ? 0 : (j+.5f)/12, a=lip ? (j-12)/8f*Tau+.3f : Pi+(Dice(7,j)*2-1)*1.1f;
                int i=Ring((.04f+.62f*x)*Mathf.Min(1,ln));
                var d=Out(i,a);
                float l=(.27f-.12f*x+.07f*Dice(8,j))*big*(1+.10f*Sin(f*.45f+j*1.7f)), w=(.040f-.014f*x)*Mathf.Sqrt(big);
                Hook(mid[i]+d*(thick[i]*.75f),d*(lip ? .7f : .9f)+along[i]*(1.3f-.7f*x),along[i]*-.5f+d*.25f+V(0,0,-1.1f),l,2.7f,9);
                Vector3 p=line[2], dir=line[3]-line[1]+d*.03f, roll=line[6]-line[3];
                Taper(9,w,T4b,ClawW); Horn(water,9,.0055f,0,.03f);
                Hook(p,dir,roll,l*.48f,2.3f,7);
                Taper(7,w*.66f,T3,ClawW2); Horn(water,7,.0045f,0,.03f,5);
            }
        }
        /// <summary>Water thrown up where something breaks the surface.</summary>
        void Crown(float f0,Vector3 at,float size,float life,int n,int seed)
        {
            float x=(f-f0)/life;
            if (x<=0 || x>=1) return;
            float up=Pow(Sin(Mathf.Min(1,x*1.25f+.06f)*Pi),.75f), r=(.27f+.30f*(1-(1-x)*(1-x)))*size;
            if (up<.05f) return;
            for (int j=0;j<n;j++)
            {
                float an=(j+.35f*Dice(40+seed,j))/n*Tau;
                var d=V(Cos(an),Sin(an),0);
                Hook(at+d*(r*.85f)+V(0,0,-.02f),V(0,0,1)+d*.25f,d+V(0,0,-.35f),(.30f+.24f*Dice(50+seed,j)*(1+j%2))*size*up,2.1f+.7f*x,9);
                Taper(9,.072f*size*Mathf.Sqrt(up),T4,CrownW); Horn(water,9,.0055f,.42f,0,8);
            }
            for (int j=0;j<n+3;j++) { float an=(j+.5f)/(n+3)*Tau; water.Ball(at+V(Cos(an)*r,Sin(an)*r,.01f),(.055f+.035f*Dice(60+seed,j))*size*Pow(up,.6f),V(1.3f,1.2f,.8f),.006f,.05f); }
        }
        static readonly float[] DropAt={-1.9f,-1.1f,-.4f,.1f,.55f,.85f,1}, DropW={.04f,.32f,.66f,.90f,.98f,.62f,.015f};
        void Drops(float f0,Vector3 at,Vector3 v0,int n,int seed,float r0,float life,float spread=1)
        {
            float t=(f-f0)/30, x=(f-f0)/life;
            if (x<=0 || x>=1) return;
            for (int j=0;j<n;j++)
            {
                var v=v0+V((Dice(seed,j*4)*2-1)*.9f,(Dice(seed,j*4+1)*2-1)*.7f,(Dice(seed,j*4+2)*2-1)*.6f)*spread;
                var p=at+v*t+V(0,0,-4.9f*t*t);
                float r=r0*(.55f+.7f*Dice(seed,j*4+3))*(1-x*x*x);
                if (p.z<=r || r<=.004f) continue;
                var u=Unit(v+V(0,0,-9.8f*t));
                for (int i=0;i<7;i++) { line[i]=p+u*(DropAt[i]*r); wide[i]=r*DropW[i]; }
                Horn(water,7,.0016f,0,0,7);
            }
        }
        /// <summary>Water on the floor: spreads quickly, then drains towards the middle while its foam breaks into arcs.</summary>
        void Basin(Vector3 c,float rx,float ry,float on,float off,float seed)
        {
            if (on<.04f || off>.99f) return;
            const int N=49;
            float o=Pow(on,.6f), k=1-off, rk=Mathf.Sqrt(k);
            float Shore(float t)=>o*(1+.10f*Sin(2*t+seed)+.07f*Sin(3*t+1.7f*seed+f*.05f)+.06f*Pow(Mathf.Abs(Sin(4.5f*t+seed)),.6f));
            float Inner(float t)=>Mathf.Clamp(Shore(t)*rk-off*(.10f+.10f*Sin(5*t+seed*2)),.02f,2);
            if (k>.06f)
                for (int fill=0;fill<3;fill++)
                {
                    var tint=fill==0 ? Pale : fill==1 ? Mid : Deep;
                    float z=.010f+.003f*fill;
                    int mid0=water.Add(V(c.x,c.y,z),default,tint);
                    for (int i=0;i<N;i++)
                    {
                        float t=i*Tau/(N-1), r=Inner(t);
                        if (fill==1) r=Mathf.Clamp(r-.05f-.03f*Sin(6*t+seed+f*.10f),.01f,2);
                        if (fill==2) r=Mathf.Clamp(r*(.70f+.10f*Sin(3*t+seed*2-f*.08f)),.01f,2);
                        water.Add(V(c.x+Cos(t)*rx*r,c.y+Sin(t)*ry*r,z),default,tint);
                        if (i>0) water.Tri(mid0,mid0+i,mid0+i+1);
                    }
                }
            for (int pass=0;pass<2;pass++)
            {
                for (int i=0;i<N;i++)
                {
                    float t=i*Tau/(N-1), r=Shore(t), w=.050f*Mathf.Clamp01(1.10f+.30f*Sin(5*t+seed+f*.03f)+.25f*Sin(9*t+2*seed)-off*1.9f)*o;
                    line[i]=V(c.x+Cos(t)*rx*r,c.y+Sin(t)*ry*r,0);
                    wide[i]=pass==0 ? w+.007f*Mathf.Min(1,w/.01f) : w;
                }
                Flat(water,N,pass==0 ? Ink : Foam,pass==0 ? .019f : .022f);
            }
            for (int j=0;j<8;j++)                                    // brush lines turn slowly with the water
            {
                float t0=j*2.4f+f*.035f, m=(j%3==0 ? .36f : j%3==1 ? .54f : .74f)*o*Pow(k,.6f), ln=.6f+.7f*Dice((int)seed+20,j), w=(.010f+.007f*Dice((int)seed+21,j))*k;
                for (int i=0;i<10;i++) { float t=t0+ln*i/9f, r=m+.02f*Sin(t*8); line[i]=V(c.x+Cos(t)*rx*r,c.y+Sin(t)*ry*r,0); wide[i]=w*Hump(i/9f); }
                Flat(water,10,j%3==0 ? Foam : Pale,.025f);
            }
        }
        /// <summary>Her own feet push water aside while she slides.</summary>
        void Feet()
        {
            float x=(f-Land)/11;
            if (x<=0 || x>=1) return;
            float a=Pow(Sin(Mathf.Min(1,x*1.3f+.1f)*Pi),.8f);
            if (a<=.06f) return;
            var p=Slide(Mathf.Min(f,Slid));
            for (int foot=0;foot<2;foot++)
                for (int j=0;j<3;j++)
                {
                    float l=j==0 ? .34f : j==1 ? .28f : .22f, up=j==0 ? .9f : j==1 ? .45f : 1.5f, w=j==0 ? .030f : j==1 ? .026f : .020f;
                    Hook(p+(foot==0 ? V(-.40f,-.12f,0) : V(.27f,.04f,0))+V(.03f*j,.02f*j,0),V(.86f,.40f-.3f*j,up),V(.4f,.2f,-1),l*a,1.5f,9);
                    Taper(9,w*Mathf.Sqrt(a),T4,FootW); Horn(water,9,.0045f,.30f);
                }
        }
        /// <summary>A few drops of ink as she brushes off her shoulder.</summary>
        void Flicks()
        {
            for (int n=0;n<2;n++)
            {
                float f0=n==0 ? 103.2f : 110.2f, t=(f-f0)/30, x=(f-f0)/11;
                if (x<=0 || x>=1) continue;
                for (int j=0;j<4;j++)
                {
                    int q=(j+n)%4;
                    float an=(j==0 ? .35f : j==1 ? 1.15f : j==2 ? .75f : -.05f)+(Dice(30+n,j)-.5f)*.24f, sp=q==0 ? 1.7f : q==1 ? 1.15f : q==2 ? 2.1f : 1.25f;
                    var v=V(Cos(an)*sp,-.2f+.3f*Dice(32+n,j),Sin(an)*sp);
                    var p=L[0]+V(.05f,-.06f,.07f)+v*t+V(0,0,-3.2f*t*t);
                    float r=(.010f+.014f*Dice(34+n,j))*Mathf.Sqrt(1-x)*Mathf.Min(1,x*6);
                    var d=Unit(v+V(0,0,-6.4f*t)); var a=Unit(eyeX*Vector3.Dot(d,eyeX)+eyeY*Vector3.Dot(d,eyeY)); var b=Cross(eyeZ,a);
                    Disc(water,p,(r+.006f)*1.5f,r+.006f,a,b,WInk,0);
                    Disc(water,p,r*1.5f,r,a,b,j%2==1 ? Foam : Pale,.006f);
                }
            }
        }

        // ------------------------------------------------------------------ the shark: his body lies along his own leap
        static readonly float[] Along={0,.03f,.085f,.16f,.25f,.35f,.46f,.57f,.68f,.78f,.87f,.95f,1},
            Wide={.010f,.044f,.076f,.104f,.120f,.117f,.098f,.076f,.055f,.037f,.026f,.020f,.010f}, Tall={.006f,.022f,.046f,.078f,.108f,.118f,.104f,.080f,.057f,.038f,.026f,.022f,.014f};
        const int Stations=13;
        readonly Vector3[] spine=new Vector3[Stations+1], fwd=new Vector3[Stations], lat=new Vector3[Stations], top=new Vector3[Stations], lift=new Vector3[Stations+1];
        float size;
        float calm=1;                                                // how much his body swings
        void Shark(Lane path,float s0,float length,float deep,float roll,float rock=.12f)
        {
            size=length;
            for (int q=0;q<=Stations;q++)
            {
                float a=q<Stations ? Along[q] : 1.08f, s=s0-a*length, w=length*.055f*(.25f+1.9f*Mathf.Pow(a,1.4f))*calm;
                var u=path.Up(s); var d=Unit(path.At(s+.02f)-path.At(s-.02f)); var sd=Unit(Cross(u,d));
                spine[q]=path.At(s)+V(0,0,deep)+u*(Sin(f*.42f-a*5.2f)*w*.75f)+sd*(Sin(f*.42f-a*5.2f+1.2f)*w);
                lift[q]=u;
            }
            Frames(roll,rock);
        }
        void Frames(float roll,float rock)
        {
            for (int q=0;q<Stations;q++)
            {
                var d=Unit(spine[Mathf.Max(0,q-1)]-spine[q+1]); var sd=Unit(Cross(lift[q],d)); var u=Cross(d,sd);
                float r=roll+rock*Sin(f*.21f-Along[q]*2);
                fwd[q]=d; lat[q]=sd*Cos(r)+u*Sin(r); top[q]=u*Cos(r)-sd*Sin(r);
            }
        }
        Vector3 Section(float a,out Vector3 d,out Vector3 s,out Vector3 u)
        {
            int q=0; while (q<Stations-2 && a>=Along[q+1]) q++;
            float x=(a-Along[q])/(Along[q+1]-Along[q]);
            d=Unit(Vector3.LerpUnclamped(fwd[q],fwd[q+1],x)); s=Unit(Vector3.LerpUnclamped(lat[q],lat[q+1],x)); u=Unit(Vector3.LerpUnclamped(top[q],top[q+1],x));
            return Vector3.LerpUnclamped(spine[q],spine[q+1],x);
        }
        Vector3 Inside(float a,float s,float h) { var p=Section(a,out _,out var sd,out var u); return p+(sd*s+u*h)*(size*plump*(young ? 1+1.1f*Mathf.Exp(-a*a*110)*Ss(-.012f,.045f,a) : 1)); }
        Vector3 Skin(float a,float an,float k=1)
        {
            float sn=Sin(an);
            return Inside(a,Cos(an)*Interp(a,Along,Wide)*k,sn*Interp(a,Along,Tall)*k*(sn<0 ? .86f : 1));
        }
        void SharkBody()
        {
            const int n=32, m=17;
            for (int i=0;i<n;i++)
                for (int j=0;j<m;j++) grid[i*m+j]=Skin(.945f*Mathf.Pow(i/(n-1f),1.15f),j*Tau/(m-1));
            int first=water.Count;
            float turn=Vector3.Dot(GridNormal(n/2,0,n,m,true),grid[n/2*m]-grid[n/2*m+(m-1)/2])<0 ? -1 : 1;
            for (int i=0;i<n;i++)
            {
                float a=.945f*Mathf.Pow(i/(n-1f),1.15f), w=.0085f*(.35f+.65f*Pow(Sin(Mathf.Clamp01(a*1.1f+.05f)*Pi),.6f));
                for (int j=0;j<m;j++) water.Add(grid[i*m+j],GridNormal(i,j,n,m,true)*turn,WBlue,new Vector4(3,a,Mathf.Asin(Mathf.Clamp(Sin(j*Tau/(m-1)),-1,1)),0),w);
            }
            water.Sheet(first,n,m,false,true);

            float away=Vector3.Dot(lat[4],eye-spine[4])<0 ? 1 : -1;
            SharkFin(.30f,.43f,away*.085f,-.045f,away*.92f,-.42f,.36f,.30f,1+away);
            SharkFin(.88f,.985f,0,.004f,0,1,.40f,.34f,0);
            SharkFin(.88f,.985f,0,-.004f,0,-1,.27f,.22f,.9f);
            SharkFin(.33f,.52f,0,.080f,0,1,.28f,.22f,.4f);
            SharkFin(.69f,.76f,0,-.040f,0,-1,.08f,.09f,1,true);
            SharkFin(.74f,.80f,0,.030f,0,1,.07f,.07f,2,true);
            SharkFin(.30f,.43f,-away*.085f,-.045f,-away*.92f,-.42f,.38f,.32f,1-away);

            float Near(float x)=>away<0 ? x : Pi-x;                  // the flank we see: gills, mouth, eye
            for (int g=0;g<3;g++)
            {
                for (int i=0;i<9;i++) { float x=i/4f-1; line[i]=Skin(.232f+.027f*g+.014f*x*x,Near(.10f+x*(.44f-.05f*g)),1.03f); wide[i]=.0080f*Hump(i/8f); }
                Stroke(water,9,Ink,.008f);
            }
            for (int i=0;i<11;i++) { float x=i/10f; line[i]=Skin(.040f+.125f*x,Near(-.34f-.30f*Pow(Sin(x*Pi),.8f)+.30f*x*x),1.03f); wide[i]=.0058f*Hump(x,.5f); }
            Stroke(water,11,Ink,.008f);
            for (int pass=0;pass<2;pass++)
            {
                var pts=pass==0 ? EyeOut : EyeIn;
                int a=water.Count;
                for (int i=0;i<5;i++) { water.Add(Toward(Skin(pts[i].x,Near(pts[i].y),1.02f),pass==0 ? .012f : .016f),default,pass==0 ? Ink : Foam); if (i>1) water.Tri(a,a+i-1,a+i); }
            }
        }
        static readonly Vector2[] EyeOut={ new(.088f,.30f), new(.112f,.62f), new(.146f,.66f), new(.136f,.34f), new(.112f,.22f) }, EyeIn={ new(.098f,.32f), new(.116f,.52f), new(.138f,.56f), new(.130f,.34f), new(.114f,.27f) };

        /// <summary>Thick in the middle, thin at the rim, torn at the rear edge.</summary>
        void SharkFin(float a0,float a1,float s,float h,float outS,float outH,float span,float sweep,float ph,bool small=false)
        {
            int nu=small ? 9 : 24, nv=small ? 5 : 8;
            Section((a0+a1)*.5f,out var d,out var sd,out var u0);
            Vector3 o=Unit(sd*outS+u0*outH), nr=Unit(Cross(d,o)), r0=Inside(a0,s*.8f,h*.8f), r1=Inside(a1,s*.8f,h*.8f), rag=Unit(d-o*.25f);
            for (int i=0;i<nu;i++)
            {
                float u=i/(nu-1f), ch=Pow(1-u,.80f), tag=small ? 0 : .12f*Mathf.Pow(Frac(u*3.1f-f*.045f+ph),2.6f)*Pow(Sin(Mathf.Min(1,u*1.2f)*Pi),.6f);
                for (int j=0;j<nv;j++)
                {
                    float v=j/(nv-1f), flow=Sin(f*.42f-u*3-v*ch*1.6f+ph)*.070f*Mathf.Pow(u,1.2f)*(.5f+v*ch);
                    grid[i*nv+j]=r0+(r1-r0)*(v*ch)+(o*(span*(u-.16f*u*v*(1-u)))-d*(sweep*Mathf.Pow(u,1.45f)-.16f*v*Sin(u*Pi)*span*.25f)+nr*flow)*size-rag*(tag*span*size*Mathf.Pow(v,6));
                }
            }
            Blade(nu,nv,nr,r1-r0,small);
        }
        /// <summary>The fin whose sheet lies in grid, given a thickness, two faces and an outline.</summary>
        void Blade(int nu,int nv,Vector3 nr,Vector3 chord,bool small)
        {
            for (int face=1;face>=-1;face-=2)
            {
                int first=water.Count;
                for (int i=0;i<nu;i++)
                {
                    float u=i/(nu-1f);
                    for (int j=0;j<nv;j++)
                    {
                        float v=j/(nv-1f), th=(small ? .012f : .030f)*size*Pow(Sin(Mathf.Pow(v,.7f)*Pi),.8f)*Pow(1-u,.6f)+.0008f;
                        // Round the shade over the thickness: the sheet's own normal, leaning to the rim it is near.
                        var q=GridNormal(i,j,nu,nv,false); if (Vector3.Dot(q,nr)*face<0) q=-q;
                        water.Add(grid[i*nv+j]+nr*(th*face),Unit(q+Unit(chord)*((v-.5f)*.55f)),WBlue,new Vector4(small ? 7 : 4,u,v,0));
                    }
                }
                water.Sheet(first,nu,nv,false,false);
            }
            float k=small ? .6f : 1;
            for (int i=0;i<nu;i++) { line[i]=grid[i*nv+nv-1]; wide[i]=.0040f*k*Mathf.Clamp((1-i/(nu-1f))/.15f,.15f,1); }
            Stroke(water,nu,Ink,.001f);
            for (int i=0;i<nu;i++) { line[i]=grid[i*nv]; wide[i]=.0052f*k*(.5f+.5f*Hump(i/(nu-1f),.5f)); }
            Stroke(water,nu,Ink,.001f);
        }

        // ------------------------------------------------------------------ while she waits: only his fins above the floor, once round her
        const float Little=.74f;
        static readonly float[] PoolT={-.10f,.02f,.22f,.45f,.75f,1.06f}, PoolW={.004f,.10f,.19f,.17f,.10f,.006f};
        void Visit()
        {
            float up=Ss(224,236,f)*(1-Ss(330,343,f));
            if (up<.02f) return;
            float angle=Mathf.Lerp(112,-262,Mathf.Clamp01((f-226)/118))*Mathf.Deg2Rad, s0=Round.Length*(RoundFrom-angle)/(RoundFrom-RoundTo);
            Prowl(Round,s0,Little,up);
        }
        /// <summary>Only his fins above the floor. s0: his nose on the way, up: 0 sunk .. 1.</summary>
        void Prowl(Lane way,float s0,float length,float up)
        {
            Shark(way,s0,length,(-.115f-.41f*(1-up))*length,0);
            SharkFin(.26f,.60f,0,.078f,0,1,.40f,.25f,.4f);
            SharkFin(.86f,.99f,0,0,0,1,.27f,.16f,0);
            Wash(way,s0,length,up,1);
        }
        void Wash(Lane way,float s0,float length,float up,float broad)
        {
            const int N=32;                                          // the floor turns to water just around him
            for (int i=0;i<N;i++) { float a=Mathf.Lerp(-.10f,1.06f,i/(N-1f)); bed[i]=way.At(s0-a*length); bedW[i]=length*Interp(a,PoolT,PoolW)*Pow(up,.7f)*.80f*broad*(1+.04f*Sin(a*9-f*.7f)); }
            for (int ring=0;ring<4;ring++)
            {
                float e=ring==0 ? .026f : ring==1 ? .019f : ring==2 ? 0 : -.030f;
                for (int i=0;i<N;i++) { line[i]=bed[i]; wide[i]=Mathf.Max(0,bedW[i]+e*Mathf.Min(1,bedW[i]/.02f)); }
                Flat(water,N,ring==0 ? Ink : ring==1 ? Foam : ring==2 ? Mid : Deep,.004f+.002f*ring);
            }
            for (int j=0;j<5;j++)
            {
                float x=Frac(j/5f+f*.035f), from=2+x*20;
                for (int i=0;i<8;i++)
                {
                    float at=Mathf.Min(N-1.01f,from+i); int q=(int)at;
                    var p=Vector3.Lerp(bed[q],bed[q+1],at-q); var d=Unit(bed[q+1]-bed[q]); float w=Mathf.Lerp(bedW[q],bedW[q+1],at-q)*(j%2==1 ? .62f : -.55f);
                    line[i]=p+V(-d.y,d.x,0)*w; wide[i]=.0075f*Hump(i/7f)*up*Sin(x*Pi);
                }
                Flat(water,8,Pale,.013f);
            }
            for (int s=1;s>=-1;s-=2)                                 // two lines of foam that open behind him and break up
                for (int pass=0;pass<2;pass++)
                {
                    for (int i=0;i<24;i++)
                    {
                        float t=i/23f, at=s0-length*(.32f+1.15f*t), w=.0125f*up*Pow(1-t,.7f)*Mathf.Clamp01(.55f+.6f*Sin(t*15+s0*9+s)-.5f*t)*Mathf.Min(1,t*8);
                        var d=Unit(way.At(at-.02f)-way.At(at+.02f));
                        line[i]=way.At(at)+V(-d.y,d.x,0)*(s*length*(.17f+.17f*t)*broad); wide[i]=pass==0 ? w+.004f*Mathf.Min(1,w/.004f) : w;
                    }
                    Flat(water,24,pass==0 ? Ink : Foam,pass==0 ? .0045f : .0065f);
                }
            for (int fin=0;fin<2;fin++)                              // foam where the fins cut the surface
                for (int j=0;j<7;j++)
                {
                    float hh=fin==0 ? 1 : .6f, a=(fin==0 ? .36f : .93f)+(j-2.6f)*.042f*hh; var d=Unit(way.At(s0-a*length-.02f)-way.At(s0-a*length+.02f));
                    water.Ball(way.At(s0-a*length)+V(-d.y,d.x,0)*(j%2==1 ? .012f : -.012f)+V(0,0,.006f),(.020f-.0018f*j)*up*hh*(1+.2f*Sin(f*.9f+j*2)),V(1.2f,1.2f,.8f),.004f,.02f);
                }
        }
        readonly Vector3[] bed=new Vector3[32];
        readonly float[] bedW=new float[32];

        // ------------------------------------------------------------------ camera of the video
        // Middle of her hips over the dive, one point a frame, eased over eight half frames each way.
        static readonly Vector3[] Dive={
            new(-4.162f,5.675f,6.983f), new(-4.063f,5.586f,6.829f), new(-3.939f,5.473f,6.637f), new(-3.794f,5.341f,6.415f), new(-3.630f,5.191f,6.165f), new(-3.447f,5.022f,5.887f),
            new(-3.255f,4.844f,5.598f), new(-3.063f,4.665f,5.314f), new(-2.880f,4.492f,5.046f), new(-2.709f,4.330f,4.799f), new(-2.548f,4.176f,4.572f), new(-2.395f,4.029f,4.359f),
            new(-2.249f,3.888f,4.157f), new(-2.109f,3.754f,3.966f), new(-1.977f,3.628f,3.786f), new(-1.853f,3.508f,3.617f), new(-1.734f,3.395f,3.460f), new(-1.622f,3.288f,3.313f),
            new(-1.513f,3.186f,3.177f), new(-1.407f,3.086f,3.051f), new(-1.303f,2.989f,2.935f), new(-1.198f,2.893f,2.829f), new(-1.093f,2.797f,2.733f), new(-0.987f,2.701f,2.646f),
            new(-0.879f,2.605f,2.567f), new(-0.771f,2.509f,2.495f), new(-0.662f,2.413f,2.428f), new(-0.553f,2.319f,2.364f), new(-0.444f,2.225f,2.302f), new(-0.336f,2.134f,2.239f),
            new(-0.228f,2.045f,2.175f), new(-0.120f,1.958f,2.109f), new(-0.014f,1.873f,2.042f), new(0.091f,1.790f,1.971f), new(0.192f,1.709f,1.899f), new(0.291f,1.631f,1.826f),
            new(0.387f,1.553f,1.751f), new(0.478f,1.477f,1.675f), new(0.564f,1.403f,1.599f), new(0.642f,1.330f,1.523f), new(0.711f,1.259f,1.447f), new(0.771f,1.191f,1.374f),
            new(0.821f,1.126f,1.302f), new(0.862f,1.063f,1.229f), new(0.888f,0.999f,1.155f), new(0.898f,0.935f,1.077f), new(0.894f,0.874f,1.001f), new(0.878f,0.814f,0.932f),
            new(0.849f,0.753f,0.865f), new(0.812f,0.693f,0.800f), new(0.773f,0.639f,0.743f), new(0.733f,0.592f,0.694f), new(0.696f,0.552f,0.656f), new(0.666f,0.522f,0.630f) };
        const float Lens=28.8f, Room=1.24f;                          // Room: the shop shows a little more around her than the video did
        /// <summary>The shop camera while she is on show: starts at the floor for the shadow, picks her up in the sky, follows her down.</summary>
        internal void Shoot(Camera lens,Vector3 stand,string clip,float seconds)
        {
            float t=clip==Intro ? Mathf.Min(End,seconds*30) : End;
            float x=Mathf.Clamp(t,0,Dive.Length-1.001f); int i=(int)x;
            var h=Vector3.Lerp(Dive[i],Dive[i+1],x-i);
            float a=Ss(5,20,t), b=Ss(46,64,t), k=Ss(38,64,t);
            var fly=V(h.x*.86f+.13f*Ss(36,44,t),h.y*.8f,h.z-.32f);
            var look=Vector3.Lerp(Vector3.Lerp(V(-.25f,.2f,1.35f),fly,a),V(.06f,0,.88f),b)+V(0,0,.26f*Ss(10,18,t)*(1-Ss(34,44,t)));
            float dist=7.6f-1.7f*a-.5f*b+1.5f*Ss(12,22,t)*(1-Ss(47,62,t));
            if (t>50) { float o=Ss(50,58,t)*(1-Ss(66,88,t)), p=Ss(78,104,t); look.z+=.17f*o-.07f*p; dist+=.95f*(o-p); }
            float hit=t-Land;
            if (hit>=0 && hit<10) look.z-=.03f*Mathf.Exp(-hit*.4f)*Cos(hit*1.7f);
            var way=V(.20f,-1,.26f-.09f*k).normalized;
            // Turning her by hand turns only her, so the camera uses the way she faces at rest.
            var rest=Quaternion.Euler(0,Facing,0);
            float scale=root.lossyScale.y;
            var at=stand+rest*ToUnity(look+way*(dist*Room))*scale;
            lens.fieldOfView=Lens;
            lens.transform.SetPositionAndRotation(at,Quaternion.LookRotation(rest*ToUnity(-way),Vector3.up));
        }
    }
}
