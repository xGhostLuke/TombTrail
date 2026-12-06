#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using Scripts;

using UnityEditor;

using UnityEngine;
using UnityEngine.Tilemaps;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan step 8: Wang sets on the dual grid of OpenWorld (scenario OW8). Display cell (i, j) of TerrainView sits on the
// corner between the Floor cells i-1 and i, j-1 and j. Its tile is expected from the text map with a second,
// independent reading of the rule.
public partial class AgentPlaytest {
    private static readonly Dictionary<char, char> OwViewTerrain = new Dictionary<char, char> {
        { '.', '.' }, { ',', ',' }, { '_', '_' }, { '~', '~' }, { '#', '#' }, { 'T', '.' }, { '=', ',' },
        { 'P', ',' }, { 'D', ',' }, { 'V', ',' }, { 'W', ',' }, { 'M', ',' }, { 'K', ',' }, { 'b', '.' }, { 'B', '.' }, { 'R', '.' }, { 's', '_' },
        { '>', '_' }, { '<', '_' }, { '@', '_' }, { 'c', '_' }, { 'G', '_' }, // stairs and dungeon symbols (plan scenes and dungeons, step 4)
    };

    // Sheet, lower, upper. Grass is in two sets; a corner of grass alone takes the first.
    private static readonly string[][] OwSets = { new[] { "GrassPath", ",", "." }, new[] { "WaterGrass", "~", "." }, new[] { "CaveRock", "_", "#" } };

    private static string ExpectedCorner(string[] rows, int i, int j) {
        int h = rows.Length, w = rows[0].Length;
        Func<int, int, char> at = (col, y) => OwViewTerrain[rows[h - 1 - Mathf.Clamp(y, 0, h - 1)][Mathf.Clamp(col, 0, w - 1)]];
        char[] c = { at(i - 1, j), at(i, j), at(i - 1, j - 1), at(i, j - 1) };
        var kinds = c.Distinct().ToArray();
        if (kinds.Length > 2) return "";
        foreach (var set in OwSets) {
            char lower = set[1][0], upper = set[2][0];
            if (!kinds.All(k => k == lower || k == upper)) continue;
            int mask = (c[0] == upper ? 8 : 0) | (c[1] == upper ? 4 : 0) | (c[2] == upper ? 2 : 0) | (c[3] == upper ? 1 : 0);
            return set[0] + "/wang_" + mask;
        }
        return "";
    }

    private static string TileId(TileBase tile) {
        if (tile == null) return "";
        string path = AssetDatabase.GetAssetPath(tile);
        return System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path)) + "/" + tile.name;
    }

    private IEnumerator OW8Wang() {
        yield return Frames(2);
        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var walls = GameObject.FindGameObjectWithTag("Walls").GetComponent<Tilemap>();
        var grid = floor.transform.parent;
        var viewGo = grid.Find("TerrainView");
        var aboveGo = grid.Find("ObstacleView");
        Check("TerrainView und ObstacleView vorhanden", viewGo != null && aboveGo != null);
        if (viewGo == null || aboveGo == null) yield break;
        var view = viewGo.GetComponent<Tilemap>();
        var above = aboveGo.GetComponent<Tilemap>();
        Check("TerrainView um eine halbe Zelle versetzt", viewGo.localPosition == new Vector3(-0.5f, -0.5f, 0f) && aboveGo.localPosition == Vector3.zero, viewGo.localPosition.ToString());
        Check("Tags Walls und FloorTilemap je einmal", GameObject.FindGameObjectsWithTag("Walls").Length == 1 && GameObject.FindGameObjectsWithTag("FloorTilemap").Length == 1);
        var wr = walls.GetComponent<TilemapRenderer>();
        var vr = viewGo.GetComponent<TilemapRenderer>();
        Check("Reihenfolge Obstacles < TerrainView < ObstacleView auf der Ebene Obstacles", vr.sortingLayerID == wr.sortingLayerID
            && vr.sortingOrder == wr.sortingOrder + 1 && aboveGo.GetComponent<TilemapRenderer>().sortingOrder == wr.sortingOrder + 2, vr.sortingLayerName + " " + vr.sortingOrder);

        var rows = OwRows();
        int h = rows.Length, w = rows[0].Length;
        var legend = Asset<MapLegend>("Assets/Maps/OpenWorld.asset");
        // Cells are those of the baked scene (text (c, r) in cell (c, h - 1 - r)) shifted by delta: since plan Kartensystem step 4
        // OpenWorld is built at runtime and its text tile (0, 0) is world tile (0, 0), cell (-1, 0).
        var delta = floor.WorldToCell(GC.TileToWorldCoordinate(Old(1, 0).x, Old(1, 0).y)) - new Vector3Int(0, h - 1, 0);

        // Logic unchanged: every cell holds the plain tiles of its symbol, in white.
        int logicWrong = 0;
        string logicFirst = "";
        for (int r = 0; r < h; r++) {
            for (int c = 0; c < w; c++) {
                var entry = legend.Find(rows[r][c]);
                var terrain = entry.kind == MapSymbolKind.Terrain ? entry : legend.Find(entry.ground[0]);
                var cell = new Vector3Int(c, h - 1 - r, 0) + delta;
                bool ok = floor.GetTile(cell) == terrain.floor && walls.GetTile(cell) == terrain.obstacle
                    && (terrain.floor == null || floor.GetColor(cell) == Color.white) && (terrain.obstacle == null || walls.GetColor(cell) == Color.white);
                if (!ok) {
                    logicWrong++;
                    if (logicFirst == "") logicFirst = "(" + (c + 1) + "," + r + ") '" + rows[r][c] + "'";
                }
            }
        }
        Check("Logik: Floor und Obstacles je Zelle die Kacheln der Legende (4000 Zellen)", logicWrong == 0, "falsch=" + logicWrong + " " + logicFirst);
        Check("Logik-Bounds 80x50 ab der Zelle des Textfelds (0,49)", walls.cellBounds == new BoundsInt(delta.x, delta.y, 0, 80, 50, 1), walls.cellBounds.ToString());

        // Every corner as expected.
        int wrong = 0, transitions = 0, empty = 0;
        string wrongFirst = "";
        for (int i = 0; i <= w; i++) {
            for (int j = 0; j <= h; j++) {
                string expected = ExpectedCorner(rows, i, j), actual = TileId(view.GetTile(new Vector3Int(i, j, 0) + delta));
                if (expected == "") empty++;
                else if (!expected.EndsWith("/wang_0") && !expected.EndsWith("/wang_15")) transitions++;
                if (expected != actual) {
                    wrong++;
                    if (wrongFirst == "") wrongFirst = "(" + i + "," + j + ") erwartet '" + expected + "' ist '" + actual + "'";
                }
            }
        }
        Check("Alle " + ((w + 1) * (h + 1)) + " Ecken wie erwartet", wrong == 0, "falsch=" + wrong + " " + wrongFirst);
        Debug.Log("[PLAYTEST] WANG " + transitions + " Übergangskacheln, " + empty + " leere Ecken (dort Vollkacheln der Zellen)");
        // 367 since plan "Szenenwechsel und Dungeons" step 4: the stairs (>) open one cave-floor cell in the east rock wall.
        Check("367 Übergänge, 290 leere Ecken", transitions == 367 && empty == 290, transitions + " / " + empty);

        // Known corners (display cell).
        var known = new[] {
            new[] { "Weg: Gras im Norden, Weg im Süden (10,30)", "GrassPath/wang_12" },
            new[] { "Weg: Innenecke, Gras nur im Nordwesten (17,30)", "GrassPath/wang_8" },
            new[] { "Ufer: Gras im Norden, Wasser im Süden (43,11)", "WaterGrass/wang_12" },
            new[] { "Ufer: Gras nur im Nordwesten (40,8)", "WaterGrass/wang_8" },
            new[] { "Höhlenwand: Fels im Norden, Boden im Süden (61,25)", "CaveRock/wang_12" },
            new[] { "Höhlenwand: Fels im Süden (61,24)", "CaveRock/wang_3" },
            new[] { "Wiese: nur Gras (5,5)", "GrassPath/wang_15" },
            new[] { "Höhleneingang, Weg, Boden, Gras, Fels (60,24): leer", "" },
            new[] { "Gras, Wasser, Fels (60,10): leer", "" },
            new[] { "Gras und Fels ohne Set (1,1): leer", "" },
        };
        foreach (var k in known) {
            var m = Regex.Match(k[0], @"\((\d+),(\d+)\)");
            var cell = new Vector3Int(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), 0) + delta;
            string actual = TileId(view.GetTile(cell));
            Check("Ecke " + k[0] + (k[1] == "" ? "" : ": " + k[1]), actual == k[1], "ist '" + actual + "'");
        }
        // Under the empty corner (60,24) the four cells keep their plain tiles: path, cave floor, grass, rock.
        Check("Unter der leeren Ecke (60,24) die Vollkacheln Weg, Höhlenboden, Gras, Fels",
            floor.GetTile(new Vector3Int(59, 24, 0) + delta) == legend.Find(',').floor && floor.GetTile(new Vector3Int(60, 24, 0) + delta) == legend.Find('_').floor
            && floor.GetTile(new Vector3Int(59, 23, 0) + delta) == legend.Find('.').floor && walls.GetTile(new Vector3Int(60, 23, 0) + delta) == legend.Find('#').obstacle);

        // Overlay: trees and house walls again on top, nothing else.
        int overlayWrong = 0;
        for (int r = 0; r < h; r++) {
            for (int c = 0; c < w; c++) {
                char s = rows[r][c];
                TileBase expected = s == 'T' || s == '=' ? legend.Find(s).obstacle : null;
                if (above.GetTile(new Vector3Int(c, h - 1 - r, 0) + delta) != expected) overlayWrong++;
            }
        }
        Check("ObstacleView: genau die Bäume und Hauswände", overlayWrong == 0, "falsch=" + overlayWrong);

        // Pictures in play (with fog): on the shore and in the cave.
        TeleportPlayerWithCamera(Old(39, 41));
        yield return Frames(2);
        SnapSized("openworld_shore.png", 1920, 1080);
        TeleportPlayerWithCamera(Old(63, 22));
        yield return Frames(2);
        SnapSized("openworld_cavewall.png", 1920, 1080);
    }
}
#endif
