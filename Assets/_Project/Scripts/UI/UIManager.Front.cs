using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HijackHighway.Core;
using HijackHighway.Gameplay.Player;
using HijackHighway.Gameplay.Managers;
using System.Collections.Generic;

namespace HijackHighway.UI
{
    public partial class UIManager
    {
        private TMP_FontAsset headline, bodyFont;
        private readonly Dictionary<string,Sprite> artwork = new();
        private GameObject wardrobe, tuning, homeHeader, firstUpgradeTag;
        private TextMeshProUGUI lookName, tier, price, status;
        private Button purchase;
        private readonly Image[] samples = new Image[RunnerLooks.All.Length];
        private int preview, confirmed=-1;
        private float celebration;
        private bool bootShown;
        internal static readonly Color Ink = new Color32(10,18,37,255), Panel = new Color32(28,44,74,255),
            Ice = new Color32(91,228,255,255), Gold = new Color32(255,207,54,255), Soft = new Color32(185,207,232,255);

        internal void InitFront()
        {
            if (headline && bodyFont) return;
            TMP_FontAsset FontFor(string name)
            {
                var font=Resources.Load<Font>("HighwayUI/"+name);
                if(!font) return null;
                var asset=TMP_FontAsset.CreateFontAsset(font,64,6,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,1024,1024);
                if(asset) asset.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 ./+->%()!,?:");
                return asset;
            }
            headline=FontFor("BarlowCondensed-ExtraBoldItalic");
            bodyFont=FontFor("Barlow-SemiBold");
        }

        internal void SetHudFont(TextMeshProUGUI label,bool display=true)
        {
            if(!label) return;
            var face=display ? headline : bodyFont;
            if(!face) return;
            label.font=face;
            label.fontSharedMaterial=face.material;
            label.fontStyle=FontStyles.Normal;
            label.characterSpacing=display ? 1 : 0;
            label.raycastTarget=false;
            label.UpdateMeshPadding();
        }

        private readonly Dictionary<string,Sprite> prints=new();
        internal static readonly Color Cream=new Color32(255,236,199,255);

        internal Sprite ArtBarSprite()
        {
            if(!artwork.TryGetValue("BarPixel",out var pixel))
                artwork["BarPixel"]=pixel=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f);
            return pixel;
        }

        internal Image Print(Transform parent,string id,float x,float y,float w,float h,bool stretch=false)
        {
            if(prints.Count==0)
            {
                foreach(var sheet in new[]{"Stickers","Lettering","Paper"})
                    foreach(var item in Resources.LoadAll<Sprite>("HighwayUI/StreetPrint/"+sheet))
                        prints[item.name]=item;
            }
            var image=Art(parent,id,x,y,w,h,Color.white,null);
            if(prints.TryGetValue(id,out var sprite))
            {
                image.sprite=sprite;
                image.preserveAspect=!stretch;
                // Keep the entire inked silhouette on short strips. A fixed slice
                // border can otherwise consume the whole centre of the button.
                if(stretch && sprite.border!=Vector4.zero && h>=240)
                {
                    image.type=Image.Type.Sliced;
                    image.pixelsPerUnitMultiplier=1.5f;
                }
            }
            else
            {
                Debug.LogWarning("Missing StreetPrint sprite: "+id);
                image.color=stretch ? Cream : Color.clear;
            }
            return image;
        }

        private void DisposeFront()
        {
            foreach(var sprite in artwork.Values) if(sprite) Destroy(sprite);
            foreach(var font in new[]{headline,bodyFont})
            {
                if(!font) continue;
                foreach(var atlas in font.atlasTextures) if(atlas) Destroy(atlas);
                Destroy(font.material);
                Destroy(font);
            }
        }

        private RectTransform Box(Transform parent,string id,float x,float y,float w,float h)
        {
            var rect = new GameObject(id,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchoredPosition=new Vector2(x,y);
            rect.sizeDelta=new Vector2(w,h);
            return rect;
        }

        internal Image Art(Transform parent,string id,float x,float y,float w,float h,Color tint,string icon="Tile")
        {
            var img=Box(parent,id,x,y,w,h).gameObject.AddComponent<Image>();
            img.color=tint;
            img.raycastTarget=false;
            if(icon==null) return img;
            if(!artwork.TryGetValue(icon,out var sprite))
            {
                var tex=Resources.Load<Texture2D>("HighwayUI/"+icon);
                if(!tex) return img;
                sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,100,0,
                    SpriteMeshType.FullRect,icon=="Tile"?Vector4.one*26:Vector4.zero);
                artwork.Add(icon,sprite);
            }
            img.sprite=sprite;
            if(icon=="Tile") img.type=Image.Type.Sliced;
            else img.preserveAspect=true;
            return img;
        }

        internal TextMeshProUGUI Copy(Transform parent,string text,float x,float y,float w,float h,float size,Color color,bool display=false)
        {
            var t=Box(parent,"Text",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            var font=display ? headline : bodyFont;
            if(font) t.font=font;
            else if(sharedFont) t.font=sharedFont;
            t.color=color;
            t.alignment=TextAlignmentOptions.Center;
            t.raycastTarget=false;
            t.fontSize=t.fontSizeMax=size;
            t.fontSizeMin=size*.54f;
            t.enableAutoSizing=true;
            t.textWrappingMode=TextWrappingModes.NoWrap;
            t.text=text;
            return t;
        }

        // Shared top rail on the 1000–1040 unit safe layouts. Leave room for the inked ends.
        internal Button PageHeading(Transform parent, string title, UnityEngine.Events.UnityAction back, float y = 789f)
        {
            var key = Key(parent,"BACK",-369,y,242,94,Panel,back,"Back",40);
            Copy(parent,title,-47,y,356,91,65,Cream,true);
            return key;
        }

        internal TextMeshProUGUI WalletStamp(Transform parent, float x, float y)
        {
            var strip=Box(parent,"Wallet strip",x,y,342,98);
            Print(strip,"EquippedStroke",0,0,342,98,true).color=Ink;
            Print(strip,"Wallet",-111,0,68,70);
            return Copy(strip,"0",35,0,206,75,51,Gold,true);
        }

        internal Button Key(Transform parent,string name,float x,float y,float w,float h,Color fill,
            UnityEngine.Events.UnityAction run,string icon=null,float size=36,bool stacked=false)
        {
            var root=Box(parent,name,x,y,w,h);
            bool comic=ComicButton.Available;
            var kind=ComicButton.KindFor(name,fill);
            bool paper=!comic && (fill==Gold || fill==Ice) && w>=300;
            if (!comic && !paper) Art(root,"Depth",0,-7,w,h,Color.Lerp(fill,Ink,.48f));
            var face=comic ? ComicButton.Build(root,kind,w,h)
                : paper ? Print(root,fill==Gold ? "PrimaryButton" : "EquippedStroke",0,0,w,h,true)
                : Art(root,"Face",0,0,w,h,fill);
            face.raycastTarget=true;
            var btn=root.gameObject.AddComponent<Button>();
            btn.targetGraphic=face;
            var palette=btn.colors;
            palette.disabledColor=comic || paper ? new Color(.86f,.86f,.86f,.93f) : new Color(.66f,.71f,.79f,1);
            btn.colors=palette;
            btn.navigation=new Navigation {mode=Navigation.Mode.None};
            root.gameObject.AddComponent<JuicyButtonAnimator>();
            if(run!=null) btn.onClick.AddListener(run);
            bool bright=comic ? ComicButton.Bright(kind) : fill==Gold || fill==Ice;
            var fg=bright ? Ink : Cream;
            if(comic && kind==ComicKind.Back) icon=null; // the arrow is part of the shape
            bool compact = !stacked && icon != null && (icon=="Hood" || w < 1.55f*h);
            float inset=paper ? Mathf.Min(54,w*.09f) : Mathf.Min(16f,w*.1f);
            float left=comic && kind==ComicKind.Back ? w*.27f : inset;
            float right=comic && (kind==ComicKind.Primary || kind==ComicKind.Ice)
                ? Mathf.Min(w*.18f,h*.85f) : inset;
            float labelY=stacked ? -46 : compact ? -h*.19f : paper && fill==Gold ? h*.064f : 0;
            if(icon!=null)
            {
                float n=stacked ? 80 : compact ? Mathf.Min(w*.5f,h*.38f) : Mathf.Min(h*.49f,62);
                float iconX=stacked || compact ? 0 : -w*.5f+inset+n*.5f;
                Art(root,icon,iconX,stacked?25:compact?h*.18f:0,n,n,bright?Ink:Ice,icon);
                if (!stacked && !compact) left=inset+n+12f;
            }
            var label=Copy(root,name,(left-right)*.5f,labelY,Mathf.Max(24,w-left-right),
                stacked?58:compact?h*.34f:h-12,size,fg,true);
            label.fontStyle |= FontStyles.UpperCase;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return btn;
        }

        private readonly RectTransform[] navMotion=new RectTransform[6];
        private RectTransform playMotion, playArrow, ticketMotion, balanceStrip;
        private bool openingCover;
        private float bagClearance;

        private void AnimateHome(float dt)
        {
            if(openingCover) return;
            entrance=Mathf.Min(.88f,entrance+dt);
            float now=Time.unscaledTime;
            float Intro(float delay,float length)=> Mathf.Clamp01((entrance-delay)/length);
            float Pop(float t)=>UIStyleHelper.Entrance(t)+.067f*Mathf.Sin(t*Mathf.PI);
            titleGroup.alpha=Mathf.Clamp01(entrance*7);
            titleGroup.interactable=entrance>.35f;
            dock.anchoredPosition=Vector2.zero;
            if(!homeHeader.activeSelf) return;
            float logo=Intro(0,.39f);
            bagClearance=Mathf.MoveTowards(bagClearance,lobby!=null && lobby.ShowingBag ? 1f : 0f,dt*3.6f);
            float lift=Mathf.SmoothStep(0,1,bagClearance);
            logoGroupRect.anchoredPosition=new Vector2(0,566+56*lift+112*(1-UIStyleHelper.Entrance(logo))+4*Mathf.Sin(now*1.85f));
            logoGroupRect.localScale=Vector3.one*(1-.31f*lift)*(.72f+.28f*UIStyleHelper.Entrance(logo)+.07f*Mathf.Sin(Mathf.PI*logo));
            logoGroupRect.localRotation=Quaternion.Euler(0,0,-3f+6*(1-logo));
            ticketMotion.anchoredPosition=new Vector2(-720*(1-UIStyleHelper.Entrance(Intro(.09f,.34f))),-290);
            float cue=Mathf.Clamp01((now%3.2f)/.68f);
            float beat=Mathf.Sin(cue*2*Mathf.PI)*Mathf.Sin(cue*Mathf.PI);
            playMotion.localScale=Vector3.one*Pop(Intro(.14f,.37f));
            playArrow.anchoredPosition=new Vector2(360+24*beat,14);
            playLabel.transform.localScale=Vector3.one*(1+.032f*beat);
            for(int i=0;i<navMotion.Length;i++)
            {
                float t=Intro(.22f+i*.064f,.3f);
                navMotion[i].localScale=Vector3.one*Pop(t);
                navMotion[i].localRotation=Quaternion.Euler(0,0,(1-t)*(i%2==0?-8f:8f));
            }
        }

        private TextMeshProUGUI DockItem(string id,string label,int column,bool large,UnityEngine.Events.UnityAction click)
        {
            var pivot=Box(dock,id+" Motion",large?-358+column*279:439,large?-686:-574-column*106,large?276:143,large?293:105);
            navMotion[large?column:3+column]=pivot;
            var r=Box(pivot,id,0,0,pivot.sizeDelta.x,pivot.sizeDelta.y);
            var hit=r.gameObject.AddComponent<Image>();
            hit.color=Color.clear;
            var btn=r.gameObject.AddComponent<Button>();
            btn.transition=Selectable.Transition.None;
            btn.navigation=new Navigation {mode=Navigation.Mode.None};
            btn.onClick.AddListener(click);
            r.gameObject.AddComponent<JuicyButtonAnimator>();
            float n=large?203:88;
            var pic=Print(r,id,0,large?39:0,large?247:n,n);
            pic.rectTransform.localRotation=Quaternion.Euler(0,0,column==1?0:column==0?4:-4);
            if(!large) return Copy(r,"",51,24,44,41,29,Gold,true);
            Copy(r,label,2,-99,274,77,61,Ink,true);
            return Copy(r,label,0,-93,274,77,61,Cream,true);
        }

        private void BuildFront()
        {
            homeHeader=Box(titleLayout,"Home",0,0,1040,1720).gameObject;
            var home=homeHeader.transform;
            titleWalletText=WalletStamp(titleLayout,147,789);
            balanceStrip=(RectTransform)titleWalletText.transform.parent;
            Print(home,"EquippedStroke",-280,789,424,105,true).color=Ink;
            Print(home,"Best",-402,789,73,76);
            titleBestText=Copy(home,"",-235,789,227,79,54,Cream,true);
            var settings=Box(home,"Settings",431,789,123,111);
            Art(settings,"Gear shadow",0,0,101,98,Ink);
            var gear=Print(settings,"Settings",0,0,77,77);
            var touch=settings.gameObject.AddComponent<Image>();
            touch.color=Color.clear;
            var settingsBtn=settings.gameObject.AddComponent<Button>();
            settingsBtn.targetGraphic=gear;
            settings.gameObject.AddComponent<JuicyButtonAnimator>();
            settingsBtn.onClick.AddListener(()=>{PlayClick();RefreshSettingsLabels();OpenSettingsPanel();});
            logoGroupRect=Box(home,"Wordmark",0,546,888,359);
            Print(logoGroupRect,"HijackHighway",0,0,866,355,true);
            ticketMotion=Box(dock,"Mission",-720,-290,786,96);
            ticketMotion.localRotation=Quaternion.Euler(0,0,1.7f);
            Print(ticketMotion,"MissionTicket",0,0,774,95,true);
            titleMissionText=Copy(ticketMotion,"",0,0,677,69,44,Ink,true);
            playMotion=Box(dock,"Play Motion",0,-436,1018,218);
            var play=Key(playMotion,"START HEIST",0,0,1018,218,Gold,()=>{
                if(!leaving && GameSessionManager.Instance && GameSessionManager.Instance.CurrentState==SessionState.WaitingToStart)
                    StartCoroutine(StartHeist());
            },null,127);
            playLabel=play.GetComponentInChildren<TextMeshProUGUI>();
            playLabel.rectTransform.anchoredPosition=new Vector2(-65,14);
            playLabel.rectTransform.sizeDelta=new Vector2(696,163);
            playArrow=Art(play.transform,"Go",360,14,103,103,Ink,"Go").rectTransform;
            play.transform.localRotation=Quaternion.Euler(0,0,3.2f);
            DockItem("Shop","SHOP",0,true,OpenLooks);
            DockItem("Garage","GARAGE",1,true,()=>{PlayClick();OpenShop();});
            var upgradeLabel=DockItem("Upgrades","UPGRADES",2,true,()=>{PlayClick(); Page(tuning); RefreshTitleStats();});
            firstUpgradeTag=Print(upgradeLabel.transform.parent,"MissionTicket",0,124,234,62,true).gameObject;
            Copy(firstUpgradeTag.transform,"READY",0,0,168,44,35,Ink,true);
            firstUpgradeTag.SetActive(false);
            Art(dock,"Divider",352,-689,4,268,Cream,null);
            rewardLabel=DockItem("Daily","DAILY",0,false,OpenRewards);
            medalLabel=DockItem("Medals","MEDALS",1,false,()=>ShowRewards(true));
            DockItem("Stunts","STUNTS",2,false,OpenStunts);
            tuning=Box(titleLayout,"Upgrades",0,0,1040,1720).gameObject;
            var u=tuning.transform;
            Art(u,"Cover",0,-60,1040,1550,Ink,null);
            PageHeading(u,"UPGRADES",Home);
            BuildTuning(u);
            tuning.SetActive(false);
            BuildWardrobe();
        }

        private float pageEntered;
        private RectTransform pagePanel;
        private void Page(GameObject page)
        {
            balanceStrip.anchoredPosition=new Vector2(page?325:147,789);
            dock.gameObject.SetActive(page==null);
            homeHeader.SetActive(page==null);
            wardrobe.SetActive(page==wardrobe);
            tuning.SetActive(page==tuning);
            if(pagePanel) pagePanel.anchoredPosition=Vector2.zero;
            pagePanel=page ? (RectTransform)page.transform : null;
            if (page)
            {
                page.transform.SetAsLastSibling();
                pageEntered=Time.unscaledTime;
                pagePanel.anchoredPosition=Vector2.down*64;
            }
        }

        private void Home()
        {
            PlayClick();
            if(wardrobe.activeSelf) lobby?.PreviewLook(RunnerLooks.Selected,false);
            Page(null);
            RefreshTitleStats();
            entrance=.15f;
        }

        private void BuildWardrobe()
        {
            wardrobe=Box(titleLayout,"Skin shop",0,0,1040,1720).gameObject;
            var w=wardrobe.transform;
            PageHeading(w,"SKIN SHOP",Home);
            var drag=Art(w,"Spin",0,254,1024,956,Color.clear,null);
            drag.raycastTarget=true;
            drag.gameObject.AddComponent<LookDrag>().rotate=a=>lobby?.RotateLook(a);
            Art(w,"Hint",0,-156,398,62,Ink);
            Copy(w,"DRAG TO ROTATE",0,-156,368,58,29,Soft);
            Key(w,"<",-418,272,128,132,Panel,()=>SelectLook(preview-1),null,72);
            Key(w,">",418,272,128,132,Panel,()=>SelectLook(preview+1),null,72);
            Art(w,"Rail",0,-525,1032,620,Ink);
            tier=Copy(w,"",0,-262,940,56,31,Gold);
            lookName=Copy(w,"",0,-349,930,119,94,Color.white,true);
            for(int i=0;i<samples.Length;i++)
            {
                int j=i;
                float step=Mathf.Min(190f,1010f/samples.Length);
                float x=(i-(samples.Length-1)*.5f)*step;
                var slot=Key(w,(i+1).ToString("00"),x,-486,Mathf.Min(163f,step-10f),120,Panel,()=>SelectLook(j),"Hood",35);
                slot.transform.Find("Hood").GetComponent<Image>().color=RunnerLooks.All[i].accent;
                samples[i]=Art(w,"Selected",x,-559,Mathf.Min(120f,step-20f),8,Ice,null);
            }
            status=Copy(w,"",0,-622,920,72,36,Soft);
            status.fontStyle=FontStyles.UpperCase;
            purchase=Key(w,"EQUIP",0,-748,928,138,Gold,BuyLook,null,54);
            price=purchase.GetComponentInChildren<TextMeshProUGUI>();
            wardrobe.SetActive(false);
        }

        private void OpenLooks()
        {
            Page(wardrobe);
            SelectLook(RunnerLooks.Selected);
        }

        private void SelectLook(int index)
        {
            PlayClick();
            confirmed=-1;
            celebration=0;
            lookName.transform.localScale=Vector3.one;
            preview=(index+samples.Length)%samples.Length;
            lobby?.PreviewLook(preview,true);
            ShowPrice();
        }

        private void ShowPrice()
        {
            var data=RunnerLooks.Save?.Data;
            var item=RunnerLooks.All[preview];
            lookName.text=item.title.ToUpperInvariant();
            tier.text=item.tier.ToUpperInvariant();
            tier.color=item.accent;
            for(int i=0;i<samples.Length;i++) samples[i].enabled=i==preview;
            bool available=data!=null && lobby!=null && rooftop.enabled && rooftop.texture==lobby.Output &&
                RunnerLooks.Prefab(preview);
            bool owned=available && data.ownedLooks.Contains(item.id);
            bool equipped=owned && data.equippedLook==item.id;
            int missing=available ? item.price-data.totalCoins : 0;
            status.color=equipped ? Ice : Soft;
            purchase.interactable=available && !equipped && (owned || missing<=0);
            ComicButton.SetKind(purchase,equipped ? ComicKind.PrimaryTick : ComicKind.Primary);
            price.text=!available ? "UNAVAILABLE" : equipped ? "EQUIPPED" : owned ? "EQUIP" :
                confirmed==preview ? $"CONFIRM   /   {item.price:N0} COINS" : $"BUY   /   {item.price:N0} COINS";
            status.text=!available ? "Preview unavailable" : owned ? "In your collection" :
                item.id=="scout" && confirmed!=preview ? "FREE AT 1,000 M BEST   /   OR BUY NOW" :
                confirmed==preview ? "TAP AGAIN TO BUY AND EQUIP" :
                data.NextLook(false, item.id) ?? (missing>0 ? $"NEED {missing:N0} MORE COINS" : "COSMETIC ONLY");
        }

        private void BuyLook()
        {
            var save=RunnerLooks.Save;
            if(save?.Data==null || !purchase.interactable) return;
            var item=RunnerLooks.All[preview];
            PlayClick();
            bool owned=save.Data.ownedLooks.Contains(item.id);
            if(!owned && confirmed!=preview) { confirmed=preview; ShowPrice(); return; }
            confirmed=-1;
            if(!save.CommitLook(item.id,item.price))
            {
                ShowPrice();
                status.text="Purchase failed. No coins spent.";
                lobby?.Shrug();
                return;
            }
            var rider=FindFirstObjectByType<PlayerVisualAnimator>();
            if(!rider) rider=FindFirstObjectByType<PlayerVisualAnimator>(FindObjectsInactive.Include);
            if(rider) rider.RefreshLook();
            RefreshTitleStats();
            ShowPrice();
            if(!owned)
            {
                status.text="UNLOCKED   /   ADDED TO YOUR COLLECTION";
                ShowPrize("SKIN UNLOCKED",item.title.ToUpperInvariant(),item.tier+"  /  EQUIPPED");
            }
            celebration=.65f;
            lobby?.Cheer();
        }

        private void TickFront(float dt)
        {
            if (celebration>0)
            {
                celebration=Mathf.Max(0,celebration-dt);
                lookName.transform.localScale=Vector3.one*(1+.14f*Mathf.Sin(Mathf.PI*celebration/.65f));
            }
        }

        private System.Collections.IEnumerator BootFront()
        {
            bootShown=true;
            openingCover=true;
            var overlay=Art(mainTitleOverlay.transform,"Launch",0,0,0,0,Ink,null);
            overlay.raycastTarget=true;
            var full=overlay.rectTransform;
            full.anchorMin=Vector2.zero; full.anchorMax=Vector2.one;
            var group=full.gameObject.AddComponent<CanvasGroup>();
            var board=Box(full,"City",0,0,1040,1720);
            board.localScale=Vector3.one*Mathf.Min(full.rect.width/1040,full.rect.height/1720);
            Print(board,"HijackHighway",0,312,770,476);
            for(int i=0;i<13;i++)
            {
                float h=65+((17*i+13)%9)*19;
                float x=(i-6)*68;
                Art(board,"Block",x,-211+h*.5f,63,h,Panel,null);
                for(int j=0;j<3;j++)
                    Art(board,"Light",x-18+j*17,-233+h,9,12,(i+j)%4==0?Gold:Ice,null);
            }
            Art(board,"Road",0,-231,912,24,Panel,null);
            var bar=Art(board,"Progress",-456,-231,0,16,Ice,null).rectTransform;
            bar.pivot=new Vector2(0,.5f);
            var cab=Art(board,"Getaway",-383,-171,158,79,Color.white,"Cab").rectTransform;
            var label=Copy(board,"PREPARING THE GARAGE",0,-361,926,88,48,Cream,true);
            Copy(board,"RELEASE TO JUMP   /   TAP TO HIJACK",0,-670,980,86,35,Ice);
            float progress=0;
            float start=Time.realtimeSinceStartup;
            while(progress<1 && mainTitleOverlay.activeSelf && Time.realtimeSinceStartup-start < 4f)
            {
                float limit=rides==null ? .35f : rideDirty ? .72f : 1f;
                progress=Mathf.MoveTowards(progress,limit,Time.unscaledDeltaTime*1.1f);
                bar.sizeDelta=new Vector2(progress*912,16);
                cab.anchoredPosition=new Vector2(Mathf.Lerp(-383,383,progress),-171+3*Mathf.Sin(progress*32));
                if(progress>.72f) label.text="READY TO ROLL";
                yield return null;
            }
            openingCover=false;
            entrance=0;
            while(group.alpha>0 && mainTitleOverlay.activeSelf)
            {
                group.alpha=Mathf.Max(0,group.alpha-Time.unscaledDeltaTime*5);
                yield return null;
            }
            Destroy(full.gameObject);
        }
    }
}
