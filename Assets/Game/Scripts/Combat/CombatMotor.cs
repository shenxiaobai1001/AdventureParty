using System.Collections;
using UnityEngine;

/// <summary>
/// Shared combat displacement (dodge / roll / kite). Used by player CombatBrain and later NPC AI.
/// Root motion is disabled on heroes — this applies planar CharacterController motion instead.
/// </summary>
public class CombatMotor : MonoBehaviour
{
    public enum DashKind
    {
        Dodge,
        Roll,
        Kite,
    }

    [Header("Dodge")]
    [SerializeField] float dodgeDistance = 2.2f;
    [SerializeField] float dodgeDuration = 0.28f;

    [Header("Roll")]
    [SerializeField] float rollDistance = 3.2f;
    [SerializeField] float rollDuration = 0.48f;

    [Header("Kite")]
    [SerializeField] float kiteDistance = 1.4f;
    [SerializeField] float kiteDuration = 0.55f;

    [Header("Walk (NPC / no PlayerController)")]
    [SerializeField] float defaultWalkSpeed = 3.2f;
    [SerializeField] float walkStopDistance = 0.4f;
    [SerializeField] float walkRotateSpeed = 540f;

    CharacterController _cc;
    PlayerController _player;
    Animator _animator;
    Coroutine _routine;
    float _busyUntil;
    DashKind _activeKind;
    Vector3 _activePlanarVelocity;

    bool _hasWalkDest;
    Vector3 _walkDest;
    Transform _walkFace;
    float _walkSpeed;
    float _walkStop;
    Vector3 _walkPlanarVelocity;
    bool _hasWarriorMoving;
    bool _hasRpgMoving;
    RuntimeAnimatorController _cachedAnimController;

    public bool IsBusy => _routine != null || Time.time < _busyUntil;
    public DashKind ActiveKind => _activeKind;
    public Vector3 ActivePlanarVelocity =>
        _hasWalkDest ? _walkPlanarVelocity : _activePlanarVelocity;
    /// <summary>Kite should drive walk anims; dodge/roll use their own clip states.</summary>
    public bool DrivesLocomotion => _hasWalkDest || (IsBusy && _activeKind == DashKind.Kite);
    public bool HasWalkDestination => _hasWalkDest;

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _player = GetComponent<PlayerController>();
        _animator = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        TickWalk(Time.deltaTime);
    }

    public void Cancel()
    {
        CancelDashOnly();
        ClearWalk();
    }

    public void ClearWalk()
    {
        _hasWalkDest = false;
        _walkFace = null;
        _walkPlanarVelocity = Vector3.zero;
        ApplyWalkAnim(false, Vector3.zero);
    }

    /// <summary>Planar walk used by NPC chase / kite when no <see cref="PlayerController"/>.</summary>
    public void SetWalkDestination(Vector3 worldPoint, Transform faceTarget = null, float speed = -1f, float stopDistance = -1f)
    {
        if (IsBusy && _routine != null)
            return;

        _walkDest = worldPoint;
        _walkDest.y = transform.position.y;
        _walkFace = faceTarget;
        _walkSpeed = speed > 0.1f ? speed : defaultWalkSpeed;
        _walkStop = stopDistance > 0.05f ? stopDistance : walkStopDistance;
        _hasWalkDest = true;
    }

    void TickWalk(float dt)
    {
        if (!_hasWalkDest || (_routine != null))
            return;

        var to = _walkDest - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude <= _walkStop * _walkStop)
        {
            ClearWalk();
            return;
        }

        var dir = to.normalized;
        if (_walkFace)
        {
            var face = _walkFace.position - transform.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.001f)
            {
                var faceRot = Quaternion.LookRotation(face.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, faceRot, walkRotateSpeed * dt);
            }
        }
        else
        {
            var faceRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, faceRot, walkRotateSpeed * dt);
        }

        _walkPlanarVelocity = dir * _walkSpeed;
        if (_cc && _cc.enabled)
            _cc.SimpleMove(_walkPlanarVelocity);
        else
            transform.position += _walkPlanarVelocity * dt;

        ApplyWalkAnim(true, _walkPlanarVelocity);
    }

    void ApplyWalkAnim(bool moving, Vector3 planar)
    {
        if (!_animator)
            return;

        RefreshAnimCache();
        var local = transform.InverseTransformDirection(planar);
        if (_hasWarriorMoving)
        {
            _animator.SetBool(WarriorAnimParams.Moving, moving);
            _animator.SetFloat(WarriorAnimParams.VelocityX, local.x);
            _animator.SetFloat(WarriorAnimParams.VelocityZ, local.z);
        }

        if (_hasRpgMoving)
        {
            _animator.SetBool(RpgAnimParams.Moving, moving);
            _animator.SetFloat(RpgAnimParams.VelocityX, local.x);
            _animator.SetFloat(RpgAnimParams.VelocityZ, local.z);
        }
    }

    void RefreshAnimCache()
    {
        if (!_animator)
            return;
        var ctrl = _animator.runtimeAnimatorController;
        if (ctrl == _cachedAnimController)
            return;
        _cachedAnimController = ctrl;
        _hasWarriorMoving = false;
        _hasRpgMoving = false;
        if (!ctrl)
            return;
        foreach (var p in _animator.parameters)
        {
            if (p.nameHash == WarriorAnimParams.Moving)
                _hasWarriorMoving = true;
            if (p.nameHash == RpgAnimParams.Moving)
                _hasRpgMoving = true;
        }
    }

    /// <summary>World-space dash used by combat AI (kite / explicit retreat).</summary>
    public void DashWorld(Vector3 worldDir, DashKind kind)
    {
        float dist;
        float dur;
        switch (kind)
        {
            case DashKind.Roll:
                dist = rollDistance;
                dur = rollDuration;
                break;
            case DashKind.Kite:
                dist = kiteDistance;
                dur = kiteDuration;
                break;
            default:
                dist = dodgeDistance;
                dur = dodgeDuration;
                break;
        }

        DashWorld(worldDir, dist, dur, kind);
    }

    public void DashWorld(Vector3 worldDir, float distance, float duration)
        => DashWorld(worldDir, distance, duration, DashKind.Dodge);

    public void DashWorld(Vector3 worldDir, float distance, float duration, DashKind kind)
    {
        worldDir.y = 0f;
        if (worldDir.sqrMagnitude < 0.0001f)
            worldDir = -transform.forward;
        worldDir.Normalize();

        duration = Mathf.Max(0.05f, duration);
        StartDash(worldDir * (distance / duration), duration, kind);
    }

    /// <summary>Close only the needed gap forward (avoids full-dash flash when slightly out of range).</summary>
    public void CloseGapForward(float gapMeters, DashKind kind)
    {
        float maxDist;
        float baseDur;
        switch (kind)
        {
            case DashKind.Roll:
                maxDist = rollDistance;
                baseDur = rollDuration;
                break;
            case DashKind.Kite:
                maxDist = kiteDistance;
                baseDur = kiteDuration;
                break;
            default:
                maxDist = dodgeDistance;
                baseDur = dodgeDuration;
                break;
        }

        gapMeters = Mathf.Clamp(gapMeters, 0.2f, maxDist);
        var speed = maxDist / Mathf.Max(0.05f, baseDur);
        var duration = Mathf.Clamp(gapMeters / Mathf.Max(0.1f, speed), 0.12f, baseDur);
        DashWorld(transform.forward, gapMeters, duration, kind);
    }

    /// <summary>Local relative to facing: +Z forward, +X right.</summary>
    public void DashLocal(Vector3 localDir, DashKind kind)
    {
        localDir.y = 0f;
        if (localDir.sqrMagnitude < 0.0001f)
            localDir = Vector3.back;
        localDir.Normalize();
        DashWorld(transform.TransformDirection(localDir), kind);
    }

    public void PlayDodgeFromSlot(string slotId)
    {
        DashLocal(LocalDirFromSlot(slotId), DashKind.Dodge);
    }

    public void PlayRollFromSlot(string slotId)
    {
        DashLocal(LocalDirFromSlot(slotId), DashKind.Roll);
    }

    public void PlayDodgeFromCommand(CombatMovePlaybackCommand cmd)
    {
        DashLocal(LocalDirFromDodgeAction(cmd), DashKind.Dodge);
    }

    public void PlayRollFromCommand(CombatMovePlaybackCommand cmd)
    {
        DashLocal(LocalDirFromRollAction(cmd), DashKind.Roll);
    }

    static Vector3 LocalDirFromSlot(string slotId)
    {
        if (string.IsNullOrEmpty(slotId))
            return Vector3.back;

        if (slotId.EndsWith(".left", System.StringComparison.OrdinalIgnoreCase))
            return Vector3.left;
        if (slotId.EndsWith(".right", System.StringComparison.OrdinalIgnoreCase))
            return Vector3.right;
        if (slotId.EndsWith(".forward", System.StringComparison.OrdinalIgnoreCase))
            return Vector3.forward;
        return Vector3.back;
    }

    static Vector3 LocalDirFromDodgeAction(CombatMovePlaybackCommand cmd)
    {
        var src = cmd.source ?? string.Empty;
        if (src.EndsWith(".left", System.StringComparison.OrdinalIgnoreCase)
            || cmd.action == RpgAnimParams.DodgeLeft)
            return Vector3.left;
        if (src.EndsWith(".right", System.StringComparison.OrdinalIgnoreCase)
            || cmd.action == RpgAnimParams.DodgeRight)
            return Vector3.right;
        if (src.EndsWith(".forward", System.StringComparison.OrdinalIgnoreCase))
            return Vector3.forward;
        return Vector3.back;
    }

    static Vector3 LocalDirFromRollAction(CombatMovePlaybackCommand cmd)
    {
        var src = cmd.source ?? string.Empty;
        if (src.EndsWith(".left", System.StringComparison.OrdinalIgnoreCase)
            || cmd.action == RpgAnimParams.RollLeft)
            return Vector3.left;
        if (src.EndsWith(".right", System.StringComparison.OrdinalIgnoreCase)
            || cmd.action == RpgAnimParams.RollRight)
            return Vector3.right;
        if (src.EndsWith(".forward", System.StringComparison.OrdinalIgnoreCase)
            || cmd.action == RpgAnimParams.RollForward)
            return Vector3.forward;
        return Vector3.back;
    }

    void StartDash(Vector3 worldVelocity, float duration, DashKind kind)
    {
        ClearWalk();
        CancelDashOnly();
        _player?.CancelMovement();
        _activeKind = kind;
        _activePlanarVelocity = worldVelocity;
        _busyUntil = Time.time + duration;
        _routine = StartCoroutine(DashRoutine(worldVelocity, duration));
    }

    void CancelDashOnly()
    {
        if (_routine != null)
        {
            StopCoroutine(_routine);
            _routine = null;
        }

        _busyUntil = 0f;
        _activePlanarVelocity = Vector3.zero;
    }

    IEnumerator DashRoutine(Vector3 worldVelocity, float duration)
    {
        var end = Time.time + duration;
        while (Time.time < end)
        {
            _activePlanarVelocity = worldVelocity;
            if (_cc && _cc.enabled)
                _cc.SimpleMove(worldVelocity);
            else
                transform.position += worldVelocity * Time.deltaTime;

            yield return null;
        }

        // Hard stop — prevents leftover CharacterController slide after dodge/roll.
        _activePlanarVelocity = Vector3.zero;
        if (_cc && _cc.enabled)
            _cc.SimpleMove(Vector3.zero);

        _player?.CancelMovement();
        _routine = null;
        _busyUntil = Time.time; // clear busy immediately when routine ends
    }
}
