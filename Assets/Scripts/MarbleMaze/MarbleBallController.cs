using UnityEngine;

namespace MarbleMaze
{
    /// Applies steering input (from joystick or a phone's tilt, via
    /// MarbleTiltInputProvider) as a rolling force on the ball's Rigidbody.
    [RequireComponent(typeof(Rigidbody))]
    public class MarbleBallController : MonoBehaviour
    {
        [Tooltip("Drag in a MarbleTiltInputProvider (joystick + PocketController blend).")]
        public MarbleTiltInputProvider inputProvider;

        [Header("Movement")]
        [Tooltip("Force applied to the ball per unit of input.")]
        public float rollForce = 12f;
        public float maxSpeed = 6f;

        [Tooltip("Steer relative to this transform (e.g. the main camera) instead of world X/Z axes.")]
        public Transform steerRelativeTo;

        Rigidbody _rb;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.interpolation = RigidbodyInterpolation.Interpolate;

            // Guarantees the tag GoalTrigger checks, regardless of Inspector setup.
            if (!gameObject.CompareTag("Player"))
                gameObject.tag = "Player";
        }

        void FixedUpdate()
        {
            if (inputProvider == null) return;

            Vector2 input = inputProvider.GetTiltInput();
            Vector3 dir = new Vector3(input.x, 0f, input.y);

            if (steerRelativeTo != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(steerRelativeTo.forward, Vector3.up).normalized;
                Vector3 right = Vector3.ProjectOnPlane(steerRelativeTo.right, Vector3.up).normalized;
                dir = right * input.x + fwd * input.y;
            }

            if (dir.sqrMagnitude > 1f) dir.Normalize();

            _rb.AddForce(dir * rollForce, ForceMode.Acceleration);

            // Clamp horizontal speed only, so falls/bounces along Y aren't affected.
            Vector3 flatVel = new Vector3(_rb.linearVelocity.x, 0f, _rb.linearVelocity.z);
            if (flatVel.magnitude > maxSpeed)
            {
                Vector3 clamped = flatVel.normalized * maxSpeed;
                _rb.linearVelocity = new Vector3(clamped.x, _rb.linearVelocity.y, clamped.z);
            }
        }
    }
}
