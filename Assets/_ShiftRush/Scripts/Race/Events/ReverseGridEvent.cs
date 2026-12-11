using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>You start last (RaceGrid). Every place gained pays 60 hype (once per place), a podium pays big.</summary>
    public class ReverseGridEvent : RaceEventBase
    {
        static readonly int[] Podium = { 1200, 800, 500 };
        int best, startPlace;
        internal override Reading Hud => new("+" + Mathf.Max(0, startPlace - best), "Best gain from the back of the grid.");
        protected override void Begin() { startPlace = best = race.PositionOf(Player); Stamp("REVERSE GRID", "FROM THE BACK. EVERY PASS PAYS.", 3.5f); }

        void Update()
        {
            if (!Racing) return;
            int pos = race.PositionOf(Player);
            if (pos >= best) return;
            int gained = best - pos; best = pos;
            Pay(60 * gained);
            Stamp("OVERTAKE  +" + 60 * gained, "UP TO " + Ord(pos), 1.4f);
        }

        protected override void PlayerDone(RaceManager.Racer r)
        {
            int place = race.PositionOf(r);
            int bonus = place > 0 && place <= 3 ? Podium[place - 1] : 0;
            Report(place <= 3 ? "PODIUM SECURED" : "RUN COMPLETE", Hud.value + " places at best", bonus + 60 * Mathf.Max(0, startPlace - best));
            if (place > 3) { Stamp("REVERSE GRID  " + Ord(place), "PODIUM PAYS BIG", 6f); return; }
            Pay(Podium[place - 1]);
            Stamp("FROM LAST TO " + Ord(place), "+" + Podium[place - 1] + " HYPE", 6f);
        }
    }
}
