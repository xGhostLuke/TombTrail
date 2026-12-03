#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

using Scripts;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Fähigkeiten", step 4 (wave A): AB4 skill tree window (K, Esc, block on the player, learning by mouse and keys,
// points and states, details). Owned by that step only.
// The player gets a real PlayerAbilities with the real Assets/Abilities/SkillTree.asset, the window comes from the prefab into the
// Canvas of OpenWorld (step 7 wires the real one) and is set as GameController.skillTreeWindow by reflection.
// The scenario keys start with "T0 AB4": AgentPlaytest.cs does not move "Bat (2)" for "T0" (OpenWorld has none); the keys carry no "OW", "SC", "ST", "DG".
public partial class AgentPlaytest {
    private const string SkillTreeAsset = "Assets/Abilities/SkillTree.asset";
    private const string SkillTreePrefab = "Assets/Prefabs/UI/SkillTreeWindow.prefab";
    private const string SkAbilityBarPrefab = "Assets/Prefabs/UI/AbilityBar.prefab";

    private PlayerAbilities skAbilities;
    private SkillTreeWindowScript skWindow;
    private SkillTreeDefinition skTree;

    // Own entry point, like RunAbilityData: only this scenario family, in OpenWorld.
    public static void RunSkillTree() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "AB4");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private void AddSkillTreeSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnOpenWorld) return;
        var only = Environment.GetEnvironmentVariable("AGENT_ONLY");
        if (string.IsNullOrEmpty(only) || !only.Contains("AB4")) return;
        d["T0 AB4 Fenster Oeffnen und Sperre"] = AB4OpenAndBlock;
        d["T0 AB4 Fenster Lernen und Anzeige"] = AB4Learn;
    }

    // ---- helpers ----
    private void SkInfo(string text) { Debug.Log("[PLAYTEST] INFO " + text); }

    // The real component with the real tree, the window from the prefab in the Canvas, wired like step 7 will.
    private IEnumerator SkSetUp() {
        yield return Frames(2);
        skTree = Asset<SkillTreeDefinition>(SkillTreeAsset);
        var prefab = Asset<GameObject>(SkillTreePrefab);
        Check("Baum-Asset und Prefab SkillTreeWindow vorhanden", skTree != null && prefab != null, "tree " + ( skTree != null ) + " prefab " + ( prefab != null ));
        if (skTree == null || prefab == null) yield break;
        // Step 7: the scene carries the component (tree = SkillTree.asset), the window and the GameController link; the test uses them.
        skAbilities = P.GetComponent<PlayerAbilities>();
        Check("Verdrahtet: PlayerAbilities am Player mit SkillTree.asset, Fenster in der Canvas, GameController kennt es",
            skAbilities != null && skAbilities.Tree == skTree && FindAnyObjectByType<SkillTreeWindowScript>(FindObjectsInactive.Include) != null
            && F(GC, "skillTreeWindow") == FindAnyObjectByType<SkillTreeWindowScript>(FindObjectsInactive.Include)
            && FindAnyObjectByType<SkillTreeWindowScript>(FindObjectsInactive.Include).transform.parent == GameObject.Find("Canvas").transform);
        if (skAbilities == null) {
            skAbilities = P.gameObject.AddComponent<PlayerAbilities>();
            skAbilities.Tree = skTree;
        }
        var existing = FindAnyObjectByType<SkillTreeWindowScript>(FindObjectsInactive.Include);
        if (existing != null) {
            skWindow = existing;
        } else {
            var go = Instantiate(prefab, GameObject.Find("Canvas").transform, false);
            go.name = "SkillTreeWindow";
            go.transform.SetAsLastSibling();
            skWindow = go.GetComponent<SkillTreeWindowScript>();
        }
        SetF(GC, "skillTreeWindow", skWindow);
        yield return Frames(3);
    }

    private CanvasGroup SkGroup { get { return (CanvasGroup)F(skWindow, "cg"); } }
    private Button SkLearnButton { get { return (Button)F(skWindow, "learnButton"); } }
    private int SkRound { get { return (int)F(GC, "roundNumber"); } }

    private SkillNodeView SkView(string id) {
        return skWindow.NodeViews.FirstOrDefault(v => v.Node.ability.id == id);
    }

    private string SkSelectedId() {
        return skWindow.SelectedNode != null ? skWindow.SelectedNode.ability.id : "-";
    }

    // One entry per node in tree order: id:state:symbol, "*" for the glowing frame, "~" for the dimmed icon.
    private string SkStates() {
        return string.Join(" ", skWindow.NodeViews.Select(v => v.Node.ability.id + ":" + v.StateLabel + ":" + v.Symbol + ( v.IsGlowing ? "*" : "" ) + ( v.IsDimmed ? "~" : "" )));
    }

    private Vector2 SkNodeScreen(string id) { return ScreenOf(SkView(id).GetComponent<RectTransform>()); }

    private IEnumerator SkMoveMouse(Vector2 pos) {
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = pos });
        yield return Frames(4);
    }

    private IEnumerator SkOpenByK() {
        yield return PressRaw(Key.K);
        yield return Frames(1);
    }

    private IEnumerator SkSnap(string file) {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AGENT_SNAP_DIR"))) {
            SkInfo("kein Bild " + file + " (AGENT_SNAP_DIR fehlt)");
            yield break;
        }
        Canvas.ForceUpdateCanvases();
        yield return Frames(2);
        Snap(file);
    }

    // The middle of a tile on the screen (the camera follows the player).
    private Vector2 SkScreenOfTile(Vector2Int tile) {
        var sp = Camera.main.WorldToScreenPoint(GC.TileToWorldCoordinate(tile.x, tile.y));
        return new Vector2(sp.x, sp.y);
    }

    // A living enemy next to the player, blind and with a lot of health (a click never kills it).
    private EnemyController SkPlaceEnemyNextToPlayer(out Vector2Int dir) {
        dir = Vector2Int.zero;
        var p = P.GetXY();
        var enemy = FindObjectsByType<EnemyController>(FindObjectsSortMode.None).Where(e => e.GetIsAlive()).OrderBy(e => e.name).FirstOrDefault();
        if (enemy == null) return null;
        foreach (var d in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left }) {
            var t = p + d;
            if (GC.GetTileValue(t.x, t.y) == TileValue.Empty) {
                var from = enemy.GetXY();
                GC.SetTile(from.x, from.y, TileValue.Empty);
                SetF(enemy, "x", t.x);
                SetF(enemy, "y", t.y);
                GC.SetTile(t.x, t.y, TileValue.Enemy);
                enemy.transform.position = GC.TileToWorldCoordinate(t.x, t.y);
                GC.UpdateEnemyRegister(enemy); // a teleport bypasses Move: keep the register of the chunk right
                SetF(enemy, "attackDamage", 1);
                SetF(enemy, "maxHealth", 500);
                SetF(enemy, "health", 500);
                SetF(enemy, "viewingDistance", 0);
                dir = d;
                return enemy;
            }
        }
        return null;
    }

    // The key that walks the player to a free neighbour tile ("D" east, "A" west, "W" north, "S" south), not towards `avoid`.
    private Key SkFreeDirectionKey(Vector2Int avoid) {
        var p = P.GetXY();
        foreach (var pair in new[] { (Vector2Int.right, Key.D), (Vector2Int.left, Key.A), (Vector2Int.up, Key.W), (Vector2Int.down, Key.S) }) {
            var t = p + pair.Item1;
            if (pair.Item1 != avoid && GC.GetTileValue(t.x, t.y) == TileValue.Empty) return pair.Item2;
        }
        return Key.None;
    }

    // ---- AB4: open, close, block ----
    private IEnumerator AB4OpenAndBlock() {
        yield return SkSetUp();
        if (skWindow == null) yield break;
        Check("Start: Fenster zu, unsichtbar, blockiert nichts", !skWindow.IsOpen && SkGroup.alpha == 0f && !SkGroup.blocksRaycasts && !skWindow.BlocksPlayer() && GC.IsMyTurn(TurnOwner.Player));
        Check("Genau ein SkillTreeWindowScript in der Szene", FindObjectsByType<SkillTreeWindowScript>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 1);

        // ---- K opens, K closes, Esc closes ----
        yield return SkOpenByK();
        Check("K öffnet: offen, sichtbar, fängt Klicks", skWindow.IsOpen && SkGroup.alpha > 0.99f && SkGroup.blocksRaycasts && SkGroup.interactable);
        Check("Offen: Spieler gesperrt (IsMyTurn false)", skWindow.BlocksPlayer() && !GC.IsMyTurn(TurnOwner.Player));
        yield return Frames(3);
        yield return SkOpenByK();
        Check("K schließt: zu, unsichtbar", !skWindow.IsOpen && SkGroup.alpha == 0f && !SkGroup.blocksRaycasts);
        yield return Frames(3);
        Check("Danach Spieler frei", !skWindow.BlocksPlayer() && GC.IsMyTurn(TurnOwner.Player));
        yield return SkOpenByK();
        yield return Frames(2);
        yield return PressRaw(Key.Escape);
        Check("Esc schließt", !skWindow.IsOpen && SkGroup.alpha == 0f && !SkGroup.blocksRaycasts);
        yield return Frames(3);

        // ---- block: W A S D, Space, left click, keys 1 to 4 (with the bar, if it is there) ----
        var enemy = SkPlaceEnemyNextToPlayer(out var enemyDir);
        Check("Gegner neben dem Spieler für den Klick", enemy != null, enemy != null ? enemy.name + " " + enemyDir : "keiner");
        var walk = SkFreeDirectionKey(enemyDir);
        Check("Freies Nachbarfeld für den Gehtest", walk != Key.None);
        var barPrefab = Asset<GameObject>(SkAbilityBarPrefab);
        AbilityBarScript bar = null;
        if (barPrefab != null) {
            bar = FindAnyObjectByType<AbilityBarScript>(FindObjectsInactive.Include); // step 7: the bar is in the scene
            Check("Leiste aus der Szene vorhanden", bar != null);
            if (bar == null) {
                var go = Instantiate(barPrefab, GameObject.Find("Canvas").transform, false);
                go.name = "AbilityBar";
                bar = go.GetComponent<AbilityBarScript>();
            }
            yield return Frames(20); // the bar looks for the component every 15 frames
        } else {
            SkInfo("Leiste (AbilityBar.prefab) noch nicht vorhanden: Tasten 1 bis 4 nicht geprüft");
        }
        yield return Frames(2);
        var start = P.GetXY();
        int round = SkRound;
        int enemyHealth = enemy != null ? enemy.GetHealth() : 0;
        string log = LogText;

        yield return SkOpenByK();
        yield return Frames(2);
        Check("Fenster offen für den Sperrtest", skWindow.IsOpen);
        foreach (var key in new[] { Key.W, Key.A, Key.S, Key.D, Key.Space }) yield return PressRaw(key);
        Check("Offen: W, A, S, D, Space bewegen nicht und kosten keinen Zug", P.GetXY() == start && SkRound == round, "pos " + P.GetXY() + " Runde " + SkRound + " (vorher " + round + ")");
        if (enemy != null) {
            yield return ClickAtRaw(SkScreenOfTile(P.GetXY() + enemyDir));
            Check("Offen: Linksklick auf den Gegner greift nicht an", enemy.GetHealth() == enemyHealth && SkRound == round, "Leben " + enemy.GetHealth() + " (vorher " + enemyHealth + ") Runde " + SkRound);
        }
        if (bar != null) {
            foreach (var key in new[] { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 }) yield return PressRaw(key);
            Check("Offen: Tasten 1 bis 4 der Leiste wirken nicht (Brace nicht geladen, keine Abklingzeit, kein Zug)",
                !GameSession.Run.guardCharged && skAbilities.GetRemainingCooldown(skTree.startAbilities[0]) == 0 && SkRound == round && bar.UseAttempts == 0,
                "guard " + GameSession.Run.guardCharged + " cd " + skAbilities.GetRemainingCooldown(skTree.startAbilities[0]) + " Runde " + SkRound + " Versuche " + bar.UseAttempts);
        }
        Check("Offen: keine neue Logzeile durch die Tasten", LogText == log, "Log: " + LogText.Replace("\n", "|"));

        // Close with Esc plus a move key in the very same frame: the close frame still blocks.
        if (walk != Key.None) {
            yield return Press2(Key.Escape, walk);
            Check("Frame des Schließens: Esc plus Gehtaste bewegt nicht", !skWindow.IsOpen && P.GetXY() == start && SkRound == round, "pos " + P.GetXY() + " offen " + skWindow.IsOpen);
        } else {
            yield return PressRaw(Key.Escape);
        }
        yield return Frames(3);
        Check("Drei Frames nach dem Schließen wieder frei", !skWindow.BlocksPlayer() && GC.IsMyTurn(TurnOwner.Player));

        // Open with K plus a move key in the very same frame: the open frame already blocks (the window runs before the player).
        if (walk != Key.None) {
            yield return Press2(Key.K, walk);
            Check("Frame des Öffnens: K plus Gehtaste bewegt nicht", skWindow.IsOpen && P.GetXY() == start && SkRound == round, "pos " + P.GetXY() + " offen " + skWindow.IsOpen);
            yield return PressRaw(Key.Escape);
            yield return Frames(3);
            yield return Press2(Key.K, Key.Space);
            Check("Frame des Öffnens: K plus Space kostet keinen Zug", skWindow.IsOpen && SkRound == round, "Runde " + SkRound + " (vorher " + round + ")");
            yield return PressRaw(Key.Escape);
            yield return Frames(3);
        }
        if (bar != null) {
            yield return Press2(Key.K, Key.Digit1);
            Check("Frame des Öffnens: K plus Taste 1 nutzt Brace nicht", skWindow.IsOpen && !GameSession.Run.guardCharged && bar.UseAttempts == 0, "guard " + GameSession.Run.guardCharged + " Versuche " + bar.UseAttempts);
            yield return Press2(Key.Escape, Key.Digit1);
            Check("Frame des Schließens: Esc plus Taste 1 nutzt Brace nicht", !skWindow.IsOpen && !GameSession.Run.guardCharged && bar.UseAttempts == 0, "guard " + GameSession.Run.guardCharged + " Versuche " + bar.UseAttempts);
            yield return Frames(3);
        }

        // Positive controls: the same input works with the window closed (otherwise the checks above prove nothing).
        if (enemy != null) {
            yield return ClickAtRaw(SkScreenOfTile(P.GetXY() + enemyDir));
            yield return Frames(3);
            Check("Kontrolle zu: Linksklick greift den Gegner an", enemy.GetHealth() < enemyHealth, "Leben " + enemy.GetHealth() + " (vorher " + enemyHealth + ")");
        }
        if (walk != Key.None) {
            yield return PressRaw(walk);
            yield return Frames(3);
            Check("Kontrolle zu: die Gehtaste bewegt den Spieler", P.GetXY() != start, "pos " + P.GetXY() + " Start " + start);
        }
        if (bar != null) {
            yield return PressRaw(Key.Digit1);
            yield return Frames(3);
            Check("Kontrolle zu: Taste 1 erreicht die Leiste (Versuch gezählt)", bar.UseAttempts >= 1, "Versuche " + bar.UseAttempts + " guard " + GameSession.Run.guardCharged);
        }

        // ---- no opening while something else holds the player ----
        yield return Frames(4);
        var dialogue = Dialogue;
        dialogue.TypewriterEnabled = false;
        var talk = ScriptableObject.CreateInstance<DialogueObject>();
        talk.name = "Ab4Talk";
        talk.nodes = new[] { new DialogueNode { name = "start", text = "A line to hold the window open." } };
        dialogue.Open("Tester", talk, "start", a => "");
        yield return Frames(3);
        Check("Dialog offen (Voraussetzung)", DialogueOpen);
        yield return SkOpenByK();
        Check("Dialog offen: K öffnet den Skilltree nicht", !skWindow.IsOpen && DialogueOpen);
        yield return Press2(Key.E, Key.K);
        yield return Frames(2);
        Check("Dialog schließt mit E: K im selben Frame öffnet nichts", !DialogueOpen && !skWindow.IsOpen);
        yield return Frames(3);

        var trade = SpawnTradeWindow();
        var stock = Asset<MerchantStock>("Assets/Items/Merchants/WennaStock.asset");
        if (stock != null) {
            trade.Open("wenna", stock);
            yield return Frames(3);
            Check("Handel offen (Voraussetzung)", trade.IsOpen);
            yield return SkOpenByK();
            Check("Handel offen: K öffnet den Skilltree nicht", !skWindow.IsOpen && trade.IsOpen);
            yield return PressRaw(Key.Escape);
            yield return Frames(3);
        } else {
            SkInfo("WennaStock.asset fehlt: Handel nicht geprüft");
        }

        SetF(GC, "isGameOver", true);
        yield return SkOpenByK();
        Check("Game Over: K öffnet nicht", !skWindow.IsOpen);
        SetF(GC, "isGameOver", false);
        yield return Frames(3);

        // ---- opening stops aiming ----
        AbilityTargeting.Begin(skTree.startAbilities[0]);
        Check("Zielmodus an (Voraussetzung)", AbilityTargeting.IsAiming);
        yield return SkOpenByK();
        Check("K öffnet und bricht das Zielen ab", skWindow.IsOpen && !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0);
        yield return PressRaw(Key.Escape);
        yield return Frames(3);

        // ---- learning costs no turn and does not care about enemies: an awake enemy does not stop the window ----
        if (enemy != null) SetF(enemy, "viewingDistance", 20);
        yield return SkOpenByK();
        Check("Mit wachem Gegner öffnet K ebenfalls", skWindow.IsOpen);
        yield return PressRaw(Key.Escape);
        SkInfo("Laufzeit Sperre: " + ( Time.realtimeSinceStartup - startedAt ).ToString("F0") + " s seit Start des Laufs (Watchdog 300 s)");
    }

    // ---- AB4: tree, states, details, learning by keys and mouse, points ----
    private IEnumerator AB4Learn() {
        yield return SkSetUp();
        if (skWindow == null) yield break;
        var font = ( (TMPro.TextMeshProUGUI)F(skWindow, "titleText") ).font;
        SkInfo("Schrift " + font.name + ": Haken U+2713 " + font.HasCharacter('✓') + ", Schloss U+1F512 " + font.HasCharacter(0x1F512) + " (das Fenster nutzt die Sprites Check/Plus/Lock)");

        var canvasRoot = GameObject.Find("Canvas").transform;
        var order = new List<string>();
        for (int i = 0; i < canvasRoot.childCount; i++) order.Add(i + ":" + canvasRoot.GetChild(i).name + ( canvasRoot.GetChild(i).GetComponent<Canvas>() != null ? "(Canvas)" : "" ));
        SkInfo("Canvas-Kinder in Reihenfolge: " + string.Join(", ", order) + " | Fenster Index " + skWindow.transform.GetSiblingIndex());

        // ---- level 1: only Brace, 0 points ----
        Check("Start: Brace gelernt, 0 Punkte", skAbilities.IsLearned(skTree.startAbilities[0]) && skAbilities.SkillPoints == 0);
        yield return SkOpenByK();
        yield return Frames(3);
        Check("Baum: 8 Knoten, 8 Linien, zwei Überschriften Office Drill und Ash and Lint",
            skWindow.NodeViews.Count == 8 && skWindow.LineCount == 8 && string.Join("|", skWindow.BranchTitles).ToLowerInvariant() == "office drill|ash and lint",
            skWindow.NodeViews.Count + " Knoten, " + skWindow.LineCount + " Linien, " + string.Join("|", skWindow.BranchTitles));
        Check("Punkte-Anzeige: 0", skWindow.PointsLabel == "Points: 0", skWindow.PointsLabel);
        string states = SkStates();
        Debug.Log("[PLAYTEST] Zustände Stufe 1: " + states);
        Check("Stufe 1: nur Brace gelernt (Haken), alle anderen gesperrt (Schloss, Icon abgedunkelt, kein Leuchten)",
            states == "brace:learned:check hilt_strike:locked:lock~ drilled_guard:locked:lock~ prompt_collection:locked:lock~ field_dressing:locked:lock~ bitter_measure:locked:lock~ steady_hands:locked:lock~ not_yet_written_off:locked:lock~", states);
        Check("Auswahl am Start: Brace (kein lernbarer Knoten)", SkSelectedId() == "brace", SkSelectedId());
        Check("Details Brace: Name, aktiv, Ziel, Abklingzeit, Text, Voraussetzung",
            skWindow.DetailName == "Brace" && skWindow.DetailInfo == "Active | self | cooldown 5" && skWindow.DetailDescription == skTree.startAbilities[0].description && skWindow.DetailRequires == "Requires: nothing" && skWindow.DetailStatus == "Learned.",
            skWindow.DetailName + " / " + skWindow.DetailInfo + " / " + skWindow.DetailRequires + " / " + skWindow.DetailStatus);
        Check("Learn-Knopf bei Brace aus (schon gelernt)", !skWindow.CanLearnSelected);
        yield return SkSnap("skilltree_lvl1.png");

        // ---- keys without a point learn nothing ----
        yield return PressRaw(Key.Enter);
        Check("Enter auf Brace (gelernt) ändert nichts", skAbilities.SkillPoints == 0 && skWindow.IsOpen);
        yield return PressRaw(Key.DownArrow);
        Check("Pfeil runter von Brace: Hilt Strike", SkSelectedId() == "hilt_strike", SkSelectedId());
        Check("Hilt Strike ohne Punkt: Grund im Text, Learn aus",
            skWindow.DetailStatus == "No skill point left." && !skWindow.CanLearnSelected && skWindow.DetailRequires == "Requires: Brace (learned)" && skWindow.DetailInfo == "Active | adjacent enemy | cooldown 6",
            skWindow.DetailStatus + " / " + skWindow.DetailRequires + " / " + skWindow.DetailInfo);
        string log0 = LogText;
        yield return PressRaw(Key.Enter);
        Check("Enter ohne Punkt: nichts gelernt, keine Logzeile", !skAbilities.IsLearned(SkView("hilt_strike").Node.ability) && LogText == log0 && skAbilities.SkillPoints == 0);
        yield return PressRaw(Key.Escape);
        yield return Frames(3);

        // ---- level 2: a real level-up gives 1 point ----
        int level = (int)F(P, "level");
        P.AddXp(XpToNext());
        yield return Frames(2);
        Check("Level-Up: Stufe +1, genau 1 Punkt, Logzeile", (int)F(P, "level") == level + 1 && skAbilities.SkillPoints == 1 && LogText.Contains("skill point"), "level " + (int)F(P, "level") + " Punkte " + skAbilities.SkillPoints);
        yield return SkOpenByK();
        yield return Frames(3);
        Check("Punkte-Anzeige nach Level-Up: 1", skWindow.PointsLabel == "Points: 1", skWindow.PointsLabel);
        states = SkStates();
        Debug.Log("[PLAYTEST] Zustände Stufe 2: " + states);
        Check("Stufe 2: Hilt Strike, Drilled Guard, Field Dressing lernbar (Plus, Leuchten), Prompt Collection und die Folgeknoten gesperrt",
            states == "brace:learned:check hilt_strike:learnable:plus* drilled_guard:learnable:plus* prompt_collection:locked:lock~ field_dressing:learnable:plus* bitter_measure:locked:lock~ steady_hands:locked:lock~ not_yet_written_off:locked:lock~", states);
        Check("Auswahl nach dem Öffnen: erster lernbarer Knoten (Hilt Strike), Learn an",
            SkSelectedId() == "hilt_strike" && skWindow.CanLearnSelected && skWindow.DetailStatus.StartsWith("Ready to learn"), SkSelectedId() + " / " + skWindow.DetailStatus);
        var distinct = new[] { SkView("brace").Symbol, SkView("hilt_strike").Symbol, SkView("prompt_collection").Symbol }.Distinct().Count();
        Check("Drei Zustände, drei verschiedene Symbole (ohne Farbe unterscheidbar)", distinct == 3);
        yield return SkSnap("skilltree_lvl2.png");

        // ---- keys: arrows choose, Enter learns ----
        yield return PressRaw(Key.RightArrow);
        Check("Pfeil rechts von Hilt Strike: Drilled Guard", SkSelectedId() == "drilled_guard", SkSelectedId());
        yield return PressRaw(Key.LeftArrow);
        yield return PressRaw(Key.DownArrow);
        Check("Pfeil links, runter: Prompt Collection", SkSelectedId() == "prompt_collection", SkSelectedId());
        Check("Prompt Collection: Grund ist die fehlende Voraussetzung, Learn aus",
            skWindow.DetailStatus == "Requires Hilt Strike." && skWindow.DetailRequires == "Requires: Hilt Strike (missing), Drilled Guard (missing)" && !skWindow.CanLearnSelected, skWindow.DetailStatus + " / " + skWindow.DetailRequires);
        yield return PressRaw(Key.Enter);
        Check("Enter auf gesperrtem Knoten lernt nichts, Punkt bleibt", skAbilities.SkillPoints == 1 && !skAbilities.IsLearned(SkView("prompt_collection").Node.ability));
        yield return PressRaw(Key.UpArrow);
        Check("Pfeil hoch: wieder ein Knoten der mittleren Reihe", SkSelectedId() == "hilt_strike" || SkSelectedId() == "drilled_guard", SkSelectedId());
        skWindow.Select(SkView("hilt_strike").Node.ability);
        yield return Frames(1);
        int round = SkRound;
        yield return PressRaw(Key.Enter);
        Check("Enter lernt Hilt Strike: gelernt, Punkt weg, Logzeile, kein Zug",
            skAbilities.IsLearned(SkView("hilt_strike").Node.ability) && skAbilities.SkillPoints == 0 && skWindow.PointsLabel == "Points: 0" && LogText.Contains("You learn Hilt Strike.") && SkRound == round,
            "Punkte " + skAbilities.SkillPoints + " Runde " + SkRound + " (vorher " + round + ")");
        states = SkStates();
        Check("Danach: Hilt Strike gelernt (Haken), Drilled Guard und Field Dressing ohne Punkt gesperrt",
            states.Contains("hilt_strike:learned:check ") && states.Contains("drilled_guard:locked:lock~") && states.Contains("field_dressing:locked:lock~"), states);
        Check("Detail nach dem Lernen: gelernt, Learn aus", skWindow.DetailStatus == "Learned." && !skWindow.CanLearnSelected);
        yield return PressRaw(Key.Escape);
        yield return Frames(3);

        // ---- mouse: hover chooses, click chooses, [Learn] learns ----
        skAbilities.AddSkillPoint();
        yield return SkOpenByK();
        yield return Frames(3);
        Check("Neuer Punkt angezeigt", skWindow.PointsLabel == "Points: 1", skWindow.PointsLabel);
        yield return SkMoveMouse(SkNodeScreen("steady_hands"));
        Check("Maus über Steady Hands wählt ihn (Details zeigen ihn, gesperrt wegen Field Dressing)",
            SkSelectedId() == "steady_hands" && skWindow.DetailName == "Steady Hands" && skWindow.DetailStatus == "Requires Field Dressing.", SkSelectedId() + " / " + skWindow.DetailStatus);
        yield return ClickAtRaw(SkNodeScreen("field_dressing"));
        Check("Klick auf Field Dressing wählt ihn: Details und Learn an",
            SkSelectedId() == "field_dressing" && skWindow.DetailName == "Field Dressing" && skWindow.DetailInfo == "Active | self | cooldown 30 (in combat)" && skWindow.CanLearnSelected,
            SkSelectedId() + " / " + skWindow.DetailInfo + " / learn " + skWindow.CanLearnSelected);
        Check("Klick auf den Knoten allein lernt nicht", !skAbilities.IsLearned(SkView("field_dressing").Node.ability) && skAbilities.SkillPoints == 1);
        yield return ClickAtRaw(ScreenOf(SkLearnButton.GetComponent<RectTransform>()));
        Check("Klick auf [Learn]: Field Dressing gelernt, Punkt weg, Anzeige 0",
            skAbilities.IsLearned(SkView("field_dressing").Node.ability) && skAbilities.SkillPoints == 0 && skWindow.PointsLabel == "Points: 0" && SkView("field_dressing").State == SkillNodeState.Learned && LogText.Contains("You learn Field Dressing."),
            "Punkte " + skAbilities.SkillPoints + " " + SkView("field_dressing").StateLabel);
        Check("Bitter Measure: Voraussetzung erfüllt, aber kein Punkt = gesperrt", SkView("bitter_measure").State == SkillNodeState.Locked);
        yield return ClickAtRaw(ScreenOf(SkLearnButton.GetComponent<RectTransform>()));
        Check("Klick auf [Learn] ohne Punkt (Knopf aus) ändert nichts", skAbilities.SkillPoints == 0 && !skAbilities.IsLearned(SkView("bitter_measure").Node.ability));

        // ---- a level-up while the window is open shows at once ----
        P.AddXp(XpToNext());
        yield return Frames(3);
        Check("Level-Up bei offenem Fenster: Anzeige 1 Punkt, Bitter Measure und Steady Hands lernbar",
            skWindow.PointsLabel == "Points: 1" && SkView("bitter_measure").State == SkillNodeState.Learnable && SkView("steady_hands").State == SkillNodeState.Learnable, skWindow.PointsLabel + " " + SkStates());
        // A passive that changes the cooldown of another one shows in its details (effective cooldown).
        Check("Drilled Guard lernen per API (nutzt den Punkt)", skAbilities.Learn(SkView("drilled_guard").Node) && skAbilities.SkillPoints == 0);
        yield return Frames(2);
        skWindow.Select(skTree.startAbilities[0]);
        yield return Frames(1);
        Check("Details Brace nach Drilled Guard: wirksame Abklingzeit 3 (Basis 5)", skWindow.DetailInfo == "Active | self | cooldown 3 (base 5)", skWindow.DetailInfo);
        skWindow.Select(SkView("drilled_guard").Node.ability);
        yield return Frames(1);
        Check("Details Drilled Guard: passiv, Voraussetzung Brace", skWindow.DetailInfo == "Passive" && skWindow.DetailRequires == "Requires: Brace (learned)", skWindow.DetailInfo + " / " + skWindow.DetailRequires);
        Check("Texte der Details nur ASCII (die Schrift ist ein statischer Atlas)",
            new[] { skWindow.DetailName, skWindow.DetailInfo, skWindow.DetailDescription, skWindow.DetailRequires, skWindow.DetailStatus, skWindow.PointsLabel }.All(s => s.All(c => c < 128)));
        yield return PressRaw(Key.K);
        Check("K schließt am Ende", !skWindow.IsOpen);
        SkInfo("Laufzeit Lernen: " + ( Time.realtimeSinceStartup - startedAt ).ToString("F0") + " s seit Start des Laufs (Watchdog 300 s)");
    }
}
#endif
