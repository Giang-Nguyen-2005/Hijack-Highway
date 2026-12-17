using System;
using System.Collections;
using HijackHighway.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.Systems.Monetization
{
    /// <summary>
    /// Monetization Adapter Service for Rewarded Video Ads (Revive & 2x Coins).
    /// Ready to plug in Google AdMob / AppLovin MAX / Unity LevelPlay SDK callbacks.
    /// Provides a clean 1.2s simulated ad overlay in Editor/Test builds so monetization loops can be tested end-to-end.
    /// </summary>
    public class RewardedAdService : MonoBehaviour, IService
    {
        private GameObject simulatedAdOverlay;
        private TextMeshProUGUI statusLabel;
        private Image progressBarFill;
        private bool isShowingAd;

        // Only development builds may simulate a successful ad.
        internal static bool Available => ServiceLocator.TryGet<RewardedAdService>(out var ads) &&
            ads && ads.IsRewardedAdReady;
        public bool IsRewardedAdReady => (Application.isEditor || Debug.isDebugBuild) && isActiveAndEnabled && !isShowingAd;
        internal bool Showing => isShowingAd;

        private void Awake()
        {
            ServiceLocator.Register<RewardedAdService>(this);
        }

        private void OnDestroy()
        {
            ServiceLocator.Unregister<RewardedAdService>();
        }

        public void ShowRewardedAd(string placementId, Action onRewardEarned, Action onAdClosedOrFailed = null)
        {
            if (!IsRewardedAdReady) { onAdClosedOrFailed?.Invoke(); return; }

            // NOTE FOR STORE LAUNCH:
            // Replace StartCoroutine(SimulateRewardedAdRoutine(...)) with AdMob / AppLovin MAX SDK call here.
            StartCoroutine(SimulateRewardedAdRoutine(placementId, onRewardEarned));
        }

        private IEnumerator SimulateRewardedAdRoutine(string placementId, Action onRewardEarned)
        {
            isShowingAd = true;
            EnsureSimulatedOverlayUI();

            if (simulatedAdOverlay != null)
            {
                simulatedAdOverlay.transform.SetAsLastSibling();
                simulatedAdOverlay.SetActive(true);
                if (statusLabel != null)
                {
                    statusLabel.text = $"DEMO REWARD ({placementId})\nGRANTING IN 1s...";
                }
            }

            float duration = 1.1f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += UnityEngine.Time.unscaledDeltaTime;
                if (progressBarFill != null)
                {
                    progressBarFill.fillAmount = Mathf.Clamp01(elapsed / duration);
                }
                yield return null;
            }

            if (simulatedAdOverlay != null)
            {
                simulatedAdOverlay.SetActive(false);
            }

            isShowingAd = false;
            onRewardEarned?.Invoke();
        }

        private void EnsureSimulatedOverlayUI()
        {
            if (simulatedAdOverlay != null) return;

            Canvas rootCanvas = FindFirstObjectByType<Canvas>();
            if (rootCanvas == null) return;

            simulatedAdOverlay = new GameObject("RewardedAdPreviewOverlay");
            simulatedAdOverlay.transform.SetParent(rootCanvas.transform, false);
            simulatedAdOverlay.transform.SetAsLastSibling();

            var rect = simulatedAdOverlay.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var bg = simulatedAdOverlay.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.1f, 0.94f);

            GameObject labelObj = new GameObject("AdStatusLabel");
            labelObj.transform.SetParent(simulatedAdOverlay.transform, false);
            var labelRect = labelObj.AddComponent<RectTransform>();
            labelRect.sizeDelta = new Vector2(850f, 220f);
            statusLabel = labelObj.AddComponent<TextMeshProUGUI>();
            statusLabel.alignment = TextAlignmentOptions.Center;
            statusLabel.fontSize = 42f;
            statusLabel.fontStyle = FontStyles.Bold;
            statusLabel.color = Color.white;

            GameObject barBgObj = new GameObject("ProgressTrack");
            barBgObj.transform.SetParent(simulatedAdOverlay.transform, false);
            var barBgRect = barBgObj.AddComponent<RectTransform>();
            barBgRect.anchoredPosition = new Vector2(0f, -130f);
            barBgRect.sizeDelta = new Vector2(620f, 28f);
            var barBgImg = barBgObj.AddComponent<Image>();
            barBgImg.color = new Color(1f, 1f, 1f, 0.2f);

            GameObject fillObj = new GameObject("ProgressFill");
            fillObj.transform.SetParent(barBgObj.transform, false);
            var fillRect = fillObj.AddComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            progressBarFill = fillObj.AddComponent<Image>();
            progressBarFill.color = new Color(0.2f, 0.95f, 0.45f, 1f);
            progressBarFill.type = Image.Type.Filled;
            progressBarFill.fillMethod = Image.FillMethod.Horizontal;

            simulatedAdOverlay.SetActive(false);
        }
    }
}
