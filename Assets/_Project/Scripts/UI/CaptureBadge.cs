using HijackHighway.Gameplay.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// The STEAL ME sticker over the roof of the car to hunt in this map. It bursts when the player lands on the car.
    internal sealed class CaptureBadge
    {
        private const float Metre = .01f;               // one canvas unit
        private const float BurstTime = .34f;
        private static UIManager ui;
        private static Camera view;

        private readonly BaseVehicle car;
        private readonly GameObject root;
        private readonly CanvasGroup group;
        private float burst = -1f;

        private CaptureBadge(BaseVehicle vehicle)
        {
            car = vehicle;
            root = new GameObject("Steal me", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup)) { layer = 5 };
            root.transform.SetParent(car.transform, false);
            root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)root.transform).sizeDelta = new Vector2(400, 160);
            group = root.GetComponent<CanvasGroup>();
            var sticker = new GameObject("Sticker", typeof(RectTransform)).GetComponent<RectTransform>();
            sticker.SetParent(root.transform, false);
            sticker.localRotation = Quaternion.Euler(0f, 0f, 3f);
            ComicButton.Build(sticker, ComicKind.Primary, 330, 126);
            ui.Copy(sticker, "STEAL ME", 0, 2, 290, 104, 88, UIManager.Ink, true);
            foreach (var part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 5;
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        /// Null when the interface is not there (tests, editor previews). The car works without its mark.
        internal static CaptureBadge For(BaseVehicle car)
        {
            if (!ui) ui = Object.FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
            if (!ui || !car) return null;
            ui.InitFront();
            return new CaptureBadge(car);
        }

        internal void Show()
        {
            burst = -1f;
            group.alpha = 1f;
            root.SetActive(true);
        }

        internal void Hide() { if (root) root.SetActive(false); }

        internal void Stamp() => burst = 0f;

        internal void Tick()
        {
            if (!root || !root.activeSelf) return;
            if (!view) view = Camera.main;
            if (!view) return;
            if (burst < 0f && !car.CanBeHijacked) { Hide(); return; }      // wrecked before anyone rode it
            Vector3 at = car.RoofPivot.position + Vector3.up * (1.35f + .1f * Mathf.Sin(Time.time * 4.2f));
            // Readable far up the road, never larger than the car once it is close.
            float size = Mathf.Clamp(Vector3.Distance(at, view.transform.position) / 24f, .9f, 1.7f);
            if (burst >= 0f)
            {
                burst += Time.unscaledDeltaTime;
                float t = burst / BurstTime;
                if (t >= 1f) { Hide(); return; }
                at += Vector3.up * (2.2f * t);
                size *= 1f + .5f * t;
                group.alpha = 1f - t * t;
            }
            root.transform.SetPositionAndRotation(at, view.transform.rotation);
            root.transform.localScale = Vector3.one * (size * Metre / Mathf.Max(.01f, car.transform.lossyScale.x));
        }
    }
}
