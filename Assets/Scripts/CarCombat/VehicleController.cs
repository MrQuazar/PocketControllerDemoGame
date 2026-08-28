using System;
using PocketController;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CarCombat
{
    /// Arcade Rigidbody car - phone tilt/touch, gamepad, or keyboard, whichever
    /// CarCombatGameManager assigned. During an NFC fusion, the primary's
    /// throttleSource is redirected to the secondary's, splitting control.
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleController : MonoBehaviour
    {
        [Header("Driving")]
        [Tooltip("Forward acceleration force, in Rigidbody ForceMode.Acceleration units (independent of mass).")]
        public float enginePower = 18f;
        public float maxForwardSpeed = 20f;
        public float maxReverseSpeed = 9f;
        public float reversePower = 9f;
        public float brakeDeceleration = 25f;
        public float turnRateDegreesPerSecond = 110f;

        [Header("Steering (tilt, raw gravity m/s^2) - phone only")]
        [Tooltip("Below this, tilt on the steering axis is ignored - filters the small non-zero reading you get with the phone held flat.")]
        public float steerDeadzone = 1f;
        [Tooltip("At or above this, steering is full lock.")]
        public float steerFullLock = 6f;

        [Header("Reverse")]
        [Tooltip("How long the brake input must be held before it turns into reverse.")]
        public float reverseHoldSeconds = 0.6f;

        [Header("Zones (the two child trigger colliders)")]
        [SerializeField] VehicleCollisionZone frontZone;
        [SerializeField] VehicleCollisionZone rearZone;

        [Header("Hidden while a fusion secondary")]
        [SerializeField] Renderer[] visualRenderers;
        [SerializeField] Collider bodyCollider;

        [Header("Fusion Visual")]
        [SerializeField] Material fusedMaterial;

        Material[] _originalMaterials;

        public int PlayerIndex { get; private set; }
        public bool IsAlive { get; private set; } = true;
        public bool IsInvincible { get; private set; }
        public bool IsFusedAsSecondary { get; private set; }
        public float SpeedMultiplier { get; private set; } = 1f;

        /// A fused secondary has no physical body - targeting/cameras should look at the primary instead.
        public Transform EffectiveViewTarget => _fusedPrimary != null ? _fusedPrimary.transform : transform;
        public bool IsTouchingAnotherVehicle => _touchingVehicle != null && _touchingVehicle.IsAlive;

        public event Action<VehicleController> OnDied;

        Rigidbody _rb;
        VehicleInputSource _ownSource;
        VehicleInputSource _steerSource;
        VehicleInputSource _throttleSource;
        VehicleController _touchingVehicle;
        VehicleController _fusedPrimary;
        float _brakeHeldTime;
        bool _nfcArmed;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            if (frontZone != null) frontZone.Zone = VehicleZone.Front;
            if (rearZone != null) rearZone.Zone = VehicleZone.Rear;

            if (visualRenderers != null)
            {
                _originalMaterials = new Material[visualRenderers.Length];
                for (int i = 0; i < visualRenderers.Length; i++)
                    _originalMaterials[i] = visualRenderers[i] != null ? visualRenderers[i].sharedMaterial : null;
            }
        }

        void OnEnable()
        {
            if (PocketControllerSensors.Instance != null)
                PocketControllerSensors.Instance.OnNfcTagDetected += HandleNfcTagDetected;
            else
                Debug.LogWarning("[CarCombat] Vehicle could not subscribe to OnNfcTagDetected - PocketControllerSensors.Instance is null at OnEnable time");
        }

        void OnDisable()
        {
            if (PocketControllerSensors.Instance != null)
                PocketControllerSensors.Instance.OnNfcTagDetected -= HandleNfcTagDetected;
        }

        /// Called on round start/restart to reuse the same instance fresh.
        public void Initialize(int playerIndex, VehicleInputSource source)
        {
            PlayerIndex = playerIndex;
            _ownSource = source;
            _steerSource = source;
            _throttleSource = source;
            _touchingVehicle = null;
            _fusedPrimary = null;
            _brakeHeldTime = 0f;
            _nfcArmed = false;

            IsAlive = true;
            IsInvincible = false;
            IsFusedAsSecondary = false;
            SpeedMultiplier = 1f;

            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            SetHidden(false);
        }

        enum DriveMode { Coast, Accelerate, Brake, Reverse }
        enum ThrottleInput { None, Accelerate, BrakeOrReverse }

        void FixedUpdate()
        {
            if (!IsAlive || IsFusedAsSecondary) return;

            var mode = ApplyThrottle();
            if (mode == DriveMode.Accelerate || mode == DriveMode.Reverse)
            {
                float steer = ReadSteer();
                transform.Rotate(Vector3.up, steer * turnRateDegreesPerSecond * Time.fixedDeltaTime);
            }
        }

        float ReadSteer()
        {
            switch (_steerSource.Type)
            {
                case InputSourceType.Phone:
                    var phone = _steerSource.Phone;
                    if (phone == null || !phone.HasSensor(PocketSensorId.Gravity)) return 0f;

                    float x = phone.Gravity.x;
                    float magnitude = Mathf.Abs(x);
                    if (magnitude < steerDeadzone) return 0f;

                    float t = Mathf.InverseLerp(steerDeadzone, steerFullLock, magnitude);
                    return Mathf.Sign(x) * Mathf.Clamp01(t);

                case InputSourceType.Gamepad:
                    var pad = _steerSource.Gamepad;
                    if (pad == null) return 0f;

                    float stickX = pad.leftStick.ReadValue().x;
                    if (Mathf.Abs(stickX) > 0.15f) return Mathf.Clamp(stickX, -1f, 1f);

                    float dpadX = 0f;
                    if (pad.dpad.right.isPressed) dpadX += 1f;
                    if (pad.dpad.left.isPressed) dpadX -= 1f;
                    return dpadX;

                case InputSourceType.Keyboard:
                    var kb = Keyboard.current;
                    if (kb == null) return 0f;

                    float k = 0f;
                    if (kb.dKey.isPressed) k += 1f;
                    if (kb.aKey.isPressed) k -= 1f;
                    return k;

                default:
                    return 0f;
            }
        }

        ThrottleInput ReadThrottleInput()
        {
            switch (_throttleSource.Type)
            {
                case InputSourceType.Phone:
                    var phone = _throttleSource.Phone;
                    bool touchActive = phone != null && phone.HasSensor(PocketSensorId.Touchscreen);
                    int fingers = touchActive ? phone.TouchPoints.Count : 0;
                    if (fingers <= 0) return ThrottleInput.None;
                    return fingers == 1 ? ThrottleInput.Accelerate : ThrottleInput.BrakeOrReverse;

                case InputSourceType.Gamepad:
                    var pad = _throttleSource.Gamepad;
                    if (pad == null) return ThrottleInput.None;
                    if (pad.leftTrigger.isPressed) return ThrottleInput.BrakeOrReverse;
                    if (pad.rightTrigger.isPressed) return ThrottleInput.Accelerate;
                    return ThrottleInput.None;

                case InputSourceType.Keyboard:
                    var kb = Keyboard.current;
                    if (kb == null) return ThrottleInput.None;
                    if (kb.sKey.isPressed) return ThrottleInput.BrakeOrReverse;
                    if (kb.wKey.isPressed) return ThrottleInput.Accelerate;
                    return ThrottleInput.None;

                default:
                    return ThrottleInput.None;
            }
        }

        DriveMode ApplyThrottle()
        {
            var input = ReadThrottleInput();
            float forwardSpeed = Vector3.Dot(_rb.linearVelocity, transform.forward);

            if (input == ThrottleInput.None)
            {
                _brakeHeldTime = 0f;
                return DriveMode.Coast;
            }

            if (input == ThrottleInput.Accelerate)
            {
                _brakeHeldTime = 0f;
                if (forwardSpeed < maxForwardSpeed * SpeedMultiplier)
                    _rb.AddForce(transform.forward * (enginePower * SpeedMultiplier), ForceMode.Acceleration);
                return DriveMode.Accelerate;
            }

            _brakeHeldTime += Time.fixedDeltaTime;

            if (_brakeHeldTime > reverseHoldSeconds)
            {
                if (forwardSpeed > -maxReverseSpeed)
                    _rb.AddForce(-transform.forward * reversePower, ForceMode.Acceleration);
                return DriveMode.Reverse;
            }

            if (Mathf.Abs(forwardSpeed) > 0.05f)
                _rb.AddForce(-transform.forward * (Mathf.Sign(forwardSpeed) * brakeDeceleration), ForceMode.Acceleration);

            return DriveMode.Brake;
        }

        void OnCollisionEnter(Collision collision)
        {
            var other = collision.collider.GetComponentInParent<VehicleController>();
            if (other == null || other == this) return;

            Debug.Log($"[CarCombat] P{PlayerIndex + 1} OnCollisionEnter with P{other.PlayerIndex + 1}");
            _touchingVehicle = other;
            TryConsumePairedMerge(other);
        }

        void OnCollisionExit(Collision collision)
        {
            var other = collision.collider.GetComponentInParent<VehicleController>();
            if (other == _touchingVehicle) _touchingVehicle = null;
        }

        // Tag content is irrelevant - just means "my phone was tapped". Only
        // one phone reliably detects a tap per physical contact, so a merge
        // needs just ONE tap, arming this vehicle to merge on its next
        // contact with anyone - no time limit, consumed on actual merge.
        void HandleNfcTagDetected(PocketPlayerSensors player, byte[] tagId)
        {
            if (_ownSource.Type != InputSourceType.Phone || player != _ownSource.Phone) return;

            if (!IsAlive || IsFusedAsSecondary || IsInvincible)
            {
                Debug.Log($"[CarCombat] P{PlayerIndex + 1} NFC tap ignored (alive={IsAlive} fusedSecondary={IsFusedAsSecondary} invincible={IsInvincible})");
                return;
            }

            Debug.Log($"[CarCombat] P{PlayerIndex + 1} NFC tap detected for its own phone (session {player.SessionId})");
            _nfcArmed = true;

            if (_touchingVehicle != null)
            {
                TryConsumePairedMerge(_touchingVehicle);
            }
            else
            {
                CarCombatUI.Instance?.ShowNfcWaiting(PlayerIndex);
            }
        }

        // Returns whether a merge happened, so HandleZoneContact's ramming
        // damage on the same contact can be skipped - Unity gives no
        // ordering guarantee between a Collision and a Trigger callback for
        // the same event, so without this a car could still die from the
        // ram in the same frame its merge should have saved it.
        bool TryConsumePairedMerge(VehicleController other)
        {
            if (other == null || other == this) return false;

            Debug.Log($"[CarCombat] TryConsumePairedMerge: P{PlayerIndex + 1}(alive={IsAlive} invincible={IsInvincible} fusedSecondary={IsFusedAsSecondary} armed={_nfcArmed}) " +
                $"<-> P{other.PlayerIndex + 1}(alive={other.IsAlive} invincible={other.IsInvincible} fusedSecondary={other.IsFusedAsSecondary} armed={other._nfcArmed})");

            if (!IsAlive || !other.IsAlive) return false;
            if (IsInvincible || other.IsInvincible) return false;
            if (IsFusedAsSecondary || other.IsFusedAsSecondary) return false;

            // requireNfcToMerge off is a playtest toggle - any qualifying
            // crash merges immediately, no phones needed.
            bool nfcRequired = CarCombatGameManager.Instance == null || CarCombatGameManager.Instance.requireNfcToMerge;
            if (nfcRequired)
            {
                if (_ownSource.Type != InputSourceType.Phone || other._ownSource.Type != InputSourceType.Phone)
                {
                    Debug.Log($"[CarCombat] Merge rejected: not both phone-sourced (mine={_ownSource.Type} other={other._ownSource.Type})");
                    return false;
                }
                if (!_nfcArmed && !other._nfcArmed)
                {
                    Debug.Log("[CarCombat] Merge rejected: neither vehicle has an armed NFC tap");
                    return false;
                }

                // Consumed so this same contact doesn't immediately merge again next frame.
                _nfcArmed = false;
                other._nfcArmed = false;
                CarCombatUI.Instance?.ClearMergeArmed(PlayerIndex);
                CarCombatUI.Instance?.ClearMergeArmed(other.PlayerIndex);
            }

            CarCombatGameManager.Instance?.TryFuse(this, other);
            return true;
        }

        /// Front destroys trucks / kills a rear it touches; rear touched by anything is lethal.
        public void HandleZoneContact(VehicleZone zone, Collider other)
        {
            if (!IsAlive) return;

            var otherVehicle = other.GetComponentInParent<VehicleController>();
            if (otherVehicle != null && TryConsumePairedMerge(otherVehicle)) return; // merged - not also a kill

            if (zone == VehicleZone.Front)
            {
                var truck = other.GetComponentInParent<EnemyTruckAI>();
                if (truck != null)
                {
                    truck.DestroyTruck();
                    return;
                }

                var otherZone = other.GetComponent<VehicleCollisionZone>();
                if (otherZone != null && otherZone.Zone == VehicleZone.Rear)
                    otherZone.Owner?.Kill();

                return;
            }

            bool lethal = other.GetComponentInParent<EnemyTruckAI>() != null || otherVehicle != null;
            if (lethal) Kill();
        }

        /// Centralized so invincibility/fusion-secondary immunity is enforced
        /// no matter which contact path triggered it.
        public void Kill()
        {
            if (!IsAlive || IsInvincible || IsFusedAsSecondary) return;
            IsAlive = false;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            OnDied?.Invoke(this);
        }

        public void BecomeFusionPrimary(VehicleController secondary, float speedMultiplier)
        {
            _throttleSource = secondary._ownSource;
            IsInvincible = true;
            SpeedMultiplier = speedMultiplier;
            ApplyFusedMaterial(true);
        }

        public void EndFusionPrimary()
        {
            _throttleSource = _ownSource;
            IsInvincible = false;
            SpeedMultiplier = 1f;
            ApplyFusedMaterial(false);
        }

        void ApplyFusedMaterial(bool fused)
        {
            if (visualRenderers == null || fusedMaterial == null) return;

            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] == null) continue;
                visualRenderers[i].sharedMaterial = fused ? fusedMaterial : _originalMaterials[i];
            }
        }

        public void BecomeFusionSecondary(VehicleController primary)
        {
            IsFusedAsSecondary = true;
            _fusedPrimary = primary;
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            SetHidden(true);
        }

        public void EndFusionSecondary(Vector3 position, Quaternion rotation)
        {
            IsFusedAsSecondary = false;
            _fusedPrimary = null;
            transform.SetPositionAndRotation(position, rotation);
            SetHidden(false);
        }

        void SetHidden(bool hidden)
        {
            if (visualRenderers != null)
                foreach (var r in visualRenderers)
                    if (r != null) r.enabled = !hidden;

            if (bodyCollider != null) bodyCollider.enabled = !hidden;
            if (frontZone != null) frontZone.GetComponent<Collider>().enabled = !hidden;
            if (rearZone != null) rearZone.GetComponent<Collider>().enabled = !hidden;

            _rb.isKinematic = hidden;
        }
    }
}
