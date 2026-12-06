#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.Tilemaps;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Plan step 5: the scene OpenWorld, a copy of Level1 whose map comes from Assets/Maps/OpenWorld.txt.
public static partial class AgentSceneTool {
    public const string OpenWorldScenePath = "Assets/Scenes/OpenWorld.unity";

    /// <summary>
    /// Builds Assets/Scenes/OpenWorld.unity: copy of Level1 (first run only), Level1's enemies removed, MapSource on
    /// the grid, map built, villagers moved to the tiles the map's notes name, scene added to the build settings
    /// after Level1. Runs again without harm: an existing scene is rebuilt in place and keeps its GUID.
    /// </summary>
    public static void BuildOpenWorldScene() {
        ImportStoryArt(); // story step 10: sprites of the new villagers, the Tallyman and the ledger (AgentSceneTool.Story.cs)
        bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(OpenWorldScenePath) == null;
        if (fresh && !AssetDatabase.CopyAsset(ScenePath, OpenWorldScenePath)) throw new Exception("Scene copy failed");
        var scene = EditorSceneManager.OpenScene(OpenWorldScenePath);
        EnsureNpcPrefabs(); // step 5: the villagers are prefabs (from the scene objects of Level1 or the old OpenWorld), the legend names them
        BuildOpenWorldLegend(); // the legend has to know every symbol of the map, including the ring bat (B) and the villagers
        if (EditorSceneManager.GetActiveScene() != scene) throw new Exception("BuildOpenWorldLegend changed the open scene");

        // Level1's enemies stand on dungeon tiles, the map spawns its own (and a rebuild clears old spawns anyway).
        // The villagers are spawns of the map now, the objects of the scene go (their prefabs are made above).
        RemoveSceneVillagers();
        int removed = 0;
        foreach (var entity in UnityEngine.Object.FindObjectsByType<EntityController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (entity is PlayerController) continue;
            UnityEngine.Object.DestroyImmediate(entity.gameObject);
            removed++;
        }
        Debug.Log("[TOOL] removed " + removed + " entities" + (fresh ? " of Level1" : " (old spawns)"));

        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var grid = floor.transform.parent.gameObject;
        var source = grid.GetComponent<MapSource>();
        if (source == null) source = grid.AddComponent<MapSource>();
        source.map = AssetDatabase.LoadAssetAtPath<TextAsset>(OpenWorldMapPath);
        source.legend = AssetDatabase.LoadAssetAtPath<MapLegend>(OpenWorldLegendPath);
        if (source.map == null || source.legend == null) throw new Exception("Map text or legend missing");
        object report = Build(source);
        Debug.Log("[TOOL] open world build: " + report);

        // Plan Kartensystem step 5: V, R, W, M and K are spawns of the villager prefabs, no notes any more.
        var notes = (List<string>)report.GetType().GetField("notes").GetValue(report);
        ToolCheck("Keine Notizen mehr, 18 Spawns mit den fünf Bewohnern", notes.Count == 0 && report.ToString().Contains("18 spawns"), report.ToString());

        // Build settings: Level1 keeps index 0 (the game and the test driver load scene 0), OpenWorld follows.
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == OpenWorldScenePath)) {
            scenes.Add(new EditorBuildSettingsScene(OpenWorldScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
        var paths = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
        ToolCheck("Build Settings: Level1 vor OpenWorld", paths.Length >= 2 && paths[0] == ScenePath && paths[1] == OpenWorldScenePath, string.Join(" | ", paths));

        ApplyStory(); // story step 9: Oswin [seam, ring], Fenn, the new villagers, letter and trade window (AgentSceneTool.Story.cs)
        ApplyRingReward(); // the ring quest pays the Broken Sword (AgentSceneTool.Quests.cs)
        WireAbilities(); // abilities step 7: PlayerAbilities, ability bar and skill tree window (AgentSceneTool.Abilities.cs)
        WireXpBar(); // XP bar under the hearts (AgentSceneTool.XpBar.cs)
        SetUpWorldBuilder(); // plan Kartensystem step 4: the scene builds at runtime, the bake above is removed again (AgentSceneTool.World.cs)

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] Open world scene built");
    }
}
#endif
