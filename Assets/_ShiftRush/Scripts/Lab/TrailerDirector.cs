#if UNITY_EDITOR
using System.Collections.Generic;
using ShiftRush.Race;
using ShiftRush.Race.Skills;
using ShiftRush.Vehicles;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace ShiftRush.Lab
{
    /// <summary>
    /// Trailer shoots only (editor only, never in a build). Puts the rival AI behind the wheel of the player's car and
    /// films the race with cameras it places itself along the race line: roadside, corner apex, helicopter, low chase,
    /// bumper looking back, wheel cam, or the real game camera. Cuts every few seconds. Recording is done from outside
    /// (Unity Recorder). Start with TrailerDirector.Run(...) once a race scene is loaded.
    /// </summary>
    public class TrailerDirector : MonoBehaviour
    {
        public enum Shot { Roadside, Apex, Helicopter, ChaseLow, BumperReverse, WheelCam, GameCam }

        public static TrailerDirector Current { get; private set; }

        [Tooltip("Hide every HUD (UI Toolkit and overlay canvases) for clean cinematic takes.")]
        public bool clean = true;
        [Tooltip("Let the rival AI drive the player's car.")]
        public bool autopilot = true;
        public Shot[] sequence = { Shot.Roadside, Shot.Helicopter, Shot.Apex, Shot.ChaseLow, Shot.BumperReverse, Shot.Roadside, Shot.WheelCam, Shot.Apex };
        public Vector2 shotSeconds = new Vector2(3.5f, 6f);

        /// <summary>The shot on screen now and how long it has run (for logging and the recorder).</summary>
        public Shot Now { get; private set; }
        public int ShotIndex { get; private set; } = -1;
        public float ShotTime { get; private set; }

        RaceManager race;
        RaceLine line;
        Camera cam, gameCam;
        AudioListener listener;
        RivalDriver pilot;
        int hint = -1;
        float shotLength, orbit, fovVel;
        Vector3 fixedPos, chaseVel;
        int side = 1;
        float hidden, halfWidth = 1f, halfLength = 2.3f;
        bool passed;
        float passedAt;

        public static TrailerDirector Run(bool clean, bool autopilot, Shot[] sequence = null)
        {
            if (Current != null) Destroy(Current.gameObject);
            var d = new GameObject("Trailer Director").AddComponent<TrailerDirector>();
            d.clean = clean; d.autopilot = autopilot;
            if (sequence != null && sequence.Length > 0) d.sequence = sequence;
            return d;
        }

        void Awake() { Current = this; SkillUser.Fired += OnFired; }
        void OnDestroy()
        {
            SkillUser.Fired -= OnFired;
            if (Current == this) Current = null;
            if (gameCam != null) gameCam.enabled = true;
        }

        void Update()
        {
            if (race == null) race = RaceManager.Current;
            if (race == null || race.Player == null || race.Player.vehicle == null) return;
            if (line == null) line = race.Line;
            if (autopilot && pilot == null) { TakeTheWheel(); MeasureCar(race.Player.vehicle.Transform); }
            else if (!autopilot && cam == null) MeasureCar(race.Player.vehicle.Transform);
            if (cam == null) BuildCamera();
            if (clean) HideHud();
            if (autopilot && pilot != null) Dodge();
        }

        // ---------- Dodger (trailer only: roll out of attacks so the hero shows the dodge, not the damage) ----------

        static readonly System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
        static readonly System.Reflection.FieldInfo MineLive = typeof(Mine).GetField("live", Priv);
        static readonly System.Reflection.FieldInfo MineOwner = typeof(Mine).GetField("owner", Priv);
        static readonly System.Reflection.FieldInfo ShotLive = typeof(Projectile).GetField("live", Priv);
        static readonly System.Reflection.FieldInfo TwisterLive = typeof(Tornado).GetField("live", Priv);
        static readonly System.Reflection.FieldInfo TwisterOwner = typeof(Tornado).GetField("owner", Priv);
        SkillUser heroSkills;
        GripMoves heroMoves;
        float bargeAt = -10f; int bargeSide;
        int dodges;

        void OnFired(SkillUser who, SkillType type, int dir, bool buffed)
        {
            if (heroSkills == null || who == null || who == heroSkills || who.Vehicle == null) return;
            if (type != SkillType.Barge) return;
            Vector3 d = who.Vehicle.Transform.position - heroSkills.Vehicle.Transform.position;
            if (d.magnitude > 16f) return;
            bargeAt = Time.time;
            bargeSide = Vector3.Dot(d, heroSkills.Vehicle.Transform.right) > 0f ? -1 : 1;
        }

        void Dodge()
        {
            var hero = race.Player.vehicle.Transform;
            if (heroMoves == null) heroMoves = hero.GetComponent<GripMoves>();
            if (heroSkills == null) heroSkills = SkillUser.Of(race.Player.vehicle);
            if (heroMoves == null || heroSkills == null) return;
            if (heroMoves.Leaping || heroMoves.DodgeReady01 < 1f) return;

            Vector3 at = hero.position, fwd = hero.forward, right = hero.right;
            int side = 0;
            string why = null;

            if (Time.time - bargeAt < 0.3f) { side = bargeSide; why = "barge"; }

            var shots = ShotLive != null ? ShotLive.GetValue(null) as List<Projectile> : null;
            if (why == null && shots != null)
                foreach (var p in shots)
                {
                    if (p == null || p.Owner == heroSkills) continue;
                    Vector3 d = p.transform.position - at;
                    float reach = p.Target == heroSkills ? 14f : 9f;
                    if (d.magnitude > reach) continue;
                    side = Vector3.Dot(d, right) > 0f ? -1 : 1; why = "shot"; break;
                }

            var mines = MineLive != null ? MineLive.GetValue(null) as List<Mine> : null;
            if (why == null && mines != null)
                foreach (var m in mines)
                {
                    if (m == null || (MineOwner != null && (MineOwner.GetValue(m) as SkillUser) == heroSkills)) continue;
                    Vector3 d = m.transform.position - at;
                    float ahead = Vector3.Dot(d, fwd), lat = Vector3.Dot(d, right);
                    if (ahead < 2f || ahead > 16f || Mathf.Abs(lat) > 4f) continue;
                    side = lat > 0f ? -1 : 1; why = "mine"; break;
                }

            var twisters = TwisterLive != null ? TwisterLive.GetValue(null) as List<Tornado> : null;
            if (why == null && twisters != null)
                foreach (var t in twisters)
                {
                    if (t == null || (TwisterOwner != null && (TwisterOwner.GetValue(t) as SkillUser) == heroSkills)) continue;
                    Vector3 d = t.transform.position - at;
                    if (d.magnitude > 13f) continue;
                    side = Vector3.Dot(d, right) > 0f ? -1 : 1; why = "tornado"; break;
                }

            if (why == null) return;
            if (heroMoves.TryLeap(side)) { dodges++; Debug.Log("[TRAILER] Dodge roll #" + dodges + " (" + why + ")"); }
        }

        // ---------- Autopilot ----------

        void TakeTheWheel()
        {
            var go = race.Player.vehicle.Transform.gameObject;
            var field = RivalField.Load();
            Vector3 perf = VehicleSpawn.Performance(go);
            var profile = new RivalField.Rival
            {
                name = "HERO", color = Color.white,
                grip = 1.3f, topSpeedKmh = perf.x > 50f ? perf.x : 260f,
                aggression = 0.85f, driftSkill = 1f, shortcutChance = 0.3f,
            };
            pilot = go.AddComponent<RivalDriver>();
            pilot.Init(race, race.Player, profile, field, 0f);
            pilot.showOffDrift = true;
            Debug.Log("[TRAILER] Autopilot on " + go.name + " (top " + profile.topSpeedKmh.ToString("F0") + " km/h)");
        }

        // ---------- Camera ----------

        void BuildCamera()
        {
            gameCam = Camera.main;
            if (gameCam == null)
            {
                foreach (var c in Camera.allCameras) if (gameCam == null || c.depth > gameCam.depth) gameCam = c;
            }
            var go = new GameObject("Trailer Camera");
            go.transform.SetParent(transform, false);
            cam = go.AddComponent<Camera>();
            if (gameCam != null)
            {
                cam.CopyFrom(gameCam);
                var src = gameCam.GetUniversalAdditionalCameraData();
                var dst = cam.GetUniversalAdditionalCameraData();
                dst.renderPostProcessing = src.renderPostProcessing;
                dst.antialiasing = src.antialiasing;
                dst.antialiasingQuality = src.antialiasingQuality;
                dst.volumeLayerMask = src.volumeLayerMask;
                dst.renderShadows = src.renderShadows;
                dst.stopNaN = src.stopNaN;
                dst.dithering = src.dithering;
            }
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 2500f);
            cam.depth = (gameCam != null ? gameCam.depth : 0f) + 10f;
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) l.enabled = false;
            listener = go.AddComponent<AudioListener>();
            NextShot();
        }

        void LateUpdate()
        {
            if (cam == null || race == null || race.Player == null || race.Player.vehicle == null) return;
            var hero = race.Player.vehicle.Transform;
            ShotTime += Time.deltaTime;
            if (ShotTime >= shotLength || (passed && Time.time - passedAt > 0.7f)) NextShot();

            bool game = Now == Shot.GameCam;
            if (gameCam != null) gameCam.enabled = game;
            cam.enabled = !game;
            if (listener != null) listener.enabled = !game;
            if (game) { EnableGameListener(true); return; }
            EnableGameListener(false);

            Vector3 heroPos = hero.position + Vector3.up * 0.7f;
            Vector3 fwd = Heading(hero);
            float dt = Mathf.Max(0.0001f, Time.deltaTime);

            switch (Now)
            {
                case Shot.Roadside:
                case Shot.Apex:
                {
                    cam.transform.position = fixedPos;
                    Aim(heroPos, 10f);
                    float dist = Vector3.Distance(fixedPos, heroPos);
                    Fov(Mathf.Clamp(2f * Mathf.Atan(5.5f / Mathf.Max(1f, dist)) * Mathf.Rad2Deg, 16f, 58f), 0.25f);
                    if (!passed && Vector3.Dot(fwd, fixedPos - heroPos) < 0f && dist > 14f) { passed = true; passedAt = Time.time; }
                    hidden = Sees(fixedPos, heroPos, hero) ? 0f : hidden + Time.deltaTime;
                    if (hidden > 0.6f && ShotTime > 1f) { NextShot(); return; }
                    break;
                }
                case Shot.Helicopter:
                {
                    orbit += 10f * dt;
                    Vector3 centre = PackCentre(hero.position, 70f);
                    Vector3 want = centre + Quaternion.Euler(0f, orbit, 0f) * new Vector3(0f, 24f, -40f);
                    cam.transform.position = Vector3.SmoothDamp(cam.transform.position, want, ref chaseVel, 0.6f);
                    Aim(centre, 4f);
                    Fov(48f, 0.5f);
                    break;
                }
                case Shot.ChaseLow:
                {
                    Vector3 want = hero.position - fwd * 6.5f + Vector3.up * 1.05f;
                    cam.transform.position = Vector3.SmoothDamp(cam.transform.position, want, ref chaseVel, 0.08f);
                    Aim(hero.position + fwd * 10f + Vector3.up * 0.6f, 12f);
                    Fov(64f, 0.3f);
                    break;
                }
                case Shot.BumperReverse:
                {
                    Vector3 want = hero.position + fwd * (halfLength + 4.5f) + Vector3.up * 1.4f;
                    cam.transform.position = Vector3.SmoothDamp(cam.transform.position, want, ref chaseVel, 0.06f);
                    Aim(hero.position + Vector3.up * 0.5f - fwd * 6f, 14f);
                    Fov(58f, 0.2f);
                    break;
                }
                case Shot.WheelCam:
                {
                    cam.transform.position = hero.TransformPoint(new Vector3(side * (halfWidth + 0.9f), 0.4f, -halfLength * 0.6f));
                    cam.transform.rotation = Quaternion.LookRotation(hero.TransformPoint(new Vector3(side * halfWidth * 0.8f, 0.35f, halfLength + 1.5f)) - cam.transform.position, Vector3.up);
                    Fov(66f, 0.2f);
                    break;
                }
            }
        }

        void NextShot()
        {
            ShotIndex = (ShotIndex + 1) % sequence.Length;
            Now = sequence[ShotIndex];
            ShotTime = 0f; passed = false; hidden = 0f;
            shotLength = Random.Range(shotSeconds.x, shotSeconds.y);
            side = Random.value < 0.5f ? -1 : 1;
            chaseVel = Vector3.zero;
            if (race == null || race.Player == null || race.Player.vehicle == null) return;
            var hero = race.Player.vehicle.Transform;
            if (Now == Shot.Roadside && !PlaceRoadside(hero)) Now = Shot.ChaseLow;
            if (Now == Shot.Apex && !PlaceApex(hero)) { if (!PlaceRoadside(hero)) Now = Shot.ChaseLow; else Now = Shot.Roadside; }
            if (Now == Shot.Helicopter) { orbit = Random.Range(0f, 360f); cam.transform.position = hero.position + Quaternion.Euler(0f, orbit, 0f) * new Vector3(0f, 24f, -40f); }
            if (Now == Shot.ChaseLow) cam.transform.position = hero.position - Heading(hero) * 6.5f + Vector3.up * 1.05f;
            if (Now == Shot.Roadside || Now == Shot.Apex) shotLength = Mathf.Max(shotLength, 7f); // ends when the car has passed
            Debug.Log("[TRAILER] Shot " + Now + " for " + shotLength.ToString("F1") + " s");
        }

        /// <summary>Low camera at the road's edge ahead, the car blasts past it.</summary>
        bool PlaceRoadside(Transform hero)
        {
            if (line == null) return false;
            float speed = Speed(hero);
            float lead = Mathf.Clamp(speed * 2.2f, 45f, 140f);
            float d = HeroDistance(hero) + lead;
            if (line.pointToPoint && d > line.length - 20f) return false;
            int i = line.IndexAt(d);
            Vector3 p = line.PointAt(d) + line.Right(i) * side * line.halfWidth * 0.55f;
            fixedPos = Ground(p) + Vector3.up * 0.9f;
            if (!Sees(fixedPos, line.PointAt(d - 40f) + Vector3.up)) fixedPos += Vector3.up * 2.2f;
            cam.transform.position = fixedPos;
            cam.transform.rotation = Quaternion.LookRotation(hero.position - fixedPos, Vector3.up);
            return true;
        }

        /// <summary>Camera on the outside of the next real corner, the car drifts through.</summary>
        bool PlaceApex(Transform hero)
        {
            if (line == null || line.points == null || line.points.Length < 12) return false;
            float start = HeroDistance(hero);
            float best = float.MaxValue, bestD = -1f;
            for (float a = 70f; a <= 420f; a += 8f)
            {
                float d = start + a;
                if (line.pointToPoint && d > line.length - 20f) break;
                float cs = line.CornerSpeed(line.IndexAt(d));
                if (cs < best) { best = cs; bestD = d; }
            }
            if (bestD < 0f || best > 160f) return false; // no real corner ahead
            int i = line.IndexAt(bestD);
            Vector3 a0 = line.Direction(line.IndexAt(bestD - 12f)), a1 = line.Direction(line.IndexAt(bestD + 12f));
            float turn = Vector3.Cross(a0, a1).y; // > 0: right-hand corner
            int outside = turn > 0f ? -1 : 1;
            Vector3 p = line.PointAt(bestD) + line.Right(i) * outside * line.halfWidth * 0.7f;
            fixedPos = Ground(p) + Vector3.up * 2.2f;
            if (!Sees(fixedPos, line.PointAt(bestD - 50f) + Vector3.up)) fixedPos += Vector3.up * 3f;
            cam.transform.position = fixedPos;
            cam.transform.rotation = Quaternion.LookRotation(hero.position - fixedPos, Vector3.up);
            return true;
        }

        // ---------- Helpers ----------

        void MeasureCar(Transform hero)
        {
            var rs = hero.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var inv = hero.worldToLocalMatrix;
            Vector3 mn = Vector3.one * 1e6f, mx = -mn;
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                var b = r.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 c = inv.MultiplyPoint3x4(new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z));
                    mn = Vector3.Min(mn, c); mx = Vector3.Max(mx, c);
                }
            }
            halfWidth = Mathf.Clamp((mx.x - mn.x) * 0.5f, 0.8f, 1.4f);
            halfLength = Mathf.Clamp((mx.z - mn.z) * 0.5f, 1.8f, 3f);
        }

        /// <summary>True when nothing solid is between the camera and the target (the target's own car excluded).</summary>
        static bool Sees(Vector3 from, Vector3 to, Transform ignore = null)
        {
            Vector3 dir = to - from; float len = dir.magnitude;
            if (len < 0.5f) return true;
            foreach (var h in Physics.RaycastAll(from, dir / len, len - 1.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (ignore != null && h.transform.IsChildOf(ignore)) continue;
                if (h.rigidbody != null && !h.rigidbody.isKinematic) continue; // other cars passing through the shot are fine
                return false;
            }
            return true;
        }

        float HeroDistance(Transform hero)
        {
            hint = line.Nearest(hero.position, hint);
            return line.distances[hint];
        }

        static float Speed(Transform hero)
        {
            var rb = hero.GetComponent<Rigidbody>();
            return rb != null ? rb.linearVelocity.magnitude : 30f;
        }

        static Vector3 Heading(Transform hero)
        {
            var rb = hero.GetComponent<Rigidbody>();
            Vector3 v = rb != null ? rb.linearVelocity : Vector3.zero;
            v.y = 0f;
            return v.sqrMagnitude > 9f ? v.normalized : Vector3.ProjectOnPlane(hero.forward, Vector3.up).normalized;
        }

        static Vector3 Ground(Vector3 p)
        {
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out hit, 80f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }

        Vector3 PackCentre(Vector3 hero, float radius)
        {
            Vector3 sum = hero * 2f; float n = 2f;
            foreach (var r in race.Racers)
            {
                if (r == null || r.vehicle == null || r == race.Player) continue;
                Vector3 p = r.vehicle.Transform.position;
                if ((p - hero).sqrMagnitude < radius * radius) { sum += p; n += 1f; }
            }
            return sum / n;
        }

        void Aim(Vector3 target, float rate)
        {
            Vector3 dir = target - cam.transform.position;
            if (dir.sqrMagnitude < 0.01f) return;
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-rate * Time.deltaTime));
        }

        void Fov(float target, float smooth)
        {
            if (ShotTime < 0.05f) { cam.fieldOfView = target; fovVel = 0f; return; }
            cam.fieldOfView = Mathf.SmoothDamp(cam.fieldOfView, target, ref fovVel, smooth);
        }

        void EnableGameListener(bool on)
        {
            if (gameCam == null) return;
            var l = gameCam.GetComponentInParent<AudioListener>();
            if (l == null) l = gameCam.GetComponentInChildren<AudioListener>();
            if (l != null) l.enabled = on;
        }

        void HideHud()
        {
            foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (doc.rootVisualElement != null) doc.rootVisualElement.style.display = DisplayStyle.None;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) c.enabled = false;
        }
    }
}
#endif
