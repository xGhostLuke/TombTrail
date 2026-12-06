using UnityEngine.Tilemaps;

/// <summary>
/// The corner rule of the Wang sets (dual grid), runtime part (plan "TombTrail Kartensystem", step 4; moved out of the
/// editor's WangDualGrid). A display tile sits on the corner of four map cells and comes from the Wang set of their
/// terrains (corner mask NW 8, NE 4, SW 2, SE 1, a set bit means the set's upper terrain). A corner whose terrains no
/// single set covers (three terrains, or two without a set) stays empty, so the plain tiles show through there.
/// </summary>
public static class WangCorners {
    public const char NoTerrain = '\0';

    public enum Corner { Full, Transition, Fallback }

    public class Stats {
        public int full, transitions, fallbacks;

        public override string ToString() {
            return transitions + " transition tiles, " + full + " full tiles, " + fallbacks + " plain corners";
        }
    }

    /// <summary>
    /// The terrain a cell shows on the terrain view: its own when a set knows it, otherwise its ground (tree on grass),
    /// otherwise none.
    /// </summary>
    public static char ViewTerrain(MapLegend legend, MapLegend.Entry terrain) {
        char own = terrain.symbol[0];
        if (legend.SetWith(own) != null) return own;
        if (!string.IsNullOrEmpty(terrain.ground) && legend.SetWith(terrain.ground[0]) != null) return terrain.ground[0];
        return NoTerrain;
    }

    /// <summary>
    /// The display tile for the corner between four cells, or null when the plain tiles show through.
    /// </summary>
    public static TileBase Choose(MapLegend legend, char nw, char ne, char sw, char se, out Corner kind) {
        kind = Corner.Fallback;
        if (nw == NoTerrain || ne == NoTerrain || sw == NoTerrain || se == NoTerrain) return null;
        if (nw == ne && nw == sw && nw == se) {
            MapLegend.WangSet full = legend.SetWith(nw);
            if (full == null) return null;
            kind = Corner.Full;
            return full.tiles[full.IsUpper(nw) ? 15 : 0];
        }
        // Exactly two terrains, or more (then no set has them all).
        char a = nw, b = NoTerrain;
        foreach (char c in new[] { ne, sw, se }) {
            if (c == a || c == b) continue;
            if (b == NoTerrain) b = c;
            else return null;
        }
        MapLegend.WangSet set = legend.SetOf(a, b);
        if (set == null) return null;
        int mask = ( set.IsUpper(nw) ? 8 : 0 ) | ( set.IsUpper(ne) ? 4 : 0 ) | ( set.IsUpper(sw) ? 2 : 0 ) | ( set.IsUpper(se) ? 1 : 0 );
        kind = Corner.Transition;
        return set.tiles[mask];
    }
}
