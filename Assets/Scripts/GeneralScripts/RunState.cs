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

    // ---- Story of the run (data only, the behaviour lives in later steps) ----

    /// <summary>
    /// Hidden value "standing with the Office". Starts at 0, never shown in the UI.
    /// A dialogue answer changes it through <see cref="DialogueAnswer.standing"/>.
    /// </summary>
    public int officeStanding;

    /// <summary>
    /// The currency "marks". Starts at 0 in every run, never negative.
    /// </summary>
    public int marks;

    /// <summary>
    /// The intro letter was shown in this run. Cleared by <see cref="GameSession.Reset"/>,
    /// so the next run shows it again; a scene change keeps it set.
    /// </summary>
    public bool introShown;

    /// <summary>
    /// The Tallyman already dropped the ledger in this run (also set when the player gave it away or burned it).
    /// </summary>
    public bool ledgerDropped;

    /// <summary>
    /// The chosen way out of the ledger decision: "office", "fenn" or "burn"; empty until the player chose.
    /// Same text as <see cref="DialogueAnswer.outcome"/>.
    /// </summary>
    public string ledgerOutcome = "";

    // ---- Abilities of the run (plan "TombTrail Fähigkeiten"; the behaviour lives in PlayerAbilities) ----

    /// <summary>
    /// Skill points to spend. Starts at 0, +1 with every level up (<see cref="PlayerController"/>), -1 per learned node.
    /// </summary>
    public int skillPoints;

    /// <summary>
    /// Ids of the learned abilities in the order they were learned (start abilities first),
    /// the order of the bar. Ids instead of assets, like <see cref="CooldownRecord.id"/>.
    /// </summary>
    public List<string> learned = new List<string>();

    /// <summary>
    /// Abilities that are cooling down, one record per ability. A missing record means ready.
    /// </summary>
    public List<CooldownRecord> cooldowns = new List<CooldownRecord>();

    /// <summary>
    /// Brace is up: the next enemy hit misses. Held until that hit, also over a scene change.
    /// </summary>
    public bool guardCharged;

    /// <summary>
    /// The tip "let them come to you" was shown in this run (plan step 8).
    /// </summary>
    public bool wakeHintShown;

    /// <summary>
    /// The start abilities of the skill tree were put into <see cref="learned"/>. The first access in a run
    /// does it (<see cref="PlayerAbilities"/>), like <see cref="introShown"/>; a new run starts with false again.
    /// </summary>
    public bool startAbilitiesGranted;

    /// <summary>True if the ability with this id was learned in this run.</summary>
    public bool IsLearned(string abilityId) {
        return !string.IsNullOrEmpty(abilityId) && learned.Contains(abilityId);
    }

    /// <summary>
    /// Adds an ability to <see cref="learned"/> (at the end). Learning twice or without id changes nothing.
    /// </summary>
    /// <returns>True if it was added</returns>
    public bool AddLearned(string abilityId) {
        if (string.IsNullOrEmpty(abilityId) || learned.Contains(abilityId)) {
            return false;
        }
        learned.Add(abilityId);
        return true;
    }

    /// <summary>Turns left before the ability can be used again (0 = ready).</summary>
    public int GetCooldown(string abilityId) {
        CooldownRecord record = FindCooldown(abilityId);
        return record != null ? record.remaining : 0;
    }

    /// <summary>
    /// Stores the turns left. 0 or less deletes the record, so a ready ability leaves no trace.
    /// </summary>
    public void SetCooldown(string abilityId, int remaining) {
        if (string.IsNullOrEmpty(abilityId)) {
            return;
        }
        CooldownRecord record = FindCooldown(abilityId);
        if (remaining <= 0) {
            if (record != null) {
                cooldowns.Remove(record);
            }
            return;
        }
        if (record == null) {
            record = new CooldownRecord { id = abilityId };
            cooldowns.Add(record);
        }
        record.remaining = remaining;
    }

    private CooldownRecord FindCooldown(string abilityId) {
        if (string.IsNullOrEmpty(abilityId)) {
            return null;
        }
        return cooldowns.Find(record => record.id == abilityId);
    }

    /// <summary>
    /// How many pieces each merchant sold in this run, one record per merchant and item.
    /// The remaining stock is the stock of the merchant asset minus this number.
    /// </summary>
    public List<StockRecord> stock = new List<StockRecord>();

    /// <summary>
    /// Pieces of an item the merchant sold in this run (0 if none).
    /// </summary>
    public int GetSold(string merchantId, ItemObject item) {
        StockRecord record = FindStock(merchantId, item);
        return record != null ? record.sold : 0;
    }

    /// <summary>
    /// Counts pieces an item was sold by a merchant. Without merchant id or item nothing is stored.
    /// </summary>
    public void AddSold(string merchantId, ItemObject item, int count) {
        if (string.IsNullOrEmpty(merchantId) || item == null) {
            return;
        }
        StockRecord record = FindStock(merchantId, item);
        if (record == null) {
            record = new StockRecord { merchantId = merchantId, item = item };
            stock.Add(record);
        }
        record.sold += count;
    }

    private StockRecord FindStock(string merchantId, ItemObject item) {
        if (string.IsNullOrEmpty(merchantId) || item == null) {
            return null;
        }
        return stock.Find(record => record.merchantId == merchantId && record.item == item);
    }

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

/// <summary>
/// How many pieces of one item a merchant sold in the current run.
/// </summary>
[Serializable]
public class StockRecord {
    public string merchantId;
    public ItemObject item;
    public int sold;
}

/// <summary>
/// How many turns an ability still has to cool down in the current run.
/// </summary>
[Serializable]
public class CooldownRecord {
    public string id;
    public int remaining;
}
