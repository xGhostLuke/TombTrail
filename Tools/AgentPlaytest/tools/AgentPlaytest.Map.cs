#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Map builder scenarios run on the throwaway scene from AgentSceneTool.BuildMapTestScene (prefix MB).
public partial class AgentPlaytest {
    public static void RunMap() {
        AgentSceneTool.BuildMapTestScene();
        Environment.SetEnvironmentVariable("AGENT_SCENE", AgentSceneTool.MapTestScenePath);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "MB");
        EditorSceneManager.OpenScene(AgentSceneTool.MapTestScenePath);
        EditorApplication.isPlaying = true;
    }

    private void AddMapSteps(Dictionary<string, Func<IEnumerator>> d) {
        // Only on the throwaway map scene (RunMap sets AGENT_SCENE); against Level1 these checks mean nothing.
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AGENT_SCENE"))) return;
        d["MB0 Karte"] = M0Map;
        d["MB1 Raster und Figuren"] = MB1Grid;
        d["MB2 Bewegung am Hindernis"] = MB2Move;
        d["MB3 Nebel"] = MB3Fog;
    }

    private static string[] TestRows() {
        return AgentSceneTool.MapTestText.Split('\n').Where(l => l.Length > 0 && !l.StartsWith("//")).ToArray();
    }

    private IEnumerator MB1Grid() {
        yield return Frames(2);
        var size = GC.getMapSize();
        Check("Kartengröße 14x9", size == new Vector2Int(14, 9), size.ToString());
        Check("Spieler auf (6,3)", P.GetXY() == new Vector2Int(6, 3), P.GetXY().ToString());
        Check("Spielerfeld im Raster", GC.GetTileValue(6, 3) == TileValue.Player, GC.GetTileValue(6, 3).ToString());
        var bat = GameObject.Find("Bat (8,5)");
        Check("Bat (8,5) gesetzt", bat != null);
        if (bat != null) {
            var xy = bat.GetComponent<EnemyController>().GetXY();
            Check("Bat steht auf (8,5)", xy == new Vector2Int(8, 5), xy.ToString());
            Check("Batfeld im Raster", GC.GetTileValue(8, 5) == TileValue.Enemy, GC.GetTileValue(8, 5).ToString());
        }
        Check("Hindernis (4,2)", GC.GetTileValue(4, 2) == TileValue.Obstacle);
        Check("Hindernis (5,2)", GC.GetTileValue(5, 2) == TileValue.Obstacle);
        Check("Hindernis (4,3)", GC.GetTileValue(4, 3) == TileValue.Obstacle);
        Check("Hindernis (7,6)", GC.GetTileValue(7, 6) == TileValue.Obstacle);
        Check("Frei (6,2)", GC.GetTileValue(6, 2) == TileValue.Empty);
        Check("Rand (1,0) Hindernis", GC.GetTileValue(1, 0) == TileValue.Obstacle);
        // The east edge has index 14 = map width: the grid sits half a cell off, so indices run one ahead of the columns.
        Check("Ostrand (14,8) Hindernis", GC.IsValidTile(14, 8) && GC.GetTileValue(14, 8) == TileValue.Obstacle);
        Check("Westrand (1,4) gültig", GC.IsValidTile(1, 4));

        var rows = TestRows();
        int mismatches = 0;
        for (int r = 0; r < rows.Length; r++) {
            for (int c = 0; c < rows[r].Length; c++) {
                bool wall = rows[r][c] == '#';
                bool obstacle = GC.GetTileValue(c + 1, r) == TileValue.Obstacle;
                if (wall != obstacle) mismatches++;
            }
        }
        Check("Text und Raster stimmen überein", mismatches == 0, "mismatches=" + mismatches);
        Check("Kamera auf dem Spieler", Vector2.Distance(Camera.main.transform.position, P.transform.position) < 0.5f, Camera.main.transform.position + " vs " + P.transform.position);
        Check("Keine Notiz als Objekt", GameObject.Find("Villager (8,7)") == null);
    }

    private IEnumerator MB2Move() {
        yield return Press(Key.D);
        Check("D: Spieler auf (7,3)", P.GetXY() == new Vector2Int(7, 3), P.GetXY().ToString());
        yield return Press(Key.A);
        yield return Press(Key.A);
        Check("A A: Spieler auf (5,3)", P.GetXY() == new Vector2Int(5, 3), P.GetXY().ToString());
        yield return Press(Key.A);
        Check("A gegen Wand: bleibt auf (5,3)", P.GetXY() == new Vector2Int(5, 3), P.GetXY().ToString());
        yield return Press(Key.W);
        Check("W gegen Wand: bleibt auf (5,3)", P.GetXY() == new Vector2Int(5, 3), P.GetXY().ToString());
        yield return Press(Key.S);
        Check("S: Spieler auf (5,4)", P.GetXY() == new Vector2Int(5, 4), P.GetXY().ToString());
        Check("Spieler steht in der Welt auf (5,4)", P.transform.position.x == 5f && P.transform.position.y == 4f, P.transform.position.ToString());

        var bat = GameObject.Find("Bat (8,5)").GetComponent<EnemyController>();
        var bp = bat.GetXY();
        Check("Bat innerhalb der Karte", bp.x >= 1 && bp.x <= 14 && bp.y >= 0 && bp.y <= 8, bp.ToString());
        Check("Bat auf freiem Feld im Text", TestRows()[bp.y][bp.x - 1] != '#', bp.ToString());
        Check("Bat hat sich dem Spieler genähert", bp != new Vector2Int(8, 5), bp.ToString());
    }

    private IEnumerator MB3Fog() {
        yield return Frames(2);
        var sm = FindAnyObjectByType<ShadowMapController>();
        var tilemap = (Tilemap)F(sm, "shadowMap");
        var tiles = (Tile[])F(sm, "shadowMapTiles");
        int view = (int)F(sm, "playerViewingDistance");
        Debug.Log("[PLAYTEST] Sichtweite " + view + ", Nebel-Bounds " + tilemap.cellBounds);

        Vector3Int playerCell = tilemap.WorldToCell(P.transform.position);
        Check("Nebel: Spielerzelle ist (5,5)", playerCell == new Vector3Int(5, 5, 0), playerCell.ToString());
        Check("Nebel: Spielerzelle sichtbar", tilemap.GetTile(playerCell) == tiles[2], FogName(tilemap.GetTile(playerCell), tiles));
        // Column 12, row 1 of the text: far north-east, clear line from the player, distance squared 53.
        var far = new Vector3Int(12, 7, 0);
        bool shouldSee = view * view >= 53;
        Check("Nebel: ferne Ecke " + (shouldSee ? "sichtbar" : "dunkel"), tilemap.GetTile(far) == tiles[shouldSee ? 2 : 0], FogName(tilemap.GetTile(far), tiles));
        var outside = new Vector3Int(-3, 1, 0);
        Check("Nebel: außerhalb der Karte leer", tilemap.GetTile(outside) == null, FogName(tilemap.GetTile(outside), tiles));
        int missing = 0;
        for (int x = 0; x < 14; x++) for (int y = 0; y < 9; y++) if (tilemap.GetTile(new Vector3Int(x, y, 0)) == null) missing++;
        Check("Nebel: jede Kartenzelle hat eine Nebelkachel", missing == 0, "missing=" + missing);
        // Behind the wall block: column 2, row 2 lies west of the walls at columns 3 and 4 → cell (2,6), hidden from (5,3).
        var hidden = new Vector3Int(2, 6, 0);
        Check("Nebel: hinter der Wand dunkel", tilemap.GetTile(hidden) == tiles[0], FogName(tilemap.GetTile(hidden), tiles));

        yield return Press(Key.D);
        yield return Frames(2);
        var cell2 = tilemap.WorldToCell(P.transform.position);
        Check("Nebel: neue Spielerzelle (6,5) sichtbar", cell2 == new Vector3Int(6, 5, 0) && tilemap.GetTile(cell2) == tiles[2], cell2 + " " + FogName(tilemap.GetTile(cell2), tiles));
        Snap("maptest.png");
    }

    private static string FogName(TileBase tile, Tile[] tiles) {
        if (tile == null) return "null";
        int index = Array.IndexOf(tiles, tile);
        return index >= 0 ? "tiles[" + index + "]" : tile.name;
    }
}
#endif
