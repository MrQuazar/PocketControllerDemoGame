using UnityEngine;
using UnityEngine.InputSystem;

public class MinimapDrive : MonoBehaviour
{
    [SerializeField] Transform character;
    [SerializeField] float[] speedTiers = { 2f, 4f, 6f };
    [SerializeField] float rotationSpeed = 10f;

    int _tierIndex;
    Vector3 _targetPosition;
    bool _hasTarget;
    float _rideHeight;
    public bool DrivingEnabled { get; set; } = true;
    public Transform Character => character;
    public float CurrentSpeed => speedTiers[Mathf.Clamp(_tierIndex, 0, speedTiers.Length - 1)];

    public event System.Action OnTargetReached;

    public void SetCharacter(Transform newCharacter)
    {
        character = newCharacter;
        _rideHeight = character.position.y;
    }

    public void SetTarget(Vector3 worldPos)
    {
        _targetPosition = worldPos;
        _hasTarget = true;
    }

    void Update()
    {
        HandleAccelInput();

        if (!DrivingEnabled || character == null || !_hasTarget) return;

        Vector3 flatTarget = new Vector3(_targetPosition.x, _rideHeight, _targetPosition.z);

        Vector3 toTarget = flatTarget - character.position;
        toTarget.y = 0f;

        if (toTarget.sqrMagnitude > 0.0001f)
        {
            Quaternion desiredRot = Quaternion.LookRotation(toTarget.normalized);
            character.rotation = Quaternion.Slerp(character.rotation, desiredRot, rotationSpeed * Time.deltaTime);
        }

        character.position = Vector3.MoveTowards(character.position, flatTarget, CurrentSpeed * Time.deltaTime);

        if (Vector3.Distance(character.position, flatTarget) <= 0.05f)
        {
            _hasTarget = false;
            OnTargetReached?.Invoke();
        }
    }
    void HandleAccelInput()
    {
        var pad = Gamepad.current;
        bool padPressed = pad != null && pad.buttonWest.wasPressedThisFrame;
        bool keyPressed = Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame; // Enter, not Space, per spec

        if (padPressed || keyPressed) _tierIndex = (_tierIndex + 1) % speedTiers.Length;
    }
}