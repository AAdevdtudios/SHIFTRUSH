using ShiftRush.Vehicles;
using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>
    /// Not on the track board: once two story episodes are closed it can turn up in any quick race
    /// (QuickRaceRules.ChatChance). Every 45 s chat votes a rule for 20 s: no nitro for anyone, nitro rain,
    /// rivals unleashed, a pickup storm, a clean sector (no hits) or a speed trap. Rules with a goal pay hype.
    /// </summary>
    public class ChatDecides : MonoBehaviour
    {
        enum Rule { NoNitro, NitroRain, RivalsUnleashed, PickupStorm, CleanSector, SpeedTrap }
        const float First = 35f, Every = 45f, Lasts = 20f, VoteTime = 4f;
        RaceManager race;
        float nextVote = First, endsAt = -1f;
        bool voting; Rule rule; bool hit, trapped;
        int lastRule = -1;

        void Update()
        {
            if (race == null) { race = RaceManager.Current; if (race == null || race.Player == null) return; ImpactWatch.On(race.Player.vehicle.Transform.gameObject).Hit += dv => { if (dv > 3f) hit = true; };
                race.PlayerVehicleChanged += (was, now) => ImpactWatch.On(now.Transform.gameObject).Hit += dv => { if (dv > 3f) hit = true; }; }
            if (race.CurrentState != RaceManager.State.Racing) return;
            float t = race.RaceTime;
            if (!voting && endsAt < 0f && t >= nextVote) { voting = true; RaceHudDocument.EventNotice("CHAT DECIDES", "VOTE IS OPEN...", VoteTime); }
            if (voting && t >= nextVote + VoteTime) Open(t);
            if (endsAt > 0f)
            {
                Apply();
                if (t >= endsAt) End();
            }
        }

        void Open(float t)
        {
            voting = false;
            bool pickups = Core.QuickRaceRules.RulesNow.pickups;
            do rule = (Rule)Random.Range(0, 6); while ((int)rule == lastRule || (rule == Rule.PickupStorm && !pickups));
            lastRule = (int)rule;
            endsAt = t + Lasts; hit = false; trapped = false;
            string[] title = { "NO NITRO", "NITRO RAIN", "RIVALS UNLEASHED", "PICKUP STORM", "CLEAN SECTOR", "SPEED TRAP" };
            string[] sub = { "NOBODY BOOSTS FOR 20 S", "EVERYONE TOPPED UP", "THEY GET FREE NITRO FOR 20 S", "PICKUPS DROPPED AHEAD", "NO HITS FOR 20 S  //  +400", "HIT 230 KM/H IN 20 S  //  +300" };
            RaceHudDocument.EventNotice("CHAT: " + title[(int)rule], "VOTE " + Random.Range(51, 88) + "%  //  " + sub[(int)rule], 3f);
            if (rule == Rule.NitroRain) foreach (var r in race.Racers) if (r.vehicle is INitroTank tank) tank.AddNitro(0.6f);
            if (rule == Rule.PickupStorm)
            {
                var line = race.Line; float d = line.distances[race.Player.nearest];
                for (int i = 0; i < 6; i++)
                {
                    float dd = d + 120f + i * 35f; int k = line.IndexAt(dd);
                    Skills.FanDrops.DropLoose((Skills.SkillType)Random.Range(0, 8), line.PointAt(dd) + line.Right(k) * Random.Range(-6f, 6f) + Vector3.up);
                }
            }
        }

        void Apply()
        {
            foreach (var r in race.Racers)
            {
                if (!(r.vehicle is INitroTank tank)) continue;
                if (rule == Rule.NoNitro) tank.AddNitro(-1f);
                if (rule == Rule.RivalsUnleashed && !r.isPlayer) tank.AddNitro(0.5f * Time.deltaTime);
            }
            if (rule == Rule.SpeedTrap && !trapped && race.Player.vehicle.Body != null && race.Player.vehicle.Body.linearVelocity.magnitude * 3.6f >= 230f)
            {
                trapped = true; Core.PlayerProfile.AddHype(300);
                RaceHudDocument.EventNotice("SPEED TRAP", "CHAT PAYS +300 HYPE", 2f);
            }
        }

        void End()
        {
            if (rule == Rule.CleanSector)
            {
                if (!hit) { Core.PlayerProfile.AddHype(400); RaceHudDocument.EventNotice("CLEAN SECTOR", "CHAT PAYS +400 HYPE", 2f); }
                else RaceHudDocument.EventNotice("SECTOR FAILED", "CHAT SAW THAT", 1.6f);
            }
            else if (rule == Rule.SpeedTrap && !trapped) RaceHudDocument.EventNotice("TRAP MISSED", "TOO SLOW FOR CHAT", 1.6f);
            endsAt = -1f; nextVote = race.RaceTime + Every;
        }
    }
}
