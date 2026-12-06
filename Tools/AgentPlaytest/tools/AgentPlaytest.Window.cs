#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

using Debug = UnityEngine.Debug;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// KS3 (plan "TombTrail Kartensystem", step 3): work per turn depends on the window around the player, not on the map size.
// 3a: the fog (ShadowMapController) redraws only the window of viewing distance + 1 around the old and the new player tile.
//   - "T0 KS3 Zugdauer": player turn (20 key presses, like KS1) on 80x50 (OpenWorld) and 320x320; median over several blocks;
//     320x320 may take at most twice as long as 80x50.
//   - "T0 KS3 Nebel 80x50" / "T0 KS3 Nebel 320x320": after moves and two teleports (far: windows apart, near: windows overlap) the
//     fog state of every tile (seen flag and fog tile) equals a full pass over the map, replayed from scratch with the same
//     history of player positions (the full pass is ShadowMapController.UpdateShadowMap(area) with the whole map as area,
//     i.e. the algorithm as it was before 3a).
// 3b: A* searches the WorldMap in a window around start and target (figures block except the target, node budget), enemies
//   stand in the register of their chunk:
//   - "T0 KS3 A* um die Puppe", "... über Chunkgrenzen", "... Knotenbudget", "... wie der alte A*" (same path as the former
//     linear-list A* with the same walk rule wherever the old path lies inside the window), "T0 KS3 Gegnerregister".
// More KS3 checks: one method per check, one line in AddWindowSteps, key "T0 KS3 <name>"; every result line is "[PLAYTEST] KS3 ...".
//   AGENT_KS_MAPDIR=<dir with ks_320x320.txt from make_measure_map.py> run-locked.sh AgentPlaytest.RunWindow <log> noquit   (run-window.sh does both)
// Keys start with "T0 ": AgentPlaytest.Start leaves "Bat (2)" alone for that prefix.
public partial class AgentPlaytest {
    private const string Ks3Scene320 = KsTempDir + "/KS3_320x320.unity";

    public static void RunWindow() {
        // 320x320: a throwaway copy of OpenWorld with the measurement map (as KS1 builds it), cold build once.
        string file = Path.Combine(Environment.GetEnvironmentVariable("AGENT_KS_MAPDIR") ?? "", "ks_320x320.txt");
        if (!File.Exists(file)) throw new Exception("KS3: map file missing: " + file + " (make_measure_map.py 320 320)");
        string textPath = KsTempDir + "/KS3_320x320.txt";
        File.Copy(file, Path.Combine(Directory.GetCurrentDirectory(), textPath), true);
        AssetDatabase.ImportAsset(textPath, ImportAssetOptions.ForceSynchronousImport);
        var map = AssetDatabase.LoadAssetAtPath<TextAsset>(textPath);
        if (map == null) throw new Exception("KS3: map text asset not found");
        if (!AssetDatabase.CopyAsset(OpenWorldScene, Ks3Scene320)) throw new Exception("KS3: scene copy failed");
        var scene = EditorSceneManager.OpenScene(Ks3Scene320);
        var source = AgentSceneTool.LegacyMapSource(); // since step 4 OpenWorld builds at runtime; the copy is baked as before
        source.map = map;
        KsBuild(source);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("KS3: save failed");

        // The framework reloads OpenWorld before every scenario (80x50); the scenarios load the 320x320 scene themselves.
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "KS3");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private void AddWindowSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!(Environment.GetEnvironmentVariable("AGENT_ONLY") ?? "").Contains("KS3")) return;
        d["T0 KS3 Zugdauer"] = KS3Turns;
        d["T0 KS3 Nebel 80x50"] = () => KS3Fog(OpenWorldScene, "80x50");
        d["T0 KS3 Nebel 320x320"] = () => KS3Fog(Ks3Scene320, "320x320");
        // 3b: A* on the WorldMap (figures block except the target, window, node budget), enemy registers per chunk.
        d["T0 KS3 A* um die Puppe"] = KS3PuppetPath;
        d["T0 KS3 A* über Chunkgrenzen"] = KS3BorderPath;
        d["T0 KS3 A* Knotenbudget"] = KS3Budget;
        d["T0 KS3 A* wie der alte A*"] = KS3SameAsOld;
        d["T0 KS3 Gegnerregister"] = KS3Registers;
    }

    // Loads a scene (in the build settings or a throwaway one) like a scene start: new session, Awake/Start, then a few frames.
    private IEnumerator Ks3Load(string path) {
        GameSession.Reset();
        var loading = EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
        while (!loading.isLoaded) yield return null;
        yield return Frames(5);
    }

    private static double Median(List<double> values) {
        var s = values.OrderBy(v => v).ToList();
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2.0;
    }

    private static string Ks3List(List<double> values) {
        return string.Join(" ", values.Select(v => v.ToString("F2", CultureInfo.InvariantCulture)));
    }

    // ---- check 1: turn time ----

    private IEnumerator KS3Turns() {
        string[] paths = { OpenWorldScene, Ks3Scene320 };
        string[] sizes = { "80x50", "320x320" };
        var times = new[] { new List<double>(), new List<double>() };
        // Two passes over both maps (80, 320, 80, 320), three blocks of 20 key presses per load, one warm-up block per load.
        for (int pass = 0; pass < 2; pass++) {
            for (int m = 0; m < 2; m++) {
                yield return Ks3Load(paths[m]);
                var start = P.GetXY();
                for (int block = 0; block < 4; block++) {
                    var sw = Stopwatch.StartNew();
                    for (int i = 0; i < 10; i++) {
                        yield return Press(Key.D);
                        yield return Press(Key.A);
                    }
                    sw.Stop();
                    if (block > 0) times[m].Add(sw.Elapsed.TotalMilliseconds / 20.0); // block 0 is warm-up (JIT)
                }
                Check("KS3 Zugdauer " + sizes[m] + ": Spieler wieder am Start", P.GetXY() == start, P.GetXY().ToString());
            }
        }
        double m80 = Median(times[0]), m320 = Median(times[1]);
        string inv(double v) { return v.ToString("F2", CultureInfo.InvariantCulture); }
        Debug.Log("[PLAYTEST] KS3 Zugdauer 80x50: Median " + inv(m80) + " ms je Zug (" + times[0].Count + " Messungen: " + Ks3List(times[0]) + ")");
        Debug.Log("[PLAYTEST] KS3 Zugdauer 320x320: Median " + inv(m320) + " ms je Zug (" + times[1].Count + " Messungen: " + Ks3List(times[1]) + ")");
        Debug.Log("[PLAYTEST] KS3 Zugdauer Verhältnis 320x320 / 80x50: " + inv(m320 / m80));
        Check("KS3 Zugdauer: 320x320 höchstens doppelt so lang wie 80x50", m320 <= 2.0 * m80, inv(m320) + " ms vs 2 x " + inv(m80) + " ms");
    }

    // ---- check 2: fog state equals a full pass ----

    private struct Ks3FogState {
        public int w, h;
        public bool[] seen;
        public int[] fog; // index into shadowMapTiles, -1 = no tile
    }

    private Ks3FogState Ks3Capture() {
        var sm = FindAnyObjectByType<ShadowMapController>();
        var fog = (Tilemap)F(sm, "shadowMap");
        var tiles = (Tile[])F(sm, "shadowMapTiles");
        var b = GC.GetMapBounds();
        var st = new Ks3FogState { w = b.width, h = b.height, seen = new bool[b.width * b.height], fog = new int[b.width * b.height] };
        for (int i = b.xMin; i < b.xMax; i++) {
            for (int j = b.yMin; j < b.yMax; j++) {
                int k = (i - b.xMin) * b.height + (j - b.yMin);
                st.seen[k] = GC.World.GetTile(new WorldPos(i, j)).GetWasSeen();
                var tile = fog.GetTile(fog.WorldToCell(GC.TileToWorldCoordinate(i, j)));
                st.fog[k] = tile == null ? -1 : Array.IndexOf(tiles, tile);
            }
        }
        return st;
    }

    // The game's own full pass, from scratch: nothing seen, all black, then every position of the history in order
    // (the first one is what Start does, the rest what Update does in every frame with a new player tile).
    private void Ks3ReplayFull(List<Vector2Int> history) {
        var sm = FindAnyObjectByType<ShadowMapController>();
        var b = GC.GetMapBounds();
        for (int i = b.xMin; i < b.xMax; i++) for (int j = b.yMin; j < b.yMax; j++) GC.World.GetTile(new WorldPos(i, j)).SetWasSeen(false);
        typeof(ShadowMapController).GetMethod("GenerateShadowMap", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(sm, null);
        var update = typeof(ShadowMapController).GetMethod("UpdateShadowMap", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(RectInt) }, null);
        foreach (var pos in history) {
            SetF(sm, "playerPos", pos);
            update.Invoke(sm, new object[] { b });
        }
    }

    private string Ks3Diff(Ks3FogState a, Ks3FogState b, out int differing) {
        differing = 0;
        string first = "";
        var bounds = GC.GetMapBounds();
        for (int k = 0; k < a.seen.Length; k++) {
            if (a.seen[k] != b.seen[k] || a.fog[k] != b.fog[k]) {
                differing++;
                if (first == "") first = "Feld (" + (bounds.xMin + k / a.h) + "," + (bounds.yMin + k % a.h) + ") Fenster seen=" + a.seen[k] + " Nebel=" + a.fog[k] + ", Vollberechnung seen=" + b.seen[k] + " Nebel=" + b.fog[k];
            }
        }
        return first;
    }

    private IEnumerator Ks3FogCheckpoint(string label, List<Vector2Int> history) {
        var windowed = Ks3Capture();
        var sm = FindAnyObjectByType<ShadowMapController>();
        Ks3ReplayFull(history);
        var full = Ks3Capture();
        SetF(sm, "playerPos", P.GetXY());
        int differing;
        string first = Ks3Diff(windowed, full, out differing);
        int seen = full.seen.Count(s => s), visible = full.fog.Count(f => f == 2), grey = full.fog.Count(f => f == 1);
        Check("KS3 Nebel " + label + ": jedes Feld wie die Vollberechnung (" + windowed.seen.Length + " Felder, " + history.Count + " Positionen)", differing == 0,
            differing + " Felder verschieden " + first + " | gesehen=" + seen + " sichtbar=" + visible + " grau=" + grey);
        Check("KS3 Nebel " + label + ": Zustand nicht leer (sichtbar, grau, gesehen)", visible > 0 && grey > 0 && seen >= visible + grey, "gesehen=" + seen + " sichtbar=" + visible + " grau=" + grey);
        yield return null;
    }

    // Empty tile at (dx, dy) from the player, or the nearest one around it.
    private Vector2Int Ks3FreeNear(Vector2Int target) {
        for (int r = 0; r < 6; r++) {
            for (int x = -r; x <= r; x++) {
                for (int y = -r; y <= r; y++) {
                    var t = target + new Vector2Int(x, y);
                    if (ValidAt(t) && TileAt(t) == TileValue.Empty) return t;
                }
            }
        }
        throw new Exception("KS3: no free tile near " + target);
    }

    private IEnumerator Ks3Step(Key key, List<Vector2Int> history) {
        yield return Press(key);
        if (P.GetXY() != history[history.Count - 1]) history.Add(P.GetXY());
    }

    private IEnumerator Ks3Teleport(Vector2Int to, List<Vector2Int> history) {
        TeleportPlayerWithCamera(to);
        yield return Frames(3);
        if (P.GetXY() != history[history.Count - 1]) history.Add(P.GetXY());
    }

    private IEnumerator KS3Fog(string scenePath, string size) {
        if (scenePath != OpenWorldScene) yield return Ks3Load(scenePath);
        yield return Frames(2);
        var history = new List<Vector2Int> { P.GetXY() };
        var sm = FindAnyObjectByType<ShadowMapController>();
        int view = (int)F(sm, "playerViewingDistance");
        var start = P.GetXY();

        // Walk: around the square, along walls and into corners (blocked keys change nothing and are not recorded).
        foreach (var k in new[] { Key.D, Key.D, Key.D, Key.W, Key.W, Key.D, Key.D, Key.S, Key.S, Key.S, Key.S, Key.A, Key.A, Key.A, Key.W, Key.W, Key.A, Key.S }) {
            yield return Ks3Step(k, history);
        }
        yield return Frames(2);
        Check("KS3 Nebel " + size + ": Spieler ist gelaufen", history.Count >= 8, "Positionen=" + history.Count + " Sichtweite=" + view);
        yield return Ks3FogCheckpoint(size + " nach Schritten", history);

        // Far jump: the old and the new window do not touch (window = viewing distance + 1 each side).
        var far = Ks3FreeNear(Old(36, 27));
        yield return Ks3Teleport(far, history);
        Check("KS3 Nebel " + size + ": weiter Sprung (Fenster getrennt)", Mathf.Abs(far.x - start.x) > 2 * (view + 1) || Mathf.Abs(far.y - start.y) > 2 * (view + 1), far + " von " + start);
        yield return Ks3FogCheckpoint(size + " nach weitem Sprung", history);

        // Near jump (four tiles): the windows overlap but the tile is not the neighbour.
        var near = Ks3FreeNear(P.GetXY() + new Vector2Int(4, 3));
        yield return Ks3Teleport(near, history);
        foreach (var k in new[] { Key.A, Key.A, Key.W, Key.D, Key.S, Key.S }) yield return Ks3Step(k, history);
        yield return Frames(2);
        yield return Ks3FogCheckpoint(size + " nach nahem Sprung", history);

        // Jump back to the start: the fog there is grey, not black.
        yield return Ks3Teleport(start, history);
        yield return Frames(2);
        yield return Ks3FogCheckpoint(size + " nach Rückkehr", history);
    }

    // ---- 3b: A* on the WorldMap ----

    // Breadth-first search with the rule of PathTo (figures block, the goal does not), from any start; same neighbours.
    private List<Vector2Int> Ks3Bfs(Vector2Int start, Vector2Int goal) {
        var prev = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
        var q = new Queue<Vector2Int>();
        q.Enqueue(start);
        var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        while (q.Count > 0) {
            var c = q.Dequeue();
            if (c == goal) break;
            foreach (var d in dirs) {
                var n = c + d;
                if (prev.ContainsKey(n) || !ValidAt(n)) continue;
                if (n != goal && TileAt(n) != TileValue.Empty) continue;
                prev[n] = c;
                q.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(goal)) return null;
        var path = new List<Vector2Int>();
        for (var c = goal; c != start; c = prev[c]) path.Add(c);
        path.Reverse();
        return path;
    }

    // "" if the path goes from next to start to the goal in single steps and enters no occupied tile but the goal; else the first fault.
    private string Ks3PathFault(Vector2Int start, Vector2Int goal, List<Vector2Int> path) {
        if (path == null) return "kein Weg";
        var prev = start;
        for (int i = 0; i < path.Count; i++) {
            var t = path[i];
            if (Mathf.Abs(t.x - prev.x) + Mathf.Abs(t.y - prev.y) != 1) return "Sprung " + ToOld(prev) + " -> " + ToOld(t);
            if (t != goal && TileAt(t) != TileValue.Empty) return "belegt/Wand " + ToOld(t) + " " + TileAt(t);
            prev = t;
        }
        return prev == goal ? "" : "endet auf " + ToOld(prev);
    }

    private string Ks3Old(List<Vector2Int> path) {
        return path == null ? "null" : string.Join(" ", path.Select(t => { var o = ToOld(t); return o.x + "," + o.y; }));
    }

    private static int Ks3Len(List<Vector2Int> path) {
        return path == null ? -1 : path.Count;
    }

    // The known bug before 3b: A* built its nodes before the figures and walked through the training dummy on the road.
    private IEnumerator KS3PuppetPath() {
        yield return Frames(2);
        var pf = FindAnyObjectByType<PathfindingScript>();
        var dummy = FindObjectsByType<EnemyController>(FindObjectsSortMode.None).First(e => e.GetEntityName() == "Dummie");
        var start = P.GetXY();
        var goal = Old(22, 25); // two tiles behind the dummy on the same row: the straight line runs through it
        Check("KS3 A* Puppe: Spieler auf (18,25), Puppe auf (20,25), Ziel (22,25) frei", start == OwStart && dummy.GetXY() == Old(20, 25) && TileAt(goal) == TileValue.Empty,
            ToOld(start) + " " + ToOld(dummy.GetXY()) + " " + TileAt(goal));
        var path = pf.FindPath(start, goal);
        var bfs = Ks3Bfs(start, goal);
        Debug.Log("[PLAYTEST] KS3 A* Puppe: Weg (alte Indizes) " + Ks3Old(path) + ", expandiert " + pf.LastExpanded + ", Fenster " + pf.LastWindow);
        Check("KS3 A* Puppe: Weg gefunden, so lang wie die Breitensuche", path != null && bfs != null && path.Count == bfs.Count, "astar=" + Ks3Len(path) + " bfs=" + Ks3Len(bfs));
        Check("KS3 A* Puppe: Umweg um die Puppe (länger als die Luftlinie 4, Puppenfeld nicht im Weg)", path != null && path.Count > 4 && !path.Contains(dummy.GetXY()), Ks3Old(path));
        string fault = Ks3PathFault(start, goal, path);
        Check("KS3 A* Puppe: Weg zusammenhängend, betritt kein belegtes Feld", fault == "", fault);
        // The target itself may be occupied (an enemy's target is the player).
        var toDummy = pf.FindPath(start, dummy.GetXY());
        string faultDummy = Ks3PathFault(start, dummy.GetXY(), toDummy);
        Check("KS3 A* Puppe: belegtes Ziel erlaubt (Weg endet auf der Puppe, so lang wie die BFS)", faultDummy == "" && Ks3Len(toDummy) == Ks3Len(Ks3Bfs(start, dummy.GetXY())),
            faultDummy + " " + Ks3Old(toDummy));
        var again = pf.FindPath(start, goal);
        Check("KS3 A* Puppe: gleiche Eingabe, gleicher Weg", path != null && again != null && again.SequenceEqual(path), Ks3Old(again));
    }

    private IEnumerator KS3BorderPath() {
        yield return Frames(2);
        var pf = FindAnyObjectByType<PathfindingScript>();
        // Road east over x 31/32 (chunk x 0 -> 1), path south over world y 31/32 (chunk y 0 -> 1; the runtime build puts the region
        // OpenWorld at chunk (0, 0), before step 4 the leg (17,14) -> (17,19) crossed world y -33/-32 of the baked scene).
        var legs = new[] { new { a = Old(28, 25), b = Old(36, 25), label = "x 31/32" }, new { a = Old(17, 29), b = Old(17, 34), label = "y 31/32" } };
        foreach (var leg in legs) {
            var path = pf.FindPath(leg.a, leg.b);
            var bfs = Ks3Bfs(leg.a, leg.b);
            Check("KS3 A* Chunkgrenze " + leg.label + ": Weg gefunden, so lang wie die Breitensuche", path != null && bfs != null && path.Count == bfs.Count,
                "astar=" + Ks3Len(path) + " bfs=" + Ks3Len(bfs) + " " + Ks3Old(path));
            int crossings = 0;
            if (path != null) {
                var prev = leg.a;
                foreach (var t in path) {
                    if (new WorldPos(t.x, t.y).Chunk != new WorldPos(prev.x, prev.y).Chunk) crossings++;
                    prev = t;
                }
            }
            string fault = Ks3PathFault(leg.a, leg.b, path);
            Check("KS3 A* Chunkgrenze " + leg.label + ": Weg geht über die Grenze (" + new WorldPos(leg.a.x, leg.a.y).Chunk + " -> " + new WorldPos(leg.b.x, leg.b.y).Chunk + "), zusammenhängend",
                crossings == 1 && fault == "", "Wechsel=" + crossings + " " + fault);
        }
    }

    private IEnumerator KS3Budget() {
        yield return Frames(2);
        var pf = FindAnyObjectByType<PathfindingScript>();
        var start = P.GetXY();

        // (1) Unreachable: a free tile walled in for this check (its empty neighbours become obstacles, then back).
        var island = Ks3FreeNear(Old(30, 33));
        var walled = new List<Vector2Int>();
        foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) {
            var n = island + d;
            if (TileAt(n) == TileValue.Empty) {
                GC.SetTile(n.x, n.y, TileValue.Obstacle);
                walled.Add(n);
            }
        }
        var sw = Stopwatch.StartNew();
        var none = pf.FindPath(start, island);
        sw.Stop();
        int expanded = pf.LastExpanded, area = pf.LastWindow.width * pf.LastWindow.height;
        var bfsNone = Ks3Bfs(start, island);
        foreach (var n in walled) GC.SetTile(n.x, n.y, TileValue.Empty);
        Debug.Log("[PLAYTEST] KS3 A* Budget: eingeschlossenes Ziel " + ToOld(island) + ", expandiert " + expanded + " von " + area + " Feldern des Fensters " + pf.LastWindow + ", "
            + sw.Elapsed.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture) + " ms");
        Check("KS3 A* Budget: unerreichbares Ziel -> kein Weg (null), die BFS findet auch keinen", none == null && bfsNone == null && walled.Count > 0, "astar=" + Ks3Len(none) + " bfs=" + Ks3Len(bfsNone));
        Check("KS3 A* Budget: Suche bleibt im Fenster (expandiert <= Fensterfläche) und hängt nicht (< 50 ms)", expanded > 0 && expanded <= area && sw.Elapsed.TotalMilliseconds < 50,
            "expandiert=" + expanded + " Fläche=" + area + " ms=" + sw.Elapsed.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture));

        // (2) The budget stops a search that would find its target: one expansion short gives null, the exact need the same path.
        var far = Old(36, 25);
        var full = pf.FindPath(start, far);
        int needed = pf.LastExpanded;
        var cut = pf.FindPath(start, far, PathfindingScript.DefaultMargin, needed - 1);
        int cutExpanded = pf.LastExpanded;
        Check("KS3 A* Budget: Budget eins unter Bedarf -> null, genau so viele Felder expandiert", full != null && cut == null && cutExpanded == needed - 1,
            "Bedarf=" + needed + " expandiert=" + cutExpanded + " Weg=" + Ks3Len(cut));
        var exact = pf.FindPath(start, far, PathfindingScript.DefaultMargin, needed);
        Check("KS3 A* Budget: Budget = Bedarf -> derselbe Weg wie ohne Budget", full != null && exact != null && exact.SequenceEqual(full), Ks3Len(full) + " / " + Ks3Len(exact));
    }

    // The A* before 3b, rebuilt as it was (linear open list, first entry with the lowest f, then h; neighbours south, east,
    // north, west), but with the walk rule of 3b and without a window: the reference for "equal paths stay the same".
    private List<Vector2Int> Ks3OldAStar(Vector2Int start, Vector2Int target) {
        if (!ValidAt(target) || TileAt(target) == TileValue.Obstacle) return null;
        var dirs = new[] { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };
        int H(Vector2Int t) { return Mathf.Abs(t.x - target.x) + Mathf.Abs(t.y - target.y); }
        var open = new List<Vector2Int> { start };
        var closed = new HashSet<Vector2Int>();
        var g = new Dictionary<Vector2Int, int> { [start] = 0 };
        var parent = new Dictionary<Vector2Int, Vector2Int>();
        while (open.Count > 0) {
            var cur = open[0];
            for (int i = 1; i < open.Count; i++) {
                var o = open[i];
                int fo = g[o] + H(o), fc = g[cur] + H(cur);
                if (fo < fc || (fo == fc && H(o) < H(cur))) cur = o;
            }
            if (cur == target) {
                var path = new List<Vector2Int>();
                for (var c = target; c != start; c = parent[c]) path.Add(c);
                path.Reverse();
                return path;
            }
            open.Remove(cur);
            closed.Add(cur);
            foreach (var d in dirs) {
                var n = cur + d;
                if (!ValidAt(n) || closed.Contains(n)) continue;
                if (n != target && TileAt(n) != TileValue.Empty) continue;
                int cost = g[cur] + 1;
                bool inOpen = open.Contains(n);
                if (!inOpen || cost < g[n]) {
                    g[n] = cost;
                    parent[n] = cur;
                    if (!inOpen) open.Add(n);
                }
            }
        }
        return null;
    }

    // Heap and window must not change which of several shortest paths comes out: 300 fixed pseudo-random pairs.
    private IEnumerator KS3SameAsOld() {
        yield return Frames(2);
        var pf = FindAnyObjectByType<PathfindingScript>();
        var b = GC.GetMapBounds();
        var rnd = new System.Random(3);
        int pairs = 0, found = 0, differ = 0, longer = 0, cut = 0, badCut = 0;
        string firstDiff = "", firstLonger = "", firstCut = "", firstBadCut = "";
        double newMs = 0, oldMs = 0;
        while (pairs < 300) {
            var a = new Vector2Int(rnd.Next(b.xMin, b.xMax), rnd.Next(b.yMin, b.yMax));
            var t = a + new Vector2Int(rnd.Next(-12, 13), rnd.Next(-12, 13));
            if (a == t || !ValidAt(a) || !ValidAt(t) || TileAt(a) != TileValue.Empty || TileAt(t) == TileValue.Obstacle) continue;
            pairs++;
            var sw = Stopwatch.StartNew();
            var now = pf.FindPath(a, t);
            newMs += sw.Elapsed.TotalMilliseconds;
            sw.Restart();
            var old = Ks3OldAStar(a, t);
            oldMs += sw.Elapsed.TotalMilliseconds;
            var bfs = Ks3Bfs(a, t);
            var window = pf.LastWindow;
            // Inside the window the old path is a candidate for the new search too, so both must pick the same one.
            // A path that leaves the window (detour around the lake) is not searched any more: no path or a longer one, by design.
            if (old != null && !old.All(p => window.Contains(p))) {
                cut++;
                string fault = now == null ? "" : Ks3PathFault(a, t, now);
                if (now != null && (fault != "" || now.Count < old.Count) && badCut++ == 0) firstBadCut = ToOld(a) + " -> " + ToOld(t) + ": " + fault + " " + Ks3Len(now) + "/" + old.Count;
                if (cut == 1) firstCut = ToOld(a) + " -> " + ToOld(t) + ": alt " + old.Count + " Felder, neu " + Ks3Len(now);
                continue;
            }
            if (now != null) found++;
            bool same = (now == null && old == null) || (now != null && old != null && now.SequenceEqual(old));
            if (!same && differ++ == 0) firstDiff = ToOld(a) + " -> " + ToOld(t) + ": neu " + Ks3Old(now) + " | alt " + Ks3Old(old);
            if (Ks3Len(now) != Ks3Len(bfs) && longer++ == 0) firstLonger = ToOld(a) + " -> " + ToOld(t) + ": astar=" + Ks3Len(now) + " bfs=" + Ks3Len(bfs);
        }
        string inv(double v) { return v.ToString("F3", CultureInfo.InvariantCulture); }
        Debug.Log("[PLAYTEST] KS3 A* wie der alte: " + pairs + " Paare, " + found + " mit Weg im Fenster, " + cut + " mit altem Weg aus dem Fenster heraus (" + firstCut + "), Zeit neu "
            + inv(newMs) + " ms, alt (Liste, ohne Fenster) " + inv(oldMs) + " ms");
        Check("KS3 A* wie der alte A*: gleicher Weg bei allen Paaren, deren alter Weg im Fenster liegt (Tie-Break f, h, Reihenfolge)", differ == 0 && found > 150,
            differ + " verschieden, " + found + " mit Weg " + firstDiff);
        Check("KS3 A* wie der alte A*: jede Länge im Fenster wie die Breitensuche", longer == 0, longer + " abweichend " + firstLonger);
        Check("KS3 A* wie der alte A*: alter Weg aus dem Fenster heraus -> neu kein Weg oder ein gültiger, nicht kürzerer (" + cut + " Paare)", badCut == 0, firstBadCut);
    }

    // ---- 3b: enemy registers per chunk ----

    // "" if every living enemy stands in exactly one register, the one of its tile's chunk, and the registers hold nothing else.
    private string Ks3RegisterFault(out int living, out int registered) {
        var alive = FindObjectsByType<EnemyController>(FindObjectsSortMode.None).Where(e => e.GetIsAlive()).ToList();
        living = alive.Count;
        registered = GC.World.Chunks.Sum(c => c.Enemies.Count);
        foreach (var e in alive) {
            int inRegisters = GC.World.Chunks.Count(c => c.Enemies.Contains(e));
            var chunk = GC.World.ChunkOfEnemy(e);
            var own = new WorldPos(e.GetXY().x, e.GetXY().y).Chunk;
            if (inRegisters != 1 || chunk == null || chunk.Coord != own) return e.name + " in " + inRegisters + " Registern, Register " + (chunk == null ? "null" : chunk.Coord.ToString()) + ", Feld in " + own;
        }
        if (registered != living) return "Register " + registered + " != lebende " + living;
        if (GC.Enemies.Count() != living) return "GC.Enemies " + GC.Enemies.Count() + " != lebende " + living;
        return "";
    }

    private IEnumerator KS3Registers() {
        yield return Frames(2);
        int living, registered;
        string fault = Ks3RegisterFault(out living, out registered);
        string spread = string.Join(" ", GC.World.Chunks.Where(c => c.Enemies.Count > 0).Select(c => c.Coord + ":" + c.Enemies.Count));
        Debug.Log("[PLAYTEST] KS3 Register am Start: " + registered + " Gegner in " + GC.World.Chunks.Count(c => c.Enemies.Count > 0) + " Chunks (" + spread + ")");
        Check("KS3 Register am Start: jeder lebende Gegner in genau einem Register (dem seines Chunks), Summe = lebende", fault == "" && living > 0, fault + " lebende=" + living);
        // Turn order = the order the GameController found the enemies in (as enemyList before 3b).
        var sceneOrder = GameObject.FindGameObjectsWithTag("Enemy").Select(g => g.GetComponent<EnemyController>()).Where(e => e != null).ToList();
        Check("KS3 Register: Zugreihenfolge = Reihenfolge der Szene (wie enemyList)", GC.Enemies.SequenceEqual(sceneOrder),
            string.Join(",", GC.Enemies.Select(e => e.name)) + " | " + string.Join(",", sceneOrder.Select(e => e.name)));

        // A bat walks over the chunk border x 31/32 by itself (real enemy turns), towards the player on the road.
        string name = FindSpawn("Bat", Old(36, 20)).name; // runtime build: named after the world tile
        var bat = Enemy(name);
        SetF(P, "maxHealth", 100000);
        SetF(P, "health", 100000);
        TeleportEnemy(name, new Vector2Int(29, Old(0, 25).y));
        TeleportPlayerWithCamera(new Vector2Int(35, Old(0, 25).y));
        var before = GC.World.ChunkOfEnemy(bat);
        // World x 31/32 is the chunk border (before step 4 the old index x was the world x in OpenWorld, now it is one more).
        var westTile = new Vector2Int(31, Old(0, 25).y);
        var eastTile = new Vector2Int(32, Old(0, 25).y);
        var westChunk = new WorldPos(westTile.x, westTile.y).Chunk;
        var eastChunk = new WorldPos(eastTile.x, eastTile.y).Chunk;
        Check("KS3 Register: Fledermaus vor der Grenze im Register von " + westChunk, before != null && before.Coord == westChunk && GC.EnemyAt(bat.GetXY()) == bat,
            before == null ? "null" : before.Coord.ToString());
        for (int i = 0; i < 6 && bat.GetXY().x < eastTile.x; i++) {
            GC.EndPlayerTurn();
            yield return null;
        }
        var after = GC.World.ChunkOfEnemy(bat);
        bool inOld = before != null && before.Enemies.Contains(bat);
        int inRegisters = GC.World.Chunks.Count(c => c.Enemies.Contains(bat));
        Check("KS3 Register: nach dem eigenen Schritt über x 31/32 im Register von " + eastChunk + " und in keinem anderen",
            bat.GetXY() == eastTile && after != null && after.Coord == eastChunk && !inOld && inRegisters == 1 && GC.EnemyAt(bat.GetXY()) == bat,
            "Feld " + ToOld(bat.GetXY()) + " Register " + (after == null ? "null" : after.Coord.ToString()) + " im alten=" + inOld + " Register gesamt=" + inRegisters);

        // Death: out of every register; the sum follows the living.
        bat.AdjustHealth(-100000);
        yield return Frames(2);
        Check("KS3 Register: tote Fledermaus in keinem Register", !bat.GetIsAlive() && GC.World.ChunkOfEnemy(bat) == null && !GC.World.Chunks.Any(c => c.Enemies.Contains(bat)) && !GC.Enemies.Contains(bat));
        int livingAfter, registeredAfter;
        fault = Ks3RegisterFault(out livingAfter, out registeredAfter);
        Check("KS3 Register nach dem Tod: Summe aller Register = lebende Gegner (" + livingAfter + ")", fault == "" && livingAfter == living - 1 && registeredAfter == livingAfter, fault + " vorher=" + living);
    }
}
#endif
