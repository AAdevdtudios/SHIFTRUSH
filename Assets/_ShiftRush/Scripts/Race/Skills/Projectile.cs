using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// A shot that flies a metre or so over the road, faster than any car: the Bolt's little energy shots and the
    /// Shunt's homing orb. It can bend towards a target (the Shunt locks on, the Bolt only nudges), spins if asked,
    /// and goes off on the first car or wall in its way, or after a few seconds. A Barge blast wipes it out.
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        static readonly List<Projectile> live = new List<Projectile>();

        public SkillUser Owner { get; private set; }
        public SkillUser Target { get; private set; }

        SkillType skill;
        string hitSlot;
        float damage, power, turnRate, speed, spin, born, life, reach;
        Vector3 vel;
        GameObject look;

        public class Spec
        {
            public SkillType skill;
            public string flySlot, hitSlot;
            public float gain = 55f, turn, spin, damage, power = 1f, life = 4.5f, reach = 2.6f, size = 1f;
            public bool loudLaunch = true;
        }

        public static Projectile Launch(SkillUser owner, int dir, SkillUser target, Spec spec, float sideOffset = 0f)
        {
            var t = owner.Vehicle.Transform;
            Vector3 fwd = SkillUser.Flat(t.forward) * dir;
            Vector3 carVel = owner.Body != null ? owner.Body.linearVelocity : Vector3.zero;
            float carAlong = Vector3.Dot(carVel, fwd);
            var go = new GameObject(Skills.Name(spec.skill) + " Shot");
            go.transform.SetPositionAndRotation(t.position + fwd * 3.6f + Vector3.up * 1.1f + SkillUser.Flat(t.right) * sideOffset, Quaternion.LookRotation(fwd, Vector3.up));
            var p = go.AddComponent<Projectile>();
            p.Owner = owner; p.Target = target; p.skill = spec.skill; p.hitSlot = spec.hitSlot;
            p.damage = spec.damage; p.power = spec.power; p.turnRate = spec.turn; p.spin = spec.spin;
            p.life = spec.life; p.reach = spec.reach;
            // Always faster than the car that fired it, in the direction it was fired.
            p.speed = Mathf.Max(carAlong + spec.gain, spec.gain);
            p.vel = fwd * p.speed;
            p.born = Time.time;
            p.look = SkillFx.Slot(spec.flySlot, go.transform.position, go.transform.rotation, go.transform, spec.size);
            if (spec.loudLaunch) SkillFx.SlotSound(spec.flySlot, go.transform.position, owner.IsPlayer);
            return p;
        }

        /// <summary>A buffed... anything that clears the air: every shot within r of a spot (not the owner's own) is gone.</summary>
        public static int ClearNear(Vector3 at, float r, SkillUser spare)
        {
            int n = 0;
            foreach (var p in live.ToArray())
            {
                if (p.Owner == spare) continue;
                if ((p.transform.position - at).magnitude > r) continue;
                p.Blow(null); n++;
            }
            return n;
        }

        /// <summary>Is a homing shot locked on this racer right now?</summary>
        public static bool LockedOn(SkillUser who)
        {
            foreach (var p in live) if (p.Target == who && p.turnRate > 60f) return true;
            return false;
        }

        /// <summary>The closest Shunt locked on to this car, or null (the HUD's incoming warning).</summary>
        public static Projectile IncomingShunt(SkillUser who)
        {
            if (who == null || who.Vehicle == null) return null;
            Projectile best = null; float bestD = float.MaxValue;
            Vector3 at = who.Vehicle.Transform.position;
            foreach (var p in live)
            {
                if (p.Target != who || p.skill != SkillType.Shunt) continue;
                float d = (p.transform.position - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        void OnEnable() { live.Add(this); }
        void OnDisable() { live.Remove(this); }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Time.time - born > life) { Blow(null); return; }

            // A Shunt loses its lock when the target rolls (dodge window) or puts a shield up while it's closing in.
            if (skill == SkillType.Shunt && Target != null && Target.Vehicle != null && (Target.Dodging || Target.Shielded)
                && Vector3.Distance(Target.Vehicle.Transform.position, transform.position) < LockBreakMetres)
                LoseLock();

            if (Target != null && Target.Vehicle != null && turnRate > 0f)
            {
                var tt = Target.Vehicle.Transform;
                Vector3 tv = Target.Body != null ? Target.Body.linearVelocity : Vector3.zero;
                Vector3 aim = tt.position + Vector3.up * 0.8f + tv * 0.15f - transform.position;
                vel = Vector3.RotateTowards(vel, aim.normalized * speed, turnRate * Mathf.Deg2Rad * dt, 0f);
            }

            // Hold about a metre over whatever is below.
            Vector3 p = transform.position;
            if (Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var ground, 12f, ~0, QueryTriggerInteraction.Ignore) && SkillUser.Of(ground.rigidbody) == null)
                vel.y = (ground.point.y + 1.1f - p.y) * 8f;
            else vel.y = Mathf.MoveTowards(vel.y, -4f, dt * 10f);

            Vector3 step = vel * dt;
            foreach (var u in SkillUser.All)
            {
                if (u.Vehicle == null) continue;
                if (u == Owner && Time.time - born < 0.6f) continue;
                Vector3 c = u.Vehicle.Transform.position + Vector3.up * 0.7f;
                float len = step.magnitude;
                float along = len > 0f ? Mathf.Clamp(Vector3.Dot(c - p, step / len), 0f, len) : 0f;
                Vector3 closest = p + (len > 0f ? step / len * along : Vector3.zero);
                if ((closest - c).magnitude < reach)
                {
                    if (u.Dodging && u != Owner) { u.Evaded(); continue; } // rolled out of its way: it flies on
                    transform.position = closest; Blow(u); return;
                }
            }
            if (Physics.SphereCast(p, 0.3f, step.normalized, out var wall, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                var hitCar = SkillUser.Of(wall.rigidbody);
                if (hitCar != null && hitCar.Dodging && hitCar != Owner) hitCar.Evaded();
                else if (hitCar == null || hitCar != Owner || Time.time - born >= 0.6f)
                {
                    transform.position = wall.point;
                    Blow(hitCar);
                    return;
                }
            }
            transform.position = p + step;
            if (vel.sqrMagnitude > 1f) transform.rotation = Quaternion.LookRotation(vel, Vector3.up);
            if (spin != 0f && look != null) look.transform.Rotate(0f, 0f, spin * dt, Space.Self);
        }

        /// <summary>How close a Shunt must be for a roll or shield to shake its lock, metres.</summary>
        const float LockBreakMetres = 45f;

        void LoseLock()
        {
            if (Target != null && Target.IsPlayer) SkillBar.Warn("LOCK BROKEN");
            Target = null;
        }

        /// <summary>Every Shunt locked on this racer loses its lock (a shield going up, a buffed Barge).</summary>
        public static void BreakLocksOn(SkillUser who)
        {
            foreach (var p in live.ToArray()) if (p != null && p.Target == who && p.skill == SkillType.Shunt) p.LoseLock();
        }

        void Blow(SkillUser hit)
        {
            SkillFx.SlotBurst(hitSlot, transform.position, Quaternion.LookRotation(vel.sqrMagnitude > 0.01f ? vel : Vector3.forward), 3f, 1f, Owner != null && Owner.IsPlayer || hit != null && hit.IsPlayer);
            if (hit != null) SkillHit.Hit(hit, power, damage, SkillUser.Flat(vel), Owner, skill);
            if (look != null) SkillFx.Fade(look, 1.2f);
            Destroy(gameObject);
        }
    }
}
