using System.Collections;
using UnityEngine;

/// <summary>
/// Combat decision brain: attribute-driven notice → intent → agility timing → resolve
/// (crush / perfect defense). Offense desire gates attacks. Endurance conserve still applies.
/// </summary>
public class CombatBrain : MonoBehaviour
{
    [Header("Auto play")]
    public bool autoDecide = true;

    [Header("Manual override (optional)")]
    public KeyCode defendKey = KeyCode.Mouse1;
    public KeyCode dodgeKey = KeyCode.LeftShift;
    public KeyCode attackKey = KeyCode.Mouse0;
    public bool enableManualKeys;

    [Header("Tuning")]
    public float attackCooldown = 1.1f;
    public float staggerSeconds = 0.7f;
    public float defendDamageFactor = 0.15f;
    public float crushBreakBonus = 0.25f;
    public float kiteBackSpeed = 3.2f;
    public float kiteDuration = 0.55f;

    [Header("Attack range (AI)")]
    [Tooltip("Fallback if CombatWeaponReach fails. Prefer stance/weapon table.")]
    public float meleeAttackRange = 1.55f;
    [Tooltip("Fallback dash band upper.")]
    public float dashAttackRange = 4.2f;
    [Tooltip("How often to re-check while closing distance.")]
    public float approachRecheckSeconds = 0.12f;
    [Tooltip("If only this far past melee range, walk in instead of dash (stops flash-in attacks).")]
    public float tinyGapApproachOnly = 0.7f;

    [Header("Endurance conserve")]
    [Tooltip("If the next light attack would leave ratio at/below this, disengage and wait.")]
    [SerializeField] float conserveBelowRatio = 0.25f;
    [Tooltip("Resume offense only after endurance recovers above this.")]
    [SerializeField] float resumeAboveRatio = 0.5f;
    [Tooltip("While recovering, walk away if closer than melee * this.")]
    [SerializeField] float recoverKeepDistanceMul = 2.1f;

    [Header("Incoming attack telegraph (to target)")]
    [SerializeField] float outgoingTelegraphSeconds = 0.55f;
    [SerializeField] float outgoingReactWindowSeconds = 0.45f;
    [Tooltip("Follow-up light attack delay while combo window is open.")]
    [SerializeField] float comboFollowupSeconds = 0.48f;

    [Header("Debug")]
    [Tooltip("Print decision changes: 攻击 / 防御 / 闪避 / 突进 / 靠近 / 拉开 etc.")]
    public bool debugLog = true;

    CombatSimAttackSignal _pending;
    CombatBrainIntent _committedIntent;
    float _nextAttackAt;
    float _staggerUntil;
    bool _resolving;
    bool _defenseAnimPlaying;
    string _lastDecisionLogged = "";

    // QA / sim-queue overrides
    CombatBrainIntent? _forceNextDefenseIntent;
    bool? _forceNextResolveSuccess;
    bool _offensePaused;
    bool _defenseOnly;
    bool _recoveringEndurance;
    /// <summary>After exiting recover, allow attacks even if next hit WouldDrop — until ratio ≤ conserve again.</summary>
    bool _fightThroughConserve;
    float _nextRecoverKiteAt;
    float _attackSpeedPenaltyUntil;
    float _poseReadyAt;
    /// <summary>True after notice/timing/commit for this pending signal — stops Update from re-picking 防/闪.</summary>
    bool _reactionDecided;
    string _lastDecisionLabel = "";

    HeroCombatProficiency _proficiency;
    CombatMovePlayer _moves;
    PlayerStanceController _stance;
    PlayerController _player;
    CombatHealth _health;
    CombatEndurance _endurance;
    CombatMotor _motor;

    public bool HasPendingSignal => _pending != null && !_pending.IsExpired;
    public CombatSimAttackSignal PendingSignal => _pending;
    public bool IsStaggered => Time.time < _staggerUntil;
    public bool IsResolving => _resolving;
    public CombatBrainIntent CommittedIntent => _committedIntent;
    public string LastDecisionLabel => _lastDecisionLabel;
    public bool OffensePaused => _offensePaused;
    public bool IsRecoveringEndurance => _recoveringEndurance;
    public bool DefenseOnly => _defenseOnly;

    public event System.Action<string> DecisionLogged;

    /// <summary>Log only when the decision label changes (avoids approach spam every frame).</summary>
    void LogDecision(string decision, string detail = null)
    {
        var label = string.IsNullOrEmpty(detail) ? decision : $"{decision} ({detail})";
        _lastDecisionLabel = label;
        DecisionLogged?.Invoke(label);

        if (!debugLog)
            return;

        var key = string.IsNullOrEmpty(detail) ? decision : decision + "|" + detail;
        if (key == _lastDecisionLogged)
            return;

        _lastDecisionLogged = key;
        Debug.Log($"[决策] {name} → {label}");
    }

    /// <summary>Always print (攻击/闪避等瞬时动作每次都要看见).</summary>
    void LogDecisionNow(string decision, string detail = null)
    {
        _lastDecisionLogged = "";
        LogDecision(decision, detail);
    }

    // ── QA hooks for CombatSim queue ──────────────────────────────────────

    public void ForceNextDefenseIntent(CombatBrainIntent intent)
    {
        if (intent == CombatBrainIntent.Defend || intent == CombatBrainIntent.Dodge)
            _forceNextDefenseIntent = intent;
        else
            _forceNextDefenseIntent = null;
    }

    public void ForceNextResolveSuccess(bool success) => _forceNextResolveSuccess = success;

    public void ClearForceOverrides()
    {
        _forceNextDefenseIntent = null;
        _forceNextResolveSuccess = null;
    }

    public void SetOffensePaused(bool paused) => _offensePaused = paused;

    public void ClearStagger() => _staggerUntil = 0f;

    public void ResetForSimCue()
    {
        ClearStagger();
        ClearForceOverrides();
        _nextAttackAt = 0f;
        _recoveringEndurance = false;
        _fightThroughConserve = false;
        _player?.CancelMovement();
        _motor?.Cancel();
        if (_endurance)
        {
            _endurance.RecalculateMax(fillToMax: true);
            _endurance.SetCombatContext(true);
        }
    }

    public void DrainEnduranceForKiteTest()
    {
        _endurance?.SetCurrentRatio(0f);
        _recoveringEndurance = false;
        _fightThroughConserve = false;
    }

    public bool DecisionContains(string keyword)
    {
        if (string.IsNullOrEmpty(keyword))
            return true;
        return !string.IsNullOrEmpty(_lastDecisionLabel)
               && _lastDecisionLabel.IndexOf(keyword, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    void Awake()
    {
        // NPCs: defense/dodge only — offense stays on CombatSimOpponent.
        if (GameTags.IsHostileOrNpc(gameObject))
        {
            EnableNpcDefense();
            BindComponents();
            return;
        }

        BindComponents();
    }

    void BindComponents()
    {
        _proficiency = GetComponent<HeroCombatProficiency>();
        if (!_proficiency)
            _proficiency = gameObject.AddComponent<HeroCombatProficiency>();

        _moves = GetComponent<CombatMovePlayer>();
        _stance = GetComponent<PlayerStanceController>();
        _player = GetComponent<PlayerController>();
        _health = GetComponent<CombatHealth>();
        _endurance = GetComponent<CombatEndurance>();
        if (!_endurance)
            _endurance = gameObject.AddComponent<CombatEndurance>();
        if (!GetComponent<CombatEnduranceBar>())
            gameObject.AddComponent<CombatEnduranceBar>();

        _motor = GetComponent<CombatMotor>();
        if (!_motor)
            _motor = gameObject.AddComponent<CombatMotor>();
    }

    /// <summary>Enable auto defend/dodge for NPC (no auto offense).</summary>
    public void EnableNpcDefense()
    {
        _defenseOnly = true;
        autoDecide = true;
        enableManualKeys = false;
        enabled = true;
        if (!_motor)
            _motor = GetComponent<CombatMotor>() ?? gameObject.AddComponent<CombatMotor>();
    }

    void Update()
    {
        if (!enabled)
            return;

        if (IsStaggered || _resolving)
        {
            if (IsStaggered)
                LogDecision("硬直");
            return;
        }

        if (_pending != null)
        {
            if (_pending.IsExpired)
            {
                StartCoroutine(ResolveIncoming(_pending, _committedIntent));
                return;
            }

            if (enableManualKeys)
                PollManualIntent();
            else if (autoDecide
                     && !_reactionDecided
                     && _committedIntent == CombatBrainIntent.None
                     && _pending.IsInReactWindow)
                CommitIntent(ChooseDefenseIntent(_pending));

            return;
        }

        if (IsStaggered)
            return;

        // NPC brain only reacts to incoming signals (handled above).
        if (_defenseOnly)
            return;

        // Idle / non-combat: never auto-attack or kite (stops NPC clones / idle heroes sliding).
        if (!IsInActiveCombat())
        {
            _recoveringEndurance = false;
            return;
        }

        if (_offensePaused)
            return;

        if (_recoveringEndurance)
        {
            TickEnduranceRecovery();
            return;
        }

        if (_fightThroughConserve && _endurance && _endurance.Ratio <= conserveBelowRatio)
            _fightThroughConserve = false;

        // Don't break an open light-attack string for conserve — finish 2/3 then recover.
        if (!_fightThroughConserve
            && !(_moves && _moves.IsComboWindowOpen)
            && _endurance
            && autoDecide
            && Time.time >= _nextAttackAt
            && _endurance.WouldDropToOrBelow(CombatEndurance.ActionKind.LightAttack, conserveBelowRatio))
        {
            EnterEnduranceRecovery("下次攻击将耗至1/4以下");
            return;
        }

        // Already low / empty: same recovery path (walk wait, not flash re-engage).
        if (!_fightThroughConserve && _endurance && (_endurance.IsLow || _endurance.IsEmpty))
        {
            if (autoDecide && Time.time >= _nextAttackAt)
                EnterEnduranceRecovery("耐力过低");
            return;
        }

        if (enableManualKeys && Input.GetKeyDown(attackKey))
        {
            TryPlayerAttack();
            return;
        }

        if (autoDecide && Time.time >= _nextAttackAt)
            TryPlayerAttack();
    }

    bool IsInActiveCombat()
    {
        if (HasPendingSignal)
            return true;

        var target = CombatEngageService.CurrentTarget;
        if (target && target != transform && !target.IsChildOf(transform))
            return true;

        return false;
    }

    /// <summary>
    /// Blade/limb contact: resolve the pending exchange immediately (block shudder / hit / break)
    /// instead of waiting ~telegraphSeconds. Returns true if this brain owned the exchange.
    /// </summary>
    public bool TryContactResolve(GameObject attacker)
    {
        if (_pending == null || _resolving)
            return false;

        var src = _pending.AttackerGameObject;
        if (attacker && src && src != attacker)
            return false;

        var signal = _pending;
        var intent = _committedIntent;
        _pending = null;
        signal.ForceResolveNow();
        StartCoroutine(ResolveIncoming(signal, intent));
        return true;
    }

    public void ApplyAttackSpeedPenalty(float seconds = 1.25f)
    {
        _attackSpeedPenaltyUntil = Mathf.Max(_attackSpeedPenaltyUntil, Time.time + Mathf.Max(0.2f, seconds));
        LogDecisionNow("攻速惩罚", $"{seconds:0.##}s");
    }

    float AttackIntervalMul => Time.time < _attackSpeedPenaltyUntil ? 1.5f : 1f;

    public void ReceiveAttackSignal(CombatSimAttackSignal signal)
    {
        if (signal == null)
            return;

        // Out of the attacker's melee reach → ignore (no block pose, no deferred sim damage).
        if (IsOutsideAttackerReach(signal))
        {
            var atk = signal.attackerRoot ? signal.attackerRoot : (signal.source ? signal.source.transform : null);
            var dist = atk ? FlatDistanceTo(atk) : -1f;
            LogDecisionNow("过远", $"来招够不着 dist={dist:0.00}m");
            return;
        }

        _pending = signal;
        _committedIntent = CombatBrainIntent.None;
        _defenseAnimPlaying = false;
        _reactionDecided = false;
        _poseReadyAt = 0f;
        _endurance?.SetCombatContext(true);
        LogDecisionNow("收到来招", $"dmg={signal.rawDamage:0.#} 窗={signal.reactWindowSeconds:0.##}s");

        if (!autoDecide || enableManualKeys)
            return;

        // QA force path — still needs endurance for dodge.
        if (_forceNextDefenseIntent.HasValue)
        {
            CommitIntent(ChooseDefenseIntent(signal));
            _reactionDecided = true;
            return;
        }

        // §5 意图层：感知 → 察觉；再选防/闪；灵巧 → 能否摆出。
        if (!CombatDecisionMath.RollNotice(_proficiency, signal.attackerStats, out var noticeChance))
        {
            _reactionDecided = true; // 未察觉：禁止 Update 再自动防/闪
            LogDecisionNow("未察觉", $"感知检定失败 p={noticeChance:0%}");
            return; // intent None → 挨打
        }

        var pick = CombatDecisionMath.ChooseDefendOrDodge(
            _proficiency, gameObject, _endurance, out var pickReason);

        if (!CombatDecisionMath.RollPoseTiming(
                _proficiency,
                signal.attackerStats,
                signal.TimeUntilResolve,
                out var timingChance))
        {
            _reactionDecided = true;
            LogDecisionNow("来不及", $"{pickReason} 但灵巧摆姿失败 p={timingChance:0%}");
            return; // 判到了却摆不出来
        }

        LogDecisionNow("反应", $"{pickReason} (察觉p={noticeChance:0%})");
        CommitIntent(pick);
        _reactionDecided = true;
    }

    void PollManualIntent()
    {
        if (Input.GetKeyDown(defendKey))
            CommitIntent(CombatBrainIntent.Defend);
        else if (Input.GetKeyDown(dodgeKey))
            CommitIntent(CombatBrainIntent.Dodge);
    }

    void CommitIntent(CombatBrainIntent intent)
    {
        if (intent == CombatBrainIntent.None || _committedIntent == intent)
            return;

        _committedIntent = intent;

        // Play reaction immediately on telegraph — not only at resolve.
        if (intent == CombatBrainIntent.Defend)
        {
            EnsureCombatStance();
            PlayDefendPose();
            _defenseAnimPlaying = true;
            _poseReadyAt = Time.time + (_moves
                ? _moves.PoseReadyDelayFor(CombatAnimSpeed.ActionKind.Defend)
                : CombatAnimSpeed.PoseReadyDelay(CombatAnimSpeed.ActionKind.Defend, CombatAnimSpeed.MinSpeed));
            LogDecisionNow("防御", $"门={_poseReadyAt - Time.time:0.00}s");
        }
        else if (intent == CombatBrainIntent.Dodge)
        {
            EnsureCombatStance();
            if (_endurance && !_endurance.CanAfford(CombatEndurance.ActionKind.Dodge))
            {
                // Fall back to block if too tired to dodge.
                _committedIntent = CombatBrainIntent.Defend;
                PlayDefendPose();
                _defenseAnimPlaying = true;
                _poseReadyAt = Time.time + (_moves
                    ? _moves.PoseReadyDelayFor(CombatAnimSpeed.ActionKind.Defend)
                    : 0.2f);
                LogDecisionNow("防御", "耐力不足，闪避改格挡");
                return;
            }

            var played = false;
            if (_moves)
            {
                played = _moves.Play("melee.dodge.back");
                if (!played)
                    played = _moves.PlayHitReact("melee.dodge.back");
            }

            // No clip → do not spend endurance or motor-slide (looked like "bar drops, no action").
            if (!played)
            {
                LogDecisionNow("防御", "闪避招式不可用，改格挡");
                _committedIntent = CombatBrainIntent.Defend;
                PlayDefendPose();
                _defenseAnimPlaying = true;
                _poseReadyAt = Time.time + 0.2f;
                return;
            }

            if (!_motor)
                _motor = GetComponent<CombatMotor>() ?? gameObject.AddComponent<CombatMotor>();
            if (!_motor.IsBusy)
                _motor.PlayDodgeFromSlot("melee.dodge.back");

            _endurance?.Spend(CombatEndurance.ActionKind.Dodge);
            _defenseAnimPlaying = true;
            _poseReadyAt = Time.time + (_moves
                ? _moves.PoseReadyDelayFor(CombatAnimSpeed.ActionKind.Dodge)
                : CombatAnimSpeed.PoseReadyDelay(CombatAnimSpeed.ActionKind.Dodge, CombatAnimSpeed.MinSpeed));
            LogDecisionNow("闪避", $"门={_poseReadyAt - Time.time:0.00}s spd={_moves.LastAnimSpeed:0.00}");
        }
    }

    CombatBrainIntent ChooseDefenseIntent(CombatSimAttackSignal signal)
    {
        if (_forceNextDefenseIntent.HasValue)
        {
            var forced = _forceNextDefenseIntent.Value;
            _forceNextDefenseIntent = null;
            if (forced == CombatBrainIntent.Dodge
                && _endurance
                && !_endurance.CanAfford(CombatEndurance.ActionKind.Dodge))
                return CombatBrainIntent.Defend;
            return forced;
        }

        return CombatDecisionMath.ChooseDefendOrDodge(
            _proficiency, gameObject, _endurance, out _);
    }

    bool RollDefenseSuccess(float successChance)
    {
        if (_forceNextResolveSuccess.HasValue)
        {
            var forced = _forceNextResolveSuccess.Value;
            _forceNextResolveSuccess = null;
            return forced;
        }

        return Random.value <= successChance;
    }

    IEnumerator ResolveIncoming(CombatSimAttackSignal signal, CombatBrainIntent intent)
    {
        _resolving = true;
        _pending = null;

        // Kited out during telegraph → whiff (drop guard, no damage).
        if (IsOutsideAttackerReach(signal))
        {
            EndDefendPose();
            LogDecisionNow("结算", "过远未中");
            _committedIntent = CombatBrainIntent.None;
            _defenseAnimPlaying = false;
            _resolving = false;
            yield break;
        }

        var result = CombatSimResolveResult.None;
        var atk = signal.attackerStats;
        var myStr = _proficiency.GetAttributeLevel(BodyAttributeType.Strength);
        var crush = CombatDecisionMath.EvaluateCrush(atk.strength, myStr);

        // 灵巧播速不够：门帧未到 → 防/闪判定作废（动画还没闪/防上）。
        if ((intent == CombatBrainIntent.Defend || intent == CombatBrainIntent.Dodge)
            && Time.time < _poseReadyAt)
        {
            LogDecisionNow("门帧未到", $"需再等 {_poseReadyAt - Time.time:0.00}s → 硬吃");
            intent = CombatBrainIntent.None;
            EndDefendPose();
            _defenseAnimPlaying = false;
        }

        // Snap reactions — no intentional delay before block shudder / hit.
        if (intent == CombatBrainIntent.Defend)
        {
            if (!_defenseAnimPlaying)
                PlayDefendPose();

            var successChance = CombatDecisionMath.DefendSuccessChance(_proficiency, atk);
            // 进攻碾压：显著降低格挡成功率，失败即破防。
            if (crush == CombatDecisionMath.CrushSide.Attacker)
                successChance = Mathf.Clamp01(successChance - crushBreakBonus - 0.2f);

            if (RollDefenseSuccess(successChance))
            {
                result = CombatSimResolveResult.DefendSuccess;

                if (_moves)
                    _moves.PlayBlockHitReact();
                else if (!_defenseAnimPlaying)
                    PlayDefendPose();

                _endurance?.Spend(CombatEndurance.ActionKind.BlockAbsorb);

                var perfect = CombatDecisionMath.RollPerfectDefense(_proficiency, crush, out var perfectSrc);
                if (perfect)
                {
                    // §5.2/5.3 完美防御：0 伤 + 对方攻速惩罚
                    ApplyPerfectDefensePenalty(signal);
                    LogDecisionNow("完美防御", perfectSrc);
                }
                else
                {
                    var chip = signal.rawDamage * defendDamageFactor;
                    if (chip > 0.5f)
                    {
                        _health?.ApplyDamage(
                            chip,
                            signal.AttackerGameObject,
                            transform.position,
                            playHitReact: false);
                    }
                }

                CombatSimXp.AwardDefendSuccess(_proficiency);

                yield return new WaitForSeconds(0.35f);
                EndDefendPose();
            }
            else
            {
                result = CombatSimResolveResult.DefendFail;
                var broke = crush == CombatDecisionMath.CrushSide.Attacker
                            || (_moves && _moves.HasPlayableSlot("react.block_break"));
                if (broke && _moves && _moves.HasPlayableSlot("react.block_break"))
                    _moves.Play("react.block_break");
                else
                    broke = false;

                ApplyIncomingHit(signal, fullDamage: true, stagger: true, playHitReact: !broke);
                if (crush == CombatDecisionMath.CrushSide.Attacker)
                    LogDecisionNow("破防", "进攻力量碾压");
                CombatSimXp.AwardDefendFail(_proficiency);
                yield return new WaitForSeconds(0.2f);
                EndDefendPose();
            }
        }
        else if (intent == CombatBrainIntent.Dodge)
        {
            var successChance = CombatDecisionMath.DodgeSuccessChance(_proficiency, atk);
            successChance = Mathf.Clamp01(successChance);

            if (RollDefenseSuccess(successChance))
            {
                result = CombatSimResolveResult.DodgeSuccess;
                if (!_defenseAnimPlaying && _moves)
                {
                    if (!_moves.Play("melee.dodge.back"))
                        _moves.PlayHitReact("melee.dodge.back");
                }

                CombatSimXp.AwardDodgeSuccess(_proficiency);
            }
            else
            {
                result = CombatSimResolveResult.DodgeFail;
                ApplyIncomingHit(signal, fullDamage: true, stagger: true);
                CombatSimXp.AwardDodgeFail(_proficiency);
            }

            yield return new WaitForSeconds(0.2f);
        }
        else
        {
            // 未察觉 / 来不及：硬吃
            result = CombatSimResolveResult.DefendFail;
            ApplyIncomingHit(signal, fullDamage: true, stagger: true);
            CombatSimXp.AwardDefendFail(_proficiency);
        }

        if (debugLog)
        {
            var label = result switch
            {
                CombatSimResolveResult.DefendSuccess => "防御成功",
                CombatSimResolveResult.DefendFail => "防御失败",
                CombatSimResolveResult.DodgeSuccess => "闪避成功",
                CombatSimResolveResult.DodgeFail => "闪避失败",
                _ => result.ToString(),
            };
            LogDecisionNow("结算", label);
        }

        _committedIntent = CombatBrainIntent.None;
        _defenseAnimPlaying = false;
        _resolving = false;
    }

    void ApplyPerfectDefensePenalty(CombatSimAttackSignal signal)
    {
        var attackerGo = signal.AttackerGameObject;
        if (!attackerGo)
            return;

        var other = attackerGo.GetComponent<CombatBrain>()
                    ?? attackerGo.GetComponentInParent<CombatBrain>();
        other?.ApplyAttackSpeedPenalty(1.25f);
    }

    void ApplyIncomingHit(CombatSimAttackSignal signal, bool fullDamage, bool stagger, bool playHitReact = true)
    {
        // Final distance gate — never apply sim damage from out of reach.
        if (IsOutsideAttackerReach(signal))
        {
            EndDefendPose();
            LogDecisionNow("结算", "过远未中");
            return;
        }

        var dmg = fullDamage ? signal.rawDamage : signal.rawDamage * defendDamageFactor;
        // 精准暴击（sim 结算路径）
        if (fullDamage && signal.AttackerGameObject)
        {
            var atkProf = signal.AttackerGameObject.GetComponent<HeroCombatProficiency>()
                          ?? signal.AttackerGameObject.GetComponentInParent<HeroCombatProficiency>();
            if (atkProf && CombatDecisionMath.RollCrit(atkProf, out _))
                dmg *= 1.5f;
        }

        var src = signal.AttackerGameObject;
        _health?.ApplyDamage(dmg, src, transform.position + Vector3.up, playHitReact);
        if (stagger)
        {
            var toughSpd = CombatAnimSpeed.ForAction(gameObject, CombatAnimSpeed.ActionKind.HitReact);
            _staggerUntil = Time.time + staggerSeconds / Mathf.Max(0.55f, toughSpd);
        }
        EndDefendPose();
    }

    bool IsOutsideAttackerReach(CombatSimAttackSignal signal)
    {
        if (signal == null)
            return true;

        var attackerGo = signal.AttackerGameObject;
        if (!attackerGo)
            return false;

        return !CombatWeaponReach.IsInMeleeConnectRange(attackerGo, transform);
    }

    /// <summary>
    /// Physical melee sweeps skip when this brain already committed defend/dodge for the exchange
    /// (sim resolve applies chip / full hit instead — avoids double damage and lets NPC evade).
    /// </summary>
    public bool ShouldIgnoreMeleeHitFrom(GameObject attacker)
    {
        if (_pending == null || _pending.IsExpired)
            return false;
        if (_committedIntent != CombatBrainIntent.Defend && _committedIntent != CombatBrainIntent.Dodge)
            return false;
        if (!attacker)
            return true;
        var src = _pending.AttackerGameObject;
        return !src || src == attacker;
    }

    void EnterEnduranceRecovery(string reason)
    {
        if (_recoveringEndurance)
            return;

        _recoveringEndurance = true;
        _fightThroughConserve = false;
        LogDecisionNow("拉开回耐", reason);
        BeginDisengageOnce();
        _nextAttackAt = Time.time + Mathf.Max(kiteDuration, 0.7f);
        _nextRecoverKiteAt = Time.time + 1.1f;
    }

    void TickEnduranceRecovery()
    {
        if (!_endurance)
        {
            _recoveringEndurance = false;
            return;
        }

        if (_endurance.Ratio >= resumeAboveRatio)
        {
            _recoveringEndurance = false;
            _fightThroughConserve = true; // fight until actually ≤25% again
            _player?.CancelMovement();
            _motor?.ClearWalk();
            LogDecisionNow("回战", $"耐力={_endurance.Ratio:0%}");
            _nextAttackAt = Time.time + 0.2f;
            return;
        }

        var target = CombatEngageService.CurrentTarget;
        if (!target || target == transform || target.IsChildOf(transform))
        {
            LogDecision("等耐力", $"{_endurance.Ratio:0%}");
            return;
        }

        var reach = CombatWeaponReach.Evaluate(gameObject);
        var meleeRange = reach.meleeCommit > 0.1f ? reach.meleeCommit : meleeAttackRange;
        var keep = meleeRange * recoverKeepDistanceMul;
        var dist = FlatDistanceTo(target);

        if (dist < keep && Time.time >= _nextRecoverKiteAt)
        {
            // Maintain space with walk only — never re-dodge while recovering.
            BeginKite();
            _nextRecoverKiteAt = Time.time + 1.15f;
            LogDecision("等耐力", $"拉开 {_endurance.Ratio:0%} dist={dist:0.0}");
        }
        else
        {
            if (dist >= keep * 0.95f)
            {
                _player?.CancelMovement();
                _motor?.ClearWalk();
            }

            LogDecision("等耐力", $"{_endurance.Ratio:0%} dist={dist:0.0}");
        }
    }

    /// <summary>One-shot open: dodge only if policy allows; otherwise walk back.</summary>
    void BeginDisengageOnce()
    {
        EnsureCombatStance();
        if (!_moves)
            _moves = GetComponent<CombatMovePlayer>() ?? gameObject.AddComponent<CombatMovePlayer>();

        var allowDodge = CombatDisengagePolicy.AllowsDodgeDisengage(gameObject);
        var canAfford = !_endurance || _endurance.CanAfford(CombatEndurance.ActionKind.Dodge);
        if (allowDodge && canAfford && _moves)
        {
            var played = _moves.Play("melee.dodge.back");
            if (!played)
                played = _moves.PlayHitReact("melee.dodge.back");

            if (played)
            {
                if (!_motor)
                    _motor = GetComponent<CombatMotor>() ?? gameObject.AddComponent<CombatMotor>();
                if (!_motor.IsBusy)
                    _motor.PlayDodgeFromSlot("melee.dodge.back");
                _endurance?.Spend(CombatEndurance.ActionKind.Dodge);
                LogDecisionNow("闪避拉开", CombatDisengagePolicy.ResolveStance(gameObject).ToString());
                return;
            }
        }

        BeginKite();
    }

    void TryDodgeDisengage() => BeginDisengageOnce();

    void TryPlayerAttack()
    {
        if (HasPendingSignal || IsStaggered)
            return;

        if (_motor && _motor.IsBusy)
            return;

        if (!_moves)
            _moves = GetComponent<CombatMovePlayer>() ?? gameObject.AddComponent<CombatMovePlayer>();

        if (_endurance && !_endurance.CanAfford(CombatEndurance.ActionKind.LightAttack))
        {
            EnterEnduranceRecovery("攻击耐力不足");
            return;
        }

        var maxHits = CombatDecisionMath.MaxLightHitsInString(_proficiency);
        var inCombo = _moves.IsComboWindowOpen && _moves.AttackComboIndex > 0 && _moves.AttackComboIndex < maxHits;

        // §5 进攻欲望：低攻击属性经常观望（连招中跳过犹豫）。
        if (autoDecide && !inCombo
            && !CombatDecisionMath.RollCommitOffense(_proficiency, out var commitChance))
        {
            _nextAttackAt = Time.time + (0.35f + Random.Range(0.1f, 0.45f)) * AttackIntervalMul;
            LogDecision("观望", $"进攻欲望不足 p={commitChance:0%}");
            return;
        }

        if (!_fightThroughConserve
            && !inCombo
            && _endurance
            && _endurance.WouldDropToOrBelow(CombatEndurance.ActionKind.LightAttack, conserveBelowRatio))
        {
            EnterEnduranceRecovery("下次攻击将耗至1/4以下");
            return;
        }

        if (_stance && _stance.IsSwitching)
            return;

        if (!EnsureCombatStance())
            return;

        var target = CombatEngageService.CurrentTarget;
        if (!target)
        {
            _nextAttackAt = Time.time + 0.35f * AttackIntervalMul;
            return;
        }

        var dist = FlatDistanceTo(target);
        FaceTarget(target);

        var reach = CombatWeaponReach.Evaluate(gameObject);
        var meleeRange = reach.meleeCommit > 0.1f ? reach.meleeCommit : meleeAttackRange;
        var dashRange = reach.dashBand > meleeRange ? reach.dashBand : dashAttackRange;

        // Too far: walk in (reuses PlayerController locomotion anims).
        if (dist > dashRange)
        {
            if (dist > CombatEngageService.MeleeMaxChaseDistance)
            {
                _player?.CancelMovement();
                _nextAttackAt = Time.time + 0.5f;
                LogDecision("目标过远", $"dist={dist:0.0}m");
                return;
            }

            ApproachTarget(target, meleeRange);
            LogDecision("靠近", $"dist={dist:0.00}m → 走位 (melee={meleeRange:0.00})");
            _nextAttackAt = Time.time + approachRecheckSeconds;
            return;
        }

        // Slightly out of melee: walk, don't flash-dash.
        if (dist > meleeRange && dist - meleeRange < tinyGapApproachOnly)
        {
            ApproachTarget(target, meleeRange);
            LogDecision("靠近", $"dist={dist:0.00}m 微距走入");
            _nextAttackAt = Time.time + approachRecheckSeconds;
            return;
        }

        // Mid range (after dodge/kite etc.): walk into melee — no motor slide / dash flash.
        if (dist > meleeRange)
        {
            ApproachTarget(target, meleeRange);
            LogDecision("靠近", $"dist={dist:0.00}m → 走位近战 (melee={meleeRange:0.00} dashBand={dashRange:0.00})");
            _nextAttackAt = Time.time + approachRecheckSeconds;
            return;
        }

        // 贴脸过近：先拉开到舒适间距再打（轻武翻滚 / 重武步行）。
        if (CombatDisengagePolicy.IsTooCloseToFight(gameObject, target))
        {
            CreateFightingSpace(target);
            return;
        }

        // In melee range: light attack.
        _player?.CancelMovement();
        {
            var weaponType = _proficiency.GetEquippedWeaponType();
            CombatSimXp.AwardPlayerAttackCommit(_proficiency, weaponType);

            // 灵巧限制同一意图连击段数。
            if (_moves.AttackComboIndex >= maxHits)
                _moves.ResetAttackCombo();

            NotifyTargetIncomingAttack(target);

            var played = _moves.PlayLightAttack();
            if (!played)
            {
                EnterEnduranceRecovery("攻击招式未播出");
                return;
            }

            var canContinue = _moves.IsComboWindowOpen
                              && _moves.AttackComboIndex > 0
                              && _moves.AttackComboIndex < maxHits;
            float followup;
            if (canContinue)
            {
                // 连段只跟灵巧衔接；不要再除以攻击播速（否则 0.5× 时永远接不上 2/3）。
                followup = CombatDecisionMath.ComboFollowupDelay(_proficiency, comboFollowupSeconds);
            }
            else
            {
                followup = attackCooldown * AttackIntervalMul;
                followup /= Mathf.Max(0.55f, _moves.LastAnimSpeed);
            }

            _nextAttackAt = Time.time + followup;

            var targetHealth = CombatEngageService.GetTargetHealth();
            if (targetHealth && !targetHealth.IsDead)
                StartCoroutine(SimAttackConfirm(targetHealth, weaponType, played));

            LogDecisionNow(
                "攻击",
                $"轻击#{(_moves.AttackComboIndex == 0 ? maxHits : _moves.AttackComboIndex)}/{maxHits} dist={dist:0.00}m");
        }
    }

    /// <summary>UI engage / external attack commit — telegraph target for defend/dodge.</summary>
    public void NotifyEngageAttack(Transform target) => NotifyTargetIncomingAttack(target);

    void NotifyTargetIncomingAttack(Transform target)
    {
        if (!target)
            return;

        // Don't telegraph defend/dodge when the swing cannot connect.
        if (!CombatWeaponReach.IsInMeleeConnectRange(gameObject, target))
        {
            LogDecisionNow("过远", "攻击够不着，不 telegraph");
            return;
        }

        var brain = target.GetComponent<CombatBrain>()
                    ?? target.GetComponentInParent<CombatBrain>();
        if (!brain)
        {
            brain = target.gameObject.AddComponent<CombatBrain>();
            brain.EnableNpcDefense();
        }
        else if (GameTags.IsHostileOrNpc(target.gameObject) || GameTags.IsHostileOrNpc(brain.gameObject))
            brain.EnableNpcDefense();

        if (!brain.enabled)
            brain.enabled = true;

        CombatEngageService.EnsureCombatant(brain.gameObject);

        var weaponType = _proficiency
            ? _proficiency.GetEquippedWeaponType()
            : WeaponProficiencyType.Sword;
        var stats = CombatSimStats.FromHero(_proficiency, weaponType);
        var signal = CombatSimAttackSignal.CreateFromAttacker(
            transform,
            stats,
            outgoingTelegraphSeconds,
            outgoingReactWindowSeconds);
        brain.ReceiveAttackSignal(signal);
    }

    /// <summary>
    /// Too close for a clean exchange — roll back (light) or walk back (2H / encumbered).
    /// </summary>
    void CreateFightingSpace(Transform foe)
    {
        if (!foe)
            return;

        EnsureCombatStance();
        if (!_moves)
            _moves = GetComponent<CombatMovePlayer>() ?? gameObject.AddComponent<CombatMovePlayer>();

        var ideal = CombatDisengagePolicy.IdealFightDistance(gameObject);
        var away = transform.position - foe.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f)
            away = -transform.forward;
        away.Normalize();

        transform.rotation = Quaternion.LookRotation(-away, Vector3.up);

        var canRoll = CombatDisengagePolicy.AllowsRollOrDodgeSpace(gameObject)
                      && (!_endurance || _endurance.CanAfford(CombatEndurance.ActionKind.Roll));

        if (canRoll && _moves)
        {
            var rolled = _moves.Play("melee.roll.back");
            if (rolled)
            {
                if (!_motor)
                    _motor = GetComponent<CombatMotor>() ?? gameObject.AddComponent<CombatMotor>();
                if (!_motor.IsBusy)
                    _motor.PlayRollFromSlot("melee.roll.back");
                _endurance?.Spend(CombatEndurance.ActionKind.Roll);
                _nextAttackAt = Time.time + 0.55f * AttackIntervalMul;
                LogDecisionNow("拉开", "过近翻滚");
                return;
            }

            var dodged = _moves.Play("melee.dodge.back");
            if (dodged)
            {
                if (!_motor)
                    _motor = GetComponent<CombatMotor>() ?? gameObject.AddComponent<CombatMotor>();
                if (!_motor.IsBusy)
                    _motor.PlayDodgeFromSlot("melee.dodge.back");
                _endurance?.Spend(CombatEndurance.ActionKind.Dodge);
                _nextAttackAt = Time.time + 0.45f * AttackIntervalMul;
                LogDecisionNow("拉开", "过近后闪");
                return;
            }
        }

        // Walk to ideal spacing.
        var dest = foe.position + away * ideal;
        dest.y = transform.position.y;
        if (_player)
            _player.SetDestination(dest);
        else
        {
            if (!_motor)
                _motor = GetComponent<CombatMotor>() ?? gameObject.AddComponent<CombatMotor>();
            _motor.SetWalkDestination(dest, faceTarget: foe);
        }

        _nextAttackAt = Time.time + 0.35f;
        LogDecisionNow("拉开", $"过近走位 → {ideal:0.00}m");
    }

    void ApproachTarget(Transform target, float meleeRange)
    {
        if (!target)
            return;

        var flat = target.position - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f)
            return;

        // Aim for a point just inside melee range so locomotion stops cleanly.
        var stop = Mathf.Max(0.35f, meleeRange * 0.85f);
        var dest = target.position - flat.normalized * stop;
        dest.y = transform.position.y;

        if (_player)
        {
            _player.SetDestination(dest);
            return;
        }

        if (!_motor)
            _motor = GetComponent<CombatMotor>() ?? gameObject.AddComponent<CombatMotor>();
        _motor.SetWalkDestination(dest, faceTarget: target);
    }

    void ApproachTarget(Transform target) => ApproachTarget(target, meleeAttackRange);

    float FlatDistanceTo(Transform target)
    {
        var d = target.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    void FaceTarget(Transform target)
    {
        if (!target)
            return;

        var flat = target.position - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.001f)
            return;

        transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
    }

    IEnumerator SimAttackConfirm(CombatHealth target, WeaponProficiencyType weaponType, bool animPlayed)
    {
        yield return new WaitForSeconds(0.22f);
        if (!target || target.IsDead || !animPlayed)
            yield break;

        var sim = target.GetComponent<CombatSimOpponent>();
        if (sim)
            CombatSimXp.AwardWeaponHit(_proficiency, weaponType);
    }

    bool EnsureCombatStance()
    {
        if (!_stance)
            return true;

        if (_stance.CurrentStance == PlayerStanceController.StanceMode.Combat)
            return !_stance.IsSwitching;

        if (!_stance.IsSwitching)
            _stance.TryToggleStance();
        return false;
    }

    void BeginKite()
    {
        var target = CombatEngageService.CurrentTarget;
        if (!target || target == transform || target.IsChildOf(transform))
            return;

        var away = transform.position - target.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f)
            away = -transform.forward;
        away.Normalize();

        // Face the foe so Warrior Targeting blend plays WalkBackward (not slide).
        transform.rotation = Quaternion.LookRotation(-away, Vector3.up);

        var dest = transform.position + away * 1.6f;
        dest.y = transform.position.y;

        if (_player)
        {
            _player.SetDestination(dest);
            _nextAttackAt = Mathf.Max(_nextAttackAt, Time.time + kiteDuration);
            LogDecisionNow("拉开", "后退走位");
            return;
        }

        if (!_motor)
            _motor = GetComponent<CombatMotor>() ?? gameObject.AddComponent<CombatMotor>();

        _motor.SetWalkDestination(dest, faceTarget: target);
        _nextAttackAt = Mathf.Max(_nextAttackAt, Time.time + kiteDuration);
        LogDecisionNow("拉开", "后退走位");
    }

    void PlayDefendPose()
    {
        if (_moves)
            _moves.StartBlock();
    }

    void EndDefendPose()
    {
        if (_moves)
            _moves.EndBlock();
    }
}
