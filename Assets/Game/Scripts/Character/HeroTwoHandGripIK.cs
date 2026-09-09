using UnityEngine;

/// <summary>
/// Pulls the left hand onto a two-handed weapon grip after animation.
/// Uses a simple two-bone arm IK in LateUpdate (no Animation Rigging package required).
/// </summary>
[DisallowMultipleComponent]
public class HeroTwoHandGripIK : MonoBehaviour
{
    public const string OffHandGripSocketName = "Socket_Grip_OffHand";

    [Header("Refs")]
    [SerializeField] Animator animator;
    [SerializeField] HeroWeaponVisual weaponVisual;
    [SerializeField] PlayerStanceController stance;

    [Header("Blend")]
    [Range(0f, 1f)]
    [Tooltip("How strongly the left hand is pulled to the grip.")]
    public float weight = 1f;

    [Tooltip("Seconds to ease IK on/off when drawing or sheathing.")]
    public float blendSeconds = 0.2f;

    [Header("Elbow Pole (left arm)")]
    [Tooltip("How far the elbow hint sits to the character's left (opens the shoulder).")]
    public float elbowOutward = 0.45f;

    [Tooltip("Forward/back bias of the elbow hint in character space (+ = forward).")]
    public float elbowForward = -0.05f;

    [Tooltip("Up/down bias of the elbow hint in character space (+ = up).")]
    public float elbowUp = -0.05f;

    [Header("Debug")]
    public bool drawGizmos = true;

    float _weight;
    float _pauseUntil;
    Transform _upper;
    Transform _lower;
    Transform _hand;
    Transform _grip;
    Vector3 _lastPole;
    Vector3 _lastElbow;

    void Awake()
    {
        if (!animator)
            animator = GetComponentInChildren<Animator>();
        if (!weaponVisual)
            weaponVisual = GetComponent<HeroWeaponVisual>();
        if (!stance)
            stance = GetComponent<PlayerStanceController>();
    }

    /// <summary>Temporarily disable IK (e.g. left-hand kick / shove clips).</summary>
    public void PauseForSeconds(float seconds)
    {
        if (seconds <= 0f)
            return;
        _pauseUntil = Mathf.Max(_pauseUntil, Time.time + seconds);
    }

    void LateUpdate()
    {
        var want = ShouldApplyIk() ? weight : 0f;
        var speed = blendSeconds > 0.01f ? (1f / blendSeconds) : 100f;
        _weight = Mathf.MoveTowards(_weight, want, speed * Time.deltaTime);

        if (_weight < 0.001f)
            return;

        if (!EnsureBones())
            return;

        _grip = ResolveGrip();
        if (!_grip)
            return;

        SolveLeftArm(_grip.position, _grip.rotation, _weight);
    }

    bool ShouldApplyIk()
    {
        if (!weaponVisual || weight <= 0f)
            return false;

        if (Time.time < _pauseUntil)
            return false;

        if (stance && stance.CurrentStance != PlayerStanceController.StanceMode.Combat)
            return false;

        var loadout = weaponVisual.CurrentLoadout;
        if (loadout == null || loadout.gripMode != CombatGripMode.TwoHanded)
            return false;

        var weapon = loadout.primaryHand;
        if (!weapon || !weapon.useOffHandGripIk)
            return false;

        if (!HeroWeaponVisual.SupportsOffHandGripIk(weapon.category))
            return false;

        return weaponVisual.GetDrawnPrimaryInstance();
    }

    /// <summary>
    /// True while base-layer clip/state looks like an attack (Warrior / RPG packs).
    /// </summary>
    bool IsAttackAnimating()
    {
        if (!animator || !animator.isActiveAndEnabled)
            return false;

        if (LayerLooksLikeAttack(0))
            return true;

        // Some Warrior setups put attacks on layer 1.
        if (animator.layerCount > 1 && LayerLooksLikeAttack(1))
            return true;

        return false;
    }

    bool LayerLooksLikeAttack(int layer)
    {
        if (StateLooksLikeAttack(animator.GetCurrentAnimatorStateInfo(layer)))
            return true;

        if (animator.IsInTransition(layer)
            && StateLooksLikeAttack(animator.GetNextAnimatorStateInfo(layer)))
            return true;

        var clips = animator.GetCurrentAnimatorClipInfo(layer);
        for (var i = 0; i < clips.Length; i++)
        {
            if (ClipNameLooksLikeAttack(clips[i].clip ? clips[i].clip.name : null))
                return true;
        }

        if (!animator.IsInTransition(layer))
            return false;

        var nextClips = animator.GetNextAnimatorClipInfo(layer);
        for (var i = 0; i < nextClips.Length; i++)
        {
            if (ClipNameLooksLikeAttack(nextClips[i].clip ? nextClips[i].clip.name : null))
                return true;
        }

        return false;
    }

    static bool StateLooksLikeAttack(AnimatorStateInfo info)
        => info.IsTag("Attack");

    static bool ClipNameLooksLikeAttack(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        // Exclude non-strike clips that happen to contain "Attack" as a substring.
        if (name.IndexOf("Unsheath", System.StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("Sheath", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return false;

        return name.IndexOf("Attack", System.StringComparison.OrdinalIgnoreCase) >= 0
            || name.IndexOf("MoveAttack", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    bool EnsureBones()
    {
        if (!animator || !animator.isHuman)
            return false;

        if (!_upper)
            _upper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        if (!_lower)
            _lower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        if (!_hand)
            _hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);

        return _upper && _lower && _hand;
    }

    Transform ResolveGrip()
    {
        var weapon = weaponVisual.GetDrawnPrimaryInstance();
        if (!weapon)
            return null;

        return HeroWeaponVisual.EnsureOffHandGripSocket(weapon, weaponVisual.CurrentLoadout?.primaryHand);
    }

    /// <summary>
    /// Character-space pole so the left elbow flares outward instead of collapsing into the chest.
    /// </summary>
    Vector3 ResolveElbowPole(Vector3 shoulderPos)
    {
        // Left arm: -right = character's left (opens the shoulder).
        return shoulderPos
            - transform.right * elbowOutward
            + transform.forward * elbowForward
            + transform.up * elbowUp;
    }

    /// <summary>
    /// Analytic two-bone IK with an explicit pole so elbow bend direction is controlled.
    /// </summary>
    void SolveLeftArm(Vector3 targetPos, Quaternion targetRot, float w)
    {
        var shoulderPos = _upper.position;
        var upperLen = Vector3.Distance(_upper.position, _lower.position);
        var lowerLen = Vector3.Distance(_lower.position, _hand.position);
        if (upperLen < 0.001f || lowerLen < 0.001f)
            return;

        var toTarget = targetPos - shoulderPos;
        var dist = toTarget.magnitude;
        var maxReach = upperLen + lowerLen - 0.002f;
        var minReach = Mathf.Abs(upperLen - lowerLen) + 0.002f;
        if (dist < 0.001f)
            return;
        if (dist > maxReach)
        {
            toTarget = toTarget.normalized * maxReach;
            dist = maxReach;
            targetPos = shoulderPos + toTarget;
        }
        else if (dist < minReach)
        {
            toTarget = toTarget.normalized * minReach;
            dist = minReach;
            targetPos = shoulderPos + toTarget;
        }

        var pole = IsAttackAnimating()
            ? _lower.position // follow attack clip elbow; only pin the hand
            : ResolveElbowPole(shoulderPos);
        var desiredElbow = ComputeElbowPosition(shoulderPos, targetPos, upperLen, lowerLen, pole);
        _lastPole = pole;
        _lastElbow = desiredElbow;

        RotateBoneToward(_upper, _lower.position, desiredElbow, w);
        RotateBoneToward(_lower, _hand.position, targetPos, w);

        _hand.rotation = Quaternion.Slerp(_hand.rotation, targetRot, w);
    }

    /// <summary>
    /// Elbow lies on the circle around the shoulder→hand axis; pole picks which side.
    /// </summary>
    static Vector3 ComputeElbowPosition(
        Vector3 shoulder, Vector3 hand, float upperLen, float lowerLen, Vector3 pole)
    {
        var toHand = hand - shoulder;
        var dist = toHand.magnitude;
        var dir = toHand / dist;

        // Distance along shoulder→hand to the elbow plane center.
        var along = (upperLen * upperLen - lowerLen * lowerLen + dist * dist) / (2f * dist);
        var heightSq = upperLen * upperLen - along * along;
        var height = Mathf.Sqrt(Mathf.Max(0f, heightSq));

        var mid = shoulder + dir * along;

        // Bend direction: perpendicular to reach axis, toward the pole.
        var toPole = pole - shoulder;
        var axis = Vector3.Cross(dir, toPole);
        if (axis.sqrMagnitude < 1e-8f)
        {
            // Pole nearly colinear — pick any stable perpendicular.
            axis = Vector3.Cross(dir, Vector3.up);
            if (axis.sqrMagnitude < 1e-8f)
                axis = Vector3.Cross(dir, Vector3.right);
        }

        var bend = Vector3.Cross(axis, dir).normalized;
        if (Vector3.Dot(bend, toPole) < 0f)
            bend = -bend;

        return mid + bend * height;
    }

    static void RotateBoneToward(Transform bone, Vector3 currentChildWorld, Vector3 desiredChildWorld, float w)
    {
        var from = currentChildWorld - bone.position;
        var to = desiredChildWorld - bone.position;
        if (from.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f)
            return;

        var rot = Quaternion.FromToRotation(from, to);
        bone.rotation = Quaternion.Slerp(bone.rotation, rot * bone.rotation, w);
    }

    void OnDrawGizmosSelected()
    {
        if (!drawGizmos)
            return;

        if (_grip)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(_grip.position, 0.03f);
            if (_hand)
                Gizmos.DrawLine(_hand.position, _grip.position);
        }

        if (_weight < 0.001f || !_upper)
            return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(_lastPole, 0.04f);
        Gizmos.DrawLine(_upper.position, _lastPole);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(_lastElbow, 0.035f);
        Gizmos.DrawLine(_upper.position, _lastElbow);
        Gizmos.DrawLine(_lastElbow, _grip ? _grip.position : _lastElbow);
    }
}
