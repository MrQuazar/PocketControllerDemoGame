using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GhostGameUI : MonoBehaviour
{
    public static GhostGameUI Instance { get; private set; }

    [SerializeField] Image blackoutImage;
    [SerializeField] Image jumpscareImage;
    [SerializeField] TMP_Text countdownText;

    public Image BlackoutImage => blackoutImage;
    public Image JumpscareImage => jumpscareImage;
    public TMP_Text CountdownText => countdownText;

    void Awake()
    {
        Instance = this;
    }
}