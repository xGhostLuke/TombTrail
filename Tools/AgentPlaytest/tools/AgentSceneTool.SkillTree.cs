#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;

using TMPro;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.UI;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Faehigkeiten", step 4 (skill tree window): builds Assets/Prefabs/UI/SkillTreeWindow.prefab and the three
// small symbol sprites (check, plus, lock) of the nodes. Step 7 puts the prefab into the Canvas and wires GameController.skillTreeWindow.
public static partial class AgentSceneTool {
    private const string SkillTreePrefabPath = "Assets/Prefabs/UI/SkillTreeWindow.prefab";
    private const string SkillTreeSpriteFolder = "Assets/Sprites/UI/SkillTree";
    private const float SkillNodeSize = 176f;

    /// <summary>
    /// Builds Assets/Prefabs/UI/SkillTreeWindow.prefab and the symbol sprites under Assets/Sprites/UI/SkillTree/.
    /// Repeatable (prefab and sprites keep their GUIDs). Touches no scene (the open scene is only read for the font and is not saved).
    /// </summary>
    public static void BuildSkillTreeWindow() {
        // The font of the other windows: read from the Canvas of OpenWorld, the scene itself stays untouched.
        EditorSceneManager.OpenScene(OpenWorldScenePath);
        var logText = GameObject.Find("Canvas").GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.gameObject.name == "LogText");
        var font = logText.font;
        int layer = logText.gameObject.layer;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Debug.Log("[TOOL] Font " + font.name + ": check U+2713 " + font.HasCharacter('✓') + ", lock U+1F512 " + font.HasCharacter(0x1F512) + ", plus '+' " + font.HasCharacter('+'));

        var checkSprite = SkWriteSprite("Check", SkDrawSymbol(0));
        var plusSprite = SkWriteSprite("Plus", SkDrawSymbol(1));
        var lockSprite = SkWriteSprite("Lock", SkDrawSymbol(2));

        var gold = new Color(0.9f, 0.78f, 0.45f, 1f);
        var root = new GameObject("SkillTreeWindow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(SkillTreeWindowScript));
        root.layer = layer;
        var rootRect = root.GetComponent<RectTransform>();
        Stretch(rootRect, Vector2.zero, Vector2.one);
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f); // catches every click behind the panel
        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var panel = SkImage("Panel", rootRect, layer, new Color(0.07f, 0.07f, 0.09f, 0.97f));
        panel.raycastTarget = true;
        Stretch(panel.rectTransform, new Vector2(0.2f, 0.06f), new Vector2(0.8f, 0.94f));
        var panelRect = panel.rectTransform;

        var title = SkText("Title", panelRect, font, layer, "SKILLS", 64, TextAlignmentOptions.MidlineLeft, gold);
        title.fontStyle = FontStyles.Bold;
        Stretch(title.rectTransform, new Vector2(0.04f, 0.92f), new Vector2(0.5f, 0.99f));
        var points = SkText("Points", panelRect, font, layer, "Points: 0", 56, TextAlignmentOptions.MidlineRight, gold);
        Stretch(points.rectTransform, new Vector2(0.5f, 0.92f), new Vector2(0.96f, 0.99f));

        // The tree: templates only, the window makes the nodes, lines and headlines from the tree of the player.
        var treeObject = new GameObject("Tree", typeof(RectTransform));
        treeObject.layer = layer;
        var treeRect = treeObject.GetComponent<RectTransform>();
        treeRect.SetParent(panelRect, false);
        Stretch(treeRect, new Vector2(0.02f, 0.43f), new Vector2(0.98f, 0.915f));

        var node = SkBuildNode(treeRect, layer, checkSprite, plusSprite, lockSprite);
        var line = SkImage("LineTemplate", treeRect, layer, new Color(0.32f, 0.32f, 0.36f, 1f));
        line.raycastTarget = false;
        SkCentre(line.rectTransform, new Vector2(100f, 8f));
        line.gameObject.SetActive(false);
        var branch = SkText("BranchTemplate", treeRect, font, layer, "Branch", 56, TextAlignmentOptions.Center, gold);
        branch.fontStyle = FontStyles.Bold;
        SkCentre(branch.rectTransform, new Vector2(800f, 100f));
        branch.gameObject.SetActive(false);

        var divider = SkImage("Divider", panelRect, layer, new Color(0.3f, 0.3f, 0.34f, 1f));
        divider.raycastTarget = false;
        Stretch(divider.rectTransform, new Vector2(0.03f, 0.425f), new Vector2(0.97f, 0.428f));

        var detailName = SkText("DetailName", panelRect, font, layer, "", 58, TextAlignmentOptions.MidlineLeft, gold);
        detailName.fontStyle = FontStyles.Bold;
        Stretch(detailName.rectTransform, new Vector2(0.04f, 0.355f), new Vector2(0.96f, 0.415f));
        var detailInfo = SkText("DetailInfo", panelRect, font, layer, "", 40, TextAlignmentOptions.MidlineLeft, new Color(0.7f, 0.7f, 0.75f, 1f));
        Stretch(detailInfo.rectTransform, new Vector2(0.04f, 0.3f), new Vector2(0.96f, 0.355f));
        var detailText = SkText("DetailText", panelRect, font, layer, "", 42, TextAlignmentOptions.TopLeft, new Color(0.9f, 0.9f, 0.92f, 1f));
        detailText.textWrappingMode = TextWrappingModes.Normal;
        Stretch(detailText.rectTransform, new Vector2(0.04f, 0.2f), new Vector2(0.96f, 0.3f));
        var detailRequires = SkText("DetailRequires", panelRect, font, layer, "", 38, TextAlignmentOptions.MidlineLeft, new Color(0.85f, 0.85f, 0.88f, 1f));
        detailRequires.textWrappingMode = TextWrappingModes.Normal;
        Stretch(detailRequires.rectTransform, new Vector2(0.04f, 0.135f), new Vector2(0.64f, 0.2f));
        var detailStatus = SkText("DetailStatus", panelRect, font, layer, "", 38, TextAlignmentOptions.MidlineLeft, new Color(0.95f, 0.85f, 0.5f, 1f));
        detailStatus.textWrappingMode = TextWrappingModes.Normal;
        Stretch(detailStatus.rectTransform, new Vector2(0.04f, 0.075f), new Vector2(0.64f, 0.135f));

        var learnImage = SkImage("LearnButton", panelRect, layer, new Color(0.3f, 0.36f, 0.22f, 1f));
        learnImage.raycastTarget = true;
        Stretch(learnImage.rectTransform, new Vector2(0.68f, 0.085f), new Vector2(0.96f, 0.19f));
        var learnButton = learnImage.gameObject.AddComponent<Button>();
        learnButton.targetGraphic = learnImage;
        var learnColors = learnButton.colors;
        learnColors.highlightedColor = new Color(1.4f, 1.4f, 1.4f, 1f);
        learnColors.disabledColor = new Color(0.45f, 0.45f, 0.5f, 1f);
        learnButton.colors = learnColors;
        var learnLabel = SkText("Label", learnImage.rectTransform, font, layer, "Learn", 44, TextAlignmentOptions.Center, Color.white);
        Stretch(learnLabel.rectTransform, Vector2.zero, Vector2.one);

        var hint = SkText("Hint", panelRect, font, layer, "Arrows: choose    Enter: learn    K or Esc: close", 30, TextAlignmentOptions.MidlineLeft, new Color(0.6f, 0.6f, 0.65f, 1f));
        Stretch(hint.rectTransform, new Vector2(0.04f, 0.015f), new Vector2(0.72f, 0.065f));

        var closeImage = SkImage("CloseButton", panelRect, layer, new Color(0.22f, 0.22f, 0.25f, 1f));
        closeImage.raycastTarget = true;
        Stretch(closeImage.rectTransform, new Vector2(0.78f, 0.015f), new Vector2(0.96f, 0.065f));
        var closeButton = closeImage.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = closeImage;
        var closeColors = closeButton.colors;
        closeColors.highlightedColor = new Color(1.5f, 1.5f, 1.5f, 1f);
        closeButton.colors = closeColors;
        var closeLabel = SkText("Label", closeImage.rectTransform, font, layer, "Close", 34, TextAlignmentOptions.Center, Color.white);
        Stretch(closeLabel.rectTransform, Vector2.zero, Vector2.one);

        var script = root.GetComponent<SkillTreeWindowScript>();
        var so = new SerializedObject(script);
        so.FindProperty("cg").objectReferenceValue = group;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("pointsText").objectReferenceValue = points;
        so.FindProperty("treeArea").objectReferenceValue = treeRect;
        so.FindProperty("nodeTemplate").objectReferenceValue = node;
        so.FindProperty("lineTemplate").objectReferenceValue = line;
        so.FindProperty("branchTitleTemplate").objectReferenceValue = branch;
        so.FindProperty("nameText").objectReferenceValue = detailName;
        so.FindProperty("infoText").objectReferenceValue = detailInfo;
        so.FindProperty("descriptionText").objectReferenceValue = detailText;
        so.FindProperty("requiresText").objectReferenceValue = detailRequires;
        so.FindProperty("statusText").objectReferenceValue = detailStatus;
        so.FindProperty("learnButton").objectReferenceValue = learnButton;
        so.FindProperty("learnLabel").objectReferenceValue = learnLabel;
        so.FindProperty("closeButton").objectReferenceValue = closeButton;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/UI")) AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, SkillTreePrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        if (prefab == null) throw new Exception("Prefab not saved");
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] SkillTreeWindow.prefab saved");
    }

    // One node: hit area with a button, then (outside in) cursor ring, glow ring, frame, background, icon, badge. The view colours it.
    private static SkillNodeView SkBuildNode(RectTransform parent, int layer, Sprite checkSprite, Sprite plusSprite, Sprite lockSprite) {
        var hit = SkImage("NodeTemplate", parent, layer, new Color(0f, 0f, 0f, 0f));
        hit.raycastTarget = true;
        SkCentre(hit.rectTransform, new Vector2(SkillNodeSize, SkillNodeSize));
        var button = hit.gameObject.AddComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None; // the view draws the state itself
        var rect = hit.rectTransform;

        var cursor = SkRing("Cursor", rect, layer, Color.white, 24f);
        var glow = SkRing("Glow", rect, layer, new Color(1f, 0.9f, 0.45f, 1f), 12f);
        var frame = SkRing("Frame", rect, layer, new Color(0.62f, 0.56f, 0.4f, 1f), 0f);
        var background = SkRing("Background", rect, layer, new Color(0.12f, 0.12f, 0.15f, 1f), -8f);
        var icon = SkRing("Icon", rect, layer, Color.white, -16f);
        icon.preserveAspect = true;
        var badge = SkImage("Badge", rect, layer, Color.white);
        badge.raycastTarget = false;
        badge.rectTransform.anchorMin = new Vector2(1f, 0f);
        badge.rectTransform.anchorMax = new Vector2(1f, 0f);
        badge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        badge.rectTransform.sizeDelta = new Vector2(80f, 80f);
        badge.rectTransform.anchoredPosition = new Vector2(-4f, 4f);

        var view = hit.gameObject.AddComponent<SkillNodeView>();
        var so = new SerializedObject(view);
        so.FindProperty("button").objectReferenceValue = button;
        so.FindProperty("cursor").objectReferenceValue = cursor;
        so.FindProperty("glow").objectReferenceValue = glow;
        so.FindProperty("frame").objectReferenceValue = frame;
        so.FindProperty("background").objectReferenceValue = background;
        so.FindProperty("icon").objectReferenceValue = icon;
        so.FindProperty("badge").objectReferenceValue = badge;
        so.FindProperty("checkSprite").objectReferenceValue = checkSprite;
        so.FindProperty("plusSprite").objectReferenceValue = plusSprite;
        so.FindProperty("lockSprite").objectReferenceValue = lockSprite;
        so.ApplyModifiedPropertiesWithoutUndo();
        hit.gameObject.SetActive(false);
        return view;
    }

    // A square that reaches `outset` pixels beyond the node on every side (negative: inside).
    private static Image SkRing(string name, RectTransform parent, int layer, Color color, float outset) {
        var image = SkImage(name, parent, layer, color);
        image.raycastTarget = false;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.offsetMin = new Vector2(-outset, -outset);
        image.rectTransform.offsetMax = new Vector2(outset, outset);
        return image;
    }

    private static void SkCentre(RectTransform rect, Vector2 size) {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;
    }

    private static Image SkImage(string name, Transform parent, int layer, Color color) {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = layer;
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI SkText(string name, Transform parent, TMP_FontAsset font, int layer, string text, float size, TextAlignmentOptions alignment, Color color) {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = layer;
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false;
        return tmp;
    }

    // 16x16 pixel symbols: 0 check on green, 1 plus on gold, 2 lock on slate. Drawn top-down, so the strings read like the picture.
    private static Texture2D SkDrawSymbol(int which) {
        string[] check = {
            "................",
            "................",
            "..............W.",
            ".............WW.",
            "............WW..",
            "...........WW...",
            "..W.......WW....",
            "..WW.....WW.....",
            "...WW...WW......",
            "....WW.WW.......",
            ".....WWW........",
            "......W.........",
            "................",
            "................",
            "................",
            "................" };
        string[] plus = {
            "................",
            "................",
            "................",
            ".......WW.......",
            ".......WW.......",
            ".......WW.......",
            "....WWWWWWWW....",
            "....WWWWWWWW....",
            ".......WW.......",
            ".......WW.......",
            ".......WW.......",
            "................",
            "................",
            "................",
            "................",
            "................" };
        string[] padlock = {
            "................",
            "................",
            "......YYYY......",
            ".....YY..YY.....",
            ".....Y....Y.....",
            ".....Y....Y.....",
            "....YYYYYYYY....",
            "....YYYYYYYY....",
            "....YYY..YYY....",
            "....YYY..YYY....",
            "....YYYYYYYY....",
            "....YYYYYYYY....",
            "................",
            "................",
            "................",
            "................" };
        string[] rows = which == 0 ? check : which == 1 ? plus : padlock;
        Color back = which == 0 ? new Color(0.12f, 0.36f, 0.16f, 1f) : which == 1 ? new Color(0.4f, 0.3f, 0.06f, 1f) : new Color(0.16f, 0.16f, 0.2f, 1f);
        Color edge = which == 0 ? new Color(0.62f, 0.9f, 0.62f, 1f) : which == 1 ? new Color(1f, 0.88f, 0.4f, 1f) : new Color(0.7f, 0.7f, 0.76f, 1f);
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        for (int y = 0; y < 16; y++) {
            for (int x = 0; x < 16; x++) {
                bool border = x == 0 || y == 0 || x == 15 || y == 15;
                char c = rows[y][x];
                Color color = border ? edge : c == 'W' ? Color.white : c == 'Y' ? new Color(0.95f, 0.78f, 0.3f, 1f) : back;
                tex.SetPixel(x, 15 - y, color);
            }
        }
        tex.Apply();
        return tex;
    }

    // Writes the PNG and imports it as a sprite (PPU 16, point filter, no compression); the .meta stays, so the GUID stays.
    private static Sprite SkWriteSprite(string name, Texture2D tex) {
        if (!AssetDatabase.IsValidFolder("Assets/Sprites/UI")) AssetDatabase.CreateFolder("Assets/Sprites", "UI");
        if (!AssetDatabase.IsValidFolder(SkillTreeSpriteFolder)) AssetDatabase.CreateFolder("Assets/Sprites/UI", "SkillTree");
        string path = SkillTreeSpriteFolder + "/" + name + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 16;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) throw new Exception("Sprite not imported: " + path);
        return sprite;
    }
}
#endif
