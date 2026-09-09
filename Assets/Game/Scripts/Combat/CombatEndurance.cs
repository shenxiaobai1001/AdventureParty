using UnityEngine;

/// <summary>
/// Fight endurance (战斗耐力): paces offense and forces disengage when depleted.
/// Max / regen / cost scale lightly with Strength, Toughness, Agility.
/// </summary>
public class CombatEndurance : MonoBehaviour
{
    public enum ActionKind
    {
        LightAttack,
        Dodge,
        Roll,
        DashAttack,
        BlockAbsorb,
    }

    [Header("Base (before attributes)")]
    [SerializeField] float baseMax = 33f;
    [SerializeField] float baseRegenPerSecond = 14f;
    [SerializeField] float movingRegenMultiplier = 1.35f;

    [Header("Attribute scales")]
    [SerializeField] float maxPerBodyPoint = 0.75f;
    [SerializeField] float regenPerAgility = 0.7f;
    [SerializeField] float regenPerStrength = 0.2f;
    [SerializeField] float regenPerToughness = 0.25f;
    [SerializeField] float costReducePerToughness = 0.008f;

    [Header("Costs")]
    [SerializeField] float costLightAttack = 16f;
    [SerializeField] float costDodge = 20f;
    [SerializeField] float costRoll = 26f;
    [SerializeField] float costDashAttack = 28f;
    [SerializeField] float costBlockAbsorb = 12f;

    [Header("Thresholds")]
    [Tooltip("Below this ratio, brain prefers kite/dodge and skips attacks.")]
    [SerializeField] float lowRatio = 0.22f;

    [Header("Debug")]
    public bool debugLog;

    HeroCombatProficiency _proficiency;
    PlayerStanceController _stance;
    PlayerController _player;
    float _current;
    float _spendLockUntil;
    bool _inCombatContext;

    public float Current => _current;
    public float Max { get; private set; } = 100f;
    public float Ratio => Max > 0.01f ? _current / Max : 0f;
    public bool IsLow => Ratio <= lowRatio;
    public bool IsEmpty => _current <= 0.5f;
    public bool ShouldShowBar => _inCombatContext || Ratio < 0.98f;

    public event System.Action<CombatEndurance> Changed;

    void Awake()
    {
        // Scene instances keep old SerializeField defaults until reset — migrate prior kits.
        // Max kit ~33; regen restored to full ~14 (migrate halved 7 kit).
        if (Mathf.Abs(baseMax - 100f) < 0.1f || Mathf.Abs(baseMax - 16.5f) < 0.1f)
            baseMax = 33f;
        if (Mathf.Abs(maxPerBodyPoint - 2.2f) < 0.05f || Mathf.Abs(maxPerBodyPoint - 0.375f) < 0.02f)
            maxPerBodyPoint = 0.75f;
        if (Mathf.Abs(baseRegenPerSecond - 7f) < 0.1f)
            baseRegenPerSecond = 14f;
        if (Mathf.Abs(regenPerAgility - 0.35f) < 0.02f)
            regenPerAgility = 0.7f;
        if (Mathf.Abs(regenPerStrength - 0.1f) < 0.02f)
            regenPerStrength = 0.2f;
        if (Mathf.Abs(regenPerToughness - 0.125f) < 0.02f)
            regenPerToughness = 0.25f;

        _proficiency = GetComponent<HeroCombatProficiency>();
        _stance = GetComponent<PlayerStanceController>();
        _player = GetComponent<PlayerController>();
        RecalculateMax(fillToMax: true);
    }

    void Update()
    {
        RecalculateMax(fillToMax: false);
        UpdateCombatContext();
        TickRegen(Time.deltaTime);
    }

    public void SetCombatContext(bool active)
    {
        _inCombatContext = active;
        Changed?.Invoke(this);
    }

    void UpdateCombatContext()
    {
        var inStance = _stance && _stance.CurrentStance == PlayerStanceController.StanceMode.Combat;
        var brain = GetComponent<CombatBrain>();
        var simActive = brain && brain.HasPendingSignal;
        var hasTarget = CombatEngageService.CurrentTarget != null;

        var next = inStance || simActive || hasTarget;
        if (!next && Ratio < 0.99f && _inCombatContext)
            next = true; // keep bar while recovering after leaving combat
        if (!inStance && !simActive && !hasTarget && Ratio >= 0.99f)
            next = false;

        if (next != _inCombatContext)
        {
            _inCombatContext = next;
            Changed?.Invoke(this);
        }
    }

    public void RecalculateMax(bool fillToMax)
    {
        var str = _proficiency ? _proficiency.GetAttributeLevel(BodyAttributeType.Strength) : 1f;
        var tough = _proficiency ? _proficiency.GetAttributeLevel(BodyAttributeType.Toughness) : 1f;
        var agi = _proficiency ? _proficiency.GetAttributeLevel(BodyAttributeType.Agility) : 1f;
        var bodySum = str + tough + agi;

        var newMax = baseMax + bodySum * maxPerBodyPoint;
        if (Mathf.Abs(newMax - Max) > 0.01f)
        {
            var ratio = Max > 0.01f ? _current / Max : 1f;
            Max = newMax;
            _current = fillToMax ? Max : Mathf.Clamp(ratio * Max, 0f, Max);
            Changed?.Invoke(this);
        }
        else if (fillToMax)
        {
            Max = newMax;
            _current = Max;
            Changed?.Invoke(this);
        }
    }

    public float GetCost(ActionKind kind)
    {
        float raw;
        switch (kind)
        {
            case ActionKind.Dodge: raw = costDodge; break;
            case ActionKind.Roll: raw = costRoll; break;
            case ActionKind.DashAttack: raw = costDashAttack; break;
            case ActionKind.BlockAbsorb: raw = costBlockAbsorb; break;
            default: raw = costLightAttack; break;
        }

        var tough = _proficiency ? _proficiency.GetAttributeLevel(BodyAttributeType.Toughness) : 1f;
        var reduce = Mathf.Clamp01(tough * costReducePerToughness);
        return Mathf.Max(4f, raw * (1f - reduce));
    }

    /// <summary>
    /// Gate only — does not mutate.
    /// Dodge requires the full cost (no half-stamina evade); other actions keep a soft 50% floor.
    /// </summary>
    public bool CanAfford(ActionKind kind)
    {
        var cost = GetCost(kind);
        if (kind == ActionKind.Dodge)
            return _current >= cost - 0.01f;
        return _current >= cost * 0.5f;
    }

    /// <summary>True if spending <paramref name="kind"/> would leave ratio at or below <paramref name="ratioThreshold"/>.</summary>
    public bool WouldDropToOrBelow(ActionKind kind, float ratioThreshold)
    {
        if (Max < 0.01f)
            return true;
        var after = Mathf.Max(0f, _current - GetCost(kind));
        return after / Max <= ratioThreshold;
    }

    /// <summary>Gate only — does not mutate. Prefer this before playing an anim.</summary>
    public bool TrySpend(ActionKind kind)
    {
        if (!CanAfford(kind))
            return false;
        Spend(kind);
        return true;
    }

    /// <summary>Deduct after the action/anim has started (correct presentation order).</summary>
    public void Spend(ActionKind kind)
    {
        var cost = GetCost(kind);
        var spend = Mathf.Min(_current, cost);
        _current = Mathf.Max(0f, _current - spend);
        _spendLockUntil = Time.time + 0.12f;
        Changed?.Invoke(this);

        if (debugLog)
            Debug.Log($"[CombatEndurance] {name} -{spend:0.#} ({kind}) → {_current:0.#}/{Max:0.#}");
    }

    public void SetCurrentRatio(float ratio)
    {
        _current = Mathf.Clamp01(ratio) * Max;
        Changed?.Invoke(this);
    }

    void TickRegen(float dt)
    {
        if (Time.time < _spendLockUntil)
            return;

        if (_current >= Max - 0.01f)
            return;

        // Holding weapon / in combat: recover quickly. Moving recovers faster.
        var str = _proficiency ? _proficiency.GetAttributeLevel(BodyAttributeType.Strength) : 1f;
        var tough = _proficiency ? _proficiency.GetAttributeLevel(BodyAttributeType.Toughness) : 1f;
        var agi = _proficiency ? _proficiency.GetAttributeLevel(BodyAttributeType.Agility) : 1f;

        var regen = baseRegenPerSecond
                    + agi * regenPerAgility
                    + str * regenPerStrength
                    + tough * regenPerToughness;

        var moving = _player && !_player.IsStandingStill;
        if (moving)
            regen *= movingRegenMultiplier;

        // Outside combat stance, still allow slow top-up if bar visible mid-fight recovery.
        if (_stance && _stance.CurrentStance != PlayerStanceController.StanceMode.Combat && !_inCombatContext)
            regen *= 0.35f;

        var before = _current;
        _current = Mathf.Min(Max, _current + regen * dt);
        if (Mathf.Abs(_current - before) > 0.05f)
            Changed?.Invoke(this);
    }
}
