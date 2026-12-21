using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    public partial class SlowMoJumpingState
    {
        internal enum GrapplePhase { Fire, Latch, Land, SuperLaunch, ComboLand }
        internal static event System.Action<Vector3, GrapplePhase> GrappleMoment;
        internal const float LandingLead = 5f / 60f;

        // Rhythm swing. Press for each socket; release on gold to boost the
        // pendulum's momentum. Letting go just past the bottom of the arc is a Perfect release: a speed
        // boost, a short slow motion and coins. After the last pole the rider drops onto a car below.
        internal const int PoleCount = 8;
        private const float Gravity = 29f, MaxSpeed = 40f, HookFlight = .12f, FreeGravity = 22f;
        private const float PerfectFrom = -3f, PerfectTo = 54f, ChainSeconds = 12f, MinRope = 6.5f;
        private readonly Vector3[] poles = new Vector3[PoleCount];
        private Vector3 velocity, fireStart;
        private int attached = -1, lastPole, perfects, bestSwing;
        private bool swingLanding;
        private float boostLeft, flipLeft;
        internal bool SwingFlip => IsSwinging && !chainOver && flipLeft > 0f;
        internal int SwingCombo => perfects;
        internal bool HasBonusArc => bestSwing >= 4;
        internal bool SuperLaunching => IsSwinging && !chainOver && boostLeft > 0f;
        private float ropeLength, hookAge, chainAge, freeAge, slowUntil, cruise;
        private bool chainOver, ownSteer, prevHold, earnedPerfect, finalePlayed;
        private float holdTime, glideAge, goldGrace, pressBuffer;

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
        internal int NextPole => IsSwinging && attached < 0 && !chainOver && !finalePlayed ? FindPole(Controller.transform.position) : -1;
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
        internal float SwingProgress => SkyCast ? Mathf.InverseLerp(-50f, 60f, SwingAngle) : Mathf.Clamp01(freeAge / .8f);

        internal Vector3 HandPosition
        {
            get
            {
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
            boostLeft = flipLeft = 0f;
            chainAge = freeAge = 0f;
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
            BuildSkyRoute();
            int openingPole = FindPole(fireStart);
            if (openingPole >= 0) Attach(openingPole);
            HighwayActionDirector.RareMessage("HOLD TO HOOK  /  RELEASE ON GOLD", RareRideController.GrappleTint);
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
            lastPole = index;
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
            attached = -1;
            freeAge = goldGrace = 0f;
            if (!perfect) perfects = 0;
            if (perfect)
            {
                earnedPerfect = true;
                perfects++;
                // Aim for the next crest even on the descending edge of the gold window.
                float height = Controller.transform.position.y;
                float lift = Mathf.Sqrt(2f * FreeGravity * Mathf.Max(0f, 10.4f - height));
                velocity.y = Mathf.Clamp(Mathf.Max(velocity.y, lift), 4.5f, 14f);
                velocity.z = Mathf.Min(MaxSpeed, velocity.z * 1.06f);
                slowUntil = Time.unscaledTime + .19f;
                bool milestone = perfects > bestSwing;
                bestSwing = Mathf.Max(bestSwing, perfects);
                bool launch = milestone && perfects == 5;
                if (milestone && perfects == 3) flipLeft = .42f;
                if (milestone && perfects == 4) OpenBonusArc(Controller.transform.position);
                if (launch)
                {
                    boostLeft = .65f;
                    velocity.y = Mathf.Max(velocity.y, 16f);
                    velocity.z = Mathf.Max(velocity.z, 42f);
                }
                int coins = 2 * perfects;
                if (ScoreManager.Instance) ScoreManager.Instance.AddCoins(coins);
                string label = launch ? "SUPER LAUNCH" : milestone && perfects == 4 ? "GOLD TRAIL" :
                    milestone && perfects == 3 ? "SKY FLIP" : "PERFECT SWING";
                HighwayActionDirector.RareMessage($"{label} x{perfects}  +{coins}", new Color(1f, .85f, .2f));
                GrappleMoment?.Invoke(Controller.transform.position, launch ? GrapplePhase.SuperLaunch : GrapplePhase.Latch);
            }
            else
            {
                // Missing the beat costs the streak, never the flight.
                velocity.y = Mathf.Max(velocity.y, manual ? 4f : 6f);
            }
        }

        private void BeginFinale()
        {
            finalePlayed = true;
            if (attached >= 0) Release(false);
            // Let a recent x5 launch carry into the glide without a second impact.
            if (boostLeft > 0f) return;
            boostLeft = .56f;
            velocity.y = Mathf.Max(velocity.y, 14f);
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
                bool passed = i <= lastPole || dz < 0f || chainOver || finalePlayed;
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
            bool outOfRoad = attached < 0 && (lastPole == PoleCount - 1 || p.z > poles[PoleCount - 1].z + 6f);
            // Missing a full beat leads to a controlled landing, not a free ride down the route.
            if (!chainOver && !finalePlayed && !outOfRoad && attached < 0 && freeAge >= 1.25f
                && !pressed && pressBuffer <= 0f)
                finalePlayed = true;
            if (!chainOver && !finalePlayed && (chainAge >= ChainSeconds || outOfRoad))
                BeginFinale();
            if (!chainOver && finalePlayed && boostLeft <= 0f && flipLeft <= 0f)
            {
                chainOver = true;
                glideAge = freeAge = slowUntil = 0f;
                desiredX = p.x;
                velocity.y = Mathf.Clamp(velocity.y, -2f, 4f);
                Controller.Traffic?.PrepareSkyExit(p.z + Mathf.Lerp(velocity.z, 24f, .7f) - 6f, 1f);
                HighwayActionDirector.RareMessage("DRAG TO AIM  /  RELEASE TO LAND", RareRideController.GrappleTint);
                released = false;
            }

            if (chainOver)
            {
                UpdateLandingGlide(player, p, released);
                return;
            }
            if (attached >= 0)
            {
                // The cue and the input use the same window, including a short reaction allowance.
                goldGrace = GoldAngle ? .095f : Mathf.Max(0f, goldGrace - Time.unscaledDeltaTime);
                if (released) Release(true);
                else if (HookLatched && SwingAngle > PerfectTo && goldGrace <= 0f) Release(false);
            }
            else if (!finalePlayed)
            {
                // One press per throw. A held finger cannot chain through the late-release limit.
                if (pressed) pressBuffer = .45f;
                if (!hold) pressBuffer = 0f;
                if (pressBuffer > 0f && freeAge >= .14f && flipLeft <= 0f)
                {
                    int pole = FindPole(p);
                    if (pole >= 0) Attach(pole);
                }
                pressBuffer = Mathf.Max(0f, pressBuffer - Time.unscaledDeltaTime);
            }

            float targetScale = Time.unscaledTime < slowUntil ? .55f : 1f;
            float scale = Mathf.Lerp(Time.timeScale, targetScale, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            if (Time.timeScale != targetScale)
                SetTimeScale(Mathf.Abs(scale - targetScale) < .001f ? targetScale : scale);

            // Small spring steps without repeating frame-constant easing and speed limits.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt * 90f), 1, 16);
            float step = dt / steps;
            float realStep = Time.unscaledDeltaTime / steps;
            float steerEase = 1f - Mathf.Exp(-7.5f * step);
            float clearance = Mathf.SmoothStep(Mathf.Min(fireStart.y, 4f), 4f, chainAge / .45f);
            float limit = MaxSpeed + 8f * Mathf.SmoothStep(0f, 1f, boostLeft / .28f);
            for (int i = 0; i < steps; i++)
                StepSwing(ref p, step, realStep, steerEase, clearance, limit);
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
            // Fixed world positions. The path gently weaves between lanes, independent of steering.
            for (int i = 0; i < PoleCount - 1; i++)
            {
                Vector3 start = poles[i], end = poles[i+1];
                bool gold = i == 2 || i == 5;
                float span = end.z - start.z;
                // Put the gate near the crest of a normal throw, ahead of the next cast.
                float crest = Mathf.Clamp(cruise * .49f, span * .46f, span * .59f);
                float side = Mathf.Abs(start.x) < 1f ? ((i & 1) == 0 ? -1f : 1f) : Mathf.Sign(start.x);
                float startY = Mathf.Clamp(start.y - MinRope + .45f, 7.2f, 9.6f);
                float endY = Mathf.Clamp(end.y - MinRope + .45f, 7.2f, 9.6f);
                float peak = Mathf.Max(startY,endY) + (gold ? 2.7f : 1.65f);
                for (int j = 0; j < 4; j++)
                {
                    float distance = j == 3 ? Mathf.Lerp(crest, span, .54f) : Mathf.Lerp(2.5f, crest, j*.5f);
                    float t = distance <= crest ? distance / crest : (span - distance) / (span - crest);
                    float arc = t * (2f - t);
                    float height = Mathf.Lerp(distance <= crest ? startY : endY, peak, arc);
                    float z = start.z + distance;
                    skyRoute[4*i+j] = new SkyPickup
                    {
                        position = new Vector3(side * arc * (gold ? 2.4f : 1.15f), height, z),
                        kind = j != 2 ? SkyPrize.Coin : gold ? SkyPrize.Gold : SkyPrize.Ring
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
                    if (delta.sqrMagnitude > 2.4f * 2.4f) continue;
                }
                else
                {
                    float t = Mathf.Clamp01(Vector3.Dot(point - from, step) / lengthSq);
                    float reach = item.kind == SkyPrize.Bag ? 2.85f : 2f;
                    if ((from + step*t - point).sqrMagnitude > reach * reach) continue;
                }
                item.taken = true;
                int amount = item.kind == SkyPrize.Coin ? 1 : item.kind == SkyPrize.Ring ? 3 :
                    item.kind == SkyPrize.Gold ? 8 : 15;
                HighwayCoin.CollectSky(point, amount);
                if (item.kind == SkyPrize.Bag)
                    HighwayActionDirector.RareMessage("MONEY BAG  +15", new Color(1f,.83f,.2f));
            }
        }

        private void StepSwing(ref Vector3 p, float dt, float realDt, float steerEase, float clearance, float limit)
        {
            velocity.x = Mathf.Lerp(velocity.x, Mathf.Clamp((desiredX - p.x) * 4.5f, -14f, 14f), steerEase);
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
                if (velocity.z < cruise)
                    velocity.z = Mathf.MoveTowards(velocity.z, cruise, 12f * dt);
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
            velocity = Vector3.ClampMagnitude(velocity, limit);
            p += velocity * dt;
            if (p.y < clearance)
            {
                p.y = clearance;
                velocity.y = Mathf.Max(velocity.y, 0f);
            }
            p.x = Mathf.Clamp(p.x, -7.5f, 7.5f);
        }

        private void UpdateLandingGlide(Transform player, Vector3 p, bool released)
        {
            float realDt = Time.unscaledDeltaTime;
            glideAge += realDt;
            float t = Mathf.Clamp01(glideAge / 1.65f);
            freeAge = t * .8f;
            SetTimeScale(Mathf.Lerp(Time.timeScale, .85f, 1f - Mathf.Exp(-10f * realDt)));
            float dt = Time.deltaTime;
            float x = Mathf.MoveTowards(p.x, desiredX, 16f * realDt);
            Bank = Mathf.Lerp(Bank, Mathf.Clamp((x - p.x) / Mathf.Max(.001f, 12f * realDt), -1f, 1f),
                1f - Mathf.Exp(-12f * realDt));
            p.x = x;
            velocity.z = Mathf.Lerp(velocity.z, 24f, 1f - Mathf.Exp(-4f * dt));
            p.z += velocity.z * dt;
            p.y = Mathf.SmoothDamp(p.y, Mathf.SmoothStep(7f, 3.2f, t), ref velocity.y, .35f, 25f, dt);
            player.position = p;
            player.rotation = Quaternion.Slerp(player.rotation, Quaternion.Euler(12f, Bank * 8f, -Bank * 30f),
                1f - Mathf.Exp(-10f * realDt));

            LandingRingCenter = new Vector3(x, .09f, p.z + Mathf.SmoothStep(16f, 5f, t));
            // Accept the visible roof before advancing the scan to another lane.
            if (released && HasRecentRoof(glideAge, LateCatch))
            {
                FinishSwing(recentTarget);
                return;
            }
            catchBuffer = released ? EarlyCatch : Mathf.Max(0f, catchBuffer - realDt);
            CurrentCatchCandidate = FindVehicleInLandingRing(LandingRingCenter, LandingRingRadius);
            RememberRoof(glideAge);
            if (t >= 1f || (catchBuffer > 0f && CurrentCatchCandidate != null))
                FinishSwing(CurrentCatchCandidate);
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
