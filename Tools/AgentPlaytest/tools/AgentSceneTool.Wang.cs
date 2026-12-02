#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.Tilemaps;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Plan step 8: Wang corner sets on a dual grid (WangDualGrid in the project), and MapBuilder moving the villagers.
public static partial class AgentSceneTool {
    private const string WangNotesScenePath = "Assets/__AgentTemp/OpenWorldNotes.unity";

    // Sheet under Assets/Sprites/Tiles, lower and upper terrain symbol as in Art/PixelLab/<Set>/metadata.json
    // (GrassPath.png is the green set GrassPathGreen; its lower terrain is the path, its upper the grass).
    private static readonly string[][] OpenWorldWangSets = {
        new[] { "GrassPath", ",", "." },
        new[] { "WaterGrass", "~", "." },
        new[] { "CaveRock", "_", "#" },
    };

    private class LogicCell {
        public TileBase floor, obstacle;
        public Color floorColor, obstacleColor;
        public TileFlags floorFlags, obstacleFlags;
    }

    /// <summary>
    /// Gives the legend its three Wang sets (house walls show the path beneath), rebuilds Assets/Scenes/OpenWorld.unity
    /// through the menu method of the MapBuilder and checks that Floor and Obstacles hold exactly what they held
    /// before. Renders three edit-mode pictures (no fog) into AGENT_SNAP_DIR: village, shore, cave wall.
    /// Runs again without harm: tile assets and the legend keep their GUIDs.
    /// </summary>
    public static void BuildOpenWorldWang() {
        var legend = AssetDatabase.LoadAssetAtPath<MapLegend>(OpenWorldLegendPath);
        if (legend == null) throw new Exception("Legend missing");
        SetOpenWorldWangSets(legend);

        var scene = EditorSceneManager.OpenScene(OpenWorldScenePath);
        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var walls = GameObject.FindGameObjectWithTag("Walls").GetComponent<Tilemap>();
        BoundsInt floorBounds = floor.cellBounds, wallBounds = walls.cellBounds;
        Dictionary<Vector3Int, LogicCell> before = LogicSnapshot(floor, walls);
        Vector3 villager = GameObject.Find("Villager").transform.position, traveler = GameObject.Find("Traveler").transform.position;

        // The way Luke builds: menu TombTrail > Build Map From Text.
        var warnings = new List<string>();
        Application.LogCallback onLog = (c, s, t) => { if (t == LogType.Warning) warnings.Add(c); };
        Application.logMessageReceived += onLog;
        try {
            BuilderType().GetMethod("BuildOpenScene", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
        } catch (TargetInvocationException e) {
            throw e.InnerException ?? e;
        } finally {
            Application.logMessageReceived -= onLog;
        }
        ToolCheck("Menübau ohne Warnung", warnings.Count == 0, string.Join(" | ", warnings));

        Dictionary<Vector3Int, LogicCell> after = LogicSnapshot(floor, walls);
        int differences = 0;
        string first = "";
        foreach (Vector3Int cell in before.Keys.Union(after.Keys)) {
            LogicCell a, b;
            before.TryGetValue(cell, out a);
            after.TryGetValue(cell, out b);
            bool same = a != null && b != null && a.floor == b.floor && a.obstacle == b.obstacle && a.floorColor == b.floorColor
                && a.obstacleColor == b.obstacleColor && a.floorFlags == b.floorFlags && a.obstacleFlags == b.obstacleFlags;
            if (!same) {
                differences++;
                if (first == "") first = cell.ToString();
            }
        }
        ToolCheck("Floor und Obstacles Zelle für Zelle wie vorher (" + before.Count + " Zellen)", differences == 0 && before.Count > 0, "differences=" + differences + " " + first);
        ToolCheck("Bounds von Floor und Obstacles wie vorher", floor.cellBounds == floorBounds && walls.cellBounds == wallBounds, floor.cellBounds + " " + walls.cellBounds);
        ToolCheck("Bewohner und Reisender bleiben stehen", GameObject.Find("Villager").transform.position == villager && GameObject.Find("Traveler").transform.position == traveler,
            GameObject.Find("Villager").transform.position + " " + GameObject.Find("Traveler").transform.position);

        Transform grid = floor.transform.parent;
        Transform view = grid.Find("TerrainView"), above = grid.Find("ObstacleView");
        ToolCheck("TerrainView und ObstacleView unter dem Grid", view != null && above != null);
        if (view != null && above != null) {
            var viewRenderer = view.GetComponent<TilemapRenderer>();
            var wallRenderer = walls.GetComponent<TilemapRenderer>();
            ToolCheck("TerrainView halbe Zelle versetzt", view.localPosition == new Vector3(-0.5f, -0.5f, 0f), view.localPosition.ToString());
            ToolCheck("Ansichten ohne Tag und Collider", view.CompareTag("Untagged") && above.CompareTag("Untagged") && view.GetComponent<Collider2D>() == null && above.GetComponent<Collider2D>() == null);
            ToolCheck("Ansichten über Obstacles, unter Entities", viewRenderer.sortingLayerID == wallRenderer.sortingLayerID && viewRenderer.sortingOrder == wallRenderer.sortingOrder + 1
                && above.GetComponent<TilemapRenderer>().sortingOrder == wallRenderer.sortingOrder + 2, viewRenderer.sortingLayerName + " " + viewRenderer.sortingOrder);
            ToolCheck("Material wie Obstacles", viewRenderer.sharedMaterial == wallRenderer.sharedMaterial, viewRenderer.sharedMaterial == null ? "null" : viewRenderer.sharedMaterial.name);
        }
        ToolCheck("Je Set 16 Tile-Assets", legend.wangSets.Count == 3 && legend.wangSets.All(s => s.tiles.Length == 16 && s.tiles.All(t => t != null)));

        // LegendSnap moves the camera; the saved scene must start with the camera on the player.
        string[] rows = (string[])ParseRows(AssetDatabase.LoadAssetAtPath<TextAsset>(OpenWorldMapPath).text);
        Vector3 camera = Camera.main.transform.position;
        LegendSnap("wang_village.png", FirstCell(rows, 'P'));
        LegendSnap("wang_shore.png", new Vector3(44, rows.Length - 1 - 40, 0));
        LegendSnap("wang_cave.png", new Vector3(66, rows.Length - 1 - 24, 0));
        Camera.main.transform.position = camera;
        ToolCheck("Kamera wieder auf dem Spieler", camera.x == GameObject.FindGameObjectWithTag("Player").transform.position.x, camera.ToString());

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Open world rebuilt with Wang sets");
    }

    /// <summary>
    /// Part B on a throwaway copy of OpenWorld: a villager moved by hand returns to its note, V moved in the text
    /// moves the villager, a missing traveler is a warning and no error.
    /// </summary>
    public static void CheckMapBuilderNotes() {
        if (!AssetDatabase.CopyAsset(OpenWorldScenePath, WangNotesScenePath)) throw new Exception("Scene copy failed");
        EditorSceneManager.OpenScene(WangNotesScenePath);
        var source = UnityEngine.Object.FindAnyObjectByType<MapSource>();
        TextAsset text = source.map;
        string[] rows = (string[])ParseRows(text.text);
        int height = rows.Length;
        var villager = GameObject.Find("Villager").GetComponent<NpcController>();
        var traveler = GameObject.Find("Traveler").GetComponent<NpcController>();

        // 1. Moved by hand in the scene, the next build puts it back.
        SetTileFields(villager, 5, 5);
        villager.transform.position = new Vector3(5, height - 1 - 5, villager.transform.position.z);
        object report = Build(source);
        ToolCheck("B1 Bewohner zurück auf der Notiz (16,22)", TileOf(villager) == new Vector2Int(16, 22) && villager.transform.position == new Vector3(16, height - 1 - 22, villager.transform.position.z),
            TileOf(villager) + " " + villager.transform.position);
        var moved = (List<string>)report.GetType().GetField("moved").GetValue(report);
        ToolCheck("B1 Bericht: beide verschoben", moved.Contains("Villager (16,22)") && moved.Contains("Traveler (43,24)"), string.Join(", ", moved));

        // 2. V and R moved in the text: the villagers follow on the next build.
        string[] changed = (string[])rows.Clone();
        changed[22] = Swap(changed[22], 15, 17); // V from column 15 to 17 (index 16 -> 18)
        changed[24] = Swap(changed[24], 42, 44); // R from column 42 to 44 (index 43 -> 45)
        BuildText(source, string.Join("\n", changed));
        ToolCheck("B2 V in der Textkarte verschoben: Bewohner auf (18,22)", TileOf(villager) == new Vector2Int(18, 22) && villager.transform.position.x == 18f && villager.transform.position.y == height - 1 - 22,
            TileOf(villager) + " " + villager.transform.position);
        ToolCheck("B2 R verschoben: Reisender auf (45,24)", TileOf(traveler) == new Vector2Int(45, 24) && traveler.transform.position.x == 45f, TileOf(traveler) + " " + traveler.transform.position);

        // 3. No object of that name: warning, the map builds anyway, the rest still moves.
        traveler.gameObject.name = "Traveler (renamed)";
        var warnings = new List<string>();
        Application.LogCallback onLog = (c, s, t) => { if (t == LogType.Warning) warnings.Add(c); };
        Application.logMessageReceived += onLog;
        Exception error = null;
        try {
            source.map = text;
            report = Build(source);
        } catch (Exception e) {
            error = e;
        } finally {
            Application.logMessageReceived -= onLog;
        }
        ToolCheck("B3 Fehlender Reisender: kein Fehler", error == null, error == null ? "" : error.Message);
        ToolCheck("B3 Warnung nennt den Reisenden", warnings.Any(w => w.Contains("Traveler (43,24)") && w.Contains("no object named 'Traveler'")), string.Join(" | ", warnings));
        if (error == null) {
            var missing = (List<string>)report.GetType().GetField("missing").GetValue(report);
            ToolCheck("B3 Bericht nennt die Lücke", missing.SequenceEqual(new[] { "Traveler (43,24)" }) && report.ToString().Contains("not in the scene: Traveler (43,24)"), report.ToString());
        }
        ToolCheck("B3 Bewohner trotzdem auf (16,22)", TileOf(villager) == new Vector2Int(16, 22), TileOf(villager).ToString());
        ToolCheck("B3 Reisender bleibt, wo er war", TileOf(traveler) == new Vector2Int(45, 24), TileOf(traveler).ToString());
        Debug.Log("[TOOL] Map builder notes checked (copy not saved)");
    }

    private static void SetOpenWorldWangSets(MapLegend legend) {
        var sets = new List<MapLegend.WangSet>();
        foreach (string[] spec in OpenWorldWangSets) {
            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(TileSpriteFolder + "/" + spec[0] + ".png");
            if (sheet == null) throw new Exception("Sheet missing: " + spec[0]);
            MapLegend.WangSet old = legend.wangSets.FirstOrDefault(s => s.sheet == sheet);
            sets.Add(new MapLegend.WangSet { lower = spec[1], upper = spec[2], sheet = sheet, tiles = old != null ? old.tiles : new TileBase[16] });
        }
        legend.wangSets = sets;
        // House walls stand in the village, on the path: the path shows around them, not grass.
        legend.Find('=').ground = ",";
        EditorUtility.SetDirty(legend);
        AssetDatabase.SaveAssetIfDirty(legend);

        // The full tiles of the sets are the ones the plain tiles already show (ImportOpenWorldArt).
        var grassPath = AssetDatabase.LoadAllAssetsAtPath(TileSpriteFolder + "/GrassPath.png").OfType<Sprite>().ToDictionary(s => s.name);
        var path = AssetDatabase.LoadAssetAtPath<Tile>(TileAssetFolder + "/Path.asset");
        var grass = AssetDatabase.LoadAssetAtPath<Tile>(TileAssetFolder + "/Grass.asset");
        ToolCheck("GrassPath: Weg ist lower (wang_0), Gras upper (wang_15)", path.sprite == grassPath["wang_0"] && grass.sprite == grassPath["wang_15"], path.sprite.name + " " + grass.sprite.name);
    }

    private static Dictionary<Vector3Int, LogicCell> LogicSnapshot(Tilemap floor, Tilemap walls) {
        var cells = new Dictionary<Vector3Int, LogicCell>();
        BoundsInt bounds = walls.cellBounds;
        foreach (Vector3Int cell in bounds.allPositionsWithin) {
            cells[cell] = new LogicCell {
                floor = floor.GetTile(cell), obstacle = walls.GetTile(cell),
                floorColor = floor.GetColor(cell), obstacleColor = walls.GetColor(cell),
                floorFlags = floor.GetTileFlags(cell), obstacleFlags = walls.GetTileFlags(cell),
            };
        }
        return cells;
    }

    private static void SetTileFields(Component component, int x, int y) {
        var so = new SerializedObject(component);
        so.FindProperty("x").intValue = x;
        so.FindProperty("y").intValue = y;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Vector2Int TileOf(Component component) {
        var so = new SerializedObject(component);
        return new Vector2Int(so.FindProperty("x").intValue, so.FindProperty("y").intValue);
    }

    private static string Swap(string row, int a, int b) {
        char[] chars = row.ToCharArray();
        char t = chars[a];
        chars[a] = chars[b];
        chars[b] = t;
        return new string(chars);
    }
}
#endif
