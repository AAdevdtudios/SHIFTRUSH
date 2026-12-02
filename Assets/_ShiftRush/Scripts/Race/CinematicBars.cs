using ShiftRush.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShiftRush.Race
{
    /// <summary>
    /// The cinematic thin strip: thick ink bars slide in from the top and bottom and squeeze the view into a thin wide
    /// strip, with a hot pink edge and a small "CH 13 // LIVE" tag in the top bar, whenever <see cref="CinematicMoment"/> asks
    /// (the pre-race intro, a wreck, a big hit, the finish). Drawn above the race HUD, so the HUD at the screen edges is
    /// covered while the strip is up. Spawns itself on any race track.
    /// </summary>
    public class CinematicBars : MonoBehaviour
    {
        [Tooltip("How much of the screen height each bar covers at full strength (0.3 leaves a strip 40% tall).")]
        [Range(0.05f, 0.45f)] public float barFraction = 0.3f;

        RectTransform top, bottom;
        CanvasGroup tag;
        static readonly Color Ink = new Color32(8, 5, 16, 255);
        static readonly Color Pink = new Color32(255, 46, 136, 255);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (FindFirstObjectByType<RaceLine>() == null || FindFirstObjectByType<CinematicBars>() != null) return;
            new GameObject("Cinematic Bars").AddComponent<CinematicBars>();
        }

        void Awake()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500; // over every race HUD canvas, so the HUD at the edges is covered
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;

            top = Bar("Top", new Vector2(0f, 1f));
            bottom = Bar("Bottom", new Vector2(0f, 0f));

            // A small broadcast tag in the bottom bar.
            var t = new GameObject("Tag", typeof(RectTransform));
            t.transform.SetParent(top, false);
            var tr = (RectTransform)t.transform;
            tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(1f, 0f);
            tr.anchoredPosition = new Vector2(-48f, 22f); tr.sizeDelta = new Vector2(420f, 40f);
            tag = t.AddComponent<CanvasGroup>();
            var txt = t.AddComponent<TextMeshProUGUI>();
            var sk = SpectacleKit.Instance;
            if (sk != null && sk.bannerFont != null) txt.font = sk.bannerFont;
            txt.text = "<color=#FF2E88>●</color>  CH 13  //  LIVE";
            txt.fontSize = 26; txt.fontStyle = FontStyles.Italic | FontStyles.Bold;
            txt.alignment = TextAlignmentOptions.BottomRight; txt.color = new Color(0.98f, 0.97f, 0.94f, 0.9f);
            txt.characterSpacing = 4f; txt.raycastTarget = false;
        }

        RectTransform Bar(string name, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var r = (RectTransform)go.transform;
            r.anchorMin = new Vector2(0f, anchor.y); r.anchorMax = new Vector2(1f, anchor.y);
            r.pivot = new Vector2(0.5f, anchor.y);
            r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(0f, 0f);
            var img = go.AddComponent<Image>(); img.color = Ink; img.raycastTarget = false;

            // Hot pink edge on the side facing the strip.
            var e = new GameObject("Edge", typeof(RectTransform));
            e.transform.SetParent(r, false);
            var er = (RectTransform)e.transform;
            float inner = 1f - anchor.y;
            er.anchorMin = new Vector2(0f, inner); er.anchorMax = new Vector2(1f, inner);
            er.pivot = new Vector2(0.5f, inner); er.anchoredPosition = Vector2.zero; er.sizeDelta = new Vector2(0f, 4f);
            var ei = e.AddComponent<Image>(); ei.color = Pink; ei.raycastTarget = false;
            return r;
        }

        void LateUpdate()
        {
            float k = CinematicMoment.Strength;
            float h = k * barFraction * 1080f;
            top.sizeDelta = new Vector2(0f, h);
            bottom.sizeDelta = new Vector2(0f, h);
            top.gameObject.SetActive(h > 0.5f);
            bottom.gameObject.SetActive(h > 0.5f);
            tag.alpha = Mathf.Clamp01((k - 0.6f) / 0.4f);
        }
    }
}
