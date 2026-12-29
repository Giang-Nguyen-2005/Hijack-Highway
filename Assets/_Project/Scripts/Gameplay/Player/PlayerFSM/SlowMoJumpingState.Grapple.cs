using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    public partial class SlowMoJumpingState
    {
        internal static event System.Action SwingGraded;
        private int swingBeats, perfectBeats;
        internal int SwingBeats => swingBeats;
        internal enum GrapplePhase { Fire, Latch, Land, SuperLaunch, ComboLand }
        internal static event System.Action<Vector3, GrapplePhase> GrappleMoment;
        internal const float LandingLead = 5f / 60f;

        // Rhythm swing. Press for each socket; release on gold to boost the
        // pendulum's momentum. Letting go just past the bottom of the arc is a Perfect release: a speed
        // boost, a short slow motion and coins. After the last pole the rider drops onto a car below.
        internal const int PoleCount = 8;
        private const float Gravity = 29f, MaxSpeed = 40f, HookFlight = .12f, FreeGravity = 22f;
        private const float PerfectFrom = -22f, PerfectTo = 54f, ChainSeconds = 15f, MinRope = 6.5f;
        private readonly Vector3[] poles = new Vector3[PoleCount];
        private Vector3 velocity, fireStart;
        private int attached = -1, lastPole, perfects, bestSwing;
        private bool swingLanding;
        private float boostLeft, flipLeft;
        internal bool SwingFlip => IsSwinging && !chainOver && flipLeft > 0f;
        internal int SwingCombo => perfects;
        internal bool HasBonusArc => bestSwing >= 4;
        internal bool SuperLaunching => IsSwinging && !chainOver && boostLeft > 0f;
        private float ropeLength, hookAge, chainAge, freeAge, slowUntil, cruise, slowScale = .55f;
        private bool chainOver, ownSteer, prevHold, earnedPerfect, finalePlayed;
        private float holdTime, glideAge, goldGrace, pressBuffer;
        private bool earlyRelease;
        // The swing never slows down for the gold moment; it opens early and forgives a hasty or a late finger instead.
        private const float EarlyDegrees = 24f, LateSeconds = .13f, FirstLateSeconds = .30f;

        public bool IsSwinging { get; private set; }
        public BaseVehicle SwingTarget => null;
        internal readonly SkyAnchor[] anchors = new SkyAnchor[PoleCount];
        internal float ChaseBlend => FinalDrop ? 1f - Mathf.SmoothStep(0f, 1f, glideAge / .23f)
            : Mathf.SmoothStep(0f, 1f, chainAge / .28f);
        internal float OpeningSweep => IsSwinging ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(chainAge / .75f)) : 0f;
        internal float LiftKick => SkyCast && anchors[attached].site == SkySite.Courier ?
            Mathf.Sin(Mathf.PI * Mathf.Clamp01(anchors[attached].load / .46f)) : 0f;
        internal Vector3 Pole(int index) => poles[index];
        internal int AttachedPole => IsSwinging ? attached : -1;
        /// The socket the next hold will grab, for the highlight.
        internal int NextPole => IsSwinging && !foxRun && attached < 0 && !chainOver && !finalePlayed ? FindPole(Controller.transform.position) : -1;
        internal bool SkyCast => IsSwinging && attached >= 0;
        internal bool FreeFlight => IsSwinging && attached < 0;
        internal float SkyLift => IsSwinging ? Mathf.InverseLerp(2f, 10f, Controller.transform.position.y) : 0f;
        internal float TrickSeconds => .6f;
        // Presentation envelopes only. Keep the same arc and release window at every frame rate.
        internal float SwingLoad => HookLatched ? Mathf.SmoothStep(0f, 1f, (hookAge - HookFlight) / .18f)
            * Mathf.Clamp01(1f - Mathf.Abs(SwingAngle) / 70f) : 0f;
        internal float SwingLaunch => FreeFlight && !chainOver ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(freeAge / .52f)) : 0f;
        internal float AnchorSide => SkyCast ? Mathf.Clamp((poles[attached].x - Controller.transform.position.x) / 6f, -1f, 1f) : 0f;
        internal float SwingClipRate => FinalDrop ? 1f : 1f + .22f * SwingLoad - .18f * SwingLaunch;
        internal bool Releasing => false;
        internal bool HookVisible => SkyCast;
        internal bool HookLatched => SkyCast && hookAge >= HookFlight;
        internal bool FinalDrop => FreeFlight && chainOver;
        /// Seconds of game time until he flies through the next ring, or -1 while none is ahead of him.
        internal float RingIn => FreeFlight && NextRing(Controller.transform.position, 1f, out _, out float time) ? time : -1f;
        internal float HookTravel => Mathf.SmoothStep(0f, 1f, hookAge / HookFlight);
        /// Degrees past straight down, positive once the rider swings ahead of the pole.
        // Cache the measured angle for physics, camera, pose and socket feedback.
        internal float SwingAngle { get; private set; }
        private void MeasureAngle(Vector3 p)
        {
            if (attached < 0) { SwingAngle = 0f; return; }
            Vector3 d = p - poles[attached];
            SwingAngle = Mathf.Atan2(d.z, -d.y) * Mathf.Rad2Deg;
        }
        private bool GoldAngle => HookLatched && velocity.z > 0f && SwingAngle >= PerfectFrom && SwingAngle <= PerfectTo;
        internal bool InPerfectWindow => GoldAngle || (HookLatched && goldGrace > 0f);
        /// The ring this hook throws him at. It turns gold while letting go is Perfect.
        internal int CueRing => HookLatched && !chainOver && !finalePlayed && attached < PoleCount - 1 && !skyRoute[4 * attached + 2].taken
            ? 4 * attached + 2 : -1;
        /// 0 to 1 while the swing runs up to that moment.
        internal float CueProgress => Mathf.InverseLerp(-80f, PerfectFrom, SwingAngle);
        internal float SwingProgress =>
 SkyCast ? Mathf.InverseLerp(-50f, 60f, SwingAngle) : Mathf.Clamp01(freeAge / .8f);

        internal Vector3 HandPosition
        {
            get
            {
                var fire = nineTails && Controller.VisualAnimator != null ? Controller.VisualAnimator.Foxfire : null;
                if (fire != null) return fire.RopeHand;
                var hand = Controller.VisualAnimator != null ? Controller.VisualAnimator.RightHand : null;
                return hand != null ? hand.position : Controller.transform.position + Vector3.up * 1.45f;
            }
        }

        private bool Holding
        {
            get
            {
                var input = Controller.InputService;
                return (input != null && input.IsHoldingTouch) ||
                    UnityEngine.InputSystem.Keyboard.current?.spaceKey.isPressed == true;
            }
        }

        private bool TryBeginSwing()
        {
            var traffic = Controller.Traffic;
            if (IsRush || traffic == null || !traffic.GrappleActive ||
                HighwayActionDirector.Instance?.JunctionLive == true) return false;
            traffic.UseGrapple();
            SetTimeScale(1f);
            IsSwinging = true;
            wingRank = 0;
            glideDuration = AIR_GLIDE_DURATION;
            explicitTarget = null;
            attached = -1;
            SwingAngle = 0f;
            lastPole = -1;
            perfects = 0;
            finalePlayed = earnedPerfect = false;
            bestSwing = 0;
            swingBeats = perfectBeats = 0;
            boostLeft = flipLeft = 0f;
            chainAge = freeAge = slowUntil = 0f;
            chainOver = false;
            fireStart = Controller.transform.position;
            desiredX = fireStart.x;
            float speed = abandonedVehicle != null ? abandonedVehicle.CurrentForwardSpeed : 20f;
            // Forward speed never drops under traffic speed; the rope only bends the path up and down.
            cruise = Mathf.Clamp(speed + 4f, 30f, 36f);
            velocity = new Vector3(0f, 15f, Mathf.Clamp(speed, 22f, 34f));
            prevHold = Holding;
            holdTime = goldGrace = pressBuffer = 0f;
            float origin = ScoreManager.Instance != null ? ScoreManager.Instance.DistanceOriginZ : 0f;
            int first = DistrictMesh.FirstSocket(fireStart.z - origin + 3f);
            for (int i = 0; i < PoleCount; i++)
            {
                anchors[i] = DistrictMesh.AnchorAt(first + i, origin);
                poles[i] = anchors[i].Contact();
                // Start the first socket deployed. Wake the rest in sequence from the wrist.
                anchors[i].frame = i == 0 ? 20f : 0f;
                anchors[i].visibility = i == 0 ? 1f : 0f;
            }
            if (Controller.InputService != null)
            {
                Controller.InputService.OnSteerInput += SteerSwing;
                ownSteer = true;
            }
            BeginNineTails();
            BuildSkyRoute();
            int openingPole = FindPole(fireStart);
            if (openingPole >= 0) Attach(openingPole);
            HighwayActionDirector.RareMessage("HOLD TO HOOK  /  RELEASE ON GOLD", RoadSkills.HookTint);
            return true;
        }

        private void SteerSwing(float delta)
        {
            if (Time.timeScale <= 0f) return;
            float limit = GameConstants.HIGHWAY_STEER_LIMIT_X;
            desiredX = Mathf.Clamp(desiredX + delta * 13f, -limit, limit);
        }

        private void EndSwingInput()
        {
            if (ownSteer && Controller.InputService != null) Controller.InputService.OnSteerInput -= SteerSwing;
            ownSteer = false;
        }

        // Keep the socket five metres ahead even after the hook travels from the wrist.
        private float MinimumHookLead => 5f + Mathf.Clamp(velocity.z, 0f, 48f) * HookFlight;

        private int FindPole(Vector3 at)
        {
            int best = -1;
            float cost = float.MaxValue;
            for (int i = lastPole + 1; i < PoleCount; i++)
            {
                float dz = poles[i].z - at.z;
                if (dz < MinimumHookLead || dz > 43f || at.y > poles[i].y - 1f) continue;
                float weight = Mathf.Abs(dz - 10f);
                if (weight < cost) { best = i; cost = weight; }
            }
            return best;
        }

        private void Attach(int index)
        {
            attached = index;
            hookAge = goldGrace = pressBuffer = 0f;
            earlyRelease = false;
            lastPole = index;
            ChooseHand(index);
            Vector3 gap = poles[index] - Controller.transform.position;
            gap.x = 0f;
            ropeLength = Mathf.Max(MinRope, gap.magnitude);
            MeasureAngle(Controller.transform.position);
            holdTime = 0f;
            GrappleMoment?.Invoke(HandPosition, GrapplePhase.Fire);
        }

        private void Release(bool manual)
        {
            bool perfect = manual && InPerfectWindow;
            // Count timed-out hooks, but not a forced detach at the finale.
            if (!finalePlayed) swingBeats++;
            attached = -1;
            freeAge = goldGrace = 0f;
            if (!perfect) perfects = 0;
            if (!perfect && !finalePlayed) GradeTails(false);
            if (perfect)
            {
                perfectBeats++;
                earnedPerfect = true;
                perfects++;
                GildRing(lastPole);
                bool transformed = GradeTails(true);
                // Aim for the next crest even on the descending edge of the gold window.
                float height = Controller.transform.position.y;
                float lift = Mathf.Sqrt(2f * FreeGravity * Mathf.Max(0f, 10.4f - height));
                velocity.y = Mathf.Clamp(Mathf.Max(velocity.y, lift), 4.5f, 14f);
                velocity.z = Mathf.Min(MaxSpeed * Pace, velocity.z * 1.06f);
                bool milestone = perfects > bestSwing;
                bestSwing = Mathf.Max(bestSwing, perfects);
                bool launch = nineTails ? transformed : milestone && perfects == 5;
                if (milestone && perfects == 3 && !nineTails) flipLeft = .42f;
                if (milestone && perfects == 4) OpenBonusArc(Controller.transform.position);
                if (launch)
                {
                    boostLeft = .65f;
                    // chainAge advances only during active swing frames, including slow motion.
                    slowUntil = chainAge + .19f;
                    slowScale = .55f;
                    velocity.y = Mathf.Max(velocity.y, 16f);
                    velocity.z = Mathf.Max(velocity.z, 42f);
                }
                int coins = TailCoins(2 * perfects);
                if (ScoreManager.Instance) ScoreManager.Instance.AddCoins(coins);
                GrappleMoment?.Invoke(Controller.transform.position, launch ? GrapplePhase.SuperLaunch : GrapplePhase.Latch);
            }
            else
            {
                // Missing the beat costs the streak, never the flight.
                velocity.y = Mathf.Max(velocity.y, manual ? 4f : 6f);
            }
        }

        /// A Perfect release makes the ring ahead a gold one.
        private void GildRing(int pole)
        {
            int i = 4 * pole + 2;
            if (pole >= 0 && i < skyRoute.Length && !skyRoute[i].taken && skyRoute[i].kind == SkyPrize.Ring) skyRoute[i].kind = SkyPrize.Gold;
        }

        private void BeginFinale()
        {
            finalePlayed = true;
            if (attached >= 0) Release(false);
            // Let a recent x5 launch carry into the glide without a second impact.
            if (boostLeft > 0f) return;
            boostLeft = .56f;
            const float openingHeight = 10.5f;
            // Account for gravity during the last launch without snapping the rider upward.
            float lift = (openingHeight - Controller.transform.position.y) / boostLeft + .5f * FreeGravity * boostLeft;
            velocity.y = Mathf.Max(velocity.y, Mathf.Clamp(lift, 14f, 18f));
            velocity.z = Mathf.Max(velocity.z, 36f);
            GrappleMoment?.Invoke(Controller.transform.position, GrapplePhase.SuperLaunch);
        }

        private void UpdateSwing()
        {
            float dt = Time.deltaTime;
            chainAge += Time.unscaledDeltaTime;
            boostLeft = Mathf.Max(0f, boostLeft - dt);
            flipLeft = Mathf.Max(0f, flipLeft - dt);
            var player = Controller.transform;
            Vector3 p = player.position;
            for (int i = 0; i < PoleCount; i++)
            {
                float dz = poles[i].z - p.z;
                if (dz > 80f) break; // Stations are ordered along the road.
                if (dz < -35f && attached != i) continue;
                bool passed = i <= lastPole || dz < 0f || chainOver || finalePlayed || foxRun;
                if (passed && anchors[i].visibility <= 0f && attached != i) continue;
                float previousFrame = anchors[i].frame;
                anchors[i].Animate(chainAge, Time.unscaledDeltaTime, dz, attached == i,
                    attached == i && HookLatched, passed, i);
                if (previousFrame != anchors[i].frame)
                    poles[i] = anchors[i].Contact();
            }
            if (attached >= 0 && anchors[attached].site == SkySite.Courier) MeasureAngle(p);
            bool hold = Holding;
            bool pressed = hold && !prevHold;
            bool released = !hold && prevHold;
            prevHold = hold;
            if (foxRun)
            {
                UpdateFoxRun(player, p, pressed);
                return;
            }
            bool outOfRoad = attached < 0 && (lastPole >= PoleCount - 1 || p.z > poles[PoleCount - 1].z + 6f);
            // Missing a full beat leads to a controlled landing, not a free ride down the route.
            if (!chainOver && !finalePlayed && !outOfRoad && attached < 0 && freeAge >= 1.25f
                && !hold && pressBuffer <= 0f)
                finalePlayed = true;
            if (!chainOver && !finalePlayed && (chainAge >= ChainSeconds || outOfRoad))
                BeginFinale();
            if (!chainOver && finalePlayed && boostLeft <= 0f && flipLeft <= 0f)
            {
                chainOver = true;
                EndFox();
                glideAge = freeAge = slowUntil = 0f;
                desiredX = p.x;
                velocity.y = Mathf.Clamp(velocity.y, -2f, 4f);
                Controller.Traffic?.PrepareSkyExit(p.z + Mathf.Lerp(velocity.z, 24f, .7f) - 6f, 1f);
                HighwayActionDirector.RareMessage("DRAG TO AIM  /  TAP TO LAND", RoadSkills.HookTint);
                released = pressed = false;
            }

            if (chainOver)
            {
                UpdateLandingGlide(player, p, released || pressed);
                return;
            }
            if (attached >= 0)
            {
                // The cue and the input use the same window, including a short reaction allowance.
                goldGrace = GoldAngle ? (swingBeats == 0 ? FirstLateSeconds : LateSeconds) : Mathf.Max(0f, goldGrace - Time.unscaledDeltaTime);
                // Letting go a touch early waits for the gold moment. Without a finger on the screen (the first hook
                // catches by itself) a tap in the gold moment counts as well.
                if (released && !InPerfectWindow && HookLatched && velocity.z > 0f && SwingAngle > PerfectFrom - EarlyDegrees && SwingAngle < PerfectFrom)
                    earlyRelease = true;
                // The first hook caught by itself: lifting the finger that made the jump must not drop him.
                else if (released && swingBeats == 0 && !InPerfectWindow) { }
                else if (released || (InPerfectWindow && (pressed || earlyRelease))) Release(true);
                else if (HookLatched && SwingAngle > PerfectTo && goldGrace <= 0f) Release(false);
            }
            else if (!finalePlayed)
            {
                // A finger that stays down throws the next hook too, a little later: holding on costs the gold streak,
                // never the ride.
                if (pressed) pressBuffer = .45f;
                if (!hold) pressBuffer = 0f;
                if ((pressBuffer > 0f || hold && freeAge >= .3f) && freeAge >= .14f && flipLeft <= 0f)
                {
                    int pole = FindPole(p);
                    // A ring right in front comes first: throw the rope once he is through it. The press is kept, so nothing is lost;
                    // everybody but Kitsune gets the time for a whole trick.
                    bool ringFirst = pole >= 0 && NextRing(p, nineTails ? .2f : .6f, out var ringAt, out _) && poles[pole].z - ringAt.z > MinimumHookLead + 1.5f;
                    if (ringFirst) pressBuffer += Time.unscaledDeltaTime;
                    else if (pole >= 0) Attach(pole);
                }
                pressBuffer = Mathf.Max(0f, pressBuffer - Time.unscaledDeltaTime);
            }
            if (foxRun)                                            // turned into the fox this very frame
            {
                UpdateFoxRun(player, p, false);
                return;
            }

            // The first beats of a player's first swing take their time.
            bool learning = swingBeats < 3 && Controller.Traffic?.Skills?.New == true;
            float targetScale = chainAge < slowUntil ? slowScale : learning ? .6f : 1f;
            float scale = Mathf.Lerp(Time.timeScale, targetScale,
                1f - Mathf.Exp((targetScale < Time.timeScale ? -26f : -10f) * Time.unscaledDeltaTime));
            if (Time.timeScale != targetScale)
                SetTimeScale(Mathf.Abs(scale - targetScale) < .001f ? targetScale : scale);

            // Small spring steps without repeating frame-constant easing and speed limits.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 90f), 1, 16);
            float step = dt / steps;
            float realStep = Time.unscaledDeltaTime / steps;
            float steerEase = 1f - Mathf.Exp(-7.5f * step);
            float clearance = Mathf.SmoothStep(Mathf.Min(fireStart.y, 4f), 4f, chainAge / .45f);
            float limit = MaxSpeed * Pace + 8f * Mathf.SmoothStep(0f, 1f, boostLeft / .28f);
            float steerTarget = GateSteerTarget(p);
            for (int i = 0; i < steps; i++)
                StepSwing(ref p, step, realStep, steerEase, clearance, limit, steerTarget);
            MeasureAngle(p);
            CollectSkyRoute(skyRoute, ref routeCursor, player.position, p);
            if (bestSwing >= 4) CollectSkyRoute(bonusArc, ref bonusCursor, player.position, p);
            player.position = p;

            float pitch = -Mathf.Atan2(velocity.y, velocity.z) * Mathf.Rad2Deg * .35f;
            float roll = attached >= 0 ? -Mathf.Clamp((poles[attached].x - p.x) * 3f, -24f, 24f) : -velocity.x * 1.5f;
            Bank = Mathf.Clamp(velocity.x / 8f, -1f, 1f);
            player.rotation = Quaternion.Slerp(player.rotation, Quaternion.Euler(pitch, Bank * 10f, roll),
                1f - Mathf.Exp(-12f * dt));
            // The ring sits where a free fall from here would meet the car roofs.
            float drop = Mathf.Max(0f, p.y - 2.2f);
            float fall = (velocity.y + Mathf.Sqrt(velocity.y * velocity.y + 2f * FreeGravity * drop)) / FreeGravity;
            LandingRingCenter = new Vector3(p.x, .09f, p.z + velocity.z * Mathf.Clamp(fall, .12f, 1.6f));

        }

        internal const float GateRadius = 2.4f, GateHeightRadius = 2.4f;
        internal enum SkyPrize { Coin, Ring, Gold, Bag }
        internal struct SkyPickup
        {
            internal Vector3 position;
            internal SkyPrize kind;
            internal bool taken;
        }

        internal readonly SkyPickup[] skyRoute = new SkyPickup[(PoleCount - 1) * 4 + 1];

        private int routeCursor, bonusCursor;
        private void BuildSkyRoute()
        {
            routeCursor = bonusCursor = 0;
            // Bias the fixed route toward the launch lane. Leave room for the outside gold gates.
            float routeX = Mathf.Clamp(fireStart.x * .7f, -4.35f, 4.35f);
            for (int i = 0; i < PoleCount - 1; i++)
            {
                Vector3 start = poles[i], end = poles[i+1];

                float span = end.z - start.z;
                // Put the gate near the crest of a normal throw, ahead of the next cast.
                float crest = Mathf.Clamp(cruise * .49f, span * .46f, span * .59f);
                float side = Mathf.Abs(start.x) < 1f ? ((i & 1) == 0 ? -1f : 1f) : Mathf.Sign(start.x);
                float startY = Mathf.Clamp(start.y - MinRope + .45f, 7.2f, 9.6f);
                float endY = Mathf.Clamp(end.y - MinRope + .45f, 7.2f, 9.6f);
                // The initial launch is higher than later swings, which can dip below the sockets.
                float peak = i == 0 ? 11.35f : Mathf.Clamp((startY + endY) * .5f + 1.05f, 9.25f, 10.35f);

                for (int j = 0; j < 4; j++)
                {
                    float distance = j == 3 ? Mathf.Lerp(crest, span, .54f) : Mathf.Lerp(2.5f, crest, j*.5f);
                    float t = distance <= crest ? distance / crest : (span - distance) / (span - crest);
                    float arc = t * (2f - t);
                    float height = Mathf.Lerp(distance <= crest ? startY : endY, peak, arc);
                    float z = start.z + distance;
                    skyRoute[4*i+j] = new SkyPickup
                    {
                        position = new Vector3(routeX + side * arc * .95f, height, z),
                        kind = j != 2 ? SkyPrize.Coin : SkyPrize.Ring     // gold is earned: see GildRing
                    };
                }
            }
            skyRoute[skyRoute.Length-1] = new SkyPickup
            {
                position = new Vector3(0f, Mathf.Clamp(poles[PoleCount-1].y - MinRope + .45f, 7.2f, 9.6f), poles[PoleCount-1].z - 1f),
                kind = SkyPrize.Bag
            };
        }

        internal readonly SkyPickup[] bonusArc = new SkyPickup[5];

        private void OpenBonusArc(Vector3 start)
        {
            for (int i = 0; i < bonusArc.Length; i++)
            {
                float t = i / (bonusArc.Length - 1f);
                float height = Mathf.Lerp(Mathf.Clamp(start.y + 2f, 7f, 12f), 9f, t) + 2.5f * Mathf.Sin(t * Mathf.PI);
                bonusArc[i] = new SkyPickup {
                    kind = SkyPrize.Coin,
                    position = new Vector3(Mathf.Lerp(start.x, 0f, t), height, start.z + 7f + 5f*i)
                };
            }
        }

        private void CollectSkyRoute(SkyPickup[] route, ref int cursor, Vector3 from, Vector3 to)
        {
            from.y += .85f;
            to.y += .85f;
            Vector3 step = to - from;
            float lengthSq = Mathf.Max(.00001f, step.sqrMagnitude);
            float near = Mathf.Min(from.z, to.z) - 3f;
            float far = Mathf.Max(from.z, to.z) + 3f;
            while (cursor < route.Length && (route[cursor].taken || route[cursor].position.z < near)) cursor++;
            for (int i = cursor; i < route.Length; i++)
            {
                ref SkyPickup item = ref route[i];
                if (item.taken) continue;
                Vector3 point = item.position;
                if (point.z > far) break;
                bool ring = item.kind == SkyPrize.Ring || item.kind == SkyPrize.Gold;
                if (ring)
                {
                    if (from.z > point.z || to.z < point.z || step.z <= 0f) continue;
                    Vector3 delta = from + step * ((point.z - from.z) / step.z) - point;
                    // Only the real opening counts; ThreadRing carries him to its middle.
                    float scaledY = delta.y * (GateRadius / GateHeightRadius), radius = GateRadius * GateScale;
                    bool missed = delta.x * delta.x + scaledY * scaledY > radius * radius;
#if UNITY_EDITOR
                    GrappleRig.RecordGateCrossing(point, delta, item.kind == SkyPrize.Gold, missed);
#endif
                    if (missed) continue;
                }
                else
                {
                    float t = Mathf.Clamp01(Vector3.Dot(point - from, step) / lengthSq);
                    float reach = item.kind == SkyPrize.Bag ? 2.85f : 2f;
                    if ((from + step*t - point).sqrMagnitude > reach * reach) continue;
                }
                item.taken = true;
                if (ring) desiredX = point.x;   // fly on from here instead of swerving back
                if (ring) HijackHighway.Gameplay.Mechanics.CameraController.Instance?.TriggerShake(.12f, item.kind == SkyPrize.Gold ? .16f : .09f);
                int amount = item.kind == SkyPrize.Coin ? 1 : item.kind == SkyPrize.Ring ? 3 :
                    item.kind == SkyPrize.Gold ? 6 : 15;
                HighwayCoin.CollectSky(point, amount);
            }
        }

        private const float ThreadSeconds = .5f, ThreadReach = 4.5f;
        /// The next ring in reach, while no rope hung behind it holds him back.
        private bool NextRing(Vector3 p, float within, out Vector3 gate, out float time)
        {
            gate = default; time = 0f;
            if (chainOver || velocity.z < 1f) return false;
            for (int i = routeCursor; i < skyRoute.Length; i++)
            {
                ref SkyPickup item = ref skyRoute[i];
                float ahead = item.position.z - p.z;
                if (ahead > velocity.z * within) return false;
                if (ahead <= 0f || item.taken || (item.kind != SkyPrize.Ring && item.kind != SkyPrize.Gold)) continue;
                if (attached >= 0 && poles[attached].z < item.position.z) return false;
                gate = item.position;
                time = ahead / velocity.z;
                return Mathf.Abs(gate.x - p.x) <= ThreadReach;
            }
            return false;
        }

        /// Bends the flight so his body goes through the middle of the ring. A late release leaves too little time.
        private void ThreadRing(Vector3 p, float dt)
        {
            if (!NextRing(p, ThreadSeconds, out var gate, out float time) || time < .012f) return;
            float ease = 1f - Mathf.Exp(-26f * Mathf.SmoothStep(0f, 1f, (ThreadSeconds - time) / .22f) * dt);
            velocity.x = Mathf.Lerp(velocity.x, Mathf.Clamp((gate.x - p.x) / time, -16f, 16f), ease);
            velocity.y = Mathf.Lerp(velocity.y, Mathf.Clamp((gate.y - .9f - p.y) / time, -15f, 15f), ease);
        }

        // Bias only the steering target for this frame. Never move a gate or overwrite finger input.
        private float GateSteerTarget(Vector3 p)
        {
            if (finalePlayed || chainOver) return desiredX;
            if (nineTails) return FoxSteerTarget(p);
            for (int i = routeCursor; i < skyRoute.Length; i++)
            {
                ref SkyPickup gate = ref skyRoute[i];
                float ahead = gate.position.z - p.z;
                if (ahead > 18f) break;
                if (ahead <= 0f || gate.taken || (gate.kind != SkyPrize.Ring && gate.kind != SkyPrize.Gold)) continue;
                float dx = gate.position.x - desiredX;
                if (dx * velocity.x < 0f && Mathf.Abs(desiredX - p.x) > .35f) break;
                float proximity = Mathf.InverseLerp(3f, 1.4f, Mathf.Abs(dx));
                float lead = Mathf.SmoothStep(0f, 1f, (18f - ahead) / 10f);
                return desiredX + Mathf.Clamp(dx * .32f, -.5f, .5f) * proximity * lead;
            }
            return desiredX;
        }

        private void StepSwing(ref Vector3 p, float dt, float realDt, float steerEase, float clearance, float limit, float steerTarget)
        {
            velocity.x = Mathf.Lerp(velocity.x, Mathf.Clamp((steerTarget - p.x) * 4.5f, -14f, 14f), steerEase);
            if (attached < 0)
            {
                freeAge += dt;
                velocity.y -= FreeGravity * dt;
            }
            else
            {
                hookAge += realDt;
                holdTime += realDt;
                velocity.y -= Gravity * dt;
                Vector3 gap = poles[attached] - p;
                gap.x = 0f;
                float length = Mathf.Max(.001f, gap.magnitude);
                Vector3 inward = gap / length;
                if (HookLatched)
                {
                    // Take up slack before shortening the loaded cable. Spring force only pulls.
                    float reel = Mathf.Lerp(5f, 13f, Mathf.Clamp01(holdTime / .65f));
                    ropeLength = Mathf.Max(MinRope, Mathf.Min(length, ropeLength - reel * dt));
                    float stretch = length - ropeLength;
                    if (stretch >= 0f)
                    {
                        float pull = 115f * stretch - 15f * Vector3.Dot(velocity, inward);
                        velocity += inward * (Mathf.Clamp(pull, 0f, 155f) * dt);
                    }
                    // Pump along the tangent on approach, letting speed bleed into height on exit.
                    if (gap.z > 0f && gap.y > 0f)
                        velocity += new Vector3(0f, -inward.z, inward.y) * (6f * dt);
                }
                if (velocity.z < cruise * Pace)
                    velocity.z = Mathf.MoveTowards(velocity.z, cruise * Pace, 12f * dt);
            }
            // Support both the cast and the airborne gap. Ease off downward speed before the
            // floor and let the initial takeoff rise naturally from the vehicle roof.
            // Brake over a band instead of switching gravity off at one fixed height.
            if (p.y < 7.4f && velocity.y < 0f)
            {
                float cushion = Mathf.SmoothStep(0f, 1f, (7.4f - p.y) / 2.3f);
                velocity.y = Mathf.MoveTowards(velocity.y, 0f, 140f * cushion * dt);
            }
            if (p.y < 5.6f)
                velocity.y += Mathf.Min(86f, (5.6f - p.y) * 64f) * dt;
            // Soft ceiling and forward recovery instead of clipping position or resetting momentum.
            if (p.y > 12f && velocity.y > 0f)
                velocity.y *= Mathf.Exp(-2.5f * (p.y - 12f) * dt);
            if (velocity.z < 14f) velocity.z = Mathf.MoveTowards(velocity.z, 14f, 45f * dt);
            ThreadRing(p, dt);
            velocity = Vector3.ClampMagnitude(velocity, limit);
            p += velocity * dt;
            if (p.y < clearance)
            {
                p.y = clearance;
                velocity.y = Mathf.Max(velocity.y, 0f);
            }
            p.x = Mathf.Clamp(p.x, -7.5f, 7.5f);
        }

        private void UpdateLandingGlide(Transform player, Vector3 p, bool land)
        {
            float realDt = Time.unscaledDeltaTime;
            glideAge += realDt;
            float t = Mathf.Clamp01(glideAge / 1.9f);
            freeAge = t * .8f;
            SetTimeScale(Mathf.Lerp(Time.timeScale, .85f, 1f - Mathf.Exp(-10f * realDt)));
            float dt = Time.deltaTime;
            float x = Mathf.MoveTowards(p.x, desiredX, 16f * realDt);
            Bank = Mathf.Lerp(Bank, Mathf.Clamp((x - p.x) / Mathf.Max(.001f, 12f * realDt), -1f, 1f),
                1f - Mathf.Exp(-12f * realDt));
            p.x = x;
            velocity.z = Mathf.Lerp(velocity.z, 24f, 1f - Mathf.Exp(-4f * dt));
            p.z += velocity.z * dt;
            p.y = Mathf.SmoothDamp(p.y, Mathf.SmoothStep(10.5f, 3.2f, Mathf.InverseLerp(.12f, .88f, t)), ref velocity.y, .35f, 25f, dt);
            player.position = p;
            player.rotation = Quaternion.Slerp(player.rotation, Quaternion.Euler(12f, Bank * 8f, -Bank * 30f),
                1f - Mathf.Exp(-10f * realDt));

            LandingRingCenter = new Vector3(x, .09f, p.z + Mathf.SmoothStep(16f, 5f, t));
            // Accept the visible roof before advancing the scan to another lane.
            if (land && HasRecentRoof(glideAge, LateCatch))
            {
                FinishSwing(recentTarget);
                return;
            }
            catchBuffer = land ? EarlyCatch : Mathf.Max(0f, catchBuffer - realDt);
            CurrentCatchCandidate = FindVehicleInLandingRing(LandingRingCenter, LandingRingRadius);
            RememberRoof(glideAge);
            // A swing always finds a roof in the end.
            if (t >= 1f || (catchBuffer > 0f && CurrentCatchCandidate != null))
                FinishSwing(CurrentCatchCandidate != null ? CurrentCatchCandidate : Controller.Traffic?.SkyLanding(p));
        }

        private void FinishSwing(BaseVehicle car)
        {
            IsSwinging = false;
            attached = -1;
            EndSwingInput();
            SetTimeScale(1f);
            if (car == null)
            {
                Controller.VisualAnimator?.CancelGrapple();
                Controller.TransitionToState(Controller.FallingState);
                return;
            }
            swingLanding = true;
            BeginDiveOntoVehicle(car);
        }
    }
}
