using System;
using UnityEngine;
using Unity.Profiling;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;

// Install only in a disposable copy. Automates a straight drive and reports counters.
[DefaultExecutionOrder(5000)]
public sealed class HighwayProbe : MonoBehaviour
{
    public static bool Recording;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        Application.runInBackground = true;
        if(!Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(),"-hh42mobile")>=0) QualitySettings.SetQualityLevel(0,true);
        new GameObject("Performance capture").AddComponent<HighwayProbe>();
    }

    readonly double[] times = new double[30000];
    readonly long[] allocs = new long[30000];
    PlayerController player;
    VehicleRageController tank;
    int stage, count, slow, gc0, zeroAllocFrames;
    double start, previous, elapsed;
    long draws, gcBytes, gcPeak, batches, triangles, setpass, shadowCasters;
    long texMax, meshMax, gfxMax;
    int drawSamples, gcSamples;
    ProfilerRecorder draw, batch, tris, allocation, setPass, texMem, meshMem, gfxMem, casters;
    void OnDestroy()
    {
        draw.Dispose(); batch.Dispose(); tris.Dispose(); allocation.Dispose();
        setPass.Dispose(); texMem.Dispose(); meshMem.Dispose(); gfxMem.Dispose(); casters.Dispose();
    }
    void Start()
    {
        player = FindFirstObjectByType<PlayerController>();
        UnityEngine.Random.InitState(36035);
        draw=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
        batch=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count");
        tris=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
        setPass=ProfilerRecorder.StartNew(ProfilerCategory.Render,"SetPass Calls Count");
        casters=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Shadow Casters Count");
        allocation=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
        texMem=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Texture Memory");
        meshMem=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Mesh Memory");
        gfxMem=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Gfx Used Memory");
        Debug.Log($"[HH42] {Application.unityVersion} {Application.platform} {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} dev={Debug.isDebugBuild} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} target={Application.targetFrameRate} rp={(QualitySettings.renderPipeline?QualitySettings.renderPipeline.name:"-")} scale={((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline).renderScale} shadowDist={((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline).shadowDistance} rec={draw.Valid},{setPass.Valid},{allocation.Valid},{texMem.Valid}");
        start=Time.realtimeSinceStartupAsDouble;
    }
    void Begin(double now)
    {
        start=previous=now;
        count=slow=drawSamples=gcSamples=zeroAllocFrames=0;
        draws=gcBytes=gcPeak=batches=triangles=setpass=shadowCasters=texMax=meshMax=gfxMax=0;
        gc0=GC.CollectionCount(0);
    }
    void Capture(double now)
    {
        double ms=1000*(now-previous);
        previous=now;
        if(count<times.Length) times[count]=ms;
        if(ms>50) slow++;
        if(draw.Valid && draw.LastValue>0)
        {
            drawSamples++;
            draws+=draw.LastValue;
            if(batch.Valid) batches+=batch.LastValue;
            if(tris.Valid) triangles+=tris.LastValue;
            if(setPass.Valid) setpass+=setPass.LastValue;
            if(casters.Valid) shadowCasters+=casters.LastValue;
        }
        if(allocation.Valid)
        {
            gcSamples++; gcBytes+=allocation.LastValue; gcPeak=Math.Max(gcPeak,allocation.LastValue);
            if(allocation.LastValue==0) zeroAllocFrames++;
            if(count<allocs.Length) allocs[count]=allocation.LastValue;
        }
        if(texMem.Valid) texMax=Math.Max(texMax,texMem.LastValue);
        if(meshMem.Valid) meshMax=Math.Max(meshMax,meshMem.LastValue);
        if(gfxMem.Valid) gfxMax=Math.Max(gfxMax,gfxMem.LastValue);
        if(count<times.Length) count++;
    }
    bool censused;
    void Census()
    {
        var byGroup=new System.Collections.Generic.Dictionary<string,int>();
        var byShader=new System.Collections.Generic.Dictionary<string,int>();
        int total=0;
        foreach(var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
        {
            if(!r.enabled || !r.isVisible) continue;
            var mats=r.sharedMaterials; int n=0;
            foreach(var m in mats){ if(!m) continue; n++; string sh=m.shader.name; byShader.TryGetValue(sh,out var c); byShader[sh]=c+1; }
            total+=n;
            var t=r.transform; while(t.parent && t.parent.parent) t=t.parent;
            string key=r.GetType().Name+" | "+(t.parent?t.parent.name+"/":"")+t.name.Replace("(Clone)","");
            byGroup.TryGetValue(key,out var g); byGroup[key]=g+n;
        }
        var sb=new System.Text.StringBuilder();
        sb.Append($"[HH42C] visibleMaterialSlots={total} cameras={Camera.allCamerasCount}");
        foreach(var c in Camera.allCameras) sb.Append($" cam:{c.name}:{c.enabled}");
        foreach(var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if(cv.isRootCanvas && cv.isActiveAndEnabled) sb.Append($" canvas:{cv.name}:{cv.renderMode}");
        sb.AppendLine();
        foreach(var kv in System.Linq.Enumerable.OrderByDescending(byGroup,k=>k.Value)) sb.AppendLine($"[HH42C] {kv.Value,4} {kv.Key}");
        foreach(var kv in System.Linq.Enumerable.OrderByDescending(byShader,k=>k.Value)) sb.AppendLine($"[HH42S] {kv.Value,4} {kv.Key}");
        long texTotal=0; var texs=new System.Collections.Generic.List<(long,string)>();
        foreach(var t in Resources.FindObjectsOfTypeAll<Texture>())
        {
            long b=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t); texTotal+=b;
            texs.Add((b,$"{t.name} {t.width}x{t.height} {(t is Texture2D t2?t2.format.ToString():t.GetType().Name)} mips={t.mipmapCount}"));
        }
        texs.Sort((a,b)=>b.Item1.CompareTo(a.Item1));
        sb.AppendLine($"[HH42X] textures={texs.Count} totalMiB={texTotal/1048576.0:F1}");
        for(int i=0;i<Math.Min(40,texs.Count);i++) sb.AppendLine($"[HH42X] {texs[i].Item1/1048576.0,7:F2} MiB {texs[i].Item2}");
        Debug.Log(sb.ToString());
    }
    double P(double p) => times[Math.Max(0,(int)Math.Ceiling(count*p)-1)];
    long A(double p) => allocs[Math.Max(0,(int)Math.Ceiling(count*p)-1)];
    void Report(string label,double now)
    {
        int gcs=GC.CollectionCount(0)-gc0;
        Array.Sort(times,0,count);
        Array.Sort(allocs,0,count);
        double sec=now-start;
        var score=ScoreManager.Instance;
        long n=Math.Max(1,drawSamples);
        string metrics=FormattableString.Invariant($"[HH42] {label} size={Screen.width}x{Screen.height} frames={count} sec={sec:F3} fps={count/sec:F2} p50={P(.5):F2} p95={P(.95):F2} p99={P(.99):F2} max={P(1):F2} over50={slow} dist={score.CurrentDistanceScore} gc0={gcs} draws={draws/n} batches={batches/n} setpass={setpass/n} casters={shadowCasters/n} tris={triangles/n} renderSamples={drawSamples} gcBytes={(gcSamples>0?gcBytes/gcSamples:-1)} gcMedian={A(.5)} gcP95={A(.95)} gcPeak={gcPeak} zeroAlloc={zeroAllocFrames} texMiB={texMax/1048576.0:F1} meshMiB={meshMax/1048576.0:F1} gfxMiB={gfxMax/1048576.0:F1} allocatedMiB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576}");
        Debug.Log(metrics);
    }
    void Update()
    {
        var session=GameSessionManager.Instance;
        if (!session || !player || stage>=4) return;
        double now=Time.realtimeSinceStartupAsDouble;
        elapsed=now-start;
        if(stage==0)
        {
            if(elapsed<6) return;
            Begin(now); stage=1; return;
        }
        if(stage==1)
        {
            Capture(now);
            if(elapsed<6) return;
            Report("lobby",now);
            session.StartRun();
            stage=2; start=now;
        }
#if UNITY_EDITOR
        if(session.CurrentState==SessionState.Paused){
            session.SendMessage("OnApplicationFocus",true);
            session.SendMessage("OnApplicationPause",false);
        }
#endif
        if(session.CurrentState==SessionState.Paused) session.ResumeGame();
        if(session.CurrentState!=SessionState.Playing) return;
        var car=player.CurrentVehicle;
        if(car)
        {
            if (!tank || tank.gameObject!=car.gameObject) tank=car.GetComponent<VehicleRageController>();
            if (tank && tank.FuelNormalized<.55f) tank.RefillFuel();
            car.GrantTemporaryInvulnerability(.5f);
        }
        if(stage==2)
        {
            if(now-start<4) return;
            Begin(now); stage=3; Recording=true; return;
        }
        Capture(now);
        if(!censused && elapsed>15 && Environment.GetEnvironmentVariable("HH42_CENSUS")=="1"){ censused=true; Census(); }
        if(elapsed<30) return;
        Recording=false;
        Report("drive",now);
        stage=4;
        Debug.Log("[HH42] DONE");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying=false;
#else
        Application.Quit();
#endif
    }
}
