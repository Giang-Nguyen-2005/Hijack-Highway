using HijackHighway.Gameplay.Environment;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    /// The skill that was just won slams in at the left with its name, and leaves again.
    internal sealed class SkillReady
    {
        private const float Seconds = 1.2f, Size = 168f;
        private readonly RectTransform box, tag;
        private readonly CanvasGroup group;
        private readonly RawImage picture;
        private readonly TextMeshProUGUI words;
        // Workshop atlas rows are numbered from the top.
        internal static Rect StickerUv(int cell) =>
            new Rect(cell % 4 * .25f, .75f - cell / 4 * .25f, .25f, .25f);

        internal static void SetSticker(RawImage image, int cell)
        {
            if (!image.texture) image.texture = Resources.Load<Texture2D>("UI/Workshop");
            image.uvRect = StickerUv(cell);
        }

        private int seen = -1;
        private float age = 99f, alpha;

        internal SkillReady(RectTransform layout, UIManager ui)
        {
            box = new GameObject("Skill ready", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            box.SetParent(layout, false);
            box.anchorMin = box.anchorMax = new Vector2(0f, 1f);
            box.sizeDelta = Vector2.one * Size;
            box.anchoredPosition = new Vector2(143f, -428f);
            group = box.GetComponent<CanvasGroup>();
            group.blocksRaycasts = group.interactable = false;
            picture = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
            picture.rectTransform.SetParent(box, false);
            picture.rectTransform.sizeDelta = Vector2.one * Size;
            picture.raycastTarget = false;
            tag = InkPlate.Chip(box,"Ready tag",0,-96,246,55,UIManager.Ink,14).rectTransform;
            words = new GameObject("Words", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            words.transform.SetParent(tag, false);
            words.rectTransform.sizeDelta = new Vector2(216f, 51f);
            words.alignment = TextAlignmentOptions.Center;
            words.textWrappingMode = TextWrappingModes.NoWrap;
            words.fontSize = 38f;
            words.enableAutoSizing = true;
            words.fontSizeMin = 23f;
            words.fontSizeMax = 38f;
            words.raycastTarget = false;
            if (ui) ui.SetHudFont(words);
            words.color = UIManager.Gold;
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
            if (skills == null) { if (seen >= 0) Reset(); return; }
            if (seen < 0) seen = skills.Picks;
            age += dt;
            if (skills.Picks != seen)
            {
                seen = skills.Picks;
                if (skills.Armed != RoadSkills.Skill.None)
                {
                    age = hide ? 99f : 0f;
                    SetSticker(picture,8+(int)skills.Armed);
                    words.text = RoadSkills.Label(skills.Armed);
                }
            }
            if (hide) { alpha=0f; age=99f; }
            bool on = age < Seconds && skills.Armed != RoadSkills.Skill.None;
            alpha = Mathf.MoveTowards(alpha, on ? 1f : 0f, dt * 6f);
            if (box.gameObject.activeSelf != alpha > 0f) box.gameObject.SetActive(alpha > 0f);
            if (alpha <= 0f) return;
            group.alpha = alpha;
            float kick = Mathf.Exp(-age * 9f);
            box.localScale = Vector3.one * (1f + .17f * kick * Mathf.Cos(age * 26f));
            box.localRotation = Quaternion.Euler(0f, 0f, 7f * kick * Mathf.Sin(age * 40f));
            picture.color = Color.Lerp(Color.white, UIManager.Gold, .55f * kick);
            tag.localScale = Vector3.one * Mathf.Clamp01((age - .12f) / .12f);
        }
    }
}
