using System;

using Scripts;

using UnityEngine;

/// <summary>
/// A task of a villager, stored on the villager itself. The state lives in the
/// scene instance and is mirrored into the GameSession under the quest's id, so it
/// survives reloading the scene; a restart of the level starts a new run and resets it.
/// </summary>
[Serializable]
public class Quest {
    // Names of the dialogue nodes a conversation can open on.
    public const string OfferNode = "offer";
    public const string NoRoomNode = "noRoom";
    public const string ReminderNode = "reminder";
    public const string CompletedNode = "completed";
    public const string DeliveredNode = "delivered";
    public const string AfterNode = "after";
    // After a finished quest the node "after_<outcome>" wins over "after" once the ledger choice is made.
    public const string AfterOutcomePrefix = "after_";
    // Nodes of dialogues that belong to no quest: a plain conversation and the ledger question at Fenn.
    public const string TalkNode = "talk";
    public const string LedgerNode = "ledger";

    [Tooltip("Stable name of the quest, e.g. \"ring\". The GameSession keeps the progress under it. "
        + "Never derive it from object names and do not rename it in a running game.")]
    public string id;
    public QuestKind kind = QuestKind.Fetch;
    public QuestState state = QuestState.Open;
    [Tooltip("Fetch: what the player has to bring. Deliver: the parcel handed over on accepting.")]
    public QuestItemObject requestedItem;
    [Tooltip("Deliver only: the npcId of the villager who takes the parcel and pays the reward. Found by id, so the "
        + "recipient may live in another scene object, prefab or region.")]
    public string recipientId;
    public int xpReward = 100;
    [Tooltip("Marks the player gets on completing the quest. 0: none, as before.")]
    [Min(0)] public int markReward;
    [Tooltip("Optional item the player gets on completing the quest. Empty: no item, as before.")]
    public ItemObject itemReward;
    public DialogueObject dialogue;

    /// <summary>
    /// The node a finished quest opens on: "after_&lt;outcome&gt;" if the dialogue has it and the player made
    /// the ledger choice, otherwise "after".
    /// </summary>
    public string AfterNodeFor(string outcome) {
        string special = AfterOutcomePrefix + outcome;
        return !string.IsNullOrEmpty(outcome) && dialogue != null && dialogue.FindNode(special) != null
            ? special
            : AfterNode;
    }

    /// <summary>
    /// True if an answer of this node resolves the ledger choice. Such a node does not finish the quest
    /// by itself, the answer does.
    /// </summary>
    public bool NodeHasChoice(string node) {
        DialogueNode found = dialogue != null ? dialogue.FindNode(node) : null;
        return found != null && Array.Exists(found.answers, answer => answer.action == DialogueAction.ResolveOutcome);
    }

    /// <summary>
    /// The nodes this kind of quest opens on, every one of them has to exist in the dialogue.
    /// </summary>
    public string[] RequiredNodes() {
        return kind == QuestKind.Deliver
            ? new[] { OfferNode, NoRoomNode, ReminderNode, DeliveredNode, AfterNode }
            : new[] { OfferNode, ReminderNode, CompletedNode, AfterNode };
    }
}
