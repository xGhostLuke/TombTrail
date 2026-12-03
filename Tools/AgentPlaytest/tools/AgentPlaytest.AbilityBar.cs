#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

using Scripts;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Faehigkeiten", step 3 (wave A): AB3 ability bar, keys 1 to 4, aiming. Owned by that step only.
// The abilities are built at run time (CreateInstance, like AB1), the player gets an AbilityProbe, the bar comes from the prefab
// into the Canvas of OpenWorld (step 7 wires the real one). TryUse is not virtual: the calls are counted in the bar
// (UseAttempts, LastAttemptAbility, LastAttemptTarget); the turn cost and the effect are only checked when TryUse is real
// (the first use spends a round).
// The scenario keys start with "IN3": AgentPlaytest.cs moves "Bat (2)" for every other prefix, which OpenWorld does not have.
public partial class AgentPlaytest {
    private const string AbilityBarPrefab = "Assets/Prefabs/UI/AbilityBar.prefab";
    private const int AbDamage = 3;

    private AbilityDefinition abBrace, abHilt, abDressing, abRattle, abPassive, abFifth;
    private SkillTreeDefinition abTree;
    private AbilityProbe abProbe;
    private AbilityBarScript abBar;
    private bool abWiredHadComponent;
    private bool abBarFromScene;
    private Vector2Int abSpot;
    private bool abTryUseReal = true;

    // Own entry point, like RunAbilityData: only this scenario family, in OpenWorld.
    public static void RunAbilityBar() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "AB3");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private void AddAbilityBarSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnOpenWorld) return;
        d["IN3 AB3 Leiste Anzeige"] = AB3Display;
        d["IN3 AB3 Leiste Benutzen"] = AB3Use;
        d["IN3 AB3 Leiste Zielwahl"] = AB3Aim;
        d["IN3 AB3 Leiste Sperren"] = AB3Block;
    }

    // ---- helpers ----
    private int AbRound { get { return (int)F(GC, "roundNumber"); } }

    private void AbInfo(string text) { Debug.Log("[PLAYTEST] INFO " + text); }

    private bool AbOpen(Vector2Int t) {
        var size = GC.getMapSize();
        var o = ToOld(t); // the margins were written for the old tile index
        if (o.x < 2 || o.y < 2 || o.x > size.x - 3 || o.y > size.y - 3) return false;
        return t == P.GetXY() || GC.GetTileValue(t.x, t.y) == TileValue.Empty;
    }

    // A free tile with its four neighbours and the tiles two steps west and north free, near the start: the arena of the tests.
    private Vector2Int AbFindSpot() {
        var from = P.GetXY();
        for (int r = 0; r <= 14; r++) {
            for (int dx = -r; dx <= r; dx++) {
                for (int dy = -r; dy <= r; dy++) {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                    var s = from + new Vector2Int(dx, dy);
                    var need = new[] { s, s + Vector2Int.up, s + Vector2Int.down, s + Vector2Int.left, s + Vector2Int.right, s + new Vector2Int(-2, 0), s + new Vector2Int(0, -2) };
                    if (need.All(AbOpen)) return s;
                }
            }
        }
        return from;
    }

    // Puts an enemy on a tile, weak and with full health. "stay" blinds it so it does not walk to the player.
    private void AbMoveEnemy(EnemyController e, Vector2Int to, bool stay = false) {
        var from = e.GetXY();
        GC.SetTile(from.x, from.y, TileValue.Empty);
        SetF(e, "x", to.x);
        SetF(e, "y", to.y);
        GC.SetTile(to.x, to.y, TileValue.Enemy);
        e.transform.position = GC.TileToWorldCoordinate(to.x, to.y);
        GC.UpdateEnemyRegister(e); // a teleport bypasses Move: keep the register of the chunk right
        SetF(e, "attackDamage", 1); // the tests are about the bar, not about survival
        SetF(e, "health", e.GetMaxHealth());
        if (stay) SetF(e, "viewingDistance", 0);
    }

    // Next to the player on any free neighbour, unless it already stands next to him.
    private void AbPlaceAdjacent(EnemyController e) {
        var p = P.GetXY();
        if (Math.Abs(e.GetXY().x - p.x) + Math.Abs(e.GetXY().y - p.y) == 1) return;
        foreach (var d in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left }) {
            var t = p + d;
            if (GC.GetTileValue(t.x, t.y) == TileValue.Empty) {
                AbMoveEnemy(e, t);
                return;
            }
        }
    }

    // The tough enemies first (skeletons), so a little damage never kills one.
    private List<EnemyController> AbEnemies() {
        return FindObjectsByType<EnemyController>(FindObjectsSortMode.None).Where(e => e.GetIsAlive()).OrderByDescending(e => e.GetMaxHealth()).ThenBy(e => e.name).ToList();
    }

    private Vector2 AbSlotScreen(int i) { return ScreenOf(abBar.Slots[i].GetComponent<RectTransform>()); }

    private void AbBuildAbilities() {
        abBrace = NewAbility("brace", "Brace", AbilityKind.Active, 5);
        abBrace.target = AbilityTarget.Self;
        abBrace.description = "Raise your guard. The next hit misses.";
        abBrace.effects.Add(new AbilityEffect { kind = AbilityEffectKind.GuardNextHit, amount = 1 });
        abHilt = NewAbility("hilt_strike", "Hilt Strike", AbilityKind.Active, 6);
        abHilt.target = AbilityTarget.AdjacentEnemy;
        abHilt.description = "A short blow with the hilt.";
        abHilt.effects.Add(new AbilityEffect { kind = AbilityEffectKind.Damage, amount = AbDamage });
        abDressing = NewAbility("field_dressing", "Field Dressing", AbilityKind.Active, 30, true);
        abDressing.target = AbilityTarget.Self;
        abDressing.description = "Lint, spirit and a hard knot.";
        abDressing.effects.Add(new AbilityEffect { kind = AbilityEffectKind.Heal, amount = 20 });
        abRattle = NewAbility("rattle", "Rattle", AbilityKind.Active, 4);
        abRattle.target = AbilityTarget.AdjacentEnemy;
        abRattle.description = "Knock the wind out of them.";
        abRattle.effects.Add(new AbilityEffect { kind = AbilityEffectKind.Stun, amount = 2 });
        abPassive = NewAbility("drilled_guard", "Drilled Guard", AbilityKind.Passive, 0);
        abFifth = NewAbility("fifth", "Fifth Thing", AbilityKind.Active, 1);
        abFifth.target = AbilityTarget.Self;
        abFifth.effects.Add(new AbilityEffect { kind = AbilityEffectKind.Heal, amount = 1 });
        abTree = ScriptableObject.CreateInstance<SkillTreeDefinition>();
        abTree.branches.Add(new SkillBranch {
            name = "Test",
            nodes = {
                NewNode(abBrace, 0, 0), NewNode(abHilt, 1, 0, abBrace), NewNode(abRattle, 1, 1, abBrace),
                NewNode(abPassive, 1, 2, abBrace), NewNode(abDressing, 0, 3), NewNode(abFifth, 2, 0, abHilt)
            }
        });
        abTree.startAbilities.Add(abBrace);
    }

    // Learns more abilities in the order of the plan (the bar shows the active ones in this order).
    private void AbLearn(params AbilityDefinition[] abilities) {
        foreach (var a in abilities) GameSession.Run.AddLearned(a.id);
        abProbe.Tree = abTree; // raises Changed, like a Learn would
    }

    // Everything ready again, no charge held.
    private void AbReady() {
        foreach (var a in new[] { abBrace, abHilt, abDressing, abRattle, abFifth }) GameSession.Run.SetCooldown(a.id, 0);
        GameSession.Run.guardCharged = false;
        abProbe.Tree = abTree;
    }

    // Step 7: the bar is part of the scene (a prefab instance in the Canvas), the test takes it instead of instantiating another one.
    private void AbSpawnBar() {
        abBar = FindAnyObjectByType<AbilityBarScript>(FindObjectsInactive.Include);
        abBarFromScene = abBar != null;
        if (abBar == null) {
            var go = Instantiate(Asset<GameObject>(AbilityBarPrefab), GameObject.Find("Canvas").transform, false);
            go.name = "AbilityBar";
            abBar = go.GetComponent<AbilityBarScript>();
        }
    }

    // The arena, the abilities, the bar and the component on the player. Level-ups are off: no skill point noise.
    // The bar comes before the component: it has to find it by itself (AB3 Anzeige checks that, with attach = false).
    private IEnumerator AbSetUp(bool attach = true) {
        yield return Frames(2);
        abWiredHadComponent = P.GetComponent<PlayerAbilities>() != null && P.GetComponent<PlayerAbilities>().Tree == Asset<SkillTreeDefinition>("Assets/Abilities/SkillTree.asset");
        SetF(P, "xpToNextLevel", 100000);
        abSpot = AbFindSpot();
        if (abSpot != P.GetXY()) TeleportPlayerWithCamera(abSpot);
        AbBuildAbilities();
        AbSpawnBar();
        if (attach) {
            abProbe = AttachAbilities(abTree);
            yield return Frames(16); // the bar looks for a component that came later every 15 frames (a key press finds it at once)
        } else {
            // "No component yet": take the wired one away for this test; the bar has to notice and hide.
            var wired = P.GetComponent<PlayerAbilities>();
            if (wired != null) DestroyImmediate(wired);
            abBar.Refresh();
        }
        yield return Frames(2);
    }

    private IEnumerator AbPressRaw(Key key) {
        yield return PressRaw(key);
        yield return Frames(1);
    }

    private static string AbName(AbilityDefinition a) { return a != null ? a.id : "-"; }

    // ---- AB3 Anzeige: places, numbers, badge, hover, in the picture ----
    private IEnumerator AB3Display() {
        yield return Frames(2);
        Check("Prefab AbilityBar vorhanden", Asset<GameObject>(AbilityBarPrefab) != null);
        if (Asset<GameObject>(AbilityBarPrefab) == null) yield break;
        Check("Kein Zielmodus beim Start", !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0);
        yield return AbSetUp(false);
        // The wired scene has the bar and the component (step 7); AbSetUp(false) took the component away: the bar is hidden and blocks nothing.
        Check("Verdrahtet: die Leiste stand schon in der Canvas (Szene, nicht zur Laufzeit angelegt), Player hatte die Komponente mit SkillTree.asset", abBar.name == "AbilityBar"
            && abBar.transform.parent == GameObject.Find("Canvas").transform && abBar.transform.GetSiblingIndex() < abBar.transform.parent.childCount - 1 && abWiredHadComponent && abBarFromScene,
            "name " + abBar.name + " parent " + abBar.transform.parent.name + " component " + abWiredHadComponent + " fromScene " + abBarFromScene);
        yield return Frames(3);
        var group = abBar.GetComponent<CanvasGroup>();
        Check("Ohne Komponente am Spieler: Leiste unsichtbar und blockiert nichts", !abBar.IsShown && !group.blocksRaycasts && group.alpha == 0f);
        Check("Genau ein AbilityBarScript in der Szene", FindObjectsByType<AbilityBarScript>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 1);
        Check("Vier Plaetze, Tastenziffern 1 bis 4", abBar.Slots.Count == 4 && string.Join("", abBar.Slots.Select(s => s.KeyLabel)) == "1234", string.Join("", abBar.Slots.Select(s => s.KeyLabel)));

        abProbe = AttachAbilities(abTree);
        yield return Frames(20); // the bar looks for the component every 15 frames
        Check("Komponente kommt nach der Leiste: die Leiste findet sie und zeigt sich", abBar.IsShown && group.blocksRaycasts);
        var s0 = abBar.Slots[0];
        Check("Start: Platz 1 Brace, bereit (nicht abgedunkelt, keine Zahl, keine Marke)", s0.Ability == abBrace && s0.NameLabel == "Brace" && !s0.IsDimmed && s0.CooldownLabel == "" && s0.BadgeLabel == "");
        Check("Start: Plaetze 2 bis 4 leer (\"--\", abgedunkelt)", Enumerable.Range(1, 3).All(i => abBar.Slots[i].Ability == null && abBar.Slots[i].NameLabel == "--" && abBar.Slots[i].IsDimmed),
            string.Join("|", abBar.Slots.Select(s => s.NameLabel)));

        AbLearn(abHilt, abPassive, abDressing);
        yield return Frames(2);
        Check("Gelernt: Hilt Strike und Field Dressing auf 2 und 3, das Passive nicht auf der Leiste",
            abBar.Slots[1].Ability == abHilt && abBar.Slots[2].Ability == abDressing && abBar.Slots[3].Ability == null && abBar.Slots.All(s => s.Ability != abPassive),
            string.Join("|", abBar.Slots.Select(s => s.NameLabel)));
        Check("Plaetze 1 bis 3 bereit: nicht abgedunkelt", Enumerable.Range(0, 3).All(i => !abBar.Slots[i].IsDimmed && abBar.Slots[i].CooldownLabel == ""));
        AbLearn(abRattle, abFifth);
        yield return Frames(2);
        Check("Fuenf Aktive gelernt: nur vier Plaetze, das fuenfte fehlt", abBar.Slots.Select(s => s.Ability).SequenceEqual(new[] { abBrace, abHilt, abDressing, abRattle }),
            string.Join("|", abBar.Slots.Select(s => s.NameLabel)));
        // Back to three for the picture.
        GameSession.Run.learned.Remove(abFifth.id);
        GameSession.Run.learned.Remove(abRattle.id);
        abProbe.Tree = abTree;
        yield return Frames(2);

        // Cooldown number over the Changed event.
        GameSession.Run.SetCooldown("brace", 3);
        abProbe.Tree = abTree;
        yield return Frames(2);
        Check("Brace 3 Zuege: Zahl \"3\" auf dem Platz, abgedunkelt, die anderen nicht", s0.CooldownLabel == "3" && s0.IsDimmed && s0.Remaining == 3 && !abBar.Slots[1].IsDimmed && abBar.Slots[1].CooldownLabel == "",
            "label '" + s0.CooldownLabel + "'");
        abProbe.TickCooldowns(true);
        yield return Frames(2);
        Check("Tick: Zahl faellt auf \"2\"", s0.CooldownLabel == "2" && s0.Remaining == 2, s0.CooldownLabel);
        GameSession.Run.SetCooldown("field_dressing", 12);
        abProbe.Tree = abTree;
        yield return Frames(2);
        Check("Field Dressing 12: Zahl \"12\"", abBar.Slots[2].CooldownLabel == "12", abBar.Slots[2].CooldownLabel);

        // The held charge: a mark by text and frame, not by colour; only on the ability that raises a guard. No Changed event is raised here.
        GameSession.Run.guardCharged = true;
        yield return Frames(2);
        Check("Ladung gehalten: Marke \"HELD\" auf Brace (neben der Abklingzahl), nicht auf den anderen", s0.BadgeLabel == "HELD" && s0.CooldownLabel == "2" && abBar.Slots.Skip(1).All(s => s.BadgeLabel == ""),
            "badge '" + s0.BadgeLabel + "'");
        GameSession.Run.guardCharged = false;
        yield return Frames(2);
        Check("Ladung weg: Marke weg", s0.BadgeLabel == "");
        GameSession.Run.guardCharged = true;
        yield return Frames(2);

        // Hover with the real pointer: name, text, numbers, state in words.
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = AbSlotScreen(0) });
        yield return Frames(4);
        string info = abBar.InfoText;
        Check("Hover auf Platz 1: Name, Text, Zahlen und Zustand", info.Contains("Brace") && info.Contains("Raise your guard") && info.Contains("cooldown 5") && info.Contains("blocks the next hit") && info.Contains("Ready in 2 turns")
            && info.Contains("Charge held"), info.Replace("\n", " / "));
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = AbSlotScreen(2) });
        yield return Frames(4);
        info = abBar.InfoText;
        Check("Hover auf Platz 3: Field Dressing, Heilung, \"in combat\"", info.Contains("Field Dressing") && info.Contains("heals 20") && info.Contains("in combat") && info.Contains("Ready in 12 turns"), info.Replace("\n", " / "));
        if (Environment.GetEnvironmentVariable("AGENT_SNAP_DIR") != null) Snap("ability_bar.png");
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) });
        yield return Frames(4);
        Check("Zeiger weg: Info verschwindet", abBar.InfoText == "", abBar.InfoText);

        // Inside the screen: all places, with the Canvas as Overlay.
        var corners = new Vector3[4];
        bool inside = true;
        foreach (var s in abBar.Slots) {
            s.GetComponent<RectTransform>().GetWorldCorners(corners);
            inside &= corners.All(c => c.x >= 0 && c.x <= Screen.width && c.y >= 0 && c.y <= Screen.height);
        }
        Check("Alle Plaetze ganz im Bild", inside, "screen " + Screen.width + "x" + Screen.height);
        // The bar must not catch clicks over its whole width: the root has no image, only the places do.
        Check("Wurzel der Leiste faengt keinen Klick (kein Bild), nur die Plaetze", abBar.GetComponent<Graphic>() == null && abBar.Slots.All(s => s.GetComponent<Graphic>().raycastTarget));
        // The component goes away: hidden again.
        DestroyImmediate(P.GetComponent<PlayerAbilities>());
        abBar.Refresh();
        Check("Komponente weg: Leiste unsichtbar", !abBar.IsShown);
    }

    // ---- AB3 Benutzen: key, click, reasons in the log, auto target ----
    private IEnumerator AB3Use() {
        yield return AbSetUp();
        AbLearn(abHilt, abDressing);
        yield return Frames(2);
        var brace = abBar.Slots[0];
        Check("Arena: Spieler auf " + abSpot + ", kein Gegner angrenzend", P.GetXY() == abSpot && AbilityTargeting.FindAdjacentEnemies().Count == 0);
        int round0 = AbRound;

        // Key 1: Brace (Self, target null).
        yield return AbPressRaw(Key.Digit1);
        Check("Taste 1: TryUse(Brace, null) genau einmal aufgerufen", abBar.UseAttempts == 1 && abBar.LastAttemptAbility == abBrace && abBar.LastAttemptTarget == null,
            abBar.UseAttempts + " " + AbName(abBar.LastAttemptAbility));
        Check("Taste 1: kein Zielmodus", !AbilityTargeting.IsAiming);
        abTryUseReal = true; // TryUse is real since step 2: the turn cost is checked, not skipped
        AbInfo("Runde " + round0 + " -> " + AbRound + " nach Taste 1");
        if (abTryUseReal) {
            Check("Taste 1: genau ein Zug verbraucht, Abklingzeit laeuft, Ladung gehalten, Platz zeigt Zahl und HELD",
                AbRound == round0 + 1 && abProbe.GetRemainingCooldown(abBrace) > 0 && GameSession.Run.guardCharged && brace.CooldownLabel != "" && brace.BadgeLabel == "HELD",
                "Runde " + AbRound + " cd " + abProbe.GetRemainingCooldown(abBrace) + " guard " + GameSession.Run.guardCharged + " label '" + brace.CooldownLabel + "' badge '" + brace.BadgeLabel + "'");
        }

        // Pressing a cooling ability: the reason from CanUse goes to the log, nothing is used.
        GameSession.Run.SetCooldown("brace", 3);
        abProbe.Tree = abTree;
        yield return Frames(2);
        int attempts = abBar.UseAttempts;
        int round1 = AbRound;
        yield return AbPressRaw(Key.Digit1);
        Check("Brace abklingend: Logzeile \"Brace is not ready (3 turns).\"", LogText.Contains("Brace is not ready (3 turns)."), LogText);
        Check("Brace abklingend: kein TryUse, kein Zug", abBar.UseAttempts == attempts && AbRound == round1);

        // Empty place: nothing at all.
        string logBefore = LogText;
        yield return AbPressRaw(Key.Digit4);
        Check("Leerer Platz 4: nichts, keine Logzeile", abBar.UseAttempts == attempts && AbRound == round1 && LogText == logBefore);

        // Needs an enemy, none adjacent: a line, no turn.
        yield return AbPressRaw(Key.Digit2);
        Check("Hilt Strike ohne Gegner: Logzeile, kein TryUse, kein Zug", LogText.Contains("Hilt Strike needs an enemy next to you.") && abBar.UseAttempts == attempts && AbRound == round1, LogText);

        // Field Dressing at full health: refused with the potion's words, no turn (Luke, 2026-12-01).
        if (P.GetHealth() >= P.GetMaxHealth()) {
            yield return ClickAtRaw(AbSlotScreen(2));
            Check("Klick auf Platz 3 bei vollem Leben: abgelehnt, Logzeile, kein Zug",
                abBar.UseAttempts == attempts && AbRound == round1 && LogText.Contains("You are already at full health."), LogText);
        }
        P.AdjustHealth(-10); // wounded, so the heal below is allowed

        // Click on a place = key.
        yield return ClickAtRaw(AbSlotScreen(2));
        Check("Klick auf Platz 3: TryUse(Field Dressing, null)", abBar.UseAttempts == attempts + 1 && abBar.LastAttemptAbility == abDressing && abBar.LastAttemptTarget == null,
            abBar.UseAttempts + " " + AbName(abBar.LastAttemptAbility));
        if (abTryUseReal) Check("Klick auf Platz 3: genau ein Zug", AbRound == round1 + 1, "Runde " + round1 + " -> " + AbRound);
        attempts = abBar.UseAttempts;
        yield return ClickAtRaw(AbSlotScreen(3));
        Check("Klick auf den leeren Platz 4: nichts", abBar.UseAttempts == attempts);

        // Exactly one enemy adjacent: chosen without aiming.
        AbReady();
        yield return Frames(2);
        var enemies = AbEnemies();
        Check("Mindestens drei Gegner in OpenWorld fuer die Tests", enemies.Count >= 3, enemies.Count.ToString());
        if (enemies.Count < 3) yield break;
        var e1 = enemies[0];
        AbMoveEnemy(e1, abSpot + Vector2Int.up);
        yield return Frames(2);
        Check("Ein Gegner angrenzend", AbilityTargeting.FindAdjacentEnemies().Count == 1 && AbilityTargeting.FindAdjacentEnemies()[0] == e1);
        int hp = e1.GetHealth();
        int round2 = AbRound;
        attempts = abBar.UseAttempts;
        yield return AbPressRaw(Key.Digit2);
        Check("Taste 2 mit genau einem Gegner: TryUse(Hilt Strike, dieser Gegner), kein Zielmodus, keine Markierung",
            abBar.UseAttempts == attempts + 1 && abBar.LastAttemptAbility == abHilt && abBar.LastAttemptTarget == e1 && !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0,
            abBar.UseAttempts + " aiming " + AbilityTargeting.IsAiming);
        if (abTryUseReal) {
            Check("Auto-Ziel: genau ein Zug, Gegner verliert genau " + AbDamage, AbRound == round2 + 1 && hp - e1.GetHealth() == AbDamage, "Runde " + round2 + " -> " + AbRound + ", Leben " + hp + " -> " + e1.GetHealth());
        }
        AbReady();
        yield return Frames(2);
        hp = e1.GetHealth();
        attempts = abBar.UseAttempts;
        yield return ClickAtRaw(AbSlotScreen(1));
        Check("Klick auf Platz 2 mit einem Gegner: TryUse(Hilt Strike, dieser Gegner), kein Zielmodus", abBar.UseAttempts == attempts + 1 && abBar.LastAttemptAbility == abHilt && abBar.LastAttemptTarget == e1 && !AbilityTargeting.IsAiming);
        if (abTryUseReal) Check("Klick: Gegner verliert genau " + AbDamage, hp - e1.GetHealth() == AbDamage, hp + " -> " + e1.GetHealth());
        Check("Der Spieler lebt", P.GetHealth() > 0);
    }

    // ---- AB3 Zielwahl: several enemies, marks, click, cancel, no double attack ----
    private IEnumerator AB3Aim() {
        yield return AbSetUp();
        AbLearn(abHilt, abDressing, abRattle);
        yield return Frames(2);
        var enemies = AbEnemies();
        Check("Mindestens drei Gegner in OpenWorld fuer die Tests", enemies.Count >= 3, enemies.Count.ToString());
        if (enemies.Count < 3) yield break;
        var e1 = enemies[0];
        var e2 = enemies[1];
        var e3 = enemies[2];
        var south = abSpot + Vector2Int.up;
        var east = abSpot + Vector2Int.right;
        var far = abSpot + new Vector2Int(-2, 0);
        var empty = abSpot + Vector2Int.down;
        AbMoveEnemy(e1, south);
        AbMoveEnemy(e2, east);
        AbMoveEnemy(e3, far, true);
        yield return Frames(3);
        Check("Zwei Gegner angrenzend, einer zwei Felder weg", AbilityTargeting.FindAdjacentEnemies().Count == 2 && !AbilityTargeting.FindAdjacentEnemies().Contains(e3));
        Check("Platz 2 Hilt Strike, Platz 4 Rattle", abBar.Slots[1].Ability == abHilt && abBar.Slots[3].Ability == abRattle);

        // Control: without aiming the same click is an attack (so the check below means something).
        int hpControl = e1.GetHealth();
        int roundControl = AbRound;
        yield return Click(south);
        Check("Kontrolle: ohne Zielmodus greift ein Klick auf den Gegner an (" + P.GetAttackDamage() + " Schaden, ein Zug)", hpControl - e1.GetHealth() == P.GetAttackDamage() && AbRound == roundControl + 1 && P.GetAttackDamage() != AbDamage,
            "Leben " + hpControl + " -> " + e1.GetHealth() + " Runde " + roundControl + " -> " + AbRound + " Schaden " + P.GetAttackDamage());
        AbReady();
        SetF(e1, "health", e1.GetMaxHealth());
        yield return Frames(2);

        // Key 2 with two enemies: aiming.
        int round0 = AbRound;
        yield return AbPressRaw(Key.Digit2);
        Check("Taste 2 mit zwei Gegnern: Zielmodus fuer Hilt Strike, zwei Kandidaten, zwei Markierungen, kein TryUse, kein Zug",
            AbilityTargeting.IsAiming && AbilityTargeting.Pending == abHilt && AbilityTargeting.Candidates.Count == 2 && AbilityTargeting.MarkerCount == 2 && abBar.UseAttempts == 0 && AbRound == round0,
            "aiming " + AbilityTargeting.IsAiming + " cands " + AbilityTargeting.Candidates.Count + " marks " + AbilityTargeting.MarkerCount + " attempts " + abBar.UseAttempts);
        Check("Platz 2 traegt die Marke \"AIM\" (nicht nur Farbe), die Info nennt Auswahl und Abbruch", abBar.Slots[1].BadgeLabel == "AIM" && abBar.InfoText.Contains("Choose a target") && abBar.InfoText.Contains("Esc"),
            abBar.Slots[1].BadgeLabel + " / " + abBar.InfoText.Replace("\n", " "));
        if (Environment.GetEnvironmentVariable("AGENT_SNAP_DIR") != null) Snap("ability_aim.png");

        // A click next to the enemies chooses nothing; so does a click on the enemy two steps away and on the player.
        yield return Click(empty);
        Check("Klick auf ein leeres Feld: nichts gewaehlt, Zielmodus bleibt, kein Angriff, kein Zug",
            AbilityTargeting.IsAiming && abBar.UseAttempts == 0 && AbRound == round0 && e3.GetHealth() == e3.GetMaxHealth());
        yield return Click(far);
        Check("Klick auf den entfernten Gegner: nichts gewaehlt, Zielmodus bleibt", AbilityTargeting.IsAiming && abBar.UseAttempts == 0 && AbRound == round0 && e3.GetHealth() == e3.GetMaxHealth());
        yield return Click(abSpot);
        Check("Klick auf den Spieler: nichts gewaehlt, Zielmodus bleibt", AbilityTargeting.IsAiming && abBar.UseAttempts == 0 && AbRound == round0);

        // The click on a marked enemy chooses it and is no attack on top (no second turn, no weapon damage).
        int hp1 = e1.GetHealth();
        int hp2 = e2.GetHealth();
        int logLength = LogText.Length;
        yield return Click(east);
        Check("Klick auf Gegner Ost: TryUse(Hilt Strike, e2) genau einmal, Zielmodus aus, Markierungen weg",
            abBar.UseAttempts == 1 && abBar.LastAttemptAbility == abHilt && abBar.LastAttemptTarget == e2 && !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0,
            "attempts " + abBar.UseAttempts + " target " + ( abBar.LastAttemptTarget != null ? abBar.LastAttemptTarget.name : "-" ) + " aiming " + AbilityTargeting.IsAiming);
        Check("Klick im Zielmodus greift nicht zusaetzlich an: kein Waffenhieb im Log, hoechstens ein Zug, der andere Gegner unberuehrt",
            !LogText.Substring(Math.Min(logLength, LogText.Length)).Contains(P.GetEntityName() + " attacked") && AbRound - round0 <= 1 && e1.GetHealth() == hp1, "Runde " + round0 + " -> " + AbRound + " Leben e1 " + hp1 + " -> " + e1.GetHealth());
        if (abTryUseReal) Check("Mit echtem TryUse: genau ein Zug und genau " + AbDamage + " Schaden (kein Waffenhieb dazu)", AbRound == round0 + 1 && hp2 - e2.GetHealth() == AbDamage,
            "Runde " + round0 + " -> " + AbRound + " Leben e2 " + hp2 + " -> " + e2.GetHealth());
        else Check("Rumpf-TryUse: der Klick hat keinen Schaden gemacht (kein Waffenhieb)", e2.GetHealth() == hp2, hp2 + " -> " + e2.GetHealth());

        // Escape cancels.
        AbReady();
        yield return Frames(2);
        int attempts = abBar.UseAttempts;
        int round1 = AbRound;
        yield return AbPressRaw(Key.Digit4);
        Check("Taste 4 (Rattle, zwei Gegner): Zielmodus", AbilityTargeting.IsAiming && AbilityTargeting.Pending == abRattle && AbilityTargeting.MarkerCount == 2);
        yield return AbPressRaw(Key.Escape);
        Check("Esc bricht ab: Zielmodus aus, keine Markierung, kein TryUse, kein Zug, Marke weg", !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0 && abBar.UseAttempts == attempts && AbRound == round1
            && abBar.Slots[3].BadgeLabel == "" && abBar.InfoText == "");

        // Right click cancels (on an empty tile).
        var infoWindow = (CanvasGroup)F(F(GC, "entityInfoTabScript"), "cg");
        yield return Click(south, MouseButton.Right);
        Check("Kontrolle: ohne Zielmodus zeigt der Rechtsklick auf einen Gegner die Info", infoWindow.alpha == 1f, "alpha " + infoWindow.alpha);
        infoWindow.alpha = 0f;
        yield return AbPressRaw(Key.Digit2);
        Check("Taste 2: wieder im Zielmodus", AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 2);
        yield return Click(south, MouseButton.Right);
        Check("Rechtsklick (auf einen Gegner) bricht ab und zeigt keine Info: Zielmodus aus, keine Markierung, kein TryUse, kein Zug",
            !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0 && abBar.UseAttempts == attempts && AbRound == round1 && infoWindow.alpha == 0f, "alpha " + infoWindow.alpha);
        yield return AbPressRaw(Key.Digit2);
        yield return Click(empty, MouseButton.Right);
        Check("Rechtsklick auf ein leeres Feld bricht auch ab", !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0 && abBar.UseAttempts == attempts);

        // The same key again takes the aim back; another key switches.
        yield return AbPressRaw(Key.Digit2);
        yield return AbPressRaw(Key.Digit2);
        Check("Dieselbe Taste noch einmal: Zielmodus aus", !AbilityTargeting.IsAiming && abBar.UseAttempts == attempts);
        yield return AbPressRaw(Key.Digit2);
        yield return AbPressRaw(Key.Digit1);
        Check("Andere Taste im Zielmodus: Zielmodus aus, Brace wird benutzt (TryUse(Brace, null))", !AbilityTargeting.IsAiming && abBar.UseAttempts == attempts + 1 && abBar.LastAttemptAbility == abBrace && abBar.LastAttemptTarget == null);

        // Walking away ends the aim (the situation is gone).
        AbReady();
        yield return Frames(2);
        yield return AbPressRaw(Key.Digit2);
        Check("Taste 2: Zielmodus (vor dem Weggehen)", AbilityTargeting.IsAiming);
        var at = P.GetXY();
        yield return AbPressRaw(Key.A);
        yield return Frames(2);
        Check("Spieler geht weiter: Zielmodus aus, Markierungen weg", P.GetXY() != at && !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0, "Spieler " + at + " -> " + P.GetXY());

        // A bar that goes away ends the aim, too.
        // The enemies followed the player: bring them back next to him, wherever he stands now.
        AbPlaceAdjacent(e1);
        AbPlaceAdjacent(e2);
        AbReady();
        yield return Frames(2);
        yield return AbPressRaw(Key.Digit2);
        Check("Zielmodus fuer den Test der ausgeschalteten Leiste", AbilityTargeting.IsAiming, "aiming " + AbilityTargeting.IsAiming);
        abBar.gameObject.SetActive(false);
        yield return Frames(2);
        Check("Leiste ausgeschaltet: Zielmodus aus", !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0);
        abBar.gameObject.SetActive(true);
        yield return Frames(2);
        AbReady();
        yield return AbPressRaw(Key.Digit2);
        // Left behind on purpose: the next scenario checks that the scene change ends the aim.
        Check("Leiste wieder an: Taste 2 zielt wieder (bleibt offen fuer den Szenenwechsel)", AbilityTargeting.IsAiming);
    }

    // ---- AB3 Sperren: dialogue, trade, game over; also in the frame a window closes ----
    private IEnumerator AB3Block() {
        Check("Szenenwechsel beendet den Zielmodus (vom Szenario davor offen gelassen)", !AbilityTargeting.IsAiming && AbilityTargeting.MarkerCount == 0 && AbilityTargeting.Candidates.Count == 0);
        yield return AbSetUp();
        AbLearn(abHilt, abDressing, abRattle);
        yield return Frames(2);
        var dialogue = Dialogue;
        dialogue.TypewriterEnabled = false;
        var talk = ScriptableObject.CreateInstance<DialogueObject>();
        talk.name = "AbBarTalk";
        talk.nodes = new[] { new DialogueNode { name = "start", text = "A line to hold the window open." } };

        // ---- dialogue ----
        dialogue.Open("Tester", talk, "start", a => "");
        yield return Frames(3);
        Check("Dialog offen: sperrt den Spieler", DialogueOpen && !GC.IsMyTurn(TurnOwner.Player));
        string log0 = LogText;
        int round0 = AbRound;
        foreach (var key in new[] { Key.Digit2, Key.Digit3, Key.Digit4 }) yield return AbPressRaw(key);
        Check("Dialog offen: Tasten 2, 3, 4 wirken nicht (kein TryUse, keine Logzeile, kein Zug)", abBar.UseAttempts == 0 && LogText == log0 && AbRound == round0 && DialogueOpen);
        // 1 chooses "Leave" in the dialogue (it closes in this very frame): the bar must not take the same key.
        yield return AbPressRaw(Key.Digit1);
        Check("Taste 1 schliesst den Dialog: im selben Frame keine Faehigkeit (kein TryUse, Brace bereit, kein Zug)",
            !DialogueOpen && abBar.UseAttempts == 0 && abProbe.GetRemainingCooldown(abBrace) == 0 && AbRound == round0, "attempts " + abBar.UseAttempts + " open " + DialogueOpen);
        yield return Frames(2);
        // E closes the dialogue, the 2 pressed with it must not use Hilt Strike (it would log "needs an enemy").
        dialogue.Open("Tester", talk, "start", a => "");
        yield return Frames(3);
        yield return Press2(Key.E, Key.Digit2);
        yield return Frames(1);
        Check("E schliesst den Dialog, Taste 2 im selben Frame wirkt nicht", !DialogueOpen && abBar.UseAttempts == 0 && !LogText.Contains("needs an enemy next to you"), "attempts " + abBar.UseAttempts + " log " + LogText);
        yield return AbPressRaw(Key.Digit1);
        Check("Danach wirkt Taste 1 wieder: TryUse(Brace, null)", abBar.UseAttempts == 1 && abBar.LastAttemptAbility == abBrace, "attempts " + abBar.UseAttempts);

        // ---- trade ----
        AbReady();
        var win = FindAnyObjectByType<TradeWindowScript>(FindObjectsInactive.Include);
        Check("Handelsfenster in OpenWorld verdrahtet", win != null);
        if (win != null) {
            GameSession.Run.marks = 0; // key 1 would buy a line: with no marks it only logs a refusal
            int attempts = abBar.UseAttempts;
            round0 = AbRound;
            win.Open("wenna", WennaStock);
            yield return Frames(3);
            Check("Handel offen: sperrt den Spieler", win.IsOpen && !GC.IsMyTurn(TurnOwner.Player));
            foreach (var key in new[] { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 }) yield return AbPressRaw(key);
            Check("Handel offen: Tasten 1 bis 4 wirken nicht auf die Leiste (kein TryUse, kein Zug, Brace bereit)", abBar.UseAttempts == attempts && AbRound == round0 && abProbe.GetRemainingCooldown(abBrace) == 0 && win.IsOpen,
                "attempts " + abBar.UseAttempts + " open " + win.IsOpen);
            yield return Press2(Key.Escape, Key.Digit1);
            yield return Frames(1);
            Check("Esc schliesst den Handel, Taste 1 im selben Frame wirkt nicht", !win.IsOpen && abBar.UseAttempts == attempts && abProbe.GetRemainingCooldown(abBrace) == 0 && AbRound == round0,
                "attempts " + abBar.UseAttempts + " open " + win.IsOpen);
            yield return AbPressRaw(Key.Digit1);
            Check("Danach wirkt Taste 1 wieder", abBar.UseAttempts == attempts + 1 && abBar.LastAttemptAbility == abBrace);
        }

        // ---- game over and scene change: IsMyTurn is false ----
        AbReady();
        yield return Frames(2);
        int before = abBar.UseAttempts;
        SetF(GC, "isGameOver", true);
        yield return AbPressRaw(Key.Digit1);
        SetF(GC, "isGameOver", false);
        Check("Game Over: Taste 1 wirkt nicht", abBar.UseAttempts == before);
        SetF(GC, "isLeavingScene", true);
        yield return AbPressRaw(Key.Digit1);
        SetF(GC, "isLeavingScene", false);
        Check("Szenenwechsel laeuft: Taste 1 wirkt nicht", abBar.UseAttempts == before);
        yield return AbPressRaw(Key.Digit1);
        Check("Wieder frei: Taste 1 wirkt", abBar.UseAttempts == before + 1);
    }
}
#endif
