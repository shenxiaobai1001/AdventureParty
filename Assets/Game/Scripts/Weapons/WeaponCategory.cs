/// <summary>
/// Inventory weapon type. Equippable lines share ids with <see cref="WeaponProficiencyType"/>
/// where possible (0–13, plus Martial=14). Misc is inventory-only tooling/throwables.
/// </summary>
public enum WeaponCategory
{
    Sword = 0,
    GreatSword = 1,
    Hammer = 2,
    GreatHammer = 3,
    Axe = 4,
    GreatAxe = 5,
    Dagger = 6,
    Spear = 7,
    Staff = 8,
    Shield = 9,
    Bow = 10,
    Crossbow = 11,
    LongGun = 12,
    ShortGun = 13,
    /// <summary>Knuckles / fist weapons — proficiency MartialArts, dedicated hand sockets.</summary>
    Martial = 14,
    /// <summary>Tools / oddities (bombs, horns, etc.).</summary>
    Misc = 16,
}

public enum WeaponPack
{
    Hero = 0,
    Kingdom = 1,
    Dungeon = 2,
    DarkFantasy = 3,
    Goblin = 4,
    Vikings = 5,
    Generic = 6,
    Mistage = 7,
    PurePoly = 8,
    Other = 9,
}

/// <summary>
/// Which hand a weapon may occupy / how it locks the other hand.
/// </summary>
public enum WeaponHandRule
{
    /// <summary>May equip to left or right.</summary>
    OneHand = 0,
    /// <summary>Occupies both hands when equipped (from right).</summary>
    TwoHand = 1,
    /// <summary>Equips to right; left must stay empty.</summary>
    RightLocksLeft = 2,
    /// <summary>Shield — left hand only.</summary>
    LeftOnly = 3,
    /// <summary>Bow — held in left hand; right draws the string (locks right).</summary>
    LeftTwoHand = 4,
}

public enum WeaponHand
{
    Right = 0,
    Left = 1,
}
