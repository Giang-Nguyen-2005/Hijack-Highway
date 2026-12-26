using System.Collections.Generic;
using UnityEngine;

namespace HijackHighway.UI
{
    /// <summary>A small fox of fire that he plays with (KitsuneFlames.Warm.cs): faceted, on short legs, with a flame for a tail. It walks, sits, jumps, and sleeps curled up.</summary>
    internal sealed partial class KitsuneFlames
    {
        static float Part(float a,float b,float x) => Mathf.Clamp01((x-a)/(b-a));
        static float Bump(float a,float b,float x) { float u=Part(a,b,x); return 4*u*(1-u); }
        static Vector3 Hop(Vector3 a,Vector3 b,float u,float high) => Vector3.Lerp(a,b,u)+Up*(4*high*u*(1-u));
        /// <summary>Through marks of (time, value), resting at every mark.</summary>
        static float Curve(Vector2[] keys,float t)
        {
            if (t<=keys[0].x) return keys[0].y;
            for (int i=1;i<keys.Length;i++)
                if (t<keys[i].x) return Mathf.Lerp(keys[i-1].y,keys[i].y,Ease(keys[i-1].x,keys[i].x,t));
            return keys[^1].y;
        }

        /// <summary>How it stands. Angles in degrees; a heading of 0 looks out of the picture, 90 to his left.</summary>
        struct Stance
        {
            internal Vector3 at, speed;                            // under the middle of its body
            internal float heading, grow, time;
            internal float sit, low, curl;                         // 0-1: on its haunches, gathered or giving way, curled up
            internal float walk, stride, flying;                   // 0-1 how much it walks, how far it has come in steps, 0-1 in the air
            internal float aside, raised, tilted, shut, wag;       // the head beside the body; the eyes; the tail
        }

        // Its body: distances from the middle of the body, forward and up, half width, half height.
        static readonly Vector4[] Standing = { new(-.150f,.150f,.018f,.020f), new(-.118f,.152f,.048f,.047f), new(-.060f,.154f,.053f,.050f), new(0,.150f,.052f,.050f), new(.062f,.158f,.057f,.057f), new(.110f,.196f,.041f,.043f), new(.138f,.228f,.033f,.034f) };
        static readonly Vector4[] Seated = { new(-.108f,.034f,.020f,.020f), new(-.084f,.062f,.062f,.056f), new(-.056f,.104f,.062f,.058f), new(-.024f,.146f,.054f,.052f), new(.010f,.186f,.054f,.053f), new(.028f,.230f,.040f,.041f), new(.042f,.260f,.033f,.034f) };
        // Asleep: degrees round the ring that it makes (0 to its rump, on over the back), distance from the middle, height, thickness.
        static readonly Vector4[] Curled = { new(-14,.080f,.044f,.026f), new(22,.080f,.056f,.055f), new(58,.082f,.061f,.061f), new(94,.082f,.063f,.061f), new(130,.082f,.062f,.059f), new(166,.082f,.060f,.050f), new(196,.082f,.066f,.040f) };
        // Its head: forward from the middle, half width, half height, height of the centre.
        static readonly Vector4[] Skull = { new(-.066f,.020f,.020f,.004f), new(-.044f,.055f,.049f,.006f), new(-.008f,.068f,.059f,.008f), new(.026f,.060f,.047f,.002f), new(.046f,.034f,.029f,-.012f), new(.078f,.018f,.016f,-.018f), new(.094f,.006f,.006f,-.014f) };
        static readonly float[] BrushWide={.018f,.030f,.045f,.055f,.055f,.044f,.025f,.003f};
        static readonly Vector3 Ink=new(.006f,.012f,.050f);

        struct Look { internal Vector3 middle, ahead, side, top; }
        readonly Vector3[] line=new Vector3[7];
        readonly Vector2[] wide=new Vector2[7];
        void Cub(in Stance c)
        {
            if (c.grow<=.02f) return;
            float t=c.time, a=c.heading*Mathf.Deg2Rad, grow=c.grow, sit=c.sit;
            var level=new Vector3(Mathf.Sin(a),-Mathf.Cos(a),0);
            var side=Vector3.Cross(level,Up).normalized;
            float over=Mathf.Sqrt(c.speed.x*c.speed.x+c.speed.y*c.speed.y), nose=c.flying*Mathf.Clamp(Mathf.Atan2(c.speed.z,over+.6f)*.75f,-.75f,.85f);
            var f=level*Mathf.Cos(nose)+Up*Mathf.Sin(nose);
            var u=Vector3.Cross(side,f);
            float step=c.stride*Tau, breath=1+.045f*Mathf.Sin(t*2.7f)*c.curl;
            var pivot=c.at+Up*(.13f*grow);
            for (int i=0;i<7;i++)
            {
                var q=Standing[i]+(Seated[i]-Standing[i])*sit;
                float fore=i/6f, z=q.y-c.low*(.062f-.018f*fore)*(1-sit*.5f)+c.walk*.006f*Mathf.Sin(step*2+fore*2);
                float x=q.x*(1+.10f*c.flying);
                var on=pivot+(f*x+u*(z-.13f)+side*(c.walk*.010f*Mathf.Sin(step+fore*2.4f)))*grow;
                var ring=Curled[i];
                float an=ring.x*Mathf.Deg2Rad;
                // The ring is laid out for one that lies down looking to his right (-90) and turns with it.
                var lie=c.at+(level*(-ring.y*Mathf.Cos(an))+side*(ring.y*Mathf.Sin(an))+Up*(ring.z*breath))*grow;
                line[i]=Vector3.Lerp(on,lie,c.curl);
                wide[i]=Vector2.Lerp(new Vector2(q.z,q.w),new Vector2(ring.w,ring.w*breath),c.curl)*grow;
            }

            float yaw=a+c.aside*Mathf.Deg2Rad, up=c.raised*Mathf.Deg2Rad+nose*.45f, tilt=c.tilted*Mathf.Deg2Rad;
            var h=new Look();
            var ahead=new Vector3(Mathf.Sin(yaw),-Mathf.Cos(yaw),0);
            var beside=Vector3.Cross(ahead,Up).normalized;
            h.ahead=ahead*Mathf.Cos(up)+Up*Mathf.Sin(up);
            var crown=Vector3.Cross(beside,h.ahead);
            h.side=beside*Mathf.Cos(tilt)+crown*Mathf.Sin(tilt);
            h.top=crown*Mathf.Cos(tilt)-beside*Mathf.Sin(tilt);
            h.middle=line[6]+(h.ahead*.030f+h.top*(.024f+.005f*c.walk*Mathf.Sin(step*2+1)))*grow;
            // Asleep its chin lies on its tail.
            h.middle=Vector3.Lerp(h.middle,c.at+(level*.050f-side*.082f+Up*(.102f+.004f*Mathf.Sin(t*2.7f)))*grow,Ease(.35f,1,c.curl));

            int first=body.Count;
            for (int i=0;i<7;i++)
            {
                var way=(line[Mathf.Min(6,i+1)]-line[Mathf.Max(0,i-1)]).normalized;
                var across_=Vector3.Cross(way,Up).normalized;
                if (across_.sqrMagnitude<.5f) across_=side;
                body.Ring(line[i],across_,Vector3.Cross(across_,way),wide[i].x,wide[i].y,.40f-.18f*i/6f,1,7);
            }
            body.Tube(first,7,7);
            for (int i=1;i<5;i++)                                 // a ridge of small flames
            {
                float lick=.6f+.4f*Mathf.Sin(t*Mathf.Lerp(31,7,c.curl)+i*2.3f);
                var back=(line[i-1]-line[i+1]).normalized;
                var b=line[i]+Up*(wide[i].y*.86f);
                body.Spike(b,b+(Up*(.016f+.020f*lick)+back*(.030f+.018f*lick))*grow,.017f*grow,side,f,.30f,.95f);
            }
            Head(h,grow,t,c.shut);
            Brush(c,f,side,level);
            Paws(c,f,u,side,level,step);
        }

        void Head(Look h,float grow,float t,float shut)
        {
            int first=body.Count;
            Vector3 At3(float x,float y,float z) => h.middle+(h.ahead*x+h.side*y+h.top*z)*grow;
            for (int i=0;i<Skull.Length;i++)
            {
                var q=Skull[i];
                body.Ring(At3(q.x,0,q.w),h.side,h.top,q.y*grow,q.z*grow,i<4 ? .20f-.03f*i : .02f,1,8,Mathf.PI/8);
            }
            body.Tube(first,Skull.Length,8);
            for (int sg=-1;sg<=1;sg+=2)
            {
                float flick=.012f*Mathf.Sin(t*Mathf.Lerp(23,5,shut)+sg);
                body.Spike(At3(-.014f,sg*.040f,.046f),At3(-.036f-.020f*shut,sg*(.066f+.014f*shut+flick*.4f),.142f-.018f*shut+flick*.5f),.030f*grow,h.side,h.ahead,.16f,.85f,1,5);
                body.Spike(At3(.012f,sg*.050f,-.014f),At3(-.034f,sg*.098f,-.034f+flick),.024f*grow,h.top,h.ahead,.16f,.70f);
                // A dark eye with a spark in it; closed it is a line.
                var eye=At3(.0455f-.002f*shut,sg*.034f,.012f-.004f*shut);
                var outward=(h.ahead+h.side*(sg*.55f)+h.top*.12f).normalized;
                if (shut>.7f) { Lash(eye,outward,h.top,grow); continue; }
                Bead(eye,outward,h.top,.0125f*grow,Mathf.Lerp(.0180f,.0050f,shut)*grow,Ink);
                if (shut<.4f) Bead(eye+(outward*.0045f+h.top*.0065f-h.side*.003f)*grow,outward,h.top,.0042f*grow,.0048f*grow,White);
            }
            Bead(At3(.0945f,0,-.012f),h.ahead,h.top,.0085f*grow,.0070f*grow,Ink);
        }
        /// <summary>A closed eye: a thin line that hangs a little.</summary>
        void Lash(Vector3 p,Vector3 outward,Vector3 top,float grow)
        {
            var side=Vector3.Cross(outward,top).normalized;
            top=Vector3.Cross(side,outward);
            int n=body.Count;
            for (int k=-3;k<=3;k++)
            {
                float w=k/3f, thick=.0042f*(1-.75f*w*w);
                var q=p+(outward*(.0055f-.0050f*w*w)+side*(.0185f*w)+top*(.0075f*w*w-.004f))*grow;
                body.Paint(q+top*(thick*grow),Ink,1);
                body.Paint(q-top*(thick*grow),Ink,1);
            }
            for (int k=0;k<6;k++) body.Quad(n+k*2,n+k*2+2,n+k*2+3,n+k*2+1);
        }
        /// <summary>A small six-sided gem.</summary>
        void Bead(Vector3 p,Vector3 outward,Vector3 top,float w,float hgt,Vector3 tint)
        {
            var side=Vector3.Cross(outward,top).normalized;
            top=Vector3.Cross(side,outward);
            int n=body.Count;
            body.Paint(p+outward*(w*.55f),tint,1);
            for (int j=0;j<6;j++) { float an=j*Tau/6; body.Paint(p+side*(Mathf.Cos(an)*w)+top*(Mathf.Sin(an)*hgt)-outward*(w*.4f),tint,1); }
            for (int j=0;j<6;j++) body.Tri(n,n+1+j,n+1+(j+1)%6);
        }

        /// <summary>The tail: a flame that lags behind; asleep it lies round in front.</summary>
        void Brush(in Stance c,Vector3 f,Vector3 side,Vector3 level)
        {
            const int n=8;
            float t=c.time, grow=c.grow, start=Mathf.Lerp(18,-4,c.sit), quick=Mathf.Lerp(1,.25f,c.curl);
            var p=line[0];
            var drag=Vector3.ClampMagnitude(c.speed*-.018f,.030f)*grow;
            Vector3 way=-f;
            for (int i=0;i<n;i++)
            {
                float w=i/(n-1f), rise=(start+100*Mathf.Pow(w,1.2f))*Mathf.Deg2Rad;
                way=(-f*Mathf.Cos(rise)+Up*Mathf.Sin(rise)+side*(w*(.75f*c.wag*Mathf.Sin(t*17-w*2.2f)+.28f*Mathf.Sin(t*7-w*3)))).normalized;
                if (i>0) p+=way*(.042f*grow)+drag*w;
                float an=(-18-21.5f*i)*Mathf.Deg2Rad, r=Mathf.Lerp(.086f,.128f,Mathf.Min(1,w*2.2f));
                var lie=c.at+(level*(-r*Mathf.Cos(an))+side*(r*Mathf.Sin(an))+Up*(.036f+.004f*Mathf.Sin(t*2.7f-w)))*grow;
                tail[i]=Vector3.Lerp(p,lie,c.curl);
            }
            int first=body.Count;
            for (int i=0;i<n;i++)
            {
                float w=i/(n-1f);
                way=(tail[Mathf.Min(n-1,i+1)]-tail[Mathf.Max(0,i-1)]).normalized;
                var across_=Vector3.Cross(way,Vector3.Cross(side,way)).normalized;
                if (c.curl>.5f || across_.sqrMagnitude<.5f) across_=Vector3.Cross(way,Up).normalized;
                float r=BrushWide[i]*(1+.10f*Mathf.Sin(t*27*quick-i*1.7f))*Mathf.Lerp(1,.72f,c.curl)*grow;
                body.Ring(tail[i],across_,Vector3.Cross(across_,way),r,r*.94f,.32f+.72f*w,1,7,t*1.5f*quick);
                if (i>1 && i<n-1 && c.curl<.6f)
                {
                    float lick=.6f+.4f*Mathf.Sin(t*36*quick+i*2.1f);
                    var o=(across_*Mathf.Cos(i*2.4f)+Vector3.Cross(across_,way)*Mathf.Sin(i*2.4f)).normalized;
                    spikes.Add((tail[i]+o*(r*.72f),tail[i]+o*(r+(.012f+.018f*lick)*grow*(1-c.curl/.6f))+(way*(.040f+.030f*lick)+Up*.010f)*grow,w));
                }
            }
            body.Tube(first,n,7);
            foreach (var (foot,tip,w) in spikes) body.Spike(foot,tip,.017f*grow,side,Up,.42f+.4f*w,1);
            spikes.Clear();
        }
        readonly Vector3[] tail=new Vector3[8];
        readonly List<(Vector3 foot,Vector3 tip,float w)> spikes=new(8);

        void Paws(in Stance c,Vector3 f,Vector3 u,Vector3 side,Vector3 level,float step)
        {
            if (c.curl>.92f) return;                               // under it
            float g=c.grow, thin=1-.6f*c.curl;
            for (int hind=0;hind<2;hind++)
                for (int sg=-1;sg<=1;sg+=2)
                {
                    int k=hind==1 ? 1 : 4;
                    var hip=line[k]+(side*(sg*(hind==1 ? .034f : .030f))-u*.018f)*g;
                    float q=step+(hind==1 ? 1.6f : 0)+(sg>0 ? Mathf.PI : 0), stand=hind==1 ? -.112f : .066f, seat=hind==1 ? .004f : .050f;
                    var foot=c.at+(level*(Mathf.Lerp(stand,seat,c.sit)+c.walk*.036f*Mathf.Cos(q))+side*(sg*Mathf.Lerp(.033f,hind==1 ? .056f : .026f,c.sit))+Up*(.012f+c.walk*.030f*Mathf.Max(0,-Mathf.Sin(q))))*g;
                    foot=Vector3.Lerp(foot,hip+(f*(hind==1 ? -.105f : .100f)-u*(hind==1 ? .070f : .055f))*g,c.flying);
                    foot=Vector3.Lerp(foot,new Vector3(line[k].x,line[k].y,c.at.z+.020f*g),c.curl);
                    float bone=.078f*g;
                    var d=foot-hip;
                    float len=Mathf.Min(d.magnitude,bone*2-.002f*g);
                    d.Normalize();
                    foot=hip+d*len;
                    var bend=hind==1 ? f : -f;
                    bend=(bend-d*Vector3.Dot(bend,d)).normalized;
                    var knee=hip+d*(len*.5f)+bend*(Mathf.Sqrt(Mathf.Max(0,bone*bone-len*len*.25f))*thin);
                    float thigh=(hind==1 ? Mathf.Lerp(.036f,.046f,c.sit) : .028f)*thin*g, shin=thin*g;
                    int leg=body.Count;
                    body.Ring(hip,side,f,thigh*.8f,thigh,.28f,1,5);
                    body.Ring(knee,side,f,Mathf.Lerp(.019f,hind==1 ? .032f : .019f,c.sit)*shin,.021f*shin,.45f,1,5);
                    body.Ring(foot,side,f,.0155f*shin,.017f*shin,.78f,1,5);
                    body.Ring(foot+(level*.026f-Up*.002f)*shin,side,Up,.013f*shin,.010f*shin,.88f,1,5);
                    body.Tube(leg,4,5);
                }
        }
    }
}
