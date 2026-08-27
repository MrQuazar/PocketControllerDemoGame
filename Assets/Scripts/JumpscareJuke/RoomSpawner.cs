using System.Collections.Generic;
using UnityEngine;

public class RoomSpawner : MonoBehaviour
{
    [Header("Room bounds (XZ ground plane)")]
    [SerializeField] Vector2 cornerA; // any two opposite corners, order doesn't matter
    [SerializeField] Vector2 cornerB;
    [SerializeField] float edgeMargin = 1f;   // keep spawns this far from the walls
    [SerializeField] float spawnHeight = 0f;  // Y position everything spawns at

    [Header("Prefabs")]
    [SerializeField] GameObject[] enemyPrefabs;
    [SerializeField] int enemyCount = 5;

    [Header("Spacing")]
    [SerializeField] float minSeparation = 4f;
    [SerializeField] int maxAttemptsPerSpawn = 30;

    readonly List<Vector2> _placed = new();
    public Vector2 CornerA => cornerA;
    public Vector2 CornerB => cornerB;
    void Start()
    {
        Vector2 min = new(Mathf.Min(cornerA.x, cornerB.x), Mathf.Min(cornerA.y, cornerB.y));
        Vector2 max = new(Mathf.Max(cornerA.x, cornerB.x), Mathf.Max(cornerA.y, cornerB.y));

        min += Vector2.one * edgeMargin;
        max -= Vector2.one * edgeMargin;

        if (min.x >= max.x || min.y >= max.y)
        {
            Debug.LogError("RoomSpawner: edgeMargin leaves no usable space inside the given corners.");
            return;
        }

        for (int i = 0; i < enemyCount; i++)
            SpawnOne(enemyPrefabs[Random.Range(0, enemyPrefabs.Length)], min, max, $"enemy {i}");
    }

    void SpawnOne(GameObject prefab, Vector2 min, Vector2 max, string label)
    {
        if (prefab == null) return;

        Vector2 point = FindValidPoint(min, max, out bool foundClean);
        if (!foundClean)
            Debug.LogWarning($"RoomSpawner: couldn't satisfy minSeparation for {label} after {maxAttemptsPerSpawn} attempts - placed anyway. Room may be too small for {enemyCount} enemies + margin.");

        _placed.Add(point);
        var instance = Instantiate(prefab, new Vector3(point.x, spawnHeight, point.y), Quaternion.identity);

        // Prefab assets can't hold a scene-instance reference, so wire it here.
        var ghost = instance.GetComponent<Ghost>();
        if (ghost != null) ghost.InitializeForRoom(this);
    }

    Vector2 FindValidPoint(Vector2 min, Vector2 max, out bool foundClean)
    {
        Vector2 best = default;
        for (int attempt = 0; attempt < maxAttemptsPerSpawn; attempt++)
        {
            Vector2 candidate = new(Random.Range(min.x, max.x), Random.Range(min.y, max.y));
            if (IsFarEnough(candidate))
            {
                foundClean = true;
                return candidate;
            }
            best = candidate; // keep the last try as a fallback
        }
        foundClean = false;
        return best;
    }

    bool IsFarEnough(Vector2 candidate)
    {
        foreach (var p in _placed)
            if (Vector2.Distance(candidate, p) < minSeparation) return false;
        return true;
    }
}