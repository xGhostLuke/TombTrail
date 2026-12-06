#if UNITY_EDITOR
using System.Collections;
using System.Linq;

using Scripts;

using UnityEngine;
using UnityEngine.InputSystem;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// OW11 (balancing of the cave passage, 2026-11-28): fresh run from the village, ring quest like a player, the Broken Sword
// as reward, equipped over the pack window, then on foot to the stairs (79,21). Two variants, each its own run:
// "direkt" steps towards the stairs and hits whatever stands next to it, "vorsichtig" waits until an enemy is next to it.
// Reuses OW3 (ring quest), S13 (equip by click) and FightGuardian (fight loop, DG3/DG4) of this driver.
public partial class AgentPlaytest {
    private IEnumerator OW11Cave() {
        yield return CavePassage("direkt", false);
        yield return Reload(); // a new run: session reset, scene loaded again
        yield return CavePassage("vorsichtig", true);
    }

    private void CameraOnPlayer2() {
        var cam = Camera.main;
        cam.transform.position = new Vector3(P.transform.position.x, P.transform.position.y, cam.transform.position.z);
    }

    private static Key KeyTowards(Vector2Int from, Vector2Int to) {
        var d = to - from;
        return d.x > 0 ? Key.D : d.x < 0 ? Key.A : d.y > 0 ? Key.S : Key.W;
    }

    private IEnumerator CavePassage(string variant, bool careful) {
        yield return Frames(2);
        string v = "Höhle " + variant + ": ";
        var sword = (WeoponObeject)Sword;
        Check(v + "frischer Lauf im Dorf, ohne Waffe, Schaden 5", P.GetXY() == OwStart && P.getEntityWeopon() == null && P.GetAttackDamage() == 5 && !Has(sword) && P.GetHealth() == 50,
            P.GetXY() + " " + PlayerValues());
        Check(v + "Skelette halten 20 Leben und schlagen mit 7, Gruftwächter 40 Leben, Fledermaus 10/10 (Prefabs)", Asset<GameObject>("Assets/Prefabs/Skeleton.prefab").GetComponent<EnemyController>().GetMaxHealth() == 20
            && Asset<GameObject>("Assets/Prefabs/Skeleton.prefab").GetComponent<EnemyController>().GetAttackDamage() == 7
            && Asset<GameObject>("Assets/Prefabs/CryptGuardian.prefab").GetComponent<EnemyController>().GetMaxHealth() == 40
            && Asset<GameObject>("Assets/Prefabs/Bat.prefab").GetComponent<EnemyController>().GetMaxHealth() == 10
            && Asset<GameObject>("Assets/Prefabs/Bat.prefab").GetComponent<EnemyController>().GetAttackDamage() == 10);

        // Ring quest as a player does it (OW3).
        TeleportPlayerWithCamera(OwNextToVillager);
        yield return AcceptRingOffer();
        Check(v + "Ring-Auftrag angenommen", TheQuest.state == QuestState.Accepted, TheQuest.state.ToString());
        TeleportPlayerWithCamera(OwNextToRingBat);
        var bat = FindSpawn("RingBat", OwRingBat).GetComponent<EnemyController>();
        yield return Click(OwRingBat);
        yield return Click(OwRingBat);
        Check(v + "Ring-Bat tot", !bat.GetIsAlive() && P.GetIsAlive(), "hp " + P.GetHealth());
        yield return Press(Key.W);
        if (Elements.Length == 0) {
            Check(v + "Ring in der Liste", false);
            yield break;
        }
        Elements[0].PressedOnListElement();
        yield return Frames(3);
        Check(v + "Ring getragen", Has(Ring));
        TeleportPlayerWithCamera(OwNextToVillager);
        int level = (int)F(P, "level");
        yield return Press(Key.E);
        Check(v + "Bewohner nimmt den Ring", TheQuest.state == QuestState.Done && !Has(Ring) && DialogueBody.Contains("My ring!"), DialogueBody);
        Check(v + "Broken Sword liegt im Pack", Has(sword), PackValues());
        Check(v + "Log: Schwert erhalten", LogText.Contains("You receive Sword from Oswin Tallow."), LogText.Replace("\n", " / "));
        Check(v + "Level-up, volle Heilung", (int)F(P, "level") == level + 1 && P.GetHealth() == P.GetMaxHealth(), PlayerValues());
        yield return Press(Key.E);
        Check(v + "Fenster zu", !DialogueOpen);

        // Equip it like a player: open the pack, click the entry, close the pack.
        yield return OpenWindow();
        var entry = Pack.Find(sword);
        if (entry == null) {
            Check(v + "Schwert im Fenster", false);
            yield break;
        }
        yield return ClickAt(ScreenOfArea(entry.X, entry.Y, entry.Size));
        yield return OpenWindow(); // I again: closes it
        Check(v + "Schwert angelegt, Anzeige und Schaden 15", P.getEntityWeopon() == sword && WeaponDisplay.sprite == sword.ItemSprite && WeaponDisplay.color == Color.white && P.GetAttackDamage() == 15 && !Has(sword),
            DisplayValues() + " dmg " + P.GetAttackDamage());

        // On foot to the stairs, from the village.
        int entranceHp = -1, stairsHp = -1, hits = 0, waits = 0, steps = 0, quietWaits = 0, turns = 0, maxHp = P.GetMaxHealth(), maxAdjacent = 0;
        bool arrived = false;
        for (int i = 0; i < 400 && P.GetIsAlive() && !GC.IsGameOver(); i++) {
            var me = P.GetXY();
            if (entranceHp < 0 && me.x >= 61) entranceHp = P.GetHealth();
            var foes = FindObjectsByType<EnemyController>().Where(e => e.GetIsAlive() && e.getStatus() == EntityStatus.Hostile && e.GetEntityName() != "Dummie").ToArray();
            var adjacent = foes.FirstOrDefault(e => GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y) == 1);
            maxAdjacent = Mathf.Max(maxAdjacent, foes.Count(e => GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y) == 1));
            if (adjacent != null) {
                CameraOnPlayer2();
                yield return Click(adjacent.GetXY());
                hits++;
                turns++;
                quietWaits = 0;
                continue;
            }
            // Careful: while an awake enemy is close, let it come (at most 10 turns in a row, so a stuck one cannot stall the run).
            if (careful && quietWaits < 10 && foes.Any(e => GC.GetDistanceToTile(me.x, me.y, e.GetXY().x, e.GetXY().y) <= 8)) {
                yield return Press(Key.Space);
                waits++;
                turns++;
                quietWaits++;
                continue;
            }
            quietWaits = 0;
            var path = PathTo(OwStairs);
            if (path == null) {
                yield return Press(Key.Space); // the way is blocked for now (an enemy in the passage)
                waits++;
                turns++;
                continue;
            }
            if (path.Count == 1) {
                stairsHp = P.GetHealth();
                arrived = true;
            }
            yield return Press(KeyTowards(me, path[0]));
            steps++;
            turns++;
            if (arrived) break;
        }
        if (arrived) yield return WaitForScene("Dungeon1");
        Debug.Log("[PLAYTEST] KAMPF Höhle " + variant + ": Leben am Höhleneingang " + entranceHp + "/" + maxHp + ", an der Treppe " + stairsHp + "/" + maxHp + ", " + turns + " Züge (" + steps + " Schritte, " + hits + " Schläge, " + waits + " Wartezüge), höchstens "
            + maxAdjacent + " Gegner gleichzeitig angrenzend" + (P.GetIsAlive() ? "" : ", tot auf " + ToOld(P.GetXY())));
        Check(v + "Höhleneingang und Treppe erreicht", entranceHp > 0 && arrived, "Eingang " + entranceHp + " Treppe " + stairsHp);
        Check(v + "Dungeon1 geladen, Spieler lebt", SceneName == "Dungeon1" && P.GetHealth() > 0 && P.GetIsAlive(), SceneName + " hp " + P.GetHealth());
        if (!careful) {
            // Since step 3b (A* sees the figures) the second skeleton of the east room walks around the first instead of
            // queueing behind it, so both strike together. With 10 damage each the straight walk was fatal (dead on (74,25));
            // step 4b (2026-12-06) set the skeleton to 7 damage: the walk survives, but only just (8/60 at the stairs).
            Check(v + "Skelette gehen umeinander herum und greifen zu zweit an", maxAdjacent >= 2, "höchstens " + maxAdjacent + " angrenzend");
            Check(v + "direkter Lauf knapp: an der Treppe höchstens ein Drittel Leben", arrived && stairsHp * 3 <= maxHp, "Treppe " + stairsHp + "/" + maxHp);
        }
    }
}
#endif
