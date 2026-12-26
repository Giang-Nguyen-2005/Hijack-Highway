using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    // Red Canyon: layered mesas, cactus, a roadside diner, a freight train and a deep ravine.
    internal sealed partial class DistrictMesh
    {
        private const int Sand=0xf9a25f, RockDark=0x9c3d3a, RockLight=0xf0774a, RockPale=0xffbd7c, Turquoise=0x1fb7b2;

        // Stacked rock layers. Each step alternates a steep red wall and a pale ledge.
        private void Mesa(float x,float z,float rx,float rz,float h,int steps,int slot,float floor=0)
        {
            const int n=7;
            Vector3 At(int i,float k,float y)
            {
                i%=n;
                float a=i*2*Mathf.PI/n+slot*.7f, j=k*(.82f+.36f*Rand(slot*7+i));
                return P(x+Mathf.Cos(a)*rx*j,floor+y,z+Mathf.Sin(a)*rz*j);
            }
            float k0=1, y0=0;
            for(int step=0;step<steps;step++)
            {
                float y1=h*(step+1)/steps, k1=k0-.07f, k2=k1-.11f;
                int light=step%2==0 ? RockLight : 0xe2603f;
                for(int i=0;i<n;i++)
                {
                    // Skip the walls that can never be seen from the road.
                    Vector3 a=At(i,k0,y0), b=At(i+1,k0,y0);
                    bool hidden=(a.x+b.x-2*x)*Mathf.Sign(x)>rx*.9f && (a.z+b.z-2*z)>0;
                    if(!hidden)
                    {
                        float mid=Mathf.Lerp(y0,y1,.62f), km=Mathf.Lerp(k0,k1,.62f);
                        Facet(a,b,At(i+1,km,mid),At(i,km,mid),RockDark,light);
                        Facet(At(i,km,mid),At(i+1,km,mid),At(i+1,k1,y1),At(i,k1,y1),Blend(RockDark,RockPale,.45f),RockPale);
                    }
                    if(step<steps-1) Face(At(i,k1,y1),At(i+1,k1,y1),At(i+1,k2,y1),At(i,k2,y1),0xffbd86);
                    else if(i%2==0) Face(P(x,floor+y1,z),At(i,k1,y1),At(i+1,k1,y1),At(Mathf.Min(i+2,n),k1,y1),0xffc583);
                }
                k0=k2; y0=y1;
            }
        }

        private void Cactus(float x,float z,float size,int slot,float floor=.05f)
        {
            const int dark=0x1f7358, light=0x6cc56c;
            Cap(P(x+.2f,floor+.02f,z+.2f),.8f*size,6,0xd57f4a);
            void Limb(float dx,float y,float h,float r)
            {
                var a=P(x+dx,floor+y,z);
                Ring(a,r,a+Vector3.up*h,r*.94f,6,dark,light);
                Ring(a+Vector3.up*h,r*.94f,a+Vector3.up*(h+r*.8f),r*.2f,6,light,0xa9e383);
            }
            float tall=(2.7f+Rand(slot))*size;
            Limb(0,0,tall,.34f*size);
            for(int i=-1;i<=1;i+=2)
            {
                if(i>0 && Rand(slot+1)>.75f) continue;
                float y=(i<0 ? 1.05f : 1.45f)*size, reach=i*.78f*size;
                Box(x+reach*.52f,floor+y,z,Mathf.Abs(reach),.36f*size,.36f*size,0x3f9b66);
                Limb(reach,y+.05f,(i<0 ? 1.15f : .8f)*size,.22f*size);
            }
            if(Rand(slot+2)>.5f) Box(x,floor+tall+.24f*size,z,.26f*size,.18f*size,.26f*size,0xff5b8a);
        }

        private void Shrub(float x,float z,float size,int slot)
        {
            for(int i=0;i<5;i++)
            {
                float a=i*1.257f+slot;
                var d=P(Mathf.Cos(a),0,Mathf.Sin(a));
                var w=P(-d.z,0,d.x)*.17f*size;
                var p=P(x,.04f,z);
                Face(p-w,p+w,p+d*.75f*size+Vector3.up*.62f*size,p+d*.75f*size+Vector3.up*.62f*size,i%2==0 ? 0x7fae5a : 0x4f8f62,1,Leaf);
            }
        }

        private void CanyonEdge(int s,bool rail)
        {
            Flat(s*7.76f,.014f,10,.115f,20,Ivory,Pavement);
            Drift(s,8.7f,.9f,.02f,0xf4a163,3);
            if(!rail) return;
            for(int i=0;i<5;i++) Box(s*9.05f,0,2+4*i,.16f,.82f,.2f,0x7a4436);
            Box(s*8.94f,.5f,10,.1f,.34f,20,0xf6ead8);
            Box(s*8.88f,.61f,10,.06f,.1f,20,Turquoise);
            for(int i=0;i<2;i++) Box(s*8.86f,.86f,6+8*i,.12f,.2f,.2f,Gold,Lit);
        }

        private void Diner(int s,float z)
        {
            Flat(s*15.6f,.07f,z,12,16,0x9a7a78);
            for(int i=0;i<4;i++) Flat(s*11.4f,.085f,z-4.6f+i*3,3,.13f,Ivory);
            Box(s*17,.07f,z,5.6f,.55f,12,0x8c3f42);
            Box(s*17,.62f,z,5.4f,2.5f,11.8f,0xeaf2f0);
            Box(s*14.24f,1.35f,z,.1f,1.25f,10.8f,0x2d6f8f);
            for(int i=0;i<=6;i++) Box(s*14.18f,1.35f,z-5.4f+1.8f*i,.12f,1.25f,.16f,Ivory);
            Box(s*17,1.3f,z-5.95f,4.2f,1.25f,.1f,0x2d6f8f);
            for(int i=0;i<2;i++) Box(s*17,3.12f+i*.38f,z,5.7f+i*.1f,.3f,12.1f+i*.1f,i==0 ? 0xff4d4d : Turquoise,Lit);
            Box(s*17,3.84f,z,5.4f,.34f,11.8f,0xfff4e0);
            Box(s*17.6f,4.18f,z+2.4f,1.6f,.8f,2,0xc3ccd0);
            for(int i=0;i<8;i++)
                Facet(P(s*12.7f,2.62f,z-5.9f+i*1.475f),P(s*14.3f,3.18f,z-5.9f+i*1.475f),P(s*14.3f,3.18f,z-4.425f+i*1.475f),
                    P(s*12.7f,2.62f,z-4.425f+i*1.475f),i%2==0 ? 0xb8333c : 0xd9c9b8,i%2==0 ? 0xff5550 : 0xfffaf0);
            // Tall roadside sign with an arrow of bulbs.
            float x=s*10.9f, q=z-7;
            for(int i=-1;i<=1;i+=2) Box(x+i*.75f,.05f,q,.2f,6.3f,.2f,Ink);
            Box(x,4.6f,q,3.1f,1.9f,.34f,0xff4d4d);
            Box(x,4.78f,q-.2f,2.7f,1.5f,.06f,0xfff0cf,Lit);
            Box(x,5.18f,q-.26f,1.7f,.22f,.06f,0xb8333c);
            Box(x,5.62f,q-.26f,2.1f,.22f,.06f,Turquoise);
            Box(x,3.5f,q,2.4f,.85f,.3f,Turquoise);
            for(int i=0;i<4;i++) Box(x-.8f+i*.53f,3.8f,q-.18f,.24f,.24f,.06f,Gold,Lit);
            Arrow(x,6.75f,q,Gold);
        }

        private void WaterTower(int s,float x,float z)
        {
            for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                    Ring(P(x+i*1.5f,0,z+j*1.5f),.17f,P(x+i*1.05f,5.2f,z+j*1.05f),.15f,4,0x4e2f36,0x8d5a4a);
            Box(x,2.5f,z-1.28f,2.6f,.16f,.12f,0x7a4a42);
            Box(x-s*1.28f,2.5f,z,.12f,.16f,2.6f,0x7a4a42);
            Box(x,5.1f,z,3.6f,.24f,3.6f,0x6a3f3e);
            Ring(P(x,5.34f,z),1.55f,P(x,7.7f,z),1.48f,8,0x97503c,0xe39259);
            for(int i=0;i<2;i++) Ring(P(x,5.8f+i*1.3f,z),1.6f,P(x,5.95f+i*1.3f,z),1.6f,8,Ink,0x3b4f73);
            Ring(P(x,7.66f,z),1.85f,P(x,8.75f,z),.05f,8,0x137f86,0x3fd6cb);
        }

        private void WindPump(float x,float z)
        {
            for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                    Ring(P(x+i*.95f,0,z+j*.95f),.1f,P(x+i*.16f,7,z+j*.16f),.07f,4,0x5a4a5c,0x9a8f9c);
            for(int i=1;i<4;i++) Box(x,1.75f*i,z,1.8f-.42f*i,.1f,1.8f-.42f*i,0x7d6f80);
            var hub=P(x,7.3f,z-.45f);
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI/4;
                Vector3 d=P(Mathf.Cos(a),Mathf.Sin(a),0), w=P(-d.y,d.x,0);
                Face(hub+d*.3f-w*.1f,hub+d*1.65f-w*.42f,hub+d*1.65f+w*.42f+P(0,0,.18f),hub+d*.3f+w*.1f,i%2==0 ? Ivory : 0xff5a45);
            }
            Box(hub.x,hub.y-.18f,hub.z-.1f,.36f,.36f,.3f,Ink);
            Face(P(x,7.2f,z+.2f),P(x,7.2f,z+2),P(x,7.95f,z+2.2f),P(x,7.4f,z+.2f),0xff5a45);
        }

        // Natural bridge: two pillars and a heavy span, side-on to the road.
        private void RockArch(int s)
        {
            float x=s*18.5f;
            for(int j=-1;j<=1;j+=2)
            {
                Ring(P(x,0,10+j*5.2f),3,P(x,4.2f,10+j*4.6f),2.1f,6,RockDark,RockLight,0,j);
                Ring(P(x,4.2f,10+j*4.6f),2.1f,P(x,6.6f,10+j*3.6f),2.35f,6,0xb14e3d,RockPale,0,j);
            }
            for(int i=0;i<4;i++)
            {
                float a=-1+i*.5f, b=a+.5f;
                Vector3 At(float t,float side,float up) => P(x+side*1.9f,6+up+1.3f*(1-t*t),10+t*5.4f);
                Facet(At(a,-1,0),At(b,-1,0),At(b,-1,1.9f),At(a,-1,1.9f),RockDark,RockLight);
                Facet(At(a,1,0),At(b,1,0),At(b,1,1.9f),At(a,1,1.9f),RockDark,RockLight);
                Face(At(a,-1,1.9f),At(b,-1,1.9f),At(b,1,1.9f),At(a,1,1.9f),0xffc583);
            }
            Face(P(x-1.9f,6,4.6f),P(x+1.9f,6,4.6f),P(x+1.9f,7.9f,4.6f),P(x-1.9f,7.9f,4.6f),RockLight,.92f);
        }

        private void Hoodoo(float x,float z,float h,int slot)
        {
            Ring(P(x,0,z),1.25f,P(x,h*.45f,z),.62f,6,RockDark,RockLight,0,slot);
            Ring(P(x,h*.45f,z),.62f,P(x,h*.72f,z),.8f,6,0xb14e3d,RockPale,0,slot);
            Ring(P(x,h*.72f,z),1.3f,P(x,h,z),1.05f,6,RockDark,0xe2603f,0,slot);
            Cap(P(x,h,z),1.05f,6,0xffc583,0,slot);
        }

        private void PoleLine(int s)
        {
            float x=s*10.35f;
            for(int i=0;i<1;i++)
            {
                Ring(P(x,0,10),.17f,P(x,7.2f,10),.12f,5,0x5b3535,0x9a6148);
                Box(x,6.35f,10,2.5f,.17f,.18f,0x7a4a42);
                Box(x,5.65f,10,1.9f,.15f,.16f,0x7a4a42);
                for(int j=-1;j<=1;j+=2) Box(x+j*1.05f,6.52f,10,.16f,.24f,.16f,Turquoise);
            }
            // Half a span on each side of the pole; the lowest point falls on the block seam.
            for(int j=-1;j<=1;j+=2)
                for(int k=0;k<4;k++)
                {
                    float a=k*.25f, b=a+.25f;
                    Vector3 At(float t,int dir) => P(x+j*1.05f,6.76f-.95f*(1-(1-t)*(1-t)),10+dir*10*t);
                    for(int dir=-1;dir<=1;dir+=2)
                    {
                        Vector3 p=At(a,dir), q=At(b,dir);
                        Face(p,q,q+Vector3.right*.07f,p+Vector3.right*.07f,0x3a2c3f);
                    }
                }
        }

        private void CanyonSide(int s,int index)
        {
            int side=s>0 ? 1 : 0, block=seed%11;
            CanyonEdge(s,true);
            Flat(s*24.6f,.03f,10,32,20,Sand);
            for(int i=0;i<4;i++) Cap(P(s*(11+Rand(i+30)*8),.045f,2+5*i),1.1f+Rand(i+40),6,i%2==0 ? 0xe98a4b : 0xffbb84,0,i);
            for(int i=0;i<5;i++)
            {
                // Stones and wind ripples near the road, where the sand would look empty.
                float x=s*(9.9f+2.6f*Rand(i+60)), z=1.5f+4*i+1.6f*Rand(i+70), r=.16f+.2f*Rand(i+80);
                Ring(P(x,.03f,z),r,P(x,.03f+r,z),r*.45f,5,RockDark,RockLight,0,i);
                var a=P(s*(10+1.1f*(i%2)),.04f,z+1.3f);
                Face(a,a+P(s*1.4f,0,.35f),a+P(s*2.9f,0,.1f),a+P(s*1.4f,0,.62f),0xeb9050);
            }
            if(side==0) PoleLine(s);
            int kind=(block*3+side*4)%11;
            if(kind==2) Diner(s,10.5f);
            else if(kind==5)
            {
                WaterTower(s,s*15.6f,6);
                WindPump(s*14,15.5f);
                Cactus(s*11.6f,11,1,3);
                Mesa(s*24,12,6,8,7,3,4);
            }
            else if(kind==8)
            {
                RockArch(s);
                Cactus(s*12.6f,4,1.1f,6);
                Cactus(s*12.2f,15.5f,.8f,9);
            }
            else if(kind%3==1)
            {
                Mesa(s*21.5f,10,6.6f,9,9+5*Rand(5),4,5+side);
                Mesa(s*15.2f,15.4f,2.5f,2.8f,2.7f,2,9+side);
                Cactus(s*12.2f,5+2*Rand(2),1.1f+.3f*Rand(3),12);
                Shrub(s*13.8f,9.6f,1.2f,1);
            }
            else if(kind%3==0)
            {
                for(int i=0;i<3;i++) Hoodoo(s*(14.6f+2.8f*(i%2)),3.6f+6.4f*i,4+3.4f*Rand(i+6),i);
                Mesa(s*25,10,6,10,10,4,8+side);
                Cactus(s*12,11.4f,.9f,15);
                for(int i=0;i<3;i++) Shrub(s*(11.6f+Rand(i)*2),2+6.4f*i,.9f,i);
            }
            else
            {
                for(int i=0;i<4;i++) Cactus(s*(11.9f+(i%2)*3.1f+Rand(i)),2.6f+4.9f*i,.85f+.6f*Rand(i+7),i*3+20);
                Mesa(s*23.5f,8,5.4f,7,5.5f,3,3+side);
                Mesa(s*20,17,2.6f,2.6f,3,2,6+side);
                for(int i=0;i<4;i++) Shrub(s*(12+Rand(i+3)*5),1.5f+5.2f*i,1,i+4);
            }
        }

        // Railway beside the road with an old freight train on it.
        private void Railway(int s,int index)
        {
            CanyonEdge(s,true);
            Flat(s*24.6f,.03f,10,32,20,Sand);
            Box(s*13.6f,-.1f,10,4.4f,.42f,20,0xb0705a);
            for(int i=0;i<13;i++) Box(s*13.6f,.32f,.8f+1.54f*i,3.1f,.13f,.5f,0x5d3a3c);
            for(int j=-1;j<=1;j+=2) Box(s*13.6f+j*.95f,.45f,10,.14f,.17f,20,0xd6dde2);
            int car=index%5;
            float x=s*13.6f;
            if(s<0 || car!=2)
            {
                int hue=car==0 ? 0xc93f3c : car==1 ? Turquoise : car==2 ? 0xf0a63a : car==3 ? 0x7a4668 : 0x2f6f9c;
                Box(x,.95f,10,2.7f,.32f,18.4f,Ink);
                for(int j=-1;j<=1;j+=2)
                    for(int i=0;i<2;i++) Box(x-s*1.05f,.5f,10+j*(5+1.8f*i),.3f,.72f,.95f,0x1d2238);
                if(car==3)
                {
                    // Open wagon loaded with ore.
                    Box(x,1.27f,10,2.75f,1.3f,17.6f,hue);
                    for(int i=0;i<4;i++) Ring(P(x,2.5f,3.8f+4.15f*i),1.55f,P(x,3.5f,3.8f+4.15f*i),.2f,6,0x7c4b3e,0xf2a55c);
                }
                else
                {
                    Box(x,1.27f,10,2.75f,2.75f,17.6f,hue);
                    Box(x,4.02f,10,2.95f,.18f,17.9f,Blend(hue,0xffffff,.4f));
                    Box(x,4.2f,10,.7f,.12f,17,Blend(hue,Ink,.35f));
                    for(int i=0;i<9;i++) Box(x-s*1.4f,1.4f,2+2*i,.09f,2.5f,.16f,Blend(hue,Ink,.3f));
                    Box(x-s*1.43f,1.5f,10,.1f,2.3f,3,Blend(hue,0xffffff,.28f));
                    Box(x,1.6f,1.16f,1.9f,1.9f,.08f,Blend(hue,Ink,.3f));
                }
                Box(x,1,.4f,.3f,.24f,1.6f,Ink);
            }
            Mesa(s*24,10,6,9,8+4*Rand(5),3,4+(s>0 ? 1 : 0));
            for(int i=0;i<2;i++) Cactus(s*(17.6f+Rand(i)),5+9*i,1.1f,i*3+30);
            for(int i=0;i<3;i++) Shrub(s*(10.7f+Rand(i)*.5f),3+7*i,.8f,i);
        }
    }
}
