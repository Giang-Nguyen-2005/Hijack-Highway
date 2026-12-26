using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
public static class IosBuild
{
    public static void Build()
    {
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        PlayerSettings.iOS.appleEnableAutomaticSigning = false;
        // For PerfLink: time of processor and graphics chip per frame, and plain http to the laptop on the same Wi-Fi.
        PlayerSettings.enableFrameTimingStats = true;
        PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
        var r = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/SampleScene.unity" }, "../Ios", BuildTarget.iOS, BuildOptions.None);
        File.WriteAllText("../ios.txt", r.summary.result + " errors " + r.summary.totalErrors);
        if (r.summary.result != BuildResult.Succeeded) throw new System.Exception(r.summary.result.ToString());
    }

    [PostProcessBuild(100)]
    public static void Plist(BuildTarget target, string path)
    {
        if (target != BuildTarget.iOS) return;
        string file = Path.Combine(path, "Info.plist");
        var doc = new PlistDocument(); doc.ReadFromFile(file);
        doc.root.SetString("NSLocalNetworkUsageDescription", "Test build: sends frame rate, memory and heat to the laptop on the same Wi-Fi.");
        var safe = doc.root["NSAppTransportSecurity"] as PlistElementDict ?? doc.root.CreateDict("NSAppTransportSecurity");
        safe.SetBoolean("NSAllowsArbitraryLoads", true); safe.SetBoolean("NSAllowsLocalNetworking", true);
        var type = doc.root.CreateArray("CFBundleURLTypes").AddDict();
        type.SetString("CFBundleURLName", "measure"); type.CreateArray("CFBundleURLSchemes").AddString("hijackhighway");
        doc.WriteToFile(file);
    }
}
