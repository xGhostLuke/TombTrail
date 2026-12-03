using System;

using Scripts;

using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : EntityController {
    [SerializeField] private int xp;
    [SerializeField] private int xpToNextLevel = 100;
    [SerializeField] private int level = 1;
    [SerializeField] private int healthPerLevel = 10;
    [SerializeField] private int inventoryWidth = 4;
    [SerializeField] private int inventoryHeight = 3;
    private Inventory inventory;

    protected override void Awake() {
        base.Awake();
        // Built in Awake because every Awake runs before any Start, so the window can subscribe in its Start.
        inventory = new Inventory(inventoryWidth, inventoryHeight);
        // Also in Awake: values, weapon and pack have to be back before any Start reads them
        // (hearts, inventory window). Without a copy in this run the scene values stay.
        GameSession.TryRestorePlayer(this);
        // The position too: Start puts the player onto x, y, and the fog, the camera and the
        // enemies read it from there.
        PlaceAtArrivalExit();
    }

    /// <summary>
    /// After a scene change: moves the player next to the exit named in the GameSession
    /// (stairs back), so the next move does not lead straight back. Without such an exit the
    /// player stays on the map's player start.
    /// </summary>
    private void PlaceAtArrivalExit() {
        string exitId = GameSession.Run.arrivalExitId;
        if (string.IsNullOrEmpty(exitId)) {
            return;
        }
        // Used up: reloading this scene later (restart, tests) starts on the player start again.
        GameSession.Run.arrivalExitId = null;
        SceneExit exit = SceneExit.Find(exitId);
        if (exit == null) {
            Debug.LogWarning("No exit '" + exitId + "' in scene " + gameObject.scene.name + ", the player stays on the player start.", this);
            return;
        }
        Vector2Int? tile = FreeTileNextTo(exit.GetXY());
        if (tile == null) {
            Debug.LogWarning("No free tile next to exit '" + exitId + "', the player stays on the player start.", exit);
            return;
        }
        x = tile.Value.x;
        y = tile.Value.y;
        Debug.Log("[GameSession] Arrived in " + gameObject.scene.name + " next to exit " + exitId + " on (" + x + "," + y + ")");
    }

    /// <summary>
    /// The first neighbour of <paramref name="exitTile"/> (south, east, west, north) without an obstacle,
    /// another exit or another figure. Runs in Awake, before the tile array exists, so it reads the
    /// Obstacles tilemap and the start tiles of the figures directly.
    /// </summary>
    private Vector2Int? FreeTileNextTo(Vector2Int exitTile) {
        Vector2Int[] steps = { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, -1) };
        foreach (Vector2Int step in steps) {
            Vector2Int tile = exitTile + step;
            if (!gameController.HasObstacleOnGrid(tile.x, tile.y) && !IsTaken(tile)) {
                return tile;
            }
        }
        return null;
    }

    private bool IsTaken(Vector2Int tile) {
        foreach (EntityController entity in FindObjectsByType<EntityController>()) {
            if (entity != this && entity.GetXY() == tile) {
                return true;
            }
        }
        foreach (SceneExit other in FindObjectsByType<SceneExit>()) {
            if (other.GetXY() == tile) {
                return true;
            }
        }
        return false;
    }

    private void Start() {
        // REMINDER: x and y needs to be adjusted if the Grid got changed by a lot
        // (idk how to fix this) -> TODO: später über GameController/LevelConfig lösen

        gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();
        infoTab = gameController.infoTab;
        gameController.SetTile(x, y, TileValue.Player);

        UpdatePosition(x, y);
        type = TileValue.Player;
        status = EntityStatus.Neutral;
        isAlive = true;
        if (health <= 0) {
            health = maxHealth;
        }
    }

    private void Update() {
        if (gameController.IsMyTurn(TurnOwner.Player)) {
            Movement();
        }
    }

    public override void Movement() {
        // One action per frame: IsMyTurn is checked only once, so a second key could still move a dead player.
        if (Keyboard.current.wKey.wasPressedThisFrame) Move(0, -1, type);
        else if (Keyboard.current.sKey.wasPressedThisFrame) Move(0, 1, type);
        else if (Keyboard.current.dKey.wasPressedThisFrame) Move(1, 0, type);
        else if (Keyboard.current.aKey.wasPressedThisFrame) Move(-1, 0, type);
        else if (Keyboard.current.spaceKey.wasPressedThisFrame) Move(0, 0, type);
    }

    public override void Attack() {
        throw new NotImplementedException();
        // Managed over GameController, works for now, maybe rework in the future
    }

    protected override void Die() {
        base.Die();
        gameController.GameOver();
    }

    /// <summary>
    /// A deadly hit may be caught by the ability "Not Yet Written Off". Looked up per death, not cached:
    /// the component can come later than this script (a scene without abilities yet).
    /// </summary>
    protected override bool PreventDeath() {
        PlayerAbilities abilities = GetComponent<PlayerAbilities>();
        return abilities != null && abilities.TryCheatDeath();
    }

    public Inventory GetInventory() {
        return inventory;
    }

    /// <summary>
    /// Uses an item from the pack. Only a use that really happens ends the turn.
    /// </summary>
    public void UseItem(InventoryEntry entry) {
        if (!gameController.IsMyTurn(TurnOwner.Player)) {
            return;
        }
        switch (entry.Item) {
            case HealingObject potion:
                DrinkPotion(entry, potion);
                break;
            case WeoponObeject weapon:
                EquipWeapon(entry, weapon);
                break;
            case QuestItemObject quest when quest.useDialogue != null && gameController.dialogueWindow != null:
                UseQuestItem(quest);
                break;
            default:
                infoTab.StandardLogMessage("You cannot use " + entry.Item.name + ".");
                break;
        }
    }

    /// <summary>
    /// Opens the use dialogue of a quest item (the ledger: "burn it?"). An answer that chooses a way out
    /// goes to <see cref="StoryOutcome.Resolve"/>, which also takes the item out of the pack.
    /// Talking does not end the turn, like any conversation.
    /// </summary>
    private void UseQuestItem(QuestItemObject quest) {
        if (gameController.dialogueWindow.BlocksPlayer()) {
            return;
        }
        gameController.dialogueWindow.Open(quest.name == StoryOutcome.LedgerItemName ? "The Ledger" : quest.name,
            quest.useDialogue, quest.useNode, answer => {
                if (answer.action == DialogueAction.ResolveOutcome) {
                    if (answer.outcome == StoryOutcome.BurnOutcome) {
                        infoTab.StandardLogMessage(StoryOutcome.BurnLogLine);
                    }
                    StoryOutcome.Resolve(gameController, answer.outcome, answer.standing);
                }
                return answer.next;
            });
    }

    private void DrinkPotion(InventoryEntry entry, HealingObject potion) {
        if (health >= maxHealth) {
            infoTab.StandardLogMessage("You are already at full health.");
            return;
        }
        inventory.RemoveOne(entry);
        // Bitter Measure and friends add to the heal (the player may have no PlayerAbilities in this scene).
        PlayerAbilities abilities = GetComponent<PlayerAbilities>();
        int heal = potion.GetHealingEffect();
        AdjustHealth(abilities != null ? abilities.ModifyPotionHeal(heal) : heal);
        infoTab.StandardLogMessage("You drink " + potion.name + ".");
        gameController.EndPlayerTurn();
    }

    private void EquipWeapon(InventoryEntry entry, WeoponObeject weapon) {
        WeoponObeject previous = getEntityWeopon();
        bool swapped = previous == null ? inventory.RemoveOne(entry) : inventory.TryReplace(entry, previous);
        if (!swapped) {
            infoTab.StandardLogMessage("No room for " + previous.name + " in your pack.");
            return;
        }
        gameController.setPlayerWeopon(weapon);
        infoTab.StandardLogMessage("You equip " + weapon.name + ".");
        gameController.EndPlayerTurn();
    }

    /// <summary>
    /// Puts the equipped weapon back into the pack. Bound to the weapon display in the scene.
    /// </summary>
    public void UnequipWeapon() {
        WeoponObeject weapon = getEntityWeopon();
        if (weapon == null || !gameController.IsMyTurn(TurnOwner.Player)) {
            return;
        }
        if (!inventory.TryAdd(weapon)) {
            infoTab.StandardLogMessage("No room for " + weapon.name + " in your pack.");
            return;
        }
        gameController.setPlayerWeopon(null);
        infoTab.StandardLogMessage("You put away " + weapon.name + ".");
        gameController.EndPlayerTurn();
    }

    /// <summary>
    /// Copies the values that have to survive a scene change into a new <see cref="PlayerState"/>.
    /// The copy is independent: changing the player afterwards does not change it.
    /// </summary>
    public PlayerState CaptureState() {
        PlayerState state = new PlayerState {
            health = health,
            maxHealth = maxHealth,
            level = level,
            xp = xp,
            xpToNextLevel = xpToNextLevel,
            weapon = getEntityWeopon(),
        };
        foreach (InventoryEntry entry in inventory.Entries) {
            state.pack.Add(new PackItemState {
                item = entry.Item,
                x = entry.X,
                y = entry.Y,
                rotated = entry.Rotated,
                count = entry.Count,
            });
        }
        return state;
    }

    /// <summary>
    /// Takes over the values of a <see cref="PlayerState"/>: health, level, XP, weapon
    /// (with its display) and the pack, every entry on its old cell.
    /// </summary>
    public void RestoreState(PlayerState state) {
        // The cap first, so the health check below compares against the right value.
        maxHealth = state.maxHealth;
        health = state.health;
        level = state.level;
        xp = state.xp;
        xpToNextLevel = state.xpToNextLevel;
        // Over the GameController, because it also shows the weapon in the bottom left.
        gameController.setPlayerWeopon(state.weapon);

        inventory.Clear();
        foreach (PackItemState saved in state.pack) {
            // The pack has the same size as when it was copied, so this only fails on a bug.
            // Loud on purpose: a silently lost item would be much harder to find.
            if (!inventory.TryPlace(saved.item, saved.x, saved.y, saved.rotated, saved.count)) {
                Debug.LogError("Could not restore " + (saved.item != null ? saved.item.name : "a missing item")
                    + " at (" + saved.x + "," + saved.y + ") in the pack.", this);
            }
        }
    }

    /// <summary>The current level, 1 at the start of a run.</summary>
    public int GetLevel() {
        return level;
    }

    /// <summary>The XP gathered towards the next level (starts again at 0 after a level up, the rest carries over).</summary>
    public int GetXp() {
        return xp;
    }

    /// <summary>The XP the next level needs; doubles with every level up.</summary>
    public int GetXpToNextLevel() {
        return xpToNextLevel;
    }

    public void AddXp(int amount) {
        xp += amount;
        infoTab.StandardLogMessage("Gained " + amount + " XP (" + xp + "/" + xpToNextLevel + ").");
        // The > 0 check stops an endless loop if the threshold is set to 0 in the Inspector.
        while (xpToNextLevel > 0 && xp >= xpToNextLevel) {
            LevelUp();
        }
    }

    private void LevelUp() {
        xp -= xpToNextLevel;
        xpToNextLevel *= 2;
        level++;
        // Raise the cap before healing, otherwise the clamp in AdjustHealth cuts the heal off.
        maxHealth += healthPerLevel;
        AdjustHealth(maxHealth);
        // One skill point per level, kept in the run (the player may have no PlayerAbilities in this scene).
        PlayerAbilities abilities = GetComponent<PlayerAbilities>();
        if (abilities != null) {
            abilities.AddSkillPoint(); // also tells the bar and the window
        } else {
            GameSession.Run.skillPoints++;
        }
        infoTab.StandardLogMessage("Level up! You are now level " + level + ", max health " + maxHealth + ".");
        int points = GameSession.Run.skillPoints;
        infoTab.StandardLogMessage("You have " + points + (points == 1 ? " skill point" : " skill points") + ". Press K to learn.");
        infoTab.ShowInteractionlog();
    }
}
