using System;
using System.Collections.Generic;

using Scripts;

using UnityEngine;

/// <summary>
/// A level read from its text maps, before anything is painted (plan "TombTrail Kartensystem", step 4): the terrain symbol
/// of every world tile, chunk by chunk, and the things the text places (player start, spawns, notes). Shared by the
/// runtime build (<see cref="WorldBuilder"/>) and the editor tool (MapBuilder).
/// </summary>
public sealed class WorldLayout {
    /// <summary>One text map placed in the world: text tile (col, row) is the world tile origin + (col, row).</summary>
    public struct RegionText {
        public string name;
        public string[] rows;
        public WorldPos origin;
    }

    /// <summary>A player start, spawn or note of the text.</summary>
    public struct Placement {
        public MapLegend.Entry entry;
        public string region;
        public int col, row;
        public WorldPos tile;
    }

    private const int Size = ChunkCoord.Size;

    // Terrain symbol per tile of a chunk, index local y * Size + local x; NoTerrain where no tile is.
    private readonly Dictionary<ChunkCoord, char[]> chunks = new Dictionary<ChunkCoord, char[]>();
    private readonly Dictionary<char, MapLegend.Entry> entries = new Dictionary<char, MapLegend.Entry>();
    private readonly List<Placement> placements = new List<Placement>();
    private bool hasBounds;

    private WorldLayout(MapLegend legend) {
        Legend = legend;
    }

    public MapLegend Legend { get; }

    /// <summary>The smallest rectangle around every tile.</summary>
    public RectInt Bounds { get; private set; }

    /// <summary>Player start, spawns and notes in text order (region by region, row by row, west to east).</summary>
    public IReadOnlyList<Placement> Placements => placements;

    public int TileCount { get; private set; }

    /// <summary>Every chunk that holds a tile, north to south, west to east.</summary>
    public List<ChunkCoord> ChunkCoords() {
        var list = new List<ChunkCoord>(chunks.Keys);
        list.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        return list;
    }

    /// <summary>The terrain symbol of a tile, or <see cref="WangCorners.NoTerrain"/> where there is no tile.</summary>
    public char SymbolAt(WorldPos p) {
        return chunks.TryGetValue(p.Chunk, out char[] symbols) ? symbols[p.Local.y * Size + p.Local.x] : WangCorners.NoTerrain;
    }

    /// <summary>The legend entry of a symbol of this layout (cached lookup).</summary>
    public MapLegend.Entry Entry(char symbol) {
        if (!entries.TryGetValue(symbol, out MapLegend.Entry entry)) {
            entry = Legend.Find(symbol);
            entries[symbol] = entry;
        }
        return entry;
    }

    /// <summary>
    /// Reads the regions into one layout. Regions must not overlap; whole chunks inside the rectangle around all regions
    /// that no region touches get the fill terrain (none if <paramref name="fill"/> is NoTerrain). Every tile next to a
    /// place without a tile (the outer edge of the level) must be impassable: the game takes its bounds from it.
    /// </summary>
    public static WorldLayout Read(MapLegend legend, IList<RegionText> regions, char fill) {
        if (legend == null) throw new InvalidOperationException("The level has no legend.");
        if (regions.Count == 0) throw new InvalidOperationException("The level has no region.");
        var layout = new WorldLayout(legend);
        bool playerStart = false;
        Placement firstStart = default;

        foreach (RegionText region in regions) {
            for (int row = 0; row < region.rows.Length; row++) {
                string line = region.rows[row];
                for (int col = 0; col < line.Length; col++) {
                    char symbol = line[col];
                    MapLegend.Entry entry = layout.Entry(symbol);
                    if (entry == null) throw new InvalidOperationException(Where(region) + "Unknown symbol '" + symbol + "' in row " + row + ", column " + col + ".");
                    MapLegend.Entry terrain = MapText.TerrainOf(legend, entry);
                    var tile = new WorldPos(region.origin.x + col, region.origin.y + row);
                    if (layout.SymbolAt(tile) != WangCorners.NoTerrain) {
                        throw new InvalidOperationException(Where(region) + "Row " + row + ", column " + col + " lies on world tile " + tile + ", which another region holds already. Regions must not overlap.");
                    }
                    layout.Set(tile, terrain.symbol[0]);
                    if (entry.kind == MapSymbolKind.Terrain) continue;
                    var placement = new Placement { entry = entry, region = region.name, col = col, row = row, tile = tile };
                    if (entry.kind == MapSymbolKind.PlayerStart) {
                        if (playerStart) throw new InvalidOperationException("The map has two player starts, at " + Describe(firstStart) + " and " + Describe(placement) + ".");
                        playerStart = true;
                        firstStart = placement;
                    }
                    if (entry.kind == MapSymbolKind.Spawn && entry.prefab == null) throw new InvalidOperationException("Spawn '" + symbol + "' has no prefab.");
                    layout.placements.Add(placement);
                }
            }
        }

        if (fill != WangCorners.NoTerrain) layout.Fill(fill);

        // The outer edge, region by region in text order, so the first problem is the one a reader finds first.
        foreach (RegionText region in regions) {
            for (int row = 0; row < region.rows.Length; row++) {
                for (int col = 0; col < region.rows[row].Length; col++) {
                    var tile = new WorldPos(region.origin.x + col, region.origin.y + row);
                    if (!layout.IsEdge(tile)) continue;
                    if (layout.Entry(layout.SymbolAt(tile)).obstacle == null) {
                        throw new InvalidOperationException(Where(region) + "Row " + row + ", column " + col + " is passable. The map edge must be impassable all around, the game takes its bounds from it.");
                    }
                }
            }
        }
        if (!playerStart) throw new InvalidOperationException("The map has no player start.");
        return layout;
    }

    /// <summary>Fills a <see cref="WorldMap"/>: one tile per tile of the layout, obstacle or empty, with its terrain symbol.</summary>
    public WorldMap ToWorldMap() {
        var map = new WorldMap();
        foreach (ChunkCoord coord in ChunkCoords()) {
            char[] symbols = chunks[coord];
            for (int ly = 0; ly < Size; ly++) {
                for (int lx = 0; lx < Size; lx++) {
                    char symbol = symbols[ly * Size + lx];
                    if (symbol == WangCorners.NoTerrain) continue;
                    TileValue value = Entry(symbol).obstacle != null ? TileValue.Obstacle : TileValue.Empty;
                    map.SetTile(coord.ToWorld(lx, ly), new Tiles(value), symbol);
                }
            }
        }
        return map;
    }

    private void Set(WorldPos p, char symbol) {
        ChunkCoord coord = p.Chunk;
        if (!chunks.TryGetValue(coord, out char[] symbols)) {
            symbols = new char[Size * Size];
            chunks[coord] = symbols;
        }
        Vector2Int local = p.Local;
        symbols[local.y * Size + local.x] = symbol;
        TileCount++;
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

    private void Fill(char fill) {
        MapLegend.Entry entry = Entry(fill);
        if (entry == null || entry.kind != MapSymbolKind.Terrain) throw new InvalidOperationException("The fill symbol '" + fill + "' is no terrain of the legend.");
        ChunkCoord min = new WorldPos(Bounds.xMin, Bounds.yMin).Chunk;
        ChunkCoord max = new WorldPos(Bounds.xMax - 1, Bounds.yMax - 1).Chunk;
        for (int cy = min.y; cy <= max.y; cy++) {
            for (int cx = min.x; cx <= max.x; cx++) {
                var coord = new ChunkCoord(cx, cy);
                if (chunks.ContainsKey(coord)) continue;
                for (int ly = 0; ly < Size; ly++) {
                    for (int lx = 0; lx < Size; lx++) {
                        Set(coord.ToWorld(lx, ly), fill);
                    }
                }
            }
        }
    }

    private bool IsEdge(WorldPos p) {
        return SymbolAt(new WorldPos(p.x - 1, p.y)) == WangCorners.NoTerrain || SymbolAt(new WorldPos(p.x + 1, p.y)) == WangCorners.NoTerrain
            || SymbolAt(new WorldPos(p.x, p.y - 1)) == WangCorners.NoTerrain || SymbolAt(new WorldPos(p.x, p.y + 1)) == WangCorners.NoTerrain;
    }

    private static string Where(RegionText region) {
        return string.IsNullOrEmpty(region.name) ? "" : "Region " + region.name + ": ";
    }

    private static string Describe(Placement p) {
        return string.IsNullOrEmpty(p.region) ? "row " + p.row + ", column " + p.col : p.region + " row " + p.row + ", column " + p.col;
    }
}
