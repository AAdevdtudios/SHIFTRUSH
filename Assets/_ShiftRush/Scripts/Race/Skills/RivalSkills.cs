using ShiftRush.Core;
using UnityEngine;

namespace ShiftRush.Race.Skills
{
    /// <summary>
    /// How a rival uses its skills: plain rules, with a think every half second or so and a pause after each use
    /// so the field doesn't unload on you all at once. Harder difficulties think faster, charge more often and
    /// pick on the player more. Rivals see air-strike circles and steer round them (RivalDriver asks
    /// <see cref="StrikeZone.DodgeLane"/>).
    /// </summary>
    [RequireComponent(typeof(SkillUser))]
    public class RivalSkills : MonoBehaviour
    {
        SkillUser user;
        RaceManager race;
        float nextThink, holdUntil = -1f;
        int holdDir;
        bool holding;
        float restAfterUse, chargeChance, playerBias;

        void Awake() { user = GetComponent<SkillUser>(); }

        void Start()
        {
            race = RaceManager.Current;
            int level = Difficulty.Level;
            restAfterUse = level == 0 ? 9f : level == 1 ? 6f : 4f;
            chargeChance = level == 0 ? 0.1f : level == 1 ? 0.3f : 0.55f;
            playerBias = level == 0 ? 0.25f : level == 1 ? 0.45f : 0.65f;
            nextThink = Time.time + 6f + Random.Range(0f, 4f); // nothing in the first seconds off the line
        }

        void Update()
        {
            if (race == null || race.CurrentState != RaceManager.State.Racing || user.Racer == null || user.Racer.finished || user.Racer.suspended)
            {
                if (holding) { holding = false; user.EndCharge(); }
                return;
            }
            if (holding)
            {
                user.TickCharge(Time.deltaTime);
                if (Time.time >= holdUntil) { holding = false; Done(user.Fire(holdDir, user.Charge01 >= 1f)); }
                return;
            }
            if (Time.time < nextThink) return;
            nextThink = Time.time + Random.Range(0.4f, 0.8f);
            if (!user.Ready || !user.HasAny) return;

            // Look at each held skill, use the first that makes sense right now.
            for (int k = 0; k < Skills.Slots; k++)
            {
                if (user.Current != SkillType.None)
                {
                    int dir = Decide(user.Current);
                    if (dir != 0) { Use(dir); return; }
                }
                user.Cycle(1);
            }
        }

        int Decide(SkillType s)
        {
            var ahead = user.Target(1, 260f);
            var behind = user.Target(-1, 120f);
            float ga = ahead != null ? user.GapTo(ahead) : 999f;
            float gb = behind != null ? -user.GapTo(behind) : 999f;
            bool playerAhead = ahead != null && ahead.IsPlayer, playerBehind = behind != null && behind.IsPlayer;
            switch (s)
            {
                case SkillType.Shield:
                    return Threatened() || Random.value < 0.04f ? 1 : 0;
                case SkillType.Bolt:
                    if (ga < 70f && (playerAhead || Random.value > playerBias * 0.5f)) return 1;
                    if (gb < 30f && Random.value < 0.4f) return -1;
                    return 0;
                case SkillType.Shunt:
                    if (ga < 180f && ga > 15f && (playerAhead || Random.value > playerBias)) return 1;
                    if (playerBehind && gb < 80f && Random.value < 0.3f) return -1;
                    return 0;
                case SkillType.Mine:
                    if (gb < 60f && (playerBehind || Random.value < 0.6f)) return -1;
                    if (ga < 45f && Random.value < 0.2f) return 1;
                    return 0;
                case SkillType.Barge:
                    // Cars right on it, or something incoming: blast.
                    if (ga < 9f || gb < 9f || Threatened()) return 1;
                    return 0;
                case SkillType.Shock:
                    if (ga < 220f && ga > 25f && (playerAhead || Random.value > playerBias)) return 1;
                    if (playerBehind && gb > 15f && gb < 60f) return -1;
                    return 0;
                case SkillType.Repair:
                    return user.Damage01 > 0.55f ? 1 : 0;
                case SkillType.Nitro:
                    return Random.value < 0.3f ? 1 : 0;
            }
            return 0;
        }

        /// <summary>A homing shot locked on this car.</summary>
        bool Threatened() { return Projectile.LockedOn(user); }

        void Use(int dir)
        {
            var s = user.Current;
            if (Random.value < chargeChance && s != SkillType.Shield && s != SkillType.Repair)
            {
                user.BeginCharge();
                if (user.Charging)
                {
                    holding = true; holdDir = dir;
                    holdUntil = Time.time + Skills.ChargeTime(s) + 0.05f;
                    return;
                }
            }
            Done(user.Fire(dir, false));
        }

        void Done(bool fired)
        {
            if (fired) nextThink = Time.time + restAfterUse * Random.Range(0.7f, 1.3f);
        }
    }
}
