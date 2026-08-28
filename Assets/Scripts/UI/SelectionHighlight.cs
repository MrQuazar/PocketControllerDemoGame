using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Self-installing focus box that tracks whatever UI element the EventSystem
/// currently has selected, so gamepad/phone navigation is visible without a
/// mouse cursor. Draws on its own always-on-top Canvas, no scene wiring
/// needed. DontDestroyOnLoad is safe here - a single dedicated root object
/// with nothing else attached, unlike the earlier PocketControllerSensors bug.
public class SelectionHighlight : MonoBehaviour
{
    const float BorderThickness = 4f;
    static readonly Color HighlightColor = new Color(1f, 0.85f, 0.1f, 1f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        var go = new GameObject("SelectionHighlight");
        go.AddComponent<SelectionHighlight>();
        DontDestroyOnLoad(go);
    }

    RectTransform _box;
    Image[] _edges;

    void Awake()
    {
        var canvasGO = new GameObject("SelectionHighlightCanvas", typeof(Canvas));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760; // above every other menu, including win/lose overlays

        _box = new GameObject("Box", typeof(RectTransform)).GetComponent<RectTransform>();
        _box.SetParent(canvasGO.transform, false);
        _box.anchorMin = _box.anchorMax = _box.pivot = new Vector2(0.5f, 0.5f);

        _edges = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            var edge = new GameObject($"Edge{i}", typeof(Image)).GetComponent<Image>();
            edge.transform.SetParent(_box, false);
            edge.color = HighlightColor;
            edge.raycastTarget = false;
            edge.rectTransform.anchorMin = edge.rectTransform.anchorMax = edge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _edges[i] = edge;
        }

        _box.gameObject.SetActive(false);
    }

    void Update()
    {
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        var targetRect = selected != null && selected.activeInHierarchy ? selected.GetComponent<RectTransform>() : null;

        if (targetRect == null)
        {
            _box.gameObject.SetActive(false);
            return;
        }

        _box.gameObject.SetActive(true);
        PositionAround(targetRect);
    }

    // Copies the target's world-space corners onto our own overlay canvas -
    // works regardless of which Canvas/render mode the target lives on,
    // since a Screen Space Overlay canvas's world position already equals
    // screen pixels.
    void PositionAround(RectTransform target)
    {
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        Vector3 min = corners[0], max = corners[2];

        _box.position = (min + max) / 2f;
        Vector2 size = new Vector2(max.x - min.x, max.y - min.y) + Vector2.one * (BorderThickness * 2f);
        _box.sizeDelta = size;

        SetEdge(_edges[0], new Vector2(0, size.y / 2f - BorderThickness / 2f), new Vector2(size.x, BorderThickness)); // top
        SetEdge(_edges[1], new Vector2(0, -size.y / 2f + BorderThickness / 2f), new Vector2(size.x, BorderThickness)); // bottom
        SetEdge(_edges[2], new Vector2(-size.x / 2f + BorderThickness / 2f, 0), new Vector2(BorderThickness, size.y)); // left
        SetEdge(_edges[3], new Vector2(size.x / 2f - BorderThickness / 2f, 0), new Vector2(BorderThickness, size.y)); // right
    }

    static void SetEdge(Image edge, Vector2 anchoredPos, Vector2 size)
    {
        edge.rectTransform.anchoredPosition = anchoredPos;
        edge.rectTransform.sizeDelta = size;
    }
}
