using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HijackHighway.Gameplay.Managers;

namespace HijackHighway.UI
{
    public partial class UIManager
    {
        private sealed class UpgradeRow
        {
            internal RectTransform icon;
            internal TextMeshProUGUI rank, bonus, price, note;
            internal Button buy;
            internal Color accent;
            internal readonly InkPlate[] cells=new InkPlate[10];
        }

        private readonly UpgradeRow[] upgradeRows=new UpgradeRow[3];
        private GameObject carRows;
        private TextMeshProUGUI tuningPrize;
        private RectTransform tuneStamp, tuneIcon, tuneCell;
        private TextMeshProUGUI stampLabel;
        private float tunePulse;
        private const float TuneDuration=.68f;
        private static readonly Color TuneMint=new Color32(68,222,167,255);

        private RectTransform carContent;
        private CanvasGroup carGroup;
        private float carOpened;

        private void BuildTuning(Transform u)
        {
            carRows=Box(u,"Car",0,0,1040,1720).gameObject;
            UpgradeTabs(carRows.transform,false);
            menuBands.Add(carRows.transform,0,.64f);
            var c=carContent=Box(carRows.transform,"Car cards",0,0,1040,1720);
            carGroup=c.gameObject.AddComponent<CanvasGroup>();
            InkPlate.Chip(c,"Workshop",0,493,788,71,Ink,26);
            Caption(c,"PERMANENT UPGRADES FOR EVERY RUN",0,493,722,60,32,Cream);
            menuBands.Add(c,0,.52f);
            AddRow(0,"FUEL","TANK CAPACITY",Ice,292);
            AddRow(1,"MAGNET","PICKUP RADIUS",new Color32(204,164,255,255),-25);
            AddRow(2,"INCOME","COIN EARNINGS",Gold,-342);

            // One reusable stamp for both pages, positioned over the illustration.
            tuneStamp=Box(c,"Workshop stamp",0,0,220,66);
            InkPlate.Chip(tuneStamp,"Edge",0,0,220,66,Ink,17);
            InkPlate.Chip(tuneStamp,"Paint",0,0,209,55,TuneMint,15);
            stampLabel=Copy(tuneStamp,"UPGRADED!",0,0,180,49,36,Ink,true);
            tuneStamp.gameObject.SetActive(false);
            tuningPrize=Copy(c,"",0,-551,914,65,42,Ink,true);
            Key(c,"DONE",0,-684,926,134,Gold,Home,null,55);
            menuBands.Add(c,c.childCount-2,-.65f);
        }

        // Two tabs on one page: what the car gets and what the rider gets.
        private void UpgradeTabs(Transform tab,bool rider)
        {
            var car=Key(tab,"CAR",-238,610,456,112,rider ? Panel : Gold,rider ? ()=>{PlayClick();ShowRider(false);} : null,null,52);
            var stunts=Key(tab,"STUNTS",238,610,456,112,rider ? Gold : Panel,rider ? null : ()=>{PlayClick();ShowRider(true);},null,52);
            WorkshopTab(car,0);
            WorkshopTab(stunts,1);
        }

        private void WorkshopTab(Button button,int cell)
        {
            var label=button.GetComponentInChildren<TextMeshProUGUI>().rectTransform;
            label.anchoredPosition=new Vector2(33,label.anchoredPosition.y);
            label.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,238);
            WorkshopIcon(button.transform,cell,-130,0,89);
        }

        private Texture2D workshopSheet;
        // Top-down rows of four: tabs, car upgrades, stunts, truck abilities.
        private RectTransform WorkshopIcon(Transform parent,int cell,float x,float y,float size)
        {
            if(!workshopSheet) workshopSheet=Resources.Load<Texture2D>("UI/Workshop");
            var uv=SkillReady.StickerUv(cell);
            return Picture(parent,"Workshop "+cell,workshopSheet,uv,x,y,size,size).rectTransform;
        }

        private void ShowRider(bool on)
        {
            ResetTuningPulse();
            if(on && !stuntPanel) BuildStunts();
            carRows.SetActive(!on);
            if(stuntPanel) stuntPanel.SetActive(on);
            if(!on)
            {
                // The page itself already animates when entered from Garage.
                carOpened=Time.unscaledTime-(tuning.activeInHierarchy ? 0f : 1f);
                UIStyleHelper.RevealPanel(carContent,carGroup,carOpened);
                return;
            }
            stuntEntering=true;
            stuntsOpened=Time.unscaledTime;
            UIStyleHelper.RevealPanel(stuntCard,stuntGroup,stuntsOpened);
            RefreshStunts();
        }

        private void AddRow(int id,string name,string description,Color accent,float y)
        {
            var root=Box(carContent,name,0,y,940,282);
            menuBands.Add(carContent,carContent.childCount-1,.32f-.32f*id);
            var row=upgradeRows[id]=new UpgradeRow {accent=accent};
            InkPlate.Chip(root,"Backing",0,-6,944,286,Ink,25);
            InkPlate.Chip(root,"Stock",0,1,928,267,CreamPlate,24);
            InkPlate.Chip(root,"Ink panel",-344,1,215,267,Ink,24);
            InkPlate.Chip(root,"Colour key",-242,1,36,267,accent,24);
            row.icon=WorkshopIcon(root,id+2,-349,4,181);

            Copy(root,name,-87,81,237,78,63,Ink,true).alignment=TextAlignmentOptions.Left;
            InkPlate.Chip(root,"Level tag",107,81,162,57,Ink,14);
            row.rank=Copy(root,"",107,81,140,50,34,accent,true);
            Caption(root,description,-16,19,378,43,29,Panel).alignment=TextAlignmentOptions.Left;
            row.bonus=Copy(root,"",-16,-31,378,57,43,Ink,true);
            row.bonus.alignment=TextAlignmentOptions.Left;
            InkPlate.Chip(root,"Track",-8,-87,404,38,Ink,11);
            for(int i=0;i<row.cells.Length;i++)
            {
                var cell=row.cells[i]=InkPlate.Chip(root,"Level "+(i+1),-202+39*i,-87,39,24,Panel,7);
                cell.rectTransform.pivot=new Vector2(0,.5f);
            }
            row.buy=Key(root,"UPGRADE",318,21,237,116,Gold,()=>TryBuyCasualUpgrade(id),null,37);
            row.price=row.buy.GetComponentInChildren<TextMeshProUGUI>();
            row.note=Copy(root,"",318,-71,224,56,30,Panel,true);
        }

        private void RefreshTuning(int index,int level,int wallet)
        {
            var row=upgradeRows[index];
            if(row==null) return;
            level=Mathf.Clamp(level,1,10);
            bool max=level==10;
            string Bonus(int r) => index==1 ? $"+{1.25f*(r-1):0.##} m" :
                $"+{(index==0?CasualUpgradeHelper.FuelBonusPercent(r):CasualUpgradeHelper.IncomePercent(r))}%";
            row.rank.text=$"LV {level}/10";
            row.bonus.text=max ? Bonus(level) : $"{Bonus(level)}  ›  {Bonus(level+1)}";
            for(int i=0;i<10;i++) row.cells[i].color=i<level ? (max ? Gold : row.accent) : Panel;
            int cost=CasualUpgradeHelper.GetUpgradeCost(level);
            ComicButton.SetKind(row.buy,max ? ComicKind.PrimaryTick : wallet>=cost ? ComicKind.Ice : ComicKind.Primary);
            row.buy.interactable=!max && wallet>=cost;
            row.price.text=max ? "MAX" : $"{cost:N0} COINS";
            row.note.text=max ? "FULLY UPGRADED" : wallet>=cost ? "TAP TO UPGRADE" : $"NEED {cost-wallet:N0} MORE";
            row.note.color=max || wallet>=cost ? Panel : new Color32(163,53,33,255);
        }

        private void StartTuneStamp(RectTransform icon, RectTransform cell, int before, int after, bool max)
        {
            ResetTuningPulse();
            tuneIcon=icon;
            tuneCell=cell;
            tuneStamp.SetParent(icon.parent,false);
            tuneStamp.SetAsLastSibling();
            tuneStamp.anchoredPosition=icon.anchoredPosition;
            stampLabel.text=max ? "MAX LEVEL!" : "UPGRADED!";
            tuneStamp.gameObject.SetActive(true);
            tunePulse=TuneDuration;
            titleSpend.Spend(titleWalletText,before,after);
            DrawTuneStamp(0);
        }

        private void TickTuning()
        {
            if(tunePulse<=0) return;
            tunePulse-=Time.unscaledDeltaTime;
            if(tunePulse<=0) { ResetTuningPulse(); return; }
            DrawTuneStamp(TuneDuration-tunePulse);
        }

        private void DrawTuneStamp(float elapsed)
        {
            float fill=Mathf.SmoothStep(0,1,elapsed/.22f);
            float hit=Mathf.Clamp01((elapsed-.06f)/.16f);
            float exit=Mathf.SmoothStep(0,1,(elapsed-.51f)/.17f);
            float bounce=Mathf.Sin(Mathf.PI*Mathf.Clamp01(elapsed/.32f));
            tuneCell.localScale=new Vector3(fill,1+.35f*bounce,1);
            tuneIcon.localScale=Vector3.one*(1+.12f*bounce);
            tuneStamp.localRotation=Quaternion.Euler(0,0,7+12*(1-hit));
            tuneStamp.localScale=Vector3.one*(1-exit)*Mathf.Clamp01(elapsed/.06f)*(1+.24f*(1-hit));
        }

        private void ResetTuningPulse()
        {
            if(!tuneIcon) return;
            tuneIcon.localScale=tuneCell.localScale=Vector3.one;
            tuneStamp.gameObject.SetActive(false);
            tuneIcon=tuneCell=null;
            tunePulse=0;
            titleSpend.Finish();
        }
    }
}
