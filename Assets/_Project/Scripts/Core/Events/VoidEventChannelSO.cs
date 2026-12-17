using System;
using UnityEngine;

namespace HijackHighway.Core.Events
{
    /// <summary>
    /// Event channel ScriptableObject for void events (no parameters).
    /// Enables decoupled messaging between Systems, Gameplay, and UI.
    /// </summary>
    [CreateAssetMenu(fileName = "NewVoidEventChannel", menuName = "Hijack Highway/Events/Void Event Channel")]
    public class VoidEventChannelSO : ScriptableObject
    {
        public event Action OnEventRaised;

        public void RaiseEvent()
        {
            if (OnEventRaised != null)
            {
                OnEventRaised.Invoke();
            }
            else
            {
                Debug.LogWarning($"[VoidEventChannelSO] Event '{name}' was raised, but has no listeners.");
            }
        }
    }
}
