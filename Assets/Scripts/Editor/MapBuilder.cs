using System;
using System.Collections.Generic;
using System.Linq;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Builds the tilemaps and spawns of the open scene from a text map. The build replaces everything it painted or
/// spawned before, so maps are changed in the text file, never in the Tile Palette.
///
/// Two kinds of scenes (plan "TombTrail Kartensystem", step 4):
/// - Built in the editor (MapSource: Dungeon1, test scenes): the build is saved with the scene. Figures keep the old
///   tile index in their fields x, y: y counts down from the north edge and x is the column plus one.
/// - Built at runtime (WorldBuilder: OpenWorld): the build here is only a preview with the same code as in Play mode;
///   saving the scene removes it.
/// Both read and paint through the same runtime code (MapText, WorldLayout, WorldPainter).
///
/// Notes (villagers) move the scene object of the same name onto their tile. Legends with Wang sets get soft borders
/// between terrains on two display tilemaps (WorldPainter); Floor and Obstacles keep their plain tiles for the game.
/// </summary>
public static class MapBuilder {
    public const string SpawnRootName = WorldBuilder.SpawnRootName;

    public class Report {
        public int width, height, spawns;
        public List<string> notes = new List<string>();
        // Scene objects moved onto the tile of their note, for example "Villager (16,22)".
        public List<string> moved = new List<string>();
        // Notes without exactly one scene object of that name.
        public List<string> missing = new List<string>();
        public WangCorners.Stats wang;

        public override string ToString() {
            string text = width + "x" + height + ", " + spawns + " spawns";
            if (notes.Count > 0) text += ", notes: " + string.Join(", ", notes);
            if (missing.Count > 0) text += ", not in the scene: " + string.Join(", ", missing);
            if (wang != null) text += ", " + wang;
            return text;
        }
    }

    [MenuItem("TombTrail/Build Map From Text")]
    public static void BuildOpenScene() {
        // A scene built at runtime gets a preview; saving removes it again.
        WorldBuilder builder = UnityEngine.Object.FindAnyObjectByType<WorldBuilder>();
        if (builder != null) {
            Preview(builder);
            return;
        }
        MapSource source = UnityEngine.Object.FindAnyObjectByType<MapSource>();
        if (source == null) {
            throw new InvalidOperationException("The open scene has no MapSource or WorldBuilder. Add one to the Grid and set its map and legend.");
        }
        Build(source);
    }

    public static Report Build(MapSource source) {
        if (source.map == null) throw new InvalidOperationException("MapSource has no map text.");
        if (source.legend == null) throw new InvalidOperationException("MapSource has no legend.");
        string[] rows = ParseRows(source.map.text);
        int height = rows.Length;
        int width = rows[0].Length;

        Tilemap floor = TilemapWithTag("FloorTilemap");
        Tilemap obstacles = TilemapWithTag("Walls");
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) throw new InvalidOperationException("The scene has no object tagged Player.");

        // Every tilemap under the grid belongs to the map, including decoration and the fog of war.
        foreach (Tilemap tilemap in floor.transform.parent.GetComponentsInChildren<Tilemap>(true)) {
            tilemap.ClearAllTiles();
        }
        Transform spawnRoot = ResetSpawnRoot(source);
        if (source.legend.wangSets.Count > 0) WangDualGrid.EnsureTiles(source.legend);

        // Same reading and painting as the runtime build (WorldLayout, WorldPainter). Scenes built here keep the old
        // tile index: text tile (col, row) lies in cell (col, height - 1 - row), which is the world tile below.
        WorldPos origin = WorldPos.FromUnity(floor.GetCellCenterWorld(new Vector3Int(0, height - 1, 0)));
        var region = new WorldLayout.RegionText { name = "", rows = rows, origin = origin };
        WorldLayout layout = WorldLayout.Read(source.legend, new[] { region }, WangCorners.NoTerrain);
        var report = new Report { width = width, height = height };
        report.wang = WorldPainter.Paint(layout, floor, obstacles);

        Vector2Int? playerStart = null;
        var noteTiles = new List<KeyValuePair<string, Vector2Int>>();
        foreach (WorldLayout.Placement p in layout.Placements) {
            // Old tile index, as these scenes store it in the fields x, y; the game turns it into the world tile
            // (TilemapWorldAdapter.FromSceneIndex). Scenes built at runtime (WorldBuilder) store world tiles instead.
            var index = new Vector2Int(p.col + 1, p.row);
            switch (p.entry.kind) {
                case MapSymbolKind.PlayerStart:
                    playerStart = index;
                    break;
                case MapSymbolKind.Spawn:
                    var spawned = (GameObject)PrefabUtility.InstantiatePrefab(p.entry.prefab, spawnRoot);
                    spawned.name = p.entry.prefab.name + " " + Coordinates(index);
                    MoveEntity(spawned, index, height);
                    report.spawns++;
                    break;
                case MapSymbolKind.Note:
                    report.notes.Add(p.entry.label + " " + Coordinates(index));
                    noteTiles.Add(new KeyValuePair<string, Vector2Int>(p.entry.label, index));
                    break;
            }
        }

        MoveEntity(player, playerStart.Value, height);
        foreach (KeyValuePair<string, Vector2Int> note in noteTiles) {
            MoveNamedObject(source, spawnRoot, note.Key, note.Value, height, report);
        }
        Camera camera = Camera.main;
        if (camera != null) {
            // Start on the player instead of flying there.
            camera.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, camera.transform.position.z);
        }

        EditorSceneManager.MarkSceneDirty(source.gameObject.scene);
        Debug.Log("[MapBuilder] Built " + report, source);
        return report;
    }

    /// <summary>
    /// Editor preview of a scene built at runtime: the WorldBuilder paints its level with the same code as in Play mode,
    /// spawns keep their prefab link. Saving the scene removes the preview again (<see cref="MapPreviewCleaner"/>), so the
    /// scene file holds no tiles.
    /// </summary>
    public static WorldBuilder.Report Preview(WorldBuilder builder) {
        if (Application.isPlaying) throw new InvalidOperationException("The preview is for Edit mode; in Play mode the WorldBuilder builds the level itself.");
        WorldDefinition.Level level = builder.definition != null ? builder.definition.FindLevel(builder.level) : null;
        if (level != null && level.legend != null && level.legend.wangSets.Count > 0) WangDualGrid.EnsureTiles(level.legend);
        WorldBuilder.Report report = builder.Build((prefab, parent) => (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent));
        EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
        return report;
    }

    [MenuItem("TombTrail/Clear Map Preview")]
    public static void ClearPreviewOfOpenScene() {
        WorldBuilder builder = UnityEngine.Object.FindAnyObjectByType<WorldBuilder>();
        if (builder == null) return;
        builder.Clear();
        EditorSceneManager.MarkSceneDirty(builder.gameObject.scene);
    }

    /// <summary>
    /// Rows of the map without comments and blank lines. All rows must be equally long (<see cref="MapText.ParseRows"/>).
    /// </summary>
    public static string[] ParseRows(string text) {
        return MapText.ParseRows(text);
    }

    private static Tilemap TilemapWithTag(string tag) {
        GameObject go = GameObject.FindGameObjectWithTag(tag);
        Tilemap tilemap = go != null ? go.GetComponent<Tilemap>() : null;
        if (tilemap == null) throw new InvalidOperationException("The scene has no tilemap tagged " + tag + ".");
        return tilemap;
    }

    private static Transform ResetSpawnRoot(MapSource source) {
        Transform root = source.spawnParent;
        if (root == null) {
            GameObject existing = GameObject.Find(SpawnRootName);
            root = existing != null ? existing.transform : new GameObject(SpawnRootName).transform;
            var so = new SerializedObject(source);
            so.FindProperty("spawnParent").objectReferenceValue = root;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        for (int i = root.childCount - 1; i >= 0; i--) {
            UnityEngine.Object.DestroyImmediate(root.GetChild(i).gameObject);
        }
        return root;
    }

    /// <summary>
    /// Notes mark things placed by hand in the scene (villagers). The scene object named like the note's label moves
    /// onto the note's tile, so moving V or R in the text moves the villager on the next build. A missing object is
    /// only a warning: the map still builds.
    /// </summary>
    private static void MoveNamedObject(MapSource source, Transform spawnRoot, string label, Vector2Int index, int height, Report report) {
        string note = label + " " + Coordinates(index);
        List<GameObject> found = source.gameObject.scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Where(t => t.name == label && !t.IsChildOf(spawnRoot))
            .Select(t => t.gameObject)
            .ToList();
        if (found.Count != 1) {
            report.missing.Add(note);
            string problem = found.Count == 0 ? "the scene has no object named '" + label + "'" : "the scene has " + found.Count + " objects named '" + label + "'";
            Debug.LogWarning("[MapBuilder] Note " + note + ": " + problem + ", nothing moved.", source);
            return;
        }
        try {
            MoveEntity(found[0], index, height);
        } catch (InvalidOperationException e) {
            report.missing.Add(note);
            Debug.LogWarning("[MapBuilder] Note " + note + ": " + e.Message + " Nothing moved.", found[0]);
            return;
        }
        report.moved.Add(note);
    }

    /// <summary>
    /// Sets the tile fields x and y of every component that has them and puts the object on that tile.
    /// </summary>
    private static void MoveEntity(GameObject go, Vector2Int index, int height) {
        bool found = false;
        foreach (MonoBehaviour component in go.GetComponents<MonoBehaviour>()) {
            var so = new SerializedObject(component);
            SerializedProperty x = so.FindProperty("x");
            SerializedProperty y = so.FindProperty("y");
            if (x == null || y == null || x.propertyType != SerializedPropertyType.Integer) continue;
            x.intValue = index.x;
            y.intValue = index.y;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            found = true;
        }
        if (!found) throw new InvalidOperationException(go.name + " has no component with tile fields x and y.");
        // Same place as TilemapWorldAdapter.FromSceneIndex + WorldPos.ToUnity with the map origin in cell (0,0).
        go.transform.position = new Vector3(index.x, height - 1 - index.y, go.transform.position.z);
    }

    private static string Coordinates(Vector2Int index) {
        return "(" + index.x + "," + index.y + ")";
    }
}

[CustomEditor(typeof(WorldBuilder))]
public class WorldBuilderEditor : Editor {
    public override void OnInspectorGUI() {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Builds at runtime. The preview below is removed again when the scene is saved.", MessageType.Info);
        if (GUILayout.Button("Preview Map")) {
            MapBuilder.Preview((WorldBuilder)target);
        }
        if (GUILayout.Button("Clear Preview")) {
            ((WorldBuilder)target).Clear();
            EditorSceneManager.MarkSceneDirty(((WorldBuilder)target).gameObject.scene);
        }
    }
}

/// <summary>Removes the editor preview of a WorldBuilder before its scene is saved: the scene file holds no tiles.</summary>
[InitializeOnLoad]
public static class MapPreviewCleaner {
    static MapPreviewCleaner() {
        EditorSceneManager.sceneSaving += (scene, path) => {
            foreach (GameObject root in scene.GetRootGameObjects()) {
                foreach (WorldBuilder builder in root.GetComponentsInChildren<WorldBuilder>(true)) {
                    builder.Clear();
                }
            }
        };
    }
}

[CustomEditor(typeof(MapSource))]
public class MapSourceEditor : Editor {
    public override void OnInspectorGUI() {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        if (GUILayout.Button("Build Map")) {
            MapBuilder.Build((MapSource)target);
        }
    }
}
