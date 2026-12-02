using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Progression.Tests
{
    public sealed class RunPowerupTests
    {
        [Test]
        public void ShieldAbsorbsOneHitAndCannotSpendAnotherWhileArmed()
        {
            var storage = new MemoryStorage();
            var progression = CreateStockedProgression(storage);
            var effects = new RunPowerups();
            effects.BeginRun(18);

            Assert.That(effects.TryAbsorbHazard(20), Is.False);
            Assert.That(effects.TryActivate(progression, ProgressionService.ShieldId, 20),
                Is.EqualTo(PowerupActivationResult.Activated));
            Assert.That(effects.ShieldActive, Is.True);
            Assert.That(effects.TryActivate(progression, ProgressionService.ShieldId, 21),
                Is.EqualTo(PowerupActivationResult.AlreadyActive));
            Assert.That(new ProgressionService(storage).GetPowerupQuantity(ProgressionService.ShieldId), Is.EqualTo(1));

            Assert.That(effects.TryAbsorbHazard(21), Is.True);
            Assert.That(effects.ShieldActive, Is.False);
            Assert.That(effects.TryAbsorbHazard(21), Is.False);
        }

        [Test]
        public void StartingProtectionExpiresExactlyOneSecondAfterMovementBegins()
        {
            var progression = CreateStockedProgression(new MemoryStorage());
            var effects = new RunPowerups();
            effects.BeginRun(40);

            Assert.That(effects.StartProtectionRemaining(40), Is.EqualTo(1d));
            Assert.That(effects.TryAbsorbHazard(40), Is.True);
            Assert.That(effects.TryAbsorbHazard(40.999), Is.True);
            Assert.That(effects.TryAbsorbHazard(41), Is.False);
            Assert.That(effects.StartProtectionRemaining(41), Is.Zero);
            Assert.That(progression.GetPowerupQuantity(ProgressionService.ShieldId), Is.EqualTo(2));
        }

        [Test]
        public void StartingProtectionDoesNotConsumeAnAlreadyArmedPaidShield()
        {
            var progression = CreateStockedProgression(new MemoryStorage());
            var effects = new RunPowerups();
            effects.BeginRun(100);

            Assert.That(effects.TryActivate(progression, ProgressionService.ShieldId, 100.25),
                Is.EqualTo(PowerupActivationResult.Activated));
            Assert.That(effects.TryAbsorbHazard(100.75), Is.True);
            Assert.That(effects.ShieldActive, Is.True);
            Assert.That(effects.TryAbsorbHazard(101), Is.True);
            Assert.That(effects.ShieldActive, Is.False);
            Assert.That(effects.TryAbsorbHazard(101), Is.False);
            Assert.That(progression.GetPowerupQuantity(ProgressionService.ShieldId), Is.EqualTo(1));
        }

        [Test]
        public void DoubleScoreExpiresAfterTenSecondsWithoutMultiplyingStarCurrency()
        {
            var storage = new MemoryStorage();
            var progression = CreateStockedProgression(storage);
            long run = progression.BeginRun();
            int startingCoins = progression.Coins;
            var effects = new RunPowerups();
            effects.BeginRun(20);

            Assert.That(effects.TryActivate(progression, ProgressionService.DoubleScoreId, 20),
                Is.EqualTo(PowerupActivationResult.Activated));
            Assert.That(effects.DoubleScoreRemaining(20), Is.EqualTo(10d));
            Assert.That(effects.ScoreForStar(3, 29.99), Is.EqualTo(6));
            Assert.That(effects.TryActivate(progression, ProgressionService.DoubleScoreId, 29.99),
                Is.EqualTo(PowerupActivationResult.AlreadyActive));
            Assert.That(progression.GetPowerupQuantity(ProgressionService.DoubleScoreId), Is.EqualTo(1));
            Assert.That(effects.ScoreForStar(3, 30), Is.EqualTo(3));
            Assert.That(effects.DoubleScoreRemaining(30), Is.Zero);

            Assert.That(effects.TryActivate(progression, ProgressionService.DoubleScoreId, 30),
                Is.EqualTo(PowerupActivationResult.Activated));
            Assert.That(new ProgressionService(storage).GetPowerupQuantity(ProgressionService.DoubleScoreId), Is.Zero);

            effects.EndRun();
            Assert.That(progression.AwardRun(run, 2), Is.EqualTo(ProgressionResult.Success));
            Assert.That(progression.Coins, Is.EqualTo(startingCoins + 2));
        }

        [Test]
        public void RunBoundariesBlockActivationAndClearBothEffects()
        {
            var progression = CreateStockedProgression(new MemoryStorage());
            var effects = new RunPowerups();
            Assert.That(effects.TryActivate(progression, ProgressionService.ShieldId, 20),
                Is.EqualTo(PowerupActivationResult.RunInactive));
            Assert.That(progression.GetPowerupQuantity(ProgressionService.ShieldId), Is.EqualTo(2));

            effects.BeginRun(21);
            Assert.That(effects.TryActivate(progression, ProgressionService.ShieldId, 21),
                Is.EqualTo(PowerupActivationResult.Activated));
            Assert.That(effects.TryActivate(progression, ProgressionService.DoubleScoreId, 21),
                Is.EqualTo(PowerupActivationResult.Activated));
            Assert.That(effects.ShieldActive, Is.True);
            Assert.That(effects.DoubleScoreRemaining(21), Is.EqualTo(10d));

            effects.EndRun();
            Assert.That(effects.TryActivate(progression, ProgressionService.DoubleScoreId, 21.5),
                Is.EqualTo(PowerupActivationResult.RunInactive));
            Assert.That(progression.GetPowerupQuantity(ProgressionService.DoubleScoreId), Is.EqualTo(1));
            Assert.That(effects.TryAbsorbHazard(21.5), Is.False);
            Assert.That(effects.StartProtectionRemaining(21.5), Is.Zero);
            Assert.That(effects.DoubleScoreRemaining(21.5), Is.Zero);

            effects.BeginRun(23);
            Assert.That(effects.ShieldActive, Is.False);
            Assert.That(effects.ScoreForStar(3, 23), Is.EqualTo(3));
            Assert.That(effects.StartProtectionRemaining(23), Is.EqualTo(1d));
        }

        [Test]
        public void StockSaveFailureLeavesEffectOffAndInventoryIntact()
        {
            var storage = new MemoryStorage();
            var progression = CreateStockedProgression(storage);
            var effects = new RunPowerups();
            effects.BeginRun(20);
            storage.BlockWrites = true;

            Assert.That(effects.TryActivate(progression, ProgressionService.ShieldId, 20),
                Is.EqualTo(PowerupActivationResult.SaveUnavailable));
            Assert.That(effects.ShieldActive, Is.False);
            Assert.That(progression.GetPowerupQuantity(ProgressionService.ShieldId), Is.EqualTo(2));
        }

        [Test]
        public void EmptyAndUnknownPowerupsAreRejected()
        {
            var progression = new ProgressionService(new MemoryStorage());
            var effects = new RunPowerups();
            effects.BeginRun(20);

            Assert.That(effects.TryActivate(progression, ProgressionService.DoubleScoreId, 20),
                Is.EqualTo(PowerupActivationResult.OutOfStock));
            Assert.That(effects.TryActivate(progression, "powerup.unknown", 20),
                Is.EqualTo(PowerupActivationResult.InvalidPowerup));
            Assert.That(effects.DoubleScoreRemaining(20), Is.Zero);
        }

        [Test]
        public void AuthoredScorePickupOnlyAcceptsItsTriggerOnce()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Prefab_Game/Prefab_Score.prefab");
            Assert.That(prefab, Is.Not.Null);

            var instance = Object.Instantiate(prefab);
            try
            {
                // This Editor test assembly cannot reference the predefined gameplay assembly directly.
                var pickup = instance.GetComponent("ScorePickup");
                Assert.That(pickup, Is.Not.Null);
                var collider = instance.GetComponent<BoxCollider2D>();
                Assert.That(collider.isTrigger, Is.True);
                var type = pickup.GetType();
                type.GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(pickup, null);
                var collect = type.GetMethod("TryCollect");

                Assert.That(collect.Invoke(pickup, new object[] { null }), Is.False);
                Assert.That(collider.enabled, Is.True);
                Assert.That(collect.Invoke(pickup, new object[] { collider }), Is.True);
                Assert.That(collider.enabled, Is.False);
                Assert.That(collect.Invoke(pickup, new object[] { collider }), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static ProgressionService CreateStockedProgression(MemoryStorage storage)
        {
            var progression = new ProgressionService(storage);
            Assert.That(progression.AwardRun(progression.BeginRun(), 20), Is.EqualTo(ProgressionResult.Success));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(progression.PurchasePowerup(ProgressionService.ShieldId, 1), Is.EqualTo(ProgressionResult.Success));
                Assert.That(progression.PurchasePowerup(ProgressionService.DoubleScoreId, 1), Is.EqualTo(ProgressionResult.Success));
            }
            return progression;
        }

        private sealed class MemoryStorage : IProgressionStorage
        {
            private readonly string[] slots = new string[2];

            public bool BlockWrites { get; set; }
            public string Read(int slot) => slots[slot];

            public void Write(int slot, string json)
            {
                if (BlockWrites)
                    throw new IOException("Simulated save failure.");

                slots[slot] = json;
            }
        }
    }
}
