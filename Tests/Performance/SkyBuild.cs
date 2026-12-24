using UnityEditor;
using UnityEditor.Build.Reporting;
public static class SkyBuild
{
    public static void Build()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback = false;
        PlayerSettings.runInBackground = true;
        PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Embedded;
        var r = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/SampleScene.unity" }, "../Web", BuildTarget.WebGL, BuildOptions.None);
        System.IO.File.WriteAllText("../size.txt", r.summary.result + " " + r.summary.totalSize);
        if (r.summary.result != BuildResult.Succeeded) throw new System.Exception(r.summary.result.ToString());
    }
}
