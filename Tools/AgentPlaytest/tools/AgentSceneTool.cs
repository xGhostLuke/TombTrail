#if UNITY_EDITOR
using System;
using System.Linq;

using TMPro;

using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.UI;

// Temporary tool of the agent. Lives outside the repository and is never committed.
public static partial class AgentSceneTool {
    private const string ScenePath = "Assets/Scenes/Level1.unity";

    public static void Resave() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Resave done");
    }

    public static void BuildGameOverWindow() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) throw new Exception("Canvas not found");
        if (GameObject.FindGameObjectWithTag("GameOverWindow") != null) throw new Exception("Window already exists");
        var template = canvas.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.gameObject.name == "LogText");

        var root = new GameObject("GameOverWindow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(GameOverWindowScript));
        root.layer = canvas.layer;
        root.tag = "GameOverWindow";
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(canvas.transform, false);
        rootRect.SetAsLastSibling();
        Stretch(rootRect, Vector2.zero, Vector2.one);
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.75f);

        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var message = CreateText("MessageText", rootRect, template, "Game Over");
        Stretch(message.rectTransform, new Vector2(0.2f, 0.55f), new Vector2(0.8f, 0.75f));

        var buttonObject = new GameObject("RestartButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.layer = canvas.layer;
        var buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(rootRect, false);
        Stretch(buttonRect, new Vector2(0.4f, 0.35f), new Vector2(0.6f, 0.47f));
        buttonObject.GetComponent<Image>().color = new Color(0.25f, 0.25f, 0.25f, 1f);

        var label = CreateText("RestartLabel", buttonRect, template, "Restart");
        Stretch(label.rectTransform, Vector2.zero, Vector2.one);

        var script = root.GetComponent<GameOverWindowScript>();
        var so = new SerializedObject(script);
        so.FindProperty("cg").objectReferenceValue = group;
        so.FindProperty("messageText").objectReferenceValue = message;
        so.ApplyModifiedPropertiesWithoutUndo();

        UnityEventTools.AddPersistentListener(buttonObject.GetComponent<Button>().onClick, script.RestartLevel);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] GameOverWindow built");
    }

    public static void BuildInventoryWindow() {
        const float cell = 120f, padding = 24f, header = 90f;
        const int columns = 4, rows = 3;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) throw new Exception("Canvas not found");
        if (canvas.GetComponentInChildren<InventoryWindowScript>(true) != null) throw new Exception("Window already exists");
        var template = canvas.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.gameObject.name == "LogText");
        var gameOver = GameObject.FindGameObjectWithTag("GameOverWindow").transform;
        var gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();
        var player = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerController>();

        var root = new GameObject("InventoryWindow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(InventoryWindowScript));
        root.layer = canvas.layer;
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(canvas.transform, false);
        rootRect.SetSiblingIndex(gameOver.GetSiblingIndex()); // below the game over window, so dying still covers it
        rootRect.anchorMin = new Vector2(0f, 0.5f);
        rootRect.anchorMax = new Vector2(0f, 0.5f);
        rootRect.pivot = new Vector2(0f, 0.5f);
        rootRect.sizeDelta = new Vector2(columns * cell + 2 * padding, rows * cell + header + 2 * padding);
        rootRect.anchoredPosition = new Vector2(40f, -309f); // left, between the enemy info and the weapon display: the log fills the right edge
        root.GetComponent<Image>().color = new Color(0.07f, 0.07f, 0.09f, 0.95f);

        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var title = CreateText("Title", rootRect, template, "Inventory (I)");
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.sizeDelta = new Vector2(-2 * padding, header);
        title.rectTransform.anchoredPosition = new Vector2(0f, -padding);

        var gridObject = new GameObject("Grid", typeof(RectTransform));
        gridObject.layer = canvas.layer;
        var gridRect = gridObject.GetComponent<RectTransform>();
        gridRect.SetParent(rootRect, false);
        gridRect.anchorMin = new Vector2(0f, 1f);
        gridRect.anchorMax = new Vector2(0f, 1f);
        gridRect.pivot = new Vector2(0f, 1f);
        gridRect.anchoredPosition = new Vector2(padding, -(header + padding));

        var script = root.GetComponent<InventoryWindowScript>();
        var so = new SerializedObject(script);
        so.FindProperty("cg").objectReferenceValue = group;
        so.FindProperty("gameController").objectReferenceValue = gameController;
        so.FindProperty("grid").objectReferenceValue = gridRect;
        so.FindProperty("cellSize").floatValue = cell;
        so.ApplyModifiedPropertiesWithoutUndo();

        // The placeholder "None" weapon would otherwise land in the pack on the first weapon swap.
        var playerSo = new SerializedObject(player);
        playerSo.FindProperty("weopon").objectReferenceValue = null;
        playerSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] InventoryWindow built");
    }

    public static void MakeWeaponDisplayClickable() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var display = GameObject.FindGameObjectWithTag("CurrentPlayerWeoponDisplay");
        if (display.GetComponent<Button>() != null) throw new Exception("Button already exists");
        var player = GameObject.FindGameObjectWithTag("Player").GetComponent<PlayerController>();
        var button = display.AddComponent<Button>();
        UnityEventTools.AddPersistentListener(button.onClick, player.UnequipWeapon);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Weapon display clickable");
    }

    public static void AddSixthHeart() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var healthbar = GameObject.Find("Healthbar");
        var hearts = healthbar.GetComponentsInChildren<HeartScript>(true)
            .OrderBy(h => new SerializedObject(h).FindProperty("numberOfHeart").intValue).ToArray();
        if (hearts.Length != 5) throw new Exception("Expected 5 hearts, found " + hearts.Length);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Heart.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, healthbar.transform);
        go.name = "Heart (5)";
        var last = (RectTransform)hearts[4].transform;
        var previous = (RectTransform)hearts[3].transform;
        var rect = (RectTransform)go.transform;
        rect.anchorMin = last.anchorMin;
        rect.anchorMax = last.anchorMax;
        rect.pivot = last.pivot;
        rect.sizeDelta = last.sizeDelta;
        rect.localScale = last.localScale;
        rect.anchoredPosition = last.anchoredPosition + (last.anchoredPosition - previous.anchoredPosition);
        Debug.Log("[TOOL] Heart positions: " + string.Join(", ", hearts.Select(h => ((RectTransform)h.transform).anchoredPosition.ToString())) + " new " + rect.anchoredPosition);
        var so = new SerializedObject(go.GetComponent<HeartScript>());
        so.FindProperty("numberOfHeart").intValue = 6;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Sixth heart added");
    }

    public static void AddVillager() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var player = GameObject.FindGameObjectWithTag("Player");
        var playerRenderer = player.GetComponentInChildren<SpriteRenderer>(true);
        if (playerRenderer == null || playerRenderer.sprite == null) throw new Exception("Player sprite not found");
        var ps = playerRenderer.sprite;
        Debug.Log("[TOOL] Player sprite " + ps.name + " rect " + ps.rect + " ppu " + ps.pixelsPerUnit + " pivot " + ps.pivot + " on " + playerRenderer.gameObject.name + " layer " + playerRenderer.sortingLayerName + "/" + playerRenderer.sortingOrder);

        // Same world height as the player sprite, same relative pivot.
        float worldHeight = ps.rect.height / ps.pixelsPerUnit;
        var sprite = CreatePlaceholder("Villager", 16f / worldHeight, new Vector2(ps.pivot.x / ps.rect.width, ps.pivot.y / ps.rect.height), DrawVillager);

        var root = new GameObject("Villager", typeof(NpcController));
        var child = new GameObject("Sprite", typeof(SpriteRenderer));
        child.transform.SetParent(root.transform, false);
        if (playerRenderer.transform != player.transform) {
            child.transform.localPosition = playerRenderer.transform.localPosition;
            child.transform.localScale = playerRenderer.transform.localScale;
        }
        var renderer = child.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerID = playerRenderer.sortingLayerID;
        renderer.sortingOrder = playerRenderer.sortingOrder;

        var so = new SerializedObject(root.GetComponent<NpcController>());
        so.FindProperty("gameController").objectReferenceValue = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();
        so.FindProperty("x").intValue = 5;
        so.FindProperty("y").intValue = 4;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Villager added");
    }

    public static void FixVillagerScale() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var player = GameObject.FindGameObjectWithTag("Player");
        var npc = UnityEngine.Object.FindAnyObjectByType<NpcController>();
        Debug.Log("[TOOL] Player scale " + player.transform.localScale + ", villager scale " + npc.transform.localScale);
        npc.transform.localScale = player.transform.localScale;
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Villager scale fixed");
    }

    public static void PlaceForSlice() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var ring = AssetDatabase.LoadAssetAtPath<ItemObject>("Assets/Items/SilverRing.asset");
        if (ring == null) throw new Exception("Ring not found");

        MoveEnemy("Bat (2)", 29, 10);
        MoveEnemy("Bat (1)", 25, 16);

        var target = GameObject.Find("Bat").GetComponent<EnemyController>();
        var so = new SerializedObject(target);
        if (so.FindProperty("x").intValue != 5 || so.FindProperty("y").intValue != 12) throw new Exception("Bat is not on (5,12)");
        if (so.FindProperty("lootTable").objectReferenceValue != null) throw new Exception("Bat has a loot table");
        var drops = so.FindProperty("itemDrops");
        drops.arraySize = 1;
        drops.GetArrayElementAtIndex(0).objectReferenceValue = ring;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Slice placed");
    }

    private static void MoveEnemy(string name, int x, int y) {
        var enemy = GameObject.Find(name).GetComponent<EnemyController>();
        var so = new SerializedObject(enemy);
        so.FindProperty("x").intValue = x;
        so.FindProperty("y").intValue = y;
        so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(enemy);
    }

    public static void SetQuest() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var npc = UnityEngine.Object.FindAnyObjectByType<NpcController>();
        if (npc == null) throw new Exception("Villager not found");
        var ring = AssetDatabase.LoadAssetAtPath<QuestItemObject>("Assets/Items/SilverRing.asset");
        if (ring == null) throw new Exception("Ring not found");
        var so = new SerializedObject(npc);
        var quest = so.FindProperty("quest");
        quest.FindPropertyRelative("requestedItem").objectReferenceValue = ring;
        quest.FindPropertyRelative("xpReward").intValue = 100;
        quest.FindPropertyRelative("offerText").stringValue = "Villager: A bat stole my silver ring and fled south. Please bring it back!";
        quest.FindPropertyRelative("reminderText").stringValue = "Villager: Please find my silver ring. The bat fled south.";
        quest.FindPropertyRelative("completedText").stringValue = "Villager: My ring! Thank you, you have earned this.";
        quest.FindPropertyRelative("afterText").stringValue = "Villager: Thank you again for the ring.";
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Quest set");
    }

    public static void CreateQuestItem() {
        var sprite = CreatePlaceholder("SilverRing", 100f, new Vector2(0.5f, 0.5f), DrawRing);
        var item = ScriptableObject.CreateInstance<QuestItemObject>();
        item.ItemSprite = sprite;
        AssetDatabase.CreateAsset(item, "Assets/Items/SilverRing.asset");
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] Quest item created");
    }

    private static void DrawRing(Texture2D t) {
        var silver = new Color32(200, 205, 215, 255);
        var dark = new Color32(120, 125, 140, 255);
        var gem = new Color32(90, 170, 240, 255);
        Rect(t, 5, 3, 10, 4, silver);
        Rect(t, 3, 5, 4, 10, silver);
        Rect(t, 11, 5, 12, 10, dark);
        Rect(t, 5, 11, 10, 12, silver);
        Rect(t, 6, 13, 9, 14, gem);
    }

    private static void DrawVillager(Texture2D t) {
        var skin = new Color32(232, 190, 150, 255);
        var tunic = new Color32(46, 139, 87, 255);
        var legs = new Color32(90, 70, 50, 255);
        Rect(t, 6, 11, 9, 14, skin);
        Rect(t, 4, 5, 11, 10, tunic);
        Rect(t, 5, 1, 7, 4, legs);
        Rect(t, 8, 1, 10, 4, legs);
    }

    private static void Rect(Texture2D t, int x0, int y0, int x1, int y1, Color32 c) {
        for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) t.SetPixel(x, y, c);
    }

    private static Sprite CreatePlaceholder(string name, float pixelsPerUnit, Vector2 pivot, Action<Texture2D> draw) {
        System.IO.Directory.CreateDirectory("Assets/Sprites/Placeholders");
        var path = "Assets/Sprites/Placeholders/" + name + ".png";
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        for (int x = 0; x < 16; x++) for (int y = 0; y < 16; y++) tex.SetPixel(x, y, new Color32(0, 0, 0, 0));
        draw(tex);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = pixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) throw new Exception("Placeholder sprite missing: " + path);
        return sprite;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, TextMeshProUGUI template, string text) {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = template.gameObject.layer;
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = template.font;
        tmp.text = text;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 8;
        tmp.fontSizeMax = 72;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max) {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
#endif
