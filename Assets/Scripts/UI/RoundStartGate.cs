using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Self-building "get ready" overlay for timer-based minigames: blocks the
/// round loop until the player presses Start, so there's time to enable
/// Touch/Camera on the phone before the clock runs. Add via AddComponent
/// on a fresh GameObject, not scene wiring.
public class RoundStartGate : MonoBehaviour
{
    public string message = "Get ready, then press Start.";
    public string buttonLabel = "Start";

    /// Fires once, when the player dismisses the gate.
    public event Action OnStart;

    void Awake()
    {
        BlockingOverlay.Show();
        BuildUI();
    }

    void OnDestroy() => BlockingOverlay.Hide();

    void BuildUI()
    {
        var canvasGO = new GameObject("RoundStartGateCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var background = CreateImage("Background", canvasGO.transform, new Color(0.05f, 0.05f, 0.08f, 0.92f));
        StretchToFill(background.rectTransform);

        var text = CreateText("Message", canvasGO.transform, message, 40, FontStyles.Normal);
        var textRect = text.rectTransform;
        textRect.anchorMin = textRect.anchorMax = textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = new Vector2(0f, 60f);
        textRect.sizeDelta = new Vector2(1100f, 300f);

        var buttonImage = CreateImage("StartButton", canvasGO.transform, new Color(0.16f, 0.16f, 0.24f, 1f));
        var buttonRect = buttonImage.rectTransform;
        buttonRect.anchorMin = buttonRect.anchorMax = buttonRect.pivot = new Vector2(0.5f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(0f, -150f);
        buttonRect.sizeDelta = new Vector2(260f, 90f);

        var button = buttonImage.gameObject.AddComponent<Button>();
        button.onClick.AddListener(Dismiss);

        var label = CreateText("Label", buttonImage.transform, buttonLabel, 34, FontStyles.Bold);
        StretchToFill(label.rectTransform);

        // Needs an initial selection or a gamepad/phone can't act until a mouse click sets one.
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(button.gameObject);
    }

    void Dismiss()
    {
        OnStart?.Invoke();
        Destroy(gameObject);
    }

    static Image CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    static TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        return tmp;
    }

    static void StretchToFill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
