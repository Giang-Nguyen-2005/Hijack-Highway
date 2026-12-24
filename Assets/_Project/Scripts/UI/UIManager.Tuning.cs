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
            internal RectTransform root;
            internal TextMeshProUGUI rank, bonus, price, note;
            internal Button buy;
            internal Color accent;
            internal readonly Image[] cells=new Image[10];
        }

        private readonly UpgradeRow[] upgradeRows=new UpgradeRow[3];
        private TextMeshProUGUI tuningPrize;
        private float tunePulse;
        private int tunedIndex, tunedLevel;

        private void BuildTuning(Transform u)
        {
            Print(u,"EquippedStroke",0,594,718,141,true);
            Copy(u,"TUNE YOUR RIDE",0,596,660,110,78,Ink,true);
            Copy(u,"PERMANENT BONUSES FOR EVERY RUN",0,492,940,68,36,Soft);
            AddRow(0,"FUEL","Tank capacity","Fuel",Ice,294);
            AddRow(1,"MAGNET","Pickup radius","Magnet",new Color32(192,154,255,255),-26);
            AddRow(2,"INCOME","Coin earnings","Coin",Gold,-346);
            tuningPrize=Copy(u,"",0,-551,914,65,38,Gold,true);
            Key(u,"DONE",0,-684,926,134,Gold,Home,null,55);
        }

        private void AddRow(int id,string name,string description,string icon,Color accent,float y)
        {
            var root=Art(tuning.transform,name,0,y,944,284,Panel).rectTransform;
            var row=upgradeRows[id]=new UpgradeRow { root=root,accent=accent };
            Art(root,"Icon base",-384,56,112,112,Ink);
            if (id==0) Art(root,icon,-384,56,84,84,accent,icon);
            else Print(root,id==1 ? "Magnet" : "Wallet",-384,56,94,94);
            Copy(root,name,-176,84,264,66,52,Color.white,true).alignment=TextAlignmentOptions.Left;
            Copy(root,description.ToUpperInvariant(),-176,28,264,50,30,Soft).alignment=TextAlignmentOptions.Left;
            row.rank=Copy(root,"",105,84,244,64,37,accent,true);
            row.bonus=Copy(root,"",105,28,256,54,33,Color.white);
            row.buy=Key(root,"UPGRADE",339,34,214,104,id==2 ? Gold : Ice,()=>TryBuyCasualUpgrade(id),null,34);
            row.price=row.buy.GetComponentInChildren<TextMeshProUGUI>();
            row.note=Copy(root,"",336,-63,248,58,27,Soft);
            for(int i=0;i<10;i++) row.cells[i]=Art(root,"Level "+(i+1),-408+66*i,-68,56,26,Ink,null);
        }

        private void RefreshTuning(int index,int level,int wallet)
        {
            var row=upgradeRows[index];
            if(row==null) return;
            level=Mathf.Clamp(level,1,10);
            bool max=level==10;
            string Bonus(int r) => index==1 ? $"+{1.25f*(r-1):0.##} m" :
                $"+{(index==0?CasualUpgradeHelper.FuelBonusPercent(r):CasualUpgradeHelper.IncomePercent(r))}%";
            row.rank.text=$"LV {level} / 10";
            row.bonus.text=max ? Bonus(level) : $"{Bonus(level)}  >  {Bonus(level+1)}";
            for(int i=0;i<10;i++) row.cells[i].color=i<level ? row.accent : Ink;
            int cost=CasualUpgradeHelper.GetUpgradeCost(level);
            ComicButton.SetKind(row.buy,max ? ComicKind.PrimaryTick : index==2 ? ComicKind.Primary : ComicKind.Ice);
            row.buy.interactable=!max && wallet>=cost;
            row.price.text=max ? "MAX" : $"{cost:N0} COINS";
            row.note.text=max ? "FULLY UPGRADED" : wallet>=cost ? "TAP TO UPGRADE" : $"NEED {cost-wallet:N0} MORE";
            row.note.color=max || wallet>=cost ? Soft : new Color32(255,173,132,255);
        }

        private void TickTuning()
        {
            if(tunePulse<=0) return;
            tunePulse=Mathf.Max(0,tunePulse-Time.unscaledDeltaTime);
            float pop=Mathf.Sin(tunePulse*Mathf.PI/.38f);
            var row=upgradeRows[tunedIndex];
            row.root.localScale=Vector3.one*(1+.035f*pop);
            row.rank.rectTransform.localScale=Vector3.one*(1+.11f*pop);
            row.cells[tunedLevel-1].rectTransform.localScale=new Vector3(1+.13f*pop,1+.8f*pop,1);
        }

        private void ResetTuningPulse()
        {
            if (tunePulse<=0) return;
            var row=upgradeRows[tunedIndex];
            row.root.localScale=Vector3.one;
            row.rank.rectTransform.localScale=Vector3.one;
            row.cells[tunedLevel-1].rectTransform.localScale=Vector3.one;
            tunePulse=0;
        }
    }
}
