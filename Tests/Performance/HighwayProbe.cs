using System;
using UnityEngine;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
#if UNITY_EDITOR
using Unity.Profiling;
#endif

// Install only in a disposable copy. No automation in the shipped player.
[DefaultExecutionOrder(5000)]
public sealed class HighwayProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        Application.runInBackground = true;
        new GameObject("Performance capture").AddComponent<HighwayProbe>();
    }

    readonly double[] times = new double[30000];
    PlayerController player;
    VehicleRageController tank;
    int stage, count, slow, gc0;
    double start, previous, elapsed;
    long draws, gcBytes, gcPeak, batches, triangles;
    int drawSamples, gcSamples;
#if UNITY_EDITOR
    ProfilerRecorder draw, batch, tris, allocation;
    void OnDestroy()
    {
        draw.Dispose(); batch.Dispose(); tris.Dispose(); allocation.Dispose();
    }
#endif
    void Start()
    {
        player = FindFirstObjectByType<PlayerController>();
        UnityEngine.Random.InitState(36035);
#if UNITY_EDITOR
        draw=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
        batch=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Batches Count");
        tris=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
        allocation=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");
#endif
        Debug.Log($"[HH36] {Application.unityVersion} {Application.platform} {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} target={Application.targetFrameRate}");
        start=Time.realtimeSinceStartupAsDouble;
    }
    void Begin(double now)
    {
        start=previous=now;
        count=slow=drawSamples=gcSamples=0;
        draws=gcBytes=gcPeak=batches=triangles=0;
        gc0=GC.CollectionCount(0);
    }
    void Capture(double now)
    {
        double ms=1000*(now-previous);
        previous=now;
        if(count<times.Length) times[count++]=ms;
        if(ms>50) slow++;
#if UNITY_EDITOR
        if(draw.Valid && draw.LastValue>0)
        {
            drawSamples++;
            draws+=draw.LastValue;
            if(batch.Valid) batches+=batch.LastValue;
            if(tris.Valid) triangles+=tris.LastValue;
        }
        if(allocation.Valid) { gcSamples++; gcBytes+=allocation.LastValue; gcPeak=Math.Max(gcPeak,allocation.LastValue); }
#endif
    }
    double P(double p) => times[Math.Max(0,(int)Math.Ceiling(count*p)-1)];
    void Report(string label,double now)
    {
        int gcs=GC.CollectionCount(0)-gc0;
        Array.Sort(times,0,count);
        double sec=now-start;
        var score=ScoreManager.Instance;
        string metrics=FormattableString.Invariant($"[HH36] {label} size={Screen.width}x{Screen.height} frames={count} sec={sec:F3} fps={count/sec:F2} p50={P(.5):F2} p95={P(.95):F2} p99={P(.99):F2} max={P(1):F2} over50={slow} dist={score.CurrentDistanceScore} gc0={gcs} draws={(drawSamples>0 ? draws/drawSamples:-1)} batches={(drawSamples>0 ? batches/drawSamples:-1)} tris={(drawSamples>0 ? triangles/drawSamples:-1)} renderSamples={drawSamples} gcBytes={(gcSamples>0?gcBytes/gcSamples:-1)} gcPeak={gcPeak} allocatedMiB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576}");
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
            Begin(now); stage=3; return;
        }
        Capture(now);
        if(elapsed<30) return;
        Report("drive",now);
        stage=4;
        Debug.Log("[HH36] DONE");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying=false;
#endif
    }
}


