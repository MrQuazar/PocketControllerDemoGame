using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class Ghost : MonoBehaviour
{
    enum State { Patrolling, Staring, Cooldown }

    [Header("Patrol")]
    [SerializeField] bool useRandomPatrolPoints = true;
    [SerializeField] Vector3 patrolPointA;
    [SerializeField] Vector3 patrolPointB;
    [NonSerialized] public RoomSpawner roomSpawner;
    [SerializeField] float patrolSpeed = 2f;
    [SerializeField] float waypointTolerance = 0.2f;

    [Header("Vision")]
    [SerializeField] Transform player;
    [SerializeField] float viewDistance = 12f;
    [SerializeField] float viewAngle = 60f; 
    [SerializeField] float eyeHeight = 1.6f;
    [SerializeField] LayerMask obstructionMask;
    [SerializeField] float playerViewAngle = 100f;

    [Header("Stare")]
    [SerializeField] float stareDuration = 4f;
    [SerializeField] float cooldownDuration = 2f;
    [SerializeField] float killDelay = 3f;
    [SerializeField] float lookRotationSpeed = 8f;

    [Header("Head")]
    [SerializeField] Transform headTransform;   // vision cone follows this, not the body
    [SerializeField] Animator headAnimator;

    [Header("Feedback")]
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip spotSound;

    [Header("Player Lock & Zoom")]
    [SerializeField] float playerFaceRotationSpeed = 10f;
    [SerializeField] float zoomFov = 40f;
    [SerializeField] float zoomSpeed = 8f;

    public UnityEvent onPlayerCaught;

    State _state = State.Patrolling;
    Vector3 _currentTarget;
    float _stateTimer;
    float _openEyeTimer;
    FirstPersonController _playerController;
    Camera _playerCamera;
    float _defaultFov;

    void Awake()
    {
        if (player == null)
        {
            var found = GameObject.FindGameObjectWithTag("Player");
            if (found != null)
            {
                player = found.transform;
                _playerController = player.GetComponent<FirstPersonController>();
                _playerCamera = player.GetComponentInChildren<Camera>();
                if (_playerCamera != null) _defaultFov = _playerCamera.fieldOfView;
            }
            else
            {
                Debug.LogWarning("Ghost: no GameObject tagged 'Player' found - vision/kill checks will no-op until one is assigned.");
            }
        }
        if (useRandomPatrolPoints && roomSpawner != null)
        {
            patrolPointA = RandomPointInRoom();
            patrolPointB = RandomPointInRoom();
        }

        _currentTarget = patrolPointA;
    }

    void Start()
    {
        if (WinScreen.Instance != null)
            WinScreen.Instance.OnShown += FreezeForWin;
    }

    void OnDestroy()
    {
        if (WinScreen.Instance != null)
            WinScreen.Instance.OnShown -= FreezeForWin;
    }

    public void InitializeForRoom(RoomSpawner spawner)
    {
        roomSpawner = spawner;
        if (!useRandomPatrolPoints) return;

        patrolPointA = RandomPointInRoom();
        patrolPointB = RandomPointInRoom();
        _currentTarget = patrolPointA;
    }

    // Stops this ghost after a win so it can't keep chasing/killing the player.
    public void FreezeForWin()
    {
        enabled = false;
        if (headAnimator != null) headAnimator.enabled = false;
        if (GhostGameUI.Instance != null)
        {
            GhostGameUI.Instance.JumpscareImage.enabled = false;
            if (GhostGameUI.Instance.CountdownText != null) GhostGameUI.Instance.CountdownText.enabled = false;
        }
    }

    Vector3 RandomPointInRoom()
    {
        Vector2 a = roomSpawner.CornerA;
        Vector2 b = roomSpawner.CornerB;
        float x = UnityEngine.Random.Range(Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x));
        float z = UnityEngine.Random.Range(Mathf.Min(a.y, b.y), Mathf.Max(a.y, b.y));
        return new Vector3(x, transform.position.y, z);
    }

    void Update()
    {
        switch (_state)
        {
            case State.Patrolling: TickPatrol(); break;
            case State.Staring: TickStare(); break;
            case State.Cooldown: TickCooldown(); break;
        }
    }

    void TickPatrol()
    {
        MoveToward(_currentTarget);

        if (Vector3.Distance(transform.position, _currentTarget) <= waypointTolerance)
            _currentTarget = _currentTarget == patrolPointA ? patrolPointB : patrolPointA;

        if (CanSeePlayer())
            EnterStare();
    }

    void MoveToward(Vector3 target)
    {
        Vector3 next = Vector3.MoveTowards(transform.position, target, patrolSpeed * Time.deltaTime);
        transform.position = next;

        Vector3 flatDir = target - transform.position;
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatDir), lookRotationSpeed * Time.deltaTime);
    }
    void EnterStare()
    {
        _state = State.Staring;
        _stateTimer = 0f;
        _openEyeTimer = 0f;
        if (_playerController != null)
            _playerController.LookLocked = true;

        if (headAnimator != null)
            headAnimator.enabled = false;

        if (headTransform != null)
            headTransform.localRotation = Quaternion.identity; // recenter after freezing mid-swivel, so LookAtPlayer's body rotation aims the head straight

        if (GhostGameUI.Instance != null)
            GhostGameUI.Instance.JumpscareImage.enabled = true;

        if (audioSource != null && spotSound != null)
            audioSource.PlayOneShot(spotSound);
    }

    void TickStare()
    {
        _stateTimer += Time.deltaTime;

        LookAtPlayer();

        bool eyesShut = EyeShutter.Instance != null && EyeShutter.Instance.IsShut;

        if (GhostGameUI.Instance != null)
            GhostGameUI.Instance.JumpscareImage.enabled = !eyesShut;
        UpdateCountdown(eyesShut);
        if (eyesShut)
        {
            _openEyeTimer = 0f;
        }
        else
        {
            _openEyeTimer += Time.deltaTime;
            if (_openEyeTimer >= killDelay)
            {
                KillPlayer();
                return;
            }
        }

        LookAtPlayer();
        FacePlayerTowardGhost();
        UpdateZoom(zoomFov);

        if (_stateTimer >= stareDuration)
            EnterCooldown();
    }

    void UpdateCountdown(bool eyesShut)
    {
        if (GhostGameUI.Instance == null || GhostGameUI.Instance.CountdownText == null) return;

        var text = GhostGameUI.Instance.CountdownText;

        if (!eyesShut)
        {
            text.enabled = false;
            return;
        }

        float remaining = stareDuration - _stateTimer;
        int displayValue = Mathf.Max(0, Mathf.CeilToInt(remaining) - 1);

        text.enabled = true;
        text.text = displayValue == 0 ? "SAFE" : displayValue.ToString();
    }

    void KillPlayer()
    {
        onPlayerCaught?.Invoke();

        if (GhostGameUI.Instance != null)
        {
            GhostGameUI.Instance.JumpscareImage.enabled = false;
            GhostGameUI.Instance.CountdownText.enabled = false;
        }

        if (player != null)
        {
            Camera cam = player.GetComponentInChildren<Camera>();
            if (cam != null)
                cam.transform.SetParent(null, true); // worldPositionStays = true, so it doesn't jump when detached

            Destroy(player.gameObject);
        }

        if (LoseScreen.Instance != null)
            LoseScreen.Instance.Show();

        EnterCooldown();
    }
    void LookAtPlayer()
    {
        if (player == null) return;

        Vector3 dir = player.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), lookRotationSpeed * Time.deltaTime);
    }

    void EnterCooldown()
    {
        _state = State.Cooldown;
        _stateTimer = 0f;

        if (_playerController != null)
            _playerController.LookLocked = false;

        if (headAnimator != null)
            headAnimator.enabled = true;

        if (GhostGameUI.Instance != null)
        {
            GhostGameUI.Instance.JumpscareImage.enabled = false;
            GhostGameUI.Instance.CountdownText.enabled = false;
        }
    }

    void TickCooldown()
    {
        _stateTimer += Time.deltaTime;
        UpdateZoom(_defaultFov);
        if (_stateTimer >= cooldownDuration)
            _state = State.Patrolling;
    }

    bool CanSeePlayer()
    {
        if (player == null) return false;

        bool eyesShut = EyeShutter.Instance != null && EyeShutter.Instance.IsShut;
        if (eyesShut) return false;

        Transform vision = headTransform != null ? headTransform : transform;

        Vector3 eyeOrigin = vision.position + Vector3.up * eyeHeight;
        Vector3 playerPoint = player.position + Vector3.up * eyeHeight;
        Vector3 toPlayer = playerPoint - eyeOrigin;

        float distance = toPlayer.magnitude;
        if (distance > viewDistance) return false;

        float angle = Vector3.Angle(vision.forward, toPlayer);
        if (angle > viewAngle * 0.5f) return false;

        if (Physics.Raycast(eyeOrigin, toPlayer.normalized, out var hit, distance, obstructionMask))
            return false;

        if (!IsGhostInPlayerView(eyeOrigin, playerPoint)) return false;

        return true;
    }
    bool IsGhostInPlayerView(Vector3 ghostEye, Vector3 playerEye)
    {
        Vector3 toGhost = ghostEye - playerEye;
        float angle = Vector3.Angle(player.forward, toGhost);
        return angle <= playerViewAngle * 0.5f;
    }

    void FacePlayerTowardGhost()
    {
        if (player == null) return;

        Vector3 dir = transform.position - player.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        player.rotation = Quaternion.Slerp(player.rotation, Quaternion.LookRotation(dir), playerFaceRotationSpeed * Time.deltaTime);
    }

    void UpdateZoom(float targetFov)
    {
        if (_playerCamera == null) return;
        _playerCamera.fieldOfView = Mathf.Lerp(_playerCamera.fieldOfView, targetFov, zoomSpeed * Time.deltaTime);
    }

    void OnDrawGizmosSelected()
    {
        Transform vision = headTransform != null ? headTransform : transform;
        Gizmos.color = Color.yellow;
        Vector3 eyeOrigin = vision.position + Vector3.up * eyeHeight;
        Vector3 left = Quaternion.Euler(0, -viewAngle * 0.5f, 0) * vision.forward * viewDistance;
        Vector3 right = Quaternion.Euler(0, viewAngle * 0.5f, 0) * vision.forward * viewDistance;
        Gizmos.DrawLine(eyeOrigin, eyeOrigin + left);
        Gizmos.DrawLine(eyeOrigin, eyeOrigin + right);
    }
}