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
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan step 6: scenarios on the scene OpenWorld (prefix OW), selected by RunOpenWorld. Tile indices: column + 1, row.
public partial class AgentPlaytest {
    private const string OpenWorldScene = "Assets/Scenes/OpenWorld.unity";
    private Vector2Int OwStart { get { return Old(18, 25); } }
    private Vector2Int OwVillager { get { return Old(16, 22); } }
    private Vector2Int OwTraveler { get { return Old(43, 24); } }
    private Vector2Int OwRingBat { get { return Old(26, 42); } }
    private Vector2Int OwNextToVillager { get { return Old(16, 23); } }
    private Vector2Int OwNextToTraveler { get { return Old(43, 25); } }
    private Vector2Int OwNextToRingBat { get { return Old(26, 43); } }

    public static void RunOpenWorld() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "OW");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private static bool OnOpenWorld { get { return (Environment.GetEnvironmentVariable("AGENT_SCENE") ?? "") == OpenWorldScene; } }

    private void AddOpenWorldSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnOpenWorld) return;
        d["OW0 Karte und Figuren"] = OW0Map;
        d["OW1 Nebel"] = OW1Fog;
        d["OW2 Wege zu allen Zielen"] = OW2Paths;
        d["OW3 Ringauftrag"] = OW3RingQuest;
        d["OW4 Lieferung"] = OW4Delivery;
        d["OW5 Zugdauer"] = OW5Turns;
        d["OW6 Restart"] = OW6Restart;
        d["OW7 Bilder"] = OW7Pictures;
        d["OW8 Wang-Übergänge"] = OW8Wang; // AgentPlaytest.Wang.cs
        d["OW10 Typewriter"] = () => TypewriterScenario(() => { SeamQuest.state = QuestState.Accepted; TeleportPlayerWithCamera(OwNextToVillager); return Frames(2); }); // main quest accepted by shortcut: the scenario tests the ring offer // AgentPlaytest.Typewriter.cs
        d["OW11 Höhlendurchgang"] = OW11Cave; // AgentPlaytest.Cave.cs
    }

    // Level1's turn timing, the reference for OW5 (added in AddSteps, Level1 only).
    private IEnumerator T0Turns() {
        return MeasureTurns("Level1");
    }

    private static string Coord(Vector2Int v) {
        return "(" + v.x + "," + v.y + ")";
    }

    private string[] OwRows() {
        string text = Asset<TextAsset>("Assets/Maps/OpenWorld.txt").text;
        return text.Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0 && !l.StartsWith("//")).ToArray();
    }

    private Vector2Int NpcXY(string name) {
        var npc = Npc(name);
        return new Vector2Int((int)F(npc, "x"), (int)F(npc, "y"));
    }

    // The camera flight never arrives in batchmode, so clicks need the camera on the player.
    private void TeleportPlayerWithCamera(Vector2Int to) {
        TeleportPlayer(to);
        var cam = Camera.main;
        cam.transform.position = new Vector3(P.transform.position.x, P.transform.position.y, cam.transform.position.z);
    }

    private IEnumerator Walk(string keys) {
        foreach (char k in keys) {
            yield return Press(k == 'W' ? Key.W : k == 'A' ? Key.A : k == 'S' ? Key.S : Key.D);
        }
    }

    private Vector3Int FogCell(Tilemap fog, Vector2Int index) {
        return fog.WorldToCell(GC.TileToWorldCoordinate(index.x, index.y));
    }

    private TileBase FogAt(Tilemap fog, Vector2Int index) {
        return fog.GetTile(FogCell(fog, index));
    }

    private Vector2Int? FreeNeighbour(Vector2Int tile) {
        foreach (var d in new[] { Vector2Int.down, Vector2Int.up, Vector2Int.left, Vector2Int.right }) {
            var n = tile + d;
            if (GC.IsValidTile(n.x, n.y) && n.x < GC.GetMapBounds().xMax - 1 && GC.GetTileValue(n.x, n.y) == TileValue.Empty) return n;
        }
        return null;
    }

    private IEnumerator OW0Map() {
        yield return Frames(2);
        var active = SceneManager.GetActiveScene();
        Check("Szene OpenWorld, Build-Index 1", active.name == "OpenWorld" && active.buildIndex == 1, active.name + " " + active.buildIndex);
        Check("Level1 bleibt Build-Index 0", SceneUtility.GetScenePathByBuildIndex(0).EndsWith("Level1.unity"), SceneUtility.GetScenePathByBuildIndex(0));
        var size = GC.getMapSize();
        Check("Kartengröße 80x50", size == new Vector2Int(80, 50), size.ToString());
        Check("Spieler startet auf dem Dorfplatz " + Coord(OwStart), P.GetXY() == OwStart && GC.GetTileValue(OwStart.x, OwStart.y) == TileValue.Player, P.GetXY().ToString());
        // Since plan Kartensystem step 4 the region OpenWorld lies at chunk (0, 0): text tile (17, 25) = world tile = Unity (17, -25).
        Check("Spieler steht in der Welt auf (17,-25)", P.transform.position.x == 17f && P.transform.position.y == -25f, P.transform.position.ToString());
        Check("Kamera auf dem Spieler", Vector2.Distance(Camera.main.transform.position, P.transform.position) < 0.5f, Camera.main.transform.position + " vs " + P.transform.position);
        Check("Bewohner auf " + Coord(OwVillager), NpcXY("Villager") == OwVillager && GC.GetTileValue(OwVillager.x, OwVillager.y) == TileValue.Npc, NpcXY("Villager").ToString());
        Check("Reisender auf " + Coord(OwTraveler), NpcXY("Traveler") == OwTraveler && GC.GetTileValue(OwTraveler.x, OwTraveler.y) == TileValue.Npc, NpcXY("Traveler").ToString());
        Check("Bewohner steht in der Welt auf (15,-22)", Npc("Villager").transform.position.x == 15f && Npc("Villager").transform.position.y == -22f, Npc("Villager").transform.position.ToString());
        Check("Reisender liefert an den Bewohner (recipientId oswin löst auf)", Delivery.kind == QuestKind.Deliver && Delivery.recipientId == "oswin" && NpcController.Find(Delivery.recipientId) == Npc("Villager"));
        // Story step 9: five villagers. Oswin and Fenn are the old two renamed, Wenna, Bram and Tamsin stand on the notes W, M, K.
        var npcs = FindObjectsByType<NpcController>(FindObjectsSortMode.None);
        Check("Fünf Bewohner in der Szene", npcs.Length == 5, string.Join(", ", npcs.Select(n => (string)F(n, "npcName"))));
        // Plan Kartensystem step 5: the villagers are spawns of the map (prefabs under Assets/Prefabs/Npcs), each with its npcId.
        Check("Bewohner sind Spawns unter MapSpawns, mit npcId oswin, fenn, wenna, bram, tamsin", npcs.All(n => n.transform.parent != null && n.transform.parent.name == "MapSpawns")
            && string.Join(",", npcs.Select(n => n.NpcId).OrderBy(i => i)) == "bram,fenn,oswin,tamsin,wenna", string.Join(",", npcs.Select(n => n.NpcId)));
        Check("Namen: Oswin Tallow und Fenn", (string)F(Npc("Villager"), "npcName") == "Oswin Tallow" && (string)F(Npc("Traveler"), "npcName") == "Fenn");
        var rowsText = OwRows();
        foreach (var villager in new[] { ("Wenna", OwWenna, 'W', "Wenna Rook"), ("Bram", OwBram, 'M', "Bram Coldwell"), ("Tamsin", OwTamsin, 'K', "Tamsin Hale") }) {
            var npc = Npc(villager.Item1);
            Check(villager.Item4 + " auf " + Coord(villager.Item2) + " (Notiz " + villager.Item3 + "), Feld belegt", NpcXY(villager.Item1) == villager.Item2 && GC.GetTileValue(villager.Item2.x, villager.Item2.y) == TileValue.Npc
                && TextAt(rowsText, villager.Item2) == villager.Item3 && (string)F(npc, "npcName") == villager.Item4, NpcXY(villager.Item1).ToString());
            Check(villager.Item4 + " steht in der Welt auf (" + villager.Item2.x + "," + (-villager.Item2.y) + ")", npc.transform.position.x == villager.Item2.x && npc.transform.position.y == -villager.Item2.y, npc.transform.position.ToString());
            Check(villager.Item4 + ": Gesprächsdialog mit Knoten talk, kein Auftrag", F(npc, "talkDialogue") is DialogueObject dlg && dlg.FindNode("talk") != null && ((Quest)F(npc, "quest")).dialogue == null && ((List<Quest>)F(npc, "moreQuests")).Count == 0);
        }
        var wenna = Npc("Wenna");
        Check("Wenna: merchantId wenna, Vorrat WennaStock", (string)F(wenna, "merchantId") == "wenna" && F(wenna, "stock") == WennaStock && (string)F(Npc("Bram"), "merchantId") == "");
        var oswinQuests = new List<Quest> { (Quest)F(Npc("Villager"), "quest") };
        oswinQuests.AddRange((List<Quest>)F(Npc("Villager"), "moreQuests"));
        Check("Oswin: Aufträge [seam, ring]", string.Join(",", oswinQuests.Select(q => q.id)) == "seam,ring", string.Join(",", oswinQuests.Select(q => q.id)));
        Check("seam: Fetch, Ledger, 50 XP, 30 Mark, SeamQuest", oswinQuests[0].kind == QuestKind.Fetch && oswinQuests[0].requestedItem == LedgerAsset && oswinQuests[0].xpReward == 50 && oswinQuests[0].markReward == 30
            && oswinQuests[0].dialogue != null && oswinQuests[0].dialogue.name == "SeamQuest" && oswinQuests[0].state == QuestState.Open);
        Check("ring: Fetch, Silberring, 100 XP, Schwert, eigener Dialog", oswinQuests[1].kind == QuestKind.Fetch && oswinQuests[1].requestedItem == Ring && oswinQuests[1].xpReward == 100 && oswinQuests[1].markReward == 0
            && oswinQuests[1].itemReward == Sword && oswinQuests[1].dialogue.name == "RingQuestOpenWorld");
        Check("Fenn: Fragedialog LedgerFenn (Knoten ledger), Lieferauftrag parcel bleibt", F(Npc("Traveler"), "ledgerDialogue") is DialogueObject led && led.name == "LedgerFenn" && led.FindNode("ledger") != null && Delivery.id == "parcel");
        var canvasTransform = GameObject.Find("Canvas").transform;
        var trade = canvasTransform.GetComponentInChildren<TradeWindowScript>(true);
        var intro = canvasTransform.GetComponentInChildren<RunIntro>(true);
        Check("Handelsfenster im Canvas, aktiv, unsichtbar, dem GameController bekannt", trade != null && trade.gameObject.activeSelf && trade.GetComponent<CanvasGroup>().alpha == 0f && F(GC, "tradeWindow") == trade);
        Check("RunIntro im Canvas mit dem Brief IntroLetter", intro != null && F(intro, "letter") is DialogueObject letter && letter.name == "IntroLetter");
        Check("Tallyman: Prefab CryptGuardian heißt im Spiel The Tallyman", Asset<GameObject>("Assets/Prefabs/CryptGuardian.prefab").GetComponent<EnemyController>().GetEntityName() == "The Tallyman");
        Check("Ledger-Sprite ist die PixelLab-Grafik (Items/Ledger.png), 32 px", LedgerAsset.ItemSprite != null && AssetDatabase.GetAssetPath(LedgerAsset.ItemSprite) == "Assets/Sprites/Items/Ledger.png" && LedgerAsset.ItemSprite.rect.width == 32);

        var spawnRoot = GameObject.Find("MapSpawns");
        var enemies = FindObjectsByType<EnemyController>(FindObjectsSortMode.None);
        // 12 enemies and, since plan "Szenenwechsel und Dungeons" step 4, the stairs down at the end of the cave.
        Check("18 Spawns unter MapSpawns (12 Gegner, Treppe, fünf Bewohner)", spawnRoot != null && spawnRoot.transform.childCount == 18, spawnRoot == null ? "kein MapSpawns" : "children=" + spawnRoot.transform.childCount);
        Check("Treppe nach Dungeon1 auf (79,21)", FindSpawn("StairsDown", Old(79, 21)) != null && OwRows()[21][78] == '>');
        Check("Alle Gegner stammen aus der Karte", enemies.Length == 12 && spawnRoot != null && enemies.All(e => e.transform.parent == spawnRoot.transform), "Gegner " + enemies.Length);
        var rows = OwRows();
        var skeletons = enemies.Where(e => e.GetEntityName() == "Skeleton").ToArray();
        Check("4 Skelette in der Höhle", skeletons.Length == 4, string.Join(", ", skeletons.Select(e => e.GetXY().ToString())));
        Check("Skelette stehen auf ihren Kartenfeldern (s)", skeletons.All(e => TextAt(rows, e.GetXY()) == 's'));
        Check("7 Fledermäuse in Wald und Wiese", enemies.Count(e => e.GetEntityName() == "Bat") == 7);
        Check("Übungspuppe auf (20,25)", enemies.Any(e => e.GetEntityName() == "Dummie" && e.GetXY() == Old(20, 25)));
        // Spawn names: see FindSpawn.
        var ringBat = FindSpawn("RingBat", OwRingBat);
        Check("Ring-Bat auf " + Coord(OwRingBat) + " südlich des Dorfs", ringBat != null && GC.GetTileValue(OwRingBat.x, OwRingBat.y) == TileValue.Enemy && TextAt(rows, OwRingBat) == 'B');
        if (ringBat != null) {
            var drops = (List<ItemObject>)F(ringBat.GetComponent<EnemyController>(), "itemDrops");
            Check("Ring-Bat trägt den Ring", drops.Count == 1 && drops[0] == Ring, string.Join(", ", drops.Select(i => i.name)));
            Check("Ring-Bat heißt im Spiel Bat", ringBat.GetComponent<EnemyController>().GetEntityName() == "Bat");
        }
        Check("Nur eine Fledermaus hat den Ring", enemies.Count(e => ((List<ItemObject>)F(e, "itemDrops")).Contains(Ring)) == 1);

        int mismatches = 0;
        string first = "";
        for (int r = 0; r < rows.Length; r++) {
            for (int c = 0; c < rows[r].Length; c++) {
                bool wall = "#T~=".IndexOf(rows[r][c]) >= 0;
                bool obstacle = TileAt(Old(c + 1, r)) == TileValue.Obstacle;
                if (wall != obstacle) {
                    mismatches++;
                    if (first == "") first = "(" + (c + 1) + "," + r + ") '" + rows[r][c] + "'";
                }
            }
        }
        Check("Text und Raster stimmen überein (4000 Zellen)", mismatches == 0, "mismatches=" + mismatches + " " + first);
        Check("Ostrand (80,25) Hindernis", ValidAt(Old(80, 25)) && TileAt(Old(80, 25)) == TileValue.Obstacle);
        Check("Höhleneingang (61,25) frei", TileAt(Old(61, 25)) == TileValue.Empty);
    }

    private IEnumerator OW1Fog() {
        yield return Frames(2);
        var sm = FindAnyObjectByType<ShadowMapController>();
        var fog = (Tilemap)F(sm, "shadowMap");
        var tiles = (Tile[])F(sm, "shadowMapTiles");
        int view = (int)F(sm, "playerViewingDistance");
        var walls = GameObject.FindGameObjectWithTag("Walls").GetComponent<Tilemap>();
        Debug.Log("[PLAYTEST] Sichtweite " + view + ", Nebel-Bounds " + fog.cellBounds + ", Karten-Bounds " + walls.cellBounds);
        Check("Nebel deckt die Karte", fog.cellBounds.xMin <= walls.cellBounds.xMin && fog.cellBounds.yMin <= walls.cellBounds.yMin
            && fog.cellBounds.xMax >= walls.cellBounds.xMax && fog.cellBounds.yMax >= walls.cellBounds.yMax, fog.cellBounds + " vs " + walls.cellBounds);
        int missing = 0;
        foreach (var cell in walls.cellBounds.allPositionsWithin) if (fog.GetTile(cell) == null) missing++;
        Check("Jede der 4000 Kartenzellen hat eine Nebelkachel", missing == 0, "missing=" + missing);
        Check("Spielerzelle sichtbar", FogAt(fog, P.GetXY()) == tiles[2], FogName(FogAt(fog, P.GetXY()), tiles));
        Check("Bewohner im Sichtkreis (Abstand² 13)", FogAt(fog, OwVillager) == tiles[2], FogName(FogAt(fog, OwVillager), tiles));
        Check("Reisender dunkel (25 Felder weit)", FogAt(fog, OwTraveler) == tiles[0], FogName(FogAt(fog, OwTraveler), tiles));
        Check("Höhle dunkel", FogAt(fog, Old(65, 25)) == tiles[0], FogName(FogAt(fog, Old(65, 25)), tiles));
        int lit = 0;
        for (int x = 1; x <= 80; x++) for (int y = 0; y < 50; y++) if (FogAt(fog, Old(x, y)) == tiles[2]) lit++;
        Check("Sichtkreis höchstens 81 Felder (Radius 5), mindestens 40", lit > 40 && lit <= 81, "sichtbar=" + lit);

        yield return Press(Key.D);
        yield return Frames(2);
        Check("Nach einem Schritt: neue Spielerzelle sichtbar", P.GetXY() == OwStart + Vector2Int.right && FogAt(fog, P.GetXY()) == tiles[2], P.GetXY().ToString());
        yield return Press(Key.A);
        // 13 steps south along the road (column 18, rows 26 to 38): the fog follows, the start fades to grey.
        yield return Walk("SSSSSSSSSSSSS");
        Check("13 Schritte nach Süden: Spieler auf (18,38)", P.GetXY() == Old(18, 38), P.GetXY().ToString());
        Check("Dort sichtbar", FogAt(fog, P.GetXY()) == tiles[2], FogName(FogAt(fog, P.GetXY()), tiles));
        Check("Startfeld erinnert (grau)", FogAt(fog, OwStart) == tiles[1], FogName(FogAt(fog, OwStart), tiles));
        Check("Bewohner wieder grau", FogAt(fog, OwVillager) == tiles[1], FogName(FogAt(fog, OwVillager), tiles));
        Check("Ring-Bat noch unsichtbar (Abstand 12)", FogAt(fog, OwRingBat) == tiles[0], FogName(FogAt(fog, OwRingBat), tiles));
        Check("Unverletzt", P.GetHealth() == P.GetMaxHealth(), P.GetHealth().ToString());
    }

    private IEnumerator OW2Paths() {
        var pf = FindAnyObjectByType<PathfindingScript>();
        var start = P.GetXY();
        var targets = new List<KeyValuePair<string, Vector2Int>>();
        foreach (var npc in FindObjectsByType<NpcController>(FindObjectsSortMode.None)) targets.Add(new KeyValuePair<string, Vector2Int>(npc.name, NpcXY(npc.name)));
        foreach (var e in FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) targets.Add(new KeyValuePair<string, Vector2Int>(e.name, e.GetXY()));
        Check("17 Ziele (5 Bewohner, 12 Gegner)", targets.Count == 17, "Ziele " + targets.Count);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int longest = 0;
        string longestName = "";
        foreach (var t in targets.OrderBy(t => t.Key)) {
            Vector2Int? beside = FreeNeighbour(t.Value);
            if (beside == null) {
                Check("Freies Nachbarfeld bei " + t.Key, false);
                continue;
            }
            var bfs = PathTo(beside.Value); // the driver's breadth-first search on the live tile array
            var astar = pf.FindPath(start, beside.Value); // the game's A*
            // Since step 3b A* searches the live WorldMap with the same rule as the BFS (figures block, the target does not),
            // so it walks around the training dummy on the road too: both are shortest paths and exactly as long.
            bool ok = bfs != null && astar != null && astar.Count == bfs.Count;
            Check("Weg zu " + t.Key, ok, "bfs=" + (bfs == null ? "null" : bfs.Count.ToString()) + " astar=" + (astar == null ? "null" : astar.Count.ToString()));
            if (astar != null && astar.Count > longest) {
                longest = astar.Count;
                longestName = t.Key;
            }
        }
        sw.Stop();
        Debug.Log("[PLAYTEST] WEGE " + targets.Count + " Ziele vom Start, längster Weg " + longest + " Felder (" + longestName + "), A* und BFS zusammen " + sw.ElapsedMilliseconds + " ms");
        Check("Längster Weg zwischen 40 und 120 Feldern", longest >= 40 && longest < 120, "längster=" + longest + " " + longestName);
        yield return null;
    }

    private IEnumerator OW3RingQuest() {
        var ring = Ring;
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return AcceptRingOffer();
        Check("Ring-Auftrag angenommen", TheQuest.state == QuestState.Accepted && !DialogueOpen, TheQuest.state.ToString());
        TeleportPlayerWithCamera(OwNextToRingBat);
        var bat = FindSpawn("RingBat", OwRingBat).GetComponent<EnemyController>();
        Check("Ring-Bat steht noch auf " + Coord(OwRingBat), bat.GetXY() == OwRingBat, bat.GetXY().ToString());
        int hp = P.GetHealth();
        yield return Click(OwRingBat);
        Check("Erster Schlag: Bat bei 5, Bat beißt zurück", bat.GetHealth() == 5 && P.GetHealth() < hp, "bat " + bat.GetHealth() + " hp " + P.GetHealth());
        yield return Click(OwRingBat);
        Check("Bat tot", !bat.GetIsAlive());
        Check("Ring liegt auf dem Feld", GC.GetTile(OwRingBat.x, OwRingBat.y).getItemList().Contains(ring));
        yield return Press(Key.W);
        Check("Spieler auf dem Bat-Feld", P.GetXY() == OwRingBat, P.GetXY().ToString());
        if (Elements.Length == 0) {
            Check("Ring in der Liste", false);
            yield break;
        }
        Elements[0].PressedOnListElement();
        yield return Frames(3);
        Check("Ring getragen", Has(ring));
        TeleportPlayerWithCamera(OwNextToVillager);
        int level = (int)F(P, "level");
        yield return Press(Key.E);
        Check("Bewohner nimmt den Ring", TheQuest.state == QuestState.Done && !Has(ring) && DialogueBody.Contains("My ring!") && DialogueBody.Contains("left it behind"), DialogueBody);
        Check("Level-up", (int)F(P, "level") == level + 1, "level " + F(P, "level"));
        yield return Press(Key.E);
        Check("Fenster zu", !DialogueOpen);
    }

    private IEnumerator OW4Delivery() {
        var parcel = Parcel;
        TeleportPlayerWithCamera(OwNextToTraveler);
        yield return Press(Key.E);
        Check("Reisender bietet die Lieferung an", DialogueOpen && DialogueSpeaker == "Fenn" && Delivery.state == QuestState.Open, DialogueSpeaker + ": " + DialogueBody);
        yield return Press(Key.Digit1);
        Check("Paket im Rucksack", Delivery.state == QuestState.Accepted && Has(parcel));
        yield return Press(Key.E);
        int xp = (int)F(P, "xp");
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return Press(Key.E);
        Check("Bewohner nimmt das Paket", Delivery.state == QuestState.Done && !Has(parcel) && DialogueBody.Contains("A parcel"), DialogueBody);
        Check("50 XP beim Empfänger", (int)F(P, "xp") == xp + 50, "xp " + F(P, "xp"));
        yield return Press(Key.E);
        yield return Press(Key.E);
        Check("Danach das eigene Angebot des Bewohners: die Hauptaufgabe zuerst", DialogueOpen && DialogueSpeaker == "Oswin Tallow" && DialogueBody.Contains("Another plume"), DialogueSpeaker + ": " + DialogueBody);
        yield return DeclineOffer();
        Check("Fenster zu", !DialogueOpen);
    }

    private IEnumerator OW5Turns() {
        yield return MeasureTurns("OpenWorld");
        // A bat in view: every enemy turn runs the game's A* over the 80x50 node array until the bat arrives.
        // Distance 7, path 9 around the tree on (36,24): a bat only moves while its path is shorter than its view of 10.
        TeleportPlayerWithCamera(Old(36, 27));
        SetF(P, "maxHealth", 1000);
        SetF(P, "health", 1000);
        var bat = FindSpawn("Bat", Old(36, 20)).GetComponent<EnemyController>();
        yield return MeasureEnemyTurns("OpenWorld mit Bat in Sicht (Abstand 7)", 6);
        Check("Bat ist näher gekommen", GC.GetDistanceToTile(Old(36, 27).x, Old(36, 27).y, bat.GetXY().x, bat.GetXY().y) < 7, bat.GetXY().ToString());
    }

    // Ten moves east and back by key: the full turn with fog update and enemy reactions, in frames of the batchmode.
    private IEnumerator MeasureTurns(string label) {
        var start = P.GetXY();
        yield return Press(Key.D);
        yield return Press(Key.A);
        Check(label + ": Hin und zurück", P.GetXY() == start, P.GetXY().ToString());
        int round = GC.GetRoundNumber();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 5; i++) {
            yield return Press(Key.D);
            yield return Press(Key.A);
        }
        sw.Stop();
        Debug.Log("[PLAYTEST] ZUGDAUER " + label + ": " + (sw.Elapsed.TotalMilliseconds / 10.0).ToString("F1") + " ms je Zug mit Tastendruck (3 Frames, Nebel, Gegner)");
        Check(label + ": zehn Züge gezählt", GC.GetRoundNumber() == round + 10 && P.GetXY() == start, "Runde " + GC.GetRoundNumber() + " " + P.GetXY());
        yield return MeasureEnemyTurns(label + " am Start", 10);
    }

    private IEnumerator MeasureEnemyTurns(string label, int turns) {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < turns; i++) GC.EndPlayerTurn();
        sw.Stop();
        Debug.Log("[PLAYTEST] ZUGDAUER " + label + ": " + (sw.Elapsed.TotalMilliseconds / turns).ToString("F2") + " ms je Gegnerzug (EndPlayerTurn ohne Frames)");
        yield return null;
    }

    private IEnumerator OW6Restart() {
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return AcceptRingOffer();
        Check("Vorher angenommen", TheQuest.state == QuestState.Accepted);
        FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include).RestartLevel();
        yield return Frames(6);
        Check("Restart lädt wieder OpenWorld", SceneManager.GetActiveScene().name == "OpenWorld" && GC.getMapSize() == new Vector2Int(80, 50), SceneManager.GetActiveScene().name + " " + GC.getMapSize());
        Check("Restart setzt zurück", TheQuest.state == QuestState.Open && P.GetXY() == OwStart, TheQuest.state + " " + P.GetXY());
    }

    private IEnumerator OW7Pictures() {
        yield return Frames(2);
        TeleportPlayerWithCamera(OwStart);
        yield return Frames(2);
        SnapSized("openworld_start.png", 1920, 1080);
        yield return Walk("SSSSSSSSSSSSS");
        var cam = Camera.main;
        cam.transform.position = new Vector3(P.transform.position.x, P.transform.position.y, cam.transform.position.z);
        yield return Frames(2);
        SnapSized("openworld_road.png", 1920, 1080);
        TeleportPlayerWithCamera(Old(65, 25));
        yield return Press(Key.Space);
        yield return Frames(2);
        SnapSized("openworld_cave.png", 1920, 1080);
    }
}
#endif
