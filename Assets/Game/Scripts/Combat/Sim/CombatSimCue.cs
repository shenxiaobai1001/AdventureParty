using System;
using UnityEngine;

/// <summary>One step in the combat-sim QA queue.</summary>
public enum CombatSimCueKind
{
    /// <summary>Idle pause so anim can finish.</summary>
    Wait = 0,

    /// <summary>Teleport player to a band relative to this NPC (flat XZ).</summary>
    PlacePlayer = 1,

    /// <summary>Refill fight endurance (and optionally clear stagger).</summary>
    ResetPlayerState = 2,

    /// <summary>
    /// Emit one attack signal and force the player's next defense intent.
    /// Uses <see cref="CombatSimCue.forceIntent"/> + <see cref="CombatSimCue.forceResolveSuccess"/>.
    /// </summary>
    SignalForced = 3,

    /// <summary>
    /// Stop emitting signals and let CombatBrain offense run (靠近 / 突进|滚翻 / 攻击).
    /// Waits until expected decision keyword appears or timeout.
    /// </summary>
    WaitOffense = 4,

    /// <summary>
    /// Directly play current-weapon move slots (anim smoke test, no AI).
    /// Uses <see cref="CombatSimCue.animSlots"/> pipe-separated slot ids.
    /// </summary>
    AnimTemplateSweep = 5,

    /// <summary>Log a marker in Console for human QA.</summary>
    Marker = 6,
}

public enum CombatSimPlaceBand
{
    Melee = 0,
    Dash = 1,
    Approach = 2,
}

[Serializable]
public class CombatSimCue
{
    public CombatSimCueKind kind = CombatSimCueKind.Wait;

    [Tooltip("Wait / post-cue settle seconds.")]
    public float duration = 0.8f;

    [Tooltip("PlacePlayer band.")]
    public CombatSimPlaceBand placeBand = CombatSimPlaceBand.Melee;

    [Tooltip("SignalForced: Defend or Dodge.")]
    public CombatBrainIntent forceIntent = CombatBrainIntent.Defend;

    [Tooltip("SignalForced: true=成功结算，false=失败结算。")]
    public bool forceResolveSuccess = true;

    [Tooltip("ResetPlayerState: also clear stagger.")]
    public bool clearStagger = true;

    [Tooltip("WaitOffense: substring match on [决策] label, e.g. 攻击 / 突进 / 前滚翻 / 靠近 / 拉开.")]
    public string expectDecisionContains = "攻击";

    [Tooltip("WaitOffense / AnimTemplateSweep timeout.")]
    public float timeout = 4f;

    [Tooltip("AnimTemplateSweep: slot ids separated by | e.g. melee.attack_1|melee.block|melee.dodge.back")]
    public string animSlots = "";

    [Tooltip("Marker / log label.")]
    public string note = "";
}
