using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarCombat
{
    /// UI reference holder - CarCombatGameManager talks to this instead of
    /// holding its own SerializeField UI refs.
    public class CarCombatUI : MonoBehaviour
    {
        public static CarCombatUI Instance { get; private set; }

        [Header("Setup")]
        [SerializeField] GameObject setupPanel;
        [SerializeField] TMP_Text playerCountText;
        [SerializeField] Button increaseButton;
        [SerializeField] Button decreaseButton;
        [SerializeField] Button startButton;
        [SerializeField] TMP_Text waitingText;

        [Header("Results")]
        [SerializeField] GameObject resultsPanel;
        [SerializeField] TMP_Text resultsText;
        [SerializeField] Button nextRoundButton;
        [SerializeField] Button quitButton;
        [Tooltip("Scene to load on Quit - must be added to Build Settings.")]
        [SerializeField] string mainMenuSceneName = "MainMenu";

        [Header("Per-player status overlays (index 0..3 = player 1..4)")]
        [SerializeField] TMP_Text[] statusTexts = new TMP_Text[4];

        Action<int> _onCountChanged;
        Action _onConfirm;
        int _currentCount;

        void Awake()
        {
            Instance = this;
            if (setupPanel != null) setupPanel.SetActive(false);
            if (resultsPanel != null) resultsPanel.SetActive(false);
            if (quitButton != null) quitButton.onClick.AddListener(QuitToMainMenu);
        }

        void QuitToMainMenu()
        {
            Time.timeScale = 1f;

            // MainMenu has its own looping music - without this, whatever this
            // scene's music/SFX were doing keeps playing right alongside it.
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                source.Stop();

            SceneManager.LoadScene(mainMenuSceneName);
        }

        public void ShowPlayerCountSetup(int initialCount, Action<int> onCountChanged, Action onConfirm)
        {
            _currentCount = initialCount;
            _onCountChanged = onCountChanged;
            _onConfirm = onConfirm;

            if (setupPanel != null) setupPanel.SetActive(true);
            BlockingOverlay.Show();
            if (waitingText != null) waitingText.text = string.Empty;
            UpdateCountDisplay();

            if (increaseButton != null)
            {
                increaseButton.onClick.RemoveAllListeners();
                increaseButton.onClick.AddListener(() => ChangeCount(1));
            }

            if (decreaseButton != null)
            {
                decreaseButton.onClick.RemoveAllListeners();
                decreaseButton.onClick.AddListener(() => ChangeCount(-1));
            }

            if (startButton != null)
            {
                startButton.onClick.RemoveAllListeners();
                startButton.onClick.AddListener(() => _onConfirm?.Invoke());
            }

            // Needs an initial selection or a gamepad/phone can't act until a mouse click sets one.
            var focusTarget = increaseButton != null ? increaseButton.gameObject : startButton?.gameObject;
            if (focusTarget != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(focusTarget);
        }

        void ChangeCount(int delta)
        {
            _currentCount = Mathf.Clamp(_currentCount + delta, 1, 4);
            _onCountChanged?.Invoke(_currentCount);
            UpdateCountDisplay();
        }

        void UpdateCountDisplay()
        {
            if (playerCountText != null) playerCountText.text = $"Players: {_currentCount}";
        }

        public void ShowWaitingForPlayers(int phonesConnected, int otherConnected, int needed)
        {
            SetWaitingCount(phonesConnected, otherConnected, needed);
        }

        // Phones and other controllers shown separately - a phone's own
        // virtual Xbox controller briefly appears as "other" before the
        // phone itself is recognized, which is why the manager settles
        // before auto-starting.
        public void SetWaitingCount(int phonesConnected, int otherConnected, int needed)
        {
            int total = phonesConnected + otherConnected;
            if (waitingText != null)
                waitingText.text = $"Phones: {phonesConnected}   Other controllers: {otherConnected}   Total: {total}/{needed}\nStarting once your phone(s) are recognized (not just their controller) and the count holds steady...";
        }

        public void HideSetupUI()
        {
            if (setupPanel != null) setupPanel.SetActive(false);
            BlockingOverlay.Hide();
        }

        public void ShowResults(string message, Action onNextRound)
        {
            if (resultsPanel != null) resultsPanel.SetActive(true);
            BlockingOverlay.Show();
            if (resultsText != null) resultsText.text = message;

            if (nextRoundButton != null)
            {
                nextRoundButton.onClick.RemoveAllListeners();
                nextRoundButton.onClick.AddListener(() => onNextRound?.Invoke());
            }

            // Needs an initial selection or a gamepad/phone can't act until a mouse click sets one.
            var focusTarget = nextRoundButton != null ? nextRoundButton.gameObject : quitButton?.gameObject;
            if (focusTarget != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(focusTarget);
        }

        public void HideResults()
        {
            if (resultsPanel != null) resultsPanel.SetActive(false);
            BlockingOverlay.Hide();
            if (nextRoundButton != null) nextRoundButton.onClick.RemoveAllListeners();
        }

        /// Shows "Alive" for each active slot and hides the rest - call once
        /// per round start/restart so unconnected P3/P4 don't show stale text.
        public void InitializeStatuses(int activePlayerCount)
        {
            if (statusTexts == null) return;
            for (int i = 0; i < statusTexts.Length; i++)
            {
                if (statusTexts[i] == null) continue;
                bool active = i < activePlayerCount;
                statusTexts[i].gameObject.SetActive(active);
                if (active) statusTexts[i].text = "Alive";
            }
        }

        public void ShowEliminated(int playerIndex) => SetStatus(playerIndex, "ELIMINATED");

        public void ShowNfcWaiting(int playerIndex) =>
            SetStatus(playerIndex, "NFC tap registered - drive into another car to merge!");

        public void ClearMergeArmed(int playerIndex) => SetStatus(playerIndex, "Alive");

        public void ShowFusionStatus(int primaryIndex, int secondaryIndex, float seconds)
        {
            SetStatus(primaryIndex, $"FUSED w/ P{secondaryIndex + 1} - invincible {seconds:F0}s");
            SetStatus(secondaryIndex, $"FUSED w/ P{primaryIndex + 1} - riding along");
        }

        public void HideFusionStatus(int primaryIndex, int secondaryIndex)
        {
            SetStatus(primaryIndex, "Alive");
            SetStatus(secondaryIndex, "Alive");
        }

        void SetStatus(int playerIndex, string text)
        {
            if (statusTexts == null || playerIndex < 0 || playerIndex >= statusTexts.Length) return;
            if (statusTexts[playerIndex] != null) statusTexts[playerIndex].text = text;
        }
    }
}
