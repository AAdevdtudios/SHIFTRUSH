using System.Collections.Generic;
using UnityEngine;

namespace ShiftRush.Race
{
    /// <summary>
    /// Everything about race traffic in one place you can tune (Resources/SR_Traffic, made by SHIFT RUSH → Traffic →
    /// Create Kit): which tracks have it, how many cars each way, how fast they cruise, which models, and what counts
    /// as a near miss. Cars are recycled around the player, so a handful feels busy and costs little.
    /// </summary>
    [CreateAssetMenu(menuName = "SHIFT RUSH/Traffic Kit", fileName = "SR_Traffic")]
    public class TrafficKit : ScriptableObject
    {
        [Tooltip("Track ids (from the Race Catalog) that get traffic. Empty = traffic off everywhere.")]
        public List<string> tracks = new List<string> { "countyline", "valley" };
        [Tooltip("Everyday car prefabs (meshes only), picked in turn. Wheels are found by name (\"wheel\").")]
        public List<GameObject> cars = new List<GameObject>();
        [Range(0, 16)] public int count = 4;
        [Tooltip("Cars coming the other way.")]
        [Range(0, 8)] public int oncoming = 2;
        [Tooltip("Cruising speed range, km/h.")]
        public Vector2 speedKmh = new Vector2(55f, 85f);
        [Tooltip("Lanes going the race's way, as a share of the road's half width (positive = right of the centre line).")]
        public float[] lanes = { 0.25f, 0.55f };
        [Tooltip("Lanes coming the other way (negative = left of the centre line).")]
        public float[] oncomingLanes = { -0.25f, -0.55f };
        [Tooltip("Cars appear this far ahead of the player, metres (min, max).")]
        public float spawnAheadMin = 120f, spawnAheadMax = 380f;
        [Tooltip("Cars this far behind the player are recycled ahead, metres.")]
        public float despawnBehind = 50f;
        [Tooltip("Least gap between two traffic cars in the same lane, metres.")]
        public float spacing = 35f;
        [Tooltip("A knocked car flies about this long before it starts to blink, seconds.")]
        public float looseSeconds = 1.2f;
        [Tooltip("Then blinks this long and is gone, seconds.")]
        public float blinkSeconds = 0.9f;
        [Tooltip("Weight once knocked loose. Light enough that a racer ploughs on through.")]
        public float mass = 550f;
        [Tooltip("How hard a hit carries the car along: its speed as a share of the hitter's.")]
        [Range(0.5f, 1.5f)] public float shove = 0.85f;
        [Header("Look")]
        [Tooltip("Body lean into bends, degrees at full turn.")]
        public float leanDegrees = 3.5f;
        [Tooltip("Nose dip when slowing and lift when speeding up, degrees.")]
        public float pitchDegrees = 2f;
        [Tooltip("Suspension bob, metres.")]
        public float bob = 0.02f;
        [Tooltip("Share of a rival's speed lost in a traffic hit that it gets back (rivals barely lift through traffic).")]
        [Range(0f, 1f)] public float rivalSpeedKept = 0.75f;
        [Header("Risk lane (driving on the oncoming side)")]
        [Tooltip("Counts as the wrong side once this many metres left of the centre line.")]
        public float wrongWayFromCentre = 1.2f;
        [Tooltip("And at least this fast, km/h.")]
        public float wrongWayMinKmh = 90f;
        [Tooltip("Nitro gained per second there, share of a full tank (× the difficulty's bonus nitro).")]
        public float wrongWayNitroPerSecond = 0.045f;
        [Tooltip("Hype per second there (paid in chunks by StreamHud).")]
        public float wrongWayHypePerSecond = 12f;
        [Tooltip("Nitro burst for a NEAR MISS and a HEAD-ON, share of a full tank.")]
        public float nearMissNitroBurst = 0.04f, headOnNitroBurst = 0.08f;
        [Header("Near miss")]
        [Tooltip("Pass within this many metres (centre to centre, sideways) to count.")]
        public float nearMissDistance = 3.4f;
        [Tooltip("And be going at least this much faster than the car, km/h (oncoming always counts: closing speed).")]
        public float nearMissSpeedKmh = 35f;

        [System.Serializable]
        public class TrackSetup
        {
            [Tooltip("Track id from the Race Catalog.")]
            public string trackId = "";
            [Range(0, 16)] public int count = 8;
            [Range(0, 8)] public int oncoming = 4;
            [Tooltip("Lanes going the race's way, share of the road's half width. Empty = the kit's.")]
            public float[] lanes = new float[0];
            [Tooltip("Lanes coming the other way (negative). Empty = the kit's.")]
            public float[] oncomingLanes = new float[0];
        }

        [Header("Per track (wider roads, busier streets)")]
        [Tooltip("Overrides for a track: how many cars and which lanes. Tracks not listed use the settings above.")]
        public List<TrackSetup> perTrack = new List<TrackSetup>();

        public TrackSetup For(string trackId) => string.IsNullOrEmpty(trackId) ? null : perTrack.Find(t => t != null && t.trackId == trackId);

        static TrafficKit cached;
        public static TrafficKit Instance
        {
            get
            {
                if (cached == null) cached = Resources.Load<TrafficKit>("SR_Traffic");
                return cached;
            }
        }
    }
}
