#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;

// Test driver of the agent (Tools/AgentPlaytest).
// KS6 (plan "TombTrail Kartensystem", step 6): only the enemies of the 3x3 chunks around the chunk of the player act
// (GameController.ActiveChunks, ActiveChunkRadius 1). "Rechnung" checks WorldMap.ChunksAround on a hand-made map (order,
// missing chunks, negative chunks, radius 0); "OpenWorld" puts the player in the west (chunk x 0) and in the east (next to
// the stairs, chunk x 2): the active chunks are exactly those within one chunk, IsEnemyActive agrees with them, after a round
// every active enemy has its "moved" flag set and every inactive one keeps tile and flag.
// Written without a Unity run (cloud session 2026-12-19): the expected numbers come from the code, not from a log.
// Only with RunActiveChunks (filter KS6). Keys start with "T0 ": AgentPlaytest.Start moves "Bat (2)" for every other prefix.
public partial class AgentPlaytest {
    public static void RunActiveChunks() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "KS6");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private void AddActiveChunkSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!( Environment.GetEnvironmentVariable("AGENT_ONLY") ?? "" ).Contains("KS6")) return;
        d["T0 KS6 Rechnung"] = KS6Math;
        d["T0 KS6 OpenWorld"] = KS6OpenWorld;
    }

    private static string Ks6List(IEnumerable<WorldChunk> chunks) {
        return string.Join(" ", chunks.Select(c => c.Coord.ToString()));
    }

    private IEnumerator KS6Math() {
        yield return null;
        var map = new WorldMap();
        // One tile in each of five chunks: [0,0], [1,0], [-1,-1], [3,3], [2,-1].
        foreach (var p in new[] { new WorldPos(5, 5), new WorldPos(40, 3), new WorldPos(-1, -1), new WorldPos(100, 100), new WorldPos(70, -10) }) {
            map.SetTile(p, new Tiles(TileValue.Empty));
        }
        var into = new List<WorldChunk> { null, null }; // must be cleared first
        map.ChunksAround(new ChunkCoord(0, 0), 1, into);
        Check("KS6 Rechnung: um [0,0] Radius 1 = [-1,-1] [0,0] [1,0] (Zeile für Zeile ab Nordwest, fehlende ausgelassen)",
            into.Select(c => c.Coord).SequenceEqual(new[] { new ChunkCoord(-1, -1), new ChunkCoord(0, 0), new ChunkCoord(1, 0) }), Ks6List(into));
        map.ChunksAround(new ChunkCoord(0, 0), 0, into);
        Check("KS6 Rechnung: um [0,0] Radius 0 = nur [0,0]", into.Select(c => c.Coord).SequenceEqual(new[] { new ChunkCoord(0, 0) }), Ks6List(into));
        map.ChunksAround(new ChunkCoord(2, 2), 1, into);
        Check("KS6 Rechnung: um [2,2] Radius 1 = nur [3,3]", into.Select(c => c.Coord).SequenceEqual(new[] { new ChunkCoord(3, 3) }), Ks6List(into));
        map.ChunksAround(new ChunkCoord(1, 0), 1, into);
        Check("KS6 Rechnung: um [1,0] Radius 1 = [2,-1] [0,0] [1,0] ([-1,-1] liegt zwei Chunks weg)",
            into.Select(c => c.Coord).SequenceEqual(new[] { new ChunkCoord(2, -1), new ChunkCoord(0, 0), new ChunkCoord(1, 0) }), Ks6List(into));
        map.ChunksAround(new ChunkCoord(10, 10), 1, into);
        Check("KS6 Rechnung: weit weg = leer", into.Count == 0, Ks6List(into));
    }

    // Expected: within ActiveChunkRadius of the chunk of the player, on both axes.
    private bool Ks6ShouldBeActive(ChunkCoord chunk) {
        var center = new WorldPos(P.GetXY().x, P.GetXY().y).Chunk;
        return Math.Abs(chunk.x - center.x) <= GameController.ActiveChunkRadius && Math.Abs(chunk.y - center.y) <= GameController.ActiveChunkRadius;
    }

    private IEnumerator KS6Round(string where) {
        var center = new WorldPos(P.GetXY().x, P.GetXY().y).Chunk;
        var active = GC.ActiveChunks().ToList();
        var expected = GC.World.Chunks.Where(c => Ks6ShouldBeActive(c.Coord)).Select(c => c.Coord).OrderBy(c => c.y).ThenBy(c => c.x).ToList();
        Debug.Log("[PLAYTEST] KS6 " + where + ": Spieler " + P.GetXY() + " in " + center + ", aktiv " + Ks6List(active) + " von " + GC.World.ChunkCount + " Chunks");
        Check("KS6 " + where + ": aktive Chunks = vorhandene im 3x3 um " + center, active.Select(c => c.Coord).SequenceEqual(expected),
            Ks6List(active) + " | erwartet " + string.Join(" ", expected));
        Check("KS6 " + where + ": mindestens ein Chunk der Karte ist nicht aktiv", active.Count < GC.World.ChunkCount, active.Count + "/" + GC.World.ChunkCount);

        var enemies = GC.Enemies.ToList();
        var inactive = enemies.Where(e => !Ks6ShouldBeActive(GC.World.ChunkOfEnemy(e).Coord)).ToList();
        var activeEnemies = enemies.Where(e => Ks6ShouldBeActive(GC.World.ChunkOfEnemy(e).Coord)).ToList();
        Check("KS6 " + where + ": es gibt aktive und ruhende Gegner", inactive.Count > 0 && activeEnemies.Count > 0, "aktiv " + activeEnemies.Count + ", ruhend " + inactive.Count);
        var wrong = enemies.Where(e => GC.IsEnemyActive(e) != Ks6ShouldBeActive(GC.World.ChunkOfEnemy(e).Coord)).Select(e => e.name).ToList();
        Check("KS6 " + where + ": IsEnemyActive passt zum Chunk jedes Gegners", wrong.Count == 0, string.Join(", ", wrong.Take(5)));

        var tileBefore = inactive.ToDictionary(e => e, e => e.GetXY());
        var flagBefore = inactive.ToDictionary(e => e, e => e.GetHasMovedThisTurn());
        int round = GC.GetRoundNumber();
        GC.EndPlayerTurn();
        yield return Frames(2);
        Check("KS6 " + where + ": eine Runde vergangen", GC.GetRoundNumber() == round + 1, round + " -> " + GC.GetRoundNumber());
        var notMoved = activeEnemies.Where(e => e.GetIsAlive() && !e.GetHasMovedThisTurn()).Select(e => e.name).ToList();
        Check("KS6 " + where + ": jeder aktive Gegner war am Zug", notMoved.Count == 0, string.Join(", ", notMoved.Take(5)));
        var touched = inactive.Where(e => e.GetXY() != tileBefore[e] || e.GetHasMovedThisTurn() != flagBefore[e]).Select(e => e.name).ToList();
        Check("KS6 " + where + ": ruhende Gegner behalten Feld und Zug-Merker", touched.Count == 0, string.Join(", ", touched.Take(5)));
    }

    private IEnumerator KS6OpenWorld() {
        yield return Frames(2);
        SetF(P, "maxHealth", 100000);
        SetF(P, "health", 100000);
        Check("KS6: ActiveChunkRadius 1 (3x3 Chunks)", GameController.ActiveChunkRadius == 1);
        Check("KS6: OpenWorld hat Chunks östlich von x 63", GC.World.Chunks.Any(c => c.Coord.x >= 2), Ks6List(GC.World.Chunks));
        Check("KS6: Spielerstart im Westen (Chunk x 0)", new WorldPos(P.GetXY().x, P.GetXY().y).Chunk.x == 0, P.GetXY().ToString());
        yield return KS6Round("Westen");
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Frames(2);
        Check("KS6: an der Treppe im Osten (Chunk x 2)", new WorldPos(P.GetXY().x, P.GetXY().y).Chunk.x == 2, P.GetXY().ToString());
        yield return KS6Round("Osten");
    }
}
#endif
