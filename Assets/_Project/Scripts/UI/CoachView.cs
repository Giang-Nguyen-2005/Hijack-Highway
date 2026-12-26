using System.Collections.Generic;
using HijackHighway.Gameplay.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// The coach: one short line on a yellow plate under the top bar, a small touch dot low on the screen that shows the
    /// gesture, thin marks on the road. Burst words and an arrow sit on the thing they are about.
    /// HUDView.Tutorial decides what it says. Tools/UI/coach.py draws Resources/UI/Coach.png, shouts.py draws Words.png.
    internal sealed class CoachView
    {
        internal enum Hand { None, Drag, Hold, Release, Tap, SwipeLeft, SwipeRight }
        internal enum Mark { None, Corners, Ring }
        internal enum Word { None, Jump, Tap, Lost }

        private const float StripY = -196f, HandY = -.335f, HandSeconds = 3.2f;
        private static readonly Color Done = new Color32(71, 215, 176, 255), Waiting = new Color(1f, 1f, 1f, .45f);

        private readonly RectTransform area, strip, hand;
        private readonly CanvasGroup group;
        private readonly TextMeshProUGUI line;
        private readonly Image[] steps = new Image[3], corners = new Image[4], turn = new Image[3];
        private readonly Image dot, left, right, up, halo, ring, plate, burst, arrow;
        private readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        private Camera view;
        private Transform driver;

        private string text, shownText;
        private Hand pose, shownPose;
        private Mark mark;
        private Vector3 place;
        private int step;
        private float progress, side, clock, textAge, poseAge, wordAge;
        private Word word, shownWord;
        private Vector3 wordAt, arrowAt;
        private bool arrowOn, speaking;

        internal bool Visible => group.alpha > 0f;
        /// A strip crosses the screen where the line stands. Gestures and marks go on without it.
        internal bool Quiet;

        internal CoachView(RectTransform layout, UIManager ui)
        {
            area = new GameObject("Coach", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            area.SetParent(layout, false);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = area.offsetMax = Vector2.zero;
            group = area.GetComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            group.alpha = 0f;
            LoadArt();

            for (int i = 0; i < 3; i++) turn[i] = Picture(area, "Way", .62f);
            for (int i = 0; i < 4; i++)
            {
                corners[i] = Picture(area, "Corner", .74f);
                corners[i].rectTransform.pivot = new Vector2(20f / 88f, 68f / 88f);      // the bend of the bracket
            }
            ring = Picture(area, "Ring", 1f);
            arrow = Picture(area, "Down", 1f);
            burst = Picture(area, "Jump", 1f);

            hand = Box(area, "Hand");
            left = Picture(hand, "Way", .7f);
            right = Picture(hand, "Way", .7f);
            up = Picture(hand, "Way", .7f);
            left.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            up.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            halo = Picture(hand, "Halo", 1f);
            dot = Picture(hand, "Dot", .84f);

            strip = Box(area, "Strip");
            strip.anchorMin = strip.anchorMax = new Vector2(.5f, 1f);
            strip.anchoredPosition = new Vector2(0f, StripY);
            plate = Picture(strip, "Plate", 1f);
            plate.enabled = true;
            plate.type = Image.Type.Sliced;
            line = new GameObject("Line", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            line.transform.SetParent(strip, false);
            line.rectTransform.sizeDelta = new Vector2(860f, 92f);
            line.alignment = TextAlignmentOptions.Center;
            line.textWrappingMode = TextWrappingModes.NoWrap;
            line.enableAutoSizing = true;
            line.fontSizeMin = 36f;
            line.fontSizeMax = 62f;
            line.raycastTarget = false;
            if (ui) ui.SetHudFont(line);
            line.color = UIManager.Ink;
            for (int i = 0; i < 3; i++)
            {
                steps[i] = Picture(strip, "Dot", .22f);
                steps[i].rectTransform.anchoredPosition = new Vector2((i - 1) * 44f, -72f);
            }
            area.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- what to show this frame

        internal void Clear()
        {
            text = null;
            pose = Hand.None;
            mark = Mark.None;
            step = 0;
            side = 0f;
            word = Word.None;
            arrowOn = speaking = false;
        }

        internal Sprite Plate => art.TryGetValue("Plate", out var sprite) ? sprite : null;

        /// A gesture without a line.
        internal void Show(Hand gesture)
        {
            speaking = true;
            pose = gesture;
        }

        /// A burst word over a thing on the road, or under the top bar when it is about nothing in view.
        internal void Shout(Word what, Vector3 over = default)
        {
            speaking = true;
            word = what;
            wordAt = over;
        }

        internal void Arrow(Vector3 over)
        {
            speaking = arrowOn = true;
            arrowAt = over;
        }

        internal void Say(string words, Hand gesture = Hand.None)
        {
            text = words;
            pose = gesture;
            speaking = true;
        }

        /// Three dots under the line. Step 1 to 3 is the one in hand, 4 means all done.
        internal void Steps(int current, float done)
        {
            step = current;
            progress = done;
        }

        internal void Point(BaseVehicle car, Mark kind)
        {
            if (car) Point(car.transform.position + Vector3.up * .8f, kind);
        }

        internal void Point(Vector3 at, Mark kind)
        {
            place = at;
            mark = kind;
        }

        /// Chevrons on the road from the car toward a place this many metres to the side.
        internal void Lead(Transform from, float metres)
        {
            driver = from;
            side = metres;
        }

        // ---------------------------------------------------------------- drawing

        internal void Tick(float dt)
        {
            bool on = speaking;
            float alpha = Mathf.MoveTowards(group.alpha, on ? 1f : 0f, dt * (on ? 9f : 6f));
            if (area.gameObject.activeSelf != alpha > 0f) area.gameObject.SetActive(alpha > 0f);
            group.alpha = alpha;
            if (alpha <= 0f) { shownText = null; shownWord = Word.None; return; }
            clock += dt;
            textAge += dt;
            poseAge += dt;
            wordAge += dt;
            if (on)
            {
                bool talk = text != null && !Quiet;
                if (strip.gameObject.activeSelf != talk) strip.gameObject.SetActive(talk);
                if (text != shownText)
                {
                    textAge = 0f;
                    shownText = text;
                    if (text != null)
                    {
                        line.text = text;
                        plate.rectTransform.sizeDelta = new Vector2(Mathf.Min(line.GetPreferredValues(text).x, 860f) + 108f, 95f);
                    }
                }
                if (pose != shownPose) { shownPose = pose; poseAge = 0f; }
                for (int i = 0; i < 3; i++)
                {
                    Show(steps[i], step > 0);
                    if (step <= 0) continue;
                    steps[i].color = step > i + 1 ? Done : step == i + 1 ? UIManager.Gold : Waiting;
                    steps[i].rectTransform.localScale = Vector3.one * (step == i + 1 ? 1.25f + .5f * progress : 1f);
                }
            }
            // The line lands a little too large and settles.
            strip.localScale = Vector3.one * (1f + .3f * Mathf.Pow(1f - Mathf.Clamp01(textAge / .2f), 2f));
            DrawHand(on ? pose : Hand.None);
            DrawRoad(on);
            DrawShouts(on);
        }

        private void DrawShouts(bool on)
        {
            Vector2 at = default;
            float metre = 0f, half = area.rect.width * .5f, top = area.rect.height * .5f;
            bool any = on && word != Word.None;
            if (any && word != shownWord)
            {
                shownWord = word;
                wordAge = 0f;
                if (art.TryGetValue(word.ToString(), out var sprite))
                {
                    burst.sprite = sprite;
                    burst.rectTransform.sizeDelta = sprite.rect.size;
                }
            }
            if (!any && on) shownWord = Word.None;
            if (any)
            {
                if (word == Word.Lost) at = new Vector2(0f, top - 330f);
                else any = view && Place(wordAt, out at, out metre);
                Vector2 size = burst.rectTransform.sizeDelta * .5f;
                at.x = Mathf.Clamp(at.x, -half + size.x + 12f, half - size.x - 12f);
                at.y = Mathf.Min(at.y + (word == Word.Lost ? 0f : size.y), top - 190f - size.y);
                float pop = Mathf.Clamp01(wordAge / .14f), swing = Mathf.Exp(-wordAge * 5f) * Mathf.Sin(wordAge * 30f);
                burst.rectTransform.anchoredPosition = at;
                burst.rectTransform.localScale = Vector3.one * ((1.7f - .7f * pop) * (1f + .05f * Mathf.Sin(clock * 11f)));
                burst.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 9f * swing);
            }
            Show(burst, any);

            any = on && arrowOn && view && Place(arrowAt, out at, out metre);
            Show(arrow, any);
            if (any)
            {
                arrow.rectTransform.anchoredPosition = at + new Vector2(0f, 104f + 26f * Mathf.Abs(Mathf.Sin(clock * 6f)));
                arrow.rectTransform.localScale = Vector3.one * Mathf.Clamp(metre / 62f, .7f, 1.1f);
            }
        }

        private void DrawHand(Hand now)
        {
            // Shown long enough to be read, then out of the way. The first drive keeps it.
            float show = now == Hand.None ? 0f : step > 0 ? 1f : Mathf.Clamp01((HandSeconds - poseAge) / .4f);
            bool any = show > 0f;
            Show(dot, any);
            Show(left, any && now == Hand.Drag);
            Show(right, any && (now == Hand.Drag || now == Hand.SwipeLeft || now == Hand.SwipeRight));
            Show(up, any && now == Hand.Release);
            if (!any) { Show(halo, false); return; }
            float press = 1f, ripple = -1f, fade = 1f;
            var at = Vector2.zero;
            switch (now)
            {
                case Hand.Drag:
                {
                    float sway = Mathf.Sin(poseAge * 2.8f);
                    at.x = 96f * sway;
                    left.rectTransform.anchoredPosition = new Vector2(-196f, 0f);
                    right.rectTransform.anchoredPosition = new Vector2(196f, 0f);
                    left.color = new Color(1f, 1f, 1f, show * (.7f - .3f * sway));
                    right.color = new Color(1f, 1f, 1f, show * (.7f + .3f * sway));
                    break;
                }
                case Hand.Hold:
                    ripple = Mathf.Repeat(poseAge / 1.1f, 1f);
                    break;
                case Hand.Release:
                {
                    float c = Mathf.Repeat(poseAge, 1.2f);
                    float lift = Mathf.SmoothStep(0f, 1f, (c - .4f) / .2f);
                    press = 1f - lift;
                    fade = 1f - .75f * lift;
                    ripple = c > .4f && c < 1f ? (c - .4f) / .6f : -1f;
                    up.rectTransform.anchoredPosition = new Vector2(0f, 84f + 26f * lift);
                    up.color = new Color(1f, 1f, 1f, show);
                    break;
                }
                case Hand.Tap:
                {
                    float c = Mathf.Repeat(poseAge, .74f);
                    press = Mathf.Clamp01(1f - Mathf.Abs(c - .14f) / .14f);
                    ripple = c > .12f && c < .6f ? (c - .12f) / .48f : -1f;
                    break;
                }
                default:
                {
                    float way = now == Hand.SwipeLeft ? -1f : 1f, c = Mathf.Repeat(poseAge, .95f);
                    at.x = way * Mathf.Lerp(-170f, 130f, Mathf.SmoothStep(0f, 1f, c / .5f));
                    fade = Mathf.Clamp01(c / .1f) * (1f - Mathf.Clamp01((c - .7f) / .2f));
                    right.rectTransform.localScale = new Vector3(way, 1f, 1f);
                    right.rectTransform.anchoredPosition = new Vector2(way * (218f + 14f * Mathf.Sin(clock * 9f)), 0f);
                    right.color = new Color(1f, 1f, 1f, show);
                    break;
                }
            }
            if (now == Hand.Drag) right.rectTransform.localScale = Vector3.one;
            hand.anchoredPosition = new Vector2(0f, HandY * area.rect.height);
            dot.rectTransform.anchoredPosition = at;
            dot.rectTransform.localScale = Vector3.one * (1.2f - .2f * press);
            dot.color = new Color(1f, 1f, 1f, .94f * fade * show);
            Show(halo, ripple >= 0f);
            if (ripple < 0f) return;
            halo.rectTransform.anchoredPosition = at;
            halo.rectTransform.localScale = Vector3.one * Mathf.Lerp(.7f, 1.5f, ripple);
            halo.color = new Color(1f, 1f, 1f, (1f - ripple) * show);
        }

        private void DrawRoad(bool on)
        {
            if (!view) view = Camera.main;
            float metre = 0f;
            Vector2 at = default;
            bool seen = on && view && mark != Mark.None && Place(place, out at, out metre);
            for (int i = 0; i < 4; i++) Show(corners[i], seen && mark == Mark.Corners);
            Show(ring, seen && mark == Mark.Ring);
            if (seen && mark == Mark.Corners)
            {
                float beat = 1f + .06f * Mathf.Sin(clock * 7f);
                var half = new Vector2(Mathf.Clamp(metre * 1.6f, 58f, 230f), Mathf.Clamp(metre * 1.8f, 64f, 260f)) * beat;
                for (int i = 0; i < 4; i++)
                {
                    // Clockwise from the top left. The sprite is that first corner.
                    corners[i].rectTransform.anchoredPosition = at + new Vector2(i == 0 || i == 3 ? -half.x : half.x, i < 2 ? half.y : -half.y);
                    corners[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f * i);
                    corners[i].color = UIManager.Gold;
                }
            }
            else if (seen)
            {
                float width = Mathf.Clamp(metre * 6.2f, 300f, 760f) / 256f * (1f + .05f * Mathf.Sin(clock * 9f));
                ring.rectTransform.anchoredPosition = at;
                ring.rectTransform.localScale = new Vector3(width, width * .74f, 1f);
                ring.color = UIManager.Gold;
            }

            bool lead = on && view && driver && Mathf.Abs(side) > 1.2f &&
                Place(driver.position + new Vector3(side * .5f, 0f, 5.5f), out at, out metre);
            for (int i = 0; i < 3; i++)
            {
                Show(turn[i], lead);
                if (!lead) continue;
                float way = Mathf.Sign(side);
                turn[i].rectTransform.anchoredPosition = at + new Vector2(way * (i - 1) * 46f, 0f);
                turn[i].rectTransform.localScale = new Vector3(way, 1f, 1f);
                var paint = UIManager.Gold;
                paint.a = .35f + .65f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(clock * 6f - i * .9f)), 2f);
                turn[i].color = paint;
            }
        }

        /// Where a point of the world lies on the HUD, and how long a metre is there.
        private bool Place(Vector3 world, out Vector2 at, out float metre)
        {
            var canvas = line.canvas;
            var lens = !canvas || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector3 p = view.WorldToScreenPoint(world), q = view.WorldToScreenPoint(world + view.transform.right);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, p, lens, out at);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, q, lens, out var next);
            metre = next.x - at.x;
            return p.z > 0f;
        }

        private static void Show(Graphic part, bool on)
        {
            if (part.enabled != on) part.enabled = on;
        }

        // ---------------------------------------------------------------- parts

        private void LoadArt()
        {
            var sheet = Resources.Load<Texture2D>("UI/Coach");
            if (!sheet) return;
            void Cut(string id, float x, float y, float w, float h) =>
                art[id] = Sprite.Create(sheet, new Rect(x, y, w, h), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect);
            Cut("Ring", 0, 0, 256, 256);
            Cut("Halo", 258, 116, 140, 140);
            Cut("Corner", 424, 168, 88, 88);
            Cut("Dot", 258, 2, 112, 112);
            Cut("Way", 424, 6, 76, 108);
            sheet = Resources.Load<Texture2D>("UI/Words");
            if (!sheet) return;
            Cut("Jump", 0, 283, 452, 226);
            Cut("Tap", 449, 296, 347, 199);
            Cut("Lost", 27, 126, 494, 117);
            Cut("Down", 831, 107, 158, 168);
            art["Plate"] = Sprite.Create(sheet, new Rect(9, 8, 367, 95), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect,
                new Vector4(60f, 0f, 60f, 0f));
        }

        internal void Dispose()
        {
            foreach (var sprite in art.Values) Object.Destroy(sprite);
        }

        private static RectTransform Box(Transform parent, string id)
        {
            var box = new GameObject(id, typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(parent, false);
            return box;
        }

        private Image Picture(Transform parent, string id, float scale)
        {
            var picture = Box(parent, id).gameObject.AddComponent<Image>();
            picture.raycastTarget = false;
            picture.enabled = false;
            if (!art.TryGetValue(id, out var sprite)) return picture;
            picture.sprite = sprite;
            picture.rectTransform.sizeDelta = sprite.rect.size * scale;
            return picture;
        }
    }
}
