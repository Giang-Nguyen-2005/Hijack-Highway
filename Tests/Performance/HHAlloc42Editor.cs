using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEditor.SceneManagement;
using UnityEngine;

// Disposable copy only. Attributes GC.Alloc samples in the main thread while HighwayProbe.Recording.
[InitializeOnLoad]
public static class HHAlloc42Editor
{
    const string Scene="Assets/Scenes/SampleScene.unity";
    static int last=-1, frames;
    static readonly Dictionary<string,long> bytes=new Dictionary<string,long>();
    static readonly Dictionary<string,int> calls=new Dictionary<string,int>();
    static long player, editor;
    static HHAlloc42Editor()
    {
        EditorApplication.update+=Tick;
        EditorApplication.playModeStateChanged+=mode=>
        {
            if(!SessionState.GetBool("HH42.auto",false)) return;
            if(mode==PlayModeStateChange.EnteredPlayMode)
            {
                var game=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
                game.Focus();
                if(SessionState.GetBool("HH42.prof",false))
                {
                    ProfilerDriver.ClearAllFrames();
                    ProfilerDriver.profileEditor=false;
                    UnityEngine.Profiling.Profiler.enableAllocationCallstacks=true;
                    ProfilerDriver.enabled=true;
                }
            }
            if(mode==PlayModeStateChange.EnteredEditMode)
            {
                if(SessionState.GetBool("HH42.prof",false)) Dump();
                SessionState.SetBool("HH42.auto",false);
                EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
        };
    }
    public static void BuildWin()
    {
        var o=new BuildPlayerOptions{scenes=new[]{Scene},locationPathName="../Win42/HH42.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development};
        var report=BuildPipeline.BuildPlayer(o);
        if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded) throw new System.Exception(report.summary.result.ToString());
    }
    public static void Play(){ Start(false); }
    public static void Profile(){ Start(true); }
    static void Start(bool prof)
    {
        EditorSceneManager.OpenScene(Scene);
        // HH42_TIER=mobile: Mobile URP quality and MEDIUM in-game graphics, as a phone would pick with >4 GB RAM.
        if(System.Environment.GetEnvironmentVariable("HH42_TIER")=="mobile")
        {
            QualitySettings.SetQualityLevel(0,true);
            PlayerPrefs.SetInt("highway.graphics.v1",1);
        }
        else
        {
            QualitySettings.SetQualityLevel(1,true);
            PlayerPrefs.DeleteKey("highway.graphics.v1");
        }
        PlayerPrefs.Save();
        Debug.Log("[HH42] tier="+QualitySettings.names[QualitySettings.GetQualityLevel()]);
        SessionState.SetBool("HH42.auto",true);
        SessionState.SetBool("HH42.prof",prof);
        EditorApplication.isPlaying=true;
    }
    static void Tick()
    {
        if(!EditorApplication.isPlaying || !SessionState.GetBool("HH42.prof",false)) return;
        int lastFrame=ProfilerDriver.lastFrameIndex;
        if(!HighwayProbe.Recording){ last=lastFrame; return; }
        int first=Mathf.Max(last+1, ProfilerDriver.firstFrameIndex);
        for(int f=first; f<=lastFrame; f++){ Process(f); Stacks(f); }
        last=lastFrame;
    }
    static readonly List<int> kids=new List<int>(), anc=new List<int>();
    static void Process(int f)
    {
        using(var view=ProfilerDriver.GetHierarchyFrameDataView(f,0,HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,HierarchyFrameDataView.columnGcMemory,false))
        {
            if(view==null || !view.valid) return;
            frames++;
            var stack=new Stack<int>(); stack.Push(view.GetRootItemID());
            while(stack.Count>0)
            {
                int id=stack.Pop();
                if(view.GetItemName(id)=="GC.Alloc")
                {
                    long b=(long)view.GetItemColumnDataAsFloat(id,HierarchyFrameDataView.columnGcMemory);
                    int n=(int)view.GetItemColumnDataAsFloat(id,HierarchyFrameDataView.columnCalls);
                    view.GetItemAncestors(id,anc);
                    var names=anc.Select(a=>view.GetItemName(a)).Where(s=>!string.IsNullOrEmpty(s)).ToList();
                    names.Reverse();
                    bool isEditor=names.Count>0 && names[0].StartsWith("EditorLoop");
                    if(isEditor) editor+=b; else player+=b;
                    string key=(isEditor?"[E] ":"[P] ")+string.Join(" > ",names.Skip(Mathf.Max(0,names.Count-4)));
                    bytes.TryGetValue(key,out var v); bytes[key]=v+b;
                    calls.TryGetValue(key,out var c); calls[key]=c+n;
                    continue;
                }
                view.GetItemChildren(id,kids);
                foreach(var k in kids) stack.Push(k);
            }
        }
    }
    static readonly Dictionary<string,long> stackBytes=new Dictionary<string,long>();
    static readonly List<ulong> addrs=new List<ulong>();
    static void Stacks(int f)
    {
        using(var raw=ProfilerDriver.GetRawFrameDataView(f,0))
        {
            if(raw==null || !raw.valid) return;
            int gc=raw.GetMarkerId("GC.Alloc");
            for(int i=0;i<raw.sampleCount;i++)
            {
                if(raw.GetSampleMarkerId(i)!=gc) continue;
                long size=raw.GetSampleMetadataCount(i)>0 ? raw.GetSampleMetadataAsLong(i,0) : 0;
                raw.GetSampleCallstack(i,addrs);
                var parts=new List<string>();
                foreach(var a in addrs)
                {
                    var m=raw.ResolveMethodInfo(a);
                    if(string.IsNullOrEmpty(m.methodName)) continue;
                    parts.Add(m.methodName+(m.sourceFileLine>0?":"+m.sourceFileLine:""));
                    if(parts.Count>=5) break;
                }
                string key=parts.Count>0?string.Join(" < ",parts):"(no stack)";
                stackBytes.TryGetValue(key,out var v); stackBytes[key]=v+size;
            }
        }
    }
    static void Dump()
    {
        var sb=new StringBuilder();
        foreach(var kv in stackBytes.OrderByDescending(k=>k.Value).Take(40))
            sb.AppendLine($"[HH42T] {kv.Value/(float)Mathf.Max(1,frames),10:F1} B/f  {kv.Key}");
        sb.AppendLine($"[HH42A] frames={frames} playerBytesPerFrame={(frames>0?player/frames:0)} editorBytesPerFrame={(frames>0?editor/frames:0)}");
        foreach(var kv in bytes.OrderByDescending(k=>k.Value).Take(60))
            sb.AppendLine($"[HH42A] {kv.Value/(float)Mathf.Max(1,frames),10:F0} B/f {calls[kv.Key]/(float)Mathf.Max(1,frames),7:F2} calls/f  {kv.Key}");
        File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(),"../alloc42.txt"),sb.ToString());
        Debug.Log(sb.ToString());
    }
}
