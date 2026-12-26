using System.Collections.Generic;
using HijackHighway.Systems.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.UI
{
    /// <summary>
    /// Foxfire around Kitsune Striker in the menus, timed to his own clips (Tools/Blender/kitsune_select.py):
    /// the entrance (a flame fox runs round the stage, leaps and bursts into him, nine tails open as he rises) and
    /// the flame he tosses while idle, and his acts in the lobby: with the officer (KitsuneFlames.Decoy.cs), a fire to warm his hands (KitsuneFlames.Warm.cs) and lanterns (KitsuneFlames.Lanterns.cs). Shape for shape and colour for colour the drawing of the approved draft videos:
    /// faceted solids plus see-through flames, rebuilt from plain functions of clip time, so there is nothing to warm up.
    /// Shapes are laid out in the Blender space of the clips: metres, z up, he faces -y. Colours are linear.
    /// </summary>
    internal sealed partial class KitsuneFlames
    {
        internal const string Intro="Kitsune_SelectIntro", Foxfire="Kitsune_IdleFoxfire";
        // Clip times in seconds; the entrance has 8 frames of fox before the frame numbers used in Blender.
        const float Burst=38/30f, Land=45/30f, Rise=60/30f, Fan=69/30f, Snap=88/30f;
        const float Ignite=22/30f, Toss=50/30f, Catch=72/30f, Snuff=98/30f;
        const float Tau=Mathf.PI*2;

        static readonly Vector3 White=new(.86f,.97f,1), Cyan=new(.25f,.72f,1), Blue=new(.05f,.28f,.95f), Up=Vector3.forward; // z is up here
        /// <summary>0 white core, 1 blue tip.</summary>
        static Vector3 Heat(float x)
        {
            x=Mathf.Clamp01(x);
            return x<.4f ? Vector3.Lerp(White,Cyan,x/.4f) : Vector3.Lerp(Cyan,Blue,(x-.4f)/.6f);
        }

        sealed class Shape
        {
            readonly List<Vector3> v=new(1600);
            readonly List<Color> c=new(1600);
            readonly List<int> t=new(6000);
            internal readonly Mesh mesh=new() { name="Foxfire" };
            readonly MeshRenderer view;
            internal Shape(Transform root,string name,Material paint,int layer)
            {
                mesh.MarkDynamic();
                var node=new GameObject(name) { layer=layer };
                node.transform.SetParent(root,false);
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                view=node.AddComponent<MeshRenderer>();
                view.sharedMaterial=paint;
                view.shadowCastingMode=ShadowCastingMode.Off;
                view.receiveShadows=false;
                view.enabled=false;
            }
            internal int Count => v.Count;
            internal void Clear() { v.Clear(); c.Clear(); t.Clear(); }
            internal void Point(Vector3 p,float heat,float alpha=1) => Paint(p,Heat(heat),alpha);
            internal void Paint(Vector3 p,Vector3 tint,float alpha)
            {
                v.Add(new Vector3(-p.x,p.z,-p.y));
                c.Add(new Color(tint.x,tint.y,tint.z,Mathf.Clamp01(alpha)));
            }
            internal void Tri(int a,int b,int d) { t.Add(a); t.Add(b); t.Add(d); }
            internal void Quad(int a,int b,int d,int e) { Tri(a,b,d); Tri(a,d,e); }
            internal void Ring(Vector3 at,Vector3 side,Vector3 top,float w,float h,float heat,float alpha,int k,float phase=0)
            {
                for (int j=0;j<k;j++)
                {
                    float an=j*Tau/k+phase;
                    Point(at+side*(Mathf.Cos(an)*w)+top*(Mathf.Sin(an)*h),heat,alpha);
                }
            }
            /// <summary>Joins rings of k points that were added one after another from "first" and closes both ends.</summary>
            internal void Tube(int first,int rings,int k)
            {
                for (int i=0;i<rings-1;i++)
                    for (int j=0;j<k;j++) { int a=first+i*k, q=(j+1)%k; Quad(a+j,a+q,a+k+q,a+k+j); }
                Cap(first,k);
                Cap(first+(rings-1)*k,k);
            }
            void Cap(int first,int k) { for (int j=1;j<k-1;j++) Tri(first,first+j,first+j+1); }
            internal void Spike(Vector3 foot,Vector3 tip,float r,Vector3 side,Vector3 top,float h0,float h1,float alpha=1,int k=4)
            {
                int n=v.Count;
                Ring(foot,side,top,r,r,h0,alpha,k);
                Point(tip,h1,alpha);
                for (int j=0;j<k;j++) Tri(n+j,n+(j+1)%k,n+k);
                Cap(n,k);
            }
            /// <summary>One more pair of points of an upright ribbon.</summary>
            internal void Strip(Vector3 at,float half,float heat,float alpha,bool join)
            {
                int n=v.Count;
                Point(at+Up*half,heat,alpha);
                Point(at-Up*half,heat,alpha);
                if (join) Quad(n-2,n,n+1,n-1);
            }
            internal void Upload()
            {
                view.enabled=v.Count>0;
                if (v.Count==0) return;
                mesh.Clear();
                mesh.SetVertices(v);
                mesh.SetColors(c);
                mesh.SetTriangles(t,0,false);
                mesh.bounds=new Bounds(Vector3.up,Vector3.one*8);
            }
        }

        // ------------------------------------------------------------------ the fox's path: once round, then the leap
        static readonly Vector3[] Knots = {
            new(-.35f,.95f,0), new(.30f,.92f,0), new(.86f,.45f,0), new(.92f,-.20f,0), new(.45f,-.78f,0), new(-.25f,-.86f,0),
            new(-.85f,-.42f,0), new(-.95f,.22f,0), new(-.62f,.74f,0), new(-.18f,.72f,.10f), new(.02f,.38f,.55f), new(.02f,0,.74f), new(0,-.35f,.60f) };
        /// <summary>A smooth way through knots, by distance.</summary>
        sealed class Track
        {
            const int Steps=60;
            readonly Vector3[] path;
            readonly float[] arc;
            /// <summary>Distances: he lands (0 when he starts on the floor), leaps, and bursts.</summary>
            internal readonly float down, leap, total;
            internal Track(Vector3[] knots,float down,float leap,float end)
            {
                path=new Vector3[(knots.Length-1)*Steps];
                arc=new float[path.Length];
                for (int i=0;i<path.Length;i++)
                {
                    int k=i/Steps;
                    float t=(i%Steps)/(float)Steps;
                    Vector3 b=knots[k], c=knots[k+1], a=k>0 ? knots[k-1] : 2*b-c, d=k+2<knots.Length ? knots[k+2] : 2*c-b;
                    path[i]=.5f*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t*t*t);
                    if (i>0) arc[i]=arc[i-1]+(path[i]-path[i-1]).magnitude;
                }
                this.down=arc[Mathf.RoundToInt(down*Steps)];
                this.leap=arc[Mathf.RoundToInt(leap*Steps)];
                total=arc[Mathf.RoundToInt(end*Steps)];
            }
            internal Vector3 At(float s)
            {
                if (s<=0) return path[0]+(path[1]-path[0]).normalized*s;
                int a=0, b=arc.Length-1;
                while (b-a>1) { int m=(a+b)/2; if (arc[m]<=s) a=m; else b=m; }
                return Vector3.Lerp(path[a],path[b],(s-arc[a])/Mathf.Max(1e-5f,arc[b]-arc[a]));
            }
        }
        static readonly Track Stage=new(Knots,0,8+1/3f,11);
        Track track=Stage;                                         // the way of the fox that is drawn

        // Body stations: distance behind the nose, half width, half height, height of the centre.
        static readonly Vector4[] Body = {
            new(0,.013f,.013f,.325f), new(.05f,.0286f,.026f,.330f), new(.095f,.0468f,.0425f,.343f), new(.13f,.0864f,.0676f,.357f),
            new(.18f,.0812f,.0756f,.357f), new(.24f,.0713f,.0812f,.330f), new(.32f,.0868f,.092f,.287f), new(.42f,.0783f,.0805f,.275f),
            new(.50f,.0675f,.0696f,.275f), new(.58f,.0783f,.0816f,.275f), new(.64f,.0408f,.048f,.287f), new(.72f,.070f,.0672f,.303f),
            new(.83f,.123f,.111f,.325f), new(.95f,.117f,.108f,.350f), new(1.06f,.063f,.0588f,.377f), new(1.17f,.004f,.004f,.405f) };
        readonly Vector3[] at=new Vector3[Body.Length], along=new Vector3[Body.Length], across=new Vector3[Body.Length], over=new Vector3[Body.Length];

        /// <summary>One piece of the burst. The numbers are the very ones drawn in the draft video.</summary>
        readonly struct Piece
        {
            internal readonly Vector3 way; internal readonly float a, b, c, d;
            internal Piece(float x,float y,float z,float a,float b,float c,float d) { way=new Vector3(x,y,z); this.a=a; this.b=b; this.c=c; this.d=d; }
        }
        static readonly Piece[] Shards = {                        // way, speed, size, life, spin
            new(.003f,.737f,-.391f,2.276f,.055f,.699f,.033f), new(.861f,-.316f,-.169f,2.509f,.053f,.452f,2.795f), new(-.019f,.459f,-.560f,3.978f,.075f,.746f,1.352f),
            new(-.178f,-.962f,.315f,1.707f,.068f,.536f,5.760f), new(-.032f,.074f,-.647f,2.343f,.036f,.427f,4.346f), new(.795f,-.605f,.130f,4.090f,.045f,.457f,5.528f),
            new(.052f,-.997f,.200f,3.825f,.041f,.566f,3.189f), new(-.287f,.895f,.423f,1.778f,.060f,.479f,.943f), new(.714f,-.069f,.708f,3.370f,.074f,.605f,4.248f),
            new(.096f,-.895f,-.199f,2.807f,.041f,.737f,1.350f), new(-.355f,.289f,-.561f,3.587f,.044f,.688f,5.934f), new(-.592f,-.667f,-.212f,2.177f,.095f,.571f,1.134f),
            new(-.106f,-.173f,-.633f,2.729f,.062f,.446f,.239f), new(-.032f,.891f,-.212f,2.566f,.084f,.360f,2.337f), new(.130f,-.633f,-.461f,3.573f,.063f,.559f,5.481f),
            new(-.785f,-.589f,.305f,2.666f,.069f,.656f,5.710f), new(.448f,-.891f,.095f,3.859f,.088f,.405f,2.631f), new(.977f,.194f,.222f,3.979f,.068f,.640f,1.422f),
            new(.156f,-.918f,.442f,2.638f,.097f,.579f,2.136f), new(.066f,-.774f,.653f,4.541f,.069f,.558f,5.630f), new(-.623f,.701f,-.127f,4.235f,.062f,.719f,.432f),
            new(.789f,-.097f,.635f,2.353f,.087f,.621f,4.503f), new(.017f,-.781f,-.349f,2.209f,.038f,.435f,5.749f), new(-.589f,.188f,.779f,3.384f,.078f,.473f,6.037f),
            new(.995f,-.032f,.227f,2.152f,.039f,.515f,4.798f), new(-.523f,-.574f,.654f,4.340f,.087f,.701f,3.286f), new(-.588f,.729f,-.130f,1.661f,.051f,.449f,1.178f),
            new(.248f,-.366f,-.568f,2.098f,.079f,.358f,1.950f), new(.533f,.567f,.653f,3.574f,.075f,.427f,3.607f), new(.232f,.410f,.856f,4.162f,.038f,.485f,1.997f),
            new(-.770f,-.009f,.660f,2.541f,.091f,.669f,.811f), new(-.274f,.043f,-.619f,3.321f,.077f,.594f,.604f), new(.776f,-.094f,.649f,4.011f,.056f,.639f,5.446f),
            new(.222f,-.888f,.473f,3.552f,.049f,.575f,5.933f), new(-.062f,-.010f,-.648f,3.572f,.042f,.502f,.840f), new(-.244f,.970f,.136f,2.715f,.070f,.436f,1.554f),
            new(-.431f,-.333f,.821f,3.858f,.073f,.470f,.487f), new(.910f,.277f,-.097f,1.992f,.040f,.713f,1.691f), new(-.774f,.379f,-.256f,2.161f,.063f,.704f,2.357f),
            new(-.506f,.658f,.596f,3.929f,.089f,.620f,2.328f), new(.924f,-.226f,.396f,2.173f,.052f,.564f,4.700f), new(.214f,-.004f,.932f,3.999f,.077f,.638f,6.260f),
            new(.648f,.616f,.509f,2.785f,.077f,.424f,4.770f), new(.034f,.938f,.426f,2.735f,.062f,.363f,5.302f), new(.821f,.109f,-.299f,3.765f,.060f,.682f,5.774f),
            new(-.677f,-.659f,.411f,4.579f,.045f,.635f,5.183f) };
        static readonly Piece[] Puffs = {                         // way, size, life, spin, reach; the last seven cover him
            new(-.427f,.320f,.846f,.205f,.302f,3.611f,.585f), new(-.002f,-.907f,.421f,.218f,.445f,.425f,.605f), new(.188f,-.735f,-.652f,.284f,.369f,.357f,.997f),
            new(.127f,.271f,.954f,.241f,.315f,.784f,.275f), new(.024f,.839f,.544f,.302f,.376f,1.154f,.752f), new(-.489f,.511f,.707f,.257f,.411f,3.367f,.547f),
            new(.249f,.923f,.292f,.208f,.287f,6.152f,.956f), new(-.786f,.477f,.394f,.256f,.379f,5.746f,.280f), new(.270f,.958f,.092f,.221f,.372f,5.532f,.821f),
            new(-.705f,.071f,-.705f,.300f,.424f,4.620f,.476f), new(.782f,-.201f,-.591f,.310f,.403f,2.069f,.952f), new(-.183f,.208f,.961f,.316f,.398f,5.047f,.461f),
            new(-.338f,.922f,.189f,.314f,.364f,2.607f,.769f), new(-.790f,.561f,.249f,.217f,.392f,4.830f,.299f), new(.846f,-.059f,.530f,.251f,.358f,4.524f,.642f),
            new(.513f,-.652f,.559f,.263f,.484f,.249f,.590f), new(-.050f,-.543f,-.838f,.267f,.313f,1.228f,.909f), new(.500f,-.866f,.002f,.282f,.393f,5.068f,.599f),
            new(.865f,-.450f,.223f,.273f,.357f,3.506f,.547f), new(.485f,-.038f,-.874f,.288f,.381f,2.123f,.870f), new(-.021f,-.935f,.354f,.248f,.431f,.216f,.542f),
            new(.508f,-.701f,-.500f,.276f,.423f,3.665f,.565f), new(-.603f,.488f,-.631f,.246f,.500f,2.214f,.586f), new(-.697f,.707f,-.122f,.306f,.351f,1.676f,.913f),
            new(.714f,-.389f,-.583f,.303f,.335f,3.106f,.399f), new(.509f,.559f,-.655f,.252f,.444f,2.877f,.530f), new(-.500f,-2.000f,1.058f,.270f,.310f,-4.000f,.220f),
            new(.300f,-2.000f,.808f,.260f,.306f,2.400f,.220f), new(-1.400f,-2.000f,.192f,.240f,.328f,-11.200f,.220f), new(1.700f,-2.000f,.038f,.240f,.334f,13.600f,.220f),
            new(-.600f,-2.000f,-.346f,.280f,.312f,-4.800f,.220f), new(.600f,-2.000f,-.731f,.280f,.312f,4.800f,.220f), new(-.700f,-2.000f,-1.058f,.240f,.314f,-5.600f,.220f) };

        readonly Transform root, hips, head, hand, knuckle, left, leftKnuckle;
        readonly SkinnedMeshRenderer[] skins;
        readonly Material flame, solid, dim;
        readonly Shape flames, body, curtain;
        readonly List<Vector4> flown=new(64);                     // where the tossed flame was, w = when
        Vector3 view, thrown, crushed;
        string playing;
        internal bool Hidden { get; private set; }
        /// <summary>0-1: how far the camera should step back to keep the entrance in the picture.</summary>
        internal float Wide { get; private set; }

        internal static KitsuneFlames Create(GameObject actor,int layer)
        {
            Shader fire=Resources.Load<Shader>("VFX/FoxfireBody"), dusk=Resources.Load<Shader>("VFX/KitsuneFlame");
            var rig=actor.GetComponentInChildren<Animator>();
            return fire && fire.isSupported && dusk && dusk.isSupported && rig && rig.isHuman ? new KitsuneFlames(actor,rig,fire,dusk,layer) : null;
        }

        KitsuneFlames(GameObject actor,Animator rig,Shader fire,Shader dusk,int layer)
        {
            var node=new GameObject("Foxfire") { layer=layer };
            root=node.transform;
            root.SetParent(actor.transform,false);
            skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            hips=rig.GetBoneTransform(HumanBodyBones.Hips);
            head=rig.GetBoneTransform(HumanBodyBones.Head);
            hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
            knuckle=rig.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            left=rig.GetBoneTransform(HumanBodyBones.LeftHand);
            leftKnuckle=rig.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            // Order: stage, dimming curtain, runner, solid flames, see-through flames. The first four are in the opaque range.
            dim=new Material(dusk) { name="Foxfire dim", renderQueue=2400 };
            solid=new Material(fire) { name="Foxfire body", renderQueue=2402 };
            flame=new Material(fire) { name="Foxfire flame", renderQueue=3000 };
            flame.SetFloat("_Rim",0);
            flame.SetFloat("_ZWrite",0);
            flame.SetFloat("_Src",(float)BlendMode.SrcAlpha);
            flame.SetFloat("_Dst",(float)BlendMode.OneMinusSrcAlpha);
            foreach (var skin in skins)
                foreach (var paint in skin.sharedMaterials)
                    if (paint && paint.shader.name=="Highway/Showroom") paint.renderQueue=2401; // this stage's own copy
            curtain=new Shape(root,"Dim",dim,layer);
            body=new Shape(root,"Fox",solid,layer);
            flames=new Shape(root,"Flames",flame,layer);
        }

        internal void Dispose()
        {
            Object.Destroy(flames.mesh); Object.Destroy(body.mesh); Object.Destroy(curtain.mesh);
            Object.Destroy(flame); Object.Destroy(solid); Object.Destroy(dim);
            if (root) Object.Destroy(root.gameObject);
        }

        static float Ease(float a,float b,float x) { float t=Mathf.Clamp01((x-a)/(b-a)); return t*t*(3-2*t); }
        Vector3 Local(Vector3 world) { var p=root.InverseTransformPoint(world); return new Vector3(-p.x,-p.z,p.y); }
        Vector3 LocalWay(Vector3 world) { var p=root.InverseTransformDirection(world); return new Vector3(-p.x,-p.z,p.y); }

        // ------------------------------------------------------------------ sounds at the marks of each clip
        readonly struct Cue
        {
            internal readonly string clip, sound; internal readonly float at, gain, pitch;
            internal Cue(string clip,float at,string sound,float gain,float pitch=1) { this.clip=clip; this.at=at; this.sound=sound; this.gain=gain; this.pitch=pitch; }
        }
        static readonly Cue[] Cues = {
            new(Intro,0,"MenuRun",.60f), new(Intro,Burst,"MenuBurst",.85f), new(Intro,Rise,"MenuTails",.60f), new(Intro,Snap,"MenuSnap",.50f),
            new(Foxfire,Ignite,"Ignite",.40f), new(Foxfire,Toss,"Toss",.32f), new(Foxfire,Catch,"Ignite",.22f,1.2f), new(Foxfire,Snuff,"Snuff",.38f),
            new(Decoy,Ignite,"Ignite",.40f), new(Decoy,Toss,"Toss",.32f), new(Decoy,Catch,"Ignite",.22f,1.2f), new(Decoy,Vanish-.05f,"MenuBurst",.45f),
            new(Decoy,Slip,"MenuRun",.42f), new(Decoy,Return-.05f,"MenuBurst",.40f,1.15f), new(Decoy,Click,"MenuSnap",.50f), new(Decoy,Lit,"Ignite",.48f,.9f),
            new(Decoy,8.32f,"Yip",.22f,1.10f), new(Decoy,8.50f,"Yip",.22f,1.22f), new(Decoy,8.74f,"Yip",.20f,1.05f),
            new(Warmth,Chill.Gust,"Miss",.16f,.62f), new(Warmth,Chill.Blow,"Miss",.18f,.80f), new(Warmth,Chill.Lit,"Ignite",.40f), new(Warmth,Chill.Itch,"Toss",.26f,1.3f), new(Warmth,Chill.Itch+.26f,"Yip",.22f,1.32f),
            new(Warmth,Chill.Leap,"Toss",.28f,1.1f), new(Warmth,Chill.Down,"Ignite",.20f,1.35f), new(Warmth,Chill.Down+.62f,"Yip",.22f,1.24f), new(Warmth,Chill.Asleep-.05f,"Yip",.12f,.92f), new(Warmth,Chill.Out+.05f,"Snuff",.26f,1.1f),
            new(Lanterns,Lamp.Light,"Ignite",.38f), new(Lanterns,Lamp.Rise,"Toss",.26f,1.05f), new(Lanterns,Lamp.Rise+Lamp.Next*2,"Toss",.20f,1.22f),
            new(Lanterns,Lamp.Touch1,"Ignite",.30f,1.18f), new(Lanterns,Lamp.Touch2,"Ignite",.30f,1.30f), new(Lanterns,Lamp.Touch3,"Ignite",.30f,1.42f), new(Lanterns,Lamp.Touch4,"Ignite",.30f,1.55f), new(Lanterns,Lamp.Touch4+.16f,"Yip",.18f,1.30f),
            new(Lanterns,Lamp.Call,"Toss",.18f,.85f), new(Lanterns,Lamp.Blow-.02f,"MenuRun",.34f,1.12f), new(Lanterns,Lamp.Blow,"Miss",.24f,.74f), new(Lanterns,Lamp.Blow+.10f,"Snuff",.36f,.90f), new(Lanterns,Lamp.Blow+.24f,"Snuff",.20f,1.20f),
            new("Kitsune_IdleMask",32/30f,"Tug",.22f), new("Kitsune_IdleMask",41/30f,"Tug",.26f,1.12f),
            new("Kitsune_IdlePuppets",30/30f,"Yip",.26f,.92f), new("Kitsune_IdlePuppets",38/30f,"Yip",.24f,.98f),
            new("Kitsune_IdlePuppets",63/30f,"Yip",.24f,1.24f), new("Kitsune_IdlePuppets",71/30f,"Yip",.24f,1.30f),
            new("Kitsune_IdlePuppets",88/30f,"Yip",.28f,1.06f), new("Kitsune_IdlePuppets",98/30f,"Yip",.28f,1.18f) };
        string heardClip;
        float heard=-1;
        void Listen(string clip,float t)
        {
            if (clip!=heardClip || t<heard) { heardClip=clip; heard=-1; }
            if (clip!=null && root.gameObject.activeInHierarchy)
                foreach (var cue in Cues)
                    if (cue.clip==clip && cue.at>heard && cue.at<=t) AudioService.Fox(cue.sound,cue.gain,cue.pitch);
            heard=t;
        }

        /// <summary>Call after the pose of this frame is set. clip is null while only the idle plays.</summary>
        internal void Tick(string clip,float t,Transform camera)
        {
            Listen(clip,t);
            bool entrance=clip==Intro, juggling=clip==Foxfire;
            bool fooling=clip==Decoy, warming=clip==Warmth, lit=clip==Lanterns;
            Hidden=entrance && t<Burst || fooling && Vanished(t);
            foreach (var skin in skins) if (skin && skin.enabled==Hidden) skin.enabled=!Hidden;
            Wide=entrance ? 1-Ease(Snap+.05f,Snap+.85f,t) : 0;
            if (!entrance && !juggling && !fooling && !warming && !lit && playing==null) return;
            playing=entrance || juggling || fooling || warming || lit ? clip : null;           // one more pass after a clip to clear the meshes
            curtain.Clear(); body.Clear(); flames.Clear();
            if (playing!=null)
            {
                view=LocalWay(camera.forward);
                if (entrance) Entrance(t);
                else if (fooling) Fool(t);
                else if (warming) Warm(t);
                else if (lit) Feast(t);
                else Juggle(t,Snuff);
            }
            curtain.Upload(); body.Upload(); flames.Upload();
        }

        void Entrance(float t)
        {
            float dark=.965f*Ease(0,.22f,t)*(1-Ease(Rise+.15f,Snap+.15f,t));
            if (dark>.003f)
            {
                // Clip-space corners: undo the axis change made in Paint.
                foreach (var corner in Corners) curtain.Paint(corner,Night,dark);
                curtain.Quad(0,1,2,3);
            }
            track=Stage;
            float s=Travelled(t);
            Trail(s,t,1-Ease(Burst,Burst+.35f,t),Mathf.Max(0,t-Burst)*2); Shatter(t-Burst,Middle,1); Impact(t,t-Land,new Vector3(0,-.05f,.012f)); Swirl(t); Sign(t-Snap);    // see-through, back to front as in the draft
            if (t<Burst+.02f) Fox(s,t,Ease(0,.16f,t));
            Smoke(t,t-(Burst-.07f),Middle,0,1);
            Tails(t);
        }
        static readonly Vector3[] Corners={ new(1,0,-1), new(-1,0,-1), new(-1,0,1), new(1,0,1) };
        static readonly Vector3 Night=new(.017f,.019f,.064f);

        // ------------------------------------------------------------------ the fox
        void Frame(float s,out Vector3 p,out Vector3 fwd,out Vector3 side,out Vector3 top)
        {
            p=track.At(s);
            fwd=(track.At(s+.03f)-track.At(s-.03f)).normalized;
            side=Vector3.Cross(fwd,Up).normalized;
            top=Vector3.Cross(side,fwd);
        }
        float Travelled(float t) { float x=Mathf.Clamp01(t/Burst); return Stage.total*(.82f*x+.18f*x*x); }

        void Fox(float s,float t,float grow)
        {
            float air=Ease(track.leap-.10f,track.leap+.35f,s), stride=s/.92f*Tau;
            if (track.down>0) air=Mathf.Max(air,1-Ease(track.down-.15f,track.down+.20f,s));
            int first=body.Count;
            for (int i=0;i<Body.Length;i++)
            {
                float u=Body[i].x, tail=Mathf.Clamp01((u-.62f)/.55f);
                Frame(s-u,out var c,out along[i],out across[i],out over[i]);
                c.z+=Body[i].w+.030f*Mathf.Sin(stride-u*5.5f)*(1-air)+.035f*tail*Mathf.Sin(stride*.5f)+air*(.05f-.10f*tail);
                at[i]=c+across[i]*(.07f*tail*Mathf.Sin(t*17-u*5));
                body.Ring(at[i],across[i],over[i],Body[i].y*grow,Body[i].z*grow,u<.62f ? .12f+.28f*(u/.62f) : .25f+.85f*tail,1,6);
            }
            body.Tube(first,Body.Length,6);
            for (int i=10;i<15;i++)                               // flame licks along the tail
            {
                float lick=.6f+.4f*Mathf.Sin(t*38+(i-10)*2.1f);
                var b=at[i]+over[i]*(Body[i].z*.8f);
                body.Spike(b,b+over[i]*(.045f+.05f*lick)-along[i]*(.07f+.05f*lick),.026f,across[i],along[i],.35f,1);
            }
            for (int sg=-1;sg<=1;sg+=2)
            {
                var ear=at[4]+across[4]*(sg*.036f)+over[4]*.036f;
                body.Spike(ear,ear+over[4]*.115f+across[4]*(sg*.026f)-along[4]*.035f,.027f,across[4],along[4],.25f,.8f);
                var cheek=at[3]+across[3]*(sg*.045f)-over[3]*.015f;
                body.Spike(cheek,cheek+across[3]*(sg*.055f)-along[3]*.075f-over[3]*.02f,.024f,over[3],along[3],.2f,.6f);
                for (int hind=0;hind<2;hind++)
                {
                    int k=hind==1 ? 9 : 6;
                    float q=stride+hind*2.3f+sg*.38f;
                    var hip=at[k]+across[k]*(sg*.040f)-over[k]*.035f;
                    float swing=(.15f*Mathf.Cos(q)+.02f)*(1-air)+air*(hind==1 ? -.18f : .18f);
                    float lift=Mathf.Max(0,-Mathf.Sin(q))*.10f*(1-air);
                    var foot=track.At(s-Body[k].x)+across[k]*(sg*.040f)+along[k]*swing+Up*(.018f+lift);
                    foot=Vector3.Lerp(foot,at[k]+across[k]*(sg*.04f)+along[k]*swing-over[k]*.13f,air);
                    const float bone=.148f;
                    var d=foot-hip;
                    float len=Mathf.Min(d.magnitude,bone*2-.002f);
                    d.Normalize();
                    foot=hip+d*len;
                    var bend=hind==1 ? along[k] : -along[k];     // elbow back, stifle forward
                    bend=(bend-d*Vector3.Dot(bend,d)).normalized;
                    var knee=hip+d*(len*.5f)+bend*Mathf.Sqrt(Mathf.Max(0,bone*bone-len*len*.25f));
                    int leg=body.Count;
                    body.Ring(hip,across[k],along[k],.046f*grow,.058f*grow,.3f,1,4);
                    body.Ring(knee,across[k],along[k],.027f*grow,.031f*grow,.5f,1,4);
                    body.Ring(foot,across[k],along[k],.020f*grow,.022f*grow,.8f,1,4);
                    body.Ring(foot+along[k]*.035f,across[k],over[k],.012f*grow,.012f*grow,.9f,1,4);
                    body.Tube(leg,4,4);
                }
            }
        }

        /// <summary>Three ribbons left on the fox's path; they burn out after the burst.</summary>
        void Trail(float s,float t,float fade,float gone)
        {
            if (fade<=0) return;
            const int n=46;
            for (int r=0;r<3;r++)
            {
                float z=r==0 ? .29f : r==1 ? .11f : .43f, wide=r==0 ? .085f : r==1 ? .045f : .035f, cold=r==0 ? .25f : r==1 ? .5f : .6f;
                bool join=false;
                for (int i=0;i<n;i++)
                {
                    float back=.75f+2.35f*i/(n-1)+gone, d=s-back, b=Mathf.Clamp01((back-.75f)/2.35f);
                    if (d<=0) break;
                    Frame(d,out var p,out _,out var side,out _);
                    p+=Up*(z+.035f*Mathf.Sin(d*9+t*14+z*20)+.10f*b)+side*(.03f*Mathf.Cos(d*7-t*11+z*9));
                    float w=wide*Mathf.Pow(1-b,.8f)*(1+.25f*Mathf.Sin(d*23+t*25))*Ease(-.01f,.16f,b)*Ease(0,.5f,d);
                    flames.Strip(p,w,cold+.75f*b,.75f*(1-b)*fade,join);
                    join=true;
                }
            }
        }

        // ------------------------------------------------------------------ he takes the fox's place
        static readonly Vector3 Middle=new(0,-.02f,1.02f);
        static readonly float[] TongueAt={0,.10f,.28f,.50f,.72f,.88f,1}, TongueWide={.30f,.78f,1,.74f,.40f,.17f,.01f};
        static readonly float[] HeatAt={0,.30f,.62f,1}, TongueHeat={0,.10f,.48f,1};
        /// <summary>Tongues of fire shoot up where the fox was, wind round him, thin out and tear off upward.</summary>
        void Smoke(float t,float a,Vector3 middle,int first,float size)
        {
            if (a<0) return;
            float open=Mathf.Min(1,a/.07f), go=1-Mathf.Exp(-a*7);
            for (int i=first;i<Puffs.Length;i++)
            {
                var q=Puffs[i];
                float life=q.b*1.25f, x=a/life;
                if (x>=1) continue;
                bool cover=i>=Puffs.Length-7;                      // these stand in front of him while he appears
                var p=middle+Vector3.Scale(q.way,new Vector3(.20f,.16f,.52f))*open+Vector3.Scale(q.way,new Vector3(.34f,.24f,.20f))*(go*q.d);
                float r=size*q.a*(cover ? .62f : .56f)*Mathf.Min(1,.35f+a/.07f)*(1-Mathf.Pow(x,1.6f));
                float height=size*q.a*(2.75f+.9f*Mathf.Sin(q.c*3))*Mathf.Min(1,.25f+a/.10f)*(1-.35f*x);
                p.z+=.55f*a*a+.16f*a-height*.42f;
                Tongue(p,r,height,q.c,t,x);
            }
        }
        /// <summary>One curling flame: round and white at the foot, winding to a thin blue tip; it lifts off the ground as it dies.</summary>
        void Tongue(Vector3 foot,float r,float height,float seed,float t,float cold)
        {
            if (r<.004f) return;
            const int n=11, sides=8;
            float turn=seed+t*5, wave=t*15+seed*2;
            int first=body.Count;
            Vector3 last=default;
            for (int k=0;k<n;k++)
            {
                float w=k/(n-1f), bend=height*.17f*w*(.35f+.65f*w);
                var p=foot+new Vector3(Mathf.Sin(w*5.2f-wave)*bend+Mathf.Cos(turn)*height*.12f*w*w,Mathf.Cos(w*4.1f-wave*.8f)*bend*.6f+Mathf.Sin(turn)*height*.12f*w*w,w*height);
                var way=k==0 ? Up : (p-last).normalized;
                last=p;
                var side=Vector3.Cross(way,Vector3.up).normalized;
                float wide=r*Along(TongueAt,TongueWide,w)*(1+.12f*Mathf.Sin(w*9-wave*1.3f));
                body.Ring(p,side,Vector3.Cross(side,way),wide,wide*.8f,Along(HeatAt,TongueHeat,w)+.55f*cold,1,sides,turn*.5f);
            }
            body.Tube(first,n,sides);
        }
        /// <summary>Splinters: fast out, then they hang and rise.</summary>
        void Shatter(float a,Vector3 middle,int step,float size=1)
        {
            if (a<-.02f || a>=.8f) return;
            a=Mathf.Max(0,a);
            for (int i=0;i<Shards.Length;i+=step)
            {
                var q=Shards[i];
                float x=a/q.c;
                if (x>=1) continue;
                var p=middle+q.way*(size*q.a*(1-Mathf.Exp(-a*7))/7*1.15f)+Up*(.45f*a*a);
                float r=size*q.b*Mathf.Pow(1-x,.7f);
                var side=Vector3.Cross(q.way,new Vector3(Mathf.Cos(q.d+a*6),Mathf.Sin(q.d+a*6),.3f)).normalized;
                flames.Spike(p,p+q.way*(r*(2.6f+3*Mathf.Exp(-a*12))),r*.5f,side,Vector3.Cross(q.way,side),.05f+.6f*x,.5f+.5f*x,1-x*x,3);
            }
        }

        /// <summary>A jagged ring on the floor when he lands.</summary>
        void Impact(float t,float since,Vector3 middle,float size=1)
        {
            float x=since/.55f;
            if (x<0 || x>=1) return;
            const int n=40;
            float r1=size*(.22f+.72f*(1-Mathf.Pow(1-x,3))), r0=r1-size*.16f*(1-x), alpha=.9f*(1-x);
            int first=flames.Count;
            for (int i=0;i<n;i++)
            {
                float an=i*Tau/n;
                var d=new Vector3(Mathf.Cos(an),Mathf.Sin(an),0);
                flames.Point(middle+d*r0,.7f,alpha);
                flames.Point(middle+d*(r1*(i%2==1 ? 1.05f : .95f)),.15f,alpha);
                int a=first+i*2, b=first+(i+1)%n*2;
                flames.Quad(a,b,b+1,a+1);
            }
            for (int i=0;i<12;i++)
            {
                float an=i*Tau/12+.3f;
                var d=new Vector3(Mathf.Cos(an),Mathf.Sin(an),0);
                var p=middle+d*(r1*.92f);
                Tongue(p,size*.042f*(1-x),size*.30f*(1-x)*(.75f+.25f*Mathf.Sin(i*2.7f)),i*1.7f,t,x*.8f);
            }
        }

        // ------------------------------------------------------------------ the rise
        /// <summary>Two ribbons wind up round him as he turns.</summary>
        void Swirl(float t)
        {
            float a=(t-Rise-.06f)/.75f;
            if (a<=0 || a>=1) return;
            const int n=40;
            for (int k=0;k<2;k++)
            {
                bool join=false;
                for (int i=0;i<n;i++)
                {
                    float w=i/(n-1f), u=a*1.55f-.1f*k-w*.62f;
                    if (u<=0 || u>=1.05f) { join=false; continue; }
                    float th=u*8.2f+k*Mathf.PI-1.2f, r=.50f+.12f*Mathf.Sin(u*3);
                    var p=new Vector3(.08f+r*Mathf.Cos(th),-.06f+r*Mathf.Sin(th),.10f+1.45f*Mathf.Pow(u,1.1f));
                    float half=(.075f-.02f*k)*Mathf.Pow(Mathf.Max(0,Mathf.Sin(w*Mathf.PI)),.7f)*(1-a*a*a)*Ease(0,.1f,u);
                    flames.Strip(p,half,.1f+.85f*w,.9f*Mathf.Pow(1-w,.6f)*(1-a*a*a*a),join);
                    join=true;
                }
            }
        }

        static float Along(float[] x,float[] y,float w)
        {
            for (int i=1;i<x.Length;i++) if (w<=x[i]) return Mathf.Lerp(y[i-1],y[i],Mathf.InverseLerp(x[i-1],x[i],w));
            return y[^1];
        }
        static readonly float[] TailAt={0,.2f,.5f,.72f,.88f,1}, TailWide={.012f,.022f,.060f,.092f,.066f,.003f};
        static readonly float[] TintAt={0,.55f,.74f,.84f,1}, TailTint={1,.72f,.5f,.08f,0};
        const int Joints=13;
        readonly Vector3[] spine=new Vector3[Joints];
        /// <summary>Nine tails fan out behind him as he rises, sway, then burn off from the root.</summary>
        void Tails(float t)
        {
            float a=t-Fan;
            if (a<0 || a>1.35f) return;
            var foot=Local(hips.position)+new Vector3(0,.05f,0);
            for (int i=0;i<9;i++)
            {
                float lag=Mathf.Abs(i-4)*.018f, g=Ease(0,.34f,a-lag), burnt=Ease(.78f,1.30f,a-lag*.6f);
                g*=1+.10f*Mathf.Sin(Mathf.Clamp01((a-lag)/.5f)*Mathf.PI);
                if (g<=.01f || burnt>=1) continue;
                float fan=(i-4)/4f, len=(1.12f-.16f*Mathf.Abs(fan))*g, x=0, z=0;
                for (int k=0;k<Joints;k++)
                {
                    float w=k/(Joints-1f);
                    float curl=74*Mathf.Deg2Rad*fan*(.35f+.65f*w)+.62f*Mathf.Sin(w*4.2f-t*5.2f+i*.7f)*w-.35f*fan*Mathf.Pow(w,2.2f);
                    x+=Mathf.Sin(curl)*len/Joints;
                    z+=Mathf.Cos(curl)*len/Joints;
                    spine[k]=foot+new Vector3(x,.10f+.16f*Mathf.Sin(w*Mathf.PI*.6f)+.02f*(i%2),z);
                }
                int first=body.Count;
                for (int k=0;k<Joints;k++)
                {
                    float w=k/(Joints-1f);
                    var way=(spine[Mathf.Min(k+1,Joints-1)]-spine[Mathf.Max(k-1,0)]).normalized;
                    var side=Vector3.Cross(way,Vector3.up).normalized;   // Vector3.up is y: away from the camera
                    float wide=Along(TailAt,TailWide,w)*(.35f+.65f*g)*Ease(burnt*1.4f-.4f,burnt*1.4f,w+1e-4f);
                    body.Ring(spine[k],side,Vector3.Cross(side,way),wide,wide*.6f,Along(TintAt,TailTint,w),1,5);
                }
                body.Tube(first,Joints,5);
            }
        }

        // Mask eyes in the head bone's space, relative to the head joint (metres, picked on the model in Blender).
        static readonly Vector3[] Eyes={ new(.095f,.211f,.176f), new(.151f,.214f,.124f) };
        /// <summary>Nine splinters from the snapping fingers and a four-point star on each eye of the mask.</summary>
        void Sign(float a)
        {
            if (a<0 || a>=.45f) return;
            if (a<.4f)
            {
                float x=a/.4f;
                var tip=Local(knuckle ? knuckle.position : hand.position);
                for (int i=0;i<9;i++)
                {
                    float an=i*Tau/9;
                    var d=new Vector3(Mathf.Cos(an),-.35f,Mathf.Sin(an));
                    var p=tip+d*(.07f+.22f*(1-Mathf.Pow(1-x,3)));
                    flames.Spike(p,p+d*(.10f*(1-x)),.020f*(1-x),Vector3.up,Vector3.Cross(d,Vector3.up),0,.6f,1-x,3);
                }
            }
            float s=Mathf.Pow(Mathf.Sin(a/.45f*Mathf.PI),.7f);
            for (int i=0;i<2;i++)
            {
                // Bone axes keep their Blender layout up to the mirrored x of the FBX import.
                var p=Local(head.TransformPoint(new Vector3(-Eyes[i].x,Eyes[i].y,Eyes[i].z)))-view*.06f;
                for (int j=0;j<4;j++)
                {
                    float an=j*Mathf.PI*.5f+.25f;
                    Vector3 d=new(Mathf.Cos(an),0,Mathf.Sin(an)), q=new(-d.z,0,d.x);
                    int n=flames.Count;
                    flames.Point(p+q*(.010f*s),0);
                    flames.Point(p-q*(.010f*s),0);
                    flames.Point(p+d*((i==0 ? .105f : .07f)*s*(j%2==1 ? 1 : 1.5f)),.4f);
                    flames.Tri(n,n+1,n+2);
                }
            }
        }

        // ------------------------------------------------------------------ idle: the flame on his palm
        Vector3 Palm() => Local(knuckle ? (hand.position+knuckle.position)*.5f : hand.position)+Up*.035f;
        static readonly float[] CoreAt={0,.35f,1}, CoreTint={.75f,.12f,.85f}, LickAt={0,.18f,.4f,.7f,1}, LickWide={.45f,1,.92f,.45f,.02f};
        void Juggle(float t,float snuff)
        {
            var p=Palm();
            if (t<Toss) thrown=p;
            else if (t<Catch)
            {
                float x=(t-Toss)/(Catch-Toss);
                p=Vector3.Lerp(thrown,p,x)+Up*(1.6f*x*(1-x));
            }
            if (t<Ignite) { flown.Clear(); return; }
            if (t<snuff)
            {
                crushed=p;
                if (flown.Count>0 && flown[^1].w>=t) flown.Clear();
                flown.Add(new Vector4(p.x,p.y,p.z,t));
                while (flown.Count>1 && flown[1].w<=t-.05f) flown.RemoveAt(0);
                var lean=(p-(Vector3)flown[0])/Mathf.Max(.05f,t-flown[0].w)*-.035f;   // it trails behind its flight
                float g=Ease(Ignite,Ignite+.18f,t)*(1-.75f*Ease(snuff-.12f,snuff,t));
                g*=1+.35f*Mathf.Sin(Mathf.Min(1,(t-Ignite)/.3f)*Mathf.PI);
                Lick(p,lean,g,t,0,.050f,.21f,0,0,13);
                Lick(p,lean,g,t,1,.034f,.14f,.034f,.01f,17);
                Lick(p,lean,g,t,2,.030f,.12f,-.036f,.012f,15);
                Lick(p,lean,g,t,3,.026f,.10f,.006f,-.034f,19);
                return;
            }
            float a=(t-snuff)/.4f;
            if (a>=1) return;
            for (int i=0;i<10;i++)                                // crushed: sparks fly out
            {
                float an=i*.628f;
                var d=new Vector3(Mathf.Cos(an),-.3f,Mathf.Sin(an)+.4f);
                var q=crushed+d*(.20f*(1-Mathf.Pow(1-a,3)))+Up*(.1f*a);
                body.Spike(q,q+d*(.06f*(1-a)),.013f*(1-a),Vector3.up,Vector3.Cross(d,Vector3.up),.2f+.5f*a,1,1,3);
            }
        }
        void Lick(Vector3 p,Vector3 lean,float g,float t,int i,float r,float h,float x,float y,float speed)
        {
            const int n=7;
            float flicker=1+.18f*Mathf.Sin(t*speed+i*2);
            var way=new Vector3(x*.3f+.03f*Mathf.Sin(t*speed*.8f+i),y*.3f,h*flicker*g)+lean;
            int first=body.Count;
            for (int k=0;k<n;k++)
            {
                float w=k/(n-1f), wide=r*g*Along(LickAt,LickWide,w);
                body.Ring(p+way*w+new Vector3(x,y,0)*g,Vector3.right,Vector3.up,wide,wide,i==0 ? Along(CoreAt,CoreTint,w) : .35f+.65f*w,1,6,t*3+i);
            }
            body.Tube(first,n,6);
        }
    }
}