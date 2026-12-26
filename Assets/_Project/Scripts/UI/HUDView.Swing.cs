using HijackHighway.Gameplay.Player.PlayerFSM;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    public partial class HUDView
    {
        private RawImage swingStamp;
        private CanvasGroup swingGroup;
        private const float SummaryLife = .78f;
        private float stampAge = SummaryLife;

        private void BuildSwingHud()
        {
            swingStamp = new GameObject("Swing result", typeof(RectTransform), typeof(RawImage),
                typeof(CanvasGroup)).GetComponent<RawImage>();
            swingStamp.transform.SetParent(safeBounds, false);
            swingStamp.texture = Resources.Load<Texture2D>("Grapple/PaperRing/PaperRingCallouts");
            swingStamp.raycastTarget = false;
            swingStamp.rectTransform.sizeDelta = new Vector2(320, 160);
            swingGroup = swingStamp.GetComponent<CanvasGroup>();
            swingGroup.blocksRaycasts = false;
            swingStamp.uvRect = new Rect(.001f, .502f, .498f, .496f);
            swingStamp.gameObject.SetActive(false);
        }

        private void HideSwingHud()
        {
            if (foxMeter) foxMeter.gameObject.SetActive(false);
            stampAge = SummaryLife;
            if (swingStamp) swingStamp.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Kitsune Striker's way to the pink fox
        // First five blue marks, one for each Perfect up to nine tails. Then one pink mark for each gate.
        private const int TailMarks = 5;
        private static readonly Color MarkEmpty = new Color(.04f, .07f, .18f, .72f), MarkBlue = new Color(.35f, .80f, 1f),
            MarkPink = new Color(1f, .50f, .72f);
        private CanvasGroup foxMeter;
        private TextMeshProUGUI foxTitle, foxHint;
        private readonly Image[] foxMarks = new Image[SlowMoJumpingState.PinkGates];
        private readonly float[] foxPops = new float[SlowMoJumpingState.PinkGates];
        private int foxFilled;

        private void BuildFoxMeter()
        {
            foxMeter = new GameObject("Fox meter", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<CanvasGroup>();
            foxMeter.transform.SetParent(safeBounds, false);
            foxMeter.blocksRaycasts = foxMeter.interactable = false;
            foxMeter.alpha = 0f;
            TextMeshProUGUI Line(string name, float y, float size)
            {
                var line = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
                line.transform.SetParent(foxMeter.transform, false);
                line.font = rewardLabel.font;
                line.fontSharedMaterial = rewardLabel.fontSharedMaterial;
                line.fontSize = size;
                line.alignment = TextAlignmentOptions.Center;
                line.textWrappingMode = TextWrappingModes.NoWrap;
                line.raycastTarget = false;
                line.rectTransform.sizeDelta = new Vector2(420f, size * 1.3f);
                line.rectTransform.anchoredPosition = new Vector2(0f, y);
                return line;
            }
            foxTitle = Line("Title", 44f, 36f);
            foxHint = Line("Hint", -48f, 30f);
            for (int i = 0; i < foxMarks.Length; i++)
            {
                var mark = new GameObject("Mark", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                mark.transform.SetParent(foxMeter.transform, false);
                mark.raycastTarget = false;
                mark.rectTransform.sizeDelta = new Vector2(24f, 24f);
                mark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                foxMarks[i] = mark;
            }
        }

        private void AnimateFoxMeter(float dt)
        {
            var jump = playerController ? playerController.JumpingState : null;
            bool on = jump != null && jump.NineTails && jump.IsSwinging && !jump.FinalDrop;
            if (!foxMeter)
            {
                if (!on || !rewardLabel || !safeBounds) return;
                BuildFoxMeter();
            }
            float alpha = Mathf.MoveTowards(foxMeter.alpha, on ? 1f : 0f, dt * 6f);
            foxMeter.alpha = alpha;
            if (foxMeter.gameObject.activeSelf != alpha > 0f) foxMeter.gameObject.SetActive(alpha > 0f);
            if (!on) return;

            bool fox = jump.FoxForm, pink = jump.PinkForm;
            int count = fox ? foxMarks.Length : TailMarks;
            int filled = pink ? count : fox ? Mathf.Min(jump.GatesPassed, count) : (jump.TailCount + 1) / 2;
            foxTitle.text = pink ? "PINK FOX" : fox ? "PINK FOX" : "BLUE FOX";
            foxTitle.color = fox ? MarkPink : MarkBlue;
            foxHint.text = fox ? "TAP TO DASH, DOUBLE COINS" : "RELEASE ON GOLD";
            // The hint beats while a tap counts.
            bool cue = jump.TapCue;
            foxHint.color = cue ? new Color(1f, .86f, .25f) : Color.white;
            foxHint.rectTransform.localScale = Vector3.one * (cue ? 1.35f + .15f * Mathf.Sin(Time.unscaledTime * 18f) : 1f);
            for (int i = 0; i < foxMarks.Length; i++)
            {
                bool used = i < count, full = i < filled;
                if (foxMarks[i].gameObject.activeSelf != used) foxMarks[i].gameObject.SetActive(used);
                if (!used) continue;
                if (full && i >= foxFilled) foxPops[i] = 1f;
                foxPops[i] = Mathf.MoveTowards(foxPops[i], 0f, dt * 3.5f);
                foxMarks[i].color = full ? Color.Lerp(fox ? MarkPink : MarkBlue, Color.white, foxPops[i]) : MarkEmpty;
                foxMarks[i].rectTransform.localScale = Vector3.one * ((full ? 1.1f : .9f) + .9f * foxPops[i]);
                foxMarks[i].rectTransform.anchoredPosition = new Vector2((i - (count - 1) * .5f) * 44f, 0f);
            }
            foxFilled = filled;
            Vector2 size = safeBounds.rect.size;
            var place = (RectTransform)foxMeter.transform;
            place.anchoredPosition = new Vector2(0f, .25f * size.y);
            place.localScale = Vector3.one * (Mathf.Min(size.x, size.y * .74f) * .62f / 420f);
        }

        private void ShowSwingGrade()
        {
            if (!swingStamp || !swingStamp.texture || !safeBounds) return;
            stampAge = 0f;
            swingStamp.gameObject.SetActive(true);
            AnimateSwingGrade(0f);
        }

        private void AnimateSwingGrade(float dt)
        {
            if (stampAge >= SummaryLife) return;
            stampAge += dt;
            if (stampAge >= SummaryLife || (playerController && playerController.JumpingState.IsSwinging))
            {
                HideSwingHud();
                return;
            }
            Vector2 size = safeBounds.rect.size;
            float unit = Mathf.Min(size.x, size.y * .74f);
            float enter = Mathf.SmoothStep(0, 1, stampAge / .09f);
            float exit = Mathf.SmoothStep(0, 1, (stampAge - SummaryLife + .15f) / .15f);
            float pop = .8f + .25f * enter - .05f * Mathf.SmoothStep(0, 1, (stampAge - .09f) / .08f);
            swingStamp.rectTransform.anchoredPosition = new Vector2(0, -.306f * size.y - unit * (.07f * (1f - enter) + .04f * exit));
            swingStamp.rectTransform.localScale = Vector3.one * (unit * .34f / swingStamp.rectTransform.sizeDelta.x * pop);
            swingGroup.alpha = (1f - exit) * enter;
        }
    }
}
