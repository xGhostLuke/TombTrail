using System;

using UnityEngine;

/// <summary>
/// A chunk of <see cref="Size"/> x <see cref="Size"/> tiles (plan "TombTrail Kartensystem": 32). Chunk (cx, cy) holds the
/// tiles x = 32·cx to 32·cx + 31 and y = 32·cy to 32·cy + 31. The division rounds down, also for negative tiles:
/// tile -1 lies in chunk -1 at local 31, not in chunk 0.
/// </summary>
[Serializable]
public struct ChunkCoord : IEquatable<ChunkCoord> {
    public const int Size = 1 << Shift;
    // Size is a power of two: ">> Shift" divides rounding down (also for negative tiles), "& (Size - 1)" is the rest.
    private const int Shift = 5;

    public int x;
    public int y;

    public ChunkCoord(int x, int y) {
        this.x = x;
        this.y = y;
    }

    /// <summary>The chunk of a tile.</summary>
    public static ChunkCoord Of(WorldPos p) {
        return new ChunkCoord(FloorDiv(p.x), FloorDiv(p.y));
    }

    /// <summary>The place of a tile inside its chunk, each axis 0 to Size - 1.</summary>
    public static Vector2Int LocalOf(WorldPos p) {
        return new Vector2Int(p.x & ( Size - 1 ), p.y & ( Size - 1 ));
    }

    /// <summary>The north-west tile of this chunk (local 0, 0).</summary>
    public WorldPos Origin => new WorldPos(x * Size, y * Size);

    /// <summary>The tile at a local place of this chunk.</summary>
    public WorldPos ToWorld(int localX, int localY) {
        return new WorldPos(x * Size + localX, y * Size + localY);
    }

    /// <summary>Division by <see cref="Size"/> rounded towards minus infinity (C# "/" rounds towards zero).</summary>
    public static int FloorDiv(int value) {
        return value >> Shift;
    }

    public static bool operator ==(ChunkCoord a, ChunkCoord b) {
        return a.x == b.x && a.y == b.y;
    }

    public static bool operator !=(ChunkCoord a, ChunkCoord b) {
        return !( a == b );
    }

    public bool Equals(ChunkCoord other) {
        return x == other.x && y == other.y;
    }

    public override bool Equals(object obj) {
        return obj is ChunkCoord other && Equals(other);
    }

    public override int GetHashCode() {
        return unchecked(x * 73856093 ^ y * 19349663);
    }

    public override string ToString() {
        return "[" + x + "," + y + "]";
    }
}
