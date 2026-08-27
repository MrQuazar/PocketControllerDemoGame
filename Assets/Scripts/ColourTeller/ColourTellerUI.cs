using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColourTeller
{
    /// UI reference holder - ColourTellerGameManager talks to this instead of
    /// holding its own SerializeField UI refs.
    public class ColourTellerUI : MonoBehaviour
    {
        public static ColourTellerUI Instance { get; private set; }

        [Header("Target")]
        [SerializeField] Image targetSwatch;
        [SerializeField] TMP_Text targetNameText;

        [Header("Round State")]
        [SerializeField] TMP_Text scoreText;
        [SerializeField] TMP_Text timerText;
        [SerializeField] Slider timerBar; // optional - leave unassigned if you don't want a bar
        [SerializeField] TMP_Text resultText;

        [Header("Captured Photo")]
        [SerializeField] Image capturedPreview; // shown after each capture, hidden between rounds

        [Header("Sound")]
        [SerializeField] AudioSource audioSource;
        [Tooltip("Plays the instant a capture request is sent to the phone - before the photo actually uploads - so the player knows their press registered instead of wondering if it worked.")]
        [SerializeField] AudioClip captureAcknowledgedClip;
        [SerializeField] AudioClip correctClip; // also used for a "Close" result
        [SerializeField] AudioClip wrongClip;

        void Awake() => Instance = this;

        public void PlayCaptureAcknowledged()
        {
            if (audioSource != null && captureAcknowledgedClip != null)
                audioSource.PlayOneShot(captureAcknowledgedClip);
        }

        public void PlayResultSound(bool correct)
        {
            if (audioSource == null) return;
            var clip = correct ? correctClip : wrongClip;
            if (clip != null) audioSource.PlayOneShot(clip);
        }

        public void ShowTarget(string displayName, Color colour)
        {
            if (targetSwatch != null) targetSwatch.color = colour;
            if (targetNameText != null) targetNameText.text = displayName;
        }

        public void SetScore(int score)
        {
            if (scoreText != null) scoreText.text = $"Score: {score}";
        }

        public void SetTimer(float remainingSeconds, float totalSeconds)
        {
            if (timerText != null) timerText.text = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds)).ToString();
            if (timerBar != null) timerBar.value = totalSeconds > 0f ? Mathf.Clamp01(remainingSeconds / totalSeconds) : 0f;
        }

        public void SetResult(string message)
        {
            if (resultText != null) resultText.text = message;
        }

        public void ShowCapturedPhoto(Texture2D texture)
        {
            if (capturedPreview == null) return;

            if (texture == null)
            {
                capturedPreview.gameObject.SetActive(false);
                return;
            }

            capturedPreview.gameObject.SetActive(true);
            capturedPreview.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }

        public void HideCapturedPhoto()
        {
            if (capturedPreview != null) capturedPreview.gameObject.SetActive(false);
        }
    }
}
