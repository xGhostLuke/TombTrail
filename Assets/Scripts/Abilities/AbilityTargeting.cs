using UnityEngine;

/// <summary>
/// Whether the player is choosing a target for an ability (aiming). While he is,
/// <see cref="GameController"/> ignores clicks as attacks, so one click is not an attack and an ability.
/// Static for the same reason as <see cref="GameSession"/>: no scene object has to be found to ask.
/// Step 3 builds the aiming (highlights, Esc and right click) on top of this.
/// </summary>
public static class AbilityTargeting {
    /// <summary>True while a target is being chosen.</summary>
    public static bool IsAiming { get; private set; }

    /// <summary>The ability waiting for its target, null when not aiming.</summary>
    public static AbilityDefinition Pending { get; private set; }

    /// <summary>Starts aiming for this ability.</summary>
    public static void Begin(AbilityDefinition ability) {
        Pending = ability;
        IsAiming = ability != null;
    }

    /// <summary>Stops aiming without using the ability.</summary>
    public static void Cancel() {
        Pending = null;
        IsAiming = false;
    }

    // A static survives Play without domain reload; an aim left over from the last Play would block every attack.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnEnterPlayMode() {
        Cancel();
    }
}
