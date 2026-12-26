using HijackHighway.Gameplay.Environment;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// The skill that was just won slams in at the left with its name, and leaves again.
    internal sealed class SkillReady
    {
        private const float Seconds = 1.5f, Size = 290f;
        private readonly RectTransform box, tag;
        private readonly CanvasGroup group;
        private readonly RawImage picture;
        private readonly TextMeshProUGUI words;
        private readonly Texture2D[] art = new Texture2D[3];
        private int seen = -1;
        private float age = 99f, alpha;

        internal SkillReady(RectTransform layout, UIManager ui, Sprite plate)
        {
            for (int i = 0; i < 3; i++) art[i] = Resources.Load<Texture2D>("HighwayUI/Skills/" + (i == 0 ? "Bounce" : i == 1 ? "Wings" : "Hook"));
            box = new GameObject("Skill ready", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            box.SetParent(layout, false);
            box.anchorMin = box.anchorMax = new Vector2(0f, 1f);
            box.sizeDelta = Vector2.one * Size;
            box.anchoredPosition = new Vector2(196f, -590f);
            group = box.GetComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            picture = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
            picture.rectTransform.SetParent(box, false);
            picture.rectTransform.sizeDelta = Vector2.one * Size;
            picture.raycastTarget = false;
            var strip = new GameObject("Name", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            tag = strip.rectTransform;
            tag.SetParent(box, false);
            tag.anchoredPosition = new Vector2(24f, -Size * .56f);
            strip.sprite = plate;
            strip.type = Image.Type.Sliced;
            strip.raycastTarget = false;
            words = new GameObject("Words", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            words.transform.SetParent(tag, false);
            words.rectTransform.sizeDelta = new Vector2(420f, 90f);
            words.alignment = TextAlignmentOptions.Center;
            words.textWrappingMode = TextWrappingModes.NoWrap;
            words.fontSize = 54f;
            words.raycastTarget = false;
            if (ui) ui.SetHudFont(words);
            words.color = UIManager.Ink;
            box.gameObject.SetActive(false);
        }

        internal void Reset()
        {
            seen = -1;
            age = 99f;
            alpha = 0f;
            box.gameObject.SetActive(false);
        }

        internal void Tick(RoadSkills skills, bool hide, float dt)
        {
            if (skills == null) return;
            if (seen < 0) seen = skills.Picks;
            age += dt;
            if (skills.Picks != seen)
            {
                seen = skills.Picks;
                if (skills.Armed != RoadSkills.Skill.None)
                {
                    age = 0f;
                    picture.texture = art[(int)skills.Armed - 1];
                    words.text = RoadSkills.Label(skills.Armed) + " READY!";
                    tag.sizeDelta = new Vector2(Mathf.Min(words.GetPreferredValues(words.text).x, 420f) + 104f, 95f);
                }
            }
            bool on = !hide && age < Seconds && skills.Armed != RoadSkills.Skill.None;
            alpha = Mathf.MoveTowards(alpha, on ? 1f : 0f, dt * 6f);
            if (box.gameObject.activeSelf != alpha > 0f) box.gameObject.SetActive(alpha > 0f);
            if (alpha <= 0f) return;
            group.alpha = alpha;
            float kick = Mathf.Exp(-age * 9f);
            box.localScale = Vector3.one * (1f + .3f * kick * Mathf.Cos(age * 26f));
            box.localRotation = Quaternion.Euler(0f, 0f, 7f * kick * Mathf.Sin(age * 40f));
            picture.color = Color.Lerp(Color.white, UIManager.Gold, .55f * kick);
            tag.localScale = Vector3.one * Mathf.Clamp01((age - .12f) / .12f);
        }
    }
}
