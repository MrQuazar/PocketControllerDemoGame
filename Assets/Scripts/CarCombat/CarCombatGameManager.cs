using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PocketController;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace CarCombat
{
    /// Orchestrates the whole game: setup, spawning, fusion, deaths, restarts.
    /// VehicleController/EnemyTruckAI call back into this rather than each other.
    public class CarCombatGameManager : MonoBehaviour
    {
        public static CarCombatGameManager Instance { get; private set; }

        [Header("Prefabs")]
        [SerializeField] VehicleController vehiclePrefab;
        [SerializeField] EnemyTruckAI truckPrefab;

        [Header("Spawning")]
        [Tooltip("Up to 4 - player i spawns at playerSpawnPoints[i % length].")]
        [SerializeField] Transform[] playerSpawnPoints = new Transform[4];
        [SerializeField] Transform arenaCenter;
        [SerializeField] float truckSpawnRadius = 30f;
        [SerializeField] int truckCount = 6;

        [Header("Fusion")]
        [Tooltip("On: both players must tap NFC before a crash fuses them. Off: any qualifying crash fuses immediately - for playtesting without phones.")]
        public bool requireNfcToMerge = true;
        public float fusionDurationSeconds = 10f;
        public float fusionSpeedMultiplier = 1.5f;
        [Tooltip("How far to the primary's side the secondary reappears when the fusion ends.")]
        public float unfuseSideOffset = 3f;
        [Tooltip("Two players pair if their NFC taps land within this many seconds of each other.")]
        public float nfcPairingWindowSeconds = 4f;

        [Header("Round Flow")]
        [Tooltip("Multiplayer only - single-player crash shows LoseScreen (Retry/Quit) instead.")]
        public float multiplayerResultsDelaySeconds = 5f;
        [Tooltip("Wait this long with the input-source count unchanged before auto-starting - gives a just-connected phone time to be recognized as a phone, not just a generic gamepad.")]
        public float autoStartSettleSeconds = 1.5f;

        [Header("Setup Camera")]
        [Tooltip("Rendered behind the pre-game setup UI, disabled once the round starts.")]
        [SerializeField] Camera setupCamera;

        public sealed class PlayerSlot
        {
            public VehicleInputSource Source;
            public VehicleController Vehicle;
            public int Index;
        }

        readonly List<PocketPlayerSensors> _joinedPhones = new();
        readonly List<PlayerSlot> _slots = new();
        readonly List<EnemyTruckAI> _trucks = new();

        // Vehicles that tapped NFC, waiting on a partner's tap within nfcPairingWindowSeconds.
        readonly Dictionary<VehicleController, float> _pendingNfcTaps = new();

        int _selectedPlayerCount = 1;
        bool _roundRunning;

        // Bumped every round start/restart so a fusion timer that outlives a restart can no-op.
        int _roundGeneration;

        void Awake()
        {
            Instance = this;
        }

        void OnEnable()
        {
            if (PocketControllerSensors.Instance == null)
            {
                Debug.LogWarning("[CarCombat] PocketControllerSensors.Instance is null - no PocketControllerSensors component is active in this scene (or hasn't run Awake() yet), so phones will never be recognized as phones. They'll still work as generic gamepads via ViGEm, which is why input might look like 'just a joystick' with no gyro/touch/NFC.");
                return;
            }

            PocketControllerSensors.Instance.OnPlayerJoined += HandlePlayerJoined;

            // PocketControllerSensors is DontDestroyOnLoad - seed from
            // whoever already joined before this manager existed to hear it.
            foreach (var player in PocketControllerSensors.Instance.Players.Values)
                HandlePlayerJoined(player);
        }

        void OnDisable()
        {
            if (PocketControllerSensors.Instance != null)
                PocketControllerSensors.Instance.OnPlayerJoined -= HandlePlayerJoined;
        }

        void HandlePlayerJoined(PocketPlayerSensors player)
        {
            if (!_joinedPhones.Contains(player))
                _joinedPhones.Add(player);
        }

        void Start()
        {
            StartCoroutine(SetupFlow());
        }

        IEnumerator SetupFlow()
        {
            bool confirmed = false;

            CarCombatUI.Instance?.ShowPlayerCountSetup(
                initialCount: _selectedPlayerCount,
                onCountChanged: n => _selectedPlayerCount = n,
                onConfirm: () => confirmed = true);

            while (!confirmed) yield return null;

            CarCombatUI.Instance?.ShowWaitingForPlayers(_joinedPhones.Count, CountNonPhoneSources(), _selectedPlayerCount);

            int lastTotal = -1;
            float settledSinceUnscaled = 0f;

            while (true)
            {
                int total = _joinedPhones.Count + CountNonPhoneSources();
                CarCombatUI.Instance?.SetWaitingCount(_joinedPhones.Count, CountNonPhoneSources(), _selectedPlayerCount);

                if (total != lastTotal)
                {
                    lastTotal = total;
                    settledSinceUnscaled = Time.unscaledTime;
                }

                if (total >= _selectedPlayerCount && Time.unscaledTime - settledSinceUnscaled >= autoStartSettleSeconds)
                    break;

                yield return null;
            }

            CarCombatUI.Instance?.HideSetupUI();
            SpawnRound();
        }

        // Includes phones' own virtual controllers - shown separately from PhonesConnected on purpose.
        int CountNonPhoneSources()
        {
            int keyboard = Keyboard.current != null ? 1 : 0;
            return Gamepad.all.Count + keyboard;
        }

        // Phones first, then gamepads (Gamepad.all - local multiplayer needs
        // each tracked), then keyboard fills any remaining slot.
        List<VehicleInputSource> AssignInputSources()
        {
            var sources = new List<VehicleInputSource>();

            foreach (var phone in _joinedPhones)
            {
                if (sources.Count >= _selectedPlayerCount) break;
                sources.Add(VehicleInputSource.FromPhone(phone));
            }

            foreach (var pad in Gamepad.all)
            {
                if (sources.Count >= _selectedPlayerCount) break;
                sources.Add(VehicleInputSource.FromGamepad(pad));
            }

            if (sources.Count < _selectedPlayerCount && Keyboard.current != null)
                sources.Add(VehicleInputSource.Keyboard);

            return sources;
        }

        void SpawnRound()
        {
            if (setupCamera != null) setupCamera.gameObject.SetActive(false);

            _roundGeneration++;
            _pendingNfcTaps.Clear();

            var sources = AssignInputSources();
            for (int i = 0; i < sources.Count; i++)
            {
                var spawn = playerSpawnPoints[i % playerSpawnPoints.Length];

                var vehicle = Instantiate(vehiclePrefab, spawn.position, spawn.rotation);
                vehicle.Initialize(i, sources[i]);
                vehicle.OnDied += HandleVehicleDied;

                _slots.Add(new PlayerSlot { Source = sources[i], Vehicle = vehicle, Index = i });
            }

            for (int i = 0; i < truckCount; i++)
            {
                var truck = Instantiate(truckPrefab, RandomTruckSpawnPoint(), Quaternion.identity);
                _trucks.Add(truck);
            }

            SplitscreenCameraRig.Instance?.Setup(_slots.Select(s => s.Vehicle).ToList());
            _roundRunning = true;
        }

        void RestartRound()
        {
            _roundGeneration++;
            _pendingNfcTaps.Clear();

            for (int i = 0; i < _slots.Count; i++)
            {
                var slot = _slots[i];
                var spawn = playerSpawnPoints[i % playerSpawnPoints.Length];
                slot.Vehicle.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
                slot.Vehicle.Initialize(slot.Index, slot.Source);
            }

            foreach (var truck in _trucks)
            {
                if (truck != null) truck.ResetAtSpawn(RandomTruckSpawnPoint());
            }

            _roundRunning = true;
        }

        void HandleVehicleDied(VehicleController vehicle)
        {
            CarCombatUI.Instance?.ShowEliminated(vehicle.PlayerIndex);
            CheckForRoundEnd();
        }

        void CheckForRoundEnd()
        {
            if (!_roundRunning) return;

            int aliveCount = _slots.Count(s => s.Vehicle.IsAlive);

            if (_slots.Count == 1)
            {
                if (aliveCount == 0)
                {
                    _roundRunning = false;
                    LoseScreen.Instance?.Show();
                }
                return;
            }

            if (aliveCount > 1) return;

            _roundRunning = false;
            var winner = _slots.FirstOrDefault(s => s.Vehicle.IsAlive);
            string message = winner != null ? $"Player {winner.Index + 1} wins!" : "Draw - everyone crashed!";
            StartCoroutine(EndRoundAndRestart(message, multiplayerResultsDelaySeconds));
        }

        IEnumerator EndRoundAndRestart(string message, float delaySeconds)
        {
            CarCombatUI.Instance?.ShowResults(message);
            yield return new WaitForSeconds(delaySeconds);
            CarCombatUI.Instance?.HideResults();
            RestartRound();
        }

        /// Only two original players can fuse - IsInvincible/IsFusedAsSecondary
        /// checks reject anyone already part of a fusion.
        public bool TryFuse(VehicleController a, VehicleController b)
        {
            if (a == null || b == null || a == b) return false;
            if (!a.IsAlive || !b.IsAlive) return false;
            if (a.IsInvincible || b.IsInvincible) return false;
            if (a.IsFusedAsSecondary || b.IsFusedAsSecondary) return false;

            var primary = a.PlayerIndex <= b.PlayerIndex ? a : b; // lower index steers
            var secondary = primary == a ? b : a;

            primary.BecomeFusionPrimary(secondary, fusionSpeedMultiplier);
            secondary.BecomeFusionSecondary(primary);

            CarCombatUI.Instance?.ShowFusionStatus(primary.PlayerIndex, secondary.PlayerIndex, fusionDurationSeconds);
            StartCoroutine(EndFusionAfterDelay(primary, secondary, _roundGeneration));
            return true;
        }

        IEnumerator EndFusionAfterDelay(VehicleController primary, VehicleController secondary, int roundGeneration)
        {
            yield return new WaitForSeconds(fusionDurationSeconds);
            if (primary == null || secondary == null) yield break;
            if (roundGeneration != _roundGeneration) yield break;

            primary.EndFusionPrimary();

            var beside = primary.transform.position + primary.transform.right * unfuseSideOffset;
            secondary.EndFusionSecondary(beside, primary.transform.rotation);

            CarCombatUI.Instance?.HideFusionStatus(primary.PlayerIndex, secondary.PlayerIndex);
        }

        /// Phones never exchange NFC data - each just reports its own tap.
        /// Pairs two players if their taps land within nfcPairingWindowSeconds.
        public void HandleNfcTapAttempt(VehicleController tapper)
        {
            Debug.Log($"[CarCombat] HandleNfcTapAttempt: P{tapper.PlayerIndex + 1} (pendingTaps currently: {_pendingNfcTaps.Count})");

            float now = Time.realtimeSinceStartup;

            VehicleController partner = null;
            List<VehicleController> stale = null;

            foreach (var kvp in _pendingNfcTaps)
            {
                var candidate = kvp.Key;
                float age = now - kvp.Value;

                if (age > nfcPairingWindowSeconds)
                {
                    (stale ??= new List<VehicleController>()).Add(candidate);
                    continue;
                }

                if (candidate == tapper) continue;
                if (!candidate.IsAlive || candidate.IsFusedAsSecondary || candidate.IsInvincible) continue;

                partner = candidate;
                break;
            }

            if (stale != null)
                foreach (var s in stale) _pendingNfcTaps.Remove(s);

            if (partner != null)
            {
                _pendingNfcTaps.Remove(partner);
                Debug.Log($"[CarCombat] NFC pairing matched: P{tapper.PlayerIndex + 1} <-> P{partner.PlayerIndex + 1}");
                tapper.SetPairedWith(partner);
                partner.SetPairedWith(tapper);
            }
            else
            {
                _pendingNfcTaps[tapper] = now;
                Debug.Log($"[CarCombat] P{tapper.PlayerIndex + 1} NFC tap recorded, waiting up to {nfcPairingWindowSeconds}s for a partner");
                tapper.SetPairedWith(null);
            }
        }

        public Transform GetNearestAliveVehicle(Vector3 from)
        {
            VehicleController nearest = null;
            float nearestSqrDist = float.MaxValue;

            foreach (var slot in _slots)
            {
                var v = slot.Vehicle;
                if (v == null || !v.IsAlive || v.IsFusedAsSecondary) continue;

                float sqrDist = (v.transform.position - from).sqrMagnitude;
                if (sqrDist < nearestSqrDist)
                {
                    nearestSqrDist = sqrDist;
                    nearest = v;
                }
            }

            return nearest != null ? nearest.transform : null;
        }

        public void ScheduleTruckRespawn(EnemyTruckAI truck)
        {
            StartCoroutine(RespawnTruckRoutine(truck));
        }

        IEnumerator RespawnTruckRoutine(EnemyTruckAI truck)
        {
            yield return new WaitForSeconds(truck != null ? truck.respawnDelaySeconds : 4f);
            if (truck == null) yield break;
            truck.ResetAtSpawn(RandomTruckSpawnPoint());
        }

        Vector3 RandomTruckSpawnPoint()
        {
            var center = arenaCenter != null ? arenaCenter.position : Vector3.zero;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                var candidate = center + Random.insideUnitSphere * truckSpawnRadius;
                candidate.y = center.y;

                if (NavMesh.SamplePosition(candidate, out var hit, truckSpawnRadius, NavMesh.AllAreas))
                    return hit.position;
            }

            return center;
        }
    }
}
