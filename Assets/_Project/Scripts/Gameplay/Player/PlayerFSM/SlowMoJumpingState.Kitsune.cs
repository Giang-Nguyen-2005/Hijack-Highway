using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using UnityEngine;

namespace HijackHighway.Gameplay.Player.PlayerFSM
{
    /// Nine Tails, the rope-swing skill of Kitsune Striker. He presses every hook himself until the fifth Perfect.
    /// Each Perfect release grows the tails 1, 3, 5, 7, 9; a miss costs two. Nine tails turn him into a flame fox, and
    /// the hooks are over: he runs along rows of shrine gates. A tap dashes through the next row for double coins;
    /// without a tap he still runs through it, so nothing can be missed. Eight gates make him the pink fox.
    /// Afterwards he glides down to a car as usual.
    public partial class SlowMoJumpingState
    {
        private const float FoxPace = 1.15f;
        private const int FoxCoins = 15, FullTails = 5;
        private const float GateGap = 7.5f, RowGap = 24f, RowEase = 2.5f;
        private const float RunSpeed = 38f, DashSpeed = 54f, PinkDashSpeed = 62f;
        private const int GateCoins = 2, PinkGateCoins = 3;
        private static readonly int[] RowSizes = { 4, 4, 6, 6, 6 };
        /// Gates that turn the blue fox pink: the first two rows.
        internal const int PinkGates = 8, GateCount = 26;
        internal struct FoxGate
        {
            internal Vector3 position;
            internal bool taken, last;
        }

        private bool nineTails, fox, pink, foxRun, dashing, tapped;
        private int tailStep, runRow;
        private float tapBuffer;
        private Vector3 runStart;
        private readonly float[] rowFrom = new float[RowSizes.Length], rowTo = new float[RowSizes.Length];
        private readonly Vector2[] rowAt = new Vector2[RowSizes.Length];

        /// True from the first hook to the landing while a look with this skill is worn.
        internal bool NineTails => nineTails && (IsSwinging || swingLanding);
        internal int TailCount => tailStep > 0 ? tailStep * 2 - 1 : 0;
        internal bool FoxForm => fox;
        internal bool PinkForm => pink;
        internal bool FoxRunning => IsSwinging && foxRun;
        internal bool FoxDashing => FoxRunning && dashing;
        /// A tap is useful now.
        internal bool TapCue => FoxRunning && !dashing;
        internal int FoxDashes { get; private set; }
        internal int GatesPassed { get; private set; }
        internal readonly FoxGate[] foxGates = new FoxGate[GateCount];
        /// Counts graded releases, so the visuals can follow without an event.
        internal int Beat { get; private set; }
        internal bool BeatPerfect { get; private set; }
        internal Vector3 Flight => velocity;
        /// The hand on the rope, and the hand that will throw the next one.
        internal bool RopeLeft { get; private set; }
        internal bool NextLeft { get; private set; }
        private float Pace => fox ? FoxPace : 1f;

        private void BeginNineTails()
        {
            nineTails = RunnerLooks.HasNineTails(RunnerLooks.Selected);
            fox = pink = foxRun = dashing = false;
            tailStep = Beat = FoxDashes = GatesPassed = 0;
        }

        /// Size of the paper rings, both as drawn and as counted.
        internal float GateScale => 1f;

        /// Carries him to the next ring while the finger is roughly on its side of the road. The finger's own
        /// aim is kept, so dragging well away from a ring still flies past it.
        private float FoxSteerTarget(Vector3 p)
        {
            for (int i = routeCursor; i < skyRoute.Length; i++)
            {
                ref SkyPickup gate = ref skyRoute[i];
                float ahead = gate.position.z - p.z;
                if (ahead > 30f) break;
                if (ahead <= 0f || gate.taken || (gate.kind != SkyPrize.Ring && gate.kind != SkyPrize.Gold)) continue;
                float near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6.5f, 3.5f, Mathf.Abs(gate.position.x - desiredX)));
                float lead = Mathf.SmoothStep(0f, 1f, (30f - ahead) / 14f);
                return Mathf.Lerp(desiredX, gate.position.x, near * lead);
            }
            return desiredX;
        }

        private void ChooseHand(int index) => RopeLeft = poles[index].x < Controller.transform.position.x;

        /// Called for every graded release. Returns true when this one makes the fox.
        private bool GradeTails(bool perfect)
        {
            if (!nineTails) return false;
            Beat++;
            NextLeft = lastPole + 1 < PoleCount ? poles[lastPole + 1].x < Controller.transform.position.x : !RopeLeft;
            BeatPerfect = perfect;
            if (!perfect)
            {
                tailStep = Mathf.Max(0, tailStep - 1);
                EndFox();
                return false;
            }
            tailStep = Mathf.Min(FullTails, tailStep + 1);
            if (fox || tailStep < FullTails) return false;
            fox = true;
            BeginFoxRun();
            HighwayActionDirector.RareMessage("NINE TAILS  /  TAP TO DASH", new Color(.45f, .85f, 1f));
            return true;
        }

        private void EndFox() => fox = pink = foxRun = dashing = false;

        private int TailCoins(int normal) => fox ? Mathf.Max(normal, FoxCoins) : normal;

        // ---------------------------------------------------------------- the run through the shrine gates
        private void BeginFoxRun()
        {
            foxRun = dashing = tapped = true;                      // the change itself launches him into the first row
            FoxDashes = 1;
            GatesPassed = runRow = 0;
            tapBuffer = 0f;
            SwingAngle = 0f;
            runStart = Controller.transform.position;
            float side = runStart.x > 0f ? 1f : -1f, z = runStart.z + 16f;
            int gate = 0;
            for (int r = 0; r < RowSizes.Length; r++)
            {
                rowAt[r] = new Vector2(r == 0 ? Mathf.Clamp(runStart.x * .6f, -3f, 3f) : (r & 1) == 0 ? side * 2.4f : -side * 2.4f,
                    9.1f + .5f * (r & 1));
                rowFrom[r] = z;
                for (int i = 0; i < RowSizes[r]; i++, z += GateGap)
                    foxGates[gate++] = new FoxGate { position = new Vector3(rowAt[r].x, rowAt[r].y + 1.5f, z), last = i == RowSizes[r] - 1 };
                rowTo[r] = z - GateGap;
                z = rowTo[r] + RowGap;
            }
            // The rest of the hook route is not used any more: put its prizes far behind him.
            for (int i = 0; i < skyRoute.Length; i++)
                if (!skyRoute[i].taken && skyRoute[i].position.z > runStart.z) skyRoute[i].position.z = runStart.z - 1000f;
        }

        /// Straight through every row, an easy curve from one row to the next.
        private Vector3 RunPoint(float z)
        {
            Vector3 from = runStart;
            for (int r = 0; r < rowAt.Length; r++)
            {
                if (z < rowFrom[r] - RowEase)
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from.z, rowFrom[r] - RowEase, z));
                    return new Vector3(Mathf.Lerp(from.x, rowAt[r].x, t), Mathf.Lerp(from.y, rowAt[r].y, t), z);
                }
                if (z <= rowTo[r] + RowEase) return new Vector3(rowAt[r].x, rowAt[r].y, z);
                from = new Vector3(rowAt[r].x, rowAt[r].y, rowTo[r] + RowEase);
            }
            return new Vector3(from.x, from.y, z);
        }

        private void UpdateFoxRun(Transform player, Vector3 p, bool pressed)
        {
            float realDt = Time.unscaledDeltaTime;
            float targetScale = chainAge < slowUntil ? slowScale : 1f;
            float scale = Mathf.Lerp(Time.timeScale, targetScale, 1f - Mathf.Exp(-10f * realDt));
            if (Time.timeScale != targetScale)
                SetTimeScale(Mathf.Abs(scale - targetScale) < .001f ? targetScale : scale);

            // A tap near the end of a row already counts for the next one.
            if (pressed) tapBuffer = .35f;
            if (!dashing && (tapBuffer > 0f || p.z >= rowFrom[runRow] - RowEase))
            {
                dashing = true;
                tapped = tapBuffer > 0f;
                tapBuffer = 0f;
                FoxDashes++;
            }
            tapBuffer = Mathf.Max(0f, tapBuffer - realDt);

            float dt = Time.deltaTime;
            freeAge += dt;
            if (dashing) boostLeft = .2f;                          // the wider launch view
            velocity.z = Mathf.MoveTowards(velocity.z, !dashing ? RunSpeed : pink ? PinkDashSpeed : DashSpeed, (dashing ? 320f : 130f) * dt);
            Vector3 next = RunPoint(p.z + velocity.z * dt);
            if (dt > 1e-5f)
            {
                velocity.x = (next.x - p.x) / dt;
                velocity.y = (next.y - p.y) / dt;
            }
            player.position = next;
            desiredX = next.x;
            Bank = Mathf.Clamp(velocity.x / 8f, -1f, 1f);
            player.rotation = Quaternion.Slerp(player.rotation, Quaternion.Euler(0f, Bank * 10f, -Bank * 14f), 1f - Mathf.Exp(-12f * dt));
            LandingRingCenter = new Vector3(next.x, .09f, next.z + 20f);

            while (GatesPassed < GateCount && foxGates[GatesPassed].position.z <= next.z + 1f)
            {
                foxGates[GatesPassed].taken = true;
                HighwayCoin.CollectSky(foxGates[GatesPassed].position, (pink ? PinkGateCoins : GateCoins) * (tapped ? 2 : 1));
                if (++GatesPassed != PinkGates) continue;
                pink = true;
                slowUntil = chainAge + .16f;                       // one short beat when he turns pink
                slowScale = .50f;
                HighwayActionDirector.RareMessage("PINK FOX  /  MORE COINS EVERY GATE", new Color(1f, .62f, .78f));
            }
            if (next.z < rowTo[runRow] + RowEase) return;

            dashing = false;
            if (++runRow < RowSizes.Length) return;
            // UpdateSwing opens the landing glide on the next frame and gives him his own shape back.
            foxRun = false;
            finalePlayed = true;
            boostLeft = flipLeft = 0f;
        }
    }
}
