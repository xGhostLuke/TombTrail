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
// BuildOpenWorldScene calls ImportStoryArt, EnsureStoryVillagers (before the map build, the notes W, M and K name their
// scene objects) and ApplyStory (after it), so a rebuilt scene gets everything back. ApplyStory also runs alone as
// SetUpStory, ImportStoryArt as AgentSceneTool.ImportStoryArt. Level1 and Dungeon1 are not touched.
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

    // Scene object name (= legend label of the note), name in the dialogue window, talk dialogue, merchant id (empty: no shop).
    private static readonly string[][] StoryVillagers = {
        new[] { "Wenna", "Wenna Rook", "Wenna", "wenna" },
        new[] { "Bram", "Bram Coldwell", "Bram", "" },
        new[] { "Tamsin", "Tamsin Hale", "Tamsin", "" },
    };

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
        EnsureStoryVillagers();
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

    // Creates the scene objects of Wenna, Bram and Tamsin as copies of the villager (same tile fields, window references
    // and sprite child) if they are missing. The map build moves them onto their notes (W, M, K); here only the setup.
    private static void EnsureStoryVillagers() {
        var template = GameObject.Find("Villager");
        if (template == null) throw new Exception("Villager not found");
        foreach (string[] spec in StoryVillagers) {
            var found = GameObject.Find(spec[0]);
            if (found == null) {
                found = UnityEngine.Object.Instantiate(template, template.transform.parent);
                found.name = spec[0];
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CharacterSpriteFolder + "/" + spec[0] + ".png");
            if (sprite == null) throw new Exception("Sprite missing, run ImportStoryArt: " + spec[0]);
            found.GetComponentInChildren<SpriteRenderer>(true).sprite = sprite;
            ConfigureTalker(found.GetComponent<NpcController>(), spec[1], spec[2], spec[3]);
        }
    }

    private static void ApplyStory() {
        var oswin = GameObject.Find("Villager").GetComponent<NpcController>();
        var fenn = GameObject.Find("Traveler").GetComponent<NpcController>();
        foreach (string[] spec in StoryVillagers) ConfigureTalker(GameObject.Find(spec[0]).GetComponent<NpcController>(), spec[1], spec[2], spec[3]);
        SetUpOswin(oswin);

        var fennSo = new SerializedObject(fenn);
        fennSo.FindProperty("npcName").stringValue = "Fenn";
        fennSo.FindProperty("ledgerDialogue").objectReferenceValue = LoadStoryDialogue("LedgerFenn");
        fennSo.ApplyModifiedPropertiesWithoutUndo();

        WireCanvas();

        ToolCheck("Oswin heißt Oswin Tallow, Aufträge [seam, ring]", NpcName(oswin) == "Oswin Tallow" && QuestIds(oswin) == "seam,ring", NpcName(oswin) + " " + QuestIds(oswin));
        ToolCheck("Fenn heißt Fenn, Fragedialog LedgerFenn", NpcName(fenn) == "Fenn" && new SerializedObject(fenn).FindProperty("ledgerDialogue").objectReferenceValue != null);
        var names = UnityEngine.Object.FindObjectsByType<NpcController>(FindObjectsInactive.Include).Select(NpcName).OrderBy(n => n).ToArray();
        ToolCheck("Fünf Bewohner in der Szene", names.SequenceEqual(new[] { "Bram Coldwell", "Fenn", "Oswin Tallow", "Tamsin Hale", "Wenna Rook" }), string.Join(", ", names));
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
        quest.FindPropertyRelative("recipient").objectReferenceValue = null;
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
