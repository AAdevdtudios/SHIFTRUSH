using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>
    /// Night race (WeatherChoice forces Night). Every 25 s another stretch of the track loses its power: its lamps
    /// go out, and the city's ambient light and moonlight drop a step. By the end it's headlights only.
    /// Car lights (anything on a rigidbody) are never touched.
    /// </summary>
    public class PowerCut : RaceEventBase
    {
        const float Every = 25f; const int Sections = 5;
        readonly List<Light>[] lamps = new List<Light>[Sections];
        float next = 30f; int cut;
        internal override Reading Hud => new(cut.ToString("00") + " / " + Sections.ToString("00"),
            cut >= Sections ? "Headlights only." : "District by district.", cut / (float)Sections);

        protected override void PlayerDone(RaceManager.Racer r) =>
            Report(cut >= Sections ? "FINISHED IN THE DARK" : "RUN COMPLETE", cut + " / " + Sections + " blackouts");

        Light sun; float ambient0, sun0;

        protected override void Begin()
        {
            for (int i = 0; i < Sections; i++) lamps[i] = new List<Light>();
            var line = race.Line;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) { if (sun == null) sun = l; continue; }
                if (l.GetComponentInParent<Rigidbody>() != null) continue; // headlights, traffic
                float d = line.distances[line.Nearest(l.transform.position)];
                lamps[Mathf.Clamp((int)(d / line.length * Sections), 0, Sections - 1)].Add(l);
            }
            ambient0 = RenderSettings.ambientIntensity; sun0 = sun != null ? sun.intensity : 0f;
            Stamp("POWER CUT", "THE GRID IS FAILING. DISTRICT BY DISTRICT.", 3.5f);
        }

        void Update()
        {
            if (!Racing || cut >= Sections || race.RaceTime < next) return;
            next += Every;
            // The stretch the player is about to drive into goes dark first.
            float d = race.Line.distances[Player.nearest];
            int s = ((int)(d / race.Line.length * Sections) + 1 + cut) % Sections;
            foreach (var l in lamps[s]) if (l != null) l.enabled = false;
            cut++;
            float k = 1f - cut / (float)Sections;
            RenderSettings.ambientIntensity = ambient0 * Mathf.Lerp(0.25f, 1f, k);
            if (sun != null) sun.intensity = sun0 * Mathf.Lerp(0.2f, 1f, k);
            Stamp("BLACKOUT  " + cut + "/" + Sections, cut >= Sections ? "THE WHOLE CITY IS DARK" : "SECTOR " + (s + 1) + " LOST POWER", 2.2f);
        }
    }
}
