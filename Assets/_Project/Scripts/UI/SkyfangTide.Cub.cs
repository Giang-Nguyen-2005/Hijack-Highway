using UnityEngine;

namespace HijackHighway.UI
{
    /// <summary>
    /// The water of Skyfang_LobbyCub: a shark cub swims up to her, spits water in her face, hides from her look,
    /// jumps up for a high five and leaps away. Same space and seconds as SkyfangTide.Lobby.cs.
    /// </summary>
    internal sealed partial class SkyfangTide
    {
        internal const string Cub="Skyfang_LobbyCub";
        const float Small=1.02f, Chubby=1.42f, Spit=3.06f, SpitEnds=3.40f, Clap=6.85f, Off=7.55f, Back=8.07f, Air=.36f;
        static readonly Vector3 Nest=new(.76f,-.56f,0), Splash=new(1.50f,-.64f,0), Face=new(.13f,-.11f,1.50f), Palm=new(.50f,-.60f,1.25f);
        static readonly Lane Coming=Way(120,x => V(3.3f-2.72f*x,-.86f+.34f*Ss(.3f,1,x)+.07f*Sin(x*15),0), _ => V(0,0,1)),
            Leaving=Way(140,x => { float a=(-.7f+2.5f*x)*Pi, u=Mathf.Clamp(a/Pi,-.3f,1.3f); return V(1.12f-.38f*Cos(a),-.52f-.12f*u,-.05f+.60f*Sin(a)); }, x => { float a=(-.7f+2.5f*x)*Pi; return Unit(V(-Cos(a)/.38f,0,Sin(a)/.60f)); });

        /// <summary>Seconds, sound, gain, pitch.</summary>
        static readonly (float at,string sound,float gain,float pitch)[] CubCues={
            (.40f,"MenuSwim",.5f,1.3f), (1.84f,"MenuSplash",.6f,1.35f), (Spit,"MenuSwoop",.6f,1.5f), (Spit+.08f,"MenuSplash",.7f,1.5f),
            (Clap-Air+.08f,"MenuSplash",.45f,1.5f), (Clap,"MenuSnap",1,.9f), (Clap+Air-.06f,"MenuSplash",.5f,1.4f), (Off-.02f,"MenuSwoop",.5f,1.3f), (Back,"MenuSplash",.7f,1.25f) };

        // What he does: how much of him is above the water, how far his head and his body lean from upright (degrees), where he looks (degrees, 180 is her side of the picture),
        // how far his mouth is open, how closed his eyes are (above 1 they laugh).
        static readonly float[] RiseT={1.78f,1.98f,2.12f,2.28f,2.72f,2.98f,3.08f,3.24f,3.60f,4.50f,4.82f,5.72f,6.00f,6.24f,Clap-Air-.10f,Clap-Air,Clap+Air,7.30f,7.38f,7.53f},
            RiseV={-.25f,.70f,.57f,.62f,.60f,.54f,.66f,.62f,.60f,.58f,.25f,.25f,.44f,.58f,.40f,.52f,.52f,.60f,.58f,-.30f};
        static readonly float[] NodT={1.80f,2.00f,2.25f,2.72f,2.96f,3.07f,3.45f,3.62f,4.50f,4.82f,5.70f,6.02f,6.40f,Clap,7.12f,7.32f,7.50f}, NodV={0,28,46,44,2,58,56,24,30,62,60,44,14,2,24,40,8};
        static readonly float[] BendV={0,4,8,8,-6,10,10,4,6,10,10,8,-12,-10,2,6,0};
        static readonly float[] GazeT={1.80f,2.05f,2.40f,2.90f,3.05f,3.50f,3.75f,4.50f,4.85f,5.72f,6.27f,7.25f,7.42f}, GazeV={250,250,190,176,168,168,212,212,196,196,212,212,200};
        static readonly float[] GapeT={1.90f,2.04f,2.20f,2.70f,2.94f,3.02f,3.06f,3.40f,3.50f,3.62f,4.46f,4.60f,Clap+.06f,Clap+.16f,7.30f,7.40f}, GapeV={0,.50f,.12f,.10f,.62f,.20f,.22f,.20f,.08f,.60f,.50f,.05f,.08f,.60f,.50f,.05f};
        static readonly float[] LidT={2.44f,2.50f,2.56f,2.96f,3.04f,3.40f,3.54f,3.60f,4.44f,4.50f,5.02f,5.08f,5.14f,5.20f,5.26f,Clap-.06f,Clap,7.28f,7.36f}, LidV={0,1,0,0,.55f,.55f,0,2,2,0,0,1,0,1,0,0,2,2,0};

        void CubWater(float t)
        {
            plump=1.15f;
            float up=Ss(.35f,.60f,t)*(1-Ss(1.42f,1.70f,t));
            if (up>.02f) { float x=Mathf.Clamp01((t-.20f)/1.50f); Prowl(Coming,Coming.Length*(1-(1-x)*(1-x)*(1-.35f*(1-x)))*.985f,.88f,up); }
            if (t<1.74f) return;
            young=true; plump=Chubby;

            Basin(Nest,.42f,.32f,Ss(1.76f,1.98f,t),Ss(7.78f,8.40f,t),1);
            Crown(1.82f*30,Nest,.62f,11,10,1);
            Drops(1.86f*30,Nest+V(0,-.1f,.25f),V(-.1f,-.4f,2.7f),7,7,.026f,15);
            if (t<7.53f)
            {
                float laugh=Ss(3.58f,3.70f,t)*(1-Ss(4.36f,4.52f,t))+Ss(Clap+.02f,Clap+.12f,t)*(1-Ss(7.26f,7.36f,t));
                float hop=(t-Clap)/Air, rise=Interp(t,RiseT,RiseV)+.76f*Mathf.Max(0,1-hop*hop)+.012f*Sin(t*5.2f)+.022f*laugh*Sin(t*29), nod=Interp(t,NodT,NodV)+7*laugh*Sin(t*29+1);
                float gaze=Interp(t,GazeT,GazeV)*Mathf.Deg2Rad, sway=.14f*Sin(t*3.6f)*Ss(2.2f,2.4f,t)*(1-Ss(2.7f,2.9f,t))+.10f*laugh*Sin(t*9);
                gape=Mathf.Max(0,Interp(t,GapeT,GapeV)-.13f)*1.15f; lid=Interp(t,LidT,LidV);
                wave=Ss(Clap-Air+.06f,Clap-.06f,t)*(1-Ss(Clap+.08f,Clap+.28f,t)); reach=Ss(Clap-.22f,Clap,t);
                puff=Ss(2.74f,2.98f,t)*(1-Ss(Spit,Spit+.28f,t));
                Upright(Nest,V(Cos(gaze),Sin(gaze),0),rise,nod*Mathf.Deg2Rad,Interp(t,NodT,BendV)*Mathf.Deg2Rad,sway);
                Snapper();
                Collar(rise);
            }
            Crown((Clap-Air+.10f)*30,Nest,.52f,10,8,4); Crown((Clap+Air-.06f)*30,Nest,.60f,11,9,5);        // up for the high five and down again
            Drops((Clap-Air+.12f)*30,Nest+V(0,-.1f,.2f),V(-.1f,-.4f,2.5f),6,51,.024f,14); Drops((Clap+Air-.02f)*30,Nest+V(0,-.1f,.15f),V(-.1f,-.5f,2.3f),7,52,.026f,14);
            Jet(t);
            for (int i=0;i<9;i++) Drops((Spit+.10f+.038f*i)*30,Face+V(-.02f,-.03f,.02f),V(-.55f+.9f*Dice(61,i),-.7f,1.0f),3,20+i,.024f,16);
            for (int i=0;i<9;i++) Drops((3.52f+.105f*i+.05f*Dice(62,i))*30,Face+V(-.09f+.13f*Dice(63,i),-.02f,-.10f),V(0,-.05f,-.1f),1,40+i,.022f,17,.08f);   // she drips
            Drops(4.66f*30,V(-.34f,-.36f,.98f),V(-1.3f,-.4f,.7f),7,31,.024f,14);
            Spark(Palm,(t-Clap)/.24f,.09f,1.25f,7);
            Drops(Clap*30,Palm,V(0,-.5f,1.3f),8,33,.022f,13);

            if (t<Off-.06f) return;                                  // away over the road
            Crown(Off*30-.4f,Nest,.60f,10,9,3);
            Basin(Splash,.46f,.32f,Ss(Back-.08f,Back+.08f,t),Ss(8.34f,8.66f,t),4);
            Crown(Back*30-.6f,Splash,.66f,11,10,2);
            Drops(Back*30+.4f,Splash+V(0,-.1f,.15f),V(.1f,-.5f,2.5f),7,9,.028f,14);
            float nose=(t-Off)/(Back-Off);
            if (nose<1.9f)
            {
                gape=.35f*Ss(.1f,.4f,nose)*(1-Ss(.8f,1,nose)); lid=0; wave=0; puff=0;
                plump=Chubby*.92f;
                Shark(Leaving,Leaving.Length*(NoseTurn(nose)+.7f)/2.5f,Small,0,.10f);
                Snapper();
            }
        }

        // ------------------------------------------------------------------ a shark that stands in the water
        bool young;                                                  // big eyes, small teeth, short fins
        float plump=1, lid, wave, reach, puff;
        readonly Vector3[] way=new Vector3[56];
        /// <summary>Lays his body upright. rise: the part of him above the water, head and body: how far these lean towards "look".</summary>
        void Upright(Vector3 at,Vector3 look,float rise,float head,float body,float sway)
        {
            size=Small;
            float Lean(float a)=>Mathf.Lerp(head,body,Ss(.08f,.50f,a));
            Vector3 Ahead(float a) { float n=Lean(a); return V(0,0,Cos(n))+look*Sin(n); }
            way[0]=Vector3.zero;
            for (int i=1;i<way.Length;i++) way[i]=way[i-1]+Ahead((i-.5f)*.02f)*.02f;
            Vector3 To(float a) { if (a<=0) return Ahead(0)*a; float x=Mathf.Min(a/.02f,way.Length-1.01f); int i=(int)x; return Vector3.LerpUnclamped(way[i],way[i+1],x-i); }
            var aside=V(-look.y,look.x,0); var nose=at+To(rise)*size;
            for (int q=0;q<=Stations;q++)
            {
                float a=q<Stations ? Along[q] : 1.08f, n=Lean(a), over=Mathf.Max(0,rise-a);
                spine[q]=nose-To(a)*size+aside*(size*(sway*over*over*2+.020f*a*Sin(f*.30f-a*5)));
                lift[q]=look*-Cos(n)+V(0,0,Sin(n));
            }
            Frames(0,0);
        }
        /// <summary>The ring of foam where he comes out of the water.</summary>
        void Collar(float rise)
        {
            if (rise<.05f || rise>1.02f) return;
            float w=Interp(rise,Along,Wide)*size*plump, h=Interp(rise,Along,Tall)*size*plump;
            var c=Section(rise,out _,out var s,out var u);
            for (int j=0;j<13;j++)
            {
                float a=j/13f*Tau;
                var p=c+s*(Cos(a)*w)+u*(Sin(a)*h);
                water.Ball(V(p.x,p.y,.012f),(.026f+.014f*Dice(66,j))*(1+.18f*Sin(f*.35f+j*2)),V(1.25f,1.2f,.75f),.005f,.03f);
            }
        }
        /// <summary>Round eyes that blink and laugh, and a smile while the mouth is shut.</summary>
        void Eyes()
        {
            const float A=.128f, Up=.36f;
            for (int s=1;s>=-1;s-=2)
            {
                float Side(float an)=>s>0 ? an : Pi-an;
                if (gape<.02f)
                {
                    for (int i=0;i<11;i++) { float x=i/10f; line[i]=Skin(.012f+.165f*x,Side(-.42f-.20f*Sin(x*Pi)+.42f*x*x),1.03f); wide[i]=.0062f*Hump(x,.5f); }
                    Stroke(water,11,Ink,.008f);
                }
                Vector3 On(float x,float y,float k) { return Hide(A-x,Side(Up+y),1,k); }
                if (lid>1.4f)
                {
                    for (int i=0;i<9;i++) { float x=i/4f-1; line[i]=On(x*.036f,.34f*(1-x*x)-.10f,1.05f); wide[i]=.0105f*Hump(i/8f,.5f); }
                    Stroke(water,9,Foam,.010f,.006f);
                    continue;
                }
                float open=Mathf.Clamp(1-lid,.10f,1);
                for (int pass=0;pass<4;pass++)
                {
                    float r=pass==0 ? 1.38f : pass==1 ? 1.16f : pass==2 ? .86f : .30f, x0=pass==3 ? .012f : 0, y0=pass==3 ? .15f*open : 0;
                    int a=water.Count;
                    for (int i=0;i<14;i++)
                    {
                        float an=i*Tau/14;
                        water.Add(On(x0+Cos(an)*.036f*r,y0+Sin(an)*.44f*r*open,1.03f+.014f*pass),default,pass==0 || pass==2 ? Ink : Foam);
                        if (i>1) water.Tri(a,a+i-1,a+i);
                    }
                }
            }
        }
        /// <summary>His short fins; the one we see goes up for the high five.</summary>
        void Paddles()
        {
            float near=Vector3.Dot(lat[4],eye-spine[4])<0 ? -1 : 1, flap=.18f*Sin(f*.40f);
            var root=Inside(.31f,near*.068f,-.036f);
            Section(.365f,out var d,out var sd,out var u);
            var tip=Vector3.Lerp(root+(sd*(near*.19f)+u*(-.10f+.21f*flap)-d*.14f)*size,Vector3.Lerp(Palm+V(.06f,-.02f,.30f+.04f*Sin(f*.55f)),Palm,reach),wave)-root;
            var chord=Unit(Cross(tip,eyeZ)); if (Vector3.Dot(chord,d)>0) chord=-chord;
            Paddle(root,root+tip,Unit(Vector3.Lerp(-d,chord,wave*1.4f)),Mathf.Lerp(.115f,.135f,wave)*size);
            SharkFin(.88f,.985f,0,.004f,0,1,.24f,.20f,0);
            SharkFin(.88f,.985f,0,-.004f,0,-1,.18f,.14f,.9f);
            SharkFin(.35f,.52f,0,.080f,0,1,.19f,.15f,.4f);
            SharkFin(.31f,.42f,near*-.085f,-.045f,near*-.85f,-.45f-flap,.21f,.14f,0);
        }

        void Paddle(Vector3 from,Vector3 to,Vector3 chord,float w)
        {
            const int nu=14, nv=8;
            var along=to-from; var nr=Unit(Cross(along,chord));
            for (int i=0;i<nu;i++)
                for (int j=0;j<nv;j++)
                {
                    float u=i/(nu-1f), v=j/(nv-1f), wide=w*(.80f+.55f*u)*Pow(1-Mathf.Pow(u,3.2f),.55f);
                    grid[i*nv+j]=from+along*u+chord*(wide*(v-.40f)+w*.55f*Sin(u*Pi)*(u-.75f))+nr*(.05f*size*Sin(f*.42f-u*3)*u*(1-wave*reach));
                }
            Blade(nu,nv,nr,chord,false);
        }

        // ------------------------------------------------------------------ the water he spits
        void Jet(float t)
        {
            float x0=Mathf.Clamp01((t-SpitEnds)/.13f), x1=Mathf.Clamp01((t-Spit)/.10f);
            if (x1<=.05f || x0>=1) return;
            const int N=18;
            var from=Inside(.01f,0,0);
            for (int i=0;i<N;i++)
            {
                float u=Mathf.Lerp(x0,x1,i/(N-1f));
                line[i]=Vector3.LerpUnclamped(from,Face,u)+V(0,0,.34f*u*(1-u)+.010f*Sin(u*16-f*1.5f)*u);
                wide[i]=(.021f+.026f*u)*(1+.16f*Sin(u*21-f*1.9f))*Mathf.Sqrt(Mathf.Clamp01((i+.15f)/2f))*Mathf.Sqrt(Mathf.Clamp01((N-1-i+.2f)/2.5f));
            }
            Horn(water,N,.0055f,.72f,0,9);
            float hit=Ss(Spit+.07f,Spit+.13f,t)*(1-Ss(SpitEnds+.08f,SpitEnds+.20f,t));
            if (hit<.05f) return;
            for (int j=0;j<9;j++)                                    // it bursts on her face
            {
                float an=(j+.4f*Dice(68,j))/9f*Tau+.05f*f; var d=eyeX*Cos(an)+eyeY*(Sin(an)*.85f);
                Hook(Face+d*.05f+eyeZ*.02f,d+eyeZ*.4f,V(0,0,-1)-d*.2f,(.15f+.11f*Dice(69,j+(int)(f*.5f)))*hit,1.3f,8);
                Taper(8,.030f*Mathf.Sqrt(hit),T4,CrownW); Horn(water,8,.0048f,.30f,0,7);
            }
            for (int j=0;j<8;j++) { float an=j/8f*Tau+.3f; water.Ball(Face+(eyeX*Cos(an)+eyeY*Sin(an))*(.055f+.02f*Sin(f*1.1f+j*2))+eyeZ*.02f,(.030f+.018f*Dice(67,j))*hit*(1+.2f*Sin(f*.9f+j)),V(1,1,1),.005f,.04f); }
        }
    }
}
