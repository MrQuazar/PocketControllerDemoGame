using PocketController;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class EyeShutter : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] float coveredProximityThreshold = 3f;
    [SerializeField] float minShutSeconds = 0.3f;

    [Header("Eyelid feel")]
    [SerializeField] float closeSpeed = 8f;
    [SerializeField] float openSpeed = 4f;

    float _shutTimer;
    public float ClosedAmount { get; private set; }
    public bool IsShut => ClosedAmount >= 0.999f;

    public static EyeShutter Instance { get; private set; }

    void Awake()
    {
        Instance = this;
    }

    void Update()
    {
        bool covered = IsCovered();

        if (covered) _shutTimer = minShutSeconds;
        else if (_shutTimer > 0f) _shutTimer -= Time.deltaTime;

        bool shouldBeShut = covered || _shutTimer > 0f;
        float target = shouldBeShut ? 1f : 0f;
        float speed = shouldBeShut ? closeSpeed : openSpeed;

        ClosedAmount = Mathf.MoveTowards(ClosedAmount, target, speed * Time.deltaTime);

        if (GhostGameUI.Instance != null)
        {
            var img = GhostGameUI.Instance.BlackoutImage;
            bool shouldBeEnabled = ClosedAmount > 0f;
            if (img.enabled != shouldBeEnabled)
                img.enabled = shouldBeEnabled;

            var c = img.color;
            c.a = ClosedAmount;
            img.color = c;
        }
    }

    // Phone proximity sensor, Space, or gamepad X - any one counts.
    bool IsCovered()
    {
        var player = PocketControllerSensors.Instance != null ? PocketControllerSensors.Instance.GetFirstPlayer() : null;
        if (player != null && player.HasSensor(PocketSensorId.Proximity) && player.Proximity <= coveredProximityThreshold)
            return true;

        if (Keyboard.current != null && Keyboard.current.spaceKey.isPressed)
            return true;

        var pad = Gamepad.current;
        if (pad != null && pad.buttonWest.isPressed) // X on Xbox-layout mapping
            return true;

        return false;
    }
}