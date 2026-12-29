using HijackHighway.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HijackHighway.UI
{
    public partial class UIManager
    {
        // The session stays paused until the last beat. A skip consumes the release in UI.
        private const float ResumeBeat = .36f;
        private GameObject resumeOverlay;
        private TextMeshProUGUI resumeNumber;
        private float resumeStart;
        private int lastBeat;

        internal RectTransform SkipChip(RectTransform parent)
        {
            var strip=InkPlate.Chip(parent,"Skip caption",0,0,326,68,Ink,17).rectTransform;
            Caption(strip,"TAP TO SKIP",0,0,285,56,32,Cream);
            return strip;
        }

        private void BuildResumeOverlay()
        {
            resumeOverlay = new GameObject("Resume countdown", typeof(RectTransform), typeof(Image), typeof(Button));
            var root = (RectTransform)resumeOverlay.transform;
            root.SetParent(transform,false);
            root.anchorMin = root.offsetMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMax = Vector2.zero;
            var shade = resumeOverlay.GetComponent<Image>();
            shade.color = new Color(.025f,.045f,.10f,.35f);
            var skip = resumeOverlay.GetComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.targetGraphic = shade;
            skip.onClick.AddListener(FinishResume);
            resumeNumber = Copy(root,"3",0,124,300,234,202,Gold,true);
            SkipChip(root).anchoredPosition=new Vector2(0,-34);
            resumeOverlay.SetActive(false);
        }

        private void BeginResume()
        {
            if (!resumeOverlay || resumeOverlay.activeSelf ||
                GameSessionManager.Instance?.CurrentState != SessionState.Paused) return;
            pauseSettingsModal.SetActive(false);
            resumeOverlay.transform.SetAsLastSibling();
            resumeOverlay.SetActive(true);
            resumeStart=Time.unscaledTime;
            lastBeat=-1;
            TickResume();
        }

        private void TickResume()
        {
            float beats=(Time.unscaledTime-resumeStart)/ResumeBeat;
            if (beats>=3f) { FinishResume(); return; }
            int beat=Mathf.FloorToInt(beats);
            if (beat!=lastBeat)
            {
                lastBeat=beat;
                resumeNumber.text=beat==0 ? "3" : beat==1 ? "2" : "1";
                resumeNumber.color=beat==2 ? Ice : Gold;
            }
            float t=beats-beat;
            resumeNumber.rectTransform.localScale=Vector3.one*(1f+.22f*(1f-t)*(1f-t));
        }

        private void FinishResume()
        {
            if (!resumeOverlay || !resumeOverlay.activeSelf) return;
            GameSessionManager.Instance?.ResumeGame();
            // Resume may be refused if the app lost focus during the countdown.
            CancelResume();
        }

        private void CancelResume()
        {
            if (!resumeOverlay || !resumeOverlay.activeSelf) return;
            resumeOverlay.SetActive(false);
            if (GameSessionManager.Instance?.CurrentState==SessionState.Paused)
                OpenSettingsPanel();
        }

        private void OnApplicationPause(bool paused) { if (paused) CancelResume(); }
        private void OnApplicationFocus(bool focused) { if (!focused) CancelResume(); }
    }
}
