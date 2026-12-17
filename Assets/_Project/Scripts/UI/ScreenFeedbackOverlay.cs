using System.Collections;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// <summary>
    /// Full-Screen Arcade Visual Feedback Layer (zero raycast blocking):
    /// - Procedural Soft Radial Vignette Glow:
    ///   * Crimson Pulse when fuel is critically low (<22%)
    ///   * Fever uses vehicle-local effects so fuel warnings remain visible
    ///   * Cool Cyan Aura during Slow-Motion leaps
    /// - Dynamic Anime Speed Lines around screen edges when Boosting, Ramp-Jumping, or Fever Rushing
    /// - Crisp Impact Screen Flash on Crashes, Ramp Launches, and Fever Activations
    /// </summary>
    public class ScreenFeedbackOverlay : MonoBehaviour
    {
        public static ScreenFeedbackOverlay Instance { get; private set; }

        private Image vignetteImage;
        private Image flashImage;
        private RectTransform speedLinesRoot;
        private readonly Image[] speedLineImages = new Image[14];

        private PlayerController playerController;
        private Coroutine flashCoroutine;
        private float currentSpeedLineAlpha;

        private void Awake()
        {
            Instance = this;
            BuildOverlayLayers();
        }

        private void Start()
        {
            playerController = FindFirstObjectByType<PlayerController>();

            BaseVehicle.OnAnyVehicleCrashed += HandleCrashFlash;
            BaseVehicle.OnRampLaunchedGlobal += HandleRampFlash;
            BaseVehicle.OnTurboPadBoostedGlobal += HandleBoostFlash;
            BaseVehicle.OnAnyObstacleSmashed += HandleSmashFlash;
        }

        private void OnDestroy()
        {
            BaseVehicle.OnAnyVehicleCrashed -= HandleCrashFlash;
            BaseVehicle.OnRampLaunchedGlobal -= HandleRampFlash;
            BaseVehicle.OnTurboPadBoostedGlobal -= HandleBoostFlash;
            BaseVehicle.OnAnyObstacleSmashed -= HandleSmashFlash;
        }

        private float animationClock;

        private void Update()
        {
            if (GameSessionManager.Instance?.CurrentState == SessionState.Paused) return;
            animationClock += Time.unscaledDeltaTime;
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();

            bool isPlaying = GameSessionManager.Instance == null || GameSessionManager.Instance.CurrentState == SessionState.Playing;
            BaseVehicle car = playerController != null ? playerController.CurrentVehicle : null;

            UpdateVignetteGlow(isPlaying, car);
            UpdateAnimeSpeedLines(isPlaying, car);
        }

        private void UpdateVignetteGlow(bool isPlaying, BaseVehicle car)
        {
            if (vignetteImage == null) return;

            Color targetColor = new Color(0f, 0f, 0f, 0f);

            if (isPlaying && car != null)
            {
                bool isSlowMo = Time.timeScale > 0.01f && Time.timeScale < 0.55f;
                var rage = car.GetComponent<VehicleRageController>();
                bool lowFuel = rage != null && !rage.FuelHeld && rage.FuelNormalized <= .3f && car.IsPlayerHijacked;

                if (lowFuel)
                {
                    float pulse = 0.14f + Mathf.Abs(Mathf.Sin(animationClock * 8f)) * 0.20f;
                    targetColor = new Color(0.95f, 0.15f, 0.15f, pulse);
                }
                else if (isSlowMo)
                {
                    // Subtle cinematic dark vignette during Slow-Mo so the Landing Ring pops clearly
                    targetColor = new Color(0.04f, 0.06f, 0.10f, 0.28f);
                }
            }

            vignetteImage.color = Color.Lerp(vignetteImage.color, targetColor, Time.unscaledDeltaTime * 9f);
        }

        private void UpdateAnimeSpeedLines(bool isPlaying, BaseVehicle car)
        {
            if (speedLinesRoot == null) return;

            float targetAlpha = 0f;
            if (isPlaying && car != null && BaseVehicle.GlobalSpeedScale > 0.05f)
            {
                float spd = car.CurrentForwardSpeed;
                if (CasualUpgradeHelper.ActiveFeverPowerupTimer > 0f || car.IsRampAirborne)
                {
                    targetAlpha = 0.36f;
                }
                else if (spd > 24.5f)
                {
                    targetAlpha = Mathf.Clamp01((spd - 24.5f) / 14f) * 0.32f;
                }
            }

            bool flying = isPlaying && playerController != null && playerController.JumpingState != null &&
                playerController.CurrentState == playerController.JumpingState;
            if (flying)
                targetAlpha = Mathf.Max(targetAlpha, .58f * playerController.JumpingState.AirPressure);
            currentSpeedLineAlpha = Mathf.Lerp(currentSpeedLineAlpha, targetAlpha,
                1f - Mathf.Exp(-Time.unscaledDeltaTime * (flying ? 16f : 9f)));

            bool visible = currentSpeedLineAlpha > 0.02f;
            if (speedLinesRoot.gameObject.activeSelf != visible)
            {
                speedLinesRoot.gameObject.SetActive(visible);
            }

            if (visible)
            {
                // Rotate & flicker radial lines for crisp comic-book velocity feel
                speedLinesRoot.Rotate(0f, 0f, 38f * Time.unscaledDeltaTime);
                for (int i = 0; i < speedLineImages.Length; i++)
                {
                    if (speedLineImages[i] == null) continue;
                    float flicker = 0.5f + 0.5f * Mathf.Sin(animationClock * 24f + i * 1.7f);
                    speedLineImages[i].color = new Color(1f, 0.98f, 0.90f, currentSpeedLineAlpha * flicker);
                }
            }
        }

        private void HandleCrashFlash(BaseVehicle v) => TriggerFlash(new Color(1f, 0.3f, 0.2f), 0.32f, 0.18f);
        private void HandleRampFlash(BaseVehicle v) { }
        private void HandleBoostFlash(BaseVehicle v) { }
        private void HandleSmashFlash(BaseVehicle v, Vector3 p) => TriggerFlash(Color.white, 0.12f, 0.08f);

        public void TriggerFlash(Color color, float peakAlpha, float duration)
        {
            if (flashImage == null) return;
            if (flashCoroutine != null) StopCoroutine(flashCoroutine);
            flashCoroutine = StartCoroutine(FlashRoutine(color, peakAlpha, duration));
        }

        private IEnumerator FlashRoutine(Color col, float peakAlpha, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (GameSessionManager.Instance?.CurrentState == SessionState.Paused)
                {
                    yield return null;
                    continue;
                }
                elapsed += Time.unscaledDeltaTime;
                float a = Mathf.Lerp(peakAlpha, 0f, elapsed / duration);
                flashImage.color = new Color(col.r, col.g, col.b, a);
                yield return null;
            }
            flashImage.color = new Color(col.r, col.g, col.b, 0f);
        }

        private void BuildOverlayLayers()
        {
            var rootRect = GetComponent<RectTransform>();
            if (rootRect == null) rootRect = gameObject.AddComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            // 1. Soft Radial Edge Vignette Texture (64x64 procedural alpha ring, zero external texture needed!)
            GameObject vigObj = new GameObject("SoftEdgeVignette");
            vigObj.transform.SetParent(transform, false);
            var vRect = vigObj.AddComponent<RectTransform>();
            vRect.anchorMin = Vector2.zero;
            vRect.anchorMax = Vector2.one;
            vRect.offsetMin = Vector2.zero;
            vRect.offsetMax = Vector2.zero;

            vignetteImage = vigObj.AddComponent<Image>();
            vignetteImage.sprite = BuildProceduralVignetteSprite();
            vignetteImage.color = new Color(0f, 0f, 0f, 0f);
            vignetteImage.raycastTarget = false;

            // 2. Radial Anime Speed Lines around perimeter
            GameObject linesObj = new GameObject("AnimeSpeedLines");
            linesObj.transform.SetParent(transform, false);
            speedLinesRoot = linesObj.AddComponent<RectTransform>();
            speedLinesRoot.anchorMin = new Vector2(0.5f, 0.5f);
            speedLinesRoot.anchorMax = new Vector2(0.5f, 0.5f);
            speedLinesRoot.sizeDelta = new Vector2(1400f, 2200f);

            for (int i = 0; i < speedLineImages.Length; i++)
            {
                float angleDeg = (360f / speedLineImages.Length) * i;
                float rad = angleDeg * Mathf.Deg2Rad;

                GameObject streak = new GameObject($"SpeedStreak_{i}");
                streak.transform.SetParent(speedLinesRoot, false);
                var sRect = streak.AddComponent<RectTransform>();
                float dist = 760f + (i % 2) * 140f;
                sRect.anchoredPosition = new Vector2(Mathf.Cos(rad) * dist, Mathf.Sin(rad) * dist);
                sRect.sizeDelta = new Vector2(460f, 8f + (i % 3) * 4f);
                sRect.localRotation = Quaternion.Euler(0f, 0f, angleDeg);

                var sImg = streak.AddComponent<Image>();
                sImg.color = new Color(1f, 1f, 1f, 0f);
                sImg.raycastTarget = false;
                speedLineImages[i] = sImg;
            }
            linesObj.SetActive(false);

            // 3. Full-Screen Impact Flash Image
            GameObject flashObj = new GameObject("ImpactScreenFlash");
            flashObj.transform.SetParent(transform, false);
            var fRect = flashObj.AddComponent<RectTransform>();
            fRect.anchorMin = Vector2.zero;
            fRect.anchorMax = Vector2.one;
            fRect.offsetMin = Vector2.zero;
            fRect.offsetMax = Vector2.zero;

            flashImage = flashObj.AddComponent<Image>();
            flashImage.color = new Color(1f, 1f, 1f, 0f);
            flashImage.raycastTarget = false;
        }

        private Sprite BuildProceduralVignetteSprite()
        {
            const int res = 64;
            Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float nx = (x / (float)(res - 1)) * 2f - 1f;
                    float ny = (y / (float)(res - 1)) * 2f - 1f;
                    float edgeDist = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.SmoothStep(0.55f, 1.32f, edgeDist);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();

            return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f));
        }
    }
}
