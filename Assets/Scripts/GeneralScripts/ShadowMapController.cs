using System.Collections.Generic;
using System.Drawing;

using Scripts;

using Unity.VisualScripting;

using UnityEngine;
using UnityEngine.Tilemaps;

public class ShadowMapController : MonoBehaviour {
    private GameController gamecontroller;
    [SerializeField] private Tilemap shadowMap;
    [SerializeField] private Tile[] shadowMapTiles;

    private Vector2Int playerPos;

    [SerializeField] private int playerViewingDistance;
    private RectInt map;

    void Awake() {
        gamecontroller = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();

    }

    private void Start() {
        playerPos = gamecontroller.LocatePlayer();
        map = gamecontroller.GetMapBounds();
        GenerateShadowMap();
        // Has to stay behind GenerateShadowMap, which paints everything black. Update only reacts to position changes.
        UpdateShadowMap();
    }

    void Update() {
        if (playerPos != gamecontroller.LocatePlayer()) {
            playerPos = gamecontroller.LocatePlayer();
            UpdateShadowMap();
        }
    }

    // Every tile of the map, west to east, and in each column north to south (the order matters for walls that
    // a line of sight marks as seen: they turn grey in the same pass only if their column comes later).
    private void GenerateShadowMap() {
        for (int i = map.xMin; i < map.xMax; i++) {
            for (int j = map.yMin; j < map.yMax; j++) {
                shadowMap.SetTile(CellOf(i, j), shadowMapTiles[0]);
            }
        }
    }

    private void UpdateShadowMap() {
        WorldMap world = gamecontroller.World;
        for (int i = map.xMin; i < map.xMax; i++) {
            for (int j = map.yMin; j < map.yMax; j++) {
                Tiles tile = world.GetTile(new WorldPos(i, j));
                if (tile.GetWasSeen()) {
                    shadowMap.SetTile(CellOf(i, j), shadowMapTiles[1]);
                }
                int dx = i - playerPos.x;
                int dy = j - playerPos.y;
                if (dx * dx + dy * dy <= playerViewingDistance * playerViewingDistance && HasLineOfSight(playerPos, new Vector2Int(i, j))) {
                    shadowMap.SetTile(CellOf(i, j), shadowMapTiles[2]);
                    tile.SetWasSeen(true);
                }
            }
        }
    }

    /// <summary>
    /// Fog cell under tile (x, y). Goes through world space, so it holds for every map position and size.
    /// </summary>
    private Vector3Int CellOf(int x, int y) {
        return shadowMap.WorldToCell(gamecontroller.TileToWorldCoordinate(x, y));
    }

    private bool HasLineOfSight(Vector2Int start, Vector2Int end) {
        List<Vector2Int> line = GetLine(start, end);
        WorldMap world = gamecontroller.World;
        foreach (var tile in line) {
            Tiles seen = world.GetTile(tile);
            // No tile (outside the map) blocks the view like a wall.
            if (seen == null || seen.GetTileValue() == TileValue.Obstacle) {
                // The wall itself counts as seen, everything behind it stays hidden.
                seen?.SetWasSeen(true);
                return tile == end;
            }
        }
        return true;
    }

    private List<Vector2Int> GetLine(Vector2Int start, Vector2Int end) {
        List<Vector2Int> line = new List<Vector2Int>();

        int x0 = start.x;
        int y0 = start.y;
        int x1 = end.x;
        int y1 = end.y;

        int dx = Mathf.Abs(x1 - x0);
        int dy = Mathf.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;

        while (true) {
            line.Add(new Vector2Int(x0, y0));
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 > -dy) { err -= dy; x0 += sx; }
            if (e2 < dx) { err += dx; y0 += sy; }
        }

        return line;
    }

}
