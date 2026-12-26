using UnityEngine;

namespace HijackHighway.UI
{
    /// <summary>
    /// The fire of Kitsune_LobbyWarm: a cold wind with a little snow. He blows on a spark in his palm until it is a flame, and holds it in both hands. The flame
    /// grows ears, jumps down to his feet, turns round once and falls asleep there, a cub of fire curled up. At the end it burns down to an ember.
    /// </summary>
    internal sealed partial class KitsuneFlames
    {
        internal const string Warmth="Kitsune_LobbyWarm";
        /// <summary>Seconds of the clip.</summary>
        internal static class Chill
        {
            internal const float Gust=.20f, Breath=.80f, Blow=2.28f, Lit=2.46f, Lift=3.36f, Hover=3.80f, Itch=5.62f, Leap=6.18f, Down=6.78f, Circle=7.66f, Lie=8.74f, Asleep=9.60f, Out=11.55f, Gone=12.20f;
        }

        static readonly Vector3 Perch=new(-0.006f,-0.294f,1.102f), Bed=new(.335f,-.300f,0);
        /// <summary>His lips, in the axes of his head.</summary>
        static readonly Vector3 Lips=new(-.0073f,.0379f,.1378f);
        /// <summary>The bowl of his two hands: between the palms, on the skin.</summary>
        Vector3 Cupped()
        {
            var l=Local(leftKnuckle ? (left.position+leftKnuckle.position)*.5f : left.position);
            var r=Local(knuckle ? (hand.position+knuckle.position)*.5f : hand.position);
            return (l+r)*.5f+new Vector3(0,-.004f,.024f);
        }
        Vector3 Mouth => Local(head.TransformPoint(Lips));

        void Warm(float t)
        {
            Snow(t);
            // Two breaths that can be seen, then the long one that lights the spark.
            var mouth=Mouth;
            Mist(t-Chill.Breath,mouth,new Vector3(.10f,-.30f,-.05f),.085f,.34f);
            Mist(t-1.42f,mouth,new Vector3(.02f,-.26f,-.12f),.070f,.26f);
            var palm_=Palm()+new Vector3(0,-.012f,0);
            Blowing(t,mouth,palm_);
            var bowl=Cupped();
            Hearthfire(t,palm_,bowl);
            Rest(t,bowl);
        }

        // ------------------------------------------------------------------ the cold
        const int Flakes=26;
        void Snow(float t)
        {
            float there=Ease(Chill.Gust-.15f,Chill.Gust+.5f,t)*(1-Ease(Chill.Lift,Chill.Hover+.8f,t));
            if (there<=0) return;
            for (int i=0;i<3;i++)                                 // the wind itself: three thin lines that sweep past him
            {
                const int n=18;
                float go=Part(Chill.Gust+i*.13f,Chill.Gust+.95f+i*.13f,t), y=-.42f+.30f*i, z=1.52f-.37f*i;
                bool join=false;
                for (int k=0;k<n && go>0 && go<1;k++)
                {
                    float w=k/(n-1f), x=-.75f+2.5f*go-w*.75f;
                    flames.Strip(new Vector3(x,y,z+.045f*Mathf.Sin(x*5+i*2)),.0075f*Mathf.Sin(w*Mathf.PI),.12f,.42f*Mathf.Sin(w*Mathf.PI)*Mathf.Sin(go*Mathf.PI),join);
                    join=true;
                }
            }
            for (int i=0;i<Flakes;i++)
            {
                float seed=i*.618f%1, fall=.30f+.14f*(i*.37f%1), wind=.16f+.55f*Bump(Chill.Gust,Chill.Gust+1.5f,t);
                float z=(2.1f*(i*.7549f%1)-fall*t)%2.1f;
                if (z<0) z+=2.1f;
                float x=(-.75f+1.9f*seed+wind*t*.35f+.05f*Mathf.Sin(t*1.7f+i))%1.9f;
                if (x>1.15f) x-=1.9f;
                var p=new Vector3(x,-.62f+.95f*(i*.5698f%1)+.03f*Mathf.Cos(t*1.3f+i*2),z);
                float r=(.0065f+.0055f*(i*.31f%1)), alpha=.85f*there*Ease(0,.12f,z)*(1-Ease(1.9f,2.1f,z)), an=t*1.5f+i;
                Vector3 d=new(Mathf.Cos(an),0,Mathf.Sin(an)), e=new(-d.z,0,d.x);
                int first=flames.Count;
                flames.Point(p+d*r,0,alpha); flames.Point(p+e*r,.1f,alpha); flames.Point(p-d*r,0,alpha); flames.Point(p-e*r,.1f,alpha);
                flames.Quad(first,first+1,first+2,first+3);
            }
        }

        /// <summary>A soft round light that faces the camera.</summary>
        void Halo(Vector3 at,float r,float strength,float heat=.35f)
        {
            if (strength<.01f || r<.002f) return;
            const int n=16;
            var side=Vector3.Cross(view,Up).normalized;
            var top=Vector3.Cross(side,view);
            int first=flames.Count;
            flames.Point(at,heat,strength);
            for (int ring=1;ring<=3;ring++)
                for (int i=0;i<n;i++)
                {
                    float an=i*Tau/n;
                    flames.Point(at+(side*Mathf.Cos(an)+top*Mathf.Sin(an))*(r*(ring==1 ? .36f : ring==2 ? .66f : 1)),heat+.1f*ring,ring==1 ? strength*.50f : ring==2 ? strength*.15f : 0);
                }
            for (int i=0;i<n;i++)
            {
                int a=first+1+i, b=first+1+(i+1)%n;
                flames.Tri(first,a,b);
                flames.Quad(a,a+n,b+n,b);
                flames.Quad(a+n,a+n*2,b+n*2,b+n);
            }
        }
        /// <summary>Breath in cold air: it leaves his lips, spreads and is gone.</summary>
        void Mist(float a,Vector3 from,Vector3 way,float size,float strength)
        {
            const float life=1.05f;
            if (a<=0 || a>=life+.24f) return;
            for (int i=0;i<4;i++)
            {
                float x=(a-i*.08f)/life;
                if (x<=0 || x>=1) continue;
                float go=1-Mathf.Exp(-x*3.2f);
                var p=from+way*go+new Vector3(.030f*Mathf.Sin(i*2.6f),0,.022f*Mathf.Cos(i*1.9f))*go+Up*(.05f*x*x);
                Halo(p,size*(.35f+1.0f*go)*(1-.08f*i),strength*Ease(0,.14f,x)*(1-x)*(1-.35f*x),0);
            }
        }
        /// <summary>His breath on the spark: a soft stream of mist from his lips to his palm, thin at the lips and wider there.</summary>
        void Blowing(float t,Vector3 mouth,Vector3 to)
        {
            const int puffs=40;
            const float life=.34f, every=.0145f;
            to+=Up*.040f;
            for (int i=0;i<puffs;i++)
            {
                float a=t-Chill.Blow-i*every, x=a/life;
                if (x<=0 || x>=1) continue;
                float go=1-(1-x)*(1-x)*(1-.4f*x), wide=.020f+.036f*x;
                var p=Vector3.Lerp(mouth,to,go*1.06f)+Up*(.022f*go*(1-go)*4+.010f*Mathf.Sin(i*2.4f)*x)+Vector3.right*(.012f*Mathf.Sin(i*1.7f+1)*x);
                Halo(p,wide,.115f*Ease(0,.10f,x)*(1-x*x),.03f);
            }
        }

        // ------------------------------------------------------------------ the flame
        /// <summary>Where its four tongues stand (x, y) and how wide they are there.</summary>
        static readonly Vector3[] Feet = { new(0,0,.0225f), new(.034f,.01f,.0153f), new(-.036f,.012f,.0135f), new(.006f,-.010f,.0117f) };
        void Hearthfire(float t,Vector3 palm_,Vector3 bowl)
        {
            if (t<Chill.Lit) return;
            float up=Ease(Chill.Lift,Chill.Hover,t);
            var p=Vector3.Lerp(palm_,bowl,up)+Up*(.018f*Bump(Chill.Lift,Chill.Hover,t));
            // A spark first; his breath makes it flicker and grow.
            float g=.16f+.24f*Ease(Chill.Lit,2.66f,t)+.32f*Ease(2.70f,3.16f,t)+.26f*Ease(3.45f,3.95f,t), blown=Ease(Chill.Lit,2.55f,t)*(1-Ease(2.82f,3.0f,t));
            g*=(1+.16f*blown*Mathf.Sin(t*47))*Ease(Chill.Lit,Chill.Lit+.07f,t);
            float wriggle=Bump(Chill.Itch-.34f,Chill.Itch+.02f,t);
            g*=1+.14f*wriggle*Mathf.Sin(t*39);
            // The cub grows out of it and takes it along.
            float turned=Ease(Chill.Itch,Chill.Itch+.20f,t), gone=1-.52f*turned-.48f*Ease(Chill.Leap-.02f,Chill.Leap+.12f,t);
            g*=gone;
            if (g>.02f)
            {
                var lean=new Vector3(.02f*Mathf.Sin(t*3.1f),0,0)+new Vector3(-.02f,-.075f,-.030f)*blown+new Vector3(.05f*Mathf.Sin(t*31),0,0)*wriggle;
                Halo(p+Up*(.07f*g),.24f*Mathf.Min(1.1f,.25f+g),.19f*Mathf.Min(1,g*1.4f)*(1+.08f*Mathf.Sin(t*17)));
                Lick(p,lean,g,t,0,.050f,.21f,0,0,13);
                Lick(p,lean,g,t,1,.034f,.14f,.034f,.01f,17);
                Lick(p,lean,g,t,2,.030f,.12f,-.036f,.012f,15);
                Lick(p,lean,g,t,3,.026f,.10f,.006f,-.010f,19);
                if (up>0)                                          // between his palms it is round below
                    for (int i=0;i<4;i++)
                    {
                        var foot=p+Feet[i]*g;
                        float r=Feet[i].z*g;
                        foot.z=p.z;
                        body.Spike(foot,foot-Up*(r*.12f*up),r,Vector3.right,Vector3.up,i==0 ? .75f : .35f,.9f,1,6);
                    }
                Glow(new Vector3(p.x,p.y,.02f),.62f,.17f*Mathf.Min(1,g),t);
            }
            // Sparks that rise from it.
            for (int i=0;i<5;i++)
            {
                float born=(Mathf.Floor((t-i*.13f)/.65f))*.65f+i*.13f, x=(t-born)/.95f, seed=born*7.3f+i;
                if (born<2.95f || born>Chill.Itch || x<=0 || x>=1) continue;
                var q=Vector3.Lerp(palm_,bowl,up)+new Vector3(.035f*Mathf.Sin(seed),.02f*Mathf.Cos(seed*1.7f),.13f+.30f*x)+new Vector3(.020f*Mathf.Sin(seed+x*7),0,0);
                float r=.0065f*(1-x);
                body.Spike(q,q+Up*(r*3.4f),r,Vector3.right,Vector3.up,.1f+.5f*x,.6f,1,4);
            }
        }

        // ------------------------------------------------------------------ the cub
        static readonly Vector2[] Turning = { new(0,6), new(Chill.Leap-.10f,14), new(Chill.Down,40), new(Chill.Down+.16f,40), new(Chill.Down+.46f,-58), new(Chill.Circle-.06f,-66), new(20,-66) };
        static readonly Vector2[] Beside = { new(0,0), new(Chill.Itch+.18f,0), new(Chill.Itch+.32f,-22), new(Chill.Leap-.10f,-10), new(Chill.Leap,0), new(Chill.Down+.2f,0), new(Chill.Down+.46f,-50), new(Chill.Circle-.10f,-50), new(Chill.Circle+.16f,16), new(Chill.Lie,18), new(Chill.Asleep-.06f,136) };
        static readonly Vector2[] Upward = { new(0,12), new(Chill.Itch+.18f,12), new(Chill.Itch+.32f,34), new(Chill.Leap-.14f,20), new(Chill.Leap,0), new(Chill.Down,-8), new(Chill.Down+.46f,42), new(Chill.Circle-.12f,44), new(Chill.Circle+.16f,-14), new(Chill.Lie,-10), new(Chill.Lie+.36f,10), new(Chill.Asleep,-7) };
        static readonly Vector2[] Tipped = { new(0,0), new(Chill.Itch+.18f,0), new(Chill.Itch+.32f,17), new(Chill.Leap-.10f,0), new(Chill.Down+.40f,0), new(Chill.Down+.56f,-18), new(Chill.Circle-.10f,-18), new(Chill.Circle,0), new(Chill.Lie,0), new(Chill.Asleep,12) };
        /// <summary>The turn before it lies down: once round.</summary>
        static float Round(float t) => 384*Part(Chill.Circle,Chill.Lie,t)-14*Mathf.Sin(Part(Chill.Circle,Chill.Lie,t)*Tau);
        /// <summary>It sits in his hands and goes with them until it jumps, from where they are then (Perch).</summary>
        Vector3 Where(float t,Vector3 bowl)
        {
            if (t<Chill.Leap) return bowl+new Vector3(0,.016f,.018f);
            if (t<Chill.Down)
            {
                float u=Part(Chill.Leap,Chill.Down,t);
                return Hop(Perch,Bed,u*(.94f+.06f*u),.40f)+new Vector3(-.02f,-.22f,0)*(4*u*(1-u));   // out over his hands, not through them
            }
            float a=(Curve(Turning,t)-Round(t))*Mathf.Deg2Rad;
            return Bed+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*(.070f*Ease(Chill.Circle,Chill.Circle+.25f,t)*(1-Ease(Chill.Lie-.20f,Chill.Lie+.15f,t)));
        }
        void Rest(float t,Vector3 bowl)
        {
            float a=t-Chill.Itch;
            if (a<=0) { Ember(t); return; }
            // Out of the flame with a little too much spring.
            float small=.60f*Ease(0,.20f,a)*(1+.22f*Mathf.Exp(-a*7)*Mathf.Sin(a*24)), grow=Mathf.Lerp(small,1.08f,Ease(Chill.Leap,Chill.Down-.06f,t));
            grow*=1-Ease(Chill.Out,Chill.Out+.38f,t);
            var p=Where(t,bowl);
            var speed=(Where(t+.02f,bowl)-Where(t-.02f,bowl))/.04f;
            float walk=Ease(Chill.Circle-.02f,Chill.Circle+.12f,t)*(1-Ease(Chill.Lie-.12f,Chill.Lie+.04f,t));
            // On its feet it shuffles round to look at him.
            float shuffle=Bump(Chill.Down+.14f,Chill.Down+.50f,t);
            float fly=Ease(Chill.Leap-.01f,Chill.Leap+.08f,t)*(1-Ease(Chill.Down-.09f,Chill.Down+.01f,t)), curl=Ease(Chill.Lie+.02f,Chill.Asleep-.04f,t);
            float shut=Mathf.Max(Ease(Chill.Asleep-.34f,Chill.Asleep-.02f,t)-.0f,Bump(5.98f,6.10f,t));
            shut=Mathf.Max(shut,Bump(7.40f,7.52f,t));
            shut=Mathf.Max(shut,.75f*Ease(Chill.Lie-.05f,Chill.Lie+.2f,t));
            float low=.9f*Ease(Chill.Leap-.20f,Chill.Leap-.05f,t)*(1-Ease(Chill.Leap-.03f,Chill.Leap+.05f,t))+1.1f*Ease(Chill.Down-.03f,Chill.Down+.06f,t)*(1-Ease(Chill.Down+.08f,Chill.Down+.28f,t))+.8f*Ease(Chill.Lie-.12f,Chill.Lie+.22f,t);
            var c=new Stance {
                at=p, speed=t<Chill.Down ? speed : Vector3.zero, time=t, grow=grow, heading=Curve(Turning,t)-Round(t), flying=fly, curl=curl, low=low,
                sit=(1-Ease(Chill.Leap-.06f,Chill.Leap+.05f,t))+Ease(Chill.Down+.44f,Chill.Down+.62f,t)*(1-Ease(Chill.Circle-.14f,Chill.Circle+.04f,t)),
                walk=Mathf.Max(walk,.7f*shuffle), stride=Part(Chill.Circle,Chill.Lie,t)*3.6f+Part(Chill.Down+.14f,Chill.Down+.50f,t)*1.2f,
                aside=Curve(Beside,t), raised=Curve(Upward,t), tilted=Curve(Tipped,t), shut=shut,
                wag=.35f+.65f*Ease(Chill.Down+.3f,Chill.Down+.6f,t)*(1-Ease(Chill.Circle,Chill.Circle+.4f,t)) };
            float dim=1-Ease(Chill.Out,Chill.Out+.45f,t), beat=1+.16f*Mathf.Sin(t*2.7f)*curl;
            if (t>Chill.Leap) Glow(new Vector3(p.x,p.y,.02f),.50f,.42f*Ease(Chill.Leap,Chill.Down,t)*(1-.7f*Mathf.Clamp01(p.z))*dim*beat,t*Mathf.Lerp(1,.15f,curl));
            Halo(p+Up*(.12f*grow),.27f*grow,.15f*dim*beat);
            Impact(t,(t-Chill.Down)*1.5f,p+Up*.012f,.26f);
            Cub(c);
            Tracks(t);
            Dreams(t);
            Ember(t);
        }
        /// <summary>Small flames that it leaves in the air as it jumps.</summary>
        void Tracks(float t)
        {
            for (int i=1;i<=7;i++)
            {
                float born=(Mathf.Floor(t/.06f)-i+1)*.06f, age=t-born, x=age/.42f;
                if (x>=1 || born<Chill.Leap+.04f || born>Chill.Down) continue;
                float seed=Mathf.Round(born/.06f)*1.7f, size=(1-x)*Mathf.Min(1,.4f+age*9);
                Tongue(Where(born,Perch)+Up*(.055f+.08f*age)+new Vector3(Mathf.Sin(seed*3),Mathf.Cos(seed*5),0)*.018f,.022f*size,.10f*size,seed,t,.25f+.75f*x);
            }
        }
        /// <summary>While it sleeps every breath sends up a spark.</summary>
        void Dreams(float t)
        {
            for (int i=0;i<2;i++)
            {
                float born=Chill.Asleep+.12f+i*.98f, x=(t-born)/1.15f;
                if (x<=0 || x>=1) continue;
                var p=Bed+new Vector3(.055f+.030f*Mathf.Sin(x*6),-.17f,.10f+.26f*x);
                float r=.0125f*Mathf.Sin(Mathf.Min(1,x*1.35f+.06f)*Mathf.PI*.93f);
                Halo(p,.045f,.30f*(1-x));
                Bead(p,(-view).normalized,Up,r,r*1.15f,Heat(.12f+.4f*x));
            }
        }
        /// <summary>What is left of it goes up and out.</summary>
        void Ember(float t)
        {
            float a=t-Chill.Out-.10f;
            if (a<0) return;
            Wisps(a,Bed+Up*.10f,t,.72f,5);
            float x=a/(Chill.Gone-Chill.Out-.10f);
            if (x>=1) return;
            var p=Bed+new Vector3(-.05f*Mathf.Sin(x*5),-.06f,.10f+.62f*x);
            float r=.017f*(1-x*x)*Mathf.Min(1,a/.12f);
            Halo(p,.11f,.34f*(1-x));
            Bead(p,(-view).normalized,Up,r,r*1.3f,Heat(.05f+.5f*x));
        }
        /// <summary>A few curls of fire that go up and out.</summary>
        void Wisps(float a,Vector3 middle,float t,float size=1,int count=7)
        {
            if (a<0) return;
            for (int i=0;i<count;i++)
            {
                float an=i*2.4f, life=.42f+.05f*(i%4), x=a/life;
                if (x>=1) continue;
                float go=1-Mathf.Exp(-a*8), r=size*.040f*Mathf.Min(1,.4f+a/.06f)*(1-Mathf.Pow(x,1.5f))*(1-.05f*i);
                var p=middle+(new Vector3(Mathf.Cos(an),Mathf.Sin(an)*.8f,0)*(.04f+.12f*go*(.5f+.06f*i))+Up*(-.08f+.03f*(i%3)+.24f*a+.35f*a*a))*size;
                Tongue(p,r,r*4.2f,i*1.3f,t,x);
            }
        }
    }
}
