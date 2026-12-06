#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Plan "TombTrail Kartensystem", step 4: KS4 compares the runtime build of OpenWorld (WorldBuilder, Play mode) tile by
// tile with the editor map. run-locked.sh AgentPlaytest.RunRuntimeBuild <logname> noquit (filter KS4, keys "T0 KS4 ...").
//
// Edit mode, before Play:
// - "Editor-Karte": OpenWorld as the MapBuilder bakes it (old way, MapSource): a throwaway copy whose WorldBuilder is swapped
//   for a MapSource and baked; a scene that still has its MapSource (before the conversion) is read as saved.
// - "Vorschau": the MapBuilder preview of the WorldBuilder (same code as Play mode) in a throwaway copy.
// - The saved OpenWorld holds no tiles and no spawns.
// Both maps go to Temp/ks4_*.txt as lines "<layer>|<col>,<row>|<what>" in text coordinates of the region (col, row of
// OpenWorld.txt; the terrain view uses the corner north-west of text tile (col, row)). Layers: Floor, Obstacles,
// TerrainView, ObstacleView (tile asset), Spawn (prefab), Figure (player and villagers by name).
// Play mode: the same record of the loaded OpenWorld, compared line by line with both files; build time in the log.
//
// Since the MapBuilder paints with the same code as the WorldBuilder, the fresh bake alone cannot catch a fault of that
// shared code. Tools/AgentPlaytest/ks4_reference.txt therefore holds count and SHA-256 per layer of the old editor map:
// OpenWorld.unity as the old MapBuilder (own reading and Wang code) saved it in commit 9317a37. Written once by
// WriteKs4Reference (README, KS4); a changed map text or legend needs a new reference on purpose.
public partial class AgentPlaytest {
    private const string Ks4EditorScene = KsTempDir + "/KS4_editor.unity";
    private const string Ks4PreviewScene = KsTempDir + "/KS4_preview.unity";
    private const string Ks4RuntimeScene = KsTempDir + "/KS4_runtime.unity";
    private const string Ks4EditorFile = "Temp/ks4_editor.txt";
    private const string Ks4PreviewFile = "Temp/ks4_preview.txt";
    private const string Ks4InfoFile = "Temp/ks4_info.txt";
    private const string Ks4ReferenceFile = "Tools/AgentPlaytest/ks4_reference.txt";
    private static readonly string[] Ks4Layers = { "Floor", "Obstacles", WorldPainter.TerrainViewName, WorldPainter.ObstacleViewName, "Spawn", "Figure" };

    /// <summary>
    /// Writes the reference of the old editor map: opens the baked scene AGENT_KS4_REF_SCENE (OpenWorld.unity of commit
    /// 9317a37, copied into Assets/__AgentTemp), records it like the editor map and stores count and hash per layer.
    /// </summary>
    public static void WriteKs4Reference() {
        string path = Environment.GetEnvironmentVariable("AGENT_KS4_REF_SCENE");
        if (string.IsNullOrEmpty(path)) throw new Exception("KS4 reference: AGENT_KS4_REF_SCENE is not set");
        EditorSceneManager.OpenScene(path);
        var source = UnityEngine.Object.FindAnyObjectByType<MapSource>();
        if (source == null || UnityEngine.Object.FindAnyObjectByType<WorldBuilder>() != null) throw new Exception("KS4 reference: a baked OpenWorld (MapSource, no WorldBuilder) expected");
        string[] rows = MapText.ParseRows(source.map.text);
        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var record = Ks4Record(WorldPos.FromUnity(floor.GetCellCenterWorld(new Vector3Int(0, rows.Length - 1, 0))), true);
        var lines = new List<string> {
            "// KS4 reference (plan Kartensystem step 4): the old editor map, " + path + " = OpenWorld.unity of commit 9317a37, " + rows[0].Length + "x" + rows.Length,
            "// layer|lines|SHA-256 of the sorted lines \"<layer>|<col>,<row>|<what>\" joined by \\n (AgentPlaytest.RuntimeBuild.cs, Ks4Record)",
        };
        foreach (var layer in Ks4Layers) {
            var part = record.Where(l => l.StartsWith(layer + "|")).ToList();
            lines.Add(layer + "|" + part.Count + "|" + Ks4Hash(part));
        }
        File.WriteAllLines(Ks4ReferenceFile, lines.ToArray());
        Debug.Log("[TOOL] KS4 reference written: " + string.Join(" ; ", lines.Skip(2)));
    }

    private static string Ks4Hash(IEnumerable<string> lines) {
        using (var sha = System.Security.Cryptography.SHA256.Create()) {
            byte[] hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", lines)));
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }
    }

    public static void RunRuntimeBuild() {
        var info = new List<string>();
        // 1. The saved scene: no painted tiles, no spawns, a WorldBuilder.
        EditorSceneManager.OpenScene(OpenWorldScene);
        int savedTiles = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None).Sum(t => Ks4CellCount(t));
        var savedRoot = GameObject.Find(WorldBuilder.SpawnRootName);
        bool runtime = UnityEngine.Object.FindAnyObjectByType<WorldBuilder>() != null;
        info.Add("saved|" + savedTiles + "|" + (savedRoot == null ? -1 : savedRoot.transform.childCount) + "|" + runtime + "|" + new FileInfo(OpenWorldScene).Length);

        // 2. Editor map: the MapBuilder's bake.
        if (!AssetDatabase.CopyAsset(OpenWorldScene, Ks4EditorScene)) throw new Exception("KS4: scene copy failed");
        var scene = EditorSceneManager.OpenScene(Ks4EditorScene);
        bool alreadyBaked = UnityEngine.Object.FindAnyObjectByType<MapSource>() != null;
        var source = AgentSceneTool.LegacyMapSource();
        string[] rows = MapText.ParseRows(source.map.text);
        if (!alreadyBaked) KsBuild(source);
        info.Add("editor|" + (alreadyBaked ? "gespeicherte Szene (vor der Umstellung)" : "MapBuilder-Bake einer Kopie"));
        // Text (0, 0) of a baked scene: cell (0, height - 1), as MapBuilder.Build places it.
        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        WorldPos bakedOrigin = WorldPos.FromUnity(floor.GetCellCenterWorld(new Vector3Int(0, rows.Length - 1, 0)));
        File.WriteAllLines(Ks4EditorFile, Ks4Record(bakedOrigin, true).ToArray());
        EditorSceneManager.SaveScene(scene);

        // 3. Preview of the WorldBuilder in the editor (MapBuilder.Preview).
        if (runtime) {
            if (!AssetDatabase.CopyAsset(OpenWorldScene, Ks4PreviewScene)) throw new Exception("KS4: scene copy failed");
            var previewScene = EditorSceneManager.OpenScene(Ks4PreviewScene);
            var builder = UnityEngine.Object.FindAnyObjectByType<WorldBuilder>();
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("MapBuilder")).FirstOrDefault(t => t != null);
            var report = (WorldBuilder.Report)type.GetMethod("Preview", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { builder });
            File.WriteAllLines(Ks4PreviewFile, Ks4Record(Ks4RegionOrigin(builder), false).ToArray());
            info.Add("preview|" + report);
            EditorSceneManager.SaveScene(previewScene); // saving removes the preview again (MapPreviewCleaner)
        } else {
            File.WriteAllLines(Ks4PreviewFile, new string[0]);
        }
        File.WriteAllLines(Ks4InfoFile, info.ToArray());

        // Before the conversion (OpenWorld still baked) a converted throwaway copy plays instead: proves the runtime build
        // against the map the old MapBuilder saved.
        string playScene = OpenWorldScene;
        if (!runtime) {
            playScene = Ks4RuntimeScene;
            if (!AssetDatabase.CopyAsset(OpenWorldScene, playScene)) throw new Exception("KS4: scene copy failed");
            var copy = EditorSceneManager.OpenScene(playScene);
            AgentSceneTool.SetUpWorldBuilder();
            EditorSceneManager.SaveScene(copy);
        }
        Environment.SetEnvironmentVariable("AGENT_SCENE", playScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "KS4");
        EditorSceneManager.OpenScene(playScene);
        EditorApplication.isPlaying = true;
    }

    private void AddRuntimeBuildSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!(Environment.GetEnvironmentVariable("AGENT_ONLY") ?? "").Contains("KS4")) return;
        d["T0 KS4 Szene ohne Kacheln"] = KS4SavedScene;
        d["T0 KS4 Laufzeit = Editor-Karte"] = KS4Compare;
        d["T0 KS4 Bauzeit"] = KS4BuildTime;
    }

    private static WorldPos Ks4RegionOrigin(WorldBuilder builder) {
        return builder.definition.FindLevel(builder.level).regions[0].Origin;
    }

    private static int Ks4CellCount(Tilemap t) {
        int n = 0;
        foreach (var c in t.cellBounds.allPositionsWithin) if (t.HasTile(c)) n++;
        return n;
    }

    // Every tile of the four map tilemaps, every spawn, the player and the villagers, in text coordinates of the region.
    // Baked scenes keep the old tile index in the figures' fields (text col + 1, row); runtime scenes keep world tiles.
    private static List<string> Ks4Record(WorldPos textOrigin, bool oldIndex) {
        var lines = new List<string>();
        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        foreach (var tilemap in floor.transform.parent.GetComponentsInChildren<Tilemap>(true)) {
            string layer = tilemap.CompareTag("FloorTilemap") ? "Floor" : tilemap.CompareTag("Walls") ? "Obstacles" : tilemap.name;
            if (layer != "Floor" && layer != "Obstacles" && layer != WorldPainter.TerrainViewName && layer != WorldPainter.ObstacleViewName) continue;
            bool corner = layer == WorldPainter.TerrainViewName;
            foreach (var cell in tilemap.cellBounds.allPositionsWithin) {
                var tile = tilemap.GetTile(cell);
                if (tile == null) continue;
                Vector3 c = tilemap.GetCellCenterWorld(cell);
                // A corner sits between four tiles: corner (x, y) lies at Unity (x - 0.5, 0.5 - y).
                var world = corner ? new WorldPos(Mathf.RoundToInt(c.x + 0.5f), Mathf.RoundToInt(0.5f - c.y)) : WorldPos.FromUnity(c);
                lines.Add(layer + "|" + ( world.x - textOrigin.x ) + "," + ( world.y - textOrigin.y ) + "|" + AssetDatabase.GetAssetPath(tile) + ":" + tile.name);
            }
        }
        var root = GameObject.Find(WorldBuilder.SpawnRootName);
        if (root != null) {
            foreach (Transform child in root.transform) {
                // Step 5: villagers are spawns now. They stay in the "Figure" layer under their old scene names, so the layer still
                // compares with the reference of the old editor map (a Figure line below), not with the spawns of that map.
                if (child.GetComponent<NpcController>() != null) continue;
                var t = Ks4TileOf(child.gameObject, textOrigin, oldIndex);
                string prefab = child.name.Substring(0, child.name.LastIndexOf(" ("));
                string kind = child.GetComponent<SceneExit>() != null ? "Exit" : child.GetComponent<EnemyController>() != null ? "Enemy:" + child.GetComponent<EnemyController>().GetEntityName() : "?";
                lines.Add("Spawn|" + t + "|" + prefab + "|" + kind);
            }
        }
        lines.Add("Figure|" + Ks4TileOf(GameObject.FindGameObjectWithTag("Player"), textOrigin, oldIndex) + "|Player");
        foreach (var npc in UnityEngine.Object.FindObjectsByType<NpcController>(FindObjectsSortMode.None)) {
            lines.Add("Figure|" + Ks4TileOf(npc.gameObject, textOrigin, oldIndex) + "|" + Ks4OldNpcName(npc));
        }
        lines.Sort(StringComparer.Ordinal);
        return lines;
    }

    // The scene object names of the villagers in the old editor map (9317a37); the spawns carry the prefab name and tile, the id is stable.
    private static string Ks4OldNpcName(NpcController npc) {
        switch (npc.NpcId) {
            case "oswin": return "Villager";
            case "fenn": return "Traveler";
            case "wenna": return "Wenna";
            case "bram": return "Bram";
            case "tamsin": return "Tamsin";
            default: return npc.NpcId;
        }
    }

    private static string Ks4TileOf(GameObject go, WorldPos textOrigin, bool oldIndex) {
        foreach (var component in go.GetComponents<MonoBehaviour>()) {
            for (var type = component.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType) {
                var fx = type.GetField("x", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                var fy = type.GetField("y", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (fx == null || fy == null || fx.FieldType != typeof(int)) continue;
                int x = (int)fx.GetValue(component), y = (int)fy.GetValue(component);
                // SceneExit converts lazily: in Play mode its fields still hold what the build wrote (world tiles here).
                return oldIndex ? ( x - 1 ) + "," + y : ( x - textOrigin.x ) + "," + ( y - textOrigin.y );
            }
        }
        return "?";
    }

    private IEnumerator KS4SavedScene() {
        yield return null;
        var info = File.ReadAllLines(Ks4InfoFile);
        var saved = info.First(l => l.StartsWith("saved|")).Split('|');
        Debug.Log("[PLAYTEST] KS4 Szene: " + saved[1] + " Kacheln, " + saved[2] + " Spawns, WorldBuilder " + saved[3] + ", Datei " + saved[4] + " Byte");
        Debug.Log("[PLAYTEST] KS4 Editor-Karte: " + info.First(l => l.StartsWith("editor|")).Substring(7));
        Check("KS4 OpenWorld baut zur Laufzeit (WorldBuilder auf dem Grid)", saved[3] == "True" && WorldBuilder.BuildsSceneOf(GC.gameObject), "gespeicherte Szene " + saved[3] + ", gespielt " + SceneManager.GetActiveScene().path);
        Check("KS4 Gespeicherte Szene ohne Kacheln", saved[1] == "0", saved[1]);
        Check("KS4 Gespeicherte Szene ohne Spawns (MapSpawns leer)", saved[2] == "0", saved[2]);
        Check("KS4 GameController übernimmt die Karte des WorldBuilder", GC.World == WorldBuilder.Current.World);
    }

    private IEnumerator KS4Compare() {
        yield return null;
        var builder = WorldBuilder.Current;
        var runtime = Ks4Record(Ks4RegionOrigin(builder), false);
        var editor = File.ReadAllLines(Ks4EditorFile).ToList();
        var preview = File.ReadAllLines(Ks4PreviewFile).ToList();
        // The old editor map (commit 9317a37): count and hash per layer, see WriteKs4Reference.
        var reference = File.Exists(Ks4ReferenceFile)
            ? File.ReadAllLines(Ks4ReferenceFile).Where(l => !l.StartsWith("//") && l.Contains("|")).Select(l => l.Split('|')).ToDictionary(p => p[0], p => p)
            : new Dictionary<string, string[]>();
        Check("KS4 Referenz der alten Editor-Karte da (" + Ks4ReferenceFile + ", " + Ks4Layers.Length + " Ebenen)", Ks4Layers.All(reference.ContainsKey), string.Join(",", reference.Keys));
        foreach (var layer in Ks4Layers) {
            var r = runtime.Where(l => l.StartsWith(layer + "|")).ToList();
            var e = editor.Where(l => l.StartsWith(layer + "|")).ToList();
            bool same = Ks4Diff(r, e, out string detail);
            Check("KS4 " + layer + ": Laufzeit = Editor-Karte Feld für Feld (" + e.Count + ")", e.Count > 0 && same, detail);
            if (preview.Count > 0) {
                var p = preview.Where(l => l.StartsWith(layer + "|")).ToList();
                Check("KS4 " + layer + ": Laufzeit = Vorschau im Editor (" + p.Count + ")", Ks4Diff(r, p, out string pd), pd);
            }
            if (reference.TryGetValue(layer, out string[] old)) {
                string hash = Ks4Hash(r);
                Check("KS4 " + layer + ": Laufzeit = alte Editor-Karte aus 9317a37 (" + old[1] + " Zeilen, SHA-256)", r.Count.ToString() == old[1] && hash == old[2],
                    "Laufzeit " + r.Count + " " + hash.Substring(0, 12) + ", Referenz " + old[1] + " " + old[2].Substring(0, Math.Min(12, old[2].Length)));
            }
        }
        Check("KS4 13 Spawns (ohne die fünf Bewohner), 12 Gegner registriert", runtime.Count(l => l.StartsWith("Spawn|")) == 13 && GC.Enemies.Count() == 12, GC.Enemies.Count().ToString());
        Check("KS4 Bewohner: fünf Spawns mit npcId unter MapSpawns, in der Figure-Ebene", runtime.Count(l => l.StartsWith("Figure|") && !l.EndsWith("|Player")) == 5
            && FindObjectsByType<NpcController>(FindObjectsSortMode.None).All(n => n.transform.parent != null && n.transform.parent.name == WorldBuilder.SpawnRootName));
        // The WorldMap of the build: every text tile is a tile, obstacle exactly where the Obstacles tilemap has one.
        var walls = GameObject.FindGameObjectWithTag("Walls").GetComponent<Tilemap>();
        string[] rows = MapText.ParseRows(builder.definition.FindLevel(builder.level).regions[0].map.text);
        int wrong = 0;
        string first = "";
        for (int row = 0; row < rows.Length; row++) {
            for (int col = 0; col < rows[row].Length; col++) {
                var p = Ks4RegionOrigin(builder);
                var t = new WorldPos(p.x + col, p.y + row);
                bool wall = walls.HasTile(TilemapWorldAdapter.WorldToCell(walls, t));
                char symbol = GC.World.GetSymbol(t);
                var entry = builder.definition.FindLevel(builder.level).legend.Find(rows[row][col]);
                char terrain = MapText.TerrainOf(builder.definition.FindLevel(builder.level).legend, entry).symbol[0];
                bool ok = GC.World.Contains(t) && symbol == terrain && ( GC.World.GetTile(t).GetTileValue() == Scripts.TileValue.Obstacle ) == wall; // figures never stand on walls
                if (!ok) { wrong++; if (first == "") first = t + " '" + rows[row][col] + "' symbol '" + symbol + "'"; }
            }
        }
        Check("KS4 WorldMap: jedes Textfeld ist ein Feld mit seinem Geländesymbol, Hindernis wie die Tilemap", wrong == 0 && GC.World.Bounds.size == new Vector2Int(rows[0].Length, rows.Length), "falsch=" + wrong + " " + first + " " + GC.World.Bounds);
    }

    private static bool Ks4Diff(List<string> a, List<string> b, out string detail) {
        var onlyA = a.Except(b).ToList();
        var onlyB = b.Except(a).ToList();
        detail = onlyA.Count + onlyB.Count == 0 ? "" : "nur Laufzeit " + onlyA.Count + ": " + string.Join(" ", onlyA.Take(3)) + " / nur Referenz " + onlyB.Count + ": " + string.Join(" ", onlyB.Take(3));
        return onlyA.Count == 0 && onlyB.Count == 0 && a.Count == b.Count;
    }

    private IEnumerator KS4BuildTime() {
        var times = new List<double> { WorldBuilder.Current.LastReport.milliseconds };
        for (int i = 0; i < 4; i++) {
            GameSession.Reset();
            var loading = EditorSceneManager.LoadSceneInPlayMode(Environment.GetEnvironmentVariable("AGENT_SCENE"), new LoadSceneParameters(LoadSceneMode.Single));
            while (!loading.isLoaded) yield return null;
            yield return Frames(3);
            times.Add(WorldBuilder.Current.LastReport.milliseconds);
        }
        var inv = CultureInfo.InvariantCulture;
        var warm = times.Skip(1).OrderBy(t => t).ToList();
        double median = ( warm[1] + warm[2] ) / 2.0;
        Debug.Log("[PLAYTEST] KS4 Bauzeit OpenWorld 80x50 (" + WorldBuilder.Current.LastReport + "): erster Bau " + times[0].ToString("F1", inv) + " ms, danach "
            + string.Join(" ", times.Skip(1).Select(t => t.ToString("F1", inv))) + " ms, Median " + median.ToString("F1", inv) + " ms");
        Check("KS4 Bauzeit im Log, unter 100 ms (Median)", median < 100, median.ToString("F1", inv) + " ms");
    }
}
#endif
