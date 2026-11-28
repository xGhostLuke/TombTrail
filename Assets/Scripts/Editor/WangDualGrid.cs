using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using UnityEditor;

using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Soft borders between terrains for the map builder (dual grid). The map cells keep their plain tiles on Floor and
/// Obstacles, which the game reads; two display tilemaps sit above them on the Obstacles sorting layer:
///
/// - TerrainView, half a cell to the south-west: each of its tiles sits on the corner of four map cells and comes from
///   the Wang set of their terrains (corner mask NW 8, NE 4, SW 2, SE 1, a set bit means the set's upper terrain).
///   A corner whose terrains no single set covers (three terrains, or two without a set) stays empty, so the plain
///   tiles of the four cells show through there, as before the sets.
/// - ObstacleView, on the grid: obstacles outside every set (tree, house wall) again, on top of the terrain beneath.
///
/// Neither tilemap carries a tag or a collider; the game never sees them.
/// </summary>
public static class WangDualGrid {
    public const string TerrainViewName = "TerrainView";
    public const string ObstacleViewName = "ObstacleView";
    public const char NoTerrain = '\0';

    public enum Corner { Full, Transition, Fallback }

    public class Stats {
        public int full, transitions, fallbacks;

        public override string ToString() {
            return transitions + " transition tiles, " + full + " full tiles, " + fallbacks + " plain corners";
        }
    }

    /// <summary>
    /// The terrain a cell shows on the terrain view: its own when a set knows it, otherwise its ground (tree on grass),
    /// otherwise none.
    /// </summary>
    public static char ViewTerrain(MapLegend legend, MapLegend.Entry terrain) {
        char own = terrain.symbol[0];
        if (legend.SetWith(own) != null) return own;
        if (!string.IsNullOrEmpty(terrain.ground) && legend.SetWith(terrain.ground[0]) != null) return terrain.ground[0];
        return NoTerrain;
    }

    /// <summary>
    /// The display tile for the corner between four cells, or null when the plain tiles show through.
    /// </summary>
    public static TileBase Choose(MapLegend legend, char nw, char ne, char sw, char se, out Corner kind) {
        kind = Corner.Fallback;
        char[] corners = { nw, ne, sw, se };
        if (corners.Contains(NoTerrain)) return null;
        char[] distinct = corners.Distinct().ToArray();
        if (distinct.Length == 1) {
            MapLegend.WangSet set = legend.SetWith(nw);
            if (set == null) return null;
            kind = Corner.Full;
            return set.tiles[set.IsUpper(nw) ? 15 : 0];
        }
        if (distinct.Length == 2) {
            MapLegend.WangSet set = legend.SetOf(distinct[0], distinct[1]);
            if (set == null) return null;
            int mask = (set.IsUpper(nw) ? 8 : 0) | (set.IsUpper(ne) ? 4 : 0) | (set.IsUpper(sw) ? 2 : 0) | (set.IsUpper(se) ? 1 : 0);
            kind = Corner.Transition;
            return set.tiles[mask];
        }
        return null;
    }

    /// <summary>
    /// Paints both views. terrain[col, y] and overlay[col, y] use the cells of the Floor tilemap (y counts up from the
    /// south edge). Cells outside the map take the terrain of the nearest edge cell.
    /// </summary>
    public static Stats Paint(MapLegend legend, Tilemap obstacles, char[,] terrain, TileBase[,] overlay) {
        EnsureTiles(legend);
        Tilemap view = ViewTilemap(obstacles, TerrainViewName, 1, new Vector3(-0.5f, -0.5f, 0f));
        Tilemap above = ViewTilemap(obstacles, ObstacleViewName, 2, Vector3.zero);
        int width = terrain.GetLength(0), height = terrain.GetLength(1);
        var stats = new Stats();
        for (int i = 0; i <= width; i++) {
            for (int j = 0; j <= height; j++) {
                // Display cell (i, j) covers the corner between map cells i-1 and i, j-1 and j.
                Corner kind;
                TileBase tile = Choose(legend,
                    At(terrain, i - 1, j), At(terrain, i, j),
                    At(terrain, i - 1, j - 1), At(terrain, i, j - 1), out kind);
                if (kind == Corner.Full) stats.full++;
                else if (kind == Corner.Transition) stats.transitions++;
                else stats.fallbacks++;
                if (tile != null) view.SetTile(new Vector3Int(i, j, 0), tile);
            }
        }
        for (int col = 0; col < width; col++) {
            for (int y = 0; y < height; y++) {
                if (overlay[col, y] != null) above.SetTile(new Vector3Int(col, y, 0), overlay[col, y]);
            }
        }
        view.CompressBounds();
        above.CompressBounds();
        return stats;
    }

    private static char At(char[,] terrain, int col, int y) {
        col = Mathf.Clamp(col, 0, terrain.GetLength(0) - 1);
        y = Mathf.Clamp(y, 0, terrain.GetLength(1) - 1);
        return terrain[col, y];
    }

    /// <summary>
    /// Fills the 16 tiles of every set from its sheet (sprites wang_0 to wang_15). Missing Tile assets are created next
    /// to the legend under Tiles/&lt;sheet name&gt;/; existing ones are reused, so their GUIDs stay.
    /// </summary>
    public static void EnsureTiles(MapLegend legend) {
        bool changed = false;
        foreach (MapLegend.WangSet set in legend.wangSets) {
            if (set.tiles != null && set.tiles.Length == 16 && set.tiles.All(t => t != null)) continue;
            if (set.sheet == null) throw new InvalidOperationException("The Wang set " + set.lower + "/" + set.upper + " of " + legend.name + " has no sheet.");
            string sheetPath = AssetDatabase.GetAssetPath(set.sheet);
            Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToDictionary(s => s.name);
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(legend)).Replace('\\', '/') + "/Tiles/" + set.sheet.name;
            EnsureFolder(folder);
            var tiles = new TileBase[16];
            for (int mask = 0; mask < 16; mask++) {
                if (set.tiles != null && set.tiles.Length == 16 && set.tiles[mask] != null) {
                    tiles[mask] = set.tiles[mask];
                    continue;
                }
                Sprite sprite;
                if (!sprites.TryGetValue("wang_" + mask, out sprite)) {
                    throw new InvalidOperationException(sheetPath + " has no sprite wang_" + mask + ". Slice the sheet into wang_0 to wang_15 first.");
                }
                string path = folder + "/wang_" + mask + ".asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null) {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.sprite = sprite;
                    tile.colliderType = Tile.ColliderType.None;
                    AssetDatabase.CreateAsset(tile, path);
                }
                tiles[mask] = tile;
            }
            set.tiles = tiles;
            changed = true;
        }
        if (changed) {
            EditorUtility.SetDirty(legend);
            AssetDatabase.SaveAssetIfDirty(legend);
        }
    }

    private static void EnsureFolder(string folder) {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }

    /// <summary>
    /// The display tilemap of this name under the grid, created on first use with the renderer settings of the
    /// obstacle tilemap and drawn just above it.
    /// </summary>
    private static Tilemap ViewTilemap(Tilemap obstacles, string name, int orderAbove, Vector3 offset) {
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
