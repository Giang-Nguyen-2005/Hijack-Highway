using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    internal enum ComicKind { Primary, PrimaryTick, Ice, Secondary, Back }

    /// <summary>
    /// Hand-inked comic button skin (Resources/HighwayUI/ComicButtons). The sprite fills the button
    /// rect; a separate shadow layer lets the face drop onto it when pressed.
    /// </summary>
    internal class ComicButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        struct Spec
        {
            public string file;
            public Vector4 border; // L,B,R,T in sprite pixels
            public Vector4 body;   // margin around the button body: L,B,R,T
            public float height;
        }

        static readonly Dictionary<string,Sprite> sprites = new();
        const float Tilt = -1.5f;

        Image face, shadow, pow;
        RectTransform[] content;
        Vector2[] rest;
        Vector2 push;
        float w, h, powAt = -1;
        bool down;
        public ComicKind Kind { get; private set; }

        static Spec SpecFor(ComicKind kind) => kind switch
        {
            ComicKind.Back => new Spec { file="ComicBack", border=new Vector4(126,96,72,93), body=new Vector4(78,42,42,30), height=192 },
            ComicKind.Secondary => new Spec { file="ComicSecondary", border=new Vector4(72,102,144,99), body=new Vector4(30,42,42,30), height=204 },
            ComicKind.PrimaryTick => new Spec { file="ComicPrimaryTick", border=new Vector4(150,102,219,99), body=new Vector4(30,42,42,30), height=204 },
            ComicKind.Ice => new Spec { file="ComicIce", border=new Vector4(72,102,219,99), body=new Vector4(30,42,42,30), height=204 },
            _ => new Spec { file="ComicPrimary", border=new Vector4(72,102,219,99), body=new Vector4(30,42,42,30), height=204 },
        };

        static Sprite Load(string file, Vector4 border)
        {
            if (sprites.TryGetValue(file, out var s)) return s;
            var tex = Resources.Load<Texture2D>("HighwayUI/ComicButtons/" + file);
            s = tex ? Sprite.Create(tex, new Rect(0,0,tex.width,tex.height), Vector2.one*.5f, 100, 0, SpriteMeshType.FullRect, border) : null;
            sprites[file] = s;
            return s;
        }

        internal static bool Available => Load("ComicPrimary", SpecFor(ComicKind.Primary).border) != null;

        internal static ComicKind KindFor(string label, Color fill)
        {
            if (label == "BACK") return ComicKind.Back;
            if (fill == UIManager.Gold) return ComicKind.Primary;
            if (fill == UIManager.Ice) return ComicKind.Ice;
            return ComicKind.Secondary;
        }

        internal static bool Bright(ComicKind kind) => kind != ComicKind.Secondary;

        /// <summary>Creates shadow + face under root (call before adding labels) and returns the face.</summary>
        internal static Image Build(RectTransform root, ComicKind kind, float w, float h)
        {
            var c = root.gameObject.AddComponent<ComicButton>();
            c.w = w; c.h = h;
            c.shadow = Layer(root, "Comic shadow");
            c.face = Layer(root, "Face");
            c.face.raycastTarget = true;
            c.Apply(kind);
            return c.face;
        }

        /// <summary>The yellow plate alone, without a key behind it.</summary>
        internal static void Plate(RectTransform root, float w, float h)
        {
            var spec = SpecFor(ComicKind.Primary);
            foreach (var file in new[]{ spec.file + "Shadow", spec.file })
            {
                var img = Layer(root, file);
                img.sprite = Load(file, spec.border);
                img.pixelsPerUnitMultiplier = spec.height / h;
                img.rectTransform.sizeDelta = new Vector2(w, h);
                img.rectTransform.localRotation = Quaternion.identity;
            }
        }

        static Image Layer(RectTransform root, string id)
        {
            var rt = new GameObject(id, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(root, false);
            rt.localRotation = Quaternion.Euler(0, 0, Tilt);
            var img = rt.gameObject.AddComponent<Image>();
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Swaps the skin, e.g. to the tick variant once an item is equipped.</summary>
        private TMPro.TextMeshProUGUI caption;
        private Vector2 captionHome;
        private float captionWidth;

        internal void BindLabel(TMPro.TextMeshProUGUI label)
        {
            caption=label;
            captionHome=label.rectTransform.anchoredPosition;
            captionWidth=label.rectTransform.sizeDelta.x;
        }

        private void ReflowLabel()
        {
            if(!caption) return;
            // The tick is printed in the left cap of the sliced sprite.
            float cap=Kind==ComicKind.PrimaryTick ? Mathf.Min(w*.32f, h*.64f) : 0f;
            var rect=caption.rectTransform;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,captionWidth-cap);
            var home=captionHome+Vector2.right*(cap*.5f);
            rect.anchoredPosition=home+(down ? push : Vector2.zero);
            caption.color=Bright(Kind) ? UIManager.Ink : UIManager.Cream;
            // A recycled reward button may change shape after Start cached its resting position.
            if(content==null) return;
            for(int i=0;i<content.Length;i++)
                if(content[i]==rect) { rest[i]=home; break; }
        }

        internal static void SetKind(Button button, ComicKind kind)
        {
            var c = button ? button.GetComponent<ComicButton>() : null;
            if (!c || c.Kind == kind) return;
            c.Apply(kind);
            c.ReflowLabel();
        }

        void Apply(ComicKind kind)
        {
            Kind = kind;
            var spec = SpecFor(kind);
            var faceSprite = Load(spec.file, spec.border);
            var shadowSprite = Load(spec.file + "Shadow", spec.border);
            // The whole sprite, rim and shadow included, stays inside the button rect so it never
            // covers the text laid out around the old buttons.
            float k = h / spec.height;                                        // canvas units per sprite pixel
            var size = new Vector2(w, h);
            var centre = Vector2.zero;
            // Keep the inked ends intact on short or square keys.
            float mult = Mathf.Max(1f/k, (spec.border.x + spec.border.z)/(size.x*.98f));
            foreach (var (img, sprite) in new[]{ (face, faceSprite), (shadow, shadowSprite) })
            {
                img.sprite = sprite;
                img.pixelsPerUnitMultiplier = mult;
                img.rectTransform.sizeDelta = size;
                img.rectTransform.anchoredPosition = centre;
            }
            push = new Vector2(5f, -5f) * Mathf.Clamp(h/110f, .7f, 1.6f);
            // An equipped/maxed key is disabled but should still read as a bright stamp, not greyed out.
            var b = GetComponent<Button>();
            if (b)
            {
                var colors = b.colors;
                colors.disabledColor = kind == ComicKind.PrimaryTick ? Color.white : new Color(.86f,.86f,.86f,.93f);
                b.colors = colors;
            }
        }

        void Start()
        {
            // Labels and icons are added after Build, so collect what moves with the face here.
            var list = new List<RectTransform>();
            foreach (RectTransform child in transform)
                if (child != shadow.rectTransform && (!pow || child != pow.rectTransform)) list.Add(child);
            content = list.ToArray();
            rest = new Vector2[content.Length];
            for (int i = 0; i < content.Length; i++) rest[i] = content[i].anchoredPosition;
            if (Kind != ComicKind.Back && TryGetComponent<Button>(out var key))
                key.onClick.AddListener(Pow);
        }

        void OnDisable() { Press(false); powAt = -1; if (pow) pow.enabled = false; }

        public void OnPointerDown(PointerEventData e)
        {
            var b = GetComponent<Button>();
            if (b && !b.interactable) return;
            Press(true);
        }
        public void OnPointerUp(PointerEventData e) => Press(false);
        public void OnPointerExit(PointerEventData e) => Press(false);

        void Press(bool on)
        {
            if (content == null || down == on) return;
            down = on;
            shadow.enabled = !on;
            for (int i = 0; i < content.Length; i++)
                if (content[i]) content[i].anchoredPosition = rest[i] + (on ? push : Vector2.zero);
        }

        void Pow()
        {
            if(Kind==ComicKind.Secondary || Kind==ComicKind.Back || Kind==ComicKind.PrimaryTick) return;
            if (!pow)
            {
                var sprite = Resources.Load<Texture2D>("HighwayUI/ComicButtons/ComicPow");
                if (!sprite) return;
                pow = Layer((RectTransform)transform, "POW");
                pow.type = Image.Type.Simple;
                pow.sprite = Sprite.Create(sprite, new Rect(0,0,sprite.width,sprite.height), Vector2.one*.5f);
                float ph = Mathf.Clamp(h*.95f, 80, 150);
                pow.rectTransform.sizeDelta = new Vector2(ph*sprite.width/(float)sprite.height, ph);
                pow.rectTransform.anchoredPosition = new Vector2(w*.5f - ph*.35f, h*.5f);
                pow.rectTransform.localRotation = Quaternion.Euler(0, 0, 11);
            }
            pow.transform.SetAsLastSibling();
            pow.enabled = true;
            powAt = Time.unscaledTime;
        }

        void Update()
        {
            if (powAt < 0 || !pow) return;
            float t = (Time.unscaledTime - powAt) / .42f;
            if (t >= 1) { pow.enabled = false; powAt = -1; return; }
            float pop = t < .3f ? Mathf.Lerp(.3f, 1.18f, t/.3f) : Mathf.Lerp(1.18f, 1f, Mathf.Clamp01((t-.3f)/.2f));
            pow.rectTransform.localScale = Vector3.one * pop;
            pow.color = new Color(1, 1, 1, t < .65f ? 1 : 1 - (t-.65f)/.35f);
        }
    }
}
