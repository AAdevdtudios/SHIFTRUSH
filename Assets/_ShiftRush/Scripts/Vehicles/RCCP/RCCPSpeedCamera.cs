using UnityEngine;
using ShiftRush.CameraFX;

namespace ShiftRush.Vehicles
{
    /// <summary>
    /// Connects RCCP's chase camera to <see cref="SpeedFeel"/>. Runs after RCCP_Camera (execution order 5) so the
    /// rig is already placed for this frame; SpeedFeel then offsets the child camera and this sets the chase FOV.
    /// </summary>
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(RCCP_Camera))]
    public class RCCPSpeedCamera : MonoBehaviour
    {
        [SerializeField] SpeedFeel speedFeel;
        [Tooltip("Chase FOV standing still. RCCP's own speed FOV is replaced by this plus SpeedFeel's extra.")]
        [SerializeField] float baseFov = 55f;

        [Header("Standard chase framing (every car the same, sized to it)")]
        [Tooltip("Camera distance per metre of car length, plus Distance Base. Long or short, every car sits the same in frame.")]
        [SerializeField] float distancePerMetre = 1.25f;
        [SerializeField] float distanceBase = 0.6f;
        [Tooltip("How far above the car's roof the camera sits, metres. Lower = more of a chase, less overhead.")]
        [SerializeField] float heightAboveRoof = 0.95f;
        [Tooltip("Camera pitch, degrees.")]
        [SerializeField] float pitch = 11f;

        RCCP_Camera rig;
        RCCP_CarController car;
        IVehicle vehicle;
        RCCP_Nos nos;
        float frameDistance, frameHeight, holdFrameUntil;

        void Awake()
        {
            rig = GetComponent<RCCP_Camera>();
            if (speedFeel == null) speedFeel = GetComponent<SpeedFeel>();
            // Look back (a hard cut, not RCC's swing) and the rear-view mirror.
            if (GetComponent<RearViews>() == null) gameObject.AddComponent<RearViews>();
            // RCC's auto-focus sizes the camera from each car's outer bounds (wings, smoke and all), so cars ended up
            // framed differently. The standard framing below replaces it.
            rig.TPSAutoFocus = false;
        }

        void LateUpdate()
        {
            if (speedFeel == null) return;
            // Paused or in SHIFT slow motion: no rumble left running.
            if (rig.actualCamera == null || Time.timeScale < 0.5f) speedFeel.StopRumble();
            if (rig.actualCamera == null || Time.timeScale <= 0f) return;

            var current = rig.cameraTarget.playerVehicle;
            if (current != car)
            {
                car = current;
                vehicle = car != null ? car.GetComponent<IVehicle>() : null;
                nos = car != null ? car.GetComponentInChildren<RCCP_Nos>(true) : null;
                FrameFor(car);
            }

            // Hold the standard framing for a moment after a car change, in case anything else is easing the rig.
            if (car != null && Time.time < holdFrameUntil) { rig.TPSDistance = frameDistance; rig.TPSHeight = frameHeight; rig.TPSPitch = pitch; }

            bool chase = car != null && rig.cameraMode == RCCP_Camera.CameraMode.TPS;
            bool boosting = nos != null && nos.nosInUse;
            speedFeel.OrbitRadius = rig.TPSDistance;
            speedFeel.Tick(vehicle, boosting, rig.actualCamera, chase, Time.deltaTime);

            // Overwrite (not add to) RCCP's chase FOV each frame, so nothing accumulates.
            if (chase) rig.targetFieldOfView = baseFov + speedFeel.ExtraFov;
        }

        /// <summary>
        /// One framing for every car: distance from the car's length, height from its roof. A monster truck sits
        /// higher and further back only because it is bigger, so it looks the same on screen as a hatchback.
        /// </summary>
        void FrameFor(RCCP_CarController c)
        {
            if (c == null) return;
            var size = CarSize(c.transform, out float roof);
            frameDistance = size.z * distancePerMetre + distanceBase;
            frameHeight = roof + heightAboveRoof; // the rig measures height from the car's pivot, so from its roof line
            rig.TPSDistance = frameDistance;
            rig.TPSHeight = frameHeight;
            rig.TPSPitch = pitch;
            holdFrameUntil = Time.time + 2.5f;
        }

        /// <summary>The car's body size in its own space (x width, y height, z length), from its meshes.</summary>
        static Vector3 CarSize(Transform root, out float roof)
        {
            roof = 1.3f;
            bool any = false;
            var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(r.transform.TransformPoint(corner));
                    min = Vector3.Min(min, p); max = Vector3.Max(max, p);
                    any = true;
                }
            }
            if (!any) return new Vector3(2f, 1.3f, 4.6f);
            var s = max - min;
            roof = Mathf.Clamp(max.y, 0.6f, 3.2f);
            // Sanity: a stray effect mesh mustn't make a car look 20 m long.
            return new Vector3(Mathf.Clamp(s.x, 1.5f, 4f), Mathf.Clamp(s.y, 0.9f, 3.2f), Mathf.Clamp(s.z, 3f, 7f));
        }
    }
}
