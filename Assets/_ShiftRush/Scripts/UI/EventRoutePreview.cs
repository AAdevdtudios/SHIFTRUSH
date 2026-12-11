using System;
using ShiftRush.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    /// <summary>Draws the Event Board route with a neutral trace on the track photo before the route is drawn.</summary>
    internal sealed class EventRoutePreview : VisualElement
    {
        [Serializable]
        sealed class Track
        {
            public string scene;
            public Vector2[] points;
        }

        [Serializable]
        sealed class Routes
        {
            public Track[] tracks;
        }

        static readonly Color Paper = new Color32(255, 241, 207, 255);
        static readonly Color Ink = new Color32(33, 19, 34, 255);
        readonly Track[] tracks;
        Vector2[] points;
        bool sprint;

        internal EventRoutePreview()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("event-route-trace");
            var data = Resources.Load<TextAsset>("IllegalPrint/EventRoutes");
            tracks = data != null ? JsonUtility.FromJson<Routes>(data.text)?.tracks : null;
            generateVisualContent += Draw;
        }

        internal bool SetTrack(RaceCatalog.Track track)
        {
            points = tracks == null ? null : Array.Find(tracks, t => t.scene == track.scene)?.points;
            sprint = track.sprint;
            MarkDirtyRepaint();
            return points != null && points.Length > 2;
        }

        void Draw(MeshGenerationContext context)
        {
            if (points == null || points.Length <= 2 || contentRect.width <= 1f || contentRect.height <= 1f) return;
            Vector2 min = points[0], max = min;
            foreach (var point in points)
            {
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }
            var span = max - min;
            float zoom = Mathf.Min(contentRect.width * .84f / Mathf.Max(span.x, 1f), contentRect.height * .84f / Mathf.Max(span.y, 1f));
            Vector2 At(int i) => contentRect.center + (points[i] - (min + max) * .5f) * zoom;

            var pen = context.painter2D;
            pen.lineJoin = LineJoin.Round;
            pen.lineCap = LineCap.Round;
            void Trace(Color color, float width)
            {
                pen.strokeColor = color;
                pen.lineWidth = width;
                pen.BeginPath();
                pen.MoveTo(At(0));
                for (int i = 1; i < points.Length; i++) pen.LineTo(At(i));
                if (!sprint) pen.ClosePath();
                pen.Stroke();
            }
            Trace(Ink, 13f);
            Trace(Paper, 5f);
        }
    }
}
