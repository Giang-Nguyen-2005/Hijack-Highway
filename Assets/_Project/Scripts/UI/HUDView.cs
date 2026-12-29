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
    /// In-run HUD and event bindings. The coach's lines live in HUDView.Tutorial.cs.
    /// </summary>
    public partial class HUDView : MonoBehaviour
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
        private TextMeshProUGUI missionTrackerText, missionCount;
        private Image searchShade;
        private float shadeAmount;

        private void UpdateSearchShade(HighwayActionDirector director)
        {
            float target=director ? director.Searchlight : 0;
            if(shadeAmount==target) return;
            shadeAmount=Mathf.MoveTowards(shadeAmount,target,HudDelta*3.6f);
            searchShade.enabled=shadeAmount>0;
            searchShade.color=new Color(.014f,.028f,.082f,.09f*shadeAmount);
        }
        private TextMeshProUGUI rewardLabel;
        private float messageUntil;
        private Coroutine coinPunchCoroutine;
        private RectTransform coinBadgeRect;
        private Button pauseButton;
        private RaceMeters meters;
        private CutInPresenter cutIns;
        private SkillReady ready;
        private HuntCard hunt;
#if UNITY_EDITOR
        [ContextMenu("Preview Police Cut-In")] private void PreviewAirCut()=>cutIns?.PlayStrip(CutIn.Police, true);
        [ContextMenu("Preview Fever")] private void PreviewFever()=>cutIns?.PlayStrip(CutIn.Fever, true);
        [ContextMenu("Preview Bounce Rush")] private void PreviewBounce()=>cutIns?.PlayStrip(CutIn.Rush, true);
        [ContextMenu("Preview Wingsuit")] private void PreviewWing()=>cutIns?.PlayStrip(CutIn.Wings, true);
        [ContextMenu("Preview Cash Spill")] private void PreviewCash()=>cutIns?.PlayStrip(CutIn.Cash, true);
        [ContextMenu("Preview Getaway")] private void PreviewEscape()=>cutIns?.PlayStrip(CutIn.Escape, true);
        [ContextMenu("Preview New Best")] private void PreviewRecord()=>cutIns?.PlayStrip(CutIn.Record, true);
        private int previewShow;
        /// Start and win of the eight closing events, one strip per click.
        [ContextMenu("Preview Next Closing Event")]
        private void PreviewShow()
        {
            int k = previewShow++ % 16;
            if (k % 2 == 0) cutIns?.StartShow(k / 2);
            else cutIns?.WinShow(k / 2, "+100");
        }
#endif

        private ChaseHud chaseHud;
        private GameObject turnPlate;
        private InkPlate turnClock;
        private RectTransform walletMark;
        private RawImage jobIcon, noticeIcon;
        private static string JobArt(MissionMetric? metric) => metric switch
        {
            MissionMetric.Hijacks => "Hijack",
            MissionMetric.NearMisses => "Dodge",
            MissionMetric.Distance => "Road",
            MissionMetric.PerfectCatches => "Perfect",
            MissionMetric.BestChain => "Chain",
            MissionMetric.AirSeconds => "Wings",
            _ => null
        };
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
                var track=InkPlate.Chip(safeHudContainer,"Distance",201,-60,172,78,UIManager.Ink,15);
                InkPlate.Chip(track.transform,"Route accent",-8,-34,123,6,UIManager.Ice,5);
                track.rectTransform.anchorMin=track.rectTransform.anchorMax=Vector2.up;
                if(!scoreText) scoreText=ui.Copy(safeHudContainer,"0m",0,0,150,76,47,Color.white,true);
            }
            if (scoreText != null)
            {
                scoreText.transform.SetParent(safeHudContainer,false);
                var r=scoreText.rectTransform;
                r.anchorMin=r.anchorMax=Vector2.up;
                r.pivot=Vector2.one*.5f;
                r.anchoredPosition=new Vector2(201,-57);
                r.sizeDelta=new Vector2(143,64);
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
            cutIns = new CutInPresenter(safeHudContainer,ui);
            BuildSwingHud();
            turnCue = UIStyleHelper.CreateArcadeLabel(safeHudContainer,"PoliceTurnCue","",45,
                Color.white,Vector2.zero,new Vector2(0,82),sharedFont);
            if(ui)
            {
                var strip=InkPlate.Chip(safeHudContainer,"Exit direction",0,-177,696,96,UIManager.Ink,24);
                strip.rectTransform.anchorMin=strip.rectTransform.anchorMax=new Vector2(.5f,1f);
                InkPlate.Add(strip.transform,"Window",0,-33,604,9,UIManager.Panel);
                turnClock=InkPlate.Add(strip.transform,"Time left",-302,-33,604,9,UIManager.Gold);
                turnClock.rectTransform.pivot=new Vector2(0,.5f);
                turnPlate=strip.gameObject;
                turnPlate.SetActive(false);
                turnCue.transform.SetAsLastSibling();
                ui.SetHudFont(turnCue);
            }
            turnCue.rectTransform.anchoredPosition = new Vector2(0,-169);
            turnCue.rectTransform.sizeDelta = new Vector2(606,66);
            turnCue.rectTransform.anchorMin=turnCue.rectTransform.anchorMax=new Vector2(.5f,1);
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
                pauseButton.targetGraphic=ComicButton.Available
                    ? ComicButton.Build(pr,ComicKind.Secondary,100,96)
                    : ui.Art(pr,"Pause plate",0,0,84,78,UIManager.Ink);
                for(int i=-1;i<=1;i+=2)
                    ui.Art(pr,"Pause bar",i*11,2,12,36,UIManager.Gold,null);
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
                UIManager.Ink,Color.white,UIManager.Gold,Vector2.one,Vector2.one,Vector2.one*.5f,
                new Vector2(-126,-60),new Vector2(212,78),45,sharedFont);
            coinBadgeRect=(RectTransform)coinsText.transform.parent;
            if(ui)
            {
                coinBadgeRect.GetComponent<Image>().enabled=false;
                var wallet=InkPlate.Chip(coinBadgeRect,"Wallet ink",0,0,212,78,UIManager.Ink,15);
                wallet.transform.SetAsFirstSibling();
                InkPlate.Chip(wallet.transform,"Wallet accent",-8,-34,163,6,UIManager.Gold,5);
                var coin=new GameObject("Wallet coin",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                coin.texture=Resources.Load<Texture2D>("Rewards/Coin");
                coin.raycastTarget=false;
                walletMark=coin.rectTransform;
                walletMark.SetParent(coinBadgeRect,false);
                walletMark.anchoredPosition=new Vector2(-66,2);
                walletMark.sizeDelta=Vector2.one*56;
                coinsText.rectTransform.offsetMin=new Vector2(69,9);
                ui.SetHudFont(coinsText);
            }
            coinsText.enableAutoSizing=true;
            coinsText.fontSizeMin=21;
            coinsText.fontSizeMax=45;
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
            noticeIcon=new GameObject("Pickup sticker",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            noticeIcon.rectTransform.SetParent(panel,false);
            noticeIcon.rectTransform.sizeDelta=Vector2.one*78;
            noticeIcon.rectTransform.anchoredPosition=new Vector2(-291,0);
            noticeIcon.raycastTarget=false;
            noticeIcon.enabled=false;
            rewardLabel.enableAutoSizing=true;
            rewardLabel.richText=true;
            rewardLabel.overrideColorTags=false;
            rewardLabel.fontSizeMin=20;
            rewardLabel.fontStyle |= FontStyles.UpperCase;
            rewardLabel.fontSizeMax=36;
            rewardLabel.textWrappingMode=TextWrappingModes.NoWrap;
            rewardLabel.overflowMode=TextOverflowModes.Ellipsis;
            rewardLabel.gameObject.SetActive(false);
            coach = new CoachView(safeHudContainer, ui);
            ready = new SkillReady(safeHudContainer, ui);
            hunt = new HuntCard(safeHudContainer, ui);

            if(ui)
            {
                ui.SetHudFont(missionTrackerText);
                ui.SetHudFont(rewardLabel);
                panel.GetComponent<Image>().enabled=false;
                InkPlate.Chip(panel,"Job ticket",0,0,708,88,new Color32(10,18,37,226),20).transform.SetAsFirstSibling();
                jobIcon=new GameObject("Job sticker",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                jobIcon.raycastTarget=false;
                jobIcon.rectTransform.SetParent(panel,false);
                jobIcon.rectTransform.sizeDelta=new Vector2(80,80);
                jobIcon.rectTransform.anchoredPosition=new Vector2(-298,0);
                jobIcon.enabled=false;
                missionTrackerText.rectTransform.offsetMin=new Vector2(104,4);
                // Leave a fixed column for progress even on long objectives.
                missionTrackerText.rectTransform.offsetMax=new Vector2(-212,-4);
                missionTrackerText.textWrappingMode=TextWrappingModes.Normal;
                missionTrackerText.overflowMode=TextOverflowModes.Ellipsis;
                missionTrackerText.alignment=TextAlignmentOptions.Left;
                missionTrackerText.lineSpacing=-5f;
                missionCount=ui.Copy(panel,"",242,0,174,69,39,UIManager.Gold,true);
                missionCount.alignment=TextAlignmentOptions.Right;
                missionCount.fontSizeMin=22;
                missionTrackerText.fontSizeMax=36;
                missionTrackerText.fontSize=36;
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
            SlowMoJumpingState.SwingGraded += ShowSwingGrade;
            ScoreManager.OnBonusPopupGlobal += HandleBonusPopup;
            ScoreManager.OnMissionCompletedGlobal += HandleMissionCompleted;
            BaseVehicle.OnSkillActivatedGlobal += HandleSkillBanner;
            HighwayPowerup.OnPowerupCollectedGlobal += HandlePowerupCollected;
            HighwayActionDirector.OnActionBannerGlobal += HandleActionBanner;
            HighwayZoneDirector.OnZoneEnteredGlobal += EnterMap;
            HighwayActionDirector.ExitRefueled += ShowExitRefill;
            VehicleRageController.OnFuelChangedGlobal += UpdateFuelUI;
            RodeoCaptureTag.OnVehicleCaptured += HandleRodeoVehicleCaptured;
            CarHunt.Hijacked += HandleWantedCar;
            MapStars.Won += HandleMapStar;

            messageUntil = actionUntil = 0f;
            pendingNotice = default;
            currentPriority = NoticePriority.Bonus;
            displayedScore = displayedCoins = -1;
            lastProgress = -1;
            if (scoreText != null) scoreText.transform.localScale = initialScoreScale;
            PlayerController.OnCatchLanded += Caught;
            HighwayActionDirector.TurnResolved += ExitResolved;
            StartCoach();
            UpdateCoinsUI(scoreManager != null ? scoreManager.CurrentRunCoins : 0);
        }

        private void OnDisable()
        {
            if (GameSessionManager.Instance != null) GameSessionManager.Instance.SetGuideSpeed(1f);
            if (onScoreChangedChannel != null) onScoreChangedChannel.OnEventRaised -= UpdateScoreUI;
            if (onCoinsChangedChannel != null) onCoinsChangedChannel.OnEventRaised -= UpdateCoinsUI;
            if (onFuelPercentChangedChannel != null) onFuelPercentChangedChannel.OnEventRaised -= UpdateFuelUI;

            ScoreManager.OnScoreChangedGlobal -= UpdateScoreUI;
            ScoreManager.OnCoinsChangedGlobal -= UpdateCoinsUI;
            HighwayCoin.OnCoinCollectedGlobal -= FlyCoin;
            SlowMoJumpingState.SwingGraded -= ShowSwingGrade;
            HideSwingHud();
            foreach (var icon in coinFlights) if (icon != null) icon.gameObject.SetActive(false);
            ScoreManager.OnBonusPopupGlobal -= HandleBonusPopup;
            ScoreManager.OnMissionCompletedGlobal -= HandleMissionCompleted;
            PlayerController.OnCatchLanded -= Caught;
            HighwayActionDirector.TurnResolved -= ExitResolved;
            shadeAmount=0;
            if(searchShade) searchShade.enabled=false;
            chaseHud?.ResetCatch();
            cutIns?.Hide(GameSessionManager.Instance?.CurrentState == SessionState.Paused);
            BaseVehicle.OnSkillActivatedGlobal -= HandleSkillBanner;
            HighwayPowerup.OnPowerupCollectedGlobal -= HandlePowerupCollected;
            HighwayActionDirector.OnActionBannerGlobal -= HandleActionBanner;
            HighwayZoneDirector.OnZoneEnteredGlobal -= EnterMap;
            HighwayActionDirector.ExitRefueled -= ShowExitRefill;
            VehicleRageController.OnFuelChangedGlobal -= UpdateFuelUI;
            RodeoCaptureTag.OnVehicleCaptured -= HandleRodeoVehicleCaptured;
            CarHunt.Hijacked -= HandleWantedCar;
            MapStars.Won -= HandleMapStar;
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
            if (screen.z <= 0f || screen.x<0 || screen.x>Screen.width || screen.y<0 || screen.y>Screen.height) return;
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
            AnimateSwingGrade(HudDelta);
            AnimateFoxMeter(HudDelta);
            if (pendingNotice.Text != null && hudClock >= messageUntil)
            {
                var next=pendingNotice;
                pendingNotice=default;
                if (hudClock<next.Expires) Notify(next.Text,next.Tint,next.Priority,next.Duration,next.Cell);
            }
            var director = HighwayActionDirector.Instance;
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
            if (scoreManager == null) scoreManager = ScoreManager.Instance;
            guiding = Teach(director);
            // The coach already says it. Nothing about the same thing may follow in the footer.
            if (guiding && currentPriority <= NoticePriority.Item) messageUntil = Mathf.Min(messageUntil, hudClock);
            coach.Quiet = cutIns?.Showing == true;
            coach.Tick(HudDelta);
            GameSessionManager.Instance.SetGuideSpeed(guiding ? focusRate : 1f);
            UpdateSearchShade(director);
            // The line at the top needs a moment to fade before anything takes its place.
            bool talking = guiding || coach.Visible;
            ShowMap(director);
            cutIns?.Tick(director, playerController, scoreManager, talking, HudDelta);
            bool turning=director && (director.ShowingTurn || director.Prompt || director.TurnHint!=null);
            ready.Tick(playerController && playerController.Traffic ? playerController.Traffic.Skills : null,
                talking || turning || cutIns?.Showing == true || (director && director.FinaleOn), HudDelta);
            hunt.Tick(director && director.Prompt, cutIns != null && cutIns.Showing, HudDelta);
            var comboCar = playerController != null && playerController.CurrentVehicle != null
                ? playerController.CurrentVehicle.transform : null;
            chaseHud.TickCombo(scoreManager,HudDelta,talking || hunt.Visible || turning,comboCar);
            chaseHud.TickSpeedLines(hudClock<speedUntil || !guiding && CasualUpgradeHelper.ActiveFeverPowerupTimer>0f,HudDelta);
            chaseHud.Tick(director,talking);
            var status=missionTrackerText.transform.parent.gameObject;
            // Keep the active objective visible after the first catch, even below 300 m.
            // A finished mission has had its message, so the strip leaves until there is something new to say.
            bool hideStatus = guiding || (director && director.Prompt && hudClock>=messageUntil) || (scoreManager && scoreManager.IsMissionCompleted && hudClock >= messageUntil);
            if (status.activeSelf == hideStatus) status.SetActive(!hideStatus);
            bool reward=hudClock<messageUntil;
            missionTrackerText.enabled=!reward;
            if(missionCount) missionCount.enabled=!reward;
            if(jobIcon) jobIcon.enabled=!reward && jobIcon.texture!=null;
            if(rewardLabel.gameObject.activeSelf!=reward) rewardLabel.gameObject.SetActive(reward);
            if(!reward && noticeIcon.enabled) noticeIcon.enabled=false;
            if(reward && hitStyle!=0)
            {
                float age=hudClock-hitStarted;
                float enter=Mathf.Clamp01(age/.15f);
                float exit=1f-Mathf.Clamp01((messageUntil-hudClock)/.13f);
                float rest=(1f-enter)*(1f-enter);
                var label=rewardLabel.rectTransform;
                label.localScale=Vector3.one*(1f+(hitStyle==1 ? .13f : -.05f)*rest-.06f*exit);
                label.anchoredPosition=hitStyle==1 ? new Vector2(0,6*rest) : new Vector2(-28*rest+12*exit,0);
                rewardLabel.alpha=1f-exit;
            }
            turnCue.enabled = director != null && director.TurnHint != null && !guiding;
            if(turnPlate && turnPlate.activeSelf!=turnCue.enabled) turnPlate.SetActive(turnCue.enabled);
            if (turnCue.enabled)
            {
                turnCue.text = director.TurnHint;
                turnCue.color = director.TurnColor;
                if(turnClock)
                {
                    // The countdown begins only when a swipe can register.
                    float window=HighwayActionDirector.InputDuration;
                    float remaining=director.Prompt ? director.RouteTime/window : 1f;
                    turnClock.rectTransform.localScale=new Vector3(Mathf.Clamp01(remaining),1,1);
                    turnClock.color=director.TurnColor;
                }
            }
            for (int i=0;i<coinFlights.Length;i++)
            {
                var icon = coinFlights[i];
                if (icon == null || !icon.gameObject.activeSelf) continue;
                flightAges[i] += HudDelta;
                float t = Mathf.Clamp01(flightAges[i]/.26f);
                Vector2 dest = transform.InverseTransformPoint(walletMark ? walletMark.position : coinsText.transform.position);
                icon.localPosition = Vector2.Lerp(flightStarts[i],dest,t*(.75f+.25f*t)) +
                    new Vector2(-42f,72f)*Mathf.Sin(t*Mathf.PI);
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
                BaseVehicle.GlobalSpeedScale > .05f, talking || turning, ridden ? ridden.GuardHits : 0);

            if (!hideStatus && !reward && missionTrackerText != null && scoreManager != null)
            {
                bool rebuild = missionFormat == null || previousMission != scoreManager.ActiveMissionDescription;
                if (!rebuild && lastProgress == scoreManager.MissionProgress) return;
                lastProgress = scoreManager.MissionProgress;
                if (rebuild)
                {
                    previousMission = scoreManager.ActiveMissionDescription;
                    if(jobIcon)
                    {
                        string icon=JobArt(scoreManager.CurrentMissionMetric);
                        jobIcon.texture=icon==null ? null : Resources.Load<Texture2D>("Rewards/"+icon);
                        jobIcon.enabled=jobIcon.texture!=null;
                    }
                    if(missionCount) missionTrackerText.text=previousMission;
                    missionFormat = missionCount ? "{0}/{1}" : previousMission + "   <color=#FFCF36>{0}/{1}</color>";
                }
                (missionCount ? missionCount : missionTrackerText).SetText(missionFormat,
                    Mathf.Min(lastProgress, scoreManager.MissionTarget), scoreManager.MissionTarget);
            }
        }

        public void UpdateScoreUI(int score)
        {
            if (scoreText != null)
            {
                bool beat = scoreManager != null && scoreManager.PreviousBest > 0 && score > scoreManager.PreviousBest;
                if (displayedScore == score) return;
                displayedScore = score;
                scoreText.SetText("{0} m", score);
                if (beat && !announcedRecord)
                {
                    announcedRecord = true;
                    Notify("NEW PERSONAL BEST", UIManager.Gold, NoticePriority.Goal, 1.35f);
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
                float s = 1.0f + Mathf.Sin((elapsed / dur) * Mathf.PI) * 0.045f;
                if (coinBadgeRect != null) coinBadgeRect.localScale = Vector3.one * s;
                yield return null;
            }
            if (coinBadgeRect != null) coinBadgeRect.localScale = Vector3.one;
        }

        private void ShowExitRefill() => meters?.BeginExitRefill();

        public void UpdateFuelUI(float fuelPercent)
        {
            currentFuelPercent = Mathf.Clamp01(fuelPercent);
        }

        // A single footer slot keeps the road clear. Never replay stale steering instructions.
        private enum NoticePriority { Bonus, Skill, Item, Goal, Route }
        private NoticePriority currentPriority;
        private (string Text, Color Tint, NoticePriority Priority, float Duration, float Expires, int Cell) pendingNotice;
        private float actionUntil;
        private float hitStarted;
        private int hitStyle; // 1: Perfect stamp, 2: Near Miss slide

        private void Notify(string text, Color tint, NoticePriority priority, float duration, int cell=-1)
        {
            if (!isActiveAndEnabled || !rewardLabel || string.IsNullOrEmpty(text)) return;
            if (guiding && priority <= NoticePriority.Item) return;
            if (hudClock < messageUntil && priority < currentPriority)
            {
                if (priority >= NoticePriority.Item && (pendingNotice.Text == null ||
                    hudClock>=pendingNotice.Expires || priority>=pendingNotice.Priority))
                    pendingNotice=(text,tint,priority,duration,hudClock+3f,cell);
                return;
            }
            noticeIcon.enabled=cell>=0;
            if(cell>=0) SkillReady.SetSticker(noticeIcon,cell);
            rewardLabel.rectTransform.sizeDelta=new Vector2(cell>=0 ? 564 : 652,76);
            hitStyle=0;
            if(priority==NoticePriority.Bonus)
            {
                if(text.StartsWith("PERFECT HIJACK",System.StringComparison.Ordinal)) hitStyle=1;
                else if(text.StartsWith("NEAR MISS",System.StringComparison.Ordinal)) hitStyle=2;
                if(hitStyle!=0)
                {
                    hitStarted=hudClock;
                    tint=hitStyle==1 ? UIManager.Gold : UIManager.Ice;
                    duration=hitStyle==1 ? 1.05f : .83f;
                }
            }
            rewardLabel.fontSizeMax=hitStyle==0 ? 36 : 43;
            rewardLabel.rectTransform.localScale=Vector3.one;
            rewardLabel.rectTransform.anchoredPosition=cell>=0 ? new Vector2(44,0) : Vector2.zero;
            currentPriority=priority;
            rewardLabel.text=Headline(text);
            rewardLabel.color=tint;
            rewardLabel.alpha=1f;
            messageUntil=hudClock+duration;
            if (priority==NoticePriority.Route) actionUntil=messageUntil;
        }

        // "TITLE / hint" becomes a headline with a quieter second line, never one long slashed string.
        private static string Headline(string text)
        {
            int cut=text.IndexOf(" / ",System.StringComparison.Ordinal);
            return cut<0 ? text : text.Substring(0,cut).TrimEnd()+"\n<size=66%><color=#D7E3F4>"+text.Substring(cut+3).Trim()+"</color></size>";
        }

        private void HandleBonusPopup(int coins, string label)
        {
            // Combo feedback already shows small bonuses. Keep the first missions readable.
            if (scoreManager && scoreManager.Coaching && scoreManager.OpeningMission && coins > 0 && coins < 15) return;
            Notify(label,UIManager.Gold,NoticePriority.Bonus,1.12f);
        }

        private void HandleMissionCompleted(string message)
            => Notify(message,new Color32(80,255,164,255),NoticePriority.Goal,1.6f);

        private void HandleSkillBanner(string skillMsg)
        {
            Notify(skillMsg,UIManager.Ice,NoticePriority.Skill,1.12f);
        }


        private void HandlePowerupCollected(CasualPowerupType type, string bannerMsg)
        {
            // Truck powers already have a large pop-in. Keep the control hint in the footer.
            int cell=type switch
            {
                CasualPowerupType.CoinMagnet => 3,
                CasualPowerupType.FeverNitro => 12,
                CasualPowerupType.FuelAndShield => 13,
                CasualPowerupType.Shield => 14,
                CasualPowerupType.Shockwave => 15,
                _ => -1
            };
            Notify(bannerMsg,HighwayPowerup.Tint(type),NoticePriority.Item,type >= CasualPowerupType.Bounce ? 2f : 1.25f,cell);
        }

        private void HandleActionBanner(string msg, Color col)
        {
            // Two lines need a moment longer than one.
            Notify(msg,col,NoticePriority.Route,msg!=null && msg.Contains(" / ") ? 2f : 1.35f);
        }

        private void HandleRodeoVehicleCaptured(string vehicleName)
        {
            ShopView.RememberCapture(vehicleName);
            int car = CarHunt.IndexOf(vehicleName);
            if (car < 0 || cutIns == null) return;
            cutIns.Announce(CutInPresenter.NewCarPlate, CutInPresenter.CarPictures + CarHunt.Picture(car), CutIn.Record, 2.2f);
            speedUntil = hudClock + 1.2f;
        }

        private void HandleMapStar(int theme, int star) => hunt?.ShowStar(MapStars.Of(CarHunt.Save?.Data, theme), star);

        private void HandleWantedCar(int car, int times)
        {
            if (times < CarHunt.Needed[car]) hunt?.Show(car, times);      // its sound: AudioService.HuntCount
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
