using System;
using System.Collections.Generic;

using UnityEngine;

/// <summary>
/// The player's abilities: the one facade the bar, the skill tree window and the fight code talk to.
/// Learning and skill points are real. The effects of the abilities are stubs that do nothing or
/// return a neutral value until plan step 2 fills them (marked "Step 2").
/// </summary>
/// <remarks>
/// The state lives in <see cref="RunState"/> (<see cref="GameSession.Run"/>), not in this component:
/// a scene change destroys the component, the run keeps learned abilities, points, cooldowns and the guard.
/// The component reads the run on every call, so a new run (<see cref="GameSession.Reset"/>) needs no extra work.
/// The tree is a field, so a test can set it without any asset (<see cref="Tree"/>).
/// </remarks>
public class PlayerAbilities : MonoBehaviour {
    /// <summary>How many abilities the bar shows.</summary>
    public const int BarSize = 4;

    [SerializeField] private SkillTreeDefinition tree;

    /// <summary>Raised after anything changed that the bar or the window shows (learned, points, cooldowns, tree).</summary>
    public event Action Changed;

    /// <summary>The skill tree this player learns from. Setting it also grants the start abilities of that tree.</summary>
    public SkillTreeDefinition Tree {
        get { return tree; }
        set {
            tree = value;
            EnsureStartAbilities();
            RaiseChanged();
        }
    }

    private static RunState Run {
        get { return GameSession.Run; }
    }

    /// <summary>Skill points left to spend.</summary>
    public int SkillPoints {
        get {
            EnsureStartAbilities();
            return Run.skillPoints;
        }
    }

    private void Awake() {
        EnsureStartAbilities();
    }

    /// <summary>
    /// First access in a run: puts the start abilities of the tree into the run (Brace, no point needed).
    /// Without a tree nothing happens and the next access tries again.
    /// </summary>
    private void EnsureStartAbilities() {
        RunState run = Run;
        if (run.startAbilitiesGranted || tree == null) {
            return;
        }
        foreach (AbilityDefinition ability in tree.startAbilities) {
            if (ability != null) {
                run.AddLearned(ability.id);
            }
        }
        run.startAbilitiesGranted = true;
    }

    private void RaiseChanged() {
        Changed?.Invoke();
    }

    /// <summary>True if the ability was learned in this run.</summary>
    public bool IsLearned(AbilityDefinition ability) {
        EnsureStartAbilities();
        return ability != null && Run.IsLearned(ability.id);
    }

    /// <summary>
    /// Learning needs a point, a node that is not learned yet and every required ability learned.
    /// It costs no turn and works at any time.
    /// </summary>
    /// <param name="reason">Why not, as a line for the window. Empty if it works.</param>
    public bool CanLearn(SkillNode node, out string reason) {
        EnsureStartAbilities();
        reason = "";
        if (node == null || node.ability == null || tree == null || tree.FindNode(node.ability) == null) {
            reason = "This is not part of the skill tree.";
            return false;
        }
        if (IsLearned(node.ability)) {
            reason = "Already learned.";
            return false;
        }
        foreach (AbilityDefinition required in node.requires) {
            if (!IsLearned(required)) {
                reason = "Requires " + (required != null ? required.displayName : "a missing ability") + ".";
                return false;
            }
        }
        if (Run.skillPoints <= 0) {
            reason = "No skill point left.";
            return false;
        }
        return true;
    }

    /// <summary>Spends one point and learns the node, if <see cref="CanLearn"/> allows it.</summary>
    /// <returns>True if it was learned</returns>
    public bool Learn(SkillNode node) {
        if (!CanLearn(node, out string _)) {
            return false;
        }
        Run.skillPoints--;
        Run.AddLearned(node.ability.id);
        RaiseChanged();
        return true;
    }

    /// <summary>
    /// An active, learned ability that is not cooling down can be used.
    /// </summary>
    /// <param name="reason">Why not, in the words of the log ("Brace is not ready (3 turns)."). Empty if it works.</param>
    public bool CanUse(AbilityDefinition ability, out string reason) {
        reason = "";
        if (ability == null || !IsLearned(ability)) {
            reason = "You have not learned that.";
            return false;
        }
        if (ability.kind != AbilityKind.Active) {
            reason = ability.displayName + " works on its own.";
            return false;
        }
        int remaining = GetRemainingCooldown(ability);
        if (remaining > 0) {
            reason = ability.displayName + " is not ready (" + remaining + (remaining == 1 ? " turn" : " turns") + ").";
            return false;
        }
        return true;
    }

    /// <summary>
    /// Uses an active ability (target is null for <see cref="AbilityTarget.Self"/>). Step 2 runs the effects,
    /// starts the cooldown, writes the log lines and ends the turn.
    /// </summary>
    /// <returns>True if the ability was used (the turn is spent)</returns>
    public bool TryUse(AbilityDefinition ability, EnemyController target) {
        // Step 2.
        return false;
    }

    /// <summary>Turns left before the ability is ready again, 0 if ready.</summary>
    public int GetRemainingCooldown(AbilityDefinition ability) {
        return ability == null ? 0 : Run.GetCooldown(ability.id);
    }

    /// <summary>
    /// The active abilities for the bar in the order they were learned, at most <see cref="BarSize"/>.
    /// </summary>
    public IReadOnlyList<AbilityDefinition> BarSlots {
        get {
            EnsureStartAbilities();
            List<AbilityDefinition> slots = new List<AbilityDefinition>();
            foreach (string id in Run.learned) {
                AbilityDefinition ability = tree != null ? tree.FindAbility(id) : null;
                if (ability != null && ability.kind == AbilityKind.Active && slots.Count < BarSize) {
                    slots.Add(ability);
                }
            }
            return slots;
        }
    }

    // ---- Hooks for the fight (called by EnemyController, PlayerController, GameController) ----

    /// <summary>
    /// An enemy attacks: if Brace is up, it is spent and the hit misses. Step 2 (also logs and the riposte).
    /// </summary>
    /// <returns>True if the hit is absorbed and must deal no damage</returns>
    public bool TryConsumeGuard(EnemyController attacker) {
        // Step 2.
        return false;
    }

    /// <summary>Potion healing after the passives (Bitter Measure). Step 2; until then the heal stays as it is.</summary>
    public int ModifyPotionHeal(int heal) {
        // Step 2.
        return heal;
    }

    /// <summary>
    /// A deadly hit is about to kill the player: Not Yet Written Off may keep him at 1 health. Step 2.
    /// </summary>
    /// <remarks>Virtual only so the playtest (AB1) can probe the "caught" branch of PreventDeath; step 2 may drop it.</remarks>
    /// <returns>True if the player survives (the caller sets the health to 1)</returns>
    public virtual bool TryCheatDeath() {
        // Step 2.
        return false;
    }

    /// <summary>
    /// Counts every cooldown down by one turn, called after each round (<see cref="GameController.EndPlayerTurn"/>).
    /// An ability with <see cref="AbilityDefinition.cooldownOnlyInCombat"/> only counts if an enemy is awake.
    /// </summary>
    /// <remarks>
    /// Step 2 note: the tick of the turn in which an ability was used comes right after the use,
    /// so the cooldown set by TryUse has to account for it.
    /// </remarks>
    public void TickCooldowns(bool anyEnemyAwake) {
        EnsureStartAbilities();
        bool changed = false;
        // Backwards: SetCooldown deletes the record of an ability that is ready again.
        for (int i = Run.cooldowns.Count - 1; i >= 0; i--) {
            CooldownRecord record = Run.cooldowns[i];
            AbilityDefinition ability = tree != null ? tree.FindAbility(record.id) : null;
            if (ability != null && ability.cooldownOnlyInCombat && !anyEnemyAwake) {
                continue;
            }
            Run.SetCooldown(record.id, record.remaining - 1);
            changed = true;
        }
        if (changed) {
            RaiseChanged();
        }
    }
}
