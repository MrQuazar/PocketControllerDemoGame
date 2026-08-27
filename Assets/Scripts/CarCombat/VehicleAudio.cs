using UnityEngine;
using UnityEngine.AI;

namespace CarCombat
{
    /// Driving loop + crash sting + merge sting. Same component on
    /// the vehicle and truck prefabs - leave mergeClip unassigned on trucks.
    /// Manages its own two AudioSources; works with either Rigidbody or
    /// NavMeshAgent locomotion.
    public class VehicleAudio : MonoBehaviour
    {
        [Header("Driving")]
        [Tooltip("Looping engine/tire sound - plays while this thing is actually moving, stops when it isn't.")]
        [SerializeField] AudioClip drivingLoopClip;
        [SerializeField] float movingSpeedThreshold = 0.5f;
        [Tooltip("Scales the driving loop's pitch with speed for a bit of engine feel - set min/max equal to disable.")]
        [SerializeField] float minPitch = 0.8f;
        [SerializeField] float maxPitch = 1.4f;
        [Tooltip("Speed (world units/sec) at which pitch reaches maxPitch.")]
        [SerializeField] float speedAtMaxPitch = 20f;
        [Range(0f, 1f)] [SerializeField] float drivingVolume = 1f;

        [Header("One-shots")]
        [Tooltip("Leave unassigned for a vehicle type that never merges (e.g. the truck prefab).")]
        [SerializeField] AudioClip mergeClip;
        [SerializeField] AudioClip crashClip;
        [Tooltip("Minimum impact speed for the crash sound to play - filters a light graze from sounding like a full collision.")]
        [SerializeField] float minCrashImpactSpeed = 2f;
        [Range(0f, 1f)] [SerializeField] float sfxVolume = 1f;

        AudioSource _drivingSource;
        AudioSource _sfxSource;

        Rigidbody _rb;
        NavMeshAgent _agent;
        VehicleController _vehicle;
        bool _wasInvincible;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _agent = GetComponent<NavMeshAgent>();
            _vehicle = GetComponent<VehicleController>();

            _drivingSource = gameObject.AddComponent<AudioSource>();
            _drivingSource.clip = drivingLoopClip;
            _drivingSource.loop = true;
            _drivingSource.playOnAwake = false;
            _drivingSource.volume = drivingVolume;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.volume = sfxVolume;
        }

        void Update()
        {
            UpdateDrivingLoop();
            if (mergeClip != null) CheckForMerge();
        }

        void UpdateDrivingLoop()
        {
            if (drivingLoopClip == null) return;

            float speed = CurrentSpeed();
            bool moving = speed > movingSpeedThreshold;

            if (moving && !_drivingSource.isPlaying) _drivingSource.Play();
            else if (!moving && _drivingSource.isPlaying) _drivingSource.Stop();

            if (moving)
            {
                float t = Mathf.Clamp01(speed / speedAtMaxPitch);
                _drivingSource.pitch = Mathf.Lerp(minPitch, maxPitch, t);
            }
        }

        float CurrentSpeed()
        {
            if (_rb != null) return _rb.linearVelocity.magnitude;
            if (_agent != null) return _agent.velocity.magnitude;
            return 0f;
        }

        // Polls for the invincible edge rather than needing an explicit
        // event from VehicleController. _vehicle is null on trucks.
        void CheckForMerge()
        {
            if (_vehicle == null) return;

            bool nowInvincible = _vehicle.IsInvincible;
            if (nowInvincible && !_wasInvincible)
                PlayOneShot(mergeClip);

            _wasInvincible = nowInvincible;
        }

        // Fires on both sides of a hit as long as either has a Rigidbody -
        // covers vehicle-vehicle and vehicle-truck crashes alike.
        void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.magnitude < minCrashImpactSpeed) return;
            PlayOneShot(crashClip);
        }

        void PlayOneShot(AudioClip clip)
        {
            if (clip != null) _sfxSource.PlayOneShot(clip);
        }
    }
}
