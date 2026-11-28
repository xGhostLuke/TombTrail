using UnityEngine;

/// <summary>
/// Holds the <see cref="RunState"/> of the current run while scenes come and go.
/// </summary>
/// <remarks>
/// Why static: a static field belongs to the C# class, not to a scene object, so loading
/// another scene does not destroy it. This replaces DontDestroyOnLoad, which would leave two
/// players in the new scene (every scene has its own).
/// Lifetime of the data:
/// <list type="bullet">
/// <item>Pressing Play starts empty (<see cref="ResetOnEnterPlayMode"/>), also when the
/// Editor skips the domain reload and static fields would otherwise keep the old run.</item>
/// <item>A new run (restart after Game Over) calls <see cref="Reset"/>.</item>
/// <item>As long as nothing was copied in, every scene starts with its own values,
/// exactly like before this class existed.</item>
/// </list>
/// </remarks>
public static class GameSession {
    /// <summary>
    /// The data of the current run. Never null: <see cref="Reset"/> puts an empty one in place.
    /// </summary>
    public static RunState Run { get; private set; } = new RunState();

    /// <summary>
    /// Throws the old run away and starts an empty one.
    /// </summary>
    public static void Reset() {
        Run = new RunState();
    }

    // SubsystemRegistration is the earliest moment Unity offers when Play starts,
    // before any scene object wakes up and could read the old data.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnEnterPlayMode() {
        Reset();
    }

    /// <summary>
    /// Copies the player's values, weapon and pack into the run.
    /// A later <see cref="PlayerController"/> (also in another scene) takes them over in Awake.
    /// </summary>
    public static void SavePlayer(PlayerController player) {
        Run.player = player.CaptureState();
    }

    /// <summary>
    /// Gives the player the copied values back.
    /// </summary>
    /// <returns>False if nothing was copied in this run: the player keeps the scene values</returns>
    public static bool TryRestorePlayer(PlayerController player) {
        if (Run.player == null) {
            return false;
        }
        player.RestoreState(Run.player);
        return true;
    }
}
