using System;

using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Paints a <see cref="WorldLayout"/> onto the tilemaps of a grid, one block per chunk (SetTilesBlock), plan
/// "TombTrail Kartensystem" step 4. Shared by the runtime build (<see cref="WorldBuilder"/>) and the editor tool
/// (MapBuilder), so both paint the same tiles. Tilemaps:
///
/// - Floor and Obstacles: the plain tiles of the legend; the game reads Obstacles (an obstacle tile = impassable).
/// - TerrainView, half a cell to the south-west: the Wang corner tiles (<see cref="WangCorners"/>), one on every corner of
///   four tiles. Corners outside the level take the terrain of the nearest edge tile.
/// - ObstacleView, on the grid: obstacles outside every Wang set (tree, house wall) again, on top of the terrain view.
///
/// Neither view carries a tag or a collider; the game never sees them. The world tile (x, y) lies in the cell under
/// its Unity position (x, -y): cell = cell of tile (0, 0) + (x, -y).
/// </summary>
public static class WorldPainter {
    public const string TerrainViewName = "TerrainView";
    public const string ObstacleViewName = "ObstacleView";

    private const int Size = ChunkCoord.Size;

    /// <summary>Paints everything and returns the corner statistics (null for a legend without Wang sets).</summary>
    public static WangCorners.Stats Paint(WorldLayout layout, Tilemap floor, Tilemap obstacles) {
        MapLegend legend = layout.Legend;
        bool wang = legend.wangSets.Count > 0;
        if (wang) CheckWangTiles(legend);
        Vector3Int origin = floor.WorldToCell(new WorldPos(0, 0).ToUnity());
        Tilemap above = wang ? ViewTilemap(obstacles, ObstacleViewName, 2, Vector3.zero) : null;

        var floorBlock = new TileBase[Size * Size];
        var obstacleBlock = new TileBase[Size * Size];
        var aboveBlock = new TileBase[Size * Size];
        foreach (ChunkCoord coord in layout.ChunkCoords()) {
            Array.Clear(floorBlock, 0, floorBlock.Length);
            Array.Clear(obstacleBlock, 0, obstacleBlock.Length);
            Array.Clear(aboveBlock, 0, aboveBlock.Length);
            for (int ly = 0; ly < Size; ly++) {
                for (int lx = 0; lx < Size; lx++) {
                    char symbol = layout.SymbolAt(coord.ToWorld(lx, ly));
                    if (symbol == WangCorners.NoTerrain) continue;
                    MapLegend.Entry terrain = layout.Entry(symbol);
                    // Block rows go up (south to north), the chunk's local y goes down.
                    int i = lx + ( Size - 1 - ly ) * Size;
                    floorBlock[i] = terrain.floor;
                    obstacleBlock[i] = terrain.obstacle;
                    if (wang) {
                        char shown = WangCorners.ViewTerrain(legend, terrain);
                        // An obstacle the sets don't draw (tree, house wall) goes on top of the terrain view again.
                        if (shown != WangCorners.NoTerrain && shown != symbol) aboveBlock[i] = terrain.obstacle;
                    }
                }
            }
            WorldPos o = coord.Origin;
            var block = new BoundsInt(origin.x + o.x, origin.y - o.y - ( Size - 1 ), 0, Size, Size, 1);
            floor.SetTilesBlock(block, floorBlock);
            obstacles.SetTilesBlock(block, obstacleBlock);
            if (wang) above.SetTilesBlock(block, aboveBlock);
        }
        floor.CompressBounds();
        obstacles.CompressBounds();
        if (!wang) return null;
        above.CompressBounds();
        return PaintCorners(layout, ViewTilemap(obstacles, TerrainViewName, 1, new Vector3(-0.5f, -0.5f, 0f)), origin);
    }

    /// <summary>
    /// The terrain view. Corner (x, y) is the point between the tiles (x-1, y-1), (x, y-1), (x-1, y) and (x, y); the level
    /// with bounds b has the corners x = b.xMin..b.xMax, y = b.yMin..b.yMax. Its display cell is the cell of tile (x, y)
    /// one row up: the view tilemap sits half a cell south-west, so its cell (i, j) covers the corner between grid cells
    /// i-1, i and j-1, j. Painted in blocks per chunk: a corner belongs to the chunk of its south-east tile, clamped into
    /// the level, so the chunks of the east and south edge take the extra column and row.
    /// </summary>
    private static WangCorners.Stats PaintCorners(WorldLayout layout, Tilemap view, Vector3Int origin) {
        MapLegend legend = layout.Legend;
        RectInt b = layout.Bounds;
        var stats = new WangCorners.Stats();
        ChunkCoord min = new WorldPos(b.xMin, b.yMin).Chunk;
        ChunkCoord max = new WorldPos(b.xMax - 1, b.yMax - 1).Chunk;
        var shownOf = new System.Collections.Generic.Dictionary<char, char>();
        var block = new TileBase[( Size + 1 ) * ( Size + 1 )];
        for (int cy = min.y; cy <= max.y; cy++) {
            for (int cx = min.x; cx <= max.x; cx++) {
                WorldPos o = new ChunkCoord(cx, cy).Origin;
                int xs = Mathf.Max(o.x, b.xMin), ys = Mathf.Max(o.y, b.yMin);
                int xe = o.x + Size - 1 >= b.xMax - 1 ? b.xMax : o.x + Size - 1;
                int ye = o.y + Size - 1 >= b.yMax - 1 ? b.yMax : o.y + Size - 1;
                int w = xe - xs + 1, h = ye - ys + 1;
                Array.Clear(block, 0, block.Length);
                for (int y = ys; y <= ye; y++) {
                    for (int x = xs; x <= xe; x++) {
                        TileBase tile = WangCorners.Choose(legend,
                            Shown(layout, shownOf, b, x - 1, y - 1), Shown(layout, shownOf, b, x, y - 1),
                            Shown(layout, shownOf, b, x - 1, y), Shown(layout, shownOf, b, x, y), out WangCorners.Corner kind);
                        if (kind == WangCorners.Corner.Full) stats.full++;
                        else if (kind == WangCorners.Corner.Transition) stats.transitions++;
                        else stats.fallbacks++;
                        block[( x - xs ) + ( ye - y ) * w] = tile;
                    }
                }
                var bounds = new BoundsInt(origin.x + xs, origin.y + 1 - ye, 0, w, h, 1);
                // SetTilesBlock reads exactly w * h entries.
                var exact = new TileBase[w * h];
                Array.Copy(block, exact, w * h);
                view.SetTilesBlock(bounds, exact);
            }
        }
        view.CompressBounds();
        return stats;
    }

    // The view terrain of the tile, clamped into the level (corners outside take the nearest edge tile).
    private static char Shown(WorldLayout layout, System.Collections.Generic.Dictionary<char, char> cache, RectInt b, int x, int y) {
        x = Mathf.Clamp(x, b.xMin, b.xMax - 1);
        y = Mathf.Clamp(y, b.yMin, b.yMax - 1);
        char symbol = layout.SymbolAt(new WorldPos(x, y));
        if (symbol == WangCorners.NoTerrain) return WangCorners.NoTerrain;
        if (!cache.TryGetValue(symbol, out char shown)) {
            shown = WangCorners.ViewTerrain(layout.Legend, layout.Entry(symbol));
            cache[symbol] = shown;
        }
        return shown;
    }

    private static void CheckWangTiles(MapLegend legend) {
        foreach (MapLegend.WangSet set in legend.wangSets) {
            if (set.tiles == null || set.tiles.Length != 16 || Array.IndexOf(set.tiles, null) >= 0) {
                throw new InvalidOperationException("The Wang set " + set.lower + "/" + set.upper + " of " + legend.name + " has no 16 tiles. Build the map once in the editor (MapBuilder) to create them.");
            }
        }
    }

    /// <summary>
    /// The display tilemap of this name under the grid, created on first use with the renderer settings of the
    /// obstacle tilemap and drawn just above it.
    /// </summary>
    public static Tilemap ViewTilemap(Tilemap obstacles, string name, int orderAbove, Vector3 offset) {
        Transform grid = obstacles.transform.parent;
        Transform existing = grid.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
        if (existing == null) go.transform.SetParent(grid, false);
        go.transform.localPosition = offset;
        var source = obstacles.GetComponent<TilemapRenderer>();
        var renderer = go.GetComponent<TilemapRenderer>();
        renderer.sharedMaterial = source.sharedMaterial;
        renderer.sortingLayerID = source.sortingLayerID;
        renderer.sortingOrder = source.sortingOrder + orderAbove;
        renderer.mode = source.mode;
        return go.GetComponent<Tilemap>();
    }
}
