using System.Collections.Generic;

using Scripts;

using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A villager standing on the grid. Deliberately not an EntityController:
/// it must not be attackable and takes no turns.
/// A villager can hold several quests, a plain conversation without a quest, the ledger question
/// (Fenn) and a shop (Wenna).
/// </summary>
public class NpcController : MonoBehaviour {
    // Empty in a prefab (a prefab holds no scene object); Awake looks it up then.
    [SerializeField] private GameController gameController;
    [Tooltip("Stable id of this villager, e.g. \"oswin\". Quests, dialogues, shops and the story find the villager by it, "
        + "in every scene and region. Unique in the level; never derive it from object names and do not rename it in a running game.")]
    [SerializeField] private string npcId;
    // World tile (WorldPos). The scenes store the old tile index here; Awake turns it into the world tile once.
    [SerializeField] private int x, y;
    [SerializeField] private string npcName = "Villager";
    [Tooltip("The first quest of this villager. Stays a single field so older scenes keep working.")]
    [SerializeField] private Quest quest = new Quest();
    [Tooltip("Further quests, offered one after the other once the earlier ones are accepted.")]
    [SerializeField] private List<Quest> moreQuests = new List<Quest>();
    [Tooltip("Conversation without a quest (node \"talk\"). Empty: nothing to say.")]
    [SerializeField] private DialogueObject talkDialogue;
    [Tooltip("Asked while the player carries the ledger and has not chosen yet (node \"ledger\"). Only Fenn.")]
    [SerializeField] private DialogueObject ledgerDialogue;
    [Tooltip("Id of the shop for the trade answer (DialogueAction.OpenTrade); the sold amounts are kept under it.")]
    [SerializeField] private string merchantId;
    [Tooltip("What this villager sells.")]
    [SerializeField] private MerchantStock stock;

    // Active villagers by id. A villager built by the WorldBuilder wakes up after the builder, so it registers itself here.
    private static readonly List<NpcController> active = new List<NpcController>();

    /// <summary>The stable id of this villager (empty for a villager made by hand without one).</summary>
    public string NpcId => npcId;

    /// <summary>Every active villager.</summary>
    public static IReadOnlyList<NpcController> Active => active;

    /// <summary>The active villager with this id, or null. An empty id finds nobody.</summary>
    public static NpcController Find(string id) {
        if (string.IsNullOrEmpty(id)) {
            return null;
        }
        active.RemoveAll(npc => npc == null);
        return active.Find(npc => npc.npcId == id);
    }

    private void OnEnable() {
        if (!active.Contains(this)) {
            active.Add(this);
        }
    }

    private void OnDisable() {
        active.Remove(this);
    }

    private void Awake() {
        // Old tile index of the scene -> world tile. A villager added by code gets x, y set after this.
        GameObject game = GameObject.FindGameObjectWithTag("GameController");
        if (game != null) {
            GameController controller = game.GetComponent<GameController>();
            // A spawned villager comes from a prefab and has no scene reference. Only the object is needed here,
            // the GameController may not have woken up yet (the WorldBuilder runs first).
            if (gameController == null) {
                gameController = controller;
            }
            Vector2Int tile = controller.SceneIndexToWorld(x, y);
            x = tile.x;
            y = tile.y;
        }
    }

    private void Start() {
        gameController.SetTile(x, y, TileValue.Npc);
        transform.position = gameController.TileToWorldCoordinate(x, y);
        // Progress made earlier in this run (e.g. before the scene was loaded again) wins over
        // the scene value. Without a record the quest keeps its scene state, as before.
        foreach (Quest own in AllQuests()) {
            if (GameSession.Run.TryGetQuestState(own.id, out QuestState saved)) {
                own.state = saved;
            }
        }
    }

    private void Update() {
        if (Keyboard.current.eKey.wasPressedThisFrame && PlayerCanTalk()) {
            Talk();
        }
    }

    /// <summary>
    /// Every quest of this villager that has a dialogue, in the order they are offered:
    /// the old single quest first, then the further ones.
    /// </summary>
    private IEnumerable<Quest> AllQuests() {
        if (quest != null && quest.dialogue != null) {
            yield return quest;
        }
        foreach (Quest more in moreQuests) {
            if (more != null && more.dialogue != null) {
                yield return more;
            }
        }
    }

    /// <summary>
    /// Sets the state of this villager's quest with that id (if it has one), used when the story
    /// finishes a quest outside of a conversation, e.g. burning the ledger in the dungeon.
    /// </summary>
    public void ApplyQuestState(string questId, QuestState state) {
        foreach (Quest own in AllQuests()) {
            if (own.id == questId) {
                own.state = state;
            }
        }
    }

    // Unity calls this on every change in the Inspector, so a broken setup shows up before playing.
    private void OnValidate() {
        foreach (Quest own in AllQuests()) {
            if (own.kind == QuestKind.Deliver && string.IsNullOrEmpty(own.recipientId)) {
                Debug.LogError(name + ": a delivery needs a recipientId.", this);
            }
            foreach (string node in own.RequiredNodes()) {
                if (own.dialogue.FindNode(node) == null) {
                    Debug.LogError(name + ": dialogue " + own.dialogue.name + " has no node '" + node + "'.", this);
                }
            }
        }
        RequireNode(talkDialogue, Quest.TalkNode);
        RequireNode(ledgerDialogue, Quest.LedgerNode);
        if (HasTradeAnswer() && ( stock == null || string.IsNullOrEmpty(merchantId) )) {
            Debug.LogError(name + ": the dialogue offers a trade, so merchantId and stock must be set.", this);
        }
        ValidateQuestIds();
    }

    private void RequireNode(DialogueObject dialogue, string node) {
        if (dialogue != null && dialogue.FindNode(node) == null) {
            Debug.LogError(name + ": dialogue " + dialogue.name + " has no node '" + node + "'.", this);
        }
    }

    private bool HasTradeAnswer() {
        foreach (DialogueObject dialogue in new[] { talkDialogue, ledgerDialogue }) {
            if (dialogue == null) {
                continue;
            }
            foreach (DialogueNode node in dialogue.nodes) {
                foreach (DialogueAnswer answer in node.answers) {
                    if (answer.action == DialogueAction.OpenTrade) {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    /// <summary>
    /// The GameSession finds a quest only by its id: an empty id loses the progress on a
    /// scene change, a doubled id would mix two quests up.
    /// </summary>
    private void ValidateQuestIds() {
        List<string> ids = new List<string>();
        foreach (Quest own in AllQuests()) {
            if (string.IsNullOrEmpty(own.id)) {
                Debug.LogWarning(name + ": a quest has no id, its progress will not survive a scene change.", this);
                continue;
            }
            if (ids.Contains(own.id)) {
                Debug.LogError(name + ": quest id '" + own.id + "' is used twice.", this);
            }
            ids.Add(own.id);
        }
        // Only villagers of the same scene: a prefab asset or a second open scene is no conflict.
        if (!gameObject.scene.IsValid()) {
            return;
        }
        foreach (NpcController other in FindObjectsByType<NpcController>()) {
            if (other == this || other.gameObject.scene != gameObject.scene) {
                continue;
            }
            if (!string.IsNullOrEmpty(npcId) && other.npcId == npcId) {
                Debug.LogError(name + ": npcId '" + npcId + "' is also used by " + other.name + ".", this);
            }
            foreach (Quest theirs in other.AllQuests()) {
                if (ids.Contains(theirs.id)) {
                    Debug.LogError(name + ": quest id '" + theirs.id + "' is also used by " + other.name + ".", this);
                }
            }
        }
    }

    /// <summary>
    /// What is wrong with the ids of these villagers: an empty or doubled npcId, a delivery without a recipient or to
    /// somebody who is not among them. Empty if everything resolves. Used by the WorldBuilder and the playtest.
    /// </summary>
    public static List<string> IdProblems(IEnumerable<NpcController> npcs) {
        List<NpcController> all = new List<NpcController>(npcs);
        List<string> problems = new List<string>();
        foreach (NpcController npc in all) {
            if (string.IsNullOrEmpty(npc.npcId)) {
                problems.Add(npc.name + " has no npcId");
                continue;
            }
            NpcController first = all.Find(other => other.npcId == npc.npcId);
            if (first != npc) {
                problems.Add("npcId '" + npc.npcId + "' is used by " + first.name + " and " + npc.name);
            }
        }
        foreach (NpcController npc in all) {
            foreach (Quest own in npc.AllQuests()) {
                if (own.kind != QuestKind.Deliver) {
                    continue;
                }
                if (string.IsNullOrEmpty(own.recipientId)) {
                    problems.Add(npc.name + ": delivery '" + own.id + "' has no recipientId");
                } else if (!all.Exists(other => other.npcId == own.recipientId)) {
                    problems.Add(npc.name + ": delivery '" + own.id + "' goes to '" + own.recipientId + "', nobody has that npcId");
                }
            }
        }
        return problems;
    }

    private bool PlayerCanTalk() {
        Vector2Int player = gameController.LocatePlayer();
        // IsMyTurn is false during a conversation, so a second villager nearby stays quiet.
        return gameController.IsMyTurn(TurnOwner.Player)
            && gameController.GetDistanceToTile(player.x, player.y, x, y) == 1;
    }

    // Order: a delivery for me, the ledger question, a quest the player can finish, the first open quest,
    // a reminder, what I say after the quests, and a plain conversation for a villager without a quest.
    private void Talk() {
        // A delivery goes first, otherwise this villager's own quest would hide it.
        Quest delivery = FindDeliveryForMe();
        if (delivery != null) {
            Complete(delivery, Quest.DeliveredNode);
            return;
        }
        if (ledgerDialogue != null && string.IsNullOrEmpty(GameSession.Run.ledgerOutcome)
            && StoryOutcome.FindLedger(gameController.playerController.GetInventory()) != null) {
            Show(null, ledgerDialogue, Quest.LedgerNode);
            return;
        }
        foreach (Quest own in AllQuests()) {
            // A delivery is finished at the recipient, never at the villager who gave it.
            if (own.state == QuestState.Accepted && own.kind == QuestKind.Fetch && Carried(own) != null) {
                if (own.NodeHasChoice(Quest.CompletedNode)) {
                    // The player decides what happens to the item: the answer finishes the quest.
                    Show(own, Quest.CompletedNode);
                } else {
                    Complete(own, Quest.CompletedNode);
                }
                return;
            }
        }
        Quest open = FirstWithState(QuestState.Open);
        if (open != null) {
            Show(open, Quest.OfferNode);
            return;
        }
        Quest accepted = FirstWithState(QuestState.Accepted);
        if (accepted != null) {
            Show(accepted, Quest.ReminderNode);
            return;
        }
        if (ShowAfter()) {
            return;
        }
        Show(null, talkDialogue, Quest.TalkNode);
    }

    private Quest FirstWithState(QuestState state) {
        foreach (Quest own in AllQuests()) {
            if (own.state == state) {
                return own;
            }
        }
        return null;
    }

    /// <summary>
    /// Opens what this villager says once their quests are done: the node for the chosen way out
    /// ("after_office") of the first quest that has one, otherwise the "after" of the last finished quest.
    /// </summary>
    /// <returns>False if no quest is finished</returns>
    private bool ShowAfter() {
        string outcome = GameSession.Run.ledgerOutcome;
        Quest last = null;
        foreach (Quest own in AllQuests()) {
            if (own.state != QuestState.Done) {
                continue;
            }
            last = own;
            string node = own.AfterNodeFor(outcome);
            if (node != Quest.AfterNode) {
                Show(own, node);
                return true;
            }
        }
        if (last == null) {
            return false;
        }
        Show(last, Quest.AfterNode);
        return true;
    }

    /// <summary>
    /// The accepted delivery for this villager whose parcel the player really carries, or null.
    /// A dropped parcel does not count, the player has to pick it up again.
    /// </summary>
    private Quest FindDeliveryForMe() {
        if (string.IsNullOrEmpty(npcId)) {
            return null;
        }
        foreach (NpcController npc in active) {
            foreach (Quest other in npc.AllQuests()) {
                if (other.kind == QuestKind.Deliver && other.recipientId == npcId
                    && other.state == QuestState.Accepted && Carried(other) != null) {
                    return other;
                }
            }
        }
        return null;
    }

    private InventoryEntry Carried(Quest wanted) {
        // Find returns null for a quest without an item, so it cannot complete with empty hands.
        return gameController.playerController.GetInventory().Find(wanted.requestedItem);
    }

    private void Complete(Quest finished, string node) {
        gameController.playerController.GetInventory().RemoveOne(Carried(finished));
        Finish(finished);
        Show(finished, node);
    }

    /// <summary>
    /// Marks a quest done and pays its rewards: experience, marks and an optional item.
    /// </summary>
    private void Finish(Quest finished) {
        SetState(finished, QuestState.Done);
        gameController.infoTab.StandardLogMessage("Quest completed for " + npcName + ".");
        gameController.playerController.AddXp(finished.xpReward);
        GiveMarkReward(finished);
        GiveItemReward(finished);
    }

    private void GiveMarkReward(Quest finished) {
        if (finished.markReward <= 0) {
            return;
        }
        GameSession.Run.marks += finished.markReward;
        gameController.infoTab.StandardLogMessage("You receive " + finished.markReward + " marks from " + npcName + ".");
    }

    /// <summary>
    /// Hands over the item of a finished quest. A full pack leaves it on the player's tile,
    /// like loot, from where it can be picked up once there is room.
    /// </summary>
    private void GiveItemReward(Quest finished) {
        ItemObject reward = finished.itemReward;
        if (reward == null) {
            return;
        }
        if (gameController.playerController.GetInventory().TryAdd(reward)) {
            gameController.infoTab.StandardLogMessage("You receive " + reward.name + " from " + npcName + ".");
            return;
        }
        Vector2Int player = gameController.LocatePlayer();
        gameController.AddItemToTile(player.x, player.y, reward);
        gameController.infoTab.StandardLogMessage("No room for " + reward.name + " in your pack, " + npcName + " leaves it at your feet.");
    }

    private void Show(Quest shown, string node) {
        Show(shown, shown.dialogue, node);
    }

    /// <param name="shown">The quest the conversation belongs to, null for a conversation without a quest</param>
    private void Show(Quest shown, DialogueObject dialogue, string node) {
        if (dialogue != null) {
            gameController.dialogueWindow.Open(npcName, dialogue, node, answer => ResolveAnswer(shown, answer));
        }
    }

    private string ResolveAnswer(Quest answered, DialogueAnswer answer) {
        switch (answer.action) {
            case DialogueAction.AcceptQuest:
                if (answered != null && !TryAccept(answered)) {
                    return Quest.NoRoomNode;
                }
                break;
            case DialogueAction.ResolveOutcome:
                ApplyOutcome(answered, answer);
                break;
            case DialogueAction.OpenTrade:
                OpenTrade();
                break;
        }
        return answer.next;
    }

    /// <summary>
    /// Carries out the ledger choice. The choice itself is the job of <see cref="StoryOutcome.Resolve"/>.
    /// Made in the dialogue of an accepted quest (Oswin), the quest pays its rewards, because the
    /// player handed in what it asked for; at Fenn or in the pack nobody pays.
    /// </summary>
    private void ApplyOutcome(Quest answered, DialogueAnswer answer) {
        bool paysReward = answered != null && answered.state == QuestState.Accepted;
        StoryOutcome.Resolve(gameController, answer.outcome, answer.standing);
        if (paysReward) {
            Finish(answered);
        }
    }

    private void OpenTrade() {
        TradeWindowScript window = FindAnyObjectByType<TradeWindowScript>(FindObjectsInactive.Include);
        if (window == null || stock == null) {
            gameController.infoTab.StandardLogMessage(npcName + " has nothing to sell right now.");
            return;
        }
        window.Open(merchantId, stock);
    }

    /// <summary>
    /// Accepts a quest. A delivery hands over its parcel, and without room for it nothing changes.
    /// </summary>
    private bool TryAccept(Quest accepted) {
        if (accepted.kind == QuestKind.Deliver && !gameController.playerController.GetInventory().TryAdd(accepted.requestedItem)) {
            return false;
        }
        SetState(accepted, QuestState.Accepted);
        gameController.infoTab.StandardLogMessage("Quest accepted from " + npcName + ".");
        return true;
    }

    /// <summary>
    /// Changes the state of a quest and writes it into the GameSession, so a reloaded
    /// scene (and in a later step another scene) knows the progress.
    /// </summary>
    private static void SetState(Quest changed, QuestState state) {
        changed.state = state;
        GameSession.Run.SetQuestState(changed.id, state);
    }
}
