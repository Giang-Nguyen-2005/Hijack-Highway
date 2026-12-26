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
    /// Marks the wanted car of a map. Landing on it counts one towards owning it, see CarHunt.
    /// The sticker over its roof is drawn by CaptureBadge.
    /// </summary>
    [RequireComponent(typeof(BaseVehicle))]
    public class RodeoCaptureTag : MonoBehaviour, IPoolable
    {
        public static event Action<string> OnVehicleCaptured
        {
            add => JsonSaveService.CaptureSaved += value;
            remove => JsonSaveService.CaptureSaved -= value;
        }

        private BaseVehicle vehicle;
        private HijackHighway.UI.CaptureBadge badge;

        private int car = -1;
        private bool isActiveCaptureTarget;
        private bool isCaptured;

        public bool IsActiveCaptureTarget => isActiveCaptureTarget && !isCaptured;
        internal bool IsCaptured => isCaptured;

        private void Awake()
        {
            vehicle = GetComponent<BaseVehicle>();
        }

        internal void Activate(int wanted)
        {
            car = wanted;
            isCaptured = false;
            isActiveCaptureTarget = true;

            badge ??= HijackHighway.UI.CaptureBadge.For(vehicle);
            badge?.Show();
        }

        public void ClearTag()
        {
            isActiveCaptureTarget = false;
            isCaptured = false;
            badge?.Hide();
        }

        // After the car has moved and the camera has followed it, so the marks never trail behind.
        private void LateUpdate()
        {
            if (vehicle == null || (!isActiveCaptureTarget && !isCaptured)) return;
            bool ridden = vehicle.IsPlayerHijacked && vehicle.IsOperational;
            if (ridden && !isCaptured) CompleteCapture();
            badge?.Tick();
        }

        private void CompleteCapture()
        {
            isCaptured = true;
            isActiveCaptureTarget = false;

            badge?.Stamp();
            HijackHighway.Gameplay.Managers.CarHunt.Count(car);

            if (ServiceLocator.TryGet<IAudioService>(out var audio))
            {
                audio.PlayUIClick();
            }

            if (ServiceLocator.TryGet<EffectManager>(out var fx))
            {
                fx.PlayHijackEffect(transform.position + Vector3.up * 1.5f);
            }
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
