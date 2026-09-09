using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stationary NPC combat simulator with either random signals or a scripted QA queue
/// that walks every CombatBrain module (defend/dodge success&fail, approach, dash/roll, melee, kite)
/// plus an optional per-weapon anim template sweep.
/// </summary>
public class CombatSimOpponent : MonoBehaviour
{
    public enum SessionMode
    {
        /// <summary>Original: keep firing random telegraphs.</summary>
        RandomLoop = 0,
        /// <summary>Run <see cref="queue"/> once (full brain module coverage).</summary>
        ScriptedQueue = 1,
    }

    [Header("Difficulty")]
    public CombatSimStrength strength = CombatSimStrength.Normal;
    public WeaponProficiencyType simulatedWeapon = WeaponProficiencyType.Sword;

    [Header("Mode")]
    public SessionMode sessionMode = SessionMode.ScriptedQueue;
    [Tooltip("When true, ScriptedQueue is used; Inspector list is filled with default full cover if empty.")]
    public bool useDefaultFullCoverQueue = true;

    [Header("Timing (RandomLoop)")]
    public float firstSignalDelay = 0.8f;
    public float attackInterval = 1.6f;
    public float telegraphSeconds = 0.55f;
    public float reactWindowSeconds = 0.45f;

    [Header("Place distances (queue)")]
    public float placeMeleeDistance = 1.35f;
    public float placeDashDistance = 3.2f;
    public float placeApproachDistance = 7.5f;

    [Header("Scripted queue")]
    public List<CombatSimCue> queue = new List<CombatSimCue>();

    [Header("Session")]
    public bool autoStartOnPlayerEngage = true;
    public bool debugLog = true;

    CombatHealth _health;
    CombatBrain _playerBrain;
    Coroutine _loop;
    bool _sessionActive;

    public bool IsSessionActive => _sessionActive;
    public CombatSimStats CurrentStats => CombatSimStats.FromStrength(strength, simulatedWeapon);

    void Awake()
    {
        _health = GetComponent<CombatHealth>();
        if (!_health)
            _health = gameObject.AddComponent<CombatHealth>();
    }

    void Reset()
    {
        queue = BuildDefaultFullCoverQueue();
        sessionMode = SessionMode.ScriptedQueue;
    }

    /// <summary>Called when player begins an attack engage on this NPC.</summary>
    public void BeginSession(PlayerController player)
    {
        if (!player)
            return;

        if (GameTags.IsTeammate(gameObject))
        {
            Debug.LogError(
                $"[CombatSim] '{name}' 是 Teammate，却挂了 CombatSimOpponent。应挂在 NPC 上。" +
                "请选中 PlayerHeroEntity_NPC → Game/Combat/Strip Player Control From Selected NPC，" +
                "并删掉主角上的 CombatSimOpponent。",
                this);
            return;
        }

        _playerBrain = player.GetComponent<CombatBrain>();
        if (!_playerBrain)
            _playerBrain = player.gameObject.AddComponent<CombatBrain>();
        _playerBrain.enabled = true;
        _playerBrain.autoDecide = true;

        CombatEngageService.EnsureCombatant(player.gameObject);
        CombatEngageService.EnsureCombatant(gameObject);
        EnsureNpcAnimatorReady();

        if (!GetComponent<CombatMotor>())
            gameObject.AddComponent<CombatMotor>();

        // NPC must defend/dodge when the player telegraphs attacks.
        var npcBrain = GetComponent<CombatBrain>();
        if (!npcBrain)
            npcBrain = gameObject.AddComponent<CombatBrain>();
        npcBrain.EnableNpcDefense();

        if (_loop != null)
            StopCoroutine(_loop);

        if (sessionMode == SessionMode.ScriptedQueue
            && useDefaultFullCoverQueue
            && (queue == null || queue.Count == 0))
            queue = BuildDefaultFullCoverQueue();

        _sessionActive = true;
        _loop = sessionMode == SessionMode.ScriptedQueue
            ? StartCoroutine(QueueSessionLoop(player))
            : StartCoroutine(RandomSessionLoop(player));

        player.GetComponent<CombatEndurance>()?.SetCombatContext(true);
        GetComponent<CombatEndurance>()?.SetCombatContext(true);

        if (debugLog)
            Debug.Log($"[CombatSim] Session start mode={sessionMode} on '{name}' vs '{player.name}' strength={strength}", this);
    }

    public void EndSession()
    {
        _sessionActive = false;
        if (_playerBrain)
        {
            _playerBrain.SetOffensePaused(false);
            _playerBrain.ClearForceOverrides();
        }

        if (_loop != null)
        {
            StopCoroutine(_loop);
            _loop = null;
        }

        if (debugLog)
            Debug.Log($"[CombatSim] Session end on '{name}'");
    }

    [ContextMenu("Load Default Full-Cover Queue")]
    public void LoadDefaultFullCoverQueue()
    {
        queue = BuildDefaultFullCoverQueue();
        useDefaultFullCoverQueue = true;
        sessionMode = SessionMode.ScriptedQueue;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
        Debug.Log($"[CombatSim] Loaded default full-cover queue ({queue.Count} cues).");
    }

    /// <summary>
    /// Default QA path covering every CombatBrain module + current-weapon anim templates.
    /// Swap weapons on the player and re-engage to verify each stance.
    /// </summary>
    public static List<CombatSimCue> BuildDefaultFullCoverQueue()
    {
        return new List<CombatSimCue>
        {
            Cue(CombatSimCueKind.Marker, note: "=== 战斗AI全模块覆盖开始 ==="),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.2f),

            // 1) Defend success → Block-HitReact
            Cue(CombatSimCueKind.Marker, note: "模块: 防御成功 + 格挡颤动"),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Melee, duration: 0.15f),
            CueSignal(CombatBrainIntent.Defend, success: true, settle: 1.1f),

            // 2) Defend fail → hit + stagger
            Cue(CombatSimCueKind.Marker, note: "模块: 防御失败 + 硬直"),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.15f),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Melee, duration: 0.15f),
            CueSignal(CombatBrainIntent.Defend, success: false, settle: 1.2f),

            // 3) Dodge success → kite
            Cue(CombatSimCueKind.Marker, note: "模块: 闪避成功 + 拉开"),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.15f),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Melee, duration: 0.15f),
            CueSignal(CombatBrainIntent.Dodge, success: true, settle: 1.2f),

            // 4) Dodge fail
            Cue(CombatSimCueKind.Marker, note: "模块: 闪避失败"),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.15f),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Melee, duration: 0.15f),
            CueSignal(CombatBrainIntent.Dodge, success: false, settle: 1.2f),

            // 5) Approach
            Cue(CombatSimCueKind.Marker, note: "模块: 靠近走位"),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.15f),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Approach, duration: 0.1f),
            CueOffense("靠近", timeout: 3.5f, settle: 0.4f),

            // 6) Dash or forward roll
            Cue(CombatSimCueKind.Marker, note: "模块: 突进攻击 或 前滚翻"),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.15f),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Dash, duration: 0.1f),
            CueOffense("", timeout: 3f, settle: 1.0f), // accept 突进 or 前滚翻

            // 7) Melee light attacks (combo cycle)
            Cue(CombatSimCueKind.Marker, note: "模块: 近战轻击 ×3"),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.1f),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Melee, duration: 0.1f),
            CueOffense("攻击", timeout: 2.5f, settle: 0.9f),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Melee, duration: 0.05f),
            CueOffense("攻击", timeout: 2.5f, settle: 0.9f),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Melee, duration: 0.05f),
            CueOffense("攻击", timeout: 2.5f, settle: 0.9f),

            // 8) Low endurance kite
            Cue(CombatSimCueKind.Marker, note: "模块: 低耐力拉开"),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.1f, note: "drain"),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Melee, duration: 0.1f),
            CueOffense("拉开", timeout: 2.5f, settle: 0.8f),

            // 9) Current weapon anim template smoke
            Cue(CombatSimCueKind.Marker, note: "模块: 当前武器招式模板扫一遍"),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.2f),
            Cue(CombatSimCueKind.PlacePlayer, place: CombatSimPlaceBand.Melee, duration: 0.1f),
            new CombatSimCue
            {
                kind = CombatSimCueKind.AnimTemplateSweep,
                duration = 0.85f,
                timeout = 20f,
                animSlots =
                    "melee.attack_1|melee.attack_2|melee.attack_3|" +
                    "melee.block|react.block_hit|" +
                    "melee.dodge.back|melee.dodge.left|melee.dodge.right|" +
                    "melee.roll.forward|melee.dash_attack|" +
                    "react.hit.front",
                note = "skip missing / disabled slots",
            },

            Cue(CombatSimCueKind.Marker, note: "=== 全模块覆盖结束 — 换武器再开战可复测 ==="),
            Cue(CombatSimCueKind.ResetPlayerState, duration: 0.2f),
        };
    }

    static CombatSimCue Cue(
        CombatSimCueKind kind,
        float duration = 0.5f,
        CombatSimPlaceBand place = CombatSimPlaceBand.Melee,
        string note = "")
    {
        return new CombatSimCue
        {
            kind = kind,
            duration = duration,
            placeBand = place,
            note = note,
            clearStagger = true,
        };
    }

    static CombatSimCue CueSignal(CombatBrainIntent intent, bool success, float settle)
    {
        return new CombatSimCue
        {
            kind = CombatSimCueKind.SignalForced,
            forceIntent = intent,
            forceResolveSuccess = success,
            duration = settle,
        };
    }

    static CombatSimCue CueOffense(string expect, float timeout, float settle)
    {
        return new CombatSimCue
        {
            kind = CombatSimCueKind.WaitOffense,
            expectDecisionContains = expect,
            timeout = timeout,
            duration = settle,
        };
    }

    IEnumerator QueueSessionLoop(PlayerController player)
    {
        var engageWeapon = player.GetComponent<HeroCombatProficiency>()?.GetEquippedWeaponType()
                           ?? WeaponProficiencyType.Sword;
        CombatSimXp.AwardEngage(player.GetComponent<HeroCombatProficiency>(), engageWeapon);

        yield return new WaitForSeconds(firstSignalDelay);

        var brain = player.GetComponent<CombatBrain>();
        if (!brain)
        {
            Debug.LogWarning("[CombatSim] No CombatBrain on player — queue aborted.");
            _sessionActive = false;
            yield break;
        }

        for (var i = 0; i < queue.Count && _sessionActive && player && (!_health || !_health.IsDead); i++)
        {
            var cue = queue[i];
            if (cue == null)
                continue;

            if (debugLog)
                Debug.Log($"[CombatSim队列] [{i + 1}/{queue.Count}] {cue.kind}" +
                          (string.IsNullOrEmpty(cue.note) ? "" : $" — {cue.note}"));

            yield return RunCue(player, brain, cue);
        }

        if (debugLog)
            Debug.Log("[CombatSim队列] 完成。可换武器后再次右键攻击重跑。");

        _sessionActive = false;
        _loop = null;
        brain.SetOffensePaused(false);
        brain.ClearForceOverrides();
    }

    IEnumerator RunCue(PlayerController player, CombatBrain brain, CombatSimCue cue)
    {
        switch (cue.kind)
        {
            case CombatSimCueKind.Wait:
                yield return new WaitForSeconds(Mathf.Max(0.05f, cue.duration));
                break;

            case CombatSimCueKind.Marker:
                if (debugLog)
                    Debug.Log($"[CombatSim队列] ◆ {cue.note}");
                yield return new WaitForSeconds(0.05f);
                break;

            case CombatSimCueKind.ResetPlayerState:
                brain.SetOffensePaused(true);
                brain.ResetForSimCue();
                if (cue.note == "drain")
                    brain.DrainEnduranceForKiteTest();
                yield return new WaitForSeconds(Mathf.Max(0.05f, cue.duration));
                break;

            case CombatSimCueKind.PlacePlayer:
                brain.SetOffensePaused(true);
                yield return WalkPlayerToBand(player, cue.placeBand);
                yield return new WaitForSeconds(Mathf.Max(0.05f, cue.duration));
                break;

            case CombatSimCueKind.SignalForced:
                brain.SetOffensePaused(true);
                brain.ClearStagger();
                brain.ForceNextDefenseIntent(cue.forceIntent);
                brain.ForceNextResolveSuccess(cue.forceResolveSuccess);

                // Clear last decision so Wait can see settle labels if needed.
                while (brain.HasPendingSignal || brain.IsResolving)
                    yield return null;

                FaceToward(player.transform);
                yield return PlayOwnAttackAnim();

                var stats = CurrentStats;
                var signal = CombatSimAttackSignal.Create(this, stats, telegraphSeconds, reactWindowSeconds);
                brain.ReceiveAttackSignal(signal);

                var waitUntil = Time.time + telegraphSeconds + 0.85f;
                while (_sessionActive && Time.time < waitUntil && (brain.HasPendingSignal || brain.IsResolving))
                    yield return null;

                yield return new WaitForSeconds(Mathf.Max(0.1f, cue.duration));
                brain.ClearForceOverrides();
                break;

            case CombatSimCueKind.WaitOffense:
                brain.ClearStagger();
                if (cue.expectDecisionContains == "拉开")
                    brain.DrainEnduranceForKiteTest();
                else
                    brain.ResetForSimCue();

                CombatEngageService.LockTarget(transform);
                brain.SetOffensePaused(false);

                var matched = false;
                var deadline = Time.time + Mathf.Max(0.5f, cue.timeout);
                System.Action<string> onDecision = null;
                if (!string.IsNullOrEmpty(cue.expectDecisionContains))
                {
                    onDecision = label =>
                    {
                        if (label.IndexOf(cue.expectDecisionContains, System.StringComparison.OrdinalIgnoreCase) >= 0)
                            matched = true;
                    };
                }
                else
                {
                    onDecision = label =>
                    {
                        if (label.IndexOf("突进", System.StringComparison.Ordinal) >= 0
                            || label.IndexOf("前滚翻", System.StringComparison.Ordinal) >= 0
                            || label.IndexOf("攻击", System.StringComparison.Ordinal) >= 0
                            || label.IndexOf("靠近", System.StringComparison.Ordinal) >= 0)
                            matched = true;
                    };
                }

                brain.DecisionLogged += onDecision;

                while (_sessionActive && Time.time < deadline && !matched)
                    yield return null;

                brain.DecisionLogged -= onDecision;

                if (debugLog)
                {
                    if (matched)
                        Debug.Log($"[CombatSim队列] ✓ WaitOffense 命中「{cue.expectDecisionContains}」→ {brain.LastDecisionLabel}");
                    else
                        Debug.LogWarning($"[CombatSim队列] ✗ WaitOffense 超时「{cue.expectDecisionContains}」最后={brain.LastDecisionLabel}");
                }

                brain.SetOffensePaused(true);
                yield return new WaitForSeconds(Mathf.Max(0.05f, cue.duration));
                break;

            case CombatSimCueKind.AnimTemplateSweep:
                brain.SetOffensePaused(true);
                brain.ResetForSimCue();
                yield return AnimSweep(player, cue);
                yield return new WaitForSeconds(Mathf.Max(0.05f, cue.duration));
                break;
        }
    }

    IEnumerator AnimSweep(PlayerController player, CombatSimCue cue)
    {
        var moves = player.GetComponent<CombatMovePlayer>();
        if (!moves)
        {
            Debug.LogWarning("[CombatSim队列] AnimTemplateSweep: 无 CombatMovePlayer");
            yield break;
        }

        var stance = player.GetComponent<PlayerStanceController>();
        if (stance && stance.CurrentStance != PlayerStanceController.StanceMode.Combat && !stance.IsSwitching)
            stance.TryToggleStance();

        var timeout = Time.time + Mathf.Max(5f, cue.timeout);
        while (stance && stance.IsSwitching && Time.time < timeout)
            yield return null;

        var slots = (cue.animSlots ?? "").Split('|');
        foreach (var raw in slots)
        {
            if (!_sessionActive || Time.time > timeout)
                yield break;

            var slot = raw.Trim();
            if (string.IsNullOrEmpty(slot))
                continue;

            if (!moves.HasPlayableSlot(slot))
            {
                if (debugLog)
                    Debug.Log($"[CombatSim队列] 跳过招式 {slot}（当前姿态无/禁用）");
                continue;
            }

            // Block hold then block-hit needs block first.
            if (slot == "react.block_hit")
            {
                moves.StartBlock();
                yield return new WaitForSeconds(0.15f);
                moves.PlayBlockHitReact();
                yield return new WaitForSeconds(0.55f);
                moves.EndBlock();
                continue;
            }

            if (slot == "melee.block")
            {
                moves.StartBlock();
                yield return new WaitForSeconds(0.45f);
                moves.EndBlock();
                continue;
            }

            if (debugLog)
                Debug.Log($"[CombatSim队列] 播招式 {slot}");

            if (slot.StartsWith("react.hit", System.StringComparison.Ordinal))
                moves.PlayHitReact(slot);
            else
                moves.Play(slot);

            yield return new WaitForSeconds(Mathf.Max(0.35f, cue.duration));
        }
    }

    IEnumerator WalkPlayerToBand(PlayerController player, CombatSimPlaceBand band)
    {
        if (!player)
            yield break;

        float dist;
        switch (band)
        {
            case CombatSimPlaceBand.Dash:
                dist = placeDashDistance;
                break;
            case CombatSimPlaceBand.Approach:
                dist = placeApproachDistance;
                break;
            default:
                dist = placeMeleeDistance;
                break;
        }

        // Prefer live weapon reach for melee band so QA matches real commit range.
        if (band == CombatSimPlaceBand.Melee)
        {
            var melee = CombatWeaponReach.Evaluate(player.gameObject).meleeCommit;
            if (melee > 0.5f)
                dist = Mathf.Max(1.0f, melee * 0.92f);
        }
        else if (band == CombatSimPlaceBand.Dash)
        {
            var reach = CombatWeaponReach.Evaluate(player.gameObject);
            dist = Mathf.Clamp((reach.meleeCommit + reach.dashBand) * 0.5f, placeMeleeDistance + 0.8f, placeApproachDistance - 0.5f);
        }

        var origin = transform.position;
        var away = player.transform.position - origin;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f)
            away = -transform.forward;
        away.Normalize();

        var dest = origin + away * dist;
        dest.y = player.transform.position.y;

        var face = origin - dest;
        face.y = 0f;
        if (face.sqrMagnitude > 0.01f)
            player.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);

        player.SetDestination(dest);
        CombatEngageService.LockTarget(transform);

        if (debugLog)
            Debug.Log($"[CombatSim队列] WalkTo {band} dist={dist:0.00}m（走位，不瞬移）");

        var deadline = Time.time + 4.5f;
        while (_sessionActive && player && Time.time < deadline)
        {
            var flat = player.transform.position - dest;
            flat.y = 0f;
            if (flat.magnitude <= 0.4f)
                break;
            yield return null;
        }

        player.CancelMovement();
    }

    void PlacePlayer(PlayerController player, CombatSimPlaceBand band)
    {
        // Kept for compatibility; queue uses WalkPlayerToBand.
        if (!player)
            return;
        StartCoroutine(WalkPlayerToBand(player, band));
    }

    IEnumerator RandomSessionLoop(PlayerController player)
    {
        var engageWeapon = player.GetComponent<HeroCombatProficiency>()?.GetEquippedWeaponType()
                           ?? WeaponProficiencyType.Sword;
        CombatSimXp.AwardEngage(player.GetComponent<HeroCombatProficiency>(), engageWeapon);

        yield return EnterCombatStanceIfNeeded();
        yield return new WaitForSeconds(firstSignalDelay);

        while (_sessionActive && player && (!_health || !_health.IsDead))
        {
            var brain = player.GetComponent<CombatBrain>();
            if (!brain)
            {
                yield return new WaitForSeconds(0.5f);
                continue;
            }

            brain.SetOffensePaused(false);

            while (_sessionActive && brain.HasPendingSignal)
                yield return null;

            if (!_sessionActive)
                yield break;

            // Player walked out of melee — close the gap (NPC must move; no PlayerController).
            if (!CombatWeaponReach.IsInMeleeConnectRange(gameObject, player.transform))
            {
                if (debugLog)
                {
                    var d = player.transform.position - transform.position;
                    d.y = 0f;
                    Debug.Log($"[CombatSim] 过远追近 dist={d.magnitude:0.00}m", this);
                }

                yield return WalkTowardPlayer(player);
                continue;
            }

            // 贴脸：先拉开再攻。
            if (CombatDisengagePolicy.IsTooCloseToFight(gameObject, player.transform))
            {
                if (debugLog)
                    Debug.Log("[CombatSim] 过近拉开", this);
                yield return CreateSpaceFromPlayer(player);
                continue;
            }

            FaceToward(player.transform);
            yield return PlayOwnAttackAnim();

            var stats = CurrentStats;
            var signal = CombatSimAttackSignal.Create(this, stats, telegraphSeconds, reactWindowSeconds);
            brain.ReceiveAttackSignal(signal);

            var waitUntil = Time.time + telegraphSeconds + 0.35f;
            while (_sessionActive && Time.time < waitUntil && brain.HasPendingSignal)
                yield return null;

            yield return new WaitForSeconds(attackInterval);
        }

        _sessionActive = false;
        _loop = null;
    }

    IEnumerator WalkTowardPlayer(PlayerController player)
    {
        if (!player)
            yield break;

        var motor = GetComponent<CombatMotor>();
        if (!motor)
            motor = gameObject.AddComponent<CombatMotor>();

        var reach = CombatWeaponReach.Evaluate(gameObject);
        var stop = reach.engageStop > 0.5f ? reach.engageStop : placeMeleeDistance;
        var deadline = Time.time + 4.5f;

        while (_sessionActive && player && Time.time < deadline)
        {
            if (CombatWeaponReach.IsInMeleeConnectRange(gameObject, player.transform, graceMeters: 0.15f))
                break;

            var flat = player.transform.position - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.01f)
                break;

            var dest = player.transform.position - flat.normalized * stop;
            dest.y = transform.position.y;
            motor.SetWalkDestination(dest, faceTarget: player.transform);
            yield return null;
        }

        motor.ClearWalk();
        FaceToward(player ? player.transform : null);
    }

    IEnumerator CreateSpaceFromPlayer(PlayerController player)
    {
        if (!player)
            yield break;

        var motor = GetComponent<CombatMotor>() ?? gameObject.AddComponent<CombatMotor>();
        var moves = GetComponent<CombatMovePlayer>();
        var enduro = GetComponent<CombatEndurance>();
        var ideal = CombatDisengagePolicy.IdealFightDistance(gameObject);

        var away = transform.position - player.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f)
            away = -transform.forward;
        away.Normalize();
        transform.rotation = Quaternion.LookRotation(-away, Vector3.up);

        var canRoll = CombatDisengagePolicy.AllowsRollOrDodgeSpace(gameObject)
                      && moves
                      && (enduro == null || enduro.CanAfford(CombatEndurance.ActionKind.Roll));

        if (canRoll && moves.Play("melee.roll.back"))
        {
            if (!motor.IsBusy)
                motor.PlayRollFromSlot("melee.roll.back");
            enduro?.Spend(CombatEndurance.ActionKind.Roll);
            yield return new WaitForSeconds(0.55f);
            yield break;
        }

        var dest = player.transform.position + away * ideal;
        dest.y = transform.position.y;
        motor.SetWalkDestination(dest, faceTarget: player.transform);

        var deadline = Time.time + 2.2f;
        while (_sessionActive && player && Time.time < deadline)
        {
            if (!CombatDisengagePolicy.IsTooCloseToFight(gameObject, player.transform))
                break;
            yield return null;
        }

        motor.ClearWalk();
    }

    void EnsureNpcAnimatorReady()
    {
        CombatEngageService.EnsureAnimEventReceivers(gameObject);

        var moves = GetComponent<CombatMovePlayer>();
        if (!moves)
        {
            moves = gameObject.AddComponent<CombatMovePlayer>();
            moves.enableNumpadDebug = false;
            moves.requireCombatStance = true;
            moves.debugLog = debugLog;
        }
        else
        {
            moves.enableNumpadDebug = false;
        }

        if (!GetComponent<HeroCombatProficiency>())
            gameObject.AddComponent<HeroCombatProficiency>();
    }

    IEnumerator EnterCombatStanceIfNeeded()
    {
        var stance = GetComponent<PlayerStanceController>();
        if (!stance)
            yield break;

        stance.requireSelection = false;
        if (stance.CurrentStance == PlayerStanceController.StanceMode.Combat || stance.IsSwitching)
        {
            var timeout = Time.time + 2.5f;
            while (stance.IsSwitching && Time.time < timeout)
                yield return null;
            yield break;
        }

        stance.TryToggleStance();
        var wait = Time.time + 2.5f;
        while (stance.IsSwitching && Time.time < wait)
            yield return null;
    }

    IEnumerator PlayOwnAttackAnim()
    {
        EnsureNpcAnimatorReady();
        var moves = GetComponent<CombatMovePlayer>();
        if (!moves)
            yield break;

        // Prefer light attack slot; fall back so we still show wind-up.
        if (moves.HasPlayableSlot("melee.attack_1"))
            moves.Play("melee.attack_1");
        else if (moves.HasPlayableSlot("melee.attack_2"))
            moves.Play("melee.attack_2");
        else
            moves.PlayLightAttack();

        // Let telegraph overlap the clip wind-up.
        yield return new WaitForSeconds(0.05f);
    }

    void FaceToward(Transform other)
    {
        if (!other)
            return;
        var flat = other.position - transform.position;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.001f)
            return;
        transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
    }
}
