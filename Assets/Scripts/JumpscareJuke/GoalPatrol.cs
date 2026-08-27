using UnityEngine;

public class GoalPatrol : MonoBehaviour
{
    [SerializeField] Transform[] patrolPoints;
    [SerializeField] float moveSpeed = 2f;
    [SerializeField] float waypointTolerance = 0.2f;
    [SerializeField] float rotationSpeed = 8f;

    int _targetIndex;

    void Start()
    {
        if (WinScreen.Instance != null)
            WinScreen.Instance.OnShown += StopForWin;
    }

    void OnDestroy()
    {
        if (WinScreen.Instance != null)
            WinScreen.Instance.OnShown -= StopForWin;
    }

    void StopForWin()
    {
        enabled = false;
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;
    }

    void Update()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;

        Transform target = patrolPoints[_targetIndex];
        transform.position = Vector3.MoveTowards(transform.position, target.position, moveSpeed * Time.deltaTime);

        Vector3 flatDir = target.position - transform.position;
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatDir), rotationSpeed * Time.deltaTime);

        if (Vector3.Distance(transform.position, target.position) <= waypointTolerance)
            _targetIndex = (_targetIndex + 1) % patrolPoints.Length;
    }
}
