using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShiftRush.Race
{
    /// <summary>
    /// City traffic, both ways: a few cars going the race's way on the right, a couple coming the other way on the left,
    /// kept around the player and recycled from behind to further ahead, so a handful feels busy and costs little.
    ///
    /// They're not full car physics (that would cost a racer's worth each). Each one follows its lane and sits on the
    /// road on its own (a ground check under it), and the look is faked where the eye catches it: the wheels roll at
    /// the right speed and the fronts steer into bends, the body leans in corners, dips when it slows for a car
    /// ahead and bobs on its springs. When a racer hits one it becomes a real, weighted physics car that gets shunted
    /// and spun. Passing one at speed without touching it is a NEAR MISS (an oncoming one pays more; StreamHud).
    /// Tune it on Resources/SR_Traffic (SHIFT RUSH → Traffic → Create Kit).
    /// </summary>
    public class Traffic : MonoBehaviour
    {
        /// <summary>The player passed a traffic car at speed without touching it: how close (0..1), and whether it was oncoming.</summary>
        public static event System.Action<float, bool> NearMiss;

        /// <summary>The traffic cars on the road right now (driving or knocked loose), for the rivals to steer round.</summary>
        public static readonly List<Rigidbody> Obstacles = new List<Rigidbody>();

        /// <summary>A rival smashed through a traffic car (its name), for the chat.</summary>
        public static event System.Action<string> RivalSmash;

        /// <summary>The player is in the oncoming lanes at speed (the risk lane): fills nitro, StreamHud pays hype.</summary>
        public static event System.Action<bool> WrongWay;
        public static bool PlayerWrongWay { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) TrySpawn(); };
            TrySpawn();
        }

        static void TrySpawn()
        {
            var kit = TrafficKit.Instance;
            if (kit == null || kit.cars.Count == 0 || kit.tracks.Count == 0) return;
            if (FindFirstObjectByType<RaceLine>() == null || FindFirstObjectByType<Traffic>() != null) return;
            if (!QuickRaceRules.RulesNow.traffic) return; // events with a clean road (Time Trial, Smoke Show)
            string scene = SceneManager.GetActiveScene().name;
            var cat = RaceCatalog.Instance;
            string id = null;
            if (cat != null) foreach (var t in cat.tracks) if (t.scene == scene) id = t.id;
            if (id == null || !kit.tracks.Contains(id)) return;
            new GameObject("Traffic").AddComponent<Traffic>().trackId = id;
        }

        class Wheel { public Transform t; public Quaternion rest; public float radius; public bool front; }

        class Car
        {
            public Transform t, shell;
            public Vector3 shellRest;
            public Rigidbody body;
            public BoxCollider box;
            public Renderer[] renderers;
            public readonly List<Wheel> wheels = new List<Wheel>();
            public bool oncoming;
            public float s, lateral, cruise, speed, accel, lastYaw, yawRate, groundY, spin, steer, lean, pitch, phase;
            public bool loose, passed, touched;
            public float looseAt, touchedAt;
        }

        TrafficKit kit;
        string trackId;
        TrafficKit.TrackSetup setup;
        RaceManager race;
        RaceLine line;
        readonly List<Car> cars = new List<Car>();
        int hint = -1, groundMask, trafficLayer;
        float playerS, playerKmh;
        Vector3 lastPlayerPos; bool havePlayerPos;
        static PhysicsMaterial slick, grippy;

        void Start()
        {
            kit = TrafficKit.Instance;
            race = RaceManager.Current;
            line = race != null ? race.Line : FindFirstObjectByType<RaceLine>();
            if (line == null || line.points == null || line.points.Length < 2) { Destroy(gameObject); return; }
            // Traffic sits on the prop layer: cars hit it, ground checks skip it.
            trafficLayer = LayerMask.NameToLayer("RCCP_Prop");
            groundMask = ~0;
            foreach (var n in new[] { "RCCP_Vehicle", "RCCP_WheelCollider", "RCCP_Prop", "CameraBlock", "Ignore Raycast" })
            {
                int l = LayerMask.NameToLayer(n);
                if (l >= 0) groundMask &= ~(1 << l);
            }
            if (slick == null) slick = new PhysicsMaterial("Traffic Driving") { dynamicFriction = 0.02f, staticFriction = 0.02f, frictionCombine = PhysicsMaterialCombine.Minimum };
            if (grippy == null) grippy = new PhysicsMaterial("Traffic Loose") { dynamicFriction = 0.55f, staticFriction = 0.6f, frictionCombine = PhysicsMaterialCombine.Average };
            setup = kit.For(trackId);
            int same = setup != null ? setup.count : kit.count, total = same + (setup != null ? setup.oncoming : kit.oncoming);
            for (int i = 0; i < total; i++) cars.Add(Make(i, i >= same));
        }

        // ------------------------------------------------------------------ building a car

        Car Make(int i, bool oncoming)
        {
            var prefab = kit.cars[(i * 3 + (oncoming ? 1 : 0)) % kit.cars.Count];
            var root = new GameObject("Traffic " + prefab.name);
            root.transform.SetParent(transform, false);
            var model = Instantiate(prefab, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            foreach (var mb in model.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var rb in model.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);

            var car = new Car { t = root.transform, oncoming = oncoming, phase = Random.value * 10f };
            // Wheels are found by name and roll on their own; everything else rides on a "shell" that leans and bobs.
            var b = LocalBounds(root.transform, model);
            float floor = b.min.y;
            model.transform.localPosition = new Vector3(0f, -floor, 0f); // wheels on the road, root at road level
            var shell = new GameObject("Shell").transform;
            shell.SetParent(root.transform, false);
            shell.localPosition = new Vector3(b.center.x, 0f, b.center.z);
            car.shell = shell; car.shellRest = shell.localPosition;
            var parts = new List<Transform>();
            foreach (Transform p in model.transform) parts.Add(p);
            foreach (var p in parts)
            {
                if (p.name.ToLowerInvariant().Contains("wheel"))
                {
                    // Either one wheel or a group of them ("Wheels" → FrontLeftWheel...): every wheel mesh inside
                    // turns on its own, never the group as a whole.
                    foreach (var mf in p.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null || !mf.name.ToLowerInvariant().Contains("wheel")) continue;
                        var w = mf.transform;
                        var e = mf.sharedMesh.bounds.extents;
                        float radius = Mathf.Max(e.y, e.z) * w.lossyScale.y;
                        Vector3 centre = w.TransformPoint(mf.sharedMesh.bounds.center);
                        // A pivot at the hub's real centre, so it spins on the spot whatever the model's own pivot.
                        var hub = new GameObject(w.name + " Hub").transform;
                        hub.SetParent(w.parent, false);
                        hub.SetPositionAndRotation(centre, root.transform.rotation);
                        w.SetParent(hub, true);
                        car.wheels.Add(new Wheel
                        {
                            t = hub,
                            rest = Quaternion.identity,
                            radius = Mathf.Max(0.15f, radius),
                            front = root.transform.InverseTransformPoint(centre).z > b.center.z,
                        });
                    }
                }
                else p.SetParent(shell, true);
            }

            var box = root.AddComponent<BoxCollider>();
            float h = b.size.y;
            box.center = new Vector3(b.center.x, h * 0.5f + 0.15f, b.center.z);
            box.size = new Vector3(b.size.x * 0.95f, Mathf.Max(0.5f, h - 0.3f), b.size.z * 0.97f);
            box.sharedMaterial = slick;
            car.box = box;
            var body = root.AddComponent<Rigidbody>();
            body.mass = kit.mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.centerOfMass = new Vector3(b.center.x, h * 0.35f, b.center.z);
            car.body = body;
            car.renderers = root.GetComponentsInChildren<Renderer>(true);
            root.AddComponent<TrafficHit>().owner = this;
            if (trafficLayer >= 0) foreach (var tr in root.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = trafficLayer;
            root.SetActive(false);
            return car;
        }

        /// <summary>The model's bounds in the root's space, from the meshes (renderers aren't laid out yet on frame one).</summary>
        static Bounds LocalBounds(Transform root, GameObject model)
        {
            bool any = false; var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(mf.transform.TransformPoint(c));
                    min = Vector3.Min(min, p); max = Vector3.Max(max, p); any = true;
                }
            }
            var b = new Bounds();
            if (any) b.SetMinMax(min, max); else b = new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(1.8f, 1.4f, 4.4f));
            return b;
        }

        // ------------------------------------------------------------------ the loop

        void FixedUpdate()
        {
            if (line == null || race == null || race.Player == null) return;
            if (race.CurrentState == RaceManager.State.Countdown) return;
            var player = race.Player.vehicle.Transform;
            hint = hint < 0 ? line.Nearest(player.position) : line.NearestLocal(player.position, hint);
            playerS = line.distances[Mathf.Clamp(hint, 0, line.distances.Length - 1)];
            // The player's real ground speed, from how far it moved (works whatever moves the car).
            if (havePlayerPos) playerKmh = Mathf.Lerp(playerKmh, Vector3.ProjectOnPlane(player.position - lastPlayerPos, Vector3.up).magnitude / Time.fixedDeltaTime * 3.6f, 0.15f);
            lastPlayerPos = player.position; havePlayerPos = true;
            RiskLane(player);

            float dt = Time.fixedDeltaTime;
            Obstacles.Clear();
            foreach (var c in cars)
            {
                if (!c.t.gameObject.activeSelf) { Place(c, true); continue; }
                bool behind = Ahead(c.s) < -kit.despawnBehind;
                // Knocked: it flies for a moment, blinks, then it's gone (back into the pool for later).
                bool stale = c.loose && Time.time - c.looseAt > kit.looseSeconds + kit.blinkSeconds;
                if (behind || stale) { Place(c, false); continue; }
                if (!c.loose) Drive(c, dt);
                CheckNearMiss(c, player);
                Obstacles.Add(c.body);
            }
        }

        void OnDestroy() { Obstacles.Clear(); if (PlayerWrongWay) { PlayerWrongWay = false; WrongWay?.Invoke(false); } }

        INitroTank playerTank;

        /// <summary>The risk lane: on the oncoming side at speed, nitro fills. Safe lane, nothing extra.</summary>
        void RiskLane(Transform player)
        {
            float lateral = line.Lateral(player.position, Mathf.Clamp(hint, 0, line.points.Length - 1));
            bool wrong = race.CurrentState == RaceManager.State.Racing && lateral < -kit.wrongWayFromCentre && playerKmh >= kit.wrongWayMinKmh
                         && Vector3.Dot(player.forward, line.Direction(hint)) > 0.5f;
            if (wrong != PlayerWrongWay) { PlayerWrongWay = wrong; WrongWay?.Invoke(wrong); }
            if (wrong) AddPlayerNitro(kit.wrongWayNitroPerSecond * Time.fixedDeltaTime);
        }

        void AddPlayerNitro(float share)
        {
            if (share <= 0f || race == null || race.Player == null) return;
            playerTank = race.Player.vehicle as INitroTank; // the car can change mid-race (Relay)
            if (playerTank == null || playerTank.Nitro01 < 0f) return;
            playerTank.AddNitro(share * Difficulty.Current.bonusNitro);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            foreach (var c in cars)
            {
                if (!c.t.gameObject.activeSelf) continue;
                Animate(c, dt);
                // Blinking out after a knock: on and off, quicker towards the end.
                float since = c.loose ? Time.time - c.looseAt - kit.looseSeconds : -1f;
                bool show = since < 0f || Mathf.Repeat(since * Mathf.Lerp(7f, 16f, since / Mathf.Max(0.1f, kit.blinkSeconds)), 1f) < 0.5f;
                if (c.renderers.Length > 0 && c.renderers[0] != null && c.renderers[0].enabled != show) foreach (var r in c.renderers) if (r != null) r.enabled = show;
            }
        }

        /// <summary>A distance along the line: wraps round a circuit, stops at the ends of a sprint.</summary>
        float Wrap(float s) { return line.pointToPoint ? Mathf.Clamp(s, 0f, line.length) : Mathf.Repeat(s, line.length); }

        /// <summary>How far ahead of the player along the circuit (negative = behind).</summary>
        float Ahead(float s)
        {
            float d = s - playerS, half = line.length * 0.5f;
            if (line.pointToPoint) return d;
            if (d > half) d -= line.length; else if (d < -half) d += line.length;
            return d;
        }

        void Place(Car c, bool first)
        {
            float halfWidth = line.halfWidth > 0f ? line.halfWidth : 10f;
            var lanes = c.oncoming ? kit.oncomingLanes : kit.lanes;
            var own = setup == null ? null : c.oncoming ? setup.oncomingLanes : setup.lanes;
            if (own != null && own.Length > 0) lanes = own;
            if (lanes == null || lanes.Length == 0) return;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                float ahead = Random.Range(first ? kit.spawnAheadMin * 0.7f : kit.spawnAheadMin, kit.spawnAheadMax);
                float s = playerS + ahead;
                if (line.pointToPoint && (s < 10f || s > line.length - 10f)) continue; // a sprint's road ends: never wrap to the far end
                s = Wrap(s);
                float lateral = lanes[Random.Range(0, lanes.Length)] * halfWidth;
                if (Crowded(c, s, lateral)) continue;
                c.s = s; c.lateral = lateral;
                c.cruise = c.speed = Random.Range(kit.speedKmh.x, kit.speedKmh.y) / 3.6f;
                c.accel = 0f;
                c.loose = c.passed = c.touched = false;
                c.steer = c.lean = c.pitch = 0f;
                var pose = PoseAt(c, s, lateral);
                c.t.SetPositionAndRotation(pose.position, pose.rotation);
                c.lastYaw = pose.rotation.eulerAngles.y;
                c.yawRate = 0f; c.groundY = pose.position.y;
                c.box.sharedMaterial = slick;
                c.body.useGravity = false;
                c.body.constraints = RigidbodyConstraints.FreezeRotation;
                c.body.angularDamping = 0.05f;
                c.body.linearDamping = 0f;
                foreach (var r in c.renderers) if (r != null) r.enabled = true;
                c.t.gameObject.SetActive(true);
                c.body.linearVelocity = pose.rotation * Vector3.forward * c.speed;
                c.body.angularVelocity = Vector3.zero;
                return;
            }
            c.t.gameObject.SetActive(false); // no room this time: try again next tick
        }

        /// <summary>Where a car at this spot sits: on the road (a ground check), facing its way of travel.</summary>
        Pose PoseAt(Car c, float s, float lateral)
        {
            // Heading from the line a few metres either side, so it turns smoothly instead of snapping at each
            // point of the line (that snap is what made them twitch and wobble).
            var ahead = line.PointAt(Wrap(s + 6f));
            var behind = line.PointAt(Wrap(s - 6f));
            var fwd = Vector3.ProjectOnPlane(ahead - behind, Vector3.up);
            fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : line.Direction(line.IndexAt(s));
            var dir = fwd * (c.oncoming ? -1f : 1f);
            var p = line.PointAt(s) + Vector3.Cross(Vector3.up, fwd) * lateral;
            Vector3 up = Vector3.up;
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var hit, 20f, groundMask, QueryTriggerInteraction.Ignore)) { p.y = hit.point.y; up = hit.normal; }
            return new Pose(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(dir, up), up));
        }

        bool Crowded(Car self, float s, float lateral)
        {
            foreach (var o in cars)
            {
                if (o == self || !o.t.gameObject.activeSelf) continue;
                float gap = Mathf.Abs(Mathf.Repeat(o.s - s + line.length * 0.5f, line.length) - line.length * 0.5f);
                if (gap < kit.spacing && Mathf.Abs(o.lateral - lateral) < 2.5f) return true;
            }
            int i = line.IndexAt(s);
            var at = line.PointAt(s) + line.Right(i) * lateral;
            // Never right on top of a racer, and an oncoming car never pops in just ahead of one (it'd be on them in a blink).
            float room = self.oncoming ? 90f : 25f;
            foreach (var r in race.Racers)
                if (r.vehicle != null && (r.vehicle.Transform.position - at).sqrMagnitude < room * room) return true;
            return false;
        }

        /// <summary>Follows its lane: eases off behind a slower car in its lane, steers its velocity onto the lane line,
        /// holds itself on the road surface and faces along it.</summary>
        void Drive(Car c, float dt)
        {
            // Slow for a car ahead in the same lane (no pile-ups, and the nose dips as it brakes).
            float want = c.cruise;
            foreach (var o in cars)
            {
                if (o == c || !o.t.gameObject.activeSelf || o.oncoming != c.oncoming || Mathf.Abs(o.lateral - c.lateral) > 1.5f) continue;
                float gap = Mathf.Repeat((o.s - c.s) * (c.oncoming ? -1f : 1f) + line.length, line.length);
                if (gap < 28f) want = Mathf.Min(want, o.loose ? 0f : o.speed * Mathf.InverseLerp(10f, 28f, gap));
            }
            // And for a racer sat in its lane ahead (spun out, crawling): it brakes rather than ploughing into it.
            foreach (var r in race.Racers)
            {
                if (r.vehicle == null) continue;
                var rel = c.t.InverseTransformPoint(r.vehicle.Transform.position);
                if (rel.z < 0f || rel.z > 32f || Mathf.Abs(rel.x) > 2.4f) continue;
                float theirs = r.vehicle.Body != null ? Mathf.Max(0f, Vector3.Dot(r.vehicle.Body.linearVelocity, c.t.forward)) : 0f;
                want = Mathf.Min(want, theirs + c.cruise * Mathf.InverseLerp(9f, 32f, rel.z));
            }
            float before = c.speed;
            c.speed = Mathf.MoveTowards(c.speed, want, (want < c.speed ? 9f : 3f) * dt);
            c.accel = (c.speed - before) / dt;
            float nextS = c.s + c.speed * dt * (c.oncoming ? -1f : 1f);
            // A sprint's road has two ends: a car driving off one is retired (Place puts it back near the player).
            // Wrapping it to the far end made the line below fling it 6 km in one step, through every car between.
            if (line.pointToPoint && (nextS < 0f || nextS > line.length)) { c.t.gameObject.SetActive(false); return; }
            c.s = Wrap(nextS);

            var pose = PoseAt(c, c.s, c.lateral);
            // Exactly on its lane (no spring to wobble round), the road height eased so bumps in the mesh don't jolt it.
            c.groundY = Mathf.Lerp(c.groundY, pose.position.y, Mathf.Clamp01(dt * 15f));
            var target = new Vector3(pose.position.x, c.groundY, pose.position.z);
            if ((target - c.body.position).sqrMagnitude > 25f * 25f)
            {
                // Never chase a far-off spot by speed (a one-step sweep at thousands of km/h wrecks whatever it crosses).
                c.body.position = target;
                c.body.linearVelocity = pose.rotation * Vector3.forward * c.speed;
            }
            else c.body.linearVelocity = (target - c.body.position) / dt;
            var rot = Quaternion.Slerp(c.body.rotation, pose.rotation, Mathf.Clamp01(dt * 12f));
            float rate = Mathf.DeltaAngle(c.body.rotation.eulerAngles.y, rot.eulerAngles.y) / dt;
            c.yawRate = Mathf.Lerp(c.yawRate, rate, Mathf.Clamp01(dt * 8f));
            c.body.MoveRotation(rot);
        }

        /// <summary>The faked life: wheels roll and steer, the body leans, dips and bobs.</summary>
        void Animate(Car c, float dt)
        {
            // Knocked loose it slides: the wheels only roll with the part of the movement along the car.
            float speed = c.loose ? Vector3.Dot(c.body.linearVelocity, c.t.forward) : c.speed;
            // Turn rate from the smooth path (degrees per second), not the rendered transform, so lean and steer stay calm.
            float yawRate = c.loose ? c.body.angularVelocity.y * Mathf.Rad2Deg : c.yawRate;
            if (!c.loose)
            {
                c.steer = Mathf.Lerp(c.steer, Mathf.Clamp(yawRate * 0.6f, -25f, 25f), dt * 6f);
                c.lean = Mathf.Lerp(c.lean, Mathf.Clamp(-yawRate * speed * 0.004f, -1f, 1f) * kit.leanDegrees, dt * 4f);
                c.pitch = Mathf.Lerp(c.pitch, Mathf.Clamp(-c.accel * 0.25f, -1f, 1f) * kit.pitchDegrees, dt * 5f);
            }
            else
            {
                c.steer = Mathf.Lerp(c.steer, 0f, dt * 2f);
                c.lean = Mathf.Lerp(c.lean, 0f, dt * 3f);
                c.pitch = Mathf.Lerp(c.pitch, 0f, dt * 3f);
            }
            c.spin = Mathf.Repeat(c.spin + speed * dt * Mathf.Rad2Deg, 360f * 1000f); // divided by each wheel's radius below
            float bob = c.loose ? 0f : Mathf.Sin((Time.time + c.phase) * 9f) * kit.bob * Mathf.Clamp01(speed / 10f);
            c.shell.localPosition = c.shellRest + Vector3.up * bob;
            c.shell.localRotation = Quaternion.Euler(-c.pitch, 0f, c.lean);
            foreach (var w in c.wheels)
            {
                if (w.t == null) continue;
                var spin = Quaternion.AngleAxis(c.spin / w.radius, Vector3.right);
                var steer = w.front ? Quaternion.AngleAxis(c.steer, Vector3.up) : Quaternion.identity;
                w.t.rotation = c.t.rotation * steer * spin * w.rest;
            }
        }

        void CheckNearMiss(Car c, Transform player)
        {
            if (c.loose || c.passed) return;
            var toCar = c.t.position - player.position;
            float along = Vector3.Dot(toCar, player.forward);
            if (along > 0f) return; // still ahead
            c.passed = true;
            float side = Vector3.ProjectOnPlane(toCar - player.forward * along, Vector3.up).magnitude;
            float closing = c.oncoming ? playerKmh + c.speed * 3.6f : playerKmh - c.speed * 3.6f;
            if (c.touched || Time.time - c.touchedAt < 1f || closing < kit.nearMissSpeedKmh || side > kit.nearMissDistance || toCar.magnitude > kit.nearMissDistance + 4f) return;
            NearMiss?.Invoke(Mathf.Clamp01(1f - side / kit.nearMissDistance), c.oncoming);
            AddPlayerNitro(c.oncoming ? kit.headOnNitroBurst : kit.nearMissNitroBurst);
        }

        /// <summary>A racer (or a car already sent flying) hit this one: it's shoved away from the hit, carried along the
        /// hitter's way and swung round by where it was struck, but stays on its wheels, then skids to a stop.</summary>
        internal void Hit(Rigidbody body, Collision hit)
        {
            foreach (var c in cars)
            {
                if (c.body != body) continue;
                var other = hit.rigidbody;
                if (other == null) return;
                bool byRacer = other.GetComponentInParent<IVehicle>() != null;
                bool byTraffic = !byRacer && other.GetComponent<TrafficHit>() != null && hit.relativeVelocity.magnitude > 6f;
                if (!byRacer && !byTraffic) return;
                if (byRacer && race.Player != null && other.transform == race.Player.vehicle.Transform) { c.touched = true; c.touchedAt = Time.time; }
                if (c.loose) return;
                c.loose = true;
                c.looseAt = Time.time;
                c.box.sharedMaterial = grippy;
                c.body.useGravity = true;
                c.body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                c.body.linearDamping = 0.3f;
                c.body.angularDamping = 1.5f;

                Vector3 hv = Vector3.ProjectOnPlane(other.linearVelocity, Vector3.up);
                float hitSpeed = Mathf.Max(hv.magnitude, hit.relativeVelocity.magnitude);
                Vector3 away = Vector3.ProjectOnPlane(c.body.worldCenterOfMass - other.worldCenterOfMass, Vector3.up).normalized;
                Vector3 push = hv.sqrMagnitude > 1f ? hv.normalized : away;
                // Carried along the hitter's way, faster than it so the two part, and off to the side it was hit from.
                Vector3 v = push * (hitSpeed * kit.shove) + away * Mathf.Clamp(hitSpeed * 0.2f, 2f, 9f);
                c.body.linearVelocity = v + Vector3.up * Mathf.Clamp(hitSpeed * 0.03f, 0f, 1.2f);
                // Struck off centre, it swings round.
                Vector3 point = hit.contactCount > 0 ? hit.GetContact(0).point : other.worldCenterOfMass;
                float twist = Vector3.Cross(point - c.body.worldCenterOfMass, push).y;
                c.body.angularVelocity = Vector3.up * Mathf.Clamp(-twist * hitSpeed * 0.06f, -5f, 5f);
                // A rival barely lifts: give back most of the speed the hit cost it, so traffic never wrecks its race.
                if (byRacer && (race.Player == null || other.transform != race.Player.vehicle.Transform))
                {
                    float lost = hit.impulse.magnitude / Mathf.Max(1f, other.mass);
                    var fwd = Vector3.ProjectOnPlane(other.transform.forward, Vector3.up).normalized;
                    other.linearVelocity += fwd * Mathf.Min(lost, 20f) * kit.rivalSpeedKept;
                    RivalSmash?.Invoke(other.transform.name);
                }
                return;
            }
        }
    }

    /// <summary>Forwards a traffic car's collisions to <see cref="Traffic"/>.</summary>
    public class TrafficHit : MonoBehaviour
    {
        internal Traffic owner;
        Rigidbody body;
        void Awake() { body = GetComponent<Rigidbody>(); }
        void OnCollisionEnter(Collision c) { if (owner != null) owner.Hit(body, c); }
    }
}
