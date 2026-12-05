using System;
using UnityEngine;

namespace ScriptableObjects.GameEvents
{
    [CreateAssetMenu(menuName = "GameEvents/Powerup Request")]
    public sealed class PowerupRequestEvent : ScriptableObject
    {
        public event Action<string> OnEventRaised;

        public void Raise(string itemId)
        {
            OnEventRaised?.Invoke(itemId);
        }
    }
}
