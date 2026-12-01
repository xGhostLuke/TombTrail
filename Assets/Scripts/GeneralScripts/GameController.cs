using System;
using System.Collections.Generic;

using Scripts;

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

public class GameController : MonoBehaviour {

    //controller
    public PlayerController playerController;
    private EntityController selectedEntity;

    //map
    public Tiles[,] tilesArray;
    private int mapSizeX;
    private int mapSizeY;

    //turn order
    private TurnOwner currentTurnOwner;
    private int roundNumber;
    private bool isGameOver;
    private bool isLeavingScene;
    private SceneExit[] sceneExits = new SceneExit[0];
    private GameOverWindowScript gameOverWindow;
    private Tilemap wallTilemap;
    private BoundsInt bounds;
    private Camera mainCam;
    private Tilemap targetTilemap;
    [SerializeField] private GameObject[] enemyList;
    private GameObject tileHighlighter;

    //windows
    public InfoTabsScript infoTab;
    public DialogueWindowScript dialogueWindow; // Optional: a scene without villagers needs none.
    [SerializeField] private TradeWindowScript tradeWindow; // Optional: only a scene with a merchant has one.
    [SerializeField] private SkillTreeWindowScript skillTreeWindow; // Optional: wired into the scenes in a later step.

    [SerializeField] private EntityInfoTabScript entityInfoTabScript;
    [SerializeField] private GameObject itemsOnTile;
    private List<ItemObject> currentItemList = new List<ItemObject>();
    [SerializeField] private float groundItemSize = 0.7f;
    private readonly Dictionary<Vector2Int, SpriteRenderer> groundItems = new Dictionary<Vector2Int, SpriteRenderer>();
    [SerializeField] private GameObject itemListElement;
    private GameObject currentPlayerWeoponDisplay;
    private Color emptyWeaponDisplayColor;

    private void Awake() {  // <=== Awake gets called before start()
        mainCam = Camera.main;
        wallTilemap = GameObject.FindGameObjectWithTag("Walls").GetComponent<Tilemap>();
        enemyList = GameObject.FindGameObjectsWithTag("Enemy");
        targetTilemap = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        tileHighlighter = GameObject.FindGameObjectWithTag("TileHighlighter");
        entityInfoTabScript = GameObject.FindGameObjectWithTag("EnemyInfoTab").GetComponent<EntityInfoTabScript>();
        playerController = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerController>();
        itemsOnTile = GameObject.FindGameObjectWithTag("ItemsOnTile");
        currentPlayerWeoponDisplay = GameObject.FindGameObjectWithTag("CurrentPlayerWeoponDisplay");
        emptyWeaponDisplayColor = currentPlayerWeoponDisplay.GetComponent<Image>().color;

        // Optional: a window tagged "GameOverWindow". Without it the game still ends, just without UI.
        GameObject gameOverObject = GameObject.FindGameObjectWithTag("GameOverWindow");
        if (gameOverObject != null) {
            gameOverWindow = gameOverObject.GetComponent<GameOverWindowScript>();
        }

        infoTab = GetComponent<InfoTabsScript>();

        // The first scene of a run is where a restart after Game Over begins again (GameOverWindowScript).
        // The GameController wakes up first in every scene (execution order -20).
        if (string.IsNullOrEmpty(GameSession.Run.startScene)) {
            GameSession.Run.startScene = gameObject.scene.name;
        }
    }

    private void Start() {
        bounds = wallTilemap.cellBounds;
        mapSizeX = bounds.size.x;
        mapSizeY = bounds.size.y;
        currentTurnOwner = TurnOwner.Player;
        roundNumber = 1;
        isGameOver = false;
        GetObstaclesFromGrid();
        PrintTilesArray();
        sceneExits = FindObjectsByType<SceneExit>();

    }

    private void Update() {
        PlayerAttack();
        // While aiming an ability the right click cancels the aim (AbilityTargeting) and shows no info.
        if (Mouse.current.rightButton.wasPressedThisFrame && !IsPointerOverUi() && !AbilityTargeting.IsAiming) {
            entityInfoTabScript.SetActive(true);
            GetEntityInfo();
        }
        if (Keyboard.current.lKey.wasPressedThisFrame) {
            infoTab.ShowInteractionlog();
        }
    }

    /// <summary>
    /// Creates an empty Tile Array
    /// </summary>
    private void InitializeTilesArray() {
        // Index x runs one ahead of the tilemap column (the grid sits half a cell off), so the east edge lands on mapSizeX.
        tilesArray = new Tiles[mapSizeX + 1, mapSizeY];
        for (int i = 0; i <= mapSizeX; i++) {
            for (int j = 0; j < mapSizeY; j++) {
                tilesArray[i, j] = new Tiles(TileValue.Empty);
            }
        }
    }

    /// <summary>
    /// Prints the Current Tile Array to the Unity Log
    /// </summary>
    public string PrintTilesArray() {
        string output = "";
        for (int i = 0; i < mapSizeY; i++) {
            for (int j = 0; j < mapSizeX; j++) {
                TileValue value = tilesArray[j, i].GetTileValue();
                switch (value) {
                    case TileValue.Empty:
                        output += " 0";
                        break;
                    case TileValue.Player:
                        output += " P";
                        break;
                    case TileValue.Enemy:
                        output += " E";
                        break;
                    case TileValue.Item:
                        output += " I";
                        break;
                    case TileValue.Obstacle:
                        output += " X";
                        break;
                }
            }
            output += "\n";
        }
        return output;
    }

    /// <summary>
    /// Gives a Tile at the given Position the given value
    /// </summary>
    /// <param name="x">x Cord of Tile</param>
    /// <param name="y">y Cord of Tile</param>
    /// <param name="value">Value the Tile should take</param>
    public void SetTile(int x, int y, TileValue value) {
        if (IsValidTile(x, y)) {
            tilesArray[x, y].SetTileValue(value);
        }
    }

    public Tiles GetTile(int x, int y) {
        if (!IsValidTile(x, y)) {
            return null;
        }
        return tilesArray[x, y];
    }

    /// <summary>
    /// Checks if a Tile exists on the given Cords
    /// </summary>
    /// <param name="x">x Cord</param>
    /// <param name="y">y Cord</param>
    /// <returns>True if Tile exists, else False</returns>
    public bool IsValidTile(int x, int y) {
        return x >= 0 && x <= mapSizeX && y >= 0 && y < mapSizeY;
    }

    /// <summary>
    /// Checks if Tile at current Position is Empty
    /// </summary>
    /// <param name="x">x Cord</param>
    /// <param name="y">y Cord</param>
    /// <returns>True if Tile is empty, else False</returns>
    /// <exception cref="IndexOutofBounce">
    /// if Tile Cords are not in Range of Tile Array
    /// </exception>
    public bool IsTileEmpty(int x, int y) {
        return tilesArray[x, y].GetTileValue() == TileValue.Empty;
    }

    /// <summary>
    /// Return Tile Value at given Cords
    /// </summary>
    /// <param name="x">x Cord</param>
    /// <param name="y">y Cord</param>
    /// <returns>TileValue at Cords</returns>
    /// /// <exception cref="IndexOutofBounce">
    /// if Tile Cords are not in Range of Tile Array
    /// </exception>
    public TileValue GetTileValue(int x, int y) {
        return tilesArray[x, y].GetTileValue();
    }

    public Vector3Int TileToWorldCoordinate(int x, int y) {
        return new Vector3Int(x + bounds.xMin, mapSizeY - 1 - y + bounds.yMin, 0);
    }

    public Vector2Int WorldToTileCoordinate(Vector3 worldPos) {
        int x = Mathf.RoundToInt(worldPos.x - bounds.xMin);
        int y = Mathf.RoundToInt(mapSizeY - 1 - ( worldPos.y - bounds.yMin ));
        return new Vector2Int(x, y);
    }

    /// <summary>
    /// Gets the current position of the PlayerObject.
    /// </summary>
    /// <returns>Vector2Int PlayerPos </returns>
    public Vector2Int LocatePlayer() {
        return playerController.GetXY();
    }

    /// <summary>
    /// True while <paramref name="owner"/> is allowed to act. Always false after game over, during a conversation,
    /// while the trade window is open and while the next scene loads.
    /// </summary>
    public bool IsMyTurn(TurnOwner owner) {
        bool inConversation = ( dialogueWindow != null && dialogueWindow.BlocksPlayer() )
            || ( tradeWindow != null && tradeWindow.BlocksPlayer() )
            || ( skillTreeWindow != null && skillTreeWindow.BlocksPlayer() );
        return !isGameOver && !isLeavingScene && !inConversation && currentTurnOwner == owner;
    }

    public TurnOwner GetCurrentTurnOwner() {
        return currentTurnOwner;
    }

    /// <summary>
    /// Number of the current round. One round = one player action + every enemy's reaction.
    /// </summary>
    public int GetRoundNumber() {
        return roundNumber;
    }

    public bool IsGameOver() {
        return isGameOver;
    }

    /// <summary>
    /// Ends the player's action, lets every living enemy react, then starts the next round.
    /// Called by the player's Move/Attack. Enemies never call this.
    /// </summary>
    public void EndPlayerTurn() {
        if (isGameOver || isLeavingScene || currentTurnOwner != TurnOwner.Player) {
            return;
        }

        Vector2Int playerPos = LocatePlayer();
        // A move onto stairs leaves the scene instead of letting the enemies react.
        SceneExit exit = ExitAt(playerPos);
        if (exit != null && TryLeaveScene(exit)) {
            return;
        }
        ReloadItemOnTileList(playerPos.x, playerPos.y);

        currentTurnOwner = TurnOwner.Enemies;
        ResetHasMovedThisTurn();
        RunEnemyTurn(playerPos);
        infoTab.RefreshEnemyInfo(selectedEntity);

        if (isGameOver) {
            return;
        }
        // Cooldowns run down once per round, after the enemies reacted (the player may have no abilities in this scene).
        PlayerAbilities abilities = playerController.GetComponent<PlayerAbilities>();
        if (abilities != null) {
            abilities.TickCooldowns(AnyEnemyAwake());
        }
        roundNumber++;
        currentTurnOwner = TurnOwner.Player;
    }

    /// <summary>
    /// Every living enemy either attacks (adjacent) or moves towards the player (in view).
    /// Stops early once the player dies.
    /// </summary>
    private void RunEnemyTurn(Vector2Int playerPos) {
        foreach (GameObject enemy in enemyList) {
            if (isGameOver) {
                return;
            }
            EnemyController controller = enemy.GetComponent<EnemyController>();
            if (controller == null || controller.GetHasMovedThisTurn() || !controller.GetIsAlive()) {
                continue;
            }
            int distance = GetDistanceToTile(playerPos.x, playerPos.y, controller.GetXY().x, controller.GetXY().y);
            // Asleep -> awake: the line comes before this enemy's own attack or step.
            if (controller.UpdateAwake(NoticesPlayer(controller, distance))) {
                AnnounceWake();
            }
            // Stunned (Hilt Strike): the turn is lost, no attack and no step.
            if (controller.ConsumeStunTurn()) {
                controller.SetHasMovedThisTurn(true);
                continue;
            }

            if (distance == 1) {
                controller.Attack();
            } else if (distance <= controller.GetViewingDistance()) {
                controller.Movement();
            }
            controller.SetHasMovedThisTurn(true);
        }
    }

    /// <summary>
    /// True if a living enemy is within its viewing distance of the player: the same check as
    /// <see cref="RunEnemyTurn"/>, so an enemy that would act this round is awake. Cooldowns of abilities
    /// that only run in combat count only then (waiting is no rest).
    /// </summary>
    public bool AnyEnemyAwake() {
        Vector2Int playerPos = LocatePlayer();
        foreach (GameObject enemy in enemyList) {
            EnemyController controller = enemy != null ? enemy.GetComponent<EnemyController>() : null;
            if (controller == null || !controller.GetIsAlive()) {
                continue;
            }
            Vector2Int enemyPos = controller.GetXY();
            // A stunned one is still in the fight.
            int distance = GetDistanceToTile(playerPos.x, playerPos.y, enemyPos.x, enemyPos.y);
            if (NoticesPlayer(controller, distance)) {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The one rule for "awake": a neighbour attacks whatever its viewing distance is, anyone else acts within it.
    /// </summary>
    private static bool NoticesPlayer(EnemyController enemy, int distance) {
        return distance == 1 || distance <= enemy.GetViewingDistance();
    }

    /// <summary>The line for every enemy that wakes up (WRITING.md: one log line).</summary>
    public const string WakeLine = "Something in the dark turns toward your warmth.";

    /// <summary>The tip after the first wake line of a run (<see cref="RunState.wakeHintShown"/>).</summary>
    public const string WakeHintLine = "Let them come to you. Strike first, while they still walk.";

    private void AnnounceWake() {
        infoTab.StandardLogMessage(WakeLine);
        RunState run = GameSession.Run;
        if (!run.wakeHintShown) {
            run.wakeHintShown = true;
            infoTab.StandardLogMessage(WakeHintLine);
        }
    }

    private SceneExit ExitAt(Vector2Int tile) {
        foreach (SceneExit exit in sceneExits) {
            if (exit.GetXY() == tile) {
                return exit;
            }
        }
        return null;
    }

    /// <summary>
    /// Copies the player into the GameSession and loads the exit's target scene, where the player
    /// arrives next to the target exit (PlayerController.Awake). No input counts until then.
    /// </summary>
    /// <returns>False if the target scene is not in the build settings: the turn goes on as usual</returns>
    private bool TryLeaveScene(SceneExit exit) {
        string target = exit.GetTargetScene();
        if (!Application.CanStreamedLevelBeLoaded(target)) {
            Debug.LogError(exit.name + ": scene '" + target + "' is not in the build settings.", exit);
            return false;
        }
        isLeavingScene = true;
        GameSession.SavePlayer(playerController);
        GameSession.Run.arrivalExitId = exit.GetTargetExitId();
        PlayerState saved = GameSession.Run.player;
        Debug.Log("[GameSession] " + gameObject.scene.name + " -> " + target + " (exit " + exit.GetExitId() + " to "
            + exit.GetTargetExitId() + "), level " + saved.level + ", health " + saved.health + ", " + saved.pack.Count + " pack entries");
        // Loads at the end of this frame and destroys every object of this scene; only the copy above stays.
        SceneManager.LoadScene(target);
        return true;
    }

    /// <summary>
    /// True if the Obstacles tilemap has a tile on tile index (x, y). Reads the tilemap itself, so it works
    /// already in Awake, before the tile array exists (same mapping as GetObstaclesFromGrid).
    /// </summary>
    public bool HasObstacleOnGrid(int x, int y) {
        BoundsInt grid = wallTilemap.cellBounds;
        return wallTilemap.HasTile(new Vector3Int(x - 1 + grid.xMin, grid.size.y - 1 - y + grid.yMin, 0));
    }

    private void ResetHasMovedThisTurn() {
        foreach (GameObject entity in enemyList) {
            entity.GetComponent<EntityController>().SetHasMovedThisTurn(false);
        }
    }

    /// <summary>
    /// Called by the PlayerController when the player dies. Blocks all further input
    /// and shows the GameOverWindow if the scene has one.
    /// </summary>
    public void GameOver() {
        if (isGameOver) {
            return;
        }
        isGameOver = true;
        string message = playerController.GetEntityName() + " died in round " + roundNumber + ". Game Over.";
        infoTab.StandardLogMessage(message);
        if (gameOverWindow != null) {
            gameOverWindow.ShowGameOver(message);
        } else {
            Debug.Log(message + " (no object tagged GameOverWindow in scene)");
        }
    }

    private void GetObstaclesFromGrid() {
        mapSizeX = bounds.size.x;
        mapSizeY = bounds.size.y;
        InitializeTilesArray();
        foreach (var pos in bounds.allPositionsWithin) {
            if (wallTilemap.HasTile(pos)) {
                int arrayX = pos.x - bounds.xMin;
                int arrayY = pos.y - bounds.yMin;
                arrayY = mapSizeY - 1 - arrayY;
                SetTile(arrayX + 1, arrayY, TileValue.Obstacle);
            }
        }
    }

    public int GetDistanceToTile(int startX, int startY, int endX, int endY) {
        return Math.Abs(startX - endX) + Math.Abs(startY - endY);
    }

    private void PlayerAttack() { //This is here for now, should be in the PlayerController tho. Update idk maybe this should stay here
        int attackDistance = 1;
        // While aiming an ability the click chooses the target and is no attack.
        if (AbilityTargeting.IsAiming || !IsMyTurn(TurnOwner.Player) || !Mouse.current.leftButton.wasPressedThisFrame || IsPointerOverUi()) {
            return;
        }
        Vector2Int hovered = GetTileHoveredByMouse();
        if (GetTileValue(hovered.x, hovered.y) != TileValue.Enemy) {
            return;
        }

        Vector2Int playerPos = playerController.GetXY();
        foreach (GameObject enemy in enemyList) {
            EnemyController enemyController = enemy.GetComponent<EnemyController>();
            if (enemyController == null || !enemyController.GetIsAlive()) {
                continue;
            }
            Vector2Int enemyPos = enemyController.GetXY();
            if (enemyPos != hovered) {
                continue;
            }
            if (GetDistanceToTile(playerPos.x, playerPos.y, enemyPos.x, enemyPos.y) > attackDistance) {
                return; // out of reach: no action, no turn spent
            }

            // log first so the message shows the damage dealt, then apply it (may kill the enemy)
            infoTab.HitLogMessage(playerController, enemyController);
            enemyController.AdjustHealth(-playerController.GetAttackDamage());
            infoTab.RefreshEnemyInfo(selectedEntity);
            EndPlayerTurn();
            return;
        }
    }

    private void GetEntityInfo() {
        if (GetTileValue(GetTileHoveredByMouse().x, GetTileHoveredByMouse().y) == TileValue.Enemy) {
            //This is prob. very consuming but works for now. Should be reworked in the future 
            foreach (GameObject enemy in enemyList) {
                EnemyController controller = enemy.GetComponent<EnemyController>();
                // A dead enemy keeps its coordinates, so without this check it could hide a living one on the same tile.
                if (controller.GetIsAlive() && controller.GetXY().x == GetTileHoveredByMouse().x && controller.GetXY().y == GetTileHoveredByMouse().y) {

                    entityInfoTabScript.ShowWindow(
                        controller.GetEntityName(),
                        controller.GetHealth().ToString(),
                         controller.GetAttackDamage().ToString(),
                         controller.GetMaxHealth().ToString(),
                         controller.getStatus().ToString()
                    );
                    selectedEntity = controller;
                }
            }
        } else if (GetTileValue(GetTileHoveredByMouse().x, GetTileHoveredByMouse().y) == TileValue.Player) {

            entityInfoTabScript.ShowWindow(
                        playerController.GetEntityName(),
                        playerController.GetHealth().ToString(),
                         playerController.GetAttackDamage().ToString(),
                         playerController.GetMaxHealth().ToString(),
                         playerController.getStatus().ToString()
            );
            selectedEntity = playerController;
        }
    }

    public Vector2Int GetTileHoveredByMouse() {
        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPos = mainCam.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, mainCam.nearClipPlane));
        Vector3Int cellPos = targetTilemap.WorldToCell(mouseWorldPos);

        Vector3 cellCenterPos = targetTilemap.GetCellCenterWorld(cellPos);
        tileHighlighter.transform.position = cellCenterPos;

        Vector2Int arrayPos = WorldToTileCoordinate(tileHighlighter.transform.position);

        arrayPos.x = Mathf.Clamp(arrayPos.x, 0, mapSizeX - 1);
        arrayPos.y = Mathf.Clamp(arrayPos.y, 0, mapSizeY - 1);
        return new Vector2Int(arrayPos.x, arrayPos.y);
    }


    public Vector2Int getMapSize() {
        return new Vector2Int(mapSizeX, mapSizeY);
    }

    /// <summary>
    /// Get the Items on a certain Tile
    /// </summary>
    /// <param name="xPos">xPos of the Tile to check</param>
    /// <param name="yPos">yPos of the Tile to check</param>
    /// <returns>List with Items on Tile if the isnt empty</returns>
    private List<ItemObject> ItemOnTileInLog(int xPos, int yPos) {

        if (currentItemList.Count == 0) {
            HideWeoponList();
            Debug.Log("No Items on Tile " + xPos + "<||>" + yPos);
            return null;
        }
        Debug.Log("Items on Tile " + xPos + "<||>" + yPos + ": " + ItemListToString(currentItemList));
        ShowWeoponList();
        return currentItemList;
    }

    /// <summary>
    /// Gets the current ItemList of a Tile
    /// </summary>
    /// <param name="xPos">xPos of the Tile</param>
    /// <param name="yPos">yPos of the Tile</param>
    private void ReloadItemOnTileList(int xPos, int yPos) {
        currentItemList = tilesArray[xPos, yPos].getItemList();
        ItemOnTileInLog(xPos, yPos);
    }

    //TODO!
    private void ShowWeoponList() {
        itemsOnTile.SetActive(true);
        ReloadItemListElements();
    }

    private void HideWeoponList() {
        itemsOnTile.SetActive(false);
        ReloadItemListElements();
    }

    /// <summary>
    /// Creates a new GameOject for every Item in the current ItemList
    /// </summary>
    private void ReloadItemListElements() {
        if (currentItemList == null) {
            return;
        }
        DeleteAllChildrenOfParent(itemsOnTile);
        float xOffSet = 0;
        float spacing = 50;
        foreach (ItemObject item in currentItemList) {
            GameObject newItemListElem = Instantiate(itemListElement,
                        new Vector3(itemsOnTile.transform.position.x + xOffSet, itemsOnTile.transform.position.y),
                        itemsOnTile.transform.rotation,
                        itemsOnTile.transform
                        );
            xOffSet += spacing;
            newItemListElem.GetComponent<Image>().sprite = item.ItemSprite;
            newItemListElem.GetComponent<ItemListElementScript>().SetItemObject(item);
        }
    }


    /// <summary>
    /// Destroys all Children of a parent
    /// </summary>
    /// <param name="parent">parent with children</param>
    private void DeleteAllChildrenOfParent(GameObject parent) {
        foreach (Transform child in parent.transform) {
            GameObject.Destroy(child.gameObject);
        }
    }

    /// <summary>
    /// Returns a String of an Itemlist
    /// Items are spaced by || 
    /// </summary>
    /// <param name="items"> an Itemlist</param>
    /// <returns>String containing names off all items</returns>
    private string ItemListToString(List<ItemObject> items) {
        string output = "";
        foreach (ItemObject item in items) {
            output += item.name + " || ";
        }
        return output;
    }

    /// <summary>
    /// Sets the player Weopon and load shows the current weopon sprite in the bottom left
    /// </summary>
    /// <param name="weopon">Weopon to set as the playerWeopon, null for empty hands</param>
    public void setPlayerWeopon(WeoponObeject weopon) {
        playerController.setPlayerWeopon(weopon);
        Image display = currentPlayerWeoponDisplay.GetComponent<Image>();
        display.color = weopon != null ? Color.white : emptyWeaponDisplayColor;
        display.sprite = weopon != null ? weopon.ItemSprite : null;
    }

    /// <summary>
    /// Removes a certain Item from a certain Tile
    /// </summary>
    /// <param name="xPos">xPos of the tile</param>
    /// <param name="yPos">yPos of the tile</param>
    /// <param name="item">item to remove</param>
    public void removeItemFromTile(int xPos, int yPos, ItemObject item) {
        GetTile(xPos, yPos).RemoveItemFromList(item);
        ReloadItemListElements();
        RefreshGroundItem(xPos, yPos);
    }

    /// <summary>
    /// Puts an item on a tile and shows it on the map
    /// </summary>
    /// <param name="xPos">xPos of the tile</param>
    /// <param name="yPos">yPos of the tile</param>
    /// <param name="item">item to add</param>
    public void AddItemToTile(int xPos, int yPos, ItemObject item) {
        GetTile(xPos, yPos).addItemToItemList(item);
        RefreshGroundItem(xPos, yPos);
    }

    /// <summary>
    /// Shows the newest item of a tile on the map. One sprite per tile is enough,
    /// the item list names the rest once the player stands there.
    /// </summary>
    private void RefreshGroundItem(int xPos, int yPos) {
        Vector2Int tile = new Vector2Int(xPos, yPos);
        if (groundItems.TryGetValue(tile, out SpriteRenderer oldMarker)) {
            Destroy(oldMarker.gameObject);
            groundItems.Remove(tile);
        }
        List<ItemObject> items = GetTile(xPos, yPos).getItemList();
        if (items.Count > 0) {
            groundItems[tile] = CreateGroundItem(tile, items[items.Count - 1]);
        }
    }

    private SpriteRenderer CreateGroundItem(Vector2Int tile, ItemObject item) {
        SpriteRenderer playerSprite = playerController.GetComponentInChildren<SpriteRenderer>();
        SpriteRenderer marker = new GameObject("GroundItem").AddComponent<SpriteRenderer>();
        marker.sprite = item.ItemSprite;
        marker.sharedMaterial = playerSprite.sharedMaterial;
        // On the entities' layer, so the fog hides it, but one step below so entities stand on top.
        marker.sortingLayerID = playerSprite.sortingLayerID;
        marker.sortingOrder = playerSprite.sortingOrder - 1;
        marker.transform.position = TileToWorldCoordinate(tile.x, tile.y);
        // Item sprites differ in size and pixels per unit, so each one gets fitted to the tile.
        Vector3 size = item.ItemSprite.bounds.size;
        marker.transform.localScale = Vector3.one * ( groundItemSize / Mathf.Max(size.x, size.y) );
        return marker;
    }

    /// <summary>
    /// Moves an item from the player's tile into the pack. A full pack leaves it on the tile.
    /// </summary>
    /// <param name="item">item lying on the player's tile</param>
    public void PickUpItem(ItemObject item) {
        if (!playerController.GetInventory().TryAdd(item)) {
            infoTab.StandardLogMessage("No room for " + item.name + " in your pack.");
            return;
        }
        Vector2Int playerPos = LocatePlayer();
        removeItemFromTile(playerPos.x, playerPos.y, item);
        infoTab.StandardLogMessage("You pick up " + item.name + ".");
        if (!string.IsNullOrEmpty(item.description)) {
            infoTab.StandardLogMessage(item.description);
        }
        // From now on the Tallyman does not hand out another ledger in this run, even if this one is dropped again.
        if (item.name == StoryOutcome.LedgerItemName) {
            GameSession.Run.ledgerDropped = true;
        }
    }

    /// <summary>
    /// Moves an item from the pack onto the player's tile, from where it can be picked up again.
    /// </summary>
    /// <param name="entry">entry of the player's pack</param>
    public void DropItem(InventoryEntry entry) {
        if (isGameOver || !playerController.GetInventory().RemoveOne(entry)) {
            return;
        }
        Vector2Int playerPos = LocatePlayer();
        AddItemToTile(playerPos.x, playerPos.y, entry.Item);
        ReloadItemOnTileList(playerPos.x, playerPos.y);
        infoTab.StandardLogMessage("You drop " + entry.Item.name + ".");
    }

    /// <summary>
    /// True while the mouse is over a window, so a click there does not also act on the map below.
    /// </summary>
    private bool IsPointerOverUi() {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }
}
