using HijackHighway.Gameplay.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// Pops up at the right after landing on a wanted car: its picture, coloured in as far as it is yours,
    /// and one box for each hijack it takes.
    internal sealed class HuntCard
    {
        private const float Seconds = 2.3f, Width = 330f, Height = 330f, Picture = 300f;
        private readonly RectTransform box;
        private readonly CanvasGroup group;
        internal bool Visible => box.gameObject.activeSelf && group.alpha>.01f;
        private readonly RawImage dark, bright;
        private readonly TextMeshProUGUI words;
        private readonly Image[] pips = new Image[8];
        private float age = 99f, from, to, low;
        private int car = -1, times;
        // The same card for a star of the map: a number of its own, because it may have to wait for a car.
        private readonly RawImage[] stars = new RawImage[3];
        private int starsOwned, starWon, waiting;

        internal HuntCard(RectTransform area, UIManager ui)
        {
            var cars = Resources.Load<Texture2D>("UI/Cars");
            box = new GameObject("Wanted car", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            box.SetParent(area, false);
            box.anchorMin = box.anchorMax = Vector2.one;
            box.sizeDelta = new Vector2(Width, Height);
            box.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
            group = box.GetComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            Plain("Shade", 8f, -9f, Width, Height, new Color(.05f, .07f, .16f, .55f));
            Plain("Edge", 0f, 0f, Width, Height, UIManager.Ink);
            Plain("Card", 0f, 0f, Width - 18f, Height - 18f, UIManager.Cream);
            dark = Car("Missing", cars, UIManager.Ink);
            bright = Car("Yours", cars, Color.white);
            bright.rectTransform.pivot = new Vector2(0f, .5f);
            for (int i = 0; i < pips.Length; i++) pips[i] = Plain("Hijack", 0f, -118f, 30f, 30f, UIManager.Ink);
            words = new GameObject("Words", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            words.transform.SetParent(box, false);
            words.rectTransform.anchoredPosition = new Vector2(0f, -66f);
            words.rectTransform.sizeDelta = new Vector2(Width - 34f, 60f);
            words.alignment = TextAlignmentOptions.Center;
            words.textWrappingMode = TextWrappingModes.NoWrap;
            words.enableAutoSizing = true;
            words.fontSizeMin = 26f;
            words.fontSizeMax = 46f;
            words.raycastTarget = false;
            if (ui) ui.SetHudFont(words);
            words.color = UIManager.Ink;
            var signs = Resources.Load<Texture2D>("UI/Lobby");
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i] = Car("Star", signs, Color.white);
                stars[i].rectTransform.anchoredPosition = new Vector2((i - 1) * 98f, 44f);
            }
            box.gameObject.SetActive(false);
        }

        private Image Plain(string id, float x, float y, float w, float h, Color paint)
        {
            var image = new GameObject(id, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(box, false);
            image.rectTransform.anchoredPosition = new Vector2(x, y);
            image.rectTransform.sizeDelta = new Vector2(w, h);
            image.color = paint;
            image.raycastTarget = false;
            return image;
        }

        private RawImage Car(string id, Texture2D sheet, Color paint)
        {
            var image = new GameObject(id, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.rectTransform.SetParent(box, false);
            image.texture = sheet;
            image.color = paint;
            image.raycastTarget = false;
            return image;
        }

        /// One picture of the sheet, or only its left part.
        internal static Rect Cut(int cell, float part = 1f) => new Rect(cell % 4 * .25f, (Rows - 1 - cell / 4) / Rows, .25f * part, 1f / Rows);
        internal static Rect CutCar(int car, float part = 1f) => Cut(CarHunt.Picture(car), part);
        private const float Rows = 6f;

        internal void ShowStar(int owned, int won)
        {
            starsOwned = owned;
            if (age < Seconds) { waiting = won; return; }
            starWon = won;
            waiting = 0;
            age = 0f;
            words.text = won == MapStars.Finish ? "MAP FINISHED" : won == MapStars.Event ? "BIG EVENT WON" : $"{MapStars.HijackGoal} HIJACKS HERE";
            Kind(true);
        }

        private void Kind(bool star)
        {
            if (!star) starWon = 0;
            dark.enabled = bright.enabled = !star;
            foreach (var pip in pips) pip.enabled = !star;
            foreach (var one in stars) one.enabled = star;
            box.gameObject.SetActive(true);
        }

        internal void Show(int which, int done)
        {
            Kind(false);
            car = which;
            times = done;
            age = 0f;
            int need = CarHunt.Needed[car];
            from = (done - 1f) / need;
            to = (float)done / need;
            words.text = done >= need ? "IT IS YOURS!" : $"{CarHunt.Cars[car].ToUpperInvariant()}  {done}/{need}";
            dark.uvRect = CutCar(car);
            float step = Mathf.Min(46f, (Width - 40f) / need);
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].gameObject.SetActive(i < need);
                pips[i].rectTransform.anchoredPosition = new Vector2((i - (need - 1) * .5f) * step, -122f);
                pips[i].rectTransform.sizeDelta = new Vector2(step - 8f, 26f);
            }
            box.gameObject.SetActive(true);
        }

        internal void Reset()
        {
            age = 99f;
            waiting = 0;
            box.gameObject.SetActive(false);
        }

        /// It waits for a strip to leave: both sit at the top of the screen.
        internal void Tick(bool hide, bool strip, float dt)
        {
            if (age >= Seconds) return;
            if (strip && age <= 0f) { group.alpha = 0f; low = 0f; return; }
            low = Mathf.MoveTowards(low, strip ? 1f : 0f, dt * 6f);          // a strip that comes later pushes it down
            age += dt;
            if (age >= Seconds)
            {
                int next = waiting;
                Reset();
                if (next != 0) ShowStar(starsOwned, next);
                return;
            }
            float enter = Mathf.Clamp01(age / .18f), leave = Mathf.Clamp01((Seconds - age) / .2f);
            float slide = 1f - (1f - enter) * (1f - enter);
            group.alpha = hide ? 0f : leave;
            box.anchoredPosition = new Vector2(Mathf.Lerp(260f, -186f, slide), -450f - 200f * low);
            float fill = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, (age - .3f) / .35f));
            float punch = age > .5f ? Mathf.Exp(-(age - .5f) * 8f) * Mathf.Cos((age - .5f) * 24f) : 0f;
            box.localScale = Vector3.one * (1f + .12f * punch);
            if (starWon != 0)
            {
                for (int i = 0; i < stars.Length; i++)
                {
                    bool fresh = starWon == 1 << i;
                    bool lit = (starsOwned >> i & 1) != 0 && (!fresh || age > .4f);
                    UIManager.SetSign(stars[i], lit ? UIManager.Mark.Star : UIManager.Mark.NoStar);
                    float grow = fresh ? Mathf.Clamp01((age - .4f) / .2f) : 1f;
                    stars[i].rectTransform.sizeDelta = Vector2.one * (fresh && lit ? Mathf.Lerp(200f, 112f, grow) : fresh ? 112f : 92f);
                }
                return;
            }
            const float height = Picture * 220f / 320f;
            dark.rectTransform.sizeDelta = new Vector2(Picture, height);
            dark.rectTransform.anchoredPosition = new Vector2(0f, 58f);
            bright.rectTransform.sizeDelta = new Vector2(Picture * fill, height);
            bright.rectTransform.anchoredPosition = new Vector2(-Picture * .5f, 58f);
            bright.uvRect = CutCar(car, fill);
            int need = CarHunt.Needed[car];
            for (int i = 0; i < need; i++)
                pips[i].color = i < times - 1 || i == times - 1 && age > .5f ? new Color32(255, 176, 26, 255) : new Color32(196, 182, 156, 255);
        }
    }
}
