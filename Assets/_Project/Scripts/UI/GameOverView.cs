using System.Collections;
using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Systems.Save;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Systems.Audio;
using HijackHighway.Systems.CrashPhotos;
using HijackHighway.Systems.Monetization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// <summary>
    /// Run summary with a reusable crash photograph and a contextual action row.
    /// </summary>
    public class GameOverView : MonoBehaviour
    {
        [Header("UI Text References")]
        [SerializeField] private TextMeshProUGUI finalScoreText;
        [SerializeField] private TextMeshProUGUI highScoreText;
        [SerializeField] private TextMeshProUGUI coinsEarnedText;

        [Header("Buttons")]
        [SerializeField] private Button restartButton;

        [Header("Animation")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform panelRect;

        private ScoreManager scoreManager;
        private UIManager uiManager;
        private TMP_FontAsset sharedFont;

        private Button reviveAdButton;
        private Button doubleCoinsAdButton;
        private Button garageButton;
        private Button homeButton;
        private bool hasClaimedDoubleCoins, reviveEarned;
        private Coroutine popInCoroutine;
        private RawImage portrait;
        private RecordDancer dancer;
        private Button crashPhotosButton;

        private void OpenCrashPhotos()
        {
            var director = CrashPhotoDirector.Instance;
            if (director == null || !director.HasPhotos ||
                GameSessionManager.Instance == null || GameSessionManager.Instance.CurrentState != SessionState.GameOver) return;
            PlayClick();
            director.OpenGallery();
        }

        private void BuildCrashPhotosButton()
        {
            crashPhotosButton=uiManager.Key(layout,"CRASH PHOTOS",229,-495,433,103,UIManager.Panel,OpenCrashPhotos,null,40);
        }

        private void OnDisable()
        {
            if (CrashPhotoDirector.Instance != null) CrashPhotoDirector.Instance.CloseGallery();
            dancer?.Dispose();
            dancer = null;
            if(snapshot) snapshot.texture=null;
        }
        private RectTransform safe, layout;
        private TextMeshProUGUI garageGoal, heading;
        private readonly TextMeshProUGUI[] metrics=new TextMeshProUGUI[6];
        private RawImage snapshot;
        private RectTransform printFrame;
        private Image fallbackArt;
        private Button rewards;
        private void BindPhoto()
        {
            snapshot.texture=null;
            var director=CrashPhotoDirector.Instance;
            if(director && director.HasPhotos && !portrait.enabled)
            {
                foreach(var shot in director.Photos)
                {
                    if(shot==null || !shot.IsValid || !shot.Texture || !shot.Texture.IsCreated()) continue;
                    snapshot.texture=shot.Texture;
                    break;
                }
            }
            snapshot.enabled=snapshot.texture!=null;
            fallbackArt.enabled=!snapshot.enabled && !portrait.enabled;
            printFrame.GetComponent<Button>().interactable=snapshot.enabled;
        }
        private Image goalFill;
        private TextMeshProUGUI rewardLabel, retryTip;
        private VehicleDataSO[] catalog;
        private readonly RectTransform[] stars=new RectTransform[14];

        private void Update()
        {
            var director = CrashPhotoDirector.Instance;
            if (crashPhotosButton != null)
            {
                crashPhotosButton.interactable = director != null && director.HasPhotos;
            }
            bool galleryOpen = director != null && director.IsGalleryOpen;
            dancer?.Tick(Time.unscaledDeltaTime, !galleryOpen && (uiManager == null || !uiManager.ResultsCovered));
            if(layout!=null) layout.localScale=Vector3.one*Mathf.Min(safe.rect.width/990f,safe.rect.height/1600f);
        }

        internal void RefreshGarageGoal()
        {
            if(garageGoal==null || !ServiceLocator.TryGet<ISaveService>(out var service) || !(service is JsonSaveService save)) return;
            if(rewardLabel!=null) rewardLabel.text=RewardBoard.ButtonText();
            if(catalog==null) catalog=Resources.LoadAll<VehicleDataSO>("Data");
            VehicleDataSO next=null;
            var data=save.Data;
            foreach(var v in catalog)
            {
                if(v==null || v.UnlockPriceCoins<=0 || data.unlockedVehicleIds.Contains(v.VehicleName)) continue;
                if(next==null || v.UnlockPriceCoins<next.UnlockPriceCoins) next=v;
            }
            float fraction=1;
            if(scoreManager && scoreManager.MissionLook != null)
                garageGoal.text=scoreManager.ScoutUnlocked ? $"{scoreManager.MissionLook} + STREET THIEF UNLOCKED!" :
                    $"{scoreManager.MissionLook}   /   SKIN UNLOCKED!";
            else if(scoreManager && scoreManager.ScoutUnlocked) garageGoal.text="STREET THIEF   /   SKIN UNLOCKED!";
            else if(scoreManager && scoreManager.IsMissionCompleted && data.NextLook(false, out fraction) is string progress)
                garageGoal.text = $"MISSION +{scoreManager.MissionRewardCoins}   /   {progress}";
            else if(scoreManager && scoreManager.Coaching && data.PurchasedUpgrades == 0)
            {
                int price = CasualUpgradeHelper.GetUpgradeCost(1);
                fraction = Mathf.Clamp01((float)data.totalCoins / price);
                garageGoal.text = fraction >= 1f
                    ? "FIRST UPGRADE READY  /  HOME > UPGRADES"
                    : $"FIRST UPGRADE  /  {data.totalCoins:N0} OF {price:N0} COINS";
            }
            else if(next==null) garageGoal.text="GARAGE COMPLETE!";
            else
            {
                fraction=Mathf.Clamp01((float)data.totalCoins/next.UnlockPriceCoins);
                garageGoal.text=next.VehicleName.ToUpperInvariant()+"   /   "+(fraction>=1 ? "READY TO UNLOCK" :
                    $"{data.totalCoins:N0} / {next.UnlockPriceCoins:N0} COINS");
            }
            goalFill.rectTransform.localScale=new Vector3(fraction,1,1);
        }


        private void Awake()
        {
            uiManager = GetComponentInParent<UIManager>();
            if (uiManager == null) uiManager = FindFirstObjectByType<UIManager>();

            if (finalScoreText == null)
            {
                var texts = GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in texts)
                {
                    if (t.name.ToLowerInvariant().Contains("score")) { finalScoreText = t; break; }
                }
            }

            if (finalScoreText != null) sharedFont = finalScoreText.font;

            if (restartButton == null)
            {
                restartButton = GetComponentInChildren<Button>(true);
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(OnRestartButtonClicked);
                var btnText = restartButton.GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null) btnText.text = "PLAY AGAIN";
            }

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            if (panelRect == null)
            {
                panelRect = GetComponent<RectTransform>();
            }

            BuildCommercialGameOverWidgets();
        }

        private void BuildCommercialGameOverWidgets()
        {
            uiManager.InitFront();

            // Stretch backdrop full-screen
            if (panelRect != null)
            {
                panelRect.anchorMin = Vector2.zero;
                panelRect.anchorMax = Vector2.one;
                panelRect.offsetMin = Vector2.zero;
                panelRect.offsetMax = Vector2.zero;
            }

            var bgImage = GetComponent<Image>();
            if (bgImage == null) bgImage = gameObject.AddComponent<Image>();
            bgImage.sprite = null;
            bgImage.color = new Color(.028f,.045f,.094f,.955f);

            safe=new GameObject("Safe results",typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(transform,false);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            layout=new GameObject("Run summary",typeof(RectTransform)).GetComponent<RectTransform>();
            layout.SetParent(safe,false);
            layout.sizeDelta=new Vector2(990,1600);
            uiManager.Print(layout,"SpecSheet",0,303,960,759,true);
            uiManager.Print(layout,"MissionTicket",0,738,888,118,true);
            heading=uiManager.Copy(layout,"",0,739,711,84,63,UIManager.Ink,true);
            retryTip=uiManager.Copy(layout,"",0,-710,890,65,34,UIManager.Ice,true);
            heading.transform.localRotation=Quaternion.Euler(0,0,1.5f);
            printFrame=uiManager.Art(layout,"Crash print",-277,480,251,304,UIManager.Ink,null).rectTransform;
            printFrame.localRotation=Quaternion.Euler(0,0,5);
            var open=printFrame.gameObject.AddComponent<Button>();
            open.transition=Selectable.Transition.None;
            open.onClick.AddListener(OpenCrashPhotos);
            printFrame.GetComponent<Image>().raycastTarget=true;
            uiManager.Art(printFrame,"Border",0,0,237,290,new Color32(255,253,236,255),null);
            snapshot=new GameObject("Last impact",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            snapshot.transform.SetParent(printFrame,false);
            snapshot.rectTransform.sizeDelta=new Vector2(216,270);
            snapshot.raycastTarget=false;
            snapshot.enabled=false;
            fallbackArt=uiManager.Print(printFrame,"Garage",0,0,221,208);
            portrait=new GameObject("Record",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            portrait.transform.SetParent(printFrame,false);
            portrait.rectTransform.sizeDelta=new Vector2(219,251);
            portrait.raycastTarget=false;
            portrait.enabled=false;
            if(finalScoreText) finalScoreText.gameObject.SetActive(false);
            if(highScoreText) highScoreText.gameObject.SetActive(false);
            if(coinsEarnedText) coinsEarnedText.gameObject.SetActive(false);
            finalScoreText=uiManager.Copy(layout,"",134,562,514,150,132,UIManager.Ink,true);
            highScoreText=uiManager.Copy(layout,"",134,467,516,58,37,UIManager.Panel,true);
            uiManager.Print(layout,"Wallet",5,383,82,82);
            coinsEarnedText=uiManager.Copy(layout,"",198,383,304,81,54,UIManager.Ink,true);
            coinsEarnedText.alignment=TextAlignmentOptions.Left;
            uiManager.Art(layout,"Rule",0,302,809,5,UIManager.Ink,null);
            string[] labels={"HIJACKS","SMASHES","NEAR MISSES","PERFECT","BEST CHAIN","AIR TIME"};
            for(int i=0;i<6;i++)
            {
                float x=(i%3-1)*270, y=261-(i/3)*111;
                uiManager.Copy(layout,labels[i],x,y,246,45,34,UIManager.Panel,true);
                metrics[i]=uiManager.Copy(layout,"",x,y-48,238,60,53,UIManager.Ink,true);
            }
            for(int i=-1;i<=1;i+=2) uiManager.Art(layout,"Column",i*135,177,3,188,new Color32(181,157,121,255),null);
            uiManager.Art(layout,"Rule",0,57,809,4,UIManager.Ink,null);
            garageGoal=uiManager.Copy(layout,"",0,22,800,51,33,UIManager.Panel,true);
            uiManager.Art(layout,"Progress rail",0,-13,758,18,UIManager.Ink,null);
            goalFill=uiManager.Art(layout,"Progress",0,-13,750,10,new Color32(63,206,163,255),null);
            goalFill.rectTransform.pivot=new Vector2(0,.5f);
            goalFill.rectTransform.anchoredPosition=new Vector2(-375,-13);
            for(int i=0;i<stars.Length;i++)
            {
                var art=new GameObject("Record spark",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                art.transform.SetParent(layout,false);
                art.texture=Resources.Load<Texture2D>(i%3==0?"Rewards/Coin":"Rewards/Spark");
                art.raycastTarget=false;
                stars[i]=art.rectTransform;
                stars[i].sizeDelta=Vector2.one*(32+i%4*10);
                art.gameObject.SetActive(false);
            }
            var rewardButton=rewards=uiManager.Key(layout,"REWARDS",-229,-495,433,103,UIManager.Panel,null,"Gift",40);
            BuildCrashPhotosButton();
            rewardLabel=rewardButton.GetComponentInChildren<TextMeshProUGUI>();
            rewardButton.onClick.AddListener(()=>uiManager.OpenRewards());
            Update();
            reviveAdButton=uiManager.Key(layout,"REVIVE + SHIELD (AD)",0,-329,433,110,UIManager.Ice,OnReviveClicked,null,35);
            doubleCoinsAdButton=uiManager.Key(layout,"2X COINS (AD)",0,-329,433,110,UIManager.Ice,OnDoubleCoinsClicked,null,36);
            if (restartButton!=null) restartButton.gameObject.SetActive(false);
            restartButton=uiManager.Key(layout,"PLAY AGAIN",0,-177,937,166,UIManager.Gold,OnRestartButtonClicked,null,83);
            garageButton=uiManager.Key(layout,"GARAGE",-229,-677,438,112,UIManager.Panel,null,"Garage",45);
            garageButton.onClick.AddListener(() =>
            {
                PlayClick();
                if (uiManager == null) uiManager = FindFirstObjectByType<UIManager>();
                if (uiManager != null) uiManager.OpenShop();
            });

            homeButton=uiManager.Key(layout,"HOME",229,-677,438,112,UIManager.Panel,null,null,45);
            homeButton.onClick.AddListener(() =>
            {
                PlayClick();
                if (GameSessionManager.Instance != null) GameSessionManager.Instance.ReturnToMainMenu();
            });
        }

        public void Setup(ScoreManager score)
        {
            // Activate first so the very first death builds the scene UI in Awake.
            gameObject.SetActive(true);
            if (score != null) scoreManager = score;
            else if (ScoreManager.Instance != null) scoreManager = ScoreManager.Instance;
            else scoreManager = FindFirstObjectByType<ScoreManager>();
            hasClaimedDoubleCoins = scoreManager!=null && scoreManager.Doubled;

            if (scoreManager != null)
            {
                bool isNewBest = scoreManager.NewRecord;
                if (isNewBest && dancer == null && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
                {
                    var prefab = HijackHighway.Gameplay.Player.PlayerVisualAnimator.LoadSkin();
                    if (prefab != null) dancer = new RecordDancer(portrait,prefab);
                }
                BindPhoto();
                heading.text=scoreManager.RunEndReason;
                retryTip.text=scoreManager.FailureReason switch
                {
                    CrashFailureReason.MissedCatch => "TAP WHEN A CAR IS IN THE RING",
                    CrashFailureReason.FailedJump => "LINE UP WITH A CAR BEFORE YOU JUMP",
                    CrashFailureReason.OutOfFuel when scoreManager.Coaching => "LOW FUEL? RELEASE TO JUMP, THEN TAP TO CATCH",
                    CrashFailureReason.OutOfFuel => "SWITCH CARS BEFORE THE TANK RUNS DRY",
                    _ => "JUMP EARLY TO CLEAR BLOCKED LANES"
                };
                metrics[0].text=scoreManager.TotalHijacksThisRun.ToString();
                metrics[1].text=scoreManager.SmashedCount.ToString();
                metrics[2].text=scoreManager.TotalNearMissesThisRun.ToString();
                metrics[3].text=scoreManager.PerfectCount.ToString();
                metrics[4].text=$"x{scoreManager.BestChain}";
                metrics[5].text=$"{scoreManager.AirSeconds:0.0}s";
                RefreshGarageGoal();

                finalScoreText.text = "0 m";
                if (highScoreText != null)
                {
                    highScoreText.text = isNewBest
                        ? (scoreManager.RecordBonus > 0 ? $"NEW BEST   +{scoreManager.RecordBonus:N0} COINS" : $"NEW BEST   {scoreManager.HighScore:N0} m")
                        : $"BEST {scoreManager.PreviousBest:N0} m   /   {Mathf.Max(1,scoreManager.PreviousBest-scoreManager.CurrentDistanceScore+1):N0} m TO BEAT";
                    highScoreText.color = UIManager.Panel;
                }

                if (coinsEarnedText != null)
                {
                    coinsEarnedText.text = hasClaimedDoubleCoins ? $"+{scoreManager.CurrentRunCoins:N0} COINS" : "+0 COINS";
                }

                if (doubleCoinsAdButton != null)
                {
                    doubleCoinsAdButton.gameObject.SetActive(RewardedAdService.Available && scoreManager.CurrentRunCoins > 0 && !hasClaimedDoubleCoins);
                    doubleCoinsAdButton.interactable = true;
                    var lbl = doubleCoinsAdButton.GetComponentInChildren<TextMeshProUGUI>();
                    if (lbl != null) lbl.text = "2X COINS (AD)";
                }
            }

            if (reviveAdButton != null)
            {
                bool canRevive = (reviveEarned || RewardedAdService.Available) &&
                    GameSessionManager.Instance && !GameSessionManager.Instance.HasUsedReviveThisRun;
                reviveAdButton.gameObject.SetActive(canRevive);
                reviveAdButton.GetComponentInChildren<TextMeshProUGUI>(true).text=reviveEarned ? "RETRY REVIVE (FREE)" : "REVIVE + SHIELD (AD)";
                reviveAdButton.interactable = canRevive;
            }

            bool revive=reviveAdButton.gameObject.activeSelf;
            bool bonus=doubleCoinsAdButton.gameObject.activeSelf;
            float row=revive || bonus ? 463 : 334;
            retryTip.rectTransform.anchoredPosition = new Vector2(0, -row-257);
            ((RectTransform)reviveAdButton.transform).anchoredPosition=new Vector2(revive && bonus?-229:0,-329);
            ((RectTransform)doubleCoinsAdButton.transform).anchoredPosition=new Vector2(revive && bonus?229:0,-329);
            ((RectTransform)rewards.transform).anchoredPosition=new Vector2(-229,-row);
            ((RectTransform)crashPhotosButton.transform).anchoredPosition=new Vector2(229,-row);
            ((RectTransform)garageButton.transform).anchoredPosition=new Vector2(-229,-row-139);
            ((RectTransform)homeButton.transform).anchoredPosition=new Vector2(229,-row-139);
            gameObject.SetActive(true);

            foreach(var star in stars) if(star!=null) star.gameObject.SetActive(false);
            if (popInCoroutine != null) StopCoroutine(popInCoroutine);
            popInCoroutine = StartCoroutine(PopInRoutine());
        }

        private void OnReviveClicked()
        {
            var session=GameSessionManager.Instance;
            if(session==null || session.CurrentState!=SessionState.GameOver || session.HasUsedReviveThisRun) return;
            PlayClick();
            reviveAdButton.interactable=false;
            if(reviveEarned) { ApplyRevive(); return; }
            if(ServiceLocator.TryGet<RewardedAdService>(out var ads))
                ads.ShowRewardedAd("SECOND_CHANCE_REVIVE",ApplyRevive,()=>reviveAdButton.interactable=true);
            else reviveAdButton.interactable=true;
        }

        private void ApplyRevive()
        {
            if(this==null || !isActiveAndEnabled || GameSessionManager.Instance==null) return;
            reviveEarned=true;
            if(GameSessionManager.Instance.TriggerSecondChanceRevive())
            {
                reviveEarned=false;
                return;
            }
            // Keep the earned reward available if no safe car could be obtained.
            reviveAdButton.interactable=true;
            var label=reviveAdButton.GetComponentInChildren<TextMeshProUGUI>();
            if(label!=null) label.text="RETRY REVIVE (FREE)";
        }

        private void OnDoubleCoinsClicked()
        {
            if (hasClaimedDoubleCoins || scoreManager == null) return;
            PlayClick();
            doubleCoinsAdButton.interactable=false;
            if(ServiceLocator.TryGet<RewardedAdService>(out var ads))
                ads.ShowRewardedAd("DOUBLE_COINS",ApplyDoubleCoinsReward,()=>doubleCoinsAdButton.interactable=true);
            else doubleCoinsAdButton.interactable=true;
        }

        private void ApplyDoubleCoinsReward()
        {
            if(this==null || !isActiveAndEnabled || hasClaimedDoubleCoins || scoreManager==null ||
                GameSessionManager.Instance==null || GameSessionManager.Instance.CurrentState!=SessionState.GameOver) return;
            int doubledTotal = scoreManager.ClaimDoubleRunCoinsBonus();
            if (!scoreManager.Doubled)
            {
                if (doubleCoinsAdButton) doubleCoinsAdButton.interactable = true;
                return;
            }
            hasClaimedDoubleCoins = true;
            RefreshGarageGoal();
            if (coinsEarnedText != null)
            {
                coinsEarnedText.text = $"+{doubledTotal:N0} COINS (2X!)";
            }
            if (doubleCoinsAdButton != null)
            {
                var txt = doubleCoinsAdButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) txt.text = "2X COINS CLAIMED!";
            }
        }

        private IEnumerator PopInRoutine()
        {
            if (canvasGroup != null) { canvasGroup.alpha = 0f; canvasGroup.interactable = false; }
            if (layout != null) layout.anchoredPosition = Vector2.down * 32f;

            float duration = 0.28f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = elapsed / duration;
                float ease = UIStyleHelper.Entrance(t);
                printFrame.localRotation=Quaternion.Euler(0,0,5+13*(1-ease));
                printFrame.localScale=Vector3.one*(.72f+.28f*ease+.07f*Mathf.Sin(Mathf.Clamp01(t)*Mathf.PI));
                if (canvasGroup != null) canvasGroup.alpha = ease;
                if (layout != null) layout.anchoredPosition = Vector2.down * (32f*(1f-ease));
                yield return null;
            }

            if (canvasGroup != null) { canvasGroup.alpha = 1f; canvasGroup.interactable = true; }
            if (layout != null) layout.anchoredPosition = Vector2.zero;
            if (panelRect != null) panelRect.localScale = Vector3.one;
            if(scoreManager==null) yield break;
            elapsed=0;
            while(elapsed<1)
            {
                elapsed=Mathf.Min(1,elapsed+Time.unscaledDeltaTime*1.25f);
                float t=1-Mathf.Pow(1-elapsed,3);
                if (elapsed < 1f)
                {
                    finalScoreText.SetText("{0} m",Mathf.RoundToInt(t*scoreManager.CurrentDistanceScore));
                    if(!hasClaimedDoubleCoins) coinsEarnedText.SetText("+{0} COINS",Mathf.RoundToInt(t*scoreManager.CurrentRunCoins));
                }
                else
                {
                    finalScoreText.text = $"{scoreManager.CurrentDistanceScore:N0} m";
                    if(!hasClaimedDoubleCoins) coinsEarnedText.text = $"+{scoreManager.CurrentRunCoins:N0} COINS";
                }
                if(scoreManager.NewRecord)
                {
                    for(int i=0;i<stars.Length;i++)
                    {
                        var r=stars[i];
                        r.gameObject.SetActive(elapsed<1);
                        float a=i*2.4f;
                        r.anchoredPosition=new Vector2(Mathf.Cos(a)*(170+t*250),539+Mathf.Sin(a)*t*151-85*elapsed*elapsed);
                        r.localScale=Vector3.one*Mathf.Sin(elapsed*Mathf.PI);
                        r.localRotation=Quaternion.Euler(0,0,t*155);
                    }
                }
                yield return null;
            }
        }

        private void OnRestartButtonClicked()
        {
            PlayClick();
            if (GameSessionManager.Instance != null)
            {
                GameSessionManager.Instance.RestartImmediate();
            }
            else
            {
                Time.timeScale = 1.0f;
                Time.fixedDeltaTime = 0.02f;
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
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
