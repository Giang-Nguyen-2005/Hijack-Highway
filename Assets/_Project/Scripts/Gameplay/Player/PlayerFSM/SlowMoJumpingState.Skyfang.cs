using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Mechanics;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Audio;
using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    /// <summary>
    /// Skyfang Striker's wingsuit skill, about ten seconds long. Release dives onto the car in the ring, dragging steers.
    ///   Launch, Swoop : she flies while the shadow of a shark hunts under the road.
    ///   Dive, Hit     : a short wind-up, the drop, and a hit stop on the crushed roof. The first hit throws her back into the air (Vault).
    ///   Leap          : after the second hit it gets dark, the shark breaks the road, swallows the car and she lands on its back.
    ///   Ride          : dragging steers the shark, which bites the cars in its way, four at most.
    ///   Toss          : it throws her onto a car ahead and dives back under the road.
    /// She cannot miss: when the time to aim runs out she dives by herself, and the last landing is chosen for her.
    /// Phases are timed in real time; the world is slowed around them with the time scale. SkyfangHunt.cs moves the shark and the camera.
    /// </summary>
    public partial class SlowMoJumpingState
    {
        private enum SkyfangPhase { None, Launch, Swoop, Dive, Hit, Vault, Leap, Ride, Toss }
        /// The clip she plays; the controller holds a state "Skyfang_" + name for each.
        internal enum SkyfangMove { None, HuntGlide, HuntDive, HuntVault, HuntRise, HuntSurf, HuntBiteL, HuntBiteR, HuntToss }

        private const float SkyLaunchSeconds = .56f, SkyFirstSwoop = 2.8f, SkyNextSwoop = 2.0f;
        private const float SkyWindUp = .24f, SkyDrop = .32f, SkyHitStop = .14f, SkyVaultSeconds = .58f;
        private const float SkyRideSeconds = 4.6f, SkyRideSpeed = 38f, SkyTossSeconds = .85f, SkyCruise = 12f;
        private const int SkyStrikes = 2, SkyBites = 4;

        private readonly SkyfangHunt hunt = new();
        private bool skyfangFlight, skyfangLanding, exitSeeded, leapBroke, leapShut;
        private SkyfangPhase skyfangPhase;
        private int strikes, bites, preyVersion;
        private float skyfangAge, phaseAge, wingOpenAge, swoopLeft, dipAge, dropSeconds, rideAge, biteBeat, preySide;
        private Vector3 skyVel, dropFrom, hitAnchor, preyScale;
        private Quaternion preyTurn;
        private BaseVehicle prey;                                     // the car being dived on, crushed or bitten
        private bool cut;
        private Vector3 preyAt;                                       // where a held car would be on the road
        private bool preyHeld;                                        // its scale and turn are ours until it is let go

        internal SkyfangHunt Hunt => hunt;
        internal bool IsSkyfangFlight => skyfangFlight;
        internal bool IsSkyfangSwoop => skyfangFlight && skyfangPhase == SkyfangPhase.Swoop;
        /// Wings spread in the air, on her own or between two plunges.
        internal bool IsSkyfangGliding => skyfangFlight && (skyfangPhase == SkyfangPhase.Swoop || skyfangPhase == SkyfangPhase.Vault);
        internal bool IsSkyfangRiding => skyfangFlight && skyfangPhase == SkyfangPhase.Ride;
        internal bool IsSkyfangDive => skyfangFlight && skyfangPhase == SkyfangPhase.Dive;
        internal bool IsSkyfangFinalDrop => skyfangFlight && skyfangPhase == SkyfangPhase.Toss;
        /// On the shark, or in the air while it leaps: nothing can touch her.
        internal bool IsSkyfangBreach => skyfangFlight && (skyfangPhase == SkyfangPhase.Leap || skyfangPhase == SkyfangPhase.Ride);
        private bool SkyfangSteers => skyfangPhase != SkyfangPhase.Dive && skyfangPhase != SkyfangPhase.Hit && skyfangPhase != SkyfangPhase.Toss &&
            (skyfangPhase != SkyfangPhase.Leap || hunt.Beat > SkyfangHunt.SnapBeat);
        internal SkyfangMove Move { get; private set; }
        internal int MoveStamp { get; private set; }
        internal float SkyfangWingOpenAge => wingOpenAge;
        /// 0 folded .. 1 spread, before the little spring when they snap open.
        internal float SkyfangWings
        {
            get
            {
                switch (skyfangPhase)
                {
                    case SkyfangPhase.Launch: return phaseAge > .16f ? 1f : 0f;
                    case SkyfangPhase.Swoop: return 1f;
                    case SkyfangPhase.Dive: return Mathf.Clamp01(1f - (phaseAge - .05f) / .13f);
                    case SkyfangPhase.Vault: return phaseAge > .30f ? 1f : 0f;
                    case SkyfangPhase.Leap: return hunt.Beat < 130f ? 0f : 1f - SkyfangHunt.Ease(174f, 186f, hunt.Beat);
                    default: return 0f;
                }
            }
        }

        /// How hard the air rushes past in the drop, for the speed lines.
        internal float SkyfangRush => skyfangPhase == SkyfangPhase.Dive && dropSeconds > 0f ? Mathf.Clamp01((phaseAge - SkyWindUp) / .10f) : 0f;

        private void Play(SkyfangMove move) { Move = move; MoveStamp++; }
        private void Enter(SkyfangPhase phase) { skyfangPhase = phase; phaseAge = 0f; }

        private bool TryBeginSkyfangFlight()
        {
            var traffic = Controller.Traffic;
            if (IsRush || IsSwinging || explicitTarget != null || wingRank <= 0 || traffic == null ||
                !RunnerLooks.HasSkyfangWings(RunnerLooks.Selected) ||
                HighwayActionDirector.Instance?.JunctionLive == true) return false;

            traffic.UseWings();
            skyfangFlight = true;
            skyfangLanding = exitSeeded = leapBroke = leapShut = preyHeld = false;
            strikes = bites = 0;
            skyfangAge = wingOpenAge = rideAge = 0f;
            swoopLeft = SkyFirstSwoop;
            dipAge = biteBeat = 99f;
            prey = null;
            Enter(SkyfangPhase.Launch);
            Play(SkyfangMove.None);
            float pace = abandonedVehicle != null ? abandonedVehicle.CurrentForwardSpeed : 20f;
            skyVel = new Vector3(0f, 0f, Mathf.Clamp(pace + 3f, 22f, 34f));
            SetTimeScale(1f);
            desiredX = startJumpPos.x;
            LandingRingCenter = new Vector3(startJumpPos.x, .09f, startJumpPos.z + 7.4f);
            hunt.Begin(startJumpPos);
            var lens = Camera.main;
            if (lens != null) hunt.TakeCamera(lens.transform.position, lens.transform.forward, lens.fieldOfView, startJumpPos.z, pace);
            SubscribeInput();
            AudioService.Shark("Launch", .55f);
            return true;
        }

        private void ClearSkyfangState()
        {
            LetGo();
            prey = null;
            if (skyfangFlight && !hunt.Sinking) hunt.Stop();          // after a toss the shark finishes its dive on its own
            skyfangFlight = skyfangLanding = false;
            Enter(SkyfangPhase.None);
            Play(SkyfangMove.None);
        }

        private void UpdateSkyfangFlight()
        {
            float real = Mathf.Min(.05f, Time.unscaledDeltaTime), world = Mathf.Min(.05f, Time.deltaTime);
            skyfangAge += real;
            phaseAge += real;
            if (SkyfangWings > .5f) wingOpenAge += real; else wingOpenAge = 0f;
            switch (skyfangPhase)
            {
                case SkyfangPhase.Launch: SkyLaunch(real); break;
                case SkyfangPhase.Swoop: SkySwoop(real); break;
                case SkyfangPhase.Dive: SkyDive(real, world); break;
                case SkyfangPhase.Hit: SkyHit(real); break;
                case SkyfangPhase.Vault: SkyVault(real); break;
                case SkyfangPhase.Leap: SkyLeap(real, world); break;
                case SkyfangPhase.Ride: SkyRide(real, world); break;
            }
        }

        private void SkyPace(float scale) { if (Mathf.Abs(Time.timeScale - scale) > .001f) SetTimeScale(scale); }

        // ------------------------------------------------------------------ flying
        private void Glide(float y, float speed, float dt)
        {
            var player = Controller.transform;
            var p = player.position;
            float dx = desiredX - p.x;
            Bank = Mathf.Lerp(Bank, Mathf.Clamp(dx * 1.2f, -1f, 1f), 1f - Mathf.Exp(-13f * dt));
            skyVel.z = Mathf.Lerp(skyVel.z, speed, 1f - Mathf.Exp(-4.5f * dt));
            p = new Vector3(Mathf.MoveTowards(p.x, desiredX, 16.5f * dt), y, p.z + skyVel.z * dt);
            player.position = p;
            player.rotation = Quaternion.Slerp(player.rotation, Quaternion.Euler(0f, Bank * 11f, -Bank * 24f), 1f - Mathf.Exp(-12f * dt));
            LandingRingCenter = new Vector3(p.x, .09f, p.z + 7.4f);
            hunt.Prowl(new Vector3(p.x, 0f, p.z + 5.2f), skyVel.z, strikes == 0 ? .50f : .62f, dt);
        }

        // The lens keeps one height, under the lowest gantry (15.8 m), and she rises and falls in front of it.
        private Vector3 FlightAnchor { get { var p = Controller.transform.position; return new Vector3(p.x, SkyCruise, p.z); } }

        private void FilmFlight(float time, float dt) =>
            hunt.Film(0, FlightAnchor, new Vector3(.3f, 2.2f, -11.4f), new Vector3(0f, -8.2f, 14f), 65f, -Bank * 2.2f, time, dt);

        private void SkyLaunch(float dt)
        {
            SkyPace(1f);
            float u = Mathf.Clamp01(phaseAge / SkyLaunchSeconds);
            Glide(Mathf.Lerp(startJumpPos.y, SkyCruise, 1f - Mathf.Pow(1f - u, 2.3f)), 30f, dt);
            if (Move == SkyfangMove.None && phaseAge > .14f) Play(SkyfangMove.HuntGlide);
            FilmFlight(.40f, dt);
            if (u >= 1f) BeginSwoop();
        }

        private void BeginSwoop()
        {
            Enter(SkyfangPhase.Swoop);
            skyVel.y = 0f;
            dipAge = 99f;
        }

        private void SkySwoop(float dt)
        {
            SkyPace(1f);
            swoopLeft -= dt;
            dipAge += dt;
            float height = SkyCruise + .14f * Mathf.Sin(skyfangAge * 4f);
            if (dipAge < .28f) height -= 1.1f * Mathf.Sin(dipAge / .28f * Mathf.PI);
            Glide(Mathf.SmoothDamp(Controller.transform.position.y, height, ref skyVel.y, .10f, 30f, dt), strikes == 0 ? 30f : 33f, dt);
            FilmFlight(.28f, dt);
            CurrentCatchCandidate = FindVehicleInLandingRing(LandingRingCenter, LandingRingRadius + 1.2f);
            RememberRoof(skyfangAge);
            if (swoopLeft > 0f) return;
            // Time to aim is over: she takes the car in the ring, or the nearest one ahead.
            var target = CurrentCatchCandidate != null ? CurrentCatchCandidate : NearestAhead(3f, 26f, 9f);
            if (target != null) BeginSkyDive(target);
        }

        private void HandleSkyfangRelease()
        {
            if (!skyfangFlight || isDiving || skyfangPhase != SkyfangPhase.Swoop || phaseAge < .08f) return;
            var target = CurrentCatchCandidate;
            if (target == null && HasRecentRoof(skyfangAge, .16f)) target = recentTarget;
            if (Free(target)) BeginSkyDive(target);
            else if (dipAge > .28f) dipAge = 0f;                      // nothing under her: a small dip answers the finger
        }

        private bool Free(BaseVehicle v) => v != null && v.isActiveAndEnabled && v.CanBeHijacked && !v.Wrecked && !v.IsPlayerHijacked &&
            v != abandonedVehicle && !(v.TryGetComponent<RodeoCaptureTag>(out var tag) && tag.IsActiveCaptureTarget);

        private static Vector3 Roof(BaseVehicle v) => v.RoofPivot != null ? v.RoofPivot.position : v.transform.position + Vector3.up * 1.4f;

        /// The free car closest to a distance ahead of her.
        private BaseVehicle NearestAhead(float from, float to, float best)
        {
            var cars = Controller.Traffic?.Vehicles;
            if (cars == null) return null;
            var p = Controller.transform.position;
            BaseVehicle pick = null;
            float cost = float.MaxValue;
            for (int i = 0; i < cars.Count; i++)
            {
                var v = cars[i];
                if (!Free(v) || v.IsRampAirborne) continue;
                var gap = v.transform.position - p;
                if (gap.z < from || gap.z > to || HighwayActionDirector.Instance?.Reserved(v.transform.position.z) == true) continue;
                float c = Mathf.Abs(gap.z - best) + Mathf.Abs(gap.x) * .8f;
                if (c < cost) { cost = c; pick = v; }
            }
            return pick;
        }

        // ------------------------------------------------------------------ dive and hit
        private void Take(BaseVehicle v)
        {
            LetGo();
            prey = v;
            preyVersion = v != null ? v.SpawnVersion : 0;
            cut = false;
        }
        private bool PreyValid => prey != null && prey.isActiveAndEnabled && prey.SpawnVersion == preyVersion && !prey.Wrecked;

        private void Hold()
        {
            if (preyHeld || !PreyValid) return;
            preyHeld = true;
            preyScale = prey.transform.localScale;
            preyTurn = prey.transform.rotation;
            preyAt = prey.transform.position;
        }
        private void LetGo()
        {
            if (preyHeld && prey != null && prey.SpawnVersion == preyVersion)
            {
                prey.transform.localScale = preyScale;
                prey.transform.rotation = preyTurn;
            }
            preyHeld = false;
        }

        private void BeginSkyDive(BaseVehicle target)
        {
            Take(target);
            CurrentCatchCandidate = target;
            Enter(SkyfangPhase.Dive);
            dropSeconds = 0f;
            Play(SkyfangMove.HuntDive);
        }

        private void SkyDive(float real, float world)
        {
            var player = Controller.transform;
            if (!PreyValid)
            {
                Take(null);
                CurrentCatchCandidate = null;
                swoopLeft = Mathf.Max(swoopLeft, .8f);
                BeginSwoop();
                Play(SkyfangMove.HuntGlide);
                return;
            }
            var roof = Roof(prey);
            LandingRingCenter = new Vector3(roof.x, .09f, roof.z);
            hunt.Focus = roof;
            hunt.Prowl(new Vector3(roof.x, 0f, roof.z + 2.8f), prey.CurrentForwardSpeed * Time.timeScale, strikes == 0 ? .50f : .62f, real);
            if (phaseAge < SkyWindUp)
            {
                // Hang for a moment, chest up, arm cocked.
                SkyPace(Mathf.Lerp(1f, .34f, Mathf.Clamp01(phaseAge / .08f)));
                float u = phaseAge / SkyWindUp;
                player.position += new Vector3(0f, 1.5f * (1f - u) * real / SkyWindUp, skyVel.z * world);
                player.rotation = Quaternion.Slerp(player.rotation, Quaternion.identity, 1f - Mathf.Exp(-16f * real));
                hunt.Film(0, FlightAnchor, new Vector3(.4f, 2.4f, -9.4f), new Vector3(0f, -8.8f, 11f), 60f, 0f, .18f, real);
                return;
            }
            if (dropSeconds <= 0f)
            {
                dropFrom = player.position;
                dropSeconds = SkyDrop + .008f * Mathf.Max(0f, (roof - dropFrom).magnitude - 10f);
                AudioService.Shark("Whoosh", .8f, .95f + .1f * strikes);
            }
            SkyPace(1f);
            float t = Mathf.Clamp01((phaseAge - SkyWindUp) / dropSeconds);
            player.position = new Vector3(Mathf.Lerp(dropFrom.x, roof.x, t), Mathf.Lerp(dropFrom.y, roof.y, Mathf.Pow(t, 2.1f)), Mathf.Lerp(dropFrom.z, roof.z, Mathf.Pow(t, 1.5f)));
            player.rotation = Quaternion.identity;
            var road = new Vector3(roof.x * .9f, 0f, roof.z);
            hunt.Film(1, road, new Vector3(.8f, 9.0f, -11.2f), new Vector3(0f, 1.8f, 2.2f), 70f, 0f, .24f, real);
            if (t >= 1f) Strike(roof);
        }

        private void Strike(Vector3 roof)
        {
            strikes++;
            hitAnchor = roof;
            desiredX = roof.x;
            Bank = 0f;
            Hold();
            bool last = strikes >= SkyStrikes;
            Crush(1f);
            HighwayCoin.CollectSky(roof, last ? 8 : 6);
            hunt.Kick(last ? 1.6f : 1.4f, roof, 1f);
            // A tall burst from under the car, and a low wave racing out along the road.
            var under = new Vector3(roof.x, 0f, prey.transform.position.z);
            hunt.Splash(under, last ? 3.1f : 2.9f, last ? 2.5f : 2.3f, 18, 20, prey.CurrentForwardSpeed, 1.15f);
            hunt.Splash(under, last ? 3.7f : 3.5f, .8f, 14, 0, prey.CurrentForwardSpeed, 1.55f);
            AudioService.Shark("Hit", last ? 1f : .8f, last ? .92f : 1.06f, .35f);
            Buzz(true);
            CurrentCatchCandidate = null;
            Enter(last ? SkyfangPhase.Leap : SkyfangPhase.Hit);
            if (!last) { Play(SkyfangMove.HuntVault); return; }
            Play(SkyfangMove.HuntRise);
            hunt.Beat = SkyfangHunt.HitBeat;
            hunt.Stage = new Vector3(roof.x, 0f, roof.z);
            hunt.StageSpeed = prey.CurrentForwardSpeed;
        }

        /// Roof pressed in, sides pushed out. 1 right at the hit, easing to 0.
        private void Crush(float fresh)
        {
            if (preyHeld && PreyValid)
                prey.transform.localScale = Vector3.Scale(preyScale, new Vector3(1.04f + .17f * fresh, .74f - .17f * fresh, 1.02f + .10f * fresh));
        }

        private void SkyHit(float real)
        {
            SkyPace(.05f);
            if (PreyValid) hitAnchor = Roof(prey);
            Controller.transform.SetPositionAndRotation(hitAnchor, Quaternion.identity);
            FilmHit(real);
            hunt.Prowl(new Vector3(hitAnchor.x, 0f, hitAnchor.z + 2.8f), 0f, .62f, real);
            if (phaseAge < SkyHitStop) return;
            if (PreyValid) { var car = prey; LetGo(); car.SmashAway(new Vector3(hitAnchor.x - Mathf.Sign(hitAnchor.x + .01f) * -.6f, 0f, hitAnchor.z)); }
            Take(null);
            SkyPace(1f);
            Enter(SkyfangPhase.Vault);
            AudioService.Shark("Whoosh", .35f, .7f);
        }

        private void FilmHit(float real) =>
            hunt.Film(1, new Vector3(hitAnchor.x * .9f, 0f, hitAnchor.z), new Vector3(.8f, 6.2f, -9.2f), new Vector3(0f, 1.7f, 1.2f), 54f, 0f, .13f, real);

        private void SkyVault(float dt)
        {
            SkyPace(1f);
            float u = Mathf.Clamp01(phaseAge / SkyVaultSeconds);
            Glide(Mathf.Lerp(hitAnchor.y, SkyCruise, 1f - Mathf.Pow(1f - u, 2.6f)) + .7f * Mathf.Sin(u * Mathf.PI) * u, 32f, dt);
            FilmFlight(.36f, dt);                                     // she shoots up first, the lens catches up
            if (u < 1f) return;
            swoopLeft = SkyNextSwoop;
            Play(SkyfangMove.HuntGlide);
            BeginSwoop();
        }

        // ------------------------------------------------------------------ the leap
        private void SkyLeap(float real, float world)
        {
            hunt.StepLeap(real);
            SkyPace(hunt.WorldPace);
            float beat = hunt.Beat;
            if (!leapShut && PreyValid && beat < 132f)
            {
                hunt.Stage = new Vector3(prey.transform.position.x, 0f, prey.transform.position.z);
                hunt.StageSpeed = prey.CurrentForwardSpeed;
                Crush(Mathf.Exp(-(beat - SkyfangHunt.HitBeat) * .10f));
            }
            else hunt.Stage.z += hunt.StageSpeed * world;
            hunt.Prowl(hunt.Stage + Vector3.forward * 3.2f, hunt.StageSpeed * Time.timeScale, Mathf.Lerp(.62f, 1.10f, SkyfangHunt.Ease(97f, 132f, beat)), real);

            float roof = PreyValid && beat < 100f ? Roof(prey).y : hitAnchor.y;
            hitAnchor.y = roof;
            var p = hunt.Stage + hunt.RiderInLeap(roof, out var slope);
            Controller.transform.SetPositionAndRotation(p, Quaternion.Euler(-slope.x, slope.y, slope.z));
            LandingRingCenter = new Vector3(p.x, .09f, p.z + 8f);

            if (beat < 101f) { hitAnchor.x = hunt.Stage.x; hitAnchor.z = hunt.Stage.z; FilmHit(real); }
            else if (beat < 120f) FilmLeap(new Vector3(.8f, 7.6f, -13.2f), new Vector3(0f, 1.6f, 3.6f), 58f, .26f, real);
            else if (beat < 162f) FilmLeap(new Vector3(.8f, 4.9f, -15.2f), new Vector3(0f, 5.2f, 1.8f), 64f, .32f, real);
            else FilmLeap(new Vector3(.7f, 8.2f, -9.4f), new Vector3(0f, 3.4f, 11f), 60f, .36f, real);

            if (!leapBroke && beat >= 98f && beat - real * 60f < 98f) AudioService.Shark("Rumble", .75f, 1f, .6f);
            if (!leapBroke && beat >= SkyfangHunt.RiseBeat)
            {
                leapBroke = true;
                Sweep(hunt.Stage.x, hunt.Stage.z - 17f, hunt.Stage.z + 7f, 3.2f);     // nothing stands between the lens and the shark
                Sweep(hunt.Stage.x, hunt.Stage.z - 20f, hunt.Stage.z + 2f, 5.6f);
                hunt.Splash(hunt.Stage + Vector3.forward * .6f, 3.1f, 2.2f, 21, 30, hunt.StageSpeed);
                hunt.Kick(.55f, hunt.Stage);
                AudioService.Shark("Breach", 1f, 1f, .8f);
                Buzz(true);
                HighwayActionDirector.RareMessage("SHARK BREACH  /  DRAG TO BITE", new Color(.32f, .96f, 1f));
            }
            if (!leapShut && beat >= SkyfangHunt.SnapBeat)
            {
                leapShut = true;
                var mouth = hunt.Stage + hunt.At(.06f, 0f, 0f);
                Swallow(mouth, 8);
                hunt.Kick(1.1f, mouth);
                AudioService.Shark("Bite", 1f, .86f);
            }
            if (beat >= 180f) Sweep(hunt.Stage.x, hunt.Stage.z + 10f, hunt.Stage.z + 27f, 3.0f);
            if (beat < SkyfangHunt.BackBeat) return;

            hunt.BeginRide();
            hunt.Splash(hunt.Stage + Vector3.forward * 20.5f, 3.2f, 2.0f, 15, 26, hunt.StageSpeed * .3f);
            hunt.Kick(.6f, hunt.Stage + hunt.Nose);
            AudioService.Shark("Splash", .9f);
            Buzz(false);
            desiredX = Mathf.Clamp(desiredX, -5.7f, 5.7f);
            biteBeat = 99f;
            rideAge = 0f;
            Enter(SkyfangPhase.Ride);
        }

        private void FilmLeap(Vector3 eye, Vector3 look, float fov, float time, float dt) =>
            hunt.Film(1, new Vector3(hunt.Stage.x * .9f, 0f, hunt.Stage.z), eye, look, fov, 0f, time, dt);

        /// The car goes down the throat: it counts as smashed, then drops out of sight under the road.
        private void Swallow(Vector3 mouth, int chips)
        {
            if (!PreyValid) { Take(null); return; }
            var car = prey;
            hunt.Break(mouth, new Vector3(0f, 0f, 3f), PaintOf(car), chips, hunt.StageSpeed);
            HighwayCoin.CollectSky(mouth, 5);
            LetGo();
            Take(null);
            car.SmashAway(mouth);
            car.transform.position += Vector3.down * 60f;
        }

        private static Color PaintOf(BaseVehicle car)
        {
            var skin = car.GetComponentInChildren<MeshRenderer>();
            var paint = skin != null ? skin.sharedMaterial : null;
            return paint != null && paint.HasProperty("_BaseColor") ? paint.GetColor("_BaseColor").linear : new Color(.85f, .55f, .12f);
        }

        /// Cars the body would run through are pushed aside, ramps and roadblocks go under.
        private void Sweep(float x, float from, float to, float half)
        {
            var cars = Controller.Traffic?.Vehicles;
            if (cars == null) return;
            Controller.Traffic.SinkProps(x, from, to, half);
            for (int i = 0; i < cars.Count; i++)
            {
                var v = cars[i];
                if (v == null || v == prey || !v.isActiveAndEnabled || v.Wrecked || v.IsPlayerHijacked ||
                    v.TryGetComponent<RodeoCaptureTag>(out var tag) && tag.IsActiveCaptureTarget) continue;
                var p = v.transform.position;
                if (p.z > from && p.z < to && Mathf.Abs(p.x - x) < half) v.SmashAway(new Vector3(x, 0f, p.z));
            }
        }

        // ------------------------------------------------------------------ the ride. Beats are counted from the bite: negative before it
        private static readonly float[] BiteJaw = { -24, 0, -12, 1f, -5, 1.08f, 0, -.04f, 5, 0 };
        private static readonly float[] BiteTurn = { -22, 0, -13, -.34f, -5, .72f, 0, .90f, 8, .74f, 22, 0 };
        private static readonly float[] BiteRoll = { -22, 0, -13, -.20f, -1, .54f, 18, 0 };
        private static readonly float[] BiteRise = { -16, .5f, 0, 1.9f, 16, .5f };

        private void SkyRide(float real, float world)
        {
            rideAge += world;
            hunt.Stage.z += hunt.StageSpeed * world;
            float speed = SkyRideSpeed - hunt.StageSpeed, noseX = hunt.Stage.x + hunt.Nose.x, noseZ = hunt.Stage.z + hunt.Nose.z;
            bool done = rideAge >= SkyRideSeconds;

            if (prey != null && !PreyValid) { Take(null); biteBeat = 99f; }
            if (prey == null && !done && bites < SkyBites && biteBeat > 34f && rideAge > .45f) FindPrey(noseX, noseZ);
            float aim = Mathf.Clamp(desiredX + 1.1f * Mathf.Sin(rideAge * 3.1f), -5.7f, 5.7f);   // between bites it weaves, so the swimming shows
            if (prey != null)
            {
                if (preyHeld) preyAt.z += prey.CurrentForwardSpeed * world;
                var car = preyHeld ? preyAt : prey.transform.position;
                float left = (car.z - 1f - noseZ) / Mathf.Max(6f, SkyRideSpeed - prey.CurrentForwardSpeed);
                biteBeat = -60f * left;
                // Swings out first and comes in from the side, so the open mouth shows past the back.
                aim = car.x - preySide * Mathf.Lerp(3.0f, 2.1f, SkyfangHunt.Ease(-14f, -3f, biteBeat));
                if (biteBeat >= -9f) Hold();
                if (biteBeat >= 0f)
                {
                    biteBeat = 0f;
                    bites++;
                    var mouth = hunt.Stage + hunt.At(.06f, 0f, -.02f);
                    Swallow(mouth, 9 + bites);
                    hunt.Kick(.65f + .1f * bites, mouth);
                    hunt.Splash(new Vector3(car.x, 0f, car.z + .5f), 1.8f + .25f * bites, 1.6f + .3f * bites, 13, 16, hunt.StageSpeed * .3f);
                    AudioService.Shark("Bite", .75f + .08f * bites, .94f + .08f * bites);
                    Buzz(bites >= SkyBites);
                    desiredX = car.x;
                }
            }
            else if (biteBeat < 90f) biteBeat += real * 60f;
            SkyPace(biteBeat >= 0f && biteBeat < 5f ? .12f : 1f);

            float ease = 1f - Mathf.Exp(-26f * real), lean = prey == null && biteBeat > 22f ? Mathf.Clamp((desiredX - noseX) * .10f, -.28f, .28f) : 0f;
            hunt.Jaw = Mathf.Lerp(hunt.Jaw, SkyfangHunt.Key(biteBeat, BiteJaw), Mathf.Max(ease, biteBeat >= 0f && biteBeat < 5f ? .7f : 0f));
            hunt.Turn = Mathf.Lerp(hunt.Turn, SkyfangHunt.Key(biteBeat, BiteTurn) * preySide + lean, ease);
            hunt.Roll = Mathf.Lerp(hunt.Roll, SkyfangHunt.Key(biteBeat, BiteRoll) * preySide + lean * .6f, ease);
            hunt.Wag = Mathf.MoveTowards(hunt.Wag, .85f, real * 1.5f);
            hunt.SwimOn(aim, SkyfangHunt.Key(biteBeat, BiteRise) + .12f * Mathf.Sin(rideAge * 7f), speed, world);
            hunt.Lay();
            Sweep(noseX, noseZ - 9f, noseZ + (prey != null ? -1f : .6f), 2.7f);

            // Her moves on its back: she cocks the arm on the far side and cuts as the jaws shut.
            if (prey != null && biteBeat > -10f && !cut)
            {
                cut = true;
                Play(preySide < 0f ? SkyfangMove.HuntBiteL : SkyfangMove.HuntBiteR);
            }
            else if (prey == null && biteBeat > 22f && phaseAge > .14f && Move != SkyfangMove.HuntSurf) Play(SkyfangMove.HuntSurf);

            var seat = hunt.Stage + hunt.BackSeat(out var slope);
            Controller.transform.SetPositionAndRotation(seat, Quaternion.Euler(-slope.x, slope.y, slope.z));
            Bank = Mathf.Clamp((desiredX - noseX) * .5f, -1f, 1f);
            LandingRingCenter = new Vector3(seat.x, .09f, seat.z + 8f);
            float middle = noseX * .55f + seat.x * .45f;
            hunt.Film(2, new Vector3(middle * .72f, 0f, seat.z), new Vector3(.4f, 8.0f, -11.8f), new Vector3(0f, 1.6f, 9f), 59f, -Bank * 1.8f, .34f, real);

            if (!exitSeeded && rideAge > SkyRideSeconds - 1.2f)
            {
                exitSeeded = true;
                Controller.Traffic?.PrepareSkyExit(seat.z + SkyRideSpeed * 1.2f + 26f, 2f);
            }
            if (!done || prey != null || biteBeat < 14f) return;
            var car2 = NearestAhead(14f, 52f, 27f);
            if (car2 != null) BeginToss(car2);
            else if (rideAge > SkyRideSeconds + 3f) Controller.TransitionToState(Controller.FallingState);
        }

        private void FindPrey(float noseX, float noseZ)
        {
            var cars = Controller.Traffic?.Vehicles;
            if (cars == null) return;
            BaseVehicle best = null;
            float cost = float.MaxValue;
            for (int i = 0; i < cars.Count; i++)
            {
                var v = cars[i];
                if (!Free(v)) continue;
                var p = v.transform.position;
                float left = (p.z - 1f - noseZ) / Mathf.Max(6f, SkyRideSpeed - v.CurrentForwardSpeed) * 60f;
                if (left < 13f || left > 25f || Mathf.Abs(p.x - desiredX) > 2.6f) continue;
                float c = left + Mathf.Abs(p.x - desiredX) * 6f;
                if (c < cost) { cost = c; best = v; }
            }
            if (best == null) return;
            Take(best);
            float gap = best.transform.position.x - noseX;
            preySide = Mathf.Abs(gap) > .8f ? Mathf.Sign(gap) : best.transform.position.x > 0f ? 1f : -1f;
        }

        // ------------------------------------------------------------------ off the shark and onto a car
        private void BeginToss(BaseVehicle target)
        {
            Enter(SkyfangPhase.Toss);
            skyfangLanding = true;
            hunt.BeginSink();
            Play(SkyfangMove.HuntToss);
            AudioService.Shark("Toss", .8f);
            BeginDiveOntoVehicle(target);
            diveDuration = SkyTossSeconds;
            diveArch = 5.4f;
        }

        /// Called while the shared landing dive carries her: the lens glides back to where it rides.
        private void FollowToss()
        {
            phaseAge += Mathf.Min(.05f, Time.unscaledDeltaTime);
            var lens = CameraController.Instance;
            if (lens == null) return;
            var eye = lens.HomeOffset;
            var p = Controller.transform.position;
            hunt.Film(SkyfangHunt.HomeShot, new Vector3(p.x, Mathf.Min(p.y, 1.6f), p.z), eye, eye + lens.HomeForward * 26f, lens.HomeFov, 0f, .5f, Mathf.Min(.05f, Time.unscaledDeltaTime));
        }

        /// The held car is posed after its own update: crushed on the road, then sliding into the mouth.
        internal void PoseHeldCar()
        {
            if (!skyfangFlight || !preyHeld || !PreyValid) return;
            float u;
            Vector3 from;
            if (skyfangPhase == SkyfangPhase.Leap)
            {
                if (hunt.Beat < 133f) return;
                u = SkyfangHunt.Ease(137f, 149f, hunt.Beat);
                from = hunt.Stage;
            }
            else if (skyfangPhase == SkyfangPhase.Ride)
            {
                u = SkyfangHunt.Ease(-8f, -2f, biteBeat);
                from = preyAt;
            }
            else return;
            hunt.Frame(.12f, out var d, out var s, out var up);
            var facing = SkyfangHunt.Unit(d * Mathf.Cos(hunt.Turn) + s * Mathf.Sin(hunt.Turn));
            var throat = hunt.Stage + hunt.At(.225f, 0f, -.02f) + facing * (.105f * SkyfangHunt.Length) - up * .25f;
            float shrink = 1f - .54f * u;
            var turn = Quaternion.Slerp(preyTurn, Quaternion.LookRotation(facing, up), u);
            var middle = Vector3.Lerp(from + Vector3.up, throat, u);
            prey.transform.SetPositionAndRotation(middle - turn * (Vector3.up * shrink), turn);
            prey.transform.localScale = Vector3.Scale(preyScale, skyfangPhase == SkyfangPhase.Leap ? new Vector3(1.04f, .74f, 1.02f) : Vector3.one) * shrink;
        }

        private static void Buzz(bool heavy)
        {
            if (ServiceLocator.TryGet<HapticService>(out var haptic)) haptic.TriggerImpactHaptic(heavy);
        }
    }
}
