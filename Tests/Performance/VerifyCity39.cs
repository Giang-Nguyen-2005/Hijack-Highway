#if UNITY_EDITOR
using UnityEngine;
using System.Reflection;
using HijackHighway.Gameplay.Environment;

public static class VerifyCity39
{
    public static void Run()
    {
        if(!HighwayScenery.Available) throw new System.Exception("Palette unavailable"); var city = new HighwayScenery();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        T Field<T>(string key) => (T)typeof(HighwayScenery).GetField(key,flags).GetValue(city);
        var set = typeof(HighwayScenery).GetMethod("SetStraightBatches",flags);
        var sections=Field<MeshFilter[]>("sections");
        var singles=Field<MeshRenderer[]>("singles");
        var groups=Field<MeshRenderer[]>("groups");
        var starts=Field<float[]>("starts");
        var builder=new DistrictMesh();
        const int perZone=HighwayZoneDirector.METERS_PER_ZONE/20;
        int total=0, checkedGroups=0;
        for(int first=-2;first<perZone*5;first++)
        {
            for(int i=first;i<first+9;i++)
            {
                int slot=(i+9)%9;
                starts[slot]=i*20+15.75f;
                sections[slot].transform.position=Vector3.forward*starts[slot];
                builder.Build(sections[slot].sharedMesh,HighwayZoneDirector.ThemeAt(i/perZone),i,i>0&&i%perZone==0);
            }
            set.Invoke(city,new object[]{first,false});
            int[] coverage=new int[9];
            for(int j=0;j<9;j++)if(singles[j].enabled)coverage[j]++;
            foreach(var group in groups)
            {
                if(!group.enabled)continue;
                checkedGroups++;
                var mesh=group.GetComponent<MeshFilter>().sharedMesh;
                var pts=mesh.vertices;
                var colors=mesh.colors32;
                var indices=mesh.triangles;
                int index=0,offset=0;
                int start=Mathf.RoundToInt((group.transform.position.z-15.75f)/20);
                for(int j=0;j<3;j++){
                    int slot=(start+j)%9;
                    coverage[slot]++;
                    var block=sections[slot].sharedMesh;
                    var vertices=block.vertices;
                    var rgb=block.colors32;
                    for(int v=0;v<vertices.Length;v++){
                        var original=sections[slot].transform.TransformPoint(vertices[v]);
                        var next=group.transform.TransformPoint(pts[v+offset]);
                        if((original-next).sqrMagnitude>1e-6f || !rgb[v].Equals(colors[v+offset]) || rgb[v].a==16)
                            throw new System.Exception("Vertex mismatch at "+start);
                    }
                    foreach(var tri in block.triangles)
                        if(indices[index++]!=tri+offset)throw new System.Exception("Index mismatch");
                    offset+=vertices.Length;
                }
                if(index!=indices.Length || offset!=pts.Length)throw new System.Exception("Extra data");
                total+=offset;
            }
            foreach(int n in coverage)if(n!=1)throw new System.Exception("Missing/duplicate");
            set.Invoke(city,new object[]{first,true});
            foreach(var r in singles)if(!r.enabled)throw new System.Exception("Junction missing");
            foreach(var r in groups)if(r.enabled)throw new System.Exception("Junction duplicate");
        }
        Debug.Log($"[City39] PASS groups={checkedGroups} vertices={total}");
    }
}
#endif

