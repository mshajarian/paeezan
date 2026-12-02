using System;
using Progression;
using UnityEngine;

namespace ScriptableObjects.GameEvents
{
    public readonly struct RunPowerupState
    {
        public bool RunActive { get; }
        public bool ShieldActive { get; }
        public int StartProtectionSeconds { get; }
        public int DoubleScoreSeconds { get; }
        public int ShieldQuantity { get; }
        public int DoubleScoreQuantity { get; }
        public PowerupActivationResult? ActivationResult { get; }

        public RunPowerupState(bool runActive, bool shieldActive, int startProtectionSeconds, int doubleScoreSeconds,
            int shieldQuantity, int doubleScoreQuantity, PowerupActivationResult? activationResult = null)
        {
            RunActive = runActive;
            ShieldActive = shieldActive;
            StartProtectionSeconds = startProtectionSeconds;
            DoubleScoreSeconds = doubleScoreSeconds;
            ShieldQuantity = shieldQuantity;
            DoubleScoreQuantity = doubleScoreQuantity;
            ActivationResult = activationResult;
        }
    }

    [CreateAssetMenu(menuName = "GameEvents/Run Powerup State")]
    public sealed class RunPowerupStateEvent : ScriptableObject
    {
        public event Action<RunPowerupState> OnEventRaised;

        public void Raise(RunPowerupState state)
        {
            OnEventRaised?.Invoke(state);
        }
    }
}
