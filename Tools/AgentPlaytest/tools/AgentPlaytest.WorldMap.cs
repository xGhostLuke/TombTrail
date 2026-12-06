#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// KS2 (plan "TombTrail Kartensystem", step 2): world tiles (WorldPos), chunks (ChunkCoord) and the WorldMap filled from the
// tilemaps. "Rechnung" checks world <-> chunk <-> local at the chunk edges and for negative tiles, the fixed Unity position
// (x, -y) and the WorldMap on its own; one scenario per scene (OpenWorld, Dungeon1, Level1) checks the filled map against the
// tilemap, the Unity position of every figure and exit and Old() against fixed numbers.
// Only with RunWorldMap (filter KS2), never in Run (Level1) or another run. Keys start with "T0 ": AgentPlaytest.Start moves
// "Bat (2)" for every other prefix.
public partial class AgentPlaytest {
    public static void RunWorldMap() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "KS2");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private void AddWorldMapSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!(Environment.GetEnvironmentVariable("AGENT_ONLY") ?? "").Contains("KS2")) return;
        d["T0 KS2 Rechnung"] = KS2Math;
        d["T0 KS2 OpenWorld"] = () => KS2Scene("OpenWorld");
        d["T0 KS2 Dungeon1"] = () => KS2Scene("Dungeon1");
        d["T0 KS2 Level1"] = () => KS2Scene("Level1");
    }

    private static int Ks2Floor(int v) { return (int)Math.Floor(v / 32.0); }

    private IEnumerator KS2Math() {
        Check("KS2: Chunkgröße 32", ChunkCoord.Size == 32);

        // Chunk and local place at both sides of every edge between -96 and 96, x and y alike.
        int[] edges = { -97, -96, -95, -65, -64, -63, -33, -32, -31, -1, 0, 1, 31, 32, 33, 63, 64, 65, 95, 96 };
        int wrong = 0;
        string first = "";
        foreach (int x in edges) {
            foreach (int y in edges) {
                var p = new WorldPos(x, y);
                var c = p.Chunk;
                var l = p.Local;
                bool ok = c.x == Ks2Floor(x) && c.y == Ks2Floor(y) && l.x == x - 32 * Ks2Floor(x) && l.y == y - 32 * Ks2Floor(y)
                    && l.x >= 0 && l.x < 32 && l.y >= 0 && l.y < 32 && c.ToWorld(l.x, l.y) == p && ChunkCoord.Of(p) == c;
                if (!ok) {
                    wrong++;
                    if (first == "") first = p + " -> " + c + " " + l;
                }
            }
        }
        Check("KS2: Welt -> Chunk -> lokal -> Welt an allen Kanten (400 Felder)", wrong == 0, "falsch=" + wrong + " " + first);

        // Fixed numbers, so the check does not only repeat the formula.
        Check("KS2: (0,0) in [0,0] lokal (0,0)", new WorldPos(0, 0).Chunk == new ChunkCoord(0, 0) && new WorldPos(0, 0).Local == new Vector2Int(0, 0));
        Check("KS2: (31,31) letzter Platz von [0,0]", new WorldPos(31, 31).Chunk == new ChunkCoord(0, 0) && new WorldPos(31, 31).Local == new Vector2Int(31, 31));
        Check("KS2: (32,0) erster Platz von [1,0]", new WorldPos(32, 0).Chunk == new ChunkCoord(1, 0) && new WorldPos(32, 0).Local == new Vector2Int(0, 0));
        Check("KS2: (-1,-1) in [-1,-1] lokal (31,31), nicht in [0,0]", new WorldPos(-1, -1).Chunk == new ChunkCoord(-1, -1) && new WorldPos(-1, -1).Local == new Vector2Int(31, 31));
        Check("KS2: (-32,-32) in [-1,-1] lokal (0,0)", new WorldPos(-32, -32).Chunk == new ChunkCoord(-1, -1) && new WorldPos(-32, -32).Local == new Vector2Int(0, 0));
        Check("KS2: (-33,5) in [-2,0] lokal (31,5)", new WorldPos(-33, 5).Chunk == new ChunkCoord(-2, 0) && new WorldPos(-33, 5).Local == new Vector2Int(31, 5));
        Check("KS2: (1,-49) in [0,-2] lokal (1,15)", new WorldPos(1, -49).Chunk == new ChunkCoord(0, -2) && new WorldPos(1, -49).Local == new Vector2Int(1, 15));
        Check("KS2: Ursprung von [-1,2] ist (-32,64)", new ChunkCoord(-1, 2).Origin == new WorldPos(-32, 64));
        Check("KS2: FloorDiv -1 -> -1, -32 -> -1, -33 -> -2, 31 -> 0", ChunkCoord.FloorDiv(-1) == -1 && ChunkCoord.FloorDiv(-32) == -1 && ChunkCoord.FloorDiv(-33) == -2 && ChunkCoord.FloorDiv(31) == 0);

        // Unity position fixed (x, -y), no offset, independent of any map.
        Check("KS2: Unity-Lage (3,4) -> (3,-4)", new WorldPos(3, 4).ToUnity() == new Vector3Int(3, -4, 0));
        Check("KS2: Unity-Lage (-5,-7) -> (-5,7)", new WorldPos(-5, -7).ToUnity() == new Vector3Int(-5, 7, 0));
        Check("KS2: Unity-Lage zurück, gerundet", WorldPos.FromUnity(new Vector3(3f, -4f, 0f)) == new WorldPos(3, 4)
            && WorldPos.FromUnity(new Vector3(-5f, 7f, 0f)) == new WorldPos(-5, -7) && WorldPos.FromUnity(new Vector3(2.4f, -6.6f, 0f)) == new WorldPos(2, 7));
        int roundTrip = 0;
        for (int x = -40; x <= 40; x += 7) for (int y = -40; y <= 40; y += 7) if (WorldPos.FromUnity(new WorldPos(x, y).ToUnity()) != new WorldPos(x, y)) roundTrip++;
        Check("KS2: Welt -> Unity -> Welt (144 Felder)", roundTrip == 0, "falsch=" + roundTrip);
        Check("KS2: Abstand ohne Diagonale", WorldPos.Distance(new WorldPos(-2, 3), new WorldPos(4, -1)) == 10);
        var set = new HashSet<WorldPos> { new WorldPos(-1, 0), new WorldPos(0, -1), new WorldPos(-1, 0) };
        Check("KS2: WorldPos als Schlüssel", set.Count == 2 && set.Contains(new WorldPos(0, -1)));
        Vector2Int asVector = new WorldPos(7, -9);
        WorldPos asPos = new Vector2Int(7, -9);
        Check("KS2: WorldPos <-> Vector2Int ohne Verlust", asVector == new Vector2Int(7, -9) && asPos == new WorldPos(7, -9));

        // The WorldMap on its own: a missing tile is a wall, chunks come with the tiles, the bounds grow.
        var map = new WorldMap();
        Check("KS2: Leere Welt: kein Feld, Hindernis, keine Chunks", !map.Contains(new WorldPos(0, 0)) && map.GetValue(new WorldPos(0, 0)) == TileValue.Obstacle
            && map.GetTile(new WorldPos(0, 0)) == null && map.ChunkCount == 0 && !map.IsWalkable(new WorldPos(0, 0)));
        map.SetTile(new WorldPos(-1, -1), new Tiles(TileValue.Empty));
        map.SetTile(new WorldPos(31, 0), new Tiles(TileValue.Empty));
        map.SetTile(new WorldPos(32, 0), new Tiles(TileValue.Obstacle));
        Check("KS2: Drei Felder über drei Chunks", map.ChunkCount == 3 && map.GetChunk(new ChunkCoord(-1, -1)).TileCount == 1
            && map.GetChunk(new ChunkCoord(0, 0)).TileCount == 1 && map.GetChunk(new ChunkCoord(1, 0)).TileCount == 1 && map.GetChunk(new ChunkCoord(0, -1)) == null,
            "Chunks " + map.ChunkCount);
        Check("KS2: Bounds (-1,-1) bis (32,0)", map.Bounds == new RectInt(-1, -1, 34, 2), map.Bounds.ToString());
        Check("KS2: Werte über die Chunkgrenze", map.IsWalkable(new WorldPos(31, 0)) && map.GetValue(new WorldPos(32, 0)) == TileValue.Obstacle
            && !map.Contains(new WorldPos(0, 0)) && map.GetValue(new WorldPos(0, 0)) == TileValue.Obstacle);
        map.SetValue(new WorldPos(-1, -1), TileValue.Player);
        map.SetValue(new WorldPos(5, 5), TileValue.Player); // no tile there: nothing happens
        Check("KS2: SetValue nur auf vorhandenen Feldern", map.GetValue(new WorldPos(-1, -1)) == TileValue.Player && !map.Contains(new WorldPos(5, 5)) && map.ChunkCount == 3);
        yield return null;
    }

    private IEnumerator KS2Scene(string scene) {
        if (SceneName != scene) {
            SceneManager.LoadScene(scene);
            yield return WaitForScene(scene);
            yield return Frames(3);
        }
        Check("KS2 " + scene + ": Szene geladen", SceneName == scene, SceneName);
        var walls = GameObject.FindGameObjectWithTag("Walls").GetComponent<Tilemap>();
        var world = GC.World;
        var cells = walls.cellBounds;
        Check("KS2 " + scene + ": Welt da, so groß wie die Hindernis-Tilemap", world != null && world.Bounds.size == new Vector2Int(cells.size.x, cells.size.y)
            && GC.getMapSize() == world.Bounds.size && GC.GetMapBounds() == world.Bounds, world == null ? "null" : world.Bounds + " vs " + cells);
        // The grid of today's scenes sits half a cell off: cell column c lies under tile c + 1, cell row r under tile -r.
        Check("KS2 " + scene + ": Nordwest-Feld = Zelle (xMin, yMax-1) + (1, 0), y negiert", world.Bounds.min == new Vector2Int(cells.xMin + 1, -(cells.yMax - 1)), world.Bounds.min + " cells " + cells);

        int wrong = 0, count = 0;
        string first = "";
        var chunks = new HashSet<ChunkCoord>();
        foreach (var cell in cells.allPositionsWithin) {
            var p = TilemapWorldAdapter.CellToWorld(walls, cell);
            chunks.Add(p.Chunk);
            count++;
            bool ok = TilemapWorldAdapter.WorldToCell(walls, p) == cell && p.ToUnity() == Vector3Int.RoundToInt(walls.GetCellCenterWorld(cell))
                && ( walls.HasTile(cell) == ( world.GetValue(p) == TileValue.Obstacle ) ) && world.Contains(p) && world.GetChunk(p.Chunk).Get(p.Local) == world.GetTile(p);
            if (!ok) {
                wrong++;
                if (first == "") first = "Zelle " + cell + " Feld " + p + " " + world.GetValue(p);
            }
        }
        Check("KS2 " + scene + ": Jede der " + count + " Zellen: Feld, Rückweg, Unity-Lage, Hindernis wie Tilemap", wrong == 0, "falsch=" + wrong + " " + first);
        Check("KS2 " + scene + ": " + chunks.Count + " Chunks wie die Felder", world.ChunkCount == chunks.Count && world.Chunks.Sum(c => c.TileCount) == count, world.ChunkCount + " / " + world.Chunks.Sum(c => c.TileCount));
        var b = world.Bounds;
        Check("KS2 " + scene + ": Rand außen ist Wand, kein Feld", !GC.IsValidTile(b.xMin - 1, b.yMin) && GC.GetTileValue(b.xMin - 1, b.yMin) == TileValue.Obstacle
            && !GC.IsValidTile(b.xMax, b.yMax - 1) && GC.GetTileValue(b.xMax, b.yMax - 1) == TileValue.Obstacle && GC.GetTile(b.xMin, b.yMin - 1) == null);
        // Since plan step 4 OpenWorld is built at runtime: its region lies at chunk (0, 0), text row r = world y r.
        if (scene == "OpenWorld") Check("KS2 OpenWorld: Karte liegt ab Chunk (0,0) (Laufzeitbau, Zeile r = Welt-y r)", b.xMin == 0 && b.yMin == 0 && b.yMax == 50, b.ToString());
        else if (scene != "Level1") Check("KS2 " + scene + ": Karte liegt bei negativem y (Zeilen ab 0 nach oben)", b.yMin < 0 && b.yMax == 1, b.ToString());

        // Every figure and exit stands on (x, -y) of its tile.
        int off = 0;
        string offFirst = "";
        foreach (var e in FindObjectsByType<EntityController>(FindObjectsSortMode.None)) {
            if (!e.gameObject.activeInHierarchy) continue;
            var t = e.GetXY();
            if ((Vector3)new WorldPos(t.x, t.y).ToUnity() != e.transform.position || (Vector2Int)WorldPos.FromUnity(e.transform.position) != t) { off++; if (offFirst == "") offFirst = e.name + " " + t + " " + e.transform.position; }
        }
        foreach (var n in FindObjectsByType<NpcController>(FindObjectsSortMode.None)) {
            var t = new Vector2Int((int)F(n, "x"), (int)F(n, "y"));
            if ((Vector3)new WorldPos(t.x, t.y).ToUnity() != n.transform.position) { off++; if (offFirst == "") offFirst = n.name + " " + t + " " + n.transform.position; }
        }
        foreach (var x in FindObjectsByType<SceneExit>(FindObjectsSortMode.None)) {
            var t = x.GetXY();
            if ((Vector3)new WorldPos(t.x, t.y).ToUnity() != x.transform.position) { off++; if (offFirst == "") offFirst = x.name + " " + t + " " + x.transform.position; }
        }
        Check("KS2 " + scene + ": Figuren und Ausgänge stehen auf (x, -y)", off == 0, offFirst);
        Check("KS2 " + scene + ": Spieler auf seinem Feld im Raster", GC.GetTileValue(P.GetXY().x, P.GetXY().y) == TileValue.Player && !GC.HasObstacleOnGrid(P.GetXY().x, P.GetXY().y));

        // Old(): an old tile index of the scene is the same place as before, fixed numbers per scene.
        Check("KS2 " + scene + ": Old ist eine reine Verschiebung", Old(5, 7) - Old(0, 0) == new Vector2Int(5, 7) && ToOld(Old(12, 3)) == new Vector2Int(12, 3));
        if (scene == "OpenWorld") {
            // Runtime build (step 4): the old index (x, y) was text tile (x - 1, y), the region starts at world (0, 0).
            Check("KS2 OpenWorld: Old(x, y) = (x - 1, y)", Old(0, 0) == new Vector2Int(-1, 0) && Old(18, 25) == new Vector2Int(17, 25), Old(0, 0).ToString());
            Check("KS2 OpenWorld: Treppe alt (79,21) = Welt (78,21), Unity (78,-21)", FindObjectsByType<SceneExit>(FindObjectsSortMode.None).Any(x => x.GetXY() == new Vector2Int(78, 21) && x.transform.position == new Vector3(78, -21, x.transform.position.z)));
            Check("KS2 OpenWorld: Spielerstart (17,25), Unity (17,-25), Chunk [0,0] lokal (17,25)", P.GetXY() == new Vector2Int(17, 25) && P.transform.position.x == 17f && P.transform.position.y == -25f
                && new WorldPos(17, 25).Chunk == new ChunkCoord(0, 0) && new WorldPos(17, 25).Local == new Vector2Int(17, 25), P.GetXY().ToString());
            Check("KS2 OpenWorld: Felder (31,25) und (32,25) in zwei Chunks, beide da", new WorldPos(31, 25).Chunk != new WorldPos(32, 25).Chunk
                && GC.IsValidTile(31, 25) && GC.IsValidTile(32, 25) && world.ChunkCount == 6, "Chunks " + world.ChunkCount);
        } else if (scene == "Dungeon1") {
            Check("KS2 Dungeon1: Old(x, y) = (x, y - 24), Treppe (7,-22)", Old(0, 0) == new Vector2Int(0, -24) && FindObjectsByType<SceneExit>(FindObjectsSortMode.None).Any(x => x.GetXY() == new Vector2Int(7, -22)), Old(0, 0).ToString());
        } else {
            Debug.Log("[PLAYTEST] INFO KS2 Level1: Zellen " + cells + ", Welt " + b + ", Old(0,0) = " + Old(0, 0) + ", Chunks " + world.ChunkCount);
        }
        yield return null;
    }
}
#endif
