using UnityEngine;

namespace ShiftRush.Cinematics
{
    /// <summary>
    /// Engine sound for the intro car. Blends an idle loop and a rev loop.
    /// Timeline mode: the intro Timeline animates Ignition and Throttle. Lifting off a big rev crackles
    /// the exhaust (pop sounds, flames, light flash) on its own, so you only shape the throttle curve.
    /// Through the closed shutter the engine is muffled, and it opens up as the door lifts.
    /// </summary>
    public sealed class StoryIntroEngine : MonoBehaviour
    {
        [SerializeField] AudioSource idle;
        [SerializeField] AudioSource rev;
        [SerializeField] AnimationCurve parkedRev = new(
            new Keyframe(0f, 0f), new Keyframe(.2f, .10f), new Keyframe(.47f, .92f),
            new Keyframe(.68f, .21f), new Keyframe(.83f, .7f), new Keyframe(1f, .14f));
        [SerializeField, Range(0f, 1f)] float volume = .73f;
        [SerializeField, Range(0f, 1f)] float rockDegrees = .24f;

        [Header("Timeline drive (animated by the intro Timeline)")]
        [Tooltip("0 = engine off, 1 = running. Key it up right after the starter sound.")]
        [Range(0f, 1f)] public float ignition = 1f;
        [Tooltip("0 = idle, 1 = full rev. Drop quickly from a high rev to make the exhaust crackle.")]
        [Range(0f, 1f)] public float throttle;

        [Header("Backfire on lift-off")]
        [SerializeField] AudioSource popSource;
        [SerializeField] AudioClip[] pops;
        [SerializeField] ParticleSystem[] flames;
        [SerializeField] ParticleSystem[] smoke;
        [SerializeField] Light popLight;
        [Tooltip("A rev must reach this before a lift-off crackles.")]
        [SerializeField, Range(0f, 1f)] float popAbove = .6f;
        [SerializeField, Range(1, 8)] int maxPops = 4;

        [Header("Muffled through the closed shutter")]
        [SerializeField] AudioLowPassFilter[] muffles;
        [SerializeField] float muffledHz = 700f;
        [SerializeField] float openHz = 22000f;

        float lastThrottle, peak, popTimer, lightFlash;
        int popsLeft;

        internal float UpdateCue(float time, float doorStarts, float rollStarts, float travel)
        {
            bool stationaryRev = doorStarts > .01f && time < doorStarts;
            float accel;
            if (stationaryRev) accel = Mathf.Clamp01(parkedRev.Evaluate(time / doorStarts));
            else if (time < rollStarts) accel = Mathf.Max(.02f, .14f - (time - doorStarts) * .24f);
            else accel = .06f + .28f * (4f * travel * (1f - travel));

            Play(idle, Mathf.Lerp(.88f, 1.11f, accel), volume * Mathf.Lerp(.76f, .33f, accel));
            Play(rev, Mathf.Lerp(.76f, 1.24f, accel), volume * accel);
            return stationaryRev ? Mathf.Sin(time * 26f) * accel * rockDegrees : 0f;
        }

        /// <summary>Timeline mode. Returns body rock in degrees.</summary>
        internal float UpdateLive(float time, float dt, float doorOpen, bool listenerOutside, bool parked)
        {
            float accel = Mathf.Clamp01(throttle);
            float on = Mathf.Clamp01(ignition);
            float muffle = listenerOutside ? 1f - Mathf.Sqrt(Mathf.Clamp01(doorOpen)) : 0f;
            float level = volume * on * Mathf.Lerp(1f, .55f, muffle);
            Play(idle, Mathf.Lerp(.88f, 1.15f, accel), level * Mathf.Lerp(.8f, .3f, accel));
            Play(rev, Mathf.Lerp(.74f, 1.3f, accel), level * accel);
            if (muffles != null)
                foreach (var f in muffles)
                    if (f != null) f.cutoffFrequency = Mathf.Lerp(openHz, muffledHz, muffle);

            Crackle(dt, on, muffle);
            if (smoke != null)
                foreach (var s in smoke)
                {
                    if (s == null) continue;
                    var e = s.emission;
                    e.rateOverTime = on * (3f + accel * 26f);
                }
            lastThrottle = throttle;
            return parked ? Mathf.Sin(time * 26f) * accel * rockDegrees * on : 0f;
        }

        void Crackle(float dt, float on, float muffle)
        {
            if (dt <= 0f) return; // scrubbing backwards or paused
            if (throttle > lastThrottle) peak = Mathf.Max(peak, throttle);
            bool liftOff = peak >= popAbove && throttle < peak - .3f && throttle < lastThrottle;
            if (liftOff && popsLeft == 0 && on > .5f)
            {
                popsLeft = Random.Range(2, maxPops + 1);
                popTimer = 0f;
                peak = throttle;
            }
            if (throttle < .2f) peak = Mathf.Min(peak, throttle + .01f);

            popTimer -= dt;
            if (popsLeft > 0 && popTimer <= 0f)
            {
                popsLeft--;
                popTimer = Random.Range(.06f, .16f);
                if (popSource != null && pops != null && pops.Length > 0)
                {
                    popSource.pitch = Random.Range(.85f, 1.15f);
                    popSource.PlayOneShot(pops[Random.Range(0, pops.Length)], Mathf.Lerp(1f, .45f, muffle));
                }
                if (flames != null)
                    foreach (var f in flames)
                        if (f != null) f.Emit(Random.Range(4, 8));
                lightFlash = 1f;
            }
            lightFlash = Mathf.MoveTowards(lightFlash, 0f, dt * 9f);
            if (popLight != null)
            {
                popLight.enabled = lightFlash > 0f;
                popLight.intensity = lightFlash * lightFlash * 9f;
            }
        }

        internal void ResetLive()
        {
            peak = lastThrottle = 0f;
            popsLeft = 0;
            lightFlash = 0f;
        }

        static void Play(AudioSource source, float pitch, float volume)
        {
            if (source == null || source.clip == null) return;
            source.pitch = pitch;
            source.volume = volume;
            if (!source.isPlaying) source.Play();
        }
    }
}
