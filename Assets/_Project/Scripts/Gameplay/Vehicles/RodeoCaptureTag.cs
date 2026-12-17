using System;
using HijackHighway.Core;
using HijackHighway.Systems.Audio;
using HijackHighway.Systems.Pool;
using HijackHighway.Systems.Save;
using HijackHighway.Systems.Effects;
using UnityEngine;

namespace HijackHighway.Gameplay.Vehicles
{
    /// <summary>
    /// Rodeo-Stampede style capture tag for mid-tier rare vehicles ("NEW!").
    /// Player hijacks the vehicle and rides it for captureDuration seconds (default 4.5s)
    /// to permanently unlock it in the Garage for free!
    /// </summary>
    [RequireComponent(typeof(BaseVehicle))]
    public class RodeoCaptureTag : MonoBehaviour, IPoolable
    {
        public static event Action<string> OnVehicleCaptured;

        private BaseVehicle vehicle;
        private TextMesh badgeText;
        private Transform badgeTransform;

        private string targetVehicleName;
        private float captureDuration = 4.5f;
        private float holdTimer;
        private bool isActiveCaptureTarget;
        private bool isCaptured;

        public bool IsActiveCaptureTarget => isActiveCaptureTarget && !isCaptured;

        private void Awake()
        {
            vehicle = GetComponent<BaseVehicle>();
        }

        public void Activate(string vehicleName, float holdSeconds)
        {
            targetVehicleName = vehicleName;
            captureDuration = Mathf.Max(2.0f, holdSeconds);
            holdTimer = 0.0f;
            isCaptured = false;
            isActiveCaptureTarget = true;

            EnsureBadge();
            if (badgeText != null)
            {
                badgeText.gameObject.SetActive(true);
                badgeText.text = "NEW!";
                badgeText.color = new Color(1f, 0.88f, 0.15f, 1f);
            }
        }

        public void ClearTag()
        {
            isActiveCaptureTarget = false;
            isCaptured = false;
            holdTimer = 0.0f;
            if (badgeText != null)
            {
                badgeText.gameObject.SetActive(false);
            }
        }

        private void EnsureBadge()
        {
            if (badgeText != null) return;

            GameObject go = new GameObject("RodeoNewBadge");
            go.layer = 5;
            go.transform.SetParent(transform, false);
            float roofY = vehicle != null && vehicle.RoofPivot != null
                ? vehicle.RoofPivot.localPosition.y + 1.15f
                : 2.8f;
            go.transform.localPosition = new Vector3(0f, roofY, 0f);
            badgeTransform = go.transform;

            badgeText = go.AddComponent<TextMesh>();
            badgeText.fontSize = 64;
            badgeText.characterSize = 0.14f;
            badgeText.anchor = TextAnchor.MiddleCenter;
            badgeText.alignment = TextAlignment.Center;
            badgeText.fontStyle = FontStyle.Bold;
            badgeText.text = "NEW!";
            badgeText.color = new Color(1f, 0.88f, 0.15f, 1f);
        }

        private void Update()
        {
            if (!isActiveCaptureTarget || isCaptured || vehicle == null) return;

            // Gentle hover + face camera
            if (badgeTransform != null)
            {
                float roofY = vehicle.RoofPivot != null ? vehicle.RoofPivot.localPosition.y + 1.15f : 2.8f;
                float bob = Mathf.Sin(Time.time * 5.5f) * 0.14f;
                badgeTransform.localPosition = new Vector3(0f, roofY + bob, 0f);

                Camera cam = Camera.main;
                if (cam != null)
                {
                    badgeTransform.rotation = Quaternion.LookRotation(badgeTransform.position - cam.transform.position);
                }
            }

            if (!vehicle.IsPlayerHijacked || !vehicle.IsOperational)
            {
                if (badgeText != null)
                {
                    badgeText.text = "NEW!";
                    badgeText.color = new Color(1f, 0.88f, 0.15f, 1f);
                }
                return;
            }

            holdTimer += Time.deltaTime;
            float progress = Mathf.Clamp01(holdTimer / captureDuration);
            int pct = Mathf.RoundToInt(progress * 100f);

            if (badgeText != null)
            {
                badgeText.text = $"CATCH {pct}%";
                badgeText.color = Color.Lerp(new Color(1f, 0.88f, 0.15f), new Color(0.25f, 1f, 0.45f), progress);
            }

            if (holdTimer >= captureDuration)
            {
                CompleteCapture();
            }
        }

        private void CompleteCapture()
        {
            isCaptured = true;
            isActiveCaptureTarget = false;

            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                if (!string.IsNullOrEmpty(targetVehicleName) && !jsonSave.Data.unlockedVehicleIds.Contains(targetVehicleName))
                {
                    jsonSave.Data.unlockedVehicleIds.Add(targetVehicleName);
                    jsonSave.SaveAll();
                }
            }

            if (badgeText != null)
            {
                badgeText.text = $"UNLOCKED!\n{targetVehicleName.ToUpperInvariant()}";
                badgeText.color = new Color(0.25f, 1f, 0.45f, 1f);
            }

            if (ServiceLocator.TryGet<IAudioService>(out var audio))
            {
                audio.PlayUIClick();
            }

            if (ServiceLocator.TryGet<EffectManager>(out var fx))
            {
                fx.PlayHijackEffect(transform.position + Vector3.up * 1.5f);
            }

            OnVehicleCaptured?.Invoke(targetVehicleName);
            Debug.Log($"[RodeoCapture] Player captured & unlocked '{targetVehicleName}' on the highway!");
        }

        public void OnSpawn()
        {
            ClearTag();
        }

        public void OnDespawn()
        {
            ClearTag();
        }
    }
}
