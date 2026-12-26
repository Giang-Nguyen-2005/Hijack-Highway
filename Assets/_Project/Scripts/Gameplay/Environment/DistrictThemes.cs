using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    // What the three newer maps change about the special stretches, the map gate and the police turn.
    internal sealed partial class DistrictMesh
    {
        private static readonly int[] Bedrock={0x93c07c,0xf0f6ff,0xf49a58};

        private bool OwnStretch(Stretch kind,int s,int index,bool last)
        {
            bool works=kind==Stretch.Works;
            if(!works && kind!=Stretch.Marina) return false;
            if(zone==HighwayZoneDirector.Blossom)
            {
                if(works)
                {
                    // The shrine stands on the left. The town goes on across the road.
                    if(s<0) ShrineHill(s,index);
                    else { Shoulder(s); BlossomSide(s); }
                    return true;
                }
                Flat(s*36.6f,-1.8f,10,56,20,0x4fc3d0,Water);
                TempleRiver(s,index);
                Rail(s,Vermilion,Ivory);
                return true;
            }
            if(zone==HighwayZoneDirector.Snow)
            {
                if(works) Piste(s,index);
                else FrozenLake(s,index);
                return true;
            }
            if(works)
            {
                Railway(s,index);
                return true;
            }
            Ravine(s,last,9,0x25b9b4,Water,RockDark,RockLight,0xffb373);
            Rail(s,0x7a4436,0xf6ead8);
            Mesa(s*29,10,5.6f,7,7+4*Rand(5),3,4+(s>0 ? 1 : 0));
            Cactus(s*(24.4f+Rand(3)),5+9*Rand(1),1.2f,8);
            return true;
        }

        private static readonly int[] TowerPost={0x8a4a3c,0x5c7099,0x9a5a45};
        private static readonly int[] TowerBand={Vermilion,Red,0xe0a070};

        // Open tower under a hook point, so it never stands as a dark wall beside the road.
        private void Lattice(float x,float z,float h,int s)
        {
            int post=TowerPost[zone-HighwayZoneDirector.Blossom], band=TowerBand[zone-HighwayZoneDirector.Blossom];
            const float w=.78f, wide=1.25f;
            for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)
                    Ring(P(x+i*wide,0,z+j*wide),.17f,P(x+i*w,h,z+j*w),.13f,4,Blend(post,Ink,.4f),post,0,Mathf.PI*.25f);
            int levels=Mathf.RoundToInt(h/2.6f);
            for(int k=0;k<levels;k++)
            {
                float a=(float)k/levels, b=(k+1f)/levels, ra=Mathf.Lerp(wide,w,a), rb=Mathf.Lerp(wide,w,b), y0=h*a, y1=h*b;
                int color=k%2==0 ? band : post;
                Slab(s,x,y1-.2f,z-rb,2*rb,.2f,.12f,color);
                Slab(s,x-s*rb,y1-.2f,z,.12f,.2f,2*rb,color);
                // One brace per side, turning with the height.
                float d=k%2==0 ? 1 : -1;
                Vector3 p=P(x-d*ra,y0,z-ra), q=P(x+d*rb,y1-.2f,z-rb);
                Face(p,q,q-Vector3.up*.2f,p-Vector3.up*.2f,post,.9f);
                p=P(x-s*ra,y0,z-d*ra); q=P(x-s*rb,y1-.2f,z+d*rb);
                Face(p,q,q-Vector3.up*.2f,p-Vector3.up*.2f,post,.98f);
            }
        }

        private void Rail(int s,int post,int top)
        {
            Box(s*9,-.65f,10,.85f,1.05f,20,Ink);
            Box(s*9,1,10,.2f,.16f,20,top);
            for(int j=0;j<8;j++) Box(s*9,.36f,1.25f+2.5f*j,.17f,.65f,.17f,post);
        }

        private static readonly int[] TunnelWall={0x77698a,0x5f78a8,0xb04f3c};
        private static readonly int[] TunnelRib={0xc9b7b9,0xdfe9fa,0xe99a63};
        private static readonly int[] TunnelLamp={Shoji,0xbdf3ff,Gold};

        private void RockTunnel(int s,bool first,bool last)
        {
            int id=zone-HighwayZoneDirector.Blossom, rib=TunnelRib[id];
            Box(s*10.15f,-.2f,10,3.1f,5.3f,20,TunnelWall[id]);
            Box(s*21,0,10,24.6f,5.38f,20,Bedrock[id]);
            Slab(s,s*8.65f,0,10,.47f,.62f,20,rib);
            Slab(s,s*8.54f,1.5f,10,.13f,.3f,20,Trim[zone]);
            for(int j=0;j<4;j++)
            {
                float z=2.5f+j*5f;
                Box(s*8.55f,0,z,.62f,5.5f,.6f,rib);
                Slab(s,s*8.4f,3.3f,z+2.5f,.2f,.5f,.9f,TunnelLamp[id],Lit);
            }
            // Uneven lip over the wall, so the rock does not end in a ruler line.
            for(int i=0;i<8;i++)
            {
                float Lip(int n) => n==0 || n==8 ? .5f : .15f+.8f*Rand(n+130+(s>0 ? 9 : 0));
                float a=2.5f*i, b=a+2.5f;
                Face(P(s*8.55f,5.4f,a),P(s*8.55f,5.4f,b),P(s*8.55f,5.4f-Lip(i+1),b),P(s*8.55f,5.4f-Lip(i),a),Bedrock[id],s<0 ? .97f : .84f);
            }
            if(first || last)
            {
                float z=first ? .6f : 19.4f;
                Box(s*10,0,z,3.6f,6.3f,1.3f,rib);
                Box(s*10,6.3f,z,3.9f,.4f,1.6f,Bedrock[id]);
                for(int j=0;j<6;j++) Box(s*8.6f,j*.84f,z,.7f,.76f,1.4f,j%2==0 ? Trim[zone] : Ivory);
            }
            TunnelTop(s);
        }

        // Grass, snow or bare rock with something growing on it, above the cutaway tunnel.
        private void TunnelTop(int s)
        {
            for(int i=0;i<3;i++)
            {
                float x=s*(13.6f+2.6f*(i%2)+Rand(i)), z=3+6.8f*i;
                if(zone==HighwayZoneDirector.Blossom)
                {
                    Ring(P(x,5.38f,z),.25f,P(x,6.7f,z),.16f,4,DarkWood,0x96604f);
                    Blob(P(x-.5f,7.5f,z+.2f),1.25f,0xee7fa8,0xffa9c6,0xffdbe7,i);
                    Blob(P(x+.7f,7.9f,z-.3f),1.3f,0xee7fa8,0xffa9c6,0xffdbe7,i+1);
                }
                else if(zone==HighwayZoneDirector.Snow) Fir(x,z,1.15f+.4f*Rand(i+4),i*3+2,5.3f);
                else if(i==1) Mesa(s*17,z,3,3.4f,2.8f,2,3,5.3f);
                else Cactus(x,z,.95f,i*3+2,5.35f);
            }
        }

        private void Gateway(int s)
        {
            float x=s*11.3f;
            if(zone==HighwayZoneDirector.Blossom)
            {
                LanternFrame(s);
            }
            else if(zone==HighwayZoneDirector.Snow)
            {
                for(int i=-1;i<=1;i+=2)
                {
                    Ring(P(x+i*1.9f,0,.9f),.34f,P(x+i*1.9f,5.6f,.9f),.3f,6,0x6d4038,0xb0704f);
                    Ring(P(x+i*1.9f,5.6f,.9f),.42f,P(x+i*1.9f,6,.9f),.1f,6,SnowDark,SnowLight);
                }
                Box(x,4.1f,.9f,4.6f,1.15f,.34f,0xa65d3c);
                Box(x,5.25f,.9f,4.8f,.28f,.6f,SnowLight);
                for(int i=-1;i<=1;i++)
                {
                    // Three white peaks painted on the board.
                    float p=x+i*1.15f, h=i==0 ? .82f : .55f;
                    Face(P(p-.62f,4.24f,.7f),P(p,4.24f+h,.7f),P(p+.62f,4.24f,.7f),P(p+.62f,4.24f,.7f),0xeaf4ff,1,Lit);
                }
            }
            else
            {
                for(int i=-1;i<=1;i+=2) Ring(P(x+i*1.9f,0,.9f),.4f,P(x+i*1.75f,5.9f,.9f),.28f,6,0x6d3a35,0xb06a4b);
                Box(x,5.1f,.9f,5.2f,.42f,.42f,0x8d5040);
                Box(x,3.5f,.9f,3,1.2f,.22f,0xffe0ae);
                for(int j=-1;j<=1;j+=2) Box(x+j*1.1f,4.7f,.9f,.08f,.42f,.08f,Ink);
                Arrow(x,3.98f,.74f,0xd8463a);
            }
            for(int j=0;j<6;j++)
                Flat(s*(7.8f-j*.4f),.023f,.37f,.34f,.68f,j%2==0?Ivory:Trim[zone]);
        }

        // Houses that face the driver at the police turn.
        private void JunctionLot(int theme,float x,int i)
        {
            if(theme==HighwayZoneDirector.Blossom)
            {
                Box(x,.3f,18.6f,7,4.4f+(i+4)%3,7,(i&1)==0 ? Plaster : 0xd98f62);
                Box(x,.4f,14.95f,6.2f,2,.2f,Shoji,Lit);
                for(int j=-2;j<=2;j++) Box(x+j*1.4f,.3f,14.8f,.16f,2.5f,.16f,DarkWood);
                Box(x,2.7f,14.4f,7.2f,.3f,1.3f,Tiles[(i+4)%3,1]);
                HipRoof(x,4.7f+(i+4)%3,18.6f,8.2f,8.4f,2.1f,Tiles[(i+4)%3,0],Tiles[(i+4)%3,1],Ivory);
                Cherry(x+1.6f,11.6f,.95f,i+6);
            }
            else if(theme==HighwayZoneDirector.Snow)
            {
                if((i&1)==0)
                {
                    Box(x,.3f,18.6f,6.6f,3.4f,7,0xa65d3c);
                    for(int j=-1;j<=1;j+=2) Box(x+j*1.6f,1.3f,15,1.4f,1.2f,.14f,0xffc858,Lit);
                    Snow(P(x-4,3.3f,14),P(x+4,3.3f,14),P(x+4,6.6f,18.6f),P(x-4,6.6f,18.6f));
                    Face(P(x-4,3,14),P(x+4,3,14),P(x+4,3.3f,14),P(x-4,3.3f,14),0xe6f0ff);
                }
                else Peak(x,20,6,10,i+6);
                Fir(x+2.4f,11.8f,1.05f,i+20);
            }
            else
            {
                Mesa(x,20,4.6f,4.6f,5+(i+4)%3*2,3,i+5);
                if((i&1)==0) Cactus(x+1.6f,11.8f,.95f,i+20);
                else Shrub(x,11.8f,1.1f,i+4);
            }
        }

        // Petals, snow or desert dust. They hang in the world, so the car drives through them.
        private void Drifting(int sky,float at,float time,float amount)
        {
            bool snow=sky==HighwayZoneDirector.Snow, dust=sky==HighwayZoneDirector.Canyon;
            int count=(int)((snow ? 84 : dust ? 20 : 48)*amount);
            for(int i=0;i<count;i++)
            {
                float spread=Mathf.Repeat(i*.618034f,1)*2-1, own=Mathf.Repeat(i*.7548f,1);
                float z=at-9+Mathf.Repeat(i*7.291f-at+time*(dust ? 3 : -1.5f)*(1+own),56);
                if(dust)
                {
                    // Long low streaks beside the lanes, blown across the sand.
                    float run=Mathf.Repeat(own*17+time*(7+5*own),17);
                    float x=(spread<0 ? -1 : 1)*(8.8f+(spread<0 ? 17-run : run));
                    float reach=1.7f*Mathf.Sin(run/17*Mathf.PI);
                    var p=P(x,.35f+1.7f*own,z);
                    Face(p,p+P(reach,.05f,0),p+P(reach,.05f,.09f),p+P(0,0,.05f),i%3==0 ? Ivory : 0xffd9a2);
                    continue;
                }
                float fall=Mathf.Repeat(own+time*(snow ? .24f+.12f*own : .11f+.06f*own),1);
                float sway=Mathf.Sin(time*(snow ? 1.1f : 1.7f)+i*2.4f);
                var c=P(spread*15+sway*(snow ? .5f : 1.1f),9.5f*(1-fall)+.1f,z);
                if(snow)
                {
                    float r=.07f+.07f*own;
                    // Tilted towards the chase camera.
                    Vector3 u=Vector3.right*r, v=P(0,.75f,.66f)*r;
                    Face(c-u,c-v,c+u,c+v,SnowLight);
                }
                else
                {
                    float a=time*2.1f+i;
                    Vector3 u=P(Mathf.Cos(a),.4f*Mathf.Sin(a*1.7f),Mathf.Sin(a))*.15f;
                    Vector3 v=P(-.5f*Mathf.Sin(a),.55f,.65f*Mathf.Cos(a))*.11f;
                    Face(c-u,c-v,c+u,c+v,i%3==0 ? 0xffe2eb : i%3==1 ? 0xffa3c1 : 0xff86b0);
                }
            }
            if(!dust || amount<1) return;
            for(int i=0;i<2;i++)
            {
                // Tumbleweed hopping along the sand, never on the road.
                float roll=time*3.4f+i*2, x=(i==0 ? -1 : 1)*(12.5f+1.8f*Mathf.Sin(time*.4f+i));
                var c=P(x,.62f+.5f*Mathf.Abs(Mathf.Sin(time*2.3f+i)),at+18+22*i+9*Mathf.Sin(time*.23f+i*2));
                for(int k=0;k<7;k++)
                {
                    float a=roll+k*.9f, b=k*1.3f;
                    var d=P(Mathf.Cos(b)*.35f,Mathf.Cos(a),Mathf.Sin(a)).normalized*.62f;
                    var w=P(.42f,Mathf.Sin(b)*.3f,Mathf.Cos(b)*.3f);
                    Face(c-d,c-w,c+d,c+w,k%2==0 ? 0xb5793f : 0x8c5733);
                }
            }
        }
    }
}
