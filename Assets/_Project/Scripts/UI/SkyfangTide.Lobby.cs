using System;
using UnityEngine;

namespace HijackHighway.UI
{
    /// <summary>
    /// The water of Skyfang_LobbyHunt: she snaps her fingers, a fin circles the officer behind her, the shark leaps over him,
    /// takes his cap and chases him out of the picture. Laid out in the space of his clip (OfficerLobby): she stands near the middle and faces -y.
    /// Times are seconds of the clip. SkyfangHeist.cs shows him, this file only draws.
    /// </summary>
    internal sealed partial class SkyfangTide
    {
        internal const string Hunt="Skyfang_LobbyHunt";
        const float Prowler=1.30f, Leaper=2.15f, LeapOut=6.62f, LeapIn=7.50f, Bite=7.10f;
        static readonly Vector3 ExitAt=new(2.35f,2.80f,0), EntryAt=new(-.75f,2.80f,0);
        static readonly Lane Circling=Way(160,x => { float a=(110-740*x)*Mathf.Deg2Rad; return V(.80f+.80f*Cos(a),2.75f+.50f*Sin(a),0); }, _ => V(0,0,1)),
            Leaping=Way(200,x => { float a=(-.75f+2.6f*x)*Pi; return V(.80f+1.55f*Cos(a),2.80f,-.05f+1.68f*Sin(a)); }, x => { float a=(-.75f+2.6f*x)*Pi; return Unit(V(Cos(a)/1.55f,0,Sin(a)/1.68f)); }),
            Chasing=Way(120,x => V(-2.6f+7.6f*x,2.66f-.30f*Ss(.45f,.75f,x)+.10f*Sin(x*22),0), _ => V(0,0,1));
        static Lane Way(int n,Func<float,Vector3> at,Func<float,Vector3> up)
        {
            Vector3[] p=new Vector3[n], u=new Vector3[n];
            for (int i=0;i<n;i++) { p[i]=at(i/(n-1f)); u[i]=up(i/(n-1f)); }
            return new Lane(p,u);
        }

        /// <summary>Seconds, sound, gain, pitch.</summary>
        static readonly (float at,string sound,float gain,float pitch)[] HuntCues={
            (4.05f,"MenuSnap",1,1), (4.28f,"MenuSwim",.6f,1), (6.60f,"MenuSplash",.8f,1.05f), (6.70f,"MenuSwoop",.7f,1), (Bite-.02f,"Bite",.8f,1.1f),
            (7.50f,"MenuSplash",1,.92f), (8.02f,"MenuSwim",.7f,1.1f), (10.06f,"MenuSnap",.6f,.8f), (11.50f,"MenuSwoop",.5f,1.2f) };

        /// <summary>The clips of her acts in the lobby.</summary>
        internal static readonly string[] Acts={ Hunt, Cub, Surf };
        internal static bool Plays(string clip)=>System.Array.IndexOf(Acts,clip)>=0;
        static (float at,string sound,float gain,float pitch)[] Score(string clip)=>clip switch { Hunt => HuntCues, Cub => CubCues, _ => SurfCues };
        void Lobby(string clip,float t) { if (clip==Hunt) HuntWater(t); else if (clip==Cub) CubWater(t); else SurfWater(t); }

        /// <summary>Puts the water into the space of the officer's clip: the place and turn of his model, and the size of that space.</summary>
        internal void Lay(Vector3 at,Quaternion turn,float scale)
        {
            root.SetPositionAndRotation(at,turn);
            root.localScale=Vector3.one*(scale/Mathf.Max(.0001f,root.parent.lossyScale.x));
        }

        static readonly float[] ChaseT={7.92f,8.45f,8.95f,9.30f,10.1f}, ChaseX={-1.15f,.05f,1.10f,2.00f,4.10f};
        void HuntWater(float t)
        {
            Snap(t);
            float up=Ss(4.25f,4.62f,t)*(1-Ss(6.22f,6.50f,t));
            if (up>.02f)                                             // once and a half round his feet
            {
                float x=Mathf.Clamp01((t-4.25f)/2.2f), a=-18-560*(x*x*(3-2*x)*.35f+x*.65f);
                Prowl(Circling,Circling.Length*(110-a)/740,Prowler,up);
            }
            up=Ss(7.92f,8.15f,t);
            if (up>.02f && t<10.1f) Prowl(Chasing,Chasing.Length*(Interp(t,ChaseT,ChaseX)+2.6f)/7.6f,Prowler,up);
            if (t<6.3f || t>9) return;

            Basin(ExitAt,1.00f,.46f,Ss(6.38f,6.66f,t),Ss(6.92f,7.50f,t),1);
            Basin(EntryAt,1.10f,.50f,Ss(LeapIn-.10f,LeapIn+.06f,t),Ss(8.00f,8.50f,t),4);
            Crown(LeapOut*30-.6f,ExitAt,1.10f,11.5f,12,1);
            Crown(LeapIn*30-.8f,EntryAt,1.25f,13,13,2);
            Crown(LeapIn*30+9,EntryAt+V(.25f,-.05f,0),.70f,9,9,3);
            Drops(LeapOut*30+1,ExitAt+V(-.1f,-.2f,.3f),V(-1.2f,-.7f,3.6f),8,7,.040f,18);
            Drops(LeapIn*30+.6f,EntryAt+V(0,-.1f,.2f),V(-.2f,-.6f,3.2f),9,8,.040f,17);
            float nose=(t-LeapOut)/(LeapIn-LeapOut);
            if (nose>-.05f && nose<1.6f)
            {
                float at=Leaping.Length*(NoseTurn(nose)+.75f)/2.6f;
                Shark(Leaping,at,Leaper,0,-.12f+.30f*nose);
                gape=Ss(LeapOut+.06f,LeapOut+.26f,t)*(1-Ss(Bite-.05f,Bite+.02f,t));
                Snapper();
            }
            for (int j=0;j<9;j++)                                    // water running off him
            {
                float s0=6.78f+j*.07f, f0=s0*30;
                if (f<=f0 || f>=f0+13) continue;
                float back=Leaping.Length*(NoseTurn((s0-LeapOut)/(LeapIn-LeapOut))+.75f)/2.6f-Leaper*(.45f+.45f*Dice(70+j,0));
                var p=Leaping.At(back);
                if (p.z>.1f) Drops(f0,p-V(0,0,.12f),Unit(Leaping.At(back+.05f)-Leaping.At(back-.05f))*1.6f+V(0,-.2f,.2f),1,90+j,.032f,13);
            }
        }
        /// <summary>Where his nose is on the leap, in half turns: 0 out of the road, 1 back in. A little slower at the top.</summary>
        static float NoseTurn(float x)=>x+.045f*Sin(Tau*Mathf.Clamp01(x));

        /// <summary>Short strokes off her fingers.</summary>
        void Snap(float t)=>Spark(At(armR[3]),(t-4.05f)/.24f,.10f,1,5);
        /// <summary>Short strokes round a point. x: 0 at the start .. 1 gone.</summary>
        void Spark(Vector3 at,float x,float from,float big,int n)
        {
            if (x<=0 || x>=1) return;
            for (int j=0;j<n;j++)
            {
                float an=(-28+j*(n==5 ? 50 : 360f/n))*Mathf.Deg2Rad; var d=eyeX*Sin(an)*-1+eyeY*Cos(an);
                float a=from+.13f*big*(1-(1-x)*(1-x)), l=.15f*big*Sin(Pi*Mathf.Min(1,x*1.1f+.08f));
                for (int i=0;i<5;i++) { line[i]=at+d*(a+l*i/4f); wide[i]=.016f*big*Hump(.12f+.76f*i/4f)*(1-x*.5f); }
                Stroke(water,5,j%2==0 ? Foam : WAqua,.05f,.007f);
            }
        }

        // ------------------------------------------------------------------ the same shark with a mouth that opens
        const float Hinge=.205f, Lip=-.32f;
        static readonly Color Gum=new(.32f,.030f,.045f), Tongue=new(.72f,.12f,.14f);
        float gape;
        bool saddle;                                                 // someone stands on him: the fin of his back is behind her
        Vector3 Jaw(Vector3 p,float a,int part)
        {
            if (part==0 || a>=Hinge || gape<.005f) return p;
            Section(Hinge,out var d,out _,out var u);
            var pin=Inside(Hinge,0,part>0 ? .010f : -.045f);
            float turn=part>0 ? gape*.42f : -gape*.80f, c=Cos(turn), n=Sin(turn);
            var v=p-pin; float x=Vector3.Dot(v,d), y=Vector3.Dot(v,u);
            return p+d*(x*c-y*n-x)+u*(x*n+y*c-y);
        }
        Vector3 Hide(float a,float an,int part,float k=1)=>Jaw(Skin(a,an,k),a,part);

        void Pipe(float a0,float a1,int n,float t0,float t1,int m,int part,bool whole)
        {
            float A(int i)=>a0+(a1-a0)*Mathf.Pow(i/(n-1f),part!=0 ? 1.5f : 1.1f);
            for (int i=0;i<n;i++) for (int j=0;j<m;j++) grid[i*m+j]=Hide(A(i),Mathf.Lerp(t0,t1,j/(m-1f)),part);
            int first=water.Count, half=n/2*m+m/2;
            float turn=Vector3.Dot(GridNormal(n/2,m/2,n,m,whole),grid[half]-Jaw(Inside(A(n/2),0,0),A(n/2),part))<0 ? -1 : 1;
            for (int i=0;i<n;i++)
            {
                float a=A(i), w=.0095f*(.35f+.65f*Pow(Sin(Mathf.Clamp01(a*1.1f+.05f)*Pi),.6f));
                for (int j=0;j<m;j++) water.Add(grid[i*m+j],GridNormal(i,j,n,m,whole)*turn,WBlue,new Vector4(3,a,Mathf.Asin(Mathf.Clamp(Sin(Mathf.Lerp(t0,t1,j/(m-1f))),-1,1)),0),w);
            }
            water.Sheet(first,n,m,false,true);
        }

        void Snapper()
        {
            Pipe(Hinge-.012f,.945f,28,0,Tau,17,0,true);
            Pipe(.002f,Hinge+.004f,10,Lip,Pi-Lip,13,1,false);
            Pipe(.022f,Hinge+.004f,9,Pi-Lip,Tau+Lip,9,-1,false);
            if (gape>.03f)
                for (int part=1;part>=-1;part-=2)                    // palate, floor and tongue
                {
                    const int n=8, m=7;
                    int first=water.Count;
                    for (int i=0;i<n;i++)
                        for (int j=0;j<m;j++)
                        {
                            float a=Mathf.Lerp(part>0 ? .004f : .026f,Hinge,i/(n-1f)), x=j/3f-1, tall=Interp(a,Along,Tall);
                            bool tongue=part<0 && a>.055f && Mathf.Abs(x)<.55f;
                            float h=tall*Sin(Lip)*.86f+part*(1-x*x)*tall*(part>0 ? .45f : .25f)+(tongue ? .010f : 0);
                            water.Add(Jaw(Inside(a,x*Interp(a,Along,Wide)*Cos(Lip)*.96f,h),a,part),default,tongue ? Tongue : Gum);
                            if (i>0 && j>0) { int q=first+i*m+j; water.Quad(q-m-1,q-1,q,q-m); }
                        }
                }
            for (int part=1;part>=-1;part-=2)                        // teeth
            {
                int n=part>0 ? 9 : 7;
                float a0=part>0 ? .014f : .036f, step=(.158f-a0)/(n-1);
                for (int s=1;s>=-1;s-=2)
                    for (int i=0;i<n;i++)
                    {
                        float a=a0+step*i, z=(young ? .5f*Ss(.05f,.30f,gape) : 1)*(part>0 ? .040f : .033f)*(1-.45f*i/n)*(part>0 ? 1 : Mathf.Lerp(.25f,1,gape*2)), an=s>0 ? Lip : Pi-Lip;
                        float w=Interp(a,Along,Wide)*Cos(Lip)*s, h=Interp(a,Along,Tall)*Sin(Lip)*.86f;
                        int q=water.Add(Hide(a-step*.54f,an,part,1.02f),default,Foam);
                        water.Add(Hide(a+step*.54f,an,part,1.02f),default,Foam);
                        water.Add(Jaw(Inside(a,w*.94f,h-part*z),a,part),default,Foam);
                        water.Tri(q,q+1,q+2);
                    }
            }
            for (int s=1;s>=-1;s-=2)
            {
                float Near(float x)=>s>0 ? x : Pi-x;
                for (int pass=young ? 3 : 0;pass<3;pass++)
                {
                    var pts=pass==0 ? EyeOut : EyeIn;
                    int a=water.Count;
                    for (int i=0;i<5;i++)
                    {
                        var q=pass==2 ? Vector2.Lerp(new Vector2(.118f,.40f),pts[i],.42f) : pts[i];
                        water.Add(Hide(q.x,Near(q.y),1,1.02f+.022f*pass),default,pass==1 ? Foam : Ink);
                        if (i>1) water.Tri(a,a+i-1,a+i);
                    }
                }
                for (int g=0;g<3;g++)
                {
                    for (int i=0;i<9;i++) { float x=i/4f-1; line[i]=Skin(.236f+.027f*g+.014f*x*x,Near(.10f+x*(.44f-.05f*g)),1.03f); wide[i]=.0085f*Hump(i/8f); }
                    if (Vector3.Dot(line[4]-Inside(.25f,0,0),eye-line[4])>0) Stroke(water,9,Ink,.010f);
                }
            }
            if (young) { Eyes(); Paddles(); return; }
            float away=Vector3.Dot(lat[4],eye-spine[4])<0 ? 1 : -1;
            SharkFin(.30f,.43f,away*.085f,-.045f,away*.80f,-.60f,.27f,.26f,1+away);
            SharkFin(.88f,.985f,0,.004f,0,1,.36f,.32f,0);
            SharkFin(.88f,.985f,0,-.004f,0,-1,.25f,.20f,.9f);
            if (saddle) SharkFin(.56f,.72f,0,.060f,0,1,.23f,.18f,.4f); else SharkFin(.33f,.52f,0,.080f,0,1,.25f,.20f,.4f);
            SharkFin(.69f,.76f,0,-.040f,0,-1,.08f,.09f,1,true);
            SharkFin(.74f,.80f,0,.030f,0,1,.07f,.07f,2,true);
            SharkFin(.30f,.43f,-away*.085f,-.045f,-away*.80f,-.60f,.29f,.27f,1-away);
        }
    }
}
