using ShiftRush.Weather;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShiftRush.EditorTools
{
    /// <summary>
    /// The plain daylight weather: a physical blue sky (Unity's procedural skybox, sun disc and all), a white sun high
    /// overhead, neutral ambient and a light haze, and a look that cancels the track's own colour grade (no tint, no
    /// warm or cool shift, normal saturation and contrast). Every other preset is a styled Kroma look; this one is
    /// what the day actually looks like. SHIFT RUSH → Tracks → Weather: Build Day Preset, also part of the starter set.
    /// </summary>
    public static class WeatherDayBuilder
    {
        const string Folder = "Assets/_ShiftRush/Weather";

        [MenuItem("SHIFT RUSH/Tracks/Weather: Build Day Preset")]
        public static WeatherPreset Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_ShiftRush", "Weather");
            string path = Folder + "/Weather_day.asset";
            var p = AssetDatabase.LoadAssetAtPath<WeatherPreset>(path);
            if (p == null) { p = ScriptableObject.CreateInstance<WeatherPreset>(); AssetDatabase.CreateAsset(p, path); }

            p.id = "day"; p.displayName = "Day";
            p.blurb = "Clear midday. Real sun, real sky, true colours.";
            p.skybox = Sky();
            p.sunRotation = new Vector3(40f, 35f, 0f);
            p.sunColor = new Color(1f, 0.97f, 0.92f);
            p.sunIntensity = 2.1f;
            p.shadowStrength = 0.85f;
            p.ambientMode = AmbientMode.Trilight;
            p.ambientSky = new Color(0.44f, 0.52f, 0.64f);
            p.ambientEquator = new Color(0.38f, 0.39f, 0.41f);
            p.ambientGround = new Color(0.2f, 0.19f, 0.17f);
            p.ambientIntensity = 1f;
            p.fog = true; p.fogMode = FogMode.Exponential;
            p.fogColor = new Color(0.72f, 0.8f, 0.9f);
            p.fogDensity = 0.0035f;
            p.look = NeutralLook(); p.lookWeight = 1f;
            p.precipitation = null; p.screenEffect = null; p.ambience = null; p.rainHiss = false;
            p.nightLights = false;
            EditorUtility.SetDirty(p);

            var cat = AssetDatabase.LoadAssetAtPath<WeatherCatalog>("Assets/_ShiftRush/Resources/SR_Weather.asset");
            if (cat != null && !cat.presets.Contains(p))
            {
                // Straight after Dusk, so it sits near the top of the Quick Race list.
                int i = cat.presets.FindIndex(x => x != null && x.id == "dusk");
                cat.presets.Insert(i >= 0 ? i + 1 : 0, p);
                EditorUtility.SetDirty(cat);
            }
            AssetDatabase.SaveAssets();
            return p;
        }

        static Material Sky()
        {
            string path = Folder + "/M_Sky_Day.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_SunDisk", 2f);            // high quality sun disc, follows the sun light
            m.SetFloat("_SunSize", 0.035f);
            m.SetFloat("_SunSizeConvergence", 6f);
            m.SetFloat("_AtmosphereThickness", 0.9f);
            m.SetColor("_SkyTint", new Color(0.46f, 0.5f, 0.56f));
            m.SetColor("_GroundColor", new Color(0.4f, 0.39f, 0.37f));
            m.SetFloat("_Exposure", 1.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Overrides every colour setting a track's own look might push, back to neutral.</summary>
        static VolumeProfile NeutralLook()
        {
            string path = Folder + "/VP_Day_Neutral.asset";
            var v = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (v == null) { v = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(v, path); }

            T Get<T>() where T : VolumeComponent
            {
                if (!v.TryGet<T>(out var c)) { c = v.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, v); }
                c.active = true;
                return c;
            }

            var ca = Get<ColorAdjustments>();
            ca.postExposure.Override(0f); ca.contrast.Override(16f); ca.colorFilter.Override(Color.white);
            ca.hueShift.Override(0f); ca.saturation.Override(10f);
            var wb = Get<WhiteBalance>();
            wb.temperature.Override(0f); wb.tint.Override(0f);
            var tm = Get<Tonemapping>();
            tm.mode.Override(TonemappingMode.ACES);
            var st = Get<SplitToning>();
            st.shadows.Override(Color.grey); st.highlights.Override(Color.grey); st.balance.Override(0f);
            var smh = Get<ShadowsMidtonesHighlights>();
            smh.shadows.Override(new Vector4(1f, 1f, 1f, 0f)); smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f)); smh.highlights.Override(new Vector4(1f, 1f, 1f, 0f));
            var lgg = Get<LiftGammaGain>();
            lgg.lift.Override(new Vector4(1f, 1f, 1f, 0f)); lgg.gamma.Override(new Vector4(1f, 1f, 1f, 0f)); lgg.gain.Override(new Vector4(1f, 1f, 1f, 0f));
            var cm = Get<ChannelMixer>();
            cm.redOutRedIn.Override(100f); cm.redOutGreenIn.Override(0f); cm.redOutBlueIn.Override(0f);
            cm.greenOutRedIn.Override(0f); cm.greenOutGreenIn.Override(100f); cm.greenOutBlueIn.Override(0f);
            cm.blueOutRedIn.Override(0f); cm.blueOutGreenIn.Override(0f); cm.blueOutBlueIn.Override(100f);
            var bloom = Get<Bloom>();
            bloom.intensity.Override(0.25f); bloom.threshold.Override(1.1f); bloom.tint.Override(Color.white);
            var vig = Get<Vignette>();
            vig.intensity.Override(0.12f); vig.color.Override(Color.black);
            var grain = Get<FilmGrain>();
            grain.intensity.Override(0f);
            EditorUtility.SetDirty(v);
            return v;
        }
    }
}
