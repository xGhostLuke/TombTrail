using System;

/// <summary>Whether an ability is used from the bar (Active) or works on its own (Passive).</summary>
public enum AbilityKind {
    Active,
    Passive
}

/// <summary>What an active ability needs as a target.</summary>
public enum AbilityTarget {
    /// <summary>Works at once, no target to choose.</summary>
    Self,
    /// <summary>An enemy on a neighbouring tile: chosen automatically if only one is adjacent, otherwise by aiming.</summary>
    AdjacentEnemy
}

/// <summary>
/// The fixed building blocks an ability is made of. A new kind of effect needs a value here
/// and a case where the effects are run (AbilityEffects, plan step 2).
/// </summary>
public enum AbilityEffectKind {
    /// <summary>Heals <see cref="AbilityEffect.amount"/> health, never above the maximum.</summary>
    Heal,
    /// <summary>The next enemy hit misses (a charge, kept in the run until it is spent).</summary>
    GuardNextHit,
    /// <summary>The target skips <see cref="AbilityEffect.amount"/> turns.</summary>
    Stun,
    /// <summary>Deals <see cref="AbilityEffect.amount"/> damage to the target.</summary>
    Damage,
    /// <summary>Passive: changes the cooldown of <see cref="AbilityEffect.targetAbility"/> by <see cref="AbilityEffect.amount"/> (negative = shorter).</summary>
    CooldownDelta,
    /// <summary>Passive: potions heal <see cref="AbilityEffect.amount"/> more.</summary>
    PotionBonus,
    /// <summary>Passive: a hit that a guard absorbs is answered at once with a full weapon blow.</summary>
    RiposteOnGuard,
    /// <summary>Passive: a deadly hit leaves the player at 1 health (uses the ability's own cooldown).</summary>
    CheatDeath
}

/// <summary>
/// One building block of an <see cref="AbilityDefinition"/>: what happens and how much.
/// </summary>
[Serializable]
public class AbilityEffect {
    public AbilityEffectKind kind;
    /// <summary>Health, damage, turns or cooldown change, depending on <see cref="kind"/>.</summary>
    public int amount;
    /// <summary>Only for <see cref="AbilityEffectKind.CooldownDelta"/>: the ability whose cooldown changes.</summary>
    public AbilityDefinition targetAbility;
}
