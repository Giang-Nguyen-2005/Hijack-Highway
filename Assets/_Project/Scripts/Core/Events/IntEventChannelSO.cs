using System;
using UnityEngine;

namespace HijackHighway.Core.Events
{
    /// <summary>
    /// Event channel ScriptableObject carrying an integer payload (e.g. Score, Coins, Lives).
    /// </summary>
    [CreateAssetMenu(fileName = "NewIntEventChannel", menuName = "Hijack Highway/Events/Int Event Channel")]
    public class IntEventChannelSO : ScriptableObject
    {
        public event Action<int> OnEventRaised;

        public void RaiseEvent(int value)
        {
            if (OnEventRaised != null)
            {
                OnEventRaised.Invoke(value);
            }
        }
    }
}
