using System;

namespace Progression
{
    public enum PowerupActivationResult
    {
        Activated,
        RunInactive,
        AlreadyActive,
        OutOfStock,
        SaveUnavailable,
        InvalidPowerup
    }

    public sealed class RunPowerups
    {
        public const double StartProtectionDuration = 1d;
        public const double DoubleScoreDuration = 10d;

        private double startProtectionEndsAt;
        private double doubleScoreEndsAt;

        public bool RunActive { get; private set; }
        public bool ShieldActive { get; private set; }

        public void BeginRun(double time)
        {
            EndRun();
            RunActive = true;
            startProtectionEndsAt = time + StartProtectionDuration;
        }

        public void EndRun()
        {
            RunActive = false;
            ShieldActive = false;
            startProtectionEndsAt = 0;
            doubleScoreEndsAt = 0;
        }

        public PowerupActivationResult TryActivate(ProgressionService progression, string id, double time)
        {
            if (!RunActive)
                return PowerupActivationResult.RunInactive;

            bool isShield = id == ProgressionService.ShieldId;
            if (!isShield && id != ProgressionService.DoubleScoreId)
                return PowerupActivationResult.InvalidPowerup;
            if (isShield ? ShieldActive : DoubleScoreRemaining(time) > 0)
                return PowerupActivationResult.AlreadyActive;

            ProgressionResult consumption = progression.ConsumePowerup(id);
            if (consumption == ProgressionResult.OutOfStock)
                return PowerupActivationResult.OutOfStock;
            if (consumption != ProgressionResult.Success)
                return PowerupActivationResult.SaveUnavailable;

            if (isShield)
                ShieldActive = true;
            else
                doubleScoreEndsAt = time + DoubleScoreDuration;

            return PowerupActivationResult.Activated;
        }

        public bool TryAbsorbHazard(double time)
        {
            if (StartProtectionRemaining(time) > 0)
                return true;
            if (!ShieldActive)
                return false;

            ShieldActive = false;
            return true;
        }

        public double StartProtectionRemaining(double time)
        {
            return RunActive ? Math.Max(0, startProtectionEndsAt - time) : 0;
        }

        public double DoubleScoreRemaining(double time)
        {
            return RunActive ? Math.Max(0, doubleScoreEndsAt - time) : 0;
        }

        public int ScoreForStar(int baseScore, double time)
        {
            return DoubleScoreRemaining(time) > 0 ? baseScore * 2 : baseScore;
        }
    }
}
