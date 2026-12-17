using System.Collections.Generic;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    // Flat-painted solids. Local -Z faces the driver, +Y is the top of the item.
    // HighwayPalette reads sRGB bytes directly and renders both sides.
    internal sealed class PickupModels
    {
        const int Ink=0x122344, White=0xfff8da, Gold=0xffbd24;
        readonly List<Vector3> vertices = new List<Vector3>(900);
        readonly List<Color32> colors = new List<Color32>(900);
        readonly List<int> indices = new List<int>(1200);
        readonly Mesh shield,magnet,pulse;
        internal readonly Material Paint;

        internal PickupModels()
        {
            Paint = new Material(Resources.Load<Shader>("VFX/HighwayPalette")) {name="Road pickup enamel"};
            Shield();
            shield=Finish("Guard | folded enamel");
            Magnet();
            magnet=Finish("Gold poles | horseshoe");
            Pulse();
            pulse=Finish("Shockwave | pulse reactor");
        }

        internal Mesh For(CasualPowerupType type) =>
            type==CasualPowerupType.CoinMagnet ? magnet :
            type==CasualPowerupType.Shockwave || type==CasualPowerupType.FeverNitro ? pulse : shield;

        internal void Release()
        {
            Object.Destroy(shield);
            Object.Destroy(magnet);
            Object.Destroy(pulse);
            Object.Destroy(Paint);
        }

        Mesh Finish(string label)
        {
            var mesh = new Mesh {name=label};
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            vertices.Clear(); colors.Clear(); indices.Clear();
            return mesh;
        }

        void Vertex(Vector3 p,int rgb)
        {
            vertices.Add(p);
            colors.Add(new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255));
        }

        void Tri(Vector3 a,Vector3 b,Vector3 c,int rgb)
        {
            int i=vertices.Count;
            Vertex(a,rgb); Vertex(b,rgb); Vertex(c,rgb);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
        }

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int rgb)
        {
            int i=vertices.Count;
            Vertex(a,rgb); Vertex(b,rgb); Vertex(c,rgb); Vertex(d,rgb);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        // Closed convex relief with a dark sidewall, sloped rim and raised centre.
        void Gem(Vector2[] edge, float back,float front,float inset,float peak,
            int wall,int light,int dark,int left,int right)
        {
            Vector3 rear=Vector3.forward*back, face=Vector3.forward*front;
            for(int i=0;i<edge.Length;i++)
            {
                Vector3 a=edge[i], b=edge[(i+1)%edge.Length];
                Vector3 c=a*inset+face, d=b*inset+face;
                Tri(rear,a+rear,b+rear,wall);
                Quad(a+rear,b+rear,b+face,a+face,wall);
                Quad(a+face,b+face,d+Vector3.back*.075f,c+Vector3.back*.075f,
                    a.y+b.y>.15f ? light : dark);
                Tri(c+Vector3.back*.075f,d+Vector3.back*.075f,
                    face+Vector3.back*(.075f+peak),a.x+b.x<0 ? left:right);
            }
        }

        void Shield()
        {
            Vector2[] edge={new(0,1.18f),new(.98f,.83f),new(.91f,-.22f),new(.62f,-.76f),
                new(0,-1.22f),new(-.62f,-.76f),new(-.91f,-.22f),new(-.98f,.83f)};
            Gem(edge,.28f,-.09f,.89f,.02f,Ink,White,0xd28d19,Gold,Gold);
            for(int i=0;i<edge.Length;i++) edge[i]*=.81f;
            Gem(edge,-.18f,-.21f,.87f,.19f,Ink,0x12655c,0x073a52,0x3dffab,0x02bb87);
            // Raised ivory chevron follows the fold of the shield.
            foreach(float side in new[]{-1f,1f})
            {
                Vector3 a=new(0,.45f,-.52f),b=new(side*.51f,.10f,-.40f);
                Vector3 c=new(side*.47f,-.19f,-.40f),d=new(0,.10f,-.52f);
                Quad(a,b,c,d,side<0?0xffffff:White);
                Quad(d,c,c+Vector3.forward*.1f,d+Vector3.forward*.1f,Ink);
            }
        }

        // Join octagonal cross sections into a bent, chunky U with two metal caps.
        Vector3[] Section(Vector2 centre,Vector2 across,float radius)
        {
            var ring=new Vector3[8];
            for(int i=0;i<8;i++)
            {
                float a=(i+.5f)*Mathf.PI/4;
                ring[i]=(Vector3)(centre+across*(radius*Mathf.Cos(a)))+
                    Vector3.forward*(radius*Mathf.Sin(a));
            }
            return ring;
        }

        void Join(Vector3[] a,Vector3[] b,int main,int shade,int shine)
        {
            for(int i=0;i<8;i++)
            {
                int j=(i+1)%8;
                Quad(a[i],a[j],b[j],b[i],i==5 ? shine : i==4 || i==6 ? main : shade);
            }
        }

        void Magnet()
        {
            Vector3[] first=null, prev=null;
            for(int i=0;i<=12;i++)
            {
                float angle=Mathf.PI+i*Mathf.PI/12;
                Vector2 radial=new(Mathf.Cos(angle),Mathf.Sin(angle));
                var next=Section(radial*.69f+Vector2.down*.14f,radial,.37f);
                if(i==0) first=next;
                else Join(prev,next,0x1dafff,0x18327b,0x6eefff);
                prev=next;
            }
            foreach(int side in new[]{-1,1})
            {
                Vector3[] end=side<0?first:prev;
                Vector3[] Band(float y,float width,int main,int dark,int highlight)
                {
                    var next=Section(new Vector2(side*.69f,y),Vector2.right*side,width);
                    Join(end,next,main,dark,highlight);
                    return next;
                }
                end=Band(.45f,.37f,0x1dafff,0x18327b,0x6eefff);
                end=Band(.55f,.42f,Ink,Ink,Ink);
                end=Band(.93f,.42f,Gold,0xb25c17,0xffea65);
                end=Band(1.02f,.34f,White,Gold,White);
                for(int i=0;i<8;i++) Tri(end[i],end[(i+1)%8],new Vector3(side*.69f,1.02f,0),White);
            }
        }

        void Pulse()
        {
            Vector2[] core=new Vector2[8];
            for(int i=0;i<8;i++)
            {
                float t=i*Mathf.PI/4;
                core[i]=new Vector2(Mathf.Cos(t),Mathf.Sin(t))*.74f;
            }
            Gem(core,.36f,-.13f,.8f,.26f,Ink,0xff93ff,0x8323d9,0xff47bb,0xda228e);
            // Broken pressure fronts flank a faceted core.
            foreach(int side in new[]{-1,1})
            {
                for(int band=0;band<2;band++)
                {
                    Vector3[] prev=null;
                    for(int i=0;i<=8;i++)
                    {
                        float t=(i-4)*.215f;
                        Vector2 radial=new(side*Mathf.Cos(t),Mathf.Sin(t));
                        var ring=Section(radial*(.93f+.32f*band),radial,i==0||i==8 ? 0:.135f);
                        if(prev!=null) Join(prev,ring,band==0?0xff70cf:0xcd63ff,0x722593,White);
                        prev=ring;
                    }
                }
            }
            Vector3 a=new(.14f,.66f,-.55f), b=new(-.42f,-.08f,-.55f);
            Vector3 c=new(-.05f,-.08f,-.55f), d=new(-.17f,-.66f,-.55f);
            Vector3 e=new(.43f,.12f,-.55f), f=new(.04f,.12f,-.55f);
            Quad(a,b,c,f,White);
            Quad(c,d,e,f,0xffed49);
            Vector3[] bolt={a,b,c,d,e,f};
            for(int i=0;i<6;i++)
            {
                var p=bolt[i]; var q=bolt[(i+1)%6];
                Quad(p,q,q+Vector3.forward*.35f,p+Vector3.forward*.35f,0x902063);
            }
        }
    }
}
