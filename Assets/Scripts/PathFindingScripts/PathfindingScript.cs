using UnityEngine;
using Scripts;
using UnityEditor.Experimental.GraphView;
using System.Collections.Generic;

//Comment of shame
//I did this mostly with Tuts and AI cause I couldnt figure it out myself.
public class PathfindingScript : MonoBehaviour {

    private GameController gameController;
    // One node per tile of the map; nodes[0, 0] is the north-west tile (origin), Nodes.x/y are world tiles.
    public Nodes[,] nodes;
    private Vector2Int origin;

    void Awake() {
        gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();
    }

    private void Start() {
        GenerateNodesArray();
    }

    // Update is called once per frame
    void Update() {

    }

    private void GenerateNodesArray() {
        RectInt map = gameController.GetMapBounds();
        origin = map.min;
        nodes = new Nodes[map.width, map.height];

        for (int i = 0; i < map.width; i++) {
            for (int j = 0; j < map.height; j++) {
                int x = origin.x + i, y = origin.y + j;
                bool walkable = gameController.GetTileValue(x, y) == TileValue.Empty;
                nodes[i, j] = new Nodes(x, y, walkable);
            }
        }
        //Debug.Log("Generated Node Array");
    }

    /// <summary>The node of a world tile, or null outside the map.</summary>
    public Nodes NodeAt(Vector2Int tile) {
        int i = tile.x - origin.x, j = tile.y - origin.y;
        if (nodes == null || i < 0 || j < 0 || i >= nodes.GetLength(0) || j >= nodes.GetLength(1)) {
            return null;
        }
        return nodes[i, j];
    }

    private List<Nodes> GetNeighbors(Nodes node) {
        List<Nodes> neighbors = new List<Nodes>();
        int[,] dirs = new int[,] { { 0, 1 }, { 1, 0 }, { 0, -1 }, { -1, 0 } };

        for (int i = 0; i < dirs.GetLength(0); i++) {
            Nodes neighbor = NodeAt(new Vector2Int(node.x + dirs[i, 0], node.y + dirs[i, 1]));
            if (neighbor != null) {
                neighbors.Add(neighbor);
            }
        }

        return neighbors;
    }

    public List<Nodes> FindPath(Nodes startNode, Nodes targetNode) {
        List<Nodes> openSet = new List<Nodes> { startNode };
        HashSet<Nodes> closedSet = new HashSet<Nodes>();

        while (openSet.Count > 0) {
            Nodes current = openSet[0];
            for (int i = 1; i < openSet.Count; i++) {
                if (openSet[i].fCost < current.fCost ||
                   ( openSet[i].fCost == current.fCost && openSet[i].hCost < current.hCost )) {
                    current = openSet[i];
                }
            }

            if (current == targetNode) {
                return RetracePath(startNode, targetNode);
            }

            openSet.Remove(current);
            closedSet.Add(current);

            foreach (Nodes neighbor in GetNeighbors(current)) {
                if (!neighbor.walkable || closedSet.Contains(neighbor)) {
                    continue;
                }
                int newCost = current.gCost + gameController.GetDistanceToTile(current.x, current.y, neighbor.x, neighbor.y);
                if (newCost < neighbor.gCost || !openSet.Contains(neighbor)) {
                    neighbor.gCost = newCost;
                    neighbor.hCost = gameController.GetDistanceToTile(neighbor.x, neighbor.y, targetNode.x, targetNode.y);
                    neighbor.parent = current;

                    if (!openSet.Contains(neighbor)) {
                        openSet.Add(neighbor);
                    }
                }
            }
        }

        return null;
    }

    private List<Nodes> RetracePath(Nodes startNode, Nodes endNode) {
        List<Nodes> path = new List<Nodes>();
        Nodes current = endNode;

        while (current != startNode) {
            path.Add(current);
            current = current.parent;
        }

        path.Reverse();
        return path;
    }
}
