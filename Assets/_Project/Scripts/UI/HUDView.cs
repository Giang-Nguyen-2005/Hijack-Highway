using System.Collections;
using HijackHighway.Core;
using HijackHighway.Core.Events;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Player.PlayerFSM;
using HijackHighway.Gameplay.Vehicles;
using HijackHighway.Systems.Audio;
using HijackHighway.Systems.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// <summary>
    /// Store-Grade In-Game HUD View skinned with Kenney 9-slice glossy sprites & crisp 2x icons.
    /// </summary>
    public class HUDView : MonoBehaviour
    {
        [Header("UI Component References")]
        [SerializeField] private TextMeshProUGUI scoreText;
        [SerializeField] private TextMeshProUGUI coinsText;
        [SerializeField] private Image fuelFillImage;
        [SerializeField] private Image fuelTrackImage;
        [SerializeField] private Slider fuelSlider;
        [SerializeField] private TextMeshProUGUI warningAlertText;
        [SerializeField] private TextMeshProUGUI hijackBannerText;

        [Header("Bonus Popup")]
        [SerializeField] private Color normalFuelColor = new Color(0.22f, 0.88f, 0.36f, 1.0f);

        [Header("Event Channels")]
        [SerializeField] private IntEventChannelSO onScoreChangedChannel;
        [SerializeField] private IntEventChannelSO onCoinsChangedChannel;
        [SerializeField] private FloatEventChannelSO onFuelPercentChangedChannel;

        private PlayerController playerController;
        private ScoreManager scoreManager;
        private TMP_FontAsset sharedFont;

        private RectTransform safeHudContainer;
        private RectTransform safeBounds;
        private void FitHud()
        {
            var size=safeBounds.rect.size;
            if(size.x<=0 || size.y<=0 || fittedSize==size) return;
            fittedSize=size;
            float scale=Mathf.Min(size.x/1080f,size.y/1180f);
            safeHudContainer.localScale=Vector3.one*scale;
            safeHudContainer.sizeDelta=size/scale;
        }
        private TextMeshProUGUI missionTrackerText;
        private CanvasGroup tutorialGroup;
        private Image guideShade, searchShade;
        private float shadeAmount;

        private void UpdateSearchShade(HighwayActionDirector director)
        {
            float target=director ? director.Searchlight : 0;
            if(shadeAmount==target) return;
            shadeAmount=Mathf.MoveTowards(shadeAmount,target,HudDelta*3.6f);
            searchShade.enabled=shadeAmount>0;
            searchShade.color=new Color(.014f,.028f,.082f,.09f*shadeAmount);
        }
        private float focusTime, focusRate = 1f;
        private int focusStage;
        private void Focus(int stage, float rate, float seconds)
        {
            if (stage != focusStage) { focusStage = stage; focusTime = 0f; }
            focusTime += HudDelta;
            if (focusTime < seconds && guideClock < 35f) focusRate = rate;
        }
        private TextMeshProUGUI ftueHintText;
        private TextMeshProUGUI rewardLabel;
        private float messageUntil;
        private Coroutine coinPunchCoroutine;
        private RectTransform coinBadgeRect;
        private Button pauseButton;
        private RaceMeters meters;
        private CutInPresenter cutIns;
#if UNITY_EDITOR
        [ContextMenu("Preview Police Cut-In")] private void PreviewAirCut()=>cutIns?.PlayStrip(CutIn.Police, true);
        [ContextMenu("Preview Fever")] private void PreviewFever()=>cutIns?.PlayStrip(CutIn.Fever, true);
        [ContextMenu("Preview Bounce Rush")] private void PreviewBounce()=>cutIns?.PlayStrip(CutIn.Rush, true);
        [ContextMenu("Preview Wingsuit")] private void PreviewWing()=>cutIns?.PlayStrip(CutIn.Wings, true);
        [ContextMenu("Preview Cash Spill")] private void PreviewCash()=>cutIns?.PlayStrip(CutIn.Cash, true);
        [ContextMenu("Preview Getaway")] private void PreviewEscape()=>cutIns?.PlayStrip(CutIn.Escape, true);
        [ContextMenu("Preview New Best")] private void PreviewRecord()=>cutIns?.PlayStrip(CutIn.Record, true);
#endif

        private ChaseHud chaseHud;
        private GameObject turnPlate;
        private TextMeshProUGUI turnCue;


        private Vector3 initialScoreScale = Vector3.one;
        private Coroutine scorePunchCoroutine;
        private int lastMilestoneScore;
        private float currentFuelPercent = 1.0f;
        private bool announcedRecord;
        private float hudClock;
        private static float HudDelta => GameSessionManager.Instance?.CurrentState == SessionState.Playing
            ? Time.unscaledDeltaTime : 0f;
        private Vector2 fittedSize;
        private int lastProgress = -1;
        private bool lastCompleted;
        private string missionFormat, previousMission;
        private VehicleRageController hudTank;
        private BaseVehicle hudVehicle;
        private int displayedCoins = -1, displayedScore = -1;

        private void Awake()
        {
            playerController = FindFirstObjectByType<PlayerController>();
            scoreManager = FindFirstObjectByType<ScoreManager>();

            if (scoreText == null)
            {
                var texts = GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in texts)
                {
                    if (t.name.ToLowerInvariant().Contains("score")) { scoreText = t; break; }
                }
                if (scoreText == null && texts.Length > 0) scoreText = texts[0];
            }

            if (scoreText != null)
            {
                initialScoreScale = scoreText.transform.localScale;
                sharedFont = scoreText.font;
            }

            // The scene still references the legacy fuel widgets.
            if (fuelFillImage != null) fuelFillImage.enabled = false;
            if (fuelTrackImage != null) fuelTrackImage.enabled = false;
            if (fuelSlider != null && fuelSlider.gameObject != gameObject) fuelSlider.gameObject.SetActive(false);
            if (warningAlertText != null) warningAlertText.enabled = false;

            BuildEnhancedHudWidgets();
        }

        private void BuildEnhancedHudWidgets()
        {
            var ui=GetComponentInParent<UIManager>(true);
            if(!ui) ui=FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
            if(ui) ui.InitFront();

            // Stretch HUDPanel itself to full-screen
            var hudRect = GetComponent<RectTransform>();
            if (hudRect != null)
            {
                hudRect.anchorMin = Vector2.zero;
                hudRect.anchorMax = Vector2.one;
                hudRect.offsetMin = Vector2.zero;
                hudRect.offsetMax = Vector2.zero;
                hudRect.anchoredPosition = Vector2.zero;
            }

            // Cover the entire viewport behind the controls, including the unsafe margins.
            searchShade=new GameObject("Searchlight contrast",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            var shade=searchShade.rectTransform;
            shade.SetParent(transform,false);
            shade.SetAsFirstSibling();
            shade.anchorMin=Vector2.zero;
            shade.anchorMax=Vector2.one;
            shade.offsetMin=shade.offsetMax=Vector2.zero;
            searchShade.raycastTarget=false;
            searchShade.enabled=false;
            GameObject containerObj = new GameObject("SafeHUDContainer");
            containerObj.transform.SetParent(transform, false);
            safeHudContainer = containerObj.AddComponent<RectTransform>();
            safeHudContainer.anchorMin = Vector2.zero;
            safeHudContainer.anchorMax = Vector2.one;
            safeHudContainer.offsetMin = Vector2.zero;
            safeHudContainer.offsetMax = Vector2.zero;
            containerObj.AddComponent<SafeAreaFitter>();
            safeBounds=safeHudContainer;
            safeHudContainer=(RectTransform)new GameObject("HUD layout",typeof(RectTransform)).transform;
            safeHudContainer.SetParent(safeBounds,false);
            safeHudContainer.anchorMin=safeHudContainer.anchorMax=safeHudContainer.pivot=Vector2.one*.5f;
            FitHud();

            if(ui)
            {
                var track=ui.Art(safeHudContainer,"Distance",196,-60,168,78,UIManager.Ink);
                track.rectTransform.anchorMin=track.rectTransform.anchorMax=Vector2.up;
                if(!scoreText) scoreText=ui.Copy(safeHudContainer,"0m",0,0,150,76,47,Color.white,true);
            }
            if (scoreText != null)
            {
                scoreText.transform.SetParent(safeHudContainer,false);
                var r=scoreText.rectTransform;
                r.anchorMin=r.anchorMax=Vector2.up;
                r.pivot=Vector2.one*.5f;
                r.anchoredPosition=new Vector2(196,-60);
                r.sizeDelta=new Vector2(147,76);
                initialScoreScale=r.localScale=Vector3.one;
                UIStyleHelper.StyleArcadeText(scoreText,49f,Color.white,sharedFont,true);
                scoreText.enableAutoSizing=true;
                scoreText.fontSizeMin=20;
                scoreText.fontSizeMax=49;
                if(ui) ui.SetHudFont(scoreText);
                scoreText.textWrappingMode=TextWrappingModes.NoWrap;
            }

            meters = new RaceMeters(safeHudContainer, sharedFont,ui);
            chaseHud = new ChaseHud(safeHudContainer, sharedFont,ui);
            cutIns = new CutInPresenter(safeHudContainer);
            turnCue = UIStyleHelper.CreateArcadeLabel(safeHudContainer,"PoliceTurnCue","",45,
                Color.white,Vector2.zero,new Vector2(0,82),sharedFont);
            if(ui)
            {
                var strip=ui.Art(safeHudContainer,"Exit direction",0,-176,756,80,UIManager.Ink);
                strip.rectTransform.anchorMin=strip.rectTransform.anchorMax=Vector2.up;
                turnPlate=strip.gameObject;
                turnPlate.SetActive(false);
                turnCue.transform.SetAsLastSibling();
                ui.SetHudFont(turnCue);
            }
            turnCue.rectTransform.anchorMin = new Vector2(.18f,1);
            turnCue.rectTransform.anchorMax = new Vector2(.82f,1);
            turnCue.rectTransform.anchoredPosition = new Vector2(0,-176);
            turnCue.enableAutoSizing = true;
            turnCue.fontSizeMin = 18;
            turnCue.fontSizeMax = 45;
            turnCue.raycastTarget = false;
            turnCue.enabled = false;

            var pause=new GameObject("Pause",typeof(RectTransform),typeof(Image),typeof(Button));
            var pr=(RectTransform)pause.transform;
            pr.SetParent(safeHudContainer,false);
            pr.anchorMin=pr.anchorMax=Vector2.up;
            pr.sizeDelta=new Vector2(110,114);
            pr.anchoredPosition=new Vector2(62,-60);
            pause.GetComponent<Image>().color=Color.clear;
            pauseButton=pause.GetComponent<Button>();
            pauseButton.navigation=new Navigation{mode=Navigation.Mode.None};
            if(ui)
            {
                pauseButton.targetGraphic=ui.Art(pr,"Pause plate",0,0,84,78,UIManager.Ink);
                for(int i=-1;i<=1;i+=2)
                    ui.Art(pr,"Pause bar",i*10,0,10,34,UIManager.Gold,null);
                pause.AddComponent<JuicyButtonAnimator>();
            }
            else UIStyleHelper.CreateArcadeLabel(pr,"Pause symbol","II",41,Color.white,Vector2.zero,pr.sizeDelta,sharedFont);
            pauseButton.onClick.AddListener(() =>
            {
                PlayClick();
                if (GameSessionManager.Instance != null) GameSessionManager.Instance.PauseGame();
            });

            if(coinsText && coinsText!=scoreText) coinsText.enabled=false;
            coinsText=UIStyleHelper.CreateIconPillBadge(safeHudContainer,"CoinsBadge","0",null,
                UIManager.Ink,Color.white,UIManager.Gold,Vector2.one,Vector2.one,Vector2.one,
                new Vector2(-24,-21),new Vector2(218,78),41,sharedFont);
            coinBadgeRect=(RectTransform)coinsText.transform.parent;
            if(ui)
            {
                ui.Print(coinBadgeRect,"Wallet",-72,0,55,55);
                coinsText.rectTransform.offsetMin=new Vector2(65,4);
                ui.SetHudFont(coinsText);
            }
            coinsText.enableAutoSizing=true;
            coinsText.fontSizeMin=21;
            coinsText.fontSizeMax=41;
            coinsText.textWrappingMode=TextWrappingModes.NoWrap;

            // The footer has one message slot. Keep the centre of the road clear.
            missionTrackerText = UIStyleHelper.CreateIconPillBadge(
                safeHudContainer,"RunStatus","",null,new Color(.035f,.06f,.12f,.79f),
                Color.white,Color.white,Vector2.zero,Vector2.zero,Vector2.zero,
                new Vector2(24,24),new Vector2(708,92),31,sharedFont);
            missionTrackerText.enableAutoSizing=true;
            missionTrackerText.fontSizeMin=20;
            missionTrackerText.richText=true;
            missionTrackerText.overrideColorTags=false;
            missionTrackerText.fontSizeMax=31;
            missionTrackerText.textWrappingMode=TextWrappingModes.NoWrap;
            var panel=missionTrackerText.transform.parent;
            rewardLabel=UIStyleHelper.CreateArcadeLabel(panel,"Latest reward","",32,Color.white,
                Vector2.zero,new Vector2(652,76),sharedFont);
            rewardLabel.enableAutoSizing=true;
            rewardLabel.fontSizeMin=18;
            rewardLabel.fontSizeMax=36;
            rewardLabel.textWrappingMode=TextWrappingModes.NoWrap;
            rewardLabel.gameObject.SetActive(false);
            guideShade = new GameObject("Tutorial shade",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            guideShade.transform.SetParent(safeHudContainer,false);
            guideShade.transform.SetAsFirstSibling();
            guideShade.rectTransform.anchorMin=Vector2.zero;
            guideShade.rectTransform.anchorMax=Vector2.one;
            guideShade.rectTransform.offsetMin=Vector2.one*-260f;
            guideShade.rectTransform.offsetMax=Vector2.one*260f;
            guideShade.raycastTarget=false;
            guideShade.enabled=false;
            ftueHintText=UIStyleHelper.CreateIconPillBadge(safeHudContainer,"FTUEHintBanner","",null,
                new Color(.04f,.07f,.14f,.91f),Color.white,Color.white,Vector2.zero,Vector2.zero,Vector2.zero,
                new Vector2(0,142),new Vector2(990,156),50,sharedFont);
            var coach = (RectTransform)ftueHintText.transform.parent;
            coach.anchorMin=coach.anchorMax=coach.pivot=new Vector2(.5f,0);
            coach.anchoredPosition=new Vector2(0,142);
            ftueHintText.enableAutoSizing=true;
            ftueHintText.fontSizeMin=29;
            ftueHintText.fontSizeMax=52;
            ftueHintText.textWrappingMode=TextWrappingModes.NoWrap;
            ftueHintText.alignment = TextAlignmentOptions.Center;
            ftueHintText.raycastTarget=false;
            tutorialGroup = ftueHintText.transform.parent.gameObject.AddComponent<CanvasGroup>();
            tutorialGroup.blocksRaycasts = false;
            for (int i=0; i<guideSteps.Length; i++)
            {
                var mark=new GameObject("Step "+(i+1),typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                mark.transform.SetParent(coach,false);
                mark.rectTransform.sizeDelta=new Vector2(112,9);
                mark.rectTransform.anchoredPosition=new Vector2((i-1)*124,87);
                mark.raycastTarget=false;
                guideSteps[i]=mark;
            }
            ftueHintText.transform.parent.gameObject.SetActive(false);

            if(ui)
            {
                ui.SetHudFont(missionTrackerText);
                ui.SetHudFont(rewardLabel);
                ui.SetHudFont(ftueHintText);
                missionTrackerText.transform.parent.GetComponent<Image>().color=new Color32(10,18,37,237);
            }
        }

        private void OnEnable()
        {
            if (onScoreChangedChannel != null) onScoreChangedChannel.OnEventRaised += UpdateScoreUI;
            if (onCoinsChangedChannel != null) onCoinsChangedChannel.OnEventRaised += UpdateCoinsUI;
            if (onFuelPercentChangedChannel != null) onFuelPercentChangedChannel.OnEventRaised += UpdateFuelUI;

            ScoreManager.OnScoreChangedGlobal += UpdateScoreUI;
            ScoreManager.OnCoinsChangedGlobal += UpdateCoinsUI;
            HighwayCoin.OnCoinCollectedGlobal += FlyCoin;
            ScoreManager.OnBonusPopupGlobal += HandleBonusPopup;
            ScoreManager.OnMissionCompletedGlobal += HandleMissionCompleted;
            BaseVehicle.OnSkillActivatedGlobal += HandleSkillBanner;
            HighwayPowerup.OnPowerupCollectedGlobal += HandlePowerupCollected;
            HighwayActionDirector.OnActionBannerGlobal += HandleActionBanner;
            VehicleRageController.OnFuelChangedGlobal += UpdateFuelUI;
            RodeoCaptureTag.OnVehicleCaptured += HandleRodeoVehicleCaptured;

            messageUntil = actionUntil = 0f;
            pendingNotice = default;
            currentPriority = NoticePriority.Bonus;
            displayedScore = displayedCoins = -1;
            lastProgress = -1;
            if (scoreText != null) scoreText.transform.localScale = initialScoreScale;
            PlayerController.OnCatchLanded += GuideCatch;
            InitFTUEIfFirstRun();
            UpdateCoinsUI(scoreManager != null ? scoreManager.CurrentRunCoins : 0);
        }

        private void OnDisable()
        {
            if (GameSessionManager.Instance != null) GameSessionManager.Instance.SetGuideSpeed(1f);
            if (guideShade != null) guideShade.enabled = false;
            if (onScoreChangedChannel != null) onScoreChangedChannel.OnEventRaised -= UpdateScoreUI;
            if (onCoinsChangedChannel != null) onCoinsChangedChannel.OnEventRaised -= UpdateCoinsUI;
            if (onFuelPercentChangedChannel != null) onFuelPercentChangedChannel.OnEventRaised -= UpdateFuelUI;

            ScoreManager.OnScoreChangedGlobal -= UpdateScoreUI;
            ScoreManager.OnCoinsChangedGlobal -= UpdateCoinsUI;
            HighwayCoin.OnCoinCollectedGlobal -= FlyCoin;
            foreach (var icon in coinFlights) if (icon != null) icon.gameObject.SetActive(false);
            ScoreManager.OnBonusPopupGlobal -= HandleBonusPopup;
            ScoreManager.OnMissionCompletedGlobal -= HandleMissionCompleted;
            PlayerController.OnCatchLanded -= GuideCatch;
            shadeAmount=0;
            if(searchShade) searchShade.enabled=false;
            chaseHud?.ResetCatch();
            cutIns?.Hide(GameSessionManager.Instance?.CurrentState == SessionState.Paused);
            BaseVehicle.OnSkillActivatedGlobal -= HandleSkillBanner;
            HighwayPowerup.OnPowerupCollectedGlobal -= HandlePowerupCollected;
            HighwayActionDirector.OnActionBannerGlobal -= HandleActionBanner;
            VehicleRageController.OnFuelChangedGlobal -= UpdateFuelUI;
            RodeoCaptureTag.OnVehicleCaptured -= HandleRodeoVehicleCaptured;
        }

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
        private bool trackingDrag, steered, skillHintShown;
        

        private void GuideCatch(CatchFeedback feedback)
        {
            chaseHud?.Land(feedback.Perfect);
            if (ftueHintText == null || !ftueHintText.transform.parent.gameObject.activeSelf) return;
            ftueHintText.transform.parent.gameObject.SetActive(false);
            GameSessionManager.Instance?.SetGuideSpeed(1f);
            Notify("FIRST HIJACK!   /   KEEP SWITCHING CARS", UIManager.Ice, NoticePriority.Goal, 1.75f);
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                jsonSave.Data.tutorialCompleted = true;
                jsonSave.SaveAll();
            }
        }

        private void InitFTUEIfFirstRun()
        {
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
                ftueHintText.text = "HOLD & DRAG TO STEER";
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

        private readonly RectTransform[] coinFlights = new RectTransform[8];
        private readonly Vector2[] flightStarts = new Vector2[8];
        private readonly float[] flightAges = new float[8];
        private int flightIndex;
        private Camera coinCamera;

        private void FlyCoin(Vector3 position, int amount)
        {
            if (coinsText == null || !isActiveAndEnabled) return;
            if (coinCamera == null) coinCamera = Camera.main;
            if (coinCamera == null) return;
            Vector3 screen = coinCamera.WorldToScreenPoint(position);
            if (screen.z <= 0f) return;
            int i = flightIndex++ % coinFlights.Length;
            if (coinFlights[i] == null)
            {
                var icon = new GameObject("Flying coin",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                icon.raycastTarget = false;
                icon.texture=Resources.Load<Texture2D>("Rewards/Coin");
                coinFlights[i] = icon.rectTransform;
                coinFlights[i].SetParent(transform,false);
                coinFlights[i].sizeDelta = Vector2.one*32f;
            }
            var canvas = coinsText.canvas;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,screen,cam,out flightStarts[i]);
            flightAges[i]=0f;
            coinFlights[i].localPosition=flightStarts[i];
            coinFlights[i].gameObject.SetActive(true);
        }

        private void Update()
        {
            FitHud();
            if (GameSessionManager.Instance?.CurrentState != SessionState.Playing) return;
            hudClock += HudDelta;
            if (pendingNotice.Text != null && hudClock >= messageUntil)
            {
                var next=pendingNotice;
                pendingNotice=default;
                if (hudClock<next.Expires) Notify(next.Text,next.Tint,next.Priority,next.Duration);
            }
            var director = HighwayActionDirector.Instance;
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            if (scoreManager == null) scoreManager = ScoreManager.Instance;
            focusRate = 1f;
            UpdateFTUEProgress();
            bool tutorial = ftueHintText.transform.parent.gameObject.activeSelf && hudClock >= actionUntil;
            UpdateSearchShade(director);
            cutIns?.Tick(director, playerController, scoreManager, tutorial, HudDelta);
            var comboCar = playerController != null && playerController.CurrentVehicle != null
                ? playerController.CurrentVehicle.transform : null;
            chaseHud.TickCombo(scoreManager,HudDelta,tutorial || (director!=null && (director.ShowingTurn || director.Prompt)),comboCar);
            chaseHud.TickSpeedLines(!tutorial && CasualUpgradeHelper.ActiveFeverPowerupTimer>0f,HudDelta);
            tutorialGroup.alpha = tutorial ? 1f : 0f;
            bool guiding = tutorial && playerController != null &&
                (playerController.CurrentState == playerController.RidingState || playerController.CurrentState == playerController.JumpingState)
                && director?.JunctionLive != true;
            chaseHud.Tick(director,guiding);
            if (tutorial && !guiding) tutorialGroup.alpha = 0f;
            if (!guiding && gesture != null) guideLock.enabled = gesture.enabled = guideArrow.enabled = false;
            GameSessionManager.Instance.SetGuideSpeed(guiding ? focusRate : 1f);
            guideShade.enabled = guiding;
            if (guiding) guideShade.color = new Color(.014f,.022f,.065f,focusRate < 1f ? .39f : .17f);
            var status=missionTrackerText.transform.parent.gameObject;
            bool hideStatus = guiding || (ScoreManager.LearningControls && hudClock>=messageUntil);
            if (status.activeSelf == hideStatus) status.SetActive(!hideStatus);
            if (!hideStatus && !skillHintShown && scoreManager != null &&
                scoreManager.PreviousBest < 300 && scoreManager.CurrentDistanceScore < 600 &&
                hudClock >= messageUntil)
            {
                skillHintShown = true;
                Notify("HIJACK TO CHARGE\nAUTO SKILL AT 100%",UIManager.Gold,NoticePriority.Skill,2.5f);
            }
            bool reward=hudClock<messageUntil;
            missionTrackerText.enabled=!reward;
            if(rewardLabel.gameObject.activeSelf!=reward) rewardLabel.gameObject.SetActive(reward);
            turnCue.enabled = director != null && director.TurnHint != null;
            if(turnPlate && turnPlate.activeSelf!=turnCue.enabled) turnPlate.SetActive(turnCue.enabled);
            if (turnCue.enabled)
            {
                turnCue.text = director.TurnHint;
                turnCue.color = director.TurnColor;
            }
            for (int i=0;i<coinFlights.Length;i++)
            {
                var icon = coinFlights[i];
                if (icon == null || !icon.gameObject.activeSelf) continue;
                flightAges[i] += Time.deltaTime;
                float t = Mathf.Clamp01(flightAges[i]/.36f);
                Vector2 dest = transform.InverseTransformPoint(coinsText.transform.position);
                icon.localPosition = Vector2.Lerp(flightStarts[i],dest,t*t) +
                    new Vector2(-75f,120f)*Mathf.Sin(t*Mathf.PI);
                icon.localScale = Vector3.one*(1f-.55f*t);
                if (t>=1f) icon.gameObject.SetActive(false);
            }
            if (playerController != null && playerController.CurrentVehicle != null)
            {
                BaseVehicle v = playerController.CurrentVehicle;
                if (onFuelPercentChangedChannel == null)
                {
                    if (hudVehicle != v)
                    {
                        hudVehicle = v;
                        hudTank = v.GetComponent<VehicleRageController>();
                    }
                    if (hudTank != null) UpdateFuelUI(hudTank.FuelNormalized);
                }
            }

            var ridden = playerController != null ? playerController.CurrentVehicle : null;
            meters.Tick(currentFuelPercent, scoreManager, ridden != null && ridden.IsPlayerHijacked &&
                ridden.IsOperational && playerController.CurrentState == playerController.RidingState &&
                BaseVehicle.GlobalSpeedScale > .05f);

            if (!hideStatus && !reward && missionTrackerText != null && scoreManager != null)
            {
                bool rebuild = missionFormat == null ||
                    lastCompleted != scoreManager.IsMissionCompleted || previousMission != scoreManager.ActiveMissionDescription;
                if (!rebuild && lastProgress == scoreManager.MissionProgress) return;
                lastProgress = scoreManager.MissionProgress;
                if (rebuild)
                {
                    lastCompleted = scoreManager.IsMissionCompleted;
                    previousMission = scoreManager.ActiveMissionDescription;
                    missionFormat = lastCompleted
                        ? $"MISSION DONE! (+{scoreManager.MissionRewardCoins} COINS)"
                        : previousMission + " ({0}/{1})";
                }
                missionTrackerText.SetText(missionFormat,
                    Mathf.Min(lastProgress, scoreManager.MissionTarget), scoreManager.MissionTarget);
            }
        }

        private BaseVehicle GuideTarget()
        {
            var traffic = playerController.Traffic?.Vehicles;
            if (traffic == null) return null;
            var origin = playerController.transform.position;
            BaseVehicle best = null;
            float cost = float.MaxValue;
            for (int i=0;i<traffic.Count;i++)
            {
                var v = traffic[i];
                if (v == null || !v.isActiveAndEnabled || !v.CanBeHijacked || v.IsPlayerHijacked ||
                    v.IsRampAirborne || v == playerController.CurrentVehicle) continue;
                Vector3 d = v.transform.position-origin;
                if (d.z < 5 || d.z > GameConstants.CONE_SWEEP_RADIUS_METERS || Mathf.Abs(d.x)>5.2f) continue;
                float weight = Mathf.Abs(d.z-14f)+Mathf.Abs(d.x)*2f;
                if (weight < cost) { cost = weight; best = v; }
            }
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
                guideLock.enabled=true;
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
                gesture.enabled = true;
                return;
            }
            // Lightweight cue until the optional gesture sheets are imported.
            if (target != null) point.y += 91f;
            if (motion == GuideMotion.Drag) point.x += pulse*90f;
            else point.y += pulse*10f;
            guideArrow.rectTransform.anchoredPosition = point;
            guideArrow.color = Color.white;
            guideArrow.text = motion==GuideMotion.Drag ? "<  >" : motion==GuideMotion.Release ? "^" :
                motion==GuideMotion.Target ? "V" : "TAP";
            guideArrow.enabled = true;
        }

        private void ShowStep(int step)
        {
            if (shownStep==step) return;
            shownStep=step;
            for(int i=0;i<guideSteps.Length;i++)
                guideSteps[i].color=i+1==step ? UIManager.Gold : i+1<step ? UIManager.Ice : UIManager.Panel;
        }

        private void UpdateFTUEProgress()
        {
            if (gesture != null) guideLock.enabled = gesture.enabled = guideArrow.enabled = false;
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
                    ftueHintText.text = jump.HasWings ? "DRAG TO GLIDE" : "WATCH THE RING\nWAIT FOR GREEN";
                else
                {
                    if (!jump.HasWings) Focus(3,.25f,2.25f);
                    ftueHintText.text = jump.HasWings ? "RELEASE TO CATCH" :
                        "TAP NOW TO HIJACK";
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
                    ftueHintText.text = Mathf.Abs(d.x)>2.6f ? (d.x<0 ? "DRAG LEFT TO LINE UP" : "DRAG RIGHT TO LINE UP") : "KEEP HOLDING\nGET CLOSER";
                    GuideAt(GuideMotion.Target,target);
                }
                else
                {
                    ShowStep(2);
                    Focus(2,.3f,2.6f);
                    ftueHintText.text = "LIFT YOUR FINGER\nTO JUMP";
                    ftueHintText.color = Color.white;
                    GuideAt(GuideMotion.Release,target);
                }
            }
            else
            {
                ShowStep(1);
                Focus(1,.46f,3f);
                ftueHintText.text = held && steered ? "KEEP HOLDING\nLINE UP WITH A CAR" : "HOLD YOUR FINGER DOWN\nDRAG LEFT OR RIGHT";
                GuideAt(GuideMotion.Drag);
            }
        }

        public void UpdateScoreUI(int score)
        {
            if (scoreText != null)
            {
                bool beat = scoreManager != null && scoreManager.PreviousBest > 0 && score > scoreManager.PreviousBest;
                if (displayedScore == score) return;
                displayedScore = score;
                scoreText.SetText("{0}m", score);
                if (beat && !announcedRecord)
                {
                    announcedRecord = true;
                    Notify("NEW PERSONAL BEST!", UIManager.Gold, NoticePriority.Goal, 1.35f);
                    HijackHighway.Gameplay.Mechanics.CameraController.Instance?.CelebrateRecord();
                    if (ServiceLocator.TryGet<HapticService>(out var haptic)) haptic.TriggerImpactHaptic(false);
                    TriggerScorePopAnimation();
                }

                else if (score > 0 && score / 100 > lastMilestoneScore / 100)
                {
                    TriggerScorePopAnimation();
                }
                lastMilestoneScore = score;
            }
        }

        private void TriggerScorePopAnimation()
        {
            if (scorePunchCoroutine != null) StopCoroutine(scorePunchCoroutine);
            scorePunchCoroutine = StartCoroutine(ScorePunchRoutine());
        }

        private IEnumerator ScorePunchRoutine()
        {
            float duration = 0.35f;
            float elapsed = 0f;
            Vector3 punchScale = initialScoreScale * 1.09f;

            while (elapsed < duration)
            {
                elapsed += HudDelta;
                float curve = Mathf.Sin((elapsed / duration) * Mathf.PI);
                if (scoreText != null)
                {
                    scoreText.transform.localScale = Vector3.Lerp(initialScoreScale, punchScale, curve);
                }
                yield return null;
            }

            if (scoreText != null) scoreText.transform.localScale = initialScoreScale;
        }

        public void UpdateCoinsUI(int coins)
        {
            if (coins == displayedCoins) return;
            displayedCoins = coins;
            if (coinsText != null) coinsText.SetText("{0}", coins);
            if (coinBadgeRect != null && coins > 0 && gameObject.activeInHierarchy)
            {
                if (coinPunchCoroutine != null) StopCoroutine(coinPunchCoroutine);
                coinPunchCoroutine = StartCoroutine(CoinBadgePunchRoutine());
            }
        }

        private IEnumerator CoinBadgePunchRoutine()
        {
            float elapsed = 0f;
            const float dur = 0.22f;
            while (elapsed < dur)
            {
                elapsed += HudDelta;
                float s = 1.0f + Mathf.Sin((elapsed / dur) * Mathf.PI) * 0.065f;
                if (coinBadgeRect != null) coinBadgeRect.localScale = Vector3.one * s;
                yield return null;
            }
            if (coinBadgeRect != null) coinBadgeRect.localScale = Vector3.one;
        }

        public void UpdateFuelUI(float fuelPercent)
        {
            currentFuelPercent = Mathf.Clamp01(fuelPercent);
        }

        // A single footer slot keeps the road clear. Never replay stale steering instructions.
        private enum NoticePriority { Bonus, Skill, Item, Goal, Route }
        private NoticePriority currentPriority;
        private (string Text, Color Tint, NoticePriority Priority, float Duration, float Expires) pendingNotice;
        private float actionUntil;

        private void Notify(string text, Color tint, NoticePriority priority, float duration)
        {
            if (!isActiveAndEnabled || !rewardLabel || string.IsNullOrEmpty(text)) return;
            if (hudClock < messageUntil && priority < currentPriority)
            {
                if (priority >= NoticePriority.Item && (pendingNotice.Text == null ||
                    hudClock>=pendingNotice.Expires || priority>=pendingNotice.Priority))
                    pendingNotice=(text,tint,priority,duration,hudClock+3f);
                return;
            }
            currentPriority=priority;
            rewardLabel.text=text;
            rewardLabel.color=tint;
            messageUntil=hudClock+duration;
            if (priority==NoticePriority.Route) actionUntil=messageUntil;
        }

        private void HandleBonusPopup(int coins, string label)
            => Notify(label,UIManager.Gold,NoticePriority.Bonus,1.12f);

        private void HandleMissionCompleted(string message)
            => Notify(message,new Color32(80,255,164,255),NoticePriority.Goal,1.6f);

        private void HandleSkillBanner(string skillMsg)
        {
            if (skillMsg == "RUSH FARE! 2x COINS + NEAR MISSES")
                skillMsg = "RUSH FARE!\n2x COINS + NEAR MISSES";
            Notify(skillMsg,UIManager.Ice,NoticePriority.Skill,1.12f);
        }


        private void HandlePowerupCollected(CasualPowerupType type, string bannerMsg)
        {
            Color32 color = type == CasualPowerupType.Shield ? new Color32(87,255,158,255) :
                type == CasualPowerupType.Shockwave ? new Color32(255,134,219,255) : new Color32(79,232,255,255);
            Notify(bannerMsg,color,NoticePriority.Item,1.25f);
        }

        private void HandleActionBanner(string msg, Color col)
        {
            bool wings=msg=="CATCH THE BLUE WINGS!" || (msg!=null && msg.StartsWith("WINGSUIT "));
            Notify(msg,col,NoticePriority.Route,wings ? 2f : 1.35f);
        }

        private void HandleRodeoVehicleCaptured(string vehicleName)
        {
            ShopView.RememberCapture(vehicleName);
            Notify($"CAPTURED & UNLOCKED!\n{vehicleName.ToUpperInvariant()}",new Color32(87,255,158,255),NoticePriority.Goal,1.7f);
        }

        private void PlayClick()
        {
            if (ServiceLocator.TryGet<IAudioService>(out var audio))
            {
                audio.PlayUIClick();
            }
        }
    }
}
