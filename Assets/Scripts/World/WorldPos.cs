using System;

using UnityEngine;

/// <summary>
/// A tile of the world (plan "TombTrail Kartensystem", step 2). x grows to the east, y to the south, as in the
/// text maps. Values may be negative. The place in Unity is fixed and does not depend on the size of any map:
/// the figure standing on (x, y) stands on the Unity position (x, -y). Which tilemap cell lies under it is up to
/// the grid (<see cref="TilemapWorldAdapter"/>), so no code adds the half cell of today's scenes by hand.
/// </summary>
[Serializable]
public struct WorldPos : IEquatable<WorldPos> {
    public int x;
    public int y;

    public WorldPos(int x, int y) {
        this.x = x;
        this.y = y;
    }

    /// <summary>The chunk this tile belongs to.</summary>
    public ChunkCoord Chunk => ChunkCoord.Of(this);

    /// <summary>The place inside its chunk, each axis 0 to <see cref="ChunkCoord.Size"/> - 1.</summary>
    public Vector2Int Local => ChunkCoord.LocalOf(this);

    /// <summary>The Unity position of a figure on this tile: (x, -y).</summary>
    public Vector3Int ToUnity() {
        return new Vector3Int(x, -y, 0);
    }

    /// <summary>The tile under a Unity position (rounded to the nearest whole unit).</summary>
    public static WorldPos FromUnity(Vector3 position) {
        return new WorldPos(Mathf.RoundToInt(position.x), -Mathf.RoundToInt(position.y));
    }

    /// <summary>Steps between two tiles without diagonals (Manhattan distance).</summary>
    public static int Distance(WorldPos a, WorldPos b) {
        return Math.Abs(a.x - b.x) + Math.Abs(a.y - b.y);
    }

    public static WorldPos operator +(WorldPos a, Vector2Int step) {
        return new WorldPos(a.x + step.x, a.y + step.y);
    }

    public static bool operator ==(WorldPos a, WorldPos b) {
        return a.x == b.x && a.y == b.y;
    }

    public static bool operator !=(WorldPos a, WorldPos b) {
        return !( a == b );
    }

    // The game still passes tiles around as Vector2Int (GetXY, the tile methods of the GameController): same numbers.
    public static implicit operator Vector2Int(WorldPos p) {
        return new Vector2Int(p.x, p.y);
    }

    public static implicit operator WorldPos(Vector2Int v) {
        return new WorldPos(v.x, v.y);
    }

    public bool Equals(WorldPos other) {
        return x == other.x && y == other.y;
    }

    public override bool Equals(object obj) {
        return obj is WorldPos other && Equals(other);
    }

    public override int GetHashCode() {
        return unchecked(x * 73856093 ^ y * 19349663);
    }

    public override string ToString() {
        return "(" + x + "," + y + ")";
    }
}
