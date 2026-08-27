using System.Collections.Generic;
using UnityEngine;

public class MinimapBuilder : MonoBehaviour
{
    [Header("Grid")]
    [SerializeField] int gridWidth = 40;
    [SerializeField] int gridHeight = 40;
    [SerializeField] float cellSize = 2f;
    [SerializeField] int streetSpacing = 4; // cells between parallel streets - lower = denser city, more alternate routes

    [Header("Route")]
    [SerializeField] int minRouteNodeDistance = 6; // Manhattan distance in nodes - keeps start/goal from being trivially close

    [Header("Prefabs")]
    [SerializeField] GameObject roadPrefab;
    [SerializeField] GameObject goalPrefab;
    [SerializeField] GameObject playerPrefab;

    [Header("Integration")]
    [SerializeField] MinimapDrive minimapDrive;
    [SerializeField] MinimapNavigator navigator;

    int NodeCountX => gridWidth / streetSpacing + 1;
    int NodeCountY => gridHeight / streetSpacing + 1;

    void Start()
    {
        Generate();
    }

    void Generate()
    {
        var graph = new CityGraph();
        var nodeWorldPositions = new Dictionary<Vector2Int, Vector3>();

        // Full lattice: every intersection connects to its immediate neighbours,
        // so any two points have several equally-valid routes between them.
        for (int i = 0; i < NodeCountX; i++)
        {
            for (int j = 0; j < NodeCountY; j++)
            {
                var node = new Vector2Int(i, j);
                nodeWorldPositions[node] = NodeToWorld(node);

                if (i + 1 < NodeCountX) graph.AddEdge(node, new Vector2Int(i + 1, j));
                if (j + 1 < NodeCountY) graph.AddEdge(node, new Vector2Int(i, j + 1));
            }
        }

        BuildRoadVisuals();

        Vector2Int startNode = new(NodeCountX / 2, NodeCountY / 2);
        Vector2Int goalNode = PickGoalNode(startNode);

        Vector3 playerPos = nodeWorldPositions[startNode];
        playerPos.y = 5.5f;
        playerPrefab.transform.position = playerPos;
        Instantiate(goalPrefab, nodeWorldPositions[goalNode] + Vector3.up * 0.1f, Quaternion.identity, transform);

        if (minimapDrive != null)
            minimapDrive.SetCharacter(playerPrefab.transform);

        if (navigator != null)
            navigator.Initialize(graph, nodeWorldPositions, startNode, goalNode);
    }

    Vector2Int PickGoalNode(Vector2Int startNode)
    {
        Vector2Int best = startNode;
        int bestDist = 0;

        // A handful of random tries beats a while(true) loop that could spin forever
        // on a small grid where minRouteNodeDistance can't actually be satisfied.
        for (int attempt = 0; attempt < 50; attempt++)
        {
            var candidate = new Vector2Int(Random.Range(0, NodeCountX), Random.Range(0, NodeCountY));
            int dist = Mathf.Abs(candidate.x - startNode.x) + Mathf.Abs(candidate.y - startNode.y);

            if (dist >= minRouteNodeDistance) return candidate;
            if (dist > bestDist) { bestDist = dist; best = candidate; }
        }

        return best; // fallback: farthest candidate found, even if under the target distance
    }

    void BuildRoadVisuals()
    {
        int maxX = (NodeCountX - 1) * streetSpacing;
        int maxY = (NodeCountY - 1) * streetSpacing;

        for (int x = 0; x <= maxX; x++)
        {
            for (int y = 0; y <= maxY; y++)
            {
                if (x % streetSpacing == 0 || y % streetSpacing == 0)
                    Instantiate(roadPrefab, transform.position + new Vector3(x * cellSize, 0f, y * cellSize), Quaternion.identity, transform);
            }
        }
    }

    Vector3 NodeToWorld(Vector2Int node) =>
        transform.position + new Vector3(node.x * streetSpacing * cellSize, 0f, node.y * streetSpacing * cellSize);
}