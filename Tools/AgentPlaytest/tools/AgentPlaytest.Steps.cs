#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

using Scripts;

public partial class AgentPlaytest {
    private void AddSteps(Dictionary<string, Func<IEnumerator>> d) {
        d["S2 Herzen"] = S2Hearts;
        d["S2 Nebel beim Start"] = S2Fog;
        d["S2 Warten und Log"] = S2Wait;
        d["S2 Dummie kostet keine Runde"] = S2Dummie;
        d["S2 Bat 2 Treffer"] = S2BatHits;
        d["S2 Trank"] = S2Potion;
        d["S2 Trank nach Game Over"] = S2PotionAfterDeath;
        d["S2 Zwei Tasten"] = S2TwoKeys;
        d["S4 XP und Todeslog"] = S4Xp;
        d["S5 Level-up"] = S5LevelUp;
        d["S5 Mehrere Stufen"] = S5MultiLevel;
        d["S6 Frische Prefab-Bat"] = S6FreshBat;
        d["S7 Bewohner im Raster"] = S7Npc;
        d["S8 Ansprechen"] = S8Talk;
        d["S8b Log läuft nicht über"] = S8LogOverflow;
        d["S9 Gegenstand tragen"] = S9Carry;
        d["S9 Waffe wird nicht sofort angelegt"] = S9Weapon;
        d["S10 Auftrag Ablauf"] = S10Quest;
        d["S10 Gegenstand vor dem Annehmen"] = S10ItemFirst;
        d["S10 Restart setzt zurück"] = S10Restart;
        d["S11 Start ruhig"] = S11QuietStart;
        d["S11 Durchlauf"] = S11FullRun;
        d["S11 Bild"] = S11Picture;
        AddInventorySteps(d);
        AddQuestSteps(d);
        AddMapSteps(d);
        AddMeasureSteps(d); // AgentPlaytest.Measure.cs (plan Kartensystem, step 1): KS1, only with AGENT_KS=1 (RunMeasure)
        AddWorldMapSteps(d); // AgentPlaytest.WorldMap.cs (plan Kartensystem, step 2): KS2, only with filter KS2 (RunWorldMap)
        AddWindowSteps(d); // AgentPlaytest.Window.cs (plan Kartensystem, step 3): KS3, only with filter KS3 (RunWindow)
        AddRuntimeBuildSteps(d); // AgentPlaytest.RuntimeBuild.cs (plan Kartensystem, step 4): KS4, only with filter KS4 (RunRuntimeBuild)
        AddNpcIdSteps(d); // AgentPlaytest.NpcIds.cs (plan Kartensystem, step 5): KS5, only with filter KS5 (RunNpcIds)
        AddActiveChunkSteps(d); // AgentPlaytest.ActiveChunks.cs (plan Kartensystem, step 6): KS6, only with filter KS6 (RunActiveChunks)
        AddCameraSteps(d);
        AddOpenWorldSteps(d);
        AddSessionSteps(d); // AgentPlaytest.Session.cs (plan scenes and dungeons, steps 1-3): SC1-SC3 on OpenWorld
        AddDungeonSteps(d); // AgentPlaytest.Dungeon.cs (plan scenes and dungeons, steps 4-6): SC5, SC6 on OpenWorld, DG0-DG2 on Dungeon1
        AddStorySteps(d); // AgentPlaytest.Story.cs (plan Tarnwick und erste Story): ST1 on OpenWorld
        AddStoryDialogSteps(d); // AgentPlaytest.StoryDialog.cs (story wave A, track D: steps 2-4): TX0, QS1
        AddStoryLedgerSteps(d); // AgentPlaytest.StoryLedger.cs (story wave A, track L: steps 5, 6, 8): DG5, IN1, IN2
        AddStoryTradeSteps(d); // AgentPlaytest.StoryTrade.cs (story wave A, track T: step 7): TR1
        AddAbilitySteps(d); // AgentPlaytest.Abilities.cs (plan Fähigkeiten, step 1): SC7 AB1 on OpenWorld
        AddAbilityEffectSteps(d); // AgentPlaytest.AbilityEffects.cs (plan Fähigkeiten, step 2): AB2
        AddAbilityBarSteps(d); // AgentPlaytest.AbilityBar.cs (plan Fähigkeiten, step 3): AB3
        AddSkillTreeSteps(d); // AgentPlaytest.SkillTree.cs (plan Fähigkeiten, step 4): AB4
        AddFullRunSteps(d); // AgentPlaytest.FullRun.cs (plan Fähigkeiten, step 6): DG6 on OpenWorld
        AddWakeHintSteps(d); // AgentPlaytest.WakeHint.cs (plan Fähigkeiten, step 8): AB5
        AddXpBarSteps(d); // AgentPlaytest.XpBar.cs (XP bar, 2026-12-02): SC8 on OpenWorld
        // Turn timing on Level1, the reference for the open world (plan step 6).
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AGENT_SCENE"))) d["T0 Zugdauer"] = T0Turns;
        AddUiSteps(d); // AgentPlaytest.UI.cs (S11): OW9 on OpenWorld, U0 on Level1
    }

    private TMPro.TextMeshProUGUI LogComponent {
        get { return (TMPro.TextMeshProUGUI)F(FindAnyObjectByType<InteractionLogTextScript>(FindObjectsInactive.Include), "text"); }
    }

    private bool LastLineVisible(string label) {
        var t = LogComponent;
        t.ForceMeshUpdate();
        var info = t.textInfo;
        var last = info.lineInfo[info.lineCount - 1];
        var rect = t.rectTransform.rect;
        bool fits = last.descender >= rect.yMin;
        Debug.Log("[PLAYTEST] Log " + label + ": Zeilen " + info.lineCount + ", Rect-Höhe " + rect.height + ", letzte Zeile unten " + last.descender + ", Rect unten " + rect.yMin + ", Zeichen " + LogText.Length);
        return fits;
    }

    private IEnumerator S8LogOverflow() {
        yield return KillBat2();
        yield return Press(Key.D);
        for (int i = 0; i < 23; i++) yield return Click(Old(7, 2));
        yield return Press(Key.S);
        yield return Press(Key.S);
        Check("Neben dem Bewohner", P.GetXY() == Old(6, 4), P.GetXY().ToString());
        yield return Press(Key.E);
        yield return Press(Key.Digit1);
        Check("Annahme steht im Log", LogText.Contains("Quest accepted"));
        Check("Auftragstext ist sichtbar", LastLineVisible("nach 23 Schlägen"));
        Check("Höchstens 26 Zeilen", LogComponent.textInfo.lineCount <= 26, "Zeilen " + LogComponent.textInfo.lineCount);
        Check("Neuester Eintrag ist die letzte Zeile", LogText.TrimEnd().EndsWith("Quest accepted from Villager."), LogText.Substring(Math.Max(0, LogText.Length - 60)).Replace("\n", " / "));
        Snap("log_overflow.png");
    }

    private IEnumerator S11QuietStart() {
        var sm = FindAnyObjectByType<ShadowMapController>();
        var map = (Tilemap)F(sm, "shadowMap");
        var tiles = (Tile[])F(sm, "shadowMapTiles");
        foreach (var name in new[] { "Bat", "Bat (1)", "Bat (2)" }) {
            var e = Enemy(name);
            var w = GC.TileToWorldCoordinate(e.GetXY().x, e.GetXY().y);
            Check(name + " am Start nicht in Sicht auf " + e.GetXY(), map.GetTile(new Vector3Int(w.x - 1, w.y, 0)) != tiles[2]);
        }
        Check("Bewohner auf (5,4)", TileAt(Old(5, 4)) == TileValue.Npc);
        Check("Spieler auf (5,2)", P.GetXY() == Old(5, 2));
        for (int i = 0; i < 15; i++) yield return Press(Key.Space);
        Check("15x Leertaste ohne Treffer", P.GetHealth() == 50, "hp " + P.GetHealth());
    }

    private List<Vector2Int> PathTo(Vector2Int goal) {
        var start = P.GetXY();
        var prev = new Dictionary<Vector2Int, Vector2Int>();
        var q = new Queue<Vector2Int>();
        q.Enqueue(start);
        prev[start] = start;
        var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
        while (q.Count > 0) {
            var c = q.Dequeue();
            if (c == goal) break;
            foreach (var d in dirs) {
                var n = c + d;
                if (prev.ContainsKey(n) || !GC.IsValidTile(n.x, n.y)) continue;
                if (n != goal && !GC.IsTileEmpty(n.x, n.y)) continue;
                prev[n] = c;
                q.Enqueue(n);
            }
        }
        if (!prev.ContainsKey(goal)) return null;
        var path = new List<Vector2Int>();
        for (var c = goal; c != start; c = prev[c]) path.Add(c);
        path.Reverse();
        return path;
    }

    private EnemyController AdjacentEnemy() {
        var me = P.GetXY();
        foreach (var e in GC.Enemies) {
            if (e != null && e.GetIsAlive() && e.getStatus() == EntityStatus.Hostile && GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y) == 1) return e;
        }
        return null;
    }

    private int steps, kills;

    // Walks to the goal one real key press at a time and fights whatever comes adjacent.
    private IEnumerator WalkTo(Vector2Int goal) {
        for (int guard = 0; guard < 400 && P.GetXY() != goal && !GC.IsGameOver(); guard++) {
            yield return WalkOneStep(goal);
        }
    }

    private IEnumerator S11FullRun() {
        var ring = Asset<QuestItemObject>("Assets/Items/SilverRing.asset");
        yield return Press(Key.S);
        yield return Press(Key.E);
        yield return Press(Key.Digit1);
        yield return Press(Key.E);
        Check("Auftrag im Dorf angenommen", TheQuest.state == QuestState.Accepted);
        var target = Enemy("Bat");
        Vector2Int spot = target.GetXY();
        for (int guard = 0; guard < 300 && target.GetIsAlive() && !GC.IsGameOver(); guard++) {
            spot = target.GetXY();
            var me = P.GetXY();
            if (guard % 15 == 0) {
                var trace = PathTo(spot);
                Debug.Log("[PLAYTEST] trace " + guard + " me " + me + " bat " + spot + " weg " + (trace == null ? "null" : trace.Count.ToString()) + " naechster " + (trace == null || trace.Count == 0 ? "-" : trace[0].ToString()) + " runde " + GC.GetRoundNumber() + " hp " + P.GetHealth());
            }
            if (GC.GetDistanceToTile(me.x, me.y, spot.x, spot.y) == 1) {
                yield return Click(spot);
                continue;
            }
            yield return WalkOneStep(spot);
        }
        Check("Bat mit dem Ring getötet", !target.GetIsAlive(), "Position " + spot + " hp Spieler " + P.GetHealth() + " Runde " + GC.GetRoundNumber());
        if (GC.IsGameOver()) { Check("Überlebt bis zum Ring", false); yield break; }
        yield return WalkTo(spot);
        Check("Auf dem Feld mit dem Ring", P.GetXY() == spot && Elements.Length >= 1, "Einträge " + Elements.Length);
        var entry = Elements.FirstOrDefault(el => el.GetItem() == ring);
        if (entry == null) { Check("Ring liegt da", false); yield break; }
        entry.PressedOnListElement();
        yield return Frames(3);
        Check("Ring getragen", Has(ring));
        yield return WalkTo(Old(5, 3));
        Check("Zurück beim Bewohner", P.GetXY() == Old(5, 3), P.GetXY().ToString());
        yield return Press(Key.E);
        Check("Abgegeben, Level 2", TheQuest.state == QuestState.Done && (int)F(P, "level") == 2 && !Has(ring));
        Check("Volle Leben nach Level-up, sechs Herzen", P.GetHealth() == 60 && Hearts == 6, P.GetHealth() + "/" + P.GetMaxHealth() + " Herzen " + Hearts);
        Check("Durchlauf: letzte Logzeile sichtbar", LastLineVisible("am Ende des Durchlaufs"));
        Snap("final.png");
        Debug.Log("[PLAYTEST] Durchlauf: Runden " + GC.GetRoundNumber() + ", Schritte " + steps + ", Kills " + kills);
    }

    // A nearby hostile is hunted down first, as a human player would, instead of walked around.
    private Vector2Int NearbyHostileOr(Vector2Int goal) {
        var me = P.GetXY();
        Vector2Int best = goal;
        int bestDist = 6;
        foreach (var e in GC.Enemies) {
            if (e == null || !e.GetIsAlive() || e.getStatus() != EntityStatus.Hostile) continue;
            int d = GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y);
            if (d < bestDist && PathTo(e.GetXY()) != null) {
                bestDist = d;
                best = e.GetXY();
            }
        }
        return best;
    }

    // Sensible play: a bat two tiles away is allowed to come adjacent, so it spends its turn moving.
    private bool HostileTwoAway() {
        var me = P.GetXY();
        foreach (var e in GC.Enemies) {
            if (e == null || !e.GetIsAlive() || e.getStatus() != EntityStatus.Hostile) continue;
            if (GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y) == 2) return true;
        }
        return false;
    }

    private int waited;

    private IEnumerator WalkOneStep(Vector2Int goal) {
        var enemy = AdjacentEnemy();
        if (enemy != null) {
            yield return Click(enemy.GetXY());
            if (!enemy.GetIsAlive()) kills++;
            yield break;
        }
        // Limited, because a stuck bat would otherwise be waited for forever.
        if (waited < 3 && HostileTwoAway()) {
            waited++;
            yield return Press(Key.Space);
            yield break;
        }
        waited = 0;
        var path = PathTo(NearbyHostileOr(goal));
        if (path == null || path.Count == 0) {
            Check("Weg gefunden nach " + goal, false, "von " + P.GetXY());
            SetF(GC, "isGameOver", true);
            yield break;
        }
        var delta = path[0] - P.GetXY();
        yield return Press(delta.x > 0 ? Key.D : delta.x < 0 ? Key.A : delta.y > 0 ? Key.S : Key.W);
        steps++;
    }

    private IEnumerator S11Picture() {
        Debug.Log("[PLAYTEST] Kamera Frame 5: " + Camera.main.transform.position + " Spieler " + P.transform.position);
        Snap("start_frame5.png");
        yield return Frames(30);
        Debug.Log("[PLAYTEST] Kamera Frame 35: " + Camera.main.transform.position);
        Snap("start_frame35.png");
        yield return Frames(300);
        Debug.Log("[PLAYTEST] Kamera Frame 335: " + Camera.main.transform.position);
        Snap("start_frame335.png");
        yield return Press(Key.S);
        yield return Press(Key.E);
        yield return Frames(3);
        Snap("village.png");
        Snap("village2.png");
        yield return Press(Key.Digit2);
        yield return Press(Key.E);
        SetF(P, "health", 1);
        var dummy = Enemy("TrainingDummie");
        SetF(dummy, "status", EntityStatus.Hostile);
        SetF(dummy, "attackDamage", 10);
        yield return Press(Key.D);
        yield return Press(Key.W);
        yield return Press(Key.Space);
        yield return Frames(3);
        Snap("gameover.png");
    }

    private void Snap(string file) {
        var canvas = GameObject.Find("Canvas").GetComponent<Canvas>();
        var mode = canvas.renderMode;
        var previous = canvas.worldCamera;
        int order = canvas.sortingOrder, layer = canvas.sortingLayerID;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = Camera.main;
        canvas.planeDistance = 1f;
        canvas.sortingLayerID = SortingLayer.layers[SortingLayer.layers.Length - 1].id;
        canvas.sortingOrder = 1000;
        Canvas.ForceUpdateCanvases();
        var rt = new RenderTexture(1280, 720, 24);
        Camera.main.targetTexture = rt;
        Camera.main.Render();
        Camera.main.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        System.IO.File.WriteAllBytes(System.Environment.GetEnvironmentVariable("AGENT_SNAP_DIR") + "/" + file, tex.EncodeToPNG());
        Camera.main.targetTexture = null;
        RenderTexture.active = null;
        canvas.renderMode = mode;
        canvas.worldCamera = previous;
        canvas.sortingOrder = order;
        canvas.sortingLayerID = layer;
        Debug.Log("[PLAYTEST] Bild gespeichert: " + file);
    }

    // The ring quest of the villager: his only quest in Level1, his second one in OpenWorld (story step 9: Oswin [seam, ring]).
    private Quest TheQuest {
        get {
            var more = (List<Quest>)F(Npc("Villager"), "moreQuests");
            return more.Count > 0 ? more[0] : QuestOf("Villager");
        }
    }

    // Oswin's main quest in OpenWorld, his first quest.
    private Quest SeamQuest { get { return QuestOf("Villager"); } }

    // In OpenWorld Oswin offers the main quest first and the ring only after it is accepted: a player takes both.
    private IEnumerator AcceptRingOffer() {
        if (OnOpenWorld) yield return AcceptOffer();
        yield return AcceptOffer();
    }




    private IEnumerator S9Carry() {
        var ring = Asset<QuestItemObject>("Assets/Items/SilverRing.asset");
        Check("Ring-Asset vorhanden mit Sprite", ring != null && ring.ItemSprite != null);
        SetDrops("Bat (2)", ring);
        yield return KillBat2();
        yield return Press(Key.D);
        Check("Eintrag auf dem Feld", Elements.Length == 1, "Einträge " + Elements.Length);
        if (Elements.Length == 0) yield break;
        Elements[0].PressedOnListElement();
        yield return Frames(3);
        Check("Eintrag entfernt", Elements.Length == 0);
        Check("Ring im Inventar", Has(ring));
        Check("Log nennt den Gegenstand", LogText.Contains("You pick up SilverRing."), LogText.Replace("\n", " / "));
    }

    private IEnumerator S9Weapon() {
        var sword = Asset<ItemObject>("Assets/Items/Sword.asset");
        SetDrops("Bat (2)", sword);
        yield return KillBat2();
        yield return Press(Key.D);
        if (Elements.Length == 0) { Check("Schwert liegt", false); yield break; }
        Elements[0].PressedOnListElement();
        yield return Frames(3);
        Check("Aufheben legt nicht an, Schaden 5", P.GetAttackDamage() == 5, "dmg " + P.GetAttackDamage());
        Check("Schwert im Inventar, Größe 1x3", Has(sword) && Pack.Find(sword).Size == new Vector2Int(1, 3));
        int round = GC.GetRoundNumber();
        P.UseItem(Pack.Find(sword));
        yield return Frames(3);
        Check("Anlegen: Schaden 15, raus aus dem Raster", P.GetAttackDamage() == 15 && !Has(sword), "dmg " + P.GetAttackDamage());
        Check("Anlegen kostet eine Runde", GC.GetRoundNumber() == round + 1, "Runde " + GC.GetRoundNumber());
    }


    private IEnumerator S7Npc() {
        var npcPos = Old(5, 4);
        Check("Feld ist Npc", TileAt(Old(5, 4)) == TileValue.Npc, TileAt(Old(5, 4)).ToString());
        var npc = Npc("Villager");
        Check("Figur steht auf dem Feld", (Vector3)GC.TileToWorldCoordinate(Old(5, 4).x, Old(5, 4).y) == npc.transform.position, npc.transform.position.ToString());
        yield return Press(Key.S);
        Check("S führt auf (5,3)", P.GetXY() == Old(5, 3), P.GetXY().ToString());
        int hp = P.GetHealth(), round = GC.GetRoundNumber();
        yield return Press(Key.S);
        Check("Weiteres S blockiert ohne Kosten", P.GetXY() == Old(5, 3) && P.GetHealth() == hp && GC.GetRoundNumber() == round, P.GetXY() + " hp " + P.GetHealth() + " Runde " + GC.GetRoundNumber());
        yield return Click(npcPos);
        Check("Linksklick greift nicht an, kostet nichts", TileAt(Old(5, 4)) == TileValue.Npc && P.GetHealth() == hp && GC.GetRoundNumber() == round);
        yield return Click(npcPos, MouseButton.Right);
        yield return Frames(2);
    }

    private IEnumerator S6FreshBat() {
        var before = new[] { "Bat", "Bat (1)", "Bat (2)" }.Select(n => Enemy(n)).Select(e => (int)F(e, "viewingDistance") + "/" + e.GetHealth() + "/" + e.GetAttackDamage()).ToArray();
        Check("Vorhandene Bats unverändert", before.All(s => s == "10/10/10"), string.Join(" ", before));
        yield return KillBat2();
        var go = Instantiate(Asset<GameObject>("Assets/Prefabs/Bat.prefab"));
        go.name = "FreshBat";
        var bat = go.GetComponent<EnemyController>();
        // Not (5,6) as in the plan: the villager on (5,4) now stands in that path.
        var spawn = new[] { Old(6, 4), Old(6, 3) }.First(t => GC.IsTileEmpty(t.x, t.y));
        SetF(bat, "x", spawn.x);
        SetF(bat, "y", spawn.y);
        // No list to extend any more: the bat registers itself in its Start (GameController.RegisterEnemy).
        yield return Frames(2);
        Check("Prefab: Pathfinding gesetzt, Sichtweite 10", F(bat, "pathfindingScript") != null && (int)F(bat, "viewingDistance") == 10);
        int hp = P.GetHealth();
        for (int i = 0; i < 12 && P.GetHealth() == hp; i++) yield return Press(Key.Space);
        Check("Frische Bat jagt und greift an", P.GetHealth() == hp - 10, "hp " + hp + " -> " + P.GetHealth() + ", Bat " + bat.GetXY());
        int xpBefore = (int)F(P, "xp");
        yield return Click(bat.GetXY());
        Check("Nach Treffer 1 lebt sie", bat.GetIsAlive(), "hp " + bat.GetHealth());
        yield return Click(bat.GetXY());
        Check("Stirbt nach 2 Treffern, gibt XP", !bat.GetIsAlive() && (int)F(P, "xp") == xpBefore + 5, "xp " + F(P, "xp"));
    }

    private IEnumerator S5LevelUp() {
        Check("Bei 50 Leben fünf Herzen", Hearts == 5, "sichtbar " + Hearts);
        Check("Sechs Herz-Objekte", FindObjectsByType<HeartScript>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 6);
        SetF(P, "xpToNextLevel", 5);
        var logWin = FindAnyObjectByType<InteractionLogTextScript>(FindObjectsInactive.Include).GetComponent<CanvasGroup>();
        Check("Log vorher zu", logWin.alpha == 0f);
        yield return KillBat2();
        yield return Frames(2);
        Check("Level 2", (int)F(P, "level") == 2, "level " + F(P, "level"));
        Check("maxHealth 60 und voll geheilt", P.GetMaxHealth() == 60 && P.GetHealth() == 60, P.GetHealth() + "/" + P.GetMaxHealth());
        Check("Rest-XP 0, Schwelle verdoppelt", (int)F(P, "xp") == 0 && (int)F(P, "xpToNextLevel") == 10);
        Check("Log öffnet sich", logWin.alpha == 1f, "alpha " + logWin.alpha);
        Check("Sechstes Herz sichtbar", Hearts == 6, "sichtbar " + Hearts);
    }

    private IEnumerator S5MultiLevel() {
        SetF(P, "xpToNextLevel", 2);
        P.AddXp(7);
        yield return Frames(2);
        Check("7 XP bei Schwelle 2: zwei Stufen, 1 Rest", (int)F(P, "level") == 3 && (int)F(P, "xp") == 1 && (int)F(P, "xpToNextLevel") == 8, "level " + F(P, "level") + " xp " + F(P, "xp") + " next " + F(P, "xpToNextLevel"));
        Check("Zwei Stufen ergeben maxHealth 70", P.GetMaxHealth() == 70 && P.GetHealth() == 70, P.GetHealth() + "/" + P.GetMaxHealth());
        SetF(P, "xp", 0);
        SetF(P, "xpToNextLevel", 0);
        P.AddXp(1);
        Check("Schwelle 0 hängt nicht", true);
    }

    private IEnumerator S4Xp() {
        yield return KillBat2();
        Check("Log zeigt 5/100", LogText.Contains("5/100"), LogText.Replace("\n", " / "));
        yield return Press(Key.D);
        var dummy = Enemy("TrainingDummie");
        SetF(dummy, "status", EntityStatus.Hostile);
        SetF(dummy, "attackDamage", 10);
        SetF(P, "health", 1);
        yield return Press(Key.Space);
        string log = LogText;
        int died = log.IndexOf("Player died!"), over = log.IndexOf("Game Over");
        Check("Player died! steht vor Game Over", died >= 0 && over > died, log.Replace("\n", " / "));
    }

    private IEnumerator S2Hearts() {
        foreach (var pair in new[] { new[] { 39, 4 }, new[] { 6, 1 }, new[] { 0, 0 }, new[] { 50, 5 } }) {
            SetF(P, "health", pair[0]);
            yield return Frames(2);
            Check("Herzen bei " + pair[0], Hearts == pair[1], "sichtbar " + Hearts);
        }
    }

    private IEnumerator S2Fog() {
        var sm = FindAnyObjectByType<ShadowMapController>();
        var map = (Tilemap)F(sm, "shadowMap");
        var tiles = (Tile[])F(sm, "shadowMapTiles");
        int visible = 0;
        foreach (var c in map.cellBounds.allPositionsWithin) {
            if (map.GetTile(c) == tiles[2]) visible++;
        }
        Check("Startbereich ohne Bewegung sichtbar", visible > 0, "helle Felder " + visible);
        yield break;
    }

    private IEnumerator S2Wait() {
        var seen = new List<int>();
        for (int i = 0; i < 5; i++) {
            yield return Press(Key.Space);
            seen.Add(P.GetHealth());
        }
        Check("5x Leertaste 40..0", seen.SequenceEqual(new[] { 40, 30, 20, 10, 0 }), string.Join(",", seen));
        Check("Tod in Runde 5", GC.IsGameOver() && GC.GetRoundNumber() == 5, "Runde " + GC.GetRoundNumber());
        string log = LogText;
        int hit = log.LastIndexOf("attacked Player"), over = log.IndexOf("Game Over");
        Check("Treffer vor Game-Over-Zeile", hit >= 0 && over > hit, log.Replace("\n", " / "));
        var before = P.GetXY();
        yield return Press(Key.W);
        yield return Click(Old(6, 2));
        Check("Nach Tod tut WASD nichts", P.GetXY() == before);
        Check("Bat (2) nach Tod unversehrt", Enemy("Bat (2)").GetHealth() == 10, "hp " + Enemy("Bat (2)").GetHealth());
        var w = FindAnyObjectByType<GameOverWindowScript>();
        var cg = w.GetComponent<CanvasGroup>();
        Check("Fenster sichtbar", cg.alpha == 1f && cg.blocksRaycasts && cg.interactable);
        var text = ((TMPro.TextMeshProUGUI)F(w, "messageText")).text;
        Check("Fenster nennt Tod", text.Contains("died in round 5"), text);
        w.transform.Find("RestartButton").GetComponent<Button>().onClick.Invoke();
        yield return Frames(6);
        Check("Restart: 50 Leben", P.GetHealth() == 50, "hp " + P.GetHealth());
        Check("Restart: Bat (2) wieder da", Enemy("Bat (2)").GetIsAlive() && GC.GetRoundNumber() == 1);
        var cg2 = FindAnyObjectByType<GameOverWindowScript>().GetComponent<CanvasGroup>();
        Check("Restart: Fenster versteckt, fängt nichts ab", cg2.alpha == 0f && !cg2.blocksRaycasts);
    }

    private IEnumerator S2Dummie() {
        int hp = P.GetHealth(), round = GC.GetRoundNumber();
        yield return Click(Old(7, 2));
        Check("Klick auf Abstand 2 kostet nichts", GC.GetRoundNumber() == round && P.GetHealth() == hp, "Runde " + GC.GetRoundNumber() + " hp " + P.GetHealth());
    }

    private IEnumerator S2BatHits() {
        var bat = Enemy("Bat (2)");
        yield return Click(Old(6, 2));
        Check("Nach Treffer 1 lebt Bat mit 5", bat.GetIsAlive() && bat.GetHealth() == 5, "hp " + bat.GetHealth());
        yield return Click(Old(6, 2));
        Check("Nach Treffer 2 tot", !bat.GetIsAlive());
    }

    private IEnumerator S2Potion() {
        var potion = Asset<ItemObject>("Assets/Items/WeakPotion.asset");
        SetDrops("Bat (2)", potion);
        yield return KillBat2();
        yield return Press(Key.D);
        Check("Trank liegt auf dem Feld", Elements.Length == 1, "Einträge " + Elements.Length);
        if (Elements.Length == 0) yield break;
        int hpBefore = P.GetHealth(), roundBefore = GC.GetRoundNumber();
        Elements[0].PressedOnListElement();
        yield return Frames(3);
        Check("Aufheben trinkt nicht und kostet nichts", Has(potion) && Elements.Length == 0 && P.GetHealth() == hpBefore && GC.GetRoundNumber() == roundBefore, "hp " + P.GetHealth() + " Runde " + GC.GetRoundNumber());
        SetF(P, "health", P.GetMaxHealth());
        P.UseItem(Pack.Find(potion));
        yield return Frames(3);
        Check("Volles Leben: Trank bleibt, keine Runde", Has(potion) && GC.GetRoundNumber() == roundBefore);
        SetF(P, "health", 45);
        P.UseItem(Pack.Find(potion));
        yield return Frames(3);
        Check("Von 45 auf genau 50, Trank weg", P.GetHealth() == 50 && !Has(potion), "hp " + P.GetHealth());
        Check("Trank kostet eine Runde", GC.GetRoundNumber() == roundBefore + 1, "Runde " + GC.GetRoundNumber());
    }

    private IEnumerator S2PotionAfterDeath() {
        var potion = Asset<ItemObject>("Assets/Items/WeakPotion.asset");
        SetDrops("Bat (2)", potion);
        yield return KillBat2();
        yield return Press(Key.D);
        var dummy = Enemy("TrainingDummie");
        SetF(dummy, "status", EntityStatus.Hostile);
        SetF(dummy, "attackDamage", 10);
        SetF(P, "health", 1);
        yield return Press(Key.Space);
        Check("Spieler tot", GC.IsGameOver() && P.GetHealth() == 0);
        Check("Trank liegt noch", Elements.Length == 1, "Einträge " + Elements.Length);
        if (Elements.Length == 1) Elements[0].PressedOnListElement();
        yield return Frames(3);
        Check("Nach Game Over bleibt der Trank", Elements.Length == 1 && P.GetHealth() == 0);
    }

    private IEnumerator S2TwoKeys() {
        var before = P.GetXY();
        yield return Press2(Key.S, Key.A);
        var after = P.GetXY();
        Check("Zwei Tasten in einem Frame sind eine Aktion", Math.Abs(after.x - before.x) + Math.Abs(after.y - before.y) <= 1 && GC.GetRoundNumber() <= 2, before + " -> " + after + " Runde " + GC.GetRoundNumber());
    }
}
#endif
