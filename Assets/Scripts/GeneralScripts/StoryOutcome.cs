using Scripts;

using UnityEngine;

/// <summary>
/// Applies the outcome of the ledger choice ("office", "fenn", "burn") wherever it is made:
/// at Oswin, at Fenn or when the player burns the ledger from the pack.
/// Owned by story step 4 (track D); the ledger burn (track L) only calls it.
/// </summary>
public static class StoryOutcome {
    /// <summary>Id of the main quest that the choice finishes (the quest id set on Oswin in the scene).</summary>
    public const string SeamQuestId = "seam";

    /// <summary>Asset name of the ledger item in the pack (<c>Assets/Items/Ledger.asset</c>).</summary>
    public const string LedgerItemName = "Ledger";

    public const string OfficeOutcome = "office";
    public const string FennOutcome = "fenn";
    public const string BurnOutcome = "burn";

    /// <summary>
    /// The log line after the pages burned. <see cref="Resolve"/> does not write it, the burn
    /// question (track L) does, together with its own text.
    /// </summary>
    public const string BurnLogLine = "The pages curl. The smoke smells of wet wool and lead.";

    /// <summary>
    /// Records the choice in the run, changes the standing with the Office, takes the ledger
    /// out of the pack, finishes the seam quest and writes the epilogue line to the log.
    /// Works without any villager in the scene (burning in the dungeon): the quest is finished through
    /// the GameSession by its id, villagers that are present just follow.
    /// </summary>
    public static void Resolve(GameController gameController, string outcome, int standing) {
        if (string.IsNullOrEmpty(outcome)) {
            Debug.LogError("StoryOutcome.Resolve needs an outcome.");
            return;
        }
        RunState run = GameSession.Run;
        run.ledgerOutcome = outcome;
        run.officeStanding += standing;
        // A ledger given away or burned must not fall a second time.
        run.ledgerDropped = true;

        if (gameController != null && gameController.playerController != null) {
            Inventory pack = gameController.playerController.GetInventory();
            InventoryEntry ledger = FindLedger(pack);
            if (ledger != null) {
                pack.RemoveOne(ledger);
            }
        }

        run.SetQuestState(SeamQuestId, QuestState.Done);
        foreach (NpcController npc in Object.FindObjectsByType<NpcController>()) {
            npc.ApplyQuestState(SeamQuestId, QuestState.Done);
        }

        if (gameController != null && gameController.infoTab != null) {
            string epilogue = EpilogueLine(outcome);
            if (epilogue != "") {
                gameController.infoTab.StandardLogMessage(epilogue);
            }
        }
    }

    /// <summary>
    /// The epilogue line of an outcome (log after the choice and Game Over text), empty for an unknown outcome.
    /// </summary>
    public static string EpilogueLine(string outcome) {
        switch (outcome) {
            case OfficeOutcome:
                return "Item: one ledger, returned. Tarnwick remains counted. Its reeve is under review.";
            case FennOutcome:
                return "Forty names get lead they never paid for. The Office counts one ledger missing.";
            case BurnOutcome:
                return "The Seam lies still at last. Over Tarnwick, the Shroud thickens by a hand.";
            default:
                return "";
        }
    }

    /// <summary>
    /// The entry of the pack holding the ledger (found by the asset name "Ledger"), or null.
    /// </summary>
    public static InventoryEntry FindLedger(Inventory pack) {
        if (pack == null) {
            return null;
        }
        foreach (InventoryEntry entry in pack.Entries) {
            if (entry.Item != null && entry.Item.name == LedgerItemName) {
                return entry;
            }
        }
        return null;
    }
}
