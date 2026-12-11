using ShiftRush.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace ShiftRush.CameraFX
{
    /// <summary>
    /// What's behind you, two ways:
    /// - Look back: holding the look-back input cuts straight to a view from in front of the car looking back over
    ///   it, and letting go cuts straight back. RCC's own look-back swings the chase camera round the car; that's
    ///   switched off here (its flag is cleared the moment it's set), so the chase camera never moves.
    /// - Mirror: a strip at the top of the screen, flipped like a real mirror, in a slanted ink frame. Fed by a small
    ///   camera on the car's roof looking back, rendered small, half rate, 200 m deep, no shadows or post. Hidden while
    ///   looking back. Off with Settings (SR_Mirror).
    /// Sits on the RCC chase camera and runs after it and the speed effects, so its overrides are the last word.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class RearViews : MonoBehaviour
    {
        static readonly Color Ink = new Color32(8, 5, 16, 255);
        static readonly Color Magenta = new Color32(255, 46, 154, 255);
        const int MirrorW = 512, MirrorH = 128;

        RCCP_Camera rig;
        bool held;
        Camera mirrorCam;
        RenderTexture mirrorTex;
        GameObject mirrorUi;
        Transform mirrorFor;
        int frame;
        public static RenderTexture HudMirror { get; private set; }

        void Awake() { rig = GetComponent<RCCP_Camera>(); }

        void OnEnable() { RCCP_InputManager.OnLookBackCamera += OnLookBack; }
        void OnDisable() { RCCP_InputManager.OnLookBackCamera -= OnLookBack; }

        void OnLookBack(bool state)
        {
            held = state;
            // RCC subscribed first, so it has just set its own flag: clear it so its camera never swings round.
            if (rig != null) rig.lookBackNow = false;
        }

        void LateUpdate()
        {
            if (rig == null || rig.actualCamera == null) return;
            var car = rig.cameraTarget != null && rig.cameraTarget.playerVehicle != null ? rig.cameraTarget.playerVehicle.transform : null;
            bool chase = car != null && rig.cameraMode == RCCP_Camera.CameraMode.TPS && Time.timeScale > 0f;
            if (rig.lookBackNow) rig.lookBackNow = false;

            // Look back: a hard cut to the reverse view, every frame it's held.
            bool looking = held && chase;
            if (looking)
            {
                var cam = rig.actualCamera.transform;
                Vector3 fwd = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
                Vector3 pos = car.position + fwd * (rig.TPSDistance * 0.8f) + Vector3.up * (rig.TPSHeight + 0.7f);
                cam.SetPositionAndRotation(pos, Quaternion.LookRotation((car.position - fwd * 25f + Vector3.up * 0.8f) - pos, Vector3.up));
            }

            Mirror(car, chase && !looking && GameSettings.Mirror && GameSettings.RaceHudVisible);
        }

        void Mirror(Transform car, bool show)
        {
            if (!show)
            {
                if (HudMirror == mirrorTex) HudMirror = null;
                if (mirrorUi != null) mirrorUi.SetActive(false);
                if (mirrorCam != null) mirrorCam.enabled = false;
                return;
            }
            if (mirrorCam == null) BuildMirror();
            if (mirrorFor != car)
            {
                mirrorFor = car;
                mirrorCam.transform.SetParent(car, false);
                mirrorCam.transform.localPosition = new Vector3(0f, 1.55f, -0.4f);
                mirrorCam.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
            }
            HudMirror = mirrorTex;
            mirrorUi.SetActive(!ShiftRush.Race.RaceHudDocument.Active);
            // Half rate: render on alternate frames, the texture holds the last picture in between.
            mirrorCam.enabled = (frame++ & 1) == 0;
        }

        void BuildMirror()
        {
            mirrorTex = new RenderTexture(MirrorW, MirrorH, 16, RenderTextureFormat.ARGB32) { name = "Rear Mirror" };
            mirrorCam = new GameObject("Mirror Camera").AddComponent<Camera>();
            mirrorCam.targetTexture = mirrorTex;
            mirrorCam.fieldOfView = 34f;
            mirrorCam.nearClipPlane = 0.3f; mirrorCam.farClipPlane = 200f;
            mirrorCam.allowHDR = false; mirrorCam.allowMSAA = false;
            mirrorCam.useOcclusionCulling = true;
            var data = mirrorCam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresDepthTexture = false; data.requiresColorTexture = false;

            // The frame: an ink plate tilted a touch, a magenta lip under it, the picture flipped like a mirror.
            mirrorUi = new GameObject("Rear Mirror UI");
            var canvas = mirrorUi.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
            var scaler = mirrorUi.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
            var plate = Rect("Plate", mirrorUi.transform);
            plate.anchorMin = plate.anchorMax = plate.pivot = new Vector2(0.5f, 1f);
            plate.anchoredPosition = new Vector2(0f, -16f); plate.sizeDelta = new Vector2(452, 116);
            plate.localEulerAngles = new Vector3(0f, 0f, -1.2f);
            var lip = Rect("Lip", plate); Fill(lip); lip.offsetMin = new Vector2(10, -8); lip.offsetMax = new Vector2(10, -8);
            lip.gameObject.AddComponent<Image>().color = Magenta;
            var ink = Rect("Ink", plate); Fill(ink); ink.gameObject.AddComponent<Image>().color = Ink;
            var pic = Rect("Picture", plate); Fill(pic); pic.offsetMin = new Vector2(6, 6); pic.offsetMax = new Vector2(-6, -6);
            var raw = pic.gameObject.AddComponent<RawImage>();
            raw.texture = mirrorTex;
            raw.uvRect = new Rect(1f, 0f, -1f, 1f); // mirrored left to right
            raw.raycastTarget = false;
        }

        void OnDestroy()
        {
            if (HudMirror == mirrorTex) HudMirror = null;
            if (mirrorUi != null) Destroy(mirrorUi);
            if (mirrorCam != null) Destroy(mirrorCam.gameObject);
            if (mirrorTex != null) { mirrorTex.Release(); Destroy(mirrorTex); }
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
        static void Fill(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }
    }
}
