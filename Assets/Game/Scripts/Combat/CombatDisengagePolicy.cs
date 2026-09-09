using UnityEngine;

/// <summary>
/// Who may dodge-kite when conserving endurance.
/// Martial / 1H / ranged (unencumbered) → dodge; 2H melee / encumbered / (future heavy armor) → walk back.
/// </summary>
public static class CombatDisengagePolicy
{
    /// <summary>Carry ratio at/above this counts as 负重 (matches inventory「中」).</summary>
    public const float EncumberedRatio = 0.7f;

    public static bool AllowsDodgeDisengage(GameObject fighter)
    {
        if (!fighter)
            return false;

        if (IsEncumbered(fighter))
            return false;

        // Hook for future armor classes (heavy plate, etc.).
        if (IsHeavyArmorBlocked(fighter))
            return false;

        var stance = ResolveStance(fighter);
        switch (stance)
        {
            case CombatMoveStance.MartialArts:
            case CombatMoveStance.SharedUnarmed:
            case CombatMoveStance.OneHandSingle:
            case CombatMoveStance.SwordShield:
            case CombatMoveStance.DualBlades:
            case CombatMoveStance.DualHeavy:
            case CombatMoveStance.RangedBow:
            case CombatMoveStance.RangedCrossbow:
            case CombatMoveStance.RangedRifle:
            case CombatMoveStance.RangedPistol:
            case CombatMoveStance.RangedThrowing:
                return true;

            case CombatMoveStance.GreatSword:
            case CombatMoveStance.HeavyWeapon2H:
            case CombatMoveStance.Spear:
            case CombatMoveStance.Staff:
            default:
                return false;
        }
    }

    public static bool IsEncumbered(GameObject fighter)
    {
        var proficiency = fighter ? fighter.GetComponent<HeroCombatProficiency>() : null;
        var inv = proficiency && proficiency.CharacterEntry != null
            ? proficiency.CharacterEntry.inventory
            : null;
        if (inv == null || inv.maxCarryWeight <= 0.01f)
            return false;

        return inv.GetTotalWeight() / inv.maxCarryWeight >= EncumberedRatio;
    }

    /// <summary>Reserved for armor tags / equipment profile; currently always false.</summary>
    public static bool IsHeavyArmorBlocked(GameObject fighter) => false;

    public static CombatMoveStance ResolveStance(GameObject fighter)
    {
        if (!fighter)
            return CombatMoveStance.MartialArts;

        var visual = fighter.GetComponent<HeroWeaponVisual>();
        if (visual)
            return CombatMoveStanceResolver.ResolvePrimaryStance(visual.CurrentLoadout);

        return CombatMoveStance.MartialArts;
    }

    /// <summary>Who may roll/dodge to create space when too close.</summary>
    public static bool AllowsRollOrDodgeSpace(GameObject fighter)
        => AllowsDodgeDisengage(fighter);

    /// <summary>Inside this flat distance, create space before committing an attack.</summary>
    public static float MinComfortDistance(GameObject fighter)
    {
        var reach = CombatWeaponReach.Evaluate(fighter);
        return Mathf.Clamp(reach.meleeCommit * 0.52f, 0.75f, 1.35f);
    }

    /// <summary>Preferred spacing after creating room (engage stop / in-range).</summary>
    public static float IdealFightDistance(GameObject fighter)
    {
        var reach = CombatWeaponReach.Evaluate(fighter);
        if (reach.engageStop > 0.6f)
            return reach.engageStop;
        return Mathf.Max(1.05f, reach.meleeCommit * 0.82f);
    }

    public static bool IsTooCloseToFight(GameObject self, Transform foe)
    {
        if (!self || !foe)
            return false;
        var a = self.transform.position;
        var b = foe.position;
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b) < MinComfortDistance(self);
    }
}
