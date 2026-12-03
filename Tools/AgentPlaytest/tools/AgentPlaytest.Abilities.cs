#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.InputSystem;

using Scripts;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Fähigkeiten", step 1 (wave 0): AB1 data model, skill points, learning, the run state over Dungeon1 and
// back, restart, and the hooks in the existing files (IsMyTurn with the window, PlayerAttack guard, cooldown tick, PreventDeath).
// The real ability assets come with step 5: AB1 builds ScriptableObjects at run time and attaches the component itself,
// the scenes get theirs with step 7. Runs in RunSession (as SC7) and alone with RunAbilityData.

// PlayerAbilities with a switch for the cheat-death hook, so the "caught" branch of PreventDeath can be tested before step 2.
public class AbilityProbe : PlayerAbilities {
    public bool cheatDeath;
    public override bool TryCheatDeath() { return cheatDeath; }
}

public partial class AgentPlaytest {
    public static void RunAbilityData() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "AB1");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    // The key carries "SC" so RunSession plays it next to SC5 (the other scene-change scenario); alone via RunAbilityData.
    private void AddAbilitySteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnOpenWorld) return;
        d["SC7 AB1 Fähigkeiten im Lauf"] = AB1Abilities;
    }

    private AbilityDefinition NewAbility(string id, string name, AbilityKind kind, int cooldown, bool combatOnly = false) {
        var a = ScriptableObject.CreateInstance<AbilityDefinition>();
        a.id = id;
        a.name = id;
        a.displayName = name;
        a.kind = kind;
        a.cooldownTurns = cooldown;
        a.cooldownOnlyInCombat = combatOnly;
        return a;
    }

    private SkillNode NewNode(AbilityDefinition a, int row, int column, params AbilityDefinition[] requires) {
        return new SkillNode { ability = a, row = row, column = column, requires = requires.ToList() };
    }

    private int XpToNext() {
        return (int)F(P, "xpToNextLevel") - (int)F(P, "xp");
    }

    // The run's ability data in one line (no component needed: a scene without PlayerAbilities still keeps it).
    private string AbilityRunValues() {
        var run = GameSession.Run;
        return "points=" + run.skillPoints + " learned=" + string.Join(",", run.learned) + " cd=" + string.Join(",", run.cooldowns.Select(c => c.id + ":" + c.remaining))
            + " guard=" + run.guardCharged + " start=" + run.startAbilitiesGranted;
    }

    // The same as the component sees it.
    private string AbilityComponentValues(PlayerAbilities ab, params AbilityDefinition[] all) {
        return "points=" + ab.SkillPoints + " learned=" + string.Join(",", all.Where(a => ab.IsLearned(a)).Select(a => a.id)) + " cd="
            + string.Join(",", all.Where(a => ab.GetRemainingCooldown(a) > 0).Select(a => a.id + ":" + ab.GetRemainingCooldown(a))) + " bar=" + string.Join(",", ab.BarSlots.Select(a => a.id));
    }

    private AbilityProbe AttachAbilities(SkillTreeDefinition tree) {
        var old = P.GetComponent<PlayerAbilities>();
        if (old != null) DestroyImmediate(old); // immediate: a Destroy would leave the old one for GetComponent until the frame ends
        var ab = P.gameObject.AddComponent<AbilityProbe>();
        ab.Tree = tree;
        return ab;
    }

    // ---- AB1: data model, points, learning, run state over Dungeon1 and back, restart, hooks ----
    private IEnumerator AB1Abilities() {
        yield return Frames(2);
        // The tree of the plan, without texts: Office Drill (Brace, Hilt Strike, Drilled Guard, Prompt Collection) and Ash and Lint (two nodes).
        var brace = NewAbility("brace", "Brace", AbilityKind.Active, 5);
        var hilt = NewAbility("hilt_strike", "Hilt Strike", AbilityKind.Active, 6);
        var drilled = NewAbility("drilled_guard", "Drilled Guard", AbilityKind.Passive, 0);
        var prompt = NewAbility("prompt_collection", "Prompt Collection", AbilityKind.Passive, 0);
        var dressing = NewAbility("field_dressing", "Field Dressing", AbilityKind.Active, 30, true);
        var bitter = NewAbility("bitter_measure", "Bitter Measure", AbilityKind.Passive, 0);
        var all = new[] { brace, hilt, drilled, prompt, dressing, bitter };
        var braceNode = NewNode(brace, 0, 0);
        var hiltNode = NewNode(hilt, 1, 0, brace);
        var drilledNode = NewNode(drilled, 1, 1, brace);
        var promptNode = NewNode(prompt, 2, 0, hilt, drilled);
        var dressingNode = NewNode(dressing, 0, 3);
        var bitterNode = NewNode(bitter, 1, 3, dressing);
        var tree = ScriptableObject.CreateInstance<SkillTreeDefinition>();
        tree.branches.Add(new SkillBranch { name = "Office Drill", nodes = { braceNode, hiltNode, drilledNode, promptNode } });
        tree.branches.Add(new SkillBranch { name = "Ash and Lint", nodes = { dressingNode, bitterNode } });
        tree.startAbilities.Add(brace);

        var problems = new List<string>();
        Check("Baum gültig (Validate)", tree.Validate(problems), string.Join("; ", problems));
        Check("Baum findet Knoten und Id", tree.FindNode(hilt) == hiltNode && tree.FindAbility("field_dressing") == dressing && tree.FindAbility("nope") == null && tree.AllNodes().Count() == 6);
        var a1 = NewAbility("a1", "A1", AbilityKind.Active, 1);
        var a2 = NewAbility("a2", "A2", AbilityKind.Active, 1);
        var bad = ScriptableObject.CreateInstance<SkillTreeDefinition>();
        bad.branches.Add(new SkillBranch { name = "Bad", nodes = { NewNode(a1, 0, 0, a2), NewNode(a2, 0, 1, a1), NewNode(brace, 0, 1, dressing) } });
        bad.startAbilities.Add(hilt);
        var badProblems = new List<string>();
        Check("Kaputter Baum: Kreis, fehlende Voraussetzung, doppelte Zelle, fremde Startfähigkeit",
            !bad.Validate(badProblems) && badProblems.Any(p => p.Contains("cycle")) && badProblems.Any(p => p.Contains("not in the tree")) && badProblems.Any(p => p.Contains("shares")), string.Join("; ", badProblems));

        // RunState helpers on their own.
        var rs = new RunState();
        Check("RunState neu: 0 Punkte, nichts gelernt, nichts abklingend, keine Ladung",
            rs.skillPoints == 0 && rs.learned.Count == 0 && rs.cooldowns.Count == 0 && !rs.guardCharged && !rs.wakeHintShown && !rs.startAbilitiesGranted);
        Check("RunState: einmal lernen, doppelt und leer abgelehnt", rs.AddLearned("x") && !rs.AddLearned("x") && !rs.AddLearned("") && rs.IsLearned("x") && !rs.IsLearned("y") && rs.learned.Count == 1);
        rs.SetCooldown("x", 3);
        rs.SetCooldown("x", 2);
        Check("RunState: Abklingzeit ersetzt, ein Eintrag", rs.GetCooldown("x") == 2 && rs.cooldowns.Count == 1 && rs.GetCooldown("y") == 0);
        rs.SetCooldown("x", 0);
        Check("RunState: 0 löscht den Eintrag", rs.cooldowns.Count == 0 && rs.GetCooldown("x") == 0);

        // ---- start equipment ----
        // Step 7: the scene carries a PlayerAbilities with SkillTree.asset, so the run already holds the start equipment (Brace, 0 points).
        var wiredAbilities = P.GetComponent<PlayerAbilities>();
        Check("Verdrahtet: genau ein PlayerAbilities am Player mit SkillTree.asset", wiredAbilities != null && P.GetComponents<PlayerAbilities>().Length == 1 && wiredAbilities.Tree != null
            && wiredAbilities.Tree == Asset<SkillTreeDefinition>("Assets/Abilities/SkillTree.asset"));
        Check("Frischer Lauf mit verdrahteter Komponente: nur Brace, 0 Punkte", AbilityRunValues() == "points=0 learned=brace cd= guard=False start=True" && wiredAbilities.IsLearned(wiredAbilities.Tree.FindAbility("brace")), AbilityRunValues());
        if (Environment.GetEnvironmentVariable("AGENT_SNAP_DIR") != null) {
            yield return Frames(4); // the bar looks the component up in OnEnable and refreshes on Changed
            Snap("ability_play.png"); // step 7 picture: the bar in the village, the real game view with the wired component
        }
        var ab = AttachAbilities(tree);
        int changes = 0;
        ab.Changed += () => changes++;
        Check("Start: Brace gelernt, 0 Punkte, nur Brace auf der Leiste", ab.IsLearned(brace) && !ab.IsLearned(hilt) && ab.SkillPoints == 0 && ab.BarSlots.Count == 1 && ab.BarSlots[0] == brace,
            AbilityComponentValues(ab, all));
        Check("Start: Lauf enthält [brace]", AbilityRunValues() == "points=0 learned=brace cd= guard=False start=True", AbilityRunValues());
        var again = AttachAbilities(tree);
        Check("Zweite Komponente im selben Lauf gewährt Brace nicht doppelt", GameSession.Run.learned.Count == 1 && again.IsLearned(brace), AbilityRunValues());
        ab = again;
        ab.Changed += () => changes++;
        changes = 0;

        // ---- learning needs a point and the requirements ----
        string reason;
        Check("Ohne Punkt: nicht lernbar, Grund nennt den Punkt", !ab.CanLearn(hiltNode, out reason) && reason == "No skill point left.", reason);
        Check("Ohne Punkt: Learn ändert nichts", !ab.Learn(hiltNode) && !ab.IsLearned(hilt) && ab.SkillPoints == 0 && changes == 0);
        Check("Brace schon gelernt: abgelehnt", !ab.CanLearn(braceNode, out reason) && reason == "Already learned.", reason);
        Check("Knoten außerhalb des Baums und null: abgelehnt", !ab.CanLearn(NewNode(a1, 0, 0), out reason) && reason.Contains("not part") && !ab.CanLearn(null, out reason));

        int level0 = (int)F(P, "level");
        P.AddXp(XpToNext());
        // Since step 2 a level-up raises Changed (bar and window listen); count it here, then only learning below.
        Check("Level-Up feuert Changed", changes == 1, "changes=" + changes);
        changes = 0;
        Check("Ein Level-Up gibt genau einen Punkt", (int)F(P, "level") == level0 + 1 && ab.SkillPoints == 1 && GameSession.Run.skillPoints == 1, "level " + F(P, "level") + " Punkte " + ab.SkillPoints);
        Check("Logzeile: ein Punkt, Taste K", LogText.Contains("You have 1 skill point. Press K to learn."), LogText);
        Check("Hilt Strike lernbar", ab.CanLearn(hiltNode, out reason) && reason == "", reason);
        Check("Prompt Collection mit Punkt, aber ohne Voraussetzung: gesperrt", !ab.CanLearn(promptNode, out reason) && reason == "Requires Hilt Strike.", reason);
        Check("Learn(Prompt) ohne Voraussetzung: abgelehnt, Punkt bleibt", !ab.Learn(promptNode) && ab.SkillPoints == 1 && !ab.IsLearned(prompt));
        Check("Learn(Hilt Strike) klappt, kostet den Punkt", ab.Learn(hiltNode) && ab.IsLearned(hilt) && ab.SkillPoints == 0 && changes == 1, AbilityComponentValues(ab, all));
        Check("Zweimal lernen abgelehnt", !ab.Learn(hiltNode) && changes == 1);

        // Two levels in one go: two points.
        level0 = (int)F(P, "level");
        int xp = XpToNext();
        int changesBefore = changes;
        P.AddXp(xp + 2 * (int)F(P, "xpToNextLevel"));
        changes = changesBefore; // the two level-ups are not part of the learning count
        Check("Zwei Level auf einmal: zwei Punkte", (int)F(P, "level") == level0 + 2 && ab.SkillPoints == 2, "level " + F(P, "level") + " Punkte " + ab.SkillPoints);
        Check("Logzeile: zwei Punkte", LogText.Contains("You have 2 skill points. Press K to learn."));
        Check("Prompt Collection braucht beide Voraussetzungen (Drilled Guard fehlt)", !ab.CanLearn(promptNode, out reason) && reason == "Requires Drilled Guard." && !ab.Learn(promptNode) && ab.SkillPoints == 2, reason);
        Check("Ash and Lint: Bitter Measure braucht Field Dressing", !ab.CanLearn(bitterNode, out reason) && reason == "Requires Field Dressing.", reason);
        Check("Drilled Guard gelernt", ab.Learn(drilledNode) && ab.SkillPoints == 1);
        Check("Prompt Collection gelernt (beide Voraussetzungen)", ab.CanLearn(promptNode, out reason) && ab.Learn(promptNode) && ab.SkillPoints == 0, reason);
        Check("Reihenfolge im Lauf: brace, hilt, drilled, prompt", string.Join(",", GameSession.Run.learned) == "brace,hilt_strike,drilled_guard,prompt_collection", string.Join(",", GameSession.Run.learned));
        Check("Leiste: nur aktive, in Lernreihenfolge (Brace, Hilt Strike)", string.Join(",", ab.BarSlots.Select(a => a.id)) == "brace,hilt_strike");
        Check("Changed bei jedem Lernen, nie bei Ablehnung", changes == 3, "changes=" + changes);

        // ---- a spare point, then Field Dressing, then one more point to carry over ----
        P.AddXp(XpToNext());
        Check("Dritter Punkt, Field Dressing gelernt", ab.SkillPoints == 1 && ab.Learn(dressingNode) && ab.SkillPoints == 0 && string.Join(",", ab.BarSlots.Select(a => a.id)) == "brace,hilt_strike,field_dressing");
        P.AddXp(XpToNext());
        Check("Ein Punkt übrig", ab.SkillPoints == 1);

        // ---- CanUse (reasons), cooldown tick ----
        string use;
        Check("CanUse: bereit", ab.CanUse(brace, out use) && use == "", use);
        Check("CanUse: nicht gelernt", !ab.CanUse(bitter, out use) && use == "You have not learned that.", use);
        Check("CanUse: passiv", !ab.CanUse(drilled, out use) && use == "Drilled Guard works on its own.", use);
        GameSession.Run.SetCooldown("brace", 3);
        Check("CanUse: abklingend nennt die Züge", !ab.CanUse(brace, out use) && use == "Brace is not ready (3 turns).", use);
        GameSession.Run.SetCooldown("brace", 1);
        Check("CanUse: eine Runde heißt turn", !ab.CanUse(brace, out use) && use == "Brace is not ready (1 turn).", use);
        GameSession.Run.SetCooldown("brace", 0);
        Check("TryUse ist in Schritt 1 ein Rumpf (nichts passiert, kein Zug)", !ab.TryUse(brace, null) && GameSession.Run.cooldowns.Count == 0 && !GameSession.Run.guardCharged);
        Check("Rümpfe: kein Schutz, kein Trankbonus, kein Todesschutz", !ab.TryConsumeGuard(null) && ab.ModifyPotionHeal(20) == 20);

        // Every turn counts cooldowns (EndPlayerTurn hook); Field Dressing only in turns with an awake enemy. The village start has none.
        GameSession.Run.SetCooldown("brace", 3);
        GameSession.Run.SetCooldown("field_dressing", 10);
        Check("Dorfstart: kein Gegner wach", !GC.AnyEnemyAwake());
        yield return Press(Key.Space);
        Check("Warten ohne wachen Gegner: Brace zählt, Field Dressing nicht", ab.GetRemainingCooldown(brace) == 2 && ab.GetRemainingCooldown(dressing) == 10, AbilityRunValues());
        ab.TickCooldowns(true);
        Check("Tick mit wachem Gegner: beide zählen", ab.GetRemainingCooldown(brace) == 1 && ab.GetRemainingCooldown(dressing) == 9, AbilityRunValues());
        ab.TickCooldowns(true);
        Check("Bereit = kein Eintrag mehr", ab.GetRemainingCooldown(brace) == 0 && GameSession.Run.cooldowns.All(c => c.id != "brace"), AbilityRunValues());

        // The window blocks the player (IsMyTurn hook), also in the frame it closes.
        var wiredWindow = F(GC, "skillTreeWindow");
        Check("Verdrahtet: GameController.skillTreeWindow ist das Fenster aus dem Canvas", wiredWindow != null && wiredWindow == FindAnyObjectByType<SkillTreeWindowScript>(FindObjectsInactive.Include));
        var windowObject = new GameObject("AB1SkillTreeWindow");
        var window = windowObject.AddComponent<SkillTreeWindowScript>();
        Check("Fenster zu: BlocksPlayer false, Spieler am Zug", !window.BlocksPlayer() && GC.IsMyTurn(TurnOwner.Player));
        SetF(GC, "skillTreeWindow", window);
        Check("Fenster zu, am GameController: Spieler am Zug", GC.IsMyTurn(TurnOwner.Player));
        window.Open();
        yield return Frames(2);
        int round = GC.GetRoundNumber();
        Check("Fenster offen: Spieler gesperrt", window.IsOpen && window.BlocksPlayer() && !GC.IsMyTurn(TurnOwner.Player));
        yield return PressRaw(Key.Space);
        yield return PressRaw(Key.D);
        Check("Fenster offen: Space und D bewegen nicht", GC.GetRoundNumber() == round, "Runde " + round + " -> " + GC.GetRoundNumber());
        window.Close();
        Check("Im Schließ-Frame noch gesperrt", !window.IsOpen && window.BlocksPlayer() && !GC.IsMyTurn(TurnOwner.Player));
        yield return Frames(2);
        Check("Danach frei", !window.BlocksPlayer() && GC.IsMyTurn(TurnOwner.Player));
        SetF(GC, "skillTreeWindow", wiredWindow); // back to the one from the scene
        Destroy(windowObject);

        // ---- Dungeon1 and back: everything stays ----
        GameSession.Run.cooldowns.Clear(); // fixed order for the comparison string
        GameSession.Run.SetCooldown("brace", 3);
        GameSession.Run.SetCooldown("field_dressing", 17);
        GameSession.Run.guardCharged = true;
        string runValues = AbilityRunValues();
        string compValues = AbilityComponentValues(ab, all);
        Debug.Log("[PLAYTEST] Fähigkeiten vorher: " + runValues + " | " + compValues);
        Check("Vor dem Abstieg: 1 Punkt, 5 gelernt, 2 Abklingzeiten, Ladung", runValues == "points=1 learned=brace,hilt_strike,drilled_guard,prompt_collection,field_dressing cd=brace:3,field_dressing:17 guard=True start=True", runValues);

        for (int trip = 1; trip <= 2; trip++) {
            TeleportPlayerWithCamera(OwNextToStairs);
            yield return Press(Key.D);
            yield return WaitForScene("Dungeon1");
            Check("Reise " + trip + ": in Dungeon1", SceneName == "Dungeon1" && PlayerCount == 1, SceneName);
            var sceneAbilities = P.GetComponent<PlayerAbilities>();
            Check("Reise " + trip + ": Lauf unverändert (die verdrahtete Komponente der neuen Szene ändert ihn nicht)", sceneAbilities != null && sceneAbilities.Tree != null && AbilityRunValues() == runValues, AbilityRunValues());
            var down = AttachAbilities(tree);
            Check("Reise " + trip + ": neue Komponente sieht dasselbe (Punkte, Gelernt, Abklingzeit, Leiste)", AbilityComponentValues(down, all) == compValues && AbilityRunValues() == runValues, AbilityComponentValues(down, all));
            if (trip == 1) {
                yield return Press(Key.W);
                yield return WaitForScene("OpenWorld");
                Check("Zurück in OpenWorld", SceneName == "OpenWorld" && PlayerCount == 1, SceneName);
                Check("Zurück: Lauf unverändert", AbilityRunValues() == runValues, AbilityRunValues());
                ab = AttachAbilities(tree);
                Check("Zurück: neue Komponente sieht dasselbe", AbilityComponentValues(ab, all) == compValues, AbilityComponentValues(ab, all));
            } else {
                ab = down;
            }
        }

        // ---- hooks in the dungeon with an awake enemy ----
        var probe = (AbilityProbe)ab;
        var bat = FindObjectsByType<EnemyController>().First(e => e.GetXY() == DgBat);
        var beside = FreeNeighbour(P.GetXY());
        Check("Freies Nachbarfeld für die Fledermaus", beside != null);
        var from = bat.GetXY();
        GC.SetTile(from.x, from.y, TileValue.Empty);
        SetF(bat, "x", beside.Value.x);
        SetF(bat, "y", beside.Value.y);
        GC.SetTile(beside.Value.x, beside.Value.y, TileValue.Enemy);
        bat.transform.position = GC.TileToWorldCoordinate(beside.Value.x, beside.Value.y);
        GC.UpdateEnemyRegister(bat); // a teleport bypasses Move: keep the register of the chunk right
        GameSession.Run.SetCooldown("brace", 4);
        GameSession.Run.SetCooldown("field_dressing", 10);
        Check("Fledermaus anliegend: ein Gegner ist wach", GC.AnyEnemyAwake());
        yield return Press(Key.Space);
        Check("Runde mit wachem Gegner: auch Field Dressing zählt", ab.GetRemainingCooldown(brace) == 3 && ab.GetRemainingCooldown(dressing) == 9, AbilityRunValues());

        // Aiming: the click chooses a target and is no attack.
        AbilityTargeting.Begin(brace);
        Check("Zielmodus an", AbilityTargeting.IsAiming && AbilityTargeting.Pending == brace);
        int batHealth = bat.GetHealth();
        round = GC.GetRoundNumber();
        yield return Click(beside.Value);
        Check("Klick im Zielmodus greift nicht an und kostet keinen Zug", bat.GetHealth() == batHealth && GC.GetRoundNumber() == round && GC.IsMyTurn(TurnOwner.Player), "Leben " + batHealth + " -> " + bat.GetHealth());
        AbilityTargeting.Cancel();
        Check("Zielmodus aus", !AbilityTargeting.IsAiming && AbilityTargeting.Pending == null);
        yield return Click(beside.Value);
        Check("Ohne Zielmodus greift der Klick an", !bat.GetIsAlive() || bat.GetHealth() < batHealth, "Leben " + batHealth + " -> " + bat.GetHealth());
        Check("Cancel ohne Ziel ist harmlos", Do(() => AbilityTargeting.Cancel()) && !AbilityTargeting.IsAiming);

        // Death: a probe that catches it leaves one health, without catching the player dies (SC6 plays the rest of the death).
        probe.cheatDeath = true;
        P.AdjustHealth(-9999);
        Check("PreventDeath fängt den Tod: lebt mit 1 Leben, kein Game Over", P.GetIsAlive() && P.GetHealth() == 1 && !GC.IsGameOver(), "Leben " + P.GetHealth());
        probe.cheatDeath = false;
        P.AdjustHealth(-1);
        Check("Ohne Fang: Tod und Game Over wie bisher", !P.GetIsAlive() && P.GetHealth() == 0 && GC.IsGameOver());

        // ---- restart: a new run with the start equipment ----
        FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include).RestartLevel();
        yield return Frames(6);
        Check("Restart: im Dorf, ein Player", SceneName == "OpenWorld" && PlayerCount == 1, SceneName);
        Check("Restart: der Lauf enthält nur noch die Start-Ausstattung (die verdrahtete Komponente gibt Brace)", AbilityRunValues() == "points=0 learned=brace cd= guard=False start=True", AbilityRunValues());
        var fresh = AttachAbilities(tree);
        Check("Restart: Start-Ausstattung (Brace gelernt, 0 Punkte, keine Abklingzeit, keine Ladung)",
            AbilityRunValues() == "points=0 learned=brace cd= guard=False start=True" && fresh.IsLearned(brace) && !fresh.IsLearned(hilt) && fresh.SkillPoints == 0 && fresh.BarSlots.Count == 1, AbilityRunValues());

        // The same component after a Reset without scene change: it reads the new run on every call.
        GameSession.Run.skillPoints = 5;
        GameSession.Run.AddLearned("hilt_strike");
        GameSession.Run.SetCooldown("brace", 2);
        GameSession.Run.guardCharged = true;
        GameSession.Reset();
        Check("Reset: dieselbe Komponente liefert wieder die Start-Ausstattung", fresh.SkillPoints == 0 && fresh.IsLearned(brace) && !fresh.IsLearned(hilt) && fresh.GetRemainingCooldown(brace) == 0
            && AbilityRunValues() == "points=0 learned=brace cd= guard=False start=True", AbilityRunValues());
    }

    private static bool Do(Action action) {
        action();
        return true;
    }
}
#endif
