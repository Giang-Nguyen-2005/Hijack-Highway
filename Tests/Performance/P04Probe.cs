using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Profiling;
using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Player;

// Disposable profiling project only. Never drives input, changes time, or awards progress.
[DefaultExecutionOrder(30000)]
public sealed class P04Probe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void StartProbe()
    {
        capture = retry = false;
        var root = new GameObject("P04 capture");
        DontDestroyOnLoad(root);
        root.AddComponent<P04Probe>();
    }
    internal static bool capture, retry;
    struct Row
    {
        public int frame, scene, state, tier, fps, zone, flags, gcCount;
        public float ms, cpu, gpu;
        public int alloc, draws, batches, tris, usedKB, objects;
    }
    // Fixed allocation. Disk writes only on background/quit or buffer exhaustion.
    readonly Row[] rows = new Row[60000];
    readonly FrameTiming[] timing = new FrameTiming[1];
    ProfilerRecorder alloc, draws, batches, tris, memory, objects;
    PlayerController player;
    bool swinging, suspended;
    int count, scene, lastZone, part;
    double previous;
    ulong lastTimestamp;
    string prefix;
    void Awake()
    {
        prefix = Path.Combine(Application.persistentDataPath, "P04-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        SceneManager.sceneLoaded += Loaded;
        alloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
        draws = ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
        batches = ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count");
        tris = ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
        memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Total Used Memory");
        objects = ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Object Count");
        Debug.Log($"[P04] {prefix} {Application.unityVersion} {Application.platform} {SystemInfo.graphicsDeviceName} RAM={SystemInfo.systemMemorySize}MB {Screen.width}x{Screen.height}");
    }
    void Loaded(Scene s,LoadSceneMode mode)
    {
        if (mode==LoadSceneMode.Additive) return;
        scene++;
        player=FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        lastZone=0;
        swinging=false;
    }
    static int Value(ProfilerRecorder recorder, int divisor=1)
        => recorder.Valid && recorder.Count>0 ? (int)(recorder.LastValue/divisor) : -1;
    void LateUpdate()
    {
        if (suspended) return;
        double now=Time.realtimeSinceStartupAsDouble;
        int zone=HighwayZoneDirector.Instance ? HighwayZoneDirector.Instance.CurrentZoneNumber : 0;
        bool swing=player && player.JumpingState!=null && player.JumpingState.IsSwinging;
        int flags=(swing && !swinging ? 1 : 0) | (lastZone>0 && zone>lastZone ? 2 : 0)
            | (capture ? 4 : 0) | (retry ? 8 : 0);
        swinging=swing; lastZone=zone; capture=retry=false;
        FrameTimingManager.CaptureFrameTimings();
        bool fresh=FrameTimingManager.GetLatestTimings(1,timing)>0 && timing[0].frameStartTimestamp>lastTimestamp;
        if(fresh) lastTimestamp=timing[0].frameStartTimestamp;
        var session=GameSessionManager.Instance;
        rows[count++]=new Row{
            frame=Time.frameCount, scene=scene, state=session ? (int)session.CurrentState : -1,
            tier=MobileGraphics.Level, fps=Application.targetFrameRate, zone=zone, flags=flags,
            gcCount=GC.CollectionCount(0), ms=previous==0 ? -1 : (float)((now-previous)*1000),
            cpu=fresh ? (float)timing[0].cpuFrameTime : -1, gpu=fresh ? (float)timing[0].gpuFrameTime : -1,
            alloc=Value(alloc), draws=Value(draws), batches=Value(batches), tris=Value(tris),
            usedKB=Value(memory,1024), objects=Value(objects)
        };
        previous=now;
        if(count==rows.Length) Flush();
    }
    void Flush()
    {
        if(count==0) return;
        string file=prefix+"-"+(++part).ToString("D3")+".bin";
        try
        {
            using var w=new BinaryWriter(File.Create(file));
            w.Write("HH04");
            w.Write(Application.platform+" | "+SystemInfo.deviceModel+" | "+SystemInfo.graphicsDeviceName+" | "+SystemInfo.systemMemorySize+" MB | "+Screen.width+"x"+Screen.height);
            w.Write((int)SessionState.Playing);
            w.Write(count);
            for(int i=0;i<count;i++)
            {
                ref var r=ref rows[i];
                w.Write(r.frame); w.Write(r.scene); w.Write(r.state); w.Write(r.tier); w.Write(r.fps);
                w.Write(r.zone); w.Write(r.flags); w.Write(r.gcCount);
                w.Write(r.ms); w.Write(r.cpu); w.Write(r.gpu);
                w.Write(r.alloc); w.Write(r.draws); w.Write(r.batches); w.Write(r.tris);
                w.Write(r.usedKB); w.Write(r.objects);
            }
            Debug.Log("[P04] Saved "+file);
        }
        catch(Exception e) { Debug.LogWarning("[P04] "+e.Message); }
        finally { count=0; previous=0; }
    }
    void OnApplicationPause(bool pause)
    {
        suspended=pause; previous=0;
        if(pause) Flush();
    }
    void OnApplicationQuit() => Flush();
    void OnDestroy()
    {
        SceneManager.sceneLoaded-=Loaded;
        Flush();
        alloc.Dispose(); draws.Dispose(); batches.Dispose(); tris.Dispose(); memory.Dispose(); objects.Dispose();
    }
}

