using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using UnityEditor;

using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Editor part of the soft borders between terrains (dual grid): creates the 16 Tile assets of every Wang set of a
/// legend from its sprite sheet. The corner rule and the painting are runtime code since plan "TombTrail Kartensystem"
/// step 4 (<see cref="WangCorners"/>, <see cref="WorldPainter"/>), shared by the MapBuilder and the WorldBuilder.
/// </summary>
public static class WangDualGrid {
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
}
