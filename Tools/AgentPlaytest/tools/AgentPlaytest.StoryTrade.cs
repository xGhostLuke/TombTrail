#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using TMPro;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
// Plan "TombTrail Tarnwick und erste Story", wave A track T (step 7: TR1). Owned by that track only.
public partial class AgentPlaytest {
    private const string TradePrefabAsset = "Assets/Prefabs/UI/TradeWindow.prefab";
    private const string WennaStockAsset = "Assets/Items/Merchants/WennaStock.asset";

    // Own entry point: RunOpenWorld filters on "OW" and RunSession on "SC,ST", TR1 is neither.
    public static void RunTrade() {
        Environment.SetEnvironmentVariable("AGENT_SCENE", OpenWorldScene);
        Environment.SetEnvironmentVariable("AGENT_ONLY", "TR");
        EditorSceneManager.OpenScene(OpenWorldScene);
        EditorApplication.isPlaying = true;
    }

    private void AddStoryTradeSteps(Dictionary<string, Func<IEnumerator>> d) {
        if (!OnOpenWorld) return;
        d["ST7 TR1 Handel mit Mark"] = TR1Trade;
    }

    private MerchantStock WennaStock { get { return Asset<MerchantStock>(WennaStockAsset); } }

    private TradeWindowScript SpawnTradeWindow() {
        // Step 9 puts one into the Canvas of OpenWorld: use it, a second one would make "exactly one window" wrong.
        var existing = FindAnyObjectByType<TradeWindowScript>(FindObjectsInactive.Include);
        if (existing != null) return existing;
        var prefab = Asset<GameObject>(TradePrefabAsset);
        var canvas = GameObject.Find("Canvas");
        var go = Instantiate(prefab, canvas.transform, false);
        go.name = "TradeWindow";
        go.transform.SetAsLastSibling();
        return go.GetComponent<TradeWindowScript>();
    }

    private CanvasGroup TradeGroup(TradeWindowScript t) { return (CanvasGroup)F(t, "cg"); }

    private string TradeText(TradeWindowScript t, string field) { return ((TextMeshProUGUI)F(t, field)).text; }

    private System.Collections.IList TradeRowList(TradeWindowScript t) { return (System.Collections.IList)F(t, "rows"); }

    private string TradeRows(TradeWindowScript t) {
        var parts = new List<string>();
        foreach (var row in TradeRowList(t)) parts.Add(((TextMeshProUGUI)F(row, "label")).text);
        return string.Join(" | ", parts);
    }

    private int PackCount(ItemObject item) { return Pack.Entries.Where(x => x.Item == item).Sum(x => x.Count); }

    private TextMeshProUGUI PackMarks {
        get { return Window.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(x => x.gameObject.name == "Marks"); }
    }

    // ---- TR1: buy with marks (step 7) ----
    private IEnumerator TR1Trade() {
        yield return Frames(2);
        var potion = Potion;
        var stock = WennaStock;
        Check("Trank kostet 8 Mark", potion != null && potion.value == 8, potion == null ? "fehlt" : potion.value.ToString());
        Check("WennaStock: Heiltrank, Vorrat 3", stock != null && stock.offers.Count == 1 && stock.offers[0].item == potion && stock.offers[0].startStock == 3,
            stock == null ? "fehlt" : stock.offers.Count + " Eintraege");
        Check("Prefab TradeWindow vorhanden", Asset<GameObject>(TradePrefabAsset) != null);
        if (potion == null || stock == null || Asset<GameObject>(TradePrefabAsset) == null) yield break;

        var win = SpawnTradeWindow();
        yield return Frames(2);
        Check("Fenster zu Beginn unsichtbar und blockiert nichts", TradeGroup(win).alpha == 0f && !TradeGroup(win).blocksRaycasts && !win.IsOpen && !win.BlocksPlayer());
        Check("Genau ein Fenster in der Szene", FindObjectsByType<TradeWindowScript>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 1);

        // Mark display in the pack window: drawn by code, follows the number, inside the screen when the pack is open.
        Check("Packfenster: Mark-Anzeige 'Marks: 0'", PackMarks != null && PackMarks.text == "Marks: 0", PackMarks == null ? "fehlt" : PackMarks.text);
        GameSession.Run.marks = 10;
        yield return Frames(2);
        Check("Packfenster: Anzeige folgt dem Zaehler (10)", PackMarks.text == "Marks: 10", PackMarks.text);
        yield return Press(Key.I);
        yield return Frames(2);
        var corners = new Vector3[4];
        PackMarks.rectTransform.GetWorldCorners(corners);
        bool inside = corners.All(c => c.x >= 0 && c.x <= Screen.width && c.y >= 0 && c.y <= Screen.height);
        Check("Packfenster offen: Mark-Anzeige ganz im Bild", inside && WindowGroup.alpha == 1f, corners[0] + " " + corners[2] + " screen " + Screen.width + "x" + Screen.height);
        if (Environment.GetEnvironmentVariable("AGENT_SNAP_DIR") != null) Snap("trade_pack.png");
        yield return Press(Key.I);

        // ---- Buy with 10 marks: marks 2, pack +1, stock -1 ----
        Pack.Clear();
        GameSession.Run.marks = 10;
        int before = PackCount(potion);
        win.Open("wenna", stock);
        yield return Frames(2);
        Check("Offen: sichtbar, blockiert Spieler und Klicks", TradeGroup(win).alpha == 1f && TradeGroup(win).blocksRaycasts && win.IsOpen && win.BlocksPlayer());
        string rows = TradeRows(win);
        Check("Liste: Name, Preis, Restvorrat", TradeRowList(win).Count == 1 && rows.Contains("WeakPotion") && rows.Contains("8 marks") && rows.Contains("x3"), rows);
        Check("Fenster zeigt Mark 10", TradeText(win, "marksText") == "Marks: 10", TradeText(win, "marksText"));
        if (Environment.GetEnvironmentVariable("AGENT_SNAP_DIR") != null) Snap("trade_window.png");
        yield return PressRaw(Key.Digit1);
        yield return Frames(2);
        Check("Kauf per Ziffer 1: Mark 2", GameSession.Run.marks == 2, GameSession.Run.marks.ToString());
        Check("Kauf: Pack +1 Trank", PackCount(potion) == before + 1, before + " -> " + PackCount(potion));
        Check("Kauf: Vorrat -1 (verkauft 1, Zeile x2)", GameSession.Run.GetSold("wenna", potion) == 1 && TradeRows(win).Contains("x2"), TradeRows(win));
        Check("Kauf: Logzeile", LogText.Contains("You buy WeakPotion for 8 marks."), LogText);
        Check("Kauf: Anzeige im Fenster 2 Mark, im Pack 2 Mark", TradeText(win, "marksText") == "Marks: 2" && PackMarks.text == "Marks: 2", PackMarks.text);

        // ---- Too few marks: log line, nothing changes ----
        int packBefore = Pack.Entries.Count;
        yield return PressRaw(Key.Enter);
        yield return Frames(2);
        Check("Zu wenig Mark: Mark 2, Trank und Vorrat gleich", GameSession.Run.marks == 2 && PackCount(potion) == before + 1 && GameSession.Run.GetSold("wenna", potion) == 1 && Pack.Entries.Count == packBefore,
            GameSession.Run.marks + " " + PackCount(potion) + " " + GameSession.Run.GetSold("wenna", potion));
        Check("Zu wenig Mark: Logzeile", LogText.Contains("You need 8 marks for the WeakPotion, you have 2."), LogText);
        GameSession.Run.marks = 0;
        yield return PressRaw(Key.Digit1);
        yield return Frames(2);
        Check("0 Mark: Logzeile, keine Aenderung", GameSession.Run.marks == 0 && PackCount(potion) == before + 1 && GameSession.Run.GetSold("wenna", potion) == 1 && LogText.Contains("you have 0."),
            GameSession.Run.marks + " " + PackCount(potion));

        // ---- Keys on a list of two: arrows (wrap), Enter, Escape; click ----
        var bread = ScriptableObject.CreateInstance<ItemObject>();
        bread.name = "TestBread";
        bread.value = 5;
        bread.MaxStack = 3;
        var two = ScriptableObject.CreateInstance<MerchantStock>();
        two.offers = new List<MerchantOffer> { new MerchantOffer { item = potion, startStock = 3 }, new MerchantOffer { item = bread, startStock = 2 } };
        yield return PressRaw(Key.Escape);
        yield return Frames(2);
        Check("Escape schliesst: unsichtbar, nichts mehr blockiert", !win.IsOpen && TradeGroup(win).alpha == 0f && !TradeGroup(win).blocksRaycasts && !win.BlocksPlayer());
        GameSession.Run.marks = 20;
        win.Open("tester", two);
        yield return Frames(2);
        Check("Zwei Zeilen, erste gewaehlt", TradeRowList(win).Count == 2 && (int)F(win, "selected") == 0, TradeRows(win));
        yield return PressRaw(Key.DownArrow);
        Check("Pfeil runter: zweite Zeile", (int)F(win, "selected") == 1);
        yield return PressRaw(Key.DownArrow);
        Check("Pfeil runter am Ende: springt nach oben", (int)F(win, "selected") == 0);
        yield return PressRaw(Key.UpArrow);
        Check("Pfeil hoch am Anfang: springt nach unten", (int)F(win, "selected") == 1);
        yield return PressRaw(Key.Enter);
        yield return Frames(2);
        Check("Enter kauft die gewaehlte Zeile (Brot): Mark 15, Vorrat -1", GameSession.Run.marks == 15 && GameSession.Run.GetSold("tester", bread) == 1 && PackCount(bread) == 1,
            GameSession.Run.marks + " " + PackCount(bread));
        Check("Anderer Haendler zaehlt eigenen Vorrat", GameSession.Run.GetSold("wenna", potion) == 1 && GameSession.Run.GetSold("tester", potion) == 0);
        // A real click on the first line.
        var btn = (Button)F(TradeRowList(win)[0], "button");
        var rc = new Vector3[4];
        ((RectTransform)btn.transform).GetWorldCorners(rc);
        yield return ClickAtRaw(new Vector2(( rc[0].x + rc[2].x ) / 2f, ( rc[0].y + rc[2].y ) / 2f));
        yield return Frames(2);
        Check("Klick auf Zeile 1 kauft den Trank: Mark 7", GameSession.Run.marks == 7 && GameSession.Run.GetSold("tester", potion) == 1 && PackCount(potion) == before + 2,
            GameSession.Run.marks + " sold " + GameSession.Run.GetSold("tester", potion));
        yield return PressRaw(Key.Escape);
        yield return Frames(2);

        // ---- Full pack prevents the purchase ----
        Pack.Clear();
        var filler = ScriptableObject.CreateInstance<ItemObject>();
        filler.name = "Filler";
        filler.MaxStack = 1;
        int filled = 0;
        while (Pack.TryAdd(filler)) filled++;
        GameSession.Run.marks = 30;
        int soldBefore = GameSession.Run.GetSold("wenna", potion);
        win.Open("wenna", stock);
        yield return Frames(2);
        yield return PressRaw(Key.Digit1);
        yield return Frames(2);
        Check("Voller Pack (" + filled + " Felder): kein Kauf, Mark 30, Vorrat gleich", GameSession.Run.marks == 30 && GameSession.Run.GetSold("wenna", potion) == soldBefore && PackCount(potion) == 0,
            GameSession.Run.marks + " sold " + GameSession.Run.GetSold("wenna", potion));
        Check("Voller Pack: Logzeile", LogText.Contains("No room for WeakPotion in your pack."), LogText);
        yield return PressRaw(Key.Escape);
        yield return Frames(2);

        // ---- Stock: 3 purchases in total, then sold out although marks are left ----
        Pack.Clear();
        GameSession.Run.stock.Clear();
        GameSession.Run.marks = 30;
        win.Open("wenna", stock);
        yield return Frames(2);
        for (int i = 0; i < 3; i++) {
            yield return PressRaw(Key.Digit1);
            yield return Frames(2);
        }
        Check("Nach 3 Kaeufen: Vorrat 0, Mark 6, 3 Traenke", GameSession.Run.GetSold("wenna", potion) == 3 && stock.GetRemaining("wenna", stock.offers[0]) == 0 && GameSession.Run.marks == 6 && PackCount(potion) == 3,
            GameSession.Run.GetSold("wenna", potion) + " " + GameSession.Run.marks + " " + PackCount(potion));
        Check("Zeile zeigt 'sold out'", TradeRows(win).Contains("sold out"), TradeRows(win));
        GameSession.Run.marks = 30;
        yield return PressRaw(Key.Digit1);
        yield return Frames(2);
        Check("Vorrat 0: nicht kaufbar, Mark 30, Pack gleich", GameSession.Run.marks == 30 && PackCount(potion) == 3 && GameSession.Run.GetSold("wenna", potion) == 3 && LogText.Contains("sold out"),
            GameSession.Run.marks + " " + PackCount(potion));
        if (Environment.GetEnvironmentVariable("AGENT_SNAP_DIR") != null) Snap("trade_soldout.png");
        yield return PressRaw(Key.Escape);
        yield return Frames(2);
        GameSession.Run.marks = 6;
        string after = GameSession.Run.marks + "/" + GameSession.Run.GetSold("wenna", potion);

        // ---- Marks and sold amounts survive Dungeon1 and back ----
        TeleportPlayerWithCamera(OwNextToStairs);
        yield return Press(Key.D);
        yield return WaitForScene("Dungeon1");
        Check("In Dungeon1: Mark und verkaufte Menge gleich", SceneName == "Dungeon1" && GameSession.Run.marks + "/" + GameSession.Run.GetSold("wenna", potion) == after, SceneName + " " + GameSession.Run.marks);
        yield return Press(Key.W);
        yield return WaitForScene("OpenWorld");
        yield return Frames(2);
        Check("Zurueck: Mark und verkaufte Menge gleich", GameSession.Run.marks + "/" + GameSession.Run.GetSold("wenna", potion) == after, GameSession.Run.marks + "/" + GameSession.Run.GetSold("wenna", potion));
        Check("Zurueck: Mark-Anzeige im Packfenster 'Marks: 6'", PackMarks != null && PackMarks.text == "Marks: 6", PackMarks == null ? "fehlt" : PackMarks.text);
        var win2 = SpawnTradeWindow();
        yield return Frames(2);
        win2.Open("wenna", WennaStock);
        yield return Frames(2);
        Check("Neues Fenster nach dem Wechsel: Vorrat weiter 0", TradeRows(win2).Contains("sold out") && GameSession.Run.marks == 6, TradeRows(win2));
    }
}
#endif
