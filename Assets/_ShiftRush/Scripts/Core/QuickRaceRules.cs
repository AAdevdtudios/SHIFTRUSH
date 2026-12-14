using UnityEngine;

namespace ShiftRush.Core
{
    /// <summary>What kind of event a quick race is. Story episodes are always a Race.</summary>
    public enum RaceEventType { Race, TimeTrial, SignalLoss, SmokeShow, Analog, RatingsWar, Bounty, Courier, HeatRun, ShadowDuel, PowerCut, ReverseGrid, Relay }

    /// <summary>
    /// Switches that stack on top of any board event. They used to be events of their own (Analog, Power Cut,
    /// Reverse Grid, Courier) and still run on the same components, added next to the core event.
    /// </summary>
    [System.Flags] public enum RaceModifier { None = 0, Analog = 1, PowerCut = 2, ReverseGrid = 4, Cargo = 8 }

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
        static RaceModifier modifiers;

        const string EventKey = "SR_QuickEvent";
        const string ModsKey = "SR_QuickMods";

        /// <summary>The events on the Event Board, in board order. The other enum values stay for old saves and code.</summary>
        public static readonly RaceEventType[] BoardEvents =
            { RaceEventType.Race, RaceEventType.SmokeShow, RaceEventType.SignalLoss, RaceEventType.HeatRun, RaceEventType.Relay, RaceEventType.ShadowDuel };
        public static readonly RaceModifier[] AllModifiers =
            { RaceModifier.Analog, RaceModifier.PowerCut, RaceModifier.ReverseGrid, RaceModifier.Cargo };
        public static bool OnBoard(RaceEventType t) => System.Array.IndexOf(BoardEvents, t) >= 0;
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
                case RaceEventType.Relay: return R("Relay", "Three of your cars, one lap each. At the line your car dissolves into the next one, at full speed.", -1, true, true);
                case RaceEventType.ReverseGrid: return R("Reverse Grid", "You start last. Every overtake pays, a podium pays big.", -1, true, true);
                default: return R("Race", "A straight race. First across the line takes the night.", -1, true, true);
            }
        }

        static EventRules R(string l, string b, int r, bool t, bool p) { return new EventRules { label = l, blurb = b, rivals = r, traffic = t, pickups = p }; }

        public static void Set(string scene, int lapCount, int rivalCount, RaceEventType type = RaceEventType.Race,
            RaceRoute pickRoute = RaceRoute.Standard, bool sprint = false, RaceModifier mods = RaceModifier.None)
        {
            modifiers = mods;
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

        public static int Laps(string scene, int authored)
        {
            int n = UsesSetup(scene) && laps > 0 ? Mathf.Clamp(laps, 1, 10) : authored;
            // A Relay runs a lap per car: three at least (a sprint has one lap and swaps by distance instead).
            return UsesSetup(scene) && eventType == RaceEventType.Relay && authored > 1 ? Mathf.Max(RelayGarage.Legs, n) : n;
        }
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
        public static EventRules RulesNow
        {
            get { var r = Rules(EventNow); if (HasNow(RaceModifier.Analog)) r.pickups = false; return r; }
        }
        /// <summary>The modifiers stacked on the race in this scene (none in a story episode).</summary>
        public static RaceModifier Modifiers(string scene) => UsesSetup(scene) ? modifiers : RaceModifier.None;
        public static RaceModifier ModifiersNow => Modifiers(Active);
        public static bool HasNow(RaceModifier m) => (ModifiersNow & m) != 0;
        public static bool IsTimeTrial(string scene) => Event(scene) == RaceEventType.TimeTrial;
        public static bool TimeTrialNow => IsTimeTrial(Active);
        public static RaceRoute Route(string scene) => UsesSetup(scene) ? route : RaceRoute.Standard;
        public static bool ChatDecidesNow => UsesSetup(Active) && chatDecides;

        /// <summary>The event picked on the track board, remembered between sessions.</summary>
        public static RaceEventType QuickEvent
        {
            get
            {
                var t = (RaceEventType)Mathf.Clamp(PlayerPrefs.GetInt(EventKey, 0), 0, (int)RaceEventType.Relay);
                return OnBoard(t) ? t : RaceEventType.Race; // an event that left the board becomes a plain race
            }
            set { PlayerPrefs.SetInt(EventKey, (int)value); PlayerPrefs.Save(); }
        }
        public static void CycleQuickEvent()
        {
            int i = System.Array.IndexOf(BoardEvents, QuickEvent);
            QuickEvent = BoardEvents[(i + 1) % BoardEvents.Length];
        }

        /// <summary>Modifiers switched on at the board, remembered between sessions. Some don't fit every event.</summary>
        public static RaceModifier QuickModifiers
        {
            get { return (RaceModifier)PlayerPrefs.GetInt(ModsKey, 0); }
            set { PlayerPrefs.SetInt(ModsKey, (int)value); PlayerPrefs.Save(); }
        }
        public static void ToggleQuickModifier(RaceModifier m) { QuickModifiers ^= m; }

        /// <summary>Solo events have no grid or podium, so only Power Cut fits them.</summary>
        public static bool ModifierFits(RaceEventType t, RaceModifier m) => Rules(t).rivals != 0 || m == RaceModifier.PowerCut;
        public static RaceModifier ModifiersFor(RaceEventType t)
        {
            var on = RaceModifier.None;
            foreach (var m in AllModifiers) if ((QuickModifiers & m) != 0 && ModifierFits(t, m)) on |= m;
            return on;
        }

        public static string ModifierLabel(RaceModifier m) => m switch
        {
            RaceModifier.Analog => "Analog",
            RaceModifier.PowerCut => "Power Cut",
            RaceModifier.ReverseGrid => "Reverse Grid",
            RaceModifier.Cargo => "Fragile Cargo",
            _ => ""
        };
        public static string ModifierBlurb(RaceModifier m) => m switch
        {
            RaceModifier.Analog => "No pickups. Podium pays 900 / 550 / 350 Hype.",
            RaceModifier.PowerCut => "Night. The city goes dark district by district.",
            RaceModifier.ReverseGrid => "Start last. 60 Hype per place gained, podium pays big.",
            RaceModifier.Cargo => "Every hard hit cracks the cargo. Delivery pays up to 2,500 Hype.",
            _ => ""
        };
        /// <summary>"HEAT RUN + ANALOG + FRAGILE CARGO" for the HUD and report.</summary>
        public static string TitleWithModifiers(string title, RaceModifier mods)
        {
            foreach (var m in AllModifiers) if ((mods & m) != 0) title += " + " + ModifierLabel(m).ToUpperInvariant();
            return title;
        }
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
