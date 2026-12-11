using TMPro;
using UnityEngine;
using UnityEngine.Playables;

namespace ShiftRush.Cinematics
{
    /// <summary>
    /// Plays an <see cref="IntroTalk"/> over the intro as a Channel 13 radio caption. Follows the director's clock,
    /// so scrubbing or restarting the Timeline re-rolls the lines. Set Track, Rival and Car per race to reuse it
    /// for any race intro.
    /// </summary>
    [ExecuteAlways]
    public sealed class StoryIntroRadio : MonoBehaviour
    {
        public PlayableDirector director;
        public IntroTalk talk;

        [Header("Filled into {TRACK}, {RIVAL}, {CAR}")]
        public string track = "County Line";
        public string rival = "VEX";
        public string car = "Nemean";

        [Header("Screen")]
        public CanvasGroup group;
        public TMP_Text speakerLabel;
        public TMP_Text body;
        [Tooltip("Letters per second while a line types out.")]
        public float typeSpeed = 42f;

        [Header("Sound")]
        public AudioSource radio;
        public AudioClip keyIn;
        [Range(0f, 1f)] public float keyInVolume = .35f;

        int[] picks;
        int current = -1, fired = -1;
        float lastTime = -1f;
        string shown = "";

        void OnEnable() => Roll();

        /// <summary>Pick a fresh random line for every beat.</summary>
        public void Roll()
        {
            fired = current = -1;
            if (talk == null) return;
            picks = new int[talk.beats.Count];
            for (int i = 0; i < picks.Length; i++)
                picks[i] = talk.beats[i].pool.Count > 0 ? Random.Range(0, talk.beats[i].pool.Count) : -1;
        }

        void Update()
        {
            if (director == null || talk == null || group == null) return;
            if (picks == null || picks.Length != talk.beats.Count) Roll();
            float t = (float)director.time;
            if (t < lastTime - .25f) Roll(); // restarted or scrubbed back
            lastTime = t;

            int beat = -1;
            for (int i = 0; i < talk.beats.Count; i++) if (t >= talk.beats[i].at && picks[i] >= 0) beat = i;
            if (beat < 0) { group.alpha = 0f; return; }

            var b = talk.beats[beat];
            var line = b.pool[picks[beat]];
            string text = Fill(line.text);
            float since = t - b.at;
            float typed = text.Length / Mathf.Max(1f, typeSpeed);
            float end = Mathf.Max(typed, line.voice != null ? line.voice.length : 0f) + b.hold;

            if (beat != current)
            {
                current = beat;
                speakerLabel.text = "<color=#FF5A3C>●</color> " + line.speaker + "  <color=#F0A060>· CH13 LIVE</color>";
            }
            if (beat != fired && Application.isPlaying && since < .5f)
            {
                fired = beat;
                if (radio != null)
                {
                    if (keyIn != null) radio.PlayOneShot(keyIn, keyInVolume);
                    if (line.voice != null) radio.PlayOneShot(line.voice);
                }
            }

            int letters = Mathf.Clamp(Mathf.FloorToInt(since * typeSpeed), 0, text.Length);
            if (text != shown) { shown = text; body.text = text; }
            body.maxVisibleCharacters = letters; // reveal in place, so the line never slides while it types
            float fadeIn = Mathf.Clamp01(since / .15f), fadeOut = Mathf.Clamp01((end - since) / .35f);
            group.alpha = Mathf.Min(fadeIn, fadeOut);
        }

        string Fill(string s) => s.Replace("{TRACK}", track).Replace("{RIVAL}", rival).Replace("{CAR}", car);
    }
}
