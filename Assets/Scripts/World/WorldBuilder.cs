using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

using Scripts;

using UnityEngine;
using UnityEngine.Tilemaps;

using Debug = UnityEngine.Debug;

/// <summary>
/// Builds the level of a <see cref="WorldDefinition"/> at runtime (plan "TombTrail Kartensystem", step 4): reads the
/// text maps of its regions (<see cref="WorldLayout"/>), paints the tilemaps of this grid chunk by chunk
/// (<see cref="WorldPainter"/>), fills the <see cref="WorldMap"/> the GameController takes over, creates the spawns and
/// puts the player and the villagers (notes) on their tiles. The scene itself holds no painted tiles and no spawns.
///
/// Runs before everything else (execution order -30, the GameController has -20): in Awake every figure already
/// stands on its world tile, so the fields x, y of figures and exits in such a scene are world tiles, not the old
/// tile index of the scenes built in the editor (<see cref="GameController.SceneIndexToWorld"/>).
/// In the editor, the MapBuilder paints the same level as a preview (button on this component).
/// </summary>
[DefaultExecutionOrder(-30)]
public class WorldBuilder : MonoBehaviour {
    public const string SpawnRootName = "MapSpawns";

    public WorldDefinition definition;
    [Tooltip("Name of the level in the definition. Empty: the first level.")]
    public string level;
    [Tooltip("Spawned objects land under this parent. Every build replaces them.")]
    public Transform spawnParent;

    public class Report {
        public string level;
        public int width, height, regions, chunks, tiles, spawns;
        public List<string> notes = new List<string>();
        // Scene objects moved onto the tile of their note, for example "Villager (15,22)".
        public List<string> moved = new List<string>();
        // Notes without exactly one scene object of that name.
        public List<string> missing = new List<string>();
        // npcIds of the villagers of the level (spawns and scene objects), in text order.
        public List<string> npcs = new List<string>();
        // Doubled or empty npcIds, deliveries to nobody (NpcController.IdProblems). Also logged as errors.
        public List<string> problems = new List<string>();
        public WangCorners.Stats wang;
        public double milliseconds;

        public override string ToString() {
            string text = level + ": " + width + "x" + height + ", " + regions + " region(s), " + chunks + " chunks, " + spawns + " spawns";
            if (notes.Count > 0) text += ", notes: " + string.Join(", ", notes);
            if (missing.Count > 0) text += ", not in the scene: " + string.Join(", ", missing);
            if (npcs.Count > 0) text += ", npcs: " + string.Join(", ", npcs);
            if (problems.Count > 0) text += ", PROBLEMS: " + string.Join("; ", problems);
            if (wang != null) text += ", " + wang;
            return text + ", " + milliseconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " ms";
        }
    }

    /// <summary>The builder of the loaded scene, or null in scenes built in the editor.</summary>
    public static WorldBuilder Current { get; private set; }

    /// <summary>The tiles of the built level. Null before the build.</summary>
    public WorldMap World { get; private set; }

    public WorldLayout Layout { get; private set; }

    public Report LastReport { get; private set; }

    private void Awake() {
        Current = this;
        Build(null);
    }

    private void OnDestroy() {
        if (Current == this) Current = null;
    }

    /// <summary>True if this builder belongs to the scene of <paramref name="other"/>.</summary>
    public static bool BuildsSceneOf(GameObject other) {
        return Current != null && Current.gameObject.scene == other.scene;
    }

    /// <summary>
    /// Builds the level. <paramref name="instantiate"/> creates a spawn from its prefab under the given parent; null means
    /// Object.Instantiate (the editor preview passes PrefabUtility.InstantiatePrefab to keep the prefab link).
    /// </summary>
    public Report Build(Func<GameObject, Transform, GameObject> instantiate) {
        Stopwatch watch = Stopwatch.StartNew();
        if (definition == null) throw new InvalidOperationException(name + ": the WorldBuilder has no WorldDefinition.");
        WorldDefinition.Level lvl = definition.FindLevel(level);
        if (lvl == null) throw new InvalidOperationException(definition.name + " has no level '" + level + "'.");
        var regions = new List<WorldLayout.RegionText>();
        foreach (WorldDefinition.Region region in lvl.regions) {
            if (region.map == null) throw new InvalidOperationException("Region " + region.name + " has no map text.");
            regions.Add(new WorldLayout.RegionText { name = region.name, rows = MapText.ParseRows(region.map.text), origin = region.Origin });
        }
        char fill = string.IsNullOrEmpty(lvl.fill) ? WangCorners.NoTerrain : lvl.fill[0];
        Layout = WorldLayout.Read(lvl.legend, regions, fill);

        Tilemap floor = ChildTilemapWithTag("FloorTilemap");
        Tilemap obstacles = ChildTilemapWithTag("Walls");
        // Every tilemap under the grid belongs to the map, including decoration and the fog of war.
        foreach (Tilemap tilemap in GetComponentsInChildren<Tilemap>(true)) {
            tilemap.ClearAllTiles();
        }
        var report = new Report {
            level = lvl.name, width = Layout.Bounds.width, height = Layout.Bounds.height, regions = regions.Count,
            chunks = Layout.ChunkCoords().Count, tiles = Layout.TileCount,
        };
        report.wang = WorldPainter.Paint(Layout, floor, obstacles);
        World = Layout.ToWorldMap();

        Transform root = ResetSpawnRoot();
        // Spawns wake up only after their tile fields are set: the root is off while they are created.
        bool wasActive = root.gameObject.activeSelf;
        root.gameObject.SetActive(false);
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) throw new InvalidOperationException("The scene has no object tagged Player.");
        foreach (WorldLayout.Placement p in Layout.Placements) {
            switch (p.entry.kind) {
                case MapSymbolKind.PlayerStart:
                    Place(player, p.tile);
                    break;
                case MapSymbolKind.Spawn:
                    GameObject spawned = instantiate != null ? instantiate(p.entry.prefab, root) : Instantiate(p.entry.prefab, root);
                    spawned.name = SpawnName(p.entry.prefab, p.tile);
                    Place(spawned, p.tile);
                    report.spawns++;
                    break;
                case MapSymbolKind.Note:
                    report.notes.Add(p.entry.label + " " + p.tile);
                    MoveNamedObject(root, p.entry.label, p.tile, report);
                    break;
            }
        }
        root.gameObject.SetActive(wasActive);
        CheckVillagers(report);

        Camera camera = Camera.main;
        if (camera != null) {
            // Start on the player instead of flying there.
            camera.transform.position = new Vector3(player.transform.position.x, player.transform.position.y, camera.transform.position.z);
        }
        report.milliseconds = watch.Elapsed.TotalMilliseconds;
        LastReport = report;
        Debug.Log("[WorldBuilder] Built " + report, this);
        return report;
    }

    /// <summary>
    /// Villagers are found by their npcId (plan "TombTrail Kartensystem", step 5): every id exists exactly once in the level and
    /// every delivery goes to an id that exists. A violation is a content error, logged but the level still builds.
    /// </summary>
    private void CheckVillagers(Report report) {
        // The spawn root may be inactive and the figures have not woken up yet: look at the objects of the scene itself.
        List<NpcController> villagers = gameObject.scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<NpcController>(true))
            .ToList();
        report.npcs.AddRange(villagers.Select(v => v.NpcId));
        report.problems.AddRange(NpcController.IdProblems(villagers));
        foreach (string problem in report.problems) {
            Debug.LogError("[WorldBuilder] " + problem, this);
        }
    }

    /// <summary>Name of a spawn: prefab name and world tile, for example "RingBat (25,42)".</summary>
    public static string SpawnName(GameObject prefab, WorldPos tile) {
        return prefab.name + " " + tile;
    }

    /// <summary>The world tile of a text tile of a region of the built level.</summary>
    public WorldPos TextToWorld(string regionName, int col, int row) {
        WorldDefinition.Region region = definition.FindLevel(level)?.FindRegion(regionName);
        if (region == null) throw new InvalidOperationException("The level has no region '" + regionName + "'.");
        return region.TextToWorld(col, row);
    }

    /// <summary>Removes the spawns and the painted tiles (editor preview: the scene file keeps no tiles).</summary>
    public void Clear() {
        foreach (Tilemap tilemap in GetComponentsInChildren<Tilemap>(true)) {
            tilemap.ClearAllTiles();
        }
        Transform root = spawnParent != null ? spawnParent : GameObject.Find(SpawnRootName)?.transform;
        if (root != null) {
            for (int i = root.childCount - 1; i >= 0; i--) DestroyImmediate(root.GetChild(i).gameObject);
        }
        World = null;
        Layout = null;
    }

    private Tilemap ChildTilemapWithTag(string tag) {
        foreach (Tilemap tilemap in GetComponentsInChildren<Tilemap>(true)) {
            if (tilemap.CompareTag(tag)) return tilemap;
        }
        throw new InvalidOperationException(name + " has no tilemap tagged " + tag + " under it.");
    }

    private Transform ResetSpawnRoot() {
        if (spawnParent == null) {
            GameObject existing = GameObject.Find(SpawnRootName);
            spawnParent = existing != null ? existing.transform : new GameObject(SpawnRootName).transform;
        }
        // Immediately: a spawn left over from an editor preview must not wake up next to the new one.
        for (int i = spawnParent.childCount - 1; i >= 0; i--) {
            DestroyImmediate(spawnParent.GetChild(i).gameObject);
        }
        return spawnParent;
    }

    /// <summary>
    /// Notes mark things placed by hand in the scene (villagers). The scene object named like the note's label moves
    /// onto the note's tile. A missing object is only a warning: the level still builds.
    /// </summary>
    private void MoveNamedObject(Transform spawnRoot, string label, WorldPos tile, Report report) {
        string note = label + " " + tile;
        List<GameObject> found = gameObject.scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => t.name == label && !t.IsChildOf(spawnRoot))
            .Select(t => t.gameObject)
            .ToList();
        if (found.Count != 1) {
            report.missing.Add(note);
            string problem = found.Count == 0 ? "the scene has no object named '" + label + "'" : "the scene has " + found.Count + " objects named '" + label + "'";
            Debug.LogWarning("[WorldBuilder] Note " + note + ": " + problem + ", nothing moved.", this);
            return;
        }
        try {
            Place(found[0], tile);
        } catch (InvalidOperationException e) {
            report.missing.Add(note);
            Debug.LogWarning("[WorldBuilder] Note " + note + ": " + e.Message + " Nothing moved.", found[0]);
            return;
        }
        report.moved.Add(note);
    }

    /// <summary>
    /// Sets the tile fields x and y of every component that has them to the world tile and puts the object on its
    /// Unity position (x, -y).
    /// </summary>
    public static void Place(GameObject go, WorldPos tile) {
        bool found = false;
        foreach (MonoBehaviour component in go.GetComponents<MonoBehaviour>()) {
            FieldInfo x = TileField(component.GetType(), "x");
            FieldInfo y = TileField(component.GetType(), "y");
            if (x == null || y == null) continue;
            x.SetValue(component, tile.x);
            y.SetValue(component, tile.y);
            found = true;
        }
        if (!found) throw new InvalidOperationException(go.name + " has no component with tile fields x and y.");
        Vector3Int unity = tile.ToUnity();
        go.transform.position = new Vector3(unity.x, unity.y, go.transform.position.z);
    }

    private static readonly Dictionary<(Type, string), FieldInfo> tileFields = new Dictionary<(Type, string), FieldInfo>();

    private static FieldInfo TileField(Type type, string fieldName) {
        if (tileFields.TryGetValue((type, fieldName), out FieldInfo cached)) return cached;
        FieldInfo field = null;
        for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType) {
            field = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field != null) break;
        }
        // Serialized int fields only, like the scenes store them (MapBuilder sets them through SerializedObject).
        if (field != null && ( field.FieldType != typeof(int) || field.IsNotSerialized || !( field.IsPublic || field.IsDefined(typeof(SerializeField), true) ) )) field = null;
        tileFields[(type, fieldName)] = field;
        return field;
    }
}
