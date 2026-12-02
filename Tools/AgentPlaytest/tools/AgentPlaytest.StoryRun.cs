#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using Scripts;

using UnityEngine;
using UnityEngine.InputSystem;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Tarnwick und erste Story", step 9: ST2, a whole run per choice in OpenWorld (letter to epilogue),
// Wenna's shop and Tamsin's count. Registered in AddStorySteps (AgentPlaytest.Story.cs).
public partial class AgentPlaytest {
    // The new villagers of the village (map notes W, M, K; tile index = text column + 1).
    private static readonly Vector2Int OwWenna = new Vector2Int(19, 22);
    private static readonly Vector2Int OwBram = new Vector2Int(16, 28);
    private static readonly Vector2Int OwTamsin = new Vector2Int(20, 28);
    private static readonly Vector2Int OwNextToWenna = new Vector2Int(19, 23);
    private static readonly Vector2Int OwNextToBram = new Vector2Int(16, 27);
    private static readonly Vector2Int OwNextToTamsin = new Vector2Int(20, 27);

    // Own entry point: ST2 plays three long runs, so it has its own Unity run (the watchdog counts 300 s per run).
    public static void RunStory() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "ST2");
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(OpenWorldScene);
        UnityEditor.EditorApplication.isPlaying = true;
    }

    private void AddStoryRunSteps(Dictionary<string, Func<IEnumerator>> d) {
        d["ST2 Lauf: Wahl office"] = () => ST2Run("office", 2, "The Office will thank you.", "returned our ledger", "Item: one ledger, returned. Tarnwick remains counted. Its reeve is under review.");
        d["ST2 Lauf: Wahl fenn"] = () => ST2Run("fenn", -1, "Fenn has it. Good.", "misplaced a ledger", "Forty names get lead they never paid for. The Office counts one ledger missing.");
        d["ST2 Lauf: Wahl burn"] = () => ST2Run("burn", -3, "You burned it?", "burned our ledger", "The Seam lies still at last. Over Tarnwick, the Shroud thickens by a hand.");
        d["ST2 Handel bei Wenna"] = ST2Wenna;
        d["ST2 Tamsin zählt die Ritter"] = ST2Tamsin;
    }

    // A whole run per choice. The game's own mechanics run (letter, dialogues, stairs, the real fight, pick-up, choice, game over);
    // shortcuts only for the ring (put into the pack, the bat itself is OW3) and the other enemies of the dungeon (FightGuardian).
    private IEnumerator ST2Run(string outcome, int standing, string afterText, string helmPart, string epilogue) {
        string t = "ST2 " + outcome + ": ";
        string snapDir = Environment.GetEnvironmentVariable("AGENT_SNAP_DIR");
        // A new run with the letter switched on: the scene loads and RunIntro.Start shows the letter.
        RunIntro.ShowAtStart = true;
        yield return Reload();
        yield return Frames(3);
        Check(t + "Brief erscheint beim Laufstart", DialogueOpen && DialogueSpeaker == "The Office of Final Rest" && DialogueBody.StartsWith("Item: one pledged knight") && GameSession.Run.introShown, DialogueSpeaker + ": " + DialogueBody);
        yield return CloseIntro();
        Check(t + "Brief gelesen und zu", !DialogueOpen);

        // Oswin: the main quest first, then the ring.
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return Press(Key.E);
        Check(t + "Oswin bietet zuerst seam an", DialogueOpen && DialogueSpeaker == "Oswin Tallow" && DialogueBody.Contains("Another plume") && AnswerButtons.Count == 2, DialogueSpeaker + ": " + DialogueBody);
        yield return Press(Key.Digit1);
        yield return Press(Key.E);
        Check(t + "seam angenommen, ring noch nicht", SeamQuest.state == QuestState.Accepted && TheQuest.state == QuestState.Open && !DialogueOpen, SeamQuest.state + "/" + TheQuest.state);
        yield return AcceptOffer();
        Check(t + "ring danach angenommen", TheQuest.state == QuestState.Accepted, TheQuest.state.ToString());
        Pack.TryAdd(Ring); // the bat itself is OW3
        yield return Press(Key.E);
        Check(t + "ring abgegeben (Done), Schwert im Pack", TheQuest.state == QuestState.Done && !Has(Ring) && Has(Sword), TheQuest.state + " " + PackValues());
        yield return Press(Key.E);

        // Down the stairs, the real fight against the Tallyman, pick up the ledger.
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        Check(t + "In Dungeon1, der Wächter heißt The Tallyman", SceneName == "Dungeon1" && Guardian.GetEntityName() == "The Tallyman", SceneName);
        var ledger = LedgerAsset;
        yield return FightGuardian(Guardian, 2, 60, true);
        var spot = fightSpot;
        var items = GC.GetTile(spot.x, spot.y).getItemList();
        Check(t + "Tallyman tot, Klinge und Ledger liegen da", items.Contains(ledger) && items.Contains(Blade), string.Join(",", items.Select(i => i.name)));
        var d = spot - P.GetXY();
        yield return Press(d.x > 0 ? Key.D : d.x < 0 ? Key.A : d.y > 0 ? Key.S : Key.W);
        var element = Elements.FirstOrDefault(el => el.GetItem() == ledger);
        if (element == null) {
            Check(t + "Ledger in der Liste des Feldes", false);
            yield break;
        }
        element.PressedOnListElement();
        yield return Frames(3);
        Check(t + "Ledger im Pack, Beschreibung im Log", Has(ledger) && LogText.Contains(LedgerDescription), PackValues());
        Check(t + "Noch keine Wahl, Ansehen 0", GameSession.Run.ledgerOutcome == "" && GameSession.Run.officeStanding == 0);

        // The choice.
        int marks, xp;
        string choiceLog; // the log lives in the scene: read it right after the answer, before any stairs
        if (outcome == "burn") {
            P.UseItem(Pack.Find(ledger));
            yield return Frames(3);
            Check(t + "Benutzen fragt nach (LedgerBurn)", DialogueOpen && DialogueSpeaker == "The Ledger" && AnswerButtons.Count == 2, DialogueSpeaker + ": " + DialogueBody);
            marks = GameSession.Run.marks;
            xp = XpNow;
            yield return Press(Key.Digit1);
            choiceLog = LogText;
            Check(t + "Brennzeile im Log", choiceLog.Contains(StoryOutcome.BurnLogLine), choiceLog.Replace("\n", " / "));
            TeleportPlayerWithCamera(DgStart);
            yield return Press(Key.W);
            yield return WaitForScene("OpenWorld");
        } else {
            TeleportPlayerWithCamera(DgStart);
            yield return Press(Key.W);
            yield return WaitForScene("OpenWorld");
            Check(t + "Zurück in OpenWorld mit dem Ledger", SceneName == "OpenWorld" && Has(ledger) && SeamQuest.state == QuestState.Accepted, SceneName + " " + SeamQuest.state);
            SetF(P, "xp", 0);
            SetF(P, "xpToNextLevel", 400);
            marks = GameSession.Run.marks;
            xp = XpNow;
            if (outcome == "office") {
                TeleportPlayerWithCamera(OwNextToVillager);
                yield return Press(Key.E);
                Check(t + "Oswin fragt: Ledger, zwei Antworten, noch kein Lohn", DialogueBody.Contains("Office ledger") && AnswerButtons.Count == 2 && GameSession.Run.marks == marks && XpNow == xp, DialogueBody);
            } else {
                TeleportPlayerWithCamera(OwNextToTraveler);
                yield return Press(Key.E);
                Check(t + "Fenn fragt nach dem Ledger, zwei Antworten", DialogueSpeaker == "Fenn" && DialogueBody.Contains("That book has the whole Seam") && AnswerButtons.Count == 2, DialogueSpeaker + ": " + DialogueBody);
            }
            yield return Press(Key.Digit1);
            choiceLog = LogText;
        }

        // The result of the choice.
        var run = GameSession.Run;
        Check(t + "Wahl gesetzt: " + outcome, run.ledgerOutcome == outcome && run.ledgerDropped, StoryValues());
        Check(t + "Ansehen genau " + standing, run.officeStanding == standing, run.officeStanding.ToString());
        Check(t + "Auftrag seam Done (Szene und Lauf), Ledger weg", SeamQuest.state == QuestState.Done && run.TryGetQuestState("seam", out var seamState) && seamState == QuestState.Done && !Has(ledger), SeamQuest.state + " " + PackValues());
        Check(t + "Epilog-Zeile im Log", choiceLog.Contains(epilogue), choiceLog.Replace("\n", " / "));
        if (outcome == "office") {
            Check(t + "Lohn: 30 Mark und 50 XP, Zeile im Log", run.marks == marks + 30 && XpNow == xp + 50 && choiceLog.Contains("You receive 30 marks from Oswin Tallow."), "marks " + marks + " -> " + run.marks + ", xp " + xp + " -> " + XpNow);
            Check(t + "Dialog zeigt gleich after_office", DialogueOpen && DialogueBody.Contains(afterText), DialogueBody);
            yield return Press(Key.E);
        } else {
            Check(t + "Kein Lohn", run.marks == marks && XpNow == xp, "marks " + marks + " -> " + run.marks + ", xp " + xp + " -> " + XpNow);
            Check(t + "Kein Dialog mehr offen", !DialogueOpen);
        }
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return Press(Key.E);
        Check(t + "Oswins after-Knoten passt zur Wahl", DialogueOpen && DialogueSpeaker == "Oswin Tallow" && DialogueBody.Contains(afterText), DialogueSpeaker + ": " + DialogueBody);
        yield return Press(Key.E);
        Check(t + "Wahl und Ansehen sind noch da", GameSession.Run == run && run.ledgerOutcome == outcome && run.officeStanding == standing);

        // Game Over: the epilogue line follows the message; the next knight's letter remembers the choice.
        var window = FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include);
        P.AdjustHealth(-999);
        yield return Frames(2);
        var text = (TMPro.TextMeshProUGUI)F(window, "messageText");
        Check(t + "Game Over zeigt die Epilog-Zeile", GC.IsGameOver() && text.text.Contains(epilogue), text.text.Replace("\n", " // "));
        if (!string.IsNullOrEmpty(snapDir) && outcome == "office") Snap("story_gameover_" + outcome + ".png");
        yield return RestartRun();
        Check(t + "Restart: neuer Lauf, Wahl in Meta", GameSession.Run != run && GameSession.Run.ledgerOutcome == "" && GameSession.Meta.lastLedger == outcome, "last='" + GameSession.Meta.lastLedger + "'");
        yield return Frames(3);
        Check(t + "Restart: der Brief kommt wieder", DialogueOpen && DialogueBody.StartsWith("Item: one pledged knight"), DialogueBody);
        yield return Press(Key.Digit1);
        Check(t + "Brief nennt die Wahl des Vorgängers", DialogueBody.Contains(helmPart) && !DialogueBody.Contains("{"), DialogueBody.Replace("\n", " // "));
        yield return Press(Key.E);
    }

    // Wenna: the shop opens from the dialogue, WASD does not move the player while it is open, a purchase, close, move again.
    private IEnumerator ST2Wenna() {
        yield return Frames(2);
        var potion = Potion;
        var stock = WennaStock;
        GameSession.Run.marks = 20;
        var at = OwNextToWenna;
        TeleportPlayerWithCamera(at);
        yield return Press(Key.E);
        Check("Wenna: Gespräch mit zwei Antworten", DialogueOpen && DialogueSpeaker == "Wenna Rook" && DialogueBody.Contains("Root and spirit") && AnswerButtons.Count == 2, DialogueSpeaker + ": " + DialogueBody);
        yield return Press(Key.Digit1);
        var win = FindAnyObjectByType<TradeWindowScript>(FindObjectsInactive.Include);
        Check("Genau ein Handelsfenster in der Szene, im Canvas", FindObjectsByType<TradeWindowScript>(FindObjectsInactive.Include).Length == 1 && win.transform.parent == GameObject.Find("Canvas").transform);
        Check("Handel öffnet aus dem Dialog: Fenster offen und sichtbar, Dialog zu", win.IsOpen && TradeGroup(win).alpha == 1f && TradeGroup(win).blocksRaycasts && !DialogueOpen, win.IsOpen + " " + TradeGroup(win).alpha);
        Check("Liste: Trank, 8 Mark, Vorrat 3", TradeRows(win).Contains("8 marks") && TradeRows(win).Contains("x3"), TradeRows(win));

        int round = GC.GetRoundNumber();
        foreach (var key in new[] { Key.D, Key.A, Key.W, Key.S, Key.Space }) yield return PressRaw(key);
        Check("WASD und Leertaste bewegen den Spieler nicht, keine Runde, Spieler nicht dran", P.GetXY() == at && GC.GetRoundNumber() == round && !GC.IsMyTurn(TurnOwner.Player), P.GetXY() + " Runde " + GC.GetRoundNumber());

        yield return PressRaw(Key.Digit1);
        Check("Kauf: Mark 12, Trank im Pack, Vorrat 2", GameSession.Run.marks == 12 && PackCount(potion) == 1 && stock.GetRemaining("wenna", stock.offers[0]) == 2 && GameSession.Run.GetSold("wenna", potion) == 1,
            "marks " + GameSession.Run.marks + " pack " + PackCount(potion));
        Check("Kauf: Fenster zeigt Mark 12", TradeText(win, "marksText") == "Marks: 12", TradeText(win, "marksText"));
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AGENT_SNAP_DIR"))) Snap("story_trade.png");

        yield return PressRaw(Key.Escape);
        Check("Escape schließt den Handel", !win.IsOpen && TradeGroup(win).alpha == 0f && !TradeGroup(win).blocksRaycasts);
        yield return Frames(3);
        Check("Danach ist der Spieler wieder dran", GC.IsMyTurn(TurnOwner.Player));
        yield return PressRaw(Key.A);
        Check("Danach läuft der Spieler", P.GetXY() == at + Vector2Int.left, P.GetXY().ToString());
    }

    // Tamsin counts the knights (the ordinal comes from the knight number of Meta); Bram talks, the village in one picture.
    private IEnumerator ST2Tamsin() {
        yield return Frames(2);
        GameSession.Meta.knightNumber = 9;
        TeleportPlayerWithCamera(OwNextToTamsin);
        yield return Press(Key.E);
        Check("Tamsin: Name und Ordnungszahl (ninth) aus Meta", DialogueOpen && DialogueSpeaker == "Tamsin Hale" && DialogueBody.Contains("You are the ninth plume through that gate."), DialogueSpeaker + ": " + DialogueBody);
        Check("Tamsin: kein Platzhalter im Fenster", !DialogueBody.Contains("{"));
        yield return Press(Key.E);
        Check("Tamsin: E schließt", !DialogueOpen);
        GameSession.Meta.knightNumber = 2;
        yield return Press(Key.E);
        Check("Tamsin: zweiter Ritter zählt second", DialogueOpen && DialogueBody.Contains("You are the second plume"), DialogueBody);
        yield return Press(Key.E);

        TeleportPlayerWithCamera(OwNextToBram);
        yield return Press(Key.E);
        Check("Bram: Name und Text", DialogueOpen && DialogueSpeaker == "Bram Coldwell" && DialogueBody.Contains("The forge went cold"), DialogueSpeaker + ": " + DialogueBody);
        yield return Press(Key.Digit1);
        Check("Bram: Fenster zu", !DialogueOpen);
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AGENT_SNAP_DIR"))) {
            TeleportPlayerWithCamera(OwStart);
            yield return Frames(2);
            Snap("story_village_play.png");
        }
    }
}
#endif
