using System.Collections;
using HijackHighway.Core;
using UnityEngine;

namespace HijackHighway.Systems.Time
{
    /// <summary>
    /// Central Time Management Service.
    /// Synchronizes Time.timeScale and Time.fixedDeltaTime to guarantee smooth slow-motion.
    /// Registered in ServiceLocator.
    /// </summary>
    public class TimeManager : MonoBehaviour, IService
    {
        private const float BASE_FIXED_DELTA_TIME = GameConstants.DEFAULT_FIXED_DELTA_TIME;

        private void Awake()
        {
            ServiceLocator.Register<TimeManager>(this);
        }

        private void OnDestroy()
        {
            ServiceLocator.Unregister<TimeManager>();
        }

        /// <summary>
        /// Sets global time scale and updates fixedDeltaTime synchronously.
        /// </summary>
        public void SetTimeScale(float scale)
        {
            scale = Mathf.Max(0.0f, scale);
            UnityEngine.Time.timeScale = scale;
            UnityEngine.Time.fixedDeltaTime = BASE_FIXED_DELTA_TIME * scale;
        }

        /// <summary>
        /// Triggers temporary slow-motion pulse for durationSeconds.
        /// </summary>
        public void DoSlowMotionPulse(float scale, float durationSeconds)
        {
            StartCoroutine(SlowMotionPulseRoutine(scale, durationSeconds));
        }

        private IEnumerator SlowMotionPulseRoutine(float scale, float durationSeconds)
        {
            SetTimeScale(scale);
            yield return new WaitForSecondsRealtime(durationSeconds);
            SetTimeScale(1.0f);
        }

        public void ResetTimeScale()
        {
            SetTimeScale(1.0f);
        }
    }
}
