using UnityEngine;

namespace MarbleMaze
{
    /// Smoothly follows and looks at a target (the marble), keeping a fixed offset.
    /// Attach to the Main Camera and assign the ball's transform as target.
    public class MarbleCameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 6f, -6f);
        [Tooltip("Higher = camera position catches up to the target faster.")]
        public float followSpeed = 8f;
        [Tooltip("Higher = camera rotates to look at the target faster.")]
        public float lookSpeed = 8f;

        void LateUpdate()
        {
            if (target == null) {
                target = GameObject.FindWithTag("Player")?.transform;
            }

            Vector3 desiredPos = target.position + offset;
            transform.position = Vector3.Lerp(transform.position, desiredPos, followSpeed * Time.deltaTime);

            Quaternion desiredRot = Quaternion.LookRotation(target.position - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, lookSpeed * Time.deltaTime);
        }
    }
}
