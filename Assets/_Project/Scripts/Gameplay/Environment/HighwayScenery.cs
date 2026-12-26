using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Environment
{
    // The collider chunks are 88.4 m. Independent 20 m visual sections meet exactly
    // at each district boundary, including when a new district is already in view.
    internal sealed class HighwayScenery
    {
        internal static event System.Action AircraftPassed,RecordBurst;
        private const int Count = 9;
        private const int Length = 20;
        private readonly Mesh motion;
        private readonly HijackHighway.Gameplay.Player.PlayerController rider;
        private float weather;
        private readonly MeshRenderer motionRenderer;
        private bool celebrated;
        private float recordAt=-10, flyAt=-10, nextFlight=216;
        private readonly MeshFilter[] sections = new MeshFilter[Count];
        private readonly DistrictMesh builder = new DistrictMesh();
        private readonly Material paint;
        private float lastOrigin;
        private readonly float[] starts = new float[Count];
        private bool wasJunction;
        private readonly TrafficShadows shadows;
        private int last = int.MinValue;
        private readonly GameObject root;
        private static Shader palette;
        private static GameObject bankModel;
        internal static bool BankAvailable => bankModel!=null;
        private readonly GameObject bank;
        public static bool Available
        {
            get
            {
                if (palette == null) palette = Resources.Load<Shader>("VFX/HighwayPalette");
                return palette != null && palette.isSupported;
            }
        }

        public HighwayScenery()
        {
            root = new GameObject("Highway | Scenery");
            rider=Object.FindFirstObjectByType<HijackHighway.Gameplay.Player.PlayerController>();
            if (bankModel==null) bankModel=Resources.Load<GameObject>("Heist/CornerstoneBank");
            if (BankAvailable)
            {
                bank=Object.Instantiate(bankModel,root.transform,false);
                bank.name="Cornerstone Bank";
                bank.transform.localRotation=Quaternion.Euler(0,-90,0);
                var surface=Resources.Load<Material>("Heist/CornerstoneBankSurface");
                if(surface!=null)
                    foreach(var renderer in bank.GetComponentsInChildren<MeshRenderer>())
                        renderer.sharedMaterial=surface;
            }
            shadows = new TrafficShadows(root);
            paint = new Material(palette) { name = "District palette" };
            var moving=new GameObject("City motion",typeof(MeshFilter),typeof(MeshRenderer));
            moving.transform.SetParent(root.transform,false);
            motion=new Mesh {name="Street events"};
            motion.MarkDynamic();
            moving.GetComponent<MeshFilter>().sharedMesh=motion;
            motionRenderer=moving.GetComponent<MeshRenderer>();
            motionRenderer.sharedMaterial=paint;
            motionRenderer.shadowCastingMode=ShadowCastingMode.Off;
            motionRenderer.receiveShadows=false;
            for (int i = 0; i < Count + groups.Length; i++)
            {
                var go = new GameObject("Street " + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = paint;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (i < Count)
                {
                    singles[i] = renderer;
                    sections[i] = go.GetComponent<MeshFilter>();
                    sections[i].sharedMesh = new Mesh { name = "Street block " + i };
                }
                else
                {
                    int id = i - Count;
                    groups[id] = renderer;
                    renderer.enabled = false;
                    joined[id] = new Mesh { name = "Street block group " + id };
                    go.GetComponent<MeshFilter>().sharedMesh = joined[id];
                }
            }
        }

        // Keep the nine original blocks for exact corner replacement and near-camera
        // culling. Each forward batch covers three complete, aligned straight blocks.
        private const int BatchSize = 3;
        private readonly MeshRenderer[] singles = new MeshRenderer[Count];
        private readonly MeshRenderer[] groups = new MeshRenderer[2];
        private readonly Mesh[] joined = new Mesh[2];
        private readonly int[] cachedStart = { int.MinValue, int.MinValue };
        private readonly CombineInstance[] inputs = new CombineInstance[BatchSize];

        private void SetStraightBatches(int first, bool crossing)
        {
            int useGroups = 0, useSingles = (1 << Count) - 1;
            if (!crossing)
            {
                // The first two slots trail the rider. Leave incomplete groups alone.
                int ahead = first + 2;
                int aligned = ((ahead + BatchSize - 1) / BatchSize) * BatchSize;
                for (int start = aligned; start + BatchSize <= first + Count; start += BatchSize)
                {
                    int id = (start / BatchSize) % groups.Length;
                    if (cachedStart[id] != start)
                    {
                        int vertices = 0;
                        for (int k = 0; k < BatchSize; k++)
                        {
                            var mesh = sections[(start + k) % Count].sharedMesh;
                            vertices += mesh.vertexCount;
                            inputs[k] = new CombineInstance { mesh = mesh,
                                transform = Matrix4x4.Translate(Vector3.forward * (k * Length)) };
                        }
                        if (vertices > 65535) continue;
                        joined[id].Clear();
                        joined[id].CombineMeshes(inputs, true, true);
                        var bounds = joined[id].bounds;
                        bounds.Expand(.35f);
                        joined[id].bounds = bounds;
                        groups[id].transform.position = Vector3.forward * starts[start % Count];
                        cachedStart[id] = start;
                    }
                    useGroups |= 1 << id;
                    for (int k = 0; k < BatchSize; k++)
                        useSingles &= ~(1 << ((start + k) % Count));
                }
            }
            for (int i = 0; i < groups.Length; i++) groups[i].enabled = (useGroups & (1 << i)) != 0;
            for (int i = 0; i < Count; i++) singles[i].enabled = (useSingles & (1 << i)) != 0;
        }

        private void Ambient(float origin,int distance,int best,bool crossing)
        {
            if(distance==0 || origin!=lastOrigin)
            {
                celebrated=false;
                flyAt=recordAt=-10;
                nextFlight=216;
                weather=0;
            }
            float now=Time.time;
            if(best>0 && distance>best && !celebrated && !crossing)
            {
                celebrated=true;
                recordAt=now;
                RecordBurst?.Invoke();
            }
            float burst=now-recordAt;
            if(burst>1.55f) burst=-1;
            float local=distance%HighwayZoneDirector.METERS_PER_ZONE;
            if(!crossing && distance>=nextFlight && burst<0 &&
                DistrictMesh.OpenSky(distance/Length) && DistrictMesh.OpenSky(distance/Length+2))
            {
                flyAt=now;
                AircraftPassed?.Invoke();
                nextFlight=distance+547;
            }
            // Score advances in whole metres. Anchor motion to the actual vehicle instead.
            float z=rider ? rider.transform.position.z : origin+distance;
            float x=-35+30*(now-flyAt);
            if(crossing && Mathf.Abs(x)<35)
            {
                x=100;
                flyAt=-10;
                nextFlight=distance+135;
            }
            int sky=HighwayZoneDirector.Instance.ActiveTheme;
            float rain=crossing ? 0 : sky==HighwayZoneDirector.Port ? Mathf.Clamp01(Mathf.Min(local-45,DistrictMesh.ShowerEnd-local)/55) :
                sky>=HighwayZoneDirector.Blossom && DistrictMesh.OpenSky(distance/Length) ?
                Mathf.Clamp01(Mathf.Min(local,HighwayZoneDirector.METERS_PER_ZONE-local)/40) : 0;
            weather=Mathf.MoveTowards(weather,rain,Time.deltaTime*1.7f);
            bool plane=Mathf.Abs(x)<35;
            bool draw=!crossing && (plane || burst>=0 || weather>0);
            if(motionRenderer.enabled!=draw) motionRenderer.enabled=draw;
            if(draw && Time.deltaTime>0) builder.CityMotion(motion,z,now,x,burst,weather,sky);
            shadows.Update(HighwayZoneDirector.Instance.HeadlightWeight,x,z+13);
        }

        internal void Rebuild()
        {
            last = int.MinValue;
            for (int i = 0; i < cachedStart.Length; i++) cachedStart[i] = int.MinValue;
        }

        public void Update(float origin, int distance,int best)
        {
            var active=HighwayActionDirector.Instance;
            Ambient(origin,distance,best,active!=null && active.JunctionLive);
            if(bank!=null)
            {
                bool visible=distance<65;
                if(bank.activeSelf!=visible) bank.SetActive(visible);
                if(last==int.MinValue || origin!=lastOrigin)
                    bank.transform.localPosition=new Vector3(-17.65f,.215f,origin+10);
            }
            if (origin != lastOrigin)
            {
                for (int i = 0; i < cachedStart.Length; i++) cachedStart[i] = int.MinValue;
                lastOrigin = origin;
                last = int.MinValue;
            }
            int first = distance / Length - 2;
            var route=HighwayActionDirector.Instance;
            bool crossing=route!=null && route.JunctionLive;
            if (first == last && !crossing && !wasJunction) return;
            const int perZone = HighwayZoneDirector.METERS_PER_ZONE / Length;
            for (int index = first; index < first + Count; index++)
            {
                if (index >= last && index < last + Count) continue;
                int slot = (index % Count + Count) % Count;
                var section = sections[slot];
                starts[slot]=origin + index * Length;
                section.transform.SetPositionAndRotation(Vector3.forward*starts[slot],Quaternion.identity);
                int theme = HighwayZoneDirector.ThemeAt(index / perZone);
                builder.Build(section.sharedMesh, theme, index, index > 0 && index % perZone == 0);
            }
            // A fixed T module replaces exactly one 20 m section. The next section
            // is the clear runout. Rotate all subsequent sections around the same seam.
            if (crossing || wasJunction)
            {
                float centre=crossing ? route.Centre : 0;
                int side=crossing ? route.ExitSide : 0;
                Quaternion yaw=Quaternion.Euler(0,90*side,0);
                for(int i=0;i<Count;i++)
                {
                    float offset=starts[i]-centre;
                    bool replace=crossing && (Mathf.Abs(offset+10)<.5f ||
                        (side!=0 && Mathf.Abs(offset-10)<.5f));
                    var go=sections[i].gameObject;
                    if(go.activeSelf==replace) go.SetActive(!replace);
                    bool outgoing=side!=0 && offset>29;
                    go.transform.SetPositionAndRotation(outgoing ? Vector3.forward*centre+
                        yaw*(Vector3.forward*offset) : Vector3.forward*starts[i],
                        outgoing ? yaw : Quaternion.identity);
                }
            }
            if (!crossing || !wasJunction) SetStraightBatches(first, crossing);
            wasJunction=crossing;
            last = first;
        }

        public void Dispose()
        {
            foreach (var section in sections)
                if (section != null) Object.Destroy(section.sharedMesh);
            foreach (var mesh in joined) Object.Destroy(mesh);
            Object.Destroy(motion);
            shadows.Dispose();
            Object.Destroy(paint);
            Object.Destroy(root);
        }
    }
}
