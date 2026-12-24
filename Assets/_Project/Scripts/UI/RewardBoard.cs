using HijackHighway.Core;
using HijackHighway.Systems.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    internal sealed class RewardBoard
    {
        readonly GameObject panel;
        readonly RectTransform safe,body;
        readonly UIManager ui;
        readonly TextMeshProUGUI wallet,subtitle,footer,receipt;
        readonly RectTransform receiptStrip;
        readonly TextMeshProUGUI[] names=new TextMeshProUGUI[3],values=new TextMeshProUGUI[3];
        readonly RawImage[] icons=new RawImage[3],coins=new RawImage[12];
        readonly Image[] fills=new Image[3];
        readonly Button[] actions=new Button[3];
        readonly Button chest,prev,next,dailyTab,medalTab,login;
        readonly TextMeshProUGUI[] stamps=new TextMeshProUGUI[7];
        readonly Image[] days=new Image[7];

        internal static string ButtonText()
        {
            if(ServiceLocator.TryGet<ISaveService>(out var service) && service is JsonSaveService data && data.Data!=null)
            {
                data.RefreshDay();
                int available=data.Ready(JsonSaveService.LoginSlot)?1:0;
                for(int i=0;i<=21;i++) if(data.Ready(i)) available++;
                if(available>0) return $"REWARDS   ({available} READY)";
            }
            return "DAILY   /   MEDALS";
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

        internal RewardBoard(Transform parent,TMP_FontAsset font,System.Action closed)
        {
            ui=parent.GetComponentInParent<UIManager>(true);
            this.closed=closed;
            panel=new GameObject("Rewards",typeof(RectTransform),typeof(Image));
            var screen=(RectTransform)panel.transform;
            screen.SetParent(parent,false);
            screen.anchorMin=screen.offsetMin=screen.offsetMax=Vector2.zero;
            screen.anchorMax=Vector2.one;
            panel.GetComponent<Image>().color=new Color(.035f,.055f,.11f,.99f);
            safe=new GameObject("Safe",typeof(RectTransform),typeof(SafeAreaFitter)).GetComponent<RectTransform>();
            safe.SetParent(screen,false);
            body=new GameObject("Board",typeof(RectTransform)).GetComponent<RectTransform>();
            body.SetParent(safe,false);
            body.sizeDelta=new Vector2(1000,1480);
            ui.PageHeading(body,"REWARDS",Close,642);
            wallet=ui.WalletStamp(body,325,642);
            dailyTab=Btn("DAILY",-216,503,406,UIButtonColor.Blue,()=>Show(0));
            medalTab=Btn("MEDALS",216,503,406,UIButtonColor.Yellow,()=>Show(MedalPage()));
            subtitle=Label("",0,383,26,880,Mint);
            for(int i=0;i<3;i++)
            {
                int row=i;
                float y=239-i*210;
                var bg=Rect("Goal",0,y,910,184);
                UIStyleHelper.ApplyCardPanelImage(bg.gameObject.AddComponent<Image>(),Slate);
                icons[i]=Art("Road",-364,y,128);
                names[i]=Label("",-73,y+39,28,458,Color.white);
                values[i]=Label("",-73,y-5,23,448,Mint);
                var rail=Rect("Track",-73,y-47,414,14);
                rail.gameObject.AddComponent<Image>().color=new Color(.05f,.08f,.16f);
                var fill=Rect("Progress",-280,y-47,414,14);
                fill.pivot=new Vector2(0,.5f);
                fills[i]=fill.gameObject.AddComponent<Image>();
                fills[i].color=Mint;
                actions[i]=Btn("CLAIM",301,y,236,UIButtonColor.Green,()=>Claim(Slot(row),actions[row]));
            }
            box=Art("Chest",-350,-404,150);
            footer=Label("",-65,-404,25,398,Gold);
            chest=Btn("OPEN",301,-404,236,UIButtonColor.Yellow,()=>Claim(21,chest));
            prev=Btn("<",-329,-404,148,UIButtonColor.Blue,()=>Show(page==1?6:page-1));
            next=Btn(">",329,-404,148,UIButtonColor.Blue,()=>Show(page==6?1:page+1));
            for (int i=0; i<7; i++)
            {
                float x=-409+i*94;
                days[i]=Rect("Day "+(i+1),x,-544,86,100).gameObject.AddComponent<Image>();
                days[i].raycastTarget=false;
                stamps[i]=ui.Copy(body,"",x,-544,85,94,25,Color.white,true);
            }
            login=Btn("CLAIM",332,-544,246,UIButtonColor.Yellow,()=>Claim(JsonSaveService.LoginSlot,login));
            Btn("DONE",0,-670,390,UIButtonColor.Grey,Close);
            receiptStrip=ui.Print(body,"EquippedStroke",0,0,366,95,true).rectTransform;
            receipt=ui.Copy(receiptStrip,"",0,0,275,65,44,UIManager.Ink,true);
            receiptStrip.localRotation=Quaternion.Euler(0,0,4);
            receiptStrip.gameObject.SetActive(false);
            for(int i=0;i<coins.Length;i++)
            {
                coins[i]=Art(i%3==0?"Spark":"Coin",0,0,54);
                coins[i].gameObject.SetActive(false);
            }
            panel.SetActive(false);
        }

        RectTransform Rect(string name,float x,float y,float w,float h)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(body,false);
            rect.sizeDelta=new Vector2(w,h);
            rect.anchoredPosition=new Vector2(x,y);
            return rect;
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
            return ui.Copy(body,text,x,y,width,size*1.62f,size*1.16f,color,size>=32);
        }
        Button Btn(string text,float x,float y,float w,UIButtonColor tint,UnityEngine.Events.UnityAction fn)
        {
            var fill=tint==UIButtonColor.Yellow ? UIManager.Gold : tint==UIButtonColor.Green ? UIManager.Ice : UIManager.Panel;
            return ui.Key(body,text,x,y,w,103,fill,fn,null,34);
        }
        int Slot(int row)=>page*3+row;
        internal void Close() { panel.SetActive(false); closed(); }
        internal bool Visible => panel.activeInHierarchy;
        internal void Open(bool medals=false)
        {
            if(!ServiceLocator.TryGet<ISaveService>(out var service) || !(service is JsonSaveService js)) return;
            save=js;
            panel.transform.SetAsLastSibling();
            panel.SetActive(true);
            burst=2;
            receiptStrip.gameObject.SetActive(false);
            wallet.rectTransform.localScale=Vector3.one;
            foreach(var coin in coins) coin.gameObject.SetActive(false);
            save.RefreshDay();
            Show(medals ? MedalPage() : 0);
            Tick();
        }
        void ActionState(Button button,int slot)
        {
            bool ready=save.Ready(slot);
            button.interactable=ready;
            bool claimed=save.Claimed(slot);
            ComicButton.SetKind(button,claimed ? ComicKind.PrimaryTick :
                slot==21 ? ComicKind.Primary : ComicKind.Ice);
            button.GetComponentInChildren<TextMeshProUGUI>().text=claimed ? "CLAIMED" :
                (ready?"CLAIM +":"+")+save.Prize(slot).ToString("N0");
        }
        static void HighlightTab(Button tab, bool active)
        {
            if (!tab.TryGetComponent<ComicButton>(out _)) return;
            ComicButton.SetKind(tab, active ? ComicKind.Primary : ComicKind.Secondary);
            tab.GetComponentInChildren<TextMeshProUGUI>(true).color = active ? UIManager.Ink : UIManager.Cream;
        }

        void Show(int selected)
        {
            page=selected;
            save.RefreshDay();
            day=save.Data.rewardDay;
            wallet.text=save.Data.totalCoins.ToString("N0");
            bool daily=page==0;
            HighlightTab(dailyTab,daily);
            HighlightTab(medalTab,!daily);
            int dailyReady=save.Ready(JsonSaveService.LoginSlot)?1:0,medalReady=0;
            for(int id=0;id<=21;id++)
            {
                if(!save.Ready(id)) continue;
                if(id<3 || id==21) dailyReady++;
                else medalReady++;
            }
            dailyTab.GetComponentInChildren<TextMeshProUGUI>().text=dailyReady>0?$"DAILY  ({dailyReady})":"DAILY";
            medalTab.GetComponentInChildren<TextMeshProUGUI>().text=medalReady>0?$"MEDALS  ({medalReady})":"MEDALS";
            int complete=0,medals=0;
            for(int i=3;i<21;i++) if(save.Claimed(i)||save.Ready(i)) medals++;
            for(int i=0;i<3;i++)
            {
                int id=Slot(i),m=save.Metric(id),goal=save.Target(id),value=Mathf.Min(goal,save.Progress(id));
                if(value>=goal) complete++;
                string tier=page<=2?"Bronze":page<=4?"Silver":"Gold";
                icons[i].texture=Resources.Load<Texture2D>("Rewards/"+(daily?JsonSaveService.Art[m]:tier));
                names[i].text=JsonSaveService.Goals[m];
                values[i].text=$"{value} / {goal}"+(m==0?" M":m==4?" S":"");
                fills[i].rectTransform.localScale=new Vector3((float)value/goal,1,1);
                ActionState(actions[i],id);
            }
            subtitle.text=daily?"DAILY JOBS   /   RESET AT MIDNIGHT":$"CAREER MEDALS    {medals} / 18";
            box.gameObject.SetActive(daily);
            chest.gameObject.SetActive(daily);
            prev.gameObject.SetActive(!daily);
            next.gameObject.SetActive(!daily);
            footer.rectTransform.anchoredPosition=new Vector2(daily?-65:0,-404);
            footer.text=daily?$"DAILY CHEST   {complete}/3":$"PAGE   {page} / 6";
            box.texture=Resources.Load<Texture2D>(save.Claimed(21)?"Rewards/Open":"Rewards/Chest");
            ActionState(chest,21);
            login.gameObject.SetActive(daily);
            int step=save.LoginIndex;
            bool ready=save.Ready(JsonSaveService.LoginSlot);
            for(int i=0;i<7;i++)
            {
                days[i].gameObject.SetActive(daily);
                stamps[i].gameObject.SetActive(daily);
                if (!daily) continue;
                bool active=i==step && ready;
                days[i].color=active?Gold:Slate;
                stamps[i].color=active?UIManager.Ink:i<step?Mint:Color.white;
                stamps[i].text=$"DAY {i+1}\n"+(i<step?"OK":"+"+JsonSaveService.LoginCoins[i]);
            }
            login.interactable=ready;
            login.GetComponentInChildren<TextMeshProUGUI>(true).text=ready ?
                "CLAIM +"+save.Prize(JsonSaveService.LoginSlot) : "CLAIMED";
        }
        void Claim(int id,Button sender)
        {
            // LoginIndex advances during Claim, so read the advertised amount first.
            int amount=save.Prize(id);
            bool finale=id==JsonSaveService.LoginSlot && save.LoginIndex==6;
            if(save.Claim(id,day))
            {
                origin=id==21?box.rectTransform.anchoredPosition:((RectTransform)sender.transform).anchoredPosition;
                if(id==21 || finale)
                {
                    burst=2;
                    receiptStrip.gameObject.SetActive(false);
                    wallet.rectTransform.localScale=Vector3.one;
                    foreach(var coin in coins) coin.gameObject.SetActive(false);
                    ui.ShowPrize(id==21?"DAILY CHEST":"DAY 7 BONUS",$"+{amount:N0} COINS",
                        id==21?"3 JOBS COMPLETE":"WEEK COMPLETE",true);
                }
                else
                {
                    receipt.text=$"+{amount:N0} COINS";
                    receiptStrip.gameObject.SetActive(true);
                    receiptStrip.SetAsLastSibling();
                    burst=0;
                    if(ServiceLocator.TryGet<HijackHighway.Systems.Audio.IAudioService>(out var sound))
                        sound.PlayUIClick();
                }
            }
            Show(page);
        }
        internal void Tick()
        {
            if(!panel.activeInHierarchy) return;
            float scale=Mathf.Min(safe.rect.width/1000f,safe.rect.height/1480f);
            if(!Mathf.Approximately(body.localScale.x,scale)) body.localScale=Vector3.one*scale;
            if(Time.unscaledTime>=nextTick)
            {
                nextTick=Time.unscaledTime+1;
                save.RefreshDay();
                if(day!=save.Data.rewardDay) Show(page);
            }
            if(burst>=1) return;
            burst+=Time.unscaledDeltaTime;
            float tReceipt=Mathf.Clamp01(burst/.82f);
            if(tReceipt<1)
            {
                float receiptScale=Mathf.Min(1f,Mathf.Min(tReceipt*7,(1-tReceipt)*6));
                receiptStrip.anchoredPosition=origin+Vector2.up*(9+83*tReceipt);
                receiptStrip.localScale=Vector3.one*receiptScale;
            }
            else receiptStrip.gameObject.SetActive(false);
            float pulse=Mathf.Clamp01((burst-.55f)/.38f);
            wallet.rectTransform.localScale=Vector3.one*(1+.11f*Mathf.Sin(pulse*Mathf.PI));
            for(int i=0;i<coins.Length;i++)
            {
                float t=Mathf.Clamp01((burst-.024f*i)/.63f);
                var r=coins[i].rectTransform;
                r.gameObject.SetActive(t>0 && t<1);
                r.anchoredPosition=Vector2.Lerp(origin,new Vector2(166,642),t*t)+
                    Mathf.Sin(t*Mathf.PI)*new Vector2(-125+24*i,112+24*(i%4));
                r.localRotation=Quaternion.Euler(0,0,t*280);
            }
        }
    }
}
