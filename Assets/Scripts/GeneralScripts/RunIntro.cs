using UnityEngine;

/// <summary>
/// Shows the letter of the Office once at the start of a run, in the dialogue window.
/// Put it on any object of the scene's canvas and assign the letter (dialogue "IntroLetter").
/// </summary>
/// <remarks>
/// "Once per run" lives in <see cref="RunState.introShown"/>: a scene change keeps it set, so the
/// letter does not come back in the dungeon, and a restart (<see cref="GameSession.Reset"/>) clears it.
/// From the second knight on, the last node gets one more line about the previous knight (the helm
/// memory, read from <see cref="GameSession.Meta"/>). The line holds {knight}, which the dialogue
/// window turns into the ordinal of the knight number.
/// </remarks>
public class RunIntro : MonoBehaviour {

    [Tooltip("The letter. Its last node is the one that gets the line about the previous knight.")]
    [SerializeField] private DialogueObject letter;
    [SerializeField] private string speaker = "The Office of Final Rest";
    [SerializeField] private string startNode = "letter";

    /// <summary>
    /// Off keeps every RunIntro quiet, for tests and a later settings menu. The letter then stays unshown in the run.
    /// </summary>
    public static bool ShowAtStart = true;

    private void Start() {
        Show();
    }

    /// <summary>
    /// Opens the letter if this run has not shown it yet. Start calls it; calling it again does nothing.
    /// </summary>
    public void Show() {
        if (!ShowAtStart || GameSession.Run.introShown || letter == null) {
            return;
        }
        GameController gameController = FindAnyObjectByType<GameController>();
        if (gameController == null || gameController.dialogueWindow == null) {
            return;
        }
        GameSession.Run.introShown = true;
        gameController.dialogueWindow.Open(speaker, WithHelmLine(letter), startNode, answer => answer.next);
    }

    /// <summary>
    /// The line about the previous knight for a knight number and the way out of his run, empty for the first knight.
    /// The lines follow the Office voice ("Item: ...", 7 to 15 words).
    /// </summary>
    public static string HelmLine(int knightNumber, string lastLedger) {
        if (knightNumber <= 1) {
            return "";
        }
        string head = "Item: the {knight} plume. The last one ";
        switch (lastLedger) {
            case "office":
                return head + "returned our ledger. Do likewise.";
            case "fenn":
                return head + "misplaced a ledger. Do not.";
            case "burn":
                return head + "burned our ledger. Do not.";
            default:
                return head + "left the ledger unsettled.";
        }
    }

    /// <summary>
    /// A copy of the letter with the helm line in front of the last line of its last node (the sign-off stays last).
    /// Without a helm line (first knight) the asset itself, so nothing is copied.
    /// </summary>
    public static DialogueObject WithHelmLine(DialogueObject source) {
        string helm = HelmLine(GameSession.Meta.knightNumber, GameSession.Meta.lastLedger);
        if (helm == "" || source.nodes.Length == 0) {
            return source;
        }
        DialogueObject copy = Instantiate(source);
        copy.name = source.name;
        DialogueNode last = copy.nodes[copy.nodes.Length - 1];
        int cut = last.text.LastIndexOf('\n');
        last.text = cut < 0
            ? helm + "\n" + last.text
            : last.text.Substring(0, cut) + "\n" + helm + last.text.Substring(cut);
        return copy;
    }
}
