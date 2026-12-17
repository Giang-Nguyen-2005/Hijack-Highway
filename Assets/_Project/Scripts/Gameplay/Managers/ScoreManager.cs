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
        public int RecordBonus { get; private set; }
        public bool ScoutUnlocked { get; private set; }
        public bool Doubled { get; private set; }
        private int paidCoins;
        private float checkpointAge;
        private readonly int[] checkpointTotals = new int[6];
        private bool countedRun;
        private readonly int[] committed=new int[6];
        internal void RecordSmash() { if(isTracking) SmashedCount++; }
        public int CurrentRunCoins { get; private set; }
        public int HighScore { get; private set; }
        public int PreviousBest { get; private set; }
        // A milestone stays unlocked on retry. Never use world Z for distance after turns.
        internal static int DiscoveryMetres => Instance == null ? 0 :
            Mathf.Max(Instance.PreviousBest, Instance.CurrentDistanceScore);
        internal static bool LearningControls => DiscoveryMetres < 300;
        internal static bool LearningSkills => DiscoveryMetres < 600;
        internal static bool IntroRoute => DiscoveryMetres < HighwayZoneDirector.METERS_PER_ZONE;
        internal HijackHighway.Systems.CrashPhotos.CrashFailureReason? FailureReason => playerController ? playerController.LastFailureReason : null;
        internal string RunEndReason => playerController != null ? playerController.RunEndReason : "RUN OVER";
        private int incomeCarry;
        public int HijackComboCount { get; private set; }
        public int TotalHijacksThisRun { get; private set; }
        public int NearMissChain { get; private set; }
        private float chainRemaining;
        public int TotalNearMissesThisRun { get; private set; }
        public float FeverChargeNormalized { get; private set; }

        private RunMission mission;
        public string ActiveMissionDescription => mission?.Description;
        public int MissionProgress => mission?.Progress ?? 0;
        public int MissionTarget => mission?.Target ?? 0;
        public int MissionRewardCoins => mission?.Reward ?? 50;
        public bool IsMissionCompleted => mission?.Complete == true;

        private PlayerController playerController;
        private float startZ;
        public float DistanceOriginZ => startZ;
        private bool isTracking = true;
        private bool hasSavedCurrentRun;

        private void Awake()
        {
            Instance = this;
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService js)
                PreviousBest = HighScore = js.Data.highScoreDistance;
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

            if (ServiceLocator.TryGet<ISaveService>(out var saveService) && saveService is JsonSaveService jsonSave)
            {
                PreviousBest = HighScore = jsonSave.Data.highScoreDistance;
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
            checkpointAge += Time.unscaledDeltaTime;
            if (checkpointAge >= 30f && Time.timeScale >= .95f) Checkpoint();
            if (HijackComboCount > 0 && Time.time >= chainDeadline) BreakHijackChain();
            if (chainRemaining > 0f)
            {
                chainRemaining -= Time.deltaTime;
                if (chainRemaining <= 0f) NearMissChain = 0;
            }
            var route=HighwayActionDirector.Instance;
            float z=route!=null && route.ShowingTurn ? route.TrackZ : playerTransform.position.z;
            float distance = Mathf.Max(0.0f, z - startZ);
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
                    OnBonusPopupGlobal?.Invoke(reward, $"{km} KM  +{reward} COINS");
                }
                if (onScoreChangedChannel != null) onScoreChangedChannel.RaiseEvent(CurrentDistanceScore);
                OnScoreChangedGlobal?.Invoke(CurrentDistanceScore);

                ReportMission(MissionMetric.Distance, CurrentDistanceScore);
            }
        }

        private const float ChainWindow=4.5f;
        private float chainDeadline;
        internal float ChainFraction => HijackComboCount>0 ? Mathf.Clamp01((chainDeadline-Time.time)/ChainWindow) : 0f;
        internal int LastChainBonus { get; private set; }
        private void BreakHijackChain() => HijackComboCount = 0;

        internal void RecordCatch(float fuel, float glide, bool perfect)
        {
            if (!isTracking || BaseVehicle.GlobalSpeedScale <= .05f) return;
            TotalHijacksThisRun++;
            HijackComboCount = Time.time < chainDeadline ? HijackComboCount + 1 : 1;
            chainDeadline = Time.time + ChainWindow;
            LastChainBonus=HijackComboCount switch {3=>3, 5=>5, 8=>8, _=>0};
            BestChain=Mathf.Max(BestChain,HijackComboCount);
            if(perfect) PerfectCount++;
            AirSeconds+=glide;
            int links = Mathf.Clamp(HijackComboCount - 1, 0, 5);
            var grade = CatchFeedback.Classify(fuel);
            bool red = grade == CatchGrade.Redline;
            bool safe = grade == CatchGrade.Safe;
            int air = Mathf.Clamp(Mathf.FloorToInt(glide * 5f), 0, 16);
            int raw = (safe ? 1 : red ? 11 : 7) + air + links * 2 + (perfect ? 8 : 0) + LastChainBonus;
            int reward = AddCoinsWithMultiplier(raw);
            string tag = perfect ? "PERFECT" : red ? "REDLINE" : safe ? "HIJACK" : "SWEET";
            string chain = LastChainBonus>0 ? "  CHAIN BONUS" : "";
            string flight = GoldenRide ? "  GOLD 2X" : air > 0 ? $"  AIR {glide:0.0}s" : "";
            OnBonusPopupGlobal?.Invoke(reward, $"{tag}{chain}{flight}  +{reward}");
            AddFeverCharge((safe ? .08f : red ? .48f : .34f) + links * .015f + (perfect ? .15f : 0f));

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
            string extra = CasualUpgradeHelper.ExtendFever() ? " +0.25s" : "";
            OnBonusPopupGlobal?.Invoke(reward, $"NEAR MISS x{NearMissChain} +{reward}{extra}");
            AddFeverCharge(.24f + .03f * tier);

            ReportMission(MissionMetric.NearMisses, TotalNearMissesThisRun);
        }

        private void HandleRampLaunched(BaseVehicle vehicle)
        {
            if (!isTracking) return;
            int reward = AddCoinsWithMultiplier(15);
            OnBonusPopupGlobal?.Invoke(reward, $"AIRTIME STUNT! +{reward}");
            AddFeverCharge(0.35f);
        }

        private void HandleTurboPadBoosted(BaseVehicle vehicle)
        {
            if (!isTracking) return;
            OnBonusPopupGlobal?.Invoke(0, "TURBO BOOST!");
            AddFeverCharge(0.18f);
        }

        private void HandleDeathDodge(int rawCoins)
        {
            if (!isTracking) return;
            int reward = AddCoinsWithMultiplier(rawCoins);
            OnBonusPopupGlobal?.Invoke(reward, $"DEATH DODGE! +{reward}");
            AddFeverCharge(0.42f);
        }

        internal void ShowExitBonus(string text, int coins = 0)
        {
            if (!isTracking) return;
            int paid = coins > 0 ? AddCoinsWithMultiplier(coins) : 0;
            OnBonusPopupGlobal?.Invoke(paid, paid > 0 ? $"{text} +{paid}" : text);
        }

        internal void RewardCloseEscape()
        {
            if(!isTracking) return;
            int payout=AddCoinsWithMultiplier(12);
            OnBonusPopupGlobal?.Invoke(payout,$"CLOSE ESCAPE! +{payout}");
            AddFeverCharge(.18f);
        }

        private void HandleObstacleSmashed(BaseVehicle source, Vector3 pos)
        {
            if (!isTracking) return;
            int reward = AddCoinsWithMultiplier(8);
            OnBonusPopupGlobal?.Invoke(reward, $"SMASH BONUS! +{reward}");
            AddFeverCharge(0.14f);
        }

        private void HandleHazardSmashed(Vector3 pos)
        {
            if (!isTracking) return;
            int reward = AddCoinsWithMultiplier(5);
            OnBonusPopupGlobal?.Invoke(reward, $"BARRIER SMASH! +{reward}");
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

                OnBonusPopupGlobal?.Invoke(0, "HIJACK FEVER RUSH! (6s)");
                OnFeverChangedGlobal?.Invoke(1.0f);
            }
        }

        private void ReportMission(MissionMetric metric, int total)
        {
            if (mission == null || !mission.Report(metric, total)) return;
            // Fixed contract payout matches the number shown before the run.
            CurrentRunCoins += MissionRewardCoins;
            OnCoinsChangedGlobal?.Invoke(CurrentRunCoins);

            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                jsonSave.Data.completedMissionsCount++;
                Checkpoint();
            }

            OnMissionCompletedGlobal?.Invoke($"MISSION COMPLETE! +{MissionRewardCoins} COINS");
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
            hasSavedCurrentRun = false;
        }

        public void StopTrackingAndSave()
        {
            isTracking = false;
            NearMissChain = 0;
            chainRemaining = 0f;
            if (hasSavedCurrentRun) return;
            hasSavedCurrentRun = true;
            Checkpoint();
        }

        // Commit deltas, including on backgrounding. A pause is not another run.
        internal void Checkpoint()
        {

            if (ServiceLocator.TryGet<ISaveService>(out var saveService) && saveService is JsonSaveService jsonSave)
            {
                var data = jsonSave.Data;

                if (CurrentDistanceScore > data.highScoreDistance)
                {
                    data.highScoreDistance = CurrentDistanceScore;
                    HighScore = CurrentDistanceScore;
                    NewRecord = true;
                }

                if (jsonSave.UnlockScout()) ScoutUnlocked = true;
                // Use the pre-run best, even after a pause checkpoint. Never pay twice on revive.
                if (hasSavedCurrentRun && RecordBonus == 0 && CurrentDistanceScore >= 100 &&
                    CurrentDistanceScore > PreviousBest)
                {
                    RecordBonus = 25 + 5 * Mathf.Min(10, (CurrentDistanceScore - PreviousBest) / 100);
                    CurrentRunCoins += RecordBonus;
                    OnCoinsChangedGlobal?.Invoke(CurrentRunCoins);
                }
                // A revive continues this same run.
                jsonSave.RefreshDay();
                checkpointAge=0;
                var totals=checkpointTotals;
                totals[0]=CurrentDistanceScore;
                totals[1]=TotalHijacksThisRun;
                totals[2]=TotalNearMissesThisRun;
                totals[3]=PerfectCount;
                totals[4]=Mathf.RoundToInt(AirSeconds*1000);
                totals[5]=SmashedCount;
                for(int i=0;i<totals.Length;i++)
                {
                    int delta=Mathf.Max(0,totals[i]-committed[i]);
                    data.careerStats[i]+=delta;
                    data.dailyStats[i]+=delta;
                    committed[i]+=delta;
                }
                data.totalCoins+=Mathf.Max(0,CurrentRunCoins-paidCoins);
                paidCoins=CurrentRunCoins;
                if(hasSavedCurrentRun && !countedRun)
                {
                    data.totalRunsPlayed++;
                    countedRun=true;
                }
                jsonSave.SaveAll();
            }
        }

        /// <summary>
        /// Grants an extra 1x of CurrentRunCoins (making 2x total) when player watches 2x Rewarded Video.
        /// </summary>
        public int ClaimDoubleRunCoinsBonus()
        {
            if (CurrentRunCoins <= 0) return 0;

            if(Doubled || !hasSavedCurrentRun) return CurrentRunCoins;
            Doubled=true;
            int bonus = CurrentRunCoins;
            CurrentRunCoins *= 2;
            paidCoins+=bonus;

            if (ServiceLocator.TryGet<ISaveService>(out var saveService) && saveService is JsonSaveService jsonSave)
            {
                jsonSave.Data.totalCoins += bonus;
                jsonSave.SaveAll();
            }

            OnCoinsChangedGlobal?.Invoke(CurrentRunCoins);
            return CurrentRunCoins;
        }
    }
}
