using UnityEngine;

namespace HijackHighway.UI
{
    // Offset rows into the extra height of a portrait screen. Move anchors, not the
    // positions used by the stamp, purchase and swipe animations. No reparenting.
    internal sealed class PageBands
    {
        private readonly System.Collections.Generic.List<(RectTransform rect,float weight)> rows=new();
        private float applied=float.NaN;

        internal void Add(Transform parent,int first,float weight)
        {
            for(int i=first;i<parent.childCount;i++)
            {
                var r=(RectTransform)parent.GetChild(i);
                if(r.anchorMin.y==.5f && r.anchorMax.y==.5f) rows.Add((r,weight));
            }
            applied=float.NaN;
        }

        internal void Fit(float extra)
        {
            extra=Mathf.Clamp(extra,0f,350f);
            if(applied==extra) return;
            applied=extra;
            foreach(var (r,weight) in rows)
            {
                float height=((RectTransform)r.parent).rect.height;
                if(height<=0) continue;
                float y=.5f+weight*extra/height;
                r.anchorMin=new Vector2(r.anchorMin.x,y);
                r.anchorMax=new Vector2(r.anchorMax.x,y);
            }
        }
    }

    /// <summary>
    /// Adapts a UI RectTransform container to Screen.safeArea for mobile notches, punch-holes, and home bars.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        // The 1040x1720 page already has side gutters. Leave extra vertical
        // room for button shadows and the home indicator on shorter displays.
        internal static float PageScale(Vector2 size) =>
            size.x>0 && size.y>0 ? Mathf.Min(size.x/1040f,size.y/1752f) : 1f;

        internal static float ExtraHeight(Vector2 size,float scale) =>
            Mathf.Max(0f,(size.y/scale-1752f)*.5f);

        private RectTransform rectTransform;
        private Rect lastSafeArea;
        private Vector2Int lastScreenSize;
        private bool applied;

        // Keep the full-screen dimmer outside this transform. Only its controls need insets.
        private void OnEnable()
        {
            if(!rectTransform) rectTransform=GetComponent<RectTransform>();
            applied=false;
            Update();
        }

        private void Update()
        {
            int width=Screen.width, height=Screen.height;
            if(width<=0 || height<=0) return;
            var area=Screen.safeArea;
            if(applied && area==lastSafeArea && width==lastScreenSize.x && height==lastScreenSize.y) return;

            // While the window changes size some devices briefly report a zero safe rect.
            // Retain the last good anchors instead of collapsing the layout for a frame.
            var anchorMin=new Vector2(Mathf.Clamp01(area.xMin/width),Mathf.Clamp01(area.yMin/height));
            var anchorMax=new Vector2(Mathf.Clamp01(area.xMax/width),Mathf.Clamp01(area.yMax/height));
            if(!(anchorMax.x>anchorMin.x && anchorMax.y>anchorMin.y))
            {
                if(applied) return;
                anchorMin=Vector2.zero;
                anchorMax=Vector2.one;
            }
            lastSafeArea=area;
            lastScreenSize=new Vector2Int(width,height);
            applied=true;
            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }
    }
}
