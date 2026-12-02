#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Szenenwechsel und Dungeons", wave A (steps 1-3): GameSession / RunState on OpenWorld,
// still without a scene change. SC1 player values, SC2 pack, SC3 quest progress. Selected by RunSession.
public partial class AgentPlaytest {
    public static void RunSession() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "SC,ST1,ST7"); // ST2 plays three whole runs and has its own run (RunStory, AgentPlaytest.StoryRun.cs)
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private void AddSessionSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnOpenWorld) return;
        d["SC1 Spielerwerte"] = SC1PlayerValues;
        d["SC2 Inventar"] = SC2Pack;
        d["SC3 Auftragsstand"] = SC3Quests;
    }

    private WeoponObeject SwordWeapon { get { return Asset<WeoponObeject>("Assets/Items/Sword.asset"); } }

    private Image WeaponDisplay { get { return GameObject.FindGameObjectWithTag("CurrentPlayerWeoponDisplay").GetComponent<Image>(); } }

    // Every value the copy has to carry, in one line, so a failed comparison shows what differs.
    private string PlayerValues() {
        var w = P.getEntityWeopon();
        return "hp=" + P.GetHealth() + " max=" + P.GetMaxHealth() + " level=" + F(P, "level") + " xp=" + F(P, "xp")
            + " next=" + F(P, "xpToNextLevel") + " weapon=" + (w == null ? "none" : w.name);
    }

    private static string StateValues(PlayerState s) {
        return "hp=" + s.health + " max=" + s.maxHealth + " level=" + s.level + " xp=" + s.xp
            + " next=" + s.xpToNextLevel + " weapon=" + (s.weapon == null ? "none" : s.weapon.name);
    }

    private string PackValues() {
        return string.Join("; ", Pack.Entries.OrderBy(e => e.Y).ThenBy(e => e.X)
            .Select(e => e.Item.name + "@" + e.X + "," + e.Y + (e.Rotated ? " turned" : "") + " x" + e.Count));
    }

    private string DisplayValues() {
        var img = WeaponDisplay;
        return "sprite=" + (img.sprite == null ? "none" : img.sprite.name) + " white=" + (img.color == Color.white);
    }

    private int ExpectedHearts(int health) {
        int full = Mathf.CeilToInt(health / 10f);
        return FindObjectsByType<HeartScript>(FindObjectsInactive.Include).Count(h => (int)F(h, "numberOfHeart") <= full);
    }

    private IEnumerator ReloadOpenWorldKeepSession() {
        SceneManager.LoadScene(OpenWorldScene);
        yield return Frames(6);
    }

    // ---- SC1: player values (step 1) ----
    private IEnumerator SC1PlayerValues() {
        yield return Frames(2);
        string sceneValues = PlayerValues();
        string sceneDisplay = DisplayValues();
        Check("Frischer Lauf: nichts kopiert", GameSession.Run != null && GameSession.Run.player == null && GameSession.Run.quests.Count == 0);
        Check("Ohne Kopie: TryRestorePlayer tut nichts", !GameSession.TryRestorePlayer(P) && PlayerValues() == sceneValues, PlayerValues());

        // Change every value, so a value left out in the copy cannot pass by chance.
        SetF(P, "maxHealth", 70);
        SetF(P, "health", 37);
        SetF(P, "level", 3);
        SetF(P, "xp", 55);
        SetF(P, "xpToNextLevel", 400);
        GC.setPlayerWeopon(SwordWeapon);
        string changed = PlayerValues();
        Check("Werte gesetzt", changed == "hp=37 max=70 level=3 xp=55 next=400 weapon=Sword", changed);

        GameSession.SavePlayer(P);
        var copy = GameSession.Run.player;
        Check("Kopie hat alle Werte", copy != null && StateValues(copy) == changed, copy == null ? "null" : StateValues(copy));

        // Change everything again: the copy must stay untouched.
        SetF(P, "maxHealth", 30);
        SetF(P, "health", 5);
        SetF(P, "level", 1);
        SetF(P, "xp", 0);
        SetF(P, "xpToNextLevel", 100);
        GC.setPlayerWeopon(null);
        Check("Kopie unabhängig vom Spieler", StateValues(GameSession.Run.player) == changed, StateValues(GameSession.Run.player));
        Check("Anzeige leer ohne Waffe", WeaponDisplay.sprite == null, DisplayValues());

        bool restored = GameSession.TryRestorePlayer(P);
        yield return Frames(2);
        Check("Wiederhergestellt: alle Werte gleich", restored && PlayerValues() == changed, PlayerValues());
        Check("Waffenanzeige zeigt das Schwert", WeaponDisplay.sprite == SwordWeapon.ItemSprite && WeaponDisplay.color == Color.white, DisplayValues());
        Check("Herzen passen zu 37 Leben", Hearts == ExpectedHearts(37), "Herzen " + Hearts + " erwartet " + ExpectedHearts(37));

        // Same scene loaded again without Reset: PlayerController.Awake takes the copy over.
        yield return ReloadOpenWorldKeepSession();
        Check("Nach Neuladen genau ein Player", GameObject.FindGameObjectsWithTag("Player").Length == 1);
        Check("Nach Neuladen: Werte aus der Kopie", PlayerValues() == changed && P.GetIsAlive(), PlayerValues());
        Check("Nach Neuladen: Waffenanzeige", WeaponDisplay.sprite == SwordWeapon.ItemSprite && WeaponDisplay.color == Color.white, DisplayValues());
        Check("Nach Neuladen: Herzen", Hearts == ExpectedHearts(37), "Herzen " + Hearts);
        Check("Nach Neuladen: Angriff mit Schwert", P.GetAttackDamage() == (int)F(P, "attackDamage") + SwordWeapon.baseDamage, P.GetAttackDamage().ToString());

        // Reset: the next load is like before GameSession existed.
        GameSession.Reset();
        Check("Reset leert den Lauf", GameSession.Run.player == null && GameSession.Run.quests.Count == 0);
        yield return ReloadOpenWorldKeepSession();
        Check("Nach Reset: Szenenwerte", PlayerValues() == sceneValues, PlayerValues() + " vs " + sceneValues);
        Check("Nach Reset: Anzeige wie in der Szene", DisplayValues() == sceneDisplay, DisplayValues() + " vs " + sceneDisplay);

        // Play without domain reload: the RuntimeInitializeOnLoadMethod clears the static data.
        var m = typeof(GameSession).GetMethod("ResetOnEnterPlayMode", BindingFlags.Static | BindingFlags.NonPublic);
        var attr = m == null ? null : m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
        Check("RuntimeInitializeOnLoadMethod (SubsystemRegistration)", attr != null && attr.loadType == RuntimeInitializeLoadType.SubsystemRegistration,
            attr == null ? "fehlt" : attr.loadType.ToString());
        GameSession.SavePlayer(P);
        GameSession.Run.SetQuestState("ring", QuestState.Done);
        if (m != null) m.Invoke(null, null);
        Check("Beim Play-Start leer", GameSession.Run.player == null && GameSession.Run.quests.Count == 0);
    }

    // ---- SC2: pack (step 2) ----
    private IEnumerator SC2Pack() {
        yield return Frames(2);
        var parcel = Parcel;
        // Rules of the new Inventory.TryPlace on an empty pack, nothing may change on a refusal.
        int changes = 0;
        Action count = () => changes++;
        Pack.Changed += count;
        Check("TryPlace: frei", Pack.TryPlace(Potion, 0, 0, false, 2) && changes == 1 && PackValues() == "WeakPotion@0,0 x2", PackValues());
        Check("TryPlace: belegt abgelehnt", !Pack.TryPlace(parcel, 0, 0, false));
        Check("TryPlace: zu viele im Stapel abgelehnt", !Pack.TryPlace(Potion, 1, 0, false, 6));
        Check("TryPlace: Anzahl 0 abgelehnt", !Pack.TryPlace(Potion, 1, 0, false, 0));
        Check("TryPlace: außerhalb abgelehnt", !Pack.TryPlace(Sword, 0, 1, false)); // 1x3 from row 1 sticks out of a 3-row pack
        Check("TryPlace: gedreht passt", Pack.TryPlace(Sword, 1, 1, true) && Pack.Find(Sword).Size == new Vector2Int(3, 1), PackValues());
        Check("Abgelehnt ändert nichts, Changed nur bei Erfolg", changes == 2 && Pack.Entries.Count == 2, "changes=" + changes);
        Pack.Clear();
        Check("Clear leert und meldet", Pack.Entries.Count == 0 && changes == 3);
        Pack.Changed -= count;

        // The pack of the plan: turned sword, potion stack, parcel, built like in the game.
        Pack.TryAdd(Sword);
        Pack.TryAdd(Potion);
        Pack.TryAdd(Potion);
        Pack.TryAdd(Potion);
        Pack.TryAdd(parcel);
        Pack.TryMove(Pack.Find(Sword), 1, 2, true);
        Pack.TryMove(Pack.Find(Potion), 3, 0, false);
        Pack.TryMove(Pack.Find(parcel), 0, 1, false);
        string packed = PackValues();
        Check("Pack gebaut", packed == "WeakPotion@3,0 x3; Parcel@0,1 x1; Sword@1,2 turned x1", packed);

        GameSession.SavePlayer(P);
        Check("Kopie hat drei Einträge", GameSession.Run.player.pack.Count == 3);

        // Change the pack completely, then restore.
        Pack.Clear();
        Pack.TryAdd(Ring);
        Check("Pack verändert", PackValues() == "SilverRing@0,0 x1", PackValues());
        Check("Kopie unabhängig vom Pack", GameSession.Run.player.pack.Count == 3 && GameSession.Run.player.pack.All(p => p.item != Ring));
        changes = 0;
        Pack.Changed += count;
        GameSession.TryRestorePlayer(P);
        Pack.Changed -= count;
        yield return Frames(2);
        Check("Wiederhergestellt: Lage, Drehung, Anzahl", PackValues() == packed, PackValues());
        Check("Changed feuert", changes > 0, "changes=" + changes);
        yield return CheckWindowShowsPack("Fenster zeigt den Pack");

        // Reload without Reset: the new pack is built in Awake and restored there.
        yield return ReloadOpenWorldKeepSession();
        Check("Nach Neuladen: Pack gleich", PackValues() == packed, PackValues());
        yield return CheckWindowShowsPack("Nach Neuladen: Fenster zeigt den Pack");
        var potion = Pack.Find(Potion);
        Check("Nach Neuladen: Stapel bleibt nutzbar", potion != null && potion.Count == 3 && Pack.TryAdd(Potion) && potion.Count == 4, potion == null ? "null" : potion.Count.ToString());
    }

    private IEnumerator CheckWindowShowsPack(string label) {
        yield return Frames(1);
        var views = (List<GameObject>)F(Window, "itemViews");
        var shown = views.Where(v => v != null).Select(v => (InventoryEntry)F(v.GetComponent<InventoryItemView>(), "entry")).ToList();
        bool same = shown.Count == Pack.Entries.Count && Pack.Entries.All(e => shown.Contains(e));
        Check(label, same, "Ansichten " + shown.Count + " Einträge " + Pack.Entries.Count);
    }

    // ---- SC3: quest progress (step 3) ----
    private IEnumerator SC3Quests() {
        yield return Frames(2);
        Check("Quest-IDs ring und parcel", TheQuest.id == "ring" && Delivery.id == "parcel", TheQuest.id + " / " + Delivery.id);

        TeleportPlayerWithCamera(OwNextToVillager);
        yield return AcceptRingOffer();
        Check("Ringauftrag angenommen", TheQuest.state == QuestState.Accepted && !DialogueOpen, TheQuest.state.ToString());
        Check("GameSession kennt ring = Accepted", GameSession.Run.TryGetQuestState("ring", out var s1) && s1 == QuestState.Accepted, s1.ToString());

        yield return ReloadOpenWorldKeepSession();
        Check("Nach Neuladen: Ringauftrag Accepted", TheQuest.state == QuestState.Accepted, TheQuest.state.ToString());
        Check("Nach Neuladen: Lieferung Open", Delivery.state == QuestState.Open, Delivery.state.ToString());
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return Press(Key.E);
        Check("Bewohner zeigt reminder (zwei angenommene Aufträge: die Erinnerung der Hauptaufgabe, die des Rings steht in QS1)", DialogueOpen && DialogueBody.Contains("Mind the bones"), DialogueBody);
        yield return Press(Key.E);
        Check("Fenster zu", !DialogueOpen);

        // The ring itself is covered by OW3 (bat, loot); here it goes straight into the pack.
        Pack.TryAdd(Ring);
        int level = (int)F(P, "level");
        yield return Press(Key.E);
        Check("Ring abgeben klappt", TheQuest.state == QuestState.Done && !Has(Ring) && DialogueBody.Contains("My ring!"), TheQuest.state + ": " + DialogueBody);
        Check("XP gutgeschrieben (Level-up)", (int)F(P, "level") == level + 1, "level " + F(P, "level"));
        yield return Press(Key.E);
        Check("GameSession kennt ring = Done", GameSession.Run.TryGetQuestState("ring", out var s2) && s2 == QuestState.Done, s2.ToString());

        yield return ReloadOpenWorldKeepSession();
        Check("Nach Neuladen: Ringauftrag Done", TheQuest.state == QuestState.Done, TheQuest.state.ToString());
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return Press(Key.E);
        // The ring is done, but the main quest of Oswin is still accepted: his reminder comes first (story step 9).
        Check("Bewohner zeigt die Erinnerung an die Hauptaufgabe", DialogueOpen && DialogueBody.Contains("Mind the bones"), DialogueBody);
        yield return Press(Key.E);

        // Delivery across a reload: accept at the traveler, reload (pack copied like at a scene change), deliver.
        TeleportPlayerWithCamera(OwNextToTraveler);
        yield return Press(Key.E);
        yield return Press(Key.Digit1);
        yield return Press(Key.E);
        Check("Lieferung angenommen", Delivery.state == QuestState.Accepted && Has(Parcel), Delivery.state.ToString());
        GameSession.SavePlayer(P);
        yield return ReloadOpenWorldKeepSession();
        Check("Nach Neuladen: Lieferung Accepted, Paket im Pack", Delivery.state == QuestState.Accepted && Has(Parcel), Delivery.state + " parcel=" + Has(Parcel));
        int xp = (int)F(P, "xp");
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return Press(Key.E);
        Check("Bewohner nimmt das Paket", Delivery.state == QuestState.Done && !Has(Parcel) && DialogueBody.Contains("A parcel"), DialogueBody);
        Check("50 XP", (int)F(P, "xp") == xp + 50, "xp " + xp + " -> " + F(P, "xp"));
        yield return Press(Key.E);
        yield return Press(Key.E);

        // Without GameSession data: everything as before.
        GameSession.Reset();
        yield return ReloadOpenWorldKeepSession();
        Check("Nach Reset: beide Aufträge Open", TheQuest.state == QuestState.Open && Delivery.state == QuestState.Open, TheQuest.state + " / " + Delivery.state);
        // A quest without id is not stored: after a reload it is open again, as before step 3.
        TheQuest.id = "";
        SeamQuest.state = QuestState.Accepted; // shortcut: the main quest is not the subject here, and it would leave a record
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return AcceptOffer();
        Check("Ohne ID: angenommen, aber nicht gespeichert", TheQuest.state == QuestState.Accepted && GameSession.Run.quests.Count == 0, "records " + GameSession.Run.quests.Count);
        yield return ReloadOpenWorldKeepSession();
        Check("Ohne ID: nach Neuladen Open", TheQuest.state == QuestState.Open && TheQuest.id == "ring", TheQuest.state + " id=" + TheQuest.id);
        // Restart after Game Over is a new run.
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return AcceptRingOffer();
        FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include).RestartLevel();
        yield return Frames(6);
        Check("Restart: neuer Lauf, Auftrag Open", TheQuest.state == QuestState.Open && GameSession.Run.quests.Count == 0, TheQuest.state + " records " + GameSession.Run.quests.Count);
    }
}
#endif
