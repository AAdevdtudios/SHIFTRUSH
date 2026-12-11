using UnityEngine;

namespace ShiftRush.VFX
{
    /// <summary>
    /// A split-second freeze on a big hit, so it lands. Time drops to a crawl for a few real hundredths of a second,
    /// then goes back to whatever it was (the SHIFT slow motion included). Skipped with Reduced Motion on.
    /// </summary>
    public class HitStop : MonoBehaviour
    {
        static HitStop runner;
        float until = -1f, before = 1f, easeOut, easeStart = -1f, held;

        /// <summary>Drop to <paramref name="scale"/> straight away, hold for <paramref name="seconds"/> (real time), then
        /// ease back to normal over <paramref name="easeOut"/> seconds (0 = snap back).</summary>
        public static void Do(float seconds, float scale = 0.05f, float easeOut = 0f)
        {
            if (seconds <= 0f || Core.GameSettings.ReducedMotion || Time.timeScale <= 0f) return;
            if (runner == null)
            {
                var go = new GameObject("HitStop");
                DontDestroyOnLoad(go);
                runner = go.AddComponent<HitStop>();
            }
            runner.Begin(seconds, scale, easeOut);
        }

        void Begin(float seconds, float scale, float ease)
        {
            if (until < 0f && easeStart < 0f) before = Time.timeScale;
            until = Time.unscaledTime + seconds;
            easeOut = ease;
            easeStart = -1f;
            held = Mathf.Min(before, scale);
            Time.timeScale = held;
        }

        void Update()
        {
            if (until >= 0f && Time.unscaledTime >= until)
            {
                until = -1f;
                if (easeOut > 0f) easeStart = Time.unscaledTime;
                else Time.timeScale = before;
            }
            if (easeStart >= 0f)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - easeStart) / easeOut);
                Time.timeScale = Mathf.Lerp(held, before, k * k * (3f - 2f * k));
                if (k >= 1f) easeStart = -1f;
            }
        }
    }
}
