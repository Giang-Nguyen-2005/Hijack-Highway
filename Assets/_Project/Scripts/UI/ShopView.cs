using System;
using System.Collections.Generic;
using HijackHighway.Core;
using HijackHighway.Data;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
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
        private RawImage autoIcon, carSticker, ownershipMark;
        private InkPlate tierBand, skillBacking;
        private TextMeshProUGUI ownership, skillMode;
        private readonly RectTransform[] equippedMarks=new RectTransform[3];
        private readonly InkPlate[] deltaChips=new InkPlate[3];
        private static readonly Color32[] TierPaint={
            new Color32(195,215,231,255),new Color32(87,218,255,255),
            new Color32(207,157,255,255),new Color32(255,207,54,255)
        };
        private float switchAge=1f;
        private int switchSide;
        private TextMeshProUGUI skillBadgeText;

        private TMP_FontAsset sharedFont;
        private int currentIndex;
        private JsonSaveService saveService;
        private bool isUiConstructed;
        private GarageStage stage;
        private RawImage viewport;
        private RectTransform layout, safe;
        private readonly PageBands bands=new();
        private CanvasGroup garageGroup;
        private float openedAt;
        private TextMeshProUGUI collection, rarity, instruction;
        private Button upgradesButton;
        private UIManager owner;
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

        private string huntLocation;
        private string InspectHint => huntLocation + (stage != null && stage.Zoomed
            ? "DRAG TO INSPECT   /   TAP TO ZOOM OUT" : "DRAG TO ROTATE   /   TAP TO ZOOM");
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

        private WalletMotion garageSpend;

        private void OnDisable()
        {
            garageSpend.Finish();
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
            layout.localScale=Vector3.one*SafeAreaFitter.PageScale(lastSize);
            bands.Fit(SafeAreaFitter.ExtraHeight(lastSize,layout.localScale.x));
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
            ui.Copy(layout,title,-329,y,192,56,38,UIManager.Ink,true).alignment=TextAlignmentOptions.Left;
            InkPlate.Chip(layout,title+" rail",-21,y,412,37,UIManager.Ink,10);
            ui.Art(layout,title+" track",-21,y,390,23,new Color32(210,198,174,255),null);
            var bar=ui.Art(layout,title+" value",-21,y,390,23,StatColors[index],null);
            bar.sprite=ui.ArtBarSprite();
            bar.type=Image.Type.Filled;
            bar.fillMethod=Image.FillMethod.Horizontal;
            bar.fillOrigin=0;
            bar.fillAmount=0;
            // Five divisions at a fixed scale. The pointer marks the equipped vehicle.
            for(int j=1;j<5;j++)
                InkPlate.Chip(layout,"Division",-216+78*j,y,10,25,UIManager.Ink,6);
            var mark=InkPlate.Add(layout,"Equipped baseline",0,y,11,45,UIManager.Ink);
            InkPlate.Add(mark.transform,"Paper",0,0,5,39,Color.white);
            equippedMarks[index]=mark.rectTransform;
            readings[index]=ui.Copy(layout,"",247,y,108,56,39,UIManager.Ink,true);
            readings[index].alignment=TextAlignmentOptions.Right;
            deltaChips[index]=InkPlate.Chip(layout,"Difference",375,y,112,46,UIManager.Panel,7);
            differences[index]=ui.Copy(layout,"",375,y,94,48,34,Color.white,true);
            return bar;
        }

        private void Compare(int index,float value,float baseline,string suffix="")
        {
            readings[index].text=value.ToString("0.##")+suffix;
            bool compare=baseline>=0;
            var mark=equippedMarks[index];
            mark.gameObject.SetActive(compare);
            deltaChips[index].gameObject.SetActive(compare);
            var delta=differences[index];
            delta.gameObject.SetActive(compare);
            if(!compare) return;
            mark.anchoredPosition=new Vector2(-216+390*Mathf.Clamp01(baseline/limits[index]),mark.anchoredPosition.y);
            float change=value-baseline;
            delta.text=change.ToString("+0.##;-0.##;=");
            deltaChips[index].color=Mathf.Abs(change)<.005f ? UIManager.Panel : change>0 ?
                new Color32(13,116,91,255) : new Color32(176,50,39,255);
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
            owner=ui;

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
            closeButton=ui.PageHeading(layout,"GARAGE",null);
            totalCoinsText=ui.WalletStamp(closeButton.transform.parent,340,789);
            bands.Add(layout,0,.86f);
            int band=layout.childCount;
            ui.Print(layout,"MissionTicket",-208,687,588,84,true);
            collection=ui.Copy(layout,"",-208,687,470,62,38,UIManager.Ink,true);
            upgradesButton=ui.Key(layout,"UPGRADES",312,687,384,88,UIManager.Gold,()=>{PlayClick();ui.OpenUpgrades();},null,46);
            bands.Add(layout,band,.71f);
            band=layout.childCount;
            InkPlate.Chip(layout,"Studio edge",0,357,1000,570,UIManager.Panel,12);
            InkPlate.Chip(layout,"Studio rim",0,363,986,556,UIManager.Cream,12);
            viewport=new GameObject("Drag to rotate",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            viewport.transform.SetParent(layout,false);
            viewport.rectTransform.sizeDelta=new Vector2(958,544);
            viewport.rectTransform.anchoredPosition=new Vector2(0,363);
            vehicleIconImage=new GameObject("Fallback",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            vehicleIconImage.transform.SetParent(layout,false);
            vehicleIconImage.rectTransform.sizeDelta=new Vector2(470,420);
            vehicleIconImage.rectTransform.anchoredPosition=new Vector2(0,363);
            vehicleIconImage.preserveAspect=true;
            vehicleIconImage.raycastTarget=false;
            // Several district models ship without a standalone VehicleIcon.
            carSticker=new GameObject("Garage sticker",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            carSticker.transform.SetParent(layout,false);
            carSticker.raycastTarget=false;
            carSticker.texture=Resources.Load<Texture2D>("UI/Cars");
            carSticker.rectTransform.sizeDelta=new Vector2(648,446);
            carSticker.rectTransform.anchoredPosition=new Vector2(0,363);
            carSticker.gameObject.SetActive(false);
            bands.Add(layout,band,.48f);
            band=layout.childCount;
            instruction=ui.Caption(layout,"",0,47,902,53,30,UIManager.Soft);
            bands.Add(layout,band,.22f);
            band=layout.childCount;
            ui.Print(layout,"SpecSheet",0,-378,1012,790,true);
            vehicleNameText=ui.Copy(layout,"",0,-53,588,82,68,UIManager.Ink,true);
            // Separate rarity from availability, even before the first capture.
            InkPlate.Chip(layout,"Tier outline",-191,-134,235,65,UIManager.Ink,14);
            tierBand=InkPlate.Chip(layout,"Tier",-191,-134,223,53,UIManager.Soft,12);
            rarity=ui.Copy(layout,"",-191,-134,194,56,38,UIManager.Ink,true);
            InkPlate.Chip(layout,"Ownership",117,-134,385,65,UIManager.Ink,14);
            ownershipMark=ui.Sign(layout,UIManager.Mark.Lock,-30,-134,46);
            ownership=ui.Copy(layout,"",139,-134,275,54,36,UIManager.Cream,true);
            previousButton=ui.Key(layout,"<",-395,-89,117,107,UIManager.Panel,null,null,69);
            nextButton=ui.Key(layout,">",395,-89,117,107,UIManager.Panel,null,null,69);
            ui.Art(layout,"Rule",0,-447,880,4,UIManager.Ink,null);
            limits=Vector3.one;
            foreach(var v in vehicleCatalog)
                if(v) limits=Vector3.Max(limits,new Vector3(v.BaseSpeed,v.SteerSensitivity,v.MaxFuelDurationSeconds));
            speedBarFill=Stat(ui,0,"SPEED",-220);
            steerBarFill=Stat(ui,1,"HANDLING",-281);
            fuelBarFill=Stat(ui,2,"FUEL",-342);
            garageHint=ui.Caption(layout,"",0,-405,860,54,30,UIManager.Panel);
            skillPlate=InkPlate.Chip(layout,"Skill outline",-355,-520,136,124,UIManager.Ink,15).gameObject;
            skillBacking=InkPlate.Chip(skillPlate.transform,"Skill tint",0,0,124,112,UIManager.Panel,13);
            skillTitle=ui.Copy(layout,"",-12,-495,468,54,44,UIManager.Ink,true);
            skillBadgeText=ui.Caption(layout,"",92,-550,676,51,30,UIManager.Panel);
            skillTitle.alignment=skillBadgeText.alignment=TextAlignmentOptions.Left;
            InkPlate.Chip(layout,"Activation",332,-495,187,47,UIManager.Ink,12);
            skillMode=ui.Copy(layout,"",332,-495,158,45,31,UIManager.Gold,true);
            autoIcon = new GameObject("AutoSkillIcon",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            autoIcon.transform.SetParent(skillPlate.transform,false);
            autoIcon.raycastTarget=false;
            autoIcon.rectTransform.sizeDelta=new Vector2(110,110);
            buyButton=ui.Key(layout,"UNLOCK",0,-665,862,125,UIManager.Gold,null,null,49);
            buyButtonPriceText=buyButton.GetComponentInChildren<TextMeshProUGUI>();
            equipButton=ui.Key(layout,"EQUIP",0,-665,862,140,UIManager.Ice,null,null,49);
            equipButtonText=equipButton.GetComponentInChildren<TextMeshProUGUI>();
            bands.Add(layout,band,-.04f);
            band=layout.childCount;
            freeCoinsAdButton=ui.Key(layout,"WATCH AD FOR 100 COINS",0,-799,614,84,UIManager.Panel,OnFreeCoinsAdClicked,"Coin",30);
            freeCoinsAdButton.gameObject.SetActive(RewardedAdService.Available);
            bands.Add(layout,band,-.43f);
            Resize();
        }

        private void OnEnable()
        {
            EnsureUiAndCatalog();
            if (freeCoinsAdButton) freeCoinsAdButton.gameObject.SetActive(RewardedAdService.Available);
            openedAt = Time.unscaledTime;
            if (upgradesButton) upgradesButton.gameObject.SetActive(owner.InLobby);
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
                var offset=garageGroup && garageGroup.alpha<1f
                    ? UIStyleHelper.PanelOffset(UIStyleHelper.PanelProgress(openedAt)) : Vector2.zero;
                layout.anchoredPosition=offset;
            }
            float dt=Time.unscaledDeltaTime;
            garageSpend.Tick(dt);
            stage?.Tick(dt);
            if(switchAge<.32f)
            {
                switchAge=Mathf.Min(.32f,switchAge+dt);
                float t=switchAge/.32f;
                float shift=(1-t)*(1-t)*(1-t);
                float bounce=Mathf.Sin(t*Mathf.PI)*(1-t);
                vehicleNameText.rectTransform.anchoredPosition=new Vector2(switchSide*38*shift,-53);
                skillPlate.transform.localScale=Vector3.one*(1-.19f*shift+.18f*bounce);
                skillPlate.transform.localRotation=Quaternion.Euler(0,0,-switchSide*11*shift);
                if(carSticker.gameObject.activeSelf)
                    carSticker.rectTransform.anchoredPosition=new Vector2(switchSide*70*shift,363+14*bounce);
            }
            if(statAge<.5f && speedBarFill && steerBarFill && fuelBarFill)
            {
                statAge=Mathf.Min(.5f,statAge+dt);
                speedBarFill.fillAmount=Mathf.Lerp(previousStats.x,targetStats.x,UIStyleHelper.Entrance(statAge/.34f));
                steerBarFill.fillAmount=Mathf.Lerp(previousStats.y,targetStats.y,UIStyleHelper.Entrance(Mathf.Clamp01((statAge-.04f)/.34f)));
                fuelBarFill.fillAmount=Mathf.Lerp(previousStats.z,targetStats.z,UIStyleHelper.Entrance(Mathf.Clamp01((statAge-.08f)/.34f)));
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
            accent=TierPaint[shownTier];
            hint=viewport!=null && viewport.gameObject.activeSelf ? InspectHint : "VEHICLE PREVIEW";
            instruction.text=fromRoad ? "NOW IN YOUR GARAGE" : "UNLOCKED AND READY TO RIDE";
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
            if (instruction!=null) { instruction.transform.localScale=Vector3.one; instruction.color=UIManager.Soft; instruction.text=hint; }
            if (vehicleNameText!=null) vehicleNameText.transform.localScale=Vector3.one;
            if (vehicleIconImage!=null) vehicleIconImage.transform.localScale=Vector3.one;
        }

        private void RefreshDisplay(int direction=0)
        {
            if (vehicleCatalog == null || vehicleCatalog.Count == 0) return;
            currentIndex = Mathf.Clamp(currentIndex, 0, vehicleCatalog.Count - 1);

            VehicleDataSO currentVehicle = vehicleCatalog[currentIndex];
            int hunted=CarHunt.IndexOf(currentVehicle.VehicleName);
            int home=hunted<0 ? -1 : CarHunt.MapOf(hunted);
            bool capture=currentVehicle.UnlockTier==VehicleUnlockTier.RodeoCapture;
            int tier=currentVehicle.UnlockPriceCoins<=0 ? 0 : capture ? 1 : currentVehicle.UnlockPriceCoins>=103000 ? 3 : 2;
            var known=saveService ? saveService.Data : null;
            bool isUnlocked=currentVehicle.UnlockPriceCoins<=0 ||
                (known!=null && known.unlockedVehicleIds.Contains(currentVehicle.VehicleName));
            bool isEquipped=known!=null && known.equippedVehicleId==currentVehicle.VehicleName;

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
                Compare(2,currentVehicle.MaxFuelDurationSeconds,baseline ? baseline.MaxFuelDurationSeconds : -1," SEC");
                garageHint.text=baseline ? $"WHITE MARK  /  YOUR {equipped.ToUpperInvariant()}" : "BASE STATS  /  BEFORE UPGRADES";
            }

            if (skillBadgeText != null)
            {
                var vehicle = currentVehicle.VehiclePrefab != null
                    ? currentVehicle.VehiclePrefab.GetComponent<HijackHighway.Gameplay.Vehicles.BaseVehicle>() : null;
                bool special=vehicle && vehicle.HasUniqueSkill;
                var icon=special ? HijackHighway.Gameplay.Player.PlayerFSM.RideSkill.Icon(vehicle) : null;
                bool sticker=!icon && hunted>=0 && carSticker.texture;
                autoIcon.texture=sticker ? carSticker.texture : icon;
                autoIcon.uvRect=sticker ? HuntCard.CutCar(hunted) : new Rect(0,0,1,1);
                autoIcon.rectTransform.sizeDelta=sticker ? new Vector2(116,80) : new Vector2(110,110);
                skillPlate.SetActive(autoIcon.texture!=null);
                skillBacking.color=Color.Lerp(UIManager.Panel,TierPaint[tier],.24f);
                skillMode.text=special ? "AUTO" : "STANDARD";
                skillMode.color=TierPaint[tier];
                skillTitle.text=special ? vehicle.SkillDisplayName?.ToUpperInvariant() : "STREET RIDE";
                skillBadgeText.text=special ? HijackHighway.Gameplay.Player.PlayerFSM.RideSkill.Hint(vehicle)?.ToUpperInvariant()
                    : "NO SPECIAL SKILL";
            }

            if (known!=null)
            {
                var data=known;
                garageSpend.Finish();
                if (totalCoinsText != null) totalCoinsText.text = $"{data.totalCoins:N0}";
                ComicButton.SetKind(equipButton,isEquipped ? ComicKind.PrimaryTick : ComicKind.Ice);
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
                            ? $"BUY FOR {currentVehicle.UnlockPriceCoins:N0} COINS"
                            : $"{currentVehicle.UnlockPriceCoins:N0} COINS  ·  {currentVehicle.UnlockPriceCoins-data.totalCoins:N0} TO GO";
                    }
                }
            }

            if (dragging) { dragging=false; stage?.EndInspect(false); }
            EndReveal();
            bool preview=stage!=null && stage.Display(currentVehicle.VehiclePrefab);
            if(viewport!=null) viewport.gameObject.SetActive(preview);
            if(carSticker)
            {
                bool fallback=!preview && !currentVehicle.VehicleIcon && hunted>=0 && carSticker.texture;
                carSticker.gameObject.SetActive(fallback);
                if(fallback) carSticker.uvRect=HuntCard.CutCar(hunted);
                carSticker.rectTransform.anchoredPosition=new Vector2(0,363);
                switchSide=direction;
                switchAge=direction==0 ? 1f : 0f;
                vehicleNameText.rectTransform.anchoredPosition=new Vector2(0,-53);
                skillPlate.transform.localRotation=Quaternion.identity;
                skillPlate.transform.localScale=Vector3.one;
                if(preview && direction!=0) stage.SelectPose(direction);
            }
            if(vehicleIconImage!=null)
            {
                vehicleIconImage.sprite=currentVehicle.VehicleIcon;
                vehicleIconImage.gameObject.SetActive(!preview && currentVehicle.VehicleIcon!=null);
            }
            if(rarity==null) return;
            int owned=0;
            foreach(var item in vehicleCatalog)
                if(item.UnlockPriceCoins<=0 || (saveService!=null && saveService.Data.unlockedVehicleIds.Contains(item.VehicleName))) owned++;
            collection.text=$"{owned} OF {vehicleCatalog.Count} CARS OWNED";
            shownTier=tier;
            tierBand.color=TierPaint[tier];
            rarity.text=tier==0 ? "COMMON" : tier==1 ? "RARE" : tier==2 ? "EPIC" : "LEGENDARY";
            bool huntable=!isUnlocked && home>=0;
            UIManager.SetSign(ownershipMark,isUnlocked ? UIManager.Mark.Tick :
                huntable ? UIManager.Mark.Pin : UIManager.Mark.Lock);
            ownership.text=isEquipped ? "EQUIPPED" : isUnlocked ? "OWNED" :
                huntable ? $"HIJACK   {CarHunt.Times(known,hunted)} / {CarHunt.Needed[hunted]}" : "LOCKED";
            ownership.color=isEquipped ? UIManager.Ice : UIManager.Cream;
            huntLocation=huntable ? "HUNT IN "+HighwayZoneDirector.NameOf(home)+"   /   " : "";
            hint=preview ? InspectHint : huntLocation+"VEHICLE PREVIEW";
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
            RefreshDisplay(-1);
        }

        private void OnNextClicked()
        {
            PlayClick();
            if (vehicleCatalog.Count == 0) return;
            currentIndex = (currentIndex + 1) % vehicleCatalog.Count;
            RefreshDisplay(1);
        }

        private void OnBuyClicked() => SelectVehicle(true);
        private void OnEquipClicked() => SelectVehicle(false);

        private void SelectVehicle(bool purchase)
        {
            if (!saveService || vehicleCatalog.Count == 0) return;
            PlayClick();
            var vehicle = vehicleCatalog[currentIndex];
            int before=saveService.Data?.totalCoins ?? 0;
            bool saved = saveService.CommitVehicle(vehicle.VehicleName, vehicle.UnlockPriceCoins, purchase);
            RefreshDisplay();
            if (!saved) return;
            if (purchase)
            {
                garageSpend.Spend(totalCoinsText,before,saveService.Data.totalCoins);
                BeginReveal(false);
            }
            else gameObject.SetActive(false);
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
