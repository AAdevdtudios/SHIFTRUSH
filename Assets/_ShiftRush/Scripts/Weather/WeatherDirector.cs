using ShiftRush.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ShiftRush.Weather
{
    /// <summary>
    /// Puts the chosen <see cref="WeatherPreset"/> on a race track when it loads: sky, sun, ambient, fog and look,
    /// then rain or snow that follows the camera, drops on the screen and the sound bed. Tracks with no pick keep
    /// their own lighting. <see cref="Preview"/> lets the editor show a preset on an open scene.
    /// </summary>
    public sealed class WeatherDirector : MonoBehaviour
    {
        WeatherPreset preset;
        Transform precip;
        GameObject screen;
        AudioSource bed;
        Camera cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) Spawn(s); };
            Spawn(SceneManager.GetActiveScene());
        }

        static void Spawn(Scene scene)
        {
            var race = RaceCatalog.Instance;
            var track = race != null ? race.tracks.Find(t => t.scene == scene.name) : null;
            if (track == null) return; // races only
            var p = WeatherChoice.ForNextRace(track);
            if (p == null) return;
            var go = new GameObject("Weather - " + p.displayName);
            go.AddComponent<WeatherDirector>().preset = p;
        }

        void Start()
        {
            ApplyLook(preset, gameObject);
            if (preset.precipitation != null)
            {
                precip = Instantiate(preset.precipitation, transform).transform;
                foreach (var ps in precip.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = ps.main;
                    main.simulationSpace = ParticleSystemSimulationSpace.Local; // falls round the car at any speed
                    var em = ps.emission;
                    em.rateOverTimeMultiplier *= Mathf.Max(0f, preset.precipitationAmount);
                }
            }
            var clip = preset.ambience != null ? preset.ambience : preset.rainHiss ? RainHiss() : null;
            if (clip != null)
            {
                bed = gameObject.AddComponent<AudioSource>();
                bed.clip = clip; bed.loop = true; bed.spatialBlend = 0f; bed.volume = preset.ambienceVolume;
                bed.Play();
            }
        }

        void LateUpdate()
        {
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) return;
            if (precip != null)
            {
                var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                precip.position = cam.transform.position + Vector3.up * preset.precipitationOffset.y + f * preset.precipitationOffset.z;
                precip.rotation = Quaternion.LookRotation(f.sqrMagnitude > .01f ? f : Vector3.forward);
            }
            if (preset.screenEffect != null && screen == null)
            {
                // Built once the race camera exists, stuck just in front of it.
                screen = Instantiate(preset.screenEffect, cam.transform);
                screen.transform.localPosition = Vector3.forward * .05f;
                screen.transform.localRotation = Quaternion.identity;
            }
        }

        /// <summary>Sky, sun, ambient, fog and the look volume. Used in races and by the wizard's preview.</summary>
        public static void ApplyLook(WeatherPreset p, GameObject volumeHost)
        {
            if (p == null) return;
            if (p.skybox != null) RenderSettings.skybox = p.skybox;
            RenderSettings.ambientMode = p.ambientMode;
            RenderSettings.ambientSkyColor = p.ambientSky;
            RenderSettings.ambientEquatorColor = p.ambientEquator;
            RenderSettings.ambientGroundColor = p.ambientGround;
            RenderSettings.ambientLight = p.ambientSky;
            RenderSettings.ambientIntensity = p.ambientIntensity;
            RenderSettings.fog = p.fog;
            RenderSettings.fogMode = p.fogMode;
            RenderSettings.fogColor = p.fogColor;
            RenderSettings.fogDensity = p.fogDensity;
            RenderSettings.fogStartDistance = p.fogStart;
            RenderSettings.fogEndDistance = p.fogEnd;

            var sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l; break; }
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(p.sunRotation);
                sun.color = p.sunColor;
                sun.intensity = p.sunIntensity;
                sun.shadowStrength = p.shadowStrength;
            }

            if (p.look != null && volumeHost != null)
            {
                var v = volumeHost.GetComponent<Volume>();
                if (v == null) v = volumeHost.AddComponent<Volume>();
                v.isGlobal = true; v.priority = 50f; v.sharedProfile = p.look; v.weight = p.lookWeight;
            }

            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l.name.IndexOf("night", System.StringComparison.OrdinalIgnoreCase) >= 0) l.enabled = p.nightLights;
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>A soft rain hiss made in code: filtered noise with a slow swell and the odd heavier drop.</summary>
        static AudioClip RainHiss()
        {
            const int rate = 44100, seconds = 6;
            var data = new float[rate * seconds * 2];
            var rng = new System.Random(7);
            float lp1 = 0f, lp2 = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < rate * seconds; i++)
            {
                float n = (float)rng.NextDouble() * 2f - 1f;
                lp1 += (n - lp1) * .35f; lp2 += (lp1 - lp2) * .35f;
                hp = .97f * (hp + lp2 - prev); prev = lp2;
                float swell = .75f + .25f * Mathf.Sin(i / (float)rate * Mathf.PI * 2f / seconds);
                float drop = rng.NextDouble() < .0009 ? ((float)rng.NextDouble() - .5f) * .8f : 0f;
                float s = (hp * .55f * swell + drop) * .6f;
                data[i * 2] = s;
                data[i * 2 + 1] = s * .9f + hp * .05f; // noise loops without a seam you can hear
            }
            var clip = AudioClip.Create("Rain hiss", rate * seconds, 2, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
