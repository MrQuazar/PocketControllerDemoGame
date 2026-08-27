using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    [System.Serializable]
    public struct MenuEntry
    {
        public string label;
        [Tooltip("Must exactly match the target scene's name and be added to Build Settings.")]
        public string sceneName;
    }

    [Tooltip("One entry per minigame.")]
    public MenuEntry[] entries = DefaultEntries();

    [Header("Look")]
    [SerializeField] string title = "Pocket Controller";
    [SerializeField] Color backgroundColor = new Color(0.05f, 0.05f, 0.08f, 1f);
    [SerializeField] Color buttonColor = new Color(0.16f, 0.16f, 0.24f, 1f);
    [SerializeField] Color textColor = Color.white;

    void Awake()
    {
        BuildUI();
    }

    static MenuEntry[] DefaultEntries() => new[]
    {
        new MenuEntry { label = "Marble Maze", sceneName = "MarbleMaze" },
        new MenuEntry { label = "Jumpscare Juke", sceneName = "JumpscareJuke" },
        new MenuEntry { label = "Flash Dash", sceneName = "FlashDash" },
        new MenuEntry { label = "Colour Teller", sceneName = "ColourTeller" },
        new MenuEntry { label = "Compass to Pass", sceneName = "CompassToPass" },
        new MenuEntry { label = "Day/Night Light", sceneName = "DayNightLight" },
        new MenuEntry { label = "Car War", sceneName = "CarWar" },
    };

    void BuildUI()
    {
        var canvasGO = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var background = CreateImage("Background", canvasGO.transform, backgroundColor);
        StretchToFill(background.rectTransform);

        var titleText = CreateText("Title", canvasGO.transform, title, 64, FontStyles.Bold);
        var titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -60f);
        titleRect.sizeDelta = new Vector2(1200f, 100f);

        var firstButton = BuildButtonGrid(canvasGO.transform);

        // Needs an initial selection or a gamepad/phone can't act until a mouse click sets one.
        if (firstButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(firstButton.gameObject);

        BuildAnalyticsFooter(canvasGO.transform);
    }

    void BuildAnalyticsFooter(Transform parent)
    {
        string message = $"Alpha test data is being saved to:\n{PlaySessionAnalytics.ReportFilePath}\nPlease send this file back when you're done playing - thank you!";
        var footer = CreateText("AnalyticsFooter", parent, message, 18, FontStyles.Normal);
        footer.color = new Color(textColor.r, textColor.g, textColor.b, 0.65f);

        var rect = footer.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 30f);
        rect.sizeDelta = new Vector2(1400f, 80f);
    }

    Button BuildButtonGrid(Transform parent)
    {
        var gridGO = new GameObject("ButtonGrid", typeof(RectTransform), typeof(GridLayoutGroup));
        gridGO.transform.SetParent(parent, false);
        var gridRect = (RectTransform)gridGO.transform;
        gridRect.anchorMin = new Vector2(0.5f, 0.5f);
        gridRect.anchorMax = new Vector2(0.5f, 0.5f);
        gridRect.pivot = new Vector2(0.5f, 0.5f);
        gridRect.anchoredPosition = new Vector2(0f, -40f);
        gridRect.sizeDelta = new Vector2(1200f, 500f);

        var grid = gridGO.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(360f, 110f);
        grid.spacing = new Vector2(30f, 30f);
        grid.childAlignment = TextAnchor.MiddleCenter;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;

        Button first = null;
        foreach (var entry in entries)
        {
            var button = CreateMenuButton(gridGO.transform, entry);
            if (first == null) first = button;
        }
        return first;
    }

    Button CreateMenuButton(Transform parent, MenuEntry entry)
    {
        var buttonImage = CreateImage(entry.label + " Button", parent, buttonColor);
        var buttonGO = buttonImage.gameObject;
        var button = buttonGO.AddComponent<Button>();

        var colors = button.colors;
        colors.normalColor = buttonColor;
        colors.highlightedColor = Color.Lerp(buttonColor, Color.white, 0.25f);
        colors.pressedColor = Color.Lerp(buttonColor, Color.black, 0.25f);
        colors.selectedColor = Color.Lerp(buttonColor, Color.white, 0.25f);
        button.colors = colors;

        string sceneName = entry.sceneName;
        button.onClick.AddListener(() => SceneManager.LoadScene(sceneName));

        var label = CreateText(entry.label + " Text", buttonGO.transform, entry.label, 30, FontStyles.Normal);
        StretchToFill(label.rectTransform);

        return button;
    }

    Image CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    TextMeshProUGUI CreateText(string name, Transform parent, string text, float fontSize, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = textColor;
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
