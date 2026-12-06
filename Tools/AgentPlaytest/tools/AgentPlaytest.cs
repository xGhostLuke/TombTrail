#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using UnityEditor;
using UnityEditor.SceneManagement;

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

using Scripts;

// Temporary test driver of the agent. Lives outside the repository and is never committed.
public partial class AgentPlaytest : MonoBehaviour {
    public static void Run() {
        EditorSceneManager.OpenScene("Assets/Scenes/Level1.unity");
        EditorApplication.isPlaying = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot() {
        if (Environment.GetEnvironmentVariable("AGENT_PLAYTEST") != "1") return;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        var kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
        var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
        kb.MakeCurrent();
        mouse.MakeCurrent();
        var go = new GameObject("AgentPlaytest");
        DontDestroyOnLoad(go);
        go.AddComponent<AgentPlaytest>();
    }

    private readonly List<string> errors = new List<string>();
    private int failed, passed;
    private float startedAt;

    private void Awake() {
        startedAt = Time.realtimeSinceStartup;
        Application.logMessageReceived += (c, s, t) => {
            if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) errors.Add(c);
        };
    }

    private void Update() {
        if (Time.realtimeSinceStartup - startedAt > 300f) {
            Debug.Log("[PLAYTEST] WATCHDOG timeout");
            EditorApplication.Exit(4);
        }
    }

    private IEnumerator Start() {
        yield return Frames(5);
        Debug.Log("[PLAYTEST] screen " + Screen.width + "x" + Screen.height + " keyboard=" + (Keyboard.current != null) + " mouse=" + (Mouse.current != null));
        var only = Environment.GetEnvironmentVariable("AGENT_ONLY");
        foreach (var s in Scenarios()) {
            if (!string.IsNullOrEmpty(only) && !only.Split(',').Any(o => s.Key.Contains(o))) continue; // several filters with a comma, e.g. "SC,ST"
            errors.Clear();
            // Story step 6 (track L): the letter of the run start would open a dialogue and catch the keys of every older scenario.
            // Off for all of them; IN1/IN2 (AgentPlaytest.StoryLedger.cs) switch it on themselves.
            RunIntro.ShowAtStart = false;
            yield return Reload();
            // The step tests expect Bat (2) next to the start tile; step 11 moved it away. Not on the map scenes
            // (MB, OW, SC) and not for the turn timing (T0), which walks east from the start.
            if (!s.Key.StartsWith("S11") && !s.Key.StartsWith("MB") && !s.Key.StartsWith("OW") && !s.Key.StartsWith("SC") && !s.Key.StartsWith("ST") && !s.Key.StartsWith("DG") && !s.Key.StartsWith("IN") && !s.Key.StartsWith("T0")) TeleportEnemy("Bat (2)", Old(6, 2));
            Debug.Log("[PLAYTEST] --- " + s.Key);
            yield return s.Value();
            Check(s.Key + ": keine rote Meldung", errors.Count == 0, string.Join(" | ", errors.Take(3)));
        }
        Debug.Log("[PLAYTEST] RESULT passed=" + passed + " failed=" + failed);
        EditorApplication.Exit(failed > 0 ? 1 : 0);
    }

    // ---- helpers ----
    private void Check(string name, bool ok, string detail = "") {
        if (ok) passed++; else failed++;
        Debug.Log("[PLAYTEST] " + (ok ? "PASS " : "FAIL ") + name + (detail != "" ? "  (" + detail + ")" : ""));
    }

    private void TeleportEnemy(string name, Vector2Int to) {
        var e = Enemy(name);
        var from = e.GetXY();
        if (from == to) return;
        GC.SetTile(from.x, from.y, TileValue.Empty);
        SetF(e, "x", to.x);
        SetF(e, "y", to.y);
        GC.SetTile(to.x, to.y, TileValue.Enemy);
        e.transform.position = GC.TileToWorldCoordinate(to.x, to.y);
        GC.UpdateEnemyRegister(e); // a teleport bypasses Move: keep the register of the chunk right
    }

    // Plan "TombTrail Kartensystem", step 2: every tile is a world tile now (WorldPos: x east, y south, Unity position
    // (x, -y)). The checks were written with the old tile index of a scene; Old(x, y) turns one into the world tile of
    // the active scene, ToOld goes back. Text maps are indexed with the old one: row = old y, column = old x - 1.
    // Step 4: a scene built at runtime (OpenWorld) has no old index any more; the old index (x, y) was text tile
    // (x - 1, y) of its map, which the first region of the level places in the world.
    private Vector2Int Old(int x, int y) {
        var builder = WorldBuilder.Current;
        if (WorldBuilder.BuildsSceneOf(GC.gameObject)) return builder.definition.FindLevel(builder.level).regions[0].TextToWorld(x - 1, y);
        return GC.SceneIndexToWorld(x, y);
    }

    private Vector2Int ToOld(Vector2Int tile) {
        return tile - Old(0, 0);
    }

    // A spawn of the map by prefab name and world tile. The runtime build names spawns after their world tile
    // (WorldBuilder.SpawnName, "RingBat (25,42)"), the MapBuilder of baked scenes after the old index ("RingBat (26,42)").
    private GameObject FindSpawn(string prefab, Vector2Int tile) {
        var named = WorldBuilder.BuildsSceneOf(GC.gameObject) ? tile : ToOld(tile);
        return GameObject.Find(prefab + " (" + named.x + "," + named.y + ")");
    }

    private TileValue TileAt(Vector2Int tile) {
        return GC.GetTileValue(tile.x, tile.y);
    }

    private bool ValidAt(Vector2Int tile) {
        return GC.IsValidTile(tile.x, tile.y);
    }

    private char TextAt(string[] rows, Vector2Int tile) {
        var old = ToOld(tile);
        return rows[old.y][old.x - 1];
    }

    private IEnumerator Frames(int n) {
        for (int i = 0; i < n; i++) yield return null;
    }

    private IEnumerator Reload() {
        // AGENT_SCENE names another scene: one of the build settings (OpenWorld) loads by path and keeps its build
        // index, so RestartLevel works; a throwaway scene (map builder tests) loads outside the build settings.
        var scenePath = Environment.GetEnvironmentVariable("AGENT_SCENE");
        // Every scenario is a new run (plan scenes and dungeons, step 1): quest progress or a copied player
        // of the previous scenario must not leak into the reloaded scene.
        GameSession.Reset();
        if (string.IsNullOrEmpty(scenePath)) SceneManager.LoadScene(0);
        else if (SceneUtility.GetBuildIndexByScenePath(scenePath) >= 0) SceneManager.LoadScene(scenePath);
        else EditorSceneManager.LoadSceneInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return Frames(5);
    }

    // Typewriter (2026-11-28): the dialogue types in over time and a key during that only completes the text. Presses and
    // clicks of the older scenarios mean "operate the dialogue", so they complete the text first with a real E press.
    // TW0 / OW10 use PressRaw and the real time instead.
    private IEnumerator Press(Key key) {
        yield return SettleDialogue();
        yield return PressRaw(key);
    }

    private IEnumerator PressRaw(Key key) {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
        yield return null;
        if (!diagDone) {
            diagDone = true;
            Debug.Log("[PLAYTEST] diag pressed=" + Keyboard.current[key].isPressed + " wasPressed=" + Keyboard.current[key].wasPressedThisFrame + " updateMode=" + InputSystem.settings.updateMode + " focus=" + Application.isFocused);
        }
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        yield return Frames(2);
    }

    private bool diagDone;

    private IEnumerator Press2(Key a, Key b) {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(a, b));
        yield return null;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        yield return Frames(2);
    }

    private IEnumerator Click(Vector2Int tile, MouseButton button = MouseButton.Left) {
        yield return SettleDialogue();
        var tm = (Tilemap)F(GC, "targetTilemap");
        Vector3 center = Vector3.zero;
        bool found = false;
        foreach (var c in tm.cellBounds.allPositionsWithin) {
            var w = tm.GetCellCenterWorld(c);
            if (GC.WorldToTileCoordinate(w) == tile) {
                center = w;
                found = true;
                break;
            }
        }
        if (!found) {
            Check("Click: Zelle gefunden " + tile, false);
            yield break;
        }
        var sp = Camera.main.WorldToScreenPoint(center);
        var pos = new Vector2(sp.x, sp.y);
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = pos });
        yield return null;
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = pos }.WithButton(button));
        yield return null;
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = pos });
        yield return Frames(2);
    }

    private static FieldInfo FI(Type t, string name) {
        for (; t != null; t = t.BaseType) {
            var f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null) return f;
        }
        throw new Exception("Field not found: " + name);
    }

    private static object F(object o, string name) {
        return FI(o.GetType(), name).GetValue(o);
    }

    private static void SetF(object o, string name, object v) {
        FI(o.GetType(), name).SetValue(o, v);
    }

    private GameController GC {
        get { return GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>(); }
    }

    private PlayerController P {
        get { return GC.playerController; }
    }

    private EnemyController Enemy(string n) {
        return GameObject.Find(n).GetComponent<EnemyController>();
    }

    private string LogText {
        get { return (string)F(FindAnyObjectByType<InteractionLogTextScript>(FindObjectsInactive.Include), "logText"); }
    }

    private int Hearts {
        get { return FindObjectsByType<HeartScript>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(h => h.GetComponent<Image>().enabled); }
    }

    private ItemListElementScript[] Elements {
        get { return FindObjectsByType<ItemListElementScript>(FindObjectsSortMode.None); }
    }

    private static T Asset<T>(string path) where T : UnityEngine.Object {
        return AssetDatabase.LoadAssetAtPath<T>(path);
    }

    private void SetDrops(string enemy, params ItemObject[] items) {
        SetF(Enemy(enemy), "itemDrops", items.ToList());
    }

    // Kills Bat (2) next to the start tile with two real clicks.
    private IEnumerator KillBat2() {
        yield return Click(Old(6, 2));
        yield return Click(Old(6, 2));
    }

    private Dictionary<string, Func<IEnumerator>> Scenarios() {
        var d = new Dictionary<string, Func<IEnumerator>>();
        AddSteps(d);
        return d;
    }
}
#endif
