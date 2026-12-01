using System;
using NUnit.Framework;
using UnityEngine;

namespace Progression.Tests
{
    public sealed class ThemeSelectionTests
    {
        private const string Amber = "player.amber";
        private const string Dawn = "world.dawn";

        [Test]
        public void EquipRejectsUnknownConsumableAndUnownedChoices()
        {
            var catalog = ShopCatalog.Main;
            var progression = new ProgressionService(new MemoryStorage());

            Assert.That(catalog.IsValid, Is.True, catalog.Error);
            Assert.That(catalog.Equip(progression, "player.unknown"), Is.EqualTo(ProgressionResult.InvalidRequest));
            Assert.That(catalog.Equip(progression, ProgressionService.ShieldId), Is.EqualTo(ProgressionResult.InvalidRequest));
            Assert.That(catalog.Equip(progression, Amber), Is.EqualTo(ProgressionResult.NotOwned));
            Assert.That(catalog.Equip(progression, Dawn), Is.EqualTo(ProgressionResult.NotOwned));
            Assert.That(progression.EquipTheme(ThemeCategory.Player, Dawn), Is.EqualTo(ProgressionResult.InvalidRequest));
            Assert.That(progression.EquippedPlayerThemeId, Is.EqualTo(ProgressionService.DefaultPlayerThemeId));
            Assert.That(progression.EquippedWorldThemeId, Is.EqualTo(ProgressionService.DefaultWorldThemeId));
        }

        [Test]
        public void MissingCatalogFallsBackToClassicWithoutErasingOwnedSelection()
        {
            var catalog = ShopCatalog.LoadFromJson(null);
            var progression = new ProgressionService(new MemoryStorage());
            Assert.That(progression.AwardRun(progression.BeginRun(), 2), Is.EqualTo(ProgressionResult.Success));
            Assert.That(progression.PurchaseTheme(ThemeCategory.Player, Amber, 1), Is.EqualTo(ProgressionResult.Success));
            Assert.That(progression.PurchaseTheme(ThemeCategory.World, Dawn, 1), Is.EqualTo(ProgressionResult.Success));
            Assert.That(progression.EquipTheme(ThemeCategory.Player, Amber), Is.EqualTo(ProgressionResult.Success));
            Assert.That(progression.EquipTheme(ThemeCategory.World, Dawn), Is.EqualTo(ProgressionResult.Success));

            Assert.That(catalog.IsValid, Is.False);
            Assert.That(catalog.ResolveTheme(progression, ThemeCategory.Player).Id,
                Is.EqualTo(ProgressionService.DefaultPlayerThemeId));
            Assert.That(catalog.ResolveTheme(progression, ThemeCategory.World).Id,
                Is.EqualTo(ProgressionService.DefaultWorldThemeId));
            Assert.That(progression.EquippedPlayerThemeId, Is.EqualTo(Amber));
            Assert.That(progression.EquippedWorldThemeId, Is.EqualTo(Dawn));
            Assert.That(progression.OwnsTheme(ThemeCategory.Player, Amber), Is.True);
            Assert.That(progression.OwnsTheme(ThemeCategory.World, Dawn), Is.True);
        }

        [Test]
        public void InvalidSavedSelectionsUseBothClassicThemes()
        {
            var catalog = ShopCatalog.Main;
            var storage = new MemoryStorage();
            storage.Write(0, "{\"ownedPlayerThemeIds\":[\"player.amber\"],\"equippedPlayerThemeId\":\"world.dawn\","
                + "\"equippedWorldThemeId\":\"world.dawn\"}");
            var progression = new ProgressionService(storage);

            Assert.That(catalog.ResolveTheme(progression, ThemeCategory.Player).IsDefault, Is.True);
            Assert.That(catalog.ResolveTheme(progression, ThemeCategory.World).IsDefault, Is.True);
            Assert.That(progression.OwnsTheme(ThemeCategory.Player, Amber), Is.True);
        }

        [Test]
        public void PurchasesStayUnequippedAndSelectionsSurvivePlayerPrefsReload()
        {
            string keyPrefix = "Progression.ThemeSelectionTests." + Guid.NewGuid().ToString("N");
            var catalog = ShopCatalog.Main;
            Assert.That(catalog.IsValid, Is.True, catalog.Error);

            try
            {
                var progression = new ProgressionService(new PlayerPrefsProgressionStorage(keyPrefix));
                Assert.That(progression.AwardRun(progression.BeginRun(), 1000), Is.EqualTo(ProgressionResult.Success));
                Assert.That(catalog.Purchase(progression, Amber), Is.EqualTo(ProgressionResult.Success));
                Assert.That(catalog.Purchase(progression, Dawn), Is.EqualTo(ProgressionResult.Success));
                Assert.That(catalog.ResolveTheme(progression, ThemeCategory.Player).IsDefault, Is.True);
                Assert.That(catalog.ResolveTheme(progression, ThemeCategory.World).IsDefault, Is.True);

                Assert.That(catalog.Equip(progression, Amber), Is.EqualTo(ProgressionResult.Success));
                Assert.That(catalog.Equip(progression, Dawn), Is.EqualTo(ProgressionResult.Success));

                var reloaded = new ProgressionService(new PlayerPrefsProgressionStorage(keyPrefix));
                Assert.That(catalog.ResolveTheme(reloaded, ThemeCategory.Player).Id, Is.EqualTo(Amber));
                Assert.That(catalog.ResolveTheme(reloaded, ThemeCategory.World).Id, Is.EqualTo(Dawn));
                Assert.That(catalog.Equip(reloaded, ProgressionService.DefaultPlayerThemeId), Is.EqualTo(ProgressionResult.Success));
                Assert.That(reloaded.EquippedWorldThemeId, Is.EqualTo(Dawn));
                Assert.That(reloaded.OwnsTheme(ThemeCategory.Player, Amber), Is.True);
            }
            finally
            {
                PlayerPrefs.DeleteKey(keyPrefix + ".0");
                PlayerPrefs.DeleteKey(keyPrefix + ".1");
                PlayerPrefs.Save();
            }
        }

        private sealed class MemoryStorage : IProgressionStorage
        {
            private readonly string[] slots = new string[2];

            public string Read(int slot) => slots[slot];
            public void Write(int slot, string json) => slots[slot] = json;
        }
    }
}
