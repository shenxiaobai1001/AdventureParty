using UnityEngine;

/// <summary>
/// Per-stance / per-weapon melee reach used by CombatBrain, engage chase, and hit assist.
/// <para>
/// Tune in the ScriptableObject: <c>Resources/Combat/CombatWeaponReachConfig</c>
/// (menu Game/Combat/Create Or Open Weapon Reach Config).
/// Per-weapon override: <see cref="SyntyWeaponItemData.meleeEngageRangeOverride"/>.
/// </para>
/// </summary>
public static class CombatWeaponReach
{
    public struct Profile
    {
        /// <summary>Commit light attack at or inside this flat distance.</summary>
        public float meleeCommit;

        /// <summary>Beyond meleeCommit up to this → walk in (AI no longer auto dash-slides).</summary>
        public float dashBand;

        /// <summary>Engage chase stop distance.</summary>
        public float engageStop;

        /// <summary>Locked-target hit assist radius.</summary>
        public float hitAssist;
    }

    /// <summary>Max flat distance at which a melee strike can still connect (hitAssist + grace).</summary>
    public static float MaxConnectDistance(GameObject attacker, float graceMeters = 0.3f)
    {
        var p = Evaluate(attacker);
        var core = Mathf.Max(p.meleeCommit, p.hitAssist);
        if (core < 0.5f)
            core = 2f;
        return core + Mathf.Max(0f, graceMeters);
    }

    public static bool IsInMeleeConnectRange(GameObject attacker, Transform defender, float graceMeters = 0.3f)
    {
        if (!attacker || !defender)
            return false;
        var a = attacker.transform.position;
        var b = defender.position;
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b) <= MaxConnectDistance(attacker, graceMeters);
    }

    public static Profile Evaluate(GameObject attacker)
    {
        var stance = CombatMoveStance.OneHandSingle;
        float weaponOverride = 0f;

        if (attacker)
        {
            var visual = attacker.GetComponent<HeroWeaponVisual>();
            if (visual)
            {
                var loadout = visual.CurrentLoadout;
                stance = CombatMoveStanceResolver.ResolvePrimaryStance(loadout);
                weaponOverride = FindWeaponRangeOverride(visual);
            }
        }

        Profile profile;
        var config = CombatWeaponReachConfig.Load();
        if (config)
            config.TryGet(stance, out profile);
        else
            profile = FallbackFromStance(stance);

        // Single weapon asset override wins.
        if (weaponOverride > 0.1f)
        {
            profile.meleeCommit = weaponOverride;
            profile.engageStop = Mathf.Max(0.9f, weaponOverride - 0.15f);
            profile.hitAssist = weaponOverride + 0.55f;
            profile.dashBand = Mathf.Max(profile.meleeCommit + 1.6f, weaponOverride + 2.2f);
        }

        return profile;
    }

    static Profile FallbackFromStance(CombatMoveStance stance)
    {
        switch (stance)
        {
            case CombatMoveStance.Spear:
                return P(2.45f, 5.0f);
            case CombatMoveStance.Staff:
                return P(2.25f, 4.6f);
            case CombatMoveStance.GreatSword:
                return P(2.05f, 4.2f);
            case CombatMoveStance.HeavyWeapon2H:
                return P(1.95f, 4.0f);
            case CombatMoveStance.SwordShield:
                return P(1.55f, 3.5f);
            case CombatMoveStance.DualHeavy:
                return P(1.5f, 3.4f);
            case CombatMoveStance.DualBlades:
                return P(1.4f, 3.3f);
            case CombatMoveStance.MartialArts:
                return P(1.67f, 4.0f);
            case CombatMoveStance.RangedBow:
            case CombatMoveStance.RangedCrossbow:
            case CombatMoveStance.RangedRifle:
            case CombatMoveStance.RangedPistol:
            case CombatMoveStance.RangedThrowing:
                return P(1.15f, 2.8f);
            default:
                return P(1.45f, 3.3f);
        }
    }

    static Profile P(float melee, float dash) => new Profile
    {
        meleeCommit = melee,
        dashBand = dash,
        engageStop = Mathf.Max(1f, melee - 0.2f),
        hitAssist = melee + 0.55f,
    };

    static float FindWeaponRangeOverride(HeroWeaponVisual visual)
    {
        if (!visual)
            return 0f;

        foreach (var mount in visual.GetComponentsInChildren<MeleeSweepSource>(true))
        {
            if (!mount || !mount.weaponData)
                continue;
            if (mount.weaponData.meleeEngageRangeOverride > 0.1f)
                return mount.weaponData.meleeEngageRangeOverride;
        }

        return 0f;
    }
}
