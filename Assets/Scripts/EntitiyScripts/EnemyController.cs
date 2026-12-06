using System.Collections.Generic;

using Scripts;

using UnityEngine;

public class EnemyController : EntityController {

    [Tooltip("Weighted loot table with drop chance. Takes priority over Item Drops when set.")]
    [SerializeField] private LootTable lootTable;

    [Tooltip("Legacy fallback: one random item from this list drops on death if no Loot Table is set.")]
    [SerializeField] private List<ItemObject> itemDrops = new List<ItemObject>();

    [Tooltip("Dropped on top of the normal loot, but only while the story still needs it: the ledger decision is open, " +
        "the run never took one and none is in the pack. Empty: nothing extra.")]
    [SerializeField] private ItemObject ledgerDrop;

    [SerializeField] private int xpReward = 5;

    [Header("Marks")]
    [Tooltip("Marks the player finds on this enemy: a random number from Marks Min to Marks Max. 0 and 0: none.")]
    [SerializeField, Min(0)] private int marksMin;
    [SerializeField, Min(0)] private int marksMax;

    /// <summary>
    /// Turns this enemy still skips (Hilt Strike). <see cref="GameController"/> counts it down, one per round.
    /// </summary>
    public int StunnedTurns { get; private set; }

    /// <summary>
    /// True while the enemy notices the player (in viewing distance or next to them), set by
    /// <see cref="UpdateAwake"/> every round. Starts asleep.
    /// </summary>
    public bool IsAwake { get; private set; }

    // The wake line was given for this enemy already: one enemy announces itself once, however often it falls asleep again.
    private bool wakeAnnounced;

    protected override void Awake() {
        base.Awake();
        infoTab = gameController.infoTab;
    }

    /// <summary>
    /// Called once per round for each living enemy with the question whether it notices the player.
    /// </summary>
    /// <returns>True if the enemy woke up just now and has not announced it yet: the caller writes the wake line</returns>
    public bool UpdateAwake(bool noticesPlayer) {
        bool wokeUp = noticesPlayer && !IsAwake;
        IsAwake = noticesPlayer;
        if (!wokeUp || wakeAnnounced) {
            return false;
        }
        wakeAnnounced = true;
        return true;
    }

    /// <summary>
    /// The enemy skips its next <paramref name="turns"/> turns (no attack, no step). A stun that is already
    /// running is not added to, the longer one counts.
    /// </summary>
    public void Stun(int turns) {
        StunnedTurns = Mathf.Max(StunnedTurns, turns);
    }

    /// <summary>
    /// Called once per round for each living enemy: if it is stunned, one stunned turn is used up.
    /// </summary>
    /// <returns>True if the enemy has to skip this turn</returns>
    public bool ConsumeStunTurn() {
        if (StunnedTurns <= 0) {
            return false;
        }
        StunnedTurns--;
        return true;
    }

    private void Start() {
        // Again here: a spawn of the runtime build (WorldBuilder, execution order -30) wakes up before the GameController
        // has its info tab, so the Awake above may have read null.
        infoTab = gameController.infoTab;
        type = TileValue.Enemy;
        gameController.SetTile(x, y, type);
        UpdatePosition(x, y);
        isAlive = true;
        if (health <= 0) {
            health = maxHealth;
        }
        // Enemies of the scene are registered by the GameController already (in scene order); one created later comes in here.
        gameController.RegisterEnemy(this);
    }

    /// <summary>
    /// Runs once when health hits 0 (see EntityController.AdjustHealth).
    /// Leaves the register, drops loot on the tile the enemy died on, then disables the object.
    /// </summary>
    protected override void Die() {
        base.Die();
        gameController.UnregisterEnemy(this);
        DropLootOnTile(x, y);
        playerController.AddXp(xpReward);
        DropMarks();
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Rolls the loot table (or the legacy item list) and puts the result on the tile.
    /// </summary>
    private void DropLootOnTile(int _x, int _y) {
        Tiles tile = gameController.GetTile(_x, _y);
        if (tile == null) {
            return;
        }

        // The guaranteed extra comes on top of the roll and never replaces it. It goes down first:
        // the map shows the newest item of a tile, and that stays the rolled one (the blade).
        ItemObject extra = GetGuaranteedDrop();
        if (extra != null) {
            gameController.AddItemToTile(_x, _y, extra);
            infoTab.StandardLogMessage(entityName + " dropped " + extra.name + ".");
        }
        foreach (ItemObject item in RollLoot()) {
            gameController.AddItemToTile(_x, _y, item);
            infoTab.StandardLogMessage(entityName + " dropped " + item.name + ".");
        }
    }

    /// <summary>
    /// The item this enemy drops in addition to <see cref="RollLoot"/> right now, or null.
    /// The ledger only falls while the run has no outcome, never took one before and carries none:
    /// a second visit to a dungeon (it loads fresh every time) must not hand out a second ledger.
    /// It counts as taken when the player picked it up, so a ledger left lying in the dungeon
    /// (full pack, fled) comes again with the next kill instead of being lost.
    /// </summary>
    public ItemObject GetGuaranteedDrop() {
        if (ledgerDrop == null) {
            return null;
        }
        RunState run = GameSession.Run;
        if (!string.IsNullOrEmpty(run.ledgerOutcome) || run.ledgerDropped
            || playerController.GetInventory().Find(ledgerDrop) != null) {
            return null;
        }
        return ledgerDrop;
    }

    /// <summary>
    /// Gives the player the marks of this enemy (a random number from Marks Min to Marks Max) and logs them.
    /// </summary>
    private void DropMarks() {
        if (marksMax <= 0) {
            return;
        }
        int found = Random.Range(Mathf.Min(marksMin, marksMax), marksMax + 1);
        if (found <= 0) {
            return;
        }
        GameSession.Run.marks += found;
        infoTab.StandardLogMessage("You find " + found + (found == 1 ? " mark" : " marks") + " on " + entityName + ".");
    }

    /// <summary>
    /// Returns the items this enemy drops right now.
    /// Uses the LootTable if assigned, otherwise one random item from itemDrops.
    /// </summary>
    public List<ItemObject> RollLoot() {
        if (lootTable != null) {
            return lootTable.RollDrops();
        }

        List<ItemObject> drops = new List<ItemObject>();
        ItemObject fallback = getRandomItemFromList();
        if (fallback != null) {
            drops.Add(fallback);
        }
        return drops;
    }

    override public void Movement() {
        Vector2Int playerPos = gameController.playerController.GetXY();

        // Window around both: viewing distance + 4 (a path the enemy follows is shorter than its viewing distance anyway).
        List<Vector2Int> path = pathfindingScript.FindPath(new Vector2Int(x, y), playerPos, viewingDistance + PathfindingScript.WindowExtra);

        if (path != null && path.Count > 0 && path.Count < viewingDistance) {
            Vector2Int nextStep = path[0];
            Move(nextStep.x - x, nextStep.y - y, type);
        } else {
            hasMovedThisTurn = true;
        }
    }

    /// <summary>A step may cross a chunk border: the enemy changes the register.</summary>
    protected override void OnTileChanged() {
        gameController.UpdateEnemyRegister(this);
    }

    /// <summary>
    /// Selects one Random item from the legacy item list
    /// </summary>
    public ItemObject getRandomItemFromList() {
        if (itemDrops.Count != 0) {
            return itemDrops[Random.Range(0, itemDrops.Count)];
        }
        return null;
    }

    override public void Attack() {
        if (isAlive && getStatus() == EntityStatus.Hostile) {
            // Brace: the hit misses (the component logs it and may answer with a riposte).
            PlayerAbilities abilities = playerController.GetComponent<PlayerAbilities>();
            if (abilities != null && abilities.TryConsumeGuard(this)) {
                return;
            }
            // Log first: this hit may kill the player, and the Game Over line has to come after it.
            infoTab.HitLogMessage(this, playerController);
            playerController.AdjustHealth(-GetAttackDamage());
        }
    }
}
