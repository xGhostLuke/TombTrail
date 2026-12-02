#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.Tilemaps;

// Temporary tool of the agent. Lives outside the repository and is never committed.
public static partial class AgentSceneTool {
    public const string MapTestScenePath = "Assets/__AgentTemp/MapTest.unity";
    private const string MapTestLegendPath = "Assets/__AgentTemp/MapTestLegend.asset";
    private const string MapTestTextPath = "Assets/__AgentTemp/MapTest.txt";

    // Row 0 is the north edge. Player at column 5, row 3 (index 6,3). Bat at column 7, row 5 (index 8,5).
    public const string MapTestText =
        "// test map for the map builder\n" +
        "##############\n" +
        "#............#\n" +
        "#..##........#\n" +
        "#..#.P.......#\n" +
        "#............#\n" +
        "#......b.....#\n" +
        "#.....#......#\n" +
        "#......N.....#\n" +
        "##############\n";

    /// <summary>
    /// Builds a throwaway copy of Level1 whose tilemaps come from MapTestText, painted with the dungeon tiles of Level1.
    /// Checks the builder's edit-mode behaviour on the way ([TOOL] CHECK lines).
    /// </summary>
    public static void BuildMapTestScene() {
        if (!AssetDatabase.CopyAsset(ScenePath, MapTestScenePath)) throw new Exception("Scene copy failed");
        var scene = EditorSceneManager.OpenScene(MapTestScenePath);

        // Level1's entities have indices outside the small test map and would throw on start.
        foreach (var entity in UnityEngine.Object.FindObjectsByType<EntityController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (entity is PlayerController) continue;
            UnityEngine.Object.DestroyImmediate(entity.gameObject);
        }
        foreach (var npc in UnityEngine.Object.FindObjectsByType<NpcController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            UnityEngine.Object.DestroyImmediate(npc.gameObject);
        }

        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var walls = GameObject.FindGameObjectWithTag("Walls").GetComponent<Tilemap>();
        TileBase floorTile = FirstTile(floor), wallTile = FirstTile(walls);
        if (floorTile == null || wallTile == null) throw new Exception("Level1 tiles not found");
        Debug.Log("[TOOL] Level1 bounds floor " + floor.cellBounds + " walls " + walls.cellBounds + " tiles " + floorTile.name + " / " + wallTile.name);

        System.IO.File.WriteAllText(MapTestTextPath, MapTestText);
        AssetDatabase.ImportAsset(MapTestTextPath, ImportAssetOptions.ForceSynchronousImport);
        var text = AssetDatabase.LoadAssetAtPath<TextAsset>(MapTestTextPath);
        if (text == null) throw new Exception("Map text asset missing");

        var legend = ScriptableObject.CreateInstance<MapLegend>();
        legend.entries.Add(new MapLegend.Entry { symbol = ".", label = "Floor", floor = floorTile });
        legend.entries.Add(new MapLegend.Entry { symbol = "#", label = "Wall", floor = floorTile, obstacle = wallTile });
        legend.entries.Add(new MapLegend.Entry { symbol = "P", label = "Player", kind = Scripts.MapSymbolKind.PlayerStart });
        legend.entries.Add(new MapLegend.Entry { symbol = "b", label = "Bat", kind = Scripts.MapSymbolKind.Spawn, prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Bat.prefab") });
        legend.entries.Add(new MapLegend.Entry { symbol = "N", label = "Villager", kind = Scripts.MapSymbolKind.Note });
        AssetDatabase.CreateAsset(legend, MapTestLegendPath);

        var source = floor.transform.parent.gameObject.AddComponent<MapSource>();
        source.map = text;
        source.legend = legend;

        object report = Build(source);
        Debug.Log("[TOOL] first build: " + report);
        ToolCheck("Bericht nennt die Notiz", report.ToString().Contains("Villager (8,7)"), report.ToString());
        report = Build(source);
        Debug.Log("[TOOL] second build: " + report);
        ToolCheck("Zweiter Bau ersetzt die Spawns", source.spawnParent != null && source.spawnParent.childCount == 1, source.spawnParent == null ? "no root" : "children=" + source.spawnParent.childCount);
        ToolCheck("Hindernis-Bounds 14x9 ab (0,0)", walls.cellBounds.xMin == 0 && walls.cellBounds.yMin == 0 && walls.cellBounds.size.x == 14 && walls.cellBounds.size.y == 9, walls.cellBounds.ToString());
        ToolCheck("Boden-Bounds 14x9 ab (0,0)", floor.cellBounds.xMin == 0 && floor.cellBounds.yMin == 0 && floor.cellBounds.size.x == 14 && floor.cellBounds.size.y == 9, floor.cellBounds.ToString());
        var player = GameObject.FindGameObjectWithTag("Player");
        ToolCheck("Spieler steht in der Welt auf (6,5)", player.transform.position.x == 6f && player.transform.position.y == 5f, player.transform.position.ToString());
        ToolCheck("Kamera über dem Spieler", Camera.main.transform.position.x == 6f && Camera.main.transform.position.y == 5f, Camera.main.transform.position.ToString());

        ToolExpectError("Ungleiche Zeilen", () => ParseRows("###\n##\n###"), "columns");
        ToolExpectError("Unbekanntes Zeichen", () => BuildText(source, "#####\n#.?.#\n#.P.#\n#####"), "Unknown symbol");
        ToolExpectError("Begehbarer Rand", () => BuildText(source, "#####\n#...#\n..P.#\n#####"), "edge");
        ToolExpectError("Kein Spielerstart", () => BuildText(source, "#####\n#...#\n#####"), "player start");
        ToolExpectError("Zwei Spielerstarts", () => BuildText(source, "#####\n#P.P#\n#####"), "two player starts");
        // The failed builds left the scene half built: build the real map again.
        source.map = text;
        Build(source);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Map test scene built");
    }

    private static Type BuilderType() {
        var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("MapBuilder")).FirstOrDefault(t => t != null);
        if (type == null) throw new Exception("MapBuilder not found in any assembly");
        return type;
    }

    private static object Build(MapSource source) {
        try {
            return BuilderType().GetMethod("Build", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { source });
        } catch (TargetInvocationException e) {
            throw e.InnerException ?? e;
        }
    }

    private static object ParseRows(string text) {
        try {
            return BuilderType().GetMethod("ParseRows", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { text });
        } catch (TargetInvocationException e) {
            throw e.InnerException ?? e;
        }
    }

    private static void BuildText(MapSource source, string text) {
        source.map = new TextAsset(text);
        Build(source);
    }

    private static TileBase FirstTile(Tilemap tilemap) {
        foreach (var pos in tilemap.cellBounds.allPositionsWithin) {
            var tile = tilemap.GetTile(pos);
            if (tile != null) return tile;
        }
        return null;
    }

    private static void ToolCheck(string name, bool ok, string detail = "") {
        Debug.Log("[TOOL] CHECK " + (ok ? "PASS " : "FAIL ") + name + (detail != "" ? "  (" + detail + ")" : ""));
    }

    private static void ToolExpectError(string name, Action action, string expectedPart) {
        try {
            action();
            ToolCheck(name + ": Fehler erwartet", false, "no exception");
        } catch (Exception e) {
            ToolCheck(name + ": Fehler erwartet", e.Message.Contains(expectedPart), e.Message);
        }
    }
}
#endif
