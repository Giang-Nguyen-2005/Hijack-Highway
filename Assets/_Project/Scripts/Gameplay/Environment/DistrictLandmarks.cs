using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    internal sealed partial class DistrictMesh
    {
        private const byte Reflection = 6, Beacon = 7;
        private static readonly int[] CargoColors = {0xe66146,0x298f99,0xe3a94d,0x477bad,0xb9cace};

        private void Parasol(float x,float z,float floor,int color)
        {
            Box(x,floor,z,.085f,1.9f,.085f,Ink);
            var tip=P(x,floor+2.32f,z);
            var rim=P(x,floor+1.86f,z);
            for(int i=0;i<8;i++)
            {
                var a=rim+Oval(i,1.19f,1.19f);
                var b=rim+Oval(i+1,1.19f,1.19f);
                int c=i%2==0 ? Ivory : color;
                Face(tip,a,b,tip,c);
                Face(a,b,b-Vector3.up*.14f,a-Vector3.up*.14f,c,.81f);
            }
        }

        private void CafeTerrace(int s,float z)
        {
            for(int i=-1;i<=1;i+=2)
            {
                float x=s*10.18f, p=z+i*2.2f;
                Disc(x,.234f,p,1.27f,1.58f,0xb4a88e);
                Parasol(x,p,.24f,i<0 ? 0xff685a : 0x22bdb5);
                Disc(x,1.01f,p,.58f,.58f,Ivory);
                for(int j=-1;j<=1;j+=2)
                {
                    Box(x,.24f,p+j*.9f,.56f,.51f,.49f,0xb56848);
                    Box(x,.75f,p+j*1.1f,.56f,.46f,.1f,Gold);
                }
            }
        }

        private void BeachCove(int s)
        {
            Box(s*14.4f,-.73f,10,6.8f,.6f,20,0xffcd89);
            Flat(s*17.42f,-.424f,10,.74f,20,0xffebbd);
            for(int i=0;i<3;i++)
            {
                float x=s*(13.2f+i%2), z=3.2f+i*6.5f;
                Disc(x,-.419f,z,1.45f,1.17f,0xe7a065);
                Parasol(x,z,-.41f,i==1 ? 0x18bfc4 : 0xff6247);
                Box(x+s*1.58f,-.43f,z,.77f,.18f,2.13f,Ivory);
                Flat(x+s*1.58f,-.24f,z,.58f,1.88f,i==1 ? 0xff704c : 0x18bbcc);
                for(int j=0;j<2;j++)
                    Flat(s*(18.1f+j*.37f),-.62f,z+j*1.7f,.13f,2.8f,Ivory);
            }
        }

        private void Cargo(int s,float x,float y,float z,int color)
        {
            Box(x,y,z,2.56f,2.47f,5.84f,color);
            for(int i=-3;i<=3;i++)
            {
                float p=z+i*.77f;
                Vector3 a=P(x-s*1.29f,y+.12f,p);
                Face(a,a+Vector3.forward*.15f,a+P(0,2.2f,.15f),a+Vector3.up*2.2f,color,.64f);
            }
            Box(x,y+.07f,z-2.94f,2.34f,2.32f,.055f,Ink);
            for(int j=-1;j<=1;j+=2)
            {
                Box(x+j*.57f,y+.14f,z-2.99f,1.08f,2.18f,.07f,color);
                Box(x+j*.27f,y+.22f,z-3.04f,.063f,2.01f,.06f,Ivory);
                Box(x,y+2.47f,z+j*2.78f,2.52f,.07f,.17f,Ink);
            }
            Box(x-s*1.31f,y+1.73f,z-2,.06f,.4f,.76f,Ivory);
        }

        private void DockCrane(int s)
        {
            const int orange=0xf59335;
            float x=s*13.1f;
            for(int j=-1;j<=1;j+=2)
            {
                float z=10+3*j;
                Box(x,.24f,z,1.46f,.75f,1.57f,Ink);
                Box(x,.98f,z,.78f,7.1f,.89f,orange);
                Box(x,4.7f,z,.84f,.48f,.95f,Ivory);
                Vector3 a=P(x,7.88f,z), b=P(x,10.3f,10);
                Face(a,b,b+Vector3.forward*.26f,a+Vector3.forward*.26f,orange);
            }
            Box(x,7.45f,10,1.4f,.79f,7.76f,orange);
            Box(s*18,8.1f,10,18.2f,.69f,1.14f,orange);
            Box(s*10.2f,6.83f,10,2.12f,1.29f,1.63f,Ink);
            Box(s*10.2f,7.26f,9.15f,1.84f,.66f,.12f,0x78ddf9,Lit);
            Box(x,10.3f,10,.49f,.34f,.53f,0xff543c,Beacon);
            var top=P(x,10.42f,10);
            var end=P(s*26,8.79f,10);
            Face(top,end,end+Vector3.up*.11f,top+Vector3.up*.11f,Ink);
            for(int j=-1;j<=1;j+=2)
                Box(s*18,5.44f,10+j*2,.075f,2.7f,.075f,Ink);
            Cargo(s,s*18,2.93f,10,0xdc5341);
        }

        private void PortSide(int s)
        {
            Flat(s*38,-.69f,10,49,20,0x226283,Water);
            Box(s*15,-.76f,10,3,.99f,20,0x627486);
            int lot=(seed%11+(s>0 ? 2 : 0))%5;
            for(int i=0;i<10;i++)
            {
                Vector3 a=P(s*9.14f,.244f,.38f+2*i);
                Vector3 b=a+P(s*.81f,0,.64f);
                Face(a,b,b+Vector3.forward*.48f,a+Vector3.forward*.48f,Gold);
            }
            for(int j=-1;j<=1;j+=2)
            {
                float z=10+j*8.5f;
                Box(s*10.61f,.23f,z,.43f,.85f,.43f,Ink);
                Box(s*10.61f,.98f,z,.47f,.19f,.47f,Gold,Lit);
            }
            if(lot==1) DockCrane(s);
            else if(lot==3)
            {
                Box(s*17,.23f,10,11,4.6f,17,0x445574);
                Box(s*17,4.83f,10,11.6f,.45f,17.4f,0x8499ac);
                for(int j=-1;j<=1;j++)
                {
                    float z=10+j*5.4f;
                    Box(s*11.43f,.23f,z,.2f,3.64f,4.75f,Ink);
                    for(int k=0;k<5;k++)
                        Box(s*11.29f,.34f+k*.64f,z,.12f,.55f,4.15f,0x8198a6);
                    Box(s*11.21f,3.92f,z,.23f,.26f,3.9f,Gold,Lit);
                }
            }
            else
            {
                for(int i=0;i<3;i++)
                {
                    int stacks = 1+(i+lot)%2;
                    for(int j=0;j<stacks;j++)
                        Cargo(s,s*13.37f,.24f+2.55f*j,3.6f+6.4f*i,CargoColors[(seed+i+2*j+lot)%5]);
                }
                if(lot==2)
                {
                    Box(s*22,-1,10,5.9f,1.62f,18.3f,Ink);
                    Box(s*22,.62f,10,5.95f,.31f,18.35f,0xe16b47);
                    Box(s*22,.93f,16,5,3.64f,4.2f,Ivory);
                    Box(s*22,3.4f,13.81f,4.8f,.72f,.19f,0x2c557b);
                    for(int i=0;i<2;i++) Cargo(s,s*22,.93f,4.1f+i*6.4f,CargoColors[i]);
                }
            }
        }

        // One shared transient mesh for the passing aircraft, rain streaks and record sparks.
        internal void CityMotion(Mesh mesh,float at,float time,float planeX,float burst,float rain,int sky)
        {
            vertices.Clear(); colors.Clear(); indices.Clear();
            if(Mathf.Abs(planeX)<35)
            {
                float z=at+34;
                const float y=7.2f;
                // Twin-engine courier; the nose points across the road.
                Box(planeX,y,z,8.4f,.91f,1.28f,Ivory);
                Box(planeX+4.38f,y+.13f,z,.55f,.57f,.92f,0xe76439);
                Box(planeX+3.22f,y+.76f,z,1.12f,.29f,1.13f,Ink);
                Box(planeX-3.62f,y+.86f,z,1.06f,1.28f,.23f,0xee4f35);
                for(int side=-1;side<=1;side+=2)
                {
                    var a=P(planeX-1.45f,y+.71f,z+.43f*side);
                    Face(a,a+P(2.9f,0,0),a+P(.35f,.46f,5*side),a+P(-.74f,.46f,5*side),Ivory);
                    Box(planeX-1.6f,y+1.14f,z+side*5.34f,1.08f,.16f,.45f,0xf95135);
                    Box(planeX-.22f,y+.15f,z+side*2.33f,1.86f,.58f,.61f,0x2a7087);
                    Box(planeX-3.52f,y+.84f,z+side*1.42f,1.17f,.18f,1.88f,0xe7673b);
                    for(int j=-2;j<=2;j++) Box(planeX+j*.82f,y+.56f,z+side*.65f,.4f,.18f,.04f,Ink);
                }
            }
            if(rain>0 && sky>=HighwayZoneDirector.Blossom) Drifting(sky,at,time,rain);
            else if(rain>0)
            {
                for(int i=0;i<81;i++)
                {
                    float phase=Mathf.Repeat(i*.618f+time*1.76f,1);
                    float x=(i%2==0 ? 1 : -1)*(6.8f+Mathf.Repeat(i*13.53f,10))-.94f*phase;
                    var a=P(x,10*(1-phase)+.3f,at+Mathf.Repeat(i*7.29f-time*9,48)-8);
                    var b=a+P(.10f,.52f,.17f)*rain;
                    Face(a,a+Vector3.right*.038f,b+Vector3.right*.038f,b,0x9ebcdb);
                }
            }
            if(burst>=0)
            {
                for(int j=0;j<3;j++)
                {
                    float t=(burst-j*.31f)/.92f;
                    if(t<=0 || t>=1) continue;
                    int side=j==1?1:-1;
                    var centre=P(side*(9.9f+j*.65f),6.7f+2*t-3*t*t,at+17+7*j);
                    for(int i=0;i<18;i++)
                    {
                        float a=i*2*Mathf.PI/18+j;
                        var dir=P(Mathf.Cos(a),Mathf.Sin(a)*.69f,Mathf.Sin(a)*.73f);
                        float reach=(i%2==0 ? 3f : 1.87f)*(1-(1-t)*(1-t));
                        var tip=centre+dir*reach;
                        var basePoint=tip-dir*Mathf.Min(reach,.85f*(1-t));
                        var width=P(-Mathf.Sin(a),Mathf.Cos(a)*.7f,Mathf.Cos(a)*.7f)*(.082f*(1-t));
                        Face(basePoint-width,tip-width,tip+width,basePoint+width,i%3==0?Ivory:j==1?Aqua:Gold, Lit);
                    }
                }
            }
            mesh.Clear();
            if(vertices.Count==0) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0,true);
        }
    }
}
