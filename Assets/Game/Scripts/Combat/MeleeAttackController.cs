using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Opens a melee strike window on anim Hit events and sweeps active weapon/limb capsules.
/// Also applies a locked-target proximity assist for UI-directed attacks.
/// </summary>
public class MeleeAttackController : MonoBehaviour
{
    [Header("Window")]
    [Tooltip("How long each Hit event keeps the sweep active.")]
    public float hitWindowDuration = 0.22f;

    [Tooltip("Samples along the motion between last frame and this frame.")]
    [Range(2, 8)]
    public int sweepSamples = 5;

    [Header("Locked target assist")]
    [Tooltip("If CombatEngageService has a target, hit when blade/chest are within this range.")]
    public float lockedTargetReach = 2.2f;

    [Header("Damage (MVP)")]
    public float baseDamage = 12f;
    public float strengthScale = 1.2f;
    public float proficiencyScale = 1.5f;
    public float toughnessScale = 0.8f;

    [Header("Debug")]
    public bool debugDraw = true;

    HeroWeaponVisual _weapons;
    HeroCombatProficiency _proficiency;
    MartialArtsLimbHitboxes _limbs;
    readonly HashSet<CombatHealth> _hitThisWindow = new HashSet<CombatHealth>();
    readonly Collider[] _overlapBuffer = new Collider[32];
    readonly List<MeleeSweepSource> _sources = new List<MeleeSweepSource>(8);

    float _windowEndsAt = -1f;
    int _strikeId;
    int _lastHitFrame = -1;

    public bool IsWindowOpen => Time.time <= _windowEndsAt;

    void Awake()
    {
        _weapons = GetComponent<HeroWeaponVisual>();
        _proficiency = GetComponent<HeroCombatProficiency>();
        _limbs = GetComponent<MartialArtsLimbHitboxes>();
        if (!_limbs)
            _limbs = gameObject.AddComponent<MartialArtsLimbHitboxes>();
    }

    void FixedUpdate()
    {
        if (!IsWindowOpen)
            return;

        SweepActiveSources();
        TryHitLockedTarget();
    }

    /// <summary>Called from Warrior / RPG animation Hit events.</summary>
    public void NotifyHitEvent()
    {
        if (_lastHitFrame == Time.frameCount)
            return;
        _lastHitFrame = Time.frameCount;

        _strikeId++;
        _hitThisWindow.Clear();
        _windowEndsAt = Time.time + hitWindowDuration;

        CollectActiveSources(_sources);
        for (var i = 0; i < _sources.Count; i++)
            _sources[i]?.ResetPrevious();

        SweepActiveSources();
        TryHitLockedTarget();
    }

    void SweepActiveSources()
    {
        CollectActiveSources(_sources);
        for (var i = 0; i < _sources.Count; i++)
        {
            var source = _sources[i];
            if (!source || !source.contributesToMelee)
                continue;

            SweepSource(source);
            source.CapturePrevious();
        }
    }

    void CollectActiveSources(List<MeleeSweepSource> into)
    {
        into.Clear();

        if (_weapons)
            _weapons.CollectDrawnMeleeSweepSources(into);

        if (into.Count == 0 && _limbs)
            _limbs.CollectActiveSources(into);
    }

    void SweepSource(MeleeSweepSource source)
    {
        source.TryGetSweepSegment(out var rootA, out var tipA, out var rootB, out var tipB);
        var samples = Mathf.Max(2, sweepSamples);
        // CombatHurt + Default (in case hurtbox layer failed to assign).
        var mask = CombatLayers.HurtMask;
        var defaultLayer = LayerMask.NameToLayer("Default");
        if (defaultLayer >= 0)
            mask |= 1 << defaultLayer;

        var radius = Mathf.Max(0.12f, source.radius);

        for (var s = 0; s < samples; s++)
        {
            var t = samples == 1 ? 1f : s / (float)(samples - 1);
            var root = Vector3.Lerp(rootA, rootB, t);
            var tip = Vector3.Lerp(tipA, tipB, t);
            if ((tip - root).sqrMagnitude < 0.0001f)
                tip = root + transform.forward * 0.35f;

            var count = Physics.OverlapCapsuleNonAlloc(
                root, tip, radius, _overlapBuffer, mask, QueryTriggerInteraction.Collide);

            for (var i = 0; i < count; i++)
                TryRegisterColliderHit(_overlapBuffer[i], Vector3.Lerp(root, tip, 0.5f));

            if (debugDraw)
                Debug.DrawLine(root, tip, Color.red, 0.08f);
        }
    }

    /// <summary>
    /// UI-directed attacks: if we have a CurrentTarget, hit when close enough during the window.
    /// Covers cases where auto-fit blade capsule misses the body.
    /// </summary>
    void TryHitLockedTarget()
    {
        var health = CombatEngageService.GetTargetHealth();
        if (!health || health.IsDead)
            return;

        if (health.transform == transform)
            return;

        if (!CanDamage(health.gameObject))
            return;

        if (_hitThisWindow.Contains(health))
            return;

        var chest = health.transform.position + Vector3.up * 0.9f;
        var best = float.MaxValue;

        CollectActiveSources(_sources);
        if (_sources.Count == 0)
        {
            best = FlatDistance(transform.position, health.transform.position);
        }
        else
        {
            for (var i = 0; i < _sources.Count; i++)
            {
                var src = _sources[i];
                if (!src || !src.contributesToMelee)
                    continue;

                best = Mathf.Min(best, Vector3.Distance(src.TipWorld, chest));
                best = Mathf.Min(best, Vector3.Distance(src.RootWorld, chest));
                best = Mathf.Min(best, Vector3.Distance(Vector3.Lerp(src.RootWorld, src.TipWorld, 0.5f), chest));
            }
        }

        if (best > EffectiveHitAssist())
            return;

        RegisterHit(health, chest);
    }

    float EffectiveHitAssist()
    {
        var reach = CombatWeaponReach.Evaluate(gameObject).hitAssist;
        return reach > 0.5f ? reach : lockedTargetReach;
    }

    void TryRegisterColliderHit(Collider col, Vector3 approxPoint)
    {
        if (!col)
            return;

        var hurt = col.GetComponentInParent<CombatHurtbox>();
        var health = hurt && hurt.Health
            ? hurt.Health
            : col.GetComponentInParent<CombatHealth>();

        if (!health)
            return;

        if (health.transform == transform)
            return;

        if (!CanDamage(health.gameObject))
            return;

        RegisterHit(health, approxPoint);
    }

    void RegisterHit(CombatHealth health, Vector3 hitPoint)
    {
        if (!_hitThisWindow.Add(health))
            return;

        var brain = health.GetComponent<CombatBrain>()
                    ?? health.GetComponentInParent<CombatBrain>();
        // Pending exchange: resolve on contact so block shudder / hit react is instant.
        if (brain && brain.TryContactResolve(gameObject))
            return;

        if (brain && brain.ShouldIgnoreMeleeHitFrom(gameObject))
            return;

        var damage = ComputeDamage(health);
        if (_proficiency && CombatDecisionMath.RollCrit(_proficiency, out var critChance))
        {
            damage *= 1.5f;
            if (debugDraw)
                Debug.Log($"[Melee] Crit x1.5 p={critChance:0%} → {damage:0.#}", this);
        }

        health.ApplyDamage(damage, gameObject, hitPoint);
    }

    static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    bool CanDamage(GameObject target)
    {
        if (!target)
            return false;

        if (GameTags.IsTeammate(gameObject) && GameTags.IsTeammate(target))
            return false;

        return true;
    }

    float ComputeDamage(CombatHealth defender)
    {
        var strength = _proficiency ? _proficiency.GetAttributeLevel(BodyAttributeType.Strength) : 1f;
        var toughness = 1f;
        var defProf = defender.GetComponent<HeroCombatProficiency>();
        if (defProf)
            toughness = defProf.GetAttributeLevel(BodyAttributeType.Toughness);

        ResolveAttackerWeapon(
            _weapons, _proficiency,
            out var weaponType, out var weaponLevel, out var weaponAttack, out var armorPen);

        var raw = baseDamage + weaponAttack + strength * strengthScale + weaponLevel * proficiencyScale;
        raw = CombatWeaponDamage.ScaleRawDamage(raw, weaponType, weaponLevel);

        var defenderWeaponDefense = 0f;
        var defWeapons = defender.GetComponent<HeroWeaponVisual>();
        if (defWeapons)
        {
            if (defWeapons.equippedRight)
                defenderWeaponDefense += Mathf.Max(0f, defWeapons.equippedRight.defense);
            if (defWeapons.equippedLeft)
                defenderWeaponDefense += Mathf.Max(0f, defWeapons.equippedLeft.defense);
        }

        var mitigation = toughness * toughnessScale + defenderWeaponDefense;
        if (armorPen > 0.001f)
            mitigation *= 1f - Mathf.Clamp01(armorPen);

        var mitigated = raw - mitigation;
        return Mathf.Max(1f, mitigated);
    }

    static void ResolveAttackerWeapon(
        HeroWeaponVisual weapons,
        HeroCombatProficiency proficiency,
        out WeaponProficiencyType weaponType,
        out float weaponLevel,
        out float weaponAttack,
        out float armorPen)
    {
        weaponType = WeaponProficiencyType.MartialArts;
        weaponLevel = proficiency ? proficiency.GetWeaponLevel(WeaponProficiencyType.MartialArts) : 1f;
        weaponAttack = 0f;
        armorPen = 0f;

        SyntyWeaponItemData weapon = null;
        if (weapons && weapons.equippedRight
            && !MeleeSweepDefaults.IsRangedOrNonMelee(weapons.equippedRight.category))
            weapon = weapons.equippedRight;
        else if (weapons && weapons.equippedLeft
                 && !MeleeSweepDefaults.IsRangedOrNonMelee(weapons.equippedLeft.category)
                 && weapons.equippedLeft.category != WeaponCategory.Shield)
            weapon = weapons.equippedLeft;

        if (!weapon)
            return;

        weaponType = weapon.proficiencyType;
        weaponLevel = proficiency ? proficiency.GetWeaponLevel(weaponType) : 1f;
        weaponAttack = Mathf.Max(0f, weapon.attack);
        armorPen = Mathf.Clamp01(weapon.armorPenetration);
    }
}
