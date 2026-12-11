using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShiftRush.Weather
{
    /// <summary>
    /// One weather and time of day for a race: sky, sun, ambient light, fog, a post-processing look, plus rain or snow
    /// round the camera, drops on the screen and a sound bed. Made and edited in SHIFT RUSH → Tracks → Weather Wizard
    /// (it can copy the look from a Kroma profile or from the scene you have open).
    /// </summary>
    [CreateAssetMenu(menuName = "SHIFT RUSH/Weather Preset", fileName = "Weather")]
    public sealed class WeatherPreset : ScriptableObject
    {
        public string id = "dusk";
        public string displayName = "Dusk";
        [TextArea(1, 2)] public string blurb = "";

        [Header("Sky and light")]
        public Material skybox;
        public Vector3 sunRotation = new(12f, 250f, 0f);
        public Color sunColor = new(1f, .62f, .4f);
        public float sunIntensity = 1.2f;
        [Range(0f, 1f)] public float shadowStrength = .8f;
        public AmbientMode ambientMode = AmbientMode.Trilight;
        public Color ambientSky = new(.5f, .45f, .55f), ambientEquator = new(.4f, .32f, .32f), ambientGround = new(.15f, .12f, .12f);
        public float ambientIntensity = 1f;

        [Header("Fog")]
        public bool fog = true;
        public FogMode fogMode = FogMode.Exponential;
        public Color fogColor = new(.63f, .35f, .32f);
        public float fogDensity = .005f;
        public float fogStart = 20f, fogEnd = 750f;

        [Header("Look (post processing, laid over the track's own)")]
        public VolumeProfile look;
        [Range(0f, 1f)] public float lookWeight = 1f;

        [Header("Rain or snow round the camera")]
        public GameObject precipitation;
        public Vector3 precipitationOffset = new(0f, 12f, 10f);
        [Tooltip("Particle emission x this. 1 = as the prefab is.")]
        public float precipitationAmount = 1f;

        [Header("On the screen")]
        [Tooltip("A camera-stuck effect, like Hovl's Screen raindrops.")]
        public GameObject screenEffect;

        [Header("Sound")]
        [Tooltip("Empty with Rain Hiss on = a rain hiss made in code.")]
        public AudioClip ambience;
        public bool rainHiss;
        [Range(0f, 1f)] public float ambienceVolume = .45f;

        [Header("Track lights")]
        [Tooltip("Turn on lights and emissive lamps the track marks for night (anything named with 'Night' stays off by day).")]
        public bool nightLights;
    }
}
