using System;
using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Systems.Audio;
using HijackHighway.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HijackHighway.Systems.CrashPhotos
{
    /// <summary>
    /// Interactive Police Evidence Crash Photo Gallery for Game Over:
    /// - Horizontal swipe carousel across up to 3 Polaroid evidence photos (plus prev/next arrows & dots)
    /// - Tap active photo to enlarge in a dedicated full-screen inspection modal
    /// - Displays photo index (01 / 03), distance, actual failure reason, and golden NEW RECORD stamp
    /// - Responsive SafeArea layout supporting 9:16..9:21 portrait mobile and tablets
    /// </summary>
    public sealed class CrashPhotoGallery : IDisposable
    {
        private sealed class SwipeHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
        {
            public Action<float> OnDragDelta;
            public Action<float> OnDragEnded;
            public Action OnCleanTap;

            private float cumulativeDragX;
            private bool dragged;

            public void OnBeginDrag(PointerEventData eventData)
            {
                cumulativeDragX = 0f;
                dragged = false;
            }

            public void OnDrag(PointerEventData eventData)
            {
                float dx = eventData.delta.x;
                cumulativeDragX += dx;
                if (Mathf.Abs(cumulativeDragX) > 16f) dragged = true;
                OnDragDelta?.Invoke(dx);
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                OnDragEnded?.Invoke(cumulativeDragX);
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (!dragged) OnCleanTap?.Invoke();
                dragged = false;
            }
        }

        private sealed class GalleryCard
        {
            public RectTransform Root;
            public RawImage Photo;
            public TextMeshProUGUI CardCaption;
            public TextMeshProUGUI CardBadge;
            public float BaseTiltDeg;
        }

        private const float CardSpacing = 760f;

        private readonly CrashPhotoAssets assets;
        private readonly TMP_FontAsset sharedFont;
        private readonly GalleryCard[] cards = new GalleryCard[CrashPhotoCapture.MaxPhotos];
        private readonly Image[] pageDots = new Image[CrashPhotoCapture.MaxPhotos];
        private readonly List<CrashPhotoShot> displayedShots = new List<CrashPhotoShot>(CrashPhotoCapture.MaxPhotos);

        private GameObject rootObj;
        private RectTransform safeAreaRect;
        private RectTransform layoutRect;
        private CanvasGroup rootGroup;

        private RectTransform carouselTrack;
        private TextMeshProUGUI indexBadgeText;
        private TextMeshProUGUI runSummaryText;
        private TextMeshProUGUI shotTitleText;
        private TextMeshProUGUI swipeHintText;
        private GameObject newRecordStampObj;
        private GameObject emptyFallbackObj;
        private Button prevButton;
        private Button nextButton;

        // Enlarged photo inspection modal
        private GameObject zoomOverlayObj;
        private RectTransform zoomCardRect;
        private RawImage zoomPhotoRaw;
        private TextMeshProUGUI zoomCaptionText;
        private TextMeshProUGUI zoomBadgeText;
        private float zoomOpenedAt;

        private int currentIndex;
        private float trackOffset;
        private float targetOffset;
        private bool isDragging;
        private float openedAt;
        private bool isOpen;

        public bool IsOpen => isOpen && rootObj != null && rootObj.activeSelf;

        internal CrashPhotoGallery(Transform canvasRoot, TMP_FontAsset font, CrashPhotoAssets sharedAssets)
        {
            assets = sharedAssets;
            sharedFont = font;
            assets.EnsureLoaded();
            BuildUI(canvasRoot);
        }

        public void Open(IReadOnlyList<CrashPhotoShot> shots, in CrashCaptureContext ctx)
        {
            if (rootObj == null) return;

            displayedShots.Clear();
            if (shots != null)
            {
                for (int i = 0; i < shots.Count && displayedShots.Count < CrashPhotoCapture.MaxPhotos; i++)
                {
                    CrashPhotoShot s = shots[i];
                    if (s != null && s.IsValid && s.Texture != null && s.Texture.IsCreated())
                    {
                        displayedShots.Add(s);
                    }
                }
            }

            isOpen = true;
            openedAt = UnityEngine.Time.unscaledTime;
            currentIndex = 0;
            trackOffset = 0f;
            targetOffset = 0f;
            isDragging = false;

            rootObj.transform.SetAsLastSibling();
            rootObj.SetActive(true);
            CloseZoom();

            string reason = string.IsNullOrEmpty(ctx.ReasonLabel) ? "VEHICLE CRASHED" : ctx.ReasonLabel.ToUpperInvariant();
            runSummaryText.text = $"{ctx.DistanceMetres}m   •   {reason}";
            if (newRecordStampObj != null) newRecordStampObj.SetActive(ctx.IsNewRecord);

            bool hasAny = displayedShots.Count > 0;
            emptyFallbackObj.SetActive(!hasAny);
            carouselTrack.gameObject.SetActive(hasAny);
            swipeHintText.gameObject.SetActive(hasAny);

            for (int i = 0; i < cards.Length; i++)
            {
                bool valid = i < displayedShots.Count;
                cards[i].Root.gameObject.SetActive(valid);
                if (valid)
                {
                    CrashPhotoShot shot = displayedShots[i];
                    cards[i].Photo.texture = shot.Texture;
                    cards[i].CardBadge.text = $"{i + 1:00}";
                    cards[i].CardCaption.text = shot.Title;
                }
                else
                {
                    cards[i].Photo.texture = null;
                }
            }

            RefreshSelectionUI(true);
            UpdateResponsiveScale();
        }

        internal void Back()
        {
            if (zoomOverlayObj && zoomOverlayObj.activeSelf) CloseZoom();
            else Close();
        }

        public void Close()
        {
            isOpen = false;
            isDragging = false;
            CloseZoom();
            ClearTextures();
            if (rootObj != null) rootObj.SetActive(false);
        }

        public void ClearTextures()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] != null && cards[i].Photo != null) cards[i].Photo.texture = null;
            }
            if (zoomPhotoRaw != null) zoomPhotoRaw.texture = null;
            displayedShots.Clear();
        }

        public void Tick(float unscaledDt)
        {
            if (!IsOpen) return;

            UpdateResponsiveScale();

            if (rootGroup.alpha < 1f)
            {
                float t = Mathf.Clamp01((UnityEngine.Time.unscaledTime - openedAt) / 0.18f);
                rootGroup.alpha = UIStyleHelper.Entrance(t);
            }

            if (!isDragging && displayedShots.Count > 0)
            {
                float ease = 1f - Mathf.Exp(-Mathf.Min(unscaledDt, 0.05f) * 14f);
                trackOffset = Mathf.Lerp(trackOffset, targetOffset, ease);
                ApplyCarouselVisuals();
            }

            if (zoomOverlayObj != null && zoomOverlayObj.activeSelf && zoomCardRect != null)
            {
                float zt = Mathf.Clamp01((UnityEngine.Time.unscaledTime - zoomOpenedAt) / 0.18f);
                float ease = UIStyleHelper.Entrance(zt);
                zoomCardRect.localScale = Vector3.one * Mathf.Lerp(0.86f, 1.0f, ease);
            }
        }

        private void OnDragDelta(float screenDeltaX)
        {
            if (displayedShots.Count <= 1) return;
            isDragging = true;
            float scale = layoutRect != null && layoutRect.localScale.x > 0.05f ? layoutRect.localScale.x : 1f;
            trackOffset += screenDeltaX / scale;

            float minOffset = -(displayedShots.Count - 1) * CardSpacing - 130f;
            float maxOffset = 130f;
            trackOffset = Mathf.Clamp(trackOffset, minOffset, maxOffset);
            ApplyCarouselVisuals();
        }

        private void OnDragEnded(float totalScreenDragX)
        {
            isDragging = false;
            if (displayedShots.Count <= 1) return;

            float scale = layoutRect != null && layoutRect.localScale.x > 0.05f ? layoutRect.localScale.x : 1f;
            float virtualDrag = totalScreenDragX / scale;

            int nextIdx = currentIndex;
            if (virtualDrag < -95f) nextIdx = Mathf.Min(displayedShots.Count - 1, currentIndex + 1);
            else if (virtualDrag > 95f) nextIdx = Mathf.Max(0, currentIndex - 1);
            else
            {
                nextIdx = Mathf.Clamp(Mathf.RoundToInt(-trackOffset / CardSpacing), 0, displayedShots.Count - 1);
            }

            SelectIndex(nextIdx, nextIdx != currentIndex);
        }

        private void SelectIndex(int index, bool playSlideAudio)
        {
            if (displayedShots.Count == 0) return;
            currentIndex = Mathf.Clamp(index, 0, displayedShots.Count - 1);
            targetOffset = -currentIndex * CardSpacing;
            if (playSlideAudio && ServiceLocator.TryGet<IAudioService>(out var audio))
            {
                audio.PlayPaperSlide();
            }
            RefreshSelectionUI(false);
        }

        private void RefreshSelectionUI(bool snapImmediate)
        {
            int total = displayedShots.Count;
            if (total > 0)
            {
                CrashPhotoShot active = displayedShots[currentIndex];
                indexBadgeText.text = $"{currentIndex + 1:00} / {total:00}";
                shotTitleText.text = $"EXHIBIT {currentIndex + 1:00}  —  {active.Title}";
            }
            else
            {
                indexBadgeText.text = "00 / 00";
                shotTitleText.text = "NO PHOTOS";
            }

            if (prevButton != null) prevButton.gameObject.SetActive(total > 1 && currentIndex > 0);
            if (nextButton != null) nextButton.gameObject.SetActive(total > 1 && currentIndex < total - 1);

            for (int i = 0; i < pageDots.Length; i++)
            {
                bool showDot = i < total;
                pageDots[i].gameObject.SetActive(showDot);
                if (!showDot) continue;
                bool active = i == currentIndex;
                pageDots[i].color = active ? CrashPhotoAssets.CyanAccent : new Color(1f, 1f, 1f, 0.34f);
                pageDots[i].rectTransform.sizeDelta = active ? new Vector2(44f, 16f) : new Vector2(16f, 16f);
            }

            if (snapImmediate)
            {
                trackOffset = targetOffset;
                ApplyCarouselVisuals();
            }
        }

        private void ApplyCarouselVisuals()
        {
            for (int i = 0; i < displayedShots.Count; i++)
            {
                GalleryCard card = cards[i];
                float x = i * CardSpacing + trackOffset;
                float norm = Mathf.Clamp(x / CardSpacing, -1.5f, 1.5f);
                float absNorm = Mathf.Abs(norm);

                card.Root.anchoredPosition = new Vector2(x, -absNorm * 28f);
                card.Root.localScale = Vector3.one * Mathf.Lerp(1.0f, 0.84f, Mathf.Clamp01(absNorm));
                card.Root.localRotation = Quaternion.Euler(0f, 0f, card.BaseTiltDeg - norm * 5.5f);
            }
        }

        private void OpenZoomCurrent()
        {
            if (displayedShots.Count == 0 || currentIndex < 0 || currentIndex >= displayedShots.Count) return;
            CrashPhotoShot shot = displayedShots[currentIndex];
            if (shot == null || !shot.IsValid || shot.Texture == null || !shot.Texture.IsCreated()) return;

            PlayClick();
            zoomOpenedAt = UnityEngine.Time.unscaledTime;
            zoomPhotoRaw.texture = shot.Texture;
            zoomBadgeText.text = $"{currentIndex + 1:00} / {displayedShots.Count:00}";
            zoomCaptionText.text = $"{shot.Title}\n{runSummaryText.text}";
            zoomOverlayObj.SetActive(true);
            zoomOverlayObj.transform.SetAsLastSibling();
        }

        private void CloseZoom()
        {
            if (zoomPhotoRaw != null) zoomPhotoRaw.texture = null;
            if (zoomOverlayObj != null) zoomOverlayObj.SetActive(false);
        }

        private void UpdateResponsiveScale()
        {
            if (safeAreaRect == null || layoutRect == null) return;
            Rect r = safeAreaRect.rect;
            if (r.width <= 1f || r.height <= 1f) return;
            float s = Mathf.Min(r.width / 990f, r.height / 1600f);
            layoutRect.localScale = Vector3.one * Mathf.Clamp(s, 0.35f, 1.35f);
        }

        private void BuildUI(Transform canvasRoot)
        {
            rootObj = new GameObject("CrashPhotoGallery", typeof(RectTransform), typeof(CanvasGroup));
            rootObj.transform.SetParent(canvasRoot, false);
            var rootRect = rootObj.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            rootGroup = rootObj.GetComponent<CanvasGroup>();
            rootGroup.alpha = 0f;

            // Deep navy crime-board backdrop
            var bg = rootObj.AddComponent<Image>();
            bg.color = new Color(CrashPhotoAssets.DeepNavy.r, CrashPhotoAssets.DeepNavy.g, CrashPhotoAssets.DeepNavy.b, 0.96f);

            var safeObj = new GameObject("SafeGallery", typeof(RectTransform));
            safeObj.transform.SetParent(rootRect, false);
            safeAreaRect = safeObj.GetComponent<RectTransform>();
            safeObj.AddComponent<SafeAreaFitter>();

            var layoutObj = new GameObject("GalleryStage", typeof(RectTransform));
            layoutObj.transform.SetParent(safeAreaRect, false);
            layoutRect = layoutObj.GetComponent<RectTransform>();
            layoutRect.sizeDelta = new Vector2(990f, 1600f);

            // Top bar: Camera icon + CRASH PHOTOS title + Close button (Icon_Close)
            var camIconObj = new GameObject("CameraIcon", typeof(RectTransform), typeof(Image));
            camIconObj.transform.SetParent(layoutRect, false);
            var camRect = camIconObj.GetComponent<RectTransform>();
            camRect.anchoredPosition = new Vector2(-390f, 690f);
            camRect.sizeDelta = new Vector2(88f, 88f);
            var camImg = camIconObj.GetComponent<Image>();
            camImg.sprite = assets.IconCamera;
            camImg.preserveAspect = true;
            camImg.raycastTarget = false;

            var title = UIStyleHelper.CreateArcadeLabel(
                layoutRect,
                "GalleryTitle",
                "CRASH PHOTOS",
                50f,
                Color.white,
                new Vector2(-42f, 692f),
                new Vector2(560f, 76f),
                sharedFont);
            title.alignment = TextAlignmentOptions.Left;

            // Clear close button at top-right using Icon_Close.png
            var closeObj = new GameObject("CloseGalleryBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeObj.transform.SetParent(layoutRect, false);
            var closeRect = closeObj.GetComponent<RectTransform>();
            closeRect.anchoredPosition = new Vector2(395f, 690f);
            closeRect.sizeDelta = new Vector2(104f, 104f);
            var closeImg = closeObj.GetComponent<Image>();
            closeImg.sprite = assets.IconClose;
            closeImg.preserveAspect = true;
            closeObj.AddComponent<JuicyButtonAnimator>();
            closeObj.GetComponent<Button>().onClick.AddListener(() =>
            {
                PlayClick();
                Close();
            });

            // Evidence summary bar: Distance & Actual Failure Reason
            var infoPill = new GameObject("RunInfoPill", typeof(RectTransform), typeof(Image));
            infoPill.transform.SetParent(layoutRect, false);
            var infoRect = infoPill.GetComponent<RectTransform>();
            infoRect.anchoredPosition = new Vector2(0f, 578f);
            infoRect.sizeDelta = new Vector2(890f, 76f);
            UIStyleHelper.ApplyPillBadgeImage(infoPill.GetComponent<Image>(), new Color(0.13f, 0.17f, 0.27f, 0.96f));
            infoPill.GetComponent<Image>().raycastTarget = false;

            runSummaryText = UIStyleHelper.CreateArcadeLabel(
                infoRect,
                "RunSummary",
                "0m   •   VEHICLE CRASHED",
                30f,
                Color.white,
                Vector2.zero,
                new Vector2(850f, 58f),
                sharedFont);
            runSummaryText.enableAutoSizing = true;
            runSummaryText.fontSizeMin = 20f;
            runSummaryText.fontSizeMax = 30f;

            // Evidence Number Badge displaying 01 / 03 + Shot Title
            var badgeObj = new GameObject("IndexBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(layoutRect, false);
            var badgeRect = badgeObj.GetComponent<RectTransform>();
            badgeRect.anchoredPosition = new Vector2(-315f, 474f);
            badgeRect.sizeDelta = new Vector2(180f, 90f);
            var badgeImg = badgeObj.GetComponent<Image>();
            badgeImg.sprite = assets.EvidenceNumberBadge;
            badgeImg.preserveAspect = true;
            badgeImg.raycastTarget = false;

            indexBadgeText = UIStyleHelper.CreateArcadeLabel(
                badgeRect,
                "IndexText",
                "01 / 03",
                28f,
                Color.white,
                new Vector2(0f, -8f),
                new Vector2(162f, 46f),
                sharedFont);

            shotTitleText = UIStyleHelper.CreateArcadeLabel(
                layoutRect,
                "ShotTitle",
                "EXHIBIT 01  —  IMPACT",
                32f,
                Color.white,
                new Vector2(115f, 472f),
                new Vector2(630f, 64f),
                sharedFont);
            shotTitleText.alignment = TextAlignmentOptions.Left;
            shotTitleText.enableAutoSizing = true;
            shotTitleText.fontSizeMin = 22f;
            shotTitleText.fontSizeMax = 32f;

            // Swipeable carousel viewport
            var viewportObj = new GameObject("CarouselViewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            viewportObj.transform.SetParent(layoutRect, false);
            var vpRect = viewportObj.GetComponent<RectTransform>();
            vpRect.anchoredPosition = new Vector2(0f, -15f);
            vpRect.sizeDelta = new Vector2(960f, 890f);
            var vpImg = viewportObj.GetComponent<Image>();
            vpImg.color = Color.clear; // Transparent raycast target for horizontal swipe + tap-to-enlarge!

            var swiper = viewportObj.AddComponent<SwipeHandler>();
            swiper.OnDragDelta = OnDragDelta;
            swiper.OnDragEnded = OnDragEnded;
            swiper.OnCleanTap = OpenZoomCurrent;

            var trackObj = new GameObject("Track", typeof(RectTransform));
            trackObj.transform.SetParent(vpRect, false);
            carouselTrack = trackObj.GetComponent<RectTransform>();
            carouselTrack.sizeDelta = new Vector2(960f, 860f);

            float[] tilts = { -2.6f, 2.2f, -1.8f };
            for (int i = 0; i < CrashPhotoCapture.MaxPhotos; i++)
            {
                cards[i] = BuildGalleryCard(carouselTrack, i, tilts[i]);
            }

            // Golden NEW RECORD stamp pinned at upper-right of carousel when achieved
            newRecordStampObj = new GameObject("NewRecordStamp", typeof(RectTransform), typeof(Image));
            newRecordStampObj.transform.SetParent(layoutRect, false);
            var nrRect = newRecordStampObj.GetComponent<RectTransform>();
            nrRect.anchoredPosition = new Vector2(262f, 365f);
            nrRect.sizeDelta = new Vector2(360f, 140f);
            nrRect.localRotation = Quaternion.Euler(0f, 0f, 9f);
            var nrImg = newRecordStampObj.GetComponent<Image>();
            nrImg.sprite = assets.StampNewRecord;
            nrImg.preserveAspect = true;
            nrImg.raycastTarget = false;
            newRecordStampObj.SetActive(false);

            // Empty fallback notice (shown gracefully if capture was disabled/unavailable)
            emptyFallbackObj = new GameObject("EmptyFallback", typeof(RectTransform));
            emptyFallbackObj.transform.SetParent(layoutRect, false);
            var efRect = emptyFallbackObj.GetComponent<RectTransform>();
            efRect.anchoredPosition = new Vector2(0f, -15f);
            efRect.sizeDelta = new Vector2(760f, 260f);
            UIStyleHelper.CreateArcadeLabel(
                efRect,
                "EmptyNotice",
                "NO CRASH PHOTOS AVAILABLE\nFOR THIS RUN",
                36f,
                Color.white,
                Vector2.zero,
                new Vector2(720f, 200f),
                sharedFont);
            emptyFallbackObj.SetActive(false);

            // Left / Right browse arrow buttons (supplement swipe cleanly)
            prevButton = UIStyleHelper.CreateGlossyButton(
                layoutRect, "PrevPhotoBtn", "<", null, UIButtonColor.RoundBlue,
                new Vector2(-415f, -15f), new Vector2(94f, 94f), 42f, sharedFont);
            prevButton.onClick.AddListener(() => SelectIndex(currentIndex - 1, true));

            nextButton = UIStyleHelper.CreateGlossyButton(
                layoutRect, "NextPhotoBtn", ">", null, UIButtonColor.RoundBlue,
                new Vector2(415f, -15f), new Vector2(94f, 94f), 42f, sharedFont);
            nextButton.onClick.AddListener(() => SelectIndex(currentIndex + 1, true));

            // 3 Pagination Dots
            for (int i = 0; i < CrashPhotoCapture.MaxPhotos; i++)
            {
                var dotObj = new GameObject($"PageDot_{i + 1}", typeof(RectTransform), typeof(Image));
                dotObj.transform.SetParent(layoutRect, false);
                var dr = dotObj.GetComponent<RectTransform>();
                dr.anchoredPosition = new Vector2((i - 1) * 58f, -520f);
                dr.sizeDelta = new Vector2(18f, 18f);
                var dImg = dotObj.GetComponent<Image>();
                UIStyleHelper.ApplyPillBadgeImage(dImg, CrashPhotoAssets.CyanAccent);
                dImg.raycastTarget = false;
                pageDots[i] = dImg;
            }

            // Helpful swipe + tap hint (white text with black outline)
            swipeHintText = UIStyleHelper.CreateArcadeLabel(
                layoutRect,
                "SwipeHint",
                "SWIPE TO BROWSE   •   TAP PHOTO TO ENLARGE",
                25f,
                Color.white,
                new Vector2(0f, -595f),
                new Vector2(880f, 52f),
                sharedFont);

            // Bottom close button (large easy-to-reach thumb target on tall portrait phones)
            var backBtn = UIStyleHelper.CreateGlossyButton(
                layoutRect, "GalleryDoneBtn", "BACK TO RESULTS", null,
                UIButtonColor.Blue, new Vector2(0f, -695f), new Vector2(540f, 102f), 32f, sharedFont);
            backBtn.onClick.AddListener(() =>
            {
                PlayClick();
                Close();
            });

            BuildZoomModal(rootRect);
            rootObj.SetActive(false);
        }

        private GalleryCard BuildGalleryCard(Transform parent, int index, float tiltDeg)
        {
            const float cardW = 580f;
            const float cardH = 798f;

            var cardObj = new GameObject($"GalleryPolaroid_{index + 1:00}", typeof(RectTransform));
            cardObj.transform.SetParent(parent, false);
            var rect = cardObj.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(cardW, cardH);

            var shadowObj = new GameObject("Shadow", typeof(RectTransform), typeof(Image));
            shadowObj.transform.SetParent(rect, false);
            var sr = shadowObj.GetComponent<RectTransform>();
            sr.anchorMin = Vector2.zero;
            sr.anchorMax = Vector2.one;
            sr.offsetMin = Vector2.zero;
            sr.offsetMax = Vector2.zero;
            sr.anchoredPosition = new Vector2(12f, -16f);
            var sImg = shadowObj.GetComponent<Image>();
            sImg.sprite = assets.PhotoFrameShadow;
            sImg.raycastTarget = false;

            var photoObj = new GameObject("Photo", typeof(RectTransform), typeof(RawImage));
            photoObj.transform.SetParent(rect, false);
            var pr = photoObj.GetComponent<RectTransform>();
            pr.anchorMin = CrashPhotoAssets.FramePhotoAnchorMin;
            pr.anchorMax = CrashPhotoAssets.FramePhotoAnchorMax;
            pr.offsetMin = Vector2.zero;
            pr.offsetMax = Vector2.zero;
            var pRaw = photoObj.GetComponent<RawImage>();
            pRaw.color = Color.white;
            pRaw.raycastTarget = false;

            var frameObj = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            frameObj.transform.SetParent(rect, false);
            var fr = frameObj.GetComponent<RectTransform>();
            fr.anchorMin = Vector2.zero;
            fr.anchorMax = Vector2.one;
            fr.offsetMin = Vector2.zero;
            fr.offsetMax = Vector2.zero;
            var fImg = frameObj.GetComponent<Image>();
            fImg.sprite = assets.PhotoFrameIvory;
            fImg.raycastTarget = false;

            // Masking tape corners
            var tapeSprite = index % 2 == 0 ? assets.TapeLeft : assets.TapeRight;
            var tapeObj = new GameObject("Tape", typeof(RectTransform), typeof(Image));
            tapeObj.transform.SetParent(rect, false);
            var tr = tapeObj.GetComponent<RectTransform>();
            tr.anchoredPosition = new Vector2(index % 2 == 0 ? -196f : 196f, 376f);
            tr.sizeDelta = new Vector2(186f, 93f);
            var tImg = tapeObj.GetComponent<Image>();
            tImg.sprite = tapeSprite;
            tImg.preserveAspect = true;
            tImg.raycastTarget = false;

            // Bottom Polaroid evidence badge & title
            var badgeObj = new GameObject("CardBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(rect, false);
            var br = badgeObj.GetComponent<RectTransform>();
            br.anchoredPosition = new Vector2(-196f, -338f);
            br.sizeDelta = new Vector2(124f, 62f);
            var bImg = badgeObj.GetComponent<Image>();
            bImg.sprite = assets.EvidenceNumberBadge;
            bImg.preserveAspect = true;
            bImg.raycastTarget = false;

            var badgeLabel = UIStyleHelper.CreateArcadeLabel(
                br, "Num", $"{index + 1:00}", 26f, Color.white,
                new Vector2(0f, -6f), new Vector2(110f, 40f), sharedFont);

            var captionLabel = UIStyleHelper.CreateArcadeLabel(
                rect, "Title", "IMPACT", 32f, Color.white,
                new Vector2(56f, -338f), new Vector2(360f, 56f), sharedFont);
            CrashPhotoAssets.Ink(badgeLabel, 30);
            CrashPhotoAssets.Ink(captionLabel, 34);
            captionLabel.alignment = TextAlignmentOptions.Left;

            return new GalleryCard
            {
                Root = rect,
                Photo = pRaw,
                CardBadge = badgeLabel,
                CardCaption = captionLabel,
                BaseTiltDeg = tiltDeg
            };
        }

        private void BuildZoomModal(Transform galleryRoot)
        {
            zoomOverlayObj = new GameObject("EnlargedPhotoModal", typeof(RectTransform), typeof(Image), typeof(Button));
            zoomOverlayObj.transform.SetParent(galleryRoot, false);
            var zr = zoomOverlayObj.GetComponent<RectTransform>();
            zr.anchorMin = Vector2.zero;
            zr.anchorMax = Vector2.one;
            zr.offsetMin = Vector2.zero;
            zr.offsetMax = Vector2.zero;
            var zBg = zoomOverlayObj.GetComponent<Image>();
            zBg.color = new Color(0.03f, 0.05f, 0.11f, 0.96f);
            var bgBtn = zoomOverlayObj.GetComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(() =>
            {
                PlayClick();
                CloseZoom();
            });

            var zSafeObj = new GameObject("SafeZoom", typeof(RectTransform));
            zSafeObj.transform.SetParent(zr, false);
            var zSafe = zSafeObj.GetComponent<RectTransform>();
            zSafeObj.AddComponent<SafeAreaFitter>();

            // Aspect-fitted enlarged Polaroid frame
            var cardObj = new GameObject("EnlargedPolaroid", typeof(RectTransform));
            cardObj.transform.SetParent(zSafe, false);
            zoomCardRect = cardObj.GetComponent<RectTransform>();
            zoomCardRect.anchorMin = new Vector2(0.05f, 0.09f);
            zoomCardRect.anchorMax = new Vector2(0.95f, 0.89f);
            zoomCardRect.offsetMin = Vector2.zero;
            zoomCardRect.offsetMax = Vector2.zero;
            var fit = cardObj.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 512f / 704f;

            var zShadow = new GameObject("Shadow", typeof(RectTransform), typeof(Image));
            zShadow.transform.SetParent(zoomCardRect, false);
            var zsr = zShadow.GetComponent<RectTransform>();
            zsr.anchorMin = Vector2.zero;
            zsr.anchorMax = Vector2.one;
            zsr.offsetMin = Vector2.zero;
            zsr.offsetMax = Vector2.zero;
            zsr.anchoredPosition = new Vector2(14f, -18f);
            var zsImg = zShadow.GetComponent<Image>();
            zsImg.sprite = assets.PhotoFrameShadow;
            zsImg.raycastTarget = false;

            var zPhoto = new GameObject("Photo", typeof(RectTransform), typeof(RawImage));
            zPhoto.transform.SetParent(zoomCardRect, false);
            var zpr = zPhoto.GetComponent<RectTransform>();
            zpr.anchorMin = CrashPhotoAssets.FramePhotoAnchorMin;
            zpr.anchorMax = CrashPhotoAssets.FramePhotoAnchorMax;
            zpr.offsetMin = Vector2.zero;
            zpr.offsetMax = Vector2.zero;
            zoomPhotoRaw = zPhoto.GetComponent<RawImage>();
            zoomPhotoRaw.color = Color.white;
            zoomPhotoRaw.raycastTarget = false;

            var zFrame = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            zFrame.transform.SetParent(zoomCardRect, false);
            var zfr = zFrame.GetComponent<RectTransform>();
            zfr.anchorMin = Vector2.zero;
            zfr.anchorMax = Vector2.one;
            zfr.offsetMin = Vector2.zero;
            zfr.offsetMax = Vector2.zero;
            var zfImg = zFrame.GetComponent<Image>();
            zfImg.sprite = assets.PhotoFrameIvory;
            zfImg.raycastTarget = false;

            // Evidence badge + caption on bottom chin of enlarged Polaroid
            var zBadge = new GameObject("ZoomBadge", typeof(RectTransform), typeof(Image));
            zBadge.transform.SetParent(zoomCardRect, false);
            var zbr = zBadge.GetComponent<RectTransform>();
            zbr.anchorMin = new Vector2(0.06f, 0.025f);
            zbr.anchorMax = new Vector2(0.32f, 0.135f);
            zbr.offsetMin = Vector2.zero;
            zbr.offsetMax = Vector2.zero;
            var zbImg = zBadge.GetComponent<Image>();
            zbImg.sprite = assets.EvidenceNumberBadge;
            zbImg.preserveAspect = true;
            zbImg.raycastTarget = false;

            zoomBadgeText = UIStyleHelper.CreateArcadeLabel(
                zbr, "ZoomIdx", "01 / 03", 24f, Color.white, Vector2.zero, Vector2.zero, sharedFont);
            var zbtRect = zoomBadgeText.rectTransform;
            zbtRect.anchorMin = new Vector2(0.05f, 0.05f);
            zbtRect.anchorMax = new Vector2(0.95f, 0.72f);
            zbtRect.offsetMin = Vector2.zero;
            zbtRect.offsetMax = Vector2.zero;
            zoomBadgeText.enableAutoSizing = true;
            zoomBadgeText.fontSizeMin = 14f;
            zoomBadgeText.fontSizeMax = 26f;

            zoomCaptionText = UIStyleHelper.CreateArcadeLabel(
                zoomCardRect, "ZoomCaption", "IMPACT", 26f, Color.white, Vector2.zero, Vector2.zero, sharedFont);
            var zctRect = zoomCaptionText.rectTransform;
            zctRect.anchorMin = new Vector2(0.34f, 0.049f);
            zctRect.anchorMax = new Vector2(0.94f, 0.135f);
            zctRect.offsetMin = Vector2.zero;
            zctRect.offsetMax = Vector2.zero;
            zoomCaptionText.alignment = TextAlignmentOptions.Left;
            zoomCaptionText.enableAutoSizing = true;
            zoomCaptionText.fontSizeMin = 14f;
            CrashPhotoAssets.Ink(zoomCaptionText, 34);
            CrashPhotoAssets.Ink(zoomBadgeText, 32);

            // Crisp top-right Close button inside zoom SafeArea
            var zClose = new GameObject("CloseZoomBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            zClose.transform.SetParent(zSafe, false);
            var zcr = zClose.GetComponent<RectTransform>();
            zcr.anchorMin = new Vector2(1f, 1f);
            zcr.anchorMax = new Vector2(1f, 1f);
            zcr.pivot = new Vector2(1f, 1f);
            zcr.anchoredPosition = new Vector2(-28f, -24f);
            zcr.sizeDelta = new Vector2(96f, 96f);
            var zcImg = zClose.GetComponent<Image>();
            zcImg.sprite = assets.IconClose;
            zcImg.preserveAspect = true;
            zClose.AddComponent<JuicyButtonAnimator>();
            zClose.GetComponent<Button>().onClick.AddListener(() =>
            {
                PlayClick();
                CloseZoom();
            });

            // Subtle bottom tap-to-close hint
            var zHint = UIStyleHelper.CreateArcadeLabel(
                zoomCardRect, "ZoomHint", "TAP ANYWHERE TO CLOSE", 24f, Color.white, Vector2.zero, Vector2.zero, sharedFont);
            CrashPhotoAssets.Ink(zHint, 21);
            var zhr = zHint.rectTransform;
            zhr.anchorMin = new Vector2(.34f,.018f);
            zhr.anchorMax = new Vector2(.79f,.049f);
            zhr.offsetMin = Vector2.zero;
            zhr.offsetMax = Vector2.zero;

            zoomOverlayObj.SetActive(false);
        }

        private static void PlayClick()
        {
            if (ServiceLocator.TryGet<IAudioService>(out var audio))
            {
                audio.PlayUIClick();
            }
        }

        public void Dispose()
        {
            Close();
            if (rootObj != null)
            {
                Object.Destroy(rootObj);
                rootObj = null;
            }
        }
    }
}
