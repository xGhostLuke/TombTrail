#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Scripts;

using UnityEditor;

using UnityEngine;
using UnityEngine.InputSystem;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Tarnwick und erste Story", step 1 (shared data fields): ST1 on OpenWorld, selected by RunSession.
// Later story steps add their own scenarios (ST2, ...) to AddStorySteps.
public partial class AgentPlaytest {
    private void AddStorySteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnOpenWorld) return;
        d["ST1 Story-Felder"] = ST1StoryFields;
        AddStoryRunSteps(d); // ST2 (AgentPlaytest.StoryRun.cs), own run: RunStory
    }

    // Every story value of the run and of Meta in one line, so a failed comparison shows what differs.
    private string StoryValues() {
        var r = GameSession.Run;
        return "standing=" + r.officeStanding + " marks=" + r.marks + " intro=" + r.introShown + " dropped=" + r.ledgerDropped
            + " outcome='" + r.ledgerOutcome + "' sold(w,potion)=" + r.GetSold("wenna", Potion) + " sold(w,sword)=" + r.GetSold("wenna", Sword)
            + " sold(b,potion)=" + r.GetSold("bram", Potion) + " records=" + r.stock.Count
            + " | knight=" + GameSession.Meta.knightNumber + " last='" + GameSession.Meta.lastLedger + "'";
    }

    private const string StoryFresh = "standing=0 marks=0 intro=False dropped=False outcome='' sold(w,potion)=0 sold(w,sword)=0 sold(b,potion)=0 records=0";

    // ---- ST1: shared fields survive Dungeon1 and come back to the start values after a restart ----
    private IEnumerator ST1StoryFields() {
        yield return Frames(2);

        // Defaults of the new fields: nothing changed for existing assets and scenes.
        string fresh = StoryValues();
        Check("Frischer Lauf: Story-Werte auf Anfang", fresh.StartsWith(StoryFresh + " | knight="), fresh);
        Check("Frischer Lauf: Meta ohne letzte Wahl", GameSession.Meta.lastLedger == "" && GameSession.Meta.knightNumber >= 1, fresh);
        var dummy = new DialogueAnswer();
        Check("DialogueAnswer: outcome leer, standing 0", string.IsNullOrEmpty(dummy.outcome) && dummy.standing == 0 && dummy.action == DialogueAction.None);
        // Only the dialogues that existed before the story (wave A adds dialogues with outcomes on purpose).
        var before = new HashSet<string> { "RingQuest", "RingQuestOpenWorld", "ParcelDelivery" };
        var answers = AssetDatabase.FindAssets("t:DialogueObject").Select(g => AssetDatabase.LoadAssetAtPath<DialogueObject>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(o => before.Contains(o.name)).SelectMany(o => o.nodes).SelectMany(n => n.answers).ToList();
        Check("Bestehende Dialoge: " + answers.Count + " Antworten ohne outcome und standing", answers.Count > 0 && answers.All(a => string.IsNullOrEmpty(a.outcome) && a.standing == 0),
            string.Join(",", answers.Where(a => !string.IsNullOrEmpty(a.outcome) || a.standing != 0).Select(a => a.text)));
        Check("DialogueAction: neue Werte hinten, alte unverändert",
            (int)DialogueAction.None == 0 && (int)DialogueAction.AcceptQuest == 1 && (int)DialogueAction.ResolveOutcome == 2 && (int)DialogueAction.OpenTrade == 3);
        // Wave A gives the ledger a description and the potion a price on purpose, so only the defaults are checked here.
        var freshItem = ScriptableObject.CreateInstance<ItemObject>();
        Check("Neuer Gegenstand: value 0, keine Beschreibung", freshItem.value == 0 && string.IsNullOrEmpty(freshItem.description),
            freshItem.value + " / '" + freshItem.description + "'");
        UnityEngine.Object.DestroyImmediate(freshItem);
        Check("Aufträge in der Szene: markReward 0", TheQuest.markReward == 0 && Delivery.markReward == 0, TheQuest.markReward + " / " + Delivery.markReward);
        Check("Neue Quest: markReward 0", new Quest().markReward == 0);

        // Change every value, so a value left out cannot pass by chance.
        var run = GameSession.Run;
        run.officeStanding = 2;
        run.marks = 17;
        run.introShown = true;
        run.ledgerDropped = true;
        run.ledgerOutcome = "burn";
        run.AddSold("wenna", Potion, 2);
        run.AddSold("wenna", Potion, 1);
        run.AddSold("bram", Sword, 0);
        run.AddSold("", Potion, 5);
        run.AddSold("wenna", null, 5);
        Check("Vorrat: Menge je Händler und Gegenstand, ungültige Angaben nicht gespeichert",
            run.GetSold("wenna", Potion) == 3 && run.GetSold("wenna", Sword) == 0 && run.GetSold("bram", Potion) == 0 && run.GetSold("", Potion) == 0 && run.stock.Count == 2,
            StoryValues());
        GameSession.Meta.lastLedger = "fenn";
        int knight = GameSession.Meta.knightNumber;
        string story = StoryValues();
        Debug.Log("[PLAYTEST] ST1 gesetzt: " + story);
        // Quest and pack as well: Fields must not disturb the existing copy.
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return AcceptRingOffer();
        GameSession.SavePlayer(P);

        // Down the stairs and back: the story values do not change on any leg.
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        Check("In Dungeon1: Story-Werte gleich", SceneName == "Dungeon1" && StoryValues() == story, SceneName + " " + StoryValues());
        yield return Press(Key.W);
        yield return WaitForScene("OpenWorld");
        Check("Zurück in OpenWorld: Story-Werte gleich", SceneName == "OpenWorld" && StoryValues() == story, SceneName + " " + StoryValues());
        Check("Auftrag weiter angenommen", TheQuest.state == QuestState.Accepted, TheQuest.state.ToString());

        // Reload of a scene without Reset keeps everything too.
        yield return ReloadOpenWorldKeepSession();
        Check("Nach Neuladen ohne Reset: Story-Werte gleich", StoryValues() == story, StoryValues());

        // Game Over restart from inside the dungeon: new run, Meta stays, the knight number counts up.
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        Check("Wieder in Dungeon1, Werte gleich", SceneName == "Dungeon1" && StoryValues() == story, SceneName + " " + StoryValues());
        FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include).RestartLevel();
        yield return WaitForScene("OpenWorld");
        yield return Frames(2);
        string after = StoryValues();
        Check("Restart: Laufwerte zurück auf Anfang", after.StartsWith(StoryFresh + " | knight="), after);
        Check("Restart: Ritternummer +1", GameSession.Meta.knightNumber == knight + 1, GameSession.Meta.knightNumber + " erwartet " + (knight + 1));
        Check("Restart: Meta behält die Wahl des Vorgängers (burn)", GameSession.Meta.lastLedger == "burn", GameSession.Meta.lastLedger);
        Check("Restart: Auftrag wieder Open", TheQuest.state == QuestState.Open, TheQuest.state.ToString());

        // Reset() alone: another knight, the previous one made no choice.
        GameSession.Run.ledgerOutcome = "office";
        GameSession.Run.marks = 4;
        GameSession.Reset();
        Check("Reset: Marken weg, Ritternummer +1, Wahl 'office' in Meta", GameSession.Run.marks == 0 && GameSession.Run.ledgerOutcome == ""
            && GameSession.Meta.knightNumber == knight + 2 && GameSession.Meta.lastLedger == "office", StoryValues());
        GameSession.Reset();
        Check("Zweiter Reset ohne Wahl: lastLedger leer, Ritternummer +1", GameSession.Meta.lastLedger == "" && GameSession.Meta.knightNumber == knight + 3, StoryValues());

        // Play start without domain reload: Run and Meta are both cleared.
        var m = typeof(GameSession).GetMethod("ResetOnEnterPlayMode", BindingFlags.Static | BindingFlags.NonPublic);
        GameSession.Run.marks = 9;
        GameSession.Meta.lastLedger = "fenn";
        if (m != null) m.Invoke(null, null);
        Check("Beim Play-Start: Lauf und Meta leer, Ritter 1", m != null && GameSession.Run.marks == 0 && GameSession.Meta.lastLedger == "" && GameSession.Meta.knightNumber == 1, StoryValues());
    }
}
#endif
