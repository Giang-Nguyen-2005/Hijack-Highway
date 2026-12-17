using System;
using System.Collections.Generic;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HijackHighway.Systems.CrashPhotos
{
    public enum CrashFailureReason
    {
        Collision,
        OutOfFuel,
        MissedCatch,
        FailedJump
    }

    public enum CrashPhotoShotKind
    {
        Impact = 0,
        Chaos = 1,
        Aftermath = 2
    }

    public struct CrashCaptureContext
    {
        public CrashFailureReason Reason;
        public string ReasonLabel;
        public PlayerController Player;
        internal int focusVersion, missedVersion;
        public BaseVehicle FocusVehicle;
        public BaseVehicle MissedVehicle;
        public Vector3 CrashOrigin;
        public Bounds VehicleBounds;
        public float OpenSide;
        public int DistanceMetres;
        public bool IsNewRecord;
    }

    public sealed class CrashPhotoShot
    {
        public CrashPhotoShotKind Kind;
        public string Title;
        public string EvidenceCode;
        public RenderTexture Texture;
        public bool IsValid;
        public float CapturedUnscaledTime;
    }

    [Serializable]
    public struct CrashPhotoCaptureSettings
    {
        public int photoWidth;
        public int photoHeight;
        public int fallbackWidth;
        public int fallbackHeight;
        public bool preferCompactRgb565;
        public bool forceLowQualityFallback;
        public int lowMemoryThresholdMb;
        public float impactFov;
        public float chaosFov;
        public float aftermathFov;
        public float impactDutchAngle;
        public float chaosRollAngle;
        public float aftermathTiltAngle;
        public float highwayCorridorHalfWidth;

        public static CrashPhotoCaptureSettings Default => new CrashPhotoCaptureSettings
        {
            photoWidth = 720,
            photoHeight = 900,
            fallbackWidth = 480,
            fallbackHeight = 600,
            preferCompactRgb565 = true,
            forceLowQualityFallback = false,
            lowMemoryThresholdMb = 3200,
            impactFov = 50f,
            chaosFov = 43f,
            aftermathFov = 45f,
            impactDutchAngle = 6.5f,
            chaosRollAngle = 3.5f,
            aftermathTiltAngle = 2.2f,
            highwayCorridorHalfWidth = 7.75f
        };
    }

    /// <summary>
    /// Shared runtime asset cache for the Police Evidence UI pack under Resources/UI/CrashPhotos/.
    /// Loads Sprites directly and seamlessly falls back to Texture2D -> Sprite.Create if needed.
    /// </summary>
    internal sealed class CrashPhotoAssets : IDisposable
    {
        internal static void Ink(TMPro.TextMeshProUGUI label, float size)
        {
            if (label.font) label.fontSharedMaterial = label.font.material;
            label.color = new Color32(23,33,56,255);
            label.fontSize = label.fontSizeMax = size;
            label.fontSizeMin = size*.58f;
            label.enableAutoSizing = true;
            label.UpdateMeshPadding();
        }
        private const string ROOT = "UI/CrashPhotos/";

        // Normalized cutout inside PhotoFrame_Ivory.png (512x704, cutout x=32..480, y=34..594 top-down)
        internal static readonly Vector2 FramePhotoAnchorMin = new Vector2(32f / 512f, 110f / 704f);
        internal static readonly Vector2 FramePhotoAnchorMax = new Vector2(480f / 512f, 670f / 704f);

        internal static readonly Color DeepNavy = new Color32(16, 24, 45, 255);
        internal static readonly Color WarmIvory = new Color32(255, 244, 220, 255);
        internal static readonly Color GoldenYellow = new Color32(255, 211, 61, 255);
        internal static readonly Color PoliceRed = new Color32(255, 69, 79, 255);
        internal static readonly Color CyanAccent = new Color32(64, 223, 255, 255);
        internal static readonly Color Charcoal = new Color32(34, 40, 58, 255);

        internal Sprite PhotoFrameIvory { get; private set; }
        internal Sprite PhotoFrameShadow { get; private set; }
        internal Sprite TapeLeft { get; private set; }
        internal Sprite TapeRight { get; private set; }
        internal Sprite StampBusted { get; private set; }
        internal Sprite StampNewRecord { get; private set; }
        internal Sprite IconCamera { get; private set; }
        internal Sprite IconPhotos { get; private set; }
        internal Sprite IconClose { get; private set; }
        internal Sprite EvidenceNumberBadge { get; private set; }

        internal Texture2D CameraFlashSheet { get; private set; }
        internal Texture2D StampImpactSheet { get; private set; }

        private readonly List<Sprite> runtimeSprites = new List<Sprite>(10);
        private bool loaded;

        internal void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;

            PhotoFrameIvory = LoadSprite("PhotoFrame_Ivory");
            PhotoFrameShadow = LoadSprite("PhotoFrame_Shadow");
            TapeLeft = LoadSprite("Tape_Left");
            TapeRight = LoadSprite("Tape_Right");
            StampBusted = LoadSprite("Stamp_Busted");
            StampNewRecord = LoadSprite("Stamp_NewRecord");
            IconCamera = LoadSprite("Icon_Camera");
            IconPhotos = LoadSprite("Icon_Photos");
            IconClose = LoadSprite("Icon_Close");
            EvidenceNumberBadge = LoadSprite("Evidence_NumberBadge");

            CameraFlashSheet = Resources.Load<Texture2D>(ROOT + "CameraFlash_Cast");
            StampImpactSheet = Resources.Load<Texture2D>(ROOT + "StampImpact_Cast");
        }

        private Sprite LoadSprite(string assetName)
        {
            string path = ROOT + assetName;
            Sprite sprite = Resources.Load<Sprite>(path);
            if (sprite != null) return sprite;

            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;

            sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0u,
                SpriteMeshType.FullRect);
            sprite.name = assetName + "_RuntimeSprite";
            runtimeSprites.Add(sprite);
            return sprite;
        }

        public void Dispose()
        {
            for (int i = 0; i < runtimeSprites.Count; i++)
            {
                if (runtimeSprites[i] != null) Object.Destroy(runtimeSprites[i]);
            }
            runtimeSprites.Clear();

            PhotoFrameIvory = null;
            PhotoFrameShadow = null;
            TapeLeft = null;
            TapeRight = null;
            StampBusted = null;
            StampNewRecord = null;
            IconCamera = null;
            IconPhotos = null;
            IconClose = null;
            EvidenceNumberBadge = null;
            CameraFlashSheet = null;
            StampImpactSheet = null;
            loaded = false;
        }
    }

    /// <summary>
    /// Dedicated URP offscreen multi-angle crash photography renderer.
    /// - Zero per-frame ReadPixels or continuous recording.
    /// - Reuses one disabled offscreen Camera (no AudioListener) and at most 3 RenderTextures.
    /// - Adapts camera distance to actual vehicle bounds and prevents building/vehicle/road clipping.
    /// </summary>
    public sealed class CrashPhotoCapture : IDisposable
    {
        public const int MaxPhotos = 3;

        private const int UILayer = 5;
        private const int MenuPerformerLayer = 29;
        private const int GarageStageLayer = 30;
        private const int ExcludedLayersMask = (1 << UILayer) | (1 << MenuPerformerLayer) | (1 << GarageStageLayer);

        private struct CameraPose
        {
            public Vector3 Position;
            public Vector3 Target;
            public float Fov;
            public float RollDegrees;
        }

        private readonly CrashPhotoShot[] shots = new CrashPhotoShot[MaxPhotos];
        private readonly RaycastHit[] castHits = new RaycastHit[12];
        private readonly Collider[] overlapHits = new Collider[16];
        private readonly CameraPose[] candidatePoses = new CameraPose[6];

        private GameObject cameraHost;
        private Camera captureCamera;
        private bool disabledByMemoryOrError;
        private int activeWidth;
        private int activeHeight;

        public IReadOnlyList<CrashPhotoShot> Shots => shots;
        public bool IsDisabled => disabledByMemoryOrError;

        public CrashPhotoCapture()
        {
            shots[0] = new CrashPhotoShot { Kind = CrashPhotoShotKind.Impact, Title = "IMPACT", EvidenceCode = "EV-01" };
            shots[1] = new CrashPhotoShot { Kind = CrashPhotoShotKind.Chaos, Title = "CHAOS", EvidenceCode = "EV-02" };
            shots[2] = new CrashPhotoShot { Kind = CrashPhotoShotKind.Aftermath, Title = "AFTERMATH", EvidenceCode = "EV-03" };
        }

        public int ValidPhotoCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < MaxPhotos; i++)
                {
                    if (shots[i].IsValid && shots[i].Texture != null && shots[i].Texture.IsCreated()) n++;
                }
                return n;
            }
        }

        private static readonly Unity.Profiling.ProfilerMarker captureSample = new("CrashPhoto.Capture");
        private static readonly Unity.Profiling.ProfilerMarker prepareSample = new("CrashPhoto.Prepare");
        internal void Prepare(int slot, in CrashPhotoCaptureSettings settings)
        {
            using var sample = prepareSample.Auto();
            var main = Camera.main;
            if (!IsDisabled && main && EnsureCameraReady(main)) EnsureSlotRenderTexture(slot, settings);
        }

        public bool CaptureShot(int slotIndex, CrashPhotoShotKind kind, in CrashCaptureContext ctx, in CrashPhotoCaptureSettings settings)
        {
            if (disabledByMemoryOrError || slotIndex < 0 || slotIndex >= MaxPhotos) return false;

            Camera mainCam = Camera.main;
            if (mainCam == null) return false;

            if (!EnsureCameraReady(mainCam)) return false;

            RenderTexture targetRt = EnsureSlotRenderTexture(slotIndex, settings);
            if (targetRt == null) return false;

            using var sample = captureSample.Auto();
            CameraPose chosen = ComputeBestCameraPose(kind, ctx, settings);

            try
            {
                SyncCameraEnvironment(mainCam);

                captureCamera.fieldOfView = chosen.Fov;
                captureCamera.aspect = targetRt.width / (float)Mathf.Max(1, targetRt.height);
                captureCamera.transform.position = chosen.Position;

                Vector3 lookDir = chosen.Target - chosen.Position;
                if (lookDir.sqrMagnitude < 0.01f) lookDir = Vector3.forward;
                Quaternion lookRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                if (Mathf.Abs(chosen.RollDegrees) > 0.01f)
                {
                    lookRot *= Quaternion.Euler(0f, 0f, chosen.RollDegrees);
                }
                captureCamera.transform.rotation = lookRot;

                captureCamera.targetTexture = targetRt;
                try
                {
                    Effects.HighwayFlipbooks.Photo(captureCamera);
                    captureCamera.Render();
                }
                finally
                {
                    captureCamera.targetTexture = null;
                    Effects.HighwayFlipbooks.Photo(null);
                }

                CrashPhotoShot shot = shots[slotIndex];
                shot.Kind = kind;
                shot.Texture = targetRt;
                shot.IsValid = targetRt.IsCreated();
                shot.CapturedUnscaledTime = UnityEngine.Time.unscaledTime;
                return shot.IsValid;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CrashPhotoCapture] Failed to render shot {kind}: {ex.Message}");
                if (captureCamera != null) captureCamera.targetTexture = null;
                shots[slotIndex].IsValid = false;
                return false;
            }
        }

        private static readonly System.Collections.Generic.List<Renderer> renderers = new(24);
        public static Bounds MeasureVehicleWorldBounds(BaseVehicle vehicle)
        {
            if (vehicle == null)
            {
                return new Bounds(Vector3.up * 0.9f, new Vector3(2.2f, 1.8f, 4.4f));
            }

            Bounds b = vehicle.GetApproximateWorldBounds();
            vehicle.GetComponentsInChildren(false, renderers);
            for (int i = 0; i < renderers.Count; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                if (r.gameObject.layer == UILayer || r.gameObject.layer == MenuPerformerLayer || r.gameObject.layer == GarageStageLayer) continue;
                b.Encapsulate(r.bounds);
            }

            // Clamp against extreme outliers while preserving Tank/MonsterTruck/FireTruck dimensions
            Vector3 size = b.size;
            size.x = Mathf.Clamp(size.x, 1.8f, 6.2f);
            size.y = Mathf.Clamp(size.y, 1.3f, 5.5f);
            size.z = Mathf.Clamp(size.z, 3.2f, 11.5f);
            return new Bounds(b.center, size);
        }

        public static Vector3 ResolvePlayerFocusPoint(PlayerController player, Vector3 fallback)
        {
            if (player == null) return fallback;

            // Prefer live ragdoll hips / animated visual bounds during FallingState so flying character stays centered
            var skinned = player.GetComponentInChildren<SkinnedMeshRenderer>(false);
            if (skinned != null && skinned.enabled)
            {
                Bounds sb = skinned.bounds;
                if (sb.size.sqrMagnitude > 0.01f && (sb.center - player.transform.position).sqrMagnitude < 400f)
                {
                    return sb.center;
                }
            }

            return player.transform.position + Vector3.up * 0.9f;
        }

        private CameraPose ComputeBestCameraPose(CrashPhotoShotKind kind, in CrashCaptureContext ctx, in CrashPhotoCaptureSettings settings)
        {
            bool hasVehicle = ctx.FocusVehicle != null && ctx.FocusVehicle.SpawnVersion == ctx.focusVersion && ctx.FocusVehicle.gameObject.activeInHierarchy;
            Bounds vehicleBounds = hasVehicle ? MeasureVehicleWorldBounds(ctx.FocusVehicle) : ctx.VehicleBounds;
            if (vehicleBounds.size.sqrMagnitude < 0.1f)
            {
                vehicleBounds = new Bounds(ctx.CrashOrigin + Vector3.up * 0.9f, new Vector3(2.3f, 1.8f, 4.5f));
            }

            Vector3 playerPos = ResolvePlayerFocusPoint(ctx.Player, ctx.CrashOrigin + Vector3.up * 1.1f);
            bool isMissedOrJumpFail = ctx.Reason == CrashFailureReason.MissedCatch || ctx.Reason == CrashFailureReason.FailedJump;

            // For missed catches / failed jumps, frame the character + missed vehicle (if reasonably close)
            bool hasMissedTarget = isMissedOrJumpFail && ctx.MissedVehicle != null && ctx.MissedVehicle.SpawnVersion == ctx.missedVersion && ctx.MissedVehicle.gameObject.activeInHierarchy;
            Vector3 missedCenter = hasMissedTarget ? MeasureVehicleWorldBounds(ctx.MissedVehicle).center : playerPos;
            bool missedNearby = hasMissedTarget && (missedCenter - playerPos).sqrMagnitude <= 19f * 19f;

            Vector3 primaryCenter;
            Bounds frameBounds;
            if (isMissedOrJumpFail)
            {
                primaryCenter = missedNearby ? Vector3.Lerp(playerPos, missedCenter, 0.36f) : playerPos;
                frameBounds = new Bounds(primaryCenter, new Vector3(2.8f, 2.2f, 4.4f));
                if (missedNearby) frameBounds.Encapsulate(MeasureVehicleWorldBounds(ctx.MissedVehicle));
                frameBounds.Encapsulate(playerPos + Vector3.up * 0.8f);
                frameBounds.Encapsulate(playerPos - Vector3.up * 0.6f);
            }
            else
            {
                primaryCenter = hasVehicle ? vehicleBounds.center : ctx.CrashOrigin + Vector3.up * 0.9f;
                frameBounds = vehicleBounds;
                // Expand bounds modestly when player is near vehicle so both stay framed
                if ((playerPos - primaryCenter).sqrMagnitude <= 14f * 14f)
                {
                    frameBounds.Encapsulate(playerPos);
                }
            }

            var rider = new Bounds(playerPos, new Vector3(1.6f, 2.6f, 1.6f));
            var animator = ctx.Player ? ctx.Player.GetComponentInChildren<Animator>() : null;
            if (animator && animator.isHuman && animator.isInitialized)
            {
                foreach (var bone in framingBones)
                {
                    var node = animator.GetBoneTransform(bone);
                    if (node && (node.position-playerPos).sqrMagnitude < 64)
                        rider.Encapsulate(new Bounds(node.position, Vector3.one*.65f));
                }
            }
            if (isMissedOrJumpFail || (playerPos-primaryCenter).sqrMagnitude < 400f)
                frameBounds.Encapsulate(rider);
            else frameBounds = rider;

            float radius = Mathf.Clamp(frameBounds.extents.magnitude, 2.2f, 7.2f);
            float width = Mathf.Max(2.0f, frameBounds.size.x);
            float height = Mathf.Max(1.6f, frameBounds.size.y);
            float openSide = ctx.OpenSide >= 0f ? 1f : -1f;
            float corridor = Mathf.Max(5.8f, settings.highwayCorridorHalfWidth);

            int count = 0;
            if (kind == CrashPhotoShotKind.Impact)
            {
                float fov = Mathf.Clamp(settings.impactFov, 45f, 55f);
                float fwdDist = Mathf.Max(4.4f, radius * 2.15f);
                float latDist = Mathf.Max(2.7f, width * 1.15f + 1.1f);
                float camY = Mathf.Clamp(frameBounds.min.y + 0.68f, 0.56f, 1.20f);
                Vector3 target = isMissedOrJumpFail
                    ? Vector3.Lerp(playerPos, primaryCenter, 0.30f)
                    : new Vector3(
                        Mathf.Lerp(primaryCenter.x, playerPos.x, 0.32f),
                        Mathf.Clamp(frameBounds.min.y + height * 0.56f, 0.85f, 3.2f),
                        Mathf.Lerp(primaryCenter.z, playerPos.z, 0.32f));

                // 1. Primary low-angle front 3/4 on open highway side
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x + openSide * latDist, camY, target.z + fwdDist),
                    target, fov, -openSide * settings.impactDutchAngle, corridor, 0.54f);
                // 2. Opposite front 3/4
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x - openSide * latDist, camY + 0.18f, target.z + fwdDist),
                    target, fov, openSide * settings.impactDutchAngle, corridor, 0.54f);
                // 3. Slightly higher front 3/4 (clears low barriers/cars)
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x + openSide * (latDist * 0.85f), camY + 1.65f, target.z + fwdDist * 0.92f),
                    target, fov + 2f, -openSide * (settings.impactDutchAngle * 0.7f), corridor, 1.0f);
                // 4. Tighter front-center low hero angle
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(Mathf.Clamp(target.x + openSide * 1.4f, -corridor, corridor), camY + 0.9f, target.z + fwdDist * 0.82f),
                    target, fov + 3f, -openSide * 4.5f, corridor, 0.65f);
                // 5. Rear-low 3/4 fallback if oncoming vehicles jam the front
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x + openSide * latDist, camY + 1.25f, target.z - fwdDist * 0.95f),
                    target, fov, openSide * 4.5f, corridor, 0.8f);
                // 6. Guaranteed safe elevated highway centerline fallback
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(Mathf.Clamp(target.x, -4.5f, 4.5f), Mathf.Max(4.2f, frameBounds.max.y + 2.4f), target.z + fwdDist * 0.95f),
                    target, fov, 0f, corridor, 3.6f);
            }
            else if (kind == CrashPhotoShotKind.Chaos)
            {
                float fov = Mathf.Clamp(settings.chaosFov, 38f, 48f);
                // Track flying player strongly while keeping vehicle/debris/wheels in silhouette
                Vector3 target = isMissedOrJumpFail
                    ? (missedNearby ? Vector3.Lerp(playerPos, missedCenter, 0.28f) : playerPos)
                    : Vector3.Lerp(playerPos, primaryCenter, 0.36f);
                target.y = Mathf.Clamp(target.y, 0.95f, 5.2f);

                float sideDist = Mathf.Max(5.8f, radius * 2.25f);
                // Oblique ~56-deg side-action offset keeps dramatic side silhouette AND reads billboarded VFX clearly
                float zOffset = Mathf.Max(2.8f, radius * 1.05f);
                float camY = Mathf.Clamp(target.y + 0.55f, 1.35f, 3.8f);

                // 1. Primary oblique side-action leading forward
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x + openSide * sideDist, camY, target.z + zOffset),
                    target, fov, openSide * settings.chaosRollAngle, corridor, 1.15f);
                // 2. Trailing oblique side-action on open side
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x + openSide * sideDist, camY + 0.35f, target.z - zOffset),
                    target, fov, -openSide * settings.chaosRollAngle, corridor, 1.15f);
                // 3. Opposite side oblique action
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x - openSide * sideDist, camY + 0.35f, target.z + zOffset),
                    target, fov, -openSide * settings.chaosRollAngle, corridor, 1.15f);
                // 4. Higher sweeping side action (clears adjacent lane traffic)
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x + openSide * (sideDist * 0.85f), camY + 2.2f, target.z + zOffset * 1.15f),
                    target, fov + 2f, openSide * 2.5f, corridor, 2.0f);
                // 5. Rear-side sweeping chase angle
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x + openSide * (sideDist * 0.72f), camY + 2.6f, target.z - zOffset * 1.5f),
                    target, fov + 2f, 0f, corridor, 2.2f);
                // 6. Guaranteed safe elevated side-3/4 fallback
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(Mathf.Clamp(target.x + openSide * 3.5f, -corridor, corridor), Mathf.Max(5.2f, frameBounds.max.y + 3.0f), target.z - 4.8f),
                    target, fov + 3f, 0f, corridor, 4.5f);
            }
            else
            {
                // PHOTO 03 — AFTERMATH: Elevated cinematic overhead 3/4 police-evidence photography
                float fov = Mathf.Clamp(settings.aftermathFov, 40f, 50f);
                Vector3 target = isMissedOrJumpFail
                    ? (missedNearby ? Vector3.Lerp(playerPos, missedCenter, 0.42f) : playerPos)
                    : Vector3.Lerp(primaryCenter, playerPos, 0.48f);
                target.y = Mathf.Clamp(Mathf.Min(target.y, 1.4f), 0.35f, 1.8f);

                float elevY = Mathf.Clamp(frameBounds.max.y + 6.0f + radius * 0.75f, 7.2f, 12.6f);
                float latDist = Mathf.Clamp(4.4f + width * 0.55f, 4.2f, 7.4f);
                float backDist = Mathf.Clamp(6.0f + radius * 0.95f, 6.2f, 10.8f);

                // 1. Rear-elevated 3/4 overhead police evidence view (open side)
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x + openSide * latDist, elevY, target.z - backDist),
                    target, fov, -openSide * settings.aftermathTiltAngle, corridor, 6.2f);
                // 2. Front-elevated 3/4 overhead view
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x + openSide * latDist, elevY, target.z + backDist * 0.92f),
                    target, fov, openSide * settings.aftermathTiltAngle, corridor, 6.2f);
                // 3. Opposite rear-elevated 3/4
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(target.x - openSide * latDist, elevY + 0.6f, target.z - backDist),
                    target, fov, openSide * settings.aftermathTiltAngle, corridor, 6.2f);
                // 4. Higher steep crime-scene overview over highway centerline
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(Mathf.Clamp(target.x + openSide * 2.4f, -5.2f, 5.2f), elevY + 2.4f, target.z - backDist * 0.72f),
                    target, fov + 2f, 0f, corridor, 7.5f);
                // 5. High centered overhead fallback (always clear of buildings and vehicles)
                candidatePoses[count++] = BuildClampedPose(
                    new Vector3(Mathf.Clamp(target.x, -4.0f, 4.0f), elevY + 3.2f, target.z - 5.2f),
                    target, fov + 2f, 0f, corridor, 8.2f);
            }

            for (int i=0; i<count; i++)
                Fit(ref candidatePoses[i], frameBounds, activeWidth/(float)Mathf.Max(1,activeHeight), corridor);
            return SelectUnobstructedPose(candidatePoses, count, hasVehicle ? ctx.FocusVehicle : null,
                hasMissedTarget ? ctx.MissedVehicle : null, ctx.Player);
        }

        private static readonly HumanBodyBones[] framingBones = {
            HumanBodyBones.Head, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand };

        // Fit in rolled camera space, leaving an inset for the printed photo frame.
        private static void Fit(ref CameraPose shot, Bounds bounds, float aspect, float corridor)
        {
            shot.Target = bounds.center;
            Vector3 away = shot.Position-shot.Target;
            if (away.sqrMagnitude < .01f) away = Vector3.back;
            away.Normalize();
            float tan = Mathf.Tan(shot.Fov*Mathf.Deg2Rad*.5f)*.86f;
            for (int pass=0; pass<4; pass++)
            {
                if (Mathf.Abs(away.y) > .998f) away = (away+Vector3.back*.12f).normalized;
                var inverse = Quaternion.Inverse(Quaternion.LookRotation(-away)*Quaternion.Euler(0,0,shot.RollDegrees));
                float distance = 1.2f;
                for (int i=0; i<8; i++)
                {
                    var e = bounds.extents;
                    var p = inverse * new Vector3((i&1)==0 ? e.x:-e.x, (i&2)==0 ? e.y:-e.y, (i&4)==0 ? e.z:-e.z);
                    distance = Mathf.Max(distance, Mathf.Max(Mathf.Abs(p.x)/aspect, Mathf.Abs(p.y))/tan-p.z);
                }
                var pos = shot.Target + away*distance;
                shot.Position = new Vector3(Mathf.Clamp(pos.x,-corridor,corridor), Mathf.Max(.65f,pos.y),pos.z);
                if (shot.Position == pos) break;
                away = (shot.Position-shot.Target).normalized;
                if (pass == 2) away = new Vector3(0,.72f,away.z < 0 ? -.69f : .69f).normalized;
            }
        }

        private static CameraPose BuildClampedPose(Vector3 pos, Vector3 target, float fov, float roll, float corridorHalfWidth, float minY)
        {
            pos.x = Mathf.Clamp(pos.x, -corridorHalfWidth, corridorHalfWidth);
            pos.y = Mathf.Max(pos.y, minY);

            // Prevent degenerate distance if clamping brought camera too close to target
            Vector3 offset = pos - target;
            if (offset.sqrMagnitude < 3.4f * 3.4f)
            {
                Vector3 dir = offset.sqrMagnitude > 0.01f ? offset.normalized : new Vector3(0f, 0.45f, -0.89f);
                pos = target + dir * 3.8f;
                pos.x = Mathf.Clamp(pos.x, -corridorHalfWidth, corridorHalfWidth);
                pos.y = Mathf.Max(pos.y, minY);
            }

            return new CameraPose
            {
                Position = pos,
                Target = target,
                Fov = fov,
                RollDegrees = roll
            };
        }

        private CameraPose SelectUnobstructedPose(
            CameraPose[] poses,
            int count,
            BaseVehicle focusVehicle,
            BaseVehicle missedVehicle,
            PlayerController player)
        {
            for (int i = 0; i < count; i++)
            {
                if (IsPoseClear(poses[i], focusVehicle, missedVehicle, player))
                {
                    return poses[i];
                }
            }
            return poses[Mathf.Max(0, count - 1)];
        }

        private bool IsPoseClear(in CameraPose pose, BaseVehicle focusVehicle, BaseVehicle missedVehicle, PlayerController player)
        {
            // 1. Ensure camera position itself is not inside any collider (vehicles, hazards, roadblocks)
            int overlaps = Physics.OverlapSphereNonAlloc(pose.Position, 0.72f, overlapHits, ~ExcludedLayersMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps; i++)
            {
                Collider c = overlapHits[i];
                if (c == null) continue;
                if (IsGroundCollider(c)) continue;
                return false;
            }

            // 2. Ensure clear line of sight from subject back to camera (ignoring focus subject itself)
            Vector3 from = pose.Target;
            Vector3 delta = pose.Position - from;
            float dist = delta.magnitude;
            if (dist < 1.2f) return false;

            int hits = Physics.SphereCastNonAlloc(
                from,
                0.36f,
                delta / dist,
                castHits,
                Mathf.Max(0.1f, dist - 0.55f),
                ~ExcludedLayersMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits; i++)
            {
                Collider c = castHits[i].collider;
                if (c == null) continue;
                if (IsGroundCollider(c)) continue;
                if (focusVehicle != null && c.transform.IsChildOf(focusVehicle.transform)) continue;
                if (missedVehicle != null && c.transform.IsChildOf(missedVehicle.transform)) continue;
                if (player != null && c.transform.IsChildOf(player.transform)) continue;

                // Something else (another traffic vehicle / roadblock / prop) blocks our shot
                if (castHits[i].distance > 0.6f)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsGroundCollider(Collider c)
        {
            if (c == null) return false;
            string n = c.name;
            if (n.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            // Wide flat horizontal colliders are road slabs
            Bounds b = c.bounds;
            return b.size.y < 0.65f && b.size.x > 10f && b.size.z > 10f;
        }

        private bool EnsureCameraReady(Camera mainCam)
        {
            if (captureCamera != null) return true;

            cameraHost = new GameObject("CrashPhoto_CaptureCamera");
            cameraHost.hideFlags = HideFlags.HideAndDontSave;
            captureCamera = cameraHost.AddComponent<Camera>();
            captureCamera.enabled = false;
            captureCamera.allowHDR = false;
            captureCamera.allowMSAA = false;
            captureCamera.allowDynamicResolution = false;
            captureCamera.stereoTargetEye = StereoTargetEyeMask.None;
            captureCamera.depth = mainCam.depth - 10f;

            // Ensure no AudioListener is ever attached to the capture camera
            var listener = cameraHost.GetComponent<AudioListener>();
            if (listener != null) Object.Destroy(listener);

            // Configure URP additional camera data for lightweight mobile snapshot rendering
            var urpData = cameraHost.GetComponent<UniversalAdditionalCameraData>();
            if (urpData == null) urpData = cameraHost.AddComponent<UniversalAdditionalCameraData>();
            if (urpData != null)
            {
                urpData.renderType = CameraRenderType.Base;
                urpData.renderPostProcessing = false;
                urpData.antialiasing = AntialiasingMode.None;
                urpData.renderShadows = false;
                urpData.requiresColorOption = CameraOverrideOption.Off;
                urpData.requiresDepthOption = CameraOverrideOption.Off;
                urpData.stopNaN = false;
            }

            return captureCamera != null;
        }

        private void SyncCameraEnvironment(Camera mainCam)
        {
            captureCamera.clearFlags = mainCam.clearFlags;
            captureCamera.backgroundColor = mainCam.backgroundColor;
            captureCamera.nearClipPlane = 0.25f;
            captureCamera.farClipPlane = Mathf.Min(Mathf.Max(mainCam.farClipPlane, 120f), 190f);
            captureCamera.cullingMask = mainCam.cullingMask & ~ExcludedLayersMask;
        }

        private RenderTexture EnsureSlotRenderTexture(int slotIndex, in CrashPhotoCaptureSettings settings)
        {
            bool useLowRes = settings.forceLowQualityFallback ||
                (SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize < settings.lowMemoryThresholdMb);

            int targetW = Mathf.Clamp(useLowRes ? settings.fallbackWidth : settings.photoWidth, 240, 1080);
            int targetH = Mathf.Clamp(useLowRes ? settings.fallbackHeight : settings.photoHeight, 300, 1350);

            if (activeWidth != targetW || activeHeight != targetH)
            {
                ReleasePhotos();
                activeWidth = targetW;
                activeHeight = targetH;
            }

            RenderTexture existing = shots[slotIndex].Texture;
            if (existing != null && existing.width == activeWidth && existing.height == activeHeight)
            {
                if (!existing.IsCreated() && !existing.Create())
                {
                    ReleaseSlot(slotIndex);
                }
                else
                {
                    return existing;
                }
            }

            RenderTexture created = AllocateRenderTexture(slotIndex, activeWidth, activeHeight, settings.preferCompactRgb565);
            if (created == null && !useLowRes)
            {
                // Graceful lower-resolution fallback if full 720x900 allocation fails on constrained GPU
                activeWidth = Mathf.Clamp(settings.fallbackWidth, 240, 720);
                activeHeight = Mathf.Clamp(settings.fallbackHeight, 300, 900);
                created = AllocateRenderTexture(slotIndex, activeWidth, activeHeight, settings.preferCompactRgb565);
            }

            if (created == null)
            {
                disabledByMemoryOrError = true;
                return null;
            }

            shots[slotIndex].Texture = created;
            return created;
        }

        private static RenderTexture AllocateRenderTexture(int slotIndex, int width, int height, bool preferRgb565)
        {
            RenderTextureFormat preferred = preferRgb565 && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB565)
                ? RenderTextureFormat.RGB565
                : RenderTextureFormat.ARGB32;

            RenderTexture rt = TryCreateRT(slotIndex, width, height, preferred);
            if (rt != null) return rt;

            if (preferred != RenderTextureFormat.ARGB32)
            {
                return TryCreateRT(slotIndex, width, height, RenderTextureFormat.ARGB32);
            }
            return null;
        }

        private static RenderTexture TryCreateRT(int slotIndex, int width, int height, RenderTextureFormat format)
        {
            var rt = new RenderTexture(width, height, 16, format)
            {
                name = $"CrashPhoto_{slotIndex + 1:00}",
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (rt.Create()) return rt;

            rt.Release();
            Object.Destroy(rt);
            return null;
        }

        public void InvalidateRunShots()
        {
            for (int i = 0; i < MaxPhotos; i++)
            {
                shots[i].IsValid = false;
                shots[i].CapturedUnscaledTime = 0f;
            }
        }

        public void ReleasePhotos()
        {
            if (captureCamera != null) captureCamera.targetTexture = null;
            for (int i = 0; i < MaxPhotos; i++)
            {
                ReleaseSlot(i);
            }
            activeWidth = 0;
            activeHeight = 0;
        }

        private void ReleaseSlot(int index)
        {
            CrashPhotoShot shot = shots[index];
            shot.IsValid = false;
            shot.CapturedUnscaledTime = 0f;
            if (shot.Texture != null)
            {
                shot.Texture.Release();
                Object.Destroy(shot.Texture);
                shot.Texture = null;
            }
        }

        public void DisableForLowMemory()
        {
            disabledByMemoryOrError = true;
            ReleasePhotos();
            DestroyCamera();
        }

        private void DestroyCamera()
        {
            if (captureCamera != null)
            {
                captureCamera.targetTexture = null;
                captureCamera = null;
            }
            if (cameraHost != null)
            {
                Object.Destroy(cameraHost);
                cameraHost = null;
            }
        }

        public void Dispose()
        {
            ReleasePhotos();
            DestroyCamera();
        }
    }
}
