using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Progression
{
    public enum ThemeCategory
    {
        Player,
        World
    }

    public enum ProgressionResult
    {
        Success,
        InvalidRequest,
        InsufficientFunds,
        AlreadyOwned,
        NotOwned,
        OutOfStock,
        AlreadyRewarded,
        NoReward,
        SaveUnavailable,
        BalanceLimit,
        QuantityLimit,
        CatalogUnavailable
    }

    public sealed class ProgressionService
    {
        public const string DefaultPlayerThemeId = "player.classic";
        public const string DefaultWorldThemeId = "world.classic";
        public const string ShieldId = "powerup.shield";
        public const string DoubleScoreId = "powerup.double_score";

        private const string LegacySlowOrbitId = "powerup.slow_orbit";
        private const int CurrentSchemaVersion = 2;

        private readonly IProgressionStorage storage;
        private SaveData data = new SaveData();
        private int activeSlot = 1;
        private long lastIssuedRunId;
        private long lastCompletedRunId;

        public ProgressionService(IProgressionStorage storage)
        {
            this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
            Reload();
        }

        public int Coins => data.coins;
        public string EquippedPlayerThemeId => data.equippedPlayerThemeId;
        public string EquippedWorldThemeId => data.equippedWorldThemeId;
        public bool CanSave { get; private set; }

        public bool OwnsTheme(ThemeCategory category, string id)
        {
            if (!IsThemeId(category, id))
                return false;

            return category == ThemeCategory.Player
                ? id == DefaultPlayerThemeId || data.ownedPlayerThemeIds.Contains(id)
                : id == DefaultWorldThemeId || data.ownedWorldThemeIds.Contains(id);
        }

        public int GetPowerupQuantity(string id)
        {
            int index = data.consumables.FindIndex(item => item.itemId == id);
            return index < 0 ? 0 : data.consumables[index].count;
        }

        public ProgressionResult PurchaseTheme(ThemeCategory category, string id, int priceCoins)
        {
            if (!IsThemeId(category, id) || priceCoins <= 0)
                return ProgressionResult.InvalidRequest;
            if (OwnsTheme(category, id))
                return ProgressionResult.AlreadyOwned;
            if (priceCoins > Coins)
                return ProgressionResult.InsufficientFunds;

            SaveData next = data.Copy();
            next.coins -= priceCoins;
            var owned = category == ThemeCategory.Player ? next.ownedPlayerThemeIds : next.ownedWorldThemeIds;
            owned.Add(id);
            return Commit(next);
        }

        public ProgressionResult EquipTheme(ThemeCategory category, string id)
        {
            if (!IsThemeId(category, id))
                return ProgressionResult.InvalidRequest;
            if (!OwnsTheme(category, id))
                return ProgressionResult.NotOwned;

            bool isPlayerTheme = category == ThemeCategory.Player;
            if (id == (isPlayerTheme ? EquippedPlayerThemeId : EquippedWorldThemeId))
                return ProgressionResult.Success;

            SaveData next = data.Copy();
            if (isPlayerTheme)
                next.equippedPlayerThemeId = id;
            else
                next.equippedWorldThemeId = id;

            return Commit(next);
        }

        public ProgressionResult PurchasePowerup(string id, int priceCoins, int quantityPerPurchase = 1)
        {
            if (!IsKnownPowerup(id) || priceCoins <= 0 || quantityPerPurchase <= 0)
                return ProgressionResult.InvalidRequest;
            if (priceCoins > Coins)
                return ProgressionResult.InsufficientFunds;

            int quantity = GetPowerupQuantity(id);
            if (quantityPerPurchase > int.MaxValue - quantity)
                return ProgressionResult.QuantityLimit;

            SaveData next = data.Copy();
            next.coins -= priceCoins;
            SetPowerupQuantity(next.consumables, id, quantity + quantityPerPurchase);
            return Commit(next);
        }

        public ProgressionResult ConsumePowerup(string id)
        {
            if (!IsKnownPowerup(id))
                return ProgressionResult.InvalidRequest;

            int quantity = GetPowerupQuantity(id);
            if (quantity == 0)
                return ProgressionResult.OutOfStock;

            SaveData next = data.Copy();
            SetPowerupQuantity(next.consumables, id, quantity - 1);
            return Commit(next);
        }

        public long BeginRun()
        {
            return lastIssuedRunId == long.MaxValue ? 0 : ++lastIssuedRunId;
        }

        internal ProgressionResult GrantFreeTestCoin()
        {
            if (Coins == int.MaxValue)
                return ProgressionResult.BalanceLimit;

            SaveData next = data.Copy();
            next.coins += 1;
            return Commit(next);
        }

        public ProgressionResult AwardRun(long runId, int starsCollected)
        {
            if (runId <= 0 || runId > lastIssuedRunId || starsCollected < 0)
                return ProgressionResult.InvalidRequest;
            // Runs finish in order. A watermark also rejects stale payouts after a reload.
            if (runId <= lastCompletedRunId)
                return ProgressionResult.AlreadyRewarded;
            if (starsCollected == 0)
            {
                lastCompletedRunId = runId;
                return ProgressionResult.NoReward;
            }
            if (!CanSave)
                return ProgressionResult.SaveUnavailable;
            if (starsCollected > int.MaxValue - Coins)
                return ProgressionResult.BalanceLimit;

            SaveData next = data.Copy();
            next.coins += starsCollected;
            next.lastRewardedRunId = runId;
            return Commit(next);
        }

        private ProgressionResult Commit(SaveData next)
        {
            if (!CanSave || data.revision == long.MaxValue)
                return ProgressionResult.SaveUnavailable;

            int nextSlot = 1 - activeSlot;
            next.revision = data.revision + 1;
            next.schemaVersion = CurrentSchemaVersion;
            string json = JsonUtility.ToJson(next);

            try
            {
                storage.Write(nextSlot, json);
                if (storage.Read(nextSlot) == json)
                {
                    Publish(next, nextSlot);
                    return ProgressionResult.Success;
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                // A failed operation may have written a complete snapshot before reporting an error.
            }

            return Reload() == json ? ProgressionResult.Success : ProgressionResult.SaveUnavailable;
        }

        private string Reload()
        {
            CanSave = false;
            string first;
            string second;

            try
            {
                first = storage.Read(0);
                second = storage.Read(1);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return null;
            }

            if (first == null && second == null)
            {
                CanSave = true;
                return null;
            }

            SaveData firstData = Parse(first);
            SaveData secondData = Parse(second);
            bool useSecond = secondData != null && (firstData == null || secondData.revision > firstData.revision
                || (secondData.revision == firstData.revision && secondData.schemaVersion > firstData.schemaVersion));
            SaveData latest = useSecond ? secondData : firstData;
            if (latest == null || latest.schemaVersion > CurrentSchemaVersion)
                return null;

            latest.Normalize();
            Publish(latest, useSecond ? 1 : 0);
            CanSave = true;
            return useSecond ? second : first;
        }

        private void Publish(SaveData saved, int slot)
        {
            data = saved;
            activeSlot = slot;
            lastIssuedRunId = Math.Max(lastIssuedRunId, saved.lastRewardedRunId);
            lastCompletedRunId = Math.Max(lastCompletedRunId, saved.lastRewardedRunId);
        }

        private static SaveData Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.TrimStart()[0] != '{')
                return null;

            try
            {
                var header = JsonUtility.FromJson<SaveHeader>(json);
                if (header == null || header.revision < 0 || header.schemaVersion < 0)
                    return null;
                if (header.schemaVersion > CurrentSchemaVersion)
                    return new SaveData { schemaVersion = header.schemaVersion, revision = header.revision };

                return JsonUtility.FromJson<SaveData>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        internal static bool IsThemeId(ThemeCategory category, string id)
        {
            return category switch
            {
                ThemeCategory.Player => HasIdPrefix(id, "player."),
                ThemeCategory.World => HasIdPrefix(id, "world."),
                _ => false
            };
        }

        private static bool HasIdPrefix(string id, string prefix)
        {
            return id != null && id.Length > prefix.Length && id.StartsWith(prefix, StringComparison.Ordinal)
                && id.Trim() == id && !string.IsNullOrWhiteSpace(id.Substring(prefix.Length));
        }

        internal static bool IsKnownPowerup(string id)
        {
            return id == ShieldId || id == DoubleScoreId;
        }

        private static void SetPowerupQuantity(List<InventoryItem> inventory, string id, int count)
        {
            int index = inventory.FindIndex(item => item.itemId == id);
            if (count == 0)
            {
                if (index >= 0)
                    inventory.RemoveAt(index);
                return;
            }

            var entry = new InventoryItem { itemId = id, count = count };
            if (index >= 0)
                inventory[index] = entry;
            else
                inventory.Add(entry);
        }

        [Serializable]
        private sealed class SaveHeader
        {
            public int schemaVersion = 0;
            public long revision = 0;
        }

        [Serializable]
        private struct InventoryItem
        {
            public string itemId;
            public int count;
        }

        [Serializable]
        private sealed class SaveData
        {
            public int schemaVersion;
            public long revision;
            public int coins;
            public List<InventoryItem> consumables = new List<InventoryItem>();
            public List<string> ownedPlayerThemeIds = new List<string>();
            public List<string> ownedWorldThemeIds = new List<string>();
            public string equippedPlayerThemeId = DefaultPlayerThemeId;
            public string equippedWorldThemeId = DefaultWorldThemeId;
            public long lastRewardedRunId;

            public SaveData Copy()
            {
                return new SaveData
                {
                    schemaVersion = schemaVersion,
                    revision = revision,
                    coins = coins,
                    consumables = new List<InventoryItem>(consumables),
                    ownedPlayerThemeIds = new List<string>(ownedPlayerThemeIds),
                    ownedWorldThemeIds = new List<string>(ownedWorldThemeIds),
                    equippedPlayerThemeId = equippedPlayerThemeId,
                    equippedWorldThemeId = equippedWorldThemeId,
                    lastRewardedRunId = lastRewardedRunId
                };
            }

            public void Normalize()
            {
                coins = Math.Max(0, coins);
                lastRewardedRunId = Math.Max(0, lastRewardedRunId);
                ownedPlayerThemeIds = NormalizeThemes(ThemeCategory.Player, ownedPlayerThemeIds);
                ownedWorldThemeIds = NormalizeThemes(ThemeCategory.World, ownedWorldThemeIds);
                if (!ownedPlayerThemeIds.Contains(equippedPlayerThemeId))
                    equippedPlayerThemeId = DefaultPlayerThemeId;
                if (!ownedWorldThemeIds.Contains(equippedWorldThemeId))
                    equippedWorldThemeId = DefaultWorldThemeId;

                var savedInventory = consumables;
                consumables = new List<InventoryItem>();
                if (savedInventory == null)
                    return;

                int legacySlowOrbit = 0;
                foreach (var item in savedInventory)
                {
                    if (!HasIdPrefix(item.itemId, "powerup.") || item.count <= 0)
                        continue;

                    if (item.itemId == LegacySlowOrbitId)
                    {
                        legacySlowOrbit = Math.Max(legacySlowOrbit, item.count);
                        continue;
                    }

                    int existingIndex = consumables.FindIndex(saved => saved.itemId == item.itemId);
                    if (existingIndex < 0)
                        consumables.Add(item);
                    else if (item.count > consumables[existingIndex].count)
                        consumables[existingIndex] = item;
                }

                if (legacySlowOrbit > 0)
                {
                    int index = consumables.FindIndex(item => item.itemId == DoubleScoreId);
                    int existingCount = index < 0 ? 0 : consumables[index].count;
                    int migratedCount = (int)Math.Min(int.MaxValue, (long)existingCount + legacySlowOrbit);
                    SetPowerupQuantity(consumables, DoubleScoreId, migratedCount);
                }
            }

            private static List<string> NormalizeThemes(ThemeCategory category, List<string> savedIds)
            {
                var ids = new List<string>();
                if (savedIds == null)
                    return ids;

                foreach (string id in savedIds)
                {
                    if (IsThemeId(category, id) && !ids.Contains(id))
                        ids.Add(id);
                }

                return ids;
            }
        }
    }
}
