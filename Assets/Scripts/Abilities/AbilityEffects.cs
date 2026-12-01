using System.Collections.Generic;

/// <summary>
/// Runs the <see cref="AbilityEffect"/> list of an active ability and answers the questions the passives
/// are asked (cooldown change, potion bonus, riposte, cheat death). Pure rules, no state: the state lives in
/// <see cref="RunState"/>, the one who calls is <see cref="PlayerAbilities"/>.
/// </summary>
/// <remarks>
/// The log lines belong to the kind of effect, not to the ability, so a new ability built from the same blocks
/// speaks in the same words. A new kind of effect needs a value in <see cref="AbilityEffectKind"/> and a case here.
/// </remarks>
public static class AbilityEffects {
    /// <summary>Log line of <see cref="AbilityEffectKind.GuardNextHit"/>.</summary>
    public const string GuardLine = "You raise your guard.";
    /// <summary>Log line of <see cref="AbilityEffectKind.Heal"/>.</summary>
    public const string HealLine = "You bind the wound. It holds, for now.";
    /// <summary>Log line of <see cref="AbilityEffectKind.Stun"/> ({0} = enemy name).</summary>
    public const string StunLine = "{0} reels and loses count.";
    /// <summary>Log line of a hit that the guard absorbed ({0} = enemy name).</summary>
    public const string GuardHitLine = "{0} strikes your guard and finds nothing.";
    /// <summary>Log line of <see cref="AbilityEffectKind.RiposteOnGuard"/> ({0} = enemy name).</summary>
    public const string RiposteLine = "The debt is collected before {0} can step back.";
    /// <summary>Log line of <see cref="AbilityEffectKind.CheatDeath"/>.</summary>
    public const string CheatDeathLine = "You should be dead. The seal in your helm says otherwise.";

    /// <summary>
    /// Runs the effects of an active ability in the order of the list. Passive kinds in the list do nothing here.
    /// A damage that kills the target also drops the stun after it (a dead enemy needs no stun, no line).
    /// </summary>
    /// <param name="target">The enemy for Damage and Stun, null for an ability on the player himself</param>
    public static void Run(AbilityDefinition ability, PlayerController player, EnemyController target, InfoTabsScript log) {
        foreach (AbilityEffect effect in ability.effects) {
            switch (effect.kind) {
                case AbilityEffectKind.GuardNextHit:
                    // One charge, no stacking: a second Brace while it is up changes nothing.
                    GameSession.Run.guardCharged = true;
                    log.StandardLogMessage(GuardLine);
                    break;
                case AbilityEffectKind.Heal:
                    // AdjustHealth clamps to the maximum.
                    if (effect.amount > 0) {
                        player.AdjustHealth(effect.amount);
                    }
                    log.StandardLogMessage(HealLine);
                    break;
                case AbilityEffectKind.Damage:
                    if (target != null && target.GetIsAlive() && effect.amount > 0) {
                        target.AdjustHealth(-effect.amount);
                    }
                    break;
                case AbilityEffectKind.Stun:
                    if (target != null && target.GetIsAlive() && effect.amount > 0) {
                        target.Stun(effect.amount);
                        log.StandardLogMessage(string.Format(StunLine, target.GetEntityName()));
                    }
                    break;
            }
        }
    }

    /// <summary>
    /// The cooldown an ability really has: its own plus the changes of every learned passive that points at it
    /// (<see cref="AbilityEffectKind.CooldownDelta"/>), but at least 1.
    /// </summary>
    public static int EffectiveCooldown(AbilityDefinition ability, IEnumerable<AbilityDefinition> learnedPassives) {
        int cooldown = ability.cooldownTurns;
        foreach (AbilityDefinition passive in learnedPassives) {
            foreach (AbilityEffect effect in passive.effects) {
                if (effect.kind == AbilityEffectKind.CooldownDelta && effect.targetAbility == ability) {
                    cooldown += effect.amount;
                }
            }
        }
        return cooldown < 1 ? 1 : cooldown;
    }

    /// <summary>The sum of <see cref="AbilityEffect.amount"/> of all effects of this kind in the learned passives.</summary>
    public static int SumAmount(AbilityEffectKind kind, IEnumerable<AbilityDefinition> learnedPassives) {
        int sum = 0;
        foreach (AbilityDefinition passive in learnedPassives) {
            foreach (AbilityEffect effect in passive.effects) {
                if (effect.kind == kind) {
                    sum += effect.amount;
                }
            }
        }
        return sum;
    }
}
