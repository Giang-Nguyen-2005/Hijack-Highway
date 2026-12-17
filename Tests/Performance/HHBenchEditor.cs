using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class HHBenchEditor
{
    const string Scene="Assets/Scenes/SampleScene.unity";
    public static void Build()
    {
        PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.decompressionFallback=false;
        PlayerSettings.runInBackground=true;
        var report=BuildPipeline.BuildPlayer(new[]{Scene},"../Web36",BuildTarget.WebGL,BuildOptions.None);
        if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new System.Exception(report.summary.result.ToString());
    }
    public static void Play()
    {
        EditorSceneManager.OpenScene(Scene);
        SessionState.SetBool("HH36.auto",true);
        EditorApplication.isPlaying=true;
    }
    [InitializeOnLoadMethod]
    static void Watch()
    {
        EditorApplication.playModeStateChanged += mode=>
        {
            if(!SessionState.GetBool("HH36.auto",false)) return;
            if(mode==PlayModeStateChange.EnteredPlayMode)
            {
                var game=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
                game.Focus();
            }
            if(mode==PlayModeStateChange.EnteredEditMode)
            {
                SessionState.SetBool("HH36.auto",false);
                EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
        };
    }
}
