#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.Tilemaps;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Szenenwechsel und Dungeons" step 4: the scene Dungeon1, a copy of OpenWorld without villagers whose
// map comes from Assets/Maps/Dungeon1.txt, and OpenWorld rebuilt with the stairs down (>) at the end of the cave.
public static partial class AgentSceneTool {
    public const string DungeonScenePath = "Assets/Scenes/Dungeon1.unity";
    private const string DungeonMapPath = "Assets/Maps/Dungeon1.txt";

    /// <summary>
    /// Rebuilds OpenWorld (legend with the stairs, map with >), then builds Assets/Scenes/Dungeon1.unity: copy of
    /// OpenWorld on the first run, villagers and old spawns removed, MapSource on Dungeon1.txt, map built (Wang sets of
    /// the shared legend included), scene added to the build settings after OpenWorld. Runs again without harm.
    /// With AGENT_SNAP_DIR: dungeon_overview.png of the whole map without fog (edit mode).
    /// </summary>
    public static void BuildDungeonScene() {
        BuildOpenWorldScene(); // builds the legend (stairs, @, c, G) and OpenWorld with the stairs down
        var owScene = EditorSceneManager.OpenScene(OpenWorldScenePath);
        var down = UnityEngine.Object.FindObjectsByType<SceneExit>();
        ToolCheck("OpenWorld: genau eine Treppe, auf (79,21)", down.Length == 1 && down[0].GetXY() == new Vector2Int(79, 21) && down[0].GetTargetScene() == "Dungeon1",
            string.Join(", ", down.Select(e => e.name + " " + e.GetXY() + " -> " + e.GetTargetScene())));

        bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(DungeonScenePath) == null;
        if (fresh && !AssetDatabase.CopyAsset(OpenWorldScenePath, DungeonScenePath)) throw new Exception("Scene copy failed");
        var scene = EditorSceneManager.OpenScene(DungeonScenePath);

        // No villagers below ground (the traveler's quest points at the villager, both go). Old spawns go with the build.
        int villagers = 0;
        foreach (var npc in UnityEngine.Object.FindObjectsByType<NpcController>(FindObjectsInactive.Include)) {
            UnityEngine.Object.DestroyImmediate(npc.gameObject);
            villagers++;
        }
        Debug.Log("[TOOL] removed " + villagers + " villagers");

        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var walls = GameObject.FindGameObjectWithTag("Walls").GetComponent<Tilemap>();
        var source = floor.transform.parent.GetComponent<MapSource>();
        if (source == null) throw new Exception("Dungeon scene has no MapSource (copy of OpenWorld expected)");
        source.map = AssetDatabase.LoadAssetAtPath<TextAsset>(DungeonMapPath);
        source.legend = AssetDatabase.LoadAssetAtPath<MapLegend>(OpenWorldLegendPath);
        if (source.map == null || source.legend == null) throw new Exception("Dungeon map text or legend missing");

        var warnings = new List<string>();
        Application.LogCallback onLog = (c, s, t) => { if (t == LogType.Warning || t == LogType.Error) warnings.Add(c); };
        Application.logMessageReceived += onLog;
        object report;
        try {
            report = Build(source);
        } finally {
            Application.logMessageReceived -= onLog;
        }
        Debug.Log("[TOOL] dungeon build: " + report);
        ToolCheck("Dungeon-Bau ohne Warnung", warnings.Count == 0, string.Join(" | ", warnings));

        string[] rows = (string[])ParseRows(source.map.text);
        int spawns = rows.Sum(r => r.Count(ch => "scG<".IndexOf(ch) >= 0));
        ToolCheck("Dungeon 40x25", rows.Length == 25 && rows[0].Length == 40, rows.Length + "x" + rows[0].Length);
        ToolCheck("Bericht nennt " + spawns + " Spawns", report.ToString().Contains(spawns + " spawns"), report.ToString());
        ToolCheck("Hindernis-Bounds 40x25 ab (0,0)", walls.cellBounds.xMin == 0 && walls.cellBounds.yMin == 0 && walls.cellBounds.size.x == 40 && walls.cellBounds.size.y == 25, walls.cellBounds.ToString());
        ToolCheck("Wang-Übergänge im Dungeon", report.ToString().Contains("transition tiles") && !report.ToString().Contains(" 0 transition tiles"), report.ToString());
        var up = UnityEngine.Object.FindObjectsByType<SceneExit>();
        ToolCheck("Dungeon: genau eine Treppe nach oben auf (7,2)", up.Length == 1 && up[0].GetXY() == new Vector2Int(7, 2) && up[0].GetTargetScene() == "OpenWorld" && up[0].GetTargetExitId() == "dungeon1_down",
            string.Join(", ", up.Select(e => e.name + " " + e.GetXY())));
        ToolCheck("Keine Bewohner im Dungeon", UnityEngine.Object.FindObjectsByType<NpcController>(FindObjectsInactive.Include).Length == 0);
        var player = GameObject.FindGameObjectWithTag("Player");
        ToolCheck("Spieler auf dem Start @ (7,3), Welt (7,21)", player.transform.position.x == 7f && player.transform.position.y == 21f, player.transform.position.ToString());

        // Build settings: Level1 stays scene 0 (the game and the test driver load it first), then OpenWorld, Dungeon1.
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == DungeonScenePath)) {
            scenes.Add(new EditorBuildSettingsScene(DungeonScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
        var paths = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
        ToolCheck("Build Settings: Level1, OpenWorld, Dungeon1", paths.SequenceEqual(new[] { ScenePath, OpenWorldScenePath, DungeonScenePath }), string.Join(" | ", paths));

        WireAbilities(); // abilities step 7: Dungeon1 is rebuilt in place and has to keep the abilities (AgentSceneTool.Abilities.cs)
        WireXpBar(); // XP bar under the hearts (AgentSceneTool.XpBar.cs)
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        AssetDatabase.SaveAssets();
        OverviewSnap("dungeon_overview.png", new Vector3(20.5f, 12f, 0f), 13f);
        Debug.Log("[TOOL] Dungeon scene built");
    }

    // 1920x1080 picture of the open scene in edit mode (no fog: the fog is painted at runtime) at the given
    // orthographic size. The Pixel Perfect Camera would hold its zoom, so it is switched off for the picture.
    private static void OverviewSnap(string file, Vector3 center, float ortho) {
        var dir = Environment.GetEnvironmentVariable("AGENT_SNAP_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        var cam = Camera.main;
        var pixelPerfect = cam.GetComponents<Behaviour>().Where(b => b != null && b.GetType().Name.Contains("PixelPerfect") && b.enabled).ToList();
        foreach (var b in pixelPerfect) b.enabled = false;
        Vector3 position = cam.transform.position;
        float size = cam.orthographicSize;
        cam.transform.position = new Vector3(center.x, center.y, position.z);
        cam.orthographicSize = ortho;
        var rt = new RenderTexture(1920, 1080, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        System.IO.File.WriteAllBytes(dir + "/" + file, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();
        cam.transform.position = position;
        cam.orthographicSize = size;
        foreach (var b in pixelPerfect) b.enabled = true;
        Debug.Log("[TOOL] Bild " + file + " bei " + center + " ortho " + ortho);
    }
}
#endif
