namespace ShiftRush.Race
{
    /// <summary>No power-ups: full grid and traffic, no pickups (QuickRaceRules). A podium pays an Analog bonus.</summary>
    public class AnalogEvent : RaceEventBase
    {
        static readonly int[] Bonus = { 900, 550, 350 };
        protected override void Begin() { Stamp("ANALOG", "NO PICKUPS. JUST DRIVING.", 3.5f); }
        protected override void PlayerDone(RaceManager.Racer r)
        {
            int place = race.PositionOf(r);
            Report(place <= 3 ? "PODIUM SECURED" : "OUTSIDE THE PODIUM", Ord(place),
                place > 0 && place <= 3 ? Bonus[place - 1] : 0);
            if (place > 3) { Stamp("ANALOG  " + Ord(place), "PODIUM PAYS THE BONUS", 6f); return; }
            Pay(Bonus[place - 1]);
            Stamp("ANALOG  " + Ord(place), "PURE DRIVING BONUS  +" + Bonus[place - 1] + " HYPE", 6f);
        }
    }
}
