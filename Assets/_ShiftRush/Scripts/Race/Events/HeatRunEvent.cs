namespace ShiftRush.Race
{
    /// <summary>The cops join the race (PoliceChase starts itself for this event, with its bust meter). Busted = out. Finish free for a bonus.</summary>
    public class HeatRunEvent : RaceEventBase
    {
        protected override void Begin() { Stamp("HEAT RUN", "COPS JOIN IN 7 S. SPEED SHAKES THEM.", 3.5f); }
        protected override void PlayerDone(RaceManager.Racer r)
        {
            if (r.eliminated) { Report("BUSTED", "Out of the race"); Stamp("BUSTED", "OUT OF THE RACE", 6f); return; }
            int pay = 600 + (4 - System.Math.Min(4, race.PositionOf(r))) * 300;
            Pay(pay);
            Report("GOT AWAY", "Escape bonus", pay);
            Stamp("GOT AWAY", "ESCAPE BONUS  +" + pay + " HYPE", 6f);
        }
    }
}
