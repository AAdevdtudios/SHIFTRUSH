using System.Collections.Generic;
using ShiftRush.Vehicles;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShiftRush.Race
{
    /// <summary>
    /// Drift master, solo: no positions. Shield zones stand at the entry of the big corners; drive through one and
    /// drifts score double for 7 s. Score per drift = (tier² x 120 + seconds held x 80) x zone. Medals from the
    /// track length and laps (tune GoldPerKm). Best score kept per track.
    /// </summary>
    public class SmokeShow : RaceEventBase
    {
        const float GoldPerKm = 2600f, SilverPerKm = 1700f, BronzePerKm = 1000f, ZoneSeconds = 7f;
        static readonly int[] MedalHype = { 900, 500, 250 };
        readonly List<ShieldGate> zones = new List<ShieldGate>();
        float zoneUntil, score;
        Vector3 medals;
        string key;
        internal override Reading Hud => new(score.ToString("N0"), Time.time < zoneUntil
            ? "Zone ×2 · " + Mathf.CeilToInt(zoneUntil - Time.time) + " s left"
            : "Gold target " + medals.x.ToString("N0"), sticky: Time.time < zoneUntil);

        protected override void Begin()
        {
            float km = race.Line.length * race.TotalLaps / 1000f;
            medals = new Vector3(GoldPerKm, SilverPerKm, BronzePerKm) * km;
            key = "SR_SMOKE_" + SceneManager.GetActiveScene().name + "_" + race.TotalLaps;
            PlaceZones();
            DriftMoves.Ended += OnDrift;
            Stamp("SMOKE SHOW", "DRIFT THROUGH THE SHIELDS FOR X2  //  GOLD " + medals.x.ToString("N0"), 4f);
        }

        protected override void OnDestroy() { base.OnDestroy(); DriftMoves.Ended -= OnDrift; }

        void PlaceZones()
        {
            var line = race.Line; int n = line.points.Length;
            float lastD = -1e9f;
            for (int i = 2; i < n - 2; i++)
            {
                float v = line.CornerSpeed(i);
                if (v > 32f || v > line.CornerSpeed(i - 1) || v > line.CornerSpeed(i + 1)) continue; // local slowest point of a real corner
                float apex = line.distances[i];
                if (apex - lastD < 250f) continue;
                lastD = apex;
                float d = apex - 70f; // the entry, before the turn-in
                if (!line.pointToPoint) d = Mathf.Repeat(d, line.length); else if (d < line.startDistance + 50f) continue;
                int k = line.IndexAt(d);
                var p = line.PointAt(d); p.y = Ground(p);
                zones.Add(ShieldGate.Make(transform, p, line.Direction(k), line.halfWidth * 1.6f, 5f));
            }
        }

        static float Ground(Vector3 p)
        {
            float best = float.MinValue;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 6f, Vector3.down, 16f, ~0, QueryTriggerInteraction.Ignore))
                if (h.rigidbody == null && h.point.y > best) best = h.point.y;
            return best > float.MinValue ? best : p.y;
        }

        void Update()
        {
            if (Player == null) return;
            var c = Player.vehicle.Transform.position + Vector3.up * 0.7f;
            foreach (var z in zones)
                if (z.Check(c)) { zoneUntil = Time.time + ZoneSeconds; Stamp("SMOKE ZONE", "X2 FOR 7 S", 1.4f); }
            // Zones come back each lap.
            if (!race.Line.pointToPoint)
                foreach (var z in zones) if (z.Gone && Vector3.Distance(z.transform.position, c) > 300f) Respawn(z);
        }

        void Respawn(ShieldGate z)
        {
            int i = zones.IndexOf(z);
            var fresh = ShieldGate.Make(transform, z.transform.position, z.transform.forward, z.width, z.height);
            Destroy(z.gameObject);
            zones[i] = fresh;
        }

        void OnDrift(DriftMoves d, int tier, float held)
        {
            if (!d.IsPlayer || tier <= 0 || !Racing) return;
            bool zone = Time.time < zoneUntil;
            float pts = (tier * tier * 120f + held * 80f) * (zone ? 2f : 1f);
            score += pts;
            Stamp((zone ? "ZONE DRIFT  +" : "DRIFT  +") + pts.ToString("N0"), "SCORE " + score.ToString("N0"), 1.6f);
        }

        protected override void PlayerDone(RaceManager.Racer r)
        {
            int medal = score >= medals.x ? 0 : score >= medals.y ? 1 : score >= medals.z ? 2 : -1;
            float best = PlayerPrefs.GetFloat(key, 0f);
            if (score > best) PlayerPrefs.SetFloat(key, score);
            int paid = PlayerPrefs.GetInt(key + "_paid", 3), pay = 0;
            if (medal >= 0 && medal < paid) { pay = MedalHype[medal] - (paid < 3 ? MedalHype[paid] : 0); PlayerPrefs.SetInt(key + "_paid", medal); Pay(pay); }
            PlayerPrefs.Save();
            string[] names = { "GOLD", "SILVER", "BRONZE" };
            Report(medal >= 0 ? names[medal] + " MEDAL" : "NO MEDAL", "Drift score " + score.ToString("N0"), pay);
            Stamp((medal >= 0 ? names[medal] : "NO MEDAL") + "  " + score.ToString("N0"),
                (score > best ? "NEW BEST" : "BEST " + best.ToString("N0")) + (pay > 0 ? "  //  +" + pay + " HYPE" : ""), 8f);
        }
    }
}
