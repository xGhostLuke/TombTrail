using System.Collections.Generic;

using UnityEngine;

/// <summary>
/// One ability as data: name, text, how it is used and what it does. The values live in the
/// asset, so a new ability is mostly an asset and no code (see <see cref="AbilityEffect"/>).
/// Like <see cref="HealingObject"/> and <see cref="MerchantStock"/> it is a ScriptableObject.
/// </summary>
[CreateAssetMenu(fileName = "Ability", menuName = "Scriptable Objects/Ability")]
public class AbilityDefinition : ScriptableObject {
    [Tooltip("Stable key, stored in the run (learned, cooldowns). Never change it after the ability was used.")]
    public string id;
    public string displayName;
    [TextArea(2, 4)] public string description;
    public Sprite icon;
    public AbilityKind kind;
    public AbilityTarget target;
    [Min(0), Tooltip("Turns until it can be used again. Passives with their own trigger (Not Yet Written Off) use it too.")]
    public int cooldownTurns;
    [Tooltip("The cooldown only runs down in turns in which an enemy is awake (stops waiting from being a rest).")]
    public bool cooldownOnlyInCombat;
    public List<AbilityEffect> effects = new List<AbilityEffect>();
}
