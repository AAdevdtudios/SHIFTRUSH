using ShiftRush.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShiftRush.VFX
{
    /// <summary>
    /// Holds the garage workshop's one fixed lighting (built by SHIFT RUSH → Garage Set → Build Workshop,
    /// Editor/GarageStudioBuilder.cs). Inside the hall the outdoor time of day doesn't apply: this sets the hall's own
    /// ambient light, haze and reflections, turns the airstrip's sun off and lets the hall's own sun (through the
    /// windows) do the work. Switching back to the airstrip puts the time of day back.
    /// </summary>
    public class StudioSet : MonoBehaviour
    {
        [Tooltip("The hall's sun, shining in through the back windows.")]
        public Light sun;
        [Tooltip("The hall's baked reflections, used as the scene's reflections while the workshop is on.")]
        public Texture stageReflection;
        public Color ambient = new Color(0.52f, 0.49f, 0.45f);
        public Color fog = new Color(0.55f, 0.52f, 0.47f);
        public float fogDensity = 0.013f;
        [Tooltip("The selected car's name painted on the floor beside it.")]
        public TMP_Text carNameDecal;
        [Header("Game logo on the back wall")]
        [Tooltip("Drop the real logo here (a texture with transparency). Empty = the painted name lettering.")]
        public Texture2D logoTexture;
        public TMP_Text logoText;
        public Renderer logoImage;

        [Tooltip("Optional: a probe captured live each time the room comes on (instead of a baked Stage Reflection).")]
        public ReflectionProbe liveProbe;

        Showroom showroom;
        string shownId;
        [Tooltip("Shadow range while the workshop is on, metres. Shorter = sharper shadows on the car. Put back on leaving.")]
        public float shadowDistance = 28f;

        static float savedShadowDistance = -1f;

        void Update()
        {
            if (showroom == null) showroom = GetComponentInParent<Showroom>();
            var car = showroom != null ? showroom.ShownCar : null;
            string id = car != null ? car.id : null;
            if (id == shownId) return;
            shownId = id;
            if (carNameDecal != null) carNameDecal.text = car != null ? car.displayName.ToUpperInvariant() : "CHANNEL 13";
        }

        void ShowLogo()
        {
            bool image = logoTexture != null && logoImage != null;
            if (image)
            {
                var block = new MaterialPropertyBlock();
                block.SetTexture("_BaseMap", logoTexture);
                logoImage.SetPropertyBlock(block);
                // Keep the logo's own shape: 10 m wide, height from the picture.
                var s = logoImage.transform.localScale;
                logoImage.transform.localScale = new Vector3(s.x, s.x * logoTexture.height / Mathf.Max(1f, logoTexture.width), 1f);
            }
            if (logoImage != null) logoImage.gameObject.SetActive(image);
            if (logoText != null) logoText.gameObject.SetActive(!image);
        }

        void OnValidate() { if (isActiveAndEnabled) ShowLogo(); }

        void OnEnable()
        {
            ShowLogo();
            ShowroomTime.Changed += Apply;
            var urp = UniversalRenderPipeline.asset;
            if (urp != null && savedShadowDistance < 0f) { savedShadowDistance = urp.shadowDistance; urp.shadowDistance = shadowDistance; }
            Apply();
            if (liveProbe != null && Application.isPlaying) StartCoroutine(CaptureProbe());
        }
        void Start() { Apply(); } // after the time of day has applied its saved look

        System.Collections.IEnumerator CaptureProbe()
        {
            yield return null; // one frame: the room's lights and look are in place
            if (liveProbe != null && liveProbe.isActiveAndEnabled) liveProbe.RenderProbe();
        }

        void OnDisable()
        {
            ShowroomTime.Changed -= Apply;
            var urp = UniversalRenderPipeline.asset;
            if (urp != null && savedShadowDistance >= 0f) { urp.shadowDistance = savedShadowDistance; savedShadowDistance = -1f; }
            // Only when the menu is still the active scene (not while it unloads into a race).
            if (!gameObject.scene.isLoaded || UnityEngine.SceneManagement.SceneManager.GetActiveScene() != gameObject.scene) return;
            var t = ShowroomTime.Instance;
            if (t != null && t.isActiveAndEnabled) for (int i = 0; i < t.looks.Length; i++) if (t.looks[i].name == t.Current) { t.Apply(i); break; }
        }

        void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            // Garage Lighting on Low switches the bounce light off: the plain ambient is lifted to make up for it.
            var lighting = GetComponent<GarageLighting>();
            RenderSettings.ambientLight = lighting != null && GarageLighting.Current == GarageLighting.Level.Low ? ambient * lighting.lowAmbientLift : ambient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = fogDensity;
            if (stageReflection != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = stageReflection;
            }
            var t = ShowroomTime.Instance;
            if (t != null && t.sun != null && t.sun != sun) t.sun.intensity = 0f;
            if (sun != null) RenderSettings.sun = sun;
        }
    }
}
