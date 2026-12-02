#if UNITY_EDITOR
using System;
using System.Linq;

using TMPro;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.UI;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Faehigkeiten", step 3 (ability bar): builds Assets/Prefabs/UI/AbilityBar.prefab. Step 7 puts it into the Canvas.
public static partial class AgentSceneTool {
    private const string AbilityBarPrefabPath = "Assets/Prefabs/UI/AbilityBar.prefab";
    private const int AbilityBarSlots = 4;
    private const float AbilitySlotSize = 220f;
    private const float AbilitySlotGap = 20f;

    /// <summary>
    /// Builds Assets/Prefabs/UI/AbilityBar.prefab: bottom centre, four places (key digit, icon, name, cooldown number, badge),
    /// an info panel above for the hover text and the aiming hint. Repeatable (the prefab keeps its GUID).
    /// Touches no scene (the open scene is only read for the font and is not saved).
    /// </summary>
    public static void BuildAbilityBar() {
        // The font of the other windows: read from the Canvas of OpenWorld, the scene itself stays untouched.
        EditorSceneManager.OpenScene(OpenWorldScenePath);
        var logText = GameObject.Find("Canvas").GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.gameObject.name == "LogText");
        var font = logText.font;
        int layer = logText.gameObject.layer;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        float totalWidth = AbilityBarSlots * AbilitySlotSize + ( AbilityBarSlots - 1 ) * AbilitySlotGap;
        var root = new GameObject("AbilityBar", typeof(RectTransform), typeof(CanvasGroup), typeof(AbilityBarScript));
        root.layer = layer;
        var rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0f);
        rootRect.anchorMax = new Vector2(0.5f, 0f);
        rootRect.pivot = new Vector2(0.5f, 0f);
        rootRect.sizeDelta = new Vector2(totalWidth, AbilitySlotSize);
        rootRect.anchoredPosition = new Vector2(0f, 40f);
        var group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f; // the script shows it once the player has the abilities
        group.interactable = false;
        group.blocksRaycasts = false;

        var slotViews = new AbilitySlotView[AbilityBarSlots];
        for (int i = 0; i < AbilityBarSlots; i++) {
            slotViews[i] = BuildAbilitySlot(rootRect, font, layer, i, totalWidth);
        }

        // Info panel above the places: hover text or aiming hint. Never catches a click.
        var info = BarImage("Info", rootRect, layer, new Color(0.06f, 0.06f, 0.08f, 0.96f));
        info.raycastTarget = false;
        var infoRect = info.rectTransform;
        infoRect.anchorMin = new Vector2(0.5f, 1f);
        infoRect.anchorMax = new Vector2(0.5f, 1f);
        infoRect.pivot = new Vector2(0.5f, 0f);
        infoRect.sizeDelta = new Vector2(1500f, 300f);
        infoRect.anchoredPosition = new Vector2(0f, 20f);
        var title = BarText("Title", infoRect, font, layer, "Ability", 52, TextAlignmentOptions.MidlineLeft, new Color(0.95f, 0.8f, 0.4f, 1f));
        title.fontStyle = FontStyles.Bold;
        Stretch(title.rectTransform, new Vector2(0.03f, 0.74f), new Vector2(0.97f, 0.97f));
        var body = BarText("Body", infoRect, font, layer, "", 38, TextAlignmentOptions.TopLeft, new Color(0.88f, 0.88f, 0.9f, 1f));
        body.textWrappingMode = TextWrappingModes.Normal;
        Stretch(body.rectTransform, new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.72f));
        info.gameObject.SetActive(false);

        var script = root.GetComponent<AbilityBarScript>();
        var so = new SerializedObject(script);
        so.FindProperty("group").objectReferenceValue = group;
        var slotsProperty = so.FindProperty("slots");
        slotsProperty.arraySize = AbilityBarSlots;
        for (int i = 0; i < AbilityBarSlots; i++) slotsProperty.GetArrayElementAtIndex(i).objectReferenceValue = slotViews[i];
        so.FindProperty("infoRoot").objectReferenceValue = info.gameObject;
        so.FindProperty("infoTitle").objectReferenceValue = title;
        so.FindProperty("infoBody").objectReferenceValue = body;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs/UI")) AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, AbilityBarPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        if (prefab == null) throw new Exception("Prefab not saved");
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] AbilityBar.prefab saved, font " + font.name);
    }

    private static AbilitySlotView BuildAbilitySlot(RectTransform parent, TMP_FontAsset font, int layer, int index, float totalWidth) {
        var slot = new GameObject("Slot" + ( index + 1 ), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(AbilitySlotView));
        slot.layer = layer;
        var rect = slot.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.sizeDelta = new Vector2(AbilitySlotSize, AbilitySlotSize);
        rect.anchoredPosition = new Vector2(index * ( AbilitySlotSize + AbilitySlotGap ), 0f);
        var frame = slot.GetComponent<Image>();
        frame.color = new Color(0.62f, 0.56f, 0.4f, 1f);
        var button = slot.GetComponent<Button>();
        button.targetGraphic = frame;
        button.transition = Selectable.Transition.None; // the view colours the place itself

        var background = BarImage("Background", rect, layer, new Color(0.17f, 0.17f, 0.21f, 1f));
        background.raycastTarget = false;
        Stretch(background.rectTransform, Vector2.zero, Vector2.one);
        background.rectTransform.offsetMin = new Vector2(6f, 6f);
        background.rectTransform.offsetMax = new Vector2(-6f, -6f);

        var icon = BarImage("Icon", rect, layer, Color.white);
        icon.raycastTarget = false;
        icon.preserveAspect = true;
        icon.enabled = false;
        Stretch(icon.rectTransform, new Vector2(0.2f, 0.34f), new Vector2(0.8f, 0.9f));

        var key = BarText("Key", rect, font, layer, ( index + 1 ).ToString(), 56, TextAlignmentOptions.TopLeft, new Color(0.95f, 0.85f, 0.5f, 1f));
        key.fontStyle = FontStyles.Bold;
        Stretch(key.rectTransform, new Vector2(0.07f, 0.66f), new Vector2(0.4f, 0.97f));

        var name = BarText("Name", rect, font, layer, AbilitySlotView.EmptyName, 34, TextAlignmentOptions.Center, Color.white);
        name.textWrappingMode = TextWrappingModes.Normal;
        name.enableAutoSizing = true;
        name.fontSizeMin = 22;
        name.fontSizeMax = 34;
        name.overflowMode = TextOverflowModes.Ellipsis;
        Stretch(name.rectTransform, new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.34f));

        var cooldown = BarText("Cooldown", rect, font, layer, "", 110, TextAlignmentOptions.Center, Color.white);
        cooldown.fontStyle = FontStyles.Bold;
        Stretch(cooldown.rectTransform, new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.9f));
        cooldown.gameObject.SetActive(false);

        var badge = BarImage("Badge", rect, layer, new Color(0.05f, 0.05f, 0.07f, 0.95f));
        badge.raycastTarget = false;
        Stretch(badge.rectTransform, new Vector2(0.42f, 0.72f), new Vector2(0.96f, 0.96f));
        var badgeText = BarText("Label", badge.rectTransform, font, layer, AbilitySlotView.HeldBadge, 30, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.35f, 1f));
        badgeText.fontStyle = FontStyles.Bold;
        Stretch(badgeText.rectTransform, Vector2.zero, Vector2.one);
        badge.gameObject.SetActive(false);

        var view = slot.GetComponent<AbilitySlotView>();
        var so = new SerializedObject(view);
        so.FindProperty("button").objectReferenceValue = button;
        so.FindProperty("frame").objectReferenceValue = frame;
        so.FindProperty("background").objectReferenceValue = background;
        so.FindProperty("icon").objectReferenceValue = icon;
        so.FindProperty("keyText").objectReferenceValue = key;
        so.FindProperty("nameText").objectReferenceValue = name;
        so.FindProperty("cooldownText").objectReferenceValue = cooldown;
        so.FindProperty("badge").objectReferenceValue = badge.gameObject;
        so.FindProperty("badgeText").objectReferenceValue = badgeText;
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    private static Image BarImage(string name, Transform parent, int layer, Color color) {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = layer;
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private static TextMeshProUGUI BarText(string name, Transform parent, TMP_FontAsset font, int layer, string text, float size, TextAlignmentOptions alignment, Color color) {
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
