using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Audio;
using HijackHighway.Systems.Effects;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    // The closing events without a truck: a convoy of supercars (Sunset Beach), rows of police cars across the road
    // (Neon City), a gunship to trick (Overdrive Fever) and the race against another thief (Industrial Port).
    public partial class HighwayActionDirector
    {
        // ---------------------------------------------------------------- stage

        private int stage = -1;
        private ResourceRequest loading, loadingRival;

        /// Loads what the event of this map needs, long before it starts.
        private void SetStage(int theme)
        {
            if (stage != theme)
            {
                stage = theme;
                var next = Acts[theme];
                heistModel = null;
                loading = next.Model != null ? Resources.LoadAsync<GameObject>("Vehicles/" + next.Model) : null;
                if (next.Model == null && next.Show == Show.Truck) heistModel = TruckModel(next.Load);
                if (next.Show == Show.Block) BuildRows();
                if (next.Show == Show.Race && !rival) loadingRival = RivalLook();
                SetSafes(next.Load);
                return;
            }
            if (loading != null && loading.isDone)
            {
                heistModel = loading.asset as GameObject;
                loading = null;
            }
            if (loadingRival != null && loadingRival.isDone)
            {
                BuildRival(loadingRival.asset as GameObject);
                loadingRival = null;
            }
        }

        private bool StageReady(int theme) => stage == theme && (Acts[theme].Show switch
        {
            Show.Block => rowsBuilt,
            Show.Gunship => heistModel && airUnit != null && airUnit.Available,
            Show.Race => heistModel && rival,
            _ => heistModel
        });

        /// The first thing the driver sees of the event. False when there is no room for it yet.
        private bool Opening(float z)
        {
            for (int i = 0; i < cast.Length; i++) cast[i] = default;
            switch (act.Show)
            {
                case Show.Block:
                    rowsMade = rowsPassed = 0;
                    openLane = LaneOf(playerController.transform.position.x);
                    lastRow = 0f;
                    return true;
                case Show.Gunship:
                    lured = shots = 0;
                    gunLeaves = false;
                    airDiversion = 0f;
                    airDuration = GunSeconds;
                    airUnit.Hide();
                    AirStarted?.Invoke();
                    return true;
                case Show.Race:
                    caught = 0f;
                    raceClock = 0f;
                    if (!Enter(ref cast[0], z)) return false;
                    MountRival(cast[0].Car);
                    return true;
                default:
                    return Enter(ref cast[0], z);
            }
        }

        // ---------------------------------------------------------------- convoy

        private bool Taken(int me, float lane)
        {
            for (int i = 0; i < cast.Length; i++)
                if (i != me && cast[i].Here && Mathf.Abs(cast[i].To - lane) < 1f) return true;
            return false;
        }

        // A lane no other car of the show is in or on its way to, the nearest one.
        private float FreeLane(int me)
        {
            var lanes = GameConstants.LANE_X_POSITIONS;
            float x = cast[me].To, best = x, near = float.MaxValue;
            for (int k = 0; k < lanes.Length; k++)
            {
                float far = Mathf.Abs(lanes[k] - x);
                if (far < 1f || far > near || Taken(me, lanes[k])) continue;
                near = far;
                best = lanes[k];
            }
            return best;
        }

        /// Three supercars pass, change lanes in front of the driver and then line up. Any of them is a prize.
        private void TickConvoy(ScoreManager score, bool riding, float z, float px, float metres, float dt)
        {
            int here = 0, ahead = 0, missing = -1;
            for (int i = 0; i < cast.Length; i++)
            {
                if (cast[i].Stolen) { FinaleWon(score, z, cast[i].Car.transform.position); return; }
                if (!cast[i].Here) { missing = i; continue; }
                here++;
                if (cast[i].In) ahead++;
            }
            if (here == 0) { FinaleLost(z); return; }
            beat -= dt;
            float length = openings == 0 ? 4.5f : AgainSeconds;
            switch (heist)
            {
                case Heist.Arrive:
                    if (missing >= 0 && beat <= 0f)
                    {
                        Enter(ref cast[missing], z);
                        beat = .3f;
                    }
                    if (ahead == cast.Length || heistClock > 5f && ahead > 0) Next(Heist.Run, FinaleCue.None);
                    break;
                case Heist.Run:
                    if (beat <= 0f && heistClock < length - .7f)
                    {
                        beat = .75f;
                        int who = Random.Range(0, cast.Length);
                        if (cast[who].Here && cast[who].In && !cast[who].Shifting) Shift(ref cast[who], FreeLane(who));
                    }
                    if (heistClock >= length) Next(Heist.Open, FinaleCue.Jump);
                    break;
                case Heist.Open:
                    if (heistClock > OpenSeconds + 1f && riding)
                    {
                        if (++openings < Openings && metres < finaleEnd - 160f) Next(Heist.Run, FinaleCue.None);
                        else Next(Heist.Away, FinaleCue.Lost);
                    }
                    break;
                default:
                    if (heistClock > 2.4f) { FinaleLost(z); return; }
                    break;
            }
            for (int i = 0; i < cast.Length; i++)
            {
                if (!cast[i].Here) continue;
                if (cast[i].In && !cast[i].Shifting && Taken(i, cast[i].To)) Shift(ref cast[i], FreeLane(i));
                float goal = heist == Heist.Open ? 13f + 4f * i : heist == Heist.Away ? 400f : 20f + 7f * i;
                Drive(ref cast[i], goal, z, px, dt, heist == Heist.Away ? 34f : 17f, heist == Heist.Open && !riding ? 9f : 0f);
                float at = cast[i].Car.transform.position.z;
                if (heist != Heist.Run || at < coinsAt || cast[i].Shifting) continue;
                featureProps.SpillTrafficCoins(cast[i].To, at - 5f);
                coinsAt = at + 9f;
            }
        }

        // ---------------------------------------------------------------- police rows

        private struct Row
        {
            internal float Z;
            internal int Closed;                   // one bit for each closed lane
        }

        private const int RowCount = 6, RowsLive = 3;
        private readonly Row[] rows = new Row[RowsLive];
        private readonly Transform[] blockers = new Transform[RowsLive * 3];
        private readonly RoadHazard[] blockerHits = new RoadHazard[RowsLive * 3];
        private readonly MeshFilter[] blockerLamps = new MeshFilter[RowsLive * 3];
        private int rowsMade, rowsPassed, openLane;
        private float lastRow;
        private bool rowsBuilt;

        /// Six rows of police cars across the road, each with a gap somewhere else.
        private void TickRows(ScoreManager score, float z, float px)
        {
            var lanes = GameConstants.LANE_X_POSITIONS;
            while (rowsMade < RowCount && rowsMade - rowsPassed < RowsLive) PlaceRow(z);
            if (heistClock > 2.1f && cue == FinaleCue.Chase) cue = FinaleCue.None;
            FinaleLine = rowsPassed < 2 ? "FIND THE GAP" : null;
            if (rowsPassed < RowCount && z > rows[rowsPassed % RowsLive].Z + 6f)
            {
                HideRow(rowsPassed % RowsLive);
                rowsPassed++;
                AudioService.Comic("NearMiss", .55f, .9f + .04f * rowsPassed);
                score.AddCoinsWithMultiplier(5);
                if (rowsPassed == RowCount) { FinaleWon(score, z, new Vector3(px, 0f, z + 8f)); return; }
            }
            // Blue and red lights take turns.
            bool swap = Mathf.Repeat(Time.time, .36f) < .18f;
            for (int i = 0; i < blockerLamps.Length; i++) blockerLamps[i].sharedMesh = swap ? lampRed : lampBlue;
            // Whoever does not find the gap ends up in the row.
            for (int k = rowsPassed; k < rowsMade; k++)
            {
                var row = rows[k % RowsLive];
                for (int i = 0; i < lanes.Length; i++)
                    if ((row.Closed & 1 << i) != 0) Knock(new Vector3(lanes[i], 0f, row.Z), 1.9f, -4.6f, 3f);
                featureProps.SinkProps(0f, row.Z - 12f, row.Z + 6f, 7f);
            }
        }

        private void PlaceRow(float z)
        {
            var lanes = GameConstants.LANE_X_POSITIONS;
            int slot = rowsMade % RowsLive;
            float at = rowsMade == 0 ? Mathf.Max(featureTraffic.EntryZ, z + 90f) :
                Mathf.Max(featureTraffic.EntryZ, lastRow + Mathf.Clamp(driverPace * 1.6f, 38f, 58f));
            // The gap moves one or two lanes, and the first rows leave two lanes open.
            int step = Random.value < (rowsMade < 3 ? .8f : .5f) ? 1 : 2;
            if (Random.value < .5f) step = -step;
            if (openLane + step < 0 || openLane + step >= lanes.Length) step = -step;
            openLane = Mathf.Clamp(openLane + step, 0, lanes.Length - 1);
            int open = 1 << openLane;
            if (rowsMade < 2) open |= 1 << (openLane == 0 ? 1 : openLane == lanes.Length - 1 ? openLane - 1 : openLane + (step > 0 ? -1 : 1));
            rows[slot] = new Row { Z = at, Closed = (1 << lanes.Length) - 1 & ~open };
            HideRow(slot);
            for (int i = 0, n = slot * 3; i < lanes.Length; i++)
            {
                if ((open & 1 << i) != 0) continue;
                blockerHits[n].Initialize(playerController);
                blockerHits[n].OnSpawn();
                blockers[n].SetPositionAndRotation(new Vector3(lanes[i], 0f, at + (i % 2 == 0 ? .5f : -.5f)),
                    Quaternion.Euler(0f, (i % 2 == 0 ? 90f : -90f) + Random.Range(-9f, 9f), 0f));
                blockers[n++].gameObject.SetActive(true);
            }
            featureProps.SpillTrafficCoins(lanes[openLane], at - 6f);
            featureProps.SpillTrafficCoins(lanes[openLane], at + 2.1f);
            lastRow = at;
            rowsMade++;
        }

        private bool RowLane(float x, float z)
        {
            if (feature != Feature.Heist || act.Show != Show.Block) return false;
            for (int k = rowsPassed; k < rowsMade; k++)
                if (z > rows[k % RowsLive].Z - 26f && z < rows[k % RowsLive].Z + 9f &&
                    (rows[k % RowsLive].Closed & 1 << LaneOf(x)) != 0) return true;
            return false;
        }

        private void HideRow(int slot)
        {
            for (int i = slot * 3; i < slot * 3 + 3; i++)
                if (blockers[i]) blockers[i].gameObject.SetActive(false);
        }

        private void HideRows()
        {
            for (int i = 0; i < RowsLive; i++) HideRow(i);
        }

        // ---------------------------------------------------------------- gunship

        private const int LureGoal = 3, ShotsMax = 10;
        private const float GunSeconds = 34f;
        private int lured, shots;
        private bool gunLeaves;
        private bool Gunning => feature == Feature.Heist && act.Show == Show.Gunship;
        internal bool GunshipOn => Gunning;

        /// The helicopter strikes again and again. Its light stays where it turned red, and whoever drives there is hit:
        /// the driver leads it onto the police cars and gets out of the way.
        private void TickGunship(ScoreManager score, BaseVehicle car, bool riding, float z, float px, float dt)
        {
            beat -= dt;
            airDiversion = Mathf.Max(0f, airDiversion - dt);
            if (heistClock > 2.1f && cue == FinaleCue.Chase) cue = FinaleCue.None;
            FinaleLine = cue == FinaleCue.Chase ? null : "LEAD IT TO THE POLICE";
            FinaleSteps = lured;
            int here = 0;
            for (int i = 0; i < 2; i++) if (cast[i].Here) here++;
            bool red = airUnit.LockSeconds > 0f;
            for (int i = 0; i < 2; i++)
            {
                if (!cast[i].Here)
                {
                    cast[i] = default;
                    if (beat > 0f || lured + here >= LureGoal || heist != Heist.Arrive) continue;
                    if (Enter(ref cast[i], z)) here++;
                    beat = .7f;
                    continue;
                }
                // They close in on the driver, but nobody drives into a red light on purpose.
                if (cast[i].In && !cast[i].Shifting && !red && beat <= 0f)
                {
                    beat = 1.5f;
                    float lane = GameConstants.LANE_X_POSITIONS[LaneOf(px)];
                    if (Mathf.Abs(cast[i].To - lane) > 1f && !Taken(i, lane)) Shift(ref cast[i], lane);
                }
                Drive(ref cast[i], 8.5f + 4f * i, z, px, dt, 17f, riding ? 0f : 9f);
            }
            bool safe = CasualUpgradeHelper.HoldFuel || car && car.IsRampAirborne || riding && car.IsInvulnerable;
            var result = airUnit.Step(playerController.transform.position, true, airDiversion > 0f, riding, false, dt);   // it also strikes at a driver nothing can hurt
            if (result != PatrolAir.Signal.None)
            {
                shots++;
                Vector3 spot = airUnit.Spot;
                for (int i = 0; i < 2; i++)
                {
                    if (!cast[i].Here) continue;
                    Vector3 gap = cast[i].Car.transform.position - spot;
                    if (Mathf.Abs(gap.x) > 2.6f || gap.z < -5f || gap.z > 17f) continue;
                    var hit = cast[i].Car;
                    cast[i] = default;
                    hit.RacePace(0f);
                    hit.SpinToShoulder(hit.transform.position.x < 0f ? -1f : 1f, true);
                    if (ServiceLocator.TryGet<EffectManager>(out var fx)) fx.PlayCrashEffect(hit.transform.position + Vector3.up);
                    AudioService.Comic("Boom", .7f);
                    lured++;
                    beat = .9f;
                    OnActionBannerGlobal?.Invoke($"PATROL KNOCKED OUT  +{score.AddCoinsWithMultiplier(15)}", Color.yellow);
                }
                AirStrike();
                if (result == PatrolAir.Signal.Miss) AirDodged?.Invoke();
                else if (riding && !safe && car.TryGetComponent<VehicleRageController>(out var tank) && tank.ApplyEmp())
                {
                    AirHit?.Invoke();
                    car.ApplyTurnPenalty();
                    OnActionBannerGlobal?.Invoke("HIT! / YOU LOST FUEL", new Color(1f, .38f, .1f));
                }
                if (lured >= LureGoal) { AirEscaped?.Invoke(); FinaleWon(score, z, new Vector3(px, 0f, z + 10f)); return; }
            }
            if ((shots >= ShotsMax || featureAge > GunSeconds) && !airUnit.Firing) FinaleLost(z);
        }

        /// After the event the helicopter turns away over the verge, and a thief without a car leaves the road.
        private void TickLeavers()
        {
            if (gunLeaves && !AirEvent && playerController)
            {
                airUnit.Step(playerController.transform.position, false, false, false, true, Time.deltaTime);
                gunLeaves = airUnit.Flying;
            }
            TickRival();
        }

        // ---------------------------------------------------------------- race

        private const float RaceSeconds = 30f;
        private float caught, raceClock;
        private GameObject rival;
        private Animator rivalMoves;
        private float rivalAir = -1f, rivalSide;

        /// Every hijack brings the driver closer to the other thief. Three of them, and his car is in reach.
        private void TickRace(ScoreManager score, bool riding, float z, float px, float dt)
        {
            ref var his = ref cast[0];
            if (his.Stolen)
            {
                ThrowRival();
                FinaleWon(score, z, his.Car.transform.position);
                return;
            }
            if (!his.Here) { FinaleLost(z); return; }
            raceClock += dt;
            beat -= dt;
            float goal;
            FinaleLine = null;
            FinaleSteps = caught;
            switch (heist)
            {
                case Heist.Arrive:
                    goal = 44f;
                    if (his.In) Next(Heist.Run, FinaleCue.None);
                    break;
                case Heist.Run:
                    goal = Mathf.Lerp(44f, 22f, caught / 3f);
                    FinaleLine = "HIJACK TO CATCH UP";
                    if (beat <= 0f && !his.Shifting)
                    {
                        beat = Random.Range(1.2f, 2f);
                        Shift(ref his, NextLane(his.Car.transform.position, px));
                    }
                    if (caught >= 3f) Next(Heist.Open, FinaleCue.Jump);
                    else if (raceClock > RaceSeconds) Next(Heist.Away, FinaleCue.Lost);
                    break;
                case Heist.Open:
                    goal = 14f;
                    if (his.Car.transform.position.z - z > 18f) heistClock = Mathf.Min(heistClock, .3f);
                    if (heistClock > OpenSeconds + 1f && riding)
                    {
                        // He gets away once more, and one hijack brings him back.
                        caught = 2f;
                        if (raceClock > RaceSeconds + 6f) Next(Heist.Away, FinaleCue.Lost);
                        else Next(Heist.Run, FinaleCue.None);
                    }
                    break;
                default:
                    goal = 400f;
                    if (his.Car.transform.position.z > featureTraffic.EntryZ || heistClock > 6f)
                    {
                        his.Car.gameObject.SetActive(false);
                        FinaleLost(z);
                        return;
                    }
                    break;
            }
            Drive(ref his, goal, z, px, dt, heist == Heist.Away ? 34f : 17f, heist == Heist.Open && !riding ? 9f : 0f);
        }

        private void RaceGain(float amount)
        {
            if (feature == Feature.Heist && act.Show == Show.Race && heist == Heist.Run) caught = Mathf.Min(3f, caught + amount);
        }

        private static ResourceRequest RivalLook() =>
            // The street thief, or the pixel rogue when the driver already wears that skin.
            Resources.LoadAsync<GameObject>("Characters/" + (RunnerLooks.All[RunnerLooks.Selected].id == "scout" ? "Rogue_Visual" : "Thief_Visual"));

        private void BuildRival(GameObject look)
        {
            if (!look) return;
            rival = Instantiate(look, transform);
            rival.name = "Rival";
            rivalMoves = rival.GetComponentInChildren<Animator>();
            if (rivalMoves) rivalMoves.applyRootMotion = false;
            rival.SetActive(false);
        }

        private void MountRival(BaseVehicle car)
        {
            rivalAir = -1f;
            rival.transform.SetParent(car.transform, false);
            rival.transform.SetPositionAndRotation(car.RiderPosition, car.transform.rotation);
            rival.SetActive(true);
            if (!rivalMoves) return;
            rivalMoves.SetBool("IsRiding", true);
            rivalMoves.Play("Riding", 0, 0f);
        }

        private void ThrowRival()
        {
            if (!rival || !rival.activeSelf) return;
            rival.transform.SetParent(transform, true);
            rivalSide = rival.transform.position.x < 0f ? -1f : 1f;
            rivalAir = 0f;
            AudioService.Comic("Yell", .7f);
            if (rivalMoves) rivalMoves.CrossFadeInFixedTime("Falling", .1f, 0);
        }

        private void TickRival()
        {
            if (!rival || !rival.activeSelf) return;
            if (rivalAir < 0f)
            {
                // His car has gone back to the traffic: he goes with the event.
                if (feature != Feature.Heist || !cast[0].Mine) DropRival();
                else rival.transform.position = cast[0].Car.RiderPosition;
                return;
            }
            float dt = Time.deltaTime;
            rivalAir += dt;
            rival.transform.position += new Vector3(rivalSide * 8f, 9f - 22f * rivalAir, 14f) * dt;
            rival.transform.Rotate(Vector3.forward, -rivalSide * 420f * dt, Space.World);
            if (rivalAir > 1.4f) DropRival();
        }

        private void DropRival()
        {
            rivalAir = -1f;
            rival.transform.SetParent(transform, false);
            rival.SetActive(false);
        }
    }
}
