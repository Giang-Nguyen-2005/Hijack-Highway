using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Player
{
    /// <summary>
    /// Bridges the animated Meshy character ("Masked Street Scout") with PlayerController FSM.
    /// Features:
    /// - Automatically hides the legacy static Player.fbx mesh and attaches Thief_Visual prefab at exact roof height
    /// - Compensates for parent scale so character height is always ~1.85m regardless of Scene transform scale
    /// - Syncs RidingState, SlowMoJumpingState, Landing, and FallingState animations cleanly
    /// - Adds subtle dynamic lean into turns when steering left/right on top of the car roof
    /// - Respects Pause (Time.timeScale == 0) while animating smoothly during Slow-Motion jumps
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerVisualAnimator : MonoBehaviour
    {
        internal static GameObject LoadSkin()
        {
            var skin = RunnerLooks.Prefab(RunnerLooks.Selected);
            return skin != null ? skin : Resources.Load<GameObject>("Characters/Thief_Visual");
        }

        private static readonly int DiveState = Animator.StringToHash("Base Layer.AirDive");
        private bool diving;

        // Gameplay clips added by GameplayMotionsSetup. Each falls back to the old behaviour when missing.
        private static readonly int WingState = Animator.StringToHash("Base Layer.Wingsuit");
        private static readonly int FlipState = Animator.StringToHash("Base Layer.RushFlip");
        private static readonly int HijackState = Animator.StringToHash("Base Layer.Hijack");
        private static readonly int GrappleFireState = Animator.StringToHash("Base Layer.GrappleFire");
        private static readonly int GrappleSwingState = Animator.StringToHash("Base Layer.GrappleSwing");
        private static readonly int GrappleLandState = Animator.StringToHash("Base Layer.GrappleLand");
        private bool swungIn, grappleLanding, glideStarted, swingFlipping;
        private float swingPitch, swingYaw;

        // Kitsune Striker swings with his own clips (KitsuneSkinSetup adds the states); null for every other look.
        internal KitsuneFoxfire Foxfire { get; private set; }
        // Skyfang Striker's ink fin wings, wave & shark VFX (SkyfangFlightFX.cs); null for every other look.
        internal SkyfangFlightFX SkyfangFX { get; private set; }
        private int skyfangMove;
        // In the order of SlowMoJumpingState.SkyfangMove; states made by RunMoves.cs from SkyfangHunt.fbx.
        private static readonly int[] HuntStates = System.Array.ConvertAll(
            System.Enum.GetNames(typeof(SlowMoJumpingState.SkyfangMove)), name => Animator.StringToHash("Base Layer." + name));
        private static readonly float[] HuntFades = { 0f, .14f, .05f, .03f, .03f, .16f, .05f, .05f, .05f };
        private static readonly int HashSwingPhase = Animator.StringToHash("SwingPhase");
        private static readonly string[] TailTricks = { "Kick", "Drill", "Ball", "Sign", "Curl" };
        private const float SwingFrom = -80f, SwingTo = 60f;      // rope angles at both ends of Kitsune_Swing
        private int tailBeat, tailPole;
        private bool tailGlide;

        private bool TailPose(string clip, float fade, float at = 0f)
        {
            int state = Animator.StringToHash("Base Layer.Kitsune_" + clip);
            if (!Has(state)) return false;
            animator.CrossFadeInFixedTime(state, fade, 0, at);
            return true;
        }

        // Tricks through the rings of the Green Hook for everybody but Kitsune (<Look>Ring.fbx, Tools/Blender/run_moves/ring.py).
        // Every Perfect release in a row shows the next one, and each look begins with another; Slip is for a missed beat.
        private static readonly int[] RingStates = System.Array.ConvertAll(
            new[] { "RingDart", "RingTwist", "RingBall", "RingKick", "RingLayout" }, name => Animator.StringToHash("Base Layer." + name));
        private static readonly int RingSlip = Animator.StringToHash("Base Layer.RingSlip");
        private const float RingCross = 9f / 30f, RingLength = 20f / 30f;    // in the clips his hips meet the ring at this time
        private int ringBeat;
        private bool ringTrick;
        private float ringClock, ringRate;

        /// Plays the trick so that its middle falls into the ring. True while it runs.
        private bool DriveRing(SlowMoJumpingState swing)
        {
            float ahead = swing.RingIn;
            if (ahead >= 0f) ahead /= Mathf.Max(.05f, Time.timeScale);       // the animator runs on real time
            if (!ringTrick)
            {
                if (!swing.FreeFlight || swing.FinalDrop || swing.SwingBeats == ringBeat || ahead < 0f || ahead > RingCross / .75f) return false;
                int combo = swing.SwingCombo;
                int state = combo > 0 ? RingStates[(combo - 1 + Mathf.Max(0, worn)) % RingStates.Length] : RingSlip;
                ringBeat = swing.SwingBeats;
                if (!Has(state)) return false;
                ringTrick = true;
                ringRate = 1f;
                ringClock = Mathf.Clamp(RingCross - 1.7f * ahead, 0f, .2f);  // a late release leaves no time for the whole wind-up
                animator.CrossFadeInFixedTime(state, .07f, 0, ringClock);
            }
            else ringClock += Time.unscaledDeltaTime * ringRate;
            if (swing.FinalDrop) ringTrick = false;                          // the glide takes over
            else if (swing.AttachedPole >= 0 && ringClock < RingCross - .05f || ringClock >= RingLength - .04f)
            {
                ringTrick = false;
                animator.CrossFadeInFixedTime(GrappleSwingState, swing.AttachedPole >= 0 ? .10f : .16f, 0, 0f);
            }
            if (!ringTrick) { animator.speed = 1f; return false; }
            // Once the next rope is thrown he hurries to the end of the trick, which reaches up for it.
            ringRate = ahead > .01f && ringClock < RingCross ? Mathf.Clamp((RingCross - ringClock) / ahead, .6f, 1.9f) :
                swing.AttachedPole >= 0 ? 1.7f : 1f;
            animator.speed = ringRate;
            return true;
        }

        private void DriveNineTails(SlowMoJumpingState swing)
        {
            int pole = swing.AttachedPole;
            if (pole >= 0) animator.SetFloat(HashSwingPhase, Mathf.InverseLerp(SwingFrom, SwingTo, swing.SwingAngle));
            if (swing.FinalDrop)
            {
                if (!tailGlide) TailPose("Glide", .18f);
                tailGlide = true;
            }
            else if (swing.Beat != tailBeat)
            {
                tailBeat = swing.Beat;
                string side = swing.NextLeft ? "_L" : "_R";
                if (!swing.BeatPerfect) TailPose("Miss" + side, .08f);
                else TailPose(TailTricks[Mathf.Clamp((swing.TailCount - 1) / 2, 0, 4)] + side, .06f);
            }
            else if (pole >= 0 && pole != tailPole && !swing.FoxForm) TailPose(swing.RopeLeft ? "Swing_L" : "Swing_R", .10f);
            tailPole = pole;
        }

        internal void CancelGrapple()
        {
            swungIn = grappleLanding = false;
            if (animator == null) return;
            animator.speed = 1f;
            int state = Animator.StringToHash("Base Layer.Jumping");
            if (Has(state)) animator.CrossFadeInFixedTime(state, .08f, 0, 0f);
            else animator.SetTrigger(HashJumpTrigger);
        }

        // Humanoid bones for the grapple launcher and rope. Null on non-humanoid looks.
        internal Transform RightHand => HasAnimatedVisual && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        internal Transform RightForearm => HasAnimatedVisual && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightLowerArm) : null;
        private static readonly int DodgeState = Animator.StringToHash("Reactions.NearMiss");
        private static readonly int LookState = Animator.StringToHash("Reactions.LookBack");
        private static readonly int HashActionRate = Animator.StringToHash("ActionRate");
        private static readonly int HashReactMirror = Animator.StringToHash("ReactMirror");
        private const float FlipSeconds = .5f;
        private int rushHop = -1;
        private float dodgeReady;

        private bool Has(int state) =>
            HasAnimatedVisual && animator.isActiveAndEnabled && animator.HasState(0,state);

        private void React(int state, bool mirror)
        {
            if (!HasAnimatedVisual || !animator.isActiveAndEnabled) return;
            if (playerController.CurrentState != playerController.RidingState || playerController.CurrentVehicle == null) return;
            int layer = animator.GetLayerIndex("Reactions");
            if (layer < 0 || !animator.HasState(layer,state)) return;
            var now = animator.GetCurrentAnimatorStateInfo(layer);
            // A passing car never cuts a look-back short.
            if (state == DodgeState && (Time.unscaledTime < dodgeReady ||
                now.fullPathHash == LookState && now.normalizedTime < .8f)) return;
            dodgeReady = Time.unscaledTime + .45f;
            animator.SetBool(HashReactMirror, mirror);
            animator.CrossFadeInFixedTime(state,.06f,layer,0f);
        }

        // The flinch is authored away from a car on the right.
        private void Flinch(Vector3 car) => React(DodgeState, car.x < transform.position.x);
        private void LookBack() => React(LookState, Random.value < .5f);

        internal void BeginAirDive()
        {
            if (!HasAnimatedVisual || !animator.isActiveAndEnabled || !animator.HasState(0,DiveState)) return;
            diving = true;
            animator.ResetTrigger(HashJumpTrigger);
            animator.speed = 1f;
            if (tailGlide && Foxfire != null && TailPose("Drop",.08f)) return;
            animator.CrossFadeInFixedTime(DiveState,.04f,0,0f);
        }

        private static readonly int HashIsRiding = Animator.StringToHash("IsRiding");
        private static readonly int HashIsFalling = Animator.StringToHash("IsFalling");
        private static readonly int HashJumpTrigger = Animator.StringToHash("Jump");
        private static readonly int HashLandTrigger = Animator.StringToHash("Land");

        [Header("Character Proportions")]
        [Tooltip("World height matched to sleek 1:1 Low-Poly Vehicles (~2.05m looks heroic from high camera).")]
        [SerializeField] private float targetWorldHeight = 2.05f;
        [SerializeField] private float roofFootClearance = 0.08f;

        [Header("Procedural Turn Lean")]
        [SerializeField] private float maxTurnLeanAngle = 16.0f;
        [SerializeField] private float leanSmoothSpeed = 10.0f;

        private PlayerController playerController;
        private Transform visualRoot;
        private Animator animator;
        private bool wasInJumpState;
        private float currentLeanZ, ridePitch, landingAge = 1f;
        private bool wasOnRamp;
        internal float LandingPower { private get; set; }
        internal bool PerfectLanding { private get; set; }
        private RoofBalanceIK balance;

        public bool HasAnimatedVisual => animator != null && animator.runtimeAnimatorController != null;

        private void Awake()
        {
            playerController = GetComponent<PlayerController>();
            BuildLook();
        }

        private int worn = -1;
        internal void RefreshLook()
        {
            if (worn == RunnerLooks.Selected && visualRoot) return;
            if (visualRoot)
            {
                visualRoot.gameObject.SetActive(false);
                visualRoot.name = "Retired runner";
                Destroy(visualRoot.gameObject);
            }
            visualRoot = leftFoot = rightFoot = null;
            balance = null;
            animator = null;
            tumble = null;
            Foxfire = null;
            SkyfangFX = null;
            streetRig = diving = false;
            soleHeight = .13f;
            BuildLook();
            if (playerController.CurrentState != null) HandleStateChanged(playerController.CurrentState);
        }

        private void BuildLook()
        {
            worn = RunnerLooks.Selected;
            SetupAnimatedVisualIfAvailable();
            if (visualRoot == null) return;
            restPosition = visualRoot.localPosition;
            stuntHips = HasAnimatedVisual && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            posingStunt = false;
            basePose = visualRoot.localRotation;
            if (HasAnimatedVisual && animator.isHuman && animator.runtimeAnimatorController.name == "ThiefAnimator")
            {
                balance = animator.GetComponent<RoofBalanceIK>();
                if (balance == null) balance = animator.gameObject.AddComponent<RoofBalanceIK>();
                balance.Rider = playerController;
            }
            tumble=new CrashTumble(visualRoot,animator);
            if (!RunnerLooks.HasNineTails(worn) || !HasAnimatedVisual) KitsuneFoxfire.Detach(playerController);
            if (!RunnerLooks.HasSkyfangWings(worn) || !HasAnimatedVisual) SkyfangFlightFX.Detach(playerController);
            foreach (var bone in visualRoot.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "mixamorig:Spine2" || bone.name == "Spine") AttachMoneyBag(bone);
                if (bone.name == "mixamorig:LeftFoot" || bone.name == "LeftFoot") leftFoot = bone;
                if (bone.name == "mixamorig:RightFoot" || bone.name == "RightFoot") rightFoot = bone;
            }
            // Last, so the bag on his back is hidden with him while he is a fox.
            if (RunnerLooks.HasNineTails(worn) && HasAnimatedVisual) Foxfire = KitsuneFoxfire.Attach(playerController,visualRoot,animator);
            if (RunnerLooks.HasSkyfangWings(worn) && HasAnimatedVisual) SkyfangFX = SkyfangFlightFX.Attach(playerController,animator);
        }

        private void AttachMoneyBag(Transform chest)
        {
            if (chest.Find("MoneyBag") != null) return;
            var model = Resources.Load<GameObject>("Heist/MoneyBag");
            if (model == null) return;
            // Attach in world units in the bind pose, independent of FBX bone scale.
            var bag = Instantiate(model);
            bag.name = "MoneyBag";
            var surface = Resources.Load<Material>("Heist/MoneyBagSurface");
            if (surface != null)
                foreach (var part in bag.GetComponentsInChildren<MeshRenderer>())
                    part.sharedMaterial = surface;
            var facing = transform.rotation;
            bag.transform.SetPositionAndRotation(chest.position + facing * new Vector3(0,-.31f,-.28f),
                facing * Quaternion.Euler(-8,0,0));
            bag.transform.SetParent(chest,true);
        }

        private Transform leftFoot, rightFoot;
        private CrashTumble tumble;
        private Vector3 restPosition;
        private Transform stuntHips;
        private Quaternion basePose = Quaternion.identity;
        private bool posingStunt;

        // Rotate the animated mesh around the pelvis, never the player or catch collider.
        private void PoseStunt(int milestone, float progress)
        {
            visualRoot.localRotation = basePose;
            Vector3 pivot = stuntHips.position;
            // Short dives can last only 5–8 frames. Keep most of the arc at a steady
            // angular speed so the pose does not skip past the inverted silhouette.
            const float edge = .12f;
            float u = Mathf.Clamp01(progress / .96f);
            float tail = 1f - u;
            float phase = u < edge ? u*u / (2f*edge) :
                tail < edge ? 1f-edge-tail*tail / (2f*edge) : u-edge*.5f;
            float turn = 360f * phase / (1f-edge);
            Vector3 axis = milestone == 2 ? Vector3.up :
                milestone == 3 ? Vector3.left : new Vector3(-.36f, .48f, .8f);
            visualRoot.localRotation = basePose * Quaternion.AngleAxis(turn, axis);
            visualRoot.position += pivot - stuntHips.position;
            posingStunt = true;
        }
        private float settleTime;
        private bool streetRig;
        private float soleHeight = .13f;

        // The jump clip has its own displacement. Bring the animated feet onto
        // the gameplay arc before impact, without moving the controller or collider.
        private void LateUpdate()
        {
            if(tumble!=null && tumble.Active)
            {
                tumble.Pose(Time.deltaTime);
                return;
            }
            if (leftFoot == null || rightFoot == null || visualRoot == null) return;
            visualRoot.localPosition = restPosition;
            float weight;
            Vector3 contact = transform.position;
            if (playerController.CurrentState is SlowMoJumpingState jump && jump.IsDivingToTarget)
            {
                weight = Mathf.SmoothStep(0f, 1f, jump.DiveProgress);
                if (jump.DiveStunt != 0 && stuntHips != null)
                {
                    PoseStunt(jump.DiveStunt, jump.DiveProgress);
                    // Pinning the feet during inversion would drag the torso below the roof.
                    weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.78f, 1f, jump.DiveProgress));
                }
            }
            else if (streetRig && playerController.CurrentState is RidingState &&
                     playerController.CurrentVehicle != null)
            {
                contact = playerController.CurrentVehicle.RiderPosition;
                weight = 1f;
            }
            else if (balance == null && settleTime > 0f && playerController.CurrentState is RidingState &&
                     playerController.CurrentVehicle != null)
            {
                contact = playerController.CurrentVehicle.RiderPosition;
                weight = Mathf.SmoothStep(0f, 1f, settleTime / 0.12f);
                if (Time.timeScale > 0f) settleTime -= Time.unscaledDeltaTime;
            }
            else
            {
                weight = 0f;
                // The first frame on the roof still shows the clip of the flight, whose feet are far from its root.
                if (balance != null && landingAge < .2f && playerController.CurrentState is RidingState &&
                    playerController.CurrentVehicle != null)
                {
                    float off = playerController.CurrentVehicle.RiderPosition.y + .116f -
                        Mathf.Min(leftFoot.position.y, rightFoot.position.y);
                    if (Mathf.Abs(off) > .04f) visualRoot.position += Vector3.up * off;
                }
            }
            if (PerfectLanding && playerController.CurrentState is RidingState && landingAge < .18f)
            {
                float slide = Mathf.Sin(Mathf.PI * Mathf.Clamp01(landingAge / .18f));
                contact += transform.forward * (.12f * slide);
                if (weight < 1f) visualRoot.position += transform.forward * (.12f * slide);
            }
            if (weight <= 0f) return;
            var feet = (leftFoot.position + rightFoot.position) * 0.5f;
            feet.y = Mathf.Min(leftFoot.position.y, rightFoot.position.y);
            visualRoot.position += (contact + Vector3.up * (streetRig ? soleHeight : .15f) - feet) * weight;
        }

        private void OnEnable()
        {
            if (playerController != null)
            {
                playerController.OnStateChanged += HandleStateChanged;
            }
            BaseVehicle.OnNearMissTriggered += Flinch;
            HighwayActionDirector.ChaseStarted += LookBack;
            HighwayActionDirector.AirStarted += LookBack;
        }

        private void OnDisable()
        {
            if (playerController != null)
            {
                playerController.OnStateChanged -= HandleStateChanged;
            }
            BaseVehicle.OnNearMissTriggered -= Flinch;
            HighwayActionDirector.ChaseStarted -= LookBack;
            HighwayActionDirector.AirStarted -= LookBack;
        }

        private void Start()
        {
            if (worn != RunnerLooks.Selected) { RefreshLook(); return; }
            if (playerController != null && playerController.CurrentState != null)
            {
                HandleStateChanged(playerController.CurrentState);
            }
        }

        private void SetupAnimatedVisualIfAvailable()
        {
            // Check if already attached in scene/prefab
            Transform existing = transform.Find("Thief_Visual_Runtime");
            GameObject visualPrefab = LoadSkin();
            if (existing != null && visualPrefab != null && visualPrefab.name == "StreetDive")
            {
                existing.gameObject.SetActive(false);
                existing.name = "Legacy preview";
                Destroy(existing.gameObject);
                existing = null;
            }
            if (existing != null)
            {
                visualRoot = existing;
                animator = visualRoot.GetComponentInChildren<Animator>(true);
                if (animator != null)
                {
                    animator.applyRootMotion = false;
                    animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                }
                return;
            }

            if (visualPrefab == null)
            {
                return;
            }

            // Hide legacy static Player.fbx meshes without removing components or breaking scene refs
            var legacyRenderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < legacyRenderers.Length; i++)
            {
                if (legacyRenderers[i] != null && !(legacyRenderers[i] is TrailRenderer))
                {
                    legacyRenderers[i].enabled = false;
                }
            }

            GameObject instance = Instantiate(visualPrefab, transform);
            streetRig = visualPrefab.name == "StreetDive";
            if (streetRig)
            {
                var driver = instance.GetComponent<Animator>();
                if (driver != null) driver.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    skin.enabled = true;
                    skin.updateWhenOffscreen = true;
                }
            }
            instance.name = "Thief_Visual_Runtime";
            visualRoot = instance.transform;
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;

            // Normalize height to TARGET_WORLD_HEIGHT (~1.85m) compensating for any parent scale (e.g., 3x in SampleScene)
            NormalizeVisualScaleAndFeet(visualRoot);

            animator = visualRoot.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            }
        }

        private void NormalizeVisualScaleAndFeet(Transform targetRoot)
        {
            // Reset to uniform scale 1 in world space first to measure true mesh height accurately
            Vector3 parentScale = transform.lossyScale;
            float invX = Mathf.Abs(parentScale.x) > 0.001f ? 1f / parentScale.x : 1f;
            float invY = Mathf.Abs(parentScale.y) > 0.001f ? 1f / parentScale.y : 1f;
            float invZ = Mathf.Abs(parentScale.z) > 0.001f ? 1f / parentScale.z : 1f;
            targetRoot.localScale = new Vector3(invX, invY, invZ);

            // FBX defaults may be the dive pose even after the Avatar has been rebuilt.
            // Read the ankle and head positions directly in the mesh bind pose.
            if (streetRig)
            {
                var rig = targetRoot.GetComponentInChildren<Animator>();
                var skin = targetRoot.GetComponentInChildren<SkinnedMeshRenderer>();
                if (rig != null && rig.isHuman && skin != null && skin.sharedMesh != null)
                {
                    var bones = skin.bones;
                    var poses = skin.sharedMesh.bindposes;
                    int head = System.Array.IndexOf(bones,rig.GetBoneTransform(HumanBodyBones.Head));
                    int left = System.Array.IndexOf(bones,rig.GetBoneTransform(HumanBodyBones.LeftFoot));
                    int right = System.Array.IndexOf(bones,rig.GetBoneTransform(HumanBodyBones.RightFoot));
                    if (head>=0 && left>=0 && right>=0 && poses.Length==bones.Length)
                    {
                        Vector3 Rest(int i) => skin.transform.TransformPoint(poses[i].inverse.MultiplyPoint3x4(Vector3.zero));
                        float height = Rest(head).y - Mathf.Min(Rest(left).y,Rest(right).y);
                        if (height > .01f)
                        {
                            targetRoot.localScale *= targetWorldHeight*.81f/height;
                            float ankles = Mathf.Min(Rest(left).y,Rest(right).y);
                            var meshBounds = skin.sharedMesh.bounds;
                            float bottom = skin.transform.TransformPoint(new Vector3(meshBounds.center.x,meshBounds.min.y,meshBounds.center.z)).y;
                            soleHeight = Mathf.Clamp(ankles-bottom,.075f,.19f);
                            targetRoot.position += Vector3.up*(transform.position.y+soleHeight-ankles);
                            return;
                        }
                    }
                }
            }
            var renderers = targetRoot.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = new Bounds(targetRoot.position, Vector3.zero);
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                if (!hasBounds)
                {
                    bounds = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            if (hasBounds && bounds.size.y > 0.05f)
            {
                float fit = RunnerLooks.RideFit(worn);
                float heightRatio = targetWorldHeight * fit / bounds.size.y;
                targetRoot.localScale *= heightRatio;

                // Re-align feet directly onto RoofPivot with slight clearance above roof accessories
                float lowestYOffsetWorld = (bounds.min.y - targetRoot.position.y) * heightRatio;
                targetRoot.localPosition = new Vector3(0f, (-lowestYOffsetWorld + roofFootClearance) * invY, 0f);
            }
        }

        private void Update()
        {
            if (animator == null) return;

            // Freeze Animator when game is Paused (Time.timeScale == 0), run smoothly during Slow-Mo & Normal play!
            bool isPaused = GameSessionManager.Instance != null && GameSessionManager.Instance.CurrentState == SessionState.Paused;
            if (isPaused || GameSessionManager.Instance?.CurrentState == SessionState.GameOver)
            {
                animator.speed = 0f;
                return;
            }
            // Opening cinematic owns its playback rate.
            if (GameSessionManager.Instance?.CurrentState == SessionState.WaitingToStart) return;
            animator.speed = 1f;
            if (tumble != null && tumble.Active) return;
            if ((streetRig || balance != null) && visualRoot != null) visualRoot.localPosition = restPosition;

            // Dynamic torso lean left/right into steering while riding on car roof
            if (visualRoot != null)
            {
                float targetLeanZ = 0f;
                float targetPitch = 0f;
                float dt = Mathf.Min(.05f,Time.unscaledDeltaTime);
                if (balance != null) balance.Compression = 0f;
                if (playerController != null &&
                    playerController.CurrentState == playerController.RidingState &&
                    playerController.CurrentVehicle != null)
                {
                    var ride = playerController.CurrentVehicle;
                    if (wasOnRamp && !ride.IsRampAirborne) landingAge = 0f;
                    wasOnRamp = ride.IsRampAirborne;
                    landingAge += dt;
                    if (balance != null) balance.Landing = landingAge < .2f;
                    if (wasOnRamp || landingAge>.42f)
                    {
                        LandingPower = 0f;
                        PerfectLanding = false;
                    }
                    float settle = Mathf.Clamp01(landingAge / (.30f+.07f*LandingPower));
                    float crouch = Mathf.Sin(Mathf.PI * Mathf.Sqrt(settle)) * (1f-settle);
                    float speed = Mathf.InverseLerp(17f,40f,ride.CurrentForwardSpeed);
                    targetPitch = speed*6f + crouch*(9f+6f*LandingPower) + (wasOnRamp ? 4f : 0f);
                    if (balance != null) balance.Compression = (.105f+.045f*LandingPower)*crouch + .034f*speed;
                    animator.speed = landingAge < .45f ? 1.23f : 1f + .13f*speed;
                    if (grappleLanding && landingAge < .17f)
                    {
                        // The authored landing already bends both knees.
                        animator.speed = 1f;
                        if (balance != null) balance.Compression = 0f;
                        targetPitch = 0f;
                    }
                    else grappleLanding = false;
                    float steerVel = ride.Velocity.x;
                    float normalized = Mathf.Clamp(steerVel / 12.0f, -1f, 1f);
                    targetLeanZ = -normalized * maxTurnLeanAngle * .68f;
                }

                float ease = 1f - Mathf.Exp(-dt * leanSmoothSpeed);
                currentLeanZ = Mathf.Lerp(currentLeanZ, targetLeanZ, ease);
                ridePitch = Mathf.Lerp(ridePitch,targetPitch,ease);
                // Move the model only. A quick tuck and extension never delay a tap.
                float pitch = ridePitch;
                float posePitch = 0f, poseYaw = 0f;
                // Rush: one front flip per hop, timed to land on each roof.
                if (playerController != null && playerController.CurrentState is SlowMoJumpingState rush &&
                    rush.IsRush && rush.RushHops != rushHop && Has(FlipState))
                {
                    animator.SetFloat(HashActionRate, FlipSeconds / rush.RushHopSeconds);
                    if (rushHop < 0) animator.CrossFadeInFixedTime(FlipState,.06f,0,0f);
                    else animator.Play(FlipState,0,0f);
                    rushHop = rush.RushHops;
                }
                if (playerController != null && playerController.CurrentState is SlowMoJumpingState flight &&
                    !flight.HasWings && !flight.IsRush && !flight.IsSwinging)
                {
                    float dive = flight.DiveProgress;
                    float launch = Mathf.Clamp01(flight.GlideSeconds / .18f);
                    // Stretch the apex, then let the legs extend on approach.
                    animator.speed = diving ? 1f : flight.IsDivingToTarget ? 1.38f : Mathf.Lerp(1.08f,.58f,flight.FlightLift);
                    pitch += flight.IsDivingToTarget
                        ? (diving ? 3f : 17f) * Mathf.Sin(dive * Mathf.PI)
                        : 13f * Mathf.Sin(launch * Mathf.PI * 2f) * (1f - launch) - 6f * flight.FlightLift;
                }
                else if (playerController != null && playerController.CurrentState is SlowMoJumpingState sky && sky.IsSkyfangFlight)
                {
                    // Every move of the skill has its own clip, timed to the skill in real seconds.
                    animator.speed = 1f;
                    if (sky.MoveStamp != skyfangMove)
                    {
                        skyfangMove = sky.MoveStamp;
                        int clip = (int)sky.Move;
                        if (clip > 0 && Has(HuntStates[clip])) animator.CrossFadeInFixedTime(HuntStates[clip], HuntFades[clip], 0, 0f);
                    }
                }
                else if (playerController != null && playerController.CurrentState is SlowMoJumpingState tails && tails.IsSwinging && Foxfire != null)
                {
                    // The lean and the turn toward the hook are part of his clips.
                    animator.speed = 1f;
                    DriveNineTails(tails);
                }
                else if (playerController != null && playerController.CurrentState is SlowMoJumpingState swing && swing.IsSwinging)
                {
                    bool trick = DriveRing(swing);
                    if (swing.SwingFlip && !swingFlipping && !Has(RingSlip) && Has(FlipState) && Has(GrappleSwingState))
                    {
                        swingFlipping = true;
                        animator.SetFloat(HashActionRate, FlipSeconds / .40f);
                        animator.CrossFadeInFixedTime(FlipState, .045f, 0, 0f);
                    }
                    else if (swingFlipping && !swing.SwingFlip)
                    {
                        swingFlipping = false;
                        if (!swing.FinalDrop || !Has(WingState))
                            animator.CrossFadeInFixedTime(GrappleSwingState, .08f, 0, 0f);
                    }
                    if (swing.FinalDrop && !glideStarted && Has(WingState))
                    {
                        glideStarted = true;
                        animator.CrossFadeInFixedTime(WingState, .16f, 0, 0f);
                    }
                    if (swing.Releasing && !grappleLanding && Has(GrappleLandState))
                    {
                        grappleLanding = true;
                        animator.CrossFadeInFixedTime(GrappleLandState, .035f, 0, 0f);
                    }
                    // Reach toward the socket, tuck under load, then extend on release.
                    posePitch = swing.FinalDrop || trick ? 0f : -9f * swing.SwingLoad + 13f * swing.SwingLaunch;
                    poseYaw = swing.AnchorSide * (15f - 9f * swing.SwingLoad);
                    if (!trick) animator.speed = swingFlipping ? 1f : Mathf.Lerp(animator.speed, grappleLanding ? 1f : swing.SwingClipRate, ease);
                }
                float poseEase = 1f - Mathf.Exp(-12f * dt);
                swingPitch = Mathf.Lerp(swingPitch, posePitch, poseEase);
                swingYaw = Mathf.Lerp(swingYaw, poseYaw, poseEase);
                basePose = Quaternion.Euler(pitch + swingPitch, swingYaw, currentLeanZ);
                visualRoot.localRotation = basePose;
            }
        }

        private void HandleStateChanged(PlayerBaseState newState)
        {
            if (animator == null || newState == null) return;

            if (posingStunt && visualRoot != null)
            {
                visualRoot.localRotation = basePose;
                visualRoot.localPosition = restPosition;
                posingStunt = false;
            }
            // Direct taps lock the dive inside Enter(), before the state notification.
            if (!(newState is SlowMoJumpingState)) diving = false;
            if (newState is RidingState)
            {
                tumble?.Reset();
                PerfectLanding = false;
                landingAge = wasInJumpState ? 0f : 1f;
                if (balance != null) balance.Landing = wasInJumpState;
                wasOnRamp = false;
                animator.SetBool(HashIsFalling, false);
                animator.SetBool(HashIsRiding, true);

                if (wasInJumpState)
                {
                    settleTime = 0.26f;
                    animator.ResetTrigger(HashJumpTrigger);
                    // Grapple: let go of the rope and drop onto the roof.
                    if (swungIn && Foxfire != null && tailGlide && TailPose("SwingLand",.05f,SlowMoJumpingState.LandingLead))
                    {
                        animator.ResetTrigger(HashLandTrigger);
                        animator.speed = 1f;
                        grappleLanding = true;
                    }
                    else if (swungIn && Has(GrappleLandState))
                    {
                        animator.ResetTrigger(HashLandTrigger);
                        animator.speed = 1f;
                        if (!grappleLanding)
                            animator.CrossFadeInFixedTime(GrappleLandState,.04f,0,SlowMoJumpingState.LandingLead);
                        grappleLanding = true;
                    }
                    // Hijack: slam onto the roof with one palm down, then rise into the ride.
                    else if (Has(HijackState))
                    {
                        animator.ResetTrigger(HashLandTrigger);
                        animator.CrossFadeInFixedTime(HijackState,.05f,0,0f);
                    }
                    else animator.SetTrigger(HashLandTrigger);
                }
                wasInJumpState = false;
                swungIn = false;
            }
            else if (newState is SlowMoJumpingState flight)
            {
                grappleLanding = false;
                glideStarted = swingFlipping = ringTrick = false;
                ringBeat = 0;
                swungIn = flight.IsSwinging;
                tailBeat = 0;
                tailPole = -1;
                tailGlide = false;
                settleTime = 0f;
                wasOnRamp = false;
                wasInJumpState = true;
                rushHop = -1;
                animator.SetBool(HashIsFalling, false);
                animator.SetBool(HashIsRiding, false);
                animator.ResetTrigger(HashLandTrigger);
                // Rush flips start in Update, one per hop.
                if (flight.IsRush && Has(FlipState)) animator.ResetTrigger(HashJumpTrigger);
                else if (flight.IsSwinging && Foxfire != null)
                {
                    animator.ResetTrigger(HashJumpTrigger);
                    if (flight.AttachedPole < 0) TailPose("Miss_R",.12f);
                    DriveNineTails(flight);
                }
                else if (flight.IsSwinging && Has(GrappleFireState))
                {
                    // Fire flows into GrappleSwing through the controller's exit-time transition.
                    animator.ResetTrigger(HashJumpTrigger);
                    animator.CrossFadeInFixedTime(GrappleFireState,.04f,0,0f);
                }
                else if (flight.IsSkyfangFlight)
                {
                    // She springs off with her jump; Update fades into the glide.
                    diving = false;
                    skyfangMove = flight.MoveStamp;
                    animator.ResetTrigger(HashJumpTrigger);
                    int jumpHash = Animator.StringToHash("Base Layer.Jumping");
                    if (Has(jumpHash)) animator.CrossFadeInFixedTime(jumpHash, .05f, 0, 0f);
                    else animator.SetTrigger(HashJumpTrigger);
                }
                else if (flight.HasWings && Has(WingState))
                {
                    animator.ResetTrigger(HashJumpTrigger);
                    animator.CrossFadeInFixedTime(WingState,.22f,0,0f);
                }
                else if (!diving) animator.SetTrigger(HashJumpTrigger);
            }
            else if (newState is FallingState || newState is DeadState)
            {
                if(newState is FallingState) tumble?.Launch(!wasInJumpState);
                wasInJumpState = false;
                animator.SetBool(HashIsRiding, false);
                animator.SetBool(HashIsFalling, true);
            }
        }
    }
}
