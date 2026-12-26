using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    // Blossom Street: old wooden town under cherry trees, a row of torii gates and a slow river.
    internal sealed partial class DistrictMesh
    {
        private const int Vermilion=0xf2452e, Wood=0x7d4a3c, DarkWood=0x4e3440, Plaster=0xfff2df, Shoji=0xffe3a0;
        private static readonly int[] Cloth={0x2f55a4,0xe0453c,0x2a9484,0x7a4fa0};
        private static readonly int[,] Tiles={{0x2c3a5c,0x5a70a0},{0x2a4c58,0x4f8d94},{0x4a3350,0x86648f}};

        private void Blob(Vector3 c,float r,int low,int mid,int high,float turn)
        {
            const int n=6;
            Ring(c-Vector3.up*.62f*r,r*.6f,c-Vector3.up*.08f*r,r,n,Blend(low,0x9a4d7c,.35f),low,Leaf,turn);
            Ring(c-Vector3.up*.08f*r,r,c+Vector3.up*.5f*r,r*.76f,n,low,mid,Leaf,turn);
            Ring(c+Vector3.up*.5f*r,r*.76f,c+Vector3.up*.88f*r,.04f,n,mid,high,Leaf,turn);
        }

        private void Cherry(float x,float z,float size,int slot,bool deep=false,float floor=.2f)
        {
            float lean=(Rand(slot)-.5f)*.5f, turn=Rand(slot+1)*3;
            int low=deep ? 0xe5588f : 0xee7fa8, mid=deep ? 0xff86b2 : 0xffa9c6, high=deep ? 0xffb4cf : 0xffdbe7;
            if(floor<.3f) Cap(P(x,floor+.036f,z),1.55f*size,8,0xf7b9cb,0,turn);
            var foot=P(x,floor,z);
            var fork=P(x+lean,floor+1.75f*size,z);
            Ring(foot,.3f*size,fork,.17f*size,5,DarkWood,0x96604f);
            for(int i=-1;i<=1;i+=2)
                Ring(fork-Vector3.up*.15f,.13f*size,fork+P(i*.75f*size,.95f*size,-i*.3f*size),.07f*size,4,DarkWood,0x96604f);
            Blob(fork+P(-.72f,.98f,.42f)*size,1.02f*size,low,mid,high,turn);
            Blob(fork+P(.78f,1.12f,-.38f)*size,1.08f*size,low,mid,high,turn+1);
            Blob(fork+P(.04f,1.85f,.12f)*size,1.02f*size,low,mid,high,turn+2);
        }

        private void PaperLantern(float x,float y,float z,int color,float size=1)
        {
            Ring(P(x,y,z),.15f*size,P(x,y+.26f*size,z),.26f*size,5,color,color,Lit);
            Ring(P(x,y+.26f*size,z),.26f*size,P(x,y+.52f*size,z),.15f*size,5,color,Blend(color,0xffffff,.25f),Lit);
            Cap(P(x,y+.53f*size,z),.17f*size,4,Ink);
        }

        // Shrine gate over a path that leaves the road at a right angle. The driver sees it from the side.
        private void Torii(float x,float z,float half,float height,float floor)
        {
            float top=floor+height, r=height*.045f;
            for(int i=-1;i<=1;i+=2)
            {
                var foot=P(x,floor,z+i*half);
                Ring(foot,r*1.45f,foot+Vector3.up*height*.1f,r*1.3f,6,0x1d2238,0x39415f);
                Ring(foot+Vector3.up*height*.1f,r*1.1f,P(x,top,z+i*half*.94f),r*.9f,6,0xb52a26,0xff5a3c);
            }
            Box(x,top-height*.24f,z,r*.9f,height*.06f,half*2+height*.2f,Vermilion);
            Box(x,top-height*.18f,z,r*.8f,height*.17f,height*.09f,0xffc94f);
            const int n=4;
            float wide=half+height*.2f, thick=height*.055f, cap=height*.1f, deep=r*1.7f;
            for(int k=0;k<n;k++)
            {
                float a=-1+2f*k/n, b=-1+2f*(k+1)/n;
                Vector3 At(float t,float up,float side) => P(x+side,top+height*.07f*t*t+up,z+t*wide);
                for(int j=-1;j<=1;j+=2)
                {
                    Face(At(a,0,j*r),At(b,0,j*r),At(b,thick,j*r),At(a,thick,j*r),Vermilion,j>0 ? .97f : .8f);
                    Face(At(a,thick,j*deep),At(b,thick,j*deep),At(b,cap,j*deep),At(a,cap,j*deep),0x2b3350);
                }
                Face(At(a,cap,-deep),At(b,cap,-deep),At(b,cap,deep),At(a,cap,deep),0x45507a);
                if(k==0)
                {
                    Face(At(a,0,-r),At(a,0,r),At(a,thick,r),At(a,thick,-r),Vermilion,.9f);
                    Face(At(a,thick,-deep),At(a,thick,deep),At(a,cap,deep),At(a,cap,-deep),0x2b3350);
                }
            }
        }

        private void Banner(float x,float z,int color)
        {
            Box(x,.22f,z,.09f,3.5f,.09f,Ivory);
            Face(P(x+.05f,1.2f,z),P(x+.82f,1.2f,z),P(x+.82f,3.6f,z),P(x+.05f,3.6f,z),color,1,Leaf);
            for(int i=0;i<3;i++)
                Face(P(x+.28f,1.6f+i*.62f,z-.02f),P(x+.6f,1.6f+i*.62f,z-.02f),P(x+.6f,1.98f+i*.62f,z-.02f),P(x+.28f,1.98f+i*.62f,z-.02f),Ivory,1,Leaf);
        }

        private void StoneLantern(float x,float z)
        {
            Box(x,.2f,z,.72f,.26f,.72f,0x9aa3ad);
            Box(x,.46f,z,.3f,.8f,.3f,0xb7bfc4);
            Box(x,1.26f,z,.56f,.46f,.56f,Shoji,Lit);
            Ring(P(x,1.72f,z),.62f,P(x,2.08f,z),.1f,4,0x7c8794,0xc6cdd0,0,Mathf.PI*.25f);
        }

        private void Machiya(int s,float z,int v)
        {
            int cloth=Cloth[v%4], dark=Tiles[v%3,0], light=Tiles[v%3,1];
            int wall=v%5==2 ? 0xd98f62 : v%5==4 ? 0xbfd6c4 : Plaster;
            float face=12.6f*s;
            Slab(s,s*16,.1f,z,6.8f,2.95f,9.3f,Wood);
            // Paper doors behind a wooden lattice, half covered by the shop curtain.
            Slab(s,face-s*.03f,.35f,z,.1f,2.1f,8.5f,Shoji,Lit);
            for(int i=0;i<=6;i++) Slab(s,face-s*.1f,.24f,z-4.25f+i*1.417f,.14f,2.5f,.14f,DarkWood);
            Slab(s,face-s*.1f,1.2f,z,.12f,.1f,8.6f,DarkWood);
            for(int i=0;i<6;i++)
            {
                if(i==(v%2==0 ? 0 : 5)) continue;
                float p=z-3.54f+i*1.417f;
                Vector3 a=P(face-s*.2f,2.74f,p-.6f), b=P(face-s*.27f,1.7f,p-.6f);
                Face(a,b,b+Vector3.forward*1.2f,a+Vector3.forward*1.2f,cloth,i%2==0 ? 1 : .9f);
                Slab(s,face-s*.29f,2.02f,p,.04f,.42f,.42f,Ivory);
            }
            // Tiled lean-to over the shop front.
            for(int k=0;k<8;k++)
            {
                float a=z-4.8f+k*1.2f;
                Vector3 p=P(s*11.2f,2.82f,a), q=P(s*13.1f,3.62f,a);
                Facet(p,q,q+Vector3.forward*1.2f,p+Vector3.forward*1.2f,dark,k%2==0 ? light : Blend(dark,light,.74f));
            }
            Slab(s,s*11.2f,2.68f,z,.1f,.18f,9.6f,Ivory);
            Face(P(s*11.2f,2.7f,z-4.8f),P(s*13.1f,3.5f,z-4.8f),P(s*13.1f,3.64f,z-4.8f),P(s*11.2f,2.86f,z-4.8f),Ivory,.9f);
            for(int i=-1;i<=1;i++) PaperLantern(s*11.34f,2.02f,z+i*3.1f,v%3==1 ? Shoji : 0xff4c38,1.15f);
            // Upper floor.
            float up=s*13.25f, h=v%4==3 ? 3.9f : 2.35f;
            Slab(s,s*16.4f,3.05f,z,6.2f,h,8.7f,wall);
            for(float y=3.1f;y<3+h-1;y+=1.9f)
            {
                for(int i=0;i<3;i++)
                {
                    float p=z-2.8f+i*2.8f;
                    Slab(s,up,y+.42f,p,.14f,1.25f,2,DarkWood);
                    Slab(s,up-s*.06f,y+.54f,p,.08f,1,1.76f,(v+i)%3==0 ? Shoji : 0x5b6f96,(v+i)%3==0 ? Lit : (byte)0);
                    Slab(s,up-s*.1f,y+.54f,p,.06f,1,.09f,DarkWood);
                }
                for(int i=0;i<2;i++) Slab(s,s*(14.9f+i*2.7f),y+.5f,z-4.38f,1.5f,1.1f,.1f,i==0 ? Shoji : 0x5b6f96,i==0 ? Lit : (byte)0);
            }
            for(int i=0;i<=3;i++) Slab(s,up,3.05f,z-4.25f+i*2.83f,.18f,h,.2f,Wood);
            Slab(s,s*16.4f,3.05f+h-.16f,z,6.34f,.16f,8.86f,Wood);
            HipRoof(s*16.4f,3.05f+h,z,8.1f,10.1f,2.25f,dark,light,Ivory);
        }

        private void TeaHouse(int s,float z)
        {
            Flat(s*16,.24f,z,7,9.6f,0xe9dcc3);
            Box(s*17,.24f,z,4.6f,.42f,8.2f,Wood);
            Box(s*17.6f,.66f,z,3.2f,2.2f,7.2f,Plaster);
            for(int i=-1;i<=1;i++) Box(s*15.95f,.72f,z+i*2.3f,.1f,1.8f,2,Shoji,Lit);
            for(int i=-1;i<=1;i+=2) Box(s*15,.66f,z+i*3.9f,.2f,2.3f,.2f,DarkWood);
            HipRoof(s*17,2.95f,z,6.4f,9.7f,2.1f,0x8a5a35,0xd9a45e,0xf3d08f,.18f,5);
            for(int i=-1;i<=1;i+=2)
            {
                Parasol(s*12.2f,z+i*2.3f,.24f,Vermilion);
                Box(s*12.2f,.24f,z+i*2.3f+1.4f,.8f,.5f,1.7f,0xd63a35);
            }
            StoneLantern(s*11,z);
        }

        private void Pagoda(int s,float z)
        {
            float x=s*17;
            Flat(s*16,.24f,z,7.4f,10,0xe4dccb);
            Box(x,.24f,z,6.4f,.55f,6.4f,0xb9bdc4);
            float y=.79f;
            for(int i=0;i<4;i++)
            {
                float w=4.4f-.55f*i;
                Box(x,y,z,w,1.75f,w,i%2==0 ? Plaster : 0xffe6cc);
                for(int j=-1;j<=1;j+=2)
                {
                    Box(x+j*w*.48f,y,z-w*.5f,.22f,1.75f,.14f,Vermilion);
                    Box(x-s*w*.5f,y,z+j*w*.48f,.14f,1.75f,.22f,Vermilion);
                }
                Box(x,y+.25f,z-w*.5f,w*.36f,1.1f,.12f,Shoji,Lit);
                Box(x-s*w*.5f,y+.25f,z,.12f,1.1f,w*.36f,Shoji,Lit);
                HipRoof(x,y+1.7f,z,w+2.5f,w+2.5f,1.1f,0x8f2430,0xf2563f,0xffd27a,.34f,4);
                y+=2.35f;
            }
            Ring(P(x,y+.2f,z),.16f,P(x,y+2.6f,z),.05f,5,0xc98a25,0xffd25c);
            StoneLantern(s*11.2f,z-3);
            StoneLantern(s*11.2f,z+3);
            Cherry(s*13,z+4.2f,1.05f,71,true);
        }

        private void BlossomSide(int s)
        {
            Flat(s*24,.03f,10,20,20,0xa8d48f);
            Drift(s,8.6f,.75f,.03f,0xffbdd0,5);
            int side=s>0 ? 1 : 0;
            for(int i=0;i<9;i++)
            {
                float x=s*(5.4f+7.6f*Rand(20+i+side*13)), z=20*Rand(50+i+side*7);
                Flat(x,Mathf.Abs(x)>8.6f ? .25f : .026f,z,.2f,.15f,i%3==0 ? 0xffe3ec : 0xffa6c2);
            }
            for(int k=0;k<2;k++)
            {
                float z=5+10*k;
                int lot=(seed%11)*2+k;
                if(lot==(s<0 ? 3 : 14)) Pagoda(s,z);
                else if(lot==(s<0 ? 12 : 5) || lot==(s<0 ? 19 : 20)) TeaHouse(s,z);
                else
                {
                    Machiya(s,z,(seed*3+k*2+side*5)%12);
                    if(lot%4==1) for(int i=0;i<3;i++) Banner(s*10.2f-.4f,z+1.2f+i*1.15f,Cloth[(lot+i)%4]);
                    if(lot%5==2)
                    {
                        // Drinks machine, the one modern thing on the street.
                        Box(s*11.7f,.23f,z+3.6f,.8f,1.95f,1.1f,0xf04a40);
                        Box(s*11.28f,1.05f,z+3.6f,.06f,.95f,.9f,0xc9f4ff,Lit);
                        Box(s*11.7f,1.05f,z+3.03f,.66f,.95f,.06f,0xc9f4ff,Lit);
                    }
                }
                Cherry(s*(10.15f+.3f*Rand(k+side*2)),z-2.6f,1.12f+.22f*Rand(8+k+side),k*4+side*9,(lot+side)%3==0);
                Box(s*9.5f,.22f,z+2.3f,.13f,2.7f,.13f,DarkWood);
                Box(s*9.5f,2.85f,z+2.3f,.85f,.1f,.12f,DarkWood);
                for(int i=-1;i<=1;i+=2) PaperLantern(s*9.5f+i*.36f,2.2f,z+2.3f,i<0 ? 0xff4c38 : Shoji);
            }
        }

        // Wooded hill on the left with one shrine: gate at the road, stone steps, second gate, hall.
        private static readonly float[] HillX={11.6f,13f,16.4f,22f,34f}, HillY={.35f,.9f,3.2f,4f,4.8f};

        private static float Hill(float d)
        {
            for(int i=1;i<HillX.Length;i++)
                if(d<HillX[i]) return Mathf.Lerp(HillY[i-1],HillY[i],Mathf.InverseLerp(HillX[i-1],HillX[i],d));
            return HillY[HillY.Length-1];
        }

        private void Cedar(float x,float z,float size,int slot,float floor)
        {
            float turn=Rand(slot)*2;
            Ring(P(x,floor-.3f,z),.2f*size,P(x,floor+1.1f*size,z),.15f*size,4,0x5a3a38,0x96604f);
            for(int i=0;i<3;i++)
            {
                var low=P(x,floor+(.9f+1.35f*i)*size,z);
                Ring(low,(1.15f-.25f*i)*size,low+Vector3.up*2.05f*size,.04f,6,0x1f6b57,i==2 ? 0x86cf86 : 0x5cb37a,0,turn+i*.5f);
            }
        }

        private void ShrineHill(int s,int index)
        {
            int step=0;
            while(step<5 && StretchAt(index-1-step)==Stretch.Works) step++;
            bool entry=step==2;
            Box(s*10.1f,-.4f,10,3.1f,.6f,20,Walk[zone]);
            for(int i=0;i<10;i++) Box(s*8.7f,.01f,1+2*i,.26f,.235f,1.99f,i%2==0 ? 0xfff1ce : Trim[zone],Pavement);
            for(int i=1;i<HillX.Length;i++)
            {
                Vector3 a=P(s*HillX[i-1],HillY[i-1],0), b=P(s*HillX[i],HillY[i],0);
                Vector3 f=Vector3.forward*20;
                Face(a,b,b+f,a+f,i%2==0 ? 0x86c47a : 0x97cf83,1);
                if(step==0) Face(P(a.x,0,0),P(b.x,0,0),b,a,0x6fa968,.9f);
            }
            for(int j=-1;j<=(entry ? 1 : -1);j+=2)
                Slab(s,s*11.65f,0,entry ? 10+j*6.5f : 10,.3f,.42f,entry ? 7 : 20,0xb4bac1);
            // Low stone fence, open where the path begins.
            for(int i=0;i<16;i++)
            {
                float z=.625f+1.25f*i;
                if(entry && z>6.9f && z<13.1f) continue;
                Slab(s,s*11.5f,.2f,z,.3f,1.05f,.42f,0xc9ccd0);
                Slab(s,s*11.5f,.72f,z,.18f,.2f,1.25f,0xaab0b8);
            }
            for(int i=0;i<(entry ? 6 : 9);i++)
            {
                float d=(entry ? 14.6f : 15f)+7.5f*Rand(i+3), z=entry ? (i%2==0 ? .8f+4.2f*Rand(i) : 15+4.2f*Rand(i)) : 1.2f+2.2f*i;
                Cedar(s*d,z,1.05f+.5f*Rand(i+20),i+30,Hill(d));
            }
            for(int i=0;i<2;i++)
            {
                float z=entry ? 2.6f+15*i : 4.2f+10*i;
                Cherry(s*13.4f,z,1.2f+.2f*Rand(i+50),50+i*4,(i+step)%2==0,Hill(13.4f)-.05f);
            }
            if(!entry)
            {
                StoneLantern(s*10.6f,step==1 || step==3 ? 10 : 5);
                return;
            }
            Flat(s*10.4f,.215f,10,3.6f,3.4f,0xf6efe2);
            Slab(s,s*12.2f,0,10,1.2f,.4f,6,0xe4ddd2);
            const int steps=6;
            for(int i=0;i<steps;i++)
            {
                float d=12.6f+.66f*i;
                Slab(s,s*(d+.33f),.2f,10,.68f,.36f+.49f*(i+1),3.4f,i%2==0 ? 0xe4ddd2 : 0xd3ccc3);
            }
            for(int j=-1;j<=1;j+=2)
            {
                // Sloping stone borders of the stairs.
                float z=10+j*1.9f;
                Vector3 a=P(s*12.5f,1.1f,z-.2f), b=P(s*16.6f,3.9f,z-.2f), w=Vector3.forward*.4f, h=Vector3.up*1.1f;
                Face(a,b,b+w,a+w,0xc9ccd0);
                Face(a-h,b-h,b,a,0xc9ccd0,.86f);
                StoneLantern(s*10.6f,10+j*3.9f);
                // Fox statues with red bibs guard the gate.
                float q=10+j*3.1f, x=s*12.9f;
                Box(x,.3f,q,.8f,.9f,.8f,0xaab0b8);
                Box(x+s*.12f,1.2f,q,.5f,.62f,.42f,Ivory);
                Box(x-s*.16f,1.62f,q,.42f,.44f,.4f,Ivory);
                Box(x-s*.16f,1.5f,q,.46f,.14f,.44f,Red);
                for(int k=-1;k<=1;k+=2) Box(x-s*.1f,2.06f,q+k*.12f,.12f,.22f,.1f,Ivory);
            }
            Torii(s*11.9f,10,2.35f,5.9f,.2f);
            Torii(s*16.3f,10,1.75f,3.7f,3.45f);
            for(int i=0;i<4;i++) Banner(s*9.9f-.4f,i<2 ? 1.6f+1.5f*i : 15.6f+1.5f*(i-2),i%2==0 ? Vermilion : 0x2f55a4);
            // The hall: white walls, red posts, copper-green roof with crossed gable boards.
            float hall=s*20.6f;
            Box(hall,2.9f,10,6.6f,1,9.4f,0xb9bdc4);
            Box(hall+s*.3f,3.9f,10,4.6f,2.7f,7,Plaster);
            float front=hall+s*.3f-s*2.36f;
            for(int i=0;i<4;i++)
            {
                Slab(s,front,3.9f,6.7f+2.2f*i,.26f,2.7f,.26f,Vermilion);
                if(i<3) Slab(s,front+s*.06f,4.05f,7.8f+2.2f*i,.14f,1.9f,1.7f,Shoji,Lit);
            }
            for(int i=-1;i<=1;i++) Box(hall+s*.3f+i*2,3.9f,6.45f,.24f,2.7f,.2f,Vermilion);
            Slab(s,front,6.25f,10,.3f,.3f,7.4f,Vermilion);
            HipRoof(hall+s*.2f,6.55f,10,7.6f,10.2f,2.6f,0x1f5c58,0x55ad97,0xffd27a,.42f,6);
            for(int j=-1;j<=1;j+=2)
                for(int k=-1;k<=1;k+=2)
                {
                    Vector3 a=P(hall+s*.2f+k*.75f,9.95f,10+j*1.9f), b=P(hall+s*.2f-k*.35f,8.95f,10+j*1.9f);
                    Face(a,b,b+P(.24f,0,0),a+P(.24f,0,0),0xffc94f);
                }
            PaperLantern(front-s*.3f,5.15f,6.7f,0xff4c38,1.6f);
            PaperLantern(front-s*.3f,5.15f,13.3f,0xff4c38,1.6f);
        }

        // Festival frame hung with lanterns, one on each pavement where the map begins.
        private void LanternFrame(int s)
        {
            float x=s*11.2f;
            for(int i=-1;i<=1;i+=2) Ring(P(x+i*1.75f,.2f,.9f),.17f,P(x+i*1.75f,5.9f,.9f),.14f,5,DarkWood,0x96604f);
            for(int r=0;r<3;r++)
            {
                float y=3.4f+1.15f*r;
                Box(x,y,.9f,3.9f,.13f,.16f,Wood);
                if(r>0) for(int i=0;i<3;i++) PaperLantern(x-1.05f+1.05f*i,y-.76f,.8f,(i+r)%2==0 ? 0xff4c38 : Shoji,1.3f);
            }
            HipRoof(x,5.85f,.9f,4.9f,1.7f,.8f,Tiles[0,0],Tiles[0,1],Ivory,.16f,2);
        }

        private void CarpStreamer(float x,float z,float y,int color)
        {
            // Pointing along the road, mouth to the wind.
            Ring(P(x,y,z),.34f,P(x,y,z),.34f,6,Ivory,Ivory);
            for(int i=0;i<4;i++)
            {
                float a=i*Mathf.PI*.5f, b=a+Mathf.PI*.5f;
                Vector3 At(float t,float q,float r) => P(x+Mathf.Cos(q)*r,y+Mathf.Sin(q)*r-.25f*t*t,z+2.5f*t);
                Face(At(0,a,.3f),At(0,b,.3f),At(.72f,b,.3f),At(.72f,a,.3f),color,i==0 || i==3 ? 1 : .84f,Leaf);
                Face(At(.72f,a,.3f),At(.72f,b,.3f),At(1,b,.1f),At(1,a,.1f),Ivory,1,Leaf);
            }
            Face(P(x,y-.2f,z+2.45f),P(x,y+.12f,z+3.05f),P(x,y-.72f,z+3.05f),P(x,y-.25f,z+2.5f),color,.95f,Leaf);
            Box(x+.2f,y+.12f,z+.3f,.16f,.2f,.2f,Ivory);
            Box(x+.24f,y+.16f,z+.34f,.16f,.12f,.12f,Ink);
        }

        private void TempleRiver(int s,int index)
        {
            Box(s*10.2f,-1.9f,10,2.2f,2.1f,20,0xd9cdbd);
            for(int i=0;i<2;i++) Cherry(s*10.4f,4+10*i,1.15f,30+i*4+(s>0 ? 2 : 0),i==0);
            Box(s*26,-1.9f,10,9,2.1f,20,0x9ccc86);
            for(int i=0;i<3;i++) Cherry(s*(23.5f+i%2),3+6.6f*i,1.6f,60+i*4+(s>0 ? 2 : 0),i%2==0);
            bool bridge=index%2==0 ? s<0 : s>0;
            if(bridge)
            {
                const int n=8;
                for(int k=0;k<n;k++)
                {
                    float a=(float)k/n, b=(k+1f)/n;
                    Vector3 At(float t,float up,float z) => P(s*Mathf.Lerp(11.4f,21.8f,t),.1f+2.1f*Mathf.Sin(t*Mathf.PI)+up,z);
                    Face(At(a,0,8.6f),At(b,0,8.6f),At(b,0,11.4f),At(a,0,11.4f),k%2==0 ? 0xb5523f : 0xc96350);
                    for(int j=-1;j<=1;j+=2)
                    {
                        float z=10+j*1.4f;
                        Face(At(a,-.3f,z),At(b,-.3f,z),At(b,.06f,z),At(a,.06f,z),0xd23a2c,j<0 ? .95f : .8f);
                        Face(At(a,.72f,z),At(b,.72f,z),At(b,.92f,z),At(a,.92f,z),Vermilion);
                        var post=At(a,0,z);
                        Box(post.x,post.y,post.z,.2f,k%4==0 ? 1.25f : .85f,.2f,Vermilion);
                    }
                }
                return;
            }
            // Pleasure boat under lanterns, carp streamers on the far bank.
            float x=s*(15.5f+seed%2), zed=9;
            Box(x,-1.9f,zed,2.3f,.7f,7,0x8c5240);
            Box(x,-1.25f,zed,2.5f,.14f,7.2f,Ivory);
            Box(x,-1.1f,zed+.4f,1.9f,1.1f,4.4f,Shoji,Lit);
            HipRoof(x,.05f,zed+.4f,2.7f,5.6f,.8f,Tiles[0,0],Tiles[0,1],Ivory,.12f,4);
            for(int i=-1;i<=1;i++) PaperLantern(x-s*1.35f,-.55f,zed+i*1.7f+.4f,0xff4c38);
            Box(s*21.6f,.2f,4,.16f,7.6f,.16f,Ivory);
            for(int i=0;i<3;i++) CarpStreamer(s*21.6f,4.2f,7.2f-i*1.35f,i==0 ? 0x2d3f70 : i==1 ? 0xf0483a : 0x2f95c9);
        }
    }
}
