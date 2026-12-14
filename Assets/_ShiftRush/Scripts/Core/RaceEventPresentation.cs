namespace ShiftRush.Core
{
    /// <summary>Channel 13 event copy shared by the event board, race card and report.</summary>
    internal static class RaceEventPresentation
    {
        internal readonly struct Copy
        {
            internal readonly string kind, goal, metric, reward;

            internal Copy(string kind, string goal, string metric, string reward)
            {
                this.kind = kind;
                this.goal = goal;
                this.metric = metric;
                this.reward = reward;
            }
        }

        internal static Copy For(RaceEventType type) => type switch
        {
            RaceEventType.TimeTrial => new("Solo / Clean Feed", "Beat the clock for a medal.", "Split to best", "Up to 900 Hype across the medal ladder"),
            RaceEventType.SignalLoss => new("Elimination", "Be the last car on air.", "Next cut", "First cut after 40 seconds"),
            RaceEventType.SmokeShow => new("Solo / Drift", "Score drifts. Hit shield zones for double points.", "Drift score", "Up to 900 Hype across the medal ladder"),
            RaceEventType.Analog => new("Pure race", "Place on the podium with pickups off.", "Road position", "900 / 550 / 350 Hype for the podium"),
            RaceEventType.RatingsWar => new("Hype scoring", "Finish with the highest rating.", "Your rating", "Ranked by rating"),
            RaceEventType.Bounty => new("Target chase", "Take the bounty and hold it at the finish.", "Marked car", "1,500 Hype plus 10 per second held"),
            RaceEventType.Courier => new("Delivery", "Deliver the cargo with as little damage as possible.", "Cargo intact", "2,500 Hype at full integrity before the podium multiplier"),
            RaceEventType.HeatRun => new("Police pursuit", "Reach the finish without getting busted.", "Bust meter", "Escape bonus scales with finish position"),
            RaceEventType.ShadowDuel => new("Head to head", "Lead by 60 m for 15 seconds to win early.", "Lead held", "Early win or finish-line result"),
            RaceEventType.PowerCut => new("Night race", "Finish as the city goes dark.", "Blackouts", "Standard race payout"),
            RaceEventType.Relay => new("Car swap", "Run three of your cars, one lap each.", "Car on track", "Standard race payout"),
            RaceEventType.ReverseGrid => new("Chase the pack", "Climb from the back of the grid.", "Places gained", "60 Hype per place plus a podium bonus"),
            _ => new("Circuit or sprint", "Be first across the finish.", "Road position", "Standard race payout")
        };
    }
}
