using ShiftRush.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.Race
{
    /// <summary>Plays one short stamp impact for each new race notice. Tuning lives in RaceNotices.uss.</summary>
    internal sealed class RaceNoticeStamp
    {
        static readonly CustomStyleProperty<float> Seconds = new("--stamp-seconds");
        static readonly CustomStyleProperty<float> Jiggle = new("--stamp-jiggle-degrees");
        static readonly CustomStyleProperty<float> Size = new("--stamp-scale");
        static readonly CustomStyleProperty<float> Lift = new("--stamp-lift");

        readonly VisualElement root;
        readonly Label title, detail;
        float duration = .24f, degrees = 1.65f, scale = 1.2f, lift = 12f;
        float started = float.NegativeInfinity;
        bool moving, visible;

        internal RaceNoticeStamp(VisualElement root)
        {
            this.root = root;
            title = root.Q<Label>(className: "flyer-title");
            detail = root.Q<Label>(className: "flyer-detail");
            root.RegisterCallback<CustomStyleResolvedEvent>(ReadTuning);
            root.style.display = DisplayStyle.None;
        }

        void ReadTuning(CustomStyleResolvedEvent evt)
        {
            if (evt.customStyle.TryGetValue(Seconds, out float seconds)) duration = Mathf.Max(.01f, seconds);
            if (evt.customStyle.TryGetValue(Jiggle, out float jiggle)) degrees = jiggle;
            if (evt.customStyle.TryGetValue(Size, out float size)) scale = Mathf.Max(.01f, size);
            if (evt.customStyle.TryGetValue(Lift, out float pixels)) lift = pixels;
        }

        internal void Draw(bool show, bool stamp, string headline, string subhead)
        {
            if (visible != show)
            {
                visible = show;
                root.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!show) return;

            title.text = headline;
            detail.text = subhead ?? "";
            detail.style.display = string.IsNullOrEmpty(subhead) ? DisplayStyle.None : DisplayStyle.Flex;
            if (stamp) started = Time.unscaledTime;

            float t = GameSettings.ReducedMotion ? 1f : Mathf.Clamp01((Time.unscaledTime - started) / duration);
            if (t >= 1f)
            {
                if (moving) Pose(1f, 0f, 0f, 1f);
                moving = false;
                return;
            }

            moving = true;
            float impact = 1f - Mathf.Clamp01(t * 3.4f);
            float jiggle = Mathf.Sin(t * Mathf.PI * 5f) * (1f - t) * (1f - t);
            Pose(1f + (scale - 1f) * impact, degrees * (jiggle - impact), -lift * impact, Mathf.Lerp(.72f, 1f, 1f - impact));
        }

        void Pose(float zoom, float angle, float y, float alpha)
        {
            root.style.scale = new Scale(new Vector3(zoom, zoom, 1f));
            root.style.rotate = new Rotate(Angle.Degrees(angle));
            root.style.translate = new Translate(0f, y, 0f);
            root.style.opacity = alpha;
        }
    }
}
