using ShiftRush.Core;
using ShiftRush.Vehicles;
using UnityEngine;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// What a skill does to the car it lands on: damage on the car's damage bar, plus a knock. stronger hits knock off more
    /// speed and shove the car further sideways (no spins, no rolls). Nothing stops a car dead.
    /// A full damage bar wrecks the car (see <see cref="SkillUser.AddDamage"/>).
    /// A shield eats the hit (a buffed shield sends it back at whoever fired it); a fresh Repair makes you untouchable.
    /// </summary>
    public static class SkillHit
    {
        /// <summary>attacker, victim, skill, rolled. Stream hype listens.</summary>
        public static event System.Action<SkillUser, SkillUser, SkillType, bool> Landed;

        public static void Hit(SkillUser victim, float power, float damage, Vector3 pushDir, SkillUser attacker, SkillType skill)
        {
            if (victim == null || victim.Vehicle == null || victim.Body == null) return;
            if (victim.Racer != null && (victim.Racer.finished || victim.Racer.suspended)) return;
            if (victim.Untouchable) return;
            // Rolled out of it: the attack misses (a roll's dodge window, see GripMoves).
            if (victim.Dodging) { victim.Evaded(); return; }

            if (victim.Shielded)
            {
                // A tornado can't hurt or pop a shield: the car rides through it.
                if (skill == SkillType.Shock) return;
                bool reflect = victim.ShieldReflects;
                victim.ShieldTook();
                SkillFx.SlotBurst("shield.hit", victim.Vehicle.Transform.position + Vector3.up, Quaternion.identity, 2f, 1f, victim.IsPlayer);
                if (reflect && attacker != null && attacker != victim) Hit(attacker, power, damage, -pushDir, victim, skill);
                return;
            }

            // A shove, not a spin: some speed knocked off and the car pushed sideways, away from where the hit came
            // from. From there it's normal physics: the car keeps its grip and the driver steers back.
            var body = victim.Body;
            var vt = victim.Vehicle.Transform;
            Vector3 v = body.linearVelocity;
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            float p = Mathf.Min(power, 2.5f);
            float cut = Mathf.Clamp01(0.12f * p);
            float side = Vector3.Dot(pushDir, vt.right) >= 0f ? 1f : -1f;
            Vector3 shove = SkillUser.Flat(vt.right) * side * (2.5f + 2f * p);
            body.linearVelocity = flat * (1f - cut) + shove + Vector3.up * v.y;
            var stab = body.GetComponent<KnockStabilizer>();
            if (stab != null) stab.Kick();
            const bool roll = false; // no more rolls from skills: only a full wreck throws the car over

            // A split-second freeze when the player is in the hit, either side of it: the hit lands.
            if (victim.IsPlayer || (attacker != null && attacker.IsPlayer)) VFX.HitStop.Do(power >= 1f ? 0.07f : 0.045f);
            if (attacker != null && attacker.IsPlayer && !victim.IsPlayer) CameraFX.SpeedFeel.Jolt(Mathf.Clamp01(0.3f + 0.2f * power));
            if (victim.IsPlayer)
            {
                CameraFX.SpeedFeel.Jolt(Mathf.Clamp01(0.45f + 0.25f * power)); // the hit has to be felt
                SkillFx.Tint(true, Mathf.Clamp01(0.4f + 0.2f * power));
                var kit = SkillKit.Instance;
                if (kit != null) SkillFx.Screen(kit.Prefab(skill == SkillType.Shock ? "screen.shock" : "screen.hit"), 1.1f);
            }
            // Caught by a Shock: blue lightning crawls over the car for a moment.
            if (skill == SkillType.Shock)
            {
                var kit2 = SkillKit.Instance;
                CarLightning.On(victim.Vehicle.Transform, kit2 != null ? kit2.Prefab("shock.zap") : null, CarLightning.Blue, 1.4f, 1f);
            }
            if (victim.IsPlayer && (skill == SkillType.Shunt || power >= 2f)) CinematicMoment.Play(CinematicMoment.Reason.BigHit, 1.1f);
            victim.AddDamage(damage, attacker);
            Landed?.Invoke(attacker, victim, skill, roll);
        }
    }
}
