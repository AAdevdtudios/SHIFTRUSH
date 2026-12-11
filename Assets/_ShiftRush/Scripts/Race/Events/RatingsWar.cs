using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>
    /// Ratings decide the order, not the finish line. The player's rating is every bit of hype earned in the race
    /// (StreamHud.HypeGained); everyone also earns airtime for running near the front, and rivals land their own
    /// highlight clips. The results screen shows the ratings order (RaceManager.CustomOrder).
    /// </summary>
    public class RatingsWar : RaceEventBase
    {
        readonly Dictionary<RaceManager.Racer, float> rating = new Dictionary<RaceManager.Racer, float>();
        readonly Dictionary<RaceManager.Racer, float> nextClip = new Dictionary<RaceManager.Racer, float>();
        float nextReport = 20f;
        internal override Reading Hud => new(Player != null ? Get(Player).ToString("N0") : "0", "Style and airtime decide the order.");

        protected override void Begin()
        {
            foreach (var r in race.Racers) { rating[r] = 0f; nextClip[r] = Random.Range(8f, 16f); }
            race.CustomOrder = (a, b) => Get(b).CompareTo(Get(a));
            StreamHud.HypeGained += OnHype;
            Stamp("RATINGS WAR", "HYPE IS THE SCORE. POSITION ISN'T.", 3.5f);
        }

        protected override void OnDestroy() { base.OnDestroy(); StreamHud.HypeGained -= OnHype; }

        float Get(RaceManager.Racer r) { return rating.TryGetValue(r, out var v) ? v : 0f; }
        void OnHype(int h) { if (Player != null && Racing) rating[Player] = Get(Player) + h; }

        void Update()
        {
            if (!Racing) return;
            int n = race.Racers.Count;
            float t = race.RaceTime;
            foreach (var r in race.Racers)
            {
                if (r.finished) continue;
                // Airtime: the cameras follow the front of the race.
                rating[r] = Get(r) + (n - race.PositionOf(r) + 1) * 3f * Time.deltaTime;
                if (r.isPlayer || t < nextClip[r]) continue;
                nextClip[r] = t + Random.Range(7f, 15f);
                float clip = Random.Range(60f, 240f) * Mathf.Lerp(1.3f, 0.7f, (race.PositionOf(r) - 1f) / Mathf.Max(1f, n - 1f));
                rating[r] = Get(r) + clip;
            }
            if (t >= nextReport)
            {
                nextReport = t + 20f;
                var order = new List<RaceManager.Racer>(race.Racers);
                order.Sort((a, b) => Get(b).CompareTo(Get(a)));
                int mine = order.IndexOf(Player) + 1;
                var top = order[0];
                Stamp("RATINGS  " + Ord(mine), "YOU " + K(Get(Player)) + (top.isPlayer ? "  //  TOP OF THE CHARTS" : "  //  " + top.name.ToUpperInvariant() + " " + K(Get(top))), 2.6f);
            }
        }

        static string K(float v) { return v >= 1000f ? (v / 1000f).ToString("0.0") + "K" : v.ToString("0"); }

        protected override void PlayerDone(RaceManager.Racer r)
        {
            int place = race.PositionOf(r);
            Report(place == 1 ? "TOP OF THE CHARTS" : "RATINGS RECORDED", "Final rating " + Get(r).ToString("N0"));
            Stamp("RATINGS  " + Ord(place), "FINAL RATING " + K(Get(r)), 6f);
        }
    }
}
