/// <summary>
/// Applies the outcome of the ledger choice ("office", "fenn", "burn") wherever it is made:
/// at Oswin, at Fenn or when the player burns the ledger from the pack.
/// Owned by story step 4 (track D); the ledger burn (track L) only calls it.
/// </summary>
public static class StoryOutcome {
    /// <summary>
    /// Records the choice in the run, changes the standing with the Office, takes the ledger
    /// out of the pack, finishes the seam quest and writes the epilogue line to the log.
    /// </summary>
    public static void Resolve(GameController gameController, string outcome, int standing) {
        // Filled in by story step 4 (track D).
    }
}
