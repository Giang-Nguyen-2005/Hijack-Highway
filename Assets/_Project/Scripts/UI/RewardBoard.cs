using HijackHighway.Core;
using HijackHighway.Gameplay.Managers;
using HijackHighway.Systems.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    internal sealed class RewardBoard
    {
        readonly PageBands bands=new();
        readonly GameObject panel;
        readonly RectTransform safe,body;
        readonly UIManager ui;
        readonly TextMeshProUGUI wallet,subtitle,footer,receipt;
        readonly RectTransform receiptStrip,seal;
        readonly CanvasGroup sealInk, boardGroup;
        float openedAt;
        bool stamped, loginBurst;
        const float Contact=.105f, EndBurst=.89f;
        readonly TextMeshProUGUI[] names=new TextMeshProUGUI[3],values=new TextMeshProUGUI[3];
        readonly RawImage[] icons=new RawImage[3],coins=new RawImage[12];
        readonly Image[] fills=new Image[3];
        readonly Button[] actions=new Button[3];
        internal enum Tab { Daily, Medals, Stars }
        const int StarPage=7;
        readonly Button chest,prev,next,dailyTab,medalTab,starTab,login;
        readonly TextMeshProUGUI[] stamps=new TextMeshProUGUI[7];
        readonly InkPlate[] days=new InkPlate[7];
        readonly RectTransform chestPlate,rules,shelf,calendar;
        readonly InkPlate[] panels=new InkPlate[3];
        readonly RawImage[] badges=new RawImage[3],mapMarks=new RawImage[MapStars.All];
        readonly TextMeshProUGUI[] amounts=new TextMeshProUGUI[3],totals=new TextMeshProUGUI[3];
        readonly Button[] tiers=new Button[3];
        static readonly string[] Metals={"Bronze","Silver","Gold"};
        static readonly string[] Jobs={"DRIVE","HIJACK CARS","NEAR MISSES","PERFECT HIJACKS","AIR TIME","SMASH CARS"};
        static readonly Color[] Wash={new Color32(255,204,75,255),new Color32(100,214,216,255),new Color32(255,132,91,255)};
        readonly TextMeshProUGUI caseAmount;
        readonly TextMeshProUGUI week;

        internal static string ButtonText()
        {
            if(ServiceLocator.TryGet<ISaveService>(out var service) && service is JsonSaveService data && data.Data!=null)
            {
                data.RefreshDay();
                int available=data.Ready(JsonSaveService.LoginSlot)?1:0;
                for(int i=0;i<=21;i++) if(data.Ready(i)) available++;
                available+=MapStars.ChestsWaiting(data.Data);
                if(available>0) return available==1 ? "1 REWARD READY" : $"{available} REWARDS READY";
            }
            return "REWARDS";
        }

        int MedalPage()
        {
            for(int i=3;i<21;i++) if(save.Ready(i)) return i/3;
            return 1;
        }
        readonly RawImage box;
        readonly System.Action closed;
        JsonSaveService save;
        int page,day;
        float nextTick,burst=2;
        Vector2 origin;
        static readonly Color Mint=new Color(.3f,1,.72f);
        static readonly Color Gold=new Color(1,.83f,.24f);
        static readonly Color Slate=new Color(.13f,.19f,.31f);
        static readonly Color Paper=new Color32(255,251,240,255), Teal=new Color32(20,122,100,255);

        internal RewardBoard(Transform parent,TMP_FontAsset font,System.Action closed)
        {
            ui=parent.GetComponentInParent<UIManager>(true);
            this.closed=closed;
            panel=new GameObject("Rewards",typeof(RectTransform),typeof(Image));
            var screen=(RectTransform)panel.transform;
            screen.SetParent(parent,false);
            screen.anchorMin=screen.offsetMin=screen.offsetMax=Vector2.zero;
            screen.anchorMax=Vector2.one;
            panel.GetComponent<Image>().color=new Color(.035f,.055f,.11f,1f);
            safe=new GameObject("Safe",typeof(RectTransform),typeof(SafeAreaFitter)).GetComponent<RectTransform>();
            safe.SetParent(screen,false);
            body=new GameObject("Board",typeof(RectTransform)).GetComponent<RectTransform>();
            body.SetParent(safe,false);
            boardGroup=body.gameObject.AddComponent<CanvasGroup>();
            body.sizeDelta=new Vector2(1040,1720);
            ui.PaperGround(body);
            int band=body.childCount;
            wallet=ui.WalletStamp(ui.PageHeading(body,"REWARDS",Close).transform.parent,340,789);
            bands.Add(body,band,.8f);
            band=body.childCount;
            dailyTab=Btn("DAILY",-326,600,316,UIButtonColor.Blue,()=>Show(0));
            medalTab=Btn("MEDALS",0,600,316,UIButtonColor.Yellow,()=>Show(MedalPage()));
            starTab=Btn("STARS",326,600,316,UIButtonColor.Yellow,()=>Show(StarPage));
            bands.Add(body,band,.6f);
            band=body.childCount;
            subtitle=Label("",0,492,34,940,UIManager.Ink);
            bands.Add(body,band,.48f);
            for(int i=0;i<3;i++)
            {
                band=body.childCount;
                int row=i;
                float y=344-i*228;
                var card=Plate(0,y,980,202,Paper);
                panels[i]=InkPlate.Chip(card,"Sticker backing",-379,0,200,188,Wash[i],20);
                InkPlate.Chip(card,"Stub",154,0,5,154,UIManager.Ink,0);
                icons[i]=Art("Road",-382,y,170);
                badges[i]=Art("Bronze",-311,y-47,88);
                names[i]=Label("",-58,y+43,40,378,UIManager.Ink);
                values[i]=Label("",-58,y-9,31,378,Teal);
                names[i].alignment=values[i].alignment=TextAlignmentOptions.Left;
                InkPlate.Add(card,"Track",-58,-56,378,26,UIManager.Ink);
                var fill=Rect("Progress",-241,y-56,366,14);
                fill.pivot=new Vector2(0,.5f);
                fills[i]=fill.gameObject.AddComponent<Image>();
                fills[i].raycastTarget=false;
                amounts[i]=Payout(y);
                actions[i]=Btn("CLAIM",316,y-28,258,UIButtonColor.Green,()=>{ if(page==StarPage) OpenChest(); else Claim(Slot(row),actions[row]); });
                bands.Add(body,band,.34f-i*.25f);
            }
            band=body.childCount;
            chestPlate=Plate(0,-341,980,198,Gold);
            box=Art("Chest",-382,-341,168);
            footer=Label("",-58,-341,39,400,UIManager.Ink);
            caseAmount=Payout(-341);
            chest=Btn("OPEN",316,-369,258,UIButtonColor.Yellow,()=>Claim(21,chest));
            prev=Btn("<",-376,-341,174,UIButtonColor.Blue,()=>Show(page==1?6:page-1));
            next=Btn(">",376,-341,174,UIButtonColor.Blue,()=>Show(page==6?1:page+1));
            bands.Add(body,band,-.39f);
            band=body.childCount;
            calendar=Plate(0,-624,980,304,Slate);
            week=Label("DAILY CHECK-IN",0,-548,38,900,UIManager.Cream);
            for (int i=0; i<7; i++)
            {
                float x=-409+i*91;
                days[i]=InkPlate.Chip(body,"Day "+(i+1),x,-675,86,133,Paper,5);
                stamps[i]=ui.Copy(body,"",x,-675,80,114,32,UIManager.Ink,true);
            }
            login=Btn("CLAIM",319,-675,260,UIButtonColor.Yellow,()=>Claim(JsonSaveService.LoginSlot,login));

            shelf=Rect("Medal collection",0,-606,980,352);
            for(int i=0;i<3;i++)
            {
                int tier=i;
                float x=(i-1)*328;
                var stand=Rect("Tier",x,0,308,338);
                stand.SetParent(shelf,false);
                InkPlate.Chip(stand,"Edge",0,-6,308,338,UIManager.Ink);
                InkPlate.Chip(stand,"Face",0,0,298,330,Paper);
                var medal=Art(Metals[i],0,62,162);
                medal.rectTransform.SetParent(stand,false);
                totals[i]=ui.Copy(stand,"",0,-41,265,52,36,UIManager.Ink,true);
                tiers[i]=ui.Key(stand,Metals[i].ToUpperInvariant(),0,-110,268,90,UIManager.Panel,()=>Show(1+tier*2),null,38);
            }

            rules=Rect("Map collection",0,-520,980,550);
            ui.Copy(rules,"FINISH   /   WIN THE EVENT   /   "+MapStars.HijackGoal+" HIJACKS",0,226,958,70,39,UIManager.Ink,true);
            for(int i=0;i<MapStars.Maps;i++)
            {
                float x=(i%4-1.5f)*247, y=82-(i/4)*202;
                ui.RewardMap(rules,i,x,y);
                for(int k=0;k<3;k++) mapMarks[3*i+k]=ui.Sign(rules,UIManager.Mark.NoStar,x+(k-1)*55,y-42,55);
            }
            bands.Add(body,band,-.7f);
            // Pooled ink impression. Transparent to touches even during the overshoot.
            seal=Rect("Paid stamp",0,0,316,90);
            sealInk=seal.gameObject.AddComponent<CanvasGroup>();
            sealInk.blocksRaycasts=false;
            InkPlate.Chip(seal,"Ink rim",0,0,316,90,Teal,6);
            InkPlate.Chip(seal,"Paper",0,0,304,78,Paper,6);
            InkPlate.Chip(seal,"Inset",0,0,292,66,Teal,6);
            ui.Sign(seal,UIManager.Mark.Tick,-103,0,58);
            ui.Copy(seal,"COMPLETED",27,0,212,64,44,Paper,true);
            seal.gameObject.SetActive(false);
            receiptStrip=ui.Print(body,"EquippedStroke",0,0,340,88,true).rectTransform;
            receipt=ui.Copy(receiptStrip,"",0,0,275,65,44,UIManager.Ink,true);
            receiptStrip.localRotation=Quaternion.Euler(0,0,4);
            receiptStrip.gameObject.SetActive(false);
            for(int i=0;i<coins.Length;i++)
            {
                coins[i]=Art(i%3==0?"Spark":"Coin",0,0,54);
                coins[i].gameObject.SetActive(false);
            }
            // The amount and stamp stay legible while coins travel up to the wallet.
            seal.SetAsLastSibling();
            receiptStrip.SetAsLastSibling();
            panel.SetActive(false);
        }

        TextMeshProUGUI Payout(float y)
        {
            var label=Label("",316,y+52,36,266,UIManager.Ink);
            ui.Sign(label.transform,UIManager.Mark.Coin,-86,0,51);
            label.margin=new Vector4(53,0,0,0);
            return label;
        }

        RectTransform Rect(string name,float x,float y,float w,float h)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(body,false);
            rect.sizeDelta=new Vector2(w,h);
            rect.anchoredPosition=new Vector2(x,y);
            return rect;
        }
        RectTransform Plate(float x,float y,float w,float h,Color paint)
        {
            var plate=Rect("Plate",x,y,w,h);
            InkPlate.Chip(plate,"Shade",7,-8,w,h,UIManager.Ink);
            InkPlate.Chip(plate,"Edge",0,0,w,h,UIManager.Ink);
            InkPlate.Chip(plate,"Face",0,0,w-14,h-14,paint);
            return plate;
        }
        RawImage Art(string name,float x,float y,float size)
        {
            var art=Rect(name,x,y,size,size).gameObject.AddComponent<RawImage>();
            art.texture=Resources.Load<Texture2D>("Rewards/"+name);
            art.raycastTarget=false;
            return art;
        }
        TextMeshProUGUI Label(string text,float x,float y,float size,float width,Color color)
        {
            return ui.Copy(body,text,x,y,width,size*1.5f,size*1.16f,color,true);
        }
        Button Btn(string text,float x,float y,float w,UIButtonColor tint,UnityEngine.Events.UnityAction fn)
        {
            var fill=tint==UIButtonColor.Yellow ? UIManager.Gold : tint==UIButtonColor.Green ? UIManager.Ice : UIManager.Panel;
            return ui.Key(body,text,x,y,w,112,fill,fn,null,42);
        }
        int Slot(int row)=>page*3+row;
        internal void Close() { StopBurst(); panel.SetActive(false); closed(); }
        internal bool Visible => panel.activeInHierarchy;
        internal void Open(Tab tab=Tab.Daily)
        {
            if(!ServiceLocator.TryGet<ISaveService>(out var service) || !(service is JsonSaveService js)) return;
            save=js;
            panel.transform.SetAsLastSibling();
            panel.SetActive(true);
            openedAt=Time.unscaledTime;
            UIStyleHelper.RevealPanel(body,boardGroup,openedAt);
            StopBurst();
            save.RefreshDay();
            Show(tab==Tab.Medals ? MedalPage() : tab==Tab.Stars ? StarPage : 0);
            Tick();
        }
        static void Offer(Button button,TextMeshProUGUI amount,int prize,bool claimed,bool ready,string verb)
        {
            button.interactable=ready;
            amount.text="+"+prize.ToString("N0");
            ComicButton.SetKind(button,claimed ? ComicKind.PrimaryTick : ready ? ComicKind.Ice : ComicKind.Secondary);
            var label=button.GetComponentInChildren<TextMeshProUGUI>(true);
            label.text=claimed ? "CLAIMED" : ready ? verb : "LOCKED";
            label.color=claimed || ready || !button.TryGetComponent<ComicButton>(out _) ? UIManager.Ink : UIManager.Cream;
        }

        void Progress(int row,float fraction,bool claimed)
        {
            fills[row].rectTransform.localScale=new Vector3(Mathf.Clamp01(fraction),1,1);
            fills[row].color=fraction>=1 ? Mint : Gold;
            panels[row].color=claimed ? new Color32(162,224,194,255) : page==StarPage ? Gold : Wash[row];
        }

        static void HighlightTab(Button tab, bool active)
        {
            if (!tab.TryGetComponent<ComicButton>(out _)) return;
            ComicButton.SetKind(tab, active ? ComicKind.Primary : ComicKind.Secondary);
            tab.GetComponentInChildren<TextMeshProUGUI>(true).color = active ? UIManager.Ink : UIManager.Cream;
        }

        void Show(int selected)
        {
            if(page!=selected) StopBurst();
            page=selected;
            save.RefreshDay();
            day=save.Data.rewardDay;
            wallet.text=save.Data.totalCoins.ToString("N0");
            bool daily=page==0;
            HighlightTab(dailyTab,daily);
            HighlightTab(medalTab,!daily && page!=StarPage);
            HighlightTab(starTab,page==StarPage);
            int dailyReady=save.Ready(JsonSaveService.LoginSlot)?1:0,medalReady=0;
            for(int id=0;id<=21;id++)
            {
                if(!save.Ready(id)) continue;
                if(id<3 || id==21) dailyReady++;
                else medalReady++;
            }
            dailyTab.GetComponentInChildren<TextMeshProUGUI>().text=dailyReady>0?$"DAILY  ·  {dailyReady}":"DAILY";
            medalTab.GetComponentInChildren<TextMeshProUGUI>().text=medalReady>0?$"MEDALS  ·  {medalReady}":"MEDALS";
            int chests=MapStars.ChestsWaiting(save.Data);
            starTab.GetComponentInChildren<TextMeshProUGUI>().text=chests>0?$"STARS  ·  {chests}":"STARS";
            bool medalsPage=!daily && page!=StarPage;
            calendar.gameObject.SetActive(daily);
            caseAmount.gameObject.SetActive(daily);
            shelf.gameObject.SetActive(medalsPage);
            for(int i=0;i<3;i++) badges[i].gameObject.SetActive(medalsPage);
            if(page==StarPage) { ShowStars(); return; }
            int complete=0,medals=0;
            int tier=Mathf.Max(0,(page-1)/2);
            if(medalsPage)
            {
                for(int t=0;t<3;t++)
                {
                    int earned=0;
                    for(int j=3+t*6;j<9+t*6;j++) if(save.Claimed(j)||save.Ready(j)) earned++;
                    totals[t].text=$"{earned} / 6 EARNED";
                    HighlightTab(tiers[t],t==tier);
                    medals+=earned;
                }
            }
            for(int i=0;i<3;i++)
            {
                int id=Slot(i),m=save.Metric(id),goal=save.Target(id),value=Mathf.Min(goal,save.Progress(id));
                if(value>=goal) complete++;
                icons[i].texture=Resources.Load<Texture2D>("Rewards/"+JsonSaveService.Art[m]);
                if(medalsPage) badges[i].texture=Resources.Load<Texture2D>("Rewards/"+Metals[tier]);
                names[i].text=daily ? Jobs[m] : JsonSaveService.Goals[m];
                values[i].text=$"{value:N0} / {goal:N0}"+(m==0?" M":m==4?" SEC":"");
                Progress(i,(float)value/goal,save.Claimed(id));
                Offer(actions[i],amounts[i],save.Prize(id),save.Claimed(id),save.Ready(id),"CLAIM");
            }
            subtitle.text=daily?"DAILY JOBS   /   RESET AT MIDNIGHT":$"TROPHY ROOM   /   {medals} OF 18 EARNED";
            box.gameObject.SetActive(daily);
            chest.gameObject.SetActive(daily);
            chestPlate.gameObject.SetActive(daily);
            week.gameObject.SetActive(daily);
            rules.gameObject.SetActive(false);
            footer.gameObject.SetActive(true);
            prev.gameObject.SetActive(!daily);
            next.gameObject.SetActive(!daily);
            footer.rectTransform.anchoredPosition=new Vector2(daily?-58:0,-341);
            footer.rectTransform.sizeDelta=new Vector2(430,daily?120:60);
            footer.text=daily?$"DAILY CASE\n{complete} OF 3 JOBS":$"{Metals[tier].ToUpperInvariant()}   /   {(page-1)%2+1} OF 2";
            box.texture=Resources.Load<Texture2D>(save.Claimed(21)?"Rewards/Open":"Rewards/Chest");
            if(daily) Offer(chest,caseAmount,save.Prize(21),save.Claimed(21),save.Ready(21),"OPEN");
            login.gameObject.SetActive(daily);
            int step=save.LoginIndex;
            bool ready=save.Ready(JsonSaveService.LoginSlot);
            for(int i=0;i<7;i++)
            {
                days[i].gameObject.SetActive(daily);
                stamps[i].gameObject.SetActive(daily);
                if (!daily) continue;
                bool active=i==step && ready;
                days[i].color=active?Gold:i<step?Mint:Paper;
                stamps[i].color=UIManager.Ink;
                stamps[i].text=$"DAY {i+1}\n"+(i<step?"DONE":"+"+JsonSaveService.LoginCoins[i]);
            }
            week.text=ready?"DAILY CHECK-IN   /   DAY "+(step+1):"CHECK-IN COMPLETE   /   BACK TOMORROW";
            login.interactable=ready;
            login.GetComponentInChildren<TextMeshProUGUI>(true).text=ready ?
                "CLAIM +"+save.Prize(JsonSaveService.LoginSlot) : "CLAIMED";
        }
        // The chest that comes next and the two after it, and what a star is given for.
        void ShowStars()
        {
            var data=save.Data;
            int stars=MapStars.Count(data), first=Mathf.Min(data.starChests,MapStars.All/MapStars.PerChest-3);
            for(int i=0;i<3;i++)
            {
                int id=first+i, goal=(id+1)*MapStars.PerChest;
                bool opened=id<data.starChests, ready=!save.ReadBlocked && id==data.starChests && stars>=goal;
                icons[i].texture=Resources.Load<Texture2D>(opened?"Rewards/Open":"Rewards/Chest");
                icons[i].uvRect=new Rect(0,0,1,1);
                names[i].text=$"STAR CASE {id+1}";
                values[i].text=$"{Mathf.Min(stars,goal)} / {goal} STARS";
                Progress(i,(float)stars/goal,opened);
                Offer(actions[i],amounts[i],MapStars.Prize(id),opened,ready,"OPEN");
            }
            subtitle.text=$"{stars} / {MapStars.All} STARS   /   ONE CASE EVERY {MapStars.PerChest} STARS";
            for(int i=0;i<mapMarks.Length;i++)
                UIManager.SetSign(mapMarks[i],(MapStars.Of(data,i/3)&(1<<(i%3)))!=0 ? UIManager.Mark.Star : UIManager.Mark.NoStar);
            foreach(var part in new Component[]{box,chest,chestPlate,week,footer,prev,next,login}) part.gameObject.SetActive(false);
            rules.gameObject.SetActive(true);
            for(int i=0;i<7;i++) { days[i].gameObject.SetActive(false); stamps[i].gameObject.SetActive(false); }
        }

        void OpenChest()
        {
            int amount=MapStars.Prize(save.Data.starChests);
            if(!MapStars.Open(save)) { Show(page); return; }
            StopBurst();
            ui.ShowPrize("STAR CASE",$"+{amount:N0} COINS",$"{MapStars.Count(save.Data)} OF {MapStars.All} STARS",true);
            Show(page);
        }

        void Claim(int id,Button sender)
        {
            // LoginIndex advances during Claim, so read the advertised amount first.
            int amount=save.Prize(id);
            bool finale=id==JsonSaveService.LoginSlot && save.LoginIndex==6;
            if(save.Claim(id,day))
            {
                StopBurst();
                if(id==21 || finale)
                {
                    ui.ShowPrize(id==21?"DAILY CASE":"DAY 7 BONUS",$"+{amount:N0} COINS",
                        id==21?"ALL 3 JOBS DONE":"A FULL WEEK",true);
                }
                else
                {
                    loginBurst=sender==login;
                    if(loginBurst) week.enabled=false;
                    origin=body.InverseTransformPoint(sender.transform.position);
                    receipt.text=$"+{amount:N0} COINS";
                    seal.gameObject.SetActive(true);
                    sealInk.alpha=0;
                    stamped=false;
                    burst=0;
                }
            }
            Show(page);
        }

        void StopBurst()
        {
            burst=2;
            if(loginBurst) week.enabled=true;
            loginBurst=false;
            seal.gameObject.SetActive(false);
            receiptStrip.gameObject.SetActive(false);
            wallet.rectTransform.localScale=Vector3.one;
            foreach(var coin in coins) coin.gameObject.SetActive(false);
        }

        internal void Tick()
        {
            if(!panel.activeInHierarchy) return;
            if(boardGroup.alpha<1f) UIStyleHelper.RevealPanel(body,boardGroup,openedAt);
            float scale=SafeAreaFitter.PageScale(safe.rect.size);
            bands.Fit(SafeAreaFitter.ExtraHeight(safe.rect.size,scale));
            if(!Mathf.Approximately(body.localScale.x,scale)) body.localScale=Vector3.one*scale;
            if(Time.unscaledTime>=nextTick)
            {
                nextTick=Time.unscaledTime+1;
                save.RefreshDay();
                if(day!=save.Data.rewardDay) Show(page);
            }
            if(burst>=EndBurst) return;
            burst+=Time.unscaledDeltaTime;
            if(burst>=EndBurst) { StopBurst(); return; }

            // Hit the progress line, never the next claim button.
            float fall=Mathf.Clamp01(burst/Contact);
            float contact=Mathf.Clamp01((burst-Contact)/.16f);
            float fade=Mathf.SmoothStep(0,1,Mathf.Clamp01((burst-.52f)/.22f));
            if(!stamped && burst>=Contact)
            {
                stamped=true;
                receiptStrip.gameObject.SetActive(true);
                if(ServiceLocator.TryGet<HijackHighway.Systems.Audio.IAudioService>(out var sound))
                    sound.PlayStampImpact();
            }
            sealInk.alpha=fall*(1-fade);
            float lift=1-fall*fall;
            // Check-in has no progress line. Borrow the header, leaving all seven dates visible.
            float headerY=loginBurst ? body.InverseTransformPoint(week.transform.position).y : 0f;
            seal.anchoredPosition=loginBurst ? new Vector2(-178,headerY+14*lift) :
                new Vector2(-58,origin.y+2+55*lift);
            seal.localRotation=Quaternion.Euler(0,0,5+9*lift);
            float recoil=Mathf.Sin(contact*Mathf.PI)*(1-contact);
            seal.localScale=new Vector3(1+.46f*lift+.09f*recoil,1+.46f*lift-.23f*recoil,1);
            if(!stamped) return;

            float elapsed=burst-Contact;
            float t=Mathf.Clamp01(elapsed/.61f);
            float pop=Mathf.Clamp01(t*5);
            float size=(1-Mathf.Pow(1-pop,3)+.1f*Mathf.Sin(pop*Mathf.PI))*
                       Mathf.SmoothStep(1,0,Mathf.Clamp01((t-.78f)/.22f));
            receiptStrip.localScale=Vector3.one*size;
            receiptStrip.anchoredPosition=loginBurst ? new Vector2(172,headerY+7*t) :
                origin+new Vector2(-14,68+60*(1-(1-t)*(1-t)));

            // Follow the actual wallet through the lobby's tall-screen header lift.
            Vector2 target=body.InverseTransformPoint(wallet.transform.parent.TransformPoint(new Vector3(-98,0,0)));
            float pulse=Mathf.Clamp01((elapsed-.45f)/.30f);
            wallet.rectTransform.localScale=Vector3.one*(1+.13f*Mathf.Sin(pulse*Mathf.PI));
            for(int i=0;i<coins.Length;i++)
            {
                bool glint=i%3==0;
                float u=Mathf.Clamp01((elapsed-i*.016f)/(glint ? .28f : .54f));
                var r=coins[i].rectTransform;
                bool active=u>0 && u<1;
                if(r.gameObject.activeSelf!=active) r.gameObject.SetActive(active);
                if(!active) continue;
                float side=i%2==0?-1:1;
                float arc=Mathf.Sin(u*Mathf.PI);
                Vector2 fan=new Vector2(side*(76+17*(i%5)),90-35*(i%4));
                r.anchoredPosition=glint ? origin+fan*(.55f+u) :
                    Vector2.Lerp(origin,target,u*u)+fan*arc;
                float radius=glint ? arc : Mathf.Clamp01(9*Mathf.Min(u,1-u));
                float squash=glint ? 1 : .42f+.58f*Mathf.Abs(Mathf.Cos(u*6.28f));
                r.localScale=new Vector3(radius*squash,radius,1);
                r.localRotation=Quaternion.Euler(0,0,side*u*(glint?70:175));
            }
        }
    }
}
