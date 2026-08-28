using PocketController;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class DayNightLight : MonoBehaviour
{
    [Header("Eyelid Visual")]
    [SerializeField] Image eyelidOverlay; // covers the screen; tints black -> red as light rises
    [SerializeField] float overlayAlpha = 0.92f;

    [Header("Light Mapping")]
    [SerializeField] float minLux = 1f;    // below this reads as pitch black (0)
    [SerializeField] float maxLux = 1000f; // at/above this reads as fully lit (1) - tune against your test room
    [SerializeField] float manualShiftSpeed = 0.35f; // units/sec for dpad or keyboard fallback

    [Header("Skyboxes")]
    [SerializeField] Material nightSkybox;    // level 0.00 - 0.25
    [SerializeField] Material morningSkybox;  // level 0.25 - 0.50
    [SerializeField] Material noonSkybox;     // level 0.50 - 0.75
    [SerializeField] Material eveningSkybox;  // level 0.75 - 1.00

    [Header("Goal")]
    [SerializeField] GameObject nightGoal;

    bool _eyesClosed = true;
    float _level = 1; // 0 = pitch dark, 1 = fully bright
    bool _won;

    void Start()
    {
        if (WinScreen.Instance != null) WinScreen.Instance.OnShown += FreezeForWin;
    }

    void OnDestroy()
    {
        if (WinScreen.Instance != null) WinScreen.Instance.OnShown -= FreezeForWin;
    }

    // Without this, nightGoal kept toggling active as the cycle continued
    // past the win, re-firing OnTriggerEnter and the win stinger with it.
    void FreezeForWin() => _won = true;

    void Update()
    {
        if (_won) return;

        Gamepad pad = Gamepad.current;
        HandleToggle(pad);

        if (_eyesClosed)
            UpdateLevel(pad);

        UpdateEyelidVisual();
        UpdateSkybox();
    }

    void HandleToggle(Gamepad pad)
    {
        bool padPressed = pad != null && pad.buttonWest.wasPressedThisFrame; // X on Xbox-layout mapping
        bool keyPressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;

        if (padPressed || keyPressed)
            _eyesClosed = !_eyesClosed;
    }

    // Sensor takes priority when available; gamepad and keyboard are both
    // checked independently below that (not gated behind gamepad presence).
    void UpdateLevel(Gamepad pad)
    {
        if (TryGetSensorLevel(out var sensorLevel))
        {
            _level = sensorLevel;
            return;
        }

        if (pad != null)
        {
            if (pad.rightTrigger.isPressed) _level += manualShiftSpeed * Time.deltaTime;
            if (pad.leftTrigger.isPressed) _level -= manualShiftSpeed * Time.deltaTime;
        }

        if (Keyboard.current != null)
        {
            if (Keyboard.current.upArrowKey.isPressed) _level += manualShiftSpeed * Time.deltaTime;
            if (Keyboard.current.downArrowKey.isPressed) _level -= manualShiftSpeed * Time.deltaTime;
        }

        _level = Mathf.Clamp01(_level);
    }

    bool TryGetSensorLevel(out float level)
    {
        level = 0f;
        var player = PocketControllerSensors.Instance != null ? PocketControllerSensors.Instance.GetFirstPlayer() : null;
        if (player == null || !player.HasSensor(PocketSensorId.Light)) return false;

        level = LuxToLevel(player.Light);
        return true;
    }

    float LuxToLevel(float lux)
    {
        float logLux = Mathf.Log10(Mathf.Max(lux, minLux));
        float logMin = Mathf.Log10(minLux);
        float logMax = Mathf.Log10(maxLux);
        return Mathf.Clamp01(Mathf.InverseLerp(logMin, logMax, logLux));
    }

    void UpdateEyelidVisual()
    {
        if (eyelidOverlay == null) return;

        eyelidOverlay.enabled = _eyesClosed;
        if (!_eyesClosed) return;

        Color tint = Color.Lerp(Color.black, Color.red, _level);
        tint.a = overlayAlpha;
        eyelidOverlay.color = tint;
    }

    void UpdateSkybox()
    {
        Material target =
            _level < 0.25f ? nightSkybox :
            _level < 0.5f ? morningSkybox :
            _level < 0.75f ? noonSkybox :
            eveningSkybox;

        if (target != null && RenderSettings.skybox != target)
            RenderSettings.skybox = target;

        if (nightGoal != null)
            nightGoal.SetActive(_level < 0.25f);
    }
}
