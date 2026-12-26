using System;
using HijackHighway.Core.Input;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Audio;
using HijackHighway.Systems.CrashPhotos;
using HijackHighway.Systems.Effects;
using HijackHighway.Systems.Monetization;
using HijackHighway.Systems.Pool;
using HijackHighway.Systems.Save;
using HijackHighway.Systems.Time;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HijackHighway.Core
{
    public enum SessionState
    {
        WaitingToStart,
        Playing,
        Paused,
        GameOver
    }

    /// <summary>
    /// Central Game Session & Difficulty Orchestrator.
    /// Bootstraps any missing core services in the scene, controls Tap-to-Start, Pause/Resume,
    /// progressive highway speed scaling, and Second-Chance Revive state.
    /// </summary>
    public class GameSessionManager : MonoBehaviour, IService
    {
        public static GameSessionManager Instance { get; private set; }

        /// <summary>
        /// Set true when pressing "PLAY AGAIN" so reload skips Title overlay for instant arcade retry!
        /// </summary>
        public static bool AutoStartNextReload { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLaunchMode() => AutoStartNextReload = false;

        public event Action<SessionState> OnSessionStateChanged;

        public SessionState CurrentState { get; private set; } = SessionState.WaitingToStart;
        public bool HasUsedReviveThisRun { get; private set; }

        private PlayerController playerController;
        private ScoreManager scoreManager;
        private float prePauseTimeScale = 1.0f;
        private float prePauseFixedStep;
        private bool backgrounded, lostFocus, changingScene, reviving;

        private void OnApplicationPause(bool paused)
        {
            backgrounded = paused;
            if (!paused) return;
            if (CurrentState == SessionState.Playing) PauseGame();
            else PersistProgress();
        }

        // A scene change, a pause and a quit can occur back-to-back. RunLedger credits deltas only.
        private void PersistProgress()
        {
            if (CurrentState == SessionState.Playing || CurrentState == SessionState.Paused)
            {
                if (!scoreManager) scoreManager = ScoreManager.Instance;
                if (scoreManager)
                {
                    scoreManager.Checkpoint();
                    return;
                }
            }
            if (ServiceLocator.TryGet<ISaveService>(out var service) && service is JsonSaveService save && save)
                save.SaveAll();
        }

        private void OnApplicationQuit() => PersistProgress();

        private void OnApplicationFocus(bool focused)
        {
            lostFocus = !focused;
            if (focused) return;
            if (CurrentState == SessionState.Playing) PauseGame();
            else if (!backgrounded) PersistProgress();
        }

        private void Awake()
        {
            Instance = this;
            CasualUpgradeHelper.ActiveMagnetPowerupTimer = 0f;
            CasualUpgradeHelper.ResetFever();
            ServiceLocator.Register<GameSessionManager>(this);
            EnsureCoreSceneServices();
        }

        private void Start()
        {
            playerController = FindFirstObjectByType<PlayerController>();
            scoreManager = FindFirstObjectByType<ScoreManager>();

            PlayerController.OnPlayerDiedGlobal += HandlePlayerDied;

            if (AutoStartNextReload)
            {
                AutoStartNextReload = false;
                StartRun();
            }
            else
            {
                EnterWaitingToStart();
            }
        }

        private void OnDestroy()
        {
            PlayerController.OnPlayerDiedGlobal -= HandlePlayerDied;
            BaseVehicle.GlobalSpeedScale = 1.0f;
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = GameConstants.DEFAULT_FIXED_DELTA_TIME;
            if (Instance == this)
            {
                Instance = null;
                ServiceLocator.Unregister<GameSessionManager>();
            }
        }

        private double impactEnd;
        private float impactScale, beforeImpact;
        public bool IsImpactFrozen => impactEnd > 0 && impactScale == 0f && CurrentState == SessionState.Playing;

        public void BeginImpact(float seconds, float scale)
        {
            if (CurrentState != SessionState.Playing || seconds <= 0f) return;
            SetGuideSpeed(1f);
            if (impactEnd > 0 && Time.timeScale == impactScale && scale >= impactScale) return;
            EndImpact();
            if (Time.timeScale < 0.5f) return;
            beforeImpact = Time.timeScale;
            impactScale = Mathf.Clamp01(scale);
            impactEnd = Time.unscaledTimeAsDouble + seconds;
            Time.timeScale = impactScale;
        }

        private void EndImpact()
        {
            // A later jump may already have taken ownership of time scale.
            if (impactEnd > 0 && Time.timeScale == impactScale) Time.timeScale = beforeImpact;
            impactEnd = 0;
        }

        // From the second map on: one gear when a map begins, a smaller one in the middle of it.
        private static readonly float[] Gears = { .11f, .05f, .07f, .04f, .05f, .03f, .04f, .02f, .03f, .02f };

        private float DriveSpeed()
        {
            float metres = scoreManager != null ? scoreManager.CurrentDistanceScore : 0f;
            float pace = 1f + .16f * Mathf.InverseLerp(200f, 500f, metres) + .10f * Mathf.InverseLerp(500f, 880f, metres);
            // Every new map is a gear up that can be felt, and the pace holds steady until the next one.
            const float half = HijackHighway.Gameplay.Environment.HighwayZoneDirector.METERS_PER_ZONE * .5f;
            float from = 2f * half;
            foreach (float gear in Gears)
            {
                pace += gear * Mathf.InverseLerp(from, from + 70f, scoreManager != null ? scoreManager.RoadMetres : 0f);
                from += half;
            }
            return pace;
        }

        #if DEVELOPMENT_BUILD && !UNITY_EDITOR
        // Fixed-size frame histogram. A report is emitted every 10 seconds of foreground play.
        private readonly int[] frameBins = new int[251];
        private int samples, collections, over50;
        private float sampleTime, maxMs;
        private bool skipFrame = true;

        private void SamplePerformance()
        {
            if (CurrentState != SessionState.Playing || backgrounded || lostFocus)
            {
                skipFrame = true;
                return;
            }
            if (skipFrame)
            {
                skipFrame = false;
                collections = System.GC.CollectionCount(0);
                samples = over50 = 0;
                sampleTime = maxMs = 0;
                System.Array.Clear(frameBins, 0, frameBins.Length);
                return;
            }
            float dt = Time.unscaledDeltaTime;
            float ms = dt * 1000f;
            sampleTime += dt;
            maxMs = Mathf.Max(maxMs, ms);
            if (ms > 50f) over50++;
            frameBins[Mathf.Clamp(Mathf.CeilToInt(ms), 0, 250)]++;
            samples++;
            if (sampleTime < 10f) return;
            int target = Mathf.CeilToInt(samples * .95f);
            int p95 = 0;
            while (p95 < 250 && (target -= frameBins[p95]) > 0) p95++;
            long memory = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576;
            Debug.Log($"[HHPerf] {MobileGraphics.Label} FPS={samples/sampleTime:F1} p95_ms={p95} max_ms={maxMs:F1} over50ms={over50} unityMiB={memory} GC0={System.GC.CollectionCount(0)-collections}");
            skipFrame = true;
        }
#endif

        private void Update()
        {
#if DEVELOPMENT_BUILD && !UNITY_EDITOR
            SamplePerformance();
#endif
            Bootstrapper.ReportMenuFrame();
            if (impactEnd > 0 && Time.unscaledTimeAsDouble >= impactEnd) EndImpact();
            if (CurrentState == SessionState.Playing)
            {
                if (CasualUpgradeHelper.ActiveMagnetPowerupTimer > 0f)
                {
                    CasualUpgradeHelper.ActiveMagnetPowerupTimer -= Time.deltaTime;
                }

                CasualUpgradeHelper.TickFever(Time.deltaTime);

                if (scoreManager != null)
                {
                    BaseVehicle.GlobalSpeedScale = DriveSpeed();
                }
            }
        }

        private void EnsureCoreSceneServices()
        {
            if (!ServiceLocator.TryGet<ISaveService>(out _) && FindFirstObjectByType<JsonSaveService>() == null)
            {
                gameObject.AddComponent<JsonSaveService>();
            }

            if (!ServiceLocator.TryGet<ObjectPooler>(out _) && FindFirstObjectByType<ObjectPooler>() == null)
            {
                gameObject.AddComponent<ObjectPooler>();
            }

            if (!ServiceLocator.TryGet<TimeManager>(out _) && FindFirstObjectByType<TimeManager>() == null)
            {
                gameObject.AddComponent<TimeManager>();
            }

            if (!ServiceLocator.TryGet<HapticService>(out _) && FindFirstObjectByType<HapticService>() == null)
            {
                gameObject.AddComponent<HapticService>();
            }

            if (!ServiceLocator.TryGet<IAudioService>(out _) && FindFirstObjectByType<AudioService>() == null)
            {
                gameObject.AddComponent<AudioService>();
            }

            if (!ServiceLocator.TryGet<EffectManager>(out _) && FindFirstObjectByType<EffectManager>() == null)
            {
                gameObject.AddComponent<EffectManager>();
            }

            if (!ServiceLocator.TryGet<CrashPhotoDirector>(out _) && FindFirstObjectByType<CrashPhotoDirector>() == null)
            {
                gameObject.AddComponent<CrashPhotoDirector>();
            }

            if (!ServiceLocator.TryGet<RewardedAdService>(out _) && FindFirstObjectByType<RewardedAdService>() == null)
            {
                gameObject.AddComponent<RewardedAdService>();
            }

            if (FindFirstObjectByType<HighwayPropSpawner>() == null)
            {
                gameObject.AddComponent<HighwayPropSpawner>();
            }

            if (FindFirstObjectByType<HighwayZoneDirector>() == null)
            {
                gameObject.AddComponent<HighwayZoneDirector>();
            }

            if (FindFirstObjectByType<HighwayActionDirector>() == null)
            {
                gameObject.AddComponent<HighwayActionDirector>();
            }
        }

        public void EnterWaitingToStart()
        {
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = GameConstants.DEFAULT_FIXED_DELTA_TIME;
            BaseVehicle.GlobalSpeedScale = 0.0f;
            SetGameplayInputActive(false);

            CurrentState = SessionState.WaitingToStart;
            OnSessionStateChanged?.Invoke(CurrentState);
        }

        public void StartRun()
        {
            if (CurrentState != SessionState.WaitingToStart || changingScene) return;

            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = GameConstants.DEFAULT_FIXED_DELTA_TIME;
            BaseVehicle.GlobalSpeedScale = 1.0f;
            SetGameplayInputActive(true);

            CurrentState = SessionState.Playing;
            OnSessionStateChanged?.Invoke(CurrentState);
            if (lostFocus || backgrounded) PauseGame();
        }

        private float guideScale, guidePrevious, guideStep;
        internal void SetGuideSpeed(float factor)
        {
            if (guideScale > 0f)
            {
                // An impact, a jump, or a police turn can replace our clock.
                if (Mathf.Approximately(Time.timeScale,guideScale))
                {
                    Time.timeScale = guidePrevious;
                    Time.fixedDeltaTime = guideStep;
                }
                guideScale = 0f;
            }
            if (factor >= 1f || CurrentState != SessionState.Playing || impactEnd > 0 ||
                playerController == null || (HighwayActionDirector.Instance?.JunctionLive == true &&
                HighwayActionDirector.Instance.Prompt == false)) return;
            bool flying = playerController.CurrentState == playerController.JumpingState;
            if (!flying && playerController.CurrentState != playerController.RidingState) return;
            float expected = flying ? GameConstants.DEFAULT_SLOWMO_TIMESCALE : 1f;
            if (!Mathf.Approximately(Time.timeScale,expected)) return;
            guidePrevious = Time.timeScale;
            guideStep = Time.fixedDeltaTime;
            guideScale = expected * Mathf.Clamp(factor,.05f,1f);
            Time.timeScale = guideScale;
            Time.fixedDeltaTime = Mathf.Max(.002f,guideStep*factor);
        }

        public void PauseGame()
        {
            if (CurrentState != SessionState.Playing || changingScene) return;

            SetGuideSpeed(1f);
            EndImpact();
            if (playerController)
            {
                playerController.RidingState?.CancelRelease();
                playerController.JumpingState?.CancelBufferedInput();
            }
            HighwayActionDirector.Instance?.CancelTurnInput();
            prePauseTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            prePauseFixedStep = Time.fixedDeltaTime;
            Time.timeScale = 0.0f;
            SetGameplayInputActive(false);

            CurrentState = SessionState.Paused;
            PersistProgress();
            OnSessionStateChanged?.Invoke(CurrentState);
        }

        public void ResumeGame()
        {
            if (CurrentState != SessionState.Paused || backgrounded || lostFocus || changingScene) return;

            Time.timeScale = prePauseTimeScale;
            Time.fixedDeltaTime = prePauseFixedStep;
            SetGameplayInputActive(true);

            CurrentState = SessionState.Playing;
            OnSessionStateChanged?.Invoke(CurrentState);
        }

        private void HandlePlayerDied()
        {
            if (CurrentState != SessionState.Playing || changingScene) return;
            SetGuideSpeed(1f);
            EndImpact();
            SetGameplayInputActive(false);
            CurrentState = SessionState.GameOver;
            Time.timeScale = 0f;
            BaseVehicle.GlobalSpeedScale = 0f;
            if (scoreManager == null) scoreManager = ScoreManager.Instance;
            if (scoreManager != null) scoreManager.StopTrackingAndSave();
            OnSessionStateChanged?.Invoke(CurrentState);
        }

        public bool TriggerSecondChanceRevive()
        {
            if (CurrentState != SessionState.GameOver || HasUsedReviveThisRun || changingScene || reviving) return false;
            // A delayed reward remains redeemable from Game Over after returning to the app.
            if (backgrounded || lostFocus) return false;
            if (!scoreManager) scoreManager = ScoreManager.Instance;
            if (!scoreManager) return false;
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            if (playerController == null) return false;
            reviving = true;
            try
            {
                if (!playerController.TryRevivePlayer()) return false;
                HasUsedReviveThisRun = true;
                scoreManager.ResumeTrackingAfterRevive();
                BaseVehicle.GlobalSpeedScale = DriveSpeed();
                Time.fixedDeltaTime = GameConstants.DEFAULT_FIXED_DELTA_TIME;
                Time.timeScale = 1f;
                CurrentState = SessionState.Playing;
                SetGameplayInputActive(true);
                OnSessionStateChanged?.Invoke(CurrentState);
                if (lostFocus || backgrounded) PauseGame();
                return true;
            }
            finally { reviving = false; }
        }

        public void RestartImmediate()
        {
            if (changingScene) return;
            changingScene = true;
            SetGameplayInputActive(false);
            PersistProgress();
            AutoStartNextReload = true;
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = GameConstants.DEFAULT_FIXED_DELTA_TIME;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void ReturnToMainMenu()
        {
            if (changingScene) return;
            changingScene = true;
            SetGameplayInputActive(false);
            PersistProgress();
            AutoStartNextReload = false;
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = GameConstants.DEFAULT_FIXED_DELTA_TIME;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void SetGameplayInputActive(bool active)
        {
            if (ServiceLocator.TryGet<IInputService>(out var input))
            {
                input.IsInputEnabled = active;
            }
            else
            {
                var found = FindFirstObjectByType<MobileInputService>();
                if (found != null) found.IsInputEnabled = active;
            }
        }
    }
}
