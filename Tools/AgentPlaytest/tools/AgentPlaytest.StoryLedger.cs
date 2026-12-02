#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.InputSystem;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Tarnwick und erste Story", wave A track L (steps 5, 6, 8: DG5, IN1, IN2). Owned by that track only.
// DG5* run on Dungeon1 (RunDungeon, filter "DG"), IN1/IN2 on OpenWorld: run.sh AgentPlaytest.RunLedger (own filter "IN1,IN2").
// The scenes carry no RunIntro before story step 9: the scenarios create one at runtime, or use the one in the scene.
public partial class AgentPlaytest {
    public static void RunLedger() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "IN1,IN2");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private void AddStoryLedgerSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (OnDungeon) {
            d["DG5 Ledger: Beute, Aufheben, Benutzen, Wiederbetreten"] = DG5Ledger;
            d["DG5 Ledger: Regeln der Zweitbeute"] = DG5LedgerRules;
            d["DG5 Skelette geben 1 bis 3 Mark"] = DG5Marks;
        }
        if (OnOpenWorld) {
            d["IN1 Brief und Epilog"] = IN1Letter;
            d["IN2 Helm-Erinnerung"] = IN2Helm;
        }
    }

    private ItemObject LedgerAsset { get { return Asset<ItemObject>("Assets/Items/Ledger.asset"); } }

    private const string LedgerDescription = "A tallyman's ledger, swollen with damp. Every line is a name, a number, a debt.";

    private EnemyController Guardian { get { return FindObjectsByType<EnemyController>().First(e => e.GetEntityName() == "The Tallyman"); } }

    // ---- DG5: the guardian drops blade and ledger, pick-up logs the description, use asks, no second ledger ----
    private IEnumerator DG5Ledger() {
        yield return Frames(2);
        var ledger = LedgerAsset;
        var blade = Blade;
        Check("Ledger.asset: Quest-Gegenstand, 1x1, Stapel 1, value 0, Beschreibung aus dem Plan, Sprite, LedgerBurn als Benutzen-Dialog",
            ledger is QuestItemObject q && ledger.GridWidth == 1 && ledger.GridHeight == 1 && ledger.MaxStack == 1 && ledger.value == 0
            && ledger.description == LedgerDescription && ledger.ItemSprite != null && q.useDialogue != null && q.useDialogue.name == "LedgerBurn" && q.useNode == "ask",
            ledger == null ? "fehlt" : ledger.description);
        var guardian = Guardian;
        Check("Wächter: Zweitbeute Ledger, Wurf bleibt genau die Klinge", guardian.GetGuaranteedDrop() == ledger && guardian.RollLoot().Count == 1 && guardian.RollLoot()[0] == blade);
        Check("Skelette und Fledermäuse haben keine Zweitbeute", FindObjectsByType<EnemyController>().Where(e => e != guardian).All(e => e.GetGuaranteedDrop() == null));
        Check("Lauf frisch: Ledger noch nicht vermerkt", !GameSession.Run.ledgerDropped && GameSession.Run.ledgerOutcome == "");

        yield return FightGuardian(guardian, 2, 60, true);
        var spot = fightSpot;
        Check("Wächter stirbt", !guardian.GetIsAlive() && !guardian.gameObject.activeSelf, "hp " + guardian.GetHealth());
        var items = GC.GetTile(spot.x, spot.y).getItemList();
        Check("Klinge und Ledger liegen auf seinem Feld (zwei Teile)", items.Count == 2 && items.Contains(blade) && items.Contains(ledger), string.Join(",", items.Select(i => i.name)));
        Check("Log: Ledger und Klinge", LogText.Contains("The Tallyman dropped Ledger.") && LogText.Contains("The Tallyman dropped GuardianBlade."), LogText.Replace("\n", " / "));
        Check("Auf dem Feld zeigt die Karte weiter die Klinge (DG3)", Markers.ContainsKey(spot) && Markers[spot].sprite == blade.ItemSprite);
        Check("Beim Fallen noch nicht vermerkt (liegt es unaufgehoben, fällt es wieder)", !GameSession.Run.ledgerDropped);

        // Walk onto the tile and pick up the ledger.
        var d = spot - P.GetXY();
        yield return Press(d.x > 0 ? Key.D : d.x < 0 ? Key.A : d.y > 0 ? Key.S : Key.W);
        Check("Spieler steht auf dem Feld des Wächters", P.GetXY() == spot, P.GetXY().ToString());
        var element = Elements.FirstOrDefault(el => el.GetItem() == ledger);
        Check("Ledger in der Liste des Feldes", element != null, "Einträge " + Elements.Length);
        if (element == null) yield break;
        element.PressedOnListElement();
        yield return Frames(3);
        Check("Ledger im Pack", Has(ledger));
        Check("Log: Aufheben und Beschreibung", LogText.Contains("You pick up Ledger.") && LogText.Contains(LedgerDescription), LogText.Replace("\n", " / "));
        Check("Aufgehoben: im Lauf vermerkt", GameSession.Run.ledgerDropped);
        Check("Ledger nicht mehr auf dem Feld, Klinge schon", !GC.GetTile(spot.x, spot.y).getItemList().Contains(ledger) && GC.GetTile(spot.x, spot.y).getItemList().Contains(blade));

        // Use: the question opens, "Put it away" changes nothing.
        int round = GC.GetRoundNumber();
        int standing = GameSession.Run.officeStanding;
        string packBefore = PackValues();
        P.UseItem(Pack.Find(ledger));
        yield return Frames(3);
        Check("Benutzen öffnet LedgerBurn: Sprecher, Frage, zwei Antworten", DialogueOpen && DialogueSpeaker == "The Ledger" && DialogueBody.Contains("Burning it frees what it binds. The Office calls that ember theft.")
            && AnswerButtons.Count == 2, DialogueSpeaker + " / " + DialogueBody + " / " + AnswerButtons.Count);
        yield return Press(Key.Digit2);
        Check("Put it away: Fenster zu, Ledger im Pack, Pack gleich, keine Runde, Ansehen und Wahl unverändert, keine Brennzeile",
            !DialogueOpen && Has(ledger) && PackValues() == packBefore && GC.GetRoundNumber() == round && GameSession.Run.officeStanding == standing
            && GameSession.Run.ledgerOutcome == "" && !LogText.Contains("The pages curl"), PackValues() + " | " + LogText.Replace("\n", " / "));

        // Burn it: Resolve("burn", -3) is called (the body is filled by track D; until then only the call itself can be seen).
        P.UseItem(Pack.Find(ledger));
        yield return Frames(3);
        Check("Zweites Benutzen öffnet die Frage wieder", DialogueOpen && AnswerButtons.Count == 2);
        yield return Press(Key.Digit1);
        Check("Burn it: Fenster zu, Brennzeile im Log", !DialogueOpen && LogText.Contains("The pages curl. The smoke smells of wet wool and lead."), LogText.Replace("\n", " / "));
        if (GameSession.Run.ledgerOutcome == "burn") {
            Check("Resolve lief: Wahl burn, Ansehen -3, Ledger weg", GameSession.Run.officeStanding == standing - 3 && !Has(ledger), "Ansehen " + GameSession.Run.officeStanding + ", Pack " + PackValues());
        } else {
            Debug.Log("[PLAYTEST] INFO DG5: nach Burn it ist ledgerOutcome '" + GameSession.Run.ledgerOutcome + "' (StoryOutcome.Resolve ist noch der leere Rumpf von Track D); der Aufruf selbst ist an der Brennzeile und dem geschlossenen Fenster zu sehen");
        }

        // Back up the stairs and down again: Dungeon1 loads fresh, the Tallyman stands there again, but no second ledger.
        TeleportPlayerWithCamera(DgStart);
        yield return Press(Key.W);
        yield return WaitForScene("OpenWorld");
        Check("Treppe hoch nach OpenWorld", SceneName == "OpenWorld", SceneName);
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        Check("Wieder in Dungeon1, Wächter steht wieder da, Lauf behält den Vermerk", SceneName == "Dungeon1" && Guardian.GetIsAlive() && GameSession.Run.ledgerDropped, SceneName);
        Check("Wächter: keine Zweitbeute mehr", Guardian.GetGuaranteedDrop() == null);
        yield return FightGuardian(Guardian, 2, 60, true);
        var again = GC.GetTile(fightSpot.x, fightSpot.y).getItemList();
        Check("Zweiter Tod: nur die Klinge, kein neues Ledger", again.Count == 1 && again[0] == blade, string.Join(",", again.Select(i => i.name)));
    }

    // The rule of the extra drop, state by state (no fight needed).
    private IEnumerator DG5LedgerRules() {
        yield return Frames(2);
        var ledger = LedgerAsset;
        var guardian = Guardian;
        var run = GameSession.Run;
        Check("Frischer Lauf: Ledger fällt", guardian.GetGuaranteedDrop() == ledger);
        run.ledgerOutcome = "office";
        Check("Wahl getroffen (office): kein Ledger", guardian.GetGuaranteedDrop() == null);
        run.ledgerOutcome = "burn";
        Check("Wahl getroffen (burn): kein Ledger", guardian.GetGuaranteedDrop() == null);
        run.ledgerOutcome = "";
        Check("Wahl wieder leer: Ledger fällt", guardian.GetGuaranteedDrop() == ledger);
        run.ledgerDropped = true;
        Check("Schon aufgehoben (Merker): kein Ledger", guardian.GetGuaranteedDrop() == null);
        run.ledgerDropped = false;
        Check("Merker weg: Ledger fällt", guardian.GetGuaranteedDrop() == ledger);
        Check("Ledger ins Pack gelegt", Pack.TryAdd(ledger) && Has(ledger));
        Check("Ledger im Pack: kein zweites", guardian.GetGuaranteedDrop() == null);
        Pack.RemoveOne(Pack.Find(ledger));
        Check("Ledger wieder aus dem Pack: es fällt wieder", guardian.GetGuaranteedDrop() == ledger);
        yield return Frames(1);
    }

    // ---- DG5 marks: every skeleton gives 1 to 3, bats and the guardian none ----
    private IEnumerator DG5Marks() {
        yield return Frames(2);
        var enemies = FindObjectsByType<EnemyController>().ToList();
        var skeletons = enemies.Where(e => e.GetEntityName() == "Skeleton").ToList();
        Check("Fünf Skelette, Werte 1 bis 3; Fledermäuse und Wächter 0", skeletons.Count == 5 && skeletons.All(e => (int)F(e, "marksMin") == 1 && (int)F(e, "marksMax") == 3)
            && enemies.Where(e => e.GetEntityName() != "Skeleton").All(e => (int)F(e, "marksMax") == 0 && (int)F(e, "marksMin") == 0),
            string.Join(",", enemies.Select(e => e.GetEntityName() + " " + F(e, "marksMin") + "-" + F(e, "marksMax"))));
        Check("Lauf startet mit 0 Mark", GameSession.Run.marks == 0);
        var deltas = new List<int>();
        foreach (var sk in skeletons) {
            int before = GameSession.Run.marks;
            sk.AdjustHealth(-999);
            deltas.Add(GameSession.Run.marks - before);
        }
        Debug.Log("[PLAYTEST] MARK Skelette: " + string.Join(" ", deltas) + " = " + GameSession.Run.marks);
        Check("Jedes Skelett gab 1 bis 3 Mark", deltas.All(x => x >= 1 && x <= 3), string.Join(",", deltas));
        Check("Summe im Lauf stimmt", GameSession.Run.marks == deltas.Sum(), GameSession.Run.marks + " vs " + deltas.Sum());
        Check("Log nennt die Mark", LogText.Contains("You find ") && (LogText.Contains(" mark on Skeleton.") || LogText.Contains(" marks on Skeleton.")), LogText.Replace("\n", " / "));
        int marks = GameSession.Run.marks;
        foreach (var other in enemies.Where(e => e.GetEntityName() != "Skeleton")) other.AdjustHealth(-999);
        Check("Fledermäuse und Wächter gaben keine Mark", GameSession.Run.marks == marks, GameSession.Run.marks + " vs " + marks);
        // The marks survive the stairs (the run state, not the scene, holds them).
        TeleportPlayerWithCamera(DgStart);
        yield return Press(Key.W);
        yield return WaitForScene("OpenWorld");
        Check("Mark nach dem Szenenwechsel gleich", GameSession.Run.marks == marks, GameSession.Run.marks + " vs " + marks);
    }

    // ---- brief, epilogue, helm memory ----
    private DialogueObject IntroLetterAsset { get { return Asset<DialogueObject>("Assets/Dialogues/IntroLetter.asset"); } }

    // The RunIntro of the scene (step 9 puts one into the canvas), or one created like that. Show() does nothing when the run showed the letter.
    private RunIntro IntroInScene() {
        var intro = FindAnyObjectByType<RunIntro>();
        if (intro == null) {
            intro = new GameObject("RunIntro").AddComponent<RunIntro>();
            SetF(intro, "letter", IntroLetterAsset);
        }
        return intro;
    }

    private IEnumerator ShowIntro() {
        IntroInScene().Show();
        yield return Frames(3);
    }

    // Reads the letter to its end and closes it, like a player: answer 1 on the first page, E on the last.
    private IEnumerator CloseIntro() {
        if (DialogueOpen && AnswerButtons.Count > 0 && DialogueBody.StartsWith("Item: one pledged knight")) yield return Press(Key.Digit1);
        if (DialogueOpen) yield return Press(Key.E);
    }

    private static int Words(string line) {
        return line.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    private IEnumerator RestartRun() {
        FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include).RestartLevel();
        yield return WaitForScene("OpenWorld");
        yield return Frames(3);
    }

    private IEnumerator IN1Letter() {
        yield return Frames(2);
        GameSession.Meta.knightNumber = 1;
        GameSession.Meta.lastLedger = "";
        RunIntro.ShowAtStart = true;
        var letter = IntroLetterAsset;
        Check("IntroLetter: zwei Knoten, jede Zeile 7 bis 15 Wörter", letter != null && letter.nodes.Length == 2 && letter.nodes.SelectMany(n => n.text.Split('\n')).All(l => Words(l) >= 7 && Words(l) <= 15),
            letter == null ? "fehlt" : string.Join(" | ", letter.nodes.SelectMany(n => n.text.Split('\n')).Select(l => Words(l) + ": " + l)));

        // Run start: the letter appears once.
        Check("Neuer Lauf: Brief noch nicht gezeigt", !GameSession.Run.introShown && !DialogueOpen);
        yield return ShowIntro();
        Check("Brief offen: Sprecher, erste Zeile, Merker gesetzt", DialogueOpen && DialogueSpeaker == "The Office of Final Rest" && DialogueBody.StartsWith("Item: one pledged knight. Debt carried at three hundred and forty marks.")
            && GameSession.Run.introShown, DialogueSpeaker + " / " + DialogueBody);
        Check("Erster Ritter: keine Zeile zum Vorgänger, kein Platzhalter", !DialogueBody.Contains("plume") && !DialogueBody.Contains("{"), DialogueBody);
        Check("Brief hält den Spieler an (Eingaben gehen an das Fenster)", Dialogue.BlocksPlayer());
        var at = P.GetXY();
        yield return Press(Key.D);
        Check("Taste D bewegt den Spieler nicht, solange der Brief offen ist", P.GetXY() == at, P.GetXY().ToString());
        yield return Press(Key.Digit1);
        Check("Zweite Seite: Schluss des Briefs, ohne Vorgänger-Zeile", DialogueOpen && DialogueBody.Contains("Every soul returned to rest is written off your debt.") && DialogueBody.EndsWith("Every name counted. Every soul at rest.")
            && !DialogueBody.Contains("plume"), DialogueBody);
        yield return Press(Key.E);
        Check("E schließt den Brief wie jeden Dialog", !DialogueOpen);
        yield return Press(Key.D);
        Check("Danach läuft der Spieler", P.GetXY() == at + Vector2Int.right, P.GetXY().ToString());
        yield return ShowIntro();
        Check("Nochmal Show(): nichts, der Brief kommt einmal je Lauf", !DialogueOpen);

        // Scene change: no letter in the dungeon, none on the way back.
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        yield return ShowIntro();
        Check("In Dungeon1: kein Brief, Merker bleibt", SceneName == "Dungeon1" && !DialogueOpen && GameSession.Run.introShown, SceneName);
        yield return Press(Key.W);
        yield return WaitForScene("OpenWorld");
        yield return ShowIntro();
        Check("Zurück in OpenWorld: kein Brief", SceneName == "OpenWorld" && !DialogueOpen && GameSession.Run.introShown, SceneName);

        // Restart: a new run shows it again.
        var oldRun = GameSession.Run;
        yield return RestartRun();
        Check("Restart: neuer Lauf", GameSession.Run != oldRun && SceneName == "OpenWorld");
        yield return ShowIntro();
        Check("Restart: der Brief erscheint wieder", DialogueOpen && DialogueBody.StartsWith("Item: one pledged knight") && GameSession.Run.introShown, DialogueBody);
        yield return CloseIntro();
        Check("Brief gelesen und zu", !DialogueOpen);

        // Game Over: the epilogue line follows the message; without a choice the message stays as it is.
        var window = FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include);
        var text = (TMPro.TextMeshProUGUI)F(window, "messageText");
        var table = new[] {
            new { outcome = "office", line = "Item: one ledger, returned. Tarnwick remains counted. Its reeve is under review." },
            new { outcome = "fenn", line = "Forty names get lead they never paid for. The Office counts one ledger missing." },
            new { outcome = "burn", line = "The Seam lies still at last. Over Tarnwick, the Shroud thickens by a hand." },
            new { outcome = "", line = "" },
            new { outcome = "dance", line = "" },
        };
        foreach (var row in table) {
            GameSession.Run.ledgerOutcome = row.outcome;
            window.ShowGameOver("Knight died in round 3. Game Over.");
            string expected = "Knight died in round 3. Game Over." + (row.line == "" ? "" : "\n" + row.line);
            Check("Game Over bei Wahl '" + row.outcome + "': " + (row.line == "" ? "heutige Meldung" : "Epilog-Zeile"), text.text == expected, text.text.Replace("\n", " // "));
            if (row.line != "") Check("Epilog-Zeile '" + row.outcome + "' hat 7 bis 15 Wörter", Words(row.line) >= 7 && Words(row.line) <= 15, Words(row.line).ToString());
        }
        // The real path: death with a choice in the run.
        GameSession.Run.ledgerOutcome = "burn";
        P.AdjustHealth(-999);
        yield return Frames(2);
        Check("Echter Tod mit Wahl burn: Meldung und Epilog im Fenster", GC.IsGameOver() && text.text.Contains(" Game Over.\nThe Seam lies still at last."), text.text.Replace("\n", " // "));
        Check("Game-Over-Fenster sichtbar", window.GetComponent<CanvasGroup>().alpha == 1f);
    }

    private IEnumerator IN2Helm() {
        yield return Frames(2);
        RunIntro.ShowAtStart = true;

        // The ordinals and the placeholder, without a scene.
        var ordinals = new Dictionary<int, string> {
            { 1, "first" }, { 2, "second" }, { 3, "third" }, { 4, "fourth" }, { 5, "fifth" }, { 8, "eighth" }, { 9, "ninth" }, { 11, "eleventh" }, { 12, "twelfth" },
            { 13, "thirteenth" }, { 19, "nineteenth" }, { 20, "twentieth" }, { 21, "21st" }, { 22, "22nd" }, { 23, "23rd" }, { 24, "24th" }, { 111, "111th" }, { 112, "112th" }, { 121, "121st" },
        };
        var wrong = ordinals.Where(kv => DialogueWindowScript.Ordinal(kv.Key) != kv.Value).Select(kv => kv.Key + "=" + DialogueWindowScript.Ordinal(kv.Key)).ToList();
        Check("Ordnungszahlen: first bis twentieth, danach 21st, 22nd, 23rd, 111th", wrong.Count == 0, string.Join(",", wrong));
        GameSession.Meta.knightNumber = 9;
        Check("Platzhalter {knight} wird ersetzt", DialogueWindowScript.ReplacePlaceholders("You are the {knight} plume through that gate, the {knight}.") == "You are the ninth plume through that gate, the ninth."
            && DialogueWindowScript.ReplacePlaceholders("No placeholder here.") == "No placeholder here." && DialogueWindowScript.ReplacePlaceholders("") == "" && DialogueWindowScript.ReplacePlaceholders(null) == null);

        // Helm lines: first knight none, the others one per way out, all inside the tone guide.
        Check("Erster Ritter: keine Helm-Zeile", RunIntro.HelmLine(1, "burn") == "");
        foreach (var outcome in new[] { "office", "fenn", "burn", "" }) {
            string line = RunIntro.HelmLine(2, outcome).Replace("{knight}", "twentieth");
            Check("Helm-Zeile '" + outcome + "': 7 bis 15 Wörter, mit {knight}", Words(line) >= 7 && Words(line) <= 15 && RunIntro.HelmLine(2, outcome).Contains("{knight}"), Words(line) + ": " + line);
        }

        // Real runs: the first knight makes a choice, a restart brings the next one; the letter says so.
        var expect = new[] {
            new { outcome = "fenn", knight = 2, line = "Item: the second plume. The last one misplaced a ledger. Do not." },
            new { outcome = "office", knight = 3, line = "Item: the third plume. The last one returned our ledger. Do likewise." },
            new { outcome = "burn", knight = 4, line = "Item: the fourth plume. The last one burned our ledger. Do not." },
            new { outcome = "", knight = 5, line = "Item: the fifth plume. The last one left the ledger unsettled." },
        };
        GameSession.Meta.knightNumber = 1;
        GameSession.Meta.lastLedger = "";
        foreach (var step in expect) {
            GameSession.Run.ledgerOutcome = step.outcome;
            yield return RestartRun();
            Check("Restart: Ritter " + step.knight + ", Wahl des Vorgängers '" + step.outcome + "' in Meta", GameSession.Meta.knightNumber == step.knight && GameSession.Meta.lastLedger == step.outcome,
                GameSession.Meta.knightNumber + " / '" + GameSession.Meta.lastLedger + "'");
            yield return ShowIntro();
            Check("Brief offen, erste Seite ohne Helm-Zeile", DialogueOpen && DialogueBody.StartsWith("Item: one pledged knight") && !DialogueBody.Contains("plume"), DialogueBody);
            yield return Press(Key.Digit1);
            string body = DialogueBody;
            Check("Zweite Seite zeigt die Zeile zum Vorgänger (" + step.outcome + "), Platzhalter ersetzt", body.Contains(step.line) && !body.Contains("{knight}"), body.Replace("\n", " // "));
            Check("Reihenfolge: Posten, Helm-Zeile, Schlusszeile", body.IndexOf("Every soul returned") < body.IndexOf(step.line) && body.EndsWith("Every name counted. Every soul at rest."), body.Replace("\n", " // "));
            Check("Jede Zeile der zweiten Seite 7 bis 15 Wörter", body.Split('\n').All(l => Words(l) >= 7 && Words(l) <= 15), string.Join(" | ", body.Split('\n').Select(l => Words(l).ToString())));
            Check("Asset bleibt unverändert (Kopie, nicht das Original)", !IntroLetterAsset.nodes[1].text.Contains("plume"));
            yield return Press(Key.E);
            Check("Brief zu", !DialogueOpen);
        }
    }
}
#endif
