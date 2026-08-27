using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlashCards
{
    /// UI reference holder - FlashCardsGameManager talks to this instead of
    /// holding its own SerializeField UI refs.
    public class FlashCardsUI : MonoBehaviour
    {
        public static FlashCardsUI Instance { get; private set; }

        [Header("Card")]
        [SerializeField] TMP_Text numberText;
        [SerializeField] Slider timerBar;

        [Header("Score / Status")]
        [SerializeField] TMP_Text scoreText;
        [SerializeField] TMP_Text promptText; // shown instead of a card when touch mode isn't enabled on the phone yet

        [Header("Result Flash")]
        [Tooltip("A full-screen Image that briefly tints on each round's result. Leave unassigned to skip the effect.")]
        [SerializeField] Image flashOverlay;
        [SerializeField] Color correctFlashColour = new Color(0.2f, 0.8f, 0.2f, 0.5f);
        [SerializeField] Color wrongFlashColour = new Color(0.8f, 0.2f, 0.2f, 0.5f);
        [SerializeField] float flashSeconds = 0.25f;

        [Header("Result Sound")]
        [SerializeField] AudioSource audioSource;
        [SerializeField] AudioClip correctClip;
        [SerializeField] AudioClip wrongClip;

        Coroutine _flashRoutine;

        void Awake() => Instance = this;

        public void ShowNumber(int number)
        {
            if (numberText != null) numberText.text = number.ToString();
        }

        public void SetScore(int score)
        {
            if (scoreText != null) scoreText.text = $"Score: {score}";
        }

        public void SetPrompt(string message)
        {
            if (promptText != null) promptText.text = message;
            if (numberText != null) numberText.gameObject.SetActive(string.IsNullOrEmpty(message));
        }

        public void SetTimer(float remainingSeconds, float totalSeconds)
        {
            if (timerBar != null) timerBar.value = totalSeconds > 0f ? Mathf.Clamp01(remainingSeconds / totalSeconds) : 0f;
        }

        public void FlashResult(bool correct)
        {
            if (audioSource != null)
            {
                var clip = correct ? correctClip : wrongClip;
                if (clip != null) audioSource.PlayOneShot(clip);
            }

            if (flashOverlay == null) return;
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(FlashRoutine(correct ? correctFlashColour : wrongFlashColour));
        }

        IEnumerator FlashRoutine(Color colour)
        {
            flashOverlay.color = colour;
            flashOverlay.gameObject.SetActive(true);
            yield return new WaitForSeconds(flashSeconds);
            flashOverlay.gameObject.SetActive(false);
        }
    }
}
