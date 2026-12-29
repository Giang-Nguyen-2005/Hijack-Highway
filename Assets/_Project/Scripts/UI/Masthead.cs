using UnityEngine;
using UnityEngine.UI;
using HijackHighway.Systems.Audio;

namespace HijackHighway.UI
{
    /// The name of the game in moving parts: the J is a grappling hook, two eyes look out of the A.
    /// The launch screen drives Play; in the lobby the eyes glance about now and then.
    /// Everything is measured in points of the drawing, 2061 wide, y down. Tools/UI/logo.py cuts the sheet and prints the tables below.
    internal sealed class Masthead : MonoBehaviour
    {
        internal const float Hit = .80f, Settled = 1.62f;       // HIJACK is in its place; the eyes have looked both ways
        private const float Width = 2061f, SheetW = 2048f, SheetH = 780f, RopeScale = 1.8f;
        private const float Every = 6.5f, Glance = .9f;

        private static readonly Vector2 Middle = new(1035, 405), Ring = At(938, 96), Winch = At(-600, -560), Stem = At(75, 250);
        // Eyes: where the pupils are when he looks left and right.
        private static readonly Vector2[] Left = { At(1075, 278.5f), At(1229, 282.5f) }, Right = { At(1128, 290), At(1278, 269.5f) };

        private static readonly Rect[] EyeCut = { new Rect(375, 504, 47, 29), new Rect(426, 504, 44, 29) }, EyeBox = { new Rect(1053, 265, 97.92f, 60.42f), new Rect(1208, 253, 91.67f, 60.42f) };
        private const float RopeW = 2040, RopeH = 30;

        private RectTransform wayBack, jackBack, way, jack, hook, claw;
        private RawImage rope;
        private readonly RawImage[] lids = new RawImage[2], pupils = new RawImage[2];
        private readonly Image[] ticks = new Image[16];
        private readonly Graphic[] fading = new Graphic[2];
        private Texture2D sheet;
        private CanvasGroup group;
        private float heard = -1, clock;
        private bool launching;

        internal Vector2 Shake { get; private set; }

        private static Vector2 At(float x, float y) => new(x - Middle.x, Middle.y - y);

        internal static Masthead Make(Transform parent, float width)
        {
            var sheet = Resources.Load<Texture2D>("HighwayUI/StreetPrint/Masthead");
            if (!sheet) return null;
            var root = Node(parent, "Wordmark");
            root.localScale = Vector3.one * (width / Width);
            var made = root.gameObject.AddComponent<Masthead>();
            made.sheet = sheet;
            made.Build();
            return made;
        }

        private static RectTransform Node(Transform parent, string id)
        {
            var rect = new GameObject(id, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        private RawImage Part(Transform parent, string id, Rect cut, Rect box)
        {
            var image = Node(parent, id).gameObject.AddComponent<RawImage>();
            image.texture = sheet;
            image.raycastTarget = false;
            image.uvRect = new Rect(cut.x / SheetW, 1 - cut.yMax / SheetH, cut.width / SheetW, cut.height / SheetH);
            image.rectTransform.sizeDelta = box.size;
            image.rectTransform.anchoredPosition = At(box.center.x, box.center.y);
            return image;
        }

        private void Build()
        {
            var root = transform;
            wayBack = Node(root, "Highway plate");
            jackBack = Node(root, "Hijack plate");
            way = Node(root, "Highway");
            jack = Node(root, "Hijack");
            fading[0] = Part(wayBack, "WayBack", new Rect(4, 279, 998, 221), new Rect(-1, 349, 2079.17f, 460.42f));
            Part(jackBack, "JackBack", new Rect(4, 4, 924, 271), new Rect(60, -4, 1925, 564.58f));
            fading[1] = Part(way, "Way", new Rect(1006, 279, 966, 183), new Rect(30, 383, 2012.5f, 381.25f));
            Part(jack, "Jack", new Rect(932, 4, 885, 231), new Rect(91, 15, 1843.75f, 481.25f));
            hook = Node(jack, "J");
            Part(hook, "Hook", new Rect(4, 504, 168, 206), new Rect(654, 33, 350, 429.17f));
            for (int i = 0; i < 2; i++) lids[i] = Part(jack, "Eye", EyeCut[i], EyeBox[i]);
            for (int i = 0; i < 2; i++) pupils[i] = Part(jack, "Pupil", new Rect(474, 504, 18, 18), new Rect(262, 262, 37.5f, 37.5f));
            claw = Node(root, "Thrown hook");
            Part(claw, "Claw", new Rect(176, 504, 195, 234), new Rect(625, 4, 406.25f, 487.5f));
            rope = Part(root, "Rope", new Rect(4, 744, 2040, 30), new Rect(0, 0, RopeW, RopeH));
            for (int i = 0; i < ticks.Length; i++)
            {
                ticks[i] = Node(root, "Tick").gameObject.AddComponent<Image>();
                ticks[i].raycastTarget = false;
                ticks[i].color = i % 2 == 0 ? new Color32(255, 198, 10, 255) : new Color32(255, 241, 214, 255);
            }
            for (int i = 0; i < 2; i++) pupils[i].rectTransform.anchoredPosition = Right[i];
            Launch(false);
        }

        private void Launch(bool on)
        {
            launching = on;
            claw.gameObject.SetActive(false);
            rope.gameObject.SetActive(false);
            foreach (var tick in ticks) if (tick) tick.gameObject.SetActive(false);
        }

        private static float Step(float a, float b, float t) => Mathf.Clamp01((t - a) / (b - a));

        private static void Place(RectTransform part, Vector2 pivot, Vector2 offset, float angle, float sx = 1, float sy = 1)
        {
            var turn = Quaternion.Euler(0, 0, -angle * Mathf.Rad2Deg);
            part.localScale = new Vector3(sx, sy, 1);
            part.localRotation = turn;
            part.anchoredPosition = pivot + offset - (Vector2)(turn * new Vector3(pivot.x * sx, pivot.y * sy));
        }

        /// How far HIJACK still is from its place: it shows itself, sticks for a moment, and comes with a jerk.
        private static float Pull(float t)
        {
            if (t < .47f) return Mathf.Lerp(2800, 610, UIStyleHelper.Entrance(Step(.34f, .47f, t)));
            if (t < .60f) return 610 - 55 * Step(.47f, .60f, t) + 13 * Mathf.Sin(t * 150);
            if (t < Hit) return 555 - 620 * Mathf.Pow(Step(.60f, Hit, t), 2.6f);
            float u = t - Hit;
            return -65 * Mathf.Cos(u * 26) * Mathf.Exp(-u * 13);
        }

        /// The launch, t seconds after its first frame.
        internal void Play(float t)
        {
            if (!launching)
            {
                Launch(true);
                foreach (var tick in ticks) tick.gameObject.SetActive(false);
            }
            Sound(t);
            float u = Mathf.Max(0, t - Hit);

            // HIGHWAY is stamped on the page and takes the blow of HIJACK.
            float land = Step(0, .20f, t), blow = Mathf.Exp(-u * 12) * Mathf.Sin(u * 42);
            float size = land < 1 ? 1.7f - .7f * Mathf.Pow(land, 2.6f) : 1 - .045f * Mathf.Exp(-(t - .2f) * 16) * Mathf.Cos((t - .2f) * 45);
            Place(wayBack, Vector2.zero, new Vector2(-34 * blow, 0), -.07f * (1 - land) + .012f * blow, size, size);
            Place(way, Vector2.zero, new Vector2(-34 * blow, 0), -.07f * (1 - land) + .012f * blow, size, size);
            foreach (var part in fading) part.color = new Color(1, 1, 1, Mathf.Min(1, land * 3));

            // HIJACK hangs on its own J.
            bool there = t >= .34f;
            jack.gameObject.SetActive(there);
            jackBack.gameObject.SetActive(there);
            float stretch = t < Hit ? .10f * Step(.60f, .78f, t) : -.075f * Mathf.Exp(-u * 15) * Mathf.Cos(u * 30);
            float lean = t < Hit ? .035f * Step(.34f, .47f, t) * (1 - Step(.7f, Hit, t)) : -.02f * blow;
            var pull = new Vector2(there ? Pull(t) : 2800, 0);
            Place(jackBack, Stem, pull, lean, 1 + stretch, 1 - .8f * stretch);
            Place(jack, Stem, pull, lean, 1 + stretch, 1 - .8f * stretch);
            Place(hook, Ring, Vector2.zero, .06f * Mathf.Exp(-u * 7) * Mathf.Sin(u * 28));
            Look(Mathf.SmoothStep(0, 1, Step(1.12f, 1.22f, t)), t >= Hit && t < Hit + .13f ? Mathf.Min(1, Mathf.Abs(u - .055f) / .06f) : 1);

            // The hook flies out, the rope brings the word back and lets go of it.
            bool thrown = t > .12f && t < .34f;
            claw.gameObject.SetActive(thrown);
            var end = Winch;
            if (thrown)
            {
                float f = Step(.12f, .33f, t);
                end = At(-500 + 3400 * f, 96);
                Place(claw, Ring, end - Ring, -Mathf.PI / 2 + .25f * (1 - f));
            }
            else if (there && t < Hit) end = jack.anchoredPosition + (Vector2)(jack.localRotation * Vector3.Scale(jack.localScale, Ring));
            else if (there) end = Vector2.Lerp(Ring, Winch, Mathf.Pow(Step(0, .16f, u), 1.5f));
            Rope(end);

            float burst = u / .26f;
            for (int i = 0; i < ticks.Length; i++)
            {
                bool on = u > 0 && burst < 1;
                ticks[i].gameObject.SetActive(on);
                if (!on) continue;
                float angle = (i + .5f) / ticks.Length * 2 * Mathf.PI, near = 1 + .45f * UIStyleHelper.Entrance(burst), far = near + .22f * (1 - burst);
                var way2 = new Vector2(Mathf.Cos(angle) * 960, -Mathf.Sin(angle) * 480);
                var line = ticks[i].rectTransform;
                line.anchoredPosition = way2 * ((near + far) * .5f);
                line.sizeDelta = new Vector2(way2.magnitude * (far - near), Mathf.Max(3, 24 * (1 - burst)));
                line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(way2.y, way2.x) * Mathf.Rad2Deg);
            }
            Shake = u > 0 && u < .12f ? new Vector2(0, 9 * Mathf.Sin(u * 110) * (1 - u / .12f)) : Vector2.zero;
        }

        /// Hidden while the wordmark of the launch flies to its place.
        internal void Show(bool on)
        {
            if (!group) group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = on ? 1 : 0;
            clock = 0;
            Look(1, 1);
        }

        /// Brings the wordmark of the launch to the place of this one; f runs from 0 to 1.
        internal void Receive(Transform flying, Vector3 from, float size, float f)
        {
            flying.position = Vector3.Lerp(from, transform.position, f);
            flying.rotation = Quaternion.Slerp(Quaternion.identity, transform.rotation, f);
            float here = transform.lossyScale.x / Mathf.Max(1e-5f, flying.parent.lossyScale.x);
            flying.localScale = Vector3.one * Mathf.Lerp(size, here, f);
        }

        private void Rope(Vector2 end)
        {
            var line = end - Winch;
            float length = line.magnitude, whole = RopeW * RopeScale;
            rope.gameObject.SetActive(length > 1);
            if (length <= 1) return;
            var uv = rope.uvRect;
            uv.width = Mathf.Min(1, length / whole) * RopeW / SheetW;
            rope.uvRect = uv;
            var part = rope.rectTransform;
            part.sizeDelta = new Vector2(length, RopeH * RopeScale);
            part.anchoredPosition = Winch + line * .5f;
            part.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(line.y, line.x) * Mathf.Rad2Deg);
        }

        /// side 0 looks left, 1 right; open 0 has the lids shut.
        private void Look(float side, float open)
        {
            for (int i = 0; i < 2; i++)
            {
                var eye = lids[i];
                var cut = EyeCut[i];
                var box = EyeBox[i];
                eye.uvRect = new Rect(cut.x / SheetW, 1 - cut.yMax / SheetH, cut.width / SheetW, cut.height * open / SheetH);
                eye.rectTransform.sizeDelta = new Vector2(box.width, box.height * open);
                eye.rectTransform.anchoredPosition = At(box.center.x, box.yMax - box.height * open * .5f);
                pupils[i].rectTransform.anchoredPosition = Vector2.Lerp(Left[i], Right[i], side);
                pupils[i].enabled = open > .5f;
            }
        }

        private void Sound(float t)
        {
            void Cue(float at, string sound, float gain, float pitch)
            {
                if (at > heard && at <= t) AudioService.Comic(sound, gain, pitch);
            }
            Cue(.15f, "Land", .40f, 1.1f);
            Cue(.16f, "Throw", .55f, 1f);
            Cue(.36f, "Catch", .50f, .9f);
            Cue(.62f, "Throw", .45f, .8f);
            Cue(Hit - .01f, "Punch", .65f, .9f);
            Cue(Hit, "Land", .60f, .8f);
            heard = t;
        }

        private void Update()
        {
            if (launching) return;
            clock += Time.unscaledDeltaTime;
            float t = clock % Every - 1.6f;
            if (t < 0 || t > Glance + .2f) return;
            Look(1 - Mathf.SmoothStep(0, 1, Step(.16f, .26f, t)) + Mathf.SmoothStep(0, 1, Step(.76f, .86f, t)), Mathf.Min(1, Mathf.Abs(t - .07f) / .07f));
        }
    }
}
