using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    /// <summary>The six garage ratings in a compact hexagon.</summary>
    sealed class CarStatChart : VisualElement
    {
        static readonly string[] StatNames = { "Speed", "Acceleration", "Handling", "Boost", "Toughness", "Shove" };
        static readonly Color Track = new Color32(100, 116, 83, 255);
        static readonly Color Accent = new Color32(219, 251, 86, 255);
        readonly float[] scores;

        public CarStatChart(float[] scores)
        {
            this.scores = scores;
            AddToClassList("sf-chart-content");
            pickingMode = PickingMode.Ignore;
            for (int i = 0; i < StatNames.Length; i++)
            {
                var value = new Label(StatNames[i] + " " + Mathf.RoundToInt(scores[i] * 10f));
                value.pickingMode = PickingMode.Ignore;
                value.AddToClassList("sf-chart-key");
                value.AddToClassList("sf-stat-" + i);
                Add(value);
            }
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            var centre = contentRect.center;
            var radius = Mathf.Min(contentRect.width * .25f, contentRect.height * .36f);
            if (radius <= 0f) return;
            var painter = context.painter2D;
            painter.strokeColor = Track;
            painter.lineWidth = 1f;
            for (int step = 1; step <= 4; step++)
            {
                Path(painter, centre, radius * step / 4f, null);
                painter.Stroke();
            }
            for (int i = 0; i < StatNames.Length; i++)
            {
                painter.BeginPath();
                painter.MoveTo(centre);
                painter.LineTo(centre + Spoke(i) * radius);
                painter.Stroke();
            }
            Path(painter, centre, radius, scores);
            painter.fillColor = new Color(Accent.r, Accent.g, Accent.b, .22f);
            painter.Fill();
            painter.strokeColor = Accent;
            painter.lineWidth = 2f;
            painter.Stroke();
        }

        static Vector2 Spoke(int i)
        {
            float angle = (i * 60f - 90f) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        static void Path(Painter2D painter, Vector2 centre, float radius, float[] values)
        {
            painter.BeginPath();
            for (int i = 0; i < StatNames.Length; i++)
            {
                var point = centre + Spoke(i) * radius * (values == null ? 1f : Mathf.Clamp01(values[i]));
                if (i == 0) painter.MoveTo(point); else painter.LineTo(point);
            }
            painter.ClosePath();
        }
    }
}
