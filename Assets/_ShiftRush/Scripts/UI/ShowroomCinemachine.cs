using Cinemachine;
using UnityEngine;

namespace ShiftRush.UI
{
    /// <summary>
    /// The garage camera through Cinemachine. <see cref="Showroom"/> still decides the shot (each screen's framing,
    /// drag to orbit, the drift back when idle, the tyre and spoiler close-ups) and moves a "Shot" transform; a
    /// Cinemachine camera follows it, and its Collider keeps the lens clear of the set: when a wall, the stream
    /// screen or a shelf gets between the camera and the car, the camera slides in front of it, smoothly.
    /// Set up with SHIFT RUSH → Garage Set → Use Cinemachine Camera. What blocks the camera: "Camera Blockers"
    /// in each room (rebuilt with the room) on the CameraBlock layer.
    /// </summary>
    [DefaultExecutionOrder(500)] // after Showroom has placed the shot this frame
    public class ShowroomCinemachine : MonoBehaviour
    {
        public Showroom showroom;
        public CinemachineBrain brain;
        public CinemachineVirtualCamera vcam;
        [Tooltip("Kept at the car's middle: the Collider keeps this in sight.")]
        public Transform focus;

        void LateUpdate()
        {
            if (showroom == null || vcam == null) return;
            if (focus != null) focus.position = showroom.Focus;
            var lens = vcam.m_Lens;
            lens.FieldOfView = showroom.ShotFov;
            vcam.m_Lens = lens;
            if (brain != null && brain.m_UpdateMethod == CinemachineBrain.UpdateMethod.ManualUpdate) brain.ManualUpdate();
        }
    }
}
