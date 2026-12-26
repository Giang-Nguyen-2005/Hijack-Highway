using System.Collections.Generic;
using UnityEngine;

namespace HijackHighway.UI
{
    /// <summary>
    /// The fire of Kitsune_LobbyDecoy (KitsuneDecoy.cs plays the officer, with a clip made together with his): the officer jumps on Kitsune and closes his
    /// arms on a flame. A fox of fire slips out of them, runs round behind him and leaps back to the old place, where it bursts into Kitsune. He snaps his
    /// fingers, a spark flies over, and the officer's cap burns until he has run out of the picture.
    /// </summary>
    internal sealed partial class KitsuneFlames
    {
        internal const string Decoy="Kitsune_LobbyDecoy";
        const float Vanish=4.93f, Slip=5.32f, Return=6.65f, Click=7.40f, Lit=Click+.24f;   // seconds of both clips

        // Out of the arms of the officer, who has stopped at (.88,-.71), round behind him and Kitsune's own place, and up.
        static readonly Track Escape=new(new Vector3[] {
            new(.80f,-.74f,.54f), new(1.02f,-1.03f,.60f), new(1.26f,-.98f,.30f), new(1.34f,-.60f,0), new(1.14f,-.24f,0), new(.78f,0,0), new(.36f,.26f,0),
            new(-.10f,.40f,0), new(-.50f,.12f,0), new(-.46f,-.34f,0), new(-.14f,-.50f,.08f), new(.05f,-.26f,.50f), new(.05f,0,.72f), new(.05f,.25f,.60f) },2.9f,9.4f,12);

        Transform cap, leftArm, rightArm;                          // of the officer
        readonly List<Vector4> burning=new(64);                    // where the cap was, w = when

        /// <summary>The officer he plays with, or nobody.</summary>
        internal void Meet(Transform hat,Transform left,Transform right) { cap=hat; leftArm=left; rightArm=right; }

        static bool Vanished(float t) => t>Vanish+.03f && t<Return;

        void Fool(float t)
        {
            var middle=Local(hips.position);
            middle.z=Middle.z;
            var floor=new Vector3(middle.x,middle.y,.02f);
            // Light on the road first: the flames are drawn over it.
            if (t>Ignite && t<Vanish) Glow(floor+new Vector3(-.12f,-.18f,0),.62f,.20f*Ease(Ignite,Ignite+.25f,t),t);
            Glow(floor,1.15f,.55f*Flash(t,Vanish-.05f,.75f),t);
            Glow(floor,1.05f,.50f*Flash(t,Return-.05f,.70f),t);
            if (t<Vanish+.35f) Juggle(t,Vanish-.10f);
            Smoke(t,t-(Vanish-.07f),middle,0,1);
            Shatter(t-Vanish,middle,3);
            Embrace(t);
            Run(t);
            Smoke(t,t-(Return-.07f),middle,15,.88f);
            if (t>Return-.05f) { Shatter(t-Return,middle,4); Impact(t,t-Return,floor); }
            Sign(t-Click);
            Spark(t);
            Burning(t);
        }

        /// <summary>1 at once, then fading.</summary>
        static float Flash(float t,float from,float life) { float x=(t-from)/life; return x<=0 || x>=1 ? 0 : Ease(0,.10f,x)*(1-x)*(1-x); }

        /// <summary>Blue light on the road.</summary>
        void Glow(Vector3 at,float r,float strength,float t)
        {
            if (strength<.01f) return;
            const int n=20;
            strength*=1+.10f*Mathf.Sin(t*21)+.06f*Mathf.Sin(t*34+1);
            int first=flames.Count;
            flames.Point(at,.52f,strength);
            for (int ring=1;ring<=2;ring++)
                for (int i=0;i<n;i++)
                {
                    float an=i*Tau/n;
                    flames.Point(at+new Vector3(Mathf.Cos(an),Mathf.Sin(an),0)*(r*(ring==1 ? .48f : 1)),ring==1 ? .72f : 1,ring==1 ? strength*.42f : 0);
                }
            for (int i=0;i<n;i++)
            {
                int a=first+1+i, b=first+1+(i+1)%n;
                flames.Tri(first,a,b);
                flames.Quad(a,a+n,b+n,b);
            }
        }

        /// <summary>What he holds: it draws together and becomes the fox.</summary>
        void Embrace(float t)
        {
            float x=(t-Vanish-.06f)/(Slip+.14f-Vanish);
            if (x<=0 || x>=1 || !leftArm || !rightArm) return;
            var p=(Local(leftArm.position)+Local(rightArm.position))*.5f;
            float left=1-x*x*x;
            Tongue(p-Up*.06f,.115f*left,.48f*left,1.3f,t,x*.5f);
            Tongue(p+new Vector3(.07f,0,-.05f),.075f*left,.34f*left,4.1f,t,x*.7f);
            Tongue(p+new Vector3(-.07f,.02f,-.05f),.075f*left,.32f*left,5.9f,t,x*.7f);
        }

        void Run(float t)
        {
            if (t<Slip || t>Return+.35f) return;
            track=Escape;
            float x=Mathf.Clamp01((t-Slip)/(Return-Slip)), s=Escape.total*(.80f*x+.20f*x*x);
            if (t<Return)
            {
                var under=Escape.At(s-.35f);
                Glow(new Vector3(under.x,under.y,.02f),.55f,.38f*Ease(0,.2f,x)*(1-.7f*Mathf.Clamp01(under.z)),t);
            }
            Trail(s,t,1-Ease(Return,Return+.35f,t),Mathf.Max(0,t-Return)*2);
            if (t<Return+.02f) Fox(s,t,Ease(Slip,Slip+.16f,t));
        }

        static readonly float[] CometAt={0,.06f,.16f,.45f,1}, CometWide={.25f,.85f,1,.42f,.04f};
        /// <summary>From his fingers to the cap.</summary>
        void Spark(float t)
        {
            float x=(t-Click-.02f)/(Lit-Click-.02f);
            if (x<=0 || !cap) return;
            var to=Local(cap.position)+Up*.06f;
            if (x<1)
            {
                var from=Local(knuckle ? knuckle.position : hand.position)+Up*.05f;
                Vector3 Way(float k) => Vector3.Lerp(from,to,k)+Up*(.95f*k*(1-k));
                var p=Way(x);
                // A small comet: round in front, a thin wavering tail along the arc.
                const int n=9, sides=6;
                int first=body.Count;
                for (int i=0;i<n;i++)
                {
                    float w=i/(n-1f), k=x-.55f*w*Mathf.Min(1,x*1.8f);
                    var way=(Way(k+.02f)-Way(k-.02f)).normalized;
                    var side=Vector3.Cross(way,Vector3.up).normalized;
                    float wide=.046f*Along(CometAt,CometWide,w);
                    body.Ring(Way(k)+Up*(.020f*w*Mathf.Sin(w*11-t*46)),side,Vector3.Cross(side,way),wide,wide,.95f*w,1,sides);
                }
                body.Tube(first,n,sides);
                Glow(new Vector3(p.x,p.y,.02f),.45f,.16f,t);
                return;
            }
            Shatter((t-Lit)*1.5f,to,4,.55f);
        }

        /// <summary>Foxfire on the cap: it leans back as he runs and leaves small flames behind.</summary>
        void Burning(float t)
        {
            if (!cap || t<Lit) { burning.Clear(); return; }
            var p=Local(cap.position)+Up*.02f;
            if (burning.Count>0 && burning[^1].w>=t) burning.Clear();
            burning.Add(new Vector4(p.x,p.y,p.z,t));
            while (burning.Count>1 && burning[1].w<=t-.5f) burning.RemoveAt(0);
            var before=Before(t-.08f);
            var lean=Vector3.ClampMagnitude((p-before)*-1.1f,.20f);
            lean.z*=.35f;
            float g=Ease(Lit,Lit+.14f,t)*(1.55f+.45f*Flash(t,Lit+.05f,.5f)+.35f*Ease(8.1f,8.5f,t));
            Glow(new Vector3(p.x,p.y,.02f),.72f,.30f*Ease(Lit,Lit+.14f,t),t);
            Lick(p,lean,g,t,0,.056f,.20f,0,0,13);
            Lick(p,lean,g,t,1,.040f,.14f,.058f,.012f,17);
            Lick(p,lean,g,t,2,.038f,.13f,-.058f,.016f,15);
            Lick(p,lean,g,t,3,.034f,.12f,.012f,-.054f,19);
            Lick(p,lean,g,t,4,.034f,.11f,-.014f,.058f,16);
            for (int i=1;i<=4;i++)
            {
                float age=i*.10f, x=age/.5f;
                if (t-age<burning[0].w) break;
                var q=Before(t-age);
                if ((q-p).sqrMagnitude<.02f) continue;             // only while he runs
                Tongue(q+Up*(.10f+.35f*age),.040f*(1-x),.19f*(1-x),i*2.1f,t,x);
            }
        }
        Vector3 Before(float when)
        {
            for (int i=burning.Count-1;i>0;i--)
                if (burning[i-1].w<=when) return Vector3.Lerp(burning[i-1],burning[i],Mathf.InverseLerp(burning[i-1].w,burning[i].w,when));
            return burning[0];
        }
    }
}
