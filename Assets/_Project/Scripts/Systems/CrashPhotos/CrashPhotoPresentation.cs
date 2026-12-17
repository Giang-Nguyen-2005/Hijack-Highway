using System;
using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Systems.Audio;
using HijackHighway.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HijackHighway.Systems.CrashPhotos
{
    [Serializable]
    public struct CrashPresentationTimings
    {
        public float shutter1Time;
        public float photo1SlideTime;
        public float photo2Time;
        public float photo3Time;
        public float stampTime;
        public float settleStartTime;
        public float finishTime;

        public static CrashPresentationTimings Default => new CrashPresentationTimings
        {
            shutter1Time = 0.15f,
            photo1SlideTime = 0.25f,
            photo2Time = 0.65f,
            photo3Time = 1.05f,
            stampTime = 1.45f,
            settleStartTime = 1.80f,
            finishTime = 2.02f
        };
    }

    /// <summary>
    /// Unscaled-time cinematic Polaroid crash photography sequence (~2.0s total).
    /// - Never modifies Time.timeScale.
    /// - Slides 3 rotated physical Polaroid prints onto screen (-7 deg, +6 deg, -3 deg).
    /// - Slams distressed BUSTED stamp with scale overshoot and ink-dust flipbook.
    /// - Supports immediate tap-anywhere skip without blocking quick retries.
    /// </summary>
    public sealed class CrashPhotoPresentation : IDisposable
    {
        private sealed class PolaroidCard
        {
            public RectTransform Root;
            public RectTransform ShadowRect;
            public RawImage Photo;
            public Image Frame;
            public Image TapeA;
            public Image TapeB;
            public TextMeshProUGUI BadgeText;
            public TextMeshProUGUI CaptionText;
            public CanvasGroup Group;
            public Vector2 StartPos;
            public Vector2 RestPos;
            public float StartRot;
            public float RestRot;
            public bool Triggered;
            public float StartedAt;
        }

        private sealed class FlipbookPlayer
        {
            public RawImage Image;
            public RectTransform Rect;
            public float Fps;
            public float Age;
            public bool Playing;
            private const int Cols = 4;
            private const int Rows = 4;
            private const int FrameCount = 16;

            public void Play(Vector2 anchoredPos, Vector2 size, float rotationDeg)
            {
                if (Image == null || Image.texture == null) return;
                Rect.anchoredPosition = anchoredPos;
                Rect.sizeDelta = size;
                Rect.localRotation = Quaternion.Euler(0f, 0f, rotationDeg);
                Age = 0f;
                Playing = true;
                Image.gameObject.SetActive(true);
                ApplyFrame(0);
            }

            public void Stop()
            {
                Playing = false;
                if (Image != null) Image.gameObject.SetActive(false);
            }

            public void Tick(float dt)
            {
                if (!Playing || Image == null) return;
                Age += dt;
                int frame = Mathf.FloorToInt(Age * Fps);
                if (frame >= FrameCount)
                {
                    Stop();
                    return;
                }
                ApplyFrame(frame);
            }

            private void ApplyFrame(int frame)
            {
                int col = frame % Cols;
                int row = frame / Cols;
                float cellW = 1f / Cols;
                float cellH = 1f / Rows;
                float u = col * cellW;
                float v = 1f - (row + 1) * cellH;
                Image.uvRect = new Rect(u, v, cellW, cellH);
            }
        }

        private readonly CrashPhotoAssets assets;
        private readonly TMP_FontAsset sharedFont;
        private readonly PolaroidCard[] cards = new PolaroidCard[CrashPhotoCapture.MaxPhotos];

        private GameObject rootObj;
        private RectTransform safeAreaRect;
        private RectTransform stageRect;
        private CanvasGroup rootGroup;
        private Image backdropImage;
        private Image whiteFlashImage;
        private RectTransform stampRect;
        private Image stampImage;
        private RectTransform recordBadgeRect;
        private Image recordBadgeImage;
        private TextMeshProUGUI skipHintText;

        private FlipbookPlayer flashFx;
        private FlipbookPlayer stampFx;

        private bool isRunning;
        private bool shutter1Played;
        private bool stampPlayed;
        private bool recordBadgePlayed;
        private bool canSkipNow;
        private float elapsedUnscaled;
        private float flashTimer;
        private float flashDuration;
        private float stampStartAt;
        private CrashPresentationTimings timings;
        private IReadOnlyList<CrashPhotoShot> activeShots;
        private bool isNewRecord;
        private Action onCompleted;
        private Action onSkipRequested;

        public bool IsPlaying => isRunning;

        internal CrashPhotoPresentation(Transform canvasRoot, TMP_FontAsset font, CrashPhotoAssets sharedAssets)
        {
            assets = sharedAssets;
            sharedFont = font;
            assets.EnsureLoaded();
            BuildUI(canvasRoot);
        }

        public void Begin(
            IReadOnlyList<CrashPhotoShot> shots,
            CrashPresentationTimings sequenceTimings,
            bool newRecord,
            Action skipCallback,
            Action completedCallback)
        {
            if (rootObj == null)
            {
                completedCallback?.Invoke();
                return;
            }

            activeShots = shots;
            timings = sequenceTimings;
            isNewRecord = newRecord;
            onSkipRequested = skipCallback;
            onCompleted = completedCallback;

            elapsedUnscaled = 0f;
            shutter1Played = false;
            stampPlayed = false;
            recordBadgePlayed = false;
            canSkipNow = false;
            flashTimer = 0f;
            flashDuration = 0.11f;
            stampStartAt = -1f;
            isRunning = true;

            rootObj.transform.SetAsLastSibling();
            rootObj.SetActive(true);
            rootGroup.alpha = 1f;
            backdropImage.color = new Color(CrashPhotoAssets.DeepNavy.r, CrashPhotoAssets.DeepNavy.g, CrashPhotoAssets.DeepNavy.b, 0f);
            whiteFlashImage.color = new Color(1f, 1f, 1f, 0f);

            for (int i = 0; i < cards.Length; i++)
            {
                PolaroidCard c = cards[i];
                c.Triggered = false;
                c.StartedAt = -1f;
                c.Root.gameObject.SetActive(false);
                c.Photo.texture = null;
                c.Group.alpha = 0f;
            }

            stampRect.gameObject.SetActive(false);
            recordBadgeRect.gameObject.SetActive(false);
            skipHintText.gameObject.SetActive(false);
            flashFx.Stop();
            stampFx.Stop();

            UpdateResponsiveScale();
        }

        public void UpdateNewRecordFlag(bool newRecord)
        {
            isNewRecord = newRecord;
        }

        public void BindCapturedTexture(int slotIndex, CrashPhotoShot shot)
        {
            if (slotIndex < 0 || slotIndex >= cards.Length || shot == null) return;
            PolaroidCard card = cards[slotIndex];
            if (card != null && card.Photo != null && shot.IsValid && shot.Texture != null && shot.Texture.IsCreated())
            {
                card.Photo.texture = shot.Texture;
            }
        }

        public void Tick(float unscaledDt)
        {
            if (!isRunning || rootObj == null) return;

            UpdateResponsiveScale();

            float dt = Mathf.Min(unscaledDt, 0.06f);
            elapsedUnscaled += dt;

            // Allow instant skip after brief 0.12s guard against accidental carry-over touch from steering/jump
            if (!canSkipNow && elapsedUnscaled >= 0.12f)
            {
                canSkipNow = true;
                skipHintText.gameObject.SetActive(true);
            }

            // Smooth backdrop darkening as photos accumulate
            float bgT = Mathf.Clamp01((elapsedUnscaled - timings.shutter1Time) / 0.55f);
            float bgAlpha = Mathf.Lerp(0f, 0.72f, bgT);
            backdropImage.color = new Color(CrashPhotoAssets.DeepNavy.r, CrashPhotoAssets.DeepNavy.g, CrashPhotoAssets.DeepNavy.b, bgAlpha);

            // 0.15s — First shutter sound & brief stylized white flash
            if (!shutter1Played && elapsedUnscaled >= timings.shutter1Time)
            {
                shutter1Played = true;
                TriggerShutterBeat(new Vector2(-110f, 180f), 320f, 8f);
            }

            // 0.25s — Photo 01 slides in with -7 degree rotation
            if (!cards[0].Triggered && elapsedUnscaled >= timings.photo1SlideTime)
            {
                LaunchCard(0);
            }

            // 0.65s — Second shutter & Photo 02 overlaps at +6 degrees
            if (!cards[1].Triggered && elapsedUnscaled >= timings.photo2Time)
            {
                TriggerShutterBeat(new Vector2(120f, 95f), 310f, -12f);
                LaunchCard(1);
            }

            // 1.05s — Third shutter & Photo 03 lands at -3 degrees
            if (!cards[2].Triggered && elapsedUnscaled >= timings.photo3Time)
            {
                TriggerShutterBeat(new Vector2(0f, 45f), 340f, 5f);
                LaunchCard(2);
            }

            // 1.45s — BUSTED stamp slams down with overshoot + ink dust flipbook
            if (!stampPlayed && elapsedUnscaled >= timings.stampTime)
            {
                stampPlayed = true;
                stampStartAt = elapsedUnscaled;
                stampRect.gameObject.SetActive(true);
                stampRect.SetAsLastSibling();
                stampFx.Play(stampRect.anchoredPosition, new Vector2(680f, 470f), -8.5f);
                stampRect.SetAsLastSibling(); // Keep crisp stamp on top of ink puffs
                PlayStampAudioAndHaptic();
            }

            if (stampPlayed && isNewRecord && !recordBadgePlayed && elapsedUnscaled >= timings.stampTime + 0.14f)
            {
                recordBadgePlayed = true;
                recordBadgeRect.gameObject.SetActive(true);
                recordBadgeRect.SetAsLastSibling();
            }

            // Update flash decay (short, crisp, zero strobing)
            if (flashTimer > 0f)
            {
                flashTimer = Mathf.Max(0f, flashTimer - dt);
                float a = Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashDuration));
                whiteFlashImage.color = new Color(1f, 0.99f, 0.95f, a * a * 0.34f);
            }

            flashFx.Tick(dt);
            stampFx.Tick(dt);

            // Animate physical paper slide-in + momentum bounce for all 3 cards
            for (int i = 0; i < cards.Length; i++)
            {
                UpdateCardAnimation(cards[i]);
            }

            // Animate BUSTED stamp impact overshoot
            if (stampPlayed)
            {
                float age = Mathf.Max(0f, elapsedUnscaled - stampStartAt);
                float t = Mathf.Clamp01(age / 0.24f);
                float scale;
                if (t < 0.45f)
                {
                    float u = t / 0.45f;
                    scale = Mathf.Lerp(1.85f, 0.92f, u * u);
                }
                else
                {
                    float u = (t - 0.45f) / 0.55f;
                    scale = Mathf.Lerp(0.92f, 1.0f, EaseOutBack(u));
                }
                stampRect.localScale = Vector3.one * scale;
                float alpha = Mathf.Clamp01(age / 0.06f);
                stampImage.color = new Color(1f, 1f, 1f, alpha);
            }

            if (recordBadgePlayed)
            {
                float age = Mathf.Max(0f, elapsedUnscaled - (timings.stampTime + 0.14f));
                float t = Mathf.Clamp01(age / 0.20f);
                recordBadgeRect.localScale = Vector3.one * Mathf.Lerp(1.45f, 1.0f, EaseOutBack(t));
            }

            // 1.80s - 2.02s: Photos settle and fade seamlessly into GameOverView
            if (elapsedUnscaled >= timings.settleStartTime)
            {
                float fadeSpan = Mathf.Max(0.12f, timings.finishTime - timings.settleStartTime);
                float fadeT = Mathf.Clamp01((elapsedUnscaled - timings.settleStartTime) / fadeSpan);
                rootGroup.alpha = 1f - fadeT * fadeT;
                stageRect.localScale *= Mathf.Lerp(1f, 0.96f, fadeT);
            }

            if (elapsedUnscaled >= timings.finishTime)
            {
                CompleteSequence();
            }
        }

        public void SkipImmediately()
        {
            if (!isRunning) return;
            Action skipCb = onSkipRequested;
            Action doneCb = onCompleted;
            StopAndHide();
            skipCb?.Invoke();
            doneCb?.Invoke();
        }

        public void StopAndHide()
        {
            isRunning = false;
            onSkipRequested = null;
            onCompleted = null;
            flashFx?.Stop();
            stampFx?.Stop();
            ClearTextures();
            if (rootObj != null) rootObj.SetActive(false);
        }

        public void ClearTextures()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] != null && cards[i].Photo != null)
                {
                    cards[i].Photo.texture = null;
                }
            }
        }

        private void CompleteSequence()
        {
            Action doneCb = onCompleted;
            StopAndHide();
            doneCb?.Invoke();
        }

        private void LaunchCard(int index)
        {
            PolaroidCard card = cards[index];
            card.Triggered = true;
            card.StartedAt = elapsedUnscaled;

            CrashPhotoShot shot = activeShots != null && index < activeShots.Count ? activeShots[index] : null;
            if (shot != null && shot.IsValid && shot.Texture != null && shot.Texture.IsCreated())
            {
                card.Photo.texture = shot.Texture;
                card.Photo.color = Color.white;
            }
            else
            {
                card.Photo.texture = null;
                card.Photo.color = CrashPhotoAssets.Charcoal;
            }

            card.Root.gameObject.SetActive(true);
            card.Root.SetAsLastSibling();
            if (flashFx.Playing) flashFx.Rect.SetAsLastSibling();
            card.Root.anchoredPosition = card.StartPos;
            card.Root.localRotation = Quaternion.Euler(0f, 0f, card.StartRot);
            card.Root.localScale = Vector3.one * 1.16f;
            card.Group.alpha = 0f;

            if (ServiceLocator.TryGet<IAudioService>(out var audio))
            {
                audio.PlayPaperSlide();
            }
        }

        private void UpdateCardAnimation(PolaroidCard card)
        {
            if (!card.Triggered) return;

            float age = Mathf.Max(0f, elapsedUnscaled - card.StartedAt);
            const float slideDur = 0.30f;
            float t = Mathf.Clamp01(age / slideDur);
            float easePos = EaseOutBack(t);
            float easeRot = 1f - Mathf.Pow(1f - t, 3f);

            card.Root.anchoredPosition = Vector2.LerpUnclamped(card.StartPos, card.RestPos, easePos);
            card.Root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(card.StartRot, card.RestRot, easeRot));

            // Paper drops slightly onto table with small tactile bounce
            float scale = Mathf.LerpUnclamped(1.16f, 1.0f, easePos);
            card.Root.localScale = Vector3.one * scale;
            card.Group.alpha = Mathf.Clamp01(age / 0.08f);

            // Physical shadow tightens as paper lands
            float lift = 1f - Mathf.Clamp01(t);
            card.ShadowRect.anchoredPosition = new Vector2(10f + 16f * lift, -14f - 20f * lift);
        }

        private void TriggerShutterBeat(Vector2 flarePos, float flareSize, float flareRot)
        {
            flashTimer = flashDuration;
            whiteFlashImage.color = new Color(1f, 0.99f, 0.95f, 0.34f);
            flashFx.Play(flarePos, new Vector2(flareSize, flareSize), flareRot);
            flashFx.Rect.SetAsLastSibling();

            if (ServiceLocator.TryGet<IAudioService>(out var audio))
            {
                audio.PlayCameraShutter();
            }
            if (ServiceLocator.TryGet<HapticService>(out var haptics))
            {
                haptics.TriggerPresentationHaptic(false);
            }
        }

        private static void PlayStampAudioAndHaptic()
        {
            if (ServiceLocator.TryGet<IAudioService>(out var audio))
            {
                audio.PlayStampImpact();
            }
            if (ServiceLocator.TryGet<HapticService>(out var haptics))
            {
                haptics.TriggerPresentationHaptic(true);
            }
        }

        private void UpdateResponsiveScale()
        {
            if (safeAreaRect == null || stageRect == null) return;
            Rect r = safeAreaRect.rect;
            if (r.width <= 1f || r.height <= 1f) return;
            float s = Mathf.Min(r.width / 990f, r.height / 1600f);
            stageRect.localScale = Vector3.one * Mathf.Clamp(s, 0.35f, 1.35f);
        }

        private void BuildUI(Transform canvasRoot)
        {
            rootObj = new GameObject("CrashPhotoPresentation", typeof(RectTransform), typeof(CanvasGroup));
            rootObj.transform.SetParent(canvasRoot, false);
            var rootRect = rootObj.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootGroup = rootObj.GetComponent<CanvasGroup>();

            // Full-screen dim backdrop + tap-anywhere skip button
            backdropImage = rootObj.AddComponent<Image>();
            backdropImage.color = new Color(CrashPhotoAssets.DeepNavy.r, CrashPhotoAssets.DeepNavy.g, CrashPhotoAssets.DeepNavy.b, 0f);
            var skipBtn = rootObj.AddComponent<Button>();
            skipBtn.transition = Selectable.Transition.None;
            skipBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            skipBtn.onClick.AddListener(() =>
            {
                if (canSkipNow) SkipImmediately();
            });

            // Safe area container for 9:16..9:21 & tablets
            var safeObj = new GameObject("SafePresentation", typeof(RectTransform));
            safeObj.transform.SetParent(rootRect, false);
            safeAreaRect = safeObj.GetComponent<RectTransform>();
            safeObj.AddComponent<SafeAreaFitter>();

            // Virtual 990x1600 stage scaled cleanly to safe area
            var stageObj = new GameObject("Stage", typeof(RectTransform));
            stageObj.transform.SetParent(safeAreaRect, false);
            stageRect = stageObj.GetComponent<RectTransform>();
            stageRect.sizeDelta = new Vector2(990f, 1600f);

            // Build 3 Polaroid cards matching exact spec rotations (-7, +6, -3)
            Vector2[] startPositions =
            {
                new Vector2(-720f, 440f),
                new Vector2(740f, 260f),
                new Vector2(-40f, -860f)
            };
            Vector2[] restPositions =
            {
                new Vector2(-115f, 140f),
                new Vector2(105f, 55f),
                new Vector2(-8f, -15f)
            };
            float[] startRots = { -20f, 19f, -12f };
            float[] restRots = { -7f, 6f, -3f };
            string[] labels = { "01  IMPACT", "02  CHAOS", "03  AFTERMATH" };
            string[] indices = { "01", "02", "03" };

            for (int i = 0; i < CrashPhotoCapture.MaxPhotos; i++)
            {
                cards[i] = BuildPolaroidCard(
                    stageRect,
                    i,
                    indices[i],
                    labels[i],
                    startPositions[i],
                    restPositions[i],
                    startRots[i],
                    restRots[i]);
            }

            // StampImpact_Cast flipbook (24 FPS) behind BUSTED stamp
            var stampFxObj = new GameObject("StampImpactFX", typeof(RectTransform), typeof(RawImage));
            stampFxObj.transform.SetParent(stageRect, false);
            var stampFxRaw = stampFxObj.GetComponent<RawImage>();
            stampFxRaw.texture = assets.StampImpactSheet;
            stampFxRaw.raycastTarget = false;
            stampFx = new FlipbookPlayer
            {
                Image = stampFxRaw,
                Rect = stampFxObj.GetComponent<RectTransform>(),
                Fps = 24f
            };
            stampFx.Stop();

            // Distressed red BUSTED stamp
            var stampObj = new GameObject("StampBusted", typeof(RectTransform), typeof(Image));
            stampObj.transform.SetParent(stageRect, false);
            stampRect = stampObj.GetComponent<RectTransform>();
            stampRect.anchoredPosition = new Vector2(10f, -135f);
            stampRect.sizeDelta = new Vector2(560f, 245f);
            stampRect.localRotation = Quaternion.Euler(0f, 0f, -8.5f);
            stampImage = stampObj.GetComponent<Image>();
            stampImage.sprite = assets.StampBusted;
            stampImage.preserveAspect = true;
            stampImage.raycastTarget = false;
            stampObj.SetActive(false);

            // Optional golden NEW RECORD stamp peeking cleanly at upper-right
            var recObj = new GameObject("StampNewRecord", typeof(RectTransform), typeof(Image));
            recObj.transform.SetParent(stageRect, false);
            recordBadgeRect = recObj.GetComponent<RectTransform>();
            recordBadgeRect.anchoredPosition = new Vector2(215f, 430f);
            recordBadgeRect.sizeDelta = new Vector2(400f, 156f);
            recordBadgeRect.localRotation = Quaternion.Euler(0f, 0f, 8f);
            recordBadgeImage = recObj.GetComponent<Image>();
            recordBadgeImage.sprite = assets.StampNewRecord;
            recordBadgeImage.preserveAspect = true;
            recordBadgeImage.raycastTarget = false;
            recObj.SetActive(false);

            // CameraFlash_Cast flipbook (30 FPS)
            var flashFxObj = new GameObject("CameraFlashFX", typeof(RectTransform), typeof(RawImage));
            flashFxObj.transform.SetParent(stageRect, false);
            var flashFxRaw = flashFxObj.GetComponent<RawImage>();
            flashFxRaw.texture = assets.CameraFlashSheet;
            flashFxRaw.raycastTarget = false;
            flashFx = new FlipbookPlayer
            {
                Image = flashFxRaw,
                Rect = flashFxObj.GetComponent<RectTransform>(),
                Fps = 30f
            };
            flashFx.Stop();

            // Subtle white screen flash layer (non-raycasting, short decay)
            var whiteFlashObj = new GameObject("ShutterFlash", typeof(RectTransform), typeof(Image));
            whiteFlashObj.transform.SetParent(rootRect, false);
            var wfRect = whiteFlashObj.GetComponent<RectTransform>();
            wfRect.anchorMin = Vector2.zero;
            wfRect.anchorMax = Vector2.one;
            wfRect.offsetMin = Vector2.zero;
            wfRect.offsetMax = Vector2.zero;
            whiteFlashImage = whiteFlashObj.GetComponent<Image>();
            whiteFlashImage.color = new Color(1f, 1f, 1f, 0f);
            whiteFlashImage.raycastTarget = false;

            // Unobtrusive bottom skip hint (white with black outline)
            skipHintText = UIStyleHelper.CreateArcadeLabel(
                stageRect,
                "SkipHint",
                "TAP ANYWHERE TO SKIP",
                26f,
                Color.white,
                new Vector2(0f, -665f),
                new Vector2(680f, 54f),
                sharedFont);
            skipHintText.gameObject.SetActive(false);

            rootObj.SetActive(false);
        }

        private PolaroidCard BuildPolaroidCard(
            Transform parent,
            int index,
            string badgeNum,
            string caption,
            Vector2 startPos,
            Vector2 restPos,
            float startRot,
            float restRot)
        {
            const float cardW = 528f;
            const float cardH = 726f;

            var cardObj = new GameObject($"Polaroid_{index + 1:00}", typeof(RectTransform), typeof(CanvasGroup));
            cardObj.transform.SetParent(parent, false);
            var rect = cardObj.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(cardW, cardH);

            // Physical paper shadow behind frame
            var shadowObj = new GameObject("Shadow", typeof(RectTransform), typeof(Image));
            shadowObj.transform.SetParent(rect, false);
            var shadowRect = shadowObj.GetComponent<RectTransform>();
            shadowRect.anchorMin = Vector2.zero;
            shadowRect.anchorMax = Vector2.one;
            shadowRect.offsetMin = Vector2.zero;
            shadowRect.offsetMax = Vector2.zero;
            shadowRect.anchoredPosition = new Vector2(10f, -14f);
            var shadowImg = shadowObj.GetComponent<Image>();
            shadowImg.sprite = assets.PhotoFrameShadow;
            shadowImg.color = new Color(1f, 1f, 1f, 0.92f);
            shadowImg.raycastTarget = false;

            // Real 3D screenshot RawImage seated cleanly inside exact 4:5 Polaroid cutout
            var photoObj = new GameObject("Photo", typeof(RectTransform), typeof(RawImage));
            photoObj.transform.SetParent(rect, false);
            var photoRect = photoObj.GetComponent<RectTransform>();
            photoRect.anchorMin = CrashPhotoAssets.FramePhotoAnchorMin;
            photoRect.anchorMax = CrashPhotoAssets.FramePhotoAnchorMax;
            photoRect.offsetMin = Vector2.zero;
            photoRect.offsetMax = Vector2.zero;
            var photoRaw = photoObj.GetComponent<RawImage>();
            photoRaw.color = Color.white;
            photoRaw.raycastTarget = false;

            // Ivory Polaroid frame overlaid cleanly around photo cutout
            var frameObj = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            frameObj.transform.SetParent(rect, false);
            var frameRect = frameObj.GetComponent<RectTransform>();
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;
            var frameImg = frameObj.GetComponent<Image>();
            frameImg.sprite = assets.PhotoFrameIvory;
            frameImg.color = Color.white;
            frameImg.raycastTarget = false;

            // Torn masking tape accents on top corners
            Image tapeA = null;
            Image tapeB = null;
            if (index == 0 || index == 2)
            {
                tapeA = CreateTapeImage(rect, "TapeLeft", assets.TapeLeft, new Vector2(-180f, 342f));
            }
            if (index == 1 || index == 2)
            {
                tapeB = CreateTapeImage(rect, "TapeRight", assets.TapeRight, new Vector2(180f, 342f));
            }

            // Evidence Number Badge on bottom-left of Polaroid chin
            var badgeObj = new GameObject("EvidenceBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(rect, false);
            var badgeRect = badgeObj.GetComponent<RectTransform>();
            badgeRect.anchoredPosition = new Vector2(-176f, -308f);
            badgeRect.sizeDelta = new Vector2(118f, 59f);
            var badgeImg = badgeObj.GetComponent<Image>();
            badgeImg.sprite = assets.EvidenceNumberBadge;
            badgeImg.preserveAspect = true;
            badgeImg.raycastTarget = false;

            var badgeLabel = UIStyleHelper.CreateArcadeLabel(
                badgeRect,
                "BadgeNum",
                badgeNum,
                25f,
                Color.white,
                new Vector2(0f, -6f),
                new Vector2(106f, 40f),
                sharedFont);

            // Shot title label on Polaroid chin (white with crisp black outline)
            var capLabel = UIStyleHelper.CreateArcadeLabel(
                rect,
                "Caption",
                caption,
                28f,
                Color.white,
                new Vector2(56f, -308f),
                new Vector2(320f, 52f),
                sharedFont);
            CrashPhotoAssets.Ink(badgeLabel, 28);
            CrashPhotoAssets.Ink(capLabel, 32);
            capLabel.alignment = TextAlignmentOptions.Left;

            cardObj.SetActive(false);

            return new PolaroidCard
            {
                Root = rect,
                ShadowRect = shadowRect,
                Photo = photoRaw,
                Frame = frameImg,
                TapeA = tapeA,
                TapeB = tapeB,
                BadgeText = badgeLabel,
                CaptionText = capLabel,
                Group = cardObj.GetComponent<CanvasGroup>(),
                StartPos = startPos,
                RestPos = restPos,
                StartRot = startRot,
                RestRot = restRot
            };
        }

        private static Image CreateTapeImage(Transform parent, string name, Sprite sprite, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(174f, 87f);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.45f;
            const float c3 = c1 + 1f;
            float u = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public void Dispose()
        {
            StopAndHide();
            if (rootObj != null)
            {
                Object.Destroy(rootObj);
                rootObj = null;
            }
        }
    }
}
