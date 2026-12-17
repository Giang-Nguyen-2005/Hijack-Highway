using System;
using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Systems.Audio;
using HijackHighway.Systems.Monetization;
using HijackHighway.Systems.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace HijackHighway.UI
{
    /// <summary>
    /// Garage preview, comparison and vehicle ownership.
    /// </summary>
    public class ShopView : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public static event Action<string> OnVehicleEquippedChanged;

        [Header("Vehicle Catalog")]
        [SerializeField] private List<VehicleDataSO> vehicleCatalog = new List<VehicleDataSO>();

        [Header("UI Component References")]
        [SerializeField] private TextMeshProUGUI vehicleNameText;
        [SerializeField] private TextMeshProUGUI vehicleStatsText;
        [SerializeField] private TextMeshProUGUI totalCoinsText;
        [SerializeField] private Image vehicleIconImage;

        [Header("Action Buttons")]
        [SerializeField] private Button buyButton;
        [SerializeField] private Button equipButton;
        [SerializeField] private TextMeshProUGUI buyButtonPriceText;

        [Header("Navigation Buttons")]
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button closeButton;

        private TextMeshProUGUI equipButtonText;
        private Button freeCoinsAdButton;
        private float statAge;
        private Vector3 previousStats, targetStats;
        private Image speedBarFill;
        private Image steerBarFill;
        private Image fuelBarFill;
        private RawImage autoIcon;
        private TextMeshProUGUI skillBadgeText;

        private TMP_FontAsset sharedFont;
        private int currentIndex;
        private JsonSaveService saveService;
        private bool isUiConstructed;
        private GarageStage stage;
        private RawImage viewport;
        private RectTransform layout, safe;
        private CanvasGroup garageGroup;
        private float openedAt;
        private TextMeshProUGUI collection, rarity, instruction;
        private bool dragging;
        private int dragPointer;
        private float lastMotion;
        private Color accent;
        private readonly RawImage[] sparks = new RawImage[14];
        private int shownTier;
        private static readonly List<string> captured = new List<string>();
        internal static void RememberCapture(string id)
        {
            if (!string.IsNullOrEmpty(id) && !captured.Contains(id)) captured.Add(id);
        }

        private string InspectHint => stage != null && stage.Zoomed
            ? "DRAG TO INSPECT   /   TAP TO ZOOM OUT" : "DRAG TO ROTATE   /   TAP TO ZOOM";
        private float unlockTime;
        private Vector2 lastSize;
        private string hint;
        public event Action Closed;

        private bool InPreview(PointerEventData e) => stage != null && viewport != null &&
            viewport.gameObject.activeInHierarchy && e.button == PointerEventData.InputButton.Left &&
            RectTransformUtility.RectangleContainsScreenPoint(viewport.rectTransform,e.pressPosition,e.pressEventCamera);

        public void OnPointerClick(PointerEventData e)
        {
            if (dragging || e.dragging || !InPreview(e)) return;
            stage.ToggleZoom();
            hint=InspectHint;
            EndReveal();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (dragging || !InPreview(e)) return;
            e.eligibleForClick=false;
            dragPointer=e.pointerId;
            dragging=true;
            stage.BeginInspect();
            EndReveal();
        }

        public void OnDrag(PointerEventData e)
        {
            if (!dragging || e.pointerId!=dragPointer || stage==null) return;
            var rect=viewport.rectTransform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out var now) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position-e.delta,e.pressEventCamera,out var before)) return;
            var delta=now-before;
            stage.Drag(new Vector2(delta.x/Mathf.Max(1f,rect.rect.width),delta.y/Mathf.Max(1f,rect.rect.height)));
            lastMotion=Time.unscaledTime;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!dragging || e.pointerId!=dragPointer) return;
            dragging=false;
            stage?.EndInspect(Time.unscaledTime-lastMotion<.09f);
        }

        private void OnDisable()
        {
            dragging=false;
            EndReveal();
            if(viewport!=null) viewport.texture=null;
            stage?.Dispose();
            stage=null;
            if (GameSessionManager.Instance != null && gameObject.scene.isLoaded) Closed?.Invoke();
        }

        private void Resize()
        {
            if(safe==null || safe.rect.size==lastSize) return;
            lastSize=safe.rect.size;
            layout.localScale=Vector3.one*Mathf.Min(lastSize.x/1040f,lastSize.y/1720f);
        }

        private readonly TextMeshProUGUI[] readings=new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] differences=new TextMeshProUGUI[3];
        private TextMeshProUGUI garageHint, skillTitle;
        private GameObject skillPlate;
        private Vector3 limits;
        private static readonly Color32[] StatColors = {
            new Color32(48,180,238,255),  // Speed
            new Color32(48,199,143,255),  // Handling
            new Color32(255,164,47,255)   // Fuel
        };

        private Image Stat(UIManager ui,int index,string title,float y)
        {
            ui.Copy(layout,title,-329,y,192,58,37,UIManager.Ink,true).alignment=TextAlignmentOptions.Left;
            ui.Art(layout,title+" outline",-20,y,405,34,UIManager.Ink,null);
            ui.Art(layout,title+" track",-20,y,394,23,new Color32(204,191,163,255),null);
            var bar=ui.Art(layout,title+" value",-20,y,394,23,StatColors[index],null);
            bar.sprite=ui.ArtBarSprite();
            bar.type=Image.Type.Filled;
            bar.fillMethod=Image.FillMethod.Horizontal;
            bar.fillOrigin=0;
            bar.fillAmount=0;
            readings[index]=ui.Copy(layout,"",251,y,112,58,39,UIManager.Ink,true);
            readings[index].alignment=TextAlignmentOptions.Right;
            differences[index]=ui.Copy(layout,"",378,y,110,55,33,UIManager.Panel,true);
            differences[index].alignment=TextAlignmentOptions.Right;
            return bar;
        }

        private void Compare(int index,float value,float baseline,string suffix="")
        {
            readings[index].text=value.ToString("0.##")+suffix;
            var delta=differences[index];
            float change=value-baseline;
            delta.text=baseline<0 ? "" : change.ToString("+0.##;-0.##;=");
            delta.color=Mathf.Abs(change)<.001f ? UIManager.Panel : change>0 ?
                new Color32(0,104,80,255) : new Color32(161,44,29,255);
        }

        public void InitializeDynamicUI(TMP_FontAsset font)
        {
            sharedFont = font;
            EnsureUiAndCatalog();
        }

        private void Awake()
        {
            EnsureUiAndCatalog();
        }

        private void EnsureUiAndCatalog()
        {
            if (vehicleCatalog == null || vehicleCatalog.Count == 0)
            {
                var loaded = Resources.LoadAll<VehicleDataSO>("Data");
                if (loaded != null && loaded.Length > 0)
                {
                    vehicleCatalog = new List<VehicleDataSO>(loaded);
                    vehicleCatalog.Sort((a, b) => a.UnlockPriceCoins.CompareTo(b.UnlockPriceCoins));
                }
            }

            if (isUiConstructed) return;
            isUiConstructed = true;

            if (vehicleNameText == null)
            {
                BuildRuntimeShopPanel();
            }

            if (previousButton != null) previousButton.onClick.AddListener(OnPreviousClicked);
            if (nextButton != null) nextButton.onClick.AddListener(OnNextClicked);
            if (buyButton != null) buyButton.onClick.AddListener(OnBuyClicked);
            if (equipButton != null) equipButton.onClick.AddListener(OnEquipClicked);
            if (closeButton != null) closeButton.onClick.AddListener(() =>
            {
                PlayClick();
                gameObject.SetActive(false);
            });
        }

        private void BuildRuntimeShopPanel()
        {
            var ui=GetComponentInParent<UIManager>(true);
            if(!ui) ui=FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
            if(!ui) { Debug.LogError("Garage requires a UIManager"); isUiConstructed=false; return; }
            ui.InitFront();

            var rect = GetComponent<RectTransform>();
            if (rect == null) rect = gameObject.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var overlayBg = GetComponent<Image>();
            if (overlayBg == null) overlayBg = gameObject.AddComponent<Image>();
            overlayBg.color=UIManager.Ink;
            safe=new GameObject("Safe bounds",typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(transform,false);
            safe.anchorMin=Vector2.zero;
            safe.anchorMax=Vector2.one;
            safe.offsetMin=safe.offsetMax=Vector2.zero;
            safe.gameObject.AddComponent<SafeAreaFitter>();
            layout=new GameObject("Hideout",typeof(RectTransform)).GetComponent<RectTransform>();
            layout.SetParent(safe,false);
            garageGroup = layout.gameObject.AddComponent<CanvasGroup>();
            layout.sizeDelta=new Vector2(1040,1720);
            Resize();
            closeButton=ui.Key(layout,"BACK",-362,793,262,86,UIManager.Panel,null,"Back");
            ui.Copy(layout,"GARAGE",-22,793,314,82,55,new Color32(255,236,199,255),true);
            ui.Print(layout,"Wallet",204,793,72,72);
            totalCoinsText=ui.Copy(layout,"0 COINS",372,793,257,68,38,UIManager.Gold,true);
            ui.Print(layout,"MissionTicket",0,687,763,104,true);
            collection=ui.Copy(layout,"",0,687,620,62,35,UIManager.Ink,true);
            ui.Art(layout,"Studio",0,363,1020,564,UIManager.Panel);
            viewport=new GameObject("Drag to rotate",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            viewport.transform.SetParent(layout,false);
            viewport.rectTransform.sizeDelta=new Vector2(988,561);
            viewport.rectTransform.anchoredPosition=new Vector2(0,363);
            vehicleIconImage=new GameObject("Fallback",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            vehicleIconImage.transform.SetParent(layout,false);
            vehicleIconImage.rectTransform.sizeDelta=new Vector2(470,420);
            vehicleIconImage.rectTransform.anchoredPosition=new Vector2(0,363);
            vehicleIconImage.preserveAspect=true;
            vehicleIconImage.raycastTarget=false;
            instruction=ui.Copy(layout,"",0,42,800,60,33,UIManager.Soft,true);
            ui.Print(layout,"SpecSheet",0,-378,1012,790,true);
            vehicleNameText=ui.Copy(layout,"",0,-54,650,83,70,UIManager.Ink,true);
            ui.Print(layout,"EquippedStroke",0,-135,664,85,true);
            rarity=ui.Copy(layout,"",0,-135,525,54,36,UIManager.Ink,true);
            previousButton=ui.Key(layout,"<",-395,-89,117,107,UIManager.Panel,null,null,69);
            nextButton=ui.Key(layout,">",395,-89,117,107,UIManager.Panel,null,null,69);
            ui.Art(layout,"Rule",0,-447,880,4,UIManager.Ink,null);
            limits=Vector3.one;
            foreach(var v in vehicleCatalog)
                if(v) limits=Vector3.Max(limits,new Vector3(v.BaseSpeed,v.SteerSensitivity,v.MaxFuelDurationSeconds));
            speedBarFill=Stat(ui,0,"SPEED",-220);
            steerBarFill=Stat(ui,1,"HANDLING",-281);
            fuelBarFill=Stat(ui,2,"BASE FUEL",-342);
            garageHint=ui.Copy(layout,"",0,-406,803,54,36,UIManager.Panel,true);
            skillPlate=ui.Art(layout,"Skill ink",-354,-526,122,122,UIManager.Ink).gameObject;
            skillTitle=ui.Copy(layout,"",70,-497,644,56,45,UIManager.Ink,true);
            skillBadgeText=ui.Copy(layout,"",70,-554,644,50,35,UIManager.Panel,true);
            skillTitle.alignment=skillBadgeText.alignment=TextAlignmentOptions.Left;
            autoIcon = new GameObject("AutoSkillIcon",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            autoIcon.transform.SetParent(layout,false);
            autoIcon.raycastTarget = false;
            autoIcon.rectTransform.anchorMin = autoIcon.rectTransform.anchorMax = new Vector2(.5f,.5f);
            autoIcon.rectTransform.sizeDelta=new Vector2(105,105);
            autoIcon.rectTransform.anchoredPosition=new Vector2(-354,-526);
            autoIcon.enabled=false;
            buyButton=ui.Key(layout,"UNLOCK",0,-665,862,125,UIManager.Gold,null,null,49);
            buyButtonPriceText=buyButton.GetComponentInChildren<TextMeshProUGUI>();
            equipButton=ui.Key(layout,"EQUIP",0,-665,862,140,UIManager.Ice,null,null,49);
            equipButtonText=equipButton.GetComponentInChildren<TextMeshProUGUI>();
            freeCoinsAdButton=ui.Key(layout,"WATCH AD   /   +100 COINS",0,-809,614,77,UIManager.Panel,OnFreeCoinsAdClicked,"Coin",30);
        }

        private void OnEnable()
        {
            EnsureUiAndCatalog();
            openedAt = Time.unscaledTime;
            if (garageGroup != null) UIStyleHelper.RevealPanel(layout, garageGroup, openedAt);

            if (ServiceLocator.TryGet<ISaveService>(out var save) && save is JsonSaveService jsonSave)
            {
                saveService = jsonSave;
                int equipped=vehicleCatalog.FindIndex(v=>v!=null && v.VehicleName==jsonSave.Data.equippedVehicleId);
                if(equipped>=0) currentIndex=equipped;
            }
            if(viewport!=null && stage==null && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32))
            {
                var shader=Resources.Load<Shader>("VFX/HighwayPalette");
                if(shader!=null && shader.isSupported) stage=new GarageStage(viewport,shader);
            }
            // Preview captured vehicles without changing the player's equipped ride.
            if (saveService != null)
            {
                for(int i=captured.Count-1;i>=0;i--)
                {
                    string id=captured[i];
                    if (!saveService.Data.unlockedVehicleIds.Contains(id)) { captured.RemoveAt(i); continue; }
                    int bay=vehicleCatalog.FindIndex(v=>v!=null && v.VehicleName==id);
                    if (bay>=0) { currentIndex=bay; break; }
                }
            }
            RefreshDisplay();
        }

        private void Update()
        {
            Resize();
            if (garageGroup != null && garageGroup.alpha < 1f)
                UIStyleHelper.RevealPanel(layout, garageGroup, openedAt);
            if(layout && safe)
            {
                float extra=Mathf.Max(0,safe.rect.height-1720*layout.localScale.y);
                float slide=garageGroup ? (1-garageGroup.alpha)*32 : 0;
                layout.anchoredPosition=Vector2.up*(extra*.24f-slide);
            }
            float dt=Time.unscaledDeltaTime;
            stage?.Tick(dt);
            if(statAge<.5f && speedBarFill && steerBarFill && fuelBarFill)
            {
                statAge=Mathf.Min(.5f,statAge+dt);
                speedBarFill.fillAmount=Mathf.Lerp(previousStats.x,targetStats.x,UIStyleHelper.Entrance(statAge/.34f));
                steerBarFill.fillAmount=Mathf.Lerp(previousStats.y,targetStats.y,UIStyleHelper.Entrance(statAge/.34f));
                fuelBarFill.fillAmount=Mathf.Lerp(previousStats.z,targetStats.z,UIStyleHelper.Entrance(statAge/.34f));
            }
            if (unlockTime<=0 || instruction==null) return;
            unlockTime=Mathf.Max(0f,unlockTime-dt);
            float age=2f-unlockTime;
            float pop=Mathf.Sin(Mathf.Clamp01(age/.42f)*Mathf.PI);
            instruction.transform.localScale=Vector3.one*(1f+.22f*pop);
            if (vehicleNameText!=null) vehicleNameText.transform.localScale=Vector3.one*(1f+.09f*pop);
            if (vehicleIconImage!=null && vehicleIconImage.gameObject.activeSelf)
                vehicleIconImage.transform.localScale=Vector3.one*(1f+.14f*pop);
            for(int i=0;i<sparks.Length;i++)
            {
                var spark=sparks[i];
                if (spark==null) continue;
                float t=Mathf.Clamp01((age-.09f*(i%4))/1.12f);
                bool visible=t>0 && t<1;
                if (spark.gameObject.activeSelf!=visible) spark.gameObject.SetActive(visible);
                if (!visible) continue;
                float a=i*2.39996f;
                float outwards=1f-(1f-t)*(1f-t);
                var r=spark.rectTransform;
                r.anchoredPosition=new Vector2(-36+Mathf.Cos(a)*(138+242*outwards),
                    363f+Mathf.Sin(a)*(70+115*outwards)+48*Mathf.Sin(t*Mathf.PI)-30*t*t);
                r.localRotation=Quaternion.Euler(0,0,90*t+i*23);
                r.localScale=Vector3.one*Mathf.Sin(Mathf.Sqrt(t)*Mathf.PI);
            }
            if (unlockTime<=0) EndReveal();
        }

        private void BeginReveal(bool fromRoad)
        {
            if (instruction==null) return;
            dragging=false;
            unlockTime=2f;
            accent=shownTier==3 ? new Color(1,.74f,.12f) : shownTier==2 ?
                new Color(.81f,.49f,1f) : new Color(.22f,.92f,1f);
            hint=viewport!=null && viewport.gameObject.activeSelf ? "DRAG TO ROTATE   /   TAP TO ZOOM" : "VEHICLE PREVIEW";
            instruction.text=fromRoad ? "CAPTURED   /   ADDED TO GARAGE" : "UNLOCKED   /   READY TO RIDE";
            stage?.Unlock(accent);
            if (ServiceLocator.TryGet<IAudioService>(out var audio) && audio is AudioService sound)
                sound.PlayGarageUnlock();
            var texture=Resources.Load<Texture2D>("Rewards/Spark");
            if (texture==null) return;
            for(int i=0;i<sparks.Length;i++)
            {
                if (sparks[i]==null)
                {
                    var image=new GameObject("Unlock spark",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                    image.transform.SetParent(layout,false);
                    image.raycastTarget=false;
                    image.texture=texture;
                    image.rectTransform.sizeDelta=Vector2.one*(26+9*(i%4));
                    image.gameObject.SetActive(false);
                    sparks[i]=image;
                }
                sparks[i].color=i%3==0 ? Color.white : accent;
            }
        }

        private void EndReveal()
        {
            unlockTime=0;
            foreach(var spark in sparks) if(spark!=null && spark.gameObject.activeSelf) spark.gameObject.SetActive(false);
            if (instruction!=null) { instruction.transform.localScale=Vector3.one; instruction.text=hint; }
            if (vehicleNameText!=null) vehicleNameText.transform.localScale=Vector3.one;
            if (vehicleIconImage!=null) vehicleIconImage.transform.localScale=Vector3.one;
        }

        private void RefreshDisplay()
        {
            if (vehicleCatalog == null || vehicleCatalog.Count == 0) return;
            currentIndex = Mathf.Clamp(currentIndex, 0, vehicleCatalog.Count - 1);

            VehicleDataSO currentVehicle = vehicleCatalog[currentIndex];

            if (vehicleNameText != null) vehicleNameText.text = currentVehicle.VehicleName.ToUpperInvariant();

            if(speedBarFill && steerBarFill && fuelBarFill)
            {
                previousStats=new Vector3(speedBarFill.fillAmount,steerBarFill.fillAmount,fuelBarFill.fillAmount);
                targetStats=new Vector3(Mathf.Clamp01(currentVehicle.BaseSpeed/limits.x),
                    Mathf.Clamp01(currentVehicle.SteerSensitivity/limits.y),Mathf.Clamp01(currentVehicle.MaxFuelDurationSeconds/limits.z));
                statAge=0;
            }

            if (garageHint)
            {
                string equipped=saveService?.Data?.equippedVehicleId;
                VehicleDataSO baseline=null;
                foreach(var ride in vehicleCatalog)
                    if(ride && ride.VehicleName==equipped && ride!=currentVehicle) {baseline=ride;break;}
                Compare(0,currentVehicle.BaseSpeed,baseline ? baseline.BaseSpeed : -1);
                Compare(1,currentVehicle.SteerSensitivity,baseline ? baseline.SteerSensitivity : -1);
                Compare(2,currentVehicle.MaxFuelDurationSeconds,baseline ? baseline.MaxFuelDurationSeconds : -1,"S");
                garageHint.text=baseline ? $"BASE STATS VS. {equipped.ToUpperInvariant()}" : "BASE STATS BEFORE UPGRADES";
            }

            if (skillBadgeText != null)
            {
                var vehicle = currentVehicle.VehiclePrefab != null
                    ? currentVehicle.VehiclePrefab.GetComponent<HijackHighway.Gameplay.Vehicles.BaseVehicle>() : null;
                autoIcon.texture = HijackHighway.Gameplay.Player.PlayerFSM.RideSkill.Icon(vehicle);
                autoIcon.enabled = autoIcon.texture != null;
                skillPlate.SetActive(autoIcon.enabled);
                skillTitle.alignment=skillBadgeText.alignment=autoIcon.enabled ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
                skillTitle.rectTransform.anchoredPosition=new Vector2(autoIcon.enabled?70:0,-497);
                skillBadgeText.rectTransform.anchoredPosition=new Vector2(autoIcon.enabled?70:0,-554);
                bool special=vehicle && vehicle.HasUniqueSkill;
                skillTitle.text=special ? vehicle.SkillDisplayName?.ToUpperInvariant() : "CLASSIC";
                skillBadgeText.text=special ? HijackHighway.Gameplay.Player.PlayerFSM.RideSkill.Hint(vehicle)?.ToUpperInvariant()
                    : "BALANCED RIDE WITHOUT A SPECIAL ABILITY";
            }

            bool isUnlocked = currentVehicle.UnlockPriceCoins <= 0;
            bool isEquipped = false;

            if (saveService != null)
            {
                var data = saveService.Data;
                if (totalCoinsText != null) totalCoinsText.text = $"{data.totalCoins:N0}  COINS";

                isUnlocked = data.unlockedVehicleIds.Contains(currentVehicle.VehicleName) || currentVehicle.UnlockPriceCoins <= 0;
                isEquipped = data.equippedVehicleId == currentVehicle.VehicleName;

                if (isEquipped)
                {
                    buyButton.gameObject.SetActive(false);
                    equipButton.gameObject.SetActive(true);
                    equipButton.interactable = false;
                    if (equipButtonText != null) equipButtonText.text = "EQUIPPED";
                }
                else if (isUnlocked)
                {
                    buyButton.gameObject.SetActive(false);
                    equipButton.gameObject.SetActive(true);
                    equipButton.interactable = true;
                    if (equipButtonText != null) equipButtonText.text = "EQUIP";
                }
                else
                {
                    buyButton.gameObject.SetActive(true);
                    equipButton.gameObject.SetActive(false);
                    bool canAfford = data.totalCoins >= currentVehicle.UnlockPriceCoins;
                    buyButton.interactable = canAfford;
                    if (buyButtonPriceText != null)
                    {
                        buyButtonPriceText.text = canAfford
                            ? $"BUY AND EQUIP   /   {currentVehicle.UnlockPriceCoins:N0} COINS"
                            : $"{currentVehicle.UnlockPriceCoins:N0} COINS   /   NEED {currentVehicle.UnlockPriceCoins-data.totalCoins:N0} MORE";
                    }
                }
            }

            if (dragging) { dragging=false; stage?.EndInspect(false); }
            EndReveal();
            bool preview=stage!=null && stage.Display(currentVehicle.VehiclePrefab);
            if(viewport!=null) viewport.gameObject.SetActive(preview);
            if(vehicleIconImage!=null)
            {
                vehicleIconImage.sprite=currentVehicle.VehicleIcon;
                vehicleIconImage.gameObject.SetActive(!preview && currentVehicle.VehicleIcon!=null);
            }
            if(rarity==null) return;
            int owned=0;
            foreach(var item in vehicleCatalog)
                if(item.UnlockPriceCoins<=0 || (saveService!=null && saveService.Data.unlockedVehicleIds.Contains(item.VehicleName))) owned++;
            collection.text=$"COLLECTION  {owned}/{vehicleCatalog.Count}      /      BAY  {currentIndex+1:00}";
            bool capture=currentVehicle.UnlockTier==VehicleUnlockTier.RodeoCapture;
            int tier=currentVehicle.UnlockPriceCoins<=0 ? 0 : capture ? 1 : currentVehicle.UnlockPriceCoins>=600 ? 3 : 2;
            string tierName=tier==0 ? "COMMON" : tier==1 ? "RARE" : tier==2 ? "EPIC" : "LEGENDARY";
            rarity.color=UIManager.Ink;
            string state=isEquipped ? "EQUIPPED" : isUnlocked ? "OWNED" :
                capture ? $"HIJACK & HOLD {currentVehicle.CaptureHoldSeconds:0.#}S OR BUY" : "SHOP EXCLUSIVE";
            rarity.text=tierName+"   /   "+state;
            shownTier=tier;
            hint=preview ? InspectHint : "VEHICLE PREVIEW";
            unlockTime=0;
            instruction.transform.localScale=Vector3.one;
            instruction.color = UIManager.Soft;
            instruction.text=hint;
            if (isUnlocked && captured.Remove(currentVehicle.VehicleName)) BeginReveal(true);
        }

        private void OnPreviousClicked()
        {
            PlayClick();
            if (vehicleCatalog.Count == 0) return;
            currentIndex = (currentIndex - 1 + vehicleCatalog.Count) % vehicleCatalog.Count;
            RefreshDisplay();
        }

        private void OnNextClicked()
        {
            PlayClick();
            if (vehicleCatalog.Count == 0) return;
            currentIndex = (currentIndex + 1) % vehicleCatalog.Count;
            RefreshDisplay();
        }

        private void OnBuyClicked()
        {
            if (saveService == null || vehicleCatalog.Count == 0) return;
            PlayClick();

            VehicleDataSO targetVehicle = vehicleCatalog[currentIndex];
            var data = saveService.Data;

            if (targetVehicle.UnlockPriceCoins>0 && !data.unlockedVehicleIds.Contains(targetVehicle.VehicleName)
                && data.totalCoins >= targetVehicle.UnlockPriceCoins)
            {
                data.totalCoins -= targetVehicle.UnlockPriceCoins;
                if (!data.unlockedVehicleIds.Contains(targetVehicle.VehicleName))
                {
                    data.unlockedVehicleIds.Add(targetVehicle.VehicleName);
                }
                data.equippedVehicleId = targetVehicle.VehicleName;
                saveService.SaveAll();
                OnVehicleEquippedChanged?.Invoke(targetVehicle.VehicleName);
                RefreshDisplay();
                BeginReveal(false);
            }
        }

        private void OnEquipClicked()
        {
            if (saveService == null || vehicleCatalog.Count == 0) return;
            PlayClick();

            VehicleDataSO targetVehicle = vehicleCatalog[currentIndex];
            if(targetVehicle.UnlockPriceCoins>0 && !saveService.Data.unlockedVehicleIds.Contains(targetVehicle.VehicleName)) return;
            saveService.Data.equippedVehicleId = targetVehicle.VehicleName;
            saveService.SaveAll();
            OnVehicleEquippedChanged?.Invoke(targetVehicle.VehicleName);
            RefreshDisplay();

            gameObject.SetActive(false);
        }

        private void OnFreeCoinsAdClicked()
        {
            if (saveService == null) return;
            PlayClick();

            if (ServiceLocator.TryGet<RewardedAdService>(out var adService))
            {
                adService.ShowRewardedAd("SHOP_FREE_COINS", () =>
                {
                    saveService.Data.totalCoins += 100;
                    saveService.SaveAll();
                    RefreshDisplay();
                });
            }
            else
            {
                saveService.Data.totalCoins += 100;
                saveService.SaveAll();
                RefreshDisplay();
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
