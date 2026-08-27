using System.Collections.Generic;
using System.Text;
using UnityEngine;
using PocketController;

namespace MarbleMaze
{
    /// On-screen + console diagnostics for PocketController. Stage 1: a phone
    /// connected (OnPlayerJoined). Stage 2: sensor packets are arriving for it.
    public class PocketControllerDiagnostics : MonoBehaviour
    {
        [Tooltip("Show an on-screen overlay in addition to console logs.")]
        public bool showOnScreenOverlay = true;
        [Tooltip("Minimum seconds between repeated console log lines per sensor, so the console doesn't flood.")]
        public float logThrottleSeconds = 0.5f;

        PocketPlayerSensors _phone;
        bool _loggedFound;
        readonly Dictionary<PocketSensorId, float> _lastLogTime = new();

        void OnEnable()
        {
            if (PocketControllerSensors.Instance == null)
            {
                Debug.LogWarning("[PocketController] PocketControllerSensors.Instance is null - is the component in the scene and has Awake() run yet?");
                return;
            }

            PocketControllerSensors.Instance.OnPlayerJoined += HandlePlayerJoined;
            PocketControllerSensors.Instance.OnCapabilitiesUpdated += HandleCapabilitiesUpdated;
            PocketControllerSensors.Instance.OnSensorUpdated += HandleSensorUpdated;

            var existing = PocketControllerSensors.Instance.GetFirstPlayer();
            if (existing != null) HandlePlayerJoined(existing);
        }

        void OnDisable()
        {
            if (PocketControllerSensors.Instance == null) return;
            PocketControllerSensors.Instance.OnPlayerJoined -= HandlePlayerJoined;
            PocketControllerSensors.Instance.OnCapabilitiesUpdated -= HandleCapabilitiesUpdated;
            PocketControllerSensors.Instance.OnSensorUpdated -= HandleSensorUpdated;
        }

        void HandlePlayerJoined(PocketPlayerSensors player)
        {
            _phone = player;
            if (!_loggedFound)
            {
                _loggedFound = true;
                Debug.Log($"[PocketController] STAGE 1 OK - controller found. SessionId={player.SessionId}");
            }
        }

        void HandleCapabilitiesUpdated(PocketPlayerSensors player)
        {
            if (player != _phone) return;
            Debug.Log($"[PocketController] Capabilities packet received. Mask=0x{player.CapabilityMask:X} Sensors={DescribeCapabilities(player)}");
        }

        void HandleSensorUpdated(PocketPlayerSensors player, PocketSensorId id)
        {
            if (player != _phone) return;

            float now = Time.realtimeSinceStartup;
            if (_lastLogTime.TryGetValue(id, out var last) && now - last < logThrottleSeconds) return;
            _lastLogTime[id] = now;

            string valueStr = id switch
            {
                PocketSensorId.Light => player.Light.ToString("F1") + " lux",
                PocketSensorId.Gyroscope => player.Gyroscope.ToString("F3"),
                PocketSensorId.Accelerometer => player.Accelerometer.ToString("F3"),
                PocketSensorId.RotationVector => player.Rotation.eulerAngles.ToString("F1"),
                _ => "(raw values not printed - see PocketPlayerSensors getters)"
            };

            Debug.Log($"[PocketController] STAGE 2 - Sensor update: {id} = {valueStr}");
        }

        string DescribeCapabilities(PocketPlayerSensors player)
        {
            var sb = new StringBuilder("[");
            foreach (PocketSensorId id in System.Enum.GetValues(typeof(PocketSensorId)))
            {
                if (player.HasSensor(id)) sb.Append(id).Append(' ');
            }
            sb.Append(']');
            return sb.ToString();
        }

        void OnGUI()
        {
            if (!showOnScreenOverlay) return;

            GUI.Box(new Rect(10, 10, 360, 190), "PocketController Diagnostics");
            int y = 35;

            if (_phone == null)
            {
                GUI.Label(new Rect(20, y, 340, 20), "Stage 1: NOT FOUND - waiting for a phone to connect...");
                return;
            }

            GUI.Label(new Rect(20, y, 340, 20), $"Stage 1: FOUND - session {_phone.SessionId}"); y += 20;
            GUI.Label(new Rect(20, y, 340, 20), $"Stale: {_phone.IsStale()}  (last packet {Time.realtimeSinceStartup - _phone.LastPacketRealtime:F1}s ago)"); y += 20;
            GUI.Label(new Rect(20, y, 340, 20), $"Capability mask: 0x{_phone.CapabilityMask:X}"); y += 20;
            GUI.Label(new Rect(20, y, 340, 20), $"Has Light: {_phone.HasSensor(PocketSensorId.Light)}   Has Gyroscope: {_phone.HasSensor(PocketSensorId.Gyroscope)}"); y += 20;
            GUI.Label(new Rect(20, y, 340, 20), $"Light: {_phone.Light:F1} lux"); y += 20;
            GUI.Label(new Rect(20, y, 340, 20), $"Gyroscope: {_phone.Gyroscope:F3}"); y += 20;
            GUI.Label(new Rect(20, y, 340, 20), $"Accelerometer: {_phone.Accelerometer:F3}"); y += 20;
        }
    }
}
