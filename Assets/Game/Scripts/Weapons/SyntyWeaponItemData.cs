using UInventoryGrid;
using UnityEngine;

[CreateAssetMenu(fileName = "SyntyWeaponItem", menuName = "AdventureParty/Synty Weapon Item")]
public class SyntyWeaponItemData : ItemData
{
    [Header("Synty Weapon")]
    public int weaponItemId;
    public WeaponPack pack;
    public WeaponCategory category;
    public WeaponGrade grade = WeaponGrade.Common;

    [Header("Combat Proficiency")]
    public WeaponProficiencyType proficiencyType;
    public bool proficiencyOverride;
    public string syntyPrefabPath;
    public GameObject syntySourcePrefab;
    public GameObject worldPickupPrefab;
    public bool renderVertical;
    public string iconFileName;

    [Header("Combat Stats (batch: grade+type first; numbers filled later)")]
    [Tooltip("Base attack contributed when this weapon deals damage.")]
    public float attack;
    [Tooltip("Defense bonus while this weapon is equipped (mitigation).")]
    public float defense;
    [Tooltip("0–1: portion of defender mitigation ignored after a successful hit (mainly ranged).")]
    [Range(0f, 1f)]
    public float armorPenetration;
    [Tooltip("0–1: chance to apply bleed after a successful penetrating hit.")]
    [Range(0f, 1f)]
    public float cutChance;
    [Tooltip("0–1: chance to apply stun after a successful penetrating hit.")]
    [Range(0f, 1f)]
    public float bluntChance;
    [Tooltip("Physical length in meters (from mesh). Used for reach when engage override is 0.")]
    public float weaponLength;

    [Header("Special Affix (stub)")]
    public string specialAffixId;
    public string specialAffixName;
    [TextArea(2, 4)]
    public string specialAffixDescription;

    [Header("Melee Sweep (optional override)")]
    [Tooltip("When true, use the local root/tip/radius below instead of mesh auto-fit.")]
    public bool overrideMeleeSweep;
    [Tooltip("Blade near end in weapon-instance local space.")]
    public Vector3 meleeSweepLocalRoot = Vector3.zero;
    [Tooltip("Blade tip in weapon-instance local space.")]
    public Vector3 meleeSweepLocalTip = new Vector3(0f, 0.0f, 0.75f);
    [Tooltip("Capsule radius around the blade.")]
    public float meleeSweepRadius = 0.08f;

    [Header("Engage Range (optional)")]
    [Tooltip("Flat meters for light-attack commit. 0 = auto from stance + blade length (CombatWeaponReach).")]
    public float meleeEngageRangeOverride = 0f;

    [Header("Two-Hand Off-Hand Grip IK (optional)")]
    [Tooltip("When drawn as GreatSword / GreatAxe / GreatHammer, pull the left hand to Socket_Grip_OffHand. Other weapons ignore this.")]
    public bool useOffHandGripIk = true;
    [Tooltip("When true, use the local pose below instead of category defaults.")]
    public bool overrideOffHandGrip;
    [Tooltip("Left-hand target in weapon-instance local space (blade typically +Z).")]
    public Vector3 offHandGripLocalPos = new Vector3(0f, 0f, 0.2f);
    [Tooltip("Left-hand target rotation in weapon-instance local space.")]
    public Vector3 offHandGripLocalEuler = Vector3.zero;

    public Sprite ResolveIcon()
    {
        if (icon)
            return icon;

        var path = !string.IsNullOrWhiteSpace(iconFileName)
            ? WeaponIconResolver.BuildAssetPath(iconFileName)
            : string.Empty;

        if (string.IsNullOrEmpty(path) && weaponItemId > 0)
        {
            WeaponItemData.Instance.EnsureLoaded();
            if (WeaponItemData.Instance.TryGetItem(weaponItemId, out var row))
                path = row.GetIconAssetPath();
        }

        var resolved = WeaponIconResolver.LoadSprite(path);
        if (resolved)
            icon = resolved;

        return resolved;
    }

    public void ApplyFromRow(WeaponItemRow row)
    {
        if (row == null)
            return;

        weaponItemId = row.id;
        pack = row.GetPack();
        category = row.GetCategory();
        grade = row.GetGrade();
        proficiencyType = row.GetProficiencyType();
        proficiencyOverride = row.HasProficiencyOverride();
        syntyPrefabPath = row.GetSyntyPrefabAssetPath();
        itemName = row.name;
        description = string.IsNullOrWhiteSpace(row.description) ? row.name : row.description;
        weight = row.weight > 0f ? row.weight : 1f;
        price = row.price;
        itemType = ItemType.Weapon;
        var grid = row.GetGridSize();
        size = new SizeInt(grid.x, grid.y);
        renderVertical = row.UsesVerticalIconRender();
        iconFileName = row.icon;
        stackable = false;
        maxStack = 1;

        attack = row.attack;
        defense = row.defense;
        armorPenetration = row.armorPenetration;
        cutChance = row.cutChance;
        bluntChance = row.bluntChance;
        weaponLength = row.weaponLength;
        if (row.meleeEngageRange > 0.01f)
            meleeEngageRangeOverride = row.meleeEngageRange;

        specialAffixId = row.specialAffixId ?? string.Empty;
        specialAffixName = row.specialAffixName ?? string.Empty;
        specialAffixDescription = row.specialAffixDescription ?? string.Empty;
    }
}
