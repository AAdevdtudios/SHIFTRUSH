using System.Collections;
using System.Collections.Generic;
using ShiftRush.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// Fan Drops: the stream's viewers send skills down to the road. Rows of pickups across the track, each showing what's inside (ammo for a Bolt, a bomb for a Mine, a
    /// boost for Nitro, a wrench for Repair, a question mark for the rest)
    /// at a few points round the lap; drive through one to grab a skill (what you get depends on your position:
    /// leaders mostly defence, the back of the field the big attacks). A grabbed cube comes back a few seconds
    /// later. A skill thrown away with the drop button lies on the road as a loose cube anyone can take.
    /// Also hands every racer its skill slots when the race starts: the player gets <see cref="PlayerSkills"/>,
    /// rivals <see cref="RivalSkills"/>.
    /// </summary>
    public class FanDrops : MonoBehaviour
    {
        const float GrabRadius = 3.2f, Respawn = 5f, LooseLife = 9f;
        const int RowsPerLap = 5, CubesPerRow = 4;

        class Cube
        {
            public Transform root, model;
            public Vector3 pos;
            public float backAt;
            public SkillType skill = SkillType.None; // what's inside: decided when it appears, and shown
            public bool loose;                        // a thrown-away skill: gone once taken or after a while
            public float dieAt;
        }

        static FanDrops instance;
        readonly List<Cube> cubes = new List<Cube>();
        RaceManager race;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) TryStart(); };
            TryStart();
        }

        static void TryStart()
        {
            if (FindFirstObjectByType<FanDrops>() != null || FindFirstObjectByType<RaceLine>() == null) return;
            if (!ShiftRush.Core.QuickRaceRules.RulesNow.pickups) return; // events without pickups (Time Trial, Analog, Courier...)
            new GameObject("Fan Drops").AddComponent<FanDrops>();
        }

        void Awake() { instance = this; }
        void OnDestroy() { if (instance == this) instance = null; }

        IEnumerator Start()
        {
            race = RaceManager.Current;
            // The racers are added in RaceManager.Start (the grid fills then): wait for them.
            // The race manager can arrive a moment after the scene does.
            for (float t = 0f; t < 15f && (race == null || race.Racers.Count == 0); t += Time.unscaledDeltaTime) { yield return null; race = RaceManager.Current; }
            if (race == null || race.Line == null) yield break;
            foreach (var r in race.Racers) Equip(r);
            BuildRows();
            SkillBar.Ensure();
        }

        void Equip(RaceManager.Racer r)
        {
            if (r.vehicle == null) return;
            var go = r.vehicle.Transform.gameObject;
            if (go.GetComponent<SkillUser>() != null) return;
            var u = go.AddComponent<SkillUser>();
            u.Init(race, r);
            if (r.isPlayer) go.AddComponent<PlayerSkills>();
            else go.AddComponent<RivalSkills>();
        }

        // ------------------------------------------------------------------ cubes

        void BuildRows()
        {
            var line = race.Line;
            float half = line.halfWidth > 0f ? line.halfWidth : 9f;
            for (int row = 0; row < RowsPerLap; row++)
            {
                // Clear of the start line and the checkpoint arches (at the quarters).
                float d = line.length * (row + 0.5f) / RowsPerLap + line.length * 0.06f;
                int i = line.IndexAt(Mathf.Repeat(d, line.length));
                Vector3 c = line.PointAt(Mathf.Repeat(d, line.length));
                Vector3 right = line.Right(i);
                for (int k = 0; k < CubesPerRow; k++)
                {
                    float lat = Mathf.Lerp(-half * 0.62f, half * 0.62f, k / (CubesPerRow - 1f));
                    Add(c + right * lat, RollFor(race.Player), false, 0f);
                }
            }
        }

        /// <summary>
        /// What a drop will hold, from the player's point of view (their position and damage), so the drops on the
        /// road fit the race the player is having. Rivals take whatever's there.
        /// </summary>
        SkillType RollFor(RaceManager.Racer r)
        {
            float place01 = r != null && race.Racers.Count > 1 ? (race.PositionOf(r) - 1f) / (race.Racers.Count - 1f) : 0.5f;
            var u = r != null && r.vehicle != null ? SkillUser.Of(r.vehicle) : null;
            return Skills.Roll(place01, u != null ? u.Damage01 : 0f);
        }

        Cube Add(Vector3 at, SkillType skill, bool loose, float dieAt)
        {
            if (Physics.Raycast(at + Vector3.up * 10f, Vector3.down, out var g, 30f, ~0, QueryTriggerInteraction.Ignore) && SkillUser.Of(g.rigidbody) == null)
                at = g.point;
            var root = new GameObject(loose ? "Loose Skill" : "Fan Drop").transform;
            root.SetParent(transform, false);
            root.position = at;
            var c = new Cube { root = root, pos = at, skill = skill, loose = loose, dieAt = dieAt };
            Show(c);
            cubes.Add(c);
            return c;
        }

        /// <summary>The pickup's look: the kit's pickup for that skill (ammo, bomb, boost, wrench...), or the "any" one.</summary>
        void Show(Cube c)
        {
            if (c.model != null) Destroy(c.model.gameObject);
            string slot = "pickup." + Skills.Key(c.skill);
            var kit = SkillKit.Instance;
            if (kit == null || kit.Prefab(slot) == null) slot = "pickup.any";
            var go = SkillFx.Slot(slot, c.pos + Vector3.up * 1.2f, Quaternion.identity, c.root, PickupSize);
            Soften(go);
            if (go == null)
            {
                // No pickup effect at all: a plain glowing cube, so the drop is still there.
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(c.root, false);
                go.transform.localPosition = Vector3.up * 1.3f;
            }
            // Pickups that hum: kept quiet, there are a lot of them.
            foreach (var a in go.GetComponentsInChildren<AudioSource>()) a.volume = 0.25f;
            c.model = go.transform;
        }

        /// <summary>Pickups are shown smaller than the pack's size: a row of full-size ones fills the road.</summary>
        const float PickupSize = 0.55f;
        /// <summary>
        /// Every pickup's icon comes out this tall (metres), whichever pack it's from: the Street Racer ones are
        /// made about twice the size of the Particle FX ones. (The icon particles ignore the object's scale.)
        /// </summary>
        const float IconSize = 0.8f;

        /// <summary>
        /// Takes the pack pickups down a notch so a row of them doesn't light up the road: the tall light beams go,
        /// the glow and sparkles are faded right back, and the icon itself stays clear.
        /// </summary>
        static void Soften(GameObject go)
        {
            if (go == null) return;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (t != go.transform && t.name.Contains("Beam")) Destroy(t.gameObject);
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.intensity *= 0.3f;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps.name.Contains("Beam")) continue;
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                if (pr != null && pr.renderMode == ParticleSystemRenderMode.Mesh && pr.mesh != null)
                {
                    var bs = pr.mesh.bounds.size;
                    float big = Mathf.Max(bs.x, Mathf.Max(bs.y, bs.z));
                    if (big > 0.001f) { var mm = ps.main; mm.startSize = IconSize / big; }
                }
                float k = ps.name.Contains("Glow") ? 0.3f : ps.name.Contains("Sparkle") ? 0.45f : 0.85f;
                var main = ps.main;
                main.startColor = Dim(main.startColor, k);
            }
            // It was already playing at the pack's size and colour: start it again with these.
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(false);
        }

        static ParticleSystem.MinMaxGradient Dim(ParticleSystem.MinMaxGradient g, float k)
        {
            switch (g.mode)
            {
                case ParticleSystemGradientMode.Color: return new ParticleSystem.MinMaxGradient(Dim(g.color, k));
                case ParticleSystemGradientMode.TwoColors: return new ParticleSystem.MinMaxGradient(Dim(g.colorMin, k), Dim(g.colorMax, k));
                default: return g; // gradients: left as they are
            }
        }

        static Color Dim(Color c, float k) { return new Color(c.r * Mathf.Lerp(k, 1f, 0.4f), c.g * Mathf.Lerp(k, 1f, 0.4f), c.b * Mathf.Lerp(k, 1f, 0.4f), c.a * k); }

        /// <summary>A thrown-away skill: a cube of its colour on the road for a few seconds.</summary>
        public static void DropLoose(SkillType s, Vector3 at)
        {
            if (instance == null || s == SkillType.None) return;
            instance.Add(at, s, true, Time.time + LooseLife);
        }

        void Update()
        {
            float now = Time.time;
            for (int n = cubes.Count - 1; n >= 0; n--)
            {
                var c = cubes[n];
                if (c.dieAt > 0f && now > c.dieAt) { Destroy(c.root.gameObject); cubes.RemoveAt(n); continue; }
                bool up = now >= c.backAt;
                if (c.root.gameObject.activeSelf != up) c.root.gameObject.SetActive(up);
                if (!up) continue;
                if (c.model != null) c.model.localPosition = Vector3.up * (1.2f + Mathf.Sin(now * 3f + n) * 0.15f);
                foreach (var u in SkillUser.All)
                {
                    if (u.Vehicle == null || u.Full) continue;
                    if (u.Racer != null && (u.Racer.finished || u.Racer.suspended)) continue;
                    Vector3 to = u.Vehicle.Transform.position - c.pos; to.y *= 0.4f;
                    if (to.magnitude > GrabRadius) continue;
                    Grab(c, u);
                    if (c.loose) { Destroy(c.root.gameObject); cubes.RemoveAt(n); }
                    else
                    {
                        // Back in a few seconds, with something new inside.
                        c.backAt = now + Respawn; c.root.gameObject.SetActive(false);
                        c.skill = RollFor(race.Player);
                        Show(c);
                    }
                    break;
                }
            }
        }

        void Grab(Cube c, SkillUser u)
        {
            if (!u.Give(c.skill)) return;
            SkillFx.SlotBurst("pickup.grab", c.pos + Vector3.up * 1.3f, Quaternion.identity, 2f, 1f, u.IsPlayer);
        }
    }
}
