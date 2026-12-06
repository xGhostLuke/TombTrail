#if UNITY_EDITOR
using System;
using System.Linq;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.Tilemaps;

// Temporary tool of the agent. Lives outside the repository and is never committed.
public static partial class AgentSceneTool {
    private const string TilePlaceholderFolder = "Assets/Sprites/Placeholders/Tiles";
    private const string TileAssetFolder = "Assets/Maps/Tiles";
    private const string OpenWorldLegendPath = "Assets/Maps/OpenWorld.asset";
    private const string OpenWorldMapPath = "Assets/Maps/OpenWorld.txt";
    private const string SkeletonPrefabPath = "Assets/Prefabs/Skeleton.prefab";
    private const string RingBatPrefabPath = "Assets/Prefabs/RingBat.prefab";
    private const string StairsDownPrefabPath = "Assets/Prefabs/StairsDown.prefab";
    private const string StairsUpPrefabPath = "Assets/Prefabs/StairsUp.prefab";
    private const string CryptGuardianPrefabPath = "Assets/Prefabs/CryptGuardian.prefab";
    // PixelLab art (reduced to the palette with Tools/Art/reduce_to_palette.py); the flat placeholders are only the fallback if a file is missing.
    private const string StairsDownSpritePath = "Assets/Sprites/Tiles/StairsDown.png";
    private const string StairsUpSpritePath = "Assets/Sprites/Tiles/StairsUp.png";
    private const string StairsDownPlaceholderPath = "Assets/Sprites/Placeholders/StairsDown.png";
    private const string StairsUpPlaceholderPath = "Assets/Sprites/Placeholders/StairsUp.png";
    private const string CryptGuardianSpritePath = "Assets/Sprites/Characters/CryptGuardian.png";
    private const string GuardianBladeSpritePath = "Assets/Sprites/Items/GuardianBlade.png";
    private const string GuardianBladePath = "Assets/Items/GuardianBlade.asset";
    private const string SkeletonSpritePath = "Assets/Sprites/basic asset pack/Basic Undead Animations/Decrepit Bones/DecrepitBones.png";
    private const string OpenWorldTestScenePath = "Assets/__AgentTemp/OpenWorldTest.unity";

    private static readonly string[] TileNames = { "Grass", "Path", "CaveFloor", "Water", "Rock", "Tree", "HouseWall" };

    /// <summary>
    /// Plan step 4: import settings for the placeholder tiles, one Tile asset per tile, the skeleton prefab
    /// (variant of Bat), the ring bat (variant of Bat that drops the silver ring, step 5) and the legend
    /// Assets/Maps/OpenWorld.asset with every symbol of OpenWorld.txt.
    /// Runs again without harm: existing assets are updated in place, so their GUIDs stay.
    /// </summary>
    public static void BuildOpenWorldLegend() {
        ImportDungeonArt();
        foreach (string name in TileNames) ConfigureTileTexture(TilePlaceholderFolder + "/" + name + ".png");
        if (!AssetDatabase.IsValidFolder(TileAssetFolder)) AssetDatabase.CreateFolder("Assets/Maps", "Tiles");

        Tile grass = TileAsset("Grass", Tile.ColliderType.None);
        Tile path = TileAsset("Path", Tile.ColliderType.None);
        Tile cave = TileAsset("CaveFloor", Tile.ColliderType.None);
        Tile water = TileAsset("Water", Tile.ColliderType.Sprite);
        Tile rock = TileAsset("Rock", Tile.ColliderType.Sprite);
        Tile tree = TileAsset("Tree", Tile.ColliderType.Sprite);
        Tile wall = TileAsset("HouseWall", Tile.ColliderType.Sprite);

        GameObject bat = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Bat.prefab");
        GameObject dummy = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/TrainingDummie.prefab");
        if (bat == null || dummy == null) throw new Exception("Bat or TrainingDummie prefab missing");
        GameObject skeleton = SkeletonPrefab(bat);
        GameObject ringBat = RingBatPrefab(bat);
        // Plan "Szenenwechsel und Dungeons" step 4: stairs (SceneExit) and the crypt guardian placeholder.
        GameObject stairsDown = StairsPrefab(StairsDownPrefabPath, bat, "dungeon1_down", "Dungeon1", "dungeon1_up", StairsDownSpritePath, StairsDownPlaceholderPath);
        GameObject stairsUp = StairsPrefab(StairsUpPrefabPath, bat, "dungeon1_up", "OpenWorld", "dungeon1_down", StairsUpSpritePath, StairsUpPlaceholderPath);
        GameObject guardian = CryptGuardianPrefab(skeleton);

        MapLegend legend = AssetDatabase.LoadAssetAtPath<MapLegend>(OpenWorldLegendPath);
        if (legend == null) {
            legend = ScriptableObject.CreateInstance<MapLegend>();
            AssetDatabase.CreateAsset(legend, OpenWorldLegendPath);
        }
        legend.entries.Clear();
        Terrain(legend, ".", "Grass", grass, null);
        Terrain(legend, ",", "Path", path, null);
        Terrain(legend, "_", "Cave floor", cave, null);
        Terrain(legend, "~", "Water", null, water);
        Terrain(legend, "#", "Rock", null, rock);
        Terrain(legend, "T", "Tree", grass, tree);
        Terrain(legend, "=", "House wall", null, wall);
        legend.Find('=').ground = ","; // plan step 8: the path shows around the houses on the terrain view
        legend.entries.Add(new MapLegend.Entry { symbol = "P", label = "Player start", kind = Scripts.MapSymbolKind.PlayerStart, ground = "," });
        legend.entries.Add(new MapLegend.Entry { symbol = "b", label = "Bat", kind = Scripts.MapSymbolKind.Spawn, prefab = bat, ground = "." });
        legend.entries.Add(new MapLegend.Entry { symbol = "B", label = "Bat with ring", kind = Scripts.MapSymbolKind.Spawn, prefab = ringBat, ground = "." });
        legend.entries.Add(new MapLegend.Entry { symbol = "s", label = "Skeleton", kind = Scripts.MapSymbolKind.Spawn, prefab = skeleton, ground = "_" });
        legend.entries.Add(new MapLegend.Entry { symbol = "D", label = "Training dummy", kind = Scripts.MapSymbolKind.Spawn, prefab = dummy, ground = "," });
        legend.entries.Add(new MapLegend.Entry { symbol = "V", label = "Villager", kind = Scripts.MapSymbolKind.Note, ground = "," });
        legend.entries.Add(new MapLegend.Entry { symbol = "R", label = "Traveler", kind = Scripts.MapSymbolKind.Note, ground = "." });
        // Story step 9: the new villagers of the village (scene objects of these names, AgentSceneTool.Story.cs).
        legend.entries.Add(new MapLegend.Entry { symbol = "W", label = "Wenna", kind = Scripts.MapSymbolKind.Note, ground = "," });
        legend.entries.Add(new MapLegend.Entry { symbol = "M", label = "Bram", kind = Scripts.MapSymbolKind.Note, ground = "," });
        legend.entries.Add(new MapLegend.Entry { symbol = "K", label = "Tamsin", kind = Scripts.MapSymbolKind.Note, ground = "," });
        // Dungeon1.txt uses the same legend; its player start and bats stand on cave floor instead of path and grass.
        legend.entries.Add(new MapLegend.Entry { symbol = ">", label = "Stairs down to Dungeon1", kind = Scripts.MapSymbolKind.Spawn, prefab = stairsDown, ground = "_" });
        legend.entries.Add(new MapLegend.Entry { symbol = "<", label = "Stairs up to OpenWorld", kind = Scripts.MapSymbolKind.Spawn, prefab = stairsUp, ground = "_" });
        legend.entries.Add(new MapLegend.Entry { symbol = "@", label = "Player start in a cave", kind = Scripts.MapSymbolKind.PlayerStart, ground = "_" });
        legend.entries.Add(new MapLegend.Entry { symbol = "c", label = "Bat in a cave", kind = Scripts.MapSymbolKind.Spawn, prefab = bat, ground = "_" });
        legend.entries.Add(new MapLegend.Entry { symbol = "G", label = "Crypt guardian", kind = Scripts.MapSymbolKind.Spawn, prefab = guardian, ground = "_" });
        EditorUtility.SetDirty(legend);
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] Legend built with " + legend.entries.Count + " entries");
    }

    /// <summary>
    /// Builds OpenWorld.txt with the legend into a throwaway copy of Level1 (under Assets/__AgentTemp, removed by
    /// run.sh), checks the report and renders three 1080p pictures (village, cave, forest) into AGENT_SNAP_DIR.
    /// </summary>
    public static void CheckOpenWorldLegend() {
        if (!AssetDatabase.CopyAsset(ScenePath, OpenWorldTestScenePath)) throw new Exception("Scene copy failed");
        var scene = EditorSceneManager.OpenScene(OpenWorldTestScenePath);
        foreach (var entity in UnityEngine.Object.FindObjectsByType<EntityController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            if (entity is PlayerController) continue;
            UnityEngine.Object.DestroyImmediate(entity.gameObject);
        }
        foreach (var npc in UnityEngine.Object.FindObjectsByType<NpcController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            UnityEngine.Object.DestroyImmediate(npc.gameObject);
        }
        var floor = GameObject.FindGameObjectWithTag("FloorTilemap").GetComponent<Tilemap>();
        var walls = GameObject.FindGameObjectWithTag("Walls").GetComponent<Tilemap>();
        var legend = AssetDatabase.LoadAssetAtPath<MapLegend>(OpenWorldLegendPath);
        var text = AssetDatabase.LoadAssetAtPath<TextAsset>(OpenWorldMapPath);
        if (legend == null || text == null) throw new Exception("Legend or map text missing");

        var source = floor.transform.parent.gameObject.AddComponent<MapSource>();
        source.map = text;
        source.legend = legend;
        string report = Build(source).ToString();
        Debug.Log("[TOOL] open world build: " + report);

        string[] rows = (string[])ParseRows(text.text);
        int height = rows.Length, width = rows[0].Length;
        int spawns = rows.Sum(r => r.Count(ch => "bBsD>".IndexOf(ch) >= 0));
        int skeletonCount = rows.Sum(r => r.Count(ch => ch == 's'));
        ToolCheck("Bericht nennt " + spawns + " Spawns", report.Contains(spawns + " spawns"), report);
        ToolCheck("Notizen Bewohner und Reisender", report.Contains("Villager (") && report.Contains("Traveler ("), report);
        ToolCheck("Hindernis-Bounds " + width + "x" + height, walls.cellBounds.size.x == width && walls.cellBounds.size.y == height, walls.cellBounds.ToString());
        // Rock has no floor beneath it, so the floor stops one cell inside the rock border.
        ToolCheck("Boden-Bounds " + (width - 2) + "x" + (height - 2) + " ab (1,1)", floor.cellBounds.xMin == 1 && floor.cellBounds.yMin == 1 && floor.cellBounds.size.x == width - 2 && floor.cellBounds.size.y == height - 2, floor.cellBounds.ToString());
        var spawnRoot = GameObject.Find("MapSpawns");
        int skeletons = spawnRoot == null ? -1 : Enumerable.Range(0, spawnRoot.transform.childCount).Count(i => spawnRoot.transform.GetChild(i).name.StartsWith("Skeleton"));
        ToolCheck(skeletonCount + " Skelette gesetzt", skeletons == skeletonCount, "skeletons=" + skeletons);
        var player = GameObject.FindGameObjectWithTag("Player");
        ToolCheck("Spieler steht auf dem Dorfplatz", player.transform.position == FirstCell(rows, 'P'), player.transform.position.ToString());

        LegendSnap("openworld_village.png", player.transform.position);
        LegendSnap("openworld_cave.png", FirstCell(rows, 's'));
        LegendSnap("openworld_forest.png", FirstCell(rows, 'b'));

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Open world legend check done");
    }

    private static void Terrain(MapLegend legend, string symbol, string label, TileBase floor, TileBase obstacle) {
        legend.entries.Add(new MapLegend.Entry { symbol = symbol, label = label, kind = Scripts.MapSymbolKind.Terrain, floor = floor, obstacle = obstacle });
    }

    // STYLE.md section 6: Sprite, PPU 32, point filter, no compression, no mip maps, full rect, centre pivot.
    private static void ConfigureTileTexture(string path) {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new Exception("No texture at " + path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 32;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
    }

    private static Tile TileAsset(string name, Tile.ColliderType collider) {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TilePlaceholderFolder + "/" + name + ".png");
        if (sprite == null) throw new Exception("Sprite missing: " + name);
        string path = TileAssetFolder + "/" + name + ".asset";
        var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null) {
            tile = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile, path);
        }
        // Keep the PixelLab sprite that ImportOpenWorldArt set; the placeholder only fills a new tile.
        if (tile.sprite == null) tile.sprite = sprite;
        tile.colliderType = collider;
        tile.color = Color.white;
        EditorUtility.SetDirty(tile);
        return tile;
    }

    // Variant of Bat with the skeleton sprite of the basic asset pack. Stats stay those of the bat until step 5 tunes them.
    private static GameObject SkeletonPrefab(GameObject bat) {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonPrefabPath);
        if (existing != null) return TuneSkeleton(existing);
        var sprite = AssetDatabase.LoadAllAssetsAtPath(SkeletonSpritePath).OfType<Sprite>().FirstOrDefault(s => s.name == "DecrepitBones_0");
        if (sprite == null) throw new Exception("Skeleton sprite DecrepitBones_0 missing");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(bat);
        instance.name = "Skeleton";
        instance.GetComponent<SpriteRenderer>().sprite = sprite;
        var so = new SerializedObject(instance.GetComponent<EnemyController>());
        so.FindProperty("entityName").stringValue = "Skeleton";
        so.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(instance, SkeletonPrefabPath);
        UnityEngine.Object.DestroyImmediate(instance);
        if (prefab == null) throw new Exception("Skeleton prefab not saved");
        Debug.Log("[TOOL] Skeleton prefab created as variant of Bat");
        return TuneSkeleton(prefab);
    }

    // The skeleton holds 20 health (the bat 10): at the cave passage two of them wake at once, with the Broken Sword
    // (10 damage) each takes two blows. A variant override, so the crypt guardian (its own 40) stays as it is.
    // Runs on every build and also alone as AgentSceneTool.TuneSkeleton: an existing prefab is brought to the value, too.
    private const int SkeletonMaxHealth = 20;
    // Step 4b (2026-12-06): since A* sees the figures both skeletons of the cave strike together; at 10 damage the straight walk
    // with the Broken Sword was fatal, at 7 it ends with 8 of 60 health. The bat keeps its 10.
    private const int SkeletonAttackDamage = 7;

    public static void TuneSkeleton() {
        TuneSkeleton(AssetDatabase.LoadAssetAtPath<GameObject>(SkeletonPrefabPath));
    }

    private static GameObject TuneSkeleton(GameObject prefab) {
        if (prefab == null) throw new Exception("Skeleton prefab missing");
        string path = AssetDatabase.GetAssetPath(prefab);
        var root = PrefabUtility.LoadPrefabContents(path);
        try {
            var so = new SerializedObject(root.GetComponent<EnemyController>());
            var health = so.FindProperty("maxHealth");
            var damage = so.FindProperty("attackDamage");
            // Story step 5 (track L): a skeleton gives 1 to 3 marks on its death (EnemyController marksMin/marksMax).
            var marksMin = so.FindProperty("marksMin");
            var marksMax = so.FindProperty("marksMax");
            if (health.intValue != SkeletonMaxHealth || damage.intValue != SkeletonAttackDamage || marksMin.intValue != 1 || marksMax.intValue != 3) {
                health.intValue = SkeletonMaxHealth;
                damage.intValue = SkeletonAttackDamage;
                marksMin.intValue = 1;
                marksMax.intValue = 3;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[TOOL] Skeleton maxHealth " + SkeletonMaxHealth + ", attackDamage " + SkeletonAttackDamage + ", marks 1-3");
            }
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    // Variant of Bat that drops the villager's silver ring. The map places it (symbol B), so a rebuild of the map
    // keeps the ring quest's target; a drop set on a spawned instance would be lost with the next build.
    private static GameObject RingBatPrefab(GameObject bat) {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(RingBatPrefabPath);
        if (existing != null) return existing;
        var ring = AssetDatabase.LoadAssetAtPath<ItemObject>("Assets/Items/SilverRing.asset");
        if (ring == null) throw new Exception("SilverRing.asset missing");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(bat);
        instance.name = "RingBat";
        var so = new SerializedObject(instance.GetComponent<EnemyController>());
        var drops = so.FindProperty("itemDrops");
        drops.arraySize = 1;
        drops.GetArrayElementAtIndex(0).objectReferenceValue = ring;
        so.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(instance, RingBatPrefabPath);
        UnityEngine.Object.DestroyImmediate(instance);
        if (prefab == null) throw new Exception("RingBat prefab not saved");
        Debug.Log("[TOOL] RingBat prefab created as variant of Bat");
        return prefab;
    }

    /// <summary>
    /// Import settings (STYLE.md section 6) for the PixelLab sprites of the dungeon (stairs, crypt guardian, Guardian's Blade) that sit in the
    /// project, and the new sprite on GuardianBlade.asset. Files that are missing are skipped; the callers fall back to the placeholders.
    /// Repeatable, the GUIDs stay. The ability icons are not touched here: BuildAbilityAssets keeps an existing PNG.
    /// </summary>
    private static void ImportDungeonArt() {
        foreach (string path in new[] { StairsDownSpritePath, StairsUpSpritePath, CryptGuardianSpritePath, GuardianBladeSpritePath }) {
            if (!System.IO.File.Exists(path)) {
                Debug.Log("[TOOL] skipped, missing: " + path);
                continue;
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            ConfigureTexture(path, SpriteImportMode.Single);
        }
        var bladeSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GuardianBladeSpritePath);
        var blade = AssetDatabase.LoadAssetAtPath<ItemObject>(GuardianBladePath);
        if (bladeSprite != null && blade != null) {
            var so = new SerializedObject(blade);
            so.FindProperty("ItemSprite").objectReferenceValue = bladeSprite;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(blade);
            AssetDatabase.SaveAssets();
        }
    }

    /// <summary>
    /// Stairs into another scene: SceneExit with its ids, the PixelLab sprite (Tiles/StairsDown.png, StairsUp.png; the flat placeholders in Placeholders/ only if
    /// the file is missing) on the Entities layer one step below the figures, so the fog hides it. Saved again on every run: the GUID stays,
    /// the values follow this code.
    /// </summary>
    private static GameObject StairsPrefab(string path, GameObject bat, string exitId, string targetScene, string targetExitId, string spritePath, string fallbackPath) {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (sprite == null) sprite = AssetDatabase.LoadAssetAtPath<Sprite>(fallbackPath);
        if (sprite == null) throw new Exception("Stairs sprite missing: " + spritePath + " and " + fallbackPath);
        var batRenderer = bat.GetComponent<SpriteRenderer>();
        var go = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = batRenderer.sharedMaterial;
        renderer.sortingLayerID = batRenderer.sortingLayerID;
        renderer.sortingOrder = batRenderer.sortingOrder - 1;
        var exit = go.AddComponent<SceneExit>();
        var so = new SerializedObject(exit);
        so.FindProperty("exitId").stringValue = exitId;
        so.FindProperty("targetScene").stringValue = targetScene;
        so.FindProperty("targetExitId").stringValue = targetExitId;
        so.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
        if (prefab == null) throw new Exception("Stairs prefab not saved: " + path);
        Debug.Log("[TOOL] " + path + ": " + exitId + " -> " + targetScene + " / " + targetExitId);
        return prefab;
    }

    // Placeholder of the crypt guardian (plan step 4): variant of Skeleton with more health and a red tint.
    // Step 7: 40 health, 12 damage, drops the Guardian's Blade. Saved again on every run, the GUID stays.
    private static GameObject CryptGuardianPrefab(GameObject skeleton) {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(skeleton);
        instance.name = "CryptGuardian";
        // The PixelLab Gruftwaechter (Characters/CryptGuardian.png, south view, palette-reduced) replaces the red-tinted skeleton.
        // Fallback if the file is missing: the Tallyman of the story art, then the red tint.
        var tallyman = AssetDatabase.LoadAssetAtPath<Sprite>(CryptGuardianSpritePath);
        if (tallyman == null) tallyman = AssetDatabase.LoadAssetAtPath<Sprite>(TallymanSpritePath);
        if (tallyman != null) {
            instance.GetComponent<SpriteRenderer>().sprite = tallyman;
            instance.GetComponent<SpriteRenderer>().color = Color.white;
        } else {
            instance.GetComponent<SpriteRenderer>().color = new Color(1f, 0.55f, 0.55f);
        }
        var so = new SerializedObject(instance.GetComponent<EnemyController>());
        so.FindProperty("entityName").stringValue = "The Tallyman"; // story step 9; the prefab keeps its name CryptGuardian
        so.FindProperty("maxHealth").intValue = 40;
        so.FindProperty("attackDamage").intValue = 12;
        so.FindProperty("xpReward").intValue = 25;
        // Step 7: the guardian always drops the Guardian's Blade (legacy itemDrops, no loot table needed).
        var blade = AssetDatabase.LoadAssetAtPath<ItemObject>(GuardianBladePath);
        if (blade == null) throw new Exception("GuardianBlade asset missing");
        var drops = so.FindProperty("itemDrops");
        drops.arraySize = 1;
        drops.GetArrayElementAtIndex(0).objectReferenceValue = blade;
        // Story step 5 (track L): the Tallyman also drops the Ledger while the run needs it; the skeleton marks (1-3) do not apply to him.
        var ledger = AssetDatabase.LoadAssetAtPath<ItemObject>("Assets/Items/Ledger.asset");
        if (ledger == null) throw new Exception("Ledger asset missing");
        so.FindProperty("ledgerDrop").objectReferenceValue = ledger;
        so.FindProperty("marksMin").intValue = 0;
        so.FindProperty("marksMax").intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(instance, CryptGuardianPrefabPath);
        UnityEngine.Object.DestroyImmediate(instance);
        if (prefab == null) throw new Exception("CryptGuardian prefab not saved");
        return prefab;
    }

    // World position of the first cell with this symbol, same formula as MapBuilder.MoveEntity.
    private static Vector3 FirstCell(string[] rows, char symbol) {
        for (int row = 0; row < rows.Length; row++) {
            int col = rows[row].IndexOf(symbol);
            if (col >= 0) return new Vector3(col + 1, rows.Length - 1 - row, 0);
        }
        throw new Exception("Symbol not in map: " + symbol);
    }

    // 1080p picture at zoom 2 of the 32 px style (orthographic size 1080 / 128), no UI, no fog (edit mode).
    private static void LegendSnap(string file, Vector3 position) {
        var dir = Environment.GetEnvironmentVariable("AGENT_SNAP_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        var cam = Camera.main;
        cam.transform.position = new Vector3(position.x, position.y, cam.transform.position.z);
        float ortho = cam.orthographicSize;
        cam.orthographicSize = 1080f / 128f;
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
        cam.orthographicSize = ortho;
        Debug.Log("[TOOL] Bild " + file + " bei " + position + " ortho " + cam.orthographicSize);
    }
}
#endif
