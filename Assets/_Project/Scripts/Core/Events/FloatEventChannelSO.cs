using System;
using UnityEngine;

namespace HijackHighway.Core.Events
{
    /// <summary>
    /// Event channel ScriptableObject carrying a float payload (e.g. Health, Speed, Fuel percentage).
    /// </summary>
    [CreateAssetMenu(fileName = "NewFloatEventChannel", menuName = "Hijack Highway/Events/Float Event Channel")]
    public class FloatEventChannelSO : ScriptableObject
    {
        public event Action<float> OnEventRaised;

        public void RaiseEvent(float value)
        {
            if (OnEventRaised != null)
            {
                OnEventRaised.Invoke(value);
            }
        }
    }
}
