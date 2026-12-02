using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Progression.Tests
{
    public sealed class ShopCatalogTests
    {
        [Test]
        public void BundledCatalogHasBothDefaultsAndTwoOffersInEachCategory()
        {
            var catalog = ShopCatalog.Main;
            Assert.That(catalog.IsValid, Is.True, catalog.Error);
            var items = catalog.Sections.SelectMany(section => section.Items).ToArray();
            Assert.That(items.Where(item => item.IsDefault).Select(item => item.Id), Is.EquivalentTo(new[]
            {
                ProgressionService.DefaultPlayerThemeId, ProgressionService.DefaultWorldThemeId
            }));
            foreach (var category in new[] { ShopItemCategory.Powerup, ShopItemCategory.PlayerTheme, ShopItemCategory.WorldTheme })
                Assert.That(items.Count(item => item.Category == category && item.ForSale), Is.GreaterThanOrEqualTo(2));
            Assert.That(items.All(item => item.Icon != null), Is.True);
        }

        [Test]
        public void ConfiguredBundlePurchaseCommitsOneDebitAndTheWholeQuantity()
        {
            var catalog = ShopCatalog.LoadFromJson(BundledJson().Replace("\"quantityPerPurchase\": 1", "\"quantityPerPurchase\": 3"));
            Assert.That(catalog.IsValid, Is.True, catalog.Error);
            var storage = new MemoryStorage();
            var progression = new ProgressionService(storage);
            Assert.That(catalog.TryGetItem(ProgressionService.ShieldId, out var item), Is.True);
            Assert.That(progression.AwardRun(progression.BeginRun(), item.PriceCoins), Is.EqualTo(ProgressionResult.Success));

            Assert.That(catalog.Purchase(progression, item.Id), Is.EqualTo(ProgressionResult.Success));
            var reloaded = new ProgressionService(storage);
            Assert.That(reloaded.Coins, Is.Zero);
            Assert.That(reloaded.GetPowerupQuantity(item.Id), Is.EqualTo(3));
            Assert.That(storage.Writes, Is.EqualTo(2));
        }

        [Test]
        public void ThemePurchasesRejectUnknownUnaffordableAndAlreadyOwnedItems()
        {
            var catalog = ShopCatalog.Main;
            var storage = new MemoryStorage();
            var progression = new ProgressionService(storage);
            var theme = catalog.Sections.SelectMany(section => section.Items)
                .First(item => item.Category == ShopItemCategory.PlayerTheme && item.ForSale);

            Assert.That(catalog.Purchase(progression, "player.unknown"), Is.EqualTo(ProgressionResult.InvalidRequest));
            Assert.That(catalog.Purchase(progression, theme.Id), Is.EqualTo(ProgressionResult.InsufficientFunds));
            Assert.That(storage.Writes, Is.Zero);
            Assert.That(progression.AwardRun(progression.BeginRun(), theme.PriceCoins + 1), Is.EqualTo(ProgressionResult.Success));
            Assert.That(catalog.Purchase(progression, theme.Id), Is.EqualTo(ProgressionResult.Success));
            Assert.That(catalog.Purchase(progression, theme.Id), Is.EqualTo(ProgressionResult.AlreadyOwned));
            Assert.That(progression.EquippedPlayerThemeId, Is.EqualTo(ProgressionService.DefaultPlayerThemeId));
            Assert.That(progression.Coins, Is.EqualTo(1));
            Assert.That(storage.Writes, Is.EqualTo(2));
        }

        [TestCase("\"priceCoins\": 5", "\"priceCoins\": -5")]
        [TestCase("\"priceCoins\": 5", "\"priceCoins\": 5.5")]
        [TestCase("\"quantityPerPurchase\": 1", "\"quantityPerPurchase\": 0")]
        [TestCase("\"visualId\": \"shield\"", "\"visualId\": \"missing_visual\"")]
        [TestCase("\"id\": \"powerup.shield\"", "\"id\": \"powerup.unknown\"")]
        [TestCase("\"id\": \"player.amber\"", "\"id\": \"player.jade\"")]
        public void InvalidConfigurationDisablesSalesAndKeepsClassicThemes(string original, string replacement)
        {
            var catalog = ShopCatalog.LoadFromJson(BundledJson().Replace(original, replacement));
            var storage = new MemoryStorage();
            var progression = new ProgressionService(storage);

            Assert.That(catalog.IsValid, Is.False);
            Assert.That(catalog.Error, Is.Not.Empty);
            Assert.That(catalog.Purchase(progression, ProgressionService.ShieldId), Is.EqualTo(ProgressionResult.CatalogUnavailable));
            Assert.That(catalog.ResolveTheme(progression, ThemeCategory.Player).Id, Is.EqualTo(ProgressionService.DefaultPlayerThemeId));
            Assert.That(catalog.ResolveTheme(progression, ThemeCategory.World).Id, Is.EqualTo(ProgressionService.DefaultWorldThemeId));
            Assert.That(storage.Writes, Is.Zero);
        }

        [Test]
        public void SectionAndItemOrderComeFromCatalogValues()
        {
            string json = BundledJson()
                .Replace("\"order\": 10", "\"order\": 90")
                .Replace("\"order\": 20", "\"order\": 80");
            var catalog = ShopCatalog.LoadFromJson(json);

            Assert.That(catalog.IsValid, Is.True, catalog.Error);
            Assert.That(catalog.Sections[0].Items[0].Id, Is.EqualTo(ProgressionService.DefaultWorldThemeId));
            var powerups = catalog.Sections.Single(section => section.Items[0].Category == ShopItemCategory.Powerup);
            Assert.That(powerups.Items[0].Id, Is.EqualTo(ProgressionService.DoubleScoreId));
        }

        [Test]
        public void ConfiguredPriceIsUsedWhenCheckingBalanceAndDebiting()
        {
            var catalog = ShopCatalog.LoadFromJson(BundledJson().Replace("\"priceCoins\": 5", "\"priceCoins\": 8"));
            var progression = new ProgressionService(new MemoryStorage());

            Assert.That(catalog.IsValid, Is.True, catalog.Error);
            Assert.That(progression.AwardRun(progression.BeginRun(), 7), Is.EqualTo(ProgressionResult.Success));
            Assert.That(catalog.Purchase(progression, ProgressionService.ShieldId), Is.EqualTo(ProgressionResult.InsufficientFunds));
            Assert.That(progression.Coins, Is.EqualTo(7));
            Assert.That(catalog.ClaimFreeCoin(progression), Is.EqualTo(ProgressionResult.Success));
            Assert.That(catalog.Purchase(progression, ProgressionService.ShieldId), Is.EqualTo(ProgressionResult.Success));
            Assert.That(progression.Coins, Is.Zero);
            Assert.That(progression.GetPowerupQuantity(ProgressionService.ShieldId), Is.EqualTo(1));
        }

        [Test]
        public void FreeTestCoinsAreRepeatablePersistedAndIndependentOfRunCompletion()
        {
            var catalog = ShopCatalog.Main;
            var storage = new MemoryStorage();
            var progression = new ProgressionService(storage);
            long run = progression.BeginRun();

            Assert.That(catalog.FreeCoinAvailable, Is.True);
            Assert.That(catalog.ClaimFreeCoin(progression), Is.EqualTo(ProgressionResult.Success));
            Assert.That(catalog.ClaimFreeCoin(progression), Is.EqualTo(ProgressionResult.Success));
            Assert.That(new ProgressionService(storage).Coins, Is.EqualTo(2));
            Assert.That(progression.AwardRun(run, 1), Is.EqualTo(ProgressionResult.Success));
            Assert.That(progression.AwardRun(run, 1), Is.EqualTo(ProgressionResult.AlreadyRewarded));
            Assert.That(new ProgressionService(storage).Coins, Is.EqualTo(3));
        }

        [Test]
        public void FreeCoinCanBeDisabledInTheCatalog()
        {
            var catalog = ShopCatalog.LoadFromJson(BundledJson().Replace("\"allowFreeTestCoin\": true", "\"allowFreeTestCoin\": false"));
            var storage = new MemoryStorage();
            var progression = new ProgressionService(storage);

            Assert.That(catalog.IsValid, Is.True, catalog.Error);
            Assert.That(catalog.FreeCoinAvailable, Is.False);
            Assert.That(catalog.ClaimFreeCoin(progression), Is.EqualTo(ProgressionResult.InvalidRequest));
            Assert.That(storage.Writes, Is.Zero);
        }

        private static string BundledJson()
        {
            return Resources.Load<TextAsset>(ShopCatalog.CatalogResourcePath).text;
        }

        private sealed class MemoryStorage : IProgressionStorage
        {
            private readonly string[] slots = new string[2];
            public int Writes { get; private set; }
            public string Read(int slot) => slots[slot];

            public void Write(int slot, string json)
            {
                slots[slot] = json;
                Writes++;
            }
        }
    }
}
