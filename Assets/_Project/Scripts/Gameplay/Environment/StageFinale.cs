using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Audio;
using HijackHighway.Systems.Effects;
using UnityEngine;
using UnityEngine.Rendering;

namespace HijackHighway.Gameplay.Environment
{
    // The big event that closes a map, one of its own for each of the eight.
    // This file: what plays where, how an event starts and ends, and the truck that throws things (Downtown, Blossom
    // Street, Snow Pass, Red Canyon). StageFinale.Shows.cs has the other four, StageFinale.Shapes.cs the models.
    public partial class HighwayActionDirector
    {
        private enum Show { Truck, Convoy, Block, Gunship, Race }
        private enum Load { Safe, Rocket, Snow, Shell }
        private enum Heist { Arrive, Run, Open, Away }
        internal enum FinaleCue { None, Chase, Dodge, Jump, Won, Lost }

        private readonly struct Act
        {
            internal readonly Show Show;
            internal readonly Load Load;
            internal readonly string Model;        // a car of Resources/Vehicles, null for a truck built here
            internal readonly int Hunt;            // stealing it also counts for this car of CarHunt
            internal Act(Show show, Load load = Load.Safe, string model = null, int hunt = -1)
            {
                Show = show;
                Load = load;
                Model = model;
                Hunt = hunt;
            }
        }

        // In the order of the map themes.
        private static readonly Act[] Acts =
        {
            new Act(Show.Truck),
            new Act(Show.Convoy, model: "SportsBolid_Vehicle", hunt: 4),
            new Act(Show.Block),
            new Act(Show.Gunship, model: "PoliceCar_Vehicle"),
            new Act(Show.Race, model: "SportsBolid_Vehicle"),
            new Act(Show.Truck, Load.Rocket),
            new Act(Show.Truck, Load.Snow),
            new Act(Show.Truck, Load.Shell, "BattleTank_Vehicle", 6)
        };

        // Metres inside the map: the road is kept free from Clear on, the event comes at From and takes no new start after End.
        private static float finaleClear = 830f, finaleFrom = 950f, finaleLatest = 1300f, finaleEnd = 1430f;
        private const float RunSeconds = 7f, AgainSeconds = 3.5f, OpenSeconds = 5f, ShiftSeconds = .6f;
        private const int Openings = 3;

        /// A car that plays a part. It keeps a distance to the driver instead of a pace of its own.
        private struct Actor
        {
            internal BaseVehicle Car;
            internal int Version;
            internal float Age, From, To;
            internal bool In;                      // in front of the driver, no longer on its way there
            internal bool Mine => Car && Car.SpawnVersion == Version;
            internal bool Stolen => Mine && Car.IsPlayerHijacked;
            internal bool Here => Mine && Car.isActiveAndEnabled && Car.IsOperational && !Car.IsPlayerHijacked;
            internal bool Shifting => Age < ShiftSeconds;
        }

        private readonly Actor[] cast = new Actor[3];
        private Act act;
        private GameObject heistModel;
        private int finaleMap = -1, openings, thrown;
        private Heist heist;
        private float heistClock, beat, driverPace, driverZ, coinsAt, cueUntil;
        private FinaleCue cue;
        private readonly Safe[] safes = new Safe[7];

        internal bool FinaleOn => feature == Feature.Heist;
        internal string FinalePrize { get; private set; }
        /// The map whose event is on or has just ended.
        internal int FinaleTheme { get; private set; }
        /// What to do, for an event that is not explained by its cues. Steps counts what is done of three.
        internal string FinaleLine { get; private set; }
        internal float FinaleSteps { get; private set; }
        internal FinaleCue Cue => feature == Feature.Heist || Time.time < cueUntil ? cue : FinaleCue.None;

        /// The car to jump on. Of several it is the one closest to the lane of the driver.
        internal BaseVehicle FinaleTruck
        {
            get
            {
                if (feature != Feature.Heist || act.Show == Show.Gunship || act.Show == Show.Block || !playerController) return null;
                BaseVehicle best = null;
                float near = float.MaxValue;
                var jump = playerController.JumpingState;
                var aim = playerController.CurrentState == jump ? jump.CurrentCatchCandidate : null;
                for (int i = 0; i < cast.Length; i++)
                {
                    if (!cast[i].Here) continue;
                    if (cast[i].Car == aim) return aim;
                    Vector3 gap = cast[i].Car.transform.position - playerController.transform.position;
                    float far = Mathf.Abs(gap.x) + (gap.z < 3f ? 100f : gap.z * .1f);
                    if (far < near) { near = far; best = cast[i].Car; }
                }
                return best;
            }
        }

        private bool InCast(BaseVehicle v)
        {
            for (int i = 0; i < cast.Length; i++)
                if (cast[i].Car == v && cast[i].Mine) return true;
            return false;
        }

        /// Metres driven in the current map, and its number. False while no event may come.
        private bool FinaleMetres(out float metres, out int map)
        {
            metres = map = 0;
            var score = ScoreManager.Instance;
            if (!score || ScoreManager.LearningControls) return false;
            map = (int)(score.RoadMetres / HighwayZoneDirector.METERS_PER_ZONE);
            metres = score.RoadMetres - map * HighwayZoneDirector.METERS_PER_ZONE;
            return map != finaleMap;
        }

        /// The closing event of this map is due soon, so nothing else may start.
        private bool FinaleNear => feature == Feature.Heist || FinaleMetres(out float metres, out int map) &&
            metres >= finaleClear && metres < finaleLatest && StageReady(HighwayZoneDirector.Route[map % HighwayZoneDirector.Route.Length]);

        /// A police chase takes longer than the other events and has to be over by then.
        private bool FinaleSoon => FinaleNear || FinaleMetres(out float metres, out _) && metres >= finaleClear - 170f && metres < finaleLatest;

        private bool TryFinale(ScoreManager score, BaseVehicle car, bool riding, float z)
        {
            if (FinaleMetres(out float metres, out int map) && metres > finaleClear - 500f)
                SetStage(HighwayZoneDirector.Route[map % HighwayZoneDirector.Route.Length]);
            if (!FinaleNear || !riding || car.IsRampAirborne || pursuing || JunctionLive || drifting || isEventRunning ||
                activeCurveTimer > 0f || !featureTraffic || !featureProps || Time.time < retryAt) return false;
            if (metres < finaleFrom || metres < finaleFrom + 90f && playerController.Traffic?.SkillBusy == true) return false;
            FinaleTheme = stage;
            act = Acts[stage];
            driverPace = car.CurrentForwardSpeed;
            driverZ = z;
            if (!Opening(z)) { retryAt = Time.time + .3f; return false; }
            finaleMap = map;
            feature = lastFeature = Feature.Heist;
            heist = Heist.Arrive;
            openings = thrown = 0;
            featureAge = heistClock = beat = 0f;
            coinsAt = z + 40f;
            cue = FinaleCue.Chase;
            FinaleLine = null;
            FinaleSteps = 0f;
            if (ServiceLocator.TryGet<IAudioService>(out var audio) && audio.IsSFXEnabled) audio.PlaySFX(signal, .7f);
            HijackHighway.Gameplay.Mechanics.CameraController.Instance?.TriggerShake(.5f, .16f);
            return true;
        }

        private void TickFinale(ScoreManager score, BaseVehicle car, bool riding, float z)
        {
            float dt = Time.deltaTime;
            featureAge += dt;
            heistClock += dt;
            // The pace of the driver, without the jolts of a jump or a boost.
            float seen = Mathf.Clamp((z - driverZ) / dt, 0f, 60f);
            driverZ = z;
            driverPace = Mathf.Lerp(driverPace, seen, 1f - Mathf.Exp(-3.5f * dt));
            float px = playerController.transform.position.x;
            float metres = score.RoadMetres - finaleMap * HighwayZoneDirector.METERS_PER_ZONE;
            switch (act.Show)
            {
                case Show.Truck: TickTruck(score, riding, z, px, metres, dt); break;
                case Show.Convoy: TickConvoy(score, riding, z, px, metres, dt); break;
                case Show.Block: TickRows(score, z, px); break;
                case Show.Gunship: TickGunship(score, car, riding, z, px, dt); break;
                default: TickRace(score, riding, z, px, dt); break;
            }
            if (feature == Feature.Heist) TickSafes(z);
        }

        private void TickTruck(ScoreManager score, bool riding, float z, float px, float metres, float dt)
        {
            ref var truck = ref cast[0];
            if (truck.Stolen) { FinaleWon(score, z, truck.Car.transform.position); return; }
            if (!truck.Here) { FinaleLost(z); return; }
            Vector3 at = truck.Car.transform.position;
            float gap = at.z - z, goal;
            switch (heist)
            {
                case Heist.Arrive:
                    goal = 31f;
                    if (truck.In) Next(Heist.Run, FinaleCue.Dodge);
                    break;
                case Heist.Run:
                    float length = openings == 0 ? RunSeconds : AgainSeconds;
                    goal = Mathf.Lerp(31f, 23f, heistClock / length);
                    if (cue == FinaleCue.Dodge && heistClock > 2.6f) cue = FinaleCue.None;
                    beat -= dt;
                    // The last throw is behind the driver before the truck opens up.
                    if (beat <= 0f && !truck.Shifting && heistClock < length - 1.4f)
                    {
                        beat = openings == 0 ? Mathf.Lerp(1.35f, 1.05f, heistClock / length) : 1.05f;
                        Throw(at, at.x, z);
                        float next = NextLane(at, px);
                        // Later a second one, never in the two lanes that would close the way.
                        if (heistClock > 3f || openings > 0) Throw(at, OtherLane(at.x, next), z);
                        Shift(ref truck, next);
                    }
                    if (at.z > coinsAt && !truck.Shifting)
                    {
                        featureProps.SpillTrafficCoins(at.x, at.z - 6f);
                        coinsAt = at.z + 9f;
                    }
                    if (heistClock >= length) Next(Heist.Open, FinaleCue.Jump);
                    break;
                case Heist.Open:
                    goal = 14f;
                    if (gap > 18f) heistClock = Mathf.Min(heistClock, .3f);
                    // As soon as the driver jumps, the truck is a roof like any other.
                    if (heistClock > OpenSeconds && riding)
                    {
                        if (++openings < Openings && metres < finaleEnd - 160f) Next(Heist.Run, FinaleCue.None);
                        else Next(Heist.Away, FinaleCue.Lost);
                    }
                    break;
                default:
                    goal = 400f;
                    if (at.z > featureTraffic.EntryZ || heistClock > 6f)
                    {
                        truck.Car.gameObject.SetActive(false);
                        FinaleLost(z);
                        return;
                    }
                    break;
            }
            Drive(ref truck, goal, z, px, dt, heist == Heist.Away ? 34f : 17f, heist == Heist.Open && !riding ? 9f : 0f);
        }

        /// A car of the show comes from behind the camera.
        private bool Enter(ref Actor actor, float z)
        {
            var car = featureTraffic.FromBehind(heistModel, z, playerController.transform.position.x);
            if (!car) return false;
            actor = new Actor { Car = car, Version = car.SpawnVersion, Age = ShiftSeconds };
            actor.From = actor.To = car.transform.position.x;
            // It counts for the car hunt as well, as long as it is not in the garage yet.
            if (act.Hunt >= 0 && CarHunt.Save?.Data is { } data && !CarHunt.Owned(data, act.Hunt))
            {
                if (!car.TryGetComponent<RodeoCaptureTag>(out var tag)) tag = car.gameObject.AddComponent<RodeoCaptureTag>();
                tag.Activate(act.Hunt);
            }
            return true;
        }

        /// Keeps the car at a distance ahead of the driver, takes it to its lane and pushes everything else out of its way.
        private void Drive(ref Actor actor, float goal, float z, float px, float dt, float top = 17f, float pace = 0f)
        {
            Vector3 at = actor.Car.transform.position;
            float gap = at.z - z;
            if (actor.In && gap < 3f) actor.In = false;                  // the driver has jumped past it
            if (!actor.In)
            {
                // It never drives through the player: it waits behind until its lane is free.
                bool blocked = gap < 5f && Mathf.Abs(px - actor.To) < 3.2f;
                if (blocked && !actor.Shifting) Shift(ref actor, px > 0f ? -5.7f : 5.7f);
                if (blocked || gap < 5f && Mathf.Abs(px - at.x) < 3f) goal = -13f;
                else if (gap > Mathf.Max(goal - 8f, 6f)) actor.In = true;
            }
            if (pace <= 0f) pace = Mathf.Clamp(driverPace + 1.5f * (goal - gap), 5f, driverPace + top);
            actor.Car.RacePace(pace / Mathf.Max(.1f, BaseVehicle.GlobalSpeedScale));
            if (actor.Shifting)
            {
                actor.Age += dt;
                float t = Mathf.Clamp01(actor.Age / ShiftSeconds);
                at.x = Mathf.SmoothStep(actor.From, actor.To, t);
                actor.Car.transform.SetPositionAndRotation(at, Quaternion.Euler(0f,
                    Mathf.Sign(actor.To - actor.From) * 13f * Mathf.Sin(t * Mathf.PI), 0f));
            }
            Ram(at);
            featureProps.SinkProps(at.x, at.z, at.z + 6f, 1.3f);
        }

        private void Next(Heist step, FinaleCue line)
        {
            heist = step;
            cue = line;
            heistClock = 0f;
            beat = .35f;
            if (step == Heist.Open && ServiceLocator.TryGet<IAudioService>(out var audio) && audio.IsSFXEnabled)
                audio.PlaySFX(signal, .5f);
        }

        private static void Shift(ref Actor actor, float x)
        {
            actor.From = actor.Car.transform.position.x;
            actor.To = x;
            actor.Age = 0f;
        }

        private static int LaneOf(float x)
        {
            var lanes = GameConstants.LANE_X_POSITIONS;
            int best = 0;
            for (int i = 1; i < lanes.Length; i++)
                if (Mathf.Abs(lanes[i] - x) < Mathf.Abs(lanes[best] - x)) best = i;
            return best;
        }

        // One lane over. It likes to cut in front of the driver, and near the end it stays off the edge.
        private float NextLane(Vector3 at, float px)
        {
            var lanes = GameConstants.LANE_X_POSITIONS;
            int now = LaneOf(at.x), driver = LaneOf(px);
            int step = driver > now ? 1 : driver < now ? -1 : Random.value < .5f ? 1 : -1;
            if (Random.value < .3f) step = -step;
            if (now + step < 0 || now + step >= lanes.Length) step = -step;
            return lanes[now + step];
        }

        // Not where the truck is and not where it goes. Those two and this one would leave a single lane.
        private float OtherLane(float a, float b)
        {
            var lanes = GameConstants.LANE_X_POSITIONS;
            int first = LaneOf(a), second = LaneOf(b);
            for (int i = 0, k = thrown; i < lanes.Length; i++, k++)
                if (k % lanes.Length != first && k % lanes.Length != second) return lanes[k % lanes.Length];
            return lanes[first];
        }

        /// The truck is heavier than anything on this road.
        private void Ram(Vector3 at) => Knock(at, 2.5f, -2.5f, 6.2f);

        /// Every car in this piece of road is thrown to the side.
        private void Knock(Vector3 at, float half, float back, float front)
        {
            var cars = featureTraffic.Vehicles;
            var saved = playerController.JumpingState != null ? playerController.JumpingState.CurrentCatchCandidate : null;
            for (int i = 0; i < cars.Count; i++)
            {
                var v = cars[i];
                if (!v || v == saved || InCast(v) || !v.isActiveAndEnabled || !v.IsOperational || v.IsPlayerHijacked) continue;
                Vector3 gap = v.transform.position - at;
                if (Mathf.Abs(gap.x) > half || gap.z < back || gap.z > front) continue;
                v.SpinToShoulder(Mathf.Abs(v.transform.position.x) > 3f ? Mathf.Sign(v.transform.position.x) :
                    gap.x >= 0f ? 1f : -1f, true);
                if (ServiceLocator.TryGet<EffectManager>(out var fx)) fx.PlayCrashEffect(v.transform.position + Vector3.up);
                HijackHighway.Gameplay.Mechanics.CameraController.Instance?.TriggerShake(.18f, .14f);
            }
        }

        private void FinaleWon(ScoreManager score, float z, Vector3 at)
        {
            MapStars.Win(FinaleTheme, MapStars.Event);
            featureProps.Jackpot(at + Vector3.up * 2.4f);
            int reward = score.AddCoinsWithMultiplier(100);
            if (ServiceLocator.TryGet<EffectManager>(out var fx)) fx.PlayHijackEffect(at + Vector3.up * 2.4f);
            HijackHighway.Gameplay.Mechanics.CameraController.Instance?.TriggerShake(.35f, .3f);
            // The best hand of cards for the next map: a full tank, and Fever where the road was hard.
            if (playerController.CurrentVehicle && playerController.CurrentVehicle.TryGetComponent<VehicleRageController>(out var tank)) tank.RefillFuel();
            if (act.Show != Show.Truck) CasualUpgradeHelper.StartFever(6f, 1.65f);
            ClearStage();
            FinalePrize = $"+{reward}";
            cue = FinaleCue.Won;
            cueUntil = Time.time + 1.8f;
            nextFeature = score.CurrentDistanceScore + 200;
            // The rest falls from the sky.
            feature = Feature.Rain;
            featureAge = 0f;
            featureZ = z + 6f;
            wave = 0;
        }

        private void FinaleLost(float z)
        {
            ClearStage();
            cue = FinaleCue.Lost;
            cueUntil = Time.time + 1.3f;
            nextFeature = Mathf.Max(nextFeature, ScoreManager.Instance.CurrentDistanceScore + 160);
            feature = Feature.None;
        }

        /// The cars of the show drive on like all others, everything else leaves the road.
        private void ClearStage()
        {
            FinaleLine = null;
            for (int i = 0; i < cast.Length; i++)
            {
                if (cast[i].Here)
                {
                    cast[i].Car.transform.rotation = Quaternion.identity;
                    cast[i].Car.RacePace(0f);
                }
                cast[i] = default;
            }
            HideSafes();
            HideRows();
            if (act.Show == Show.Gunship) gunLeaves = true;
        }

        // ---------------------------------------------------------------- safes

        private struct Safe
        {
            internal Transform Body, Mark;
            internal RoadHazard Hit;
            internal Vector3 From, To;
            internal float Age, Turn;
            internal bool Live;
        }

        private const float FallSeconds = .5f;
        private Material safePaint;
        private Mesh markMesh;

        private Transform Thing(string label, Mesh mesh)
        {
            var thing = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            thing.transform.SetParent(transform, false);
            thing.GetComponent<MeshFilter>().sharedMesh = mesh;
            var skin = thing.GetComponent<MeshRenderer>();
            skin.sharedMaterial = safePaint;
            skin.shadowCastingMode = ShadowCastingMode.Off;
            skin.receiveShadows = false;
            return thing.transform;
        }

        private void Throw(Vector3 at, float lane, float driver)
        {
            // Closer than this the driver could not get out of the way any more.
            if (at.z - driver < 19f) return;
            ref var safe = ref safes[thrown++ % safes.Length];
            safe.From = at + new Vector3(0f, 1.7f, -2.8f);
            safe.To = new Vector3(lane, 0f, at.z + 3f);
            safe.Age = 0f;
            safe.Live = true;
            AudioService.Comic("Throw", .45f, act.Load == Load.Safe ? .9f : 1f);
            safe.Hit.Initialize(playerController);
            safe.Hit.OnSpawn();
            safe.Hit.enabled = false;
            safe.Body.position = safe.From;
            safe.Mark.position = safe.To + Vector3.up * .06f;
            safe.Turn = 0f;
            safe.Body.gameObject.SetActive(true);
            safe.Mark.gameObject.SetActive(true);
        }

        private void TickSafes(float z)
        {
            for (int i = 0; i < safes.Length; i++)
            {
                ref var safe = ref safes[i];
                if (!safe.Live) continue;
                bool falling = safe.Age < FallSeconds;
                safe.Age += Time.deltaTime;
                float t = Mathf.Clamp01(safe.Age / FallSeconds);
                if (falling)
                {
                    safe.Body.SetPositionAndRotation(Vector3.Lerp(safe.From, safe.To, t) + Vector3.up * (9f * t * (1f - t)),
                        Quaternion.Euler(360f * t, 0f, 0f));
                    if (t >= 1f)
                    {
                        safe.Hit.enabled = true;
                        safe.Body.rotation = act.Load == Load.Safe || act.Load == Load.Snow ? Quaternion.identity : Quaternion.Euler(-14f, thrown * 47f, 0f);
                        HijackHighway.Gameplay.Mechanics.CameraController.Instance?.TriggerShake(.1f, .07f);
                        if (act.Load != Load.Safe && ServiceLocator.TryGet<EffectManager>(out var fx))
                        {
                            if (act.Load == Load.Snow) fx.PlaySnowBurst(safe.To + Vector3.up * .4f);
                            else fx.PlayCrashEffect(safe.To + Vector3.up * .6f);
                        }
                        if (!AudioService.Comic(act.Load == Load.Safe ? "Safe" : act.Load == Load.Snow ? "Snow" : "Boom", .6f) &&
                            ServiceLocator.TryGet<IAudioService>(out var audio) && audio.IsSFXEnabled) audio.PlayStampImpact();
                    }
                }
                else if (act.Load == Load.Snow && safe.Body.position.z == safe.To.z)
                {
                    // Snowballs roll on towards the driver, until one is hit and flies.
                    safe.To.z -= 7f * Time.deltaTime;
                    safe.Turn += 7f * Time.deltaTime / .95f * Mathf.Rad2Deg;
                    safe.Body.SetPositionAndRotation(safe.To, Quaternion.identity);
                    safe.Body.GetChild(0).localRotation = Quaternion.Euler(-safe.Turn, 0f, 0f);
                    safe.Mark.position = safe.To + Vector3.up * .06f;
                    Knock(safe.To, 1.9f, -2.6f, 1.6f);
                }
                // It bursts open on the road while the load is still in the air.
                float pulse = Mathf.Min(1f, .3f + safe.Age * 3.4f) * (1f + .07f * Mathf.Sin(safe.Age * 16f));
                safe.Mark.localScale = new Vector3(pulse, 1f, pulse);
                if (safe.To.z > z - 9f && safe.Body.position.y < 40f) continue;
                safe.Live = false;
                safe.Body.gameObject.SetActive(false);
                safe.Mark.gameObject.SetActive(false);
            }
        }

        private void HideSafes()
        {
            for (int i = 0; i < safes.Length; i++)
            {
                safes[i].Live = false;
                if (safes[i].Body) safes[i].Body.gameObject.SetActive(false);
                if (safes[i].Mark) safes[i].Mark.gameObject.SetActive(false);
            }
        }
    }
}
