using UnityEngine;
using UnityEngine.AI;

namespace CarCombat
{
    /// Simple ramming AI: periodically re-targets the nearest vehicle that
    /// actually has a physical body on the field right now (a hidden fusion
    /// secondary is never a valid target) and drives at it via NavMeshAgent.
    /// Destroyed when a player's FRONT collision zone touches it (see
    /// VehicleController.HandleZoneContact) - respawns after a delay at a
    /// fresh random point so a round doesn't go quiet just because the
    /// current wave got cleared out.
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyTruckAI : MonoBehaviour
    {
        [Tooltip("How often this truck re-picks its target and re-issues a destination - doesn't need to be every frame.")]
        public float retargetIntervalSeconds = 0.5f;
        public float respawnDelaySeconds = 4f;

        NavMeshAgent _agent;
        float _retargetTimer;

        void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
        }

        void Update()
        {
            _retargetTimer -= Time.deltaTime;
            if (_retargetTimer > 0f) return;
            _retargetTimer = retargetIntervalSeconds;

            var target = CarCombatGameManager.Instance?.GetNearestAliveVehicle(transform.position);
            if (target != null) _agent.SetDestination(target.position);
        }

        public void DestroyTruck()
        {
            gameObject.SetActive(false);
            CarCombatGameManager.Instance?.ScheduleTruckRespawn(this);
        }

        public void ResetAtSpawn(Vector3 position)
        {
            gameObject.SetActive(true);
            _agent.Warp(position);
        }
    }
}
