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
// More KS3 checks (3b ...): one method per check, one line in AddWindowSteps, key "T0 KS3 <name>"; every result line is "[PLAYTEST] KS3 ...".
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
        var source = UnityEngine.Object.FindAnyObjectByType<MapSource>();
        if (source == null) throw new Exception("KS3: OpenWorld has no MapSource");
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
        // 3b: d["T0 KS3 A* um die Puppe"] = KS3PuppetPath; ...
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
}
#endif
