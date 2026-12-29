using System.Collections;
using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Systems.Save;
using HijackHighway.Gameplay.Environment;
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
            showingStats=false;
            if(snapshot) snapshot.texture=null;
        }
        private RectTransform safe, layout;
        private TextMeshProUGUI garageGoal, heading;
        private readonly TextMeshProUGUI[] metrics=new TextMeshProUGUI[6];
        private readonly RectTransform[] resultStickers=new RectTransform[3];
        private InkPlate bestStrip;
        private RectTransform recordSeal, tipStrip;
        private float goalFraction, reveal;
        private bool showingStats;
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
            // Capture may finish after the report opens. Bind just once on that transition.
            bool photos=director && director.HasPhotos;
            if (crashPhotosButton && crashPhotosButton.gameObject.activeSelf!=photos)
            {
                crashPhotosButton.gameObject.SetActive(photos);
                var button=(RectTransform)rewards.transform;
                button.anchoredPosition=new Vector2(photos ? -229 : 0,button.anchoredPosition.y);
                BindPhoto();
            }
            bool galleryOpen = director != null && director.IsGalleryOpen;
            dancer?.Tick(Time.unscaledDeltaTime, !galleryOpen && (uiManager == null || !uiManager.ResultsCovered));
            if(layout && safe)
            {
                var area=safe.rect.size;
                float scale=Mathf.Min(area.x/1008f,area.y/1640f);
                if(scale>0 && !Mathf.Approximately(layout.localScale.x,scale))
                    layout.localScale=Vector3.one*scale;
            }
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
                garageGoal.text=scoreManager.GraffitiUnlocked ? $"{scoreManager.MissionLook} AND GRAFFITI KID UNLOCKED" :
                    $"NEW SKIN: {scoreManager.MissionLook}";
            else if(scoreManager && scoreManager.GraffitiUnlocked) garageGoal.text="NEW SKIN: GRAFFITI KID";
            else if(scoreManager && scoreManager.IsMissionCompleted && data.NextLook(false, out fraction) is string progress)
                garageGoal.text = progress;
            else if(scoreManager && scoreManager.Coaching && data.PurchasedUpgrades == 0)
            {
                int price = CasualUpgradeHelper.GetUpgradeCost(1);
                fraction = Mathf.Clamp01((float)data.totalCoins / price);
                garageGoal.text = fraction >= 1f
                    ? "YOUR FIRST UPGRADE IS READY IN THE LOBBY"
                    : $"FIRST UPGRADE  ·  {data.totalCoins:N0} OF {price:N0} COINS";
            }
            else if(CarHunt.Next(data, HighwayZoneDirector.Instance ? HighwayZoneDirector.Instance.ActiveTheme : 0) is int hunted && hunted>=0)
            {
                int done=CarHunt.Times(data,hunted), need=CarHunt.Needed[hunted];
                fraction=(float)done/need;
                garageGoal.text=$"{CarHunt.Cars[hunted].ToUpperInvariant()}  ·  STEAL IT {need-done} MORE TIME{(need-done==1?"":"S")} IN {HighwayZoneDirector.NameOf(CarHunt.MapOf(hunted))}";
            }
            else if(next==null) garageGoal.text="EVERY CAR UNLOCKED";
            else
            {
                fraction=Mathf.Clamp01((float)data.totalCoins/next.UnlockPriceCoins);
                string car=next.VehicleName.ToUpperInvariant();
                garageGoal.text=fraction>=1 ? $"{car} IS READY TO UNLOCK" :
                    $"NEXT CAR: {car}  ·  {data.totalCoins:N0} OF {next.UnlockPriceCoins:N0} COINS";
            }
            goalFraction=Mathf.Clamp01(fraction);
            ShowProgress(showingStats ? reveal : 1f);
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
            // One printed report, with a floating headline and the live photo on top.
            InkPlate.Add(layout,"Report shadow",0,294,954,753,UIManager.Ink,new Vector4(0,9,-9,0),6);
            uiManager.Print(layout,"SpecSheet",0,298,976,788,true);
            InkPlate.Chip(layout,"Headline shadow",0,724,872,116,UIManager.Ink,40);
            var banner=InkPlate.Chip(layout,"Headline",0,733,850,104,UIManager.Gold,40);
            for(int side=-1;side<=1;side+=2)
                for(int stripe=0;stripe<2;stripe++)
                    InkPlate.Chip(banner.transform,"Slash",side*(350+stripe*29),0,55,104,UIManager.Ink,40);
            heading=uiManager.Copy(banner.transform,"",0,0,638,88,70,UIManager.Ink,true);
            tipStrip=InkPlate.Chip(layout,"Next run tip",0,-710,880,72,UIManager.Panel,24).rectTransform;
            InkPlate.Chip(tipStrip,"Tip slash",-403,0,27,72,UIManager.Ice,21);
            retryTip=uiManager.Caption(tipStrip,"",12,0,784,64,30,UIManager.Cream);
            retryTip.textWrappingMode=TextWrappingModes.Normal;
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
            PhotoArt(printFrame,"Tape_Left",-14,141,138,64);
            recordSeal=PhotoArt(printFrame,"Stamp_NewRecord",0,-116,201,81);
            recordSeal.gameObject.SetActive(false);
            if(finalScoreText) finalScoreText.gameObject.SetActive(false);
            if(highScoreText) highScoreText.gameObject.SetActive(false);
            if(coinsEarnedText) coinsEarnedText.gameObject.SetActive(false);
            finalScoreText=uiManager.Copy(layout,"",144,568,551,144,134,UIManager.Ink,true);
            bestStrip=InkPlate.Chip(layout,"Personal best",144,464,554,63,UIManager.Gold,19);
            highScoreText=uiManager.Copy(layout,"",144,464,512,57,39,UIManager.Panel,true);
            InkPlate.Chip(layout,"Payout edge",144,372,479,94,UIManager.Ink,24);
            InkPlate.Chip(layout,"Payout",144,375,464,80,new Color32(76,222,176,255),22);
            Sticker("Coin",-31,375,73);
            coinsEarnedText=uiManager.Copy(layout,"",180,375,332,73,55,UIManager.Ink,true);
            uiManager.Art(layout,"Rule",0,306,875,6,UIManager.Ink,null);
            // Action counts above, technique and timing below.
            string[] labels={"HIJACKS","SMASHES","NEAR MISSES","PERFECTS","BEST CHAIN","AIR TIME"};
            string[] symbols={"Hijack","Smash","Dodge"};
            uiManager.Art(layout,"Detail rule",0,159,856,3,new Color32(181,157,121,255),null);
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*292;
                resultStickers[i]=Sticker(symbols[i],x-84,231,106);
                uiManager.Copy(layout,labels[i],x+52,262,174,46,37,UIManager.Panel,true);
                metrics[i]=uiManager.Copy(layout,"",x+52,204,174,72,68,UIManager.Ink,true);
                uiManager.Copy(layout,labels[i+3],x-54,109,162,48,35,UIManager.Panel,true);
                metrics[i+3]=uiManager.Copy(layout,"",x+84,109,104,54,43,UIManager.Ink,true);
            }
            InkPlate.Chip(layout,"Next unlock",0,5,862,99,UIManager.Ink,20);
            garageGoal=uiManager.Copy(layout,"",0,23,801,51,36,UIManager.Cream,true);
            uiManager.Art(layout,"Progress rail",0,-15,750,16,UIManager.Panel,null);
            goalFill=uiManager.Art(layout,"Progress",0,-15,750,16,new Color32(63,206,163,255),null);
            goalFill.rectTransform.pivot=new Vector2(0,.5f);
            goalFill.rectTransform.anchoredPosition=new Vector2(-375,-15);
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
            PhotoArt(crashPhotosButton.transform,"Icon_Photos",-155,0,65,65);
            var photoLabel=crashPhotosButton.GetComponentInChildren<TextMeshProUGUI>().rectTransform;
            photoLabel.sizeDelta=new Vector2(291,77);
            photoLabel.anchoredPosition=new Vector2(35,0);
            rewardLabel=rewardButton.GetComponentInChildren<TextMeshProUGUI>();
            rewardButton.onClick.AddListener(()=>uiManager.OpenRewards());
            Update();
            reviveAdButton=uiManager.Key(layout,"WATCH AD TO REVIVE",0,-329,433,110,UIManager.Ice,OnReviveClicked,null,35);
            doubleCoinsAdButton=uiManager.Key(layout,"WATCH AD FOR ×2 COINS",0,-329,433,110,UIManager.Ice,OnDoubleCoinsClicked,null,36);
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

        private static RectTransform PhotoArt(Transform parent,string id,float x,float y,float width,float height)
        {
            var art=new GameObject(id,typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            art.rectTransform.SetParent(parent,false);
            art.texture=Resources.Load<Texture2D>("UI/CrashPhotos/"+id);
            art.raycastTarget=false;
            art.enabled=art.texture!=null;
            art.rectTransform.sizeDelta=new Vector2(width,height);
            art.rectTransform.anchoredPosition=new Vector2(x,y);
            return art.rectTransform;
        }

        private void ShowProgress(float amount)
        {
            goalFill.rectTransform.localScale=new Vector3(goalFraction*amount,1,1);
        }

        private RectTransform Sticker(string id,float x,float y,float size)
        {
            var image=new GameObject(id,typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            image.rectTransform.SetParent(layout,false);
            image.rectTransform.anchoredPosition=new Vector2(x,y);
            image.rectTransform.sizeDelta=Vector2.one*size;
            image.raycastTarget=false;
            image.texture=Resources.Load<Texture2D>("Rewards/"+id);
            image.enabled=image.texture!=null;
            return image.rectTransform;
        }

        private void StampStats(float seconds)
        {
            for(int i=0;i<resultStickers.Length;i++)
            {
                float t=Mathf.Clamp01((seconds-.035f-.016f*i)/.16f);
                float rest=1-t;
                float scale=1-rest*rest*rest+1.7f*t*rest*rest;
                resultStickers[i].localScale=Vector3.one*scale;
                resultStickers[i].localRotation=Quaternion.Euler(0,0,(i%2==0 ? -14 : 14)*rest*rest);
            }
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
                bestStrip.color=isNewBest ? UIManager.Gold : UIManager.Panel;
                recordSeal.gameObject.SetActive(isNewBest);
                recordSeal.localScale=Vector3.zero;
                showingStats=true;
                reveal=0f;
                if (isNewBest && dancer == null && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
                {
                    var prefab = HijackHighway.Gameplay.Player.PlayerVisualAnimator.LoadSkin();
                    if (prefab != null) dancer = new RecordDancer(portrait,prefab);
                }
                BindPhoto();
                heading.text=scoreManager.RunEndReason;
                retryTip.text=scoreManager.FailureReason switch
                {
                    CrashFailureReason.MissedCatch => "TAP WHEN A CAR IS INSIDE THE RING",
                    CrashFailureReason.FailedJump => "LINE UP WITH A CAR BEFORE YOU JUMP",
                    CrashFailureReason.OutOfFuel when scoreManager.Coaching => "LOW ON FUEL? RELEASE TO JUMP, THEN TAP A CAR",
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
                        ? (scoreManager.RecordBonus > 0 ? $"NEW BEST  ·  +{scoreManager.RecordBonus:N0} COINS" : "NEW BEST")
                        : $"BEST {scoreManager.PreviousBest:N0} m  ·  {Mathf.Max(1,scoreManager.PreviousBest-scoreManager.CurrentDistanceScore+1):N0} m TO GO";
                    highScoreText.color = isNewBest ? UIManager.Ink : UIManager.Cream;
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
                    if (lbl != null) lbl.text = "WATCH AD FOR ×2 COINS";
                }
            }

            if (reviveAdButton != null)
            {
                bool canRevive = (reviveEarned || RewardedAdService.Available) &&
                    GameSessionManager.Instance && !GameSessionManager.Instance.HasUsedReviveThisRun;
                reviveAdButton.gameObject.SetActive(canRevive);
                reviveAdButton.GetComponentInChildren<TextMeshProUGUI>(true).text=reviveEarned ? "REVIVE FOR FREE" : "WATCH AD TO REVIVE";
                reviveAdButton.interactable = canRevive;
            }

            bool revive=reviveAdButton.gameObject.activeSelf;
            bool bonus=doubleCoinsAdButton.gameObject.activeSelf;
            float row=revive || bonus ? 463 : 334;
            tipStrip.anchoredPosition = new Vector2(0, -row-257);
            ((RectTransform)reviveAdButton.transform).anchoredPosition=new Vector2(revive && bonus?-229:0,-329);
            ((RectTransform)doubleCoinsAdButton.transform).anchoredPosition=new Vector2(revive && bonus?229:0,-329);
            ((RectTransform)rewards.transform).anchoredPosition=new Vector2(crashPhotosButton.gameObject.activeSelf ? -229 : 0,-row);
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
            if(label!=null) label.text="REVIVE FOR FREE";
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
                coinsEarnedText.text = $"+{doubledTotal:N0} COINS  ×2";
            }
            if (doubleCoinsAdButton != null)
            {
                var txt = doubleCoinsAdButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) txt.text = "COINS DOUBLED";
            }
        }

        private IEnumerator PopInRoutine()
        {
            if (canvasGroup != null) { canvasGroup.alpha = 0f; canvasGroup.interactable = false; }
            if (layout != null) layout.anchoredPosition = Vector2.down * 32f;
            StampStats(0f);

            float duration = 0.28f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                StampStats(elapsed);
                float t = Mathf.Clamp01(elapsed / duration);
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
                reveal=t;
                ShowProgress(t);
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
                    float stamp=Mathf.Clamp01((elapsed-.35f)/.32f);
                    float rest=1f-stamp;
                    recordSeal.localScale=Vector3.one*(1f-rest*rest*rest+3f*stamp*stamp*rest);
                    recordSeal.localRotation=Quaternion.Euler(0,0,-9f-12f*rest);
                    for(int i=0;i<stars.Length;i++)
                    {
                        var r=stars[i];
                        r.gameObject.SetActive(elapsed<1);
                        float a=i*2.4f;
                        // Confine the burst to the photo, away from the distance and payout.
                        r.anchoredPosition=new Vector2(-277+Mathf.Cos(a)*(56+t*99),479+Mathf.Sin(a)*t*142-42*elapsed*elapsed);
                        r.localScale=Vector3.one*Mathf.Sin(elapsed*Mathf.PI);
                        r.localRotation=Quaternion.Euler(0,0,t*155);
                    }
                }
                yield return null;
            }
            showingStats=false;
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
