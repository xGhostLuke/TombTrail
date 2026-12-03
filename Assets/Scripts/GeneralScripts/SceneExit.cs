using UnityEngine;

/// <summary>
/// A way into another scene (stairs), standing on one tile of the map. A player who ends a move on
/// its tile leaves the scene (<see cref="GameController.EndPlayerTurn"/>) and arrives next to the exit
/// of the target scene whose id is <see cref="GetTargetExitId"/> (<see cref="PlayerController"/> Awake).
/// </summary>
/// <remarks>
/// Occupies no tile: the tile stays empty, so the player can step onto it.
/// The map places exits like enemies (MapLegend symbol of kind Spawn, one prefab per target),
/// and the MapBuilder sets x and y.
/// </remarks>
public class SceneExit : MonoBehaviour {
    [SerializeField] private int x, y;
    [Tooltip("Name of this exit, unique in its scene. The exit leading back here names it as its target.")]
    [SerializeField] private string exitId;
    [Tooltip("Scene to load, by name. It has to be in the build settings.")]
    [SerializeField] private string targetScene;
    [Tooltip("The exit of the target scene the player arrives next to.")]
    [SerializeField] private string targetExitId;

    public Vector2Int GetXY() {
        // The scene stores the old tile index; the world tile follows from it once (TilemapWorldAdapter.FromSceneIndex).
        // Not in Awake: the player asks for its arrival exit in its own Awake, maybe before this one's.
        if (!placedInWorld) {
            placedInWorld = true;
            world = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>().SceneIndexToWorld(x, y);
        }
        return world;
    }

    private bool placedInWorld;
    private Vector2Int world;

    public string GetExitId() {
        return exitId;
    }

    public string GetTargetScene() {
        return targetScene;
    }

    public string GetTargetExitId() {
        return targetExitId;
    }

    /// <summary>
    /// The exit of the loaded scene with this id, or null.
    /// </summary>
    public static SceneExit Find(string id) {
        foreach (SceneExit exit in FindObjectsByType<SceneExit>()) {
            if (exit.exitId == id) {
                return exit;
            }
        }
        return null;
    }

    private void OnValidate() {
        if (string.IsNullOrEmpty(exitId) || string.IsNullOrEmpty(targetScene) || string.IsNullOrEmpty(targetExitId)) {
            Debug.LogWarning(name + ": a scene exit needs its own id, a target scene and a target exit.", this);
        }
    }
}
