using UnityEngine;

namespace HijackHighway.UI
{
    /// <summary>
    /// The fire of Kitsune_LobbyLanterns: four sparks rise from his palm and hang round him. One after the other comes down to his finger, and at a touch it is a
    /// lantern: a star, a carp, a butterfly, the head of a fox. Then he holds out his hand, they gather over it, and with one breath he blows them off his palm: they
    /// tear into a stream of embers that winds away with the wind and goes out.
    /// </summary>
    internal sealed partial class KitsuneFlames
    {
        internal const string Lanterns="Kitsune_LobbyLanterns";
        /// <summary>Seconds of the clip.</summary>
        internal static class Lamp
        {
            internal const float Light=.72f, Rise=1.44f, Next=.17f, Touch1=3.05f, Touch2=3.95f, Touch3=4.85f, Touch4=5.75f, Call=6.72f, Draw=7.62f, Blow=8.14f, Spent=8.92f;
        }

        enum Form { Star, Carp, Butterfly, Fox }
        /// <summary>Where one leaves his palm, where it hangs, where his finger meets it, its place among the others over his hand, and when.</summary>
        readonly struct Lantern
        {
            internal readonly Form form; internal readonly Vector3 starts, hangs, meets, gathers; internal readonly float left, touched, blown, turn;
            internal Lantern(Form form,Vector3 starts,Vector3 hangs,Vector3 meets,Vector3 gathers,int place,float touched,float blown,float turn)
            {
                this.form=form; this.starts=starts; this.hangs=hangs; this.meets=meets; this.gathers=gathers; left=Lamp.Rise+Lamp.Next*place; this.touched=touched; this.blown=blown; this.turn=turn;
            }
        }
        static readonly Lantern[] Lamps = {
            new(Form.Star,new(-.145f,-.303f,1.253f),new(-.415f,-.20f,1.470f),new(-.270f,-.480f,1.275f),new(-.052f,0,.058f),0,Lamp.Touch1,8.20f,1),
            new(Form.Carp,new(-.145f,-.315f,1.317f),new(.500f,-.20f,1.440f),new(.335f,-.470f,1.265f),new(.098f,-.01f,-.030f),1,Lamp.Touch2,8.34f,-1),
            new(Form.Butterfly,new(-.152f,-.314f,1.311f),new(-.205f,-.24f,1.800f),new(-.115f,-.510f,1.305f),new(.076f,.01f,.112f),2,Lamp.Touch3,8.29f,1),
            new(Form.Fox,new(-.166f,-.305f,1.287f),new(.265f,-.24f,1.785f),new(.165f,-.510f,1.285f),new(-.030f,-.02f,-.082f),3,Lamp.Touch4,8.24f,-1) };

        /// <summary>Its middle. The palm is where it starts.</summary>
        Vector3 Hanging(in Lantern l,int i,float t)
        {
            var bob=new Vector3(.018f*Mathf.Sin(t*1.15f+i*1.9f),.012f*Mathf.Cos(t*.9f+i),.022f*Mathf.Sin(t*1.55f+i*2.3f));
            float up=Ease(l.left,l.left+1.25f,t);
            var p=Vector3.Lerp(l.starts,l.hangs+bob,up);
            // Up out of his palm first, then round to its place.
            p+=new Vector3((l.hangs.x>0 ? -.10f : .06f)*Bump(l.left,l.left+1.25f,t),-.13f*Bump(l.left,l.left+1.25f,t),(i==1 ? .24f : .04f)*Bump(l.left,l.left+1.25f,t));
            // It comes down to his finger and floats back when it has been touched.
            float come=Ease(l.touched-.95f,l.touched-.05f,t)*(1-Ease(l.touched+.05f,l.touched+1.30f,t));
            p=Vector3.Lerp(p,l.meets+Up*(.046f+.018f*Bump(l.touched-.02f,l.touched+.30f,t)),come)+new Vector3((l.hangs.x>0 ? .10f : -.06f)*(t>l.touched ? 1 : .6f),-.10f,0)*(4*come*(1-come));
            float go=Ease(Lamp.Call+.09f*i,Lamp.Call+.84f+.05f*i,t);
            if (go<=0) return p;
            // They come to his hand, those from his other side past his chest, never before his face.
            var over=Held+l.gathers+bob*.35f;
            var way=l.hangs.x<0 ? new Vector3(.02f,-.62f,l.form==Form.Star ? .98f : .84f) : new Vector3(.46f,-.52f,1.46f);
            p=p*((1-go)*(1-go))+way*(2*go*(1-go))+over*(go*go);
            // He draws breath, and they lean towards him.
            return p+(Mouth-p)*(.12f*Drawn(t));
        }

        /// <summary>Over his open left hand.</summary>
        static readonly Vector3 Held=new(.372f,-.460f,1.375f);
        static float Drawn(float t) => Ease(Lamp.Draw,Lamp.Blow-.06f,t)*(1-Ease(Lamp.Blow-.02f,Lamp.Blow+.06f,t));

        void Feast(float t)
        {
            var palm_=Palm()+Up*.008f;
            float held=Ease(Lamp.Light,Lamp.Light+.18f,t)*(1-Ease(Lamp.Rise-.02f,Lamp.Rise+Lamp.Next*3+.08f,t));
            if (held>.02f)
            {
                float g=held*.92f*(1+.35f*Bump(Lamp.Light,Lamp.Light+.30f,t));
                Halo(palm_+Up*(.06f*g),.22f*g,.18f*g);
                Lick(palm_,Vector3.zero,g,t,0,.050f,.21f,0,0,13);
                Lick(palm_,Vector3.zero,g,t,1,.034f,.14f,.034f,.01f,17);
                Lick(palm_,Vector3.zero,g,t,2,.030f,.12f,-.036f,.012f,15);
                Lick(palm_,Vector3.zero,g,t,3,.026f,.10f,.006f,-.034f,19);
            }
            float all=0;
            for (int i=0;i<Lamps.Length;i++)
            {
                var l=Lamps[i];
                if (t<l.left) continue;
                all+=1-Ease(l.blown,l.blown+.15f,t);
                Shine(l,i,t);
            }
            Glow(new Vector3(.03f,-.12f,.02f),1.0f,.075f*all+.14f*held,t);
            Gust(t);
        }

        void Shine(in Lantern l,int i,float t)
        {
            var p=Hanging(l,i,t);
            float out_=t-l.blown, left=1-Ease(.02f,.17f,out_);
            if (out_>0) p+=(Stream(.42f*out_/.17f)-Stream(0))*.55f;          // it is off with the wind before it comes apart
            if (left<=.02f) return;
            float since=t-l.touched, small=Ease(l.left,l.left+.22f,t);
            // The spark: a flame that leans back as it flies.
            float spark=small*(1-Ease(-.01f,.10f,since))*left;
            if (spark>.02f)
            {
                var speed=(p-Hanging(l,i,t-.03f))/.03f;
                var lean=Vector3.ClampMagnitude(speed*-.075f,.085f);
                lean.z*=.4f;
                float g=.62f*spark*(1+.07f*Mathf.Sin(t*9+i*2)), wide=1+.35f*Bump(-.05f,.10f,since);
                var foot=p-Up*(.050f*g/.62f);
                Halo(p,.17f*spark,.24f*spark);
                Lick(foot,lean,g*wide,t+i,0,.052f,.215f,0,0,11);
                Lick(foot,lean,g*wide,t+i,1,.030f,.13f,.030f,.008f,15);
                Lick(foot,lean,g*wide,t+i,2,.028f,.12f,-.032f,.010f,13);
                body.Spike(foot,foot-Up*(.036f*g),.0234f*g*wide,Vector3.right,Vector3.up,.75f,.95f,1,6);
            }
            if (since<0) return;
            Halo(p,.10f+.34f*Ease(0,.30f,since),.42f*(1-Ease(0,.42f,since)),0);
            Shatter(since,p,11,.17f);
            // The lantern springs open and spins on; a spin that comes to rest.
            float drawn=Drawn(t), near=Ease(Lamp.Call+.09f*i,Lamp.Call+.80f+.05f*i,t);
            float s=Ease(0,.16f,since)*(1+.30f*Mathf.Exp(-since*6)*Mathf.Sin(since*21))*Mathf.Lerp(1,.68f,near)*(1+.07f*drawn*Mathf.Sin(t*38+i))*left;
            float spin=l.turn*(Tau*(Mathf.Exp(-since*3.4f)))+.30f*Mathf.Sin(t*.95f+i*1.7f)+l.turn*9*Mathf.Max(0,out_)/.17f*.5f;
            var front=new Vector3(-view.x,-view.y,0).normalized;
            var side=Vector3.Cross(front,Up);
            var look=front*Mathf.Cos(spin)+side*Mathf.Sin(spin);
            side=Vector3.Cross(look,Up);
            float sway=.10f*Mathf.Sin(t*1.7f+i*2)+l.turn*.35f*Mathf.Exp(-since*2.4f)*Mathf.Sin(since*7)+.22f*drawn-.9f*Ease(-.03f,.14f,out_);
            var top=Up*Mathf.Cos(sway)+side*Mathf.Sin(sway);
            side=Vector3.Cross(look,top);
            Halo(p,.205f*s,(.21f+.03f*Mathf.Sin(t*3.1f+i*2))*Mathf.Min(1,s)*(1+.5f*drawn));
            var q=new Look { middle=p, ahead=look, side=side, top=top };
            switch (l.form)
            {
                case Form.Star: Star(q,s,t); break;
                case Form.Carp: Carp(q,s,t); break;
                case Form.Butterfly: Butterfly(q,s,t); break;
                default: q.middle=p-top*(.014f*s); Head(q,s*.98f,t,0); break;
            }
            Tassel(q,l.form,s,t+i);
        }

        /// <summary>A few threads of light that hang from every lantern.</summary>
        void Tassel(in Look q,Form form,float s,float t)
        {
            float under=form switch { Form.Star=>.098f, Form.Carp=>.052f, Form.Butterfly=>.050f, _=>.062f };
            var from=q.middle-q.top*(under*s);
            Bead(from,q.ahead,q.top,.0085f*s,.0085f*s,Heat(.18f));
            for (int k=-1;k<=1;k++)
            {
                float hang=(k==0 ? .070f : .054f)*s;
                var tip=from-Up*hang+q.side*(k*.012f*s+.014f*s*Mathf.Sin(t*2.3f+k*.5f));
                body.Spike(from+q.side*(k*.006f*s),tip,.0042f*s,q.side,q.ahead,.25f,1,1,3);
            }
        }

        /// <summary>A star with five rays in a hoop, as children carry it on the night of the full moon.</summary>
        void Star(in Look q,float s,float t)
        {
            int n=body.Count;
            var p=q.middle;
            body.Point(p+q.ahead*(.030f*s),0);
            body.Point(p-q.ahead*(.030f*s),0);
            for (int j=0;j<10;j++)
            {
                float an=j*Tau/10+Mathf.PI*.5f, r=(j%2==0 ? .086f : .036f)*s;
                body.Point(p+(q.side*Mathf.Cos(an)+q.top*Mathf.Sin(an))*r,j%2==0 ? .62f : .16f);
            }
            for (int j=0;j<10;j++) { int a=n+2+j, b=n+2+(j+1)%10; body.Tri(n,a,b); body.Tri(n+1,b,a); }
            const int hoop=20;
            n=body.Count;
            for (int j=0;j<hoop;j++)
            {
                float an=j*Tau/hoop;
                var o=q.side*Mathf.Cos(an)+q.top*Mathf.Sin(an);
                body.Point(p+o*(.089f*s),.42f); body.Point(p+o*(.0935f*s)+q.ahead*(.0045f*s),.55f); body.Point(p+o*(.098f*s),.42f); body.Point(p+o*(.0935f*s)-q.ahead*(.0045f*s),.55f);
            }
            for (int j=0;j<hoop;j++) for (int k=0;k<4;k++) { int a=n+j*4, b=n+(j+1)%hoop*4, m=(k+1)%4; body.Quad(a+k,b+k,b+m,a+m); }
        }

        // Along its body from the nose: half width, half height, how far under the middle.
        static readonly Vector4[] Scales = { new(.104f,.008f,.010f,0), new(.088f,.021f,.026f,.001f), new(.060f,.031f,.041f,0), new(.022f,.035f,.047f,0), new(-.020f,.029f,.040f,0), new(-.056f,.017f,.025f,.001f), new(-.080f,.009f,.015f,.002f) };
        void Carp(in Look q,float s,float t)
        {
            // It is seen from the side: its nose points along the side axis.
            Vector3 nose=q.side, thick=q.ahead, top=q.top, p=q.middle;
            Vector3 Way(float x) => p+(nose*x+thick*(.020f*Mathf.Sin(t*4.4f+x*17)*Mathf.Clamp01(.55f-x*5)))*s;
            int first=body.Count;
            for (int i=0;i<Scales.Length;i++)
            {
                var c=Scales[i];
                body.Ring(Way(c.x)-top*(c.w*s),thick,top,c.y*s,c.z*s,i==0 ? .02f : .06f+.075f*i,1,8);
            }
            body.Tube(first,Scales.Length,8);
            for (int sg=-1;sg<=1;sg+=2)
            {
                Fin(Way(-.074f),Way(-.150f)+top*(sg*.056f*s),Way(-.112f)+top*(sg*.004f*s),thick*(.006f*s),.45f,1);        // tail
                Fin(Way(.030f)+thick*(sg*.026f*s)-top*(.018f*s),Way(-.024f)+(thick*(sg*(.064f+.010f*Mathf.Sin(t*4.4f)))-top*.046f)*s,Way(-.004f)+(thick*(sg*.030f)-top*.022f)*s,top*(.004f*s),.35f,.9f);
                var eye=Way(.080f)+(thick*(sg*.0225f)+top*.007f)*s;
                Bead(eye,(thick*sg+nose*.35f).normalized,top,.0075f*s,.0080f*s,Ink);
                Bead(eye+(thick*(sg*.0034f)+top*.0026f)*s,(thick*sg+nose*.35f).normalized,top,.0026f*s,.0028f*s,White);
            }
            Fin(Way(.044f)+top*(.040f*s),Way(-.034f)+top*(.082f*s),Way(-.034f)+top*(.030f*s),thick*(.005f*s),.35f,.95f);
        }
        /// <summary>A thin fin or petal: root, tip, and the corner behind.</summary>
        void Fin(Vector3 root_,Vector3 tip,Vector3 back,Vector3 half,float h0,float h1)
        {
            int n=body.Count;
            body.Point(root_,h0); body.Point(tip,h1); body.Point(back,h0);
            var mid=(root_+tip+back)/3;
            body.Point(mid+half,h0*.6f); body.Point(mid-half,h0*.6f);
            for (int k=0;k<3;k++) { body.Tri(n+k,n+(k+1)%3,n+3); body.Tri(n+(k+1)%3,n+k,n+4); }
        }

        static readonly Vector2[] Fore = { new(.004f,.012f), new(.040f,.070f), new(.086f,.082f), new(.102f,.052f), new(.078f,.014f), new(.030f,-.004f) };
        static readonly Vector2[] Hind = { new(.004f,.002f), new(.046f,.004f), new(.076f,-.022f), new(.066f,-.056f), new(.034f,-.062f), new(.010f,-.030f) };
        void Butterfly(in Look q,float s,float t)
        {
            float flap=.55f+.62f*Mathf.Sin(t*8.5f);
            var p=q.middle+q.top*(.010f*Mathf.Sin(t*8.5f+2.2f)*s);
            for (int sg=-1;sg<=1;sg+=2)
            {
                var out_=q.side*(sg*Mathf.Cos(flap))+q.ahead*Mathf.Sin(flap);
                Wing(Fore,p,out_,q.top,s,.10f);
                Wing(Hind,p,out_*.96f-q.ahead*.05f,q.top,s,.26f);
                body.Spike(p+q.top*(.030f*s),p+(q.top*.078f+q.side*(sg*.026f)+q.ahead*.012f)*s,.0028f*s,q.side,q.ahead,.4f,1,1,3);
            }
            int first=body.Count;
            for (int i=0;i<5;i++)
            {
                float w=i/4f;
                body.Ring(p+q.top*((.036f-.082f*w)*s),q.side,q.ahead,(i==0 ? .006f : i==4 ? .002f : .0095f)*s,(i==0 ? .006f : i==4 ? .002f : .0095f)*s,.05f+.35f*w,1,6);
            }
            body.Tube(first,5,6);
        }
        void Wing(Vector2[] edge,Vector3 p,Vector3 out_,Vector3 top,float s,float heat)
        {
            // Two bands: a pale middle and a deeper rim.
            var mid=new Vector2();
            foreach (var e in edge) mid+=e*(1f/edge.Length);
            var thick=Vector3.Cross(out_,top).normalized*(.0035f*s);
            Vector3 On(Vector2 e) => p+(out_*e.x+top*e.y)*s;
            for (int face=-1;face<=1;face+=2)
            {
                int n=body.Count;
                body.Point(On(mid)+thick*face,heat);
                foreach (var e in edge) body.Point(On(mid+(e-mid)*.62f)+thick*(face*.8f),heat+.14f);
                foreach (var e in edge) body.Point(On(mid+(e-mid)*.66f)+thick*(face*.8f),heat+.52f);
                foreach (var e in edge) body.Point(On(e),heat+.68f);
                for (int k=0;k<edge.Length;k++)
                {
                    int m=(k+1)%edge.Length, a=n+1, b=a+edge.Length, c=b+edge.Length;
                    body.Tri(n,a+k,a+m);
                    body.Quad(a+k,b+k,b+m,a+m);
                    body.Quad(b+k,c+k,c+m,b+m);
                }
            }
        }

        // ------------------------------------------------------------------ the breath
        // The way of the wind: off his hand, out before the car, up and away. Nothing of the breath itself is drawn but a little mist at his lips; what it carries shows it.
        static readonly Vector3[] Wind = { new(.372f,-.460f,1.375f), new(.57f,-.58f,1.36f), new(.79f,-.60f,1.49f), new(.91f,-.52f,1.73f), new(.84f,-.42f,1.99f), new(.56f,-.34f,2.16f) };
        /// <summary>u 0-1 along it.</summary>
        static Vector3 Stream(float u)
        {
            u=Mathf.Clamp(u,0,.9999f)*(Wind.Length-1);
            int k=(int)u;
            float x=u-k;
            Vector3 b=Wind[k], c=Wind[k+1], a=k>0 ? Wind[k-1] : 2*b-c, d=k+2<Wind.Length ? Wind[k+2] : 2*c-b;
            return .5f*(2*b+(c-a)*x+(2*a-5*b+4*c-d)*x*x+(3*b-a-3*c+d)*x*x*x);
        }
        /// <summary>How far the wind has carried something: off at once, then slower and slower.</summary>
        static float Carried(float age,float reach) => reach*(1-Mathf.Exp(-age*2.1f));

        const int Sparks=132;
        /// <summary>One ember in the stream: it winds round the way of the wind, wider the further it is.</summary>
        static Vector3 Blown(int i,float age,out float life)
        {
            float a=i*.618f%1, b=i*.7549f%1, c=i*.5698f%1;
            life=1.0f+1.20f*b*b+(i%28==5 ? .55f : 0);
            float u=Carried(age,.36f+.62f*a);
            var p=Stream(u);
            float turn=c*Tau+u*9.5f+age*1.1f, r=(.016f+.17f*Mathf.Pow(u,.8f))*(.35f+.65f*b);
            return p+new Vector3(-.25f*Mathf.Cos(turn),.9f*Mathf.Cos(turn),Mathf.Sin(turn))*r+Up*(.035f*age*age);
        }
        void Gust(float t)
        {
            float a=t-Lamp.Blow;
            if (a<0) return;
            // Mist at his lips, thin and soon gone.
            float on=Ease(0,.08f,a)*(1-Ease(Lamp.Spent-Lamp.Blow-.18f,Lamp.Spent-Lamp.Blow,a));
            if (on>0)
            {
                var mouth=Mouth;
                for (int k=0;k<5;k++)
                {
                    float x=(t*3.1f+k*.2f)%1;
                    Halo(Vector3.Lerp(mouth,Held-Up*.02f,.10f+.85f*x),.014f+.058f*x,.13f*on*Mathf.Sin(x*Mathf.PI),0);
                }
            }
            // The light goes along with what burns.
            float front=Carried(Mathf.Max(0,a-.05f),.80f), glow=Ease(.04f,.16f,a)*(1-Ease(.35f,1.25f,a));
            if (glow>0)
            {
                Halo(Stream(front*.75f),.34f+.16f*front,.20f*glow,.30f);
                Halo(Stream(.12f),.24f,.22f*Bump(.05f,.42f,a),.15f);
                var under=Stream(front*.75f);
                Glow(new Vector3(under.x,under.y,.02f),.80f,.24f*glow,t);
            }
            // Every lantern is drawn out into a tongue of fire.
            for (int i=0;i<Lamps.Length;i++) Torn(t-Lamps[i].blown,i,t);
            for (int i=0;i<Sparks;i++)
            {
                var l=Lamps[i%4];
                float age=t-l.blown-.02f-.30f*Mathf.Pow(i/4*.618f%1,1.6f);
                if (age<=0) continue;
                // From its own lantern into the stream.
                const float step=.02f;
                var p=Blown(i,age,out float life)+l.gathers*(1-Ease(0,.34f,age));
                float x=age/life;
                if (x>=1) continue;
                var way=Blown(i,age+step,out _)+l.gathers*(1-Ease(0,.34f,age+step))-p;
                float fast=way.magnitude/step;
                way=fast>.02f ? way.normalized : Up;
                float r=(.0032f+.0052f*(i*.4142f%1))*Mathf.Min(1,age/.05f)*(1-x*x)*(x>.55f ? .72f+.28f*Mathf.Sin(t*31+i*2.4f) : 1);
                float tail=Mathf.Clamp(fast*.030f,r*1.6f,.075f)*Mathf.Min(1,age/.10f)+r;
                var side=Vector3.Cross(way,view).normalized;
                var top=Vector3.Cross(side,way);
                float heat=Mathf.Clamp01(.08f+.72f*x);
                body.Spike(p,p-way*tail,r,side,top,heat,Mathf.Min(1,heat+.5f),1,4);
                body.Spike(p,p+way*(r*1.5f),r,side,top,heat,heat,1,4);
                if (i%4==0) Halo(p,r*6.5f,.26f*(1-x),.25f);
            }
        }
        static readonly float[] TornAt={0,.12f,.34f,.62f,1}, TornWide={.10f,.80f,1,.52f,.02f};
        /// <summary>A long flame along the wind; its foot follows its tip and it thins out.</summary>
        void Torn(float a,int i,float t)
        {
            const float life=.62f;
            float x=a/life;
            if (x<=0 || x>=1) return;
            const int n=13, sides=6;
            float tip=Carried(a*1.9f,.58f+.07f*i), foot=Carried(Mathf.Max(0,a-.07f)*1.45f,.52f+.07f*i);
            float wide=.040f*Mathf.Min(1,.35f+a/.07f)*Mathf.Pow(1-x,.85f);
            int first=body.Count;
            var from=Lamps[i].gathers*(1-Ease(0,.34f,a));
            Vector3 Way(float w)
            {
                float u=Mathf.Lerp(foot,tip,w), turn=i*Tau/4+u*8.5f+a*2;
                return Stream(u)+from*(1-w*.5f)+new Vector3(-.2f*Mathf.Cos(turn),.8f*Mathf.Cos(turn),Mathf.Sin(turn))*(.012f+.105f*u)+Up*(.014f*Mathf.Sin(w*7-t*24+i));
            }
            for (int k=0;k<n;k++)
            {
                float w=k/(n-1f), r=wide*Along(TornAt,TornWide,w)*(1+.13f*Mathf.Sin(w*11-t*33+i));
                var way=(Way(w+.03f)-Way(w-.03f)).normalized;
                var side=Vector3.Cross(way,Up).normalized;
                body.Ring(Way(w),side,Vector3.Cross(side,way),r,r,Mathf.Clamp01(.05f+.75f*w+.45f*x),1,sides,w*2+t*4);
            }
            body.Tube(first,n,sides);
        }
    }
}
