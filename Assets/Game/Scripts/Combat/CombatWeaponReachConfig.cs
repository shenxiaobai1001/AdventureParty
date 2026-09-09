using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Inspector-tunable melee reach per combat stance.
/// Create via menu: Game/Combat/Create Or Open Weapon Reach Config
/// Asset path: Resources/Combat/CombatWeaponReachConfig
/// </summary>
[CreateAssetMenu(
    fileName = "CombatWeaponReachConfig",
    menuName = "AdventureParty/Combat/Weapon Reach Config")]
public class CombatWeaponReachConfig : ScriptableObject
{
    public const string ResourcesPath = "Combat/CombatWeaponReachConfig";

    [Serializable]
    public class StanceReachRow
    {
        public CombatMoveStance stance;

        [Tooltip("Light-attack commit distance (meters, flat).")]
        public float meleeCommit = 1.5f;

        [Tooltip("Upper bound for dash/roll close-gap band.")]
        public float dashBand = 3.5f;

        [Tooltip("Engage chase stop distance.")]
        public float engageStop = 1.3f;

        [Tooltip("Locked-target hit assist radius.")]
        public float hitAssist = 2.05f;
    }

    [Header("Fallback when stance row missing")]
    public float defaultMeleeCommit = 1.5f;
    public float defaultDashBand = 3.5f;
    public float defaultEngageStop = 1.3f;
    public float defaultHitAssist = 2.05f;

    [Header("Per-stance reaches (edit here)")]
    public List<StanceReachRow> stances = new List<StanceReachRow>();

    static CombatWeaponReachConfig _cached;

    public static CombatWeaponReachConfig Load()
    {
        if (_cached)
            return _cached;

        _cached = Resources.Load<CombatWeaponReachConfig>(ResourcesPath);
        return _cached;
    }

#if UNITY_EDITOR
    public static void ClearCache() => _cached = null;
#endif

    public bool TryGet(CombatMoveStance stance, out CombatWeaponReach.Profile profile)
    {
        for (var i = 0; i < stances.Count; i++)
        {
            var row = stances[i];
            if (row == null || row.stance != stance)
                continue;

            profile = new CombatWeaponReach.Profile
            {
                meleeCommit = row.meleeCommit,
                dashBand = Mathf.Max(row.meleeCommit + 0.5f, row.dashBand),
                engageStop = row.engageStop > 0.1f ? row.engageStop : Mathf.Max(1f, row.meleeCommit - 0.2f),
                hitAssist = row.hitAssist > 0.1f ? row.hitAssist : row.meleeCommit + 0.55f,
            };
            return true;
        }

        profile = new CombatWeaponReach.Profile
        {
            meleeCommit = defaultMeleeCommit,
            dashBand = defaultDashBand,
            engageStop = defaultEngageStop,
            hitAssist = defaultHitAssist,
        };
        return false;
    }

    public static CombatWeaponReachConfig CreateDefault()
    {
        var cfg = CreateInstance<CombatWeaponReachConfig>();
        cfg.stances = new List<StanceReachRow>
        {
            Row(CombatMoveStance.OneHandSingle, 1.45f, 3.3f),
            Row(CombatMoveStance.SwordShield, 1.55f, 3.5f),
            Row(CombatMoveStance.DualBlades, 1.4f, 3.3f),
            Row(CombatMoveStance.DualHeavy, 1.5f, 3.4f),
            Row(CombatMoveStance.GreatSword, 2.05f, 4.2f),
            Row(CombatMoveStance.HeavyWeapon2H, 1.95f, 4.0f),
            Row(CombatMoveStance.Spear, 2.45f, 5.0f),
            Row(CombatMoveStance.Staff, 2.25f, 4.6f),
            Row(CombatMoveStance.MartialArts, 1.67f, 4.0f),
            Row(CombatMoveStance.RangedBow, 1.15f, 2.8f),
            Row(CombatMoveStance.RangedCrossbow, 1.15f, 2.8f),
            Row(CombatMoveStance.RangedRifle, 1.2f, 2.9f),
            Row(CombatMoveStance.RangedPistol, 1.15f, 2.8f),
            Row(CombatMoveStance.RangedThrowing, 1.15f, 2.8f),
        };
        return cfg;
    }

    static StanceReachRow Row(CombatMoveStance stance, float melee, float dash)
    {
        return new StanceReachRow
        {
            stance = stance,
            meleeCommit = melee,
            dashBand = dash,
            engageStop = Mathf.Max(1f, melee - 0.2f),
            hitAssist = melee + 0.55f,
        };
    }
}
