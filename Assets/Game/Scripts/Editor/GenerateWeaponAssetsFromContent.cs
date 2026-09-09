#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Rebuilds WeaponItems.csv + SyntyWeaponItemData + world prefabs from
/// Assets/Game/Content/Weapons/{Category}/{Name+Grade}/.
/// Grade suffix +1…+4 = 粗制…上古. Category folder is authoritative.
/// </summary>
public static class GenerateWeaponAssetsFromContent
{
    const string ContentWeaponsRoot = "Assets/Game/Content/Weapons";
    const string ItemsCsvPath = "Assets/Game/Resources_moved/Config/WeaponItems.csv";
    const string ItemsFolder = "Assets/Game/Data/Weapons/Items";
    const string WorldFolder = "Assets/Game/Prefabs/Weapons/World";

    [MenuItem("Game/Weapon/From Content/1. Generate WeaponItems.csv")]
    public static void GenerateCsvFromContent()
    {
        var rows = ScanContentRows();
        WriteItemsCsv(rows);
        AssetDatabase.Refresh();
        var msg = $"Generated {rows.Count} rows from {ContentWeaponsRoot}\n→ {ItemsCsvPath}";
        Debug.Log("[GenerateWeaponAssetsFromContent] " + msg);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Weapon Items (Content)", msg, "OK");
    }

    [MenuItem("Game/Weapon/From Content/2. Generate ItemData + World Prefabs")]
    public static void GenerateAssetsFromCsv()
    {
        if (!File.Exists(Abs(ItemsCsvPath)))
            GenerateCsvFromContent();

        var rows = LoadItemRowsFromCsv();
        if (rows.Count == 0)
        {
            EditorUtility.DisplayDialog("Weapon Items", "No rows in WeaponItems.csv", "OK");
            return;
        }

        // Clear old category folders so obsolete Hero/Kingdom-only set does not linger.
        if (AssetDatabase.IsValidFolder(ItemsFolder))
        {
            var keepCsvNote = false;
            foreach (var guid in AssetDatabase.FindAssets("t:SyntyWeaponItemData", new[] { ItemsFolder }))
            {
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
            }
        }

        EnsureFolder(ItemsFolder);
        EnsureFolder(WorldFolder);

        var createdItems = 0;
        var createdWorld = 0;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            EditorUtility.DisplayProgressBar("Generate Weapons From Content", row.name, i / (float)rows.Count);

            var item = CreateOrUpdateItemAsset(row);
            if (item)
                createdItems++;
            if (CreateOrUpdateWorldPrefab(row, item))
                createdWorld++;
        }

        EditorUtility.ClearProgressBar();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var msg = $"ItemData: {createdItems}\nWorld prefabs: {createdWorld}\n(attack/defense etc. left 0 for later faction pass)";
        Debug.Log("[GenerateWeaponAssetsFromContent] " + msg);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Weapon Assets (Content)", msg, "OK");
    }

    [MenuItem("Game/Weapon/From Content/Generate All")]
    public static void GenerateAll()
    {
        GenerateCsvFromContent();
        GenerateAssetsFromCsv();
    }

    public static void GenerateAllFromCommandLine()
    {
        GenerateAll();
        Debug.Log("[GenerateWeaponAssetsFromContent] Done.");
    }

    public static List<WeaponItemRow> ScanContentRows()
    {
        var rows = new List<WeaponItemRow>();
        var absRoot = Abs(ContentWeaponsRoot);
        if (!Directory.Exists(absRoot))
        {
            Debug.LogError($"[GenerateWeaponAssetsFromContent] Missing {ContentWeaponsRoot}");
            return rows;
        }

        foreach (var typeDir in Directory.GetDirectories(absRoot))
        {
            var typeName = Path.GetFileName(typeDir);
            if (!TryParseContentCategory(typeName, out var category))
            {
                Debug.LogWarning($"[GenerateWeaponAssetsFromContent] Skip unknown type folder: {typeName}");
                continue;
            }

            foreach (var entryDir in Directory.GetDirectories(typeDir))
            {
                var folderName = Path.GetFileName(entryDir);
                if (!WeaponGradeUtil.TryParseSuffix(folderName, out var grade, out var baseName))
                {
                    grade = WeaponGrade.Common;
                    baseName = folderName;
                    Debug.LogWarning($"[GenerateWeaponAssetsFromContent] No +1..+4 suffix, default Common: {typeName}/{folderName}");
                }

                var prefabPath = FindEntryPrefab(entryDir);
                if (string.IsNullOrEmpty(prefabPath))
                {
                    Debug.LogWarning($"[GenerateWeaponAssetsFromContent] No prefab in {typeName}/{folderName}");
                    continue;
                }

                var pack = WeaponClassifier.DetectPackFromName(baseName);
                var prefabFile = Path.GetFileNameWithoutExtension(prefabPath);
                var stem = SanitizeStem($"{pack}_{prefabFile}");
                // Disambiguate duplicate stems (e.g. two Mistage pistols).
                var uniqueStem = stem;
                var suffix = 2;
                while (rows.Exists(r =>
                    string.Equals(
                        Path.GetFileNameWithoutExtension(r.worldPrefab).Replace("_World", string.Empty),
                        uniqueStem,
                        StringComparison.OrdinalIgnoreCase)))
                {
                    uniqueStem = $"{stem}_{suffix}";
                    suffix++;
                }

                stem = uniqueStem;
                var grid = WeaponClassifier.GetGridSize(category);
                var length = MeasurePrefabLength(prefabPath);
                var engage = length > 0.05f ? Mathf.Clamp(0.85f + length * 0.85f, 1.1f, 3.8f) : 0f;

                rows.Add(new WeaponItemRow
                {
                    name = baseName,
                    pack = pack.ToString(),
                    category = category.ToString(),
                    grade = (int)grade,
                    proficiencyType = WeaponClassifier.GetProficiencyType(category).ToString(),
                    proficiencyOverride = 0,
                    syntyPrefab = prefabPath,
                    icon = stem + ".png",
                    worldPrefab = $"{WorldFolder}/{stem}_World.prefab",
                    gridW = grid.x,
                    gridH = grid.y,
                    itemType = "Weapon",
                    weight = WeaponClassifier.GetDefaultWeight(category),
                    price = 0f,
                    renderVertical = WeaponClassifier.UsesVerticalIconRender(category) ? 1 : 0,
                    description = string.Empty,
                    attack = 0f,
                    defense = 0f,
                    armorPenetration = 0f,
                    cutChance = 0f,
                    bluntChance = 0f,
                    weaponLength = length,
                    meleeEngageRange = engage,
                    specialAffixId = string.Empty,
                    specialAffixName = string.Empty,
                    specialAffixDescription = string.Empty,
                });
            }
        }

        rows = rows
            .OrderBy(r => r.category, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.grade)
            .ThenBy(r => r.name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < rows.Count; i++)
            rows[i].id = 10001 + i;

        return rows;
    }

    static bool TryParseContentCategory(string folder, out WeaponCategory category)
    {
        category = WeaponCategory.Sword;
        if (string.Equals(folder, "Wushu", StringComparison.OrdinalIgnoreCase))
        {
            category = WeaponCategory.Martial;
            return true;
        }

        return WeaponClassifier.TryParseCategory(folder, out category)
            || Enum.TryParse(folder, true, out category);
    }

    static string FindEntryPrefab(string absEntryDir)
    {
        // Prefer original Synty path from _SourcePaths.txt
        var note = Path.Combine(absEntryDir, "_SourcePaths.txt");
        if (File.Exists(note))
        {
            foreach (var line in File.ReadAllLines(note))
            {
                var t = line.Trim();
                if (!t.StartsWith("A:", StringComparison.OrdinalIgnoreCase))
                    continue;
                var raw = t.Substring(2).Trim().Replace('\\', '/');
                while (raw.StartsWith("Assets/Assets/", StringComparison.OrdinalIgnoreCase))
                    raw = "Assets/" + raw.Substring("Assets/Assets/".Length);
                if (!raw.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (File.Exists(Abs(raw)))
                    return raw;
            }
        }

        // Fallback: prefab copy inside the catalog folder
        var files = Directory.GetFiles(absEntryDir, "*.prefab", SearchOption.TopDirectoryOnly);
        if (files.Length == 0)
            files = Directory.GetFiles(absEntryDir, "*.prefab", SearchOption.AllDirectories);
        if (files.Length == 0)
            return null;

        var full = files[0].Replace('\\', '/');
        var marker = "/Assets/";
        var idx = full.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
            return null;
        return full.Substring(idx + 1); // Assets/...
    }

    static float MeasurePrefabLength(string assetPath)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (!go)
            return 0f;

        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
            return 0f;

        var bounds = renderers[0].bounds;
        for (var i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
    }

    static void WriteItemsCsv(List<WeaponItemRow> rows)
    {
        EnsureFolder(Path.GetDirectoryName(ItemsCsvPath)?.Replace('\\', '/'));
        var b = new StringBuilder();
        b.AppendLine(
            "id,name,pack,category,grade,proficiencyType,proficiencyOverride,syntyPrefab,icon,worldPrefab," +
            "gridW,gridH,itemType,weight,price,renderVertical,description," +
            "attack,defense,armorPenetration,cutChance,bluntChance,weaponLength,meleeEngageRange," +
            "specialAffixId,specialAffixName,specialAffixDescription");

        foreach (var row in rows)
        {
            b.Append(row.id).Append(',')
                .Append(Escape(row.name)).Append(',')
                .Append(Escape(row.pack)).Append(',')
                .Append(Escape(row.category)).Append(',')
                .Append(row.grade).Append(',')
                .Append(Escape(row.proficiencyType)).Append(',')
                .Append(row.proficiencyOverride).Append(',')
                .Append(Escape(row.syntyPrefab)).Append(',')
                .Append(Escape(row.icon)).Append(',')
                .Append(Escape(row.worldPrefab)).Append(',')
                .Append(row.gridW).Append(',')
                .Append(row.gridH).Append(',')
                .Append(Escape(row.itemType)).Append(',')
                .Append(F(row.weight)).Append(',')
                .Append(F(row.price)).Append(',')
                .Append(row.renderVertical).Append(',')
                .Append(Escape(row.description)).Append(',')
                .Append(F(row.attack)).Append(',')
                .Append(F(row.defense)).Append(',')
                .Append(F(row.armorPenetration)).Append(',')
                .Append(F(row.cutChance)).Append(',')
                .Append(F(row.bluntChance)).Append(',')
                .Append(F(row.weaponLength)).Append(',')
                .Append(F(row.meleeEngageRange)).Append(',')
                .Append(Escape(row.specialAffixId)).Append(',')
                .Append(Escape(row.specialAffixName)).Append(',')
                .Append(Escape(row.specialAffixDescription))
                .AppendLine();
        }

        File.WriteAllText(Abs(ItemsCsvPath), b.ToString(), Encoding.UTF8);
    }

    static List<WeaponItemRow> LoadItemRowsFromCsv()
    {
        var table = new ConfigTable<WeaponItemRow>();
        table.LoadText(File.ReadAllText(Abs(ItemsCsvPath)));
        return table.GetListInfo();
    }

    static SyntyWeaponItemData CreateOrUpdateItemAsset(WeaponItemRow row)
    {
        var stem = Path.GetFileNameWithoutExtension(row.GetWorldPrefabAssetPath()).Replace("_World", string.Empty);
        var category = row.GetCategory();
        var categoryFolder = $"{ItemsFolder}/{category}";
        EnsureFolder(categoryFolder);
        var assetPath = $"{categoryFolder}/{stem}.asset";

        var item = AssetDatabase.LoadAssetAtPath<SyntyWeaponItemData>(assetPath);
        if (!item)
        {
            item = ScriptableObject.CreateInstance<SyntyWeaponItemData>();
            AssetDatabase.CreateAsset(item, assetPath);
        }

        item.ApplyFromRow(row);
        item.syntySourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(row.GetSyntyPrefabAssetPath());
        if (row.meleeEngageRange > 0.01f)
            item.meleeEngageRangeOverride = row.meleeEngageRange;

        EditorUtility.SetDirty(item);
        return item;
    }

    static bool CreateOrUpdateWorldPrefab(WeaponItemRow row, SyntyWeaponItemData itemAsset)
    {
        var prefabPath = row.GetWorldPrefabAssetPath();
        if (string.IsNullOrEmpty(prefabPath))
            return false;

        var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(row.GetSyntyPrefabAssetPath());
        if (!sourcePrefab)
        {
            Debug.LogWarning($"[GenerateWeaponAssetsFromContent] Missing source: {row.syntyPrefab}");
            return false;
        }

        EnsureFolder(Path.GetDirectoryName(prefabPath)?.Replace('\\', '/'));

        var pickupRoot = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
        try
        {
            var visualRoot = new GameObject("VisualRoot");
            visualRoot.transform.SetParent(pickupRoot.transform, false);

            var weaponInstance = UnityEngine.Object.Instantiate(sourcePrefab, visualRoot.transform);
            weaponInstance.name = sourcePrefab.name;
            WeaponWorldLayout.Apply(weaponInstance, row.GetCategory());

            var pickup = pickupRoot.AddComponent<WeaponWorldPickup>();
            if (itemAsset)
                pickup.BindItemData(itemAsset);

            EquipmentVisualBounds.CenterVisualAtParentOrigin(visualRoot.transform);
            EquipmentVisualBounds.FitBoxColliderToVisual(pickupRoot, visualRoot);
            EquipmentVisualBounds.EnsurePickupTriggerCollider(pickupRoot, 2f);
            EquipmentVisualBounds.EnsurePickupRigidbody(pickupRoot);

            var saved = SavePrefab(pickupRoot, prefabPath);
            if (itemAsset && saved)
            {
                itemAsset.worldPickupPrefab = saved;
                EditorUtility.SetDirty(itemAsset);
            }

            return saved != null;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pickupRoot);
        }
    }

    static GameObject SavePrefab(GameObject root, string path)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path))
            PrefabUtility.SaveAsPrefabAsset(root, path);
        else
            PrefabUtility.SaveAsPrefabAsset(root, path);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    static string SanitizeStem(string stem)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            stem = stem.Replace(c, '_');
        return stem.Replace(' ', '_').Replace('+', '_').ToLowerInvariant();
    }

    static string Escape(string value)
    {
        value ??= string.Empty;
        if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }

    static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    static void EnsureFolder(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath) || AssetDatabase.IsValidFolder(assetPath))
            return;
        var parts = assetPath.Replace('\\', '/').Split('/');
        var cur = parts[0];
        for (var i = 1; i < parts.Length; i++)
        {
            var next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }

    static string Abs(string assetPath)
    {
        assetPath = assetPath.Replace('\\', '/');
        if (assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), assetPath));
        return Path.GetFullPath(assetPath);
    }
}
#endif
