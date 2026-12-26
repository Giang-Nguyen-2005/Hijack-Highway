using System;
using HijackHighway.Core;
using HijackHighway.Core.Events;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Save;
using UnityEngine;

namespace HijackHighway.Gameplay.Managers
{
    /// <summary>
    /// Production Score, Combo, Economy & Run Mission Manager.
    /// Tracks distance, coins, consecutive hijack combos, near-misses, obstacle smashes,
    /// active run missions, and 2x Rewarded Coin claims.
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        [Header("Event Channels")]
        [SerializeField] private IntEventChannelSO onScoreChangedChannel;
        [SerializeField] private IntEventChannelSO onCoinsChangedChannel;

        [Header("Target Tracking")]
        [SerializeField] private Transform playerTransform;

        public static ScoreManager Instance { get; private set; }
        public static event Action<int> OnScoreChangedGlobal;
        public static event Action<int> OnCoinsChangedGlobal;
        public static event Action<int, string> OnBonusPopupGlobal; // (bonusCoins, label)
        public static event Action<string> OnMissionCompletedGlobal;
        public static event Action<float> OnFeverChangedGlobal; // 0..1 normalized fever gauge

        public int CurrentDistanceScore { get; private set; }
        public int BestChain { get; private set; }
        public int PerfectCount { get; private set; }
        public int SmashedCount { get; private set; }
        public float AirSeconds { get; private set; }
        public bool NewRecord { get; private set; }
        public int RecordBonus => ledger.RecordBonus;
        public string MissionLook { get; private set; }
        public bool GraffitiUnlocked { get; private set; }
        public bool Doubled { get; private set; }
        private readonly RunLedger ledger = new RunLedger();
        private float checkpointAge;
        private readonly int[] checkpointTotals = new int[6];
        internal void RecordSmash() { if(isTracking) SmashedCount++; }
        public int CurrentRunCoins { get; private set; }
        public int HighScore { get; private set; }
        public int PreviousBest { get; private set; }
        private int priorRuns = 3;
        private int priorCatches;
        private float learningSeconds;
        private int coachHints;
        internal const int FuelTip = 1, SkillTip = 2, NearMissTip = 4, ChainTip = 8;
        internal bool Coaching => learningSeconds < 600f && DiscoveryMetres < LearnMetres;
        internal const int LearnMetres = 880;       // a best below this still counts as a new player
        internal bool Knows(int bit) => (coachHints & bit) != 0;
        internal void MarkHint(int bit) => coachHints |= bit;
        // Taught once in a lifetime, whatever the distance. Bounce, wings and hook take 16, 32 and 64.
        internal const int SkillLesson = 16, ExitLesson = 128, NewCarLesson = 256, CatchLesson = 512, TruckLesson = 1024;
        /// One bit for each road skill the player has used.
        internal static int SkillLessons => Instance ? Instance.coachHints / SkillLesson & 7 : 7;

        // Cumulative practice may unlock toys, never hazards or pursuit.
        private static bool Practised(float seconds, int catches) =>
            Instance && Instance.learningSeconds >= seconds &&
            Instance.priorCatches + Instance.TotalHijacksThisRun >= catches;
        internal static bool AutoSkillsOpen => !LearningControls || Practised(120f, 3);
        internal static bool RampsOpen => DiscoveryMetres >= 400 || Practised(240f, 5);
        internal static bool PickupsOpen => DiscoveryMetres >= 500 || Practised(360f, 8);
        internal static bool SkillsOpen => DiscoveryMetres >= 450 || Practised(300f, 7);
        internal bool OpeningMission => mission != null && mission.FirstSet && !mission.Complete;
        internal MissionMetric? CoachingMetric => OpeningMission ? mission.Metric : null;

        // Snapshot at run start so a revive keeps the same assistance.
        public static float BeginnerCatchAssist
        {
            get
            {
                var run = Instance;
                if (!run || run.PreviousBest >= 600 || run.priorRuns >= 3) return 0f;
                float strength = (3 - run.priorRuns) / 3f;
                return strength * (1f - Mathf.InverseLerp(150f, 400f, run.CurrentDistanceScore));
            }
        }
        // A milestone stays unlocked on retry. Never use world Z for distance after turns.
        internal static int DiscoveryMetres => Instance == null ? 0 :
            Mathf.Max(Instance.PreviousBest, Instance.CurrentDistanceScore);
        internal static bool LearningControls => DiscoveryMetres < 300;
        internal static bool LearningSkills => DiscoveryMetres < 600;
        internal static bool IntroRoute => DiscoveryMetres < LearnMetres;
        internal HijackHighway.Systems.CrashPhotos.CrashFailureReason? FailureReason => playerController ? playerController.LastFailureReason : null;
        internal string RunEndReason => playerController != null ? playerController.RunEndReason : "RUN ENDED";
        private int incomeCarry;
        public int HijackComboCount { get; private set; }
        public int TotalHijacksThisRun { get; private set; }
        public int NearMissChain { get; private set; }
        private float chainRemaining;
        public int TotalNearMissesThisRun { get; private set; }
        public float FeverChargeNormalized { get; private set; }

        private RunMission mission;
        internal MissionMetric? CurrentMissionMetric => mission?.Metric;
        public string ActiveMissionDescription => mission?.Description;
        public int MissionProgress => mission?.Progress ?? 0;
        public int MissionTarget => mission?.Target ?? 0;
        public int MissionRewardCoins => mission?.Reward ?? 50;
        public bool IsMissionCompleted => mission?.Complete == true;

        private PlayerController playerController;
        private float startZ;
        public float DistanceOriginZ => startZ;
        // The first drive is practice: its road is behind the zero mark. Scenery follows the road itself.
        private float lessonMetres;
        internal int RoadMetres => CurrentDistanceScore + (int)lessonMetres;
        internal float RecordZ => startZ + lessonMetres + PreviousBest;
        private bool isTracking = true;
        private bool runEnded;

        private void Awake()
        {
            Instance = this;
            if (TryGetProfile(out var profile)) ReadRunBaseline(profile);
        }

        // Resolve at the point of use. Bootstrap may register the service between Awake and Start.
        private static bool TryGetProfile(out JsonSaveService profile)
        {
            if (ServiceLocator.TryGet<ISaveService>(out var service) && service is JsonSaveService json)
            {
                profile = json;
                return true;
            }
            profile = null;
            return false;
        }

        private void ReadRunBaseline(JsonSaveService profile)
        {
            PreviousBest = HighScore = profile.Data.highScoreDistance;
            priorRuns = profile.Data.totalRunsPlayed;
            priorCatches = profile.Data.careerStats != null && profile.Data.careerStats.Length > 1
                ? profile.Data.careerStats[1] : 0;
            learningSeconds = Mathf.Clamp(profile.Data.learningSeconds, 0f, 600f);
            coachHints = profile.Data.coachHints;
        }

        private void Start()
        {
            playerController = FindFirstObjectByType<PlayerController>();
            if (playerTransform == null && playerController != null)
            {
                playerTransform = playerController.transform;
            }

            if (playerTransform != null)
            {
                startZ = playerTransform.position.z;
            }

            if (TryGetProfile(out var jsonSave))
            {
                ReadRunBaseline(jsonSave);
                mission = new RunMission(jsonSave.Data.completedMissionsCount);
            }
            else
            {
                mission = new RunMission(0);
            }

            PlayerController.OnPlayerDiedGlobal += BreakHijackChain;
            BaseVehicle.OnNearMissTriggered += HandleNearMiss;
            BaseVehicle.OnAnyObstacleSmashed += HandleObstacleSmashed;
            BaseVehicle.OnRampLaunchedGlobal += HandleRampLaunched;
            BaseVehicle.OnTurboPadBoostedGlobal += HandleTurboPadBoosted;
            RoadHazard.OnHazardSmashedGlobal += HandleHazardSmashed;
            HighwayActionDirector.OnDeathDodgeRewardGlobal += HandleDeathDodge;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            PlayerController.OnPlayerDiedGlobal -= BreakHijackChain;
            BaseVehicle.OnNearMissTriggered -= HandleNearMiss;
            BaseVehicle.OnAnyObstacleSmashed -= HandleObstacleSmashed;
            BaseVehicle.OnRampLaunchedGlobal -= HandleRampLaunched;
            BaseVehicle.OnTurboPadBoostedGlobal -= HandleTurboPadBoosted;
            RoadHazard.OnHazardSmashedGlobal -= HandleHazardSmashed;
            HighwayActionDirector.OnDeathDodgeRewardGlobal -= HandleDeathDodge;
        }

        private void Update()
        {
            if (!isTracking || playerTransform == null || Time.timeScale<=0f ||
                GameSessionManager.Instance?.CurrentState != SessionState.Playing) return;

            // Persist deltas, never end the run or count a revive as a new run.
            if (learningSeconds < 600f)
                learningSeconds = Mathf.Min(600f, learningSeconds + Mathf.Min(Time.unscaledDeltaTime, .25f));
            checkpointAge += Time.unscaledDeltaTime;
            // Prefer full speed, but a long chain of jumps must not defer saving indefinitely.
            if (checkpointAge >= 15f || (checkpointAge >= 12f && Time.timeScale >= .95f))
                Checkpoint();
            if (HijackComboCount > 0 && ChainTime >= chainDeadline) BreakHijackChain();
            if (chainRemaining > 0f)
            {
                chainRemaining -= Time.deltaTime;
                if (chainRemaining <= 0f) NearMissChain = 0;
            }
            var route=HighwayActionDirector.Instance;
            float z=route!=null && route.ShowingTurn ? route.TrackZ : playerTransform.position.z;
            if (FirstDrive.Active) lessonMetres = Mathf.Max(lessonMetres, z - startZ);
            float distance = Mathf.Max(0.0f, z - startZ - lessonMetres);
            // Returning to an earlier gap on revive must not lose or re-award metres.
            int newScore = Mathf.Max(CurrentDistanceScore, Mathf.FloorToInt(distance));

            if (newScore != CurrentDistanceScore)
            {
                int oldKm = CurrentDistanceScore / 1000;
                CurrentDistanceScore = newScore;
                int km = newScore / 1000;
                if (km > oldKm)
                {
                    int reward = AddCoinsWithMultiplier(50 * (km - oldKm));
                    OnBonusPopupGlobal?.Invoke(reward, $"{km} KM REACHED  +{reward}");
                }
                if (onScoreChangedChannel != null) onScoreChangedChannel.RaiseEvent(CurrentDistanceScore);
                OnScoreChangedGlobal?.Invoke(CurrentDistanceScore);

                ReportMission(MissionMetric.Distance, CurrentDistanceScore);
            }
        }

        private const float ChainWindow=4.5f;
        private float chainDeadline;
        // Freeze only the current chain display during a confirmed dive. The next window
        // starts on the roof, when the player can work towards the next catch.
        private float ChainTime => playerController && playerController.CurrentState == playerController.JumpingState &&
            playerController.JumpingState != null && playerController.JumpingState.IsDivingToTarget
                ? playerController.JumpingState.LockTime : Time.time;
        internal float ChainFraction => HijackComboCount>0 ? Mathf.Clamp01((chainDeadline-ChainTime)/ChainWindow) : 0f;
        internal int LastChainBonus { get; private set; }
        private int perfectRow;
        internal CatchLock LockCatch(bool perfect, bool allowStunt)
        {
            float now = Time.time;
            bool linked = HijackComboCount > 0 && now < chainDeadline;
            int row = perfect ? (linked ? perfectRow + 1 : 1) : 0;
            return new CatchLock(now, linked ? HijackComboCount + 1 : 1, row, allowStunt);
        }

        private void BreakHijackChain()
        {
            perfectRow = HijackComboCount = 0;
        }

        internal void RecordCatch(float fuel, float airborneSeconds, CatchLock locked)
        {
            if (!isTracking || BaseVehicle.GlobalSpeedScale <= .05f) return;
            bool perfect = locked.Perfect;
            perfectRow = locked.PerfectRow;
            TotalHijacksThisRun++;
            MapStars.Hijack();
            HijackComboCount = locked.Combo;
            chainDeadline = Time.time + ChainWindow;
            var payout = CatchPayout.Calculate(locked, fuel, airborneSeconds);
            LastChainBonus = payout.ChainBonus;
            BestChain=Mathf.Max(BestChain,HijackComboCount);
            if(perfect) PerfectCount++;
            AirSeconds += airborneSeconds;
            int reward = AddCoinsWithMultiplier(payout.Coins);
            OnBonusPopupGlobal?.Invoke(reward, payout.Label(reward, GoldenRide));
            AddFeverCharge(payout.FeverCharge);

            ReportMission(MissionMetric.Hijacks, TotalHijacksThisRun);
            ReportMission(MissionMetric.PerfectCatches, PerfectCount);
            ReportMission(MissionMetric.BestChain, BestChain);
            ReportMission(MissionMetric.AirSeconds, Mathf.FloorToInt(AirSeconds));
        }

        private void HandleNearMiss(Vector3 worldPos)
        {
            if (!isTracking) return;

            TotalNearMissesThisRun++;
            if (playerController != null && playerController.CurrentState == playerController.RidingState)
                playerController.RidingState.Skill.NearMiss();
            chainRemaining = 3f;
            NearMissChain++;
            int tier = Mathf.Min(NearMissChain - 1, 4);
            bool rushFare = playerController != null &&
                playerController.CurrentVehicle is Vehicles.Subclasses.TaxiVehicle taxi && taxi.IsSkillActive;
            int reward = AddCoinsWithMultiplier((4 + tier * 2) * (rushFare ? 2 : 1));
            CasualUpgradeHelper.ExtendFever();
            OnBonusPopupGlobal?.Invoke(reward, NearMissChain > 1 ? $"NEAR MISS ×{NearMissChain}  +{reward}" : $"NEAR MISS  +{reward}");
            AddFeverCharge(.24f + .03f * tier);

            ReportMission(MissionMetric.NearMisses, TotalNearMissesThisRun);
        }

        private void HandleRampLaunched(BaseVehicle vehicle)
        {
            if (!isTracking) return;
            int reward = AddCoinsWithMultiplier(15);
            OnBonusPopupGlobal?.Invoke(reward, $"BIG AIR  +{reward}");
            AddFeverCharge(0.35f);
        }

        private void HandleTurboPadBoosted(BaseVehicle vehicle)
        {
            if (!isTracking) return;
            OnBonusPopupGlobal?.Invoke(0, "TURBO BOOST");
            AddFeverCharge(0.18f);
        }

        private void HandleDeathDodge(int rawCoins)
        {
            if (!isTracking) return;
            int reward = AddCoinsWithMultiplier(rawCoins);
            OnBonusPopupGlobal?.Invoke(reward, $"LAST-SECOND DODGE  +{reward}");
            AddFeverCharge(0.42f);
        }

        internal void ShowExitBonus(string text, int coins = 0)
        {
            if (!isTracking) return;
            int paid = coins > 0 ? AddCoinsWithMultiplier(coins) : 0;
            OnBonusPopupGlobal?.Invoke(paid, paid > 0 ? $"{text}  +{paid}" : text);
        }

        internal void RewardCloseEscape()
        {
            if(!isTracking) return;
            int payout=AddCoinsWithMultiplier(12);
            OnBonusPopupGlobal?.Invoke(payout,$"NARROW ESCAPE  +{payout}");
            AddFeverCharge(.18f);
        }

        private void HandleObstacleSmashed(BaseVehicle source, Vector3 pos)
        {
            if (!isTracking) return;
            int reward = AddCoinsWithMultiplier(8);
            OnBonusPopupGlobal?.Invoke(reward, $"SMASH  +{reward}");
            AddFeverCharge(0.14f);
        }

        private void HandleHazardSmashed(Vector3 pos)
        {
            if (!isTracking) return;
            int reward = AddCoinsWithMultiplier(5);
            OnBonusPopupGlobal?.Invoke(reward, $"BARRIER SMASHED  +{reward}");
            AddFeverCharge(0.10f);
        }

        public void AddFeverCharge(float amount)
        {
            if (CasualUpgradeHelper.ActiveFeverPowerupTimer > 0f) return;

            FeverChargeNormalized = Mathf.Clamp01(FeverChargeNormalized + amount);
            OnFeverChangedGlobal?.Invoke(FeverChargeNormalized);

            if (FeverChargeNormalized >= 1.0f)
            {
                FeverChargeNormalized = 0.0f;
                CasualUpgradeHelper.StartFever(6f, 1.65f);

                if (HijackHighway.Gameplay.Mechanics.CameraController.Instance != null)
                {
                    HijackHighway.Gameplay.Mechanics.CameraController.Instance.TriggerShake(0.32f, 0.42f);
                }

                OnBonusPopupGlobal?.Invoke(0, "FEVER / SMASH THROUGH TRAFFIC FOR 6 SECONDS");
                OnFeverChangedGlobal?.Invoke(1.0f);
            }
        }

        private void ReportMission(MissionMetric metric, int total)
        {
            if (mission == null || !mission.Report(metric, total)) return;
            // Fixed contract payout matches the number shown before the run.
            CurrentRunCoins += MissionRewardCoins;
            if (TryGetProfile(out var jsonSave))
            {
                jsonSave.Data.completedMissionsCount++;
                MissionLook = jsonSave.Data.GrantLooks();
                Checkpoint();
            }

            OnCoinsChangedGlobal?.Invoke(CurrentRunCoins);
            string label = MissionRewardCoins >= 400 ? "MISSION SET COMPLETE" : "MISSION COMPLETE";
            OnMissionCompletedGlobal?.Invoke($"{label} / +{MissionRewardCoins} COINS");
        }

        public void AddCoins(int amount)
        {
            AddCoinsWithMultiplier(amount);
        }

        private bool GoldenRide => playerController != null && playerController.CurrentVehicle != null &&
            playerController.CurrentVehicle.IsPlayerHijacked && playerController.CurrentVehicle.IsGoldenRide;

        public int AddCoinsWithMultiplier(int rawAmount)
        {
            if (!isTracking || rawAmount <= 0) return 0;
            int boosted = CasualUpgradeHelper.ApplyIncomeBonus(rawAmount, GoldenRide, ref incomeCarry);
            CurrentRunCoins += boosted;
            if (onCoinsChangedChannel != null) onCoinsChangedChannel.RaiseEvent(CurrentRunCoins);
            OnCoinsChangedGlobal?.Invoke(CurrentRunCoins);
            return boosted;
        }

        public void ResumeTrackingAfterRevive()
        {
            isTracking = true;
            runEnded = false;
        }

        public void StopTrackingAndSave()
        {
            isTracking = false;
            NearMissChain = 0;
            chainRemaining = 0f;
            if (runEnded) return;
            runEnded = true;
            Checkpoint();
        }

        // Commit deltas, including on backgrounding. A pause is not another run.
        internal void Checkpoint()
        {

            if (TryGetProfile(out var jsonSave))
            {
                var data = jsonSave.Data;
                data.learningSeconds = Mathf.Max(data.learningSeconds, learningSeconds);
                data.coachHints |= coachHints;

                if (CurrentDistanceScore > data.highScoreDistance)
                {
                    data.highScoreDistance = CurrentDistanceScore;
                    HighScore = CurrentDistanceScore;
                    NewRecord = true;
                }

                if (jsonSave.UnlockGraffiti()) GraffitiUnlocked = true;
                // Use the pre-run best, even after a pause checkpoint. Never pay twice on revive.
                int bonus = ledger.AwardRecord(runEnded, CurrentDistanceScore, PreviousBest);
                if (bonus > 0)
                {
                    CurrentRunCoins += bonus;
                    OnCoinsChangedGlobal?.Invoke(CurrentRunCoins);
                }
                // A revive continues this same run.
                // Rotate daily counters and apply the ledger in the same write.
                jsonSave.RefreshDay(persist: false);
                checkpointAge=0;
                var totals=checkpointTotals;
                totals[0]=CurrentDistanceScore;
                totals[1]=TotalHijacksThisRun;
                totals[2]=TotalNearMissesThisRun;
                totals[3]=PerfectCount;
                totals[4]=Mathf.RoundToInt(AirSeconds*1000);
                totals[5]=SmashedCount;
                ledger.Apply(runEnded, CurrentRunCoins, totals, data.dailyStats,
                    data.careerStats, ref data.totalCoins, ref data.totalRunsPlayed);
                jsonSave.SaveAll();
            }
        }

        /// <summary>
        /// Grants an extra 1x of CurrentRunCoins (making 2x total) when player watches 2x Rewarded Video.
        /// </summary>
        public int ClaimDoubleRunCoinsBonus()
        {
            if (CurrentRunCoins <= 0) return 0;

            if(Doubled || !runEnded) return CurrentRunCoins;
            if (!TryGetProfile(out _)) return CurrentRunCoins;
            Doubled = true;
            CurrentRunCoins *= 2;
            // Share the checkpoint watermark with death and revive.
            Checkpoint();

            OnCoinsChangedGlobal?.Invoke(CurrentRunCoins);
            return CurrentRunCoins;
        }
    }
}
