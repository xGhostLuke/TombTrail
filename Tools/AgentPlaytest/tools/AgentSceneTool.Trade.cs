#if UNITY_EDITOR
using System;
using System.Linq;

using TMPro;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.UI;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Tarnwick und erste Story", step 7 (trade with marks), track T.
public static partial class AgentSceneTool {
    private const string TradePrefabPath = "Assets/Prefabs/UI/TradeWindow.prefab";
    private const string WennaStockPath = "Assets/Items/Merchants/WennaStock.asset";
    private const string TradePotionPath = "Assets/Items/WeakPotion.asset";
    private const int TradePotionPrice = 8;
    private const int TradePotionStock = 3;

    /// <summary>
    /// Builds Assets/Prefabs/UI/TradeWindow.prefab (step 9 only puts it into the Canvas), the merchant stock
    /// Assets/Items/Merchants/WennaStock.asset (potion, stock 3) and sets the price of the potion to 8 marks.
    /// Repeatable: assets and prefab keep their GUIDs. Touches no scene (the open scene is only read for the font).
    /// </summary>
    public static void BuildTradeWindow() {
        SetUpWennaStock();
        BuildTradePrefab();
        Debug.Log("[TOOL] Trade window built");
    }

    private static void SetUpWennaStock() {
        var potion = AssetDatabase.LoadAssetAtPath<ItemObject>(TradePotionPath);
        if (potion == null) throw new Exception("WeakPotion.asset missing");
        var potionSo = new SerializedObject(potion);
        potionSo.FindProperty("value").intValue = TradePotionPrice; // only this field
        potionSo.ApplyModifiedPropertiesWithoutUndo();

        var stock = AssetDatabase.LoadAssetAtPath<MerchantStock>(WennaStockPath);
        if (stock == null) {
            if (!AssetDatabase.IsValidFolder("Assets/Items/Merchants")) AssetDatabase.CreateFolder("Assets/Items", "Merchants");
            stock = ScriptableObject.CreateInstance<MerchantStock>();
            AssetDatabase.CreateAsset(stock, WennaStockPath);
        }
        var so = new SerializedObject(stock);
        var offers = so.FindProperty("offers");
        offers.arraySize = 1;
        var offer = offers.GetArrayElementAtIndex(0);
        offer.FindPropertyRelative("item").objectReferenceValue = potion;
        offer.FindPropertyRelative("startStock").intValue = TradePotionStock;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(potion);
        EditorUtility.SetDirty(stock);
        AssetDatabase.SaveAssets();
    }

    private static void BuildTradePrefab() {
        // The font of the other windows: read from the Canvas of OpenWorld, the scene itself stays untouched.
        EditorSceneManager.OpenScene(OpenWorldScenePath);
        var logText = GameObject.Find("Canvas").GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.gameObject.name == "LogText");
        var font = logText.font;
        int layer = logText.gameObject.layer;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var root = new GameObject("TradeWindow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(TradeWindowScript));
        root.layer = layer;
        var rootRect = root.GetComponent<RectTransform>();
        Stretch(rootRect, Vector2.zero, Vector2.one);
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f); // catches every click behind the panel
        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        var panel = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.layer = layer;
        var panelRect = panel.GetComponent<RectTransform>();
        panelRect.SetParent(rootRect, false);
        Stretch(panelRect, new Vector2(0.25f, 0.22f), new Vector2(0.71f, 0.85f));
        panel.GetComponent<Image>().color = new Color(0.07f, 0.07f, 0.09f, 0.97f);

        var title = TradeText("Title", panelRect, font, layer, "Trade", 56, TextAlignmentOptions.MidlineLeft, new Color(0.9f, 0.78f, 0.45f, 1f));
        title.fontStyle = FontStyles.Bold;
        Stretch(title.rectTransform, new Vector2(0.04f, 0.86f), new Vector2(0.55f, 0.97f));
        var marks = TradeText("Marks", panelRect, font, layer, "Marks: 0", 48, TextAlignmentOptions.MidlineRight, new Color(0.9f, 0.78f, 0.45f, 1f));
        Stretch(marks.rectTransform, new Vector2(0.55f, 0.86f), new Vector2(0.96f, 0.97f));

        var rows = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup));
        rows.layer = layer;
        var rowsRect = rows.GetComponent<RectTransform>();
        rowsRect.SetParent(panelRect, false);
        Stretch(rowsRect, new Vector2(0.04f, 0.30f), new Vector2(0.96f, 0.84f));
        var layout = rows.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var rowObject = new GameObject("RowTemplate", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        rowObject.layer = layer;
        var rowRect = rowObject.GetComponent<RectTransform>();
        rowRect.SetParent(rowsRect, false);
        rowObject.GetComponent<LayoutElement>().preferredHeight = 84f;
        var rowImage = rowObject.GetComponent<Image>();
        rowImage.color = new Color(0.22f, 0.22f, 0.25f, 1f);
        var rowButton = rowObject.GetComponent<Button>();
        rowButton.targetGraphic = rowImage;
        rowButton.transition = Selectable.Transition.None; // the script colours the chosen line
        var rowLabel = TradeText("Label", rowRect, font, layer, "1. Item", 40, TextAlignmentOptions.MidlineLeft, Color.white);
        rowLabel.richText = true;
        rowLabel.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(rowLabel.rectTransform, new Vector2(0.03f, 0.05f), new Vector2(0.99f, 0.95f));
        rowObject.SetActive(false);

        var status = TradeText("Status", panelRect, font, layer, "", 34, TextAlignmentOptions.MidlineLeft, new Color(0.85f, 0.85f, 0.88f, 1f));
        Stretch(status.rectTransform, new Vector2(0.04f, 0.16f), new Vector2(0.96f, 0.29f));
        var hint = TradeText("Hint", panelRect, font, layer, "Up/Down: choose   Enter or 1-9: buy   Esc: close", 28, TextAlignmentOptions.MidlineLeft, new Color(0.6f, 0.6f, 0.65f, 1f));
        Stretch(hint.rectTransform, new Vector2(0.04f, 0.03f), new Vector2(0.70f, 0.14f));

        var closeObject = new GameObject("CloseButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        closeObject.layer = layer;
        var closeRect = closeObject.GetComponent<RectTransform>();
        closeRect.SetParent(panelRect, false);
        Stretch(closeRect, new Vector2(0.74f, 0.03f), new Vector2(0.96f, 0.14f));
        var closeImage = closeObject.GetComponent<Image>();
        closeImage.color = new Color(0.22f, 0.22f, 0.25f, 1f);
        var closeButton = closeObject.GetComponent<Button>();
        closeButton.targetGraphic = closeImage;
        var closeColors = closeButton.colors;
        closeColors.highlightedColor = new Color(1.5f, 1.5f, 1.5f, 1f);
        closeButton.colors = closeColors;
        var closeLabel = TradeText("Label", closeRect, font, layer, "Close", 34, TextAlignmentOptions.Center, Color.white);
        Stretch(closeLabel.rectTransform, Vector2.zero, Vector2.one);

        var script = root.GetComponent<TradeWindowScript>();
        var so = new SerializedObject(script);
        so.FindProperty("cg").objectReferenceValue = group;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("marksText").objectReferenceValue = marks;
        so.FindProperty("statusText").objectReferenceValue = status;
        so.FindProperty("rowTemplate").objectReferenceValue = rowButton;
        so.FindProperty("closeButton").objectReferenceValue = closeButton;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/UI")) AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, TradePrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        if (prefab == null) throw new Exception("Prefab not saved");
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] TradeWindow.prefab saved, font " + font.name);
    }

    private static TextMeshProUGUI TradeText(string name, Transform parent, TMP_FontAsset font, int layer, string text, float size, TextAlignmentOptions alignment, Color color) {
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
}
#endif
