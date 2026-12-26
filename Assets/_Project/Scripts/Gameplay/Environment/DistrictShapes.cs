using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    // Rounded and sloped low-poly pieces shared by Blossom Street, Snow Pass and Red Canyon.
    // Light is painted into the faces, so none of this needs a lit shader.
    internal sealed partial class DistrictMesh
    {
        // Same number for the same block and slot, so a recycled block looks as it did before.
        private float Rand(int slot)
        {
            float v=Mathf.Sin(slot*12.9898f+seed*78.233f)*43758.547f;
            return v-Mathf.Floor(v);
        }

        private static int Blend(int a,int b,float t)
        {
            t=Mathf.Clamp01(t);
            int r=(int)Mathf.Lerp((a>>16)&255,(b>>16)&255,t);
            int g=(int)Mathf.Lerp((a>>8)&255,(b>>8)&255,t);
            return r<<16 | g<<8 | (int)Mathf.Lerp(a&255,b&255,t);
        }

        // 0 = turned away from the light, 1 = facing it. Matches the fixed side values of Box.
        private static float Sun(Vector3 a,Vector3 b,Vector3 c)
        {
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            if(n.y<0) n=-n;
            return Mathf.Clamp01(.34f+.52f*n.y+.34f*n.x-.22f*n.z);
        }

        private void Facet(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int dark,int light,byte mode=0)
        {
            Vector3 k=(c-b).sqrMagnitude<.0001f ? d : c;
            Face(a,b,c,d,Blend(dark,light,Sun(a,b,k)),1,mode);
        }

        // Box without the back, far side and floor: only what the road can see.
        private void Slab(int s,float x,float y,float z,float w,float h,float l,int color,byte mode=0)
        {
            Vector3 a=P(x-w/2,y,z-l/2), b=a+Vector3.right*w, f=Vector3.forward*l, u=Vector3.up*h;
            Face(a+u,b+u,b+u+f,a+u+f,color,1,mode);
            Face(a,b,b+u,a+u,color,.89f,mode);
            if(s<0) Face(b,b+f,b+f+u,b+u,color,.96f,mode);
            else Face(a+f,a,a+u,a+f+u,color,.74f,mode);
        }

        // Ring of a many-sided column. bottom and top may differ in size and height.
        private void Ring(Vector3 low,float r0,Vector3 high,float r1,int sides,int dark,int light,
            byte mode=0,float turn=0)
        {
            for(int i=0;i<sides;i++)
            {
                float a=turn+i*2*Mathf.PI/sides, b=turn+(i+1)*2*Mathf.PI/sides;
                var u=P(Mathf.Cos(a),0,Mathf.Sin(a));
                var v=P(Mathf.Cos(b),0,Mathf.Sin(b));
                // Sideways light for upright rings, where the facet normal alone looks flat.
                var m=u+v;
                float sun=Mathf.Clamp01(.52f+.23f*m.x-.16f*m.z+(r0-r1)*.12f);
                Face(low+u*r0,low+v*r0,high+v*r1,high+u*r1,Blend(dark,light,sun),1,mode);
            }
        }

        private void Cap(Vector3 centre,float r,int sides,int color,byte mode=0,float turn=0)
        {
            for(int i=0;i<sides;i+=2)
            {
                Vector3 At(int k)
                {
                    float a=turn+k*2*Mathf.PI/sides;
                    return centre+P(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                }
                Face(centre,At(i),At(i+1),At(Mathf.Min(i+2,sides)),color,1,mode);
            }
        }

        // Uneven strip along the kerb: snow, sand or fallen petals. Both ends meet the next block.
        private void Drift(int s,float outer,float reach,float y,int color,int slot)
        {
            float Edge(int i) => i==0 || i==8 ? reach*.55f : reach*(.18f+.82f*Rand(slot+i*3+(s>0 ? 1 : 0)));
            for(int i=0;i<8;i++)
                Face(P(s*outer,y,2.5f*i),P(s*(outer-Edge(i)),y,2.5f*i),
                    P(s*(outer-Edge(i+1)),y,2.5f*i+2.5f),P(s*outer,y,2.5f*i+2.5f),color,1,Pavement);
        }

        // Hipped roof with a hollow slope and lifted corners. The ridge runs along the road.
        private void HipRoof(float x,float y,float z,float w,float l,float h,int dark,int light,int edge,float lift=.3f,int ribs=6)
        {
            float hw=w*.5f, hl=l*.5f, mw=hw*.52f, ml=hl-hw*.48f, rl=Mathf.Max(.05f,hl-hw*.86f), my=y+h*.34f;
            Vector3 E(int i,int j) => P(x+i*hw,y+lift,z+j*hl);
            Vector3 M(int i,int j) => P(x+i*mw,my,z+j*ml);
            int full=ribs;
            for(int i=-1;i<=1;i+=2)
            {
                // The slope behind the ridge is barely seen from the road.
                ribs=i*x>12 ? 2 : full;
                for(int k=0;k<ribs;k++)
                {
                    float a=-1+2f*k/ribs, b=-1+2f*(k+1)/ribs;
                    Vector3 Eave(float t) => P(x+i*hw,y+lift*Mathf.Pow(Mathf.Abs(t),3),z+t*hl);
                    Vector3 p=Eave(a), q=Eave(b), m=P(x+i*mw,my,z+a*ml), n=P(x+i*mw,my,z+b*ml);
                    int tone=k%2==0 ? light : Blend(dark,light,.72f);
                    Facet(p,q,n,m,dark,tone);
                    Facet(m,n,P(x,y+h,z+b*rl),P(x,y+h,z+a*rl),dark,tone);
                    Face(p,q,q-Vector3.up*.17f,p-Vector3.up*.17f,edge,i>0 ? .97f : .8f);
                }
                // Gable ends, towards and away from the driver.
                Vector3 mid=P(x,y,z+i*hl);
                Facet(E(-1,i),mid,P(x,my,z+i*ml),M(-1,i),dark,light);
                Facet(mid,E(1,i),M(1,i),P(x,my,z+i*ml),dark,Blend(dark,light,.78f));
                Facet(M(-1,i),M(1,i),P(x,y+h,z+i*rl),P(x,y+h,z+i*rl),dark,light);
                if(i<0)
                {
                    Face(E(-1,i),mid,mid-Vector3.up*.17f,E(-1,i)-Vector3.up*.17f,edge,.92f);
                    Face(mid,E(1,i),E(1,i)-Vector3.up*.17f,mid-Vector3.up*.17f,edge,.92f);
                }
            }
            Box(x,y+h-.06f,z,.3f,.24f,2*rl+.42f,Blend(dark,light,.35f));
        }

        // A hanging wire between two points, thin and slightly slack.
        private void Wire(Vector3 a,Vector3 b,float slack,int color,float width=.07f)
        {
            Vector3 last=a;
            for(int i=1;i<=4;i++)
            {
                float t=i*.25f;
                Vector3 p=Vector3.Lerp(a,b,t)-Vector3.up*(slack*4*t*(1-t));
                Face(last,p,p+Vector3.up*width,last+Vector3.up*width,color);
                Face(last-Vector3.right*width*.5f,p-Vector3.right*width*.5f,p+Vector3.right*width*.5f,last+Vector3.right*width*.5f,color);
                last=p;
            }
        }

        // Ravine beside the road: a river far below and a stepped far wall.
        private void Ravine(int s,bool last,float depth,int river,byte riverMode,int dark,int light,int top)
        {
            Flat(s*13.4f,-depth,10,8.6f,20,river,riverMode);
            const int Steps=4;
            float x0=s*16.4f;
            for(int k=0;k<Steps;k++)
            {
                float y0=-depth+depth*k/Steps, y1=-depth+depth*(k+1)/Steps;
                int band=k%2==0 ? Blend(dark,light,.45f) : light;
                for(int i=0;i<4;i++)
                {
                    float At(int n) => n==0 || n==4 ? 0 : (Rand(40+k*5+n+(s>0 ? 9 : 0))-.5f)*1.5f;
                    float a=At(i), b=At(i+1);
                    Vector3 p=P(x0+s*(k*1.7f+a),y0,5*i), q=P(x0+s*(k*1.7f+b),y0,5*i+5);
                    Vector3 r=q+P(s*.35f,y1-y0,0), t=p+P(s*.35f,y1-y0,0);
                    Face(p,q,r,t,band,s<0 ? 1 : .8f);
                    Vector3 l0=P(x0+s*((k+1)*1.7f+(k==Steps-1 ? 0 : (Rand(40+(k+1)*5+i+(s>0 ? 9 : 0))-.5f)*1.5f)),y1,5*i);
                    if(i==0) l0.x=x0+s*(k+1)*1.7f;
                    Vector3 l1=P(x0+s*((k+1)*1.7f+(k==Steps-1 || i==3 ? 0 : (Rand(40+(k+1)*5+i+1+(s>0 ? 9 : 0))-.5f)*1.5f)),y1,5*i+5);
                    Face(t,r,l1,l0,Blend(light,top,.55f));
                }
                if(last)
                    Face(P(s*9.3f,y0,19.96f),P(s*(16.4f+k*1.7f+2),y0,19.96f),P(s*(16.4f+k*1.7f+2),y1,19.96f),P(s*9.3f,y1,19.96f),band,.9f);
            }
            Flat(s*(23.2f+12),0,10,24,20,top);
        }
    }
}
