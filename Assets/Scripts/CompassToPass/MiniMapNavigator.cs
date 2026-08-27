using System.Collections.Generic;
using PocketController;
using UnityEngine;
using UnityEngine.InputSystem;

public class MinimapNavigator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] MinimapDrive drive;
    [SerializeField] LineRenderer pathLine;
    [SerializeField] AudioSource audioSource;

    [Header("Turn Cues")]
    [SerializeField] AudioClip turnNorthClip;
    [SerializeField] AudioClip turnSouthClip;
    [SerializeField] AudioClip turnEastClip;
    [SerializeField] AudioClip turnWestClip;
    [SerializeField] float cueLeadSeconds = 4f;

    CityGraph _graph;
    Dictionary<Vector2Int, Vector3> _nodeWorld;
    Vector2Int _goalNode;

    Vector2Int _currentNode;
    Vector2Int _currentDir;
    Vector2Int _travelingToNode;
    List<Vector2Int> _guidePath; // recommended route from wherever the car currently is
    Vector2Int? _previousNode;
    bool _cuedThisSegment;
    bool _finished;
    Vector2Int? _pendingDirection;
    public Vector2Int? PendingDirection => _pendingDirection;

    public void Initialize(CityGraph graph, Dictionary<Vector2Int, Vector3> nodeWorld, Vector2Int startNode, Vector2Int goalNode)
    {
        _graph = graph;
        _nodeWorld = nodeWorld;
        _goalNode = goalNode;
        _currentNode = startNode;

        drive.OnTargetReached += OnNodeReached;

        var initialGuide = graph.FindPath(startNode, goalNode);
        Vector2Int fallback = initialGuide != null && initialGuide.Count > 1
            ? initialGuide[1] - initialGuide[0]
            : Vector2Int.up;

        BeginSegment(startNode, fallback);
    }

    void Update()
    {
        if (_finished || drive.Character == null) return;

        SamplePendingDirection();

        if (_cuedThisSegment) return;

        float distance = Vector3.Distance(drive.Character.position, _nodeWorld[_travelingToNode]);
        float eta = drive.CurrentSpeed > 0.01f ? distance / drive.CurrentSpeed : float.MaxValue;

        if (eta <= cueLeadSeconds)
        {
            _cuedThisSegment = true;
            PlayCueIfTurn();
        }
    }

    void SamplePendingDirection()
    {
        if (TryGetRequestedDirection(out var dir))
            _pendingDirection = dir;
    }

    void OnNodeReached()
    {
        if (_finished) return;

        Vector2Int arrivedNode = _travelingToNode;
        _currentNode = arrivedNode;

        if (arrivedNode == _goalNode)
        {
            _finished = true;
            drive.DrivingEnabled = false;
            if (pathLine != null) pathLine.positionCount = 0;
            if (WinScreen.Instance != null) WinScreen.Instance.Show();
            return;
        }

        BeginSegment(arrivedNode, _currentDir);
    }

    void BeginSegment(Vector2Int fromNode, Vector2Int fallbackDir)
    {
        Vector2Int chosenDir = _pendingDirection ?? fallbackDir;

        if (_previousNode.HasValue && fromNode + chosenDir == _previousNode.Value)
            chosenDir = fallbackDir; // no U-turns

        Vector2Int nextNode = fromNode + chosenDir;

        if (!_graph.Adjacency.TryGetValue(fromNode, out var neighbors) || !neighbors.Contains(nextNode))
        {
            Crash();
            return;
        }

        _previousNode = fromNode;
        _currentDir = chosenDir;
        _travelingToNode = nextNode;
        drive.SetTarget(_nodeWorld[nextNode]);
        _pendingDirection = null; // consumed - next Update starts refilling it fresh

        _guidePath = _graph.FindPathNoImmediateReverse(nextNode, _goalNode, fromNode);
        DrawGuideLine();
        _cuedThisSegment = false;
    }
    void Crash()
    {
        _finished = true;
        drive.DrivingEnabled = false;
        if (pathLine != null) pathLine.positionCount = 0;
        if (LoseScreen.Instance != null) LoseScreen.Instance.Show();
    }

    void DrawGuideLine()
    {
        if (pathLine == null || _guidePath == null) return;

        pathLine.positionCount = _guidePath.Count;
        for (int i = 0; i < _guidePath.Count; i++)
            pathLine.SetPosition(i, _nodeWorld[_guidePath[i]]);
    }

    void PlayCueIfTurn()
    {
        if (_guidePath == null || _guidePath.Count < 2) return;

        Vector2Int upcomingDir = _guidePath[1] - _guidePath[0];
        if (upcomingDir != _currentDir)
            PlayDirectionalClip(upcomingDir);
    }

    void PlayDirectionalClip(Vector2Int dir)
    {
        if (audioSource == null) return;

        AudioClip clip =
            dir == Vector2Int.up ? turnNorthClip :
            dir == Vector2Int.down ? turnSouthClip :
            dir == Vector2Int.right ? turnEastClip :
            dir == Vector2Int.left ? turnWestClip : null;

        if (clip != null) audioSource.PlayOneShot(clip);
    }

    bool TryGetRequestedDirection(out Vector2Int dir)
    {
        var player = PocketControllerSensors.Instance != null ? PocketControllerSensors.Instance.GetFirstPlayer() : null;
        bool hasMagnetometer = player != null && player.HasSensor(PocketSensorId.Magnetometer);

        if (hasMagnetometer)
        {
            Vector3 mag = player.Magnetometer;
            float headingDeg = Mathf.Atan2(mag.x, mag.y) * Mathf.Rad2Deg;
            if (headingDeg < 0f) headingDeg += 360f;
            dir = DegreesToNearestDirection(headingDeg);
            return true;
        }

        var pad = Gamepad.current;
        if (pad != null)
        {
            if (pad.dpad.up.isPressed) { dir = Vector2Int.up; return true; }
            if (pad.dpad.down.isPressed) { dir = Vector2Int.down; return true; }
            if (pad.dpad.right.isPressed) { dir = Vector2Int.right; return true; }
            if (pad.dpad.left.isPressed) { dir = Vector2Int.left; return true; }
        }

        if (Keyboard.current != null)
        {
            if (Keyboard.current.upArrowKey.isPressed || Keyboard.current.wKey.isPressed) { dir = Vector2Int.up; return true; }
            if (Keyboard.current.downArrowKey.isPressed || Keyboard.current.sKey.isPressed) { dir = Vector2Int.down; return true; }
            if (Keyboard.current.rightArrowKey.isPressed || Keyboard.current.dKey.isPressed) { dir = Vector2Int.right; return true; }
            if (Keyboard.current.leftArrowKey.isPressed || Keyboard.current.aKey.isPressed) { dir = Vector2Int.left; return true; }
        }

        dir = default;
        return false;
    }

    static Vector2Int DegreesToNearestDirection(float deg)
    {
        float snapped = Mathf.Round(deg / 90f) * 90f % 360f;
        if (snapped == 0f) return Vector2Int.up;
        if (snapped == 90f) return Vector2Int.right;
        if (snapped == 180f) return Vector2Int.down;
        return Vector2Int.left;
    }
}