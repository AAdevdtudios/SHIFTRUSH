using System.Collections.Generic;
using ShiftRush.Core;
using UnityEngine;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// The Mine: a trap. Tossed a few metres straight ahead of the car (or behind), it lands, gives one small bounce
    /// forward and sits still on the road, live. It goes off on the first car to touch it, even in the air.
    /// Buffed: three across the road. A Barge blast wipes it out. At most a dozen on the circuit: the oldest goes first.
    /// </summary>
    public class Mine : MonoBehaviour
    {
        const float Radius = 2.8f, Life = 20f;
        const int MaxLive = 12;
        static readonly List<Mine> live = new List<Mine>();
        // One short toss, then it sits still: a trap.
        static readonly float[] Lengths = { 7f, 3f }, Heights = { 1.6f, 0.6f };

        SkillUser owner;
        float born, t;
        int hop;
        Vector3 start, dir;
        RaceLine line;
        float lateral;
        GameObject look;

        public static void Throw(SkillUser owner, int dir, bool buffed)
        {
            var race = RaceManager.Current;
            var tr = owner.Vehicle.Transform;
            Vector3 fwd = SkillUser.Flat(tr.forward) * dir, right = SkillUser.Flat(tr.right);
            int n = buffed ? 3 : 1;
            for (int k = 0; k < n; k++)
            {
                float lat = n == 1 ? 0f : (k - 1) * 4f;
                Make(owner, tr.position + Vector3.up * 1.2f + fwd * 3f + right * lat, fwd, race != null ? race.Line : null, k == 0);
            }
        }

        static void Make(SkillUser owner, Vector3 from, Vector3 dir, RaceLine line, bool sound)
        {
            if (live.Count >= MaxLive && live[0] != null) live[0].Blow(null);
            var go = new GameObject("Mine");
            go.transform.position = from;
            var m = go.AddComponent<Mine>();
            m.owner = owner; m.born = Time.time; m.start = from; m.dir = dir; m.line = line;
            if (line != null) { int i = line.Nearest(from); m.lateral = line.Lateral(from, i); }
            m.look = SkillFx.Slot("mine.bomb", from, Quaternion.LookRotation(dir, Vector3.up), go.transform);
            KeepJustTheBomb(m.look);
            if (sound) SkillFx.SlotSound("mine.bomb", from, owner.IsPlayer);
        }

        /// <summary>
        /// The bomb effect from the pack plays a whole canned sequence (its own throw and bounce, then its own
        /// explosion about three seconds in). Here the bomb does its own bouncing and only explodes when a car touches
        /// it, so that sequence would show it bouncing by itself and then vanishing while it's still live. Its throw
        /// and explosion parts are removed, and the bomb and its glow are held for as long as the mine lives.
        /// </summary>
        static void KeepJustTheBomb(GameObject look)
        {
            if (look == null) return;
            foreach (var t in look.GetComponentsInChildren<Transform>(true))
                if (t != look.transform && (t.name == "Throw" || t.name == "Bomb Explosion" || t.name == "Collision Plane"))
                    Destroy(t.gameObject);
            foreach (var ps in look.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (!ps.name.StartsWith("Bomb")) continue; // the body and its glows; flares, sparks and rings stay a one-off pop
                var main = ps.main;
                main.startLifetime = Life + 5f;
                var col = ps.colorOverLifetime; col.enabled = false;  // no fading out partway
                var size = ps.sizeOverLifetime; size.enabled = false;  // no shrinking partway
            }
            // It was already playing with the pack's timings: start it again with these.
            foreach (var ps in look.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            foreach (var ps in look.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(false);
        }

        /// <summary>A Barge blast: every mine within r of a spot is set off harmlessly (not the blaster's own).</summary>
        public static int ClearNear(Vector3 at, float r, SkillUser spare)
        {
            int n = 0;
            foreach (var m in live.ToArray())
            {
                if (m.owner == spare) continue;
                if ((m.transform.position - at).magnitude > r) continue;
                m.Blow(null); n++;
            }
            return n;
        }

        void OnEnable() { live.Add(this); }
        void OnDisable() { live.Remove(this); }

        float Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var g, 30f, ~0, QueryTriggerInteraction.Ignore) && SkillUser.Of(g.rigidbody) == null)
                return g.point.y + 0.4f;
            return p.y;
        }

        void Update()
        {
            float age = Time.time - born;
            if (age > Life) { Expire(); return; }
            // The last few seconds it blinks, so you know it's about to go.
            if (look != null && age > Life - 3f) look.SetActive(Mathf.Repeat(age * 6f, 1f) < 0.65f);
            if (hop < Lengths.Length)
            {
                float dur = 0.3f + Lengths[hop] * 0.022f;
                t += Time.deltaTime / dur;
                // Straight ahead (or straight back) from where it was thrown: a short toss, one small bounce.
                Vector3 flatEnd = start + dir * Lengths[hop];
                Vector3 a = start; Vector3 b = flatEnd; b.y = Ground(b);
                if (hop > 0) a.y = Ground(a);
                float k = Mathf.Min(t, 1f);
                Vector3 p = Vector3.Lerp(a, b, k);
                p.y += Mathf.Sin(k * Mathf.PI) * Heights[hop];
                transform.position = p;
                if (t >= 1f)
                {
                    var kit = SkillKit.Instance;
                    var bounce = kit != null ? kit.Sound("mine.bounce") : null;
                    if (bounce != null) SkillFx.At(bounce, p, 0.8f, false);
                    if (hop + 1 < Lengths.Length) dir = SkillUser.Flat(b - a);
                    start = b; t = 0f; hop++;
                }
            }
            Vector3 here = transform.position;
            foreach (var u in SkillUser.All)
            {
                if (u.Vehicle == null) continue;
                if (u == owner && Time.time - born < 2f) continue;
                Vector3 to = u.Vehicle.Transform.position - here; to.y *= 0.5f;
                if (to.magnitude < Radius)
                {
                    if (u.Dodging) { u.Evaded(); continue; } // rolled over it: it stays live
                    Blow(u); return;
                }
            }
        }

        /// <summary>Its time is up: it just fades away, no explosion.</summary>
        void Expire()
        {
            if (look != null) { look.SetActive(true); SkillFx.Fade(look, 0.6f); }
            Destroy(gameObject);
        }

        void Blow(SkillUser hit)
        {
            SkillFx.SlotBurst("mine.blast", transform.position, Quaternion.identity, 3f, 1f, hit != null && hit.IsPlayer || owner != null && owner.IsPlayer);
            if (hit != null)
            {
                Vector3 push = hit.Body != null ? hit.Body.linearVelocity : hit.Vehicle.Transform.forward;
                SkillHit.Hit(hit, 1.6f, Skills.MineDamage, SkillUser.Flat(push), owner, SkillType.Mine);
            }
            if (look != null) SkillFx.Fade(look, 0.5f);
            Destroy(gameObject);
        }
    }
}
