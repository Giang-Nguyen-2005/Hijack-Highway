using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Mechanics
{
    [DefaultExecutionOrder(80)]
    public class TargetIndicatorVisual : MonoBehaviour
    {
        [SerializeField] private PlayerController playerController;
        [SerializeField] private Color cream = new Color32(255, 247, 214, 255);
        [SerializeField] private Color mint = new Color32(75, 255, 184, 255);
        [SerializeField] private Color gold = new Color32(255, 178, 43, 255);
        [SerializeField] private Color inkColor = new Color32(16, 49, 63, 222);
        [SerializeField, Range(0.08f, 0.32f)] private float stroke = 0.17f;
        [SerializeField, Range(0.15f, 0.55f)] private float lockPadding = 0.23f;
        [SerializeField, Range(0.6f, 1.5f)] private float landingSize = 1f;

        public BaseVehicle CurrentTargetVehicle { get; private set; }

        private const float Tau = 2f * Mathf.PI;
        private const float PuffDuration = 0.25f;
        private const float ImpactDuration = 0.42f;
        private const int Samples = 36;
        private readonly Vector3[] path = new Vector3[Samples];
        private readonly float[] times = new float[Samples];
        private int head, count;
        private float jumpAge = 2f, lockAge, impactAge = 2f;
        private Vector3 takeoff, right, up;
        private CatchFeedback landing;
        private CatchInk ink;
        private Camera view;
        private Transform hips;

        private Vector3 WindAnchor => hips != null ? hips.position :
            playerController.transform.position + Vector3.up * 0.75f;

        private void Awake()
        {
            var shader = Resources.Load<Shader>("VFX/CatchInk");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogError("Missing or unsupported CatchInk shader.", this);
                enabled = false;
                return;
            }
            ink = new CatchInk(transform, shader);
        }

        private void OnEnable()
        {
            PlayerController.OnPlayerJumpedGlobal += Launch;
            PlayerController.OnCatchLanded += Land;
        }

        private void Start()
        {
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            view = Camera.main;
        }

        private void OnDisable()
        {
            PlayerController.OnPlayerJumpedGlobal -= Launch;
            PlayerController.OnCatchLanded -= Land;
            CurrentTargetVehicle = null;
            jumpAge = impactAge = 2f;
            count = 0;
            ink?.Hide();
        }

        private void OnDestroy() => ink?.Dispose();

        private void Launch()
        {
            if (playerController == null) return;
            takeoff = playerController.transform.position;
            jumpAge = 0f;
            impactAge = 2f;
            lockAge = 0f;
            count = 0;
            // The jump animation lifts the skeleton well above the gameplay root.
            if (hips == null)
            {
                var animator = playerController.GetComponentInChildren<Animator>();
                if (animator != null && animator.isHuman) hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                if (hips == null)
                {
                    var skin = playerController.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (skin != null) hips = skin.rootBone;
                }
            }
            Sample(WindAnchor);
        }

        private void Land(CatchFeedback result)
        {
            landing = result;
            impactAge = 0f;
            jumpAge = 2f;
            CurrentTargetVehicle = null;
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f && (GameSessionManager.Instance == null || !GameSessionManager.Instance.IsImpactFrozen)) return;
            if (playerController == null)
            {
                ink.Hide();
                playerController = FindFirstObjectByType<PlayerController>();
                return;
            }

            var jump = playerController.CurrentState as SlowMoJumpingState;
            var vehicle = landing.Vehicle;
            bool impacting = impactAge < ImpactDuration && vehicle != null && vehicle.IsPlayerHijacked
                && playerController.CurrentVehicle == vehicle && playerController.CurrentState == playerController.RidingState;
            if (jump == null) CurrentTargetVehicle = null;
            var traffic = playerController.Traffic;
            var marked = traffic != null ? traffic.MarkedRide : null;
            var score = ScoreManager.Instance;
            float recordZ = score != null ? score.DistanceOriginZ + score.PreviousBest : 0f;
            float gap = recordZ - playerController.transform.position.z;
            bool showBest = score != null && score.PreviousBest > 0 && gap > -6f && gap < 65f &&
                GameSessionManager.Instance?.CurrentState == SessionState.Playing &&
                HijackHighway.Gameplay.Environment.HighwayActionDirector.Instance?.ShowingTurn != true;
            if (!showBest && jump == null && !impacting && marked == null) { impactAge = 2f; ink.Hide(); return; }

            if (view == null) view = Camera.main;
            right = view != null ? view.transform.right : Vector3.right;
            up = view != null ? view.transform.up : Vector3.up;
            Vector3 player = playerController.transform.position;
            ink.Begin(player);
            if (showBest) DrawBestLine(recordZ);
            if (marked != null) DrawReward(marked.RoofPivot.position,traffic.OfferKind);
            if (jump != null)
            {
                if (jump.CurrentCatchCandidate != CurrentTargetVehicle) lockAge = 0f;
                CurrentTargetVehicle = jump.CurrentCatchCandidate;
                // The swing draws a real rope and poles (GrappleRig). Show where a free fall would land.
                if (jump.IsSwinging)
                {
                    // Only the final drop shows the ring, so a hook press is never mistaken for a landing.
                    if (jump.FinalDrop)
                        DrawAim(jump);
                }
                else if (jump.IsSkyfangFlight)
                {
                    // Show the landing ring while swooping to aim a Plunge or gliding to the final catch.
                    if (jump.IsSkyfangSwoop || jump.IsSkyfangFinalDrop)
                        DrawAim(jump);
                }
                else if (!jump.IsRush && !jump.IsSwinging) DrawAim(jump);
                if (jumpAge < PuffDuration) DrawLaunch(jumpAge / PuffDuration);
                Sample(WindAnchor);
                DrawWind(jump);
                if ((jump.HasWings && !jump.IsSkyfangFlight) || jump.FinalDrop) DrawWings(jump);
                jumpAge += Time.unscaledDeltaTime;
                lockAge += Time.unscaledDeltaTime;
            }
            else if (impacting)
            {
                DrawImpact(vehicle.RiderPosition, impactAge / ImpactDuration);
                impactAge += Time.unscaledDeltaTime;
            }
            ink.Flush();
        }

        private static Color Fade(Color color, float opacity)
        {
            color.a *= Mathf.Clamp01(opacity);
            return color;
        }

        private void DrawBestLine(float z)
        {
            Vector3 origin = new Vector3(0,.095f,z);
            for (int i = 0; i < 16; i++)
            {
                Vector3 p = origin + Vector3.right * ((i - 7.5f) * .95f);
                ink.Pair(p - Vector3.right*.46f, Vector3.forward*.18f, i%2 == 0 ? gold : cream, true);
                ink.Pair(p + Vector3.right*.46f, Vector3.forward*.18f, i%2 == 0 ? gold : cream, false);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 p = origin + Vector3.right*(7.55f*side) + Vector3.up*1.4f;
                ink.Stamp(p,right*.86f,up*.86f,inkColor,true);
                ink.Stamp(p,right*.68f,up*.68f,gold,true);
            }
        }

        private static readonly Color GrappleTint = new Color(.55f,1f,.3f);

        // A rope strip facing the camera, sagging while slack.
        private void DrawReward(Vector3 roof,int kind)
        {
            bool rush = kind == 2;
            var center = roof + Vector3.up*(1.55f+.15f*Mathf.Sin(Time.time*5f));
            Color tint = rush ? new Color(1f,.78f,.08f) : kind == 3 ? GrappleTint : new Color(.15f,.9f,1f);
            // The 3D marker model replaces the flat hook icon when the art is in.
            if (kind == 3 && HijackHighway.Gameplay.Player.GrappleRig.HasMarkerModel)
            {
                ink.Arc(new Vector3(roof.x,.1f,roof.z),2.25f,0,Tau,.11f,tint,48);
                return;
            }
            ink.Stamp(center,right*.97f,up*.97f,new Color(.025f,.07f,.16f,.92f),true);
            if (kind == 3)
            {
                // Hook: a shaft, then a curl to the right ending in a barb.
                ink.Pair(center+up*.6f,right*.09f,tint,true);
                ink.Pair(center-up*.25f,right*.09f,tint,false);
                Vector3 bend = center-up*.25f+right*.28f;
                for (int k=0;k<=7;k++)
                {
                    float a = Mathf.PI*k/7f;
                    Vector3 radial = -right*Mathf.Cos(a)-up*Mathf.Sin(a);
                    ink.Pair(bend+radial*.28f,radial*.09f,tint,k==0);
                }
                ink.Pair(center+right*.56f-up*.25f,right*.09f,tint,true);
                ink.Pair(center+right*.4f-up*.02f,right*.04f,tint,false);
            }
            else if (rush)
            {
                ink.Pair(center+up*.75f+right*.24f,right*.22f,tint,true);
                ink.Pair(center-up*.07f-right*.22f,right*.24f,tint,false);
                ink.Pair(center+up*.07f+right*.20f,right*.23f,tint,true);
                ink.Pair(center-up*.76f-right*.24f,right*.02f,tint,false);
            }
            else
            {
                for(int side=-1;side<=1;side+=2)
                {
                    ink.Pair(center-up*.15f,up*.18f,Color.white,true);
                    ink.Pair(center+right*(side*.52f),up*.28f,tint,false);
                    ink.Pair(center+right*(side*1.15f)+up*.43f,up*.04f,tint,false);
                }
            }
            ink.Arc(new Vector3(roof.x,.1f,roof.z),2.25f,0,Tau,.11f,tint,48);
        }

        private void DrawAim(SlowMoJumpingState jump)
        {
            bool ready = CurrentTargetVehicle != null;
            float dive = jump.DiveProgress;
            Color paint = ready ? (jump.PerfectWindow ? gold : mint) : cream;
            Vector3 center = jump.LandingRingCenter;
            if (jump.IsDivingToTarget && ready)
            {
                Vector3 roof = CurrentTargetVehicle.RoofPivot.position;
                center = new Vector3(roof.x, center.y, roof.z);
            }
            float r = jump.LandingRingRadius * (1f - 0.63f * dive);
            float visibility = 1f - dive;
            float spin = 0.18f * Mathf.Sin(jumpAge * 3f) + 0.7f * dive;
            // Keep the gameplay boundary stationary. Only the ink moves along it.
            ink.Arc(center, r, 0f, Tau, stroke * 1.25f, Fade(inkColor, 0.58f * visibility), 80);
            for (int i = 0; i < 8; i++)
            {
                float a = spin + i * Tau / 8f;
                float width = stroke * (ready ? 1.08f : 0.9f);
                ink.Arc(center, r, a, 0.665f, width, Fade(paint, visibility), 10, 0.45f);
                var dir = CatchInk.Radial(a - 0.06f);
                ink.Stamp(center + r * dir, dir * 0.10f, Vector3.Cross(dir, Vector3.up) * 0.10f,
                    Fade(cream, visibility));
            }
            if (!ready) return;

            Bounds bounds = CurrentTargetVehicle.GetApproximateWorldBounds();
            Vector3 pivot = bounds.center;
            pivot.y = Mathf.Max(CurrentTargetVehicle.RoofPivot.position.y, bounds.max.y) + 0.12f;
            if (dive <= 0f && CurrentTargetVehicle != playerController.Traffic?.MarkedRide)
            {
                var tip = pivot + up * (.55f + .09f * Mathf.Sin(lockAge*12f));
                for (int side=-1; side<=1; side+=2)
                {
                    ink.Pair(tip, up*.15f, paint, true);
                    ink.Pair(tip + up*.37f + right*(side*.52f), up*.12f, paint, false);
                }
            }
            float snap = Mathf.Clamp01(lockAge / 0.12f);
            float ease = (1f - snap) * (1f - snap);
            float pad = lockPadding + 0.49f * ease - 0.105f * Mathf.Sin(snap * Mathf.PI);
            float x = (bounds.extents.x + pad) * (1f - 0.54f * dive);
            float z = (bounds.extents.z + pad) * (1f - 0.54f * dive);
            float arm = Mathf.Min(Mathf.Min(x, z), 1.3f) * 0.68f;
            Color edge = Color.Lerp(paint, Color.white, Mathf.Max(ease, dive));
            for (int i = 0; i < 4; i++)
            {
                var outer = new Vector3((i & 1) == 0 ? x : -x, 0f, (i & 2) == 0 ? z : -z);
                ink.Corner(pivot, outer, arm, stroke * 2.25f, inkColor);
                ink.Corner(pivot, outer, arm, stroke * 1.49f, edge);
                ink.Corner(pivot, outer, arm * 0.55f, stroke * 0.52f, Fade(Color.white, 0.90f));
            }
        }

        private void Sample(Vector3 p)
        {
            head = (head + 1) % Samples;
            path[head] = p;
            times[head] = jumpAge;
            count = Mathf.Min(Samples, count + 1);
        }

        // Fold both fabric panels back toward the hips as the dive begins.
        private void DrawWings(SlowMoJumpingState jump)
        {
            float spread = Mathf.SmoothStep(0,1,jump.GlideSeconds/.19f) *
                (1f - Mathf.SmoothStep(0,1,jump.DiveProgress*1.7f));
            if (spread < .025f) return;
            Transform rider = playerController.transform;
            Vector3 across = rider.right;
            Vector3 along = rider.up;
            Vector3 spine = WindAnchor - rider.forward*.11f + along*.18f;
            Color navy = new Color(.04f,.16f,.32f);
            Color aqua = new Color(.04f,.85f,1f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 span = across * (side * spread);
                Vector3 tip = spine + span*1.24f + along*(.36f + .035f*Mathf.Sin(jumpAge*13f));
                Vector3 mid = spine + span*.63f + along*.06f - rider.forward*.12f;
                ink.Pair(spine + span*.09f, along*.52f, navy, true);
                ink.Pair(mid, along*.38f, new Color(.03f,.47f,.86f), false);
                ink.Pair(tip, along*.055f, aqua, false);
                ink.Pair(spine+span*.12f+along*.46f,along*.052f,cream,true);
                ink.Pair(mid+along*.34f,along*.052f,aqua,false);
                ink.Pair(tip,along*.035f,cream,false);
                ink.Pair(tip,across*.04f,aqua,true);
                ink.Pair(tip-Vector3.forward*1.9f,across*.008f,Fade(aqua,0),false);
            }
        }

        private void DrawWind(SlowMoJumpingState jump)
        {
            if (count < 2) return;
            float dive = jump.DiveProgress;
            float life = jump.IsDivingToTarget ? 0.13f : 0.18f;
            // A quadratic through recent hip positions smooths the glide-to-dive turn.
            // Interpolate the very end so a slow frame never cuts a wide strip short.
            Vector3 start = path[head], middle = start, end = start;
            float age = 0f;
            for (int i = 1; i < count && age < life; i++)
            {
                int j = (head - i + Samples) % Samples;
                float next = jumpAge - times[j];
                if (next <= age) continue;
                if (age < life * 0.5f)
                    middle = Vector3.Lerp(end, path[j], (life * 0.5f - age) / (next - age));
                end = Vector3.Lerp(end, path[j], (life - age) / (next - age));
                age = next;
            }
            Vector3 delta = start - end;
            float dx = Vector3.Dot(delta, right), dy = Vector3.Dot(delta, up);
            float length = Mathf.Sqrt(dx * dx + dy * dy);
            if (length < 0.18f) return;
            Vector3 normal = (right * dy - up * dx) / length;
            Vector3 control = Vector3.Lerp((start + end) * 0.5f, middle, 0.80f);
            float power = Mathf.Clamp01(length / 1.35f);
            Color edge = Color.Lerp(cream, mint, 0.88f * dive);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int layer = 0; layer < 2; layer++)
                {
                    for (int i = 0; i <= 12; i++)
                    {
                        float t = i / 12f;
                        float u = 1f - t;
                        Vector3 p = u * u * start + 2f * u * t * control + t * t * end;
                        p += normal * (side * (0.46f + 0.31f * t + 0.21f * Mathf.Sin(t * Mathf.PI)));
                        float width = (0.09f + 0.065f * dive) * (1f - t * t) * power;
                        float fade = Mathf.Min(1f, t * 9f) * (1f - t * t);
                        ink.Pair(p, normal * (width * (layer == 0 ? 1f : 0.38f)),
                            Fade(layer == 0 ? edge : Color.white, fade * 0.85f), i == 0);
                    }
                }
            }
        }

        private void DrawLaunch(float t)
        {
            float spread = 1f - Mathf.Pow(1f - t, 3f);
            for (int i = 0; i < 8; i++)
            {
                float side = (i & 1) == 0 ? -1f : 1f;
                float layer = i / 7f;
                var p = takeoff + right * (side * (0.34f + spread * (0.68f + layer * 1.18f)))
                    + up * (0.13f + t * (0.68f - layer * 0.55f) + Mathf.Sin(i * 2.3f) * 0.11f);
                float size = (0.31f - layer * 0.17f) * (1f - t * t);
                ink.Stamp(p, right * size * 1.31f, up * size, Fade(cream, 0.85f * (1f - t)));
            }
        }

        private void DrawContact(Vector3 center, Color accent, float size, float t)
        {
            // Tapered ink strokes in the camera plane, with an open centre for the rider.
            float u = Mathf.Clamp01(t / 0.36f);
            if (u >= 1f) return;
            float spread = 1f - (1f - u) * (1f - u);
            for (int i = 0; i < 10; i++)
            {
                float a = (i + 0.12f) * Tau / 10f;
                float x = Mathf.Cos(a), y = Mathf.Sin(a);
                Vector3 dir = right * x + up * (0.72f * y);
                Vector3 tangent = (up * x - right * y) * (size * 0.16f * (1f - u));
                float length = (i % 2 == 0 ? 1.42f : 0.82f) * size;
                Vector3 start = center + dir * (size * (0.85f + spread * 1.24f));
                Vector3 tip = start + dir * length * (0.59f + 0.41f * spread);
                ink.Pair(start, tangent * 0.32f, accent, true);
                ink.Pair(Vector3.Lerp(start, tip, 0.24f), tangent, Color.white, false);
                ink.Pair(tip, Vector3.zero, Fade(accent, 1f - u), false);
            }
        }

        private void DrawTyreDust(float t)
        {
            Bounds b = landing.Vehicle.GetApproximateWorldBounds();
            float u = Mathf.Clamp01(t / 0.87f);
            if (u >= 1f) return;
            float spread = 1f - (1f - u) * (1f - u);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 wheel = new Vector3(b.center.x + side * b.extents.x,
                    Mathf.Max(0.1f, b.min.y + 0.13f), b.center.z - b.extents.z * 0.58f);
                for (int i = 0; i < 5; i++)
                {
                    float k = i * 0.25f;
                    Vector3 p = wheel + Vector3.right * side * (0.09f + spread * (0.62f + k * 0.93f))
                        + Vector3.up * (0.12f + u * (0.25f + k * 0.36f))
                        - Vector3.forward * (u * (1.4f + k * 2.4f));
                    float r = (0.38f - k * 0.17f) * (0.52f + spread) * (1f - u * u);
                    ink.Stamp(p, right * r * 1.16f, up * r, Fade(cream, (1f - u) * 0.81f));
                    ink.Stamp(p + up * r * 0.39f, right * r * 0.75f, up * r * 0.57f,
                        Fade(Color.white, (1f - u) * 0.72f));
                }
            }
        }

        private void DrawImpact(Vector3 roof, float t)
        {
            float force = landing.Strength;
            bool redline = landing.Grade == CatchGrade.Redline;
            Color accent = redline || landing.Perfect ? gold : landing.Grade == CatchGrade.Sweet ? mint : cream;
            Vector3 center = roof + Vector3.up * 0.13f;
            float spread = 1f - Mathf.Pow(1f - t, 3f);
            float size = landingSize * (1.09f + force * 0.32f);
            if (landing.Vehicle.IsGoldenRide) accent = gold;
            float blast = landing.Vehicle.LandingRadius;
            if (blast > 0f)
            {
                var ground = new Vector3(roof.x,.12f,roof.z);
                ink.Arc(ground, blast*spread, 0,Tau,.30f*(1f-t),Fade(gold,1f-t),56);
            }
            DrawTyreDust(t);
            DrawContact(center, accent, size, t);
            float radius = (0.56f + 1.78f * spread) * size;
            float opacity = Mathf.Clamp01(1f - t * 1.65f);
            if (opacity > 0f)
            {
                ink.Arc(center, radius, 0f, Tau, 0.43f * opacity, Fade(accent, opacity * 0.78f), 64);
                for (int i = 0; i < 5; i++)
                    ink.Arc(center, radius, i * Tau / 5f + t, 1.03f, 0.23f * opacity,
                        Fade(Color.white, opacity), 12, 0.9f);
            }

            int sparks = 4 + Mathf.RoundToInt(6f * force) + Mathf.Clamp(landing.Combo - 1, 0, 5);
            for (int i = 0; i < sparks; i++)
            {
                float a = (i + 0.35f) * Tau / sparks;
                float speed = 0.8f + (i % 3) * 0.12f;
                Vector3 dir = CatchInk.Radial(a);
                Vector3 p = center + dir * (size * (0.55f + spread * 1.62f * speed))
                    + Vector3.up * (0.18f + (0.55f + force) * Mathf.Sin(t * Mathf.PI) * speed);
                float s = (0.265f + 0.17f * force) * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.68f));
                if (redline && i == 0) s *= 1.8f;
                if (i % 2 == 0)
                {
                    ink.Stamp(p, right * s, up * (1.28f * s), accent, true);
                    ink.Stamp(p, right * (s * 0.52f), up * (s * 0.73f), Color.white, true);
                }
                else
                {
                    var tangent = Vector3.Cross(dir, Vector3.up) * s;
                    ink.Pair(p - dir * s, tangent * 0.27f, accent, true);
                    ink.Pair(p + dir * s * 1.67f, tangent * 0.10f, cream, false);
                }
            }
        }
    }
}
