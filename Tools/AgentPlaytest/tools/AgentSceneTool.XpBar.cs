#if UNITY_EDITOR
using System;
using System.Linq;

using TMPro;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.UI;

// Tool of the agent (XP bar, 2026-12-02): builds Assets/Prefabs/UI/XpBar.prefab and puts it under the hearts.
// WireXpBar does it for the open scene and is repeatable (finds the bar, keeps it, places it again);
// BuildOpenWorldScene and BuildDungeonScene call it before they save, so a rebuilt scene keeps the bar.
// SetUpXpBar builds the prefab and wires and saves Level1, OpenWorld and Dungeon1 without a map build.
public static partial class AgentSceneTool {
    private const string XpBarPrefabPath = "Assets/Prefabs/UI/XpBar.prefab";
    private const float XpBarHeight = 44f;      // canvas units (reference 3840x2160): a heart is 116
    private const float XpBarGap = 10f;         // space between the hearts and the bar
    private const float XpLevelWidth = 120f;    // room for "Lv 10"
    private const float XpTrackHeight = 22f;    // the bar itself, narrower than the row

    /// <summary>
    /// Builds Assets/Prefabs/UI/XpBar.prefab: the level text on the left, a framed track with the fill on the right.
    /// Repeatable (the prefab keeps its GUID). Touches no scene (OpenWorld is only read for the font).
    /// </summary>
    public static void BuildXpBar() {
        EditorSceneManager.OpenScene(OpenWorldScenePath);
        var logText = GameObject.Find("Canvas").GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.gameObject.name == "LogText");
        var font = logText.font;
        int layer = logText.gameObject.layer;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var root = new GameObject("XpBar", typeof(RectTransform), typeof(XpBarScript));
        root.layer = layer;
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0f, 1f);
        rootRect.anchorMax = new Vector2(0f, 1f);
        rootRect.pivot = new Vector2(0f, 1f);
        rootRect.sizeDelta = new Vector2(700f, XpBarHeight); // WireXpBar sets the width to the row of hearts

        var level = BarText("Level", rootRect, font, layer, "Lv 1", 40, TextAlignmentOptions.MidlineLeft, new Color(0.95f, 0.8f, 0.4f, 1f));
        level.fontStyle = FontStyles.Bold;
        level.textWrappingMode = TextWrappingModes.NoWrap;
        var levelRect = level.rectTransform;
        levelRect.anchorMin = new Vector2(0f, 0f);
        levelRect.anchorMax = new Vector2(0f, 1f);
        levelRect.pivot = new Vector2(0f, 0.5f);
        levelRect.offsetMin = Vector2.zero;
        levelRect.offsetMax = new Vector2(XpLevelWidth, 0f);

        var frame = BarImage("Frame", rootRect, layer, new Color(0.62f, 0.56f, 0.4f, 1f));
        frame.raycastTarget = false;
        var frameRect = frame.rectTransform;
        frameRect.anchorMin = new Vector2(0f, 0.5f);
        frameRect.anchorMax = new Vector2(1f, 0.5f);
        frameRect.pivot = new Vector2(0f, 0.5f);
        frameRect.offsetMin = new Vector2(XpLevelWidth, -XpTrackHeight / 2f);
        frameRect.offsetMax = new Vector2(0f, XpTrackHeight / 2f);

        var background = BarImage("Background", frameRect, layer, new Color(0.17f, 0.17f, 0.21f, 1f));
        background.raycastTarget = false;
        Stretch(background.rectTransform, Vector2.zero, Vector2.one);
        background.rectTransform.offsetMin = new Vector2(4f, 4f);
        background.rectTransform.offsetMax = new Vector2(-4f, -4f);

        var fill = BarImage("Fill", background.rectTransform, layer, new Color(0.86f, 0.7f, 0.3f, 1f));
        fill.raycastTarget = false;
        Stretch(fill.rectTransform, Vector2.zero, new Vector2(0f, 1f)); // the script moves anchorMax.x

        var script = root.GetComponent<XpBarScript>();
        var so = new SerializedObject(script);
        so.FindProperty("fill").objectReferenceValue = fill.rectTransform;
        so.FindProperty("levelText").objectReferenceValue = level;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/UI")) AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, XpBarPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        if (prefab == null) throw new Exception("Prefab not saved");
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] XpBar.prefab saved, font " + font.name);
    }

    /// <summary>
    /// Puts the XP bar into the OPEN scene (does not save): a sibling of the hearts' container, directly after it,
    /// left-aligned with the hearts, as wide as their row, just below them. Same anchors as the container, so both
    /// move together when the screen size changes.
    /// </summary>
    private static void WireXpBar() {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(XpBarPrefabPath);
        if (prefab == null) throw new Exception("XpBar.prefab missing (BuildXpBar)");
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) throw new Exception("Canvas not found");
        var hearts = canvas.GetComponentsInChildren<HeartScript>(true).Select(h => (RectTransform)h.transform).ToArray();
        if (hearts.Length == 0) throw new Exception("No hearts in the canvas");
        var healthbar = (RectTransform)hearts[0].parent;
        var parent = (RectTransform)healthbar.parent;

        var bar = canvas.GetComponentInChildren<XpBarScript>(true);
        if (bar == null) bar = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).GetComponent<XpBarScript>();
        var rect = (RectTransform)bar.transform;
        rect.SetParent(parent, false);
        rect.SetSiblingIndex(healthbar.GetSiblingIndex() + 1);
        rect.anchorMin = healthbar.anchorMin;
        rect.anchorMax = healthbar.anchorMin;
        rect.pivot = new Vector2(0f, 1f);
        rect.localScale = Vector3.one;

        // The row of hearts in the parent's space; the bar's top left corner goes just below its bottom left corner.
        var corners = new Vector3[4];
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        foreach (var heart in hearts) {
            heart.GetWorldCorners(corners);
            foreach (var c in corners) {
                var p = parent.InverseTransformPoint(c);
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y);
                maxY = Mathf.Max(maxY, p.y);
            }
        }
        rect.sizeDelta = new Vector2(maxX - minX, XpBarHeight);
        rect.localPosition = new Vector3(minX, minY - XpBarGap, 0f);

        string scene = EditorSceneManager.GetActiveScene().name;
        ToolCheck(scene + ": genau eine XP-Leiste im Canvas, direkt nach " + healthbar.name,
            canvas.GetComponentsInChildren<XpBarScript>(true).Length == 1 && rect.parent == parent && rect.GetSiblingIndex() == healthbar.GetSiblingIndex() + 1);
        ToolCheck(scene + ": Leiste aktiv, Breite der Herzreihe", bar.gameObject.activeSelf && Mathf.Abs(rect.rect.width - (maxX - minX)) < 0.5f,
            "Breite " + rect.rect.width + " Herzen " + (maxX - minX) + " (" + hearts.Length + " Herzen)");
        var barCorners = new Vector3[4];
        rect.GetWorldCorners(barCorners);
        var topLeft = parent.InverseTransformPoint(barCorners[1]);
        ToolCheck(scene + ": Leiste unter den Herzen, links bündig", Mathf.Abs(topLeft.x - minX) < 0.5f && Mathf.Abs(topLeft.y - (minY - XpBarGap)) < 0.5f,
            "oben links " + topLeft + " Herzen unten links " + new Vector2(minX, minY));
        ToolCheck(scene + ": nichts an der Leiste fängt Klicks", bar.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget));
    }

    /// <summary>
    /// Builds the prefab, puts the bar into Level1, OpenWorld and Dungeon1 and saves them. Repeatable, builds no map.
    /// </summary>
    public static void SetUpXpBar() {
        BuildXpBar();
        foreach (string path in new[] { ScenePath, OpenWorldScenePath, DungeonScenePath }) {
            var scene = EditorSceneManager.OpenScene(path);
            WireXpBar();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed: " + path);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] XP bar set up in Level1, OpenWorld, Dungeon1");
    }
}
#endif
