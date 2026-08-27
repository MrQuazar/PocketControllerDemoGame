using UnityEngine;
using TMPro;

public class CompassUI : MonoBehaviour
{
    [SerializeField] MinimapNavigator navigator;
    [SerializeField] Transform cameraTransform; // whatever the player is currently viewing through

    [Header("Compass Elements")]
    [SerializeField] RectTransform compassRoot; // parent of the 4 texts, arranged around its own pivot (top/right/bottom/left)
    [SerializeField] TextMeshProUGUI northText;
    [SerializeField] TextMeshProUGUI southText;
    [SerializeField] TextMeshProUGUI eastText;
    [SerializeField] TextMeshProUGUI westText;

    [Header("Colors")]
    [SerializeField] Color normalColor = Color.white;
    [SerializeField] Color pendingColor = Color.yellow;

    void Update()
    {
        UpdateRotation();
        UpdateHighlights();
    }

    void UpdateRotation()
    {
        if (compassRoot == null || cameraTransform == null) return;

        float cameraYaw = cameraTransform.eulerAngles.y;

        // Positive Z is counter-clockwise on a UI RectTransform, so a positive
        // cameraYaw here correctly swings North to the player's left when
        // turning right toward East.
        compassRoot.localRotation = Quaternion.Euler(0f, 0f, cameraYaw);

        CounterRotate(northText, cameraYaw);
        CounterRotate(southText, cameraYaw);
        CounterRotate(eastText, cameraYaw);
        CounterRotate(westText, cameraYaw);
    }

    // Opposite sign of compassRoot's rotation, so letters stay upright.
    void CounterRotate(TextMeshProUGUI text, float cameraYaw)
    {
        if (text == null) return;
        text.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -cameraYaw);
    }

    void UpdateHighlights()
    {
        Vector2Int? pending = navigator != null ? navigator.PendingDirection : null;

        SetHighlight(northText, pending == Vector2Int.up);
        SetHighlight(southText, pending == Vector2Int.down);
        SetHighlight(eastText, pending == Vector2Int.right);
        SetHighlight(westText, pending == Vector2Int.left);
    }

    void SetHighlight(TextMeshProUGUI text, bool isPending)
    {
        if (text == null) return;
        text.color = isPending ? pendingColor : normalColor;
    }
}