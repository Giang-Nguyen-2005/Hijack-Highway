using System.Collections.Generic;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Environment
{
    // One batch of soft grounding shadows, independent of mobile shadow-map quality.
    internal sealed class TrafficShadows
    {
        private readonly TrafficSpawner traffic;
        private readonly PlayerController player;
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly List<Vector3> positions = new List<Vector3>(384);
        private readonly List<Vector3> uv = new List<Vector3>(384);
        private readonly List<int> triangles = new List<int>(576);
        private float night;

        public TrafficShadows(GameObject root)
        {
            var shader = Resources.Load<Shader>("VFX/HighwayContact");
            if (shader == null || !shader.isSupported) return;
            traffic = Object.FindFirstObjectByType<TrafficSpawner>();
            player = Object.FindFirstObjectByType<PlayerController>();
            mesh = new Mesh { name = "Tyre shadows and light pools" };
            mesh.MarkDynamic();
            material = new Material(shader);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = root.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void Update(float darkness,float flyX,float flyZ)
        {
            if (mesh == null || player == null) return;
            night = .43f*darkness;
            positions.Clear(); uv.Clear(); triangles.Clear();
            if(Mathf.Abs(flyX)<17)
            {
                var centre=new Vector3(flyX,.046f,flyZ);
                Quad(centre,5.1f,.95f,.29f);
                Quad(centre,1.46f,6.26f,.23f);
                Quad(centre-Vector3.right*3.62f,.78f,2.66f,.24f);
            }
            AddCar(player.CurrentVehicle);
            if (traffic != null)
            {
                var vehicles = traffic.Vehicles;
                for(int i=0;i<vehicles.Count;i++)
                    if (vehicles[i] != player.CurrentVehicle) AddCar(vehicles[i]);
            }
            mesh.Clear();
            mesh.SetVertices(positions);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
        }

        private void AddCar(BaseVehicle vehicle)
        {
            if (vehicle == null || !vehicle.isActiveAndEnabled || !vehicle.IsOperational) return;
            var road=HighwayActionDirector.Instance;
            bool driver=vehicle==player.CurrentVehicle;
            float dz=driver ? 0 : vehicle.transform.position.z-
                (road!=null && road.ShowingTurn ? road.TrackZ : player.transform.position.z);
            if (dz < -26f || dz > 82f) return;
            var bounds = vehicle.GetApproximateWorldBounds();
            float w = Mathf.Clamp(bounds.extents.x,.65f,1.65f);
            float l = Mathf.Clamp(bounds.extents.z,1.15f,4.6f);
            float fade = Mathf.Clamp01((82f-dz)/40f);
            var p = bounds.center;
            p.y = .038f;
            Quaternion yaw=Quaternion.identity;
            if(driver && road!=null && road.ShowingTurn)
            {
                yaw=Quaternion.Euler(0,vehicle.transform.eulerAngles.y,0);
                if(vehicle.TryGetComponent<BoxCollider>(out var box))
                {
                    Vector3 size=Vector3.Scale(box.size,vehicle.transform.lossyScale);
                    w=Mathf.Clamp(Mathf.Abs(size.x)*.5f,.65f,1.65f);
                    l=Mathf.Clamp(Mathf.Abs(size.z)*.5f,1.15f,4.6f);
                    p=vehicle.transform.TransformPoint(box.center);
                    p.y=.038f;
                }
            }
            else if(!driver && road!=null && road.JunctionLive && road.ExitSide!=0 && p.z>road.Centre+30)
            {
                var pivot=Vector3.forward*road.Centre;
                yaw=Quaternion.Euler(0,90*road.ExitSide,0);
                p=pivot+yaw*(p-pivot);
            }
            int start=positions.Count;
            Vector3 centre=p;
            Quad(p + Vector3.left*.14f,w*1.62f,l*1.22f,.69f*fade/(1f+Mathf.Max(0,bounds.min.y)));
            if(night > 0 && !vehicle.IsRampAirborne)
            {
                if (!vehicle.IsOncomingTraffic)
                {
                    Vector3 rear = p - Vector3.forward*(l+.24f);
                    for(int side=-1;side<=1;side+=2)
                        Quad(rear + Vector3.right*(w*.68f*side),.65f,1.34f,1+night*fade);
                }
                p.z += (vehicle.IsOncomingTraffic ? -1f : 1f)*(l+1.18f);
                for(int s=-1;s<=1;s+=2)
                    Quad(p+Vector3.right*(w*.66f*s),1.13f,vehicle.IsOncomingTraffic ? -2.23f : 2.23f,-night*fade);
            }
            if(yaw!=Quaternion.identity)
                for(int i=start;i<positions.Count;i++) positions[i]=centre+yaw*(positions[i]-centre);
        }

        private void Quad(Vector3 p, float x, float z, float strength)
        {
            int i=positions.Count;
            positions.Add(p+new Vector3(-x,0,-z)); uv.Add(new Vector3(-1,-1,strength));
            positions.Add(p+new Vector3(x,0,-z)); uv.Add(new Vector3(1,-1,strength));
            positions.Add(p+new Vector3(x,0,z)); uv.Add(new Vector3(1,1,strength));
            positions.Add(p+new Vector3(-x,0,z)); uv.Add(new Vector3(-1,1,strength));
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
            triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
        }

        public void Dispose()
        {
            if (mesh != null) Object.Destroy(mesh);
            if (material != null) Object.Destroy(material);
        }
    }
}
