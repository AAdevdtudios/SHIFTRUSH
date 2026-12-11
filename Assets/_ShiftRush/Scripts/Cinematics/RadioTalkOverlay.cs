using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShiftRush.Cinematics
{
    /// <summary>
    /// Slim on the Channel 13 radio, anywhere in the game: builds its own screen caption, plays an
    /// <see cref="IntroTalk"/> on its own clock (beat times are seconds from <see cref="Play"/>), one random line per
    /// beat, then removes itself. Used over the story lift-off before every story race.
    /// </summary>
    public sealed class RadioTalkOverlay : MonoBehaviour
    {
        IntroTalk talk;
        string track, rival, car;
        int[] picks;
        float clock, stopFade = -1f;
        int fired = -1;
        CanvasGroup group;
        TMP_Text speaker, body;
        AudioSource radio;
        AudioClip keyIn;

        /// <param name="persist">Keep talking through scene loads (the menu to the race).</param>
        public static RadioTalkOverlay Play(IntroTalk talk, string track, string rival, string car, bool persist = false, AudioClip keyIn = null)
        {
            if (talk == null || talk.beats.Count == 0) return null;
            var go = new GameObject("Radio Talk");
            var o = go.AddComponent<RadioTalkOverlay>();
            o.talk = talk; o.track = track ?? ""; o.rival = rival ?? ""; o.car = car ?? ""; o.keyIn = keyIn;
            o.Build();
            if (persist) DontDestroyOnLoad(go);
            return o;
        }

        /// <summary>Fade out and remove (on skip, or when the ride ends).</summary>
        public void Stop() { if (stopFade < 0f) stopFade = group != null ? group.alpha : 0f; }

        void Build()
        {
            picks = new int[talk.beats.Count];
            for (int i = 0; i < picks.Length; i++)
                picks[i] = talk.beats[i].pool.Count > 0 ? Random.Range(0, talk.beats[i].pool.Count) : -1;

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = .5f;

            var box = new GameObject("Caption", typeof(RectTransform)).GetComponent<RectTransform>();
            box.SetParent(transform, false);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(.5f, 0f);
            box.anchoredPosition = new Vector2(0f, 150f);
            box.sizeDelta = new Vector2(1500f, 110f);
            group = box.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
            var shade = new GameObject("Shade", typeof(RectTransform)).AddComponent<Image>();
            shade.rectTransform.SetParent(box, false);
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = new Vector2(150f, -14f); shade.rectTransform.offsetMax = new Vector2(-150f, 10f);
            shade.color = new Color(.03f, .02f, .05f, .6f); shade.raycastTarget = false;
            speaker = Label(box, "Speaker", 24f, TextAlignmentOptions.Top, 8f);
            speaker.color = new Color(.96f, .94f, .9f, .85f);
            body = Label(box, "Line", 38f, TextAlignmentOptions.Bottom, 1f);
            body.fontStyle = FontStyles.Italic;

            radio = gameObject.AddComponent<AudioSource>();
            radio.playOnAwake = false; radio.spatialBlend = 0f; radio.ignoreListenerPause = true;
            gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 450f;
            gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3800f;
        }

        static TMP_Text Label(RectTransform parent, string name, float size, TextAlignmentOptions align, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = size; t.alignment = align; t.characterSpacing = spacing;
            t.color = new Color(.96f, .94f, .9f); t.raycastTarget = false; t.enableWordWrapping = false;
            var r = t.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return t;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (stopFade >= 0f)
            {
                stopFade = Mathf.MoveTowards(stopFade, 0f, dt / .25f);
                group.alpha = stopFade;
                if (stopFade <= 0f) Destroy(gameObject);
                return;
            }
            clock += dt;

            int beat = -1;
            for (int i = 0; i < talk.beats.Count; i++) if (clock >= talk.beats[i].at && picks[i] >= 0) beat = i;
            if (beat < 0) { group.alpha = 0f; return; }

            var b = talk.beats[beat];
            var line = b.pool[picks[beat]];
            string text = line.text.Replace("{TRACK}", track).Replace("{RIVAL}", rival).Replace("{CAR}", car);
            float since = clock - b.at;
            float typeSpeed = 42f;
            float end = Mathf.Max(text.Length / typeSpeed, line.voice != null ? line.voice.length : 0f) + b.hold;

            if (beat != fired)
            {
                fired = beat;
                speaker.text = "<color=#FF5A3C>●</color> " + line.speaker + "  <color=#F0A060>· CH13 LIVE</color>";
                body.text = text;
                if (keyIn != null) radio.PlayOneShot(keyIn, .35f);
                if (line.voice != null) radio.PlayOneShot(line.voice);
            }
            body.maxVisibleCharacters = Mathf.Clamp(Mathf.FloorToInt(since * typeSpeed), 0, text.Length);
            group.alpha = Mathf.Min(Mathf.Clamp01(since / .15f), Mathf.Clamp01((end - since) / .35f));

            if (beat == talk.beats.Count - 1 && since > end + .5f) Destroy(gameObject);
        }
    }
}
