#if UNITY_EDITOR
using System;
using System.Linq;

using Scripts;

using TMPro;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.UI;

// Temporary tool of the agent. Lives outside the repository and is never committed.
public static partial class AgentSceneTool {
    private const string RingDialoguePath = "Assets/Dialogues/RingQuest.asset";
    private const string ParcelDialoguePath = "Assets/Dialogues/ParcelDelivery.asset";
    private const string ParcelPath = "Assets/Items/Parcel.asset";

    public static void SetUpQuests() {
        CreateQuestContent();
        BuildDialogueWindow();
        PlaceVillagers();
        Debug.Log("[TOOL] Quests set up");
    }

    private const string BrokenSwordPath = "Assets/Items/Sword.asset";
    private const string OpenWorldRingDialoguePath = "Assets/Dialogues/RingQuestOpenWorld.asset";
    private const string OpenWorldRingCompletedText = "My ring! Thank you. Take this. The last plume left it behind. Broken, but it still bites.";

    /// <summary>
    /// The ring quest of OpenWorld pays the Broken Sword as item reward (Level1 keeps none) and has its own
    /// dialogue (RingQuestOpenWorld.asset: the completed node hands over the sword; Level1 keeps RingQuest.asset). Also part of
    /// BuildOpenWorldScene, so a rebuilt scene gets it again; alone it only touches the quest field.
    /// </summary>
    public static void SetRingReward() {
        ApplyRingReward();
        Debug.Log("[TOOL] Ring reward set");
    }

    private static void ApplyRingReward() {
        var sword = AssetDatabase.LoadAssetAtPath<ItemObject>(BrokenSwordPath);
        if (sword == null) throw new Exception("Sword.asset missing");
        var dialogue = EnsureOpenWorldRingDialogue();
        // Step 5: the villagers are prefabs, the ring is Oswin's second quest (story step 9).
        int found = 0;
        foreach (string[] spec in NpcSpecs) {
            var npc = NpcAsset(spec[0]);
            var so = new SerializedObject(npc);
            var quest = FindQuestProperty(so, "ring");
            if (quest == null) continue;
            quest.FindPropertyRelative("itemReward").objectReferenceValue = sword;
            quest.FindPropertyRelative("dialogue").objectReferenceValue = dialogue;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(npc);
            found++;
        }
        AssetDatabase.SaveAssets();
        ToolCheck("Ring-Quest mit Broken Sword als Belohnung und eigenem Dialog", found == 1, "found=" + found);
    }

    // Copy of RingQuest.asset with the sword line in the completed node; created once (the GUID stays), the text is kept in sync.
    private static DialogueObject EnsureOpenWorldRingDialogue() {
        var source = AssetDatabase.LoadAssetAtPath<DialogueObject>(RingDialoguePath);
        if (source == null) throw new Exception("RingQuest.asset missing");
        var dialogue = AssetDatabase.LoadAssetAtPath<DialogueObject>(OpenWorldRingDialoguePath);
        if (dialogue == null) {
            dialogue = ScriptableObject.CreateInstance<DialogueObject>();
            dialogue.nodes = source.nodes.Select(n => new DialogueNode { name = n.name, text = n.text, answers = n.answers }).ToArray();
            AssetDatabase.CreateAsset(dialogue, OpenWorldRingDialoguePath);
        }
        var completed = dialogue.nodes.FirstOrDefault(n => n.name == Quest.CompletedNode);
        if (completed == null) throw new Exception("completed node missing");
        if (completed.text != OpenWorldRingCompletedText) {
            completed.text = OpenWorldRingCompletedText;
            EditorUtility.SetDirty(dialogue);
            AssetDatabase.SaveAssets();
        }
        return dialogue;
    }

    private static DialogueNode Node(string name, string text, params DialogueAnswer[] answers) {
        return new DialogueNode { name = name, text = text, answers = answers };
    }

    private static DialogueAnswer Answer(string text, string next, DialogueAction action = DialogueAction.None) {
        return new DialogueAnswer { text = text, next = next, action = action };
    }

    private static void SaveDialogue(string path, params DialogueNode[] nodes) {
        var dialogue = ScriptableObject.CreateInstance<DialogueObject>();
        dialogue.nodes = nodes;
        AssetDatabase.CreateAsset(dialogue, path);
    }

    private static void CreateQuestContent() {
        if (!AssetDatabase.IsValidFolder("Assets/Dialogues")) AssetDatabase.CreateFolder("Assets", "Dialogues");
        SaveDialogue(RingDialoguePath,
            Node(Quest.OfferNode, "A bat stole my silver ring and fled south. Will you bring it back?",
                Answer("I'll get it back.", "accepted", DialogueAction.AcceptQuest),
                Answer("Not right now.", "declined")),
            Node("accepted", "Thank you! Be careful out there."),
            Node("declined", "I understand. Come back if you change your mind."),
            Node(Quest.ReminderNode, "Please find my silver ring. The bat fled south."),
            Node(Quest.CompletedNode, "My ring! Thank you, you have earned this."),
            Node(Quest.AfterNode, "Thank you again for the ring."));
        SaveDialogue(ParcelDialoguePath,
            Node(Quest.OfferNode, "My leg is hurt and I will not make it back. Will you take this parcel to the villager in the village square?",
                Answer("I'll take it.", "accepted", DialogueAction.AcceptQuest),
                Answer("I can't right now.", "declined")),
            Node("accepted", "Thank you. The villager will reward you for it."),
            Node("declined", "Please reconsider. I will wait here."),
            Node(Quest.NoRoomNode, "You have no room for the parcel. Make some space and come back."),
            Node(Quest.ReminderNode, "Please bring the parcel to the villager in the village square."),
            Node(Quest.DeliveredNode, "A parcel from the traveler? At last! Take this for your trouble."),
            Node(Quest.AfterNode, "Thank you for taking care of my parcel."));

        var sprite = CreatePlaceholder("Parcel", 100f, new Vector2(0.5f, 0.5f), DrawParcel);
        var parcel = ScriptableObject.CreateInstance<QuestItemObject>();
        parcel.ItemSprite = sprite;
        AssetDatabase.CreateAsset(parcel, ParcelPath);
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] Quest content created");
    }

    private static void BuildDialogueWindow() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) throw new Exception("Canvas not found");
        if (canvas.GetComponentInChildren<DialogueWindowScript>(true) != null) throw new Exception("Window already exists");
        var template = canvas.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.gameObject.name == "LogText");
        var gameOver = GameObject.FindGameObjectWithTag("GameOverWindow").transform;
        var gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();

        var root = new GameObject("DialogueWindow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(DialogueWindowScript));
        root.layer = canvas.layer;
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(canvas.transform, false);
        rootRect.SetSiblingIndex(gameOver.GetSiblingIndex()); // above the pack, below the game over window
        Stretch(rootRect, Vector2.zero, Vector2.one);
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var panel = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.layer = canvas.layer;
        var panelRect = panel.GetComponent<RectTransform>();
        panelRect.SetParent(rootRect, false);
        Stretch(panelRect, new Vector2(0.25f, 0.03f), new Vector2(0.71f, 0.40f));
        panel.GetComponent<Image>().color = new Color(0.07f, 0.07f, 0.09f, 0.97f);

        var speaker = CreateText("Speaker", panelRect, template, "Villager");
        Stretch(speaker.rectTransform, new Vector2(0.03f, 0.84f), new Vector2(0.97f, 0.97f));
        speaker.alignment = TextAlignmentOptions.MidlineLeft;
        speaker.fontStyle = FontStyles.Bold;
        speaker.color = new Color(0.9f, 0.78f, 0.45f, 1f);
        speaker.fontSizeMax = 64;

        var body = CreateText("Body", panelRect, template, "Text");
        Stretch(body.rectTransform, new Vector2(0.03f, 0.46f), new Vector2(0.97f, 0.82f));
        body.alignment = TextAlignmentOptions.TopLeft;
        body.fontSizeMin = 24;
        body.fontSizeMax = 56;

        var answers = new GameObject("Answers", typeof(RectTransform), typeof(VerticalLayoutGroup));
        answers.layer = canvas.layer;
        var answersRect = answers.GetComponent<RectTransform>();
        answersRect.SetParent(panelRect, false);
        Stretch(answersRect, new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.44f));
        var layout = answers.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.LowerCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var buttonObject = new GameObject("AnswerTemplate", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        buttonObject.layer = canvas.layer;
        var buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(answersRect, false);
        buttonObject.GetComponent<LayoutElement>().preferredHeight = 100f;
        var image = buttonObject.GetComponent<Image>();
        image.color = Color.white;
        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color(0.22f, 0.22f, 0.25f, 1f);
        colors.selectedColor = colors.normalColor;
        colors.highlightedColor = new Color(0.38f, 0.38f, 0.44f, 1f);
        colors.pressedColor = new Color(0.15f, 0.15f, 0.18f, 1f);
        button.colors = colors;

        var label = CreateText("Label", buttonRect, template, "1. Answer");
        Stretch(label.rectTransform, new Vector2(0.02f, 0.08f), new Vector2(0.98f, 0.92f));
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.fontSizeMax = 52;
        buttonObject.SetActive(false);

        var script = root.GetComponent<DialogueWindowScript>();
        var so = new SerializedObject(script);
        so.FindProperty("cg").objectReferenceValue = group;
        so.FindProperty("speakerText").objectReferenceValue = speaker;
        so.FindProperty("bodyText").objectReferenceValue = body;
        so.FindProperty("answerTemplate").objectReferenceValue = button;
        so.ApplyModifiedPropertiesWithoutUndo();

        var gameSo = new SerializedObject(gameController);
        gameSo.FindProperty("dialogueWindow").objectReferenceValue = script;
        gameSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] DialogueWindow built");
    }

    private static void SetQuestFields(NpcController npc, string npcId, string npcName, string questId, QuestKind kind, QuestItemObject item, string recipientId, int xp, DialogueObject dialogue) {
        var so = new SerializedObject(npc);
        so.FindProperty("npcId").stringValue = npcId; // plan Kartensystem step 5: quests find villagers by id
        so.FindProperty("npcName").stringValue = npcName;
        var quest = so.FindProperty("quest");
        quest.FindPropertyRelative("id").stringValue = questId; // stable id for the GameSession (plan scenes and dungeons, step 3)
        quest.FindPropertyRelative("kind").enumValueIndex = (int)kind;
        quest.FindPropertyRelative("requestedItem").objectReferenceValue = item;
        quest.FindPropertyRelative("recipientId").stringValue = recipientId;
        quest.FindPropertyRelative("xpReward").intValue = xp;
        quest.FindPropertyRelative("dialogue").objectReferenceValue = dialogue;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// Plan Kartensystem step 5: gives the two villagers of Level1 their npcIds (oswin, fenn) and the traveler's parcel its
    /// recipientId (oswin), in Level1 itself, and saves. Level1 keeps its hand-placed villagers as the regression scene.
    /// </summary>
    public static void SetNpcIdsLevel1() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var villager = GameObject.Find("Villager").GetComponent<NpcController>();
        var traveler = GameObject.Find("Traveler").GetComponent<NpcController>();
        var oswinSo = new SerializedObject(villager);
        oswinSo.FindProperty("npcId").stringValue = "oswin";
        oswinSo.ApplyModifiedPropertiesWithoutUndo();
        var fennSo = new SerializedObject(traveler);
        fennSo.FindProperty("npcId").stringValue = "fenn";
        FindQuestProperty(fennSo, "parcel").FindPropertyRelative("recipientId").stringValue = "oswin";
        fennSo.ApplyModifiedPropertiesWithoutUndo();
        var problems = NpcController.IdProblems(new[] { villager, traveler });
        ToolCheck("Level1: Bewohner oswin und fenn, Lieferung löst auf", problems.Count == 0, string.Join("; ", problems));
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Level1 villagers have npcIds");
    }

    private static void PlaceVillagers() {
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var villager = UnityEngine.Object.FindAnyObjectByType<NpcController>();
        if (villager == null) throw new Exception("Villager not found");
        var ring = AssetDatabase.LoadAssetAtPath<QuestItemObject>("Assets/Items/SilverRing.asset");
        var parcel = AssetDatabase.LoadAssetAtPath<QuestItemObject>(ParcelPath);
        var ringDialogue = AssetDatabase.LoadAssetAtPath<DialogueObject>(RingDialoguePath);
        var parcelDialogue = AssetDatabase.LoadAssetAtPath<DialogueObject>(ParcelDialoguePath);
        if (ring == null || parcel == null || ringDialogue == null || parcelDialogue == null) throw new Exception("Quest content missing");

        SetQuestFields(villager, "oswin", "Villager", "ring", QuestKind.Fetch, ring, "", 100, ringDialogue);

        var ps = villager.GetComponentInChildren<SpriteRenderer>(true).sprite;
        float worldHeight = ps.rect.height / ps.pixelsPerUnit;
        var sprite = CreatePlaceholder("Traveler", 16f / worldHeight, new Vector2(ps.pivot.x / ps.rect.width, ps.pivot.y / ps.rect.height), DrawTraveler);

        var copy = UnityEngine.Object.Instantiate(villager.gameObject);
        copy.name = "Traveler";
        copy.GetComponentInChildren<SpriteRenderer>(true).sprite = sprite;
        var traveler = copy.GetComponent<NpcController>();
        var so = new SerializedObject(traveler);
        so.FindProperty("x").intValue = 23;
        so.FindProperty("y").intValue = 12;
        so.ApplyModifiedPropertiesWithoutUndo();
        SetQuestFields(traveler, "fenn", "Traveler", "parcel", QuestKind.Deliver, parcel, "oswin", 50, parcelDialogue);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed");
        Debug.Log("[TOOL] Villagers placed");
    }

    private static void DrawParcel(Texture2D t) {
        var box = new Color32(176, 130, 80, 255);
        var dark = new Color32(120, 84, 48, 255);
        var twine = new Color32(226, 214, 180, 255);
        Rect(t, 2, 3, 13, 12, box);
        Rect(t, 2, 3, 13, 3, dark);
        Rect(t, 13, 3, 13, 12, dark);
        Rect(t, 7, 3, 8, 12, twine);
        Rect(t, 2, 7, 13, 8, twine);
    }

    private static void DrawTraveler(Texture2D t) {
        var skin = new Color32(232, 190, 150, 255);
        var cloak = new Color32(70, 90, 150, 255);
        var hood = new Color32(50, 64, 110, 255);
        var legs = new Color32(90, 70, 50, 255);
        Rect(t, 5, 13, 10, 15, hood);
        Rect(t, 6, 11, 9, 13, skin);
        Rect(t, 4, 5, 11, 10, cloak);
        Rect(t, 5, 1, 7, 4, legs);
        Rect(t, 8, 1, 10, 4, legs);
    }
}
#endif
