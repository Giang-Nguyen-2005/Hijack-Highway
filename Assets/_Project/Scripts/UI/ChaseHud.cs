using HijackHighway.Gameplay.Environment;
using HijackHighway.Gameplay.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    internal sealed class ChaseHud
    {
        // Chase task: one short line under the top bar. It appears when its text changes
        // and fades out again, unless the line asks the player to act right now.
        private const float TaskHold = 2.4f, TaskFade = .35f;
        private const float TopY = -126f, TagHeight = 96f;
        // Combo: an "x10" stamp at the right edge, drawn like the cut-in titles
        // (cream/yellow halftone digits, navy ink, red "// COMBO //" tag). Clear of the car
        // and the rider, and only shown on milestones (x3, then x10, x20, ...).
        private const float ComboHold = 1.4f, ComboFade = .3f, ComboWarn = .22f;
        private const float FxFps = 24f, SlamTime = .12f, StampTilt = -7f, RushTime = .45f;
        private const float GlyphScale = 1f, GlyphOverlap = 24f, GlyphStagger = .05f;
        private const string GlyphOrder = "x0123456789";
        // Stamp centre, relative to the right edge and the height of the HUD.
        private static readonly Vector2 StampAnchor = new Vector2(1f,.6f), StampOffset = new Vector2(-175f,0f);
        private const string ComicSheet = "HighwayUI/ComicHud/ComicHud", FxSheet = "HighwayUI/ComicHud/ComboFx";

        private readonly TextMeshProUGUI label;
        private readonly Image meter, left, right;
        private readonly RectTransform panel;
        private readonly CanvasGroup panelGroup;
        private readonly RawImage hand;
        private readonly RectTransform stamp;
        private readonly CanvasGroup stampGroup;
        private readonly Image[] digits = new Image[5];
        private readonly Sprite[] glyphs = new Sprite[GlyphOrder.Length];
        private readonly int[] chars = new int[5];
        private readonly Image panelImage, comboTag, spark, speedLines;
        // Comic impact flipbook behind the digits (flash, burst, ring, shards). Own texture,
        // so it adds one draw call only while it plays (~0.33 s per milestone).
        private readonly Sprite[] fxFrames;
        private int fxShown=-1;
        private readonly Sprite chaseTag, urgentTag;
        private float punch, sirenPhase, taskAge = 99f, comboAge = 99f, sparkAge = 99f, linesClock, rush;
        private int tier;
        private bool perfect, lastHighlight, lastWarn, lastUrgent, hasGlyphs=true;
        private int shownCount=-1, shownWanted=-1;
        private string lastTask, lastWarning;

        public void Land(bool precise)
        {
            perfect=precise;
            punch=.65f;
        }

        public void ResetCatch()
        {
            punch=0;
            shownCount=-1;
            comboAge=sparkAge=99f;
            HideCombo();
        }

        // x3 is the first milestone, then every tenth: x10, x20, x30...
        private static int Milestone(int count) => count<3 ? 0 : count<10 ? 1 : 1+count/10;

        private void HideCombo()
        {
            if(stamp.gameObject.activeSelf) stamp.gameObject.SetActive(false);
        }

        // Places "x" and the digits side by side, centred, using each glyph's own width.
        private float stampFit=1f;
        private void Layout(int count)
        {
            // chars[0] is "x"; digit d is glyph 1+d. Up to four digits.
            int len=count>=1000 ? 4 : count>=100 ? 3 : count>=10 ? 2 : 1;
            int n=1+len, rest=Mathf.Min(count,9999);
            for(int i=n-1;i>=1;i--) { chars[i]=1+rest%10; rest/=10; }
            float total=0f;
            for(int i=0;i<n;i++) total+=glyphs[chars[i]].rect.width*GlyphScale;
            total-=GlyphOverlap*(n-1);
            // Leave the outer lane visible even when the number gains a digit.
            stampFit=Mathf.Min(.76f,214f/Mathf.Max(1,total));
            float x=-total*.5f;
            for(int i=0;i<digits.Length;i++)
            {
                var g=digits[i];
                bool on=i<n;
                if(g.enabled!=on) g.enabled=on;
                if(!on) continue;
                var sprite=glyphs[chars[i]];
                float w=sprite.rect.width*GlyphScale;
                g.sprite=sprite;
                g.rectTransform.sizeDelta=new Vector2(w,sprite.rect.height*GlyphScale);
                g.rectTransform.anchoredPosition=new Vector2(x+w*.5f,20f);
                x+=w-GlyphOverlap;
            }
        }

        public void TickCombo(ScoreManager score,float dt,bool hide,Transform car)
        {
            punch=Mathf.Max(0,punch-dt);
            float remaining=score ? score.ChainFraction : 0;
            int count=score && remaining>0 ? score.HijackComboCount : 0;
            if(count<shownCount || count<3) { shownCount=count; comboAge=sparkAge=99f; }
            if(hide)
            {
                // A prompt or a wanted-car card can outlive the milestone.
                shownCount=count;
                comboAge=sparkAge=99f;
                HideCombo();
                return;
            }
            if(count<3 || car==null)
            {
                HideCombo();
                return;
            }
            bool highlight=perfect && punch>0;
            bool warn=remaining<ComboWarn;
            if(Milestone(count)>Milestone(shownCount))
            {
                comboAge=sparkAge=0f;
                fxShown=-1;
                // Bigger milestones hit harder: x3 = 1, x10 = 2, x20 and up = 3.
                tier=Mathf.Min(3,Milestone(count));
                if(tier>=2) rush=RushTime;
                spark.rectTransform.localRotation=Quaternion.Euler(0,0,StampTilt+Random.Range(-25f,25f));
            }
            else
            {
                comboAge+=dt;
                sparkAge+=dt;
            }
            float alpha=1f-Mathf.Clamp01((comboAge-ComboHold)/ComboFade);
            bool visible=alpha>0f && hasGlyphs;
            if(count!=shownCount || highlight!=lastHighlight || warn!=lastWarn)
            {
                shownCount=count;
                lastHighlight=highlight;
                lastWarn=warn;
                Color tint=warn ? new Color(1f,.55f,.5f) : highlight ? new Color(1f,.92f,.6f) : Color.white;
                foreach(var g in digits) g.color=tint;
                if(visible) Layout(count);
            }
            if(!visible) { HideCombo(); return; }
            if(!stamp.gameObject.activeSelf) { stamp.gameObject.SetActive(true); Layout(count); }
            // Exit: a quick puff outwards while fading.
            float exit=Mathf.Clamp01((comboAge-ComboHold)/ComboFade);
            stampGroup.alpha=alpha;
            // Slam: drops from a big scale onto the screen like a rubber stamp,
            // squashes, overshoots and settles. Higher tiers start bigger.
            float slam=Mathf.Clamp01(comboAge/SlamTime);
            float k;
            if(slam<1f) k=Mathf.Lerp(1.12f+.04f*tier,1f,slam*slam);
            else
            {
                float t=comboAge-SlamTime;
                k=1f+.12f*Mathf.Exp(-12f*t)*Mathf.Cos(t*28f+Mathf.PI);
            }
            // Let the digits settle between hits. Pulse only as the chain expires.
            float beat=warn ? .035f*Mathf.Max(0f,Mathf.Sin(comboAge*17f)) : 0f;
            k*=stampFit*(1f+beat+.04f*exit);
            stamp.localScale=new Vector3(k,k,1f);
            // Impact shake, stronger on higher tiers.
            float shake=comboAge<SlamTime ? 0f : (2f+2f*tier)*Mathf.Exp(-18f*(comboAge-SlamTime));
            stamp.anchoredPosition=StampOffset+new Vector2(Mathf.Sin(comboAge*91f),Mathf.Cos(comboAge*77f))*shake;
            stamp.localRotation=Quaternion.Euler(0,0,StampTilt+shake*.35f*Mathf.Sin(comboAge*63f));
            for(int i=0;i<digits.Length;i++)
            {
                if(!digits[i].enabled) continue;
                // Digits pop in one after another, then bob slightly out of step.
                float p=(comboAge-SlamTime*.5f-GlyphStagger*i)/.18f;
                float pc=Mathf.Clamp01(p);
                float d=p<0f ? 0f : 1f+.5f*(1f-pc)*(1f-pc);
                var dr=digits[i].rectTransform;
                dr.localScale=new Vector3(d,d,1f);
                var pos=dr.anchoredPosition;
                dr.anchoredPosition=new Vector2(pos.x,20f+2f*Mathf.Sin(comboAge*8f+i*1.3f)*Mathf.Clamp01(1f-comboAge*2f));
            }
            // The tag whips in from the right after the digits land.
            float tagIn=Mathf.Clamp01((comboAge-.12f)/.16f);
            float tagEase=1f-(1f-tagIn)*(1f-tagIn)*(1f-tagIn);
            comboTag.rectTransform.anchoredPosition=new Vector2(14f+(1f-tagEase)*140f,-72f);
            comboTag.color=new Color(1,1,1,tagIn);
            int fx=fxFrames.Length==0 ? -1 : Mathf.FloorToInt(sparkAge*FxFps);
            bool sparking=fx>=0 && fx<fxFrames.Length;
            if(spark.enabled!=sparking) spark.enabled=sparking;
            if(sparking && fx!=fxShown)
            {
                fxShown=fx;
                spark.sprite=fxFrames[fx];
                // Higher tiers burst a little bigger.
                spark.rectTransform.localScale=Vector3.one*(1f+.12f*(tier-1));
            }
        }

        // Manga speed lines around the screen edge while Fever runs.
        public void TickSpeedLines(bool fever,float dt)
        {
            if(speedLines==null) return;
            // Big combo milestones (x10+) flash the lines briefly too.
            rush=Mathf.Max(0f,rush-dt);
            bool on=fever || rush>0f;
            if(speedLines.enabled!=on) speedLines.enabled=on;
            if(!on) return;
            float a=fever ? .55f : .7f*Mathf.Clamp01(rush/RushTime*2f);
            if(!Mathf.Approximately(speedLines.color.a,a)) speedLines.color=new Color(1,1,1,a);
            // Flip the sheet every few frames so the lines flicker like hand-drawn panels.
            linesClock+=dt;
            if(linesClock<.07f) return;
            linesClock=0f;
            var r=speedLines.rectTransform;
            r.localScale=new Vector3(Random.value<.5f ? -1 : 1,Random.value<.5f ? -1 : 1,1);
        }

        private static Sprite Find(Sprite[] sheet,string name)
        {
            if(sheet!=null) foreach(var s in sheet) if(s.name==name) return s;
            return null;
        }

        private static Image Sticker(RectTransform parent,string name,Sprite sprite,Vector2 size)
        {
            var image=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent,false);
            image.rectTransform.anchorMin=image.rectTransform.anchorMax=image.rectTransform.pivot=Vector2.one*.5f;
            image.rectTransform.sizeDelta=size;
            image.sprite=sprite;
            image.raycastTarget=false;
            image.enabled=false;
            return image;
        }

        public ChaseHud(RectTransform parent,TMP_FontAsset font,UIManager ui)
        {
            // All comic HUD sprites share one texture, so they batch together.
            var sheet=Resources.LoadAll<Sprite>(ComicSheet);
            chaseTag=Find(sheet,"ChaseTag");
            urgentTag=Find(sheet,"UrgentTag");
            var lines=Find(sheet,"SpeedLines");
            if(lines)
            {
                speedLines=Sticker(parent,"Speed lines",lines,Vector2.zero);
                var lr=speedLines.rectTransform;
                lr.anchorMin=Vector2.zero;
                lr.anchorMax=Vector2.one;
                lr.offsetMin=new Vector2(-80,-80);
                lr.offsetMax=new Vector2(80,80);
                speedLines.color=new Color(1,1,1,.55f);
                lr.SetAsFirstSibling();
            }
            for(int i=0;i<GlyphOrder.Length;i++)
            {
                glyphs[i]=Find(sheet,"Glyph_"+GlyphOrder[i]);
                if(!glyphs[i]) hasGlyphs=false;
            }
            stamp=new GameObject("Combo stamp",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<RectTransform>();
            stamp.SetParent(parent,false);
            stamp.anchorMin=stamp.anchorMax=StampAnchor;
            stamp.sizeDelta=new Vector2(320,220);
            stamp.localRotation=Quaternion.Euler(0,0,StampTilt);
            stampGroup=stamp.GetComponent<CanvasGroup>();
            stampGroup.blocksRaycasts=stampGroup.interactable=false;
            fxFrames=Resources.LoadAll<Sprite>(FxSheet);
            System.Array.Sort(fxFrames,(a,b)=>string.CompareOrdinal(a.name,b.name));
            spark=Sticker(stamp,"Combo burst fx",null,new Vector2(332,332));
            spark.rectTransform.anchoredPosition=new Vector2(0,14);
            comboTag=Sticker(stamp,"Combo tag",Find(sheet,"ComboTag"),new Vector2(196,62));
            comboTag.enabled=comboTag.sprite!=null;
            for(int i=0;i<digits.Length;i++)
            {
                digits[i]=Sticker(stamp,"Combo digit",null,Vector2.zero);
                digits[i].rectTransform.pivot=new Vector2(.5f,.5f);
            }
            stamp.gameObject.SetActive(false);
            Vector2 top = new Vector2(.5f,1);
            hand=new GameObject("Swipe direction",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
            hand.rectTransform.SetParent(parent,false);
            hand.rectTransform.anchorMin=hand.rectTransform.anchorMax=top;
            hand.rectTransform.sizeDelta=new Vector2(113,113);
            hand.texture=Resources.Load<Texture2D>("UI/TurnHand");
            hand.raycastTarget=false;
            hand.enabled=false;
            label = UIStyleHelper.CreateIconPillBadge(parent,"Chase task","",null,
                new Color(.035f,.062f,.13f,.93f),Color.white,Color.white,top,top,top,
                new Vector2(0,TopY),new Vector2(620,58),30,font);
            panel=(RectTransform)label.transform.parent;
            panelImage=panel.GetComponent<Image>();
            bool comic=chaseTag && urgentTag && panelImage;
            if(comic)
            {
                // Torn ink band from the comic sheet. Height 84 keeps the halftone ends readable;
                // the multiplier scales the 72px slice borders down with the band height.
                panel.sizeDelta=new Vector2(620,TagHeight);
                panelImage.sprite=chaseTag;
                panelImage.type=Image.Type.Sliced;
                panelImage.pixelsPerUnitMultiplier=128f/TagHeight;
                panelImage.color=Color.white;
            }
            panelGroup=panel.gameObject.AddComponent<CanvasGroup>();
            panelGroup.blocksRaycasts=false;
            panelGroup.interactable=false;
            label.enableAutoSizing=true;
            label.fontSizeMax=36;
            label.fontSizeMin=18;
            if(ui)
            {
                ui.SetHudFont(label);
            }
            label.rectTransform.offsetMin=comic ? new Vector2(54,34) : new Vector2(16,11);
            label.rectTransform.offsetMax=comic ? new Vector2(-70,-22) : new Vector2(-16,1);
            label.textWrappingMode=TextWrappingModes.NoWrap;
            var rail=Strip(panel,new Vector2(.03f,0),new Vector2(.97f,0));
            rail.color=UIManager.Panel;
            meter=Strip(panel,new Vector2(.03f,0),new Vector2(.97f,0));
            meter.rectTransform.pivot=new Vector2(0,.5f);
            foreach(var bar in new[]{rail,meter})
            {
                var br=bar.rectTransform;
                if(comic)
                {
                    // Sits on the band's yellow stripe, inside the torn ends.
                    br.anchorMin=Vector2.zero;
                    br.anchorMax=Vector2.right;
                    br.offsetMin=new Vector2(44,23);
                    br.offsetMax=new Vector2(-66,30);
                }
                else
                {
                    br.sizeDelta=new Vector2(0,6);
                    br.anchoredPosition=new Vector2(0,7);
                }
            }
            left=Strip(parent,new Vector2(0,.22f),new Vector2(.009f,.82f));
            right=Strip(parent,new Vector2(.991f,.22f),new Vector2(1,.82f));
            panel.gameObject.SetActive(false);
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

        // Called whenever the line receives new text. Restarts the hold timer.
        private void Changed() => taskAge=0f;

        public void Tick(HighwayActionDirector director,bool guiding)
        {
            // In the closing event of a map the coach speaks; only MOVE AWAY! comes from here.
            bool mute=director!=null && director.FinaleOn && director.LockSeconds<=0;
            bool visible=!guiding && !mute && director!=null && !director.ShowingTurn && (director.AirEvent || director.Wanted>0 || director.InPursuit);
            bool chase=visible && director.InPursuit;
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
            left.enabled=right.enabled=chase && director.TurnHint==null;
            if(!chase || director.TurnHint!=null) lastWarning=null;
            // The direction ribbon owns the timer during a junction. Keep only the hand and edge lights.
            if(!visible || director.TurnHint!=null)
            {
                shownWanted=-1;
                lastTask=null;
                if(panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                return;
            }
            float pressure=chase ? director.PursuitPressure : 0;
            sirenPhase=Mathf.Repeat(sirenPhase+Time.deltaTime*(6+6*pressure),Mathf.PI*2);
            float phase=(.5f+.5f*Mathf.Sin(sirenPhase))*(.45f+.55f*pressure);
            left.color=new Color(1,.12f,.16f,.15f+.55f*phase);
            right.color=new Color(.06f,.56f,1,.15f+.55f*(.45f+.55f*pressure-phase));
            if(Time.timeScale>0f) taskAge+=Time.unscaledDeltaTime;
            // Urgent lines need the player's input and stay on screen.
            bool urgent=director.AirEvent || (chase && (director.OnTail || director.Evading));
            if(urgent!=lastUrgent && panelImage && chaseTag && urgentTag)
            {
                lastUrgent=urgent;
                panelImage.sprite=urgent ? urgentTag : chaseTag;
            }
            float alpha=urgent ? 1f : 1f-Mathf.Clamp01((taskAge-TaskHold)/TaskFade);
            bool show=alpha>0f;
            if(panel.gameObject.activeSelf!=show) panel.gameObject.SetActive(show);
            if(show) panelGroup.alpha=alpha;
            if(director.AirEvent && director.LockSeconds>0)
            {
                lastWarning=null;
                lastTask=null;
                shownWanted=-1;
                if(!show) return;
                float seconds=director.LockSeconds;
                label.color=Color.white;
                label.text="MOVE AWAY!";
                meter.color=Color.Lerp(new Color(1,.85f,.08f),new Color(1,.1f,.04f),seconds/3);
                meter.rectTransform.localScale=new Vector3(seconds/3,1,1);
                return;
            }
            if(director.AirEvent)
            {
                lastTask=null;
                shownWanted=-1;
                if(!show) return;
                label.color=Color.white;
                int left=director.AirSeconds>0 ? director.AirStrikesLeft : 0;
                if(left>1) label.SetText("HELICOPTER  {0} STRIKES LEFT",left);
                else label.text=left==1 ? "HELICOPTER  LAST STRIKE" : "HELICOPTER GONE";
                meter.color=UIManager.Ice;
                meter.rectTransform.localScale=new Vector3(left/(float)PatrolAir.Strikes,1,1);
                return;
            }
            label.color=Color.white;
            if(chase)
            {
                shownWanted=-1;
                // One order at a time: with a patrol on the bumper the task can wait.
                string warning=director.OnTail ? "HIJACK NOW!" : "";
                if(lastTask!=director.ObjectiveText || lastWarning!=warning)
                {
                    lastTask=director.ObjectiveText;
                    lastWarning=warning;
                    label.text=warning.Length>0 ? warning : lastTask;
                    Changed();
                }
            }
            else
            {
                lastTask=null;
                if(shownWanted!=director.Wanted)
                {
                    // Rewriting identical text still dirties the TMP mesh and its Canvas.
                    shownWanted=director.Wanted;
                    label.SetText("WANTED  {0}%",shownWanted);
                    Changed();
                }
            }
            if(!show) return;
            meter.color=!chase ? new Color(1,.53f,.16f) :
                director.EscapeOpen || director.Evading ? new Color(.2f,1,.65f) :
                director.OnTail ? new Color(1,.22f,.14f) : Color.cyan;
            meter.rectTransform.localScale=new Vector3(chase ? (director.EscapeOpen ? 1 : pressure) : director.Wanted*.01f,1,1);
        }
    }
}
