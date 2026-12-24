using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    public partial class HUDView
    {
        private float focusTime, focusRate = 1f;
        private int focusStage;
        private void Focus(int stage, float rate, float seconds)
        {
            if (stage != focusStage) { focusStage = stage; focusTime = 0f; }
            focusTime += HudDelta;
            if (focusTime < seconds && guideClock < 35f) focusRate = rate;
        }
        private TextMeshProUGUI ftueHintText;

        private enum GuideMotion { Tap, Drag, Release, Target }
        private RawImage gesture, guideLock;
        private readonly Image[] guideSteps = new Image[3];
        private int shownStep;
        private GuideMotion lastMotion;
        private float gestureStart;
        private TextMeshProUGUI guideArrow;
        private readonly Texture2D[] guideSheets = new Texture2D[4];
        private Camera guideCamera;
        private float guideClock, holdStart;
        private bool trackingDrag, steered;
        private float nextCoachAt;

        // One short tip in the existing status strip. No new overlays or time scaling.
        private void CoachAfterCatch(HighwayActionDirector director)
        {
            if (!scoreManager || !scoreManager.Coaching || !playerController ||
                playerController.CurrentState != playerController.RidingState ||
                director?.JunctionLive == true || director?.Prompt == true ||
                hudClock < actionUntil || hudClock < messageUntil ||
                pendingNotice.Text != null || ftueHintText.transform.parent.gameObject.activeSelf) return;

            var ride = playerController.CurrentVehicle;
            if (!ride || !ride.IsOperational || ride.IsRampAirborne || !ride.IsPlayerHijacked) return;
            if (currentFuelPercent > 0f && currentFuelPercent <= .38f &&
                !CasualUpgradeHelper.HoldFuel && scoreManager.NeedsHint(ScoreManager.FuelTip))
            {
                Tip(ScoreManager.FuelTip, "LOW FUEL! HIJACK ANOTHER CAR");
                return;
            }
            if (hudClock < nextCoachAt || currentFuelPercent < .55f) return;
            if (ScoreManager.AutoSkillsOpen && scoreManager.NeedsHint(ScoreManager.SkillTip))
                Tip(ScoreManager.SkillTip, "HIJACK TO CHARGE\nAUTO SKILL AT 100%");
            else if (scoreManager.CoachingMetric == MissionMetric.NearMisses &&
                     scoreManager.NeedsHint(ScoreManager.NearMissTip))
                Tip(ScoreManager.NearMissTip, "PASS CLOSE WITHOUT HITTING");
            else if (scoreManager.CoachingMetric == MissionMetric.BestChain &&
                     scoreManager.NeedsHint(ScoreManager.ChainTip))
                Tip(ScoreManager.ChainTip, "HIJACK AGAIN BEFORE THE CHAIN ENDS");
        }

        private void Tip(int bit, string text)
        {
            Notify(text, UIManager.Gold, NoticePriority.Coach, 2.1f);
            scoreManager.MarkHint(bit);
            nextCoachAt = hudClock + 9f;
        }


        private void GuideCatch(CatchFeedback feedback)
        {
            chaseHud?.Land(feedback.Perfect);
            if (ftueHintText == null || !ftueHintText.transform.parent.gameObject.activeSelf) return;
            ftueHintText.transform.parent.gameObject.SetActive(false);
            GameSessionManager.Instance?.SetGuideSpeed(1f);
            nextCoachAt = hudClock + 5f;
            Notify("FIRST HIJACK!  /  FRESH TANK", UIManager.Ice, NoticePriority.Goal, 1.65f);
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                jsonSave.Data.tutorialCompleted = true;
                // LandCatch records the score before notifying this view.
                if (ScoreManager.Instance) ScoreManager.Instance.Checkpoint();
                else jsonSave.SaveAll();
            }
        }

        private void InitFTUEIfFirstRun()
        {
            steered = trackingDrag = false;
            nextCoachAt = hudClock + 2f;
            guideClock = nextGuideScan = focusTime = 0f;
            focusStage = 0;
            guideVehicle = null;
            bool done = false;
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                done = jsonSave.Data.tutorialCompleted;
            }

            if (ftueHintText == null) return;
            GameObject bannerObj = ftueHintText.transform.parent.gameObject;

            if (!done)
            {
                bannerObj.SetActive(true);
                trackingDrag = false;
                ftueHintText.text = "HOLD TO DRIVE";
                ftueHintText.enableAutoSizing = true;
                ftueHintText.fontSizeMin = 32;
                ftueHintText.fontSizeMax = 52;
                if (gesture == null)
                {
                    gesture = new GameObject("Gesture",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                    gesture.transform.SetParent(safeHudContainer,false);
                    gesture.rectTransform.sizeDelta = Vector2.one * 230f;
                    gesture.raycastTarget = false;
                    gesture.enabled = false;
                    guideLock = new GameObject("Catch brackets",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                    guideLock.transform.SetParent(safeHudContainer,false);
                    guideLock.rectTransform.sizeDelta = Vector2.one*184f;
                    guideLock.raycastTarget=false;
                    guideLock.enabled=false;
                    guideArrow = UIStyleHelper.CreateArcadeLabel(safeHudContainer,"Coach","",46,
                        Color.white,Vector2.zero,new Vector2(168,88),sharedFont);
                    guideArrow.raycastTarget = false;
                    guideArrow.enabled = false;
                    for (int i=0;i<guideSheets.Length;i++)
                        guideSheets[i] = Resources.Load<Texture2D>("UI/Tutorial/" + (GuideMotion)i);
                }
                ftueHintText.color = Color.white;
            }
            else
            {
                if (gesture != null) guideLock.enabled = gesture.enabled = guideArrow.enabled = false;
                bannerObj.SetActive(false);
            }
        }

        private BaseVehicle guideVehicle;
        private int guideVersion;
        private float nextGuideScan;

        private bool ValidGuideVehicle(BaseVehicle v, Vector3 origin)
        {
            if (v == null || !v.isActiveAndEnabled || !v.CanBeHijacked || v.IsPlayerHijacked ||
                v.IsRampAirborne || v == playerController.CurrentVehicle) return false;
            Vector3 d = v.transform.position - origin;
            return d.z >= 5f && d.z <= GameConstants.CONE_SWEEP_RADIUS_METERS && Mathf.Abs(d.x) <= 5.2f;
        }

        private BaseVehicle GuideTarget()
        {
            var traffic = playerController.Traffic?.Vehicles;
            if (traffic == null) return null;
            var origin = playerController.transform.position;
            bool retained = ValidGuideVehicle(guideVehicle, origin) && guideVehicle.SpawnVersion == guideVersion;
            if (guideClock < nextGuideScan && (retained || guideVehicle == null)) return guideVehicle;
            nextGuideScan = guideClock + .1f;
            BaseVehicle best = null;
            float cost = float.MaxValue;
            for (int i=0;i<traffic.Count;i++)
            {
                var v = traffic[i];
                if (!ValidGuideVehicle(v, origin)) continue;
                Vector3 d = v.transform.position-origin;
                float weight = Mathf.Abs(d.z-14f)+Mathf.Abs(d.x)*2f;
                if (Mathf.Abs(d.x) > 2.6f) weight += 4f;
                if (retained && v == guideVehicle) weight -= 3f;
                if (weight < cost) { cost = weight; best = v; }
            }
            guideVehicle = best;
            if (best != null) guideVersion = best.SpawnVersion;
            return best;
        }

        internal static Rect TutorialFrame(float seconds)
        {
            int f = (int)(seconds * 16f) % 16;
            const float inset = .5f / 512f;
            return new Rect((f%4)*.25f+inset,(3-f/4)*.25f+inset,.25f-2*inset,.25f-2*inset);
        }

        private void GuideAt(GuideMotion motion,BaseVehicle target = null)
        {
            Vector2 point = new Vector2(0,-safeHudContainer.rect.height*.12f);
            if (target != null)
            {
                if (guideCamera == null) guideCamera = Camera.main;
                if (guideCamera == null) return;
                var p = guideCamera.WorldToScreenPoint(target.RoofPivot.position);
                var canvas = ftueHintText.canvas;
                if (p.z<=0 || canvas==null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    safeHudContainer,p,canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera,
                    out point)) return;
                if (!safeHudContainer.rect.Contains(point)) return;
            }
            if (motion!=lastMotion) { lastMotion=motion; gestureStart=guideClock; }
            if (target && motion!=GuideMotion.Target && guideSheets[(int)GuideMotion.Target])
            {
                guideLock.texture=guideSheets[(int)GuideMotion.Target];
                guideLock.uvRect=TutorialFrame(guideClock);
                guideLock.rectTransform.anchoredPosition=point;
                showLock = true;
                // Keep the car and landing ring visible. The gesture can be performed anywhere.
                point.x += point.x>0 ? -172f : 172f;
                point.y = Mathf.Clamp(point.y-92f,safeHudContainer.rect.yMin+345,safeHudContainer.rect.yMax-245);
            }
            float pulse = Mathf.Sin(guideClock*6.28f);
            var sheet = guideSheets[(int)motion];
            if (sheet != null)
            {
                gesture.rectTransform.sizeDelta = Vector2.one*(target ? 174f : 218f);
                gesture.texture = sheet;
                gesture.uvRect = TutorialFrame(guideClock-gestureStart);
                gesture.rectTransform.anchoredPosition = point;
                showGesture = true;
                return;
            }
            // Lightweight cue until the optional gesture sheets are imported.
            if (target != null) point.y += 91f;
            if (motion == GuideMotion.Drag && !target) point.x += pulse*62f;
            else point.y += pulse*10f;
            guideArrow.rectTransform.anchoredPosition = point;
            guideArrow.color = Color.white;
            guideArrow.text = motion==GuideMotion.Drag ? "<  >" : motion==GuideMotion.Release ? "^" :
                motion==GuideMotion.Target ? "V" : "TAP";
            showArrow = true;
        }

        private void ShowStep(int step)
        {
            if (shownStep==step) return;
            shownStep=step;
            for(int i=0;i<guideSteps.Length;i++)
                guideSteps[i].color=i+1==step ? UIManager.Gold : i+1<step ? UIManager.Ice : UIManager.Panel;
        }

        private bool showLock, showGesture, showArrow;

        private static void SetGuideVisible(Behaviour element, bool visible)
        {
            if (element.enabled != visible) element.enabled = visible;
        }

        private void UpdateFTUEProgress()
        {
            showLock = showGesture = showArrow = false;
            if (ftueHintText == null || playerController == null) return;
            var banner = ftueHintText.transform.parent.gameObject;
            if (!banner.activeSelf || hudClock < actionUntil) return;
            guideClock += HudDelta;
            var state = playerController.CurrentState;
            var input = playerController.InputService;
            bool held = input?.IsHoldingTouch == true;
            ftueHintText.color = Color.white;
            if (state is SlowMoJumpingState jump)
            {
                trackingDrag = false;
                ShowStep(3);
                if (jump.IsDivingToTarget || jump.IsRush) ftueHintText.text = "TARGET LOCKED";
                else if (!jump.CatchArmed || jump.CurrentCatchCandidate == null)
                    ftueHintText.text = jump.HasWings ? "DRAG TO GLIDE" : "WATCH THE RING";
                else
                {
                    if (!jump.HasWings) Focus(3,.25f,2.25f);
                    ftueHintText.text = jump.HasWings ? "RELEASE TO CATCH" :
                        "TAP TO HIJACK";
                    ftueHintText.color = Color.white;
                    GuideAt(jump.HasWings ? GuideMotion.Release : GuideMotion.Tap,jump.CurrentCatchCandidate);
                }
                return;
            }
            if (state != playerController.RidingState) return;
            if (held)
            {
                if (!trackingDrag) holdStart = input.TouchPosition.x;
                trackingDrag = true;
                if (Mathf.Abs(input.TouchPosition.x-holdStart)>Screen.width*.035f) steered=true;
            }
            else trackingDrag=false;

            bool ready = playerController.RidingState.IsJumpReady;
            var target = ready ? GuideTarget() : null;
            if (target != null && held)
            {
                var d = target.transform.position-playerController.transform.position;
                if (Mathf.Abs(d.x)>2.6f || d.z>20f)
                {
                    ShowStep(1);
                    ftueHintText.text = Mathf.Abs(d.x)>2.6f ? (d.x<0 ? "DRAG LEFT" : "DRAG RIGHT") : "KEEP HOLDING";
                    // Demonstrate the drag while keeping the target brackets on the car.
                    GuideAt(Mathf.Abs(d.x)>2.6f ? GuideMotion.Drag : GuideMotion.Target,target);
                }
                else
                {
                    ShowStep(2);
                    Focus(2,.3f,2.6f);
                    ftueHintText.text = "RELEASE TO JUMP";
                    ftueHintText.color = Color.white;
                    GuideAt(GuideMotion.Release,target);
                }
            }
            else
            {
                ShowStep(1);
                Focus(1,.46f,3f);
                ftueHintText.text = !held ? "HOLD TO DRIVE" : steered ? "KEEP HOLDING" : "DRAG TO STEER";
                if (!held || !steered) GuideAt(GuideMotion.Drag);
            }
        }
    }
}
