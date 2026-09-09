using UnityEngine;

/// <summary>
/// Weapon-art damage multipliers from config (base + per-level damageMult).
/// Martial arts: low base, steeper per-level — weak early, strong late.
/// </summary>
public static class CombatWeaponDamage
{
    public static float GetMultiplier(WeaponProficiencyType type, float level)
    {
        var baseMult = 1f;
        if (WeaponProficiencyConfigData.Instance.TryGet(type, out var cfg)
            && cfg.baseDamageMultiplier > 0.01f)
            baseMult = cfg.baseDamageMultiplier;

        var perLevel = 0.012f;
        var softCap = 80f;
        var effects = WeaponProficiencyLevelEffectsData.Instance.GetFor(type);
        for (var i = 0; i < effects.Count; i++)
        {
            var row = effects[i];
            if (row == null)
                continue;
            if (!string.Equals(row.statKey, "damageMult", System.StringComparison.OrdinalIgnoreCase))
                continue;
            perLevel = row.perLevel;
            if (row.softCapLevel > 1f)
                softCap = row.softCapLevel;
            break;
        }

        var steps = Mathf.Max(0f, Mathf.Min(level, softCap) - 1f);
        var mult = baseMult + steps * perLevel;

        // 武术后期再加一段成长，拉开与武器的终局差距。
        if (type == WeaponProficiencyType.MartialArts && level > softCap)
            mult += (level - softCap) * (perLevel * 1.25f);

        return Mathf.Max(0.15f, mult);
    }

    public static float ScaleRawDamage(float raw, WeaponProficiencyType type, float level)
        => raw * GetMultiplier(type, level);
}
