using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Kenshi-style unit control: selected via camera LMB, move to floor point with RMB.
/// Casual Relax locomotion with walk/run toggle (R). Combat uses fixed combat speed.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public enum CasualLocomotionMode
    {
        Walk,
        Run,
    }

    public static PlayerController Selected { get; private set; }

    [Header("Movement")]
    [Tooltip("Casual walk speed.")]
    public float walkSpeed = 3.5f;

    [Tooltip("Casual run speed.")]
    public float runSpeed = 6f;

    [Tooltip("Combat move speed (armed walk).")]
    public float combatMoveSpeed = 3.2f;

    public float stoppingDistance = 0.2f;
    public float rotationSpeed = 540f;

    [Header("Animation")]
    [Tooltip("Local-space Z velocity scale while walking in casual mode.")]
    public float walkAnimSpeed = RpgAnimParams.WalkBlendSpeed;

    [Tooltip("Armed locomotion blend (combat stance).")]
    public float combatAnimSpeed = 1.1f;

    [Tooltip("Multiplier on Warrior AnimationSpeed while walking in combat (1 = normal).")]
    public float combatWalkAnimSpeedMultiplier = 2f;

    [Header("Ground")]
    public LayerMask groundLayers = ~0;
    public float groundRayMaxDistance = 200f;

    CharacterController _characterController;
    Animator _animator;
    PlayerStanceController _stance;
    PlayerActivityController _activity;
    CombatMotor _combatMotor;
    Vector3 _destination;
    bool _hasDestination;
    bool _isSelected;
    Vector3 _currentPlanarVelocity;
    CasualLocomotionMode _casualLocomotion = CasualLocomotionMode.Walk;
    bool _hasRpgVelocityParams;
    bool _hasWarriorMovingParam;
    bool _hasWarriorVelocityParams;
    bool _hasWarriorAnimSpeedParam;
    RuntimeAnimatorController _cachedAnimController;

    public bool IsSelected => _isSelected;
    public CasualLocomotionMode CasualLocomotion => _casualLocomotion;

    public bool IsStandingStill =>
        !_hasDestination &&
        _currentPlanarVelocity.sqrMagnitude < 0.01f &&
        (!_characterController || _characterController.velocity.magnitude < 0.15f);

    public static void Select(PlayerController player)
    {
        if (Selected == player)
            return;

        if (Selected)
            Selected.SetSelected(false);

        Selected = player;
        if (player)
            player.SetSelected(true);
    }

    public static void ClearSelection()
    {
        if (!Selected)
            return;

        Selected.SetSelected(false);
        Selected = null;
    }

    /// <summary>Prefer Teammate / Player; never return NPC/Enemy clones.</summary>
    public static PlayerController FindPreferredSelectable()
    {
        PlayerController fallback = null;
        foreach (var p in Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
        {
            if (!p || !p.isActiveAndEnabled)
                continue;
            if (GameTags.IsHostileOrNpc(p.gameObject))
                continue;
            if (GameTags.IsTeammate(p.gameObject))
                return p;
            fallback ??= p;
        }

        return fallback;
    }

    void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _animator = GetComponentInChildren<Animator>();
        _stance = GetComponent<PlayerStanceController>();
        _activity = GetComponent<PlayerActivityController>();

        if (!_activity)
            _activity = gameObject.AddComponent<PlayerActivityController>();

        if (_animator && !_animator.GetComponent<RpgAnimatorEvents>())
            _animator.gameObject.AddComponent<RpgAnimatorEvents>();

        // Hero movement is CharacterController-driven; attack root motion sinks the mesh into the ground.
        if (_animator)
            _animator.applyRootMotion = false;

        if (!GetComponent<EquipmentPickupInteractor>())
            gameObject.AddComponent<EquipmentPickupInteractor>();

        if (!GetComponent<CombatMovePlayer>())
            gameObject.AddComponent<CombatMovePlayer>();

        if (!GetComponent<CombatHealth>())
            gameObject.AddComponent<CombatHealth>();

        // Combat brain is for player-squad only; NPC clones must not auto-kite.
        if (!GameTags.IsHostileOrNpc(gameObject))
        {
            if (!GetComponent<CombatBrain>())
                gameObject.AddComponent<CombatBrain>();

            if (!GetComponent<CombatEndurance>())
                gameObject.AddComponent<CombatEndurance>();

            if (!GetComponent<CombatEnduranceBar>())
                gameObject.AddComponent<CombatEnduranceBar>();

            if (!GetComponent<CombatMotor>())
                gameObject.AddComponent<CombatMotor>();
        }

        _combatMotor = GetComponent<CombatMotor>();
    }

    void Start()
    {
        if (Selected)
            return;

        // Prefer a Teammate when multiple PlayerControllers exist (player + NPC clones).
        var players = FindObjectsOfType<PlayerController>();
        PlayerController teammate = null;
        for (var i = 0; i < players.Length; i++)
        {
            var p = players[i];
            if (p && GameTags.IsTeammate(p.gameObject))
            {
                teammate = p;
                break;
            }
        }

        if (teammate)
            Select(teammate);
        else if (players.Length == 1 && players[0] == this)
            Select(this);
    }

    void Update()
    {
        if (!_isSelected)
        {
            StopLocomotion();
            return;
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            var pickupInteractor = GetComponent<EquipmentPickupInteractor>();
            if (pickupInteractor != null && pickupInteractor.HasPickupInRange())
                pickupInteractor.TryManualPickupNearest();
            else
                TryToggleCasualLocomotion();
        }

        if (Input.GetMouseButtonDown(1)
            && !IsPointerOverUi()
            && !IsMovementBlocked()
            && !UIFloatOperationPanel.BlocksWorldInput
            && !WorldContextMenuInput.ConsumedRmbThisFrame
            && !IsRmbOnContextTarget())
            TrySetDestinationFromMouse();

        UpdateMovement();
        UpdateAnimatorLocomotion();
    }

    public void SetSelected(bool selected)
    {
        _isSelected = selected;

        if (!selected)
        {
            _hasDestination = false;
            StopLocomotion();
        }
    }

    public void CancelMovement()
    {
        _hasDestination = false;
        _currentPlanarVelocity = Vector3.zero;
    }

    /// <summary>Used by combat AI to close distance while reusing walk/run locomotion anims.</summary>
    public void SetDestination(Vector3 worldPoint)
    {
        _destination = worldPoint;
        _hasDestination = true;
    }

    public void SetCasualLocomotion(CasualLocomotionMode mode)
    {
        _casualLocomotion = mode;
    }

    void TryToggleCasualLocomotion()
    {
        if (_stance && (_stance.CurrentStance != PlayerStanceController.StanceMode.Casual || _stance.IsSwitching))
            return;

        SetCasualLocomotion(_casualLocomotion == CasualLocomotionMode.Walk
            ? CasualLocomotionMode.Run
            : CasualLocomotionMode.Walk);
    }

    bool IsMovementBlocked()
    {
        if (_activity && _activity.IsResting)
            return true;

        // Dodge/roll own the motion; kite still blocks click-move but drives walk anim via motor velocity.
        if (_combatMotor && _combatMotor.IsBusy && !_combatMotor.DrivesLocomotion)
            return true;

        return _stance && _stance.IsSwitching;
    }

    bool IsInCombatStance =>
        _stance && _stance.CurrentStance == PlayerStanceController.StanceMode.Combat;

    float CurrentMoveSpeed
    {
        get
        {
            if (_activity && _activity.IsStealthing)
                return _activity.GetCrouchWalkSpeed();

            if (!IsInCombatStance)
                return _casualLocomotion == CasualLocomotionMode.Run ? runSpeed : walkSpeed;

            return combatMoveSpeed;
        }
    }

    void TrySetDestinationFromMouse()
    {
        if (_activity && _activity.IsResting)
            return;

        if (_combatMotor && _combatMotor.IsBusy)
            return;

        var cam = Camera.main;
        if (!cam)
            return;

        var ray = cam.ScreenPointToRay(Input.mousePosition);
        var hits = Physics.RaycastAll(ray, groundRayMaxDistance, groundLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var hit in hits)
        {
            if (hit.collider.GetComponentInParent<PlayerController>() == this)
                continue;

            if (hit.normal.y < 0.5f)
                continue;

            _destination = hit.point;
            _hasDestination = true;
            return;
        }
    }

    void UpdateMovement()
    {
        if (_combatMotor && _combatMotor.IsBusy && !_combatMotor.DrivesLocomotion)
        {
            _hasDestination = false;
            _currentPlanarVelocity = Vector3.zero;
            return;
        }

        // Kite motor owns planar motion this frame.
        if (_combatMotor && _combatMotor.DrivesLocomotion)
        {
            _hasDestination = false;
            _currentPlanarVelocity = _combatMotor.ActivePlanarVelocity;
            return;
        }

        if (IsMovementBlocked())
        {
            _currentPlanarVelocity = Vector3.zero;
            return;
        }

        if (!_hasDestination)
        {
            _currentPlanarVelocity = Vector3.zero;
            return;
        }

        var toTarget = _destination - transform.position;
        toTarget.y = 0f;

        if (toTarget.sqrMagnitude <= stoppingDistance * stoppingDistance)
        {
            _hasDestination = false;
            _currentPlanarVelocity = Vector3.zero;
            return;
        }

        var direction = toTarget.normalized;
        var moveSpeed = CurrentMoveSpeed;

        // Combat + locked engage target: face the foe and strafe (Unlocks WalkLeft/Right/Back).
        var faceTarget = CombatEngageService.CurrentTarget;
        if (IsInCombatStance && faceTarget && faceTarget != transform)
        {
            var face = faceTarget.position - transform.position;
            face.y = 0f;
            if (face.sqrMagnitude > 0.001f)
            {
                var faceRot = Quaternion.LookRotation(face.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    faceRot,
                    rotationSpeed * Time.deltaTime);
            }
        }
        else
        {
            var targetRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                rotationSpeed * Time.deltaTime);
        }

        _currentPlanarVelocity = direction * moveSpeed;
        _characterController.SimpleMove(_currentPlanarVelocity);
    }

    void RefreshAnimParamCache()
    {
        if (!_animator)
            return;

        var controller = _animator.runtimeAnimatorController;
        if (controller == _cachedAnimController)
            return;

        _cachedAnimController = controller;
        _hasRpgVelocityParams = false;
        _hasWarriorMovingParam = false;
        _hasWarriorVelocityParams = false;
        _hasWarriorAnimSpeedParam = false;
        if (!controller)
            return;

        var parameters = _animator.parameters;
        for (var i = 0; i < parameters.Length; i++)
        {
            var hash = parameters[i].nameHash;
            if (hash == RpgAnimParams.VelocityZ)
                _hasRpgVelocityParams = true;
            if (hash == WarriorAnimParams.Moving)
                _hasWarriorMovingParam = true;
            if (hash == WarriorAnimParams.VelocityZ)
                _hasWarriorVelocityParams = true;
            if (hash == WarriorAnimParams.AnimationSpeed)
                _hasWarriorAnimSpeedParam = true;
        }
    }

    void UpdateAnimatorLocomotion()
    {
        if (!_animator)
            return;

        RefreshAnimParamCache();

        var motorHidesLoco = _combatMotor && _combatMotor.IsBusy && !_combatMotor.DrivesLocomotion;
        if (motorHidesLoco || (_stance && _stance.IsSwitching) || (_activity && _activity.IsResting))
        {
            if (_hasRpgVelocityParams)
            {
                _animator.SetFloat(RpgAnimParams.VelocityX, 0f);
                _animator.SetFloat(RpgAnimParams.VelocityZ, 0f);
                _animator.SetBool(RpgAnimParams.Moving, false);
                _animator.SetBool(RpgAnimParams.Sprint, false);
            }

            if (_hasWarriorMovingParam || _hasWarriorVelocityParams)
                WarriorAnimParams.ClearLocomotion(_animator);
            if (_hasWarriorAnimSpeedParam)
                _animator.SetFloat(WarriorAnimParams.AnimationSpeed, 1f);
            return;
        }

        var planar = _currentPlanarVelocity;
        if (_combatMotor && _combatMotor.DrivesLocomotion)
            planar = _combatMotor.ActivePlanarVelocity;

        var speed = planar.magnitude;
        var isMoving = speed > 0.05f;
        var isCasual = !IsInCombatStance;
        var isStealthing = _activity && _activity.IsStealthing;
        var isCasualRun = isCasual && !isStealthing && _casualLocomotion == CasualLocomotionMode.Run;
        var blendSpeed = isCasual
            ? (isCasualRun ? RpgAnimParams.RunBlendSpeed : walkAnimSpeed)
            : combatAnimSpeed;
        var moveSpeed = Mathf.Max(CurrentMoveSpeed, 0.01f);
        var hasEngageTarget = CombatEngageService.CurrentTarget
                              && CombatEngageService.CurrentTarget != transform;

        if (_hasRpgVelocityParams)
            _animator.SetBool(RpgAnimParams.Crouch, isStealthing);

        var local = isMoving
            ? transform.InverseTransformDirection(planar) / moveSpeed
            : Vector3.zero;

        if (_hasRpgVelocityParams)
        {
            _animator.SetFloat(RpgAnimParams.VelocityX, local.x * blendSpeed);
            _animator.SetFloat(RpgAnimParams.VelocityZ, local.z * blendSpeed);
            _animator.SetBool(RpgAnimParams.Moving, isMoving);
            _animator.SetBool(RpgAnimParams.Sprint, isCasualRun);
        }

        // Warrior 8-dir walk: Moving + Velocity X/Z. Casual (sheathed) must still set Moving.
        if (_hasWarriorMovingParam || _hasWarriorVelocityParams)
        {
            var targeting = !isCasual && (hasEngageTarget || isMoving);
            var warriorBlend = isCasual
                ? WarriorAnimParams.CasualWalkBlendSpeed
                : WarriorAnimParams.WalkBlendSpeed;
            // Prefer combatAnimSpeed when armed so Inspector tuning applies.
            if (!isCasual)
                warriorBlend = combatAnimSpeed;

            WarriorAnimParams.SetLocomotion(
                _animator,
                local.x * warriorBlend,
                local.z * warriorBlend,
                isMoving,
                targeting);

            if (_hasWarriorAnimSpeedParam)
            {
                var animSpeed = (!isCasual && isMoving)
                    ? Mathf.Max(0.1f, combatWalkAnimSpeedMultiplier)
                    : 1f;
                _animator.SetFloat(WarriorAnimParams.AnimationSpeed, animSpeed);
            }
        }
    }

    void StopLocomotion()
    {
        _currentPlanarVelocity = Vector3.zero;

        if (!_animator)
            return;

        RefreshAnimParamCache();
        if (_hasRpgVelocityParams)
        {
            _animator.SetFloat(RpgAnimParams.VelocityX, 0f);
            _animator.SetFloat(RpgAnimParams.VelocityZ, 0f);
            _animator.SetBool(RpgAnimParams.Moving, false);
            _animator.SetBool(RpgAnimParams.Sprint, false);
        }

        if (_hasWarriorMovingParam || _hasWarriorVelocityParams)
            WarriorAnimParams.ClearLocomotion(_animator);
        if (_hasWarriorAnimSpeedParam)
            _animator.SetFloat(WarriorAnimParams.AnimationSpeed, 1f);
    }

    bool IsRmbOnContextTarget()
    {
        var cam = Camera.main;
        if (!cam)
            return false;

        var ray = cam.ScreenPointToRay(Input.mousePosition);
        var hits = Physics.RaycastAll(ray, groundRayMaxDistance, groundLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        for (var i = 0; i < hits.Length; i++)
        {
            var col = hits[i].collider;
            if (!col)
                continue;

            var other = col.GetComponentInParent<PlayerController>();
            var go = other ? other.gameObject : col.transform.root.gameObject;
            if (GameTags.IsContextTarget(go))
                return true;
        }

        return false;
    }

    static bool IsPointerOverUi()
    {
        return EventSystem.current && EventSystem.current.IsPointerOverGameObject();
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (!_hasDestination)
            return;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(_destination, 0.25f);
        Gizmos.DrawLine(transform.position, _destination);
    }
#endif
}
