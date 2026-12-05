using System;
using UnityEngine;

namespace Progression
{
    /// <summary>
    /// Unity-authored shop catalog. Place this asset in a Resources folder so it is
    /// available in player builds as well as in the Editor.
    /// </summary>
    [CreateAssetMenu(menuName = "Progression/Shop Catalog", fileName = "ShopCatalogConfig")]
    public sealed class ShopCatalogConfig : ScriptableObject
    {
        [Min(1)] public int schemaVersion = 1;
        public bool allowFreeTestCoin = true;
        [Tooltip("When enabled, ShopCatalog.json is used instead of the fields below.")]
        public bool useJsonCatalog;
        public ShopCatalogSectionConfig[] sections = Array.Empty<ShopCatalogSectionConfig>();
    }

    [Serializable]
    public sealed class ShopCatalogSectionConfig
    {
        [Tooltip("Stable section key. Keep it unchanged when reordering sections.")]
        public string id;
        public string displayName;
        public ShopItemCategory category;
        public int order;
        public ShopCatalogItemConfig[] items = Array.Empty<ShopCatalogItemConfig>();
    }

    [Serializable]
    public sealed class ShopCatalogItemConfig
    {
        [Tooltip("Stable save/catalog key. Keep it unchanged after release.")]
        public string id;
        public string displayName;
        [Min(0)] public int priceCoins;
        [Min(0)] public int quantityPerPurchase;
        public bool forSale = true;
        public int order;
        [Tooltip("Fallback icon key from ShopVisualReferences. A Sprite override takes priority.")]
        public string visualId;
        public Sprite iconOverride;
        [Tooltip("Theme tint. Alpha is ignored so catalog colors remain opaque.")]
        public Color tint = Color.white;
        [Tooltip("World theme background color. Alpha is ignored.")]
        public Color backgroundTint = Color.white;
    }
}
