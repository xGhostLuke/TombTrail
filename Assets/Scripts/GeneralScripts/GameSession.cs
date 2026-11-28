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
/// <item>A new run (restart after Game Over) calls <see cref="Reset"/>; <see cref="Meta"/> survives it.</item>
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
    /// What outlives a single run but not the Play session: nothing is written to disk.
    /// <see cref="Reset"/> keeps it, <see cref="ResetOnEnterPlayMode"/> clears it.
    /// </summary>
    public static MetaState Meta { get; private set; } = new MetaState();

    /// <summary>
    /// Throws the old run away and starts an empty one (a new pledged knight).
    /// <see cref="Meta"/> stays: the knight number counts one up and the way out of the
    /// ledger decision of the old run becomes <see cref="MetaState.lastLedger"/>.
    /// </summary>
    public static void Reset() {
        Meta.lastLedger = Run.ledgerOutcome ?? "";
        Meta.knightNumber++;
        Run = new RunState();
    }

    // SubsystemRegistration is the earliest moment Unity offers when Play starts,
    // before any scene object wakes up and could read the old data.
    // Clears the run and Meta, also when the Editor skips the domain reload.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnEnterPlayMode() {
        Run = new RunState();
        Meta = new MetaState();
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

/// <summary>
/// Data that outlives one run, kept by <see cref="GameSession.Meta"/> until Play ends.
/// </summary>
[System.Serializable]
public class MetaState {
    /// <summary>The number of the current pledged knight in this Play session. The first run is 1.</summary>
    public int knightNumber = 1;

    /// <summary>
    /// The ledger outcome of the previous knight ("office", "fenn", "burn"), empty if he chose none
    /// or there was no previous knight.
    /// </summary>
    public string lastLedger = "";
}
