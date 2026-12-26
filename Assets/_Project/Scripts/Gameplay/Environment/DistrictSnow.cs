using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    // Snow Pass: ploughed banks, fir trees, cabins with lit windows, a cable car and a frozen lake.
    internal sealed partial class DistrictMesh
    {
        private const int SnowLight=0xffffff, SnowDark=0xa9c4ea, Red=0xe8413c;

        private void Snow(Vector3 a,Vector3 b,Vector3 c,Vector3 d) => Facet(a,b,c,d,SnowDark,SnowLight);

        private void Fir(float x,float z,float size,int slot,float floor=.1f)
        {
            float turn=Rand(slot)*2;
            Ring(P(x,floor,z),.2f*size,P(x,floor+.8f*size,z),.16f*size,4,0x5a3a38,0x8c5b48);
            for(int i=0;i<3;i++)
            {
                float r=(1.5f-.38f*i)*size, y=floor+(.55f+1.12f*i)*size, h=1.75f*size, m=.44f+.1f*Rand(slot+i);
                var low=P(x,y,z);
                Ring(low,r,low+Vector3.up*h*m,r*(1-m),6,0x1c6a66,0x46b28a,0,turn+i*.5f);
                Ring(low+Vector3.up*h*m,r*(1-m)+.07f*size,low+Vector3.up*h,.02f,6,SnowDark,SnowLight,0,turn+i*.5f);
            }
        }

        private void SnowBank(int s,float height)
        {
            // Ploughed snow between the road and the trees. Heights match at every block seam.
            for(int i=0;i<6;i++)
            {
                float H(int n) => n==0 || n==6 ? height*.7f : height*(.45f+.6f*Rand(90+n+(s>0 ? 7 : 0)));
                float W(int n) => n==0 || n==6 ? .3f : .6f*Rand(110+n+(s>0 ? 7 : 0));
                float z0=i*20f/6, z1=(i+1)*20f/6;
                Vector3 a=P(s*8.66f,.01f,z0), b=P(s*8.66f,.01f,z1);
                Vector3 c=P(s*(9.15f+W(i)),H(i),z0), d=P(s*(9.15f+W(i+1)),H(i+1),z1);
                Vector3 e=P(s*(10.2f+W(i)),H(i)*.92f,z0), f=P(s*(10.2f+W(i+1)),H(i+1)*.92f,z1);
                Snow(a,b,d,c);
                Snow(c,d,f,e);
                Snow(e,f,P(s*11.8f,.12f,z1),P(s*11.8f,.12f,z0));
            }
        }

        private void Peak(float x,float z,float r,float h,int slot,float floor=-.5f)
        {
            const int n=7;
            Vector3 At(int i,float ring,float up,float jitter)
            {
                i%=n;
                float a=i*2*Mathf.PI/n+slot, k=ring*(1-jitter*.5f+jitter*Rand(slot*3+i));
                // Tall and low corners take turns, which makes the snow line jagged.
                return P(x+Mathf.Cos(a)*k,floor+up*(1+.24f*(Rand(slot*5+i+30)-.5f)+(i%2==0 ? .2f : -.2f)),z+Mathf.Sin(a)*k);
            }
            var top=P(x,floor+h,z);
            for(int i=0;i<n;i++)
            {
                Facet(At(i,r,0,.2f),At(i+1,r,0,.2f),At(i+1,r*.62f,h*.44f,.3f),At(i,r*.62f,h*.44f,.3f),0x4a5a86,0x93a6cc);
                Snow(At(i,r*.62f,h*.44f,.3f),At(i+1,r*.62f,h*.44f,.3f),At(i+1,r*.3f,h*.78f,.2f),At(i,r*.3f,h*.78f,.2f));
                Snow(At(i,r*.3f,h*.78f,.2f),At(i+1,r*.3f,h*.78f,.2f),top,top);
            }
        }

        private void Cabin(int s,float z,int v)
        {
            int log=v%3==0 ? 0xa65d3c : v%3==1 ? 0xb8483e : 0x7a5a74, dark=Blend(log,0x2a1d33,.45f);
            float x=s*16.2f;
            Box(x,.05f,z,7,.75f,7.4f,0x7e8ba6);
            Box(x,.8f,z,6.6f,2.9f,7,log);
            for(int i=0;i<5;i++) Box(s*12.86f,1.1f+i*.56f,z,.1f,.12f,7.04f,dark);
            // The gable faces the road; the roof slopes run away from and towards the driver.
            var a=P(s*12.9f,3.7f,z-3.5f);
            var b=P(s*12.9f,3.7f,z+3.5f);
            var c=P(s*12.9f,6.5f,z);
            Face(a,b,c,c,log,.96f);
            for(int j=-1;j<=1;j+=2)
            {
                Vector3 e0=P(s*11.9f,3.05f,z+j*4.5f), e1=P(s*20.2f,3.05f,z+j*4.5f);
                Vector3 r0=P(s*11.9f,6.75f,z), r1=P(s*20.2f,6.75f,z);
                Vector3 up=P(0,.42f,j*.18f);
                Snow(e0+up,e1+up,r1+Vector3.up*.42f,r0+Vector3.up*.42f);
                Face(e0,e1,e1+up,e0+up,j<0 ? 0xe6f0ff : 0xb5cbea);
                Face(e0,e0+up,r0+Vector3.up*.42f,r0,0xf4f9ff);
                Face(e0-Vector3.up*.22f,e0,r0,r0-Vector3.up*.22f,dark);
            }
            for(int i=-1;i<=1;i+=2)
            {
                Box(s*12.8f,1.35f,z+i*2.1f,.12f,1.35f,1.45f,Ivory);
                Box(s*12.72f,1.47f,z+i*2.1f,.08f,1.1f,1.2f,0xffc858,Lit);
                Box(s*12.66f,1.47f,z+i*2.1f,.06f,1.1f,.1f,Ivory);
                Box(x+i*1.6f,1.5f,z-3.56f,1.2f,1.1f,.12f,0xffc858,Lit);
            }
            Box(s*12.78f,.85f,z,.12f,2,1.25f,dark);
            Box(s*12.7f,4.4f,z,.1f,1,1.1f,0xffc858,Lit);
            Box(s*12.3f,3.45f,z,1.2f,.14f,5.4f,dark);
            for(int i=0;i<=6;i++) Box(s*11.75f,3.59f,z-2.6f+i*.867f,.1f,.62f,.12f,Ivory);
            Box(s*11.75f,4.18f,z,.14f,.12f,5.4f,Ivory);
            Box(x+s*1.4f,5.1f,z+1.6f,.95f,2.5f,.95f,0x7e8ba6);
            Box(x+s*1.4f,7.6f,z+1.6f,1.15f,.26f,1.15f,SnowLight);
            Box(s*12.2f,.05f,z,1.5f,.4f,1.7f,0xd7e5f8);
        }

        private void Snowman(float x,float z)
        {
            Ring(P(x,.1f,z),.5f,P(x,.55f,z),.72f,7,SnowDark,SnowLight);
            Ring(P(x,.55f,z),.72f,P(x,1.15f,z),.42f,7,SnowDark,SnowLight);
            Ring(P(x,1.05f,z),.4f,P(x,1.45f,z),.5f,7,SnowDark,SnowLight);
            Ring(P(x,1.45f,z),.5f,P(x,1.9f,z),.2f,7,SnowDark,SnowLight);
            Ring(P(x,1.06f,z),.5f,P(x,1.24f,z),.5f,7,0xb8302f,Red);
            Box(x,1.88f,z,.85f,.08f,.85f,Ink);
            Box(x,1.94f,z,.52f,.42f,.52f,Ink);
            Box(x,1.5f,z-.62f,.1f,.1f,.42f,0xff8a2e);
            for(int i=-1;i<=1;i+=2) Box(x+i*.17f,1.64f,z-.48f,.1f,.1f,.06f,Ink);
        }

        // Pylons and hanging cabins follow the road, well above the parked snow.
        private void CableCar(int s,float x,int index)
        {
            Box(x,0,10,.52f,8.6f,.52f,0x55688f);
            Box(x,8.35f,10,3.1f,.3f,.4f,Red);
            Box(x,8.62f,10,3.2f,.16f,.5f,SnowLight);
            for(int j=-1;j<=1;j+=2)
            {
                float line=x+j*1.4f;
                Box(line,8.24f,10,.07f,.07f,20,Ink);
                float z=j<0 ? 4+(index%3)*1.2f : 15-(index%3)*1.4f;
                int hue=(index+j+3)%3==0 ? Red : (index+j+3)%3==1 ? 0xffb52e : 0x18a7a7;
                Box(line,6.9f,z,.09f,1.36f,.09f,Ink);
                Box(line,5.15f,z,1.55f,.72f,2,hue);
                Box(line,5.87f,z,1.45f,.62f,1.9f,0x9fe4f7);
                Box(line,6.49f,z,1.62f,.2f,2.06f,hue);
                Box(line,6.69f,z,1.5f,.16f,1.94f,SnowLight);
            }
        }

        private void SnowPole(int s,float z)
        {
            for(int k=0;k<5;k++) Box(s*8.5f,.02f+k*.42f,z,.13f,.42f,.13f,k%2==0 ? Red : SnowLight);
        }

        private void SnowEdge(int s)
        {
            Flat(s*7.76f,.014f,10,.115f,20,Ivory,Pavement);
            Drift(s,8.7f,1.02f,.02f,0xeaf3ff,3);
            for(int i=0;i<2;i++) SnowPole(s,5+10*i);
        }

        private void SnowSide(int s,int index)
        {
            int side=s>0 ? 1 : 0, block=seed%11;
            SnowEdge(s);
            Flat(s*24.6f,.06f,10,32,20,0xe9f2ff);
            SnowBank(s,1.05f);
            bool lift=s<0;
            if(lift) CableCar(s,s*13.2f,index);
            int kind=(block*2+side*3)%5;
            if(kind==0 || kind==3)
            {
                Cabin(s,lift ? 10 : 7.5f,block+side);
                Fir(s*(lift ? 19.5f : 12.4f),17.4f,1.15f,3);
                Fir(s*17.4f,17.9f,1.5f,5);
                if(!lift) Snowman(s*12.6f,13.4f);
                else Fir(s*17,2.6f,1.3f,8);
            }
            else if(kind==1)
            {
                Peak(s*21,10,8.4f,13+3*Rand(4),2+side);
                Peak(s*16,16.5f,3.6f,4.6f,7+side);
                for(int i=0;i<3;i++) Fir(s*(12.6f+Rand(i)*1.6f+(lift ? 2.4f : 0)),2.5f+5.4f*i,.95f+.5f*Rand(i+8),i*3+11);
            }
            else
            {
                for(int i=0;i<7;i++)
                {
                    float x=(lift ? 15.4f : 12.4f)+(i%3)*2.7f+Rand(i+3)*1.3f;
                    Fir(s*x,1.7f+2.75f*i,1+.85f*Rand(i+13),i*3+21);
                }
                for(int i=0;i<2;i++)
                {
                    // Snowed-in boulders.
                    var p=P(s*(12.4f+i*1.4f+(lift ? 1.8f : 0)),0,5.5f+i*9);
                    Ring(p,1.15f,p+Vector3.up*.75f,.8f,6,0x53628b,0x8e9fc4);
                    Ring(p+Vector3.up*.75f,.9f,p+Vector3.up*1.15f,.1f,6,SnowDark,SnowLight);
                }
            }
        }

        // Ski piste: gates down the slope, a fence and the bottom station.
        private void Piste(int s,int index)
        {
            SnowEdge(s);
            for(int i=0;i<2;i++)
            {
                float z=10*i;
                Snow(P(s*8.7f,.02f,z),P(s*8.7f,.02f,z+10),P(s*12.5f,.7f,z+10),P(s*12.5f,.7f,z));
                Snow(P(s*12.5f,.7f,z),P(s*12.5f,.7f,z+10),P(s*20,5.2f,z+10),P(s*20,5.2f,z));
                Snow(P(s*20,5.2f,z),P(s*20,5.2f,z+10),P(s*30,13,z+10),P(s*30,13,z));
            }
            for(int i=0;i<3;i++)
            {
                float z=2.5f+6.5f*i, x=13.6f+2.4f*((i+index)%3), y=.7f+(x-12.5f)*.6f;
                int hue=(i+index)%2==0 ? Red : 0x2f7fe0;
                for(int j=0;j<2;j++) Box(s*x,y,z+j*1.7f,.12f,2.1f,.12f,hue);
                Face(P(s*x,y+1,z),P(s*x,y+1,z+1.7f),P(s*x,y+2,z+1.7f),P(s*x,y+2,z),hue,1,Leaf);
            }
            for(int i=0;i<8;i++)
            {
                Box(s*10.4f,.3f,1.25f+2.5f*i,.14f,1.25f,.14f,0x8a5a48);
                Face(P(s*10.4f,.62f,2.5f*i),P(s*10.4f,.62f,2.5f*i+2.5f),P(s*10.4f,1.4f,2.5f*i+2.5f),P(s*10.4f,1.4f,2.5f*i),i%2==0 ? 0xff8a3a : 0xffb52e);
            }
            // Ski tracks curl down the slope.
            for(int k=0;k<2;k++)
                for(int i=0;i<6;i++)
                {
                    float a=14+i*1.5f, b=a+1.5f;
                    float z0=6+7*k+1.5f*Mathf.Sin(i*1.5f), z1=6+7*k+1.5f*Mathf.Sin((i+1)*1.5f);
                    float h0=a<20 ? .7f+(a-12.5f)*.6f : 5.2f+(a-20)*.78f, h1=b<20 ? .7f+(b-12.5f)*.6f : 5.2f+(b-20)*.78f;
                    Face(P(s*a,h0+.05f,z0),P(s*b,h1+.05f,z1),P(s*b,h1+.05f,z1+.3f),P(s*a,h0+.05f,z0+.3f),0x9dbce6);
                }
            for(int i=0;i<3;i++) Fir(s*(19+3.4f*i),4+6.5f*i,1.35f,i*3+40,3.6f+2.6f*i);
        }

        private void FrozenLake(int s,int index)
        {
            SnowEdge(s);
            SnowBank(s,.7f);
            Flat(s*24,-.12f,10,28,20,0x9fdcf0);
            for(int i=0;i<7;i++)
            {
                // Cracks and wind-blown snow on the ice.
                float x=s*(13+Rand(i)*11), z=2+2.6f*i, a=Rand(i+9)*3;
                Vector3 d=P(Mathf.Cos(a),0,Mathf.Sin(a)), w=P(-d.z,0,d.x)*.06f;
                var p=P(x,-.1f,z);
                Face(p-d*2-w,p+d*.2f-w,p+d*.2f+w,p-d*2+w,0xe9fbff);
                Face(p+d*.2f-w,p+d*1.2f+w*14,p+d*1.2f+w*16,p+d*.2f+w,0xe9fbff);
                if(i%2==0) Cap(P(x+s*1.5f,-.11f,z+1.4f),1.7f,6,0xd7f1fb,0,a);
            }
            if((index+(s>0 ? 1 : 0))%2==0)
            {
                // Ice fishing: a bright tent, a hole and a stool.
                float x=s*15.5f, z=9;
                int hue=index%4<2 ? Red : 0xffb52e;
                for(int i=0;i<4;i++)
                {
                    float a=Mathf.PI*(.25f+.5f*i), b=a+Mathf.PI*.5f;
                    Vector3 p=P(x+Mathf.Cos(a)*2.2f,-.1f,z+Mathf.Sin(a)*2.2f), q=P(x+Mathf.Cos(b)*2.2f,-.1f,z+Mathf.Sin(b)*2.2f);
                    Facet(p,q,P(x,3.1f,z),P(x,3.1f,z),Blend(hue,0x5a2340,.4f),hue);
                }
                Cap(P(x-s*3.1f,-.09f,z-1),.62f,8,0x24507c);
                Box(x-s*3.1f,-.1f,z-2.3f,.6f,.5f,.6f,0x8a5a48);
                Box(x-s*3.1f,0,z-.2f,.07f,1.1f,.07f,Ink);
                Snowman(s*12.9f,16);
            }
            else for(int i=0;i<3;i++) Fir(s*(20+2.2f*i),4+6*i,1.5f,i*3+60,-.1f);
            Peak(s*33,10,9,14,5,-1);
        }
    }
}
