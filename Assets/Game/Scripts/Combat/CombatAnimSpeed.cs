using UnityEngine;

/// <summary>
/// Attribute → combat clip playback speed.
/// Level 1 ≈ 0.5×, level 100 ≈ 1.0× (CombatProficiency MaxLevel).
/// Heavy 2H attacks use Strength; dodge/block use Agility; hit-react uses Toughness.
/// </summary>
public static class CombatAnimSpeed
{
    public const float MinSpeed = 0.5f;
    public const float MaxSpeed = 1f;
    public const float RefLevelMin = 1f;
    public const float RefLevelMax = 100f;

    public enum ActionKind
    {
        Attack,
        Defend,
        Dodge,
        Roll,
        HitReact,
        Other,
    }

    public static float FromLevel(float level)
    {
        var t = Mathf.InverseLerp(RefLevelMin, RefLevelMax, level);
        return Mathf.Lerp(MinSpeed, MaxSpeed, Mathf.Clamp01(t));
    }

    public static bool IsHeavyTwoHandAttack(GameObject fighter)
    {
        var stance = CombatDisengagePolicy.ResolveStance(fighter);
        return stance == CombatMoveStance.GreatSword
               || stance == CombatMoveStance.HeavyWeapon2H;
    }

    public static float ForAction(GameObject fighter, ActionKind kind)
    {
        var prof = fighter ? fighter.GetComponent<HeroCombatProficiency>() : null;
        switch (kind)
        {
            case ActionKind.Attack:
                if (IsHeavyTwoHandAttack(fighter))
                    return FromLevel(CombatDecisionMath.GetBody(prof, BodyAttributeType.Strength));
                // 轻武/武术：灵巧略影响挥砍节奏
                return FromLevel(CombatDecisionMath.GetBody(prof, BodyAttributeType.Agility));

            case ActionKind.Defend:
            case ActionKind.Dodge:
            case ActionKind.Roll:
                return FromLevel(CombatDecisionMath.GetBody(prof, BodyAttributeType.Agility));

            case ActionKind.HitReact:
                return FromLevel(CombatDecisionMath.GetBody(prof, BodyAttributeType.Toughness));

            default:
                return FromLevel(1f);
        }
    }

    public static ActionKind KindFromPlayback(CombatMovePlaybackKind kind)
    {
        switch (kind)
        {
            case CombatMovePlaybackKind.Attack:
            case CombatMovePlaybackKind.AttackDual:
            case CombatMovePlaybackKind.AttackKick:
            case CombatMovePlaybackKind.AttackRanged:
            case CombatMovePlaybackKind.Special:
                return ActionKind.Attack;
            case CombatMovePlaybackKind.BlockStart:
            case CombatMovePlaybackKind.BlockHit:
            case CombatMovePlaybackKind.BlockBreak:
                return ActionKind.Defend;
            case CombatMovePlaybackKind.Dodge:
                return ActionKind.Dodge;
            case CombatMovePlaybackKind.Roll:
                return ActionKind.Roll;
            case CombatMovePlaybackKind.GetHit:
                return ActionKind.HitReact;
            default:
                return ActionKind.Other;
        }
    }

    /// <summary>
    /// Seconds until a defend/dodge counts as "active" (gate frame), scaled by playback speed.
    /// Slower anim → later gate → more likely to fail if the hit arrives early.
    /// </summary>
    public static float PoseReadyDelay(ActionKind kind, float playbackSpeed)
    {
        float baseAtOne;
        switch (kind)
        {
            case ActionKind.Defend:
                baseAtOne = 0.28f;
                break;
            case ActionKind.Dodge:
                baseAtOne = 0.36f;
                break;
            case ActionKind.Roll:
                baseAtOne = 0.42f;
                break;
            default:
                baseAtOne = 0.22f;
                break;
        }

        return baseAtOne / Mathf.Max(0.45f, playbackSpeed);
    }

    public static void Apply(Animator animator, float speed)
    {
        if (!animator)
            return;

        speed = Mathf.Clamp(speed, 0.45f, 1.15f);

        if (HasFloat(animator, WarriorAnimParams.AnimationSpeed))
            animator.SetFloat(WarriorAnimParams.AnimationSpeed, speed);
        else if (HasFloat(animator, RpgAnimParams.AnimationSpeed))
            animator.SetFloat(RpgAnimParams.AnimationSpeed, speed);
        else
            animator.speed = speed;
    }

    public static void ResetToOne(Animator animator)
    {
        if (!animator)
            return;
        if (HasFloat(animator, WarriorAnimParams.AnimationSpeed))
            animator.SetFloat(WarriorAnimParams.AnimationSpeed, 1f);
        if (HasFloat(animator, RpgAnimParams.AnimationSpeed))
            animator.SetFloat(RpgAnimParams.AnimationSpeed, 1f);
        // Don't force animator.speed if we only use the float param (loco may own it).
    }

    static bool HasFloat(Animator animator, int hash)
    {
        if (!animator || !animator.runtimeAnimatorController)
            return false;
        foreach (var p in animator.parameters)
        {
            if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Float)
                return true;
        }

        return false;
    }
}
