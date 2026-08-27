using System.Collections.Generic;
using UnityEngine;

namespace CarCombat
{
    /// Lays out 1-4 Camera.rect viewports and keeps each chasing its vehicle
    /// (or the fusion primary, via VehicleController.EffectiveViewTarget, if
    /// that vehicle is a hidden fusion secondary).
    public class SplitscreenCameraRig : MonoBehaviour
    {
        public static SplitscreenCameraRig Instance { get; private set; }

        [SerializeField] Camera cameraPrefab;
        [SerializeField] Vector3 followOffset = new(0f, 6f, -9f);
        [SerializeField] float followLerpSpeed = 6f;
        [SerializeField] float lookLerpSpeed = 6f;

        readonly List<Camera> _cameras = new();
        readonly List<VehicleController> _targets = new();

        void Awake() => Instance = this;

        public void Setup(List<VehicleController> vehicles)
        {
            foreach (var cam in _cameras)
                if (cam != null) Destroy(cam.gameObject);

            _cameras.Clear();
            _targets.Clear();

            var rects = LayoutFor(vehicles.Count);

            for (int i = 0; i < vehicles.Count; i++)
            {
                var cam = Instantiate(cameraPrefab, transform);
                cam.rect = rects[i];
                _cameras.Add(cam);
                _targets.Add(vehicles[i]);
            }
        }

        static Rect[] LayoutFor(int count)
        {
            switch (count)
            {
                case 1:
                    return new[] { new Rect(0f, 0f, 1f, 1f) };

                case 2:
                    return new[]
                    {
                        new Rect(0f, 0f, 0.5f, 1f),
                        new Rect(0.5f, 0f, 0.5f, 1f)
                    };

                case 3:
                    // Bottom-right quadrant intentionally left empty.
                    return new[]
                    {
                        new Rect(0f, 0.5f, 0.5f, 0.5f),
                        new Rect(0.5f, 0.5f, 0.5f, 0.5f),
                        new Rect(0f, 0f, 0.5f, 0.5f)
                    };

                default:
                    return new[]
                    {
                        new Rect(0f, 0.5f, 0.5f, 0.5f),
                        new Rect(0.5f, 0.5f, 0.5f, 0.5f),
                        new Rect(0f, 0f, 0.5f, 0.5f),
                        new Rect(0.5f, 0f, 0.5f, 0.5f)
                    };
            }
        }

        void LateUpdate()
        {
            for (int i = 0; i < _cameras.Count; i++)
            {
                var cam = _cameras[i];
                var vehicle = _targets[i];
                if (cam == null || vehicle == null) continue;

                var target = vehicle.EffectiveViewTarget;
                var desiredPos = target.position + target.rotation * followOffset;

                cam.transform.position = Vector3.Lerp(cam.transform.position, desiredPos, followLerpSpeed * Time.deltaTime);

                var lookDir = target.position - cam.transform.position;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    var desiredRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                    cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, desiredRot, lookLerpSpeed * Time.deltaTime);
                }
            }
        }
    }
}
