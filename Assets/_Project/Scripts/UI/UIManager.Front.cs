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
        private readonly InkPlate[] samples = new InkPlate[RunnerLooks.All.Length];
        private readonly RawImage[] lookMarks = new RawImage[RunnerLooks.All.Length];
        private readonly RectTransform[] lookTags = new RectTransform[RunnerLooks.All.Length];
        private InkPlate lookTierBand, lookProgress;
        private TextMeshProUGUI lookCount,lookState;
        private RawImage lookStateIcon;
        private float lookAge=1f;
        private int lookDirection;
        private int preview, confirmed=-1;
        private float celebration;
        // Returning to the lobby reloads the scene, but is not a new app launch.
        private static bool bootShown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLaunchArt() => bootShown=false;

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
                if(asset) asset.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 ./+->%()!,?:&'·×‹›");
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
            label.fontStyle &= FontStyles.UpperCase;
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
            DisposeLobby();
            foreach(var sprite in artwork.Values) if(sprite) Destroy(sprite);
            if(badgeDisc) Destroy(badgeDisc);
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
            t.overflowMode=TextOverflowModes.Ellipsis;
            t.text=text;
            return t;
        }

        // Upright lettering for instructions. Keep the italic face for headlines and actions.
        internal TextMeshProUGUI Caption(Transform parent,string text,float x,float y,float w,float h,float size,Color color)
        {
            var label=Copy(parent,text,x,y,w,h,size,color);
            label.fontStyle=FontStyles.UpperCase;
            label.fontSizeMin=Mathf.Min(size,Mathf.Max(24f,size*.66f));
            return label;
        }

        // Shared top rail on the 1000–1040 unit safe layouts. Leave room for the inked ends.
        internal Button PageHeading(Transform parent, string title, UnityEngine.Events.UnityAction back, float y = 789f)
        {
            var top = Box(parent,"Top",0,0,1040,1720);
            // Garage and Rewards have independent safe roots, not the lobby's lift.
            if(titleLayout && parent.parent==titleLayout)
            {
                headings.Add(top);
                top.anchoredPosition=Vector2.up*lift*.78f;
            }
            InkPlate.Add(top,"Ink",0,y+881,4000,1990,Ink,default,-60f);
            InkPlate.Add(top,"Red",0,y+890,4000,1990,new Color32(232,51,44,255),default,-60f);
            var key = Key(top,"BACK",-385,y,242,94,Panel,back,"Back",40);
            Inked(Copy(top,title,-50,y,384,110,86,Cream,true)).rectTransform.localRotation=Quaternion.Euler(0,0,2.5f);
            return key;
        }

        private readonly List<RectTransform> headings=new List<RectTransform>();

        internal TextMeshProUGUI WalletStamp(Transform parent, float x, float y)
        {
            var strip=Box(parent,"Wallet strip",x,y,342,98);
            InkPlate.Chip(strip,"Edge",0,0,306,96,Panel);
            InkPlate.Chip(strip,"Chip",0,0,296,86,Plate);
            Sign(strip,Mark.Coin,-98,0,82);
            return Copy(strip,"0",36,0,186,72,50,Gold,true);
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
            // Plain faces have identical ink margins. Only the stamped state has a leading glyph.
            float right=inset;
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
            if(comic && icon==null && !stacked && kind!=ComicKind.Back)
                root.GetComponent<ComicButton>().BindLabel(label);
            label.fontStyle |= FontStyles.UpperCase;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return btn;
        }

        private readonly RectTransform[] navMotion=new RectTransform[4];
        private RectTransform playMotion, playArrow, ticketMotion, balanceStrip;
        private bool openingCover;

        private RectTransform rewardBadge;
        private Texture2D badgeDisc;
        // A red disc with a cream ring and an ink line, for the number of rewards that wait.
        private RectTransform Badge(Transform parent,float x,float y,float size,out TextMeshProUGUI number)
        {
            const int n=96;
            if(!badgeDisc)
            {
                var pixels=new Color32[n*n];
                var red=(Color)new Color32(232,52,44,255);
                for(int i=0;i<pixels.Length;i++)
                {
                    float r=new Vector2(i%n-47.5f,i/n-47.5f).magnitude;
                    var c=Color.Lerp(Color.Lerp(red,Cream,Mathf.Clamp01(r-33)),Ink,Mathf.Clamp01(r-39.5f));
                    c.a=Mathf.Clamp01(47-r);
                    pixels[i]=c;
                }
                badgeDisc=new Texture2D(n,n,TextureFormat.RGBA32,false) {name="Badge",wrapMode=TextureWrapMode.Clamp};
                badgeDisc.SetPixels32(pixels);
                badgeDisc.Apply(false,true);
                artwork["Badge"]=Sprite.Create(badgeDisc,new Rect(0,0,n,n),Vector2.one*.5f);
            }
            var disc=Art(parent,"Badge",x,y,size,size,Color.white,null);
            disc.sprite=artwork["Badge"];
            number=Copy(disc.transform,"",-1,1,size*.7f,size*.62f,size*.56f,Color.white,true);
            return disc.rectTransform;
        }

        private void BuildFront()
        {
            titleWalletText=WalletStamp(titleLayout,340,789);
            balanceStrip=(RectTransform)titleWalletText.transform.parent;
            BuildHome();
            BuildMaps();
            tuning=Box(titleLayout,"Upgrades",0,0,1040,1720).gameObject;
            var u=tuning.transform;
            PaperGround(u);
            PageHeading(u,"UPGRADES",()=>{Home();OpenShop();});
            BuildTuning(u);
            tuning.SetActive(false);
            BuildWardrobe();
            Page(null);
        }

        private WalletMotion titleSpend;
        private float pageEntered;
        private RectTransform pagePanel;
        private CanvasGroup pageFade;
        private void Page(GameObject page)
        {
            titleSpend.Finish();
            ResetTuningPulse();
            balanceStrip.gameObject.SetActive(page==wardrobe || page==tuning);
            dock.gameObject.SetActive(page==null);
            homeHeader.SetActive(page==null);
            wardrobe.SetActive(page==wardrobe);
            tuning.SetActive(page==tuning);
            mapPage.SetActive(page==mapPage);
            if(pagePanel) PlacePage(1f);
            pagePanel=page ? (RectTransform)page.transform : null;
            if (page)
            {
                page.transform.SetAsLastSibling();
                balanceStrip.SetAsLastSibling();
                if(!page.TryGetComponent(out pageFade)) pageFade=page.AddComponent<CanvasGroup>();
                pageEntered=Time.unscaledTime;
                PlacePage(0f);
            }
        }

        private void PlacePage(float t)
        {
            var offset=UIStyleHelper.PanelOffset(t);
            pagePanel.anchoredPosition=offset;
            pageFade.alpha=UIStyleHelper.Entrance(t);
            pageFade.interactable=t>=.45f;
            if(balanceStrip)
                balanceStrip.anchoredPosition=new Vector2(340,789+lift*.78f)+offset;
        }

        private void Home()
        {
            PlayClick();
            if(wardrobe.activeSelf) lobby?.PreviewLook(RunnerLooks.Selected,false);
            Page(null);
            RefreshTitleStats();
            entrance=.15f;
        }

        // Fixed atlas cells keyed by id so changing the catalog order never swaps portraits.
        private static int LookCell(string id) => id switch
        {
            "graffiti"=>0, "scout"=>1, "chicken"=>2, "rabbit"=>3,
            "rogue"=>4, "ember"=>5, "kitsune"=>6, "skyfang"=>7, _=>-1
        };

        private void BuildWardrobe()
        {
            wardrobe=Box(titleLayout,"Skin shop",0,0,1040,1720).gameObject;
            var w=wardrobe.transform;
            PageHeading(w,"SKINS",Home);
            int band=w.childCount;
            var drag=Art(w,"Spin",0,234,1024,872,Color.clear,null);
            drag.raycastTarget=true;
            drag.gameObject.AddComponent<LookDrag>().rotate=a=>lobby?.RotateLook(a);

            InkPlate.Chip(w,"Collection edge",-344,588,300,79,Ink);
            InkPlate.Chip(w,"Collection",-344,588,287,66,Gold);
            lookCount=Copy(w,"",-344,588,246,58,38,Ink,true);
            InkPlate.Chip(w,"Spin hint",0,-152,380,61,Ink);
            Caption(w,"DRAG TO ROTATE",0,-152,338,54,30,Cream);
            Key(w,"<",-418,270,128,132,Panel,()=>SelectLook(preview-1),null,72);
            Key(w,">",418,270,128,132,Panel,()=>SelectLook(preview+1),null,72);

            // Extend the navy backdrop below tall safe areas. The character and rotation area stay clear.
            InkPlate.Add(w,"Wardrobe edge",0,-1202,2500,2000,Panel,default,-29);
            InkPlate.Add(w,"Wardrobe navy",0,-1213,2500,2000,Ink,default,-29);
            menuBands.Add(w,band,.78f);
            band=w.childCount;
            InkPlate.Chip(w,"Tier rim",-152,-256,306,76,Panel,14);
            lookTierBand=InkPlate.Chip(w,"Tier",-152,-256,294,64,Soft,14);
            tier=Copy(w,"",-152,-256,254,58,40,Ink,true);
            InkPlate.Chip(w,"Ownership",149,-256,312,76,Panel,14);
            lookStateIcon=Sign(w,Mark.Lock,49,-256,49);
            lookState=Copy(w,"",175,-256,202,56,38,Cream,true);
            menuBands.Add(w,band,.54f);
            band=w.childCount;
            lookName=Copy(w,"",0,-349,834,104,87,Cream,true);

            menuBands.Add(w,band,.34f);
            band=w.childCount;
            var sheet=Resources.Load<Texture2D>("UI/LookTags");
            float step=Mathf.Min(176f,992f/samples.Length);
            float width=step-10;
            for(int i=0;i<samples.Length;i++)
            {
                int j=i;
                float x=(i-(samples.Length-1)*.5f)*step;
                var slot=Box(w,"Skin "+RunnerLooks.All[i].id,x,-482,step,148);
                Tap(slot,()=>SelectLook(j));
                InkPlate.Chip(slot,"Tag outline",0,-4,width,132,Panel,9);
                samples[i]=InkPlate.Chip(slot,"Tag",0,0,width-10,115,Panel,9);
                int cell=LookCell(RunnerLooks.All[i].id);
                float size=Mathf.Min(102,width-11);
                if(sheet && cell>=0)
                {
                    var cut=new Rect(cell%4*.25f,cell<4 ? .5f : 0f,.25f,.5f);
                    lookTags[i]=Picture(slot,"Emblem",sheet,cut,0,4,size,size).rectTransform;
                }
                else lookTags[i]=Art(slot,"Hood",0,4,size*.78f,size*.78f,RunnerLooks.All[i].accent,"Hood").rectTransform;
                lookMarks[i]=Sign(slot,Mark.Lock,width*.29f,-43,43);
            }
            menuBands.Add(w,band,.06f);
            band=w.childCount;
            status=Caption(w,"",0,-608,927,65,34,Soft);
            var track=InkPlate.Chip(w,"Free unlock",0,-653,704,17,new Color32(59,78,108,255),6);
            lookProgress=InkPlate.Add(track.transform,"Earned",-345,0,690,9,new Color32(57,216,159,255));
            lookProgress.rectTransform.pivot=new Vector2(0,.5f);
            menuBands.Add(w,band,-.25f);
            band=w.childCount;
            purchase=Key(w,"EQUIP",0,-748,925,141,Gold,BuyLook,null,54);
            menuBands.Add(w,band,-.54f);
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
            lookTags[preview].localScale=Vector3.one;
            lookDirection=index<preview ? -1 : 1;
            lookAge=0;
            preview=(index+samples.Length)%samples.Length;
            AnimateLook(0f);
            lobby?.PreviewLook(preview,true);
            ShowPrice();
        }

        private void AnimateLook(float dt)
        {
            lookAge=Mathf.Min(.28f,lookAge+dt);
            float t=lookAge/.28f;
            float slide=(1-t)*(1-t)*(1-t);
            float pop=Mathf.Sin(t*Mathf.PI)*(1-t);
            lookName.rectTransform.anchoredPosition=new Vector2(lookDirection*47*slide,-349);
            lookName.transform.localScale=Vector3.one*(1-.08f*slide+.05f*pop);
            lookTags[preview].localScale=Vector3.one*(1+.06f*t+.15f*pop);
        }

        private void ShowPrice()
        {
            var store=RunnerLooks.Save;
            var data=store?.Data;
            var item=RunnerLooks.All[preview];
            lookName.text=item.title.ToUpperInvariant();
            tier.text=item.tier.ToUpperInvariant();
            lookTierBand.color=item.tier switch
            {
                "LEGENDARY"=>Gold,
                "EPIC"=>new Color32(207,157,255,255),
                "ORIGINAL" or "CLASSIC"=>Soft,
                _=>Ice
            };
            int count=0;
            for(int i=0;i<samples.Length;i++)
            {
                string id=RunnerLooks.All[i].id;
                bool collected=data!=null && data.ownedLooks.Contains(id);
                bool wearing=collected && data.equippedLook==id;
                if(collected) count++;
                samples[i].color=i==preview ? Gold : Color.Lerp(Panel,RunnerLooks.All[i].accent,.18f);
                lookMarks[i].enabled=wearing || !collected;
                SetSign(lookMarks[i],wearing ? Mark.Tick : Mark.Lock);
            }
            lookCount.text=$"{count} / {samples.Length} OWNED";
            bool available=data!=null && lobby!=null && rooftop.enabled && rooftop.texture==lobby.Output &&
                RunnerLooks.Prefab(preview);
            bool owned=data!=null && data.ownedLooks.Contains(item.id);
            bool equipped=owned && data.equippedLook==item.id;
            int missing=available ? item.price-data.totalCoins : 0;
            bool confirm=confirmed==preview && !owned && missing<=0;
            bool blocked=store && store.ReadBlocked;
            SetSign(lookStateIcon,owned ? Mark.Tick : Mark.Lock);
            lookState.text=equipped ? "EQUIPPED" : owned ? "OWNED" : "LOCKED";
            lookState.color=equipped ? Ice : Cream;
            purchase.interactable=available && !blocked && !equipped && (owned || missing<=0);
            ComicButton.SetKind(purchase,equipped ? ComicKind.PrimaryTick : owned ? ComicKind.Ice : ComicKind.Primary);
            price.text=!available ? "UNAVAILABLE" : blocked ? "SAVE LOCKED" : equipped ? "EQUIPPED" : owned ? "EQUIP" :
                confirm ? $"CONFIRM  ·  {item.price:N0} COINS" : missing>0 ?
                $"{item.price:N0} COINS   /   {missing:N0} TO GO" : $"BUY FOR {item.price:N0} COINS";

            float progress=0f;
            string unlock=null;
            if(available && !owned && !confirm && !blocked)
            {
                if(item.id=="graffiti")
                {
                    int goal=HijackHighway.Systems.Save.JsonSaveService.GraffitiDistance;
                    int best=Mathf.Clamp(data.highScoreDistance,0,goal);
                    progress=(float)best/goal;
                    unlock=$"FREE AT {goal:N0} M   /   BEST {best:N0} M";
                }
                else unlock=data.NextLook(false,out progress,item.id);
            }
            lookProgress.transform.parent.gameObject.SetActive(unlock!=null);
            lookProgress.rectTransform.localScale=new Vector3(Mathf.Clamp01(progress),1,1);
            status.color=confirm ? Gold : Soft;
            status.text=!available ? "PREVIEW UNAVAILABLE" : blocked ? "REOPEN THE GAME TO RETRY" :
                confirm ? "TAP AGAIN TO BUY AND EQUIP" : unlock ??
                (RunnerLooks.HasNineTails(preview) ? "GREEN HOOK   /   NINE TAILS" :
                 RunnerLooks.HasSkyfangWings(preview) ? "WINGSUIT   /   SHARK BREACH" :
                 equipped ? "READY FOR THE NEXT HEIST" : owned ? "IN YOUR COLLECTION" : "COSMETIC   /   SAME STATS");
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
            int before=save.Data.totalCoins;
            if(!save.CommitLook(item.id,item.price))
            {
                ShowPrice();
                status.text=owned ? "COULD NOT EQUIP   /   TRY AGAIN" : "PURCHASE FAILED   /   NO COINS SPENT";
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
                titleSpend.Spend(titleWalletText,before,save.Data.totalCoins);
                status.text="ADDED TO YOUR COLLECTION";
                ShowPrize("SKIN UNLOCKED",item.title.ToUpperInvariant(),item.tier+"  ·  EQUIPPED");
            }
            AnimateLook(.28f);
            celebration=.65f;
            lobby?.Cheer();
        }

        private void TickFront(float dt)
        {
            if (wardrobe && wardrobe.activeSelf && lookAge<.28f && celebration<=0) AnimateLook(dt);
            if (celebration>0 && (prize==null || !prize.Visible))
            {
                celebration=Mathf.Max(0,celebration-dt);
                lookName.transform.localScale=Vector3.one*(1+.14f*Mathf.Sin(Mathf.PI*celebration/.65f));
            }
        }

        // One continuous title shot. The street, car and type share the lobby atlases.
        private System.Collections.IEnumerator BootFront()
        {
            bootShown=true;
            openingCover=true;
            titleGroup.interactable=false;
            var overlay=Art(mainTitleOverlay.transform,"Launch",0,0,0,0,Ink,null);
            overlay.raycastTarget=true;
            var full=overlay.rectTransform;
            full.anchorMin=Vector2.zero;
            full.anchorMax=Vector2.one;
            var group=full.gameObject.AddComponent<CanvasGroup>();
            var safeBoot=Box(full,"Safe loading",0,0,0,0);
            safeBoot.gameObject.AddComponent<SafeAreaFitter>();
            var board=Box(safeBoot,"Cover",0,0,1040,1720);
            var spread=Box(board,"Street panel",0,0,1040,1720);
            var printGroup=spread.gameObject.AddComponent<CanvasGroup>();

            var slash=Box(spread,"Scarlet ink",0,12,1040,770);
            slash.localRotation=Quaternion.Euler(0,0,9);
            InkPlate.Add(slash,"Paper edge",0,0,3400,770,Cream);
            InkPlate.Add(slash,"Red",0,0,3400,746,new Color32(224,49,42,255));
            if(dots) Picture(slash,"Screen tone",dots,new Rect(0,0,170,37),0,0,3400,744).color=
                new Color32(48,13,39,93);

            var street=Box(spread,"Downtown",40,-45,820,619);
            if(PlaceSheet) Picture(street,"District print",PlaceSheet,PlaceCut(0),0,0,820,619);
            var trails=Box(spread,"Passing lines",0,-214,1040,380);
            trails.localRotation=Quaternion.Euler(0,0,-7);
            InkPlate.Chip(trails,"Wake",536,0,1100,158,Ink,114);
            InkPlate.Chip(trails,"Fast lane",632,48,1130,26,Gold,44);
            InkPlate.Chip(trails,"Reflection",711,-3,1260,14,Cream,29);
            InkPlate.Chip(trails,"Tail light",586,-59,870,18,Ice,38);
            InkPlate.Chip(trails,"Skid",-531,-98,860,17,Ink,45);
            var taxi=Box(spread,"Getaway",-56,-230,700,482);
            int cab=CarHunt.IndexOf("Taxi");
            if(CarSheet && cab>=0)
                Picture(taxi,"Taxi",CarSheet,HuntCard.CutCar(cab),0,0,700,481);
            else
                Art(taxi,"Taxi",0,0,512,256,Color.white,"Cab");

            var logo=Box(board,"Masthead",0,345,960,380);
            var wordmark=Masthead.Make(logo,960);
            if(!wordmark)
            {
                Copy(logo,"HIJACK",0,100,845,200,181,Gold,true);
                Copy(logo,"HIGHWAY",0,-87,885,200,180,Cream,true);
            }

            // A moving lane stripe indicates activity, not an invented load percentage.
            var lane=Box(board,"Starting line",0,-569,760,40);
            InkPlate.Chip(lane,"Asphalt",0,0,760,28,Panel,13);
            var stripe=InkPlate.Chip(lane,"Headlights",0,0,176,24,Gold,15).rectTransform;
            var caption=Copy(board,"PREPARING THE GARAGE",0,-658,840,76,45,Cream,true);
            float age=0;
            float start=Time.realtimeSinceStartup;
            bool revealed=false;
            var profile=RunnerLooks.Save;
            if(profile && profile.Data!=null && !profile.Data.tutorialCompleted)
                Caption(board,"RELEASE TO JUMP, TAP TO HIJACK",0,-757,918,70,34,Ice);
            try
            {
                while(mainTitleOverlay.activeSelf)
                {
                    float fit=SafeAreaFitter.PageScale(safeBoot.rect.size);
                    if(!Mathf.Approximately(board.localScale.x,fit)) board.localScale=Vector3.one*fit;
                    if(wordmark)
                    {
                        wordmark.Play(age);
                        board.anchoredPosition=wordmark.Shake;
                    }
                    // The blow of the wordmark brings in the street and the taxi.
                    float scene=age-Masthead.Hit;
                    float slide=UIStyleHelper.Entrance(scene/.32f);
                    float drift=UIStyleHelper.Entrance((scene-.08f)/.39f);
                    float settle=Mathf.Sin(Mathf.PI*drift);
                    printGroup.alpha=slide;
                    slash.anchoredPosition=new Vector2(0,12-176*(1-slide));
                    street.anchoredPosition=new Vector2(40-216*(1-slide),-45);
                    street.localRotation=Quaternion.Euler(0,0,3*slide);
                    taxi.anchoredPosition=new Vector2(-56+1330*(1-drift)-32*settle,-230+14*settle);
                    taxi.localRotation=Quaternion.Euler(0,0,-5+12*settle);
                    trails.anchoredPosition=new Vector2(570*(1-drift),-214);
                    bool ready=rides!=null && !rideDirty;
                    if(ready && age>=.61f && !revealed)
                    {
                        caption.text="READY TO ROLL";
                        revealed=true;
                    }
                    float sweep=revealed ? 1f : Mathf.PingPong(age*1.65f,1f);
                    stripe.anchoredPosition=new Vector2(Mathf.Lerp(-282,282,sweep),0);
                    if((ready && age>=Masthead.Settled) || Time.realtimeSinceStartup-start>=4f) break;
                    yield return null;
                    age+=Mathf.Min(.08f,Time.unscaledDeltaTime);
                }

                openingCover=false;
                entrance=0;
                float exit=0f;
                // The street fades and the wordmark flies to its place in the lobby.
                bool fly=wordmark && homeMark;
                Vector3 from=default;
                float size=1;
                if(fly)
                {
                    logo.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups=true;
                    from=wordmark.transform.position;
                    size=wordmark.transform.localScale.x;
                    homeMark.Show(false);
                }
                while(exit<1f && mainTitleOverlay.activeSelf)
                {
                    exit=Mathf.Min(1,exit+Time.unscaledDeltaTime/.32f);
                    float rush=exit*exit;
                    taxi.anchoredPosition=new Vector2(-56-1170*rush,-230-128*rush);
                    if(fly) homeMark.Receive(wordmark.transform,from,size,Mathf.SmoothStep(0,1,exit));
                    else logo.anchoredPosition=new Vector2(0,345+168*rush);
                    group.alpha=1-Mathf.SmoothStep(0,1,exit);
                    yield return null;
                }
            }
            finally
            {
                openingCover=false;
                if(homeMark) homeMark.Show(true);
                if(full) Destroy(full.gameObject);
            }
        }
    }
}
