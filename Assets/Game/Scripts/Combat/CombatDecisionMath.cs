using UnityEngine;

/// <summary>
/// Attribute-driven combat decision math (CombatSystemOverview §5).
/// Brain calls these for notice → intent → timing → crush / perfect / crit.
/// </summary>
public static class CombatDecisionMath
{
    public const float CrushMinAbsolute = 12f;
    public const float CrushRatio = 0.15f;

    public enum CrushSide
    {
        None = 0,
        Attacker = 1,
        Defender = 2,
    }

    public static float GetBody(HeroCombatProficiency hero, BodyAttributeType type)
        => hero ? hero.GetAttributeLevel(type) : 1f;

    public static float GetFight(HeroCombatProficiency hero, FightAttributeType type)
        => hero ? hero.GetFightAttributeLevel(type) : 1f;

    /// <summary>感知检定：有没有察觉这记起手。一级对困难敌人几乎总是失败。</summary>
    public static bool RollNotice(HeroCombatProficiency defender, in CombatSimStats attacker, out float chance)
    {
        var awa = GetFight(defender, FightAttributeType.Awareness);
        // 一级 vs 一般(攻8) ≈ 5–8%；vs 强(攻13+) 压到下限。
        chance = 0.12f + awa * 0.035f - attacker.offense * 0.028f + Random.Range(-0.03f, 0.03f);
        chance = Mathf.Clamp(chance, 0.03f, 0.88f);
        return Random.value <= chance;
    }

    /// <summary>灵巧检定：判到了能否及时摆出防/闪。</summary>
    public static bool RollPoseTiming(
        HeroCombatProficiency defender,
        in CombatSimStats attacker,
        float timeUntilHit,
        out float chance)
    {
        var agi = GetBody(defender, BodyAttributeType.Agility);
        chance = 0.1f + agi * 0.04f - attacker.agility * 0.03f + Random.Range(-0.03f, 0.03f);
        if (timeUntilHit < 0.25f)
            chance *= 0.4f;
        else if (timeUntilHit < 0.4f)
            chance *= 0.7f;
        chance = Mathf.Clamp(chance, 0.03f, 0.9f);
        return Random.value <= chance;
    }

    /// <summary>在防 / 闪之间选择（已通过察觉与时机）。</summary>
    public static CombatBrainIntent ChooseDefendOrDodge(
        HeroCombatProficiency hero,
        GameObject go,
        CombatEndurance endurance,
        out string reason)
    {
        reason = "格挡";
        var canDodge = endurance == null || endurance.CanAfford(CombatEndurance.ActionKind.Dodge);
        if (canDodge && go && !CombatDisengagePolicy.AllowsDodgeDisengage(go))
            canDodge = false;

        if (!canDodge)
        {
            reason = endurance && !endurance.CanAfford(CombatEndurance.ActionKind.Dodge)
                ? "耐力不足→格挡"
                : "姿态/负重→格挡";
            return CombatBrainIntent.Defend;
        }

        var defense = GetFight(hero, FightAttributeType.Defense);
        var awareness = GetFight(hero, FightAttributeType.Awareness);
        var offense = GetFight(hero, FightAttributeType.Offense);
        var agi = GetBody(hero, BodyAttributeType.Agility);
        var tough = GetBody(hero, BodyAttributeType.Toughness);

        var defendW = defense * 1.25f + tough * 0.35f + 3f;
        var dodgeW = awareness * 1.0f + agi * 0.35f;

        // 一级/低感知：几乎不选闪避（只会挨打或勉强格挡）。
        if (awareness < 4f)
            dodgeW -= 6f;
        if (agi < 4f)
            dodgeW -= 4f;

        // 性格：攻高防低更莽（少挡）；防高更稳。
        if (offense > defense + 2f)
            defendW -= 2.5f;
        if (defense > offense + 2f)
            defendW += 3f;

        // 低耐力别浪闪。
        if (endurance && (endurance.IsLow || endurance.Ratio < 0.4f))
            defendW += 4f;

        defendW += Random.Range(0f, 2.5f);
        dodgeW += Random.Range(0f, 2.5f);

        if (dodgeW > defendW)
        {
            reason = $"闪避(感知{awareness:0.#}/灵巧{agi:0.#})";
            return CombatBrainIntent.Dodge;
        }

        reason = $"格挡(防御{defense:0.#})";
        return CombatBrainIntent.Defend;
    }

    /// <summary>进攻欲望：低攻击属性经常犹豫观望。</summary>
    public static bool RollCommitOffense(HeroCombatProficiency hero, out float chance)
    {
        var offense = GetFight(hero, FightAttributeType.Offense);
        var awareness = GetFight(hero, FightAttributeType.Awareness);
        // 感知略抬起手质量；攻击主导欲望。
        chance = 0.28f + offense * 0.05f + awareness * 0.01f + Random.Range(-0.05f, 0.05f);
        chance = Mathf.Clamp(chance, 0.12f, 0.95f);
        return Random.value <= chance;
    }

    public static CrushSide EvaluateCrush(float attackerStr, float defenderStr)
    {
        var gap = attackerStr - defenderStr;
        var threshold = Mathf.Max(CrushMinAbsolute, defenderStr * CrushRatio);
        if (gap >= threshold)
            return CrushSide.Attacker;
        if (gap <= -threshold)
            return CrushSide.Defender;
        return CrushSide.None;
    }

    public static float DefendSuccessChance(HeroCombatProficiency defender, in CombatSimStats attacker)
    {
        var myDef = GetFight(defender, FightAttributeType.Defense);
        var myStr = GetBody(defender, BodyAttributeType.Strength);
        // 一级对一般/强敌成功率极低，不再保底 8%。
        var chance = 0.28f + (myDef - attacker.offense) * 0.05f + (myStr - attacker.strength) * 0.02f;
        return Mathf.Clamp(chance, 0.02f, 0.9f);
    }

    public static float DodgeSuccessChance(HeroCombatProficiency defender, in CombatSimStats attacker)
    {
        var myAwa = GetFight(defender, FightAttributeType.Awareness);
        var myAgi = GetBody(defender, BodyAttributeType.Agility);
        var chance = 0.22f + (myAwa - attacker.offense) * 0.045f + (myAgi - attacker.agility) * 0.04f;
        return Mathf.Clamp(chance, 0.02f, 0.9f);
    }

    /// <summary>成功防御后的完美防御（力量防守碾压 或 精准触发）。</summary>
    public static bool RollPerfectDefense(
        HeroCombatProficiency defender,
        CrushSide crush,
        out string source)
    {
        source = null;
        if (crush == CrushSide.Defender)
        {
            source = "力量碾压";
            return true;
        }

        var precision = GetBody(defender, BodyAttributeType.Precision);
        var chance = 0.04f + precision * 0.014f;
        chance = Mathf.Clamp(chance, 0.02f, 0.45f);
        if (Random.value <= chance)
        {
            source = $"精准({precision:0.#})";
            return true;
        }

        return false;
    }

    public static bool RollCrit(HeroCombatProficiency attacker, out float chance)
    {
        var precision = GetBody(attacker, BodyAttributeType.Precision);
        chance = 0.03f + precision * 0.012f;
        chance = Mathf.Clamp(chance, 0.02f, 0.4f);
        return Random.value <= chance;
    }

    /// <summary>同一攻击意图内轻击段数上限（三连击槽位）。灵巧只影响衔接速度，不砍段数。</summary>
    public static int MaxLightHitsInString(HeroCombatProficiency hero) => 3;

    public static float ComboFollowupDelay(HeroCombatProficiency hero, float baseDelay)
    {
        var agi = GetBody(hero, BodyAttributeType.Agility);
        var t = Mathf.InverseLerp(1f, 16f, agi);
        // 低灵巧稍慢衔接，但仍能打出 2/3 段。
        return Mathf.Lerp(baseDelay * 1.15f, baseDelay * 0.65f, t);
    }
}
