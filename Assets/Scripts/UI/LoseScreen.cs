using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LoseScreen : MonoBehaviour
{
    public static LoseScreen Instance { get; private set; }

    [SerializeField] GameObject loseScreenRoot; // panel with background + retry/quit buttons, disabled by default
    [SerializeField] Button retryButton;
    [SerializeField] Button quitButton;
    [Tooltip("Scene to load on Quit - must be added to Build Settings.")]
    [SerializeField] string mainMenuSceneName = "MainMenu";
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip crashClip;

    public bool IsShowing { get; private set; }

    /// Fires after Show() - hook game-specific cleanup here without LoseScreen needing to know the game.
    public event Action OnShown;

    public void Show()
    {
        if (IsShowing) return;
        IsShowing = true;
        BlockingOverlay.Show();
        if (loseScreenRoot != null) loseScreenRoot.SetActive(true);

        if (audioSource != null && crashClip != null)
        {
            audioSource.PlayOneShot(crashClip);
            StartCoroutine(StopEverythingElseAfter(crashClip.length));
        }
        else
        {
            StopEverythingElseNow();
        }

        // Needs an initial selection or a gamepad/phone can't act until a mouse click sets one.
        if (retryButton != null && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(retryButton.gameObject);

        OnShown?.Invoke();
    }

    // Waits for the lose stinger to finish first - stopping other audio
    // immediately can cut it off if it shares an AudioSource with the music.
    IEnumerator StopEverythingElseAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        StopEverythingElseNow();
    }

    void StopEverythingElseNow()
    {
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (source == audioSource) continue;
            if (source.isPlaying) source.Stop();
        }
    }

    void Awake()
    {
        Instance = this;
        if (loseScreenRoot != null) loseScreenRoot.SetActive(false);
        if (retryButton != null) retryButton.onClick.AddListener(Retry);
        if (quitButton != null) quitButton.onClick.AddListener(QuitToMainMenu);
    }

    void OnDestroy()
    {
        if (IsShowing) BlockingOverlay.Hide();
    }

    void Retry()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void QuitToMainMenu()
    {
        Time.timeScale = 1f; // in case this fires while something else left the game paused

        // MainMenu has its own looping music - without this, whatever this
        // scene's music/SFX were doing keeps playing right alongside it.
        foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            source.Stop();

        SceneManager.LoadScene(mainMenuSceneName);
    }
}
