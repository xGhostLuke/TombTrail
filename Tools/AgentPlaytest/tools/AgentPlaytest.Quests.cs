#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

using Scripts;

public partial class AgentPlaytest {
    private void AddQuestSteps(Dictionary<string, Func<IEnumerator>> d) {
        d["M0 Karte"] = M0Map;
        d["Q0 Aufbau"] = Q0Setup;
        d["Q1 Fenster"] = Q1Window;
        d["Q2 E und Ablehnen"] = Q2EKeyAndDecline;
        d["Q3 Sperre Tasten und Karte"] = Q3Freeze;
        d["Q4 Sperre Klicks auf UI"] = Q4UiClicks;
        d["Q5 Annehmen per Klick"] = Q5AcceptByClick;
        d["Q6 Lieferung"] = Q6Delivery;
        d["Q7 Voller Rucksack"] = Q7FullPack;
        d["Q8 Paket abgelegt"] = Q8DroppedParcel;
        d["Q9 Beides fertig"] = Q9BothReady;
        d["Q10 Zwei Bewohner"] = Q10TwoVillagers;
        d["Q11 Restart"] = Q11Restart;
        d["Q12 Nur ein Paket"] = Q12OneParcel;
        d["Q13 Bild"] = Q13Picture;
        d["TW0 Typewriter"] = () => TypewriterScenario(() => Press(Key.S));
    }

    private DialogueWindowScript Dialogue { get { return FindAnyObjectByType<DialogueWindowScript>(FindObjectsInactive.Include); } }
    private bool DialogueOpen { get { return (bool)F(Dialogue, "isOpen"); } }
    private float DialogueAlpha { get { return Dialogue.GetComponent<CanvasGroup>().alpha; } }
    private string DialogueBody { get { return ((TMPro.TextMeshProUGUI)F(Dialogue, "bodyText")).text; } }
    private string DialogueSpeaker { get { return ((TMPro.TextMeshProUGUI)F(Dialogue, "speakerText")).text; } }
    private bool DialogueTyping { get { var d = FindAnyObjectByType<DialogueWindowScript>(FindObjectsInactive.Include); return d != null && d.IsTyping; } }
    private List<GameObject> AnswerButtons { get { return (List<GameObject>)F(Dialogue, "answerButtons"); } }
    private QuestItemObject Parcel { get { return Asset<QuestItemObject>("Assets/Items/Parcel.asset"); } }
    // Since plan Kartensystem step 5 a villager is found by npcId, in Level1 (hand-placed, scene names Villager and Traveler) as
    // well as in OpenWorld (spawns of the map). The names of the old tests map to the ids; a villager of another name is searched by object name.
    private NpcController Npc(string n) {
        string id = n == "Villager" ? "oswin" : n == "Traveler" ? "fenn" : n.ToLowerInvariant();
        var found = NpcController.Find(id);
        return found != null ? found : GameObject.Find(n).GetComponent<NpcController>();
    }
    private Quest QuestOf(string n) { return (Quest)F(Npc(n), "quest"); }
    private Quest Delivery { get { return QuestOf("Traveler"); } }
    private Vector2Int NextToVillager { get { return Old(5, 3); } }
    private Vector2Int NextToTraveler { get { return Old(23, 13); } }

    private void TeleportPlayer(Vector2Int to) {
        var from = P.GetXY();
        GC.SetTile(from.x, from.y, TileValue.Empty);
        SetF(P, "x", to.x);
        SetF(P, "y", to.y);
        GC.SetTile(to.x, to.y, TileValue.Player);
        P.transform.position = GC.TileToWorldCoordinate(to.x, to.y);
    }

    private static Vector2 ScreenOf(RectTransform r) {
        Vector3 w = r.TransformPoint(r.rect.center);
        return new Vector2(w.x, w.y);
    }

    private IEnumerator AcceptOffer() {
        yield return Press(Key.E);
        yield return Press(Key.Digit1);
        yield return Press(Key.E);
    }

    private IEnumerator DeclineOffer() {
        yield return Press(Key.Digit2);
        yield return Press(Key.E);
    }

    private static char MapChar(TileValue v) {
        switch (v) {
            case TileValue.Empty: return '.';
            case TileValue.Player: return 'P';
            case TileValue.Enemy: return 'E';
            case TileValue.Item: return 'I';
            case TileValue.Obstacle: return '#';
            case TileValue.Npc: return 'N';
            default: return '?';
        }
    }

    private IEnumerator M0Map() {
        var size = GC.getMapSize();
        var header = new StringBuilder("[PLAYTEST] MAP    ");
        for (int x = 0; x < size.x; x++) header.Append(x % 10);
        Debug.Log(header.ToString());
        for (int y = 0; y < size.y; y++) {
            var row = new StringBuilder("[PLAYTEST] MAP " + y.ToString("00") + " ");
            for (int x = 0; x < size.x; x++) row.Append(MapChar(TileAt(Old(x, y))));
            Debug.Log(row.ToString());
        }
        yield return null;
    }

    private IEnumerator Q0Setup() {
        Check("Reisender auf (23,12)", TileAt(Old(23, 12)) == TileValue.Npc);
        Check("Weg zur Bat bleibt frei", PathTo(Enemy("Bat").GetXY()) != null);
        Check("Fenster startet geschlossen", !DialogueOpen && DialogueAlpha == 0f);
        Check("Vorlage ist versteckt", !((Button)F(Dialogue, "answerTemplate")).gameObject.activeSelf);
        yield return null;
    }

    private IEnumerator Q1Window() {
        yield return Press(Key.E);
        Check("E aus zwei Feldern öffnet nichts", !DialogueOpen);
        yield return Press(Key.S);
        int round = GC.GetRoundNumber(), hp = P.GetHealth();
        yield return Press(Key.E);
        Check("E öffnet das Fenster", DialogueOpen && DialogueAlpha == 1f);
        Check("Name und Text", DialogueSpeaker == "Villager" && DialogueBody.Contains("stole my silver ring"), DialogueSpeaker + ": " + DialogueBody);
        Check("Zwei Antworten", AnswerButtons.Count == 2, "Knöpfe " + AnswerButtons.Count);
        Check("Text steht nicht im Log", !LogText.Contains("silver ring"), LogText.Replace("\n", " / "));
        Check("Kostet keine Runde", GC.GetRoundNumber() == round && P.GetHealth() == hp);
        yield return Frames(5);
        Check("Bleibt offen", DialogueOpen);
    }

    private IEnumerator Q2EKeyAndDecline() {
        yield return Press(Key.S);
        yield return Press(Key.E);
        yield return Press(Key.E);
        Check("Zweites E beantwortet das Angebot nicht", DialogueOpen && TheQuest.state == QuestState.Open && DialogueBody.Contains("stole my silver ring"));
        yield return Press(Key.Digit2);
        Check("Ablehnen zeigt die Antwort", DialogueOpen && DialogueBody.Contains("change your mind") && TheQuest.state == QuestState.Open, DialogueBody);
        Check("Ablehnen schreibt nichts ins Log", !LogText.Contains("Quest"), LogText.Replace("\n", " / "));
        Check("Nur der Knopf zum Gehen", AnswerButtons.Count == 1, "Knöpfe " + AnswerButtons.Count);
        yield return Press(Key.E);
        Check("E schließt reinen Text", !DialogueOpen && DialogueAlpha == 0f);
        yield return Frames(3);
        Check("Öffnet nicht von selbst wieder", !DialogueOpen);
        yield return Press(Key.E);
        Check("Neues E bietet wieder an", DialogueOpen && DialogueBody.Contains("stole my silver ring"));
    }

    private IEnumerator Q3Freeze() {
        yield return Press(Key.S);
        TeleportEnemy("Bat (2)", Old(6, 3));
        var bat = Enemy("Bat (2)");
        var potion = Potion;
        Pack.TryAdd(potion);
        SetF(P, "health", 30);
        yield return Press(Key.E);
        Check("Fenster offen", DialogueOpen);
        var pos = P.GetXY();
        int round = GC.GetRoundNumber(), batHp = bat.GetHealth();
        foreach (var key in new[] { Key.W, Key.A, Key.D, Key.S, Key.Space }) yield return Press(key);
        Check("Tasten bewegen nichts", P.GetXY() == pos && GC.GetRoundNumber() == round, P.GetXY() + " Runde " + GC.GetRoundNumber());
        yield return Click(Old(6, 3));
        Check("Klick greift nicht an", bat.GetHealth() == batHp && GC.GetRoundNumber() == round);
        P.UseItem(Pack.Find(potion));
        yield return Frames(2);
        Check("Trank bleibt", Has(potion) && P.GetHealth() == 30 && GC.GetRoundNumber() == round, "hp " + P.GetHealth());
        Check("IsMyTurn ist falsch", !GC.IsMyTurn(TurnOwner.Player));
        yield return DeclineOffer();
        Check("Danach wieder am Zug", GC.IsMyTurn(TurnOwner.Player) && !DialogueOpen);
        yield return Press(Key.Space);
        Check("Danach kostet Warten eine Runde", GC.GetRoundNumber() == round + 1, "Runde " + GC.GetRoundNumber());
    }

    private IEnumerator Q4UiClicks() {
        yield return Press(Key.S);
        TeleportEnemy("Bat (2)", Old(9, 2));
        var potion = Potion;
        GC.AddItemToTile(Old(5, 3).x, Old(5, 3).y, potion);
        yield return Press(Key.Space);
        Check("Trank in der Liste", Elements.Length == 1, "Einträge " + Elements.Length);
        var rect = Elements[0].GetComponent<RectTransform>();
        yield return Press(Key.E);
        yield return ClickAt(ScreenOf(rect));
        Check("Klick aufs Aufheben kommt nicht durch", !Has(potion) && Elements.Length == 1 && DialogueOpen, "Einträge " + Elements.Length);
        yield return DeclineOffer();
        yield return ClickAt(ScreenOf(Elements[0].GetComponent<RectTransform>()));
        Check("Kontrolle: Ohne Fenster klappt derselbe Klick", Has(potion), "Einträge " + Elements.Length);
    }

    private IEnumerator Q5AcceptByClick() {
        yield return Press(Key.S);
        TeleportEnemy("Bat (2)", Old(9, 2));
        yield return Press(Key.E);
        yield return ClickAt(ScreenOf(AnswerButtons[0].GetComponent<RectTransform>()));
        Check("Klick nimmt an", TheQuest.state == QuestState.Accepted && DialogueBody.Contains("Be careful"), TheQuest.state + " " + DialogueBody);
        Check("Annahme steht im Log", LogText.Contains("Quest accepted from Villager."), LogText.Replace("\n", " / "));
        Check("Nur der Knopf zum Gehen", AnswerButtons.Count == 1);
        yield return ClickAt(ScreenOf(AnswerButtons[0].GetComponent<RectTransform>()));
        Check("Klick auf Gehen schließt", !DialogueOpen);
    }

    private IEnumerator Q6Delivery() {
        var parcel = Parcel;
        TeleportPlayer(NextToTraveler);
        yield return Press(Key.E);
        Check("Reisender bietet an", DialogueOpen && DialogueSpeaker == "Traveler" && DialogueBody.Contains("parcel") && Delivery.state == QuestState.Open, DialogueSpeaker + ": " + DialogueBody);
        Check("Vorher kein Paket", !Has(parcel));
        yield return Press(Key.Digit1);
        Check("Annehmen gibt das Paket", Delivery.state == QuestState.Accepted && Has(parcel) && DialogueBody.Contains("reward"), Delivery.state + " " + DialogueBody);
        yield return Press(Key.E);
        yield return Press(Key.E);
        Check("Geber erinnert und behält nichts ein", DialogueOpen && DialogueBody.Contains("bring the parcel") && Delivery.state == QuestState.Accepted && Has(parcel), DialogueBody);
        yield return Press(Key.E);
        int xp = (int)F(P, "xp");
        TeleportPlayer(NextToVillager);
        yield return Press(Key.E);
        Check("Empfänger nimmt das Paket", DialogueSpeaker == "Villager" && DialogueBody.Contains("A parcel") && Delivery.state == QuestState.Done && !Has(parcel), DialogueSpeaker + ": " + DialogueBody);
        Check("XP beim Empfänger", (int)F(P, "xp") == xp + 50, "xp " + F(P, "xp"));
        Check("Ring-Auftrag unberührt", TheQuest.state == QuestState.Open);
        yield return Press(Key.E);
        yield return Press(Key.E);
        Check("Danach das eigene Angebot", DialogueOpen && DialogueBody.Contains("stole my silver ring"), DialogueBody);
        yield return DeclineOffer();
        int after = (int)F(P, "xp");
        TeleportPlayer(NextToTraveler);
        yield return Press(Key.E);
        Check("Reisender dankt, keine XP mehr", DialogueBody.Contains("taking care") && (int)F(P, "xp") == after, DialogueBody);
    }

    private IEnumerator Q7FullPack() {
        var parcel = Parcel;
        for (int i = 0; i < 12; i++) Pack.TryAdd(Ring);
        Check("Rucksack voll", Pack.Entries.Count == 12, "Einträge " + Pack.Entries.Count);
        TeleportPlayer(NextToTraveler);
        yield return Press(Key.E);
        yield return Press(Key.Digit1);
        Check("Ohne Platz kein Annehmen", Delivery.state == QuestState.Open && !Has(parcel) && DialogueBody.Contains("no room"), Delivery.state + " " + DialogueBody);
        Check("Log meldet keine Annahme", !LogText.Contains("Quest accepted"), LogText.Replace("\n", " / "));
        Check("Nichts am Boden", GC.GetTile(NextToTraveler.x, NextToTraveler.y).getItemList().Count == 0);
        yield return Press(Key.E);
        Check("Schließbar", !DialogueOpen);
        Pack.RemoveOne(Pack.Find(Ring));
        yield return Press(Key.E);
        Check("Angebot steht noch", DialogueBody.Contains("parcel") && Delivery.state == QuestState.Open, DialogueBody);
        yield return Press(Key.Digit1);
        Check("Mit Platz klappt es", Delivery.state == QuestState.Accepted && Has(parcel));
    }

    private IEnumerator Q8DroppedParcel() {
        var parcel = Parcel;
        TeleportPlayer(NextToTraveler);
        yield return AcceptOffer();
        Check("Angenommen", Delivery.state == QuestState.Accepted && Has(parcel));
        GC.DropItem(Pack.Find(parcel));
        Check("Abgelegt", !Has(parcel) && GC.GetTile(NextToTraveler.x, NextToTraveler.y).getItemList().Contains(parcel));
        TeleportPlayer(NextToVillager);
        yield return Press(Key.E);
        Check("Ohne Paket keine Abgabe", Delivery.state == QuestState.Accepted && DialogueBody.Contains("stole my silver ring"), DialogueBody);
        yield return DeclineOffer();
        Pack.TryAdd(parcel);
        yield return Press(Key.E);
        Check("Wieder aufgehoben: Abgabe klappt", Delivery.state == QuestState.Done && !Has(parcel), DialogueBody);
    }

    private IEnumerator Q9BothReady() {
        var parcel = Parcel;
        var ring = Ring;
        TeleportPlayer(NextToVillager);
        yield return AcceptOffer();
        Check("Ring angenommen", TheQuest.state == QuestState.Accepted);
        Pack.TryAdd(ring);
        TeleportPlayer(NextToTraveler);
        yield return AcceptOffer();
        TeleportPlayer(NextToVillager);
        yield return Press(Key.E);
        Check("Zuerst die Lieferung", Delivery.state == QuestState.Done && TheQuest.state == QuestState.Accepted && Has(ring) && !Has(parcel), DialogueBody);
        yield return Press(Key.E);
        yield return Press(Key.E);
        Check("Dann der Ring", TheQuest.state == QuestState.Done && !Has(ring) && DialogueBody.Contains("My ring!"), DialogueBody);
    }

    private IEnumerator Q10TwoVillagers() {
        var traveler = Npc("Traveler");
        GC.SetTile(Old(23, 12).x, Old(23, 12).y, TileValue.Empty);
        SetF(traveler, "x", Old(6, 3).x);
        SetF(traveler, "y", Old(6, 3).y);
        GC.SetTile(Old(6, 3).x, Old(6, 3).y, TileValue.Npc);
        yield return Press(Key.S);
        Check("Neben beiden", P.GetXY() == NextToVillager, P.GetXY().ToString());
        yield return Press(Key.E);
        Check("Genau ein Gespräch offen", DialogueOpen && AnswerButtons.Count == 2, "Knöpfe " + AnswerButtons.Count);
        yield return DeclineOffer();
        Check("Danach zu", !DialogueOpen);
    }

    private IEnumerator Q11Restart() {
        var parcel = Parcel;
        TeleportPlayer(NextToTraveler);
        yield return AcceptOffer();
        Check("Vorher angenommen", Delivery.state == QuestState.Accepted && Has(parcel));
        FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include).RestartLevel();
        yield return Frames(6);
        Check("Restart setzt zurück", Delivery.state == QuestState.Open && !Has(parcel) && !DialogueOpen, Delivery.state.ToString());
    }

    private IEnumerator Q12OneParcel() {
        var parcel = Parcel;
        TeleportPlayer(NextToTraveler);
        yield return AcceptOffer();
        yield return Press(Key.E);
        yield return Press(Key.E);
        Check("Nur ein Paket", Pack.Entries.Count(e => e.Item == parcel) == 1 && Pack.Find(parcel).Count == 1);
    }

    private IEnumerator Q13Picture() {
        yield return Press(Key.S);
        TeleportEnemy("Bat (2)", Old(9, 2));
        yield return Press(Key.L);
        yield return Frames(300); // the camera flight has to end, otherwise the map is still off screen
        yield return Press(Key.E);
        yield return Frames(3);
        yield return SettleDialogue();
        Snap("dialogue_offer.png");
        yield return Press(Key.Digit1);
        yield return Frames(3);
        yield return SettleDialogue();
        Snap("dialogue_accepted.png");
        yield return Press(Key.E);
        TeleportPlayer(Old(23, 14));
        yield return Press(Key.Space);
        yield return Press(Key.W);
        yield return Frames(300);
        Snap("traveler.png");
        yield return Press(Key.E);
        yield return Press(Key.Digit1);
        yield return Press(Key.E);
        yield return Press(Key.I);
        yield return Frames(3);
        Snap("parcel_pack.png");
    }

    // Replaces the steps of the first slice: the villager now speaks in a window, not in the log.
    private IEnumerator S8Talk() {
        var logWin = FindAnyObjectByType<InteractionLogTextScript>(FindObjectsInactive.Include).GetComponent<CanvasGroup>();
        yield return Press(Key.E);
        Check("E aus zwei Feldern tut nichts", !DialogueOpen && logWin.alpha == 0f);
        yield return Press(Key.S);
        int round = GC.GetRoundNumber(), hp = P.GetHealth();
        yield return Press(Key.E);
        Check("E neben dem Bewohner öffnet das Gespräch", DialogueOpen && DialogueSpeaker == "Villager", DialogueBody);
        Check("Log bleibt zu", logWin.alpha == 0f);
        Check("Kostet keine Runde", GC.GetRoundNumber() == round && P.GetHealth() == hp);
        yield return DeclineOffer();
        Check("Gespräch geschlossen", !DialogueOpen);
        SetF(P, "health", 1);
        yield return Press(Key.Space);
        Check("Spieler tot", GC.IsGameOver());
        yield return Press(Key.E);
        Check("Nach Game Over öffnet E nichts", !DialogueOpen);
    }

    private IEnumerator S10Quest() {
        var ring = Asset<QuestItemObject>("Assets/Items/SilverRing.asset");
        SetDrops("Bat (2)", ring);
        yield return Press(Key.S);
        Check("Auftrag beginnt offen", TheQuest.state == QuestState.Open);
        yield return AcceptOffer();
        Check("Annehmen", TheQuest.state == QuestState.Accepted);
        yield return Press(Key.E);
        Check("E ohne Gegenstand erinnert", TheQuest.state == QuestState.Accepted && DialogueBody.Contains("Please find my silver ring"), DialogueBody);
        yield return Press(Key.E);
        var bat = Enemy("Bat (2)");
        var spot = bat.GetXY();
        yield return Click(spot);
        yield return Click(spot);
        Check("Bat tot", !bat.GetIsAlive(), "Position " + spot);
        var back = P.GetXY();
        var delta = spot - back;
        yield return Press(delta.x > 0 ? Key.D : delta.x < 0 ? Key.A : delta.y > 0 ? Key.S : Key.W);
        Check("Auf dem Bat-Feld", P.GetXY() == spot, P.GetXY().ToString());
        if (Elements.Length == 0) { Check("Ring liegt", false); yield break; }
        Elements[0].PressedOnListElement();
        yield return Frames(3);
        Check("Ring getragen", Has(ring));
        yield return Press(delta.x > 0 ? Key.A : delta.x < 0 ? Key.D : delta.y > 0 ? Key.W : Key.S);
        Check("Zurück neben dem Bewohner", P.GetXY() == back, P.GetXY().ToString());
        int hpMaxBefore = P.GetMaxHealth();
        yield return Press(Key.E);
        Check("E gibt ab", TheQuest.state == QuestState.Done && !Has(ring) && DialogueBody.Contains("My ring!"), DialogueBody);
        Check("Level-up ausgelöst", (int)F(P, "level") == 2 && P.GetMaxHealth() == hpMaxBefore + 10 && P.GetHealth() == P.GetMaxHealth(), "level " + F(P, "level") + " " + P.GetHealth() + "/" + P.GetMaxHealth());
        Check("Sechstes Herz", Hearts == 6, "sichtbar " + Hearts);
        yield return Press(Key.E);
        int xp = (int)F(P, "xp"), level = (int)F(P, "level");
        yield return Press(Key.E);
        Check("Weiteres E bringt keine XP", (int)F(P, "xp") == xp && (int)F(P, "level") == level && DialogueBody.Contains("Thank you again"), DialogueBody);
    }

    private IEnumerator S10ItemFirst() {
        var ring = Asset<QuestItemObject>("Assets/Items/SilverRing.asset");
        SetDrops("Bat (2)", ring);
        yield return KillBat2();
        yield return Press(Key.D);
        if (Elements.Length == 0) { Check("Ring liegt", false); yield break; }
        Elements[0].PressedOnListElement();
        yield return Frames(3);
        yield return Press(Key.S);
        yield return Press(Key.S);
        Check("Neben dem Bewohner auf (6,4)", P.GetXY() == Old(6, 4), P.GetXY().ToString());
        yield return AcceptOffer();
        Check("Annehmen gibt nicht sofort ab", TheQuest.state == QuestState.Accepted && Has(ring));
        yield return Press(Key.E);
        Check("Nächstes E schließt sauber ab", TheQuest.state == QuestState.Done && !Has(ring) && (int)F(P, "level") == 2);
    }

    private IEnumerator S10Restart() {
        var ring = Asset<QuestItemObject>("Assets/Items/SilverRing.asset");
        yield return Press(Key.S);
        yield return AcceptOffer();
        Pack.TryAdd(ring);
        P.AddXp(5);
        Check("Vorher: angenommen, Ring, XP", TheQuest.state == QuestState.Accepted && Has(ring) && (int)F(P, "xp") == 5);
        SetF(P, "health", 1);
        yield return Press(Key.Space);
        Check("Tot", GC.IsGameOver());
        FindAnyObjectByType<GameOverWindowScript>().transform.Find("RestartButton").GetComponent<Button>().onClick.Invoke();
        yield return Frames(6);
        Check("Restart setzt Auftrag, XP und Gegenstand zurück", TheQuest.state == QuestState.Open && !Has(ring) && (int)F(P, "xp") == 0 && (int)F(P, "level") == 1, TheQuest.state + " xp " + F(P, "xp"));
    }
}
#endif
