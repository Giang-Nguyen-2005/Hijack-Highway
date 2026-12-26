using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// Test builds only. Sleeps until it is opened with a link (hijackhighway://measure?to=<address>, or ?measure=<address> on the
// web). Then it writes two lines every two seconds about speed, hitches, memory and heat, and sends them to that address on
// the home network. What cannot be sent stays on the phone and goes out later.
public class PerfLink : MonoBehaviour
{
#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int PP_Thermal();
    [DllImport("__Internal")] static extern int PP_LowPower();
    [DllImport("__Internal")] static extern double PP_Memory();
    [DllImport("__Internal")] static extern double PP_Free();
    [DllImport("__Internal")] static extern string PP_Link();
#else
    static int PP_Thermal() => -1; static int PP_LowPower() => -1; static double PP_Memory() => 0; static double PP_Free() => 0; static string PP_Link() => null;
#endif
    static PerfLink live;
    string to, id; PlayerController player; Text label; Image dot;
    readonly List<float> frames = new List<float>(256); readonly List<string> queue = new List<string>();
    readonly FrameTiming[] timing = new FrameTiming[1];
    string state = "start"; float stateAt, nextAt, begun, nextLook; bool sending, reached; int gc, sent;
    double cpu, gpu, render, wait; int timed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        Application.deepLinkActivated += Open;
        var go = new GameObject("Perf link"); DontDestroyOnLoad(go); live = go.AddComponent<PerfLink>();
        Open(Application.absoluteURL);
    }

    static void Open(string url)
    {
        if (string.IsNullOrEmpty(url)) return;
        int at = url.IndexOf(url.StartsWith("hijackhighway:") ? "to=" : "measure=");
        if (at < 0) return;
        string to = url.Substring(url.IndexOf('=', at) + 1).Split('&')[0];
        live.Go(to);
    }

    static string N(double v, string f = "0.#") => v.ToString(f, CultureInfo.InvariantCulture);
    static string Kept => Path.Combine(Application.persistentDataPath, "perf-kept.txt");

    void Go(string address)
    {
        to = "http://" + address + "/m";
        if (id != null) return;
        id = Random.Range(1000, 9999).ToString();
        begun = Time.realtimeSinceStartup;
        if (File.Exists(Kept)) { queue.AddRange(File.ReadAllLines(Kept)); File.Delete(Kept); }
        var info = SystemInfo.deviceModel + " " + SystemInfo.operatingSystem + " gpu " + SystemInfo.graphicsDeviceName + " ram " + SystemInfo.systemMemorySize;
        Line("open", $"\"device\":\"{info}\",\"screen\":\"{Screen.width}x{Screen.height}\",\"target\":{Application.targetFrameRate},\"vsync\":{QualitySettings.vSyncCount},\"refresh\":{N(Screen.currentResolution.refreshRateRatio.value)}");
        var canvas = new GameObject("Perf label", typeof(Canvas)).GetComponent<Canvas>();
        canvas.transform.SetParent(transform); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30000;
        dot = new GameObject("dot").AddComponent<Image>(); dot.transform.SetParent(canvas.transform, false); dot.raycastTarget = false;
        var r = dot.rectTransform; r.anchorMin = r.anchorMax = r.pivot = Vector2.zero; float u = Screen.width / 100f; r.anchoredPosition = new Vector2(2 * u, 2 * u); r.sizeDelta = new Vector2(15 * u, 5 * u); dot.color = new Color(.8f, .5f, 0, .75f);
        label = new GameObject("fps").AddComponent<Text>(); label.transform.SetParent(dot.transform, false); label.raycastTarget = false; label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.fontSize = (int)(3.4f * u); label.alignment = TextAnchor.MiddleCenter; label.color = Color.white; label.rectTransform.sizeDelta = r.sizeDelta; label.text = "REC";
        gc = System.GC.CollectionCount(0); nextAt = Time.unscaledTime + 2f; stateAt = Time.unscaledTime;
    }

    void Line(string kind, string body)
    {
        queue.Add($"{{\"id\":\"{id}\",\"s\":{N(Time.realtimeSinceStartup - begun, "0.00")},\"k\":\"{kind}\",{body}}}");
        if (queue.Count > 4000) queue.RemoveAt(0);
    }

    string Now()
    {
        if (!player) { player = FindFirstObjectByType<PlayerController>(); if (!player) return "load"; }
        var g = HijackHighway.Core.GameSessionManager.Instance;
        if (g && g.CurrentState != HijackHighway.Core.SessionState.Playing) return FindFirstObjectByType<HijackHighway.UI.BankEscapeIntro>() is { } i && Playing(i) ? "intro" : g.CurrentState.ToString();
        var road = HighwayActionDirector.Instance; if (road && road.JunctionLive) return "exit";
        var j = player.JumpingState;
        if (player.CurrentState == j) return j.IsSkyfangFlight ? "shark" : j.IsSwinging ? "hook" : j.IsRush ? "bounce" : j.HasWings ? "wings" : "jump";
        return player.CurrentState?.GetType().Name.Replace("State", "") ?? "none";
    }
    static System.Reflection.FieldInfo playing;
    static bool Playing(object o) => (bool)(playing ??= o.GetType().GetField("playing", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)).GetValue(o);

    void Update()
    {
        if (Time.unscaledTime > nextLook) { nextLook = Time.unscaledTime + 1f; Open(PP_Link()); }
        if (id == null) return;
        float ms = Time.unscaledDeltaTime * 1000f, now = Time.unscaledTime;
        FrameTimingManager.CaptureFrameTimings();
        double c = 0, g = 0;
        if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
        { c = timing[0].cpuMainThreadFrameTime; g = timing[0].gpuFrameTime; cpu += c; gpu += g; render += timing[0].cpuRenderThreadFrameTime; wait += timing[0].cpuMainThreadPresentWaitTime; timed++; }
        string s = Now(); float since = now - stateAt;
        if (frames.Count > 0 || now > nextAt - 1.9f)
        {
            frames.Add(ms);
            if (ms > 45f)
                Line("hitch", $"\"ms\":{N(ms)},\"in\":\"{state}\",\"next\":\"{s}\",\"after\":{N(since, "0.00")},\"cpu\":{N(c)},\"gpu\":{N(g)},\"gc\":{System.GC.CollectionCount(0) - gc},\"z\":{N(player ? player.transform.position.z : 0, "0")}");
        }
        if (s != state) { state = s; stateAt = now; }
        if (now < nextAt) return;
        nextAt = now + 2f;
        if (frames.Count > 4)
        {
            float sum = 0; int a = 0, b = 0, d = 0; foreach (float f in frames) { sum += f; if (f > 20f) a++; if (f > 34f) b++; if (f > 50f) d++; }
            frames.Sort(); float P(float p) => frames[Mathf.Min(frames.Count - 1, (int)(frames.Count * p))];
            int m = Mathf.Max(1, timed); int zone = HighwayZoneDirector.Instance ? (int)(HijackHighway.Gameplay.Managers.ScoreManager.Instance ? HijackHighway.Gameplay.Managers.ScoreManager.Instance.CurrentDistanceScore : 0) : 0;
            Line("fps", $"\"fps\":{N(1000f * frames.Count / sum)},\"p50\":{N(P(.5f))},\"p95\":{N(P(.95f))},\"p99\":{N(P(.99f))},\"max\":{N(P(1f))},\"o20\":{a},\"o34\":{b},\"o50\":{d},\"n\":{frames.Count},\"cpu\":{N(cpu / m)},\"gpu\":{N(gpu / m)},\"rt\":{N(render / m)},\"wait\":{N(wait / m)},\"in\":\"{state}\",\"m\":{zone},\"mem\":{N(PP_Memory(), "0")},\"free\":{N(PP_Free(), "0")},\"mono\":{N(System.GC.GetTotalMemory(false) / 1048576.0)},\"gc\":{System.GC.CollectionCount(0) - gc},\"heat\":{PP_Thermal()},\"low\":{PP_LowPower()},\"batt\":{N(SystemInfo.batteryLevel * 100, "0")},\"plug\":\"{SystemInfo.batteryStatus}\",\"q\":{QualitySettings.GetQualityLevel()},\"scale\":{N((UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)?.renderScale ?? 0, "0.00")}");
            label.text = "REC " + Mathf.RoundToInt(1000f * frames.Count / sum);
        }
        frames.Clear(); cpu = gpu = render = wait = 0; timed = 0;
        if (!sending && queue.Count > 0) StartCoroutine(Send());
    }

    IEnumerator Send()
    {
        sending = true; int n = Mathf.Min(queue.Count, 200);
        var body = Encoding.UTF8.GetBytes(string.Join("\n", queue.GetRange(0, n)));
        using (var web = new UnityWebRequest(to, "POST"))
        {
            web.uploadHandler = new UploadHandlerRaw(body) { contentType = "text/plain" }; web.timeout = 5;
            UnityWebRequestAsyncOperation going = null;
            try { going = web.SendWebRequest(); } catch (System.InvalidOperationException e) { Debug.LogWarning("[P] " + e.Message); }
            if (going != null) yield return going;
            reached = going != null && web.result == UnityWebRequest.Result.Success;
            if (reached) { queue.RemoveRange(0, n); sent += n; }
        }
        dot.color = reached ? new Color(.05f, .55f, .25f, .75f) : new Color(.8f, .4f, 0, .75f);
        sending = false;
    }

    void OnApplicationPause(bool on)
    {
        if (id == null) return;
        Line(on ? "away" : "back", $"\"batt\":{N(SystemInfo.batteryLevel * 100, "0")},\"heat\":{PP_Thermal()}");
        frames.Clear(); nextAt = Time.unscaledTime + 2f;
        if (on) try { File.WriteAllLines(Kept, queue); } catch (IOException) { }
        else if (File.Exists(Kept)) File.Delete(Kept);
    }
}
