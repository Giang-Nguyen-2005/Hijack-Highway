using System;
using System.Diagnostics;
using UnityEngine;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Save;
using HijackHighway.UI;
using Debug = UnityEngine.Debug;

// Disposable copy only. Lobby, skin shop, normal driving, then the wingsuit skill several times, one bucket per phase.
// Page address: ?look=skyfang|ember|graffiti&uses=4&shop=1
[DefaultExecutionOrder(5000)]
public sealed class SkyProbe : MonoBehaviour
{
    internal static string Look = "skyfang";
    internal static int Uses = 4; static bool shop = true; static float driveFor = 20f; static bool ramps; int pierced, placed;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Args()
    {
        string url = Application.absoluteURL ?? "";
        int q = url.IndexOf('?');
        if (q < 0) return;
        foreach (var part in url.Substring(q + 1).Split('&'))
        {
            if (part.StartsWith("look=")) Look = part.Substring(5);
            if (part.StartsWith("uses=")) Uses = int.Parse(part.Substring(5));
            if (part.StartsWith("shop=")) shop = part[5] == '1';
            if (part.StartsWith("ramp=")) ramps = part[5] == '1';
            if (part.StartsWith("drive=")) driveFor = float.Parse(part.Substring(6));
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install() { Application.runInBackground = true; new GameObject("Sky probe").AddComponent<SkyProbe>(); }

    // Filled by the timing lines patched into the effect.
    internal static double FxMs; internal static int FxVerts, FxTris;
    static readonly string[] Names = { "start","lobby","shop","home","warm","drive","launch","swoop","dive","hit","vault","leap","ride","toss","glide","after" };
    const int Cap = 9000;
    readonly float[][] ms = new float[16][];
    readonly int[] n = new int[16], slow = new int[16], vMax = new int[16], tMax = new int[16];
    readonly double[] fx = new double[16], fxMax = new double[16], sum = new double[16], alloc = new double[16];
    PlayerController player; VehicleRageController tank; UIManager ui;
    int bucket, stage, used, waited; double t0, prev; long heap; bool wasAir;
    void Start()
    {
        for (int i = 0; i < 16; i++) ms[i] = new float[Cap];
        player = FindFirstObjectByType<PlayerController>();
        ui = FindFirstObjectByType<UIManager>();
        UnityEngine.Random.InitState(36035);
        Debug.Log($"[HH36] {Application.unityVersion} {Application.platform} {SystemInfo.graphicsDeviceType} target={Application.targetFrameRate} quality={QualitySettings.GetQualityLevel()} look={Look} {Screen.width}x{Screen.height}");
        t0 = prev = Time.realtimeSinceStartupAsDouble;
        heap = GC.GetTotalMemory(false);
    }
    double entered;
    void To(int b) { if (b == bucket) return; bucket = b; entered = Time.realtimeSinceStartupAsDouble; Debug.Log("[PH] " + Names[b]); }
    void Next(int s, int b, double now) { stage = s; t0 = now; To(b); }
    void Update()
    {
        double now = Time.realtimeSinceStartupAsDouble;
        float d = (float)((now - prev) * 1000); prev = now;
        long h = GC.GetTotalMemory(false);
        int b = bucket;
        if (n[b] < Cap) ms[b][n[b]++] = d;
        sum[b] += d; if (d > 45) { slow[b]++; Debug.Log(FormattableString.Invariant($"[HH36] HITCH {d:F0} ms in {Names[b]} {now - entered:F2}s after it began, {ScoreManager.Instance?.CurrentDistanceScore} m, use {used}")); }
        if (h > heap) alloc[b] += h - heap; heap = h;
        fx[b] += FxMs; if (FxMs > fxMax[b]) fxMax[b] = FxMs;
        if (FxVerts > vMax[b]) vMax[b] = FxVerts; if (FxTris > tMax[b]) tMax[b] = FxTris;
        FxMs = 0; FxVerts = FxTris = 0;

        var session = GameSessionManager.Instance;
        if (!session || !player) return;
        double t = now - t0;
        if (stage == 0) { if (t > 6) Next(1, 1, now); return; }
        if (stage == 1) { if (t > 6) { if (shop) { ui.SendMessage("OpenLooks"); Next(2, 2, now); } else Next(3, 3, now); } return; }
        if (stage == 2) { if (t > 14) { ui.SendMessage("Home"); Next(3, 3, now); } return; }
        if (stage == 3) { if (t > 1) { session.StartRun(); Next(4, 4, now); } return; }
        if (session.CurrentState == SessionState.Paused) session.ResumeGame();
        if (session.CurrentState != SessionState.Playing) { if (++waited % 300 == 0) Debug.Log("[HH36] state " + session.CurrentState); return; }
        var car = player.CurrentVehicle;
        if (car)
        {
            if (!tank || tank.gameObject != car.gameObject) tank = car.GetComponent<VehicleRageController>();
            if (tank && tank.FuelNormalized < .55f) tank.RefillFuel();
            car.GrantTemporaryInvulnerability(.5f);
        }
        if (stage == 7) return;
        if (stage == 4) { if (t > 4) Next(5, 5, now); return; }
        if (stage == 5) { if (t > driveFor) { if (Uses == 0) { stage = 7; Report(); } else Next(6, 15, now); } return; }
        // stage 6: use the skill, then drive a little, again and again
        var jump = player.JumpingState;
        bool air = player.CurrentState == jump;
        if (air)
        {
            wasAir = true;
            int p = jump.ProbePhase;
            To(p > 0 ? 5 + p : 14);
            if (ramps && p == 7)
            {
                var props = FindFirstObjectByType<HijackHighway.Gameplay.Environment.HighwayPropSpawner>();
                float z = jump.Hunt.Stage.z + jump.Hunt.Nose.z, x = jump.Hunt.Stage.x + jump.Hunt.Nose.x;
                if (placed != used + 1) { placed = used + 1; foreach (float l in new[] { -5.7f, -1.9f, 1.9f, 5.7f }) { props.ProbeRamp(l, z + 40f); props.ProbeBarrier(l, z + 75f); } }
                pierced += props.ProbePierce(x, z - 8f, z - 2f);
            }
            jump.ProbeSteer(Mathf.Sin((float)t * 2.2f) * .02f);
            if (p == 0 && jump.GlideSeconds > 1.3f) jump.ProbeRescue();
            return;
        }
        To(15);
        if (wasAir) { wasAir = false; used++; t0 = now; Debug.Log($"[HH36] use {used} ended in {player.CurrentState?.GetType().Name}"); }
        if (used >= Uses) { if (t > 2) { stage = 7; Report(); } return; }
        if (t > 3.5 && player.CurrentState == player.RidingState && car)
        {
            player.Traffic.ProbeWings();
            player.TransitionToState(jump);
        }
    }
    void Report()
    {
        for (int b = 1; b < 16; b++)
        {
            int c = n[b]; if (c == 0) continue;
            var a = ms[b]; Array.Sort(a, 0, c);
            float P(double p) => a[Math.Max(0, (int)Math.Ceiling(c * p) - 1)];
            Debug.Log(FormattableString.Invariant($"[HH36] UNITY {Names[b]} frames={c} fps={1000 * c / sum[b]:F1} p50={P(.5):F1} p95={P(.95):F1} p99={P(.99):F1} max={P(1):F1} over50={slow[b]} fxAvg={fx[b] / c:F3} fxMax={fxMax[b]:F2} verts={vMax[b]} tris={tMax[b]} allocPerFrame={alloc[b] / c:F0}"));
        }
        Debug.Log($"[HH36] distance {ScoreManager.Instance.CurrentDistanceScore}");
        if (ramps) Debug.Log($"[HH36] PIERCED {pierced} prop-frames");
        Debug.Log("[HH36] DONE");
    }
    internal static double Now => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
}
