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
        private TextMeshProUGUI playLabel, medalLabel, settingsExit;
        private GameObject settingsHome;
        private float entrance;
        private bool leaving, covered, rideDirty;
        private Vector2 oldSize;
        private RectTransform logoGroupRect;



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
                if (session.CurrentState == SessionState.Paused) BeginResume();
                else pauseSettingsModal.SetActive(false);
                return;
            }
            if (rewards != null && rewards.Visible) { rewards.Close(); return; }
            if (shopView && shopView.gameObject.activeInHierarchy) { shopView.gameObject.SetActive(false); return; }
            if (stuntPanel && stuntPanel.activeInHierarchy) { stuntPanel.SetActive(false); return; }
            if ((wardrobe && wardrobe.activeInHierarchy) || (tuning && tuning.activeInHierarchy)) { Home(); return; }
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
            settingsOpened = Time.unscaledTime;
            pauseSettingsModal.transform.SetAsLastSibling();
            pauseSettingsModal.SetActive(true);
            UIStyleHelper.RevealPanel(settingsCard, settingsGroup, settingsOpened);
        }
        private TextMeshProUGUI bgmToggleText;
        private TextMeshProUGUI sfxToggleText;
        private TextMeshProUGUI hapticToggleText;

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
        public void OpenRewards() => ShowRewards(false);
        private void ShowRewards(bool medals)
        {
            PlayClick();
            if(rewards==null) rewards=new RewardBoard(transform,sharedFont,RefreshEconomy);
            rewards.Open(medals);
        }

        private void UpdateBadges()
        {
            if(rewardLabel==null || medalLabel==null ||
                !ServiceLocator.TryGet<ISaveService>(out var service) || !(service is JsonSaveService save) || save.Data==null) return;
            save.RefreshDay();
            int daily=save.Ready(JsonSaveService.LoginSlot)?1:0,medals=0;
            for(int i=0;i<22;i++)
            {
                if(!save.Ready(i)) continue;
                if(i<3 || i==21) daily++;
                else medals++;
            }
            rewardLabel.text=daily>0 ? daily.ToString() : "";
            medalLabel.text=medals>0 ? medals.ToString() : "";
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
            bool blocked=(tuning && tuning.activeSelf) || (shopView!=null && shopView.gameObject.activeSelf) ||
                (rewards!=null && rewards.Visible) || (stuntPanel!=null && stuntPanel.activeSelf) ||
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
                titleLayout.localScale=Vector3.one*Mathf.Min(oldSize.x/1040f,oldSize.y/1720f);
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
            rooftop.rectTransform.anchoredPosition=fullScene ? Vector2.zero : new Vector2(0,256);
            lobby?.FrameHome(stageSize);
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
                dock.anchoredPosition=Vector2.down*(170*f);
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
            saveAlertLabel.text = blocked ? "SAVE LOCKED - REOPEN TO RETRY" :
                driving ? "UNSAVED - PAUSE TO RETRY" :
                cooling ? "CHECK STORAGE - TRY AGAIN" :
                profileStore.PurchaseCancelled ? "BUY CANCELLED - RETRY SAVE" : "SAVE FAILED - TAP TO RETRY";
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
            if(pagePanel)
            {
                float t=Mathf.Clamp01((Time.unscaledTime-pageEntered)/.24f);
                pagePanel.anchoredPosition=Vector2.down*(64*(1-UIStyleHelper.Entrance(t)));
                if(t>=1) pagePanel=null;
            }
            if (pauseSettingsModal != null && pauseSettingsModal.activeSelf)
            {
                var size = settingsSafe.rect.size;
                settingsCard.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(size.x/800f, size.y/960f));
                if (settingsGroup.alpha < 1f) UIStyleHelper.RevealPanel(settingsCard, settingsGroup, settingsOpened);
            }
            if (stuntPanel != null && stuntPanel.activeInHierarchy)
            {
                var size = titleSafe.rect.size;
                stuntCard.localScale = Vector3.one * Mathf.Min(1f, Mathf.Min(size.x/1030f, size.y/1710f));
                if (stuntGroup.alpha < 1f) UIStyleHelper.RevealPanel(stuntCard, stuntGroup, stuntsOpened);
                for(int i=0;i<4;i++)
                {
                    float t=Mathf.Clamp01((Time.unscaledTime-stuntsOpened-i*.048f)/.32f);
                    float tilt=(i%2==0?-1:1)*(1.5f+8f*(1-t))+Mathf.Sin(Time.unscaledTime*2+i*1.7f)*.65f;
                    stuntTags[i].localRotation=Quaternion.Euler(0,0,tilt);
                    float stamp=Mathf.Clamp01((Time.unscaledTime-stampedAt[i])/.34f);
                    float kick = stamp < 1 ? Mathf.Sin(stamp*Mathf.PI) : 0;
                    stuntIcons[i].localScale=Vector3.one*(1+.14f*kick);
                    stuntIcons[i].localRotation=Quaternion.Euler(0,0,(i%2==0?-8:8)*kick);
                    stuntTags[i].localScale=Vector3.one*(UIStyleHelper.Entrance(t)+.056f*Mathf.Sin(t*Mathf.PI)+.07f*Mathf.Sin(stamp*Mathf.PI));
                }
            }
            if (tuning && tuning.activeInHierarchy)
            {
                var bounds=titleSafe.rect.size;
                titleLayout.localScale=Vector3.one*Mathf.Min(bounds.x/1040f,bounds.y/1720f);
                oldSize=bounds;
                TickTuning();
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
                    RefreshSettingsLabels();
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
            actorTap.sizeDelta = new Vector2(176,246);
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
        private TextMeshProUGUI stuntWallet;
        private readonly Button[] stuntButtons = new Button[4];
        private readonly TextMeshProUGUI[] stuntHints = new TextMeshProUGUI[4];
        private readonly TextMeshProUGUI[] stuntLabels = new TextMeshProUGUI[4];

        private readonly Image[,] stuntTicks=new Image[4,3];
        private readonly float[] stampedAt={-1f,-1f,-1f,-1f};
        private readonly RectTransform[] stuntIcons=new RectTransform[4];
        private readonly RectTransform[] stuntTags=new RectTransform[4];
        private readonly Image[] stuntStamps=new Image[4];
        private void OpenStunts()
        {
            PlayClick();
            if (stuntPanel == null) BuildStunts();
            stuntPanel.SetActive(true);
            stuntsOpened = Time.unscaledTime;
            UIStyleHelper.RevealPanel(stuntCard, stuntGroup, stuntsOpened);
            RefreshStunts();
        }

        private void BuildStunts()
        {
            stuntPanel = new GameObject("StuntShop", typeof(RectTransform), typeof(Image), typeof(Button));
            var bg = stuntPanel.GetComponent<Image>();
            bg.color = new Color32(13,42,54,255);
            var rect = bg.rectTransform;
            rect.SetParent(mainTitleOverlay.transform,false);
            rect.anchorMin = rect.offsetMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMax = Vector2.zero;
            var body = new GameObject("Cards",typeof(RectTransform)).GetComponent<RectTransform>();
            stuntCard = body;
            stuntGroup = body.gameObject.AddComponent<CanvasGroup>();
            var bounds = new GameObject("Safe upgrades", typeof(RectTransform)).GetComponent<RectTransform>();
            bounds.SetParent(rect,false);
            bounds.gameObject.AddComponent<SafeAreaFitter>();
            body.SetParent(bounds,false);
            body.sizeDelta=new Vector2(1020,1700);
            PageHeading(body,"STUNTS",()=>{PlayClick();stuntPanel.SetActive(false);},766);
            stuntWallet=WalletStamp(body,325,766);
            string[] titles={"SPRING SHOES","MAGNETIC GLOVES","EXPLOSIVE LANDING","GOLDEN TOUCH"};
            string[] icons={"SpringShoes","MagneticGloves","ExplosiveLanding","GoldenTouch"};
            string[] tags={"TagIvory","TagMint","TagCoral","TagIvory"};
            for(int i=0;i<4;i++)
            {
                var id=(Stunt)i;
                var card=Print(body,tags[i],i%2==0?-247:247,i<2?404:-174,470,552,true).rectTransform;
                stuntTags[i]=card;
                Copy(card,titles[i],0,171,406,74,48,Ink,true);
                stuntIcons[i]=Print(card,icons[i],0,28,246,218).rectTransform;
                stuntHints[i]=Copy(card,"",0,-103,422,56,30,Ink);
                for(int k=0;k<3;k++)
                    stuntTicks[i,k]=Art(card,"Rank",(k-1)*57,-146,48,16,Ink,null);
                var btn=Key(card,"BUY",0,-205,322,84,Gold,null,null,36);
                stuntStamps[i]=btn.targetGraphic as Image;
                stuntButtons[i] = btn;
                stuntLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                btn.onClick.AddListener(() => {
                    if (!CasualUpgradeHelper.BuyStunt(id)) return;
                    stampedAt[(int)id]=Time.unscaledTime;
                    pendingCheer = true;
                    StampReward();
                    RefreshTitleStats();
                    RefreshStunts();
                });
            }
            Print(body,"SpecSheet",0,-638,977,294,true);
            Copy(body,"HIJACK THE MARKED CAR",0,-546,850,64,42,Ink,true);
            Print(body,"Wingsuit",-367,-671,164,142);
            Print(body,"BounceRush",84,-671,134,137);
            Copy(body,"WINGSUIT",-139,-634,289,62,42,Ink,true);
            Copy(body,$"{RareRideController.PerfectStreak} PERFECT IN A ROW",-139,-695,286,56,31,Ink);
            Copy(body,"BOUNCE RUSH",311,-634,287,62,41,Ink,true);
            Copy(body,$"{RareRideController.RushChain} CHAIN OR PERFECT ESCAPE",311,-695,286,56,29,Ink);
        }

        private static string StuntBenefit(Stunt id, int rank) => id switch
        {
            Stunt.Shoes => $"+{8*rank}%",
            Stunt.Gloves => $"+{.4f*rank:0.0}m",
            Stunt.Landing => $"{(rank == 0 ? 0 : 3+rank)}m",
            _ => $"{10*rank}%"
        };

        private void RefreshStunts()
        {
            int coins = ServiceLocator.TryGet<ISaveService>(out var service) && service is JsonSaveService save && save.Data != null
                ? save.Data.totalCoins : 0;
            stuntWallet.text = $"{coins:N0}";
            for (int i=0;i<stuntButtons.Length;i++)
            {
                var id=(Stunt)i;
                int rank=CasualUpgradeHelper.StuntLevel(id), max=CasualUpgradeHelper.MaxRank(id);
                string stat = id switch
                {
                    Stunt.Shoes => "HEIGHT & RANGE", Stunt.Gloves => "CATCH RADIUS",
                    Stunt.Landing => "PUSH RADIUS", _ => "2X CHANCE"
                };
                string before = StuntBenefit(id, rank);
                stuntHints[i].text = rank < max
                    ? $"{stat}  {before} > {StuntBenefit(id,rank+1)}" : $"{stat}  {before}";
                int price=CasualUpgradeHelper.StuntPrice(id);
                stuntButtons[i].interactable = rank < max && coins >= price;
                for(int k=0;k<3;k++) stuntTicks[i,k].color=k<rank ? Ink : new Color(.07f,.1f,.14f,.24f);
                if(stuntButtons[i].GetComponent<ComicButton>())
                    ComicButton.SetKind(stuntButtons[i],rank==max ? ComicKind.PrimaryTick : ComicKind.Primary);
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
                if (titleBestText != null) titleBestText.text = $"{d.highScoreDistance:N0} m";
                if (titleWalletText != null) titleWalletText.text = $"{d.totalCoins:N0}";

                if (firstUpgradeTag)
                {
                    bool ready = d.tutorialCompleted && d.learningSeconds < 600f &&
                        d.highScoreDistance < HighwayZoneDirector.METERS_PER_ZONE &&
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
                titleMissionText.text = $"{scoreManager.ActiveMissionDescription} (+{scoreManager.MissionRewardCoins})";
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
            ResetTuningPulse();
            tunedIndex=statIndex;
            tunedLevel=currentLv+1;
            tunePulse=.38f;
            pendingCheer = true;
            RefreshTitleStats();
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

            // Centered Rounded Modal Box
            GameObject modalCard = new GameObject("SettingsCard");
            settingsSafe = new GameObject("Safe settings",typeof(RectTransform)).GetComponent<RectTransform>();
            settingsSafe.SetParent(rect,false);
            settingsSafe.gameObject.AddComponent<SafeAreaFitter>();
            modalCard.transform.SetParent(settingsSafe, false);
            var mRect = modalCard.AddComponent<RectTransform>();
            settingsCard = mRect;
            settingsGroup = modalCard.AddComponent<CanvasGroup>();
            mRect.sizeDelta = new Vector2(740f, 880f);
            var mImg = modalCard.AddComponent<Image>();
            mImg.color=Color.clear;
            Print(mRect,"SpecSheet",0,0,740,880,true);
            Print(mRect,"EquippedStroke",0,348,502,106,true);
            settingsHeader=Copy(mRect,"SETTINGS",0,350,451,92,69,Ink,true);
            var bgmBtn=Key(mRect,"MUSIC",0,200,580,102,Panel,null,null,41);
            bgmToggleText = bgmBtn.GetComponentInChildren<TextMeshProUGUI>();
            bgmBtn.onClick.AddListener(() =>
            {
                if (ServiceLocator.TryGet<IAudioService>(out var audio))
                {
                    audio.SetBGMEnabled(!audio.IsBGMEnabled);
                    audio.PlayUIClick();
                }
                RefreshSettingsLabels();
            });

            var sfxBtn=Key(mRect,"SOUND FX",0,75,580,102,Panel,null,null,41);
            sfxToggleText = sfxBtn.GetComponentInChildren<TextMeshProUGUI>();
            sfxBtn.onClick.AddListener(() =>
            {
                if (ServiceLocator.TryGet<IAudioService>(out var audio))
                {
                    audio.SetSFXEnabled(!audio.IsSFXEnabled);
                    audio.PlayUIClick();
                }
                RefreshSettingsLabels();
            });

            bool quality = MobileGraphics.Supported;
            var hapBtn=Key(mRect,"VIBRATION",quality ? -148 : 0,-50,quality ? 282 : 580,102,Panel,null,null,quality ? 29 : 41);
            if (quality)
            {
                var graphics = Key(mRect, MobileGraphics.Label,148,-50,282,102,Panel,() =>
                {
                    PlayClick();
                    MobileGraphics.Cycle();
                    graphicsLabel.text=MobileGraphics.Label;
                },null,29);
                graphicsLabel=graphics.GetComponentInChildren<TextMeshProUGUI>(true);
            }
            hapticToggleText = hapBtn.GetComponentInChildren<TextMeshProUGUI>();
            hapBtn.onClick.AddListener(() =>
            {
                PlayClick();
                if (ServiceLocator.TryGet<HapticService>(out var hap))
                {
                    hap.SetHapticsEnabled(!hap.IsEnabled);
                }
                RefreshSettingsLabels();
            });

            var resumeBtn=Key(mRect,"RESUME",0,-199,616,136,Gold,null,null,54);
            settingsExit=resumeBtn.GetComponentInChildren<TextMeshProUGUI>();
            resumeBtn.onClick.AddListener(() =>
            {
                PlayClick();
                if (GameSessionManager.Instance != null && GameSessionManager.Instance.CurrentState == SessionState.Paused)
                    BeginResume();
                else pauseSettingsModal.SetActive(false);
            });

            var homeBtn=Key(mRect,"MAIN MENU",0,-330,530,94,Panel,null,null,38);
            settingsHome=homeBtn.gameObject;
            homeBtn.onClick.AddListener(() =>
            {
                PlayClick();
                pauseSettingsModal.SetActive(false);
                var session = GameSessionManager.Instance;
                if (session == null) return;
                if (session.CurrentState == SessionState.WaitingToStart)
                {
                    if (!ServiceLocator.TryGet<ISaveService>(out var store) || !(store is JsonSaveService data)) return;
                    data.Data.tutorialCompleted = false;
                    data.SaveAll();
                }
                // Rebuild the opening traffic and coin lanes before Start Heist.
                session.ReturnToMainMenu();
            });

            pauseSettingsModal.SetActive(false);
            BuildResumeOverlay();
        }

        private static void ToggleLabel(TextMeshProUGUI label,string title,bool enabled)
        {
            if(!label) return;
            label.richText=true;
            label.text=title+(enabled ? "     <color=#59EDBA>ON</color>" : "     <color=#FFB799>OFF</color>");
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
                    data.Data.tutorialCompleted;
                settingsHome.SetActive(paused || replay);
                var label = settingsHome.GetComponentInChildren<TextMeshProUGUI>(true);
                if (label != null) label.text = paused ? "MAIN MENU" : "REPLAY TUTORIAL";
            }
            if (ServiceLocator.TryGet<IAudioService>(out var audio))
            {
                ToggleLabel(bgmToggleText,"MUSIC",audio.IsBGMEnabled);
                ToggleLabel(sfxToggleText,"SOUND FX",audio.IsSFXEnabled);
            }

            if (ServiceLocator.TryGet<HapticService>(out var hap))
            {
                ToggleLabel(hapticToggleText,"VIBRATION",hap.IsEnabled);
            }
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
