using System;
using System.Collections.Generic;

using Scripts;

using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// What each character of a text map means. One legend serves many maps.
/// </summary>
[CreateAssetMenu(fileName = "MapLegend", menuName = "TombTrail/Map Legend")]
public class MapLegend : ScriptableObject {
    [Serializable]
    public class Entry {
        [Tooltip("One character of the map text.")]
        public string symbol = ".";
        public string label = "Grass";
        public MapSymbolKind kind = MapSymbolKind.Terrain;
        [Tooltip("Terrain: painted on the Floor tilemap. Leave empty for none.")]
        public TileBase floor;
        [Tooltip("Terrain: painted on the Obstacles tilemap, which makes the tile impassable. Leave empty for walkable ground.")]
        public TileBase obstacle;
        [Tooltip("Spawn: the prefab placed on this tile. It needs tile fields x and y, like every entity.")]
        public GameObject prefab;
        [Tooltip("Player start, spawns and notes stand on this terrain symbol. A terrain outside every Wang set (tree, house wall) shows the transitions of this terrain beneath its own tile.")]
        public string ground = ".";
    }

    /// <summary>
    /// A Wang corner set of two terrains (PixelLab tileset, 16 tiles). The map builder paints it on a second tilemap,
    /// half a cell off the grid (dual grid): every display tile sits on a corner of four map cells and shows their
    /// terrains, so the borders between terrains look soft while the map cells keep their plain tiles for the game.
    /// </summary>
    [Serializable]
    public class WangSet {
        [Tooltip("Terrain symbol of the corners named 'lower' in the set's metadata (Art/PixelLab/<Set>/tiles.txt).")]
        public string lower = ",";
        [Tooltip("Terrain symbol of the corners named 'upper'.")]
        public string upper = ".";
        [Tooltip("Sprite sheet sliced into wang_0 to wang_15. The number is the corner mask: NW 8, NE 4, SW 2, SE 1, a set bit means upper.")]
        public Texture2D sheet;
        [Tooltip("Filled by the map builder from the sheet, index = corner mask. Swap a tile here to change its look.")]
        public TileBase[] tiles = new TileBase[16];

        public bool Has(char symbol) {
            return Is(lower, symbol) || Is(upper, symbol);
        }

        public bool IsUpper(char symbol) {
            return Is(upper, symbol);
        }

        private static bool Is(string terrain, char symbol) {
            return !string.IsNullOrEmpty(terrain) && terrain[0] == symbol;
        }
    }

    public List<Entry> entries = new List<Entry>();
    [Tooltip("Corner sets for soft borders between terrains. Leave empty for plain tiles only.")]
    public List<WangSet> wangSets = new List<WangSet>();

    public Entry Find(char symbol) {
        foreach (Entry entry in entries) {
            if (!string.IsNullOrEmpty(entry.symbol) && entry.symbol[0] == symbol) {
                return entry;
            }
        }
        return null;
    }

    /// <summary>The first set that knows this terrain, or null.</summary>
    public WangSet SetWith(char symbol) {
        foreach (WangSet set in wangSets) {
            if (set.Has(symbol)) return set;
        }
        return null;
    }

    /// <summary>The set of exactly these two terrains, or null.</summary>
    public WangSet SetOf(char a, char b) {
        foreach (WangSet set in wangSets) {
            if (set.Has(a) && set.Has(b) && set.IsUpper(a) != set.IsUpper(b)) return set;
        }
        return null;
    }

    private void OnValidate() {
        var seen = new HashSet<char>();
        foreach (Entry entry in entries) {
            if (string.IsNullOrEmpty(entry.symbol) || entry.symbol.Length != 1) {
                Debug.LogError(name + ": every symbol is exactly one character, found '" + entry.symbol + "'.", this);
                continue;
            }
            if (!seen.Add(entry.symbol[0])) {
                Debug.LogError(name + ": symbol '" + entry.symbol + "' is used twice.", this);
            }
            if (entry.kind == MapSymbolKind.Spawn && entry.prefab == null) {
                Debug.LogError(name + ": spawn '" + entry.symbol + "' has no prefab.", this);
            }
        }
    }
}
