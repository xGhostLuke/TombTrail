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
/// Row 0 of the text is the north edge. Tile indices follow the rest of the game: y counts down from the north edge
/// and x is the column plus one, because the grid sits half a cell to the right of the world origin (GameController
/// stores the obstacle of column c at index c + 1 for the same reason).
/// </summary>
public static class MapBuilder {
    public const string SpawnRootName = "MapSpawns";
    private const string CommentPrefix = "//";

    public class Report {
        public int width, height, spawns;
        public List<string> notes = new List<string>();

        public override string ToString() {
            string text = width + "x" + height + ", " + spawns + " spawns";
            return notes.Count == 0 ? text : text + ", notes: " + string.Join(", ", notes);
        }
    }

    [MenuItem("TombTrail/Build Map From Text")]
    public static void BuildOpenScene() {
        MapSource source = UnityEngine.Object.FindAnyObjectByType<MapSource>();
        if (source == null) {
            throw new InvalidOperationException("The open scene has no MapSource. Add one to the Grid and set its map and legend.");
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

        var report = new Report { width = width, height = height };
        Vector2Int? playerStart = null;
        for (int row = 0; row < height; row++) {
            for (int col = 0; col < width; col++) {
                char symbol = rows[row][col];
                MapLegend.Entry entry = source.legend.Find(symbol);
                if (entry == null) throw new InvalidOperationException("Unknown symbol '" + symbol + "' in row " + row + ", column " + col + ".");
                MapLegend.Entry terrain = TerrainOf(source.legend, entry);

                bool edge = row == 0 || row == height - 1 || col == 0 || col == width - 1;
                if (edge && terrain.obstacle == null) {
                    throw new InvalidOperationException("Row " + row + ", column " + col + " is passable. The map edge must be impassable all around, the game takes its bounds from it.");
                }

                var cell = new Vector3Int(col, height - 1 - row, 0);
                if (terrain.floor != null) floor.SetTile(cell, terrain.floor);
                if (terrain.obstacle != null) obstacles.SetTile(cell, terrain.obstacle);

                var index = new Vector2Int(col + 1, row);
                switch (entry.kind) {
                    case MapSymbolKind.PlayerStart:
                        if (playerStart != null) throw new InvalidOperationException("The map has two player starts, at " + Coordinates(playerStart.Value) + " and " + Coordinates(index) + ".");
                        playerStart = index;
                        break;
                    case MapSymbolKind.Spawn:
                        if (entry.prefab == null) throw new InvalidOperationException("Spawn '" + symbol + "' has no prefab.");
                        var spawned = (GameObject)PrefabUtility.InstantiatePrefab(entry.prefab, spawnRoot);
                        spawned.name = entry.prefab.name + " " + Coordinates(index);
                        MoveEntity(spawned, index, height);
                        report.spawns++;
                        break;
                    case MapSymbolKind.Note:
                        report.notes.Add(entry.label + " " + Coordinates(index));
                        break;
                }
            }
        }
        if (playerStart == null) throw new InvalidOperationException("The map has no player start.");

        floor.CompressBounds();
        obstacles.CompressBounds();
        MoveEntity(player, playerStart.Value, height);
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
    /// Rows of the map without comments and blank lines. All rows must be equally long.
    /// </summary>
    public static string[] ParseRows(string text) {
        string[] rows = text.Replace("\r", "").Split('\n')
            .Select(line => line.TrimEnd())
            .Where(line => line.Length > 0 && !line.StartsWith(CommentPrefix))
            .ToArray();
        if (rows.Length == 0) throw new InvalidOperationException("The map text has no rows.");
        for (int i = 0; i < rows.Length; i++) {
            if (rows[i].Length != rows[0].Length) {
                throw new InvalidOperationException("Row " + i + " has " + rows[i].Length + " columns, row 0 has " + rows[0].Length + ".");
            }
        }
        return rows;
    }

    private static MapLegend.Entry TerrainOf(MapLegend legend, MapLegend.Entry entry) {
        if (entry.kind == MapSymbolKind.Terrain) return entry;
        MapLegend.Entry ground = string.IsNullOrEmpty(entry.ground) ? null : legend.Find(entry.ground[0]);
        if (ground == null || ground.kind != MapSymbolKind.Terrain) {
            throw new InvalidOperationException("Symbol '" + entry.symbol + "' stands on '" + entry.ground + "', which is no terrain of the legend.");
        }
        return ground;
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
        // Same formula as GameController.TileToWorldCoordinate with the map origin in cell (0,0).
        go.transform.position = new Vector3(index.x, height - 1 - index.y, go.transform.position.z);
    }

    private static string Coordinates(Vector2Int index) {
        return "(" + index.x + "," + index.y + ")";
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
