using System.Collections;
using PocketController;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace FlashCards
{
    /// Reflex minigame: shows a number 1..maxFingers, match it before the
    /// deadline. Correct speeds up the pace toward minInterval; wrong costs a
    /// life. Answered via phone touch count, held gamepad buttons, or a
    /// keyboard digit key.
    public class FlashCardsGameManager : MonoBehaviour
    {
        [Header("Numbers")]
        [Tooltip("Highest finger count the game will ever ask for.")]
        [Range(1, 10)] public int maxFingers = 5;

        [Header("Pace")]
        [Tooltip("How long the very first card gets before the game starts speeding up.")]
        public float startInterval = 2f;
        [Tooltip("The fastest the game ever gets - pace holds here once reached, it doesn't keep accelerating past this.")]
        public float minInterval = 0.3f;
        [Tooltip("Score at which the pace bottoms out at minInterval. Between 0 and this, interval eases from startInterval down to minInterval.")]
        public int scoreAtMinInterval = 20;
        [Tooltip("Brief pause after each round (correct or wrong) so the result is visible before the next card appears.")]
        public float resultPauseSeconds = 0.4f;

        [Header("Game Over")]
        [Tooltip("Consecutive wrong answers (missed deadline or a wrong hold) before the game ends.")]
        [Range(1, 10)] public int wrongStreakForGameOver = 3;

        [Header("Events")]
        public UnityEvent onCorrect;
        /// Fires once on the consecutive-wrong-streak game over, not per wrong round.
        public UnityEvent onLose;

        int _score;
        int _target;
        float _timeRemaining;
        bool _roundActive;
        int _consecutiveWrong;
        bool _gameOver;

        void Start()
        {
            FlashCardsUI.Instance?.SetScore(_score);

            // Blocks the round timer until the player confirms Touch mode is
            // enabled, so the first card can't already be lost before they're set up.
            var gate = new GameObject("RoundStartGate").AddComponent<RoundStartGate>();
            gate.message = "Open advanced options on your phone and enable Touch mode.\nPress Start when you're ready.";
            gate.OnStart += () => StartCoroutine(RoundLoop());
        }

        IEnumerator RoundLoop()
        {
            while (!_gameOver)
            {
                StartRound();
                while (_roundActive) yield return null;
                yield return new WaitForSeconds(resultPauseSeconds);
            }
        }

        void StartRound()
        {
            _target = Random.Range(1, maxFingers + 1);
            _timeRemaining = CurrentInterval();
            _roundActive = true;

            FlashCardsUI.Instance?.ShowNumber(_target);
        }

        void Update()
        {
            if (!_roundActive) return;

            float total = CurrentInterval();
            FlashCardsUI.Instance?.SetTimer(_timeRemaining, total);

            if (IsCurrentInputMatchingTarget())
            {
                Resolve(true);
                return;
            }

            _timeRemaining -= Time.deltaTime;
            if (_timeRemaining <= 0f)
                Resolve(false);
        }

        // Debounce so a press ramping through 1,2,3... doesn't briefly match
        // a lower target. Kept short since it eats into reaction time.
        const float InputConfirmSeconds = 0.05f;
        int _lastRawCount = -1;
        float _rawCountStableTime;

        bool IsCurrentInputMatchingTarget()
        {
            // Checked independently, not gated behind gamepad presence - a
            // connected-but-idle gamepad used to block keyboard entirely.
            if (IsDigitKeyHeld(_target)) return true;

            int rawCount = CurrentRawInputCount();
            if (rawCount != _lastRawCount)
            {
                _lastRawCount = rawCount;
                _rawCountStableTime = 0f;
                return false;
            }
            _rawCountStableTime += Time.deltaTime;

            return rawCount >= 0 && rawCount == _target && _rawCountStableTime >= InputConfirmSeconds;
        }

        // -1 means no touch/gamepad input source is currently available.
        int CurrentRawInputCount()
        {
            var touchPhone = FindActiveTouchPhone();
            if (touchPhone != null) return touchPhone.TouchPoints.Count;

            var pad = Gamepad.current;
            if (pad != null) return CountHeldGamepadButtons(pad);

            return -1;
        }

        // Scans fresh each check, not cached to "first phone that joined" -
        // whoever has their touch pad on now should drive input.
        static PocketPlayerSensors FindActiveTouchPhone()
        {
            if (PocketControllerSensors.Instance == null) return null;

            foreach (var player in PocketControllerSensors.Instance.Players.Values)
                if (player.HasSensor(PocketSensorId.Touchscreen)) return player;

            return null;
        }

        static int CountHeldGamepadButtons(Gamepad pad)
        {
            int count = 0;
            if (pad.buttonSouth.isPressed) count++;
            if (pad.buttonNorth.isPressed) count++;
            if (pad.buttonEast.isPressed) count++;
            if (pad.buttonWest.isPressed) count++;
            if (pad.leftShoulder.isPressed) count++;
            if (pad.rightShoulder.isPressed) count++;
            if (pad.leftTrigger.isPressed) count++;
            if (pad.rightTrigger.isPressed) count++;
            if (pad.dpad.up.isPressed) count++;
            if (pad.dpad.down.isPressed) count++;
            if (pad.dpad.left.isPressed) count++;
            if (pad.dpad.right.isPressed) count++;
            return count;
        }

        // No chording on keyboard - just hold the matching digit key. Covers 0-9 only.
        static bool IsDigitKeyHeld(int n)
        {
            var kb = Keyboard.current;
            if (kb == null || n < 0 || n > 9) return false;

            KeyControl digit = n switch
            {
                0 => kb.digit0Key, 1 => kb.digit1Key, 2 => kb.digit2Key, 3 => kb.digit3Key, 4 => kb.digit4Key,
                5 => kb.digit5Key, 6 => kb.digit6Key, 7 => kb.digit7Key, 8 => kb.digit8Key, _ => kb.digit9Key
            };
            if (digit.isPressed) return true;

            KeyControl numpad = n switch
            {
                0 => kb.numpad0Key, 1 => kb.numpad1Key, 2 => kb.numpad2Key, 3 => kb.numpad3Key, 4 => kb.numpad4Key,
                5 => kb.numpad5Key, 6 => kb.numpad6Key, 7 => kb.numpad7Key, 8 => kb.numpad8Key, _ => kb.numpad9Key
            };
            return numpad.isPressed;
        }

        void Resolve(bool correct)
        {
            _roundActive = false;

            if (correct)
            {
                _score++;
                _consecutiveWrong = 0;
                onCorrect?.Invoke();
            }
            else
            {
                _score = Mathf.Max(0, _score - 1);
                _consecutiveWrong++;
            }

            FlashCardsUI.Instance?.FlashResult(correct);
            FlashCardsUI.Instance?.SetScore(_score);

            if (!correct && _consecutiveWrong >= wrongStreakForGameOver)
                GameOver();
        }

        void GameOver()
        {
            _gameOver = true;
            onLose?.Invoke();
            LoseScreen.Instance?.Show();
        }

        float CurrentInterval()
        {
            float t = scoreAtMinInterval > 0 ? Mathf.Clamp01((float)_score / scoreAtMinInterval) : 1f;
            return Mathf.Lerp(startInterval, minInterval, t);
        }
    }
}
