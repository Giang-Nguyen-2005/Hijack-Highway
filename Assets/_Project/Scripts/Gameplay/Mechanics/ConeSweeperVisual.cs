using HijackHighway.Core;
using HijackHighway.Gameplay.Player;
using UnityEngine;

namespace HijackHighway.Gameplay.Mechanics
{
    /// <summary>
    /// Legacy wrapper for Target Indicator System.
    /// Redirects targeting visuals to TargetIndicatorVisual (4-Corner Bracket Arcade system).
    /// </summary>
    [RequireComponent(typeof(TargetIndicatorVisual))]
    public class ConeSweeperVisual : MonoBehaviour
    {
        private TargetIndicatorVisual targetIndicatorVisual;

        private void Awake()
        {
            targetIndicatorVisual = GetComponent<TargetIndicatorVisual>();
            // Disable any legacy LineRenderer on this gameObject if present
            if (TryGetComponent<LineRenderer>(out var lr))
            {
                lr.enabled = false;
            }
        }
    }
}

