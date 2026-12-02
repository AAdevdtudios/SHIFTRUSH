using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>
    /// The cinematic strip's logic: asks for a short "movie moment" (thick black bars squeeze the view into a thin wide
    /// strip and the race HUD hides) at the pre-race intro, a wreck, a big hit and the race finish. This class only
    /// decides WHEN. The bars themselves are drawn by the UI, which listens to <see cref="Started"/> or polls
    /// <see cref="Active"/> and <see cref="Strength"/>. Times are real seconds, so slow motion doesn't stretch them.
    /// </summary>
    public static class CinematicMoment
    {
        public enum Reason { Intro, Wreck, BigHit, Finish }

        /// <summary>A moment started: why, and for how many real seconds.</summary>
        public static event System.Action<Reason, float> Started;

        static float startedAt = -100f, until = -100f;

        /// <summary>The latest reason asked for.</summary>
        public static Reason Current { get; private set; }

        /// <summary>True while a moment is running: bars in, HUD hidden.</summary>
        public static bool Active { get { return Time.unscaledTime < until; } }

        /// <summary>
        /// 0..1 for the bars: slides in over the first 0.25 s, holds, slides out over the last 0.35 s.
        /// The UI can scale its bar height by this.
        /// </summary>
        public static float Strength
        {
            get
            {
                float now = Time.unscaledTime;
                if (now >= until) return 0f;
                float inK = Mathf.Clamp01((now - startedAt) / 0.25f);
                float outK = Mathf.Clamp01((until - now) / 0.35f);
                float k = Mathf.Min(inK, outK);
                return k * k * (3f - 2f * k);
            }
        }

        /// <summary>Ask for a moment. Overlapping requests extend the current one.</summary>
        public static void Play(Reason reason, float seconds)
        {
            float now = Time.unscaledTime;
            if (now >= until) startedAt = now;
            until = Mathf.Max(until, now + seconds);
            Current = reason;
            Started?.Invoke(reason, seconds);
        }

        /// <summary>Ends any moment now (pause menu, scene change).</summary>
        public static void Stop() { until = Time.unscaledTime; }
    }
}
