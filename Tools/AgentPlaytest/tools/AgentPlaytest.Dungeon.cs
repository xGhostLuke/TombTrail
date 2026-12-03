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
// Plan "TombTrail Szenenwechsel und Dungeons", wave B (steps 4-6).
// DG0-DG2 on Dungeon1 started directly (RunDungeon); SC5 scene change and SC6 death in the dungeon start on OpenWorld
// (RunSession). Tile indices: column + 1, row.
public partial class AgentPlaytest {
    private const string DungeonScene = "Assets/Scenes/Dungeon1.unity";
    private Vector2Int DgStairs { get { return Old(7, 2); } }
    private Vector2Int DgStart { get { return Old(7, 3); } }
    private Vector2Int DgBat { get { return Old(12, 9); } }
    private Vector2Int DgGuardian { get { return Old(36, 19); } }
    private Vector2Int DgSkeleton { get { return Old(24, 7); } }
    private Vector2Int OwStairs { get { return Old(79, 21); } }
    private Vector2Int OwNextToStairs { get { return Old(78, 21); } }

    public static void RunDungeon() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", DungeonScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "DG");
        EditorSceneManager.OpenScene(DungeonScene);
        EditorApplication.isPlaying = true;
    }

    private static bool OnDungeon { get { return (Environment.GetEnvironmentVariable("AGENT_SCENE") ?? "") == DungeonScene; } }

    private void AddDungeonSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (OnOpenWorld) {
            d["SC5 Szenenwechsel"] = SC5SceneChange;
            d["SC6 Tod im Dungeon"] = SC6DeathInDungeon;
        }
        if (OnDungeon) {
            d["DG0 Karte und Figuren"] = DG0Map;
            d["DG1 Erreichbarkeit"] = DG1Reach;
            d["DG2 Nebel, Kamera, Gegner"] = DG2FogCamera;
            d["DG3 Gruftwächter und Beute"] = DG3Guardian;
            d["DG4 Wächter mit Skeletten"] = DG4GuardianWithSkeletons;
        }
    }

    private string[] DgRows() {
        string text = Asset<TextAsset>("Assets/Maps/Dungeon1.txt").text;
        return text.Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0 && !l.StartsWith("//")).ToArray();
    }

    private string SceneName { get { return SceneManager.GetActiveScene().name; } }

    private int PlayerCount { get { return GameObject.FindGameObjectsWithTag("Player").Length; } }

    private bool CameraOnPlayer {
        get {
            var c = Camera.main.transform.position;
            return c.x == P.transform.position.x && c.y == P.transform.position.y;
        }
    }

    private string CameraText { get { return Camera.main.transform.position + " vs " + P.transform.position; } }

    private Tilemap Fog { get { return (Tilemap)F(FindAnyObjectByType<ShadowMapController>(), "shadowMap"); } }

    private Tile[] FogTiles { get { return (Tile[])F(FindAnyObjectByType<ShadowMapController>(), "shadowMapTiles"); } }

    // ---- DG0: map and figures of Dungeon1, started directly ----
    private IEnumerator DG0Map() {
        yield return Frames(2);
        var active = SceneManager.GetActiveScene();
        Check("Szene Dungeon1, Build-Index 2", active.name == "Dungeon1" && active.buildIndex == 2, active.name + " " + active.buildIndex);
        Check("Build-Reihenfolge Level1, OpenWorld, Dungeon1", SceneUtility.GetScenePathByBuildIndex(0).EndsWith("Level1.unity")
            && SceneUtility.GetScenePathByBuildIndex(1).EndsWith("OpenWorld.unity") && SceneUtility.GetScenePathByBuildIndex(2).EndsWith("Dungeon1.unity"));
        Check("Kartengröße 40x25", GC.getMapSize() == new Vector2Int(40, 25), GC.getMapSize().ToString());
        Check("Genau ein Player", PlayerCount == 1, "Player " + PlayerCount);
        Check("Spieler startet auf @ " + Coord(DgStart), P.GetXY() == DgStart && GC.GetTileValue(DgStart.x, DgStart.y) == TileValue.Player, P.GetXY().ToString());
        Check("Start-Szene des Laufs ist Dungeon1 (direkt gestartet)", GameSession.Run.startScene == "Dungeon1", GameSession.Run.startScene);
        Check("Keine Bewohner", FindObjectsByType<NpcController>(FindObjectsInactive.Include).Length == 0);

        var rows = DgRows();
        int mismatches = 0;
        string first = "";
        for (int r = 0; r < rows.Length; r++) {
            for (int c = 0; c < rows[r].Length; c++) {
                bool wall = rows[r][c] == '#';
                bool obstacle = TileAt(Old(c + 1, r)) == TileValue.Obstacle;
                if (wall != obstacle) {
                    mismatches++;
                    if (first == "") first = "(" + (c + 1) + "," + r + ") '" + rows[r][c] + "'";
                }
            }
        }
        Check("Text und Raster stimmen überein (1000 Zellen)", mismatches == 0, "mismatches=" + mismatches + " " + first);

        var spawnRoot = GameObject.Find("MapSpawns");
        var enemies = FindObjectsByType<EnemyController>();
        Check("9 Spawns unter MapSpawns (8 Gegner, Treppe)", spawnRoot != null && spawnRoot.transform.childCount == 9, spawnRoot == null ? "kein MapSpawns" : "children=" + spawnRoot.transform.childCount);
        Check("Alle Gegner aus der Karte", enemies.Length == 8 && enemies.All(e => e.transform.parent == spawnRoot.transform), "Gegner " + enemies.Length);
        Check("5 Skelette auf s", enemies.Count(e => e.GetEntityName() == "Skeleton") == 5
            && enemies.Where(e => e.GetEntityName() == "Skeleton").All(e => TextAt(rows, e.GetXY()) == 's'));
        Check("2 Fledermäuse auf c", enemies.Count(e => e.GetEntityName() == "Bat") == 2
            && enemies.Where(e => e.GetEntityName() == "Bat").All(e => TextAt(rows, e.GetXY()) == 'c'));
        var guardian = enemies.FirstOrDefault(e => e.GetEntityName() == "The Tallyman");
        Check("Gruftwächter auf " + Coord(DgGuardian) + ", 40 Leben, Schaden 12", guardian != null && guardian.GetXY() == DgGuardian && guardian.GetMaxHealth() == 40 && guardian.GetHealth() == 40 && guardian.GetAttackDamage() == 12,
            guardian == null ? "fehlt" : guardian.GetXY() + " hp " + guardian.GetHealth() + "/" + guardian.GetMaxHealth() + " dmg " + guardian.GetAttackDamage());

        var exits = FindObjectsByType<SceneExit>();
        Check("Genau eine Treppe nach oben auf " + Coord(DgStairs), exits.Length == 1 && exits[0].GetXY() == DgStairs && TextAt(rows, DgStairs) == '<',
            string.Join(", ", exits.Select(e => e.name + " " + e.GetXY())));
        if (exits.Length == 1) {
            Check("Treppe führt nach OpenWorld zu dungeon1_down", exits[0].GetExitId() == "dungeon1_up" && exits[0].GetTargetScene() == "OpenWorld" && exits[0].GetTargetExitId() == "dungeon1_down");
            Check("Treppenfeld frei (belegt kein Feld)", GC.GetTileValue(DgStairs.x, DgStairs.y) == TileValue.Empty);
            Check("Treppe steht in der Welt auf ihrem Feld", exits[0].transform.position == GC.TileToWorldCoordinate(DgStairs.x, DgStairs.y), exits[0].transform.position.ToString());
        }
        var view = GameObject.Find("TerrainView");
        int viewTiles = 0;
        if (view != null) {
            var tm = view.GetComponent<Tilemap>();
            foreach (var cell in tm.cellBounds.allPositionsWithin) if (tm.HasTile(cell)) viewTiles++;
        }
        Check("Wang-Übergänge gemalt (TerrainView)", viewTiles >= 1000, "Kacheln " + viewTiles);
    }

    // ---- DG1: every target reachable from the stairs (BFS on the tile array and the game's A*) ----
    private IEnumerator DG1Reach() {
        yield return Frames(2);
        var rows = DgRows();
        int walkable = rows.Sum(r => r.Count(ch => ch != '#'));
        var start = P.GetXY();
        var seen = new HashSet<Vector2Int> { start };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        while (queue.Count > 0) {
            var c = queue.Dequeue();
            foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) {
                var n = c + d;
                if (seen.Contains(n) || !GC.IsValidTile(n.x, n.y) || GC.GetTileValue(n.x, n.y) == TileValue.Obstacle) continue;
                seen.Add(n);
                queue.Enqueue(n);
            }
        }
        Check("Alle " + walkable + " begehbaren Felder vom Start erreichbar", seen.Count == walkable, "erreicht " + seen.Count);

        var pf = FindAnyObjectByType<PathfindingScript>();
        Check("A*-Knoten 40x25", pf.nodes != null && pf.nodes.GetLength(0) == 40 && pf.nodes.GetLength(1) == 25, pf.nodes == null ? "null" : pf.nodes.GetLength(0) + "x" + pf.nodes.GetLength(1));
        var targets = FindObjectsByType<EnemyController>().Select(e => new KeyValuePair<string, Vector2Int>(e.name, e.GetXY())).ToList();
        int longest = 0;
        string longestName = "";
        foreach (var t in targets.OrderBy(t => t.Key)) {
            Vector2Int? beside = FreeNeighbour(t.Value);
            if (beside == null) {
                Check("Freies Nachbarfeld bei " + t.Key, false);
                continue;
            }
            var bfs = PathTo(beside.Value);
            var astar = pf.FindPath(pf.NodeAt(new Vector2Int(start.x, start.y)), pf.NodeAt(new Vector2Int(beside.Value.x, beside.Value.y)));
            bool ok = bfs != null && astar != null && astar.Count <= bfs.Count;
            Check("Weg zu " + t.Key, ok, "bfs=" + (bfs == null ? "null" : bfs.Count.ToString()) + " astar=" + (astar == null ? "null" : astar.Count.ToString()));
            if (astar != null && astar.Count > longest) {
                longest = astar.Count;
                longestName = t.Key;
            }
        }
        // The stairs: from the far end of the crypt back up (BFS from the guardian's neighbour is the player's path back).
        var back = PathTo(DgStairs);
        Check("Treppe vom Start erreichbar (1 Schritt)", back != null && back.Count == 1, back == null ? "null" : back.Count.ToString());
        Debug.Log("[PLAYTEST] WEGE Dungeon1: " + targets.Count + " Ziele, längster Weg " + longest + " Felder (" + longestName + ")");
        Check("Längster Weg zum Gruftwächter-Bereich zwischen 30 und 80 Feldern", longest >= 30 && longest <= 80, "längster=" + longest + " " + longestName);
    }

    // ---- DG2: fog, camera and enemies when Dungeon1 is started directly ----
    private IEnumerator DG2FogCamera() {
        yield return Frames(2);
        var fog = Fog;
        var tiles = FogTiles;
        Check("Kamera auf dem Spieler", CameraOnPlayer, CameraText);
        Check("Spielerzelle sichtbar", FogAt(fog, P.GetXY()) == tiles[2], FogName(FogAt(fog, P.GetXY()), tiles));
        Check("Treppe sichtbar", FogAt(fog, DgStairs) == tiles[2], FogName(FogAt(fog, DgStairs), tiles));
        Check("Gruft dunkel", FogAt(fog, DgGuardian) == tiles[0], FogName(FogAt(fog, DgGuardian), tiles));
        var bat = FindObjectsByType<EnemyController>().First(e => e.GetXY() == DgBat);
        Check("Fledermaus wartet (Weg 11, Sicht 10)", bat.GetXY() == DgBat);
        yield return Walk("SSS");
        Check("Drei Schritte nach Süden", P.GetXY() == DgStart + new Vector2Int(0, 3), P.GetXY().ToString());
        Check("Fog folgt", FogAt(fog, P.GetXY()) == tiles[2], FogName(FogAt(fog, P.GetXY()), tiles));
        int before = GC.GetDistanceToTile(DgBat.x, DgBat.y, P.GetXY().x, P.GetXY().y);
        int now = GC.GetDistanceToTile(bat.GetXY().x, bat.GetXY().y, P.GetXY().x, P.GetXY().y);
        Check("Fledermaus in Sicht kommt näher (A*)", now < before, "von " + before + " auf " + now + ", Bat " + bat.GetXY());

        FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include).RestartLevel();
        yield return Frames(6);
        Check("Restart eines direkt gestarteten Dungeons bleibt im Dungeon", SceneName == "Dungeon1" && P.GetXY() == DgStart && PlayerCount == 1, SceneName + " " + P.GetXY());
    }

    private WeoponObeject Blade { get { return Asset<WeoponObeject>("Assets/Items/GuardianBlade.asset"); } }

    // ---- DG3 (plan step 7): turn time, then the fight with the guardian, XP, the blade on its tile ----
    private IEnumerator DG3Guardian() {
        yield return Frames(2);
        // Turn time in Dungeon1 (same measurement as OpenWorld OW5): logged for the comparison.
        yield return MeasureTurns("Dungeon1");
        TeleportPlayerWithCamera(DgStart);
        SetF(P, "maxHealth", 1000);
        SetF(P, "health", 1000);
        yield return MeasureEnemyTurns("Dungeon1 mit Fledermaus in Sicht", 6);
        SetF(P, "maxHealth", 50);
        SetF(P, "health", 50);
        // Picture of the up stairs with the player beside them.
        SnapSized("dungeon_stairs.png", 1920, 1080);

        var blade = Blade;
        Check("Waffe vorhanden: Schaden 15, Reichweite 1, Raster 1x2, Sprite", blade != null && blade.baseDamage == 15 && blade.range == 1 && blade.GridWidth == 1 && blade.GridHeight == 2 && blade.ItemSprite != null,
            blade == null ? "fehlt" : blade.baseDamage + " " + blade.range + " " + blade.GridWidth + "x" + blade.GridHeight);
        Check("Waffe besser als das Schwert (Schwert 10)", blade != null && blade.baseDamage > SwordWeapon.baseDamage && blade.baseDamage <= 2 * SwordWeapon.baseDamage);
        var guardian = FindObjectsByType<EnemyController>().First(e => e.GetEntityName() == "The Tallyman");
        var loot = guardian.RollLoot();
        Check("Beuteliste des Wächters: genau die Klinge, immer", loot.Count == 1 && loot[0] == blade, loot.Count + " Treffer");

        yield return FightGuardian(guardian, 2, 60, true);
        var spot = fightSpot;
        int xpBefore = fightXpBefore;
        Check("Wächter stirbt", !guardian.GetIsAlive() && !guardian.gameObject.activeSelf && GC.GetTileValue(spot.x, spot.y) != TileValue.Enemy, "hp " + guardian.GetHealth());
        Check("Spieler überlebt mit Stufe 2 und Schwert (drei Schläge, zwei Treffer des Wächters)", P.GetIsAlive() && fightHits == 3 && P.GetHealth() == 60 - 2 * 12, "hits " + fightHits + " hp " + P.GetHealth());
        Check("XP gutgeschrieben: 25", (int)F(P, "xp") == xpBefore + 25, "xp " + F(P, "xp") + " vorher " + xpBefore);
        Check("Log: Tod, Beute, XP", LogText.Contains("The Tallyman died!") && LogText.Contains("The Tallyman dropped GuardianBlade.") && LogText.Contains("Gained 25 XP"), LogText.Replace("\n", " / "));
        Check("Klinge liegt auf seinem Feld", Markers.ContainsKey(spot) && Markers[spot].sprite == blade.ItemSprite, Markers.Count + " Marker");
        CameraBetween(spot);
        SnapSized("dungeon_guardian_loot.png", 1920, 1080);

        // Pick it up and equip it: damage 5 + 15 = 20, the broken sword goes into the pack.
        var d = spot - P.GetXY();
        yield return Press(d.x > 0 ? Key.D : d.x < 0 ? Key.A : d.y > 0 ? Key.S : Key.W);
        Check("Spieler steht auf dem Feld des Wächters", P.GetXY() == spot, P.GetXY().ToString());
        var element = Elements.FirstOrDefault(el => el.GetItem() == blade);
        Check("Klinge in der Liste des Feldes", element != null, "Einträge " + Elements.Length);
        if (element == null) yield break;
        element.PressedOnListElement();
        yield return Frames(3);
        Check("Klinge im Pack", Has(blade));
        P.UseItem(Pack.Find(blade));
        yield return Frames(3);
        Check("Angelegt: Schaden 20, Schwert im Pack", P.GetAttackDamage() == 20 && Has(Sword), "dmg " + P.GetAttackDamage());
    }

    // DG4: the same fight with the skeletons of the crypt awake (level 3, 70 life points). Informational numbers in the log.
    private IEnumerator DG4GuardianWithSkeletons() {
        yield return Frames(2);
        var guardian = FindObjectsByType<EnemyController>().First(e => e.GetEntityName() == "The Tallyman");
        yield return FightGuardian(guardian, 3, 70, false);
        Check("Mit wachen Skeletten: Wächter tot, Spieler Stufe 3 lebt", !guardian.GetIsAlive() && P.GetIsAlive(), "hp " + P.GetHealth());
    }

    private int fightHits, fightXpBefore;
    private Vector2Int fightSpot;

    // Level and weapon as given (broken sword), five tiles west of the guardian; alone = the other enemies are killed first.
    private IEnumerator FightGuardian(EnemyController guardian, int level, int hp, bool alone) {
        if (alone) {
            foreach (var e in FindObjectsByType<EnemyController>().Where(e => e != guardian)) e.AdjustHealth(-999);
        }
        SetF(P, "level", level);
        SetF(P, "maxHealth", hp);
        SetF(P, "health", hp);
        SetF(P, "xp", 0);
        SetF(P, "xpToNextLevel", 100 * (1 << (level - 1)));
        GC.setPlayerWeopon(SwordWeapon);
        fightXpBefore = (int)F(P, "xp");
        Check("Spieler Stufe " + level + ", " + hp + " Leben, Schaden 15", P.GetAttackDamage() == 15 && P.GetHealth() == hp, "dmg " + P.GetAttackDamage());
        TeleportPlayerWithCamera(guardian.GetXY() + new Vector2Int(-5, 0));
        yield return Press(Key.D);
        Check("Wächter im Nebel-Radius sichtbar", FogAt(Fog, guardian.GetXY()) == FogTiles[2], FogName(FogAt(Fog, guardian.GetXY()), FogTiles));
        CameraBetween(guardian.GetXY());
        if (alone) SnapSized("dungeon_guardian.png", 1920, 1080);

        int hits = 0, waits = 0;
        var log = new List<string>();
        for (int i = 0; i < 40 && guardian.GetIsAlive() && P.GetIsAlive(); i++) {
            var g = guardian.GetXY();
            var p = P.GetXY();
            if (Mathf.Abs(g.x - p.x) + Mathf.Abs(g.y - p.y) == 1) {
                CameraBetween(g);
                yield return Click(g);
                hits++;
            } else {
                yield return Press(Key.Space);
                waits++;
            }
            log.Add("hp " + P.GetHealth() + "/" + guardian.GetHealth());
        }
        fightHits = hits;
        fightSpot = guardian.GetXY(); // where it died: it walks up to the player first
        Debug.Log("[PLAYTEST] KAMPF Wächter " + (alone ? "allein" : "mit Skeletten") + ", Stufe " + level + ": " + hits + " Schläge, " + waits + " Wartezüge, Spieler " + hp + " -> " + P.GetHealth() + " Leben, Wächter 40 -> " + guardian.GetHealth() + " (" + string.Join(" ", log) + ")");
    }

    private void CameraBetween(Vector2Int tile) {
        var cam = Camera.main;
        var w = GC.TileToWorldCoordinate(tile.x, tile.y);
        cam.transform.position = new Vector3((w.x + P.transform.position.x) / 2f, (w.y + P.transform.position.y) / 2f, cam.transform.position.z);
    }

    // ---- SC5: OpenWorld -> Dungeon1 -> OpenWorld, ten more times, delivery across the change ----
    private IEnumerator SC5SceneChange() {
        yield return Frames(2);
        // Delivery accepted before going down: parcel in the pack, quest Accepted in the session.
        TeleportPlayerWithCamera(OwNextToTraveler);
        yield return AcceptOffer();
        Check("Lieferauftrag angenommen", Delivery.state == QuestState.Accepted && Has(Parcel), Delivery.state.ToString());
        // Every value changed, so a value left out of the copy cannot pass by chance.
        SetF(P, "maxHealth", 70);
        SetF(P, "health", 37);
        SetF(P, "level", 3);
        SetF(P, "xp", 55);
        SetF(P, "xpToNextLevel", 400);
        GC.setPlayerWeopon(SwordWeapon);
        Check("Pack mit gedrehtem Schwert und drei Tränken", Pack.TryPlace(Sword, 1, 2, true) && Pack.TryPlace(Potion, 3, 0, false, 3), PackValues());
        string values = PlayerValues();
        string pack = PackValues();
        Debug.Log("[PLAYTEST] Vorher: " + values + " | " + pack);

        TeleportPlayerWithCamera(OwNextToStairs);
        Check("Treppenfeld frei, Treppe nach Dungeon1", GC.GetTileValue(OwStairs.x, OwStairs.y) == TileValue.Empty);
        var durations = new List<double>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        sw.Stop();
        durations.Add(sw.Elapsed.TotalMilliseconds);

        Check("Dungeon1 aktiv", SceneName == "Dungeon1", SceneName);
        Check("Genau ein Player", PlayerCount == 1, "Player " + PlayerCount);
        Check("Spieler neben < auf " + Coord(DgStart), P.GetXY() == DgStart && GC.GetTileValue(DgStart.x, DgStart.y) == TileValue.Player, P.GetXY().ToString());
        Check("Alle Werte gleich", PlayerValues() == values, PlayerValues());
        Check("Pack gleich (Lage, Drehung, Anzahl)", PackValues() == pack, PackValues());
        Check("Waffenanzeige zeigt das Schwert", WeaponDisplay.sprite == SwordWeapon.ItemSprite && WeaponDisplay.color == Color.white, DisplayValues());
        Check("Herzen passen zu 37 Leben", Hearts == ExpectedHearts(37), "Herzen " + Hearts);
        Check("Ziel-Ausgang verbraucht, Start-Szene bleibt OpenWorld", string.IsNullOrEmpty(GameSession.Run.arrivalExitId) && GameSession.Run.startScene == "OpenWorld",
            GameSession.Run.arrivalExitId + " / " + GameSession.Run.startScene);
        Check("Kamera auf dem Spieler", CameraOnPlayer, CameraText);
        Check("Nebel offen um den Spieler, Gruft dunkel", FogAt(Fog, P.GetXY()) == FogTiles[2] && FogAt(Fog, DgGuardian) == FogTiles[0]);
        var pf = FindAnyObjectByType<PathfindingScript>();
        Check("A* auf der Dungeon-Karte", pf.nodes.GetLength(0) == 40 && pf.FindPath(pf.NodeAt(new Vector2Int(DgBat.x, DgBat.y)), pf.NodeAt(new Vector2Int(DgStart.x, DgStart.y + 1))) != null);
        SnapSized("dungeon_arrival.png", 1920, 1080);

        sw.Restart();
        yield return Press(Key.W);
        yield return WaitForScene("OpenWorld");
        sw.Stop();
        durations.Add(sw.Elapsed.TotalMilliseconds);
        Check("Zurück in OpenWorld", SceneName == "OpenWorld", SceneName);
        Check("Genau ein Player", PlayerCount == 1, "Player " + PlayerCount);
        Check("Spieler neben > auf " + Coord(OwNextToStairs), P.GetXY() == OwNextToStairs && GC.GetTileValue(OwNextToStairs.x, OwNextToStairs.y) == TileValue.Player, P.GetXY().ToString());
        Check("Alle Werte gleich", PlayerValues() == values && PackValues() == pack, PlayerValues() + " | " + PackValues());
        // The camera was saved in the village, 60 tiles away: only a jump puts it on the player within one frame.
        Check("Kamera sprang auf den Spieler (kein Gleiten aus dem Dorf)", CameraOnPlayer, CameraText);
        Check("Nebel offen um den Spieler, Dorf dunkel", FogAt(Fog, P.GetXY()) == FogTiles[2] && FogAt(Fog, OwStart) == FogTiles[0]);
        Check("Lieferauftrag weiter angenommen", Delivery.state == QuestState.Accepted, Delivery.state.ToString());
        SnapSized("openworld_arrival.png", 1920, 1080);
        SnapSized("dungeon_stairs_down.png", 1920, 1080); // the stairs down next to the player (plan step 9)

        // Ten more times down and up.
        bool same = true;
        string firstDiff = "";
        for (int i = 0; i < 10; i++) {
            foreach (var leg in new[] { new { key = Key.D, scene = "Dungeon1", tile = (Func<Vector2Int>)(() => DgStart) }, new { key = Key.W, scene = "OpenWorld", tile = (Func<Vector2Int>)(() => OwNextToStairs) } }) {
                sw.Restart();
                yield return Press(leg.key);
                yield return WaitForScene(leg.scene);
                sw.Stop();
                durations.Add(sw.Elapsed.TotalMilliseconds);
                bool ok = SceneName == leg.scene && PlayerCount == 1 && P.GetXY() == leg.tile() && PlayerValues() == values && PackValues() == pack && CameraOnPlayer;
                if (!ok && same) {
                    same = false;
                    firstDiff = "Runde " + (i + 1) + " " + SceneName + " " + P.GetXY() + " Player " + PlayerCount + " " + PlayerValues() + " | " + PackValues();
                }
            }
        }
        Check("Zehnmal hin und her ohne Abweichung", same, firstDiff);
        Debug.Log("[PLAYTEST] SZENENWECHSEL " + durations.Count + " Wechsel (Tastendruck bis neue Szene läuft): min " + durations.Min().ToString("F0") + " ms, Mittel "
            + durations.Average().ToString("F0") + " ms, max " + durations.Max().ToString("F0") + " ms");
        Check("Jeder Wechsel unter 1 s", durations.Max() < 1000, "max " + durations.Max().ToString("F0") + " ms");

        // The parcel travelled down and up 11 times; the villager still takes it.
        TeleportPlayerWithCamera(OwNextToVillager);
        int xp = (int)F(P, "xp");
        yield return Press(Key.E);
        Check("Bewohner nimmt das Paket nach dem Wechsel", Delivery.state == QuestState.Done && !Has(Parcel) && DialogueBody.Contains("A parcel"), Delivery.state + ": " + DialogueBody);
        Check("50 XP gutgeschrieben", (int)F(P, "xp") == xp + 50, "xp " + F(P, "xp"));
        yield return Press(Key.E);
        yield return Press(Key.E);
        if (DialogueOpen) yield return DeclineOffer();
        Check("Fenster zu", !DialogueOpen);
    }

    // ---- SC6: death in the dungeon, restart = new run in the village ----
    private IEnumerator SC6DeathInDungeon() {
        yield return Frames(2);
        string freshValues = PlayerValues();
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return AcceptRingOffer();
        TeleportPlayerWithCamera(OwNextToTraveler);
        yield return AcceptOffer();
        Check("Beide Aufträge angenommen", TheQuest.state == QuestState.Accepted && Delivery.state == QuestState.Accepted && Has(Parcel));
        SetF(P, "level", 3);
        SetF(P, "xp", 55);
        GC.setPlayerWeopon(SwordWeapon);
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        Check("Im Dungeon, Lauf begann in OpenWorld", SceneName == "Dungeon1" && GameSession.Run.startScene == "OpenWorld", SceneName + " " + GameSession.Run.startScene);

        // One hit point left, next to a skeleton, wait a turn: the skeleton strikes.
        SetF(P, "health", 1);
        TeleportPlayerWithCamera(DgSkeleton + Vector2Int.up); // south of it: tile y counts down from the north edge
        yield return Press(Key.Space);
        Check("Tod im Dungeon: Game Over", GC.IsGameOver() && !P.GetIsAlive(), "hp " + P.GetHealth());
        var window = GameObject.FindGameObjectWithTag("GameOverWindow");
        Check("Game-Over-Fenster sichtbar", window != null && window.GetComponent<CanvasGroup>().alpha == 1f);

        FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include).RestartLevel();
        yield return WaitForScene("OpenWorld");
        yield return Frames(2);
        Check("Restart landet in OpenWorld", SceneName == "OpenWorld" && GC.getMapSize() == new Vector2Int(80, 50), SceneName);
        Check("Genau ein Player", PlayerCount == 1, "Player " + PlayerCount);
        Check("Im Dorf auf dem Start " + Coord(OwStart), P.GetXY() == OwStart, P.GetXY().ToString());
        Check("Frische Werte (Level 1, volle Leben, keine Waffe)", PlayerValues() == freshValues && (int)F(P, "level") == 1, PlayerValues() + " erwartet " + freshValues);
        Check("Leerer Pack", Pack.Entries.Count() == 0, PackValues());
        Check("Aufträge Open", TheQuest.state == QuestState.Open && Delivery.state == QuestState.Open, TheQuest.state + " / " + Delivery.state);
        Check("Neuer Lauf: nichts kopiert, Start-Szene OpenWorld", GameSession.Run.player == null && GameSession.Run.quests.Count == 0
            && GameSession.Run.startScene == "OpenWorld" && string.IsNullOrEmpty(GameSession.Run.arrivalExitId), GameSession.Run.startScene);
        Check("Kamera auf dem Spieler", CameraOnPlayer, CameraText);
        yield return Press(Key.D);
        Check("Schritt nach Osten geht", P.GetXY() == OwStart + Vector2Int.right && !GC.IsGameOver(), P.GetXY().ToString());
    }

    // Waits until the named scene runs (its Start calls done), at most 2 s.
    private IEnumerator WaitForScene(string scene) {
        float until = Time.realtimeSinceStartup + 2f;
        while ((SceneName != scene || GameObject.FindGameObjectWithTag("GameController") == null) && Time.realtimeSinceStartup < until) yield return null;
        yield return null;
    }
}
#endif
