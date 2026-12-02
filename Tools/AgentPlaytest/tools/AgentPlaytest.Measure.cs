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
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

using Debug = UnityEngine.Debug;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// KS1 (plan "TombTrail Kartensystem", step 1): how today's technique scales with the map size. One size per run:
//   AGENT_KS_SIZE=<w>x<h> (default 80x50) AGENT_KS_MAPDIR=<dir with ks_<w>x<h>.txt from make_measure_map.py> run.sh AgentPlaytest.RunMeasure <log> noquit
// run-measure.sh does that for all sizes. 80x50 uses the real Assets/Maps/OpenWorld.txt.
// Edit mode: throwaway copy of OpenWorld, MapBuilder.Build timed, scene counted and saved. Play mode: scenario "T0 KS1 <size>".
// Every result line starts with "[PLAYTEST] KS1".
public partial class AgentPlaytest {
    private const string KsTempDir = "Assets/__AgentTemp";
    private static long ksFirstFrameTicks;

    private static string KsSize { get { return Environment.GetEnvironmentVariable("AGENT_KS_SIZE") ?? "80x50"; } }

    public static void RunMeasure() {
        string size = KsSize;
        var parts = size.Split('x');
        int w = int.Parse(parts[0]), h = int.Parse(parts[1]);
        string scenePath = KsTempDir + "/KS1_" + size + ".unity";

        TextAsset map;
        if (w == 80 && h == 50) {
            map = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Maps/OpenWorld.txt");
        } else {
            string dir = Environment.GetEnvironmentVariable("AGENT_KS_MAPDIR");
            string file = Path.Combine(dir ?? "", "ks_" + size + ".txt");
            if (!File.Exists(file)) throw new Exception("KS1: map file missing: " + file + " (make_measure_map.py)");
            string textPath = KsTempDir + "/KS1_" + size + ".txt";
            File.Copy(file, Path.Combine(Directory.GetCurrentDirectory(), textPath), true);
            AssetDatabase.ImportAsset(textPath, ImportAssetOptions.ForceSynchronousImport);
            map = AssetDatabase.LoadAssetAtPath<TextAsset>(textPath);
        }
        if (map == null) throw new Exception("KS1: map text asset not found");
        if (!AssetDatabase.CopyAsset("Assets/Scenes/OpenWorld.unity", scenePath)) throw new Exception("KS1: scene copy failed");
        var scene = EditorSceneManager.OpenScene(scenePath);
        var source = UnityEngine.Object.FindAnyObjectByType<MapSource>();
        if (source == null) throw new Exception("KS1: OpenWorld has no MapSource");
        source.map = map;

        // The build: the editor tool of the game (MapBuilder), cold, once. Memory = native plus managed, in the editor.
        long mem0 = Profiler.GetTotalAllocatedMemoryLong(), mono0 = Profiler.GetMonoUsedSizeLong();
        var sw = Stopwatch.StartNew();
        object report = KsBuild(source);
        sw.Stop();
        double buildMs = sw.Elapsed.TotalMilliseconds;
        long mem1 = Profiler.GetTotalAllocatedMemoryLong(), mono1 = Profiler.GetMonoUsedSizeLong();
        Debug.Log("[PLAYTEST] KS1 MapBuilder: " + report);

        int tiles = 0, tilemaps = 0;
        foreach (var tm in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Tilemap>(true))) {
            foreach (var cell in tm.cellBounds.allPositionsWithin) if (tm.HasTile(cell)) tiles++; // GetUsedTilesCount counts distinct tile assets, not cells
            tilemaps++;
        }
        int objects = scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<Transform>(true).Length);
        int enemies = scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<EnemyController>(true).Length);

        sw.Restart();
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("KS1: save failed");
        sw.Stop();
        long bytes = new FileInfo(scenePath).Length;

        var inv = CultureInfo.InvariantCulture;
        var info = new Dictionary<string, string> {
            { "build", buildMs.ToString("F0", inv) }, { "save", sw.Elapsed.TotalMilliseconds.ToString("F0", inv) },
            { "tiles", tiles.ToString() }, { "tilemaps", tilemaps.ToString() }, { "objects", objects.ToString() }, { "enemies", enemies.ToString() },
            { "bytes", bytes.ToString() }, { "mem0", mem0.ToString() }, { "mem1", mem1.ToString() }, { "mono0", mono0.ToString() }, { "mono1", mono1.ToString() },
        };
        Environment.SetEnvironmentVariable("AGENT_KS_BUILD", string.Join(";", info.Select(kv => kv.Key + "=" + kv.Value)));
        Environment.SetEnvironmentVariable("AGENT_KS", "1");
        Environment.SetEnvironmentVariable("AGENT_KS_SCENE", scenePath);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "KS1");
        Environment.SetEnvironmentVariable("AGENT_KS_PLAY", DateTime.UtcNow.Ticks.ToString());
        EditorApplication.isPlaying = true;
    }

    private static object KsBuild(MapSource source) {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("MapBuilder")).FirstOrDefault(t => t != null);
        if (type == null) throw new Exception("MapBuilder not found in any assembly");
        try {
            return type.GetMethod("Build", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { source });
        } catch (TargetInvocationException e) {
            throw e.InnerException ?? e;
        }
    }

    // Stamps the first frame of the play session: after Awake and Start of the scene that was open when Play began.
    private class KsStamp : MonoBehaviour {
        private void Update() {
            if (ksFirstFrameTicks == 0) ksFirstFrameTicks = DateTime.UtcNow.Ticks;
            Destroy(gameObject);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void KsBoot() {
        if (Environment.GetEnvironmentVariable("AGENT_KS") != "1") return;
        new GameObject("KsStamp").AddComponent<KsStamp>();
    }

    private void AddMeasureSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (Environment.GetEnvironmentVariable("AGENT_KS") != "1") return;
        d["T0 KS1 " + KsSize] = KS1Measure; // "T0" prefix: the framework leaves Bat (2) alone
    }

    private static Dictionary<string, string> KsInfo() {
        return (Environment.GetEnvironmentVariable("AGENT_KS_BUILD") ?? "").Split(';').Where(s => s.Contains("=")).ToDictionary(s => s.Split('=')[0], s => s.Split('=')[1]);
    }

    private static string Mb(long bytes) {
        return (bytes / 1048576.0).ToString("F1", CultureInfo.InvariantCulture) + " MB";
    }

    private static string Ms(double ms) {
        return ms.ToString("F1", CultureInfo.InvariantCulture) + " ms";
    }

    private IEnumerator KS1Measure() {
        string size = KsSize;
        var info = KsInfo();
        var inv = CultureInfo.InvariantCulture;
        var parts = size.Split('x');
        var expected = new Vector2Int(int.Parse(parts[0]), int.Parse(parts[1]));
        string path = Environment.GetEnvironmentVariable("AGENT_KS_SCENE");

        // Play pressed -> first frame of the opened scene (domain reload, scene load, all Awake/Start incl. PrintTilesArray).
        double playToFrame = ksFirstFrameTicks == 0 ? -1 : (ksFirstFrameTicks - long.Parse(Environment.GetEnvironmentVariable("AGENT_KS_PLAY"))) / (double)TimeSpan.TicksPerMillisecond;

        // Scene start -> first turn: load the scene again (the framework just loaded Level1), Awake/Start, then one real key press.
        GameSession.Reset();
        long memA = Profiler.GetTotalAllocatedMemoryLong(), monoA = Profiler.GetMonoUsedSizeLong();
        var sw = Stopwatch.StartNew();
        var loading = EditorSceneManager.LoadSceneInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
        while (!loading.isLoaded) yield return null;
        double loadMs = sw.Elapsed.TotalMilliseconds;
        yield return null; // first frame: every Start (GameController.GetObstaclesFromGrid, PrintTilesArray, A* nodes, fog)
        double startedMs = sw.Elapsed.TotalMilliseconds;
        long memB = Profiler.GetTotalAllocatedMemoryLong(), monoB = Profiler.GetMonoUsedSizeLong();
        var mapSize = GC.getMapSize();
        Check("KS1 " + size + ": Karte " + expected.x + "x" + expected.y, mapSize == expected, mapSize.ToString());
        var start = P.GetXY();
        yield return Press(Key.D);
        double firstTurnMs = sw.Elapsed.TotalMilliseconds;
        Check("KS1 " + size + ": erster Zug bewegt den Spieler", P.GetXY() == start + Vector2Int.right, P.GetXY().ToString());
        yield return Press(Key.A);

        // PrintTilesArray cannot be skipped without a change in GameController.Start (public, result unused, only the cost):
        // timed on its own, so "Start without it" is first turn minus this.
        var swp = Stopwatch.StartNew();
        GC.PrintTilesArray();
        swp.Stop();
        double printMs = swp.Elapsed.TotalMilliseconds;

        // Player turn: ten moves by key (3 frames each, fog, enemies), like MeasureTurns.
        int round = GC.GetRoundNumber();
        sw.Restart();
        for (int i = 0; i < 10; i++) {
            yield return Press(Key.D);
            yield return Press(Key.A);
        }
        sw.Stop();
        double turnMs = sw.Elapsed.TotalMilliseconds / 20.0;
        Check("KS1 " + size + ": zwanzig Züge gezählt", GC.GetRoundNumber() == round + 20 && P.GetXY() == start, "Runde " + GC.GetRoundNumber() + " " + P.GetXY());

        // Enemy turn at the start: every enemy of the map is visited, only those in view act.
        var enemyList = (GameObject[])F(GC, "enemyList");
        int enemyCount = enemyList.Count(e => e != null);
        sw.Restart();
        for (int i = 0; i < 10; i++) GC.EndPlayerTurn();
        sw.Stop();
        double enemyMs = sw.Elapsed.TotalMilliseconds / 10.0;
        // The same with a bat in view that walks towards the player: A* over the whole node array (as OW5, positions of the first map block).
        TeleportPlayerWithCamera(new Vector2Int(36, 27));
        SetF(P, "maxHealth", 100000);
        SetF(P, "health", 100000);
        var bat = GameObject.Find("Bat (36,20)");
        double batMs = -1;
        if (bat != null) {
            var swb = Stopwatch.StartNew();
            for (int i = 0; i < 6; i++) GC.EndPlayerTurn();
            swb.Stop();
            batMs = swb.Elapsed.TotalMilliseconds / 6.0;
            var bp = bat.GetComponent<EnemyController>().GetXY();
            Check("KS1 " + size + ": Bat in Sicht ist näher gekommen", GC.GetDistanceToTile(36, 27, bp.x, bp.y) < 7, bp.ToString());
        }
        yield return Frames(2);
        long memC = Profiler.GetTotalAllocatedMemoryLong(), monoC = Profiler.GetMonoUsedSizeLong();
        Check("KS1 " + size + ": Gegner in der Liste", enemyCount > 0, "enemyList=" + enemyCount);

        long bytes = long.Parse(info["bytes"]);
        Debug.Log("[PLAYTEST] KS1 Karte | Bau (MapBuilder) | Kacheln / Tilemaps | GameObjects (Gegner) | Szene auf Platte | Play bis 1. Frame | Szenenstart bis Start fertig | davon PrintTilesArray allein | Szenenstart bis 1. Zug | Spielerzug (Mittel 20) | Gegnerzug (alle) | Gegnerzug mit Bat in Sicht | Speicher Bau (alloziert) | Speicher Szenenstart | Speicher am Ende");
        Debug.Log("[PLAYTEST] KS1 " + size + " | " + Ms(double.Parse(info["build"], inv)) + " | " + info["tiles"] + " / " + info["tilemaps"] + " | " + info["objects"] + " (" + info["enemies"] + ")"
            + " | " + Mb(bytes) + " | " + (playToFrame < 0 ? "n/a (kein Stempel)" : Ms(playToFrame)) + " | " + Ms(startedMs) + " (Laden " + Ms(loadMs) + ")"
            + " | " + Ms(printMs) + " | " + Ms(firstTurnMs) + " | " + Ms(turnMs) + " | " + Ms(enemyMs) + " (" + enemyCount + " Gegner, 10 Runden)"
            + " | " + (batMs < 0 ? "n/a (Bat (36,20) fehlt)" : Ms(batMs)) + " | " + KsDelta(long.Parse(info["mem0"]), long.Parse(info["mem1"]), long.Parse(info["mono0"]), long.Parse(info["mono1"]))
            + " | " + KsDelta(memA, memB, monoA, monoB) + " | " + KsDelta(memB, memC, monoB, monoC));
        Debug.Log("[PLAYTEST] KS1 " + size + " Bau: " + Ms(double.Parse(info["build"], inv)) + ", Speichern der Szene " + info["save"] + " ms");
        Debug.Log("[PLAYTEST] KS1 " + size + " Zugdauer Spielerzug: " + Ms(turnMs) + " je Zug mit Tastendruck (3 Frames, Nebel, Gegner)");
        Debug.Log("[PLAYTEST] KS1 " + size + " Gegnerzug: " + Ms(enemyMs) + " für alle " + enemyCount + " Gegner einer Runde am Start, " + (batMs < 0 ? "n/a" : Ms(batMs)) + " mit Bat in Sicht (A*)");
        Debug.Log("[PLAYTEST] KS1 " + size + " PrintTilesArray: " + Ms(printMs) + " allein gemessen (nicht umgehbar ohne Änderung an GameController.Start); Szenenstart ohne es etwa " + Ms(startedMs - printMs));
        Debug.Log("[PLAYTEST] KS1 " + size + " Bildrate: n/a (Batchmode ohne Rendering, keine Game-View); misst Luke im Editor");
        Debug.Log("[PLAYTEST] KS1 " + size + " Speicher: Profiler.GetTotalAllocatedMemoryLong (nativ + verwaltet, im Editor, enthält Editor-Anteile) vor/nach Bau " + Mb(long.Parse(info["mem0"])) + " -> " + Mb(long.Parse(info["mem1"])) + ", vor/nach Szenenstart " + Mb(memA) + " -> " + Mb(memB) + ", nach den Zügen " + Mb(memC));
    }

    private static string KsDelta(long mem0, long mem1, long mono0, long mono1) {
        return Mb(mem0) + " -> " + Mb(mem1) + " (" + (mem1 >= mem0 ? "+" : "") + Mb(mem1 - mem0) + ", verwaltet " + (mono1 >= mono0 ? "+" : "") + Mb(mono1 - mono0) + ")";
    }
}
#endif
