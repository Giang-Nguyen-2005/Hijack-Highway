using UnityEngine;
using UnityEngine.SceneManagement;

namespace HijackHighway.Core
{
    /// <summary>
    /// Game Bootstrapper responsible for setting up runtime environment before and after scene loads.
    /// Locks Portrait orientation, 60 FPS target frame rate, and guarantees GameSessionManager presence.
    /// </summary>
    public static class Bootstrapper
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeApplication()
        {
            Application.targetFrameRate = GameConstants.TARGET_FRAME_RATE;
            QualitySettings.vSyncCount = 0;
            MobileGraphics.Initialize();
#if UNITY_WEBGL && !UNITY_EDITOR
            // The portrait template already budgets the canvas resolution. Avoid a second downscale on a computer;
            // a phone browser uses the graphics levels below, because it gets hot at full resolution.
            var pipeline = QualitySettings.renderPipeline ?? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
            if (!MobileGraphics.Supported && pipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
                urp.renderScale = 1f;
#endif

            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] private static extern void HighwayMenuLoaded();
        private static bool menuReported;
#endif

        // Lifts the loading cover of the web page. sceneLoaded comes too early: the scene loads while the Unity logo still plays.
        internal static void ReportMenuFrame()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (menuReported || !UnityEngine.Rendering.SplashScreen.isFinished) return;
            menuReported = true;
            HighwayMenuLoaded();
#endif
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Object.FindFirstObjectByType<GameSessionManager>() == null)
            {
                GameObject systemsRoot = new GameObject("[GameSessionManager]");
                systemsRoot.AddComponent<GameSessionManager>();
            }
        }
    }

    internal static class MobileGraphics
    {
        private const string Key = "highway.graphics.v1";
        private static readonly string[] Names = { "LOW", "MEDIUM", "HIGH" };
        internal static int Level { get; private set; } = 2;
        internal static string Label => "GRAPHICS  <color=#59E4FF>" + Names[Level] + "</color>";
        internal static bool Supported => Application.isMobilePlatform || Application.isEditor;
        private static UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset runtime;

        private static UnityEngine.Rendering.RenderPipelineAsset original;
        private static void RestorePipeline()
        {
            if (runtime && QualitySettings.renderPipeline == runtime)
                QualitySettings.renderPipeline = original;
            if (runtime) Object.Destroy(runtime);
            runtime = null;
            Application.quitting -= RestorePipeline;
        }

        internal static void Initialize()
        {
            if (!Supported) return;
            original = QualitySettings.renderPipeline;
            Application.quitting += RestorePipeline;
            int ram = SystemInfo.systemMemorySize;
            // A browser reports its own heap, not the memory of the phone.
            bool web = Application.platform == RuntimePlatform.WebGLPlayer;
            // An iPhone 11 has under 4 GB and still holds 60 FPS on HIGH (Tests/Performance/FramePacing.md), so only Android goes by 4 GB.
            int small = Application.platform == RuntimePlatform.IPhonePlayer ? 2560 : 4096;
            int first = Application.isEditor ? 2 : !web && ram > 0 && ram <= small ? 0 : 1;
            Level = Mathf.Clamp(PlayerPrefs.GetInt(Key, first), 0, 2);
            var source = QualitySettings.renderPipeline ?? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
            if (source is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline)
            {
                // Never write the selected profile into the project's URP asset.
                runtime = Object.Instantiate(pipeline);
                QualitySettings.renderPipeline = runtime;
            }
            Apply();
        }

        internal static void Cycle()
        {
            Level = (Level + 1) % 3;
            Apply();
            PlayerPrefs.SetInt(Key, Level);
            PlayerPrefs.Save();
        }

        private static void Apply()
        {
            Application.targetFrameRate = Level == 0 ? 30 : GameConstants.TARGET_FRAME_RATE;
            if (!runtime) return;
            runtime.renderScale = Level == 0 ? .72f : Level == 1 ? .85f : 1f;
            runtime.shadowDistance = Level == 0 ? 0f : Level == 1 ? 25f : 50f;
        }

        internal static int PhotoWidth(int width) => Mathf.Min(width, Level == 0 ? 480 : Level == 1 ? 600 : width);
    }
}
