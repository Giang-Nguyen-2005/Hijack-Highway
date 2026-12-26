using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Audio;
using HijackHighway.Systems.Save;
using UnityEngine;
using Hand = HijackHighway.UI.CoachView.Hand;
using Mark = HijackHighway.UI.CoachView.Mark;
using Word = HijackHighway.UI.CoachView.Word;

namespace HijackHighway.UI
{
    // What the coach says. The first drive teaches steer, jump and hijack one by one (FirstDrive holds the road still
    // for it). Everything else is taught where it first turns up: the game slows down, one gesture, one short line.
    public partial class HUDView
    {
        private CoachView coach;
        private bool guiding, drivingLesson;
        private float focusRate = 1f, lessonAge, praise, nextCoachAt;
        private int lesson, lastStep;       // a hint bit of ScoreManager, or one of these moments with a road skill
        private const int TruckAhead = -1, SkillArmed = -2, SkillFlight = -3, Finale = -4;

        private void StartCoach()
        {
            guiding = drivingLesson = false;
            praise = lessonAge = 0f;
            lesson = lastStep = 0;
            nextCoachAt = hudClock + 2f;
            nextMap = -1;
            speedUntil = 0f;
            shownCue = HighwayActionDirector.FinaleCue.None;
            ready?.Reset();
            hunt?.Reset();
        }

        /// False while there is nothing to teach.
        private bool Teach(HighwayActionDirector director)
        {
            coach.Clear();
            focusRate = 1f;
            if (!playerController || !scoreManager) return false;
            if (FirstDrive.Active)
            {
                drivingLesson = true;
                TeachDriving(FirstDrive.Live);
                return true;
            }
            if (praise > 0f)
            {
                praise -= HudDelta;
                coach.Say("YOU GOT IT!");
                coach.Steps(4, 1f);
                return true;
            }
            int now = PickLesson(director);
            if (now != lesson) { lesson = now; lessonAge = 0f; }
            if (now == 0) return false;
            lessonAge += HudDelta;
            return true;
        }

        private bool Held => playerController.InputService?.IsHoldingTouch == true;

        private void TeachDriving(FirstDrive drive)
        {
            int step = (int)drive.Now + 1;
            if (step > lastStep && lastStep > 0) PlayClick();
            lastStep = step;
            coach.Steps(step, drive.Now == FirstDrive.Step.Steer ? drive.Progress : 0f);
            switch (drive.Now)
            {
                case FirstDrive.Step.Steer:
                    coach.Say("DRAG TO STEER", Hand.Drag);
                    coach.Lead(playerController.transform, drive.Side);
                    break;
                case FirstDrive.Step.Jump when !drive.LinedUp:
                    coach.Say("FOLLOW THAT CAR", Mathf.Abs(drive.Side) > 1.8f ? Hand.Drag : Hand.None);
                    coach.Lead(playerController.transform, drive.Side);
                    coach.Point(drive.Target, Mark.Corners);
                    break;
                case FirstDrive.Step.Jump:
                    focusRate = .07f;
                    if (Held) coach.Say("RELEASE TO JUMP", Hand.Release);
                    else coach.Say("HOLD, THEN RELEASE", Hand.Hold);
                    coach.Point(drive.Target, Mark.Corners);
                    break;
                default:
                    if (playerController.JumpingState.IsDivingToTarget) { coach.Say("TAP TO HIJACK"); break; }
                    coach.Say("TAP TO HIJACK", drive.InRing ? Hand.Tap : Hand.None);
                    if (!drive.InRing) break;
                    focusRate = .05f;
                    coach.Point(drive.Target, Mark.Ring);
                    break;
            }
        }

        private void Caught(CatchFeedback feedback)
        {
            chaseHud?.Land(feedback.Perfect);
            if (!drivingLesson) { scoreManager?.MarkHint(ScoreManager.CatchLesson); return; }
            drivingLesson = false;
            praise = 1.5f;
            nextCoachAt = hudClock + 5f;
            if (!ServiceLocator.TryGet<ISaveService>(out var save) || !(save is JsonSaveService json)) return;
            json.Data.tutorialCompleted = true;
            // LandCatch records the score before notifying this view.
            if (ScoreManager.Instance) ScoreManager.Instance.Checkpoint();
            else json.SaveAll();
        }

        private void ExitResolved(int grade)
        {
            if (grade > 0) scoreManager?.MarkHint(ScoreManager.ExitLesson);
        }

        // ---------------------------------------------------------------- things that turn up later

        /// Says the line for this moment and returns its number, 0 for none.
        private int PickLesson(HighwayActionDirector director)
        {
            if (director && director.Prompt && !scoreManager.Knows(ScoreManager.ExitLesson))
            {
                focusRate = .2f;
                bool right = director.ExitSide > 0;
                coach.Say(right ? "SWIPE RIGHT!" : "SWIPE LEFT!", right ? Hand.SwipeRight : Hand.SwipeLeft);
                return ScoreManager.ExitLesson;
            }
            if (director && director.JunctionLive) return 0;
            var jump = playerController.JumpingState;
            if (director && (director.FinaleOn || director.Cue != HighwayActionDirector.FinaleCue.None)) return SayFinale(director, jump);
            shownCue = HighwayActionDirector.FinaleCue.None;
            var skills = playerController.Traffic ? playerController.Traffic.Skills : null;
            if (playerController.CurrentState == jump) return skills != null && skills.New ? TeachFlight(jump) : TeachCatch(jump);

            var ride = playerController.CurrentVehicle;
            if (playerController.CurrentState != playerController.RidingState || !ride || !ride.IsOperational ||
                !ride.IsPlayerHijacked || ride.IsRampAirborne) return 0;
            if (skills != null && skills.New && skills.Armed != RoadSkills.Skill.None) return TeachRelease(skills.Armed);
            int load = skills != null && skills.Truck ? TeachTruck(skills.Truck, ride) : 0;
            if (load != 0) return load;
            if (lesson == 0 && (hudClock < actionUntil || director && director.Prompt)) return 0;
            int now = TeachNewCar(ride);
            if (now == 0) now = TeachFuel(ride);
            if (now == 0) now = Tips();
            return now;
        }

        /// The first hijack after the first drive is still helped along. From the next one on the player is alone.
        private int TeachCatch(SlowMoJumpingState jump)
        {
            var car = jump.CatchArmed ? jump.CurrentCatchCandidate : null;
            if (!car || scoreManager.Knows(ScoreManager.CatchLesson) || !ScoreManager.LearningSkills) return 0;
            focusRate = .3f;
            coach.Say("TAP TO HIJACK", Hand.Tap);
            coach.Point(car, Mark.Ring);
            return ScoreManager.CatchLesson;
        }

        private BaseVehicle shownTruck;
        private int trucks;

        /// The first trucks with a skill in the bed, until one is stolen.
        private int TeachTruck(BaseVehicle truck, BaseVehicle ride)
        {
            if (scoreManager.Knows(ScoreManager.TruckLesson)) return 0;
            Vector3 gap = truck.transform.position - ride.transform.position;
            if (gap.z < 4f || gap.z > 50f) return 0;
            if (truck != shownTruck)
            {
                shownTruck = truck;
                if (++trucks > 3) { scoreManager.MarkHint(ScoreManager.TruckLesson); return 0; }
            }
            bool near = Mathf.Abs(gap.x) < 2.2f && gap.z < 19f && playerController.RidingState.IsJumpReady;
            if (lesson != TruckAhead || lessonAge < 1.6f || near) focusRate = near ? .3f : .5f;
            if (near) coach.Say(Held ? "RELEASE TO JUMP" : "TAP TO JUMP", Held ? Hand.Release : Hand.Tap);
            else coach.Say("STEAL THIS TRUCK", Mathf.Abs(gap.x) > 1.8f ? Hand.Drag : Hand.None);
            coach.Point(truck, Mark.Corners);
            coach.Lead(playerController.transform, gap.x);
            return TruckAhead;
        }

        private int TeachRelease(RoadSkills.Skill skill)
        {
            if (playerController.RidingState.IsJumpReady && (lesson != SkillArmed || lessonAge < 3f)) focusRate = .3f;
            string what = skill == RoadSkills.Skill.Bounce ? "BOUNCE" : skill == RoadSkills.Skill.Wings ? "FLY" : "SWING";
            coach.Say((Held ? "RELEASE TO " : "TAP TO ") + what, Held ? Hand.Release : Hand.Tap);
            return SkillArmed;
        }

        private int TeachFlight(SlowMoJumpingState jump)
        {
            if (jump.IsRush || jump.IsSkyfangFlight || jump.IsDivingToTarget) return 0;
            if (jump.IsSwinging && !jump.FinalDrop)
            {
                if (jump.InPerfectWindow) coach.Say(Held ? "LET GO!" : "TAP!", Held ? Hand.Release : Hand.Tap);
                else if (jump.SkyCast) coach.Say(Held ? "LET GO ON GOLD" : "HOLD ON", Held ? Hand.None : Hand.Hold);
                else coach.Say("HOLD TO HOOK", Hand.Hold);
                return SkillFlight;
            }
            if (!jump.HasWings && !jump.FinalDrop) return 0;
            // First a moment to feel the glide, then the landing.
            var car = jump.GlideSeconds < (jump.HasWings ? .8f : .45f) ? null : jump.CurrentCatchCandidate;
            if (car)
            {
                focusRate = .45f;
                coach.Say(Held ? "LET GO TO LAND" : "TAP TO LAND", Held ? Hand.Release : Hand.Tap);
                coach.Point(car, Mark.Ring);
            }
            else
            {
                focusRate = .8f;
                coach.Say(Held ? "DRAG OVER A CAR" : "HOLD AND DRAG", Hand.Drag);
            }
            return SkillFlight;
        }

        private float nextTagScan;
        private RodeoCaptureTag newCar, shownCar;
        private int newCars;

        private int nextMap = -1;
        private float mapUntil, speedUntil;

        private void EnterMap(int number, string title, int coins)
        {
            nextMap = HighwayZoneDirector.ThemeAt(number - 1);
            mapUntil = hudClock + 6f;
        }

        /// The strip with the picture of the new place, as soon as both wheels are on the road.
        private void ShowMap(HighwayActionDirector director)
        {
            if (nextMap < 0) return;
            if (hudClock > mapUntil) { nextMap = -1; return; }
            if (playerController.CurrentState == playerController.JumpingState ||
                director && (director.JunctionLive || director.Prompt || director.FinaleOn)) return;
            cutIns.EnterMap(nextMap);
            nextMap = -1;
            speedUntil = hudClock + 1.8f;
            if (ServiceLocator.TryGet<IAudioService>(out var audio) && audio.IsSFXEnabled) audio.PlayStampImpact();
        }

        private HighwayActionDirector.FinaleCue shownCue;

        /// The closing event of a map speaks here too: it is the one thing to look at while it runs.
        private int SayFinale(HighwayActionDirector director, SlowMoJumpingState jump)
        {
            var truck = director.FinaleTruck;
            var cue = director.Cue;
            bool fresh = cue != shownCue;
            shownCue = cue;
            switch (cue)
            {
                case HighwayActionDirector.FinaleCue.Chase:
                    if (fresh) cutIns.StartShow(director.FinaleTheme);
                    break;
                case HighwayActionDirector.FinaleCue.Won:
                    if (fresh) cutIns.WinShow(director.FinaleTheme, director.FinalePrize);
                    break;
                case HighwayActionDirector.FinaleCue.Lost:
                    coach.Shout(Word.Lost);
                    break;
                case HighwayActionDirector.FinaleCue.Jump when truck:
                    Vector3 roof = truck.RoofPivot ? truck.RoofPivot.position : truck.transform.position + Vector3.up * 3f;
                    if (playerController.CurrentState == jump)
                    {
                        if (!jump.CatchArmed || jump.CurrentCatchCandidate != truck) { coach.Arrow(roof); break; }
                        coach.Shout(Word.Tap, roof);
                        coach.Show(Hand.Tap);
                        coach.Point(truck, Mark.Ring);
                        break;
                    }
                    float aside = truck.transform.position.x - playerController.transform.position.x;
                    if (Mathf.Abs(aside) < 2.2f)
                    {
                        coach.Shout(Word.Jump, roof);
                        coach.Show(Held ? Hand.Release : Hand.Tap);
                        break;
                    }
                    coach.Arrow(roof);
                    coach.Show(Hand.Drag);
                    coach.Lead(playerController.transform, aside);
                    break;
            }
            if (director.FinaleLine != null)
            {
                coach.Say(director.FinaleLine);
                int done = (int)director.FinaleSteps;
                if (!director.FinaleLine.EndsWith("GAP")) coach.Steps(done + 1, director.FinaleSteps - done);
            }
            return Finale;
        }

        private int TeachNewCar(BaseVehicle ride)
        {
            if (scoreManager.Knows(ScoreManager.NewCarLesson)) return 0;
            if (ride.TryGetComponent<RodeoCaptureTag>(out var own) && own.IsCaptured)
            {
                // The card at the side counts it, so there is nothing more to say.
                scoreManager.MarkHint(ScoreManager.NewCarLesson);
                return 0;
            }
            if (hudClock >= nextTagScan)
            {
                nextTagScan = hudClock + .25f;
                newCar = null;
                foreach (var car in playerController.Traffic.Vehicles)
                    if (car && car.isActiveAndEnabled && car.TryGetComponent<RodeoCaptureTag>(out var tag) && tag.IsActiveCaptureTarget)
                        newCar = tag;
            }
            if (!newCar || !newCar.IsActiveCaptureTarget) return 0;
            Vector3 gap = newCar.transform.position - ride.transform.position;
            if (gap.z < 4f || gap.z > 46f) return 0;
            if (newCar != shownCar)
            {
                // Three are enough for someone who does not care for them.
                shownCar = newCar;
                if (++newCars > 3) { scoreManager.MarkHint(ScoreManager.NewCarLesson); return 0; }
            }
            if (lesson != ScoreManager.NewCarLesson || lessonAge < 1.6f) focusRate = .5f;
            coach.Say("NEW CAR! STEAL IT");
            coach.Point(newCar.GetComponent<BaseVehicle>(), Mark.Corners);
            coach.Lead(playerController.transform, gap.x);
            return ScoreManager.NewCarLesson;
        }

        private BaseVehicle fuelCar;
        private bool fuelJump;

        private int TeachFuel(BaseVehicle ride)
        {
            const int fuel = ScoreManager.FuelTip;
            if (currentFuelPercent <= 0f || currentFuelPercent > .38f || CasualUpgradeHelper.HoldFuel ||
                !playerController.RidingState.IsJumpReady) return 0;
            if (lesson != fuel ? scoreManager.Knows(fuel) : lessonAge > 7f) return 0;
            if (lesson == fuel && lessonAge > 1.5f) scoreManager.MarkHint(fuel);
            // The car and the line stay once they are chosen, or both would flicker while the thumb moves.
            if (lesson != fuel) { fuelCar = null; fuelJump = false; }
            if (!IsRoof(fuelCar, 3f, 44f, 6f)) fuelCar = NextRoof();
            Vector3 gap = fuelCar ? fuelCar.transform.position - ride.transform.position : Vector3.zero;
            fuelJump = fuelCar && Mathf.Abs(gap.x) < (fuelJump ? 3.2f : 2.2f) && gap.z < (fuelJump ? 20f : 18f);
            if (fuelJump)
            {
                if (lesson != fuel || lessonAge < 3f) focusRate = .3f;
                coach.Say(Held ? "LOW FUEL! RELEASE" : "LOW FUEL! TAP", Held ? Hand.Release : Hand.Tap);
            }
            else coach.Say("LOW FUEL! FOLLOW A CAR");
            coach.Point(fuelCar, Mark.Corners);
            coach.Lead(playerController.transform, gap.x);
            return fuel;
        }

        /// Whether this car can be landed on and lies this far ahead and not farther to the side.
        private bool IsRoof(BaseVehicle car, float near, float far, float aside)
        {
            if (!car || !car.isActiveAndEnabled || !car.CanBeHijacked || car.IsPlayerHijacked || car.IsRampAirborne) return false;
            Vector3 gap = car.transform.position - playerController.transform.position;
            return gap.z > near && gap.z < far && Mathf.Abs(gap.x) < aside;
        }

        /// The car ahead that is easiest to land on.
        private BaseVehicle NextRoof()
        {
            BaseVehicle best = null;
            float cost = float.MaxValue;
            var from = playerController.transform.position;
            foreach (var car in playerController.Traffic.Vehicles)
            {
                if (!IsRoof(car, 6f, 40f, 5.2f)) continue;
                Vector3 gap = car.transform.position - from;
                float weight = Mathf.Abs(gap.z - 13f) + Mathf.Abs(gap.x) * 2f;
                if (weight < cost) { best = car; cost = weight; }
            }
            return best;
        }

        private static string TipLine(int tip) => tip switch
        {
            ScoreManager.SkillTip => "HIJACKS CHARGE YOUR SKILL",
            ScoreManager.NearMissTip => "PASS CLOSE FOR A BONUS",
            ScoreManager.ChainTip => "HIJACK FAST TO KEEP THE CHAIN",
            _ => null
        };

        // Short tips without a gesture. They wait for a quiet moment.
        private int Tips()
        {
            int tip = lesson;
            if (TipLine(tip) != null)
            {
                if (lessonAge > 2.2f) { nextCoachAt = hudClock + 9f; return 0; }
            }
            else
            {
                if (hudClock < nextCoachAt || hudClock < messageUntil || currentFuelPercent < .55f || !scoreManager.Coaching) return 0;
                tip = ScoreManager.AutoSkillsOpen && !scoreManager.Knows(ScoreManager.SkillTip) ? ScoreManager.SkillTip :
                    scoreManager.CoachingMetric == MissionMetric.NearMisses ? ScoreManager.NearMissTip :
                    scoreManager.CoachingMetric == MissionMetric.BestChain ? ScoreManager.ChainTip : 0;
                if (tip == 0 || scoreManager.Knows(tip)) return 0;
                scoreManager.MarkHint(tip);
            }
            coach.Say(TipLine(tip));
            return tip;
        }
    }
}
