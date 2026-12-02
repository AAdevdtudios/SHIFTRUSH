using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// The Shock: a tornado that touches down on the road where the target will be in about a second and a half
    /// (fired forward: in front of the car ahead; back: behind you), then drifts slowly along the road for a few
    /// seconds. It's big and easy to see: steer round it and nothing happens. Drive into it and it spins you and
    /// keeps hurting you while you're inside. Rivals see it too, and the sharper ones steer round (<see cref="DodgeLane"/>).
    /// </summary>
    public class Tornado : MonoBehaviour
    {
        const float Lead = 1.5f, TickGap = 0.3f, Drift = 6f;
        static readonly List<Tornado> live = new List<Tornado>();

        SkillUser owner;
        RaceLine line;
        float along, lateral, radius, until, nextTick;
        int dir;
        bool buffed;
        GameObject look;
        readonly Dictionary<SkillUser, int> hits = new Dictionary<SkillUser, int>();

        public static void Send(SkillUser owner, SkillUser target, int dir, bool buffed)
        {
            var race = RaceManager.Current;
            if (race == null || race.Line == null) return;
            var line = race.Line;
            Vector3 at;
            if (target != null && target.Vehicle != null)
            {
                Vector3 v = target.Body != null ? target.Body.linearVelocity : Vector3.zero; v.y = 0f;
                Vector3 lead = v * Lead;
                // At least 25 m out, so even a slow car gets a fair look at it.
                if (lead.magnitude < 25f) lead = SkillUser.Flat(target.Vehicle.Transform.forward) * 25f;
                at = target.Vehicle.Transform.position + lead;
                if (target.IsPlayer) SkillBar.Warn("TORNADO AHEAD  //  STEER ROUND IT");
            }
            else
            {
                var t = owner.Vehicle.Transform;
                int i0 = line.Nearest(t.position);
                at = line.PointAt(Mathf.Repeat(line.distances[i0] + dir * (dir > 0 ? 90f : 25f), line.length));
            }
            int i = line.Nearest(at);
            var go = new GameObject("Tornado");
            var z = go.AddComponent<Tornado>();
            z.owner = owner; z.line = line; z.dir = dir >= 0 ? 1 : -1; z.buffed = buffed;
            z.along = line.distances[i];
            z.lateral = Mathf.Clamp(line.Lateral(at, i), -line.halfWidth + 2f, line.halfWidth - 2f);
            z.radius = buffed ? 6f : 4.2f;
            z.until = Time.time + (buffed ? 9f : 6f);
            go.transform.position = z.Place();
            z.look = SkillFx.Slot("shock.tornado", go.transform.position, Quaternion.identity, go.transform, buffed ? 1.4f : 1f);
            SkillFx.SlotSound("shock.tornado", go.transform.position, owner.IsPlayer);
        }

        Vector3 Place()
        {
            float d = Mathf.Repeat(along, line.length);
            int i = line.IndexAt(d);
            Vector3 p = line.PointAt(d) + line.Right(i) * lateral;
            if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out var g, 30f, ~0, QueryTriggerInteraction.Ignore) && SkillUser.Of(g.rigidbody) == null)
                p.y = g.point.y;
            return p;
        }

        void OnEnable() { live.Add(this); }
        void OnDisable() { live.Remove(this); }

        void Update()
        {
            if (Time.time > until) { if (look != null) SkillFx.Fade(look, 1f); Destroy(gameObject); return; }
            // It wanders slowly down the road, the way it was sent.
            along += dir * Drift * Time.deltaTime;
            transform.position = Place();
            if (Time.time < nextTick) return;
            nextTick = Time.time + TickGap;
            foreach (var u in SkillUser.All.ToArray())
            {
                if (u.Vehicle == null || u == owner) continue;
                Vector3 to = u.Vehicle.Transform.position - transform.position; to.y = 0f;
                if (to.magnitude > radius) continue;
                hits.TryGetValue(u, out int n);
                hits[u] = ++n;
                // The first touch shoves hard; staying in keeps hurting; the fourth tick throws you out of it.
                float power = n == 1 ? 1.4f : n >= 4 ? 2f : 0.5f;
                var push = Vector3.Cross(Vector3.up, to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward); // swirled round
                SkillHit.Hit(u, power, Skills.ShockDamage * (buffed ? 1.4f : 1f), push, owner, SkillType.Shock);
                if (n == 1) SkillFx.SlotBurst("shock.hit", u.Vehicle.Transform.position + Vector3.up, Quaternion.identity, 2f, 1f, u.IsPlayer);
            }
        }

        /// <summary>For a rival at lap distance d and lane lateral: a lane out of any tornado just ahead, or NaN.</summary>
        /// <summary>Wipes out every tornado within r metres (a buffed Barge). Returns how many.</summary>
        public static int ClearNear(Vector3 at, float r)
        {
            int n = 0;
            foreach (var z in live.ToArray())
            {
                if (z == null || Vector3.Distance(z.transform.position, at) > r) continue;
                if (z.look != null) SkillFx.Fade(z.look, 0.6f);
                Destroy(z.gameObject); n++;
            }
            return n;
        }

        public static float DodgeLane(float d, float lateral, float halfWidth, float roadLength)
        {
            foreach (var z in live)
            {
                float ahead = Mathf.Repeat(z.along - d, roadLength);
                if (ahead > 90f) continue;
                if (Mathf.Abs(lateral - z.lateral) > z.radius + 1.8f) continue;
                float left = z.lateral - (z.radius + 2.5f), right = z.lateral + (z.radius + 2.5f);
                float lim = Mathf.Max(1f, halfWidth - 1.5f);
                bool leftOk = left > -lim, rightOk = right < lim;
                if (leftOk && (!rightOk || Mathf.Abs(left - lateral) < Mathf.Abs(right - lateral))) return left;
                if (rightOk) return right;
                return Mathf.Abs(left) < Mathf.Abs(right) ? -lim : lim;
            }
            return float.NaN;
        }
    }
}
