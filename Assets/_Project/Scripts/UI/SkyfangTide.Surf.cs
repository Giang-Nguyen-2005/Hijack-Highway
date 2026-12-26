using UnityEngine;

namespace HijackHighway.UI
{
    /// <summary>
    /// The water of Skyfang_LobbySurf: the shark rises under her feet, carries her out of the picture and back past the camera;
    /// she flips off him onto her spot and he leaps away. Same space and seconds as SkyfangTide.Lobby.cs.
    /// Her clip was made on the back of this very ride, so its numbers belong to both.
    /// </summary>
    internal sealed partial class SkyfangTide
    {
        internal const string Surf="Skyfang_LobbySurf";
        const float Rider=2.30f, Seat=.345f, High=.03f, Jump=5.62f, Landed=6.06f, Farewell=6.66f, Gone2=7.32f;
        static readonly Vector3 Spot=new(.046f,-.16f,0), ByeOut=new(.62f,-.86f,0), ByeIn=new(1.78f,-.94f,0);
        static readonly Lane Outward=Way(2,x => V(-5+11*x,-.115f,0), _ => V(0,0,1)),
            Past=Way(200,x => { float q=-4.5f*(1-2*x), c=.12f*q*q/(1+.10f*q*q); return V(.65f+q,-1.12f+c,0); }, _ => V(0,0,1)),
            Homeward=Way(2,x => V(6-11*x,-.115f,0), _ => V(0,0,1)),
            Bye=Way(160,x => { float a=(-.75f+2.6f*x)*Pi, u=Mathf.Clamp(a/Pi,-.3f,1.3f); return V(1.20f-.58f*Cos(a),-.86f-.08f*u,-.05f+1.00f*Sin(a)); }, x => { float a=(-.75f+2.6f*x)*Pi; return Unit(V(-Cos(a)/.58f,0,Sin(a))); });

        /// <summary>Seconds, sound, gain, pitch.</summary>
        static readonly (float at,string sound,float gain,float pitch)[] SurfCues={
            (.55f,"MenuSwim",.5f,.8f), (1.08f,"MenuSplash",.8f,1), (1.60f,"MenuSwim",.9f,1), (3.05f,"MenuSwim",1,.95f), (3.60f,"MenuSwoop",.6f,.9f),
            (5.02f,"MenuSwim",.7f,1.1f), (Jump,"MenuSwoop",.8f,1.15f), (Landed,"MenuLand",.8f,1), (Landed+.03f,"MenuSplash",.6f,1.2f), (Farewell,"MenuSplash",.6f,1.05f), (Gone2,"MenuSplash",.8f,.95f) };

        /// <summary>Where the shark is: the way he swims, how far along it she stands, how high he is (0 under the road .. 1) and how far he leans.</summary>
        static Lane Ride(float t,out float along,out float up,out float lean)
        {
            lean=0; up=1;
            if (t<2.85f)
            {
                float g=Mathf.Max(0,t-1.55f);
                along=5.046f+(g<1.2f ? 2.15f*g*g : 2.15f*1.44f+5.16f*(g-1.2f)); up=Ss(1.02f,1.42f,t);
                return Outward;
            }
            if (t<4.92f)
            {
                float u=t-3.88f;
                along=Past.Length*.5f+1.75f*u+1.9f*u*u*u; lean=-.24f*Mathf.Exp(-u*u/(.62f*.62f));
                return Past;
            }
            { float u=t-Jump; along=6-1.35f+1.2f*u-1.6f*u*u; } up=1-Ss(Jump+.02f,Jump+.30f,t);
            return Homeward;
        }

        void SurfWater(float t)
        {
            Basin(Spot,.72f,.40f,Ss(.38f,1.00f,t),Ss(1.62f,2.30f,t),2);
            Crown(1.10f*30,Spot,1.15f,12,13,1);
            Crown(1.24f*30,Spot+V(.1f,-.1f,0),.80f,10,10,3);
            Drops(1.14f*30,Spot+V(0,-.2f,.2f),V(.2f,-.6f,3.0f),10,7,.032f,16);

            if (t>1.02f && t<Jump+.32f)
            {
                var way=Ride(t,out float s,out float up,out float lean);
                calm=.30f; saddle=true;
                gape=.42f*Ss(1.30f,1.45f,t)*(1-Ss(1.75f,1.95f,t))+.34f*Ss(3.55f,3.75f,t)*(1-Ss(4.2f,4.4f,t));
                Shark(way,s+Seat*Rider,Rider,High-.80f*(1-up),lean,.012f);
                Snapper();
                calm=1; saddle=false;
                float fast=Mathf.Max(Ss(1.55f,1.95f,t)*(1-Ss(2.9f,3.0f,t)),Ss(2.85f,2.95f,t));
                Wash(way,s+Seat*Rider,Rider,up*(.55f+.45f*fast),1.45f);
                Bow(way,s+Seat*Rider,up*(.30f+.70f*fast));
            }
            for (int k=Mathf.CeilToInt((f-17)/1.6f);k*1.6f<f;k++)    // spray that stays behind him
            {
                float at=k*1.6f/30;
                if (at<1.62f || at>Jump+.06f || k<0) continue;
                var way=Ride(at,out float s,out _,out _);
                float nose=s+Seat*Rider; var d=Unit(way.At(nose+.02f)-way.At(nose-.02f));
                for (int side=1;side>=-1;side-=2)
                    Drops(k*1.6f,way.At(nose-(.12f+.5f*Dice(71,k))*Rider)+V(-d.y,d.x,0)*(side*.26f)+V(0,0,.10f),V(-d.y,d.x,0)*(side*1.0f)+d*1.1f+V(0,0,1.9f),2,100+k*2+(side>0 ? 1 : 0),.030f,15,.7f);
            }

            if (t<Landed-.05f) return;                               // she is back on her spot
            Basin(Spot,.60f,.34f,Ss(Landed-.02f,Landed+.12f,t),Ss(6.55f,7.30f,t),5);
            Crown(Landed*30-.4f,Spot,.90f,11,12,2);
            Drops(Landed*30+.4f,Spot+V(0,-.15f,.15f),V(0,-.6f,2.4f),8,9,.028f,14);
            if (t<Farewell-.2f) return;                              // and he says goodbye
            Basin(ByeOut,.80f,.46f,Ss(Farewell-.24f,Farewell+.04f,t),Ss(7.10f,7.70f,t),1);
            Basin(ByeIn,.90f,.50f,Ss(Gone2-.10f,Gone2+.06f,t),Ss(7.78f,8.30f,t),4);
            Crown(Farewell*30-.6f,ByeOut,.95f,11,12,1);
            Crown(Gone2*30-.8f,ByeIn,1.10f,13,13,2);
            Drops(Farewell*30+1,ByeOut+V(.1f,-.2f,.3f),V(1.0f,-.6f,3.2f),8,5,.036f,17);
            Drops(Gone2*30+.6f,ByeIn+V(0,-.1f,.2f),V(.2f,-.6f,3.0f),9,8,.038f,17);
            float x=(t-Farewell)/(Gone2-Farewell);
            if (x<-.05f || x>1.7f) return;
            gape=.5f*Ss(.05f,.35f,x)*(1-Ss(.65f,.95f,x));
            Shark(Bye,Bye.Length*(NoseTurn(x)+.75f)/2.6f,1.90f,0,.08f);
            Snapper();
            for (int j=0;j<8;j++)
            {
                float s0=6.80f+j*.065f, f0=s0*30;
                if (f<=f0 || f>=f0+13) continue;
                float back=Bye.Length*(NoseTurn((s0-Farewell)/(Gone2-Farewell))+.75f)/2.6f-1.9f*(.45f+.45f*Dice(72+j,0));
                var p=Bye.At(back);
                if (p.z>.1f) Drops(f0,p-V(0,0,.12f),Unit(Bye.At(back+.05f)-Bye.At(back-.05f))*1.6f+V(0,-.2f,.2f),1,130+j,.030f,13);
            }
        }

        /// <summary>The wave he pushes aside: curls of foam along both flanks, the first ones the highest.</summary>
        void Bow(Lane way,float s0,float up)
        {
            if (up<.05f) return;
            for (int side=1;side>=-1;side-=2)
                for (int j=0;j<8;j++)
                {
                    float a=.045f+.085f*j+.03f*Frac(f*.11f+j*.37f), at=s0-a*Rider;
                    var d=Unit(way.At(at+.02f)-way.At(at-.02f)); var o=V(-d.y,d.x,0)*side;
                    float grow=Mathf.Sqrt(up)*(1.42f-.115f*j)*(1+.16f*Sin(f*.7f+j*2.1f+side)), w=Interp(a,Along,Wide)*Rider;
                    Hook(way.At(at)+o*(w*.72f)+V(0,0,-.03f),o*.75f-d*.75f+V(0,0,1.25f),o*.8f-d*.5f+V(0,0,-1),.40f*grow,1.9f,9);
                    Taper(9,.064f*grow,T4,CrownW); Horn(water,9,.0055f,.40f,0,8);
                }
            for (int j=0;j<20;j++)
            {
                float a=.01f+.031f*j, at=s0-a*Rider; int side=j%2==0 ? 1 : -1;
                var d=Unit(way.At(at+.02f)-way.At(at-.02f));
                water.Ball(way.At(at)+V(-d.y,d.x,0)*(side*(Interp(a,Along,Wide)*Rider*.98f+.02f))+V(0,0,.02f),(.060f-.0018f*j)*Mathf.Sqrt(up)*(1+.2f*Sin(f*.8f+j*2)),V(1.25f,1.2f,.85f),.006f,.05f);
            }
        }
        /// <summary>The floor under her, for her shadow. Out of the picture she changes sides under the road: no shadow then.</summary>
        internal Vector3 Under(Vector3 stand) { var d=hips.position-stand; if (d.y<.2f) return stand+new Vector3(0,-30,0); d.y=0; return stand+d*Ss(.25f,.60f,d.magnitude); }
    }
}
