using System;
using System.Collections.Generic;

using UnityEngine;

/// <summary>
/// The overworld as data (plan "TombTrail Kartensystem", step 4): levels, each with a legend, a fill terrain and regions.
/// A region is one text map placed at a whole chunk. The <see cref="WorldBuilder"/> builds a level at runtime.
/// </summary>
[CreateAssetMenu(fileName = "WorldDefinition", menuName = "TombTrail/World Definition")]
public class WorldDefinition : ScriptableObject {
    [Serializable]
    public class Region {
        public string name = "Region";
        [Tooltip("Text map of the region: row 0 is the north edge, // starts a comment, all rows equally long.")]
        public TextAsset map;
        [Tooltip("Chunk of the north-west tile of the text. The region's tile (col, row) is the world tile 32 * origin + (col, row).")]
        public Vector2Int chunkOrigin;

        /// <summary>World tile of the text's north-west corner.</summary>
        public WorldPos Origin => new ChunkCoord(chunkOrigin.x, chunkOrigin.y).Origin;

        /// <summary>World tile of the text tile (col, row).</summary>
        public WorldPos TextToWorld(int col, int row) {
            WorldPos o = Origin;
            return new WorldPos(o.x + col, o.y + row);
        }
    }

    [Serializable]
    public class Level {
        public string name = "Level";
        public MapLegend legend;
        [Tooltip("Terrain symbol for whole chunks that no region covers, inside the rectangle around all regions. Empty: none.")]
        public string fill = "#";
        public List<Region> regions = new List<Region>();

        public Region FindRegion(string regionName) {
            return regions.Find(r => r.name == regionName);
        }
    }

    public List<Level> levels = new List<Level>();

    /// <summary>The level of this name; an empty name means the first level. Null if there is none.</summary>
    public Level FindLevel(string levelName) {
        if (string.IsNullOrEmpty(levelName)) return levels.Count > 0 ? levels[0] : null;
        return levels.Find(l => l.name == levelName);
    }

    private void OnValidate() {
        var names = new HashSet<string>();
        foreach (Level level in levels) {
            if (!names.Add(level.name)) Debug.LogError(name + ": level '" + level.name + "' is used twice.", this);
            if (level.legend == null) Debug.LogError(name + ": level '" + level.name + "' has no legend.", this);
            var regionNames = new HashSet<string>();
            foreach (Region region in level.regions) {
                if (!regionNames.Add(region.name)) Debug.LogError(name + ": region '" + region.name + "' is used twice in level '" + level.name + "'.", this);
                if (region.map == null) Debug.LogError(name + ": region '" + region.name + "' has no map text.", this);
            }
        }
    }
}
