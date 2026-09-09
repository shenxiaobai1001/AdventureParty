using UInventoryGrid;
using UnityEngine;

public class WeaponItemData : Singleton<WeaponItemData>
{
    public ConfigTable<WeaponItemRow> items = new ConfigTable<WeaponItemRow>();

    bool _loaded;

    public bool Init()
    {
        _loaded = items.Load("WeaponItems.csv");
        return _loaded;
    }

    public bool EnsureLoaded()
    {
        if (_loaded && items.GetListInfo().Count > 0)
            return true;

        return Init() && items.GetListInfo().Count > 0;
    }

    public WeaponItemRow GetItem(int itemId)
    {
        return items.GetInfo(itemId);
    }

    public bool TryGetItem(int itemId, out WeaponItemRow row)
    {
        return items.TryGetInfo(itemId, out row);
    }
}

public class WeaponItemRow : NamedData
{
    public string pack;
    public string category;
    public int grade;
    public string proficiencyType;
    public int proficiencyOverride;
    public string syntyPrefab;
    public string icon;
    public string worldPrefab;
    public int gridW;
    public int gridH;
    public string itemType;
    public float weight;
    public float price;
    public int renderVertical;
    public string description;

    public float attack;
    public float defense;
    public float armorPenetration;
    public float cutChance;
    public float bluntChance;
    public float weaponLength;
    public float meleeEngageRange;

    public string specialAffixId;
    public string specialAffixName;
    public string specialAffixDescription;

    public WeaponPack GetPack()
    {
        return System.Enum.TryParse(pack, true, out WeaponPack parsed) ? parsed : WeaponPack.Other;
    }

    public WeaponCategory GetCategory()
    {
        return WeaponClassifier.TryParseCategory(category, out var parsed)
            ? parsed
            : WeaponCategory.Sword;
    }

    public WeaponGrade GetGrade()
    {
        if (grade >= 1 && grade <= 4)
            return (WeaponGrade)grade;
        return WeaponGrade.Common;
    }

    public WeaponProficiencyType GetProficiencyType()
    {
        if (HasProficiencyOverride())
        {
            if (WeaponClassifier.TryParseProficiency(proficiencyType, out var overridden))
                return overridden;
        }

        return WeaponClassifier.GetProficiencyType(GetCategory());
    }

    public bool HasProficiencyOverride()
    {
        return proficiencyOverride != 0;
    }

    public Vector2Int GetGridSize()
    {
        return new Vector2Int(Mathf.Max(1, gridW), Mathf.Max(1, gridH));
    }

    public bool UsesVerticalIconRender()
    {
        return renderVertical != 0;
    }

    public string GetIconAssetPath()
    {
        return WeaponIconResolver.BuildAssetPath(icon);
    }

    public string GetWorldPrefabAssetPath()
    {
        if (string.IsNullOrWhiteSpace(worldPrefab))
            return string.Empty;

        return worldPrefab.Trim().Replace('\\', '/');
    }

    public string GetSyntyPrefabAssetPath()
    {
        return syntyPrefab?.Trim().Replace('\\', '/');
    }
}
