#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.Tilemaps;

// Plan "TombTrail Kartensystem", step 4: OpenWorld is built at runtime from text (WorldBuilder, WorldDefinition).
// ConvertOpenWorldToRuntime turns the scene over (WorldDefinition asset, WorldBuilder instead of MapSource, no tiles and
// spawns in the file); BuildOpenWorldScene calls SetUpWorldBuilder at its end, so a full rebuild ends the same way.
public static partial class AgentSceneTool {
    public const string WorldDefinitionPath = "Assets/Maps/World.asset";
    public const string TestLevelName = "Test";
    public const string OpenWorldRegionName = "OpenWorld";

    public static void ConvertOpenWorldToRuntime() {
        var scene = EditorSceneManager.OpenScene(OpenWorldScenePath);
        SetUpWorldBuilder();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        AssetDatabase.SaveAssets();
        ToolCheck("OpenWorld gespeichert ohne Kacheln und Spawns", CountSceneTiles() == 0 && SpawnRootChildren() == 0, "Kacheln " + CountSceneTiles() + ", Spawns " + SpawnRootChildren());
        Debug.Log("[TOOL] OpenWorld converted to the runtime build");
    }

    /// <summary>The definition of the test level: one region OpenWorld (Assets/Maps/OpenWorld.txt) at chunk (0, 0).</summary>
    public static WorldDefinition EnsureWorldDefinition() {
        var definition = AssetDatabase.LoadAssetAtPath<WorldDefinition>(WorldDefinitionPath);
        if (definition == null) {
            definition = ScriptableObject.CreateInstance<WorldDefinition>();
            AssetDatabase.CreateAsset(definition, WorldDefinitionPath);
        }
        var legend = AssetDatabase.LoadAssetAtPath<MapLegend>(OpenWorldLegendPath);
        var map = AssetDatabase.LoadAssetAtPath<TextAsset>(OpenWorldMapPath);
        if (legend == null || map == null) throw new Exception("OpenWorld legend or map text missing");
        definition.levels = new List<WorldDefinition.Level> {
            new WorldDefinition.Level {
                name = TestLevelName, legend = legend, fill = "#",
                regions = new List<WorldDefinition.Region> {
                    new WorldDefinition.Region { name = OpenWorldRegionName, map = map, chunkOrigin = Vector2Int.zero },
                },
            },
        };
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssetIfDirty(definition);
        return definition;
    }

    /// <summary>
    /// In the open scene (OpenWorld): WorldBuilder on the grid instead of the MapSource, a preview build to check the
    /// spawns (five villagers with npcId), then every tile and spawn removed again. Does not save.
    /// </summary>
    public static void SetUpWorldBuilder() {
        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var grid = floor.transform.parent.gameObject;
        var source = grid.GetComponent<MapSource>();
        Transform spawnRoot = source != null && source.spawnParent != null ? source.spawnParent : GameObject.Find(WorldBuilder.SpawnRootName)?.transform;
        if (source != null) UnityEngine.Object.DestroyImmediate(source);
        var builder = grid.GetComponent<WorldBuilder>();
        if (builder == null) builder = grid.AddComponent<WorldBuilder>(); // no ??: GetComponent gives a fake null in the editor
        builder.definition = EnsureWorldDefinition();
        builder.level = TestLevelName;
        builder.spawnParent = spawnRoot;

        var warnings = new List<string>();
        Application.LogCallback onLog = (c, s, t) => { if (t == LogType.Warning || t == LogType.Error) warnings.Add(c); };
        Application.logMessageReceived += onLog;
        WorldBuilder.Report report;
        try {
            report = builder.Build((prefab, parent) => (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent));
        } finally {
            Application.logMessageReceived -= onLog;
        }
        Debug.Log("[TOOL] runtime build preview: " + report);
        ToolCheck("Vorschau ohne Warnung", warnings.Count == 0, string.Join(" | ", warnings));
        ToolCheck("Vorschau: 80x50, 18 Spawns (13 wie vorher, fünf Bewohner), keine Notizen, npcIds ohne Fehler", report.width == 80 && report.height == 50 && report.spawns == 18
            && report.notes.Count == 0 && report.problems.Count == 0 && report.npcs.OrderBy(n => n).SequenceEqual(new[] { "bram", "fenn", "oswin", "tamsin", "wenna" }), report.ToString());
        builder.Clear();
        EditorUtility.SetDirty(builder);
    }

    /// <summary>
    /// The MapSource of the open scene for a bake in the editor (throwaway copies of OpenWorld, a fresh Dungeon1): a scene
    /// that builds at runtime loses its WorldBuilder and gets a MapSource with the map and legend of its first region.
    /// </summary>
    public static MapSource LegacyMapSource() {
        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var grid = floor.transform.parent.gameObject;
        var source = grid.GetComponent<MapSource>();
        if (source != null) return source;
        var builder = grid.GetComponent<WorldBuilder>();
        if (builder == null) throw new Exception("The scene has neither a MapSource nor a WorldBuilder");
        var level = builder.definition.FindLevel(builder.level);
        Transform spawnRoot = builder.spawnParent;
        UnityEngine.Object.DestroyImmediate(builder);
        source = grid.AddComponent<MapSource>();
        source.map = level.regions[0].map;
        source.legend = level.legend;
        source.spawnParent = spawnRoot;
        return source;
    }

    /// <summary>Tiles on all tilemaps of the open scene (the grid of the map and anything else).</summary>
    public static int CountSceneTiles() {
        return UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None).Sum(t => t.GetUsedTilesCount());
    }

    private static int SpawnRootChildren() {
        var root = GameObject.Find(WorldBuilder.SpawnRootName);
        return root == null ? -1 : root.transform.childCount;
    }
}
#endif
