using UnityEngine;

public class MinimapFollowCamera : MonoBehaviour
{
    [SerializeField] Transform target; // the player cone
    [SerializeField] float height = 6f;
    [SerializeField] float distanceBack = 4f;
    [SerializeField] float followSmoothing = 8f;
    [SerializeField] float rotationSmoothing = 6f;
    [SerializeField] float lookDownAngle = 55f;

    void LateUpdate()
    {
        if (target == null) {
                target = GameObject.FindWithTag("Player")?.transform;
            }

        Vector3 desiredPos = target.position - target.forward * distanceBack + Vector3.up * height;
        transform.position = Vector3.Lerp(transform.position, desiredPos, followSmoothing * Time.deltaTime);

        Quaternion desiredRot = Quaternion.Euler(lookDownAngle, target.eulerAngles.y, 0f);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, rotationSmoothing * Time.deltaTime);
    }
}