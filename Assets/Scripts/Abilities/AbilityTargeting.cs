using System.Collections.Generic;

using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Whether the player is choosing a target for an ability (aiming). While he is,
/// <see cref="GameController"/> ignores clicks as attacks, so one click is not an attack and an ability.
/// Static for the same reason as <see cref="GameSession"/>: no scene object has to be found to ask.
/// The input (click, Escape, right click) is read by <see cref="AbilityBarScript"/>; this class holds the state,
/// finds the enemies that can be chosen and marks them in the world.
/// </summary>
public static class AbilityTargeting {
    // One tile in the world is one unit, the marker is a 32 pixel sprite with 32 pixels per unit.
    private const int MarkerSize = 32;
    private const int MarkerBar = 3;
    private const int MarkerArm = 9;

    private static readonly List<EnemyController> candidates = new List<EnemyController>();
    private static readonly List<GameObject> markers = new List<GameObject>();
    private static Sprite markerSprite;
    private static Vector2Int aimPlayerTile;

    /// <summary>True while a target is being chosen.</summary>
    public static bool IsAiming { get; private set; }

    /// <summary>The ability waiting for its target, null when not aiming.</summary>
    public static AbilityDefinition Pending { get; private set; }

    /// <summary>The enemies that can be chosen right now (adjacent, alive), empty when not aiming.</summary>
    public static IReadOnlyList<EnemyController> Candidates {
        get { return candidates; }
    }

    /// <summary>How many highlight markers are standing in the world (0 when not aiming).</summary>
    public static int MarkerCount {
        get {
            int count = 0;
            foreach (GameObject marker in markers) {
                if (marker != null && marker.activeSelf) {
                    count++;
                }
            }
            return count;
        }
    }

    /// <summary>Starts aiming for this ability and marks the enemies next to the player.</summary>
    public static void Begin(AbilityDefinition ability) {
        ClearMarkers();
        candidates.Clear();
        Pending = ability;
        IsAiming = ability != null;
        if (!IsAiming) {
            return;
        }
        candidates.AddRange(FindAdjacentEnemies());
        GameController gameController = FindGameController();
        aimPlayerTile = gameController != null && gameController.playerController != null ? gameController.playerController.GetXY() : Vector2Int.zero;
        foreach (EnemyController enemy in candidates) {
            markers.Add(CreateMarker(enemy));
        }
    }

    /// <summary>Stops aiming without using the ability.</summary>
    public static void Cancel() {
        Pending = null;
        IsAiming = false;
        candidates.Clear();
        ClearMarkers();
    }

    /// <summary>
    /// The living enemies one step from the player (north, south, east, west), in a fixed order (row, then column).
    /// An empty list if the scene has no game controller or player.
    /// </summary>
    public static List<EnemyController> FindAdjacentEnemies() {
        List<EnemyController> result = new List<EnemyController>();
        GameController gameController = FindGameController();
        if (gameController == null || gameController.playerController == null) {
            return result;
        }
        Vector2Int player = gameController.playerController.GetXY();
        foreach (EnemyController enemy in Object.FindObjectsByType<EnemyController>(FindObjectsSortMode.None)) {
            if (enemy == null || !enemy.gameObject.activeInHierarchy || !enemy.GetIsAlive()) {
                continue;
            }
            Vector2Int tile = enemy.GetXY();
            if (gameController.GetDistanceToTile(player.x, player.y, tile.x, tile.y) == 1) {
                result.Add(enemy);
            }
        }
        result.Sort((a, b) => {
            Vector2Int first = a.GetXY();
            Vector2Int second = b.GetXY();
            return first.y != second.y ? first.y.CompareTo(second.y) : first.x.CompareTo(second.x);
        });
        return result;
    }

    /// <summary>The chosen enemy standing on this tile, null if none of the candidates does.</summary>
    public static EnemyController CandidateAt(Vector2Int tile) {
        foreach (EnemyController enemy in candidates) {
            if (enemy != null && enemy.GetIsAlive() && enemy.GetXY() == tile) {
                return enemy;
            }
        }
        return null;
    }

    /// <summary>
    /// False once the situation of <see cref="Begin"/> is gone: the player moved, a candidate died or none is left.
    /// The bar then stops aiming, so a stale aim cannot sit on the next fight.
    /// </summary>
    public static bool StillValid() {
        if (!IsAiming) {
            return false;
        }
        GameController gameController = FindGameController();
        if (gameController == null || gameController.playerController == null || gameController.playerController.GetXY() != aimPlayerTile) {
            return false;
        }
        foreach (EnemyController enemy in candidates) {
            if (enemy != null && enemy.GetIsAlive() && enemy.gameObject.activeInHierarchy) {
                return true;
            }
        }
        return false;
    }

    /// <summary>A slow pulse so the markers are seen at a glance (the shape stays the cue, not the colour).</summary>
    public static void AnimateMarkers(float time) {
        float scale = 1f + 0.08f * Mathf.Sin(time * 6f);
        foreach (GameObject marker in markers) {
            if (marker != null) {
                marker.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }
    }

    private static GameController FindGameController() {
        return Object.FindAnyObjectByType<GameController>();
    }

    private static void ClearMarkers() {
        foreach (GameObject marker in markers) {
            if (marker != null) {
                Object.Destroy(marker);
            }
        }
        markers.Clear();
    }

    private static GameObject CreateMarker(EnemyController enemy) {
        GameObject marker = new GameObject("AimMarker");
        marker.transform.position = enemy.transform.position;
        SpriteRenderer renderer = marker.AddComponent<SpriteRenderer>();
        renderer.sprite = GetMarkerSprite();
        renderer.color = new Color(1f, 0.85f, 0.2f, 1f);
        SpriteRenderer enemyRenderer = enemy.GetComponentInChildren<SpriteRenderer>();
        if (enemyRenderer != null) {
            renderer.sortingLayerID = enemyRenderer.sortingLayerID;
            renderer.sortingOrder = enemyRenderer.sortingOrder + 1;
        } else {
            renderer.sortingOrder = 100;
        }
        return marker;
    }

    // Four corner brackets around one tile, drawn once: no art asset needed.
    private static Sprite GetMarkerSprite() {
        if (markerSprite != null) {
            return markerSprite;
        }
        Texture2D texture = new Texture2D(MarkerSize, MarkerSize, TextureFormat.RGBA32, false) {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "AimMarker"
        };
        Color32 clear = new Color32(0, 0, 0, 0);
        Color32 white = new Color32(255, 255, 255, 255);
        for (int y = 0; y < MarkerSize; y++) {
            for (int x = 0; x < MarkerSize; x++) {
                int dx = Mathf.Min(x, MarkerSize - 1 - x);
                int dy = Mathf.Min(y, MarkerSize - 1 - y);
                bool horizontal = dy < MarkerBar && dx < MarkerArm;
                bool vertical = dx < MarkerBar && dy < MarkerArm;
                texture.SetPixel(x, y, horizontal || vertical ? white : clear);
            }
        }
        texture.Apply();
        markerSprite = Sprite.Create(texture, new Rect(0, 0, MarkerSize, MarkerSize), new Vector2(0.5f, 0.5f), MarkerSize);
        markerSprite.name = "AimMarker";
        return markerSprite;
    }

    // A static survives Play without domain reload; an aim left over from the last Play would block every attack.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnEnterPlayMode() {
        Cancel();
        markerSprite = null;
        // Minus first: without domain reload this method runs again on the next Play and must not subscribe twice.
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    // The enemies and markers belong to the scene that goes away; the aim must not follow into the next one.
    private static void OnSceneUnloaded(Scene scene) {
        Cancel();
    }
}
