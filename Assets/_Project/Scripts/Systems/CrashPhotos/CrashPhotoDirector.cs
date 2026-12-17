using System;
using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using TMPro;
using UnityEngine;

namespace HijackHighway.Systems.CrashPhotos
{
    /// <summary>
    /// Orchestrates multi-angle 3D crash photography, unscaled-time Polaroid presentation,
    /// and the Game Over evidence gallery.
    /// Runs at DefaultExecutionOrder(200) so snapshots execute after CameraController,
    /// PlayerVisualAnimator ragdoll pose, and EffectManager flipbooks update for the current frame.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CrashPhotoDirector : MonoBehaviour, IService
    {
        public static CrashPhotoDirector Instance { get; private set; }

        [Header("Feature Toggle")]
        [SerializeField] private bool enableCrashPhotography = true;
        [SerializeField] private bool playCinematicPresentation = true;

        [Header("Capture Quality & Mobile Fallback")]
        [SerializeField] private int photoWidth = 720;
        [SerializeField] private int photoHeight = 900;
        [SerializeField] private int fallbackWidth = 480;
        [SerializeField] private int fallbackHeight = 600;
        [SerializeField] private bool preferCompactRgb565 = true;
        [SerializeField] private bool forceLowQualityFallback = false;
        [SerializeField] private int lowMemoryThresholdMb = 3200;

        [Header("Camera Framing (Degrees / Corridor)")]
        [Range(45f, 55f)] [SerializeField] private float impactFov = 50f;
        [Range(38f, 48f)] [SerializeField] private float chaosFov = 43f;
        [Range(40f, 50f)] [SerializeField] private float aftermathFov = 45f;
        [Range(0f, 12f)] [SerializeField] private float impactDutchAngle = 6.5f;
        [Range(0f, 10f)] [SerializeField] private float chaosRollAngle = 3.5f;
        [Range(0f, 8f)] [SerializeField] private float aftermathTiltAngle = 2.2f;
        [SerializeField] private float highwayCorridorHalfWidth = 7.75f;

        [Header("Capture Moments (Unscaled Seconds After Player Failure)")]
        [SerializeField] private float photo1CaptureDelay = 0.14f;
        [SerializeField] private float photo2CaptureDelay = 0.62f;
        [SerializeField] private float photo3CaptureDelay = 1.03f;

        [Header("Presentation Timeline (Unscaled Seconds)")]
        [SerializeField] private float shutter1Time = 0.15f;
        [SerializeField] private float photo1SlideTime = 0.25f;
        [SerializeField] private float photo2Time = 0.65f;
        [SerializeField] private float photo3Time = 1.05f;
        [SerializeField] private float stampTime = 1.45f;
        [SerializeField] private float settleStartTime = 1.80f;
        [SerializeField] private float presentationDuration = 2.02f;

        private CrashPhotoCapture capture;
        private CrashPhotoAssets assets;
        private CrashPhotoPresentation presentation;
        private CrashPhotoGallery gallery;

        private Transform uiCanvasRoot;
        private TMP_FontAsset uiFont;
        private Action onPresentationStartedHideHud;
        private Action pendingGameOverCallback;

        private bool sequenceActive;
        private bool presentationSkippedThisRun;
        private float failureElapsedUnscaled;
        private readonly bool[] shotAttempted = new bool[CrashPhotoCapture.MaxPhotos];
        private CrashCaptureContext activeContext;
        private SessionState lastSessionState = SessionState.WaitingToStart;

        public bool HasPhotos => capture != null && capture.ValidPhotoCount > 0;
        public int PhotoCount => capture != null ? capture.ValidPhotoCount : 0;
        public IReadOnlyList<CrashPhotoShot> Photos => capture != null ? capture.Shots : null;
        public CrashCaptureContext LastContext => activeContext;
        public bool IsPresentationActive => presentation != null && presentation.IsPlaying;
        public bool IsGalleryOpen => gallery != null && gallery.IsOpen;

        public Sprite PhotosButtonIcon
        {
            get
            {
                assets?.EnsureLoaded();
                return assets != null ? assets.IconPhotos : null;
            }
        }

        private void Awake()
        {
            Instance = this;
            ServiceLocator.Register<CrashPhotoDirector>(this);
            capture = new CrashPhotoCapture();
            assets = new CrashPhotoAssets();
            Application.lowMemory += HandleLowMemory;
        }

        [SerializeField] private bool enablePhotoPrewarm = true;
        private int lastCaptureFrame = -1;
        private static readonly Unity.Profiling.ProfilerMarker presentSample = new("CrashPhoto.Presentation");

        private System.Collections.IEnumerator WarmPhotos()
        {
            yield return null;
            if (!enableCrashPhotography || !enablePhotoPrewarm || capture.IsDisabled || sequenceActive) yield break;
            assets.EnsureLoaded();
            for (int i=0; i<CrashPhotoCapture.MaxPhotos; i++)
            {
                yield return null;
                if (capture.IsDisabled || sequenceActive || HasPhotos) yield break;
                capture.Prepare(i, BuildCaptureSettings());
            }
            yield return null;
            if (!capture.IsDisabled && uiCanvasRoot && playCinematicPresentation) EnsurePresentationBuilt();
        }

        private void Start()
        {
            StartCoroutine(WarmPhotos());
            PlayerController.OnPlayerFailedGlobal += HandlePlayerFailed;
            if (GameSessionManager.Instance != null)
            {
                lastSessionState = GameSessionManager.Instance.CurrentState;
                GameSessionManager.Instance.OnSessionStateChanged += HandleSessionStateChanged;
            }
        }

        private void OnDestroy()
        {
            Application.lowMemory -= HandleLowMemory;
            PlayerController.OnPlayerFailedGlobal -= HandlePlayerFailed;
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.OnSessionStateChanged -= HandleSessionStateChanged;
            }

            pendingGameOverCallback = null;
            presentation?.Dispose();
            presentation = null;
            gallery?.Dispose();
            gallery = null;
            capture?.Dispose();
            capture = null;
            assets?.Dispose();
            assets = null;

            if (Instance == this) Instance = null;
            ServiceLocator.Unregister<CrashPhotoDirector>();
        }

        public void AttachUIHost(Transform canvasRoot, TMP_FontAsset sharedFont, Action hideHudDuringPresentation = null)
        {
            uiCanvasRoot = canvasRoot;
            uiFont = sharedFont;
            onPresentationStartedHideHud = hideHudDuringPresentation;
        }

        /// <summary>
        /// Called by UIManager when SessionState.GameOver is entered.
        /// If the cinematic presentation is still running, defers revealing GameOverView until
        /// the presentation settles or the player taps to skip. Never blocks GameOver on failure.
        /// </summary>
        public void CoordinateGameOverReveal(Action revealGameOverView)
        {
            if (revealGameOverView == null) return;

            SyncFinalScoreMetadata();
            if (presentation != null && presentation.IsPlaying)
            {
                presentation.UpdateNewRecordFlag(activeContext.IsNewRecord);
                pendingGameOverCallback = revealGameOverView;
                return;
            }

            revealGameOverView();
        }

        public void OpenGallery()
        {
            if (GameSessionManager.Instance != null && GameSessionManager.Instance.CurrentState != SessionState.GameOver) return;
            EnsureGalleryBuilt();
            if (gallery == null) return;
            SyncFinalScoreMetadata();
            gallery.Open(capture != null ? capture.Shots : null, activeContext);
        }

        internal bool HandleBack()
        {
            if (IsGalleryOpen) { gallery.Back(); return true; }
            if (!IsPresentationActive) return false;
            presentation.SkipImmediately();
            return true;
        }

        public void CloseGallery()
        {
            gallery?.Close();
        }

        private void HandlePlayerFailed(PlayerController player, CrashFailureReason reason, BaseVehicle missedVehicle)
        {
            if (!enableCrashPhotography || capture == null || capture.IsDisabled) return;
            if (GameSessionManager.Instance != null && GameSessionManager.Instance.CurrentState != SessionState.Playing) return;
            if (player == null) return;

            // Prepare clean fresh capture state for this actual player failure only
            ResetActiveSequence(false);
            capture.InvalidateRunShots();
            presentationSkippedThisRun = false;

            BaseVehicle focusVehicle = player.CurrentVehicle;
            Bounds vehicleBounds = focusVehicle != null
                ? CrashPhotoCapture.MeasureVehicleWorldBounds(focusVehicle)
                : new Bounds(player.transform.position + Vector3.up * 0.9f, new Vector3(2.2f, 1.8f, 4.4f));

            Vector3 origin = (reason == CrashFailureReason.MissedCatch || reason == CrashFailureReason.FailedJump)
                ? player.transform.position
                : (focusVehicle != null ? focusVehicle.transform.position : player.transform.position);

            // Pick the wider open half of the highway so camera angles naturally avoid roadside buildings
            float openSide = origin.x >= 0f ? -1f : 1f;
            if (Mathf.Abs(origin.x) < 0.75f)
            {
                openSide = (UnityEngine.Time.frameCount & 1) == 0 ? -1f : 1f;
            }

            ScoreManager score = ScoreManager.Instance;
            int metres = score != null ? score.CurrentDistanceScore : 0;
            bool likelyRecord = score != null && (score.NewRecord || (metres > score.PreviousBest && metres > 0));

            activeContext = new CrashCaptureContext
            {
                Reason = reason,
                ReasonLabel = player.RunEndReason,
                Player = player,
                focusVersion = focusVehicle ? focusVehicle.SpawnVersion : -1,
                missedVersion = missedVehicle ? missedVehicle.SpawnVersion : -1,
                FocusVehicle = focusVehicle,
                MissedVehicle = missedVehicle,
                CrashOrigin = origin,
                VehicleBounds = vehicleBounds,
                OpenSide = openSide,
                DistanceMetres = metres,
                IsNewRecord = likelyRecord
            };

            sequenceActive = true;
            failureElapsedUnscaled = 0f;
            shotAttempted[0] = false;
            shotAttempted[1] = false;
            shotAttempted[2] = false;
        }

        private void LateUpdate()
        {
            float dt = UnityEngine.Time.unscaledDeltaTime;

            if (gallery != null && gallery.IsOpen)
            {
                gallery.Tick(dt);
            }

            if (sequenceActive)
            {
                // Pause progression cleanly if game is paused
                if (GameSessionManager.Instance != null && GameSessionManager.Instance.CurrentState == SessionState.Paused)
                {
                    return;
                }

                failureElapsedUnscaled += Mathf.Min(dt, 0.06f);

                // Spread 3 GPU captures across distinct live gameplay frames before GameOver freezes the world
                bool canCaptureLiveScene = GameSessionManager.Instance == null ||
                    GameSessionManager.Instance.CurrentState == SessionState.Playing;

                if (canCaptureLiveScene && !presentationSkippedThisRun)
                {
                    TryCaptureScheduledShot(0, CrashPhotoShotKind.Impact, photo1CaptureDelay);
                    TryCaptureScheduledShot(1, CrashPhotoShotKind.Chaos, photo2CaptureDelay);
                    TryCaptureScheduledShot(2, CrashPhotoShotKind.Aftermath, photo3CaptureDelay);
                }

                // Start cinematic presentation at first shutter cue once UI host is available
                if (playCinematicPresentation &&
                    !presentationSkippedThisRun &&
                    failureElapsedUnscaled >= Mathf.Max(0.05f, photo1CaptureDelay) &&
                    (presentation == null || !presentation.IsPlaying) &&
                    HasPhotos)
                {
                    StartPresentation();
                }

                if (shotAttempted[0] && shotAttempted[1] && shotAttempted[2] &&
                    (presentation == null || !presentation.IsPlaying))
                {
                    sequenceActive = false;
                }
            }

            if (presentation != null && presentation.IsPlaying)
            {
                if (GameSessionManager.Instance == null || GameSessionManager.Instance.CurrentState != SessionState.Paused)
                {
                    using (presentSample.Auto()) presentation.Tick(dt);
                }
            }
        }

        private void TryCaptureScheduledShot(int slotIndex, CrashPhotoShotKind kind, float scheduledDelay)
        {
            if (shotAttempted[slotIndex] || failureElapsedUnscaled < scheduledDelay) return;
            if (lastCaptureFrame == UnityEngine.Time.frameCount) return;
            lastCaptureFrame = UnityEngine.Time.frameCount;
            shotAttempted[slotIndex] = true;

            CrashPhotoCaptureSettings settings = BuildCaptureSettings();
            if (capture.CaptureShot(slotIndex, kind, activeContext, settings))
            {
                if (presentation != null && presentation.IsPlaying)
                {
                    presentation.BindCapturedTexture(slotIndex, capture.Shots[slotIndex]);
                }
            }
        }


        private void StartPresentation()
        {
            EnsurePresentationBuilt();
            if (presentation == null) return;

            onPresentationStartedHideHud?.Invoke();

            // Adjust presentation timings relative to presentation start time so 0.15s..2.02s stays accurate
            float offset = failureElapsedUnscaled;
            var relativeTimings = new CrashPresentationTimings
            {
                shutter1Time = Mathf.Max(0f, shutter1Time - offset),
                photo1SlideTime = Mathf.Max(0.05f, photo1SlideTime - offset),
                photo2Time = Mathf.Max(0.35f, photo2Time - offset),
                photo3Time = Mathf.Max(0.75f, photo3Time - offset),
                stampTime = Mathf.Max(1.12f, stampTime - offset),
                settleStartTime = Mathf.Max(1.48f, settleStartTime - offset),
                finishTime = Mathf.Max(1.68f, presentationDuration - offset)
            };

            presentation.Begin(
                capture.Shots,
                relativeTimings,
                activeContext.IsNewRecord,
                HandlePresentationSkipped,
                HandlePresentationFinished);
        }

        private void HandlePresentationSkipped()
        {
            presentationSkippedThisRun = true;
            sequenceActive = false;

            // Keep only completed shots on skip.
            if (GameSessionManager.Instance != null && GameSessionManager.Instance.CurrentState == SessionState.Playing)
            {
                if (activeContext.Player != null &&
                    activeContext.Player.CurrentState == activeContext.Player.FallingState)
                {
                    activeContext.Player.FallingState.RequestImmediateEnd();
                }
            }
        }

        private void HandlePresentationFinished()
        {
            sequenceActive = false;
            FlushPendingGameOver();
        }

        private void HandleSessionStateChanged(SessionState state)
        {
            if (state == SessionState.GameOver)
            {
                // If FallingState ended before Photo 03 fired (e.g., frame hitch), capture Photo 03 cleanly right now
                if (sequenceActive && !presentationSkippedThisRun)
                {
                    TryCaptureScheduledShot(2, CrashPhotoShotKind.Aftermath, 0f);
                    if (presentation == null || !presentation.IsPlaying) sequenceActive = false;
                    if (presentation != null && presentation.IsPlaying)
                    {
                        for (int i = 0; i < CrashPhotoCapture.MaxPhotos; i++)
                        {
                            presentation.BindCapturedTexture(i, capture.Shots[i]);
                        }
                    }
                }
                SyncFinalScoreMetadata();
                if (presentation != null && presentation.IsPlaying)
                {
                    presentation.UpdateNewRecordFlag(activeContext.IsNewRecord);
                }
            }
            else if (state == SessionState.WaitingToStart ||
                     (state == SessionState.Playing && lastSessionState != SessionState.Paused))
            {
                // Release old photos immediately on restart, return to main menu, or Second-Chance Revive!
                ResetActiveSequence(!enablePhotoPrewarm);
                capture?.InvalidateRunShots();
            }

            lastSessionState = state;
        }

        private void HandleLowMemory()
        {
            ResetActiveSequence(false);
            capture?.DisableForLowMemory();
            FlushPendingGameOver();
        }

        private void ResetActiveSequence(bool releaseOldPhotos)
        {
            sequenceActive = false;
            presentationSkippedThisRun = false;
            failureElapsedUnscaled = 0f;
            shotAttempted[0] = false;
            shotAttempted[1] = false;
            shotAttempted[2] = false;
            pendingGameOverCallback = null;

            presentation?.StopAndHide();
            gallery?.Close();

            if (releaseOldPhotos)
            {
                capture?.ReleasePhotos();
            }
        }

        private void FlushPendingGameOver()
        {
            Action cb = pendingGameOverCallback;
            pendingGameOverCallback = null;
            cb?.Invoke();
        }

        private void SyncFinalScoreMetadata()
        {
            ScoreManager score = ScoreManager.Instance;
            if (score == null) return;
            activeContext.DistanceMetres = score.CurrentDistanceScore;
            activeContext.IsNewRecord = score.NewRecord;
            if (string.IsNullOrEmpty(activeContext.ReasonLabel))
            {
                activeContext.ReasonLabel = score.RunEndReason;
            }
        }

        private void EnsureUIHostFallback()
        {
            if (uiCanvasRoot != null) return;
            var uiManager = FindFirstObjectByType<HijackHighway.UI.UIManager>();
            if (uiManager != null)
            {
                uiCanvasRoot = uiManager.transform;
                if (uiFont == null)
                {
                    var anyTmp = uiManager.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (anyTmp != null) uiFont = anyTmp.font;
                }
            }
        }

        private void EnsurePresentationBuilt()
        {
            EnsureUIHostFallback();
            if (presentation != null || uiCanvasRoot == null) return;
            presentation = new CrashPhotoPresentation(uiCanvasRoot, uiFont, assets);
        }

        private void EnsureGalleryBuilt()
        {
            EnsureUIHostFallback();
            if (gallery != null || uiCanvasRoot == null) return;
            gallery = new CrashPhotoGallery(uiCanvasRoot, uiFont, assets);
        }

        private CrashPhotoCaptureSettings BuildCaptureSettings()
        {
            int width = MobileGraphics.PhotoWidth(photoWidth);
            return new CrashPhotoCaptureSettings
            {
                photoWidth = width,
                photoHeight = Mathf.RoundToInt(photoHeight * (width / (float)Mathf.Max(1, photoWidth))),
                fallbackWidth = fallbackWidth,
                fallbackHeight = fallbackHeight,
                preferCompactRgb565 = preferCompactRgb565,
                forceLowQualityFallback = forceLowQualityFallback,
                lowMemoryThresholdMb = lowMemoryThresholdMb,
                impactFov = impactFov,
                chaosFov = chaosFov,
                aftermathFov = aftermathFov,
                impactDutchAngle = impactDutchAngle,
                chaosRollAngle = chaosRollAngle,
                aftermathTiltAngle = aftermathTiltAngle,
                highwayCorridorHalfWidth = highwayCorridorHalfWidth
            };
        }
    }
}
