using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Progression;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ShopCatalogConfig))]
internal sealed class ShopCatalogConfigEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Export overwrites ShopCatalog.json beside this asset. Direct Sprite overrides are copied into ShopVisuals.asset so the JSON catalog uses the same icons.",
            MessageType.Info);

        if (GUILayout.Button("Overwrite ShopCatalog.json from this asset", GUILayout.Height(28)))
            Export((ShopCatalogConfig)target);
    }

    private static void Export(ShopCatalogConfig config)
    {
        try
        {
            ShopCatalog validated = ShopCatalog.LoadFromConfig(config);
            if (!validated.IsValid)
            {
                EditorUtility.DisplayDialog("Shop catalog not exported", validated.Error, "OK");
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(config);
            string folder = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(folder))
                throw new InvalidOperationException("Could not find the catalog asset folder.");

            string visualReferencesPath = $"{folder}/ShopVisuals.asset";
            var visuals = AssetDatabase.LoadAssetAtPath<ShopVisualReferences>(visualReferencesPath);
            if (!visuals)
                throw new InvalidOperationException($"Shop visual references asset is missing: {visualReferencesPath}");

            var exportData = CreateExportData(config, visuals, out var spriteOverrides);
            string jsonPath = $"{folder}/ShopCatalog.json";
            string json = JsonUtility.ToJson(exportData, true) + Environment.NewLine;

            UpdateVisualReferences(visuals, spriteOverrides);
            File.WriteAllText(jsonPath, json, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(jsonPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();

            Debug.Log($"Exported the shop catalog to {jsonPath}.", config);
            EditorUtility.DisplayDialog("Shop catalog exported", $"Overwrote:\n{jsonPath}", "OK");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, config);
            EditorUtility.DisplayDialog("Shop catalog export failed", exception.Message, "OK");
        }
    }

    private static CatalogExportData CreateExportData(ShopCatalogConfig config, ShopVisualReferences visuals,
        out Dictionary<string, Sprite> spriteOverrides)
    {
        spriteOverrides = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        var sections = new List<SectionExportData>();

        foreach (var section in config.sections)
        {
            var items = new List<ItemExportData>();
            foreach (var item in section.items)
            {
                string visualId = string.IsNullOrWhiteSpace(item.visualId)
                    ? CreateVisualId(item.id)
                    : item.visualId.Trim();

                if (item.iconOverride)
                {
                    if (spriteOverrides.TryGetValue(visualId, out var existing) && existing != item.iconOverride)
                        throw new InvalidOperationException(
                            $"Visual ID '{visualId}' is assigned to more than one Sprite. Give each Sprite its own visual ID.");

                    spriteOverrides[visualId] = item.iconOverride;
                }
                else if (!visuals.Find(visualId))
                {
                    throw new InvalidOperationException(
                        $"'{item.id}' needs a Sprite override or a valid ShopVisuals entry for visual ID '{visualId}'.");
                }

                items.Add(new ItemExportData
                {
                    id = item.id,
                    displayName = item.displayName,
                    priceCoins = item.priceCoins,
                    quantityPerPurchase = item.quantityPerPurchase,
                    forSale = item.forSale,
                    order = item.order,
                    visualId = visualId,
                    tint = ToHtmlColor(item.tint),
                    backgroundTint = ToHtmlColor(item.backgroundTint)
                });
            }

            sections.Add(new SectionExportData
            {
                id = section.id,
                displayName = section.displayName,
                category = CategoryName(section.category),
                order = section.order,
                items = items.ToArray()
            });
        }

        return new CatalogExportData
        {
            schemaVersion = config.schemaVersion,
            allowFreeTestCoin = config.allowFreeTestCoin,
            sections = sections.ToArray()
        };
    }

    private static void UpdateVisualReferences(ShopVisualReferences visuals, Dictionary<string, Sprite> overrides)
    {
        if (overrides.Count == 0)
            return;

        var serializedVisuals = new SerializedObject(visuals);
        var entries = serializedVisuals.FindProperty("entries");
        if (entries == null || !entries.isArray)
            throw new InvalidOperationException("ShopVisualReferences has no serialized entries array.");

        var indicesById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < entries.arraySize; i++)
        {
            var entry = entries.GetArrayElementAtIndex(i);
            string id = entry.FindPropertyRelative("id")?.stringValue;
            if (string.IsNullOrWhiteSpace(id))
                continue;

            if (!indicesById.TryAdd(id, i))
                throw new InvalidOperationException($"ShopVisuals contains duplicate visual ID '{id}'.");
        }

        bool changed = false;
        foreach (var pair in overrides)
        {
            if (indicesById.TryGetValue(pair.Key, out int index))
            {
                var sprite = entries.GetArrayElementAtIndex(index).FindPropertyRelative("sprite");
                if (sprite.objectReferenceValue != pair.Value)
                {
                    sprite.objectReferenceValue = pair.Value;
                    changed = true;
                }

                continue;
            }

            int newIndex = entries.arraySize;
            entries.InsertArrayElementAtIndex(newIndex);
            var newEntry = entries.GetArrayElementAtIndex(newIndex);
            newEntry.FindPropertyRelative("id").stringValue = pair.Key;
            newEntry.FindPropertyRelative("sprite").objectReferenceValue = pair.Value;
            indicesById.Add(pair.Key, newIndex);
            changed = true;
        }

        if (!changed)
            return;

        serializedVisuals.ApplyModifiedProperties();
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
    }

    private static string CategoryName(ShopItemCategory category)
    {
        return category switch
        {
            ShopItemCategory.Powerup => "powerup",
            ShopItemCategory.PlayerTheme => "player_theme",
            ShopItemCategory.WorldTheme => "world_theme",
            _ => throw new InvalidOperationException($"Unknown catalog category '{category}'.")
        };
    }

    private static string ToHtmlColor(Color color)
    {
        return "#" + ColorUtility.ToHtmlStringRGB(color);
    }

    private static string CreateVisualId(string itemId)
    {
        char[] chars = itemId.ToLowerInvariant()
            .Select(character => char.IsLetterOrDigit(character) ? character : '_')
            .ToArray();
        return "catalog_" + new string(chars);
    }

    [Serializable]
    private sealed class CatalogExportData
    {
        public int schemaVersion;
        public bool allowFreeTestCoin;
        public SectionExportData[] sections;
    }

    [Serializable]
    private sealed class SectionExportData
    {
        public string id;
        public string displayName;
        public string category;
        public int order;
        public ItemExportData[] items;
    }

    [Serializable]
    private sealed class ItemExportData
    {
        public string id;
        public string displayName;
        public int priceCoins;
        public int quantityPerPurchase;
        public bool forSale;
        public int order;
        public string visualId;
        public string tint;
        public string backgroundTint;
    }
}
