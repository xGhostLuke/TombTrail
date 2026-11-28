using System;
using System.Collections.Generic;

using Scripts;

/// <summary>
/// Everything of one run (from the start in the village until Game Over) that has to survive
/// a scene change: the player's values, the pack, the progress of the quests, the scene the run
/// started in and the exit the player is on the way to.
/// </summary>
/// <remarks>
/// Pure data on purpose: no MonoBehaviour, no reference to a scene object, because every scene
/// object is destroyed when another scene loads. References to assets (weapons, items) are fine,
/// assets do not belong to a scene. [Serializable] keeps the door open for a save file later.
/// The scene objects copy themselves in and out (PlayerController, NpcController), this class
/// only stores what they hand over.
/// </remarks>
[Serializable]
public class RunState {
    /// <summary>
    /// The player as copied by <see cref="GameSession.SavePlayer"/>. Null until the first copy:
    /// then the player keeps the values set in the scene, exactly as before GameSession existed.
    /// </summary>
    public PlayerState player;

    /// <summary>
    /// Progress of every quest that changed in this run, one record per quest id.
    /// A list instead of a dictionary because Unity cannot serialize dictionaries.
    /// </summary>
    public List<QuestRecord> quests = new List<QuestRecord>();

    /// <summary>
    /// The scene the run started in, set by the first scene that loads in this run
    /// (<see cref="GameController"/> Awake). A restart after Game Over loads it again.
    /// </summary>
    public string startScene;

    /// <summary>
    /// Set while changing scenes: the <see cref="SceneExit"/> of the new scene the player arrives next to.
    /// The player clears it on arrival, so a later reload of a scene starts on the map's player start again.
    /// </summary>
    public string arrivalExitId;

    /// <summary>
    /// Looks up the stored progress of a quest.
    /// </summary>
    /// <returns>False if the quest never changed in this run (or has no id): the scene value applies</returns>
    public bool TryGetQuestState(string questId, out QuestState state) {
        QuestRecord record = FindQuest(questId);
        state = record != null ? record.state : QuestState.Open;
        return record != null;
    }

    /// <summary>
    /// Stores the progress of a quest, replacing an older record of the same id.
    /// A quest without id cannot be found again, so it is not stored.
    /// </summary>
    public void SetQuestState(string questId, QuestState state) {
        if (string.IsNullOrEmpty(questId)) {
            return;
        }
        QuestRecord record = FindQuest(questId);
        if (record == null) {
            record = new QuestRecord { id = questId };
            quests.Add(record);
        }
        record.state = state;
    }

    private QuestRecord FindQuest(string questId) {
        if (string.IsNullOrEmpty(questId)) {
            return null;
        }
        return quests.Find(record => record.id == questId);
    }
}

/// <summary>
/// A copy of the player's values. Position and turn state are left out on purpose:
/// they belong to the scene the player arrives in.
/// </summary>
[Serializable]
public class PlayerState {
    public int health;
    public int maxHealth;
    public int level;
    public int xp;
    public int xpToNextLevel;
    /// <summary>The equipped weapon, null for empty hands.</summary>
    public WeoponObeject weapon;
    /// <summary>Every entry of the pack with cell, rotation and stack size.</summary>
    public List<PackItemState> pack = new List<PackItemState>();
}

/// <summary>
/// One entry of the pack: which item, on which cell (top left), turned or not, how many.
/// </summary>
[Serializable]
public class PackItemState {
    public ItemObject item;
    public int x;
    public int y;
    public bool rotated;
    public int count;
}

/// <summary>
/// The progress of one quest, found again by its id (see <see cref="Quest.id"/>).
/// </summary>
[Serializable]
public class QuestRecord {
    public string id;
    public QuestState state;
}
