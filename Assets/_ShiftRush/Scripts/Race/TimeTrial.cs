using System.Collections.Generic;
using ShiftRush.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShiftRush.Race
{
    /// <summary>
    /// Time Trial, "Clean Feed": a solo run against the clock. No rivals, traffic or pickups (RaceGrid, Traffic and
    /// FanDrops stand down). Every checkpoint stamps a split against your best run on this track, the finish stamps
    /// the medal and pays its hype. Best run and its splits are kept per track and per lap count.
    ///
    /// Medal times come from the catalog (Track.trialMedals, seconds) or, when 0, from the track length at an
    /// average of 185 / 165 / 145 km/h. Tune them in RaceCatalog once you have driven a few runs.
    /// </summary>
    public class TimeTrial : MonoBehaviour
    {
        public static readonly string[] Medals = { "GOLD", "SILVER", "BRONZE" };
        public static readonly int[] MedalHype = { 900, 500, 250 };
        static readonly float[] AutoKmh = { 185f, 165f, 145f };

        RaceManager race;
        string key;
        float[] bestSplits;               // seconds at each gate on the best run (gate 0 = 0)
        readonly List<float> splits = new List<float>();
        float best;
        float? lastSplitDelta;
        internal RaceEventBase.Reading Hud => lastSplitDelta.HasValue
            ? new RaceEventBase.Reading(lastSplitDelta.Value.ToString("+0.00;-0.00;0.00") + " S", "Against your best split")
            : new RaceEventBase.Reading(RaceManager.FormatTime(best > 0f ? best : medals.x), best > 0f ? "Personal best" : "Gold target");
        Vector3 medals;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded += (s, m) => { if (m == LoadSceneMode.Single) TryStart(); };
            TryStart();
        }

        static void TryStart()
        {
            if (!QuickRaceRules.TimeTrialNow || FindFirstObjectByType<TimeTrial>() != null) return;
            if (FindFirstObjectByType<RaceLine>() == null) return;
            new GameObject("Time Trial").AddComponent<TimeTrial>();
        }

        /// <summary>Gold, silver, bronze in seconds for a run of this many laps on a track.</summary>
        public static Vector3 MedalTimes(RaceCatalog.Track track, RaceLine line, int laps)
        {
            if (track != null && track.trialMedals.x > 0f) return track.trialMedals * (track.sprint ? 1f : laps);
            float metres = (line != null ? line.length : 3000f) * laps;
            return new Vector3(metres / (AutoKmh[0] / 3.6f), metres / (AutoKmh[1] / 3.6f), metres / (AutoKmh[2] / 3.6f));
        }

        void Start()
        {
            race = RaceManager.Current;
            if (race == null) { Destroy(gameObject); return; }
            string scene = SceneManager.GetActiveScene().name;
            RaceCatalog.Track track = null;
            var cat = RaceCatalog.Instance;
            if (cat != null) foreach (var t in cat.tracks) if (t.scene == scene) track = t;
            medals = MedalTimes(track, race.Line, race.TotalLaps);
            key = "SR_TT_" + scene + "_" + race.TotalLaps;
            best = PlayerPrefs.GetFloat(key, 0f);
            bestSplits = Parse(PlayerPrefs.GetString(key + "_splits", ""));
            race.GateCrossed += OnGate;
            race.Finished += OnFinished;
            RaceHudDocument.EventNotice("TIME TRIAL", best > 0f ? "BEST " + RaceManager.FormatTime(best) : "GOLD " + RaceManager.FormatTime(medals.x), 3.5f);
        }

        void OnDestroy()
        {
            if (race == null) return;
            race.GateCrossed -= OnGate;
            race.Finished -= OnFinished;
        }

        void OnGate(RaceManager.Racer r, int gate)
        {
            if (!r.isPlayer || r.finished) return;
            float t = race.RaceTime;
            splits.Add(t);
            int i = splits.Count - 1;
            if (bestSplits == null || i >= bestSplits.Length) return;
            float delta = t - bestSplits[i];
            lastSplitDelta = delta;
            RaceHudDocument.EventNotice((delta <= 0f ? "SPLIT  -" : "SPLIT  +") + Mathf.Abs(delta).ToString("0.00"),
                delta <= 0f ? "AHEAD OF YOUR BEST" : "BEHIND YOUR BEST", 1.8f);
        }

        void OnFinished(RaceManager.Racer r)
        {
            if (!r.isPlayer) return;
            float t = r.finishTime;
            int medal = t <= medals.x ? 0 : t <= medals.y ? 1 : t <= medals.z ? 2 : -1;
            bool record = best <= 0f || t < best;
            if (record)
            {
                PlayerPrefs.SetFloat(key, t);
                PlayerPrefs.SetString(key + "_splits", string.Join(",", splits.ConvertAll(s => s.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))));
            }
            // Medal hype is paid once per medal level per track (no farming the same gold).
            string paidKey = key + "_paid";
            int paid = PlayerPrefs.GetInt(paidKey, 3); // 3 = nothing paid yet; 0 = gold paid
            int pay = 0;
            if (medal >= 0 && medal < paid)
            {
                pay = MedalHype[medal] - (paid < 3 ? MedalHype[paid] : 0); // only the step up is paid
                PlayerPrefs.SetInt(paidKey, medal);
                if (pay > 0) PlayerProfile.AddHype(pay);
            }
            PlayerPrefs.Save();
            string title = medal >= 0 ? Medals[medal] + "  " + RaceManager.FormatTime(t) : "NO MEDAL  " + RaceManager.FormatTime(t);
            string sub = (record ? "NEW BEST" : "BEST " + RaceManager.FormatTime(best)) + (pay > 0 ? "  //  +" + pay + " HYPE" : "")
                + (medal != 0 ? "  //  " + (medal < 0 ? "BRONZE " + RaceManager.FormatTime(medals.z) : "NEXT " + Medals[medal - 1] + " " + RaceManager.FormatTime(medal == 1 ? medals.x : medals.y)) : "");
            RaceHudDocument.EventResult(medal >= 0 ? Medals[medal] + " MEDAL" : "NO MEDAL",
                record ? "New personal best" : "Best " + RaceManager.FormatTime(best), pay);
            RaceHudDocument.EventNotice(title, sub, 8f);
        }

        static float[] Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var parts = s.Split(',');
            var f = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f[i]);
            return f;
        }
    }
}
