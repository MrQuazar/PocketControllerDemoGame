using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarbleMaze
{
    /// Generates a "perfect maze" (one path between any two cells, no loops)
    /// via randomized depth-first search/recursive backtracking. Stored as a
    /// 0/1 block matrix (Grid): logical cell (x,y) maps to block (2x+1,2y+1);
    /// the block between two adjacent cells is open only if carved.
    public class MazeGenerator : MonoBehaviour
    {
        [Header("Grid")]
        [Tooltip("Maze size in logical CELLS per side (not blocks). The block grid built from this is (size*2+1) per side, to make room for the walls between cells.")]
        [Min(2)] public int size = 15;
        public float cellSize = 1f;

        [Header("Generation")]
        public int seed = 0;

        [Header("Prefabs")]
        public GameObject wallPrefab;
        public GameObject spawnMarkerPrefab;
        public GameObject goalMarkerPrefab;

        [Header("Endpoints (logical cell coordinates, 0..size-1)")]
        [Tooltip("Ignored by StartNewGame() (which always randomizes). Only used if you call Generate() directly.")]
        public Vector2Int spawnCell = new Vector2Int(0, 0);
        // (-1,-1) means "unset" - defaults to the far corner cell in Generate().
        public Vector2Int goalCell = new Vector2Int(-1, -1);
        [Tooltip("Minimum grid-distance spawn and goal must be apart when randomized. <= 0 means auto (60% of size).")]
        public int minSpawnGoalDistance = -1;

        /// 0 = open floor, 1 = wall. Dimension is BlockSize, not size.
        public int[,] Grid { get; private set; }
        public int BlockSize => size * 2 + 1;
        public Vector2Int SpawnCell => spawnCell;
        public Vector2Int GoalCell { get; private set; }

        /// Fired after generating, with spawn/goal world positions.
        public event Action<Vector3, Vector3> OnMazeGenerated;

        Transform _wallParent;
        static readonly Vector2Int[] Dirs4 = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        public void Start()
        {
            seed = UnityEngine.Random.Range(int.MinValue, int.MaxValue);
            var rng = new System.Random(seed);

            spawnCell = RandomCell(rng);

            int minDist = minSpawnGoalDistance > 0 ? minSpawnGoalDistance : Mathf.RoundToInt(size * 0.6f);
            Vector2Int candidate;
            int attempts = 0;
            do
            {
                candidate = RandomCell(rng);
                attempts++;
            } while (ManhattanDistance(spawnCell, candidate) < minDist && attempts < 50);

            goalCell = candidate;

            Generate();
        }

        Vector2Int RandomCell(System.Random rng) =>
            new Vector2Int(rng.Next(0, size), rng.Next(0, size));

        static int ManhattanDistance(Vector2Int a, Vector2Int b) =>
            Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        /// Generates using whatever spawnCell/goalCell/seed are currently set.
        [ContextMenu("Generate")]
        public void Generate()
        {
            spawnCell = ClampToGrid(spawnCell);
            GoalCell = goalCell.x >= 0 && goalCell.y >= 0 ? ClampToGrid(goalCell) : new Vector2Int(size - 1, size - 1);

            Grid = GenerateMazeGrid(spawnCell);

            BuildGeometry(Grid);
            PlaceMarkers();

            OnMazeGenerated?.Invoke(CellCenterToWorld(spawnCell), CellCenterToWorld(GoalCell));
        }

        Vector2Int ClampToGrid(Vector2Int cell) =>
            new Vector2Int(Mathf.Clamp(cell.x, 0, size - 1), Mathf.Clamp(cell.y, 0, size - 1));

        /// Explicit stack (not recursion) so it can't blow the call stack on large mazes.
        int[,] GenerateMazeGrid(Vector2Int startCell)
        {
            int blockSize = BlockSize;
            var grid = new int[blockSize, blockSize];
            for (int x = 0; x < blockSize; x++)
                for (int y = 0; y < blockSize; y++)
                    grid[x, y] = 1; // start fully solid; carving opens cells and the walls between them

            var visited = new bool[size, size];
            var stack = new Stack<Vector2Int>();
            var rng = new System.Random(seed);

            visited[startCell.x, startCell.y] = true;
            OpenCell(grid, startCell);
            stack.Push(startCell);

            while (stack.Count > 0)
            {
                var current = stack.Peek();
                var neighbors = UnvisitedNeighbors(current, visited);

                if (neighbors.Count == 0)
                {
                    stack.Pop(); // dead end - backtrack
                    continue;
                }

                var next = neighbors[rng.Next(neighbors.Count)];
                CarveWallBetween(grid, current, next);
                OpenCell(grid, next);
                visited[next.x, next.y] = true;
                stack.Push(next);
            }

            return grid;
        }

        List<Vector2Int> UnvisitedNeighbors(Vector2Int cell, bool[,] visited)
        {
            var result = new List<Vector2Int>(4);
            foreach (var d in Dirs4)
            {
                var n = cell + d;
                if (n.x >= 0 && n.x < size && n.y >= 0 && n.y < size && !visited[n.x, n.y])
                    result.Add(n);
            }
            return result;
        }

        static Vector2Int CellToBlock(Vector2Int cell) => new Vector2Int(cell.x * 2 + 1, cell.y * 2 + 1);

        static void OpenCell(int[,] grid, Vector2Int cell)
        {
            var b = CellToBlock(cell);
            grid[b.x, b.y] = 0;
        }

        /// Opens the single wall block sitting directly between two
        /// orthogonally-adjacent logical cells.
        static void CarveWallBetween(int[,] grid, Vector2Int a, Vector2Int b)
        {
            var blockA = CellToBlock(a);
            var blockB = CellToBlock(b);
            var wall = new Vector2Int((blockA.x + blockB.x) / 2, (blockA.y + blockB.y) / 2);
            grid[wall.x, wall.y] = 0;
        }

        void BuildGeometry(int[,] grid)
        {
            if (_wallParent != null) DestroyImmediate(_wallParent.gameObject);
            _wallParent = new GameObject("Walls").transform;
            _wallParent.SetParent(transform, false);

            if (wallPrefab == null) return;

            int blockSize = BlockSize;
            for (int x = 0; x < blockSize; x++)
            {
                for (int y = 0; y < blockSize; y++)
                {
                    if (grid[x, y] != 1) continue;

                    var pos = CellToWorld(new Vector2Int(x, y));
                    var wall = Instantiate(wallPrefab, pos, Quaternion.identity, _wallParent);
                    wall.name = $"Wall_{x}_{y}";
                }
            }
        }

        void PlaceMarkers()
        {
            if (spawnMarkerPrefab != null)
                Instantiate(spawnMarkerPrefab, CellCenterToWorld(spawnCell), Quaternion.identity, transform);

            if (goalMarkerPrefab != null)
                Instantiate(goalMarkerPrefab, CellCenterToWorld(GoalCell), Quaternion.identity, transform);
        }

        /// World position of a raw BLOCK coordinate - for wall placement/gizmos.
        public Vector3 CellToWorld(Vector2Int block) =>
            transform.position + new Vector3(block.x * cellSize, 0f, block.y * cellSize);

        /// World position of the center of a logical CELL - for spawn/goal/marble placement.
        public Vector3 CellCenterToWorld(Vector2Int cell) => CellToWorld(CellToBlock(cell));

        void OnDrawGizmosSelected()
        {
            if (Grid == null) return;

            int blockSize = BlockSize;
            for (int x = 0; x < blockSize; x++)
            {
                for (int y = 0; y < blockSize; y++)
                {
                    var block = new Vector2Int(x, y);
                    Gizmos.color = Grid[x, y] == 1 ? new Color(0.6f, 0.2f, 0.2f, 0.6f) : new Color(0.2f, 0.6f, 0.2f, 0.15f);
                    Gizmos.DrawCube(CellToWorld(block), Vector3.one * cellSize * 0.9f);
                }
            }

            Gizmos.color = Color.cyan;
            Gizmos.DrawSphere(CellCenterToWorld(spawnCell), cellSize * 0.4f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(CellCenterToWorld(GoalCell), cellSize * 0.4f);
        }
    }
}