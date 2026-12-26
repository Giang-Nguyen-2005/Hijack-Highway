using System.Collections.Generic;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    // Tools/Blender/GreenHookV2/bake_unity.py exports indexed flat faces in Unity metres.
    internal sealed class GreenHookGeometry
    {
        internal readonly Vector3[][] frames;
        internal readonly Color32[] tint;
        internal readonly int[] triangles;

        internal GreenHookGeometry(string name)
        {
            var file = Resources.Load<TextAsset>("Grapple/V2/" + name);
            using var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(file.bytes));
            frames = new Vector3[reader.ReadInt32()][];
            tint = new Color32[reader.ReadInt32()];
            triangles = new int[reader.ReadInt32()];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadUInt16();
            for (int i = 0; i < tint.Length; i++)
                tint[i] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255);
            for (int f = 0; f < frames.Length; f++)
            {
                var v = frames[f] = new Vector3[tint.Length];
                for (int i = 0; i < v.Length; i++)
                    v[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            }
        }

        internal Mesh Create(int frame = 0)
        {
            var mesh = new Mesh {name = "Green Hook V2", vertices = frames[frame], colors32 = tint, triangles = triangles};
            mesh.RecalculateNormals();
            return mesh;
        }
    }

    // Vertex RGB holds the illustrated palette. Alpha selects a HighwayPalette surface.
    internal sealed partial class DistrictMesh
    {
        private const byte Road = 1, Water = 2, Leaf = 3, Lit = 4, Pavement = 5;
        private const int Ivory = 0xfff3d3, Ink = 0x203554, Gold = 0xffbb45, Aqua = 0x4cebec;
        private static readonly int[] Asphalt = { 0x52647c, 0x665a74, 0x253258, 0x463458, 0x495467, 0x635f80, 0x566c8c, 0x6e5a62 };
        private static readonly int[] Walk = { 0xe3d8ba, 0xe28d77, 0x344176, 0x79456a, 0x788693, 0xeee0d4, 0xe9f2ff, 0xf0a064 };
        private static readonly int[] Trim = { 0xffba41, 0xff9264, 0x24f7fa, 0xff614e, 0xffb338, 0xff7fa6, 0xe8413c, 0x1fb7b2 };
        private static readonly int[] Walls = { 0xf69373, 0x56bec8, 0xffc857, 0x92c8e5, 0xfb7979 };
        private readonly List<Vector3> vertices = new List<Vector3>(10000);
        private readonly List<Color32> colors = new List<Color32>(10000);
        private readonly List<int> indices = new List<int>(15000);
        private int zone, seed;

        private static Color32 Paint(int rgb, float value, byte surface)
        {
            return new Color32((byte)(((rgb >> 16) & 255) * value),
                (byte)(((rgb >> 8) & 255) * value), (byte)((rgb & 255) * value), surface);
        }

        private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int color, float shade = 1f, byte mode = 0)
        {
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            Color32 tint = Paint(color, shade, mode);
            colors.Add(tint); colors.Add(tint); colors.Add(tint); colors.Add(tint);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        private static Vector3 P(float x, float y, float z) => new Vector3(x,y,z);

        private void Flat(float x, float y, float z, float width, float length, int color, byte mode = 0)
        {
            Vector3 p = P(x-width/2,y,z-length/2);
            Vector3 w = Vector3.right * width, l = Vector3.forward * length;
            Face(p,p+w,p+w+l,p+l,color,1f,mode);
        }

        // Boxes have a sunlit crown, two cool side values and no underground face.
        private void Box(float x, float y, float z, float w, float h, float l, int color, byte mode = 0)
        {
            Vector3 a = P(x-w/2,y,z-l/2), b = a + Vector3.right*w;
            Vector3 c = b + Vector3.forward*l, d = a + Vector3.forward*l;
            Vector3 u = Vector3.up*h;
            Face(a+u,b+u,c+u,d+u,color,1,mode);
            Face(a,b,b+u,a+u,color,.89f,mode);
            Face(b,c,c+u,b+u,color,.96f,mode);
            Face(d,a,a+u,d+u,color,.74f,mode);
            Face(c,d,d+u,c+u,color,.8f,mode);
        }

        private void Disc(float x, float y, float z, float w, float l, int color)
        {
            Vector3 p = P(x,y,z);
            for (int i = 0; i < 8; i+=2)
            {
                Vector3 a = Oval(i,w,l), b = Oval(i+1,w,l), c = Oval(i+2,w,l);
                Face(p,p+a,p+b,p+c,color);
            }
        }

        private static Vector3 Oval(int i, float x, float z)
        {
            float angle = i * Mathf.PI * .25f;
            return P(Mathf.Cos(angle)*x,0,Mathf.Sin(angle)*z);
        }

        public void Build(Mesh mesh, int theme, int index, bool entrance)
        {
            zone = theme;
            seed = Mathf.Abs(index);
            vertices.Clear(); colors.Clear(); indices.Clear();
            var stretch = StretchAt(index);
            int pavement = stretch == Stretch.Underpass ? zone>=HighwayZoneDirector.Blossom ? Blend(Asphalt[zone],Ink,.28f) : 0x34425b :
                stretch == Stretch.Viaduct && zone<HighwayZoneDirector.Blossom ? 0x596b82 : Asphalt[zone];
            Flat(0,0,10,17.2f,20,pavement,Road);
            if (entrance)
            {
                // Blend over the length of the first block, underneath the gate.
                Color32 previous = Paint(Asphalt[HighwayZoneDirector.ThemeAt(index / (HighwayZoneDirector.METERS_PER_ZONE/20)-1)],1,Road);
                colors[0] = previous;
                colors[1] = previous;
            }
            if (stretch == Stretch.Normal) RoadDetails(entrance);
            for (int lane = -1; lane <= 1; lane++)
                for (int i=0; i<4; i++)
                    Flat(lane*3.8f,.012f,2.5f+5*i,.125f,2.12f,zone==2 ? 0x90b7df : 0xd8e1e6,Pavement);

            for (int side=-1; side<=1; side+=2)
            {
                if (stretch != Stretch.Normal)
                {
                    BuildStretch(stretch,side,index);
                    continue;
                }
                if (zone<HighwayZoneDirector.Snow) Shoulder(side);
                if (index==0 && side<0 && HighwayScenery.BankAvailable)
                {
                    Flat(-19,.03f,10,20,20,0x85c790);
                    Box(-17.8f,.04f,10,13,.17f,16,Walk[0]);
                    for(int i=-1;i<=1;i+=2)
                    {
                        Tree(-10.6f,10+8.6f*i,.95f);
                        Box(-10.8f,.22f,10+4.25f*i,1,.5f,2.7f,Ivory);
                        Box(-10.8f,.72f,10+4.25f*i,.94f,.42f,2.55f,0x51b572);
                    }
                }
                else if (zone == 0) Downtown(side);
                else if (zone == 1) Coast(side);
                else if (zone == 2) Night(side);
                else if (zone==HighwayZoneDirector.Port) PortSide(side);
                else if (zone==HighwayZoneDirector.Blossom) BlossomSide(side);
                else if (zone==HighwayZoneDirector.Snow) SnowSide(side,index);
                else if (zone==HighwayZoneDirector.Canyon) CanyonSide(side,index);
                else Circuit(side);
                if (!entrance) Landmark(side);
                if (entrance) Marker(side);
            }
            // Same deterministic route as the swing state, including recycled street blocks.
            int station = Mathf.Max(0, (index * 20 - 15) / 30);
            if (StationZ(station) < index * 20) station++;
            int localZ = StationZ(station) - index * 20;
            if (localZ >= 0 && localZ < 20) BuildSocket(station, localZ);

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0,true);
            mesh.bounds = new Bounds(mesh.bounds.center,mesh.bounds.size + Vector3.one*.35f);
        }

        private static int StationZ(int station) =>
            15 + station * 30 + ((station & 3) == 1 ? -2 : (station & 3) == 3 ? 2 : 0);

        internal static int FirstSocket(float distance)
        {
            int station = Mathf.Max(0, (int)((distance - 15f) / 30f));
            while (StationZ(station) < distance + 7f) station++;
            return station;
        }

        internal static SkyAnchor AnchorAt(int station, float origin)
        {
            int z = StationZ(station);
            int block = z / 20;
            var stretch = StretchAt(block);
            int theme = HighwayZoneDirector.ThemeAt(block / (HighwayZoneDirector.METERS_PER_ZONE / 20));
            bool gate = block % (HighwayZoneDirector.METERS_PER_ZONE / 20) == 0;
            SkySite site;
            if (gate || stretch == Stretch.Underpass || station % 5 == 2) site = SkySite.Courier;
            else if (stretch == Stretch.Works) site = SkySite.Industrial;
            else if (stretch == Stretch.Marina) site = SkySite.Coast;
            // Only drones above bridges and the circuit: a sign bridge over the lanes hid the car when the camera passed it.
            else if (stretch == Stretch.Viaduct || theme == 3) site = SkySite.Courier;
            // The cable car takes the left side of the snow pass, so only drones fly there.
            else if (theme == HighwayZoneDirector.Snow && (station & 1) == 0) site = SkySite.Courier;
            else if (theme == HighwayZoneDirector.Port || theme >= HighwayZoneDirector.Snow) site = SkySite.Industrial;
            else if (theme == 2) site = SkySite.Neon;
            else if (theme == 1) site = SkySite.Coast;
            else site = SkySite.Downtown;

            float side = (station & 1) == 0 ? -1f : 1f;
            float x = site == SkySite.Courier ? 4.3f : 14.05f;
            float y = site == SkySite.Courier ? 16.8f :
                      site == SkySite.Coast || site == SkySite.Industrial ? 11.6f : 15.6f;
            y += (station % 3 - 1) * .6f;
            // Recess roadside signs beyond the carriageway. Keep the drone at full scale.
            float scale = site == SkySite.Courier ? 1f : .88f;
            return new SkyAnchor {site = site, world = Matrix4x4.TRS(P(side*x,y,z+origin),
                Quaternion.identity, P(-side,1,1)*scale), frame = 20f, visibility = 1f};
        }

        private void BuildSocket(int station, float localZ)
        {
            var anchor = AnchorAt(station, localZ - StationZ(station));
            if (anchor.site == SkySite.Courier) return;
            Vector3 foot = anchor.world.MultiplyPoint3x4(Vector3.zero);
            // Back the sign with a rooftop/service tower, always outside the lanes.
            float s = Mathf.Sign(foot.x);
            bool crane = anchor.site == SkySite.Industrial || anchor.site == SkySite.Coast;
            float h = crane ? foot.y : foot.y + .7f;
            if (zone >= HighwayZoneDirector.Blossom) Lattice(foot.x+s*.76f,localZ,h,(int)s);
            else Box(foot.x + s*.76f,0,localZ,1.43f,h,1.65f,Ink);
            Box(foot.x + s*.76f,h-.35f,localZ,1.93f,.35f,2.04f,Trim[zone]);
            if (crane) Box(foot.x,h-.26f,localZ,2.2f,.26f,1.8f,Ink);
            else Box(foot.x+s*.36f,h-.2f,localZ,.62f,1.84f,.54f,Ink);

            var part = SkylineModel.Get(anchor.site).body;
            int first = vertices.Count;
            for (int i = 0; i < part.points.Length; i++)
            {
                vertices.Add(anchor.world.MultiplyPoint3x4(part.points[i]));
                var c = part.colors[i];
                c.a = c.b > 240 && c.g > 220 ? Lit : (byte)0;
                colors.Add(c);
            }
            bool flip = anchor.world.m00 < 0f;
            var t = part.indices;
            for (int i = 0; i < t.Length; i += 3)
            {
                indices.Add(first + t[i]);
                indices.Add(first + t[i + (flip ? 2 : 1)]);
                indices.Add(first + t[i + (flip ? 1 : 2)]);
            }
        }

        private enum Stretch { Normal, Works, Viaduct, Underpass, Marina }

        internal enum Soundscape { Street, Bridge, Tunnel, Coast, Shower }
        internal static Soundscape SoundAt(int metres)
        {
            int section=metres/20;
            var stretch=StretchAt(section);
            if(stretch==Stretch.Underpass) return Soundscape.Tunnel;
            if(stretch==Stretch.Viaduct) return Soundscape.Bridge;
            int zone=HighwayZoneDirector.ThemeAt(metres/HighwayZoneDirector.METERS_PER_ZONE);
            int local=metres%HighwayZoneDirector.METERS_PER_ZONE;
            if(zone==HighwayZoneDirector.Port && local>=45 && local<ShowerEnd) return Soundscape.Shower;
            if(zone>HighwayZoneDirector.Blossom) return Soundscape.Street;
            return stretch==Stretch.Marina || zone==1 ? Soundscape.Coast : Soundscape.Street;
        }

        internal const int ShowerEnd = 700;         // metres of rain at the start of the port

        internal static bool OpenSky(int index) => StretchAt(index)!=Stretch.Underpass;

        private static Stretch StretchAt(int index)
        {
            if (index < 0) return Stretch.Normal;
            const int blocks = HighwayZoneDirector.METERS_PER_ZONE / 20;
            int local = index % blocks;
            // A landmark in the second half of every 200 m. Gates, the tutorial and city blocks stay free.
            int slot = local / 10, part = local % 10;
            if (local >= blocks - 5 || part < (slot == 0 ? 6 : 5) || part > ((slot & 3) == 2 ? 8 : 9)) slot = -1;
            return slot < 0 ? Stretch.Normal : (Stretch)(1 + (slot + index / blocks) % 4);
        }

        // All geometry stays outside the driving lanes and is recycled with the 20 m block.
        private void BuildStretch(Stretch kind,int s,int index)
        {
            bool ownEdge = kind == Stretch.Works && zone >= HighwayZoneDirector.Snow ||
                kind == Stretch.Marina && zone == HighwayZoneDirector.Snow;
            if (!ownEdge)
            {
                Flat(s*7.76f,.014f,10,.115f,20,Ivory,Pavement);
                Flat(s*8.3f,.015f,10,.12f,20,Trim[zone],Lit);
            }
            bool first = StretchAt(index-1) != kind, last = StretchAt(index+1) != kind;
            if (zone >= HighwayZoneDirector.Blossom && OwnStretch(kind,s,index,last)) return;
            int accent = zone == 2 ? Aqua : zone == 3 ? 0xff7951 : zone >= HighwayZoneDirector.Snow ? Trim[zone] : 0xf26c40;
            if (kind == Stretch.Works)
            {
                Flat(s*24,-.18f,10,31,20,0xb88b6b);
                for (int j=0;j<5;j++)
                {
                    float z = 2+4*j;
                    Box(s*9f,0,z,.72f,.72f,3.9f,(j+seed)%2==0 ? 0xf55c24 : Ivory);
                    Box(s*9f,.72f,z,.42f,.11f,3.75f,Ink);
                    if (j%2==0) Box(s*9f,.83f,z,.25f,.24f,.25f,Gold,Lit);
                }
                if ((seed+s+1)%3==0 && s>0) DockCrane(s);
                else
                {
                    // Concrete floors, exposed columns, safety rails and stacked containers.
                    int floors = 2 + (seed + s) % 3;
                    for(int level=0;level<floors;level++)
                    {
                        float y=level*2.65f;
                        Box(s*19,y,10,9,.34f,17,0xb8c5cd);
                        for(int k=0;k<4;k++) Box(s*15,y+.34f,2.5f+5*k,.5f,2.32f,.52f,0x718398);
                        Box(s*14.6f,y+1.3f,10,.13f,.13f,17,Gold);
                    }
                    Cargo(s,s*11.9f,0,5f,seed%2==0 ? 0x327e9d : 0xe57636);
                    Cargo(s,s*11.9f,0,12f,0x566783);
                }
                return;
            }
            if (kind == Stretch.Underpass)
            {
                // Cutaway vault. A solid roof would hide the catch target from the chase camera.
                if (zone >= HighwayZoneDirector.Blossom)
                {
                    RockTunnel(s,first,last);
                    return;
                }
                Box(s*10.15f,-.2f,10,3.1f,5.6f,20,0x394460);
                Box(s*22,0,10,21,5.38f,20,0x58627b);
                Box(s*8.65f,0,10,.47f,.62f,20,0x8f9fb0);
                Box(s*8.54f,.85f,10,.13f,.13f,20,Gold,Lit);
                Box(s*8.54f,2.4f,10,.13f,.34f,20,0x237992);
                for(int j=0;j<4;j++)
                {
                    float z=2.5f+j*5f;
                    Box(s*8.55f,0,z,.54f,5.45f,.45f,0x667994);
                    Vector3 a=P(s*8.28f,4.5f,z-.23f), b=P(s*7.85f,5.46f,z-.23f);
                    Face(a,b,b+Vector3.forward*.46f,a+Vector3.forward*.46f,0xb0c4d6);
                    Box(s*8.34f,3.72f,z+1.25f,.19f,.19f,1.63f,Aqua,Lit);
                    Flat(s*7.19f,.017f,z+1.25f,.27f,1.55f,0x5296a9,Pavement);
                }
                if(first || last)
                {
                    float z=first ? .6f : 19.4f;
                    Box(s*10,0,z,3.4f,6.4f,1.1f,0x74869a);
                    for(int j=0;j<6;j++) Box(s*8.66f,j*.84f,z,.69f,.76f,1.17f,j%2==0 ? Gold : Ink);
                }
                return;
            }

            if (zone == HighwayZoneDirector.Snow) Ravine(s,last,7,0xa6e2f4,0,0x5a6c9c,0xaebfe0,0xf4f9ff);
            else if (zone == HighwayZoneDirector.Canyon) Ravine(s,last,9,0x25b9b4,Water,RockDark,RockLight,0xffb373);
            else Flat(s*36.6f,-1.8f,10,56,20,zone==2 ? 0x204578 : 0x39b9cd,Water);
            Box(s*9,-.65f,10,.85f,1.05f,20,Ink);
            Box(s*9,1,10,.2f,.16f,20,Ivory);
            for(int j=0;j<8;j++) Box(s*9,.36f,1.25f+2.5f*j,.15f,.65f,.15f,0x92a7b9);
            if (kind == Stretch.Viaduct)
            {
                // Cable stays are side faces, with no crossbeam over the playable space.
                Box(s*10.6f,-1.8f,10,1.24f,10.6f,1.43f,accent);
                Box(s*10.6f,8.8f,10,1.28f,.38f,1.46f,Ivory);
                Box(s*10.6f,9.2f,10,.45f,.32f,.45f,Gold,Lit);
                for(int j=-4;j<=4;j++)
                {
                    if (j==0) continue;
                    Vector3 a=P(s*10.35f,4.1f+Mathf.Abs(j),10), b=P(s*9.24f,.37f,10+2.4f*j);
                    Face(a,b,b+Vector3.forward*.16f,a+Vector3.forward*.16f,Ivory);
                }
                if (first || last) Box(s*9.7f,0,first ? .6f : 19.4f,1.4f,2.7f,.94f,accent);
                return;
            }
            // Marina: staggered sailing boats, timber finger piers and mooring posts.
            float dockZ = s<0 ? 3 : 17;
            Box(s*15,-.91f,dockZ,12,.36f,1.8f,0xac7255);
            for(int j=0;j<4;j++) Box(s*(11+3*j),-1.77f,dockZ,.39f,1.69f,.39f,Ink);
            float x=s*(15.5f+(seed%3)*2.4f), boatZ=10+s*1.5f;
            Box(x,-1.86f,boatZ,2.42f,.86f,6.5f,Ivory);
            Box(x,-1.29f,boatZ,2.46f,.18f,6.54f,accent);
            Box(x,-1f,boatZ,.12f,6.85f,.12f,Ink);
            Vector3 mast=P(x,-.58f,boatZ);
            Face(mast,mast+Vector3.up*6.3f,mast+P(s*.7f,.12f,2.92f),mast+P(s*.7f,0,2.92f),Ivory);
            Face(mast,mast+Vector3.up*5.2f,mast+P(-s*.45f,.22f,-2.8f),mast+P(-s*.45f,0,-2.8f),accent);
        }

        private void RoadDetails(bool entrance)
        {
            int block = seed % 11;
            if ((entrance || block==5) && zone<HighwayZoneDirector.Snow)
            {
                for(int j=-8;j<=8;j++)
                    Flat(.87f*j,.019f,5,.48f,1.68f,zone==2 ? 0x758dbb : 0xa2abba,Pavement);
            }
            if (seed%3==1 && zone<HighwayZoneDirector.Snow)
            {
                float x=seed%2==0 ? -6.6f : 6.6f;
                Disc(x,.014f,12,.55f,.55f,Ink);
                Disc(x,.019f,12,.48f,.48f,0x778696);
                Disc(x,.024f,12,.39f,.39f,0x394960);
                for(int i=-2;i<=2;i++)
                    Flat(x+i*.135f,.029f,12,.046f,.65f-.09f*Mathf.Abs(i),0x64768b);
            }
            if (block==4 || block==9)
            {
                float lane = block==4 ? 5.7f : -1.9f;
                for(int wheel=-1;wheel<=1;wheel+=2)
                {
                    Vector3 w=Vector3.right*.135f;
                    for(int j=0;j<8;j++)
                    {
                        Vector3 a=P(lane+wheel*.78f-.014f*j*j,.008f,6+j);
                        Vector3 b=P(lane+wheel*.78f-.014f*(j+1)*(j+1),.008f,7+j);
                        Face(a,a+w,b+w,b,Asphalt[zone],.96f-.018f*Mathf.Min(j,7-j),Road);
                    }
                }
            }
        }

        private void PocketPark(int s,float z)
        {
            Box(s*16,.18f,z,7,.12f,9.8f,0x77c889);
            Flat(s*14,.32f,z,4,1.6f,0xffdfa3);
            for(int i=-1;i<=1;i+=2)
            {
                Tree(s*14,z+i*3,1.2f);
                Tree(s*18,z+i*3,1.55f);
                Box(s*11,.22f,z+i*3,.9f,.36f,2.8f,Ink);
                for(int j=-1;j<=1;j++)
                    Box(s*(11+j*.32f),.58f,z+i*3,.28f,.13f,2.9f,0xfaa15a);
                Box(s*11.48f,.68f,z+i*3,.13f,.65f,2.9f,0xe98b4b);
            }
            Disc(s*16,.33f,z,1.83f,1.83f,Ivory);
            Disc(s*16,.35f,z,1.58f,1.58f,0x4fd6ee);
            Box(s*16,.35f,z,.48f,.74f,.48f,Ivory);
            Disc(s*16,1.1f,z,.72f,.72f,0xaaffff);
        }

        private void FuelStop(int s,float z)
        {
            Box(s*15,.1f,z,9,.16f,9.7f,0xa5b8bb);
            Box(s*18,.26f,z,3,3.25f,8,Ivory);
            Box(s*16.44f,.86f,z,.15f,1.98f,7.6f,0x217993);
            for(int i=-1;i<=1;i+=2)
            {
                Box(s*14,.26f,z+i*2,.32f,3.85f,.32f,Ink);
                Box(s*12,.26f,z+i*2,1,1.7f,1.12f,0xff5144);
                Box(s*11.47f,1.07f,z+i*2,.1f,.66f,.86f,Ink);
                Box(s*11.4f,1.38f,z+i*2,.1f,.17f,.65f,Aqua,Lit);
            }
            Box(s*14,3.99f,z,7.6f,.5f,8.9f,0xff5144);
            Box(s*14,4.49f,z,7.65f,.18f,8.95f,Gold,Lit);
            Box(s*14,4.67f,z,7.3f,.09f,8.65f,Ivory);
        }

        private void Landmark(int s)
        {
            int block=seed%11;
            if(zone==1 && block%3==1)
            {
                // Distant basalt islands, beyond the sailboats.
                for(int i=-1;i<=1;i++)
                {
                    float x=s*(26+2*i), z=10+i*4;
                    float h=3+(seed+i+3)%5;
                    Box(x,-1,z,4,h,4.8f,0x875979);
                    Box(x,h-1,z,4.1f,.48f,4.9f,0xff9968);
                }
            }
            if(zone==2 && block%3==2)
            {
                // Outriggers, with a neon chase pattern facing the driver.
                Box(s*10,6,9,5,.22f,.26f,Ink);
                Box(s*9,4,9,3.6f,2,.28f,Ink);
                for(int j=-1;j<=1;j++)
                {
                    float x=s*9+j;
                    int hue=j==0 ? Ivory : Aqua;
                    Face(P(x-.41f,4.49f,8.83f),P(x,5.47f,8.83f),
                         P(x+.32f,5.47f,8.83f),P(x-.09f,4.49f,8.83f),hue,1,Lit);
                }
            }
            if(zone==3 && block%2==1)
            {
                // Open-centre timing gantry keeps the racing line visible.
                Box(s*9.97f,.22f,10,.49f,6,.69f,Ink);
                Box(s*7.47f,6,10,5.5f,.98f,.66f,Ink);
                for(int j=0;j<8;j++)
                    Box(s*(5.17f+.63f*j),6.18f,9.64f,.49f,.6f,.09f,j%2==0 ? Gold : 0xff5049,Lit);
            }
        }

        private void Shoulder(int side)
        {
            float s = side;
            Flat(s*7.76f,.014f,10,.115f,20,Ivory,Pavement);
            Flat(s*8.31f,.013f,10,.12f,20,Trim[zone],zone>=2 && zone<HighwayZoneDirector.Blossom ? Lit : Pavement);
            float width = zone==1 ? 2.45f : 5.2f;
            Box(s*(8.58f+width/2),-.42f,10,width,.64f,20,Walk[zone],Pavement);
            for(int i=0;i<10;i++)
            {
                int curb = zone==HighwayZoneDirector.Port ? (i%2==0 ? Gold : Ink) : zone==3 ? (i%2==0 ? 0xff564b : Ivory) :
                    zone==2 ? (i%2==0 ? Aqua : 0x494a8a) : (i%2==0 ? 0xfff1ce : Trim[zone]);
                Box(s*8.70f,.01f,1+2*i,.26f,.235f,1.99f,curb,zone==2 ? Lit : Pavement);
                Flat(s*(8.58f+width/2),.228f,1+2*i,width-.6f,.033f,zone==1 ? 0xc16c62 : 0x808498);
                if(i%2==0) Flat(s*8.05f,.023f,1+2*i,.14f,.31f,Trim[zone],Lit);
            }
        }

        private void Tree(float x,float z,float size)
        {
            Disc(x-.16f,.24f,z+.16f,1.10f,1.06f,0x899b80);
            Box(x,.22f,z,.34f,1.85f,.34f,0xa66349);
            for(int ring=0;ring<3;ring++)
            {
                float r = size*(ring==0 ? .75f : ring==1 ? 1.08f : .92f);
                Vector3 center=P(x,1.34f+ring*.65f*size,z);
                for(int i=0;i<8;i++)
                {
                    Vector3 a=Oval(i,r,r), b=Oval(i+1,r,r);
                    Vector3 peak=Vector3.up*(ring==2 ? .71f : .65f)*size;
                    if(ring==2) Face(center+peak,center+peak+a*.38f,center+peak+b*.38f,center+peak,0xabe16f,1,Leaf);
                    int col=ring==0 ? 0x28a389 : ring==1 ? 0x63cb79 : 0xb0e769;
                    float top=ring==2 ? .38f : ring==1 ? .92f/1.08f : 1.44f;
                    Face(center+a,center+b,center+peak+b*top,center+peak+a*top,col,.79f+.21f*Mathf.Abs(Mathf.Cos(i*.57f)),Leaf);
                }
            }
        }

        private void Downtown(int s)
        {
            Flat(s*23,.03f,10,19,20,0x85c790);
            for(int k=0;k<2;k++)
            {
                float z=5+10*k;
                int v=(seed*3+k+(s>0 ? 2:0))%5;
                int lot = (seed % 11)*2+k;
                if ((s<0 && lot==3) || (s>0 && lot==15))
                {
                    PocketPark(s,z);
                    continue;
                }
                if ((s>0 && lot==6) || (s<0 && lot==17))
                {
                    FuelStop(s,z);
                    continue;
                }
                int color=Walls[v];
                int floors=1+(v%3);
                float h=3.15f+2.28f*floors;
                Box(s*16,.1f,z,6.8f,h,9.64f,color);
                Box(s*16,h,z,7.13f,.38f,9.84f,Ivory);
                Box(s*16,h+.38f,z,6.39f,.10f,9.05f,0x7993a7);
                Box(s*16,h+.48f,z+1,1.8f,.59f,2.7f,0xc8d6cf);
                Box(s*12.56f,.3f,z,.16f,2.5f,8.9f,0x235577);
                for(int j=0;j<5;j++)
                    Box(s*12.44f,.32f,z-4+j*2,.16f,2.6f,.13f,Ivory);
                for(int j=0;j<12;j++)
                    Box(s*12.07f,2.68f,z-4.125f+j*.75f,1.27f,.36f,.75f,j%2==0 ? Ivory : color);
                for(int f=0;f<floors;f++)
                {
                    float y=3.62f+f*2.23f;
                    for(int j=0;j<4;j++)
                    {
                        float wz=z-3.39f+j*2.25f;
                        Box(s*12.55f,y,wz,.18f,1.45f,1.52f,Ivory);
                        Box(s*12.43f,y+.12f,wz,.09f,1.20f,1.27f,0x407a9c);
                    }
                    for(int j=0;j<3;j++) Box(s*(13.8f+2.17f*j),y,z-4.86f,1.36f,1.29f,.14f,0x386888);
                }
                if ((lot+(s>0?3:0))%7==2)
                {
                    CafeTerrace(s,z);
                    continue;
                }
                if (v==3)
                {
                    Disc(s*10.27f,.24f,z+1f,.46f,.42f,0x899b80);
                    Box(s*10.27f,.22f,z+1f,.14f,3.52f,.14f,Ink);
                    Box(s*10.27f,3.74f,z+1f,.53f,.76f,.53f,Ivory,Lit);
                    Box(s*10.27f,4.5f,z+1f,.74f,.16f,.74f,Ink);
                }
                else Tree(s*10.27f,z+(s>0?1:-1)*1.4f,1f+v*.075f);
                Box(s*10.3f,.22f,z-3.2f,1.12f,.47f,2.55f,Ivory);
                Box(s*10.3f,.69f,z-3.2f,1.06f,.49f,2.42f,0x53bf77);
                for(int j=0;j<4;j++) Box(s*10.3f,1.18f,z-4.05f+j*.55f,.32f,.18f,.27f,j%2==0?0xff7060:Gold);
            }
        }

        private void Coast(int s)
        {
            Flat(s*38.5f,-.68f,10,55,20,0x35c8cc,Water);
            Box(s*10.81f,.55f,10,.16f,.19f,20,Ivory);
            for(int j=0;j<8;j++) Box(s*10.81f,.22f,1.25f+2.5f*j,.16f,.45f,.16f,0x79536b);
            for(int k=0;k<2;k++)
            {
                float z=4+10*k+(s>0?1:0);
                float x=9.95f*s;
                Disc(x,.234f,z,.65f,.92f,0xbf6e60);
                for(int i=0;i<5;i++) Box(x+s*.084f*i,.22f+i*.73f,z,.31f,.75f,.34f,0x9e6045);
                Vector3 top=P(x+.35f*s,3.84f,z);
                for(int i=0;i<8;i++)
                {
                    Vector3 ray=Oval(i,1,1), cross=Oval(i+2,.4f,.4f);
                    Vector3 joint=top+1.05f*ray+Vector3.up*(i%2==0?.61f:.3f);
                    Vector3 tip=top+ray*(i%2==0?2.23f:1.87f)-Vector3.up*.54f;
                    Face(top,joint+cross,tip,joint,0x4db589,1,Leaf);
                    Face(top,joint,tip,joint-cross,0x97d969,1,Leaf);
                }
            }
            if ((seed+(s>0?1:0))%3==1)
            {
                BeachCove(s);
                return;
            }
            if ((seed+(s>0?1:0))%2==0)
            {
                float x=s*(15+seed%4),z=9+seed%3;
                Box(x,-.78f,z,1.62f,.55f,4.2f,Ivory);
                Box(x,-.23f,z,.09f,4,.09f,Ink);
                Face(P(x,3.58f,z),P(x+s*1.56f,.05f,z-.85f),P(x,.05f,z),P(x,.05f,z),Ivory);
                Face(P(x,2.8f,z),P(x-s*1.35f,.08f,z+.6f),P(x,.08f,z),P(x,.08f,z),0xff7353);
            }
        }

        private void Night(int s)
        {
            Flat(s*23,0,10,19,20,0x1c2548);
            for(int k=0;k<2;k++)
            {
                float z=5+10*k;
                int v=(seed+k+(s>0?1:0))%3;
                int neon=v==0 ? 0xfa61c3 : v==1 ? Aqua : 0xb993ff;
                float h=6+v*2;
                Box(s*16,.1f,z,7,h,9.6f,0x383962);
                Box(s*16,h,z,7.14f,.17f,9.76f,neon,Lit);
                if(v!=1)
                {
                    // Short broken streaks keep reflections at the kerb, outside the driving line.
                    for(int j=0;j<5;j++)
                        Flat(s*(7.39f+j*.064f),.017f,z+.33f*j,.045f,1.8f+.7f*(j%3),neon,Reflection);
                }
                Box(s*12.4f,.33f,z,.28f,2.44f,9.48f,0x192445);
                for(int j=0;j<5;j++)
                {
                    float wz=z-3.9f+j*1.94f;
                    Box(s*12.2f,.6f,wz,.16f,1.88f,1.66f,0x5970ae);
                    for(int f=0;f<v+2;f++)
                    {
                        int window=(j+f+seed)%3==0 ? neon : 0x54639c;
                        Box(s*12.44f,3.6f+2*f,wz,.16f,.97f,1.28f,window,Lit);
                        Box(s*(13.1f+j*1.4f),3.6f+2*f,z-4.84f,.93f,.97f,.13f,window,Lit);
                    }
                }
                Box(s*11.92f,2.88f,z,1.34f,.20f,9.56f,neon,Lit);
                if (v==1)
                {
                    for(int n=0;n<3;n++)
                    {
                        float pole=2.45f+n*.65f;
                        Box(s*10.23f,.22f,z+n*.6f,.29f,pole,.26f,Ink);
                        Box(s*10.23f,pole+.22f,z+n*.6f,.36f,.97f,.29f,neon,Lit);
                    }
                    continue;
                }
                Box(s*10.22f,.22f,z,.19f,4.38f,.19f,Ink);
                Box(s*10.22f,3.3f,z,1.71f,1.9f,.21f,neon,Lit);
                Box(s*10.22f,3.39f,z-.13f,1.51f,1.72f,.13f,Ink);
                Arrow(s*10.22f,4.16f,z-.22f,neon);
                Flat(s*9.15f,.245f,z,.14f,8.95f,neon,Lit);
            }
        }

        private void Arrow(float x,float y,float z,int color)
        {
            for(int side=-1;side<=1;side+=2)
                Face(P(x,y+.63f,z),P(x+side*.58f,y+.02f,z),P(x+side*.58f,y-.35f,z),P(x,y+.24f,z),color,1,Lit);
        }

        private void Circuit(int s)
        {
            Flat(s*25,0,10,28,20,0x49294d);
            for(int i=0;i<5;i++)
            {
                Box(s*9.36f,.22f,2+i*4,.58f,.84f,3.97f,i%2==0 ? 0xff563f : Ivory);
                Box(s*9.36f,1.07f,2+i*4,.6f,.09f,3.97f,Gold,Lit);
            }
            for(int i=0;i<6;i++)
            {
                float x=s*(12.9f+i*1.3f);
                Box(x,.10f,10,1.31f,1+i*.82f,20,0x572f67);
                for(int j=0;j<14;j++)
                {
                    int hue=(j*7+i*3+seed)%5;
                    Box(x,1.1f+i*.82f,.72f+j*1.42f,.69f,.52f,1.09f,hue==1 ? Gold : hue==2 ? 0x965091 : 0xf55856);
                }
            }
            for(int i=0;i<2;i++)
            {
                float z=4+i*10+(s>0 ? 1:0);
                Box(s*10.78f,.22f,z,.20f,4.9f,.20f,Ink);
                Box(s*10.78f,5.1f,z,.33f,.19f,.33f,Gold,Lit);
                for(int r=0;r<3;r++)
                    for(int j=0;j<5;j++)
                        Box(s*(10.88f+.44f*j),3.7f+r*.44f,z,.44f,.44f,.09f,(j+r)%2==0?Ivory:Ink);
                Box(s*10.78f,.3f,z,.28f,2.6f,.28f,0xff604e,Lit);
            }
        }

        private void Marker(int s)
        {
            if (zone>=HighwayZoneDirector.Blossom)
            {
                Gateway(s);
                return;
            }
            Box(s*9.55f,.22f,.7f,.59f,5.23f,.74f,Ink);
            Box(s*9.55f,.25f,.30f,.24f,5.19f,.08f,Trim[zone],Lit);
            Box(s*9.55f,5.44f,.7f,1.95f,1.92f,.58f,Ink);
            Arrow(s*9.55f,6.24f,.34f,Trim[zone]);
            for(int j=0;j<6;j++)
                Flat(s*(7.8f-j*.4f),.023f,.37f,.34f,.68f,j%2==0?Ivory:Trim[zone]);
        }
    }
}
