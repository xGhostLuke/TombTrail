using System;
using System.Collections.Generic;

using Scripts;

using UnityEngine;

/// <summary>
/// The tiles of a chunk, their terrain symbols and the register of the enemies standing in it. A place without a tile
/// (outside the map, or not filled yet) is null. Later steps add the chunk state here.
/// </summary>
public sealed class WorldChunk {
    private readonly Tiles[] tiles = new Tiles[ChunkCoord.Size * ChunkCoord.Size];
    // Terrain symbol of the legend per tile (runtime build from text, step 4); '\0' where unknown (tilemap adapter).
    private readonly char[] symbols = new char[ChunkCoord.Size * ChunkCoord.Size];
    private readonly List<EnemyController> enemies = new List<EnemyController>();

    public WorldChunk(ChunkCoord coord) {
        Coord = coord;
    }

    public ChunkCoord Coord { get; }

    /// <summary>
    /// The living enemies whose tile lies in this chunk, in the order they came in. Only <see cref="WorldMap"/> changes it
    /// (<see cref="WorldMap.PlaceEnemy"/>, <see cref="WorldMap.RemoveEnemy"/>).
    /// </summary>
    public IReadOnlyList<EnemyController> Enemies => enemies;

    internal void AddEnemy(EnemyController enemy) {
        enemies.Add(enemy);
    }

    internal void RemoveEnemy(EnemyController enemy) {
        enemies.Remove(enemy);
    }

    /// <summary>Number of places that have a tile.</summary>
    public int TileCount { get; private set; }

    public Tiles Get(Vector2Int local) {
        return tiles[local.y * ChunkCoord.Size + local.x];
    }

    /// <summary>The terrain symbol of the text map at this place, or '\0' if the chunk came from a tilemap.</summary>
    public char GetSymbol(Vector2Int local) {
        return symbols[local.y * ChunkCoord.Size + local.x];
    }

    public void SetSymbol(Vector2Int local, char symbol) {
        symbols[local.y * ChunkCoord.Size + local.x] = symbol;
    }

    public void Set(Vector2Int local, Tiles tile) {
        int i = local.y * ChunkCoord.Size + local.x;
        if (tiles[i] == null && tile != null) TileCount++;
        else if (tiles[i] != null && tile == null) TileCount--;
        tiles[i] = tile;
    }
}

/// <summary>
/// The world of a scene as tiles in chunks (plan "TombTrail Kartensystem", step 2). No MonoBehaviour: the
/// GameController owns it. All coordinates are <see cref="WorldPos"/>. A tile that does not exist (outside the map,
/// in a chunk that is not loaded) counts as an obstacle. Filled by the runtime build from text maps
/// (<see cref="WorldBuilder"/>, step 4) or, in scenes built in the editor, from their tilemaps (<see cref="TilemapWorldAdapter"/>).
/// </summary>
public sealed class WorldMap {
    private readonly Dictionary<ChunkCoord, WorldChunk> chunks = new Dictionary<ChunkCoord, WorldChunk>();
    // Most lookups stay in the chunk of the previous one (fog, A*): saves the dictionary.
    private WorldChunk lastChunk;
    private bool hasBounds;

    /// <summary>The smallest rectangle around every tile. xMin/yMin is the north-west tile.</summary>
    public RectInt Bounds { get; private set; }

    public int ChunkCount => chunks.Count;

    public IEnumerable<WorldChunk> Chunks => chunks.Values;

    /// <summary>The chunk, or null if it holds no tile.</summary>
    public WorldChunk GetChunk(ChunkCoord coord) {
        if (lastChunk != null && lastChunk.Coord == coord) {
            return lastChunk;
        }
        if (chunks.TryGetValue(coord, out WorldChunk chunk)) {
            lastChunk = chunk;
            return chunk;
        }
        return null;
    }

    /// <summary>
    /// Fills <paramref name="into"/> (cleared first) with the existing chunks of the square of
    /// (2·<paramref name="radius"/> + 1)² chunks around <paramref name="center"/>, row by row from the north-west.
    /// Chunks without a tile are left out.
    /// </summary>
    public void ChunksAround(ChunkCoord center, int radius, List<WorldChunk> into) {
        into.Clear();
        for (int cy = center.y - radius; cy <= center.y + radius; cy++) {
            for (int cx = center.x - radius; cx <= center.x + radius; cx++) {
                if (chunks.TryGetValue(new ChunkCoord(cx, cy), out WorldChunk chunk)) {
                    into.Add(chunk);
                }
            }
        }
    }

    /// <summary>True if the tile exists.</summary>
    public bool Contains(WorldPos p) {
        return GetTile(p) != null;
    }

    /// <summary>The tile, or null if it does not exist.</summary>
    public Tiles GetTile(WorldPos p) {
        WorldChunk chunk = GetChunk(p.Chunk);
        return chunk?.Get(p.Local);
    }

    /// <summary>What stands on the tile; <see cref="TileValue.Obstacle"/> where there is no tile.</summary>
    public TileValue GetValue(WorldPos p) {
        Tiles tile = GetTile(p);
        return tile != null ? tile.GetTileValue() : TileValue.Obstacle;
    }

    /// <summary>Sets what stands on the tile. Does nothing where there is no tile.</summary>
    public void SetValue(WorldPos p, TileValue value) {
        GetTile(p)?.SetTileValue(value);
    }

    /// <summary>True if the tile exists and nothing stands on it.</summary>
    public bool IsWalkable(WorldPos p) {
        return GetValue(p) == TileValue.Empty;
    }

    /// <summary>The terrain symbol of the tile (runtime build from text), or '\0' where there is none.</summary>
    public char GetSymbol(WorldPos p) {
        WorldChunk chunk = GetChunk(p.Chunk);
        return chunk != null ? chunk.GetSymbol(p.Local) : '\0';
    }

    /// <summary>Puts a tile with its terrain symbol into the world (runtime build from text).</summary>
    public void SetTile(WorldPos p, Tiles tile, char symbol) {
        SetTile(p, tile);
        GetChunk(p.Chunk).SetSymbol(p.Local, symbol);
    }

    /// <summary>Puts a tile into the world; creates its chunk if needed and widens <see cref="Bounds"/>.</summary>
    public void SetTile(WorldPos p, Tiles tile) {
        ChunkCoord coord = p.Chunk;
        WorldChunk chunk = GetChunk(coord);
        if (chunk == null) {
            chunk = new WorldChunk(coord);
            chunks[coord] = chunk;
            lastChunk = chunk;
        }
        chunk.Set(p.Local, tile);
        if (tile != null) {
            Grow(p);
        }
    }

    // ---- enemy register (step 3b): every living enemy stands in the register of the chunk of its tile ----

    private sealed class EnemyEntry {
        public WorldChunk chunk;
        public int order; // place in the turn order: the order of registration, kept for good
    }

    private readonly Dictionary<EnemyController, EnemyEntry> enemyEntries = new Dictionary<EnemyController, EnemyEntry>();
    private int nextEnemyOrder;
    private int[] sortKeys = new int[0];
    private EnemyController[] sortItems = new EnemyController[0];

    /// <summary>Number of enemies in all registers.</summary>
    public int EnemyCount => enemyEntries.Count;

    /// <summary>
    /// Puts the enemy into the register of the chunk of <paramref name="p"/>: a new one at the end of the turn order, a
    /// registered one moves over if its chunk changed (its place in the turn order stays).
    /// </summary>
    /// <returns>False if there is no chunk at <paramref name="p"/>; then nothing changes</returns>
    public bool PlaceEnemy(EnemyController enemy, WorldPos p) {
        WorldChunk chunk = GetChunk(p.Chunk);
        if (chunk == null) {
            return false;
        }
        if (enemyEntries.TryGetValue(enemy, out EnemyEntry entry)) {
            if (entry.chunk == chunk) {
                return true;
            }
            entry.chunk.RemoveEnemy(enemy);
        } else {
            entry = new EnemyEntry { order = nextEnemyOrder++ };
            enemyEntries[enemy] = entry;
        }
        entry.chunk = chunk;
        chunk.AddEnemy(enemy);
        return true;
    }

    /// <summary>Takes the enemy out of its register (death). Does nothing for an enemy that is not registered.</summary>
    public void RemoveEnemy(EnemyController enemy) {
        if (enemyEntries.TryGetValue(enemy, out EnemyEntry entry)) {
            entry.chunk.RemoveEnemy(enemy);
            enemyEntries.Remove(enemy);
        }
    }

    /// <summary>The chunk whose register holds the enemy, or null.</summary>
    public WorldChunk ChunkOfEnemy(EnemyController enemy) {
        return enemyEntries.TryGetValue(enemy, out EnemyEntry entry) ? entry.chunk : null;
    }

    /// <summary>
    /// Fills <paramref name="into"/> (cleared first) with the enemies of the given chunks in turn order: the order of
    /// registration, the same whichever chunk an enemy stands in.
    /// </summary>
    public void CollectEnemies(IEnumerable<WorldChunk> from, List<EnemyController> into) {
        into.Clear();
        foreach (WorldChunk chunk in from) {
            into.AddRange(chunk.Enemies);
        }
        // Sorted by the int keys (one lookup per enemy, not two per comparison): 282 enemies on 320x320 every round.
        int n = into.Count;
        if (sortKeys.Length < n) {
            sortKeys = new int[n * 2];
            sortItems = new EnemyController[n * 2];
        }
        for (int i = 0; i < n; i++) {
            sortItems[i] = into[i];
            sortKeys[i] = enemyEntries[into[i]].order;
        }
        Array.Sort(sortKeys, sortItems, 0, n);
        for (int i = 0; i < n; i++) {
            into[i] = sortItems[i];
        }
        Array.Clear(sortItems, 0, n);
    }

    private void Grow(WorldPos p) {
        if (!hasBounds) {
            hasBounds = true;
            Bounds = new RectInt(p.x, p.y, 1, 1);
            return;
        }
        RectInt b = Bounds;
        int xMin = Mathf.Min(b.xMin, p.x), yMin = Mathf.Min(b.yMin, p.y);
        int xMax = Mathf.Max(b.xMax, p.x + 1), yMax = Mathf.Max(b.yMax, p.y + 1);
        Bounds = new RectInt(xMin, yMin, xMax - xMin, yMax - yMin);
    }
}
