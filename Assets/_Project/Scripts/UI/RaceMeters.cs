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
        private readonly GameObject alertPlate;

        public RaceMeters(RectTransform container, TMP_FontAsset sharedFont,UIManager style)
        {
            parent = container;
            font = sharedFont;
            ui=style;
            root = (RectTransform)new GameObject("RaceMeters", typeof(RectTransform)).transform;
            root.SetParent(parent, false);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, 1f);
            root.sizeDelta = new Vector2(656, 118);
            root.anchoredPosition = new Vector2(19, -18);

            // Only the fuel row of the dashboard art. The lower Fever/Rush tab is left out.
            var dash = Art("Dashboard", 0, 0, 656, 70);
            dash.uvRect = new Rect(0, 1f - 140f / 236f, 1, 140f / 236f);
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
            percent = Label("FuelPercent", 582, 36, 92, 44, 39);
            if(ui)
            {
                var backing=ui.Art(root,"Fuel alert strip",0,0,224,34,UIManager.Ink);
                backing.rectTransform.anchorMin=backing.rectTransform.anchorMax=Vector2.up;
                backing.rectTransform.anchoredPosition=new Vector2(353,-36);
                alertPlate=backing.gameObject;
            }
            warning = Label("FuelWarning", 353, 36, 205, 34, 28);
            magnetIcon = Art("AutoSkills/VIP_GoldMagnet_Icon", 2, 85, 51, 51, false, "VFX/");
            magnetTime = Label("MagnetTime", 27, 152, 76, 37, 32);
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

        public void Tick(float value, ScoreManager score, bool driving)
        {
            root.localScale = Vector3.one * Mathf.Min(.774f, parent.rect.width * .47f / 656f);
            float dt = Time.timeScale > 0 ? Time.unscaledDeltaTime : 0f;
            int remaining = Mathf.Max(0, Mathf.CeilToInt(CasualUpgradeHelper.ActiveMagnetPowerupTimer));
            if (remaining != magnetSeconds)
            {
                magnetSeconds = remaining;
                magnetIcon.enabled = magnetTime.enabled = remaining > 0;
                if (remaining > 0) magnetTime.SetText("{0}s", remaining);
            }
            if (remaining > 0)
                magnetIcon.rectTransform.localScale = Vector3.one * (1f + .18f * Mathf.Clamp01((CasualUpgradeHelper.ActiveMagnetPowerupTimer - 7.6f) / .4f));
            bool protectedFuel = driving && CasualUpgradeHelper.ActiveFeverPowerupTimer > 0f;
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
            bool capacity = !protectedFuel && !low && driving && tankBonus > 0 && value > .88f;
            ring.enabled = low;
            warning.enabled = low || capacity || protectedFuel;
            if(alertPlate && alertPlate.activeSelf!=warning.enabled) alertPlate.SetActive(warning.enabled);
            percent.color=low ? new Color32(255,145,117,255) : protectedFuel ? UIManager.Gold : Color.white;
            if (protectedFuel)
            {
                shownBonus = -1;
                warning.text = "FUEL LOCKED";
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
                ring.color = new Color(1, 1, 1, 1 - pulse * .7f);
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
