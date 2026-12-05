using Scripts;

using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Fills a <see cref="WorldMap"/> from the tilemaps of a scene built in the editor (Level1, OpenWorld, Dungeon1),
/// until the runtime build from text maps takes over (plan "TombTrail Kartensystem", step 4).
/// Tile and cell meet through the grid: a cell belongs to the tile whose Unity position (x, -y) is its centre.
/// In today's scenes the grid sits half a cell off (0.5, -0.5), so cell column c lies under tile x = c + 1; that
/// used to be the "+1" in the GameController and is now just the grid's business.
/// </summary>
public static class TilemapWorldAdapter {

    /// <summary>One tile per cell inside the bounds of <paramref name="walls"/>: obstacle where it has a tile, else empty.</summary>
    public static WorldMap Build(Tilemap walls) {
        WorldMap map = new WorldMap();
        foreach (Vector3Int cell in walls.cellBounds.allPositionsWithin) {
            TileValue value = walls.HasTile(cell) ? TileValue.Obstacle : TileValue.Empty;
            map.SetTile(CellToWorld(walls, cell), new Tiles(value));
        }
        return map;
    }

    /// <summary>The tile whose centre the cell is.</summary>
    public static WorldPos CellToWorld(Tilemap tilemap, Vector3Int cell) {
        return WorldPos.FromUnity(tilemap.GetCellCenterWorld(cell));
    }

    /// <summary>The cell under the tile.</summary>
    public static Vector3Int WorldToCell(Tilemap tilemap, WorldPos p) {
        return tilemap.WorldToCell(p.ToUnity());
    }

    /// <summary>
    /// The tile of an old tile index (x, y): the fields x and y that the figures and exits of today's scenes
    /// carry (MapBuilder, hand-placed in Level1). Old index (0, 0) was the north-west corner of the obstacle
    /// tilemap's bounds, one column west of it; its Unity position was (x + xMin, height - 1 - y + yMin).
    /// </summary>
    public static WorldPos FromSceneIndex(Tilemap walls, int x, int y) {
        BoundsInt b = walls.cellBounds;
        return WorldPos.FromUnity(new Vector3(x + b.xMin, b.size.y - 1 - y + b.yMin, 0));
    }
}
