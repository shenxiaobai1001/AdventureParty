using System;
using UnityEngine;

/// <summary>
/// Attack telegraph packet from sim opponent → combat brain.
/// </summary>
[Serializable]
public class CombatSimAttackSignal
{
    public int signalId;
    public CombatSimOpponent source;
    public Transform attackerRoot;
    public CombatSimStats attackerStats;

    [Tooltip("Seconds from receive until the hit resolves.")]
    public float telegraphSeconds = 0.55f;

    [Tooltip("How long the player has after telegraph start to commit defend/dodge.")]
    public float reactWindowSeconds = 0.45f;

    public float rawDamage;
    public float issuedAt;
    public float resolvesAt;

    public bool IsExpired => Time.time >= resolvesAt;
    public bool IsInReactWindow => Time.time < issuedAt + reactWindowSeconds && Time.time < resolvesAt;
    public float TimeUntilResolve => Mathf.Max(0f, resolvesAt - Time.time);

    /// <summary>Hit contact arrived — resolve now instead of waiting out the telegraph.</summary>
    public void ForceResolveNow()
    {
        resolvesAt = Time.time;
    }

    public GameObject AttackerGameObject
    {
        get
        {
            if (attackerRoot)
                return attackerRoot.gameObject;
            return source ? source.gameObject : null;
        }
    }

    public static CombatSimAttackSignal Create(CombatSimOpponent source, CombatSimStats stats, float telegraph, float reactWindow)
    {
        var now = Time.time;
        return new CombatSimAttackSignal
        {
            signalId = unchecked(Environment.TickCount ^ (source ? source.GetInstanceID() : 0)),
            source = source,
            attackerRoot = source ? source.transform : null,
            attackerStats = stats,
            telegraphSeconds = telegraph,
            reactWindowSeconds = reactWindow,
            rawDamage = stats.EstimateDamage(),
            issuedAt = now,
            resolvesAt = now + telegraph,
        };
    }

    /// <summary>Player (or any fighter) → NPC defense telegraph.</summary>
    public static CombatSimAttackSignal CreateFromAttacker(
        Transform attacker,
        CombatSimStats stats,
        float telegraph,
        float reactWindow)
    {
        var now = Time.time;
        var id = attacker ? attacker.GetInstanceID() : 0;
        return new CombatSimAttackSignal
        {
            signalId = unchecked(Environment.TickCount ^ id),
            source = null,
            attackerRoot = attacker,
            attackerStats = stats,
            telegraphSeconds = telegraph,
            reactWindowSeconds = reactWindow,
            rawDamage = stats.EstimateDamage(),
            issuedAt = now,
            resolvesAt = now + telegraph,
        };
    }
}

public enum CombatBrainIntent
{
    None = 0,
    Attack = 1,
    Defend = 2,
    Dodge = 3,
}

public enum CombatSimResolveResult
{
    None = 0,
    AttackHit,
    AttackWhiff,
    DefendSuccess,
    DefendFail,
    DodgeSuccess,
    DodgeFail,
}
