using UnityEngine;

/// <summary>
/// Remembers which text map and legend built the tilemaps of this scene. The build itself runs in the editor
/// (MapBuilder, menu "TombTrail > Build Map From Text" or the button below). Change the map in the text file and
/// build again, never in the Tile Palette: the next build overwrites every tilemap under the grid.
/// </summary>
public class MapSource : MonoBehaviour {
    [Tooltip("One line per row, the first line is the north edge. Lines starting with // are comments.")]
    public TextAsset map;
    public MapLegend legend;
    [Tooltip("Spawned objects land under this parent. The next build replaces them.")]
    public Transform spawnParent;
}
