using System.Collections.Generic;

using Scripts;

using UnityEngine;

/// <summary>
/// The tiles of a chunk. A place without a tile (outside the map, or not filled yet) is null.
/// Later steps add the terrain symbols, the enemy register and the chunk state here.
/// </summary>
public sealed class WorldChunk {
    private readonly Tiles[] tiles = new Tiles[ChunkCoord.Size * ChunkCoord.Size];

    public WorldChunk(ChunkCoord coord) {
        Coord = coord;
    }

    public ChunkCoord Coord { get; }

    /// <summary>Number of places that have a tile.</summary>
    public int TileCount { get; private set; }

    public Tiles Get(Vector2Int local) {
        return tiles[local.y * ChunkCoord.Size + local.x];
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
/// in a chunk that is not loaded) counts as an obstacle. For now it is filled from the tilemaps of the scene
/// (<see cref="TilemapWorldAdapter"/>); the runtime build from text maps (step 4) fills it chunk by chunk.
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
