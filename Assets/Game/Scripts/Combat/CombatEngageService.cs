using System.Collections;
using UnityEngine;

/// <summary>
/// Enter combat stance, close to melee range, face target, then light attack.
/// </summary>
public static class CombatEngageService
{
    public const float MeleeStopDistance = 1.35f;
    public const float MeleeMaxChaseDistance = 12f;
    public const float MeleeMoveSpeed = 3.4f;

    public static Transform CurrentTarget { get; private set; }

    public static void BeginAttack(PlayerController attacker, Transform target)
    {
        if (!attacker || !target)
            return;

        CurrentTarget = target;
        EnsureCombatant(target.gameObject);
        EnsureCombatant(attacker.gameObject);

        attacker.GetComponent<CombatEndurance>()?.SetCombatContext(true);
        target.GetComponent<CombatEndurance>()?.SetCombatContext(true);

        attacker.CancelMovement();
        attacker.StartCoroutine(EngageRoutine(attacker, target));
    }

    public static void ClearTarget()
    {
        CurrentTarget = null;
    }

    /// <summary>Lock engage target without starting chase/attack coroutine (sim queue).</summary>
    public static void LockTarget(Transform target)
    {
        CurrentTarget = target;
    }

    public static CombatHealth GetTargetHealth()
    {
        if (!CurrentTarget)
            return null;
        return CurrentTarget.GetComponent<CombatHealth>()
               ?? CurrentTarget.GetComponentInParent<CombatHealth>();
    }

    public static void EnsureCombatant(GameObject go)
    {
        if (!go)
            return;

        if (!go.GetComponent<CombatHealth>())
            go.AddComponent<CombatHealth>();
        else
            go.GetComponent<CombatHurtbox>()?.EnsureCollider();

        if (!go.GetComponent<CombatEndurance>())
            go.AddComponent<CombatEndurance>();
        if (!go.GetComponent<CombatEnduranceBar>())
            go.AddComponent<CombatEnduranceBar>();
        if (!go.GetComponent<CombatMotor>())
            go.AddComponent<CombatMotor>();

        if (GameTags.IsHostileOrNpc(go))
        {
            var brain = go.GetComponent<CombatBrain>();
            if (!brain)
                brain = go.AddComponent<CombatBrain>();
            brain.EnableNpcDefense();
        }

        EnsureAnimEventReceivers(go);
    }

    /// <summary>
    /// Animation clips fire Hit / Foot* / WeaponSwitch — without a receiver Unity logs errors.
    /// </summary>
    public static void EnsureAnimEventReceivers(GameObject go)
    {
        if (!go)
            return;

        var animators = go.GetComponentsInChildren<Animator>(true);
        for (var i = 0; i < animators.Length; i++)
        {
            var host = animators[i] ? animators[i].gameObject : null;
            if (!host)
                continue;

            if (!host.GetComponent<WarriorAnimEventBridge>())
                host.AddComponent<WarriorAnimEventBridge>();
            if (!host.GetComponent<RpgAnimatorEvents>())
                host.AddComponent<RpgAnimatorEvents>();
        }
    }

    static IEnumerator EngageRoutine(PlayerController attacker, Transform target)
    {
        var stance = attacker.GetComponent<PlayerStanceController>();
        var combat = attacker.GetComponent<CombatMovePlayer>();
        if (!combat)
            combat = attacker.gameObject.AddComponent<CombatMovePlayer>();

        var cc = attacker.GetComponent<CharacterController>();

        FaceTarget(attacker.transform, target);

        if (stance
            && stance.CurrentStance != PlayerStanceController.StanceMode.Combat
            && !stance.IsSwitching)
        {
            if (!stance.TryToggleStance())
            {
                Debug.LogWarning("[CombatEngage] 无法进入战斗姿态。");
                yield break;
            }
        }

        var timeout = Time.time + 5f;
        while (stance && (stance.IsSwitching || stance.CurrentStance != PlayerStanceController.StanceMode.Combat))
        {
            if (Time.time > timeout || !target)
            {
                Debug.LogWarning("[CombatEngage] 等待进入战斗姿态超时。");
                yield break;
            }

            FaceTarget(attacker.transform, target);
            yield return null;
        }

        // Close distance — UI attack used to swing in place and miss entirely.
        var stopDist = CombatWeaponReach.Evaluate(attacker.gameObject).engageStop;
        if (stopDist < 0.5f)
            stopDist = MeleeStopDistance;

        var chaseDeadline = Time.time + 3.5f;
        while (target && Time.time < chaseDeadline)
        {
            var flat = FlatDelta(attacker.transform.position, target.position);
            var dist = flat.magnitude;
            if (dist <= stopDist)
                break;

            if (dist > MeleeMaxChaseDistance)
            {
                Debug.LogWarning($"[CombatEngage] 目标过远 ({dist:0.0}m)，取消追击。");
                yield break;
            }

            FaceTarget(attacker.transform, target);
            var step = flat.normalized * MeleeMoveSpeed;
            if (cc && cc.enabled)
                cc.SimpleMove(step);
            else
                attacker.transform.position += step * Time.deltaTime;

            yield return null;
        }

        if (!target)
            yield break;

        FaceTarget(attacker.transform, target);
        yield return null;

        // 贴脸：先拉开再动手。
        if (CombatDisengagePolicy.IsTooCloseToFight(attacker.gameObject, target))
            yield return CreateEngageSpace(attacker, target);

        // Start stationary combat-sim on NPC if present.
        var sim = target.GetComponent<CombatSimOpponent>()
                  ?? target.GetComponentInParent<CombatSimOpponent>();
        if (!sim)
        {
            Debug.LogWarning(
                $"[CombatEngage] 目标 '{target.name}' 没有 CombatSimOpponent，不会还手。" +
                "请选中 NPC → Game/Combat/Strip Player Control From Selected NPC（或 Add CombatSimOpponent）。",
                target);
        }
        else if (sim && sim.autoStartOnPlayerEngage)
            sim.BeginSession(attacker);

        // Telegraph NPC so they can defend/dodge this engage swing.
        var attackerBrain = attacker.GetComponent<CombatBrain>();
        if (!attackerBrain)
            attackerBrain = attacker.gameObject.AddComponent<CombatBrain>();
        attackerBrain.NotifyEngageAttack(target);

        if (!combat.PlayLightAttack())
            Debug.LogWarning("[CombatEngage] PlayLightAttack 失败（检查战斗姿态 / 武器招式配置）。");
    }

    static IEnumerator CreateEngageSpace(PlayerController attacker, Transform target)
    {
        if (!attacker || !target)
            yield break;

        var moves = attacker.GetComponent<CombatMovePlayer>()
                    ?? attacker.gameObject.AddComponent<CombatMovePlayer>();
        var enduro = attacker.GetComponent<CombatEndurance>();
        var motor = attacker.GetComponent<CombatMotor>()
                    ?? attacker.gameObject.AddComponent<CombatMotor>();

        var away = FlatDelta(target.position, attacker.transform.position);
        if (away.sqrMagnitude < 0.01f)
            away = -attacker.transform.forward;
        away.Normalize();
        attacker.transform.rotation = Quaternion.LookRotation(-away, Vector3.up);

        var canRoll = CombatDisengagePolicy.AllowsRollOrDodgeSpace(attacker.gameObject)
                      && (enduro == null || enduro.CanAfford(CombatEndurance.ActionKind.Roll));

        if (canRoll && moves.Play("melee.roll.back"))
        {
            if (!motor.IsBusy)
                motor.PlayRollFromSlot("melee.roll.back");
            enduro?.Spend(CombatEndurance.ActionKind.Roll);
            yield return new WaitForSeconds(0.55f);
            yield break;
        }

        var ideal = CombatDisengagePolicy.IdealFightDistance(attacker.gameObject);
        var dest = target.position + away * ideal;
        dest.y = attacker.transform.position.y;
        attacker.SetDestination(dest);

        var deadline = Time.time + 2.2f;
        while (attacker && target && Time.time < deadline)
        {
            if (!CombatDisengagePolicy.IsTooCloseToFight(attacker.gameObject, target))
                break;
            yield return null;
        }

        attacker.CancelMovement();
    }

    static Vector3 FlatDelta(Vector3 from, Vector3 to)
    {
        var d = to - from;
        d.y = 0f;
        return d;
    }

    static void FaceTarget(Transform self, Transform target)
    {
        if (!self || !target)
            return;

        var flat = FlatDelta(self.position, target.position);
        if (flat.sqrMagnitude < 0.001f)
            return;

        self.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
    }
}
