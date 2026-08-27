using System.Collections.Generic;
using UnityEngine;

// Plain graph of intersection nodes - not a MonoBehaviour, just pathfinding data.
public class CityGraph
{
    public readonly Dictionary<Vector2Int, List<Vector2Int>> Adjacency = new();

    public void AddEdge(Vector2Int a, Vector2Int b)
    {
        AddDirected(a, b);
        AddDirected(b, a);
    }

    void AddDirected(Vector2Int from, Vector2Int to)
    {
        if (!Adjacency.TryGetValue(from, out var list))
        {
            list = new List<Vector2Int>();
            Adjacency[from] = list;
        }
        if (!list.Contains(to)) list.Add(to);
    }

    // All edges are equal length on this grid, so BFS gives the shortest route
    public List<Vector2Int> FindPath(Vector2Int start, Vector2Int goal)
    {
        if (!Adjacency.ContainsKey(start) || !Adjacency.ContainsKey(goal)) return null;
        if (start == goal) return new List<Vector2Int> { start };

        var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
        var visited = new HashSet<Vector2Int> { start };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == goal) break;

            foreach (var neighbor in Adjacency[current])
            {
                if (visited.Contains(neighbor)) continue;
                visited.Add(neighbor);
                cameFrom[neighbor] = current;
                queue.Enqueue(neighbor);
            }
        }

        if (!cameFrom.ContainsKey(goal)) return null;

        var path = new List<Vector2Int> { goal };
        var node = goal;
        while (node != start)
        {
            node = cameFrom[node];
            path.Add(node);
        }
        path.Reverse();
        return path;
    }

    // Snaps an approximate grid position to the nearest real intersection.
    public Vector2Int NearestNode(Vector2Int approx)
    {
        Vector2Int best = approx;
        int bestDist = int.MaxValue;
        foreach (var node in Adjacency.Keys)
        {
            int dist = Mathf.Abs(node.x - approx.x) + Mathf.Abs(node.y - approx.y);
            if (dist < bestDist) { bestDist = dist; best = node; }
        }
        return best;
    }

    public List<Vector2Int> FindPathNoImmediateReverse(Vector2Int start, Vector2Int goal, Vector2Int forbiddenFirstStep)
{
    if (start == goal) return new List<Vector2Int> { start };
    if (!Adjacency.ContainsKey(start) || !Adjacency.ContainsKey(goal)) return null;

    var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
    var visited = new HashSet<Vector2Int> { start };
    var queue = new Queue<Vector2Int>();
    queue.Enqueue(start);
    bool expandingStart = true;

    while (queue.Count > 0)
    {
        var current = queue.Dequeue();
        if (current == goal) break;

        foreach (var neighbor in Adjacency[current])
        {
            if (expandingStart && current == start && neighbor == forbiddenFirstStep) continue;
            if (visited.Contains(neighbor)) continue;
            visited.Add(neighbor);
            cameFrom[neighbor] = current;
            queue.Enqueue(neighbor);
        }
        if (current == start) expandingStart = false;
    }

    if (!cameFrom.ContainsKey(goal)) return null;

    var path = new List<Vector2Int> { goal };
    var node = goal;
    while (node != start) { node = cameFrom[node]; path.Add(node); }
    path.Reverse();
    return path;
}
}