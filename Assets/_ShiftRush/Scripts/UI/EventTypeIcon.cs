using ShiftRush.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    /// <summary>
    /// Line icon for one Event Board tile, drawn in code so it follows the theme colour.
    /// The stroke uses the element's text colour, so USS decides it (cream on dark tiles, ink on the lime pick).
    /// To change an icon, edit its case in Draw. Coordinates are on a 32 by 32 grid.
    /// </summary>
    internal sealed class EventTypeIcon : VisualElement
    {
        RaceEventType type;

        internal EventTypeIcon(RaceEventType type)
        {
            this.type = type;
            pickingMode = PickingMode.Ignore;
            AddToClassList("sf-event-icon");
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        void Draw(MeshGenerationContext context)
        {
            float scale = Mathf.Min(contentRect.width, contentRect.height) / 32f;
            if (scale <= 0f) return;
            var ink = resolvedStyle.color;
            var pen = context.painter2D;
            pen.strokeColor = ink;
            pen.fillColor = ink;
            pen.lineWidth = 2.2f * scale;
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            Vector2 At(float x, float y) => contentRect.center + new Vector2(x - 16f, y - 16f) * scale;

            void Line(params Vector2[] points)
            {
                pen.BeginPath();
                pen.MoveTo(points[0]);
                for (int i = 1; i < points.Length; i++) pen.LineTo(points[i]);
                pen.Stroke();
            }
            void Shape(bool fill, params Vector2[] points)
            {
                pen.BeginPath();
                pen.MoveTo(points[0]);
                for (int i = 1; i < points.Length; i++) pen.LineTo(points[i]);
                pen.ClosePath();
                if (fill) pen.Fill(); else pen.Stroke();
            }
            void Arc(float x, float y, float radius, float start, float end)
            {
                pen.BeginPath();
                pen.Arc(At(x, y), radius * scale, start, end);
                pen.Stroke();
            }
            void Dot(float x, float y, float radius)
            {
                pen.BeginPath();
                pen.Arc(At(x, y), radius * scale, 0, 360);
                pen.Fill();
            }

            switch (type)
            {
                case RaceEventType.Race: // chequered flag
                    Line(At(7, 29), At(7, 4));
                    Shape(false, At(7, 5), At(27, 5), At(27, 18), At(7, 18));
                    Shape(true, At(7, 5), At(12, 5), At(12, 11.5f), At(7, 11.5f));
                    Shape(true, At(17, 5), At(22, 5), At(22, 11.5f), At(17, 11.5f));
                    Shape(true, At(12, 11.5f), At(17, 11.5f), At(17, 18), At(12, 18));
                    Shape(true, At(22, 11.5f), At(27, 11.5f), At(27, 18), At(22, 18));
                    break;
                case RaceEventType.TimeTrial: // stopwatch
                    Arc(16, 18, 10, 0, 360);
                    Line(At(13, 4), At(19, 4));
                    Line(At(16, 4), At(16, 8));
                    Line(At(24, 8), At(26, 6));
                    Line(At(16, 18), At(16, 12));
                    Line(At(16, 18), At(20, 21));
                    break;
                case RaceEventType.SignalLoss: // broadcast waves with a cut
                    Dot(16, 22, 2.2f);
                    Arc(16, 22, 7, 220, 320);
                    Arc(16, 22, 13, 220, 320);
                    Line(At(6, 6), At(26, 28));
                    break;
                case RaceEventType.SmokeShow: // drift smoke
                    Arc(10, 20, 5, 90, 300);
                    Arc(17, 15, 6, 170, 360);
                    Arc(24, 20, 5, 240, 450);
                    Line(At(5, 25), At(29, 25));
                    Line(At(9, 29), At(23, 29));
                    break;
                case RaceEventType.Analog: // tyre
                    Arc(16, 16, 12, 0, 360);
                    Arc(16, 16, 5, 0, 360);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * Mathf.PI / 5f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        Line(contentRect.center + d * 8.5f * scale, contentRect.center + d * 12f * scale);
                    }
                    break;
                case RaceEventType.RatingsWar: // ratings bars
                    Line(At(4, 28), At(28, 28));
                    Shape(true, At(6, 28), At(11, 28), At(11, 20), At(6, 20));
                    Shape(true, At(13.5f, 28), At(18.5f, 28), At(18.5f, 14), At(13.5f, 14));
                    Shape(true, At(21, 28), At(26, 28), At(26, 7), At(21, 7));
                    Line(At(5, 13), At(12, 7), At(17, 9), At(25, 3));
                    break;
                case RaceEventType.Bounty: // crosshair
                    Arc(16, 16, 10, 0, 360);
                    Line(At(16, 2), At(16, 9));
                    Line(At(16, 23), At(16, 30));
                    Line(At(2, 16), At(9, 16));
                    Line(At(23, 16), At(30, 16));
                    Dot(16, 16, 2.4f);
                    break;
                case RaceEventType.Courier: // parcel
                    Shape(false, At(16, 4), At(28, 10), At(16, 16), At(4, 10));
                    Line(At(4, 10), At(4, 23), At(16, 29), At(28, 23), At(28, 10));
                    Line(At(16, 16), At(16, 29));
                    Line(At(10, 7), At(22, 13), At(22, 18));
                    break;
                case RaceEventType.HeatRun: // flame
                    pen.BeginPath();
                    pen.MoveTo(At(16, 3));
                    pen.BezierCurveTo(At(19, 10), At(26, 13), At(25, 21));
                    pen.BezierCurveTo(At(24, 27), At(20, 29), At(16, 29));
                    pen.BezierCurveTo(At(11, 29), At(7, 26), At(7, 21));
                    pen.BezierCurveTo(At(7, 15), At(12, 13), At(12, 8));
                    pen.BezierCurveTo(At(14, 10), At(15, 12), At(15, 14));
                    pen.BezierCurveTo(At(17, 11), At(17, 7), At(16, 3));
                    pen.Stroke();
                    pen.BeginPath();
                    pen.MoveTo(At(16, 18));
                    pen.BezierCurveTo(At(19, 21), At(20, 23), At(18.5f, 25.5f));
                    pen.BezierCurveTo(At(17, 27.5f), At(13, 27), At(13, 24));
                    pen.BezierCurveTo(At(13, 21.5f), At(15, 21), At(16, 18));
                    pen.Fill();
                    break;
                case RaceEventType.ShadowDuel: // two arrows meeting head on
                    Line(At(3, 11), At(17, 11));
                    Shape(true, At(17, 6.5f), At(23, 11), At(17, 15.5f));
                    Line(At(29, 21), At(15, 21));
                    Shape(true, At(15, 16.5f), At(9, 21), At(15, 25.5f));
                    break;
                case RaceEventType.PowerCut: // lightning bolt
                    Shape(true, At(19, 2), At(7, 18), At(15, 18), At(12, 30), At(25, 13), At(17, 13), At(21, 2));
                    break;
                case RaceEventType.Relay: // three cars handing over in a loop
                    Arc(16, 16, 11, 200, 340);
                    Line(At(22, 3.5f), At(26.5f, 9), At(20, 10));
                    Arc(16, 16, 11, 20, 160);
                    Line(At(10, 28.5f), At(5.5f, 23), At(12, 22));
                    Dot(10, 16, 2f);
                    Dot(16, 16, 2f);
                    Dot(22, 16, 2f);
                    break;
                case RaceEventType.ReverseGrid: // swap arrows
                    Line(At(5, 11), At(25, 11));
                    Line(At(20, 6), At(26, 11), At(20, 16));
                    Line(At(27, 21), At(7, 21));
                    Line(At(12, 16), At(6, 21), At(12, 26));
                    break;
            }
        }
    }
}
