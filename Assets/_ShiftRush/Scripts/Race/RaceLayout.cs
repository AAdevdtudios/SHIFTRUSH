using System.Collections.Generic;
using ShiftRush.Core;
using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>
    /// The ROUTE choice on the track board, so players never learn one layout by heart. Rewrites the scene's
    /// RaceLine before anything reads it (RaceLine.Awake): Reverse drives the circuit the other way (a sprint runs
    /// B to A), New Start begins a circuit from a straight on the far side. Gates are rebuilt, the start line (and a
    /// sprint's finish gantry) move with it. Shortcuts stand down on a changed route; SHIFT ramps too when reversed.
    /// </summary>
    public static class RaceLayout
    {
        const float GateSpacing = 160f, GridRoom = 130f, RunOff = 220f;

        public static void Apply(RaceLine line)
        {
            if (line == null || line.points == null || line.points.Length < 8) return;
            var route = QuickRaceRules.Route(line.gameObject.scene.name);
            if (route == RaceRoute.Standard || route == RaceRoute.Random) return;
            bool reverse = route == RaceRoute.Reverse || line.pointToPoint; // a sprint has no "new start": it runs B to A
            var old = line.points; int n = old.Length;
            RaceLine.Gate? oldFinish = line.pointToPoint && line.gates != null && line.gates.Length > 0 ? line.gates[line.gates.Length - 1] : (RaceLine.Gate?)null;
            float half = line.gates != null && line.gates.Length > 0 ? line.gates[0].halfWidth : line.halfWidth + 4f;
            var pts = new Vector3[n];
            if (line.pointToPoint) for (int k = 0; k < n; k++) pts[k] = old[n - 1 - k];
            else if (reverse) for (int k = 0; k < n; k++) pts[k] = old[(n - k) % n];
            else
            {
                // New start: the straightest stretch roughly half a lap away.
                int best = n / 2; float bestV = 0f;
                for (int i = n / 3; i < 2 * n / 3; i++) { float v = line.CornerSpeed(i); if (v > bestV + 0.5f) { bestV = v; best = i; } }
                for (int k = 0; k < n; k++) pts[k] = old[(k + best) % n];
            }
            var dist = new float[n];
            for (int k = 1; k < n; k++) dist[k] = dist[k - 1] + Vector3.Distance(pts[k - 1], pts[k]);
            line.points = pts; line.distances = dist;
            line.length = line.pointToPoint ? dist[n - 1] : dist[n - 1] + Vector3.Distance(pts[n - 1], pts[0]);
            line.ResetCache();

            float from = line.pointToPoint ? GridRoom : 0f;
            float to = line.pointToPoint ? line.length - RunOff : line.length;
            line.startDistance = from;
            int count = Mathf.Max(4, Mathf.RoundToInt((to - from) / GateSpacing));
            var gates = new List<RaceLine.Gate>();
            for (int g = 0; g < count; g++) gates.Add(Gate(line, from + (to - from) * g / count, half));
            if (line.pointToPoint) gates.Add(Gate(line, to, half));
            line.gates = gates.ToArray();

            Move("StartLine", line, from);
            if (oldFinish.HasValue) Carry("Finish Gantry", oldFinish.Value, gates[gates.Count - 1]);
            foreach (var s in Object.FindObjectsByType<ShortcutPath>(FindObjectsSortMode.None)) s.gameObject.SetActive(false);
            if (reverse) foreach (var r in Object.FindObjectsByType<Shift.ShiftRamp>(FindObjectsSortMode.None)) r.gameObject.SetActive(false);
            Debug.Log("[ROUTE] " + line.gameObject.scene.name + ": " + (reverse ? "reverse" : "new start") + ", " + line.length.ToString("0") + " m, " + line.gates.Length + " gates");
        }

        static RaceLine.Gate Gate(RaceLine line, float d, float half)
        {
            int k = line.IndexAt(d);
            var f = line.Direction(k); f.y = 0f;
            return new RaceLine.Gate { position = line.PointAt(d), forward = f.normalized, halfWidth = half };
        }

        static void Move(string name, RaceLine line, float d)
        {
            var go = GameObject.Find(name);
            if (go == null) return;
            var p = line.PointAt(d); var f = line.Direction(line.IndexAt(d));
            go.transform.SetPositionAndRotation(new Vector3(p.x, go.transform.position.y, p.z), Quaternion.LookRotation(f, Vector3.up));
        }

        /// <summary>Moves a whole set piece built around one gate so it sits the same way round another gate.</summary>
        static void Carry(string name, RaceLine.Gate from, RaceLine.Gate to)
        {
            var go = GameObject.Find(name);
            if (go == null) return;
            var a = Matrix4x4.TRS(from.position, Quaternion.LookRotation(from.forward, Vector3.up), Vector3.one);
            var b = Matrix4x4.TRS(to.position, Quaternion.LookRotation(to.forward, Vector3.up), Vector3.one);
            var m = b * a.inverse;
            var t = go.transform;
            t.SetPositionAndRotation(m.MultiplyPoint3x4(t.position), m.rotation * t.rotation);
        }
    }
}
