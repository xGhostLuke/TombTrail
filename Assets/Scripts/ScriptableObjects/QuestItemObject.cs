using UnityEngine;

/// <summary>
/// An item a villager asks for. It needs a type of its own, because weapons
/// and potions are equipped or used the moment they are picked up.
/// </summary>
[CreateAssetMenu(fileName = "QuestItemObject", menuName = "Scriptable Objects/QuestItemObject")]
public class QuestItemObject : ItemObject {
    [Tooltip("Conversation that opens when the player uses this item from the pack (the ledger asks before it burns). " +
        "Empty: the item cannot be used.")]
    public DialogueObject useDialogue;
    [Tooltip("Name of the node the use dialogue starts with.")]
    public string useNode = "ask";
}
