using HijackHighway.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    public enum UIButtonColor
    {
        Blue,
        Green,
        Yellow,
        Red,
        Grey,
        RoundBlue,
        RoundGrey
    }

    /// <summary>
    /// Tactile mobile button squish-and-bounce animation (unscaled time so it works while Paused).
    /// </summary>
    public class JuicyButtonAnimator : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private Vector3 rest;
        private Button button;
        private Coroutine motion;
        private int pointer;
        private bool held;
        private float depth;

        private void Awake()
        {
            button=GetComponent<Button>();
            // Comic faces already travel into their own shadow.
            depth=GetComponent<ComicButton>() ? .035f : .065f;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if(held || e.button!=PointerEventData.InputButton.Left ||
                (button && !button.IsInteractable())) return;
            if(motion==null) rest=transform.localScale;
            else StopCoroutine(motion);
            held=true;
            pointer=e.pointerId;
            motion=StartCoroutine(PressMotion());
        }

        public void OnPointerUp(PointerEventData e) => Release(e);
        public void OnPointerExit(PointerEventData e) => Release(e);

        private void Release(PointerEventData e)
        {
            if(!held || pointer!=e.pointerId) return;
            held=false;
            if(motion!=null) StopCoroutine(motion);
            motion=StartCoroutine(ReleaseMotion());
        }

        private System.Collections.IEnumerator PressMotion()
        {
            var from=transform.localScale;
            var compressed=Vector3.Scale(rest,new Vector3(1-depth*.67f,1-depth,1));
            float start=Time.unscaledTime;
            do
            {
                float t=(Time.unscaledTime-start)/.075f;
                transform.localScale=Vector3.Lerp(from,compressed,UIStyleHelper.Entrance(t));
                yield return null;
            } while(Time.unscaledTime-start<.075f);
            transform.localScale=compressed;
            motion=null;
        }

        private System.Collections.IEnumerator ReleaseMotion()
        {
            var from=transform.localScale;
            float start=Time.unscaledTime;
            do
            {
                float t=Mathf.Clamp01((Time.unscaledTime-start)/.17f);
                float bump=depth*1.25f*Mathf.Sin(Mathf.PI*t)*(1-t);
                transform.localScale=Vector3.Lerp(from,rest,UIStyleHelper.Entrance(t))+rest*bump;
                yield return null;
            } while(Time.unscaledTime-start<.17f);
            transform.localScale=rest;
            motion=null;
        }

        private void OnDisable()
        {
            if(motion!=null) StopCoroutine(motion);
            if(held || motion!=null) transform.localScale=rest;
            held=false;
            motion=null;
        }
    }

    // Only the displayed balance changes. Transactions have already been committed.
    internal struct WalletMotion
    {
        private TextMeshProUGUI label;
        private int from, to, shown;
        private float age;

        internal void Spend(TextMeshProUGUI text,int before,int after)
        {
            Finish();
            if(!text || before<=after) return;
            label=text;
            from=shown=before;
            to=after;
            age=0;
            text.text=before.ToString("N0");
        }

        internal void Tick(float dt)
        {
            if(!label) return;
            age+=dt;
            float t=Mathf.Clamp01(age/.32f);
            if(t>=1) { Finish(); return; }
            int next=to+Mathf.RoundToInt((from-to)*(1-UIStyleHelper.Entrance(t)));
            if(next!=shown) label.text=(shown=next).ToString("N0");
            label.rectTransform.localScale=Vector3.one*(1+.07f*Mathf.Sin(t*Mathf.PI));
        }

        internal void Finish()
        {
            if(!label) return;
            label.rectTransform.localScale=Vector3.one;
            label.text=to.ToString("N0");
            label=null;
        }
    }

    /// <summary>
    /// Shared Store-Grade UI Factory applying 9-slice Kenney UI Pack sprites, crisp 2x Game Icons,
    /// LuckiestGuy arcade typography with dark drop-shadow, and tactile JuicyButtonAnimator!
    /// </summary>
    public static class UIStyleHelper
    {
        // Use a single, pause-safe entrance for foreground panels. The backdrop
        // stays full screen and blocks touches while the content settles.
        internal static float Entrance(float progress)
        {
            float u = 1f - Mathf.Clamp01(progress);
            return 1f - u*u*u;
        }

        internal static float PanelProgress(float openedAt) =>
            Mathf.Clamp01((Time.unscaledTime-openedAt)/.22f);

        internal static void RevealPanel(RectTransform panel, CanvasGroup group, float openedAt)
        {
            float t = PanelProgress(openedAt);
            float ease = Entrance(t);
            group.alpha = ease;
            group.interactable = t >= .45f;
            panel.anchoredPosition = PanelOffset(t);
        }

        // A short angled entrance with a small settle. Never scale the safe-area root.
        internal static Vector2 PanelOffset(float t)
        {
            t=Mathf.Clamp01(t);
            float tail=1-t;
            return new Vector2(-26,-48)*(tail*tail*tail)+Vector2.up*(14*t*tail);
        }

        private static UIThemeAssetSO cachedTheme;
        private static bool attemptedLoad;

        public static UIThemeAssetSO Theme
        {
            get
            {
                if (!attemptedLoad)
                {
                    attemptedLoad = true;
                    cachedTheme = Resources.Load<UIThemeAssetSO>("UI/UIThemeConfig");
                }
                return cachedTheme;
            }
        }

        public static bool IsValidTmpFont(TMP_FontAsset font)
        {
            if (font == null || font.material == null) return false;
            var textures = font.atlasTextures;
            if (textures == null || textures.Length == 0 || textures[0] == null) return false;
            return true;
        }

        public static TMP_FontAsset GetArcadeFont(TMP_FontAsset fallback = null)
        {
            if (Theme != null && IsValidTmpFont(Theme.arcadeFont)) return Theme.arcadeFont;
            if (IsValidTmpFont(fallback)) return fallback;
            if (IsValidTmpFont(TMP_Settings.defaultFontAsset)) return TMP_Settings.defaultFontAsset;
            return null;
        }

        public static Sprite GetButtonSprite(UIButtonColor color)
        {
            if (Theme == null) return null;
            switch (color)
            {
                case UIButtonColor.Blue: return Theme.blueButton;
                case UIButtonColor.Green: return Theme.greenButton;
                case UIButtonColor.Yellow: return Theme.yellowButton;
                case UIButtonColor.Red: return Theme.redButton;
                case UIButtonColor.Grey: return Theme.greyButton;
                case UIButtonColor.RoundBlue: return Theme.roundBlueButton;
                case UIButtonColor.RoundGrey: return Theme.roundGreyButton;
                default: return Theme.blueButton;
            }
        }

        public static Color GetFallbackColor(UIButtonColor color)
        {
            switch (color)
            {
                case UIButtonColor.Blue:
                case UIButtonColor.RoundBlue: return new Color(0.16f, 0.56f, 0.96f, 1f);
                case UIButtonColor.Green: return new Color(0.18f, 0.78f, 0.36f, 1f);
                case UIButtonColor.Yellow: return new Color(0.96f, 0.68f, 0.12f, 1f);
                case UIButtonColor.Red: return new Color(0.90f, 0.24f, 0.24f, 1f);
                default: return new Color(0.24f, 0.28f, 0.38f, 1f);
            }
        }

        public static void ApplyGlossyButtonImage(Image img, UIButtonColor color)
        {
            if (img == null) return;
            Sprite sprite = GetButtonSprite(color);
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = (color == UIButtonColor.RoundBlue || color == UIButtonColor.RoundGrey)
                    ? Image.Type.Simple
                    : Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.0f;
                img.color = Color.white;
            }
            else
            {
                img.color = GetFallbackColor(color);
            }
        }

        public static void ApplyCardPanelImage(Image img, Color tint)
        {
            if (img == null) return;
            if (Theme != null && Theme.cardPanel != null)
            {
                img.sprite = Theme.cardPanel;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.0f;
                img.color = tint;
            }
            else
            {
                img.color = tint;
            }
        }

        public static void ApplyPillBadgeImage(Image img, Color tint)
        {
            if (img == null) return;
            if (Theme != null && Theme.pillBadge != null)
            {
                img.sprite = Theme.pillBadge;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.0f;
                img.color = tint;
            }
            else
            {
                img.color = tint;
            }
        }

        private static readonly System.Collections.Generic.Dictionary<TMP_FontAsset, Material> OutlinedFonts =
            new System.Collections.Generic.Dictionary<TMP_FontAsset, Material>();

        public static void StyleArcadeText(TextMeshProUGUI tmp, float fontSize, Color color, TMP_FontAsset fallbackFont = null, bool addShadow = true)
        {
            if (tmp == null) return;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.overrideColorTags = true;
            tmp.enableVertexGradient = false;
            tmp.raycastTarget = false;

            TMP_FontAsset font = GetArcadeFont(fallbackFont);
            if (font != null) tmp.font = font;

            var shadow = tmp.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = false;
            font = tmp.font;
            if (font == null || font.material == null || !font.material.HasProperty("_OutlineWidth")) return;
            if (!OutlinedFonts.TryGetValue(font, out var outlined) || outlined == null)
            {
                outlined = new Material(font.material)
                {
                    name = font.name + " White Black Outline",
                    hideFlags = HideFlags.HideAndDontSave
                };
                outlined.SetColor("_FaceColor", Color.white);
                outlined.SetColor("_OutlineColor", Color.black);
                outlined.SetFloat("_OutlineWidth", 0.24f);
                outlined.EnableKeyword("OUTLINE_ON");
                OutlinedFonts[font] = outlined;
            }
            tmp.fontSharedMaterial = outlined;
            tmp.extraPadding = true;
            tmp.UpdateMeshPadding();
        }

        public static TextMeshProUGUI CreateArcadeLabel(
            Transform parent, string name, string text, float fontSize, Color color,
            Vector2 anchoredPos, Vector2 size, TMP_FontAsset fallbackFont = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            StyleArcadeText(tmp, fontSize, color, fallbackFont, true);
            return tmp;
        }

        public static Button CreateGlossyButton(
            Transform parent, string name, string label, Sprite iconSprite,
            UIButtonColor buttonColor, Vector2 anchoredPos, Vector2 size,
            float fontSize = 30f, TMP_FontAsset fallbackFont = null,
            Vector2? anchorMin = null, Vector2? anchorMax = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var rect = go.AddComponent<RectTransform>();
            if (anchorMin.HasValue) rect.anchorMin = anchorMin.Value;
            if (anchorMax.HasValue) rect.anchorMax = anchorMax.Value;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            var img = go.AddComponent<Image>();
            ApplyGlossyButtonImage(img, buttonColor);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            go.AddComponent<JuicyButtonAnimator>();

            bool hasIcon = iconSprite != null;
            bool hasText = !string.IsNullOrEmpty(label);

            if (hasIcon && hasText)
            {
                // Icon neatly on the left + Bold text slightly right of center
                float iconDim = Mathf.Min(size.y * 0.56f, 56f);
                GameObject iconObj = new GameObject("Icon");
                iconObj.transform.SetParent(go.transform, false);
                var iRect = iconObj.AddComponent<RectTransform>();
                iRect.anchorMin = new Vector2(0f, 0.5f);
                iRect.anchorMax = new Vector2(0f, 0.5f);
                iRect.pivot = new Vector2(0.5f, 0.5f);
                iRect.anchoredPosition = new Vector2(22f + iconDim * 0.5f, 3f);
                iRect.sizeDelta = new Vector2(iconDim, iconDim);

                var iImg = iconObj.AddComponent<Image>();
                iImg.sprite = iconSprite;
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;
                iImg.color = Color.white;

                var txt = CreateArcadeLabel(go.transform, "Label", label, fontSize, Color.white, Vector2.zero, Vector2.zero, fallbackFont);
                var tRect = txt.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.offsetMin = new Vector2(iconDim + 34f, 10f);
                tRect.offsetMax = new Vector2(-16f, -6f);
            }
            else if (hasIcon)
            {
                // Centered Icon-only circular/square button (Pause, Arrows, Settings)
                float iconDim = Mathf.Min(size.x, size.y) * 0.56f;
                GameObject iconObj = new GameObject("Icon");
                iconObj.transform.SetParent(go.transform, false);
                var iRect = iconObj.AddComponent<RectTransform>();
                iRect.anchoredPosition = new Vector2(0f, 2f);
                iRect.sizeDelta = new Vector2(iconDim, iconDim);

                var iImg = iconObj.AddComponent<Image>();
                iImg.sprite = iconSprite;
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;
                iImg.color = Color.white;
            }
            else if (hasText)
            {
                var txt = CreateArcadeLabel(go.transform, "Label", label, fontSize, Color.white, Vector2.zero, Vector2.zero, fallbackFont);
                var tRect = txt.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.offsetMin = new Vector2(14f, 10f);
                tRect.offsetMax = new Vector2(-14f, -6f);
            }

            return btn;
        }

        public static TextMeshProUGUI CreateIconPillBadge(
            Transform parent, string name, string initialText, Sprite iconSprite,
            Color pillTint, Color iconTint, Color textColor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size,
            float fontSize = 30f, TMP_FontAsset fallbackFont = null)
        {
            GameObject pill = new GameObject(name);
            pill.transform.SetParent(parent, false);

            var pRect = pill.AddComponent<RectTransform>();
            pRect.anchorMin = anchorMin;
            pRect.anchorMax = anchorMax;
            pRect.pivot = pivot;
            pRect.anchoredPosition = pos;
            pRect.sizeDelta = size;

            var bg = pill.AddComponent<Image>();
            ApplyPillBadgeImage(bg, pillTint);
            bg.raycastTarget = false;

            float leftPad = 14f;
            if (iconSprite != null)
            {
                float iconDim = size.y * 0.62f;
                GameObject iconObj = new GameObject("BadgeIcon");
                iconObj.transform.SetParent(pill.transform, false);
                var iRect = iconObj.AddComponent<RectTransform>();
                iRect.anchorMin = new Vector2(0f, 0.5f);
                iRect.anchorMax = new Vector2(0f, 0.5f);
                iRect.anchoredPosition = new Vector2(16f + iconDim * 0.5f, 0f);
                iRect.sizeDelta = new Vector2(iconDim, iconDim);

                var iImg = iconObj.AddComponent<Image>();
                iImg.sprite = iconSprite;
                iImg.preserveAspect = true;
                iImg.color = iconTint;
                iImg.raycastTarget = false;
                leftPad = iconDim + 24f;
            }

            var txt = CreateArcadeLabel(pill.transform, "BadgeValue", initialText, fontSize, textColor, Vector2.zero, Vector2.zero, fallbackFont);
            var tRect = txt.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(leftPad, 4f);
            tRect.offsetMax = new Vector2(-14f, -4f);
            return txt;
        }

        public static Image CreateStatProgressBar(
            Transform parent, string label, Color fillColor, Vector2 pos, float width,
            TMP_FontAsset fallbackFont = null)
        {
            GameObject row = new GameObject("StatRow_" + label);
            row.transform.SetParent(parent, false);
            var rowRect = row.AddComponent<RectTransform>();
            rowRect.anchoredPosition = pos;
            rowRect.sizeDelta = new Vector2(width, 38f);

            var lbl = CreateArcadeLabel(row.transform, "StatName", label, 22f, new Color(0.85f, 0.92f, 1f), Vector2.zero, Vector2.zero, fallbackFont);
            lbl.alignment = TextAlignmentOptions.Left;
            var lRect = lbl.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0f, 0f);
            lRect.anchorMax = new Vector2(0.32f, 1f);
            lRect.offsetMin = Vector2.zero;
            lRect.offsetMax = Vector2.zero;

            GameObject track = new GameObject("Track");
            track.transform.SetParent(row.transform, false);
            var trRect = track.AddComponent<RectTransform>();
            trRect.anchorMin = new Vector2(0.34f, 0.16f);
            trRect.anchorMax = new Vector2(1f, 0.84f);
            trRect.offsetMin = Vector2.zero;
            trRect.offsetMax = Vector2.zero;

            var trImg = track.AddComponent<Image>();
            ApplyPillBadgeImage(trImg, new Color(0.08f, 0.10f, 0.16f, 0.9f));
            trImg.raycastTarget = false;

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(track.transform, false);
            var fRect = fill.AddComponent<RectTransform>();
            fRect.anchorMin = Vector2.zero;
            fRect.anchorMax = Vector2.one;
            fRect.offsetMin = new Vector2(4f, 4f);
            fRect.offsetMax = new Vector2(-4f, -4f);

            var fImg = fill.AddComponent<Image>();
            fImg.color = fillColor;
            fImg.type = Image.Type.Filled;
            fImg.fillMethod = Image.FillMethod.Horizontal;
            fImg.fillAmount = 0.5f;
            fImg.raycastTarget = false;

            return fImg;
        }
    }
}
