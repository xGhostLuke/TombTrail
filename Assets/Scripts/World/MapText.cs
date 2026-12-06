using System;
using System.Linq;

using Scripts;

/// <summary>
/// The text maps of the game (plan "TombTrail Kartensystem", step 4): one character per tile, row 0 is the north edge,
/// lines starting with // are comments, all rows equally long. Shared by the runtime build (<see cref="WorldBuilder"/>)
/// and the editor tool (MapBuilder), so both read a map the same way.
/// </summary>
public static class MapText {
    public const string CommentPrefix = "//";

    /// <summary>
    /// Rows of the map without comments and blank lines. All rows must be equally long.
    /// </summary>
    public static string[] ParseRows(string text) {
        string[] rows = text.Replace("\r", "").Split('\n')
            .Select(line => line.TrimEnd())
            .Where(line => line.Length > 0 && !line.StartsWith(CommentPrefix))
            .ToArray();
        if (rows.Length == 0) throw new InvalidOperationException("The map text has no rows.");
        for (int i = 0; i < rows.Length; i++) {
            if (rows[i].Length != rows[0].Length) {
                throw new InvalidOperationException("Row " + i + " has " + rows[i].Length + " columns, row 0 has " + rows[0].Length + ".");
            }
        }
        return rows;
    }

    /// <summary>
    /// The terrain a symbol stands on: a terrain symbol itself, the ground of a player start, spawn or note.
    /// </summary>
    public static MapLegend.Entry TerrainOf(MapLegend legend, MapLegend.Entry entry) {
        if (entry.kind == MapSymbolKind.Terrain) return entry;
        MapLegend.Entry ground = string.IsNullOrEmpty(entry.ground) ? null : legend.Find(entry.ground[0]);
        if (ground == null || ground.kind != MapSymbolKind.Terrain) {
            throw new InvalidOperationException("Symbol '" + entry.symbol + "' stands on '" + entry.ground + "', which is no terrain of the legend.");
        }
        return ground;
    }
}
