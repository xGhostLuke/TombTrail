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
// Plan "TombTrail Fähigkeiten", step 8 (wave C): AB5 wake hint. Plays Dungeon1 with the real enemies (no abilities needed) and counts the
// two log lines of the game: GameController.WakeLine once per enemy when it wakes, GameController.WakeHintLine once per run.
// Runs only with RunWakeHint (AGENT_SCENE = Dungeon1, filter AB5), never in Run (Level1) or RunDungeon. The keys start with "T0 " for the
// same reason as AB2: AgentPlaytest.Start moves "Bat (2)" for every other prefix. The rest avoids the filters of the other runs.
public partial class AgentPlaytest {
    public static void RunWakeHint() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", DungeonScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "AB5");
        EditorSceneManager.OpenScene(DungeonScene);
        EditorApplication.isPlaying = true;
    }

    private static bool OnWakeHintRun { get { return OnDungeon && (Environment.GetEnvironmentVariable("AGENT_ONLY") ?? "") == "AB5"; } }

    private void AddWakeHintSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnWakeHintRun) return;
        d["T0 AB5 Zeile einmal je Gegner, Tipp einmal"] = AB5Once;
        d["T0 AB5 Zwei Gegner, ein Tipp, Reihenfolge"] = AB5Two;
        d["T0 AB5 Angrenzend aufgetaucht"] = AB5Adjacent;
        d["T0 AB5 Szenenwechsel und Restart"] = AB5Scenes;
    }

    private static int Ab5Count(string text, string needle) {
        int n = 0;
        for (int at = text.IndexOf(needle, StringComparison.Ordinal); at >= 0; at = text.IndexOf(needle, at + needle.Length, StringComparison.Ordinal)) n++;
        return n;
    }

    // An empty tile with exactly this walking distance (the rule of the game: Manhattan) from the player, the nearest to the first corner.
    private List<Vector2Int> Ab5Tiles(int distance) {
        var from = ToOld(P.GetXY()); // the search runs over the old tile index, the result is world tiles
        var size = GC.getMapSize();
        var found = new List<Vector2Int>();
        for (int x = Math.Max(1, from.x - distance); x <= Math.Min(size.x - 1, from.x + distance); x++) {
            for (int y = Math.Max(0, from.y - distance); y <= Math.Min(size.y - 1, from.y + distance); y++) {
                var tile = Old(x, y);
                if (Math.Abs(x - from.x) + Math.Abs(y - from.y) == distance && GC.IsValidTile(tile.x, tile.y) && GC.GetTileValue(tile.x, tile.y) == TileValue.Empty) found.Add(tile);
            }
        }
        return found;
    }

    // Free tiles at the largest distance within the viewing distance of this enemy that has at least three of them.
    private List<Vector2Int> Ab5Spots(EnemyController e) {
        for (int d = e.GetViewingDistance(); d >= 2; d--) {
            var tiles = Ab5Tiles(d);
            if (tiles.Count >= 3) return tiles;
        }
        return new List<Vector2Int>();
    }

    private EnemyController Ab5At(Vector2Int tile) {
        return FindObjectsByType<EnemyController>().First(e => e.GetXY() == tile);
    }

    private IEnumerator AB5Setup() {
        yield return Frames(2);
        SetPlayerHealth(500, 500);
        Check("AB5 Start: Lauf ohne Tipp, acht Gegner, alle schlafen", !GameSession.Run.wakeHintShown && FindObjectsByType<EnemyController>().Length == 8
            && FindObjectsByType<EnemyController>().All(e => !e.IsAwake) && !GC.AnyEnemyAwake(), "Tipp " + GameSession.Run.wakeHintShown);
    }

    // ---- one enemy: line once at the change asleep -> awake, the tip once, nothing in the following rounds ----
    private IEnumerator AB5Once() {
        yield return AB5Setup();
        var skel = Ab5At(DgSkeleton);
        string mark = LogMark();
        yield return Press(Key.Space);
        yield return Press(Key.Space);
        Check("Weit weg: zwei Runden, keine Wach-Zeile, kein Tipp, Gegner schläft", Ab5Count(LogSince(mark), GameController.WakeLine) == 0 && Ab5Count(LogSince(mark), GameController.WakeHintLine) == 0
            && !skel.IsAwake && !GameSession.Run.wakeHintShown, LogSince(mark));

        int view = skel.GetViewingDistance();
        // One tile beyond the viewing distance is still asleep: the same boundary as GameController.AnyEnemyAwake.
        var beyond = Ab5Tiles(view + 1);
        MoveEnemy(skel, beyond[0]);
        mark = LogMark();
        yield return Press(Key.Space);
        Check("Sichtweite + 1: keine Zeile, Gegner schläft, nicht wach nach der Regel", !skel.IsAwake && Ab5Count(LogSince(mark), GameController.WakeLine) == 0 && !GC.AnyEnemyAwake(), LogSince(mark));
        var at = Ab5Tiles(view);
        Check("Ein freies Feld genau auf Sichtweite " + view, at.Count > 0, "Felder " + at.Count);
        MoveEnemy(skel, at[0]);
        Check("Auf Sichtweite: wach nach der Regel des Spiels, Zustand noch schlafend (bis zur Runde)", GC.AnyEnemyAwake() && !skel.IsAwake);
        mark = LogMark();
        yield return Press(Key.Space);
        string log = LogSince(mark);
        Check("Runde auf Sichtweite: Gegner wach", skel.IsAwake);
        Check("Genau eine Wach-Zeile 'Something in the dark turns toward your warmth.'", GameController.WakeLine == "Something in the dark turns toward your warmth." && Ab5Count(log, GameController.WakeLine) == 1, log);
        Check("Genau ein Tipp 'Let them come to you. Strike first, while they still walk.'", GameController.WakeHintLine == "Let them come to you. Strike first, while they still walk." && Ab5Count(log, GameController.WakeHintLine) == 1, log);
        Check("Tipp direkt nach der Zeile (Zeile, Tipp)", log.IndexOf(GameController.WakeLine, StringComparison.Ordinal) >= 0
            && log.IndexOf(GameController.WakeLine, StringComparison.Ordinal) < log.IndexOf(GameController.WakeHintLine, StringComparison.Ordinal), log);
        Check("RunState.wakeHintShown gesetzt", GameSession.Run.wakeHintShown);

        // The following rounds (it walks towards the player, then stands next to it and strikes): no second line.
        mark = LogMark();
        for (int i = 0; i < 6 && P.GetHealth() > 0; i++) yield return Press(Key.Space);
        log = LogSince(mark);
        Check("Sechs weitere Runden, Gegner bleibt wach: keine neue Zeile, kein neuer Tipp", Ab5Count(log, GameController.WakeLine) == 0 && Ab5Count(log, GameController.WakeHintLine) == 0 && skel.IsAwake, log);

        // Asleep again (the player is far: the enemy is put back) and awake again: the same enemy does not announce itself twice.
        MoveEnemy(skel, DgSkeleton);
        mark = LogMark();
        yield return Press(Key.Space);
        Check("Zurück in der Ferne: Gegner schläft wieder, keine Zeile", !skel.IsAwake && Ab5Count(LogSince(mark), GameController.WakeLine) == 0, LogSince(mark));
        at = Ab5Tiles(view);
        MoveEnemy(skel, at[0]);
        yield return Press(Key.Space);
        log = LogSince(mark);
        Check("Wieder in Sichtweite: wach, aber dieselbe Zeile nicht noch einmal (einmal je Gegnerobjekt)", skel.IsAwake && Ab5Count(log, GameController.WakeLine) == 0 && Ab5Count(log, GameController.WakeHintLine) == 0, log);
    }

    // ---- two enemies in the same round: two lines, one tip, in this order ----
    private IEnumerator AB5Two() {
        yield return AB5Setup();
        var skel = Ab5At(DgSkeleton);
        var bat = Ab5At(DgBat);
        var s = Ab5Spots(skel);
        var b = Ab5Spots(bat);
        Check("Felder für beide in Sichtweite", s.Count > 0 && b.Count > 1, s.Count + "/" + b.Count);
        MoveEnemy(skel, s[0]);
        MoveEnemy(bat, b.First(t => t != s[0]));
        string mark = LogMark();
        yield return Press(Key.Space);
        string log = LogSince(mark);
        Check("Beide wach", skel.IsAwake && bat.IsAwake);
        Check("Zwei Wach-Zeilen, ein Tipp", Ab5Count(log, GameController.WakeLine) == 2 && Ab5Count(log, GameController.WakeHintLine) == 1, log);
        int first = log.IndexOf(GameController.WakeLine, StringComparison.Ordinal);
        int tip = log.IndexOf(GameController.WakeHintLine, StringComparison.Ordinal);
        int second = log.IndexOf(GameController.WakeLine, first + 1, StringComparison.Ordinal);
        Check("Reihenfolge: Zeile, Tipp, Zeile (der Tipp nach der ersten Zeile des Laufs)", first >= 0 && first < tip && tip < second, log);

        // A third enemy later: its line, no second tip.
        var other = FindObjectsByType<EnemyController>().First(e => e != skel && e != bat && !e.IsAwake);
        var o = Ab5Spots(other).Where(t => t != skel.GetXY() && t != bat.GetXY()).ToList();
        MoveEnemy(other, o[0]);
        mark = LogMark();
        yield return Press(Key.Space);
        log = LogSince(mark);
        Check("Dritter Gegner später: seine Zeile, kein zweiter Tipp", other.IsAwake && Ab5Count(log, GameController.WakeLine) == 1 && Ab5Count(log, GameController.WakeHintLine) == 0, log);
    }

    // ---- an enemy that shows up next to the player counts as awake ----
    private IEnumerator AB5Adjacent() {
        yield return AB5Setup();
        var skel = Ab5At(DgSkeleton);
        SkeletonAdjacent(skel);
        Check("Angrenzend: nach der Regel des Spiels wach, Zustand noch schlafend", GC.AnyEnemyAwake() && !skel.IsAwake);
        int hp = P.GetHealth();
        string mark = LogMark();
        yield return Press(Key.Space);
        string log = LogSince(mark);
        Check("Angrenzend: wach, Zeile einmal, Tipp einmal", skel.IsAwake && Ab5Count(log, GameController.WakeLine) == 1 && Ab5Count(log, GameController.WakeHintLine) == 1, log);
        Check("Angrenzend: das Skelett schlägt in derselben Runde zu, die Zeile steht vor dem Treffer", P.GetHealth() < hp
            && log.IndexOf(GameController.WakeLine, StringComparison.Ordinal) < log.IndexOf("Skeleton attacked", StringComparison.Ordinal), "Leben " + hp + " -> " + P.GetHealth() + " " + log);
        mark = LogMark();
        yield return Press(Key.Space);
        Check("Nächste Runde im Nahkampf: keine neue Zeile", Ab5Count(LogSince(mark), GameController.WakeLine) == 0 && Ab5Count(LogSince(mark), GameController.WakeHintLine) == 0, LogSince(mark));
    }

    private void SkeletonAdjacent(EnemyController e) {
        var beside = FreeNeighbour(P.GetXY());
        MoveEnemy(e, beside.Value);
    }

    // ---- Dungeon1 -> OpenWorld -> Dungeon1: no second tip, but fresh enemies announce themselves; restart: the tip is back ----
    private IEnumerator AB5Scenes() {
        yield return AB5Setup();
        var skel = Ab5At(DgSkeleton);
        SkeletonAdjacent(skel);
        string mark = LogMark();
        yield return Press(Key.Space);
        Check("Vor dem Wechsel: Zeile und Tipp da, wakeHintShown", Ab5Count(LogSince(mark), GameController.WakeLine) == 1 && Ab5Count(LogSince(mark), GameController.WakeHintLine) == 1 && GameSession.Run.wakeHintShown, LogSince(mark));
        MoveEnemy(skel, DgSkeleton);

        yield return Press(Key.W);
        yield return WaitForScene("OpenWorld");
        Check("Treppe hoch: in OpenWorld", SceneName == "OpenWorld" && PlayerCount == 1, SceneName);
        Check("In OpenWorld: Tipp bleibt vermerkt", GameSession.Run.wakeHintShown);
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        Check("Treppe runter: wieder in Dungeon1", SceneName == "Dungeon1" && PlayerCount == 1, SceneName);
        SetPlayerHealth(500, 500);
        Check("Zweiter Besuch: Tipp noch vermerkt, neue Gegner schlafen", GameSession.Run.wakeHintShown && FindObjectsByType<EnemyController>().All(e => !e.IsAwake) && !GC.AnyEnemyAwake());
        skel = Ab5At(DgSkeleton);
        SkeletonAdjacent(skel);
        mark = LogMark();
        yield return Press(Key.Space);
        string log = LogSince(mark);
        Check("Zweiter Besuch: der neue Gegner meldet sich (Zeile einmal), kein zweiter Tipp", skel.IsAwake && Ab5Count(log, GameController.WakeLine) == 1 && Ab5Count(log, GameController.WakeHintLine) == 0, log);

        // Restart after Game Over: a new run, the tip comes again.
        P.AdjustHealth(-9999);
        Check("Tod: Game Over", GC.IsGameOver());
        FindAnyObjectByType<GameOverWindowScript>(FindObjectsInactive.Include).RestartLevel();
        yield return Frames(6);
        yield return WaitForScene("Dungeon1");
        Check("Restart: Dungeon1, neuer Lauf ohne Tipp", SceneName == "Dungeon1" && PlayerCount == 1 && !GameSession.Run.wakeHintShown, SceneName + " Tipp " + GameSession.Run.wakeHintShown);
        SetPlayerHealth(500, 500);
        skel = Ab5At(DgSkeleton);
        SkeletonAdjacent(skel);
        mark = LogMark();
        yield return Press(Key.Space);
        log = LogSince(mark);
        Check("Nach Restart: Zeile und Tipp wieder", skel.IsAwake && Ab5Count(log, GameController.WakeLine) == 1 && Ab5Count(log, GameController.WakeHintLine) == 1 && GameSession.Run.wakeHintShown, log);
    }
}
#endif
