using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>1v1. Whoever leads by 60 m for 15 s straight wins on the spot. Otherwise the finish line decides.</summary>
    public class ShadowDuel : RaceEventBase
    {
        const float Gap = 60f, Hold = 15f;
        RaceManager.Racer rival;
        RaceManager.Racer leader;
        float since; int lastCall;
        internal override Reading Hud => new(Mathf.FloorToInt(since).ToString("00") + " / " + Hold.ToString("00") + " S",
            leader == null ? "Build a 60 m lead." : leader.isPlayer ? "Hold the gap." : leader.name.ToUpperInvariant() + " IS CLEAR",
            since / Hold, sticky: leader != null, urgent: leader != null && !leader.isPlayer);

        protected override void PlayerDone(RaceManager.Racer r)
        {
            bool won = !r.eliminated && race.PositionOf(r) == 1;
            Report(won ? "DUEL WON" : "DUEL LOST", since >= Hold ? "Decided by the lead timer" : "Decided at the finish");
        }

        protected override void Begin()
        {
            foreach (var r in race.Racers) if (!r.isPlayer) rival = r;
            Stamp("SHADOW DUEL", "LEAD BY 60 M FOR 15 S AND IT'S OVER", 3.5f);
        }

        void Update()
        {
            if (!Racing || rival == null || rival.finished) return;
            float len = race.Line.length;
            float gap = Player.Score(len) - rival.Score(len);
            var now = gap > Gap ? Player : gap < -Gap ? rival : null;
            if (now != leader) { leader = now; since = 0f; lastCall = 0; if (now != null) Stamp(now.isPlayer ? "YOU'RE CLEAR" : rival.name.ToUpperInvariant() + " IS CLEAR", now.isPlayer ? "HOLD IT 15 S" : "CLOSE IT DOWN", 1.6f); return; }
            if (leader == null) return;
            since += Time.deltaTime;
            int call = Mathf.FloorToInt(since / 5f);
            if (call > lastCall && since < Hold) { lastCall = call; Stamp("SHADOW  " + Mathf.CeilToInt(Hold - since), leader.isPlayer ? "STAY AWAY" : "CATCH THEM", 1.2f); }
            if (since < Hold) return;
            Stamp(leader.isPlayer ? "DUEL WON" : "DUEL LOST", leader.isPlayer ? "THEY NEVER SAW YOU AGAIN" : rival.name.ToUpperInvariant() + " SHOOK YOU", 5f);
            if (leader.isPlayer) race.FinishNow(Player);
            else { race.FinishNow(rival); race.Eliminate(Player); }
        }
    }
}
