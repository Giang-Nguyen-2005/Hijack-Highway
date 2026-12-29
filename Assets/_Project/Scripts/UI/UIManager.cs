using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Systems.Audio;
using HijackHighway.Systems.CrashPhotos;
using HijackHighway.Systems.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// <summary>
    /// Store-Grade Central UI Manager skinned with Kenney 9-slice glossy buttons, icons, and rounded modals.
    /// </summary>
    public partial class UIManager : MonoBehaviour
    {
        [Header("UI Views")]
        [SerializeField] private HUDView hudView;
        [SerializeField] private GameOverView gameOverView;
        [SerializeField] private ShopView shopView;

        [Header("Manager References")]
        [SerializeField] private ScoreManager scoreManager;

        private TMP_FontAsset sharedFont;
        private GameObject mainTitleOverlay;
        private TextMeshProUGUI titleBestText;
        private TextMeshProUGUI titleWalletText;
        private TextMeshProUGUI titleMissionText;
        private RectTransform titleSafe, titleLayout, dock;
        private CanvasGroup titleGroup;
        private GarageStage lobby;
        private RawImage rooftop;
        private RectTransform actorTap;
        private bool pendingCheer;
        private VehicleDataSO[] rides;
        private string equipped;
        private TextMeshProUGUI playLabel, settingsExit;
        private int dailyWaiting, medalsWaiting, starsWaiting;
        private GameObject settingsHome;
        private float entrance;
        private bool leaving, covered, rideDirty;
        private Vector2 oldSize;



        private GameObject pauseSettingsModal;
        private TextMeshProUGUI graphicsLabel;

        private void HandleBack()
        {
            if (prize != null && prize.Visible) { prize.Hide(); return; }
            if (resumeOverlay && resumeOverlay.activeSelf) { CancelResume(); return; }
            var session = GameSessionManager.Instance;
            if (!session) return;
            if (ServiceLocator.TryGet<HijackHighway.Systems.Monetization.RewardedAdService>(out var ad)
                && ad && ad.Showing) return;
            if (CrashPhotoDirector.Instance && CrashPhotoDirector.Instance.HandleBack()) return;
            if (pauseSettingsModal && pauseSettingsModal.activeSelf)
            {
                if (settingsQuestion.activeSelf) { ShowSettingsQuestion(false); return; }
                if (session.CurrentState == SessionState.Paused) BeginResume();
                else pauseSettingsModal.SetActive(false);
                return;
            }
            if (rewards != null && rewards.Visible) { rewards.Close(); return; }
            if (shopView && shopView.gameObject.activeInHierarchy) { shopView.gameObject.SetActive(false); return; }
            if ((wardrobe && wardrobe.activeInHierarchy) || (tuning && tuning.activeInHierarchy) || (mapPage && mapPage.activeInHierarchy)) { Home(); return; }
            switch (session.CurrentState)
            {
                case SessionState.Playing: session.PauseGame(); break;
                case SessionState.Paused: BeginResume(); break;
                case SessionState.GameOver:
                    if (gameOverView && gameOverView.gameObject.activeInHierarchy) session.ReturnToMainMenu();
                    break;
#if UNITY_ANDROID && !UNITY_EDITOR
                case SessionState.WaitingToStart:
                    if (!leaving)
                    {
                        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                            activity.Call<bool>("moveTaskToBack", true);
                    }
                    break;
#endif
            }
        }
        private RectTransform settingsSafe, settingsCard, stuntCard;
        private CanvasGroup settingsGroup, stuntGroup;
        private TextMeshProUGUI settingsHeader;
        private float settingsOpened, stuntsOpened;

        private void OpenSettingsPanel()
        {
            RefreshSettingsLabels();
            ShowSettingsQuestion(false);
            pauseSettingsModal.transform.SetAsLastSibling();
            pauseSettingsModal.SetActive(true);
        }
        private GameObject settingsOptions, settingsQuestion;
        private RectTransform optionsPaper;
        private TextMeshProUGUI questionTitle, questionBody, questionAccept;
        private bool replayRequested;
        private readonly SwitchRow[] switches = new SwitchRow[3];

        private void Awake()
        {
            if (hudView == null) hudView = GetComponentInChildren<HUDView>(true);
            if (gameOverView == null) gameOverView = GetComponentInChildren<GameOverView>(true);
            if (shopView == null) shopView = GetComponentInChildren<ShopView>(true);

            var anyTmp = GetComponentInChildren<TextMeshProUGUI>(true);
            if (anyTmp != null) sharedFont = anyTmp.font;

            EnsureScreenFeedbackOverlay();
            InitFront();
            EnsureShopView();
            shopView.Closed += RefreshEconomy;
            BuildTitleOverlay();
            BuildPauseAndSettingsModal();
        }

        private void EnsureScreenFeedbackOverlay()
        {
            if (GetComponentInChildren<ScreenFeedbackOverlay>(true) != null) return;
            GameObject fxOverlayObj = new GameObject("ScreenFeedbackOverlay");
            fxOverlayObj.transform.SetParent(transform, false);
            fxOverlayObj.transform.SetAsFirstSibling(); // Behind HUD/Menus so it never dims buttons
            fxOverlayObj.AddComponent<ScreenFeedbackOverlay>();
        }

        private void Start()
        {
            if (scoreManager == null) scoreManager = FindFirstObjectByType<ScoreManager>();

            var photoDirector = CrashPhotoDirector.Instance != null
                ? CrashPhotoDirector.Instance
                : FindFirstObjectByType<CrashPhotoDirector>();
            if (photoDirector != null)
            {
                photoDirector.AttachUIHost(transform, sharedFont, HideGameplayHudForPresentation);
            }

            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.OnSessionStateChanged += HandleSessionStateChanged;
                HandleSessionStateChanged(GameSessionManager.Instance.CurrentState);
            }
            else
            {
                ShowGameplayHUD();
            }
        }

        private void OnDestroy()
        {
            DisposeFront();
            CloseLobby();
            if(shopView!=null) shopView.Closed -= RefreshEconomy;

            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.OnSessionStateChanged -= HandleSessionStateChanged;
            }
        }

        private RewardBoard rewards;
        private TextMeshProUGUI rewardLabel;
        private float rewardRefreshAt;
        public void OpenRewards() => ShowRewards(RewardBoard.Tab.Daily);
        private void ShowRewards(RewardBoard.Tab tab)
        {
            PlayClick();
            if(rewards==null) rewards=new RewardBoard(transform,sharedFont,RefreshEconomy);
            rewards.Open(tab);
        }

        private void UpdateBadges()
        {
            if(rewardLabel==null ||
                !ServiceLocator.TryGet<ISaveService>(out var service) || !(service is JsonSaveService save) || save.Data==null) return;
            save.RefreshDay();
            int daily=save.Ready(JsonSaveService.LoginSlot)?1:0,medals=0;
            for(int i=0;i<22;i++)
            {
                if(!save.Ready(i)) continue;
                if(i<3 || i==21) daily++;
                else medals++;
            }
            dailyWaiting=daily;
            medalsWaiting=medals;
            starsWaiting=MapStars.ChestsWaiting(save.Data);
            int all=daily+medals+starsWaiting;
            rewardLabel.text=all>9 ? "9+" : all.ToString();
            rewardBadge.gameObject.SetActive(all>0);
        }

        private void CloseLobby()
        {
            if(rooftop!=null) rooftop.texture=null;
            lobby?.Dispose();
            lobby=null;
            rides=null;
            rideDirty=true;
        }

        private void SyncRide()
        {
            if(rides==null) rides=Resources.LoadAll<VehicleDataSO>("Data");
            VehicleDataSO chosen=null;
            foreach(var ride in rides)
            {
                if(ride==null) continue;
                if(ride.VehicleName==equipped) {chosen=ride;break;}
                if(ride.UnlockPriceCoins==0) chosen=ride;
            }
            if(chosen==null) { rideDirty=false; return; }
            bool shown=lobby!=null && lobby.Display(chosen.VehiclePrefab);
            rooftop.texture=shown ? (Texture)lobby.Output : chosen.VehicleIcon!=null ? chosen.VehicleIcon.texture : null;
            rideDirty=false;
            rooftop.enabled=rooftop.texture!=null;
        }

        private void TickLobby()
        {
            bool blocked=(tuning && tuning.activeSelf) || (mapPage && mapPage.activeSelf) || (shopView!=null && shopView.gameObject.activeSelf) ||
                (rewards!=null && rewards.Visible) ||
                (pauseSettingsModal!=null && pauseSettingsModal.activeSelf);
            lobby?.SetVisible(!blocked);
            if(blocked) {covered=true;return;}
            if(covered) {entrance=.14f;covered=false;}
            float dt=Time.unscaledDeltaTime;
            if(rides==null)
            {
                var shader=Resources.Load<Shader>("VFX/HighwayPalette");
                if(shader!=null && shader.isSupported && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
                    lobby=new GarageStage(rooftop,shader,true);
                RefreshTitleStats();
                rideDirty=true;
            }
            // Fit model bounds only after reactivating the preview hierarchy.
            if(rideDirty) SyncRide();
            if (pendingCheer && lobby != null)
            {
                pendingCheer = false;
                lobby.Cheer();
            }
            if(oldSize!=titleSafe.rect.size)
            {
                oldSize=titleSafe.rect.size;
                Lift(oldSize);
            }
            bool fullScene=!wardrobe.activeSelf && rooftop.enabled && lobby!=null && rooftop.texture==lobby.Output;
            var stageSize=new Vector2(1040,975);
            if(fullScene && titleLayout.localScale.x>.001f)
            {
                var canvas=(RectTransform)mainTitleOverlay.transform;
                var offset=(Vector2)titleLayout.InverseTransformPoint(canvas.TransformPoint(canvas.rect.center));
                stageSize=Vector2.Max(new Vector2(1040,1720),canvas.rect.size/titleLayout.localScale.x+
                    2f*new Vector2(Mathf.Abs(offset.x),Mathf.Abs(offset.y)));
            }
            rooftop.rectTransform.sizeDelta=stageSize;
            rooftop.rectTransform.anchoredPosition=fullScene ? Vector2.zero : new Vector2(0,256+(wardrobe.activeSelf ? Mathf.Min(lift,350f)*.78f : 0f));
            // The thief stands on the dock: his place is measured from the bottom of the safe area.
            lobby?.FrameHome(stageSize,new Vector2(17.6f,464f-lift));
            lobby?.Tick(dt);
            TickFront(dt);
            if (lobby != null && actorTap != null)
            {
                actorTap.anchoredPosition = Vector2.Scale(lobby.ActorUV - Vector2.one*.5f,rooftop.rectTransform.sizeDelta);
                actorTap.gameObject.SetActive(!wardrobe.activeSelf && rooftop.enabled && rooftop.texture == lobby.Output);
            }
            AnimateHome(dt);
            if(Time.unscaledTime>=rewardRefreshAt)
            {
                rewardRefreshAt=Time.unscaledTime+5;
                UpdateBadges();
            }
        }


        private System.Collections.IEnumerator StartHeist()
        {
            leaving=true;
            titleGroup.interactable=false;
            PlayClick();
            float t=0;
            while(t<1)
            {
                t=Mathf.Min(1,t+Time.unscaledDeltaTime/.28f);
                float f=t*t;
                titleGroup.alpha=1-f;
                dock.anchoredPosition=Vector2.down*(lift+170*f);
                rooftop.rectTransform.localScale=Vector3.one*(1+.14f*f);
                yield return null;
            }
            CloseLobby();
            mainTitleOverlay.SetActive(false);
            if(!TryGetComponent<BankEscapeIntro>(out var intro)) intro=gameObject.AddComponent<BankEscapeIntro>();
            if(!intro.Begin(sharedFont)) GameSessionManager.Instance.StartRun();
        }

        private void RefreshEconomy()
        {
            RefreshTitleStats();
            if(gameOverView!=null && gameOverView.gameObject.activeSelf) gameOverView.RefreshGarageGoal();
        }
        private JsonSaveService profileStore;
        private RectTransform saveAlertRoot;
        private CanvasGroup saveAlertGroup;
        private Button saveAlert;
        private TextMeshProUGUI saveAlertLabel;
        private float saveRetryAt;

        private void RefreshSaveAlert()
        {
            if (!profileStore && ServiceLocator.TryGet<ISaveService>(out var service))
                profileStore = service as JsonSaveService;

            if (!profileStore || !profileStore.SaveFailed)
            {
                if (saveAlertRoot && saveAlertRoot.gameObject.activeSelf) saveAlertRoot.gameObject.SetActive(false);
                return;
            }

            bool driving = GameSessionManager.Instance &&
                GameSessionManager.Instance.CurrentState == SessionState.Playing;
            if (!saveAlert)
            {
                saveAlertRoot = Box(transform, "SaveStatus", 0, 0, 530, 82);
                saveAlert = Key(saveAlertRoot, "SAVE PENDING", 0, 0, 530, 82, Gold, RetryProfileSave, null, 32);
                saveAlertLabel = saveAlert.GetComponentInChildren<TextMeshProUGUI>(true);
                saveAlertGroup = saveAlertRoot.gameObject.AddComponent<CanvasGroup>();
            }
            var rect = saveAlertRoot;
            if (!rect.gameObject.activeSelf) rect.gameObject.SetActive(true);
            if (rect.GetSiblingIndex() != transform.childCount - 1) rect.SetAsLastSibling();
            bool blocked = profileStore.ReadBlocked;
            bool cooling = Time.unscaledTime < saveRetryAt;
            saveAlert.interactable = !driving && !blocked && !cooling;
            saveAlertGroup.blocksRaycasts = !driving && !blocked;
            var root = (RectTransform)transform;
            float scale = Mathf.Min(1f, root.rect.width * .75f / 530f);
            float bottom = Screen.safeArea.yMin / Mathf.Max(1, Screen.height);
            var anchor = new Vector2(.5f, driving ? .76f : bottom);
            if (rect.anchorMin != anchor || rect.anchorMax != anchor)
                rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = driving ? Vector2.zero : Vector2.up * (49f * scale);
            rect.localScale = Vector3.one * scale;
            saveAlertLabel.text = blocked ? "SAVING IS BLOCKED, REOPEN THE GAME" :
                driving ? "NOT SAVED, PAUSE TO RETRY" :
                cooling ? "CHECK STORAGE, THEN TRY AGAIN" :
                profileStore.PurchaseCancelled ? "PURCHASE CANCELLED, TAP TO SAVE" : "SAVE FAILED, TAP TO RETRY";
        }

        private void RetryProfileSave()
        {
            if (!profileStore || !profileStore.SaveFailed || Time.unscaledTime < saveRetryAt) return;
            if (!profileStore.TrySave()) saveRetryAt = Time.unscaledTime + 1.5f;
            RefreshSaveAlert();
        }

        private void LateUpdate()
        {
            RefreshSaveAlert();
            if (mainTitleOverlay != null && mainTitleOverlay.activeInHierarchy)
                lobby?.PinRider();
        }

        private void Update()
        {
            #if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true) HandleBack();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape)) HandleBack();
#endif
            if (resumeOverlay && resumeOverlay.activeSelf) TickResume();
            prize?.Tick(Time.unscaledDeltaTime);
            rewards?.Tick();
            if(prize==null || !prize.Visible) titleSpend.Tick(Time.unscaledDeltaTime);
            if(pagePanel)
            {
                float t=UIStyleHelper.PanelProgress(pageEntered);
                PlacePage(t);
                if(t>=1) pagePanel=null;
            }
            if (pauseSettingsModal != null && pauseSettingsModal.activeSelf)
            {
                var size = settingsSafe.rect.size;
                settingsCard.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(size.x/800f, size.y/960f));
                if (settingsGroup.alpha < 1f) UIStyleHelper.RevealPanel(settingsCard, settingsGroup, settingsOpened);
                if(settingsOptions.activeSelf)
                    foreach(var row in switches) row.Tick();
            }
            if (carGroup && carGroup.gameObject.activeInHierarchy && carGroup.alpha<1f)
                UIStyleHelper.RevealPanel(carContent,carGroup,carOpened);
            if (stuntPanel != null && stuntPanel.activeInHierarchy)
            {
                if (stuntGroup.alpha < 1f) UIStyleHelper.RevealPanel(stuntCard, stuntGroup, stuntsOpened);
                if(stuntEntering)
                {
                    float age=Time.unscaledTime-stuntsOpened;
                    for(int i=0;i<stuntTags.Length;i++)
                    {
                        float t=Mathf.Clamp01((age-i*.045f)/.29f);
                        stuntTags[i].localRotation=Quaternion.Euler(0,0,(i%2==0?-1:1)*(.85f+6*(1-t)));
                        stuntTags[i].localScale=Vector3.one*(UIStyleHelper.Entrance(t)+.05f*Mathf.Sin(t*Mathf.PI));
                    }
                    stuntEntering=age<.43f;
                }
            }
            if (tuning && tuning.activeInHierarchy || mapPage && mapPage.activeInHierarchy)
            {
                if(oldSize!=titleSafe.rect.size) Lift(oldSize=titleSafe.rect.size);
                if(tuning.activeInHierarchy) TickTuning();
            }
            if (mainTitleOverlay != null && mainTitleOverlay.activeSelf && !leaving) TickLobby();
        }

        private void HandleSessionStateChanged(SessionState state)
        {
            if (resumeOverlay) resumeOverlay.SetActive(false);
            prize?.Hide();
            switch (state)
            {
                case SessionState.WaitingToStart:
                    leaving=false;
                    titleGroup.interactable=true;
                    titleGroup.alpha=0;
                    entrance=0;
                    rooftop.rectTransform.localScale=Vector3.one;
                    RefreshTitleStats();
                    if (mainTitleOverlay != null) mainTitleOverlay.SetActive(true);
                    if (!bootShown) StartCoroutine(BootFront());
                    if (hudView != null) hudView.gameObject.SetActive(false);
                    if (gameOverView != null) gameOverView.gameObject.SetActive(false);
                    if (pauseSettingsModal != null) pauseSettingsModal.SetActive(false);
                    break;

                case SessionState.Playing:
                    ShowGameplayHUD();
                    break;

                case SessionState.Paused:
                    if (pauseSettingsModal != null)
                    {
                        OpenSettingsPanel();
                    }
                    break;

                case SessionState.GameOver:
                    HandlePlayerDied();
                    break;
            }
        }

        private void ShowGameplayHUD()
        {
            CloseLobby();
            if (mainTitleOverlay != null) mainTitleOverlay.SetActive(false);
            if (pauseSettingsModal != null) pauseSettingsModal.SetActive(false);
            if (gameOverView != null) gameOverView.gameObject.SetActive(false);
            if (hudView != null) hudView.gameObject.SetActive(true);
        }

        private void HideGameplayHudForPresentation()
        {
            if (hudView != null) hudView.gameObject.SetActive(false);
        }

        private void HandlePlayerDied()
        {
            if (mainTitleOverlay != null) mainTitleOverlay.SetActive(false);
            if (pauseSettingsModal != null) pauseSettingsModal.SetActive(false);
            if (hudView != null) hudView.gameObject.SetActive(false);

            var photoDirector = CrashPhotoDirector.Instance;
            if (photoDirector != null)
            {
                photoDirector.CoordinateGameOverReveal(RevealGameOverView);
            }
            else
            {
                RevealGameOverView();
            }
        }

        private void RevealGameOverView()
        {
            if (this == null || !isActiveAndEnabled) return;
            if (GameSessionManager.Instance != null && GameSessionManager.Instance.CurrentState != SessionState.GameOver) return;
            if (gameOverView != null)
            {
                gameOverView.transform.SetAsLastSibling();
                gameOverView.Setup(scoreManager);
                ShowEarnedLooks();
            }
        }

        internal bool ResultsCovered => (shopView != null && shopView.gameObject.activeInHierarchy)
            || (rewards != null && rewards.Visible)
            || (CrashPhotoDirector.Instance != null && CrashPhotoDirector.Instance.IsGalleryOpen);

        public void OpenShop()
        {
            if (shopView != null)
            {
                lobby?.SetVisible(false);
                shopView.transform.SetAsLastSibling();
                shopView.gameObject.SetActive(true);
            }
        }

        private void EnsureShopView()
        {
            if (shopView != null) return;

            GameObject shopObj = new GameObject("ShopPanel", typeof(RectTransform));
            shopObj.SetActive(false);
            shopObj.transform.SetParent(transform, false);
            shopView = shopObj.AddComponent<ShopView>();
            shopView.InitializeDynamicUI(sharedFont);
            shopObj.SetActive(false);
        }

        // =========================================================================
        // Rooftop lobby
        // =========================================================================
        private void BuildTitleOverlay()
        {
            mainTitleOverlay = new GameObject("MainTitleOverlay");
            mainTitleOverlay.transform.SetParent(transform, false);
            var rect = mainTitleOverlay.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var bg = mainTitleOverlay.AddComponent<Image>();
            bg.color=new Color(.035f,.052f,.108f,1);
            titleSafe=new GameObject("Safe lobby",typeof(RectTransform)).GetComponent<RectTransform>();
            titleSafe.SetParent(rect,false);
            titleSafe.gameObject.AddComponent<SafeAreaFitter>();
            titleLayout=new GameObject("Skyline",typeof(RectTransform)).GetComponent<RectTransform>();
            titleLayout.SetParent(titleSafe,false);
            titleLayout.sizeDelta=new Vector2(1040,1720);
            titleGroup=titleLayout.gameObject.AddComponent<CanvasGroup>();
            titleGroup.alpha=0;
            rooftop=new GameObject("Rooftop",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            rooftop.transform.SetParent(titleLayout,false);
            rooftop.rectTransform.anchoredPosition=new Vector2(0,256);
            rooftop.rectTransform.sizeDelta=new Vector2(1040,975);
            rooftop.raycastTarget=false;
            var touch = new GameObject("Tap the thief",typeof(RectTransform),typeof(Image),typeof(Button));
            actorTap = touch.GetComponent<RectTransform>();
            actorTap.SetParent(rooftop.transform,false);
            actorTap.sizeDelta = new Vector2(280,600);
            touch.GetComponent<Image>().color = Color.clear;
            var react = touch.GetComponent<Button>();
            react.transition = Selectable.Transition.None;
            react.navigation = new Navigation { mode = Navigation.Mode.None };
            react.onClick.AddListener(() => { if (!leaving) lobby?.Taunt(); });
            dock=new GameObject("Actions",typeof(RectTransform)).GetComponent<RectTransform>();
            dock.SetParent(titleLayout,false);
            dock.sizeDelta=titleLayout.sizeDelta;

            BuildFront();
        }

        private GameObject stuntPanel;
        private readonly Button[] stuntButtons = new Button[4];
        private readonly TextMeshProUGUI[] stuntHints = new TextMeshProUGUI[4];
        private readonly TextMeshProUGUI[] stuntLabels = new TextMeshProUGUI[4];

        private readonly InkPlate[,] stuntTicks=new InkPlate[4,3];
        private bool stuntEntering;
        private readonly RectTransform[] stuntIcons=new RectTransform[4];
        private readonly RectTransform[] stuntTags=new RectTransform[4];
        private readonly Image[] stuntStamps=new Image[4];
        private void BuildStunts()
        {
            stuntPanel=Box(tuning.transform,"Rider",0,0,1040,1720).gameObject;
            UpgradeTabs(stuntPanel.transform,true);
            menuBands.Add(stuntPanel.transform,0,.64f);
            var body=stuntCard=Box(stuntPanel.transform,"Cards",0,0,1020,1700);
            stuntGroup = body.gameObject.AddComponent<CanvasGroup>();
            string[] titles={"SPRING SHOES","MAGNETIC GLOVES","EXPLOSIVE LANDING","GOLDEN TOUCH"};
            string[] tags={"TagIvory","TagMint","TagCoral","TagIvory"};
            for(int i=0;i<4;i++)
            {
                var id=(Stunt)i;
                var card=Print(body,tags[i],i%2==0?-244:244,i<2?286:-218,466,493,true).rectTransform;
                menuBands.Add(body,body.childCount-1,i<2 ? .33f : -.1f);
                stuntTags[i]=card;
                Copy(card,titles[i],0,158,394,64,48,Ink,true);
                stuntIcons[i]=WorkshopIcon(card,5+i,0,44,183);
                stuntHints[i]=Copy(card,"",0,-68,394,51,35,Ink,true);
                InkPlate.Chip(card,"Rank track",0,-110,246,32,Ink,10);
                for(int k=0;k<3;k++)
                {
                    var cell=stuntTicks[i,k]=InkPlate.Chip(card,"Rank "+(k+1),-115+78*k,-110,74,19,Panel,7);
                    cell.rectTransform.pivot=new Vector2(0,.5f);
                }
                var btn=Key(card,"BUY",0,-175,342,90,Gold,null,null,39);
                stuntStamps[i]=btn.targetGraphic as Image;
                stuntButtons[i] = btn;
                stuntLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                btn.onClick.AddListener(() => {
                    int cost=CasualUpgradeHelper.StuntPrice(id);
                    if (!CasualUpgradeHelper.BuyStunt(id)) return;
                    pendingCheer = true;
                    StampReward();
                    RefreshTitleStats();
                    RefreshStunts();
                    int rank=CasualUpgradeHelper.StuntLevel(id);
                    if(rank>0 && rank<=stuntTicks.GetLength(1) &&
                        ServiceLocator.TryGet<ISaveService>(out var service) && service is JsonSaveService saved)
                    {
                        int balance=saved.Data.totalCoins;
                        StartTuneStamp(stuntIcons[(int)id],stuntTicks[(int)id,rank-1].rectTransform,
                            balance+cost,balance,rank==CasualUpgradeHelper.MaxRank(id));
                    }
                });
            }
            int truckStart=body.childCount;
            InkPlate.Chip(body,"Truck panel",0,-629,958,282,Ink,29);
            InkPlate.Chip(body,"Truck header",0,-531,830,68,Gold,24);
            Copy(body,"STEAL THE TRUCK, THEN JUMP",0,-531,768,62,42,Ink,true);
            string[] names={"BOUNCE","WINGSUIT","HOOK"};
            for(int i=0;i<3;i++)
            {
                WorkshopIcon(body,9+i,(i-1)*300,-631,137);
                Copy(body,names[i],(i-1)*300,-726,270,52,38,Cream,true);
            }
            menuBands.Add(body,truckStart,-.58f);
            menuBands.Fit(lift);
        }

        private static string StuntBenefit(Stunt id, int rank) => id switch
        {
            Stunt.Shoes => $"+{8*rank}%",
            Stunt.Gloves => $"+{.4f*rank:0.#} m",
            Stunt.Landing => $"{(rank == 0 ? 0 : 3+rank)} m",
            _ => $"{10*rank}%"
        };

        private void RefreshStunts()
        {
            int coins = ServiceLocator.TryGet<ISaveService>(out var service) && service is JsonSaveService save && save.Data != null
                ? save.Data.totalCoins : 0;
            for (int i=0;i<stuntButtons.Length;i++)
            {
                var id=(Stunt)i;
                int rank=CasualUpgradeHelper.StuntLevel(id), max=CasualUpgradeHelper.MaxRank(id);
                string stat = id switch
                {
                    Stunt.Shoes => "JUMP POWER", Stunt.Gloves => "CATCH RADIUS",
                    Stunt.Landing => "PUSH RADIUS", _ => "GOLD CAR CHANCE"
                };
                string before = StuntBenefit(id, rank);
                stuntHints[i].text = rank < max
                    ? $"{stat}  {before} › {StuntBenefit(id,rank+1)}" : $"{stat}  {before}";
                int price=CasualUpgradeHelper.StuntPrice(id);
                stuntButtons[i].interactable = rank < max && coins >= price;
                for(int k=0;k<3;k++) stuntTicks[i,k].color=k<rank ? (rank==max ? Gold : TuneMint) : Panel;
                if(stuntButtons[i].GetComponent<ComicButton>())
                    ComicButton.SetKind(stuntButtons[i],rank==max ? ComicKind.PrimaryTick : coins>=price ? ComicKind.Ice : ComicKind.Primary);
                else if(prints.TryGetValue(rank==max ? "EquippedStroke" : "PrimaryButton",out var stamp))
                    stuntStamps[i].sprite=stamp;
                stuntLabels[i].text=rank==max ? "MAX" : $"{price:N0} COINS";
            }
        }

        private void RefreshTitleStats()
        {
            UpdateBadges();
            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                var d = jsonSave.Data;
                if(equipped!=d.equippedVehicleId)
                {
                    equipped=d.equippedVehicleId;
                    rideDirty=true;
                }
                RefreshHome(jsonSave);
                titleSpend.Finish();
                if (titleWalletText != null) titleWalletText.text = $"{d.totalCoins:N0}";

                if (firstUpgradeTag)
                {
                    bool ready = d.tutorialCompleted && d.learningSeconds < 600f &&
                        d.highScoreDistance < ScoreManager.LearnMetres &&
                        d.PurchasedUpgrades == 0 && d.totalCoins >= CasualUpgradeHelper.GetUpgradeCost(1);
                    if (firstUpgradeTag.activeSelf != ready) firstUpgradeTag.SetActive(ready);
                }
                RefreshTuning(0, d.fuelUpgradeLevel, d.totalCoins);
                RefreshTuning(1, d.magnetUpgradeLevel, d.totalCoins);
                RefreshTuning(2, d.incomeUpgradeLevel, d.totalCoins);
                if (tuningPrize) tuningPrize.text = d.NextLook(true) ?? "";
            }

            if (scoreManager == null) scoreManager = FindFirstObjectByType<ScoreManager>();
            if (titleMissionText != null && scoreManager != null && !string.IsNullOrEmpty(scoreManager.ActiveMissionDescription))
            {
                titleMissionText.text = scoreManager.ActiveMissionDescription;
                missionPrize.text = scoreManager.MissionRewardCoins.ToString();
            }
        }

        private void TryBuyCasualUpgrade(int statIndex)
        {
            if (!ServiceLocator.TryGet<ISaveService>(out var save) || !(save is JsonSaveService jsonSave)) return;
            var d = jsonSave.Data;

            int currentLv = statIndex == 0 ? Mathf.Max(1, d.fuelUpgradeLevel)
                : statIndex == 1 ? Mathf.Max(1, d.magnetUpgradeLevel)
                : Mathf.Max(1, d.incomeUpgradeLevel);

            if (currentLv >= 10) return;

            int cost = CasualUpgradeHelper.GetUpgradeCost(currentLv);
            bool bought = statIndex switch
            {
                0 => jsonSave.BuyLevel(ref d.fuelUpgradeLevel, currentLv + 1, cost),
                1 => jsonSave.BuyLevel(ref d.magnetUpgradeLevel, currentLv + 1, cost),
                2 => jsonSave.BuyLevel(ref d.incomeUpgradeLevel, currentLv + 1, cost),
                _ => false
            };
            if (!bought) return;
            StampReward();

            pendingCheer = true;
            RefreshTitleStats();
            var row=upgradeRows[statIndex];
            StartTuneStamp(row.icon,row.cells[currentLv].rectTransform,d.totalCoins+cost,d.totalCoins,currentLv+1==10);
            if (jsonSave.LastUpgradeLook != null)
                ShowPrize("SKIN UNLOCKED", jsonSave.LastUpgradeLook, "UPGRADE REWARD");
        }

        // =========================================================================
        // STORE-GRADE PAUSE & SETTINGS MODAL
        // =========================================================================
        private void BuildPauseAndSettingsModal()
        {
            pauseSettingsModal = new GameObject("PauseSettingsModal");
            pauseSettingsModal.transform.SetParent(transform, false);
            var rect = pauseSettingsModal.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var bg = pauseSettingsModal.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.06f, 0.12f, 0.88f);

            settingsSafe = new GameObject("Safe settings",typeof(RectTransform)).GetComponent<RectTransform>();
            settingsSafe.SetParent(rect,false);
            settingsSafe.gameObject.AddComponent<SafeAreaFitter>();
            settingsCard=Box(settingsSafe,"Settings card",0,0,740,880);
            settingsGroup=settingsCard.gameObject.AddComponent<CanvasGroup>();
            var mRect=Box(settingsCard,"Options",0,0,740,880);
            settingsOptions=mRect.gameObject;
            optionsPaper=Box(mRect,"Options paper",0,0,742,860);
            SettingsPaper(optionsPaper,860);
            var ribbon=InkPlate.Chip(mRect,"Header",0,355,650,108,Gold,32);
            Print(ribbon.transform,"Settings",-236,0,76,76);
            settingsHeader=Copy(ribbon.transform,"SETTINGS",23,0,411,88,70,Ink,true);
            InkPlate.Chip(ribbon.transform,"Stripe",240,0,49,108,Ink,32);
            InkPlate.Chip(ribbon.transform,"Stripe",270,0,49,108,Ink,32);

            bool quality=MobileGraphics.Supported;
            float gap=quality ? 108 : 139;
            float top=quality ? 222 : 204;
            var bgmBtn=SettingsSwitch(mRect,0,"MUSIC",top);
            bgmBtn.onClick.AddListener(() =>
            {
                if (ServiceLocator.TryGet<IAudioService>(out var audio))
                {
                    audio.SetBGMEnabled(!audio.IsBGMEnabled);
                    audio.PlayUIClick();
                }
                RefreshSettingsLabels();
            });

            var sfxBtn=SettingsSwitch(mRect,1,"SOUND FX",top-gap);
            sfxBtn.onClick.AddListener(() =>
            {
                if (ServiceLocator.TryGet<IAudioService>(out var audio))
                {
                    audio.SetSFXEnabled(!audio.IsSFXEnabled);
                    audio.PlayUIClick();
                }
                RefreshSettingsLabels();
            });

            var hapBtn=SettingsSwitch(mRect,2,"VIBRATION",top-2*gap);
            if(quality)
            {
                var qualityRow=Box(mRect,"Graphics",0,top-3*gap,620,102);
                InkPlate.Chip(qualityRow,"Graphics rail",0,0,620,90,Panel,17);
                graphicsLabel=Copy(qualityRow,MobileGraphics.Label,0,0,448,68,42,Cream,true);
                graphicsLabel.richText=true;
                Copy(qualityRow,"›",251,0,58,64,56,Ice,true);
                Tap(qualityRow,() =>
                {
                    PlayClick();
                    MobileGraphics.Cycle();
                    graphicsLabel.text=MobileGraphics.Label;
                });
            }
            hapBtn.onClick.AddListener(() =>
            {
                PlayClick();
                if (ServiceLocator.TryGet<HapticService>(out var hap))
                {
                    hap.SetHapticsEnabled(!hap.IsEnabled);
                }
                RefreshSettingsLabels();
            });

            var resumeBtn=Key(mRect,"RESUME",0,-223,646,126,Gold,null,null,55);
            settingsExit=resumeBtn.GetComponentInChildren<TextMeshProUGUI>();
            resumeBtn.onClick.AddListener(() =>
            {
                PlayClick();
                if (GameSessionManager.Instance != null && GameSessionManager.Instance.CurrentState == SessionState.Paused)
                    BeginResume();
                else pauseSettingsModal.SetActive(false);
            });

            var homeBtn=Key(mRect,"MAIN MENU",0,-349,568,101,Panel,null,null,40);
            settingsHome=homeBtn.gameObject;
            homeBtn.onClick.AddListener(()=>{PlayClick(); ShowSettingsQuestion(true);});

            var q=Box(settingsCard,"Confirm action",0,0,740,614);
            settingsQuestion=q.gameObject;
            SettingsPaper(q,614);
            InkPlate.Chip(q,"Caution",0,210,650,118,Gold,30);
            questionTitle=Copy(q,"",0,210,584,90,62,Ink,true);
            questionBody=Caption(q,"",0,61,652,136,32,Panel);
            questionBody.textWrappingMode=TextWrappingModes.Normal;
            Key(q,"CANCEL",0,-84,618,120,Gold,()=>{PlayClick(); ShowSettingsQuestion(false);},null,49);
            var accept=Key(q,"MAIN MENU",0,-215,564,102,Panel,ConfirmSettingsAction,null,40);
            questionAccept=accept.GetComponentInChildren<TextMeshProUGUI>();
            settingsQuestion.SetActive(false);
            pauseSettingsModal.SetActive(false);
            BuildResumeOverlay();
        }

        private static void SettingsPaper(Transform parent,float height)
        {
            InkPlate.Chip(parent,"Ink shadow",0,-7,742,height+16,Ink,23);
            InkPlate.Chip(parent,"Paper",0,0,726,height,CreamPlate,23);
        }

        private sealed class SwitchRow
        {
            internal TextMeshProUGUI label;
            internal InkPlate slider;
            internal Button button;
            private float from, target, start;
            private bool moving;

            internal void Set(bool available,bool on,bool animate)
            {
                button.interactable=available;
                label.text=!available ? "N/A" : on ? "ON" : "OFF";
                slider.color=!available ? Soft : on ? new Color32(89,237,186,255) : new Color32(255,171,135,255);
                float next=available ? (on ? 44 : -44) : 0;
                if(animate && next==target) return;
                from=slider.rectTransform.anchoredPosition.x;
                target=next;
                start=Time.unscaledTime;
                moving=animate && from!=target;
                if(!moving) slider.rectTransform.anchoredPosition=new Vector2(target,0);
            }

            internal void Tick()
            {
                if(!moving) return;
                float t=Mathf.Clamp01((Time.unscaledTime-start)/.14f);
                slider.rectTransform.anchoredPosition=new Vector2(Mathf.SmoothStep(from,target,t),0);
                moving=t<1;
            }
        }

        private Button SettingsSwitch(Transform parent,int index,string title,float y)
        {
            var root=Box(parent,title,0,y,620,104);
            var row=switches[index]=new SwitchRow();
            row.button=Tap(root,null);
            InkPlate.Chip(root,"Switch panel",0,0,620,90,Panel,17);
            Copy(root,title,-82,0,350,67,45,Cream,true).alignment=TextAlignmentOptions.Left;
            var rail=InkPlate.Chip(root,"Track",168,0,207,68,Ink,12);
            row.slider=InkPlate.Chip(rail.transform,"State",0,0,102,56,Soft,10);
            row.label=Copy(row.slider.transform,"",0,0,86,50,36,Ink,true);
            return row.button;
        }

        private void ShowSettingsQuestion(bool ask)
        {
            if(ask)
            {
                var session=GameSessionManager.Instance;
                if(!session || (session.CurrentState!=SessionState.Paused &&
                    session.CurrentState!=SessionState.WaitingToStart)) return;
                replayRequested=session.CurrentState==SessionState.WaitingToStart;
                questionTitle.text=replayRequested ? "REPLAY TUTORIAL?" : "LEAVE THIS RUN?";
                questionBody.text=replayRequested ? "YOUR NEXT RUN WILL SHOW THE TUTORIAL.\nYOUR UNLOCKS WILL STAY." :
                    "THIS RUN WILL END.\nYOU CAN'T RESUME IT LATER.";
                questionAccept.text=replayRequested ? "RESET TUTORIAL" : "END RUN";
            }
            settingsOptions.SetActive(!ask);
            settingsQuestion.SetActive(ask);
            settingsOpened=Time.unscaledTime;
            UIStyleHelper.RevealPanel(settingsCard,settingsGroup,settingsOpened);
        }

        private void ConfirmSettingsAction()
        {
            if(!settingsQuestion.activeSelf) return;
            PlayClick();
            var session=GameSessionManager.Instance;
            if(!session || session.CurrentState!=(replayRequested ? SessionState.WaitingToStart : SessionState.Paused))
            {
                ShowSettingsQuestion(false);
                return;
            }
            if(replayRequested)
            {
                if(!ServiceLocator.TryGet<ISaveService>(out var store) || !(store is JsonSaveService save) ||
                    save.Data==null || save.ReadBlocked)
                {
                    questionBody.text="SAVE UNAVAILABLE.\nCANCEL AND TRY AGAIN LATER.";
                    return;
                }
                var data=save.Data;
                bool completed=data.tutorialCompleted;
                var hints=data.coachHints;
                data.tutorialCompleted=false;
                data.coachHints=0;
                if(!save.TrySave())
                {
                    data.tutorialCompleted=completed;
                    data.coachHints=hints;
                    questionBody.text="COULD NOT SAVE.\nPLEASE TRY AGAIN.";
                    return;
                }
            }
            pauseSettingsModal.SetActive(false);
            session.ReturnToMainMenu();
        }

        private void RefreshSettingsLabels()
        {
            bool paused=GameSessionManager.Instance!=null && GameSessionManager.Instance.CurrentState==SessionState.Paused;
            if (settingsHeader != null) settingsHeader.text = paused ? "PAUSED" : "SETTINGS";
            if(settingsExit!=null) settingsExit.text=paused ? "RESUME" : "BACK";
            if (settingsHome != null)
            {
                bool replay = !paused && GameSessionManager.Instance?.CurrentState == SessionState.WaitingToStart &&
                    ServiceLocator.TryGet<ISaveService>(out var store) && store is JsonSaveService data &&
                    data.Data!=null && data.Data.tutorialCompleted;
                bool twoActions=paused || replay;
                settingsHome.SetActive(twoActions);
                // Without replay there is only one action. Trim the unused bottom row
                // and re-centre the complete sheet, leaving the switches at full size.
                optionsPaper.localScale=new Vector3(1f,twoActions ? 1f : 730f/860f,1f);
                optionsPaper.anchoredPosition=twoActions ? Vector2.zero : Vector2.up*65f;
                ((RectTransform)settingsOptions.transform).anchoredPosition=twoActions ? Vector2.zero : Vector2.down*65f;
                var label = settingsHome.GetComponentInChildren<TextMeshProUGUI>(true);
                if (label != null) label.text = paused ? "MAIN MENU" : "REPLAY TUTORIAL";
            }
            bool animate=pauseSettingsModal.activeSelf && settingsOptions.activeSelf;
            bool sound=ServiceLocator.TryGet<IAudioService>(out var audio) && audio!=null;
            bool vibration=ServiceLocator.TryGet<HapticService>(out var hap) && hap!=null;
            switches[0].Set(sound,sound && audio.IsBGMEnabled,animate);
            switches[1].Set(sound,sound && audio.IsSFXEnabled,animate);
            switches[2].Set(vibration,vibration && hap.IsEnabled,animate);
            if(graphicsLabel) graphicsLabel.text=MobileGraphics.Label;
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
