using System.Collections;
using HijackHighway.Core;
using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Systems.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// The front page over the street of the lobby, and the MAP page.
    /// Positions are for a safe area of 1040 x 1720. On a taller screen the top part moves up and the dock down by lift.
    public partial class UIManager
    {
        internal enum Mark { Star, NoStar, Coin, Tick, Pin, Lock }

        private const float Point = 2.512f;             // Tools/UI/lobby.py is laid out on 414 points across
        private static readonly Color Plate = new Color32(20,26,49,255), CreamPlate = new Color32(255,241,216,255);
        private Texture2D lobbySheet, carSheet, placeSheet, nameSheet, dots, fade;
        private Material inkText;
        private float lift;

        private RawImage Picture(Transform parent,string id,Texture2D sheet,Rect cut,float x,float y,float w,float h)
        {
            var image=Box(parent,id,x,y,w,h).gameObject.AddComponent<RawImage>();
            image.texture=sheet;
            image.uvRect=cut;
            image.raycastTarget=false;
            return image;
        }

        private static Rect Cut(float x,float y,float w,float h)=>new Rect(x/664f,1f-(y+h)/104f,w/664f,h/104f);
        // Tools/UI/map_names.py: a lettering of its own for every map, 640 x 300 each.
        internal static Rect NameCut(int theme)=>new Rect(theme%2*.5f,.75f-theme/2*.25f,.5f,.25f);
        private Texture2D NameSheet => nameSheet ? nameSheet : nameSheet=Resources.Load<Texture2D>("UI/MapNames");
        private static Rect PlaceCut(int theme)=>new Rect(theme%3/3f,1f-(theme/3+1)/3f,1/3f,1/3f);
        private Texture2D Sheet => lobbySheet ? lobbySheet : lobbySheet=Resources.Load<Texture2D>("UI/Lobby");
        private Texture2D CarSheet => carSheet ? carSheet : carSheet=Resources.Load<Texture2D>("UI/Cars");

        private static Rect MarkCut(Mark mark)=>mark==Mark.Lock ? Cut(440f,48f,44f,44f) : Cut(440f+44f*(int)mark,2f,44f,44f);
        internal RawImage Sign(Transform parent,Mark mark,float x,float y,float size)=>
            Picture(parent,mark.ToString(),Sheet,MarkCut(mark),x,y,size,size);
        internal static void SetSign(RawImage image,Mark mark)=>image.uvRect=MarkCut(mark);

        /// Letters with an ink line around them, readable on any ground.
        internal TextMeshProUGUI Inked(TextMeshProUGUI label)
        {
            if(!headline || !headline.material.HasProperty("_OutlineWidth")) return label;
            if(!inkText)
            {
                inkText=new Material(headline.material) {name="Ink line"};
                inkText.SetColor("_OutlineColor",Plate);
                inkText.SetFloat("_OutlineWidth",.3f);
                inkText.SetFloat("_FaceDilate",.26f);
                inkText.EnableKeyword("OUTLINE_ON");
            }
            label.fontSharedMaterial=inkText;
            label.UpdateMeshPadding();
            return label;
        }

        private void DisposeLobby()
        {
            if(inkText) Destroy(inkText);
            if(dots) Destroy(dots);
            if(fade) Destroy(fade);
        }

        private Button Tap(RectTransform root,UnityEngine.Events.UnityAction click)
        {
            var hit=root.gameObject.AddComponent<Image>();
            hit.color=Color.clear;
            var button=root.gameObject.AddComponent<Button>();
            button.transition=Selectable.Transition.None;
            button.navigation=new Navigation {mode=Navigation.Mode.None};
            if(click!=null) button.onClick.AddListener(click);
            root.gameObject.AddComponent<JuicyButtonAnimator>();
            return button;
        }

        // ---- front page

        private TextMeshProUGUI homeCoins, homeStars, missionPrize, huntName, huntLeft;
        private RectTransform mapName, huntCard;
        private float mapTitleScale=1f;
        private Masthead homeMark;
        private readonly PageBands menuBands=new();
        private GameObject bestChip;
        private float ticketX;
        private RawImage huntCar, huntTick;
        private readonly InkPlate[] huntPips=new InkPlate[8];

        private void BuildHome()
        {
            homeHeader=Box(titleLayout,"Home",0,0,1040,1720).gameObject;
            var home=homeHeader.transform;

            var coins=Box(home,"Coins",-362,800,262,90);
            InkPlate.Chip(coins,"Chip",0,0,262,90,Plate);
            Sign(coins,Mark.Coin,-82,0,84);
            homeCoins=Copy(coins,"",33,0,154,72,52,Gold,true);
            var stars=Box(home,"Stars",-112,800,196,90);
            InkPlate.Chip(stars,"Chip",0,0,196,90,Plate);
            Sign(stars,Mark.Star,-48,1,86);
            homeStars=Copy(stars,"",38,0,90,72,52,Cream,true);
            Tap(stars,()=>ShowRewards(RewardBoard.Tab.Stars));

            var settings=Box(home,"Settings",444,800,112,90);
            InkPlate.Chip(settings,"Chip",0,0,112,90,Plate);
            Print(settings,"Settings",0,0,66,66);
            Tap(settings,()=>{PlayClick();OpenSettingsPanel();});

            var best=Box(home,"Best",187,800,362,90);
            InkPlate.Chip(best,"Chip",0,0,362,90,Plate);
            titleBestText=Copy(best,"",0,0,330,70,46,Cream,true);
            bestChip=best.gameObject;

            mapName=Box(home,"Home masthead",0,588,800,336);
            homeMark=Masthead.Make(mapName,730);
            if(!homeMark)
            {
                InkPlate.Chip(mapName,"Title ink",0,8,456,208,Plate,24);
                Copy(mapName,"HIJACK",0,56,430,99,96,Gold,true);
                Copy(mapName,"HIGHWAY",0,-41,430,99,96,Cream,true);
            }

            // The street runs into the dark behind the keys.
            fade=new Texture2D(1,32,TextureFormat.RGBA32,false) {name="Lobby fade",wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<32;i++) fade.SetPixel(0,i,new Color(Plate.r,Plate.g,Plate.b,Mathf.SmoothStep(.96f,0f,i/31f)));
            fade.Apply(false,true);
            Picture(dock,"Fade",fade,new Rect(0,0,1,1),0,-760,4000,900).transform.SetAsFirstSibling();

            // What to do in the next run, side by side: the mission and the car to steal in this map.
            ticketMotion=Card("Mission",-CardX);
            titleMissionText=Copy(ticketMotion,"",-62,0,320,132,46,Plate,true);
            titleMissionText.alignment=TextAlignmentOptions.Left;
            titleMissionText.textWrappingMode=TextWrappingModes.Normal;
            titleMissionText.lineSpacing=-9f;
            Sign(ticketMotion,Mark.Coin,176,26,84);
            missionPrize=Copy(ticketMotion,"",176,-44,110,56,46,Plate,true);

            huntCard=Card("Wanted car",CardX);
            huntCar=Picture(huntCard,"Car",CarSheet,HuntCard.Cut(0),-122,14,262,180);
            var info=Box(huntCard,"Info",116,0,240,150);
            huntName=Copy(info,"",0,42,212,54,44,Plate,true);
            for(int i=0;i<huntPips.Length;i++) huntPips[i]=InkPlate.Chip(info,"Hijack",0,0,40,24,Plate,6f);
            huntLeft=Copy(info,"",0,-46,240,44,34,Panel,true);
            huntTick=Sign(huntCard,Mark.Tick,-40,-34,80);
            Tap(huntCard,OpenMaps);

            playMotion=Box(dock,"Play Motion",0,-520,984,198);
            var play=Key(playMotion,"START HEIST",0,0,984,198,Gold,()=>{
                if(!leaving && GameSessionManager.Instance && GameSessionManager.Instance.CurrentState==SessionState.WaitingToStart)
                    StartCoroutine(StartHeist());
            },null,122);
            playLabel=play.GetComponentInChildren<TextMeshProUGUI>();
            playLabel.rectTransform.anchoredPosition=new Vector2(-62,10);
            playLabel.rectTransform.sizeDelta=new Vector2(680,152);
            playArrow=Art(play.transform,"Go",345,10,96,96,Ink,"Go").rectTransform;
            play.transform.localRotation=Quaternion.Euler(0,0,2.6f);

            Tile("Skins",0,OpenLooks);
            var garage=Tile("Garage",1,()=>{PlayClick();OpenShop();});
            Tile("Map",2,OpenMaps);
            // Opens on the tab that has something to collect.
            var gifts=Tile("Rewards",3,()=>ShowRewards(dailyWaiting>0 ? RewardBoard.Tab.Daily : starsWaiting>0 ? RewardBoard.Tab.Stars :
                medalsWaiting>0 ? RewardBoard.Tab.Medals : RewardBoard.Tab.Daily));
            rewardBadge=Badge(gifts,98,86,84,out rewardLabel);
            rewardBadge.gameObject.SetActive(false);
            firstUpgradeTag=Print(garage,"MissionTicket",0,112,226,60,true).gameObject;
            Copy(firstUpgradeTag.transform,"UPGRADE",0,0,176,44,34,Ink,true);
            firstUpgradeTag.SetActive(false);
        }

        private const float CardX=252f, CardY=-300f;
        private RectTransform Card(string id,float x)
        {
            var card=Box(dock,id,x,CardY,488,162);
            InkPlate.Add(card,"Shade",10,-10,488,162,new Color(.05f,.07f,.16f,.5f));
            InkPlate.Add(card,"Edge",0,0,488,162,Plate);
            InkPlate.Add(card,"Paper",0,0,470,144,CreamPlate);
            return card;
        }

        private RectTransform Tile(string id,int column,UnityEngine.Events.UnityAction click)
        {
            var pivot=Box(dock,id+" Motion",(column-1.5f)*250f,-734,110*Point,98*Point);
            navMotion[column]=pivot;
            // Transparent bleed on the atlas is wider than the 250-unit button pitch.
            // Keep the touch target separate from the illustration.
            var root=Box(pivot,id,0,0,240,212);
            Picture(root,"Tile",Sheet,Cut(column*110f,0,110f,98f),0,0,260,260*98f/110f);
            Tap(root,click);
            return root;
        }

        private void Lift(Vector2 area)
        {
            float scale=SafeAreaFitter.PageScale(area);
            titleLayout.localScale=Vector3.one*scale;
            lift=SafeAreaFitter.ExtraHeight(area,scale);
            ((RectTransform)homeHeader.transform).anchoredPosition=Vector2.up*lift;
            foreach(var top in headings) if(top) top.anchoredPosition=Vector2.up*lift*.78f;
            balanceStrip.anchoredPosition=new Vector2(340,789+lift*.78f);
            // The street camera shows more scenery on tablets, but the rider is taller
            // relative to the UI. Keep the lettering above the hat even on a 3:4 screen.
            float wide=Mathf.InverseLerp(.57f,.75f,area.x/Mathf.Max(1f,area.y));
            mapTitleScale=Mathf.Lerp(.93f,.72f,wide);
            mapName.anchoredPosition=new Vector2(0,583f+29f*wide-lift*.4f);
            menuBands.Fit(lift);
            LayMaps();
        }

        private void RefreshHome(JsonSaveService save)
        {
            var data=save.Data;
            int map=CarHunt.StartMap(data);
            homeCoins.text=data.totalCoins.ToString("N0");
            homeStars.text=MapStars.Count(data).ToString();
            bestChip.SetActive(data.highScoreDistance>0);
            titleBestText.text=$"<color=#FFCC26>BEST</color>  {data.highScoreDistance:N0} M";
            lobby?.ShowMap(map);
            int car=CarHunt.CarOf(data,map);
            huntCard.gameObject.SetActive(car>=0);
            ticketX=car>=0 ? -CardX : 0;
            if(car<0) return;
            int need=CarHunt.Needed[car], done=CarHunt.Times(data,car);
            bool owned=CarHunt.Owned(data,car);
            huntCar.uvRect=HuntCard.CutCar(car);
            huntName.text=CarHunt.Cars[car].ToUpperInvariant();
            huntLeft.text=owned ? "IT IS YOURS" : done==0 ? $"STEAL IT {need} TIMES" : $"STEAL {need-done} MORE";
            huntTick.enabled=owned;
            Pips(huntPips,need,done,232f,-2f);
        }

        private static void Pips(InkPlate[] pips,int need,int done,float width,float y)
        {
            float step=Mathf.Min(54f,width/need);
            for(int i=0;i<pips.Length;i++)
            {
                pips[i].gameObject.SetActive(i<need);
                pips[i].rectTransform.anchoredPosition=new Vector2((i-(need-1)*.5f)*step,y);
                pips[i].rectTransform.sizeDelta=new Vector2(step-8f,24f);
                pips[i].color=i<done ? new Color32(255,176,26,255) : new Color32(196,182,156,255);
            }
        }

        private void AnimateHome(float dt)
        {
            if(openingCover) return;
            entrance=Mathf.Min(.88f,entrance+dt);
            float now=Time.unscaledTime;
            float Intro(float delay,float length)=>Mathf.Clamp01((entrance-delay)/length);
            float Pop(float t)=>UIStyleHelper.Entrance(t)+.067f*Mathf.Sin(t*Mathf.PI);
            titleGroup.alpha=Mathf.Clamp01(entrance*7);
            titleGroup.interactable=entrance>.35f;
            dock.anchoredPosition=Vector2.down*lift;
            if(!homeHeader.activeSelf) return;
            float title=Intro(0,.3f);
            mapName.localScale=Vector3.one*mapTitleScale*(1.12f-.12f*UIStyleHelper.Entrance(title));
            mapName.localRotation=Quaternion.Euler(0,0,-5f*(1-title));
            huntCard.anchoredPosition=new Vector2(CardX+900*(1-UIStyleHelper.Entrance(Intro(.13f,.34f))),CardY);
            ticketMotion.anchoredPosition=new Vector2(ticketX-900*(1-UIStyleHelper.Entrance(Intro(.09f,.34f))),CardY);
            float cue=Mathf.Clamp01((now%3.2f)/.68f);
            float beat=Mathf.Sin(cue*2*Mathf.PI)*Mathf.Sin(cue*Mathf.PI);
            playMotion.localScale=Vector3.one*Pop(Intro(.14f,.37f));
            playArrow.anchoredPosition=new Vector2(345+24*beat,10);
            playLabel.transform.localScale=Vector3.one*(1+.032f*beat);
            for(int i=0;i<navMotion.Length;i++)
            {
                float t=Intro(.22f+i*.064f,.3f);
                navMotion[i].localScale=Vector3.one*Pop(t);
                navMotion[i].localRotation=Quaternion.Euler(0,0,(1-t)*(i%2==0?-8f:8f));
            }
            rewardBadge.localScale=Vector3.one*(1+.07f*Mathf.Max(0,Mathf.Sin(now*4.4f)));
        }

        internal bool InLobby => mainTitleOverlay && mainTitleOverlay.activeInHierarchy;

        /// The garage has a key to the upgrades, and their BACK leads to the garage again.
        internal void OpenUpgrades()
        {
            if(!InLobby) return;
            shopView.gameObject.SetActive(false);
            ShowRider(false);
            Page(tuning);
            RefreshTitleStats();
        }

        // ---- MAP

        private sealed class MapPanel
        {
            internal RectTransform root;
            internal InkPlate glow;
            internal RawImage place, name, car, tick, pin;
            internal TextMeshProUGUI count, unknown, hint;
            internal readonly RawImage[] stars=new RawImage[3];
        }

        private GameObject mapPage;
        private RectTransform mapTop;
        private TextMeshProUGUI mapsFound, mapHint;
        private readonly MapPanel[] mapPanels=new MapPanel[MapStars.Maps];

        private void Ground(Transform page,Color paint)=>InkPlate.Add(page,"Ground",0,0,4000,4000,paint).raycastTarget=true;

        /// The cream paper with print dots behind the maps, the rewards and the upgrades.
        internal void PaperGround(Transform page)
        {
            Ground(page,CreamPlate);
            if(!dots)
            {
                dots=new Texture2D(24,24,TextureFormat.RGBA32,false) {name="Dots",wrapMode=TextureWrapMode.Repeat};
                for(int i=0;i<24*24;i++)
                    dots.SetPixel(i%24,i/24,new Color(1,1,1,Mathf.Clamp01(5.2f-new Vector2(i%24-11.5f,i/24-11.5f).magnitude)));
                dots.Apply(false,true);
            }
            Picture(page,"Dots",dots,new Rect(0,0,100,100),0,0,2800,2800).color=new Color32(232,120,70,46);
        }

        private void BuildMaps()
        {
            mapPage=Box(titleLayout,"Maps",0,0,1040,1720).gameObject;
            var page=mapPage.transform;
            PaperGround(page);
            mapTop=Box(page,"Top",0,0,1040,1720);
            InkPlate.Add(mapTop,"Ink",0,1681,4000,1990,Plate,default,-60f);
            InkPlate.Add(mapTop,"Red",0,1690,4000,1990,new Color32(232,51,44,255),default,-60f);
            Key(mapTop,"BACK",-385,800,242,94,Panel,Home,"Back",40);
            Inked(Copy(mapTop,"MAPS",-96,800,300,120,100,Color.white,true)).rectTransform.localRotation=Quaternion.Euler(0,0,2.5f);
            var chip=Box(mapTop,"Found",322,800,330,90);
            InkPlate.Chip(chip,"Chip",0,0,330,90,Plate);
            mapsFound=Copy(chip,"",0,0,280,70,44,Cream,true);
            for(int i=0;i<mapPanels.Length;i++)
            {
                int theme=i;
                var panel=mapPanels[i]=new MapPanel();
                var root=panel.root=Box(page,"Map "+i,0,0,480,350);
                panel.glow=InkPlate.Add(root,"Chosen",0,0,482,362,Gold,new Vector4(24,0,2,-22));
                panel.place=Picture(root,"Place",PlaceSheet,PlaceCut(i),0,0,480,362);
                panel.name=Picture(root,"Name",NameSheet,NameCut(i),-42,84,318,150);
                panel.car=Picture(root,"Car",CarSheet,HuntCard.Cut(0),94,-66,248,171);
                panel.count=Inked(Copy(root,"",-124,-46,150,86,70,Color.white,true));
                panel.tick=Sign(root,Mark.Tick,-124,-46,88);
                for(int k=0;k<3;k++) panel.stars[k]=Sign(root,Mark.Star,-176+k*52,-114,62);
                panel.pin=Sign(root,Mark.Pin,212,146,112);
                panel.unknown=Inked(Copy(root,"?",-118,-54,150,150,130,Cream,true));
                panel.hint=Copy(root,"REACH IT IN A RUN",-10,-128,380,48,34,Cream,true);
                Tap(root,()=>ChooseMap(theme));
            }
            mapHint=Copy(page,"TAP A MAP TO START THERE",0,-816,900,60,44,Plate,true);
            mapPage.SetActive(false);
        }

        private Texture2D PlaceSheet => placeSheet ? placeSheet : placeSheet=Resources.Load<Texture2D>("UI/Places");

        internal void RewardMap(Transform parent,int theme,float x,float y)
        {
            Picture(parent,"District",PlaceSheet,PlaceCut(theme),x,y,236,178);
            Picture(parent,"Title",NameSheet,NameCut(theme),x,y+32,186,87);
        }

        private void LayMaps()
        {
            if(!mapPage) return;
            mapTop.anchoredPosition=Vector2.up*lift;
            float row=362f+Mathf.Min(124f,lift*.45f);
            for(int i=0;i<mapPanels.Length;i++)
                mapPanels[i].root.anchoredPosition=new Vector2(i%2==0 ? -252 : 252,(1.5f-i/2)*row-48f+lift*.06f);
            mapHint.rectTransform.anchoredPosition=new Vector2(0,-816-lift*.75f);
        }

        private void OpenMaps()
        {
            PlayClick();
            Page(mapPage);
            RefreshMaps();
        }

        private void RefreshMaps()
        {
            var data=CarHunt.Save?.Data;
            if(data==null) return;
            int chosen=CarHunt.StartMap(data), found=0;
            for(int i=0;i<mapPanels.Length;i++)
            {
                var panel=mapPanels[i];
                bool open=CarHunt.Reached(data,i);
                if(open) found++;
                panel.glow.enabled=panel.pin.enabled=i==chosen;
                panel.place.color=open ? Color.white : new Color32(70,78,120,255);
                panel.name.color=open ? Color.white : new Color32(184,190,222,255);
                panel.unknown.enabled=panel.hint.enabled=!open;
                int car=CarHunt.CarOf(data,i), stars=MapStars.Of(data,i);
                panel.car.enabled=car>=0;
                panel.count.enabled=panel.tick.enabled=false;
                for(int k=0;k<3;k++)
                {
                    panel.stars[k].enabled=open;
                    SetSign(panel.stars[k],(stars>>k&1)!=0 ? Mark.Star : Mark.NoStar);
                }
                if(car<0) continue;
                bool owned=CarHunt.Owned(data,car);
                panel.car.uvRect=HuntCard.CutCar(car);
                panel.car.color=open ? Color.white : new Color32(18,22,44,255);
                panel.tick.enabled=open && owned;
                panel.count.enabled=open && !owned;
                panel.count.text=$"{CarHunt.Times(data,car)}/{CarHunt.Needed[car]}";
            }
            mapsFound.text=$"{found} OF {MapStars.Maps} FOUND";
        }

        private void ChooseMap(int theme)
        {
            var save=CarHunt.Save;
            if(save==null) return;
            if(!CarHunt.Reached(save.Data,theme))
            {
                PlayClick();
                StartCoroutine(Shake(mapPanels[theme].root));
                return;
            }
            if(save.Data.startMap!=theme)
            {
                save.Data.startMap=theme;
                save.SaveAll();
            }
            if(HighwayZoneDirector.Instance) HighwayZoneDirector.Instance.StartIn(CarHunt.StartMap(save.Data));
            Home();
        }

        private static IEnumerator Shake(RectTransform root)
        {
            for(float t=0;t<.32f;t+=Time.unscaledDeltaTime)
            {
                root.localRotation=Quaternion.Euler(0,0,3.2f*Mathf.Sin(t*48f)*(1-t/.32f));
                yield return null;
            }
            root.localRotation=Quaternion.identity;
        }
    }
}
