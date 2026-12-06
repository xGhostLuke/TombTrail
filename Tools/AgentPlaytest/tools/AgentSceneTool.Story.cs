#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Tarnwick und erste Story", step 9 (wire the scenes) and the import part of step 10 (PixelLab art).
// Plan "TombTrail Kartensystem", step 5: the five villagers are prefabs under Assets/Prefabs/Npcs (npcId, name, quests,
// dialogues, shop in the prefab) and spawns of the map (legend V, R, W, M, K); the scene OpenWorld holds none.
// BuildOpenWorldScene calls ImportStoryArt, EnsureNpcPrefabs (before the legend, which names the prefabs) and ApplyStory
// (after the map build), so a rebuilt scene gets everything back. ApplyStory also runs alone as SetUpStory, ImportStoryArt
// as AgentSceneTool.ImportStoryArt. Level1 keeps its two villagers as scene objects (SetNpcIdsLevel1), Dungeon1 has none.
public static partial class AgentSceneTool {
    private const string CharacterSpriteFolder = "Assets/Sprites/Characters";
    private const string ItemSpriteFolder = "Assets/Sprites/Items";
    private const string TallymanSpritePath = CharacterSpriteFolder + "/Tallyman.png";
    private const string LedgerSpritePath = ItemSpriteFolder + "/Ledger.png";
    private const string LedgerAssetPath = "Assets/Items/Ledger.asset";
    private const string SilverRingPath = "Assets/Items/SilverRing.asset";
    private const string StoryDialogueFolder = "Assets/Dialogues/";

    // Raw south sprite (Art/PixelLab), target in the project. Not imported on purpose: FortressWall, Well, Forge (fortress map).
    private static readonly string[][] StoryArt = {
        new[] { "Art/PixelLab/Wenna/rotations/south.png", CharacterSpriteFolder + "/Wenna.png" },
        new[] { "Art/PixelLab/Bram/rotations/south.png", CharacterSpriteFolder + "/Bram.png" },
        new[] { "Art/PixelLab/Tamsin/rotations/south.png", CharacterSpriteFolder + "/Tamsin.png" },
        new[] { "Art/PixelLab/Tallyman/rotations/south.png", TallymanSpritePath },
        new[] { "Art/PixelLab/Ledger/ledger.png", LedgerSpritePath },
    };

    // Prefab name (= legend label), name in the dialogue window, talk dialogue, merchant id (empty: no shop).
    private static readonly string[][] StoryVillagers = {
        new[] { "Wenna", "Wenna Rook", "Wenna", "wenna" },
        new[] { "Bram", "Bram Coldwell", "Bram", "" },
        new[] { "Tamsin", "Tamsin Hale", "Tamsin", "" },
    };

    public const string NpcPrefabFolder = "Assets/Prefabs/Npcs";

    // Prefab name (= legend label), npcId, scene object the prefab is made from the first time (the villager and the
    // traveler of Level1, the new three copy the villager), legend symbol.
    private static readonly string[][] NpcSpecs = {
        new[] { "Oswin", "oswin", "Villager", "V" },
        new[] { "Fenn", "fenn", "Traveler", "R" },
        new[] { "Wenna", "wenna", "Villager", "W" },
        new[] { "Bram", "bram", "Villager", "M" },
        new[] { "Tamsin", "tamsin", "Villager", "K" },
    };

    public static string NpcPrefabPath(string prefabName) {
        return NpcPrefabFolder + "/" + prefabName + ".prefab";
    }

    // The prefab's villager component (the asset itself, SerializedObject changes it in place).
    private static NpcController NpcAsset(string prefabName) {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NpcPrefabPath(prefabName));
        if (prefab == null) throw new Exception("Villager prefab missing: " + NpcPrefabPath(prefabName) + ", run BuildOpenWorldScene");
        return prefab.GetComponent<NpcController>();
    }

    /// <summary>
    /// Imports the story art: the three villagers and the Tallyman to Assets/Sprites/Characters/, the ledger to
    /// Assets/Sprites/Items/ (STYLE.md section 6: PPU 32, point filter, no compression, full rect, centre pivot) and
    /// gives Ledger.asset the new sprite instead of the parcel placeholder. Repeatable, the GUIDs stay.
    /// </summary>
    public static void ImportStoryArt() {
        if (!AssetDatabase.IsValidFolder(ItemSpriteFolder)) AssetDatabase.CreateFolder("Assets/Sprites", "Items");
        foreach (string[] art in StoryArt) {
            if (!File.Exists(art[0])) {
                Debug.Log("[TOOL] skipped, missing: " + art[0]);
                continue;
            }
            File.Copy(art[0], art[1], true);
            AssetDatabase.ImportAsset(art[1], ImportAssetOptions.ForceSynchronousImport);
            ConfigureTexture(art[1], SpriteImportMode.Single);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(art[1]);
            ToolCheck(Path.GetFileName(art[1]) + ": 32x32 bei PPU 32", sprite != null && sprite.rect.width == 32 && sprite.rect.height == 32 && sprite.pixelsPerUnit == 32,
                sprite == null ? "null" : sprite.rect + " ppu " + sprite.pixelsPerUnit);
        }
        var ledgerSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LedgerSpritePath);
        var ledger = AssetDatabase.LoadAssetAtPath<QuestItemObject>(LedgerAssetPath);
        if (ledgerSprite != null && ledger != null) {
            var so = new SerializedObject(ledger);
            so.FindProperty("ItemSprite").objectReferenceValue = ledgerSprite;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ledger);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] Story art imported");
    }

    /// <summary>
    /// Wires the story into the open scene and saves it, without a map build. Normally BuildOpenWorldScene does it.
    /// </summary>
    public static void SetUpStory() {
        var scene = EditorSceneManager.OpenScene(OpenWorldScenePath);
        EnsureNpcPrefabs();
        RemoveSceneVillagers();
        ApplyStory();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Story set up in OpenWorld");
    }

    /// <summary>
    /// Pictures of the village with the new villagers (edit mode, no fog, no UI) into AGENT_SNAP_DIR: story_village.png at the game's
    /// zoom 2 and story_village_zoom4.png closer. Opens the scene without saving it.
    /// </summary>
    public static void SnapStoryVillage() {
        EditorSceneManager.OpenScene(OpenWorldScenePath);
        var centre = new Vector3(17.5f, 24f, 0f); // between Oswin (16,27), Wenna (19,27), Bram (16,21) and Tamsin (20,21) in world units
        OverviewSnap("story_village.png", centre, 1080f / 128f);
        OverviewSnap("story_village_zoom4.png", centre, 1080f / 256f);
    }

    // Makes the five villager prefabs if one is missing: a copy of the scene object (the villager and traveler of Level1, or
    // the objects of an OpenWorld from before step 5) without its scene reference, with npcId and, for the new three, their
    // sprite. Existing prefabs stay (GUIDs); ApplyStory brings their values to the state of the story.
    private static void EnsureNpcPrefabs() {
        if (!AssetDatabase.IsValidFolder(NpcPrefabFolder)) AssetDatabase.CreateFolder("Assets/Prefabs", "Npcs");
        foreach (string[] spec in NpcSpecs) {
            string path = NpcPrefabPath(spec[0]);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) continue;
            GameObject source = GameObject.Find(spec[0]);
            if (source == null) source = GameObject.Find(spec[2]);
            if (source == null) throw new Exception("No scene object " + spec[0] + " or " + spec[2] + " to make the prefab " + path + " from");
            var copy = UnityEngine.Object.Instantiate(source);
            copy.name = spec[0];
            var so = new SerializedObject(copy.GetComponent<NpcController>());
            so.FindProperty("gameController").objectReferenceValue = null; // a prefab holds no scene object; Awake looks it up
            so.FindProperty("npcId").stringValue = spec[1];
            so.ApplyModifiedPropertiesWithoutUndo();
            if (StoryVillagers.Any(v => v[0] == spec[0])) {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CharacterSpriteFolder + "/" + spec[0] + ".png");
                if (sprite == null) throw new Exception("Sprite missing, run ImportStoryArt: " + spec[0]);
                copy.GetComponentInChildren<SpriteRenderer>(true).sprite = sprite;
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(copy, path);
            UnityEngine.Object.DestroyImmediate(copy);
            if (prefab == null) throw new Exception("Prefab not saved: " + path);
            Debug.Log("[TOOL] Villager prefab created: " + path);
        }
    }

    // The scene holds no villagers since step 5: they are spawns of the map. Removes the objects of the open scene.
    private static void RemoveSceneVillagers() {
        int removed = 0;
        foreach (var npc in UnityEngine.Object.FindObjectsByType<NpcController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
            UnityEngine.Object.DestroyImmediate(npc.gameObject);
            removed++;
        }
        Debug.Log("[TOOL] removed " + removed + " villager objects from the scene");
    }

    private static void ApplyStory() {
        var oswin = NpcAsset("Oswin");
        var fenn = NpcAsset("Fenn");
        foreach (string[] spec in NpcSpecs) {
            var so = new SerializedObject(NpcAsset(spec[0]));
            so.FindProperty("npcId").stringValue = spec[1];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        foreach (string[] spec in StoryVillagers) ConfigureTalker(NpcAsset(spec[0]), spec[1], spec[2], spec[3]);
        SetUpOswin(oswin);

        var fennSo = new SerializedObject(fenn);
        fennSo.FindProperty("npcName").stringValue = "Fenn";
        fennSo.FindProperty("ledgerDialogue").objectReferenceValue = LoadStoryDialogue("LedgerFenn");
        var parcel = FindQuestProperty(fennSo, "parcel");
        if (parcel == null) throw new Exception("Fenn has no quest 'parcel'");
        parcel.FindPropertyRelative("recipientId").stringValue = "oswin"; // the parcel goes to Oswin, found by id
        fennSo.ApplyModifiedPropertiesWithoutUndo();
        foreach (string[] spec in NpcSpecs) EditorUtility.SetDirty(NpcAsset(spec[0]));
        AssetDatabase.SaveAssets();

        WireCanvas();

        ToolCheck("Oswin heißt Oswin Tallow, Aufträge [seam, ring]", NpcName(oswin) == "Oswin Tallow" && QuestIds(oswin) == "seam,ring", NpcName(oswin) + " " + QuestIds(oswin));
        ToolCheck("Fenn heißt Fenn, Fragedialog LedgerFenn, Lieferung an oswin", NpcName(fenn) == "Fenn" && new SerializedObject(fenn).FindProperty("ledgerDialogue").objectReferenceValue != null
            && FindQuestProperty(new SerializedObject(fenn), "parcel").FindPropertyRelative("recipientId").stringValue == "oswin");
        var names = NpcSpecs.Select(spec => NpcName(NpcAsset(spec[0]))).OrderBy(n => n).ToArray();
        ToolCheck("Fünf Bewohner als Prefabs", names.SequenceEqual(new[] { "Bram Coldwell", "Fenn", "Oswin Tallow", "Tamsin Hale", "Wenna Rook" }), string.Join(", ", names));
        var ids = NpcSpecs.Select(spec => NpcAsset(spec[0]).NpcId).ToArray();
        ToolCheck("Jede npcId gesetzt und einmalig", ids.SequenceEqual(NpcSpecs.Select(spec => spec[1])) && ids.Distinct().Count() == 5, string.Join(", ", ids));
        ToolCheck("Prefabs ohne Szenenverweis (gameController leer)", NpcSpecs.All(spec => new SerializedObject(NpcAsset(spec[0])).FindProperty("gameController").objectReferenceValue == null));
    }

    private static string NpcName(NpcController npc) {
        return new SerializedObject(npc).FindProperty("npcName").stringValue;
    }

    private static string QuestIds(NpcController npc) {
        var so = new SerializedObject(npc);
        var ids = new System.Collections.Generic.List<string> { so.FindProperty("quest").FindPropertyRelative("id").stringValue };
        var more = so.FindProperty("moreQuests");
        for (int i = 0; i < more.arraySize; i++) ids.Add(more.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue);
        return string.Join(",", ids);
    }

    private static DialogueObject LoadStoryDialogue(string name) {
        var dialogue = AssetDatabase.LoadAssetAtPath<DialogueObject>(StoryDialogueFolder + name + ".asset");
        if (dialogue == null) throw new Exception("Dialogue missing: " + name);
        return dialogue;
    }

    /// <summary>
    /// The first quest property of this villager with that id: the old single field or an entry of moreQuests. Null if none.
    /// </summary>
    private static SerializedProperty FindQuestProperty(SerializedObject npc, string id) {
        var first = npc.FindProperty("quest");
        if (first.FindPropertyRelative("id").stringValue == id) return first;
        var more = npc.FindProperty("moreQuests");
        if (more == null) return null;
        for (int i = 0; i < more.arraySize; i++) {
            var entry = more.GetArrayElementAtIndex(i);
            if (entry.FindPropertyRelative("id").stringValue == id) return entry;
        }
        return null;
    }

    private static void SetQuest(SerializedProperty quest, string id, QuestKind kind, UnityEngine.Object item, int xp, int marks, UnityEngine.Object reward, UnityEngine.Object dialogue) {
        quest.FindPropertyRelative("id").stringValue = id;
        quest.FindPropertyRelative("kind").enumValueIndex = (int)kind;
        quest.FindPropertyRelative("state").enumValueIndex = (int)QuestState.Open;
        quest.FindPropertyRelative("requestedItem").objectReferenceValue = item;
        quest.FindPropertyRelative("recipientId").stringValue = "";
        quest.FindPropertyRelative("xpReward").intValue = xp;
        quest.FindPropertyRelative("markReward").intValue = marks;
        quest.FindPropertyRelative("itemReward").objectReferenceValue = reward;
        quest.FindPropertyRelative("dialogue").objectReferenceValue = dialogue;
    }

    // A villager who only talks: no quest, the talk dialogue (node "talk") and, for Wenna, the shop.
    private static void ConfigureTalker(NpcController npc, string npcName, string dialogue, string merchantId) {
        var so = new SerializedObject(npc);
        so.FindProperty("npcName").stringValue = npcName;
        SetQuest(so.FindProperty("quest"), "", QuestKind.Fetch, null, 0, 0, null, null);
        so.FindProperty("moreQuests").arraySize = 0;
        so.FindProperty("talkDialogue").objectReferenceValue = LoadStoryDialogue(dialogue);
        so.FindProperty("ledgerDialogue").objectReferenceValue = null;
        so.FindProperty("merchantId").stringValue = merchantId;
        so.FindProperty("stock").objectReferenceValue = merchantId == "" ? null : AssetDatabase.LoadAssetAtPath<MerchantStock>(WennaStockPath);
        if (merchantId != "" && so.FindProperty("stock").objectReferenceValue == null) throw new Exception("WennaStock.asset missing, run BuildTradeWindow");
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Oswin Tallow: the main quest "seam" (fetch the ledger) first, then the ring quest as before.
    private static void SetUpOswin(NpcController oswin) {
        var ledger = AssetDatabase.LoadAssetAtPath<QuestItemObject>(LedgerAssetPath);
        var ring = AssetDatabase.LoadAssetAtPath<QuestItemObject>(SilverRingPath);
        var sword = AssetDatabase.LoadAssetAtPath<ItemObject>(BrokenSwordPath);
        if (ledger == null || ring == null || sword == null) throw new Exception("Ledger, SilverRing or Sword asset missing");
        var so = new SerializedObject(oswin);
        so.FindProperty("npcName").stringValue = "Oswin Tallow";
        SetQuest(so.FindProperty("quest"), StoryOutcome.SeamQuestId, QuestKind.Fetch, ledger, 50, 30, null, LoadStoryDialogue("SeamQuest"));
        var more = so.FindProperty("moreQuests");
        more.arraySize = 1;
        SetQuest(more.GetArrayElementAtIndex(0), "ring", QuestKind.Fetch, ring, 100, 0, sword, EnsureOpenWorldRingDialogue());
        so.FindProperty("talkDialogue").objectReferenceValue = null;
        so.FindProperty("ledgerDialogue").objectReferenceValue = null;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // The letter (RunIntro) and the trade window into the canvas, above the pack and below the game over window like the
    // dialogue window; the game controller gets the trade window for the player lock (GameController.IsMyTurn).
    private static void WireCanvas() {
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) throw new Exception("Canvas not found");
        var gameOver = GameObject.FindGameObjectWithTag("GameOverWindow").transform;
        var gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();

        var intro = canvas.GetComponentInChildren<RunIntro>(true);
        if (intro == null) {
            var go = new GameObject("RunIntro", typeof(RectTransform), typeof(RunIntro));
            go.layer = canvas.layer;
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetSiblingIndex(gameOver.GetSiblingIndex());
            intro = go.GetComponent<RunIntro>();
        }
        var introSo = new SerializedObject(intro);
        introSo.FindProperty("letter").objectReferenceValue = LoadStoryDialogue("IntroLetter");
        introSo.ApplyModifiedPropertiesWithoutUndo();

        var trade = canvas.GetComponentInChildren<TradeWindowScript>(true);
        if (trade == null) {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TradePrefabPath);
            if (prefab == null) throw new Exception("TradeWindow.prefab missing, run BuildTradeWindow");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, canvas.transform);
            instance.transform.SetSiblingIndex(gameOver.GetSiblingIndex());
            trade = instance.GetComponent<TradeWindowScript>();
        }
        var gcSo = new SerializedObject(gameController);
        gcSo.FindProperty("tradeWindow").objectReferenceValue = trade;
        gcSo.ApplyModifiedPropertiesWithoutUndo();

        var group = trade.GetComponent<CanvasGroup>();
        ToolCheck("Handelsfenster im Canvas, aktiv, unsichtbar", trade.transform.parent == canvas.transform && trade.gameObject.activeSelf && group.alpha == 0f && !group.blocksRaycasts,
            trade.transform.parent.name + " active " + trade.gameObject.activeSelf + " alpha " + group.alpha);
        ToolCheck("Handelsfenster vor dem Game-Over-Fenster, hinter dem Dialogfenster", trade.transform.GetSiblingIndex() < gameOver.GetSiblingIndex() && gameOver.GetSiblingIndex() == canvas.transform.childCount - 1,
            "trade " + trade.transform.GetSiblingIndex() + " gameOver " + gameOver.GetSiblingIndex() + " of " + canvas.transform.childCount);
        ToolCheck("GameController kennt das Handelsfenster", new SerializedObject(gameController).FindProperty("tradeWindow").objectReferenceValue == trade);
        ToolCheck("RunIntro im Canvas mit dem Brief", intro.transform.parent == canvas.transform && new SerializedObject(intro).FindProperty("letter").objectReferenceValue != null);
    }
}
#endif
