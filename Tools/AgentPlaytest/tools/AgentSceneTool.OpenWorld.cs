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
        BuildOpenWorldLegend(); // the legend has to know every symbol of the map, including the ring bat (B)
        bool fresh = AssetDatabase.LoadAssetAtPath<SceneAsset>(OpenWorldScenePath) == null;
        if (fresh && !AssetDatabase.CopyAsset(ScenePath, OpenWorldScenePath)) throw new Exception("Scene copy failed");
        var scene = EditorSceneManager.OpenScene(OpenWorldScenePath);

        // Level1's enemies stand on dungeon tiles, the map spawns its own (and a rebuild clears old spawns anyway).
        // The villagers stay: they carry the quests, and the traveler's quest points at the villager.
        int removed = 0;
        foreach (var entity in UnityEngine.Object.FindObjectsByType<EntityController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (entity is PlayerController) continue;
            UnityEngine.Object.DestroyImmediate(entity.gameObject);
            removed++;
        }
        Debug.Log("[TOOL] removed " + removed + " entities" + (fresh ? " of Level1" : " (old spawns)"));

        EnsureStoryVillagers(); // the notes W, M and K name scene objects; they have to exist before the build
        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var grid = floor.transform.parent.gameObject;
        var source = grid.GetComponent<MapSource>();
        if (source == null) source = grid.AddComponent<MapSource>();
        source.map = AssetDatabase.LoadAssetAtPath<TextAsset>(OpenWorldMapPath);
        source.legend = AssetDatabase.LoadAssetAtPath<MapLegend>(OpenWorldLegendPath);
        if (source.map == null || source.legend == null) throw new Exception("Map text or legend missing");
        object report = Build(source);
        Debug.Log("[TOOL] open world build: " + report);

        // Notes name the tiles of things the scene places by hand ("Villager (16,22)"): since plan step 8 the
        // MapBuilder moves the scene object of that name there itself, so a changed map moves the villagers along.
        var notes = (List<string>)report.GetType().GetField("notes").GetValue(report);
        var moved = (List<string>)report.GetType().GetField("moved").GetValue(report);
        foreach (string note in moved) Debug.Log("[TOOL] " + note + " placed by the MapBuilder");
        ToolCheck("Fünf Notizen (V, R, W, M, K), alle Bewohner gesetzt", notes.Count == 5 && moved.SequenceEqual(notes), string.Join(", ", notes) + " / " + string.Join(", ", moved));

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
