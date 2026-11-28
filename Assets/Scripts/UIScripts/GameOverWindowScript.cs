using TMPro;

using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Simple "Game Over" window.
/// Put it on a CanvasGroup object tagged "GameOverWindow"; the GameController
/// finds it by tag and shows it when the player dies. If no such object exists
/// the game still ends, only the window is skipped.
/// </summary>
public class GameOverWindowScript : WindowController {

    [SerializeField] private TextMeshProUGUI messageText;

    private void Awake() {
        HideWindow();
    }

    /// <summary>
    /// Shows the window. When the run ended with a ledger decision, its epilogue line follows the message.
    /// </summary>
    public void ShowGameOver(string message) {
        string epilogue = StoryOutcome.EpilogueLine(GameSession.Run.ledgerOutcome);
        if (epilogue != "") {
            message += "\n" + epilogue;
        }
        if (messageText != null) {
            messageText.text = message;
        }
        SetActive(true);
        cg.alpha = 1f;
        cg.interactable = true;
        cg.blocksRaycasts = true;
    }

    /// <summary>
    /// Hook this up to a "Restart" button. A restart is a new run: the GameSession data of the
    /// old run (quest progress, copied player) is thrown away, and the run begins again in the
    /// scene it started in (death in the dungeon: back to the village, not into the dungeon).
    /// </summary>
    public void RestartLevel() {
        string startScene = GameSession.Run.startScene;
        GameSession.Reset();
        if (string.IsNullOrEmpty(startScene)) {
            startScene = SceneManager.GetActiveScene().name;
        }
        SceneManager.LoadScene(startScene);
    }
}
