using System.Collections.Generic;
using ShiftRush.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShiftRush.Race
{
    /// <summary>
    /// Runs a race on the scene's <see cref="RaceLine"/>: holds the cars for a 3-2-1 countdown, counts laps when a
    /// car crosses every gate in order, times laps, keeps the best lap per track and ranks racers.
    /// Rivals are spawned onto the grid by <see cref="RaceGrid"/> and driven by <see cref="RivalDriver"/>.
    /// Uses scaled time, so the pause menu stops the clock.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class RaceManager : MonoBehaviour
    {
        public enum State { Countdown, Racing, Finished }

        public class Racer
        {
            public string name;
            public IVehicle vehicle;
            public bool isPlayer;
            public int lap = 1;                 // lap being driven, 1-based
            public int nextGate;                // gate that must be crossed next
            public bool started;                // crossed the start line once (standing start behind it)
            public float lapStartTime;
            public readonly List<float> lapTimes = new List<float>();
            public bool finished;
            public float finishTime;
            public int nearest;
            public float progress;              // metres into the current lap, for ranking
            public float[] sides;               // last signed distance to each gate plane
            public float wrongWayTime;
            public bool suspended;              // away in a SHIFT world: not tracked
            public Color color = Color.white;   // minimap dot
            public bool eliminated;             // knocked out by an event (Signal Loss, busted in a Heat Run)
            public float outAt;

            public float Score(float lapLength)
            {
                if (eliminated) return -1e9f + outAt; // out later ranks higher
                return finished ? 1e9f - finishTime : (lap - 1) * lapLength + progress;
            }
        }

        [SerializeField] float countdownStep = 1f;
        [SerializeField] float goHold = 0.8f;

        public static RaceManager Current { get; private set; }

        public RaceLine Line { get; private set; }
        public State CurrentState { get; private set; }
        public int TotalLaps { get; private set; } = 3;
        public float RaceTime { get { return CurrentState == State.Countdown ? 0f : (Player != null && Player.finished ? Player.finishTime : Time.time - startTime); } }
        public int CountdownNumber { get; private set; }  // 3, 2, 1, then 0 = GO

        /// <summary>
        /// While true the countdown waits (a story race's chopper drop is running). The drop ends it with
        /// <see cref="StartNow"/>: landing goes straight into the race, no 3-2-1.
        /// </summary>
        public bool HoldStart { get; set; }
        public bool ShowGo { get { return CurrentState == State.Racing && Time.time - startTime < goHold; } }
        public Racer Player { get; private set; }
        public readonly List<Racer> Racers = new List<Racer>();
        public float BestLap { get; private set; }
        internal float SprintFinishDistance => gateDistance != null && gateDistance.Length > 1
            ? gateDistance[gateDistance.Length - 1] : Line.length;

        public event System.Action<int> CountdownTick;      // 3,2,1,0(GO)
        public event System.Action<Racer, float, bool> LapCompleted; // racer, lap time, new best
        public event System.Action<Racer, int> GateCrossed;          // racer, gate index (splits)
        /// <summary>An event's own order for the final standings (Ratings War). Null = by race position.</summary>
        public System.Comparison<Racer> CustomOrder;

        void SortStandings()
        {
            if (CustomOrder != null && CurrentState == State.Finished) Racers.Sort(CustomOrder);
            else Racers.Sort((a, b) => b.Score(Line.length).CompareTo(a.Score(Line.length)));
        }

        /// <summary>Out of the race (Signal Loss, a Heat Run bust). A rival's car leaves the road; the player's race ends here.</summary>
        public void Eliminate(Racer r)
        {
            if (r == null || r.finished) return;
            r.eliminated = true; r.finished = true; r.outAt = Time.time; r.finishTime = Time.time - startTime;
            if (r.isPlayer) { r.vehicle.SetControllable(false); EndForPlayer(r); }
            else r.vehicle.Transform.gameObject.SetActive(false);
        }

        /// <summary>Finish a racer now, wherever it is (an event decided the race early: a duel won, last car on air).</summary>
        public void FinishNow(Racer r)
        {
            if (r == null || r.finished) return;
            r.finished = true; r.finishTime = Time.time - startTime;
            if (r.isPlayer) EndForPlayer(r);
        }

        void EndForPlayer(Racer r)
        {
            CurrentState = State.Finished;
            SortStandings(); // final standings now
            var log = new System.Text.StringBuilder("[RACE] Finish standings:");
            foreach (var o in Racers) log.Append(" " + PositionOf(o) + "." + o.name + (o.eliminated ? " out" : o.finished ? " " + FormatTime(o.finishTime) : " lap " + o.lap + " at " + o.progress.ToString("0") + " m, next gate " + o.nextGate));
            Debug.Log(log.ToString());
            CinematicMoment.Play(CinematicMoment.Reason.Finish, 3f);
            Finished?.Invoke(r);
            if (!r.eliminated) HandToAutopilot(r);
        }

        /// <summary>
        /// Past the line the AI takes the player's car for a cool-down run (a circuit keeps lapping slowly, a sprint
        /// pulls up), so the car doesn't just coast to a stop behind the results.
        /// </summary>
        void HandToAutopilot(Racer r)
        {
            var go = r.vehicle?.Transform != null ? r.vehicle.Transform.gameObject : null;
            var field = RivalField.Load();
            if (go == null || field == null || field.rivals.Count == 0 || go.GetComponent<RivalDriver>() != null) return;
            var raceField = Instantiate(field);
            var pilot = go.AddComponent<RivalDriver>();
            var who = field.rivals[0];
            pilot.Init(this, r, new RivalField.Rival
            {
                name = r.name, color = r.color, grip = who.grip, topSpeedKmh = who.topSpeedKmh,
                aggression = 0f, driftSkill = who.driftSkill, shortcutChance = 0f,
            }, raceField, 0f);
            r.vehicle.SetControllable(true);
        }
        public event System.Action<Racer> FinalLap;
        public event System.Action<Racer> Finished;

        float startTime, countdownStart;
        float[] gateDistance;
        string BestKey { get { return "SR_BestLap_" + SceneManager.GetActiveScene().name; } }

        void Awake()
        {
            Current = this;
            // The invisible track walls live on RCC's prop layer: cars bounce off them, but the chase camera
            // doesn't take them for an obstacle and jump in close when you scrape along one.
            var walls = GameObject.Find("Track Walls");
            int propLayer = LayerMask.NameToLayer("RCCP_Prop");
            if (walls != null && propLayer >= 0) foreach (var t in walls.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = propLayer;
            Line = GetComponent<RaceLine>();
            if (Line == null) Line = FindFirstObjectByType<RaceLine>();
            TotalLaps = Line != null && Line.pointToPoint ? 1 : ShiftRush.Core.QuickRaceRules.Laps(gameObject.scene.name, Line != null ? Line.laps : 3);
            BestLap = PlayerPrefs.GetFloat(BestKey, 0f);
            if (Line != null && Line.gates != null)
            {
                gateDistance = new float[Line.gates.Length];
                for (int g = 1; g < gateDistance.Length; g++) gateDistance[g] = Line.distances[Line.Nearest(Line.gates[g].position)];
            }
        }

        void OnDestroy() { if (Current == this) Current = null; }

        void OnEnable() { ShiftRush.Vehicles.VehicleReset.Respawned += OnRespawned; }
        void OnDisable() { ShiftRush.Vehicles.VehicleReset.Respawned -= OnRespawned; }

        Racer Find(IVehicle v) { return Racers.Find(o => o.vehicle == v); }

        /// <summary>Metres along the lap where the line starts the next lap's checkpoints (the first gate after the finish).</summary>
        float LapStartWindow { get { return gateDistance != null && gateDistance.Length > 1 ? gateDistance[1] : Line.length * 0.5f; } }

        /// <summary>
        /// Where a reset may put this car (metres along the lap). A car still heading for the finish line can't be
        /// dropped past it, which would skip the lap and rank it a lap down: it goes just behind the line instead.
        /// </summary>
        public float RespawnDistance(IVehicle v, float d, out bool held)
        {
            held = false;
            var r = Find(v);
            if (r == null || r.finished || r.suspended || Line == null || r.nextGate != 0) return d;
            if (Line.pointToPoint) return d; // a sprint has no lap start to hold back from (it sent cars to the far end)
            if (Mathf.Repeat(d, Line.length) >= LapStartWindow) return d;
            held = true;
            return Line.length - 12f;
        }

        /// <summary>A car was put back on the circuit: follow it from the new spot without counting or missing a gate.</summary>
        void OnRespawned(ShiftRush.Vehicles.VehicleReset reset)
        {
            if (Line == null || Line.gates == null) return;
            Racer r = null;
            foreach (var o in Racers) if (o.vehicle != null && o.vehicle.Transform == reset.transform) { r = o; break; }
            if (r == null || r.finished || r.suspended) return;
            Vector3 p = r.vehicle.Transform.position;
            r.nearest = reset.LineIndex >= 0 ? reset.LineIndex : Line.Nearest(p);
            float d = Line.distances[r.nearest];
            // Checkpoints between where it left the road and where it came back count (like a SHIFT return);
            // the finish line never does, RespawnDistance keeps the car behind it.
            if (r.started && gateDistance != null)
                for (int guard = 0; guard < gateDistance.Length && r.nextGate != 0 && gateDistance[r.nextGate] <= d; guard++)
                    r.nextGate = (r.nextGate + 1) % gateDistance.Length;
            for (int g = 0; g < r.sides.Length; g++) r.sides[g] = Side(Line.gates[g], p);
            r.wrongWayTime = 0f;
        }

        void Start()
        {
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb is IVehicle v) { AddRacer(v, "YOU", true); break; }
            RaceGrid.Fill(this, Player); // grid slots and the rivals
            // With a full field there are more car sounds than voices: when Unity has to drop some, never the
            // player's engine. Lower number = higher priority.
            foreach (var r in Racers)
                foreach (var src in r.vehicle.Transform.GetComponentsInChildren<AudioSource>(true))
                    src.priority = r.isPlayer ? 16 : 200;
            CurrentState = State.Countdown;
            CinematicMoment.Play(CinematicMoment.Reason.Intro, 2.5f);
            countdownStart = Time.time;
            CountdownNumber = -1;
        }

        /// <summary>Registers a car in the race (the player, or later an AI opponent).</summary>
        /// <summary>The player's car was replaced mid-race (a Relay hand-over): old car, new car.</summary>
        public event System.Action<IVehicle, IVehicle> PlayerVehicleChanged;

        /// <summary>Puts the player in a new car in the same race slot (same lap, gates and progress).</summary>
        public void ReplacePlayerVehicle(IVehicle vehicle)
        {
            if (Player == null || vehicle == null) return;
            var old = Player.vehicle;
            Player.vehicle = vehicle;
            if (CurrentState == State.Countdown) vehicle.SetControllable(false);
            PlayerVehicleChanged?.Invoke(old, vehicle);
        }

        public Racer AddRacer(IVehicle vehicle, string displayName, bool isPlayer)
        {
            var r = new Racer { name = displayName, vehicle = vehicle, isPlayer = isPlayer };
            if (Line != null && Line.gates != null)
            {
                r.sides = new float[Line.gates.Length];
                for (int g = 0; g < r.sides.Length; g++) r.sides[g] = Side(Line.gates[g], vehicle.Transform.position);
            }
            Racers.Add(r);
            if (isPlayer) Player = r;
            // Nitro is earned from SHIFT ramps in a race: start empty, no regeneration.
            if (vehicle is INitroTank tank) { tank.SetRegeneration(false); tank.SetNitro(0f); }
            if (CurrentState == State.Countdown) vehicle.SetControllable(false);
            return r;
        }

        void Update()
        {
            if (Line == null || Line.gates == null || Line.gates.Length == 0) return;

            if (CurrentState == State.Countdown)
            {
                if (HoldStart) { countdownStart = Time.time; return; }
                foreach (var r in Racers) r.vehicle.SetControllable(false);
                int n = 3 - Mathf.FloorToInt((Time.time - countdownStart - 0.6f) / countdownStep);
                if (Time.time - countdownStart < 0.6f) n = 4; // a breath before "3"
                if (n <= 3 && n != CountdownNumber && n > 0) { CountdownNumber = n; CountdownTick?.Invoke(n); }
                if (n <= 0)
                {
                    CountdownNumber = 0;
                    CurrentState = State.Racing;
                    startTime = Time.time;
                    foreach (var r in Racers) { r.vehicle.SetControllable(true); r.lapStartTime = startTime; }
                    CountdownTick?.Invoke(0);
                }
                return;
            }

            foreach (var r in Racers.ToArray()) Track(r); // a finish re-sorts the list mid-loop
            SortStandings();
        }

        /// <summary>Skips the countdown and starts the race now. Cars the caller still holds stay held: it frees them itself.</summary>
        public void StartNow(System.Func<Racer, bool> freeNow = null)
        {
            if (CurrentState != State.Countdown) return;
            HoldStart = false;
            CountdownNumber = 0;
            CurrentState = State.Racing;
            startTime = Time.time;
            foreach (var r in Racers) { r.lapStartTime = startTime; if (freeNow == null || freeNow(r)) r.vehicle.SetControllable(true); }
            CountdownTick?.Invoke(0);
        }

        /// <summary>Stop tracking a racer while it is away (SHIFT world); on return, pick up where it reappears,
        /// counting any checkpoints between where it left and where it came back.</summary>
        public void SetSuspended(Racer r, bool on)
        {
            if (r == null) return;
            r.suspended = on;
            if (on || Line == null) return;
            Vector3 p = r.vehicle.Transform.position;
            r.nearest = Line.Nearest(p);
            float d = Line.distances[r.nearest];
            if (r.started && gateDistance != null)
                for (int guard = 0; guard < gateDistance.Length && r.nextGate != 0 && gateDistance[r.nextGate] <= d; guard++)
                    r.nextGate = (r.nextGate + 1) % gateDistance.Length;
            for (int g = 0; g < r.sides.Length; g++) r.sides[g] = Side(Line.gates[g], p);
            r.wrongWayTime = 0f;
        }

        public int PositionOf(Racer r) { return Racers.IndexOf(r) + 1; }

        /// <summary>
        /// Puts a racer back on the circuit so it is running in a given position (1 = leading): just ahead of the
        /// car that should be behind it, beside the road's centre on the side away from nearby cars, at a speed.
        /// Never further back along the track than where the racer left from (a leader keeps its gap).
        /// Lap, checkpoints and progress follow the new spot. Ends a SHIFT world's suspension. False when there's
        /// nobody to place against (the caller then puts the car back where it left).
        /// </summary>
        public bool PlaceAtPosition(Racer r, int position, float speedKmh)
        {
            if (r == null || Line == null || Line.points == null) return false;
            float len = Line.length;
            var running = new List<Racer>();
            int finishedAhead = 0;
            foreach (var o in Racers)
            {
                if (o == r) continue;
                if (o.finished) finishedAhead++; else running.Add(o);
            }
            if (running.Count == 0) return false;
            running.Sort((a, b) => b.Score(len).CompareTo(a.Score(len)));

            // Cars that must stay ahead of us, among those still racing.
            int ahead = Mathf.Clamp(position - 1 - finishedAhead, 0, running.Count);
            float target;
            if (ahead == 0) target = running[0].Score(len) + 25f;
            else if (ahead >= running.Count) target = running[running.Count - 1].Score(len) - 22f;
            else
            {
                float front = running[ahead - 1].Score(len), back = running[ahead].Score(len);
                target = Mathf.Min(back + 25f, (front + back) * 0.5f);
            }
            // Never back down the road from where this racer left (it is suspended, so its score is still the
            // spot it jumped from): a big lead stays a big lead. It comes back at least past its own jump.
            target = Mathf.Max(target, r.Score(len) + 40f);
            target = Mathf.Clamp(target, 10f, TotalLaps * len - 80f);

            // Not on top of a SHIFT ramp (it would launch the car again).
            foreach (var ramp in FindObjectsByType<Shift.ShiftRamp>(FindObjectsSortMode.None))
            {
                float rd = Line.distances[Line.Nearest(ramp.transform.position)];
                float rel = Mathf.Repeat(target - rd + 20f, len);
                if (rel < 60f) target += 60f - rel;
            }

            int lap = Mathf.FloorToInt(target / len) + 1;
            float d = target - (lap - 1) * len;
            int i = Line.IndexAt(d);

            // Lane: away from whoever is closest to the spot.
            float lateral = 0f, closest = 30f;
            Vector3 centre = Line.PointAt(d);
            foreach (var o in Racers)
            {
                if (o == r) continue;
                var op = o.vehicle.Transform.position;
                float dist = Vector3.Distance(op, centre);
                if (dist < closest) { closest = dist; lateral = -Mathf.Sign(Line.Lateral(op, i)) * 5f; }
            }
            Vector3 pos = centre + Line.Right(i) * lateral;
            float best = float.MinValue;
            foreach (var hit in Physics.RaycastAll(pos + Vector3.up * 2.5f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.rigidbody == null && hit.point.y > best) best = hit.point.y;
            if (best > float.MinValue) pos.y = best;
            r.vehicle.Teleport(pos + Vector3.up * 0.6f, Quaternion.LookRotation(Line.Direction(i), Vector3.up), speedKmh);

            int oldLap = r.lap;
            r.lap = lap;
            r.started = true;
            r.suspended = false;
            r.nearest = i;
            var reset = r.vehicle.Transform.GetComponent<ShiftRush.Vehicles.VehicleReset>();
            if (reset != null) reset.SyncLine(i);
            r.progress = d;
            r.wrongWayTime = 0f;
            r.nextGate = 0;
            if (gateDistance != null)
                for (int g = 1; g < gateDistance.Length; g++) if (gateDistance[g] > d) { r.nextGate = g; break; }
            for (int g = 0; g < r.sides.Length; g++) r.sides[g] = Side(Line.gates[g], pos);
            if (lap != oldLap && lap == TotalLaps) FinalLap?.Invoke(r);
            Racers.Sort((a, b) => b.Score(len).CompareTo(a.Score(len)));
            return true;
        }

        public bool WrongWay { get { return Player != null && Player.wrongWayTime > 1.2f && CurrentState == State.Racing; } }

        void Track(Racer r)
        {
            if (r.finished || r.suspended) return;
            Vector3 p = r.vehicle.Transform.position;
            // Follow the car along the lap, only near where it was. Off the road (flying off, run wide into the
            // scenery) its progress holds where it left the track, so it can't jump to another part of the circuit.
            // A sprint's grid is spread down the road from its first end: find each car properly before the start.
            int cand = Line.pointToPoint && !r.started ? Line.Nearest(p) : Line.NearestLocal(p, r.nearest, 60f);
            float offRoad = Vector3.ProjectOnPlane(Line.points[cand] - p, Vector3.up).magnitude;
            bool onRoad = offRoad < Line.halfWidth + 30f || (ShortcutPath.All.Count > 0 && ShortcutPath.OnAny(p));
            if (onRoad) r.nearest = cand;
            float d = Line.distances[r.nearest];
            // Around the finish line the lap count and the spot can disagree for a moment: past the line before
            // the lap has counted (crossed wide of the gate), or rolled back over it after it counted. Rank by
            // where the car really is.
            if (r.started && gateDistance != null && gateDistance.Length > 1 && !Line.pointToPoint)
            {
                if (r.nextGate == 0 && d < LapStartWindow) d += Line.length;
                else if (r.nextGate == 1 && d > Mathf.Max(gateDistance[gateDistance.Length - 1], Line.length - 80f)) d -= Line.length;
            }
            // AI only: a gate it went past without the crossing registering (shoved wide, a reset, a jump) is
            // credited once it is well past it, so a rival that really finished ahead is never ranked behind you.
            // The player still has to cross every gate.
            if (!r.isPlayer && r.started && onRoad && gateDistance != null && gateDistance.Length > 1)
            {
                int last = gateDistance.Length - 1;
                float raw = Line.distances[r.nearest]; // before the finish-line ranking tweak above
                for (int guard = 0; guard < gateDistance.Length && r.nextGate != 0 && !(Line.pointToPoint && r.nextGate == last)
                     && gateDistance[r.nextGate] + 40f < raw && gateDistance[r.nextGate] + 400f > raw; guard++)
                    r.nextGate = (r.nextGate + 1) % gateDistance.Length;
                // The finish itself: past the line by 20 m and it never counted.
                if (Line.pointToPoint ? r.nextGate == last && raw > gateDistance[last] + 20f
                                      : r.nextGate == 0 && raw > 20f && raw < LapStartWindow)
                { Crossed(r, Line.pointToPoint ? last : 0); if (r.finished) return; }
            }
            r.progress = r.started || Line.pointToPoint ? d : d - Line.length; // still behind the line: negative (a sprint counts from the road's start)

            // Wrong way: moving against the line's direction at speed.
            var vel = r.vehicle.Body != null ? r.vehicle.Body.linearVelocity : Vector3.zero;
            vel.y = 0f;
            bool onShortcut = ShortcutPath.All.Count > 0 && ShortcutPath.OnAny(p);
            bool against = !onShortcut && vel.magnitude > 4f && Vector3.Dot(vel.normalized, Line.Direction(r.nearest)) < -0.4f;
            r.wrongWayTime = against ? r.wrongWayTime + Time.deltaTime : 0f;

            // Gate crossings (only the next expected gate counts, so cutting the track doesn't).
            for (int g = 0; g < Line.gates.Length; g++)
            {
                var gate = Line.gates[g];
                float side = Side(gate, p);
                float prev = r.sides[g];
                r.sides[g] = side;
                if (!(prev < 0f && side >= 0f)) continue;
                var right = Vector3.Cross(Vector3.up, gate.forward).normalized;
                if (Mathf.Abs(Vector3.Dot(p - gate.position, right)) > gate.halfWidth) continue;
                if (g != r.nextGate) continue;
                Crossed(r, g);
            }
        }

        void Crossed(Racer r, int g)
        {
            r.nextGate = (g + 1) % Line.gates.Length;
            if (r.started) GateCrossed?.Invoke(r, g);
            if (Line.pointToPoint)
            {
                // A sprint: gate 0 is the start, the last gate is the finish. One run, then it's over.
                if (g == 0) { r.started = true; return; }
                if (g != Line.gates.Length - 1 || !r.started) return;
            }
            else
            {
                if (g != 0) return;
                if (!r.started) { r.started = true; return; } // standing start: first pass of the line starts lap 1
            }

            float lapTime = Time.time - r.lapStartTime;
            r.lapTimes.Add(lapTime);
            r.lapStartTime = Time.time;
            bool best = false;
            if (r.isPlayer && (BestLap <= 0f || lapTime < BestLap))
            {
                BestLap = lapTime; best = true;
                PlayerPrefs.SetFloat(BestKey, lapTime);
                PlayerPrefs.Save();
            }
            LapCompleted?.Invoke(r, lapTime, best);

            if (r.lap >= TotalLaps)
            {
                r.finished = true;
                r.finishTime = Time.time - startTime;
                if (r.isPlayer) EndForPlayer(r);
                return;
            }
            r.lap++;
            if (r.lap == TotalLaps) FinalLap?.Invoke(r);
        }

        public float CurrentLapTime(Racer r)
        {
            if (r == null || CurrentState == State.Countdown) return 0f;
            if (r.finished) return r.lapTimes.Count > 0 ? r.lapTimes[r.lapTimes.Count - 1] : 0f;
            return Time.time - r.lapStartTime;
        }

        static float Side(RaceLine.Gate gate, Vector3 p) { return Vector3.Dot(p - gate.position, gate.forward); }

        public static string FormatTime(float t)
        {
            if (t <= 0f) return "--:--.---";
            int m = (int)(t / 60f);
            float s = t - m * 60f;
            return m.ToString("00") + ":" + s.ToString("00.000");
        }
    }
}
