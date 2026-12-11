using UnityEngine;
using UnityEngine.Rendering;

namespace ShiftRush.VFX
{
    /// <summary>
    /// Settings → Visuals → Garage Lighting: how much the garage's heavy lighting costs. Sits on each garage room and
    /// adjusts that room's look (its own copy, the saved profile is untouched) when the room comes on or the setting
    /// changes. Races never use these effects, so race frame rate doesn't depend on this.
    ///   High   Radiant GI (bounce light) at half resolution, Shiny SSR floor reflections at 16 samples.
    ///   Medium Radiant GI at a third of the resolution with one ray, no SSR (the probe still reflects the room).
    ///   Low    Both off; the room's plain ambient light is lifted a little to make up for the missing bounce.
    /// The paid packs are reached by type name, so the project compiles without them.
    /// </summary>
    public class GarageLighting : MonoBehaviour
    {
        public const string Key = "SR_GarageLighting";
        public enum Level { Low, Medium, High }

        /// <summary>The saved choice; new players get Low on the Mobile preset, High otherwise.</summary>
        public static Level Current
        {
            get
            {
                int fallback = QualitySettings.names.Length > 0 && QualitySettings.names[QualitySettings.GetQualityLevel()] == "Mobile" ? 0 : 2;
                return (Level)Mathf.Clamp(PlayerPrefs.GetInt("HorizontalSelector_" + Key, fallback), 0, 2);
            }
        }

        public static event System.Action Changed;
        /// <summary>Call after the setting is saved.</summary>
        public static void Apply() { Changed?.Invoke(); }

        [Tooltip("How much brighter the plain ambient light gets on Low, to make up for no bounce light.")]
        public float lowAmbientLift = 1.35f;

        void OnEnable()
        {
            Changed += ApplyHere;
            ApplyHere();
        }

        void OnDisable() { Changed -= ApplyHere; }

        void Start() { ApplyHere(); } // after the room's StudioSet has set its own ambient

        void ApplyHere()
        {
            var level = Current;
            foreach (var volume in GetComponentsInChildren<Volume>(true))
            {
                if (volume.sharedProfile == null) continue;
                var profile = volume.profile; // this room's own copy at runtime
                foreach (var c in profile.components)
                {
                    if (c == null) continue;
                    string n = c.GetType().Name;
                    if (n.Contains("RadiantGlobalIllumination"))
                    {
                        c.active = level != Level.Low;
                        Set(c, "downsampling", level == Level.High ? 2f : 3f);
                        Set(c, "rayCount", level == Level.High ? 2 : 1);
                    }
                    else if (n.Contains("ShinyScreenSpaceRaytracedReflections"))
                    {
                        c.active = level == Level.High;
                        Set(c, "sampleCount", 16);
                    }
                }
            }
            // StudioSet sets the room's ambient as it comes on; Low lifts it to stand in for the bounce light.
            var set = GetComponent<StudioSet>();
            if (set != null) RenderSettings.ambientLight = level == Level.Low ? set.ambient * lowAmbientLift : set.ambient;
        }

        static void Set(VolumeComponent comp, string field, object value)
        {
            var f = comp.GetType().GetField(field);
            var p = f != null ? f.GetValue(comp) as VolumeParameter : null;
            var m = p != null ? p.GetType().GetMethod("Override") : null;
            if (m == null) return;
            try { m.Invoke(p, new[] { value }); } catch { /* a pack version with a different setting type: leave it */ }
        }
    }
}
