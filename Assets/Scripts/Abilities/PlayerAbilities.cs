using System;
using System.Collections.Generic;

using Scripts;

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
        // A pure heal at full health would waste the turn and the cooldown (Luke, 2026-12-01); same words as the potion.
        if (IsOnlyHeal(ability)) {
            PlayerController player = GetComponent<PlayerController>();
            if (player != null && player.GetHealth() >= player.GetMaxHealth()) {
                reason = "You are already at full health.";
                return false;
            }
        }
        return true;
    }

    // True if every effect of the ability heals (Field Dressing); mixed abilities stay usable at full health.
    private static bool IsOnlyHeal(AbilityDefinition ability) {
        if (ability.effects == null || ability.effects.Count == 0) {
            return false;
        }
        foreach (AbilityEffect effect in ability.effects) {
            if (effect.kind != AbilityEffectKind.Heal) {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Uses an active ability (target is null for <see cref="AbilityTarget.Self"/>): checks <see cref="CanUse"/>
    /// and the target, runs the effects, writes the log lines, ends the player's turn (the enemies react, the
    /// cooldowns tick) and starts the cooldown. A refusal costs no turn and writes the reason to the log.
    /// </summary>
    /// <remarks>
    /// Reading of "cooldown 5": after the use the ability is gone for 5 full turns of the player and ready in the
    /// 6th. The cooldown is set after <see cref="GameController.EndPlayerTurn"/> returned, so the tick of the
    /// round in which the ability was used (it comes right after the enemies) does not eat into it. For
    /// <see cref="AbilityDefinition.cooldownOnlyInCombat"/> this also means the round of the use itself never
    /// counts: only the turns after it do, and only those with an awake enemy. An ability without effects
    /// (a data error) is refused like a missing target, without a log line for the player.
    /// </remarks>
    /// <returns>True if the ability was used (the turn is spent)</returns>
    public bool TryUse(AbilityDefinition ability, EnemyController target) {
        PlayerController player = GetComponent<PlayerController>();
        GameController game = player != null ? FindGameController() : null;
        if (game == null || !game.IsMyTurn(TurnOwner.Player)) {
            return false;
        }
        if (!CanUse(ability, out string reason)) {
            game.infoTab.StandardLogMessage(reason);
            return false;
        }
        if (ability.effects == null || ability.effects.Count == 0) {
            Debug.LogWarning("Ability '" + ability.id + "' has no effects and cannot be used.", ability);
            return false;
        }
        if (ability.target == AbilityTarget.AdjacentEnemy) {
            Vector2Int from = player.GetXY();
            if (target == null || !target.GetIsAlive()
                || game.GetDistanceToTile(from.x, from.y, target.GetXY().x, target.GetXY().y) != 1) {
                game.infoTab.StandardLogMessage("No enemy is within reach.");
                return false;
            }
        }

        AbilityEffects.Run(ability, player, ability.target == AbilityTarget.AdjacentEnemy ? target : null, game.infoTab);
        game.EndPlayerTurn();
        // After the round, see the remarks: "CD 5" = 5 turns not available, ready in the 6th.
        Run.SetCooldown(ability.id, GetEffectiveCooldown(ability));
        RaiseChanged();
        return true;
    }

    /// <summary>
    /// The cooldown of an ability after the learned passives (Drilled Guard, Steady Hands), at least 1.
    /// This is the number of turns <see cref="TryUse"/> makes it unavailable.
    /// </summary>
    public int GetEffectiveCooldown(AbilityDefinition ability) {
        return ability == null ? 0 : AbilityEffects.EffectiveCooldown(ability, LearnedPassives());
    }

    /// <summary>Raises the skill points by one (a level up) and tells the bar and the window.</summary>
    public void AddSkillPoint() {
        EnsureStartAbilities();
        Run.skillPoints++;
        RaiseChanged();
    }

    /// <summary>The learned abilities that work on their own, in the order they were learned.</summary>
    private List<AbilityDefinition> LearnedPassives() {
        EnsureStartAbilities();
        List<AbilityDefinition> passives = new List<AbilityDefinition>();
        if (tree == null) {
            return passives;
        }
        foreach (string id in Run.learned) {
            AbilityDefinition ability = tree.FindAbility(id);
            if (ability != null && ability.kind == AbilityKind.Passive) {
                passives.Add(ability);
            }
        }
        return passives;
    }

    private static GameController FindGameController() {
        GameObject found = GameObject.FindGameObjectWithTag("GameController");
        return found != null ? found.GetComponent<GameController>() : null;
    }

    private static InfoTabsScript FindLog() {
        GameController game = FindGameController();
        return game != null ? game.infoTab : null;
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
    /// An enemy attacks: if Brace is up, the charge is spent and the hit misses (log line). With Prompt Collection
    /// the player answers at once with a full weapon blow (same damage as a normal attack, costs no turn).
    /// </summary>
    /// <returns>True if the hit is absorbed and must deal no damage</returns>
    public bool TryConsumeGuard(EnemyController attacker) {
        if (!Run.guardCharged) {
            return false;
        }
        Run.guardCharged = false;
        PlayerController player = GetComponent<PlayerController>();
        InfoTabsScript log = FindLog();
        string enemyName = attacker != null ? attacker.GetEntityName() : "The enemy";
        if (log != null) {
            log.StandardLogMessage(string.Format(AbilityEffects.GuardHitLine, enemyName));
        }
        bool riposte = HasEffect(AbilityEffectKind.RiposteOnGuard);
        if (riposte && player != null && attacker != null && attacker.GetIsAlive()) {
            if (log != null) {
                log.StandardLogMessage(string.Format(AbilityEffects.RiposteLine, enemyName));
                log.HitLogMessage(player, attacker);
            }
            attacker.AdjustHealth(-player.GetAttackDamage());
        }
        RaiseChanged();
        return true;
    }

    private bool HasEffect(AbilityEffectKind kind) {
        foreach (AbilityDefinition passive in LearnedPassives()) {
            foreach (AbilityEffect effect in passive.effects) {
                if (effect.kind == kind) {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>Potion healing after the passives (Bitter Measure: +10). A potion that does not heal stays as it is.</summary>
    public int ModifyPotionHeal(int heal) {
        return heal > 0 ? heal + AbilityEffects.SumAmount(AbilityEffectKind.PotionBonus, LearnedPassives()) : heal;
    }

    /// <summary>
    /// A deadly hit is about to kill the player: a learned Not Yet Written Off that is ready keeps him at 1 health,
    /// logs its line and starts its own cooldown.
    /// </summary>
    /// <remarks>
    /// Virtual only so the playtest (AB1) can probe the "caught" branch of PreventDeath. The hit comes from the
    /// enemy phase of the round, and the tick of that round follows right after it (see <see cref="TryUse"/>),
    /// so inside the enemy phase the cooldown is set one higher.
    /// </remarks>
    /// <returns>True if the player survives (the caller sets the health to 1)</returns>
    public virtual bool TryCheatDeath() {
        foreach (AbilityDefinition passive in LearnedPassives()) {
            foreach (AbilityEffect effect in passive.effects) {
                if (effect.kind != AbilityEffectKind.CheatDeath || effect.amount <= 0 || GetRemainingCooldown(passive) > 0) {
                    continue;
                }
                GameController game = FindGameController();
                bool tickFollows = game != null && game.GetCurrentTurnOwner() == TurnOwner.Enemies;
                Run.SetCooldown(passive.id, GetEffectiveCooldown(passive) + (tickFollows ? 1 : 0));
                InfoTabsScript log = FindLog();
                if (log != null) {
                    log.StandardLogMessage(AbilityEffects.CheatDeathLine);
                }
                RaiseChanged();
                return true;
            }
        }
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
