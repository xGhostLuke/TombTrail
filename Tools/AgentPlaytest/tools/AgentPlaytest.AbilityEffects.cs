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
using UnityEngine.InputSystem.LowLevel;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Fähigkeiten", step 2 (wave A): AB2 effects and combat, one skeleton in Dungeon1, abilities built at run time
// (no assets, like AB1). Runs only with RunAbilityEffects (AGENT_SCENE = Dungeon1, filter AB2), never in Run (Level1) or RunDungeon.
// The keys start with "T0 " on purpose: AgentPlaytest.Start moves "Bat (2)" for every other key prefix, and Dungeon1 has no such bat
// (a null reference there would end the whole run). The rest of the key avoids the filters of the other runs (OW, SC, ST, DG, AB1).
public partial class AgentPlaytest {
    public static void RunAbilityEffects() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", DungeonScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "AB2");
        EditorSceneManager.OpenScene(DungeonScene);
        EditorApplication.isPlaying = true;
    }

    private static bool OnAbilityEffectsRun { get { return OnDungeon && (Environment.GetEnvironmentVariable("AGENT_ONLY") ?? "") == "AB2"; } }

    private void AddAbilityEffectSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnAbilityEffectsRun) return;
        d["T0 AB2 Brace, Abklingzeit, Riposte"] = AB2Brace;
        d["T0 AB2 Hilt Strike und Betäubung"] = AB2Hilt;
        d["T0 AB2 Field Dressing, Trank, Kampfzüge"] = AB2Dressing;
        d["T0 AB2 Not Yet Written Off"] = AB2CheatDeath;
        d["T0 AB2 Changed, Level-Up, Rechtsklick"] = AB2Changed;
    }

    private class Ab2Set {
        public AbilityDefinition brace, hilt, drilled, prompt, dressing, bitter, steady, notyet;
        public SkillTreeDefinition tree;
        public PlayerAbilities ab;
        public EnemyController skel;
        public int changes;
    }

    private Ab2Set a2;

    private static AbilityEffect Fx(AbilityEffectKind kind, int amount, AbilityDefinition target = null) {
        return new AbilityEffect { kind = kind, amount = amount, targetAbility = target };
    }

    private AbilityDefinition NewEffectAbility(string id, string name, AbilityKind kind, AbilityTarget target, int cooldown, bool combatOnly, params AbilityEffect[] effects) {
        var a = NewAbility(id, name, kind, cooldown, combatOnly);
        a.target = target;
        a.effects = effects.ToList();
        return a;
    }

    // The ability set of the plan with the encoding of the content agent (amount per effect kind).
    private IEnumerator AB2Setup() {
        yield return Frames(2);
        a2 = new Ab2Set();
        var s = a2;
        s.brace = NewEffectAbility("brace", "Brace", AbilityKind.Active, AbilityTarget.Self, 5, false, Fx(AbilityEffectKind.GuardNextHit, 0));
        s.hilt = NewEffectAbility("hilt_strike", "Hilt Strike", AbilityKind.Active, AbilityTarget.AdjacentEnemy, 6, false, Fx(AbilityEffectKind.Damage, 5), Fx(AbilityEffectKind.Stun, 2));
        s.drilled = NewEffectAbility("drilled_guard", "Drilled Guard", AbilityKind.Passive, AbilityTarget.Self, 0, false, Fx(AbilityEffectKind.CooldownDelta, -2, s.brace));
        s.prompt = NewEffectAbility("prompt_collection", "Prompt Collection", AbilityKind.Passive, AbilityTarget.Self, 0, false, Fx(AbilityEffectKind.RiposteOnGuard, 0));
        s.dressing = NewEffectAbility("field_dressing", "Field Dressing", AbilityKind.Active, AbilityTarget.Self, 30, true, Fx(AbilityEffectKind.Heal, 20));
        s.bitter = NewEffectAbility("bitter_measure", "Bitter Measure", AbilityKind.Passive, AbilityTarget.Self, 0, false, Fx(AbilityEffectKind.PotionBonus, 10));
        s.steady = NewEffectAbility("steady_hands", "Steady Hands", AbilityKind.Passive, AbilityTarget.Self, 0, false, Fx(AbilityEffectKind.CooldownDelta, -10, s.dressing));
        s.notyet = NewEffectAbility("not_yet_written_off", "Not Yet Written Off", AbilityKind.Passive, AbilityTarget.Self, 100, false, Fx(AbilityEffectKind.CheatDeath, 1));
        s.tree = ScriptableObject.CreateInstance<SkillTreeDefinition>();
        s.tree.branches.Add(new SkillBranch { name = "Office Drill", nodes = {
            NewNode(s.brace, 0, 0), NewNode(s.hilt, 1, 0, s.brace), NewNode(s.drilled, 1, 1, s.brace), NewNode(s.prompt, 2, 0, s.hilt, s.drilled) } });
        s.tree.branches.Add(new SkillBranch { name = "Ash and Lint", nodes = {
            NewNode(s.dressing, 0, 3), NewNode(s.bitter, 1, 3, s.dressing), NewNode(s.steady, 2, 3, s.dressing), NewNode(s.notyet, 3, 3, s.bitter, s.steady) } });
        s.tree.startAbilities.Add(s.brace);
        var problems = new List<string>();
        Check("AB2 Baum gültig", s.tree.Validate(problems), string.Join("; ", problems));

        // One skeleton stays, the rest of the dungeon is killed (their XP is taken back so no level-up eats the points).
        s.skel = FindObjectsByType<EnemyController>().First(e => e.GetXY() == DgSkeleton);
        foreach (var e in FindObjectsByType<EnemyController>().Where(e => e != s.skel)) e.AdjustHealth(-9999);
        SetF(P, "xp", 0);
        GameSession.Run.skillPoints = 0;
        GC.setPlayerWeopon(SwordWeapon);
        SetPlayerHealth(200, 200);
        SetF(s.skel, "maxHealth", 100);
        SetF(s.skel, "health", 100);

        var old = P.GetComponent<PlayerAbilities>();
        if (old != null) DestroyImmediate(old);
        s.ab = P.gameObject.AddComponent<PlayerAbilities>();
        s.ab.Tree = s.tree;
        s.ab.Changed += () => s.changes++;
        s.changes = 0;
        Check("AB2 Start: Skelett feindlich, weit weg, kein Gegner wach, Brace gelernt",
            s.skel.getStatus() == EntityStatus.Hostile && !GC.AnyEnemyAwake() && s.ab.IsLearned(s.brace) && s.skel.GetAttackDamage() > 0 && P.GetAttackDamage() > 0,
            "status " + s.skel.getStatus() + " dmg " + s.skel.GetAttackDamage() + "/" + P.GetAttackDamage());
        AbilityTargeting.Cancel();
    }

    private void SetPlayerHealth(int max, int health) {
        SetF(P, "maxHealth", max);
        SetF(P, "health", health);
    }

    private void MoveEnemy(EnemyController e, Vector2Int to) {
        var from = e.GetXY();
        GC.SetTile(from.x, from.y, TileValue.Empty);
        SetF(e, "x", to.x);
        SetF(e, "y", to.y);
        GC.SetTile(to.x, to.y, TileValue.Enemy);
        e.transform.position = GC.TileToWorldCoordinate(to.x, to.y);
        GC.UpdateEnemyRegister(e); // a teleport bypasses Move: keep the register of the chunk right
    }

    private void SkeletonAway() { MoveEnemy(a2.skel, DgSkeleton); }

    private void SkeletonNextToPlayer() {
        var beside = FreeNeighbour(P.GetXY());
        MoveEnemy(a2.skel, beside.Value);
    }

    private void GiveAbility(AbilityDefinition a) {
        GameSession.Run.AddLearned(a.id);
    }

    private int logMarks;

    // The log is a rolling text, so an offset would drift: a unique line marks the spot, LogSince returns what came after it.
    private string LogMark() {
        string mark = "[mark " + (++logMarks) + "]";
        GC.infoTab.StandardLogMessage(mark);
        return mark;
    }

    private string LogSince(string mark) {
        string now = LogText;
        int at = now.LastIndexOf(mark, StringComparison.Ordinal);
        return at < 0 ? now : now.Substring(at + mark.Length);
    }

    private static int Ab2Words(string line) {
        return line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    // ---- Brace: charge, no stacking, cooldown reading, riposte ----
    private IEnumerator AB2Brace() {
        yield return AB2Setup();
        var s = a2;
        var run = GameSession.Run;
        string reason = "";
        int round = GC.GetRoundNumber();
        int hp = P.GetHealth();
        string log = LogMark();
        // Skeleton far away: the charge stays up after the round.
        Check("Brace: TryUse klappt", s.ab.TryUse(s.brace, null));
        Check("Brace: Ladung steht, Zug verbraucht (Runde +1), Leben gleich", run.guardCharged && GC.GetRoundNumber() == round + 1 && P.GetHealth() == hp, "Runde " + round + " -> " + GC.GetRoundNumber());
        Check("Brace: Logzeile 'You raise your guard.'", LogSince(log).Contains("You raise your guard."), LogSince(log));
        // "CD 5" = 5 full turns not available, ready in the 6th; the tick of the round of the use does not count.
        Check("Brace: Abklingzeit nach dem Benutzen 5", s.ab.GetRemainingCooldown(s.brace) == 5 && s.ab.GetEffectiveCooldown(s.brace) == 5, "rest " + s.ab.GetRemainingCooldown(s.brace));
        log = LogMark();
        round = GC.GetRoundNumber();
        Check("Brace: zweites Benutzen abgelehnt, kein Zug", !s.ab.TryUse(s.brace, null) && GC.GetRoundNumber() == round && s.ab.GetRemainingCooldown(s.brace) == 5);
        s.ab.CanUse(s.brace, out reason);
        Check("Brace: Logzeile ist der CanUse-Grund", reason == "Brace is not ready (5 turns)." && LogSince(log).Contains(reason), reason + " | " + LogSince(log));
        for (int turn = 1; turn <= 5; turn++) {
            Check("Brace: Zug " + turn + " nach dem Benutzen nicht verfügbar (rest " + (6 - turn) + ")", !s.ab.CanUse(s.brace, out reason) && s.ab.GetRemainingCooldown(s.brace) == 6 - turn, reason);
            yield return Press(Key.Space);
        }
        Check("Brace: im 6. Zug wieder verfügbar", s.ab.CanUse(s.brace, out reason) && s.ab.GetRemainingCooldown(s.brace) == 0 && run.cooldowns.Count == 0, reason);
        Check("Brace: Ladung hält über alle Runden (kein Treffer)", run.guardCharged);

        // The charge absorbs the next hit and then is gone.
        SkeletonNextToPlayer();
        hp = P.GetHealth();
        int skelHp = s.skel.GetHealth();
        log = LogMark();
        yield return Press(Key.Space);
        Check("Treffer abgefangen: Leben gleich, Ladung weg", P.GetHealth() == hp && !run.guardCharged, "Leben " + hp + " -> " + P.GetHealth());
        Check("Logzeile 'Skeleton strikes your guard and finds nothing.'", LogSince(log).Contains("Skeleton strikes your guard and finds nothing."), LogSince(log));
        Check("Kein Treffer-Log bei abgefangenem Treffer, keine Riposte ohne Passive", !LogSince(log).Contains("attacked") && s.skel.GetHealth() == skelHp, LogSince(log));
        yield return Press(Key.Space);
        Check("Danach trifft das Skelett wieder", P.GetHealth() == hp - s.skel.GetAttackDamage(), "Leben " + hp + " -> " + P.GetHealth());

        // Not stackable: charge up, Brace again, only one hit is absorbed.
        run.guardCharged = true;
        run.SetCooldown("brace", 0);
        hp = P.GetHealth();
        Check("Brace bei stehender Ladung: klappt", s.ab.TryUse(s.brace, null));
        Check("Nicht stapelbar: erster Treffer (im selben Zug) abgefangen", P.GetHealth() == hp && !run.guardCharged);
        yield return Press(Key.Space);
        Check("Nicht stapelbar: zweiter Treffer trifft", P.GetHealth() == hp - s.skel.GetAttackDamage(), "Leben " + hp + " -> " + P.GetHealth());

        // Drilled Guard: 5 -> 3, floor of 1.
        GiveAbility(s.drilled);
        run.SetCooldown("brace", 0);
        run.guardCharged = false;
        Check("Drilled Guard: wirksame Abklingzeit 3", s.ab.GetEffectiveCooldown(s.brace) == 3);
        var deep = NewEffectAbility("deep", "Deep", AbilityKind.Passive, AbilityTarget.Self, 0, false, Fx(AbilityEffectKind.CooldownDelta, -9, s.brace));
        Check("Abklingzeit nie unter 1", AbilityEffects.EffectiveCooldown(s.brace, new[] { s.drilled, deep }) == 1 && AbilityEffects.EffectiveCooldown(s.brace, new AbilityDefinition[0]) == 5);
        Check("Brace mit Drilled Guard klappt, Abklingzeit 3", s.ab.TryUse(s.brace, null) && s.ab.GetRemainingCooldown(s.brace) == 3, "rest " + s.ab.GetRemainingCooldown(s.brace));
        run.SetCooldown("brace", 0);

        // Prompt Collection: riposte with the full weapon blow, no extra turn.
        GiveAbility(s.prompt);
        run.guardCharged = false;
        skelHp = s.skel.GetHealth();
        hp = P.GetHealth();
        round = GC.GetRoundNumber();
        int blow = P.GetAttackDamage();
        log = LogMark();
        Check("Riposte: Brace benutzen", s.ab.TryUse(s.brace, null));
        string added = LogSince(log);
        Check("Riposte: Treffer abgefangen, Skelett nimmt vollen Waffenschaden, Leben gleich", P.GetHealth() == hp && s.skel.GetHealth() == skelHp - blow, "Skelett " + skelHp + " -> " + s.skel.GetHealth() + ", Schlag " + blow);
        Check("Riposte: kein zusätzlicher Zug (Runde +1)", GC.GetRoundNumber() == round + 1, "Runde " + round + " -> " + GC.GetRoundNumber());
        string riposte = string.Format(AbilityEffects.RiposteLine, "Skeleton");
        Check("Riposte: Logzeile 'The debt is collected before Skeleton can step back.'", riposte == "The debt is collected before Skeleton can step back." && added.Contains(riposte), added);
        Check("Riposte: Zeile 6 bis 16 Wörter, kein suddenly, kein Ausrufezeichen", Ab2Words(riposte) >= 6 && Ab2Words(riposte) <= 16 && !riposte.ToLower().Contains("suddenly") && !riposte.Contains("!"), Ab2Words(riposte) + " Wörter");
        Check("Riposte: Reihenfolge Wache, Riposte", added.IndexOf("finds nothing") >= 0 && added.IndexOf("finds nothing") < added.IndexOf(riposte), added);
        run.SetCooldown("brace", 0);

        // Riposte kills: no exception, the enemy is gone, the player is untouched.
        s.skel.AdjustHealth(-(s.skel.GetHealth() - blow));
        hp = P.GetHealth();
        Check("Riposte tödlich: Brace benutzen", s.ab.TryUse(s.brace, null));
        Check("Riposte tödlich: Skelett tot, Spieler unverletzt", !s.skel.GetIsAlive() && P.GetHealth() == hp && !run.guardCharged, "Skelett lebt " + s.skel.GetIsAlive());
    }

    // ---- Hilt Strike: damage, stun for 2 own turns, target rules ----
    private IEnumerator AB2Hilt() {
        yield return AB2Setup();
        var s = a2;
        var run = GameSession.Run;
        string reason = "";
        string log = LogMark();
        int round = GC.GetRoundNumber();
        Check("Hilt: nicht gelernt abgelehnt, kein Zug, Grund im Log", !s.ab.TryUse(s.hilt, s.skel) && GC.GetRoundNumber() == round && LogSince(log).Contains("You have not learned that."), LogSince(log));
        GiveAbility(s.hilt);
        GiveAbility(s.drilled);
        log = LogMark();
        Check("Hilt: Skelett weit weg: abgelehnt, kein Zug, Zeile 'No enemy is within reach.'",
            !s.ab.TryUse(s.hilt, s.skel) && GC.GetRoundNumber() == round && s.ab.GetRemainingCooldown(s.hilt) == 0 && LogSince(log).Contains("No enemy is within reach."), LogSince(log));
        Check("Hilt: ohne Ziel abgelehnt", !s.ab.TryUse(s.hilt, null) && GC.GetRoundNumber() == round);
        log = LogMark();
        Check("Passive abgelehnt, Grund im Log", !s.ab.TryUse(s.drilled, null) && LogSince(log).Contains("Drilled Guard works on its own."), LogSince(log));

        SkeletonNextToPlayer();
        int hp = P.GetHealth();
        int skelHp = s.skel.GetHealth();
        round = GC.GetRoundNumber();
        log = LogMark();
        Check("Hilt: TryUse am Nachbarn klappt", s.ab.TryUse(s.hilt, s.skel));
        Check("Hilt: 5 Schaden, Zug verbraucht, Skelett schlägt nicht zurück (betäubt)", s.skel.GetHealth() == skelHp - 5 && GC.GetRoundNumber() == round + 1 && P.GetHealth() == hp,
            "Skelett " + skelHp + " -> " + s.skel.GetHealth() + " Spieler " + hp + " -> " + P.GetHealth());
        Check("Hilt: Logzeile 'Skeleton reels and loses count.'", LogSince(log).Contains("Skeleton reels and loses count."), LogSince(log));
        Check("Hilt: Abklingzeit 6, erster Betäubungszug verbraucht (noch 1)", s.ab.GetRemainingCooldown(s.hilt) == 6 && s.skel.StunnedTurns == 1, "rest " + s.ab.GetRemainingCooldown(s.hilt) + " stun " + s.skel.StunnedTurns);
        Check("Betäubter Gegner zählt als wach (Kampfzüge)", GC.AnyEnemyAwake());
        yield return Press(Key.Space);
        Check("Zweiter Zug betäubt: Leben gleich, Betäubung aufgebraucht", P.GetHealth() == hp && s.skel.StunnedTurns == 0, "Leben " + hp + " -> " + P.GetHealth() + " stun " + s.skel.StunnedTurns);
        yield return Press(Key.Space);
        Check("Dritter Zug: das Skelett schlägt wieder zu", P.GetHealth() == hp - s.skel.GetAttackDamage(), "Leben " + hp + " -> " + P.GetHealth());
        Check("Hilt: Abklingzeit zählt 6 -> 4 nach zwei Zügen", s.ab.GetRemainingCooldown(s.hilt) == 4, "rest " + s.ab.GetRemainingCooldown(s.hilt));

        // Cooldown reading with 6: unavailable for 6 turns, ready in the 7th.
        run.SetCooldown("hilt_strike", 0);
        Check("Hilt: bei Abklingzeit 0 wieder benutzbar, Betäubung 2 (einer im selben Zug verbraucht)",
            s.ab.TryUse(s.hilt, s.skel) && s.ab.GetRemainingCooldown(s.hilt) == 6 && s.skel.StunnedTurns == 1);
        for (int turn = 1; turn <= 6; turn++) {
            Check("Hilt: Zug " + turn + " nach dem Benutzen nicht verfügbar", !s.ab.CanUse(s.hilt, out reason) && s.ab.GetRemainingCooldown(s.hilt) == 7 - turn, reason);
            yield return Press(Key.Space);
        }
        Check("Hilt: im 7. Zug wieder verfügbar", s.ab.CanUse(s.hilt, out reason), reason);

        // Damage that kills: no stun, no reel line.
        s.skel.AdjustHealth(-(s.skel.GetHealth() - 5));
        log = LogMark();
        Check("Hilt tödlich: klappt, Skelett tot, keine Betäubungszeile", s.ab.TryUse(s.hilt, s.skel) && !s.skel.GetIsAlive() && !LogSince(log).Contains("reels"), LogSince(log));
        Check("Hilt: toter Gegner ist kein Ziel", !s.ab.TryUse(s.hilt, s.skel));
    }

    // ---- Field Dressing (combat-only cooldown), Steady Hands, Bitter Measure with a real potion ----
    private IEnumerator AB2Dressing() {
        yield return AB2Setup();
        var s = a2;
        var run = GameSession.Run;
        GiveAbility(s.dressing);
        SetPlayerHealth(100, 50);
        string log = LogMark();
        int round = GC.GetRoundNumber();
        Check("Dressing: TryUse klappt", s.ab.TryUse(s.dressing, null));
        Check("Dressing: heilt 20, Zug verbraucht, Logzeile", P.GetHealth() == 70 && GC.GetRoundNumber() == round + 1 && LogSince(log).Contains("You bind the wound. It holds, for now."), "Leben " + P.GetHealth());
        Check("Dressing: Abklingzeit nach dem Benutzen 30", s.ab.GetRemainingCooldown(s.dressing) == 30, "rest " + s.ab.GetRemainingCooldown(s.dressing));

        // Only combat turns count: three turns without an awake enemy change nothing.
        yield return Press(Key.Space);
        yield return Press(Key.Space);
        yield return Press(Key.Space);
        Check("Dressing: Züge ohne wachen Gegner zählen nicht", s.ab.GetRemainingCooldown(s.dressing) == 30 && !GC.AnyEnemyAwake(), "rest " + s.ab.GetRemainingCooldown(s.dressing));
        SkeletonNextToPlayer();
        SetPlayerHealth(300, 300);
        Check("Skelett daneben: Gegner wach", GC.AnyEnemyAwake());
        yield return Press(Key.Space);
        yield return Press(Key.Space);
        yield return Press(Key.Space);
        Check("Dressing: drei Kampfzüge zählen 30 -> 27", s.ab.GetRemainingCooldown(s.dressing) == 27, "rest " + s.ab.GetRemainingCooldown(s.dressing));

        // Used in combat: the round of the use does not count either.
        run.SetCooldown("field_dressing", 0);
        Check("Dressing im Kampf: klappt, Abklingzeit 30 (die Benutzungsrunde zählt nicht)", s.ab.TryUse(s.dressing, null) && s.ab.GetRemainingCooldown(s.dressing) == 30, "rest " + s.ab.GetRemainingCooldown(s.dressing));
        yield return Press(Key.Space);
        Check("Dressing: nächste Kampfrunde 29", s.ab.GetRemainingCooldown(s.dressing) == 29);
        log = LogMark();
        round = GC.GetRoundNumber();
        Check("Dressing: nicht bereit, Grund im Log, kein Zug", !s.ab.TryUse(s.dressing, null) && GC.GetRoundNumber() == round && LogSince(log).Contains("Field Dressing is not ready (29 turns)."), LogSince(log));

        // Never above the maximum.
        run.SetCooldown("field_dressing", 0);
        SkeletonAway();
        SetPlayerHealth(100, 95);
        Check("Dressing: nie über das Maximum", s.ab.TryUse(s.dressing, null) && P.GetHealth() == 100, "Leben " + P.GetHealth());

        // Full health: refused like the potion, no turn, no cooldown (Luke, 2026-12-01).
        run.SetCooldown("field_dressing", 0);
        SetPlayerHealth(100, 100);
        int roundFull = GC.GetRoundNumber();
        string logFull = LogMark();
        Check("Dressing bei vollem Leben: abgelehnt, Grund im Log, kein Zug, keine Abklingzeit",
            !s.ab.CanUse(s.dressing, out string fullReason) && fullReason == "You are already at full health."
            && !s.ab.TryUse(s.dressing, null) && GC.GetRoundNumber() == roundFull && s.ab.GetRemainingCooldown(s.dressing) == 0
            && LogSince(logFull).Contains("You are already at full health."), fullReason + " | " + LogSince(logFull));

        // Steady Hands: 30 -> 20.
        run.SetCooldown("field_dressing", 0);
        GiveAbility(s.steady);
        SetPlayerHealth(100, 10);
        Check("Steady Hands: wirksame Abklingzeit 20, Benutzen setzt 20", s.ab.GetEffectiveCooldown(s.dressing) == 20 && s.ab.TryUse(s.dressing, null) && s.ab.GetRemainingCooldown(s.dressing) == 20 && P.GetHealth() == 30,
            "eff " + s.ab.GetEffectiveCooldown(s.dressing) + " rest " + s.ab.GetRemainingCooldown(s.dressing) + " Leben " + P.GetHealth());

        // Bitter Measure: potions +10 (a real potion from the pack).
        Check("Ohne Bitter Measure: Trank-Heilung unverändert", s.ab.ModifyPotionHeal(10) == 10 && s.ab.ModifyPotionHeal(0) == 0 && s.ab.ModifyPotionHeal(-4) == -4);
        SetPlayerHealth(100, 40);
        Check("Trank ins Pack", Pack.TryAdd(Potion) && Pack.TryAdd(Potion));
        round = GC.GetRoundNumber();
        P.UseItem(Pack.Find(Potion));
        Check("Trank ohne Bitter Measure: +10, ein Zug", P.GetHealth() == 50 && GC.GetRoundNumber() == round + 1, "Leben " + P.GetHealth());
        GiveAbility(s.bitter);
        Check("Mit Bitter Measure: ModifyPotionHeal 10 -> 20, 0 und negativ bleiben", s.ab.ModifyPotionHeal(10) == 20 && s.ab.ModifyPotionHeal(0) == 0 && s.ab.ModifyPotionHeal(-4) == -4);
        P.UseItem(Pack.Find(Potion));
        Check("Trank mit Bitter Measure: +20", P.GetHealth() == 70, "Leben " + P.GetHealth());
        SetPlayerHealth(100, 95);
        Check("Trank heilt nie über das Maximum", Pack.TryAdd(Potion) && Do(() => P.UseItem(Pack.Find(Potion))) && P.GetHealth() == 100, "Leben " + P.GetHealth());
    }

    // ---- Not Yet Written Off ----
    private IEnumerator AB2CheatDeath() {
        yield return AB2Setup();
        var s = a2;
        Check("Ohne die Passive: kein Todesschutz", !s.ab.TryCheatDeath() && s.changes == 0);
        GiveAbility(s.notyet);
        SkeletonNextToPlayer();
        SetPlayerHealth(100, 1);
        string log = LogMark();
        yield return Press(Key.Space);
        Check("Tödlicher Treffer: Spieler lebt mit 1 Leben, kein Game Over", P.GetIsAlive() && P.GetHealth() == 1 && !GC.IsGameOver(), "Leben " + P.GetHealth());
        Check("Logzeile 'You should be dead. The seal in your helm says otherwise.'", LogSince(log).Contains("You should be dead. The seal in your helm says otherwise."), LogSince(log));
        Check("Eigene Abklingzeit 100 nach der Runde (zählt jeden Zug)", s.ab.GetRemainingCooldown(s.notyet) == 100, "rest " + s.ab.GetRemainingCooldown(s.notyet));
        Check("Changed beim Fangen gefeuert", s.changes >= 1, "changes " + s.changes);
        yield return Press(Key.Space);
        Check("In der Abklingzeit trifft das Skelett nochmal: kein zweites Fangen", !P.GetIsAlive() && GC.IsGameOver(), "lebt " + P.GetIsAlive());
    }

    // ---- Changed fires for every change the bar or the window shows ----
    private IEnumerator AB2Changed() {
        yield return AB2Setup();
        var s = a2;
        var run = GameSession.Run;
        int c0 = s.changes;
        s.ab.AddSkillPoint();
        Check("AddSkillPoint: +1 Punkt, Changed", s.ab.SkillPoints == 1 && s.changes == c0 + 1);
        int level = (int)F(P, "level");
        P.AddXp((int)F(P, "xpToNextLevel") - (int)F(P, "xp"));
        Check("Level-Up über PlayerController: +1 Punkt, Changed", (int)F(P, "level") == level + 1 && s.ab.SkillPoints == 2 && s.changes == c0 + 2, "changes " + s.changes + " Punkte " + s.ab.SkillPoints);
        c0 = s.changes;
        Check("Lernen: Changed", s.ab.Learn(s.tree.FindNode(s.hilt)) && s.changes == c0 + 1);

        // Use fires; a refusal does not.
        SkeletonNextToPlayer();
        c0 = s.changes;
        Check("Benutzen: Changed", s.ab.TryUse(s.hilt, s.skel) && s.changes > c0);
        c0 = s.changes;
        Check("Ablehnung: kein Changed", !s.ab.TryUse(s.hilt, s.skel) && s.changes == c0);

        // Tick fires (an ability is cooling down).
        c0 = s.changes;
        yield return Press(Key.Space);
        Check("Abklingzeit-Tick: Changed", s.changes > c0);

        // Guard consumed and cheat death, called on their own so nothing else fires.
        run.cooldowns.Clear();
        run.guardCharged = false;
        c0 = s.changes;
        Check("Keine Ladung: TryConsumeGuard false, kein Changed", !s.ab.TryConsumeGuard(s.skel) && s.changes == c0);
        run.guardCharged = true;
        Check("Ladung verbraucht: true, Ladung weg, Changed", s.ab.TryConsumeGuard(s.skel) && !run.guardCharged && s.changes == c0 + 1);
        GiveAbility(s.notyet);
        c0 = s.changes;
        Check("Todesschutz außerhalb der Gegnerrunde: Abklingzeit genau 100, Changed", s.ab.TryCheatDeath() && s.ab.GetRemainingCooldown(s.notyet) == 100 && s.changes == c0 + 1, "rest " + s.ab.GetRemainingCooldown(s.notyet));
        c0 = s.changes;
        Check("Todesschutz in der Abklingzeit: false, kein Changed", !s.ab.TryCheatDeath() && s.changes == c0);

        // Right click while aiming shows no enemy info.
        TeleportPlayerWithCamera(P.GetXY());
        var info = (EntityInfoTabScript)F(GC, "entityInfoTabScript");
        info.SetActive(false);
        AbilityTargeting.Begin(s.brace);
        yield return Click(s.skel.GetXY(), MouseButton.Right);
        Check("Rechtsklick im Zielmodus: keine Gegner-Info", !info.GetActive());
        AbilityTargeting.Cancel();
        yield return Click(s.skel.GetXY(), MouseButton.Right);
        Check("Rechtsklick ohne Zielmodus: Gegner-Info wie bisher", info.GetActive());
    }
}
#endif
