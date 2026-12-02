#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

using Scripts;

// Inventory scenarios of the agent's test driver. Lives outside the repository and is never committed.
public partial class AgentPlaytest {
    private void AddInventorySteps(Dictionary<string, Func<IEnumerator>> d) {
        d["S12 Regeln im Raster"] = S12Rules;
        d["S12 Startwaffe leer"] = S12NoStartWeapon;
        d["S12 Fenster mit I"] = S12Toggle;
        d["S12 Voller Rucksack"] = S12Full;
        d["S12 Ablegen und wieder aufheben"] = S12Drop;
        d["S12 Waffentausch"] = S12Swap;
        d["S12 Tausch ohne Platz"] = S12SwapNoRoom;
        d["S12 Quest-Gegenstand benutzen"] = S12QuestItemUse;
        d["S12 Klick aufs Fenster greift nicht an"] = S12ClickThrough;
        d["S12 Echte Klicks im Fenster"] = S12RealClicks;
        d["S12 Ziehen"] = S12Drag;
        d["S12 Bild"] = S12Picture;
        d["S13 Stapel"] = S13Stack;
        d["S13 Waffe weglegen"] = S13PutAway;
        d["S13 Beute am Boden"] = S13Ground;
    }

    private Inventory Pack { get { return P.GetInventory(); } }

    private bool Has(ItemObject item) { return Pack.Find(item) != null; }

    private InventoryWindowScript Window {
        get { return FindAnyObjectByType<InventoryWindowScript>(FindObjectsInactive.Include); }
    }

    private CanvasGroup WindowGroup { get { return Window.GetComponent<CanvasGroup>(); } }

    private float CellSize { get { return (float)F(Window, "cellSize"); } }

    private RectTransform GridRect { get { return (RectTransform)F(Window, "grid"); } }

    private ItemObject Sword { get { return Asset<ItemObject>("Assets/Items/Sword.asset"); } }

    private ItemObject Potion { get { return Asset<ItemObject>("Assets/Items/WeakPotion.asset"); } }

    private QuestItemObject Ring { get { return Asset<QuestItemObject>("Assets/Items/SilverRing.asset"); } }

    // Overlay canvas: world space of UI elements is screen space.
    private Vector2 ScreenOfCell(float x, float y) {
        Vector3 world = GridRect.TransformPoint(new Vector3(x * CellSize, -y * CellSize, 0f));
        return new Vector2(world.x, world.y);
    }

    private Vector2 ScreenOfArea(int x, int y, Vector2Int size) {
        return ScreenOfCell(x + size.x / 2f, y + size.y / 2f);
    }

    private IEnumerator ClickAt(Vector2 pos, MouseButton button = MouseButton.Left) {
        yield return SettleDialogue();
        yield return ClickAtRaw(pos, button);
    }

    private IEnumerator ClickAtRaw(Vector2 pos, MouseButton button = MouseButton.Left) {
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = pos });
        yield return Frames(3);
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = pos }.WithButton(button));
        yield return Frames(2);
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = pos });
        yield return Frames(3);
    }

    private IEnumerator Drag(Vector2 from, Vector2 to, bool rotate = false) {
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = from });
        yield return Frames(3);
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = from }.WithButton(MouseButton.Left));
        yield return Frames(2);
        for (int i = 1; i <= 6; i++) {
            var p = Vector2.Lerp(from, to, i / 6f);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = p }.WithButton(MouseButton.Left));
            yield return Frames(2);
        }
        if (rotate) {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.R));
            yield return Frames(2);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return Frames(2);
        }
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = to });
        yield return Frames(4);
    }

    private IEnumerator OpenWindow() {
        yield return Press(Key.I);
        Canvas.ForceUpdateCanvases();
        yield return Frames(2);
    }

    private IEnumerator S12Rules() {
        yield return null;
        var sword = Sword;
        var potion = Potion;

        var pack = new Inventory(4, 3);
        int changes = 0;
        pack.Changed += () => changes++;
        Check("Schwert 1x3", sword.GridWidth == 1 && sword.GridHeight == 3);
        Check("Trank 1x1", potion.GridWidth == 1 && potion.GridHeight == 1);
        for (int i = 0; i < 4; i++) Check("Schwert " + (i + 1) + " passt", pack.TryAdd(sword));
        Check("Vier Schwerter belegen die vier Spalten", pack.Entries.Select(e => e.X).OrderBy(x => x).SequenceEqual(new[] { 0, 1, 2, 3 }) && pack.Entries.All(e => e.Y == 0 && !e.Rotated));
        Check("Fünftes Schwert passt nicht", !pack.TryAdd(sword) && pack.Entries.Count == 4);
        Check("Vier Mal Changed", changes == 4, changes.ToString());

        pack = new Inventory(4, 3);
        var ring = Ring;
        for (int i = 0; i < 12; i++) Check("Ring " + (i + 1) + " passt", pack.TryAdd(ring));
        Check("13. Ring passt nicht", !pack.TryAdd(ring));
        Check("Find liefert den ersten", pack.Find(ring) == pack.Entries[0]);
        Check("Find mit null liefert nichts", pack.Find(null) == null);

        // Middle row taken: no column has three free cells, so only a turned sword fits.
        pack = new Inventory(4, 3);
        var row = new List<InventoryEntry>();
        for (int i = 0; i < 4; i++) { pack.TryAdd(ring); row.Add(pack.Entries[i]); }
        for (int i = 0; i < 4; i++) Check("Trank in die Mitte", pack.TryMove(row[i], i, 1, false));
        Check("Schwert passt nur gedreht", pack.TryAdd(sword) && pack.Find(sword).Rotated && pack.Find(sword).Size == new Vector2Int(3, 1) && pack.Find(sword).Y == 0, pack.Find(sword) == null ? "fehlt" : pack.Find(sword).X + "," + pack.Find(sword).Y);

        pack = new Inventory(4, 3);
        pack.TryAdd(sword);
        var entry = pack.Entries[0];
        Check("Rand: links raus", !pack.TryMove(entry, -1, 0, false));
        Check("Rand: unten raus", !pack.TryMove(entry, 0, 1, false));
        Check("Rand: gedreht rechts raus", !pack.TryMove(entry, 2, 0, true));
        Check("Fehlschlag lässt die Position", entry.X == 0 && entry.Y == 0 && !entry.Rotated);
        Check("Eigene Felder blockieren nicht", pack.TryMove(entry, 1, 0, false) && entry.X == 1);
        Check("Drehen klappt", pack.TryMove(entry, 1, 2, true) && entry.Size == new Vector2Int(3, 1) && entry.X == 1 && entry.Y == 2);
        pack.TryAdd(potion);
        var small = pack.Find(potion);
        Check("Überlappung abgelehnt", !pack.TryMove(small, 2, 2, false));
        Check("Daneben geht", pack.TryMove(small, 0, 2, false));

        pack = new Inventory(4, 3);
        pack.TryAdd(potion);
        var replaced = pack.Entries[0];
        Check("Tausch mit passendem Gegenstand", pack.TryReplace(replaced, sword) && pack.Find(sword) != null && pack.Find(potion) == null);

        pack = new Inventory(1, 1);
        pack.TryAdd(potion);
        replaced = pack.Entries[0];
        changes = 0;
        pack.Changed += () => changes++;
        Check("Tausch ohne Platz scheitert und lässt alles", !pack.TryReplace(replaced, sword) && pack.Entries.Count == 1 && pack.Entries[0] == replaced && changes == 0);

        Check("Stapelgrößen: Trank 5, Ring 1, Schwert 1", potion.MaxStack == 5 && ring.MaxStack == 1 && sword.MaxStack == 1);
        pack = new Inventory(1, 1);
        for (int i = 0; i < 5; i++) Check("Stapel " + (i + 1), pack.TryAdd(potion));
        Check("Fünf auf einem Feld, sechster passt nicht", pack.Entries.Count == 1 && pack.Entries[0].Count == 5 && !pack.TryAdd(potion));
        replaced = pack.Entries[0];
        Check("Tausch aus dem Stapel ohne Platz lässt ihn", !pack.TryReplace(replaced, ring) && replaced.Count == 5);
        pack = new Inventory(2, 1);
        for (int i = 0; i < 6; i++) pack.TryAdd(potion);
        Check("Sechs Tränke: 5 und 1", pack.Entries.Count == 2 && pack.Entries[0].Count == 5 && pack.Entries[1].Count == 1);
        var single = pack.Entries[1];
        Check("Letzter raus: Eintrag weg", pack.RemoveOne(single) && pack.Entries.Count == 1 && !pack.RemoveOne(single));
        replaced = pack.Entries[0];
        Check("Tausch aus dem Stapel mit Platz nimmt einen", pack.TryReplace(replaced, ring) && replaced.Count == 4 && pack.Find(ring) != null);
    }

    private IEnumerator S12NoStartWeapon() {
        yield return null;
        Check("Spieler startet ohne Waffe", P.getEntityWeopon() == null, P.getEntityWeopon() == null ? "" : P.getEntityWeopon().name);
        Check("Schaden 5", P.GetAttackDamage() == 5);
    }

    private IEnumerator S12Toggle() {
        yield return null;
        Check("Fenster startet zu", WindowGroup.alpha == 0f && !WindowGroup.blocksRaycasts);
        yield return Press(Key.I);
        Check("I öffnet", WindowGroup.alpha == 1f && WindowGroup.blocksRaycasts);
        yield return Press(Key.I);
        Check("I schließt", WindowGroup.alpha == 0f && !WindowGroup.blocksRaycasts);
        Check("Zwölf Felder", GridRect.GetComponentsInChildren<UnityEngine.UI.Image>(true).Count(i => i.gameObject.name == "Cell") == 12);
    }

    private IEnumerator S12Full() {
        var ring = Ring;
        SetDrops("Bat (2)", ring);
        yield return KillBat2();
        yield return Press(Key.D);
        for (int i = 0; i < 4; i++) Pack.TryAdd(Sword);
        if (Elements.Length == 0) { Check("Ring liegt", false); yield break; }
        Elements[0].PressedOnListElement();
        yield return Frames(3);
        Check("Voll: Ring bleibt liegen", !Has(ring) && Elements.Length == 1, "Einträge " + Elements.Length);
        Check("Voll: Log meldet es", LogText.Contains("No room for SilverRing"), LogText.Replace("\n", " / "));
    }

    private IEnumerator S12Drop() {
        var ring = Ring;
        Pack.TryAdd(ring);
        int round = GC.GetRoundNumber();
        yield return null;
        Window.DropEntry(Pack.Find(ring));
        yield return Frames(3);
        Check("Ablegen: Ring liegt auf dem Feld", !Has(ring) && Elements.Length == 1 && Elements[0].GetItem() == ring, "Einträge " + Elements.Length);
        Check("Ablegen kostet nichts", GC.GetRoundNumber() == round);
        Check("Ablegen im Log", LogText.Contains("You drop SilverRing."), LogText.Replace("\n", " / "));
        Elements[0].PressedOnListElement();
        yield return Frames(3);
        Check("Wieder aufgehoben", Has(ring) && Elements.Length == 0);
    }

    private IEnumerator S12Swap() {
        var sword = (WeoponObeject)Sword;
        var better = Instantiate(sword);
        better.name = "BetterSword";
        better.baseDamage = 20;
        Pack.TryAdd(sword);
        yield return null;
        P.UseItem(Pack.Find(sword));
        yield return Frames(3);
        Check("Erstes Anlegen ohne alte Waffe", P.getEntityWeopon() == sword && Pack.Entries.Count == 0, "Einträge " + Pack.Entries.Count);
        Pack.TryAdd(better);
        P.UseItem(Pack.Find(better));
        yield return Frames(3);
        Check("Tausch: neue in der Hand, alte im Raster", P.getEntityWeopon() == better && Has(sword) && !Has(better));
        Check("Tausch: Schaden 25", P.GetAttackDamage() == 25, "dmg " + P.GetAttackDamage());
        Destroy(better);
    }

    private IEnumerator S12SwapNoRoom() {
        var sword = (WeoponObeject)Sword;
        var dagger = Instantiate(sword);
        dagger.name = "Dagger";
        dagger.GridHeight = 1;
        P.setPlayerWeopon(sword);
        Pack.TryAdd(dagger);
        for (int i = 0; i < 11; i++) Pack.TryAdd(Ring);
        Check("Raster voll", Pack.Entries.Count == 12);
        int round = GC.GetRoundNumber();
        yield return null;
        P.UseItem(Pack.Find(dagger));
        yield return Frames(3);
        Check("Tausch ohne Platz: nichts passiert", P.getEntityWeopon() == sword && Has(dagger) && Pack.Entries.Count == 12);
        Check("Tausch ohne Platz: keine Runde", GC.GetRoundNumber() == round, "Runde " + GC.GetRoundNumber());
        Check("Tausch ohne Platz: Log", LogText.Contains("No room for Sword"), LogText.Replace("\n", " / "));
        Destroy(dagger);
    }

    private IEnumerator S12QuestItemUse() {
        var ring = Ring;
        Pack.TryAdd(ring);
        int round = GC.GetRoundNumber();
        yield return null;
        P.UseItem(Pack.Find(ring));
        yield return Frames(3);
        Check("Ring lässt sich nicht benutzen", Has(ring) && GC.GetRoundNumber() == round && LogText.Contains("You cannot use SilverRing."), LogText.Replace("\n", " / "));
    }

    private IEnumerator S12ClickThrough() {
        var bat = Enemy("Bat (2)");
        int hp = bat.GetHealth(), round = GC.GetRoundNumber();
        var tile = bat.GetXY();
        var tilemap = (UnityEngine.Tilemaps.Tilemap)F(GC, "targetTilemap");
        Vector3 center = Vector3.zero;
        foreach (var c in tilemap.cellBounds.allPositionsWithin) {
            var w = tilemap.GetCellCenterWorld(c);
            if (GC.WorldToTileCoordinate(w) == tile) { center = w; break; }
        }
        // The camera flies in slowly at the start, and the UI only answers for points on the screen.
        var screenRect = new Rect(0, 0, Screen.width, Screen.height);
        var cam = Camera.main.transform;
        cam.position = new Vector3(center.x, center.y, cam.position.z);
        yield return Frames(3);
        var screen = (Vector2)Camera.main.WorldToScreenPoint(center);
        Check("Bat im Bild", screenRect.Contains(screen), screen.ToString());

        yield return OpenWindow();
        // Moves the open window on top of the bat, so the click hits window and enemy at once.
        var windowRect = (RectTransform)Window.transform;
        var oldPosition = windowRect.position;
        windowRect.position = new Vector3(screen.x + (windowRect.pivot.x - 0.5f) * windowRect.rect.width * windowRect.lossyScale.x, screen.y, windowRect.position.z);
        Canvas.ForceUpdateCanvases();
        yield return Frames(3);
        // After a scene load the UI module only knows a pointer that has moved; a player's mouse always has.
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = screen + new Vector2(4f, 4f) });
        yield return Frames(3);
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = screen });
        yield return Frames(3);
        yield return Click(tile);
        Check("Klick aufs Fenster trifft nicht", bat.GetHealth() == hp && GC.GetRoundNumber() == round, "hp " + bat.GetHealth() + " Runde " + GC.GetRoundNumber());
        yield return Click(tile, MouseButton.Right);
        var info = FindAnyObjectByType<EntityInfoTabScript>(FindObjectsInactive.Include).GetComponent<CanvasGroup>();
        Check("Rechtsklick aufs Fenster öffnet keine Gegner-Info", info.alpha == 0f, "alpha " + info.alpha);

        windowRect.position = oldPosition;
        yield return Press(Key.I);
        yield return Frames(2);
        Check("Fenster zu", WindowGroup.alpha == 0f);
        yield return Click(tile);
        Check("Ohne Fenster trifft der Klick", bat.GetHealth() == hp - P.GetAttackDamage(), "hp " + bat.GetHealth());
    }

    private IEnumerator S12RealClicks() {
        var potion = Potion;
        var ring = Ring;
        TeleportEnemy("Bat (2)", new Vector2Int(9, 2)); // out of reach, otherwise its reaction changes the health
        Pack.TryAdd(potion);
        Pack.TryAdd(ring);
        yield return OpenWindow();
        SetF(P, "health", 40);
        int round = GC.GetRoundNumber();
        var potionEntry = Pack.Find(potion);
        var ringEntry = Pack.Find(ring);
        Vector2 ringPos = ScreenOfArea(ringEntry.X, ringEntry.Y, ringEntry.Size);
        yield return ClickAt(ScreenOfArea(potionEntry.X, potionEntry.Y, potionEntry.Size));
        Check("Echter Linksklick trinkt", !Has(potion) && P.GetHealth() == Math.Min(P.GetMaxHealth(), 40 + ((HealingObject)potion).GetHealingEffect()), "hp " + P.GetHealth());
        Check("Echter Linksklick kostet eine Runde", GC.GetRoundNumber() == round + 1, "Runde " + GC.GetRoundNumber());
        yield return ClickAt(ringPos, MouseButton.Right);
        Check("Echter Rechtsklick legt ab", !Has(ring) && Elements.Length == 1, "Einträge " + Elements.Length);
    }

    private IEnumerator S12Drag() {
        var potion = Potion;
        var sword = Sword;
        Pack.TryAdd(potion);
        Pack.TryAdd(sword);
        yield return OpenWindow();
        var potionEntry = Pack.Find(potion);
        var swordEntry = Pack.Find(sword);
        Check("Start: Trank (0,0), Schwert (1,0)", potionEntry.X == 0 && potionEntry.Y == 0 && swordEntry.X == 1 && swordEntry.Y == 0, swordEntry.X + "," + swordEntry.Y);
        int round = GC.GetRoundNumber(), hp = P.GetHealth();
        SetF(P, "health", 30);

        yield return Drag(ScreenOfArea(0, 0, Vector2Int.one), ScreenOfArea(3, 2, Vector2Int.one));
        Check("Ziehen verschiebt den Trank", potionEntry.X == 3 && potionEntry.Y == 2, potionEntry.X + "," + potionEntry.Y);
        Check("Ziehen trinkt nicht und kostet nichts", Has(potion) && P.GetHealth() == 30 && GC.GetRoundNumber() == round, "hp " + P.GetHealth() + " Runde " + GC.GetRoundNumber());

        var from = ScreenOfArea(swordEntry.X, swordEntry.Y, swordEntry.Size);
        yield return Drag(from, ScreenOfCell(4.5f, 2.5f));
        Check("Ziehen ins Aus springt zurück", swordEntry.X == 1 && swordEntry.Y == 0 && !swordEntry.Rotated, swordEntry.X + "," + swordEntry.Y);
        Check("Vorschau nach dem Ziehen aus", !((UnityEngine.UI.Image)F(Window, "dropPreview")).gameObject.activeSelf);

        var target = new Vector2Int(3, 1);
        yield return Drag(ScreenOfArea(1, 0, swordEntry.Size), ScreenOfArea(1, 1, target));
        Check("R beim Ziehen fehlt: Schwert bleibt hochkant, Ziel passt nicht", !swordEntry.Rotated && swordEntry.Y == 0, swordEntry.X + "," + swordEntry.Y);

        yield return Drag(ScreenOfArea(swordEntry.X, swordEntry.Y, swordEntry.Size), ScreenOfArea(0, 1, new Vector2Int(3, 1)), true);
        Check("R dreht beim Ziehen", swordEntry.Rotated && swordEntry.Size == new Vector2Int(3, 1) && swordEntry.X == 0 && swordEntry.Y == 1, "(" + swordEntry.X + "," + swordEntry.Y + ") gedreht " + swordEntry.Rotated);

        yield return Drag(ScreenOfArea(swordEntry.X, swordEntry.Y, swordEntry.Size), ScreenOfArea(0, 0, new Vector2Int(1, 3)), true);
        Check("R dreht zurück", !swordEntry.Rotated && swordEntry.X == 0 && swordEntry.Y == 0, "(" + swordEntry.X + "," + swordEntry.Y + ") gedreht " + swordEntry.Rotated);
        SetF(P, "health", hp);
    }

    private TMPro.TextMeshProUGUI[] CountLabels {
        get { return GridRect.GetComponentsInChildren<TMPro.TextMeshProUGUI>(); }
    }

    private IEnumerator S13Stack() {
        var potion = Potion;
        TeleportEnemy("Bat (2)", new Vector2Int(9, 2));
        for (int i = 0; i < 6; i++) Pack.TryAdd(potion);
        yield return OpenWindow();
        yield return Frames(2);
        Check("Sechs Tränke: Stapel 5 und 1", Pack.Entries.Count == 2 && Pack.Entries[0].Count == 5 && Pack.Entries[1].Count == 1, "Einträge " + Pack.Entries.Count);
        Check("Zahl nur am Stapel", CountLabels.Length == 1 && CountLabels[0].text == "5", "Labels " + CountLabels.Length);
        SetF(P, "health", 30);
        int round = GC.GetRoundNumber();
        var stack = Pack.Entries[0];
        Vector2 pos = ScreenOfArea(stack.X, stack.Y, stack.Size);
        yield return ClickAt(pos);
        Check("Linksklick trinkt einen", stack.Count == 4 && P.GetHealth() == 40 && GC.GetRoundNumber() == round + 1, "Anzahl " + stack.Count + " hp " + P.GetHealth() + " Runde " + GC.GetRoundNumber());
        yield return ClickAt(pos, MouseButton.Right);
        Check("Rechtsklick legt einen ab", stack.Count == 3 && Elements.Length == 1 && GC.GetRoundNumber() == round + 1, "Anzahl " + stack.Count + " Einträge " + Elements.Length);
        yield return Frames(2);
        Check("Zahl aktualisiert", CountLabels.Length == 1 && CountLabels[0].text == "3", CountLabels.Length == 0 ? "keine" : CountLabels[0].text);
        yield return Drag(pos, ScreenOfArea(2, 2, Vector2Int.one));
        Check("Ziehen bewegt den ganzen Stapel", stack.X == 2 && stack.Y == 2 && stack.Count == 3, stack.X + "," + stack.Y + " x" + stack.Count);
    }

    private IEnumerator S13PutAway() {
        var sword = (WeoponObeject)Sword;
        TeleportEnemy("Bat (2)", new Vector2Int(9, 2));
        var displayObject = GameObject.FindGameObjectWithTag("CurrentPlayerWeoponDisplay");
        var display = displayObject.GetComponent<UnityEngine.UI.Image>();
        var screen = (Vector2)displayObject.transform.position;
        Color empty = display.color;
        int round = GC.GetRoundNumber();
        yield return ClickAt(screen);
        Check("Klick ohne Waffe kostet nichts", GC.GetRoundNumber() == round, "Runde " + GC.GetRoundNumber());
        Pack.TryAdd(sword);
        P.UseItem(Pack.Find(sword));
        yield return Frames(3);
        Check("Angelegt: Bild in der Anzeige", display.sprite == sword.ItemSprite && display.color == Color.white && P.GetAttackDamage() == 15, "dmg " + P.GetAttackDamage());
        round = GC.GetRoundNumber();
        yield return ClickAt(screen);
        Check("Klick legt die Waffe ins Raster", P.getEntityWeopon() == null && Has(sword) && P.GetAttackDamage() == 5, "dmg " + P.GetAttackDamage() + " im Raster " + Has(sword));
        Check("Weglegen kostet eine Runde", GC.GetRoundNumber() == round + 1, "Runde " + GC.GetRoundNumber());
        Check("Anzeige wieder leer", display.sprite == null && display.color == empty, display.color.ToString());
        Pack.RemoveOne(Pack.Find(sword));
        GC.setPlayerWeopon(sword);
        for (int i = 0; i < 12; i++) Pack.TryAdd(Ring);
        round = GC.GetRoundNumber();
        yield return ClickAt(screen);
        Check("Voll: Waffe bleibt, keine Runde, Log", P.getEntityWeopon() == sword && GC.GetRoundNumber() == round && LogText.Contains("No room for Sword"), "Runde " + GC.GetRoundNumber() + " / " + LogText.Replace("\n", " / "));
    }

    private Dictionary<Vector2Int, SpriteRenderer> Markers {
        get { return (Dictionary<Vector2Int, SpriteRenderer>)F(GC, "groundItems"); }
    }

    private IEnumerator S13Ground() {
        var ring = Ring;
        var potion = Potion;
        SetDrops("Bat (2)", ring);
        var spot = Enemy("Bat (2)").GetXY();
        Check("Vorher nichts am Boden", Markers.Count == 0, Markers.Count.ToString());
        yield return KillBat2();
        Check("Beute sichtbar", Markers.ContainsKey(spot) && Markers[spot].sprite == ring.ItemSprite, Markers.Count.ToString());
        if (!Markers.ContainsKey(spot)) yield break;
        var player = P.GetComponentInChildren<SpriteRenderer>();
        Check("Unter den Figuren und im Nebel-Bereich", Markers[spot].sortingLayerID == player.sortingLayerID && Markers[spot].sortingOrder < player.sortingOrder, Markers[spot].sortingLayerName + "/" + Markers[spot].sortingOrder);
        Check("Liegt auf dem Feld", Vector3.Distance(Markers[spot].transform.position, GC.TileToWorldCoordinate(spot.x, spot.y)) < 0.001f);
        var cam = Camera.main.transform;
        cam.position = new Vector3(Markers[spot].transform.position.x, Markers[spot].transform.position.y, cam.position.z);
        yield return Frames(2);
        Snap("ground.png");
        yield return Press(Key.D);
        Check("Auf dem Beute-Feld", P.GetXY() == spot, P.GetXY().ToString());
        GC.PickUpItem(ring);
        yield return Frames(2);
        Check("Aufgehoben: Anzeige weg", !Markers.ContainsKey(spot));
        Window.DropEntry(Pack.Find(ring));
        yield return Frames(2);
        Check("Abgelegt: wieder sichtbar", Markers.ContainsKey(spot) && Markers[spot].sprite == ring.ItemSprite);
        GC.AddItemToTile(spot.x, spot.y, potion);
        yield return Frames(2);
        Check("Zwei Sachen: die neueste liegt oben", Markers[spot].sprite == potion.ItemSprite);
        GC.PickUpItem(potion);
        yield return Frames(2);
        Check("Eine weg: der Rest bleibt sichtbar", Markers.ContainsKey(spot) && Markers[spot].sprite == ring.ItemSprite);
    }

    private IEnumerator S12Picture() {
        Pack.TryAdd(Sword);
        Pack.TryAdd(Potion);
        Pack.TryAdd(Potion);
        Pack.TryAdd(Ring);
        var potion = Pack.Find(Potion);
        Pack.TryMove(Pack.Find(Sword), 0, 0, false);
        Pack.TryMove(potion, 2, 1, false);
        yield return Press(Key.I);
        yield return Frames(5);
        Snap("inventory.png");
        GC.infoTab.ShowInteractionlog();
        FindAnyObjectByType<EntityInfoTabScript>(FindObjectsInactive.Include).ShowWindow("Bat", "10", "5", "10", "Hostile");
        yield return Frames(5);
        Snap("inventory_all_windows.png");
    }
}
#endif
