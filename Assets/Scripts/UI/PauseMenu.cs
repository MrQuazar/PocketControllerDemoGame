using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Drop-in pause menu for any minigame: Escape or gamepad/phone Start toggles
/// it, Resume, Quit to main menu. Pauses via Time.timeScale = 0.
public class PauseMenu : MonoBehaviour
{
    [SerializeField] GameObject pausePanelRoot;
    [SerializeField] Button resumeButton;
    [SerializeField] Button quitButton;

    [Tooltip("Scene to load on Quit - must be added to Build Settings.")]
    [SerializeField] string mainMenuSceneName = "MainMenu";

    public bool IsPaused { get; private set; }

    void Awake()
    {
        if (pausePanelRoot != null) pausePanelRoot.SetActive(false);
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (quitButton != null) quitButton.onClick.AddListener(QuitToMainMenu);
    }

    void OnDestroy()
    {
        // Guards against a stray Time.timeScale=0 surviving a scene change mid-pause.
        if (IsPaused) Time.timeScale = 1f;
    }

    void Update()
    {
        if (!IsPaused && BlockingOverlay.AnyActive) return; // don't pause over a win/lose/start/results screen

        if (WasTogglePressed())
        {
            if (IsPaused) Resume();
            else Pause();
        }
    }

    static bool WasTogglePressed()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
        var pad = Gamepad.current;
        if (pad != null && pad.startButton.wasPressedThisFrame) return true;
        return false;
    }

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;
        Time.timeScale = 0f;
        if (pausePanelRoot != null) pausePanelRoot.SetActive(true);

        // Needs an initial selection or a gamepad/phone can't act until a mouse click sets one.
        if (resumeButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        Time.timeScale = 1f;
        if (pausePanelRoot != null) pausePanelRoot.SetActive(false);
    }

    public void QuitToMainMenu()
    {
        // Must restore this before leaving - a frozen timeScale would carry
        // over and freeze whatever scene loads next too.
        Time.timeScale = 1f;
        IsPaused = false;

        // MainMenu has its own looping music - without this, whatever this
        // scene's music/SFX were doing keeps playing right alongside it.
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            source.Stop();

        SceneManager.LoadScene(mainMenuSceneName);
    }
}
