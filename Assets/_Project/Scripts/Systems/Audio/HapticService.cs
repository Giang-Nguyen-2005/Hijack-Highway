using HijackHighway.Core;
using HijackHighway.Systems.Save;
using UnityEngine;

namespace HijackHighway.Systems.Audio
{
    /// <summary>
    /// Mobile Haptic Feedback Service.
    /// Triggers tactile vibration on crashes and heavy impacts while respecting user settings and cooldowns.
    /// </summary>
    public class HapticService : MonoBehaviour, IService
    {
        private float lastHapticTime = -10f;
        private bool lastHeavy;
#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject vibrator, tap, slam;
        private bool initialized;

        private void AndroidPulse(bool heavy)
        {
            if (!initialized)
            {
                initialized = true;
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator == null || !vibrator.Call<bool>("hasVibrator"))
                {
                    vibrator?.Dispose();
                    vibrator = null;
                    return;
                }
                if (version.GetStatic<int>("SDK_INT") >= 26)
                {
                    using var effect = new AndroidJavaClass("android.os.VibrationEffect");
                    bool amplitude = vibrator.Call<bool>("hasAmplitudeControl");
                    tap = effect.CallStatic<AndroidJavaObject>("createOneShot", 14L, amplitude ? 74 : -1);
                    slam = effect.CallStatic<AndroidJavaObject>("createOneShot", 42L, amplitude ? 210 : -1);
                }
            }
            if (vibrator == null) return;
            var pulse = heavy ? slam : tap;
            if (pulse != null) vibrator.Call("vibrate", pulse);
            else vibrator.Call("vibrate", heavy ? 42L : 14L);
        }
#endif

        public bool IsEnabled { get; private set; } = true;

        private void Awake()
        {
            ServiceLocator.Register<HapticService>(this);
        }

        private void Start()
        {
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                IsEnabled = jsonSave.Data.hapticsEnabled;
            }
        }

        private void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            tap?.Dispose();
            slam?.Dispose();
            vibrator?.Dispose();
#endif
            ServiceLocator.Unregister<HapticService>();
        }

        public void SetHapticsEnabled(bool enabled)
        {
            IsEnabled = enabled;
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                jsonSave.Data.hapticsEnabled = enabled;
                jsonSave.SaveAll();
            }
        }

        public void TriggerImpactHaptic(bool heavy = true)
        {
            if (!IsEnabled || GameSessionManager.Instance?.CurrentState != SessionState.Playing) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now - lastHapticTime < (heavy && !lastHeavy ? .045f : .20f)) return;
            TriggerPulseInternal(heavy, now);
        }

        /// <summary>
        /// Tactile pulse for UI / Crash Photo shutter & stamp moments (respects vibration toggle).
        /// </summary>
        public void TriggerPresentationHaptic(bool heavy = false)
        {
            if (!IsEnabled) return;
            float now = UnityEngine.Time.unscaledTime;
            if (now - lastHapticTime < 0.08f) return;
            TriggerPulseInternal(heavy, now);
        }

        private void TriggerPulseInternal(bool heavy, float now)
        {
            lastHeavy = heavy;
            lastHapticTime = now;
#if UNITY_ANDROID && !UNITY_EDITOR
            try { AndroidPulse(heavy); }
            catch (AndroidJavaException)
            {
                if (heavy) Handheld.Vibrate();
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (heavy) Handheld.Vibrate();
#endif
        }
    }
}
