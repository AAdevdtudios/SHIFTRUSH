using ShiftRush.Weather;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    internal sealed class EventWeatherIcon : VisualElement
    {
        string glyph;

        internal EventWeatherIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("weather-glyph");
            generateVisualContent += Draw;
        }

        internal void SetWeather(WeatherPreset preset)
        {
            string next = preset?.id switch
            {
                "day" or "dusk" or "goldenhour" or "night" or "rain" or "storm" => preset.id,
                _ when preset == null => "default",
                _ when preset.precipitation != null || preset.rainHiss => "rain",
                _ when preset.nightLights => "night",
                _ => "day"
            };
            if (glyph == next) return;
            glyph = next;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            float scale = Mathf.Min(contentRect.width, contentRect.height) / 32f;
            if (scale <= 0f) return;

            var pen = context.painter2D;
            pen.strokeColor = new Color32(255, 225, 180, 255);
            pen.lineWidth = 2f * scale;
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

            void Arc(float x, float y, float radius, float start, float end)
            {
                pen.BeginPath();
                pen.Arc(At(x, y), radius * scale, start, end);
                pen.Stroke();
            }

            switch (glyph)
            {
                case "day":
                    Arc(16, 16, 6, 0, 360);
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * Mathf.PI / 4f;
                        var ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * scale;
                        Line(contentRect.center + ray * 9, contentRect.center + ray * 13);
                    }
                    break;
                case "dusk":
                case "goldenhour":
                    Arc(16, 20, 7, 180, 360);
                    Line(At(3, 20), At(29, 20));
                    Line(At(8, 25), At(24, 25));
                    if (glyph == "goldenhour")
                    {
                        Line(At(16, 5), At(16, 9));
                        Line(At(5, 10), At(8, 13));
                        Line(At(27, 10), At(24, 13));
                    }
                    break;
                case "night":
                    Line(At(16, 4), At(11, 5), At(7, 9), At(5, 15), At(6, 21),
                        At(10, 25), At(16, 27), At(22, 25), At(26, 21), At(20, 21),
                        At(15, 18), At(13, 13), At(13, 8), At(16, 4));
                    Line(At(23, 6), At(23, 12));
                    Line(At(20, 9), At(26, 9));
                    break;
                case "rain":
                case "storm":
                    pen.strokeColor = new Color32(162, 226, 244, 255);
                    Line(At(8, 18), At(5, 17), At(4, 14), At(5, 11), At(9, 10),
                        At(11, 6), At(16, 4), At(21, 6), At(23, 10), At(27, 11),
                        At(28, 14), At(27, 17), At(24, 18), At(8, 18));
                    if (glyph == "storm")
                        Line(At(17, 20), At(13, 25), At(19, 25), At(15, 30));
                    else
                        for (int x = 10; x <= 22; x += 6) Line(At(x, 22), At(x - 3, 28));
                    break;
                default:
                    Arc(16, 16, 11, 0, 360);
                    Line(At(18, 10), At(20, 12), At(20, 15), At(16, 17), At(16, 19));
                    Line(At(16, 23), At(16, 24));
                    break;
            }
        }
    }
}
