#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Full-project browsable catalog under Assets/Game/Content.
/// Scans ALL Synty packs + Daniel Mistage Armory + Game equipment sets.
/// Copies only — does not move Synty sources. Preserves Content/武器等级 on rebuild.
/// Trigger: Game/Content/Rebuild Catalog (Full Project), CLI, or Temp/RequestContentCatalogRebuild flag.
/// </summary>
public static class BuildGameContentCatalog
{
    const string ContentRoot = "Assets/Game/Content";
    const string WeaponsRoot = ContentRoot + "/Weapons";
    const string EquipmentRoot = ContentRoot + "/Equipment";
    const string ItemsRoot = ContentRoot + "/Items";
    const string WeaponTiersRoot = ContentRoot + "/武器等级";
    const string AutoRebuildFlag = "Temp/RequestContentCatalogRebuild";

    const string EquipDataRoot = "Assets/Game/Data/Equipment/Items";
    const string EquipWorldRoot = "Assets/Game/Prefabs/Equipment/World";
    const string EquipMeshRoot = "Assets/Game/Art/Meshes/Equipment/World";
    const string EquipSetsCsv = "Assets/Game/Resources_moved/Config/EquipmentSets.csv";
    const string HeroPartsStatic =
        "Assets/Synty/PolygonFantasyHeroCharacters/Prefabs/Characters_ModularParts_Static";

    [InitializeOnLoadMethod]
    static void AutoRebuildIfRequested()
    {
        var flagAbs = Path.GetFullPath(AutoRebuildFlag);
        if (!File.Exists(flagAbs))
            return;

        try { File.Delete(flagAbs); }
        catch { /* ignore */ }

        EditorApplication.delayCall += () =>
        {
            try
            {
                var report = Rebuild();
                Debug.Log("[BuildGameContentCatalog] Auto rebuild done:\n" + report);
                File.WriteAllText(Path.GetFullPath("Temp/ContentCatalogRebuildResult.txt"), report);
            }
            catch (Exception ex)
            {
                Debug.LogError("[BuildGameContentCatalog] Auto rebuild failed: " + ex);
                File.WriteAllText(Path.GetFullPath("Temp/ContentCatalogRebuildResult.txt"), "FAIL: " + ex);
            }
        };
    }

    static readonly string[] WeaponScanRoots =
    {
        "Assets/Synty/PolygonFantasyHeroCharacters/Prefabs/Weapons",
        "Assets/Synty/PolygonFantasyKingdom/Prefabs/Weapons",
        "Assets/Synty/PolygonDungeon/Prefabs/Weapons",
        "Assets/Synty/PolygonDarkFantasy/Prefabs/Weapons",
        "Assets/Synty/PolygonGoblinWarCamp/Prefabs/Weapons",
        "Assets/Synty/PolygonVikings/Prefabs/Weapons",
        "Assets/Synty/PolygonGeneric/Prefabs/Weapons",
        "Assets/Synty/Daniel Mistage/Stylized Fantasy Armory/Prefabs/Weapons and Shields",
        "Assets/Synty/Daniel Mistage/Stylized Fantasy Armory/Prefabs/Extra Content",
        "Assets/Synty/PurePoly/Free Fantasy RPG Weapons/Prefabs",
    };

    static readonly (string label, string path)[] EquipAttachRoots =
    {
        ("DarkFantasy_Attachments", "Assets/Synty/PolygonDarkFantasy/Prefabs/Characters/Attachments"),
        ("Goblin_Attachments", "Assets/Synty/PolygonGoblinWarCamp/Prefabs/Characters/Chr_Attach"),
        ("Kingdom_Attachments", "Assets/Synty/PolygonFantasyKingdom/Prefabs/Characters/Attachments"),
        ("Kingdom_WeaponModular", "Assets/Synty/PolygonFantasyKingdom/Prefabs/Weapons/Modular"),
        ("Mistage_Attachments", "Assets/Synty/Daniel Mistage/Stylized Fantasy Armory/Prefabs/Extra Content"),
    };

    static readonly string[] ItemScanRoots =
    {
        "Assets/Synty/PolygonDungeon/Prefabs/Items",
        "Assets/Synty/PolygonFantasyKingdom/Prefabs/Items",
        "Assets/Synty/PolygonGeneric/Prefabs/Props",
        "Assets/Synty/PolygonDarkFantasy/Prefabs/Props",
        "Assets/Synty/PolygonGoblinWarCamp/Prefabs/Props",
        "Assets/Synty/PolygonVikings/Prefabs/Props",
        "Assets/Synty/PolygonDungeon/Prefabs/Props",
        "Assets/Synty/Daniel Mistage/Stylized Fantasy Armory/Prefabs/Decorative Props",
        "Assets/Synty/Daniel Mistage/Stylized Fantasy Armory/Prefabs/Extra Content",
        "Assets/Synty/PurePoly/Free Fantasy RPG Weapons/Prefabs",
    };

    static readonly string[] WeaponTypeFolders =
    {
        "Sword", "GreatSword", "Hammer", "GreatHammer", "Axe", "GreatAxe",
        "Spear", "Staff", "Shield", "Bow", "Crossbow", "LongGun", "ShortGun", "Misc"
    };

    [MenuItem("Game/Content/Rebuild Catalog (Full Project)")]
    public static void RebuildFromMenu()
    {
        var report = Rebuild();
        EditorUtility.DisplayDialog("Content Catalog", report, "OK");
    }

    public static void RebuildFromCommandLine()
    {
        Debug.Log("[BuildGameContentCatalog]\n" + Rebuild());
    }

    public static string Rebuild()
    {
        try
        {
            AssetDatabase.StartAssetEditing();
            EnsureCleanRoot();

            var w = BuildAllWeapons();
            var e = BuildAllEquipment();
            var i = BuildAllItems();
            WriteIndex(w, e, i);

            return $"Weapons: {w.entries} (types used: {w.folders})\n" +
                   $"Equipment: {e.entries} pieces / {e.folders} group folders\n" +
                   $"Items: {i.entries} across {i.folders} types\n" +
                   $"See {ContentRoot}/_CatalogIndex.txt";
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }

    struct BuildStats
    {
        public int folders;
        public int entries;
    }

    static void EnsureCleanRoot()
    {
        // Wipe catalog trees but keep 武器等级 (user-organized tiers).
        DeleteAssetFolderIfExists(WeaponsRoot);
        DeleteAssetFolderIfExists(EquipmentRoot);
        DeleteAssetFolderIfExists(ItemsRoot);
        var index = ContentRoot + "/_CatalogIndex.txt";
        if (File.Exists(Abs(index)))
            AssetDatabase.DeleteAsset(index);

        EnsureFolder(ContentRoot);
        EnsureFolder(WeaponsRoot);
        EnsureFolder(EquipmentRoot);
        EnsureFolder(ItemsRoot);
        foreach (var t in WeaponTypeFolders)
            EnsureFolder($"{WeaponsRoot}/{t}");
        foreach (var t in new[] { "Potions", "Books", "Food", "Valuables" })
            EnsureFolder($"{ItemsRoot}/{t}");
    }

    static void DeleteAssetFolderIfExists(string assetPath)
    {
        if (AssetDatabase.IsValidFolder(assetPath))
            AssetDatabase.DeleteAsset(assetPath);
    }

    // -------------------------------------------------------------------------
    // Weapons — every Synty Prefabs/Weapons tree
    // -------------------------------------------------------------------------
    static BuildStats BuildAllWeapons()
    {
        var stats = new BuildStats();
        var typeUsed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in WeaponScanRoots)
        {
            if (!Directory.Exists(Abs(root)))
                continue;

            var pack = DetectPack(root);
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { root });
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                var name = Path.GetFileNameWithoutExtension(path);
                if (!ShouldIncludeWeapon(path, name))
                    continue;

                var type = ClassifyWeaponName(name, pack);
                typeUsed.Add(type);

                var folderName = $"{pack}_{SanitizeFolder(name)}";
                var destDir = $"{WeaponsRoot}/{type}/{folderName}";
                EnsureFolder(destDir);

                CopyAssetIfExists(path, $"{destDir}/{Path.GetFileName(path)}");
                CopyMeshDependencies(path, destDir);

                // Pair Game-side SO / world prefab when present (Hero/Kingdom generated names).
                TryCopyGameWeaponSideFiles(pack, name, destDir);

                WriteSourceNote(destDir, path, null, null);
                stats.entries++;
            }
        }

        stats.folders = typeUsed.Count;
        return stats;
    }

    static void TryCopyGameWeaponSideFiles(string pack, string prefabStem, string destDir)
    {
        // Generated stems look like: kingdom_sm_wep_sword_01 / hero_sm_wep_dagger_01
        var stemGuess = $"{pack.ToLowerInvariant()}_{prefabStem.ToLowerInvariant()}";
        var alt = prefabStem.StartsWith("SM_", StringComparison.OrdinalIgnoreCase)
            ? $"{pack.ToLowerInvariant()}_{ToSnake(prefabStem)}"
            : stemGuess;

        foreach (var stem in new[] { alt, stemGuess })
        {
            foreach (var cat in WeaponTypeFolders)
            {
                var asset = $"Assets/Game/Data/Weapons/Items/{cat}/{stem}.asset";
                var backupAsset = $"Assets/Game/Data/Weapons/Items/_Backup/{cat}/{stem}.asset";
                if (!File.Exists(Abs(asset)))
                    asset = backupAsset;
                // Flat backup layout
                if (!File.Exists(Abs(asset)))
                    asset = $"Assets/Game/Data/Weapons/Items/_Backup/{stem}.asset";

                if (CopyAssetIfExists(asset, $"{destDir}/{stem}.asset"))
                    break;
            }

            var world = $"Assets/Game/Prefabs/Weapons/World/{stem}_World.prefab";
            if (!File.Exists(Abs(world)))
                world = $"Assets/Game/Prefabs/Weapons/World/_Backup/{stem}_World.prefab";
            CopyAssetIfExists(world, $"{destDir}/{stem}_World.prefab");
        }
    }

    static string ToSnake(string smName)
    {
        // SM_Wep_Sword_01 -> sm_wep_sword_01
        return smName.Replace('-', '_').ToLowerInvariant();
    }

    static bool ShouldIncludeWeapon(string assetPath, string prefabName)
    {
        var p = assetPath.Replace('\\', '/');
        if (p.IndexOf("/Modular/", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Cover", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Arrow", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Quiver", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Banner", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Sheath", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Sheathe", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Trigger", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("_Prop", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.EndsWith(" Prop", StringComparison.OrdinalIgnoreCase))
            return false;

        // Synty SM_ weapons
        if (prefabName.StartsWith("SM_Wep_", StringComparison.OrdinalIgnoreCase)
            || prefabName.StartsWith("SM_Gen_Wep_", StringComparison.OrdinalIgnoreCase)
            || prefabName.StartsWith("SM_Prop_Bow_", StringComparison.OrdinalIgnoreCase))
            return true;

        // Daniel Mistage / Stylized Fantasy Armory
        if (p.IndexOf("Daniel Mistage", StringComparison.OrdinalIgnoreCase) >= 0)
            return IsMistageWeapon(p, prefabName);

        // PurePoly Free Fantasy RPG Weapons
        if (p.IndexOf("PurePoly", StringComparison.OrdinalIgnoreCase) >= 0)
            return IsPurePolyWeapon(prefabName);

        return false;
    }

    static bool IsPurePolyWeapon(string prefabName)
    {
        // Skip ammo / containers / pure items (those go to Items scan)
        if (prefabName.IndexOf("Arrow", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Quiver", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Potion", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Spellbook", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;
        if (prefabName.IndexOf("Key", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;

        return prefabName.StartsWith("PP_", StringComparison.OrdinalIgnoreCase);
    }

    static bool IsMistageWeapon(string assetPath, string prefabName)
    {
        // Full weapons folder (arrows already excluded above)
        if (assetPath.IndexOf("/Weapons and Shields/", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;

        // Extra Content: only clear weapon/tool prefabs
        if (assetPath.IndexOf("/Extra Content/", StringComparison.OrdinalIgnoreCase) < 0)
            return false;

        return prefabName.IndexOf("Axe", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Sword", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Longsword", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Katana", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Hammer", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Mallet", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Lance", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Spear", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Staff", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Bow", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Pistol", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Shotgun", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Pickaxe", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Knife", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Hoe", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static string ClassifyWeaponName(string name, string pack)
    {
        if (name.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Shield";
        if (name.IndexOf("Crossbow", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Crossbow";
        if (name.IndexOf("Bow", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Bow";
        if (name.IndexOf("Elephant_Gun_02", StringComparison.OrdinalIgnoreCase) >= 0)
            return "ShortGun";
        if (name.IndexOf("Pistol", StringComparison.OrdinalIgnoreCase) >= 0)
            return "ShortGun";
        if (name.IndexOf("Shotgun", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Elephant_Gun_01", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Gun", StringComparison.OrdinalIgnoreCase) >= 0)
            return "LongGun";

        if (name.IndexOf("Staff", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Sceptre", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Scepter", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Wand", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Staff";

        if (name.IndexOf("Spear", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Joust", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Lance", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Halberd", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Polearm", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Pitchfork", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Scythe", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Spear";

        if (name.IndexOf("Broadsword", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Sword_Large", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Sword_Two", StringComparison.OrdinalIgnoreCase) >= 0
            || (name.IndexOf("Sword", StringComparison.OrdinalIgnoreCase) >= 0
                && (name.IndexOf("Two_Handed", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Two-Handed", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Large", StringComparison.OrdinalIgnoreCase) >= 0))
            || name.IndexOf("DoubleSword", StringComparison.OrdinalIgnoreCase) >= 0)
            return "GreatSword";

        if (name.IndexOf("HammerLong", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("War_Hammer", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("HammerLarge", StringComparison.OrdinalIgnoreCase) >= 0
            || (name.IndexOf("Large", StringComparison.OrdinalIgnoreCase) >= 0
                && name.IndexOf("Hammer", StringComparison.OrdinalIgnoreCase) >= 0)
            || name.IndexOf("Ball_Hammer", StringComparison.OrdinalIgnoreCase) >= 0)
            return "GreatHammer";

        if (name.IndexOf("Hammer", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Mace", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Mallet", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Club", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            // Kingdom convention: hammers often two-hand; Hero one-hand.
            if (pack == "Kingdom")
                return "GreatHammer";
            return "Hammer";
        }

        if (name.IndexOf("LargeAxe", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Axe_Large", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Axe_Two", StringComparison.OrdinalIgnoreCase) >= 0
            || (name.IndexOf("Axe", StringComparison.OrdinalIgnoreCase) >= 0
                && (name.IndexOf("Two_Handed", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Two-Handed", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Large", StringComparison.OrdinalIgnoreCase) >= 0)))
            return "GreatAxe";

        if (name.IndexOf("Axe", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("PickAxe", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Pickaxe", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Sickle", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            if (pack == "Kingdom")
                return "GreatAxe";
            return "Axe";
        }

        if (name.IndexOf("Dagger", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Knife", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Cleaver", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Cutlass", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Katana", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Longsword", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Sword", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Rapier", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("BrokenSword", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Sword";

        // Tools / oddities
        if (name.IndexOf("Bomb", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Dynamite", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Chakram", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Fist", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Torch", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Shovel", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Spade", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Saw", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Tongs", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Horn", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Bone", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Spike", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Hoe", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Cross_", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Misc";

        return "Misc";
    }

    // -------------------------------------------------------------------------
    // Equipment — Fantasy Hero sets + parts + other pack attachments
    // -------------------------------------------------------------------------
    static BuildStats BuildAllEquipment()
    {
        var stats = new BuildStats();
        stats.entries += BuildFantasyHeroSets(ref stats);
        stats.entries += BuildFantasyHeroParts(ref stats);
        stats.entries += BuildPackAttachments(ref stats);
        return stats;
    }

    static int BuildFantasyHeroSets(ref BuildStats stats)
    {
        var setNames = LoadSetNames();
        var bySet = new Dictionary<int, List<string>>();
        var guids = AssetDatabase.FindAssets("t:SyntyEquipmentItemData", new[] { EquipDataRoot });
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var data = AssetDatabase.LoadAssetAtPath<SyntyEquipmentItemData>(path);
            if (!data)
                continue;
            if (!bySet.TryGetValue(data.setId, out var list))
            {
                list = new List<string>();
                bySet[data.setId] = list;
            }

            list.Add(path);
        }

        var setsRoot = $"{EquipmentRoot}/FantasyHero_Sets";
        EnsureFolder(setsRoot);
        var count = 0;

        foreach (var kv in bySet.OrderBy(k => k.Key))
        {
            var setId = kv.Key;
            var setLabel = setNames.TryGetValue(setId, out var n) && !string.IsNullOrWhiteSpace(n)
                ? SanitizeFolder(n)
                : $"Preset_{setId}";
            var setFolder = $"{setsRoot}/set_{setId:D3}_{setLabel}";
            EnsureFolder(setFolder);
            stats.folders++;

            foreach (var assetPath in kv.Value.OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var stem = Path.GetFileNameWithoutExtension(assetPath);
                var pieceDir = $"{setFolder}/{stem}";
                EnsureFolder(pieceDir);
                CopyAssetIfExists(assetPath, $"{pieceDir}/{stem}.asset");
                CopyAssetIfExists($"{EquipWorldRoot}/{stem}_World.prefab", $"{pieceDir}/{stem}_World.prefab");

                var meshFolder = $"{EquipMeshRoot}/{stem}";
                if (AssetDatabase.IsValidFolder(meshFolder))
                {
                    var meshDest = $"{pieceDir}/Meshes";
                    EnsureFolder(meshDest);
                    foreach (var mg in AssetDatabase.FindAssets(string.Empty, new[] { meshFolder }))
                    {
                        var mp = AssetDatabase.GUIDToAssetPath(mg);
                        if (AssetDatabase.IsValidFolder(mp))
                            continue;
                        CopyAssetIfExists(mp, $"{meshDest}/{Path.GetFileName(mp)}");
                    }
                }

                var data = AssetDatabase.LoadAssetAtPath<SyntyEquipmentItemData>(assetPath);
                WriteSourceNote(pieceDir, data ? data.parts : null, assetPath, null);
                count++;
            }
        }

        return count;
    }

    static int BuildFantasyHeroParts(ref BuildStats stats)
    {
        if (!Directory.Exists(Abs(HeroPartsStatic)))
            return 0;

        var partsRoot = $"{EquipmentRoot}/FantasyHero_Parts";
        EnsureFolder(partsRoot);
        var count = 0;
        var guids = AssetDatabase.FindAssets("t:Prefab", new[] { HeroPartsStatic });
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
            var name = Path.GetFileNameWithoutExtension(path);
            if (!name.StartsWith("Chr_", StringComparison.OrdinalIgnoreCase))
                continue;

            var slot = ClassifyHeroPartSlot(name);
            var destDir = $"{partsRoot}/{slot}/{name}";
            EnsureFolder(destDir);
            CopyAssetIfExists(path, $"{destDir}/{Path.GetFileName(path)}");
            CopyMeshDependencies(path, destDir);
            WriteSourceNote(destDir, path, null, null);
            count++;
        }

        stats.folders++;
        return count;
    }

    static string ClassifyHeroPartSlot(string name)
    {
        if (name.IndexOf("Helmet", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("HeadCovering", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("HeadAttachment", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Head";
        if (name.IndexOf("BackAttachment", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Cape", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Back";
        if (name.IndexOf("ShoulderAttach", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Shoulder";
        if (name.IndexOf("Hips", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Hips";
        if (name.IndexOf("Leg", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Knee", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Leg";
        if (name.IndexOf("ArmLower", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Hand", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Forearm";
        if (name.IndexOf("Torso", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("ArmUpper", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Chest", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Body";
        return "Other";
    }

    static int BuildPackAttachments(ref BuildStats stats)
    {
        var count = 0;
        foreach (var (label, path) in EquipAttachRoots)
        {
            if (!Directory.Exists(Abs(path)))
                continue;

            var root = $"{EquipmentRoot}/{label}";
            EnsureFolder(root);
            stats.folders++;

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { path }))
            {
                var src = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                var name = Path.GetFileNameWithoutExtension(src);
                if (label == "Mistage_Attachments" && !IsMistageAttachment(name))
                    continue;

                var destDir = $"{root}/{SanitizeFolder(name)}";
                EnsureFolder(destDir);
                CopyAssetIfExists(src, $"{destDir}/{Path.GetFileName(src)}");
                CopyMeshDependencies(src, destDir);
                WriteSourceNote(destDir, src, null, null);
                count++;
            }
        }

        return count;
    }

    static bool IsMistageAttachment(string prefabName)
    {
        return prefabName.StartsWith("Cat_", StringComparison.OrdinalIgnoreCase)
            || prefabName.StartsWith("Demon_", StringComparison.OrdinalIgnoreCase)
            || prefabName.IndexOf("Jetpack", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Horns", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Tail", StringComparison.OrdinalIgnoreCase) >= 0
            || prefabName.IndexOf("Ears", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // -------------------------------------------------------------------------
    // Items — all packs Items/ + Props/ (consumables only)
    // -------------------------------------------------------------------------
    static BuildStats BuildAllItems()
    {
        var stats = new BuildStats { folders = 4 };
        var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Potions"] = new List<string>(),
            ["Books"] = new List<string>(),
            ["Food"] = new List<string>(),
            ["Valuables"] = new List<string>(),
        };

        foreach (var root in ItemScanRoots)
            CollectItemPrefabs(root, groups);

        foreach (var kv in groups)
        {
            foreach (var src in kv.Value.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p))
            {
                var pack = DetectPack(src);
                var stem = Path.GetFileNameWithoutExtension(src);
                var destDir = $"{ItemsRoot}/{kv.Key}/{pack}_{SanitizeFolder(stem)}";
                EnsureFolder(destDir);
                CopyAssetIfExists(src, $"{destDir}/{Path.GetFileName(src)}");
                CopyMeshDependencies(src, destDir);
                WriteSourceNote(destDir, src, null, null);
                stats.entries++;
            }
        }

        return stats;
    }

    static void CollectItemPrefabs(string root, Dictionary<string, List<string>> groups)
    {
        if (!Directory.Exists(Abs(root)))
            return;

        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { root }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
            var name = Path.GetFileNameWithoutExtension(path);
            if (IsExcludedSceneProp(name))
                continue;

            var type = ClassifyItemType(name);
            if (type == null)
                continue;

            groups[type].Add(path);
        }
    }

    static string ClassifyItemType(string name)
    {
        // Weapon-like tools sitting in Items folder
        if (name.IndexOf("Cleaver", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Hook", StringComparison.OrdinalIgnoreCase) >= 0)
            return null;

        if (name.IndexOf("Potion", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Vial", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Bottle", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("HoneyJar", StringComparison.OrdinalIgnoreCase) >= 0
            || (name.IndexOf("Jar_", StringComparison.OrdinalIgnoreCase) >= 0
                && name.IndexOf("Meat", StringComparison.OrdinalIgnoreCase) < 0))
            return "Potions";

        if (name.IndexOf("Book", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Spellbook", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Parchment", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Scroll", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Envelope", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Ink", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Books";

        if (name.IndexOf("Bread", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Cheese", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Meat", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Pie", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Food", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Mug", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Beer", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Mushroom", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Fish", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Tankard", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Food";

        if (name.IndexOf("Coin", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Gem", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Key", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Ingot", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("GoldBar", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Pouch", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Sack", StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("MoneyBag", StringComparison.OrdinalIgnoreCase) >= 0)
            return "Valuables";

        return null;
    }

    static bool IsExcludedSceneProp(string name)
    {
        string[] exclude =
        {
            "Chest", "Barrel", "Crate", "Bookshelf", "Bookcase", "Table", "Chair", "Bed",
            "Rock", "Brick", "Banner", "Cart", "Cauldron", "Broom", "Pitchfork", "Hammer",
            "Coat", "Wargame", "Furniture", "Torch", "Candle", "Brazier", "Door", "Wall",
            "Pole", "Rack", "Hanging", "Bucket", "Pile", "Rotisserie", "Bowl", // bowl as dishware scene
        };
        foreach (var e in exclude)
        {
            if (name.IndexOf(e, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }

    // -------------------------------------------------------------------------
    // Shared helpers
    // -------------------------------------------------------------------------
    static string DetectPack(string path)
    {
        path = path.Replace('\\', '/');
        if (path.IndexOf("PolygonFantasyKingdom", StringComparison.OrdinalIgnoreCase) >= 0) return "Kingdom";
        if (path.IndexOf("PolygonFantasyHeroCharacters", StringComparison.OrdinalIgnoreCase) >= 0) return "Hero";
        if (path.IndexOf("PolygonDungeon", StringComparison.OrdinalIgnoreCase) >= 0) return "Dungeon";
        if (path.IndexOf("PolygonDarkFantasy", StringComparison.OrdinalIgnoreCase) >= 0) return "DarkFantasy";
        if (path.IndexOf("PolygonGoblinWarCamp", StringComparison.OrdinalIgnoreCase) >= 0) return "Goblin";
        if (path.IndexOf("PolygonVikings", StringComparison.OrdinalIgnoreCase) >= 0) return "Vikings";
        if (path.IndexOf("PolygonGeneric", StringComparison.OrdinalIgnoreCase) >= 0) return "Generic";
        if (path.IndexOf("Daniel Mistage", StringComparison.OrdinalIgnoreCase) >= 0) return "Mistage";
        if (path.IndexOf("PurePoly", StringComparison.OrdinalIgnoreCase) >= 0) return "PurePoly";
        return "Other";
    }

    static void CopyMeshDependencies(string prefabPath, string destDir)
    {
        if (string.IsNullOrEmpty(prefabPath) || !File.Exists(Abs(prefabPath)))
            return;

        var deps = AssetDatabase.GetDependencies(prefabPath, true);
        var meshDest = $"{destDir}/Meshes";
        var copiedAny = false;
        foreach (var dep in deps)
        {
            if (string.Equals(dep, prefabPath, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!dep.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                continue;

            var ext = Path.GetExtension(dep).ToLowerInvariant();
            if (ext != ".fbx" && ext != ".obj" && ext != ".mesh"
                && !(ext == ".asset" && dep.IndexOf("/Meshes/", StringComparison.OrdinalIgnoreCase) >= 0))
                continue;
            if (dep.IndexOf("/Textures/", StringComparison.OrdinalIgnoreCase) >= 0
                || dep.IndexOf("/Materials/", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            if (!copiedAny)
            {
                EnsureFolder(meshDest);
                copiedAny = true;
            }

            CopyAssetIfExists(dep, $"{meshDest}/{Path.GetFileName(dep)}");
        }
    }

    static Dictionary<int, string> LoadSetNames()
    {
        var map = new Dictionary<int, string>();
        if (!File.Exists(Abs(EquipSetsCsv)))
            return map;

        foreach (var line in File.ReadAllLines(Abs(EquipSetsCsv)).Skip(1))
        {
            var cols = SplitCsv(line);
            if (cols.Count < 2 || !int.TryParse(cols[0], out var id))
                continue;
            map[id] = cols[1];
        }

        return map;
    }

    static List<string> SplitCsv(string line)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        var inQuotes = false;
        foreach (var c in line)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (c == ',' && !inQuotes)
            {
                result.Add(sb.ToString());
                sb.Length = 0;
                continue;
            }

            sb.Append(c);
        }

        result.Add(sb.ToString());
        return result;
    }

    static void WriteSourceNote(string destDir, string a, string b, string c)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Catalog COPY for browsing/planning. Synty originals were NOT moved.");
        if (!string.IsNullOrEmpty(a)) sb.AppendLine("A: " + a);
        if (!string.IsNullOrEmpty(b)) sb.AppendLine("B: " + b);
        if (!string.IsNullOrEmpty(c)) sb.AppendLine("C: " + c);
        File.WriteAllText(Abs($"{destDir}/_SourcePaths.txt"), sb.ToString());
    }

    static void WriteIndex(BuildStats w, BuildStats e, BuildStats i)
    {
        var sb = new StringBuilder();
        sb.AppendLine("AdventureParty Content Catalog (FULL PROJECT)");
        sb.AppendLine("Root: Assets/Game/Content");
        sb.AppendLine();
        sb.AppendLine("Weapons/   - ALL Synty Prefabs/Weapons + Daniel Mistage Armory + PurePoly");
        sb.AppendLine("            by type; folder name = {Pack}_{PrefabName}; includes Meshes when found");
        sb.AppendLine("Equipment/ - FantasyHero_Sets / FantasyHero_Parts");
        sb.AppendLine("             DarkFantasy / Goblin / Kingdom attachments + Kingdom_WeaponModular");
        sb.AppendLine("             Mistage_Attachments (ears/horns/tails/jetpack)");
        sb.AppendLine("Items/     - Potions / Books / Food / Valuables from ALL packs Items+Props");
        sb.AppendLine("             (excludes chests/rocks/furniture/racks/etc.)");
        sb.AppendLine("武器等级/  - user-organized tier folders (preserved on rebuild)");
        sb.AppendLine();
        sb.AppendLine($"Weapons entries: {w.entries}");
        sb.AppendLine($"Equipment pieces: {e.entries} (group folders ~{e.folders})");
        sb.AppendLine($"Items entries: {i.entries}");
        sb.AppendLine();
        sb.AppendLine("Rebuild: Game/Content/Rebuild Catalog (Full Project)");
        File.WriteAllText(Abs($"{ContentRoot}/_CatalogIndex.txt"), sb.ToString());
    }

    static bool CopyAssetIfExists(string src, string dest)
    {
        if (string.IsNullOrEmpty(src) || !File.Exists(Abs(src)))
            return false;

        dest = dest.Replace('\\', '/');
        src = src.Replace('\\', '/');
        EnsureFolder(Path.GetDirectoryName(dest)?.Replace('\\', '/'));
        if (File.Exists(Abs(dest)))
            AssetDatabase.DeleteAsset(dest);

        return AssetDatabase.CopyAsset(src, dest);
    }

    static void EnsureFolder(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
            return;
        assetPath = assetPath.Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(assetPath))
            return;

        var parts = assetPath.Split('/');
        var cur = parts[0];
        for (var i = 1; i < parts.Length; i++)
        {
            var next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }

    static string SanitizeFolder(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Replace(' ', '_');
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
