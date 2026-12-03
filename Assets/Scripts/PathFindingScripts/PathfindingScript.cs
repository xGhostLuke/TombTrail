using System.Collections.Generic;

using Scripts;

using UnityEngine;

/// <summary>
/// A* on the <see cref="WorldMap"/> of the GameController (plan "TombTrail Kartensystem", step 3b). No node array for
/// the whole map: every search looks at the tiles of a window around start and target, as they are right now. A tile
/// can be entered if nothing stands on it; the target may be occupied (it is usually the player), the start is the
/// searcher itself. Neighbours are the four sides, every step costs 1, heuristic Manhattan, so the path is a shortest
/// one inside the window. The open list is a binary heap ordered by (f, h, first time opened): the same tie-break as the
/// former linear list, which took the first entry with the lowest f and then h, so equal paths come out the same.
/// </summary>
public class PathfindingScript : MonoBehaviour {

    /// <summary>The window reaches this far past the viewing distance (plan: viewing distance + 4).</summary>
    public const int WindowExtra = 4;

    /// <summary>Margin of the window around start and target when the caller names none: viewing distance 10 + 4.</summary>
    public const int DefaultMargin = 10 + WindowExtra;

    /// <summary>A window larger than this (tiles) is not searched at all: no path.</summary>
    public const int MaxWindowArea = 256 * 256;

    // The four neighbours in the order of the former A* (south, east, north, west in world tiles).
    private static readonly int[] DirX = { 0, 1, 0, -1 };
    private static readonly int[] DirY = { 1, 0, -1, 0 };

    private GameController gameController;

    // Buffers of the last window, reused; a tile counts as touched in this search only if its stamp is the search number.
    private int[] stamp = new int[0];
    private int[] gCost = new int[0];
    private int[] parent = new int[0];
    private int[] openedAt = new int[0];
    private bool[] closed = new bool[0];
    private int search;
    private HeapEntry[] heap = new HeapEntry[64];
    private int heapCount;

    private struct HeapEntry {
        public int f, h, seq, index;
    }

    /// <summary>Tiles expanded by the last search (for tests and measurements).</summary>
    public int LastExpanded { get; private set; }

    /// <summary>The window of the last search (world tiles).</summary>
    public RectInt LastWindow { get; private set; }

    void Awake() {
        gameController = GameObject.FindGameObjectWithTag("GameController").GetComponent<GameController>();
    }

    /// <summary>
    /// A shortest path from <paramref name="start"/> to <paramref name="target"/> with the default window and budget.
    /// </summary>
    public List<Vector2Int> FindPath(Vector2Int start, Vector2Int target) {
        return FindPath(start, target, DefaultMargin, 0);
    }

    /// <summary>
    /// A shortest path from <paramref name="start"/> to <paramref name="target"/>, searched only inside the rectangle
    /// around both widened by <paramref name="margin"/> (and inside the map).
    /// </summary>
    /// <param name="maxExpanded">Budget of expanded tiles; 0 or less: the area of the window</param>
    /// <returns>The tiles after the start up to and including the target (empty if start == target), or null if there
    /// is no path in the window, the budget ran out, or the window is larger than <see cref="MaxWindowArea"/></returns>
    public List<Vector2Int> FindPath(Vector2Int start, Vector2Int target, int margin, int maxExpanded = 0) {
        LastExpanded = 0;
        WorldMap world = gameController.World;
        if (world == null || !world.Contains(start) || !world.Contains(target)
            || world.GetValue(target) == TileValue.Obstacle) {
            return null;
        }
        if (start == target) {
            return new List<Vector2Int>();
        }

        // The window: rectangle around start and target plus margin, cut to the map (outside it everything is wall).
        RectInt map = world.Bounds;
        int xMin = Mathf.Max(Mathf.Min(start.x, target.x) - margin, map.xMin);
        int yMin = Mathf.Max(Mathf.Min(start.y, target.y) - margin, map.yMin);
        int xMax = Mathf.Min(Mathf.Max(start.x, target.x) + margin + 1, map.xMax);
        int yMax = Mathf.Min(Mathf.Max(start.y, target.y) + margin + 1, map.yMax);
        int w = xMax - xMin, h = yMax - yMin;
        LastWindow = new RectInt(xMin, yMin, w, h);
        int area = w * h;
        if (area > MaxWindowArea) {
            return null;
        }
        int budget = maxExpanded > 0 ? maxExpanded : area;
        Prepare(area);

        int startIndex = ( start.x - xMin ) + ( start.y - yMin ) * w;
        int targetIndex = ( target.x - xMin ) + ( target.y - yMin ) * w;
        int seq = 0;
        Open(startIndex, 0, Manhattan(start.x, start.y, target), -1, seq++);

        while (heapCount > 0) {
            HeapEntry top = Pop();
            int current = top.index;
            // Stale entry: the tile was closed already or got a cheaper cost after this entry was pushed.
            if (closed[current] || top.f != gCost[current] + top.h) {
                continue;
            }
            if (current == targetIndex) {
                return Retrace(startIndex, targetIndex, xMin, yMin, w);
            }
            if (LastExpanded >= budget) {
                return null;
            }
            LastExpanded++;
            closed[current] = true;

            int cx = xMin + current % w, cy = yMin + current / w;
            for (int d = 0; d < 4; d++) {
                int nx = cx + DirX[d], ny = cy + DirY[d];
                if (nx < xMin || ny < yMin || nx >= xMax || ny >= yMax) {
                    continue;
                }
                int next = ( nx - xMin ) + ( ny - yMin ) * w;
                bool seen = stamp[next] == search;
                if (seen && closed[next]) {
                    continue;
                }
                // Occupied tiles are closed, except the target (walls never: checked above).
                if (next != targetIndex && world.GetValue(new WorldPos(nx, ny)) != TileValue.Empty) {
                    continue;
                }
                int cost = gCost[current] + 1;
                if (!seen) {
                    Open(next, cost, Manhattan(nx, ny, target), current, seq++);
                } else if (cost < gCost[next]) {
                    // Cheaper: same place in the old list, so the same sequence number.
                    gCost[next] = cost;
                    parent[next] = current;
                    int hn = Manhattan(nx, ny, target);
                    Push(new HeapEntry { f = cost + hn, h = hn, seq = openedAt[next], index = next });
                }
            }
        }
        return null;
    }

    private static int Manhattan(int x, int y, Vector2Int target) {
        return Mathf.Abs(x - target.x) + Mathf.Abs(y - target.y);
    }

    private void Prepare(int area) {
        if (stamp.Length < area) {
            int size = Mathf.Max(area, stamp.Length * 2);
            stamp = new int[size];
            gCost = new int[size];
            parent = new int[size];
            openedAt = new int[size];
            closed = new bool[size];
            search = 0;
        }
        search++;
        heapCount = 0;
    }

    private void Open(int index, int g, int h, int from, int seq) {
        stamp[index] = search;
        closed[index] = false;
        gCost[index] = g;
        parent[index] = from;
        openedAt[index] = seq;
        Push(new HeapEntry { f = g + h, h = h, seq = seq, index = index });
    }

    private List<Vector2Int> Retrace(int startIndex, int targetIndex, int xMin, int yMin, int w) {
        List<Vector2Int> path = new List<Vector2Int>();
        for (int i = targetIndex; i != startIndex; i = parent[i]) {
            path.Add(new Vector2Int(xMin + i % w, yMin + i / w));
        }
        path.Reverse();
        return path;
    }

    // ---- binary min-heap on (f, h, seq) ----

    private static bool Less(HeapEntry a, HeapEntry b) {
        if (a.f != b.f) return a.f < b.f;
        if (a.h != b.h) return a.h < b.h;
        return a.seq < b.seq;
    }

    private void Push(HeapEntry e) {
        if (heapCount == heap.Length) {
            System.Array.Resize(ref heap, heap.Length * 2);
        }
        int i = heapCount++;
        while (i > 0) {
            int up = ( i - 1 ) / 2;
            if (!Less(e, heap[up])) break;
            heap[i] = heap[up];
            i = up;
        }
        heap[i] = e;
    }

    private HeapEntry Pop() {
        HeapEntry top = heap[0];
        HeapEntry last = heap[--heapCount];
        int i = 0;
        while (true) {
            int child = 2 * i + 1;
            if (child >= heapCount) break;
            if (child + 1 < heapCount && Less(heap[child + 1], heap[child])) child++;
            if (!Less(heap[child], last)) break;
            heap[i] = heap[child];
            i = child;
        }
        if (heapCount > 0) heap[i] = last;
        return top;
    }
}
