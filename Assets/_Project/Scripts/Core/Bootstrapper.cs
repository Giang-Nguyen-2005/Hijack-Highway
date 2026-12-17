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
#if UNITY_WEBGL && !UNITY_EDITOR
            // The portrait template already budgets the canvas resolution. Avoid a second downscale.
            var pipeline = QualitySettings.renderPipeline ?? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
            if (pipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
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

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Object.FindFirstObjectByType<GameSessionManager>() == null)
            {
                GameObject systemsRoot = new GameObject("[GameSessionManager]");
                systemsRoot.AddComponent<GameSessionManager>();
            }
        }
    }
}
