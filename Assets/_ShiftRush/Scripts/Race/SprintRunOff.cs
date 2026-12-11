using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShiftRush.Race
{
    /// <summary>
    /// After the finish of a sprint (A to B) every car pulls up in its own parking spot in the run-off: a lane and a
    /// row picked by finishing order, braked hard enough to stop well before the end of the road. Without it the
    /// finishers braked in the same lane, ran out of road, piled into the end wall and each other, and the jammed
    /// pile blew apart (cars thrown at thousands of km/h). Circuits are untouched (they do a cool-down lap).
    /// </summary>
    public class SprintRunOff : MonoBehaviour
    {
        const float RowGap = 24f;
        static readonly float[] Lanes = { -0.55f, 0.55f, -0.18f, 0.18f };
        static SprintRunOff current;

        RaceManager race;
        float finishD = -1f, room;
        readonly Dictionary<RaceManager.Racer, int> slots = new Dictionary<RaceManager.Racer, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) TryStart(); };
            TryStart();
        }

        static void TryStart()
        {
            if (current != null || Object.FindFirstObjectByType<RaceLine>() == null) return;
            new GameObject("Sprint Run-off").AddComponent<SprintRunOff>();
        }

        void Awake() { current = this; }
        void OnDestroy() { if (current == this) current = null; }

        /// <summary>
        /// The lateral offset (metres from the line's centre) a finished rival should steer to in a sprint, or NaN
        /// when it should drive as normal.
        /// </summary>
        public static float ParkLane(RaceManager.Racer r)
        {
            if (current == null || r == null || !r.finished || r.eliminated) return float.NaN;
            var line = current.race != null ? current.race.Line : null;
            if (line == null || !line.pointToPoint) return float.NaN;
            int slot = current.Slot(r);
            return Lanes[slot % Lanes.Length] * line.halfWidth;
        }

        int Slot(RaceManager.Racer r)
        {
            if (slots.TryGetValue(r, out int s)) return s;
            s = slots.Count; // finishing order: the first car to finish takes the first spot
            slots[r] = s;
            return s;
        }

        void FixedUpdate()
        {
            if (race == null) race = RaceManager.Current;
            var line = race != null ? race.Line : null;
            if (line == null || !line.pointToPoint || line.gates == null || line.gates.Length == 0) return;
            if (finishD < 0f)
            {
                finishD = line.distances[line.Nearest(line.gates[line.gates.Length - 1].position)];
                room = Mathf.Max(40f, line.length - finishD);
            }
            float dt = Time.fixedDeltaTime;
            foreach (var r in race.Racers)
            {
                if (!r.finished || r.eliminated || r.vehicle == null || r.vehicle.Body == null) continue;
                var body = r.vehicle.Body;
                if (body.isKinematic) continue;
                int slot = Slot(r);
                int row = slot / Lanes.Length;
                // Stop point: three quarters into the run-off, each row further back than the one before it.
                float stopAt = finishD + Mathf.Max(20f, room * 0.72f - row * RowGap);
                float d = line.distances[line.Nearest(r.vehicle.Transform.position)];
                float left = Mathf.Max(2f, stopAt - d);
                Vector3 v = body.linearVelocity;
                Vector3 flat = new Vector3(v.x, 0f, v.z);
                float speed = flat.magnitude;
                if (speed < 0.05f) continue;
                // The deceleration that stops it exactly at its spot (never less than a firm brake, capped at ~2.4 g).
                float decel = Mathf.Clamp(speed * speed / (2f * left), 6f, 24f);
                float next = Mathf.Max(0f, speed - decel * dt);
                body.linearVelocity = flat * (next / speed) + Vector3.up * v.y;
                if (next <= 0f) body.angularVelocity = new Vector3(body.angularVelocity.x, 0f, body.angularVelocity.z);
            }
        }
    }
}
