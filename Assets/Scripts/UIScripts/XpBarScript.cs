using TMPro;

using UnityEngine;

/// <summary>
/// The narrow XP bar under the hearts: the level number on the left, the bar fills with the XP towards the next level.
/// Reads the player every frame like <see cref="HeartScript"/>, so level ups, scene changes and restored runs need no event.
/// The fill is a stretched child whose right anchor moves; an Image without a sprite cannot use the Filled type.
/// Nothing of the bar catches a click (no raycast targets).
/// </summary>
public class XpBarScript : MonoBehaviour {
    [SerializeField] private RectTransform fill;
    [SerializeField] private TextMeshProUGUI levelText;

    private PlayerController player;
    private int shownLevel = -1;
    private int shownXp = -1;
    private int shownNext = -1;

    /// <summary>The part of the bar that is filled, 0 to 1.</summary>
    public float FillAmount {
        get { return fill == null ? 0f : fill.anchorMax.x; }
    }

    /// <summary>The text beside the bar, e.g. "Lv 2".</summary>
    public string LevelText {
        get { return levelText == null ? "" : levelText.text; }
    }

    /// <summary>The part of the bar for the given values: 0 without a threshold, never above 1.</summary>
    public static float Fraction(int xp, int xpToNextLevel) {
        return xpToNextLevel > 0 ? Mathf.Clamp01((float)xp / xpToNextLevel) : 0f;
    }

    private void Awake() {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        player = playerObject == null ? null : playerObject.GetComponent<PlayerController>();
    }

    private void Update() {
        if (player == null) return;
        int level = player.GetLevel();
        int xp = player.GetXp();
        int next = player.GetXpToNextLevel();
        if (level == shownLevel && xp == shownXp && next == shownNext) return;
        shownLevel = level;
        shownXp = xp;
        shownNext = next;
        fill.anchorMax = new Vector2(Fraction(xp, next), fill.anchorMax.y);
        levelText.text = "Lv " + level;
    }
}
