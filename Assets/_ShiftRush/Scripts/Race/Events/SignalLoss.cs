using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>Elimination: every 30 s (first cut at 40 s) the last car's feed goes to static and it's out. Last car on air wins.</summary>
    public class SignalLoss : RaceEventBase
    {
        const float First = 40f, Every = 30f, Warn = 5f;
        float nextCut = First;
        bool warned, over;
        internal override Reading Hud
        {
            get
            {
                float left = Mathf.Max(0f, nextCut - (race != null ? race.RaceTime : 0f));
                bool urgent = left <= Warn;
                return new Reading("00:" + Mathf.CeilToInt(left).ToString("00"), "Last place goes off air.", sticky: urgent, urgent: urgent);
            }
        }

        protected override void PlayerDone(RaceManager.Racer r) =>
            Report(r.eliminated ? "SIGNAL LOST" : "STILL ON AIR", r.eliminated ? "Eliminated" : "Stayed on air to the finish");

        protected override void Begin() { Stamp("SIGNAL LOSS", "LAST PLACE GOES OFF AIR EVERY 30 S", 3.5f); }

        void Update()
        {
            if (!Racing || over) return;
            float t = race.RaceTime;
            RaceManager.Racer last = null; int alive = 0;
            foreach (var r in race.Racers) if (!r.finished) { alive++; last = r; } // list is sorted best first
            if (alive <= 1)
            {
                over = true;
                if (last != null) { Stamp("LAST CAR ON AIR", last.isPlayer ? "THE NIGHT IS YOURS" : last.name.ToUpperInvariant() + " TAKES IT", 4f); race.FinishNow(last); }
                return;
            }
            if (!warned && t >= nextCut - Warn)
            {
                warned = true;
                Stamp("SIGNAL DROPPING", last.isPlayer ? "YOU'RE LAST. 5 SECONDS" : "LAST PLACE OFF AIR IN 5", 2.5f);
            }
            if (t < nextCut) return;
            nextCut += Every; warned = false;
            Stamp("SIGNAL LOST", last.isPlayer ? "YOUR FEED IS GONE" : last.name.ToUpperInvariant() + " IS OFF AIR", 3f);
            race.Eliminate(last);
            if (alive - 1 == 1) foreach (var r in race.Racers) if (!r.finished) { over = true; Stamp("LAST CAR ON AIR", r.isPlayer ? "THE NIGHT IS YOURS" : r.name.ToUpperInvariant() + " TAKES IT", 4f); race.FinishNow(r); break; }
        }
    }
}
