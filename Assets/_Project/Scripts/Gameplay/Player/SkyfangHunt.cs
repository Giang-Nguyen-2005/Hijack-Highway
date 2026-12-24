using UnityEngine;

namespace HijackHighway.Gameplay.Player
{
    /// <summary>
    /// The shark of Skyfang Striker's flight as plain numbers: its shadow under the road, the leap that swallows a car,
    /// the ride and the dive back under, plus the one chase camera that follows it all. No scene objects are touched here;
    /// SlowMoJumpingState.Skyfang.cs moves it and SkyfangFlightFX.cs draws it.
    /// The leap runs on a fixed score of 60 beats a second (92 the hit, 134 the road breaks, 152 the jaws shut, 190 she stands on its back).
    /// Places on the shark's track are measured from Stage, a point on the road that travels with the swallowed car.
    /// </summary>
    internal sealed class SkyfangHunt
    {
        internal const float Length = 13f, HitBeat = 92f, RiseBeat = 134f, SnapBeat = 152f, BackBeat = 190f, Seat = .505f;
        internal static readonly float[] Along = { 0, .008f, .03f, .08f, .15f, .23f, .32f, .42f, .54f, .67f, .80f, .91f, 1f };
        internal static readonly float[] Wide = { .004f, .034f, .072f, .112f, .140f, .152f, .150f, .134f, .106f, .074f, .044f, .025f, .013f };
        internal static readonly float[] Tall = { .003f, .024f, .046f, .076f, .104f, .124f, .130f, .120f, .096f, .068f, .044f, .028f, .017f };
        internal const float Hinge = .215f, Lip = -.16f;              // where the jaws turn, and the angle of the mouth line below the side

        internal struct Crown { internal Vector3 at; internal float age, pace, drift, size, height; internal int fingers, drops, seed; }
        internal struct Chips { internal Vector3 at, push; internal float age, drift; internal int seed, count; internal Color tint; }

        internal readonly Crown[] Crowns = new Crown[6];
        internal readonly Chips[] Wreckage = new Chips[4];
        int crownAt, chipAt;

        internal Vector3 Stage;                                       // on the road, y = 0
        internal float StageSpeed, Beat, Clock, Swim;                 // Clock: water patterns, Swim: tail beats, both in 60ths
        internal bool Shadow, Body, Riding, Sinking;
        internal float SinkAge, Jaw, Roll, Turn, Wag = 1f;
        internal Vector3 ShadowAt;
        internal float ShadowSize = .5f, FinRise = 1f;
        Vector3 shadowSpeed;
        float shadowGrowth;

        internal static float Ease(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }
        internal static Vector3 Unit(Vector3 v) => v / (v.magnitude + 1e-7f);
        internal static float Read(float x, float[] at, float[] v)
        {
            if (x <= at[0]) return v[0];
            for (int i = 1; i < at.Length; i++)
                if (x <= at[i]) return Mathf.Lerp(v[i - 1], v[i], (x - at[i - 1]) / (at[i] - at[i - 1]));
            return v[v.Length - 1];
        }

        /// Smooth curve through (time, value) pairs that never overshoots a key.
        internal static float Key(float t, float[] k)
        {
            int n = k.Length / 2;
            if (t <= k[0]) return k[1];
            if (t >= k[2 * n - 2]) return k[2 * n - 1];
            int i = 0;
            while (t > k[2 * i + 2]) i++;
            float h = k[2 * i + 2] - k[2 * i], u = (t - k[2 * i]) / h, a = k[2 * i + 1], b = k[2 * i + 3];
            float ma = Slope(k, i, n), mb = Slope(k, i + 1, n), u2 = u * u, u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * a + (u3 - 2 * u2 + u) * h * ma + (3 * u2 - 2 * u3) * b + (u3 - u2) * h * mb;
        }
        static float Slope(float[] k, int j, int n)
        {
            if (j == 0 || j == n - 1) return 0f;
            float a = (k[2 * j + 1] - k[2 * j - 1]) / (k[2 * j] - k[2 * j - 2]), b = (k[2 * j + 3] - k[2 * j + 1]) / (k[2 * j + 2] - k[2 * j]);
            return a * b > 0f ? 2f * a * b / (a + b) : 0f;
        }

        // ------------------------------------------------------------------ the leap: one arc out of the road and back to it
        static readonly Vector3[] LeapKeys =
        {
            new(0, -14, -16), new(0, -11, -7), new(0, -4, -1.4f), new(0, 1.6f, .2f), new(0, 6.2f, 2f), new(0, 9.3f, 6.2f),
            new(0, 7.4f, 11.5f), new(0, 3.2f, 15.8f), new(0, .4f, 20.5f), new(0, .5f, 27f)
        };
        const int LeapSteps = 240;
        static readonly Vector3[] Leap = new Vector3[LeapSteps];
        static readonly float[] LeapArc = new float[LeapSteps];
        static readonly float[] NoseKeys;

        static SkyfangHunt()
        {
            int n = LeapKeys.Length;
            var t = new float[n];
            for (int i = 1; i < n; i++) t[i] = t[i - 1] + Mathf.Sqrt((LeapKeys[i] - LeapKeys[i - 1]).magnitude);
            Vector3 M(int j) { int a = Mathf.Max(0, j - 1), b = Mathf.Min(n - 1, j + 1); return (LeapKeys[b] - LeapKeys[a]) / (t[b] - t[a]); }
            for (int q = 0; q < LeapSteps; q++)
            {
                float x = t[n - 1] * q / (LeapSteps - 1f);
                int i = 0;
                while (i < n - 2 && x >= t[i + 1]) i++;
                float h = t[i + 1] - t[i], u = (x - t[i]) / h, u2 = u * u, u3 = u2 * u;
                Leap[q] = (2 * u3 - 3 * u2 + 1) * LeapKeys[i] + (u3 - 2 * u2 + u) * h * M(i) + (3 * u2 - 2 * u3) * LeapKeys[i + 1] + (u3 - u2) * h * M(i + 1);
                if (q > 0) LeapArc[q] = LeapArc[q - 1] + (Leap[q] - Leap[q - 1]).magnitude;
            }
            float open = ArcAt(-1.4f), shut = ArcAt(2f) + .4f;
            NoseKeys = new[] { 108f, open - 9f, 134f, open + 1.2f, 150f, shut - .3f, 152f, shut, 158f, shut + .35f, 176f, ArcAt(12.5f), 190f, ArcAt(18f), 206f, ArcAt(25f) };
        }
        static float ArcAt(float forward) { int i = 0; while (i < LeapSteps - 1 && Leap[i].z < forward) i++; return LeapArc[i]; }
        static Vector3 OnLeap(float s)
        {
            if (s <= 0f) return Leap[0] + Unit(Leap[1] - Leap[0]) * s;
            if (s >= LeapArc[LeapSteps - 1]) return Leap[LeapSteps - 1] + Unit(Leap[LeapSteps - 1] - Leap[LeapSteps - 2]) * (s - LeapArc[LeapSteps - 1]);
            int lo = 0, hi = LeapSteps - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (LeapArc[m] <= s) lo = m; else hi = m; }
            return Vector3.Lerp(Leap[lo], Leap[hi], (s - LeapArc[lo]) / (LeapArc[hi] - LeapArc[lo]));
        }

        static readonly float[] JawKeys = { 100, .3f, 130, 1f, 145, 1.05f, 151, 0, 153, -.05f, 158, 0 }, RollKeys = { 130, 1.25f, 156, 1.25f, 182, 0 };
        static readonly float[] PaceT = { 92, 99, 104, 118, 132, 138, 151, 152, 158, 164, 188 }, PaceV = { .05f, .05f, .8f, .36f, .32f, 1, 1, .06f, .06f, .8f, 1 };
        static readonly float[] DarkKeys = { 98, 0, 114, 1, 132, 1, 138, 0 };
        /// How fast the world runs during the leap.
        internal float WorldPace => Read(Beat, PaceT, PaceV);
        internal float Dark => Beat >= HitBeat && !Riding && !Sinking ? Key(Beat, DarkKeys) : 0f;

        // ------------------------------------------------------------------ track of the nose while it swims
        const int Marks = 80;
        readonly Vector3[] track = new Vector3[Marks];
        int trackAt, trackCount;
        float leapArc;
        internal Vector3 Nose, NoseSpeed;                             // from Stage

        internal float Stiff;                                         // 0: the body runs along its track, 1: straight as a plank
        internal float Dip;                                           // 1: the thin end of the body hangs under water and only the tail fin cuts the surface
        Vector3 keel = -Vector3.forward;

        /// A point of the body or of the water behind it, d metres from the nose. While swimming the trunk bends less than its track.
        internal Vector3 Behind(float d)
        {
            var p = OnTrack(d);
            if (Stiff <= 0f) return p;
            float k = Stiff * (1f - Ease(Length, Length * 1.5f, d));
            return new Vector3(Mathf.Lerp(p.x, Nose.x + keel.x * d, k), p.y, Mathf.Lerp(p.z, Nose.z + keel.z * d, k));
        }

        Vector3 OnTrack(float d)
        {
            if (!Riding && !Sinking) return OnLeap(leapArc - d);
            if (d <= 0f) return Nose - Unit(NoseSpeed) * d;
            Vector3 last = Nose;
            for (int i = 0; i < trackCount; i++)
            {
                var p = track[(trackAt - i + Marks) % Marks];
                float seg = (last - p).magnitude;
                if (d <= seg) return Vector3.Lerp(last, p, d / (seg + 1e-6f));
                d -= seg;
                last = p;
            }
            return trackCount < Marks ? OnLeap(leapArc - d) : last - Vector3.forward * d;
        }

        internal const int Stations = 22;
        const float Reach = 1.04f;
        readonly Vector3[] spine = new Vector3[Stations], ahead = new Vector3[Stations], right = new Vector3[Stations], top = new Vector3[Stations];

        /// Lays the body along the track. Call once a frame after the nose has moved.
        internal void Lay()
        {
            Vector3 Slant(Vector3 d) => Unit(Vector3.Cross(Vector3.up - Vector3.forward * (.35f * Mathf.Abs(d.y)), d));
            Vector3 Dir(int i) => Unit(spine[Mathf.Max(0, i - 1)] - spine[Mathf.Min(Stations - 1, i + 1)]);
            if (Stiff > 0f) keel = Unit(OnTrack(Length * .75f) - Nose);
            for (int i = 0; i < Stations; i++)
            {
                float a = Reach * i / (Stations - 1f);
                spine[i] = Behind(a * Length);
                spine[i].y = Mathf.Lerp(spine[i].y, -.75f, Dip * Ease(.42f, .86f, a));
            }
            for (int i = 0; i < Stations; i++) ahead[i] = Dir(i);
            for (int i = 0; i < Stations; i++)
            {
                float a = Reach * i / (Stations - 1f);
                spine[i] += Slant(ahead[i]) * (Mathf.Sin(Swim * .20f - a * 5.5f) * Length * .050f * Wag * a * Mathf.Sqrt(a));
            }
            float c = Mathf.Cos(Roll), q = Mathf.Sin(Roll);
            for (int i = 0; i < Stations; i++)
            {
                var d = Dir(i);
                var s = Slant(d);
                var u = Vector3.Cross(d, s);
                ahead[i] = d;
                right[i] = s * c + u * q;
                top[i] = u * c - s * q;
            }
        }

        internal Vector3 Frame(float a, out Vector3 d, out Vector3 s, out Vector3 u)
        {
            float x = Mathf.Clamp(a / Reach, 0f, 1f) * (Stations - 1);
            int i = Mathf.Min(Stations - 2, (int)x);
            x -= i;
            d = Unit(Vector3.LerpUnclamped(ahead[i], ahead[i + 1], x));
            s = Unit(Vector3.LerpUnclamped(right[i], right[i + 1], x));
            u = Unit(Vector3.LerpUnclamped(top[i], top[i + 1], x));
            return Vector3.LerpUnclamped(spine[i], spine[i + 1], x);
        }

        /// a along the body, x to its right, h up, all in body lengths. part 1: upper head, -1: lower jaw; both turn about the hinge.
        internal Vector3 At(float a, float x, float h, int part = 0)
        {
            float forward = 0f;
            if (part != 0)
            {
                float f = Hinge - a, w = 1f - Ease(.155f, .245f, a), th = (part > 0 ? .42f : -.80f) * Jaw * w;
                if (a < Hinge)
                {
                    float h0 = Read(Hinge, Along, Tall) * Mathf.Sin(Lip), c = Mathf.Cos(th), q = Mathf.Sin(th);
                    forward = f * c - (h - h0) * q;
                    h = f * q + (h - h0) * c + h0;
                }
            }
            var p = Frame(part != 0 ? Mathf.Max(Hinge, a) : a, out var d, out var s, out var u);
            if (part != 0)                                            // the head swings to the side on top of the line of the neck
            {
                float y = Turn * (1f - Ease(.10f, .30f, a)), c = Mathf.Cos(y), q = Mathf.Sin(y);
                (d, s) = (d * c + s * q, s * c - d * q);
            }
            return p + (d * forward + s * x + u * h) * Length;
        }

        internal Vector3 Skin(float a, float angle, int part = 0, float k = 1f)
        {
            float q = Mathf.Sin(angle);
            return At(a, Mathf.Cos(angle) * Read(a, Along, Wide) * k, q * Read(a, Along, Tall) * k * (q < 0f ? .86f : 1f), part);
        }

        /// Her footing on its back, from Stage, with the slope and tilt under her in degrees (nose up, heading to the right, right side up).
        internal Vector3 BackSeat(out Vector3 slope)
        {
            Frame(Seat, out var d, out var s, out _);
            slope = new Vector3(Mathf.Asin(Mathf.Clamp(d.y, -.9f, .9f)) * .55f, Mathf.Atan2(d.x, d.z) * .85f, Mathf.Asin(Mathf.Clamp(s.y, -.9f, .9f)) * .8f) * Mathf.Rad2Deg;
            return At(Seat, 0f, Read(Seat, Along, Tall) * .97f);
        }

        // ------------------------------------------------------------------ her fall and flight during the leap
        static readonly float[] UpKeys = { 99, 0f, 106, 5.6f, 118, 9.6f, 134, 11f, 152, 11.5f, 158, 11.4f, 174, 10.9f }, OnKeys = { 99, 0, 106, .6f, 118, 2.2f, 134, 3.2f, 152, 3.6f, 158, 3.9f, 174, 8.6f };
        internal Vector3 RiderInLeap(float roof, out Vector3 slope)
        {
            var p = new Vector3(0f, roof + Key(Beat, UpKeys), Key(Beat, OnKeys));
            slope = Vector3.zero;
            if (Beat <= 174f) return p;
            var seat = BackSeat(out slope);
            float k = Mathf.Clamp01((Beat - 174f) / (BackBeat - 174f));
            slope *= k * k;
            return new Vector3(Mathf.Lerp(p.x, seat.x, k), Mathf.Lerp(p.y, seat.y, Mathf.Pow(k, 1.7f)), Mathf.Lerp(p.z, seat.z, k));
        }

        // ------------------------------------------------------------------ steps
        internal void Begin(Vector3 runner)
        {
            Shadow = true;
            Body = Riding = Sinking = false;
            Beat = 0f;
            Jaw = Roll = Turn = Stiff = Dip = 0f;
            Wag = 1f;
            Stage = new Vector3(runner.x, 0f, runner.z);
            ShadowAt = new Vector3(runner.x, 0f, runner.z - 5f);
            shadowSpeed = Vector3.forward * 25f;
            ShadowSize = .32f;
            shadowGrowth = 0f;
            FinRise = 0f;
            kick = 0f;
            kickAge = 99f;
        }

        internal void Stop() { Shadow = Body = Riding = Sinking = false; Beat = 0f; }

        /// The shadow swims toward a point on the road and grows to a size.
        internal void Prowl(Vector3 target, float targetSpeed, float size, float dt)
        {
            target.y = 0f;
            Chase(ref ShadowAt, ref shadowSpeed, target, Vector3.forward * targetSpeed, .16f, dt);
            ShadowSize = Mathf.SmoothDamp(ShadowSize, size, ref shadowGrowth, .12f, 9f, dt);
            FinRise = Mathf.MoveTowards(FinRise, 1f, dt * 3f);
        }

        internal void StepLeap(float dt)
        {
            Beat = Mathf.Min(BackBeat, Beat + dt * 60f);
            Body = Beat >= 124f;
            Shadow = Beat < 137f;
            leapArc = Key(Beat, NoseKeys);
            Jaw = Key(Beat, JawKeys);
            Roll = Key(Beat, RollKeys);
            Turn = 0f;
            if (Body) Lay();
        }

        internal void BeginRide()
        {
            Riding = true;
            Nose = OnLeap(leapArc);
            NoseSpeed = Unit(OnLeap(leapArc + .1f) - OnLeap(leapArc - .1f)) * 25f;
            trackAt = trackCount = 0;
            Mark();
        }

        void Mark()
        {
            if (trackCount > 0 && (Nose - track[trackAt]).sqrMagnitude < .30f * .30f) return;
            trackAt = (trackAt + 1) % Marks;
            track[trackAt] = Nose;
            trackCount = Mathf.Min(Marks, trackCount + 1);
        }

        /// The nose heads for a side and a height while the body follows its track. World time.
        internal void SwimOn(float x, float height, float speed, float dt)
        {
            if (dt <= 0f) return;
            var was = Nose;
            Stiff = Mathf.MoveTowards(Stiff, .45f, dt * 1.8f);
            Dip = Mathf.MoveTowards(Dip, 1f, dt * 3f);
            Nose.x = Mathf.SmoothDamp(Nose.x, x - Stage.x, ref NoseSpeed.x, .15f, 34f, dt);
            Nose.y = Mathf.SmoothDamp(Nose.y, height, ref NoseSpeed.y, .10f, 40f, dt);
            Nose.z += speed * dt;
            NoseSpeed.z = speed;
            if ((Nose - was).sqrMagnitude > 0f) Mark();
        }

        internal void BeginSink() { Riding = false; Sinking = true; SinkAge = 0f; }

        static readonly float[] SinkKeys = { 0, .6f, .16f, 2.3f, .42f, -3.2f, .8f, -11f, 1.2f, -20f };
        bool splashed;
        /// Rears once more and dives back under the road; the tail goes last.
        internal void StepSink(float dt)
        {
            if (!Sinking || dt <= 0f) return;
            if (SinkAge <= 0f) splashed = false;
            SinkAge += dt;
            Stiff = Mathf.MoveTowards(Stiff, 0f, dt * 1.2f);
            Dip = Mathf.MoveTowards(Dip, 0f, dt * 4f);
            float y = Key(SinkAge, SinkKeys);
            NoseSpeed = new Vector3(NoseSpeed.x * .9f, (y - Nose.y) / dt, 25f);
            Nose += new Vector3(NoseSpeed.x * dt, y - Nose.y, 25f * dt);
            Mark();
            Jaw = Mathf.MoveTowards(Jaw, 0f, dt * 6f);
            Turn = Mathf.MoveTowards(Turn, 0f, dt * 5f);
            Roll = Mathf.MoveTowards(Roll, 0f, dt * 3f);
            if (!splashed && Nose.y < 0f)
            {
                splashed = true;
                Splash(Stage + new Vector3(Nose.x, 0f, Nose.z), 2.6f, 2.0f, 15, 22, StageSpeed * .3f);
            }
            if (SinkAge > 1.15f) { Stop(); return; }
            Lay();
        }

        internal void Splash(Vector3 at, float size, float height, int fingers, int drops, float drift, float pace = 0f)
        {
            at.y = .02f;
            Crowns[crownAt] = new Crown { at = at, size = size, height = height, fingers = fingers, drops = drops, drift = drift, pace = pace, seed = 1 + crownAt, age = pace > 0f ? .035f : 1e-4f };        // a landing bursts out at once
            crownAt = (crownAt + 1) % Crowns.Length;
        }

        internal void Break(Vector3 at, Vector3 push, Color tint, int count, float drift)
        {
            Wreckage[chipAt] = new Chips { at = at, push = push, tint = tint, count = count, drift = drift, seed = 5 + chipAt * 3, age = 1e-4f };
            chipAt = (chipAt + 1) % Wreckage.Length;
        }

        internal bool Wet
        {
            get
            {
                for (int i = 0; i < Crowns.Length; i++) if (Crowns[i].age > 0f && Crowns[i].age < .85f) return true;
                for (int i = 0; i < Wreckage.Length; i++) if (Wreckage[i].age > 0f && Wreckage[i].age < .62f) return true;
                return false;
            }
        }

        /// Water and splinters move partly in real time, so they keep creeping through a hit stop.
        internal void Tick(float real, float world)
        {
            float mix = real * .6f + world * .4f;
            Clock += world * 60f + real * 9f;
            Swim += real * 60f;
            kickAge += real * 60f;
            for (int i = 0; i < Crowns.Length; i++)
            {
                if (Crowns[i].age <= 0f) continue;
                Crowns[i].age += Crowns[i].pace > 0f ? real * Crowns[i].pace : mix;
                Crowns[i].at.z += Crowns[i].drift * Mathf.Exp(-1.6f * Crowns[i].age) * world;      // left behind on the road
                if (Crowns[i].age > .85f) Crowns[i].age = 0f;
            }
            for (int i = 0; i < Wreckage.Length; i++)
            {
                if (Wreckage[i].age <= 0f) continue;
                Wreckage[i].age += mix;
                Wreckage[i].at.z += Wreckage[i].drift * world;
                if (Wreckage[i].age > .62f) Wreckage[i].age = 0f;
            }
        }

        // ------------------------------------------------------------------ camera: always behind her, only nearer, farther, higher or lower
        const float Distance = 1.25f;                                 // how far back every shot of the skill stands; 1 is close up
        internal Vector3 Eye, Look;
        internal float Fov = 60f, Bank;
        Vector3 eyeSpeed, lookSpeed, anchorWas, anchorSpeed;
        float fovSpeed, bankSpeed, kick, kickAge = 99f;
        int anchorKind = -1;
        internal const int HomeShot = 3;                              // the way back to the usual view keeps its own distance

        /// Critically damped follow of a moving target; keeps its own speed when the target changes.
        static void Chase(ref Vector3 at, ref Vector3 speed, Vector3 target, Vector3 targetSpeed, float time, float dt)
        {
            float w = 2f / time, e = Mathf.Exp(-w * dt);
            Vector3 gap = at - (target - targetSpeed * dt), rush = speed - targetSpeed, t = (rush + gap * w) * dt;
            speed = targetSpeed + (rush - t * w) * e;
            at = target + (gap + t) * e;
        }

        internal void TakeCamera(Vector3 eye, Vector3 forward, float fov, float runnerZ, float speed)
        {
            Eye = eye;
            Look = eye + forward * ((runnerZ + 7f - eye.z) / Mathf.Max(.2f, forward.z));
            Fov = fov;
            Bank = fovSpeed = bankSpeed = 0f;
            eyeSpeed = lookSpeed = Vector3.forward * speed;
            anchorKind = -1;
        }

        internal void Film(int kind, Vector3 anchor, Vector3 eye, Vector3 look, float fov, float bank, float time, float dt)
        {
            if (dt <= 0f) return;
            if (kind == anchorKind) anchorSpeed = (anchor - anchorWas) / dt;
            anchorKind = kind;
            anchorWas = anchor;
            if (kind != HomeShot) eye *= Distance;
            Chase(ref Eye, ref eyeSpeed, anchor + eye, anchorSpeed, time, dt);
            Chase(ref Look, ref lookSpeed, anchor + look, anchorSpeed, time, dt);
            Fov = Mathf.SmoothDamp(Fov, fov, ref fovSpeed, time * .9f, 400f, dt);
            Bank = Mathf.SmoothDamp(Bank, bank, ref bankSpeed, .18f, 60f, dt);
        }

        internal Vector3 Focus;                                       // the last hit, for the burst and the speed lines
        internal float Power => kick;
        /// thump: how far the lens is knocked down with a heavy landing.
        internal void Kick(float strength, Vector3 at, float thump = 0f) { kick = strength; kickAge = 0f; Focus = at; Thump = thump; }
        private float Thump;
        internal Vector3 Shake => kickAge > 26f ? Vector3.zero : Vector3.down * (.55f * Thump * Mathf.Sin(Mathf.Min(1f, kickAge / 9f) * Mathf.PI)) + new Vector3(Mathf.Sin(kickAge * 2.3f), Mathf.Sin(kickAge * 2.9f + 1f), Mathf.Cos(kickAge * 1.9f)) * (.16f * kick * Mathf.Exp(-kickAge * .19f));
        internal float Punch => kickAge > 40f ? 0f : -3.5f * kick * Mathf.Exp(-kickAge * .16f);
        /// 1 on the one or two pictures right after a heavy hit.
        internal bool Struck => kickAge < 2.6f && kick >= 1f;
        internal float SinceKick => kickAge;
        internal Vector3 EyeSpeed => eyeSpeed;
    }
}
