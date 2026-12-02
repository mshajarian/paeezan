using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Progression.Tests
{
    public class ProgressionServiceTests
    {
        private const string Shield = "powerup.shield";
        private const string DoubleScore = "powerup.double_score";
        private const string Amber = "player.amber";
        private const string Mist = "world.mist";

        [Test]
        public void NewProfileStartsWithBothClassicThemes()
        {
            var service = new ProgressionService(new MemoryStorage());

            Assert.That(service.Coins, Is.Zero);
            Assert.That(service.EquippedPlayerThemeId, Is.EqualTo("player.classic"));
            Assert.That(service.EquippedWorldThemeId, Is.EqualTo("world.classic"));
            Assert.That(service.OwnsTheme(ThemeCategory.Player, "player.classic"), Is.True);
            Assert.That(service.OwnsTheme(ThemeCategory.World, "world.classic"), Is.True);
            Assert.That(service.GetPowerupQuantity(Shield), Is.Zero);
        }

        [Test]
        public void CompletedRunAwardsOneCoinForEachCollectedStar()
        {
            var storage = new MemoryStorage();
            var service = new ProgressionService(storage);
            long run = service.BeginRun();

            Assert.That(service.Coins, Is.Zero);
            Assert.That(storage.WriteCount, Is.Zero);

            Assert.That(service.AwardRun(run, 6), Is.EqualTo(ProgressionResult.Success));
            Assert.That(service.Coins, Is.EqualTo(6));
            Assert.That(storage.WriteCount, Is.EqualTo(1));
            Assert.That(new ProgressionService(storage).Coins, Is.EqualTo(6));
        }

        [TestCase(0, ProgressionResult.NoReward)]
        [TestCase(-1, ProgressionResult.InvalidRequest)]
        public void NonpositiveStarCountsDoNotCreditCoins(int stars, ProgressionResult expected)
        {
            var service = new ProgressionService(new MemoryStorage());

            Assert.That(service.AwardRun(service.BeginRun(), stars), Is.EqualTo(expected));
            Assert.That(service.Coins, Is.Zero);
        }

        [Test]
        public void ZeroStarCompletionClosesTheRunToLaterRewards()
        {
            var service = new ProgressionService(new MemoryStorage());
            long run = service.BeginRun();

            Assert.That(service.AwardRun(run, 0), Is.EqualTo(ProgressionResult.NoReward));
            Assert.That(service.AwardRun(run, 3), Is.EqualTo(ProgressionResult.AlreadyRewarded));
            Assert.That(service.Coins, Is.Zero);
        }

        [Test]
        public void RepeatedAndOlderRunRewardsAreRejectedAfterReload()
        {
            var storage = new MemoryStorage();
            var service = new ProgressionService(storage);
            long firstRun = service.BeginRun();

            Assert.That(service.AwardRun(firstRun, 2), Is.EqualTo(ProgressionResult.Success));
            Assert.That(service.AwardRun(firstRun, 2), Is.EqualTo(ProgressionResult.AlreadyRewarded));

            long secondRun = service.BeginRun();
            Assert.That(service.AwardRun(secondRun, 3), Is.EqualTo(ProgressionResult.Success));
            Assert.That(storage.WriteCount, Is.EqualTo(2));

            var reloaded = new ProgressionService(storage);
            Assert.That(reloaded.AwardRun(firstRun, 2), Is.EqualTo(ProgressionResult.AlreadyRewarded));
            Assert.That(reloaded.AwardRun(secondRun, 3), Is.EqualTo(ProgressionResult.AlreadyRewarded));
            Assert.That(reloaded.Coins, Is.EqualTo(5));
            Assert.That(storage.WriteCount, Is.EqualTo(2));
            Assert.That(reloaded.BeginRun(), Is.GreaterThan(secondRun));
        }

        [Test]
        public void InsufficientFundsLeavesTheWalletOwnershipAndInventoryUnchanged()
        {
            var storage = new MemoryStorage();
            var service = new ProgressionService(storage);
            Assert.That(service.AwardRun(service.BeginRun(), 4), Is.EqualTo(ProgressionResult.Success));

            Assert.That(service.PurchaseTheme(ThemeCategory.Player, Amber, 5),
                Is.EqualTo(ProgressionResult.InsufficientFunds));
            Assert.That(service.PurchasePowerup(Shield, 5), Is.EqualTo(ProgressionResult.InsufficientFunds));
            Assert.That(service.Coins, Is.EqualTo(4));
            Assert.That(service.OwnsTheme(ThemeCategory.Player, Amber), Is.False);
            Assert.That(service.GetPowerupQuantity(Shield), Is.Zero);
            Assert.That(storage.WriteCount, Is.EqualTo(1));
        }

        [Test]
        public void PlayerPrefsRoundTripPreservesAllProgressionAndExistingIdentityKeys()
        {
            string keyPrefix = "Progression.EditModeTests." + Guid.NewGuid().ToString("N");
            string existingName = PlayerPrefs.GetString("PlayerName", "");
            int existingScore = PlayerPrefs.GetInt("PlayerScore", -1);
            int existingHomeScore = PlayerPrefs.GetInt("PlayerHighScore", -1);

            try
            {
                var service = new ProgressionService(new PlayerPrefsProgressionStorage(keyPrefix));
                Assert.That(service.AwardRun(service.BeginRun(), 25), Is.EqualTo(ProgressionResult.Success));
                Assert.That(service.PurchaseTheme(ThemeCategory.Player, Amber, 5),
                    Is.EqualTo(ProgressionResult.Success));
                Assert.That(service.PurchaseTheme(ThemeCategory.World, Mist, 6),
                    Is.EqualTo(ProgressionResult.Success));
                Assert.That(service.EquipTheme(ThemeCategory.Player, Amber), Is.EqualTo(ProgressionResult.Success));
                Assert.That(service.EquipTheme(ThemeCategory.World, Mist), Is.EqualTo(ProgressionResult.Success));
                Assert.That(service.PurchasePowerup(Shield, 2), Is.EqualTo(ProgressionResult.Success));
                Assert.That(service.PurchasePowerup(Shield, 2), Is.EqualTo(ProgressionResult.Success));
                Assert.That(service.PurchasePowerup(DoubleScore, 3), Is.EqualTo(ProgressionResult.Success));
                Assert.That(service.ConsumePowerup(Shield), Is.EqualTo(ProgressionResult.Success));

                var reloaded = new ProgressionService(new PlayerPrefsProgressionStorage(keyPrefix));
                Assert.That(reloaded.Coins, Is.EqualTo(7));
                Assert.That(reloaded.OwnsTheme(ThemeCategory.Player, Amber), Is.True);
                Assert.That(reloaded.OwnsTheme(ThemeCategory.World, Mist), Is.True);
                Assert.That(reloaded.EquippedPlayerThemeId, Is.EqualTo(Amber));
                Assert.That(reloaded.EquippedWorldThemeId, Is.EqualTo(Mist));
                Assert.That(reloaded.GetPowerupQuantity(Shield), Is.EqualTo(1));
                Assert.That(reloaded.GetPowerupQuantity(DoubleScore), Is.EqualTo(1));
                Assert.That(PlayerPrefs.GetString("PlayerName", ""), Is.EqualTo(existingName));
                Assert.That(PlayerPrefs.GetInt("PlayerScore", -1), Is.EqualTo(existingScore));
                Assert.That(PlayerPrefs.GetInt("PlayerHighScore", -1), Is.EqualTo(existingHomeScore));
            }
            finally
            {
                PlayerPrefs.DeleteKey(keyPrefix + ".0");
                PlayerPrefs.DeleteKey(keyPrefix + ".1");
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void LegacySnapshotRetainsKnownDataAndSuppliesMissingDefaults()
        {
            var storage = new MemoryStorage();
            storage.Slots[0] = "{\"coins\":8,\"ownedPlayerThemeIds\":[\"player.amber\",\"player.old-palette\"],"
                + "\"equippedPlayerThemeId\":\"player.jade\"}";

            var service = new ProgressionService(storage);
            Assert.That(service.Coins, Is.EqualTo(8));
            Assert.That(service.OwnsTheme(ThemeCategory.Player, Amber), Is.True);
            Assert.That(service.EquippedPlayerThemeId, Is.EqualTo("player.classic"));
            Assert.That(service.EquippedWorldThemeId, Is.EqualTo("world.classic"));
            Assert.That(service.GetPowerupQuantity(Shield), Is.Zero);

            Assert.That(service.EquipTheme(ThemeCategory.Player, Amber), Is.EqualTo(ProgressionResult.Success));
            var reloaded = new ProgressionService(storage);
            Assert.That(reloaded.EquippedPlayerThemeId, Is.EqualTo(Amber));
            Assert.That(reloaded.OwnsTheme(ThemeCategory.Player, "player.old-palette"), Is.True);
        }

        [Test]
        public void LegacySlowOrbitStockMigratesToDoubleScoreOnce()
        {
            var storage = new MemoryStorage();
            storage.Slots[0] = "{\"schemaVersion\":1,\"revision\":3,\"consumables\":["
                + "{\"itemId\":\"powerup.slow_orbit\",\"count\":3}]}";

            var service = new ProgressionService(storage);
            Assert.That(service.GetPowerupQuantity(DoubleScore), Is.EqualTo(3));
            Assert.That(service.ConsumePowerup(DoubleScore), Is.EqualTo(ProgressionResult.Success));
            Assert.That(new ProgressionService(storage).GetPowerupQuantity(DoubleScore), Is.EqualTo(2));
        }

        [Test]
        public void DamagedSlotFallsBackToAValidSnapshot()
        {
            var storage = new MemoryStorage();
            storage.Slots[0] = "{\"schemaVersion\":1,\"revision\":3,\"coins\":8}";
            storage.Slots[1] = "not json";

            Assert.That(new ProgressionService(storage).Coins, Is.EqualTo(8));
        }

        [Test]
        public void NewerSchemaBlocksWritesAndIsPreserved()
        {
            var storage = new MemoryStorage();
            const string newerSnapshot = "{\"schemaVersion\":99,\"revision\":4,\"coins\":16}";
            storage.Slots[0] = "{\"schemaVersion\":1,\"revision\":3,\"coins\":8}";
            storage.Slots[1] = newerSnapshot;
            var service = new ProgressionService(storage);

            Assert.That(service.AwardRun(service.BeginRun(), 1), Is.EqualTo(ProgressionResult.SaveUnavailable));
            Assert.That(storage.Slots[1], Is.EqualTo(newerSnapshot));
            Assert.That(storage.WriteCount, Is.Zero);
        }

        [Test]
        public void FailedPurchaseCommitsNeitherDebitNorGrantAndCanBeRetried()
        {
            var storage = new MemoryStorage();
            var service = new ProgressionService(storage);
            Assert.That(service.AwardRun(service.BeginRun(), 9), Is.EqualTo(ProgressionResult.Success));
            storage.FailWrites = true;

            Assert.That(service.PurchaseTheme(ThemeCategory.Player, Amber, 5),
                Is.EqualTo(ProgressionResult.SaveUnavailable));
            Assert.That(service.Coins, Is.EqualTo(9));
            Assert.That(service.OwnsTheme(ThemeCategory.Player, Amber), Is.False);
            Assert.That(new ProgressionService(storage).Coins, Is.EqualTo(9));

            storage.FailWrites = false;
            Assert.That(service.PurchaseTheme(ThemeCategory.Player, Amber, 5), Is.EqualTo(ProgressionResult.Success));
            var reloaded = new ProgressionService(storage);
            Assert.That(reloaded.Coins, Is.EqualTo(4));
            Assert.That(reloaded.OwnsTheme(ThemeCategory.Player, Amber), Is.True);
        }

        [Test]
        public void NegativeSavedBalancesAreRepairedAndRewardsCannotOverflow()
        {
            var storage = new MemoryStorage();
            storage.Slots[0] = "{\"schemaVersion\":1,\"revision\":1,\"coins\":-12}";
            var service = new ProgressionService(storage);

            Assert.That(service.Coins, Is.Zero);
            Assert.That(service.AwardRun(service.BeginRun(), int.MaxValue), Is.EqualTo(ProgressionResult.Success));
            Assert.That(service.AwardRun(service.BeginRun(), 1), Is.EqualTo(ProgressionResult.BalanceLimit));
            Assert.That(service.Coins, Is.EqualTo(int.MaxValue));
            Assert.That(storage.WriteCount, Is.EqualTo(1));
        }

        [Test]
        public void RewardIsReconciledIfStorageReportsFailureAfterWriting()
        {
            var storage = new MemoryStorage { FailAfterWrite = true };
            var service = new ProgressionService(storage);
            long run = service.BeginRun();

            Assert.That(service.AwardRun(run, 3), Is.EqualTo(ProgressionResult.Success));
            Assert.That(service.AwardRun(run, 3), Is.EqualTo(ProgressionResult.AlreadyRewarded));
            Assert.That(new ProgressionService(storage).Coins, Is.EqualTo(3));
            Assert.That(storage.WriteCount, Is.EqualTo(1));
        }

        private sealed class MemoryStorage : IProgressionStorage
        {
            public readonly string[] Slots = new string[2];
            public int WriteCount { get; private set; }
            public bool FailWrites { get; set; }
            public bool FailAfterWrite { get; set; }

            public string Read(int slot)
            {
                return Slots[slot];
            }

            public void Write(int slot, string json)
            {
                if (FailWrites)
                    throw new IOException("Test save failure.");

                Slots[slot] = json;
                WriteCount++;

                if (FailAfterWrite)
                    throw new IOException("Test failure after saving.");
            }
        }
    }
}
