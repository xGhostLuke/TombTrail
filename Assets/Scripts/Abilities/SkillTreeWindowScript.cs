using UnityEngine;

/// <summary>
/// The skill tree window (key K). Stub of plan step 1: only the state that
/// <see cref="GameController.IsMyTurn"/> asks for. Step 4 adds the tree, the details, learning and the keys.
/// </summary>
public class SkillTreeWindowScript : WindowController {
    private bool isOpen;
    private int lastToggleFrame = -1;

    /// <summary>True while the window is open.</summary>
    public bool IsOpen {
        get { return isOpen; }
    }

    /// <summary>
    /// True while the window is open and in the frame it closes, so the key that closes it cannot also move the player
    /// (same rule as the dialogue and trade windows).
    /// </summary>
    public bool BlocksPlayer() {
        return isOpen || Time.frameCount == lastToggleFrame;
    }

    /// <summary>Opens the window. Step 4 also shows it.</summary>
    public void Open() {
        isOpen = true;
        lastToggleFrame = Time.frameCount;
    }

    /// <summary>Closes the window. Step 4 also hides it.</summary>
    public void Close() {
        isOpen = false;
        lastToggleFrame = Time.frameCount;
    }
}
