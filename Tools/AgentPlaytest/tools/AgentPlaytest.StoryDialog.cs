#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

using Scripts;

using UnityEditor;

using UnityEngine;
using UnityEngine.InputSystem;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Tarnwick und erste Story", wave A track D (steps 2-4: TX0, QS1). Owned by that track only.
// Both run on every scene that has the player and the grid (Level1 default run, or AGENT_ONLY=TX0,QS1 with Run).
// Scenario names avoid the filters of the other runs (upper case "OW", "SC", "ST", "DG", "MB").
public partial class AgentPlaytest {
    private void AddStoryDialogSteps(Dictionary<string, Func<IEnumerator>> d) {
        d["TX0 Textcheck"] = TX0Text;
        d["QS1 Oswin mit zwei Auftraegen"] = QS1Oswin;
        d["QS1 Nach der Wahl"] = QS1AfterChoice;
        d["QS1 Ohne Auftrag und Handel"] = QS1TalkAndTrade;
        d["QS1 Fenn und Verbrennen"] = QS1FennAndBurn;
    }

    // ---- TX0: texts follow WRITING.md ----
    private static readonly HashSet<string> LegacyDialogues = new HashSet<string> { "ParcelDelivery", "RingQuest", "RingQuestOpenWorld" };
    private static readonly string[] MyDialogues = { "SeamQuest", "LedgerFenn", "Wenna", "Bram", "Tamsin" };
    private static readonly string[] TrackLDialogues = { "IntroLetter", "LedgerBurn" };
    private const int MinWords = 6, MaxWords = 16;

    private static List<string> ReadForbiddenWords() {
        string path = Path.Combine(Application.dataPath, "..", "WRITING.md");
        var words = new List<string>();
        if (!File.Exists(path)) return words;
        bool inside = false;
        foreach (string raw in File.ReadAllLines(path)) {
            string line = raw.Trim();
            if (!inside) {
                inside = line.StartsWith("```forbidden");
            } else if (line.StartsWith("```")) {
                break;
            } else {
                words.AddRange(line.Split(',').Select(w => w.Trim().ToLowerInvariant()).Where(w => w != ""));
            }
        }
        return words;
    }

    private static int WordCount(string line) {
        return Regex.Matches(line, @"\S+").Count;
    }

    private static IEnumerable<string> TextLines(string text) {
        return (text ?? "").Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l != "");
    }

    private static string ForbiddenIn(string text, List<string> forbidden) {
        foreach (string word in forbidden) {
            if (Regex.IsMatch(text ?? "", @"\b" + Regex.Escape(word) + @"\b", RegexOptions.IgnoreCase)) return word;
        }
        return null;
    }

    private IEnumerator TX0Text() {
        yield return null;
        var forbidden = ReadForbiddenWords();
        Check("WRITING.md liegt im Repo und hat eine Verbotsliste", forbidden.Count >= 5 && forbidden.Contains("evil") && forbidden.Contains("darkness"), forbidden.Count + " Woerter");

        var assets = AssetDatabase.FindAssets("t:DialogueObject", new[] { "Assets/Dialogues" })
            .Select(g => AssetDatabase.LoadAssetAtPath<DialogueObject>(AssetDatabase.GUIDToAssetPath(g))).Where(o => o != null).OrderBy(o => o.name).ToList();
        Debug.Log("[PLAYTEST] TX0 Dialoge: " + string.Join(", ", assets.Select(a => a.name)));
        foreach (string mine in MyDialogues) Check("Dialog " + mine + " vorhanden", assets.Any(a => a.name == mine));
        foreach (string theirs in TrackLDialogues) {
            if (!assets.Any(a => a.name == theirs)) Debug.Log("[PLAYTEST] INFO Dialog " + theirs + " (Track L) noch nicht vorhanden");
        }

        int lines = 0;
        foreach (var dialogue in assets) {
            bool legacy = LegacyDialogues.Contains(dialogue.name);
            var problems = new List<string>();
            var names = new HashSet<string>();
            int dialogueLines = 0;
            foreach (var node in dialogue.nodes) {
                if (string.IsNullOrEmpty(node.name) || !names.Add(node.name)) problems.Add("Knotenname leer oder doppelt: '" + node.name + "'");
                foreach (string line in TextLines(node.text)) {
                    dialogueLines++;
                    int n = WordCount(line);
                    if (n < MinWords || n > MaxWords) problems.Add(node.name + ": " + n + " Woerter: \"" + line + "\"");
                    foreach (Match m in Regex.Matches(line, @"\{(\w+)\}")) {
                        if (m.Groups[1].Value != "knight") problems.Add(node.name + ": unbekannter Platzhalter " + m.Value);
                    }
                    if (Regex.IsMatch(line, @"[{}]") && !Regex.IsMatch(line, @"\{knight\}")) problems.Add(node.name + ": lose Klammer");
                }
                if (!TextLines(node.text).Any()) problems.Add(node.name + ": Text leer");
                string bad = ForbiddenIn(node.text, forbidden);
                if (bad != null) problems.Add(node.name + ": verbotenes Wort '" + bad + "'");
                foreach (var answer in node.answers) {
                    if (string.IsNullOrWhiteSpace(answer.text)) problems.Add(node.name + ": Antwort ohne Text");
                    else if (WordCount(answer.text) > 8) problems.Add(node.name + ": Antwort zu lang \"" + answer.text + "\"");
                    string badAnswer = ForbiddenIn(answer.text, forbidden);
                    if (badAnswer != null) problems.Add(node.name + ": verbotenes Wort '" + badAnswer + "' in Antwort");
                    if (!string.IsNullOrEmpty(answer.next) && dialogue.FindNode(answer.next) == null) problems.Add(node.name + ": Knoten '" + answer.next + "' fehlt");
                    bool resolves = answer.action == DialogueAction.ResolveOutcome;
                    if (resolves != !string.IsNullOrEmpty(answer.outcome)) problems.Add(node.name + ": ResolveOutcome und outcome passen nicht zusammen (" + answer.text + ")");
                    if (!string.IsNullOrEmpty(answer.outcome) && answer.outcome != "office" && answer.outcome != "fenn" && answer.outcome != "burn") problems.Add(node.name + ": unbekannter outcome '" + answer.outcome + "'");
                    if (answer.standing != 0 && !resolves) problems.Add(node.name + ": standing ohne ResolveOutcome");
                }
            }
            lines += dialogueLines;
            if (legacy) {
                // Today's dialogues stay as they are: only reported.
                foreach (string p in problems) Debug.Log("[PLAYTEST] INFO " + dialogue.name + " (heutiger Dialog, unveraendert): " + p);
                Debug.Log("[PLAYTEST] INFO " + dialogue.name + ": " + dialogue.nodes.Length + " Knoten, " + dialogueLines + " Zeilen, " + problems.Count + " Hinweise");
            } else {
                Check("Text " + dialogue.name + " (" + dialogue.nodes.Length + " Knoten, " + dialogueLines + " Zeilen) nach WRITING.md", problems.Count == 0, string.Join(" | ", problems.Take(4)));
            }
        }
        Check("Textcheck hat Zeilen gelesen", lines > 20, lines + " Zeilen");

        // Epilogue and burn line come from code, same rules.
        foreach (string outcome in new[] { "office", "fenn", "burn" }) {
            string line = StoryOutcome.EpilogueLine(outcome);
            int n = WordCount(line);
            Check("Epilog '" + outcome + "': " + n + " Woerter, nichts Verbotenes", n >= MinWords && n <= MaxWords && ForbiddenIn(line, forbidden) == null, line);
        }
        int burnWords = WordCount(StoryOutcome.BurnLogLine);
        Check("Brenn-Logzeile: " + burnWords + " Woerter", burnWords >= MinWords && burnWords <= MaxWords && ForbiddenIn(StoryOutcome.BurnLogLine, forbidden) == null);
        // Wake line and tip of the game (plan Faehigkeiten step 8, AB5): log lines from code, one line each, same rules.
        foreach (string wakeText in new[] { GameController.WakeLine, GameController.WakeHintLine }) {
            int wakeWords = WordCount(wakeText);
            Check("Wach-Logzeile '" + wakeText + "': " + wakeWords + " Woerter, eine Zeile, nichts Verbotenes",
                wakeWords >= MinWords && wakeWords <= MaxWords && !wakeText.Contains("\n") && ForbiddenIn(wakeText, forbidden) == null);
        }
        Check("Unbekannter Ausgang: keine Epilogzeile", StoryOutcome.EpilogueLine("") == "" && StoryOutcome.EpilogueLine("x") == "");

        // The values of the choice as agreed in the plan.
        var seam = assets.FirstOrDefault(a => a.name == "SeamQuest");
        var fenn = assets.FirstOrDefault(a => a.name == "LedgerFenn");
        var wenna = assets.FirstOrDefault(a => a.name == "Wenna");
        var tamsin = assets.FirstOrDefault(a => a.name == "Tamsin");
        var office = seam == null ? null : seam.FindNode("completed").answers.FirstOrDefault(a => a.outcome == "office");
        Check("SeamQuest: Wahl 'office' mit +2, AcceptQuest im Angebot", office != null && office.standing == 2 && office.action == DialogueAction.ResolveOutcome
            && seam.FindNode("offer").answers.Any(a => a.action == DialogueAction.AcceptQuest));
        Check("SeamQuest: Pflichtknoten und after_office/after_fenn/after_burn", seam != null && new Quest { kind = QuestKind.Fetch }.RequiredNodes().All(n => seam.FindNode(n) != null)
            && seam.FindNode("after_office") != null && seam.FindNode("after_fenn") != null && seam.FindNode("after_burn") != null);
        var toFenn = fenn == null ? null : fenn.FindNode("ledger").answers.FirstOrDefault(a => a.outcome == "fenn");
        Check("LedgerFenn: Knoten 'ledger', Wahl 'fenn' mit -1", toFenn != null && toFenn.standing == -1 && toFenn.action == DialogueAction.ResolveOutcome);
        Check("Wenna: Antwort OpenTrade im Knoten 'talk'", wenna != null && wenna.FindNode("talk") != null && wenna.FindNode("talk").answers.Any(a => a.action == DialogueAction.OpenTrade));
        Check("Tamsin: Platzhalter {knight} im Knoten 'talk'", tamsin != null && tamsin.FindNode("talk") != null && tamsin.FindNode("talk").text.Contains("{knight}"));
        Check("Bram: Knoten 'talk'", assets.Any(a => a.name == "Bram" && a.FindNode("talk") != null));
        Check("Heutige Dialoge unveraendert ohne outcome/standing", assets.Where(a => LegacyDialogues.Contains(a.name)).SelectMany(a => a.nodes).SelectMany(n => n.answers).All(a => string.IsNullOrEmpty(a.outcome) && a.standing == 0));
        TX0Abilities(forbidden);
    }

    // Ability texts (WRITING.md section 8): description 7 to 15 words, forbidden words, name and icon set, the tree validates.
    private const int AbilityMinWords = 7, AbilityMaxWords = 15;

    private void TX0Abilities(List<string> forbidden) {
        Check("Ordner Assets/Abilities vorhanden", AssetDatabase.IsValidFolder("Assets/Abilities"));
        if (!AssetDatabase.IsValidFolder("Assets/Abilities")) return;
        var abilities = AssetDatabase.FindAssets("t:AbilityDefinition", new[] { "Assets/Abilities" })
            .Select(g => AssetDatabase.LoadAssetAtPath<AbilityDefinition>(AssetDatabase.GUIDToAssetPath(g))).Where(o => o != null).OrderBy(o => o.name).ToList();
        Debug.Log("[PLAYTEST] TX0 Faehigkeiten: " + string.Join(", ", abilities.Select(a => a.name)));
        Check("Mindestens acht Faehigkeiten unter Assets/Abilities", abilities.Count >= 8, abilities.Count + " Assets");
        var ids = new HashSet<string>();
        foreach (var ability in abilities) {
            var problems = new List<string>();
            if (string.IsNullOrWhiteSpace(ability.displayName)) problems.Add("displayName leer");
            if (string.IsNullOrWhiteSpace(ability.id)) problems.Add("id leer");
            else if (!ids.Add(ability.id)) problems.Add("id doppelt: " + ability.id);
            if (ability.icon == null) problems.Add("Icon fehlt");
            int n = WordCount(ability.description);
            if (n < AbilityMinWords || n > AbilityMaxWords) problems.Add(n + " Woerter in description (erlaubt " + AbilityMinWords + " bis " + AbilityMaxWords + ")");
            string bad = ForbiddenIn(ability.description, forbidden) ?? ForbiddenIn(ability.displayName, forbidden);
            if (bad != null) problems.Add("verbotenes Wort '" + bad + "'");
            if (Regex.IsMatch(ability.description ?? "", @"[{}]")) problems.Add("Klammer in description");
            Check("Faehigkeit " + ability.name + " (" + n + " Woerter) nach WRITING.md, Name, Icon", problems.Count == 0, string.Join(" | ", problems));
        }
        var tree = AssetDatabase.LoadAssetAtPath<SkillTreeDefinition>("Assets/Abilities/SkillTree.asset");
        Check("SkillTree.asset vorhanden", tree != null);
        if (tree == null) return;
        var treeProblems = new List<string>();
        bool valid = tree.Validate(treeProblems);
        Check("SkillTree.Validate ohne Befund (Voraussetzungen, Kreise, Zellen)", valid, string.Join(" | ", treeProblems));
        Check("Jede Faehigkeit steht im Baum", abilities.All(a => tree.FindNode(a) != null), string.Join(", ", abilities.Where(a => tree.FindNode(a) == null).Select(a => a.name)));
    }

    // ---- QS1: several quests per villager, conversation without quest, the choice ----
    private DialogueObject Dlg(string name) {
        return Asset<DialogueObject>("Assets/Dialogues/" + name + ".asset");
    }

    private QuestItemObject MakeItem(string itemName) {
        var item = ScriptableObject.CreateInstance<QuestItemObject>();
        item.name = itemName;
        return item;
    }

    // A villager next to the player, built at run time: the scenes get theirs in step 9.
    private IEnumerator MakeNpc(string npcName, Action<NpcController> setup) {
        var from = P.GetXY();
        Vector2Int? spot = null;
        foreach (var dir in new[] { Vector2Int.down, Vector2Int.up, Vector2Int.left, Vector2Int.right }) {
            var n = from + dir;
            if (GC.IsValidTile(n.x, n.y) && n.x < GC.GetMapBounds().xMax - 1 && GC.GetTileValue(n.x, n.y) == TileValue.Empty) { spot = n; break; }
        }
        Check("QS: freies Feld neben dem Spieler fuer " + npcName, spot.HasValue, from.ToString());
        var go = new GameObject("QS_" + npcName);
        var npc = go.AddComponent<NpcController>();
        SetF(npc, "gameController", GC);
        SetF(npc, "x", spot.Value.x);
        SetF(npc, "y", spot.Value.y);
        SetF(npc, "npcName", npcName);
        setup(npc);
        yield return Frames(2);
    }

    private void RemoveNpc(NpcController npc) {
        int x = (int)F(npc, "x"), y = (int)F(npc, "y");
        UnityEngine.Object.Destroy(npc.gameObject);
        GC.SetTile(x, y, TileValue.Empty);
    }

    private static Quest FetchQuest(string id, QuestItemObject item, string dialogue, int xp = 0, int marks = 0) {
        return new Quest { id = id, kind = QuestKind.Fetch, requestedItem = item, xpReward = xp, markReward = marks, dialogue = Asset<DialogueObject>("Assets/Dialogues/" + dialogue + ".asset") };
    }

    private IEnumerator Talk() {
        yield return Press(Key.E);
    }

    private int XpNow { get { return (int)F(P, "xp"); } }
    private int LevelNow { get { return (int)F(P, "level"); } }

    // Oswin: [seam, ring]. The ring is only offered once the seam is accepted; the ledger finishes the seam through the choice.
    private IEnumerator QS1Oswin() {
        yield return Frames(2);
        var ledger = MakeItem("Ledger");
        var ring = Asset<QuestItemObject>("Assets/Items/SilverRing.asset");
        Quest seam = null, ringQuest = null;
        yield return MakeNpc("Oswin Tallow", npc => {
            seam = FetchQuest("seam", ledger, "SeamQuest", 50, 30);
            ringQuest = FetchQuest("qs_ring", ring, "RingQuestOpenWorld", 20, 5);
            SetF(npc, "quest", seam);
            SetF(npc, "moreQuests", new List<Quest> { ringQuest });
        });
        int standing0 = GameSession.Run.officeStanding;
        int level0 = LevelNow, xp0 = XpNow;

        yield return Talk();
        Check("Oswin: das Fenster oeffnet mit seinem Namen", DialogueOpen && DialogueSpeaker == "Oswin Tallow", DialogueSpeaker);
        Check("Oswin: zuerst das Angebot von seam", DialogueBody.Contains("Another plume") && DialogueBody.Contains("Lifting"), DialogueBody);
        Check("Oswin: zwei Antworten", AnswerButtons.Count == 2, AnswerButtons.Count.ToString());
        yield return Press(Key.Digit2);
        yield return Press(Key.E);
        Check("Nicht angenommen: seam bleibt Open", seam.state == QuestState.Open && ringQuest.state == QuestState.Open, seam.state + "/" + ringQuest.state);
        yield return Talk();
        Check("Nach 'Not yet': seam wird wieder angeboten, nicht ring", DialogueBody.Contains("Another plume"), DialogueBody);
        yield return Press(Key.Digit1);
        Check("Annahme: seam Accepted, im Log, in der Session", seam.state == QuestState.Accepted && LogText.Contains("Quest accepted from Oswin Tallow.")
            && GameSession.Run.TryGetQuestState("seam", out var saved) && saved == QuestState.Accepted, seam.state.ToString());
        yield return Press(Key.E);

        yield return Talk();
        Check("Nach der Annahme von seam: ring wird angeboten", DialogueBody.Contains("silver ring") && ringQuest.state == QuestState.Open, DialogueBody);
        yield return Press(Key.Digit2);
        yield return Press(Key.E);
        Check("ring abgelehnt: Open, seam weiter Accepted", ringQuest.state == QuestState.Open && seam.state == QuestState.Accepted);

        // The ring is a plain Fetch quest: accepted, then finished with the ring in the pack, with its marks.
        yield return Talk();
        yield return AcceptOfferAnswer();
        Check("ring angenommen", ringQuest.state == QuestState.Accepted, ringQuest.state.ToString());
        yield return Talk();
        Check("Beide angenommen, nichts im Pack: Erinnerung des ersten angenommenen Auftrags (seam)", DialogueBody.Contains("stairs are at the back"), DialogueBody);
        yield return Press(Key.E);
        Check("Pack nimmt den Ring", Pack.TryAdd(ring));
        yield return Talk();
        Check("Ring im Pack: ring wird abgeschlossen (completed)", DialogueBody.Contains("My ring!"), DialogueBody);
        Check("ring: Done, Auftragslog, 5 Mark im Lauf, Ring weg", ringQuest.state == QuestState.Done && LogText.Contains("Quest completed for Oswin Tallow.")
            && GameSession.Run.marks == 5 && Pack.Find(ring) == null && LogText.Contains("You receive 5 marks from Oswin Tallow."), "marks=" + GameSession.Run.marks);
        yield return Press(Key.E);

        // The ledger: the 'completed' node is a question, nothing is paid until the answer.
        Check("Ledger kommt in den Pack", Pack.TryAdd(ledger));
        yield return Talk();
        Check("Oswin: mit Ledger kommt die Frage (completed)", DialogueBody.Contains("Office ledger") && AnswerButtons.Count == 2, DialogueBody);
        Check("Frage allein zahlt nichts und beendet nichts", seam.state == QuestState.Accepted && GameSession.Run.marks == 5 && Pack.Find(ledger) != null && GameSession.Run.ledgerOutcome == "");
        yield return Press(Key.Digit2);
        Check("'I will keep it for now' schliesst, alles unveraendert", !DialogueOpen && seam.state == QuestState.Accepted && Pack.Find(ledger) != null
            && GameSession.Run.officeStanding == standing0 && GameSession.Run.ledgerOutcome == "");

        yield return Talk();
        yield return Press(Key.Digit1);
        var run = GameSession.Run;
        Check("Wahl 'office': Ansehen +2, Ausgang gesetzt, Ledger-Merker", run.officeStanding == standing0 + 2 && run.ledgerOutcome == "office" && run.ledgerDropped, StoryValues());
        Check("Wahl 'office': Ledger aus dem Pack", Pack.Find(ledger) == null);
        Check("Wahl 'office': seam Done im Bewohner und in der Session", seam.state == QuestState.Done && run.TryGetQuestState("seam", out var done) && done == QuestState.Done);
        Check("Wahl 'office': Lohn 30 Mark (zu den 5 vom Ring), 50 XP, Logzeilen", run.marks == 35 && LogText.Contains("You receive 30 marks from Oswin Tallow.")
            && (LevelNow > level0 || XpNow == xp0 + 50 + 20) && LogText.Contains("Item: one ledger, returned. Tarnwick remains counted."), "marks=" + run.marks + " xp=" + XpNow + " level=" + LevelNow);
        Check("Wahl 'office': das Gespraech geht weiter mit after_office", DialogueOpen && DialogueBody.Contains("The Office will thank you"), DialogueBody);
        yield return Press(Key.E);
        Check("Fenster zu", !DialogueOpen);

        yield return Talk();
        Check("Danach: after_office, nicht das 'after' des Rings", DialogueBody.Contains("The Office will thank you"), DialogueBody);
        yield return Press(Key.E);
        Check("Die Wahl zahlt nur einmal", run.marks == 35 && run.officeStanding == standing0 + 2, StoryValues());
    }

    private IEnumerator AcceptOfferAnswer() {
        yield return Press(Key.Digit1);
        yield return Press(Key.E);
    }

    // after_<outcome> for every outcome, 'after' without a choice.
    private IEnumerator QS1AfterChoice() {
        yield return Frames(2);
        var ledger = MakeItem("Ledger");
        Quest seam = null;
        NpcController oswin = null;
        yield return MakeNpc("Oswin Tallow", npc => {
            oswin = npc;
            seam = FetchQuest("seam", ledger, "SeamQuest");
            SetF(npc, "quest", seam);
        });
        var expect = new Dictionary<string, string> {
            { "", "Whatever you chose down there" }, { "office", "The Office will thank you" }, { "fenn", "Fenn has it" }, { "burn", "You burned it" } };
        foreach (var pair in expect) {
            GameSession.Run.ledgerOutcome = pair.Key;
            seam.state = QuestState.Done;
            yield return Talk();
            Check("Auftrag Done, Wahl '" + pair.Key + "': " + pair.Value, DialogueOpen && DialogueBody.Contains(pair.Value), DialogueBody);
            yield return Press(Key.E);
        }
        // Two finished quests, the ring first: the one with an after_<outcome> node speaks, not the 'after' of the ring.
        var ringQuest = FetchQuest("qs_ring2", null, "RingQuestOpenWorld");
        ringQuest.state = QuestState.Done;
        SetF(oswin, "quest", ringQuest);
        SetF(oswin, "moreQuests", new List<Quest> { seam });
        GameSession.Run.ledgerOutcome = "fenn";
        seam.state = QuestState.Done;
        yield return Talk();
        Check("Zwei Auftraege Done: after_fenn gewinnt gegen 'after' des Rings", DialogueBody.Contains("Fenn has it"), DialogueBody);
        yield return Press(Key.E);
        // The ring quest alone, done, without any after_ node: its own 'after'.
        SetF(oswin, "moreQuests", new List<Quest>());
        GameSession.Run.ledgerOutcome = "burn";
        yield return Talk();
        Check("Auftrag ohne after_burn: sein 'after'", DialogueBody.Contains("Thank you again for the ring"), DialogueBody);
        yield return Press(Key.E);
        RemoveNpc(oswin);
    }

    // A villager without a quest speaks the node 'talk'; a trade answer without a window or stock gives a log line, no error.
    private IEnumerator QS1TalkAndTrade() {
        yield return Frames(2);
        NpcController bram = null, wenna = null;
        yield return MakeNpc("Bram Coldwell", npc => { bram = npc; SetF(npc, "talkDialogue", Dlg("Bram")); });
        yield return Talk();
        Check("Bram ohne Auftrag: Knoten talk", DialogueOpen && DialogueSpeaker == "Bram Coldwell" && DialogueBody.Contains("The forge went cold"), DialogueBody);
        Check("Bram: nur 'Leave', kein Auftrag angeboten", AnswerButtons.Count == 1);
        yield return Press(Key.E);
        Check("Fenster zu", !DialogueOpen);
        RemoveNpc(bram);

        // Without any dialogue: silence.
        NpcController mute = null;
        yield return MakeNpc("Mute", npc => { mute = npc; });
        yield return Press(Key.E);
        Check("Bewohner ganz ohne Dialog: nichts oeffnet sich", !DialogueOpen);
        RemoveNpc(mute);

        var tamsinNode = Dlg("Tamsin").FindNode("talk");
        Check("Tamsin: Platzhalter {knight} steht noch im Text (ersetzt ihn Track L im Fenster)", tamsinNode.text.Contains("{knight}"));

        yield return MakeNpc("Wenna Rook", npc => {
            wenna = npc;
            SetF(npc, "talkDialogue", Dlg("Wenna"));
            SetF(npc, "merchantId", "wenna");
        });
        bool windowExists = FindAnyObjectByType<TradeWindowScript>(FindObjectsInactive.Include) != null;
        yield return Talk();
        Check("Wenna: Knoten talk mit Handelsantwort", DialogueOpen && DialogueBody.Contains("Root and spirit") && AnswerButtons.Count == 2, DialogueBody);
        yield return Press(Key.Digit1);
        Check("Handelsantwort ohne Vorrat: Logzeile statt Fehler, Fenster zu", !DialogueOpen && LogText.Contains("Wenna Rook has nothing to sell right now."), LogText.Substring(Math.Max(0, LogText.Length - 80)));
        Debug.Log("[PLAYTEST] INFO Handelsfenster in der Szene: " + windowExists + " (Aufruf von TradeWindowScript.Open mit Vorrat hier nicht geprueft, Track T)");
        // Leave: nothing happens.
        yield return Talk();
        yield return Press(Key.Digit2);
        Check("Wenna 'Leave': Fenster zu, nichts verkauft", !DialogueOpen && GameSession.Run.stock.Count == 0);
        RemoveNpc(wenna);
    }

    // Fenn asks while the ledger is in the pack; burning needs no villager at all.
    private IEnumerator QS1FennAndBurn() {
        yield return Frames(2);
        var ledger = MakeItem("Ledger");
        NpcController fenn = null;
        yield return MakeNpc("Fenn", npc => { fenn = npc; SetF(npc, "ledgerDialogue", Dlg("LedgerFenn")); });
        yield return Press(Key.E);
        Check("Fenn ohne Ledger und ohne Auftrag: nichts", !DialogueOpen);

        Pack.TryAdd(ledger);
        yield return Talk();
        Check("Fenn mit Ledger: Knoten ledger", DialogueOpen && DialogueBody.Contains("That book has the whole Seam"), DialogueBody);
        yield return Press(Key.Digit2);
        Check("'No': Fenster zu, Ledger bleibt, nichts gewaehlt", !DialogueOpen && Pack.Find(ledger) != null && GameSession.Run.ledgerOutcome == "" && GameSession.Run.officeStanding == 0, StoryValues());
        yield return Talk();
        yield return Press(Key.Digit1);
        var run = GameSession.Run;
        Check("Fenn nimmt es: Ansehen -1, Ausgang fenn, seam Done in der Session, Ledger weg",
            run.officeStanding == -1 && run.ledgerOutcome == "fenn" && run.ledgerDropped && Pack.Find(ledger) == null
            && run.TryGetQuestState("seam", out var s) && s == QuestState.Done, StoryValues());
        Check("Fenn nimmt es: Epilogzeile im Log, kein Lohn", LogText.Contains("Forty names get lead they never paid for.") && run.marks == 0 && !DialogueOpen);
        Pack.TryAdd(ledger);
        yield return Talk();
        Check("Nach der Wahl fragt Fenn nicht noch einmal", !DialogueOpen);
        RemoveNpc(fenn);

        // Burning in the dungeon: no villager in the scene at all.
        GameSession.Reset();
        foreach (var npc in FindObjectsByType<NpcController>()) UnityEngine.Object.Destroy(npc.gameObject);
        yield return Frames(2);
        Check("Keine Bewohner in der Szene", FindObjectsByType<NpcController>().Length == 0);
        Check("Ledger im Pack (neuer Lauf)", Pack.Find(ledger) != null || Pack.TryAdd(ledger));
        StoryOutcome.Resolve(GC, "burn", -3);
        run = GameSession.Run;
        Check("Verbrennen ohne Bewohner: Ansehen -3, Ausgang burn, Ledger weg, seam Done", run.officeStanding == -3 && run.ledgerOutcome == "burn"
            && Pack.Find(ledger) == null && run.TryGetQuestState("seam", out var d) && d == QuestState.Done, StoryValues());
        Check("Verbrennen: Epilogzeile im Log", LogText.Contains("The Seam lies still at last."));
        // Within one run the standing just adds up.
        StoryOutcome.Resolve(GC, "office", 2);
        Check("Zweiter Aufruf addiert und ueberschreibt den Ausgang", GameSession.Run.officeStanding == -1 && GameSession.Run.ledgerOutcome == "office", StoryValues());
    }
}
#endif
