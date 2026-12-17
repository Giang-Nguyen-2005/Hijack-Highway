using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    internal sealed class ChaseHud
    {
        private readonly TextMeshProUGUI label;
        private readonly Image meter, left, right;
        private readonly RectTransform panel;
        private readonly RawImage hand;
        private readonly TextMeshProUGUI combo;
        private readonly RectTransform comboPanel;
        private readonly Image timer;
        private float punch, sirenPhase;
        private bool perfect, lastHighlight;
        private int shownCount=-1;
        private string lastTask, lastWarning;

        public void Land(bool precise)
        {
            perfect=precise;
            punch=.65f;
        }

        public void ResetCatch()
        {
            punch=0;
            comboPanel.gameObject.SetActive(false);
        }

        public void TickCombo(ScoreManager score,float dt,bool hide)
        {
            punch=Mathf.Max(0,punch-dt);
            float remaining=score ? score.ChainFraction : 0;
            bool show=!hide && remaining>0;
            if(comboPanel.gameObject.activeSelf!=show) comboPanel.gameObject.SetActive(show);
            if(!show) return;
            int count=score.HijackComboCount;
            bool highlight=perfect && punch>0;
            if(count!=shownCount || highlight!=lastHighlight)
            {
                combo.SetText(highlight ? "PERFECT  x{0}" : "COMBO  x{0}",count);
                shownCount=count;
                lastHighlight=highlight;
                combo.color=highlight ? UIManager.Gold : Color.white;
            }
            float t=Mathf.Clamp01((.65f-punch)/.24f);
            comboPanel.localScale=Vector3.one*(1+.065f*Mathf.Sin(Mathf.PI*t));
            timer.color=remaining<.22f || count>=8 ? new Color32(255,96,75,255) :
                highlight || count>=5 ? new Color32(255,197,45,255) :
                count>=3 ? new Color32(58,248,178,255) : new Color32(70,218,255,255);
            timer.rectTransform.localScale=new Vector3(remaining,1,1);
        }

        public ChaseHud(RectTransform parent,TMP_FontAsset font,UIManager ui)
        {
            var corner=new Vector2(1,0);
            combo=UIStyleHelper.CreateIconPillBadge(parent,"Chain","",null,
                new Color(.035f,.062f,.13f,.93f),Color.white,Color.white,corner,corner,corner,
                new Vector2(-24,128),new Vector2(300,70),36,font);
            comboPanel=(RectTransform)combo.transform.parent;
            combo.textWrappingMode=TextWrappingModes.NoWrap;
            var timerBack=Strip(comboPanel,new Vector2(.07f,0),new Vector2(.93f,0));
            timerBack.color=UIManager.Panel;
            timerBack.rectTransform.sizeDelta=new Vector2(0,7);
            timerBack.rectTransform.anchoredPosition=new Vector2(0,8);
            timer=Strip(comboPanel,new Vector2(.07f,0),new Vector2(.93f,0));
            timer.rectTransform.pivot=new Vector2(0,.5f);
            timer.rectTransform.sizeDelta=new Vector2(0,7);
            timer.rectTransform.anchoredPosition=new Vector2(0,8);
            ResetCatch();
            Vector2 top = new Vector2(.5f,1);
            hand=new GameObject("Swipe direction",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            hand.rectTransform.SetParent(parent,false);
            hand.rectTransform.anchorMin=hand.rectTransform.anchorMax=top;
            hand.rectTransform.sizeDelta=new Vector2(113,113);
            hand.texture=Resources.Load<Texture2D>("UI/TurnHand");
            hand.raycastTarget=false;
            hand.enabled=false;
            label = UIStyleHelper.CreateIconPillBadge(parent,"Wanted","",null,
                new Color(.035f,.062f,.13f,.93f),Color.white,Color.white,Vector2.zero,Vector2.zero,Vector2.zero,
                new Vector2(24,128),new Vector2(708,70),32,font);
            panel=(RectTransform)label.transform.parent;
            label.enableAutoSizing=true;
            label.fontSizeMax=32;
            label.fontSizeMin=19;
            if(ui)
            {
                ui.SetHudFont(combo);
                ui.SetHudFont(label);
            }
            label.rectTransform.offsetMin=combo.rectTransform.offsetMin=new Vector2(16,13);
            label.rectTransform.offsetMax=combo.rectTransform.offsetMax=new Vector2(-16,2);
            combo.enableAutoSizing=true;
            combo.fontSizeMin=20;
            combo.fontSizeMax=36;
            label.textWrappingMode=TextWrappingModes.NoWrap;
            var rail=Strip(panel,new Vector2(.03f,0),new Vector2(.97f,0));
            rail.color=UIManager.Panel;
            rail.rectTransform.sizeDelta=new Vector2(0,7);
            rail.rectTransform.anchoredPosition=new Vector2(0,8);
            meter=Strip(panel,new Vector2(.03f,0),new Vector2(.97f,0));
            meter.rectTransform.pivot=new Vector2(0,.5f);
            meter.rectTransform.sizeDelta=new Vector2(0,7);
            meter.rectTransform.anchoredPosition=new Vector2(0,8);
            left=Strip(parent,new Vector2(0,.22f),new Vector2(.009f,.82f));
            right=Strip(parent,new Vector2(.991f,.22f),new Vector2(1,.82f));
        }

        private static Image Strip(RectTransform parent,Vector2 min,Vector2 max)
        {
            var obj=new GameObject("Pursuit light",typeof(RectTransform),typeof(Image));
            var strip=obj.GetComponent<Image>();
            strip.raycastTarget=false;
            var r=strip.rectTransform;
            r.SetParent(parent,false);
            r.anchorMin=min;
            r.anchorMax=max;
            r.offsetMin=r.offsetMax=Vector2.zero;
            return strip;
        }

        public void Tick(HighwayActionDirector director,bool guiding)
        {
            bool visible=!guiding && director!=null && !director.ShowingTurn && (director.AirEvent || director.Wanted>0 || director.InPursuit);
            bool chase=visible && director.InPursuit;
            if(panel.gameObject.activeSelf!=visible) panel.gameObject.SetActive(visible);
            hand.enabled=chase && director.Prompt;
            if (hand.enabled)
            {
                float side=director.RightExit ? 1 : -1;
                float t=Mathf.Repeat((HighwayActionDirector.InputDuration-director.RouteTime)*1.9f,1);
                float x=Mathf.SmoothStep(-95,180,t);
                hand.rectTransform.anchoredPosition=new Vector2(side*x,-285+16*Mathf.Sin(t*Mathf.PI));
                hand.rectTransform.localScale=new Vector3(side,1,1);
                hand.rectTransform.localRotation=Quaternion.Euler(0,0,-side*x*.09f);
                hand.color=new Color(1,1,1,Mathf.Clamp01(6*(1-t)));
            }
            left.enabled=right.enabled=chase;
            if(!chase || director.TurnHint!=null) lastWarning=null;
            if(!visible) return;
            float pressure=chase ? director.PursuitPressure : 0;
            sirenPhase=Mathf.Repeat(sirenPhase+Time.deltaTime*(6+6*pressure),Mathf.PI*2);
            float phase=(.5f+.5f*Mathf.Sin(sirenPhase))*(.45f+.55f*pressure);
            left.color=new Color(1,.12f,.16f,.15f+.55f*phase);
            right.color=new Color(.06f,.56f,1,.15f+.55f*(.45f+.55f*pressure-phase));
            if(director.AirEvent && director.LockSeconds>0)
            {
                lastWarning=null;
                float seconds=director.LockSeconds;
                label.color=seconds>2 ? new Color32(255,153,116,255) : UIManager.Gold;
                label.SetText("EMP  {0:1}s  /  DODGE OR HIJACK",Mathf.Max(.1f,3-seconds));
                meter.color=Color.Lerp(new Color(1,.85f,.08f),new Color(1,.1f,.04f),seconds/3);
                meter.rectTransform.localScale=new Vector3(seconds/3,1,1);
                return;
            }
            if(director.AirEvent)
            {
                label.color=UIManager.Ice;
                if(director.AirSeconds>0)
                    label.SetText("AIR PATROL  /  SURVIVE  {0:1}s",director.AirSeconds);
                else label.text="AIR ESCAPE";
                meter.color=UIManager.Ice;
                meter.rectTransform.localScale=new Vector3(director.AirFraction,1,1);
                return;
            }
            label.color=chase && director.TurnHint!=null ? director.TurnColor : Color.white;
            if (chase && director.TurnHint!=null)
            {
                if (director.TurnHint=="PERFECT!") label.text="PERFECT DRIFT  /  FEVER";
                else if (director.TurnHint=="EXIT LOCKED") label.text="EXIT CONFIRMED";
                else if (!director.Prompt) label.text="GET READY   /   WAIT FOR GREEN";
                else if(director.TurnColor==Color.cyan) label.text="SWIPE NOW  /  PERFECT";
                else label.SetText(director.RightExit ? "RIGHT    {0:1}s" : "LEFT    {0:1}s",
                    Mathf.Max(0,director.RouteTime));
                meter.color=director.TurnColor;
                meter.rectTransform.localScale=new Vector3(Mathf.Clamp01(director.RouteTime/(director.Prompt ? HighwayActionDirector.InputDuration : 3.6f+HighwayActionDirector.InputDuration)),1,1);
            }
            else
            {
                if(chase)
                {
                    string warning=director.OnTail ? "HIJACK NOW  /  " : director.Evading ? "EVADING  /  " : "";
                    if(lastTask!=director.ObjectiveText || lastWarning!=warning)
                    {
                        lastTask=director.ObjectiveText;
                        lastWarning=warning;
                        label.text=warning+lastTask;
                    }
                }
                else label.SetText("WANTED   {0} / 100",director.Wanted);
                meter.color=!chase ? new Color(1,.53f,.16f) :
                    director.EscapeOpen || director.Evading ? new Color(.2f,1,.65f) :
                    director.OnTail ? new Color(1,.22f,.14f) : Color.cyan;
                meter.rectTransform.localScale=new Vector3(chase ? (director.EscapeOpen ? 1 : pressure) : director.Wanted*.01f,1,1);
            }
        }
    }
}
