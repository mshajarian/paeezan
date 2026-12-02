using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Progression
{
    public enum ShopItemCategory
    {
        Powerup,
        PlayerTheme,
        WorldTheme
    }

    public sealed class ShopItem
    {
        public string Id { get; }
        public string DisplayName { get; }
        public ShopItemCategory Category { get; }
        public int PriceCoins { get; }
        public int QuantityPerPurchase { get; }
        public bool ForSale { get; }
        public Sprite Icon { get; }
        public Color Tint { get; }
        public Color BackgroundTint { get; }
        public bool IsDefault { get; }

        internal ShopItem(string id, string displayName, ShopItemCategory category, int priceCoins,
            int quantityPerPurchase, bool forSale, Sprite icon, Color tint, Color backgroundTint, bool isDefault)
        {
            Id = id;
            DisplayName = displayName;
            Category = category;
            PriceCoins = priceCoins;
            QuantityPerPurchase = quantityPerPurchase;
            ForSale = forSale;
            Icon = icon;
            Tint = tint;
            BackgroundTint = backgroundTint;
            IsDefault = isDefault;
        }
    }

    public sealed class ShopSection
    {
        public string DisplayName { get; }
        public IReadOnlyList<ShopItem> Items { get; }

        internal ShopSection(string displayName, List<ShopItem> items)
        {
            DisplayName = displayName;
            Items = items.AsReadOnly();
        }
    }

    public sealed class ShopCatalog
    {
        public const string CatalogResourcePath = "Shop/ShopCatalog";
        public const string ConfigResourcePath = "Shop/ShopCatalogConfig";
        private const string VisualsResourcePath = "Shop/ShopVisuals";
        private readonly Dictionary<string, ShopItem> itemsById;
        private static ShopCatalog main;

        public static ShopCatalog Main => main ??= LoadResources();
        public bool IsValid => Error == null;
        public string Error { get; }
        public bool FreeCoinAvailable { get; }
        public IReadOnlyList<ShopSection> Sections { get; }

        private ShopCatalog(List<ShopSection> sections, string error = null, bool freeCoinAvailable = false)
        {
            Sections = sections.AsReadOnly();
            Error = error;
            FreeCoinAvailable = freeCoinAvailable;
            itemsById = sections.SelectMany(section => section.Items).ToDictionary(item => item.Id, StringComparer.Ordinal);
        }

        public static ShopCatalog LoadFromJson(string json)
        {
            var visuals = Resources.Load<ShopVisualReferences>(VisualsResourcePath);
            if (string.IsNullOrWhiteSpace(json))
                return Fallback(visuals, "Shop catalog is missing.");

            try
            {
                var data = JsonUtility.FromJson<CatalogData>(json);
                return BuildCatalog(data, visuals);
            }
            catch (FormatException error)
            {
                return Fallback(visuals, error.Message);
            }
            catch (ArgumentException)
            {
                return Fallback(visuals, "Shop catalog JSON is invalid.");
            }
        }

        public static ShopCatalog LoadFromConfig(ShopCatalogConfig config)
        {
            var visuals = Resources.Load<ShopVisualReferences>(VisualsResourcePath);
            if (!config)
                return Fallback(visuals, "Shop catalog asset is missing.");

            try
            {
                var data = new CatalogData
                {
                    schemaVersion = config.schemaVersion,
                    allowFreeTestCoin = config.allowFreeTestCoin,
                    sections = config.sections?.Select(section => section == null ? null : new SectionData
                    {
                        id = section.id,
                        displayName = section.displayName,
                        category = CategoryName(section.category),
                        order = section.order,
                        items = section.items?.Select(item => item == null ? null : new ItemData
                        {
                            id = item.id,
                            displayName = item.displayName,
                            priceCoins = item.priceCoins,
                            quantityPerPurchase = item.quantityPerPurchase,
                            forSale = item.forSale,
                            order = item.order,
                            visualId = item.visualId,
                            tint = "#" + ColorUtility.ToHtmlStringRGB(item.tint),
                            backgroundTint = "#" + ColorUtility.ToHtmlStringRGB(item.backgroundTint),
                            iconOverride = item.iconOverride
                        }).ToArray()
                    }).ToArray()
                };

                return BuildCatalog(data, visuals);
            }
            catch (FormatException error)
            {
                return Fallback(visuals, error.Message);
            }
            catch (ArgumentException)
            {
                return Fallback(visuals, "Shop catalog asset is invalid.");
            }
        }

        private static ShopCatalog LoadResources()
        {
            var config = Resources.Load<ShopCatalogConfig>(ConfigResourcePath);
            if (config && !config.useJsonCatalog)
                return LoadFromConfig(config);

            return LoadFromJson(Resources.Load<TextAsset>(CatalogResourcePath)?.text);
        }

        private static ShopCatalog BuildCatalog(CatalogData data, ShopVisualReferences visuals)
        {
            Require(data != null && data.schemaVersion == 1, "Unsupported shop catalog version.");
            Require(data.sections != null && data.sections.Length > 0, "The shop catalog has no sections.");

            var sectionIds = new HashSet<string>(StringComparer.Ordinal);
            var itemIds = new HashSet<string>(StringComparer.Ordinal);
            var sections = new List<ShopSection>();
            foreach (var section in data.sections.OrderBy(entry => entry?.order ?? int.MaxValue))
            {
                Require(section != null && !string.IsNullOrWhiteSpace(section.id) && sectionIds.Add(section.id),
                    "Shop section IDs must be present and unique.");
                Require(!string.IsNullOrWhiteSpace(section.displayName) && section.items != null && section.items.Length > 0,
                    $"Section '{section.id}' requires a name and at least one item.");
                ShopItemCategory category = ParseCategory(section.category);
                var items = new List<ShopItem>();
                foreach (var item in section.items.OrderBy(entry => entry?.order ?? int.MaxValue))
                {
                    Require(item != null && !string.IsNullOrWhiteSpace(item.id) && itemIds.Add(item.id),
                        "Shop item IDs must be present and unique.");
                    items.Add(ParseItem(item, category, visuals));
                }

                sections.Add(new ShopSection(section.displayName, items));
            }

            Require(itemIds.Contains(ProgressionService.DefaultPlayerThemeId)
                && itemIds.Contains(ProgressionService.DefaultWorldThemeId), "Both Classic themes are required.");
            return new ShopCatalog(sections, freeCoinAvailable: data.allowFreeTestCoin);
        }

        public bool TryGetItem(string id, out ShopItem item)
        {
            if (id != null)
                return itemsById.TryGetValue(id, out item);

            item = null;
            return false;
        }

        public ProgressionResult Purchase(ProgressionService service, string id)
        {
            if (!IsValid)
                return ProgressionResult.CatalogUnavailable;
            if (service == null || !TryGetItem(id, out var item) || !item.ForSale)
                return ProgressionResult.InvalidRequest;

            return item.Category == ShopItemCategory.Powerup
                ? service.PurchasePowerup(item.Id, item.PriceCoins, item.QuantityPerPurchase)
                : service.PurchaseTheme(ThemeCategoryFor(item.Category), item.Id, item.PriceCoins);
        }

        public ProgressionResult Equip(ProgressionService service, string id)
        {
            if (service == null || !TryGetItem(id, out var item) || item.Category == ShopItemCategory.Powerup)
                return ProgressionResult.InvalidRequest;

            return service.EquipTheme(ThemeCategoryFor(item.Category), item.Id);
        }

        public ProgressionResult ClaimFreeCoin(ProgressionService service)
        {
            if (!IsValid)
                return ProgressionResult.CatalogUnavailable;

            return FreeCoinAvailable && service != null
                ? service.GrantFreeTestCoin()
                : ProgressionResult.InvalidRequest;
        }

        public ShopItem ResolveTheme(ProgressionService service, ThemeCategory category)
        {
            bool isPlayer = category == ThemeCategory.Player;
            string requested = isPlayer ? service?.EquippedPlayerThemeId : service?.EquippedWorldThemeId;
            var expected = isPlayer ? ShopItemCategory.PlayerTheme : ShopItemCategory.WorldTheme;

            if (TryGetItem(requested, out var item) && item.Category == expected && service.OwnsTheme(category, item.Id))
                return item;

            return itemsById[isPlayer ? ProgressionService.DefaultPlayerThemeId : ProgressionService.DefaultWorldThemeId];
        }

        private static ShopItem ParseItem(ItemData item, ShopItemCategory category, ShopVisualReferences visuals)
        {
            bool consumable = category == ShopItemCategory.Powerup;
            bool defaultTheme = item.id == ProgressionService.DefaultPlayerThemeId
                || item.id == ProgressionService.DefaultWorldThemeId;
            bool validId = consumable ? ProgressionService.IsKnownPowerup(item.id)
                : ProgressionService.IsThemeId(ThemeCategoryFor(category), item.id);
            Require(validId, $"'{item.id}' is an unknown item ID for this section.");
            Require(!string.IsNullOrWhiteSpace(item.displayName), $"'{item.id}' needs a display name.");
            Require(defaultTheme ? item.priceCoins == 0 && !item.forSale : IsPositiveInteger(item.priceCoins),
                $"'{item.id}' has an invalid coin price or sale status.");
            Require(consumable ? IsPositiveInteger(item.quantityPerPurchase) : item.quantityPerPurchase == 0,
                $"'{item.id}' has an invalid purchase quantity.");

            Sprite icon = item.iconOverride;
            if (!icon && visuals && !string.IsNullOrWhiteSpace(item.visualId))
                icon = visuals.Find(item.visualId);
            Require(icon != null, $"'{item.id}' references an unavailable visual '{item.visualId}'.");
            Color tint = ParseColor(item.tint, item.id);
            Color backgroundTint = category == ShopItemCategory.WorldTheme
                ? ParseColor(item.backgroundTint, item.id) : Color.white;

            return new ShopItem(item.id, item.displayName, category, (int)item.priceCoins, (int)item.quantityPerPurchase,
                item.forSale, icon, tint, backgroundTint, defaultTheme);
        }

        private static bool IsPositiveInteger(double value)
        {
            return value > 0 && value <= int.MaxValue && value == Math.Truncate(value);
        }

        private static Color ParseColor(string value, string itemId)
        {
            if (value != null && value.Length == 7 && value[0] == '#' && ColorUtility.TryParseHtmlString(value, out var color))
                return color;

            throw new FormatException($"'{itemId}' needs an opaque color in #RRGGBB format.");
        }

        private static ShopItemCategory ParseCategory(string category)
        {
            return category switch
            {
                "powerup" => ShopItemCategory.Powerup,
                "player_theme" => ShopItemCategory.PlayerTheme,
                "world_theme" => ShopItemCategory.WorldTheme,
                _ => throw new FormatException($"Unknown shop category '{category}'.")
            };
        }

        private static string CategoryName(ShopItemCategory category)
        {
            return category switch
            {
                ShopItemCategory.Powerup => "powerup",
                ShopItemCategory.PlayerTheme => "player_theme",
                ShopItemCategory.WorldTheme => "world_theme",
                _ => throw new FormatException($"Unknown shop category '{category}'.")
            };
        }

        private static ThemeCategory ThemeCategoryFor(ShopItemCategory category)
        {
            return category == ShopItemCategory.PlayerTheme ? ThemeCategory.Player : ThemeCategory.World;
        }

        private static ShopCatalog Fallback(ShopVisualReferences visuals, string error)
        {
            var ball = new ShopItem(ProgressionService.DefaultPlayerThemeId, "Classic Ball", ShopItemCategory.PlayerTheme,
                0, 0, false, visuals ? visuals.Find("ball") : null, new Color32(57, 127, 160, 255), Color.white, true);
            var ring = new ShopItem(ProgressionService.DefaultWorldThemeId, "Classic Ring", ShopItemCategory.WorldTheme,
                0, 0, false, visuals ? visuals.Find("ring") : null, Color.black, Color.white, true);

            return new ShopCatalog(new List<ShopSection>
            {
                new ShopSection("Player themes", new List<ShopItem> { ball }),
                new ShopSection("World themes", new List<ShopItem> { ring })
            }, error);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new FormatException(message);
        }

        [Serializable]
        private sealed class CatalogData
        {
            public int schemaVersion = 0;
            public bool allowFreeTestCoin = false;
            public SectionData[] sections = null;
        }

        [Serializable]
        private sealed class SectionData
        {
            public string id = null;
            public string displayName = null;
            public string category = null;
            public int order = 0;
            public ItemData[] items = null;
        }

        [Serializable]
        private sealed class ItemData
        {
            public string id = null;
            public string displayName = null;
            public double priceCoins = 0;
            public double quantityPerPurchase = 0;
            public bool forSale = false;
            public int order = 0;
            public string visualId = null;
            public string tint = null;
            public string backgroundTint = null;
            [NonSerialized] public Sprite iconOverride;
        }
    }
}
