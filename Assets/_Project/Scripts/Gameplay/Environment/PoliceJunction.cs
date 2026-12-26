using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HijackHighway.Gameplay.Environment
{
    internal sealed class PoliceJunction
    {
        private readonly GameObject root=new GameObject("Highway | Escape intersection");
        private readonly Material paint=new Material(Resources.Load<Shader>("VFX/HighwayPalette"));
        private readonly List<Mesh> meshes=new List<Mesh>();
        private readonly Transform road, exit, gate, red, blue, arrows;
        private readonly Transform[] smoke=new Transform[16];
        private readonly Transform[] tracks=new Transform[48];
        private readonly DistrictMesh builder=new DistrictMesh();
        private readonly TrafficSpawner traffic;
        private readonly HighwayPropSpawner props;
        private readonly List<(Transform node,Vector3 position,Quaternion rotation)> projected=new();
        private Vector3 pivot, previous;
        private int side, marks, puffs;
        private Camera rendering;
        private bool live;

        public PoliceJunction()
        {
            traffic=Object.FindFirstObjectByType<TrafficSpawner>();
            props=Object.FindFirstObjectByType<HighwayPropSpawner>();
            road=Part("Intersection",0);
            exit=Part("Exit lane",5);
            gate=Part("Roadblock",1);
            red=Part("Red",2);
            blue=Part("Blue",3);
            red.SetParent(gate,false);
            blue.SetParent(gate,false);
            arrows=Part("Escape line",6);
            var floor=road.gameObject.AddComponent<BoxCollider>();
            floor.size=new Vector3(40,.2f,17.2f);
            floor.center=new Vector3(10,-.1f,0);
            for(int i=0;i<smoke.Length;i++) smoke[i]=Part("Smoke",4);
            for(int i=0;i<tracks.Length;i++) tracks[i]=Part("Rubber",7);
        }

        private Transform Part(string name,int id)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root.transform,false);
            var mesh=new Mesh { name=name };
            meshes.Add(mesh);
            builder.BuildJunction(mesh,id);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial=paint;
            return go.transform;
        }

        public void Show(float centre,int direction,int theme)
        {
            side=direction;
            pivot=Vector3.forward*centre;
            root.transform.position=pivot;
            root.transform.localScale=new Vector3(side,1,1);
            builder.BuildJunction(meshes[0],0,theme);
            builder.BuildJunction(meshes[1],5,theme);
            gate.localPosition=Vector3.forward*9;
            exit.gameObject.SetActive(true);
            arrows.gameObject.SetActive(true);
            foreach(var node in smoke) node.gameObject.SetActive(false);
            foreach(var node in tracks) node.gameObject.SetActive(false);
            marks=puffs=0;
            root.SetActive(true);
            if(live) return;
            live=true;
            RenderPipelineManager.beginCameraRendering+=Project;
            RenderPipelineManager.endCameraRendering+=Restore;
        }

        // The traffic simulation uses distance along the highway. From ten metres before the crossing on, a lane bends
        // into the outgoing road: a quarter circle, then straight. Beyond 30 m the two roads count the same metres.
        internal static void Bend(float centre,int side,ref Vector3 pos,ref Quaternion rotation)
        {
            float z=pos.z-centre;
            if(z<=-10) return;
            float yaw=90;
            if(z>30) pos=new Vector3(side*z,pos.y,centre-side*pos.x);
            else
            {
                float x=side*pos.x, r=Mathf.Max(.5f,10-x), arc=r*Mathf.PI*.5f;
                float s=(z+10)/40*(arc+20), angle=Mathf.Min(1,s/arc)*Mathf.PI*.5f;
                yaw=angle*Mathf.Rad2Deg;
                pos=new Vector3(side*(x+r*(1-Mathf.Cos(angle))+Mathf.Max(0,s-arc)),pos.y,centre-10+r*Mathf.Sin(angle));
            }
            rotation=Quaternion.Euler(0,side*yaw,0)*rotation;
        }

        // Only the pose on screen changes, before URP culls the visible objects.
        private void Project(ScriptableRenderContext context,Camera camera)
        {
            if(rendering!=null || !exit.gameObject.activeSelf || camera.cameraType!=CameraType.Game) return;
            rendering=camera;
            if(traffic!=null)
            {
                var vehicles=traffic.Vehicles;
                for(int i=0;i<vehicles.Count;i++)
                {
                    var v=vehicles[i];
                    if(v!=null && !v.IsPlayerHijacked) ProjectNode(v.transform);
                }
            }
            if(props!=null) props.ProjectJunction(this);
        }

        internal void ProjectProps(List<GameObject> list)
        {
            foreach(var obj in list) if(obj!=null) ProjectNode(obj.transform);
        }

        private void ProjectNode(Transform node)
        {
            Vector3 pos=node.position;
            if(pos.z<=pivot.z-10) return;
            var rotation=node.rotation;
            projected.Add((node,pos,rotation));
            Bend(pivot.z,side,ref pos,ref rotation);
            node.SetPositionAndRotation(pos,rotation);
        }

        private void Restore(ScriptableRenderContext context,Camera camera)
        {
            if(camera!=rendering) return;
            foreach(var item in projected)
                if(item.node!=null) item.node.SetPositionAndRotation(item.position,item.rotation);
            projected.Clear();
            rendering=null;
        }

        private void Flash()
        {
            bool on=Mathf.Repeat(Time.unscaledTime*4,1)<.5f;
            red.gameObject.SetActive(on);
            blue.gameObject.SetActive(!on);
        }

        public void Guide(Vector3 car,bool active,bool locked)
        {
            Flash();
            builder.Guide(meshes[5],side*car.x,car.z-pivot.z,active,locked);
        }

        public void OpenStraight(float distance)
        {
            arrows.gameObject.SetActive(false);
            exit.gameObject.SetActive(false);
            gate.localPosition=new Vector3(18*Mathf.SmoothStep(0,1,(distance+10)/12),0,9);
        }

        public void Begin() => arrows.gameObject.SetActive(false);

        public void Drift(Transform car,float clock)
        {
            Flash();
            Vector3 rear=car.position-car.forward*1.38f;
            rear.y=.047f;
            if(marks==0 && puffs==0) previous=rear;
            if(clock<1.28f && marks<48 && Vector3.Distance(previous,rear)>.66f)
            {
                var delta=rear-previous;
                for(int i=-1;i<=1;i+=2)
                {
                    var strip=tracks[marks++];
                    strip.gameObject.SetActive(true);
                    strip.SetPositionAndRotation((previous+rear)*.5f+car.right*(i*.79f),
                        Quaternion.LookRotation(delta));
                    strip.localScale=new Vector3(1,1,delta.magnitude+.12f);
                }
                previous=rear;
            }
            if(puffs<16 && clock>.08f+puffs*.07f)
            {
                var puff=smoke[puffs];
                puff.position=rear+car.right*(puffs%2==0 ? .84f : -.84f);
                puff.gameObject.SetActive(true);
                puffs++;
            }
            for(int i=0;i<puffs;i++)
            {
                float t=Mathf.Clamp01((clock-.08f-i*.07f)/.55f);
                smoke[i].position+=Vector3.up*(Time.deltaTime*1.8f);
                smoke[i].localScale=Vector3.one*(Mathf.Sin(t*Mathf.PI)*(1+i%3*.27f));
            }
        }

        public void Hide()
        {
            if(!live) return;
            RenderPipelineManager.beginCameraRendering-=Project;
            RenderPipelineManager.endCameraRendering-=Restore;
            Restore(default,rendering);
            live=false;
            root.SetActive(false);
        }

        public void Dispose()
        {
            Hide();
            foreach(var mesh in meshes) Object.Destroy(mesh);
            Object.Destroy(paint);
            Object.Destroy(root);
        }
    }

    internal sealed partial class DistrictMesh
    {
        internal void Guide(Mesh mesh,float x,float z,bool active,bool locked)
        {
            vertices.Clear(); colors.Clear(); indices.Clear();
            float wave=Mathf.Repeat(Time.unscaledTime*2.1f,1);
            float start=Mathf.Min(-10,Mathf.Max(-68,z+3));
            for(int i=0;i<24;i++)
            {
                float u=start+(i+wave)*3.55f;
                if(u>19) break;
                float t=Mathf.Clamp01((u+10)/15.7f)*Mathf.PI*.5f;
                Vector3 p=P(10-(10-x)*Mathf.Cos(t)+Mathf.Max(0,u-5.7f),.082f,
                    Mathf.Min(-10,u)+10*Mathf.Sin(t));
                Vector3 f=P(Mathf.Sin(t),0,Mathf.Cos(t));
                Vector3 w=P(f.z,0,-f.x)*1.13f;
                int hue=locked ? Aqua : active ? 0x4fff87 : Gold;
                for(int k=-1;k<=1;k+=2)
                {
                    Face(p+k*w-f*.6f,p+f*.28f,p+f*1.18f,p+k*w+f*.25f,Ink);
                    Vector3 a=p+Vector3.up*.018f;
                    Face(a+k*w*.91f-f*.39f,a+f*.45f,a+f*1.04f,a+k*w*.91f+f*.16f,hue,1,Lit);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
        }

        internal void BuildJunction(Mesh mesh,int id,int theme=0)
        {
            vertices.Clear(); colors.Clear(); indices.Clear();
            mesh.Clear();
            if(id==0)
            {
                Flat(0,0,0,17.2f,20,Asphalt[theme],Road);
                Flat(-9.3f,0,0,1.4f,20,Walk[theme]);
                Box(-8.86f,.01f,0,.42f,.62f,20,Ink);
                for(int i=-4;i<=4;i++)
                {
                    Box(-8.86f,.64f,i*2,.47f,.24f,2,i%2==0 ? Gold : Ink);
                    Flat(i*1.7f,.018f,-8.5f,.8f,1.53f,0xc3ced6,Pavement);
                }
            }
            else if(id==5)
            {
                Flat(19.3f,0,0,21.4f,17.2f,Asphalt[theme]);
                Flat(0,-.3f,27,132,34,theme==2 ? 0x20284b : theme==HighwayZoneDirector.Port ? 0x425765 :
                    theme>=HighwayZoneDirector.Blossom ? Bedrock[theme-HighwayZoneDirector.Blossom] : 0x74a184);
                for(int i=-1;i<=1;i++)
                    for(int j=0;j<4;j++) Flat(12+j*5,.019f,i*3.8f,2,.14f,Ivory);
                for(int k=-1;k<=1;k+=2)
                {
                    Box(19.3f,-.2f,k*9.25f,21.4f,.4f,1.3f,Walk[theme]);
                    Flat(19.3f,.021f,k*7.76f,21.4f,.15f,Ivory);
                    for(int j=0;j<10;j++)
                        Box(10.3f+2*j,.2f,k*8.84f,1.98f,.22f,.32f,j%2==0 ? Gold : Ink);
                }
                for(int i=-4;i<=3;i++)
                {
                    float x=i*8;
                    Box(x,-.3f,16,8,.6f,12,Walk[theme]);
                    if (theme>=HighwayZoneDirector.Blossom)
                    {
                        JunctionLot(theme,x,i);
                        continue;
                    }
                    Box(x,.25f,19,7.8f,6+(i+4)%3*2,10,theme==2 ? 0x303356 : Walls[(i+4)%Walls.Length]);
                    Box(x,1,13.92f,6.7f,2,.25f,0x294174);
                    Box(x,3,13.4f,7,.4f,1,Trim[theme],Lit);
                    if (theme==HighwayZoneDirector.Port)
                    {
                        Box(x,.31f,11.65f,6.2f,2.16f,2.43f,CargoColors[(i+4)%CargoColors.Length]);
                        for(int n=-3;n<=3;n++) Box(x+n*.76f,.42f,10.41f,.09f,1.86f,.07f,Ink);
                    }
                    else Tree(x,11.6f,.92f);
                }
            }
            else if(id==6) return;
            else if(id==7) Flat(0,0,0,.21f,1,0x25324a);
            else if(id==1)
            {
                for(int i=-1;i<=1;i++)
                {
                    float x=i*5.2f;
                    Box(x,.31f,0,4.75f,.84f,2,0x172541);
                    Box(x,1,0,2.9f,.93f,1.83f,0x355a85);
                    Box(x,1.87f,0,3,.13f,1.9f,Ivory);
                    Box(x,.54f,-1,2.6f,.62f,.07f,Ivory);
                    for(int k=-1;k<=1;k+=2)
                        Box(x+k*1.55f,.02f,-.92f,.8f,.72f,.39f,0x10162a);
                }
                for(int i=-10;i<=10;i++)
                    Box(i*.79f,.13f,-1.94f,.79f,.68f,.48f,i%2==0 ? 0xf24a32 : Ivory);
                Box(0,2.3f,0,6,2,.32f,Ink);
                for(int k=-1;k<=1;k+=2)
                {
                    Box(k*2.66f,.3f,0,.15f,2,.15f,Ink);
                    for(int i=-1;i<=1;i++)
                    {
                        float x=i*1.65f;
                        Face(P(x-.76f,3.3f+k*.78f,-.18f),P(x,3.3f,-.18f),
                            P(x+.77f,3.3f,-.18f),P(x,3.3f+k*.78f,-.18f),Gold,1,Lit);
                    }
                }
            }
            else if(id==2 || id==3)
            {
                for(int i=-1;i<=1;i++)
                {
                    float x=i*5.2f+(id==2 ? -.49f : .49f);
                    int hue=id==2 ? 0xff313d : 0x339bff;
                    Box(x,2,0,.94f,.35f,.64f,hue,Lit);
                    Box(x,2.12f,-.34f,.68f,.12f,.05f,Ivory,Lit);
                    Box(x,.85f,-1.1f,.53f,.21f,.08f,hue,Lit);
                }
            }
            else
            {
                Disc(0,0,0,.72f,.61f,0xe4e9ed);
                Box(0,-.31f,0,.81f,.67f,.84f,0xdce2e8);
            }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
        }
    }
}
