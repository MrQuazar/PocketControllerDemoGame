using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PocketController;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

/// Alpha-test telemetry: per scene visited, logs duration, input types seen,
/// and which PocketController features were actually used (not just
/// available). Appends one CSV row per session to
/// Application.persistentDataPath/AlphaTestReport.csv. Self-installing via
/// RuntimeInitializeOnLoadMethod - no scene wiring needed.
///
/// Caveats for interpreting the data: a phone's virtual Xbox controller is
/// indistinguishable from a real gamepad at the Input System level, so
/// PeakGamepadCount includes phones - subtract PhonesConnectedCount for an
/// estimate of physical controllers. SensorsStreamed means "had live data",
/// not proof the player consciously engaged with it, since most sensors
/// stream the instant a phone connects regardless of what the game reads.
/// ConnectionDropCount/MaxConnectionGapSeconds are built from packet-arrival
/// gaps, not a real ping - there's no round-trip latency in the wire protocol.
public class PlaySessionAnalytics : MonoBehaviour
{
    const string FileName = "AlphaTestReport.csv";
    const string TesterIdPrefKey = "AlphaTesterId";

    /// Exposed statically so UI (MainMenuController) can show the path without a reference to this component.
    public static string ReportFilePath => Path.Combine(Application.persistentDataPath, FileName);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        var go = new GameObject("PlaySessionAnalytics");
        go.AddComponent<PlaySessionAnalytics>();
        DontDestroyOnLoad(go);
    }

    string _testerId;
    string _filePath;

    // Current session state - reset every time the active scene changes.
    string _sceneName;
    float _sessionStartRealtime;
    bool _phoneConnected;
    bool _gamepadActivity;
    bool _keyboardActivity;
    bool _cameraUsed;
    bool _micToggleEnabled;
    bool _nfcUsed;
    bool _touchUsed;
    readonly HashSet<PocketSensorId> _sensorsStreamed = new();
    readonly HashSet<string> _connectionModes = new();
    readonly HashSet<PocketPlayerSensors> _distinctPhones = new();
    readonly Dictionary<PocketPlayerSensors, PhoneTrackState> _phoneTrack = new();
    int _peakGamepadCount;
    int _connectionDropCount;
    float _maxConnectionGapSeconds;
    string _outcome = "Unknown";
    WinScreen _subscribedWinScreen;
    LoseScreen _subscribedLoseScreen;

    class PhoneTrackState
    {
        public float LastKnownPacketRealtime;
        public bool WasStale;
    }

    // Scenes that aren't an actual minigame - nothing meaningful to log for these.
    static readonly HashSet<string> NonGameScenes = new() { "MainMenu", "SampleScene" };

    void Awake()
    {
        _testerId = GetOrCreateTesterId();
        _filePath = ReportFilePath;
        EnsureFileHasHeader();
        Debug.Log($"[Analytics] Alpha test report for this PC: {_filePath}");

        SceneManager.activeSceneChanged += HandleActiveSceneChanged;
        BeginSession(SceneManager.GetActiveScene().name);
    }

    void OnDestroy()
    {
        SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
    }

    void OnApplicationQuit()
    {
        EndSession();
    }

    void OnEnable()
    {
        if (PocketControllerSensors.Instance != null) SubscribeToSensors(PocketControllerSensors.Instance);
        else StartCoroutine(WaitForSensorsInstance());
    }

    System.Collections.IEnumerator WaitForSensorsInstance()
    {
        while (PocketControllerSensors.Instance == null) yield return null;
        SubscribeToSensors(PocketControllerSensors.Instance);
    }

    void SubscribeToSensors(PocketControllerSensors sensors)
    {
        sensors.OnPlayerJoined += HandlePlayerJoined;
        sensors.OnCapabilitiesUpdated += HandleCapabilitiesUpdated;
        sensors.OnSensorUpdated += HandleSensorUpdated;
        sensors.OnNfcTagDetected += HandleNfcTagDetected;
        sensors.OnPhotoReceived += HandlePhotoReceived;

        foreach (var player in sensors.Players.Values) HandlePlayerJoined(player);
    }

    void HandleActiveSceneChanged(Scene previous, Scene next)
    {
        EndSession();
        BeginSession(next.name);
    }

    void BeginSession(string sceneName)
    {
        _sceneName = sceneName;
        _sessionStartRealtime = Time.realtimeSinceStartup;
        _phoneConnected = PocketControllerSensors.Instance != null && PocketControllerSensors.Instance.Players.Count > 0;
        _gamepadActivity = false;
        _keyboardActivity = false;
        _cameraUsed = false;
        _micToggleEnabled = false;
        _nfcUsed = false;
        _touchUsed = false;
        _sensorsStreamed.Clear();
        _connectionModes.Clear();
        _distinctPhones.Clear();
        _phoneTrack.Clear();
        _peakGamepadCount = 0;
        _connectionDropCount = 0;
        _maxConnectionGapSeconds = 0f;
        _outcome = "Unknown";

        // Captured directly rather than re-reading .Instance in EndSession() -
        // a new scene's WinScreen/LoseScreen may have already replaced it.
        _subscribedWinScreen = WinScreen.Instance;
        _subscribedLoseScreen = LoseScreen.Instance;
        if (_subscribedWinScreen != null) _subscribedWinScreen.OnShown += HandleWin;
        if (_subscribedLoseScreen != null) _subscribedLoseScreen.OnShown += HandleLose;
    }

    void EndSession()
    {
        if (_sceneName == null) return;

        if (_subscribedWinScreen != null) _subscribedWinScreen.OnShown -= HandleWin;
        if (_subscribedLoseScreen != null) _subscribedLoseScreen.OnShown -= HandleLose;
        _subscribedWinScreen = null;
        _subscribedLoseScreen = null;

        if (!NonGameScenes.Contains(_sceneName))
            AppendRow();

        _sceneName = null;
    }

    void HandleWin() => _outcome = "Win";
    void HandleLose() => _outcome = "Lose";

    void Update()
    {
        if (!_gamepadActivity) _gamepadActivity = AnyGamepadActive();
        if (!_keyboardActivity) _keyboardActivity = Keyboard.current != null && Keyboard.current.anyKey.isPressed;

        _peakGamepadCount = Mathf.Max(_peakGamepadCount, Gamepad.all.Count);
        TrackConnectionQuality();
    }

    static bool AnyGamepadActive()
    {
        foreach (var pad in Gamepad.all)
        {
            if (pad.leftStick.ReadValue().sqrMagnitude > 0.04f) return true;
            if (pad.rightStick.ReadValue().sqrMagnitude > 0.04f) return true;
            if (pad.leftTrigger.isPressed || pad.rightTrigger.isPressed) return true;
            foreach (var control in pad.allControls)
            {
                if (control is ButtonControl button && button.isPressed) return true;
            }
        }
        return false;
    }

    // Watches each phone's LastPacketRealtime for gaps and stale transitions.
    void TrackConnectionQuality()
    {
        if (PocketControllerSensors.Instance == null) return;

        foreach (var player in PocketControllerSensors.Instance.Players.Values)
        {
            if (!_phoneTrack.TryGetValue(player, out var state))
            {
                state = new PhoneTrackState { LastKnownPacketRealtime = player.LastPacketRealtime };
                _phoneTrack[player] = state;
            }

            if (player.LastPacketRealtime > state.LastKnownPacketRealtime)
            {
                float gap = player.LastPacketRealtime - state.LastKnownPacketRealtime;
                _maxConnectionGapSeconds = Mathf.Max(_maxConnectionGapSeconds, gap);
                state.LastKnownPacketRealtime = player.LastPacketRealtime;
            }

            bool stale = player.IsStale();
            if (stale && !state.WasStale) _connectionDropCount++;
            state.WasStale = stale;
        }
    }

    void HandlePlayerJoined(PocketPlayerSensors player)
    {
        _phoneConnected = true;
        _distinctPhones.Add(player);
    }

    void HandleCapabilitiesUpdated(PocketPlayerSensors player)
    {
        if (player.HasCapability(PocketDeviceCapability.Microphone)) _micToggleEnabled = true;
        _connectionModes.Add(player.HasCapability(PocketDeviceCapability.UsbConnection) ? "USB" : "WiFi");
    }

    void HandleSensorUpdated(PocketPlayerSensors player, PocketSensorId id)
    {
        _sensorsStreamed.Add(id);
        if (id == PocketSensorId.Touchscreen && player.TouchPoints.Count > 0) _touchUsed = true;
    }

    void HandleNfcTagDetected(PocketPlayerSensors player, byte[] tagId) => _nfcUsed = true;
    void HandlePhotoReceived(PocketPlayerSensors player, Texture2D texture) => _cameraUsed = true;

    void AppendRow()
    {
        float duration = Time.realtimeSinceStartup - _sessionStartRealtime;
        string sensorList = string.Join(";", _sensorsStreamed);
        string modeList = string.Join(";", _connectionModes);

        string row = string.Join(",",
            Csv(_testerId),
            Csv(DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)),
            Csv(_sceneName),
            duration.ToString("F1", CultureInfo.InvariantCulture),
            Csv(_outcome),
            _phoneConnected ? "1" : "0",
            _gamepadActivity ? "1" : "0",
            _keyboardActivity ? "1" : "0",
            _cameraUsed ? "1" : "0",
            _micToggleEnabled ? "1" : "0",
            _nfcUsed ? "1" : "0",
            _touchUsed ? "1" : "0",
            Csv(sensorList),
            Csv(modeList),
            _distinctPhones.Count.ToString(CultureInfo.InvariantCulture),
            _peakGamepadCount.ToString(CultureInfo.InvariantCulture),
            _connectionDropCount.ToString(CultureInfo.InvariantCulture),
            _maxConnectionGapSeconds.ToString("F1", CultureInfo.InvariantCulture));

        try
        {
            File.AppendAllText(_filePath, row + "\n");
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Analytics] Couldn't write to {_filePath}: {ex.Message}");
        }
    }

    void EnsureFileHasHeader()
    {
        if (File.Exists(_filePath)) return;

        string header = string.Join(",",
            "TesterId", "SessionStartUtc", "Game", "DurationSeconds", "Outcome",
            "PhoneConnected", "GamepadActivityDetected", "KeyboardActivityDetected",
            "CameraUsed", "MicToggleEnabled", "NfcUsed", "TouchUsed", "SensorsStreamed",
            "ConnectionModes", "PhonesConnectedCount", "PeakGamepadCount",
            "ConnectionDropCount", "MaxConnectionGapSeconds");

        try
        {
            File.WriteAllText(_filePath, header + "\n");
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Analytics] Couldn't create {_filePath}: {ex.Message}");
        }
    }

    static string GetOrCreateTesterId()
    {
        string existing = PlayerPrefs.GetString(TesterIdPrefKey, string.Empty);
        if (!string.IsNullOrEmpty(existing)) return existing;

        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I - avoids look-alike mixups when read back by hand
        var rng = new System.Random();
        var id = new char[6];
        for (int i = 0; i < id.Length; i++) id[i] = chars[rng.Next(chars.Length)];
        string generated = new string(id);

        PlayerPrefs.SetString(TesterIdPrefKey, generated);
        PlayerPrefs.Save();
        return generated;
    }

    // Minimal CSV escaping - wraps in quotes and doubles any embedded quotes
    // whenever the value contains a comma, quote, or newline.
    static string Csv(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
