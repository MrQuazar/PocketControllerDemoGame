using UnityEngine;

namespace CarCombat
{
    public enum VehicleZone { Front, Rear }

    /// Child trigger collider of a vehicle; reports contact up to the owner.
    /// Zone rules live in VehicleController.HandleZoneContact.
    [RequireComponent(typeof(Collider))]
    public class VehicleCollisionZone : MonoBehaviour
    {
        public VehicleZone Zone;
        public VehicleController Owner { get; private set; }

        void Awake()
        {
            Owner = GetComponentInParent<VehicleController>();
            GetComponent<Collider>().isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            Owner?.HandleZoneContact(Zone, other);
        }
    }
}
