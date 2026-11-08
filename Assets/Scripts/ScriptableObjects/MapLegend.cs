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
        [Tooltip("Player start, spawns and notes stand on this terrain symbol.")]
        public string ground = ".";
    }

    public List<Entry> entries = new List<Entry>();

    public Entry Find(char symbol) {
        foreach (Entry entry in entries) {
            if (!string.IsNullOrEmpty(entry.symbol) && entry.symbol[0] == symbol) {
                return entry;
            }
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
