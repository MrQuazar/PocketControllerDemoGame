using UnityEngine;

[RequireComponent(typeof(Collider))]
public class GoalTrigger : MonoBehaviour
{
    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        // No-op outside Jumpscare Juke - EyeShutter.Instance is null elsewhere.
        if (EyeShutter.Instance != null && EyeShutter.Instance.IsShut) return;

        if (WinScreen.Instance != null)
            WinScreen.Instance.Show();
    }
}