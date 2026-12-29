using HijackHighway.Gameplay.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    internal sealed class RaceMeters
    {
        private readonly RectTransform root, parent;
        private readonly TMP_FontAsset font;
        private readonly UIManager ui;
        private readonly RawImage fuel, pump, ring, sweep, glint;
        private readonly Texture2D mint, amber, red, normalIcon, alertIcon;
        private readonly TextMeshProUGUI percent, warning;
        private float lastFuel = 1f, refill = 1f, phase;
        private int shownFuel = -1, shownBonus = -1;
        private readonly RawImage magnetIcon;
        private readonly TextMeshProUGUI magnetTime;
        private int magnetSeconds = -1;
        private readonly GameObject alertPlate, magnetBadge;
        private readonly InkPlate alertInk;
        private readonly RectTransform guardBadge;
        private readonly TextMeshProUGUI guardCount;
        private int shownGuard=-1;
        private float guardKick;
        private readonly RectTransform feverStrip;
        private readonly RawImage heat, flame;
        private readonly TextMeshProUGUI feverLabel;
        private int lastSeconds=-2, heatPixels=-1;

        public RaceMeters(RectTransform container, TMP_FontAsset sharedFont,UIManager style)
        {
            parent = container;
            font = sharedFont;
            ui=style;
            root = (RectTransform)new GameObject("RaceMeters", typeof(RectTransform)).transform;
            root.SetParent(parent, false);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, 1f);
            root.sizeDelta = new Vector2(656, 126);
            root.anchoredPosition = new Vector2(24, -32);

            // Match the slanted ink counters without stretching the old dashboard texture.
            var dash=InkPlate.Chip(root,"Fuel ink",9,-36,636,72,UIManager.Ink,19);
            dash.rectTransform.anchorMin=dash.rectTransform.anchorMax=new Vector2(.5f,1);
            InkPlate.Chip(dash.transform,"Empty tank",-36,0,460,36,new Color32(55,69,96,255),10);
            fuel = Art("FuelMint", 71, 18, 460, 36, true);
            mint = (Texture2D)fuel.texture;
            amber = Load("FuelAmber");
            red = Load("FuelRed");
            pump = Art("Pump", 0, 0, 80, 80);
            normalIcon = (Texture2D)pump.texture;
            alertIcon = Load("Alert");
            ring = Art("Ring", -2, -2, 84, 84);
            sweep = Art("Sweep", 71, 18, 74, 36);
            glint = Art("Glint", 42, -5, 50, 50);
            percent = Label("FuelPercent", 583, 36, 100, 54, 46);
            if(ui)
            {
                var backing=InkPlate.Chip(root,"Fuel alert strip",0,0,224,38,UIManager.Ink);
                backing.rectTransform.anchorMin=backing.rectTransform.anchorMax=Vector2.up;
                backing.rectTransform.anchoredPosition=new Vector2(353,-36);
                alertPlate=backing.gameObject;
                alertInk=backing;
            }
            warning = Label("FuelWarning", 353, 36, 205, 34, 28);
            feverStrip=new GameObject("Fever tab",typeof(RectTransform)).GetComponent<RectTransform>();
            feverStrip.SetParent(root,false);
            feverStrip.anchorMin=feverStrip.anchorMax=Vector2.up;
            feverStrip.anchoredPosition=new Vector2(346,-98);
            feverStrip.sizeDelta=new Vector2(416,56);
            InkPlate.Chip(feverStrip,"Ink",0,0,416,56,UIManager.Ink,13);
            InkPlate.Chip(feverStrip,"Charge track",60,0,252,24,new Color32(57,72,99,255),7);
            heat=Art("Heat",0,0,252,24,true);
            heat.rectTransform.SetParent(feverStrip,false);
            heat.rectTransform.anchoredPosition=new Vector2(142,-28);
            flame=Art("Flame",0,0,64,64);
            flame.rectTransform.SetParent(feverStrip,false);
            flame.rectTransform.anchoredPosition=new Vector2(25,-27);
            feverLabel=Label("Fever",0,0,98,46,36);
            feverLabel.rectTransform.SetParent(feverStrip,false);
            feverLabel.rectTransform.anchoredPosition=new Vector2(94,-28);

            var magnetPlate=InkPlate.Chip(root,"Magnet ink",65,-99,132,53,UIManager.Ink,12);
            magnetPlate.rectTransform.anchorMin=magnetPlate.rectTransform.anchorMax=Vector2.up;
            magnetBadge=magnetPlate.gameObject;
            magnetIcon = Art("Workshop", 14, 77, 48, 48, false, "UI/");
            SkillReady.SetSticker(magnetIcon,3);
            magnetTime = Label("MagnetTime", 93, 100, 64, 40, 32);
            guardBadge=InkPlate.Chip(root,"Guard hits",607,-99,100,53,UIManager.Ink,12).rectTransform;
            guardBadge.anchorMin=guardBadge.anchorMax=Vector2.up;
            var guard=Art("Workshop",0,0,56,56,false,"UI/");
            SkillReady.SetSticker(guard,14);
            guard.rectTransform.SetParent(guardBadge,false);
            guard.rectTransform.anchoredPosition=new Vector2(31,-26);
            guardCount=Label("Hits",0,0,34,47,40);
            guardCount.rectTransform.SetParent(guardBadge,false);
            guardCount.rectTransform.anchoredPosition=new Vector2(70,-26);
            Tick(1f, null, false);
        }

        private static Texture2D Load(string key) => Resources.Load<Texture2D>("UI/RaceMeters/" + key);

        private RawImage Art(string key, float x, float y, float w, float h, bool fill = false, string folder = null)
        {
            var image = new GameObject(key, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.texture = folder == null ? Load(key) : Resources.Load<Texture2D>(folder + key);
            image.raycastTarget = false;
            var r = image.rectTransform;
            r.SetParent(root, false);
            r.anchorMin = r.anchorMax = Vector2.up;
            r.pivot = new Vector2(fill ? 0 : .5f, .5f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x + w * r.pivot.x, -y - h * .5f);
            return image;
        }

        private TextMeshProUGUI Label(string key, float x, float y, float w, float h, float size)
        {
            var label = UIStyleHelper.CreateArcadeLabel(root, key, "", size, Color.white,
                Vector2.zero, new Vector2(w, h), font);
            if(ui) ui.SetHudFont(label);
            var r = label.rectTransform;
            r.anchorMin = r.anchorMax = Vector2.up;
            r.pivot = Vector2.one * .5f;
            r.anchoredPosition = new Vector2(x, -y);
            label.raycastTarget = false;
            label.enableAutoSizing = true;
            label.fontSizeMin = size * .65f;
            label.fontSizeMax = size;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        // Crop both geometry and UVs so the chevrons remain the same size.
        private static void Fill(RawImage image, float fraction, float width)
        {
            image.rectTransform.sizeDelta = new Vector2(width * fraction, image.rectTransform.sizeDelta.y);
            image.uvRect = new Rect(0, 0, fraction, 1);
        }

        private float exitFrom, exitProgress = 1f;

        internal void BeginExitRefill()
        {
            exitFrom = lastFuel;
            exitProgress = refill = 0f;
        }

        private void Fever(ScoreManager score,float dt,bool quiet)
        {
            float left=CasualUpgradeHelper.ActiveFeverPowerupTimer;
            bool burning=left>0;
            float amount=burning ? left/Mathf.Max(.01f,CasualUpgradeHelper.FeverDuration)
                : score ? score.FeverChargeNormalized : 0;
            bool visible=burning || (!quiet && amount>0);
            if(feverStrip.gameObject.activeSelf!=visible) feverStrip.gameObject.SetActive(visible);
            if(!visible) return;

            int pixels=Mathf.Clamp(Mathf.RoundToInt(252*amount),1,252);
            if(heatPixels!=pixels)
            {
                heatPixels=pixels;
                Fill(heat,pixels/252f,252);
            }
            int seconds=burning ? Mathf.CeilToInt(left) : 0;
            if(seconds!=lastSeconds)
            {
                lastSeconds=seconds;
                if(burning) feverLabel.SetText("{0}S",seconds);
                else feverLabel.text="FEVER";
                feverLabel.color=burning ? (seconds<=2 ? new Color32(255,161,98,255) : UIManager.Gold) : Color.white;
                if(!burning) flame.rectTransform.localScale=Vector3.one;
            }
            if(burning && dt>0) flame.rectTransform.localScale=Vector3.one*(1.08f+.10f*Mathf.Sin(phase*1.6f));
        }

        public void Tick(float value, ScoreManager score, bool driving,bool quiet=false,int guardHits=0)
        {
            root.localScale = Vector3.one * Mathf.Min(.76f, parent.rect.width * .465f / 656f);
            float dt = Time.timeScale > 0 ? Time.unscaledDeltaTime : 0f;
            int remaining = Mathf.Max(0, Mathf.CeilToInt(CasualUpgradeHelper.ActiveMagnetPowerupTimer));
            if (remaining != magnetSeconds)
            {
                magnetSeconds = remaining;
                magnetBadge.SetActive(remaining>0);
                magnetIcon.enabled = magnetTime.enabled = remaining > 0;
                if (remaining > 0) magnetTime.SetText("{0}s", remaining);
            }
            if (remaining > 0)
                magnetIcon.rectTransform.localScale = Vector3.one * (1f + .18f * Mathf.Clamp01((CasualUpgradeHelper.ActiveMagnetPowerupTimer - 7.6f) / .4f));
            // Report actual absorbable hits, not temporary invulnerability.
            int hits=driving && !quiet ? guardHits : 0;
            if(hits!=shownGuard)
            {
                shownGuard=hits;
                guardBadge.gameObject.SetActive(hits>0);
                if(hits>0) guardCount.SetText("{0}",hits);
                guardKick=hits>0 ? .18f : 0f;
            }
            if(guardKick>0)
            {
                guardKick=Mathf.Max(0,guardKick-dt);
                guardBadge.localScale=Vector3.one*(1f+.09f*Mathf.Sin(Mathf.PI*guardKick/.18f));
            }
            Fever(score,dt,quiet);
            bool protectedFuel = driving && CasualUpgradeHelper.HoldFuel;
            bool low = driving && !protectedFuel && value <= .3f;
            phase += dt * (value <= .03f ? 13f : 7f);
            float pulse = .5f + .5f * Mathf.Sin(phase);
            fuel.texture = protectedFuel ? mint : value <= .3f ? red : value <= .45f ? amber : mint;
            // Animate only the gauge. Warnings always use the real tank level.
            if (!driving || low) exitProgress = 1f;
            exitProgress = Mathf.Min(1f, exitProgress + dt / .35f);
            float displayed = Mathf.SmoothStep(exitFrom, value, exitProgress);
            Fill(fuel, displayed, 460);
            int amount = Mathf.CeilToInt(displayed * 100);
            if (amount != shownFuel)
            {
                shownFuel = amount;
                percent.SetText("{0}%", amount);
            }
            pump.texture = low ? alertIcon : normalIcon;
            int tankBonus = CasualUpgradeHelper.FuelBonusPercent(CasualUpgradeHelper.GetFuelLevel());
            bool capacity = !quiet && !protectedFuel && !low && driving && tankBonus > 0 && value > .88f;
            ring.enabled = low;
            warning.enabled = low || capacity || protectedFuel;
            if(alertPlate && alertPlate.activeSelf!=warning.enabled) alertPlate.SetActive(warning.enabled);
            percent.color=low ? new Color32(255,145,117,255) : protectedFuel ? UIManager.Gold : Color.white;
            if(alertInk && warning.enabled)
                alertInk.color=low ? (value<=.03f ? new Color32(184,29,54,255) : new Color32(114,29,50,255)) : UIManager.Ink;
            if (protectedFuel)
            {
                shownBonus = -1;
                warning.text = "FUEL HELD";
                warning.color=UIManager.Gold;
            }
            if (capacity && shownBonus != tankBonus)
            {
                shownBonus = tankBonus;
                warning.SetText("TANK +{0}%", tankBonus);
                warning.color = Color.white;
            }
            if (low)
            {
                shownBonus = -1;
                ring.rectTransform.localScale = Vector3.one * (1f + pulse * .13f);
                ring.color = new Color(1, 1, 1, 1 - pulse * .45f);
                warning.text = value <= .03f ? "JUMP NOW!" : "LOW FUEL";
                warning.color = Color.white;
            }

            if (value > lastFuel + .01f) refill = 0;
            lastFuel = value;
            refill = Mathf.Min(1, refill + dt / .44f);
            float flash = Mathf.Sin(refill * Mathf.PI);
            pump.rectTransform.localScale = Vector3.one * (1 + (low ? pulse * .06f : flash * .1f));
            sweep.enabled = glint.enabled = refill < 1 && value > .22f;
            if (sweep.enabled)
            {
                sweep.rectTransform.anchoredPosition = new Vector2(114 + (460 * value - 86) * refill, -36);
                sweep.color = new Color(exitProgress < 1f ? .45f : 1f, 1f, 1f, flash);
                glint.rectTransform.localScale = Vector3.one * flash;
                glint.rectTransform.localRotation = Quaternion.Euler(0, 0, 90 * refill);
            }
        }
    }
}
