#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using Scripts;

using UnityEngine;
using UnityEngine.InputSystem;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Faehigkeiten", step 6 (wave A): DG6, a whole run through Dungeon1 with a bot (run O-2026-12-01-b).
//
// Own Unity run RunAbilities (watchdog 300 s per run). If the nine variants do not fit, RunAbilities plays the "DG6a" keys and
// RunAbilities2 the "DG6b" keys (see Dg6Only*). Scenes: OpenWorld -> stairs (the player is put next to them, the real scene change
// does the rest) -> Dungeon1. Registered only when AGENT_SCENE is OpenWorld AND AGENT_ONLY starts with "DG6", so RunOpenWorld ("OW"),
// RunSession ("SC,ST1,ST7"), RunStory, RunDungeon (Dungeon1) and Run (Level1) never pull the scenarios in. The keys start with "DG",
// so AgentPlaytest.Start does not move "Bat (2)" (there is none in OpenWorld).
//
// The player: level 2, 60 maximum, Broken Sword (damage 15), the arrival health set AFTER the arrival in Dungeon1, level-up switched
// off (xpToNextLevel very high), all eight enemies of the dungeon alive and hostile. Goal: The Tallyman dead.
//
// Equipment per variant:
//  - "ohne"  : no abilities. No PlayerAbilities is attached; if the scene already has one (after step 7), it is switched off
//              (enabled=false) and the bot never calls it. Brace can then never be charged: Run.guardCharged is checked at the end.
//  - others  : the existing PlayerAbilities component is used (after step 7), else one is attached; Tree = Assets/Abilities/SkillTree.asset.
//              Brace is the start ability (the tree grants it). One more ability = one skill point (AddSkillPoint) + Learn(node).
//
// Bot "vorsichtig" (rules in priority order, the plan's list):
//  1. health <= 12, below the maximum, Field Dressing ready                       -> Field Dressing
//  2. an enemy is awake (GameController.AnyEnemyAwake), Brace ready, no charge     -> Brace
//  3. health <= 30, below the maximum, no enemy adjacent, Field Dressing ready     -> Field Dressing
//  4. an enemy is adjacent, Hilt Strike ready and the target has more life than one normal blow does (the simulation's stun rule;
//     a Hilt Strike on an enemy that dies to one blow anyway would only cost a turn)  -> Hilt Strike on it
//  5. an enemy is adjacent                                                          -> normal attack (real left click)
//  6. an enemy is awake but not adjacent                                            -> wait (Space)
//  7. nobody is awake                                                               -> one step on the shortest path to The Tallyman
// Target choice of rules 4 and 5: the adjacent enemy with the least life (as the simulation). Rule 7 goes to The Tallyman directly and
// fights what stands in the way or comes along, exactly as tally_sim.py does (static BFS in the order (0,1),(1,0),(0,-1),(-1,0), the
// next tile occupied by a living enemy = wait). That is what the diagnosis table measured, so the numbers are comparable.
// Two additions that the list does not contain: (a) stall breaker: an enemy can be "awake" (distance <= sight) and still never move
// (its A* path is too long), so after 8 waits in a row in which the nearest awake enemy did not come closer, one step is taken
// (counted, logged as "Schritt trotz wach"); (b) the abort: 600 turns without progress (no enemy lost life, the path to The Tallyman
// not shorter than ever before) end the variant with a clear message.
// Bot "hinlaufen": the same without rule 6 (it never waits, it walks on; Brace and healing as above).
public partial class AgentPlaytest {
    // The key filters of the two runs. "DG6" = both halves; split here if the 300 s watchdog is too short.
    private const string Dg6OnlyAll = "DG6";
    private const string Dg6OnlyB = "DG6b";

    public static void RunAbilities() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", Dg6OnlyAll);
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(OpenWorldScene);
        UnityEditor.EditorApplication.isPlaying = true;
    }

    public static void RunAbilities2() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", Dg6OnlyB);
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(OpenWorldScene);
        UnityEditor.EditorApplication.isPlaying = true;
    }

    private static bool OnFullRun { get { return OnOpenWorld && (Environment.GetEnvironmentVariable("AGENT_ONLY") ?? "").StartsWith("DG6"); } }

    private class Dg6Spec {
        public string key, label;
        public int arrival;
        public bool brace, dressing, hilt;   // abilities the bot owns and uses
        public bool careful = true;          // false = "hinlaufen"
        public bool levelUp;                 // real level-up allowed (xp just below the threshold)
        public bool hiltWithStun;            // counter-test: a run-time copy of the tree whose Hilt Strike also stuns 2 turns (the plan's value)
        public bool? expectWin;              // null = INFO only
    }

    private void AddFullRunSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnFullRun) return;
        var specs = new[] {
            new Dg6Spec { key = "DG6a ohne Fähigkeiten 20", label = "vorsichtig ohne Fähigkeiten", arrival = 20, expectWin = false },
            new Dg6Spec { key = "DG6a ohne Fähigkeiten 40", label = "vorsichtig ohne Fähigkeiten", arrival = 40, expectWin = false },
            new Dg6Spec { key = "DG6a Brace + Field Dressing 20", label = "vorsichtig Brace + Field Dressing", arrival = 20, brace = true, dressing = true, expectWin = true },
            new Dg6Spec { key = "DG6a Brace + Field Dressing 40", label = "vorsichtig Brace + Field Dressing", arrival = 40, brace = true, dressing = true, expectWin = true },
            new Dg6Spec { key = "DG6a nur Brace 20", label = "vorsichtig nur Brace", arrival = 20, brace = true, expectWin = true },
            new Dg6Spec { key = "DG6b Brace + Hilt Strike 20", label = "vorsichtig Brace + Hilt Strike", arrival = 20, brace = true, hilt = true, expectWin = true },
            new Dg6Spec { key = "DG6b INFO Hilt Strike mit Stun (Plan-Soll, Laufzeitkopie) 20", label = "vorsichtig Brace + Hilt Strike mit Stun (Laufzeitkopie)", arrival = 20, brace = true, hilt = true, hiltWithStun = true },
            new Dg6Spec { key = "DG6b INFO hinlaufen Brace + Field Dressing 20", label = "hinlaufen Brace + Field Dressing", arrival = 20, brace = true, dressing = true, careful = false },
            new Dg6Spec { key = "DG6b INFO hinlaufen Brace + Field Dressing 40", label = "hinlaufen Brace + Field Dressing", arrival = 40, brace = true, dressing = true, careful = false },
            new Dg6Spec { key = "DG6b INFO Level-Up vorsichtig Brace + Field Dressing 20", label = "vorsichtig mit Level-Up Brace + Field Dressing", arrival = 20, brace = true, dressing = true, levelUp = true },
        };
        foreach (var s in specs) {
            var spec = s;
            d[spec.key] = () => Dg6Run(spec);
        }
    }

    private class Dg6Result {
        public bool won, aborted;
        public int rest, turns, braces, dressings, hilts, hits, waits, steps, stallSteps, refused, levelUps;
        public string cause = "", lastPre = "", lastAct = "";
    }

    private int dg6Round0;

    // ---- one variant ----
    private IEnumerator Dg6Run(Dg6Spec s) {
        string t = "DG6 " + s.label + " " + s.arrival + ": ";
        yield return Frames(2);

        // Down the real stairs: put the player next to them, one key press, the scene change does the rest.
        Check(t + "Start in OpenWorld", SceneName == "OpenWorld", SceneName);
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        var enemies = FindObjectsByType<EnemyController>();
        var tally = enemies.FirstOrDefault(e => e.GetEntityName() == "The Tallyman");
        Check(t + "Dungeon1 über die Treppe, ein Player, 8 Gegner, Tallyman da", SceneName == "Dungeon1" && PlayerCount == 1 && enemies.Length == 8 && tally != null && P.GetXY() == DgStart,
            SceneName + " Player " + PlayerCount + " Gegner " + enemies.Length + " " + P.GetXY());
        if (tally == null || SceneName != "Dungeon1") yield break;

        // The player, after the arrival: level 2, 60 maximum, Broken Sword, arrival health, level-up off (or just below the threshold).
        SetF(P, "level", 2);
        SetF(P, "maxHealth", 60);
        SetF(P, "health", s.arrival);
        SetF(P, "xpToNextLevel", s.levelUp ? 200 : 1000000);
        SetF(P, "xp", s.levelUp ? 190 : 0);
        GC.setPlayerWeopon(SwordWeapon);
        GameSession.Run.skillPoints = 0;
        Check(t + "Spieler Stufe 2, 60 max, Ankunft " + s.arrival + ", Schaden 15", P.GetMaxHealth() == 60 && P.GetHealth() == s.arrival && P.GetAttackDamage() == 15 && (int)F(P, "level") == 2,
            "hp " + P.GetHealth() + "/" + P.GetMaxHealth() + " dmg " + P.GetAttackDamage());

        // The abilities.
        var tree = Asset<SkillTreeDefinition>("Assets/Abilities/SkillTree.asset");
        PlayerAbilities ab = P.GetComponent<PlayerAbilities>();
        bool wired = ab != null;
        AbilityDefinition brace = tree != null ? tree.FindAbility("brace") : null;
        AbilityDefinition dressing = tree != null ? tree.FindAbility("field_dressing") : null;
        AbilityDefinition hilt = tree != null ? tree.FindAbility("hilt_strike") : null;
        Check(t + "SkillTree-Asset mit Brace, Field Dressing, Hilt Strike", tree != null && brace != null && dressing != null && hilt != null);
        if (tree == null || brace == null || dressing == null || hilt == null) yield break;
        if (s.hilt) {
            // The plan: "5 Schaden, Gegner setzt 2 Züge aus". The asset is read, never changed.
            bool assetStuns = hilt.effects.Any(e => e.kind == AbilityEffectKind.Stun && e.amount > 0);
            string effectsText = string.Join(", ", hilt.effects.Select(e => e.kind + " " + e.amount));
            if (!s.hiltWithStun) Check(t + "Hilt-Strike-Asset: 5 Schaden und Stun 2 (Plan)", assetStuns && hilt.effects.Any(e => e.kind == AbilityEffectKind.Damage && e.amount == 5), "Wirkungen im Asset: " + effectsText);
            else {
                // Counter-test: copy the tree and the ability at run time, add the missing Stun 2, leave the assets alone.
                var treeCopy = Instantiate(tree);
                var hiltCopy = Instantiate(hilt);
                if (!assetStuns) hiltCopy.effects.Add(new AbilityEffect { kind = AbilityEffectKind.Stun, amount = 2 });
                foreach (var node in treeCopy.AllNodes()) {
                    if (node.ability == hilt) node.ability = hiltCopy;
                    for (int i = 0; i < node.requires.Count; i++) if (node.requires[i] == hilt) node.requires[i] = hiltCopy;
                }
                tree = treeCopy;
                hilt = hiltCopy;
                Check(t + "Laufzeitkopie: Hilt Strike mit Schaden 5 und Stun 2, Asset unverändert", hilt.effects.Any(e => e.kind == AbilityEffectKind.Stun && e.amount == 2) && tree.FindAbility("hilt_strike") == hiltCopy, "Wirkungen der Kopie: " + string.Join(", ", hilt.effects.Select(e => e.kind + " " + e.amount)));
            }
        }
        if (!s.brace) {
            // "ohne": nothing attached; a wired component (after step 7) is switched off and the bot never uses it.
            if (ab != null) ab.enabled = false;
            ab = null;
        } else {
            if (ab == null) ab = P.gameObject.AddComponent<PlayerAbilities>();
            if (ab.Tree != tree) ab.Tree = tree;
            Check(t + "Brace ist Start-Fähigkeit, sonst nichts gelernt, keine Punkte", ab.IsLearned(brace) && !ab.IsLearned(dressing) && !ab.IsLearned(hilt) && ab.SkillPoints == 0,
                "Punkte " + ab.SkillPoints + " (Komponente " + (wired ? "aus der Szene" : "angehängt") + ")");
            if (s.dressing) {
                ab.AddSkillPoint();
                Check(t + "Field Dressing gelernt (ein Skillpunkt)", ab.Learn(tree.FindNode(dressing)) && ab.IsLearned(dressing) && ab.SkillPoints == 0);
            }
            if (s.hilt) {
                ab.AddSkillPoint();
                Check(t + "Hilt Strike gelernt (ein Skillpunkt)", ab.Learn(tree.FindNode(hilt)) && ab.IsLearned(hilt) && ab.SkillPoints == 0);
            }
        }
        Check(t + "Start: nichts wach, alle Gegner feindlich, Brace bereit", !GC.AnyEnemyAwake() && enemies.All(e => e.getStatus() == EntityStatus.Hostile && e.GetIsAlive())
            && (ab == null || ab.CanUse(brace, out string _)) && !GameSession.Run.guardCharged);

        // The fight.
        var r = new Dg6Result();
        yield return Dg6Bot(s, ab, brace, dressing, hilt, tally, r);

        string outcome = r.won ? "Sieg" : r.aborted ? "abgebrochen (" + r.cause + ")" : "tot (" + r.cause + ")";
        Debug.Log("[PLAYTEST] KAMPF DG6 " + s.label + ": Ankunft " + s.arrival + ", Rest " + r.rest + ", Züge " + r.turns + ", Ausgang " + outcome);
        Debug.Log("[PLAYTEST] DG6-Zählung " + s.label + " " + s.arrival + ": Brace " + r.braces + ", Field Dressing " + r.dressings + ", Hilt Strike " + r.hilts + ", Schläge " + r.hits
            + ", Wartezüge " + r.waits + ", Schritte " + r.steps + " (davon trotz wach " + r.stallSteps + "), abgelehnte Fähigkeiten " + r.refused + ", Level-Ups " + r.levelUps);
        Debug.Log("[PLAYTEST] DG6 Laufzeit " + s.label + " " + s.arrival + ": " + (Time.realtimeSinceStartup - startedAt).ToString("F0") + " s seit Start des Laufs (Watchdog 300 s)");
        Check(t + "Bot lief ohne Abbruch zu Ende", !r.aborted, r.cause);
        Check(t + "Keine Fähigkeit abgelehnt (Bot prüft vorher)", r.refused == 0, r.refused.ToString());
        if (!s.brace) Check(t + "ohne Fähigkeiten: nichts benutzt, Brace nie geladen", !GameSession.Run.guardCharged && r.braces == 0 && r.dressings == 0 && r.hilts == 0);
        if (s.expectWin == true) Check(t + "gewinnt (Tallyman tot, Spieler lebt)", r.won && r.rest > 0, outcome + " Rest " + r.rest);
        else if (s.expectWin == false) Check(t + "stirbt (Diagnose bestätigt)", !r.won && !r.aborted && r.rest == 0, outcome + " Rest " + r.rest);
        else Debug.Log("[PLAYTEST] INFO DG6 " + s.label + " " + s.arrival + ": " + (r.won ? "Sieg, Rest " + r.rest : r.aborted ? outcome : "tot, " + r.cause) + " nach " + r.turns + " Zügen");
    }

    private int dg6Marks;
    private bool dg6BraceSnapped;

    // The log is a rolling text: a unique line marks the spot, what came after it is what this turn wrote (own copy of the AB2 helper).
    private string Dg6LogMark() {
        string mark = "[dg6 " + (++dg6Marks) + "]";
        GC.infoTab.StandardLogMessage(mark);
        return mark;
    }

    private string Dg6LogSince(string mark) {
        string now = LogText;
        int at = now.LastIndexOf(mark, StringComparison.Ordinal);
        string text = at < 0 ? now : now.Substring(at + mark.Length);
        return string.Join(" / ", text.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
    }

    private string Dg6Name(EnemyController e) { return e.GetEntityName() + e.GetXY() + " " + e.GetHealth() + "hp"; }

    private string Dg6BraceState(PlayerAbilities ab, AbilityDefinition brace, bool owns) {
        if (!owns || ab == null) return "-";
        if (GameSession.Run.guardCharged) return "geladen";
        int cd = ab.GetRemainingCooldown(brace);
        return cd > 0 ? "CD " + cd : "bereit";
    }

    private void Dg6CameraOnPlayer() {
        var cam = Camera.main;
        cam.transform.position = new Vector3(P.transform.position.x, P.transform.position.y, cam.transform.position.z);
    }

    // The simulation's BFS (tally_sim.py): static, 4 neighbours in the order (0,1),(1,0),(0,-1),(-1,0), stops when the goal is taken
    // from the queue. Obstacles and the stairs do not count as walkable. Returns the steps without the start, null if no way.
    private List<Vector2Int> Dg6Bfs(Vector2Int start, Vector2Int goal) {
        var exits = new HashSet<Vector2Int>(FindObjectsByType<SceneExit>().Select(e => e.GetXY()));
        var dirs = new[] { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };
        var prev = new Dictionary<Vector2Int, Vector2Int>();
        var q = new Queue<Vector2Int>();
        prev[start] = start;
        q.Enqueue(start);
        while (q.Count > 0) {
            var c = q.Dequeue();
            if (c == goal) break;
            foreach (var dir in dirs) {
                var n = c + dir;
                if (prev.ContainsKey(n) || !GC.IsValidTile(n.x, n.y) || GC.GetTileValue(n.x, n.y) == TileValue.Obstacle || exits.Contains(n)) continue;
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

    private IEnumerator Dg6Bot(Dg6Spec s, PlayerAbilities ab, AbilityDefinition brace, AbilityDefinition dressing, AbilityDefinition hilt, EnemyController tally, Dg6Result r) {
        string tag = "DG6 " + s.label + " " + s.arrival + " ";
        dg6Round0 = GC.GetRoundNumber();
        int waitStreak = 0, noProgress = 0, bestPath = int.MaxValue, lastHpSum = int.MaxValue, lastNearest = int.MaxValue, lastLevel = (int)F(P, "level");
        int iter = 0;
        for (; iter < 1500 && P.GetIsAlive() && !GC.IsGameOver() && tally.GetIsAlive(); iter++) {
            Dg6CameraOnPlayer();
            var me = P.GetXY();
            int hp = P.GetHealth(), max = P.GetMaxHealth();
            var foes = FindObjectsByType<EnemyController>().Where(e => e.GetIsAlive() && e.getStatus() == EntityStatus.Hostile).ToList();
            var adj = foes.Where(e => GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y) == 1).OrderBy(e => e.GetHealth()).ToList();
            bool awake = GC.AnyEnemyAwake();
            bool charged = GameSession.Run.guardCharged;
            bool braceReady = s.brace && ab != null && !charged && ab.CanUse(brace, out string _);
            bool dressReady = s.dressing && ab != null && ab.CanUse(dressing, out string _);
            bool hiltReady = s.hilt && ab != null && ab.CanUse(hilt, out string _);
            int nearestAwake = foes.Where(e => GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y) <= e.GetViewingDistance())
                .Select(e => GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y)).DefaultIfEmpty(int.MaxValue).Min();
            string pre = "hp " + hp + "/" + max + " @" + me + " Brace " + Dg6BraceState(ab, brace, s.brace)
                + (s.dressing ? " FD " + (dressReady ? "bereit" : "CD " + ab.GetRemainingCooldown(dressing)) : "")
                + (s.hilt ? " HS " + (hiltReady ? "bereit" : "CD " + ab.GetRemainingCooldown(hilt)) : "")
                + " wach " + (awake ? "ja" : "nein") + " anliegend [" + string.Join(", ", adj.Select(Dg6Name)) + "]";
            int round = GC.GetRoundNumber();
            string post = "";
            string mark = Dg6LogMark();

            // The decision (the plan's list). A refused ability falls through to the next rule, never to an endless loop.
            bool done = false;
            string act = "";
            if (!done && dressReady && hp <= 12 && hp < max) {
                act = "Field Dressing";
                done = true;
                if (ab.TryUse(dressing, null)) r.dressings++; else { r.refused++; done = false; }
            }
            if (!done && braceReady && awake) {
                act = "Brace";
                done = true;
                if (ab.TryUse(brace, null)) r.braces++; else { r.refused++; done = false; }
                if (done && !dg6BraceSnapped && Environment.GetEnvironmentVariable("AGENT_SNAP_DIR") != null) {
                    // Step 7 picture: the held charge ("HELD") on the bar of the wired scene, in the real dungeon, once per run.
                    yield return Frames(3);
                    if (GameSession.Run.guardCharged) {
                        dg6BraceSnapped = true;
                        Snap("dungeon_brace.png");
                    }
                }
            }
            if (!done && dressReady && hp <= 30 && hp < max && adj.Count == 0) {
                act = "Field Dressing";
                done = true;
                if (ab.TryUse(dressing, null)) r.dressings++; else { r.refused++; done = false; }
            }
            if (!done && adj.Count > 0 && hiltReady && adj[0].GetHealth() > P.GetAttackDamage()) {
                act = "Hilt Strike auf " + adj[0].GetEntityName() + adj[0].GetXY();
                done = true;
                if (ab.TryUse(hilt, adj[0])) r.hilts++; else { r.refused++; done = false; }
            }
            if (done) {
                yield return Frames(1);
                waitStreak = 0;
            } else if (adj.Count > 0) {
                var target = adj[0];
                act = "Schlag auf " + target.GetEntityName() + target.GetXY();
                yield return Click(target.GetXY());
                r.hits++;
                waitStreak = 0;
            } else if (s.careful && awake && waitStreak < 8) {
                act = "warten";
                yield return Press(Key.Space);
                r.waits++;
                // The wait only counts towards the stall breaker while the nearest awake enemy does not come closer.
                waitStreak = nearestAwake < lastNearest ? 0 : waitStreak + 1;
            } else {
                var path = Dg6Bfs(me, tally.GetXY());
                if (path == null || path.Count == 0 || foes.Any(e => e.GetXY() == path[0])) {
                    act = "warten (Weg blockiert)";
                    yield return Press(Key.Space);
                    r.waits++;
                } else {
                    bool stall = s.careful && awake;
                    act = (stall ? "Schritt trotz wach " : "Schritt ") + path[0];
                    yield return Press(KeyTowards(me, path[0]));
                    r.steps++;
                    if (stall) { r.stallSteps++; waitStreak = 0; }
                    if (path.Count < bestPath) { bestPath = path.Count; noProgress = 0; }
                }
            }
            lastNearest = nearestAwake;

            string turnLog = Dg6LogSince(mark);
            string stuns = string.Join(",", adj.Select(e => e.GetEntityName() + e.GetXY() + " Betäubung " + e.StunnedTurns));
            r.lastPre = pre;
            r.lastAct = act;
            int hpAfter = P.GetHealth();
            int hpSum = FindObjectsByType<EnemyController>().Where(e => e.GetIsAlive()).Sum(e => e.GetHealth());
            if (hpSum < lastHpSum) noProgress = 0; else noProgress++;
            lastHpSum = hpSum;
            if ((int)F(P, "level") > lastLevel) {
                r.levelUps += (int)F(P, "level") - lastLevel;
                lastLevel = (int)F(P, "level");
                post += " LEVEL-UP -> " + lastLevel + " (" + P.GetHealth() + "/" + P.GetMaxHealth() + ")";
            }
            int roundNow = GC.GetRoundNumber();
            Debug.Log("[PLAYTEST] DG6-Zug " + tag + "Z" + (roundNow - dg6Round0) + " " + pre + " -> " + act + " | hp danach " + hpAfter + (roundNow == round ? " (kein Zug verbraucht)" : "") + post
                + (stuns.Length > 0 ? " | danach: " + stuns : "") + " | Log: " + turnLog);

            if (noProgress >= 600) {
                r.aborted = true;
                r.cause = "600 Züge ohne Fortschritt, Bot festgelaufen bei " + P.GetXY() + ", kürzester Weg zum Tallyman bisher " + (bestPath == int.MaxValue ? "?" : bestPath.ToString());
                Debug.Log("[PLAYTEST] DG6 ABBRUCH " + tag + r.cause);
                break;
            }
        }
        if (!r.aborted && iter >= 1500 && P.GetIsAlive() && tally.GetIsAlive()) {
            r.aborted = true;
            r.cause = "1500 Bot-Schritte erreicht, Tallyman lebt";
            Debug.Log("[PLAYTEST] DG6 ABBRUCH " + tag + r.cause);
        }
        r.turns = GC.GetRoundNumber() - dg6Round0;
        r.won = !r.aborted && !tally.GetIsAlive() && P.GetIsAlive();
        r.rest = P.GetIsAlive() ? P.GetHealth() : 0;
        if (!r.won && !r.aborted) {
            var me = P.GetXY();
            var near = FindObjectsByType<EnemyController>().Where(e => e.GetIsAlive() && GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y) <= 1).Select(Dg6Name).ToList();
            var logLines = LogText.Replace("\r", "").Split('\n').Where(l => l.Length > 0).Reverse().Take(3).Reverse().ToList();
            r.cause = "Zug " + r.turns + " bei " + me + ", anliegend [" + string.Join(", ", near) + "], letzte Entscheidung: " + r.lastAct + " bei " + r.lastPre + ", Log: " + string.Join(" / ", logLines);
        }
    }
}
#endif
