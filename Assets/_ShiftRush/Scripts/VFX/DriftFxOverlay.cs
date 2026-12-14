using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ShiftRush.VFX
{
    /// <summary>
    /// Keeps the drift effects sharp at speed. The tyre rings are see-through particles, and see-through things give
    /// the speed motion blur no movement of their own, so it smears them like the road behind. This puts everything
    /// on the DriftFX layer into a second camera drawn on top of the game camera after its motion blur, still hidden
    /// behind the car body (it reuses the game camera's depth). Added on demand by the drift effects. Switch it off
    /// with <see cref="DriftToonSettings.sharpAtSpeed"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class DriftFxOverlay : MonoBehaviour
    {
        public const string LayerName = "DriftFX";

        Camera baseCam, overlay;

        /// <summary>Put <paramref name="root"/> and everything under it on the DriftFX layer and make sure the game camera draws it on top.</summary>
        public static void Adopt(GameObject root)
        {
            var cfg = DriftToonSettings.Instance;
            if (root == null || cfg == null || !cfg.sharpAtSpeed) return;
            int layer = LayerMask.NameToLayer(LayerName);
            if (layer < 0) return;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            Ensure();
        }

        /// <summary>Make sure the current game camera has the overlay (cheap when it already has).</summary>
        public static void Ensure()
        {
            var cfg = DriftToonSettings.Instance;
            if (cfg == null || !cfg.sharpAtSpeed) return;
            var cam = Camera.main;
            if (cam == null || cam.GetComponent<DriftFxOverlay>() != null) return;
            if (cam.GetUniversalAdditionalCameraData().renderType != CameraRenderType.Base) return;
            cam.gameObject.AddComponent<DriftFxOverlay>();
        }

        void OnEnable()
        {
            baseCam = GetComponent<Camera>();
            int layer = LayerMask.NameToLayer(LayerName);
            if (baseCam == null || layer < 0) { enabled = false; return; }
            var go = new GameObject("Drift FX Overlay Camera");
            go.transform.SetParent(transform, false);
            overlay = go.AddComponent<Camera>();
            overlay.cullingMask = 1 << layer;
            overlay.clearFlags = CameraClearFlags.Nothing;
            var data = overlay.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            data.renderPostProcessing = false;
            // Keep the game camera's depth so the car body still hides the far side (no public setter for this).
            typeof(UniversalAdditionalCameraData).GetField("m_ClearDepth", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(data, false);
            data.renderShadows = false;
            baseCam.GetUniversalAdditionalCameraData().cameraStack.Add(overlay);
            baseCam.cullingMask &= ~(1 << layer);
            Sync();
        }

        void OnDisable()
        {
            if (baseCam != null)
            {
                int layer = LayerMask.NameToLayer(LayerName);
                if (layer >= 0) baseCam.cullingMask |= 1 << layer;
                if (overlay != null) baseCam.GetUniversalAdditionalCameraData().cameraStack.Remove(overlay);
            }
            if (overlay != null) Destroy(overlay.gameObject);
        }

        void LateUpdate() => Sync();

        void Sync()
        {
            if (overlay == null || baseCam == null) return;
            overlay.fieldOfView = baseCam.fieldOfView;
            overlay.nearClipPlane = baseCam.nearClipPlane;
            overlay.farClipPlane = baseCam.farClipPlane;
            overlay.orthographic = baseCam.orthographic;
            overlay.rect = baseCam.rect;
        }
    }
}
