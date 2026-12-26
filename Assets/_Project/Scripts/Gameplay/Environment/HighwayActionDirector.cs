using System;
using System.Collections;
using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Environment
{
    /// <summary>
    /// High-Tension Highway Event Director:
    /// 1. RED WARNING RUSH LANE: Flashes a crimson danger lane strip ahead for 1.5s, then fires a blazing oncoming
    ///    rush car down that lane! Dodging it closely awards DEATH DODGE! +15 Coins & Fever charge!
    /// 2. HIGHWAY CURVE EVENTS: Announces "SHARP CURVE LEFT / RIGHT!" with flashing roadside chevron barriers,
    ///    smooth camera banking, and gentle centrifugal drift so the player actively counter-steers around bends!
    /// </summary>
    public partial class HighwayActionDirector : MonoBehaviour
    {
        public static HighwayActionDirector Instance { get; private set; }
        public static event Action<string, Color> OnActionBannerGlobal;
        public static event Action<int> OnDeathDodgeRewardGlobal;

        private PlayerController playerController;
        private GameObject redLaneStripObj;
        private Material warningLineMaterial;
        private readonly LineRenderer[] warningBorderLines = new LineRenderer[2];

        private float nextRushTimer = 14.0f;
        private float nextCurveTimer = 19.0f;
        private bool isEventRunning;

        // Curve state
        private float activeCurveDir; // -1 = Curve Left, +1 = Curve Right, 0 = Straight
        private float activeCurveTimer;

        private void Awake()
        {
            Instance = this;
            BuildRedWarningStrip();
        }

        private void Start()
        {
            PrepareFeatures();
            playerController = FindFirstObjectByType<PlayerController>();
        }

        private void Update()
        {
            // Someone new meets the closing event of the first map too, but none of the small ones.
            bool events = !ScoreManager.IntroRoute || feature != Feature.None || FinaleNear;
            if ((events && TickFeature()) || TickBlock()) return;
            if (ScoreManager.IntroRoute)
            {
                if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
                return;
            }
            if (BaseVehicle.GlobalSpeedScale <= 0.05f) return;

            if (playerController == null)
            {
                playerController = FindFirstObjectByType<PlayerController>();
                if (playerController == null) return;
            }

            // 1. Handle active Highway Curve banking & centrifugal drift
            if (activeCurveTimer > 0f)
            {
                activeCurveTimer -= Time.deltaTime;
                BaseVehicle car = playerController.CurrentVehicle;
                if (car != null && car.IsPlayerHijacked)
                {
                    // Gentle outward centrifugal push (easy to counter-steer with one thumb!)
                    car.ApplyCurveCentrifugalDrift(-activeCurveDir * 2.35f);
                }

                if (HijackHighway.Gameplay.Mechanics.CameraController.Instance != null)
                {
                    HijackHighway.Gameplay.Mechanics.CameraController.Instance.SetCurveBankDirection(activeCurveDir);
                }

                if (activeCurveTimer <= 0f)
                {
                    activeCurveDir = 0f;
                    if (HijackHighway.Gameplay.Mechanics.CameraController.Instance != null)
                    {
                        HijackHighway.Gameplay.Mechanics.CameraController.Instance.SetCurveBankDirection(0f);
                    }
                }
            }

            if (isEventRunning || FinaleNear) return;

            float metres = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentDistanceScore : 0f;
            AnnounceEasyStretch(metres);
            bool easy = DifficultyCurve.Breather(metres) > 0f;
            if (metres >= 300f && activeCurveTimer <= 0f && !easy)
            {
                nextRushTimer -= Time.deltaTime;
                if (nextRushTimer <= 0f)
                {
                    // Rushes come more often past 1000 m: 14-20 s down to about 10-14 s.
                    nextRushTimer = UnityEngine.Random.Range(14.0f, 20.0f) * Mathf.Lerp(1f, .7f, DifficultyCurve.Late(metres));
                    StartCoroutine(RedWarningRushRoutine());
                    return;
                }
            }

            if (metres >= 200f && activeCurveTimer <= 0f)
            {
                nextCurveTimer -= Time.deltaTime;
                if (nextCurveTimer <= 0f)
                {
                    nextCurveTimer = UnityEngine.Random.Range(18.0f, 25.0f);
                    TriggerSweepingCurveEvent();
                }
            }
        }

        private int lastEasyStretch = -1;

        private void AnnounceEasyStretch(float metres)
        {
            int index = DifficultyCurve.BreatherIndex(metres);
            if (index < 0) { lastEasyStretch = -1; return; }
            if (index == lastEasyStretch || DifficultyCurve.Breather(metres) <= 0f) return;
            lastEasyStretch = index;
            OnActionBannerGlobal?.Invoke("OPEN ROAD / CATCH YOUR BREATH", new Color(.45f, 1f, .7f));
        }

        private void TriggerSweepingCurveEvent()
        {
            activeCurveDir = UnityEngine.Random.value > 0.5f ? 1f : -1f;
            activeCurveTimer = 6.5f;
            string label = activeCurveDir > 0f ? "SHARP RIGHT AHEAD" : "SHARP LEFT AHEAD";
            OnActionBannerGlobal?.Invoke(label, new Color(1f, 0.72f, 0.16f));
        }

        private IEnumerator RedWarningRushRoutine()
        {
            isEventRunning = true;

            // Pick the lane the player is currently closest to (forces active reaction!)
            float[] lanes = GameConstants.LANE_X_POSITIONS;
            float bestLane = lanes[0];
            float bestDist = float.MaxValue;
            float px = playerController.transform.position.x;
            for (int i = 0; i < lanes.Length; i++)
            {
                float d = Mathf.Abs(lanes[i] - px);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestLane = lanes[i];
                }
            }

            OnActionBannerGlobal?.Invoke("DANGER AHEAD / CHANGE LANES", new Color(1f, 0.22f, 0.22f));

            // Flash glowing red lane warning strip ahead of player for 1.55 seconds
            redLaneStripObj.SetActive(true);
            float warnDuration = 1.55f;
            float elapsed = 0f;

            while (elapsed < warnDuration && playerController != null)
            {
                elapsed += Time.deltaTime;
                redLaneStripObj.transform.position = new Vector3(bestLane, 0.08f, playerController.transform.position.z + 32f);

                float alpha = 0.35f + Mathf.Abs(Mathf.Sin(elapsed * 18f)) * 0.65f;
                Color warnCol = new Color(1f, 0.14f, 0.14f, alpha);
                for (int b = 0; b < warningBorderLines.Length; b++)
                {
                    if (warningBorderLines[b] != null)
                    {
                        warningBorderLines[b].startColor = warnCol;
                        warningBorderLines[b].endColor = warnCol;
                    }
                }
                yield return null;
            }

            redLaneStripObj.SetActive(false);

            // Launch blazing Red Rush Car oncoming down that exact lane!
            if (playerController != null)
            {
                GameObject rushCar = BuildRedRushBulletCar(new Vector3(bestLane, 0.5f, playerController.transform.position.z + 75f));
                float rushSpeed = 38.0f;
                bool awardedDodge = false;
                float life = 0f;

                while (life < 3.5f && rushCar != null && playerController != null)
                {
                    life += Time.deltaTime;
                    rushCar.transform.Translate(Vector3.back * (rushSpeed * Time.deltaTime), Space.World);

                    BaseVehicle car = playerController.CurrentVehicle;
                    if (car != null && car.IsPlayerHijacked && car.IsOperational && !car.IsRampAirborne)
                    {
                        float dx = Mathf.Abs(car.transform.position.x - rushCar.transform.position.x);
                        float dz = Mathf.Abs(car.transform.position.z - rushCar.transform.position.z);

                        if (dx < 1.55f && dz < 2.6f)
                        {
                            if (car.AbsorbImpact())
                            {
                                OnDeathDodgeRewardGlobal?.Invoke(20);
                                break;
                            }
                            else if (!car.IsInvulnerable)
                            {
                                car.Crash();
                                break;
                            }
                        }
                        else if (!awardedDodge && rushCar.transform.position.z < car.transform.position.z - 2.0f && dx < 5.5f)
                        {
                            awardedDodge = true;
                            OnDeathDodgeRewardGlobal?.Invoke(12);
                        }
                    }

                    yield return null;
                }

                if (rushCar != null) rushCar.SetActive(false);
            }

            isEventRunning = false;
        }

        private void BuildRedWarningStrip()
        {
            redLaneStripObj = new GameObject("DangerLaneWarningBorder");
            redLaneStripObj.transform.SetParent(transform, false);
            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader != null && warningLineMaterial == null) warningLineMaterial = new Material(spriteShader);

            for (int i = 0; i < 2; i++)
            {
                float sideX = (i == 0 ? -1.65f : 1.65f);
                GameObject edge = new GameObject($"WarnEdge_{i}");
                edge.transform.SetParent(redLaneStripObj.transform, false);
                LineRenderer lr = edge.AddComponent<LineRenderer>();
                if (warningLineMaterial != null) lr.sharedMaterial = warningLineMaterial;
                lr.useWorldSpace = false;
                lr.positionCount = 2;
                lr.startWidth = 0.24f;
                lr.endWidth = 0.24f;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.SetPosition(0, new Vector3(sideX, 0.1f, -35f));
                lr.SetPosition(1, new Vector3(sideX, 0.1f, 35f));
                warningBorderLines[i] = lr;
            }
            redLaneStripObj.SetActive(false);
        }

        private GameObject rushVisual;
        private GameObject BuildRedRushBulletCar(Vector3 startPos)
        {
            if (rushVisual != null)
            {
                rushVisual.transform.position = new Vector3(startPos.x, 0f, startPos.z);
                rushVisual.SetActive(true);
                return rushVisual;
            }
            GameObject root = new GameObject("OncomingRushTruck");
            root.SetActive(false);
            rushVisual = root;
            root.transform.position = new Vector3(startPos.x, 0.0f, startPos.z);

            GameObject truckPrefab = Resources.Load<GameObject>("Vehicles/Traffic/Traffic_Truck");
            if (truckPrefab == null)
            {
                MapPropLibrarySO lib = Resources.Load<MapPropLibrarySO>("Config/MapPropLibrary");
                if (lib != null) truckPrefab = lib.rushTruckPrefab;
            }

            if (truckPrefab != null)
            {
                GameObject visual = Instantiate(truckPrefab, root.transform);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                // The director moves this visual and checks impacts itself.
                foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
                    if (behaviour != null) behaviour.enabled = false;
                foreach (var rb in visual.GetComponentsInChildren<Rigidbody>(true))
                {
                    rb.isKinematic = true;
                    rb.detectCollisions = false;
                }
                foreach (var col in visual.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            root.SetActive(true);
            return root;
        }
    }
}
