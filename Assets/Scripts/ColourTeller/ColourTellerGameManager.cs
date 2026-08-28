using System.Collections;
using PocketController;
using UnityEngine;
using UnityEngine.Events;

namespace ColourTeller
{
    [System.Serializable]
    public struct ColourTellerTarget
    {
        public string displayName;
        public Color colour;
    }

    /// Round loop: shows a target colour, gives the player roundSeconds to
    /// point their phone camera at it and capture, scores via ColourMatcher.
    /// Capture is triggered via ViGEm's virtual Xbox controller (Fire1), not
    /// the sensor/photo protocol.
    public class ColourTellerGameManager : MonoBehaviour
    {
        [Header("Palette")]
        [Tooltip("Colours the game can ask for. Keep hues spread out enough that the matcher's tolerance bands don't overlap between two palette entries.")]
        public ColourTellerTarget[] palette = DefaultPalette();

        [Header("Round Timing")]
        [Tooltip("Seconds the player has to trigger a capture before the round is lost.")]
        public float roundSeconds = 10f;
        [Tooltip("Delay after a round resolves (win, close, or lose) before the next target appears.")]
        public float interRoundDelay = 2f;
        [Tooltip("If a capture is triggered right as time runs out, this is how long the round-trip to the phone and back is allowed to take before the round is abandoned as a loss. The photo itself can take a while over a slow/congested WiFi network, so keep this generous.")]
        public float captureGracePeriodSeconds = 10f;

        [Header("Capture")]
        [Tooltip("Camera facing requested from the phone. 0 = back, 1 = front.")]
        public byte cameraFacing = 0;
        [Tooltip("Input Manager button name that triggers a capture - Unity's default Input Manager maps this to the phone's A button automatically via ViGEm.")]
        public string captureButton = "Fire1";
        [Tooltip("Keyboard fallback for testing in the editor without a phone connected.")]
        public KeyCode captureKeyFallback = KeyCode.Space;

        [Header("Matching")]
        public ColourMatcherSettings matcherSettings = ColourMatcherSettings.Default;

        [Header("Game Over")]
        [Tooltip("Consecutive wrong (None-tier) results before the game ends.")]
        [Range(1, 10)] public int wrongStreakForGameOver = 2;

        [Header("Events")]
        public UnityEvent onCorrect;
        public UnityEvent onClose;
        /// Fires once on the consecutive-wrong-streak game over.
        public UnityEvent onLose;

        int _score;
        float _timeRemaining;
        bool _roundActive;
        bool _captureInFlight;
        bool _capturedThisRound;
        float _captureRequestedAtRealtime;
        int _roundToken; // bumped whenever a round resolves, so a late/stale photo response can't resolve a round twice
        ColourTellerTarget _currentTarget;
        PocketPlayerSensors _phone;
        int _consecutiveWrong;
        bool _gameOver;

        void OnEnable()
        {
            if (PocketControllerSensors.Instance != null)
                PocketControllerSensors.Instance.OnPlayerJoined += HandlePlayerJoined;
        }

        void OnDisable()
        {
            if (PocketControllerSensors.Instance != null)
                PocketControllerSensors.Instance.OnPlayerJoined -= HandlePlayerJoined;
        }

        void Start()
        {
            if (PocketControllerSensors.Instance != null)
                _phone = PocketControllerSensors.Instance.GetFirstPlayer();

            ColourTellerUI.Instance?.SetScore(_score);

            // Blocks the round timer until the player confirms the Camera is
            // enabled, so the first round can't already be lost before they're set up.
            var gate = new GameObject("RoundStartGate").AddComponent<RoundStartGate>();
            gate.message = "Open advanced options on your phone and enable the Camera.\nPress Start when you're ready.";
            gate.OnStart += () => StartCoroutine(RoundLoop());
        }

        void HandlePlayerJoined(PocketPlayerSensors player)
        {
            if (_phone == null) _phone = player;
        }

        void Update()
        {
            if (!_roundActive) return;

            if (!_capturedThisRound && (Input.GetButtonDown(captureButton) || Input.GetKeyDown(captureKeyFallback)))
                TryCapture();

            _timeRemaining -= Time.deltaTime;
            ColourTellerUI.Instance?.SetTimer(_timeRemaining, roundSeconds);

            if (_captureInFlight)
            {
                // Grace period for a last-second capture; also bounds a dropped request.
                if (Time.realtimeSinceStartup - _captureRequestedAtRealtime > captureGracePeriodSeconds)
                {
                    _captureInFlight = false;
                    Resolve(ColourMatchTier.None, "No response from phone - score reset");
                }
                return;
            }

            if (_timeRemaining <= 0f)
                Resolve(ColourMatchTier.None, "Too slow! Score reset");
        }

        IEnumerator RoundLoop()
        {
            while (!_gameOver)
            {
                StartRound();
                while (_roundActive || _captureInFlight) yield return null;
                yield return new WaitForSeconds(interRoundDelay);
            }
        }

        void StartRound()
        {
            _currentTarget = palette[Random.Range(0, palette.Length)];
            _timeRemaining = roundSeconds;
            _roundActive = true;
            _captureInFlight = false;
            _capturedThisRound = false;

            ColourTellerUI.Instance?.ShowTarget(_currentTarget.displayName, _currentTarget.colour);
            ColourTellerUI.Instance?.SetTimer(_timeRemaining, roundSeconds);
            ColourTellerUI.Instance?.SetResult(string.Empty);
            ColourTellerUI.Instance?.HideCapturedPhoto();
        }

        void TryCapture()
        {
            if (_phone == null && PocketControllerSensors.Instance != null)
                _phone = PocketControllerSensors.Instance.GetFirstPlayer();

            if (_phone == null || PocketControllerSensors.Instance == null)
            {
                ColourTellerUI.Instance?.SetResult("No phone connected");
                return;
            }

            // Deliberately NOT gated on _phone.IsStale() - that's the UDP
            // sensor stream, which can lag during a photo upload (a separate
            // TCP channel) on slow WiFi. A dead connection still gets caught
            // by the grace-period timeout or a null texture below.
            if (!_phone.HasCapability(PocketDeviceCapability.Camera))
            {
                ColourTellerUI.Instance?.SetResult("Enable the camera toggle on your phone first");
                return;
            }

            _capturedThisRound = true;
            _captureInFlight = true;
            _captureRequestedAtRealtime = Time.realtimeSinceStartup;
            int tokenAtRequest = _roundToken;

            // Fires on request-sent, not on the (slower) photo response, so the
            // player knows their press registered.
            ColourTellerUI.Instance?.PlayCaptureAcknowledged();
            ColourTellerUI.Instance?.SetResult("Photo captured - waiting for upload...");

            PocketControllerSensors.Instance.RequestPhoto(_phone, texture =>
            {
                if (tokenAtRequest != _roundToken) return; // round already resolved (timeout/grace period) - ignore

                _captureInFlight = false;

                if (texture == null)
                {
                    Resolve(ColourMatchTier.None, "Couldn't get a photo - score reset");
                    return;
                }

                ColourTellerUI.Instance?.ShowCapturedPhoto(texture);

                var tier = ColourMatcher.Evaluate(texture, _currentTarget.colour, matcherSettings);
                Resolve(tier, tier switch
                {
                    ColourMatchTier.Correct => "Correct! +100",
                    ColourMatchTier.Close => "Close! +10",
                    _ => "Not close enough! Score reset"
                });
            }, cameraFacing);
        }

        void Resolve(ColourMatchTier tier, string message)
        {
            _roundActive = false;
            _roundToken++; // invalidates any capture still in flight from this round

            bool wrong = tier == ColourMatchTier.None;

            switch (tier)
            {
                case ColourMatchTier.Correct:
                    _score += 100;
                    _consecutiveWrong = 0;
                    onCorrect?.Invoke();
                    break;
                case ColourMatchTier.Close:
                    _score += 10;
                    _consecutiveWrong = 0;
                    onClose?.Invoke();
                    break;
                case ColourMatchTier.None:
                    _score = 0;
                    _consecutiveWrong++;
                    break;
            }

            ColourTellerUI.Instance?.PlayResultSound(!wrong);
            ColourTellerUI.Instance?.SetResult(message);
            ColourTellerUI.Instance?.SetScore(_score);

            if (wrong && _consecutiveWrong >= wrongStreakForGameOver)
                GameOver();
        }

        void GameOver()
        {
            _gameOver = true;
            onLose?.Invoke();
            LoseScreen.Instance?.Show();
        }

        static ColourTellerTarget[] DefaultPalette() => new[]
        {
            new ColourTellerTarget { displayName = "Red",    colour = new Color(0.85f, 0.10f, 0.10f) },
            new ColourTellerTarget { displayName = "Orange", colour = new Color(1.00f, 0.55f, 0.00f) },
            new ColourTellerTarget { displayName = "Yellow", colour = new Color(0.95f, 0.90f, 0.10f) },
            new ColourTellerTarget { displayName = "Green",  colour = new Color(0.10f, 0.70f, 0.20f) },
            new ColourTellerTarget { displayName = "Blue",   colour = new Color(0.10f, 0.35f, 0.90f) },
            new ColourTellerTarget { displayName = "Purple", colour = new Color(0.55f, 0.15f, 0.75f) },
            new ColourTellerTarget { displayName = "Pink",   colour = new Color(0.95f, 0.40f, 0.70f) },
            new ColourTellerTarget { displayName = "Cyan",   colour = new Color(0.10f, 0.80f, 0.85f) },
        };
    }
}
