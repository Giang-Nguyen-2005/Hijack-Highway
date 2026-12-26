using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Vehicles;
using UnityEngine;

namespace HijackHighway.Gameplay.Environment
{
    public partial class HighwayActionDirector
    {
        internal void PatrolRamp(Vector3 point)
        {
            if(pursuing && !drifting) patrol?.TryRamp(point);
        }

        private enum TaskKind { Hijack, NearMiss, Speed, Disable }
        private TaskKind objective;
        private int wanted, progress, goal;
        private float speedTime, diversion, pressure, cooldown, approachClock;
        private bool pursuing, unlocked;
        private BaseVehicle former, decoy;
        private int formerVersion,decoyVersion;
        internal float PursuitPressure => pressure;
        internal bool OnTail => pursuing && !unlocked && pressure>=.68f && diversion<=0 && patrol!=null && patrol.Flanking;
        internal bool Evading => pursuing && diversion>0 && !unlocked;
        private Patrol patrol;
        public bool InPursuit => pursuing && !drifting;
        public bool EscapeOpen => unlocked && !drifting;
        public int Wanted => wanted;
        public int WantedTier { get; private set; }
        private float chaseSeconds;
        public string ObjectiveText { get; private set; }
        public float RouteTime => approachClock;
        public bool RightExit => turnSide > 0;

        private void OnEnable()
        {
            PlayerController.OnCatchLanded += Catch;
            BaseVehicle.OnNearMissTriggered += CloseCall;
            BaseVehicle.OnAnyObstacleSmashed += Smash;
            RoadHazard.OnHazardSmashedGlobal += Hazard;
            BaseVehicle.OnSkillActivatedGlobal += Skill;
        }

        private void OnDisable()
        {
            StopFeature();
            PlayerController.OnCatchLanded -= Catch;
            BaseVehicle.OnNearMissTriggered -= CloseCall;
            BaseVehicle.OnAnyObstacleSmashed -= Smash;
            RoadHazard.OnHazardSmashedGlobal -= Hazard;
            BaseVehicle.OnSkillActivatedGlobal -= Skill;
            ClearBlock();
            ResetChase();
        }

        private bool Live => GameSessionManager.Instance != null &&
            GameSessionManager.Instance.CurrentState == SessionState.Playing && !drifting;

        private void Heat(int amount)
        {
            if (!AirEvent && !ScoreManager.LearningSkills && Live && ScoreManager.Instance != null && ScoreManager.Instance.CurrentDistanceScore >= 200 && cooldown <= 0 && !pursuing) wanted = Mathf.Min(100,wanted+amount);
        }

        private void Catch(CatchFeedback result)
        {
            if (!Live) return;
            RaceGain(1f);
            if(AirEvent)
            {
                if(AirSeconds>0)
                {
                    if(airUnit.BreakLock()) AirDodged?.Invoke();
                    airDiversion=result.Perfect ? 1.9f : 1.25f;
                }
                return;
            }
            if (!pursuing) Heat(result.Grade == CatchGrade.Redline ? 15 : 10);
            else
            {
                bool close=OnTail;
                Advance(TaskKind.Hijack);
                // Changing rides always creates space, even if the old car exploded or returned to its pool.
                pressure=Mathf.Max(0,pressure-(result.Perfect ? .52f : .32f));
                diversion=result.Perfect ? 1.9f : 1.25f;
                decoy=null;
                if (former && former.SpawnVersion==formerVersion && former!=result.Vehicle &&
                    former.isActiveAndEnabled && !former.IsPlayerHijacked && former.IsOperational)
                {
                    decoy=former;
                    decoyVersion=decoy.SpawnVersion;
                    patrol.Lure(decoy.transform.position);
                }
                if(close && !unlocked && result.Perfect && ScoreManager.Instance)
                {
                    int reward=ScoreManager.Instance.AddCoinsWithMultiplier(6);
                    OnActionBannerGlobal?.Invoke($"PERFECT SWITCH  +{reward}",Color.yellow);
                }
            }
            former = result.Vehicle;
            formerVersion = former ? former.SpawnVersion : -1;
        }

        private void CloseCall(Vector3 pos)
        {
            if (!Live) return;
            RaceGain(.25f);
            if (pursuing) Advance(TaskKind.NearMiss);
            else Heat(5);
        }
        private void Hazard(Vector3 pos) => Heat(10);
        private void Smash(BaseVehicle car,Vector3 pos)
        {
            if (car != null && car.IsPlayerHijacked) Heat(10);
        }

        private void Skill(string label)
        {
            if (!Live || !pursuing || unlocked) return;
            int count = patrol.DisableClosest();
            if (count == 0) return;
            pressure *= .45f;
            for(int i=0;i<count;i++) Advance(TaskKind.Disable);
            OnActionBannerGlobal?.Invoke("PATROL KNOCKED OUT",Color.cyan);
        }

        internal static event System.Action ChaseStarted;
        private void BeginChase(BaseVehicle car)
        {
            if (patrol == null) patrol = new Patrol();
            pursuing = true;
            ChaseStarted?.Invoke();
            WantedTier = 1;
            former = car;
            formerVersion=car.SpawnVersion;
            patrol.Start(playerController.transform.position);
            objective = (TaskKind)Random.Range(0,car.IsSkillReady && playerController.RidingState.Skill.Progress >= .7f ? 4 : 3);
            goal = objective==TaskKind.Hijack ? 3 : objective==TaskKind.NearMiss ? 4 :
                objective==TaskKind.Speed ? 8 : 2;
            Describe();
            OnActionBannerGlobal?.Invoke("POLICE CHASE / FINISH THE TASK TO OPEN AN EXIT",new Color(1,.48f,.32f));
        }

        private void Describe()
        {
            string task = objective==TaskKind.Hijack ? "HIJACK CARS" : objective==TaskKind.NearMiss ? "NEAR MISSES" :
                objective==TaskKind.Speed ? "KEEP YOUR SPEED UP" : "KNOCK OUT PATROLS";
            ObjectiveText = task+"  "+progress+"/"+goal;
        }

        private void Advance(TaskKind kind)
        {
            if (!pursuing || unlocked || objective != kind) return;
            progress++;
            Describe();
            if (progress < goal) return;
            unlocked = true;
            ObjectiveText = "EXIT AHEAD";
            OnActionBannerGlobal?.Invoke("ESCAPE ROUTE OPEN / TAKE THE NEXT EXIT",Color.cyan);
        }

        private void ResetChase()
        {
            pursuing = unlocked = false;
            wanted = progress = WantedTier = 0;
            chaseSeconds = 0;
            diversion = pressure = speedTime = cooldown = 0;
            former = decoy = null;
            ObjectiveText = null;
            patrol?.Hide();
        }

        private bool firstChaseStarted;
        private void ChaseStep(BaseVehicle car,bool riding)
        {
            float dt = Time.deltaTime;
            cooldown = Mathf.Max(0,cooldown-dt);
            if (!pursuing)
            {
                if (FinaleSoon) return;
                if (!firstChaseStarted && ScoreManager.Instance != null && ScoreManager.Instance.PreviousBest < 600 &&
                    ScoreManager.Instance.CurrentDistanceScore >= 600 && riding && !isEventRunning && activeCurveTimer <= 0)
                {
                    wanted = 100;
                    firstChaseStarted = true;
                }
                if (ScoreManager.Instance == null || ScoreManager.Instance.CurrentDistanceScore < 500 || wanted<100 || !riding || isEventRunning || activeCurveTimer>0) return;
                BeginChase(car);
            }
            // Lock the bounty once the exit opens. Missing a turn cannot farm tiers.
            if (!unlocked)
            {
                chaseSeconds += dt;
                int tier = chaseSeconds >= 14f ? 3 : chaseSeconds >= 7f ? 2 : 1;
                if (tier != WantedTier) { WantedTier = tier; Describe(); }
            }

            if (riding) { former = car; formerVersion=car.SpawnVersion; }
            if (!unlocked && objective==TaskKind.Speed)
            {
                if (riding && car.CurrentForwardSpeed>=22) speedTime+=dt;
                else if (riding) speedTime=Mathf.Max(0,speedTime-dt*.5f);
                if (speedTime>=progress+1) Advance(TaskKind.Speed);
                else if (progress>speedTime) { progress=Mathf.FloorToInt(speedTime); Describe(); }
            }
            diversion = Mathf.Max(0,diversion-dt);
            if (diversion<=0 || decoy==null || decoy.SpawnVersion!=decoyVersion || !decoy.isActiveAndEnabled || decoy.IsPlayerHijacked || !decoy.IsOperational)
                decoy=null;
            float gain=.079f+.018f*(WantedTier-1);
            pressure=Mathf.Clamp01(pressure+dt*(unlocked ? -.16f : diversion>0 ? -.1f : gain));
            if (patrol.Follow(playerController.transform.position,decoy,pressure,dt,playerController.Traffic))
            {
                Advance(TaskKind.Disable);
                decoy=null;
                pressure*=.4f;
                OnActionBannerGlobal?.Invoke("DECOY WORKED / PATROL KNOCKED OUT",Color.yellow);
            }
            // Patrol closes visually without overriding the player steering input.
        }

        internal bool RareRoadBusy => JunctionLive || unlocked || feature != Feature.None;
        internal static void RareMessage(string label,Color tint) => OnActionBannerGlobal?.Invoke(label,tint);

        private void Escaped(ScoreManager score,int result)
        {
            int tier = Mathf.Max(1, WantedTier);
            int coins = score.AddCoinsWithMultiplier((result==3 ? 100 : 50) + 25 * (tier - 1));
            if (result==3)
            {
                EscapeCount++;
                CasualUpgradeHelper.StartFever(6f,1.65f);
                playerController.Traffic?.PerfectEscapeReward();
            }
            ResetChase();
            cooldown = 5;
            OnActionBannerGlobal?.Invoke(result==3 ? $"PERFECT ESCAPE  +{coins} / FEVER AND A FULL TANK" :
                $"ESCAPED  +{coins} / FULL TANK",Color.cyan);
        }
    }
}
