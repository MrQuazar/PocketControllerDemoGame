using UnityEngine;
using PocketController;

namespace MarbleMaze
{
    /// Blends a phone's tilt (Gravity sensor - stable under shake, unlike the
    /// gyro which reports angular velocity) with a local joystick fallback
    /// into one -1..1 steering input.
    [DisallowMultipleComponent]
    public class MarbleTiltInputProvider : MonoBehaviour
    {
        [Header("Pocket Controller")]
        [Tooltip("If true, use the first connected phone's sensors when available.")]
        public bool usePocketController = true;
        [Tooltip("Seconds without a packet before we treat the phone as disconnected and fall back to joystick.")]
        public float staleAfterSeconds = 2f;

        [Header("Tilt Thresholds (raw gravity units, m/s^2)")]
        [Tooltip("Below this, tilt on that axis is ignored entirely (filters out the small non-zero reading you get even with the phone flat on a table).")]
        public float deadThreshold = 1f;
        [Tooltip("Between deadThreshold and this value, the ball gets the 'slow' input strength. Above this, it gets the 'fast' input strength.")]
        public float fastThreshold = 3f;
        [Tooltip("Input strength (0-1) applied when tilt is between deadThreshold and fastThreshold - gentle acceleration.")]
        [Range(0f, 1f)] public float slowInputStrength = 0.4f;
        [Tooltip("Input strength (0-1) applied when tilt is past fastThreshold - sharp acceleration.")]
        [Range(0f, 1f)] public float fastInputStrength = 1f;

        [Range(0f, 0.3f)] public float deadzone = 0.05f;

        [Header("Joystick Fallback")]
        public string horizontalAxis = "Horizontal";
        public string verticalAxis = "Vertical";

        [Header("Axis Mapping")]
        [Tooltip("Flip if left/right feels inverted for your phone's mounting orientation.")]
        public bool invertX = false;
        [Tooltip("Flip if forward/back feels inverted for your phone's mounting orientation.")]
        public bool invertZ = false;
        [Tooltip("Recenter tilt input around whatever orientation the phone is in right now (call Calibrate(), or press calibrateKey in-editor).")]
        public KeyCode calibrateKey = KeyCode.R;

        PocketPlayerSensors _phone;
        Vector2 _calibrationOffset;

        void OnEnable()
        {
            if (PocketControllerSensors.Instance != null)
                PocketControllerSensors.Instance.OnPlayerJoined += HandlePlayerJoined;
        }

        void OnDisable()
        {
            if (PocketControllerSensors.Instance != null)
                PocketControllerSensors.Instance.OnPlayerJoined -= HandlePlayerJoined;
        }

        void Update()
        {
            if (calibrateKey != KeyCode.None && Input.GetKeyDown(calibrateKey))
                Calibrate();
        }

        void HandlePlayerJoined(PocketPlayerSensors player)
        {
            if (_phone == null) _phone = player;
        }

        /// Zeroes the current tilt reading as "flat".
        public void Calibrate()
        {
            if (TryReadRawTilt(out var raw))
                _calibrationOffset = raw;
        }

        public Vector2 GetTiltInput()
        {
            if (usePocketController && TryGetPhoneInput(out var phoneInput))
                return phoneInput;

            return GetJoystickInput();
        }

        bool TryGetPhoneInput(out Vector2 input)
        {
            input = Vector2.zero;
            if (!TryReadRawTilt(out var raw)) return false;

            var adjusted = raw - _calibrationOffset;
            input = adjusted.magnitude < deadzone ? Vector2.zero : adjusted;
            return true;
        }

        bool TryReadRawTilt(out Vector2 raw)
        {
            raw = Vector2.zero;

            if (_phone == null && PocketControllerSensors.Instance != null)
                _phone = PocketControllerSensors.Instance.GetFirstPlayer();

            if (_phone == null) return false;
            if (_phone.IsStale(staleAfterSeconds)) return false;
            if (!_phone.HasSensor(PocketSensorId.Gravity)) return false;

            Vector3 g = _phone.Gravity;

            // -gravity.y -> left, +gravity.y -> right; -gravity.x -> forward, +gravity.x -> backward
            float x = MapAxis(g.y);
            float z = MapAxis(-g.x);

            if (invertX) x = -x;
            if (invertZ) z = -z;

            raw = new Vector2(x, z);
            return true;
        }

        /// Three tiers: below deadThreshold -> 0, then slowInputStrength, then fastInputStrength.
        float MapAxis(float value)
        {
            float magnitude = Mathf.Abs(value);
            if (magnitude < deadThreshold) return 0f;

            float strength = magnitude < fastThreshold ? slowInputStrength : fastInputStrength;
            return Mathf.Sign(value) * strength;
        }

        Vector2 GetJoystickInput()
        {
            float x = Input.GetAxis(horizontalAxis);
            float z = Input.GetAxis(verticalAxis);
            var rawInput = new Vector2(x, z);
            return rawInput.magnitude < deadzone ? Vector2.zero : rawInput;
        }
    }
}