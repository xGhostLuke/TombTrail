#if UNITY_EDITOR
using System;
using System.Linq;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;

// Temporary tool of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Faehigkeiten", step 7 (wire the scenes): PlayerAbilities with SkillTree.asset on the player, the ability bar
// and the skill tree window as prefab instances in the canvas, GameController.skillTreeWindow.
// WireAbilities does it for the open scene and is repeatable (finds what is there, keeps it, fixes order and references).
// BuildOpenWorldScene and BuildDungeonScene call it before they save, so a rebuilt scene gets everything back;
// SetUpAbilities wires and saves Level1, OpenWorld and Dungeon1 without a map build.
public static partial class AgentSceneTool {
    /// <summary>
    /// Wires the abilities into the OPEN scene (does not save). The player is a scene object in all three scenes, so the component
    /// is added per scene. The window stands directly before the game over window, so that stays the last child of the canvas
    /// (dying still covers everything, the story step's checks rely on it). The bar sits right behind the HUD, BELOW all windows:
    /// its places catch clicks (raycast targets), and above the dialogue window they swallowed the click on "Goodbye" (Q5 in Level1).
    /// </summary>
    private static void WireAbilities() {
        var tree = AssetDatabase.LoadAssetAtPath<SkillTreeDefinition>(SkillTreePath);
        var barPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AbilityBarPrefabPath);
        var windowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SkillTreePrefabPath);
        if (tree == null || barPrefab == null || windowPrefab == null) throw new Exception("SkillTree.asset or a prefab missing (BuildAbilityAssets, BuildAbilityBar, BuildSkillTreeWindow)");
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) throw new Exception("Canvas not found");
        var gameOver = GameObject.FindGameObjectWithTag("GameOverWindow").transform;
        var player = GameObject.FindGameObjectWithTag("Player");
        var gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();

        // The player: one PlayerAbilities with the real tree.
        var abilities = player.GetComponent<PlayerAbilities>();
        if (abilities == null) abilities = player.AddComponent<PlayerAbilities>();
        var abilitiesSo = new SerializedObject(abilities);
        abilitiesSo.FindProperty("tree").objectReferenceValue = tree;
        abilitiesSo.ApplyModifiedPropertiesWithoutUndo();

        // The bar below all windows, the window directly before the game over window.
        var bar = canvas.GetComponentInChildren<AbilityBarScript>(true);
        if (bar == null) bar = ((GameObject)PrefabUtility.InstantiatePrefab(barPrefab, canvas.transform)).GetComponent<AbilityBarScript>();
        var window = canvas.GetComponentInChildren<SkillTreeWindowScript>(true);
        if (window == null) window = ((GameObject)PrefabUtility.InstantiatePrefab(windowPrefab, canvas.transform)).GetComponent<SkillTreeWindowScript>();
        var hud = canvas.transform.Find("HUD");
        bar.transform.SetSiblingIndex(hud != null ? hud.GetSiblingIndex() + 1 : 0);
        window.transform.SetAsLastSibling();
        gameOver.SetAsLastSibling(); // the game over window stays the last child (the story step's check relies on it)

        var gcSo = new SerializedObject(gameController);
        gcSo.FindProperty("skillTreeWindow").objectReferenceValue = window;
        gcSo.ApplyModifiedPropertiesWithoutUndo();

        var group = window.GetComponent<CanvasGroup>();
        string scene = EditorSceneManager.GetActiveScene().name;
        ToolCheck(scene + ": genau ein PlayerAbilities am Player, Baum = SkillTree.asset", player.GetComponents<PlayerAbilities>().Length == 1 && new SerializedObject(abilities).FindProperty("tree").objectReferenceValue == tree);
        ToolCheck(scene + ": genau eine Leiste, genau ein Fenster im Canvas", canvas.GetComponentsInChildren<AbilityBarScript>(true).Length == 1 && canvas.GetComponentsInChildren<SkillTreeWindowScript>(true).Length == 1
            && bar.transform.parent == canvas.transform && window.transform.parent == canvas.transform);
        ToolCheck(scene + ": Fenster aktiv und unsichtbar über die CanvasGroup", window.gameObject.activeSelf && group != null && group.alpha == 0f && !group.blocksRaycasts && !group.interactable,
            "active " + window.gameObject.activeSelf + " alpha " + ( group == null ? -1f : group.alpha ));
        ToolCheck(scene + ": Leiste aktiv", bar.gameObject.activeSelf);
        var dialogue = canvas.GetComponentInChildren<DialogueWindowScript>(true).transform;
        while (dialogue.parent != canvas.transform) dialogue = dialogue.parent;
        ToolCheck(scene + ": Reihenfolge Leiste unter allen Fenstern, Fenster vor Game Over (letztes Kind)", bar.transform.GetSiblingIndex() < dialogue.GetSiblingIndex() && window.transform.GetSiblingIndex() + 1 == gameOver.GetSiblingIndex()
            && gameOver.GetSiblingIndex() == canvas.transform.childCount - 1, string.Join(", ", Enumerable.Range(0, canvas.transform.childCount).Select(i => i + ":" + canvas.transform.GetChild(i).name)));
        ToolCheck(scene + ": GameController kennt das Fenster", new SerializedObject(gameController).FindProperty("skillTreeWindow").objectReferenceValue == window);
    }

    /// <summary>
    /// Wires the abilities into Level1, OpenWorld and Dungeon1 and saves them. Repeatable, builds no map.
    /// </summary>
    public static void SetUpAbilities() {
        foreach (string path in new[] { ScenePath, OpenWorldScenePath, DungeonScenePath }) {
            var scene = EditorSceneManager.OpenScene(path);
            WireAbilities();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Save failed: " + path);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[TOOL] Abilities set up in Level1, OpenWorld, Dungeon1");
    }
}
#endif
