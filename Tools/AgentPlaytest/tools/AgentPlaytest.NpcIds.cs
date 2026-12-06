#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using Scripts;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.SceneManagement;

// Test driver of the agent (Tools/AgentPlaytest).
// KS5 (plan "TombTrail Kartensystem", step 5): villagers are found by npcId, quests deliver to a recipientId. Per scene: every
// npcId exists exactly once, every delivery resolves to a villager that is there (NpcController.IdProblems and a lookup with
// NpcController.Find); in OpenWorld all five stand under MapSpawns as spawns of the map and the WorldBuilder's report is clean;
// Level1 keeps its two hand-placed villagers (oswin, fenn); Dungeon1 has none. A last scenario feeds IdProblems with broken
// villagers (doubled id, empty id, delivery to nobody) and expects every one of them to be named.
// Only with RunNpcIds (filter KS5). Keys start with "T0 ": AgentPlaytest.Start moves "Bat (2)" for every other prefix.
public partial class AgentPlaytest {
    public static void RunNpcIds() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "KS5");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private void AddNpcIdSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!( Environment.GetEnvironmentVariable("AGENT_ONLY") ?? "" ).Contains("KS5")) return;
        d["T0 KS5 OpenWorld"] = () => KS5Scene("OpenWorld");
        d["T0 KS5 Level1"] = () => KS5Scene("Level1");
        d["T0 KS5 Dungeon1"] = () => KS5Scene("Dungeon1");
        d["T0 KS5 Prüfung erkennt Fehler"] = KS5Detects;
    }

    private IEnumerator KS5Scene(string scene) {
        if (SceneName != scene) {
            SceneManager.LoadScene(scene);
            yield return WaitForScene(scene);
            yield return Frames(3);
        }
        Check("KS5 " + scene + ": Szene geladen", SceneName == scene, SceneName);
        var npcs = FindObjectsByType<NpcController>(FindObjectsInactive.Include).ToList();
        string ids = string.Join(",", npcs.Select(n => n.NpcId).OrderBy(i => i));
        Check("KS5 " + scene + ": jede npcId genau einmal, jeder Empfänger löst auf (" + npcs.Count + " Bewohner: " + ids + ")",
            NpcController.IdProblems(npcs).Count == 0, string.Join(" | ", NpcController.IdProblems(npcs)));
        Check("KS5 " + scene + ": jeder Bewohner ist über NpcController.Find(npcId) erreichbar", npcs.All(n => NpcController.Find(n.NpcId) == n));
        foreach (var npc in npcs) {
            foreach (var quest in AllQuestsOf(npc).Where(q => q.kind == QuestKind.Deliver)) {
                var recipient = NpcController.Find(quest.recipientId);
                Check("KS5 " + scene + ": Lieferung '" + quest.id + "' von " + npc.NpcId + " geht an '" + quest.recipientId + "' (" + ( recipient == null ? "niemand" : (string)F(recipient, "npcName") ) + ")",
                    recipient != null && recipient != npc);
            }
        }

        if (scene == "OpenWorld") {
            var expected = new[] { "bram", "fenn", "oswin", "tamsin", "wenna" };
            var spawnRoot = GameObject.Find(WorldBuilder.SpawnRootName);
            Check("KS5 OpenWorld: die fünf Bewohner, wie festgelegt", ids == string.Join(",", expected), ids);
            Check("KS5 OpenWorld: alle Bewohner sind Spawns der Karte (unter MapSpawns), keine handgesetzten", spawnRoot != null && npcs.All(n => n.transform.parent == spawnRoot.transform));
            var report = WorldBuilder.Current.LastReport;
            Check("KS5 OpenWorld: Bericht des WorldBuilder nennt die fünf ids und keine Probleme", report.problems.Count == 0 && report.npcs.OrderBy(i => i).SequenceEqual(expected) && report.notes.Count == 0, report.ToString());
            Check("KS5 OpenWorld: Oswin hat seam und ring, Fenn die Lieferung parcel", QuestIdsOf(NpcController.Find("oswin")) == "seam,ring" && QuestIdsOf(NpcController.Find("fenn")) == "parcel");
            Check("KS5 OpenWorld: Wenna handelt (merchantId wenna), die anderen nicht", (string)F(NpcController.Find("wenna"), "merchantId") == "wenna" && npcs.Where(n => n.NpcId != "wenna").All(n => (string)F(n, "merchantId") == ""));
            Check("KS5 OpenWorld: jeder Bewohner steht auf einem belegten Feld", npcs.All(n => GC.GetTileValue((int)F(n, "x"), (int)F(n, "y")) == TileValue.Npc));
        } else if (scene == "Level1") {
            Check("KS5 Level1: Bewohner und Reisender von Hand in der Szene, ids oswin und fenn", ids == "fenn,oswin" && npcs.All(n => n.transform.parent == null || n.transform.parent.name != WorldBuilder.SpawnRootName), ids);
        } else {
            Check("KS5 " + scene + ": keine Bewohner", npcs.Count == 0, ids);
        }
    }

    private static List<Quest> AllQuestsOf(NpcController npc) {
        var quests = new List<Quest> { (Quest)F(npc, "quest") };
        quests.AddRange((List<Quest>)F(npc, "moreQuests"));
        return quests.Where(q => q != null && q.dialogue != null).ToList();
    }

    private static string QuestIdsOf(NpcController npc) {
        return string.Join(",", AllQuestsOf(npc).Select(q => q.id));
    }

    // The check itself: three broken villagers must all be named, a sound pair must pass.
    private IEnumerator KS5Detects() {
        var dialogue = ScriptableObject.CreateInstance<DialogueObject>();
        var made = new List<GameObject>();
        NpcController Make(string name, string id, string deliversTo) {
            var go = new GameObject("KS5_" + name);
            made.Add(go);
            var npc = go.AddComponent<NpcController>();
            SetF(npc, "npcId", id);
            if (deliversTo != null) SetF(npc, "quest", new Quest { id = "ks5_" + name, kind = QuestKind.Deliver, recipientId = deliversTo, dialogue = dialogue });
            return npc;
        }
        var sound = new List<NpcController> { Make("a", "ks5a", "ks5b"), Make("b", "ks5b", null) };
        Check("KS5 Prüfung: ein sauberes Paar (Lieferung a an b) gibt keine Probleme", NpcController.IdProblems(sound).Count == 0, string.Join(" | ", NpcController.IdProblems(sound)));
        var twin = Make("twin", "ks5b", null);
        var doubled = NpcController.IdProblems(new List<NpcController>(sound) { twin });
        Check("KS5 Prüfung: doppelte npcId wird genannt", doubled.Count == 1 && doubled[0].Contains("ks5b"), string.Join(" | ", doubled));
        var empty = NpcController.IdProblems(new List<NpcController> { Make("nameless", "", null) });
        Check("KS5 Prüfung: leere npcId wird genannt", empty.Count == 1 && empty[0].Contains("no npcId"), string.Join(" | ", empty));
        var lost = NpcController.IdProblems(new List<NpcController> { Make("c", "ks5c", "ks5nobody") });
        Check("KS5 Prüfung: Lieferung an eine fehlende id wird genannt", lost.Count == 1 && lost[0].Contains("ks5nobody"), string.Join(" | ", lost));
        var noRecipient = NpcController.IdProblems(new List<NpcController> { Make("d", "ks5d", "") });
        Check("KS5 Prüfung: Lieferung ohne recipientId wird genannt", noRecipient.Count == 1 && noRecipient[0].Contains("no recipientId"), string.Join(" | ", noRecipient));
        Check("KS5 Prüfung: NpcController.Find kennt die neuen und keine leere id", NpcController.Find("ks5a") != null && NpcController.Find("") == null && NpcController.Find("ks5nobody") == null);
        foreach (var go in made) UnityEngine.Object.Destroy(go);
        UnityEngine.Object.Destroy(dialogue);
        yield return Frames(2);
        Check("KS5 Prüfung: zerstörte Testbewohner sind aus der Suche", NpcController.Find("ks5a") == null);
    }
}
#endif
