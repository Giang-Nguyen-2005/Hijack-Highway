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
        private readonly RawImage fuel, heat, pump, ring, flame, sweep, glint;
        private readonly Texture2D mint, amber, red, normalIcon, alertIcon;
        private readonly TextMeshProUGUI percent, warning, heatTitle, heatValue;
        private float lastFuel = 1f, refill = 1f, phase;
        private int shownFuel = -1, shownBonus = -1, shownChain = -2, shownHeat = -1;
        private bool showingTimer;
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

            Art("Dashboard", 0, 0, 656, 118);
            fuel = Art("FuelMint", 71, 18, 460, 36, true);
            mint = (Texture2D)fuel.texture;
            amber = Load("FuelAmber");
            red = Load("FuelRed");
            heat = Art("Heat", 221, 76, 287, 18, true);
            flame = Art("Flame", 82, 61, 44, 48);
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
            heatTitle = Label("FeverTitle", 171, 85, 94, 34, 28);
            heatValue = Label("FeverValue", 548, 85, 76, 34, 29);
            Tick(1f, null, false);
        }

        private static Texture2D Load(string key) => Resources.Load<Texture2D>("UI/RaceMeters/" + key);

        private RawImage Art(string key, float x, float y, float w, float h, bool fill = false)
        {
            var image = new GameObject(key, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.texture = Load(key);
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

        public void Tick(float value, ScoreManager score, bool driving)
        {
            root.localScale = Vector3.one * Mathf.Min(.774f, parent.rect.width * .47f / 656f);
            float dt = Time.timeScale > 0 ? Time.unscaledDeltaTime : 0f;
            bool protectedFuel = driving && CasualUpgradeHelper.ActiveFeverPowerupTimer > 0f;
            bool low = driving && !protectedFuel && value <= .3f;
            phase += dt * (value <= .03f ? 13f : 7f);
            float pulse = .5f + .5f * Mathf.Sin(phase);
            fuel.texture = protectedFuel ? mint : value <= .3f ? red : value <= .45f ? amber : mint;
            Fill(fuel, value, 460);
            int amount = Mathf.CeilToInt(value * 100);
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
                sweep.color = new Color(1, 1, 1, flash);
                glint.rectTransform.localScale = Vector3.one * flash;
                glint.rectTransform.localRotation = Quaternion.Euler(0, 0, 90 * refill);
            }

            float seconds = CasualUpgradeHelper.ActiveFeverPowerupTimer;
            bool active = seconds > 0;
            heatTitle.color=active ? UIManager.Gold : Color.white;
            heatValue.color=active ? UIManager.Gold : Color.white;

            float charge = active ? seconds / CasualUpgradeHelper.FeverDuration :
                score != null ? score.FeverChargeNormalized : 0f;
            Fill(heat, Mathf.Clamp01(charge), 287);
            flame.rectTransform.localScale = Vector3.one * (active ? 1 + .15f * pulse : 1);
            int chain = active ? -1 : score != null ? score.NearMissChain : 0;
            if (chain != shownChain)
            {
                shownChain = chain;
                if (chain > 0) heatTitle.SetText("FEVER x{0}", chain);
                else heatTitle.text = active ? "RUSH" : "FEVER";
            }
            int units = Mathf.RoundToInt(active ? seconds * 10 : charge * 100);
            if (showingTimer != active || shownHeat != units)
            {
                showingTimer = active;
                shownHeat = units;
                if (active) heatValue.SetText("{0:1}s", units * .1f);
                else heatValue.SetText("{0}%", units);
            }
        }
    }
}
