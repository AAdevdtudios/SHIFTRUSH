using UnityEngine;

namespace ShiftRush.Core
{
    /// <summary>What kind of event a quick race is. Story episodes are always a Race.</summary>
    public enum RaceEventType { Race, TimeTrial, SignalLoss, SmokeShow, Analog, RatingsWar, Bounty, Courier, HeatRun, ShadowDuel, PowerCut, ReverseGrid }

    /// <summary>Which way round the track runs. Random picks one of the other three each race.</summary>
    public enum RaceRoute { Standard, Reverse, NewStart, Random }

    /// <summary>Who and what is on the road for an event.</summary>
    public struct EventRules
    {
        public string label, blurb;
        public int rivals;      // -1 = the full field, 0 = solo, n = that many
        public bool traffic, pickups;
    }

    /// <summary>One quick race setup and its retries. Track-authored values still apply when no override is picked.</summary>
    public static class QuickRaceRules
    {
        static string trackScene;
        static int laps;
        static int rivals;
        static RaceEventType eventType;
        static RaceRoute route;
        static bool chatDecides;

        const string EventKey = "SR_QuickEvent";
        /// <summary>Chance a quick race turns into Chat Decides once two story episodes are closed.</summary>
        public const float ChatChance = 0.3f;

        public static EventRules Rules(RaceEventType t)
        {
            switch (t)
            {
                case RaceEventType.TimeTrial: return R("Time Trial: Clean Feed", "Solo against the clock. No rivals, no traffic, no pickups. Beat your splits for a medal.", 0, false, false);
                case RaceEventType.SignalLoss: return R("Signal Loss", "Elimination. Every 30 seconds the last car's feed cuts to static and it's out. Be the last car on air.", -1, true, true);
                case RaceEventType.SmokeShow: return R("Smoke Show", "Drift master. No positions. Drift through the shield zones for double points, chain tiers, score a medal.", 0, false, false);
                case RaceEventType.Analog: return R("Analog", "No power-ups. Full grid and traffic, nothing but driving. Podium pays extra.", -1, true, false);
                case RaceEventType.RatingsWar: return R("Ratings War", "Position doesn't win, ratings do. Drifts, near misses, knocks and the risk lane decide the order.", -1, true, true);
                case RaceEventType.Bounty: return R("Bounty", "One car carries the Channel 13 bounty. Knock them or pass them to take it. Hold it at the finish.", -1, true, true);
                case RaceEventType.Courier: return R("Courier", "Fragile cargo, no pickups. Every hit cracks the payout. Deliver it whole.", -1, true, false);
                case RaceEventType.HeatRun: return R("Heat Run", "The cops join the race. Speed shakes them, slowing down feeds them. Finish before you're busted.", -1, true, true);
                case RaceEventType.ShadowDuel: return R("Shadow Duel", "One on one. Lead by 60 metres for 15 seconds straight and the duel is over early.", 1, true, true);
                case RaceEventType.PowerCut: return R("Power Cut", "Night. The city's power fails district by district. Headlights only by the end.", -1, true, true);
                case RaceEventType.ReverseGrid: return R("Reverse Grid", "You start last. Every overtake pays, a podium pays big.", -1, true, true);
                default: return R("Race", "A straight race. First across the line takes the night.", -1, true, true);
            }
        }

        static EventRules R(string l, string b, int r, bool t, bool p) { return new EventRules { label = l, blurb = b, rivals = r, traffic = t, pickups = p }; }

        public static void Set(string scene, int lapCount, int rivalCount, RaceEventType type = RaceEventType.Race,
            RaceRoute pickRoute = RaceRoute.Standard, bool sprint = false)
        {
            trackScene = scene;
            laps = lapCount;
            rivals = rivalCount;
            eventType = type;
            // Sprints have two ways through the course. Only circuits can start on a different grid.
            route = pickRoute == RaceRoute.Random ? (RaceRoute)Random.Range(0, sprint ? 2 : 3) : pickRoute;
            // Chat Decides isn't on the board: it turns up by itself once two story episodes are done.
            chatDecides = type != RaceEventType.TimeTrial && type != RaceEventType.SmokeShow
                && StoryProgress.ClosedCount >= 2 && Random.value < ChatChance;
        }

        static bool UsesSetup(string scene) => !string.IsNullOrEmpty(scene) &&
            scene == trackScene && StoryProgress.ActiveEpisode == null;

        static string Active => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

        public static int Laps(string scene, int authored) => UsesSetup(scene) && laps > 0 ? Mathf.Clamp(laps, 1, 10) : authored;
        public static int Rivals(string scene, int authored)
        {
            if (!UsesSetup(scene)) return authored;
            var r = Rules(eventType).rivals;
            if (r >= 0) return Mathf.Min(r, authored);
            return rivals > 0 ? Mathf.Clamp(rivals, 1, authored) : authored;
        }

        /// <summary>The event running in this scene (a story episode or any other load is a Race).</summary>
        public static RaceEventType Event(string scene) => UsesSetup(scene) ? eventType : RaceEventType.Race;
        public static RaceEventType EventNow => Event(Active);
        public static EventRules RulesNow => Rules(EventNow);
        public static bool IsTimeTrial(string scene) => Event(scene) == RaceEventType.TimeTrial;
        public static bool TimeTrialNow => IsTimeTrial(Active);
        public static RaceRoute Route(string scene) => UsesSetup(scene) ? route : RaceRoute.Standard;
        public static bool ChatDecidesNow => UsesSetup(Active) && chatDecides;

        /// <summary>The event picked on the track board, remembered between sessions.</summary>
        public static RaceEventType QuickEvent
        {
            get { return (RaceEventType)Mathf.Clamp(PlayerPrefs.GetInt(EventKey, 0), 0, (int)RaceEventType.ReverseGrid); }
            set { PlayerPrefs.SetInt(EventKey, (int)value); PlayerPrefs.Save(); }
        }
        public static void CycleQuickEvent() { QuickEvent = (RaceEventType)(((int)QuickEvent + 1) % ((int)RaceEventType.ReverseGrid + 1)); }
        public static string EventLabel(RaceEventType t) => Rules(t).label;

        public static string RouteLabel(RaceRoute r, bool sprint)
        {
            switch (r)
            {
                case RaceRoute.Reverse: return sprint ? "Reverse, B to A" : "Reverse";
                case RaceRoute.NewStart: return sprint ? "Reverse, B to A" : "New start line";
                case RaceRoute.Random: return "Random every race";
                default: return "Standard";
            }
        }
    }
}
