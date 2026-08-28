using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] Transform cameraPivot; // the child camera transform - pitch rotates this, not the body

    [Header("Movement")]
    [SerializeField] float moveSpeed = 4f;
    [SerializeField] float gravity = -20f;
    [SerializeField] float stickDeadzone = 0.15f;

    [Header("Look")]
    [SerializeField] float lookSpeed = 120f; // degrees/sec at full stick deflection (gamepad)
    [SerializeField] float mouseSensitivity = 0.15f; // degrees per pixel of mouse delta
    [SerializeField] float minPitch = -80f;
    [SerializeField] float maxPitch = 80f;
    [Tooltip("Pulls stick look toward pure horizontal/vertical, like Apex/other FPS games - 0 disables, higher snaps harder. A true 45 degree push still looks diagonal; only near-axis input gets straightened. Doesn't affect mouse.")]
    [Range(0f, 4f)] public float stickLookAxisSnap = 2f;

    CharacterController _controller;
    float _pitch;
    float _verticalVelocity;
    bool _lookLocked;

    void Awake()
    {
        _controller = GetComponent<CharacterController>();
    }

    void OnDestroy()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// Also drives the mouse cursor: locked+hidden while look is active.
    public bool LookLocked
    {
        get => _lookLocked;
        set
        {
            _lookLocked = value;
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
        }
    }

    void Start()
    {
        LookLocked = false; // establishes the locked/hidden cursor state on entry
    }

    void Update()
    {
        if (!LookLocked) HandleLook();
        HandleMove();
    }

    void HandleLook()
    {
        var pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stickLook = ApplyDeadzone(pad.rightStick.ReadValue(), stickDeadzone);
            stickLook = SnapTowardCardinalAxes(stickLook, stickLookAxisSnap);
            ApplyLookDelta(stickLook.x * lookSpeed * Time.deltaTime, stickLook.y * lookSpeed * Time.deltaTime);
        }

        var mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 mouseDelta = mouse.delta.ReadValue();
            ApplyLookDelta(mouseDelta.x * mouseSensitivity, mouseDelta.y * mouseSensitivity);
        }
    }

    void ApplyLookDelta(float yawDelta, float pitchDelta)
    {
        transform.Rotate(Vector3.up, yawDelta);
        _pitch = Mathf.Clamp(_pitch - pitchDelta, minPitch, maxPitch);
        cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
    }

    void HandleMove()
    {
        Vector2 move = ReadMoveInput();
        Vector3 direction = transform.right * move.x + transform.forward * move.y;

        if (_controller.isGrounded && _verticalVelocity < 0f)
            _verticalVelocity = -2f; // small downward bias keeps isGrounded true on slopes/steps

        _verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = direction * moveSpeed + Vector3.up * _verticalVelocity;
        _controller.Move(velocity * Time.deltaTime);
    }

    // Gamepad stick, then that gamepad's d-pad, then WASD - works with either or both connected.
    Vector2 ReadMoveInput()
    {
        var pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stick = ApplyDeadzone(pad.leftStick.ReadValue(), stickDeadzone);
            if (stick != Vector2.zero) return stick;

            Vector2 dpad = Vector2.zero;
            if (pad.dpad.up.isPressed) dpad.y += 1f;
            if (pad.dpad.down.isPressed) dpad.y -= 1f;
            if (pad.dpad.right.isPressed) dpad.x += 1f;
            if (pad.dpad.left.isPressed) dpad.x -= 1f;
            if (dpad != Vector2.zero) return dpad.normalized;
        }

        var kb = Keyboard.current;
        if (kb != null)
        {
            Vector2 keys = Vector2.zero;
            if (kb.wKey.isPressed) keys.y += 1f;
            if (kb.sKey.isPressed) keys.y -= 1f;
            if (kb.dKey.isPressed) keys.x += 1f;
            if (kb.aKey.isPressed) keys.x -= 1f;
            if (keys != Vector2.zero) return keys.normalized;
        }

        return Vector2.zero;
    }

    static Vector2 ApplyDeadzone(Vector2 v, float deadzone) =>
        v.magnitude < deadzone ? Vector2.zero : v;

    // Leaves the dominant axis untouched, suppresses the minor axis by
    // (minor/major)^(1+snap) - a true 45 degree push (ratio 1) is unaffected,
    // but the closer to an axis already, the harder it snaps the rest of the way.
    static Vector2 SnapTowardCardinalAxes(Vector2 v, float snap)
    {
        if (snap <= 0f) return v;

        float ax = Mathf.Abs(v.x);
        float ay = Mathf.Abs(v.y);
        if (ax < 0.0001f && ay < 0.0001f) return v;

        float exponent = 1f + snap;

        if (ax >= ay)
        {
            float y = Mathf.Sign(v.y) * ax * Mathf.Pow(ay / ax, exponent);
            return new Vector2(v.x, y);
        }
        else
        {
            float x = Mathf.Sign(v.x) * ay * Mathf.Pow(ax / ay, exponent);
            return new Vector2(x, v.y);
        }
    }
}