using UnityEngine;
using UnityEngine.EventSystems;

namespace HijackHighway.UI
{
    internal sealed class LookDrag : MonoBehaviour, IDragHandler
    {
        internal System.Action<float> rotate;
        public void OnDrag(PointerEventData e) => rotate?.Invoke(-360f*e.delta.x/Mathf.Max(1,Screen.width));
    }
}
